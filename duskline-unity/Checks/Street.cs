// What goes on in the city while you swing about: dotnet run -c Release -- crimes
using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Duskline;
using UnityEngine;

namespace DusklineChecks
{
    public static class Street
    {
        static object Get(Game g, string s) => typeof(Game).GetField(s, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(g);
        static void Set(Game g, string s, object v) => typeof(Game).GetField(s, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(g, v);

        public static void Run(Action<bool, string, string> Ok)
        {
            Resources.Root = System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../Assets/Duskline/Resources"); var cam = new GameObject("Camera").AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 4500f; Pictures.Cam = cam;
            var p = new Someone(cam); Game g = p.g; Set(g, "_lobby", false); City c = g.city;
            {
                int found = 0, all = 0; double most = 0, sum = 0; float near = 999, far = 0; var names = new System.Collections.Generic.HashSet<string>(); int parks = 0;
                for (int k = 0; k < 120; k++) { City.Part q = c.parts[k * 97 % c.parts.Count]; Vector3 you = new Vector3(q.lo.x, 40, q.lo.z); all++; var w = Stopwatch.StartNew(); Bout b = Bout.Near(c, g.fight, you, k * 13 + 1, k % 10); double ms = w.Elapsed.TotalMilliseconds; most = Math.Max(most, ms); sum += ms; if (b == null) continue; found++; names.Add(b.plan.name); if (b.plan.place == Bout.Place.Park) parks++; float d = G.Dist(b.mid, you); near = MathF.Min(near, d); far = MathF.Max(far, d); }
                Ok(found > all * 0.2f && near > 70 && far < 270 && names.Count >= 8 && parks > 3, "crimes turn up on roofs and in the park, all kinds, a short swing away", $"{found} of {all} looks, {near:0} to {far:0} m, {names.Count} kinds, {parks} in the park; {sum / all:0.0} ms a look, at most {most:0.0}");
            }
            Bout Next(float wait = 30) { Set(g, "_crimeT", 0f); for (int k = 0; k < wait * 4 && g.crime == null; k++) p.Go(0.25f); return g.crime; }
            {
                p.Start(c.starts[0].pos, Vector3.zero); Bout b = Next(); bool mark = b != null && g.bout == null && g.fight.foes.Count == 0; if (b == null) { Ok(false, "a crime turns up", "none in 30 s"); return; }
                p.Start(b.start.pos + G.Up * 0.05f, Vector3.zero); p.Go(0.05f); int came = g.fight.Left, busy = g.fight.foes.Count(f => f.mood == Mood.Stand); bool on = g.bout == b, wits = g.fight.wits;
                Foe one = g.fight.foes[0]; p.Start(one.pos + G.Norm(new Vector3(b.mid.x - one.pos.x, 0, b.mid.z - one.pos.z)) * 3 + G.Up * 0.05f, Vector3.zero); p.Go(1.5f); int fighting = g.fight.foes.Count(f => f.mood != Mood.Stand); int waves = 0;
                var him = new Fighter(p); while (g.bout != null && waves++ < 40) { him.Fight(3); g.fight.focus = 100; }
                bool won = g.bout == null && g.crime == null && (int)Get(g, "_stopped") > 0, lie = g.fight.foes.Count > 0; p.Start(c.starts[0].pos, Vector3.zero); p.Go(0.3f);
                Ok(mark && on && wits && came == b.plan.waves[0].Length && busy > 0 && fighting > 0 && won && lie && (g.fight.foes.Count == 0 || G.Dist(c.starts[0].pos, b.mid) < 60), "a mark on the map, they are there when you come, and stopping them counts", $"{b.plan.name}: mark {mark}, {came} there ({busy} busy, then {fighting} on you), won {won} in {waves * 3} s, lying there {lie}");
            }
            {
                Bout b = Next(); p.Start(b.start.pos + G.Up * 0.05f, Vector3.zero); p.Go(0.5f); bool on = g.bout == b; Vector3 off = c.starts.OrderByDescending(s => G.Dist(s.pos, b.mid)).First().pos; p.Start(off, Vector3.zero); p.Go(0.2f); bool gone = g.bout == null && g.fight.foes.Count == 0;
                b = Next(); typeof(Game).GetMethod("StartRoute", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(g, new object[] { Routes.All[0] }); p.Go(1.5f); bool quiet = g.crime == null && g.bout == null; Set(g, "_crimeT", 0f); p.Go(2); quiet &= g.crime == null;
                Ok(on && gone && b != null && quiet, "swing off and they get away; nothing in the middle of a race", $"on {on}, gone {gone}, quiet {quiet}");
            }
            {
                // A web on a car that drives off: it takes you with it.
                g.crimes = false; Movers m = c.world.movers; int towed = 0, all = 0; string how = "";
                for (int k = 0; k < 400 && all < 6; k++)
                {
                    Vector3 o = m.Origin(k); if (G.Len(m.Velocity(k)) < 7 || MathF.Abs(o.x) > 380 || MathF.Abs(o.z) > 380) continue; Vector3 v = m.Velocity(k); p.Start(o + v * 0.12f - G.Norm(v) * 7 + G.Up * 3, v); Swinger sw = g.player; bool on = false;
                    p.Go(0.6f, _ => { if (!on) { p.Point(1, m.Origin(k) + m.Velocity(k) * 0.03f + G.Up * 1.0f); p.trigger[1] = !p.trigger[1] || sw.lines[1].state != LineState.Idle; } on = sw.lines[1].state == LineState.Attached; }); if (!on) { p.trigger[1] = false; continue; }
                    all++; Vector3 a = sw.pos, ca = m.Origin(k); p.Go(2); float me = G.Flat(sw.pos - a), car = G.Flat(m.Origin(k) - ca); if (sw.lines[1].state == LineState.Attached && me > car * 0.6f) towed++; how += $" {me:0}/{car:0}"; p.trigger[1] = false; p.Go(0.1f);
                }
                Ok(all >= 3 && towed >= all - 1, "web a car that drives and it tows you along", $"{towed} of {all}; you/car in 2 s, m:{how}");
            }
        }
    }
}
