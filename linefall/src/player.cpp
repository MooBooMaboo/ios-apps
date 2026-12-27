#include "player.h"

void Player::reset(V3 p) {
    Tuning t = tune;
    *this = Player();
    tune = t;
    pos = p;
}

// Straight where you point if that is a useful hold; otherwise the best one in a cone around it.
bool Player::findAnchor(const City &c, V3 from, V3 dir, Hit &best) const {
    Hit h;
    if (c.raycast(from, dir, tune.range, h) && h.p.y > pos.y + 3 && h.t > 5) { best = h; return true; }
    V3 right = norm(cross(dir, {0, 1, 0}));
    if (len2(right) < .5f) right = {1, 0, 0};
    V3 up = cross(right, dir);
    float bestScore = -1;
    for (int ring = 1; ring <= 4; ring++)
        for (int k = 0; k < 10; k++) {
            float a = k * .62832f + ring * .3f, r = ring * .15f;
            V3 d = norm(dir + right * (cosf(a) * r) + up * (sinf(a) * r + .05f));
            if (!c.raycast(from, d, tune.range, h) || h.t < 8) continue;
            float gain = h.p.y - pos.y;
            if (gain < 4) continue;
            float score = 1.2f - r + .5f * clampf(gain / h.t, 0, .8f) - .006f * fabsf(h.t - 42);
            if (score > bestScore) { bestScore = score; best = h; }
        }
    return bestScore > 0;
}

// Keep the cable outside buildings: lay it over the edge it was dragged across, and
// lift it off again when the hand swings back.
void Player::wrap(const City &c, Tether &t, V3 hand, V3 prev) {
    while (t.n > 1) {
        V3 a = t.pt[t.n - 2], b = t.pt[t.n - 1];
        if (dot(cross(b - a, hand - b), t.bendAxis[t.n - 1]) > 0) break;
        V3 d = hand - a;
        float l = len(d);
        Hit h;
        if (l > .1f && c.raycast(a, d * (1 / l), l - .05f, h)) break;
        t.n--;
    }
    for (int guard = 0; guard < 2 && t.n < Tether::kMaxBends; guard++) {
        V3 a = t.last(), d = hand - a;
        float l = len(d);
        Hit h;
        if (l < .2f || !c.raycast(a, d * (1 / l), l - .05f, h)) return;
        const Box &b = c.boxes[h.box];
        // The edge that the swept triangle (a, prev, hand) crosses, nearest the new line.
        V3 n = cross(prev - a, hand - a);
        V3 best;
        float bestD = 1e9f;
        const float *L = &b.lo.x, *H = &b.hi.x;
        for (int axis = 0; axis < 3; axis++)
            for (int k = 0; k < 4; k++) {
                int u = (axis + 1) % 3, v = (axis + 2) % 3;
                V3 p, q, out{0, 0, 0};
                float *P = &p.x, *Q = &q.x, *O = &out.x;
                P[axis] = L[axis]; Q[axis] = H[axis];
                P[u] = Q[u] = k & 1 ? H[u] : L[u]; O[u] = k & 1 ? 1.f : -1.f;
                P[v] = Q[v] = k & 2 ? H[v] : L[v]; O[v] = k & 2 ? 1.f : -1.f;
                float dp = dot(n, p - a), dq = dot(n, q - a);
                if (dp * dq > 0 || fabsf(dp - dq) < 1e-9f) continue;
                V3 x = p + (q - p) * (dp / (dp - dq));
                float s = dot(x - a, d) / (l * l);
                if (s < .001f || s > .999f) continue;
                float off = len(x - (a + d * s));
                // it has to be on the side the cable came from
                if (dot(x - (a + d * s), prev - hand) < -1e-4f) continue;
                if (off < bestD) { bestD = off; best = x + out * .03f; }
            }
        if (bestD > 3) return;
        t.pt[t.n] = best;
        t.bendAxis[t.n] = norm(cross(best - a, hand - best));
        if (len2(t.bendAxis[t.n]) < .5f) return;
        t.n++;
    }
}

