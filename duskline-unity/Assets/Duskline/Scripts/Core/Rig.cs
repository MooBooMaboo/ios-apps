using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// The old docks, across the water: where mission one and the training are played. Far enough out that no web reaches the island.
    /// A row of roofs under the cranes, each reached with one move more than the one before. You go towards -Z, to the warehouse and the lighthouse.
    public partial class City
    {
        public struct Deck
        {
            public Vector3 lo, hi;                                       // hi.y is where you stand
            public Start start;
            public bool Holds(Vector3 feet) => feet.x > lo.x - 0.4f && feet.x < hi.x + 0.4f && feet.z > lo.z - 0.4f && feet.z < hi.z + 0.4f && Mathf.Abs(feet.y - hi.y) < 0.6f;
        }
        public enum Stage { Start, Landing, Step, Ledge, Quay, Far, High, Bridge, Shelf, Flats, Pier, Wharf, Post, Lookout, Main, Beacon, Roof, Dock }
        /// One for each Stage. Main is the floor of the warehouse, Beacon the top of the lighthouse.
        public readonly Deck[] rig = new Deck[18];
        public Vector3 lantern, berth;                                   // the lamp of the lighthouse; where the ferry ties up
        public readonly List<Vector3> hanging = new List<Vector3>();     // lamps in the warehouse
        const float RIG_X = 1300f, RIG_Z = 380f, PAINTED = 2f;

        void Rig()
        {
            Rng dice = _d; _r = new Rng(90); _d = new Rng(91);
            Vector3 stone = V(0.50f, 0.47f, 0.52f), dark = V(0.24f, 0.22f, 0.28f), teal = V(0.16f, 0.42f, 0.44f), rust = V(0.55f, 0.24f, 0.17f), blue = V(0.18f, 0.28f, 0.50f), brick = V(0.60f, 0.35f, 0.29f), pale = V(0.70f, 0.60f, 0.52f), white = V(0.84f, 0.82f, 0.80f), red = V(0.66f, 0.15f, 0.15f);
            Vector3[] paint = { rust, teal, Amber, blue, V(0.42f, 0.44f, 0.46f), rust * 0.8f };
            Vector3 At(float x, float y, float z) => V(RIG_X + x, y, RIG_Z + z);
            void Block(Vector3 a, Vector3 b, Style style, Vector3 tint, double sd = 0.5) => Solid(a, b, style, tint, 14.0, style == Style.Steel ? PAINTED : sd);
            void Trim(Vector3 a, Vector3 b, Style style, Vector3 tint, double sd = 0.5) => Deco(a, b, style, tint, 14.0, style == Style.Steel ? PAINTED : sd);
            void Spot(Stage s, Vector3 a, Vector3 b, Vector3 stand) => rig[(int)s] = new Deck { lo = a, hi = b, start = new Start { pos = stand, yaw = 0f } };

            // --- the ground, the streets on it and the edge of the water ---
            Block(At(-66f, SEA - 12f, -822f), At(30f, 0f, 44f), Style.Plain, stone); Block(At(-14f, SEA - 12f, -884f), At(14f, 0f, -822f), Style.Plain, stone);
            void Road(float x0, float x1, float z1, float z0) => Trim(At(x0, 0f, z1), At(x1, 0.03f, z0), Style.Punched, V(0.42f, 0.40f, 0.46f), 0.52);
            void Dash(float x, float z, float dx, float dz) => Trim(At(x - dx, 0.03f, z - dz), At(x + dx, 0.04f, z + dz), Style.Plain, white);
            Road(-26f, -13f, -722f, 40f); Road(13f, 27f, -722f, 40f); foreach (float z in new[] { -68f, -341f, -487f, -694f }) { Road(-13f, 13f, z - 13f, z + 13f); for (float x = -9f; x < 12f; x += 6f) Dash(x, z, 1.4f, 0.09f); }
            for (float z = 34f; z > -720f; z -= 9f) { Dash(-19.5f, z, 0.09f, 1.8f); Dash(20f, z, 0.09f, 1.8f); }
            void Lamp(float x, float z, float side) { Vector3 p = At(x, 0f, z); lamps.Add(new Lamp { x = p.x, z = p.z, side = side }); Bx(p - V(0.09f, 0, 0.09f), p + V(0.09f, 7.05f, 0.09f), true); }
            for (float z = 30f; z > -720f; z -= 27f) { Lamp(-26.8f, z, 1f); Lamp(27.8f, z - 13f, -1f); }
            for (float z = -790f; z > -880f; z -= 22f) { Lamp(-12.8f, z, 1f); Lamp(12.8f, z, -1f); }
            for (float z = 38f; z > -820f; z -= 9f) Fix(Fit.Bollard, At(29.2f, 0f, z)); for (float z = -826f; z > -882f; z -= 9f) { Fix(Fit.Bollard, At(13.2f, 0f, z)); Fix(Fit.Bollard, At(-13.2f, 0f, z)); }

            // --- what stands about ---
            void Crate(float x, float y, float z, Vector3 tint) => Block(At(x - 1.2f, y, z - 3f), At(x + 1.2f, y + 2.6f, z + 3f), Style.Steel, tint);
            void Stack(float x, float z, int n) { for (int k = 0; k < n; k++) Crate(x, k * 2.6f, z, paint[(int)(_r.Next() * paint.Length)]); }
            void Truck(float x, float z, Vector3 tint)
            {
                Block(At(x - 1.25f, 0.9f, z - 3.6f), At(x + 1.25f, 3.7f, z + 3f), Style.Steel, tint); Block(At(x - 1.15f, 0.5f, z + 3.2f), At(x + 1.15f, 2.7f, z + 5.2f), Style.Steel, white); Trim(At(x - 1.17f, 1.6f, z + 4.1f), At(x + 1.17f, 2.4f, z + 5.23f), Style.Steel, dark * 0.4f);
                foreach (float w in new[] { -2.6f, 1.6f, 4.2f }) Trim(At(x - 1.2f, 0f, z + w - 0.45f), At(x + 1.2f, 0.9f, z + w + 0.45f), Style.Steel, dark * 0.4f);
            }

            // --- houses ---
            // walls: fire escapes, doors and signs on it as in the city. The middle of the roof stays clear for you.
            void House(Stage s, float half, float top, float z0, float z1, Style style, Vector3 tint, double sd, bool walls = true, float x = 0f)
            {
                Vector3 a = At(x - half, 0f, z1), b = At(x + half, top, z0), rim = V(0.45f, 0f, 0.45f); Block(a, b, style, tint, sd); Part p = parts[parts.Count - 1];
                Trim(At(x - half, top - 0.9f, z1) - rim, b + rim + V(0, 0.14f, 0), Style.Plain, G.Min(tint * 1.25f, Vector3.one)); Part q = parts[parts.Count - 1]; q.rim = 0.45f; parts[parts.Count - 1] = q;
                Spot(s, At(x - half, top - 1.2f, z1), b, At(x, top, (z0 + z1) * 0.5f));
                int had = starts.Count; for (float z = z1 + 2f; z < z0; z += 7f) starts.Add(new Start { pos = At(x, top, z) });
                if (walls) Walls(p); Roof(p); starts.RemoveRange(had, starts.Count - had);
            }
            House(Stage.Start, 7f, 40f, 6f, -8f, Style.Punched, brick, 0.37, false, 15f); House(Stage.Landing, 8f, 40f, 6f, -14f, Style.Punched, brick, 0.37, false);                  // round a corner: you have to turn
            House(Stage.Step, 8f, 40f, -18f, -30f, Style.Piers, pale, 0.30, false); House(Stage.Ledge, 8f, 43f, -30f, -46f, Style.Punched, brick * 0.85f, 0.37, false);
            House(Stage.Quay, 11f, 36f, -91f, -148f, Style.Piers, stone * 1.1f, 0.21);                                                                              // long: a good swing carries far
            House(Stage.Far, 11f, 36f, -250f, -288f, Style.Punched, brick, 0.37);
            House(Stage.Bridge, 11f, 62f, -372f, -408f, Style.Ribbon, V(0.46f, 0.44f, 0.54f), 0.30, false); House(Stage.Shelf, 9f, 32f, -416f, -436f, Style.Punched, pale, 0.37, false);
            House(Stage.Flats, 11f, 22f, -446f, -470f, Style.Ribbon, pale, 0.30, false); foreach (float x in new[] { -6f, 6f }) Block(At(x - 0.6f, 22f, -468.6f), At(x + 0.6f, 33f, -467.4f), Style.Steel, dark);        // two chimneys: a slingshot
            House(Stage.Pier, 9f, 24f, -504f, -560f, Style.Punched, brick * 0.9f, 0.37, false); Block(At(9f, 0f, -580f), At(24f, 38f, -546f), Style.Ribbon, pale, 0.30);                             // and next door a wall to run along
            House(Stage.Wharf, 9f, 24f, -578f, -602f, Style.Piers, stone, 0.30, false);
            House(Stage.Post, 9f, 24f, -616f, -636f, Style.Punched, brick, 0.37, false); Block(At(-0.6f, 24f, -619.2f), At(0.6f, 29f, -618f), Style.Steel, dark);                          // tie a web to it
            House(Stage.Lookout, 11f, 60f, -644f, -664f, Style.Ribbon, V(0.44f, 0.42f, 0.50f), 0.30, false);
            // The silo: a bare wall to run up, ribs and a name on it. Those are only for looks, so nothing catches you.
            Block(At(-11f, 0f, -310f), At(11f, 76f, -286.8f), Style.Plain, stone * 1.15f); Spot(Stage.High, At(-11f, 74.8f, -310f), At(11f, 76f, -286.8f), At(0f, 76f, -299f));
            for (float x = -11f; x < 11.1f; x += 2.75f) Trim(At(x - 0.22f, 0f, -286.8f), At(x + 0.22f, 75.6f, -286.62f), Style.Plain, stone * 0.85f); Trim(At(-11.2f, 73.4f, -310.2f), At(11.2f, 75.4f, -286.5f), Style.Steel, rust);
            Trim(At(-11.05f, 49f, -310.05f), At(11.05f, 50f, -286.6f), Style.Steel, rust); letterings.Add(new Lettering { text = "HARBOUR", at = At(0f, 62f, -286.4f), yaw = 0f, height = 5.6f, wide = 19f, glow = 0.5f, color = V(0.95f, 0.88f, 0.76f) });

            // The rest of the street: from the same kit as the city.
            int first = parts.Count; foreach (var (from, to) in new[] { (40f, -52f), (-84f, -324f), (-358f, -470f), (-504f, -676f) })
                for (float z = from; z > to + 14f;) { float next = Mathf.Max(to, z - 30f - 18f * (float)_r.Next()); if (next < to + 16f) next = to; Tower(RIG_X - 62.0, RIG_Z + next + 0.6, RIG_X - 28.0, RIG_Z + z); z = next; }
            for (int k = first, n = parts.Count; k < n; k++) { Part p = parts[k]; if (p.style <= Style.Piers && p.hi.x - p.lo.x > 9f && p.hi.z - p.lo.z > 9f && p.hi.y - p.lo.y > 9f) { Walls(p); Roof(p); } }

            // --- cranes ---
            // Two legs and a beam across the way: something to swing from, straight ahead.
            void Gantry(float z, float top, float half = 15f)
            {
                foreach (float x in new[] { -half, half }) { Lattice(At(x - 1.4f, 1.2f, z - 1.4f), At(x + 1.4f, top, z + 1.4f), 1); Block(At(x - 1.7f, 0f, z - 2.6f), At(x + 1.7f, 1.2f, z + 2.6f), Style.Steel, dark); beacons.Add(At(x, top + 3.2f, z)); }
                Lattice(At(-half - 9f, top, z - 1.3f), At(half + 9f, top + 2.6f, z + 1.3f), 0);
                Trim(At(half - 6.4f, top - 2.6f, z - 1.2f), At(half - 3.4f, top, z + 1.2f), Style.Steel, white); Trim(At(half - 6.5f, top - 1.8f, z - 1.25f), At(half - 3.3f, top - 0.7f, z + 1.25f), Style.Steel, dark * 0.4f);       // the driver's cab
            }
            Gantry(-70f, 69f); for (int k = 0; k < 3; k++) Gantry(-164f - k * 30f, 65f); Gantry(-350f, 106f, 19f); Gantry(-391f, 110f); Gantry(-487f, 64f); Gantry(-540f, 66f, 26f); Gantry(-590f, 68f); Gantry(-640f, 86f);

            // Under the three of them: the container yard.
            for (float z = -157f; z > -244f; z -= 7.4f) foreach (float x in new[] { -10.4f, -7.6f, -1.4f, 1.4f, 7.6f, 10.4f }) { int n = (int)(_r.Next() * 4.6); if (Mathf.Abs(z + 164f) > 4f && Mathf.Abs(z + 194f) > 4f && Mathf.Abs(z + 224f) > 4f || Mathf.Abs(x) < 9f) Stack(x, z, n); }
            Truck(-17f, -30f, blue); Truck(17f, -120f, rust); Truck(-22f, -200f, white * 0.8f); Truck(16.5f, -330f, teal); Truck(-17f, -420f, rust); Truck(17f, -500f, blue); Truck(-16.5f, -690f, dark); Truck(23f, -650f, white * 0.8f);

            // --- a ship in, all lit up ---
            Block(At(35f, SEA - 3f, -330f), At(57f, 6f, -176f), Style.Steel, V(0.16f, 0.17f, 0.24f)); Trim(At(34.95f, SEA, -330.05f), At(57.05f, SEA + 2.2f, -175.95f), Style.Steel, rust);
            for (int k = 1; k < 6; k++) Block(At(35f + k * 1.9f, SEA - 3f, -176f + (k - 1) * 3f), At(57f - k * 1.9f, 6f + k * 0.45f, -176f + k * 3f), Style.Steel, V(0.16f, 0.17f, 0.24f));
            for (float z = -190f; z > -304f; z -= 6.6f) for (float x = 37.2f; x < 56f; x += 2.5f) { int n = 1 + (int)(_r.Next() * 4.0); for (int k = 0; k < n; k++) Crate(x, 6f + k * 2.6f, z, paint[(int)(_r.Next() * paint.Length)]); }
            Block(At(37f, 6f, -326f), At(55f, 27f, -312f), Style.Ribbon, white, 0.9); Block(At(34f, 27f, -323f), At(58f, 30.5f, -314f), Style.Ribbon, white, 0.9); Block(At(43f, 30.5f, -325f), At(49f, 37f, -319f), Style.Steel, red); beacons.Add(At(46f, 38f, -322f));

            // --- the warehouse: down through the skylight, out at the back ---
            const float L = -20f, R = 20f, N = -780f, S = -726f, H = 24f; Vector3 sheet = V(0.30f, 0.36f, 0.42f);
            Block(At(L - 0.6f, 0f, N - 0.6f), At(L, H, S + 0.6f), Style.Steel, sheet); Block(At(R, 0f, N - 0.6f), At(R + 0.6f, H, S + 0.6f), Style.Steel, sheet); Block(At(L, 0f, S), At(R, H, S + 0.6f), Style.Steel, sheet);
            Block(At(L, 0f, N - 0.6f), At(-5f, H, N), Style.Steel, sheet); Block(At(5f, 0f, N - 0.6f), At(R, H, N), Style.Steel, sheet); Block(At(-5f, 7f, N - 0.6f), At(5f, H, N), Style.Steel, sheet);
            const float OX = 7f, OA = -760f, OB = -746f;                 // the skylight
            Block(At(L - 0.6f, H - 0.7f, OB), At(R + 0.6f, H, S + 0.6f), Style.Plain, dark * 1.3f); Block(At(L - 0.6f, H - 0.7f, N - 0.6f), At(R + 0.6f, H, OA), Style.Plain, dark * 1.3f); Block(At(L - 0.6f, H - 0.7f, OA), At(-OX, H, OB), Style.Plain, dark * 1.3f); Block(At(OX, H - 0.7f, OA), At(R + 0.6f, H, OB), Style.Plain, dark * 1.3f);
            foreach (float x in new[] { -OX, OX }) Trim(At(x - 0.2f, H, OA - 0.2f), At(x + 0.2f, H + 0.3f, OB + 0.2f), Style.Steel, Amber); foreach (float z in new[] { OA, OB }) Trim(At(-OX, H, z - 0.2f), At(OX, H + 0.3f, z + 0.2f), Style.Steel, Amber);
            foreach (float x in new[] { L - 0.65f, L - 0.05f, R - 0.03f, R + 0.57f }) Trim(At(x, 13f, N + 3f), At(x + 0.08f, 17f, S - 3f), Style.Ribbon, sheet, 0.3); Trim(At(L + 3f, 9f, S + 0.55f), At(R - 3f, 13f, S + 0.66f), Style.Ribbon, sheet, 0.3);
            for (float z = N + 1.5f; z < S; z += 3f) foreach (float x in new[] { L - 0.72f, L, R - 0.12f, R + 0.6f }) Trim(At(x, 0f, z - 0.1f), At(x + 0.12f, H - 0.7f, z + 0.1f), Style.Steel, sheet * 0.8f);
            for (float x = L + 2f; x < R; x += 3f) { Trim(At(x - 0.1f, 0f, S - 0.12f), At(x + 0.1f, H - 0.7f, S), Style.Steel, sheet * 0.8f); Trim(At(x - 0.1f, Mathf.Abs(x) < 5.4f ? 7.3f : 0f, N), At(x + 0.1f, H - 0.7f, N + 0.12f), Style.Steel, sheet * 0.8f); }
            Trim(At(L, 0f, N), At(R, 0.02f, S), Style.Plain, stone * 0.8f); foreach (float x in new[] { -5.3f, 5f }) Trim(At(x, 0f, N - 0.7f), At(x + 0.3f, 7.3f, N + 0.1f), Style.Steel, Amber); Trim(At(-5.3f, 7f, N - 0.7f), At(5.3f, 7.3f, N + 0.1f), Style.Steel, Amber);
            foreach (float z in new[] { -733f, -742f, -764f, -773f }) { Lattice(At(L, H - 3.2f, z - 0.6f), At(R, H - 1.4f, z + 0.6f), 0); foreach (float x in new[] { L, R - 0.5f }) Trim(At(x, 0f, z - 0.3f), At(x + 0.5f, H - 1.4f, z + 0.3f), Style.Steel, dark); foreach (float x in new[] { -11f, 0f, 11f }) hanging.Add(At(x, 14f, z)); }
            for (float z = -775f; z < -731f; z += 6.4f) { int n = 1 + (int)(_r.Next() * 3.0); Stack(18.7f, z, n); if (z < -760f || z > -745f) Stack(-18.7f, z, 1 + (int)(_r.Next() * 3.0)); }
            Truck(-15.5f, -752f, dark); for (int k = 0; k < 5; k++) { float x = 13.5f + (k % 2) * 1.5f, z = -732f - k * 1.6f; Block(At(x - 0.6f, 0f, z - 0.6f), At(x + 0.6f, 1.2f, z + 0.6f), Style.Steel, V(0.46f, 0.32f, 0.20f)); }
            Spot(Stage.Main, At(L, -1.2f, N), At(R, 0f, S), At(0f, 0f, -753f)); Spot(Stage.Roof, At(L - 0.6f, H - 1.2f, N - 0.6f), At(R + 0.6f, H, S + 0.6f), At(0f, H, -735f));
            letterings.Add(new Lettering { text = "PIER 9", at = At(0f, 18.4f, S + 0.75f), yaw = 0f, height = 5f, wide = 24f, glow = 2.4f, color = Neon[0] });

            // --- the lighthouse, and the pier where the ferry comes in ---
            Block(At(-7f, 0f, -816f), At(7f, 62f, -800f), Style.Plain, white); foreach (float y in new[] { 9f, 29f, 49f }) Trim(At(-7.05f, y, -816.05f), At(7.05f, y + 10f, -799.95f), Style.Plain, red);
            for (float y = 5f; y < 60f; y += 10f) foreach (float x in new[] { -7.08f, 6.9f }) Trim(At(x, y, -808.7f), At(x + 0.18f, y + 1.8f, -807.3f), Style.Ribbon, white, 0.9);
            Trim(At(-7.6f, 61f, -816.6f), At(7.6f, 62.14f, -799.4f), Style.Plain, white); { Part q = parts[parts.Count - 1]; q.rim = 0.6f; parts[parts.Count - 1] = q; }
            Bx(At(-1.8f, 62f, -814.3f), At(1.8f, 68f, -810.7f)); Trim(At(-1.8f, 62f, -814.3f), At(1.8f, 63.2f, -810.7f), Style.Plain, white); Trim(At(-2.1f, 66.4f, -814.6f), At(2.1f, 67f, -810.4f), Style.Steel, red); Trim(At(-1.2f, 67f, -813.7f), At(1.2f, 67.8f, -811.3f), Style.Steel, red);
            foreach (float x in new[] { -1.8f, 1.65f }) foreach (float z in new[] { -814.3f, -810.85f }) Trim(At(x, 63.2f, z), At(x + 0.15f, 66.4f, z + 0.15f), Style.Steel, dark);
            lantern = At(0f, 64.8f, -812.5f); berth = At(24f, SEA, -850f);
            Spot(Stage.Beacon, At(-7f, 60.8f, -816f), At(7f, 62f, -800f), At(0f, 62f, -804.5f)); Spot(Stage.Dock, At(-14f, -1.2f, -882f), At(14f, 0f, -826f), At(0f, 0f, -850f));
            Stack(-10f, -790f, 2); Stack(18f, -806f, 3); Stack(21f, -806f, 2); Stack(-18f, -800f, 1);
            _d = dice;
        }
    }
}
