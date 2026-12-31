using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Duskline
{
    /// Flat things that float in the world: menu, speedometer, map. Boxes and letters go into one mesh and one draw,
    /// sharp at any distance. Laid out in pixels from the top left corner, y down.
    public class Sheet
    {
        struct Glyph { public Vector4 uv; public float x, y, w, h, step; }
        static readonly Dictionary<int, Glyph> Letters = new Dictionary<int, Glyph>();
        static Texture2D _font;

        public static Color Hex(uint rgb, float a = 1f) => new Color(Lin((rgb >> 16) & 255), Lin((rgb >> 8) & 255), Lin(rgb & 255), a);
        static float Lin(uint b) { float c = b / 255f; return c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f); }
        public static Color Fade(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);
        // One look everywhere: black, paper and the red of the suit. Gold is only for "now", blue only for friends and slow motion.
        public static readonly Color Ink = Hex(0xf4f0e8), Dim = Hex(0xa3a5ab), Red = Hex(0xe0222b), Gold = Hex(0xffc62e), Blue = Hex(0x62bdff), Night = Hex(0x0b0c0f), Pane = Hex(0x16181c);
        public static readonly Color[] Medal = { Hex(0xffc62e), Hex(0xd3d8de), Hex(0xd8824a) };
        /// Headlines, bars and highlights all lean by this much.
        public const float LEAN = 0.17f;

        public readonly Transform root;
        public readonly float w, h, unit;
        public readonly Material mat;
        readonly Mesh _mesh;
        readonly List<Vector3> _v = new List<Vector3>(); readonly List<Color> _c = new List<Color>(); readonly List<Vector2> _uv = new List<Vector2>(), _uv2 = new List<Vector2>();
        readonly List<Vector4> _uv1 = new List<Vector4>(); readonly List<int> _i = new List<int>();

        public Sheet(string name, Transform parent, float width, float height, float metresPerPixel, int order)
        {
            w = width; h = height; unit = metresPerPixel;
            mat = Looks.Make("Panel");
            if (_font == null) Read();
            mat.SetTexture("_FontTex", _font);
            mat.renderQueue = 3000 + order;
            _mesh = new Mesh { name = name }; _mesh.MarkDynamic(); Looks.Always(_mesh);
            root = Looks.Put(name, parent, _mesh, mat).transform;
        }

        /// For words out in the city: the letters' texture, and where one stands in it and on its line.
        public static Texture2D Font { get { if (_font == null) Read(); return _font; } }
        public static bool Letter(char ch, out Vector4 uv, out Rect box, out float step)
        {
            if (_font == null) Read();
            bool any = Letters.TryGetValue(ch, out Glyph g); uv = g.uv; box = new Rect(g.x, g.y, g.w, g.h); step = g.step; return any;
        }

        static void Read()
        {
            _font = Resources.Load<Texture2D>("UI/letters");
            foreach (string line in Resources.Load<TextAsset>("UI/letters").text.Split('\n'))
            {
                string[] p = line.Split(' '); if (p.Length < 11) continue;
                float F(int k) => float.Parse(p[k], CultureInfo.InvariantCulture);
                Letters[int.Parse(p[0]) * 100000 + int.Parse(p[1])] = new Glyph { uv = new Vector4(F(2), F(3), F(4), F(5)), x = F(6), y = F(7), w = F(8), h = F(9), step = F(10) };
            }
        }

        public bool Shown => root.gameObject.activeSelf;
        public void Show(bool on) { if (Shown != on) root.gameObject.SetActive(on); }

        public void Begin() { _v.Clear(); _c.Clear(); _uv.Clear(); _uv1.Clear(); _uv2.Clear(); _i.Clear(); }

        public void End()
        {
            _mesh.Clear();
            _mesh.SetVertices(_v); _mesh.SetColors(_c); _mesh.SetUVs(0, _uv); _mesh.SetUVs(1, _uv1); _mesh.SetUVs(2, _uv2); _mesh.SetTriangles(_i, 0, false);
            Looks.Always(_mesh);
        }

        public Vector3 Local(float x, float y) => new Vector3((x - w * 0.5f) * unit, (h * 0.5f - y) * unit, 0f);

        void Corner(float x, float y, Color c, float u, float v, Vector4 kind, float a, float b) { _v.Add(Local(x, y)); _c.Add(c); _uv.Add(new Vector2(u, v)); _uv1.Add(kind); _uv2.Add(new Vector2(a, b)); }
        void Four() { int k = _v.Count - 4; _i.Add(k); _i.Add(k + 1); _i.Add(k + 2); _i.Add(k); _i.Add(k + 2); _i.Add(k + 3); }

        /// Rounded box round a middle, turned by a (clockwise). line > 0 draws only an edge that wide.
        public void Slab(float mx, float my, float hw, float hh, float r, Color c, float line = 0f, float a = 0f)
        {
            float cs = Mathf.Cos(a), sn = Mathf.Sin(a), gw = hw + 1.5f, gh = hh + 1.5f; var k = new Vector4(0, hw, hh, Mathf.Min(r, Mathf.Min(hw, hh)));
            void P(float x, float y) => Corner(mx + x * cs - y * sn, my + x * sn + y * cs, c, x, y, k, line, 0);
            P(-gw, -gh); P(gw, -gh); P(gw, gh); P(-gw, gh); Four();
        }

        public void Box(float x, float y, float bw, float bh, float r, Color c, float line = 0f) => Slab(x + bw * 0.5f, y + bh * 0.5f, bw * 0.5f, bh * 0.5f, r, c, line);

        /// How full something is, 0 to 1.
        public void Meter(float x, float y, float bw, float bh, float f, Color c) { Slant(x - 3f, y - 3f, bw + 6f, bh + 6f, Fade(Night, 0.78f)); Slant(x, y, bw, bh, Fade(Ink, 0.16f)); Slant(x, y, bw * Mathf.Clamp01(f), bh, c); }

        /// Text on as many lines as it needs, and smaller when that is more than there is room for. Returns how many.
        public int Wrap(string s, float x, float y, float px, float wide, Color c, bool bold = true, int most = 2, bool halo = false)
        {
            var rows = new List<string>(); float one = px * wide / Mathf.Max(1f, Keyed(s, 0f, 0f, px, c, bold, 0, false, false)); if (one > px * 0.8f && one < px) px = one * 0.995f;          // a little smaller beats one word left over
            for (; ; px *= 0.94f)
            {
                rows.Clear(); string row = "";
                foreach (string word in s.Split(' ')) { string more = row == "" ? word : row + " " + word; if (row != "" && Keyed(more, 0f, 0f, px, c, bold, 0, false, false) > wide) { rows.Add(row); row = word; } else row = more; }
                rows.Add(row); if (rows.Count <= most && Keyed(row, 0f, 0f, px, c, bold, 0, false, false) <= wide || px < 14f) break;
            }
            for (int k = 0; k < rows.Count; k++) Keyed(rows[k], x, y + k * px * 1.26f, px, c, bold, 0, halo);
            return rows.Count;
        }

        /// A bar with leaning ends.
        public void Slant(float x, float y, float bw, float bh, Color c, float lean = LEAN) { float k = bh * lean; if (bw > 0.5f) Shape(new Vector2(x + k, y), new Vector2(x + bw + k, y), new Vector2(x + bw, y + bh), new Vector2(x, y + bh), c); }

        /// A headline: capitals, heavy and leaning. wide: smaller when there is not that much room.
        public float Head(string s, float x, float y, float px, Color c, int align = 0, bool halo = false, float wide = 1e6f) { s = s.ToUpperInvariant(); return Text(s, x, y, Mathf.Min(px, px * wide / Mathf.Max(1f, Width(s, px))), c, true, align, halo, LEAN, 0.075f); }
        public static float Wide(string s, float px) => Width(s.ToUpperInvariant(), px);

        /// A headline on a leaning flag. Returns how wide the flag is.
        public float Flag(string s, float x, float y, float px, Color back, Color ink) { float bw = Wide(s, px) + px * 1.1f; Slant(x, y, bw, px * 1.4f, back); Head(s, x + bw * 0.5f + px * 0.06f, y + px * 1.06f, px, ink, 1); return bw; }

        /// A line from a to b.
        public void Line(Vector2 a, Vector2 b, float thick, Color c) { Vector2 d = b - a; Slab((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f, Mathf.Sqrt(d.x * d.x + d.y * d.y) * 0.5f + thick * 0.5f, thick * 0.5f, thick * 0.5f, c, 0f, Mathf.Atan2(d.y, d.x)); }
        public void Dot(float x, float y, float r, Color c, float line = 0f) => Slab(x, y, r, r, r, c, line);

        /// Any four corners, filled.
        public void Shape(Vector2 a, Vector2 b, Vector2 d, Vector2 e, Color c)
        {
            var k = new Vector4(0, 1e6f, 1e6f, 0);
            foreach (Vector2 p in new[] { a, b, d, e }) Corner(p.x, p.y, c, 0, 0, k, 0, 0);
            Four();
        }

        /// A round window on to _MapTex. at, right and up are in map units (0..1).
        public void Map(float mx, float my, float r, Vector2 at, Vector2 right, Vector2 up, Color c)
        {
            var k = new Vector4(2, 0, 0, 0); float g = 1.02f;
            void P(float x, float y) => Corner(mx + x * r, my - y * r, c, at.x + right.x * x + up.x * y, at.y + right.y * x + up.y * y, k, x, y);
            P(-g, g); P(g, g); P(g, -g); P(-g, -g); Four();
        }

        /// A square cut out of the map, north up. at: its middle, wide and high: how much it shows, all in map units (0..1).
        public void Chart(float x, float y, float bw, float bh, Vector2 at, float wide, float high)
        {
            var k = new Vector4(3, 0, 0, 0);
            void P(float u, float v) => Corner(x + u * bw, y + v * bh, Color.white, at.x + (u - 0.5f) * wide, at.y + (v - 0.5f) * high, k, 0, 0);
            P(0, 0); P(1, 0); P(1, 1); P(0, 1); Four();
        }

        public static float Width(string s, float px, bool bold = true)
        {
            float x = 0f; int face = bold ? 0 : 100000;
            foreach (char ch in s) if (Letters.TryGetValue(face + ch, out Glyph g)) x += g.step;
            return x * px;
        }

        /// y is the line the letters stand on. align: 0 left, 1 middle, 2 right. halo: a dark rim, for text over the city.
        public float Text(string s, float x, float y, float px, Color c, bool bold = true, int align = 0, bool halo = false, float lean = 0f, float heavy = 0f)
        {
            float width = Width(s, px, bold), from = x - width * align * 0.5f;
            for (int pass = halo ? 0 : 1; pass < 2; pass++)
            {
                float at = from; int face = bold ? 0 : 100000; Color col = pass == 0 ? Fade(Night, 0.75f * c.a) : c;
                foreach (char ch in s)
                {
                    if (!Letters.TryGetValue(face + ch, out Glyph g)) continue;
                    if (g.w > 0f)
                    {
                        float x0 = at + g.x * px, y1 = y - g.y * px, x1 = x0 + g.w * px, y0 = y1 - g.h * px; var k = new Vector4(1, 0, 0, 0); float fat = pass == 0 ? 0.36f + heavy : heavy, up = (y - y0) * lean, down = (y - y1) * lean;
                        Corner(x0 + up, y0, col, g.uv.x, g.uv.w, k, fat, 0); Corner(x1 + up, y0, col, g.uv.z, g.uv.w, k, fat, 0); Corner(x1 + down, y1, col, g.uv.z, g.uv.y, k, fat, 0); Corner(x0 + down, y1, col, g.uv.x, g.uv.y, k, fat, 0); Four();
                    }
                    at += g.step * px;
                }
            }
            return width;
        }

        /// Text with buttons in it: [web] becomes a key cap that says what to press. show: false only measures.
        public float Keyed(string s, float x, float y, float px, Color c, bool bold = true, int align = 0, bool halo = false, bool show = true)
        {
            float Run(float at, bool draw)
            {
                for (int i = 0; i < s.Length;)
                {
                    int a = s.IndexOf('[', i), b = a < 0 ? -1 : s.IndexOf(']', a); if (b < 0) a = s.Length;
                    if (a > i) { string t = s.Substring(i, a - i); if (draw) Text(t, at, y, px, c, bold, 0, halo); at += Width(t, px, bold); }
                    if (b < 0) break;
                    string k = Keys.Name(s.Substring(a + 1, b - a - 1)); float w = Mathf.Max(Width(k, px * 0.82f) + px * 0.56f, px * 1.2f);
                    if (draw) { Box(at, y - px * 0.93f, w, px * 1.24f, px * 0.16f, Fade(Night, 0.9f)); Box(at, y - px * 0.93f, w, px * 1.24f, px * 0.16f, Fade(Ink, 0.8f), px * 0.07f); Text(k, at + w * 0.5f, y - px * 0.03f, px * 0.82f, Ink, true, 1); }
                    at += w; i = b + 1;
                }
                return at;
            }
            float width = Run(0f, false); if (show) Run(x - width * align * 0.5f, true); return width;
        }

        public static string Clock(float t) { int m = (int)(t / 60f); return m + ":" + (t - m * 60f).ToString("00.00", CultureInfo.InvariantCulture); }
    }
}
