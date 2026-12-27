// LINEFALL - headless: a bot flies the first route, so the whole game can be checked without
// a headset. usage: linefall-headless <out dir> [seconds] [every n-th 60 Hz frame to save, 0 = none]
#include "../game.h"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>

// Swings like a person: catch high and ahead, let go past the bottom, change hands.
struct Bot {
    int hand = 0; float cool = 0;
    void drive(Game &g, Controls &c, float dt) {
        const Player &p = g.player;
        V3 goal = g.routes[g.route].rings[g.ring], to = goal - p.pos, dir = norm(flat(to));
        float d = len(flat(to));
        V3 lead = norm(dir * maxf(len(flat(p.vel)), 6) * 1.6f - flat(p.vel) * .7f);   // cancel sideways drift
        float want = atan2f(-dir.x, -dir.z), pitch = clampf(atan2f(to.y, maxf(d, 12)) * .8f, -.35f, .7f);
        c.headRot = yawPitch(want - g.yaw, pitch);
        V3 l = rotate(yawQ(-want), lead);
        c.moveX = l.x; c.moveY = -l.z;
        c.jump = p.mode == Mode::Ground && fmodf(g.time(), .5f) < .1f;
        c.fire[0] = c.fire[1] = false; c.reel[0] = c.reel[1] = false;
        cool -= dt;
        const Tether &t = p.cable[hand];
        float speed = len(flat(p.vel));
        auto letGo = [&](float wait) { c.fire[hand] = false; hand ^= 1; cool = wait; };
        if (p.mode == Mode::Wall) {                      // a few steps along it, then kick off into the street
            if (t.state != Tether::Idle) letGo(.1f);
            c.jump = p.wallTime > .5f;
        } else if (t.state == Tether::Idle) {
            float drop = goal.y + 6 + clampf(-p.vel.y, 0, 40) * 1.1f;
            if (cool <= 0 && p.mode == Mode::Air && p.pos.y < drop && p.vel.y < 4) c.fire[hand] = true;
        } else {
            c.fire[hand] = true;
            if (t.state == Tether::Attached) {
                V3 a = norm(t.last() - p.pos);
                float ahead = dot(a, dir);
                bool below = p.pos.y < goal.y - 3;
                c.reel[hand] = p.pos.y < 16 || below || (p.vel.y < 4 && ahead > -.1f && speed < 26);
                float rise = p.vel.y > 0 ? p.vel.y * p.vel.y / 19.6f : 0;      // height still to come if released now
                bool enough = p.pos.y + rise > goal.y - 2;
                if ((p.vel.y > 3 && ahead < -.3f && p.pos.y > 9 && (enough || d > 60)) || ahead < -.7f || (enough && d < 30 && p.vel.y > 0 && ahead < .3f)) letGo(.2f);
            }
        }
    }
};

int main(int argc, char **argv) {
    const char *dir = argc > 1 ? argv[1] : ".";
    float seconds = argc > 2 ? (float)atof(argv[2]) : 60;
    int every = argc > 3 ? atoi(argv[3]) : 60;
    int size = getenv("SIZE") ? atoi(getenv("SIZE")) : 1024;
    static Game g; static Audio au; static Renderer r;
    g.audio = &au;
    g.init(7);
    r.init(size, size, (int)sysconf(_SC_NPROCESSORS_ONLN) - 1);
    std::vector<uint32_t> px(2 * size * size);
    Bot bot; Controls c;
    c.headPos = {0, 1.2f, 0};
    float top = 0, sum = 0, wall = 0; int frames = (int)(seconds * 60), bad = 0, rings = 0, lastRing = 0;
    double ms = 0; int drawn = 0;
    char wavName[512]; snprintf(wavName, sizeof wavName, "%s/audio.raw", dir);
    FILE *wav = every ? fopen(wavName, "wb") : nullptr;
    for (int i = 0; i < frames; i++) {
        if (i > 90) bot.drive(g, c, 1 / 60.f);
        g.update(1 / 60.f, c);
        float s = len(g.player.vel);
        top = maxf(top, s); sum += s; wall += g.player.mode == Mode::Wall ? 1 / 60.f : 0;
        if (g.ring != lastRing) { rings++; lastRing = g.ring; }
        V3 p = g.player.pos;
        if (!(p.x == p.x) || (g.city.onLand(p) && p.y < .8f)) bad++;
        if (getenv("TRACE") && i % 15 == 0) printf("%5.2f pos %.0f %.0f %.0f vel %.1f %.1f %.1f mode %d L%d/%.0f R%d/%.0f ring %d\n", i / 60.f, p.x, p.y, p.z, g.player.vel.x, g.player.vel.y, g.player.vel.z, (int)g.player.mode, (int)g.player.cable[0].state, g.player.cable[0].tension, (int)g.player.cable[1].state, g.player.cable[1].tension, g.ring);
        int16_t snd[1600]; au.fill(snd, 800);
        if (wav) fwrite(snd, 1, sizeof snd, wav);
        if (every && i % every == 0) {
            EyeView e[2];
            for (int k = 0; k < 2; k++) {
                V3 wp; Quat wq;
                g.eyeToWorld(c.headPos + rotate(c.headRot, {k ? .032f : -.032f, 0, 0}), c.headRot, wp, wq);
                e[k] = {wp, wq, k ? 1.0f : 1.2f, k ? 1.2f : 1.0f, 1.1f, 1.2f, px.data() + k * size, 2 * size};
            }
            r.render(g.city, g.scene(), e, g.vignette(), g.time());
            ms += r.stats.setupMs + r.stats.tilesMs; drawn++;
            char n[512]; snprintf(n, sizeof n, "%s/f%05d.ppm", dir, i / every);
            FILE *f = fopen(n, "wb");
            if (!f) { perror(n); return 1; }
            fprintf(f, "P6 %d %d 255\n", 2 * size, size);
            std::vector<uint8_t> row(size * 6);
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < 2 * size; x++) memcpy(&row[x * 3], &px[y * 2 * size + x], 3);
                fwrite(row.data(), 1, row.size(), f);
            }
            fclose(f);
        }
    }
    if (wav) fclose(wav);
    r.shutdown();
    printf("%.0f s flown: mean %.1f m/s, top %.1f m/s, %.1f s on walls, %d hoops, %d routes done, %d respawns, %d bad frames\n",
           seconds, sum / frames, top, wall, rings, g.finishes, g.respawns, bad);
    if (drawn) printf("render: %.1f ms per stereo frame at 2x%dx%d\n", ms / drawn, size, size);
    return bad || rings < 4;
}
