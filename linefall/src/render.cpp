#include "render.h"
#include <algorithm>
#include <immintrin.h>
#include <string.h>
#include <time.h>

double nowMs() {
    timespec t;
    clock_gettime(CLOCK_MONOTONIC, &t);
    return t.tv_sec * 1e3 + t.tv_nsec * 1e-6;
}

// ---- 8-wide maths ---------------------------------------------------------
struct F { __m256 v; F() {} F(__m256 x) : v(x) {} F(float x) : v(_mm256_set1_ps(x)) {} };
struct I { __m256i v; I() {} I(__m256i x) : v(x) {} I(int x) : v(_mm256_set1_epi32(x)) {} };
static inline F operator+(F a, F b) { return _mm256_add_ps(a.v, b.v); }
static inline F operator-(F a, F b) { return _mm256_sub_ps(a.v, b.v); }
static inline F operator*(F a, F b) { return _mm256_mul_ps(a.v, b.v); }
static inline F operator&(F a, F b) { return _mm256_and_ps(a.v, b.v); }
static inline F operator<(F a, F b) { return _mm256_cmp_ps(a.v, b.v, _CMP_LT_OQ); }
static inline F operator>(F a, F b) { return _mm256_cmp_ps(a.v, b.v, _CMP_GT_OQ); }
static inline F fmin8(F a, F b) { return _mm256_min_ps(a.v, b.v); }
static inline F fmax8(F a, F b) { return _mm256_max_ps(a.v, b.v); }
static inline F sat(F a) { return fmin8(fmax8(a, 0.f), 1.f); }
static inline F floor8(F a) { return _mm256_floor_ps(a.v); }
static inline F abs8(F a) { return _mm256_andnot_ps(_mm256_set1_ps(-0.f), a.v); }
static inline F sel(F m, F a, F b) { return _mm256_blendv_ps(b.v, a.v, m.v); }
static inline F lerp(F a, F b, F t) { return a + (b - a) * t; }
static inline F sqrt8(F a) { return _mm256_sqrt_ps(a.v); }
static inline F rcp(F a) { F r = _mm256_rcp_ps(a.v); return r * (F(2.f) - a * r); }
static inline F rsqrt(F a) { F r = _mm256_rsqrt_ps(a.v); return r * (F(1.5f) - F(.5f) * a * r * r); }
static inline I operator^(I a, I b) { return _mm256_xor_si256(a.v, b.v); }
static inline I operator*(I a, I b) { return _mm256_mullo_epi32(a.v, b.v); }
static inline I shr(I a, int n) { return _mm256_srli_epi32(a.v, n); }
static inline I toI(F a) { return _mm256_cvttps_epi32(a.v); }
static inline F unit(I h) { return F(_mm256_cvtepi32_ps(shr(h, 8).v)) * F(1.f / 16777216.f); }
static inline I hash(I x, I y, I s) {
    I h = x * I(0x27d4eb2d) ^ y * I(0x165667b1) ^ s;
    h = (h ^ shr(h, 15)) * I(0x2c1b3c6d);
    return h ^ shr(h, 13);
}
static inline F smooth(F a, F b, F x) { F t = sat((x - a) * rcp(b - a)); return t * t * (F(3.f) - F(2.f) * t); }
struct C3 { F r, g, b; };
static inline C3 operator*(C3 a, F s) { return {a.r * s, a.g * s, a.b * s}; }
static inline C3 operator+(C3 a, C3 b) { return {a.r + b.r, a.g + b.g, a.b + b.b}; }
static inline C3 lerp(C3 a, C3 b, F t) { return {lerp(a.r, b.r, t), lerp(a.g, b.g, t), lerp(a.b, b.b, t)}; }
static inline C3 c3(V3 c) { return {c.x, c.y, c.z}; }

// Box-filtered pulse train of period 1, on in [a, b]: the exact average over width w,
// so window grids fade to their mean in the distance instead of shimmering.
static inline F pulse(F x, float a, float b, F w) {
    F on(b - a);
    auto integral = [&](F t) { F f = floor8(t); return f * on + fmin8(fmax8(t - f - F(a), 0.f), on); };
    return (integral(x + w * F(.5f)) - integral(x - w * F(.5f))) * rcp(w);
}

// ---- look ------------------------------------------------------------------
static const V3 kSun = norm({-.62f, .24f, -.75f});
static const V3 kSunCol = {1.9f, 1.02f, .52f}, kAmb = {.20f, .27f, .40f};
static const V3 kHorizon = {.62f, .36f, .30f}, kHorizonSun = {1.35f, .70f, .30f}, kZenith = {.035f, .075f, .17f};
static const V3 kWalls[6] = {{.42f, .30f, .24f}, {.30f, .33f, .37f}, {.50f, .45f, .38f},
                             {.20f, .25f, .30f}, {.36f, .22f, .19f}, {.24f, .36f, .37f}};
