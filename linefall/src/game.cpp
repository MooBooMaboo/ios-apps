#include "game.h"
#include <stdio.h>
#include <string.h>

static const uint32_t kOrange = 0xff8a2a, kCyan = 0x48d8ff, kWhite = 0xfff4e4;
static const uint32_t kSide[2] = {kOrange, kCyan};

void Game::snprintfText(const char *s) { snprintf(text, sizeof text, "%s", s); }

void Game::init(uint32_t seed) {
    city.build(seed);
    // Start on the middle tower, at its street-side edge.
    Hit h;
    float x = 0, z = -City::kBlock * .5f + 14, top = 60;
    city.query({x, 0, z}, {x, 400, z}, [&](int i) { top = maxf(top, city.boxes[i].hi.y); });
    (void)h;
    spawn = {x, top + 1, z};
    player.reset(spawn);
    prevPos = viewPos = player.pos;
    makeRoutes();
}

void Game::makeRoutes() {
    static const char *names[3] = {"MORNING ROUND", "CROSSTOWN", "LAST DELIVERY"};
    static const int count[3] = {8, 12, 18};
    static const float pace[3] = {13, 16, 19};    // gold pace, m/s along the rings
    routes.clear();
    for (int r = 0; r < 3; r++) {
        Route o{names[r], {}, 0};
        Rng g(41 + r * 7);
        int ix = City::kBlocks / 2, iz = City::kBlocks / 2 - 1, dx = 0, dz = -1;
        float total = 0;
        for (int i = 0; i < count[r]; i++) {
            V3 p{City::street(ix), g.range(30, 38 + 14 * r), City::street(iz)};
            // Lift it out of anything it touches.
            for (int k = 0; k < 20; k++) {
                bool hit = false;
                city.query(p - V3{6, 6, 6}, p + V3{6, 6, 6}, [&](int) { hit = true; });
                if (!hit) break;
                p.y += 3;
            }
            if (i) total += len(p - o.rings.back());
            o.rings.push_back(p);
            if (i && g.f() < .35f + .1f * r) { int t = dx; bool left = g.next() & 1; dx = left ? dz : -dz; dz = left ? -t : t; }
            auto ok = [&](int a, int b) { return a >= 1 && b >= 1 && a <= City::kBlocks - 3 && b <= City::kBlocks - 3; };
            for (int k = 0; k < 4 && !ok(ix + dx, iz + dz); k++) { int t = dx; dx = dz; dz = -t; }
            ix += dx; iz += dz;
        }
        o.gold = total / pace[r];
        routes.push_back(o);
    }
}

V3 Game::headWorld() const {
    V3 off = clampLen(rotate(rigQ(), ctl.headPos - origin), .6f);
    V3 h = viewPos + V3{0, .72f, 0} + off;
    // Leaning into a wall stops at the wall.
    const float r = .14f;
    city.query(h - V3{r, r, r}, h + V3{r, r, r}, [&](int i) {
        const Box &b = city.boxes[i];
        float o[5] = {h.x - b.lo.x + r, b.hi.x - h.x + r, h.z - b.lo.z + r, b.hi.z - h.z + r, b.hi.y - h.y + r};
        static const V3 D[5] = {{-1, 0, 0}, {1, 0, 0}, {0, 0, -1}, {0, 0, 1}, {0, 1, 0}};
        int k = 0;
        for (int j = 1; j < 5; j++) if (o[j] < o[k]) k = j;
        if (o[k] > 0) h += D[k] * o[k];
    });
    return h;
}
void Game::eyeToWorld(V3 p, Quat q, V3 &wp, Quat &wq) const {
    wp = headWorld() + rotate(rigQ(), p - ctl.headPos);
    wq = rigQ() * q;
}

