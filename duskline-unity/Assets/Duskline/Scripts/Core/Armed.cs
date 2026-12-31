using UnityEngine;

namespace Duskline
{
    /// What you hold in your hand: taken off somebody with a web or picked up, and thrown by letting go. It is no weapon to keep: one hit or one block and it is out of your hand. You fight with your fists.
    public partial class Fight
    {
        public readonly Thing[] hold = new Thing[2]; readonly Vector3[] _butt = new Vector3[2], _tip = new Vector3[2]; readonly float[] _shut = new float[2]; readonly bool[] _armed = new bool[2];

        const float FLICK = 0.6f;          // only your wrist behind it: that much of the speed counts
        /// Everything but a knife, and nothing you would need both arms for.
        static bool Held(Thing t) => !t.heavy && t.radius < 0.45f && t.look != 0 && t.look != 1 && t.look != 10 + (int)FoeKind.Cutter;
        /// How far it sticks out of your hand, how thick it is, and how much more it does than a bare fist.
        static void Size(Thing t, out float len, out float thick, out float weight)
        {
            FoeKind k = t.look >= 10 ? (FoeKind)(t.look - 10) : FoeKind.Runner; bool shield = k == FoeKind.Shield;
            len = shield ? 0f : k == FoeKind.Baton ? 0.60f : k == FoeKind.Spotter ? 0.55f : t.look == Thing.BOTTLE ? 0.22f : 0.14f; thick = shield ? 0.24f : 0.04f; weight = shield || k == FoeKind.Spotter ? 1.7f : k == FoeKind.Baton ? 1.6f : k == FoeKind.Gunner ? 1.2f : 1.4f;
        }
        /// A stick stands up out of your fist, a gun and a shield look where you point.
        static bool Points(Thing t) => t.look == 10 + (int)FoeKind.Gunner || t.look == 10 + (int)FoeKind.Spotter || t.look == 10 + (int)FoeKind.Shield;
        Vector3 Axis(Thing t, int i, HandInput h) => Points(t) ? _dir[i] : Tube(i, h);
        /// Out of the top of a closed hand, past the thumb.
        Vector3 Tube(int i, HandInput h) => h.turn.z == Vector3.zero ? G.Norm(_dir[i] + G.Up * 0.9f) : h.turn.z * -1f;

        /// Squeeze next to something, or with your web on it, and you have it. It stays for as long as you squeeze. True: this hand is busy with it.
        bool Arm(int i, HandInput h, Vector3 at, Swinger p)
        {
            bool shut = h.reel || _reel[i]; _shut[i] = shut ? _shut[i] + _step : 0f; Thing t = hold[i];
            if (t != null)
            {
                _reel[i] = false; if (shut) { h.reel = false; return true; }
                hold[i] = null; t.mine = false; t.mark = null; t.age = 1f; Vector3 v = _armed[i] && G.Len(_fling[i]) > G.Len(h.vel) ? _fling[i] : h.vel; t.hot = G.Len(v) > 1.5f; t.vel = p.vel + v * 1.7f; if (t.hot) { _used[i] = _began[i]; _rest[i] = Mathf.Max(_rest[i], 0.3f); Tell(Hit.Throw, at, 1f, null, i); } return true;          // that swing was the throw: it does not take you along
            }
            if (!shut || p.grabbing[i] || p.lines[i].state != LineState.Idle) return false;
            float best = float.PositiveInfinity; foreach (Thing q in things) { bool roped = on[i] == q; if (q.mine || !Held(q) || !roped && _shut[i] > 0.4f) continue; float d = G.Dist(q.pos, at) - Mathf.Min(q.radius, 0.2f); if (d < (roped ? 0.45f : 0.25f) && d < best) { best = d; t = q; } }
            if (t == null) return false;
            lines[i].Release(); on[i] = null; hold[i] = t; _armed[i] = false; t.mine = true; t.ground = t.hot = t.spent = t.caught = false; t.held = t.from = t.mark = null; t.vel = Vector3.zero; _reel[i] = h.reel = false; Tell(Hit.Grab, at, 0.8f, null, i); return true;
        }

