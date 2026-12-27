#include "hands.h"
#include <string.h>

// Everything is built as a right hand (thumb at -x) and mirrored for the left.
struct Chain { V3 j[4]; float r[4]; V3 axis; float bend[3]; };   // joints root to tip, radii, flex axis, full-fist angles

static const Chain *chains() {
    static Chain c[5];
    static bool ready = false;
    if (ready) return c;
    auto finger = [&](Chain &f, V3 root, float splay, float a, float b, float d, float r) {
        V3 dir = rotate(yawQ(-splay) * axisAngle({1, 0, 0}, -.10f), {0, 0, -1});
        f.j[0] = root; f.j[1] = root + dir * a; f.j[2] = f.j[1] + dir * b; f.j[3] = f.j[2] + dir * d;
        f.r[0] = r; f.r[1] = r * .95f; f.r[2] = r * .87f; f.r[3] = r * .76f;
        f.axis = norm(cross({0, 1, 0}, dir));                    // turning about it bends towards the palm
    };
    finger(c[1], {-.0315f, .003f, -.091f}, -.115f, .043f, .026f, .019f, .0104f);
    finger(c[2], {-.0100f, .006f, -.096f}, -.020f, .047f, .030f, .020f, .0107f);
    finger(c[3], {.0115f, .003f, -.091f}, .070f, .044f, .028f, .020f, .0103f);
    finger(c[4], {.0310f, -.003f, -.082f}, .185f, .034f, .021f, .017f, .0092f);
    static const float fold[4][3] = {{1.42f, 1.84f, .58f}, {1.55f, 1.90f, .76f}, {1.55f, 1.95f, .95f}, {1.42f, 1.82f, .64f}};   // tips just press into the palm
    for (int i = 0; i < 4; i++) memcpy(c[i + 1].bend, fold[i], sizeof fold[i]);
    Chain &t = c[0];
    t.j[0] = {-.0230f, -.010f, -.022f}; t.j[1] = {-.0465f, -.0185f, -.053f};
    t.j[2] = {-.0595f, -.0215f, -.080f}; t.j[3] = {-.0665f, -.0225f, -.102f};
    t.r[0] = .0145f; t.r[1] = .0122f; t.r[2] = .0112f; t.r[3] = .0092f;
    t.axis = norm(cross(norm(t.j[2] - t.j[0]), V3{.80f, -.58f, .1f}));   // sweeps across the palm
    t.bend[0] = .66f; t.bend[1] = .62f; t.bend[2] = .42f;
    ready = true;
    return c;
}

