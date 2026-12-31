// Still pictures from the game's own drawing code: dotnet run -c Release -- city <folder>, then picture.py <folder>
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Duskline;
using UnityEngine;

namespace DusklineChecks
{
    public static class Pictures
    {
        public static Camera Cam;
        public static void Look(Vector3 eye, Vector3 at, float fov = 75f)
        {
            Cam.transform.SetPositionAndRotation(U.Pos(eye), Facing(U.Pos(at) - U.Pos(eye))); Cam.fieldOfView = fov;
        }
        /// Unity's Quaternion.LookRotation.
        public static Quaternion Facing(Vector3 f)
        {
            f = f.normalized; float yaw = Mathf.Atan2(f.x, f.z), pitch = -Mathf.Asin(f.y);
            return new Quaternion(0, Mathf.Sin(yaw / 2), 0, Mathf.Cos(yaw / 2)) * new Quaternion(Mathf.Sin(pitch / 2), 0, 0, Mathf.Cos(pitch / 2));
        }

        public static void Run(string[] a)
        {
            Resources.Root = Path.Combine(AppContext.BaseDirectory, "../../../../Assets/Duskline/Resources");
            string dir = a.Length > 1 ? a[1] : "pictures"; Directory.CreateDirectory(dir);
            var g = new GameObject("Camera"); Cam = g.AddComponent<Camera>(); Cam.nearClipPlane = 0.05f; Cam.farClipPlane = 4500f;
            if (a[0] == "city") City_(dir, a);
            if (a[0] == "body") Body_(dir, a);
            if (a[0] == "game") Game_(dir, a);
            if (a[0] == "room") Room_(dir, a);
            if (a[0] == "sight") Sight_();
        }

        /// Is anything skipped that could be seen? Lines of sight through the real solids against what Sight says, from hundreds of places.
        public static int Sight_()
        {
            var city = new City(); CityMesh.Build(city, new GameObject("City").transform); var r = new City.Rng(5); float F(float lo, float hi) => lo + (float)r.Next() * (hi - lo);
            bool Clear(Vector3 from, Vector3 to) { Vector3 d = to - from; float l = G.Len(d); return !city.world.Raycast(from, d * (1f / l), l - 0.02f); }
            bool Inside(Vector3 v) => city.parts.Exists(q => v.x > q.lo.x - 0.05f && v.x < q.hi.x + 0.05f && v.z > q.lo.z - 0.05f && v.z < q.hi.z + 0.05f && v.y > q.lo.y - 0.05f && v.y < q.hi.y + 0.05f);
            int places = 0, wrong = 0, hidden = 0, asked = 0, really = 0; double ms = 0; var w = new System.Diagnostics.Stopwatch();
            for (int e = 0; e < 1500; e++)
            {
                Vector3 eye = e % 3 == 0 ? new Vector3(Mathf.Round(F(-4, 4)) * City.PITCH_X + F(-9, 9), F(1.7f, 90), F(-480, 480)) : e % 3 == 1 ? new Vector3(F(-400, 400), F(1.7f, 60), Mathf.Round(F(-4, 4)) * City.PITCH_Z + F(-6, 6)) : new Vector3(F(-420, 420), F(40, 260), F(-500, 500));
                if (Inside(eye)) continue;
                places++; Sight.Again(); w.Restart(); Sight.Look(eye); ms += w.Elapsed.TotalMilliseconds;
                for (int n = 0; n < 500; n++)
                {
                    City.Part p = city.parts[(int)(r.Next() * city.parts.Count)]; Vector3 lo, hi;
                    if (n % 3 == 0) { lo = p.lo - Vector3.one * 0.02f; hi = p.hi + Vector3.one * 0.02f; }                                                          // a whole building
                    else { Vector3 at = n % 3 == 1 ? new Vector3(F(p.lo.x - 8, p.hi.x + 8), F(0.05f, p.hi.y + 6), F(p.lo.z - 8, p.hi.z + 8)) : new Vector3(F(-430, 430), F(0.05f, 8), F(-520, 520)), s = new Vector3(F(0.2f, 5), F(0.2f, 5), F(0.2f, 5)); lo = at; hi = at + s; }      // something small on or near one, or in the street
                    asked++; bool sees = Sight.Sees(lo, hi); if (!sees) hidden++;
                    Vector3 from = eye + G.Norm(new Vector3(F(-1, 1), F(-1, 1), F(-1, 1))) * F(0, 1.5f); if (Inside(from) || !Clear(eye, from)) from = eye;
                    bool any = false; for (int q = 0; q < 24 && !any; q++) any = Clear(from, new Vector3((q & 1) == 0 ? lo.x : hi.x, (q & 2) == 0 && q < 16 ? lo.y : hi.y, (q & 4) == 0 ? lo.z : hi.z) + (q < 8 ? Vector3.zero : new Vector3(F(0, 1) * ((q & 1) == 0 ? 1 : -1) * (hi.x - lo.x), 0, 0)));
                    if (!any) really++;
                    if (any && !sees) { wrong++; if (wrong < 6) Console.WriteLine($"  seen but skipped: from {from} (at {eye}) box {lo} {hi}"); }
                }
            }
            Console.WriteLine($"sight: {asked} boxes, {hidden} skipped of about {really} hidden, {wrong} wrongly; {places} places, {ms / places:0.00} ms a look here, {Sight.Count}");
            return wrong;
        }

