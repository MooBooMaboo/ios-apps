// The tutorial, played from the first step to the last with a headset on: dotnet run -c Release -- tutor
using System;
using System.Collections.Generic;
using System.Linq;
using Duskline;
using UnityEngine;

namespace DusklineChecks
{
    /// Somebody who does what the card says.
    public class Pupil
    {
        public readonly Someone p; readonly bool talk; public string log = "";
        public Pupil(Someone p, bool talk) { this.p = p; this.talk = talk; }
        Game g => p.g; Swinger sw => p.g.player; Fight f => p.g.fight; City c => p.g.city;
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        float X => c.rig[1].start.pos.x; float Z(float z) => 380f + z;
        void Rest() { g.yaw = 0; for (int k = 0; k < 2; k++) { p.hand[k] = Someone.Ready(k); p.trigger[k] = p.grip[k] = false; p.aim[k] = Vector3.forward; } p.a = p.b = false; p.left = p.right = Vector2.zero; p.head = V(0, 1.65f, 0); p.look = Vector3.forward; Inputs i = p.i; i.yank = i.leave = i.dive = i.glide = i.crouch = i.punch = i.grab = false; }
        bool Desk => !p.i.headset;
        void Key(Action<bool> set, float sec = 0.1f) { set(true); p.Go(sec); set(false); p.Go(0.05f); }
        void Stick(Vector3 to) { float dx = to.x - sw.pos.x, dz = to.z - sw.pos.z, l = MathF.Max(MathF.Sqrt(dx * dx + dz * dz), 0.01f); float k = MathF.Min(1, l); p.left = new Vector2(dx / l * k, -dz / l * k); }
        /// Frame by frame until it is so, or time is up.
        bool Till(float sec, Func<bool> done, Action<float> each = null) { bool ok = false; int n = 0; while (n++ < sec * p.hz && !(ok = done())) { float t = n / p.hz; each?.Invoke(t); p.Go(1 / p.hz); if (trace && n % (g.lesson?.Now == Skill.Rise ? 2 : 9) == 0) Console.WriteLine($"      {t:0.0}  {sw.pos.x - 1300:0.0} {sw.pos.y:0.0} {sw.pos.z - 380:0.0}  v {sw.vel.y:0.0} {sw.vel.z:0.0}  L{(int)sw.lines[0].state} R{(int)sw.lines[1].state} {sw.lines[1].length:0} t{(p.trigger[1] ? 1 : 0)} {(sw.grounded ? "ground" : "")} {string.Join(" ", f.foes.Where(q => q.mood != Mood.Out).Select(q => $"{q.kind}:{q.mood}:{G.Flat(q.pos - sw.pos):0.0}m:air{q.air}{(q.hot ? ":hot" : "")}:hp{q.health:0}:y{q.Middle.y - sw.pos.y:0.0} hand {G.Dist(sw.pos + U.Pos(p.hand[0]), q.Middle):0.0}"))}"); } return ok; }
        public bool trace;
        bool On(int step) => g.lesson == null || g.lesson.at > step;
        int To(int step) => Lesson.Path[step].to;
        bool Beam(int k) => sw.lines[k].state == LineState.Attached;

        void WalkTo(Vector3 at, float sec = 6) => Till(sec, () => G.Flat(at - sw.pos) < 0.25f, _ => Stick(at));

        /// Off the edge and from beam to beam, one hand after the other.
        bool SwingOver(int step, float sec, params (float z, float y)[] beams)
        {
            int hand = 1; float rest = 0;
            return Till(sec, () => On(step), t =>
            {
                Vector3 to = c.rig[To(step)].start.pos; bool last = !beams.Any(b => Z(b.z) < sw.pos.z - 7) && !Beam(0) && !Beam(1);
                Stick(V(X, 0, last ? to.z - sw.vel.z * 0.4f : sw.pos.z - 9)); p.a = sw.grounded && t > 0.1f && t % 0.5f < 0.1f && !Beam(0) && !Beam(1); rest -= 1 / p.hz;
                if (p.trigger[hand]) { float past = Beam(hand) ? MathF.Atan2(sw.lines[hand].Pivot.z - sw.pos.z, sw.lines[hand].Pivot.y - sw.pos.y) : -9; if (past > 0.55f || past > 0.15f && sw.vel.y < -1) { p.trigger[hand] = false; hand = 1 - hand; rest = 0.12f; } }
                else if (!sw.grounded && sw.vel.y < 4 && rest < 0) foreach ((float z, float y) in beams) if (Z(z) < sw.pos.z - 7 && Z(z) > sw.pos.z - 60) { p.Point(hand, V(X, y + 1.2f, Z(z))); p.trigger[hand] = true; break; }
            });
        }

        /// Hand over the edge by winch: aim at the beam, hold both, let go up there.
        bool ReelUp(int step, Vector3 beam, float top)
        {
            if (sw.pos.z > beam.z + 15) { WalkTo(V(X + 2, 0, sw.pos.z), 2); WalkTo(V(X + 2, 0, beam.z + 14), 4); }          // round the post, if you still stand behind it
            WalkTo(V(X, 0, beam.z + 14)); p.left = Vector2.zero; p.Go(0.3f); bool off = false;
            return Till(12, () => On(step), t =>
            {
                if (!off) { p.Point(1, beam); p.trigger[1] = true; p.grip[1] = Beam(1); if (sw.pos.y > top + 2) off = true; }
                else { p.trigger[1] = p.grip[1] = false; Stick(V(X, 0, c.rig[To(step)].start.pos.z - sw.vel.z * 0.6f)); if (sw.grounded) p.left = Vector2.zero; }
            });
        }

