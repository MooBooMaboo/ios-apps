// Fighting, on a flat test floor: dotnet run -c Release -- fight
using System;
using System.Collections.Generic;
using System.Linq;
using Duskline;
using UnityEngine;

namespace DusklineChecks
{
    /// Somebody in a room with foes. Moves like a person: a reaction time, arms and head at human speed.
    public class Boxer
    {
        public readonly SolidWorld w = new SolidWorld(); public readonly Swinger p; public readonly Controls c = new Controls(); public readonly Fight f; public float hz = 72, t;
        public readonly List<Blow> log = new List<Blow>(); public readonly Vector3[] arm = { new Vector3(-0.22f, 1.25f, -0.3f), new Vector3(0.22f, 1.25f, -0.3f) };
        public int most; public float leastFront = 1, deepest; public bool bumped, clench; public string snag = ""; public Action tick;          // clench: squeezes grip and trigger with every punch, as people do

        public Boxer(bool walls = true, uint seed = 11)
        {
            w.Add(V(-60, -2, -60), V(60, 0, 60));
            if (walls) { w.Add(V(-60, 0, -14), V(60, 12, -12)); w.Add(V(14, 0, -60), V(16, 12, 60)); w.Add(V(-7, 0, 4), V(-5, 1.2f, 6)); }
            p = new Swinger(w); f = new Fight(w, seed) { help = false }; p.Teleport(V(0, 0.02f, 0)); c.look = V(0, 0, -1); f.tempo.left = 40; Go(0.3f); log.Clear();
        }
        public static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public void Go(float sec, Action<float> each = null)
        {
            for (int n = 0, all = (int)MathF.Round(sec * hz); n < all; n++)
            {
                float dt = 1 / hz; Vector3 a = arm[0], b = arm[1]; for (int i = 0; i < 2; i++) c.hands[i].vel = Vector3.zero;
                each?.Invoke(n / hz);
                for (int i = 0; i < 2; i++) { c.hands[i].pos = arm[i]; c.hands[i].tip = arm[i] + V(0, 0, -0.1f); Vector3 v = (arm[i] - (i == 0 ? a : b)) / dt; if (v.magnitude < 14) c.hands[i].vel = v; if (clench) { Vector3 from = p.pos + arm[i]; c.hands[i].fire = c.hands[i].reel = v.magnitude > 5.3f; f.Aim(i, from, c.look, true); c.hands[i].target = SwingLine.Find(w, from, c.look, true, true); } }
                f.Hands(p, c); bool over = p.vaulting > 0; p.Step(dt, c); f.Step(dt, p, c); t += dt; if (clench && snag == "") for (int i = 0; i < 2; i++) if (f.grip[i] != null) snag = $"hand {i} took hold of somebody"; else if (p.lines[i].state != LineState.Idle || f.lines[i].state != LineState.Idle) snag = $"hand {i} shot a web";
                most = Math.Max(most, f.foes.Count(e => e.Attacking)); foreach (Blow q in f.blows) if (q.type == Hit.Warn) leastFront = MathF.Min(leastFront, G.Dot(G.Norm(q.foe.pos - f.head), c.look));
                foreach (Foe e in f.foes) if (!e.Flies) deepest = MathF.Max(deepest, e.mood == Mood.Air || e.mood == Mood.Down || e.mood == Mood.Out ? e.body.p.Max(Inside) : Inside(e.pos + G.Up * 0.9f));          // off his feet he can hang bent over an edge: then it is the body itself
                log.AddRange(f.blows); f.blows.Clear(); bumped = over || p.events.Any(e => e.type != Did.Boost); p.events.Clear(); foreach (SwingLine l in f.lines) l.events.Clear(); foreach (SwingLine l in p.lines) l.events.Clear(); tick?.Invoke();
            }
        }
        float Inside(Vector3 q)
        {
            float d = 0; for (int id = 0; id < w.lo.Count; id++) { Vector3 a = q - w.lo[id], b = w.hi[id] - q; float m = MathF.Min(MathF.Min(MathF.Min(a.x, b.x), MathF.Min(a.y, b.y)), MathF.Min(a.z, b.z)); d = MathF.Max(d, m); }
            return d;
        }
        public int Count(Hit h) => log.Count(b => b.type == h);
        /// Straight from the shoulder at a place in the world, at this speed, and back.
        public void Punch(int i, Vector3 at, float speed)
        {
            Vector3 home = arm[i], to = at - p.pos; to += G.Norm(to - home) * 0.06f; float len = G.Dist(home, to);
            Go(len / speed, _ => arm[i] = Vector3.MoveTowards(arm[i], to, speed / hz)); Go(len / 1.4f + 0.05f, _ => arm[i] = Vector3.MoveTowards(arm[i], home, 1.4f / hz));
        }
        /// The same with an arm as long as a person's: 62 cm from the shoulder to the fist, and no further.
        public void Reach(int i, Vector3 at, float speed)
        {
            Vector3 sho = p.pos + V(i == 0 ? -0.18f : 0.18f, 1.40f, -0.05f); Punch(i, sho + G.Limit(at - sho, 0.56f), speed);
        }
        /// Both hands up, and thrown down.
        public void Down(float speed = 4.5f)
        {
            Vector3 a = arm[0], b = arm[1]; void To(Vector3 l, Vector3 r, float v) { float len = MathF.Max(G.Dist(arm[0], l), G.Dist(arm[1], r)); Go(len / v, _ => { arm[0] = Vector3.MoveTowards(arm[0], l, v / hz); arm[1] = Vector3.MoveTowards(arm[1], r, v / hz); }); }
            To(V(-0.2f, 1.5f, -0.35f), V(0.2f, 1.5f, -0.35f), 1.5f); Go(0.1f); To(V(-0.2f, 1.0f, -0.35f), V(0.2f, 1.0f, -0.35f), speed); Go(0.1f); To(a, b, 1.5f);
        }
        /// One hand across in front of you at this speed.
        public void Across(int i, float speed = 4.5f, float wide = 0.35f)
        {
            Vector3 home = arm[i]; float s = i == 0 ? -1 : 1; void To(Vector3 q, float v) => Go(G.Dist(arm[i], q) / v, _ => arm[i] = Vector3.MoveTowards(arm[i], q, v / hz)); To(V(s * wide, 1.45f, -0.45f), 1.5f); Go(0.2f); To(V(-s * wide, 1.45f, -0.45f), speed); Go(0.1f); To(home, 1.5f);
        }
        /// Quick squeezes of the grip, a hand pointed roughly at them: the first does nothing, each one after it is a shot.
        public void Shots(int i, Foe e, int n, float off = 0, float each = 0.16f)
        {
            for (int k = 0; k <= n; k++) Go(each, t => { Vector3 h = p.pos + arm[i], d = G.Norm(e.Middle - h); f.Aim(i, h, G.Norm(d + V(off, 0, 0)), true); c.hands[i].reel = t < each * 0.5f; });
            c.hands[i].reel = false; Go(0.35f);
        }
        /// A web from each hand, one on each of these, and what the arms do after that: 1 both pulled back, 2 clapped together, 0 nothing.
        public void Webs(Foe a, Foe b, Part q, int then, float speed = 4.5f)
        {
            Vector3 l = arm[0], r = arm[1]; void Hold(float _) { c.hands[0].fire = c.hands[1].fire = true; } float far = MathF.Max(G.Dist(a.pos, p.pos), G.Dist(b.pos, p.pos));
            for (int i = 0; i < 2; i++) { Vector3 h = p.pos + arm[i]; f.Aim(i, h, G.Norm((i == 0 ? a : b).At(q) - h), true); } Go(far * 0.012f + 0.2f, Hold); Vector3 m = (l + r) * 0.5f, back = G.Norm(p.pos - (a.pos + b.pos) * 0.5f);
            if (then == 1) Go(0.6f / speed, _ => { Hold(0); for (int i = 0; i < 2; i++) arm[i] += back * (speed / hz); });
            if (then == 2) { Go(0.25f, _ => { Hold(0); arm[0] = Vector3.MoveTowards(arm[0], l + V(-0.2f, 0, 0), 1.5f / hz); arm[1] = Vector3.MoveTowards(arm[1], r + V(0.2f, 0, 0), 1.5f / hz); }); Go(0.8f / speed, _ => { Hold(0); arm[0] = Vector3.MoveTowards(arm[0], m + V(-0.05f, 0, 0), speed / hz); arm[1] = Vector3.MoveTowards(arm[1], m + V(0.05f, 0, 0), speed / hz); }); }
            if (then == 0) return; c.hands[0].fire = c.hands[1].fire = false; Go(0.3f, _ => { arm[0] = Vector3.MoveTowards(arm[0], l, 3 / hz); arm[1] = Vector3.MoveTowards(arm[1], r, 3 / hz); });
        }
        /// A or X, for a tenth of a second.
        public void Up() { Go(0.1f, _ => c.jump = true); c.jump = false; }
        /// Point a hand at a part and hold the trigger.
        public void Web(int i, Foe e, Part q) { Vector3 h = p.pos + arm[i]; f.Aim(i, h, G.Norm(e.At(q) - h), true); }
    }

