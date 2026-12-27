// LINEFALL - small vector maths. Right-handed, y up, -z forward, metres.
#pragma once
#include <math.h>
#include <stdint.h>

struct V3 { float x = 0, y = 0, z = 0; };
inline V3 operator+(V3 a, V3 b) { return {a.x + b.x, a.y + b.y, a.z + b.z}; }
inline V3 operator-(V3 a, V3 b) { return {a.x - b.x, a.y - b.y, a.z - b.z}; }
inline V3 operator-(V3 a) { return {-a.x, -a.y, -a.z}; }
inline V3 operator*(V3 a, float s) { return {a.x * s, a.y * s, a.z * s}; }
inline V3 operator*(float s, V3 a) { return a * s; }
inline V3 &operator+=(V3 &a, V3 b) { return a = a + b; }
inline V3 &operator-=(V3 &a, V3 b) { return a = a - b; }
inline float dot(V3 a, V3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
inline V3 cross(V3 a, V3 b) {
    return {a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x};
}
inline float len2(V3 a) { return dot(a, a); }
inline float len(V3 a) { return sqrtf(len2(a)); }
inline V3 norm(V3 a) { float l = len(a); return l > 1e-8f ? a * (1.0f / l) : V3{0, 0, 0}; }
inline float clampf(float x, float a, float b) { return x < a ? a : x > b ? b : x; }
inline float minf(float a, float b) { return a < b ? a : b; }
inline float maxf(float a, float b) { return a > b ? a : b; }
inline float mixf(float a, float b, float t) { return a + (b - a) * t; }
inline V3 mix(V3 a, V3 b, float t) { return a + (b - a) * t; }
inline V3 clampLen(V3 a, float m) { float l = len(a); return l > m ? a * (m / l) : a; }
inline V3 flat(V3 a) { return {a.x, 0, a.z}; }

struct Quat { float x = 0, y = 0, z = 0, w = 1; };
inline Quat operator*(Quat a, Quat b) {
    return {a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
            a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z};
}
inline V3 rotate(Quat q, V3 v) {
    V3 u{q.x, q.y, q.z}, t = cross(u, v) * 2.0f;
    return v + t * q.w + cross(u, t);
}
inline Quat axisAngle(V3 a, float r) { float s = sinf(r * .5f); return {a.x * s, a.y * s, a.z * s, cosf(r * .5f)}; }
inline Quat yawQ(float r) { return axisAngle({0, 1, 0}, r); }
inline Quat yawPitch(float yaw, float pitch) { return yawQ(yaw) * axisAngle({1, 0, 0}, pitch); }

struct Rng {
    uint32_t s;
    explicit Rng(uint32_t seed) : s(seed * 2654435761u + 0x9e3779b9u) {}
    uint32_t next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s; }
    float f() { return (float)(next() >> 8) * (1.0f / 16777216.0f); }
    float range(float a, float b) { return a + (b - a) * f(); }
};