void Player::updateCable(const City &c, const PlayerInput &in, int i, V3 &force) {
    Tether &t = cable[i];
    V3 hand = pos + in.hand[i];
    bool pressed = in.fire[i] && !heldFire[i];
    heldFire[i] = in.fire[i];
    t.tension = 0;
    if (!in.fire[i]) {
        if (t.state == Tether::Attached) events |= EV_RELEASE;
        t.state = Tether::Idle;
        t.n = 0;
        return;
    }
    if (pressed) {
        Hit h;
        if (findAnchor(c, hand, in.aim[i], h)) {
            t.state = Tether::Flying;
            t.target = h.p + h.n * .04f;
            t.normal = h.n;
            t.fly = 0;
            events |= i ? EV_FIRE_R : EV_FIRE_L;
        } else events |= EV_MISS;
    }
    if (t.state == Tether::Flying) {
        t.fly += tune.headSpeed * kStep;
        V3 d = t.target - hand;
        float l = len(d);
        t.head = hand + d * minf(1, t.fly / maxf(l, .1f));
        if (t.fly < l) return;
        t.state = Tether::Attached;
        t.n = 1;
        t.pt[0] = t.target;
        t.length = l;
        prevHand[i] = hand;
        events |= i ? EV_LATCH_R : EV_LATCH_L;
    }
    if (t.state != Tether::Attached) return;

    wrap(c, t, hand, prevHand[i]);
    prevHand[i] = hand;
    t.head = t.pt[0];
    V3 d = t.last() - hand;
    float freeLen = len(d), path = t.wrapped() + freeLen;
    if (freeLen < .05f) return;
    d = d * (1 / freeLen);

    float k = tune.cableEA / maxf(path, 3);
    float stretch = path - t.length;
    if (stretch > 0) {
        float vr = -dot(vel, d);                          // paying out > 0
        float T = k * stretch + 2 * tune.cableDamping * sqrtf(k * tune.mass) * vr;
        T = maxf(T, 0);
        if (T > tune.clutchForce) {                       // the clutch slips: pay out to hold this load
            T = tune.clutchForce;
            t.length = maxf(t.length, path - T / k);
        }
        t.tension = T;
        force += d * T;
    } else {
        t.length = maxf(path, t.length - tune.slackSpeed * kStep);
    }
    // Winch: a linear motor curve, so it works slower under load and stalls at reelForce.
    if (in.reel[i] && freeLen > 2.2f)
        t.length -= tune.reelSpeed * maxf(0, 1 - t.tension / tune.reelForce) * kStep;
}

bool Player::nearWall(const City &c, float reach, V3 &n) const {
    float r = kRadius + reach, best = r;
    bool any = false;
    c.query(pos - V3{r, .3f, r}, pos + V3{r, .3f, r}, [&](int i) {
        const Box &b = c.boxes[i];
        if (pos.y - .6f > b.hi.y) return;
        V3 q{clampf(pos.x, b.lo.x, b.hi.x), pos.y, clampf(pos.z, b.lo.z, b.hi.z)};
        V3 d = pos - q;
        float l = len(d);
        if (l < best && l > 1e-4f) { best = l; n = d * (1 / l); any = true; }
    });
    return any;
}

void Player::collide(const City &c) {
    for (int it = 0; it < 4; it++) {
        float deep = 0;
        V3 n;
        V3 e{kRadius, kRadius + kSeg, kRadius};
        c.query(pos - e, pos + e, [&](int i) {
            const Box &b = c.boxes[i];
            // closest points between the body's vertical segment and the box
            float sy = clampf(clampf(pos.y, b.lo.y, b.hi.y), pos.y - kSeg, pos.y + kSeg);
            V3 s{pos.x, sy, pos.z};
            V3 q{clampf(s.x, b.lo.x, b.hi.x), clampf(s.y, b.lo.y, b.hi.y), clampf(s.z, b.lo.z, b.hi.z)};
            V3 d = s - q;
            float l = len(d), pen = kRadius - l;
            V3 m;
            if (l > 1e-5f) m = d * (1 / l);
            else {                                        // centre line inside: shortest way out
                float o[5] = {s.x - b.lo.x, b.hi.x - s.x, s.z - b.lo.z, b.hi.z - s.z, b.hi.y - (pos.y - kSeg)};
                static const V3 D[5] = {{-1, 0, 0}, {1, 0, 0}, {0, 0, -1}, {0, 0, 1}, {0, 1, 0}};
                int k = 0;
                for (int j = 1; j < 5; j++) if (o[j] < o[k]) k = j;
                m = D[k];
                pen = o[k] + kRadius;
            }
            if (pen > deep) { deep = pen; n = m; }
        });
        if (c.onLand(pos) && kFeet - pos.y > deep) { deep = kFeet - pos.y; n = {0, 1, 0}; }
        if (deep <= 0) break;
        pos += n * deep;
        float vn = dot(vel, n);
        if (vn < 0) {
            vel -= n * vn;
            impact = maxf(impact, -vn);
        }
        if (n.y > .6f) {
            if (mode != Mode::Ground && -vn > 1.5f) events |= EV_LAND;
            groundGrace = .06f;
        }
    }
}

