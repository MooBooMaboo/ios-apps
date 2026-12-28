using UnityEngine;

namespace Duskline
{
    /// What one controller (or the mouse) says, in rig space: measured from the floor under the play space, game axes.
    public class Ctl
    {
        public Xform grip = new Xform(Basis.Identity, new Vector3(0, 1.2f, -0.35f));
        public Vector3 aim = G.Forward, from, vel, was;
        public float trigger, squeeze, poseAge = 9f, rotor;
        public bool thumb = true;                       // resting on the buttons
        public bool live, seen, down, armed;
        public Pick target = Pick.None;
    }

    /// You: head, hands, body and flips, placed in the world.
    public class Actor
    {
        const float MIDDLE = 1.05f;                     // height of the point you flip around, for someone 1.65 m to the eyes
        public readonly Transform pivot, frame;         // pivot turns for a flip; frame's children live in rig space
        public readonly HandView[] hands;
        public readonly BodyView body;
        public readonly Flip flip = new Flip();
        public float stand = 1.65f;
        public float brace, sunlit = 1f, street;
        public bool steady;                             // flips move your legs but leave the view upright
        Xform _place = Xform.Identity; Vector3 _mid;

        public Actor(Transform root)
        {
            pivot = new GameObject("You").transform; pivot.SetParent(root, false);
            frame = new GameObject("Rig").transform; frame.SetParent(pivot, false);
            hands = new[] { new HandView(0, frame), new HandView(1, frame) };
            body = new BodyView(frame);
        }

        /// Rig space to world, flip included.
        public Vector3 World(Vector3 rel) => _place * (rel - _mid);
        public Vector3 WorldDir(Vector3 rel) => _place.b * rel;
        public Vector3 Rel(Vector3 world) => _place.Undo(world) + _mid;
        public Vector3 Palm(int i) => World(hands[i].Palm);
        public Vector3 Nozzle(int i) => World(hands[i].Nozzle);

        /// Call before anything asks where you are. Again just before drawing, if the head has moved.
        public void Place(Swinger sw, Vector3 head)
        {
            _mid = new Vector3(head.x, Mathf.Min(MIDDLE * stand / 1.65f, head.y * 0.72f), head.z);
            _place = new Xform(steady ? Basis.Identity : new Basis(flip.Turn(body.yaw)), sw.pos + _mid);
            U.PutLocal(pivot, _place);
            frame.localPosition = U.Pos(_mid * -1f);
        }

        Pose Wanted(int i, Swinger sw, Ctl c, bool busy)
        {
            SwingLine l = sw.lines[i];
            if (l.state == LineState.Flying) return Pose.Splay;
            if (l.state == LineState.Attached) return l.reel > 2f || l.yank > 0.5f ? Pose.Squeeze : Pose.Hold;
            if (sw.grabbing[i]) return Pose.Cling;
            if (hands[i].pose == Pose.Splay && c.poseAge < 0.16f) return Pose.Splay;                 // let go with an open hand
            if (busy) return Pose.Aim;
            if (brace > 0f || sw.vaulting > 0f || sw.handN[i] != Vector3.zero) return Pose.Brace;     // palm flat on whatever it touches
            if (c.squeeze > 0.7f) return c.thumb ? Pose.Squeeze : Pose.ThumbsUp;
            if (flip.on) return flip.t < 0.7f ? Pose.Tuck : Pose.Glide;
            if (!sw.grounded && sw.airTime > 0.8f && !c.target.ok) return Pose.Glide;
            if (c.target.ok && c.aim.y > 0.12f && !sw.grounded) return Pose.Aim;
            return sw.airTime < 1.6f ? Pose.Rest : Pose.Glide;
        }

        /// head: the eyes, rig space. busy: a menu is open.
        public void Update(float dt, Swinger sw, in Xform head, Ctl[] ctl, bool busy)
        {
            brace -= dt;
            Place(sw, head.o);
            float gust = Mathf.Clamp01((G.Len(sw.vel) - 12f) / 30f);
            for (int i = 0; i < 2; i++)
            {
                Ctl c = ctl[i]; SwingLine l = sw.lines[i]; HandView h = hands[i];
                h.Show(c.live);
                c.poseAge += dt;
                Pose p = Wanted(i, sw, c, busy);
                if (p != h.pose && (c.poseAge > 0.14f || p == Pose.Splay || p == Pose.Hold || p == Pose.Cling || p == Pose.Brace)) { h.SetPose(p); c.poseAge = 0f; }
                float spin = l.state == LineState.Flying ? -95f : l.state == LineState.Attached ? l.reel * 4f + l.yank * 14f - (l.slip ? 40f : 0f) : 0f;
                c.rotor = Mathf.Lerp(c.rotor, spin, G.Ease(dt, Mathf.Abs(spin) > Mathf.Abs(c.rotor) ? 30f : 3.5f));
                h.rotorSpeed = c.rotor;
                // Hands stop at walls, and stay on what they hold.
                Vector3 fist = c.grip * h.Side(HandView.PALM), off = Vector3.zero;
                if (sw.grabbing[i]) off = G.Limit(sw.grabAt[i] - sw.pos - fist, 0.30f);
                else if (sw.handN[i] != Vector3.zero) off = G.Limit(sw.handAt[i] - sw.pos - fist, 0.60f);
                h.Update(dt, new Xform(c.grip.b, c.grip.o + off), c.trigger, c.squeeze, gust, l.state == LineState.Attached, Mathf.Clamp01(l.tension / T.MAX_TENSION));
            }
            body.Update(dt, sw, head, stand, hands, flip);
        }
    }

