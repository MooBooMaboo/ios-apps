using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Duskline;
using UnityEngine;

namespace DusklineChecks
{
    public static class Opened
    {
        const BindingFlags In = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        static readonly Opening[] All = { Opening.Face, Opening.Belly, Opening.SideRight, Opening.SideLeft, Opening.Under, Opening.Wide, Opening.Spent };
        static readonly int[] Ends = { Flesh.FIST, Flesh.FIST + 1, Flesh.HEAD };
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Boxer New(uint seed, float hz) { var b = new Boxer(false, seed) { hz = hz }; b.f.free = b.f.pure = b.f.flows = b.f.repays = true; b.f.tempo.left = 0; return b; }
        static Foe Man(Boxer b, Vector3 at) { Foe e = b.f.Add(FoeKind.Runner, at, MathF.PI); e.cool = 99; e.still = true; return e; }
        static void Look(Boxer b, Foe e) { Vector3 d = e.Middle - b.f.head; d.y = 0; b.c.look = G.Norm(d); }
        static void Set(object o, string name, object v) { FieldInfo f = o.GetType().GetField(name, In); if (f != null) f.SetValue(o, v); else o.GetType().GetProperty(name, In).SetValue(o, v); }
        static void Hold(Boxer b, Foe e, Opening o, float sec) => b.Go(sec, _ => Keep(b, e, o));
        static void Keep(Boxer b, Foe e, Opening o)
        {
            e.cool = 99; e.health = o == Opening.Spent ? 10 : 75; Set(b.f, "mark", e); Set(b.f, "_string", 3f); if (b.f.beat < 1) Set(b.f, "beat", 1);
            if (e.opening != o) typeof(Fight).GetMethod("Show", In).Invoke(b.f, new object[] { e, o });
        }
        static Vector3[] Pose(Foe e) { var own = new Basis(G.Up, e.yaw); return Ends.Select(k => own.Undo(e.body.p[k] - e.pos)).ToArray(); }
        static Swing Way(Opening o) { Swing s = Fight.Asks(o); return s is Swing.Last or Swing.Any ? Swing.Jab : s; }

        static bool Pair(Boxer b, Foe e, float gap, float speed)
        {
            Look(b, e); b.Go(0.3f); int was = b.f.combo; float health = e.health; Vector3 home0 = b.arm[0], home1 = b.arm[1], to = b.f.Front(e, true) - b.p.pos + b.c.look * 0.12f; int hits = b.Count(Hit.Punch);
            float len = G.Dist(home0, to), there = len / speed;
            b.Go(gap + there * 2 + 0.15f, t =>
            {
                for (int i = 0; i < 2; i++) { float q = t - (i == 0 ? 0 : gap); Vector3 home = i == 0 ? home0 : home1; if (q < 0) continue; b.arm[i] = Vector3.MoveTowards(b.arm[i], q < there ? to : home, (q < there ? speed : 3f) / b.hz); }
            });
            bool both = b.Count(Hit.Punch) - hits == 2 && b.f.combo - was == 2 && e.health < health - 4 && b.Count(Hit.Off) == 0;
            b.Go(0.4f, _ => { b.arm[0] = Vector3.MoveTowards(b.arm[0], home0, 3f / b.hz); b.arm[1] = Vector3.MoveTowards(b.arm[1], home1, 3f / b.hz); }); return both;
        }

