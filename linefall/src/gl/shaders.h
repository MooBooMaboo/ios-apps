// LINEFALL - GLSL ES 3.00. KIND_* picks the surface; everything shares the light, fog and tone map.
#pragma once

static const char kCommon[] = R"(
precision highp float;
precision highp int;
layout(std140) uniform Frame {
    mat4 uVP[2];
    vec4 uEye[2];
    vec4 uAxis[2];       // optical axis in pixels (xy), 2 / height (z)
    vec4 uRight[2], uUp[2], uFwd[2], uTan[2];
    vec4 uMisc;          // time, vignette, width, height
};
const vec3 kSun = vec3(SUN), kSunCol = vec3(SUNCOL), kAmb = vec3(AMB);
const vec3 kHorizon = vec3(HORIZON), kHorizonSun = vec3(HORIZONSUN), kZenith = vec3(ZENITH);
)";

static const char kCityVs[] = R"(
layout(num_views = 2) in;
layout(location = 0) in vec3 aPos;
layout(location = 1) in vec2 aUv;
layout(location = 2) in vec3 aNormal;
layout(location = 3) in vec4 aCol;
layout(location = 4) in uint aSeed;
layout(location = 5) in float aBay;
out vec3 vRel;
out vec2 vUv;
flat out vec3 vNormal;
flat out vec4 vCol;
flat out uint vSeed;
flat out float vBay;
void main() {
    vRel = aPos - uEye[gl_ViewID_OVR].xyz;
    vUv = aUv; vNormal = aNormal; vCol = vec4(aCol.rgb * aCol.rgb, aCol.a); vSeed = aSeed; vBay = aBay;
    gl_Position = uVP[gl_ViewID_OVR] * vec4(vRel, 1.0);
}
)";

static const char kFlatVs[] = R"(
layout(num_views = 2) in;
layout(location = 0) in vec3 aPos;
layout(location = 2) in vec3 aNormal;
layout(location = 3) in vec4 aCol;
out vec3 vRel;
flat out vec3 vNormal;
flat out vec4 vCol;
void main() {
    vRel = aPos - uEye[gl_ViewID_OVR].xyz;
    vNormal = aNormal; vCol = vec4(aCol.rgb * aCol.rgb, aCol.a);
    gl_Position = uVP[gl_ViewID_OVR] * vec4(vRel, 1.0);
}
)";

static const char kHandVs[] = R"(
layout(num_views = 2) in;
layout(location = 0) in vec3 aPos;
layout(location = 2) in vec3 aNormal;
layout(location = 3) in vec4 aCol;
layout(location = 4) in vec4 aMat;
layout(location = 5) in uvec4 aBone;
layout(location = 6) in vec4 aWeight;
uniform vec4 uBones[BONES * 3];
out vec3 vRel, vNormal, vLocal;
out vec4 vMat, vCol;
void main() {
    vec4 r0 = vec4(0.0), r1 = vec4(0.0), r2 = vec4(0.0);
    for (int i = 0; i < 4; i++) {
        int b = int(aBone[i]) * 3;
        r0 += uBones[b] * aWeight[i]; r1 += uBones[b + 1] * aWeight[i]; r2 += uBones[b + 2] * aWeight[i];
    }
    vec4 p = vec4(aPos, 1.0);
    vRel = vec3(dot(r0, p), dot(r1, p), dot(r2, p)) - uEye[gl_ViewID_OVR].xyz;
    vNormal = vec3(dot(r0.xyz, aNormal), dot(r1.xyz, aNormal), dot(r2.xyz, aNormal));
    vCol = aCol; vMat = aMat; vLocal = aPos;
    gl_Position = uVP[gl_ViewID_OVR] * vec4(vRel, 1.0);
}
)";

static const char kSkyVs[] = R"(
layout(num_views = 2) in;
out vec3 vRel;
void main() {
    vec2 p = vec2(gl_VertexID == 1 ? 3.0 : -1.0, gl_VertexID == 2 ? 3.0 : -1.0);
    vec4 t = uTan[gl_ViewID_OVR];
    vec2 s = vec2(mix(-t.x, t.y, p.x * 0.5 + 0.5), mix(-t.w, t.z, p.y * 0.5 + 0.5));
    vRel = uFwd[gl_ViewID_OVR].xyz + uRight[gl_ViewID_OVR].xyz * s.x + uUp[gl_ViewID_OVR].xyz * s.y;
    gl_Position = vec4(p, 1.0, 1.0);
}
)";