        // --- on somebody ---
        Foe Him() { Foe him = null; Till(4, () => (him = f.foes.LastOrDefault(q => q.mood != Mood.Out && !q.beaten && q.rise >= 1)) != null); return him; }
        /// In front of them, with your back to where you came from.
        void Face(Foe q, float far)
        {
            bool Full(Vector3 at) => c.world.lo.Where((lo, k) => { Vector3 hi = c.world.hi[k]; return lo.x < at.x + 0.4f && hi.x > at.x - 0.4f && lo.z < at.z + 0.4f && hi.z > at.z - 0.4f && lo.y < at.y + 1.7f && hi.y > at.y + 0.05f; }).Any();          // something stands there: take them to where there is room
            City.Deck d = g.lesson.Deck; if (Full(V(q.pos.x, d.hi.y, q.pos.z + far)) || q.pos.z + far > d.hi.z - 0.7f) q.pos = V(d.start.pos.x, q.pos.y, d.start.pos.z - far * 0.5f);
            sw.Teleport(V(q.pos.x, g.lesson.Deck.hi.y + 0.02f, q.pos.z + far)); sw.vel = Vector3.zero; g.yaw = 0; p.Go(0.05f); }
        Vector3 Local(Vector3 at) => U.Pos(at - sw.pos);
        void Move(int k, Vector3 to, float speed, float most = 0.6f) => Till(most, () => (p.hand[k] - to).magnitude < 0.02f, _ => p.hand[k] = Vector3.MoveTowards(p.hand[k], to, speed / p.hz));
        void Hit(int k, Func<Vector3> at, float sec = 0.3f) => Till(sec, () => (p.hand[k] - Local(at())).magnitude < 0.05f, _ => p.hand[k] = Vector3.MoveTowards(p.hand[k], Local(at()), 6f / p.hz));
        static Vector3 Back(int k) => V(k == 0 ? -0.2f : 0.2f, 1.15f, 0.02f);
        void Jab(Foe q) { if (Desk) { p.Point(1, q.At(Part.Head)); p.Go(0.1f); Key(v => p.i.punch = v); p.Go(0.3f); return; } p.hand[1] = Back(1); p.Go(0.2f); Hit(1, () => q.At(Part.Head)); Move(1, Someone.Ready(1), 1.4f, 0.5f); }
        void Both(Vector3 a, Vector3 b, float speed, float most = 0.6f) => Till(most, () => (p.hand[0] - a).magnitude < 0.02f && (p.hand[1] - b).magnitude < 0.02f, _ => { p.hand[0] = Vector3.MoveTowards(p.hand[0], a, speed / p.hz); p.hand[1] = Vector3.MoveTowards(p.hand[1], b, speed / p.hz); });
        /// One swing of a kind. At the keyboard A, D and S held with the key say which.
        void Asked(Foe q, Swing s, int jab)
        {
            if (Desk) { p.Point(1, q.At(Part.Head)); p.Go(0.05f); p.left = s == Swing.Left ? new Vector2(-1, 0) : s == Swing.Right ? new Vector2(1, 0) : s == Swing.Over ? new Vector2(0, -1) : Vector2.zero; Key(v => p.i.punch = v, 0.05f); p.left = Vector2.zero; p.Go(0.3f); return; }
            switch (s)
            {
                case Swing.Left: Move(1, V(0.42f, 1.45f, 0.42f), 3); Move(1, V(-0.32f, 1.58f, 0.70f), 6); break;
                case Swing.Right: Move(0, V(-0.42f, 1.45f, 0.42f), 3); Move(0, V(0.32f, 1.58f, 0.70f), 6); break;
                case Swing.Over: Move(1, V(0.12f, 1.98f, 0.36f), 3); Move(1, V(0, 1.22f, 0.70f), 6); break;
                case Swing.Upper: Move(1, V(0.08f, 0.85f, 0.45f), 3); Move(1, V(0.03f, 1.75f, 0.72f), 6); break;
                case Swing.Both: Both(V(-0.14f, 1.3f, 0.2f), V(0.14f, 1.3f, 0.2f), 3); Both(V(-0.12f, 1.32f, 0.85f), V(0.12f, 1.32f, 0.85f), 6); break;
                default: Move(jab, Back(jab), 3); Hit(jab, () => q.Up ? f.Front(q, jab == 1) : q.At(Part.Head)); break;
            }
            Both(Someone.Ready(0), Someone.Ready(1), 3, 0.5f);
        }
        void Tap(Func<Vector3> at, int n) { p.grip[1] = false; p.Point(1, at()); p.Go(0.3f); Till(0.25f + 0.2f * n, () => false, t => { p.Point(1, at()); p.grip[1] = t > 0.05f && (t - 0.05f) % 0.2f < 0.1f; }); p.grip[1] = false; p.Go(0.25f); }

