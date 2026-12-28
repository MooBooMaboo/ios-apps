#include <metal_stdlib>
using namespace metal;

// Layouts mirror Meshes.swift, FXBuilder.swift and Renderer.swift.

struct Uniforms {
    float4x4 viewProj;
    float4x4 shadow;
    float4x4 viewToWorld;
    float4 eye;         // xyz, w = game clock
    float4 screen;      // tan(half fov) x, y, radial blur amount, unused
};
struct StaticVertex { packed_float3 p; uint n; uint c; packed_float3 uvs; };
struct SkinVertex { packed_float3 p; uint n; uint c; uchar4 b; };
struct FXVertex { packed_float3 p; packed_float2 uv; packed_float4 c; float kind; };

constant float3 SUN = float3(0.5698, 0.4559, 0.6838);
constant float3 SUN_COLOR = float3(1.0, 0.74, 0.52) * 2.35;

// MARK: Sky and noise

static float hash21(float2 p) {
    p = fract(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}
static float noise(float2 p) {
    float2 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash21(i), hash21(i + float2(1, 0)), f.x), mix(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), f.x), f.y);
}
static float3 sky(float3 d) {
    float y = max(d.y, 0.0), s = max(dot(d, SUN), 0.0);
    float3 c = mix(float3(0.98, 0.60, 0.40), float3(0.42, 0.50, 0.62), smoothstep(0.0, 0.28, y));
    c = mix(c, float3(0.13, 0.25, 0.42), smoothstep(0.2, 0.85, y));
    c += float3(1.0, 0.55, 0.25) * (pow(s, 6.0) * 0.35 + pow(s, 48.0) * 0.6);
    if (d.y > 0.02) {
        float2 q = d.xz / (d.y + 0.12);
        float n = noise(q * 1.3) * 0.55 + noise(q * 3.1) * 0.3 + noise(q * 7.0) * 0.15;
        float k = smoothstep(0.5, 0.8, n) * smoothstep(0.02, 0.2, d.y);
        c = mix(c, float3(1.0, 0.70, 0.52) * (0.75 + 0.7 * pow(s, 3.0)), k * 0.55);
    }
    return c;
}
static float3 fogColor(float3 d) { return sky(normalize(float3(d.x, max(d.y, 0.0) * 0.35 + 0.015, d.z))); }
static float3 ambient(float3 n) { return mix(float3(0.30, 0.22, 0.20), float3(0.34, 0.42, 0.56), n.y * 0.5 + 0.5) * 1.05; }

static float shadowAt(float3 sp, depth2d<float> map) {
    constexpr sampler cmp(coord::normalized, address::clamp_to_edge, filter::linear, compare_func::less_equal);
    if (any(sp < 0.002) || any(sp > 0.998)) return 1.0;
    float s = 0.0;
    for (int i = 0; i < 4; i++) {
        float2 q = (float2(i & 1, i >> 1) - 0.5) * 1.4 / 2048.0;
        s += map.sample_compare(cmp, sp.xy + q, sp.z - 0.0006);
    }
    float e = max(abs(sp.x - 0.5), abs(sp.y - 0.5)) * 2.0;
    return mix(s * 0.25, 1.0, smoothstep(0.85, 1.0, e));
}
static float3 toShadow(float4x4 m, float3 p) {
    float4 s = m * float4(p, 1.0);
    return float3(s.x * 0.5 + 0.5, 0.5 - s.y * 0.5, s.z);
}

// MARK: City

struct StaticOut {
    float4 pos [[position]];
    float3 world, normal, uvs, shadow;
    float3 color;
    float mat [[flat]];
};
vertex StaticOut staticVertex(uint id [[vertex_id]], const device StaticVertex *v [[buffer(0)]], constant Uniforms &u [[buffer(1)]]) {
    StaticVertex a = v[id];
    StaticOut o;
    float4 c = unpack_unorm4x8_to_float(a.c);
    o.world = float3(a.p);
    o.normal = unpack_snorm4x8_to_float(a.n).xyz;
    o.uvs = float3(a.uvs);
    o.color = c.rgb;
    o.mat = round(c.a * 255.0);
    o.shadow = toShadow(u.shadow, o.world + o.normal * 0.12);
    o.pos = u.viewProj * float4(o.world, 1.0);
    return o;
}
vertex float4 staticShadow(uint id [[vertex_id]], const device StaticVertex *v [[buffer(0)]], constant Uniforms &u [[buffer(1)]]) {
    return u.shadow * float4(float3(v[id].p), 1.0);
}

