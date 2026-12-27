#include "glrender.h"
#include "shaders.h"
#include "../look.h"
#include <EGL/egl.h>
#include <algorithm>
#include <stdio.h>
#include <string.h>
#include <string>

typedef void (*FbMultiview)(GLenum, GLenum, GLuint, GLint, GLint, GLsizei);
typedef void (*FbMsMultiview)(GLenum, GLenum, GLuint, GLint, GLsizei, GLint, GLsizei);
static FbMultiview fbMultiview;
static FbMsMultiview fbMsMultiview;

struct CityVertex { float p[3], uv[2]; int8_t n[4]; uint8_t col[4]; uint32_t seed; float bay; };
struct FlatVertex { float p[3]; int8_t n[4]; uint8_t col[4]; };
struct Frame { float vp[2][16], eye[2][4], axis[2][4], right[2][4], up[2][4], fwd[2][4], tan[2][4], misc[4]; };

static uint8_t root8(float linear) { return (uint8_t)(sqrtf(clampf(linear, 0, 1)) * 255 + .5f); }
static void packNormal(int8_t o[4], V3 n) { o[0] = (int8_t)lrintf(n.x * 127); o[1] = (int8_t)lrintf(n.y * 127); o[2] = (int8_t)lrintf(n.z * 127); o[3] = 0; }
static bool hasExtension(const char *name) {
    GLint n = 0;
    glGetIntegerv(GL_NUM_EXTENSIONS, &n);
    for (int i = 0; i < n; i++) if (!strcmp((const char *)glGetStringi(GL_EXTENSIONS, i), name)) return true;
    return false;
}

bool GlRenderer::build(Program &p, const char *kind, const char *vs, const char *fs) {
    auto vec = [](V3 v) { char b[96]; snprintf(b, sizeof b, "%.7f,%.7f,%.7f", v.x, v.y, v.z); return std::string(b); };
    char num[160];
    snprintf(num, sizeof num, "#define PITCH %.4f\n#define STREETHALF %.4f\n#define BONES %d\n", City::kPitch, (City::kPitch - City::kBlock) * .5f, kHandBones);
    const std::string head = std::string("#version 300 es\n#extension GL_OVR_multiview2 : require\n#define KIND_") + kind + "\n#define VIEW gl_ViewID_OVR\n" + num +
        "#define SUN " + vec(kSun) + "\n#define SUNCOL " + vec(kSunCol) + "\n#define AMB " + vec(kAmb) + "\n#define HORIZON " + vec(kHorizon) +
        "\n#define HORIZONSUN " + vec(kHorizonSun) + "\n#define ZENITH " + vec(kZenith) + "\n";
    p.id = glCreateProgram();
    for (int k = 0; k < 2; k++) {
        GLuint s = glCreateShader(k ? GL_FRAGMENT_SHADER : GL_VERTEX_SHADER);
        const char *src[3] = {head.c_str(), kCommon, k ? fs : vs};
        glShaderSource(s, 3, src, nullptr);
        glCompileShader(s);
        GLint ok = 0;
        glGetShaderiv(s, GL_COMPILE_STATUS, &ok);
        if (!ok) {
            int n = snprintf(error, sizeof error, "%s %s shader: ", kind, k ? "fragment" : "vertex");
            glGetShaderInfoLog(s, (GLsizei)sizeof error - n, nullptr, error + n);
            return false;
        }
        glAttachShader(p.id, s);
        glDeleteShader(s);
    }
    glLinkProgram(p.id);
    GLint ok = 0;
    glGetProgramiv(p.id, GL_LINK_STATUS, &ok);
    if (!ok) {
        int n = snprintf(error, sizeof error, "%s program: ", kind);
        glGetProgramInfoLog(p.id, (GLsizei)sizeof error - n, nullptr, error + n);
        return false;
    }
    glUniformBlockBinding(p.id, glGetUniformBlockIndex(p.id, "Frame"), 0);
    p.bones = glGetUniformLocation(p.id, "uBones");
    p.accent = glGetUniformLocation(p.id, "uAccent");
    return true;
}

