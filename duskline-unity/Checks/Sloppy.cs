// People, not machines: they aim a bit off, let go too late, hold forward all the time and stand in the wrong place. dotnet run -c Release -- sloppy
using System;
using System.Collections.Generic;
using System.Linq;
using Duskline;
using UnityEngine;

namespace DusklineChecks
{
    public static class Sloppy
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

        public static void Run(Action<bool, string, string> Ok)
        {
            Resources.Root = System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../Assets/Duskline/Resources"); PlayerPrefs.DeleteAll();
            var cam = new GameObject("Camera").AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 4500f; Pictures.Cam = cam;
            foreach (bool desk in new[] { false, true })
            {
                var p = new Someone(cam); p.i.headset = !desk; string on = desk ? " (keyboard)" : "";
                Swings(p, on, Ok);
            }
        }

        /// The crossing sections of the tutorial, by somebody who has never done it before.
        static void Swings(Someone p, string on, Action<bool, string, string> Ok)
        {
            Game g = p.g; City c = g.city; float X = c.rig[1].start.pos.x; float Z(float z) => 380 + z;
            var all = new (Skill s, (float z, float y)[] beams)[] {
                (Skill.Release, new[] { (-70f, 69f) }), (Skill.Other, new[] { (-164f, 65f), (-194f, 65f), (-224f, 65f) }), (Skill.Climbing, new (float, float)[0]), (Skill.Zip, new[] { (-350f, 106f), (-391f, 110f) }),
                (Skill.Dive, new (float, float)[0]), (Skill.Roll, new (float, float)[0]), (Skill.Flip, new (float, float)[0]), (Skill.Reel, new[] { (-640f, 86f) }), (Skill.Glide, new (float, float)[0]), (Skill.Haul, new (float, float)[0]) };
            int least = 99, landed = 0, tries = 0, side = 0, far = 0, near = 0; var each = new List<string>(); const int N = 14;
            foreach (var (s, beams) in all)
            {
                int ok = 0, off = 0, past = 0, before = 0; var r = new Random(7); float Err(float most) => ((float)r.NextDouble() * 2 - 1) * most;
                for (int n = 0; n < N; n++)
                {
                    g.lesson = new Lesson(c, Lesson.Find(s)); typeof(Game).GetMethod("Again", F).Invoke(g, null); g.yaw = 0; for (int k = 0; k < 2; k++) { p.hand[k] = Someone.Ready(k); p.trigger[k] = p.grip[k] = false; } p.a = false; p.left = Vector2.zero; p.Go(0.2f);
                    Swinger sw = g.player; City.Deck from = c.rig[(int)Array.IndexOf(c.rig, c.rig.First(d => d.start.pos == g.lesson.start.pos))], to = c.rig[Lesson.Path.Skip(Lesson.Find(s)).First(q => q.to >= 0).to]; float x0 = Err(6);
                    bool climb = s == Skill.Reel, run = s == Skill.Climbing || s == Skill.Haul; float hop = 3f + 5f * (float)r.NextDouble(); if (run) x0 *= 0.7f; sw.Teleport(V(X + x0, from.hi.y + 0.02f, climb ? Z(beams[0].z) + 11 + 5 * (float)r.NextDouble() : run ? to.hi.z + 12 : from.lo.z + 5)); p.Go(0.05f);
                    int hand = r.Next(2); float t = 0, stray = Err(0.32f), late = 0.15f + 0.85f * (float)r.NextDouble(), rest = 0, wide = Err(9), pull = 0; bool brakes = r.Next(3) == 0, done = false, air = false; int hooks = 0; Vector3 grab = Vector3.zero, end = sw.pos;
                    while (t < 14 && !done)
                    {
                        t += 1 / p.hz; rest -= 1 / p.hz; air |= !sw.grounded; end = sw.pos;
                        Vector3 way = V(MathF.Sin(stray), 0, -MathF.Cos(stray)); bool over = run ? sw.pos.y > to.hi.y && !sw.climbs : sw.pos.z < to.hi.z + 2; float push = over && brakes ? -0.5f : 1; p.left = new Vector2(way.x, -way.z) * (climb && sw.pos.y < to.hi.y + 1 ? 0 : push); p.look = new Vector3(way.x, 0.1f, -way.z).normalized;
                        if (run) { stray = Mathf.Clamp(stray, -0.2f, 0.2f); p.a = sw.grounded && t % 0.6f < 0.1f && sw.pos.z < to.hi.z + hop; } else p.a = sw.grounded && t % 0.6f < 0.1f && sw.pos.z < from.lo.z + 1.5f && sw.lines[0].state != LineState.Attached && sw.lines[1].state != LineState.Attached || s == Skill.Flip && sw.airTime > 0.2f && sw.airTime < 0.35f;
                        p.i.dive = s == Skill.Dive && air; p.i.glide = s == Skill.Glide && air; if (s == Skill.Dive) for (int k = 0; k < 2; k++) p.hand[k] = air ? V(k == 0 ? -0.25f : 0.25f, 0.85f, 0) : Someone.Ready(k); if (s == Skill.Glide) for (int k = 0; k < 2; k++) p.hand[k] = air ? V(k == 0 ? -0.75f : 0.75f, 1.4f, 0) : Someone.Ready(k);
                        bool reel = s == Skill.Reel, zip = s == Skill.Zip;
                        if (p.trigger[hand])
                        {
                            bool held = sw.lines[hand].state == LineState.Attached; float angle = held ? MathF.Atan2(sw.lines[hand].Pivot.z - sw.pos.z, sw.lines[hand].Pivot.y - sw.pos.y) : -9; p.grip[hand] = reel && held; pull += 1 / p.hz;
                            if (zip && held) { float u = pull % 0.9f; p.i.yank = pull > 0.3f && u < 0.14f; if (pull > 0.3f && u < 0.14f) p.hand[hand] -= p.aim[hand] * (5f / p.hz); else p.hand[hand] = Vector3.MoveTowards(p.hand[hand], Someone.Ready(hand), 1.2f / p.hz); }
                            if (reel ? sw.pos.y > to.hi.y + 1 + 3 * late : zip ? sw.pos.z < beams[^1].z + 380 + 12 + 14 * late : angle > late || angle > 0.1f && sw.vel.y < -1.5f) { p.trigger[hand] = p.grip[hand] = false; p.hand[hand] = Someone.Ready(hand); hand = 1 - hand; rest = 0.15f + 0.2f * (float)r.NextDouble(); wide = Err(9); stray = Err(0.32f); late = 0.15f + 0.85f * (float)r.NextDouble(); hooks++; }
                        }
                        else if ((!sw.grounded && sw.vel.y < 4 || (reel || zip) && t > 0.6f) && rest < 0) foreach ((float z, float y) in zip ? beams.Skip(1) : beams) if (Z(z) < sw.pos.z - 7 && Z(z) > sw.pos.z - 90 && !(over || hooks > 0 && (reel || zip))) { p.Point(hand, V(X + wide, y + 1.2f, Z(z))); p.trigger[hand] = true; pull = 0; break; }
                        p.Go(1 / p.hz);
                        if (air && sw.grounded && (to.Holds(sw.pos) || s == Skill.Glide && c.rig[14].Holds(sw.pos))) { ok++; done = true; }
                        else if (!run && sw.pos.y < MathF.Min(from.hi.y, to.hi.y) - 5 && !sw.climbs || g.lesson.at > (int)s) { if (g.lesson.at > (int)s) ok++; else if (sw.pos.z < to.lo.z) past++; else if (MathF.Abs(sw.pos.x - X) > to.hi.x - X) off++; else before++; done = true; }
                    }
                    p.i.yank = p.i.dive = p.i.glide = false; if (!done) before++;
                }
                landed += ok; least = Math.Min(least, ok); tries += N; side += off; far += past; near += before; each.Add($"{s} {ok}/{N}" + (ok < N ? $" (side {off}, past {past}, short {before})" : ""));
            }
            Ok(landed >= tries * 0.85f && least >= N - 3, "somebody who aims off, lets go late and never brakes still lands on the next deck" + on, $"{landed} of {tries}: {string.Join(", ", each)}; off the side {side}, past the end {far}, short {near}");
        }
    }
}