fragment float4 staticFragment(StaticOut in [[stage_in]], constant Uniforms &u [[buffer(1)]], depth2d<float> map [[texture(0)]]) {
    float3 wp = in.world, U = in.uvs;
    float3 n = normalize(in.normal), v = normalize(u.eye.xyz - wp);
    float dist = length(u.eye.xyz - wp);
    float3 a = in.color * in.color, em = 0.0;
    int m = int(in.mat + 0.5);
    float spec = 0.0, up = step(0.7, n.y);

    // Derivatives must be taken outside the branches.
    float fl = m == 2 ? 3.4 : 3.6, bay = m == 2 ? 1.7 : (m == 3 ? 2.4 : (m == 4 ? 1.5 : 3.0));
    float2 g = float2(U.x / bay, U.y / fl), fw = fwidth(g);

    if (m >= 1 && m <= 4 && up < 0.5) { // facades
        float2 id = floor(g), f = fract(g);
        float det = 1.0 - smoothstep(0.35, 1.1, fw.x + fw.y);
        float2 lo = m == 2 ? float2(0.05, 0.08) : (m == 4 ? float2(0.22, 0.0) : float2(0.24, 0.26));
        float2 hi = m == 2 ? float2(0.95, 0.92) : (m == 4 ? float2(0.78, 1.0) : float2(0.76, 0.84));
        float2 aa = fw * 0.8 + 0.001;
        float2 w2 = smoothstep(lo - aa, lo + aa, f) * (1.0 - smoothstep(hi - aa, hi + aa, f));
        float win = w2.x * w2.y;
        float2 wq = (f - lo) / (hi - lo);
        float bars = max(1.0 - smoothstep(0.02, 0.045, abs(wq.x - 0.5)), 1.0 - smoothstep(0.015, 0.03, abs(wq.y - 0.62)));
        if (m != 2) win *= 1.0 - bars * 0.9 * (1.0 - smoothstep(12.0, 45.0, dist));
        if (U.y < 4.2 && m != 2) win *= 0.6;
        win = mix((hi.x - lo.x) * (hi.y - lo.y) * 0.8, win, det);
        float r = hash21(id + floor(U.z * 97.0) + floor(n.xz * 3.0) * 7.0), on = step(0.80, r);
        a *= mix(1.0, 0.72, (1.0 - win) * smoothstep(hi.y, hi.y + 0.1, f.y) * det * 0.6);
        if (m == 3) a *= mix(1.0, 0.86 + 0.14 * hash21(floor(float2(U.x * 2.4 + floor(U.y * 6.0) * 0.5, U.y * 6.0))), 1.0 - smoothstep(4.0, 28.0, dist));
        if (m == 4) a *= mix(1.0, 0.8 + 0.3 * abs(fract(U.x / 0.5) - 0.5), 1.0 - smoothstep(10.0, 60.0, dist));
        float3 R = reflect(-v, n);
        float3 refl = sky(float3(R.x, abs(R.y) * 0.6 + 0.03, R.z)) * (0.35 + 0.65 * pow(1.0 - max(dot(n, v), 0.0), 3.0));
        float3 glass = (m == 2 ? a * 0.30 : float3(0.035, 0.045, 0.06)) + refl * (m == 2 ? 0.62 : 0.42);
        float3 lamp = mix(float3(1.0, 0.62, 0.30), float3(1.0, 0.82, 0.58), hash21(id + 3.1)) * (1.1 + 0.7 * hash21(id * 1.7));
        em = win * (glass * (1.0 - on * 0.7) + lamp * mix(0.2, on, det) * 0.9);
        a *= 1.0 - win * 0.95;
        a *= 1.0 - step(U.y, 4.2) * 0.25;
    } else if (m == 10) { // streets and squares
        float2 q = abs(fract(wp.xz / 76.0 + 0.5) - 0.5) * 76.0;
        float e = max(q.x, q.y);
        if (U.z < 0.5) {
            float road = smoothstep(30.9, 31.1, e);
            float3 tar = float3(0.085, 0.082, 0.09) * (0.85 + 0.3 * noise(wp.xz * 0.7));
            float3 paving = float3(0.40, 0.35, 0.31) * (0.9 + 0.1 * step(0.04, fract(wp.x * 0.5)) * step(0.04, fract(wp.z * 0.5)));
            a = mix(paving, tar, road);
            float crossing = q.x > 31.0 && q.y > 31.0 ? 1.0 : 0.0;
            float along = q.x > q.y ? wp.z : wp.x, across = q.x > q.y ? wp.x : wp.z;
            float line = step(37.86, e) * step(0.45, fract(along / 6.0)) * (1.0 - crossing);
            float mn = min(q.x, q.y);
            float zebra = road * (1.0 - crossing) * step(27.6, mn) * step(mn, 30.4) * step(0.5, fract(across / 1.3));
            a = mix(a, float3(0.75, 0.68, 0.55), max(line, zebra * 0.8) * mix(0.45, 1.0, 1.0 - smoothstep(60.0, 220.0, dist)));
            a *= mix(0.55, 1.0, smoothstep(0.0, 0.25, abs(e - 31.0)));
        } else {
            a = float3(0.42, 0.35, 0.29) * (0.88 + 0.12 * step(0.05, fract(wp.x * 0.33)) * step(0.05, fract(wp.z * 0.33)));
        }
    } else if (m == 11) { // water
        float k = 1.0 - smoothstep(40.0, 420.0, dist);
        float2 q = wp.xz + float2(u.eye.w * 0.9, u.eye.w * 0.5);
        float3 w = normalize(float3((noise(q * 0.35) - 0.5) * 0.16 * k + (noise(q * 1.3) - 0.5) * 0.12 * k, 1.0,
                                    (noise(q * 0.35 + 9.0) - 0.5) * 0.16 * k + (noise(q * 1.3 + 5.0) - 0.5) * 0.12 * k));
        float3 R = reflect(-v, w);
        R.y = abs(R.y);
        float F = 0.04 + 0.96 * pow(1.0 - max(dot(w, v), 0.0), 5.0);
        a = float3(0.012, 0.06, 0.075);
        em = sky(R) * F * 0.9 + SUN_COLOR * pow(max(dot(R, SUN), 0.0), 220.0) * 1.5;
    } else if (m == 12) {
        a *= 0.7 + 0.6 * noise(wp.xz * 5.0 + wp.y * 3.0);
    } else if (m == 13) {
        em = a * 5.0;
        a *= 0.2;
    } else if (m == 14) {
        em = in.color * in.color * 2.6 * (0.75 + 0.25 * step(0.3, fract(U.y * 0.5)));
        a *= 0.1;
    } else if (m == 15) {
        float3 R = reflect(-v, n);
        em = sky(float3(R.x, abs(R.y), R.z)) * 0.3 + a * 0.35 * step(0.08, fract(U.x * 1.2)) * step(0.08, fract(U.y * 1.2));
        a *= 0.3;
    } else if (m == 5 || m == 6) {
        spec = 0.5;
    } else if (up > 0.5) {
        a *= 0.86 + 0.2 * noise(wp.xz * 0.9);
    }

    float s = shadowAt(in.shadow, map), nl = max(dot(n, SUN), 0.0);
    float ao = m < 8 && up < 0.5 ? mix(0.55, 1.0, smoothstep(0.0, 7.0, wp.y)) : 1.0;
    float3 c = a * (ambient(n) * ao + SUN_COLOR * nl * s) + em;
    c += SUN_COLOR * spec * pow(max(dot(n, normalize(v + SUN)), 0.0), 50.0) * s;
    float fog = 1.0 - exp(-max(dist - 20.0, 0.0) * 0.0017 * exp(-max(wp.y, 0.0) * 0.004));
    return float4(mix(c, fogColor(-v), clamp(fog, 0.0, 0.94)), 1.0);
}