        // --- weight ------------------------------------------------------------------------------------------------------------

        // Where it is (from your feet), how it is turned, and how fast both change. fling: how fast it was a moment ago, because everybody lets go a little late. wish: how your hand wants it turned. twist: how far the glove is turned to stay on it.
        readonly Vector3[] _at = new Vector3[2], _go = new Vector3[2], _spin = new Vector3[2], _hand = new Vector3[2], _fling = new Vector3[2]; readonly Basis[] _turn = { Basis.Identity, Basis.Identity }, _wish = { Basis.Identity, Basis.Identity }; public readonly Basis[] twist = { Basis.Identity, Basis.Identity };
        /// What your arm (m/s²) and your wrist (rad/s²) can do with it.
        static void Strength(Thing t, out float arm, out float wrist) { FoeKind k = t.look >= 10 ? (FoeKind)(t.look - 10) : FoeKind.Runner; arm = k == FoeKind.Shield ? 55f : k == FoeKind.Spotter ? 75f : k == FoeKind.Baton ? 120f : 260f; wrist = k == FoeKind.Shield ? 70f : k == FoeKind.Spotter ? 90f : k == FoeKind.Baton ? 240f : 800f; }
        /// The turn that takes a to b: an axis times radians.
        static Vector3 Between(in Basis a, in Basis b) { Quaternion q = (b * a.Inverse()).Quat(); if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w); var v = new Vector3(q.x, q.y, q.z); float l = G.Len(v); return l < 1e-6f ? Vector3.zero : v * (2f * Mathf.Atan2(l, q.w) / l); }
        static Basis Turned(Basis b, Vector3 by) { float l = G.Len(by); if (l < 1e-6f) return b; b = new Basis(by / l, l) * b; Vector3 z = G.Norm(b.z), x = G.Norm(G.Cross(b.y, z)); return new Basis(x, G.Cross(z, x), z); }          // squared up every time, or rounding stretches it
        Vector3 Out(int i) => _turn[i].z * -1f;
        /// The two ends of what this hand holds.
        public Vector3 Butt(int i) => palm[i]; public Vector3 Tip(int i) { if (hold[i] == null) return palm[i]; Size(hold[i], out float len, out _, out _); return palm[i] + Out(i) * len; }

        /// Your hand pulls it along, with only so much strength: the heavier it is, the later it starts and the later it stops.
        void Haul(float dt, Controls c)
        {
            for (int i = 0; i < 2; i++)
            {
                Thing t = hold[i]; HandInput h = c.hands[i]; twist[i] = Basis.Identity; if (t == null) { _armed[i] = false; continue; }
                Vector3 z = Axis(t, i, h) * -1f, x = G.Norm(G.Cross(Points(t) ? Tube(i, h) : _dir[i], z)); if (x == Vector3.zero) x = G.Right; var wish = new Basis(x, G.Cross(z, x), z);
                if (!_armed[i]) { _armed[i] = true; _at[i] = _hand[i] = _butt[i] = h.pos; _go[i] = _fling[i] = h.vel; _spin[i] = Vector3.zero; _turn[i] = _wish[i] = wish; Size(t, out float len, out _, out _); _tip[i] = h.pos + Out(i) * len; }
                if (dt <= 0f) continue; Strength(t, out float arm, out float wrist); const float BACK = 25f, LATE = 0.14f, BENT = 0.8f;
                _go[i] = Vector3.MoveTowards(_go[i], (h.pos - _hand[i]) / dt + (_hand[i] - _at[i]) * BACK, arm * dt); _at[i] = h.pos + G.Limit(_at[i] + _go[i] * dt - h.pos, LATE); _hand[i] = h.pos; _fling[i] = G.Len(_go[i]) > G.Len(_fling[i]) ? _go[i] : Vector3.MoveTowards(_fling[i], _go[i], 25f * dt);
                _spin[i] = Vector3.MoveTowards(_spin[i], Between(_wish[i], wish) / dt + Between(_turn[i], _wish[i]) * BACK, wrist * dt); _turn[i] = Turned(_turn[i], _spin[i] * dt); _wish[i] = wish;
                Vector3 late = Between(_turn[i], wish); float far = G.Len(late); if (far > BENT) _turn[i] = Turned(_turn[i], late * (1f - BENT / far)); twist[i] = _turn[i] * wish.Inverse();
            }
        }

