using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Duskline;
using UnityEngine;

/// dotnet run -c Release [-- unit | routes | 0 1 2 | -v]
static class Program
{
    static int failed;
    static void Ok(bool cond, string name, string info = "") { Console.WriteLine($"{(cond ? "ok  " : "FAIL")}  {name}  {info}"); if (!cond) failed++; }
    static string F(FormattableString s) => FormattableString.Invariant(s);
    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    static readonly Vector3 Down = V(0, -1, 0);

    static (Swinger, Controls) Rig(SolidWorld w, bool assist = false)
    {
        var c = new Controls { assist = assist };
        foreach (HandInput h in c.hands) { h.pos = V(0, 1.2f, 0); h.tip = V(0, 1.2f, -0.1f); }
        return (new Swinger(w), c);
    }
    static SolidWorld Ceiling() { var w = new SolidWorld(); w.Add(V(-500, 200, -500), V(500, 210, 500)); return w; }
    static Pick At(Vector3 p, Vector3 n) => new Pick { ok = true, point = p, normal = n, key = -1 };

    static void Hang(Swinger sw, Controls c, float l, float deg)
    {
        float a = deg * Mathf.Deg2Rad;
        sw.Teleport(V(Mathf.Sin(a) * l, 200 - T.PAD - Mathf.Cos(a) * l - 1.2f, 0));
        Vector3 hand = sw.pos + c.hands[0].pos;
        c.hands[0].fire = true; sw.wasFire[0] = true;
        sw.lines[0].Fire(hand, V(0, 200, 0), Down);
        sw.lines[0].tip = sw.lines[0].target;
        sw.lines[0].Fly(1f / 240, hand);
    }
    static void Sim(Swinger sw, Controls c, float sec, float hz = 72, Action<float> each = null)
    {
        for (int i = 0; i < (int)Math.Round(sec * hz); i++) { sw.Step(1f / hz, c); each?.Invoke(i / hz); }
    }