        static void City_(string dir, string[] a)
        {
            var city = new City(); var movers = city.world.movers;
            var root = new GameObject("City").transform;
            var w = System.Diagnostics.Stopwatch.StartNew();
            CityMesh.Build(city, root); Console.WriteLine($"city meshes {w.ElapsedMilliseconds} ms"); w.Restart();
            var day = new Daylight(city); Console.WriteLine($"height and sky maps {w.ElapsedMilliseconds} ms"); w.Restart();
            var fittings = new Fittings(city); Console.WriteLine($"fittings {w.ElapsedMilliseconds} ms: " + string.Join(", ", Enumerable.Range(0, (int)Fit.Count).Select(f => $"{(Fit)f} {city.fittings.Count(q => (int)q.kind == f)} x {Pieces.Make((Fit)f, false).i.Count / 3}/{Pieces.Make((Fit)f, true).i.Count / 3}")) + $"; {city.letterings.Count} signs"); w.Restart();
            var traffic = new Traffic(movers, root); Console.WriteLine($"traffic {w.ElapsedMilliseconds} ms");
            RenderSettings.skybox = Looks.Sky(); Shader.SetGlobalFloat("_Rooms", 1f);
            for (int k = 0; k < 720; k++) movers.Step(1f / 72f, new Vector3(0, 500, 0));
            var views = new Dictionary<string, (Vector3, Vector3)> {
                ["street"] = (new Vector3(4, 1.7f, 60), new Vector3(0, 6f, -60)), ["canyon"] = (new Vector3(0, 42, 150), new Vector3(0, 40, -100)),
                ["roof"] = (new Vector3(-60, 130, 200), new Vector3(20, 60, -100)), ["close"] = (new Vector3(-6.5f, 14, 20), new Vector3(-9, 14.5f, -10)),
                ["cars"] = (new Vector3(9.5f, 1.7f, 70), new Vector3(2, 0.8f, 52)), ["rail"] = (new Vector3(Movers.Rail.X + 14, 22, 60), new Vector3(Movers.Rail.X, 13, 20)) };
            // Any other spot: name:x/y/z:x/y/z. Beside a car: name:@Cab/right/up/ahead
            if (a.Length > 3) foreach (string q in a[3].Split(',')) if (q.Contains(":@"))
                {
                    string[] f = q.Substring(q.IndexOf('@') + 1).Split('/'); int best = -1; float near = 1e9f;
                    for (int i = 0; i < movers.kind.Count; i++) { Vector3 o = movers.Origin(i); float d = G.Len(o - new Vector3(0, 0, 40)); if (movers.kind[i].ToString() == f[0] && movers.lanes[movers.laneOf[i]].axis == 0 && d < near) { near = d; best = i; } }
                    Vector3 at = movers.Origin(best); float s = movers.lanes[movers.laneOf[best]].dir < 0f ? 1f : -1f;
                    views[q.Split(':')[0]] = (at + new Vector3(s * float.Parse(f[1]), float.Parse(f[2]), -s * float.Parse(f[3])), at + new Vector3(0, f.Length > 4 ? float.Parse(f[4]) : 0.7f, 0));
                }
                else if (q.Contains(':')) { string[] f = q.Split(':'); Vector3 P(string w3) { string[] e = w3.Split('/'); return new Vector3(float.Parse(e[0]), float.Parse(e[1]), float.Parse(e[2])); } views[f[0]] = (P(f[1]), P(f[2])); }
            foreach (string t in a.Length > 2 ? a[2].Split(',') : new[] { "dusk" })
            {
                Vector3 tr = new Vector3(Movers.Rail.X + Movers.Rail.TRACK, Movers.Rail.FLOOR, movers.rail.z[1]); views["train"] = (tr + new Vector3(9f, 3.5f, 14f), tr + new Vector3(0, 1.0f, -4f)); views["trainside"] = (tr + new Vector3(6f, 2.2f, 0.5f), tr + new Vector3(0, 1.8f, 0));
                w.Restart(); day.SetTime(t, true); Console.WriteLine($"{t} shadow map {w.ElapsedMilliseconds} ms");
                Shader.SetGlobalVector("_Clock", new Vector4(12f, 0, 0, 0));
                foreach (var v in views)
                {
                    if (a.Length > 3 && Array.Find(a[3].Split(','), q => q.Split(':')[0] == v.Key) == null) continue;
                    Look(v.Value.Item1, v.Value.Item2);
                    Graphics.Sent.Clear(); Sight.Again(); Sight.Look(v.Value.Item1); traffic.Draw(v.Value.Item1, G.Norm(v.Value.Item2 - v.Value.Item1)); fittings.Draw(v.Value.Item1, G.Norm(v.Value.Item2 - v.Value.Item1), true);
                    Frame.Dump(Path.Combine(dir, $"{t}_{v.Key}.json"), Cam);
                }
            }
        }