        /// One go at the step the card asks for.
        public void Try()
        {
            Lesson l = g.lesson; int step = l.at; Rest();
            switch (l.Now)
            {
                case Skill.Walk: Till(10, () => On(step), _ => Stick(c.rig[1].start.pos)); break;
                case Skill.Jump: WalkTo(V(X, 0, Z(-6))); Till(6, () => On(step), _ => { Stick(c.rig[2].start.pos); p.a = sw.pos.z < Z(-12.8f) && sw.pos.z > Z(-15); }); break;
                case Skill.Climb: if (Desk) { WalkTo(V(X, 0, Z(-24)), 3); Till(4, () => On(step), _ => { p.left = new Vector2(0, 1); p.a = sw.pos.z < Z(-25.8f); }); break; }
                    WalkTo(V(X, 0, Z(-29.4f)), 3); Till(12, () => On(step), t =>
                    {
                        // Hand over hand up the wall, then over.
                        int k = (int)(t / 0.5f) % 2, o = 1 - k; float u = t % 0.5f / 0.5f; p.left = new Vector2(0, sw.pos.y > 42.2f ? 1 : 0.2f);
                        p.hand[k] = V(k == 0 ? -0.2f : 0.2f, 1.9f - 0.9f * u, 0.36f); p.grip[k] = true; p.hand[o] = V(o == 0 ? -0.2f : 0.2f, 1.0f + 0.9f * u, u < 0.9f ? 0.25f : 0.36f); p.grip[o] = false;
                    }); break;
                case Skill.Release: SwingOver(step, 9, (-70, 69)); break;
                case Skill.Other: SwingOver(step, 25, (-164, 65), (-194, 65), (-224, 65)); break;
                case Skill.Climbing: RunUp(step, V(X, 0, Z(-281)), false); break;
                case Skill.Kickoff: { g.yaw = 0; WalkTo(V(X, 0, Z(-281))); float on = 0; Till(6, () => On(step), t => { on = sw.climbs ? on + 1 / p.hz : 0; p.left = new Vector2(0, 1); p.a = sw.grounded ? sw.pos.z < Z(-282.5f) && t % 0.5f < 0.1f : on > 0.4f; }); break; }
                case Skill.Haul: RunUp(step, V(X, 0, Z(-786)), true); break;
                case Skill.Flow: WalkTo(V(X + 4.6f, 0, Z(-806))); WalkTo(V(X + 4.6f, 0, Z(-814.8f))); Till(9, () => On(step), t => { Stick(c.rig[To(step)].start.pos); p.a = sw.grounded && sw.pos.y > 50 && t % 0.4f < 0.1f; bool air = !sw.grounded && sw.airTime > 0.2f; p.click = air && sw.airTime < 0.3f; p.right = air && sw.airTime > 0.4f && sw.airTime < 1.4f ? new Vector2(0, 1) : Vector2.zero; }); break;
                case Skill.Zip:
                {
                    WalkTo(V(X, 0, Z(-308.5f))); Vector3 beam = V(X, 111, Z(-391)); float hold = 0; bool off = false; Vector3 home = Someone.Ready(1);
                    Till(12, () => On(step), t =>
                    {
                        p.left = new Vector2(0, 1); p.a = t < 0.15f; if (off) { p.trigger[1] = false; return; }
                        if (!Beam(1)) { p.hand[1] = home; p.Point(1, beam); p.trigger[1] = t > 0.2f; hold = 0; return; }
                        hold += 1 / p.hz; float u = hold % 0.9f; p.i.yank = hold > 0.25f && u < 0.14f; if (hold > 0.25f && u < 0.14f) p.hand[1] -= p.aim[1] * (5f / p.hz); else p.hand[1] = Vector3.MoveTowards(p.hand[1], home, 1.2f / p.hz);
                        off = sw.pos.z < Z(-366); if (off) p.left = new Vector2(0, -1);
                    }); break;
                }
                case Skill.Dive: WalkTo(V(X, 0, Z(-400))); Till(8, () => On(step), _ => { Stick(c.rig[8].start.pos); p.i.dive = !sw.grounded; for (int k = 0; k < 2; k++) p.hand[k] = V(k == 0 ? -0.25f : 0.25f, 0.85f, 0); }); break;
                case Skill.Roll: WalkTo(V(X, 0, Z(-433))); Till(8, () => On(step), _ => { Stick(c.rig[To(step)].start.pos); float ttg = (sw.pos.y - 22) / MathF.Max(1, -sw.vel.y); p.a = !sw.grounded && sw.vel.y < -4 && ttg < 0.3f && ttg > 0.05f; }); break;
                case Skill.Trick: WalkTo(V(X, 0, Z(-459))); p.left = Vector2.zero; p.Go(0.3f); for (int k = 0; k < 2; k++) { p.Point(k, V(X + (k == 0 ? -6 : 6), 31, Z(-467.4f))); p.trigger[k] = true; if (Desk) p.Go(0.4f); }
                    p.Go(0.4f); Till(1.5f, () => sw.sling > 0.85f, _ => p.left = new Vector2(0, -0.6f)); p.trigger[0] = p.trigger[1] = false; p.left = Vector2.zero; Till(8, () => On(step), t => { p.a = !sw.grounded && t < 1.2f && t % 0.3f < 0.1f; if (t > 0.6f) p.left = new Vector2(0, sw.pos.z > Z(-515) ? 1 : -1); if (sw.grounded && t > 1) p.left = Vector2.zero; }); break;
                case Skill.Flip: WalkTo(V(X, 0, Z(-400))); Till(8, () => On(step), t => { Stick(c.rig[To(step)].start.pos); p.a = !sw.grounded && sw.airTime > 0.15f && sw.airTime < 0.3f; }); break;
                case Skill.Sling:
                    WalkTo(V(X, 0, Z(-459))); p.left = Vector2.zero; p.Go(0.3f); for (int k = 0; k < 2; k++) { p.Point(k, V(X + (k == 0 ? -6 : 6), 31, Z(-467.4f))); p.trigger[k] = true; if (Desk) p.Go(0.4f); }
                    p.Go(0.4f); Till(1.5f, () => sw.sling > 0.85f, _ => p.left = new Vector2(0, -0.6f)); p.trigger[0] = p.trigger[1] = false; p.left = Vector2.zero; Till(8, () => On(step), t => { if (t > 0.6f) p.left = new Vector2(0, sw.pos.z > Z(-515) ? 1 : -1); if (sw.grounded && t > 1) p.left = Vector2.zero; }); break;
                case Skill.Run:
                    WalkTo(V(X + 8.2f, 0, Z(-544))); Till(9, () => On(step), t =>
                    {
                        Stick(V(X + (sw.pos.z < Z(-575) ? 4 : 8.3f), 0, sw.pos.z - 9)); p.a = sw.grounded && sw.pos.z < Z(-556.5f) && sw.pos.z > Z(-561);
                    }); break;
                case Skill.Tie: WalkTo(V(X, 0, Z(-600.6f))); p.left = Vector2.zero; p.Go(0.3f); p.Point(1, V(X, 26.5f, Z(-618))); p.trigger[1] = true; p.Go(0.5f); if (Desk) Key(v => p.i.leave = v); p.a = !Desk; p.Go(0.6f); break;
                case Skill.Perch:
                    if (c.world.webs.all.Count == 0) { WalkTo(V(X, 0, Z(-600.6f))); p.left = Vector2.zero; p.Go(0.3f); p.Point(1, V(X, 26.5f, Z(-618))); p.trigger[1] = true; p.Go(0.5f); p.a = true; p.Go(0.6f); Rest(); p.Go(0.2f); }
                    WalkTo(V(X, 0, Z(-600.4f)), 2); Till(20, () => On(step), t =>
                    {
                        bool up = sw.perch != null, over = sw.pos.z < Z(-616.4f); p.i.crouch = !(t < 0.2f || up && over); p.head = V(0, t < 0.2f || up && over ? 1.65f : 0.95f, 0); p.a = t > 0.2f && t < 0.35f || up && over && t % 0.6f < 0.1f; p.left = new Vector2(0, up || t > 0.2f ? 1 : 0); if (!up && over) p.left = Vector2.zero;
                    }); p.i.crouch = p.a = false; p.left = Vector2.zero; p.Go(0.3f); break;
                case Skill.Reel: ReelUp(step, V(X, 87, Z(-640)), 60); break;
                case Skill.Glide: WalkTo(V(X, 0, Z(-660))); Till(16, () => On(step), t => { Stick(c.rig[To(step)].start.pos); p.a = sw.grounded && sw.pos.z < Z(-662.8f) && sw.pos.y > 50; bool air = !sw.grounded; p.i.glide = air; for (int k = 0; k < 2; k++) p.hand[k] = air ? V(k == 0 ? -0.75f : 0.75f, 1.4f, 0) : Someone.Ready(k); }); break;

                case Skill.Kick: { Foe q = Him(); Face(q, 5); Till(2, () => On(step), t => { Stick(q.pos); p.a = G.Flat(q.pos - sw.pos) < 3.6f && t < 1.5f; }); break; }
                case Skill.Lock: { Foe q = Him(); Till(3, () => q.Up && q.rise >= 1); Face(q, 3); if (Desk) { Jab(q); p.Go(0.4f); break; } p.hand[1] = Back(1); p.Go(0.2f); Move(1, V(0.1f, 1.4f, 0.6f), 5f, 0.3f); p.Go(0.5f); break; }
                case Skill.Throw:
                {
                    Foe q = Him(); Till(3, () => q.Up && q.rise >= 1); Face(q, 0.9f); if (Desk) { p.Point(1, q.At(Part.Body)); p.Go(0.1f); p.i.grab = true; p.Go(0.8f); p.look = new Vector3(0.6f, 0.2f, 0.7f).normalized; p.Go(0.3f); p.i.grab = false; p.Go(0.4f); break; }
                    Till(1.5f, () => (p.hand[1] - Local(q.body.p[Flesh.FIST + 1])).magnitude < 0.03f, _ => p.hand[1] = Vector3.MoveTowards(p.hand[1], Local(q.body.p[Flesh.FIST + 1]), 1.2f / p.hz)); p.grip[1] = true; p.Go(0.3f);
                    Till(1.2f, () => !q.Up, t => p.hand[1] = Vector3.MoveTowards(p.hand[1], V(0.3f, 0.8f, -0.2f), 2.5f / p.hz)); p.Go(0.2f); Till(0.25f, () => false, t => { p.hand[1] += V(-3.6f, 1.2f, 1.5f) / p.hz; p.grip[1] = t < 0.18f; }); p.Go(0.4f); break;
                }
                case Skill.Slow: p.b = true; p.Go(0.1f); p.b = false; p.Go(0.3f); break;
                // The fights: somebody who has played for an hour, or at a keyboard whatever the sign says.
                case Skill.Follow: case Skill.Star: case Skill.Call: case Skill.Rise: case Skill.Pass: case Skill.Hands: case Skill.Round: case Skill.Bent: case Skill.Next: case Skill.Big: case Skill.Gang:
                {
                    if (!Desk) { var him = new Fighter(p) { rises = l.Now == Skill.Rise, plain = l.Now == Skill.Rise || l.Now == Skill.Follow || l.Now == Skill.Pass || l.New }; for (int k = 0; k < (l.Real ? 60 : 25) && !On(step); k++) him.Fight(1); break; }
                    for (int k = 0; k < (l.Real ? 160 : 25) && !On(step); k++)
                    {
                        Foe q = f.up ?? f.To ?? f.foes.LastOrDefault(e => e.mood != Mood.Out && !e.beaten && e.rise >= 1 && e.act == null); if (q == null || f.Bag != null) { if (f.Bag != null) Key(v => p.i.punch = v, 0.05f); else p.Go(0.3f); continue; }
                        if (q == f.To) { Vector3 d = q.pos - sw.pos; g.yaw = MathF.Atan2(-d.x, -d.z); p.Go(0.3f); } else if (f.up == null && (G.Flat(q.pos - sw.pos) > 1.6f || !q.Up)) Face(q, q.heavy ? 1.2f : 0.9f); if (q.Attacking && q.heavy) { p.i.crouch = true; p.Go(0.9f); p.i.crouch = false; }
                        if (f.next == Swing.Web) { Foe w = f.Cue ?? q; p.Point(1, w.Middle); p.Go(0.1f); p.Point(1, w.Middle); p.trigger[1] = true; p.Go(0.3f); p.trigger[1] = false; p.Go(0.3f); continue; }
                        Asked(q, f.next == Swing.Last ? Swing.Any : f.next, k % 2); if (f.Riding != null && l.Now == Skill.Rise) { p.a = true; p.Go(0.1f); p.a = false; p.Go(0.5f); }
                    }
                    break;
                }
                case Skill.Arms:
                {
                    Foe q = Him(); if (q == null || !Till(6, () => (q = f.foes.LastOrDefault(e => e.gear && e.mood != Mood.Out && e.rise >= 1)) != null)) break;
                    Face(q, 2.5f); p.Go(0.3f); p.Point(1, q.At(Part.Gear)); p.trigger[1] = true; Till(0.6f, () => f.lines[1].state == LineState.Attached, _ => p.Point(1, q.At(Part.Gear))); p.grip[1] = true; Till(1, () => f.hold[1] != null); p.trigger[1] = false; p.Go(0.2f); p.Point(1, q.Middle);
                    if (!Desk) { Move(1, V(0.25f, 1.6f, -0.15f), 2); Till(0.3f, () => p.hand[1].z > 0.3f, _ => p.hand[1] = Vector3.MoveTowards(p.hand[1], V(0.15f, 1.45f, 0.6f), 5 / p.hz)); }
                    p.grip[1] = false; p.Go(1); p.hand[1] = Someone.Ready(1); break;
                }
                case Skill.Dodge: { Foe q = Him(); if (q == null) break; Till(3, () => q.Up && q.rise >= 1); Face(q, 1.5f); p.look = Vector3.forward; float t0 = 9; Till(9, () => On(step) || q.mood == Mood.Out, _ => { t0 = q.Attacking ? q.mood == Mood.Wind && q.t < 0.02f ? 0 : t0 + 1 / p.hz : 0; bool now = q.Attacking && t0 > 0.3f; if (Desk) p.i.crouch = now; else p.head = Vector3.MoveTowards(p.head, now ? V(0.30f, 1.05f, 0.05f) : V(0, 1.65f, 0), 2f / p.hz); }); p.i.crouch = false; break; }
                case Skill.Back:
                {
                    for (int k = 0; k < 3 && !On(step); k++)
                    {
                        Foe q = Him(); if (q == null) break; Till(3, () => q.Up && q.rise >= 1); Face(q, 1.5f); p.look = Vector3.forward; float t0 = 9; Till(9, () => f.To == q || On(step) || q.mood == Mood.Out, _ => { t0 = q.Attacking ? q.mood == Mood.Wind && q.t < 0.02f ? 0 : t0 + 1 / p.hz : 0; bool now = q.Attacking && t0 > 0.3f; if (Desk) p.i.crouch = now; else p.head = Vector3.MoveTowards(p.head, now ? V(0.30f, 1.05f, 0.05f) : V(0, 1.65f, 0), 2f / p.hz); });
                        p.i.crouch = false; if (f.To != q) continue; Till(0.35f, () => false, _ => p.head = Vector3.MoveTowards(p.head, V(0, 1.65f, 0), 2.2f / p.hz)); Asked(q, f.next == Swing.Last ? Swing.Any : f.next, 1); p.Go(0.3f);
                    }
                    break;
                }
                case Skill.Side: { Foe q = null; if (Till(8, () => (q = f.foes.LastOrDefault(e => e.parry)) != null) == false || q == null) break; p.Go(0.3f); if (Desk) { Key(v => p.i.punch = v); p.Go(0.8f); break; } int s = f.SideOf(q), k = s > 0 ? 1 : 0; Move(k, V(s * 0.62f, 1.4f, 0.12f), 5f); p.Go(0.8f); break; }
                case Skill.Wrap: { Foe q = Him(); Till(3, () => q.Up && q.rise >= 1); Face(q, 4); Tap(() => q.At(Part.Body), 6); break; }
            }
            Rest(); p.Go(0.6f);
        }

