// Punches, counters and what ends them: dotnet run -c Release -- combo
using System;
using System.Collections.Generic;
using System.Linq;
using Duskline;
using UnityEngine;

namespace DusklineChecks
{
    public static class Combos
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static readonly Vector3[] Home = { V(-0.22f, 1.25f, -0.3f), V(0.22f, 1.25f, -0.3f) };

        /// One arm to a place at a speed, in front of whoever it is for.
        static void To(Boxer b, float speed, Func<bool> stop, params (int i, Vector3 at)[] arms) { float len = arms.Max(a => G.Dist(b.arm[a.i], a.at)); int n = 0; while (n++ < 200 && arms.Any(a => G.Dist(b.arm[a.i], a.at) > 0.01f) && !stop()) b.Go(1 / b.hz, _ => { foreach ((int i, Vector3 at) in arms) b.arm[i] = Vector3.MoveTowards(b.arm[i], at, speed / b.hz); }); }
        static readonly Func<bool> Never = () => false;
        /// Drawn back high, and down on somebody who lies there.
        public static void Stamp(Boxer b, Foe e) { Vector3 at = e.body.Middle, d = at - b.f.head; d.y = 0; d = G.Norm(d); b.c.look = d; Vector3 low = at - b.p.pos; b.c.head = V(0, 1.15f, 0); To(b, 3, Never, (1, d * 0.35f + G.Up * 1.35f)); To(b, 5, Never, (1, low)); b.c.head = V(0, 1.65f, 0); To(b, 3, Never, (1, Home[1])); }
        /// What to throw next so it is never the same twice.
        public static Swing Mix(int k) => (k % 4) switch { 0 => Swing.Jab, 1 => Swing.Left, 2 => Swing.Jab, _ => Swing.Right };

        /// The swing as a person makes it: drawn back, through, and home. e: who for.
        public static void Do(Boxer b, Foe e, Swing s, int jab = 1, float speed = 6, float back = 2.4f, bool aims = true)
        {
            Vector3 d = e.Middle - b.f.head; d.y = 0; d = G.Norm(d); var side = V(-d.z, 0, d.x); Vector3 At(float x, float y, float z) => side * x + G.Up * y + d * z;
            switch (s)
            {
                case Swing.Left: To(b, back, Never, (1, At(0.42f, 1.45f, 0.42f))); To(b, speed, Never, (1, At(-0.32f, 1.58f, 0.70f))); break;
                case Swing.Right: To(b, back, Never, (0, At(-0.42f, 1.45f, 0.42f))); To(b, speed, Never, (0, At(0.32f, 1.58f, 0.70f))); break;
                case Swing.Web: { Vector3 to = b.f.Cue?.Middle ?? e.Middle; for (int n = 0; n < 4; n++) b.Go(1 / b.hz, _ => { Vector3 h = b.p.pos + b.arm[1]; b.f.Aim(1, h, G.Norm(to - h), true); }); b.Go(0.25f, _ => { Vector3 h = b.p.pos + b.arm[1]; b.f.Aim(1, h, G.Norm((b.f.Cue?.Middle ?? to) - h), true); b.c.hands[1].fire = true; }); b.c.hands[1].fire = false; b.Go(0.1f); break; }
                case Swing.Over: To(b, back, Never, (1, At(0.12f, 1.98f, 0.36f))); To(b, speed, Never, (1, At(0.0f, 1.22f, 0.70f))); break;
                case Swing.Upper: To(b, back, Never, (1, At(0.08f, 0.85f, 0.45f))); To(b, speed, Never, (1, At(0.03f, 1.75f, 0.72f))); break;
                case Swing.Both: To(b, back, Never, (0, At(-0.14f, 1.3f, 0.2f)), (1, At(0.14f, 1.3f, 0.2f))); To(b, speed, Never, (0, At(-0.12f, 1.32f, 0.85f)), (1, At(0.12f, 1.32f, 0.85f))); break;
                default: { Vector3 r = b.f.Front(e, jab == 1) - b.p.pos; To(b, speed, Never, (jab, aims && e.Up && !e.Flies ? r + d * 0.12f : At(jab == 0 ? -0.05f : 0.05f, 1.45f, 0.85f))); break; }
            }
            To(b, back, Never, (0, side * Home[0].x + G.Up * Home[0].y + d * 0.3f), (1, side * Home[1].x + G.Up * Home[1].y + d * 0.3f));
        }

        public static void Run(Action<bool, string, string> Ok)
        {
            foreach (float hz in new[] { 72f, 90f, 120f })
            {
                // Mix it up and he is down in no time; the same thing over and over takes longer. You never leave the ground for it.
                int most = 0, least = 99, dull = 99, stood = 0, all = 0, stopped = 0; float off = 0, moved = 9; bool ground = true; string how = "";
                for (uint seed = 1; seed <= 12; seed++)
                {
                    foreach (bool mix in new[] { true, false })
                    {
                        var b = new Boxer(false, seed) { hz = hz }; b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -0.98f), MathF.PI); e.cool = 99; b.Go(0.3f); int n = 0;
                        while (!e.beaten && n < 20)
                        {
                            e.cool = 99; if (mix && n == 0) { e.Turn(Mood.Wind); e.move = Move.Straight; e.aim = b.f.head; } Vector3 was = e.pos; int hits = b.Count(Hit.Punch), hurt = b.Count(Hit.Hurt); Do(b, e, mix ? Mix(n) : Swing.Jab, mix ? 1 - n / 2 % 2 : 1, 6, 4); n++; ground &= b.p.pos.y < 0.1f && b.f.hops == 0;
                            if (mix && n == 1 && !e.Attacking && b.Count(Hit.Hurt) == hurt) stopped++;
                            if (!e.beaten) { all++; if (e.Up && b.Count(Hit.Punch) == hits + 1) stood++; else how += $" {seed}.{n}: {e.mood}, {b.Count(Hit.Punch) - hits} hits;"; float far = G.Flat(e.pos - b.f.head); off = MathF.Max(off, far); }
                        }
                        if (mix) { most = Math.Max(most, n); least = Math.Min(least, n); } else dull = Math.Min(dull, n); b.Go(3f); if (e.mood != Mood.Out) how += $" {seed}: still {e.mood};";
                    }
                }
                Ok(least >= 2 && most <= 4 && dull > most && stopped == 12 && ground && how == "" && stood == all && off < 1.75f, $"at {hz:0} Hz: two to four different punches put a thug down, the same one again and again takes longer, and you stay on your feet", $"{least} to {most} mixed, at least {dull} of the same, stopped his blow {stopped} of 12, on his feet after {stood} of {all}, at most {off:0.00} m off, you on the ground {ground}{how}");

