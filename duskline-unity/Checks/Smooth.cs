// How smoothly your own body and your view move, for movements people really make: dotnet run -c Release -- smooth
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Duskline;
using UnityEngine;

namespace DusklineChecks
{
    public static class Smooth
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        /// 0 to 1 the way an arm or a head moves: slow, fast, slow.
        static float Ease(float t) { t = Math.Clamp(t, 0, 1); return t * t * t * (10 + t * (6 * t - 15)); }
        /// There and back: out over one time, held, back over another.
        static float Out(float t, float go, float stay, float back) => t <= 0 ? 0 : t < go + stay ? Ease(t / go) : 1 - Ease((t - go - stay) / back);

        class Track { public string name; public Func<Vector3> at; public readonly List<Vector3> was = new List<Vector3>(); }
        static IEnumerable<Transform> Under(Transform t) { yield return t; foreach (Transform k in t.kids) foreach (Transform q in Under(k)) yield return q; }

        /// One movement, and how far each part of you leaves the smooth path between two frames ("kink", cm) and its top speed (m/s). Your body is measured from the rig, your view in the city.
        public static List<(string name, float kink, float at, float speed)> Film(Someone p, float sec, Action<float> each, out int steps)
        {
            var body = p.g.who.body; Transform[] all = Under(body.root).ToArray(); var tracks = new List<Track>(); int down = 0; float hz = p.hz;
            foreach (var (bone, name) in new[] { ("hips", "hips"), ("chest", "chest"), ("arm_l", "shoulder_l"), ("arm_r", "shoulder_r"), ("shin_l", "knee_l"), ("shin_r", "knee_r"), ("foot_l", "foot_l"), ("foot_r", "foot_r") }) { Transform t = all.FirstOrDefault(q => q.gameObject.name == bone) ?? throw new Exception(bone + " is not one of " + string.Join(" ", all.Select(q => q.gameObject.name))); tracks.Add(new Track { name = name, at = () => t.localPosition }); }
            for (int k = 0; k < 2; k++) { int i = k; tracks.Add(new Track { name = i == 0 ? "elbow_l" : "elbow_r", at = () => p.g.who.hands[i].SleeveEnd }); tracks.Add(new Track { name = i == 0 ? "own_l" : "own_r", at = () => p.hand[i] }); }
            tracks.Add(new Track { name = "view", at = () => p.g.player.pos + G.Up * p.g.who.body.rise });
            p.Go(sec, t => { each?.Invoke(t); foreach (Track q in tracks) q.was.Add(q.at()); if (body.stepped > 0) down++; });
            steps = down; var res = new List<(string, float, float, float)>();
            foreach (Track q in tracks)
            {
                float kink = 0, at = 0, top = 0; for (int n = 2; n < q.was.Count - 1; n++) { float d = G.Dist(q.was[n], (q.was[n - 1] + q.was[n + 1]) * 0.5f) * 100; if (d > kink) { kink = d; at = n / hz; } top = MathF.Max(top, G.Dist(q.was[n], q.was[n - 1]) * hz); }
                res.Add((q.name, kink, at, top));
            }
            return res;
        }