static const V3 kFlats[6] = {{.5f, .5f, .5f}, {.30f, .31f, .33f}, {.38f, .28f, .22f},
                             {.22f, .30f, .31f}, {.55f, .16f, .08f}, {1.0f, .72f, .40f}};
static V3 srgb(uint32_t c) {
    float r = (c >> 16 & 255) / 255.f, g = (c >> 8 & 255) / 255.f, b = (c & 255) / 255.f;
    return {r * r, g * g, b * b};
}

// ---- threads -----------------------------------------------------------------
void Renderer::init(int w, int h, int workers, int samples) {
    W = w; H = h; S = samples;
    TX = (W + T - 1) / T; TY = (H + T - 1) / T;
    for (auto &e : eyes) { e.bins.resize(TX * TY); e.prims.reserve(16384); }
    nThreads = std::min(workers, 32);
    quit = false;
    pthread_attr_t at;
    pthread_attr_init(&at);
    pthread_attr_setstacksize(&at, 1 << 20);
    for (int i = 0; i < nThreads; i++)
        if (pthread_create(&threads[i], &at, threadMain, this) != 0) { nThreads = i; break; }
    pthread_attr_destroy(&at);
}
void Renderer::shutdown() {
    pthread_mutex_lock(&mu); quit = true; pthread_cond_broadcast(&go); pthread_mutex_unlock(&mu);
    for (int i = 0; i < nThreads; i++) pthread_join(threads[i], nullptr);
    nThreads = 0;
}
void *Renderer::threadMain(void *p) { ((Renderer *)p)->workerLoop(); return nullptr; }
void Renderer::drain() {
    _mm_setcsr(_mm_getcsr() | 0x8040); // flush denormals
    for (;;) {
        int j = nextJob.fetch_add(1, std::memory_order_relaxed);
        if (j >= jobCount) return;
        if (jobKind == 0) setupEye(j);
        else { int e = j / (TX * TY), t = j % (TX * TY); tile(e, t % TX, t / TX); }
    }
}
void Renderer::workerLoop() {
    int seen = 0;
    pthread_mutex_lock(&mu);
    for (;;) {
        while (generation == seen && !quit) pthread_cond_wait(&go, &mu);
        if (quit) break;
        seen = generation;
        pthread_mutex_unlock(&mu);
        drain();
        pthread_mutex_lock(&mu);
        if (--running == 0) pthread_cond_signal(&done);
    }
    pthread_mutex_unlock(&mu);
}
void Renderer::runJobs(int kind, int count) {
    pthread_mutex_lock(&mu);
    jobKind = kind; jobCount = count; nextJob = 0; running = nThreads; generation++;
    pthread_cond_broadcast(&go);
    pthread_mutex_unlock(&mu);
    drain();
    pthread_mutex_lock(&mu);
    while (running) pthread_cond_wait(&done, &mu);
    pthread_mutex_unlock(&mu);
}