    static void Unit()
    {
        var (sw, c) = Rig(Ceiling());
        Hang(sw, c, 40, 12);
        var cross = new List<float>(); float px = sw.pos.x;
        Sim(sw, c, 30, 72, t => { if (px > 0 && sw.pos.x <= 0) cross.Add(t); px = sw.pos.x; });
        float period = (cross[^1] - cross[0]) / (cross.Count - 1), theory = G.Tau * MathF.Sqrt(40 / T.GRAVITY) * (1 + MathF.Pow(12 * Mathf.Deg2Rad, 2) / 16);
        Ok(MathF.Abs(period / theory - 1) < .02f, "pendulum period matches theory", F($"{period:0.00} s vs {theory:0.00} s"));

        (sw, c) = Rig(Ceiling()); Hang(sw, c, 40, 70);
        float E() => .5f * sw.vel.sqrMagnitude + T.GRAVITY * (sw.pos.y - 158.8f);
        Sim(sw, c, .5f); float e0 = E(); Sim(sw, c, 6); float e1 = E();
        Ok(e1 / e0 > .85f && e1 / e0 <= 1, "raw swing loses only air drag", F($"keeps {100 * e1 / e0:0}% after 6 s"));

        var ends = new List<Vector3>();
        foreach (float hz in new[] { 72f, 90, 120 }) { (sw, c) = Rig(Ceiling()); Hang(sw, c, 40, 60); Sim(sw, c, 5, hz); ends.Add(sw.pos); }
        Ok(G.Dist(ends[0], ends[1]) < .6f && G.Dist(ends[0], ends[2]) < .6f, "same swing at 72, 90 and 120 Hz", F($"drift {G.Dist(ends[0], ends[2]):0.00} m"));

        var tops = new List<float>();
        foreach (bool reel in new[] { false, true })
        {
            (sw, c) = Rig(Ceiling()); Hang(sw, c, 45, 60); float best = 0;
            Sim(sw, c, 4, 72, _ => { c.hands[0].reel = reel && MathF.Abs(sw.pos.x) < 20 && sw.lines[0].length > 30; best = MathF.Max(best, sw.vel.magnitude); });
            tops.Add(best);
        }
        Ok(tops[1] > tops[0] * 1.12f, "reeling through the bottom adds speed", F($"{tops[0]:0.0} -> {tops[1]:0.0} m/s"));

        var rises = new List<float>();
        foreach (float v in new[] { .9f, 4f })
        {
            (sw, c) = Rig(Ceiling()); Hang(sw, c, 30, 0); Sim(sw, c, 1); float y = sw.pos.y;
            c.hands[0].vel = V(0, -v, 0);
            for (int k = 0; k < (int)MathF.Round(.5f / v * 72); k++) { sw.Step(1f / 72, c); c.hands[0].pos.y -= v / 72; c.hands[0].tip.y -= v / 72; }
            c.hands[0].vel = Vector3.zero; Sim(sw, c, .4f); rises.Add(sw.pos.y - y);
        }
        Ok(rises[0] > .35f && rises[0] < .7f && rises[1] > rises[0] * 1.8f, "arm pull lifts 1:1, a yank lifts more", F($"{rises[0]:0.00} m, {rises[1]:0.00} m"));

        (sw, c) = Rig(Ceiling(), true); sw.Teleport(V(18, 172, 0)); sw.vel = V(-14, -30, 0);
        c.hands[0].target = At(V(0, 200, 0), Down); c.hands[0].fire = true;
        float v0 = sw.vel.magnitude, peak = 0;
        Sim(sw, c, 1.2f, 72, _ => peak = MathF.Max(peak, sw.accel.magnitude));
        Ok(peak < 100 && sw.vel.magnitude > v0 * .6f, "catching a 33 m/s fall is firm, never a jerk", F($"peak {peak:0} m/s2, kept {100 * sw.vel.magnitude / v0:0}%"));

        var w = new SolidWorld(); w.Add(V(-10, 0, -10), V(10, 100, 10));
        (sw, c) = Rig(w); sw.Teleport(V(14, 40, 14));
        c.hands[0].target = At(V(10, 60, 0), V(1, 0, 0)); c.hands[0].fire = true; Sim(sw, c, .3f);
        SwingLine l = sw.lines[0]; sw.pos = V(-2, 40, 16); l.length = 40; l.Wrap(sw.pos + c.hands[0].pos);
        Ok(l.pivots.Count >= 2 && G.Flat(l.pivots[1] - V(10, 0, 10)) < .2f, "line bends round a corner", string.Join(" ", l.pivots));
        sw.pos = V(24, 40, 6); l.Wrap(sw.pos + c.hands[0].pos); l.Wrap(sw.pos + c.hands[0].pos);
        Ok(l.pivots.Count == 1 && l.fixedLen == 0, "and straightens again");

        w = new SolidWorld(); w.Add(V(-500, -5, -500), V(500, 0, 500)); w.Add(V(-500, 60, -2), V(500, 62, 2));
        (sw, c) = Rig(w, true); sw.Teleport(V(0, 40, 40)); sw.vel = V(0, -5, -12);
        c.hands[0].target = At(V(0, 60, 0), Down); c.hands[0].fire = true; float low = 99;
        Sim(sw, c, 4, 72, _ => low = MathF.Min(low, sw.pos.y));
        Ok(low > 1, "ground guard keeps the swing off the street", F($"lowest {low:0.0} m"));

        w = new SolidWorld(); w.Add(V(-10, 0, -10), V(10, 100, 0));
        (sw, c) = Rig(w); sw.Teleport(V(0, 50, .5f)); c.hands[0].pos = V(-.2f, 1.7f, -.45f); c.hands[0].tip = V(-.2f, 1.8f, -.45f); c.hands[0].reel = true;
        sw.Step(1f / 72, c); float y1 = sw.pos.y;
        for (int k = 0; k < 36; k++) { c.hands[0].pos.y -= .5f / 36; sw.Step(1f / 72, c); }
        Sim(sw, c, .2f);
        Ok(MathF.Abs(sw.pos.y - y1 - .5f) < .05f, "climbing moves you exactly as far as your arm", F($"{sw.pos.y - y1:0.00} m"));
    }

    static void Step(City city, Swinger sw, Controls c, float dt = 1f / 72) { city.world.movers.Step(dt, sw.pos); sw.Step(dt, c); }

