// What makes them hard, and what you have against it: dotnet run -c Release -- wits
using System;
using System.Collections.Generic;
using System.Linq;
using Duskline;
using UnityEngine;

namespace DusklineChecks
{
    public static class Witty
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Boxer Real(uint seed, bool walls = true) { var b = new Boxer(walls, seed); b.f.wits = true; b.f.tempo.left = 0; return b; }

        public static void Run(Action<bool, string, string> Ok)
        {
            {
                // He runs at you from far: stand there, step aside in the open, step aside with a wall behind you.
                int hit = 0, past = 0, wall = 0, ran = 0; float least = 9, open = 0;
                for (uint seed = 1; seed <= 8; seed++) for (int how = 0; how < 3; how++)
                {
                    var b = Real(seed); if (how == 2) { b.p.Teleport(V(0, 0.02f, -9.5f)); b.Go(0.1f); } Foe e = b.f.Add(FoeKind.Loader, how == 2 ? V(0, 0, -1.5f) : V(0, 0, -8.5f), how == 2 ? 0 : MathF.PI); if (how == 2) b.c.look = V(0.1f, 0, 1); e.Turn(Mood.Fight); e.cool = 0; b.Go(0.05f);
                    int n = 0; while (!(e.Attacking && e.move == Move.Charge) && n++ < 400) b.Go(1 / 72f); if (n >= 400) continue; ran++; float t0 = b.t;
                    while (e.mood == Mood.Wind) b.Go(1 / 72f); least = MathF.Min(least, b.t - t0); float x = 0; b.Go(1.6f, _ => { if (how > 0 && x < 1.7f) { x += 4.2f / 72; b.p.Teleport(V(x, 0.02f, b.p.pos.z)); } });
                    int hurt = b.Count(Hit.Hurt); if (how == 0 && hurt == 1) hit++; if (how == 1 && hurt == 0 && b.Count(Hit.Dodge) > 0) past++; if (how == 2 && hurt == 0 && b.Count(Hit.Slam) > 0 && e.mood == Mood.Reel) { wall++; open = MathF.Max(open, e.open); }
                }
                Ok(ran == 24 && hit == 8 && past == 8 && wall == 8 && least > 0.7f, "the big one runs you down: stand there and it hurts, step aside and he is open, with a wall behind you he runs into it", $"{ran} runs; {hit}/8 hit, {past}/8 past, {wall}/8 into the wall, {least:0.00} s of warning, open {open:0.0} s");
            }
            {
                // Twelve shots, then a click, then they come back.
                var b = Real(3, false); Foe e = b.f.Add(FoeKind.Loader, V(0, 0, -6), MathF.PI); e.still = true; b.Go(0.1f, _ => e.cool = 9); for (int k = 0; k < 16; k++) b.Go(0.16f, t => { e.cool = 9; Vector3 h = b.p.pos + b.arm[1]; b.f.Aim(1, h, G.Norm(e.Middle - h), true); b.c.hands[1].reel = t < 0.08f; });
                int shot = b.Count(Hit.Shoot), empty = b.Count(Hit.Empty); bool tied = b.Count(Hit.Tie) == 1; float left = b.f.webs; b.Go(5, _ => e.cool = 9); float some = b.f.webs; b.Go(9, _ => e.cool = 9);
                Ok(shot == Fight.WEBS && empty >= 2 && tied && left < 1 && some > 3 && b.f.webs == Fight.WEBS, "twelve shots of web, enough for the big one; then it clicks, and they fill up again", $"{shot} shot, {empty} clicks, tied {tied}, {left:0.0} left, {some:0.0} after 5 s, {b.f.webs:0} after 14 s");
            }
            {
                // One more on somebody webbed up: against the wall behind them, or stuck where they are when there is none.
                int stuck = 0, all = 0; float far = 0; var how = new List<string>();
                foreach (float z in new[] { -11.2f, -9f, -7f }) for (uint seed = 1; seed <= 6; seed++)
                { var b = Real(seed); b.p.Teleport(V(0, 0.02f, z + 4)); b.Go(0.1f); Foe e = b.f.Add(seed % 2 == 0 ? FoeKind.Runner : FoeKind.Gunner, V(0, 0, z), MathF.PI); if (e.gear) e.gear = false; e.still = true; e.cool = 99; b.Go(0.1f); for (int k = 0; k < 6; k++) b.f.Glue(e, Flesh.SHO, V(0, 0, -1), 1); b.Go(1.5f); all++; if (e.mood == Mood.Out && e.fate == Fate.Stuck) stuck++; else how.Add($"{z}/{seed} {e.mood} {e.fate}"); far = MathF.Max(far, MathF.Abs(e.body.Middle.z + 12)); }
                var o = Real(1, false); Foe q = o.f.Add(FoeKind.Runner, V(0, 0, -4), MathF.PI); q.cool = 99; o.Go(0.1f); for (int k = 0; k < 7; k++) o.f.Glue(q, Flesh.SHO, V(0, 0, -1), 1); o.Go(0.5f);
                Ok(stuck == all && far < 0.6f && q.bound > 0, "webbed up with a wall behind them: one shot more and they hang on it for good", $"{stuck} of {all} stuck, at most {far:0.00} m off the wall{(how.Count > 0 ? "; " + string.Join(", ", how) : "")}; no wall: bound {q.bound > 0}");
                var d = Real(1, false); q = d.f.Add(FoeKind.Runner, V(0, 0, -4), MathF.PI); d.Go(0.1f); d.f.Harm(q, 5, V(0, 2, -7)); int m = 0; while (q.mood != Mood.Down && m++ < 300) d.Go(1 / 72f); bool down = q.mood == Mood.Down; for (int k = 0; k < 5; k++) d.f.Glue(q, Flesh.SHO, V(0, -1, 0), 1); d.Go(0.5f);
                Ok(down && q.mood == Mood.Out, "somebody on the floor: five shots and they stay there", $"down {down}, {q.mood} {q.fate}");
            }
            {
                // They get out of the way, now and then, and what misses them sticks to the wall.
                int slipped = 0, stuck = 0, hits = 0; for (uint seed = 1; seed <= 30; seed++) { var b = Real(seed); b.p.Teleport(V(0, 0.02f, -2)); Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -9), MathF.PI); e.Turn(Mood.Fight); e.cool = 5; b.Go(0.1f); b.Shots(1, e, 1); b.Go(0.4f); if (e.slip > 0) { slipped++; if (b.f.splats.Count > 0) stuck++; } else if (e.shots > 0) hits++; }
                Ok(slipped >= 5 && slipped <= 16 && stuck >= slipped * 0.7f && hits + slipped >= 28, "one in three sees the web coming and steps aside; it sticks to the wall behind", $"{slipped} of 30 stepped aside, {stuck} on the wall, {hits} hit");
            }
            {
                // Four of them do not stand in a heap, and they do not wait for ever.
                float wide = 0; int n = 0, came = 0; for (uint seed = 1; seed <= 6; seed++) { var b = Real(seed, false); for (int k = 0; k < 4; k++) b.f.Add(FoeKind.Runner, V(-1.5f + k, 0, -7), MathF.PI).Turn(Mood.Fight); b.Go(5, _ => { b.f.focus = 100; b.f.lost = false; }); b.Go(10, _ => { b.f.focus = 100; b.f.lost = false; var a = b.f.foes.Select(e => MathF.Atan2(e.pos.x, -e.pos.z)).ToList(); wide += a.Max() - a.Min(); n++; }); came += b.Count(Hit.Warn); }
                Ok(wide / n > 2.2f && came / 6f > 6, "four of them come round your sides, and keep coming", $"{wide / n * 57.3f:0} degrees wide, {came / 6f:0.0} attacks in 15 s");
            }
            {
                // On the end of your arm: it lags, it wriggles, and in the end it gets loose. Beaten, it only hangs.
                float lag = 0, move = 0, dead = 0; bool loose = false; foreach (bool beaten in new[] { false, true })
                {
                    var b = Real(2, false); Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -0.75f), MathF.PI); e.cool = 99; b.Go(0.2f); Vector3 sho = e.body.p[Flesh.SHO + 1]; b.arm[1] = sho - b.p.pos; b.Go(0.05f); b.c.hands[1].reel = true; b.Go(0.1f, _ => b.c.hands[1].reel = true); bool held = b.f.grip[1] == e; if (beaten) { e.health = 0; e.beaten = true; }
                    Vector3 up = V(0.1f, 1.9f, -0.55f); b.Go(0.5f, _ => { b.c.hands[1].reel = true; b.arm[1] = Vector3.MoveTowards(b.arm[1], up, 2.5f / 72); lag = MathF.Max(lag, G.Dist(b.f.palm[1], b.p.pos + b.arm[1])); }); b.Go(0.5f, _ => b.c.hands[1].reel = true); float sum = 0; b.Go(2, _ => { b.c.hands[1].reel = true; for (int k = Flesh.ELB; k < Flesh.N; k++) sum += G.Len(e.body.v[k]) / 8 / 144; }); if (beaten) dead = sum; else move = sum; if (!held) lag = -1;
                    if (!beaten) { b.Go(3, _ => b.c.hands[1].reel = true); loose = b.f.grip[1] == null; }
                }
                Ok(lag > 0.06f && lag < 0.31f && move > 0.5f && move > dead * 2 && loose, "eighty kilos on your arm: it lags behind, kicks and claws, and gets loose if you wait", $"{lag * 100:0} cm behind, limbs at {move:0.00} m/s, beaten {dead:0.00}, loose {loose}");
            }
        }
    }
}
