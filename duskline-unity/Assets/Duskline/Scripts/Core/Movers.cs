using System;
using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    public struct Box { public Vector3 lo, hi; public Box(Vector3 a, Vector3 b) { lo = a; hi = b; } }

    /// Everything solid that moves: street traffic and the trains on the elevated line.
    ///
    /// Traffic rides a green wave: every light runs a 16 s cycle, neighbours half a cycle apart. At 13 m/s
    /// (avenues) and 11 m/s (cross streets) a block takes exactly 8 s, so whoever leaves on green never
    /// meets red, and cross traffic never meets the avenues. The whole city repeats every 80 s.
    public class Movers
    {
        public const float CYCLE = 16f, LOOP = 80f;
        public const int TRAIN = 100000, FERRY = 200000; // keys from here up are train cars; and the one ferry
        public Vector3 ferry, sails; public bool afloat; // where it is and how fast it goes (Harbour)
        static readonly Box[] Decks = { new Box(V(-6.5f, -1.5f, -22f), V(6.5f, 3.3f, 23f)), new Box(V(-5.8f, 3.3f, -19f), V(5.8f, 6.3f, 11f)), new Box(V(-5f, 6.3f, -14f), V(5f, 9f, 7f)), new Box(V(-4f, 9f, -1f), V(4f, 11.4f, 5.5f)) };

        public enum Kind : byte { Sedan, Wagon, Cab, Truck, Bus }
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        /// Per kind: solid boxes; the car drives towards -Z.
        public static readonly Box[][] Shapes = {
            new[] { new Box(V(-0.92f, 0.22f, -2.30f), V(0.92f, 0.90f, 2.30f)), new Box(V(-0.74f, 0.90f, -0.75f), V(0.74f, 1.42f, 1.72f)) },
            new[] { new Box(V(-0.97f, 0.25f, -2.36f), V(0.97f, 1.02f, 2.36f)), new Box(V(-0.82f, 1.02f, -1.00f), V(0.82f, 1.72f, 2.26f)) },
            new[] { new Box(V(-0.92f, 0.22f, -2.30f), V(0.92f, 0.90f, 2.30f)), new Box(V(-0.74f, 0.90f, -0.75f), V(0.74f, 1.42f, 1.72f)) },
            new[] { new Box(V(-1.05f, 0.35f, -3.40f), V(1.05f, 2.25f, -1.55f)), new Box(V(-1.12f, 0.55f, -1.50f), V(1.12f, 3.05f, 3.45f)) },
            new[] { new Box(V(-1.26f, 0.30f, -5.70f), V(1.26f, 3.12f, 5.70f)) },
        };
        public static readonly float[] Half = { 2.3f, 2.36f, 2.3f, 3.45f, 5.7f };

        public class Lane
        {
            public int axis;                             // 0 runs along z, 1 along x
            public float off;                            // where it lies across the other axis
            public float dir = 1f, speed = 13f, length = 1040f;
            public readonly List<int> cars = new List<int>();     // front car first
            public bool busy;                            // somebody is braking; otherwise the clock says it all
        }

        public double clock;
        float back;                                      // seconds between now and the end of this frame
        public readonly List<Lane> lanes = new List<Lane>();
        public readonly List<double> s0 = new List<double>();
        public readonly List<float> lag = new List<float>();      // metres behind schedule
        public readonly List<float> pace = new List<float>();     // present speed
        public readonly List<Kind> kind = new List<Kind>();
        public readonly List<int> laneOf = new List<int>();
        public readonly List<float> tint = new List<float>();
        public readonly Rail rail = new Rail();

        // What the player could touch this frame.
        public readonly List<Vector3> lo = new List<Vector3>(), hi = new List<Vector3>(), vel = new List<Vector3>();
        public readonly List<int> key = new List<int>();
        public bool honked; public Vector3 honk;          // somebody just leaned on the horn here
        float _honk;

        // Last ray
        public float hitT; public Vector3 hitN; public int hitKey = -1;

        public Movers(City.Rng r)
        {
            for (int i = -5; i <= 5; i++)
                for (int side = 0; side < 2; side++)
                {
                    float d = side == 0 ? -1f : 1f;
                    for (int outer = 0; outer < 2; outer++)
                    {
                        // Lanes keep clear of the pillars under the elevated line.
                        float off = outer == 1 ? 5.7f : i == -2 ? 1.35f : 2.1f;
                        Lane l = AddLane(0, i * City.PITCH_X - d * off, d, 13f, 1040f);
                        for (int n = 0; n < 5; n++)
                            for (int slot = 0; slot < 2; slot++)
                            {
                                double a = r.Next(), b = r.Next(), c = r.Next();
                                if (a > 0.76) continue;
                                AddCar(l, 13.0 * (8.0 * i + 8.0 - (0.5 + slot * 4.0 + b * 2.6)) + 208.0 * n, c, outer == 1 && slot == 0);
                            }
                        SortLane(l);
                    }
                }
            for (int j = -4; j <= 4; j++)
                for (int side = 0; side < 2; side++)
                {
                    float d = side == 0 ? -1f : 1f;
                    Lane l = AddLane(1, j * City.PITCH_Z + d * 2.6f, d, 11f, 880f);
                    for (int n = 0; n < 5; n++)
                        for (int slot = 0; slot < 2; slot++)
                        {
                            double a = r.Next(), b = r.Next(), c = r.Next();
                            if (a > 0.8) continue;
                            AddCar(l, 11.0 * (8.0 * j + 8.0 - (10.5 + slot * 2.6 + b * 0.9)) + 176.0 * n, c, false);
                        }
                    SortLane(l);
                }
        }

        Lane AddLane(int axis, float off, float dir, float speed, float length)
        {
            var l = new Lane { axis = axis, off = off, dir = dir, speed = speed, length = length };
            lanes.Add(l);
            return l;
        }

        void AddCar(Lane l, double at, double rnd, bool wide)
        {
            l.cars.Add(s0.Count);
            s0.Add(G.PosMod(at, (double)l.length)); lag.Add(0f); pace.Add(l.speed);
            double k = G.PosMod(rnd * 13.7, 1.0);
            kind.Add(wide && k < 0.16 ? Kind.Bus : k < 0.13 ? Kind.Truck : k < 0.31 ? Kind.Cab : k < 0.58 ? Kind.Wagon : Kind.Sedan);
            laneOf.Add(lanes.Count - 1); tint.Add((float)rnd);
        }

        void SortLane(Lane l) => l.cars.Sort((a, b) => s0[b].CompareTo(s0[a]));

        /// Distance along the lane at the end of this frame, -length/2 .. length/2.
        public float Along(int i)
        {
            Lane l = lanes[laneOf[i]];
            return (float)(G.PosMod(s0[i] + l.speed * clock - lag[i], (double)l.length) - l.length * 0.5);
        }

        Vector3 CarOrigin(int i)
        {
            Lane l = lanes[laneOf[i]];
            float s = (Along(i) - pace[i] * back) * l.dir;
            return l.axis == 1 ? new Vector3(s, -City.KERB, l.off) : new Vector3(l.off, -City.KERB, s);
        }

        Vector3 CarVel(int i)
        {
            Lane l = lanes[laneOf[i]];
            return l.axis == 1 ? new Vector3(pace[i] * l.dir, 0, 0) : new Vector3(0, 0, pace[i] * l.dir);
        }

        /// Where the thing with this key is right now, and how fast.
        public Vector3 Origin(int k) => k == FERRY ? ferry : k >= TRAIN ? rail.Origin(k - TRAIN, back) : CarOrigin(k);
        public Vector3 Velocity(int k) => k == FERRY ? sails : k >= TRAIN ? rail.Velocity(k - TRAIN) : CarVel(k);

        /// Turn a box from "driving towards -Z" into the lane's direction.
        static Box Face(Lane l, in Box b)
        {
            Vector3 a = b.lo, c = b.hi;
            if (l.axis == 1)
                return l.dir > 0f ? new Box(new Vector3(-c.z, a.y, a.x), new Vector3(-a.z, c.y, c.x)) : new Box(new Vector3(a.z, a.y, -c.x), new Vector3(c.z, c.y, -a.x));
            return l.dir > 0f ? new Box(new Vector3(-c.x, a.y, -c.z), new Vector3(-a.x, c.y, -a.z)) : b;
        }

        /// Move everything to the end of the coming frame, then list what is within reach of the player.
        public void Step(float dt, Vector3 who)
        {
            clock = G.PosMod(clock + dt, (double)LOOP);
            _honk -= dt; honked = false;
            rail.Step(dt);
            lo.Clear(); hi.Clear(); vel.Clear(); key.Clear();
            back = dt;                                                 // the list starts where this frame starts
            bool low = who.y < 12f;
            for (int n = 0; n < lanes.Count; n++)
            {
                Lane l = lanes[n];
                float across = Mathf.Abs((l.axis == 1 ? who.z : who.x) - l.off);
                bool here = low && across < 14f, inRoad = here && across < 1.7f && who.y < 2.2f;
                if (l.busy || inRoad) Drive(dt, l, who, inRoad);
                if (!here) continue;
                float p = (l.axis == 1 ? who.x : who.z) * l.dir;
                foreach (int i in l.cars) if (Mathf.Abs(Along(i) - p) < 14f) ListCar(i, l);
            }
            rail.Nearby(this, who); if (afloat && Mathf.Abs(who.x - ferry.x) < 14f && Mathf.Abs(who.z - ferry.z) < 32f) foreach (Box b in Decks) { lo.Add(ferry + b.lo); hi.Add(ferry + b.hi); vel.Add(sails); key.Add(FERRY); }
        }

        /// Playing together: the same cars in the same places as the friend who leads. Far off jumps there, a little off drifts there unnoticed.
        public void Follow(double c, double r, float dt)
        {
            double Off(double to, double at, double loop) => G.PosMod(to - at + loop * 0.5, loop) - loop * 0.5;
            double Step(double d) => Math.Abs(d) > 0.4 ? d : Math.Max(-0.03 * dt, Math.Min(0.03 * dt, d));
            clock = G.PosMod(clock + Step(Off(c, clock, LOOP)), (double)LOOP); rail.time = G.PosMod(rail.time + Step(Off(r, rail.time, rail.period)), rail.period);
        }

        /// The frame has moved on by h seconds.
        public void Advance(float h)
        {
            back = Mathf.Max(0f, back - h);
            for (int n = 0; n < lo.Count; n++) { Vector3 d = vel[n] * h; lo[n] += d; hi[n] += d; }
        }

        void ListCar(int i, Lane l)
        {
            Vector3 at = CarOrigin(i), v = CarVel(i);
            foreach (Box s in Shapes[(int)kind[i]]) { Box b = Face(l, s); lo.Add(at + b.lo); hi.Add(at + b.hi); vel.Add(v); key.Add(i); }
        }

        /// Somebody is in the road, or the queue behind them has not cleared yet.
        void Drive(float dt, Lane l, Vector3 who, bool blocked)
        {
            float p = (l.axis == 1 ? who.x : who.z) * l.dir;
            int count = l.cars.Count;
            bool late = false;
            for (int n = 0; n < count; n++)
            {
                int i = l.cars[n];
                float s = Along(i), nose = Half[(int)kind[i]], room = float.PositiveInfinity;
                if (blocked && p > s) room = p - s - nose - 2.2f;
                if (count > 1)
                {
                    int f = l.cars[(n - 1 + count) % count];
                    float gap = G.PosMod(Along(f) - s, l.length) - nose - Half[(int)kind[f]] - 1.6f;
                    if (lag[f] > 0f || lag[i] > 0f) room = Mathf.Min(room, gap);
                }
                float want = l.speed * (lag[i] > 0f ? 1.3f : 1f);
                if (room < 40f) want = Mathf.Min(want, Mathf.Sqrt(Mathf.Max(0f, 2f * 6.5f * room)));
                if (blocked && p > s && room < 9f && pace[i] > 3f && _honk <= 0f) { honk = CarOrigin(i); honked = true; _honk = 1.6f + tint[i]; }
                float was = pace[i];
                pace[i] = Mathf.MoveTowards(was, want, (want < was ? 11f : 4f) * dt);
                lag[i] += (l.speed - pace[i]) * dt;
                if (lag[i] <= 0f && want >= l.speed) { lag[i] = 0f; pace[i] = l.speed; }
                else if (lag[i] >= l.length) lag[i] -= l.length;
                if (lag[i] != 0f) late = true;
            }
            l.busy = late;
        }

        /// Direct ray against traffic and trains. Direction normalised; read hitT, hitN, hitKey.
        public bool Raycast(Vector3 o, Vector3 d, float maxT)
        {
            hitT = maxT; hitKey = -1;
            var inv = new Vector3(Mathf.Abs(d.x) > 1e-9f ? 1f / d.x : 1e18f, Mathf.Abs(d.y) > 1e-9f ? 1f / d.y : 1e18f, Mathf.Abs(d.z) > 1e-9f ? 1f / d.z : 1e18f);
            // Cars live below 3.2 m: only the stretch of the ray down there matters.
            float a = 0f, b = maxT;
            if (o.y > 3.2f) a = d.y < 0f ? (3.2f - o.y) * inv.y : float.PositiveInfinity;
            else if (d.y > 0f) b = Mathf.Min(b, (3.2f - o.y) * inv.y);
            if (a < b)
            {
                Vector3 p = o + d * a, q = o + d * b, small = G.Min(p, q), big = G.Max(p, q);
                foreach (Lane l in lanes)
                {
                    if (l.off < (l.axis == 1 ? small.z : small.x) - 1.3f || l.off > (l.axis == 1 ? big.z : big.x) + 1.3f) continue;
                    float s1 = (l.axis == 1 ? small.x : small.z) - 6f, s2 = (l.axis == 1 ? big.x : big.z) + 6f;
                    foreach (int i in l.cars)
                    {
                        float s = Along(i) * l.dir;
                        if (s < s1 || s > s2) continue;
                        Vector3 at = CarOrigin(i);
                        foreach (Box shape in Shapes[(int)kind[i]]) { Box f = Face(l, shape); Slab(o, inv, at + f.lo, at + f.hi, i); }
                    }
                }
            }
            rail.Raycast(this, o, inv); if (afloat) foreach (Box q in Decks) Slab(o, inv, ferry + q.lo, ferry + q.hi, FERRY);
            return hitKey >= 0;
        }

        internal void Slab(Vector3 o, Vector3 inv, Vector3 a, Vector3 b, int k)
        {
            Vector3 p = G.Mul(a - o, inv), q = G.Mul(b - o, inv), near = G.Min(p, q), far = G.Max(p, q);
            float t = Mathf.Max(near.x, Mathf.Max(near.y, near.z));
            if (t < 0f || t >= hitT || t >= Mathf.Min(far.x, Mathf.Min(far.y, far.z))) return;
            hitT = t; hitKey = k;
            hitN = t == near.x ? new Vector3(-G.Sign(inv.x), 0, 0) : t == near.y ? new Vector3(0, -G.Sign(inv.y), 0) : new Vector3(0, 0, -G.Sign(inv.z));
        }

        /// Two three-car trains shuttling along the elevated line, one per track.
        public class Rail
        {
            public const int CARS = 3;
            public const float LENGTH = 17f, PITCH = 17.7f, SPEED = 20f, ACCEL = 2.4f, DWELL = 10f, FLOOR = 13.65f, X = -2f * City.PITCH_X, TRACK = 1.8f, DOOR = 4.2f, DOOR_W = 0.85f;
            public static readonly float[] Stops = { -480f, -156f, 156f, 480f };
            /// Solid boxes of one car, relative to its middle at rail height 0. The last four are the doors.
            public static readonly Box[] Boxes = MakeBoxes();

            public double time;
            public double period;
            public readonly float[] z = new float[2], v = new float[2];
            public readonly float[] doors = { 1f, 1f };              // 1 = open
            readonly bool[] stopped = { true, true };
            public int arrived = -1, left = -1;                       // train that opened its doors / pulled out this frame
            struct Leg { public double start, gone; public float from, to; }
            readonly List<Leg> legs = new List<Leg>();

            static Box[] MakeBoxes()
            {
                const float f = FLOOR;
                var o = new List<Box> {
                    new Box(V(-1.45f, 12.85f, -8.5f), V(1.45f, f, 8.5f)), new Box(V(-1.45f, 15.95f, -8.5f), V(1.45f, 16.35f, 8.5f)),
                    new Box(V(-1.45f, f, -8.5f), V(1.45f, 15.95f, -8.38f)), new Box(V(-1.45f, f, 8.38f), V(1.45f, 15.95f, 8.5f)) };
                Box Side(float s, float a, float b, float y0, float y1, float z0, float z1) => new Box(V(Mathf.Min(s * a, s * b), y0, z0), V(Mathf.Max(s * a, s * b), y1, z1));
                for (int k = 0; k < 2; k++)
                {
                    float s = k == 0 ? -1f : 1f;
                    o.Add(Side(s, 1.45f, 1.37f, f, 15.95f, -8.5f, -DOOR - DOOR_W));
                    o.Add(Side(s, 1.45f, 1.37f, f, 15.95f, -DOOR + DOOR_W, DOOR - DOOR_W));
                    o.Add(Side(s, 1.45f, 1.37f, f, 15.95f, DOOR + DOOR_W, 8.5f));
                    o.Add(Side(s, 1.37f, 0.93f, f, f + 0.46f, -2.6f, 2.6f));        // bench
                }
                foreach (float p in new[] { -DOOR, 0f, DOOR }) o.Add(new Box(V(-0.03f, f, p - 0.03f), V(0.03f, 15.95f, p + 0.03f)));
                for (int k = 0; k < 2; k++)
                    foreach (float d in new[] { -DOOR, DOOR }) o.Add(Side(k == 0 ? -1f : 1f, 1.45f, 1.39f, f, 15.95f, d - DOOR_W, d + DOOR_W));
                return o.ToArray();
            }

            public Rail()
            {
                double t = 0;
                int[] order = { 0, 1, 2, 3, 2, 1, 0 };
                for (int k = 0; k < 6; k++)
                {
                    t += DWELL;
                    float a = Stops[order[k]], b = Stops[order[k + 1]];
                    double gone = 2.0 * SPEED / ACCEL + (Mathf.Abs(b - a) - SPEED * SPEED / ACCEL) / SPEED;
                    legs.Add(new Leg { start = t, from = a, to = b, gone = gone });
                    t += gone;
                }
                period = t; time = DWELL + 14.0;
                Step(0f);
            }

            public void Step(float dt)
            {
                time = G.PosMod(time + dt, period);
                arrived = left = -1;
                for (int n = 0; n < 2; n++)
                {
                    double t = G.PosMod(time + n * period * 0.5, period);
                    z[n] = Stops[0]; v[n] = 0f;
                    float open = 0f;
                    foreach (Leg g in legs)
                    {
                        if (t < g.start)
                        {
                            open = Mathf.Min(Mathf.Clamp01((float)(g.start - t - 0.4) / 0.9f), Mathf.Clamp01((float)(t - (g.start - DWELL) - 0.3) / 0.9f));
                            break;
                        }
                        float u = (float)(t - g.start), gone = (float)g.gone, way = G.Sign(g.to - g.from);
                        if (u < gone)
                        {
                            const float ramp = SPEED / ACCEL;
                            float d;
                            if (u < ramp) { d = 0.5f * ACCEL * u * u; v[n] = ACCEL * u; }
                            else if (u < gone - ramp) { d = 0.5f * ACCEL * ramp * ramp + SPEED * (u - ramp); v[n] = SPEED; }
                            else { d = Mathf.Abs(g.to - g.from) - 0.5f * ACCEL * (gone - u) * (gone - u); v[n] = ACCEL * (gone - u); }
                            z[n] = g.from + way * d; v[n] *= way;
                            break;
                        }
                        z[n] = g.to;
                    }
                    bool still = v[n] == 0f;
                    if (doors[n] == 0f && open > 0f) arrived = n;
                    if (stopped[n] && !still) left = n;
                    doors[n] = open; stopped[n] = still;
                }
            }

            public Vector3 Origin(int k, float back)
            {
                int n = k / CARS;
                return new Vector3(X + (n == 1 ? TRACK : -TRACK), 0, z[n] - v[n] * back + (k % CARS - 1) * PITCH);
            }

            public Vector3 Velocity(int k) => new Vector3(0, 0, v[k / CARS]);

            int Solid(int train) => Boxes.Length - (doors[train] > 0.6f ? 4 : 0);

            public void Nearby(Movers m, Vector3 who)
            {
                if (Mathf.Abs(who.x - X) > 12f || who.y > 22f || who.y < 6f) return;
                for (int k = 0; k < CARS * 2; k++)
                {
                    Vector3 at = Origin(k, m.back);
                    if (Mathf.Abs(who.z - at.z) > LENGTH * 0.5f + 4f) continue;
                    for (int b = 0; b < Solid(k / CARS); b++)
                    {
                        Vector3 a = at + Boxes[b].lo, c = at + Boxes[b].hi;
                        if (a.z > who.z + 5f || c.z < who.z - 5f) continue;
                        m.lo.Add(a); m.hi.Add(c); m.vel.Add(Velocity(k)); m.key.Add(TRAIN + k);
                    }
                }
            }

            public void Raycast(Movers m, Vector3 o, Vector3 inv)
            {
                for (int n = 0; n < 2; n++)
                {
                    Vector3 c = Origin(n * CARS + 1, m.back);
                    const float h = PITCH * 1.5f;
                    Vector3 p = G.Mul(c + V(-1.45f, 12.8f, -h) - o, inv), q = G.Mul(c + V(1.45f, 16.4f, h) - o, inv), near = G.Min(p, q), far = G.Max(p, q);
                    float exit = Mathf.Min(far.x, Mathf.Min(far.y, far.z));
                    if (Mathf.Max(near.x, Mathf.Max(near.y, near.z)) > Mathf.Min(m.hitT, exit) || exit < 0f) continue;
                    for (int k = n * CARS; k < n * CARS + CARS; k++)
                    {
                        Vector3 at = Origin(k, m.back);
                        for (int b = 0; b < Solid(n); b++) m.Slab(o, inv, at + Boxes[b].lo, at + Boxes[b].hi, TRAIN + k);
                    }
                }
            }
        }
    }
}
