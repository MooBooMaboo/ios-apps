// LINEFALL - GPU renderer: OpenGL ES 3, both eyes in one pass (OVR_multiview2).
// Same city, quads and light as the CPU renderer; the shading is a port of shade() in render.cpp.
#pragma once
#include "../city.h"
#include "../hands.h"
#include "../render.h"
#include <GLES3/gl3.h>

struct HandDraw { bool show = false; Bone bones[kHandBones]; };

class GlRenderer {
public:
    // samples > 1 needs OVR multisampled render to texture; without it the picture has one.
    bool init(const City &city, int samples);
    // Draws into layers 0 and 1 of a texture array, inside the w x h corner of it. EyeView::pixels is not used.
    void render(GLuint textureArray, int texW, int texH, int w, int h, const EyeView eye[2],
                const std::vector<Quad> &dyn, const HandDraw hands[2], float vignette, float time);
    int samples() const { return nSamples; }
    char error[2048] = "";

private:
    struct Program { GLuint id = 0; GLint bones = -1, accent = -1; };
    struct Block { V3 lo, hi; int first, count; bool facade; };   // the drawn part of one box
    struct Target { GLuint tex, fbo, depth; int w, h; };
    Program facade, roof, ground, water, flat, hand, sky;
    GLuint cityVao = 0, cityVbo = 0, cityIbo = 0, flatVao = 0, flatVbo = 0, dynVao = 0, dynVbo = 0, quadIbo = 0,
           handVao[2] = {}, handVbo[2] = {}, handIbo[2] = {}, emptyVao = 0, ubo = 0;
    int handCount[2] = {}, flatQuads = 0, quadCap = 0, groundFirst = 0, waterFirst = 0, nSamples = 1;
    std::vector<Block> blocks;
    std::vector<Target> targets;
    std::vector<uint32_t> index;
    std::vector<uint8_t> dynBytes;
    bool build(Program &p, const char *kind, const char *vs, const char *fs);
    const Target *target(GLuint tex, int w, int h);
    void quads(int n);
};