    /// Everything you can touch.
    static void Contact(City city)
    {
        Movers m = city.world.movers;
        // Stand in the road: the car in this lane has to stop, and the ones behind it queue.
        Movers.Lane lane = m.lanes.First(q => q.axis == 0 && q.dir > 0 && q.cars.Count > 5);
        var (sw, c) = Rig(city.world, true);
        int car = lane.cars[2];
        sw.Teleport(V(lane.off, 0.02f, m.Along(car) + 60)); bool hit = false, honk = false; float near = 99;
        for (int i = 0; i < 72 * 14; i++)
        {
            Step(city, sw, c); honk |= m.honked;
            hit |= sw.events.Any(e => e.type == Did.Bump); sw.events.Clear();
            near = MathF.Min(near, MathF.Abs(m.Origin(car).z - sw.pos.z) - 2.3f);
        }
        Ok(!hit && honk && m.pace[car] < .5f && near > 1, "traffic brakes for you and honks", F($"stopped {near:0.0} m away"));
        float gap = 99;
        for (int n = 0; n < lane.cars.Count; n++)
        {
            int a = lane.cars[n], b = lane.cars[(n + 1) % lane.cars.Count];
            gap = MathF.Min(gap, G.PosMod(m.Along(a) - m.Along(b), lane.length) - Movers.Half[(int)m.kind[a]] - Movers.Half[(int)m.kind[b]]);
        }
        Ok(gap > .8f, "the queue behind it never overlaps", F($"closest {gap:0.0} m"));
        sw.Teleport(V(0, 100, 700)); for (int i = 0; i < 72 * 60; i++) Step(city, sw, c);
        Ok(!lane.busy, "and the lane catches up with its schedule again");

        // Land on a roof of a moving car and ride it.
        car = Enumerable.Range(0, m.kind.Count).First(i => m.kind[i] == Movers.Kind.Bus && MathF.Abs(m.Along(i)) < 300);
        Step(city, sw, c); sw.Teleport(m.Origin(car) + V(0, 3.4f, 0)); sw.vel = m.Velocity(car);
        Vector3 start = sw.pos; for (int i = 0; i < 72 * 2; i++) Step(city, sw, c);
        Vector3 off = sw.pos - m.Origin(car);
        Ok(sw.grounded && MathF.Abs(off.y - 3.12f) < .1f && G.Flat(off) < 2 && G.Dist(start, sw.pos) > 15, "standing on a bus carries you along", F($"{G.Dist(start, sw.pos):0} m in 2 s, offset {off}, grounded {sw.grounded}"));

        // Side-on hit throws you, it never lets you through.
        car = lane.cars[4]; sw.Teleport(V(lane.off, .02f, m.Along(car) + 5.2f)); sw.events.Clear();
        float bump = 0; for (int i = 0; i < 40; i++) { Step(city, sw, c); foreach (Deed e in sw.events) if (e.type == Did.Bump) bump = MathF.Max(bump, e.speed); sw.events.Clear(); }
        Ok(bump > 3, "a car that cannot stop in time knocks you over the bonnet", F($"hit at {bump:0} m/s, thrown at {sw.vel.magnitude:0} m/s"));

        // Line onto a train.
        Movers.Rail r = m.rail; int guard = 0;
        sw.Teleport(V(0, 200, 0)); while (MathF.Abs(r.v[0]) < 19 && guard++ < 72 * 200) Step(city, sw, c);
        Vector3 at = r.Origin(1, 0); sw.Teleport(at + V(-4, 8, 0)); sw.vel = V(0, 0, r.v[0]);
        Pick p = SwingLine.Find(city.world, sw.pos + c.hands[0].pos, G.Norm(at + V(0, 16.2f, 0) - sw.pos - c.hands[0].pos), true, true);
        c.hands[0].target = p; c.hands[0].fire = true;
        for (int i = 0; i < 72; i++) Step(city, sw, c);
        bool on = sw.lines[0].state == LineState.Attached && sw.lines[0].key >= Movers.TRAIN;
        Ok(p.ok && p.key >= Movers.TRAIN && on && sw.vel.magnitude > 10, "a line fired at a moving train sticks and tows you", F($"{sw.vel.magnitude:0} m/s"));
        c.hands[0].fire = false; Step(city, sw, c);

        // Grab the train's side.
        at = r.Origin(1, 0); sw.Teleport(at + V(-2.1f, 13.2f, 1)); sw.vel = V(0, 0, r.v[0]); c.hands[1].pos = V(.45f, 1.5f, 0); c.hands[1].tip = V(.5f, 1.6f, 0); c.hands[1].reel = true;
        for (int i = 0; i < 36; i++) Step(city, sw, c);
        off = sw.pos - r.Origin(1, 0);
        Ok(sw.grabbing[1] && MathF.Abs(off.z - 1) < .6f, "hands hold on to a moving train", F($"slipped {MathF.Abs(off.z - 1):0.00} m"));
        c.hands[1].reel = false; Step(city, sw, c);

        // Catch a wall at speed: skid, never a jerk.
        var w = new SolidWorld(); w.Add(V(-10, 0, -200), V(0, 200, 200));
        (sw, c) = Rig(w, true); sw.Teleport(V(.6f, 100, 0)); sw.vel = V(-2, -6, -24); c.hands[0].pos = V(-.5f, 1.5f, -.1f); c.hands[0].tip = V(-.55f, 1.6f, -.1f); c.hands[0].reel = true;
        float peak = 0; Sim(sw, c, 1.5f, 72, _ => peak = MathF.Max(peak, sw.accel.magnitude));
        Ok(sw.grabbing[0] && sw.vel.magnitude < .1f && peak < 330 && sw.pos.z < -4, "catching a wall at 25 m/s skids to a stop", F($"{-sw.pos.z:0.0} m, peak {peak:0} m/s2"));

        // Hands stop at walls, slaps shove.
        (sw, c) = Rig(w, true); w.Add(V(-20, 99, -20), V(20, 100, 20)); sw.Teleport(V(.7f, 100, 0)); Sim(sw, c, .3f);
        c.hands[0].pos = V(-1.0f, 1.3f, 0); c.hands[0].tip = V(-1.1f, 1.3f, 0); Sim(sw, c, .2f);
        Ok(sw.handAt[0].x > .1f && sw.handN[0].x > .9f, "a hand pushed into a wall stops at its surface", F($"fingertips {sw.handAt[0].x - .1f - T.TIP:0.000} m off it"));
        c.hands[0].vel = V(-4, 0, 0); sw.Step(1f / 72, c);
        Ok(sw.vel.x > 5, "slap it hard and it throws you back", F($"{sw.vel.x:0.0} m/s"));

        // Vaults.
        foreach (var (what, lo, hi) in new[] { ("a railing", V(-5, 0, -4.05f), V(5, 1.05f, -4)), ("a car", V(-.92f, 0, -8.6f), V(.92f, .9f, -4)), ("a chest-high wall", V(-5, 0, -4.3f), V(5, 1.45f, -4)) })
        {
            w = new SolidWorld(); w.Add(V(-50, -5, -50), V(50, 0, 50)); w.Add(lo, hi, true);
            (sw, c) = Rig(w, true); sw.Teleport(V(0, 0, 0)); c.move = V(0, 0, -1); bool did = false;
            Sim(sw, c, 2.2f, 72, _ => did |= sw.events.Any(e => e.type == Did.Vault));
            Ok(did && sw.pos.z < hi.z - (hi.z - lo.z) - .5f && G.IsFinite(sw.pos), "running vaults " + what, F($"z {sw.pos.z:0.0}, {G.Flat(sw.vel):0.0} m/s"));
        }
        w = new SolidWorld(); w.Add(V(-50, -5, -50), V(50, 0, 50)); w.Add(V(-5, 0, -9), V(5, 3, -4));
        (sw, c) = Rig(w, true); sw.Teleport(V(0, 0, 0)); c.move = V(0, 0, -1); Sim(sw, c, 2);
        Ok(sw.pos.y < .1f && sw.pos.z > -4, "but not a 3 m wall");
        w = new SolidWorld(); w.Add(V(-50, 0, -50), V(50, 30, 0));
        (sw, c) = Rig(w, true); sw.Teleport(V(0, 28.95f, 1.2f)); sw.vel = V(0, 1, -14); c.move = Vector3.zero; Sim(sw, c, .8f);
        Ok(sw.pos.z < -4 && sw.pos.y >= 29.9f, "clipping a roof edge in flight carries you over it", F($"{G.Flat(sw.vel):0} m/s left"));
        (sw, c) = Rig(w, true); sw.Teleport(V(0, 28.3f, .45f)); c.hands[0].pos = V(-.2f, 1.75f, -.35f); c.hands[0].tip = V(-.2f, 1.85f, -.35f); c.hands[0].reel = true; Sim(sw, c, .3f);
        for (int k = 0; k < 40; k++) { c.hands[0].vel = V(0, -2.2f, 0); c.hands[0].pos.y -= 2.2f / 72; c.hands[0].tip.y -= 2.2f / 72; sw.Step(1f / 72, c); }
        c.hands[0].vel = Vector3.zero; Sim(sw, c, .8f);
        Ok(sw.pos.y > 29.9f && sw.pos.z < 0, "pulling up on a ledge puts you on top", F($"{sw.pos}"));

        // Walk out of the flat, over the railing.
        (sw, c) = Rig(city.world, true); sw.Teleport(city.starts[0].pos); c.move = V(-1, 0, 0);
        for (int i = 0; i < 72 * 6 && sw.pos.y > 40; i++) { Step(city, sw, c); if (sw.pos.x < 14.5f) c.move = V(-.7f, 0, -.7f); }
        Ok(sw.pos.x < 13 && sw.pos.y < 44, "you can run from bed to balcony and out over the city", F($"{sw.pos}"));

        // Home does not leak: nobody falls out of the bedroom floor.
        (sw, c) = Rig(city.world, true); sw.Teleport(city.starts[0].pos); Vector3 was = sw.pos; for (int i = 0; i < 72 * 3; i++) Step(city, sw, c);
        Ok(sw.grounded && G.Dist(was, sw.pos) < .1f, "the apartment floor holds");
    }

