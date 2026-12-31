// The string: one mark after the other, the end that is yours, and the one who comes from the side: dotnet run -c Release -- rhythm
using System;
using System.Collections.Generic;
using System.Linq;
using Duskline;
using UnityEngine;

namespace DusklineChecks
{
    public static class Rhythm
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static readonly Vector3[] Home = { V(-0.22f, 1.25f, -0.3f), V(0.22f, 1.25f, -0.3f) };

        static float _follow;
        static Boxer New(uint seed, float hz, int level = 1) { var b = new Boxer(false, seed) { hz = hz }; b.f.pure = true; b.f.level = level; b.f.tempo.left = 0; return b; }
        /// Somebody who walks up to you, as they do in the game.
        static Foe Man(Boxer b, Vector3 at, FoeKind k = FoeKind.Runner) { Foe e = b.f.Add(k, at, MathF.PI); e.cool = 99; return e; }
        static void Look(Boxer b, Foe e) { Vector3 d = e.Middle - b.f.head; d.y = 0; b.c.look = G.Norm(d); }
        /// Fists back where they belong, seen from where you look.
        static void Ready(Boxer b, float sec = 0.12f) { Vector3 d = b.c.look, s = V(-d.z, 0, d.x); b.Go(sec, _ => { for (int i = 0; i < 2; i++) b.arm[i] = Vector3.MoveTowards(b.arm[i], s * Home[i].x + G.Up * Home[i].y + d * 0.3f, 3 / b.hz); }); }
        /// A curved, careless swing: out of the shoulder, off by a hand, never along a ruler.
        static void Swipe(Boxer b, Foe e, Swing s, Random r, float speed)
        {
            Look(b, e); Vector3 d = b.c.look, side = V(-d.z, 0, d.x); float N(float a) => ((float)r.NextDouble() - 0.5f) * 2 * a; Vector3 At(float x, float y, float z) => side * (x + N(0.05f)) + G.Up * (y + N(0.06f)) + d * (z + N(0.04f));
            if (s == Swing.Both || s == Swing.Web) { Combos.Do(b, e, s, 1, speed); if (s == Swing.Web) b.Go(0.9f, _ => { if (!e.Up) Look(b, e); }); return; }
            (int i, Vector3 a, Vector3 m, Vector3 z) q = s switch
            {
                Swing.Left => (1, At(0.42f, 1.40f, 0.34f), At(0.20f, 1.48f, 0.66f), At(-0.30f, 1.55f, 0.60f)), Swing.Right => (0, At(-0.42f, 1.40f, 0.34f), At(-0.20f, 1.48f, 0.66f), At(0.30f, 1.55f, 0.60f)),
                Swing.Upper => (1, At(0.16f, 0.90f, 0.36f), At(0.10f, 1.20f, 0.62f), At(0.02f, 1.72f, 0.66f)), Swing.Over => (1, At(0.16f, 1.90f, 0.30f), At(0.08f, 1.75f, 0.60f), At(0, 1.22f, 0.66f)),
                _ => (_jab = 1 - _jab, At(_jab == 0 ? -0.2f : 0.2f, 1.30f, 0.28f), At(_jab == 0 ? -0.12f : 0.12f, 1.42f, 0.50f), At(0, 1.50f, 0.74f))
            };
            float l1 = G.Dist(b.arm[q.i], q.a); b.Go(l1 / 2.6f, _ => b.arm[q.i] = Vector3.MoveTowards(b.arm[q.i], q.a, 2.6f / b.hz)); Vector3 from = b.arm[q.i]; float len = G.Dist(from, q.m) + G.Dist(q.m, q.z), sec = len / speed;
            b.Go(sec, t => { float k = MathF.Min(1, (t + 1 / b.hz) / sec); b.arm[q.i] = G.Lerp(G.Lerp(from, q.m, k), G.Lerp(q.m, q.z, k), k); }); Ready(b, 0.22f);
        }
        static int _jab; const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        /// Is he in one of the short moves, or has he just come out of it?
        static bool _spun(Boxer b, Foe e) => e.act != null && e.act.stays || e.mood == Mood.Reel && e.struck > 1f;
        /// Both fists at whoever is wrapped up like a bag, as fast as a person can: until he goes. How many of them counted.
        public static int Flurry(Boxer b, Foe e, float speed = 5f, bool shut = false)
        {          // shut: both buttons squeezed, as you make a fist
            void Fist() { if (shut) for (int k = 0; k < 2; k++) b.c.hands[k].fire = b.c.hands[k].reel = true; }
            for (int k = 0; k < 40 && e.act != null && b.f.Bag != e; k++) b.Go(0.02f); int n = 0; for (int i = 1; b.f.Bag == e && n < 30; i = 1 - i) { n++; Vector3 d = G.Norm(V(e.Middle.x - b.f.head.x, 0, e.Middle.z - b.f.head.z)), s = V(-d.z, 0, d.x); int q = i; float m = q == 0 ? -1 : 1; Vector3 shoulder = s * (0.18f * m) + G.Up * 1.42f, to = shoulder + G.Limit(e.body.p[Flesh.HEAD] - b.p.pos + d * 0.05f - shoulder, 0.62f), home = s * (0.2f * m) + G.Up * 1.35f + d * 0.3f; for (int w = 0; w < 40 && G.Dist(b.arm[q], to) > 0.02f && b.f.Bag == e; w++) b.Go(1 / b.hz, _ => { Fist(); b.arm[q] = Vector3.MoveTowards(b.arm[q], to, speed / b.hz); b.arm[1 - q] = Vector3.MoveTowards(b.arm[1 - q], s * (-0.2f * m) + G.Up * 1.35f + d * 0.3f, speed / b.hz); }); }
            if (shut) for (int k = 0; k < 2; k++) b.c.hands[k].fire = b.c.hands[k].reel = false; return e.bagged;
        }
        static Swing Free(int k) => (k % 4) switch { 0 => Swing.Jab, 1 => Swing.Left, 2 => Swing.Upper, _ => Swing.Right };

