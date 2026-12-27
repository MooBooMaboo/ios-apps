// Checks the GPU renderer without a headset: draws the same views with it and with the CPU renderer
// and compares them, then draws the hands. usage: gl_test <out dir>   (needs EGL and GLES 3 with OVR_multiview2)
#include "../src/game.h"
#include "../src/gl/glrender.h"
#include <EGL/egl.h>
#include <EGL/eglext.h>
#include <stdio.h>
#include <string.h>

static void savePpm(const char *dir, const char *name, const uint32_t *px, int w, int h) {
    char n[512];
    snprintf(n, sizeof n, "%s/%s.ppm", dir, name);
    FILE *f = fopen(n, "wb");
    if (!f) return;
    fprintf(f, "P6 %d %d 255\n", w, h);
    for (int i = 0; i < w * h; i++) fwrite(&px[i], 1, 3, f);
    fclose(f);
}

int main(int argc, char **argv) {
    const char *dir = argc > 1 ? argv[1] : ".";
    EGLDisplay d = eglGetPlatformDisplay(EGL_PLATFORM_SURFACELESS_MESA, EGL_DEFAULT_DISPLAY, nullptr);
    eglInitialize(d, nullptr, nullptr);
    eglBindAPI(EGL_OPENGL_ES_API);
    const EGLint ca[] = {EGL_RENDERABLE_TYPE, EGL_OPENGL_ES3_BIT, EGL_SURFACE_TYPE, 0, EGL_NONE}, xa[] = {EGL_CONTEXT_CLIENT_VERSION, 3, EGL_NONE};
    EGLConfig cfg; EGLint n = 0;
    eglChooseConfig(d, ca, &cfg, 1, &n);
    EGLContext x = eglCreateContext(d, cfg, nullptr, xa);
    if (!eglMakeCurrent(d, nullptr, nullptr, x)) { fprintf(stderr, "no GLES 3 context\n"); return 2; }
    static Game g; static Renderer cpu; static GlRenderer gl;
    const int W = 1024, H = 1024;
    g.init(7);
    cpu.init(W, H, 3, 1);
    if (!gl.init(g.city, 4)) { fprintf(stderr, "%s\n", gl.error); return 1; }
    GLuint tex, rfb;
    glGenTextures(1, &tex);
    glBindTexture(GL_TEXTURE_2D_ARRAY, tex);
    glTexStorage3D(GL_TEXTURE_2D_ARRAY, 1, GL_SRGB8_ALPHA8, W, H, 2);
    glGenFramebuffers(1, &rfb);
    std::vector<uint32_t> a(2 * W * H), b(2 * W * H), row(W * H);
    auto grab = [&] {
        glFinish();
        glBindFramebuffer(GL_READ_FRAMEBUFFER, rfb);
        for (int e = 0; e < 2; e++) {
            glFramebufferTextureLayer(GL_READ_FRAMEBUFFER, GL_COLOR_ATTACHMENT0, tex, 0, e);
            glReadPixels(0, 0, W, H, GL_RGBA, GL_UNSIGNED_BYTE, row.data());
            for (int y = 0; y < H; y++) memcpy(&b[(size_t)y * 2 * W + e * W], &row[(size_t)(H - 1 - y) * W], W * 4);
        }
    };
    auto eyes = [&](V3 p, Quat q, EyeView e[2]) {
        for (int k = 0; k < 2; k++) e[k] = {p + rotate(q, {k ? .032f : -.032f, 0, 0}), q, k ? 1.0f : 1.2f, k ? 1.2f : 1.0f, 1.1f, 1.2f, a.data() + k * W, 2 * W};
    };
    Controls c;
    c.headPos = {0, 1.2f, 0};
    for (int i = 0; i < 90; i++) g.update(1 / 72.f, c);
    const V3 s = g.player.pos;
    struct View { const char *name; V3 p; float yaw, pitch, vig; } views[] = {
        {"start", s + V3{0, .7f, 0}, 0, -.1f, 0}, {"sun", s + V3{0, .7f, 0}, .69f, .05f, 0}, {"street", {City::street(6), 1.7f, 20}, 0, .12f, 0},
        {"wall", {City::street(6) - 10.4f, 30, -38}, .25f, 0, 0}, {"high", {City::street(5), 140, City::street(8)}, 2.2f, -.5f, 0},
        {"shore", {City::kHalf + 30, 8, 60}, 1.2f, .05f, 0}, {"tunnel", {City::street(6), 40, 60}, 0, -.2f, .7f}};
    int failed = 0;
    HandDraw none[2];
    for (const View &v : views) {
        EyeView e[2];
        eyes(v.p, yawPitch(v.yaw, v.pitch), e);
        const std::vector<Quad> &q = g.scene();
        cpu.render(g.city, q, e, v.vig, g.time());
        gl.render(tex, W, H, W, H, e, q, none, v.vig, g.time());
        if (gl.error[0]) { fprintf(stderr, "%s\n", gl.error); return 1; }
        grab();
        double sum = 0; long far = 0;
        for (int i = 0; i < 2 * W * H; i++) {
            int worst = 0;
            for (int k = 0; k < 24; k += 8) { int t = abs((int)(a[i] >> k & 255) - (int)(b[i] >> k & 255)); sum += (double)t * t; if (t > worst) worst = t; }
            far += worst > 24;
        }
        const double rms = sqrt(sum / (6.0 * W * H)), pct = 100.0 * far / (2.0 * W * H);
        const bool ok = rms < 6 && pct < 2;
        failed += !ok;
        printf("%-7s rms difference %.2f / 255, %.2f%% of pixels off by more than 24  %s\n", v.name, rms, pct, ok ? "ok" : "DIFFERENT");
        char name[64];
        snprintf(name, sizeof name, "%s-cpu", v.name); savePpm(dir, name, a.data(), 2 * W, H);
        snprintf(name, sizeof name, "%s-gpu", v.name); savePpm(dir, name, b.data(), 2 * W, H);
    }
    // Hands: open, holding a controller, fist; backs, palms, sides.
    static const std::vector<Quad> empty;
    const float curls[3][5] = {{0, 0, 0, 0, 0}, {.35f, .30f, .55f, .58f, .60f}, {.85f, .92f, .95f, .96f, .96f}};
    const Quat turns[4] = {axisAngle({1, 0, 0}, 1.0f), yawQ(3.1415927f) * axisAngle({1, 0, 0}, 2.0f), yawQ(1.3f) * axisAngle({1, 0, 0}, .25f), axisAngle({1, 0, 0}, .15f)};
    for (int p = 0; p < 3; p++)
        for (int t = 0; t < 4; t++) {
            EyeView e[2];
            const V3 at = s + V3{0, 8, 0};
            const Quat look = yawPitch(-.6f, -.05f);
            eyes(at, look, e);
            for (int k = 0; k < 2; k++) { e[k].pos = at; e[k].tl = k ? .03f : .42f; e[k].tr = k ? .42f : .03f; e[k].tt = .24f; e[k].tb = .21f; }
            HandDraw h[2];
            for (int k = 0; k < 2; k++) {
                HandPose o;
                o.pos = at + rotate(look, {k ? .105f : -.105f, 0, -.52f});
                Quat q = turns[t];
                if (!k) { q.y = -q.y; q.z = -q.z; }
                o.rot = look * q;
                memcpy(o.curl, curls[p], sizeof o.curl);
                if (p == 2) o.aim = rotate(o.rot * axisAngle({1, 0, 0}, .6f), {0, 0, -1});
                h[k].show = true;
                poseHand(o, k, h[k].bones);
            }
            gl.render(tex, W, H, W, H, e, empty, h, 0, 0);
            grab();
            char name[64];
            snprintf(name, sizeof name, "hand-%d%d", p, t);
            savePpm(dir, name, b.data(), 2 * W, H);
        }
    {   // one close look
        EyeView e[2];
        const V3 at = s + V3{0, 8, 0};
        const Quat look = yawPitch(-.6f, -.05f);
        for (int k = 0; k < 2; k++) e[k] = {at, look, .16f, .16f, .16f, .16f, nullptr, 0};
        HandDraw h[2];
        HandPose o;
        o.pos = at + rotate(look, {.01f, .02f, -.75f});
        o.rot = look * yawQ(.9f) * axisAngle({1, 0, 0}, .75f);
        memcpy(o.curl, curls[1], sizeof o.curl);
        h[1].show = true;
        poseHand(o, 1, h[1].bones);
        gl.render(tex, W, H, W, H, e, empty, h, 0, 0);
        grab();
        savePpm(dir, "hand-close", b.data(), 2 * W, H);
    }
    {   // tracked hands in play: fire the right cable, swing, look at the hand
        g.meshHands = g.touchBoard = true;
        g.player.reset({City::street(6), 55, 60});
        Controls t;
        t.headPos = {0, 1.6f, 0};
        for (int i = 0; i < 110; i++) {
            for (int k = 0; k < 2; k++) {
                t.tracked[k] = true;
                t.handPos[k] = {k ? .20f : -.26f, k ? 1.62f : 1.18f, k ? -.46f : -.36f};
                t.handRot[k] = yawPitch(k ? .12f : -.25f, k ? .55f : .1f);
                t.aimRot[k] = yawPitch(k ? -.45f : .3f, k ? .75f : .3f);
                const float hold[5] = {.52f, .84f, .80f, .80f, .80f}, rest[5] = {.3f, .2f, .5f, .55f, .55f};
                memcpy(t.curl[k], k ? hold : rest, sizeof hold);
            }
            t.fire[1] = i > 5; t.reel[1] = i > 60;
            g.update(1 / 72.f, t);
        }
        failed += g.player.cable[1].state != Tether::Attached;
        printf("tracked hands: cable %s, %.1f m/s, haptics %.2f %.2f\n", g.player.cable[1].state == Tether::Attached ? "holds" : "MISSED", len(g.player.vel), g.haptic[0], g.haptic[1]);
        EyeView e[2];
        HandDraw h[2];
        for (int k = 0; k < 2; k++) {
            V3 wp; Quat wq;
            g.eyeToWorld(t.headPos + V3{k ? .032f : -.032f, 0, 0}, yawPitch(0, .05f), wp, wq);
            e[k] = {wp, wq, 1, 1, 1, 1, nullptr, 0};
            h[k].show = true;
            poseHand(g.handPose(k), k, h[k].bones);
        }
        gl.render(tex, W, H, W, H, e, g.scene(), h, 0, g.time());
        grab();
        savePpm(dir, "play", b.data(), 2 * W, H);
    }
    if (GLenum e = glGetError()) { printf("GL error 0x%x\n", e); failed++; }
    cpu.shutdown();
    return failed != 0;
}