    public static class Fights
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public static void Dodge(Action<bool, string, string> Ok)
        {
            // Stand still and you get hit; lean away after the warning and you do not.
            foreach (float hz in new[] { 72f, 120f })
            {
                int still = 0, swings = 0; for (int k = 0; k < 4; k++) { var b = new Boxer(true, (uint)(k + 1)) { hz = hz }; b.f.Add(FoeKind.Runner, V(k - 1.5f, 0, -5)); b.Go(8); still += b.Count(Hit.Hurt); swings += b.Count(Hit.Swing); }
                Ok(still >= 8 && still >= swings - 4, $"stand still at {hz:0} Hz and you get hit", $"{still} of {swings} swings land");
                foreach (FoeKind kind in new[] { FoeKind.Runner, FoeKind.Cutter, FoeKind.Shield, FoeKind.Loader })
                {
                    int hurt = 0, dodged = 0, warned = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        var b = new Boxer(true, (uint)(k + 1)) { hz = hz }; Foe e = b.f.Add(kind, V(k - 1.5f, 0, -5)); float warn = -9, side = 1; int heard = 0;
                        b.Go(12, t =>
                        {
                            if (b.Count(Hit.Warn) > heard) { heard++; warn = t; side = -side; }
                            float since = t - warn; bool act = since > 0.35f && since < 1.5f;                       // a third of a second to notice
                            Vector3 to = V(0, 1.65f, 0); if (act) to = e.move == Move.Slash ? V(0, 1.05f, 0.1f) : V(side * 0.42f, 1.5f, 0.05f);
                            b.c.head = Vector3.MoveTowards(b.c.head, to, (e.move == Move.Slash ? 1.9f : 1.5f) / hz);
                            b.c.jump = e.move == Move.Slam && since > 0.75f && since < 0.8f;                                  // arms up: jump before they come down
                        });
                        hurt += b.Count(Hit.Hurt); dodged += b.Count(Hit.Dodge); warned += b.Count(Hit.Warn);
                    }
                    Ok(dodged >= 6 && hurt <= warned / 6, $"{kind}: move like a person after the warning and it misses, at {hz:0} Hz without slow motion", $"{warned} warnings, {dodged} dodged, {hurt} landed");
                }
            }

        }

        public static void Run(Action<bool, string, string> Ok)
        {
            // Whose turn it is.
            { var b = new Boxer(); for (int k = 0; k < 8; k++) b.f.Add(k < 5 ? FoeKind.Runner : k < 7 ? FoeKind.Gunner : FoeKind.Cutter, new Basis(G.Up, k * 0.78f) * V(0, 0, -7)); float turn = 0; b.f.help = true;
              b.Go(30, t => { b.f.focus = 100; b.f.lost = false; turn += 0.5f / 72 * MathF.Sin(t * 0.7f); b.c.look = new Basis(G.Up, turn * 3) * V(0, 0, -1); });
              float gap = float.PositiveInfinity; for (int i = 0; i < 8; i++) for (int k = i + 1; k < 8; k++) if (b.f.foes[i].Up && b.f.foes[k].Up) gap = MathF.Min(gap, G.Flat(b.f.foes[i].pos - b.f.foes[k].pos));
              Ok(b.most == 2 && b.Count(Hit.Warn) > 15, "eight around you: never more than two at once", $"{b.Count(Hit.Warn)} attacks, {b.most} at once"); Ok(b.leastFront > -0.35f, "and they start where you can see them", $"furthest round {MathF.Acos(b.leastFront) * 57.3f:0} degrees"); Ok(b.deepest < 0.05f && gap > 0.35f, "nobody stands inside a wall or in somebody else", $"{b.deepest:0.00} m, {gap:0.00} m apart"); }

            // Fists.
            { var b = new Boxer(); Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -0.95f)); e.still = true; e.cool = 99; b.p.vel = V(0, 0, 0); b.arm[1] = V(0.1f, 1.3f, -0.45f); b.Go(1); Ok(b.Count(Hit.Punch) == 0, "a hand held still never counts as a punch", "");
              float h0 = e.health; b.arm[1] = V(0.2f, 1.25f, -0.15f); b.Go(0.3f); b.log.Clear(); b.Punch(1, e.At(Part.Head), 1.2f); int slow = b.Count(Hit.Punch); b.Punch(1, e.At(Part.Body), 4f); float h1 = e.health; b.Go(4.5f); e.still = true; e.cool = 99; b.log.Clear(); b.Punch(1, e.At(Part.Head), 5.5f);
              Ok(slow == 0 && h1 < h0 && h1 > 0 && b.Count(Hit.Punch) == 1 && e.health < h1 - (h0 - h1), "a tap does nothing, a punch hurts, a hard one to the head hurts more", $"{h0:0} to {h1:0} to {e.health:0}"); }
            { Vector3 Fly(bool foe) { var b = new Boxer(false); b.p.Teleport(V(0, 5, 0)); b.p.vel = V(0, 2, -5.5f); if (foe) { Foe e = b.f.Add(FoeKind.Loader, V(0, 3, -2.4f)); e.mood = Mood.Rest; } b.arm[0] = V(-0.2f, 1.3f, -0.2f); b.Go(0.05f); b.Punch(0, b.p.pos + V(-0.1f, 1.4f, -0.8f), 5); b.Go(0.3f); return b.p.pos + b.p.vel; }
              Ok(Fly(true) == Fly(false), "punching in the air never shoves you", ""); }
            { var b = new Boxer(); Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -0.95f)); e.still = true; e.cool = 99; b.arm[1] = V(0.05f, 0.95f, -0.62f); b.Go(0.1f); float top = 0; b.Go(0.09f, _ => b.arm[1] += V(0, 5.5f, -1.2f) / 72); b.Go(0.6f, _ => top = MathF.Max(top, e.pos.y)); Ok(top > 0.6f, "an uppercut takes them off their feet", $"{top:0.0} m up"); }
            { var b = new Boxer(); Foe e = b.f.Add(FoeKind.Shield, V(0, 0, -1.05f), MathF.PI); e.still = true; e.cool = 99; b.Go(0.4f); e.cool = 99; b.Punch(1, e.At(Part.Body), 4); float front = e.health; bool rang = b.Count(Hit.Clang) > 0; b.p.Teleport(V(0, 0.02f, -2.1f)); b.c.look = V(0, 0, 1); b.arm[1] = V(0.1f, 1.25f, 0.2f); e.cool = 99; b.Go(0.02f); b.Punch(1, e.At(Part.Body), 4); Ok(front == 80 && rang && e.health < 80, "a shield stops fists from the front, not from behind", $"{front:0}, then {e.health:0}"); }

            // A fist is solid, and a head goes where it is hit.
            foreach (bool slow in new[] { false, true })
                foreach (var (name, at, way) in new[] { ("a jab to the face", V(0, 0, 0), V(0, 0, -1)), ("a hook to the jaw", V(0, -0.03f, 0.07f), V(-1, 0, 0)), ("an uppercut", V(0, -0.03f, 0.07f), V(0, 1, 0)) })
                {
                    bool up = way.y > 0; var b = new Boxer(false); Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -0.9f)); e.cool = 99; b.Go(0.3f); e.cool = 99; Vector3 from = e.body.p[Flesh.HEAD] + at - way * 0.45f; b.arm[1] = from - b.p.pos; b.f.tempo.left = 90; b.Go(0.1f); float hit = -1, deep = 0, most = 0, when = 0, last = 0; bool stood = true;
                    b.Go(2.5f, t =>
                    {
                        b.f.tempo.on = slow; b.f.tempo.left = 60; b.f.tempo.rate = slow ? 0.3f : 1f; b.arm[1] = from + way * MathF.Max(0, t < 0.2f ? MathF.Min(t * 5f, 0.6f) : 0.6f - (t - 0.2f) * 3f) - b.p.pos; if (hit < 0 && b.Count(Hit.Punch) > 0) hit = t; if (hit < 0) return;
                        if (t < 0.4f) deep = MathF.Max(deep, 0.158f - G.Dist(b.f.palm[1], e.body.p[Flesh.HEAD])); last = MathF.Acos(MathF.Min(1, G.Norm(e.body.p[Flesh.HEAD] - (e.body.p[2] + e.body.p[3]) * 0.5f).y)) * 57.3f + e.body.turn.magnitude * 57.3f; if (t < hit + (up && !slow ? 0.25f : 0.45f) && last > most) { most = last; when = t - hit; } stood &= e.Up;
                    });
                    Ok(b.Count(Hit.Punch) == 1 && deep < 0.02f && most > (up ? 20 : 40) && when < (slow ? 0.45f : 0.25f) && (up || (stood && last < 15)), $"{name}{(slow ? " in slow motion" : "")}: the glove stops at the skin, the head snaps back and comes up again", $"{b.Count(Hit.Punch)} hit, {deep * 100:0.0} cm in, {most:0} degrees after {when:0.00} s, {last:0} at the end, on their feet {stood}");
                }
            // With arms as long as yours: up close by web, then a few by hand, without anybody being put in place.
            foreach (float away in new[] { 11f, 25f }) foreach (bool slow in new[] { false, true })
            {
                var b = new Boxer(false); Foe e = b.f.Add(FoeKind.Runner, V(0.4f, 0, -away)); e.cool = 99; b.Go(0.05f); b.f.tempo.left = 99; if (slow) { b.c.slow = true; b.Go(0.05f); b.c.slow = false; b.Go(0.2f); }
                b.Webs(e, e, Part.Body, 1); for (int k = 0; k < 40 && b.Count(Hit.Strike) == 0; k++) b.Go(0.1f, _ => { b.f.tempo.left = MathF.Max(b.f.tempo.left, 30); e.cool = 99; }); b.Go(0.3f);
                bool landed = b.Count(Hit.Strike) == 1; e.health = 60; if (b.f.tempo.on) { b.c.slow = true; b.Go(0.05f); b.c.slow = false; b.Go(0.3f); } b.f.tempo.left = 40; int was = b.Count(Hit.Punch); float gap = G.Flat(e.pos - b.p.pos);
                for (int k = 0; k < 4 && e.Up; k++) { e.cool = 99; e.health = 60; b.c.look = G.Norm(new Vector3(e.pos.x - b.p.pos.x, 0, e.pos.z - b.p.pos.z)); b.Reach(k % 2, k == 0 ? e.body.p[Flesh.HEAD] : e.body.Middle + G.Up * 0.15f, 5); } int hits = b.Count(Hit.Punch) - was;
                Ok(landed && hits >= 3, $"both arms from {away:0} m{(slow ? " in slow motion" : "")}, then your own fists reach them", $"landed {landed}, {gap:0.00} m away, {hits} of 4 punches with a 62 cm arm");
            }

            // What a fight should feel like: they stay in front of you.
            foreach (FoeKind kind in new[] { FoeKind.Runner, FoeKind.Cutter })
            {
                var b = new Boxer(false); Foe e = b.f.Add(kind, V(0, 0, -1.05f)); e.cool = 99; b.Go(0.3f); int hits = 0; float far = 0, folded = 0;
                for (int k = 0; k < 9 && e.Up; k++) { e.cool = 99; int was = b.Count(Hit.Punch); b.Punch(k % 2, e.body.p[Flesh.HEAD] * 0.5f + e.body.Middle * 0.5f, 6); if (b.Count(Hit.Punch) > was) hits++; if (e.Up) far = MathF.Max(far, G.Flat(e.pos)); }
                bool gone = e.beaten; b.Go(3f); folded = G.Flat(e.Middle);
                Ok(hits >= 2 && hits <= 5 && gone && far < 1.6f && folded > 0.2f && e.mood == Mood.Out, $"{kind}: hard punches land in a row, he stays within reach until the last one, and that one drops him", $"{hits} hits, at most {far:0.00} m away on his feet, lying at {folded:0.00} m");
            }
            void Upper(Boxer b, Foe e) { b.arm[1] = V(0.05f, 0.85f, -0.45f); b.Go(0.1f); Vector3 chin = e.body.p[Flesh.HEAD] - b.p.pos; b.Go(0.14f, _ => b.arm[1] = Vector3.MoveTowards(b.arm[1], V(chin.x, 2.0f, chin.z), 6f / b.hz)); }
            foreach (float hz in new[] { 72f, 120f }) foreach (FoeKind kind in new[] { FoeKind.Runner, FoeKind.Cutter }) foreach (bool slow in new[] { false, true })
            {
                var b = new Boxer(false) { hz = hz }; Foe e = b.f.Add(kind, V(0, 0, -0.95f)), by = b.f.Add(FoeKind.Runner, V(2.4f, 0, -1.6f)); foreach (Foe q in b.f.foes) { q.still = true; q.cool = 99; } b.Go(0.3f); if (slow) { b.f.tempo.left = 90; b.c.slow = true; b.Go(0.05f); b.c.slow = false; b.Go(0.2f); }
                Upper(b, e); bool alone = b.f.up == null && !e.Up && b.p.grounded; b.Up(); float top = 0, apart = 0, drift = 0, near = 9, jolt = 0; bool up = b.f.up == e; int hits = 0; float t0 = b.t; void See(float _) { if (b.f.up != e) return; top = MathF.Max(top, b.p.pos.y); if (b.t - t0 > 0.5f) { apart = MathF.Max(apart, G.Flat(e.Middle - b.f.head)); near = MathF.Min(near, G.Flat(e.Middle - b.f.head)); } drift = MathF.Max(drift, G.Flat(b.p.pos)); jolt = MathF.Max(jolt, b.p.accel.magnitude); }
                b.arm[1] = V(0.22f, 1.25f, -0.3f); b.Go(0.7f, See); for (int k = 0; k < 6 && b.f.up == e; k++) { int was = b.Count(Hit.Punch); Vector3 at = e.body.Middle + G.Up * 0.12f; Vector3 home = b.arm[k % 2]; int i = k % 2; b.Go(0.16f, t => { See(t); b.arm[i] = Vector3.MoveTowards(b.arm[i], e.body.Middle + G.Up * 0.12f - b.p.pos + V(0, 0, -0.1f), 5.5f / hz); }); hits += b.Count(Hit.Punch) - was; b.Go(0.2f, t => { See(t); b.arm[i] = Vector3.MoveTowards(b.arm[i], home, 3f / hz); }); }
                bool smashed = b.Count(Hit.Smash) == 1; float t1 = b.t, land = 0; b.Go(4, _ => { if (land == 0 && b.p.grounded) land = b.t - t1; }); bool shook = b.Count(Hit.Ground) >= 1;
                Ok(alone && up && top > 8 && hits == 4 && smashed && shook && apart < 1.4f && near > 0.4f && drift < 0.6f && land > 0 && land < 2.6f && b.p.pos.y < 0.1f && G.Flat(b.p.pos) < 3 && e.Middle.y < 1.5f && e.beaten && b.Count(Hit.Hurt) == 0, $"{kind}{(slow ? " in slow motion" : "")} at {hz:0} Hz: an uppercut sends him up alone, A takes you with him, four hits, the last one slams him down, and you land after him", $"up {top:0.0} m, {hits} hits, {near:0.00} to {apart:0.00} m apart, drifted {drift:0.0} m, on the ground after {land:0.0} s, {e.mood} {e.health:0} left, jolt {jolt:0}");
            }
            { var b = new Boxer(false); Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -0.95f)); e.still = true; e.cool = 99; b.Go(0.3f); Upper(b, e); b.Up(); bool up = b.f.up == e; b.Go(6); Ok(up && b.f.up == null && b.p.grounded && b.p.pos.y < 0.1f && e.Middle.y < 1.3f, "do nothing up there and you both come down again", $"up {up}, now at {b.p.pos.y:0.0} m, {e.mood}"); }
            { var b = new Boxer(false); b.w.Add(V(-20, 3.2f, -20), V(20, 4, 20)); Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -0.95f)); e.still = true; e.cool = 99; b.Go(0.3f); float top = 0; Upper(b, e); b.Up(); b.Go(3, _ => top = MathF.Max(top, MathF.Max(b.p.pos.y + 1.7f, e.body.p[Flesh.HEAD].y))); Ok(top < 3.25f, "under a roof nobody goes through it", $"highest {top:0.0} of 3.2 m"); }
            foreach (FoeKind kind in new[] { FoeKind.Runner, FoeKind.Shield, FoeKind.Loader })
            {
                var b = new Boxer(); Foe e = b.f.Add(kind, V(0.4f, 0, -11)); e.cool = 99; b.Go(0.05f); float t0 = b.t, hit = 0; b.Webs(e, e, kind == FoeKind.Shield ? Part.Gear : Part.Body, 1); for (int k = 0; k < 90 && hit == 0; k++) { b.Go(1 / 72f); if (b.Count(Hit.Strike) > 0) hit = b.t - t0; } float d = G.Flat(e.pos - b.p.pos);
                Ok(hit > 0 && hit < 1.6f && e.Up && e.open > 0 && d < 1.9f && e.health < e.can.health && (kind != FoeKind.Shield || !e.gear) && G.Len(b.p.vel) < 3, $"{kind}: both arms from 11 m, you land on him and leaves them open in front of you", $"after {hit:0.00} s, {d:0.0} m away, {e.can.health:0} to {e.health:0}, {e.mood}");
            }
            {
                var b = new Boxer(); Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -9)); b.f.tempo.left = 60; b.f.tempo.Step(0.01f, true, true); for (int k = 0; k < 40; k++) b.f.tempo.Step(1 / 72f, true, true); bool on = b.f.tempo.on; Vector3 a = e.pos; b.Go(0.5f); float slow = G.Dist(a, e.pos); b.f.tempo.Step(0.01f, false, true); b.f.tempo.Step(0.01f, true, true); bool off = !b.f.tempo.on; for (int k = 0; k < 40; k++) b.f.tempo.Step(1 / 72f, false, true); a = e.pos; b.Go(0.5f); float full = G.Dist(a, e.pos);
                b.f.tempo.Step(0.01f, true, false); float last = 0; while (b.f.tempo.on && last < 20) { b.f.tempo.Step(1 / 72f, false, true); last += 1 / 72f; }
                Ok(on && off && slow < full * 0.45f && slow > 0.1f && last > 1 && last < 7, "slow motion: a press turns it on, another off, they slow to a third, and it runs out", $"{slow:0.0} m against {full:0.0} m in half a second, then lasted {last:0.0} s");
            }
            {
                var b = new Boxer(false); Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -1)); e.cool = 99; b.Go(0.2f); float had = b.f.tempo.left; b.Down(); bool early = b.Count(Hit.Finish) == 0; b.f.charged = true; b.Down(); bool done = b.Count(Hit.Finish) == 1 && !b.f.charged && b.f.tempo.left >= had; b.Go(2); Ok(early && done && e.mood == Mood.Out, "nine in a row: both hands down finishes whoever you look at, and costs no focus. Without the nine it does nothing", $"early {early}, {e.mood}, focus {had:0} then {b.f.tempo.left:0}");
                b = new Boxer(false); e = b.f.Add(FoeKind.Runner, V(0, 0, -0.85f)); e.cool = 99; e.still = true; b.Go(0.2f); b.arm[0] = V(-0.08f, 1.3f, -0.35f); b.arm[1] = V(0.08f, 1.3f, -0.35f); b.Go(0.2f); Vector3 m = e.body.Middle; b.Go(0.6f, _ => { for (int i = 0; i < 2; i++) b.arm[i] += V(0, 0, -0.9f) / 72; }); float by = m.z - e.body.Middle.z; Ok(b.Count(Hit.Punch) == 0 && by > 0.08f && by < 1.2f, "a slow push with both hands shoves them, and is no punch", $"{by * 100:0} cm");
            }

            { var b = new Boxer(false); Foe e = b.f.Add(FoeKind.Loader, V(0, 0, -1), MathF.PI); e.cool = 99; b.Go(0.2f); b.f.Harm(e, 9999, V(0, 1, -1)); float t = 0; int hits = 0; while (e.mood != Mood.Out && t < 20) { int was = b.Count(Hit.Punch); b.Punch(hits++ % 2, e.Middle, 7); b.p.Teleport(V(e.pos.x, 0.02f, e.pos.z + 0.9f)); t += 0.4f; } Ok(e.mood == Mood.Out && t < 12, "somebody who is beaten comes down, however fast you keep hitting", $"{e.mood} after {t:0.0} s"); }

            // Coming in at speed.
            { float[] far = new float[2]; bool kept = true; for (int k = 0; k < 2; k++) { var b = new Boxer(false); Foe e = b.f.Add(FoeKind.Runner, V(0, 0, -6)); e.mood = Mood.Rest; e.t = -9; b.p.Teleport(V(0, 1.2f, 0)); b.p.vel = V(0, 3, k == 0 ? -8 : -20); float v0 = 0; b.Go(0.8f, _ => { if (v0 == 0 && b.Count(Hit.Kick) > 0) v0 = b.p.vel.z; }); kept &= b.p.vel.z < (k == 0 ? -4 : -15) || b.p.grounded; b.Go(1.5f); far[k] = -6 - e.pos.z; if (k == 1) kept &= e.mood == Mood.Out; }
              Ok(far[1] > far[0] * 1.6f && far[0] > 0.8f && kept, "a swing kick sends them further the faster you come, and costs you nothing", $"{far[0]:0.0} m at 8 m/s, {far[1]:0.0} m at 20"); }

            // Webs on people.
            Foe One(Boxer b, FoeKind k, float dist) { Foe e = b.f.Add(k, V(0.4f, 0, -dist), MathF.PI); e.cool = 99; b.Go(0.05f); e.cool = 99; return e; }
            void Pull(Boxer b, Foe e, Part q, int hands, float speed) { for (int i = 2 - hands; i < 2; i++) b.Web(i, e, q); b.Go(0.15f, _ => { for (int i = 2 - hands; i < 2; i++) b.c.hands[i].fire = true; }); b.Go(0.45f / speed, _ => { for (int i = 2 - hands; i < 2; i++) { b.c.hands[i].fire = true; b.arm[i] += V(0, 0, speed / b.hz); } }); }
            foreach (FoeKind kind in new[] { FoeKind.Runner, FoeKind.Gunner, FoeKind.Cutter, FoeKind.Loader })
            {
                int need = kind == FoeKind.Loader ? 10 : 5; var b = new Boxer(false); Foe e = One(b, kind, 7); e.still = true; b.Shots(1, e, 0); b.Shots(1, e, 0); bool one = e.shots == 0 && b.Count(Hit.Shoot) == 0; b.Shots(1, e, need - 1); bool almost = e.shots == need - 1 && e.bound <= 0; b.Shots(0, e, 1); bool held = e.bound > 5 && e.Up; Vector3 at = e.pos; float moved = 0, time = 0; int hurt = b.Count(Hit.Swing) + b.Count(Hit.Shot); e.cool = 0; e.still = false;
                b.p.Teleport(e.pos + V(0, 0.02f, e.heavy ? 1.15f : 0.95f)); b.Go(0.1f); int hits = b.Count(Hit.Punch); float h0 = e.health; bool up = true; for (int k = 0; k < 4 && e.bound > 0; k++) { b.Punch(k % 2, e.At(Part.Body) + G.Up * 0.1f, 6); up &= e.Up || e.beaten; e.health = e.can.health; } hits = b.Count(Hit.Punch) - hits; moved = G.Flat(e.pos - at); bool out_ = e.mood == Mood.Out;
                b.p.Teleport(V(0, 0.02f, 30)); while (e.bound > 0 && time < 12) { b.Go(0.1f); time += 0.1f; } bool loose = b.Count(Hit.Burst) == 1 && e.Up && e.shots == 0;
                Ok(one && almost && held && hits == 4 && up && !out_ && moved < 0.15f && loose, $"{kind}: single presses do nothing, {need} web bullets hold them on their feet, you can hit them all you like, then they burst out", $"single {one}, {need - 1}: {almost}, {need}: {held}, {hits} hits, on their feet {up}, moved {moved * 100:0} cm, burst out after {time:0.0} s more {loose}");
            }
            { var b = new Boxer(false); Foe e = One(b, FoeKind.Runner, 12); e.still = true; b.Shots(1, e, 6, 0.06f); Ok(e.bound > 0, "web bullets forgive a hand that points a little beside them", $"{e.shots} of 5 from 12 m"); }
            { var b = new Boxer(false); Foe e = One(b, FoeKind.Runner, 7); e.still = true; b.Shots(1, e, 3); int had = e.shots; b.Go(20, _ => e.cool = 99); Ok(had == 3 && e.shots == 0, "leave them alone and the web comes off again", $"{had}, then {e.shots}"); }
            { var b = new Boxer(false); Foe e = One(b, FoeKind.Shield, 7); e.still = true; b.Shots(1, e, 2); bool stopped = e.shots == 0 && e.gear; b.Shots(1, e, 1); bool off = !e.gear; b.Shots(1, e, 5); Ok(stopped && off && e.bound > 0, "a shield takes three web bullets, then it is too heavy to hold", $"stopped {stopped}, off {off}, then {e.shots} of 5"); }
            { var b = new Boxer(); Foe e = One(b, FoeKind.Runner, 9); Pull(b, e, Part.Body, 1, 4); b.c.hands[1].fire = false; float d0 = 9; b.Go(1.2f, _ => b.c.hands[1].fire = false); float d1 = G.Flat(e.pos - b.p.pos); Ok(b.Count(Hit.Yank) == 1 && d1 < 4.5f && d1 > 0.5f && b.p.grounded && b.p.pos.magnitude < 0.2f, "one hard pull brings them to you, and you stay where you are", $"from {d0:0} m to {d1:0.0} m"); }
            { var b = new Boxer(); Foe e = One(b, FoeKind.Gunner, 10); Pull(b, e, Part.Gear, 1, 4); bool taken = !e.gear && b.f.things.Count == 1; b.Go(4, _ => b.c.hands[1].fire = false); int shots = b.Count(Hit.Shot); Ok(taken && shots == 0, "pull the pistol out of a hand and nobody shoots any more", $"taken {taken}, {shots} shots after"); }
            { var b = new Boxer(); Foe e = One(b, FoeKind.Runner, 12); float v = 0; Pull(b, e, Part.Body, 2, 4); b.Go(0.8f, _ => { b.c.hands[0].fire = b.c.hands[1].fire = true; v = MathF.Max(v, b.p.vel.magnitude); }); float d = G.Flat(e.pos - b.p.pos); Ok(b.Count(Hit.Dash) == 1 && d < 1.5f && d > 0.6f && v < 21 && e.open > 0 && b.p.vel.magnitude < 3, "both arms: you fly to them and stop at arm's length, and they are wide open", $"{d:0.0} m away, {v:0} m/s on the way"); }
            { var b = new Boxer(); Foe e = One(b, FoeKind.Runner, 10); e.still = true; b.Shots(1, e, 3); b.w.Add(V(-5, 0, e.pos.z - 2.2f), V(5, 8, e.pos.z - 1.6f)); b.f.Harm(e, 5, V(0, 2, -9)); b.Go(1.5f); Ok(e.fate == Fate.Stuck, "half webbed and knocked into a wall: they stick to it", $"{e.mood} {e.fate}"); }
            { var b = new Boxer(); Foe e = One(b, FoeKind.Loader, 7); Pull(b, e, Part.Body, 1, 4); bool stood = e.Up; b.c.hands[1].fire = false; b.arm[1] = V(0.22f, 1.25f, -0.3f); b.Go(0.3f); Ok(stood && b.Count(Hit.Slam) == 0, "the big one: a pull does not move it", $"{e.mood}"); }
            {
                // Every way of hitting it that you have: how many does it take?
                var b = new Boxer(false); Foe e = One(b, FoeKind.Loader, 1.2f); e.still = true; int hits = 0; float t0 = b.t, bare = 0; while (e.mood != Mood.Out && !e.beaten && hits < 200) { e.cool = 99; b.f.tempo.left = 0; b.p.Teleport(V(e.pos.x, e.pos.y + 0.02f, e.pos.z + 1.2f)); int was = b.Count(Hit.Punch); Combos.Do(b, e, Combos.Mix(hits), 1 - hits / 2 % 2); hits += Math.Max(b.Count(Hit.Punch) - was, 0); if (bare == 0 && !e.gear) bare = hits; if (b.t - t0 > 200) break; }
                Ok(hits >= 28 && hits <= 75 && bare > 10, "the big one takes a lot of hitting, and loses its helmet half way", $"{hits} hard punches in {b.t - t0:0} s, helmet off after {bare}");
                b = new Boxer(false); e = One(b, FoeKind.Loader, 1.2f); e.still = true; e.health = 300; b.f.charged = true; b.Go(0.1f); b.Down(); Ok(b.Count(Hit.Finish) == 1 && e.mood != Mood.Out && e.health > 80 && e.health < 200, "a finisher hurts the big one, and does not end it", $"{e.health:0} left of 300");
            }
            {
                // Somebody who stands a few steps away and looks past them: swing, and you are there.
                int all = 0, landed = 0, inside = 0; float far = 0, worst = 0; string miss = "";
                foreach (FoeKind kind in new[] { FoeKind.Runner, FoeKind.Cutter, FoeKind.Loader }) foreach (float away in new[] { 1.4f, 2.0f, 2.8f, 3.6f }) foreach (float turn in new[] { -0.45f, -0.2f, 0.2f, 0.45f })
                {
                    var b = new Boxer(false); Foe e = b.f.Add(kind, new Basis(G.Up, turn) * V(0, 0, -away)); e.still = true; e.cool = 99; b.Go(0.3f); e.cool = 99; float gap = G.Flat(e.pos); all++; b.Punch(all % 2, b.p.pos + new Basis(G.Up, turn * 0.5f) * V(all % 2 == 0 ? -0.1f : 0.1f, 1.35f, -0.62f), 5); b.Go(0.45f); float left = G.Flat(e.pos - b.p.pos);
                    if (b.Count(Hit.Punch) >= 1) landed++; else miss += $" {kind} {away} {turn}"; far = MathF.Max(far, gap); worst = MathF.Max(worst, left); if (left < 0.35f) inside++;
                }
                Ok(landed >= all * 0.95f && inside == 0 && worst < 1.9f, "stand up to 3.6 m away and 26 degrees off, swing, and the punch still lands", $"{landed} of {all}, then at most {worst:0.0} m away{(miss == "" ? "" : ", missed:" + miss)}");
                bool Falls(Action<Boxer> set) { var b = new Boxer(false); b.w.Add(V(-1, 20, -0.6f), V(1, 22, 5)); b.w.Add(V(-1, 20, -9), V(1, 22, -2.2f)); b.p.Teleport(V(0, 22.02f, 0)); Foe e = b.f.Add(FoeKind.Runner, V(0, 22, -3)); e.still = true; e.cool = 99; b.Go(0.2f); set(b); b.Punch(1, b.p.pos + V(0, 1.35f, -0.62f), 5); b.Go(0.6f); return b.p.pos.y < 21.5f || b.p.pos.z < -0.9f; }
                Ok(!Falls(_ => { }), "but never across a gap", "");
            }
            { var b = new Boxer(); Foe e = One(b, FoeKind.Runner, 6), c2 = One(b, FoeKind.Cutter, 4); c2.pos = V(0.2f, 0, -3); c2.still = true; b.Web(1, e, Part.Body); b.Go(1.2f, _ => b.c.hands[1].fire = true); Ok(b.Count(Hit.Cut) == 1 && b.f.lines[1].state == LineState.Idle && b.p.lines[1].state == LineState.Idle, "a blade next to your web cuts it", ""); }

            // Bodies.
            {
                var b = new Boxer(); Foe e = One(b, FoeKind.Runner, 1.2f); b.Go(0.5f, _ => e.cool = 99); Flesh q = e.body; Vector3 right = q.p[Flesh.SHO + 1]; b.f.Harm(e, 5, V(0, 0, -4), 1, right); float gave = 0, rest = 0; Vector3 foot = e.pos, sho = right, hip = (q.p[0] + q.p[1]) * 0.5f;
                b.Go(0.15f, _ => { gave = MathF.Max(gave, G.Dist(q.p[Flesh.SHO + 1] - e.pos, sho - foot)); rest = MathF.Max(rest, G.Dist((q.p[0] + q.p[1]) * 0.5f - e.pos, hip - foot)); }); b.Go(1.5f); float back = Enumerable.Range(0, Flesh.N).Max(k => G.Dist(q.p[k], q.goal[k]));
                Ok(gave > 0.10f && gave > rest * 1.5f && e.Up && back < 0.02f, "hit on the shoulder, the shoulder goes, and they find their feet again", $"shoulder {gave * 100:0} cm, hips {rest * 100:0} cm, afterwards {back * 100:0.0} cm off");
            }
            {
                var b = new Boxer(); Foe e = One(b, FoeKind.Runner, 6); b.Go(0.3f); float d0 = e.body.p[Flesh.FOOT].z - e.body.Middle.z; Pull(b, e, Part.Legs, 1, 4); float ahead = 0; b.Go(0.35f, _ => ahead = MathF.Max(ahead, MathF.Max(e.body.p[Flesh.FOOT].z, e.body.p[Flesh.FOOT + 1].z) - e.body.Middle.z - MathF.Max(d0, 0)));
                Ok(!e.Up && ahead > 0.3f, "a web on the ankle takes the leg first, and the rest follows", $"feet {ahead * 100:0} cm ahead");
            }
            {
                var b = new Boxer(); Foe e = One(b, FoeKind.Runner, 1.0f); e.cool = 99; b.Go(0.3f); Vector3 wrist = e.body.p[Flesh.FIST + 1]; b.arm[1] = wrist - b.p.pos; b.Go(0.05f); b.Go(0.05f, _ => b.c.hands[1].reel = true); bool got = b.f.grip[1] == e && b.Count(Hit.Grab) == 1; Vector3 me = b.p.pos;
                b.Go(0.5f, _ => { b.c.hands[1].reel = true; b.arm[1] += V(1.6f, 0.3f, 0.6f) / 72; }); bool down = !e.Up; float near = G.Dist(e.body.p[Flesh.FIST + 1], b.p.pos + b.arm[1]); b.Go(0.15f, _ => { b.c.hands[1].reel = true; b.arm[1] += V(-5, 1, 0) / 72; }); b.Go(0.03f, _ => { b.c.hands[1].reel = false; b.arm[1] += V(-5, 1, 0) / 72; }); float x = e.Middle.x; b.Go(0.8f);
                Ok(got && down && near < 0.31f && e.Middle.x < x - 1 && G.Dist(me, b.p.pos) < 0.05f, "grab a wrist, pull them off their feet and throw them", $"got {got}, down {down}, {near * 100:0} cm from your fist, thrown {x - e.Middle.x:0.0} m");
            }
            {
                string who = ""; float worst = 0, sink = 0, twist = 0, split = 0; int odd = 0, seen = 0; var r = new Random(5); bool sleep = true; var clock = new System.Diagnostics.Stopwatch(); int n = 0;
                for (int round = 0; round < 12; round++)
                {
                    var b = new Boxer(); var all = new List<Foe>(); for (int k = 0; k < 8; k++) { Foe e = b.f.Add(k == 7 ? FoeKind.Loader : FoeKind.Runner, V(-8 + k * 2.4f, 0, -9)); all.Add(e); }
                    b.Go(0.1f); foreach (Foe e in all) b.f.Harm(e, 400, V(r.Next(-12, 13), r.Next(0, 9), r.Next(-14, 5)), -1, e.body.p[r.Next(Flesh.N)]); clock.Start();
                    b.Go(5, _ => { n++; foreach (Foe e in all) { Vector3[] p = e.body.p; for (int s = 0; s < 2; s++) foreach ((int i, int j) in new[] { (Flesh.HIP + s, Flesh.KNEE + s), (Flesh.KNEE + s, Flesh.FOOT + s), (Flesh.SHO + s, Flesh.ELB + s), (Flesh.ELB + s, Flesh.FIST + s), (0, 1), (2, 3) }) worst = MathF.Max(worst, MathF.Abs(G.Dist(p[i], p[j]) / (G.Dist(Flesh.Rest[i], Flesh.Rest[j]) * e.Scale) - 1)); foreach (Vector3 q in p) sink = MathF.Max(sink, -q.y);
                        if (e.Up) continue; Vector3 spine = G.Norm(p[2] + p[3] - p[0] - p[1]), x = p[3] - p[2], y = p[1] - p[0]; x = G.Norm(x - spine * G.Dot(x, spine)); y = G.Norm(y - spine * G.Dot(y, spine)); float t = MathF.Acos(Math.Clamp(G.Dot(x, y), -1, 1)); twist = MathF.Max(twist, t); Vector3 back = G.Norm(G.Cross(y, spine));
                        for (int s = 0; s < 2; s++) { Vector3 th = G.Norm(p[Flesh.KNEE + s] - p[Flesh.HIP + s]); split = MathF.Max(split, MathF.Max(G.Dot(th, back), G.Dot(th, spine) - 0.25f)); seen++; if (G.Dot(p[Flesh.KNEE + s] - (p[Flesh.HIP + s] + p[Flesh.FOOT + s]) * 0.5f, back) > 0.06f) odd++; } } }); clock.Stop();
                    sleep &= all.All(e => e.heavy || e.body.asleep || e.Up) && all.All(e => e.mood != Mood.Air); foreach (Foe e in all) if (!e.heavy && !e.body.asleep && !e.Up) who += $" {e.mood}:{e.fate}:{e.body.Vel.magnitude:0.00}";
                }
                Ok(worst < 0.12f && sink < 0.02f && sleep, "ninety six bodies thrown about: bones keep their length, nobody sinks, all of them come to rest", $"{worst * 100:0.0}% stretch, {sink * 100:0.0} cm deep, {clock.Elapsed.TotalMilliseconds / n:0.000} ms a frame for eight{who}");
                var fly = new Flesh(); for (int k = 0; k < Flesh.N; k++) fly.goal[k] = Flesh.Rest[k] + V(0, 200, 0); fly.Place(); fly.Limp(); fly.Hit(fly.p[Flesh.HEAD], V(9, 3, 7), 1); Vector3 start = fly.Vel; var none = new SolidWorld(); for (int k = 0; k < 144; k++) fly.Step(1 / 72f, none, false, 0, 1); float air = MathF.Exp(-0.35f * 2); Vector3 gone = fly.Vel - start * air + G.Up * (T.GRAVITY / 0.35f * (1 - air));          // air takes 0.35 of it a second
                Ok(G.Len(gone) < 1.5f, "a body in the air falls like anything else, however it is folded", $"{G.Len(gone):0.00} m/s from nowhere after two seconds");
                Ok(twist < 0.9f && split < 0.8f && odd < seen / 50, "and they have bones: no waist wrung out, no leg behind its back, no knee the wrong way", $"waist {twist * 57.3f:0} degrees, a thigh {split:0.00} too far, {odd} of {seen} knees");
            }

            // Throwing.
            { var b = new Boxer(); Foe e = One(b, FoeKind.Runner, 6); e.bound = 9; Thing t = b.f.Put(V(-2, 0.35f, -4), 0.35f, false, 0); t.vel = V(4.4f, 3, -4.5f) * 1.6f; t.hot = true; t.ground = false; b.Go(1.5f); Ok(b.Count(Hit.Kick) >= 1 && e.health < 60, "a thrown crate knocks somebody over", $"{e.health:0} left"); }
            { var b = new Boxer(false); b.w.Add(V(-5, 10, -30), V(5, 20, -20)); Foe e = b.f.Add(FoeKind.Runner, V(3.5f, 20, -25)); b.f.Harm(e, 70, V(9, 3, 0)); b.Go(3); Foe e2 = b.f.Add(FoeKind.Runner, V(4.6f, 20, -22)); e2.still = true; b.f.Harm(e2, 70, V(4.6f, 1, 0)); b.Go(4); Ok(e.fate == Fate.Hanging && e.pos.y > 12 && e2.Middle.y > 12, "knocked off a roof, or sliding off it afterwards, a line catches them", $"{e.fate} at {e.Middle.y:0} m, {e2.fate} at {e2.Middle.y:0} m"); }

            // Bullets.
            { int still = 0, moved = 0; for (int k = 0; k < 4; k++) foreach (bool dodge in new[] { false, true }) { var b = new Boxer(); Foe e = b.f.Add(FoeKind.Gunner, V(k - 1.5f, 0, -10)); float side = 1, seen = -9; b.Go(9, t => { b.f.focus = 100; if (dodge) { if (e.mood == Mood.Wind && e.locked && t - seen > 1.5f) { seen = t; side = -side; } b.c.head = Vector3.MoveTowards(b.c.head, V(side * 0.28f, 1.6f, 0), 1.5f / 72); } }); if (dodge) moved += b.Count(Hit.Hurt); else still += b.Count(Hit.Hurt); }
              Ok(still >= 8 && moved <= still / 4, "stand still and the pistol gets you, step aside on the shot and it does not", $"{still} hits, {moved} when moving"); }
            { var b = new Boxer(false); b.w.Add(V(-3, 0, -6), V(3, 4, -5)); Foe e = b.f.Add(FoeKind.Spotter, V(0, 0, -45)); b.Go(10); int hidden = b.Count(Hit.Shot); b.p.Teleport(V(8, 0.02f, 0)); b.Go(8); Ok(hidden == 0 && b.Count(Hit.Shot) > 0, "the rifle needs to see you", $"{hidden} shots behind cover, {b.Count(Hit.Shot)} in the open"); }
            { var b = new Boxer(); Foe e = b.f.Add(FoeKind.Drone, V(2, 5, -8)); b.Go(6); bool near = G.Dist(e.pos, b.f.head) < 9; int shots = b.Count(Hit.Shot); e.cool = 9; b.Shots(1, e, 1); b.Go(3); Ok(near && shots > 0 && e.mood == Mood.Out && e.pos.y < 0.5f, "a drone keeps with you, and one web bullet brings it down", $"{shots} darts, {e.mood} at {e.pos.y:0.0} m"); }

        }

        public static void Mash(Action<bool, string, string> Ok)
        {
            // Everything at once, by somebody mashing.
            {
                var r = new Random(4); double worst = 0; Vector3 at = Vector3.zero; int n = 0; bool finite = true; float jolt = 0;
                for (int round = 0; round < 6; round++)
                {
                    var b = new Boxer(); b.f.help = true; foreach (FoeKind k in Enum.GetValues(typeof(FoeKind))) { int x = r.Next(-9, 9), z = r.Next(-9, 9); b.f.Add(k, V(x, k == FoeKind.Drone ? 4 : 0, x < -4 && z > 3 ? -z : z)); }      // not inside the box b.f.Put(V(3, 0.4f, 3), 0.4f, false, 0); b.f.Put(V(-3, 0.7f, -3), 0.7f, true, 1);
                    Vector3[] to = { b.arm[0], b.arm[1] };
                    b.Go(20, t =>
                    {
                        n++; b.f.focus = 100; b.f.lost = false; for (int i = 0; i < 2; i++) { if (r.Next(14) == 0) to[i] = b.c.head + V(r.Next(-6, 7) * 0.1f, r.Next(-8, 2) * 0.1f, r.Next(-7, 3) * 0.1f); b.arm[i] = Vector3.MoveTowards(b.arm[i], to[i], 6f / 72); if (b.f.lines[i].state == LineState.Idle && b.f.foes.Count > 0) { Body q = r.Next(5) == 0 && b.f.things.Count > 0 ? b.f.things[0] : b.f.foes[r.Next(b.f.foes.Count)]; Vector3 h = b.p.pos + b.arm[i]; b.f.Aim(i, h, G.Norm(q.Middle - h), true); } if (r.Next(20) == 0) b.c.hands[i].fire = !b.c.hands[i].fire; if (r.Next(30) == 0) b.c.hands[i].reel = !b.c.hands[i].reel; }
                        if (r.Next(30) == 0) b.c.move = V(r.Next(-1, 2), 0, r.Next(-1, 2)); b.c.jump = r.Next(60) == 0; b.c.look = new Basis(G.Up, t) * V(0, 0, -1); if (b.p.pos.magnitude > 30) b.p.Teleport(V(0, 0.02f, 0)); bool bumped = b.bumped;
                        foreach (Foe e in b.f.foes) finite &= G.IsFinite(e.pos) && G.IsFinite(e.vel) && e.pos.magnitude < 200; if (!bumped && !b.p.grounded && !b.p.Holding && b.p.vaulting <= 0) jolt = MathF.Max(jolt, b.p.accel.magnitude);
                    });
                    worst = Math.Max(worst, b.deepest);
                }
                Ok(finite && worst < 0.12 && jolt < 260, "two minutes of mashing among all of them: nobody lost, nobody in a wall, no jolt", $"{n} frames, {worst:0.00} m deep, {jolt:0} m/s2");
            }
        }
    }
}
