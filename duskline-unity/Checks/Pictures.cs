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
                w.Restart(); day.SetTime(t, true); Console.WriteLine($"{t} shadow map {w.ElapsedMilliseconds} ms");
                Shader.SetGlobalVector("_Clock", new Vector4(12f, 0, 0, 0));
                foreach (var v in views)
                {
                    if (a.Length > 3 && Array.IndexOf(a[3].Split(','), v.Key) < 0) continue;
                    Look(v.Value.Item1, v.Value.Item2);
                    Graphics.Sent.Clear(); traffic.Draw(v.Value.Item1, G.Norm(v.Value.Item2 - v.Value.Item1));
                    Frame.Dump(Path.Combine(dir, $"{t}_{v.Key}.json"), Cam);
                }
            }
        }
    }
}