    static void Fuzz(City city)
    {
        var rnd = new City.Rng(99); float worst = 0; string bad = "";
        float R() => (float)rnd.Next();
        for (int game = 0; game < 8; game++)
        {
            var sw = new Swinger(city.world); var c = new Controls(); sw.Teleport(game < 4 ? city.starts[game].pos : V(-176 + (R() - .5f) * 20, 18, R() * 300 - 150));
            for (int f = 0; f < 72 * 12; f++)
            {
                if (R() < .05f) c.move = G.Norm(V(R() - .5f, 0, R() - .5f));
                foreach (HandInput h in c.hands)
                {
                    if (R() < .04f) { h.fire = !h.fire; h.target = SwingLine.Find(city.world, sw.pos + h.pos, G.Norm(V(R() - .5f, R() * .9f - .2f, R() - .5f)), true, true); }
                    if (R() < .05f) h.reel = !h.reel;
                    h.vel = V(R() - .5f, R() - .5f, R() - .5f) * (R() < .05f ? 8f : .5f);
                }
                c.jump = R() < .05f;
                bool over = sw.vaulting > 0;
                Step(city, sw, c);
                bool hit = over || sw.events.Any(e => e.type != Did.Boost); sw.events.Clear();
                if (!hit && !sw.grounded && !sw.Holding && sw.vaulting <= 0) worst = MathF.Max(worst, sw.accel.magnitude);
                if (!G.IsFinite(sw.pos) || !G.IsFinite(sw.vel)) bad = "not finite";
                else if (city.world.Contains(sw.pos + V(0, 1, 0))) bad = $"inside a wall at {sw.pos}";
                else if (sw.vel.magnitude > 110) bad = F($"speed {sw.vel.magnitude:0}");
            }
        }
        Ok(bad == "" && worst < 260, "96 s of button mashing in the real city", bad != "" ? bad : F($"worst free-flight accel {worst:0} m/s2"));
    }