static void attribute(int loc, int n, GLenum type, bool normalised, size_t stride, size_t at) {
    glEnableVertexAttribArray(loc);
    glVertexAttribPointer(loc, n, type, normalised, (GLsizei)stride, (const void *)at);
}
static void flatLayout() {
    attribute(0, 3, GL_FLOAT, false, sizeof(FlatVertex), offsetof(FlatVertex, p));
    attribute(2, 3, GL_BYTE, true, sizeof(FlatVertex), offsetof(FlatVertex, n));
    attribute(3, 4, GL_UNSIGNED_BYTE, true, sizeof(FlatVertex), offsetof(FlatVertex, col));
}

void GlRenderer::quads(int n) {              // shared index buffer for lists of quads
    if (n <= quadCap) return;
    quadCap = std::max(n, 16384);
    std::vector<uint32_t> i((size_t)quadCap * 6);
    static const int k[6] = {0, 1, 2, 0, 2, 3};
    for (int q = 0; q < quadCap; q++) for (int j = 0; j < 6; j++) i[q * 6 + j] = q * 4 + k[j];
    glBindVertexArray(0);
    glBindBuffer(GL_ELEMENT_ARRAY_BUFFER, quadIbo);
    glBufferData(GL_ELEMENT_ARRAY_BUFFER, i.size() * 4, i.data(), GL_STATIC_DRAW);
}