static const char kFs[] = R"(
in vec3 vRel;
#if defined(KIND_FACADE) || defined(KIND_ROOF) || defined(KIND_GROUND) || defined(KIND_WATER)
in vec2 vUv;
flat in vec3 vNormal;
flat in vec4 vCol;
flat in uint vSeed;
flat in float vBay;
#elif defined(KIND_FLAT)
flat in vec3 vNormal;
flat in vec4 vCol;
#elif defined(KIND_HAND)
in vec3 vNormal, vLocal;
in vec4 vMat, vCol;
uniform vec3 uAccent;
#endif
layout(location = 0) out vec4 oColor;

float sat(float x) { return clamp(x, 0.0, 1.0); }
float pow5(float x) { float a = x * x; return a * a * x; }
uint hash(uint x, uint y, uint s) {
    uint h = x * 0x27d4eb2du ^ y * 0x165667b1u ^ s;
    h = (h ^ (h >> 15)) * 0x2c1b3c6du;
    return h ^ (h >> 13);
}
float unit(uint h) { return float(h >> 8) * (1.0 / 16777216.0); }
float integral(float t, float a, float on) { float f = floor(t); return f * on + clamp(t - f - a, 0.0, on); }
// Box-filtered pulse train of period 1, on in [a, b]: exact average over width w.
float pulse(float x, float a, float b, float w) {
    float on = b - a;
    return (integral(x + w * 0.5, a, on) - integral(x - w * 0.5, a, on)) / w;
}
vec3 skyColor(vec3 d, float disc) {
    float up = sat(d.y), s = sat(dot(d, kSun));
    float s2 = s * s, s4 = s2 * s2, s8 = s4 * s4, s16 = s8 * s8, s32 = s16 * s16, s64 = s32 * s32, s128 = s64 * s64, s256 = s128 * s128;
    float h = 1.0 - up, h2 = h * h, h6 = h2 * h2 * h2;
    vec3 c = mix(kZenith, mix(kHorizon, kHorizonSun, s4 * s2), h6);
    return c + vec3(.55, .30, .12) * (s32 * disc) + vec3(5.0, 3.4, 2.0) * (s256 * s256 * disc);
}
vec3 fogColor(vec3 d) {
    float s = sat(dot(d.xz, kSun.xz) * 1.03), s2 = s * s;
    return mix(vec3(.40, .27, .27), vec3(1.05, .56, .27), s2 * s2 * s2);
}
const float kDither[16] = float[16](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);
void finish(vec3 c) {
    c = max(c, 0.0);
    c = c / (c * 0.52 + 0.86);
    if (uMisc.y > 0.01) {
        float vr = mix(1.6, 0.42, uMisc.y);
        c *= 1.0 - smoothstep(vr, vr + 0.35, length((gl_FragCoord.xy - uAxis[VIEW].xy) * uAxis[VIEW].z));
    }
    ivec2 p = ivec2(gl_FragCoord.xy) & 3;
    vec3 g = sqrt(clamp(c, 0.0, 1.0)) + (kDither[p.y * 4 + p.x] - 7.5) * (1.0 / (16.0 * 255.0));
    // The look is graded for gamma 2; the target encodes sRGB, so undo exactly that curve.
    oColor = vec4(mix(g / 12.92, pow((max(g, 0.0) + 0.055) / 1.055, vec3(2.4)), step(0.04045, g)), 1.0);
}

#ifdef KIND_HAND
float noise(vec3 p) {
    vec3 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    ivec3 k = ivec3(i) + 512;
#define NX(b, c) mix(unit(hash(uint(k.x), uint(k.y + b), uint(k.z + c) * 7919u)), unit(hash(uint(k.x + 1), uint(k.y + b), uint(k.z + c) * 7919u)), f.x)
    return mix(mix(NX(0, 0), NX(1, 0), f.y), mix(NX(0, 1), NX(1, 1), f.y), f.z);
}
float edge(float x, float at) { return sat((x - at) / max(fwidth(x), 1e-4) + 0.5); }   // 0 below, 1 above, one pixel wide
#endif

