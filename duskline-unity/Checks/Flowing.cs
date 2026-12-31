// What ties a fight together: signs that pass from one man to the next, a clean dodge that pays, and big moves that lead on: dotnet run -c Release -- flow
using System;
using System.Collections.Generic;
using System.Linq;
using Duskline;
using UnityEngine;

namespace DusklineChecks
{
    public static class Flowing
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Boxer New(uint seed, float hz) { var b = new Boxer(false, seed) { hz = hz }; b.f.pure = b.f.flows = b.f.repays = true; b.f.tempo.left = 0; return b; }
        static Foe Man(Boxer b, Vector3 at, FoeKind k = FoeKind.Runner) { Foe e = b.f.Add(k, at, MathF.PI); e.cool = 99; e.still = true; return e; }
        static void Look(Boxer b, Foe e) { Vector3 d = e.Middle - b.f.head; d.y = 0; b.c.look = G.Norm(d); }
        /// Follows every sign, turning at the speed a person turns at. each: after every swing.
        static void Follow(Boxer b, int swings, Func<bool> stop = null)
        {
            for (int n = 0; n < swings && !(stop?.Invoke() ?? false); n++)
            {
                Foe e = null; for (int w = 0; w < 30; w++) { e = b.f.Cue; if (e != null && b.f.ask > 0.24f) { Vector3 d = e.Middle - b.f.head; d.y = 0; d = G.Norm(d); if (G.Dot(d, b.c.look) > 0.995f) { b.c.look = d; break; } float by = MathF.Asin(Math.Clamp(G.Cross(b.c.look, d).y, -1, 1)); if (G.Dot(b.c.look, d) < 0) by = by < 0 ? -1.6f : 1.6f; b.c.look = new Basis(G.Up, Math.Clamp(by, -0.35f, 0.35f)) * b.c.look; } b.Go(0.05f); }
                if (e == null) return; Swing s = b.f.next; Combos.Do(b, e, s is Swing.Last or Swing.Any ? Swing.Jab : s, n % 2, 5.6f);
            }
        }

