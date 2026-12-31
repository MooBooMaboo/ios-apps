using UnityEngine;

namespace Duskline
{
    public enum Opening { None, Face, Belly, SideRight, SideLeft, Under, Wide, Spent }

    public readonly struct OpenPose
    {
        public readonly Vector3 left, right, nod; public readonly float bend, crouch, twist, roll, spring;
        OpenPose(Vector3 left, Vector3 right, float bend, float crouch, float twist, float roll, Vector3 nod, float spring) { this.left = left; this.right = right; this.bend = bend; this.crouch = crouch; this.twist = twist; this.roll = roll; this.nod = nod; this.spring = spring; }
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public static OpenPose For(Opening o, float t)
        {
            switch (o)
            {
                case Opening.Face: return new OpenPose(V(-0.13f, 1.03f, -0.26f), V(0.13f, 1.03f, -0.26f), 0.05f, 0.04f, 0f, 0f, V(0f, 0.02f, -0.05f), 24f);
                case Opening.Belly: return new OpenPose(V(-0.09f, 1.58f, -0.24f), V(0.09f, 1.58f, -0.24f), 0.10f, 0.03f, 0f, 0f, V(0f, 0f, 0.02f), 24f);
                case Opening.SideRight: return new OpenPose(V(-0.46f, 0.86f, 0.04f), V(0.08f, 1.56f, -0.26f), -0.05f, 0.07f, 0.30f, 0.18f, V(0f, 0f, 0f), 24f);
                case Opening.SideLeft: return new OpenPose(V(-0.08f, 1.56f, -0.26f), V(0.46f, 0.86f, 0.04f), -0.05f, 0.07f, -0.30f, -0.18f, V(0f, 0f, 0f), 24f);
                case Opening.Under: return new OpenPose(V(-0.08f, 1.00f, -0.34f), V(0.08f, 0.96f, -0.34f), -0.65f, 0.14f, 0f, 0f, V(0f, -0.04f, -0.05f), 24f);
                case Opening.Wide: return new OpenPose(V(-0.56f, 1.40f, -0.02f), V(0.56f, 1.40f, -0.02f), 0.18f, 0.03f, 0f, 0f, V(0f, 0f, 0.03f), 24f);
                case Opening.Spent: return new OpenPose(V(-0.24f, 0.66f, -0.16f), V(0.24f, 0.66f, -0.16f), -0.32f, 0.27f, 0f, 0.13f * Mathf.Sin(t * 1.9f), V(0.07f * Mathf.Sin(t * 1.9f + 0.7f), -0.04f, -0.04f + 0.03f * Mathf.Cos(t * 1.9f)), 18f);
                default: return new OpenPose(V(-0.15f, 1.33f, -0.40f), V(0.16f, 1.27f, -0.30f), -0.07f, 0.045f, 0.22f, 0f, Vector3.zero, 12f);
            }
        }
    }

    public partial class Fight
    {
        public bool free; public Opening[] practice;
        const float INTO = 1f, ELSE = 0.6f, TOUGH = 75f, APART = 0.6f, REST = 0.5f, SOONEST = 0.25f, LATEST = 0.60f, SHOWS = 6f, FIRMER = 0.30f, UPRIGHT = 0.35f, GETS_UP = 0.75f, RECOVERS = 7f, CLEARS = 0.40f, HOOKS = 0.85f;
        float _landedAt = -9f, _blewAt = -9f; bool _acting;

        void ClearOpenings() { _landedAt = _blewAt = -9f; _acting = false; ClearHandoff(); }

        public static Swing Asks(Opening o) => o == Opening.Face || o == Opening.Belly ? Swing.Jab : o == Opening.SideRight ? Swing.Left : o == Opening.SideLeft ? Swing.Right : o == Opening.Under ? Swing.Upper : o == Opening.Wide ? Swing.Both : o == Opening.Spent ? Swing.Last : Swing.Any;
        static bool Side(Opening o) => o == Opening.SideRight || o == Opening.SideLeft;

        void Show(Foe f, Opening o)
        {
            if (f.Attacking) o = Opening.None; f.sides = Side(o) ? Side(f.opening) ? f.sides + 1 : 1 : 0; if (o != Opening.None) f.showed = o; f.opening = o; f.opened = 0f; if (f == mark || f == _to) { ask = 0f; _miss = 0; }
        }

