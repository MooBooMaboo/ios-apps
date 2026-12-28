using System;
using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// Speed, clock and gates, floating low in view.
    public class Hud
    {
        public readonly Sheet sheet;
        string _key = "";
        public Hud(Transform parent) { sheet = new Sheet("Speed", parent, 640, 300, 0.00105f, 50); }

        public void Put(float v, Run run, string line, bool loud, float dist, int flips)
        {
            int kmh = Mathf.RoundToInt(v * 3.6f); bool racing = run != null && !run.done;
            string key = kmh + "|" + (racing ? Mathf.FloorToInt(run.time * 10f) + " " + run.next + " " + Mathf.RoundToInt(dist) : "") + "|" + line + "|" + loud + "|" + flips;
            if (key == _key) return;
            _key = key;
            Sheet s = sheet; s.Begin();
            const float cx = 320f, cy = 330f;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i <= 40; i++)
                {
                    float a = (i / 40f - 0.5f) * 1.5f; bool on = i / 40f <= v / 45f; float r0 = i % 10 == 0 ? 184f : 195f, mid = (r0 + 210f) * 0.5f, half = (210f - r0) * 0.5f;
                    Color c = on ? (i > 31 ? Sheet.Pink : i > 20 ? Sheet.Gold : Sheet.Mint) : Sheet.Fade(Sheet.Ink, 0.28f);
                    float x = cx + Mathf.Sin(a) * mid, y = cy - Mathf.Cos(a) * mid;
                    if (pass == 0) s.Slab(x, y, 4.5f, half + 2f, 4f, Sheet.Fade(Sheet.Night, 0.55f), 0f, a); else s.Slab(x, y, 2.5f, half, 2.5f, c, 0f, a);
                }
            s.Text(kmh.ToString(), cx, 226, 92, Sheet.Ink, true, 1, true);
            s.Text("km/h", cx, 256, 25, Sheet.Dim, true, 1, true);
            if (racing)
            {
                int m = -1; for (int i = 0; i < 3; i++) if (m < 0 && run.time <= run.route.medals[i]) m = i;
                s.Text(Sheet.Clock(run.time), 208, 242, 40, Sheet.Ink, true, 2, true);
                s.Text(m < 0 ? "no medal" : Routes.Medals[m] + " " + run.route.medals[m] + "s", 208, 271, 25, m < 0 ? Sheet.Dim : Sheet.Medal[m], true, 2, true);
                s.Text(run.next + "/" + run.route.gates.Length, 432, 242, 40, Sheet.Gold, true, 0, true);
                s.Text(Mathf.RoundToInt(dist) + " m", 432, 271, 25, Sheet.Dim, true, 0, true);
            }
            else if (flips > 1) s.Text("flip ×" + flips, 432, 242, 38, Sheet.Mint, true, 0, true);
            if (line != "")
            {
                float w = Sheet.Width(line, 33f) + 52f;
                s.Box(cx - w * 0.5f, 18, w, 56, 28, Sheet.Fade(Sheet.Night, 0.86f));
                s.Text(line, cx, 57, 33, loud ? Sheet.Gold : Sheet.Ink, true, 1);
            }
            s.End();
        }
    }

    /// The island from above, turning with you: streets, roofs by height, trains, gates and the way home.
    public class MiniMap
    {
        const int W = 912, H = 1072;
        const float R = 150f, REACH = 170f;             // on the sheet, and in metres
        public readonly Sheet sheet;

        public MiniMap(Transform parent, City city, Daylight light)
        {
            sheet = new Sheet("Map", parent, 340, 340, 0.00100f, 48);
            var px = new Color32[W * H];
            Vector3 V(float r, float g, float b) => new Vector3(r, g, b);
            Vector3 sea = V(0.075f, 0.115f, 0.21f), street = V(0.23f, 0.17f, 0.29f), pave = V(0.30f, 0.23f, 0.36f), low = V(0.47f, 0.35f, 0.50f), high = V(1.0f, 0.83f, 0.74f), park = V(0.20f, 0.42f, 0.32f);
            for (int z = 0; z < H; z++)
                for (int x = 0; x < W; x++)
                {
                    float wx = x + 0.5f - W * 0.5f, wz = z + 0.5f - H * 0.5f; Vector3 c;
                    if (Mathf.Abs(wx) > City.HALF_X || Mathf.Abs(wz) > City.HALF_Z) c = sea;
                    else
                    {
                        float h = light.RoofAt(wx, wz);
                        if (h > 3f)
                        {
                            // Lit from the top left, so blocks read as solid.
                            float slope = Mathf.Clamp((h - light.RoofAt(wx - 1.5f, wz - 1.5f)) * 0.03f, -0.35f, 0.35f);
                            c = Vector3.Lerp(low, high, Mathf.Clamp01((h - 15f) / 170f)) * (1f + slope * 0.6f);
                        }
                        else
                        {
                            float bx = Mathf.Abs(G.PosMod(wx, City.PITCH_X) - City.PITCH_X * 0.5f), bz = Mathf.Abs(G.PosMod(wz, City.PITCH_Z) - City.PITCH_Z * 0.5f);
                            bool block = bx < City.BLOCK_X * 0.5f + 4f && bz < City.BLOCK_Z * 0.5f + 4f;
                            c = !block ? street : City.IsPark(Mathf.FloorToInt(wx / City.PITCH_X), Mathf.FloorToInt(wz / City.PITCH_Z)) ? park : pave;
                            if (Mathf.Abs(Mathf.Abs(wx - Movers.Rail.X) - Movers.Rail.TRACK) < 0.8f) c = V(0.55f, 0.42f, 0.60f);
                        }
                    }
                    px[z * W + x] = new Color32((byte)(Mathf.Clamp01(c.x) * 255f), (byte)(Mathf.Clamp01(c.y) * 255f), (byte)(Mathf.Clamp01(c.z) * 255f), 255);
                }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true, false) { name = "Map", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            t.SetPixels32(px); t.Apply(true, true);
            sheet.mat.SetTexture("_MapTex", t);
        }

        /// look: the way you face, level. All in game space.
        public void Draw(Vector3 eye, Vector3 look, Run run, City city)
        {
            Sheet s = sheet; s.Begin();
            const float c = 170f; float k = R / REACH; var f = new Vector2(look.x, look.z); var r = new Vector2(-look.z, look.x);
            s.Slab(c, c, R + 7f, R + 7f, R + 7f, Sheet.Fade(Sheet.Night, 0.80f));
            s.Map(c, c, R, new Vector2(eye.x / W + 0.5f, eye.z / H + 0.5f), new Vector2(r.x * REACH / W, r.y * REACH / H), new Vector2(f.x * REACH / W, f.y * REACH / H), new Color(1, 1, 1, 0.94f));
            s.Slab(c, c, R + 5f, R + 5f, R + 5f, Sheet.Fade(Sheet.Ink, 0.55f), 3f);

            // Where something is on the sheet; pinned to the edge when it is off the map.
            Vector2 At(Vector3 p, bool pin, out bool off)
            {
                var d = new Vector2(p.x - eye.x, p.z - eye.z); float x = (d.x * r.x + d.y * r.y) * k, y = (d.x * f.x + d.y * f.y) * k, l = Mathf.Sqrt(x * x + y * y);
                off = l > R - 12f; if (off && pin) { x *= (R - 12f) / l; y *= (R - 12f) / l; }
                return new Vector2(c + x, c - y);
            }
            float turn = Mathf.Atan2(f.x, -f.y);
            Movers.Rail rail = city.world.movers.rail;
            for (int car = 0; car < Movers.Rail.CARS * 2; car++)
            {
                Vector2 p = At(city.world.movers.Origin(Movers.TRAIN + car), false, out bool off);
                if (!off) s.Slab(p.x, p.y, 3.4f, Movers.Rail.LENGTH * 0.5f * k, 2f, Sheet.Mint, 0f, -turn);
            }
            Vector2 home = At(city.starts[0].pos, true, out _);
            s.Slab(home.x, home.y, 10f, 10f, 3f, Sheet.Night, 0f, 0.785f); s.Slab(home.x, home.y, 6.5f, 6.5f, 2f, Sheet.Pink, 0f, 0.785f);
            if (run != null && !run.done)
                for (int g = 2; g >= 0; g--)
                {
                    if (!run.Gate(g, out Vector3 at)) continue;
                    Vector2 p = At(at, g == 0, out bool off); if (off && g > 0) continue;
                    float size = g == 0 ? 11f : 7f;
                    s.Slab(p.x, p.y, size + 3f, size + 3f, size + 3f, Sheet.Night); s.Slab(p.x, p.y, size, size, size, g == 0 ? Sheet.Gold : Sheet.Fade(Sheet.Gold, 0.55f), 4f);
                }
            // North, and you.
            Vector2 n = At(eye + new Vector3(0, 0, -9999f), true, out _); s.Text("N", n.x, n.y + 8f, 24, Sheet.Ink, true, 1, true);
            void Arrow(float q, Color col) { var tail = new Vector2(c, c + 6f * q); s.Shape(new Vector2(c, c - 17f * q), new Vector2(c + 11f * q, c + 12f * q), tail, tail, col); s.Shape(new Vector2(c, c - 17f * q), tail, tail, new Vector2(c - 11f * q, c + 12f * q), col); }
            Arrow(1.45f, Sheet.Night); Arrow(1f, Sheet.Ink);
            s.End();
        }
    }

    /// Routes and settings.
    public class Menu
    {
        public class Item { public Rect at; public string label = "", sub = "", value = ""; public Color tint = Sheet.Mint; public bool main; public Action act; }
        public readonly Sheet sheet;
        public string title = "";
        public readonly List<(string, Color)> lines = new List<(string, Color)>();
        public readonly List<Item> items = new List<Item>();
        public int hover = -1;

        public Menu(Transform parent) { sheet = new Sheet("Menu", parent, 1140, 900, 0.00125f, 60); sheet.Show(false); }

        public void Draw()
        {
            Sheet s = sheet; s.Begin();
            s.Box(4, 4, s.w - 8, s.h - 8, 40, Sheet.Fade(Sheet.Hex(0x160a21), 0.965f)); s.Box(4, 4, s.w - 8, s.h - 8, 40, Sheet.Fade(Sheet.Ink, 0.16f), 3f);
            s.Text(title, 56, 104, 74, Sheet.Ink);
            for (int i = 0; i < lines.Count; i++) s.Text(lines[i].Item1, 56, 150 + i * 36, 30, lines[i].Item2, false);
            for (int i = 0; i < items.Count; i++)
            {
                Item b = items[i]; bool hot = i == hover; Rect r = b.at; float right = r.x + r.width - 26f;
                s.Box(r.x, r.y, r.width, r.height, 20, hot ? Sheet.Ink : b.main ? Sheet.Pink : Sheet.Fade(Sheet.Ink, 0.10f));
                Color ink = hot || b.main ? Sheet.Plum : Sheet.Ink;
                s.Text(b.label, r.x + 26, r.y + (b.sub != "" ? 46f : r.height * 0.5f + 12f), 36, ink);
                if (b.sub != "") s.Text(b.sub, r.x + 26, r.y + 79, 26, hot ? Sheet.Mauve : Sheet.Dim, false);
                if (b.value != "") s.Text(b.value, right, r.y + r.height * 0.5f + 11, 32, hot ? Sheet.Mauve : b.tint, true, 2);
            }
            s.End();
        }

        /// Where a ray meets the sheet, in its own plane (Unity space in, sheet metres out).
        public bool Trace(Vector3 from, Vector3 dir, out Vector3 at)
        {
            Quaternion back = Quaternion.Inverse(sheet.root.rotation); Vector3 o = back * (from - sheet.root.position), d = back * dir; at = Vector3.zero;
            if (Mathf.Abs(d.z) < 1e-5f || -o.z / d.z < 0f) return false;
            at = o + d * (-o.z / d.z);
            return Mathf.Abs(at.x) < sheet.w * sheet.unit * 0.5f && Mathf.Abs(at.y) < sheet.h * sheet.unit * 0.5f;
        }

        /// True when a new button lights up.
        public bool Point(bool any, Vector3 at)
        {
            int n = -1;
            if (any)
            {
                float x = at.x / sheet.unit + sheet.w * 0.5f, y = sheet.h * 0.5f - at.y / sheet.unit;
                for (int i = 0; i < items.Count; i++) { Rect r = items[i].at; if (x >= r.x && y >= r.y && x < r.x + r.width && y < r.y + r.height) n = i; }
            }
            if (n == hover) return false;
            hover = n; Draw();
            return n >= 0;
        }
    }
}