        public static void Run(Action<bool, string, string> Ok)
        {
            foreach (float hz in new[] { 72f, 120f })
            {
                {   // Every other sign is on somebody else. You fly to him, and the string goes on.
                    int runs = 12, both = 0, flew = 0, kept = 0, on = 0; float far = 0, lost = 0; string say = ""; for (uint seed = 1; seed <= runs; seed++)
                    {
                        Boxer b = New(seed, hz); float side = seed % 2 == 0 ? 1 : -1; Foe a = Man(b, V(0, 0, -1.0f)), z = Man(b, V(side * (1.6f + 0.1f * seed), 0, -1.6f - 0.1f * seed)); a.still = z.still = false; b.f.tune = "J+J"; b.Go(0.4f); Look(b, a); Combos.Do(b, a, Swing.Jab, 1); b.log.Clear(); int least = 99, was = 0; Vector3 from = b.p.pos;
                        Follow(b, 8, () => { a.health = z.health = 60; if (b.f.beat < was) least = 0; was = b.f.beat; far = MathF.Max(far, G.Flat(b.p.pos - from)); from = b.p.pos; return false; });
                        int jumps = b.Count(Hit.Next), flow = b.Count(Hit.Flow); if (b.log.Any(q => q.type == Hit.Along && q.foe == a) && b.log.Any(q => q.type == Hit.Along && q.foe == z)) both++; if (b.Count(Hit.Lunge) >= 3) flew++; if (least > 0) kept++; if (jumps >= 3 && flow >= jumps - 1) on++; else say += $" {seed}: {jumps} jumps, {flow} followed;"; lost += b.Count(Hit.Off);
                    }
                    Ok(both == runs && flew >= runs - 1 && kept == runs && on >= runs - 1 && far > 1.5f, $"from one to the next, {hz} Hz: the sign jumps, you fly there, and the string goes on", $"{both} of {runs} hit both of them, {flew} by flying, {kept} never lost the string, {on} followed every sign; {far:0.0} m in one go, {lost} swings off the mark{say}");
                }
                {   // Never on somebody who is about to hit you, behind you, up on a wall, behind a shield, or on the big one.
                    var bad = new List<string>(); void Try(string what, Action<Boxer, Foe> with, Vector3 at, FoeKind k = FoeKind.Runner) { Boxer b = New(4, hz); Foe a = Man(b, V(0, 0, -1.0f)); if (what == "up on a wall") b.w.Add(V(2, 0, -4), V(6, 2.2f, 4)); Foe z = Man(b, at, k); b.f.tune = "J+JJJJJJ"; b.Go(0.4f); Look(b, a); Combos.Do(b, a, Swing.Jab, 1); b.Go(0.3f); with(b, z); Combos.Do(b, a, Swing.Jab, 0); if (b.Count(Hit.Next) > 0 || b.f.To != null) bad.Add(what); else if (b.f.Cue != a || b.f.beat < 2) bad.Add(what + " (and the string stopped)"); }
                    Try("about to hit you", (b, z) => { z.Turn(Mood.Wind); z.t = 0.3f; z.move = Move.Straight; }, V(1.6f, 0, -2.2f)); Try("behind you", (b, z) => { }, V(0.3f, 0, 2.4f)); Try("up on a wall", (b, z) => { }, V(3, 2.2f, -2)); Try("behind a shield", (b, z) => { }, V(1.4f, 0, -2.2f), FoeKind.Shield); Try("the big one", (b, z) => { }, V(1.4f, 0, -2.6f), FoeKind.Loader); Try("lying down", (b, z) => b.f.Floor(z), V(1.4f, 0, -2.2f));
                    Ok(bad.Count == 0, $"with nobody to go to, {hz} Hz: the string goes on where it is", bad.Count == 0 ? "about to hit you, behind you, out of reach, a shield, the big one, lying down" : "jumps to: " + string.Join(", ", bad));
                }
                {   // Hit the one you were busy with all the same: it still counts, and the string goes on with him.
                    Boxer b = New(6, hz); Foe a = Man(b, V(0, 0, -1.0f)), z = Man(b, V(2.0f, 0, -2.0f)); b.f.tune = "J+HJJ"; b.Go(0.4f); Look(b, a); Combos.Do(b, a, Swing.Jab, 1); b.Go(0.3f); Combos.Do(b, a, Swing.Jab, 0); bool jumped = b.f.To == z; int beat = b.f.beat; b.Go(0.3f); float h = a.health; Combos.Do(b, a, Swing.Jab, 0); Ok(jumped && b.f.To == null && b.f.mark == a && b.f.beat > beat && a.health < h, $"stay with the first one, {hz} Hz: that is fine too", $"jumped {jumped}, now {(b.f.mark == a ? "still him" : "somebody else")}, {beat} then {b.f.beat} in a row, hit for {h - a.health:0}");
                }
                {   // Out of the way of his fist: he is wide open, it hits harder and does you good.
                    int runs = 12, clean = 0, shown = 0, paid = 0, well = 0; float plain = 0, extra = 0; string say = ""; for (uint seed = 1; seed <= runs; seed++) foreach (bool pays in new[] { false, true })
                    {
                        Boxer b = New(seed, hz); b.f.repays = pays; b.f.flows = false; b.f.tune = "JJ"; Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -1.15f), MathF.PI); e.cool = 0; Look(b, e); bool lean = false; for (int n = 0; n < 6 * hz && b.Count(Hit.Dodge) == 0 && b.Count(Hit.Hurt) == 0; n++) { lean |= e.Attacking && e.locked; b.c.head = Vector3.MoveTowards(b.c.head, lean ? V(0.42f, 1.45f, 0.05f) : V(0, 1.65f, 0), 2.2f / hz); b.Go(1 / hz); }
                        if (b.Count(Hit.Dodge) == 0) { say += $" {seed}: hit;"; continue; } e.cool = 99; b.f.focus = 50; if (pays) { clean++; if (b.f.Cue == e && b.f.next == Swing.Jab && b.log.Any(q => q.type == Hit.Next && q.foe == e)) shown++; else say += $" {seed}: no sign;"; }
                        b.Go(0.25f, _ => b.c.head = Vector3.MoveTowards(b.c.head, V(0, 1.65f, 0), 2.2f / hz)); Look(b, e); b.f.focus = 50; e.health = 60; Combos.Do(b, e, Swing.Jab, 1, 5.6f); float took = 60 - e.health; if (pays && b.Count(Hit.Repay) == 0) say += $" {seed}: {G.Flat(e.Middle - b.f.head):0.00} m, {e.mood}, sign {b.f.To == e}, {b.f.next}, took {took:0}, punches {b.Count(Hit.Punch)}, off {b.Count(Hit.Off)}, blocked {b.Count(Hit.Clang)};"; if (!pays) { plain += took; continue; } extra += took; if (b.Count(Hit.Repay) == 1) paid++; if (b.f.focus >= 57.5f) well++;
                    }
                    Ok(clean >= runs - 1 && shown == clean && paid == clean && well == clean && extra > plain * 1.35f, $"he misses you, {hz} Hz: the sign is on him, and that punch pays", $"{clean} of {runs} missed, {shown} showed it, {paid} paid back, {well} did you good; {extra / runs:0} instead of {plain / runs:0}{say}");
                }
                {   // Too late, and it is an ordinary punch again. Hit yourself, and nobody owes you anything.
                    Boxer b = New(3, hz); b.f.tune = "JJ"; Foe e = Man(b, V(0, 0, -1.0f)); b.Go(0.4f); Look(b, e); var missed = typeof(Fight).GetMethod("Missed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); missed.Invoke(b.f, new object[] { e }); bool sign = b.f.To == e; b.Go(2.6f); Combos.Do(b, e, Swing.Jab, 1); int late = b.Count(Hit.Repay); e.health = 60; b.Go(1f); missed.Invoke(b.f, new object[] { e }); typeof(Fight).GetMethod("Hurt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(b.f, new object[] { e, 10f, b.f.head }); bool gone = b.f.To == null; b.Go(0.3f); Combos.Do(b, e, Swing.Jab, 1);
                    Ok(sign && late == 0 && gone && b.Count(Hit.Repay) == 0, $"only while he is open, {hz} Hz", $"sign {sign}, {late} too late, gone when you are hit {gone}");
                }
                {   // The star, and the next one has his sign before the first one is down.
                    int runs = 12, went = 0, kept = 0, followed = 0; string say = ""; for (uint seed = 1; seed <= runs; seed++)
                    {
                        Boxer b = New(seed, hz); Foe a = Man(b, V(0, 0, -1.0f)), z = Man(b, V(seed % 2 == 0 ? 2.4f : -2.4f, 0, -2.2f)); b.f.final = false; b.f.tune = "JJ"; b.Go(0.4f); Look(b, a); for (int k = 0; k < 2; k++) { Combos.Do(b, a, Swing.Jab, k); b.Go(0.15f); } int beat = b.f.beat; a.health = 5; b.f.due = Swing.Any; Combos.Do(b, a, Swing.Jab, 1); if (!a.beaten) { say += $" {seed}: not down;"; continue; }
                        if (a.act != null && a.act.bag > 0) { Rhythm.Flurry(b, a); b.Go(0.1f); } if (b.f.To == z || z.act == null && !z.Up) went++; else { say += $" {seed}: no sign on the next;"; continue; } if (b.f.beat >= Math.Min(beat, 2)) kept++; else say += $" {seed}: {beat} then {b.f.beat};"; Follow(b, 2); if (b.log.Any(q => q.type == Hit.Along && q.foe == z) || !z.Up) followed++; else say += $" {seed}: he was not hit;";
                    }
                    Ok(went >= runs - 1 && kept == went && followed >= went - 1, $"the star leads on, {hz} Hz: the next one has his sign, and you go on counting", $"{went} of {runs} lead on, {kept} kept the string, {followed} hit the next one{say}");
                }
            }