// ---- glove: a distance field, meshed with surface nets ------------------------------
static float cone(V3 p, V3 a, V3 b, float ra, float rb) {
    V3 ab = b - a, ap = p - a;
    float t = clampf(dot(ap, ab) / len2(ab), 0, 1);
    return len(ap - ab * t) - mixf(ra, rb, t);
}
static float ellipsoid(V3 p, V3 c, V3 r) {
    V3 q = p - c, k{q.x / r.x, q.y / r.y, q.z / r.z}, g{k.x / r.x, k.y / r.y, k.z / r.z};
    float l = len(k);
    return l < 1e-4f ? -minf(r.x, minf(r.y, r.z)) : l * (l - 1) / len(g);
}
static float smin(float a, float b, float k) {
    float h = maxf(k - fabsf(a - b), 0) / k;
    return minf(a, b) - h * h * k * .25f;
}
static float smooth(float a, float b, float x) { float t = clampf((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }

static float fingerField(const Chain &c, V3 p) {
    float d = 1;
    for (int s = 0; s < 3; s++) {
        float k = cone(p, c.j[s], c.j[s + 1], c.r[s], c.r[s + 1]);
        d = s ? smin(d, k, .0012f) : k;
    }
    // A little fuller at each knuckle and in the middle of each segment on the pad side.
    for (int s = 0; s < 3; s++) {
        V3 dir = norm(c.j[s + 1] - c.j[s]), pad = cross(c.axis, dir);
        float L = len(c.j[s + 1] - c.j[s]), at = dot(p - c.j[s], dir);
        if (s) d -= .00045f * expf(-at * at / (.0050f * .0050f));
        float side = clampf(dot(p - c.j[s], pad) / c.r[s], 0, 1), m = (at - L * .5f) / (L * .36f);
        d -= .0015f * side * expf(-m * m);
    }
    return d;
}
static float palmField(V3 p) {
    const Chain *c = chains();
    static const V3 root[5] = {{}, {-.015f, .000f, -.004f}, {-.005f, .003f, -.002f}, {.006f, .003f, -.002f}, {.016f, .000f, -.004f}};
    float d = 1;
    for (int i = 1; i < 5; i++) {
        float k = cone(p, root[i], c[i].j[0] + V3{0, -.004f, .006f}, .0165f, .0122f);
        d = i > 1 ? smin(d, k, .014f) : k;
    }
    d = smin(d, ellipsoid(p, {-.0235f, -.0125f, -.040f}, {.0175f, .0150f, .032f}), .012f);   // ball of the thumb
    d = smin(d, ellipsoid(p, {.0250f, -.0110f, -.040f}, {.0145f, .0135f, .034f}), .012f);    // heel of the hand
    d = smin(d, ellipsoid(p, {0, -.0085f, -.084f}, {.036f, .0105f, .014f}), .010f);          // pad under the fingers
    // The palm is hollow in the middle.
    float hollow = ellipsoid(p, {.003f, -.0425f, -.058f}, {.020f, .021f, .030f});
    d = -smin(-d, hollow, .024f);
    V3 w = p; w.y *= 1.32f;                                                                  // wrist: an oval
    d = smin(d, cone(w, {0, 0, 0}, {0, 0, .05f}, .0265f, .0290f) * .85f, .016f);
    return d;
}
static float gloveField(V3 p) {
    const Chain *c = chains();
    float palm = palmField(p), d = palm;
    for (int i = 0; i < 5; i++) d = minf(d, smin(palm, fingerField(c[i], p), i ? .0085f : .015f));   // fingers never melt together
    return d;
}

static uint8_t u8(float x) { return (uint8_t)(clampf(x, 0, 1) * 255 + .5f); }
static int8_t i8(float x) { return (int8_t)lrintf(clampf(x, -1, 1) * 127); }
static void setColour(HandVertex &v, uint32_t rgb, float scale = 1) {
    for (int i = 0; i < 3; i++) v.col[i] = u8((rgb >> (16 - 8 * i) & 255) / 255.f * sqrtf(scale));
    v.col[3] = 255;
}
static void setSurface(HandVertex &v, float metal, float gloss, float occl, float glow) {
    v.mat[0] = u8(metal); v.mat[1] = u8(gloss); v.mat[2] = u8(occl); v.mat[3] = u8(glow);
}

static void glove(HandMesh &m) {
    const float h = .0020f;
    const V3 lo{-.088f, -.046f, -.206f}, hi{.060f, .036f, .046f};
    const int nx = (int)((hi.x - lo.x) / h) + 1, ny = (int)((hi.y - lo.y) / h) + 1, nz = (int)((hi.z - lo.z) / h) + 1;
    std::vector<float> f((size_t)nx * ny * nz);
    auto at = [&](int x, int y, int z) -> float & { return f[((size_t)z * ny + y) * nx + x]; };
    for (int z = 0; z < nz; z++)
        for (int y = 0; y < ny; y++)
            for (int x = 0; x < nx; x++) at(x, y, z) = gloveField(lo + V3{x * h, y * h, z * h});
    std::vector<int> id(f.size(), -1);
    const Chain *c = chains();
    const uint32_t base = (uint32_t)m.v.size();
    for (int z = 0; z < nz - 1; z++)
        for (int y = 0; y < ny - 1; y++)
            for (int x = 0; x < nx - 1; x++) {
                float g[8];
                int in = 0;
                for (int k = 0; k < 8; k++) { g[k] = at(x + (k & 1), y + (k >> 1 & 1), z + (k >> 2)); in += g[k] < 0; }
                if (in == 0 || in == 8) continue;
                V3 sum; int n = 0;
                for (int k = 0; k < 8; k++)
                    for (int b = 1; b < 8; b <<= 1) {
                        if (k & b) continue;
                        float a = g[k], e = g[k | b];
                        if ((a < 0) == (e < 0)) continue;
                        float t = a / (a - e);
                        sum += V3{(k & 1) + (b == 1 ? t : 0), (k >> 1 & 1) + (b == 2 ? t : 0), (k >> 2) + (b == 4 ? t : 0)};
                        n++;
                    }
                V3 p = lo + (V3{(float)x, (float)y, (float)z} + sum * (1.f / n)) * h;
                auto normal = [&](V3 q) {
                    const float e = .0009f;
                    return norm(V3{gloveField(q + V3{e, 0, 0}) - gloveField(q - V3{e, 0, 0}), gloveField(q + V3{0, e, 0}) - gloveField(q - V3{0, e, 0}),
                                   gloveField(q + V3{0, 0, e}) - gloveField(q - V3{0, 0, e})});
                };
                V3 nn = normal(p);
                p -= nn * clampf(gloveField(p), -h, h);
                nn = normal(p);
                float occl = 1;
                for (int k = 1; k <= 4; k++) { float r = k * .0035f; occl -= maxf(0, r - gloveField(p + nn * r)) * 26 / k; }
                HandVertex v{};
                v.p[0] = p.x; v.p[1] = p.y; v.p[2] = p.z;
                v.n[0] = i8(nn.x); v.n[1] = i8(nn.y); v.n[2] = i8(nn.z);
                // Which finger, and how far along it.
                int best = 1; float bd = 1;
                for (int i = 0; i < 5; i++) { float d = fingerField(c[i], p); if (d < bd) { bd = d; best = i; } }
                const Chain &q = c[best];
                float s[3];
                for (int i = 0; i < 3; i++) s[i] = dot(p - q.j[i], norm(q.j[i + 1] - q.j[i]));
                float b0 = best ? smooth(-.011f, .009f, s[0]) : smooth(-.002f, .024f, s[0]);
                b0 *= smooth(.013f, .003f, bd);
                float b1 = b0 * smooth(-.007f, .006f, s[1]), b2 = b1 * smooth(-.006f, .005f, s[2]);
                float w[4] = {1 - b0, b0 - b1, b1 - b2, b2};
                int left = 255;
                for (int i = 3; i >= 0; i--) {
                    v.bone[i] = (uint8_t)(i ? best * 3 + i : 0);
                    v.w[i] = (uint8_t)(i ? (int)(w[i] * 255 + .5f) : left);
                    left -= v.w[i];
                }
                // Smooth fields; the shader cuts cloth, leather, piping and rubber along them, sharp at any distance.
                V3 dir = norm(q.j[b1 > .5f ? 2 : 1] - q.j[b1 > .5f ? 1 : 0]);
                V3 back = norm(mix(V3{0, 1, 0}, cross(dir, q.axis), b0));
                float crease = expf(-s[1] * s[1] / (.0022f * .0022f)) * b0 + expf(-s[2] * s[2] / (.0022f * .0022f)) * b1;
                v.col[0] = u8(dot(nn, back) * .5f + .5f);
                v.col[1] = u8((s[2] + .020f) / .060f * smooth(.010f, .004f, bd));
                v.col[2] = u8(clampf(-dot(nn, back), 0, 1) * crease);
                v.col[3] = 0;                                    // marks the glove
                setSurface(v, 0, 0, occl, 0);
                id[((size_t)z * ny + y) * nx + x] = (int)(m.v.size() - base);
                m.v.push_back(v);
            }
    auto cell = [&](int x, int y, int z) { return id[((size_t)z * ny + y) * nx + x]; };
    auto quad = [&](int a, int b, int d, int e, bool flip) {
        if (a < 0 || b < 0 || d < 0 || e < 0) return;
        int t[6] = {a, b, d, a, d, e};
        for (int k = 0; k < 6; k++) m.idx.push_back((uint16_t)(base + t[flip ? 5 - k : k]));
    };
    for (int z = 1; z < nz - 1; z++)
        for (int y = 1; y < ny - 1; y++)
            for (int x = 1; x < nx - 1; x++) {
                bool a = at(x, y, z) < 0;
                if (a != (at(x + 1, y, z) < 0)) quad(cell(x, y - 1, z - 1), cell(x, y, z - 1), cell(x, y, z), cell(x, y - 1, z), !a);
                if (a != (at(x, y + 1, z) < 0)) quad(cell(x - 1, y, z - 1), cell(x - 1, y, z), cell(x, y, z), cell(x, y, z - 1), !a);
                if (a != (at(x, y, z + 1) < 0)) quad(cell(x - 1, y - 1, z), cell(x, y - 1, z), cell(x, y, z), cell(x - 1, y, z), !a);
            }
}

// ---- hard parts ------------------------------------------------------------------------
struct Look { uint32_t rgb; float metal, gloss, glow; int bone; };

static uint16_t emit(HandMesh &m, V3 p, V3 n, const Look &l, float occl = 1) {
    HandVertex v{};
    v.p[0] = p.x; v.p[1] = p.y; v.p[2] = p.z;
    v.n[0] = i8(n.x); v.n[1] = i8(n.y); v.n[2] = i8(n.z);
    setColour(v, l.rgb); setSurface(v, l.metal, l.gloss, occl, l.glow);
    v.bone[0] = (uint8_t)l.bone; v.w[0] = 255;
    m.v.push_back(v);
    return (uint16_t)(m.v.size() - 1);
}
static void tri(HandMesh &m, uint16_t a, uint16_t b, uint16_t c) {     // wound to match the vertex normals
    auto P = [&](uint16_t i) { return V3{m.v[i].p[0], m.v[i].p[1], m.v[i].p[2]}; };
    auto N = [&](uint16_t i) { return V3{(float)m.v[i].n[0], (float)m.v[i].n[1], (float)m.v[i].n[2]}; };
    V3 f = cross(P(b) - P(a), P(c) - P(a));
    if (len2(f) < 1e-18f) return;
    bool ok = dot(f, N(a) + N(b) + N(c)) > 0;
    m.idx.push_back(a); m.idx.push_back(ok ? b : c); m.idx.push_back(ok ? c : b);
}
static void slab(HandMesh &m, V3 c, Quat r, V3 h, float round, const Look &l) {
    float ax[3][8];
    for (int k = 0; k < 3; k++) {
        float e = (&h.x)[k];
        const float in[4] = {0, .32f, .68f, 1};
        for (int i = 0; i < 4; i++) { ax[k][i] = -e + round * in[i]; ax[k][7 - i] = -ax[k][i]; }
    }
    V3 core{h.x - round, h.y - round, h.z - round};
    for (int f = 0; f < 6; f++) {
        int a = f >> 1, b = (a + 1) % 3, d = (a + 2) % 3;
        uint16_t g[8][8];
        for (int i = 0; i < 8; i++)
            for (int j = 0; j < 8; j++) {
                V3 p;
                (&p.x)[a] = f & 1 ? (&h.x)[a] : -(&h.x)[a]; (&p.x)[b] = ax[b][i]; (&p.x)[d] = ax[d][j];
                V3 q{clampf(p.x, -core.x, core.x), clampf(p.y, -core.y, core.y), clampf(p.z, -core.z, core.z)};
                V3 n = norm(p - q);
                g[i][j] = emit(m, c + rotate(r, q + n * round), rotate(r, n), l);
            }
        for (int i = 0; i < 7; i++)
            for (int j = 0; j < 7; j++) { tri(m, g[i][j], g[i + 1][j], g[i + 1][j + 1]); tri(m, g[i][j], g[i + 1][j + 1], g[i][j + 1]); }
    }
}
struct Rim { float r, z; };            // a corner starts a new smoothing group
static void lathe(HandMesh &m, V3 c, Quat r, const Rim *p, int n, float sy, const Look &l, int seg = 32, float occl = 1) {
    for (int k = 0; k + 1 < n; k++) {
        float dr = p[k + 1].r - p[k].r, dz = p[k + 1].z - p[k].z, s = sqrtf(dr * dr + dz * dz);
        if (s < 1e-6f) continue;
        std::vector<uint16_t> ring[2];
        for (int i = 0; i <= seg; i++) {
            float a = i * 6.2831853f / seg, x = cosf(a), y = sinf(a);
            V3 nn = norm(V3{x * dz, y * dz / sy, -dr});
            for (int e = 0; e < 2; e++) ring[e].push_back(emit(m, c + rotate(r, {x * p[k + e].r, y * p[k + e].r * sy, p[k + e].z}), rotate(r, nn), l, occl));
        }
        for (int i = 0; i < seg; i++) { tri(m, ring[0][i], ring[0][i + 1], ring[1][i + 1]); tri(m, ring[0][i], ring[1][i + 1], ring[1][i]); }
    }
}

static void gauntlet(HandMesh &m, uint32_t accent) {
    const Look leather{0x57402f, 0, .30f, 0, 0}, dark{0x23272d, .1f, .45f, 0, 0}, steel{0xc4c9ce, 1, .72f, 0, 0},
        gun{0x59616b, 1, .55f, 0, 0}, shell{0x2f353d, .15f, .62f, 0, 0}, inside{0x0b0c0e, 0, 0, 0, 0}, glow{accent, 0, 0, 1, 0};
    // cuff: a padded leather tube with rolled ends and two straps
    const Rim cuff[] = {{.0285f, .006f}, {.0315f, .0045f}, {.0335f, .007f}, {.0345f, .012f}, {.0355f, .040f}, {.0385f, .092f}, {.0405f, .098f},
                        {.0405f, .103f}, {.0385f, .106f}, {.0350f, .105f}, {.0335f, .098f}};
    lathe(m, {}, {}, cuff, 11, .80f, leather, 40);
    const Rim lining[] = {{.0335f, .098f}, {.0300f, .070f}, {.0001f, .066f}};
    lathe(m, {}, {}, lining, 3, .80f, inside, 40, .3f);
    for (float z : {.0235f, .0810f}) {
        const float r = z < .05f ? .0352f : .0381f;
        const Rim strap[] = {{r, z - .0058f}, {r + .0018f, z - .0048f}, {r + .0018f, z + .0048f}, {r + .0004f, z + .0058f}};
        lathe(m, {}, {}, strap, 4, .80f, dark, 40);
        slab(m, {r * .72f, -r * .60f, z}, axisAngle({0, 0, 1}, .72f), {.0055f, .0065f, .0062f}, .0014f, steel);   // buckle
    }
    // saddle the reel is bolted to
    slab(m, {0, .0300f, .052f}, {}, {.0185f, .0055f, .031f}, .0040f, shell);
    for (int i = 0; i < 4; i++) {
        const Rim bolt[] = {{.0026f, 0}, {.0026f, .0012f}, {.0019f, .0018f}, {.0001f, .0018f}};
        lathe(m, {i & 1 ? .0140f : -.0140f, .0350f, i & 2 ? .0770f : .0270f}, axisAngle({1, 0, 0}, -1.5707963f), bolt, 4, 1, steel, 12);
    }
    // drum with wound cable, turning between two cheeks
    const V3 axle{0, .0505f, .056f};
    const Quat across = axisAngle({0, 1, 0}, 1.5707963f);
    Look wound = steel; wound.bone = 16; wound.gloss = .5f; wound.rgb = 0x9aa1a8;
    std::vector<Rim> coil;
    for (int i = 0; i <= 22; i++) coil.push_back({i & 1 ? .0158f : .0148f, -.0088f + i * .0008f});
    lathe(m, axle, across, coil.data(), (int)coil.size(), 1, wound, 28);
    Look hub = gun; hub.bone = 16;
    for (int s = -1; s <= 1; s += 2) {
        const float q = (float)s;
        const Rim cheek[] = {{.0060f, .0090f * q}, {.0190f, .0090f * q}, {.0202f, .0100f * q}, {.0202f, .0122f * q}, {.0190f, .0132f * q}, {.0060f, .0132f * q}};
        lathe(m, axle, across, cheek, 6, 1, shell, 36);
        const Rim cap[] = {{.0062f, .0130f * q}, {.0062f, .0146f * q}, {.0048f, .0155f * q}, {.0001f, .0155f * q}};
        lathe(m, axle, across, cap, 4, 1, steel, 20);
        const Rim ring[] = {{.0148f, .0134f * q}, {.0148f, .0139f * q}, {.0166f, .0139f * q}, {.0166f, .0134f * q}};
        lathe(m, axle, across, ring, 4, 1, glow, 36);
    }
    for (int i = 0; i < 3; i++) {                               // spokes make the turning visible
        float a = i * 2.0943951f;
        slab(m, axle + V3{0, cosf(a) * .0150f, sinf(a) * .0150f}, axisAngle({1, 0, 0}, a), {.0092f, .0014f, .0016f}, .0006f, hub);
    }
    // launcher: body, barrel, sights, status light
    const size_t swivel = m.v.size();
    slab(m, {0, .0455f, .0225f}, {}, {.0095f, .0085f, .0140f}, .0030f, shell);
    const Rim barrel[] = {{.0075f, -.0115f}, {.0075f, .0110f}, {.0066f, .0130f}, {.0060f, .0190f}, {.0050f, .0197f}, {.0036f, .0190f}, {.0036f, .0120f}, {.0001f, .0120f}};
    lathe(m, {0, .0475f, .0140f}, axisAngle({0, 1, 0}, 3.1415927f), barrel, 8, 1, gun, 24);
    slab(m, {0, .0550f, .0240f}, {}, {.0016f, .0014f, .0100f}, .0006f, glow);
    for (int s = -1; s <= 1; s += 2) slab(m, {s * .0098f, .0455f, .0240f}, {}, {.0006f, .0016f, .0085f}, .0005f, glow);
    for (size_t i = swivel; i < m.v.size(); i++) m.v[i].bone[0] = 17;
    // armour on the back of the hand and on each finger
    slab(m, {0, .0205f, -.050f}, axisAngle({1, 0, 0}, -.055f), {.0205f, .0030f, .0220f}, .0028f, shell);
    slab(m, {0, .0236f, -.050f}, axisAngle({1, 0, 0}, -.055f), {.0030f, .0010f, .0150f}, .0008f, glow);
    const Chain *c = chains();
    for (int i = 1; i < 5; i++) {
        for (int s = 0; s < 2; s++) {
            V3 dir = norm(c[i].j[s + 1] - c[i].j[s]), up = norm(cross(c[i].axis, dir));
            if (up.y < 0) up = -up;
            float L = len(c[i].j[s + 1] - c[i].j[s]);
            Look plate = shell; plate.bone = i * 3 + 1 + s;
            Quat q = yawQ(atan2f(-dir.x, -dir.z)) * axisAngle({1, 0, 0}, asinf(clampf(dir.y, -1, 1)));
            slab(m, c[i].j[s] + dir * (L * (s ? .50f : .52f)) + up * (c[i].r[s] * .93f), q, {c[i].r[s] * .60f, .0019f, L * (s ? .27f : .30f)}, .0017f, plate);
        }
        Look knuckle = gun;
        slab(m, c[i].j[0] + V3{0, c[i].r[0] * .93f, .0035f}, axisAngle({1, 0, 0}, -.12f), {c[i].r[0] * .86f, .0036f, .0092f}, .0034f, knuckle);
    }
}

void buildHand(HandMesh &m, int side) {
    m.v.clear(); m.idx.clear();
    const uint32_t accent = side ? 0x48d8ff : 0xff8a2a;
    glove(m);
    gauntlet(m, accent);
    if (side) return;
    for (HandVertex &v : m.v) { v.p[0] = -v.p[0]; v.n[0] = (int8_t)-v.n[0]; }
    for (size_t i = 0; i + 2 < m.idx.size(); i += 3) { uint16_t t = m.idx[i + 1]; m.idx[i + 1] = m.idx[i + 2]; m.idx[i + 2] = t; }
}

// ---- pose ---------------------------------------------------------------------------------
struct Rigid { Quat q; V3 t; };                                     // x -> q x + t
static Rigid operator*(const Rigid &a, const Rigid &b) { return {a.q * b.q, a.t + rotate(a.q, b.t)}; }
static Rigid about(V3 pivot, Quat q) { return {q, pivot - rotate(q, pivot)}; }

static const V3 kSwivel = {0, .0455f, .0290f}, kMuzzle = {0, .0475f, -.0060f};
static Quat launcherTurn(const HandPose &h) {
    if (len2(h.aim) < .5f) return {};
    const Quat inv{-h.rot.x, -h.rot.y, -h.rot.z, h.rot.w};
    const V3 a = rotate(inv, h.aim);
    const float up = clampf(asinf(clampf(a.y, -1, 1)), -.06f, .85f), side = clampf(atan2f(-a.x, maxf(-a.z, .001f)), -.45f, .45f);
    return yawPitch(side, up);
}
V3 muzzle(const HandPose &h) {
    return h.pos + rotate(h.rot, kSwivel + rotate(launcherTurn(h), kMuzzle - kSwivel) - kPalm);
}

void poseHand(const HandPose &h, int side, Bone out[kHandBones]) {
    const Chain *c = chains();
    const Rigid world{h.rot, h.pos - rotate(h.rot, kPalm)};
    Rigid b[kHandBones];
    b[0] = {};
    b[16] = about({0, .0505f, .056f}, axisAngle({1, 0, 0}, h.spin));
    Quat turn = launcherTurn(h);
    if (!side) { turn.y = -turn.y; turn.z = -turn.z; }              // undone by the mirror below
    b[17] = about(kSwivel, turn);
    for (int i = 0; i < 5; i++) {
        Rigid at{};
        float k = clampf(h.curl[i], 0, 1);
        for (int s = 0; s < 3; s++) {
            Quat q = axisAngle(c[i].axis, c[i].bend[s] * k);
            if (i && s == 0) q = yawQ((i - 2.35f) * .055f * k) * q;     // fingers close up in a fist
            at = at * about(c[i].j[s], q);
            b[i * 3 + 1 + s] = at;
        }
    }
    const float mx = side ? 1.f : -1.f;
    for (int i = 0; i < kHandBones; i++) {
        // Built as a right hand; a left hand is its mirror image, so mirror the motion too.
        Quat q = b[i].q;
        V3 t = b[i].t;
        if (!side) { q.y = -q.y; q.z = -q.z; t.x *= mx; }
        Rigid w = world * Rigid{q, t};
        V3 x = rotate(w.q, {1, 0, 0}), y = rotate(w.q, {0, 1, 0}), z = rotate(w.q, {0, 0, 1});
        const float m[12] = {x.x, y.x, z.x, w.t.x, x.y, y.y, z.y, w.t.y, x.z, y.z, z.z, w.t.z};
        memcpy(out[i].m, m, sizeof m);
    }
}