        /// At the wall, jump, and keep going. With webs: one after the other, further up, and pull.
        void RunUp(int step, Vector3 from, bool webs)
        {
            p.g.yaw = 0; WalkTo(from); int hand = 1; float held = 0; Vector3 face = Vector3.zero;
            Till(14, () => On(step), t =>
            {
                bool past = sw.pos.z < c.rig[To(step)].hi.z - 1 && !sw.climbs; p.left = new Vector2(0, past ? 0 : 1); p.a = sw.grounded && sw.pos.z < from.z - 1.5f && t % 0.5f < 0.1f; p.i.yank = false; for (int k = 0; k < 2; k++) p.hand[k] = Vector3.MoveTowards(p.hand[k], Someone.Ready(k), 2f / p.hz);
                if (!webs || !sw.climbs || sw.pos.y > c.rig[To(step)].hi.y - 9) { p.trigger[0] = p.trigger[1] = false; held = 0; return; }
                if (!Beam(hand)) { if (held > 0.3f) { p.trigger[hand] = false; held = 0; hand = 1 - hand; return; } held += 1 / p.hz; p.hand[hand] = V(hand == 0 ? -0.2f : 0.2f, 1.7f, 0.45f); p.aim[hand] = V(0, -0.1f, 1).normalized; p.trigger[hand] = held > 0.05f; return; }
                held += 1 / p.hz; p.i.yank = held > 0.4f && held < 0.55f; if (held > 0.35f && held < 0.6f) p.hand[hand] += V(0, -0.6f, -0.8f) * (5f / p.hz); if (held > 0.8f) { p.trigger[hand] = false; hand = 1 - hand; held = 0; }
            }); p.trigger[0] = p.trigger[1] = false;
        }
    }

