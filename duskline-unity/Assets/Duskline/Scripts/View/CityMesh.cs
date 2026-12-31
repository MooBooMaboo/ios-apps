using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Duskline
{
    /// Turns City data into a few dozen merged meshes. The look lives in the shaders.
    public static class CityMesh
    {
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
            Looks.Surfaces(); Sight.Begin(city);
            Facades(city, root);
            Ground(city, root);
            Props(city, root);
            Line(city, root);
            Cranes(city, root);
            Signs.Build(city, root);
            Shore(root);
        }

        static void Facades(City city, Transform root)
        {
            Material mat = Looks.Make("Facade");
            var chunks = new Dictionary<int, List<City.Part>>();                 // one mesh a block, so blocks behind others can be skipped
            foreach (City.Part p in city.parts)
            {
                Vector3 c = (p.lo + p.hi) * 0.5f;
                int key = Quarter(c);
                if (!chunks.TryGetValue(key, out var list)) chunks[key] = list = new List<City.Part>();
                list.Add(p);
            }
            Merge("Blocks", root, mat, Ever, 220f, chunks.Keys, key => new[] { Boxes(chunks[key], "Blocks " + key) }, keys => { var all = new List<City.Part>(); foreach (int key in keys) all.AddRange(chunks[key]); return Boxes(all, "Blocks group"); });
        }

        // Layers of the surface textures, in the order Tools/build_surfaces.py makes them.
        public const int Brick = 0, Stone = 1, Concrete = 2, Metal = 3, Plaster = 4, Gravel = 5, Planks = 6, Steel = 7, Asphalt = 8, Paving = 9, Grass = 10, Bark = 11, Granite = 12, Tiles = 13;
        static float Cladding(in City.Part p)
        {
            float r = p.seed * 53f % 1f;
            switch (p.style)
            {
                case Style.Punched: return r < 0.74f ? Brick : r < 0.88f ? Stone : Plaster;
                case Style.Ribbon: return r < 0.55f ? Concrete : r < 0.8f ? Stone : Metal;
                case Style.Glass: return Metal;
                case Style.Piers: return r < 0.6f ? Stone : r < 0.8f ? Brick : Plaster;
                case Style.Steel: return p.seed >= 2f ? Metal : Steel;          // painted, or left to rust
                default: return Plaster;
            }
        }
        static float Roofing(in City.Part p) => p.style == Style.Steel ? Cladding(p) : p.style == Style.Plain ? Concrete : p.seed * 29f % 1f < 0.5f ? Gravel : Asphalt;

        static Mesh Boxes(List<City.Part> parts, string name)
        {
            var pos = new List<Vector3>(); var nor = new List<Vector3>(); var col = new List<Color>();
            var uv = new List<Vector2>(); var uv1 = new List<Vector2>(); var uv2 = new List<Vector4>(); var idx = new List<int>();
            foreach (City.Part p in parts)
            {
                Vector3 size = p.hi - p.lo; Vector2 cs = City.Cells[(int)p.style];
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
                    float nv = windows && !flat ? Mathf.Max(1, Mathf.RoundToInt(tall / cs.y)) : tall / cs.y, v0 = 0f;
                    if (windows && !flat && p.lo.y < 0.5f && tall > City.SHOPS + 4f) { nv = Mathf.Max(1, Mathf.RoundToInt((tall - City.SHOPS) / cs.y)); v0 = -City.SHOPS * nv / (tall - City.SHOPS); }      // storeys start above the shops
                    int at = pos.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        pos.Add(U.Pos(p.lo + G.Mul(size, Corners[fi, k]))); nor.Add(U.Pos(n));
                        uv.Add(new Vector2(k == 1 || k == 2 ? (windows ? nu : wide / cs.x) : 0f, k >= 2 ? nv : v0));
                        uv1.Add(new Vector2(nu, p.lo.y < 0.5f ? 0f : 1f));
                        uv2.Add(new Vector4((int)p.style, p.seed * 0.97f + fi * 0.0041f, p.sun, flat ? Roofing(p) : Cladding(p)));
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
                foreach (Vector3 q in new[] { a, b, c, d }) { pos.Add(U.Pos(q)); nor.Add(U.Pos(n)); col.Add(C(p.tint)); uv.Add(new Vector2(q.x * 0.5f, q.z * 0.5f)); uv1.Add(new Vector2(1, 1)); uv2.Add(new Vector4((int)p.style, p.seed, p.sun, Stone)); }
                bool ok = G.Dot(G.Cross(b - a, c - a), n) < 0f;
                idx.Add(at); idx.Add(ok ? at + 1 : at + 2); idx.Add(ok ? at + 2 : at + 1); idx.Add(at); idx.Add(ok ? at + 2 : at + 3); idx.Add(ok ? at + 3 : at + 2);
            }
            float y = p.hi.y, w = p.rim, low = y - 0.16f; Vector3 A = p.lo, B = p.hi; float ax = A.x + w, az = A.z + w, bx = B.x - w, bz = B.z - w;
            Quad(V(A.x, y, A.z), V(B.x, y, A.z), V(bx, y, az), V(ax, y, az), G.Up); Quad(V(B.x, y, A.z), V(B.x, y, B.z), V(bx, y, bz), V(bx, y, az), G.Up);
            Quad(V(B.x, y, B.z), V(A.x, y, B.z), V(ax, y, bz), V(bx, y, bz), G.Up); Quad(V(A.x, y, B.z), V(A.x, y, A.z), V(ax, y, az), V(ax, y, bz), G.Up);
            Quad(V(ax, low, az), V(bx, low, az), V(bx, y, az), V(ax, y, az), V(0, 0, 1)); Quad(V(ax, low, bz), V(bx, low, bz), V(bx, y, bz), V(ax, y, bz), V(0, 0, -1));
            Quad(V(ax, low, az), V(ax, low, bz), V(ax, y, bz), V(ax, y, az), V(1, 0, 0)); Quad(V(bx, low, az), V(bx, low, bz), V(bx, y, bz), V(bx, y, az), V(-1, 0, 0));
        }

        static void Ground(City city, Transform root)
        {
            Material mat = Looks.Make("Ground");
            var isle = new MeshKit();
            isle.Quad(V(-City.HALF_X, -City.KERB, -City.HALF_Z), V(City.HALF_X, -City.KERB, -City.HALF_Z), V(City.HALF_X, -City.KERB, City.HALF_Z), V(-City.HALF_X, -City.KERB, City.HALF_Z), C(0, 0, 0), G.Up);
            Looks.Put("Streets", root, isle.Done("Streets"), mat);
            Levels("Pavements", root, mat, new[] { 90f, 1e9f }, (by, far) => { foreach (Box b in city.pavements) Pavement(Kit(by, (b.lo + b.hi) * 0.5f, far > 0), b); });
            var sea = new MeshKit();                                             // in tiles, so far corners keep their precision
            const float S = 4500f; const int N = 20;
            for (int a = 0; a < N; a++)
                for (int b = 0; b < N; b++)
                {
                    float x0 = -S + a * 2f * S / N, z0 = -S + b * 2f * S / N, x1 = x0 + 2f * S / N, z1 = z0 + 2f * S / N;
                    sea.Quad(V(x0, City.SEA, z0), V(x1, City.SEA, z0), V(x1, City.SEA, z1), V(x0, City.SEA, z1), Color.white, G.Up);
                }
            Looks.Put("Sea", root, sea.Done("Sea"), mat);
            var wall = new MeshKit().Of(Stone); Color stone = C(0.20f, 0.15f, 0.20f);
            wall.Box(V(2 * City.HALF_X, 6.2f, 1), V(0, -2.2f, City.HALF_Z), stone).Box(V(2 * City.HALF_X, 6.2f, 1), V(0, -2.2f, -City.HALF_Z), stone);
            wall.Box(V(1, 6.2f, 2 * City.HALF_Z), V(City.HALF_X, -2.2f, 0), stone).Box(V(1, 6.2f, 2 * City.HALF_Z), V(-City.HALF_X, -2.2f, 0), stone);
            Looks.Put("Sea wall", root, wall.Done("Sea wall"), Looks.Make("Prop"));
        }

        /// Slabs inside a ring of kerb stones, with rounded corners.
        static void Pavement(MeshKit k, Box b)
        {
            const float R = 2.6f, KERB = 0.30f, CUT = 0.025f; int N = k.coarse ? 3 : 7;
            Color slab = C(1, 0, 0), stone = C(1, 1, 0);
            bool Shore(float x, float z) => Mathf.Abs(x) > City.HALF_X - 1f || Mathf.Abs(z) > City.HALF_Z - 1f;
            var dir = new List<Vector3>(); var hub = new List<Vector3>();
            for (int c = 0; c < 4; c++)
            {
                float sx = c == 0 || c == 3 ? 1f : -1f, sz = c < 2 ? 1f : -1f, x = sx > 0 ? b.hi.x : b.lo.x, z = sz > 0 ? b.hi.z : b.lo.z, r = Shore(x, z) || b.hi.x - b.lo.x < 12f || b.hi.z - b.lo.z < 12f ? 0.4f : R;
                for (int q = 0; q < N; q++) { float t = (c + q / (N - 1f)) * Mathf.PI * 0.5f; dir.Add(V(Mathf.Cos(t), 0, Mathf.Sin(t)) * r); hub.Add(V(x - sx * r, 0, z - sz * r)); }
            }
            int n = dir.Count; Vector3 mid = (b.lo + b.hi) * 0.5f; mid.y = 0f;
            Vector3 P(int q, float inwards) { Vector3 d = dir[q % n]; float r = G.Len(d); return hub[q % n] + d * ((r - inwards) / r); }
            Vector3 F(int q) => G.Norm(dir[q % n]);
            int hubAt = k.Vert(mid, G.Up, slab);
            for (int q = 0; q < n; q++)
            {
                int u = q + 1;
                int a = k.Vert(P(q, KERB), G.Up, slab), c = k.Vert(P(u, KERB), G.Up, slab); k.Tri(hubAt, a, c);
                void Strip(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n0, Vector3 n1, Vector3 n2, Vector3 n3) { int s = k.Vert(p0, n0, stone); k.Vert(p1, n1, stone); k.Vert(p2, n2, stone); k.Vert(p3, n3, stone); k.Tri(s, s + 1, s + 2); k.Tri(s, s + 2, s + 3); }
                if (k.coarse) { Vector3 low = V(0, -City.KERB, 0); Strip(P(q, KERB), P(u, KERB), P(u, 0), P(q, 0), G.Up, G.Up, G.Up, G.Up); Strip(P(q, 0), P(u, 0), P(u, 0) + low, P(q, 0) + low, F(q), F(u), F(u), F(q)); continue; }
                Strip(P(q, KERB), P(u, KERB), P(u, CUT), P(q, CUT), G.Up, G.Up, G.Up, G.Up);
                Vector3 lip = V(0, -CUT, 0), foot = V(0, -City.KERB, 0);
                Strip(P(q, CUT), P(u, CUT), P(u, 0) + lip, P(q, 0) + lip, G.Up, G.Up, F(u), F(q));
                Strip(P(q, 0) + lip, P(u, 0) + lip, P(u, 0) + foot, P(q, 0) + foot, F(q), F(u), F(u), F(q));
            }
        }

        static readonly float[] Ever = { 1e9f };
        /// Everything is merged by city block.
        public static int Quarter(Vector3 at) => Mathf.FloorToInt(at.x / City.PITCH_X) * 100 + Mathf.FloorToInt(at.z / City.PITCH_Z);
        static MeshKit Kit(Dictionary<int, MeshKit> by, Vector3 at, bool coarse = false)
        {
            int key = Quarter(at);
            if (!by.TryGetValue(key, out MeshKit k)) by[key] = k = new MeshKit { coarse = coarse };
            return k;
        }

        /// Builds the same things once for each distance, merged by block.
        static void Levels(string name, Transform root, Material mat, float[] until, System.Action<Dictionary<int, MeshKit>, int> make)
        {
            var all = new Dictionary<int, MeshKit>[until.Length]; int last = until.Length - 1;
            for (int far = 0; far <= last; far++) make(all[far] = new Dictionary<int, MeshKit>(), far);
            Merge(name, root, mat, until, until[last - 1], all[0].Keys, key =>
            {
                var m = new Mesh[until.Length]; for (int far = 0; far < m.Length; far++) m[far] = all[far][key].Done(name + " " + key);
                return m;
            }, keys => { var k = new MeshKit(); foreach (int key in keys) Append(k, all[last][key], Xform.Identity, 1f); return k.Done(name + " group"); });
        }
        /// Blocks go three by three: far off, each nine are one mesh.
        public static void Merge(string name, Transform root, Material mat, float[] until, float from, IEnumerable<int> blocks, System.Func<int, Mesh[]> one, System.Func<List<int>, Mesh> whole)
        {
            var nine = new Dictionary<int, List<int>>();
            foreach (int key in blocks)
            {
                int j = key - Mathf.RoundToInt(key / 100f) * 100, i = (key - j) / 100, g = Mathf.FloorToInt(i / 3f) * 100 + Mathf.FloorToInt(j / 3f);
                if (!nine.TryGetValue(g, out var list)) nine[g] = list = new List<int>();
                list.Add(key);
            }
            foreach (var kv in nine)
            {
                var names = new List<string>(); var meshes = new List<Mesh[]>(); foreach (int key in kv.Value) { names.Add(name + " " + key); meshes.Add(one(key)); }
                Sight.AddGroup(name + " group " + kv.Key, root, mat, until, from, whole(kv.Value), names, meshes);
            }
        }

        /// Trunk and boughs of one of a few tree shapes.
        static MeshKit Trunk(City.Rng r, bool coarse)
        {
            float F() => (float)r.Next();
            var k = new MeshKit { coarse = coarse }.Of(Bark); Color bark = C(0.150f, 0.112f, 0.100f);
            k.Rod(V(0, 0, 0), V(0.02f, 0.35f, 0), 0.26f, 0.185f, bark, 8, false).Rod(V(0.02f, 0.35f, 0), V(0.05f, 2.5f, 0.02f), 0.185f, 0.13f, bark, 8, false);
            for (int b = 0; b < 5; b++)
            {
                float a = (b + F() * 0.6f) * G.Tau / 5f, y = 2.2f + b * 0.10f; Vector3 from = V(0.04f, y, 0.01f), knee = V(Mathf.Cos(a) * 0.62f, y + 0.85f + 0.3f * F(), Mathf.Sin(a) * 0.62f), tip = V(Mathf.Cos(a) * (1.15f + 0.3f * F()), 4.3f + F() * 0.9f, Mathf.Sin(a) * (1.15f + 0.3f * F()));
                k.Rod(from, knee, 0.085f, 0.055f, bark, 5, false).Rod(knee, tip, 0.055f, 0.015f, bark, 4, false);
            }
            return k.Rod(V(0.05f, 2.5f, 0.02f), V(0.05f, 5.4f, 0), 0.11f, 0.02f, bark, 5, false);
        }

        /// The crown: sprigs of leaves standing out from a few soft clumps, lit as one volume.
        static MeshKit Crown(City.Rng r, int far)
        {
            float F() => (float)r.Next();
            var k = new MeshKit(); var core = V(0, 4.5f, 0);
            Color deepGreen = C(0.070f, 0.115f, 0.045f), fresh = C(0.120f, 0.150f, 0.052f), gold = C(0.23f, 0.165f, 0.050f); Color tree = Color.Lerp(deepGreen, fresh, F());
            var mids = new[] { V(0, 4.8f, 0), V(1.05f, 4.35f, 0.5f), V(-0.95f, 4.5f, -0.6f), V(0.25f, 4.25f, -1.15f), V(-0.4f, 4.35f, 1.1f), V(0.1f, 5.75f, 0.1f) };
            foreach (Vector3 m in mids)
            {
                float rad = 1.05f + F() * 0.35f; int n = far == 0 ? 22 : far == 1 ? 8 : 4;
                for (int q = 0; q < n; q++)
                {
                    float y = 1f - 1.7f * (q + 0.5f) / n, s = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)), a = q * 2.399963f + F() * 0.8f;
                    var d = V(Mathf.Cos(a) * s, y, Mathf.Sin(a) * s); Vector3 p = m + d * (rad * (0.18f + 0.42f * F())), grow = G.Norm(d + V(F() - 0.5f, F() * 0.5f, F() - 0.5f) * 0.9f);
                    Vector3 x = G.Norm(G.Cross(grow, V(F() - 0.5f, F() - 0.5f, F() - 0.5f))), nn = G.Norm(p + grow * 0.5f - core + G.Up * 0.5f);
                    float size = (0.95f + 0.45f * F()) * (far == 0 ? 1f : far == 1 ? 1.55f : 2.1f), deep = Mathf.Clamp01((G.Dist(p + grow * size * 0.6f, core) - 0.45f) / 1.7f);
                    Color c = Color.Lerp(tree, Color.Lerp(deepGreen, fresh, F()), 0.5f); if (F() < 0.12f) c = Color.Lerp(c, gold, 0.6f); c.a = deep;
                    int cell = (int)(F() * 4f); float u0 = (cell & 1) * 0.5f + 0.004f, v1 = 1f - (cell >> 1) * 0.5f - 0.004f; const float W = 0.492f;       // the sprig's stem is at the bottom of its cell
                    int i0 = k.Vert(p - x * size * 0.5f, nn, c, new Vector2(u0, v1 - W)); k.Vert(p + x * size * 0.5f, nn, c, new Vector2(u0 + W, v1 - W)); k.Vert(p + x * size * 0.5f + grow * size, nn, c, new Vector2(u0 + W, v1)); k.Vert(p - x * size * 0.5f + grow * size, nn, c, new Vector2(u0, v1));
                    k.i.AddRange(new[] { i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3 });
                }
            }
            return k;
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
            Material leaf = Looks.Make("Leaf"); leaf.SetTexture("_LeafTex", Resources.Load<Texture2D>("Textures/leaves_orm"));
            const int KINDS = 5;
            Levels("Trees", root, leaf, new[] { 65f, 240f, 900f }, (by, far) =>
            {
                int count = 0; var crowns = new MeshKit[KINDS]; for (int q = 0; q < KINDS; q++) crowns[q] = Crown(new City.Rng((uint)(77 + q)), far);
                foreach (City.Tree t in city.trees) Append(Kit(by, t.at), crowns[count++ % KINDS], new Xform(new Basis(G.Up, t.turn * G.Tau), t.at), t.size);
            });
            // Trunks, lamp posts and balcony railings: too thin to see from a few streets off.
            Levels("Fittings", root, prop, new[] { 45f, 450f }, (by, far) =>
            {
                int count = 0; bool coarse = far > 0; MeshKit New() => new MeshKit { coarse = coarse };
                var trunks = new MeshKit[KINDS]; for (int q = 0; q < KINDS; q++) trunks[q] = Trunk(new City.Rng((uint)(177 + q)), coarse);
                foreach (City.Tree t in city.trees) Append(Kit(by, t.at, coarse), trunks[count++ % KINDS], new Xform(new Basis(G.Up, t.turn * G.Tau), t.at), t.size);
                MeshKit lamp = New().Of(Metal, 0.1f);
                lamp.Rod(V(0, 0, 0), V(0, 0.9f, 0), 0.13f, 0.10f, dark, 8, false).Rod(V(0, 0.9f, 0), V(0, 6.6f, 0), 0.075f, 0.05f, dark, 8, false);
                lamp.Rod(V(0, 6.6f, 0), V(0.35f, 7.0f, 0), 0.05f, 0.045f, dark, 6, false).Rod(V(0.35f, 7.0f, 0), V(1.5f, 7.05f, 0), 0.045f, 0.04f, dark, 6, false);
                lamp.Box(V(0.85f, 0.10f, 0.26f), V(1.8f, 7.03f, 0), dark, 0.03f).Box(V(0.72f, 0.03f, 0.20f), V(1.8f, 6.965f, 0), C(1.0f, 0.55f, 0.22f, 0f));
                foreach (City.Lamp l in city.lamps) Append(Kit(by, V(l.x, 0, l.z), coarse), lamp, new Xform(new Basis(G.Up, l.side > 0 ? 0f : Mathf.PI), V(l.x, 0, l.z)), 1f);
                foreach (Box b in city.rails) Railing(Kit(by, b.lo, coarse), b);
            });
            // Water tanks and masts stand out against the sky.
            Levels("Tanks", root, prop, new[] { 70f, 1e9f }, (by, far) =>
            {
                MeshKit tank = new MeshKit { coarse = far > 0 }.Of(Metal);
                foreach (Vector2 q in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
                {
                    tank.Rod(V(q.x * 1.25f, 0, q.y * 1.25f), V(q.x * 1.05f, 2.6f, q.y * 1.05f), 0.09f, 0.09f, dark, 5, false);
                    if (far == 0) tank.Rod(V(q.x * 1.2f, 0.4f, q.y * 1.2f), V(-q.y * 1.08f, 2.3f, q.x * 1.08f), 0.035f, 0.035f, dark, 4, false);
                }
                tank.Of(Planks).Tube(1.7f, 1.7f, 3.4f, V(0, 4.3f, 0), C(0.30f, 0.17f, 0.12f), 24).Of(Metal).Tube(0.05f, 1.95f, 1.5f, V(0, 6.75f, 0), C(0.20f, 0.17f, 0.20f), 24);
                if (far == 0) foreach (float y in new[] { 2.9f, 3.7f, 4.5f, 5.3f }) tank.Tube(1.735f, 1.735f, 0.07f, V(0, y, 0), dark, 18, false);
                foreach (Vector3 p in city.tanks) Append(Kit(by, p), tank, new Xform(Basis.Identity, p), 1f);
            });
            var masts = new MeshKit().Of(Metal); Color steel = C(0.22f, 0.17f, 0.24f);
            foreach (City.Mast m in city.masts)
            {
                masts.Rod(m.at, m.at + G.Up * m.height, 0.26f, 0.09f, steel, 6, false);
                for (int q = 1; q < 4; q++) masts.Box(V(1.5f - q * 0.3f, 0.08f, 0.08f), m.at + G.Up * (m.height * q * 0.23f), steel);
            }
            Looks.Put("Masts", root, masts.Done("Masts"), prop);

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
            Color iron = C(0.075f, 0.060f, 0.085f); k.Of(Metal, 0.1f);
            Vector3 s = b.hi - b.lo; bool alongX = s.x > s.z; float len = alongX ? s.x : s.z, mid = alongX ? (b.lo.z + b.hi.z) * 0.5f : (b.lo.x + b.hi.x) * 0.5f;
            Vector3 P(float t, float y) => alongX ? V(b.lo.x + t, b.lo.y + y, mid) : V(mid, b.lo.y + y, b.lo.z + t);
            Vector3 bar = alongX ? V(len, 0.035f, 0.07f) : V(0.07f, 0.035f, len);
            k.Box(bar, P(len * 0.5f, 1.03f), iron, 0.008f).Box(alongX ? V(len, 0.02f, 0.03f) : V(0.03f, 0.02f, len), P(len * 0.5f, 0.09f), iron);
            int n = Mathf.Max(2, Mathf.RoundToInt(len / 0.12f));
            for (int q = 0; q <= n; q += k.coarse ? 12 : 1) k.Rod(P(len * q / n, q % 12 == 0 ? 0f : 0.09f), P(len * q / n, 1.02f), q % 12 == 0 ? 0.02f : 0.007f, q % 12 == 0 ? 0.02f : 0.007f, iron, q % 12 == 0 ? 6 : 4, false);
        }

        /// Tower cranes: four chords and their bracing, coarser from far away.
        static void Cranes(City city, Transform root)
        {
            Material prop = Looks.Make("Prop"); Color amber = C(0.62f, 0.38f, 0.10f);
            for (int q = 0; q < city.trusses.Count; q += 3)
            {
                var pair = new Mesh[2];
                for (int far = 0; far < 2; far++)
                {
                    var k = new MeshKit().Of(Metal, 0.1f);
                    for (int e = 0; e < 3 && q + e < city.trusses.Count; e++)
                    {
                        City.Truss t = city.trusses[q + e]; int a = t.axis, u = (a + 1) % 3, w = (a + 2) % 3; float len = t.hi[a] - t.lo[a], bay = far == 1 ? 4f : 2f; int n = Mathf.Max(1, Mathf.RoundToInt(len / bay));
                        Vector3 P(float along, int c) { Vector3 p = t.lo; p[a] += along * len; int cu = c == 1 || c == 2 ? 1 : 0, cw = c >= 2 ? 1 : 0; p[u] = cu == 0 ? t.lo[u] + 0.1f : t.hi[u] - 0.1f; p[w] = cw == 0 ? t.lo[w] + 0.1f : t.hi[w] - 0.1f; return p; }
                        for (int c = 0; c < 4; c++)
                        {
                            k.Rod(P(0, c), P(1, c), 0.11f, 0.11f, amber, 4, false); int d = (c + 1) % 4;
                            for (int b = 0; b < n; b++) { bool odd = ((b + c) & 1) == 1; float r = far == 1 ? 0.075f : 0.045f; k.Rod(P((float)b / n, odd ? c : d), P((b + 1f) / n, odd ? d : c), r, r, amber, 4, false); if (far == 0) k.Rod(P((float)b / n, c), P((float)b / n, d), r, r, amber, 4, false); }
                        }
                        if (e == 1 && q < 12)                                  // the four of the city; those at the docks are different
                        {
                            // Cab, trolley and hook; ties from the tower's head down to the jib.
                            float x = city.trusses[q].lo.x + 1f, y = t.lo.y, z = (t.lo.z + t.hi.z) * 0.5f; Vector3 top = V(x, y + 8f, z); float hook = x - 34f;
                            k.Span(V(x - 1.4f, y - 2.3f, z + 1.0f), V(x + 0.6f, y - 0.1f, z + 2.5f), C(0.60f, 0.56f, 0.52f), 0.05f); k.Bare(0.8f).Span(V(x - 1.43f, y - 1.5f, z + 1.1f), V(x + 0.2f, y - 0.4f, z + 2.53f), C(0.05f, 0.07f, 0.09f)); k.Of(Metal);
                            foreach (float to in new[] { -46f, -22f, 15f }) k.Rod(top, V(x + to, y + 1.8f, z), 0.05f, 0.05f, amber, 4, false);
                            k.Box(V(1.6f, 0.4f, 2.0f), V(hook, y - 0.25f, z), C(0.2f, 0.18f, 0.2f)); foreach (float s in new[] { -0.3f, 0.3f }) k.Rod(V(hook + s, y - 0.3f, z), V(hook + s * 0.4f, y - 16f, z), 0.025f, 0.025f, C(0.08f, 0.07f, 0.09f), 4, false); k.Box(V(0.5f, 0.9f, 0.3f), V(hook, y - 16.3f, z), amber, 0.05f);
                        }
                    }
                    pair[far] = k.Done("Crane " + q / 3);
                }
                Sight.Add("Crane " + q / 3, root, prop, new[] { 70f, 1e9f }, pair);
            }
        }

        /// Rails, sleepers and the stations.
        static void Line(City city, Transform root)
        {
            Material prop = Looks.Make("Prop");
            const float X = Movers.Rail.X, TOP = 12.6f;
            Color rust = C(0.20f, 0.125f, 0.10f), rail = C(0.42f, 0.38f, 0.40f), wood = C(0.115f, 0.085f, 0.075f), conc = C(0.34f, 0.31f, 0.33f), iron = C(0.13f, 0.19f, 0.19f), light = C(1.0f, 0.78f, 0.50f, 0f);
            for (float z = -City.HALF_Z + 20f; z < City.HALF_Z - 20f; z += 120f)
            {
                var both = new Mesh[2];
                for (int far = 0; far < 2; far++)
                {
                    var k = new MeshKit(); float end = Mathf.Min(z + 120f, City.HALF_Z - 20f), m = (z + end) * 0.5f, len = end - z, few = far == 0 ? 1f : 5f;       // from afar, wide sleepers in place of many
                    for (int t = -1; t <= 1; t += 2)
                    {
                        float x = X + t * Movers.Rail.TRACK;
                        k.Of(Metal, 0.5f); for (int s = -1; s <= 1; s += 2) k.Box(V(0.07f, 0.15f, len), V(x + s * 0.72f, TOP + 0.19f, m), rail);
                        k.Of(Steel).Box(V(0.12f, 0.10f, len), V(x + t * 1.45f, TOP + 0.2f, m), rust); k.Of(Planks);                             // conductor rail
                        for (float q = z + 0.4f * few; q < end; q += 0.8f * few) k.Box(V(2.4f, 0.12f, 0.24f * few), V(x, TOP + 0.06f, q), wood);
                        k.Of(Steel).Box(V(0.05f, 0.5f, len), V(X + t * 3.58f, TOP + 0.05f, m), rust);
                    }
                    both[far] = k.Done("Track " + z);
                }
                Sight.Add("Track " + z, root, prop, new[] { 80f, 1e9f }, both);
            }
            foreach (float at in city.stations)
            {
                var both = new Mesh[2];
                for (int far = 0; far < 2; far++)
                {
                var k = new MeshKit { coarse = far > 0 };
                for (int s = -1; s <= 1; s += 2)
                {
                    MeshKit B(float a, float b, float y0, float y1, float z0, float z1, Color c, float cut = 0f) => k.Span(V(X + Mathf.Min(s * a, s * b), y0, at + z0), V(X + Mathf.Max(s * a, s * b), y1, at + z1), c, cut);
                    k.Of(Concrete); B(3.42f, 6.6f, 12.6f, 13.65f, -30f, 30f, conc); k.Of(Metal);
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
                        k.Of(Planks); for (int w = 0; w < 4; w++) B(5.32f + w * 0.125f, 5.42f + w * 0.125f, 14.06f, 14.10f, z0, z0 + 2.4f, wood, 0.01f); k.Of(Metal);
                        B(5.36f, 5.76f, 13.65f, 14.06f, z0 + 0.2f, z0 + 0.26f, iron); B(5.36f, 5.76f, 13.65f, 14.06f, z0 + 2.14f, z0 + 2.2f, iron);
                    }
                    B(6.42f, 6.48f, 15.2f, 15.7f, -2.2f, 2.2f, C(0.95f, 0.88f, 0.76f, 0f));                           // name board, lit
                    B(6.40f, 6.50f, 15.14f, 15.2f, -2.26f, 2.26f, iron); B(6.40f, 6.50f, 15.7f, 15.76f, -2.26f, 2.26f, iron);
                }
                both[far] = k.Done("Station " + at);
                }
                Sight.Add("Station " + at, root, prop, new[] { 60f, 1e9f }, both);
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
