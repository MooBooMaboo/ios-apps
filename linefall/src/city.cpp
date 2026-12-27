#include "city.h"

void City::add(V3 lo, V3 hi, Material m, uint8_t pal, uint32_t seed) {
    int id = (int)boxes.size();
    boxes.push_back({lo, hi, m, pal, seed});
    for (int z = cell(lo.z); z <= cell(hi.z); z++)
        for (int x = cell(lo.x); x <= cell(hi.x); x++) grid[z * kCells + x].push_back(id);
}

// A building: podium, one or two setbacks, and things on the roof to grab.
void City::tower(Rng &r, float x0, float z0, float x1, float z1, float h) {
    uint8_t pal = r.next() % 6;
    uint32_t seed = r.next();
    float y = 0, top = h;
    int tiers = h > 95 ? 3 : h > 50 ? 2 : 1;
    for (int t = 0; t < tiers; t++) {
        float y1 = t == tiers - 1 ? top : top * (t == 0 ? r.range(.32f, .5f) : r.range(.68f, .82f));
        add({x0, y, z0}, {x1, y1, z1}, M_FACADE, pal, seed + t);
        y = y1;
        if (t < tiers - 1) {
            float ix = (x1 - x0) * r.range(.07f, .15f), iz = (z1 - z0) * r.range(.07f, .15f);
            x0 += ix; x1 -= ix; z0 += iz; z1 -= iz;
        }
    }
    float w = x1 - x0, d = z1 - z0;
    int props = 1 + r.next() % 3;
    for (int i = 0; i < props; i++) {
        float sx = r.range(2, 4.5f), sz = r.range(2, 4.5f), sy = r.range(1.6f, 4);
        float px = r.range(x0 + 1, maxf(x0 + 1.1f, x1 - sx - 1)), pz = r.range(z0 + 1, maxf(z0 + 1.1f, z1 - sz - 1));
        add({px, y, pz}, {px + sx, y + sy, pz + sz}, M_FLAT, 1 + r.next() % 3, seed);
    }
    if (h > 110) {
        float cx = x0 + w * .5f, cz = z0 + d * .5f, m = r.range(14, 30);
        add({cx - 2.5f, y, cz - 2.5f}, {cx + 2.5f, y + 5, cz + 2.5f}, M_FLAT, 2, seed);
        add({cx - .35f, y + 5, cz - .35f}, {cx + .35f, y + 5 + m, cz + .35f}, M_FLAT, 4, seed);
    }
}