    public static class Tutor
    {
        /// only: play just this move, and print every step of it. part: 1 to 4 for two parts of the eight, so that they can run side by side. ends: how it starts, what the menus do with it, and how it finishes.
        public static void Run(Action<bool, string, string> Ok, bool talk, string only = null, float hz = 72, bool desk = false, int part = 0, bool ends = false)
        {
            Resources.Root = System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../Assets/Duskline/Resources");
            var cam = new GameObject("Camera").AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 4500f; Pictures.Cam = cam;
            var p = new Someone(cam) { hz = hz }; p.i.headset = !desk; Game g = p.g; const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic; bool Known() => (bool)typeof(Game).GetField("_tutored", F).GetValue(g);
            void Pick(string s) { g.menu.items.First(q => q.label == s).act(); p.Go(0.8f); }
            Lesson From(int at) { g.lesson = new Lesson(g.city, at); typeof(Game).GetMethod("Again", F).Invoke(g, null); p.Go(0.5f); return g.lesson; }
            Lesson l; int all = Lesson.Path.Length;

            if (only != null)
            {
                var skill = (Skill)Enum.Parse(typeof(Skill), only); var one = new Pupil(p, true) { trace = true };
                foreach (int at in Enumerable.Range(0, all).Where(k => Lesson.Path[k].skill == skill)) { From(at); for (int n = 0; n < 3 && g.lesson != null && g.lesson.at == at; n++) { Console.WriteLine($"  {at} try {n + 1}"); one.Try(); Console.WriteLine($"  -> {(g.lesson == null || g.lesson.at > at ? "done" : "not yet")}, used {g.lesson?.used}, count {g.lesson?.done}, misses {g.lesson?.misses}, let through {g.lesson?.spared}"); } }
                return;
            }

            if (!ends)
            {
                int from = part > 0 ? Lesson.Parts[part * 2 - 2] : 0, until = part > 0 ? Lesson.End(part * 2 - 1) : all; l = From(from);
                var pupil = new Pupil(p, talk); var slow = new List<string>(); var stuck = new List<string>();
                while (!l.Over && g.lesson == l && l.at < until)
                {
                    int at = l.at, n = 0, let = l.spared; string what = Lesson.Path[at].name; pupil.trace = Environment.GetEnvironmentVariable("TRACE") == Lesson.Path[at].skill.ToString();
                    while (g.lesson == l && l.at == at && n < 6) { pupil.Try(); n++; if (talk) Console.WriteLine($"    {what} try {n}: {(l.at > at ? "done" : "not yet")}  at {g.player.pos.x - 1300:0.0} {g.player.pos.y:0.0} {g.player.pos.z - 380:0.0}  used {l.used} misses {l.misses} time {l.time:0} foes {string.Join(" ", g.fight.foes.Select(q => q.kind + ":" + q.mood + (q.gear ? "+" : "")))}"); }
                    if (n > 2) slow.Add($"{what} {n}"); if (l.spared > let) stuck.Add(what + " (let through)"); if (l.at == at) { stuck.Add(what); if (l.Skip()) typeof(Game).GetMethod("Dark", F).Invoke(g, new object[] { (Action)(() => typeof(Game).GetMethod("Again", F).Invoke(g, null)) }); p.Go(1); }
                }
                Ok(stuck.Count == 0, $"a player {(desk ? "at a keyboard" : "with a headset on")} makes every move the tutorial asks for{(part > 0 ? $", parts {part * 2 - 1} and {part * 2}" : "")}", $"{until - from} moves in {l.time:0} s{(slow.Count > 0 ? ", took a few tries: " + string.Join(", ", slow) : "")}{(stuck.Count > 0 ? ", STUCK: " + string.Join(", ", stuck) : "")}");
                return;
            }

            var without = Enum.GetValues(typeof(Skill)).Cast<Skill>().Where(s => Lesson.Find(s) < 0).ToList(); var twice = Lesson.Path.Where(s => s.skill != Skill.Gang).GroupBy(s => s.skill).Where(s => s.Count() > 1).Select(s => s.Key).ToList();
            Ok(without.Count == 0 && twice.Count == 0, "every move there is has a place of its own in the tutorial", $"{Lesson.MAIN} steps in {Lesson.PARTS} parts, and {all - Lesson.MAIN} extra in {Lesson.Parts.Length - Lesson.PARTS}{(without.Count > 0 ? ", without: " + string.Join(" ", without) : "")}{(twice.Count > 0 ? ", twice: " + string.Join(" ", twice) : "")}");
            var wordy = Lesson.Path.Where(s => s.why.Length > 85 || s.vr.Length > 80 || s.desk.Length > 80 || s.hint?.Length > 90 || s.why == "" || !s.free && s.hint == null).Select(s => s.name).ToList();
            Ok(wordy.Count == 0, "each of them says why, what to press and what helps, and keeps it short", wordy.Count == 0 ? "" : string.Join(", ", wordy));
            var idle = Enum.GetValues(typeof(Skill)).Cast<Skill>().Where(s => !Coach.Moves.ContainsKey(s)).ToList(); var odd = Coach.Moves.Where(m => m.Value.Split(' ').Any(b => b.Length < 2 || Coach.HANDS.IndexOf(char.ToLower(b[0])) < 0 || Coach.HANDS.IndexOf(char.ToLower(b[1])) < 0 || b.Substring(2).Any(c => Coach.BODY.IndexOf(c) < 0))).Select(m => m.Key).ToList();
            Ok(odd.Count == 0 && idle.OrderBy(s => s).SequenceEqual(new[] { Skill.Slow, Skill.Big, Skill.Gang }.OrderBy(s => s)), "the little man beside the card shows all of them, but for the fights and what is only a button", $"not: {string.Join(" ", idle)}{(odd.Count > 0 ? ", cannot be read: " + string.Join(" ", odd) : "")}");
            Ok(Lesson.MAIN <= 15 && Lesson.PARTS == 4 && Enumerable.Range(0, Lesson.Parts.Length).All(k => Lesson.End(k) - Lesson.Parts[k] <= 7), "short: fifteen steps, one thing at a time, and the rest is extra", string.Join(", ", Enumerable.Range(0, Lesson.Parts.Length).Select(k => Lesson.Path[Lesson.Parts[k]].part + " " + (Lesson.End(k) - Lesson.Parts[k]))));
            l = From(Lesson.Find(Skill.Dodge)); bool early = false; for (int k = 0; k < 4 * p.hz; k++) { p.Go(1 / p.hz); early |= g.fight.foes.Any(q => q.Attacking); } bool swings = false; for (int k = 0; k < 6 * p.hz && !swings; k++) { p.Go(1 / p.hz); swings = g.fight.foes.Any(q => q.Attacking); }
            Ok(!early && swings, "nobody swings at you before you have read the card", $"in the first four seconds {early}, after that {swings}");
            Ok(Lesson.Path.All(s => s.tune == null || s.tune.Any(c => "JHUB".Contains(c))), "no lesson asks for nothing but webs", "");
            Ok(g.city.rig.All(d => d.lo.x > City.HALF_X + 2 * T.LINE_RANGE), "the docks are out of reach of the island", $"{g.city.rig.Min(d => d.lo.x) - City.HALF_X:0} m off");

            // The very first launch: comfort, then the docks.
            PlayerPrefs.DeleteAll(); g.Greet(); p.Go(1); Pick("Play"); bool comfort = g.Paused && g.menu.title == "Before you swing" && g.lesson != null; Pick("Start mission 1"); l = g.lesson; bool there = !g.Paused && g.player.grounded && G.Dist(g.player.pos, l.start.pos) < 1;
            Ok(comfort && there, "Play asks for your comfort the first time, then starts the tutorial", $"comfort {comfort}, on the docks {there}");
            g.player.Teleport(l.start.pos + new Vector3(80, -30, 0)); p.Go(6); Ok(g.lesson == l && l.at == 0 && g.player.grounded && G.Dist(g.player.pos, l.start.pos) < 1.5f, "fall into the sea and you are back on the last roof, with nothing lost", $"step {l.at}");

            // The roof is not the point, the move is.
            l = From(Lesson.Find(Skill.Zip)); int zip = l.at; string how = ""; for (int k = 0; k < 3; k++) { g.player.Teleport(g.city.rig[(int)City.Stage.Bridge].start.pos + G.Up * 0.1f); p.Go(1.5f); how += l.at > zip ? "on " : G.Dist(g.player.pos, l.start.pos) < 1.5f ? "again " : "? "; }
            Ok(how == "again again on ", "get to the next roof without the move and you go again. The third time it lets you through", how.Trim());
            l = From(Lesson.Find(Skill.Other)); g.player.Teleport(new Vector3(g.city.rig[1].start.pos.x + 20, 0.05f, 380 - 200)); p.Go(10); Ok(G.Dist(g.player.pos, l.start.pos) < 1.5f, "down in the street you are helped back up", $"{G.Dist(g.player.pos, l.start.pos):0.0} m from the roof");
            l = From(Lesson.Find(Skill.Zip)); g.input.slow = false; g.fight.Add(FoeKind.Runner, l.start.pos + new Vector3(0, 0, 3)); g.player.Teleport(l.start.pos + new Vector3(0, 0, 40)); g.player.vel = G.Up * 4; p.Go(0.2f); p.b = true; p.Go(0.1f); bool flips = g.who.flip.on && !g.fight.tempo.on; p.b = false; p.Go(4);
            Ok(flips, "B is a flip between the fights, whoever is still lying about", $"flip {flips}");

            // From the pause menu: skip a step, walk out into a fight.
            g.OpenMenu(); p.Go(0.1f); Pick("Main menu"); Pick("Tutorial"); bool every = g.menu.items.Count == Lesson.Parts.Length + 1; Pick("Get moving"); if (g.menu.title == "Before you swing") Pick("Start mission 1"); l = g.lesson; bool fresh = l != null && l.at == 0 && !g.Paused; g.OpenMenu(); p.Go(0.1f); Pick("Skip"); p.Go(0.5f); bool moved = l.at == 1 && G.Dist(g.player.pos, l.start.pos) < 1.5f;
            Ok(every && fresh && moved, "the tutorial starts from the top, and Skip takes you to the next step", $"all parts {every}, from the top {fresh}, moved {moved}");
            g.OpenMenu(); p.Go(0.1f); Pick("Fights"); Pick("Rooftop Rumble"); p.Go(0.6f); Ok(g.lesson == null && g.bout != null && g.fight.On, "a fight from the menu leaves the tutorial behind", $"{g.fight.foes.Count} there");
            g.OpenMenu(); p.Go(0.1f); Pick("Main menu"); p.Go(0.5f); Pick("Tutorial"); Pick("They hit back"); Ok(g.lesson != null && g.lesson.Now == Skill.Dodge && !g.Paused && g.player.grounded && G.Dist(g.player.pos, g.city.rig[(int)City.Stage.Far].start.pos) < 1.5f, "you can start at any part of it, on the roof where that part begins", $"{g.lesson?.Now}");

            // The last of them is down: you stand on the pier, the light is on and the ferry comes in. Then home.
            l = From(Lesson.MAIN - 1); bool dark = !(bool)typeof(Game).GetField("_lit", F).GetValue(g); Vector3 dock = g.city.rig[(int)City.Stage.Dock].start.pos; float away = G.Dist(g.city.world.movers.ferry, g.city.berth); for (int k = 0; k < 160 && !l.Over; k++) { if (l.Now == Skill.Gang && l.since < 25) { p.Go(0.5f); continue; } foreach (Foe q in g.fight.foes) { q.health = 0; q.beaten = true; q.Turn(Mood.Out); } p.Go(0.25f); } p.Go(1);
            bool pier = l.Over && g.player.grounded && G.Dist(g.player.pos, dock) < 1.5f && (bool)typeof(Game).GetField("_lit", F).GetValue(g); p.Go(10.5f); float came = G.Dist(g.city.world.movers.ferry, g.city.berth); p.Go(5);
            Ok(dark && pier && came < 8 && g.lesson == null && Known() && g.Paused && g.menu.title == "Mission complete", "win the last fight and you stand on the pier: the light goes on, the ferry comes in, and you are done", $"dark before {dark}, on the pier in the light {pier}, ferry from {away:0} m to {came:0} m, menu \"{g.menu.title}\""); g.CloseMenu(); p.Go(0.5f);

            // The end of the extra ones: up the lighthouse, and home.
            float berth = 0; l = From(Lesson.NEW - 1); Ok((bool)typeof(Game).GetField("_lit", F).GetValue(g), "the lamp is lit when you are up there", ""); p.Go(34); berth = G.Dist(g.city.world.movers.ferry, g.city.berth); g.player.Teleport(g.city.berth + new Vector3(0, 9, 14)); for (int k = 0; k < 3 && !l.Over; k++) { l.used = true; p.Go(2.5f); }
            Ok(berth < 6 && l.Over && g.player.grounded && MathF.Abs(g.player.pos.y - (City.SEA + 3.3f)) < 0.2f, "the ferry comes in, and you can land on it", $"{berth:0.0} m from the pier, you at {g.player.pos.y - City.SEA:0.0} m above the water, over {l.Over}");
            p.Go(12); Ok(g.lesson == null && Known() && G.Dist(g.player.pos, g.city.starts[0].pos) < 2 && g.Paused && g.menu.title == "Mission complete" && !g.fight.On, "after that you wake up in the apartment", $"menu \"{g.menu.title}\"");
        }