            {   // On top of something nobody can hit you. In a real fight that is good for a breather, and then things come flying.
                (float first, int thrown, int hurt) Up(bool wits, int level) { Boxer b = New(5, 72); b.f.wits = wits; b.f.level = level; b.w.Add(V(-1, 0, -1), V(1, 2.1f, 1)); b.p.Teleport(V(0, 2.12f, 0)); foreach (float a in new[] { -2.2f, 2.2f }) { Foe e = b.f.Add(FoeKind.Runner, V(a, 0, -1.2f), MathF.PI); e.cool = 0; } float t = 0, first = 99; b.Go(9, _ => { t += 1 / 72f; if (first > 90 && b.f.things.Any(q => q.held is Foe)) first = t; }); return (first, b.Count(Hit.Hurl), b.Count(Hit.Hurt)); }
                var real = Up(true, 1); var hard = Up(true, 2); var easy = Up(true, 0); var learn = Up(false, 1); Ok(real.first > 2.4f && real.first < 6 && real.thrown > 0 && hard.thrown > 0 && easy.thrown == 0 && learn.thrown == 0, "no safe place to stand: get up where nobody reaches you, and they throw things", $"normal: {real.thrown} in 9 s, the first one after {real.first:0.0} s, {real.hurt} hit you; hard {hard.thrown}, easy {easy.thrown}, in a lesson {learn.thrown}");
            }
            {   // Health: later and slower in a real fight. A lesson and easy stay as they were.
                (float wait, float per) Back(bool wits, int level) { Boxer b = New(5, 72); b.f.wits = wits; b.f.level = level; typeof(Fight).GetMethod("Hurt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(b.f, new object[] { null, 60f, b.f.head }); float low = b.f.focus, t = 0, wait = 99, per = 0; b.Go(12, _ => { t += 1 / 72f; if (wait > 90 && b.f.focus > low + 0.01f) { wait = t; low = b.f.focus; t = 0; } if (wait < 90 && t < 2) per = (b.f.focus - low) / MathF.Max(0.1f, t); }); return (wait, per); }
                try { var lesson = Back(false, 1); var easy = Back(true, 0); var real = Back(true, 1); var hard = Back(true, 2); Ok(easy.wait < 3.5f && lesson.wait < 3.5f && real.wait > 4.5f && hard.wait > real.wait && lesson.per > 2 * real.per && real.per > hard.per, "your health comes back later and slower in a real fight", $"after {real.wait:0.0} s, {real.per:0.0} a second; hard {hard.wait:0.0} s, {hard.per:0.0}; easy {easy.wait:0.0} s, {easy.per:0.0}; in a lesson {lesson.wait:0.0} s, {lesson.per:0.0}"); } catch (Exception e) { Ok(false, "your health comes back later and slower in a real fight", (e.InnerException ?? e).Message); }
            }
            {   // Only signs you know, one jump at a time, and never at the start or the end.
                var all = (string[])typeof(Fight).GetField("Passes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null); var odd = all.Where(s => s.StartsWith("+") || s.EndsWith("+") || s.Contains("++") || !s.Contains('+') || s.Any(c => "JHUBTFjh+".IndexOf(c) < 0) || s.Contains("+B") || s.Contains("+T") || s.Contains("+F")).ToList();
                Ok(all.Distinct().Count() == all.Length && all.Length >= 15 && odd.Count == 0, "strings that pass from one to the next: all different, and every one can be read", $"{all.Length}{(odd.Count > 0 ? ", odd: " + string.Join(" ", odd) : "")}");
            }
        }
    }
}