        /// The big moves, one by one, on somebody of this kind.
        static void Moves(Action<bool, string, string> Ok, Act[] all, FoeKind kind)
        {
            bool big = kind == FoeKind.Loader;
            foreach (float hz in new[] { 72f, 120f }) foreach (Act a in all)
            {
                float low = 9, stretch = 0, fast = 0, near = 9, moved = 0, last = 0, clear = 9; int went = 0, lies = 0, webs = 0, hit = 0, alive = 0; string say = ""; foreach (float side in new[] { 1f, -1f })
                {
                    Boxer b = New(3, hz); Foe e = Man(b, V(0, 0, big ? -1.25f : -0.95f), kind), g = Man(b, V(big ? 1.6f : a.name == "Carousel" || a.name == "Hammer" ? 0 : 0.1f, 0, -2.9f)); g.still = true; b.Go(0.4f); if (a.air) { b.f.due = Swing.Any; Combos.Do(b, e, Swing.Jab, 1); b.f.due = Swing.Upper; b.f.ask = 1; Swipe(b, e, Swing.Upper, new Random(3), 5.2f); b.Up(); b.Go(0.5f); if (b.f.up != e) { say += " not up;"; continue; } }
                    Vector3 you = b.p.pos, look = b.c.look; if (!a.stays) { e.health = 0; e.beaten = true; } b.log.Clear(); b.f.final = !a.stays; if (!b.f.Perform(a, e, side, b.p)) { say += " no room;"; continue; } went++; Vector3[] was = e.body.p.ToArray(); bool web = false; Action<float> each = t => { if (e.act == null) return; for (int k = 0; k < Flesh.N; k++) { low = MathF.Min(low, e.body.p[k].y); if (t > 0.12f) near = MathF.Min(near, G.Dist(e.body.p[k], b.f.head)); fast = MathF.Max(fast, G.Dist(was[k], e.body.p[k]) * hz); was[k] = e.body.p[k]; } if (t > 0.12f && low > 0.2f) for (int s = 0; s < 2; s++) stretch = MathF.Max(stretch, MathF.Max(MathF.Abs(G.Dist(e.body.p[Flesh.KNEE + s], e.body.p[Flesh.FOOT + s]) / (0.4554f * e.Scale) - 1), MathF.Abs(G.Dist(e.body.p[Flesh.SHO + s], e.body.p[Flesh.ELB + s]) / (0.29f * e.Scale) - 1))); moved = MathF.Max(moved, a.air ? G.Flat(b.p.pos - you) : G.Dist(b.p.pos, you)); web |= b.f.on.Any(q => q == e); };
                    if (a.bag > 0) { for (int k = 0; k < 60 && b.f.Bag != e; k++) b.Go(1 / hz, each); Flurry(b, e); Ready(b, 0.05f); was = e.body.p.ToArray(); } b.Go(a.length + 0.02f, each);
                    Vector3 d = e.body.Middle - b.f.head; d.y = 0; last = MathF.Max(last, G.Len(d)); clear = MathF.Min(clear, G.Dot(G.Norm(d), look)); if (web) webs++; if (g.kicked > 0 || !g.Up) hit++; if (!g.beaten && g.health >= 1) alive++; b.Go(3f, _ => { foreach (Vector3 q in e.body.p) low = MathF.Min(low, q.y); }); if (a.stays ? e.Up && !e.beaten && last < (big ? 2f : 1.5f) : e.mood == Mood.Out && e.fate != Fate.None) lies++; else say += $" {e.mood};";
                }
                Ok(went == 2 && lies == 2 && low > 0.02f && near > 0.30f && stretch < 0.03f && fast < 75 && moved < 0.05f && alive == 2 && (webs == 2 || a.webs.Length == 0) && clear > 0.3f, $"big move {a.name}, {a.length:0.0} s, {hz} Hz", $"lowest joint {low:0.00} m, nearest to your eyes {near:0.00} m, fastest {fast:0} m/s, bones off by {stretch * 100:0}%, you moved {moved:0.00} m, ends {last:0.0} m away, knocked over {hit} of 2 who stood there, webs {webs}{say}");
            }
        }

        /// The big one, all the way through: his own strings, off with his helmet, over like a tree, and three ways to end him.
        public static void Giant(Action<bool, string, string> Ok)
        {
            Moves(Ok, Act.Big, FoeKind.Loader);
            foreach (int level in new[] { 0, 1, 2 })
            {
                int done = 0, helmet = 0, timber = 0, stood = 0, runs = 6, least = 999, most = 0; float shortest = 999, longest = 0; var ends = new HashSet<string>(); var short_ = new HashSet<string>(); var strings = new HashSet<string>(); string say = "";
                for (uint seed = 1; seed <= runs; seed++)
                {
                    Boxer b = New(seed, 72, level); b.f.wits = true; var seen = (Dictionary<Act, int>)typeof(Fight).GetField("_done", F).GetValue(b.f); if (seed % 3 > 0) seen[Act.Demolish] = 1; if (seed % 3 > 1) seen[Act.Wrecker] = 1; Fight.trace = s => { if (s.StartsWith("big move: ")) short_.Add(s.Substring(10, s.IndexOf(',') - 10)); }; Foe e = Man(b, V(0, 0, -1.25f), FoeKind.Loader); b.Go(0.4f); var r = new Random((int)seed); int n = 0; float t0 = b.t; bool off = false, tree = false, fell = false; Combos.Do(b, e, Swing.Jab, 1);
                    while (n < 90 && !e.beaten)
                    {
                        e.cool = 99; if (e.act != null) { if (e.act == Act.Helmet) off = true; else if (e.act == Act.Timber) tree = true; while (e.act != null) b.Go(0.05f); b.Go(0.15f); continue; }
                        if (!e.Up) { fell = true; b.Go(0.2f); continue; } if (b.f.Cue != e) { b.Go(0.05f); if (b.t - t0 > 120) break; if (b.f.due == Swing.Any) Combos.Do(b, e, Swing.Jab, 1); continue; }
                        b.Go(0.2f); Swipe(b, e, b.f.next == Swing.Last ? Free((int)seed) : b.f.next, r, 5.7f); n++;
                    }
                    if (e.act != null) ends.Add(e.act.name); if (e.act != null && e.act.bag > 0) { int ten = Flurry(b, e, 5f, seed % 2 == 0); if (ten != 10) say += $" {seed}: {ten} of ten;"; } float took = b.t - t0; b.Go(5f); foreach (string q in b.f.tunes) strings.Add(q);
                    if (off && !e.gear) helmet++; if (tree) timber++; if (!fell) stood++; if (e.mood == Mood.Out && e.beaten) done++; else say += $" {seed}: {e.mood}, {e.health:0} left;"; least = Math.Min(least, n); most = Math.Max(most, n); shortest = MathF.Min(shortest, took); longest = MathF.Max(longest, took);
                }
                Ok(done == runs && helmet == runs && timber == runs && stood == runs && ends.Count == 3 && short_.Count == Act.Big.Length && least >= 14 && most <= 45, $"the big one, level {level}: his own strings, his helmet, over like a tree, and an end of his own", $"{done} of {runs} beaten, helmet {helmet}, tree {timber}, {stood} never off his feet in between; {least} to {most} marks, {shortest:0} to {longest:0} s; ends {string.Join(" ", ends)}; all of them {string.Join(" ", short_)}; strings {string.Join(" ", strings)}{say}");
            }
            Fight.trace = null;
            {
                // His helmet goes past you and back into his face, and never through your head.
                Boxer b = New(2, 72); Foe e = Man(b, V(0, 0, -1.25f), FoeKind.Loader); b.Go(0.4f); b.f.Perform(Act.Helmet, e, 1, b.p); float close = 99, back = 99; int seen = 0; b.Go(1.1f, _ => { Thing l = (Thing)typeof(Foe).GetField("lid", F).GetValue(e); if (l == null) return; seen++; close = MathF.Min(close, G.Dist(l.pos, b.f.head)); back = G.Dist(l.pos, e.body.p[Flesh.HEAD]); });
                Ok(seen > 30 && close > 0.45f && close < 1.2f && back < 0.3f && !e.gear, "his helmet: past you, and back into his face", $"{seen} frames in the air, {close:0.00} m from your eyes at the nearest, {back:0.00} m from his head at the end");
            }
        }