        public static void Run(Action<bool, string, string> Ok)
        {
            Resources.Root = Path.Combine(AppContext.BaseDirectory, "../../../../Assets/Duskline/Resources");
            var cam = new GameObject("Camera").AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 4500f; Pictures.Cam = cam;
            var p = new Someone(cam); Game g = p.g; Vector3 roof = g.city.starts[2].pos; SolidWorld w0 = g.city.world;
            Quaternion Turn(float deg, float tip = 0) => Quaternion.Euler(tip, deg, 0);
            Vector3 H0 = V(0, 1.65f, 0), L0 = Someone.Ready(0), R0 = Someone.Ready(1), GL = V(-0.16f, 1.42f, 0.32f), GR = V(0.18f, 1.40f, 0.28f), eyes = V(0, 0.08f, 0.09f);
            // most: how far off the smooth path, in cm, your view, your arms and your legs may be between two frames. Before this was watched, looking round threw your knees 4 cm, a punch your elbow 5 and a run your feet 10.
            void All(string name, Vector3 at, float sec, Action<float> each, Vector3 vel = default, float view = 0.6f, float arm = 1.5f, float leg = 1.6f, bool kerb = false, float trunk = 1f, Func<bool> did = null)
            {
                // Nobody's arm is longer than this, and a controller leans back in the fist.
                Action<float> move = each; p.tilt = 65; each = t => { move?.Invoke(t); for (int k = 0; k < 2; k++) { Vector3 sh = p.head + V(k == 0 ? -0.18f : 0.18f, -0.23f, -0.03f); p.hand[k] = sh + G.Limit(p.hand[k] - sh, 0.62f); } }; float b = 0, own = 0; string mid = ""; bool done = did == null;
                float v = 0, a = 0, l = 0; string worst = "";
                foreach (float hz in new[] { 72f, 90f })
                {
                    List<(string name, float kink, float at, float speed)> r; int steps, tries = 0; bool car; do { p.hz = hz; p.Start(at, vel); each(0); if (vel == Vector3.zero) p.Go(0.6f); car = false; r = Film(p, sec, t => { each(t); car |= g.city.world.movers.lo.Count > 0; done |= did != null && did(); }, out steps); p.Go(0.37f); } while (car && kerb && ++tries < 25); var eye = r.First(q => q.name == "view");
                    Console.WriteLine($"note  smooth {name}, {hz} Hz: view {eye.kink:0.0} cm at {eye.at:0.00} s; " + string.Join(", ", r.Where(q => q.name != "view" && !q.name.StartsWith("own")).OrderByDescending(q => q.kink).Take(6).Select(q => $"{q.name} {q.kink:0.0} cm at {q.at:0.00} s, {q.speed:0.0} m/s")) + $"; footsteps {steps}");
                    v = MathF.Max(v, eye.kink); foreach (var q in r) if (q.name.StartsWith("elbow") || q.name.StartsWith("shoulder")) { if (q.kink > a) { a = q.kink; mid = $"{q.name} at {q.at:0.00} s, {hz} Hz"; } } else if (q.name.StartsWith("own")) own = MathF.Max(own, q.kink); else if (q.name == "hips" || q.name == "chest") b = MathF.Max(b, q.kink); else if ((q.name.StartsWith("knee") || q.name.StartsWith("foot")) && q.kink > l) { l = q.kink; worst = $"{q.name} at {q.at:0.00} s, {hz} Hz"; }
                }
                p.tilt = 0; Ok(!g.Paused && done && v <= view && a <= MathF.Max(arm, own * 1.5f) && l <= leg && b <= trunk, $"smooth: {name}", $"{(g.Paused ? "PAUSED, nothing was checked; " : done ? "" : "IT NEVER HAPPENED; ")}view {v:0.0} cm, arms {a:0.0} ({mid}, your own hand {own:0.0}), trunk {b:0.0}, legs {l:0.0} ({worst})");
            }
            {   // Caught inside a car or a truck: once this threw you back and forth by a metre every frame, and down through the road.
                int caught = 0, fine = 0; var bad = new List<string>(); Movers m = g.city.world.movers; for (int n = 0; n < 60 && caught < 12; n++)
                {
                    p.Start(V(n % 2 == 0 ? 2 : -2, 0, 100 - n % 9 * 60), V(0, 0, 0)); p.Go(4); int a = Enumerable.Range(0, m.lo.Count).Where(i => m.vel[i].magnitude < 0.1f && m.lo[i].y < 1).DefaultIfEmpty(-1).First(); if (a < 0) continue;
                    var parts = Enumerable.Range(0, m.lo.Count).Where(i => m.key[i] == m.key[a]).ToArray(); Vector3 lo = V(parts.Min(i => m.lo[i].x), 0, parts.Min(i => m.lo[i].z)), hi = V(parts.Max(i => m.hi[i].x), 0, parts.Max(i => m.hi[i].z)), at = Vector3.Lerp(lo, hi, 0.2f + 0.15f * (n % 5)); at.y = -0.13f; caught++;
                    g.player.Teleport(at); Vector3 was = at, last = V(0, 0, 0); int back = 0; float low = 9; p.Go(1.5f, t => { Vector3 d = g.player.pos - was; if (G.Len(d) > 0.05f && G.Dot(d, last) < -0.003f) back++; last = d; was = g.player.pos; low = MathF.Min(low, was.y); });
                    if (back <= 1 && low > -0.3f) fine++; else bad.Add($"{m.kind[m.key[a]]} at {at}: back and forth {back} times, lowest {low:0.0}");
                }
                Ok(caught >= 8 && fine == caught, "caught inside a car or a truck you get out at once, never back and forth and never through the road", $"{fine} of {caught}; {string.Join("; ", bad)}");
            }
            {   // Hit a man while he walks in and he keeps his feet, as a man who stands does. Once he tripped over his own walk, and nobody noticed because every man in these checks stood still. And nothing in him jumps when time goes on after the hit.
                int fell = 0, landed = 0, all = 0; float jump = 0; string who = ""; foreach (float hz in new[] { 72f, 120f }) foreach (float speed in new[] { 4f, 6f, 9f }) for (uint seed = 1; seed <= 8; seed++)
                {
                    var b = new Boxer(false, seed) { hz = hz }; b.f.pure = b.f.wits = true; b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -1.9f), MathF.PI); e.cool = 0.1f; b.arm[0] = V(-0.2f, 1.4f, 0); b.arm[1] = V(0.2f, 1.4f, 0); for (int n = 0; n < 400 && (n < 20 || G.Flat(e.pos - b.p.pos) > 1.15f); n++) b.Go(1 / hz, _ => b.f.focus = 100);
                    Vector3 to = e.body.p[Flesh.HEAD] - b.p.pos, rest = b.arm[1]; to += G.Norm(to - rest) * 0.2f; float had = e.health; bool down = false; all++; Vector3 trunk = e.body.Middle; bool there = false;
                    b.Go(1.2f, t => { there |= G.Dist(b.arm[1], to) < 0.01f; b.arm[1] = Vector3.MoveTowards(b.arm[1], there ? rest : to, (there ? 3f : speed) / hz); down |= !e.Up; Vector3 mid = e.body.Middle; float d = G.Dist(mid, trunk) * 100; if (d > jump) { jump = d; who = $"at {t:0.00} s, {speed} m/s, {hz} Hz"; } trunk = mid; });
                    if (e.health < had) landed++; if (down) fell++;
                }
                Ok(landed == all && fell <= all / 12 && jump < 9, "hit a man who walks at you: he stays on his feet, and nothing in him jumps when time goes on", $"{landed} landed, {fell} fell, of {all}; {jump:0.0} cm in one frame at most ({who})");
            }
            {   // The hands are read once more just before the picture is drawn: they go exactly as far as yours went, however often that happens, the game does not notice, and a web stays on the wrist.
                p.hz = 72; p.Start(roof, V(0, 0, 0)); p.Go(0.5f); HandView h = g.who.hands[1]; Quaternion q = Pictures.Facing(p.aim[1]); Vector3 At() => h.root.localPosition; Vector3 a = At(), e0 = h.SleeveEnd, by = V(0.05f, 0.03f, 0.04f), me = g.player.pos; g.LateHand(1, p.hand[1], q); float still = G.Dist(At(), a); g.LateHand(1, p.hand[1] + by, q); Vector3 one = At() - a; g.LateHand(1, p.hand[1] + by, q); float again = G.Dist(At() - a, one), sleeve = G.Dist(h.SleeveEnd, e0); p.Go(1 / 72f); float back = G.Dist(At(), a);
                Ok(still < 1e-4f && G.Dist(one, by) < 1e-3f && again < 1e-4f && sleeve > 0.01f && sleeve < 0.12f && back < 2e-3f && G.Dist(me, g.player.pos) < 1e-3f, "hands drawn where they are now: they move as far as yours, once, the sleeve with them, and only in the picture", $"still {still * 100:0.00} cm, moved {one * 100}, again {again * 100:0.00}, elbow {sleeve * 100:0.0} along, next frame {back * 100:0.00}");
            }
            All("stand still", roof, 1.5f, null);
            All("look left and right", roof, 2.4f, t => { p.gaze = Turn(70 * (Out(t, 0.35f, 0.3f, 0.35f) - Out(t - 1.1f, 0.35f, 0.3f, 0.35f))); p.head = H0 + p.gaze * eyes - eyes; });
            All("turn all the way round", roof, 2.5f, t => { float a = 180 * Ease(t / 1.4f); p.gaze = Turn(a); p.head = H0 + p.gaze * eyes - eyes; p.hand[0] = Turn(a) * L0; p.hand[1] = Turn(a) * R0; });
            All("look down", roof, 1.6f, t => { p.gaze = Turn(0, 65 * Out(t, 0.4f, 0.4f, 0.4f)); p.head = H0 + p.gaze * eyes - eyes; });
            All("dodge to the side", roof, 1.6f, t => { float k = Out(t, 0.22f, 0.15f, 0.3f) - Out(t - 0.8f, 0.22f, 0.15f, 0.3f); p.head = H0 + V(0.34f * k, -0.10f * MathF.Abs(k), 0); p.hand[0] = GL + V(0.3f * k, 0, 0); p.hand[1] = GR + V(0.3f * k, 0, 0); });
            All("duck", roof, 1.6f, t => { float k = Out(t, 0.25f, 0.3f, 0.35f); p.head = H0 + V(0, -0.55f * k, 0.12f * k); p.hand[0] = GL + V(0, -0.5f * k, 0.1f * k); p.hand[1] = GR + V(0, -0.5f * k, 0.1f * k); });
            All("one two punches", roof, 1.6f, t => { float a = t % 0.8f, l = Out(a, 0.14f, 0.02f, 0.22f), r = Out(a - 0.35f, 0.14f, 0.02f, 0.22f); p.hand[0] = Vector3.Lerp(GL, V(0, 1.45f, 0.68f), l); p.hand[1] = Vector3.Lerp(GR, V(0, 1.45f, 0.72f), r); p.gaze = Turn(12 * (l - r)); p.head = H0 + V(0, -0.03f, 0.06f) * MathF.Max(l, r); });
            All("reach up and round", roof, 2.4f, t => { float a = t / 2.4f * MathF.Tau; p.hand[1] = V(0.22f + 0.50f * MathF.Sin(a), 1.35f - 0.55f * MathF.Cos(a), 0.22f + 0.15f * MathF.Cos(a)); p.hand[0] = V(-0.22f, 0.95f, 0.05f); });
            All("across the chest and behind", roof, 2.4f, t => { float k = Out(t, 0.4f, 0.1f, 0.4f), b = Out(t - 1.1f, 0.4f, 0.1f, 0.4f); p.hand[1] = Vector3.Lerp(Vector3.Lerp(R0, V(-0.32f, 1.45f, 0.22f), k), V(0.42f, 1.25f, -0.38f), b); });
            var box = g.city.pavements.OrderBy(b => MathF.Abs(b.lo.x - 8) + MathF.Abs((b.lo.z + b.hi.z) / 2 - 100)).First(); SolidWorld w = w0;
            bool Free(float x0, float x1, float z0, float z1) { for (int i = 0; i < w.lo.Count; i++) if (w.hi[i].y > 0.4f && w.lo[i].y < 2 && w.hi[i].x > x0 && w.lo[i].x < x1 && w.hi[i].z > z0 && w.lo[i].z < z1) return false; return true; }          // no lamp posts on the way
            Vector3 walk = Enumerable.Range(0, 400).Select(n => V(box.lo.x + 0.8f + n % 8 * 0.4f, 0, box.hi.z - 3 - n / 8)).First(q => Free(q.x - 0.5f, q.x + 0.5f, q.z - 14, q.z + 1.5f));
            All("start, run, stop", walk, 2.4f, t => p.left = V(0, t > 0.2f && t < 1.5f ? 1 : 0, 0), leg: 4.5f);
            All("run, then back", walk, 2.0f, t => p.left = V(0, t < 0.2f ? 0 : t < 1.2f ? 1 : -1, 0), leg: 6);
            All("walk slowly", walk, 2.4f, t => p.left = V(0, t > 0.2f && t < 1.8f ? 0.3f : 0, 0), leg: 3);
            All("jump on the spot", walk, 2.0f, t => p.a = t > 0.2f && t < 0.3f, view: 6, leg: 6);          // you take off at full speed, and stop when you land: that is what they are
            All("land from 12 m, running", walk + V(0, 12, 0), 2.4f, null, V(0, 0, -7), view: 12, leg: 5, trunk: 1.5f);
            float clear = Enumerable.Range(0, 80).Select(n => box.lo.z + 5 + n).First(z => Free(box.lo.x - 3, box.lo.x + 3, z - 0.6f, z + 0.6f));
            All("up a kerb", V(box.lo.x - 2.5f, 0, clear), 1f, t => p.left = V(t > 0 ? 0.6f : 0, 0, 0), view: 1.5f, leg: 4.5f, kerb: true); All("down a kerb", V(box.lo.x + 2f, box.hi.y, clear), 1f, t => p.left = V(t > 0 ? -0.6f : 0, 0, 0), view: 1.5f, leg: 4.5f, kerb: true);
            {   // In the air and on walls, where most of the game is played. The road between two flat fronts, as in the headset checks.
                float wall = 0, z = 0; for (float at = 440; at > -300 && wall == 0; at -= 2) { if (!w0.Raycast(V(0, 46, at), V(1, 0, 0), 30)) continue; float d = w0.hitT; bool flat = true; for (int k2 = -4; k2 <= 16 && flat; k2++) for (int y = 14; y <= 46; y += 8) flat &= w0.Raycast(V(0, y, at - k2 * 2), V(1, 0, 0), 30) && MathF.Abs(w0.hitT - d) < 0.01f; if (flat && w0.Raycast(V(0, 80, at - 30), V(1, 0, 0), 30)) { wall = d; z = at; } }
                var goal = new[] { V(0, 0, 1), V(0, 0, 1) }; void Turn1(int k) { p.aim[k] = (p.aim[k] + (goal[k] - p.aim[k]) * (1 - MathF.Exp(-14 / p.hz))).normalized; } void Aim(int k, Vector3 at) { Vector3 had = p.aim[k]; p.Point(k, at); goal[k] = p.aim[k]; p.aim[k] = had; } Vector3 S1(int k) => p.head + V(k == 0 ? -0.18f : 0.18f, -0.23f, -0.03f); Swinger me = g.player; Vector3 Up(int k) => S1(k) + p.aim[k] * 0.60f;
                // One web, the arm out along it, let go at the end, and the other hand takes the next one.
                All("swing from web to web", V(0, 50, z), 3f, t => { int k = t < 1.4f ? 1 : 0; float s = t < 1.4f ? t : t - 1.5f; if (s < 0.3f && s >= 0) Aim(k, V(k == 1 ? wall : -wall, g.player.pos.y + 22, g.player.pos.z - 24)); Turn1(k); p.trigger[k] = s > 0.3f && s < 1.3f; for (int i = 0; i < 2; i++) p.hand[i] = Vector3.MoveTowards(p.hand[i], i == k && s < 1.3f ? Up(i) : Someone.Ready(i), 2.6f / p.hz); }, V(0, 0, -10), view: 2.5f, leg: 3, did: () => me.lines[1].state == LineState.Attached);
                All("pull hard on a web", V(0, 50, z), 1.6f, t => { if (t < 0.3f) Aim(1, V(wall, 70, z - 30)); Turn1(1); p.trigger[1] = t > 0.3f; p.hand[1] = Vector3.MoveTowards(p.hand[1], t > 0.7f && t < 1f ? V(0.25f, 1.0f, 0.05f) : Up(1), 4f / p.hz); }, V(0, 0, -10), view: 2.5f, leg: 3, did: () => me.lines[1].state == LineState.Attached);
                All("run along a wall", V(wall - 1.2f, 30, z + 4), 1.4f, t => p.left = V(0, 1, 0), V(3, 2, -11), view: 3, leg: 8,          // the moment your feet reach the wall at 40 km/h; running on it is under 5
                    did: () => me.wallRun != Vector3.zero);
                All("climb hand over hand", V(wall - 0.55f, 20, z - 10), 2.4f, t => { if (t == 0) g.yaw = -MathF.PI / 2; float a = t % 1.2f; for (int k = 0; k < 2; k++) { float s = (a + (k == 0 ? 0.6f : 0)) % 1.2f; bool hold = s < 0.7f; p.grip[k] = hold; float y = hold ? 1.75f - 0.45f * Ease(s / 0.7f) : 1.30f + 0.45f * Ease((s - 0.7f) / 0.5f); p.hand[k] = V(k == 0 ? -0.2f : 0.2f, y, hold ? 0.52f : 0.52f - 0.10f * MathF.Sin(MathF.PI * Ease((s - 0.7f) / 0.5f))); } }, V(0, 0, 0.01f), view: 3, leg: 3, did: () => me.grabbing[0] || me.grabbing[1]);
            }
            {   // The punch lunge, in the fight as you play it: from the menu, headset on, one man in front of you and one punch.
                Fight fi = g.fight; void Pick(string label) { p.Go(0.1f); g.menu.items.First(q => q.label == label).act(); } p.hz = 72; p.Start(roof, V(0, 0, 0)); p.left = Vector2.zero; g.OpenMenu(); Pick("Fights"); Pick("Rooftop Rumble"); p.Go(1.5f); g.bout.wave = g.bout.plan.waves.Length - 1; Vector3 middle = g.player.pos;          // the last wave: with only one of them up the next ones would walk in on it
                bool Room(Vector3 a, float far) { for (float d = 0; d <= far + 1.5f; d += 0.5f) if (MathF.Abs(w0.FloorBelow(a + V(0, 1, -d)) - a.y) > 0.05f) return false; return !w0.Raycast(a + V(0, 1, 0), V(0, 0, -1), far + 1.5f); }
                foreach (float far in new[] { 1.8f, 3f, 5f, 8f }) foreach (bool walks in new[] { false, true })
                {
                    int went = 0, hits = 0, up = 0, tries = 0; float late = 0, worst = 0, back = 0; string why = ""; Fight.trace = s => why = s; foreach (float hz in new[] { 72f, 90f }) for (int k = 0; k < 2; k++)
                    {
                        Vector3 at = Enumerable.Range(0, 400).Select(n => middle + V(n % 20 - 10, 0, 10 - n / 20)).First(q => Room(q, far + (walks ? 1 : 0))); at.y = w0.FloorBelow(at + G.Up); fi.Clear(); p.hz = hz; p.Start(at, V(0, 0, 0)); Vector3 rest = V(k == 0 ? -0.18f : 0.18f, 1.36f, 0.22f), hit = V(k == 0 ? -0.04f : 0.04f, 1.50f, 0.72f); p.hand[0] = V(-0.18f, 1.36f, 0.22f); p.hand[1] = V(0.18f, 1.36f, 0.22f); p.Go(0.5f);
                        Foe e = fi.Add(FoeKind.Runner, at + V(0, 0, -far - (walks ? 0.8f : 0)), MathF.PI); e.still = !walks; e.cool = walks ? 0.3f : 99; e.health = 100; for (int n = 0; n < 200 && (n < 12 || walks && G.Flat(e.pos - g.player.pos) > far); n++) p.Go(1 / hz);
                        tries++; float start = -1, landed = -1, moved = 0; int hurt = 0; float had = e.health; Vector3 was = g.player.pos, was2 = was; bool stood = true; p.grip[k] = p.trigger[k] = true;
                        p.Go(1.2f, t => { p.hand[k] = t < 0.25f ? Vector3.MoveTowards(p.hand[k], hit, 5.5f / hz) : Vector3.MoveTowards(p.hand[k], rest, 2.5f / hz); if (t > 0.3f) p.grip[k] = p.trigger[k] = false; Vector3 at2 = g.player.pos; float step = G.Dist(at2, was); if (start < 0 && step > 0.03f) start = t; if (e.health < had - 0.5f) { hurt++; had = e.health; if (landed < 0) landed = t; } worst = MathF.Max(worst, step * 100); if (G.Dot(at2 - was, was - was2) < -1e-4f) back++; was2 = was; was = at2; stood &= e.Up; moved = MathF.Max(moved, G.Flat(at2 - at)); });
                        if (start >= 0 && moved > far - 1.3f) went++; if (hurt == 1) hits++; if (stood) up++; if (landed >= 0 && start >= 0) late = MathF.Max(late, landed - start);
                    }
                    Fight.trace = null; Ok(went == tries && hits == tries && up == tries && back == 0 && late < 0.25f, $"in the real Rooftop Rumble: one punch at a man {far} m away{(walks ? " who walks at you" : "")} takes you there, hits once, and he stays up", $"{went} went, {hits} hit once, {up} stayed up, of {tries}; {late * 1000:0} ms from the first step to the hit, at most {worst:0} cm in one frame; {why}");
                }
            }
        }
    }
}
