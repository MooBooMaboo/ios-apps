using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Duskline
{
    /// Turns City data into a few dozen merged meshes. The look lives in the shaders.
    public static class CityMesh
    {
        /// Window cell size in metres per facade style.
        static readonly Vector2[] Cells = { new Vector2(3.1f, 3.7f), new Vector2(2.6f, 3.9f), new Vector2(1.9f, 3.8f), new Vector2(2.5f, 3.6f), new Vector2(2, 2), new Vector2(2, 2) };
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static readonly Vector3[] Normals = { V(1, 0, 0), V(-1, 0, 0), V(0, 0, 1), V(0, 0, -1), V(0, 1, 0), V(0, -1, 0) };
        static readonly Vector3[,] Corners = {
            { V(1, 0, 1), V(1, 0, 0), V(1, 1, 0), V(1, 1, 1) }, { V(0, 0, 0), V(0, 0, 1), V(0, 1, 1), V(0, 1, 0) },
            { V(0, 0, 1), V(1, 0, 1), V(1, 1, 1), V(0, 1, 1) }, { V(1, 0, 0), V(0, 0, 0), V(0, 1, 0), V(1, 1, 0) },
            { V(0, 1, 1), V(1, 1, 1), V(1, 1, 0), V(0, 1, 0) }, { V(0, 0, 0), V(1, 0, 0), V(1, 0, 1), V(0, 0, 1) } };
        static Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);
        static Color C(Vector3 t) => new Color(t.x, t.y, t.z, 1f);

        public static void Build(City city, Transform root)
        {
            Facades(city, root);
            Ground(root);
            Props(city, root);
            Line(city, root);
            Shore(root);
        }

        static void Facades(City city, Transform root)
        {
            Material mat = Looks.Make("Facade");
            var chunks = new Dictionary<int, List<City.Part>>();                 // 5 x 5: cheap to draw, small enough to cull behind you
            foreach (City.Part p in city.parts)
            {
                Vector3 c = (p.lo + p.hi) * 0.5f;
                int key = Mathf.FloorToInt((c.x + City.HALF_X) / (City.HALF_X * 0.4f)) * 100 + Mathf.FloorToInt((c.z + City.HALF_Z) / (City.HALF_Z * 0.4f));
                if (!chunks.TryGetValue(key, out var list)) chunks[key] = list = new List<City.Part>();
                list.Add(p);
            }
            foreach (var kv in chunks) Looks.Put("Blocks " + kv.Key, root, Boxes(kv.Value, "Blocks " + kv.Key), mat);
        }

        static Mesh Boxes(List<City.Part> parts, string name)
        {
            var pos = new List<Vector3>(); var nor = new List<Vector3>(); var col = new List<Color>();
            var uv = new List<Vector2>(); var uv1 = new List<Vector2>(); var uv2 = new List<Vector4>(); var idx = new List<int>();
            foreach (City.Part p in parts)
            {
                Vector3 size = p.hi - p.lo; Vector2 cs = Cells[(int)p.style];
                bool windows = p.style <= Style.Piers;
                for (int fi = 0; fi < 6; fi++)
                {
                    if (fi == 5 && p.lo.y < 0.5f) continue;
                    if (fi == 4 && p.rim > 0f) { Rim(p, pos, nor, col, uv, uv1, uv2, idx); continue; }
                    bool flat = fi >= 4;
                    Vector3 n = Normals[fi];
                    float wide = flat || n.z != 0f ? size.x : size.z, tall = flat ? size.z : size.y;
                    // Whole windows only: cells stretch to fit the wall.
                    int nu = Mathf.Max(1, Mathf.RoundToInt(wide / cs.x));
                    float nv = windows && !flat ? Mathf.Max(1, Mathf.RoundToInt(tall / cs.y)) : tall / cs.y;
                    int at = pos.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        pos.Add(U.Pos(p.lo + G.Mul(size, Corners[fi, k]))); nor.Add(U.Pos(n));
                        uv.Add(new Vector2(k == 1 || k == 2 ? (windows ? nu : wide / cs.x) : 0f, k >= 2 ? nv : 0f));
                        uv1.Add(new Vector2(nu, p.lo.y < 0.5f ? 0f : 1f));
                        uv2.Add(new Vector4((int)p.style, p.seed * 0.97f + fi * 0.0041f, p.sun, 0f));
                        col.Add(C(p.tint));
                    }
                    idx.Add(at); idx.Add(at + 2); idx.Add(at + 1); idx.Add(at); idx.Add(at + 3); idx.Add(at + 2);
                }
            }
            var m = new Mesh { name = name, indexFormat = pos.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(pos); m.SetNormals(nor); m.SetColors(col); m.SetUVs(0, uv); m.SetUVs(1, uv1); m.SetUVs(2, uv2);
            m.SetTriangles(idx, 0);
            m.RecalculateBounds();
            return m;
        }

        /// The top of a cornice: a coping round the edge, open to the roof inside.
        static void Rim(City.Part p, List<Vector3> pos, List<Vector3> nor, List<Color> col, List<Vector2> uv, List<Vector2> uv1, List<Vector4> uv2, List<int> idx)
        {
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
            {
                int at = pos.Count;
                foreach (Vector3 q in new[] { a, b, c, d }) { pos.Add(U.Pos(q)); nor.Add(U.Pos(n)); col.Add(C(p.tint)); uv.Add(new Vector2(q.x * 0.5f, q.z * 0.5f)); uv1.Add(new Vector2(1, 1)); uv2.Add(new Vector4((int)p.style, p.seed, p.sun, 0)); }
                bool ok = G.Dot(G.Cross(b - a, c - a), n) < 0f;
                idx.Add(at); idx.Add(ok ? at + 1 : at + 2); idx.Add(ok ? at + 2 : at + 1); idx.Add(at); idx.Add(ok ? at + 2 : at + 3); idx.Add(ok ? at + 3 : at + 2);
            }
            float y = p.hi.y, w = p.rim, low = y - 0.16f; Vector3 A = p.lo, B = p.hi; float ax = A.x + w, az = A.z + w, bx = B.x - w, bz = B.z - w;
            Quad(V(A.x, y, A.z), V(B.x, y, A.z), V(bx, y, az), V(ax, y, az), G.Up); Quad(V(B.x, y, A.z), V(B.x, y, B.z), V(bx, y, bz), V(bx, y, az), G.Up);
            Quad(V(B.x, y, B.z), V(A.x, y, B.z), V(ax, y, bz), V(bx, y, bz), G.Up); Quad(V(A.x, y, B.z), V(A.x, y, A.z), V(ax, y, az), V(ax, y, bz), G.Up);
            Quad(V(ax, low, az), V(bx, low, az), V(bx, y, az), V(ax, y, az), V(0, 0, 1)); Quad(V(ax, low, bz), V(bx, low, bz), V(bx, y, bz), V(ax, y, bz), V(0, 0, -1));
            Quad(V(ax, low, az), V(ax, low, bz), V(ax, y, bz), V(ax, y, az), V(1, 0, 0)); Quad(V(bx, low, az), V(bx, low, bz), V(bx, y, bz), V(bx, y, az), V(-1, 0, 0));
        }

        static void Ground(Transform root)
        {
            Material mat = Looks.Make("Ground");
            var isle = new MeshKit();
            isle.Quad(V(-City.HALF_X, 0, -City.HALF_Z), V(City.HALF_X, 0, -City.HALF_Z), V(City.HALF_X, 0, City.HALF_Z), V(-City.HALF_X, 0, City.HALF_Z), Color.white, G.Up);
            Looks.Put("Streets", root, isle.Done("Streets"), mat);
            var sea = new MeshKit();                                             // in tiles, so far corners keep their precision
            const float S = 4500f; const int N = 20;
            for (int a = 0; a < N; a++)
                for (int b = 0; b < N; b++)
                {
                    float x0 = -S + a * 2f * S / N, z0 = -S + b * 2f * S / N, x1 = x0 + 2f * S / N, z1 = z0 + 2f * S / N;
                    sea.Quad(V(x0, City.SEA, z0), V(x1, City.SEA, z0), V(x1, City.SEA, z1), V(x0, City.SEA, z1), Color.white, G.Up);
                }
            Looks.Put("Sea", root, sea.Done("Sea"), mat);
            var wall = new MeshKit(); Color stone = C(0.20f, 0.15f, 0.20f);
            wall.Box(V(2 * City.HALF_X, 6.2f, 1), V(0, -2.2f, City.HALF_Z), stone).Box(V(2 * City.HALF_X, 6.2f, 1), V(0, -2.2f, -City.HALF_Z), stone);
            wall.Box(V(1, 6.2f, 2 * City.HALF_Z), V(City.HALF_X, -2.2f, 0), stone).Box(V(1, 6.2f, 2 * City.HALF_Z), V(-City.HALF_X, -2.2f, 0), stone);
            Looks.Put("Sea wall", root, wall.Done("Sea wall"), Looks.Make("Prop"));
        }

        static MeshKit Kit(Dictionary<int, MeshKit> by, Vector3 at)
        {
            int key = Mathf.FloorToInt(at.x / 220f) * 100 + Mathf.FloorToInt(at.z / 260f);
            if (!by.TryGetValue(key, out MeshKit k)) by[key] = k = new MeshKit();
            return k;
        }

        struct Grove { public Bounds at; public GameObject near, far; }
        static readonly List<Grove> Groves = new List<Grove>();

        /// Trees in distant quarters are drawn with a third of the leaves, each one larger. Call once a frame.
        public static void Thin(Vector3 eye)
        {
            foreach (Grove g in Groves)
            {
                float d = Mathf.Sqrt(g.at.SqrDistance(U.Pos(eye)));
                bool near = d < (g.near.activeSelf ? 80f : 65f);
                if (near != g.near.activeSelf) { g.near.SetActive(near); g.far.SetActive(!near); }
            }
        }

        /// One of a few tree shapes: trunk, boughs and a crown of leaf clumps, lit as one soft volume.
        static void Leaves(MeshKit k, City.Rng r, bool far)
        {
            float F() => (float)r.Next();
            Color bark = C(0.115f, 0.080f, 0.070f);
            k.Rod(V(0, 0, 0), V(0.04f, 2.5f, 0), 0.20f, 0.13f, bark, far ? 4 : 7, false);
            for (int b = 0; b < 4; b++)
            {
                float a = (b + F() * 0.6f) * G.Tau / 4f;
                k.Rod(V(0.04f, 2.3f + b * 0.12f, 0), V(Mathf.Cos(a) * 1.15f, 3.9f + F() * 0.9f, Mathf.Sin(a) * 1.15f), 0.09f, 0.03f, bark, far ? 3 : 4, false);
            }
            var mids = new[] { V(0, 4.9f, 0), V(1.0f, 4.4f, 0.5f), V(-0.9f, 4.5f, -0.6f), V(0.2f, 4.3f, -1.1f), V(-0.4f, 4.4f, 1.0f), V(0.1f, 5.8f, 0.1f) };
            var core = V(0, 4.4f, 0);
            Color warm = C(0.150f, 0.150f, 0.060f), cool = C(0.075f, 0.105f, 0.045f), gold = C(0.27f, 0.175f, 0.060f);
            foreach (Vector3 m in mids)
            {
                float rad = 1.15f + F() * 0.35f;
                k.Ball(m, V(rad * 0.66f, rad * 0.58f, rad * 0.66f), C(0.045f, 0.055f, 0.030f), far ? 4 : 6, far ? 3 : 4);       // dark heart, so no light shows through
                for (int q = 0; q < 34; q++)
                {
                    float y = 1f - 1.75f * (q + 0.5f) / 34f, s = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)), a = q * 2.399963f + F();
                    var d = V(Mathf.Cos(a) * s, y, Mathf.Sin(a) * s);
                    Vector3 p = m + G.Mul(d, V(rad, rad * 0.85f, rad)) * (0.80f + F() * 0.28f);
                    Vector3 x = G.Norm(G.Cross(d, V(F() - 0.5f, F() - 0.5f, F() - 0.5f))), z = G.Norm(G.Cross(d, x) + d * (F() - 0.3f));
                    float w = 0.20f + F() * 0.20f, tone = F();
                    Color col = Color.Lerp(cool, warm, tone); if (F() < 0.14f) col = Color.Lerp(col, gold, 0.7f);
                    float deep = Mathf.Clamp01((G.Dist(p, core) - 0.5f) / 1.6f); col = C(col.r * (0.45f + 0.75f * deep), col.g * (0.45f + 0.75f * deep), col.b * (0.45f + 0.75f * deep));
                    Vector3 nn = G.Norm(p - core + G.Up * 0.5f);
                    if (far) { if (q % 3 != 0) continue; w *= 1.8f; }
                    // A bent leaf spray: two triangles sharing a spine, seen from both sides
                    int i0 = k.Vert(p - x * w * 1.3f, nn, col), i1 = k.Vert(p + z * w * 0.8f + d * 0.05f, nn, col), i2 = k.Vert(p + x * w * 1.3f, nn, col), i3 = k.Vert(p - z * w * 0.8f + d * 0.05f, nn, col);
                    k.i.AddRange(new[] { i0, i1, i2, i0, i2, i3, i0, i2, i1, i0, i3, i2 });
                }
            }
        }

        static void Append(MeshKit to, MeshKit from, in Xform at, float scale)
        {
            int k = to.v.Count;
            for (int q = 0; q < from.v.Count; q++) { to.v.Add(at * (from.v[q] * scale)); to.n.Add(at.b * from.n[q]); to.c.Add(from.c[q]); to.uv.Add(from.uv[q]); }
            foreach (int q in from.i) to.i.Add(k + q);
        }

        static void Props(City city, Transform root)
        {
            Material prop = Looks.Make("Prop");
            Color dark = C(0.10f, 0.08f, 0.13f);
            // Merged by quarter, so whole groups can be culled.
            var by = new Dictionary<int, MeshKit>();
            var shapes = new MeshKit[4];
            var whole = new Dictionary<int, GameObject>(); Groves.Clear();
            for (int far = 0; far < 2; far++)
            {
                by.Clear();
                for (int q = 0; q < shapes.Length; q++) { shapes[q] = new MeshKit(); Leaves(shapes[q], new City.Rng((uint)(77 + q)), far == 1); }
                int count = 0;
                foreach (City.Tree t in city.trees) Append(Kit(by, t.at), shapes[count++ % shapes.Length], new Xform(new Basis(G.Up, t.turn * G.Tau), t.at), t.size);
                foreach (var kv in by)
                {
                    Mesh m = kv.Value.Done("Trees " + kv.Key); GameObject go = Looks.Put("Trees " + kv.Key + (far == 1 ? " far" : ""), root, m, prop);
                    if (far == 0) whole[kv.Key] = go; else { go.SetActive(false); Groves.Add(new Grove { at = m.bounds, near = whole[kv.Key], far = go }); }
                }
            }

            by.Clear();
            var lamp = new MeshKit();
            lamp.Rod(V(0, 0, 0), V(0, 0.9f, 0), 0.13f, 0.10f, dark, 8, false).Rod(V(0, 0.9f, 0), V(0, 6.6f, 0), 0.075f, 0.05f, dark, 8, false);
            lamp.Rod(V(0, 6.6f, 0), V(0.35f, 7.0f, 0), 0.05f, 0.045f, dark, 6, false).Rod(V(0.35f, 7.0f, 0), V(1.5f, 7.05f, 0), 0.045f, 0.04f, dark, 6, false);
            lamp.Box(V(0.85f, 0.10f, 0.26f), V(1.8f, 7.03f, 0), dark, 0.03f).Box(V(0.72f, 0.03f, 0.20f), V(1.8f, 6.965f, 0), C(1.0f, 0.55f, 0.22f, 0f));
            foreach (City.Lamp l in city.lamps) Append(Kit(by, V(l.x, 0, l.z)), lamp, new Xform(new Basis(G.Up, l.side > 0 ? 0f : Mathf.PI), V(l.x, 0, l.z)), 1f);

            var tank = new MeshKit();
            foreach (Vector2 q in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
            {
                tank.Rod(V(q.x * 1.25f, 0, q.y * 1.25f), V(q.x * 1.05f, 2.6f, q.y * 1.05f), 0.09f, 0.09f, dark, 5, false);
                tank.Rod(V(q.x * 1.2f, 0.4f, q.y * 1.2f), V(-q.y * 1.08f, 2.3f, q.x * 1.08f), 0.035f, 0.035f, dark, 4, false);
            }
            tank.Tube(1.7f, 1.7f, 3.4f, V(0, 4.3f, 0), C(0.26f, 0.14f, 0.10f), 18).Tube(0.05f, 1.95f, 1.5f, V(0, 6.75f, 0), C(0.13f, 0.10f, 0.13f), 18);
            foreach (float y in new[] { 2.9f, 3.7f, 4.5f, 5.3f }) tank.Tube(1.735f, 1.735f, 0.07f, V(0, y, 0), dark, 18, false);
            foreach (Vector3 p in city.tanks) Append(Kit(by, p), tank, new Xform(Basis.Identity, p), 1f);
            foreach (City.Mast m in city.masts)
            {
                MeshKit k = Kit(by, m.at); Color steel = C(0.22f, 0.17f, 0.24f);
                k.Rod(m.at, m.at + G.Up * m.height, 0.26f, 0.09f, steel, 6, false);
                for (int q = 1; q < 4; q++) k.Box(V(1.5f - q * 0.3f, 0.08f, 0.08f), m.at + G.Up * (m.height * q * 0.23f), steel);
            }
            foreach (Box b in city.rails) Railing(Kit(by, b.lo), b);
            foreach (var kv in by) Looks.Put("Fittings " + kv.Key, root, kv.Value.Done("Fittings " + kv.Key), prop);

            // Aircraft beacons, all in one mesh: every corner sits on the centre and the shader spreads them.
            var bv = new List<Vector3>(); var bu = new List<Vector2>(); var bi = new List<int>();
            foreach (Vector3 p in city.beacons)
            {
                int k = bv.Count;
                for (int q = 0; q < 4; q++) { bv.Add(U.Pos(p)); bu.Add(new Vector2(q == 1 || q == 2 ? 1 : 0, q >= 2 ? 1 : 0)); }
                bi.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
            }
            var bm = new Mesh { name = "Beacons" };
            bm.SetVertices(bv); bm.SetUVs(0, bu); bm.SetTriangles(bi, 0); Looks.Always(bm);
            Looks.Put("Beacons", root, bm, Looks.Make("Beacon"));
        }

        /// Balcony ironwork: a flat bar on slim uprights.
        static void Railing(MeshKit k, Box b)
        {
            Color iron = C(0.075f, 0.060f, 0.085f);
            Vector3 s = b.hi - b.lo; bool alongX = s.x > s.z; float len = alongX ? s.x : s.z, mid = alongX ? (b.lo.z + b.hi.z) * 0.5f : (b.lo.x + b.hi.x) * 0.5f;
            Vector3 P(float t, float y) => alongX ? V(b.lo.x + t, b.lo.y + y, mid) : V(mid, b.lo.y + y, b.lo.z + t);
            Vector3 bar = alongX ? V(len, 0.035f, 0.07f) : V(0.07f, 0.035f, len);
            k.Box(bar, P(len * 0.5f, 1.03f), iron, 0.008f).Box(alongX ? V(len, 0.02f, 0.03f) : V(0.03f, 0.02f, len), P(len * 0.5f, 0.09f), iron);
            int n = Mathf.Max(2, Mathf.RoundToInt(len / 0.12f));
            for (int q = 0; q <= n; q++) k.Rod(P(len * q / n, q % 12 == 0 ? 0f : 0.09f), P(len * q / n, 1.02f), q % 12 == 0 ? 0.02f : 0.007f, q % 12 == 0 ? 0.02f : 0.007f, iron, q % 12 == 0 ? 6 : 4, false);
        }

        /// Rails, sleepers and the stations.
        static void Line(City city, Transform root)
        {
            Material prop = Looks.Make("Prop");
            const float X = Movers.Rail.X, TOP = 12.6f;
            Color rust = C(0.20f, 0.125f, 0.10f), rail = C(0.42f, 0.38f, 0.40f), wood = C(0.115f, 0.085f, 0.075f), conc = C(0.34f, 0.31f, 0.33f), iron = C(0.13f, 0.19f, 0.19f), light = C(1.0f, 0.78f, 0.50f, 0f);
            for (float z = -City.HALF_Z + 20f; z < City.HALF_Z - 20f; z += 160f)
            {
                var k = new MeshKit(); float end = Mathf.Min(z + 160f, City.HALF_Z - 20f), m = (z + end) * 0.5f, len = end - z;
                for (int t = -1; t <= 1; t += 2)
                {
                    float x = X + t * Movers.Rail.TRACK;
                    for (int s = -1; s <= 1; s += 2) k.Box(V(0.07f, 0.15f, len), V(x + s * 0.72f, TOP + 0.19f, m), rail);
                    k.Box(V(0.12f, 0.10f, len), V(x + t * 1.45f, TOP + 0.2f, m), rust);                              // conductor rail
                    for (float q = z + 0.4f; q < end; q += 0.8f) k.Box(V(2.4f, 0.12f, 0.24f), V(x, TOP + 0.06f, q), wood);
                    k.Box(V(0.05f, 0.5f, len), V(X + t * 3.58f, TOP + 0.05f, m), rust);
                }
                Looks.Put("Track " + z, root, k.Done("Track " + z), prop);
            }
            foreach (float at in city.stations)
            {
                var k = new MeshKit();
                for (int s = -1; s <= 1; s += 2)
                {
                    MeshKit B(float a, float b, float y0, float y1, float z0, float z1, Color c, float cut = 0f) => k.Span(V(X + Mathf.Min(s * a, s * b), y0, at + z0), V(X + Mathf.Max(s * a, s * b), y1, at + z1), c, cut);
                    B(3.42f, 6.6f, 12.6f, 13.65f, -30f, 30f, conc);
                    B(3.42f, 3.72f, 13.651f, 13.656f, -30f, 30f, C(0.62f, 0.46f, 0.10f));                            // warning strip
                    B(3.9f, 6.8f, 17.4f, 17.6f, -22f, 22f, iron, 0.04f);
                    B(4.02f, 4.10f, 17.18f, 17.4f, -22f, 22f, iron);
                    for (int q = 0; q < 4; q++) B(4.7f, 4.86f, 17.33f, 17.39f, q * 10f - 17f, q * 10f - 13f, light);
                    Railing(k, new Box(V(X + Mathf.Min(s * 6.5f, s * 6.6f), 13.65f, at - 30f), V(X + Mathf.Max(s * 6.5f, s * 6.6f), 14.75f, at + 30f)));
                    for (int q = 0; q < 5; q++)
                    {
                        float z = at + q * 10f - 20f, x = X + s * 6f;
                        k.Rod(V(x, 13.65f, z), V(x, 17.4f, z), 0.09f, 0.075f, iron, 8, false).Rod(V(x, 16.5f, z), V(x - s * 0.9f, 17.4f, z), 0.04f, 0.04f, iron, 5, false);
                        k.Rod(V(x, 8.8f, z), V(x - s * 2.6f, 11.6f, z), 0.12f, 0.12f, iron, 6, false).Rod(V(x, 8.8f, z), V(x, 12.6f, z), 0.12f, 0.12f, iron, 6, false);
                    }
                    for (int q = 0; q < 2; q++)
                    {
                        float z0 = q * 20f - 11.2f;
                        for (int w = 0; w < 4; w++) B(5.32f + w * 0.125f, 5.42f + w * 0.125f, 14.06f, 14.10f, z0, z0 + 2.4f, wood, 0.01f);
                        B(5.36f, 5.76f, 13.65f, 14.06f, z0 + 0.2f, z0 + 0.26f, iron); B(5.36f, 5.76f, 13.65f, 14.06f, z0 + 2.14f, z0 + 2.2f, iron);
                    }
                    B(6.42f, 6.48f, 15.2f, 15.7f, -2.2f, 2.2f, C(0.95f, 0.88f, 0.76f, 0f));                           // name board, lit
                    B(6.40f, 6.50f, 15.14f, 15.2f, -2.26f, 2.26f, iron); B(6.40f, 6.50f, 15.7f, 15.76f, -2.26f, 2.26f, iron);
                }
                Looks.Put("Station " + at, root, k.Done("Station " + at), prop);
            }
        }

        /// Far shore: a low silhouette of the mainland.
        static void Shore(Transform root)
        {
            var k = new MeshKit(); var r = new City.Rng(21);
            for (int q = 0; q < 230; q++)
            {
                double a = r.Next() * G.Tau, d = 1900.0 + r.Next() * 700.0, u = r.Next(), h = 16.0 + u * u * u * 190.0, w = 26.0 + r.Next() * 50.0;
                k.Box(V((float)w, (float)h, (float)w), V((float)(System.Math.Sin(a) * d), (float)(h / 2.0) + City.SEA, (float)(System.Math.Cos(a) * d)), C(0.11f, 0.08f, 0.14f));
            }
            Looks.Put("Far shore", root, k.Done("Far shore"), Looks.Make("Prop"));
        }
    }
}