        public static void Run(Action<bool, string, string> Ok)
        {
            foreach (float hz in new[] { 72f, 120f })
            {
                foreach (float gap in new[] { 0.10f, 0.15f, 0.20f })
                {
                    int ok = 0; string say = ""; const int runs = 12; for (uint seed = 1; seed <= runs; seed++) { Boxer b = New(seed, hz); Foe e = Man(b, V(0, 0, -1.0f)); if (Pair(b, e, gap, 5.5f)) ok++; else say += $" {seed}: {b.Count(Hit.Punch)} hits, combo {b.f.combo}, {75 - e.health:0} taken, {b.Count(Hit.Off)} off;"; }
                    Ok(ok == runs, $"a fast one-two, {gap * 1000:0} ms apart, {hz} Hz: both land and both count", $"{ok} of {runs}{say}");
                }
                {
                    int broke = 0, off = 0, thrown = 0, landed = 0, into = 0, alone = 0, runs = 8; for (uint seed = 1; seed <= runs; seed++)
                    {
                        Boxer b = New(seed, hz); Foe e = Man(b, V(0, 0, -1.0f)); var r = new System.Random((int)seed * 31); int was = 0; b.Go(0.3f);
                        for (int n = 0; n < 30; n++)
                        {
                            e.health = 75; e.cool = 99; Look(b, e); int hits = b.Count(Hit.Punch); Swing s = new[] { Swing.Jab, Swing.Left, Swing.Right, Swing.Upper, Swing.Both, Swing.Jab }[r.Next(6)]; Combos.Do(b, e, s, r.Next(2), 4.5f + 2f * (float)r.NextDouble()); thrown++;
                            if (b.Count(Hit.Punch) > hits) landed++; else alone++; if (b.f.combo < was) broke++; was = b.f.combo; if (e.opening == Opening.Spent) e.health = 75;
                        }
                        off += b.Count(Hit.Off); into += b.Count(Hit.Along);
                    }
                    Ok(broke == 0 && off == 0 && landed >= thrown * 0.97f, $"30 punches of any kind, {hz} Hz: the string never breaks and you never get the \"wrong\" buzz", $"{landed} of {thrown} landed, {into} went into an opening, broke {broke} times, buzzed {off} times");
                }
                {
                    var set = new Dictionary<Opening, Vector3[]>(); int stood = 0, tries = 0; string fell = ""; foreach (Opening o in All) for (uint seed = 1; seed <= 10; seed++)
                    {
                        Boxer b = New(seed, hz); Foe e = Man(b, V(0, 0, -1.0f)); Hold(b, e, Opening.Face, 0.4f); Vector3 from = e.pos; Hold(b, e, o, 1.6f); tries++; bool up = e.Up && !e.Flies && e.mood != Mood.Down && e.body.p[Flesh.HEAD].y > 1.0f && Math.Min(e.body.p[Flesh.FOOT].y, e.body.p[Flesh.FOOT + 1].y) < 0.22f && G.Flat(e.pos - from) < 0.35f;
                        if (up) stood++; else fell += $" {o} {seed}: {e.mood}, head {e.body.p[Flesh.HEAD].y:0.00}, moved {G.Flat(e.pos - from):0.00};"; if (seed == 1) set[o] = Pose(e);
                    }
                    Ok(stood == tries, $"he stays on his feet in every pose, {hz} Hz", $"{stood} of {tries}{fell}");
                    float least = 99; string which = ""; for (int a = 0; a < All.Length; a++) for (int c = a + 1; c < All.Length; c++) { float d = Enumerable.Range(0, 3).Max(k => G.Dist(set[All[a]][k], set[All[c]][k])); if (d < least) { least = d; which = $"{All[a]} and {All[c]}"; } }
                    Ok(least >= 0.35f, $"no two poses look alike, {hz} Hz", $"the closest two are {which}: {least:0.00} m apart");
                }
                {
                    float worst = 0, sum = 0; int count = 0, on = 0; string which = ""; foreach (Opening o in All) if (o != Opening.Spent) for (uint seed = 1; seed <= 6; seed++)
                    {
                        Boxer b = New(seed, hz); Foe e = Man(b, V(0, 0, -1.0f)); Hold(b, e, o, 0.7f); b.log.Clear(); Look(b, e); bool hit = false; float since = 0; Vector3[] soon = null; Opening then = Opening.None; b.tick = () => { if (!hit && b.Count(Hit.Along) > 0) { hit = true; since = b.t; } if (hit && soon == null && b.t - since >= 0.35f) { soon = Pose(e); then = e.opening; } }; Combos.Do(b, e, Way(o), o == Opening.Face ? 1 : 0, 5.6f); b.Go(0.5f); b.tick = null;
                        if (!hit) { which += $" {o} {seed}: not hit;"; continue; } on++; Hold(b, e, then, 0.9f); Vector3[] rest = Pose(e); float d = Math.Max(G.Dist(soon[0], rest[0]), G.Dist(soon[1], rest[1])); sum += d; count++; if (d > worst) worst = d; if (d > 0.15f) which += $" {o} to {then} {seed}: {d:0.00};";
                    }
                    Ok(on == 36 && worst <= 0.15f, $"0.35 s after your fist lands he shows the next opening, {hz} Hz", $"{on} of 36 went in, fists {sum / Math.Max(1, count):0.00} m from where they end up, at worst {worst:0.00}{which}");
                }
            }
            {
                var r = new System.Random(5); int same = 0, sides = 0, odd = 0, row = 0; var n = new Dictionary<Opening, int>(); Opening was = Opening.Face; for (int k = 0; k < 1000; k++)
                {
                    int hand = r.Next(2); Opening next = Fight.After(was, hand, row, (float)r.NextDouble()); if (next == was) same++; bool side = next is Opening.SideRight or Opening.SideLeft; if (side && was == Opening.Face && next != (hand == 0 ? Opening.SideRight : Opening.SideLeft)) odd++;
                    row = side ? row + 1 : 0; if (row > 2) sides++; if (next is Opening.None or Opening.Spent) odd++; n[next] = n.TryGetValue(next, out int c) ? c + 1 : 1; was = next;
                }
                Ok(same == 0 && sides == 0 && odd == 0 && n.Count == 6, "a thousand openings in a row: never the same twice, never more than two sides", string.Join(", ", n.OrderByDescending(q => q.Value).Select(q => $"{q.Key} {q.Value}")));
            }
            {
                Boxer b = New(3, 72); Foe a = Man(b, V(0, 0, -1.0f)), z = Man(b, V(1.8f, 0, -1.9f)); Hold(b, a, Opening.Wide, 0.6f); Look(b, a); Combos.Do(b, a, Swing.Both, 1, 5.6f); bool gone = a.mood == Mood.Air || a.mood == Mood.Down || !a.Up; Foe to = b.f.To; float t = 0; b.Go(0.35f, _ => t += 1 / 72f);
                Ok(gone && to == z && z.opening == Opening.Belly && z.dazed > 0.9f, "both fists into his open chest: he flies, and the next man has his hands up", $"off his feet {gone}, next {(to == z ? "the other man" : "nobody")}, {z.opening}");
                b = New(3, 72); a = Man(b, V(0, 0, -1.0f)); Hold(b, a, Opening.Spent, 0.5f); a.health = 10; Look(b, a); Combos.Do(b, a, Swing.Left, 1, 5.6f); Ok(b.Count(Hit.Ending) == 1, "when he is done any hit finishes him", $"{b.Count(Hit.Ending)} finished");
                b = New(3, 72); a = Man(b, V(0, 0, -1.0f)); b.f.free = false; Foe old = b.f.Add(FoeKind.Runner, V(1, 0, -2), 0); Ok(a.can.health == 75 && old.can.health == 60, "tougher men only in the test fight", $"{a.can.health:0} there, {old.can.health:0} in the others");
            }
        }

