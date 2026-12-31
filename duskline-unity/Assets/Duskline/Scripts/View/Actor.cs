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
        public bool live, seen, down, armed, fist;      // fist: somebody is close enough to hit
        public Vector3 stop;                            // how far short of your real hand the glove stops, because somebody is in the way
        public Basis twist = Basis.Identity;             // and how far it is turned, because what it holds is heavy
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

        // Which way is up for you, when it is not up: out of the wall you run up, or wherever free flow left you.
        public Quaternion tilt = Quaternion.identity; public Basis lean = Basis.Identity; public bool tilted; public float turning;       // turning: radians a second
        readonly Swinger _walk = new Swinger(new SolidWorld()) { grounded = true };       // you, the way your own legs see it while a wall is the floor
        bool _walking;

        public void SetTilt(Quaternion q) { tilt = q; tilted = Mathf.Abs(q.w) < 0.99999f; if (!tilted) tilt = Quaternion.identity; lean = new Basis(tilt); }
        /// Towards it, quickly first and gently at the end.
        public void Lean(Quaternion to, float dt, float rate)
        {
            float left = 2f * Mathf.Acos(Mathf.Min(1f, Mathf.Abs(Quaternion.Dot(tilt, to)))), step = Mathf.Min(left, Mathf.Max(left * rate, 1.2f) * dt); turning = dt > 0f ? step / dt : 0f;
            if (left > 1e-4f) SetTilt(step >= left - 1e-3f ? to : Quaternion.Slerp(tilt, to, step / left));
        }
        /// Rig space as the physics sees it: from the same floor, but tilted like you. Flips are over too soon to count.
        public Vector3 Tilted(Vector3 rel) => tilted ? _mid + lean * (rel - _mid) : rel;
        public float Middle => _mid.y;
        /// Upright again at once: after a teleport.
        public void Reset() { flip.Cancel(); SetTilt(Quaternion.identity); body.Reset(); _walking = false; }

        /// The stick turned you on the spot: your head went from here to there in the rig, and the rig the other way.
        public void Turned(float by, Vector3 from, Vector3 to, Vector3 pos)
        {
            _mid += to - from; if (_walking) { pos = _walk.pos; _walk.pos += from - to; }
            body.Spin(by, pos + from, pos + from);
        }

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
            if (!tilted && !flip.on) _mid = new Vector3(head.x, Mathf.Min(MIDDLE * stand / 1.65f, head.y * 0.72f), head.z);          // held still while you are turned, or moving your head would push you about
            _place = new Xform(steady ? Basis.Identity : lean * new Basis(flip.Turn(body.yaw)), sw.pos + _mid + G.Up * body.rise);
            U.PutLocal(pivot, _place);
            frame.localPosition = U.Pos(_mid * -1f);
        }

        Pose Wanted(int i, Swinger sw, Ctl c, bool busy)
        {
            SwingLine l = sw.lines[i];
            if (l.state == LineState.Flying) return Pose.Splay;
            if (l.state == LineState.Attached) return l.reel > 2f || l.yank > 0.5f || l.zip > 0f ? Pose.Squeeze : Pose.Hold;
            if (sw.grabbing[i]) return Pose.Cling;
            if (hands[i].pose == Pose.Splay && c.poseAge < 0.16f) return Pose.Splay;                 // let go with an open hand
            if (busy) return Pose.Aim;
            if (c.fist) return Pose.Squeeze;
            if (brace > 0f || sw.vaulting > 0f || sw.handN[i] != Vector3.zero) return Pose.Brace;     // palm flat on whatever it touches
            if (c.squeeze > 0.7f) return c.thumb ? Pose.Squeeze : Pose.ThumbsUp;
            if (flip.on) return flip.pose < 0.7f ? Pose.Tuck : Pose.Glide;
            if (sw.dive > 0.4f || !sw.climbs && sw.wallRun != Vector3.zero) return Pose.Tuck;
            if (sw.glide > 0.4f) return Pose.Glide;
            if (!sw.grounded && sw.airTime > 0.8f && !c.target.ok) return Pose.Glide;
            if (c.target.ok && c.aim.y > 0.12f && !sw.grounded) return Pose.Aim;
            return sw.airTime < 1.6f ? Pose.Rest : Pose.Glide;
        }

        float _stoodAt; bool _stood;
        /// Up a kerb or a step your feet are there at once, your eyes take a tenth of a second.
        void Kerb(float dt, Swinger sw)
        {
            float up = sw.pos.y - _stoodAt - sw.groundVel.y * dt; bool on = sw.grounded && !tilted; if (on && _stood && Mathf.Abs(up) < 0.45f) body.rise -= up; else if (tilted || Mathf.Abs(up) > 0.45f) body.rise = 0f;
            _stoodAt = sw.pos.y; _stood = on; body.rise = Mathf.Clamp(body.rise * Mathf.Exp(-14f * dt), -0.45f, 0.45f);
        }

        readonly Xform[] _drawn = new Xform[2]; readonly Vector3[] _off = new Vector3[2], _late = new Vector3[2]; readonly int[] _on = new int[2];
        /// Just before drawing: your hands where they are now, not where they were when the frame began. Only the picture: the game goes on next frame.
        public void Late(int i, in Xform grip, Swinger sw, Ctl c)
        {
            if (!c.live || sw.grabbing[i] || sw.handN[i] != Vector3.zero || c.stop != Vector3.zero) return;          // what holds a hand still holds it
            Basis r = grip.b * _drawn[i].b.Inverse(); hands[i].Move(new Xform(r, grip.o - r * _drawn[i].o)); _drawn[i] = grip;
        }

        /// head: the eyes, rig space. busy: a menu is open.
        public void Update(float dt, Swinger sw, in Xform head, Ctl[] ctl, bool busy)
        {
            brace -= dt; Kerb(dt, sw);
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
                if (sw.grabbing[i]) off = G.Limit(Rel(sw.grabAt[i]) - fist, 0.30f);
                else if (sw.handN[i] != Vector3.zero) off = G.Limit(Rel(sw.handAt[i]) - fist, 0.60f);
                else off = c.stop;
                // Taking hold and letting go: the glove goes there in a moment, it does not jump. Somebody's face stops it at once.
                int on = sw.grabbing[i] ? 1 : sw.handN[i] != Vector3.zero ? 2 : c.stop != Vector3.zero ? 3 : 0; if (on != _on[i]) { _late[i] = on == 3 ? Vector3.zero : _late[i] + _off[i] - off; _on[i] = on; }
                _off[i] = off; _late[i] *= Mathf.Exp(-22f * dt); off += _late[i];
                _drawn[i] = c.grip; h.Update(dt, new Xform(c.twist * c.grip.b, fist + c.twist * (c.grip.o - fist) + off), c.trigger, c.squeeze, gust, l.state == LineState.Attached, Mathf.Clamp01(l.tension / T.MAX_TENSION));
            }
            bool walk = sw.climbs && !steady; if (walk && !_walking) _walk.pos = sw.pos; _walking = walk;
            if (walk) { Vector3 v = lean.Undo(sw.vel); _walk.vel = new Vector3(v.x, 0, v.z); _walk.pos += _walk.vel * dt; }
            body.Update(dt, walk ? _walk : sw, head, stand, hands, flip);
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
                at = head.o + flat * V(0.20f * s, -0.18f, -0.12f) + d * (line.zip > 0f ? 0.16f : 0.46f); fwd = d; up = flat * V(0.5f * s, 0.75f, 0.45f); k = 18f;
                if (outside && line.state == LineState.Attached) at = head.o + flat * V(0.17f * s, -0.24f, -0.02f) + d * (line.zip > 0f ? 0.18f : 0.52f);
            }
            else if (who != null && who.flip.on)
            {
                float tuck = G.Smooth(0f, 0.2f, who.flip.pose) * (1f - G.Smooth(0.62f, 0.82f, who.flip.pose)), open = G.Smooth(0.62f, 0.85f, who.flip.pose);
                at = head.o + flat * Vector3.Lerp(V(0.34f * s, 0.10f, -0.30f), Vector3.Lerp(V(0.23f * s, -0.52f, -0.42f), V(0.56f * s, -0.12f, -0.18f), open), Mathf.Max(tuck, open));
                fwd = flat * Vector3.Lerp(V(-0.5f * s, -0.55f, -0.7f), V(0.9f * s, 0.1f, -0.4f), open); up = flat * Vector3.Lerp(V(0.8f * s, 0.2f, -0.3f), V(0, 1f, 0.2f), open); k = 20f;
            }
            else if (sw.vaulting > 0f) { at = head.o + flat * V(0.27f * s, -0.66f, -0.36f); fwd = flat * V(-0.1f * s, -0.45f, -0.9f); up = flat * V(0, 0.9f, -0.4f); k = 20f; }
            else if (sw.perch != null || (outside && sw.grounded && head.o.y < 1.2f))
            {
                at = head.o + flat * V(0.20f * s, -0.62f, -0.30f); fwd = flat * V(-0.15f * s, -0.75f, -0.6f); up = flat * V(0.3f * s, 0.5f, -0.7f); k = 14f;
            }
            else if (sw.dive > 0.3f) { at = head.o + flat * V(0.27f * s, -0.70f, 0.16f); fwd = flat * V(0.05f * s, -0.80f, 0.55f); up = flat * V(1f * s, 0.2f, 0.1f); k = 9f; }
            else if (sw.glide > 0.3f) { at = head.o + flat * V(0.72f * s, -0.17f, 0.04f); fwd = flat * V(0.95f * s, -0.1f, -0.12f); up = flat * V(0, 1f, 0.15f); k = 9f; }
            else if (outside && (sw.grounded || sw.wallRun != Vector3.zero))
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