// MARK: Characters

struct SkinOut {
    float4 pos [[position]];
    float3 world, normal, shadow;
    float4 color;
    float gloss;
};
static float4x4 blended(uchar4 b, const device float4x4 *bones) {
    float w = float(b.z) / 255.0;
    return bones[b.x] * (1.0 - w) + bones[b.y] * w;
}
vertex SkinOut skinVertex(uint id [[vertex_id]], const device SkinVertex *v [[buffer(0)]], constant Uniforms &u [[buffer(1)]],
                          const device float4x4 *bones [[buffer(2)]]) {
    SkinVertex a = v[id];
    float4x4 m = blended(a.b, bones);
    SkinOut o;
    o.world = (m * float4(float3(a.p), 1.0)).xyz;
    o.normal = normalize((m * float4(unpack_snorm4x8_to_float(a.n).xyz, 0.0)).xyz);
    o.color = unpack_unorm4x8_to_float(a.c);
    o.gloss = float(a.b.w) / 255.0;
    o.shadow = toShadow(u.shadow, o.world + o.normal * 0.03);
    o.pos = u.viewProj * float4(o.world, 1.0);
    return o;
}
vertex float4 skinShadow(uint id [[vertex_id]], const device SkinVertex *v [[buffer(0)]], constant Uniforms &u [[buffer(1)]],
                         const device float4x4 *bones [[buffer(2)]]) {
    return u.shadow * (blended(v[id].b, bones) * float4(float3(v[id].p), 1.0));
}
fragment float4 skinFragment(SkinOut in [[stage_in]], constant Uniforms &u [[buffer(1)]], constant float4 &tint [[buffer(3)]],
                             depth2d<float> map [[texture(0)]]) {
    // tint.x = hit flash, tint.y = dissolve
    if (tint.y > 0.0 && hash21(floor(in.world.xz * 40.0) + floor(in.world.y * 40.0)) < tint.y) discard_fragment();
    float3 n = normalize(in.normal), v = normalize(u.eye.xyz - in.world);
    float3 a = in.color.rgb * in.color.rgb;
    float s = shadowAt(in.shadow, map);
    float d = smoothstep(-0.08, 0.55, dot(n, SUN)) * s;
    float3 c = a * (ambient(n) * 1.25 + SUN_COLOR * d);
    c += SUN_COLOR * in.gloss * 0.55 * pow(max(dot(n, normalize(v + SUN)), 0.0), mix(12.0, 90.0, in.gloss)) * s;
    c += sky(normalize(reflect(-v, n) + float3(0, 0.4, 0))) * pow(1.0 - max(dot(n, v), 0.0), 3.2) * 0.7;
    c += a * in.color.a * 1.7;
    c = mix(c, float3(3.0, 2.4, 1.8), tint.x);
    float dist = length(u.eye.xyz - in.world);
    c = mix(c, fogColor(-v), clamp(1.0 - exp(-max(dist - 20.0, 0.0) * 0.0017), 0.0, 0.9));
    return float4(c, 1.0);
}

