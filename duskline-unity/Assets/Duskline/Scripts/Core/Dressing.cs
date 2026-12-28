using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// Everything that makes the boxes a city: what hangs on the walls, stands on the roofs and lines the streets.
    public enum Fit
    {
        FireEscape, Ladder, Cooler, Cornice, Awning, Door, Blade,
        Plant, Condenser, Vent, Duct, Skylight, Chimney, Dish, Solar, Garden, SignFrame, Aerial,
        Signal, NamePlate, Hydrant, Bin, Mailbox, Papers, Shelter, Bench, Hoops, Pit, Bollard, Planter, Parasol, Scaffold, Rib, Count
    }

    public partial class City
    {
        /// Local axes: x along the wall, y up, z out of it. size stretches the standard piece.
        public struct Fitting { public Fit kind; public Vector3 at, size, tint; public float yaw, rnd; }
        /// Words on a wall, a board or a roof. glow: how brightly they light up after dark.
        public struct Lettering { public string text; public Vector3 at; public float yaw, height, wide, glow; public Vector3 color; public bool stacked; }
        public readonly List<Fitting> fittings = new List<Fitting>();
        public readonly List<Lettering> letterings = new List<Lettering>();

        static readonly string[] Shops = {
            "MOTH & LAMP", "HALFMOON DINER", "OKRA", "PAPER KITE", "LAUNDRY 24H", "NOODLE HOUSE", "SALT & RYE", "TWO OWLS BOOKS", "ORCHARD PHARMACY", "THE COPPER POT", "GOOD KNEES SHOES", "PIXEL REPAIR",
            "NINA'S FLOWERS", "BLUE DOOR", "CORNER GROCER", "DUMPLING CLUB", "SUNDAY RECORDS", "HATS", "LOW TIDE", "KEYS CUT HERE", "PLUM BAKERY", "OPTICIAN", "TEA & TOAST", "HARDWARE", "FERN & CO", "ARCADE",
            "SLOW COFFEE", "BIKES", "THREAD", "MIDNIGHT PIZZA", "LITTLE LANTERN", "UMBRELLAS", "VELVET BARBER", "FISH", "STATIONER", "NIGHT MARKET", "CLAY STUDIO", "TAILOR", "CHESS & CAKE", "PHO FIVE" };
        static readonly string[] Blades = { "HOTEL", "BAR", "CINEMA", "JAZZ", "ROOMS", "DINER", "DANCE", "BOOKS", "PIZZA", "OPEN" };
        static readonly string[] RoofNames = { "HALO COLA", "ORCHARD TEA", "LUMEN", "THE LARK", "NIGHTJAR FM", "PARASOL", "SOLSTICE", "MARIGOLD" };
        static readonly string[] Avenues = { "Larch Av", "Heron Av", "Quarry Av", "Rail Av", "Copper Av", "Dusk Av", "Linden Av", "Harbour Av", "Marble Av", "Sparrow Av", "Tide Av" };
        static readonly Vector3[] Neon = { V(1.0f, 0.30f, 0.42f), V(1.0f, 0.62f, 0.25f), V(0.40f, 0.95f, 0.80f), V(0.95f, 0.88f, 0.76f), V(0.72f, 0.50f, 1.0f), V(1.0f, 0.80f, 0.35f) };

        static readonly Vector3[] Cloth = { V(0.42f, 0.12f, 0.14f), V(0.10f, 0.22f, 0.19f), V(0.50f, 0.33f, 0.12f), V(0.22f, 0.14f, 0.28f), V(0.52f, 0.46f, 0.40f), V(0.12f, 0.17f, 0.27f) };

        Rng _d;
        float D() => (float)_d.Next();
        static float Yaw(Vector3 outward) => Mathf.Atan2(outward.x, outward.z);
        void Fix(Fit kind, Vector3 at, float yaw, Vector3 size, Vector3? tint = null) => fittings.Add(new Fitting { kind = kind, at = at, yaw = yaw, size = size, tint = tint ?? Vector3.one, rnd = D() });
        void Fix(Fit kind, Vector3 at, float yaw = 0f) => Fix(kind, at, yaw, Vector3.one);
        /// The space a box in local axes takes up, as something to bump into and hold.
        void Feel(Vector3 at, float yaw, Vector3 lo, Vector3 hi)
        {
            var b = new Basis(G.Up, yaw); Vector3 p = b * lo, q = b * hi;
            world.Add(at + G.Min(p, q), at + V(Mathf.Max(p.x, q.x), Mathf.Max(p.y, q.y), Mathf.Max(p.z, q.z)), true);
        }

        void Dress()
        {
            _d = new Rng(1234);
            var tiers = new List<Part>();
            foreach (Part p in parts) if (p.style <= Style.Piers && p.hi.x - p.lo.x > 9f && p.hi.z - p.lo.z > 9f && p.hi.y - p.lo.y > 9f) tiers.Add(p);
            foreach (Part p in tiers) { if (Mathf.Abs(p.lo.x - 13f) < 0.1f && Mathf.Abs(p.lo.z - 425f) < 0.1f) continue; Walls(p); }
            foreach (Part p in tiers) Roof(p);
            Streets();
        }

        /// Number of window columns and storeys, exactly as CityMesh cuts them.
        public static readonly Vector2[] Cells = { new Vector2(3.1f, 3.7f), new Vector2(2.6f, 3.9f), new Vector2(1.9f, 3.8f), new Vector2(2.5f, 3.6f), new Vector2(2, 2), new Vector2(2, 2) };
        public const float SHOPS = 5.7f;

        void Walls(Part p)
        {
            bool ground = p.lo.y < 0.5f; Vector2 cs = Cells[(int)p.style];
            Vector3 size = p.hi - p.lo, mid = (p.lo + p.hi) * 0.5f;
            for (int f = 0; f < 4; f++)
            {
                Vector3 n = f == 0 ? V(1, 0, 0) : f == 1 ? V(-1, 0, 0) : f == 2 ? V(0, 0, 1) : V(0, 0, -1);
                float wide = f < 2 ? size.z : size.x, half = f < 2 ? size.x * 0.5f : size.z * 0.5f, yaw = Yaw(n);
                Vector3 along = new Basis(G.Up, yaw) * V(1, 0, 0), foot = V(mid.x, 0, mid.z) + n * half;
                // Only walls that face a street or a park, not the crack between two buildings.
                float side = f < 2 ? Mathf.Abs(G.PosMod(foot.x + PITCH_X * 0.5f, PITCH_X) - PITCH_X * 0.5f) : Mathf.Abs(G.PosMod(foot.z + PITCH_Z * 0.5f, PITCH_Z) - PITCH_Z * 0.5f);
                bool street = side < (f < 2 ? 13.4f : 9.4f);
                if (!street && ground) continue;
                Vector3 At(float x, float y) => foot + along * x + G.Up * y;

                if (p.style == Style.Punched || p.style == Style.Piers)
                {
                    int runs = Mathf.Max(1, Mathf.RoundToInt((wide + 0.6f) / 6f)); float w = (wide + 0.6f) / runs;
                    for (int k = 0; k < runs; k++) Fix(Fit.Cornice, At((k + 0.5f) * w - (wide + 0.6f) * 0.5f, p.hi.y - 0.9f), yaw, V(w / 6f, 1, 1), G.Min(p.tint * 1.25f + Vector3.one * 0.03f, Vector3.one));
                }
                int nu = Mathf.Max(1, Mathf.RoundToInt(wide / cs.x)); float cu = wide / nu, y0 = ground && size.y > SHOPS + 4f ? SHOPS : p.lo.y, tall = p.hi.y - y0;
                int nv = Mathf.Max(1, Mathf.RoundToInt(tall / cs.y)); float cv = tall / nv;
                if (!street) continue;

                int esc = -9;
                if (p.style == Style.Punched && p.hi.y < 88f && nu >= 5 && D() < 0.62f)
                {
                    esc = 1 + (int)(D() * (nu - 3));                       // covers columns esc and esc + 1
                    float x = (esc + 1) * cu - wide * 0.5f, sx = (2f * cu - 0.35f) / 5.4f, sill = 0.21f * cv - 0.16f;
                    for (int k = ground ? 0 : 1; k < nv; k++)
                    {
                        Vector3 at = At(x, y0 + k * cv + sill); bool top = k == nv - 1;
                        Fix(top ? Fit.Ladder : Fit.FireEscape, at, yaw, V(sx, cv / 3.7f, 1));
                        Feel(at, yaw, V(-2.7f * sx, -0.06f, 0), V(2.7f * sx, 0, 1.15f)); Feel(at, yaw, V(-2.7f * sx, 0, 1.11f), V(2.7f * sx, 0.95f, 1.15f));
                    }
                }
                if (p.style == Style.Punched || p.style == Style.Piers)
                {
                    float share = p.style == Style.Punched ? 0.10f : 0.03f;
                    for (int k = 0; k < Mathf.Min(nv, 18); k++)
                        for (int c = 0; c < nu; c++)
                        {
                            if (D() > share || c == esc || c == esc + 1) continue;
                            float low = p.style == Style.Punched ? 0.21f : 0.11f;
                            Fix(Fit.Cooler, At((c + 0.5f) * cu - wide * 0.5f, y0 + (k + low) * cv), yaw, Vector3.one);
                        }
                }
                if (!ground) continue;

                // Street level: every third bay is a new shop, with its name over the window.
                int first = 0;
                while (first < nu)
                {
                    int n3 = Mathf.Min(3, nu - first); float x = (first + n3 * 0.5f) * cu - wide * 0.5f;
                    if (n3 == 3 && D() < 0.80f)
                    {
                        string name = Shops[(int)(D() * Shops.Length)]; Vector3 col = D() < 0.55f ? V(1.0f, 0.90f, 0.74f) : Neon[(int)(D() * Neon.Length)];
                        letterings.Add(new Lettering { text = name, at = At(x, 3.92f) + n * 0.03f, yaw = yaw, height = 0.62f, wide = 3f * cu - 0.9f, glow = 0.8f + 1.2f * D(), color = col });
                        if (D() < 0.40f) Fix(Fit.Awning, At(x, 3.42f), yaw, V((3f * cu - 0.35f) / 6f, 1, 1), Cloth[(int)(D() * Cloth.Length)]);
                        else if (D() < 0.45f && (first + 1.5f) * cu < wide)
                        {
                            Vector3 at = At(x - 1.5f * cu + 0.1f, 0); int len = 0; string b = Blades[(int)(D() * Blades.Length)]; len = b.Length;
                            float h = len * 0.62f + 0.35f, y = 6.1f + h * 0.5f; if (y + h * 0.5f > p.hi.y - 1f) { first += n3; continue; }
                            Fix(Fit.Blade, at + G.Up * y, yaw, V(1, h, 1)); Vector3 glow = Neon[(int)(D() * Neon.Length)]; Feel(at + G.Up * y, yaw, V(-0.08f, -h * 0.5f, 0.2f), V(0.08f, h * 0.5f, 1.05f));
                            for (int s = -1; s <= 1; s += 2) letterings.Add(new Lettering { text = b, at = at + G.Up * y + n * 0.63f + along * (s * 0.095f), yaw = yaw + s * Mathf.PI * 0.5f, height = 0.62f, wide = 0.7f, glow = 2.4f, color = glow, stacked = true });
                        }
                        if (f < 2 && D() < 0.13f)
                            for (int k = -1; k <= 1; k += 2) { Vector3 at = At(x + k * 1.6f, 0) + n * 2.0f; Fix(Fit.Parasol, at, D() * G.Tau, Vector3.one, Cloth[(int)(D() * Cloth.Length)]); Feel(at, 0, V(-0.32f, 0, -0.32f), V(0.32f, 0.74f, 0.32f)); }
                    }
                    first += n3;
                }
                // Now and then a stretch is wrapped for repairs.
                if (f < 2 && wide > 20f && D() < 0.07f)
                    for (float x = -wide * 0.5f + 1.5f; x < wide * 0.5f - 1f; x += 3f) { Vector3 at = At(x, 0); Fix(Fit.Scaffold, at, yaw); Feel(at, yaw, V(-1.5f, 3.0f, 0.1f), V(1.5f, 3.2f, 2.9f)); Feel(at, yaw, V(-0.03f, 0, 2.75f), V(0.03f, 3.0f, 2.81f)); }
            }
        }

        void Roof(Part p)
        {
            float y = p.hi.y; var taken = new List<Box>();
            foreach (Part q in parts) if (Mathf.Abs(q.lo.y - y) < 0.3f && q.hi.y > y + 0.5f && q.lo.x < p.hi.x && q.hi.x > p.lo.x && q.lo.z < p.hi.z && q.hi.z > p.lo.z) taken.Add(new Box(q.lo, q.hi));
            foreach (Vector3 t in tanks) if (Mathf.Abs(t.y - y) < 0.3f && t.x > p.lo.x && t.x < p.hi.x && t.z > p.lo.z && t.z < p.hi.z) taken.Add(new Box(t - V(1.8f, 0, 1.8f), t + V(1.8f, 7f, 1.8f)));
            foreach (Start s in starts) taken.Add(new Box(s.pos - V(6f, 9f, 6f), s.pos + V(6f, 9f, 6f)));
            bool Free(Vector3 at, float rx, float rz)
            {
                if (at.x - rx < p.lo.x + 0.9f || at.x + rx > p.hi.x - 0.9f || at.z - rz < p.lo.z + 0.9f || at.z + rz > p.hi.z - 0.9f) return false;
                foreach (Box b in taken) if (at.x - rx < b.hi.x + 0.3f && at.x + rx > b.lo.x - 0.3f && at.z - rz < b.hi.z + 0.3f && at.z + rz > b.lo.z - 0.3f && b.lo.y < at.y + 3f && b.hi.y > at.y - 0.5f) return false;
                return true;
            }
            bool Try(Fit kind, Vector3 half, float high, Vector3 size, out Vector3 at, out float yaw)
            {
                yaw = D() < 0.5f ? 0f : Mathf.PI * 0.5f; at = Vector3.zero; float rx = yaw == 0f ? half.x : half.z, rz = yaw == 0f ? half.z : half.x;
                for (int k = 0; k < 7; k++)
                {
                    at = V(p.lo.x + D() * (p.hi.x - p.lo.x), y, p.lo.z + D() * (p.hi.z - p.lo.z));
                    if (!Free(at, rx, rz)) continue;
                    Fix(kind, at, yaw, size); taken.Add(new Box(at - V(rx, 0, rz), at + V(rx, high, rz)));
                    if (high > 0f) world.Add(at - V(rx, 0, rz), at + V(rx, high, rz), true);
                    return true;
                }
                return false;
            }
            // The way up: a door in the hut on the roof.
            if (taken.Count > 0 && taken[0].hi.y - y < 7f) { Box b = taken[0]; Vector3 n = D() < 0.5f ? V(1, 0, 0) : V(0, 0, 1); Vector3 m = (b.lo + b.hi) * 0.5f; Fix(Fit.Door, V(n.x > 0f ? b.hi.x : m.x, y, n.z > 0f ? b.hi.z : m.z), Yaw(n)); taken.Add(new Box(V(b.lo.x, y, b.lo.z), b.hi + V(1.6f, 0, 1.6f))); }
            float area = (p.hi.x - p.lo.x) * (p.hi.z - p.lo.z); bool homes = p.style == Style.Punched; float r = D();
            if (y > 38f && y < 100f && D() < 0.16f) RoofSign(p, taken);
            if (r < 0.14f && area > 260f) Try(Fit.Garden, V(3.2f, 0, 2.2f), 0f, Vector3.one, out _, out _);
            else if (r < 0.34f) for (int k = 0; k < 4; k++) Try(Fit.Solar, V(2.6f, 0, 0.9f), 0.9f, Vector3.one, out _, out _);
            int big = homes ? (D() < 0.4f ? 1 : 0) : 1 + (int)(D() * 2.4f);
            for (int k = 0; k < big; k++)
                if (Try(Fit.Plant, V(1.9f, 0, 1.25f), 2.15f, Vector3.one, out Vector3 at, out float yaw))
                {
                    // A duct runs off one end if there is room for it.
                    Vector3 way = new Basis(G.Up, yaw) * V(1, 0, 0); float len = 3f + D() * 4f; Vector3 m = at + way * (1.9f + len * 0.5f); bool x = Mathf.Abs(way.x) > 0.5f;
                    if (Free(m + way * 0.35f, x ? len * 0.5f : 0.4f, x ? 0.4f : len * 0.5f)) { Fix(Fit.Duct, m, yaw, V(len, 1, 1)); Box b = new Box(m - V(x ? len * 0.5f : 0.35f, 0, x ? 0.35f : len * 0.5f), m + V(x ? len * 0.5f : 0.35f, 0.95f, x ? 0.35f : len * 0.5f)); taken.Add(b); world.Add(b.lo + G.Up * 0.3f, b.hi, true); }
                }
            if (homes) for (int k = 0; k < 2; k++) if (D() < 0.6f) Try(Fit.Chimney, V(0.65f, 0, 0.45f), 2.3f, Vector3.one, out _, out _);
            if (D() < 0.45f) Try(Fit.Skylight, V(1.5f, 0, 1.0f), 0.8f, Vector3.one, out _, out _);
            int small = 2 + (int)(area / 130f);
            for (int k = 0; k < small; k++) { float q = D(); if (q < 0.45f) Try(Fit.Condenser, V(0.5f, 0, 0.45f), 0.95f, Vector3.one, out _, out _); else if (q < 0.88f) Try(Fit.Vent, V(0.25f, 0, 0.25f), 0.9f, Vector3.one * (0.8f + 0.5f * D()), out _, out _); else Try(homes ? Fit.Aerial : Fit.Dish, V(0.5f, 0, 0.5f), 1.0f, Vector3.one, out _, out _); }
        }

        /// Big letters on a steel frame, looking out over the avenue.
        void RoofSign(Part p, List<Box> taken)
        {
            string text = RoofNames[(int)(D() * RoofNames.Length)]; Vector3 n = D() < 0.5f ? V(1, 0, 0) : V(-1, 0, 0); float yaw = Yaw(n), wide = Mathf.Min(p.hi.z - p.lo.z - 4f, 22f); if (wide < 11f) return;
            Vector3 at = V(n.x > 0f ? p.hi.x - 2.4f : p.lo.x + 2.4f, p.hi.y, (p.lo.z + p.hi.z) * 0.5f); Box b = new Box(at - V(1.4f, 0, wide * 0.5f), at + V(1.4f, 6f, wide * 0.5f));
            foreach (Box t in taken) if (b.lo.x < t.hi.x && b.hi.x > t.lo.x && b.lo.z < t.hi.z && b.hi.z > t.lo.z && t.hi.y > b.lo.y && t.lo.y < b.hi.y) return;
            Fix(Fit.SignFrame, at, yaw, V(wide / 12f, 1, 1)); taken.Add(b); Feel(at, yaw, V(-wide * 0.5f, 1.2f, -0.12f), V(wide * 0.5f, 5f, 0.12f));
            letterings.Add(new Lettering { text = text, at = at + G.Up * 3.1f + n * 0.16f, yaw = yaw, height = 3.4f, wide = wide - 0.6f, glow = 2.2f, color = Neon[(int)(D() * Neon.Length)] });
        }

        void Streets()
        {
            // Lights, name plates and crossings' furniture at every corner.
            for (int i = -COLS / 2; i <= COLS / 2; i++)
                for (int j = -ROWS / 2 + 1; j < ROWS / 2; j++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float x = i * PITCH_X, z = j * PITCH_Z; if (Mathf.Abs(x + s * 9f) > HALF_X - 2f) continue;
                        // Drivers coming along the avenue look at the far corner on their right.
                        Vector3 a = V(x - s * 8.7f, 0, z + s * 10.2f); if (i != -2) { Fix(Fit.Signal, a, s > 0 ? Mathf.PI : 0f); Feel(a, 0, V(-0.1f, 0, -0.1f), V(0.1f, 5.6f, 0.1f)); }
                        Vector3 np = V(x + s * 9.3f, 0, z + s * 6.9f); Fix(Fit.NamePlate, np, 0f); Feel(np, 0, V(-0.05f, 0, -0.05f), V(0.05f, 3.0f, 0.05f));
                        string street = Ordinal(ROWS / 2 - j) + " St", av = Avenues[i + COLS / 2];
                        for (int q = -1; q <= 1; q += 2)
                        {
                            letterings.Add(new Lettering { text = av, at = np + V(q * 0.022f, 2.86f, 0), yaw = q * Mathf.PI * 0.5f, height = 0.20f, wide = 0.95f, glow = 0.12f, color = V(0.95f, 0.92f, 0.86f) });
                            letterings.Add(new Lettering { text = street, at = np + V(0, 2.60f, q * 0.022f), yaw = q > 0 ? 0f : Mathf.PI, height = 0.20f, wide = 0.95f, glow = 0.12f, color = V(0.95f, 0.92f, 0.86f) });
                        }
                        Vector3 bin = V(x + s * 11.4f, 0, z - s * 6.6f); Fix(Fit.Bin, bin, D() * 6f); Feel(bin, 0, V(-0.3f, 0, -0.3f), V(0.3f, 0.95f, 0.3f));
                    }
            // Between the lamps, along the kerb.
            foreach (Lamp l in lamps)
            {
                float s = -l.side, x = l.x - s * 0.15f, yaw = Yaw(V(s, 0, 0)); bool Clear(float z) => Mathf.Abs(((z / PITCH_Z) % 1f + 1.5f) % 1f - 0.5f) * PITCH_Z > 11f;
                for (int k = 0; k < 3; k++)
                {
                    float z = l.z + 4.5f + k * 4.2f + D() * 2.4f; if (Mathf.Abs(z - l.z - 13f) < 1.8f || !Clear(z) || !Clear(z + 1.5f) || Mathf.Abs(z) > HALF_Z - 8f) continue;
                    float r = D(); Vector3 at = V(x, 0, z);
                    if (r < 0.10f) { Fix(Fit.Hydrant, at, yaw); Feel(at, 0, V(-0.15f, 0, -0.15f), V(0.15f, 0.8f, 0.15f)); }
                    else if (r < 0.17f) { Fix(Fit.Mailbox, at, yaw); Feel(at, yaw, V(-0.28f, 0, -0.26f), V(0.28f, 1.25f, 0.26f)); }
                    else if (r < 0.25f) { Fix(Fit.Papers, at, yaw); Feel(at, yaw, V(-0.75f, 0, -0.22f), V(0.75f, 1.05f, 0.22f)); }
                    else if (r < 0.38f) { Fix(Fit.Bench, at, yaw); Feel(at, yaw, V(-0.9f, 0, -0.3f), V(0.9f, 0.46f, 0.3f)); }
                    else if (r < 0.50f) { Fix(Fit.Hoops, at, yaw); Feel(at, yaw, V(-1.0f, 0, -0.05f), V(1.0f, 0.85f, 0.05f)); }
                    else if (r < 0.62f) { Fix(Fit.Planter, at, yaw); Feel(at, yaw, V(-0.7f, 0, -0.3f), V(0.7f, 0.6f, 0.3f)); }
                    else if (r < 0.68f && k == 0) { at.x += s * 0.75f; Fix(Fit.Shelter, at, yaw); Feel(at, yaw, V(-2.0f, 2.35f, -0.8f), V(2.0f, 2.5f, 0.75f)); Feel(at, yaw, V(-2.0f, 0.1f, 0.66f), V(2.0f, 2.35f, 0.72f)); k += 1; }
                    else if (r < 0.74f) for (int q = 0; q < 4; q++) { Vector3 b = V(x - s * 0.1f, 0, z - 1.8f + q * 1.2f); Fix(Fit.Bollard, b); Feel(b, 0, V(-0.08f, 0, -0.08f), V(0.08f, 0.9f, 0.08f)); }
                }
            }
            // Stiffeners along the girders of the elevated line.
            for (float z = -HALF_Z + 22f; z < HALF_Z - 21f; z += 4f) for (int s = -1; s <= 1; s += 2) Fix(Fit.Rib, V(Movers.Rail.X + s * 3.6f, 11.4f, z), s * Mathf.PI * 0.5f);
            foreach (Tree t in trees) if (t.at.x != 0f && !InPark(t.at)) Fix(Fit.Pit, t.at);
        }

        static bool InPark(Vector3 p) => IsPark(Mathf.FloorToInt(p.x / PITCH_X), Mathf.FloorToInt(p.z / PITCH_Z)) && Mathf.Abs(p.x / PITCH_X - Mathf.Floor(p.x / PITCH_X) - 0.5f) * PITCH_X < BLOCK_X * 0.5f;
        static string Ordinal(int n) => n + (n == 1 ? "st" : n == 2 ? "nd" : n == 3 ? "rd" : "th");
    }
}
