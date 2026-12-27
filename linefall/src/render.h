// LINEFALL - software renderer: visibility buffer, AVX2, all cores, stereo.
// Draws planar convex quads straight into linear RGBA8 eye buffers. No GPU API.
#pragma once
#include "city.h"
#include <pthread.h>
#include <atomic>
#include <vector>

struct Quad {
    V3 p[4];                 // in order around the edge, coplanar
    float uv[4][2];          // affine over the face
    V3 n;
    uint32_t rgb = 0xffffff; // sRGB 0xRRGGBB (flat, glow)
    uint32_t seed = 0;
    Material mat = M_FLAT;
    uint8_t palette = 0;
    bool twoSided = false;
};

struct EyeView {
    V3 pos;
    Quat rot;
    float tl, tr, tt, tb;    // field of view tangents, all positive
    uint32_t *pixels;        // RGBA8, r in the low byte
    int stride;              // in pixels
};

struct RenderStats { int quads, prims; float setupMs, tilesMs; };

class Renderer {
public:
    void init(int eyeW, int eyeH, int workers, int samples = 2);
    void shutdown();
    // vignette: 0 = off .. 1 = strong tunnel, for comfort at high acceleration
    void render(const City &city, const std::vector<Quad> &dyn, const EyeView eye[2], float vignette, float time);
    RenderStats stats{};
    int width() const { return W; }
    int height() const { return H; }

    struct Prim {
        float e[4][3], q[3], u[3], v[3];
        float zmax;
        int x0, y0, x1, y1;
        V3 col;              // albedo * light, or raw colour
        V3 nrm;
        float sun, amb;
        uint32_t seed;
        Material mat;
        uint8_t palette;
    };

private:
    static constexpr int T = 64;
    struct Eye {
        std::vector<Prim> prims;
        std::vector<std::vector<uint32_t>> bins;
        EyeView view;
    } eyes[2];
    int W = 0, H = 0, TX = 0, TY = 0, S = 2, nThreads = 0;
    pthread_t threads[32];
    pthread_mutex_t mu = PTHREAD_MUTEX_INITIALIZER;
    pthread_cond_t go = PTHREAD_COND_INITIALIZER, done = PTHREAD_COND_INITIALIZER;
    int generation = 0, running = 0, jobKind = 0;
    bool quit = false;
    std::atomic<int> nextJob{0};
    int jobCount = 0;
    const City *city = nullptr;
    const std::vector<Quad> *dyn = nullptr;
    float vig = 0, now = 0;

    static void *threadMain(void *);
    void workerLoop();
    void drain();
    void runJobs(int kind, int count);
    void setupEye(int e);
    void addQuad(Eye &E, const Quad &q, const float R[9]);
    void tile(int e, int tx, int ty);
};
double nowMs();
