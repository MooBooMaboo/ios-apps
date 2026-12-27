// LINEFALL - PlayStation 5 + PS VR2 platform layer (homebrew, jailbroken consoles).
// SPDX-License-Identifier: GPL-3.0-or-later
//
// The Hmd2 / VrTracker2 parameter layouts are interface facts documented by the PS5VR project
// (Copyright (C) 2026 Husam Osman, GPL-3.0-or-later). Differences here:
//  - functions are found by name through linefall-helper, which reads the loader's own symbol
//    tables, so there is no per-firmware address table;
//  - eye buffers are linear RGBA8 written by the CPU: no GPU command buffers, no shaders.
#include "../game.h"
#include <arpa/inet.h>
#include <errno.h>
#include <netinet/in.h>
#include <pthread.h>
#include <stdarg.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/socket.h>
#include <sys/time.h>
#include <unistd.h>

#ifndef LF_MIRROR
#define LF_MIRROR 0
#endif

struct SizeAlign { uint64_t size, align; };
struct ModuleInfo {
    uint64_t size;
    char name[256];
    struct { uint64_t addr; uint32_t size; int32_t prot; } seg[4];
    uint32_t nseg;
    uint8_t fingerprint[20];
};
struct VoBuffer { void *data, *metadata, *r0, *r1; };
struct PadData {
    uint32_t buttons;
    uint8_t lx, ly, rx, ry, l2, r2, pad[2];
    uint8_t rest[256];
};

extern "C" {
int sceSysmoduleLoadModule(uint32_t id);
const char *sceKernelGetFsSandboxRandomWord(void);
int sceKernelLoadStartModule(const char *, size_t, const void *, uint32_t, void *, int *);
int sceKernelDlsym(int, const char *, void **);
int sceKernelGetModuleInfo(int, ModuleInfo *);
int sceKernelAllocateDirectMemory(int64_t, int64_t, size_t, size_t, int, int64_t *);
int sceKernelMapDirectMemory(void **, size_t, int, int, int64_t, size_t);
int sceKernelUsleep(unsigned);
uint64_t sceKernelGetProcessTime(void);
int sceKernelSendNotificationRequest(int, void *, size_t, int);
int sceVideoOutOpen(int, int, int, const void *);
int sceVideoOutClose(int);
void sceVideoOutSetBufferAttribute2(void *, uint64_t, uint32_t, uint32_t, uint32_t, uint64_t, uint32_t, uint64_t);
int sceVideoOutRegisterBuffers2(int, int, int, void *, int, void *, int, void *);
int sceVideoOutSubmitFlip(int, int, int, int64_t);
int sceVideoOutConfigureOutput(int, uint64_t, const void *, const void *, uint64_t);
int sceUserServiceInitialize(void *);
int sceUserServiceGetLoginUserIdList(int[4]);
int sceSystemServiceHideSplashScreen(void);
int scePadInit(void);
int scePadOpen(int, int, int, void *);
int scePadReadState(int, PadData *);
int scePadSetVibration(int, const uint8_t *);
int sceAudioOutInit(void);
int sceAudioOutOpen(int, int, int, unsigned, unsigned, unsigned);
int sceAudioOutOutput(int, const void *);
}

// ---- helper link: symbol lookup and logging ----------------------------------------
static int s_link = -1;
static pthread_mutex_t s_linkLock = PTHREAD_MUTEX_INITIALIZER;

