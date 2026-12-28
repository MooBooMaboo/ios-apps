#ifndef DUSKLINE_SURFACE
#define DUSKLINE_SURFACE
// Tiling materials from Tools/build_surfaces.py, and a view of the city for things that mirror it.
TEXTURE2D_ARRAY(_SurfaceLook); SAMPLER(sampler_SurfaceLook);
TEXTURE2D_ARRAY(_SurfaceForm); SAMPLER(sampler_SurfaceForm);
TEXTURE2D(_CityMap); SAMPLER(sampler_CityMap);       // rgb: wall colour of what stands here, a: its height / 300 m

#define BRICK 0.0
#define STONE 1.0
#define CONCRETE 2.0
#define METAL 3.0
#define PLASTER 4.0
#define GRAVEL 5.0
#define PLANKS 6.0
#define STEEL 7.0
#define ASPHALT 8.0
#define PAVING 9.0
#define GRASS 10.0
#define BARK 11.0
#define GRANITE 12.0
#define TILES 13.0
// Metres one tile covers, and what brings its average colour to 1 so that a wall keeps its own tint.
static const float2 SKINS[14] = { float2(2.56, 7.09), float2(3.2, 5.21), float2(3.0, 4.93), float2(2.4, 4.34), float2(3.0, 4.92), float2(2.0, 4.51), float2(1.6, 6.14),
                                  float2(2.0, 5.01), float2(3.0, 8.41), float2(3.6, 4.85), float2(1.5, 12.12), float2(1.2, 6.38), float2(1.2, 6.58), float2(1.2, 4.33) };

struct Skin { half3 tone; half2 slope; half rough; };
Skin Covering(float2 metres, float layer, float2 skin)
{
    Skin s; float2 uv = metres / skin.x;
    s.tone = SAMPLE_TEXTURE2D_ARRAY(_SurfaceLook, sampler_SurfaceLook, uv, layer).rgb * skin.y;
    half3 f = SAMPLE_TEXTURE2D_ARRAY(_SurfaceForm, sampler_SurfaceForm, uv, layer).rgb;
    s.slope = f.xy * 2.0 - 1.0; s.rough = f.z;
    return s;
}
half3 Tone1(float2 metres, float layer, float2 skin) { return SAMPLE_TEXTURE2D_ARRAY(_SurfaceLook, sampler_SurfaceLook, metres / skin.x, layer).rgb * skin.y; }       // its colour only
Skin Covering(float2 metres, float layer) { return Covering(metres, layer, SKINS[(int)layer]); }

// Follow a ray from p until it meets a building, and say what colour that is. rough = 0 mirror .. 1 blurred;
// spread: how far apart neighbouring pixels start, and how far their rays part per metre.
half3 CityRay(float3 p, float3 r, float rough, float2 spread)
{
    half3 sky = SkyBase(float3(r.x, abs(r.y), r.z));
    float3 d = r / max(length(r.xz), 0.05);
    if (_Rooms < 0.5 || d.y > 6.0) return sky;
    float s = 2.5, last = 0.0, hit = 0.0, gap = 9.0; float4 m = 0.0; half3 grazed = 0.0;
    for (int k = 0; k < 8; k++)
    {
        float3 q = p + d * s;
        m = SAMPLE_TEXTURE2D_LOD(_CityMap, sampler_CityMap, q.xz / ISLE + 0.5, 0);
        if (q.y < m.a * MAP_TOP) { hit = 1.0; break; }
        float miss = (q.y - m.a * MAP_TOP) / s; if (miss < gap && m.a > 0.01) { gap = miss; grazed = m.rgb; }
        last = s; s *= 1.66;
    }
    half3 fill = lerp(_AmbLow.rgb, _AmbHigh.rgb, 0.5) * 0.80 + _WarmCol.rgb * 0.30;
    if (hit < 0.5) return lerp(sky, grazed * fill, 0.9 * saturate(1.0 - gap / max(rough * 0.9 + spread.y * 2.0, 0.004)));       // the edge of a roof, as soft as the mirror is
    float lo = last, hi = s;
    for (int j = 0; j < 3; j++) { float mid = (lo + hi) * 0.5; float3 q = p + d * mid; if (q.y < SAMPLE_TEXTURE2D_LOD(_CityMap, sampler_CityMap, q.xz / ISLE + 0.5, 0).a * MAP_TOP) hi = mid; else lo = mid; }
    float3 at = p + d * hi; m = SAMPLE_TEXTURE2D_LOD(_CityMap, sampler_CityMap, (p.xz + d.xz * (hi + 1.0)) / ISLE + 0.5, 0);
    float2 cell = float2((at.x + at.z) / 2.8, at.y / 3.8), id = floor(cell), f = frac(cell);
    float blur = saturate(rough + hi * 0.004 + (spread.x + spread.y * hi) * 0.9), pane = lerp(step(abs(f.x - 0.5), 0.32) * step(abs(f.y - 0.5), 0.30), 0.38, blur * blur);
    half lit = lerp(step(hash12(id), 0.30 * _Night.y), 0.30 * _Night.y, blur);
    half3 wall = m.rgb * lerp(_AmbLow.rgb, _AmbHigh.rgb, 0.5) * lerp(0.55, 1.0, saturate(at.y / 40.0)) + m.rgb * _WarmCol.rgb * 0.35 + m.rgb * float3(1.0, 0.46, 0.18) * 0.4 * _Night.x * exp(-at.y * 0.12);
    half3 glass = lerp(_AmbHigh.rgb * 0.16, float3(1.0, 0.62, 0.32) * 0.95, lit);
    return Fogged(lerp(wall, glass, pane), at, p);
}
#endif
