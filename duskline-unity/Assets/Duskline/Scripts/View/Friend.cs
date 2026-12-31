using UnityEngine;

namespace Duskline
{
    /// Another player in your city: the same hero, moved by what they send instead of by controllers.
    public class Friend
    {
        public readonly uint id;
        public readonly Actor who; readonly Swinger _ghost; readonly Ctl[] _ctl = { new Ctl(), new Ctl() }; readonly LineView[] _lines = new LineView[2];
        readonly Transform _mark; readonly GameObject _holder; readonly LineState[] _was = new LineState[2];
        Vector3 _vel; Xform _head = new Xform(Basis.Identity, new Vector3(0, 1.65f, 0)); bool _fresh = true;

        public Friend(uint who_, Transform root, SolidWorld world)
        {
            id = who_; _holder = new GameObject("Friend"); _holder.transform.SetParent(root, false); Transform t = _holder.transform;
            who = new Actor(t); who.body.firstPerson = false; _ghost = new Swinger(world);
            for (int i = 0; i < 2; i++) { _lines[i] = new LineView(i, t); _ctl[i].live = true; }
            _mark = Fx.Point(t, Looks.Accent(1));
        }

        public void Gone() { Object.Destroy(_holder); }

        public Vector3 Pos => _ghost.pos;
        public Vector3 Vel => _ghost.vel;
        public bool Standing => _ghost.grounded;

        /// How they were a tenth of a second ago, somewhere between two messages. Your own eyes: too close and they fade out of your face.
        public void Update(float dt, Link.Friend f, float now, Sound sound, Vector3 eye)
        {
            if (!Link.Between(f, now, out Snap a, out Snap b, out float k)) { _holder.SetActive(false); return; }
            bool on = a == b; float q = on ? 0f : k; Swinger g = _ghost;
            Vector3 V(Vector3 u, Vector3 v) => Vector3.Lerp(u, v, q);
            g.vel = V(a.vel, b.vel); g.pos = on ? b.pos + b.vel * k : V(a.pos, b.pos);
            g.accel = _fresh ? Vector3.zero : Vector3.Lerp(g.accel, (g.vel - _vel) / Mathf.Max(dt, 1e-3f), G.Ease(dt, 12f)); _vel = g.vel;
            g.grounded = (b.bits & Snap.GROUND) != 0; g.airTime = b.air; g.wallRun = (b.bits & Snap.RUN) != 0 ? b.wall : Vector3.zero; g.vaulting = (b.bits & Snap.VAULT) != 0 ? 0.3f : 0f;
            _head = new Xform(new Basis(Quaternion.Slerp(a.look, b.look, q)), V(a.head, b.head)); who.stand = b.stand;
            Flip flip = who.flip; flip.on = (b.bits & Snap.FLIP) != 0; flip.kind = (FlipKind)(b.bits / Snap.KINDS & 3);
            if (flip.on) flip.t = (a.bits & Snap.FLIP) != 0 && a.flip <= b.flip ? Mathf.Lerp(a.flip, b.flip, q) : b.flip; else flip.t = 0f; flip.pose = flip.t;

            for (int i = 0; i < 2; i++)
            {
                Snap.Hand h = a.hands[i], j = b.hands[i]; Ctl c = _ctl[i];
                c.live = (j.bits & 1) != 0; c.grip = new Xform(new Basis(Quaternion.Slerp(h.turn, j.turn, q)), V(h.at, j.at)); c.trigger = j.trigger; c.squeeze = j.squeeze;
                g.grabbing[i] = (j.bits & 2) != 0; g.grabAt[i] = j.touch; g.grabN[i] = b.wall != Vector3.zero ? b.wall : G.Up; g.handN[i] = (j.bits & 4) != 0 ? G.Up : Vector3.zero; g.handAt[i] = j.touch;
                Snap.Line m = b.lines[i]; SwingLine l = g.lines[i];
                bool news = m.state != _was[i]; l.age = news ? 0f : l.age + dt; l.state = m.state; _was[i] = m.state;
                l.tip = l.target = m.tip; l.normal = m.normal; l.tension = m.tension; l.reel = m.reel; l.taut = m.state == LineState.Attached && m.tension > 0.5f; l.pivots.Clear();
                if (m.state == LineState.Attached) { l.pivots.AddRange(m.pivots); l.tip = l.pivots[0]; l.fixedLen = 0f; l.length = G.Dist(l.Pivot, who.Palm(i)) + m.slack; }
                if (!news || _fresh) continue;
                if (m.state == LineState.Flying) sound.PlayAt("fire", g.pos + G.Up * 1.4f, 0.8f, G.Dist(g.pos, eye));
                else if (m.state == LineState.Attached) { _lines[i].Bite(l.pivots[0], l.normal); who.hands[i].CatchLine(G.Norm(l.pivots[0] - g.pos)); sound.PlayAt("attach", l.pivots[0], 0.9f, G.Dist(l.pivots[0], eye)); }
                else sound.PlayAt("release", g.pos + G.Up * 1.4f, 0.6f, G.Dist(g.pos, eye));
            }
            if (_fresh) { who.body.Reset(); who.body.yaw = b.yaw; _fresh = false; }
            who.Update(dt, g, _head, _ctl, false);
            Vector3 at = who.World(_head.o); float far = G.Dist(at, eye); bool show = far > 0.45f;
            if (_holder.activeSelf != show) _holder.SetActive(show);
            for (int i = 0; i < 2; i++) _lines[i].Update(dt, g.lines[i], who, i);
            bool mark = far > 14f; if (_mark.gameObject.activeSelf != mark) _mark.gameObject.SetActive(mark);
            if (mark) _mark.localPosition = U.Pos(at + G.Up * (0.45f + far * 0.02f));
        }