static bool helperConnect() {
    s_link = socket(AF_INET, SOCK_STREAM, 0);
    if (s_link < 0) return false;
    timeval tv = {3, 0};
    setsockopt(s_link, SOL_SOCKET, SO_RCVTIMEO, &tv, sizeof tv);
    setsockopt(s_link, SOL_SOCKET, SO_SNDTIMEO, &tv, sizeof tv);
#ifdef SO_NOSIGPIPE
    int one = 1;
    setsockopt(s_link, SOL_SOCKET, SO_NOSIGPIPE, &one, sizeof one);
#endif
    sockaddr_in a;
    memset(&a, 0, sizeof a);
    a.sin_family = AF_INET;
    a.sin_port = htons(9097);
    a.sin_addr.s_addr = htonl(INADDR_LOOPBACK);
    if (connect(s_link, (sockaddr *)&a, sizeof a) == 0) return true;
    close(s_link);
    s_link = -1;
    return false;
}
// One line out, one line back.
static bool helperAsk(const char *req, char *reply, size_t cap) {
    pthread_mutex_lock(&s_linkLock);
    bool ok = s_link >= 0 && send(s_link, req, strlen(req), 0) == (ssize_t)strlen(req);
    size_t n = 0;
    while (ok && n + 1 < cap) {
        char c;
        if (recv(s_link, &c, 1, 0) != 1) { ok = false; break; }
        if (c == '\n') break;
        reply[n++] = c;
    }
    reply[n] = 0;
    if (!ok && s_link >= 0) { close(s_link); s_link = -1; }
    pthread_mutex_unlock(&s_linkLock);
    return ok;
}
static void logf(const char *fmt, ...) __attribute__((format(printf, 1, 2)));
static void logf(const char *fmt, ...) {
    char line[400] = "log ", reply[16];
    va_list ap;
    va_start(ap, fmt);
    int n = vsnprintf(line + 4, sizeof line - 6, fmt, ap);
    va_end(ap);
    if (n < 0) return;
    size_t l = strlen(line);
    line[l] = '\n'; line[l + 1] = 0;
    helperAsk(line, reply, sizeof reply);
}
static void notify(const char *s) {
    struct { int type, r0, r1, r2, target, r3[4]; char pad[9]; char msg[3075]; } n;   // 0xC30 bytes, text at 0x2D
    static_assert(sizeof n == 0xC30, "notification layout");
    memset(&n, 0, sizeof n);
    n.target = -1;
    snprintf(n.msg, 1024, "%s", s);
    sceKernelSendNotificationRequest(0, &n, sizeof n, 0);
}
static void die(const char *what) {
    logf("STOPPED: %s", what);
    char m[256];
    snprintf(m, sizeof m, "LINEFALL: %s", what);
    notify(m);
    for (;;) sceKernelUsleep(1000000);
}

// ---- headset libraries ------------------------------------------------------------------
#define HMD_FUNCS(X)                                                                          \
    X(int, sceHmd2Initialize, (const void *))                                                 \
    X(int, sceHmd2Open, (int, int, int, const void *))                                        \
    X(int, sceHmd2GetDeviceInformation, (void *))                                             \
    X(int, sceHmd2GetFieldOfViewWithoutHandle, (void *))                                      \
    X(SizeAlign, sceHmd2ReprojectionQueryBufferSizeAlign, (void))                             \
    X(SizeAlign, sceHmd2ReprojectionQueryDisplayBufferSizeAlign, (void))                      \
    X(int, sceHmd2ReprojectionInitialize, (const void *, const void *))                       \
    X(int, sceHmd2ReprojectionEnableVrMode, (uint64_t))                                       \
    X(int, sceHmd2ReprojectionBeginFrame, (uint64_t))                                         \
    X(int, sceHmd2ReprojectionGetPredictedDisplayTime, (uint64_t, uint64_t *))                \
    X(int, sceHmd2ReprojectionSetParam, (uint32_t, uint64_t, const void *, const void *))     \
    X(int, sceHmd2ReprojectionSetRenderConfig, (uint64_t, uint64_t, uint64_t))
#define MIRROR_FUNCS(X)                                                                       \
    X(SizeAlign, sceHmd2ReprojectionGetMirroringWorkMemorySizeAlign, (void))                  \
    X(SizeAlign, sceHmd2ReprojectionGetMirroringDisplayBufferSizeAlign, (void))               \
    X(int, sceHmd2ReprojectionSetMirroringOption, (const void *))                             \
    X(int, sceHmd2ReprojectionEnableMirroring, (const void *))
#define TRACKER_FUNCS(X)                                                                      \
    X(int, sceVrTracker2QueryMemory, (const void *, void *))                                  \
    X(int, sceVrTracker2Initialize, (const void *))                                           \
    X(int, sceVrTracker2RegisterDevice, (int, int))                                           \
    X(int, sceVrTracker2GetResult, (const void *, void *))
#define DECL(ret, name, args) static ret(*name) args;
HMD_FUNCS(DECL) MIRROR_FUNCS(DECL) TRACKER_FUNCS(DECL)
struct Slot { const char *name; void **fn; };
#define SLOT(ret, name, args) {#name, (void **)&name},
static Slot kHmd[] = {HMD_FUNCS(SLOT)};
static Slot kTracker[] = {TRACKER_FUNCS(SLOT)};
#if LF_MIRROR
static Slot kMirror[] = {MIRROR_FUNCS(SLOT)};
#endif