// ---- setup --------------------------------------------------------------------
struct D3 { double x, y, z; };
static inline D3 dcross(D3 a, D3 b) { return {a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x}; }
static inline double ddot(D3 a, D3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
static inline void put(float o[3], D3 a, double s) { o[0] = (float)(a.x * s); o[1] = (float)(a.y * s); o[2] = (float)(a.z * s); }

// Homogeneous rasterisation: edges and attributes are planes through the eye, so faces that
// pass behind the viewer need no clipping (they do, constantly, when you run on walls).
void Renderer::addQuad(Eye &E, const Quad &q, const float R[9]) {
    const EyeView &v = E.view;
    float facing = dot(q.n, v.pos - q.p[0]);
    if (!q.twoSided && facing <= 0) return;
    const float sx = W / (v.tl + v.tr), sy = H / (v.tt + v.tb), kNear = .06f;
    D3 h[4];
    float wmin = 1e9f, wmax = -1e9f;
    for (int i = 0; i < 4; i++) {
        V3 d = q.p[i] - v.pos;
        float x = R[0] * d.x + R[1] * d.y + R[2] * d.z, y = R[3] * d.x + R[4] * d.y + R[5] * d.z;
        float w = -(R[6] * d.x + R[7] * d.y + R[8] * d.z);
        h[i] = {((double)x + (double)v.tl * w) * sx, ((double)v.tt * w - y) * sy, w};
        wmin = minf(wmin, w); wmax = maxf(wmax, w);
    }
    if (wmax < kNear) return;
    float bx0 = 1e9f, by0 = 1e9f, bx1 = -1e9f, by1 = -1e9f;
    for (int i = 0; i < 4; i++) {
        const D3 &a = h[i], &b = h[(i + 1) & 3];
        auto grow = [&](double X, double Y, double w) {
            float px = (float)clampf((float)(X / w), -1e6f, 1e6f), py = (float)clampf((float)(Y / w), -1e6f, 1e6f);
            bx0 = minf(bx0, px); bx1 = maxf(bx1, px); by0 = minf(by0, py); by1 = maxf(by1, py);
        };
        if (a.z >= kNear) grow(a.x, a.y, a.z);
        if ((a.z < kNear) != (b.z < kNear)) {
            double t = (kNear - a.z) / (b.z - a.z);
            grow(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, kNear);
        }
    }
    Prim p;
    p.x0 = std::max(0, (int)floorf(bx0 - 1)); p.y0 = std::max(0, (int)floorf(by0 - 1));
    p.x1 = std::min(W - 1, (int)ceilf(bx1 + 1)); p.y1 = std::min(H - 1, (int)ceilf(by1 + 1));
    if (p.x0 > p.x1 || p.y0 > p.y1) return;
    D3 c12 = dcross(h[1], h[2]), c20 = dcross(h[2], h[0]), c01 = dcross(h[0], h[1]);
    double det = ddot(h[0], c12);
    if (fabs(det) < 1e-9) return;
    double inv = 1 / det, s = det > 0 ? 1 : -1;
    for (int i = 0; i < 4; i++) {
        D3 c = dcross(h[i], h[(i + 1) & 3]);
        double l = sqrt(c.x * c.x + c.y * c.y);
        put(p.e[i], c, s / (l > 1e-20 ? l : 1)); // normalised to pixels
    }
    auto plane = [&](float o[3], double a, double b, double c) {
        put(o, {a * c12.x + b * c20.x + c * c01.x, a * c12.y + b * c20.y + c * c01.y, a * c12.z + b * c20.z + c * c01.z}, inv);
    };
    plane(p.q, 1, 1, 1);
    plane(p.u, q.uv[0][0], q.uv[1][0], q.uv[2][0]);
    plane(p.v, q.uv[0][1], q.uv[1][1], q.uv[2][1]);
    p.zmax = 1 / maxf(wmin, kNear);
    p.nrm = facing > 0 ? q.n : -q.n;
    p.sun = maxf(0, dot(p.nrm, kSun));
    p.amb = .75f + .25f * p.nrm.y + .12f * p.nrm.x;
    p.mat = q.mat; p.palette = q.palette; p.seed = q.seed;
    p.col = q.mat == M_FACADE ? kWalls[q.palette % 6] : srgb(q.rgb);
    E.prims.push_back(p);
}

static const uint32_t kNoRgb = 0;
static void boxQuads(const Box &b, V3 eye, Quad *out, int &n) {
    n = 0;
    float w = b.hi.x - b.lo.x, d = b.hi.z - b.lo.z;
    auto side = [&](V3 a, V3 c, V3 nn, float width) {
        Quad &q = out[n++];
        q.p[0] = {a.x, b.lo.y, a.z}; q.p[1] = {c.x, b.lo.y, c.z}; q.p[2] = {c.x, b.hi.y, c.z}; q.p[3] = {a.x, b.hi.y, a.z};
        float uv[4][2] = {{0, b.lo.y}, {width, b.lo.y}, {width, b.hi.y}, {0, b.hi.y}};
        memcpy(q.uv, uv, sizeof uv);
        q.n = nn; q.mat = b.side; q.palette = b.palette; q.seed = b.seed + (uint32_t)(nn.x * 7 + nn.z * 13); q.rgb = kNoRgb;
    };
    if (eye.x < b.lo.x) side({b.lo.x, 0, b.lo.z}, {b.lo.x, 0, b.hi.z}, {-1, 0, 0}, d);
    if (eye.x > b.hi.x) side({b.hi.x, 0, b.hi.z}, {b.hi.x, 0, b.lo.z}, {1, 0, 0}, d);
    if (eye.z < b.lo.z) side({b.hi.x, 0, b.lo.z}, {b.lo.x, 0, b.lo.z}, {0, 0, -1}, w);
    if (eye.z > b.hi.z) side({b.lo.x, 0, b.hi.z}, {b.hi.x, 0, b.hi.z}, {0, 0, 1}, w);
    if (eye.y > b.hi.y || (eye.y < b.lo.y && b.lo.y > 0)) {
        bool top = eye.y > b.hi.y;
        float y = top ? b.hi.y : b.lo.y;
        Quad &q = out[n++];
        q.p[0] = {b.lo.x, y, b.lo.z}; q.p[1] = {b.lo.x, y, b.hi.z}; q.p[2] = {b.hi.x, y, b.hi.z}; q.p[3] = {b.hi.x, y, b.lo.z};
        float uv[4][2] = {{0, 0}, {0, d}, {w, d}, {w, 0}};
        memcpy(q.uv, uv, sizeof uv);
        q.n = {0, top ? 1.f : -1.f, 0}; q.mat = b.side == M_FACADE ? M_ROOF : b.side; q.palette = b.palette; q.seed = b.seed; q.rgb = kNoRgb;
    }
}

void Renderer::setupEye(int ei) {
    Eye &E = eyes[ei];
    E.prims.clear();
    for (auto &b : E.bins) b.clear();
    const EyeView &v = E.view;
    V3 r = rotate(v.rot, {1, 0, 0}), u = rotate(v.rot, {0, 1, 0}), b = rotate(v.rot, {0, 0, 1});
    const float R[9] = {r.x, r.y, r.z, u.x, u.y, u.z, b.x, b.y, b.z};
    // Frustum side planes through the eye.
    V3 f = -b, pl[4] = {norm(r + f * v.tl), norm(-r + f * v.tr), norm(-u + f * v.tt), norm(u + f * v.tb)};
    auto visible = [&](V3 lo, V3 hi) {
        V3 c = (lo + hi) * .5f - v.pos, e = (hi - lo) * .5f;
        for (V3 n : pl)
            if (dot(n, c) + fabsf(n.x) * e.x + fabsf(n.y) * e.y + fabsf(n.z) * e.z < 0) return false;
        return true;
    };
    Quad q[5];
    int n;
    for (const Box &bx : city->boxes) {
        if (!visible(bx.lo, bx.hi)) continue;
        boxQuads(bx, v.pos, q, n);
        for (int i = 0; i < n; i++) {
            if (q[i].mat == M_FLAT) {
                q[i].rgb = 0;
                size_t was = E.prims.size();
                addQuad(E, q[i], R);
                if (E.prims.size() > was) E.prims.back().col = kFlats[bx.palette % 6];
                if (E.prims.size() > was && bx.palette == 5) E.prims.back().mat = M_GLOW;
            } else addQuad(E, q[i], R);
        }
    }
    auto ground = [&](float half, float y, Material m) {
        Quad g;
        g.p[0] = {-half, y, -half}; g.p[1] = {-half, y, half}; g.p[2] = {half, y, half}; g.p[3] = {half, y, -half};
        for (int i = 0; i < 4; i++) { g.uv[i][0] = g.p[i].x; g.uv[i][1] = g.p[i].z; }
        g.n = {0, 1, 0}; g.mat = m;
        addQuad(E, g, R);
    };
    ground(City::kHalf, 0, M_GROUND);
    ground(6000, -2.5f, M_WATER);
    for (const Quad &d : *dyn) addQuad(E, d, R);
    // Near to far, so hidden faces are rejected whole.
    std::vector<uint32_t> order(E.prims.size());
    for (size_t i = 0; i < order.size(); i++) order[i] = (uint32_t)i;
    std::sort(order.begin(), order.end(), [&](uint32_t a, uint32_t c) { return E.prims[a].zmax > E.prims[c].zmax; });
    for (uint32_t i : order) {
        const Prim &p = E.prims[i];
        for (int ty = p.y0 / T; ty <= p.y1 / T; ty++)
            for (int tx = p.x0 / T; tx <= p.x1 / T; tx++) {
                float cx = tx * T + T * .5f, cy = ty * T + T * .5f, hs = T * .5f + 1;
                bool out = false;
                for (int k = 0; k < 4 && !out; k++)
                    out = p.e[k][0] * cx + p.e[k][1] * cy + p.e[k][2] + (fabsf(p.e[k][0]) + fabsf(p.e[k][1])) * hs < 0;
                if (!out) E.bins[ty * TX + tx].push_back(i);
            }
    }
}

// ---- pixels ---------------------------------------------------------------------
struct Px { F dx, dy, dz, invLen; }; // world view ray (not normalised: dot with forward = 1)

static inline F fpow5(F x) { F x2 = x * x; return x2 * x2 * x; }
static inline C3 skyColor(F x, F y, F z, float disc = 1) {     // unit direction
    F up = sat(y), s = sat(x * F(kSun.x) + y * F(kSun.y) + z * F(kSun.z));
    F s2 = s * s, s4 = s2 * s2, s8 = s4 * s4, s32 = s8 * s8 * s8 * s8, s256 = s32 * s32 * s32 * s32 * s32 * s32 * s32 * s32;
    F h = F(1.f) - up, h2 = h * h, h6 = h2 * h2 * h2;
    C3 c = lerp(c3(kZenith), lerp(c3(kHorizon), c3(kHorizonSun), s4 * s2), h6);
    return c + C3{F(.55f), F(.30f), F(.12f)} * (s32 * F(disc)) + C3{F(5.f), F(3.4f), F(2.f)} * (s256 * s256 * F(disc));
}
static inline C3 fogColor(F x, F z) {
    F s = sat((x * F(kSun.x) + z * F(kSun.z)) * F(1.03f));
    F s2 = s * s;
    return lerp(C3{F(.40f), F(.27f), F(.27f)}, C3{F(1.05f), F(.56f), F(.27f)}, s2 * s2 * s2);
}

static C3 shade(const Renderer::Prim &p, F X, F Y, const Px &ray, V3 eye, float time) {
    F q = F(p.q[0]) * X + F(p.q[1]) * Y + F(p.q[2]);
    F w = rcp(fmax8(q, 1e-7f));
    F u = (F(p.u[0]) * X + F(p.u[1]) * Y + F(p.u[2])) * w, v = (F(p.v[0]) * X + F(p.v[1]) * Y + F(p.v[2])) * w;
    F fu = (abs8(F(p.u[0]) - u * F(p.q[0])) + abs8(F(p.u[1]) - u * F(p.q[1]))) * w + F(1e-4f);
    F fv = (abs8(F(p.v[0]) - v * F(p.q[0])) + abs8(F(p.v[1]) - v * F(p.q[1]))) * w + F(1e-4f);
    F len = rcp(ray.invLen), dist = w * len;
    F nx = ray.dx * ray.invLen, ny = ray.dy * ray.invLen, nz = ray.dz * ray.invLen;
    F wy = F(eye.y) + ray.dy * w;
    // The sun is low: streets are in shade, the upper city is lit.
    F lit = smooth(F(22.f), F(58.f), wy) * F(p.sun);
    F occl = F(.42f) + F(.58f) * sat(wy * F(1 / 45.f));
    C3 light = C3{F(kSunCol.x), F(kSunCol.y), F(kSunCol.z)} * lit + C3{F(kAmb.x), F(kAmb.y), F(kAmb.z)} * (occl * F(p.amb * 1.9f));
    C3 c;
    switch (p.mat) {
    case M_FACADE: {
        Rng r(p.seed & ~15u);
        const float bay = 2.4f + 1.6f * r.f(), floorH = 3.6f;
        const bool ribbon = p.palette == 3 || p.palette == 5;
        F cu = u * F(1 / bay), cv = v * F(1 / floorH), du = fu * F(1 / bay), dv = fv * F(1 / floorH);
        F win = pulse(cv, ribbon ? .20f : .26f, .84f, dv) * pulse(cu, ribbon ? .03f : .20f, ribbon ? .97f : .80f, du);
        I cell = hash(toI(floor8(cu) + F(4096.f)), toI(floor8(cv)), I((int)p.seed));
        F rnd = unit(cell), rnd2 = unit(cell * I(0x5bd1e995));
        F far = sat(fmax8(du, dv) * F(1.6f) - F(.35f));                 // cells melt into their average
        F on = lerp(sel(rnd < F(.24f), F(.35f) + rnd2 * F(.9f), 0.f), F(.19f), far);
        // glass mirrors the sky
        F nd = nx * F(p.nrm.x) + nz * F(p.nrm.z);
        F ry = ny, rx = nx - F(2 * p.nrm.x) * nd, rz = nz - F(2 * p.nrm.z) * nd;
        F fres = F(.10f) + F(.75f) * fpow5(F(1.f) - sat(abs8(nd)));
        C3 refl = skyColor(rx, abs8(ry), rz, .3f);
        C3 glass = C3{F(.018f), F(.026f), F(.034f)} + C3{fmin8(refl.r, 1.6f), fmin8(refl.g, 1.6f), fmin8(refl.b, 1.6f)} * (fres * occl);
        glass = glass + lerp(C3{F(1.25f), F(.74f), F(.33f)}, C3{F(.75f), F(.85f), F(.95f)}, sel(rnd2 > F(.8f), 1.f, 0.f)) * on;
        // slab lines and a little staining
        F slab = pulse(cv, .0f, .07f, dv);
        F tone = F(1.f) - slab * F(.35f) + (rnd2 - F(.5f)) * F(.10f) * (F(1.f) - far);
        C3 wall = C3{F(p.col.x) * light.r, F(p.col.y) * light.g, F(p.col.z) * light.b} * tone;
        // Close detail for wall running: courses, joints and window frames, each fading out on its own.
        F course = floor8(v * F(1 / .30f));
        F joint = pulse(v * F(1 / .30f), 0, .07f, fv * F(1 / .30f)) +
                  pulse(u * F(1 / .92f) + course * F(.5f), 0, .022f, fu * F(1 / .92f));
        F block = unit(hash(toI(floor8(u * F(1 / .92f) + course * F(.5f)) + F(4096.f)), toI(course), I(77)));
        F near1 = sat(F(1.3f) - fmax8(fu, fv) * F(9.f));
        wall = wall * ((F(1.f) - sat(joint) * F(.38f)) * (F(1.f) + (block - F(.5f)) * F(.22f) * near1));
        F frame = pulse(cv, ribbon ? .17f : .235f, .865f, dv) * pulse(cu, ribbon ? .0f : .175f, ribbon ? 1.f : .825f, du);
        F mull = pulse(cu, .488f, .512f, du);
        wall = lerp(wall, light * F(.16f), sat(frame));
        c = lerp(wall, glass, win * (F(1.f) - mull));
        break;
    }
    case M_ROOF: {
        F seam = pulse(u * F(.25f), 0, .03f, fu * F(.25f)) + pulse(v * F(.25f), 0, .03f, fv * F(.25f));
        F a = F(.20f) * (F(1.f) - F(.4f) * sat(seam));
        c = C3{a * light.r, a * light.g, a * F(1.05f) * light.b};
        break;
    }
    case M_GROUND: {
        const float P = City::kPitch, half = (City::kPitch - City::kBlock) * .5f;
        // distance from the street centre lines
        auto street = [&](F x) { F t = x * F(1 / P); return abs8(t - floor8(t) - F(.0f)); };
        F sx = street(u) , sz = street(v);
        sx = abs8(sx - F(.0f)) * F(P); sz = abs8(sz - F(.0f)) * F(P);
        // kBlocks is odd: block centres at k*P, streets at (k+.5)*P
        sx = abs8(sx - F(P * .5f)); sz = abs8(sz - F(P * .5f));
        F aw = fmax8(fu, fv) + F(.02f), ia = rcp(aw);
        F roadX = sat((F(half - 3.2f) - sx) * ia + F(.5f)), roadZ = sat((F(half - 3.2f) - sz) * ia + F(.5f));
        F road = fmax8(roadX, roadZ), cross = roadX * roadZ;
        F dashZ = pulse(v * F(1 / 7.f), 0, .45f, fv * F(1 / 7.f)), dashX = pulse(u * F(1 / 7.f), 0, .45f, fu * F(1 / 7.f));
        auto line = [&](F d, float at, float wd) { return sat((F(wd) - abs8(d - F(at))) * ia + F(.5f)) * sat(F(wd * 3) * ia); };
        F marks = (line(sx, 0, .10f) * (F(1.f) - roadZ)) + (line(sz, 0, .10f) * (F(1.f) - roadX)) +
                  line(sx, 3.7f, .07f) * dashZ * (F(1.f) - roadZ) + line(sz, 3.7f, .07f) * dashX * (F(1.f) - roadX);
        // zebra crossings at the mouths of the junctions
        F zx = sat((F(1.4f) - abs8(sz - F(half - .6f))) * ia + F(.5f)) * roadX * pulse(u * F(1 / 1.3f), 0, .5f, fu * F(1 / 1.3f));
        F zz = sat((F(1.4f) - abs8(sx - F(half - .6f))) * ia + F(.5f)) * roadZ * pulse(v * F(1 / 1.3f), 0, .5f, fv * F(1 / 1.3f));
        marks = sat(marks * (F(1.f) - cross) + (zx + zz) * (F(1.f) - cross));
        F slabs = pulse(u * F(.5f), 0, .03f, fu * F(.5f)) + pulse(v * F(.5f), 0, .03f, fv * F(.5f));
        F pave = F(.30f) * (F(1.f) - F(.3f) * sat(slabs));
        F a = lerp(pave, F(.075f), road);
        c = C3{a * light.r, a * light.g, a * F(1.08f) * light.b} + C3{F(.55f), F(.5f), F(.42f)} * (marks * F(.45f));
        // wet asphalt: a stretched reflection of the sky, and pools of street light
        F fr = F(.04f) + F(.55f) * fpow5(F(1.f) - sat(abs8(ny)));
        C3 sky = skyColor(nx, abs8(ny), nz, 0);
        c = c + C3{fmin8(sky.r, 1.5f), fmin8(sky.g, 1.5f), fmin8(sky.b, 1.5f)} * (fr * lerp(F(.15f), F(.55f), road));
        F lx = abs8(u * F(1 / 19.f) - floor8(u * F(1 / 19.f)) - F(.5f)) * F(19.f), lz = abs8(v * F(1 / 19.f) - floor8(v * F(1 / 19.f)) - F(.5f)) * F(19.f);
        F ex = sx - F(half - 2.f), ez = sz - F(half - 2.f);
        F pool = rcp(F(1.f) + (ex * ex + lz * lz) * F(.10f)) + rcp(F(1.f) + (ez * ez + lx * lx) * F(.10f));
        c = c + C3{F(1.f), F(.62f), F(.27f)} * (pool * (F(.05f) + a * F(1.5f)));
        break;
    }
    case M_WATER: {
        F rip = pulse(u * F(.05f) + v * F(.021f) + F(time * .05f), 0, .5f, (fu + fv) * F(.05f)) - F(.5f);
        F t2 = pulse(v * F(.083f) - u * F(.03f) - F(time * .07f), 0, .5f, (fu + fv) * F(.083f)) - F(.5f);
        F yy = sat(abs8(ny) + (rip + t2) * F(.05f));
        C3 sky = skyColor(nx, yy, nz);
        F fr = F(.05f) + F(.85f) * fpow5(F(1.f) - sat(abs8(ny)));
        c = C3{F(.012f), F(.03f), F(.045f)} + C3{fmin8(sky.r, 2.f), fmin8(sky.g, 2.f), fmin8(sky.b, 2.f)} * fr;
        break;
    }
    case M_FLAT:
        c = C3{F(p.col.x) * light.r, F(p.col.y) * light.g, F(p.col.z) * light.b};
        break;
    case M_GLOW:
        c = c3(p.col * 1.35f);
        break;
    }
    // Aerial perspective, thicker near the ground.
    F k = dist * (p.mat == M_GLOW ? F(.0008f) : F(.0015f));
    F keep = rcp(F(1.f) + k + k * k * F(.5f) + k * k * k * F(.18f));
    return lerp(fogColor(nx, nz), c, keep);
}

static const float kOff2[2][2] = {{.25f, .75f}, {.75f, .25f}}; // two samples on the diagonal
static const float kOff4[4][2] = {{.375f, .125f}, {.875f, .375f}, {.125f, .625f}, {.625f, .875f}};
static const float kOff1[1][2] = {{.5f, .5f}};

void Renderer::tile(int ei, int tx, int ty) {
    Eye &E = eyes[ei];
    const EyeView &V = E.view;
    alignas(32) float zb[4][T * T];
    alignas(32) uint32_t id[4][T * T];
    const float (*off)[2] = S == 4 ? kOff4 : S == 2 ? kOff2 : kOff1;
    const F ramp = _mm256_setr_ps(0, 1, 2, 3, 4, 5, 6, 7);
    const int ox = tx * T, oy = ty * T, w = std::min(T, W - ox), h = std::min(T, H - oy);
    memset(id, 0, sizeof(id[0]) * S);
    memset(zb, 0, sizeof(zb[0]) * S);
    float bz[T / 8][T / 8] = {}; // farthest depth in each 8x8 block

    for (uint32_t pi : E.bins[ty * TX + tx]) {
        const Prim &p = E.prims[pi];
        int bx0 = std::max(p.x0 - ox, 0) >> 3, bx1 = std::min(p.x1 - ox, w - 1) >> 3;
        int by0 = std::max(p.y0 - oy, 0) >> 3, by1 = std::min(p.y1 - oy, h - 1) >> 3;
        for (int by = by0; by <= by1; by++)
            for (int bx = bx0; bx <= bx1; bx++) {
                float cx = ox + bx * 8 + 4.f, cy = oy + by * 8 + 4.f;
                float q = p.q[0] * cx + p.q[1] * cy + p.q[2], qr = (fabsf(p.q[0]) + fabsf(p.q[1])) * 4;
                if (minf(q + qr, p.zmax * 1.0001f) <= bz[by][bx]) continue;
                bool out = false, in = true;
                for (int k = 0; k < 4; k++) {
                    float e = p.e[k][0] * cx + p.e[k][1] * cy + p.e[k][2], r = (fabsf(p.e[k][0]) + fabsf(p.e[k][1])) * 4;
                    if (e < -r) { out = true; break; }
                    if (e < r) in = false;
                }
                if (out) continue;
                F lowest(1e30f);
                for (int s = 0; s < S; s++) {
                    F X = ramp + F(ox + bx * 8 + off[s][0]);
                    for (int y = 0; y < 8; y++) {
                        F Y((float)(oy + by * 8 + y) + off[s][1]);
                        int at = (by * 8 + y) * T + bx * 8;
                        F z = _mm256_load_ps(zb[s] + at);
                        F qq = F(p.q[0]) * X + F(p.q[1]) * Y + F(p.q[2]);
                        F m = (qq > z) & (qq < F(17.f));
                        if (!in)
                            for (int k = 0; k < 4; k++)
                                m = m & F(_mm256_cmp_ps((F(p.e[k][0]) * X + F(p.e[k][1]) * Y + F(p.e[k][2])).v, _mm256_setzero_ps(), _CMP_GE_OQ));
                        z = sel(m, qq, z);
                        _mm256_store_ps(zb[s] + at, z.v);
                        _mm256_maskstore_epi32((int *)id[s] + at, _mm256_castps_si256(m.v), _mm256_set1_epi32((int)pi + 1));
                        lowest = fmin8(lowest, z);
                    }
                }
                alignas(32) float l[8];
                _mm256_store_ps(l, lowest.v);
                float mn = l[0];
                for (int i = 1; i < 8; i++) mn = minf(mn, l[i]);
                bz[by][bx] = mn;
            }
    }

    // Resolve: shade each surface once per pixel, twice only where samples disagree.
    V3 R = rotate(V.rot, {1, 0, 0}), U = rotate(V.rot, {0, 1, 0}), Fw = rotate(V.rot, {0, 0, -1});
    const float kx = (V.tl + V.tr) / W, ky = (V.tt + V.tb) / H;
    V3 D0 = Fw - R * V.tl + U * V.tt, Dx = R * kx, Dy = U * -ky;
    const float invS = 1.f / S;
    // Comfort tunnel: dark towards the edge, measured from the optical axis.
    const float vr = mixf(1.6f, .42f, vig), axX = W * V.tl / (V.tl + V.tr), axY = H * V.tt / (V.tt + V.tb), vs = 1 / (H * .5f);
    for (int y = 0; y < h; y++) {
        F Y((float)(oy + y) + .5f);
        for (int x = 0; x < w; x += 8) {
            F X = ramp + F((float)(ox + x) + .5f);
            Px ray;
            ray.dx = F(D0.x) + F(Dx.x) * X + F(Dy.x) * Y;
            ray.dy = F(D0.y) + F(Dx.y) * X + F(Dy.y) * Y;
            ray.dz = F(D0.z) + F(Dx.z) * X + F(Dy.z) * Y;
            ray.invLen = rsqrt(ray.dx * ray.dx + ray.dy * ray.dy + ray.dz * ray.dz);
            C3 sum{F(0.f), F(0.f), F(0.f)};
            __m256i ids[4];
            uint32_t seen[32];
            int nSeen = 0;
            for (int s = 0; s < S; s++) {
                const uint32_t *row = id[s] + y * T + x;
                ids[s] = _mm256_load_si256((const __m256i *)row);
                __m256i todo = _mm256_set1_epi32(-1);
                for (int k = 0; k < nSeen; k++) todo = _mm256_andnot_si256(_mm256_cmpeq_epi32(ids[s], _mm256_set1_epi32((int)seen[k])), todo);
                int m;
                while ((m = _mm256_movemask_ps(_mm256_castsi256_ps(todo)))) {
                    uint32_t v = row[__builtin_ctz(m)];
                    seen[nSeen++] = v;
                    todo = _mm256_andnot_si256(_mm256_cmpeq_epi32(ids[s], _mm256_set1_epi32((int)v)), todo);
                }
            }
            for (int k = 0; k < nSeen; k++) {
                C3 c = seen[k] ? shade(E.prims[seen[k] - 1], X, Y, ray, V.pos, now)
                               : skyColor(ray.dx * ray.invLen, ray.dy * ray.invLen, ray.dz * ray.invLen);
                // tone map before averaging, so bright edges stay smooth
                auto tone = [](F a) { a = fmax8(a, 0.f); return a * rcp(a * F(.52f) + F(.86f)); };
                c = {tone(c.r), tone(c.g), tone(c.b)};
                __m256i eq = _mm256_set1_epi32((int)seen[k]);
                F cover(0.f);
                for (int s = 0; s < S; s++)
                    cover = cover + F(_mm256_and_ps(_mm256_castsi256_ps(_mm256_cmpeq_epi32(ids[s], eq)), _mm256_set1_ps(invS)));
                sum = sum + c * cover;
            }
            if (vig > .01f) {
                F ex = (X - F(axX)) * F(vs), ey = (Y - F(axY)) * F(vs);
                sum = sum * (F(1.f) - smooth(F(vr), F(vr + .35f), sqrt8(ex * ex + ey * ey)));
            }
            // gamma 2, ordered dither against banding in the sky
            static const float kD[4][8] = {{0, 8, 2, 10, 0, 8, 2, 10}, {12, 4, 14, 6, 12, 4, 14, 6},
                                           {3, 11, 1, 9, 3, 11, 1, 9}, {15, 7, 13, 5, 15, 7, 13, 5}};
            F dith = F(_mm256_loadu_ps(kD[(oy + y) & 3])) * F(1 / 16.f);
            auto enc = [&](F a) { return toI(fmin8(sqrt8(sat(a)) * F(255.f) + dith, 255.f)); };
            I r = enc(sum.r), g = enc(sum.g), b = enc(sum.b);
            __m256i px = _mm256_or_si256(_mm256_or_si256(r.v, _mm256_slli_epi32(g.v, 8)),
                                         _mm256_or_si256(_mm256_slli_epi32(b.v, 16), _mm256_set1_epi32((int)0xff000000)));
            uint32_t *dst = V.pixels + (size_t)(oy + y) * V.stride + ox + x;
            if (x + 8 <= w) _mm256_storeu_si256((__m256i *)dst, px);
            else { alignas(32) uint32_t t[8]; _mm256_store_si256((__m256i *)t, px); memcpy(dst, t, (w - x) * 4); }
        }
    }
}

void Renderer::render(const City &c, const std::vector<Quad> &d, const EyeView e[2], float vignette, float time) {
    city = &c; dyn = &d; vig = clampf(vignette, 0, 1); now = time;
    eyes[0].view = e[0]; eyes[1].view = e[1];
    double t0 = nowMs();
    runJobs(0, 2);
    double t1 = nowMs();
    runJobs(1, 2 * TX * TY);
    stats.quads = (int)(c.boxes.size() * 5 + d.size());
    stats.prims = (int)(eyes[0].prims.size() + eyes[1].prims.size());
    stats.setupMs = (float)(t1 - t0);
    stats.tilesMs = (float)(nowMs() - t1);
}
