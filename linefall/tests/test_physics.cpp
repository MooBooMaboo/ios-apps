// LINEFALL - physics checks against closed-form answers. Run: make test
#include "../src/player.h"
#include <stdio.h>

static int fails;
#define CHECK(name, ok, ...) do { bool k = (ok); fails += !k; \
    printf("%s  %-34s ", k ? "ok  " : "FAIL", name); printf(__VA_ARGS__); printf("\n"); } while (0)

static City empty() { return City(); }
static void put(City &c, V3 lo, V3 hi) { c.addForTest(lo, hi); }

static PlayerInput idle() {
    PlayerInput in;
    in.hand[0] = {-.2f, .6f, 0}; in.hand[1] = {.2f, .6f, 0};
    in.aim[0] = in.aim[1] = {0, 1, 0};
    return in;
}

int main() {
    { // Free fall settles at sqrt(m g / k).
        City c = empty(); Player p; p.reset({0, 5000, 0});
        PlayerInput in = idle();
        for (int i = 0; i < 240 * 40; i++) p.step(c, in);
        float want = sqrtf(75 * 9.81f / p.tune.dragSpread);
        CHECK("terminal velocity", fabsf(-p.vel.y - want) < .3f, "%.1f m/s, theory %.1f", -p.vel.y, want);
        in.dive = true;
        for (int i = 0; i < 240 * 20; i++) p.step(c, in);
        want = sqrtf(75 * 9.81f / p.tune.dragTuck);
        CHECK("terminal velocity, tucked", fabsf(-p.vel.y - want) < 1.5f, "%.1f m/s, theory %.1f", -p.vel.y, want);
    }
    { // Pendulum: period and energy, no drag.
        City c = empty(); put(c, {-3, 100, -3}, {3, 104, 3});
        Player p; p.tune.dragSpread = 0; p.tune.airControl = 0;
        PlayerInput in = idle();
        in.hand[1] = {0, 0, 0};
        const float L = 40, th = .15f;
        p.reset({L * sinf(th), 99.96f - L * cosf(th), 0});
        in.aim[1] = norm(V3{0, 100, 0} - p.pos);
        in.fire[1] = true;
        // hold still until the head latches
        V3 hold = p.pos;
        while (p.cable[1].state != Tether::Attached) { p.step(c, in); p.pos = hold; p.vel = {}; }
        for (int i = 0; i < 240 * 6; i++) p.step(c, in);   // let the cable stretch settle
        float e0 = p.energy(), t = 0, first = -1, last = 0; int cross = 0; float px = p.pos.x, maxT = 0;
        for (int i = 0; i < 240 * 60; i++) {
            p.step(c, in); t += Player::kStep;
            if (p.pos.x * px < 0) { if (first < 0) first = t; else last = t, cross++; }
            px = p.pos.x; maxT = maxf(maxT, p.cable[1].tension);
        }
        float period = 2 * (last - first) / cross, want = 6.28319f * sqrtf(L / 9.81f) * (1 + th * th / 16);
        CHECK("pendulum period (40 m)", fabsf(period - want) < .01f * want, "%.3f s, theory %.3f", period, want);
        float swing = 75 * 9.81f * L * (1 - cosf(th));
        CHECK("pendulum energy after 60 s", fabsf(p.energy() - e0) < .05f * swing, "%.2f%% of swing energy lost",
              100 * (e0 - p.energy()) / swing);
        float tw = 75 * 9.81f * (3 - 2 * cosf(th));
        CHECK("tension at the bottom", fabsf(maxT - tw) < .05f * tw, "%.0f N, theory %.0f", maxT, tw);
    }
    { // Motion controls: hanging still, a real pull on the cable lifts the body.
        City c = empty(); put(c, {-3, 100, -3}, {3, 104, 3});
        Player p; p.tune.airControl = 0;
        PlayerInput in = idle();
        in.hand[1] = {0, .6f, 0};
        p.reset({0, 60, 0});
        in.fire[1] = true;
        while (p.cable[1].state != Tether::Attached) { p.step(c, in); p.pos = {0, 60, 0}; p.vel = {}; }
        for (int i = 0; i < 240 * 4; i++) p.step(c, in);
        float y0 = p.pos.y, vmax = 0;
        for (int i = 0; i < 72; i++) { in.hand[1].y = .6f - .6f * (i + 1) / 72; p.step(c, in); vmax = maxf(vmax, p.vel.y); }   // 60 cm in 0.3 s
        for (int i = 0; i < 240 * 2; i++) p.step(c, in);
        CHECK("pulling with your arm lifts you", vmax > 1.5f && p.pos.y - y0 > .5f, "%.1f m/s up, %.2f m higher", vmax, p.pos.y - y0);
    }
    { // Reeling in while swinging adds energy, like pumping a real swing.
        City c = empty(); put(c, {-3, 100, -3}, {3, 104, 3});
        Player p; p.tune.dragSpread = 0; PlayerInput in = idle(); in.hand[1] = {0, 0, 0};
        p.reset({30, 70, 0}); in.aim[1] = norm(V3{0, 100, 0} - p.pos); in.fire[1] = true;
        while (p.cable[1].state != Tether::Attached) { p.step(c, in); }
        while (p.pos.x > 0) p.step(c, in);
        float v0 = len(p.vel), l0 = p.cable[1].length; in.reel[1] = true;
        for (int i = 0; i < 60; i++) p.step(c, in);
        CHECK("reeling pumps the swing", len(p.vel) > v0 && p.cable[1].length < l0 - .5f, "%.1f -> %.1f m/s, %.1f -> %.1f m",
              v0, len(p.vel), l0, p.cable[1].length);
    }
    { // Clutch: a hard catch never exceeds the limit.
        City c = empty(); put(c, {-3, 200, -3}, {3, 204, 3});
        Player p; PlayerInput in = idle(); p.reset({5, 150, 0}); p.vel = {0, -55, 0};
        in.aim[1] = norm(V3{0, 200, 0} - p.pos); in.fire[1] = true; float maxT = 0;
        for (int i = 0; i < 240 * 4; i++) { p.step(c, in); maxT = maxf(maxT, p.cable[1].tension); }
        CHECK("clutch limits the catch", maxT <= p.tune.clutchForce + 1 && p.vel.y > -5, "peak %.0f N (%.1f g)", maxT, maxT / 736);
    }
    { // The cable lies over a corner and lifts off again.
        City c = empty(); put(c, {-3, 100, -3}, {3, 104, 3}); put(c, {8, 75, -20}, {12, 85, 20});
        Player p; p.tune.dragSpread = 0; PlayerInput in = idle(); in.hand[1] = {0, 0, 0};
        p.reset({-38, 78, 0}); in.aim[1] = norm(V3{-2.9f, 100, 0} - p.pos); in.fire[1] = true;
        int maxBends = 0; bool inside = false; bool unwrapped = false;
        for (int i = 0; i < 240 * 14; i++) {
            p.step(c, in);
            Tether &t = p.cable[1];
            if (t.n - 1 > maxBends) maxBends = t.n - 1;
            if (maxBends && t.n == 1) unwrapped = true;
            if (p.pos.x > 8 - .39f && p.pos.x < 12.39f && p.pos.y > 74.2f && p.pos.y < 85.3f) inside = true;
        }
        CHECK("cable wraps a corner", maxBends >= 1 && !inside, "%d bend(s), body stayed out: %s, unwrapped: %s", maxBends,
              inside ? "no" : "yes", unwrapped ? "yes" : "no");
    }
    { // Wall run: hit a wall at speed, run along it, slide as the boots drain.
        City c = empty(); put(c, {5, 0, -200}, {30, 300, 200});
        Player p; PlayerInput in = idle(); p.reset({3, 60, 100}); p.vel = {4, 0, -11};
        in.move = norm(V3{.15f, 0, -1}); float t = 0, y0 = 60, dist = 0, minV = 99; bool on = false, done = false;
        float z0 = 0, drop3 = 0;
        for (int i = 0; i < 240 * 8; i++) {
            p.step(c, in);
            if (on && p.mode != Mode::Wall) done = true;
            if (p.mode == Mode::Wall && !done) { if (!on) { on = true; y0 = p.pos.y; z0 = p.pos.z; } t += Player::kStep;
                if (t < 3) { drop3 = y0 - p.pos.y; minV = minf(minV, len(p.vel)); } dist = z0 - p.pos.z; }
        }
        CHECK("wall run holds, then fades", on && t > 3.5f && t < 6 && fabsf(drop3) < 6, "%.1f s, %.0f m, height change in 3 s %.1f m, min %.1f m/s",
              t, dist, -drop3, minV);
    }
    { // Run straight up a wall and over the edge onto the roof.
        City c = empty(); put(c, {5, 0, -20}, {40, 22, 20});
        Player p; PlayerInput in = idle(); p.reset({-6, .9f, 0}); in.move = {1, 0, 0}; float vmax = 0;
        for (int i = 0; i < 240 * 7; i++) {
            in.jump = p.pos.x > 2.5f && p.pos.x < 4 && p.mode == Mode::Ground;
            p.step(c, in); if (p.mode == Mode::Wall) vmax = maxf(vmax, p.vel.y);
            if (p.pos.x > 9) in.move = {0, 0, 0};
        }
        CHECK("run up 22 m onto the roof", p.pos.y > 22.8f && p.pos.x > 5, "at (%.1f, %.1f), climb %.1f m/s, power cap %.1f",
              p.pos.x, p.pos.y, vmax, 6000 / 75 / 9.81f);
    }
    { // Nothing tunnels: fast dives into roofs and walls of the real city.
        City c; c.build(7); Rng r(3); int bad = 0;
        for (int k = 0; k < 300; k++) {
            Player p; p.reset({r.range(-400, 400), 230, r.range(-400, 400)});
            p.vel = {r.range(-50, 50), -70, r.range(-50, 50)}; PlayerInput in = idle(); in.dive = true;
            for (int i = 0; i < 240 * 6; i++) p.step(c, in);
            if (c.onLand(p.pos) && p.pos.y < .85f) bad++;
            c.query(p.pos, p.pos, [&](int) { bad++; });
        }
        CHECK("no tunnelling (300 dives, 85 m/s)", bad == 0, "%d inside geometry", bad);
    }
    printf(fails ? "\n%d FAILED\n" : "\nall passed\n", fails);
    return fails != 0;
}
