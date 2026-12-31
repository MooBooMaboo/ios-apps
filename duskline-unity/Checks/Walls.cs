// Along the walls of the real city: dotnet run -c Release -- along
using System;
using System.Collections.Generic;
using System.Linq;
using Duskline;
using UnityEngine;

namespace DusklineChecks
{
    public static class Walls
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// Everybody who comes past a wall with the stick held: how they come at it, how fast, where they look, arms or no arms.
        public static void Along(Action<bool, string, string> Ok, float hz)
        {
            Resources.Root = System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../Assets/Duskline/Resources");
            var cam = new GameObject("Camera").AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 4500f; Pictures.Cam = cam;
            var p = new Someone(cam) { hz = hz }; Game g = p.g; SolidWorld w = g.city.world; Swinger sw = g.player; var rnd = new Random((int)hz); var walls = new List<(Vector3 at, Vector3 n, Vector3 way)>();
            while (walls.Count < 10)
            {
                Vector3 from = V(rnd.Next(-500, 500), rnd.Next(22, 60), rnd.Next(-500, 500)), to = new[] { V(1, 0, 0), V(-1, 0, 0), V(0, 0, 1), V(0, 0, -1) }[rnd.Next(4)];
                if (w.Contains(from) || !w.Raycast(from, to, 40) || w.hitT < 8 || w.hitN.y != 0) continue;
                Vector3 at = from + to * w.hitT, n = w.hitN, way = G.Cross(G.Up, n) * (rnd.Next(2) * 2 - 1); bool good = true;
                for (float d = -9; d < 16 && good; d += 1) for (float y = -7; y < 9 && good; y += 2) good = w.Raycast(at + way * d + G.Up * y + n * 3f, n * -1f, 4.2f) && !w.Contains(at + way * d + G.Up * y + n * 2.4f);          // a real wall, sills and piers and all
                if (good) walls.Add((at, n, way));
            }
            void Look(Vector3 to) => g.yaw = MathF.Atan2(-to.x, -to.z);
            void Leapt() => typeof(Swinger).GetField("_leapt", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(sw, true);

            var bad = new List<string>(); int all = 0, jolts = 0; float worst = 0, longest = 0, rose = 0;
            foreach ((Vector3 at, Vector3 n, Vector3 way) in walls)
                foreach ((string how, float turn, float speed, float vy, float look, bool arms) in new[] {
                    ("past it", 0.1f, 9f, -2f, 0f, false), ("past it, arms", 0.1f, 9f, -2f, 0f, true), ("jump beside it", 0.05f, 8f, 7.5f, 0f, false), ("slanting", 0.6f, 9f, -2f, 0f, false), ("steep", 0.72f, 9f, -2f, 0f, false),
                    ("falling", 0.2f, 12f, -14f, 0f, false), ("fast", 0.15f, 24f, -4f, 0f, false), ("look at the street", 0.2f, 10f, -2f, 0.6f, false), ("look far out", 0.2f, 10f, -2f, 1.0f, false), ("look at the wall", 0.2f, 10f, -2f, -0.6f, false) })
                {
                    Vector3 dir = way * MathF.Cos(turn) - n * MathF.Sin(turn), start = at + n * (vy > 5 ? 1.3f : 1.9f + MathF.Tan(turn) * 2f) - way * 2f; p.Start(start, dir * speed + G.Up * vy); sw.airTime = 0.4f; p.left = V(0, 1, 0); Look(dir); if (vy > 5) Leapt(); all++;
                    float ran = 0; bool on = false; string end = "";
                    for (float t = 0; t < 2.4f && end == ""; t += 1 / hz)
                    {
                        float s = MathF.Sin(t * 12.6f) * 0.2f; for (int k = 0; k < 2; k++) p.hand[k] = Someone.Ready(k) + (arms ? V(0, s * 0.4f, s) * (k == 0 ? 1 : -1) : Vector3.zero);
                        bool was = sw.wallRun != Vector3.zero; if (was) Look(way * MathF.Cos(look) + n * MathF.Sin(look)); Vector3 v0 = sw.vel; p.Go(1 / hz);
                        if (sw.wallRun != Vector3.zero) { on = true; ran += 1 / hz; if (look < -0.5f) rose = MathF.Max(rose, sw.pos.y - at.y); }
                        else if (was) end = w.Raycast(sw.pos + G.Up * 0.9f + way * 1.2f + n, n * -1f, 3.4f) && !w.Raycast(sw.pos + G.Up * 0.9f, way, 1.5f) ? "dropped" : "over";
                        if (was) { float j = (sw.vel - v0).magnitude; worst = MathF.Max(worst, j); if (j > 4) jolts++; }
                    }
                    longest = MathF.Max(longest, ran); if (!on || end == "dropped") bad.Add($"{how} at {at.x:0},{at.y:0},{at.z:0}: {(on ? $"dropped after {ran:0.0} s" : "never got on")}");
                }
            Ok(bad.Count <= all / 50 && jolts <= all / 25 && rose > 6, $"hold the stick past any wall at {hz:0} Hz and you run on it, up a jump or down a fall, wherever you look, until the wall ends", $"{all - bad.Count} of {all}, {jolts} jolts, the worst {worst:0.0} m/s; look at the wall and you go {rose:0} m up; {string.Join("; ", bad.Take(6))}");

            // What must not happen, and how you get off.
            int stuck = 0, held = 0, hung = 0, off = 0, back = 0; float flew = 99;
            foreach ((Vector3 at, Vector3 n, Vector3 way) in walls)
            {
                p.Start(at + n * 1.2f - way * 2f, way * 14 + G.Up * 9); sw.airTime = 0.4f; p.left = V(0, 1, 0); Look(way); p.Go(0.4f); if (sw.wallRun != Vector3.zero && !sw.climbs) stuck++;          // up out of a swing
                void On(bool grip) { p.Start(at + n * 1.8f - way * 2f, way * 10 - n * 2); sw.airTime = 0.4f; p.left = V(0, 1, 0); Look(way); p.grip[0] = p.grip[1] = grip; p.Go(0.5f); if (sw.wallRun != Vector3.zero) held++; }
                On(true); if (sw.Holding) hung++;
                On(false); p.left = Vector2.zero; p.Go(0.6f); if (sw.wallRun == Vector3.zero) off++;
                On(false); p.left = V(0, -1, 0); p.Go(0.7f); if (sw.wallRun == Vector3.zero) back++;
                On(false); Vector3 to = G.Norm(way + n); Look(to); p.Go(0.1f); p.a = true; p.Go(0.05f); p.a = false; flew = MathF.Min(flew, G.Dot(sw.vel, to));
            }
            int c = walls.Count; Ok(stuck <= c / 10 && held >= c * 4 - 1 && hung == 0, "swing up past a wall and it does not catch you, and fists held shut do not grab it as you run", $"caught {stuck} of {c}, ran {held} of {c * 4}, grabbed {hung}");
            Ok(off == c && back == c && flew > 10, "let go of the stick or pull it back and you come off, jump and you fly the way you look", $"let go {off}, back {back} of {c}, {flew:0} m/s that way");
        }
    }
}