        /// A figure on a bare floor or a real wall, acted out by the real physics and drawn from outside.
        static void Body_(string dir, string[] a)
        {
            var city = new City(); var day = new Daylight(city); day.SetTime(a.Length > 2 ? a[2] : "day", true);
            RenderSettings.skybox = Looks.Sky(); Shader.SetGlobalFloat("_Rooms", 1f); Shader.SetGlobalFloat("_Sunlit", 1f); Shader.SetGlobalVector("_Clock", new Vector4(12f, 0, 0, 0));
            var root = new GameObject("World").transform; var kit = new MeshKit();
            var who = new Actor(root); who.body.firstPerson = false;
            var sw = new Swinger(city.world); var ctl = new[] { new Ctl(), new Ctl() }; var c = new Controls();
            CityMesh.Build(city, root);
            Vector3 roof = city.starts[2].pos; Console.WriteLine("stand at " + roof);
            float yaw = 0f; Vector3 look = new Vector3(0, 0, 0);
            Xform head = new Xform(Basis.Identity, new Vector3(0, 1.65f, 0));
            float time = 0f;
            void Go(float sec, Action<float> script)
            {
                for (float t = 0f; t < sec; t += 1f / 72f)
                {
                    time += 1f / 72f; script?.Invoke(t);
                    head = Desk.Head(look.x, yaw, 1.65f);
                    for (int i = 0; i < 2; i++) { Desk.Pose(ctl[i], i, 1f / 72f, time, sw, head, yaw, who, true); c.hands[i].pos = ctl[i].grip * who.hands[i].Side(HandView.PALM); c.hands[i].tip = ctl[i].grip * who.hands[i].Side(HandView.TIPS); }
                    c.head = head.o; c.look = new Basis(G.Up, yaw) * G.Forward;
                    sw.Step(1f / 72f, c); who.flip.Step(1f / 72f, sw); who.Update(1f / 72f, sw, head, ctl, false);
                }
            }
            void Shot(string name, Vector3 from, float up = 1.0f, float fov = 40f) { Look(sw.pos + new Vector3(0, up, 0) + from, sw.pos + new Vector3(0, up, 0), fov); Frame.Dump(Path.Combine(dir, name + ".json"), Cam); }
            void Reset(Vector3 at) { sw.Teleport(at); who.flip.Cancel(); who.body.Reset(); c.move = Vector3.zero; c.jump = false; ctl[0].seen = ctl[1].seen = false; yaw = 0f; look = Vector3.zero; }

            string which = a.Length > 3 ? a[3] : "stand,run,flip";
            if (which.Contains("head"))
            {
                Reset(new Vector3(0, 200, 0)); sw.grounded = true; who.Update(1f / 72f, sw, head, ctl, false);
                Vector3 h = sw.pos + new Vector3(0, 1.6f, 0);
                foreach (var v in new[] { ("a", new Vector3(0.35f, 0.05f, -0.75f)), ("b", new Vector3(0.85f, 0.0f, 0.05f)), ("c", new Vector3(-0.4f, 0.1f, 0.75f)), ("d", new Vector3(0.25f, -0.35f, -0.65f)) }) { Look(h + v.Item2, h, 32f); Frame.Dump(Path.Combine(dir, "head_" + v.Item1 + ".json"), Cam); }
            }
            if (which.Contains("hand"))
            {
                Reset(roof); Go(1f, null); Xform g = who.hands[1].at; Vector3 at = sw.pos + g.o; Vector3 B(float x, float y, float z) => at + g.b * new Vector3(x, y, z);
                foreach (var v in new[] { ("back", B(0.42f, 0.02f, -0.10f), B(0.02f, 0.06f, 0.01f)), ("palm", B(-0.38f, 0.0f, 0.12f), B(0.02f, 0.05f, 0.01f)), ("top", B(0.10f, 0.12f, -0.42f), B(0.02f, 0.08f, 0.01f)), ("arm", B(0.50f, 0.20f, 0.12f), B(0.04f, 0.17f, 0.01f)) }) { Look(v.Item2, v.Item3, 42f); Frame.Dump(Path.Combine(dir, "hand_" + v.Item1 + ".json"), Cam); }
            }
            if (which.Contains("stand"))
            {
                Reset(roof); Go(1f, null); Console.WriteLine($"pos {sw.pos} grounded {sw.grounded} floor {city.world.FloorBelow(sw.pos + G.Up)}"); foreach (City.Part q in city.parts) if (q.lo.x < sw.pos.x && q.hi.x > sw.pos.x && q.lo.z < sw.pos.z && q.hi.z > sw.pos.z) Console.WriteLine($"part {q.lo} {q.hi} {q.style}"); foreach (GameObject g in GameObject.All) if (g.name == "foot_l" || g.name == "shin_l" || g.name == "hips" || g.name == "Rig") Console.WriteLine($"{g.name} {g.transform.position}");
                Shot("stand_front", new Vector3(0.9f, 0.15f, -2.9f), 0.9f); Shot("stand_back", new Vector3(-0.9f, 0.3f, 2.9f), 0.9f); Shot("stand_side", new Vector3(3f, 0.1f, 0), 0.9f);
                Look(sw.pos + new Vector3(0.35f, 1.65f, -0.75f), sw.pos + new Vector3(0, 1.38f, 0), 50f); Frame.Dump(Path.Combine(dir, "stand_close.json"), Cam);
                who.body.firstPerson = true; look.x = -1.15f; Go(0.5f, null);
                Vector3 eye = sw.pos + head.o; Cam.transform.SetPositionAndRotation(U.Pos(eye), U.Rot(head.b)); Cam.fieldOfView = 90f; Frame.Dump(Path.Combine(dir, "stand_first.json"), Cam); who.body.firstPerson = false;
            }
            if (which.Contains("run"))
            {
                Reset(new Vector3(2, 0, 100)); Go(0.2f, null);
                look.x = 0f; float v = a.Length > 4 ? float.Parse(a[4]) : 1f;
                Go(1.2f, t => c.move = new Vector3(0, 0, -v));
                for (int k = 0; k < 8; k++) { Shot("run_" + k, new Vector3(3f, 0.1f, 0), 0.9f); Go(0.05f, null); }
            }
            if (which.Contains("flip"))
                foreach (FlipKind f in new[] { FlipKind.Front, FlipKind.Back, FlipKind.Left })
                {
                    Reset(new Vector3(0, 60, 100)); sw.vel = new Vector3(0, 6, -9); Go(0.5f, null); who.flip.Start(f, sw, 60f);
                    for (int k = 0; k < 8; k++) { Shot($"flip_{f}_{k}", f == FlipKind.Left ? new Vector3(0.8f, 0.2f, 3.6f) : new Vector3(3.7f, 0.2f, 0), 1.0f, 38f); Go(0.105f, null); }
                }
        }