static int loadLib(uint32_t id, const char *name) {
    int rc = sceSysmoduleLoadModule(id), res = 0;
    char path[160];
    snprintf(path, sizeof path, "/%s/common/lib/%s.sprx", sceKernelGetFsSandboxRandomWord(), name);
    int h = sceKernelLoadStartModule(path, 0, nullptr, 0, nullptr, &res);
    logf("load %s: sysmodule 0x%08x, handle 0x%08x", name, (unsigned)rc, (unsigned)h);
    return h;
}
// The loader refuses an app dlsym on these libraries, so ask the helper, and only accept an
// address that really lies inside the module.
static bool bind(int h, const char *lib, Slot *s, int n) {
    ModuleInfo mi;
    memset(&mi, 0, sizeof mi);
    mi.size = sizeof mi;
    bool info = sceKernelGetModuleInfo(h, &mi) == 0;
    int byName = 0, byHelper = 0, missing = 0;
    for (int i = 0; i < n; i++) {
        *s[i].fn = nullptr;
        if (sceKernelDlsym(h, s[i].name, s[i].fn) == 0 && *s[i].fn) { byName++; continue; }
        char req[160], rep[64];
        snprintf(req, sizeof req, "sym %d %s.sprx %s\n", (int)getpid(), lib, s[i].name);
        unsigned long long va = 0;
        bool in = false;
        if (helperAsk(req, rep, sizeof rep) && sscanf(rep, "ok %llx", &va) == 1 && info)
            for (unsigned k = 0; k < mi.nseg && k < 4; k++)
                in |= va >= mi.seg[k].addr && va < mi.seg[k].addr + mi.seg[k].size;
        if (in) { *s[i].fn = (void *)(uintptr_t)va; byHelper++; }
        else { missing++; *s[i].fn = nullptr; logf("%s: no address (helper said \"%s\", 0x%llx)", s[i].name, rep, va); }
    }
    logf("%s: %d by dlsym, %d by helper, %d missing", lib, byName, byHelper, missing);
    return missing == 0;
}

static void *directAlloc(size_t size, size_t align) {
    if (align < 0x10000) align = 0x10000;
    size = (size + 0xffff) & ~(size_t)0xffff;
    int64_t off = 0;
    void *va = nullptr;
    // type 12: write-back, coherent with the GPU. 0x33: CPU and GPU read/write.
    int r = sceKernelAllocateDirectMemory(0, (int64_t)16 << 30, size, align, 12, &off);
    if (r == 0) r = sceKernelMapDirectMemory(&va, size, 0x33, 0, off, align);
    if (r != 0) { logf("direct memory 0x%zx: 0x%08x", size, (unsigned)r); return nullptr; }
    memset(va, 0, size);
    return va;
}

static const uint64_t kMode120 = 0x2000f;
static const int kBuffers = 3;
static const int kQueueFull = (int)0x8A72001A;
static int s_hmd = -1, s_port = -1, s_eye, s_buf;
static float s_fov[4];                       // out, in, top, bottom tangents
static float s_ipd = .063f;
static uint32_t *s_pix[kBuffers];
static uint64_t s_frame, s_time;
static const float kOverscan = 1.12f;        // spare picture for the reprojection to turn into

template <class T> static void put(uint8_t *p, int at, T v) { memcpy(p + at, &v, sizeof v); }

