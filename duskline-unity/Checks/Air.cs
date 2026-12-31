// Up off somebody, and what comes after you there: dotnet run -c Release -- air
using System;
using System.Collections.Generic;
using System.Linq;
using Duskline;
using UnityEngine;

namespace DusklineChecks
{
    public static class Air
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static readonly Vector3 Home = V(0.22f, 1.25f, -0.3f);
        static Foe One(Boxer b, FoeKind k, Vector3 at) { Foe e = b.f.Add(k, at, MathF.PI); e.cool = 99; e.still = true; return e; }
        /// A straight one at whoever it is, from wherever you are, and stop as soon as it takes you there or lands. In the air you look and reach down at him.
        static void Throw(Boxer b, Foe e, float hz = 72)
        {
            Vector3 d = e.Middle - b.f.head; d.y = 0; b.c.look = G.Norm(d); Vector3 sh = new Basis(G.Up, MathF.Atan2(-b.c.look.x, -b.c.look.z)) * V(0.15f, 1.38f, -0.05f); b.arm[1] = sh; b.Go(0.1f); int was = b.Count(Hit.Punch) + b.Count(Hit.Lunge); Vector3 to = sh + G.Norm(e.Middle + G.Up * 0.3f - b.p.pos - sh) * 0.62f;
            for (int k = 0; k < hz * 0.2f && b.Count(Hit.Punch) + b.Count(Hit.Lunge) == was; k++) b.Go(1 / hz, _ => b.arm[1] = Vector3.MoveTowards(b.arm[1], to, 6 / hz));
        }

