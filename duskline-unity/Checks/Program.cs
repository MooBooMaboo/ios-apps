using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Duskline;
using UnityEngine;

/// dotnet run -c Release [-- unit | moves | vr | fight | routes | 0 1 2 | -v]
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
        Zips();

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

    /// Pull one arm straight away from its anchor at v m/s for so many metres; the hand comes to rest where it stops.
    static int Yank(Swinger sw, Controls c, float v, float far, float hz = 72)
    {
        HandInput h = c.hands[0]; Vector3 way = G.Norm(sw.pos + h.pos - sw.lines[0].Pivot); int zips = 0;
        for (float done = 0; done < far; done += v / hz) { h.vel = way * v; h.pos += way * (v / hz); h.tip += way * (v / hz); sw.Step(1f / hz, c); zips += sw.events.Count(e => e.type == Did.Zip); sw.events.Clear(); }
        h.vel = Vector3.zero; return zips;
    }

    static void Zips()
    {
        // A street 24 m wide between two walls, and a line to the wall on the right, 45 m ahead.
        SolidWorld Street() { var s = new SolidWorld(); s.Add(V(-500, -5, -500), V(500, 0, 500)); s.Add(V(12, 0, -500), V(40, 90, 500)); s.Add(V(-40, 0, -500), V(-12, 90, 500)); return s; }
        (Swinger, Controls) Shot(Vector3 from, Vector3 v, float hz = 72, Pick? to = null, SolidWorld s = null)
        {
            var (a, b) = Rig(s ?? Street(), true); a.Teleport(from); a.vel = v; Sim(a, b, .1f, hz);
            b.hands[0].target = to ?? At(V(12, 45, from.z - 45), V(-1, 0, 0)); b.hands[0].fire = true; Sim(a, b, .25f, hz); a.events.Clear(); return (a, b);
        }
        var gain = new List<float>(); var count = new List<int>();
        foreach (float v in new[] { 0f, 4f, 6f })
        {
            var (a, b) = Shot(V(0, 20, 0), V(0, 0, -10)); float peak = 0;
            count.Add(v > 0 ? Yank(a, b, v, .5f) : 0); Sim(a, b, .4f, 72, _ => peak = MathF.Max(peak, a.accel.magnitude)); gain.Add(-a.vel.z);
            if (v == 6f) Ok(peak < 100, "a web zip never pulls harder than a catch", F($"peak {peak:0} m/s2"));
        }
        Ok(count[1] == 0 && count[2] == 1 && gain[2] > gain[1] + 8, "a really hard yank zips you forward, an ordinary one does not", F($"no yank {gain[0]:0} m/s, 4 m/s yank {gain[1]:0}, 6 m/s yank {gain[2]:0}"));

        var ends = new List<Vector3>();
        foreach (float hz in new[] { 72f, 90, 120 }) { var (a, b) = Shot(V(0, 20, 0), V(0, 0, -10), hz); Yank(a, b, 6, .5f, hz); Sim(a, b, 1, hz); ends.Add(a.pos); }
        Ok(G.Dist(ends[0], ends[1]) < 1.2f && G.Dist(ends[0], ends[2]) < 1.2f, "same zip at 72, 90 and 120 Hz", F($"drift {MathF.Max(G.Dist(ends[0], ends[1]), G.Dist(ends[0], ends[2])):0.00} m"));

        var (sw, c) = Shot(V(0, .01f, 0), Vector3.zero); bool stood = sw.grounded; Yank(sw, c, 6, .5f); Sim(sw, c, .5f);
        Ok(stood && !sw.grounded && sw.vel.z < -8 && sw.pos.y > 2, "it takes you off your feet from standing", F($"{-sw.vel.z:0} m/s forward, {sw.pos.y:0.0} m up"));

        (sw, c) = Shot(V(0, 20, 0), V(0, 0, -10)); float hit = 0; Yank(sw, c, 6, .5f); sw.events.Clear();
        Sim(sw, c, 3, 72, _ => { foreach (Deed e in sw.events) if (e.type == Did.Bump) hit = MathF.Max(hit, e.speed); sw.events.Clear(); });
        Ok(hit < 6, "zipping down a street does not slam you into the wall it hangs from", F($"hardest bump {hit:0.0} m/s"));

        // Straight at a wall: hardly worse than just swinging into it.
        var face = new SolidWorld(); face.Add(V(-50, -5, -80), V(50, 90, -15)); var hits = new List<float>();
        foreach (bool zip in new[] { false, true })
        {
            (sw, c) = Shot(V(0, 20, 0), Vector3.zero, 72, At(V(0, 24, -15), V(0, 0, 1)), face); if (zip) Yank(sw, c, 6, .5f); hit = 0; sw.events.Clear();
            Sim(sw, c, 3, 72, _ => { foreach (Deed e in sw.events) if (e.type == Did.Bump) hit = MathF.Max(hit, e.speed); sw.events.Clear(); }); hits.Add(hit);
        }
        Ok(hits[0] > 5 && hits[1] < hits[0] + 3, "zipping straight at a near wall is held back", F($"arrives at {hits[1]:0.0} m/s, a plain swing at {hits[0]:0.0}"));

        // One lost frame of tracking is not a yank.
        (sw, c) = Shot(V(0, 20, 0), V(0, 0, -10)); Vector3 out_ = G.Norm(sw.pos + c.hands[0].pos - sw.lines[0].Pivot);
        c.hands[0].vel = out_ * 9.1f; sw.Step(1f / 72, c); c.hands[0].vel = out_ * 3.2f; sw.Step(1f / 72, c); c.hands[0].vel = Vector3.zero; sw.Step(1f / 72, c);
        Ok(!sw.events.Any(e => e.type == Did.Zip), "a tracking glitch does not zip");
    }

    /// Does any stretch of this line cut through a building?
    static bool Cuts(SolidWorld w, IList<Vector3> p)
    {
        for (int k = 1; k < p.Count; k++) { Vector3 d = p[k] - p[k - 1]; float l = d.magnitude; if (l > .3f && w.Raycast(p[k - 1] + d / l * .1f, d / l, l - .22f)) return true; }
        return false;
    }

    /// Lines that go round buildings, and webs that stay behind.
    static void Webs(City city)
    {
        var w = new SolidWorld(); w.Add(V(-10, 0, -10), V(10, 100, 10));
        var (sw, c) = Rig(w); sw.Teleport(V(16, 40, 0)); c.hands[0].target = At(V(10, 45, 0), V(1, 0, 0)); c.hands[0].fire = true; Sim(sw, c, .2f);
        SwingLine l = sw.lines[0]; int most = 0; bool cut = false, held = true;
        void Walk(float from, float to) { int n = (int)(MathF.Abs(to - from) * 60); for (int i = 0; i <= n; i++) { float a = from + (to - from) * i / n; Vector3 h = V(MathF.Cos(a) * 17, 41, MathF.Sin(a) * 17); held &= l.Wrap(h); most = Math.Max(most, l.pivots.Count); if (i % 5 == 0) cut |= Cuts(w, l.pivots.Append(h).ToList()); } }
        l.length = 500; Walk(0, 5 * G.Tau); int wound = l.pivots.Count;
        Ok(held && !cut && wound >= 20, "a line winds five times round a tower without cutting through it", $"{wound - 1} corners");
        Walk(5 * G.Tau, 0); Ok(held && l.pivots.Count == 1 && MathF.Abs(l.fixedLen) < .01f, "and comes off again the same way");

        // The real thing: out along the streets round real blocks, twice each.
        int loops = 0, bad = 0; w = city.world;
        for (int bx = -4; bx < 4; bx++)
            for (int bz = -3; bz < 3; bz++)
            {
                float x0 = bx * City.PITCH_X, z0 = bz * City.PITCH_Z, x1 = x0 + City.PITCH_X, z1 = z0 + City.PITCH_Z, y = 24;
                var from = V((x0 + x1) / 2, y, z0); if (!w.Raycast(from, V(0, 0, 1), 60) || w.hitT < 1) continue;
                (sw, c) = Rig(w); l = sw.lines[0]; l.Fire(from, from + V(0, 0, w.hitT), V(0, 0, -1)); l.tip = l.target; l.Fly(.01f, from); l.length = 2000; bool ok = true;
                Vector3[] ring = { from, V(x1, y, z0), V(x1, y, z1), V(x0, y, z1), V(x0, y, z0) }; Vector3 at = from;
                for (int leg = 1; leg <= 10 && ok; leg++) { Vector3 to = ring[(leg - 1) % 5 == 4 ? 0 : (leg - 1) % 5 + 1]; int n = (int)(G.Dist(at, to) / .4f) + 1; for (int i = 1; i <= n && ok; i++) { Vector3 h = G.Lerp(at, to, i / (float)n); if (w.Contains(h)) break; ok = l.Wrap(h) && !(i % 4 == 0 && Cuts(w, l.pivots)); } at = to; }
                loops++; if (!ok) bad++;
            }
        Ok(loops > 20 && bad == 0, "and twice round every real block in the middle of the city", $"{loops - bad} of {loops}");

        // A street 24 m wide between two walls.
        SolidWorld Street() { var s = new SolidWorld(); s.Add(V(-500, -5, -500), V(500, 0, 500)); s.Add(V(12, 0, -500), V(40, 90, 500)); s.Add(V(-40, 0, -500), V(-12, 90, 500)); return s; }
        void Fire(int i, Vector3 p, Vector3 n) { c.hands[i].target = At(p, n); c.hands[i].fire = true; }
        w = Street(); (sw, c) = Rig(w, true); sw.Teleport(V(0, 40, 0)); sw.vel = V(0, 8, 0); Fire(0, V(12, 50, 0), V(-1, 0, 0)); Fire(1, V(-12, 40, 0), V(1, 0, 0)); Sim(sw, c, .15f);
        c.leave = true; Sim(sw, c, .05f); c.leave = false; bool idle = sw.lines[0].state == LineState.Idle && sw.lines[1].state == LineState.Idle;
        Ok(idle && w.webs.all.Count == 1 && w.webs.all[0].at.Length == 2, "two lines tie into one web across the street", w.webs.all.Count == 0 ? "" : F($"{G.Dist(w.webs.all[0].at[0], w.webs.all[0].at[^1]):0} m"));
        c.hands[0].fire = c.hands[1].fire = false; Sim(sw, c, .05f);

        // One hand slides down it, two hands hold.
        Vector3 web = V(6, 47.5f, 0); (sw, c) = Rig(w, true); sw.Teleport(web - V(0, 2, .2f)); c.hands[0].pos = c.hands[1].pos = V(0, 2, 0); c.hands[1].pos.x = -.4f; c.hands[0].reel = true;
        Sim(sw, c, .1f); bool caught = sw.grabbing[0]; float top = 0; Sim(sw, c, 5, 72, _ => top = MathF.Max(top, sw.vel.magnitude));
        Ok(caught && sw.grabbing[0] && top > 4 && sw.pos.x < -8 && sw.vel.magnitude < 1, "hang from a web with one hand and it carries you down to the far wall", F($"top {top:0.0} m/s, stops {12 + sw.pos.x:0.0} m from the wall"));
        (sw, c) = Rig(w, true); sw.Teleport(web - V(0, 2, .2f)); c.hands[0].pos = V(0, 2, 0); c.hands[1].pos = V(-.4f, 1.85f, 0); c.hands[0].reel = c.hands[1].reel = true; Sim(sw, c, 2);
        Ok(sw.grabbing[0] && sw.grabbing[1] && MathF.Abs(sw.pos.x - web.x) < .6f, "with both hands you stay where you are", F($"moved {MathF.Abs(sw.pos.x - web.x):0.00} m"));

        // One line: tie it to the ground you stand on, or to where the other hand points; never through a building.
        w = Street(); (sw, c) = Rig(w, true); sw.Teleport(V(0, .01f, 0)); Fire(0, V(12, 50, -20), V(-1, 0, 0)); Sim(sw, c, .4f); c.leave = true; Sim(sw, c, .05f);
        Ok(w.webs.all.Count == 1 && w.webs.all[0].at[^1].y < .2f, "one line ties down at your feet"); c.leave = false; c.hands[0].fire = false; Sim(sw, c, .1f);
        w.Add(V(-6, 0, -30), V(6, 60, -20)); w.webs.Clear(0); sw.Teleport(V(0, 40, 0)); Fire(0, V(12, 50, -25), V(-1, 0, 0)); Sim(sw, c, .1f); sw.pos = V(8, 40, -10); c.hands[1].target = At(V(-12, 45, -25), V(1, 0, 0)); c.leave = true; sw.Step(1f / 72, c);
        Ok(w.webs.all.Count == 1 && w.webs.all[0].at.Length > 2 && !Cuts(w, w.webs.all[0].at), "a web to the far wall goes round the tower in between", $"{w.webs.all.FirstOrDefault()?.at.Length - 2} corners");
        for (int i = 0; i < 20; i++) w.webs.Tie(new List<Vector3> { V(11.9f, 20 + i, 50) }, new List<Vector3> { V(-11.9f, 20 + i, 50) }, G.Right, G.Right);
        Ok(w.webs.all.Count == T.WEBS, "the oldest web goes when there are too many", $"{w.webs.all.Count} stay");
    }

    /// Throw, slingshot, dive, glide, wall run.
    static void Moves()
    {
        // Swing past the bottom, throw the arm forward for a tenth of a second, let go.
        float Thrown(float arm, float hz, out int zips)
        {
            var (a, b) = Rig(Ceiling(), true); Hang(a, b, 40, -65); int z = 0; HandInput h = b.hands[0];
            for (int i = 0; i < 6 * hz && !(a.pos.x > 16 && a.vel.x > 0); i++) a.Step(1 / hz, b);
            a.events.Clear(); Vector3 way = G.Norm(a.vel);
            for (float t = 0; t < .1f; t += 1 / hz) { h.vel = way * arm; h.pos += h.vel / hz; h.tip += h.vel / hz; a.Step(1 / hz, b); }
            h.fire = false; for (float t = 0; t < .2f; t += 1 / hz) a.Step(1 / hz, b);
            foreach (Deed e in a.events) if (e.type == Did.Zip) z++;
            zips = z; return a.vel.magnitude;
        }
        float still = Thrown(0, 72, out _), slow = Thrown(1, 72, out _), hard = Thrown(5, 72, out int zip), fast = Thrown(5, 120, out _);
        Ok(zip == 0 && slow < still * 1.04f && hard > still * 1.1f && hard < still * 1.24f && MathF.Abs(fast - hard) < 1, "throwing your arm forward as you let go adds speed, and never zips you back", F($"{still:0.0} m/s, thrown {hard:0.0}, at 120 Hz {fast:0.0}, {zip} zips"));

        // Slingshot down a street.
        SolidWorld Street() { var s = new SolidWorld(); s.Add(V(-500, -5, -500), V(500, 0, 500)); s.Add(V(12, 0, -500), V(40, 90, 500)); s.Add(V(-40, 0, -500), V(-12, 90, 500)); return s; }
        (float, float, float) Shot(float back, float late, float hz)
        {
            var (a, b) = Rig(Street(), true); a.Teleport(V(0, .01f, 0)); Sim(a, b, .1f, hz);
            b.hands[0].pos = V(-.3f, 1.3f, -.4f); b.hands[1].pos = V(.3f, 1.3f, -.4f);
            for (int i = 0; i < 2; i++) { b.hands[i].target = At(V(i == 0 ? -12 : 12, 14, -30), V(i == 0 ? 1 : -1, 0, 0)); b.hands[i].fire = true; }
            Sim(a, b, .4f, hz); float moved = a.pos.z, peak = 0;
            for (float t = 0; t < back; t += 1 / hz) { foreach (HandInput h in b.hands) { h.vel = V(0, 0, 1); h.pos.z += 1 / hz; h.tip.z += 1 / hz; } b.head.z += 1 / hz; a.Step(1 / hz, b); }
            foreach (HandInput h in b.hands) h.vel = Vector3.zero; moved = a.pos.z - moved;
            b.hands[0].fire = false; Sim(a, b, late, hz); b.hands[1].fire = false; Sim(a, b, .5f, hz, _ => peak = MathF.Max(peak, a.accel.magnitude)); return (-a.vel.z, peak, MathF.Abs(moved));
        }
        var (s1, p1, m1) = Shot(1.2f, .05f, 72); var (s2, p2, _) = Shot(2.8f, .1f, 72); var (s3, _, _) = Shot(1.2f, .4f, 72); var (s4, _, _) = Shot(1.2f, .05f, 120);
        Ok(s1 > 8 && s2 > s1 * 1.6f && MathF.Max(p1, p2) < 110 && m1 < .3f && MathF.Abs(s4 - s1) < 1, "step back on two lines and let go: a slingshot, harder the further you step", F($"1.2 m gives {s1:0.0} m/s, 2.8 m {s2:0.0}, at 120 Hz {s4:0.0}, peak {MathF.Max(p1, p2):0} m/s2, dragged {m1:0.00} m"));
        Ok(s3 < s1 * .6f, "letting go one hand at a time is not a slingshot", F($"{s3:0.0} m/s"));

        // Arms in the air.
        float Fall(float dive, float glide, float bank, out Vector3 v, float hz = 72) { var (a, b) = Rig(new SolidWorld(), true); a.Teleport(V(0, 900, 0)); a.vel = V(0, 0, -12); b.dive = dive; b.glide = glide; b.bank = bank; Sim(a, b, 3, hz); v = a.vel; return 900 - a.pos.y; }
        float plain = Fall(0, 0, 0, out _), dived = Fall(1, 0, 0, out _), glided = Fall(0, 1, 0, out Vector3 gv), g120 = Fall(0, 1, 0, out _, 120); Fall(0, 1, 1, out Vector3 right);
        Ok(dived > plain * 1.3f && glided < plain * .65f && gv.y > -12 && gv.z < -14 && right.x > 8 && MathF.Abs(g120 - glided) < 1.5f, "arms in: dive. arms out: sink slowly, carry forward, lean to turn", F($"3 s of falling: {plain:0} m, dive {dived:0} m, glide {glided:0} m at {G.Flat(gv):0} m/s, sinking {-gv.y:0}"));
        string arms = "";
        void Pose(string name, Vector3 l, Vector3 r, bool wantDive, bool wantGlide) { foreach (float stand in new[] { 1.4f, 1.65f, 1.9f }) { float k = stand / 1.65f; Arms.InAir(V(0, stand, 0), l * k, r * k, stand, out float d, out float g, out _); if (d > .5f != wantDive || g > .5f != wantGlide || (!wantDive && d > .1f) || (!wantGlide && g > .1f)) arms += F($" {name} at {stand}: dive {d:0.0} glide {g:0.0};"); } }
        Pose("sides", V(-.25f, .85f, 0), V(.25f, .85f, 0), true, false); Pose("wide", V(-.75f, 1.4f, 0), V(.75f, 1.4f, 0), false, true); Pose("wide, leaning", V(-.7f, 1.65f, 0), V(.7f, 1.2f, 0), false, true);
        Pose("ready", V(-.22f, 1.15f, -.35f), V(.22f, 1.15f, -.35f), false, false); Pose("reaching", V(-.3f, 1.9f, -.45f), V(.25f, 1.1f, -.3f), false, false); Pose("checks rig", V(0, 1.2f, 0), V(0, 1.2f, 0), false, false); Pose("one arm out", V(-.75f, 1.4f, 0), V(.2f, 1f, -.2f), false, false);
        Ok(arms == "", "ready hands, reaching and one arm out are neither", arms);

        // Wall run: for as long as you keep going, and no longer.
        (float, float, float) Run(float pump, float stick, float hz)
        {
            var w = new SolidWorld(); w.Add(V(-30, 0, -900), V(0, 400, 900)); var (a, b) = Rig(w, true); a.Teleport(V(.9f, 200, 0)); a.vel = V(-1, 0, -9); b.pump = pump; b.move = V(0, 0, -stick); Sim(a, b, .3f, hz); float y = a.pos.y, t = 0, s = 0;
            while (a.wallRun != Vector3.zero && t < 6) { a.Step(1 / hz, b); t += 1 / hz; if (t < 5) s = -a.vel.z; else { b.pump = 0; b.move = Vector3.zero; } }
            return (t, a.pos.y - y, s);
        }
        var (t0, _, _) = Run(0, 0, 72); var (t1, y1, v1) = Run(0, 1, 72); var (t2, _, v2) = Run(1, 1, 72); var (t3, _, v3) = Run(1, 0, 120);
        Ok(t0 < .5f && t1 > 5 && t1 < 5.7f && t2 > 5 && t3 > 5 && MathF.Abs(y1) < 2 && v2 > v1 + 2 && v3 > v1 + 2, "hold the stick along a wall and you stay on it until you let go; pump your arms and you are faster", F($"{t0:0.0} s with neither, let go after 5 s: off at {t1:0.0}, {y1:0.0} m up, {v1:0} m/s, {v2:0} with your arms"));
        Ok(Arms.Pump(V(0, 1, -1.8f), V(0, -1, 1.8f)) > .9f && Arms.Pump(V(0, 1, -1.8f), V(0, 1, -1.8f)) == 0 && Arms.Pump(V(0, .2f, 0), V(0, -.2f, 0)) == 0, "both arms the same way, or hardly moving, is not pumping");
        (Swinger, Controls) OnWall() { var w = new SolidWorld(); w.Add(V(-30, 0, -900), V(0, 400, 900)); var (a, b) = Rig(w, true); a.Teleport(V(.9f, 200, 0)); a.vel = V(-1, 0, -13); b.pump = 1; b.hands[0].pos = V(-.3f, 1.4f, -.3f); b.hands[1].pos = V(-.3f, 1.4f, .1f); Sim(a, b, .8f); a.events.Clear(); return (a, b); }
        var (sw, c) = OnWall(); c.hands[0].vel = V(-3, 0, 0); sw.Step(1f / 72, c); bool one = sw.wallRun != Vector3.zero && !sw.events.Any(e => e.type == Did.Slap); c.hands[1].vel = V(-3, 0, 0); sw.Step(1f / 72, c);
        Ok(one && sw.vel.x > 6 && sw.vel.y > 5 && sw.vel.z < -9, "push off with both hands and you leap off the wall", F($"{sw.vel.x:0.0} out, {sw.vel.y:0.0} up, {-sw.vel.z:0.0} on"));
        (sw, c) = OnWall(); c.jump = true; sw.Step(1f / 72, c); Ok(sw.vel.x > 6 && sw.vel.y > 5, "so does the jump button");

        // Perch on a ledge, stay on it, and walk off only when you stand up.
        var roof = new SolidWorld(); roof.Add(V(-500, -5, -500), V(500, 0, 500)); roof.Add(V(-20, 0, -20), V(0, 40, 20));
        (sw, c) = Rig(roof); sw.Teleport(V(.45f, 38, 0)); c.look = V(-1, 0, 0); c.hands[0].pos = V(-.4f, 1.9f, -.2f); c.hands[1].pos = V(-.4f, 1.9f, .2f); c.hands[0].reel = c.hands[1].reel = true; Sim(sw, c, .5f); bool hung = sw.Holding;
        c.crouch = true; c.head.y = 1; Sim(sw, c, .2f); c.hands[0].reel = c.hands[1].reel = false; Sim(sw, c, 1.5f); Vector3 sat = sw.pos;
        c.move = V(1, 0, 0); Sim(sw, c, 2); float moved = sw.pos.x - sat.x; bool sits = sw.grounded; c.crouch = false; Sim(sw, c, 2);
        Ok(hung && sits && MathF.Abs(sat.y - 40) < .05f && sat.x < 0 && sat.x > -1.5f && sw.pos.y < 30, "crouch on a ledge you hang from and you perch on it, and cannot slip off", F($"{-sat.x:0.0} m from the edge, stick moves you {moved:0.0} m"));

        // Perch on a web across the street: catch it, walk it, leave it.
        (Swinger, Controls) Web() { var w = Street(); w.webs.Tie(new List<Vector3> { V(11.9f, 40, 0) }, new List<Vector3> { V(-11.9f, 40, 0) }, V(-1, 0, 0), V(1, 0, 0)); var (a, b) = Rig(w); a.Teleport(V(3, 41.5f, 0)); a.vel = V(0, -3, 0); b.crouch = true; b.head.y = 1; return (a, b); }
        (sw, c) = Web(); float shake = 0; Sim(sw, c, 2, 72, _ => shake = MathF.Max(shake, sw.accel.magnitude)); bool on = sw.perch != null && sw.grounded && MathF.Abs(sw.pos.y - 40) < .02f;
        c.move = V(-1, 0, 0); Sim(sw, c, 2); float walked = 3 - sw.pos.x; Sim(sw, c, 9); float end = sw.pos.x + 11.9f; c.move = Vector3.zero;
        Ok(on && shake < 200 && walked > 3 && walked < 6 && end > .4f && end < 1, "come down on a web in a crouch and you perch on it, both hands free, and walk along it", F($"catch {shake:0} m/s2, {walked:0.0} m in 2 s, stops {end:0.0} m from the wall"));
        c.jump = true; sw.Step(1f / 72, c); bool hop = sw.vel.y > 3 && sw.perch == null; c.jump = c.crouch = false; Sim(sw, c, 2); Ok(hop && sw.pos.y < 38, "jump and you are off it", F($"two seconds later {sw.pos.y - 40:0.0} m, {sw.vel.y:0.0} m/s"));
        (sw, c) = Web(); Sim(sw, c, 1); c.hands[0].target = At(V(12, 60, -30), V(-1, 0, 0)); c.hands[0].fire = true; Sim(sw, c, .4f); bool waits = sw.perch != null && sw.lines[0].state == LineState.Attached; c.hands[0].reel = true; Sim(sw, c, .5f);
        Ok(waits && sw.perch == null && sw.lines[0].taut, "from there your next web waits until you reel it in");
        (sw, c) = Web(); Sim(sw, c, 1); sw.world.webs.Clear(0); Sim(sw, c, .5f); Ok(sw.perch == null && sw.vel.y < -4, "a web that goes away drops you");

        // Along the underside of a slab, one hand after the other.
        var slab = new SolidWorld(); slab.Add(V(-50, 60, -50), V(50, 62, 50)); (sw, c) = Rig(slab); sw.Teleport(V(0, 57.9f, 0)); foreach (HandInput h in c.hands) h.pos = V(h == c.hands[0] ? -.2f : .2f, 1.95f, 0); c.hands[0].reel = true; Sim(sw, c, .3f); bool fell = !sw.Holding;
        for (int reach = 0; reach < 8; reach++)
        {
            HandInput hold = c.hands[reach % 2], free = c.hands[1 - reach % 2]; free.pos.z = -.3f;
            for (int i = 0; i < 36; i++) { hold.pos.z += .6f / 36; sw.Step(1f / 72, c); }
            free.reel = true; Sim(sw, c, .1f); hold.reel = false; Sim(sw, c, .1f); fell |= !sw.Holding; hold.pos.z = -.3f;
        }
        Ok(!fell && sw.pos.z < -3, "you can crawl along a ceiling hand over hand", F($"{-sw.pos.z:0.0} m"));

        // Both webs on one spot, both arms back: straight there.
        (sw, c) = Rig(new SolidWorld(), true); { var w = new SolidWorld(); w.Add(V(-30, 0, -70), V(30, 90, -60)); (sw, c) = Rig(w, true); }
        sw.Teleport(V(0, 40, 0)); sw.vel = V(0, 6, 0); for (int i = 0; i < 2; i++) { c.hands[i].target = At(V(0, 60, -60), V(0, 0, 1)); c.hands[i].fire = true; } Sim(sw, c, .2f);
        Vector3 start = sw.pos, to = G.Norm(V(0, 58.5f, -60) - start); float bow = 0; foreach (HandInput h in c.hands) h.vel = V(0, 0, 6); Sim(sw, c, .2f); foreach (HandInput h in c.hands) h.vel = Vector3.zero;
        Sim(sw, c, 1.2f, 72, _ => { Vector3 d = sw.pos - start; bow = MathF.Max(bow, (d - to * G.Dot(d, to)).magnitude); });
        Ok(sw.pos.z < -30 && bow < 4, "both webs on one spot and both arms back: you zip to it nearly straight", F($"{G.Dist(sw.pos, start):0} m, at most {bow:0.0} m off the line"));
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

        // A car hovering round a switching distance keeps its shape; one that drives away takes each level once.
        int flips = 0, lod = 0; foreach (float d in new[] { 20f, 60f, 160f }) { lod = Traffic.Level(lod, d); for (int i = 0; i < 200; i++) { int q = Traffic.Level(lod, d * (1 + .05f * MathF.Sin(i))); if (q != lod) flips++; lod = q; } }
        var seen = new List<int> { 0 }; for (float d = 1; d < 620; d += .5f) { int q = Traffic.Level(seen[^1], d); if (q != seen[^1]) seen.Add(q); }
        Ok(flips == 0 && seen.SequenceEqual(new[] { 0, 1, 2, 3 }) && Traffic.Level(3, 5) == 0, "cars change level once, and never flicker", $"levels {string.Join(" ", seen)}, {flips} flips");

        // Home does not leak: nobody falls out of the bedroom floor.
        (sw, c) = Rig(city.world, true); sw.Teleport(city.starts[0].pos); Vector3 was = sw.pos; for (int i = 0; i < 72 * 3; i++) Step(city, sw, c);
        Ok(sw.grounded && G.Dist(was, sw.pos) < .1f, "the apartment floor holds");
    }

    static void Fuzz(City city)
    {
        var rnd = new City.Rng(99); float worst = 0; string bad = "", doing = "";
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
                c.jump = R() < .05f; c.leave = R() < .05f; if (R() < .02f) c.crouch = !c.crouch; if (R() < .02f) c.dive = 1 - c.dive; if (R() < .02f) c.glide = 1 - c.glide; if (R() < .02f) c.pump = R(); c.bank = R() * 2 - 1;
                bool over = sw.vaulting > 0;
                Vector3 v0 = sw.vel; float ta = sw.lines[0].tension, tb = sw.lines[1].tension; Step(city, sw, c);
                if (Fight.trace != null && !over && !sw.grounded && !sw.Holding && sw.accel.magnitude > 200) Console.WriteLine(F($"    jerk {sw.accel.magnitude:0}: {v0} to {sw.vel}, events {string.Join(",", sw.events.Select(e => e.type))}, dash {sw.dash:0.0} hover {sw.hover:0.0} reel {c.hands[0].reel} {c.hands[1].reel} fire {c.hands[0].fire} {c.hands[1].fire} jump {c.jump} leave {c.leave} hand {c.hands[0].vel} {c.hands[1].vel} zip {sw.lines[0].zip:0.0} {sw.lines[1].zip:0.0} tension {ta:0.0} {tb:0.0}"));
                bool hit = over || sw.events.Any(e => e.type != Did.Boost); sw.events.Clear();
                if (!hit && !sw.grounded && !sw.Holding && sw.vaulting <= 0 && !sw.climbs && sw.accel.magnitude > worst) { worst = sw.accel.magnitude; doing = F($"lines {sw.lines[0].state} {sw.lines[1].state}, wall run {sw.wallRun != Vector3.zero}, dive {sw.dive:0.0}, glide {sw.glide:0.0}"); }
                if (!G.IsFinite(sw.pos) || !G.IsFinite(sw.vel)) bad = "not finite";
                else if (city.world.Contains(sw.pos + V(0, 1, 0))) bad = $"inside a wall at {sw.pos}";
                else if (sw.vel.magnitude > 110) bad = F($"speed {sw.vel.magnitude:0}");
            }
        }
        Ok(bad == "" && worst < 260, "96 s of button mashing in the real city", bad != "" ? bad : F($"worst free-flight accel {worst:0} m/s2, {doing}"));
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
        if (Environment.GetEnvironmentVariable("TRACE") != null) Fight.trace = s => Console.WriteLine("    " + s);
        if (what.Length > 0 && what[0] == "pic") { DusklineChecks.Pictures.Run(what.Skip(1).ToArray()); return 0; }
        var city = new City();
        Console.WriteLine($"solids {city.world.lo.Count}  parts {city.parts.Count}  cars {city.world.movers.kind.Count}");
        bool all = what.Length == 0 || what[0] == "-v";
        if (all || what.Contains("unit")) { Unit(); Contact(city); Fuzz(city); }
        if (all || what.Contains("moves")) { Webs(city); Moves(); }
        if (all || what.Contains("vr")) DusklineChecks.Headset.Run((ok, what_, more) => Ok(ok, what_, more));
        if (all || what.Contains("tutor")) DusklineChecks.Tutor.Run((ok, what_, more) => Ok(ok, what_, more), what.Contains("-v"), what.FirstOrDefault(a => Enum.GetNames(typeof(Skill)).Contains(a)), float.Parse(what.FirstOrDefault(a => a.StartsWith("hz"))?.Substring(2) ?? "72"), what.Contains("desk"), int.Parse(what.FirstOrDefault(a => a.StartsWith("part"))?.Substring(4) ?? "0"), what.Contains("ends"));
        if (all || what.Contains("smooth")) DusklineChecks.Smooth.Run((ok, what_, more) => Ok(ok, what_, more));
        if (all || what.Contains("climb")) DusklineChecks.Headset.Climb((ok, what_, more) => Ok(ok, what_, more));
        if (all || what.Contains("along")) DusklineChecks.Walls.Along((ok, what_, more) => Ok(ok, what_, more), float.Parse(what.FirstOrDefault(a => a.StartsWith("hz"))?.Substring(2) ?? "72"));
        if (all || what.Contains("wall")) DusklineChecks.Tutor.Wall((ok, what_, more) => Ok(ok, what_, more));
        if (all || what.Contains("sloppy")) DusklineChecks.Sloppy.Run((ok, what_, more) => Ok(ok, what_, more));
        if (all || what.Contains("save")) DusklineChecks.Tutor.Saves((ok, what_, more) => Ok(ok, what_, more));
            if (all || what.Contains("dodge")) DusklineChecks.Fights.Dodge((ok, what_, more) => Ok(ok, what_, more));
        if (all || what.Contains("fight")) DusklineChecks.Fights.Run((ok, what_, more) => Ok(ok, what_, more));
        if (all || what.Contains("answers")) DusklineChecks.Answers.Run((ok, what_, more) => Ok(ok, what_, more));
        if (all || what.Contains("combo")) DusklineChecks.Combos.Run((ok, what_, more) => Ok(ok, what_, more));
        if (all || what.Contains("rhythm")) DusklineChecks.Rhythm.Run((ok, what_, more) => Ok(ok, what_, more));
        if (all || what.Contains("flow")) DusklineChecks.Flowing.Run((ok, what_, more) => Ok(ok, what_, more));