static bool headsetOpen(int user) {
    int h = loadLib(0x12a, "libSceHmd2");
    if (h < 0 || !bind(h, "libSceHmd2", kHmd, sizeof kHmd / sizeof *kHmd)) return false;
#if LF_MIRROR
    bool mirror = bind(h, "libSceHmd2", kMirror, sizeof kMirror / sizeof *kMirror);
#endif
    h = loadLib(0x12b, "libSceVrTracker2");
    if (h < 0 || !bind(h, "libSceVrTracker2", kTracker, sizeof kTracker / sizeof *kTracker)) return false;

    uint8_t zero[16] = {};
    int rc = sceHmd2Initialize(zero);
    float fov[16] = {};
    int r2 = sceHmd2GetFieldOfViewWithoutHandle(fov);
    memcpy(s_fov, fov, sizeof s_fov);
    logf("hmd init 0x%08x, fov 0x%08x: %.3f %.3f %.3f %.3f", (unsigned)rc, (unsigned)r2, fov[0], fov[1], fov[2], fov[3]);
    if (rc || r2 || !(fov[0] > 0 && fov[1] > 0 && fov[2] > 0 && fov[3] > 0)) return false;
    s_hmd = sceHmd2Open(user, 0, 0, nullptr);
    uint8_t info[64] = {};
    sceHmd2GetDeviceInformation(info);
    logf("hmd open 0x%08x, worn %u, lenses %u mm", (unsigned)s_hmd, info[20], info[21]);
    if (s_hmd < 0) return false;
    if (info[21] >= 50 && info[21] <= 80) s_ipd = info[21] * .001f;

    uint32_t q[8] = {0x20}, need[8] = {};
    rc = sceVrTracker2QueryMemory(q, need);
    void *work = rc == 0 ? directAlloc(need[1], need[2]) : nullptr;
    if (!work) { logf("tracker memory 0x%08x", (unsigned)rc); return false; }
    uint8_t tp[0x48] = {};
    put<uint32_t>(tp, 0, sizeof tp);
    put<int32_t>(tp, 8, 700); put<int32_t>(tp, 12, 700);             // thread priorities
    put<uint64_t>(tp, 0x10, 0x1f00); put<uint64_t>(tp, 0x18, 0x1f00); // and cores
    put<void *>(tp, 0x20, work); put<uint32_t>(tp, 0x28, need[1]); put<uint32_t>(tp, 0x2c, need[2]);
    rc = sceVrTracker2Initialize(tp);
    r2 = rc == 0 ? sceVrTracker2RegisterDevice(0, s_hmd) : -1;
    logf("tracker init 0x%08x, register 0x%08x", (unsigned)rc, (unsigned)r2);
    if (rc || r2) return false;

    SizeAlign wb = sceHmd2ReprojectionQueryBufferSizeAlign(), db = sceHmd2ReprojectionQueryDisplayBufferSizeAlign();
    uint8_t rp[72] = {};
    void *w = directAlloc(wb.size, wb.align), *d = directAlloc(db.size, db.align);
    if (!w || !d) return false;
    put<void *>(rp, 0, w); put<void *>(rp, 8, d);
    put<uint32_t>(rp, 0x10, 256); put<int32_t>(rp, 0x14, 0x1f00); put<uint32_t>(rp, 0x18, 1);
    rc = sceHmd2ReprojectionInitialize(rp, nullptr);
    logf("reprojection init 0x%08x", (unsigned)rc);
    if (rc) return false;
#if LF_MIRROR
    if (mirror) {
        SizeAlign mw = sceHmd2ReprojectionGetMirroringWorkMemorySizeAlign(), md = sceHmd2ReprojectionGetMirroringDisplayBufferSizeAlign();
        void *mp[2] = {directAlloc(mw.size, mw.align), directAlloc(md.size, md.align)};
        uint32_t opt[8] = {1};
        if (mp[0] && mp[1]) {
            int a = sceHmd2ReprojectionSetMirroringOption(opt), b = sceHmd2ReprojectionEnableMirroring(mp);
            logf("tv mirror 0x%08x 0x%08x", (unsigned)a, (unsigned)b);
        }
    }
#endif
    return true;
}

// GFX10 image descriptor: 2D, linear, 8_8_8_8 UNORM.
static void imageDesc(uint32_t o[8], const void *px, uint32_t w, uint32_t h) {
    uint64_t a = (uint64_t)(uintptr_t)px;
    memset(o, 0, 32);
    o[0] = (uint32_t)(a >> 8);
    o[1] = (uint32_t)(a >> 40) | 56u << 20 | ((w - 1) & 3) << 30;
    o[2] = ((w - 1) >> 2 & 0xfff) | (h - 1) << 14;
    o[3] = 4 | 5 << 3 | 6 << 6 | 7 << 9 | 9u << 28;                  // x y z w, swizzle mode 0 = linear
    o[5] = 7u << 20;
}