void main() {
#ifdef KIND_SKY
    finish(skyColor(normalize(vRel), 1.0));
#else
    float dist = length(vRel);
    vec3 n = vRel / dist;
    float wy = uEye[VIEW].y + vRel.y;
#ifdef KIND_HAND
    vec3 N = normalize(vNormal);
#else
    vec3 N = vNormal;
#endif
    float lit = smoothstep(22.0, 58.0, wy) * max(0.0, dot(N, kSun));
    float amb = 0.75 + 0.25 * N.y + 0.12 * N.x;
    float occl = 0.42 + 0.58 * sat(wy * (1.0 / 45.0));
    vec3 light = kSunCol * lit + kAmb * (occl * amb * 1.9);
    vec3 c;
    float haze = 0.0015;
#if defined(KIND_FACADE) || defined(KIND_ROOF) || defined(KIND_GROUND) || defined(KIND_WATER)
    float u = vUv.x, v = vUv.y, fu = fwidth(u) + 1e-4, fv = fwidth(v) + 1e-4;
#endif
#if defined(KIND_FACADE)
    bool ribbon = vCol.a > 0.5;
    float cu = u / vBay, cv = v * (1.0 / 3.6), du = fu / vBay, dv = fv * (1.0 / 3.6);
    float win = pulse(cv, ribbon ? .20 : .26, .84, dv) * pulse(cu, ribbon ? .03 : .20, ribbon ? .97 : .80, du);
    uint cell = hash(uint(int(floor(cu)) + 4096), uint(int(floor(cv))), vSeed);
    float rnd = unit(cell), rnd2 = unit(cell * 0x5bd1e995u);
    float far = sat(max(du, dv) * 1.6 - .35);
    float on = mix(rnd < .24 ? .35 + rnd2 * .9 : 0.0, .19, far);
    float nd = dot(n, N);
    vec3 r = n - 2.0 * nd * N;
    float fres = .10 + .75 * pow5(1.0 - sat(abs(nd)));
    vec3 glass = vec3(.018, .026, .034) + min(skyColor(vec3(r.x, abs(r.y), r.z), .3), 1.6) * (fres * occl);
    glass += (rnd2 > .8 ? vec3(.75, .85, .95) : vec3(1.25, .74, .33)) * on;
    float tone = 1.0 - pulse(cv, .0, .07, dv) * .35 + (rnd2 - .5) * .10 * (1.0 - far);
    vec3 wall = vCol.rgb * light * tone;
    float near1 = sat(1.3 - max(fu, fv) * 9.0);
    float cy = v * (1.0 / .30), course = floor(cy), bx = u * (1.0 / .92) + course * .5;
    float joint = pulse(cy, 0.0, .07, fv * (1.0 / .30)) + pulse(bx, 0.0, .022, fu * (1.0 / .92));
    float block = unit(hash(uint(int(floor(bx)) + 4096), uint(int(course)), 77u));
    wall *= (1.0 - sat(joint) * .38) * (1.0 + (block - .5) * .22 * near1);
    float frame = pulse(cv, ribbon ? .17 : .235, .865, dv) * pulse(cu, ribbon ? .0 : .175, ribbon ? 1.0 : .825, du);
    float mull = pulse(cu, .488, .512, du);
    wall = mix(wall, light * .16, sat(frame));
    c = mix(wall, glass, win * (1.0 - mull));
#elif defined(KIND_ROOF)
    float seam = pulse(u * .25, 0.0, .03, fu * .25) + pulse(v * .25, 0.0, .03, fv * .25);
    float a = .20 * (1.0 - .4 * sat(seam));
    c = light * vec3(a, a, a * 1.05);
#elif defined(KIND_GROUND)
    const float P = PITCH, H = STREETHALF;
    float sx = abs(fract(u / P) * P - P * .5), sz = abs(fract(v / P) * P - P * .5);
    float ia = 1.0 / (max(fu, fv) + .02);
    float roadX = sat((H - 3.2 - sx) * ia + .5), roadZ = sat((H - 3.2 - sz) * ia + .5);
    float road = max(roadX, roadZ), crossing = roadX * roadZ;
    float dashZ = pulse(v * (1.0 / 7.0), 0.0, .45, fv * (1.0 / 7.0)), dashX = pulse(u * (1.0 / 7.0), 0.0, .45, fu * (1.0 / 7.0));
#define LINE(d, at, wd) (sat(((wd) - abs((d) - (at))) * ia + .5) * sat((wd) * 3.0 * ia))
    float marks = LINE(sx, 0.0, .10) * (1.0 - roadZ) + LINE(sz, 0.0, .10) * (1.0 - roadX)
                + LINE(sx, 3.7, .07) * dashZ * (1.0 - roadZ) + LINE(sz, 3.7, .07) * dashX * (1.0 - roadX);
    float zx = sat((1.4 - abs(sz - (H - .6))) * ia + .5) * roadX * pulse(u * (1.0 / 1.3), 0.0, .5, fu * (1.0 / 1.3));
    float zz = sat((1.4 - abs(sx - (H - .6))) * ia + .5) * roadZ * pulse(v * (1.0 / 1.3), 0.0, .5, fv * (1.0 / 1.3));
    marks = sat(marks * (1.0 - crossing) + (zx + zz) * (1.0 - crossing));
    float slabs = pulse(u * .5, 0.0, .03, fu * .5) + pulse(v * .5, 0.0, .03, fv * .5);
    float a = mix(.30 * (1.0 - .3 * sat(slabs)), .075, road);
    c = light * vec3(a, a, a * 1.08) + vec3(.55, .5, .42) * (marks * .45);
    float fr = .04 + .55 * pow5(1.0 - sat(abs(n.y)));
    c += min(skyColor(vec3(n.x, abs(n.y), n.z), 0.0), 1.5) * (fr * mix(.15, .55, road));
    float lx = abs(fract(u * (1.0 / 19.0)) - .5) * 19.0, lz = abs(fract(v * (1.0 / 19.0)) - .5) * 19.0;
    float ex = sx - (H - 2.0), ez = sz - (H - 2.0);
    float pool = 1.0 / (1.0 + (ex * ex + lz * lz) * .10) + 1.0 / (1.0 + (ez * ez + lx * lx) * .10);
    c += vec3(1.0, .62, .27) * (pool * (.05 + a * 1.5));
#elif defined(KIND_WATER)
    float t = uMisc.x;
    float rip = pulse(u * .05 + v * .021 + t * .05, 0.0, .5, (fu + fv) * .05) - .5;
    float t2 = pulse(v * .083 - u * .03 - t * .07, 0.0, .5, (fu + fv) * .083) - .5;
    vec3 sky = min(skyColor(vec3(n.x, sat(abs(n.y) + (rip + t2) * .05), n.z), 1.0), 2.0);
    c = vec3(.012, .03, .045) + sky * (.05 + .85 * pow5(1.0 - sat(abs(n.y))));
#elif defined(KIND_FLAT)
    bool glow = vCol.a > 0.5;
    c = glow ? vCol.rgb * 1.35 : vCol.rgb * light;
    if (glow) haze = 0.0008;
#elif defined(KIND_HAND)
    // Leather, cloth, rubber and metal, a forearm away: sky light, sun, and a mirrored sky by gloss.
    float metal = vMat.x, gloss = vMat.y, ao = vMat.z, glow = vMat.w;
    vec3 base = vCol.rgb * vCol.rgb;
    float close = sat(1.5 - dist * 1.6), height = 0.0;
    if (vCol.a < 0.5) {
        float side = vCol.r * 2.0 - 1.0, along = vCol.g * 0.060 - 0.020;
        vec3 q = vLocal * 1000.0;                                        // millimetres in the unbent glove
        float mm = length(fwidth(q)), fineWeave = sat(1.4 - mm * 2.6), fineGrain = sat(1.5 - mm * 1.4), fineRib = sat(1.4 - mm * 2.2);   // drop what a pixel cannot hold
        float grain = mix(.5, noise(q * 1.1), fineGrain), wear = noise(q * 0.09 + 7.0);
        // cloth back: a diagonal weave
        float weave = sin((q.x + q.z) * 4.2) * sin((q.x - q.z) * 4.2) * fineWeave;
        vec3 cloth = vec3(.036, .046, .062) * (1.0 + weave * .45 + (wear - .5) * .35);
        // leather palm with a suede patch let into it
        vec3 leather = vec3(.105, .058, .034) * (.72 + .56 * wear) * (.90 + .20 * grain);
        vec2 pc = (vLocal.xz - vec2(0.0, -.058)) / vec2(.0235, .0290);
        float patchR = pow(pow(abs(pc.x), 3.0) + pow(abs(pc.y), 3.0), 1.0 / 3.0), onPalm = step(side, -.30) * step(along, -.0195);
        float inPatch = (1.0 - edge(patchR, 1.0)) * onPalm;
        float stitch = step(.45, fract(atan(pc.y, pc.x) * 7.0)) * edge(patchR, .86) * (1.0 - edge(patchR, .91)) * onPalm * close;
        leather = mix(leather, vec3(.030, .031, .035) * (.8 + .4 * grain), inPatch);
        leather = mix(leather, uAccent * .30, stitch);
        // piping along the seam, a row of stitches beside it
        float palm = 1.0 - edge(side, -.10), pipe = (1.0 - palm) * (1.0 - edge(side, .05));
        float sew = edge(side, .17) * (1.0 - edge(side, .23)) * step(.4, fract(q.z * .30)) * close;
        base = mix(cloth, leather, palm);
        base = mix(base, vec3(.16, .17, .18), sew * .8);
        base = mix(base, uAccent * .40, pipe);
        gloss = mix(.05, mix(.20, .03, inPatch), palm);
        gloss = mix(gloss, .30, pipe);
        height = (grain - .5) * mix(.05, .16, palm);
        // moulded rubber finger ends with grip ribs
        float rubber = edge(along, .0062), rib = sin(along * 5200.0);
        base = mix(base, vec3(.017, .019, .023), rubber);
        base = mix(base, uAccent * .40, rubber * (1.0 - edge(along, .0074)));
        gloss = mix(gloss, .26, rubber);
        height = mix(height, rib * .10 * (1.0 - edge(side, -.2)), rubber) * fineRib;
        ao *= 1.0 - .55 * vCol.b;
    } else {
        height = (noise(vLocal * 1500.0) - .5) * .10 * (1.0 - metal) * step(gloss, .4);
        base *= mix(.82 + .36 * noise(vLocal * 120.0), 1.0, glow);
    }
    // Bump from screen-space derivatives of the height (millimetres).
    {
        vec3 px = dFdx(vRel), py = dFdy(vRel);
        float hx = dFdx(height) * .001, hy = dFdy(height) * .001;
        vec3 r1 = cross(py, N), r2 = cross(N, px);
        float det = dot(px, r1);
        N = normalize(abs(det) * N - close * sign(det) * (hx * r1 + hy * r2));
    }
    float nv = sat(-dot(n, N));
    vec3 r = reflect(n, N);
    vec3 around = mix(kAmb * .55, mix(kZenith * 2.2 + kAmb, kHorizon, .35), N.y * .5 + .5)       // soft light from the whole sky
                + kHorizonSun * (.34 * sat(dot(N, normalize(vec3(kSun.x, .1, kSun.z))) * .6 + .4));
    vec3 diff = base * (1.0 - metal) * (kSunCol * lit * 1.15 + around * (mix(.62, 1.0, occl) * ao * 1.35));
    float horizon = smoothstep(-.35, .25, r.y);
    vec3 env = mix(kAmb * .22, min(skyColor(normalize(vec3(r.x, abs(r.y), r.z)), 0.0), 1.6), horizon) * mix(.55, 1.0, occl);
    vec3 f0 = mix(vec3(.04), base * 1.15, metal);
    vec3 fres = f0 + (vec3(max(gloss, .04)) - f0 * step(f0, vec3(gloss))) * pow5(1.0 - nv) * .8;
    vec3 h = normalize(kSun - n);
    float e = exp2(3.0 + gloss * 7.0);
    float spec = pow(sat(dot(N, h)), e) * (e * .04 + .2);
    c = diff + env * fres * ao * mix(gloss, 1.0, metal) * 1.5 + kSunCol * fres * (spec * lit * 2.0);
    c = mix(c, base * 1.5, glow);
#endif
    float k = dist * haze;
    float keep = 1.0 / (1.0 + k + k * k * .5 + k * k * k * .18);
    finish(mix(fogColor(n), c, keep));
#endif
}
)";
