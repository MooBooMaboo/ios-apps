// LINEFALL - the hands: a skinned glove and a wrist reel, generated at start-up.
// Model space: wrist at the origin, -z towards the fingers, +y out of the back of the hand.
#pragma once
#include "vmath.h"
#include <vector>

struct HandVertex {
    float p[3];
    int8_t n[4];
    uint8_t col[4];      // hard parts: square root of linear RGB, 255. glove: back/palm, along the last segment, crease, 0
    uint8_t mat[4];      // metal, gloss, occlusion, glow
    uint8_t bone[4], w[4];
};
struct HandMesh { std::vector<HandVertex> v; std::vector<uint16_t> idx; };

// 0 hand and forearm; 1-3 thumb, 4-6 index, 7-9 middle, 10-12 ring, 13-15 little; 16 drum; 17 launcher
static constexpr int kHandBones = 18;
struct Bone { float m[12]; };                // rows of a 3x4 matrix

struct HandPose {
    V3 pos;                                  // of the palm, world
    Quat rot;
    float curl[5] = {};                      // thumb .. little, 0 straight .. 1 fist
    float spin = 0;                          // drum angle
    V3 aim;                                  // unit, world: the launcher swivels this way (0 = straight ahead)
};

static constexpr V3 kPalm = {0, -.026f, -.062f};       // where a held controller's centre sits

void buildHand(HandMesh &m, int side);                 // 0 left, 1 right
void poseHand(const HandPose &h, int side, Bone out[kHandBones]);   // bind space -> world
V3 muzzle(const HandPose &h);                          // where the cable leaves the launcher, world