        /// The whole game, played by a script: what somebody at a PC or in a headset would see.
        static void Game_(string dir, string[] a)
        {
            var root = new GameObject("Duskline").transform; var inp = new Inputs(); var g = new Game(root, Cam, inp) { keep = false };
            string which = a.Length > 2 ? a[2] : "home,swing,menu"; if (a.Length > 3) g.light.SetTime(a[3], true);
            Cam.fieldOfView = 78f; Cam.nearClipPlane = 0.04f; Cam.farClipPlane = 4500f;
            void Go(float sec, Action<float> each = null) { for (float t = 0; t < sec; t += 1f / 72f) { inp.mouse = Vector2.zero; Graphics.Sent.Clear(); each?.Invoke(t); g.Tick(1f / 72f); } }
            void Shot(string name) { Frame.Dump(Path.Combine(dir, name + ".json"), Cam); }
            Go(0.6f);
            if (which.Contains("home"))
            {
                Shot("home_1"); Go(0.5f, t => inp.mouse = new Vector2(-2.6f, 0)); Shot("home_2"); Go(0.5f, t => inp.mouse = new Vector2(-2.6f, 0)); Shot("home_3"); Go(0.5f, t => inp.mouse = new Vector2(-2.4f, -1.2f)); Shot("home_4");
            }
            if (which.Contains("menu")) { inp.menu = true; Go(0.02f); inp.menu = false; inp.rayFrom = Cam.transform.position; inp.rayDir = Cam.transform.rotation * new Vector3(0.22f, 0.05f, 1f); Go(0.3f); Shot("menu"); inp.menu = true; Go(0.02f); inp.menu = false; }
            if (which.Contains("swing") || which.Contains("outside"))
            {
                // The autopilot's hands on the mouse: look where it looks, press what it presses.
                g.auto = true; Go(1f); if (which.Contains("outside")) g.outside = true;
                int n = a.Length > 4 ? int.Parse(a[4]) : 8; for (int k = 0; k < n; k++) { Go(0.55f); g.hud.sheet.Show(true); g.map.sheet.Show(true); g.hud.Put(G.Len(g.player.vel), g.run, "", 60f, 0); g.map.Draw(U.Pos(Cam.transform.position), U.Pos(Cam.transform.forward) - G.Up * Cam.transform.forward.y, g.run, g.city, new System.Collections.Generic.List<Friend>(), g.fight.foes); Shot((g.outside ? "out_" : "swing_") + k); }
            }
        }