        public static Opening After(Opening was, int hand, int sides, float k)
        {
            Opening away = hand == 0 ? Opening.SideRight : Opening.SideLeft;
            switch (was)
            {
                case Opening.Face: return k < 0.6f ? Opening.Belly : away;
                case Opening.Belly: return k < 0.7f ? Opening.Under : away;
                case Opening.Under: return k < 0.6f ? Opening.Wide : Opening.Face;
                case Opening.SideRight: case Opening.SideLeft:
                    if (sides > 1) return k < 0.6f ? Opening.Belly : Opening.Wide;
                    return k < 0.5f ? was == Opening.SideRight ? Opening.SideLeft : Opening.SideRight : k < 0.8f ? Opening.Belly : Opening.Wide;
                default: return Opening.Face;
            }
        }

        Opening Drilled(Opening was) => practice[(System.Array.IndexOf(practice, was) + 1) % practice.Length];

        bool Opens(Foe f) => f.Up && !f.Flies && !f.beaten && !f.Attacking && !f.parry && f.act == null && f.stun <= 0f && f.bound <= 0f && f.rise >= UPRIGHT;

        void Openings(float dt)
        {
            if (_owes != null && !Repaid(_owes)) { if (_to == _owes) _to = null; _owes = null; }
            Company(dt); bool acting = foes.Exists(e => e.act != null); if (_acting && !acting) { _gap = Mathf.Max(_gap, REST); _safe = Mathf.Max(_safe, REST); } _acting = acting; Foe cue = Cue;
            foreach (Foe e in foes)
            {
                e.opened += dt; bool can = Opens(e), mine = can && (practice != null || e == mark || e == _to || Repaid(e) || e == cue && Spent(e));
                if (!can) e.opening = Opening.None;
                else if (mine)
                {
                    if (Spent(e)) { if (e.opening != Opening.Spent) Show(e, Opening.Spent); }
                    else if (practice != null && e.opening != Opening.None && System.Array.IndexOf(practice, e.opening) < 0) Show(e, practice[0]);
                    else if (e.opening == Opening.None && (e == _to || beat > 0 || practice != null)) Show(e, practice != null ? practice[0] : e == _to && e.showed != Opening.Belly || e.showed == Opening.Face ? Opening.Belly : Opening.Face);
                }
                e.dazed = Mathf.MoveTowards(e.dazed, mine && e.opening != Opening.None ? 1f : 0f, dt * SHOWS); if (e.dazed <= 0f) e.opening = Opening.None;
            }
            Foe f = _to ?? (mark != null && mark.Up ? mark : locked); Opening o = f == null ? Opening.None : f.opening;
            due = o != Opening.None ? Asks(o) : beat > 0 ? Swing.Jab : Swing.Any; low = o == Opening.Belly;
        }

        bool Into(int i, Foe f, Part where, Vector3 at, Vector3 way, Swing how)
        {
            if (_miss > 1 && ask > 0.9f) return true;
            if (f.opening == Opening.Face) return where == Part.Head || at.y > f.pos.y + f.calm[1].y - 0.06f;
            if (f.opening == Opening.Belly) return where == Part.Body && at.y < f.pos.y + f.calm[1].y + 0.03f;
            return Fits(i, way, f, how, Asks(f.opening));
        }