static bool headsetStart(int eye) {
    s_eye = eye;
    size_t one = ((size_t)eye * 2 * eye * 4 + 0xffff) & ~(size_t)0xffff;
    uint8_t *mem = (uint8_t *)directAlloc(one * kBuffers, 0x200000);
    if (!mem) return false;
    static uint8_t layer[kBuffers][0x130] __attribute__((aligned(16)));
    static struct { void *layers; uint32_t count, pad; } set[kBuffers];
    VoBuffer vb[kBuffers] = {};
    for (int b = 0; b < kBuffers; b++) {
        s_pix[b] = (uint32_t *)(mem + one * b);
        uint32_t t[8];
        imageDesc(t, s_pix[b], 2 * eye, eye);
        put<uint32_t>(layer[b], 0, 0x10);
        memcpy(layer[b] + 0x04, t, 32); memcpy(layer[b] + 0x24, t, 32);
        set[b].layers = layer[b]; set[b].count = 1;
        vb[b].data = &set[b];
    }
    int rc = sceHmd2ReprojectionEnableVrMode(kMode120);
    s_port = sceVideoOutOpen(0xff, 32, 0, nullptr);
    logf("vr mode 0x%08x, port 0x%08x", (unsigned)rc, (unsigned)s_port);
    if (s_port < 0) return false;
    uint8_t attr[80] = {};
    sceVideoOutSetBufferAttribute2(attr, 0x8000000000000000ull, 0, 2 * eye, eye, 0, 0, 0);
    rc = sceVideoOutRegisterBuffers2(s_port, 0, 0, vb, kBuffers, attr, 0x10, nullptr);
    logf("register buffers 0x%08x", (unsigned)rc);
    if (rc) return false;
    int a = sceVideoOutConfigureOutput(s_port, kMode120, nullptr, nullptr, 0);
    int b = sceHmd2ReprojectionSetRenderConfig(1, 0, 0);             // we draw 60, the headset shows 120
    logf("output 0x%08x, half rate 0x%08x", (unsigned)a, (unsigned)b);
    return true;
}

struct Pose { bool ok = false; V3 pos, eye[2]; Quat rot, eyeRot[2]; };
static Pose track(uint64_t t) {
    static uint8_t r[0x400];
    uint8_t p[0x20] = {};
    put<uint32_t>(p, 0, sizeof p); put<int32_t>(p, 4, s_hmd); put<uint64_t>(p, 0x10, t);
    memset(r, 0, sizeof r);
    Pose o;
    if (sceVrTracker2GetResult(p, r) != 0) return o;
    memcpy(&o.pos, r + 0x60, 12);     memcpy(&o.rot, r + 0x70, 16);
    memcpy(&o.eye[0], r + 0xa0, 12);  memcpy(&o.eyeRot[0], r + 0xb0, 16);
    memcpy(&o.eye[1], r + 0xe0, 12);  memcpy(&o.eyeRot[1], r + 0xf0, 16);
    uint32_t st;
    memcpy(&st, r + 4, 4);
    float ql = o.rot.x * o.rot.x + o.rot.y * o.rot.y + o.rot.z * o.rot.z + o.rot.w * o.rot.w;
    o.ok = st != 0 && ql > .9f && ql < 1.1f;
    // Use the tracker's eye positions if they look like eyes; else half the lens spacing each way.
    float gap = len(o.eye[1] - o.eye[0]);
    if (!(gap > .05f && gap < .08f && len(o.eye[0] - o.pos) < .15f))
        for (int i = 0; i < 2; i++) o.eye[i] = o.pos + rotate(o.rot, {(i ? .5f : -.5f) * s_ipd, 0, 0});
    for (Quat &e : o.eyeRot) {
        float l = e.x * e.x + e.y * e.y + e.z * e.z + e.w * e.w;
        if (!(l > .9f && l < 1.1f)) e = o.rot;
    }
    return o;
}