        /// Where it ended up, once everybody in the way has been met.
        void Carry(int i, Swinger p)
        {
            Thing t = hold[i]; if (t == null) return; Size(t, out float len, out _, out _); _butt[i] = palm[i] - p.pos; _tip[i] = _butt[i] + Out(i) * len;
            t.was = t.pos; t.turn = _turn[i]; t.pos = palm[i]; if (t.look == Thing.BOTTLE) { t.pos += Out(i) * 0.12f; t.turn *= new Basis(G.Right, Mathf.PI * 0.5f); } else if (t.look == Thing.BRICK) t.turn *= new Basis(G.Up, Mathf.PI * 0.5f);
        }
        /// It hit something, or stopped something: that knocks it out of your hand. off: which way it goes.
        void Lose(int i, Vector3 off) { Thing t = hold[i]; if (t == null) return; hold[i] = null; _armed[i] = false; t.mine = t.hot = false; t.mark = null; t.age = 1f; t.vel = _drift / Mathf.Max(_step, 1e-3f) + G.Limit(off, 3f) + G.Up * 2.5f; Tell(Hit.Clang, t.pos, 0.3f, null, i); }

        /// What you hold meets somebody: as hard as that end of it was moving, and as heavy as it is.
        void Wield(float dt, Swinger p)
        {
            for (int i = 0; i < 2; i++)
            {
                Thing t = hold[i]; if (t == null || dt <= 0f || !_armed[i]) continue;
                Size(t, out float len, out float thick, out float weight); Vector3 a0 = _butt[i], b0 = _tip[i], butt = _at[i], tip = butt + Out(i) * len, v0 = _go[i], v1 = v0 + G.Cross(_spin[i], Out(i) * len);
                float back = Mathf.Min(G.Dot(v0, _way[i]), G.Dot(v1, _way[i])); if (G.Len(v1) < 1f || back < -1.5f) _rest[i] = Mathf.Min(_rest[i], 0f);
                if (Mathf.Max(G.Len(v0), G.Len(v1)) < 1.8f || _rest[i] > 0f || p.grabbing[i]) continue;
                int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(G.Dist(a0, butt), G.Dist(b0, tip)) / 0.07f), 1, 6);
                for (int s = 1; s <= n && _rest[i] <= 0f; s++) foreach (Foe f in foes)
                {
                    Vector3 a = p.pos + G.Lerp(a0, butt, (float)s / n), b = p.pos + G.Lerp(b0, tip, (float)s / n); if (f.mood == Mood.Out || G.Dist(a, f.Middle) > 1.3f * f.Scale + len) continue;
                    if (Near(f, a, b, out Part where, out Vector3 at) > thick) continue; Vector3 v = v0 + (v1 - v0) * (FLICK * (len > 0f ? G.Dist(a, at) / len : 0f)); float speed = G.Len(v); if (speed < 1.8f) continue;
                    Vector3 way = v / speed; if (f.mood == Mood.Down && way.y > -0.3f || G.Dot(way, (f.Flies ? f.pos : where == Part.Head ? f.body.p[Flesh.HEAD] : f.body.Middle) - at) < -0.1f) continue;
                    _rest[i] = 0.35f; _way[i] = way; float k = Mathf.Clamp01((speed - 1.5f) / 4.5f); if (where != Part.Legs && Bounce(i, f, at, way, k)) { Lose(i, way * -3f); break; }
                    if (f == up || f.Flies) Smack(i, f, where, at, way, k, p, How(i, way, f)); else if (Spent(f) && f.Up && !f.beaten && f.act == null && speed > 1.5f) Ending(i, f, at, way, p, How(i, way, f)); else Struck(i, f, where, at, way, p, speed, weight); if (speed > 3f) Lose(i, way * -2f); break;
                }
            }
        }
    }
}