// MARK: Sky

struct SkyOut { float4 pos [[position]]; float3 dir; };
vertex SkyOut skyVertex(uint id [[vertex_id]], constant Uniforms &u [[buffer(1)]]) {
    float2 q = float2(id == 1 ? 3.0 : -1.0, id == 2 ? 3.0 : -1.0);
    SkyOut o;
    o.dir = (u.viewToWorld * float4(q * u.screen.xy, -1.0, 0.0)).xyz;
    o.pos = float4(q, 1.0, 1.0);
    return o;
}
fragment float4 skyFragment(SkyOut in [[stage_in]]) {
    float3 d = normalize(in.dir);
    return float4(sky(d) + SUN_COLOR * 4.0 * smoothstep(0.9994, 0.9998, dot(d, SUN)), 1.0);
}

// MARK: Effects (premultiplied; additive ones leave alpha at zero)

struct FXOut { float4 pos [[position]]; float2 uv; float4 color; float kind [[flat]]; };
vertex FXOut fxVertex(uint id [[vertex_id]], const device FXVertex *v [[buffer(0)]], constant Uniforms &u [[buffer(1)]]) {
    FXVertex a = v[id];
    FXOut o;
    o.pos = u.viewProj * float4(float3(a.p), 1.0);
    o.uv = float2(a.uv);
    o.color = float4(a.c);
    o.kind = a.kind;
    return o;
}
fragment float4 fxFragment(FXOut in [[stage_in]]) {
    float add = step(9.5, in.kind);
    int k = int(in.kind - add * 10.0 + 0.5);
    float2 q = in.uv * 2.0 - 1.0;
    float r = length(q), m = 1.0;
    if (k == 1) m = smoothstep(1.0, 0.1, r);
    else if (k == 2) m = smoothstep(0.72, 0.86, r) * (1.0 - smoothstep(0.9, 1.0, r));
    else if (k == 3) m = (1.0 - abs(q.x)) * (1.0 - abs(q.x)) * smoothstep(0.0, 0.5, in.uv.y);
    else if (k == 4) m = pow(max(1.0 - abs(q.x), 0.0), 1.5) * pow(max(1.0 - in.uv.y, 0.0), 1.5);
    float4 c = in.color;
    if (k == 0 && add < 0.5) return float4(c.rgb * c.rgb * 2.2 * c.a, c.a);
    return float4(c.rgb * m * c.a, m * c.a * (1.0 - add));
}