bool GlRenderer::init(const City &city, int wantSamples) {
    if (!hasExtension("GL_OVR_multiview2")) { snprintf(error, sizeof error, "the driver has no GL_OVR_multiview2"); return false; }
    fbMultiview = (FbMultiview)eglGetProcAddress("glFramebufferTextureMultiviewOVR");
    fbMsMultiview = hasExtension("GL_OVR_multiview_multisampled_render_to_texture")
        ? (FbMsMultiview)eglGetProcAddress("glFramebufferTextureMultisampleMultiviewOVR") : nullptr;
    if (!fbMultiview) { snprintf(error, sizeof error, "glFramebufferTextureMultiviewOVR is missing"); return false; }
    nSamples = fbMsMultiview ? wantSamples : 1;
    if (!build(facade, "FACADE", kCityVs, kFs) || !build(roof, "ROOF", kCityVs, kFs) || !build(ground, "GROUND", kCityVs, kFs) ||
        !build(water, "WATER", kCityVs, kFs) || !build(flat, "FLAT", kFlatVs, kFs) || !build(hand, "HAND", kHandVs, kFs) ||
        !build(sky, "SKY", kSkyVs, kFs)) return false;

    // The city never changes: every face once, wound to face outwards.
    std::vector<CityVertex> cv;
    std::vector<FlatVertex> fv;
    auto wound = [](const V3 p[4], V3 n, int o[4]) {
        bool ok = dot(cross(p[1] - p[0], p[2] - p[0]), n) > 0;
        for (int i = 0; i < 4; i++) o[i] = ok ? i : 3 - i;
    };
    auto face = [&](const V3 p[4], const float uv[4][2], V3 n, V3 col, bool ribbon, uint32_t seed) {
        int o[4];
        wound(p, n, o);
        Rng r(seed & ~15u);
        const float bay = 2.4f + 1.6f * r.f();
        for (int i = 0; i < 4; i++) {
            const V3 q = p[o[i]];
            CityVertex v{{q.x, q.y, q.z}, {uv[o[i]][0], uv[o[i]][1]}, {}, {root8(col.x), root8(col.y), root8(col.z), (uint8_t)(ribbon ? 255 : 0)}, seed, bay};
            packNormal(v.n, n);
            cv.push_back(v);
        }
    };
    auto flatFace = [&](const V3 p[4], V3 n, V3 col, bool glow) {
        int o[4];
        wound(p, n, o);
        for (int i = 0; i < 4; i++) {
            const V3 q = p[o[i]];
            FlatVertex v{{q.x, q.y, q.z}, {}, {root8(col.x), root8(col.y), root8(col.z), (uint8_t)(glow ? 255 : 0)}};
            packNormal(v.n, n);
            fv.push_back(v);
        }
    };
    for (const Box &b : city.boxes) {
        const V3 l = b.lo, h = b.hi;
        const float w = h.x - l.x, d = h.z - l.z;
        const V3 p[6][4] = {{{l.x, l.y, l.z}, {l.x, l.y, h.z}, {l.x, h.y, h.z}, {l.x, h.y, l.z}}, {{h.x, l.y, h.z}, {h.x, l.y, l.z}, {h.x, h.y, l.z}, {h.x, h.y, h.z}},
                            {{h.x, l.y, l.z}, {l.x, l.y, l.z}, {l.x, h.y, l.z}, {h.x, h.y, l.z}}, {{l.x, l.y, h.z}, {h.x, l.y, h.z}, {h.x, h.y, h.z}, {l.x, h.y, h.z}},
                            {{l.x, h.y, l.z}, {l.x, h.y, h.z}, {h.x, h.y, h.z}, {h.x, h.y, l.z}}, {{l.x, l.y, l.z}, {l.x, l.y, h.z}, {h.x, l.y, h.z}, {h.x, l.y, l.z}}};
        static const V3 n[6] = {{-1, 0, 0}, {1, 0, 0}, {0, 0, -1}, {0, 0, 1}, {0, 1, 0}, {0, -1, 0}};
        const int sides = l.y > 0 ? 6 : 5;   // nobody sees the underside of a box on the ground
        if (b.side != M_FACADE) {
            for (int f = 0; f < sides; f++) flatFace(p[f], n[f], kFlats[b.palette % 6], b.palette == 5);
            continue;
        }
        blocks.push_back({l, h, (int)cv.size(), 4, true});
        for (int f = 0; f < 4; f++) {
            const float wd = f < 2 ? d : w, uv[4][2] = {{0, l.y}, {wd, l.y}, {wd, h.y}, {0, h.y}};
            face(p[f], uv, n[f], kWalls[b.palette % 6], b.palette == 3 || b.palette == 5, b.seed + (uint32_t)(int32_t)(n[f].x * 7 + n[f].z * 13));
        }
        blocks.push_back({l, h, (int)cv.size(), sides - 4, false});
        for (int f = 4; f < sides; f++) {
            const float uv[4][2] = {{0, 0}, {0, d}, {w, d}, {w, 0}};
            face(p[f], uv, n[f], {}, false, b.seed);
        }
    }
    auto plate = [&](float half, float y) {
        const V3 p[4] = {{-half, y, -half}, {-half, y, half}, {half, y, half}, {half, y, -half}};
        float uv[4][2];
        for (int i = 0; i < 4; i++) { uv[i][0] = p[i].x; uv[i][1] = p[i].z; }
        int first = (int)cv.size();
        face(p, uv, {0, 1, 0}, {}, false, 0);
        return first;
    };
    groundFirst = plate(City::kHalf, 0);
    waterFirst = plate(6000, -2.5f);
    flatQuads = (int)fv.size() / 4;

    glGenBuffers(1, &quadIbo);
    quads(16384);
    glGenBuffers(1, &ubo);
    glBindBuffer(GL_UNIFORM_BUFFER, ubo);
    glBufferData(GL_UNIFORM_BUFFER, sizeof(Frame), nullptr, GL_DYNAMIC_DRAW);
    glGenVertexArrays(1, &emptyVao);
    glGenVertexArrays(1, &cityVao); glGenBuffers(1, &cityVbo); glGenBuffers(1, &cityIbo);
    glBindVertexArray(cityVao);
    glBindBuffer(GL_ARRAY_BUFFER, cityVbo);
    glBufferData(GL_ARRAY_BUFFER, cv.size() * sizeof(CityVertex), cv.data(), GL_STATIC_DRAW);
    glBindBuffer(GL_ELEMENT_ARRAY_BUFFER, cityIbo);
    attribute(0, 3, GL_FLOAT, false, sizeof(CityVertex), offsetof(CityVertex, p));
    attribute(1, 2, GL_FLOAT, false, sizeof(CityVertex), offsetof(CityVertex, uv));
    attribute(2, 3, GL_BYTE, true, sizeof(CityVertex), offsetof(CityVertex, n));
    attribute(3, 4, GL_UNSIGNED_BYTE, true, sizeof(CityVertex), offsetof(CityVertex, col));
    glEnableVertexAttribArray(4);
    glVertexAttribIPointer(4, 1, GL_UNSIGNED_INT, sizeof(CityVertex), (const void *)offsetof(CityVertex, seed));
    attribute(5, 1, GL_FLOAT, false, sizeof(CityVertex), offsetof(CityVertex, bay));
    glGenVertexArrays(1, &flatVao); glGenBuffers(1, &flatVbo);
    glBindVertexArray(flatVao);
    glBindBuffer(GL_ARRAY_BUFFER, flatVbo);
    glBufferData(GL_ARRAY_BUFFER, fv.size() * sizeof(FlatVertex), fv.data(), GL_STATIC_DRAW);
    glBindBuffer(GL_ELEMENT_ARRAY_BUFFER, quadIbo);
    flatLayout();
    glGenVertexArrays(1, &dynVao); glGenBuffers(1, &dynVbo);
    glBindVertexArray(dynVao);
    glBindBuffer(GL_ARRAY_BUFFER, dynVbo);
    glBindBuffer(GL_ELEMENT_ARRAY_BUFFER, quadIbo);
    flatLayout();
    glGenVertexArrays(2, handVao); glGenBuffers(2, handVbo); glGenBuffers(2, handIbo);
    for (int s = 0; s < 2; s++) {
        HandMesh m;
        buildHand(m, s);
        handCount[s] = (int)m.idx.size();
        glBindVertexArray(handVao[s]);
        glBindBuffer(GL_ARRAY_BUFFER, handVbo[s]);
        glBufferData(GL_ARRAY_BUFFER, m.v.size() * sizeof(HandVertex), m.v.data(), GL_STATIC_DRAW);
        glBindBuffer(GL_ELEMENT_ARRAY_BUFFER, handIbo[s]);
        glBufferData(GL_ELEMENT_ARRAY_BUFFER, m.idx.size() * 2, m.idx.data(), GL_STATIC_DRAW);
        attribute(0, 3, GL_FLOAT, false, sizeof(HandVertex), offsetof(HandVertex, p));
        attribute(2, 3, GL_BYTE, true, sizeof(HandVertex), offsetof(HandVertex, n));
        attribute(3, 4, GL_UNSIGNED_BYTE, true, sizeof(HandVertex), offsetof(HandVertex, col));
        attribute(4, 4, GL_UNSIGNED_BYTE, true, sizeof(HandVertex), offsetof(HandVertex, mat));
        glEnableVertexAttribArray(5);
        glVertexAttribIPointer(5, 4, GL_UNSIGNED_BYTE, sizeof(HandVertex), (const void *)offsetof(HandVertex, bone));
        attribute(6, 4, GL_UNSIGNED_BYTE, true, sizeof(HandVertex), offsetof(HandVertex, w));
    }
    glBindVertexArray(0);
    if (GLenum e = glGetError()) { snprintf(error, sizeof error, "GL error 0x%x while loading", e); return false; }
    return true;
}