        /// The apartment from fixed spots: x, height above the floor, z, then the same for what to look at.
        static void Room_(string dir, string[] a)
        {
            var root = new GameObject("Duskline").transform; var g = new Game(root, Cam, new Inputs()) { keep = false };
            g.light.SetTime(a.Length > 2 ? a[2] : "dusk", true); Cam.fieldOfView = 70f; Cam.nearClipPlane = 0.04f; Cam.farClipPlane = 4500f;
            for (int k = 0; k < 40; k++) { Graphics.Sent.Clear(); g.Tick(1f / 72f); }
            int n = 0;
            foreach (float[] q in new[] { new[] { 21.6f, 1.65f, 428.6f, 14.5f, 1.1f, 430.6f }, new[] { 18.6f, 1.6f, 427.2f, 22.6f, 0.9f, 433f }, new[] { 17.6f, 1.6f, 429f, 25f, 0.8f, 427.2f }, new[] { 20.5f, 1.6f, 430.6f, 15f, 1.0f, 425.6f }, new[] { 18.2f, 1.5f, 430f, 13.4f, 1.3f, 433f }, new[] { 10.2f, 1.6f, 427.6f, 20f, 1.0f, 431f } })
            {
                Vector3 e = new Vector3(q[0], q[1] + City.FLOOR, q[2]), t = new Vector3(q[3], q[4] + City.FLOOR, q[5]);
                Cam.transform.position = U.Pos(e); { Vector3 z = G.Norm(e - t), x = G.Norm(G.Cross(G.Up, z)); Cam.transform.rotation = U.Rot(new Basis { x = x, y = G.Cross(z, x), z = z }); } Shader.SetGlobalVector("_WorldSpaceCameraPos", U.Pos(e));
                Frame.Dump(Path.Combine(dir, "room_" + n++ + ".json"), Cam);
            }
        }
    }
}