static void submit(const Pose &p) {
    alignas(16) static uint8_t l[0x148];
    memset(l, 0, sizeof l);
    const uint32_t e = (uint32_t)s_eye;
    const float k = kOverscan;
    float tl[4] = {s_fov[0] * k, s_fov[1] * k, s_fov[2] * k, s_fov[3] * k}, tr[4] = {tl[1], tl[0], tl[2], tl[3]};
    put<uint32_t>(l, 0x00, 0x10);
    put<uint32_t>(l, 0x08, 2 * e); put<uint32_t>(l, 0x0c, e); put<uint32_t>(l, 0x10, 2 * e); put<uint32_t>(l, 0x14, e);
    put<uint32_t>(l, 0x18, 0x92); put<uint32_t>(l, 0x1c, 0x00fff000); put<uint32_t>(l, 0x20, 0x05500000); // clamp, bilinear
    put<uint32_t>(l, 0x28, e); put<uint32_t>(l, 0x2c, e);                               // left half
    put<uint32_t>(l, 0x38, e); put<uint32_t>(l, 0x3c, e); put<uint32_t>(l, 0x40, e);    // right half
    memcpy(l + 0x48, tl, 16); memcpy(l + 0x58, tr, 16);
    memcpy(l + 0x68, &p.pos, 12); memcpy(l + 0x74, &p.rot, 16);
    put<uint64_t>(l, 0x88, s_time); put<uint64_t>(l, 0x90, s_frame);
    put<uint32_t>(l, 0x98, 100);
    put<uint32_t>(l, 0xa0, e); put<uint32_t>(l, 0xa4, e); put<uint32_t>(l, 0xa8, e); put<uint32_t>(l, 0xac, e);
    struct { void *layers; int32_t count, pad; void *ext; } param = {l, 1, 0, nullptr};
    int a = sceHmd2ReprojectionSetParam((uint32_t)s_buf, s_frame, &param, nullptr);
    int b = sceVideoOutSubmitFlip(s_port, s_buf, 2, (int64_t)s_frame);
    static int errors;
    if ((a || b) && errors++ < 20) logf("frame %llu: param 0x%08x flip 0x%08x", (unsigned long long)s_frame, (unsigned)a, (unsigned)b);
    s_buf = (s_buf + 1) % kBuffers;
}

// ---- main ------------------------------------------------------------------------------------
static Game g_game;
static Audio g_audio;
static Renderer g_render;

static void *audioThread(void *) {
    sceAudioOutInit();
    int h = sceAudioOutOpen(0xff, 0, 0, 256, 48000, 1);              // main port, S16 stereo
    logf("audio 0x%08x", (unsigned)h);
    if (h < 0) return nullptr;
    alignas(64) static int16_t buf[2][512];
    for (int i = 0;; i ^= 1) {
        g_audio.fill(buf[i], 256);
        sceAudioOutOutput(h, buf[i]);
    }
}

enum { L3 = 2, R3 = 4, OPTIONS = 8, L2 = 0x100, R2 = 0x200, L1 = 0x400, R1 = 0x800, TRIANGLE = 0x1000, CIRCLE = 0x2000, CROSS = 0x4000, SQUARE = 0x8000 };

static float axis(uint8_t v) {
    float x = ((int)v - 128) / 127.f, a = fabsf(x);
    return a < .14f ? 0 : clampf((a - .14f) / .82f, 0, 1) * (x < 0 ? -1.f : 1.f);
}