    static void Fly(City city, int idx, bool verbose)
    {
        Route route = Routes.All[idx];
        var sw = new Swinger(city.world); var c = new Controls(); var bot = new Bot(city.world); var run = new Run(route);
        Vector3 pad = city.starts[route.start].pos; sw.Teleport(pad);
        Vector3 prev = sw.pos + V(0, 1.2f, 0); float top = 0, t = 0; int bumps = 0, frames = 0; double ms = 0, slow = 0; var clock = new Stopwatch();
        while (t < 120 && !run.done)
        {
            run.Gate(0, out Vector3 g); bool more = run.Gate(1, out Vector3 after);
            bot.Drive(1f / 72, sw, c, g, more, after);
            clock.Restart(); Step(city, sw, c); double d = clock.Elapsed.TotalMilliseconds; ms += d; frames++; if (frames > 72) slow = Math.Max(slow, d);
            Vector3 now = sw.pos + V(0, 1.2f, 0); RunEvent ev = run.Update(1f / 72, prev, now, pad); prev = now; t += 1f / 72;
            if (verbose && ev != RunEvent.None) Console.WriteLine(F($"    {run.next} {run.time:0.0} s {sw.vel.magnitude:0} m/s"));
            top = MathF.Max(top, sw.vel.magnitude); bumps += sw.events.Count(e => e.type == Did.Bump); sw.events.Clear();
        }
        Ok(run.done, "autopilot flies " + route.name, F($"{run.time:0.00} s, top {top * 3.6f:0} km/h, {bumps} bumps, physics {ms / frames:0.000} ms/frame avg, {slow:0.00} worst"));
    }

    static int Main(string[] what)
    {
        if (what.Length > 0 && what[0] == "pic") { DusklineChecks.Pictures.Run(what.Skip(1).ToArray()); return 0; }
        var city = new City();
        Console.WriteLine($"solids {city.world.lo.Count}  parts {city.parts.Count}  cars {city.world.movers.kind.Count}");
        bool all = what.Length == 0 || what[0] == "-v";
        if (all || what.Contains("unit")) { Unit(); Contact(city); Fuzz(city); }
        for (int i = 0; i < 3; i++) if (all || what.Contains("routes") || what.Contains(i.ToString())) Fly(city, i, what.Contains("-v"));
        Console.WriteLine($"failed: {failed}");
        return failed > 0 ? 1 : 0;
    }
}