const GlRenderer::Target *GlRenderer::target(GLuint tex, int w, int h) {
    for (Target &t : targets) if (t.tex == tex) return &t;
    Target t{tex, 0, 0, w, h};
    glGenTextures(1, &t.depth);
    glBindTexture(GL_TEXTURE_2D_ARRAY, t.depth);
    glTexStorage3D(GL_TEXTURE_2D_ARRAY, 1, GL_DEPTH_COMPONENT24, w, h, 2);
    glGenFramebuffers(1, &t.fbo);
    glBindFramebuffer(GL_DRAW_FRAMEBUFFER, t.fbo);
    if (nSamples > 1) {
        fbMsMultiview(GL_DRAW_FRAMEBUFFER, GL_COLOR_ATTACHMENT0, tex, 0, nSamples, 0, 2);
        fbMsMultiview(GL_DRAW_FRAMEBUFFER, GL_DEPTH_ATTACHMENT, t.depth, 0, nSamples, 0, 2);
    } else {
        fbMultiview(GL_DRAW_FRAMEBUFFER, GL_COLOR_ATTACHMENT0, tex, 0, 0, 2);
        fbMultiview(GL_DRAW_FRAMEBUFFER, GL_DEPTH_ATTACHMENT, t.depth, 0, 0, 2);
    }
    GLenum s = glCheckFramebufferStatus(GL_DRAW_FRAMEBUFFER);
    if (s != GL_FRAMEBUFFER_COMPLETE) { snprintf(error, sizeof error, "framebuffer 0x%x (%d samples)", s, nSamples); return nullptr; }
    targets.push_back(t);
    return &targets.back();
}