        /// The wall over the gap, for everybody: good arms, lazy arms, arms all over the place, steering a bit wrong.
        public static void Wall(Action<bool, string, string> Ok)
        {
            Resources.Root = System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../Assets/Duskline/Resources");
            var cam = new GameObject("Camera").AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 4500f; Pictures.Cam = cam; const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var bad = new List<string>(); int all = 0; var rnd = new Random(5);
            foreach (string arms in new[] { "still", "pumping", "flailing", "reaching" }) foreach (float turn in new[] { -0.12f, 0f, 0.15f, 0.35f }) foreach (float x in new[] { 7.2f, 8.3f })
            {
                var p = new Someone(cam); p.i.headset = true; Game g = p.g; g.lesson = new Lesson(g.city, Lesson.Find(Skill.Run)); typeof(Game).GetMethod("Again", F).Invoke(g, null); p.Go(0.5f); Swinger sw = g.player; float X = g.city.rig[0].start.pos.x - 15f, slow = 0; int at = g.lesson.at; bool ran = false, over = false;
                sw.Teleport(new Vector3(X + x, 24.02f, 380f - 546f)); sw.vel = Vector3.zero; g.yaw = 0; p.Go(0.2f);
                for (float t = 0; t < 7 && !over; t += 1 / p.hz)
                {
                    p.left = new Vector2(MathF.Sin(turn), MathF.Cos(turn)); if (sw.pos.z < 380f - 578f) p.left = new Vector2(-0.3f, 0.95f); p.a = sw.grounded && sw.pos.z < 380f - 556.5f && sw.pos.z > 380f - 561f; float s = MathF.Sin(t * 13f), q = MathF.Sin(t * 17f);
                    for (int k = 0; k < 2; k++) p.hand[k] = Someone.Ready(k) + (arms == "pumping" ? new Vector3(0, s * 0.08f, s * 0.2f) * (k == 0 ? 1 : -1) : arms == "flailing" ? new Vector3(q * 0.16f, s * 0.14f, s * 0.2f) * (k == 0 ? 1 : -1) : arms == "reaching" && k == 1 ? new Vector3(0.35f, 0.1f, 0.1f) : Vector3.zero);
                    p.Go(1 / p.hz); ran |= sw.wallRun != Vector3.zero; over = g.lesson == null || g.lesson.at > at; if (sw.pos.y < 15) break;
                }
                all++; if (!ran || !over) bad.Add($"{arms} {turn:0.00} from {x}: {(ran ? "ran" : "never ran")}, {(over ? "over" : $"fell at x {sw.pos.x - X:0.0} z {sw.pos.z - 380:0}")}");
            }
            Ok(bad.Count == 0, "the wall over the gap holds everybody: arms still, pumping, flailing or reaching for it, and steering a bit wrong", bad.Count == 0 ? $"{all} of {all}" : $"{bad.Count} of {all}: {string.Join("; ", bad)}");
        }

