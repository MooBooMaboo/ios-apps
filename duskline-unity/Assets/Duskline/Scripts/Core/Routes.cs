using UnityEngine;

namespace Duskline
{
    public class Route { public string id, name, note; public int start; public float[] medals; public Vector3[] gates; }

    /// Gate centres sit on street lines. Medal times come from the autopilot (Checks/): gold is a clean run of its, with no wall touched at a bad moment.
    public static class Routes
    {
        public const float GATE_R = 9f;
        const float X = City.PITCH_X, Z = City.PITCH_Z;
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public static readonly Route[] All = {
            new Route { id = "first-light", name = "First Light", note = "One avenue, end to end", start = 1, medals = new[] { 36f, 46f, 62f },
                gates = new[] { V(0, 38, 350), V(0, 34, 285), V(0, 40, 215), V(0, 34, 145), V(0, 36, 75), V(0, 42, 0), V(0, 38, -75), V(0, 46, -105), V(0, 48, -210), V(0, 44, -290), V(0, 38, -370) } },
            new Route { id = "cross-stitch", name = "Cross Stitch", note = "Four corners, no brakes", start = 2, medals = new[] { 54f, 68f, 92f },
                gates = new[] { V(X, 42, 350), V(X, 36, 270), V(X + 8, 38, 2 * Z + 4), V(X + 50, 38, 2 * Z), V(2 * X - 6, 38, 2 * Z - 6), V(2 * X, 40, 150), V(2 * X, 44, 70), V(2 * X - 8, 40, 5), V(X + 44, 40, 0), V(X + 6, 42, -6), V(X, 40, -60), V(X, 40, -140), V(X, 42, -230), V(X, 38, -310) } },
            new Route { id = "high-wire", name = "High Wire", note = "Downtown, above the lamps", start = 3, medals = new[] { 53f, 67f, 90f },
                gates = new[] { V(-X, 50, 345), V(-X, 46, 265), V(-X, 58, 185), V(-X, 52, 100), V(-X, 60, 20), V(-X, 54, -50), V(-X, 64, -130), V(-X + 6, 62, -2 * Z + 4), V(-X + 46, 62, -2 * Z), V(-4, 62, -2 * Z - 6), V(0, 58, -280), V(0, 48, -360) } },
        };
        public static readonly string[] Medals = { "gold", "silver", "bronze" };
    }

    public enum RunEvent { None, Start, Gate, Finish }

    /// One attempt at a route.
    public class Run
    {
        public readonly Route route;
        public int next;
        public float time;
        public bool started, done;
        public Run(Route r) { route = r; }

        public bool Gate(int ahead, out Vector3 g)
        {
            bool any = next + ahead < route.gates.Length;
            g = any ? route.gates[next + ahead] : Vector3.zero;
            return any;
        }

        public RunEvent Update(float dt, Vector3 prev, Vector3 now, Vector3 pad)
        {
            if (done) return RunEvent.None;
            if (!started)
            {
                if (G.Flat(now - pad) < 4.6f && Mathf.Abs(now.y - pad.y) < 3f) return RunEvent.None;
                started = true;
                return RunEvent.Start;
            }
            time += dt;
            Vector3 g = route.gates[next];
            if (G.Dist(G.OnSegment(g, prev, now), g) > Routes.GATE_R) return RunEvent.None;
            next++;
            done = next == route.gates.Length;
            return done ? RunEvent.Finish : RunEvent.Gate;
        }

        public int Medal()
        {
            for (int i = 0; i < 3; i++) if (time <= route.medals[i]) return i;
            return -1;
        }
    }
}