        public static void Run(Action<bool, string, string> Ok)
        {
            foreach (float hz in new[] { 72f, 120f })
            {
                // A a moment before it lands, or a moment after. And without it you stay where you are.
                string how = ""; int good = 0, all = 0; float least = 9, most = 0, back = 9, view = 0; foreach (float when in new[] { -0.12f, -0.06f, 0f, 0.1f, 0.2f }) for (uint seed = 1; seed <= 4; seed++)
                {
                    var b = new Boxer(false, seed) { hz = hz }; b.f.tempo.left = 0; Foe e = One(b, FoeKind.Runner, V(0, 0, -0.95f)); b.Go(0.3f); b.arm[1] = V(0.2f, 1.35f, -0.05f); b.Go(0.1f); Vector3 to = b.f.Front(e, true) - b.p.pos + V(0, 0, -0.1f); float t0 = b.t, land = G.Dist(b.arm[1], to) / 5.5f; int n0 = b.Count(Hit.Spring); float top = 0, off = 0, at = 0; bool up = false; Vector3 look = b.c.look;
                    b.Go(2.2f, t => { b.arm[1] = t < land ? Vector3.MoveTowards(b.arm[1], to, 5.5f / hz) : Vector3.MoveTowards(b.arm[1], Home, 4 / hz); b.c.jump = t > land + when - 0.02f && t < land + when + 0.1f; top = MathF.Max(top, b.p.pos.y); if (!up && b.Count(Hit.Spring) > n0) { up = true; at = b.t; } else if (up && b.p.grounded && off == 0) off = b.t - at; view = MathF.Max(view, b.f.turn != null ? 1 : 0); }); all++;
                    if (b.Count(Hit.Spring) == n0 + 1 && b.Count(Hit.Punch) == 1 && off > 0.8f && off < 1.5f && top > 1.2f) good++; else how += $" {when:0.00}/{seed}: {b.Count(Hit.Spring)} springs, {b.Count(Hit.Punch)} hits, {off:0.0} s, {top:0.0} m;"; least = MathF.Min(least, off); most = MathF.Max(most, off); back = MathF.Min(back, b.p.pos.z);
                }
                var c = new Boxer(false) { hz = hz }; c.Up(); c.Go(1); bool plain = c.Count(Hit.Spring) == 0 && c.f.hops == 0;
                Ok(good == all && plain && back > 0.5f && view == 0, $"at {hz:0} Hz: A just before the punch lands or just after, and you are off him, up and back for about a second; on its own it is only a jump, and your view is never turned", $"{good} of {all}, {least:0.0} to {most:0.0} s, at least {back:0.0} m back{how}");
            }
            foreach (float hz in new[] { 72f, 120f })
            {
                // From one to the next, without touching the ground.
                int least = 99, thrown = 0, waited = 0; string how = ""; for (uint seed = 1; seed <= 6; seed++)
                {
                    var b = new Boxer(false, seed) { hz = hz }; b.f.wits = true; b.f.tempo.left = 0; var them = new List<Foe>(); for (int k = 0; k < 4; k++) { float a = k * 1.4f + seed; them.Add(One(b, FoeKind.Runner, V(MathF.Sin(a) * 2.2f, 0, -MathF.Cos(a) * 2.2f))); } b.Go(0.3f); int early = 0, best = 0; float hang = 0;
                    for (int k = 0; k < 8; k++)
                    {
                        Foe e = b.f.locked != null && k > 0 ? b.f.locked : them[k % 4]; foreach (Foe q in them) q.health = 60; Throw(b, e, hz); b.Go(0.1f, _ => b.c.jump = true); b.c.jump = false; for (int q = 0; q < hz * 0.8f && !(b.f.hops > best); q++) b.Go(1 / hz); best = Math.Max(best, b.f.hops); if (b.f.hops < 3) early = b.Count(Hit.Warn);
                        foreach (Foe q in them) q.cool = MathF.Min(q.cool, 0.2f); for (int q = 0; q < hz && b.p.vel.y > 1.5f && !b.p.grounded; q++) b.Go(1 / hz, _ => { hang = MathF.Max(hang, b.f.tempo.free); }); if (b.f.hops == 0) { how += $" {seed}: down after {best};"; break; }
                    }
                    least = Math.Min(least, best); thrown += b.Count(Hit.Hurl) + b.f.things.Count(t => t.held != null); if (early == 0) waited++; b.Go(3, _ => { foreach (Foe q in them) q.cool = 99; }); if (b.f.hops != 0) how += $" {seed}: still {b.f.hops} hops on the ground;";
                }
                Ok(least >= 5 && waited == 6 && thrown >= 6 && !how.Contains("still"), $"at {hz:0} Hz: off one and on to the next, five times and more; at first they only stare, then things start to fly, and the ground cools it all down", $"at least {least} in a row, {thrown} thrown, stared first {waited} of 6{how}");
            }
            {
                // A brick on its way: it hurts, you can lean out of it, and you can send it back.
                int hurt = 0, dodged = 0, back = 0; string how = ""; for (uint seed = 1; seed <= 6; seed++) for (int what = 0; what < 3; what++)
                {
                    var b = new Boxer(false, seed); b.f.hurls = true; b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -7), MathF.PI); e.still = true; e.cool = 0; b.Go(0.1f); Thing t = null; int n = 0; while (n++ < 72 * 6 && (t = b.f.things.FirstOrDefault(q => q.from != null && q.held == null)) == null) b.Go(1 / 72f); if (t == null) { how += $" {seed}: nothing thrown;"; continue; } e.cool = 99;
                    if (what < 2) { b.Go(1, k => { if (what == 1) b.c.head = Vector3.MoveTowards(b.c.head, V(0.5f, 1.4f, 0), 2.5f / 72); }); if (what == 0) hurt += b.Count(Hit.Hurt); else dodged += 1 - Math.Min(1, b.Count(Hit.Hurt)); continue; }
                    bool got = false; b.Go(0.5f, _ => { Vector3 h = b.p.pos + b.arm[1]; b.f.Aim(1, h, G.Norm(t.pos - h), true); b.c.hands[1].fire = true; got |= b.f.on[1] == t && b.f.lines[1].state == LineState.Attached; }); Vector3 way = G.Norm(e.Middle - b.p.pos - b.arm[1]); b.Go(0.15f, _ => { b.c.hands[1].fire = true; b.arm[1] += way * (6 / 72f); }); b.c.hands[1].fire = false; b.Go(1); if (got && b.Count(Hit.Return) == 1 && b.Count(Hit.Hurt) == 0 && e.health < 60) back++; else how += $" {seed}: got {got}, {b.Count(Hit.Return)} back, {b.Count(Hit.Hurt)} hurt;";
                }
                Ok(hurt >= 5 && dodged >= 5 && back >= 5, "what they throw hurts, misses when you lean, and goes back to them on a web", $"{hurt} of 6 hurt, {dodged} of 6 missed, {back} of 6 sent back{how}");
            }
            foreach ((FoeKind x, FoeKind y) in new[] { (FoeKind.Runner, FoeKind.Runner), (FoeKind.Runner, FoeKind.Gunner), (FoeKind.Cutter, FoeKind.Shield), (FoeKind.Runner, FoeKind.Drone), (FoeKind.Runner, FoeKind.Loader) }) foreach (float hz in new[] { 72f, 120f })
            {
                var b = new Boxer(false) { hz = hz }; b.f.tempo.left = 0; Foe e = One(b, x, V(-2.2f, 0, -5)), q = One(b, y, V(2.4f, y == FoeKind.Drone ? 3 : 0, -6)); b.Go(0.2f); q.cool = e.cool = 99; float had = q.health; b.Webs(e, q, Part.Body, 2); bool clap = b.Count(Hit.Clap) == 1, dash = b.Count(Hit.Dash) + b.Count(Hit.Yank) > 0; b.Go(3);
                Ok(clap && !dash && b.Count(Hit.Crash) == 1 && e.beaten && e.mood == Mood.Out && (q.heavy ? q.health < had - 90 && !q.beaten : q.mood == Mood.Out), $"at {hz:0} Hz: a web on a {x} and one on a {y}, clap, and they meet", $"clap {clap}, met {b.Count(Hit.Crash)}, {e.mood} and {q.mood} {q.health:0}");
            }
            { var b = new Boxer(false); Foe e = One(b, FoeKind.Runner, V(-1, 0, -5)), q = One(b, FoeKind.Runner, V(1, 0, -5)); b.Go(0.2f); b.Webs(e, q, Part.Body, 0); b.Go(1.5f, _ => { b.c.hands[0].fire = b.c.hands[1].fire = true; b.arm[0] = Vector3.MoveTowards(b.arm[0], V(-0.05f, 1.25f, -0.3f), 0.5f / 72); b.arm[1] = Vector3.MoveTowards(b.arm[1], V(0.05f, 1.25f, -0.3f), 0.5f / 72); }); Ok(b.Count(Hit.Clap) == 0, "two webs and hands that only drift together: no clap", ""); }
            {
                // The big one and your web: he pulls, you let go, he sits down. Or you do not.
                int trip = 0, eaten = 0; for (uint seed = 1; seed <= 4; seed++) foreach (bool go in new[] { true, false })
                {
                    var b = new Boxer(false, seed); b.f.wits = true; b.f.tempo.left = 0; Foe e = One(b, FoeKind.Loader, V(0, 0, -8)); b.Go(0.2f); b.Web(1, e, Part.Body); int n = 0; while (n++ < 72 * 3 && b.f.drags == null) b.Go(1 / 72f, _ => { e.cool = 99; b.c.hands[1].fire = true; }); b.Go(go ? 0.25f : 2.5f, _ => { b.c.hands[1].fire = true; e.cool = 99; }); b.c.hands[1].fire = false; b.Go(0.2f); if (go && b.Count(Hit.Stumble) == 1 && e.open > 1.5f && b.Count(Hit.Hurt) == 0) trip++; if (!go && b.Count(Hit.Hurt) == 1) eaten++;
                }
                Ok(trip == 4 && eaten == 4, "web the big one and he pulls you in by it: let go and he sits down wide open, hold on and he hits you", $"{trip} of 4 let go, {eaten} of 4 held on");
                var c = new Boxer(false); c.f.tempo.left = 0; Foe z = One(c, FoeKind.Loader, V(0, 0, -6)); c.Go(0.2f); float had = z.health; c.Webs(z, z, Part.Legs, 1); c.Go(0.5f); bool down = c.Count(Hit.Trip) == 1 && !z.Up && c.Count(Hit.Dash) == 0; float up = 0, open = 0; c.Go(6, t => { if (!z.Up) return; if (up == 0) up = t; if (z.open > 0) open += 1 / 72f; }); Ok(down && z.Up && up < 3 && open > 3 && z.health < had && z.health > had * 0.6f, "a web on his legs from each hand, both arms back: down he goes, and gets up dizzy, wide open", $"down {down}, up after {up:0.0} s, open for {open:0.0}, {had:0} to {z.health:0}");
            }
            {
                // On a swing past them. Blades cut it, batons send a shock up it.
                Boxer Hang(FoeKind k, bool drop) { var b = new Boxer(false); b.w.Add(V(-4, 14, -8), V(4, 15, -2)); b.f.wits = true; b.f.tempo.left = 0; Foe e = One(b, k, V(1.1f, 8, -1.4f)); b.w.Add(V(0.7f, 7, -2.2f), V(3, 8, -0.7f)); b.p.Teleport(V(0, 5, 0)); b.c.hands[1].target = SwingLine.Find(b.w, b.p.pos + b.arm[1], G.Norm(V(0, 14, -3) - b.p.pos - b.arm[1]), true, true); b.Go(1.6f, t => { b.c.hands[1].fire = !(drop && b.f.live[1] > 0.4f) && b.Count(Hit.Freed) == 0; e.cool = 99; }); return b; }
                Boxer cut = Hang(FoeKind.Cutter, false), zap = Hang(FoeKind.Baton, false), free = Hang(FoeKind.Baton, true), thug = Hang(FoeKind.Runner, false);
                Ok(cut.Count(Hit.Cut) == 1 && zap.Count(Hit.Zap) == 1 && zap.Count(Hit.Freed) == 0 && free.Count(Hit.Freed) == 1 && free.Count(Hit.Zap) == 0 && thug.Count(Hit.Cut) + thug.Count(Hit.Zap) == 0 && thug.p.lines[1].state == LineState.Attached, "on a web past a blade it gets cut, past a baton a shock comes up it unless you let go in time, past a thug nothing", $"cut {cut.Count(Hit.Cut)}, shocked {zap.Count(Hit.Zap)}, let go in time {free.Count(Hit.Freed)}, thug's web {thug.p.lines[1].state}");
            }
            {
                // A shield over his head stops you from above; go in low, or take it away.
                var b = new Boxer(false); b.f.tempo.left = 0; Foe e = One(b, FoeKind.Shield, V(0, 0, -2)); b.Go(0.2f); bool low = b.f.Guarded(e, V(0, 1.6f, 0)); float up = 0; b.p.Teleport(V(0, 3, -0.6f)); b.Go(0.5f, _ => { b.p.pos = V(0, 3, -0.6f); b.p.vel = Vector3.zero; up = MathF.Max(up, e.high); }); bool over = b.f.Guarded(e, V(0, 4.5f, -1)), under = b.f.Guarded(e, V(0, 1.2f, 0)); float rim = e.At(Part.Gear).y; b.Go(2); Ok(low && up > 0.9f && over && !under && rim > 1.8f && e.high < 0.1f, "you are over him and so is his shield: nothing from above, everything from below, and down it comes when you do", $"guard from the front {low}, raised {up:0.0} to {rim:0.0} m, from above {over}, from below {under}, then {e.high:0.0}");
            }
            {
                // The gunman aims where you will be once you have been up for long, and the light of the one with the rifle makes them all quicker.
                float Lead(int hops) { var b = new Boxer(false); b.f.tempo.left = 0; Foe e = One(b, FoeKind.Gunner, V(0, 0, -9)); b.Go(0.2f); float off = 0; b.Go(1.2f, _ => { b.p.pos = V(b.p.pos.x, 4, 0); b.p.vel = V(5, 0, 0); b.f.hops = hops; e.cool = 0; if (e.mood == Mood.Wind && !e.locked && e.t > 0.05f) off = MathF.Max(off, e.aim.x - b.f.chest.x); }); return off; }
                float still = Lead(3), ahead = Lead(4); bool seen; { var b = new Boxer(false); Foe s = One(b, FoeKind.Spotter, V(0, 0, -20)); b.Go(0.5f); bool none = b.f.lamp == null; b.Go(0.6f, _ => { b.p.pos = V(0, 4, 0); b.p.vel = Vector3.zero; s.cool = 99; }); seen = none && b.f.lamp == s; }
                Ok(still < 0.3f && ahead > 1f && seen, "after four hops the gunman aims ahead of you, and up there the rifle keeps a light on you", $"{still:0.0} m, then {ahead:0.0} m ahead, light {seen}");
            }
            {
                // A drone is a step.
                int step = 0; for (uint seed = 1; seed <= 4; seed++) { var b = new Boxer(false, seed); b.f.tempo.left = 0; Foe e = One(b, FoeKind.Drone, V(0, 3.2f, -5)); b.Go(0.1f, _ => e.cool = 99); b.Webs(e, e, Part.Body, 1); int n = 0; while (n++ < 100 && b.Count(Hit.Strike) == 0) b.Go(1 / 72f); b.Up(); if (b.Count(Hit.Spring) == 1 && b.p.vel.y > 3 && b.f.hops == 1) step++; }
                Ok(step == 4, "fly to a drone, kick it, and A takes you up off it", $"{step} of 4");
            }
        }
    }
}