// With tracked controllers the hands are yours. With a gamepad they rest in front of you,
// aim a little above where you look, and reach along the cable when one is out.
void Game::poseHands(float dt) {
    V3 head = headWorld();
    Quat hq = rigQ() * ctl.headRot;
    V3 f = rotate(hq, {0, 0, -1});
    float hy = atan2f(-f.x, -f.z);
    for (int i = 0; i < 2; i++) {
        float side = i ? 1.f : -1.f;
        if (ctl.tracked[i]) {
            hand[i] = head + rotate(rigQ(), ctl.handPos[i] - ctl.headPos);
            handQ[i] = rigQ() * ctl.handRot[i];
            aimDir[i] = rotate(rigQ() * ctl.aimRot[i], {0, 0, -1});
            continue;
        }
        float pitch = asinf(clampf(f.y, -1, 1));
        aimDir[i] = rotate(yawPitch(hy - side * .2f, clampf(pitch + .42f, -.2f, 1.35f)), {0, 0, -1});
        const Tether &t = player.cable[i];
        V3 local, dir;
        if (t.state != Tether::Idle) {
            V3 to = t.state == Tether::Attached ? t.last() : t.target;
            dir = norm(to - (head + rotate(yawQ(hy), {side * .2f, -.22f, 0})));
            local = rotate(yawQ(hy), {side * .2f, -.22f, 0}) + dir * .58f;
        } else {
            dir = norm(mix(f, aimDir[i], .5f));
            local = rotate(yawQ(hy), {side * .27f, -.36f + .02f * sinf(clock * 1.7f + i), -.40f});
        }
        float k = 1 - expf(-dt * 16);
        V3 cur = started ? hand[i] - head : local, now = mix(cur, local, k);
        // carry the hand with the body: its offset is what is smoothed
        hand[i] = head + now;
        float y = atan2f(-dir.x, -dir.z);
        handQ[i] = yawPitch(y, asinf(clampf(dir.y, -1, 1)));
    }
}

// What the drawn hand does: fingers, drum, launcher. Positions are those of this frame.
void Game::poseFingers(float dt) {
    for (int i = 0; i < 2; i++) {
        const Tether &t = player.cable[i];
        HandPose &h = pose[i];
        h.pos = hand[i]; h.rot = handQ[i];
        const bool out = t.state != Tether::Idle;
        static const float rest[5] = {.20f, .22f, .32f, .38f, .42f}, fist[5] = {.80f, .92f, .95f, .96f, .96f};
        for (int f = 0; f < 5; f++) {
            float want = ctl.tracked[i] ? ctl.curl[i][f] : out ? fist[f] : rest[f];
            h.curl[f] += (want - h.curl[f]) * (1 - expf(-dt * 24));
        }
        const V3 at = t.state == Tether::Attached ? t.last() : t.head;
        V3 aim = out && len2(at - hand[i]) > .04f ? norm(at - hand[i]) : aimDir[i];
        h.aim = norm(mix(len2(h.aim) > .5f ? h.aim : aim, aim, 1 - expf(-dt * 30)));
        h.spin = out ? (t.length + t.fly) * 12 : h.spin;           // cable speed over the drum, slowed to stay readable
    }
}