        /// The main menu and what it remembers. Every launch is a new Game, with nothing left of the last one but what it saved.
        public static void Saves(Action<bool, string, string> Ok)
        {
            Resources.Root = System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../Assets/Duskline/Resources"); PlayerPrefs.DeleteAll();
            var cam = new GameObject("Camera").AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 4500f; Pictures.Cam = cam;
            Someone p = null; Game g = null;
            void Pick(string s) { g.menu.items.First(q => q.label == s).act(); p.Go(0.8f); }
            void Launch(bool desk = false) { p = new Someone(cam); p.i.headset = !desk; g = p.g; g.keep = true; g.Greet(); p.Go(1); }
            bool Front(string play) => g.Paused && g.menu.title == "Main menu" && G.Dist(g.player.pos + new Vector3(g.head.o.x, 0, g.head.o.z), g.city.lobby.pos) < 0.5f && g.lesson == null && g.menu.items.Count(q => q.main) == 1 && g.menu.items[0].label == play && new[] { "Tutorial", "Settings", "Routes", "Fights", "Quit" }.All(s => g.menu.items.Any(q => q.label == s));
            bool Home() => g.lesson == null && !g.Paused && G.Dist(g.player.pos, g.city.starts[0].pos) < 2;
            string Where() => $"menu \"{(g.Paused ? g.menu.title : "-")}\", main \"{g.menu.items[0].label}\", section {g.lesson?.at ?? -1}";

            foreach (bool desk in new[] { false, true })
            {
                string on = desk ? " (keyboard)" : ""; PlayerPrefs.DeleteAll();
                Launch(desk); bool front = Front("Play"); Pick("Settings"); bool set = g.menu.title == "Settings"; Pick("Back"); Ok(front && set && Front("Play"), "the game opens on the roof, and Settings comes back to it" + on, Where());
                void Key(bool down) { p.i.menu = desk && down; p.b = !desk && down; }
                bool stays = true; for (int k = 0; k < 3; k++) { Key(true); p.Go(0.1f); Key(false); p.Go(0.2f); stays &= Front("Play"); } Ok(stays, "the menu button cannot leave you there without a menu" + on, Where());
                // Point at the middle of the big button and press, the way a person does.
                Rect r = g.menu.items[0].at; Vector3 mid = g.city.board.pos + new Basis(G.Up, g.city.board.yaw) * new Vector3((r.x + r.width / 2 - 570) * g.menu.Unit, (450 - r.y - r.height / 2) * g.menu.Unit, 0);
                if (desk) { p.i.rayFrom = U.Pos(g.player.pos + g.head.o); p.i.rayDir = U.Pos(mid - g.player.pos - g.head.o).normalized; p.Go(0.1f); p.i.click = true; p.Go(0.1f); p.i.click = false; p.i.rayDir = Vector3.up; }
                else { var turn = new Basis(G.Up, g.yaw); p.aim[1] = U.Pos(new Basis(G.Up, -g.yaw) * (mid - g.player.pos - turn * U.Pos(p.hand[1]))).normalized; p.Go(0.1f); p.trigger[1] = true; p.Go(0.1f); p.trigger[1] = false; p.aim[1] = Vector3.forward; }
                p.Go(0.8f); bool comfort = g.menu.title == "Before you swing" && g.Paused; Pick("Start mission 1"); for (int k = 0; k < 3; k++) { g.OpenMenu(); p.Go(0.1f); Pick("Skip"); p.Go(0.5f); } int at = g.lesson.at;
                g.OpenMenu(); p.Go(0.1f); Pick("Main menu"); p.Go(0.5f); bool saved = Front("Continue"); Launch(desk); saved &= Front("Continue"); Pick("Continue"); Ok(comfort && at == 3 && saved && g.lesson != null && g.lesson.at == 3 && !g.Paused && G.Dist(g.player.pos, g.lesson.start.pos) < 1.5f, "stop half way, start the game again, and Continue takes you to the same section" + on, Where());
                g.OpenMenu(); p.Go(0.1f); Pick("Main menu"); p.Go(0.5f); Pick("Tutorial"); Pick("Fists and webs"); bool top = g.lesson != null && g.lesson.at == Lesson.Parts[1]; Launch(desk); Pick("Continue"); Ok(top && g.lesson?.at == 3, "trying a part further on does not change how far you were" + on, Where());
                while (!g.lesson.Over) g.lesson.Skip(); p.Go(0.1f); Launch(desk); bool done = Front("Play") && g.menu.items.First(q => q.label == "Tutorial").value == "done"; Pick("Play"); Ok(done && Home(), "finish it, start the game again, and Play goes to the city without the tutorial" + on, Where());
                Launch(desk); Pick("Tutorial"); Pick("Get moving"); bool again = g.lesson != null && g.lesson.at == 0 && !g.Paused; Launch(desk); Pick("Play"); Ok(again && Home(), "leave a replay half way and it does not come back by itself" + on, Where());
            }
            PlayerPrefs.DeleteAll(); Launch(); Pick("Play"); Pick("Skip to the city"); bool home = Home(); Launch(); Ok(home && Front("Play"), "skip the tutorial and you never have to play it", Where());
            PlayerPrefs.SetFloat("best raw " + Routes.All[1].id, 80f); PlayerPrefs.SetFloat("fight rumble", 50f); Pick("Settings"); Pick("Back"); string Value(string s) => g.menu.items.First(q => q.label == s).value; Ok(Value("Routes") == "1 of 3" && Value("Fights") == "1 of 5", "the menu counts what you have won", $"routes {Value("Routes")}, fights {Value("Fights")}");
            Pick("Routes"); Pick("First Light"); p.Go(0.5f); bool race = g.run != null && !g.Paused && G.Dist(g.player.pos, g.city.starts[1].pos) < 3; g.OpenMenu(); p.Go(0.1f); bool pause = g.menu.title == "Paused"; Pick("Main menu"); p.Go(0.5f); Pick("Fights"); Pick("Rooftop Rumble"); p.Go(0.6f); Ok(race && pause && g.bout != null && g.fight.On && g.run == null, "routes and fights start from the roof too", Where());
            PlayerPrefs.DeleteAll();
        }
    }
}
