// What each of them needs from you, and what you carry: dotnet run -c Release -- answers
using System;
using System.Collections.Generic;
using System.Linq;
using Duskline;
using UnityEngine;

namespace DusklineChecks
{
    public static class Answers
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Foe Put(Boxer b, FoeKind k, float dist, float x = 0) { Foe e = b.f.Add(k, V(x, 0, -dist), MathF.PI); e.still = true; e.cool = 99; b.Go(0.3f); e.cool = 99; b.log.Clear(); return e; }

        /// Out and back as fast as an angry person.
        static void Quick(Boxer b, int i, Vector3 at) { Vector3 home = b.arm[i], to = at - b.p.pos; float len = G.Dist(home, to); b.Go(len / 6, _ => b.arm[i] = Vector3.MoveTowards(b.arm[i], to, 6 / b.hz)); b.Go(len / 5, _ => b.arm[i] = Vector3.MoveTowards(b.arm[i], home, 5 / b.hz)); }

        public static void Run(Action<bool, string, string> Ok)
        {
            // Guards: fists do nothing to a shield from the front, and the big one hardly feels them; an open hand gets through, a closed one does not.
            foreach (FoeKind k in new[] { FoeKind.Shield, FoeKind.Loader }) foreach (float hz in new[] { 72f, 120f })
            {
                float d = k == FoeKind.Loader ? 1.25f : 1.0f; var b = new Boxer(false) { hz = hz }; b.f.wits = true; Foe e = Put(b, k, d); float h0 = e.health; for (int n = 0; n < 4; n++) b.Punch(n % 2, e.At(Part.Body), 6); float lost = h0 - e.health; int clang = b.Count(Hit.Clang), combo = b.f.combo;
                b = new Boxer(false) { hz = hz }; b.f.wits = true; e = Put(b, k, d + 0.2f); b.Go(0.1f, _ => b.c.hands[1].reel = b.c.hands[1].fire = true); b.Go(0.5f, t => { b.c.hands[1].reel = b.c.hands[1].fire = true; b.arm[1] = V(Mathf.Lerp(0.4f, -0.4f, t / 0.15f), 1.45f, -0.4f); }); b.c.hands[1].reel = b.c.hands[1].fire = false; bool fist = b.Count(Hit.Sweep) == 0;
                b = new Boxer(false) { hz = hz }; b.f.wits = true; e = Put(b, k, d + 0.2f); b.Across(1, 0.9f); bool slow = b.Count(Hit.Sweep) == 0; b.Across(1); bool swept = b.Count(Hit.Sweep) == 1 && e.stun > 0; b.p.Teleport(V(e.pos.x, 0.02f, e.pos.z + d)); int hits = 0; for (int n = 0; n < 12 && e.open > 0; n++) { int was = b.Count(Hit.Punch) + b.Count(Hit.Crit); Quick(b, n % 2, e.At(k == FoeKind.Loader ? Part.Body : Part.Head)); hits += b.Count(Hit.Punch) + b.Count(Hit.Crit) > was ? 1 : 0; }
                bool big = k == FoeKind.Loader; Ok((big ? lost < h0 * 0.08f : lost < h0 * 0.03f && clang > 0 && combo == 0) && fist && slow && swept && hits >= (big ? 4 : 2) && (big || e.beaten), $"{k}, {hz:0} Hz: fists {(big ? "alone do little" : "bounce off")}, an open hand across opens them up for a beating, a fist or a slow wave does not", $"lost {lost:0} of {h0:0}, {clang} bounces, combo {combo}, fist nothing {fist}, slow nothing {slow}, open hand {swept}, then {hits} hits");
            }
            { var b = new Boxer(false); b.f.wits = true; Foe e = Put(b, FoeKind.Loader, 1.5f); b.Across(1); bool one = b.Count(Hit.Sweep) == 1; e.stun = e.open = 0; b.Go(0.5f); b.Across(1); bool again = b.Count(Hit.Sweep) == 1; b.Go(9, _ => e.cool = 99); e.open = 0; b.Across(1); Ok(one && again && b.Count(Hit.Sweep) == 2, "the big one covers up for a while after that", $"{b.Count(Hit.Sweep)} sweeps"); }

            // The live baton.
            {
                var b = new Boxer(false); Foe e = Put(b, FoeKind.Baton, 0.95f); b.f.combo = 6; float h0 = e.health, focus = b.f.focus; b.Punch(1, e.At(Part.Body), 6); bool zap = b.Count(Hit.Zap) == 1 && b.f.combo == 0 && b.f.focus < focus && e.health == h0; e.yaw = 0; e.t = 0; b.Go(0.05f, _ => e.yaw = 0); float h1 = e.health; b.Go(0.35f, t => { e.yaw = 0; b.arm[1] += V(0, 0, -6f / b.hz) * (t < 0.1f ? 1 : 0); });
                Ok(zap && e.health < h1, "a live baton: a punch from the front is a shock and the end of your combo, one in the back lands", $"shock {zap}, back {h1:0} then {e.health:0}");
            }
            foreach (FoeKind k in new[] { FoeKind.Baton, FoeKind.Shield }) foreach (float hz in new[] { 72f, 120f })
            {
                (bool did, bool behind, float took, float open, float deep, float speed) Try(Action<Boxer> room, float push = 0.05f, float dist = 1.6f, Vector3? way = null)
                {
                    var b = new Boxer(false, 5) { hz = hz }; b.f.wits = true; Foe e = Put(b, k, dist); room?.Invoke(b); Vector3 to = way ?? V(0, 0, -1); float took = 0, top = 0; float yaw = e.yaw; Vector3 was = b.p.pos;
                    b.Go(1.2f, t => { b.c.move = t < 0.7f ? to * Mathf.Clamp01(t / push) : Vector3.zero; if (took == 0 && b.Count(Hit.Vault) > 0) { took = t; b.c.move = Vector3.zero; } if (took > 0) b.c.move = Vector3.zero; top = MathF.Max(top, G.Dist(b.p.pos, was) * hz); was = b.p.pos; });
                    Vector3 off = b.f.head - e.pos; off.y = 0; return (b.Count(Hit.Vault) == 1, G.Dot(G.Norm(off), new Basis(G.Up, yaw) * V(0, 0, -1)) < -0.3f, took, e.open, b.deepest, top);
                }
                var plain = Try(null); var slow = Try(null, 0.6f); var away = Try(null, 0.05f, 1.6f, V(1, 0, 0)); var far = Try(null, 0.05f, 3.2f);
                var left = Try(b => b.w.Add(V(-3, 0, -4), V(-0.5f, 3, 0.4f))); var right = Try(b => b.w.Add(V(0.5f, 0, -4), V(3, 3, 0.4f))); var both = Try(b => { b.w.Add(V(-3, 0, -4), V(-0.5f, 3, 0.4f)); b.w.Add(V(0.5f, 0, -4), V(3, 3, 0.4f)); });
                Ok(plain.did && plain.behind && plain.took < 0.75f && plain.open > 1.2f && !slow.did && !away.did && !far.did, $"{k}, {hz:0} Hz: a flick of the stick at them takes you round behind, and only that", $"behind {plain.behind} after {plain.took:0.00} s at most {plain.speed:0} m/s, open for {plain.open:0.0} s; slow push {slow.did}, sideways {away.did}, from afar {far.did}");
                Ok(left.did && left.behind && right.did && right.behind && !both.did && left.deep < 0.05f && right.deep < 0.05f, $"{k}, {hz:0} Hz: it picks the side with room, and stays put when there is none", $"wall on the left {left.did} {left.behind}, on the right {right.did} {right.behind}, both {both.did}");
            }

            // A blade: standing still costs you, leaning any way does not, and an arm out does not turn it round.
            foreach (float hz in new[] { 72f, 120f })
            {
                (int cuts, int hurt, int dodged, int turned) Blades(Vector3 lean, bool arm)
                {
                    int cuts = 0, hurt = 0, dodged = 0, turned = 0; for (uint s = 1; s <= 4; s++)
                    {
                        var b = new Boxer(true, s) { hz = hz }; b.f.wits = true; b.f.Add(FoeKind.Cutter, V(0, 0, -4), MathF.PI); Foe e = b.f.foes[0]; float since = 9; Vector3 stand = b.c.head;
                        b.Go(14, _ => { b.f.focus = 100; b.f.lost = false; if (e.mood == Mood.Wind && e.t < 0.02f) since = 0; since += 1 / hz; Vector3 to = stand + (e.Attacking && since > 0.33f ? lean : Vector3.zero); b.c.head = Vector3.MoveTowards(b.c.head, to, 1.6f / hz); if (arm) b.arm[1] = Vector3.MoveTowards(b.arm[1], e.Attacking && since > 0.33f ? V(0.65f, 1.4f, -0.1f) : V(0.22f, 1.25f, -0.3f), 5f / hz); });
                        cuts += b.Count(Hit.Swing); hurt += b.Count(Hit.Hurt); dodged += b.Count(Hit.Dodge); turned += b.Count(Hit.Counter);
                    }
                    return (cuts, hurt, dodged, turned);
                }
                var still = Blades(Vector3.zero, true); Ok(still.cuts >= 12 && still.hurt >= still.cuts * 0.7f && still.turned == 0, $"a blade at {hz:0} Hz: stand there and it cuts you, and sticking an arm out does not stop it", $"{still.hurt} of {still.cuts} land, {still.turned} turned round");
                foreach ((string name, Vector3 lean) in new[] { ("left", V(-0.34f, -0.05f, 0)), ("right", V(0.34f, -0.05f, 0)), ("back", V(0, -0.05f, 0.34f)), ("down", V(0, -0.5f, 0)) }) { var q = Blades(lean, false); Ok(q.cuts >= 12 && q.hurt <= q.cuts * 0.12f && q.dodged > 0, $"lean {name} and it misses, {hz:0} Hz", $"{q.hurt} of {q.cuts} land, {q.dodged} dodged"); }
            }

            // A shield or a baton comes at you from the front too, all on its own; and nobody with something in hand puts their nose against yours.
            foreach (FoeKind k in new[] { FoeKind.Baton, FoeKind.Shield, FoeKind.Cutter })
            {
                (int came, int hurt, float near) One(Vector3 lean) { int came = 0, hurt = 0; float near = 9, fist = 9; for (uint s = 1; s <= 4; s++) { var b = new Boxer(false, s); b.f.wits = true; Foe e = b.f.Add(k, V(0, 0, -4), MathF.PI); float since = 9; Vector3 stand = b.c.head; b.Go(20, _ => { b.f.focus = 100; b.f.lost = false; if (e.mood == Mood.Wind && e.t < 0.02f) since = 0; since += 1 / b.hz; b.c.head = Vector3.MoveTowards(b.c.head, stand + (e.Attacking && since > 0.33f ? lean : Vector3.zero), 1.6f / b.hz); near = MathF.Min(near, G.Dist(e.body.p[Flesh.HEAD], b.f.head)); if (k != FoeKind.Shield && e.mood == Mood.Strike && e.move == Move.Straight) fist = MathF.Min(fist, G.Dist(e.fist, b.f.head)); }); if (lean == Vector3.zero && fist < 0.6f) near = 0; came += b.Count(Hit.Swing); hurt += b.Count(Hit.Hurt); } return (came, hurt, near); }
                var still = One(Vector3.zero); var lean = One(k == FoeKind.Shield ? V(0, 0, 0) : V(0.45f, -0.05f, 0)); Ok(still.came >= 12 && still.hurt >= still.came * 0.6f && (k == FoeKind.Shield || lean.hurt <= lean.came * 0.2f && still.near > 0.62f), $"{k}, alone in front of you: it comes, it hits if you stand there{(k == FoeKind.Shield ? "" : ", misses if you lean aside, and keeps its face out of yours")}", $"{still.hurt} of {still.came} land, {lean.hurt} of {lean.came} when you lean, {still.near:0.00} m from your eyes");
            }

            // Nothing you hold up stops a punch.
            { int Hurt(bool guard) { int n = 0; for (uint s = 1; s <= 4; s++) { var b = new Boxer(true, s); b.f.Add(FoeKind.Runner, V(0, 0, -5)); if (guard) { b.arm[0] = V(-0.08f, 1.55f, -0.28f); b.arm[1] = V(0.08f, 1.55f, -0.28f); } b.Go(8, _ => { b.f.focus = 100; }); n += b.Count(Hit.Hurt); } return n; } int bare = Hurt(false), up = Hurt(true); Ok(up >= bare - 2 && bare >= 6, "hands in front of your face stop nothing: no blocking", $"{bare} land without, {up} with"); }

            // Nine clean ones, and what takes them away.
            {
                var b = new Boxer(false); Foe e = Put(b, FoeKind.Runner, 1); for (int n = 0; n < 8; n++) b.f.Count(0.5f); b.Go(0.05f); bool eight = b.f.charged; b.f.Count(0.5f); b.Go(0.05f); bool nine = b.f.charged && b.Count(Hit.Charged) == 1; b.f.Count(0.5f); b.Go(3); bool stays = b.f.charged && b.f.combo == 0 && b.Count(Hit.Charged) == 1; b.f.Hurt(e, 5, b.f.head); bool gone = !b.f.charged;
                Ok(!eight && nine && stays && gone, "nine in a row and you have a finisher. It waits for you, until somebody hits you", $"after eight {eight}, nine {nine}, stays {stays}, gone when hurt {gone}");
                foreach (float speed in new[] { 1.2f, 4.5f }) { b = new Boxer(false); e = Put(b, FoeKind.Runner, 2.6f); b.f.charged = true; b.Down(speed); Ok(b.Count(Hit.Finish) == (speed > 2 ? 1 : 0), speed > 2 ? "a finisher reaches somebody a step away" : "lowering your hands is no finisher", $"{b.Count(Hit.Finish)} at {speed} m/s"); }
                b = new Boxer(false); e = Put(b, FoeKind.Runner, 1); b.f.charged = true; b.arm[0] = V(-0.1f, 1.3f, -0.35f); b.arm[1] = V(0.1f, 1.3f, -0.35f); b.Go(0.3f); b.Go(0.12f, _ => { b.arm[0] += V(-4f / b.hz, 0, 0); b.arm[1] += V(4f / b.hz, 0, 0); }); Ok(b.Count(Hit.Finish) == 1, "both hands flung wide does it too", $"{b.Count(Hit.Finish)}");
            }

            // Charged fists.
            foreach (float hz in new[] { 72f, 120f })
            {
                void Clap(Boxer b, float v) { b.arm[0] = V(-0.3f, 1.3f, -0.35f); b.arm[1] = V(0.3f, 1.3f, -0.35f); b.Go(0.3f); b.Go(0.26f / v, _ => { b.arm[0] += V(v / b.hz, 0, 0); b.arm[1] -= V(v / b.hz, 0, 0); }); b.Go(0.1f); }
                var b = new Boxer(false) { hz = hz }; Put(b, FoeKind.Shield, 1); b.f.tempo.left = 60; Clap(b, 3); bool early = b.f.spark == 0; b.f.tempo.left = 100; Clap(b, 0.6f); bool soft = b.f.spark == 0; b.f.tempo.left = 100; Clap(b, 3); bool lit = b.f.spark == Fight.SPARKS && b.f.tempo.left < 5;
                Foe e = b.f.foes[0]; float h0 = e.health; b.arm[0] = V(-0.22f, 1.25f, -0.3f); b.arm[1] = V(0.22f, 1.25f, -0.3f); b.Go(0.3f); b.p.Teleport(V(e.pos.x, 0.02f, e.pos.z + 1)); b.Punch(1, e.At(Part.Head), 6); bool through = e.health < h0 && b.f.spark == Fight.SPARKS - 1; for (int n = 0; n < 12 && b.f.spark > 0; n++) { b.p.Teleport(V(e.pos.x, 0.02f, e.pos.z + 1)); e.health = 500; b.Punch(n % 2, e.At(Part.Head), 6); } Ok(early && soft && lit && through && b.f.spark == 0, $"fists together with the bar full, {hz:0} Hz: six hits go through a shield, then it is over", $"half a bar {early}, gently {soft}, lit {lit}, through {through}, {b.f.spark} left");
            }
            { var b = new Boxer(false); Foe a = Put(b, FoeKind.Runner, 1), c = Put(b, FoeKind.Baton, 2.4f, 1.2f); b.f.spark = 3; float h0 = c.health; b.Punch(1, a.At(Part.Head), 6); Ok(c.health < h0 && b.f.spark == 2, "it jumps over to whoever stands next to them", $"{h0:0} then {c.health:0}"); }

            // What you carry.
            {
                Boxer Kit(FoeKind k, float d, out Foe e) { var b = new Boxer(false); b.f.kit = true; b.f.tempo.left = 0; e = Put(b, k, d); return b; }
                void Take(Boxer b, Tool t, int i, Vector3 fling) { Vector3 home = b.arm[i]; void To(Func<Vector3> q, float v, float most = 0.8f) => b.Go(most, _ => b.arm[i] = Vector3.MoveTowards(b.arm[i], q(), v / b.hz)); To(() => b.f.Anchor(t) - b.p.pos, 1.5f); b.Go(0.2f); b.c.hands[i].reel = true; b.Go(0.1f, _ => b.c.hands[i].reel = true); b.Go(0.35f, _ => { b.c.hands[i].reel = true; b.arm[i] = Vector3.MoveTowards(b.arm[i], V(i == 0 ? -0.25f : 0.25f, 1.4f, -0.2f), 2.5f / b.hz); }); b.Go(0.1f, _ => { b.c.hands[i].reel = true; b.arm[i] += fling / b.hz; }); b.c.hands[i].reel = false; b.Go(0.1f, _ => { b.c.hands[i].reel = false; b.arm[i] += fling / b.hz * 0.5f; }); b.arm[i] = home; }
                Foe e; var bad = new List<string>(); Boxer b;
                b = Kit(FoeKind.Runner, 6, out e); Take(b, Tool.Ball, 1, V(0, 0, -4)); b.Go(0.5f); if (e.stun <= 0 || b.Count(Hit.Used) != 1) bad.Add($"ball: stun {e.stun:0.0}, used {b.Count(Hit.Used)}"); int drawn = b.Count(Hit.Drawn); Take(b, Tool.Ball, 1, V(0, 0, -4)); if (b.Count(Hit.Used) != 1 || b.Count(Hit.Empty) == 0 || drawn != 1) bad.Add("a second ball at once"); b.Go(7); Take(b, Tool.Ball, 1, V(0, 0, -4)); if (b.Count(Hit.Used) != 2) bad.Add("no ball after 7 s");
                b = Kit(FoeKind.Runner, 1.4f, out e); e.still = false; e.cool = 0; b.Go(3, _ => { if (e.mood == Mood.Wind) e.t = MathF.Min(e.t, 0.1f); }); bool was = e.Attacking; b.f.Use(Tool.Smoke, 1, b.f.chest, V(0, -1, 0)); if (!was || e.Attacking || e.stun < 1) bad.Add($"smoke: attacking {was} then {e.Attacking}, stun {e.stun:0.0}");
                b = Kit(FoeKind.Runner, 3, out e); Take(b, Tool.Smoke, 1, V(0, -3, 0)); if (b.Count(Hit.Used) != 1 || e.stun <= 0) bad.Add("smoke by hand"); b = Kit(FoeKind.Runner, 3, out e); Take(b, Tool.Smoke, 0, V(0, -3, 0)); if (b.Count(Hit.Used) != 0) bad.Add("smoke with the hand it sits on");
                b = Kit(FoeKind.Runner, 4, out e); Foe e2 = Put(b, FoeKind.Shield, 4.6f, 1); Take(b, Tool.Mine, 1, V(0, 0.4f, -3)); b.Go(1.2f); if (e.bound <= 0 || e2.bound <= 0 || b.Count(Hit.Blast) != 1) bad.Add($"mine: bound {e.bound:0.0} {e2.bound:0.0}, blasts {b.Count(Hit.Blast)}");
                b = Kit(FoeKind.Gunner, 9, out e); e.still = false; e.cool = 0; b.Go(6); int shots = b.Count(Hit.Shot); Take(b, Tool.Jammer, 0, V(0, 0, -3)); b.log.Clear(); e.cool = 0; b.Go(6.5f); if (shots < 1 || b.Count(Hit.Shot) != 0) bad.Add($"jammer: {shots} shots before, {b.Count(Hit.Shot)} after"); b.Go(9); if (b.Count(Hit.Shot) < 1) bad.Add("the gun never works again");
                b = Kit(FoeKind.Loader, 9, out e); b.f.wits = true; e.still = false; e.cool = 0; b.Go(20, _ => { }); b = Kit(FoeKind.Runner, 1.2f, out e); for (int n = 0; n < 6; n++) b.Punch(n % 2, e.At(Part.Head), 6); if (b.Count(Hit.Drawn) > 0) bad.Add("fighting took something off you");
                Ok(bad.Count == 0, "web ball, smoke, web mine and jammer: rest a hand, close it, throw. Each does its one thing, then needs time", bad.Count == 0 ? "all four, and none while punching" : string.Join("; ", bad));
            }

            // A real fight with everything loaded: guard up, grip squeezed a moment before every punch. Nothing goes off that you did not mean.
            foreach (float hz in new[] { 72f, 120f }) foreach ((string name, Vector3 at) in new[] { ("at the chin", V(0.10f, 1.45f, -0.22f)), ("in front of the chest", V(0.10f, 1.28f, -0.20f)), ("low", V(0.20f, 1.05f, -0.25f)) })
            {
                var b = new Boxer(false) { hz = hz }; b.f.wits = b.f.kit = true; Foe e = Put(b, FoeKind.Runner, 0.95f); Vector3 Home(int i) => V(i == 0 ? -at.x : at.x, at.y, at.z); b.arm[0] = Home(0); b.arm[1] = Home(1); b.Go(0.5f); b.log.Clear(); int n = 0; float t0 = b.t; bool squeeze = false; int hand = 0;
                void Keep(Boxer q) { q.f.charged = true; q.f.tempo.left = 100; e.cool = 99; e.health = 60; q.c.hands[hand].reel = q.c.hands[hand].fire = squeeze; q.c.hands[1 - hand].reel = q.c.hands[1 - hand].fire = false; }
                void To(int i, Vector3 q, float v) { Vector3 sho = V(i == 0 ? -0.18f : 0.18f, 1.40f, -0.05f); q = sho + G.Limit(q - sho, 0.75f); b.Go(MathF.Max(0.02f, G.Dist(b.arm[i], q) / v), _ => { Keep(b); b.arm[i] = Vector3.MoveTowards(b.arm[i], q, v / b.hz); }); }
                while (b.t - t0 < 30)
                {
                    if (!e.Up || e.pos.y > 0.4f || !b.f.foes.Contains(e)) { b.f.foes.Clear(); b.f.mark = null; e = b.f.Add(FoeKind.Runner, b.p.pos + V(0, 0, -0.95f), MathF.PI); e.still = true; e.rise = 1; b.Go(0.3f, _ => Keep(b)); }
                    b.p.Teleport(V(e.pos.x, 0.02f, e.pos.z + 0.95f)); hand = n % 2; float s = hand == 0 ? -1 : 1; Vector3 head = e.At(Part.Head) - b.p.pos, body = e.At(Part.Body) - b.p.pos; squeeze = true; b.Go(0.1f, _ => Keep(b));
                    switch (n++ % 4) { case 0: case 1: To(hand, head + V(0, 0, -0.05f), 6); break; case 2: To(hand, V(s * 0.45f, 1.45f, -0.45f), 4); To(hand, V(-s * 0.3f, head.y, head.z), 6); break; default: To(hand, V(s * 0.1f, 0.95f, -0.4f), 4); To(hand, V(0, head.y + 0.1f, head.z), 6); break; }
                    To(hand, Home(hand), 5); squeeze = false; b.Go(0.08f, _ => Keep(b));
                }
                // And as fast as it goes: one fist out while the other comes back, close past each other.
                for (int k = 0; k < 60; k++)
                {
                    if (!e.Up || e.pos.y > 0.4f || !b.f.foes.Contains(e)) { b.f.foes.Clear(); b.f.mark = null; e = b.f.Add(FoeKind.Runner, b.p.pos + V(0, 0, -0.95f), MathF.PI); e.still = true; e.rise = 1; b.Go(0.3f, _ => Keep(b)); }
                    b.p.Teleport(V(e.pos.x, 0.02f, e.pos.z + 0.95f)); hand = k % 2; squeeze = k % 3 == 0; float x = 0.02f + 0.03f * (k % 4); Vector3 s0 = b.arm[0], s1 = b.arm[1], o = V(hand == 0 ? -x : x, 1.45f, -0.72f), i = V(hand == 0 ? x : -x, at.y, at.z); b.Go(0.16f, _ => { Keep(b); b.arm[hand] = Vector3.MoveTowards(b.arm[hand], o, 5 / b.hz); b.arm[1 - hand] = Vector3.MoveTowards(b.arm[1 - hand], i, 5 / b.hz); });
                }
                int took = b.Count(Hit.Drawn) + b.Count(Hit.Empty), took2 = b.Count(Hit.Takedown), lit = b.Count(Hit.Spark); Ok(took == 0 && took2 == 0 && lit == 0 && b.Count(Hit.Punch) + b.Count(Hit.Crit) > 20, $"hands {name}, {hz:0} Hz: half a minute of punching with everything loaded sets nothing off by accident", $"{b.Count(Hit.Punch) + b.Count(Hit.Crit)} hits in {n} punches; {took} gadgets, {took2} finishers, {lit} charges; {string.Join(" ", b.log.GroupBy(q => q.type).Select(q => q.Key + " " + q.Count()))}");
            }

            // Easy, normal, hard.
            {
                (int hurt, float lost, float wind) Play(int level) { int n = 0; float lost = 0, wind = 0; int winds = 0; for (uint s = 1; s <= 4; s++) { var b = new Boxer(true, s); b.f.level = level; for (int k = 0; k < 3; k++) b.f.Add(FoeKind.Runner, V(k * 2 - 2, 0, -5)); b.Go(20, _ => { lost += 100 - b.f.focus; b.f.focus = 100; b.f.lost = false; }); n += b.Count(Hit.Hurt); foreach (Blow q in b.log) if (q.type == Hit.Warn) winds++; } return (n, lost, winds); }
                var a = Play(0); var m = Play(1); var h = Play(2); Ok(a.hurt < m.hurt && m.hurt < h.hurt && a.lost < m.lost * 0.8f && m.lost < h.lost * 0.85f, "easy, normal and hard differ in how often and how hard they hit", $"{a.hurt}, {m.hurt}, {h.hurt} hits in 80 s; {a.lost:0}, {m.lost:0}, {h.lost:0} damage");
            }

            // An attack from where you cannot see: the world slows down for a moment.
            { var b = new Boxer(false); b.f.wits = true; Foe e = b.f.Add(FoeKind.Runner, V(1.4f, 0, 0.5f), -MathF.PI / 2); e.cool = 0; float t0 = -1, was = 0, half = 0; b.Go(6, t => { if (t0 < 0 && b.Count(Hit.Warn) > 0) { t0 = t; was = e.t; } if (t0 >= 0 && t < t0 + 0.3f) half = e.t - was; }); Ok(t0 >= 0 && half > 0.05f && half < 0.22f, "somebody you cannot see starts a punch: the world slows down for a moment", $"after {t0:0.0} s, they get {half:0.00} s done in 0.3"); }
        }
    }
}
