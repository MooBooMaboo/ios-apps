using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    public enum LineState { Idle, Flying, Attached }
    public enum LineEvent { Fire, Miss, Attach, Release, Wrap }

    /// Something a line can stick to.
    public struct Pick
    {
        public bool ok, assisted;
        public Vector3 point, normal;
        public int key;                       // car or train, -1 for the city
        public static readonly Pick None = new Pick { key = -1 };
    }

    /// One swing line: flight, attachment, wrapping round building edges, winch length.
    public class SwingLine
    {
        readonly SolidWorld world;
        public LineState state = LineState.Idle;
        public readonly List<Vector3> pivots = new List<Vector3>();     // [anchor, corner, corner...]; you swing from the last one
        readonly List<Vector3> outs = new List<Vector3>();              // for each corner, the direction away from its building
        public float fixedLen;                // line lying between pivots
        public float length;                  // total line paid out
        public float tension, reel, yank, zip;  // zip: seconds of hard pull left
        public bool taut, slip;
        public float age;                     // seconds in the current state
        public Vector3 tip, target, normal = new Vector3(0, 1, 0);
        public int key = -1;                  // the car or train it is stuck to, -1 for the city
        Vector3 local;                        // and where on it
        public readonly List<LineEvent> events = new List<LineEvent>();

        // Solver scratch, filled by Swinger
        internal Vector3 n, k;
        internal float km = 1f, stretch, handSpeed, impulse;
        internal float tug;                   // how far the arm has pulled hard, metres

        public SwingLine(SolidWorld w) { world = w; }

        public Vector3 Pivot => pivots[pivots.Count - 1];
        public float FreeLength => length - fixedLen;

        public void Fire(Vector3 from, Vector3 point, Vector3 face, int on = -1)
        {
            key = world.movers != null ? on : -1;
            if (key >= 0) local = point + face * T.PAD - world.movers.Origin(key);
            state = LineState.Flying; age = 0f;
            tip = from; normal = face; target = point + face * T.PAD;
            events.Add(LineEvent.Fire);
        }

        public void Miss(Vector3 from) { tip = from; events.Add(LineEvent.Miss); }

        public void Release()
        {
            if (state == LineState.Attached) events.Add(LineEvent.Release);
            state = LineState.Idle; key = -1;
            pivots.Clear(); outs.Clear();
            fixedLen = tension = reel = yank = zip = tug = age = 0f; taut = slip = false;
        }

        public void Fly(float dt, Vector3 hand)
        {
            age += dt;
            Vector3 d = target - tip; float left = G.Len(d);
            if (left > T.SHOT_SPEED * dt) { tip += d * (T.SHOT_SPEED * dt / left); return; }
            tip = target; state = LineState.Attached; age = 0f;
            pivots.Clear(); pivots.Add(target); outs.Clear(); outs.Add(Vector3.zero);
            fixedLen = 0f; length = G.Dist(hand, target);
            events.Add(LineEvent.Attach);
        }

        /// Stuck to something that drives? Go with it. False when it is gone.
        public bool Carry()
        {
            if (key < 0 || state == LineState.Idle) return true;
            Vector3 p = world.movers.Origin(key) + local;
            if (state == LineState.Flying)
            {
                if (G.Dist2(p, target) > 25f) return false;
                target = p; return true;
            }
            if (G.Dist2(p, pivots[0]) > 25f) return false;
            if (pivots.Count > 1) fixedLen += G.Dist(p, pivots[1]) - G.Dist(pivots[0], pivots[1]);
            pivots[0] = p;
            return true;
        }

        public Vector3 Pull() => key >= 0 && pivots.Count == 1 ? world.movers.Velocity(key) : Vector3.zero;

        /// Corners slide along their edges when the far end moves, so find them afresh.
        public void Rethread(Vector3 hand)
        {
            if (key < 0 || state != LineState.Attached || pivots.Count < 2) return;
            int had = pivots.Count, heard = events.Count;
            pivots.RemoveRange(1, pivots.Count - 1); outs.RemoveRange(1, outs.Count - 1);
            fixedLen = 0f;
            Wrap(hand);
            if (pivots.Count <= had && events.Count > heard) events.RemoveRange(heard, events.Count - heard);
        }

        /// Start over from a line that already lies somewhere, to find the way on from there.
        internal void Lay(List<Vector3> path)
        {
            Release(); state = LineState.Attached; age = length = 0f;
            foreach (Vector3 p in path) { if (pivots.Count > 0) fixedLen += G.Dist(Pivot, p); pivots.Add(p); outs.Add(Vector3.zero); }
        }

        internal bool Blocked(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; float l = G.Len(d);
            return l >= 0.2f && world.Raycast(a, d / l, l - 0.12f);
        }

        /// Bend round a corner when a building gets in the way, straighten when it clears.
        /// False means the line is hopelessly tangled and should be dropped.
        public bool Wrap(Vector3 hand)
        {
            if (pivots.Count > 1 && outs[outs.Count - 1] != Vector3.zero)
            {
                Vector3 last = Pivot, prev = pivots[pivots.Count - 2], away = outs[outs.Count - 1];
                // The corner holds the line only while tension presses it into the building.
                Vector3 d = G.Norm(hand - last) + G.Norm(prev - last);
                float lift = Mathf.Max(d.x * G.Sign(away.x), Mathf.Max(d.y * G.Sign(away.y), d.z * G.Sign(away.z)));
                if (lift > 0.02f && !Blocked(prev, hand))
                {
                    fixedLen = pivots.Count == 2 ? 0f : fixedLen - G.Dist(last, prev);
                    pivots.RemoveAt(pivots.Count - 1); outs.RemoveAt(outs.Count - 1);
                }
            }
            for (int guard = 0; guard < 3; guard++)
            {
                Vector3 p = Pivot;
                if (!Blocked(p, hand)) return true;
                if (pivots.Count >= T.MAX_BENDS) return false;
                int on = world.hitBox;
                if (!Corner(on, p, hand, true) && !Corner(on, p, hand, false)) return true;
                for (int near = 0; near < 4 && Blocked(p, cp); near++) { on = world.hitBox; if (!Corner(on, p, cp, true) && !Corner(on, p, cp, false)) break; }      // something else stands before that corner: round that first
                float spare = Mathf.Min(FreeLength, G.Dist(cp, hand));
                fixedLen += G.Dist(cp, p);
                // Going round a corner must never yank: line that is not there yet is paid out.
                length = Mathf.Max(length, fixedLen + spare);
                pivots.Add(cp); outs.Add(co);
                events.Add(LineEvent.Wrap);
            }
            return true;
        }

        Vector3 cp, co;

        /// The edge of a box lying closest to segment a-h: nearest point into cp, outward diagonal into co.
        /// Never the edge the line already lies on, and none that is buried in the building next door. clear: only one the line can reach.
        bool Corner(int id, Vector3 a, Vector3 h, bool clear)
        {
            float best = float.PositiveInfinity;
            Vector3 lo = world.lo[id], hi = world.hi[id];
            for (int axis = 0; axis < 3; axis++)
            {
                int u = (axis + 1) % 3, v = (axis + 2) % 3;
                for (int i = 0; i < 2; i++)
                    for (int j = 0; j < 2; j++)
                    {
                        Vector3 e0 = Vector3.zero;
                        e0[axis] = lo[axis]; e0[u] = i == 0 ? lo[u] : hi[u]; e0[v] = j == 0 ? lo[v] : hi[v];
                        Vector3 e1 = e0; e1[axis] = hi[axis];
                        G.Closest(a, h, e0, e1, out Vector3 c0, out Vector3 c1);
                        float d2 = G.Dist2(c0, c1);
                        if (d2 >= best) continue;
                        Vector3 o = Vector3.zero; o[u] = i == 1 ? 1f : -1f; o[v] = j == 1 ? 1f : -1f;
                        o *= 0.70710678f; Vector3 q = c1 + o * T.PAD;
                        if (G.Dist2(q, a) < 0.0025f || world.Contains(q) || (clear && Blocked(a, q))) continue;
                        best = d2; co = o; cp = q;
                    }
            }
            return !float.IsPositiveInfinity(best);
        }

        static readonly float[] RingAngle = { 0.05f, 0.11f, 0.18f, 0.26f };
        static readonly int[] RingCount = { 6, 8, 10, 12 };

        /// Where a hand would attach if it fired now. A direct hit always wins; only a shot at open sky
        /// gets help, from a cone that prefers small corrections.
        /// all = also consider lamp posts, cars and trains.
        public static Pick Find(SolidWorld w, Vector3 from, Vector3 dir, bool assist, bool all = false)
        {
            bool hit = w.Raycast(from, dir, T.LINE_RANGE, all);
            if (all && w.movers != null && w.movers.Raycast(from, dir, hit ? w.hitT : T.LINE_RANGE))
            {
                Movers m = w.movers;
                return m.hitT > 1f ? new Pick { ok = true, point = from + dir * m.hitT, normal = m.hitN, key = m.hitKey } : Pick.None;
            }
            if (hit && w.hitT > 1f) return new Pick { ok = true, point = from + dir * w.hitT, normal = w.hitN, key = -1 };
            if (!assist) return Pick.None;
            var side = new Vector3(-dir.z, 0, dir.x);
            side = Vector3.Dot(side, side) > 1e-6f ? G.Norm(side) : G.Right;
            Vector3 up = G.Norm(G.Cross(side, dir));
            for (int ring = 0; ring < RingAngle.Length; ring++)
            {
                float ang = RingAngle[ring], best = float.PositiveInfinity;
                Pick found = Pick.None;
                for (int i = 0; i < RingCount[ring]; i++)
                {
                    float a = (float)i / RingCount[ring] * G.Tau;
                    Vector3 r = dir * Mathf.Cos(ang) + side * (Mathf.Cos(a) * Mathf.Sin(ang)) + up * (Mathf.Sin(a) * Mathf.Sin(ang));
                    if (!w.Raycast(from, r, T.LINE_RANGE) || w.hitT < 6f) continue;
                    float score = w.hitT * 0.006f + (r.y * w.hitT < 4f ? 3f : 0f);
                    if (score < best) { best = score; found = new Pick { ok = true, assisted = true, point = from + r * w.hitT, normal = w.hitN, key = -1 }; }
                }
                if (found.ok) return found;
            }
            return Pick.None;
        }
    }
}