void Game::update(float dt, const Controls &c) {
    dt = clampf(dt, 0, .05f);
    ctl = c;
    clock += dt;
    if (!started || (c.recentre && !prev.recentre)) origin = c.headPos;
    if (c.faceForward) { V3 h = rotate(c.headRot, {0, 0, -1}); yaw = -atan2f(-h.x, -h.z); }
    // Snap turn: 30 degrees about the head, so the view does not slide.
    if (fabsf(c.turn) > .7f && !snapped) { yaw -= (c.turn > 0 ? 1 : -1) * .5235988f; snapped = true; }
    if (fabsf(c.turn) < .4f) snapped = false;
    if (c.comfort && !prev.comfort) { comfort = !comfort; say(comfort ? "COMFORT VIEW ON" : "COMFORT VIEW OFF"); }
    if (c.nextRoute && !prev.nextRoute) {
        route = (route + 1) % (int)routes.size();
        ring = 0; racing = false; routeTime = 0;
        say(routes[route].name);
    }
    // Hands move with the frame; physics runs at a fixed 240 Hz between frames.
    V3 f = rotate(rigQ() * c.headRot, {0, 0, -1});
    float hy = atan2f(-f.x, -f.z);
    PlayerInput in;
    in.move = clampLen(rotate(yawQ(hy), {c.moveX, 0, -c.moveY}), 1);
    if (len(in.move) < .15f) in.move = {};
    in.jump = c.jump; in.dive = c.dive;
    viewPos = player.pos;
    V3 wasHand[2] = {hand[0] - prevPos, hand[1] - prevPos};
    bool first = !started;
    poseHands(dt);
    started = true;
    acc += dt;
    int steps = (int)(acc / Player::kStep);
    acc -= steps * Player::kStep;
    V3 newOff[2] = {hand[0] - viewPos, hand[1] - viewPos};
    player.events = 0;
    for (int s = 0; s < steps; s++) {
        float t = (s + 1.f) / steps;
        for (int i = 0; i < 2; i++) {
            in.fire[i] = c.fire[i]; in.reel[i] = c.reel[i];
            in.hand[i] = first ? newOff[i] : mix(wasHand[i], newOff[i], t);
            in.aim[i] = aimDir[i];
        }
        prevPos = player.pos;
        player.step(city, in);
        if (racing) routeTime += Player::kStep;
        checkRing();
    }
    // Draw between the last two steps, so motion is smooth at any refresh rate.
    viewPos = steps ? mix(prevPos, player.pos, clampf(acc / Player::kStep, 0, 1)) : viewPos;
    for (int i = 0; i < 2; i++) hand[i] = viewPos + newOff[i];
    prevPos = viewPos;

    if ((player.events & EV_SPLASH) || (c.respawn && !prev.respawn)) {
        V3 at = racing && ring > 0 ? routes[route].rings[ring - 1] : spawn;
        player.reset(at);
        prevPos = viewPos = at;
        for (int i = 0; i < 2; i++) hand[i] = viewPos + newOff[i];
        respawns++;
    }
    poseFingers(dt);
    float speed = len(player.vel), accel = fabsf(speed - lastSpeed) / maxf(dt, .001f);
    lastSpeed = speed;
    float want = comfort ? clampf((speed - 9) / 38, 0, .75f) + clampf(accel / 90, 0, .25f) : 0;
    vig += (want - vig) * (1 - expf(-dt * 5));
    message -= dt;
    float d = hy - hudYaw;
    d -= 6.2831853f * floorf(d / 6.2831853f + .5f);
    hudYaw += d * (1 - expf(-dt * 5));
    uint32_t ev = player.events;
    rumble[0] = maxf(0, rumble[0] - dt * 5); rumble[1] = maxf(0, rumble[1] - dt * 4);
    if (ev & (EV_LATCH_L | EV_LATCH_R)) rumble[0] = 1;
    if (ev & (EV_FIRE_L | EV_FIRE_R)) rumble[0] = maxf(rumble[0], .5f);
    if (ev & EV_LAND) rumble[1] = clampf(player.impact / 16, .3f, 1);
    if (ev & EV_WALL) rumble[1] = maxf(rumble[1], .45f);
    float T = maxf(player.cable[0].tension, player.cable[1].tension);
    rumble[1] = maxf(rumble[1], clampf((T - 1500) / 6000, 0, .5f));
    for (int i = 0; i < 2; i++) {
        float &b = haptic[i];
        b = maxf(0, b - dt * 5);
        if (ev & (i ? EV_FIRE_R : EV_FIRE_L)) b = maxf(b, .45f);
        if (ev & (i ? EV_LATCH_R : EV_LATCH_L)) b = 1;
        if (ev & EV_LAND) b = maxf(b, clampf(player.impact / 16, .3f, 1));
        if (ev & EV_WALL) b = maxf(b, .4f);
        const Tether &t = player.cable[i];
        if (t.state == Tether::Attached) b = maxf(b, clampf((t.tension - 900) / 7000, 0, .45f) + (c.reel[i] ? .10f : 0));
    }
    if (audio) {
        AudioParams &a = audio->in;
        a.events.fetch_or(ev);
        a.speed = speed;
        for (int i = 0; i < 2; i++) {
            const Tether &t = player.cable[i];
            a.tension[i] = t.tension;
            a.reel[i] = t.state == Tether::Attached && c.reel[i] ? 1.f : 0.f;
        }
        a.run = player.mode == Mode::Air ? 0 : speed;
    }
    prev = c;
}