        static readonly (Swing how, Opening into, React then, string name)[] Punches = { (Swing.Jab, Opening.Face, React.Straight, "straight"), (Swing.Jab, Opening.Belly, React.Belly, "belly"), (Swing.Left, Opening.SideRight, React.Left, "left hook"), (Swing.Right, Opening.SideLeft, React.Right, "right hook"), (Swing.Upper, Opening.Under, React.Upper, "uppercut") };
        static float Turned(Foe e) { Vector3 d = e.body.p[Flesh.SHO + 1] - e.body.p[Flesh.SHO]; return MathF.Atan2(d.x, d.z); }
        static float Apart(float a, float b) { float d = a - b; while (d > MathF.PI) d -= 2 * MathF.PI; while (d < -MathF.PI) d += 2 * MathF.PI; return d * 57.3f; }

        public static void Reactions(Action<bool, string, string> Ok)
        {
            foreach (float hz in new[] { 72f, 120f })
            {
                int stood = 0, all = 0; string fell = ""; foreach (var q in Punches)
                {
                    float least = 99, turned = 999, sum = 0, spin = 0, high = -9; int wrong = 0, missed = 0, other = 0, n = 0; var forms = new HashSet<int>(); for (uint seed = 1; seed <= 12; seed++)
                    {
                        Boxer b = New(seed, hz); Foe e = Man(b, V(0, 0, -1.0f)); Hold(b, e, q.into, 0.7f); Look(b, e); b.log.Clear(); Vector3 from = Vector3.zero, best = Vector3.zero; float yaw = 0, since = -1, turn = 0, up = -9, far = 0; Vector3 last = e.body.p[Flesh.HEAD]; float lastYaw = Turned(e); int form = -1; React had = React.None;
                        b.tick = () =>
                        {
                            Vector3 h = e.body.p[Flesh.HEAD]; if (since < 0 && b.Count(Hit.Punch) > 0) { since = b.t; from = last; yaw = lastYaw; had = e.react; form = (int)Get(e, "form"); }
                            if (since >= 0 && b.t - since <= 0.25f) { Vector3 d = h - from; if (G.Len(d) > far) { far = G.Len(d); best = d; } float s = Apart(Turned(e), yaw); if (MathF.Abs(s) > MathF.Abs(turn)) turn = s; up = MathF.Max(up, h.y - from.y); } last = h; lastYaw = Turned(e);
                        };
                        Combos.Do(b, e, q.how, q.into == Opening.Face ? 1 : 0, 4.9f); b.Go(0.7f, _ => e.cool = 99); b.tick = null; if (since < 0) { missed++; continue; } n++; all++; if (e.Up && e.body.p[Flesh.HEAD].y > 1f) stood++; else fell += $" {q.name} {seed}: {e.mood};";
                        if (had != q.then) other++; forms.Add(form); least = MathF.Min(least, far); sum += far; spin += MathF.Abs(turn); turned = MathF.Min(turned, MathF.Abs(turn)); high = MathF.Max(high, up);
                        Vector3 own = new Basis(G.Up, e.yaw).Undo(best); bool right = q.then == React.Straight ? own.z > 0 : q.then == React.Belly ? best.y < 0 : q.then == React.Left ? own.x > 0 : q.then == React.Right ? own.x < 0 : own.z > 0 || best.y > 0; if (!right) wrong++;
                    }
                    bool hook = q.then is React.Left or React.Right; Ok(missed == 0 && other == 0 && wrong == 0 && least >= 0.20f && (!hook || turned >= 35), $"a {q.name} shows on him, {hz} Hz", $"head {sum / Math.Max(1, n) * 100:0} cm, at least {least * 100:0}; shoulders {spin / Math.Max(1, n):0} degrees, at least {turned:0}; {forms.Count} versions; {wrong} the wrong way, {other} as another punch, {missed} missed");
                }
                Ok(stood == all && all == 60, $"he stays on his feet through every reaction, {hz} Hz", $"{stood} of {all}{fell}");
                {
                    int ok = 0, tries = 0; string say = ""; foreach (var q in Punches) foreach (float gap in new[] { 0.10f, 0.20f, 0.30f, 0.40f }) for (uint seed = 1; seed <= 3; seed++)
                    {
                        Boxer b = New(seed, hz); Foe e = Man(b, V(0, 0, -1.0f)); Hold(b, e, Opening.Face, 0.4f); Look(b, e); typeof(Fight).GetMethod("Jolt", In).Invoke(b.f, new object[] { e, 0, q.then == React.Belly ? Part.Body : Part.Head, e.pos + G.Up * (q.then == React.Belly ? 1.1f : 1.6f), q.how, 5.5f, true });
                        Vector3 home = b.arm[1], to = b.f.Front(e, true) - b.p.pos + b.c.look * 0.12f; float there = G.Dist(home, to) / 5.5f; tries++; b.Go(MathF.Max(0.001f, gap - there * 0.8f)); int was = b.Count(Hit.Punch); b.Go(there * 1.6f, _ => { e.cool = 99; b.arm[1] = Vector3.MoveTowards(b.arm[1], to, 5.5f / b.hz); }); if (b.Count(Hit.Punch) > was) ok++; else say += $" {q.name} {gap:0.00};";
                    }
                    Ok(ok == tries, $"the second punch lands in the middle of any reaction, {hz} Hz", $"{ok} of {tries}{say}");
                }
            }
            {
                var r = new Dictionary<int, int>(); int twice = 0; Boxer b = New(4, 72); Foe e = Man(b, V(0, 0, -1.0f)); int was = -1; for (int k = 0; k < 300; k++) { typeof(Fight).GetMethod("Jolt", In).Invoke(b.f, new object[] { e, k % 2, Part.Head, e.pos + G.Up * 1.6f, Swing.Jab, 5f, true }); int form = (int)Get(e, "form"); if (form == was) twice++; was = form; r[form] = r.TryGetValue(form, out int c) ? c + 1 : 1; }
                Ok(twice == 0 && r.Count == 3 && r.Values.Min() > 60, "three versions of every reaction, never the same one twice in a row", string.Join(", ", r.OrderBy(q => q.Key).Select(q => $"{q.Key}: {q.Value}")));
            }
        }
        static object Get(object o, string name) => o.GetType().GetField(name, In).GetValue(o);

