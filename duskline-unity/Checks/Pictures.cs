// Still pictures from the game's own drawing code: dotnet run -c Release -- city <folder>, then picture.py <folder>
using System;
using System.Collections.Generic;
using System.IO;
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
        }

        static void City_(string dir, string[] a)
        {
            var city = new City(); var movers = city.world.movers;
            var root = new GameObject("City").transform;
            var w = System.Diagnostics.Stopwatch.StartNew();
            CityMesh.Build(city, root); Console.WriteLine($"city meshes {w.ElapsedMilliseconds} ms"); w.Restart();
            var day = new Daylight(city); Console.WriteLine($"height and sky maps {w.ElapsedMilliseconds} ms"); w.Restart();
            var traffic = new Traffic(movers, root); Console.WriteLine($"traffic {w.ElapsedMilliseconds} ms");
            RenderSettings.skybox = Looks.Make("Sky"); Shader.SetGlobalFloat("_Rooms", 1f);
            for (int k = 0; k < 720; k++) movers.Step(1f / 72f, new Vector3(0, 500, 0));
            var views = new Dictionary<string, (Vector3, Vector3)> {
                ["street"] = (new Vector3(4, 1.7f, 60), new Vector3(0, 6f, -60)), ["canyon"] = (new Vector3(0, 42, 150), new Vector3(0, 40, -100)),
                ["roof"] = (new Vector3(-60, 130, 200), new Vector3(20, 60, -100)), ["close"] = (new Vector3(-6.5f, 14, 20), new Vector3(-9, 14.5f, -10)),
                ["cars"] = (new Vector3(9.5f, 1.7f, 70), new Vector3(2, 0.8f, 52)), ["rail"] = (new Vector3(Movers.Rail.X + 14, 22, 60), new Vector3(Movers.Rail.X, 13, 20)) };
            foreach (string t in a.Length > 2 ? a[2].Split(',') : new[] { "dusk" })
            {
                Vector3 tr = new Vector3(Movers.Rail.X + Movers.Rail.TRACK, Movers.Rail.FLOOR, movers.rail.z[1]); views["train"] = (tr + new Vector3(9f, 3.5f, 14f), tr + new Vector3(0, 1.0f, -4f)); views["trainside"] = (tr + new Vector3(6f, 2.2f, 0.5f), tr + new Vector3(0, 1.8f, 0));
                w.Restart(); day.SetTime(t, true); Console.WriteLine($"{t} shadow map {w.ElapsedMilliseconds} ms");
                Shader.SetGlobalVector("_Clock", new Vector4(12f, 0, 0, 0));
                foreach (var v in views)
                {
                    if (a.Length > 3 && Array.IndexOf(a[3].Split(','), v.Key) < 0) continue;
                    Look(v.Value.Item1, v.Value.Item2);
                    Graphics.Sent.Clear(); CityMesh.Thin(v.Value.Item1); traffic.Draw(v.Value.Item1, G.Norm(v.Value.Item2 - v.Value.Item1));
                    Frame.Dump(Path.Combine(dir, $"{t}_{v.Key}.json"), Cam);
                }
            }
        }

        /// A figure on a bare floor or a real wall, acted out by the real physics and drawn from outside.
        static void Body_(string dir, string[] a)
        {
            var city = new City(); var day = new Daylight(city); day.SetTime(a.Length > 2 ? a[2] : "day", true);
            RenderSettings.skybox = Looks.Make("Sky"); Shader.SetGlobalFloat("_Rooms", 1f); Shader.SetGlobalFloat("_Sunlit", 1f); Shader.SetGlobalVector("_Clock", new Vector4(12f, 0, 0, 0));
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
                int n = a.Length > 4 ? int.Parse(a[4]) : 8; for (int k = 0; k < n; k++) { Go(0.55f); g.hud.sheet.Show(true); g.map.sheet.Show(true); g.hud.Put(G.Len(g.player.vel), g.run, "", false, 60f, 0); g.map.Draw(U.Pos(Cam.transform.position), U.Pos(Cam.transform.forward) - G.Up * Cam.transform.forward.y, g.run, g.city); Shot((g.outside ? "out_" : "swing_") + k); }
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