void Game::checkRing() {
    Route &r = routes[route];
    if (len2(player.pos - r.rings[ring]) > 7 * 7) return;
    if (audio) audio->in.events.fetch_or(AE_RING);
    if (ring == 0) { racing = true; routeTime = 0; say("GO"); }
    if (++ring < (int)r.rings.size()) return;
    bool record = r.best == 0 || routeTime < r.best;
    if (record) r.best = routeTime;
    const char *medal = routeTime <= r.gold ? "GOLD" : routeTime <= r.gold * 1.25f ? "SILVER" : routeTime <= r.gold * 1.6f ? "BRONZE" : "DELIVERED";
    snprintf(text, sizeof text, "%s %.1f%s", medal, routeTime, record ? " BEST" : "");
    message = 9;
    ring = 0; racing = false; finishes++;
    if (audio) audio->in.events.fetch_or(AE_FINISH);
}

// ---- drawing ------------------------------------------------------------------
void Game::line(V3 a, V3 b, float w, uint32_t rgb) {
    V3 eye = headWorld(), d = b - a;
    if (len2(d) < 1e-6f) return;
    V3 s = norm(cross(d, eye - (a + b) * .5f));
    if (len2(s) < .5f) return;
    float wa = maxf(w, len(a - eye) * .0013f) * .5f, wb = maxf(w, len(b - eye) * .0013f) * .5f;
    Quad o;
    o.p[0] = a - s * wa; o.p[1] = b - s * wb; o.p[2] = b + s * wb; o.p[3] = a + s * wa;
    memset(o.uv, 0, sizeof o.uv);
    o.n = norm(cross(d, s)); o.rgb = rgb; o.mat = M_GLOW; o.twoSided = true;
    q.push_back(o);
}
void Game::box(V3 c, Quat r, V3 h, uint32_t rgb, Material m) {
    V3 ax[3] = {rotate(r, {1, 0, 0}), rotate(r, {0, 1, 0}), rotate(r, {0, 0, 1})};
    float e[3] = {h.x, h.y, h.z};
    for (int k = 0; k < 6; k++) {
        int a = k >> 1, b = (a + 1) % 3, d = (a + 2) % 3;
        float s = k & 1 ? 1.f : -1.f;
        Quad o;
        V3 m0 = c + ax[a] * (e[a] * s), u = ax[b] * e[b], v = ax[d] * e[d];
        o.p[0] = m0 - u - v; o.p[1] = m0 + u - v; o.p[2] = m0 + u + v; o.p[3] = m0 - u + v;
        memset(o.uv, 0, sizeof o.uv);
        o.n = ax[a] * s; o.rgb = rgb; o.mat = m;
        q.push_back(o);
    }
}

// 5x7 letters, rows top to bottom, 5 bits each.
static const char kGlyphs[] = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ.:/-+%!";
static const uint8_t kFont[][7] = {
    {14,17,19,21,25,17,14},{4,12,4,4,4,4,14},{14,17,1,2,4,8,31},{31,2,4,2,1,17,14},{2,6,10,18,31,2,2},{31,16,30,1,1,17,14},
    {6,8,16,30,17,17,14},{31,1,2,4,8,8,8},{14,17,17,14,17,17,14},{14,17,17,15,1,2,12},
    {14,17,17,31,17,17,17},{30,17,17,30,17,17,30},{14,17,16,16,16,17,14},{28,18,17,17,17,18,28},{31,16,16,30,16,16,31},{31,16,16,30,16,16,16},
    {14,17,16,23,17,17,15},{17,17,17,31,17,17,17},{14,4,4,4,4,4,14},{7,2,2,2,2,18,12},{17,18,20,24,20,18,17},{16,16,16,16,16,16,31},
    {17,27,21,21,17,17,17},{17,17,25,21,19,17,17},{14,17,17,17,17,17,14},{30,17,17,30,16,16,16},{14,17,17,17,21,18,13},{30,17,17,30,20,18,17},
    {15,16,16,14,1,1,30},{31,4,4,4,4,4,4},{17,17,17,17,17,17,14},{17,17,17,17,17,10,4},{17,17,17,21,21,21,10},{17,17,10,4,10,17,17},
    {17,17,17,10,4,4,4},{31,1,2,4,8,16,31},{0,0,0,0,0,12,12},{0,12,12,0,12,12,0},{0,1,2,4,8,16,0},{0,0,0,31,0,0,0},{0,4,4,31,4,4,0},
    {24,25,2,4,8,19,3},{4,4,4,4,4,0,4}};

