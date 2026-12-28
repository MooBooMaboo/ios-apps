#ifndef DUSKLINE_AIR
#define DUSKLINE_AIR
// One sky for everything: background, fog, window reflections, water and gloves all read these.
// Daylight.cs sets them. All colours are linear. Shaders work in game space: Unity's world with z flipped.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

float4 _SunDir;        // towards the sun, or the moon
float4 _SunCol;        // its light on a wall
float4 _DiscCol;
float4 _HaloCol;       // glow round the disc
float4 _FarCol;        // horizon away from the sun
float4 _NearCol;       // horizon under the sun
float4 _MidFar;
float4 _MidNear;
float4 _TopCol;
float4 _AmbLow;        // light from the street side
float4 _AmbHigh;       // light from the sky side
float4 _WarmCol;       // spill from the bright horizon
float4 _CloudDark;
float4 _CloudLit;
float4 _Night;         // lamps, share of windows lit, stars, haze
float4 _Clock;         // seconds, wrapped every 2000

float3 Game(float3 p) { return float3(p.x, p.y, -p.z); }
float3 Eye() { return Game(_WorldSpaceCameraPos.xyz); }

float hash12(float2 p) { float3 q = frac(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float vnoise(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(hash12(i), hash12(i + float2(1, 0)), f.x), lerp(hash12(i + float2(0, 1)), hash12(i + 1.0), f.x), f.y);
}
float gmod(float a, float b) { return a - b * floor(a / b); }

float3 SkyBase(float3 d)
{
    float y = max(d.y, 0.0);
    float s = dot(normalize(float3(d.x, 0, d.z) + 1e-5), normalize(float3(_SunDir.x, 0, _SunDir.z))) * 0.5 + 0.5;
    float3 c = lerp(lerp(_FarCol.rgb, _NearCol.rgb, s * s * s), lerp(_MidFar.rgb, _MidNear.rgb, s * s), smoothstep(0.0, 0.17, y));
    return lerp(c, _TopCol.rgb, smoothstep(0.07, 0.62, y));
}
float3 Fogged(float3 col, float3 wp, float3 cam)
{
    float3 v = wp - cam; float dist = length(v); v /= max(dist, 1e-3);
    float low = exp(-max(wp.y, 0.0) * 0.014);
    float f = 1.0 - exp(-pow(dist * (0.00080 + 0.00085 * low) * _Night.w, 1.25));
    return lerp(col, SkyBase(float3(v.x, max(v.y, 0.0) * 0.6, v.z)) * 0.80, saturate(f));
}
// Exact box filter of a repeating [a,b] stripe: crisp close up, no shimmer far away.
float stripe(float x, float a, float b, float w)
{
    float lo = x - w * 0.5, hi = x + w * 0.5, k = b - a;
    return saturate(((floor(hi) - floor(lo)) * k + clamp(frac(hi) - a, 0.0, k) - clamp(frac(lo) - a, 0.0, k)) / w);
}

// The shadow map stores, for every spot on the island, the height above which the sun is visible.
// One lookup gives real shadows on streets, roofs and walls alike. The sky map does the same for open sky:
// r = how much of it the ground sees, g = height at which walls have most of it back.
TEXTURE2D(_ShadowMap); SAMPLER(sampler_ShadowMap);
TEXTURE2D(_SkyMap); SAMPLER(sampler_SkyMap);
#define ISLE float2(912.0, 1072.0)
#define MAP_TOP 300.0
float SunReaches(float3 p, float3 n)
{
    float2 uv = (p.xz + n.xz * 1.4) / ISLE + 0.5;
    float soft = 0.8 + 2.5 * saturate(1.0 - _SunDir.y * 1.6);
    float open = smoothstep(-soft * 0.4, soft, p.y + 0.3 - SAMPLE_TEXTURE2D_LOD(_ShadowMap, sampler_ShadowMap, uv, 0).r * MAP_TOP);
    return all(uv == saturate(uv)) ? open : 1.0;
}
float SkySeen(float3 p, float3 n)
{
    float2 uv = (p.xz + n.xz * 2.0) / ISLE + 0.5;
    float2 m = SAMPLE_TEXTURE2D_LOD(_SkyMap, sampler_SkyMap, uv, 0).rg;
    return all(uv == saturate(uv)) ? lerp(m.r, 1.0, saturate(p.y / max(m.g * MAP_TOP, 1.0))) : 1.0;
}

// Filmic curve, the same one the original shipped with. Runs here so the headset needs no post-processing pass.
float3 Tone(float3 c)
{
    c = max(c, 0.0) * 1.15;
    const float A = 0.88, B = 0.60, C = 0.10, D = 0.20, E = 0.01, F = 0.30, W = 3.0;
    float3 t = (c * (A * c + C * B) + D * E) / (c * (A * c + B) + D * F) - E / F;
    float w = (W * (A * W + C * B) + D * E) / (W * (A * W + B) + D * F) - E / F;
    return saturate(t / w);
}
float Dither(float2 px) { return (hash12(px) - 0.5) * 0.0035; }
#endif