void Player::step(const City &c, const PlayerInput &in) {
    const float dt = kStep, g = tune.gravity, m = tune.mass;
    impact *= .98f;
    V3 force{0, -m * g, 0};
    float speed = len(vel);
    force -= vel * (speed * (in.dive ? tune.dragTuck : tune.dragSpread));
    for (int i = 0; i < 2; i++) updateCable(c, in, i, force);
    bool taut = cable[0].tension > 50 || cable[1].tension > 50;

    bool jump = in.jump && !heldJump;
    heldJump = in.jump;
    noWall -= dt;
    vault -= dt;
    groundGrace -= dt;

    // -- which surface are the boots on? --
    V3 n;
    Mode was = mode;
    float wish = len(in.move);
    if (groundGrace > 0) mode = Mode::Ground;
    else {
        bool wall = noWall <= 0 && !in.dive && charge > (was == Mode::Wall ? 0 : .25f) && nearWall(c, was == Mode::Wall ? .35f : .2f, n);
        if (wall) {
            V3 vt = vel - n * dot(vel, n);
            wall = dot(vel, n) < 2.5f && (was == Mode::Wall || len(vt) > 2.5f || (wish > .3f && dot(in.move, n) < -.3f));
        }
        if (wall) {
            if (was != Mode::Wall) events |= EV_WALL;
            mode = Mode::Wall;
            wallN = n;
        } else mode = Mode::Air;
    }

    V3 acc = force * (1 / m);
    if (mode == Mode::Ground) {
        airTime = wallTime = 0;
        charge = minf(1, charge + dt * 2.5f);
        V3 v = flat(vel), want = in.move * tune.runSpeed;
        float limit = tune.grip * g;
        // Carried speed runs out gently while you keep running with it.
        if (wish > .2f && len(v) > tune.runSpeed && dot(v, in.move) > 0) {
            want = in.move * (len(v) / maxf(wish, .2f) * wish);
            want = want - v * .15f;
        }
        if (taut) limit *= .3f;
        acc += clampLen((want - v) * 9, limit);
        if (jump) {
            vel.y = maxf(vel.y, 0) + tune.jump;
            groundGrace = 0;
            noWall = .05f;
            events |= EV_JUMP;
            mode = Mode::Air;
        }
    } else if (mode == Mode::Wall) {
        // The boots pull the body onto the wall; everything the feet can do along the wall is
        // friction on that pull. Weight comes out of the same budget, so as the charge fades
        // the run bends into an arc and then a slide.
        wallTime += dt;
        airTime = 0;
        charge = maxf(0, charge - dt / tune.bootSeconds);
        float pull = tune.bootForce * minf(1, charge * 2.5f);
        float press = pull + maxf(0, -dot(force, wallN));
        float budget = tune.wallGrip * press / m;
        acc -= wallN * (pull / m);
        V3 up{0, 1, 0};
        V3 vt = vel - wallN * dot(vel, wallN);
        V3 dir = flat(in.move - wallN * dot(in.move, wallN)) + up * maxf(0, -dot(in.move, wallN));
        V3 a;
        if (wish > .2f && len2(dir) > .01f) {
            dir = norm(dir);
            float along = maxf(tune.wallSpeed, dot(vt, dir) * .998f);
            a = (dir * along - vt) * 5 + up * g;
        } else a = vt * -3 + up * (g * .8f);
        a = clampLen(a, budget);
        float power = dot(a, vt), cap = tune.legPower / m;
        if (power > cap) a = a * (cap / power);
        acc += a;
        if (jump) {
            vel += wallN * 6.5f + up * maxf(0, 5.5f - .3f * maxf(0, vel.y));
            noWall = .35f;
            events |= EV_JUMP;
            mode = Mode::Air;
        }
        vault = .4f;
        if (charge <= 0) noWall = .5f;
    } else {
        wallTime = 0;
        airTime += dt;
        charge = minf(1, charge + dt * .25f);
        acc += in.move * tune.airControl;
        // Ran out over the top edge: step onto the roof.
        if (vault > 0 && vel.y > 0 && noWall <= 0 && dot(in.move, wallN) < -.3f && dot(vel, wallN) > -3)
            acc -= wallN * 22;
    }

    vel += acc * dt;
    pos += vel * dt;
    collide(c);
    if (pos.y < -2) events |= EV_SPLASH;
}