// MARK: Post

struct QuadOut { float4 pos [[position]]; float2 uv; };
vertex QuadOut quadVertex(uint id [[vertex_id]]) {
    float2 q = float2(id == 1 ? 3.0 : -1.0, id == 2 ? 3.0 : -1.0);
    QuadOut o;
    o.pos = float4(q, 0.0, 1.0);
    o.uv = float2(q.x * 0.5 + 0.5, 0.5 - q.y * 0.5);
    return o;
}
constexpr sampler smooth_(coord::normalized, address::clamp_to_edge, filter::linear);

/// step.xy = texel step, step.z = bright-pass threshold (0 on the second pass).
fragment float4 blurFragment(QuadOut in [[stage_in]], constant float4 &step_ [[buffer(0)]], texture2d<float> t [[texture(0)]]) {
    float3 c = 0.0;
    float w = 0.0;
    for (int i = -6; i <= 6; i++) {
        float g = exp(-float(i * i) / 14.0);
        float3 s = t.sample(smooth_, in.uv + step_.xy * float(i)).rgb;
        if (step_.z > 0.0) s = min(max(s - step_.z, 0.0), 6.0);
        c += s * g;
        w += g;
    }
    return float4(c / w, 1.0);
}
fragment float4 finalFragment(QuadOut in [[stage_in]], constant Uniforms &u [[buffer(1)]], texture2d<float> t [[texture(0)]],
                              texture2d<float> bloom [[texture(1)]]) {
    float2 q = in.uv - 0.5;
    float r = length(q), k = u.screen.z * 0.045 * smoothstep(0.18, 0.7, r);
    float3 c = 0.0;
    for (int i = 0; i < 6; i++) c += t.sample(smooth_, in.uv - q * k * float(i) / 6.0).rgb;
    c = c / 6.0 + bloom.sample(smooth_, in.uv).rgb * 0.55;
    c *= 1.0 - 0.55 * smoothstep(0.35, 0.85, r);
    c *= 0.72;
    c = clamp((c * (2.51 * c + 0.03)) / (c * (2.43 * c + 0.59) + 0.14), 0.0, 1.0);
    c = pow(c, 1.0 / 2.2);
    return float4(mix(c, c * c * (3.0 - 2.0 * c), 0.25), 1.0);
}