void Game::label(V3 at, Quat r, float px, uint32_t rgb, const char *s, bool centre) {
    V3 x = rotate(r, {1, 0, 0}), y = rotate(r, {0, 1, 0}), n = rotate(r, {0, 0, 1});
    float ox = centre ? -(float)strlen(s) * 3 : 0;
    for (; *s; s++, ox += 6) {
        const char *g = strchr(kGlyphs, *s);
        if (!g) continue;
        const uint8_t *rows = kFont[g - kGlyphs];
        for (int j = 0; j < 7; j++)
            for (int i = 0; i < 5;) {
                if (!(rows[j] >> (4 - i) & 1)) { i++; continue; }
                int k = i;
                while (k < 5 && (rows[j] >> (4 - k) & 1)) k++;
                Quad o;
                V3 a = at + x * ((ox + i) * px) + y * ((3.5f - j) * px), w = x * ((k - i) * px), h = y * (-px * .98f);
                o.p[0] = a + h; o.p[1] = a + h + w; o.p[2] = a + w; o.p[3] = a;
                memset(o.uv, 0, sizeof o.uv);
                o.n = n; o.rgb = rgb; o.mat = M_GLOW; o.twoSided = true;
                q.push_back(o);
                i = k;
            }
    }
}

// Work gloves and wrist reels: a drum on the forearm, a launcher slot over the knuckles.
void Game::drawHands() {
    for (int i = 0; i < 2; i++) {
        Quat r = handQ[i];
        const Tether &t = player.cable[i];
        float s = i ? 1.f : -1.f, spin = t.state == Tether::Idle ? 0 : t.length * 4 + t.fly * 4;
        auto at = [&](float x, float y, float z) { return hand[i] + rotate(r, {x * s, y, z}); };
        box(at(0, 0, .02f), r, {.042f, .022f, .05f}, 0x3a4048);
        box(at(0, -.012f, -.045f), r * axisAngle({1, 0, 0}, -.5f), {.040f, .013f, .024f}, 0x2c3138);
        box(at(-.048f, -.004f, -.005f), r * axisAngle({0, 1, 0}, s * .5f), {.012f, .012f, .032f}, 0x2c3138);
        box(at(0, 0, .145f), r, {.034f, .030f, .072f}, 0xb4562a);
        box(at(0, .040f, .13f), r * axisAngle({1, 0, 0}, spin), {.026f, .026f, .026f}, 0xc8ccd0);
        box(at(.030f, .040f, .13f), r, {.004f, .034f, .036f}, 0x23272c);
        box(at(-.030f, .040f, .13f), r, {.004f, .034f, .036f}, 0x23272c);
        box(at(0, .034f, .055f), r, {.008f, .008f, .045f}, kSide[i], M_GLOW);
    }
}

void Game::drawCables() {
    for (int i = 0; i < 2; i++) {
        const Tether &t = player.cable[i];
        V3 from = meshHands ? muzzle(pose[i]) : hand[i] + rotate(handQ[i], {0, .034f, .008f});
        if (t.state == Tether::Idle) {
            Hit h;                                   // where a shot would land
            if (!player.findAnchor(city, hand[i], aimDir[i], h)) continue;
            V3 c = h.p + h.n * .12f, u = norm(cross(h.n, fabsf(h.n.y) > .9f ? V3{1, 0, 0} : V3{0, 1, 0})), v = cross(h.n, u);
            float r = clampf(h.t * .017f, .12f, 1.6f), w = r * .16f;
            V3 k[4] = {c + u * r, c + v * r, c - u * r, c - v * r};
            for (int j = 0; j < 4; j++) line(k[j], k[(j + 1) & 3], w, kSide[i]);
            continue;
        }
        const uint32_t steel = 0xd8dce0;
        if (t.state == Tether::Flying) { line(from, t.head, .007f, steel); box(t.head, handQ[i], {.05f, .05f, .12f}, kSide[i], M_GLOW); continue; }
        for (int j = 1; j < t.n; j++) line(t.pt[j - 1], t.pt[j], .007f, steel);
        V3 a = from, b = t.last();
        float slack = maxf(0, t.length - t.wrapped() - len(b - a));
        int seg = slack > .05f ? 10 : 1;
        float sag = sqrtf(slack * len(b - a) * .375f);
        V3 last = a;
        for (int j = 1; j <= seg; j++) {
            float s = (float)j / seg;
            V3 p = mix(a, b, s) - V3{0, 4 * sag * s * (1 - s), 0};
            line(last, p, .007f, steel);
            last = p;
        }
        box(t.pt[0], {}, {.10f, .10f, .10f}, kSide[i], M_GLOW);
    }
}

