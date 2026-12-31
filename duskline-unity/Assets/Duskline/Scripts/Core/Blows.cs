namespace Duskline
{
    using System; using UnityEngine;

    /// Their blows, for real: what hits you is the hand and the weapon you see, as hard as it was moving. What you hold can stop it. Empty hands stop nothing.
    public partial class Fight
    {
        // shortcut: the big one and whoever throws still hit along a path, bring them in when their own fights change over
        bool Real(Foe f) => pure && f.body != null && !f.heavy;
        static float Long(Foe f) => (Blade(f) ? 0.72f : Baton(f) ? 0.60f : 0f) * f.Scale;
        /// The arm this blow comes with.
        static int Arm(Foe f) => f.kind == FoeKind.Shield && f.gear ? 0 : f.move == Move.Slash && (Blade(f) || Baton(f)) || f.move == Move.Shoot || f.move == Move.Toss ? 1 : f.side;

        /// What is in his fist hangs on his wrist: turned with so much strength and no more, so it comes late and swings on. Without the wrist it drops.
        void Grasp(Foe f, float dt)
        {
            Vector3 hand = f.body.p[Flesh.FIST + 1], want; float tight = f.body.firm[Flesh.FIST + 1]; bool act = f.Attacking || f.mood == Mood.Rest && f.t < 0.16f;
            if (act && (f.move == Move.Shoot || f.move == Move.Straight && f.side == 1)) want = f.aim - hand; else if (act && f.move == Move.Slash) { want = f.fist - f.pos; want.y *= 0.25f; }
            else want = f.body.Chest * (f.kind == FoeKind.Cutter ? new Vector3(-0.25f, 0.75f, -0.6f) : f.kind == FoeKind.Baton ? new Vector3(-0.35f, 0.65f, -0.7f) : f.kind == FoeKind.Spotter ? new Vector3(-0.35f, -0.25f, -0.9f) : new Vector3(-0.1f, -0.75f, -0.65f));
            want = G.Norm(G.Lerp(G.Down, G.Norm(want), f.Up ? tight : Mathf.Max(tight, 0.4f))); if (f.stick == Vector3.zero) { f.stick = f.point = want; f.wring = Vector3.zero; }
            Vector3 Turning(Vector3 a, Vector3 b) { Vector3 c = G.Cross(a, b); float s = G.Len(c); return s < 1e-6f ? Vector3.zero : c * (Mathf.Atan2(s, G.Dot(a, b)) / s); }
            if (dt <= 0f) return; float wrist = (f.kind == FoeKind.Baton || f.kind == FoeKind.Spotter ? 420f : 600f) * (0.15f + 0.85f * tight);
            f.wring = Vector3.MoveTowards(f.wring, G.Limit(Turning(f.point, want) / dt, 18f) + Turning(f.stick, want) * 22f, wrist * dt); f.point = want; f.stick = G.Norm(f.stick + G.Cross(f.wring, f.stick) * dt);
        }

        /// slowed: their time. dt: yours.
        void Blows(float slowed, float dt, Swinger p)
        {
            foreach (Foe f in foes)
            {
                f.real = Real(f); if (!f.real) continue; bool fresh = f.stick == Vector3.zero; Grasp(f, slowed); int s = Arm(f); bool shield = f.kind == FoeKind.Shield && f.gear;
                Vector3 hand = f.body.p[Flesh.FIST + s] + (shield ? f.Ahead * 0.06f : Vector3.zero), tip = hand + (s == 1 ? f.stick * Long(f) : Vector3.zero), a0 = f.handWas, b0 = f.tipWas; f.handWas = hand; f.tipWas = tip;
                bool on = f.mood == Mood.Strike || f.mood == Mood.Rest && f.t < 0.10f; if (f.trying && !on) { f.trying = false; if (f.mood == Mood.Rest && G.Dist(f.aim, head) < 1.5f) { f.open = 1f; Tell(Hit.Dodge, f.Middle, 1f, f); } }          // it went past you, and you were there: now is your chance
                if (fresh || !f.trying || slowed <= 0f || G.Dist(a0, hand) > 1f) continue; float r = shield ? 0.20f : s == 1 && Long(f) > 0f ? 0.045f : 0.07f; int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(G.Dist(a0, hand), G.Dist(b0, tip)) / 0.04f), 1, 12);
                for (int q = 1; q <= n && f.trying; q++)
                {
                    float k = (float)q / n; Vector3 a = G.Lerp(a0, hand, k), b = G.Lerp(b0, tip, k), step = (head - _headWas) * (1f - k);
                    if (Parry(f, a, b, s, r, k, p, out int by, out Vector3 at, out float along)) { Vector3 v = G.Lerp(hand - a0, tip - b0, along) / slowed; Stopped(f, s, v); f.open = 1f; Tell(Hit.Clang, at, Mathf.Clamp01(G.Len(v) / 10f), f, by); Lose(by, v * 0.3f); break; }
                    Foe mate = foes.Find(g => g != f && g.Up && g.body != null && G.Dist(g.Middle, a) < 1.6f && Near(g, a, b, out _, out _) < r); if (mate != null) { Vector3 v = (tip - b0) / slowed; if (G.Len(v) > 3f) { Near(mate, a, b, out _, out Vector3 there); Harm(mate, Way(f).hurt * 0.4f, G.Limit(v, 8f) * 0.3f, -1, there); Tell(Hit.Slam, there, 0.4f, mate); trace?.Invoke($"hits his own: {f.kind} {mate.kind}"); Stopped(f, s, v); break; } }          // mind your friends
                    if (!Touches(a + step, b + step, r)) continue;
                    Vector3 way = G.Lerp(hand - a0, tip - b0, G.Dist(a, b) > 0.01f ? Mathf.Clamp01(G.Dist(a, G.OnSegment(head, a, b)) / G.Dist(a, b)) : 0f) / slowed; float speed = G.Len(way); if (speed < 2f) continue; float drive = f.body.firm[Flesh.FIST + s];          // only leaning on you. drive: an arm that was hit has little behind it
                    if (shield && _safe <= 0f) { Vector3 d = head - f.pos; d.y = 0f; _shove = G.Norm(d) * 7f; } Hurt(f, Way(f).hurt * Mathf.Clamp(speed / Clean(f) * drive * drive, 0.1f, 1.25f), G.OnSegment(head, a, b)); trace?.Invoke($"hits you: {f.kind} {f.move}, {speed:0.0} m/s"); Stopped(f, s, way);
                }
            }
        }
        /// How fast it is when nothing went wrong with it.
        static float Clean(Foe f) => f.kind == FoeKind.Shield && f.gear ? 9f : f.move == Move.Slash ? Blade(f) ? 16f : 11f : Blade(f) ? 3.5f : Baton(f) ? 6f : 6.5f;

        /// It met something hard: it comes back off it, and that was that blow.
        void Stopped(Foe f, int s, Vector3 v) { f.landed = true; f.trying = false; f.body.v[Flesh.FIST + s] = G.Limit(v, 10f) * -0.35f; f.body.firm[Flesh.FIST + s] = Mathf.Min(f.body.firm[Flesh.FIST + s], 0.35f); f.body.firm[Flesh.ELB + s] = Mathf.Min(f.body.firm[Flesh.ELB + s], 0.6f); f.wring *= -0.4f; f.offV = G.Limit(v, 10f) * -0.25f; f.off = f.body.p[Flesh.FIST + s] - f.pos; }

        /// Is something you hold in the way of his weapon, his fist or the arm behind it?
        bool Parry(Foe f, Vector3 a, Vector3 b, int s, float r, float k, Swinger p, out int by, out Vector3 at, out float along)
        {
            for (by = 0; by < 2; by++)
            {
                if (hold[by] == null || !_armed[by]) continue; Size(hold[by], out float len, out float thick, out _); Vector3 u = G.Lerp(_posWas + _butt[by], p.pos + _at[by], k), w = G.Lerp(_posWas + _tip[by], p.pos + _at[by] + Out(by) * len, k); float near = thick + r + 0.08f;          // a little more than it is: you can hardly judge it better than that in a headset
               
                G.Closest(a, b, u, w, out Vector3 x, out Vector3 y); along = G.Dist(a, b) > 0.01f ? G.Dist(a, x) / G.Dist(a, b) : 0f; at = G.Lerp(x, y, 0.5f); if (G.Dist(x, y) < near) return true;
                G.Closest(f.body.p[Flesh.ELB + s], a, u, w, out x, out y); along = 0f; at = G.Lerp(x, y, 0.5f); if (G.Dist(x, y) < near) return true;
            }
            at = a; along = 0f; by = 0; return false;
        }
        /// A bullet, and something you hold in the way of it.
        bool Shelter(Vector3 a, Vector3 b, Swinger p, out int by, out Vector3 at)
        {
            for (by = 0; by < 2; by++) { if (hold[by] == null || !_armed[by]) continue; Size(hold[by], out float len, out float thick, out _); Vector3 u = p.pos + _at[by]; G.Closest(a, b, u, u + Out(by) * len, out Vector3 x, out at); if (G.Dist(x, at) < thick + 0.03f) return true; }
            at = a; by = 0; return false;
        }
    }
}
