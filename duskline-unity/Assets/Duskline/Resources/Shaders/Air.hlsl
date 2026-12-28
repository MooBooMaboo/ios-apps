#ifndef DUSKLINE_AIR
#define DUSKLINE_AIR
// One sky for everything: background, fog, window reflections, water and gloves all read these.
// Daylight.cs sets them. half: colours need no more, and headsets do that sum twice as fast. All colours are linear. Shaders work in game space: Unity's world with z flipped.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

float4 _SunDir;        // towards the sun, or the moon
half4 _SunCol;        // its light on a wall
half4 _DiscCol;
half4 _HaloCol;       // glow round the disc
half4 _FarCol;        // horizon away from the sun
half4 _NearCol;       // horizon under the sun
half4 _MidFar;
half4 _MidNear;
half4 _TopCol;
half4 _AmbLow;        // light from the street side
half4 _AmbHigh;       // light from the sky side
half4 _WarmCol;       // spill from the bright horizon
half4 _CloudDark;
half4 _CloudLit;
half4 _Night;         // lamps, share of windows lit, stars, haze
float4 _Clock;         // seconds, wrapped every 2000
float4 _SunFlat;       // xy: the sun's compass direction
float _Rooms;          // how much this headset can take: 1 = everything, 0.5 = most of it, 0 = the plain city

float3 Game(float3 p) { return float3(p.x, p.y, -p.z); }
float3 Eye() { return Game(_WorldSpaceCameraPos.xyz); }

float hash12(float2 p) { float3 q = frac(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
// Smooth random numbers, four at a time, read from a small table: a headset has no time to work them out.
TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);
half4 noise4(float2 p)
{
    float2 i = floor(p), f = p - i; f = f * f * (3.0 - 2.0 * f);
    return SAMPLE_TEXTURE2D_LOD(_NoiseMap, sampler_NoiseMap, (i + f + 0.5) / 128.0, 0);
}
half vnoise(float2 p) { return noise4(p).r; }
float gmod(float a, float b) { return a - b * floor(a / b); }

// The clear sky in any direction, looked up in what Daylight.cs paints: across = angle from the sun, up = root of the height.
TEXTURE2D(_SkyLook); SAMPLER(sampler_SkyLook);
half3 SkyBase(float3 d)
{
    float s = dot(d.xz, _SunFlat.xy) * rsqrt(dot(d.xz, d.xz) + 1e-6);
    return SAMPLE_TEXTURE2D_LOD(_SkyLook, sampler_SkyLook, float2(s * 0.484375 + 0.5, sqrt(saturate(d.y)) * 0.9921875 + 0.00390625), 0).rgb;
}
half3 Fogged(half3 col, float3 wp, float3 v, float dist)
{
    float low = exp(-max(wp.y, 0.0) * 0.014);
    float thick = dist * (0.00080 + 0.00085 * low) * _Night.w; half f = 1.0 - exp(-thick * sqrt(sqrt(thick)));
    half toward = max(dot(v, _SunDir.xyz), 0.0); toward *= toward; toward *= toward;            // haze glows round the sun
    return lerp(col, SkyBase(float3(v.x, v.y * 0.6, v.z)) * 0.80 + _HaloCol.rgb * (toward * toward * 0.22), saturate(f));
}
half3 Fogged(half3 col, float3 wp, float3 cam) { float3 v = wp - cam; float dist = max(length(v), 1e-3); return Fogged(col, wp, v / dist, dist); }
// Exact box filter of a repeating [a,b] stripe: crisp close up, no shimmer far away.
half stripe(float x, float a, float b, float w)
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
half SunReaches(float3 p, float3 n)
{
    float2 uv = (p.xz + n.xz * 1.4) / ISLE + 0.5;
    float soft = 0.8 + 2.5 * saturate(1.0 - _SunDir.y * 1.6);
    half open = smoothstep(-soft * 0.4, soft, p.y + 0.3 - SAMPLE_TEXTURE2D_LOD(_ShadowMap, sampler_ShadowMap, uv, 0).r * MAP_TOP);
    return all(uv == saturate(uv)) ? open : 1.0;
}
half SkySeen(float3 p, float3 n)
{
    float2 uv = (p.xz + n.xz * 2.0) / ISLE + 0.5;
    half2 m = SAMPLE_TEXTURE2D_LOD(_SkyMap, sampler_SkyMap, uv, 0).rg;
    return all(uv == saturate(uv)) ? lerp(m.r, 1.0, saturate(p.y / max(m.g * MAP_TOP, 1.0))) : 1.0;
}

// Highlight of the sun and the sheen of the sky on something of this roughness. reflected: what lies in the mirror direction.
half3 Shine(float3 v, float3 n, half rough, half sunned, half3 reflected)
{
    float3 h = normalize(_SunDir.xyz - v); float a = rough * rough, a2 = a * a, nh = saturate(dot(n, h)), lh = saturate(dot(_SunDir.xyz, h)), d = nh * nh * (a2 - 1.0) + 1.00001;
    float spec = a2 / (d * d * max(0.1, lh * lh) * (a * 4.0 + 2.0));
    half graze = 1.0 - saturate(-dot(v, n)); graze *= graze; graze *= graze;
    return _SunCol.rgb * sunned * saturate(dot(n, _SunDir.xyz)) * min(spec, 24.0) * 0.05 + reflected * (0.035 + 0.42 * graze) * (1.0 - rough) * (1.0 - rough) * 1.6;
}

// Filmic curve, the same one the original shipped with. Runs here so the headset needs no post-processing pass.
half3 Tone(half3 c)
{
    // ((c (A c + C B) + D E) / (c (A c + B) + D F) - E / F) / white, with A 0.88, B 0.60, C 0.10, D 0.20, E 0.01, F 0.30, white at 3, exposure 1.15
    c = max(c, 0.0); half3 a = c * 1.1638;
    return saturate((c * (a + 0.069) + 0.002) / (c * (a + 0.69) + 0.06) * 1.217391 - 0.040580);
}
half Dither(float2 px) { return (hash12(px) - 0.5) * 0.0035; }
#endif