void City::build(uint32_t seed) {
    boxes.clear();
    for (auto &g : grid) g.clear();
    Rng r(seed);
    for (int bz = 0; bz < kBlocks; bz++)
        for (int bx = 0; bx < kBlocks; bx++) {
            float cx = (bx - kBlocks / 2) * kPitch, cz = (bz - kBlocks / 2) * kPitch;
            float dist = sqrtf(cx * cx + cz * cz) / kHalf;
            float core = maxf(0, 1 - dist);
            float hb = 26 + 150 * core * sqrtf(core);
            float a = kBlock * .5f;
            uint32_t kind = r.next() % 10;
            if (bx == kBlocks / 2 && bz == kBlocks / 2) kind = 0; // start tower
            if (kind == 9) {                                       // plaza with light masts
                for (int i = 0; i < 4; i++) {
                    float px = cx + (i & 1 ? 16 : -16), pz = cz + (i & 2 ? 16 : -16);
                    add({px - .5f, 0, pz - .5f}, {px + .5f, 24, pz + .5f}, M_FLAT, 4, 0);
                    add({px - 4, 24, pz - .6f}, {px + 4, 25, pz + .6f}, M_FLAT, 5, 0);
                }
            } else if (kind < 3) {
                tower(r, cx - a, cz - a, cx + a, cz + a, hb * r.range(.95f, 1.35f));
            } else if (kind < 6) {
                float s = r.range(-6, 6), g = 3;
                if (r.next() & 1) {
                    tower(r, cx - a, cz - a, cx + s - g, cz + a, hb * r.range(.6f, 1.2f));
                    tower(r, cx + s + g, cz - a, cx + a, cz + a, hb * r.range(.6f, 1.2f));
                } else {
                    tower(r, cx - a, cz - a, cx + a, cz + s - g, hb * r.range(.6f, 1.2f));
                    tower(r, cx - a, cz + s + g, cx + a, cz + a, hb * r.range(.6f, 1.2f));
                }
            } else {
                float sx = r.range(-5, 5), sz = r.range(-5, 5), g = 2.5f;
                for (int i = 0; i < 4; i++)
                    tower(r, i & 1 ? cx + sx + g : cx - a, i & 2 ? cz + sz + g : cz - a,
                          i & 1 ? cx + a : cx + sx - g, i & 2 ? cz + a : cz + sz - g, hb * r.range(.5f, 1.15f));
            }
        }
    // Sky bridges: beams across streets, where both sides are tall enough.
    for (int i = 0; i < 70; i++) {
        int bx = r.next() % (kBlocks - 1), bz = r.next() % kBlocks;
        float s = street(bx), c = (bz - kBlocks / 2) * kPitch + r.range(-18, 18), y = r.range(18, 70);
        bool alongX = r.next() & 1;
        float hw = (kPitch - kBlock) * .5f;
        V3 a = alongX ? V3{s - hw - 1, y + 2, c} : V3{c, y + 2, s - hw - 1};
        V3 b = alongX ? V3{s + hw + 1, y + 2, c} : V3{c, y + 2, s + hw + 1};
        int hits = 0;
        query(a, a, [&](int k) { hits |= boxes[k].side == M_FACADE ? 1 : 0; });
        query(b, b, [&](int k) { hits |= boxes[k].side == M_FACADE ? 2 : 0; });
        if (hits != 3) continue;
        if (alongX) add({s - hw - .1f, y, c - 2}, {s + hw + .1f, y + 3.5f, c + 2}, M_FACADE, 5, r.next());
        else add({c - 2, y, s - hw - .1f}, {c + 2, y + 3.5f, s + hw + .1f}, M_FACADE, 5, r.next());
    }
}

static bool rayBox(V3 o, V3 d, const Box &b, float maxT, float &t, V3 &n) {
    float t0 = 0, t1 = maxT;
    int axis = -1;
    const float *O = &o.x, *D = &d.x, *L = &b.lo.x, *H = &b.hi.x;
    for (int i = 0; i < 3; i++) {
        if (fabsf(D[i]) < 1e-9f) {
            if (O[i] < L[i] || O[i] > H[i]) return false;
            continue;
        }
        float inv = 1 / D[i], a = (L[i] - O[i]) * inv, c = (H[i] - O[i]) * inv;
        if (a > c) { float s = a; a = c; c = s; }
        if (a > t0) { t0 = a; axis = i; }
        if (c < t1) t1 = c;
        if (t0 > t1) return false;
    }
    if (axis < 0) return false; // starts inside
    t = t0;
    n = {0, 0, 0};
    (&n.x)[axis] = D[axis] > 0 ? -1.f : 1.f;
    return true;
}

bool City::raycast(V3 o, V3 d, float maxT, Hit &h) const {
    h.t = maxT;
    h.box = -1;
    // 2D DDA over the grid.
    int cx = cell(o.x), cz = cell(o.z);
    int sx = d.x > 0 ? 1 : -1, sz = d.z > 0 ? 1 : -1;
    float ix = fabsf(d.x) > 1e-9f ? 1 / fabsf(d.x) : 1e30f, iz = fabsf(d.z) > 1e-9f ? 1 / fabsf(d.z) : 1e30f;
    float ex = -kHalf + (cx + (sx > 0)) * kCell, ez = -kHalf + (cz + (sz > 0)) * kCell;
    float tx = ix < 1e29f ? (ex - o.x) * sx * ix : 1e30f, tz = iz < 1e29f ? (ez - o.z) * sz * iz : 1e30f;
    for (;;) {
        for (int i : grid[cz * kCells + cx]) {
            float t; V3 n;
            if (rayBox(o, d, boxes[i], h.t, t, n)) { h.t = t; h.n = n; h.box = i; }
        }
        float tn = minf(tx, tz);
        if (tn > h.t) break;
        if (tx < tz) { cx += sx; tx += kCell * ix; } else { cz += sz; tz += kCell * iz; }
        if (cx < 0 || cz < 0 || cx >= kCells || cz >= kCells) break;
    }
    if (h.box < 0) return false;
    h.p = o + d * h.t;
    return true;
}