        void FreeHit(int i, Foe f, Part where, Vector3 at, Vector3 way, Swinger p, Swing how)
        {
            if (f.parry) { Turned(f, i, way, true, p); return; }
            bool stands = f.Up && !f.Flies && !f.beaten, paid = stands && Repaid(f), last = stands && Spent(f), first = stands && f.opening == Opening.None, passed = stands && f == To && _owes != f, on = stands && (paid || last || first || Into(i, f, where, at, way, how)); Opening was = f.opening;
            trace?.Invoke($"free {beat}: {was}, went {how} at {where}, hand {i}, {(on ? "in" : "other")}, {_peak[i]:0.0} m/s, {ask:0.00} s");
            if (stands) { Take(f); _to = null; } _string = WAITS; _lastHand = i;
            if (on && passed) { passes++; tempo.Gain(5f); Tell(Hit.Flow, at, Mathf.Min(1f, passes / 5f), f, i, way); }
            if (paid) Repay(i, f, at, way);
            float since = _clock - _landedAt; _landedAt = _clock; if (since >= SOONEST && since <= LATEST) { tempo.Gain(2f); Tell(Hit.Timed, at, Mathf.Min(1f, beat / 7f), f, i, way); }
            if (last) { Ending(i, f, at, way, p, how); return; }
            Struck(i, f, where, at, way, p, _peak[i], 1f, (on ? INTO : ELSE) * (f.tied ? 1.25f : 1f) * (paid ? REPAY : 1f) * Hard, f.mood != Mood.Down || Lone(f)); beat++; tempo.Gain(on ? 3f : 1f);
            if (!stands || f.beaten || !f.Up) return; Jolt(f, i, where, at, how, _peak[i], on);
            f.struck = 1.2f; if (!on) { if (ask > SOON) _miss++; return; }
            if (!first) { _stop = Mathf.Max(_stop, 0.07f); Tell(Hit.Along, at, Mathf.Min(1f, beat / 7f), f, i, way, Asks(was)); }
            if (how == Swing.Upper || was == Opening.Under) f.body.Hit(at, G.Up * 3f, 0.3f);
            if (Spent(f)) { Show(f, Opening.Spent); return; }
            if (was != Opening.Wide) { if (f.bound <= 0f) Show(f, practice != null ? Drilled(was) : After(was, i, f.sides, (float)_r.Next())); return; }
            _rest[0] = Mathf.Max(_rest[0], 0.3f); _rest[1] = Mathf.Max(_rest[1], 0.3f);
            if (Other(f) != null) { Show(f, Opening.None); Knocks(f); Pass(f); return; }
            f.body.Hit(at, way * 5f, 0.5f); f.vel = Where(f, Swing.Both) * 2.6f; f.Turn(Mood.Reel); f.cool = Mathf.Max(f.cool, 0.6f); Show(f, practice != null ? Drilled(was) : Opening.Face);
        }

        float Goes(int i, Foe f, Vector3 hand)
        {
            if (!free) return hand.y; Vector3 d = Went(i, 0.14f), to = f.Middle - hand; to.y = 0f; float flat = G.Flat(d); if (flat < 0.4f * G.Len(d) || flat < 0.02f) return hand.y;
            return hand.y + Mathf.Clamp(d.y / flat * Mathf.Clamp(G.Len(to) - 0.15f, 0f, 0.5f), -0.35f, 0.35f);
        }

        bool Early(Foe f, float left)
        {
            if (_clock - _blewAt + left < APART) return true;
            foreach (Foe e in foes) if (e != f && e.mood == Mood.Wind && e.locked && Mathf.Abs(Way(e).wind - e.t - left) < APART) return true;
            return false;
        }

        public bool Shows(Foe f, out Vector3 at, out Vector3 way, out float size)
        {
            at = way = Vector3.zero; size = 0.12f * f.Scale; if (f.body == null || !f.Up) return false;
            Vector3[] j = f.body.p; Basis c = f.body.Chest; float s = f.Scale; Vector3 ahead = c.z * -1f, face = f.Ahead, top = (j[Flesh.SHO] + j[Flesh.SHO + 1]) * 0.5f, hips = (j[Flesh.HIP] + j[Flesh.HIP + 1]) * 0.5f;
            switch (f.opening)
            {
                case Opening.Face: at = j[Flesh.HEAD] + face * (0.115f * s); way = face; return true;
                case Opening.Belly: at = G.Lerp(top, hips, 0.55f) + ahead * (0.16f * s); way = ahead; size *= 1.2f; return true;
                case Opening.SideRight: case Opening.SideLeft:
                    int k = f.opening == Opening.SideRight ? 0 : 1; Vector3 side = c.x * (k == 0 ? -1f : 1f); at = G.Lerp(j[Flesh.SHO + k], j[Flesh.HIP + k], 0.36f) + ahead * (0.13f * s) - side * (0.05f * s); way = G.Norm(ahead + side * 0.4f); return true;
                case Opening.Under: at = j[Flesh.HEAD] + face * (0.12f * s) + G.Up * (0.06f * s); way = face; return true;
                case Opening.Wide: at = G.Lerp(top, hips, 0.25f) + ahead * (0.16f * s); way = ahead; size *= 1.7f; return true;
                case Opening.Spent: at = G.Lerp(top, hips, 0.2f); way = face; size *= 4f; return true;
            }
            return false;
        }
    }
}