void Game::drawRings() {
    const Route &r = routes[route];
    for (int k = 0; k < 3 && ring + k < (int)r.rings.size(); k++) {
        int i = ring + k;
        V3 c = r.rings[i], from = i ? r.rings[i - 1] : c + V3{0, 0, 40};
        V3 n = norm(flat(i + 1 < (int)r.rings.size() ? norm(flat(r.rings[i + 1] - c)) + norm(flat(c - from)) : c - from));
        if (len2(n) < .5f) n = {0, 0, 1};
        V3 u = cross({0, 1, 0}, n), v{0, 1, 0};
        uint32_t rgb = k == 0 ? kOrange : k == 1 ? 0x9a5530 : 0x5a3c30;
        float R = 5.5f + (k == 0 ? .25f * sinf(clock * 4) : 0), w = k == 0 ? .5f : .3f;
        for (int s = 0; s < 20; s++) {               // a parcel hoop: 20 flat plates
            float a = s * .314159f, b = a + .27f;
            V3 pa = u * cosf(a) + v * sinf(a), pb = u * cosf(b) + v * sinf(b);
            Quad o;
            o.p[0] = c + pa * (R - w); o.p[1] = c + pb * (R - w); o.p[2] = c + pb * (R + w); o.p[3] = c + pa * (R + w);
            memset(o.uv, 0, sizeof o.uv);
            o.n = n; o.rgb = rgb; o.mat = M_GLOW; o.twoSided = true;
            q.push_back(o);
        }
        if (k == 0) line(c + V3{0, R + 2, 0}, c + V3{0, R + 90, 0}, .22f, kOrange);   // beacon
    }
}

void Game::drawHud() {
    V3 head = headWorld();
    Quat r = yawPitch(hudYaw, -.52f);
    V3 at = head + rotate(r, {0, 0, -1.5f});
    V3 y = rotate(r, {0, 1, 0});
    char b[64];
    snprintf(b, sizeof b, "%d KM/H", (int)(len(player.vel) * 3.6f + .5f));
    label(at + y * .02f, r, .0062f, kWhite, b);
    const Route &o = routes[route];
    if (racing) snprintf(b, sizeof b, "%.1f  %d/%d", routeTime, ring, (int)o.rings.size());
    else if (o.best > 0) snprintf(b, sizeof b, "BEST %.1f", o.best);
    else snprintf(b, sizeof b, "GOLD %.0f", o.gold);
    label(at - y * .045f, r, .0045f, kOrange, b);
    // boot charge
    V3 x = rotate(r, {1, 0, 0}), l = at - y * .092f - x * .13f;
    line(l, l + x * .26f, .010f, 0x303840);
    if (player.charge > .01f) line(l + rotate(r, {0, 0, .004f}), l + x * (.26f * player.charge) + rotate(r, {0, 0, .004f}), .010f, player.charge > .3f ? kCyan : 0xff4030);
    if (message > 0) {
        Quat m = yawPitch(hudYaw, .10f);
        label(head + rotate(m, {0, 0, -3}), m, .017f, kWhite, text);
    }
}