                // Fast hands: the next punch is there while they still reel from the last one. It has to count.
                foreach ((float go, float home, bool fist) in new[] { (9f, 7f, false), (7f, 4.5f, false), (7f, 4.5f, true) })
                {
                    int hit = 0, not = 0; string snag = ""; for (uint seed = 1; seed <= 16; seed++)
                    {
                        var b = new Boxer(fist, seed) { hz = hz, clench = fist }; b.f.tempo.left = 0; Foe e = b.f.Add(seed % 3 == 0 ? FoeKind.Cutter : FoeKind.Runner, V(0, 0, -0.98f), MathF.PI); e.cool = 99; b.Go(0.3f);
                        for (int k = 0; k < 14 && e.Up; k++) { e.cool = 99; e.health = e.can.health; int was = b.Count(Hit.Punch); Do(b, e, Mix(k), 1 - k / 2 % 2, go, home); if (b.Count(Hit.Punch) == was + 1) hit++; else { not++; snag += $" {seed}.{k} {Mix(k)}: {b.Count(Hit.Punch) - was} at {G.Flat(e.pos - b.f.head):0.00} {e.mood};"; } }
                        if (b.snag != "") snag += $" seed {seed}: {b.snag};";
                    }
                    Ok(not <= hit / 25 && (snag == "" || !snag.Contains("seed")), $"at {hz:0} Hz: {(go > 8 ? "as fast as you can" : fist ? "at a person's speed with grip and trigger squeezed" : "at a person's speed")}, right into the flinch, and every punch counts once", $"{hit} counted, {not} did not{snag}");
                }
            }
            {
                // Your arm decides where the last one sends them.
                var went = new Dictionary<Swing, Vector3>(); var high = new Dictionary<Swing, float>(); bool ground = true, over = true; string how = "";
                foreach (Swing s in new[] { Swing.Jab, Swing.Left, Swing.Right, Swing.Over, Swing.Upper, Swing.Both })
                {
                    var b = new Boxer(false, 5); b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -0.95f), MathF.PI); e.cool = 99; e.still = true; b.Go(0.3f); e.health = 5; Do(b, e, s); over &= e.beaten; if (b.f.lastEnd != s) how += $" {s} read as {b.f.lastEnd};"; float top = 0; b.Go(2.5f, _ => { if (e.mood != Mood.Out) top = MathF.Max(top, e.Middle.y); ground &= b.p.pos.y < 0.1f; }); went[s] = e.Middle - V(0, 0, -0.95f); high[s] = top;
                }
                Ok(over && ground && how == "" && went[Swing.Jab].z < -0.5f && went[Swing.Left].x < -0.3f && went[Swing.Right].x > 0.3f && G.Flat(went[Swing.Over]) < 1.3f && high[Swing.Upper] > 2.0f && high[Swing.Over] < 1.5f, "straight sends him back, a hook off to that side, from above into the floor, from below up in the air, and you stay where you are", string.Join(", ", went.Select(q => $"{q.Key} {q.Value.x:0.0} aside {-q.Value.z:0.0} back {high[q.Key]:0.0} high")) + how);
            }
            {
                // Whoever he flies into is hit as well, and a wall ends it for somebody who was not done yet.
                int two = 0, wall = 0; for (uint seed = 1; seed <= 6; seed++)
                {
                    var b = new Boxer(false, seed); b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -0.95f), MathF.PI), q = b.f.Add(FoeKind.Runner, V(0, 0, -3.0f), MathF.PI); e.cool = q.cool = 99; e.still = q.still = true; b.Go(0.3f); e.health = 5; Do(b, e, Swing.Jab); b.Go(1.5f, _ => q.cool = 99); if (e.beaten && q.health < q.can.health - 10) two++;
                    var c = new Boxer(false, seed); c.w.Add(V(-5, 0, -2.5f), V(5, 8, -2)); c.f.tempo.left = 0; Foe z = c.f.Add(FoeKind.Runner, V(0, 0, -0.95f), MathF.PI); z.cool = 99; z.still = true; c.Go(0.3f); c.p.vel = V(0, 0, 0); typeof(Fight).GetMethod("Send", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(c.f, new object[] { z, Swing.Jab, 1f }); c.Go(2); if (z.beaten) wall++;
                }
                Ok(two >= 5 && wall == 6, "he flies into his friend and the friend feels it; into a wall and that is the end of it", $"{two} of 6 friends, {wall} of 6 walls");
            }
            {
                // How fast you come decides how hard it is: standing, off a hop, out of a full swing.
                float Took(float speed, bool air, Swing s = Swing.Jab) { var b = new Boxer(false, 5); b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Loader, V(0, 0, -1f - speed * 0.05f), MathF.PI); e.cool = 99; e.still = true; b.Go(0.3f); float was = e.health; b.arm[1] = V(0.15f, 1.35f, -0.05f); b.Go(0.1f); b.p.vel = V(0, air ? 1 : 0, -speed); To(b, 6, () => e.health < was, (1, V(0.05f, 1.35f, -0.75f))); b.Go(0.3f); return was - e.health; }
                float still = Took(0, false), hop = Took(4, true), swing = Took(20, true); Ok(still > 3 && hop > still * 1.35f && hop < still * 1.7f && swing > still * 1.8f && swing < still * 2.5f, "standing it counts once, off a hop one and a half times, out of a full swing twice", $"{still:0.0}, {hop:0.0}, {swing:0.0} of the big one's 640");
            }
            {
                int done = 0; float slept = 0; for (uint seed = 1; seed <= 8; seed++)
                {
                    var b = new Boxer(false, seed); b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -0.8f), MathF.PI); e.cool = 99; b.Go(0.3f); b.f.Floor(e); b.Go(1.2f); if (e.mood != Mood.Down) continue; Vector3 at = e.body.Middle; b.p.Teleport(V(at.x, 0.02f, at.z + 0.55f)); Stamp(b, e); if (e.beaten) done++;
                    var o = new Boxer(false, seed); Foe g = o.f.Add(FoeKind.Runner, V(0, 0, -2), MathF.PI); g.cool = 99; o.Go(0.3f); o.f.Floor(g); float t0 = o.t; while (!(g.Up && g.rise >= 1) && o.t - t0 < 12) o.Go(1 / 72f); slept = MathF.Max(slept, o.t - t0);
                }
                Ok(done >= 7 && slept < 6, "he lies there: one more from above ends it; leave him and he gets up again", $"{done} of 8, up again after at most {slept:0.0} s");
            }
            {
                // Two of them in a real fight. The one you are busy with never hits back; the other comes from the side, and only from there.
                int mark = 0, front = 0, sides = 0; for (uint seed = 1; seed <= 8; seed++)
                {
                    var b = new Boxer(false, seed); b.f.wits = true; b.f.tempo.left = 0; for (int k = 0; k < 3; k++) b.f.Add(FoeKind.Runner, V(k - 1, 0, -2), MathF.PI).Turn(Mood.Fight); int hand = 0;
                    for (int k = 0; k < 24; k++) { b.f.focus = 100; b.f.lost = false; b.f.tempo.left = 0; Foe e = b.f.mark != null && b.f.mark.Up ? b.f.mark : b.f.foes.Where(q => q.Up).OrderBy(q => G.Dist(q.pos, b.p.pos)).FirstOrDefault(); if (e == null) { b.Go(0.3f); continue; } e.health = e.can.health; Vector3 d = e.pos - b.p.pos; d.y = 0; b.c.look = G.Norm(d); int from = b.log.Count; bool his = b.f.mark == e; if (G.Len(d) > 1.2f) { b.c.move = b.c.look; b.Go(0.2f); b.c.move = Vector3.zero; } else Do(b, e, Mix(k), hand = 1 - hand); foreach (Blow q in b.log.Skip(from)) if (q.type == Hit.Warn) { if (his && q.foe == e) mark++; else if (q.foe.unseen || !q.foe.Attacking) sides++; else front++; } }
                }
                Ok(mark == 0 && front == 0 && sides >= 8, "whoever you are hitting does not hit back; the others come, and only from the side", $"{sides} from the side, {front} from the front, {mark} from the one in front of you");
            }
            {
                int two = 0; for (uint seed = 1; seed <= 6; seed++)
                {
                    var b = new Boxer(false, seed); b.f.tempo.left = 0; b.f.sly = true; Foe a = b.f.Add(FoeKind.Runner, V(1.2f, 0, 0.1f), MathF.PI / 2), e = b.f.Add(FoeKind.Runner, V(0.9f, 0, 0.9f), MathF.PI / 2); foreach (Foe q in b.f.foes) { q.Turn(Mood.Wind); q.t = -0.4f; q.unseen = true; q.move = Move.Straight; q.side = 0; q.aim = b.f.head; } int n = 0; while (!(a.parry && e.parry) && n++ < 200) b.Go(1 / 72f); b.Go(0.3f); To(b, 5.5f, Never, (1, V(0.62f, 1.4f, -0.12f))); b.Go(0.5f); if (b.Count(Hit.Counter) == 2 && b.Count(Hit.Hurt) == 0) two++;
                }
                Ok(two >= 5, "two from the same side go down in one swing", $"{two} of 6");
            }
            // Only somebody who means it.
            foreach (float hz in new[] { 72f, 120f })
            {
                int cheap = 0, meant = 0, tries = 0; string missed = ""; for (uint seed = 1; seed <= 8; seed++)
                {
                    var b = new Boxer(false, seed) { hz = hz }; b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -0.85f), MathF.PI); e.cool = 99; e.still = true; b.Go(0.4f); var r = new Random((int)seed);
                    b.log.Clear(); for (int k = 0; k < 14; k++) { e.cool = 99; float x = (float)r.NextDouble(); To(b, 1.2f + 1.7f * (float)r.NextDouble(), Never, (k % 2, V(-0.3f + 0.6f * x, 1.0f + 0.7f * (float)r.NextDouble(), -0.25f - 0.6f * (float)r.NextDouble()))); }
                    cheap += b.Count(Hit.Punch);
                    // One real punch, and home again as fast as it came: that is one hit.
                    for (int k = 0; k < 4; k++) { e.cool = 99; e.health = e.can.health; To(b, 2, Never, (0, Home[0]), (1, Home[1])); b.Go(0.3f); int h = k % 2; b.log.Clear(); Vector3 at = b.f.Front(e, h == 1) - b.p.pos; To(b, 5, Never, (h, at + V(0, 0, -0.10f))); To(b, 5, Never, (h, Home[h])); b.Go(0.2f); tries++; int n = b.Count(Hit.Punch); if (n == 1) meant++; else { cheap += Math.Max(0, n - 1); missed += $" {seed}.{k} hand {h} at {at.x:0.00} {at.y:0.00} {at.z:0.00}"; } }
                }
                Ok(cheap == 0 && meant >= tries - 2, $"at {hz:0} Hz: hands that wander or come back are no punch, a real one counts once", $"{cheap} by accident, {meant} of {tries} real ones{missed}");
            }
            foreach (float hz in new[] { 72f, 120f })
            {
                int good = 0, wrong = 0, hurt = 0, n = 0; for (uint seed = 1; seed <= 6; seed++) foreach (int side in new[] { -1, 1 }) foreach (float angle in new[] { 1.4f, 2.0f, 2.8f }) foreach (bool right in new[] { true, false })
                {
                    var b = new Boxer(false, seed) { hz = hz }; b.f.tempo.left = 0; b.f.sly = true; Foe e = b.f.Add(FoeKind.Runner, V(MathF.Sin(angle) * side, 0, -MathF.Cos(angle)) * 1.25f, 0); e.yaw = MathF.Atan2(e.pos.x, e.pos.z); e.still = true; e.Turn(Mood.Fight); e.cool = 0; int k = 0; while (!e.parry && k++ < hz * 4) b.Go(1 / hz); if (!e.parry) continue;
                    b.Go(0.45f); b.log.Clear(); int to = right ? side : -side, i = to > 0 ? 1 : 0; if (right) n++; To(b, 5, Never, (i, V(to * 0.62f, 1.4f, -0.12f))); int c = b.Count(Hit.Behind); if (right) { if (c == 1 && b.f.turn == e) good++; b.Go(0.8f); hurt += b.Count(Hit.Hurt); } else if (c > 0) wrong++;
                }
                Ok(n >= 34 && good >= n - 1 && wrong == 0 && hurt <= 1, $"at {hz:0} Hz: somebody comes from where you do not look: your arm out to that side turns it round, to the other side nothing", $"{good} of {n}, {wrong} the wrong way, {hurt} landed");
            }
            foreach (int many in new[] { 3, 5 })
            {   // All round you, whichever way you look, and busy: hardly ever half a circle with nobody in it.
                int fell = 0, warned = 0, back = 0, frames = 0, wide = 0, together = 0; for (uint seed = 1; seed <= 6; seed++)
                {
                    var b = new Boxer(false, seed); b.f.pure = b.f.wits = true; for (int k = 0; k < many; k++) b.f.Add(FoeKind.Runner, V((k - many / 2) * 1.2f, 0, -5), MathF.PI);
                    b.Go(20, t => { fell += b.f.foes.Count(q => !q.Up); b.f.focus = 100; b.f.lost = false; b.c.look = new Basis(G.Up, MathF.Sin(t * 0.7f) * 1.2f) * V(0, 0, -1); int on = b.f.foes.Count(q => q.Attacking); together = Math.Max(together, on); if (t < 5) return; frames++; var at = b.f.foes.Select(q => MathF.Atan2(q.pos.x - b.f.head.x, q.pos.z - b.f.head.z)).OrderBy(q => q).ToArray(); float gap = at[0] + G.Tau - at[^1]; for (int k = 1; k < at.Length; k++) gap = MathF.Max(gap, at[k] - at[k - 1]); if (gap < MathF.PI * 1.1f) wide++; });
                    warned += b.Count(Hit.Warn); back += b.log.Count(q => q.type == Hit.Warn && q.foe.pos.z > b.f.head.z);
                }
                Ok(fell == 0 && wide > frames * 0.75f && warned >= 6 * 12 && back >= warned / 6 && together <= (many > 4 ? 3 : 2), $"new rules, {many} of them: they stand all the way round you, look where you like, and come from every side", $"round you {100f * wide / frames:0}% of the time, {warned / 6f:0.0} attacks in 20 s, {back} of {warned} from behind, at most {together} at once, {fell} frames on the floor untouched");
            }
            {   // A gun in his hand and a brick on its way: roughly at it is good enough, and it is never the man you get.
                int gun = 0, brick = 0, n = 0; foreach (float far in new[] { 2.5f, 5f, 9f }) foreach (float off in new[] { -0.06f, 0f, 0.06f }) foreach (bool up in new[] { true, false })
                {
                    var b = new Boxer(false); b.f.pure = true; b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Gunner, V(0, 0, -far), MathF.PI); e.still = true; e.cool = 99; b.Go(0.4f); Vector3 hand = b.p.pos + V(0.2f, 1.2f, -0.2f); n++;
                    Vector3 To(Vector3 at) => new Basis(up ? G.Up : V(1, 0, 0), off) * G.Norm(at - hand); b.f.Aim(1, hand, To(e.At(Part.Gear)), true); if (b.f.pick[1] == e && b.f.pickPart[1] == Part.Gear) gun++;
                    var t = new Thing { pos = V(0.1f, 1.5f, -far + 0.6f), radius = 0.1f, tall = 0.2f, look = Thing.BRICK, from = e, vel = V(0, 1, 8) }; b.f.things.Add(t); b.f.Aim(1, hand, To(t.pos), true); if (b.f.pick[1] == t) brick++;
                }
                Ok(gun == n && brick == n, "new rules: point roughly at the gun or the brick and that is what your web goes for", $"{gun} guns and {brick} bricks of {n}, 3.4 degrees off");
            }
            {   // Getting up: the way a person does, not the way a puppet does.
                float most = 0, longest = 0, jerk = 0; bool stands = true; foreach (float push in new[] { 1f, 3f, 6f }) for (uint seed = 1; seed <= 3; seed++)
                {
                    var b = new Boxer(false, seed); b.f.pure = true; b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -2f), MathF.PI); e.cool = 99; e.still = true; b.Go(0.3f); typeof(Fight).GetMethod("Topple", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(b.f, new object[] { e, V(seed - 2f, 0.5f, -push), Flesh.HEAD });
                    float up = -1, done = -1, ran = 0; Vector3[] was = null; b.Go(6, t => { e.cool = 99; if (e.Up && up < 0) up = t; if (up < 0) return; if (was != null && e.rise < 1) for (int k = 0; k < Flesh.N; k++) most = MathF.Max(most, G.Dist(e.body.p[k], was[k]) * 72); if (was != null) { float v = G.Dist((e.body.p[0] + e.body.p[1]) * 0.5f, (was[0] + was[1]) * 0.5f) * 72; if (t - up > 0.05f) jerk = MathF.Max(jerk, v - ran); ran = v; } was = (Vector3[])e.body.p.Clone(); if (done < 0 && e.body.p[Flesh.HEAD].y > 1.5f) done = t - up; }); stands &= done > 0 && e.Up; longest = MathF.Max(longest, done);
                }
                Ok(stands && most < 4.5f && longest < 2f && jerk < 1f, "he gets up at the speed of a person, and is not at a run in one step", $"nothing faster than {most:0.0} m/s until he stands, on his feet within {longest:0.0} s, his chest at most {jerk:0.0} m/s faster from one frame to the next");
            }
            {   // Weapons: web it, squeeze, and it is in your hand; swing it; let go and it flies. All but knives.
                Boxer New(FoeKind k, float far, out Foe e) { var b = new Boxer(false); b.f.pure = true; b.f.tempo.left = 0; e = b.f.Add(k, V(0, 0, -far), MathF.PI); e.cool = 99; e.still = true; b.Go(0.4f); return b; }
                void Hold(Boxer b, float sec, bool fire, bool grip, Action<float> each = null) => b.Go(sec, t => { b.c.hands[1].fire = fire; b.c.hands[1].reel = grip; each?.Invoke(t); });
                float Take(Boxer b, Foe e) { Vector3 hand = b.p.pos + b.arm[1]; b.f.Aim(1, hand, G.Norm(e.At(Part.Gear) - hand), true); float got = -1; Hold(b, 0.25f, true, false); Hold(b, 1.2f, true, true, t => { if (got < 0 && b.f.hold[1] != null) got = t; }); return got; }
                string how = ""; bool all = true; foreach (FoeKind k in new[] { FoeKind.Baton, FoeKind.Shield, FoeKind.Gunner, FoeKind.Cutter }) foreach (float far in new[] { 2.5f, 7f }) { var b = New(k, far, out Foe e); float got = Take(b, e); how += $" {k} {far:0.0} m: {got:0.00} s;"; all &= k == FoeKind.Cutter ? got < 0 : got >= 0 && got < 0.9f && !e.gear; }
                Ok(all, "weapons: web on it, squeeze, and it is in your hand within a second. A knife never is", how);
                { var b = New(FoeKind.Gunner, 4f, out Foe e); Take(b, e); int shot = 0; Hold(b, 0.2f, false, true); Hold(b, 0.5f, true, true, _ => { if (b.f.lines[1].state != LineState.Idle || b.p.lines[1].state != LineState.Idle) shot++; }); Ok(b.f.hold[1] != null && shot == 0 && b.Count(Hit.Empty) == 1, "weapons: the trigger with a gun in your hand clicks once and shoots no web", $"{b.Count(Hit.Empty)} clicks, {shot} frames with a web"); }
                { int got = 0, over = 0, lies = 0; for (uint seed = 1; seed <= 6; seed++) { var b = new Boxer(false, seed); b.f.pure = true; b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -0.7f), MathF.PI); e.cool = 99; e.still = true; b.Go(0.4f); To(b, 2f, Never, (1, e.body.p[Flesh.SHO] - b.p.pos + V(0, 0, 0.10f))); b.Go(0.2f); Hold(b, 0.5f, false, true); if (b.f.grip[1] == e) got++; e.health = 0; e.beaten = true; b.f.Floor(e); Hold(b, 3f, false, true); if (b.f.grip[1] == e && b.f.Left == 0) over++; Hold(b, 3f, false, false); if (e.mood == Mood.Out) lies++; } Ok(got == 6, "new rules: a hand that shuts on him and stays there takes hold of him", $"{got} of 6"); Ok(over == 6 && lies == 6, "beaten, and you still hold on to him: he does not hold up the fight, and lies there once you let go", $"{over} and {lies} of 6"); }
            {   // It weighs something: heavier is later. And a minute in your hand does not bend it.
                string lag = ""; var late = new List<float>(); bool straight = true; foreach (FoeKind k in new[] { FoeKind.Baton, FoeKind.Gunner, FoeKind.Shield }) foreach (float hz in new[] { 72f, 120f })
                {
                    var b = New(k, 3f, out Foe e); Take(b, e); b.f.foes.Clear(); b.hz = hz; float most = 0, bent = 0; float len = G.Dist(b.f.Butt(1), b.f.Tip(1));
                    Hold(b, 60f, false, true, t => { if (t > 1) most = MathF.Max(most, G.Dist(b.f.palm[1], b.p.pos + b.arm[1])); float q = MathF.Sin(t * 15f); b.arm[1] = V(0.10f + 0.25f * q, 1.3f, -0.45f); b.c.hands[1].turn = new Basis(G.Up, -1.0f * q); if (t > 1) { bent = MathF.Max(bent, MathF.Abs(G.Dist(b.f.Butt(1), b.f.Tip(1)) - len)); } });
                    float still = 0; Hold(b, 0.6f, false, true, t => { b.arm[1] = V(0.1f, 1.3f, -0.45f); b.c.hands[1].turn = Basis.Identity; if (t > 0.45f) still = MathF.Max(still, G.Dist(b.f.palm[1], b.p.pos + b.arm[1])); });
                    late.Add(most); straight &= bent < 0.002f && still < 0.01f; lag += $" {k} {hz:0} Hz: {most * 100:0.0} cm late, {still * 100:0.0} cm at rest, bent {bent * 1000:0} mm;";
                }
                Ok(straight && late[0] < late[4] && late[2] < late[4] && MathF.Abs(late[0] - late[1]) < 0.02f && MathF.Abs(late[4] - late[5]) < 0.03f && late[0] < 0.06f, "weapons: a shield comes later than a baton, both end up in your hand, and a minute of swinging bends nothing", lag);
            }
            {   // Their blows are their real arms and weapons: what you do about them.
                float hurt = 0; int gone = 0; (int blows, int hits, int clang, int open) Bout(FoeKind kind, float hz, FoeKind? mine, Action<Boxer, Foe, bool> act)
                {
                    int blows = 0, hits = 0, clang = 0, open = 0; float sum = 0; for (uint seed = 1; seed <= 3; seed++)
                    {
                        Boxer b; if (mine != null) { b = New(mine.Value, 3f, out Foe thief); Take(b, thief); b.f.foes.Clear(); } else { b = new Boxer(false, seed); b.f.pure = true; b.f.tempo.left = 0; } b.f.wits = true; b.hz = hz; Thing club = b.f.hold[1]; int lost = 0;
                        Foe e = b.f.Add(kind, b.p.pos + V(0, 0, -3f), MathF.PI); Mood m = e.mood; int c0 = b.Count(Hit.Clang), o0 = b.Count(Hit.Dodge);
                        Hold(b, 15f, false, mine != null, t => { if (b.f.focus < 100) { hits++; sum += 100 - b.f.focus; } b.f.focus = 100; if (e.mood == Mood.Strike && m != Mood.Strike) blows++; if (club != null && b.f.hold[1] == null) { lost++; b.f.hold[1] = club; club.mine = true; } act(b, e, e.locked && e.Attacking); m = e.mood; }); gone += lost; clang += b.Count(Hit.Clang) - c0; open += b.Count(Hit.Dodge) - o0;
                    }
                    hurt = sum / MathF.Max(1, hits); return (blows, hits, clang, open);
                }
                Action<Boxer, Foe, bool> Off(Func<Boxer, Foe, Vector3> where) { Boxer who = null; Vector3 at = V(0, 0, 0), to = at; bool was = false; return (b, e, now) => { if (who != b) { who = b; at = to = V(0, 0, 0); was = false; } if (now && !was) to = where(b, e) + to; if (!now && to.y < 0) to.y = 0; was = now; at = Vector3.MoveTowards(at, to, 2.4f / b.hz); b.c.head = V(0, 1.65f, 0) + at; }; }
                Vector3 From(Boxer b, Foe e) { Vector3 d = b.f.head - e.pos; d.y = 0; return G.Norm(d); }
                Action<Boxer, Foe, bool> Aside(float far) => Off((b, e) => { Vector3 d = From(b, e), x = V(d.z, 0, -d.x) * far, own = b.c.head - V(0, 1.65f, 0); return G.Len(own + x) < G.Len(own - x) ? x : x * -1f; });
                foreach (float hz in new[] { 72f, 120f })
                {
                    string how2 = ""; bool stand = true, away = true, bare = true, block = true, weak = true; foreach (FoeKind kind in new[] { FoeKind.Runner, FoeKind.Baton, FoeKind.Shield })
                    {
                        var q = Bout(kind, hz, null, (b, e, s) => { }); float full = hurt; stand &= q.hits >= q.blows * 0.9f && q.blows > 8; how2 += $" {kind}: still {q.hits} of {q.blows}, {full:0} each;";
                        q = Bout(kind, hz, null, Aside(0.08f)); stand &= q.hits >= q.blows * 0.8f; how2 += $" 8 cm {q.hits} of {q.blows};";
                        q = kind == FoeKind.Baton ? Bout(kind, hz, null, Off((b, e) => V(0, -0.5f, 0))) : Bout(kind, hz, null, Aside(0.45f)); away &= q.hits <= q.blows * 0.1f && q.open >= q.blows * 0.7f; how2 += $" {(kind == FoeKind.Baton ? "ducked" : "aside")} {q.hits} of {q.blows}, {q.open} openings;";
                        q = Bout(kind, hz, null, (b, e, s) => { b.arm[0] = V(-0.08f, 1.55f, -0.38f); b.arm[1] = V(0.08f, 1.55f, -0.38f); }); bare &= q.hits >= q.blows * 0.9f && q.clang == 0; how2 += $" empty hands up {q.hits} of {q.blows};";
                        q = Bout(kind, hz, FoeKind.Shield, (b, e, s) => { b.arm[1] = V(0, 1.45f, -0.40f); b.c.hands[1].turn = Basis.Identity; }); block &= q.hits <= q.blows * 0.1f && q.clang >= q.blows * 0.9f; how2 += $" shield up {q.hits} of {q.blows}, {q.clang} clangs;";
                        q = Bout(kind, hz, null, (b, e, s) => { if (e.mood == Mood.Strike && e.t < 1.5f / hz) e.body.Hit(e.body.p[Flesh.ELB + (kind == FoeKind.Shield ? 0 : kind == FoeKind.Baton ? 1 : e.side)], V(5, 3, 0), 0.9f); }); weak &= q.hits * hurt < 0.7f * q.blows * full; how2 += $" arm hit {q.hits} of {q.blows}, {hurt:0} each;";
                    }
                    var c = Bout(FoeKind.Baton, hz, FoeKind.Baton, (b, e, s) => { b.arm[1] = V(0, 1.28f, -0.40f); b.c.hands[1].turn = new Basis(G.Right, 1.45f); }); block &= c.hits <= c.blows * 0.1f && c.clang >= c.blows * 0.9f && gone >= c.blows;
                    Ok(stand, $"real blows, {hz:0} Hz: stand there, or move your head a hand's width, and you get hit", how2); Ok(away, $"real blows, {hz:0} Hz: a step across him beats a fist and a shield, down beats a baton, and then he is open", ""); Ok(bare, $"real blows, {hz:0} Hz: empty hands stop nothing", ""); Ok(block, $"real blows, {hz:0} Hz: a shield or a baton you hold up stops what meets it, once, and is gone", $"baton on baton {c.clang} of {c.blows}"); Ok(weak, $"real blows, {hz:0} Hz: hit his arm in the swing and there is little left of it", "");
                }
                {   // On hard, and you need a moment to see it coming; or you hit him first.
                    string how2 = ""; bool ok = true, first = true; foreach (FoeKind kind in new[] { FoeKind.Runner, FoeKind.Baton, FoeKind.Shield }) foreach (float slow in new[] { 0.15f, 0.3f })
                    {
                        float since = 0; var move = kind == FoeKind.Baton ? Off((b, e) => V(0, -0.5f, 0)) : Aside(0.45f); var q = Bout(kind, 72f, null, (b, e, now) => { b.f.level = 2; since = now ? since + 1 / 72f : 0; move(b, e, since > slow); }); ok &= q.blows > 8 && q.hits <= q.blows * 0.1f; how2 += $" {kind} {slow * 1000:0} ms late: hit {q.hits} of {q.blows};";
                    }
                    int tries = 0; float at = -1; Boxer who = null; var z = Bout(FoeKind.Runner, 72f, null, (b, e, now) => { b.f.level = 2; e.health = 60; if (who != b) { who = b; at = -1; } if (now && e.mood == Mood.Wind && at < 0) { at = b.t; tries++; } if (at >= 0 && b.t - at > 1.2f) at = -1; Vector3 face = e.body.p[Flesh.HEAD] - b.p.pos; b.arm[1] = Vector3.MoveTowards(b.arm[1], at >= 0 && b.t - at < 0.35f ? face + G.Norm(face - V(0.2f, 1.4f, -0.1f)) * 0.08f : V(0.2f, 1.4f, 0.02f), 5.5f / 72); }); first = tries > 5 && z.hits <= tries * 0.1f;
                    Ok(ok, "real blows, on hard: up to 0.3 s after he has picked his spot you can still get out of the way", how2); Ok(first, "real blows, on hard: hit him first and his blow never comes", $"{tries} tries, hit {z.hits}");
                }
                {   // Somebody ends up in the way of a friend's baton.
                    int own = 0; Fight.trace = s => { if (s.StartsWith("hits his own")) own++; }; for (uint seed = 1; seed <= 4; seed++) { var b = new Boxer(false, seed); b.f.pure = b.f.wits = true; b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Baton, V(0, 0, -1.2f), MathF.PI), m = b.f.Add(FoeKind.Runner, V(0.75f, 0, -0.75f), MathF.PI); m.still = true; b.Go(10f, t => { b.f.focus = 100; m.cool = 99; m.health = 60; if (e.mood == Mood.Wind && m.Up) { Vector3 d = b.f.head - e.pos; d.y = 0; m.pos = e.pos + new Basis(G.Up, e.side == 1 ? -0.7f : 0.7f) * G.Norm(d) * 0.85f; } }); } Fight.trace = null; Ok(own >= 1, "real blows: a baton swung through a friend hits the friend", $"{own} times in 40 s");
                }
            }
                foreach (float hz in new[] { 72f, 120f })
                {   // Swung from the wrist and the shoulder, side to side.
                    var b = New(FoeKind.Baton, 3f, out Foe thief); Take(b, thief); Thing club = b.f.hold[1]; b.f.foes.Remove(thief); Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -1.15f), MathF.PI); e.cool = 99; e.still = true; b.hz = hz; float was = 0, deep = 0; int hits = 0, stood = 0; float side = 1; Hold(b, 0.4f, false, true, _ => { b.arm[1] = V(0.45f, 1.3f, -0.45f); b.c.hands[1].turn = new Basis(G.Up, -1.2f); }); string hurt = "";
                    int kept = 0; for (int n = 0; n < 14 && !e.beaten; n++)
                    {
                        if (!e.Up || e.rise < 1) { Hold(b, 0.4f, false, true); n--; if (b.t > 40) break; continue; } was = e.health; int had = b.Count(Hit.Punch); e.cool = 99; Vector3 d = e.pos - b.p.pos; d.y = 0; b.p.Teleport(e.pos - V(0, 0, -1.05f) + V(0, 0.02f, 0));
                        if (b.f.hold[1] == null) { b.f.hold[1] = club; club.mine = true; } Hold(b, 0.22f, false, true, t => { float q = side * (1f - 2f * G.Smooth(0f, 0.2f, t)); b.arm[1] = V(0.30f * q, 1.3f, -0.45f); b.c.hands[1].turn = new Basis(G.Up, -1.2f * q); }); Hold(b, 0.30f, false, true); side = -side; if (b.Count(Hit.Punch) > had) { hits++; if (b.f.hold[1] != null) kept++; hurt += $" {was - e.health:0}"; if (e.Up) stood++; }
                    }
                    Ok(club != null && kept == 0 && e.beaten && hits >= 2 && hits <= 6, $"weapons, {hz:0} Hz: a baton hits harder than a fist, and then it is out of your hand", $"{hits} hits:{hurt}, stood after {stood}, {e.mood}");
                }
                {   // Let go in the swing of it.
                    foreach (float late in new[] { 0f, 0.04f, 0.08f }) { int landed = 0; string say = ""; for (uint seed = 1; seed <= 6; seed++) { var b = New(FoeKind.Baton, 3f, out Foe thief); Take(b, thief); b.f.foes.Remove(thief); Foe e = b.f.Add(FoeKind.Runner, V((seed - 3.5f) * 0.4f, 0, -5f), MathF.PI); e.open = seed % 2 == 0 ? 3f : 0f; e.cool = 99; e.still = true; Hold(b, 0.3f, false, true, _ => b.arm[1] = V(0.2f, 1.5f, -0.1f)); Hold(b, 0.09f, false, true, _ => b.arm[1] += V(0, 0, -6f / 72)); if (late > 0) { Hold(b, late, false, true); Hold(b, 0.02f, false, false); } else Hold(b, 0.02f, false, false, _ => b.arm[1] += V(0, 0, -6f / 72)); bool gone = b.f.hold[1] == null; b.Go(1.2f); if (gone && e.health < e.can.health) landed++; say += $" {e.health:0}"; }
                    Ok(landed == 6 && !say.Contains(" 0"), $"weapons: let go in the swing of it, or {late * 1000:0} ms late, and it flies at him, but it does not finish him", $"{landed} of 6, health left{say}"); }
                }
                {   // It stops at him: no phasing.
                    var b = New(FoeKind.Baton, 3f, out Foe thief); Take(b, thief); b.f.foes.Remove(thief); Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -1.1f), MathF.PI); e.cool = 99; e.still = true; float deep = 0; Hold(b, 1.0f, false, true, t => { b.arm[1] = V(0.5f - 0.5f * MathF.Min(1, t * 1.5f), 1.25f, -0.55f); b.c.hands[1].turn = Basis.Identity; if (b.f.hold[1] == null || !e.Up) return; Vector3 a = b.f.palm[1], z = b.f.hold[1].turn.z * -0.6f; G.Closest(a, a + z, (e.body.p[0] + e.body.p[1]) * 0.5f, (e.body.p[2] + e.body.p[3]) * 0.5f, out Vector3 u, out Vector3 v); deep = MathF.Max(deep, 0.125f - G.Dist(u, v)); });
                    Ok(deep < 0.05f, "weapons: pressed against somebody it stops at him, not in him", $"{deep * 100:0.0} cm inside at most");
                }
            }
            {   // The new rules: only your fists and his weight.
                foreach (bool face in new[] { true, false }) foreach (float hz in new[] { 72f, 120f })
                {
                    int least = 99, most = 0, stood = 0, all = 0; float moved = 0, max = 0; string how = ""; for (uint seed = 1; seed <= 8; seed++)
                    {
                        var b = new Boxer(false, seed) { hz = hz }; b.f.pure = true; b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -0.9f), MathF.PI); e.cool = 99; e.still = true; b.Go(0.4f); int n = 0; bool fell = false;
                        while (!e.beaten && n < 20)
                        {
                            e.cool = 99; if (!e.Up || e.rise < 1) { fell = true; b.Go(0.1f); if (b.t > 60) break; continue; } Vector3 d = e.pos - b.p.pos; d.y = 0; b.p.Teleport(e.pos - G.Norm(d) * 0.85f + V(0, 0.02f, 0)); b.c.look = G.Norm(d); b.Go(0.05f); Vector3 stand = e.pos; int was = b.Count(Hit.Punch);
                            Vector3 to = (face ? e.body.p[Flesh.HEAD] : e.body.Middle + V(0, 0.12f, 0)) - b.p.pos, go = G.Norm(d); int h = n % 2; b.arm[h] = to - go * 0.55f; b.Go(0.12f); To(b, 5.5f, () => b.Count(Hit.Punch) > was, (h, to + go * 0.1f)); if (b.Count(Hit.Punch) > was) n++; b.arm[h] = to - go * 0.55f; b.Go(0.3f, _ => { Vector3 off = e.body.Middle - e.body.Goal; off.y = 0; if (e.Up) max = MathF.Max(max, off.magnitude); }); all++; if (e.Up) { stood++; moved += G.Flat(e.pos - stand); }
                        }
                        least = Math.Min(least, n); most = Math.Max(most, n); if (fell) how += $" {seed} fell first;";
                    }
                    Ok(least >= 4 && most <= 15 && stood > all / 2, $"new rules, {hz:0} Hz, {(face ? "to the face" : "to the body")}: and never mind the marks: four to fifteen good ones, and he mostly keeps his feet until the last", $"{least} to {most} punches, stood after {stood} of {all}, weight up to {max * 100:0} cm out, {moved / Math.Max(1, stood) * 100:0} cm back each{how}");
                }
            }
            {   // A quick combo comes from a hand only half drawn back: that counts too, for less. A hand held out to him does not.
                foreach (float hz in new[] { 72f, 120f }) foreach (float speed in new[] { 5f, 1.4f })
                {
                    int hit = 0, all = 0; float hurt = 0; for (uint seed = 1; seed <= 4; seed++)
                    {
                        var b = new Boxer(false, seed) { hz = hz }; b.f.pure = true; b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -0.9f), MathF.PI); e.cool = 99; e.still = true; b.Go(0.4f);
                        for (int n = 0; n < 4; n++)
                        {
                            e.cool = 99; e.health = e.can.health; Vector3 d = e.pos - b.p.pos; d.y = 0; Vector3 go = G.Norm(d); b.p.Teleport(e.pos - go * 0.85f + V(0, 0.02f, 0)); b.c.look = go; b.Go(0.05f); int was = b.Count(Hit.Punch), h = n % 2;
                            Vector3 to = e.body.Middle + V(0, 0.12f, 0) - b.p.pos; b.arm[h] = to - go * 0.42f; b.Go(0.2f); To(b, speed, () => b.Count(Hit.Punch) > was, (h, to + go * 0.05f)); all++; if (b.Count(Hit.Punch) > was) { hit++; hurt += e.can.health - e.health; } b.arm[h] = to - go * 0.42f; b.Go(0.4f);
                        }
                    }
                    Ok(speed > 2 ? hit == all : hit == 0, $"new rules, {hz:0} Hz, a short one at {speed:0.0} m/s: {(speed > 2 ? "counts" : "is only a touch")}", $"{hit} of {all}, {hurt / Math.Max(1, hit):0.0} each");
                }
            }
            {   // People squeeze everything when they punch. That is a fist: it takes nobody's weapon, takes hold of nobody and shoots no web.
                foreach (FoeKind kind in new[] { FoeKind.Runner, FoeKind.Baton, FoeKind.Gunner, FoeKind.Shield }) foreach (bool trigger in new[] { false, true }) foreach (float early in new[] { 0.15f, 0f })
                {
                    int hit = 0, all = 0, took = 0, webs = 0, held = 0; foreach (float hz in new[] { 72f, 120f }) foreach (bool face in new[] { true, false }) for (uint seed = 1; seed <= 2; seed++)
                    {
                        var b = new Boxer(false, seed) { hz = hz }; b.f.pure = b.f.wits = true; b.f.tempo.left = 0; Foe e = b.f.Add(kind, V(0, 0, -0.9f), MathF.PI); e.cool = 99; e.still = true; b.Go(0.4f);
                        for (int n = 0; n < 4; n++)
                        {
                            e.cool = 99; e.health = e.can.health; if (!e.Up || e.rise < 1) { b.Go(0.5f); if (b.t > 30) break; n--; continue; } Vector3 d = e.pos - b.p.pos; d.y = 0; Vector3 go = G.Norm(d); b.p.Teleport(e.pos - go * 0.85f + V(0, 0.02f, 0)); b.c.look = go; int h = n % 2; b.arm[h] = V(h == 0 ? -0.2f : 0.2f, 1.25f, 0) + go * 0.3f; b.Go(0.35f); int was = b.log.Count(q => q.type == Hit.Punch || q.type == Hit.Clang);
                            Vector3 to = (face ? e.body.p[Flesh.HEAD] : e.body.Middle + V(0, 0.12f, 0)) - b.p.pos + go * 0.1f;
                            void Fist(float _) { b.c.hands[h].reel = true; b.c.hands[h].fire = trigger; Vector3 from = b.p.pos + b.arm[h], way = G.Norm(to - b.arm[h]); b.f.Aim(h, from, way, true); b.c.hands[h].target = SwingLine.Find(b.w, from, way, true, true); if (b.f.hold[h] != null) took++; if (b.f.grip[h] != null) held++; if (b.f.lines[h].state != LineState.Idle || b.p.lines[h].state != LineState.Idle) webs++; }
                            b.Go(early, Fist); b.Go(0.16f, t => { b.arm[h] = Vector3.MoveTowards(b.arm[h], to, 5.5f / b.hz); Fist(t); }); b.Go(0.1f, Fist); b.c.hands[h].fire = b.c.hands[h].reel = false; all++; if (b.log.Count(q => q.type == Hit.Punch || q.type == Hit.Clang) > was) hit++; b.Go(0.3f, _ => b.arm[h] = Vector3.MoveTowards(b.arm[h], V(h == 0 ? -0.2f : 0.2f, 1.25f, 0) + go * 0.3f, 2f / b.hz));
                        }
                    }
                    Ok(hit == all && all >= 24 && took + webs + held == 0, $"new rules, a fist with {(trigger ? "grip and trigger" : "grip")} squeezed {(early > 0 ? "beforehand" : "in the swing")} at a {kind}: a punch, nothing else", $"{hit} of {all} landed, frames with a weapon {took}, a web {webs}, a hold {held}");
                }
            }
            {   // One swing, one hit: the arm on its way back is not another.
                foreach (Swing s in new[] { Swing.Jab, Swing.Right, Swing.Upper }) foreach (float back in new[] { 2.5f, 3f }) foreach (float wait in new[] { 0.05f, 0.5f, 1f })
                {
                    int hits = 0, all = 0; float extra = 0; foreach (float hz in new[] { 72f, 120f }) for (uint seed = 1; seed <= 4; seed++)
                    {
                        var b = new Boxer(false, seed) { hz = hz }; b.f.pure = true; b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -0.85f), MathF.PI); e.cool = 99; e.still = true; b.Go(0.4f);
                        Vector3 at = (s == Swing.Upper ? e.body.Middle : e.body.p[Flesh.HEAD]) - b.p.pos, from = s == Swing.Jab ? V(0.2f, 1.3f, -0.25f) : s == Swing.Right ? at + V(-0.5f, 0, 0.25f) : at + V(0.05f, -0.45f, 0.35f), end = at + G.Norm(at - from) * 0.12f; b.arm[1] = from; b.Go(0.35f);
                        To(b, 5.5f, Never, (1, end)); float hp = e.health; int one = b.Count(Hit.Punch); b.Go(wait, _ => e.cool = 99); To(b, back, Never, (1, from)); b.Go(0.3f); all++; hits += b.Count(Hit.Punch); extra += hp - e.health;
                    }
                    Ok(hits == all, $"new rules, {s}, back at {back:0.0} m/s after {wait:0.00} s: one hit, not two", $"{hits} hits in {all}, {extra:0} damage on the way back");
                }
            }
            // The falls: smooth, on the floor and not in it, and lying still at the end.
            foreach (float hz in new[] { 72f, 120f }) foreach (Swing s in new[] { Swing.Both, Swing.Left, Swing.Right, Swing.Over })
            {
                var b = new Boxer(false) { hz = hz }; b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -1f), MathF.PI); e.cool = 99; b.Go(0.3f); typeof(Fight).GetMethod("Send", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(b.f, new object[] { e, s, 1f });
                float low = 9, t0 = b.t; while (e.mood == Mood.Air && b.t - t0 < 5) { b.Go(1 / hz); for (int j = 0; j < Flesh.N; j++) low = MathF.Min(low, e.body.p[j].y); }
                float time = b.t - t0; b.Go(0.8f); Vector3 rest = e.body.Middle; b.Go(0.7f); float slip = (e.body.Middle - rest).magnitude;
                Ok(low > 0.02f && e.Middle.y < 0.45f && slip < 0.12f && !e.Up && (s == Swing.Over || !e.beaten) && time < 3f, $"at {hz:0} Hz, {s}: he falls by his own weight, onto the floor and not into it, and there he lies", $"lowest {low:0.00} m, {time:0.0} s, moved {slip * 100:0} cm afterwards, {e.mood}, middle at {e.Middle.y:0.00}");
            }
            // From far away, with a fist made: grip and trigger squeezed.
            foreach (float far in new[] { 3f, 5f, 8f }) foreach (int fist in new[] { 0, 1, 2 }) foreach (float hz in new[] { 72f, 120f })
            {
                int went = 0, hit = 0; for (uint seed = 1; seed <= 6; seed++)
                {
                    var b = new Boxer(false, seed) { hz = hz }; b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -far), MathF.PI); e.still = true; e.cool = 99; b.Go(0.3f); int h = (int)seed % 2;
                    void Fist(float _) { if (fist > 0) b.c.hands[h].reel = true; if (fist > 1) b.c.hands[h].fire = true; } b.Go(0.05f, Fist); Vector3 a = b.arm[h], to = V(h == 0 ? -0.05f : 0.05f, 1.45f, -0.85f); b.Go(0.14f, _ => { Fist(0); b.arm[h] = Vector3.MoveTowards(b.arm[h], to, 5.5f / hz); }); b.Go(1.1f); went += Math.Min(1, b.Count(Hit.Lunge)); hit += Math.Min(1, b.Count(Hit.Punch));
                }
                Ok(went == 6 && hit == 6, $"at {hz:0} Hz, {far:0} m away, {(fist == 0 ? "open hand" : fist == 1 ? "grip squeezed" : "grip and trigger squeezed")}: a real punch takes you there and lands", $"{went} of 6 lunged, {hit} landed");
            }
            foreach (float speed in new[] { 2.0f, 3.0f, 5.0f })
            {
                // From a few steps away: reaching out does nothing, a punch takes you there.
                if (speed >= 5) { int off = 0; foreach (float up in new[] { 0f, 0.3f, 0.6f }) foreach (float far in new[] { 3f, 5f }) { var b = new Boxer(true, 3); Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -far), MathF.PI); e.still = true; e.cool = 99; b.Go(0.3f); void Press(float _) { Vector3 from = b.p.pos + b.arm[1], d = G.Norm(V(0, up, -1)); b.c.hands[1].fire = b.c.hands[1].reel = true; b.f.Aim(1, from, d, true); b.c.hands[1].target = SwingLine.Find(b.w, from, d, true, true); } b.Go(0.07f, Press); Vector3 to = V(0.05f, 1.45f, -0.85f); b.Go(0.2f, q => { Press(q); b.arm[1] = Vector3.MoveTowards(b.arm[1], to, speed / 72); }); b.c.hands[1].fire = b.c.hands[1].reel = false; b.Go(0.3f); off += Math.Min(1, b.Count(Hit.Lunge)); } Ok(off == 6, $"a punch at {speed:0.0} m/s with the trigger pulled just before it takes you there all the same", $"{off} of 6"); }
                int went = 0; for (uint seed = 1; seed <= 6; seed++) { var b = new Boxer(false, seed); Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -3), MathF.PI); e.still = true; e.cool = 99; b.Go(0.3f); To(b, speed, Never, (1, V(0.05f, 1.45f, -0.85f))); b.Go(0.3f); went += Math.Min(1, b.Count(Hit.Lunge)); }
                Ok(went == (speed > 4 ? 6 : 0), $"an arm going out at {speed:0} m/s {(speed > 4 ? "is a punch: you lunge" : "is no punch: you stay where you are")}", $"{went} of 6 lunged");
            }
            foreach (float speed in new[] { 4f, 6f })
            {
                // An arm thrown up to web away, close to your body: not an uppercut.
                int went = 0; for (uint seed = 1; seed <= 6; seed++) { var b = new Boxer(false, seed); Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -2), MathF.PI); e.still = true; e.cool = 99; b.arm[1] = V(0.25f, 1.0f, -0.10f); b.Go(0.3f); To(b, speed, Never, (1, V(0.25f, 2.0f, -0.24f))); b.Go(0.3f); went += Math.Min(1, b.Count(Hit.Lunge) + b.Count(Hit.Launch)); }
                Ok(went == 0, $"an arm thrown up at {speed:0} m/s next to somebody is no uppercut", $"{went} of 6 lunged");
            }
            {
                var b = new Boxer(false); b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -5), MathF.PI); e.cool = 99; b.Go(0.2f); for (int k = 0; k < 2; k++) b.Go(0.16f, t => { Vector3 h = b.p.pos + b.arm[1]; b.f.Aim(1, h, G.Norm(e.At(Part.Head) - h), true); b.c.hands[1].reel = t < 0.08f; }); b.c.hands[1].reel = false; b.Go(0.2f); bool blind = e.stun > 2;
                b.p.Teleport(V(e.pos.x, 0.02f, e.pos.z + 0.95f)); b.Go(0.1f); float t0 = b.t; int n = 0; while (b.Count(Hit.Finish) == 0 && n++ < 9) Do(b, e, Swing.Jab, n % 2, 6, 5); float took = b.t - t0; b.Go(4);
                Ok(blind && b.Count(Hit.Finish) == 1 && e.mood == Mood.Out && took < 4 && n <= 4, "web in the face, then the same punch as fast as your arms go: he never sees it coming", $"blind {blind}, {b.Count(Hit.Punch)} hits in {took:0.0} s, {e.mood}");
            }
            {
                var b = new Boxer(false); b.f.tempo.left = 0; Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -0.7f), MathF.PI), by = b.f.Add(FoeKind.Runner, V(1.6f, 0, -1.2f), MathF.PI); by.still = e.still = true; e.cool = by.cool = 99; b.Go(0.2f); for (int i = 0; i < 2; i++) b.arm[i] = e.body.p[Flesh.SHO + (e.body.p[Flesh.SHO].x < e.body.p[Flesh.SHO + 1].x ? i : 1 - i)] - b.p.pos; b.Go(0.05f); foreach (HandInput h in b.c.hands) h.reel = true; b.Go(0.1f, _ => { foreach (HandInput h in b.c.hands) h.reel = true; }); bool both = b.f.grip[0] == e && b.f.grip[1] == e;
                b.Go(0.35f, _ => { foreach (HandInput h in b.c.hands) h.reel = true; for (int i = 0; i < 2; i++) b.arm[i] = Vector3.MoveTowards(b.arm[i], V(i == 0 ? -0.2f : 0.2f, 0.5f, -0.6f), 4 / 72f); }); b.Go(2, _ => by.cool = 99); foreach (HandInput h in b.c.hands) h.reel = false;
                Ok(both && e.mood == Mood.Out && b.Count(Hit.Finish) == 1, "both hands on somebody and down: through the floor", $"held {both}, {e.mood} {e.health:0} left, floor shook {b.Count(Hit.Ground)} times");
            }
            {
                var b = new Boxer(false); var them = new List<Foe>(); for (int k = 0; k < 6; k++) { float a = k * G.Tau / 6; Foe q = b.f.Add(k == 5 ? FoeKind.Loader : FoeKind.Runner, V(MathF.Sin(a) * 3, 0, -MathF.Cos(a) * 3)); q.cool = 99; q.still = true; them.Add(q); } b.Go(0.3f); b.f.tempo.left = 100; b.c.head = V(0, 1.0f, 0); b.Go(0.2f, _ => { foreach (Foe q in them) q.cool = 99; }); To(b, 2, Never, (0, V(-0.2f, 1.0f, -0.35f)), (1, V(0.2f, 1.0f, -0.35f))); To(b, 4, Never, (0, V(-0.2f, 0.25f, -0.35f)), (1, V(0.2f, 0.25f, -0.35f))); bool went = b.Count(Hit.Quake) == 1; int down = them.Count(q => !q.Up);
                Ok(went && down >= 5 && b.f.tempo.left < 20, "focus full and both fists into the floor: everybody around you goes up", $"{down} of 6 off their feet, focus {b.f.tempo.left:0}");
            }
            {
                // Arms all over the place, for a minute, with three of them round you: luck must not look like skill.
                int turned = 0, came = 0, ended = 0, hits = 0; for (uint seed = 1; seed <= 16; seed++)
                {
                    var b = new Boxer(false, seed); b.f.wits = true; var r = new Random((int)seed); for (int k = 0; k < 3; k++) b.f.Add(FoeKind.Runner, V(k - 1, 0, -2.5f), MathF.PI).Turn(Mood.Fight); var to = new[] { Home[0], Home[1] };
                    b.Go(20, _ => { b.f.focus = 100; foreach (Foe q in b.f.foes) if (q.mood != Mood.Out) q.health = MathF.Max(q.health, 40); for (int i = 0; i < 2; i++) { if (G.Dist(b.arm[i], to[i]) < 0.02f) to[i] = V((float)r.NextDouble() * 1.0f - 0.5f, 0.9f + (float)r.NextDouble() * 0.9f, -0.15f - (float)r.NextDouble() * 0.6f); b.arm[i] = Vector3.MoveTowards(b.arm[i], to[i], 4.5f / 72); } });
                    turned += b.Count(Hit.Counter); came += b.Count(Hit.Warn); ended += b.Count(Hit.Finish); hits += b.Count(Hit.Punch);
                }
                Ok(turned < came * 0.5f, "arms all over the place: most blows are not turned round by luck", $"{turned} of {came} turned, {hits} hits, {ended} finishers in 320 s");
            }
            foreach (int many in new[] { 3, 4 })
            {
                // A fight the way it is meant: mix it up, turn round what shows blue, on to the next.
                float worst = 0; int won = 0, taken = 0, turned = 0, ended = 0, best = 0, warned = 0; for (uint seed = 1; seed <= 6; seed++)
                {
                    var b = new Boxer(false, seed); b.f.wits = true; b.f.tempo.left = 30; for (int k = 0; k < many; k++) b.f.Add(FoeKind.Runner, V((k - 1) * 1.6f, 0, -5), MathF.PI).Turn(Mood.Fight); float t0 = b.t; int hand = 1, k0 = 0;
                    while (b.f.Left > 0 && !b.f.lost && b.t - t0 < 60)
                    {
                        Foe blue = b.f.foes.FirstOrDefault(q => q.parry); best = Math.Max(best, b.f.combo);
                        if (blue != null) { b.Go(0.2f); int to = b.f.SideOf(blue); var side = V(-b.c.look.z, 0, b.c.look.x); To(b, 5.5f, Never, (to > 0 ? 1 : 0, side * (to * 0.62f) + b.c.look * 0.12f + G.Up * 1.4f)); if (b.f.turn != null) { Vector3 q = b.f.turn.Middle - b.f.head; q.y = 0; b.c.look = G.Norm(q); b.f.turn = null; } To(b, 4, Never, (0, V(-b.c.look.z, 0, b.c.look.x) * -0.22f + G.Up * 1.25f + b.c.look * 0.3f), (1, V(-b.c.look.z, 0, b.c.look.x) * 0.22f + G.Up * 1.25f + b.c.look * 0.3f)); continue; }
                        Foe e = b.f.mark ?? b.f.locked ?? b.f.foes.Where(q => q.mood != Mood.Out).OrderBy(q => q.Up ? G.Dist(q.pos, b.p.pos) : 99).First(); Vector3 w = e.Middle - b.f.head; w.y = 0; b.c.look = G.Norm(G.Lerp(b.c.look, G.Norm(w), 0.5f)); b.c.move = Vector3.zero;
                        if (!e.Up || (b.f.near == false && G.Len(w) > 1.2f) || e != b.f.locked) { b.c.move = G.Len(w) > 1.3f ? G.Norm(w) : Vector3.zero; b.Go(0.05f); b.c.move = Vector3.zero; continue; }
                        Do(b, e, Mix(k0++), hand = 1 - hand, 6, 4);
                    }
                    if (b.f.Left == 0) won++; worst = MathF.Max(worst, b.t - t0); taken += b.Count(Hit.Hurt); turned += b.Count(Hit.Counter); ended += b.Count(Hit.Finish); warned += b.Count(Hit.Warn);
                }
                Ok(won == 6 && ended >= many * 3 && turned >= 6, $"{many} of them, the way it is meant: every fight won", $"{won} of 6, at most {worst:0} s, {warned} attacks, {turned} turned round, {taken} landed, {ended} finishers, best combo {best}");
            }
        }
    }
}
