using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Duskline
{
    /// Shop names, neon and street names, merged by block; and a soft glow round every lamp.
    public static class Signs
    {
        class Page { public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Color> c = new List<Color>(); public readonly List<Vector2> uv = new List<Vector2>(), glow = new List<Vector2>(); public readonly List<int> i = new List<int>(); }

        public static void Build(City city, Transform root)
        {
            Material mat = Looks.Make("Sign"); mat.SetTexture("_FontTex", Sheet.Font);
            var pages = new Dictionary<int, Page>(); var names = new Dictionary<int, List<City.Lettering>>();
            foreach (City.Lettering s in city.letterings)
            {
                int key = CityMesh.Quarter(s.at);
                if (!pages.TryGetValue(key, out Page p)) { pages[key] = p = new Page(); names[key] = new List<City.Lettering>(); }
                Write(p, s); names[key].Add(s);
            }
            CityMesh.Merge("Signs", root, mat, new[] { 480f }, 160f, pages.Keys, key => new[] { Bind(pages[key], "Signs " + key) }, keys => { var p = new Page(); foreach (int key in keys) foreach (City.Lettering s in names[key]) Write(p, s); return Bind(p, "Signs group"); });

            var glow = new Page();
            void Halo(Vector3 at, Color c, float size)
            {
                int k = glow.v.Count;
                for (int q = 0; q < 4; q++) { glow.v.Add(U.Pos(at)); glow.n.Add(Vector3.up); glow.c.Add(c); glow.uv.Add(new Vector2(q == 1 || q == 2 ? 1 : 0, q >= 2 ? 1 : 0)); glow.glow.Add(new Vector2(size, 0)); }
                glow.i.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
            }
            foreach (City.Lamp l in city.lamps) Halo(new Vector3(l.x + l.side * 1.8f, 6.93f, l.z), new Color(1.0f, 0.60f, 0.28f, 1f), 1.5f);
            foreach (Vector3 at in city.hanging) Halo(at, new Color(1.0f, 0.66f, 0.34f, 1f), 2.2f);
            foreach (City.Fitting f in city.fittings)
                if (f.kind == Fit.Signal) { var b = new Basis(G.Up, f.yaw); foreach (Vector3 q in new[] { new Vector3(-4.7f, 5.3f, 0.3f), new Vector3(-2.0f, 5.05f, 0.3f) }) Halo(f.at + b * q, new Color(1.0f, 0.50f, 0.10f, 0.25f), 0.7f); }
            Mesh m = Bind(glow, "Halos"); Looks.Always(m);
            Looks.Put("Halos", root, m, Looks.Make("Halo"));
        }

        static Mesh Bind(Page p, string name)
        {
            var m = new Mesh { name = name, indexFormat = p.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(p.v); m.SetNormals(p.n); m.SetColors(p.c); m.SetUVs(0, p.uv); m.SetUVs(1, p.glow); m.SetTriangles(p.i, 0); m.RecalculateBounds();
            return m;
        }

        /// Middle of the word on s.at, no wider than s.wide.
        static void Write(Page p, City.Lettering s)
        {
            float wide = 0f, most = 0.01f, px = s.height * 1.32f;           // capitals are about three quarters of the size
            foreach (char ch in s.text) if (Sheet.Letter(ch, out _, out _, out float step)) { wide += step; most = Mathf.Max(most, step); }
            px = Mathf.Min(px, s.wide / (s.stacked ? most : wide));
            var turn = new Basis(G.Up, s.yaw); Vector3 face = turn * G.Up; face = turn * new Vector3(0, 0, 1);
            float x = s.stacked ? 0f : -wide * px * 0.5f, y = s.stacked ? (s.text.Length - 1) * s.height * 0.5f : 0f;
            foreach (char ch in s.text)
            {
                if (!Sheet.Letter(ch, out Vector4 uv, out Rect g, out float step)) continue;
                float x0 = (s.stacked ? -step * px * 0.5f : x) + g.x * px, y0 = y + (g.y - 0.36f) * px, x1 = x0 + g.width * px, y1 = y0 + g.height * px;
                if (g.width > 0f)
                {
                    int k = p.v.Count;
                    for (int q = 0; q < 4; q++)
                    {
                        bool r = q == 1 || q == 2, t = q >= 2;
                        p.v.Add(U.Pos(s.at + turn * new Vector3(r ? x1 : x0, t ? y1 : y0, 0))); p.n.Add(U.Pos(face)); p.c.Add(new Color(s.color.x, s.color.y, s.color.z, 1f)); p.uv.Add(new Vector2(r ? uv.z : uv.x, t ? uv.w : uv.y)); p.glow.Add(new Vector2(s.glow, 0));
                    }
                    p.i.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
                }
                if (s.stacked) y -= s.height; else x += step * px;
            }
        }
    }
}