    /// Hands without a headset: where a person's arms would be. Used on a PC and by the autopilot.
    public static class Desk
    {
        /// Fingers along fwd, back of the hand towards up.
        public static Basis Orient(int i, Vector3 fwd, Vector3 up)
        {
            Vector3 y = fwd * -1f, x = G.Norm(up - y * G.Dot(up, y)) * (i == 1 ? 1f : -1f);
            return new Basis(x, y, G.Cross(x, y));
        }

        /// Eyes ride in front of the neck, so looking down leans you out over your feet, as it does in life.
        public static Xform Head(float pitch, float yaw, float stand)
        {
            Basis b = Basis.Euler(pitch, yaw, 0); var eye = new Vector3(0, 0.10f, -0.085f);
            return new Xform(b, new Vector3(0, stand, 0) + b * eye - new Vector3(0, eye.y, 0) + new Basis(G.Up, yaw) * new Vector3(0, -0.05f, -0.10f) * G.Smooth(0.3f, 1.3f, -pitch));
        }

        /// outside: seen from behind, so the arms may leave the view.
        public static void Pose(Ctl c, int i, float dt, float time, Swinger sw, in Xform head, float yaw, Actor who, bool outside)
        {
            float s = i == 1 ? 1f : -1f; SwingLine line = sw.lines[i]; bool busy = line.state != LineState.Idle, other = sw.lines[1 - i].state == LineState.Attached;
            var flat = new Basis(G.Up, yaw); float k = 11f;
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            Vector3 at, fwd, up;
            if (busy)
            {
                Vector3 p = line.state == LineState.Attached ? line.Pivot : line.target, d = G.Norm(p - sw.pos - head.o);
                at = head.o + flat * V(0.20f * s, -0.18f, -0.12f) + d * 0.46f; fwd = d; up = flat * V(0.5f * s, 0.75f, 0.45f); k = 18f;
                if (outside && line.state == LineState.Attached) at = head.o + flat * V(0.17f * s, -0.24f, -0.02f) + d * 0.52f;
            }
            else if (who != null && who.flip.on)
            {
                float tuck = G.Smooth(0f, 0.2f, who.flip.t) * (1f - G.Smooth(0.62f, 0.82f, who.flip.t)), open = G.Smooth(0.62f, 0.85f, who.flip.t);
                at = head.o + flat * Vector3.Lerp(V(0.34f * s, 0.10f, -0.30f), Vector3.Lerp(V(0.23f * s, -0.52f, -0.42f), V(0.56f * s, -0.12f, -0.18f), open), Mathf.Max(tuck, open));
                fwd = flat * Vector3.Lerp(V(-0.5f * s, -0.55f, -0.7f), V(0.9f * s, 0.1f, -0.4f), open); up = flat * Vector3.Lerp(V(0.8f * s, 0.2f, -0.3f), V(0, 1f, 0.2f), open); k = 20f;
            }
            else if (sw.vaulting > 0f) { at = head.o + flat * V(0.27f * s, -0.66f, -0.36f); fwd = flat * V(-0.1f * s, -0.45f, -0.9f); up = flat * V(0, 0.9f, -0.4f); k = 20f; }
            else if (outside && sw.grounded)
            {
                float run = Mathf.Clamp01((G.Flat(sw.vel - sw.groundVel) - 0.8f) / 6f), swing = Mathf.Sin(who.body.Phase * G.Tau + (i == 1 ? 0f : Mathf.PI));
                at = head.o + flat * Vector3.Lerp(V(0.27f * s, -0.80f, -0.08f - swing * 0.06f), V((0.27f - 0.07f * Mathf.Max(swing, 0f)) * s, -0.50f + 0.13f * Mathf.Max(swing, 0f), -0.12f - swing * 0.30f), run);
                fwd = flat * Vector3.Lerp(V(0, -1f, -0.18f), G.Norm(V(-0.25f * s, 0.30f, -1f)), run); up = flat * V(1f * s, 0.1f, 0.1f); k = 24f;
            }
            else if (outside && !sw.grounded)
            {
                Vector3 trail = other ? V(0.42f * s, -0.42f, 0.10f) : V(0.60f * s, -0.10f + 0.05f * Mathf.Sin(time * 3f + i), 0.02f);
                at = head.o + flat * trail; fwd = flat * V(0.85f * s, other ? -0.5f : 0.15f, 0.15f); up = flat * V(0.1f * s, 1f, 0.2f); k = 8f;
            }
            else
            {
                at = head.o + head.b * V(0.24f * s, -0.24f, -0.50f) + V(0, Mathf.Sin(time * 1.7f + i * 2f) * 0.006f, 0);
                fwd = head.b * V(-0.22f * s, 0.35f, -1f); up = flat * V(0.5f * s, 0.75f, 0.45f);
            }
            Basis want = Orient(i, G.Norm(fwd), up);
            float q = c.seen ? G.Ease(dt, k) : 1f;
            c.grip = new Xform(c.seen ? Basis.Slerp(c.grip.b, want, q) : want, c.seen ? Vector3.Lerp(c.grip.o, at, q) : at);
            c.seen = true; c.live = true; c.vel = Vector3.zero;
        }
    }
}