if (all || what.Contains("giant")) DusklineChecks.Rhythm.Giant((ok, what_, more) => Ok(ok, what_, more));
        if (all || what.Contains("air")) DusklineChecks.Air.Run((ok, what_, more) => Ok(ok, what_, more));
        if (all || what.Contains("crimes")) DusklineChecks.Street.Run((ok, what_, more) => Ok(ok, what_, more));
        if (all || what.Contains("wits")) DusklineChecks.Witty.Run((ok, what_, more) => Ok(ok, what_, more));
        if (all || what.Contains("mash")) DusklineChecks.Fights.Mash((ok, what_, more) => Ok(ok, what_, more));
        if (all || what.Contains("openings") && !what.Contains("fights")) DusklineChecks.Opened.Run((ok, what_, more) => Ok(ok, what_, more));
        if (all || what.Contains("reactions")) DusklineChecks.Opened.Reactions((ok, what_, more) => Ok(ok, what_, more));
        if (all || what.Contains("openings") && what.Contains("fights")) DusklineChecks.Opened.Fights((ok, what_, more) => Ok(ok, what_, more), float.Parse(what.FirstOrDefault(a => a.StartsWith("hz"))?.Substring(2) ?? "72"), int.Parse(what.FirstOrDefault(a => a.StartsWith("part"))?.Substring(4) ?? "1") * 2 - 1, int.Parse(what.FirstOrDefault(a => a.StartsWith("part"))?.Substring(4) ?? "4") * 2);
        bool bouts = all || what.Contains("bouts"); if (bouts || what.Contains("sites") || Bout.All.Any(p => what.Contains(p.id))) DusklineChecks.Bouting.Run((ok, what_, more) => Ok(ok, what_, more), q => bouts || what.Contains(q));
        for (int i = 0; i < 3; i++) if (all || what.Contains("routes") || what.Contains(i.ToString())) Fly(city, i, what.Contains("-v"));
        Console.WriteLine($"failed: {failed}");
        return failed > 0 ? 1 : 0;
    }
}
