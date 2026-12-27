// LINEFALL - the city: axis-aligned boxes in a uniform grid.
#pragma once
#include "vmath.h"
#include <vector>

enum Material : uint8_t { M_FACADE, M_ROOF, M_GROUND, M_WATER, M_FLAT, M_GLOW };

struct Box {
    V3 lo, hi;
    Material side;
    uint8_t palette;
    uint32_t seed;
};
struct Hit { float t; V3 p, n; int box; };

struct City {
    static constexpr float kPitch = 76, kBlock = 54;      // block spacing, block size (22 m streets)
    static constexpr int kBlocks = 13;
    static constexpr float kHalf = kPitch * kBlocks * .5f; // shoreline
    std::vector<Box> boxes;

    void build(uint32_t seed);
    void addForTest(V3 lo, V3 hi) { add(lo, hi, M_FACADE, 0, 1); }
    // First box hit along o + d*t (d unit). The ground is not a box and never hits.
    bool raycast(V3 o, V3 d, float maxT, Hit &h) const;
    // Calls f(index) for each box that may overlap [lo, hi].
    template <class F> void query(V3 lo, V3 hi, F f) const {
        int x0 = cell(lo.x), x1 = cell(hi.x), z0 = cell(lo.z), z1 = cell(hi.z);
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
                for (int i : grid[z * kCells + x]) {
                    const Box &b = boxes[i];
                    if (b.lo.x <= hi.x && b.hi.x >= lo.x && b.lo.y <= hi.y && b.hi.y >= lo.y &&
                        b.lo.z <= hi.z && b.hi.z >= lo.z) f(i);
                }
    }
    bool onLand(V3 p) const { return fabsf(p.x) < kHalf && fabsf(p.z) < kHalf; }
    static float street(int i) { return (i - kBlocks / 2) * kPitch + kPitch * .5f; } // street centre line

private:
    static constexpr int kCells = 40;
    static constexpr float kCell = 2 * kHalf / kCells;
    std::vector<int> grid[kCells * kCells];
    static int cell(float x) { return (int)clampf(floorf((x + kHalf) / kCell), 0, kCells - 1); }
    void add(V3 lo, V3 hi, Material m, uint8_t pal, uint32_t seed);
    void tower(Rng &r, float x0, float z0, float x1, float z1, float h);
};