int main() {
    bool helper = false;
    for (int i = 0; i < 15 && !(helper = helperConnect()); i++) sceKernelUsleep(200000);
    char rep[128];
    helperAsk("hello\n", rep, sizeof rep);
    logf("LINEFALL " __DATE__ " start, helper: %s", rep);
    sceSystemServiceHideSplashScreen();
    if (!helper) die("send linefall-helper.elf to port 9021 first, then start again");
    sceUserServiceInitialize(nullptr);
    int users[4] = {};
    sceUserServiceGetLoginUserIdList(users);
    scePadInit();
    int pad = scePadOpen(users[0], 0, 0, nullptr);
    logf("user 0x%x, pad 0x%08x", (unsigned)users[0], (unsigned)pad);
    if (!headsetOpen(users[0])) die("the headset did not open - see /data/linefall/log.txt");

    g_game.audio = &g_audio;
    g_game.init(7);
    // Time real frames off screen, then choose the sharpest eye buffer this console holds at 60 fps.
    const int kTest = 1536, kWorkers = 11;
    int eye = 1536;
    {
        std::vector<uint32_t> px(2 * kTest * kTest);
        g_render.init(kTest, kTest, kWorkers);
        EyeView v[2];
        for (int i = 0; i < 2; i++)
            v[i] = {{37, 45, 90}, yawPitch(.2f, 0), s_fov[i] * kOverscan, s_fov[!i] * kOverscan, s_fov[2] * kOverscan,
                    s_fov[3] * kOverscan, px.data() + i * kTest, 2 * kTest};
        Controls c;
        g_game.update(.01f, c);
        double t = 0;
        for (int i = 0; i < 24; i++) {
            g_render.render(g_game.city, g_game.scene(), v, 0, 0);
            if (i >= 8) t += g_render.stats.setupMs + g_render.stats.tilesMs;
        }
        t /= 16;
        g_render.shutdown();
        eye = (int)(kTest * sqrtf(9.0f / (float)maxf((float)t, .5f)));
        eye = (int)clampf((float)(eye & ~127), 1024, 2560);
        logf("benchmark: %.2f ms at %d, eye buffers %d", t, kTest, eye);
    }
    g_render.init(eye, eye, kWorkers);
    if (!headsetStart(eye)) die("VR mode did not start - see /data/linefall/log.txt");
    pthread_t at;
    pthread_create(&at, nullptr, audioThread, nullptr);

    Controls c;
    uint64_t next = 0, last = sceKernelGetProcessTime(), report = last;
    int tracked = 0, frames = 0, late = 0, fails = 0;
    double busy = 0;
    uint8_t vib[2] = {0, 0};
    for (;;) {
        // An even 60 Hz: BeginFrame does not hold us back by itself.
        uint64_t now = sceKernelGetProcessTime();
        if (next > now && next - now <= 16667) { sceKernelUsleep((unsigned)(next - now)); now = next; }
        else if (next) late++;
        next = (next && now < next + 16667) ? next + 16667 : now + 16667;

        const uint64_t f = s_frame + 1;
        int rc = sceHmd2ReprojectionBeginFrame(f);
        for (int i = 0; rc == kQueueFull && i < 40; i++) { sceKernelUsleep(1000); rc = sceHmd2ReprojectionBeginFrame(f); }
        if (rc) {
            if (fails++ < 20) logf("begin frame 0x%08x", (unsigned)rc);
            continue;
        }
        s_frame = f;
        s_time = 0;
        sceHmd2ReprojectionGetPredictedDisplayTime(f, &s_time);
        uint64_t begin = sceKernelGetProcessTime();
        Pose p = track(s_time);
        if (p.ok) tracked++;

        PadData d;
        memset(&d, 0, sizeof d);
        d.lx = d.ly = d.rx = d.ry = 128;
        uint32_t b = 0;
        if (pad >= 0 && scePadReadState(pad, &d) == 0) b = d.buttons;
        c.moveX = axis(d.lx); c.moveY = -axis(d.ly); c.turn = axis(d.rx);
        c.jump = b & CROSS; c.dive = b & CIRCLE; c.comfort = b & SQUARE; c.nextRoute = b & TRIANGLE; c.respawn = b & OPTIONS;
        c.fire[0] = d.l2 > 60; c.fire[1] = d.r2 > 60; c.reel[0] = b & L1; c.reel[1] = b & R1;
        c.headPos = p.pos; c.headRot = p.rot;
        // The tracker's first poses are a stale default: centre once it has settled.
        c.faceForward = tracked == 90;
        c.recentre = (b & R3) || c.faceForward;
        g_game.update((begin - last) * 1e-6f, c);
        last = begin;

        EyeView e[2];
        for (int i = 0; i < 2; i++) {
            V3 wp; Quat wq;
            g_game.eyeToWorld(p.eye[i], p.eyeRot[i], wp, wq);
            e[i] = {wp, wq, s_fov[i] * kOverscan, s_fov[!i] * kOverscan, s_fov[2] * kOverscan, s_fov[3] * kOverscan,
                    s_pix[s_buf] + i * eye, 2 * eye};
        }
        g_render.render(g_game.city, g_game.scene(), e, g_game.vignette(), g_game.time());
        __sync_synchronize();
        submit(p);

        uint8_t v[2] = {(uint8_t)(g_game.rumble[1] * 200), (uint8_t)(g_game.rumble[0] * 220)};
        if (pad >= 0 && (v[0] != vib[0] || v[1] != vib[1])) { memcpy(vib, v, 2); scePadSetVibration(pad, v); }
        uint64_t end = sceKernelGetProcessTime();
        busy += (end - begin) * 1e-3;
        frames++;
        if (end - report > 5000000) {
            logf("%.1f fps, %.1f ms busy, %d late, tracked %d, setup %.1f tiles %.1f", frames * 1e6 / (end - report), busy / frames,
                 late, tracked, g_render.stats.setupMs, g_render.stats.tilesMs);
            report = end; frames = late = 0; busy = 0;
        }
    }
}
