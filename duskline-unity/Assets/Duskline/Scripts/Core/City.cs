using System;
using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    public enum Style { Punched, Ribbon, Glass, Piers, Plain, Steel }

    /// The island: deterministic city layout. Data only: solids go into SolidWorld, looks go into lists
    /// that CityMesh turns into geometry.
    public partial class City
    {
        public const float PITCH_X = 88f, PITCH_Z = 104f, BLOCK_X = 62f, BLOCK_Z = 86f;
        public const int COLS = 10, ROWS = 10;
        public const float HALF_X = COLS * PITCH_X / 2f + 16f, HALF_Z = ROWS * PITCH_Z / 2f + 16f, SEA = -5f, KERB = 0.13f;

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static readonly Vector3[][] Tints = {
            new[] { V(0.62f, 0.36f, 0.30f), V(0.70f, 0.52f, 0.42f), V(0.48f, 0.40f, 0.46f), V(0.56f, 0.30f, 0.34f), V(0.72f, 0.62f, 0.54f) },
            new[] { V(0.44f, 0.40f, 0.52f), V(0.62f, 0.56f, 0.58f), V(0.34f, 0.32f, 0.44f), V(0.58f, 0.44f, 0.46f) },
            new[] { V(0.16f, 0.20f, 0.30f), V(0.20f, 0.17f, 0.30f), V(0.12f, 0.24f, 0.30f) },
            new[] { V(0.74f, 0.62f, 0.52f), V(0.52f, 0.44f, 0.52f), V(0.40f, 0.34f, 0.42f), V(0.66f, 0.48f, 0.42f) },
        };
        static readonly Vector2Int[] Cranes = { new Vector2Int(1, 1), new Vector2Int(-2, -3), new Vector2Int(-4, 2), new Vector2Int(3, -4) };
        public static bool IsPark(int i, int j) => (i == 2 && j == 1) || (i == -3 && j == -3);
        static readonly Vector3 Amber = V(0.86f, 0.56f, 0.20f);

        public struct Part { public Vector3 lo, hi, tint; public Style style; public float sun, seed, rim; }     // rim: an open top with an edge this wide
        public struct Truss { public Vector3 lo, hi; public int axis; }                                             // latticework: a crane's mast and jib
        public struct Tree { public Vector3 at; public float size, turn; }
        public struct Lamp { public float x, z, side; }
        public struct Mast { public Vector3 at; public float height; }
        public struct Start { public Vector3 pos; public float yaw; }

        /// mulberry32, so the layout never depends on an engine version.
        public class Rng
        {
            uint s;
            public Rng(uint v) { s = v; }
            public double Next()
            {
                unchecked
                {
                    s += 0x6d2b79f5u;
                    uint t = (s ^ (s >> 15)) * (1u | s);
                    t = (t + (t ^ (t >> 7)) * (61u | t)) ^ t;
                    return (t ^ (t >> 14)) / 4294967296.0;
                }
            }
        }

        public readonly SolidWorld world = new SolidWorld();
        public readonly List<Part> parts = new List<Part>();
        public readonly List<Truss> trusses = new List<Truss>();
        public readonly List<Tree> trees = new List<Tree>();
        public readonly List<Vector3> tanks = new List<Vector3>(), beacons = new List<Vector3>();
        public readonly List<Lamp> lamps = new List<Lamp>();
        public readonly List<Mast> masts = new List<Mast>();
        public readonly List<Start> starts = new List<Start>();          // the apartment first, then where each route begins
        public readonly List<float> stations = new List<float>();
        public readonly List<Box> pavements = new List<Box>();
        public readonly List<Box> glass = new List<Box>(), rails = new List<Box>();      // apartment panes, balcony ironwork
        Rng _r;
        bool _mute;                                                       // roll the dice, build nothing

        public City(uint seed = 7)
        {
            _r = new Rng(seed);
            // Ground slab: a real box, so everything above it uses one collision path.
            world.Add(V(-HALF_X, SEA - 20f, -HALF_Z), V(HALF_X, -KERB, HALF_Z));
            // Pavements stand a kerb's height above the road.
            for (int i = -COLS / 2 - 1; i <= COLS / 2; i++)
                for (int j = -ROWS / 2 - 1; j <= ROWS / 2; j++)
                {
                    Vector3 a = V(Mathf.Max(i * PITCH_X + 8f, -HALF_X), -1f, Mathf.Max(j * PITCH_Z + 5.5f, -HALF_Z)), b = V(Mathf.Min((i + 1) * PITCH_X - 8f, HALF_X), 0f, Mathf.Min((j + 1) * PITCH_Z - 5.5f, HALF_Z));
                    world.Add(a, b); pavements.Add(new Box(a, b));
                }
            Blocks();
            StreetFurniture();
            Landmarks();
            ElevatedLine();
            Home();
            Dress();
            Rig();
            Lobby();
            world.movers = new Movers(new Rng(3));
        }

        void Bx(Vector3 a, Vector3 b, bool thin = false) { if (!_mute) world.Add(a, b, thin); }

        void Solid(Vector3 a, Vector3 b, Style style, Vector3 tint, double sun, double sd = -1.0)
        {
            Bx(a, b);
            Deco(a, b, style, tint, sun, sd < 0.0 ? _r.Next() : sd);
        }

        void Deco(Vector3 a, Vector3 b, Style style, Vector3 tint, double sun, double sd = 0.5)
        {
            if (!_mute) parts.Add(new Part { lo = a, hi = b, style = style, tint = tint, sun = (float)sun, seed = (float)sd });
        }

        static double Skyline(double x, double z)
        {
            double g(double cx, double cz, double r) => Math.Exp(-((x - cx) * (x - cx) + (z - cz) * (z - cz)) / (r * r));
            return 34.0 + 95.0 * g(-40, -170, 190) + 80.0 * g(230, 190, 150) + 45.0 * g(-280, 230, 170) + 30.0 * g(40, 330, 130);
        }

        static Vector3 VD(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);

        void Tower(double x0, double z0, double x1, double z1, double scale = 1.0)
        {
            double sky = Skyline((x0 + x1) / 2.0, (z0 + z1) / 2.0) * scale;
            double h = sky * (0.62 + _r.Next() * 0.85);
            if (_r.Next() < 0.07) h *= 1.45;
            h = Math.Min(Math.Max(h, 22.0), 236.0);
            double r = _r.Next();
            Style style = h > 110.0 ? (r < 0.38 ? Style.Glass : r < 0.7 ? Style.Piers : Style.Ribbon)
                                    : (r < 0.46 ? Style.Punched : r < 0.72 ? Style.Ribbon : r < 0.88 ? Style.Piers : Style.Glass);
            Vector3[] set = Tints[(int)style];
            Vector3 pick = set[(int)(_r.Next() * set.Length)];
            double tx0 = 0.88 + _r.Next() * 0.22, ty0 = 0.88 + _r.Next() * 0.22, tz0 = 0.88 + _r.Next() * 0.22;
            Vector3 tint = VD(pick.x * tx0, pick.y * ty0, pick.z * tz0);
            Vector3 trim = G.Min(tint * 1.25f + Vector3.one * 0.03f, Vector3.one);
            double sun = sky * 0.75, sd = _r.Next();
            int tiers = h > 95.0 ? 3 : h > 55.0 && _r.Next() < 0.65 ? 2 : 1;
            double y = 0.0, a = x0, b = z0, c = x1, d = z1;
            for (int t = 0; t < tiers; t++)
            {
                double top = h;
                if (t < tiers - 1) top = h * (tiers == 3 ? (t == 0 ? 0.46 : 0.8) : 0.62) * (0.9 + _r.Next() * 0.2);
                Solid(VD(a, y, b), VD(c, top, d), style, tint, sun, sd);
                Deco(VD(a - 0.45, top - 0.9, b - 0.45), VD(c + 0.45, top + 0.14, d + 0.45), Style.Plain, trim, sun);      // cornice
                if (!_mute) { Part q = parts[parts.Count - 1]; q.rim = 0.45f; parts[parts.Count - 1] = q; }          // open in the middle: you stand on the roof itself
                if (t == 0 && style != Style.Glass) Deco(VD(a - 0.3, 5.0, b - 0.3), VD(c + 0.3, 5.7, d + 0.3), Style.Plain, trim, sun);
                y = top;
                if (t < tiers - 1)
                {
                    double ix = (c - a) * (0.09 + _r.Next() * 0.08), iz = (d - b) * (0.09 + _r.Next() * 0.08);
                    a += ix; c -= ix; b += iz; d -= iz;
                }
            }
            double w = c - a, l = d - b;
            if (w <= 10.0 || l <= 10.0) return;
            // Roofs you can land on and hook to.
            double bx = a + w * (0.2 + _r.Next() * 0.35), bz = b + l * (0.2 + _r.Next() * 0.35), rh = 3.0 + _r.Next() * 3.0;
            Solid(VD(bx, h, bz), VD(bx + w * 0.28, h + rh, bz + l * 0.28), Style.Plain, tint * 0.8f, sun);
            if (h < 95.0 && _r.Next() < 0.5)
            {
                double tx = a + w * 0.8, tz = b + l * 0.78;
                Bx(VD(tx - 1.7, h, tz - 1.7), VD(tx + 1.7, h + 7.4, tz + 1.7));
                if (!_mute) tanks.Add(VD(tx, h, tz));
            }
            if (h > 120.0 && _r.Next() < 0.75)
            {
                double mh = 16.0 + _r.Next() * 22.0;
                Vector3 m = VD(bx + w * 0.14, h + rh, bz + l * 0.14);
                Bx(m - V(0.35f, 0, 0.35f), m + V(0.35f, (float)mh, 0.35f));
                if (_mute) return;
                masts.Add(new Mast { at = m, height = (float)mh });
                beacons.Add(m + VD(0, mh + 0.4, 0));
            }
        }

        const int HOME_I = 0, HOME_J = 4;

        void Blocks()
        {
            for (int i = -COLS / 2; i < COLS / 2; i++)
                for (int j = -ROWS / 2; j < ROWS / 2; j++)
                {
                    double cx = (i + 0.5) * PITCH_X, cz = (j + 0.5) * PITCH_Z, x0 = cx - BLOCK_X / 2.0, x1 = cx + BLOCK_X / 2.0, z0 = cz - BLOCK_Z / 2.0;
                    if (IsPark(i, j))
                    {
                        for (int k = 0; k < 46; k++)
                        {
                            double tx = x0 + 4.0 + _r.Next() * (BLOCK_X - 8.0), tz = z0 + 4.0 + _r.Next() * (BLOCK_Z - 8.0), ts = 0.8 + _r.Next() * 0.8;
                            AddTree(VD(tx, 0, tz), ts, _r.Next());
                        }
                        continue;
                    }
                    _mute = i == HOME_I && j == HOME_J;                  // this one is built by hand
                    int n = 2 + (int)(_r.Next() * 2.4);                  // rows of lots along z
                    var cuts = new List<double> { z0 };
                    for (int k = 1; k < n; k++) cuts.Add(z0 + BLOCK_Z * (double)k / n + (_r.Next() - 0.5) * 9.0);
                    cuts.Add(z0 + BLOCK_Z);
                    for (int k = 0; k < n; k++)
                    {
                        double a = cuts[k] + (k > 0 ? 0.6 : 0.0), b = cuts[k + 1] - (k < n - 1 ? 0.6 : 0.0);
                        if (_r.Next() < 0.3) Tower(x0, a, x1, b, 1.12);
                        else
                        {
                            double m = cx + (_r.Next() - 0.5) * 14.0;
                            Tower(x0, a, m - 0.6, b);
                            Tower(m + 0.6, a, x1, b);
                        }
                    }
                    _mute = false;
                }
        }

        void AddTree(Vector3 at, double size, double turn)
        {
            float s = (float)size;
            trees.Add(new Tree { at = at, size = s, turn = (float)turn });
            world.Add(at + V(-0.17f, 0, -0.17f) * s, at + V(0.17f, 3.2f, 0.17f) * s, true);
        }

        void StreetFurniture()
        {
            for (int i = -COLS / 2; i <= COLS / 2; i++)
                for (double z = -HALF_Z + 20.0; z < HALF_Z - 10.0; z += 26.0)
                {
                    if (Math.Abs(((z / PITCH_Z) % 1.0 + 1.5) % 1.0 - 0.5) * PITCH_Z < 11.0) continue;      // in a cross street
                    for (int k = 0; k < 2; k++)
                    {
                        double s = k == 0 ? -1.0 : 1.0, x = i * PITCH_X + s * 9.2;
                        if (Math.Abs(x) > HALF_X - 3.0) continue;
                        lamps.Add(new Lamp { x = (float)x, z = (float)z, side = (float)-s });
                        world.Add(VD(x - 0.09, 0, z - 0.09), VD(x + 0.09, 7.05, z + 0.09), true);
                        world.Add(VD(Math.Min(x, x - s * 2.2), 6.95, z - 0.06), VD(Math.Max(x, x - s * 2.2), 7.05, z + 0.06), true);
                        if (_r.Next() < 0.55)
                        {
                            double ts = 0.55 + _r.Next() * 0.3;
                            AddTree(VD(i * PITCH_X + s * 10.6, 0, z + 13.0), ts, _r.Next());
                        }
                    }
                }
        }

        static readonly int[,] Bridges = { { 0, 60, 46 }, { 0, -150, 74 }, { 1, -95, 58 }, { 1, 250, 40 }, { -1, 170, 42 }, { -1, -60, 66 }, { 2, 60, 30 }, { -2, -250, 44 }, { 3, 160, 50 }, { -3, 60, 34 }, { 2, -330, 38 }, { -1, -390, 30 } };

        /// Skybridges, cranes.
        void Landmarks()
        {
            // Skybridges across avenues: things to swing from, under and over.
            for (int k = 0; k < Bridges.GetLength(0); k++)
            {
                float x = Bridges[k, 0] * PITCH_X, z = Bridges[k, 1], y = Bridges[k, 2];
                Solid(V(x - 13.4f, y, z - 2.4f), V(x + 13.4f, y + 4.2f, z + 2.4f), Style.Ribbon, V(0.5f, 0.42f, 0.5f), 60.0);
            }
            // Tower cranes: long arms over open air, the best hooks in town.
            foreach (Vector2Int c in Cranes)
            {
                float x = c.x * PITCH_X + 13f, cz = c.y * PITCH_Z + 9f, h = (float)(88.0 + _r.Next() * 40.0);
                Lattice(V(x - 1, 0, cz - 1), V(x + 1, h, cz + 1), 1);
                Lattice(V(x - 58, h, cz - 0.9f), V(x + 20, h + 1.8f, cz + 0.9f), 0);
                Solid(V(x + 14, h - 4, cz - 1.6f), V(x + 19, h, cz + 1.6f), Style.Plain, V(0.4f, 0.38f, 0.42f), 40.0);
                Lattice(V(x - 1.6f, h + 1.8f, cz - 1.2f), V(x + 1.6f, h + 8, cz + 1.2f), 1);
                beacons.Add(V(x, h + 8.6f, cz)); beacons.Add(V(x - 57.5f, h + 2.4f, cz));
            }
        }

        /// Solid to lines and bodies, open to the eye. Rolls the dice once, as a part would.
        void Lattice(Vector3 a, Vector3 b, int axis) { Bx(a, b); _r.Next(); trusses.Add(new Truss { lo = a, hi = b, axis = axis }); }

        /// The elevated line, with a station at every stop.
        void ElevatedLine()
        {
            Vector3 steel = V(0.36f, 0.32f, 0.42f);
            const float x = Movers.Rail.X;
            for (float z = -HALF_Z + 20f; z < HALF_Z - 20f; z += 40f) Solid(V(x - 3.6f, 11.4f, z), V(x + 3.6f, 12.6f, z + 40f), Style.Steel, steel, 90.0, 0.5);
            for (float z = -HALF_Z + 30f; z < HALF_Z - 20f; z += 40f)
                for (int k = 0; k < 2; k++) { float s = k == 0 ? -3f : 3f; Solid(V(x + s - 0.45f, 0, z - 0.45f), V(x + s + 0.45f, 11.4f, z + 0.45f), Style.Steel, steel, 90.0, 0.5); }
            foreach (float at in Movers.Rail.Stops)
            {
                stations.Add(at);
                for (int n = 0; n < 2; n++)
                {
                    float s = n == 0 ? -1f : 1f;
                    void Side(float a, float b, float y0, float y1, float z0, float z1, bool thin) => Bx(V(x + Mathf.Min(s * a, s * b), y0, at + z0), V(x + Mathf.Max(s * a, s * b), y1, at + z1), thin);
                    Side(3.42f, 6.6f, 12.6f, 13.65f, -30f, 30f, false);           // platform
                    Side(3.9f, 6.8f, 17.4f, 17.6f, -22f, 22f, false);             // canopy
                    Side(6.5f, 6.6f, 13.65f, 14.75f, -30f, 30f, true);            // back rail
                    for (int k = 0; k < 5; k++) Side(5.92f, 6.08f, 13.65f, 17.4f, k * 10f - 20.08f, k * 10f - 19.92f, true);
                    for (int k = 0; k < 2; k++) Side(5.3f, 5.8f, 13.65f, 14.10f, k * 20f - 11.2f, k * 20f - 8.8f, true);      // benches
                }
            }
        }

        public const float FLOOR = 44f;                 // of the apartment
        /// The apartment's inside; HomeMesh draws it.
        public static readonly Vector3 RoomLo = V(13.3f, FLOOR, 425.3f), RoomHi = V(25f, FLOOR + 3.2f, 434.4f);
        /// Furniture you can bump into, stand on, grab and vault. Heights are above the floor. HomeMesh draws from the same list.
        public static readonly Box[] Furniture = {
            new Box(V(14.10f, 0, 433.10f), V(16.90f, 0.42f, 434.10f)), new Box(V(14.10f, 0.42f, 433.78f), V(16.90f, 0.84f, 434.20f)),      // 0-1 sofa, its back
            new Box(V(14.10f, 0.42f, 433.10f), V(14.34f, 0.62f, 434.10f)), new Box(V(16.66f, 0.42f, 433.10f), V(16.90f, 0.62f, 434.10f)),  // 2-3 arms
            new Box(V(14.75f, 0, 431.55f), V(16.15f, 0.40f, 432.20f)),                                                                   // 4 coffee table
            new Box(V(19.30f, 0, 433.75f), V(24.10f, 0.92f, 434.40f)), new Box(V(19.30f, 1.50f, 434.05f), V(24.10f, 2.30f, 434.40f)),      // 5-6 kitchen
            new Box(V(24.18f, 0, 433.60f), V(25.00f, 2.05f, 434.40f)),                                                                   // 7 fridge
            new Box(V(19.70f, 0, 431.10f), V(22.30f, 0.94f, 431.95f)),                                                                   // 8 island
            new Box(V(20.10f, 0, 430.45f), V(20.46f, 0.66f, 430.81f)), new Box(V(21.40f, 0, 430.45f), V(21.76f, 0.66f, 430.81f)),          // 9-10 stools
            new Box(V(22.75f, 0, 425.45f), V(25.00f, 0.52f, 427.15f)), new Box(V(24.88f, 0, 425.40f), V(25.00f, 1.15f, 427.20f)),          // 11-12 bed
            new Box(V(24.45f, 0, 427.32f), V(25.00f, 0.48f, 427.80f)),                                                                   // 13 night stand
            new Box(V(15.30f, 0.68f, 425.40f), V(17.40f, 0.74f, 426.12f)), new Box(V(15.30f, 0, 425.40f), V(15.36f, 0.68f, 426.12f)), new Box(V(17.34f, 0, 425.40f), V(17.40f, 0.68f, 426.12f)),      // 14-16 desk
            new Box(V(24.62f, 0, 427.95f), V(25.00f, 2.10f, 428.95f)),                                                                   // 17 shelves
        };

        /// A corner building with one hollow floor: where you wake up.
        void Home()
        {
            Vector3 brick = V(0.60f, 0.36f, 0.30f), trim = V(0.74f, 0.62f, 0.56f);
            const float y = FLOOR;
            var r = new Rng(41);
            Solid(V(13, 0, 425), V(43, y - 0.25f, 468), Style.Punched, brick, 50.0, 0.37);
            Solid(V(25f, y - 0.25f, 425), V(43, y + 3.45f, 468), Style.Punched, brick, 50.0, 0.37);
            Solid(V(13, y - 0.25f, 434.4f), V(25f, y + 3.45f, 468), Style.Punched, brick, 50.0, 0.37);
            Solid(V(13, y + 3.2f, 425), V(43, y + 18f, 468), Style.Punched, brick, 50.0, 0.37);
            Deco(V(12.55f, y + 17.1f, 424.55f), V(43.45f, y + 18.4f, 468.45f), Style.Plain, trim, 50.0);
            Deco(V(12.7f, 5f, 424.7f), V(43.3f, 5.7f, 468.3f), Style.Plain, trim, 50.0);
            Solid(V(22, y + 18f, 440), V(31, y + 22f, 452), Style.Plain, brick * 0.8f, 50.0, 0.5);
            // Street walls of the apartment, with a sliding door to the west and a long window to the north.
            Vector3 up = V(0, y, 0);
            void Wall(Vector3 a, Vector3 b) => Solid(a + up, b + up, Style.Plain, brick, 50.0, 0.5);
            Wall(V(13, -0.25f, 425), V(25, 0, 434.4f));                       // floor
            Wall(V(13, 0, 425), V(13.3f, 3.2f, 427f)); Wall(V(13, 0, 431.6f), V(13.3f, 3.2f, 434.4f)); Wall(V(13, 2.55f, 427f), V(13.3f, 3.2f, 431.6f));
            Wall(V(13.3f, 0, 425), V(15f, 3.2f, 425.3f)); Wall(V(23f, 0, 425), V(25, 3.2f, 425.3f)); Wall(V(15f, 0, 425), V(23f, 0.55f, 425.3f)); Wall(V(15f, 2.6f, 425), V(23f, 3.2f, 425.3f));
            foreach (Box g in new[] { new Box(V(13.13f, 0, 429.3f), V(13.17f, 2.55f, 431.6f)), new Box(V(15f, 0.55f, 425.13f), V(23f, 2.6f, 425.17f)) })
            {
                Bx(g.lo + up, g.hi + up);
                glass.Add(new Box(g.lo + up, g.hi + up));
            }
            foreach (Box f in Furniture) Bx(f.lo + up, f.hi + up, true);
            // Balcony round the corner, with a board to jump from.
            Vector3 slab = V(0.46f, 0.42f, 0.46f);
            Solid(V(8.6f, y - 0.25f, 420.6f), V(13, y, 434.7f), Style.Plain, slab, 50.0, 0.5);
            Solid(V(13, y - 0.25f, 420.6f), V(25.3f, y, 425), Style.Plain, slab, 50.0, 0.5);
            Solid(V(9.1f, y - 0.14f, 417.4f), V(10.7f, y, 420.6f), Style.Steel, Amber, 50.0, 0.5);
            foreach (Vector4 q in new[] { new Vector4(8.6f, 420.6f, 8.66f, 434.7f), new Vector4(8.6f, 434.64f, 13f, 434.7f), new Vector4(10.9f, 420.6f, 25.3f, 420.66f), new Vector4(25.24f, 420.6f, 25.3f, 425f) })
            {
                Vector3 a = V(q.x, y, q.y), b = V(q.z, y + 1.05f, q.w);
                Bx(a, b, true);
                rails.Add(new Box(a, b));
            }
            // The rest of the block, from the same kit as everywhere else.
            Rng keep = _r; _r = r;
            Tower(44.2, 425, 75, 466);
            Tower(13, 469.2, 75, 511);
            _r = keep;
            starts.Add(new Start { pos = V(20.6f, y, 429f), yaw = Mathf.PI / 2f });
            starts.Add(new Start { pos = V(9.9f, y, 419.2f), yaw = 0f });
            starts.Add(new Start { pos = V(102.2f, 45.1f, 426.2f), yaw = 0f });      // corner roofs for the other routes
            starts.Add(new Start { pos = V(-73.8f, 45.3f, 426.2f), yaw = 0f });
        }
    }
}