        /// How you are right now, for the others.
        public static void Tell(Snap s, Swinger sw, Actor me, in Xform head, Ctl[] ctl)
        {
            s.pos = sw.pos; s.vel = G.Limit(sw.vel, 190f); s.head = head.o; s.look = head.b.Quat(); s.yaw = me.body.yaw; s.stand = me.stand; s.flip = me.flip.t; s.air = Mathf.Min(sw.airTime, 1e5f);
            s.wall = sw.wallRun; for (int i = 0; i < 2 && s.wall == Vector3.zero; i++) if (sw.grabbing[i] && Mathf.Abs(sw.grabN[i].y) < 0.5f) s.wall = sw.grabN[i];
            s.bits = (byte)((sw.grounded ? Snap.GROUND : 0) | (me.flip.on ? Snap.FLIP : 0) | (sw.vaulting > 0f ? Snap.VAULT : 0) | (sw.wallRun != Vector3.zero ? Snap.RUN : 0) | (int)me.flip.kind * Snap.KINDS);
            for (int i = 0; i < 2; i++)
            {
                Snap.Hand h = s.hands[i]; Ctl c = ctl[i]; bool touch = sw.handN[i] != Vector3.zero;
                h.at = c.grip.o; h.turn = c.grip.b.Quat(); h.trigger = c.trigger; h.squeeze = c.squeeze; h.touch = sw.grabbing[i] ? sw.grabAt[i] : sw.handAt[i];
                h.bits = (byte)((c.live ? 1 : 0) | (sw.grabbing[i] ? 2 : 0) | (touch ? 4 : 0));
                Snap.Line l = s.lines[i]; SwingLine from = sw.lines[i]; l.state = from.state; l.pivots.Clear();
                l.tip = from.tip; l.normal = from.normal; l.tension = from.tension; l.reel = Mathf.Clamp(from.reel, -1000f, 1000f);
                if (from.state == LineState.Attached) { l.pivots.AddRange(from.pivots); l.slack = Mathf.Max(0f, from.FreeLength - G.Dist(from.Pivot, me.Palm(i))); }
            }
        }
    }
}
