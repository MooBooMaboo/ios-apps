using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// Decides what is worth drawing from where you are: nothing that stands behind buildings, nothing too small to make
    /// out, and simpler shapes further off. (The engine itself already skips what is outside your view.)
    ///
    /// Buildings stand on the ground, so for every direction round you it is enough to know how high they reach.
    /// Whatever lies further away and stays below that line cannot be seen.
    public static class Sight
    {
        const int BINS = 1024;                                            // directions round you
        const float TURN = 4f;                                            // a whole turn; see Angle
        const float STEP = 1.5f, SLACK = 1.6f;                            // looked at anew every STEP metres; walls count as SLACK smaller, so nothing is missed in between
        static readonly float[] Rings = { 4f, 8f, 14f, 20f, 28f, 40f, 55f, 75f, 100f, 140f, 190f, 260f, 350f, 480f, 650f };
        struct Wall { public float x0, z0, x1, z1, top; }
        class Thing { public Vector3 lo, hi; public Renderer[] level; public float[] until; public int now; }
        class Group { public Vector3 lo, hi; public Renderer whole; public float from; public bool on; public Thing[] parts; }

        static readonly List<Wall> Walls = new List<Wall>();
        static readonly List<Thing> Things = new List<Thing>();                       // those in no group
        static readonly List<Group> Groups = new List<Group>();
        static readonly float[] High = new float[BINS * 15], Cos = new float[BINS], Sin = new float[BINS];
        static Vector3 _eye; static bool _blind = true;

        /// How far the detailed shapes reach: 1 is the full distance. Main.cs lowers it on slower headsets.
        public static float Detail = 1f;
        /// For the checks: draw everything.
        public static bool Off;

        public static void Begin(City city)
        {
            Walls.Clear(); Things.Clear(); Groups.Clear(); _blind = true;
            for (int k = 0; k < BINS; k++)
            {
                float t = k * (TURN / BINS); int q = (int)t; t -= q;
                var d = q == 0 ? new Vector2(1f - t, t) : q == 1 ? new Vector2(-t, 1f - t) : q == 2 ? new Vector2(t - 1f, -t) : new Vector2(t, t - 1f); d *= 1f / Mathf.Sqrt(d.x * d.x + d.y * d.y); Cos[k] = d.x; Sin[k] = d.y;
            }
            // Big solids that stand on the ground, or squarely on one that does.
            var solid = new List<City.Part>();
            foreach (City.Part p in city.parts)
            {
                Vector3 s = p.hi - p.lo; if (s.x < 6f || s.z < 6f || p.hi.y < 9f || p.rim > 0f || p.style > Style.Piers) continue;
                bool stands = p.lo.y < 0.5f;
                if (!stands) foreach (City.Part b in solid) if (b.hi.y >= p.lo.y - 0.01f && b.lo.x <= p.lo.x + 0.01f && b.lo.z <= p.lo.z + 0.01f && b.hi.x >= p.hi.x - 0.01f && b.hi.z >= p.hi.z - 0.01f) { stands = true; break; }
                if (stands) solid.Add(p);
            }
            foreach (City.Part p in solid) Hide(p.lo.x, p.lo.z, p.hi.x, p.hi.z, p.hi.y);
            // Neighbours that touch hide what is behind their joint too.
            for (int a = 0; a < solid.Count; a++)
                for (int b = 0; b < solid.Count; b++)
                {
                    Vector3 al = solid[a].lo, ah = solid[a].hi, bl = solid[b].lo, bh = solid[b].hi; float top = Mathf.Min(ah.y, bh.y);
                    if (Mathf.Abs(ah.x - bl.x) < 0.005f) { float z0 = Mathf.Max(al.z, bl.z), z1 = Mathf.Min(ah.z, bh.z); if (z1 - z0 > 6f) Hide(al.x, z0, bh.x, z1, top); }
                    if (Mathf.Abs(ah.z - bl.z) < 0.005f) { float x0 = Mathf.Max(al.x, bl.x), x1 = Mathf.Min(ah.x, bh.x); if (x1 - x0 > 6f) Hide(x0, al.z, x1, bh.z, top); }
                }
        }
        static void Hide(float x0, float z0, float x1, float z1, float top) => Walls.Add(new Wall { x0 = x0 + SLACK, z0 = z0 + SLACK, x1 = x1 - SLACK, z1 = z1 - SLACK, top = top - SLACK });

        /// Something in the city that is drawn as levels[0] up to until[0] metres away, then as levels[1], and past the last not at all.
        public static void Add(string name, Transform root, Material mat, float[] until, params Mesh[] levels) => Things.Add(Make(name, root, mat, until, levels));
        static Thing Make(string name, Transform root, Material mat, float[] until, Mesh[] levels)
        {
            var t = new Thing { level = new Renderer[levels.Length], until = until }; Bounds b = levels[0].bounds;
            for (int k = 0; k < levels.Length; k++)
            {
                if (k > 0) b.Encapsulate(levels[k].bounds);
                t.level[k] = Looks.Put(name + (k == 0 ? "" : " far"), root, levels[k], mat).GetComponent<MeshRenderer>(); t.level[k].enabled = k == 0;
                levels[k].UploadMeshData(true);                           // it lives on the graphics chip now; drop the copy in memory
            }
            t.lo = new Vector3(b.min.x, b.min.y, -b.max.z); t.hi = new Vector3(b.max.x, b.max.y, -b.min.z);                  // game space
            return t;
        }
        /// Neighbouring things of one kind. Once all of them are further off than `from`, they are drawn as one mesh.
        public static void AddGroup(string name, Transform root, Material mat, float[] until, float from, Mesh whole, List<string> names, List<Mesh[]> levels)
        {
            if (names.Count == 1) { Add(names[0], root, mat, until, levels[0]); return; }
            var g = new Group { from = from, parts = new Thing[names.Count] };
            for (int k = 0; k < names.Count; k++)
            {
                Thing t = g.parts[k] = Make(names[k], root, mat, until, levels[k]);
                g.lo = k == 0 ? t.lo : G.Min(g.lo, t.lo); g.hi = k == 0 ? t.hi : new Vector3(Mathf.Max(g.hi.x, t.hi.x), Mathf.Max(g.hi.y, t.hi.y), Mathf.Max(g.hi.z, t.hi.z));
            }
            g.whole = Looks.Put(name, root, whole, mat).GetComponent<MeshRenderer>(); g.whole.enabled = false; whole.UploadMeshData(true);
            Groups.Add(g);
        }

        /// Call once a frame, eye in game space. True when things were looked at anew.
        public static bool Look(Vector3 eye)
        {
            if (!_blind && (eye - _eye).sqrMagnitude < STEP * STEP) return false;
            _eye = eye; _blind = false; Horizon();
            foreach (Thing t in Things) Choose(t);
            foreach (Group g in Groups)
            {
                float d = Away(g.lo, g.hi); Thing first = g.parts[0]; bool far = d > g.from * (g.on ? 1f : 1.06f), any = false;
                if (far && d < first.until[first.until.Length - 1]) foreach (Thing t in g.parts) if (Sees(t.lo, t.hi)) { any = true; break; }
                if (g.whole.enabled != any) g.whole.enabled = any;
                if (!far) foreach (Thing t in g.parts) Choose(t);
                else if (!g.on) foreach (Thing t in g.parts) Set(t, t.level.Length);
                g.on = far;
            }
            return true;
        }
        static float Away(Vector3 lo, Vector3 hi) { float dx = Gap(_eye.x, lo.x, hi.x), dy = Gap(_eye.y, lo.y, hi.y), dz = Gap(_eye.z, lo.z, hi.z); return Mathf.Sqrt(dx * dx + dy * dy + dz * dz) / Detail; }
        static void Choose(Thing t)
        {
            float d = Away(t.lo, t.hi); int want = 0, last = t.level.Length;
            while (want < last && d > t.until[want] * (want >= t.now ? 1.06f : 1f)) want++;                          // a little reluctant to change back
            Set(t, want < last && Sees(t.lo, t.hi) ? want : last);
        }
        static void Set(Thing t, int want)
        {
            if (want == t.now) return;
            if (t.now < t.level.Length) t.level[t.now].enabled = false;
            if (want < t.level.Length) t.level[want].enabled = true;
            t.now = want;
        }
        public static string Count => Walls.Count + " walls, " + Things.Count + " things, " + Groups.Count + " groups";
        /// Look again at the next chance, wherever you are.
        public static void Again() { _blind = true; }

        static float Gap(float v, float lo, float hi) => v < lo ? lo - v : v > hi ? v - hi : 0f;

        /// How high the buildings nearer than each ring reach, as a slope, in every direction.
        static void Horizon()
        {
            for (int k = 0; k < High.Length; k++) High[k] = -1e9f;
            const float BIN = TURN / BINS;
            for (int i = 0; i < Walls.Count; i++)
            {
                Wall w = Walls[i]; float x0 = w.x0 - _eye.x, x1 = w.x1 - _eye.x, z0 = w.z0 - _eye.z, z1 = w.z1 - _eye.z, rise = w.top - _eye.y;
                if (x0 > 650f || x1 < -650f || z0 > 650f || z1 < -650f) continue;
                if (x0 < 0f && x1 > 0f && z0 < 0f && z1 > 0f) continue;       // you are in it, or above it
                Span(x0, z0, x1, z1, out float a0, out float a1);
                int k0 = Mathf.CeilToInt(a0 / BIN), k1 = Mathf.FloorToInt(a1 / BIN); if (k1 <= k0) continue;
                Through(x0, z0, x1, z1, k0, out float near, out float far);
                for (int k = k0; k < k1; k++)
                {
                    Through(x0, z0, x1, z1, k + 1, out float near1, out float far1);
                    // Looking up, a line of sight has to clear the front; looking down, the back.
                    float at = rise > 0f ? Mathf.Max(near, near1) : Mathf.Max(far, far1), slope = rise / (rise > 0f ? at : Mathf.Min(far, far1));
                    if (at > 0f && near <= far && near1 <= far1)
                    {
                        int ring = 0; while (ring < 15 && Rings[ring] < at) ring++;
                        if (ring < 15) { int c = ring * BINS + (k & (BINS - 1)); if (slope > High[c]) High[c] = slope; }
                    }
                    near = near1; far = far1;
                }
            }
            for (int c = BINS; c < High.Length; c++) if (High[c - BINS] > High[c]) High[c] = High[c - BINS];
        }

        /// The directions a footprint covers; a1 is more than a0 and both may lie outside one turn.
        static void Span(float x0, float z0, float x1, float z1, out float a0, out float a1)
        {
            float mid = Angle(x0 + x1, z0 + z1); a0 = a1 = 0f;
            Widen(Angle(x0, z0) - mid, ref a0, ref a1); Widen(Angle(x1, z0) - mid, ref a0, ref a1); Widen(Angle(x0, z1) - mid, ref a0, ref a1); Widen(Angle(x1, z1) - mid, ref a0, ref a1);
            a0 += mid + TURN; a1 += mid + TURN;
        }
        static void Widen(float a, ref float a0, ref float a1)
        {
            if (a > TURN / 2f) a -= TURN; else if (a < -TURN / 2f) a += TURN;
            if (a < a0) a0 = a; if (a > a1) a1 = a;
        }
        /// Grows steadily from 0 to 4 round the turn. Not evenly, but it needs no trigonometry.
        static float Angle(float x, float z)
        {
            float t = z / (Mathf.Abs(x) + Mathf.Abs(z) + 1e-9f);
            return x < 0f ? 2f - t : z < 0f ? 4f + t : t;
        }

        /// Where a line along direction k enters the footprint and leaves it.
        static void Through(float x0, float z0, float x1, float z1, int k, out float near, out float far)
        {
            float c = Cos[k & (BINS - 1)], s = Sin[k & (BINS - 1)]; near = -1e9f; far = 1e9f;
            if (c > 1e-6f) { near = x0 / c; far = x1 / c; } else if (c < -1e-6f) { near = x1 / c; far = x0 / c; }
            float a = -1e9f, b = 1e9f; if (s > 1e-6f) { a = z0 / s; b = z1 / s; } else if (s < -1e-6f) { a = z1 / s; b = z0 / s; }
            if (a > near) near = a; if (b < far) far = b;
        }

        /// Could any of this box be seen past the buildings? In game space. When in doubt, yes.
        public static bool Sees(Vector3 lo, Vector3 hi)
        {
            if (Off || _blind) return true;
            float dx = Gap(_eye.x, lo.x, hi.x), dz = Gap(_eye.z, lo.z, hi.z), near = Mathf.Sqrt(dx * dx + dz * dz); if (near < Rings[0]) return true;
            int ring = 14; while (Rings[ring] > near) ring--;
            float x0 = lo.x - _eye.x, x1 = hi.x - _eye.x, z0 = lo.z - _eye.z, z1 = hi.z - _eye.z, rise = hi.y - _eye.y;
            if (rise < 0f) { float fx = Mathf.Max(-x0, x1), fz = Mathf.Max(-z0, z1); near = Mathf.Sqrt(fx * fx + fz * fz); }
            float slope = rise / near;
            Span(x0, z0, x1, z1, out float a0, out float a1);
            int k1 = Mathf.FloorToInt(a1 * (BINS / TURN)); ring *= BINS;
            for (int k = Mathf.FloorToInt(a0 * (BINS / TURN)); k <= k1; k++) if (High[ring + (k & (BINS - 1))] < slope) return true;
            return false;
        }
        public static bool Sees(Vector3 at, float wide, float up) => Sees(new Vector3(at.x - wide, at.y, at.z - wide), new Vector3(at.x + wide, at.y + up, at.z + wide));
    }
}