        public static void Fights(Action<bool, string, string> Ok, float hz, int from, int to)
        {
            Resources.Root = System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../Assets/Duskline/Resources");
            var cam = new GameObject("Camera").AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 4500f; Pictures.Cam = cam; var p = new Someone(cam); Game g = p.g; Fight f = g.fight; p.hz = hz;
            var hand = new List<Handed>(); for (int seed = from; seed <= to; seed++)
            {
                p.head = V(0, 1.65f, 0); if (g.Paused) { g.CloseMenu(); p.Go(0.2f); } g.OpenMenu(); p.Go(0.1f); g.menu.items.First(q => q.label == "Fights").act(); p.Go(0.1f); g.menu.items.First(q => q.label == "Freeflow Test").act(); p.Go(1.2f); Set(f, "_r", new City.Rng((uint)seed * 7919));
                var hands = new Handed(f); var me = new Fighter(p); float dt = 1 / hz, t = 0, dead = 0, longest = 0, strike = -9, closest = 99, ended = -9, soon = 99; int both = 0, most = 0, many = 0, tries = 1, hurt = 0, signs = 0; string at = ""; bool acting = false; var was = new Dictionary<Foe, Mood>(); float health = f.focus; var said = new Queue<string>(); hands.last = () => string.Join("; ", said); Fight.trace = s => { said.Enqueue($"{t:0.00} {s}"); if (said.Count > 7) said.Dequeue(); };
                while (t < 200 && g.bout != null)
                {
                    me.Fight(dt); t += dt; if (g.bout == null || !f.On) continue; hands.Step(dt); if (f.lost) { tries++; me.Fight(3); t += 3; if (tries > 3) break; continue; }
                    int busy = 0; foreach (Foe e in f.foes) { if (e.Attacking) busy++; if (e.Attacking && e.opening != Opening.None) both++; was.TryGetValue(e, out Mood m); if (e.mood == Mood.Strike && m != Mood.Strike) { closest = Math.Min(closest, t - strike); strike = t; } if (e.mood == Mood.Wind && m != Mood.Wind && f.beat > 3 && busy > 1) many++; was[e] = e.mood; }
                    most = Math.Max(most, busy); bool act = f.foes.Any(e => e.act != null); if (acting && !act) ended = t; acting = act; if (f.focus < health - 0.5f) { hurt++; soon = Math.Min(soon, t - ended); } health = f.focus; if (f.tunes.Count > 0) signs++;
                    bool some = f.foes.Any(e => e.Up && !e.beaten && !e.Flies && G.Flat(e.Middle - f.head) < 5f), told = f.Bag != null || busy > 0 || f.foes.Any(e => e.opening != Opening.None && e.dazed >= 0.4f && !e.beaten); dead = f.beat > 0 && some && !told ? dead + dt : 0; if (dead > longest) { if (longest < 0.35f && dead >= 0.35f) at = $"{t:0.0} s: " + string.Join(" ", f.foes.Where(e => e.mood != Mood.Out).Select(e => $"{e.mood}/{e.opening}/{G.Flat(e.Middle - f.head):0.0}m{(e == f.mark ? "*" : "")}{(e == f.To ? ">" : "")} dazed {e.dazed:0.0} stun {e.stun:0.0} bound {e.bound:0.0} rise {e.rise:0.0} parry {e.parry} act {e.act?.name}")) + "; " + string.Join("; ", said); longest = dead; }
                }
                bool won = g.bout == null; Ok(won, $"Freeflow Test, start {seed}, {hz} Hz: won", $"{t:0} s, {tries} tries, {me.punches} punches, hit {hurt} times");
                Ok(both == 0 && signs == 0 && most <= 2 && many == 0, $"Freeflow Test, start {seed}, {hz} Hz: nobody is open and about to hit you at once, at most two at a time", $"{both} frames both, at most {most}, {many} too many in a string, {signs} old signs");
                Ok(closest >= 0.58f && soon >= 0.5f, $"Freeflow Test, start {seed}, {hz} Hz: never two blows at once, and none right after a big move", $"closest two {(closest > 90 ? "none" : closest.ToString("0.00") + " s")}, after a big move {(soon > 90 ? "none" : soon.ToString("0.00") + " s")}");
                Ok(longest <= 0.35f, $"Freeflow Test, start {seed}, {hz} Hz: always something to do", $"at most {longest:0.00} s without{(longest > 0.35f ? ", at " + at : "")}");
                hand.Add(hands); Ok(hands.Quiet <= 10 && hands.Crowd <= 1, $"Freeflow Test, start {seed}, {hz} Hz: only one of them makes a big movement at a time", $"somebody else waves {hands.Quiet:0.0}% of the time, two at once {hands.Crowd:0.0}%");
                Fight.trace = null;
                if (g.bout != null) typeof(Game).GetMethod("NoFight", In).Invoke(g, null);
            }
            Handed.Sum(hand, $"Freeflow Test, starts {from} and {to}, {hz} Hz", Ok);
        }
    }
}