void GlRenderer::render(GLuint tex, int texW, int texH, int w, int h, const EyeView eye[2], const std::vector<Quad> &dyn,
                        const HandDraw hands[2], float vignette, float time) {
    const Target *t = target(tex, texW, texH);
    if (!t) return;

    Frame f{};
    const float kNear = .06f;
    auto put = [](float o[4], V3 v, float a) { o[0] = v.x; o[1] = v.y; o[2] = v.z; o[3] = a; };
    V3 pl[2][4];
    for (int e = 0; e < 2; e++) {
        const EyeView &v = eye[e];
        const V3 r = rotate(v.rot, {1, 0, 0}), u = rotate(v.rot, {0, 1, 0}), b = rotate(v.rot, {0, 0, 1});
        const float sx = 2 / (v.tl + v.tr), sy = 2 / (v.tt + v.tb), ox = (v.tl - v.tr) / (v.tl + v.tr), oy = (v.tb - v.tt) / (v.tt + v.tb);
        // Rows of projection * view, far plane at infinity; positions arrive relative to the eye.
        const V3 X = r * sx - b * ox, Y = u * sy - b * oy, W = -b;
        const float m[16] = {X.x, Y.x, W.x, W.x, X.y, Y.y, W.y, W.y, X.z, Y.z, W.z, W.z, 0, 0, -2 * kNear, 0};
        memcpy(f.vp[e], m, sizeof m);
        put(f.eye[e], v.pos, 0);
        f.axis[e][0] = w * v.tl / (v.tl + v.tr); f.axis[e][1] = h * v.tb / (v.tt + v.tb); f.axis[e][2] = 2.f / h;
        put(f.right[e], r, 0); put(f.up[e], u, 0); put(f.fwd[e], -b, 0);
        f.tan[e][0] = v.tl; f.tan[e][1] = v.tr; f.tan[e][2] = v.tt; f.tan[e][3] = v.tb;
        const V3 fw = -b;
        pl[e][0] = r + fw * v.tl; pl[e][1] = -r + fw * v.tr; pl[e][2] = -u + fw * v.tt; pl[e][3] = u + fw * v.tb;
    }
    f.misc[0] = time; f.misc[1] = clampf(vignette, 0, 1); f.misc[2] = (float)w; f.misc[3] = (float)h;
    glBindBuffer(GL_UNIFORM_BUFFER, ubo);
    glBufferData(GL_UNIFORM_BUFFER, sizeof f, &f, GL_DYNAMIC_DRAW);
    glBindBufferBase(GL_UNIFORM_BUFFER, 0, ubo);

    // City: what either eye can see, near to far.
    auto visible = [&](V3 lo, V3 hi) {
        for (int e = 0; e < 2; e++) {
            const V3 c = (lo + hi) * .5f - eye[e].pos, x = (hi - lo) * .5f;
            bool in = true;
            for (int k = 0; k < 4 && in; k++) {
                const V3 n = pl[e][k];
                in = dot(n, c) + fabsf(n.x) * x.x + fabsf(n.y) * x.y + fabsf(n.z) * x.z >= 0;
            }
            if (in) return true;
        }
        return false;
    };
    static thread_local std::vector<std::pair<float, int>> order;
    order.clear();
    for (size_t i = 0; i < blocks.size(); i++) {
        const Block &b = blocks[i];
        if (!visible(b.lo, b.hi)) continue;
        const V3 p = eye[0].pos, q{clampf(p.x, b.lo.x, b.hi.x), clampf(p.y, b.lo.y, b.hi.y), clampf(p.z, b.lo.z, b.hi.z)};
        order.push_back({len2(p - q), (int)i});
    }
    std::sort(order.begin(), order.end());
    index.clear();
    size_t split = 0;
    for (int pass = 0; pass < 2; pass++) {
        for (const auto &o : order) {
            const Block &b = blocks[o.second];
            if (b.facade != (pass == 0)) continue;
            for (int k = 0; k < b.count; k++) {
                const uint32_t a = (uint32_t)(b.first + k * 4);
                for (uint32_t j : {0u, 1u, 2u, 0u, 2u, 3u}) index.push_back(a + j);
            }
        }
        if (!pass) split = index.size();
    }

    // Moving things: quads, as the CPU renderer draws them.
    dynBytes.resize(dyn.size() * 4 * sizeof(FlatVertex));
    FlatVertex *o = (FlatVertex *)dynBytes.data();
    int nDyn = 0;
    for (const Quad &q : dyn) {
        V3 n = q.n;
        const bool front = dot(n, eye[0].pos - q.p[0]) > 0;
        if (!front && !q.twoSided && dot(n, eye[1].pos - q.p[0]) <= 0) continue;
        if (!front && q.twoSided) n = -n;
        FlatVertex v{};
        packNormal(v.n, n);
        v.col[0] = q.rgb >> 16 & 255; v.col[1] = q.rgb >> 8 & 255; v.col[2] = q.rgb & 255; v.col[3] = q.mat == M_GLOW ? 255 : 0;
        for (int i = 0; i < 4; i++) { v.p[0] = q.p[i].x; v.p[1] = q.p[i].y; v.p[2] = q.p[i].z; *o++ = v; }
        nDyn++;
    }
    quads(nDyn);
    glBindVertexArray(cityVao);
    glBufferData(GL_ELEMENT_ARRAY_BUFFER, index.size() * 4, index.data(), GL_STREAM_DRAW);
    glBindVertexArray(0);
    glBindBuffer(GL_ARRAY_BUFFER, dynVbo);
    glBufferData(GL_ARRAY_BUFFER, (size_t)nDyn * 4 * sizeof(FlatVertex), dynBytes.data(), GL_STREAM_DRAW);

    glBindFramebuffer(GL_DRAW_FRAMEBUFFER, t->fbo);
    glViewport(0, 0, w, h);
    glDisable(GL_SCISSOR_TEST);              // a whole clear is the cheap one on a tiled GPU
    glEnable(GL_DEPTH_TEST);
    glDepthFunc(GL_LESS);
    glDepthMask(GL_TRUE);
    glDisable(GL_BLEND);
    glFrontFace(GL_CCW);
    glCullFace(GL_BACK);
    glClearColor(0, 0, 0, 1);
    glClear(GL_COLOR_BUFFER_BIT | GL_DEPTH_BUFFER_BIT);

    glEnable(GL_CULL_FACE);
    glUseProgram(hand.id);
    for (int s = 0; s < 2; s++) {
        if (!hands[s].show) continue;
        glUniform4fv(hand.bones, kHandBones * 3, hands[s].bones[0].m);
        glUniform3f(hand.accent, s ? .080f : 1.f, s ? .717f : .293f, s ? 1.f : .027f);
        glBindVertexArray(handVao[s]);
        glDrawElements(GL_TRIANGLES, handCount[s], GL_UNSIGNED_SHORT, nullptr);
    }
    glDisable(GL_CULL_FACE);
    glUseProgram(flat.id);
    glBindVertexArray(dynVao);
    glDrawElements(GL_TRIANGLES, nDyn * 6, GL_UNSIGNED_INT, nullptr);
    glEnable(GL_CULL_FACE);
    glBindVertexArray(cityVao);
    glUseProgram(facade.id);
    glDrawElements(GL_TRIANGLES, (GLsizei)split, GL_UNSIGNED_INT, nullptr);
    glUseProgram(roof.id);
    glDrawElements(GL_TRIANGLES, (GLsizei)(index.size() - split), GL_UNSIGNED_INT, (const void *)(split * 4));
    glUseProgram(flat.id);
    glBindVertexArray(flatVao);
    glDrawElements(GL_TRIANGLES, flatQuads * 6, GL_UNSIGNED_INT, nullptr);
    glBindVertexArray(cityVao);
    glUseProgram(ground.id);
    glDrawArrays(GL_TRIANGLE_FAN, groundFirst, 4);
    glUseProgram(water.id);
    glDrawArrays(GL_TRIANGLE_FAN, waterFirst, 4);
    glDepthFunc(GL_LEQUAL);
    glDepthMask(GL_FALSE);
    glUseProgram(sky.id);
    glBindVertexArray(emptyVao);
    glDrawArrays(GL_TRIANGLES, 0, 3);
    glDepthMask(GL_TRUE);
    glBindVertexArray(0);
    const GLenum drop = GL_DEPTH_ATTACHMENT;
    glInvalidateFramebuffer(GL_DRAW_FRAMEBUFFER, 1, &drop);
}