        public static void Run(Action<bool, string, string> Ok)
        {
            // A comment in the middle of a long line switches off all that comes after it, and nothing says so.
            var dead = new List<string>(); foreach (string file in System.IO.Directory.GetFiles(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../Assets/Duskline/Scripts"), "*.cs", System.IO.SearchOption.AllDirectories)) { int n = 0; foreach (string row in System.IO.File.ReadAllLines(file)) { n++; string bare = System.Text.RegularExpressions.Regex.Replace(row, "\"([^\"\\\\]|\\\\.)*\"", ""); int at = bare.IndexOf("//"); if (at > 0 && bare.Substring(0, at).Trim() != "" && System.Text.RegularExpressions.Regex.IsMatch(bare.Substring(at), @"\w\(.*\).*;\s*\}*\s*$")) dead.Add(System.IO.Path.GetFileName(file) + ":" + n); } }
            Ok(dead.Count == 0, "no code hides behind a comment", dead.Count == 0 ? "" : string.Join(" ", dead));
            foreach (float hz in new[] { 72f, 90f })
            {
                // Follow the marks on a man who walks about: he stays on his feet until the star, and the star is the end of him. On hard he takes a few more.
                foreach (int level in new[] { 1, 2 })
                {
                    int runs = 0, whole = 0, early = 0, acts = 0; float swings = 0, longest = 0; var asked = new Dictionary<Swing, int>(); var strings = new HashSet<string>(); var moves = new HashSet<string>(); string same = ""; var r = new Random(3); string lost = "";
                    for (uint seed = 1; seed <= 24; seed++)
                    {
                        Boxer b = New(seed, hz, level); Foe e = Man(b, V(((int)seed % 3 - 1) * 0.6f, 0, -1.6f)); Man(b, V(9, 0, 9)).still = true; b.Go(0.5f, _ => Look(b, e)); runs++; float t0 = b.t; Swing last = Free((int)seed); bool fell = false; int n = 0; string all = "";
                        while (b.Count(Hit.Ending) == 0 && n++ < 24) { for (int w = 0; w < 24 && b.f.Cue != e && b.f.due != Swing.Any; w++) { Look(b, e); b.Go(0.05f); } if (!e.Up && b.f.next != Swing.Web) { fell = true; break; } Swing s = b.f.next; all += s.ToString()[0]; if (s != Swing.Any && s != Swing.Last) asked[s] = asked.TryGetValue(s, out int c) ? c + 1 : 1; Swipe(b, e, s == Swing.Any ? Swing.Jab : s == Swing.Last ? last : s, r, 5.2f); swings++; }
                        strings.Add(all); if (fell) { early++; lost += $" {seed}:{all};"; } if (b.Count(Hit.Ending) == 0) continue; whole++; longest = MathF.Max(longest, b.t - t0); if (e.act != null) { acts++; moves.Add(e.act.name); if (e.act.bag > 0) Flurry(b, e); } b.Go(3.5f); if (e.mood != Mood.Out || !e.beaten) same += $" {seed} still {e.mood};";
                    }
                    if (level == 1) _follow = MathF.Max(_follow, swings / runs); Ok(whole >= runs - 1 && early == 0 && acts == whole && same == "" && swings / runs < 11, $"follow the marks, {hz} Hz{(level == 2 ? ", on hard" : "")}: on his feet to the star, then one of the big moves, and he stays down", $"{whole} of {runs} to the star, {early} fell before it{lost}, {swings / runs:0.0} swings each, slowest {longest:0.0} s, {acts} big moves ({string.Join(", ", moves)}){same}");
                    Ok(strings.Count >= 18 && !asked.ContainsKey(Swing.Over) && new[] { Swing.Jab, Swing.Left, Swing.Right, Swing.Upper, Swing.Both, Swing.Web }.All(asked.ContainsKey) && moves.Count >= 3, $"no two strings alike, {hz} Hz{(level == 2 ? ", on hard" : "")}: every kind of mark, and never one from above", $"{strings.Count} different ones in {runs}; {string.Join(", ", asked.OrderBy(q => q.Key).Select(q => $"{q.Key} {q.Value}"))}");
                }

                // Both fists, and he goes back; a web, and he is on his feet in front of you again.
                {
                    int back = 0, home = 0, stood = 0; float far = 0, sec = 0; string say = ""; for (uint seed = 1; seed <= 12; seed++)
                    {
                        Boxer b = New(seed, hz, (int)seed % 3); Foe e = Man(b, V(0, 0, -1.0f)); b.Go(0.4f); Look(b, e); Combos.Do(b, e, Swing.Jab, 1); b.f.due = Swing.Both; b.f.ask = 1; Combos.Do(b, e, Swing.Both); b.Go(0.25f); float d = G.Flat(e.Middle - b.f.head); far = MathF.Max(far, d); if (b.Count(Hit.Along) < 1) { say += $" {seed}: no;"; continue; } back++; b.f.due = Swing.Web;
                        Combos.Do(b, e, Swing.Web); float t0 = b.t; bool up = false; b.Go(1.6f, _ => { if (!up && e.Up) { up = true; sec = MathF.Max(sec, b.t - t0); } }); if (!up) { say += $" {seed}: {e.mood} at {G.Flat(e.Middle - b.f.head):0.0} m;"; continue; } home++; float g = G.Flat(e.Middle - b.f.head); if (e.Up && g > 0.6f && g < 1.7f) stood++; else say += $" {seed}: {e.mood} {g:0.0} m;";
                    }
                    Ok(back >= 11 && home >= back - 1 && stood >= home - 1, $"both fists and a web, {hz} Hz: off he goes, and back on his feet in front of you", $"{back} of 12 sent off, {home} came back, {stood} stood there; {far:0.0} m at most, {sec:0.0} s for the slowest{say}");
                }

                // Up with him: the marks go on up there, and the star sends him all the way down.
                {
                    int rose = 0, done = 0, low = 0; float n = 0; var moves = new HashSet<string>(); string say = ""; var r = new Random(8); for (uint seed = 1; seed <= 12; seed++)
                    {
                        Boxer b = New(seed, hz, 1 + (int)seed % 2); Foe e = Man(b, V(0, 0, -1.0f)); Man(b, V(9, 0, 9)).still = true; b.Go(0.4f); Look(b, e); Combos.Do(b, e, Swing.Jab, 1); b.f.due = Swing.Upper; b.f.ask = 1; Swipe(b, e, Swing.Upper, r, 5.2f); if (b.f.Riding != e) { say += $" {seed}: no lift;"; continue; } b.Up(); if (b.f.up != e) { say += $" {seed}: not up;"; continue; } rose++; b.Go(0.35f);
                        int k = 0; while (b.f.up == e && k++ < 9) { n++; Swipe(b, e, b.f.next == Swing.Last ? Free((int)seed) : b.f.next, r, 5.2f); } if (e.act == null) { say += $" {seed}: {k} swings, no big move;"; continue; } done++; moves.Add(e.act.name); b.Go(3.5f); if (e.mood == Mood.Out && b.p.grounded) low++; else say += $" {seed}: {e.mood};";
                    }
                    Ok(rose >= 11 && done >= rose - 1 && low == done && moves.Count == 2, $"A or X after an uppercut, {hz} Hz: marks in the air, and a big move from up there", $"{rose} of 12 up, {done} ended it there, {n / Math.Max(1, rose):0.0} swings each, {low} down for good and you on your feet ({string.Join(", ", moves)}){say}");
                }

                {   // The star is honest: a man your web holds fast goes too.
                    Boxer b = New(3, hz); Foe e = Man(b, V(0, 0, -1.0f)); b.Go(0.4f); e.health = 5; e.bound = 5; Combos.Do(b, e, Swing.Jab, 1); Ok(e.beaten && e.act != null, $"the star, {hz} Hz: on somebody webbed up it counts just the same", $"{e.mood}, health {e.health:0}, move {e.act != null}");
                }
                {   // The last one, up in the air right at the edge of a roof: down onto the roof he goes, never into the street.
                    int rose = 0, done = 0, roof = 0; string say = ""; var r = new Random(5); for (uint seed = 1; seed <= 8; seed++)
                    {
                        Boxer b = New(seed, hz); b.w.Add(V(-20, 0, -1.25f - 0.1f * seed), V(20, 26, 20)); b.p.Teleport(V(0, 26.02f, 0)); b.Go(0.3f); Foe e = Man(b, V(0, 26, -1.0f)); b.Go(0.4f); Look(b, e); Combos.Do(b, e, Swing.Jab, 1); b.f.due = Swing.Upper; b.f.ask = 1; Swipe(b, e, Swing.Upper, r, 5.2f); if (b.f.Riding != e) { say += $" {seed}: no lift;"; continue; } b.Up(); if (b.f.up != e) { say += $" {seed}: not up;"; continue; } rose++; b.Go(0.35f);
                        int k = 0; while (b.f.up == e && k++ < 9) Swipe(b, e, b.f.next == Swing.Last ? Free((int)seed) : b.f.next, r, 5.2f); if (e.act != Act.Meteor) { say += $" {seed}: {k} swings, {e.act?.name ?? "no move"}, {e.mood};"; continue; } done++; float low = 99; b.Go(3.5f, _ => low = MathF.Min(low, e.Middle.y)); if (e.mood == Mood.Out && low > 25.5f) roof++; else say += $" {seed}: {e.mood}, down to {low:0.0};";
                    }
                    Ok(rose >= 7 && done == rose && roof == done, $"up in the air at the edge, {hz} Hz: the last one still gets his, and it ends on the roof", $"{rose} of 8 up, {done} got the last move, {roof} ended on the roof{say}");
                }
                {   // Already on his way down when he becomes the last one.
                    int back = 0; string say = ""; for (int k = 0; k < 6; k++)
                    {
                        Boxer b = New((uint)k + 1, hz); b.f.final = false; b.w.Add(V(-20, 0, -2.4f), V(20, 12, 20)); b.p.Teleport(V(0, 12.02f, 0)); b.Go(0.3f); Foe e = Man(b, V(0, 12, -1.0f)); b.Go(0.4f); typeof(Fight).GetMethod("Launch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(b.f, new object[] { e, V(0.4f, 3.5f, -5f - k * 0.5f), -1 }); for (int w = 0; w < 200 && e.Middle.y > 12.5f - k * 0.7f; w++) b.Go(1 / hz); if (k % 2 == 1) e.Turn(Mood.Down); b.f.final = true; b.Go(4f); if (e.mood != Mood.Out && e.Middle.y > 12f) back++; else say += $" {k}: {e.mood} at {e.Middle.y - 12:0.0} {e.Middle.z:0.0};";
                    }
                    Ok(back == 6, $"half way down, {hz} Hz: the last one still comes back", $"{back} of 6{say}");
                }
                {   // Over the edge while you are off the ground yourself.
                    int back = 0; string say = ""; for (int k = 0; k < 4; k++)
                    {
                        Boxer b = New((uint)k + 1, hz); b.w.Add(V(-20, 0, -2.4f), V(20, 12, 20)); b.p.Teleport(V(0, 12.02f, 0)); b.Go(0.3f); Foe e = Man(b, V(0, 12, -1.0f)); b.Go(0.4f); b.p.Teleport(V(0, 13f + k, k < 2 ? 0 : 2)); b.p.vel = G.Up * 5f; typeof(Fight).GetMethod("Launch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(b.f, new object[] { e, V(0.4f, 3.5f, -7f), -1 }); bool over = false; b.Go(4f, _ => over |= e.Middle.z < -2.7f); if (over && e.mood != Mood.Out && e.Middle.y > 12f) back++; else say += $" {k}: over {over}, {e.mood} at {e.Middle.y - 12:0.0};";
                    }
                    Ok(back == 4, $"over the edge while you jump, {hz} Hz: he comes back all the same", $"{back} of 4{say}");
                }
                {   // A web still on its way when his big move starts, or when he is pulled back.
                    string say = ""; bool fine = true; for (int k = 0; k < 2; k++) try
                    {
                        Boxer b = New(4, hz); b.w.Add(V(-20, 0, -2.4f), V(20, 8, 20)); b.p.Teleport(V(0, 8.02f, 0)); b.Go(0.3f); Foe e = Man(b, V(0, 8, -1.0f)); b.Go(0.4f); b.f.on[0] = e; b.f.part[0] = Part.Body; b.f.lines[0].Fire(b.f.head + G.Up * 600f, e.Middle, Vector3.zero);
                        if (k == 0) { e.health = 0; e.beaten = true; if (!b.f.Perform(Act.All.First(q => !q.air), e, 1f, b.p)) { fine = false; say += " no move;"; } } else typeof(Fight).GetMethod("Launch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(b.f, new object[] { e, V(0.4f, 3.5f, -6f), -1 }); b.Go(2.5f);
                    }
                    catch (Exception x) { fine = false; say += $" {k}: {x.GetType().Name};"; }
                    Ok(fine, $"a web on its way as a big move starts, {hz} Hz: nothing breaks", say);
                }
                {   // The last one goes over the edge: your web has him back. The first try is with you at the edge yourself.
                    int back = 0, ends = 0; string say = ""; for (uint seed = 0; seed <= 6; seed++)
                    {
                        float edge = seed == 0 ? -1.35f : -2.2f - 0.25f * seed; Boxer b = New(seed + 1, hz); b.w.Add(V(-20, 0, edge), V(20, 8, 20)); b.p.Teleport(V(0, 8.02f, 0)); b.Go(0.3f); Foe e = Man(b, V(0, 8, -1.0f)); b.Go(0.4f); typeof(Fight).GetMethod("Launch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(b.f, new object[] { e, V(0.4f, 3.5f, -6f - 0.6f * seed), -1 }); bool over = false; b.Go(3f, _ => over |= e.Middle.z < edge - 0.3f);
                        if (!over || e.mood == Mood.Out) { say += $" {seed}: over {over}, {e.mood}, at {e.Middle.y:0.0};"; continue; } if (G.Flat(e.Middle - b.f.head) < 2f) back++; else say += $" {seed}: {G.Flat(e.Middle - b.f.head):0.0} m;"; for (int w = 0; w < 30 && !e.Up; w++) b.Go(0.1f); Look(b, e); e.health = 5; Combos.Do(b, e, Swing.Jab, 1); if (e.act != null) ends++; else say += $" {seed}: no end, {e.mood}, beaten {e.beaten}, at {e.Middle.x - b.f.head.x:0.0} {e.Middle.y - 8:0.0} {e.Middle.z - b.f.head.z:0.0}, you {b.p.pos.x:0.0} {b.p.pos.y - 8:0.0} {b.p.pos.z:0.0};";
                    }
                    Ok(back == 7 && ends == 7, $"over the edge, {hz} Hz: the last one is pulled back and gets his end", $"{back} back, {ends} ended of 7{say}");
                }
                // Straight on to the next: he is four metres off, he shows a web, and he is yours.
                {
                    int sign = 0, came = 0, went = 0; string say = ""; for (uint seed = 1; seed <= 8; seed++)
                    {
                        Boxer b = New(seed, hz); Foe e = Man(b, V(0, 0, -1.0f)), g = Man(b, V(seed % 2 == 0 ? 0.8f : -0.8f, 0, -4.6f)); g.still = true; b.Go(0.4f); e.health = 5; Combos.Do(b, e, Swing.Jab, 1); if (e.act == null) { say += $" {seed}: no big move;"; continue; } if (e.act.bag > 0) { Flurry(b, e); Ready(b, 0.2f); } b.Go(e.act.length + 0.1f); for (int w = 0; w < 20 && b.f.next != Swing.Web; w++) b.Go(0.1f); if (b.f.Cue != g || b.f.next != Swing.Web) { say += $" {seed}: shows {b.f.next} on {b.f.Cue?.kind}, he is {g.mood} at {G.Flat(g.Middle - b.f.head):0.0} m, health {g.health:0};"; continue; } sign++;
                        Combos.Do(b, g, Swing.Web); bool up = false; b.Go(1.4f, _ => up |= g.Up && G.Flat(g.Middle - b.f.head) < 1.7f); if (!up) { say += $" {seed}: {g.mood} at {G.Flat(g.Middle - b.f.head):0.0} m;"; continue; } came++; Look(b, g); if (b.f.Cue == g && b.f.next != Swing.Any && b.f.next != Swing.Web) went++; else say += $" {seed}: then {b.f.next} on {b.f.Cue?.kind};";
                    }
                    Ok(sign >= 7 && came >= sign - 1 && went >= came - 1, $"one is done, {hz} Hz: the next one shows a web, comes in on it, and on it goes", $"{sign} of 8 showed it, {came} came, {went} went on{say}");
                }

                // The last one of all: nothing puts him out before the star, and the star is the longest there is.
                {
                    int kept = 0, big = 0; string say = ""; for (uint seed = 1; seed <= 6; seed++) { Boxer b = New(seed, hz); Foe e = Man(b, V(0, 0, -1.0f)); b.Go(0.3f); b.f.Harm(e, 200, V(0, 0, -3)); if (e.health > 0 && !e.beaten) kept++; b.Go(4.5f, _ => Look(b, e)); for (int k = 0; k < 4 && b.Count(Hit.Ending) == 0; k++) { b.Go(0.3f, _ => Look(b, e)); if (e.Up) Swipe(b, e, Free((int)seed), new Random((int)seed), 5.2f); } if (e.act != null && e.act.length > 1.6f) big++; else say += $" {seed}: {e.act?.name ?? "none"} {e.mood} {G.Flat(e.Middle - b.f.head):0.0} m;"; }
                    Ok(kept == 6 && big >= 5, $"the last one, {hz} Hz: he always gets the biggest move there is", $"{kept} of 6 still in it, {big} got it{say}");
                }

                // Not along the mark: it lands as hard as it was, and the mark waits.
                { Boxer b = New(5, hz); Foe e = Man(b, V(0, 0, -0.95f)); b.Go(0.4f); Combos.Do(b, e, Swing.Jab, 0); int at = b.f.beat; Swing ask = b.f.next, wrong = ask == Swing.Upper ? Swing.Left : Swing.Upper; float had = e.health; Look(b, e); Combos.Do(b, e, wrong); Ok(at == 1 && ask != Swing.Any && b.f.beat == 1 && b.f.next == ask && e.health < had - 2, $"another swing than the mark, {hz} Hz, still hurts him, and the mark waits", $"asked {ask}, threw {wrong}: {had - e.health:0} off him, still asks {b.f.next}"); }

                // Dropping your fist for an uppercut, right in front of him, is not the end yet: the uppercut is.
                { int good = 0, soon = 0; string say = ""; foreach (float drop in new[] { 2.2f, 3f, 3.5f }) for (uint seed = 1; seed <= 4; seed++) { Boxer b = New(seed, hz); Foe e = Man(b, V(0, 0, -0.9f)); b.Go(0.4f); Look(b, e); Combos.Do(b, e, Swing.Jab, 1); e.health = 5; b.arm[0] = V(-0.2f, 1.25f, -0.35f); b.Go(0.3f); Vector3 low = V(-0.08f, 0.9f, -0.62f), top = V(-0.02f, 1.75f, -0.72f); b.Go(G.Dist(b.arm[0], low) / drop + 0.06f, _ => b.arm[0] = Vector3.MoveTowards(b.arm[0], low, drop / b.hz)); if (b.Count(Hit.Ending) > 0) { soon++; say += $" {drop:0.0} m/s;"; continue; } b.Go(0.2f, _ => b.arm[0] = Vector3.MoveTowards(b.arm[0], top, 5.5f / b.hz)); if (b.log.Any(h => h.type == Hit.Ending && h.how == Swing.Upper)) good++; } Ok(good >= 11 && soon == 0, $"dropping your fist for an uppercut, {hz} Hz, is not the end yet", $"{good} of 12 sent up, {soon} too soon{say}"); }

                // As fast as your arms go: a one two that is under way before the mark shows.
                { int both = 0; for (uint seed = 1; seed <= 8; seed++) { Boxer b = New(seed, hz); Foe e = Man(b, V(0, 0, -0.95f)); b.Go(0.4f); Look(b, e); Vector3 head = b.f.Front(e, true) - b.p.pos; b.Go(0.36f, t => { b.arm[0] = Vector3.MoveTowards(b.arm[0], t < 0.13f ? head + V(0, 0, -0.1f) : Home[0], 6 / b.hz); if (t > 0.09f) b.arm[1] = Vector3.MoveTowards(b.arm[1], t < 0.24f ? head + V(0, 0, -0.1f) : Home[1], 6 / b.hz); }); if (b.Count(Hit.Punch) >= 2) both++; } Ok(both >= 7, $"a quick one two, {hz} Hz: both land", $"{both} of 8"); }

                // From one to the next: the string goes with you.
                { int kept = 0, ended = 0; for (uint seed = 1; seed <= 8; seed++) { Boxer b = New(seed, hz); Foe e = Man(b, V(0, 0, -1.0f)), g = Man(b, V(1.8f, 0, -2.6f)); var q = new Random((int)seed); b.Go(0.3f); Swipe(b, e, Swing.Jab, q, 5.2f); int n = 0; while (b.f.beat < 2 && n++ < 3) Swipe(b, e, b.f.next, q, 5.2f); int was = b.f.beat; n = 0; if (b.f.due == Swing.Web || b.f.due == Swing.Both) b.f.due = Swing.Jab; while (b.Count(Hit.Ending) == 0 && n++ < 14) { Look(b, g); b.Go(0.05f); Swipe(b, g, b.f.next == Swing.Last || b.f.next == Swing.Any ? Swing.Jab : b.f.next, q, 5.2f); if (n == 1 && was >= 2 && b.f.beat >= was) kept++; } if (b.log.Any(h => h.type == Hit.Ending && h.foe == g)) ended++; } Ok(kept >= 7 && ended >= 7, $"half way through, on to the next man, {hz} Hz: the string goes with you", $"{kept} of 8 kept it, {ended} of 8 ended it on him"); }

                // Somebody from the side. You hear him, you look, you punch him: his blow is off, and he is next. On hard too.
                foreach (bool looks in new[] { false, true })
                {
                    int turned = 0, hurt = 0, warned = 0; for (uint seed = 1; seed <= 12; seed++)
                    {
                        Boxer b = New(seed, hz, 2); int s = seed % 2 == 0 ? 1 : -1; Foe e = Man(b, V(0, 0, -1.1f)), g = Man(b, V(1.35f * s, 0, 0.1f)); g.still = true; b.Go(0.3f); Swipe(b, e, Swing.Jab, new Random((int)seed), 5.2f); g.cool = 0; float at = -1; bool thrown = false; int arm = s > 0 ? 1 : 0; Vector3 to = Vector3.zero;
                        b.Go(2.2f, t => { if (g.parry && at < 0) { at = t; warned++; } if (at < 0) return; if (looks && t - at > 0.15f) { Vector3 d = G.Norm(V(g.Middle.x - b.f.head.x, 0, g.Middle.z - b.f.head.z)); b.c.look = G.Norm(G.Lerp(b.c.look, d, 10 / b.hz)); } if (t - at < 0.30f) return; if (!thrown) { thrown = true; Vector3 d = G.Norm(V(g.Middle.x - b.f.head.x, 0, g.Middle.z - b.f.head.z)); to = d * 0.66f + G.Up * 1.42f; } if (t - at < 0.52f) b.arm[arm] = Vector3.MoveTowards(b.arm[arm], to, 5 / b.hz); });
                        turned += b.Count(Hit.Counter) > 0 ? 1 : 0; hurt += b.log.Count(q => q.type == Hit.Hurt && q.foe == g);
                    }
                    Ok(warned >= 11 && turned >= warned - 1 && hurt <= 1, $"from the side, {(looks ? "looking round at him" : "without looking")}, {hz} Hz, on hard: punch that way and his blow is off", $"{warned} warned, {turned} turned round, hit you {hurt} times");
                }
                // A blade is red: nobody turns that round.
                { int blue = 0, came = 0; for (uint seed = 1; seed <= 6; seed++) { Boxer b = New(seed, hz); Foe g = Man(b, V(1.35f, 0, 0.1f), FoeKind.Cutter); b.Go(0.2f); g.cool = 0; b.Go(2f, _ => { if (g.parry) blue++; }); came += b.Count(Hit.Warn); } Ok(blue == 0 && came >= 6, $"a blade from the side never shows blue, {hz} Hz", $"{came} came"); }
            }
            // Ten in the face: every punch of a fast pair of fists counts, and the last one sends him. Nobody punches: he goes by himself.
            foreach (float hz in new[] { 72f, 120f })
            {
                int ten = 0, alone = 0, thrown = 0; float sec = 0, longest = 0; string say = ""; for (uint seed = 1; seed <= 8; seed++)
                {
                    Boxer b = New(seed, hz); b.f.final = false; Foe e = Man(b, V(0, 0, -0.95f)), g = Man(b, V(1.2f, 0, -1.6f)); b.Go(0.4f); g.cool = 0; e.health = 5; Combos.Do(b, e, Swing.Jab, 1); if (e.act == null || e.act.bag <= 0) { say += $" {seed}: {e.act?.name ?? "nothing"};"; continue; }
                    if (seed > 6) { float t1 = b.t; b.Go(8f, _ => { if (e.act != null) longest = MathF.Max(longest, b.t - t1); }); if (e.mood == Mood.Out && e.act == null) alone++; else say += $" {seed}: alone {e.mood};"; continue; }
                    float t0 = b.t; int hurt = b.Count(Hit.Hurt), had = b.Count(Hit.Along), n = Flurry(b, e, 3.6f + 0.5f * seed, seed % 2 == 0); sec = MathF.Max(sec, b.t - t0); if (n == 10 && b.Count(Hit.Along) - had == 10 && b.Count(Hit.Hurt) == hurt) ten++; else say += $" {seed}: {n} counted, {b.Count(Hit.Along) - had} told, hurt {b.Count(Hit.Hurt) - hurt};"; b.Go(3f); if (e.mood == Mood.Out && e.act == null && G.Flat(e.Middle - b.f.head) > 2f) thrown++; else say += $" {seed}: {e.mood} at {G.Flat(e.Middle - b.f.head):0.0};";
                }
                Ok(ten == 6 && thrown == 6 && alone == 2 && sec < 5 && longest < 5, $"ten in the face, {hz} Hz: each one counts, the last one sends him, and nobody hits you meanwhile", $"{ten} of 6 with all ten, {thrown} sent off, {sec:0.0} s for the slowest; not a single punch: {alone} of 2 gone by themselves after {longest:0.0} s{say}");
            }
            // The web marks on somebody who stands there: wrapped up he stands still for you, or he goes head over heels; in the air he comes back to you. And the end of a string shows on him.
            foreach (float hz in new[] { 72f, 90f })
            {
                int tied = 0, free = 0, flip = 0, air = 0, near = 0, acts = 0, after = 0; float off = 0; string say = ""; var tune = typeof(Fight).GetField("_tune", F); var note = typeof(Fight).GetField("_note", F); for (uint seed = 1; seed <= 8; seed++) foreach (string s in new[] { "TJJH", "FJ", "HJH", "UBWJ" })
                {
                    Boxer b = New(seed, hz); Foe e = Man(b, V(0, 0, -0.98f)); Man(b, V(9, 0, 9)).still = true; b.Go(0.4f); Look(b, e); var r = new Random((int)seed); void Set(int at) { tune.SetValue(b.f, s); note.SetValue(b.f, at); typeof(Fight).GetMethod("Ask", F).Invoke(b.f, new object[] { 1 }); b.f.ask = 0.4f; }
                    Combos.Do(b, e, Swing.Jab, 1); Set(0);
                    if (s[0] == 'T' || s[0] == 'F')
                    {
                        if (b.f.Cue != e || b.f.next != Swing.Web) { say += $" {seed}{s}: shows {b.f.next};"; continue; } Combos.Do(b, e, Swing.Web); if (s[0] == 'F') { bool went = e.act == Act.Flip; b.Go(0.8f); if (went && e.Up && G.Flat(e.Middle - b.f.head) < 1.5f && b.f.Cue == e) flip++; else say += $" {seed}{s}: {went} {e.mood} {G.Flat(e.Middle - b.f.head):0.0};"; continue; }
                        if (e.tied && e.bound > 0) tied++; else say += $" {seed}{s}: not tied;"; int had = b.Count(Hit.Along); for (int k = 0; k < 3; k++) { e.health = 60; b.Go(0.1f); Swipe(b, e, b.f.next, r, 5.2f); } b.Go(0.9f); if (b.Count(Hit.Along) - had >= 3 && !e.tied && e.bound <= 0 && e.Up) free++; else say += $" {seed}{s}: {b.Count(Hit.Along) - had} marks, bound {e.bound:0.0}, {e.mood};";
                    }
                    else if (s == "HJH") { for (int k = 0; k < 3; k++) { e.health = 60; b.Go(0.12f); Swipe(b, e, b.f.next, r, 5.2f); if (k == 2 && b.log.Count > 0) acts += _spun(b, e) ? 1 : 0; } b.Go(0.8f); if (e.Up && G.Flat(e.Middle - b.f.head) < 1.6f && b.f.Cue == e && b.f.tunes.Contains(s)) after++; else say += $" {seed}{s}: {e.mood} {G.Flat(e.Middle - b.f.head):0.0} {b.f.Cue?.kind};"; }
                    else { Swipe(b, e, Swing.Upper, r, 5.2f); b.Up(); if (b.f.up != e) { say += $" {seed}{s}: not up;"; continue; } b.Go(0.4f); Set(1); Combos.Do(b, e, Swing.Both); b.Go(0.35f); off = MathF.Max(off, G.Flat(e.body.Middle - b.f.head)); if (b.f.next != Swing.Web) { say += $" {seed}{s}: then {b.f.next};"; continue; } air++; Combos.Do(b, e, Swing.Web); b.Go(0.45f); if (b.f.up == e && G.Flat(e.body.Middle - b.f.head) < 1.2f && b.f.next == Swing.Jab) near++; else say += $" {seed}{s}: {G.Flat(e.body.Middle - b.f.head):0.0} m, {b.f.next};"; }
                }
                Ok(tied == 8 && free >= 7 && flip == 8 && acts >= 7 && after >= 7 && air >= 7 && near >= air - 1 && off > 1.8f, $"webs in a string, {hz} Hz: wrapped up, head over heels, and out of the air back to you", $"{tied} of 8 wrapped up, {free} hit three times and free again; {flip} of 8 over and on their feet; {acts} of 8 round at the end of a string, {after} going on; {air} of 8 pushed off in the air to {off:0.0} m, {near} back{say}");
            }
            // The big moves, one by one, both ways round: nobody goes through the floor or through you, no bone is stretched, nothing jumps, and your view stays yours.
            Moves(Ok, Act.All, FoeKind.Runner);
            // With walls and edges round you: a smaller one, another way, or none at all. Never through anything.
            {
                foreach (bool small in new[] { false, true }) { int acts = 0, none = 0; float deep = 0; foreach (float gap in new[] { 0.9f, 1.6f, 2.5f, 4f }) for (int k = 0; k < Act.All.Length; k++)
                {
                    Act a = Act.All[k]; if (a.air) continue; var b = new Boxer(false, (uint)(k + 1)) { hz = 72 }; b.f.pure = true; b.f.tempo.left = 0; b.w.Add(V(90, 0, 90), V(91, 20, 91)); b.w.Add(V(-20, 0, -gap - 2.2f), V(20, 9, -gap - 0.95f), small); b.w.Add(V(gap + 0.4f, 0, -20), V(gap + 1.6f, 9, 20), small); Foe e = Man(b, V(0, 0, -0.9f)); e.still = true; b.Go(0.3f); e.health = 0; e.beaten = true; b.deepest = 0;
                    if (b.f.Perform(a, e, k % 2 == 0 ? 1 : -1, b.p)) acts++; else none++; b.Go(a.length); deep = MathF.Max(deep, b.deepest);
                }
                Ok(acts >= 6 && deep < 0.12f, $"a {(small ? "shed" : "wall")} close behind him and one beside you: smaller, another way or not at all, and never through it", $"{acts} big moves, {none} times no room, {deep * 100:0} cm into it at most"); }
            }
            // Brought back by a web: from however he comes flying onto his feet, without a jump in between.
            {
                float most = 0; int up = 0; string where = ""; for (int k = 0; k < 9; k++)
                {
                    Boxer b = New((uint)k + 1, 72); Foe e = Man(b, V(0.2f, 0, -3.6f)); e.still = true; b.Go(0.3f); typeof(Fight).GetMethod("Launch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(b.f, new object[] { e, V(0, 1.2f + k % 3, 3f + k / 3), -1 }); typeof(Foe).GetField("comes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(e, 1.6f);
                    Vector3 was = e.body.Middle; b.Go(2.5f, _ => { float d = G.Dist(e.body.Middle, was); if (d > most) { most = d; where = $"{k}, {e.mood}, rise {e.rise:0.00}"; } was = e.body.Middle; }); if (e.Up) up++;
                }
                Ok(up == 9 && most < 0.12f, "brought back by a web: onto his feet without a jump", $"{up} of 9 up, {most * 100:0} cm in one frame at most ({where})");
            }
            // A crate on the roof: whoever lands on it, or is pulled over it, gets up next to it and not in the middle of it.
            foreach (bool web in new[] { false, true })
            {
                int over = 0, up = 0, inside = 0; for (uint seed = 1; seed <= 12; seed++)
                {
                    Boxer b = New(seed, 72); Vector3 lo = V(-1.5f, 0, -3.1f), hi = V(1.5f, 0.8f, -1.1f); b.w.Add(lo, hi, true); Foe e = Man(b, V(0, 0, web ? -4.5f : -0.6f)); e.still = true; b.Go(0.2f); bool on = false, stood = false;
                    typeof(Fight).GetMethod("Launch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(b.f, new object[] { e, V(seed % 3 - 1f, 4.5f, (web ? 2.6f : -1.6f) + (web ? 0.08f : -0.08f) * seed), -1 }); if (web) typeof(Foe).GetField("comes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(e, 1.5f);
                    b.Go(6, _ => { Vector3 m = e.Up ? e.pos : e.Middle; bool at = m.x > lo.x && m.x < hi.x && m.z > lo.z && m.z < hi.z; if (!e.Up && at) on = true; if (on && e.Up) { stood = true; if (at) inside++; } }); if (on) over++; if (stood) up++;
                }
                Ok(over >= 8 && up == over && inside == 0, $"{(web ? "pulled over" : "thrown on")} a crate: he gets up next to it, never in the middle of it", $"{over} of 12 on it, {up} got up, {inside} frames inside it");
            }
            // You swing off in the middle of it: he falls, he is out, and nothing hangs in the air.
            { var b = New(4, 72); Foe e = Man(b, V(0, 0, -0.95f)); b.Go(0.3f); e.health = 0; e.beaten = true; b.f.Perform(Act.Encore, e, 1, b.p); b.Go(1.0f); b.p.Teleport(V(12, 0.02f, 0)); b.Go(5f); Ok(e.mood == Mood.Out && e.act == null && e.body.Middle.y < 0.6f && b.f.lines.All(l => l.state == LineState.Idle) && b.f.Left == 0, "gone in the middle of a big move: he still goes down, and it still counts", $"{e.mood}, {e.body.Middle.y:0.00} m up, {b.f.Left} left"); }
            // Arms like the ones in a real session (31 December: 14 of 37 hooks and 6 of 14 uppercuts went unanswered): they start next to the body, land while they still go forward, and never quite stop in between.
            foreach (float hz in new[] { 72f, 80f, 120f })
            {
                foreach (Swing s in new[] { Swing.Left, Swing.Right, Swing.Upper })
                {
                    int one = 0, two = 0, never = 0, shook = 0; string say = ""; var r = new Random(4); float N(float a) => ((float)r.NextDouble() - 0.5f) * 2 * a; for (uint seed = 1; seed <= 24; seed++)
                    {
                        Boxer b = New(seed, hz); Foe e = Man(b, V(0, 0, -0.98f)); Man(b, V(9, 0, 9)).still = true; b.Go(0.4f); Look(b, e); Combos.Do(b, e, Swing.Jab, 1); b.f.due = s; b.f.ask = 0.2f; int i = s == Swing.Right || s == Swing.Upper && seed % 2 == 0 ? 0 : 1; float m = i == 0 ? -1 : 1, speed = 4.4f + 2.4f * (float)r.NextDouble(); int got = 0;
                        for (int k = 1; k <= 3 && got == 0; k++)
                        {
                            int had = b.Count(Hit.Along); Vector3[] way = s == Swing.Upper ? new[] { V(m * (0.18f + N(0.03f)), 1.10f + N(0.05f), -0.28f), V(m * 0.13f, 1.16f + N(0.03f), -0.50f), V(m * 0.05f, 1.50f + N(0.05f), -0.74f) } : new[] { V(m * (0.30f + N(0.04f)), 1.34f + N(0.05f), -0.24f), V(m * (0.27f + N(0.03f)), 1.42f, -0.50f), V(m * 0.02f, 1.50f + N(0.05f), -0.74f) };
                            b.Go(0.16f, _ => b.arm[i] = Vector3.MoveTowards(b.arm[i], way[0], 3.2f / b.hz)); Vector3 from = b.arm[i]; float len = G.Dist(from, way[1]) + G.Dist(way[1], way[2]), sec = len / speed; b.Go(sec, t => { float u = MathF.Min(1, (t + 1 / b.hz) / sec); b.arm[i] = G.Lerp(G.Lerp(from, way[1], u), G.Lerp(way[1], way[2], u), u); }); b.Go(0.2f, _ => b.arm[i] = Vector3.MoveTowards(b.arm[i], way[0], 3.2f / b.hz));
                            if (b.Count(Hit.Along) > had) got = k; else shook += b.Count(Hit.Off) > 0 ? 1 : 0;
                        }
                        if (got == 1) one++; else if (got > 1) two++; else { never++; say += $" {seed};"; }
                    }
                    Ok(one >= 22 && never == 0, $"a real arm on the {s} mark, {hz} Hz: it answers", $"{one} of 24 at once, {two} on another try, {never} never{say}");
                }
                {   // Another swing altogether: no, and you see and feel that. Not a third time.
                    int no = 0, told = 0, yes = 0; for (uint seed = 1; seed <= 12; seed++) { Boxer b = New(seed, hz); Foe e = Man(b, V(0, 0, -0.98f)); Man(b, V(9, 0, 9)).still = true; b.Go(0.4f); Look(b, e); Combos.Do(b, e, Swing.Jab, 1); b.f.due = Swing.Right; b.f.ask = 0.4f; int had = b.Count(Hit.Along); for (int k = 0; k < 3; k++) { Combos.Do(b, e, Swing.Jab, 1, 5.5f); if (k == 0 && b.Count(Hit.Along) == had) { no++; if (b.Count(Hit.Off) == 1) told++; } b.Go(0.2f); } if (b.Count(Hit.Along) > had) yes++; }
                    Ok(no == 12 && told == 12 && yes == 12, $"a straight on a hook mark, {hz} Hz: no, it tells you so, and the third one counts whatever it is", $"{no} of 12 not at once, {told} told, {yes} let through in three");
                }
            }
            {   // A harder punch does more, all the way up.
                var took = new List<float>(); foreach (float v in new[] { 3.6f, 4.5f, 5.7f, 7f, 8.5f }) { float most = 0; for (uint seed = 1; seed <= 4; seed++) { Boxer b = New(seed, 90); Foe e = Man(b, V(0, 0, -0.95f)); Man(b, V(9, 0, 9)).still = true; b.Go(0.4f); float had = e.health; Combos.Do(b, e, Swing.Jab, 1, v); most += (had - e.health) / 4; } took.Add(most); }
                bool up = true; for (int k = 1; k < took.Count; k++) up &= took[k] > took[k - 1] * 1.15f; Ok(up && took[^1] > took[1] * 2.4f, "the harder the punch the more it does", string.Join(", ", took.Select(q => $"{q:0.0}")) + " off him at 3.6, 4.5, 5.7, 7 and 8.5 m/s");
            }
            {   // Down out of the air with him: whoever stands there jumps back and stays on his feet.
                int fell = 0, still = 0, acts = 0; string say = ""; foreach (Act a in Act.All.Where(q => q.air)) for (uint seed = 1; seed <= 3; seed++)
                {
                    Boxer b = New(seed, 90); b.f.final = false; Foe e = Man(b, V(0, 0, -0.95f)); var round = new[] { Man(b, V(-1.5f, 0, -3.2f)), Man(b, V(1.5f, 0, -4.2f)), Man(b, V(0.4f, 0, -5.6f)), Man(b, V(-1f, 0, 1.4f)) }; foreach (Foe q in round) q.still = true; b.Go(0.4f); b.f.due = Swing.Any; Combos.Do(b, e, Swing.Jab, 1); b.f.due = Swing.Upper; b.f.ask = 1; Swipe(b, e, Swing.Upper, new Random((int)seed), 5.2f); b.Up(); b.Go(0.5f); if (b.f.up != e) { say += " not up;"; continue; }
                    e.health = 0; e.beaten = true; if (!b.f.Perform(a, e, 1, b.p)) { say += " no room;"; continue; } acts++; var down = new HashSet<Foe>(); b.Go(4f, _ => { foreach (Foe q in round) if (!q.Up) down.Add(q); }); fell += down.Count; still += round.Count(q => q.Up);
                }
                Ok(acts >= 6 && fell == 0 && still == acts * 4, "down out of the air: nobody else falls over with him", $"{acts} moves, {fell} fell, {still} of {acts * 4} on their feet{say}");
            }
            // One kind of swing only, on hard, whatever the marks say: more work, but he does go down.
            foreach (Swing[] only in new[] { new[] { Swing.Left, Swing.Right }, new[] { Swing.Upper }, new[] { Swing.Jab } })
            {
                int done = 0, most = 0; string left = ""; for (uint seed = 1; seed <= 8; seed++)
                {
                    Boxer b = New(seed, 72, 2); Foe e = Man(b, V(0, 0, -1.2f)); Man(b, V(9, 0, 9)).still = true; b.Go(0.5f, _ => Look(b, e)); var r = new Random((int)seed); int n = 0; while (b.Count(Hit.Ending) == 0 && n < 30) { for (int k = 0; k < 40 && !e.Up; k++) { Look(b, e); b.Go(0.05f); } Swipe(b, e, only[n++ % only.Length], r, 5.2f); }
                    if (b.Count(Hit.Ending) > 0) { done++; most = Math.Max(most, n); } else left += $" {seed}: {e.health:0} hp, asks {b.f.next};";
                }
                Ok(done == 8 && most <= 22, $"nothing but {string.Join(" and ", only)}, on hard: he still goes down in the end", $"{done} of 8, {most} swings at most{left}");
            }
            // Arms going anywhere at all are no way to win: marks are for people who follow them.
            {
                int ends = 0, marks = 0, all = 0; float sec = 0, wild = 0; for (uint seed = 1; seed <= 36; seed++) { Boxer b = New(seed, 72); Foe e = Man(b, V(0, 0, -1.0f)); var r = new Random((int)seed); Vector3[] to = { Home[0], Home[1] }; b.Go(6, _ => { Look(b, e); for (int i = 0; i < 2; i++) { b.arm[i] = Vector3.MoveTowards(b.arm[i], to[i], 5 / b.hz); if (G.Dist(b.arm[i], to[i]) < 0.03f) to[i] = V((float)r.NextDouble() - 0.5f, 0.9f + (float)r.NextDouble(), -0.15f - 0.6f * (float)r.NextDouble()); } if (!e.beaten) sec += 1 / b.hz; }); ends += b.Count(Hit.Ending); marks += b.Count(Hit.Along); all += b.Count(Hit.Punch); wild += e.beaten ? 1 : 0; }
                Ok(all > 1.15f * _follow * Math.Max(1, wild), "arms going anywhere at all: more work than following the marks", $"{_follow:0.0} for who follows, {all / (float)Math.Max(1, wild):0.0} punches for each one out, {ends} ends, {marks} marks, {wild} of 36 out, {sec / 36:0.0} s each on his feet");
            }
            // The other four fights do not know any of this.
            { var b = new Boxer(false, 2); Foe e = Man(b, V(0, 0, -0.95f)); b.Go(0.4f); for (int k = 0; k < 3; k++) if (e.Up) { Look(b, e); Combos.Do(b, e, Combos.Mix(k)); } Ok(b.f.Cue == null && b.f.next == Swing.Any && b.Count(Hit.Along) == 0 && b.Count(Hit.Ending) == 0, "the old rules show no marks", ""); }
        }
    }
}