void Game::drawTraffic() {
    V3 eye = headWorld();
    static const uint32_t paint[6] = {0x8a9096, 0x2a2e34, 0x9c3a28, 0x3a5a78, 0xc8c4b8, 0xd8a030};
    const float span = City::kHalf * 2;
    for (int axis = 0; axis < 2; axis++)
        for (int s = 0; s < City::kBlocks - 1; s++) {
            float cl = City::street(s);
            if (fabsf(cl - (axis ? eye.z : eye.x)) > 260) continue;
            for (int k = 0; k < 14; k++) {
                Rng g(axis * 5000 + s * 100 + k + 1);
                float dir = k & 1 ? 1.f : -1.f, lane = dir * (k & 2 ? 1.9f : 5.4f), v = 9 + 5 * (s % 3) * .5f + (k & 2 ? 2 : 0);
                float t = g.f() * span + clock * v * dir;
                t = t - span * floorf(t / span) - City::kHalf;
                V3 p = axis ? V3{t, .75f, cl - lane} : V3{cl + lane, .75f, t};
                if (len2(flat(p - eye)) > 260 * 260) continue;
                float hy = axis ? (dir > 0 ? -1.5707963f : 1.5707963f) : (dir > 0 ? 3.1415927f : 0.f);
                Quat r = yawQ(hy);
                bool van = g.next() % 5 == 0;
                uint32_t c = paint[g.next() % 6];
                box(p, r, {.9f, .42f, 2.1f}, c);
                box(p + rotate(r, {0, van ? .85f : .68f, van ? .1f : .25f}), r, {.8f, van ? .6f : .32f, van ? 1.9f : 1.1f}, van ? c : 0x1c2228);
                for (int e = -1; e <= 1; e += 2) {
                    box(p + rotate(r, {e * .62f, .05f, -2.12f}), r, {.17f, .10f, .03f}, 0xfff0d0, M_GLOW);
                    box(p + rotate(r, {e * .62f, .10f, 2.12f}), r, {.17f, .07f, .03f}, 0xff2010, M_GLOW);
                }
            }
        }
}

// Rain-fine streaks fixed in the world: they show speed without any camera effects.
void Game::drawWind() {
    float sp = len(player.vel);
    if (sp < 14) return;
    V3 eye = headWorld(), v = player.vel * (.012f * clampf((sp - 14) / 14, 0, 1.6f));
    const float c = 16;
    Rng g(5);
    for (int i = 0; i < 70; i++) {
        V3 p{g.f() * c, g.f() * c, g.f() * c}, d = p - eye;
        d = {d.x - c * floorf(d.x / c) - c * .5f, d.y - c * floorf(d.y / c) - c * .5f, d.z - c * floorf(d.z / c) - c * .5f};
        if (len2(d) < 3) continue;
        line(eye + d, eye + d + v, .004f, 0x8890a0);
    }
}

void Game::drawBoard() {
    if (len2(player.pos - spawn) > 60 * 60) return;
    static const char *pad[] = {"LINEFALL", "", "L2 / R2   HOLD TO FIRE AND HANG ON", "L1 / R1   REEL IN", "LEFT STICK   RUN / STEER",
        "PUSH INTO A WALL TO RUN ON IT", "CROSS   JUMP / WALL JUMP", "CIRCLE   TUCK AND DIVE", "RIGHT STICK   TURN",
        "TRIANGLE   NEXT ROUTE", "SQUARE   COMFORT VIEW", "R3   RECENTRE     OPTIONS   RESET", "", "STEP OFF. FOLLOW THE HOOPS."};
    static const char *touch[] = {"LINEFALL", "", "TRIGGER   HOLD TO FIRE AND HANG ON", "GRIP   REEL IN", "PULL WITH YOUR ARM TO SWING HARDER",
        "LEFT STICK   RUN / STEER", "PUSH INTO A WALL TO RUN ON IT", "A   JUMP / WALL JUMP", "B   TUCK AND DIVE", "RIGHT STICK   TURN",
        "X   NEXT ROUTE     Y   COMFORT VIEW", "PRESS RIGHT STICK   RECENTRE", "PRESS LEFT STICK   RESET", "STEP OFF. FOLLOW THE HOOPS."};
    V3 at = spawn + V3{0, 3.1f, -7};
    box(at + V3{0, -1.05f, -.08f}, {}, {2.75f, 1.75f, .05f}, 0x20262c);
    for (int i = 0; i < 14; i++) label(at + V3{0, .45f - i * .235f, 0}, {}, i ? .0195f : .042f, i == 0 || i == 13 ? kOrange : kWhite, (touchBoard ? touch : pad)[i]);
}

const std::vector<Quad> &Game::scene() {
    q.clear();
    drawTraffic(); drawRings(); drawBoard(); drawWind(); drawCables(); if (!meshHands) drawHands(); drawHud();
    return q;
}
