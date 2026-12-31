using System;
using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// Speed, clock and gates, floating low in view. No boxes: only what matters now, big enough to read without looking for it.
    public class Hud
    {
        public readonly Sheet sheet;
        string _key = "";
        public Hud(Transform parent) { sheet = new Sheet("Speed", parent, 640, 300, 0.00105f, 50); }

        public void Put(float v, Run run, string line, float dist, int flips, Fight fight = null, Bout bout = null)
        {
            int kmh = Mathf.RoundToInt(v * 3.6f); bool racing = run != null && !run.done, close = fight != null && fight.On && fight.near;
            string key = kmh + "|" + (racing ? Mathf.FloorToInt(run.time * 10f) + " " + run.next + " " + Mathf.RoundToInt(dist) : "") + "|" + line + "|" + flips + close + (close || bout != null ? "|" + fight.Left + " " + (bout?.wave ?? 0) + " " + Mathf.CeilToInt(fight.focus * 0.5f) + " " + fight.combo + fight.tempo.Full + fight.charged + fight.spark + Mathf.CeilToInt(fight.webs * 4f) : "") + (fight != null ? "|" + Mathf.CeilToInt(fight.tempo.left * 0.5f) + fight.tempo.on : "");
            if (key == _key) return;
            _key = key;
            Sheet s = sheet; s.Begin(); const float cx = 320f;
            if (close) Brawl(s, fight, bout); else if (kmh > 3 || racing || bout != null || flips > 1 || fight != null && fight.tempo.on)          // nothing to say while you stand about
            {
                s.Head(kmh.ToString(), cx, 232, 104, Sheet.Ink, 1, true); s.Text("km/h", cx, 284, 26, Sheet.Ink, true, 1, true); s.Meter(cx - 90f, 246, 180, 7, v / 45f, v > 34f ? Sheet.Red : Sheet.Ink);
                void Side(bool left, string big, string small, Color sc) { float x = left ? 196f : 444f; int al = left ? 2 : 0; s.Head(big, x, 226, 50, Sheet.Ink, al, true, 184f); s.Text(small, x, 260, 28, sc, true, al, true); }
                if (racing)
                {
                    int m = -1; for (int i = 0; i < 3; i++) if (m < 0 && run.time <= run.route.medals[i]) m = i;
                    Side(true, Sheet.Clock(run.time), m < 0 ? "no medal" : Routes.Medals[m] + " " + run.route.medals[m] + "s", m < 0 ? Sheet.Dim : Sheet.Medal[m]); Side(false, run.next + "/" + run.route.gates.Length, Mathf.RoundToInt(dist) + " m", Sheet.Ink);
                }
                else if (bout != null) { Side(true, fight.Left + " left", "wave " + (bout.wave + 1) + " of " + bout.plan.waves.Length, Sheet.Ink); Side(false, Mathf.CeilToInt(fight.focus / Fight.FOCUS * 100f) + "%", "health", Health(fight)); }
                else if (flips > 1) Side(false, "×" + flips, "flips", Sheet.Ink);
                else if (fight != null && (fight.tempo.on || fight.tempo.left < 99f)) { s.Meter(446, 212, 150, 9, fight.tempo.left / Tempo.FULL, fight.tempo.on ? Sheet.Blue : Sheet.Ink); s.Text(fight.tempo.on ? "slow motion" : "focus", 444, 256, 28, fight.tempo.on ? Sheet.Blue : Sheet.Ink, true, 0, true); }
            }
            if (line != "")
            {
                float wide = s.Keyed(line, 0f, 0f, 34f, Sheet.Ink, true, 0, false, false), px = Mathf.Min(34f, 34f * (s.w - 76f) / wide), w = wide * px / 34f + 64f;
                s.Slant(cx - w * 0.5f - 5f, 14, w, 58, Sheet.Fade(Sheet.Night, 0.86f)); s.Keyed(line, cx, 43f + px * 0.33f, px, Sheet.Ink, true, 1);
            }
            s.End();
        }

        static Color Health(Fight f) => f.focus / Fight.FOCUS > 0.35f ? Sheet.Ink : Sheet.Red;

        /// In a fight: how you are, what you have left, and how well it is going. How fast you walk is nobody's business then.
        static void Brawl(Sheet s, Fight fight, Bout bout)
        {
            void Name(string t, float y) => s.Head(t, 128, y, 25, Sheet.Ink, 2, true);
            Name("health", 188); s.Meter(146, 167, 446, 24, fight.focus / Fight.FOCUS, Health(fight));
            // Nine in a row: a finisher. The bar full: charged fists. The button is for slow motion.
            Tempo q = fight.tempo; Color c = q.on ? Sheet.Blue : q.Full ? Sheet.Gold : Sheet.Ink;
            Name("focus", 224); s.Meter(146, 209, 446, 12, q.left / Tempo.FULL, c);
            Name("webs", 262); for (int k = 0; k < Fight.WEBS; k++) s.Meter(146f + k * 19.5f, 243, 11, 18, fight.webs - k, fight.webs < 3f ? Sheet.Red : Sheet.Ink);
            if (fight.charged) s.Head("Finish them", 592, 264, 32, Sheet.Gold, 2, true); else if (fight.spark > 0) s.Head("Charged ×" + fight.spark, 592, 264, 32, Sheet.Blue, 2, true); else if (q.Full && !q.on && !fight.pure) { if (fight.fists) s.Head("Fists together", 592, 264, 25, c, 2, true); } else s.Keyed(q.on ? "[slow] normal" : "[slow] slow motion", 592, 262, 26, c, true, 2, true);
            if (bout != null) { float w = s.Head(fight.Left + " left", 146, 142, 44, Sheet.Ink, 0, true); s.Text("wave " + (bout.wave + 1) + " of " + bout.plan.waves.Length, 170f + w, 142, 28, Sheet.Ink, true, 0, true); }
            if (fight.combo > 1) { Color hot = fight.charged ? Sheet.Gold : Sheet.Ink; s.Head("×" + fight.combo, 592, 146, 88, hot, 2, true); }
        }
    }

    /// The mission you are on: the one thing to do now, big, with the button for it. Below that what you hear on the radio, and only as long as it takes to read.
    public class Card
    {
        public readonly Sheet sheet; string _key = ""; public bool title;          // title: only the name of the part is up
        public Card(Transform parent) { sheet = new Sheet("Lesson", parent, 940, 320, 0.00105f, 51); }
        const string FRIEND = "Wren";

        public void Put(Lesson l, bool vr)
        {
            Lesson.Step q = l.Here; bool fresh = l.at > 0 && l.since < 1.6f, at = (q.to >= 0 || q.then != null) && (l.used || l.busy), stuck = !l.used && !at && (l.since > 14f || l.misses > 0) && q.hint != null, talk = l.since < 10f && q.why != ""; title = q.part != null && l.done == 0 && l.misses == 0 && !l.used && l.since < 3f;
            string key = l.at + " " + l.done + fresh + title + at + l.used + stuck + talk + l.left + vr + l.plain + l.misses; if (key == _key) return; _key = key;
            Sheet s = sheet; s.Begin(); Color dark = Sheet.Fade(Sheet.Night, 0.84f);
            if (l.Over || title)
            {
                s.Slant(8, 58, s.w - 40, 152, dark); int part = Lesson.PartOf(l.at); s.Flag(l.Over ? "Mission complete" : l.at == 0 ? "Mission 1" : part < Lesson.PARTS ? "Part " + (part + 1) + " of " + Lesson.PARTS : "Extra", 52, 26, 38, Sheet.Red, Sheet.Ink);
                s.Head(l.Over ? l.first < Lesson.MAIN ? "The ferry is safe" : "That is all of them" : l.at == 0 ? "Light the way" : q.part, 54, 180, 118, Sheet.Ink, 0, false, s.w - 130f); s.End(); return;
            }
            string count = l.Now == Skill.Gang && l.left > 0 ? l.left + " left" : q.times > 1 ? l.done + "/" + q.times : "", todo = at ? (q.then == null || l.plain ? "Now get to the light" : q.then) : l.plain ? "Get to the light" : vr ? q.vr : q.desk;
            float room = s.w - 96f - (count == "" ? 0f : Sheet.Wide(count, 60f) + 34f), one = s.Keyed(todo, 0f, 0f, 44f, Sheet.Ink, true, 0, false, false); bool two = one > room * 1.25f; float high = two ? 134f : 84f, wide = Mathf.Max(420f, two || count != "" ? s.w - 24f : Mathf.Min(one, room) + 76f);
            s.Slant(0, 40, wide, high, dark); s.Flag(l.misses > 0 && l.since < 3f ? "Once more" : fresh ? "Nice" : q.name, 22, 2, 34, fresh ? Sheet.Ink : Sheet.Red, fresh ? Sheet.Night : Sheet.Ink);
            s.Wrap(todo, 38, 40f + (two ? 58f : 58f), 44, room, Sheet.Ink); if (count != "") s.Head(count, s.w - 46f, 40f + high * 0.5f + 22f, 60, Sheet.Ink, 2);
            if (l.at == 0) s.Keyed("[menu] menu", s.w - 20f, 28, 30, Sheet.Ink, true, 2, true);
            if (stuck || talk)
            {
                string who = stuck ? "Tip" : FRIEND; float x = 34f, y = 40f + high + 46f;
                if (who != "") x += s.Head(who, x, y, 36, stuck ? Sheet.Gold : Sheet.Ink, 0, true) + 20f;
                s.Wrap(stuck ? q.hint : q.why, x, y, 36, s.w - x - 20f, Sheet.Ink, false, 2, true);
            }
            s.End();
        }
    }

    /// The island from above, turning with you: streets, roofs by height, trains, gates and the way home.
    public class MiniMap
    {
        public const int W = 912, H = 1072; public readonly Texture2D art;
        const float R = 150f, REACH = 170f;             // on the sheet, and in metres
        public readonly Sheet sheet;

        public MiniMap(Transform parent, City city, Daylight light)
        {
            sheet = new Sheet("Map", parent, 340, 340, 0.00100f, 48);
            var px = new Color32[W * H];
            Vector3 V(float r, float g, float b) => new Vector3(r, g, b);
            Vector3 sea = V(0.055f, 0.085f, 0.115f), street = V(0.17f, 0.18f, 0.20f), pave = V(0.235f, 0.245f, 0.265f), low = V(0.33f, 0.345f, 0.37f), high = V(0.80f, 0.80f, 0.79f), park = V(0.17f, 0.29f, 0.22f);
            for (int z = 0; z < H; z++)
                for (int x = 0; x < W; x++)
                {
                    float wx = x + 0.5f - W * 0.5f, wz = z + 0.5f - H * 0.5f; Vector3 c;
                    if (Mathf.Abs(wx) > City.HALF_X - 8f || Mathf.Abs(wz) > City.HALF_Z - 8f) c = sea;          // a rim of it: everything past the edge is drawn like the edge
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
                            if (Mathf.Abs(Mathf.Abs(wx - Movers.Rail.X) - Movers.Rail.TRACK) < 0.8f) c = V(0.45f, 0.47f, 0.50f);
                        }
                    }
                    px[z * W + x] = new Color32((byte)(Mathf.Clamp01(c.x) * 255f), (byte)(Mathf.Clamp01(c.y) * 255f), (byte)(Mathf.Clamp01(c.z) * 255f), 255);
                }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true, false) { name = "Map", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            t.SetPixels32(px); t.Apply(true, true);
            sheet.mat.SetTexture("_MapTex", art = t);
        }

        /// look: the way you face, level. All in game space.
        public void Draw(Vector3 eye, Vector3 look, Run run, City city, List<Friend> friends, List<Foe> foes, Bout crime = null, float now = 0f)
        {
            Sheet s = sheet; s.Begin();
            const float c = 170f; float k = R / REACH; var f = new Vector2(look.x, look.z); var r = new Vector2(-look.z, look.x);
            s.Dot(c, c, R + 7f, Sheet.Fade(Sheet.Night, 0.9f));
            s.Map(c, c, R, new Vector2(eye.x / W + 0.5f, eye.z / H + 0.5f), new Vector2(r.x * REACH / W, r.y * REACH / H), new Vector2(f.x * REACH / W, f.y * REACH / H), Color.white);
            s.Dot(c, c, R + 4f, Sheet.Ink, 3.5f);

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
                if (!off) s.Slab(p.x, p.y, 3.4f, Movers.Rail.LENGTH * 0.5f * k, 2f, Sheet.Ink, 0f, -turn);
            }
            Vector2 home = At(city.starts[0].pos, true, out _);
            s.Slab(home.x, home.y, 10f, 10f, 3f, Sheet.Night, 0f, 0.785f); s.Slab(home.x, home.y, 6.5f, 6.5f, 2f, Sheet.Ink, 0f, 0.785f);
            foreach (Friend q in friends) { Vector2 p = At(q.Pos, true, out _); s.Slab(p.x, p.y, 11f, 11f, 11f, Sheet.Night); s.Slab(p.x, p.y, 8f, 8f, 8f, Sheet.Blue); }
            if (crime != null)          // trouble: it beats, and it sticks to the edge when it is further than the map
            {
                Vector2 p = At(crime.mid, true, out _); float beat = 1f + 0.22f * Mathf.Sin(now * 6f); s.Slab(p.x, p.y, 15f * beat, 15f * beat, 15f * beat, Sheet.Fade(Sheet.Red, 0.4f)); s.Slab(p.x, p.y, 11f, 11f, 11f, Sheet.Night); s.Slab(p.x, p.y, 9f, 9f, 9f, Sheet.Red); s.Text("!", p.x, p.y + 7f, 21, Sheet.Ink, true, 1);
            }
            foreach (Foe q in foes) if (q.mood != Mood.Out) { Vector2 p = At(q.pos, true, out _); s.Slab(p.x, p.y, 8f, 8f, 8f, Sheet.Night); s.Slab(p.x, p.y, 5.5f, 5.5f, 5.5f, Sheet.Red); }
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

    /// The menus: a list of big words down the left. What the one you point at means, and how you did, fills the right: the map, a list of moves, your times.
    public class Menu
    {
        public class Item
        {
            public Rect at; public string label = "", value = "", head = "", sub = ""; public bool main, back, big; public Action act;          // big: the head is a result, in huge figures
            public string[] stops, choices; public int mark = -1, pick = -1;                      // stops: a list you work through, mark: the one you are at. choices: what it can be set to, pick: what it is
            public Vector3[][] paths; public Vector3[] spots; public Vector3? you; public int spot = -1;          // on the map
            public readonly List<(string name, string value, Color ink)> facts = new List<(string, string, Color)>();
            public bool Mapped => paths != null || spots != null;
        }
        public readonly Sheet sheet;
        public string title = "", foot = "";                                                      // foot: a word about the whole page
        public readonly List<Item> items = new List<Item>();
        public int hover = -1, kept;                                                              // kept: the last one you pointed at, so the right side does not jump about
        float _slide = 1f;
        public float Unit => sheet.unit * sheet.root.localScale.x;                                // on the sign it is bigger
        const float SPLIT = 600f, IN = 56f, OUT = 552f;

        public Menu(Transform parent, Texture2D map) { sheet = new Sheet("Menu", parent, 1140, 900, 0.00125f, 60); sheet.mat.SetTexture("_MapTex", map); sheet.Show(false); }

        /// Give every row its place: the main one tall, the rest as tall as fits, and no gaps to miss between them.
        public void Lay()
        {
            float y = 168f, end = sheet.h - 34f; int big = 0; foreach (Item b in items) if (b.main) big++;
            float row = Mathf.Min(76f, (end - y - big * 92f) / Mathf.Max(1, items.Count - big));
            foreach (Item b in items) { float h = b.main ? 92f : row; b.at = new Rect(0f, b.back ? end - h : y, SPLIT, h); y += h; }
        }

        public void Draw()
        {
            Sheet s = sheet; s.Begin(); if (kept >= items.Count) kept = 0;
            s.Box(0, 0, SPLIT, s.h, 0, Sheet.Night); s.Box(SPLIT, 0, s.w - SPLIT, s.h, 0, Sheet.Pane);
            s.Head(title, IN, 124, 96, Sheet.Ink, 0, false, OUT - IN);
            for (int i = 0; i < items.Count; i++)
            {
                Item b = items[i]; bool hot = i == hover; Rect r = b.at; float px = b.main ? 66f : Mathf.Min(48f, r.height * 0.62f), y = r.y + r.height * 0.5f + px * 0.35f, x = IN + (hot ? 12f * _slide : 0f), lean = r.height * Sheet.LEAN;
                if (hot) { float to = Mathf.Lerp(60f, SPLIT - 18f, _slide); s.Shape(new Vector2(0, r.y), new Vector2(to + lean, r.y), new Vector2(to, r.y + r.height), new Vector2(0, r.y + r.height), Sheet.Red); Print(s, to - 96f, r.y, r.height); }
                else if (i == kept) s.Shape(new Vector2(0, r.y), new Vector2(14f + lean, r.y), new Vector2(14f, r.y + r.height), new Vector2(0, r.y + r.height), Sheet.Red);
                float right = OUT; if (b.value != "") right -= s.Text(b.value, OUT, y, px * 0.72f, hot ? Sheet.Ink : Sheet.Dim, true, 2) + 20f;
                s.Head(b.label, x, y, px, Sheet.Ink, 0, false, right - x);
            }
            if (items.Count > 0) Side(s, items[kept]);
            s.End();
        }

        /// Printed dots that thicken towards the end of the red bar.
        static void Print(Sheet s, float x, float y, float h) { const float D = 11f; for (int c = 0; c < 9; c++) for (float at = y + (c % 2 == 0 ? D * 0.5f : D); at < y + h - 3f; at += D) s.Dot(x + c * D + (y + h - at) * Sheet.LEAN, at, 0.6f + c * 0.42f, Sheet.Fade(Sheet.Night, 0.42f)); }

        /// The right side, about one item.
        void Side(Sheet s, Item b)
        {
            const float L = SPLIT + 44f; float R = s.w - 44f, wide = R - L, y = 100f; string head = b.head != "" ? b.head : b.label;
            if (b.Mapped)
            {
                float need = (b.big ? 172f : 104f) + (b.sub == "" ? 0f : s.Wrap(b.sub, L, -9999f, 30, wide, Sheet.Ink, false, 3) * 38f + 4f) + b.facts.Count * 44f; Map(s, b, SPLIT, 0f, s.w - SPLIT, s.h - need); y = s.h - need + (b.big ? 6f : 66f);
            }
            if (b.big) { y += 104f; s.Head(head, L, y, 128, Sheet.Ink, 0, false, wide); y += 56f; } else { s.Head(head, L, y, 54, Sheet.Ink, 0, false, wide); y += 50f; }
            if (b.sub != "") y += s.Wrap(b.sub, L, y, 30, wide, Sheet.Dim, false, 3) * 38f + 4f;
            if (b.choices != null)
            {
                y += 34f; for (int k = 0; k < b.choices.Length; k++, y += 58f) { bool on = k == b.pick; if (on) s.Slant(L - 4f, y - 30f, 14f, 36f, Sheet.Red); s.Text(char.ToUpper(b.choices[k][0]) + b.choices[k].Substring(1), L + 34f, y, 38, on ? Sheet.Ink : Sheet.Dim, on); }
            }
            if (b.stops != null) Stops(s, b, L, y + 14f, wide);
            else { float step = Mathf.Min(44f, (s.h - 24f - y) / Mathf.Max(1, b.facts.Count)); foreach ((string name, string value, Color ink) in b.facts) { float w = s.Keyed(value, R, y, 30, ink, true, 2); s.Text(name, L, y, 30 * Mathf.Min(1f, (wide - w - 16f) / Mathf.Max(1f, Sheet.Width(name, 30, false))), Sheet.Dim, false); y += step; } }
            if (foot != "") s.Wrap(foot, L, s.h - 180f, 30, wide, Sheet.Ink, false, 4);
        }

        /// A line with a stop for every part: behind you, where you are, still to come.
        static void Stops(Sheet s, Item b, float x, float y, float wide)
        {
            int n = b.stops.Length, cols = n > 18 ? 2 : 1, rows = (n + cols - 1) / cols; float step = Mathf.Min(46f, (s.h - 40f - y) / Mathf.Max(1, rows - 1)), px = Mathf.Min(30f, step * 0.8f);
            for (int c = 0; c < cols; c++)
            {
                int from = c * rows, to = Mathf.Min(n, from + rows) - 1; float at = x + 9f + c * wide / cols; if (to > from) s.Line(new Vector2(at, y), new Vector2(at, y + (to - from) * step), 5f, Sheet.Fade(Sheet.Ink, 0.22f));
                int far = Mathf.Min(b.mark, to); if (far > from) s.Line(new Vector2(at, y), new Vector2(at, y + (far - from) * step), 5f, Sheet.Red);
                for (int k = from; k <= to; k++)
                {
                    float my = y + (k - from) * step; bool now = k == b.mark, past = k < b.mark;
                    s.Dot(at, my, now ? 12f : 8f, now || past ? Sheet.Red : Sheet.Pane); if (now) s.Dot(at, my, 12f, Sheet.Ink, 4f); else if (!past) s.Dot(at, my, 8f, Sheet.Dim, 3f);
                    s.Text(b.stops[k], at + 30f, my + px * 0.35f, px * Mathf.Min(1f, (wide / cols - 46f) / Mathf.Max(1f, Sheet.Width(b.stops[k], px, now))), now ? Sheet.Ink : past ? Sheet.Dim : Sheet.Fade(Sheet.Ink, 0.86f), now);
                }
            }
        }

        /// The island from above, with your route or the place on it. As close as it goes with everything in view.
        static void Map(Sheet s, Item b, float x, float y, float w, float h)
        {
            var lo = new Vector2(1e9f, 1e9f); var hi = -lo; void In(Vector3 p) { lo = new Vector2(Mathf.Min(lo.x, p.x), Mathf.Min(lo.y, p.z)); hi = new Vector2(Mathf.Max(hi.x, p.x), Mathf.Max(hi.y, p.z)); }
            if (b.paths != null) foreach (Vector3[] path in b.paths) foreach (Vector3 p in path) In(p);
            if (b.spots != null) foreach (Vector3 p in b.spots) In(p); if (b.you != null) In(b.you.Value);
            Vector2 mid = (lo + hi) * 0.5f; float k = Mathf.Min(1.1f, Mathf.Min(w / (hi.x - lo.x + 180f), h / (hi.y - lo.y + 180f)));          // pixels per metre
            float Keep(float at, float half, float all) => half < all + 25f ? Mathf.Clamp(at, half - all - 25f, all + 25f - half) : 0f; mid = new Vector2(Keep(mid.x, w / k * 0.5f, City.HALF_X), Keep(mid.y, h / k * 0.5f, City.HALF_Z));          // on the island, not half of it sea
            s.Chart(x, y, w, h, new Vector2(mid.x / MiniMap.W + 0.5f, mid.y / MiniMap.H + 0.5f), w / k / MiniMap.W, h / k / MiniMap.H);
            Vector2 At(Vector3 p) => new Vector2(x + w * 0.5f + (p.x - mid.x) * k, y + h * 0.5f + (p.z - mid.y) * k);
            if (b.paths != null) foreach (Vector3[] path in b.paths)
                {
                    for (int pass = 0; pass < 2; pass++) for (int i = 1; i < path.Length; i++) s.Line(At(path[i - 1]), At(path[i]), pass == 0 ? 15f : 8f, pass == 0 ? Sheet.Night : Sheet.Red);
                    for (int i = 0; i < path.Length; i++) { bool end = i == 0 || i == path.Length - 1; Vector2 p = At(path[i]); s.Dot(p.x, p.y, end ? 13f : 5f, end ? Sheet.Night : Sheet.Ink); if (end) s.Dot(p.x, p.y, 9f, i == 0 ? Sheet.Ink : Sheet.Red); if (end && i > 0) s.Dot(p.x, p.y, 11f, Sheet.Ink, 4f); }
                }
            if (b.spots != null) for (int i = 0; i < b.spots.Length; i++) { Vector2 p = At(b.spots[i]); bool on = b.spot < 0 || i == b.spot; s.Dot(p.x, p.y, on ? 17f : 9f, Sheet.Night); s.Dot(p.x, p.y, on ? 13f : 6f, on ? Sheet.Red : Sheet.Dim); if (on) s.Dot(p.x, p.y, 15f, Sheet.Ink, 4f); }
            if (b.you != null) { Vector2 p = At(b.you.Value); s.Dot(p.x, p.y, 13f, Sheet.Night); s.Dot(p.x, p.y, 9f, Sheet.Ink); s.Head("You", p.x + 22f, p.y + 10f, 30, Sheet.Ink, 0, true); }
        }

        /// The red bar runs out under a new row.
        public void Tick(float dt) { if (_slide >= 1f) return; _slide = Mathf.Min(1f, _slide + dt * 9f); Draw(); }

        /// Where a ray meets the sheet, in its own plane (Unity space in, sheet metres out).
        public bool Trace(Vector3 from, Vector3 dir, out Vector3 at)
        {
            Quaternion back = Quaternion.Inverse(sheet.root.rotation); Vector3 o = back * (from - sheet.root.position), d = back * dir; at = Vector3.zero;
            if (Mathf.Abs(d.z) < 1e-5f || -o.z / d.z < 0f) return false;
            at = o + d * (-o.z / d.z);
            return Mathf.Abs(at.x) < sheet.w * Unit * 0.5f && Mathf.Abs(at.y) < sheet.h * Unit * 0.5f;
        }

        /// True when a new button lights up.
        public bool Point(bool any, Vector3 at)
        {
            int n = -1;
            if (any)
            {
                float x = at.x / Unit + sheet.w * 0.5f, y = sheet.h * 0.5f - at.y / Unit;
                for (int i = 0; i < items.Count; i++) { Rect r = items[i].at; if (x >= r.x && y >= r.y && x < r.x + r.width && y < r.y + r.height) n = i; }
            }
            if (n == hover) return false;
            hover = n; if (n >= 0) { kept = n; _slide = 0f; } Draw();
            return n >= 0;
        }
    }
}
