#ifndef DUSKLINE_STUFF
#define DUSKLINE_STUFF
// Light on anything that is not a wall or a street. col.a below 0.5 glows (0.25 = amber lamp that blinks); skin.x = surface layer + 1, 0 for none; skin.y = polish.
#include "Surface.hlsl"
half3 Stuff(float3 wp, float3 n, half4 col, float2 skin, float3 cam)
{
    if (col.a < 0.5)
    {
        float on = col.a > 0.2 ? 0.06 + 1.4 * step(0.5, frac(_Clock.x * 0.9)) : 1.0;
        return Fogged(col.rgb * lerp(0.5, 3.2, saturate(_Night.x)) * on, wp, cam);
    }
    float3 v = wp - cam; float dist = length(v); v /= max(dist, 1e-3);
    float3 a = abs(n), sx, sy; float2 m;
    if (a.y > max(a.x, a.z)) { m = float2(wp.x, -wp.z); sx = float3(1, 0, 0); sy = float3(0, 0, -1); }
    else if (a.x > a.z) { float s = n.x < 0.0 ? -1.0 : 1.0; m = float2(-wp.z * s, wp.y); sx = float3(0, 0, -s); sy = float3(0, 1, 0); }
    else { float s = n.z < 0.0 ? -1.0 : 1.0; m = float2(wp.x * s, wp.y); sx = float3(s, 0, 0); sy = float3(0, 1, 0); }
    half clad = step(0.5, skin.x); Skin k = Covering(m, max(floor(skin.x + 0.5) - 1.0, 0.0));
    half3 base = col.rgb * lerp(1.0, k.tone, clad);
    half rough = clamp(lerp(0.62, k.rough, clad) - skin.y * 0.55, 0.08, 1.0);
    n = normalize(n + (sx * k.slope.x + sy * k.slope.y) * clad * (1.0 - smoothstep(12.0, 45.0, dist)));
    half seen = SkySeen(wp, float3(0, 0, 0)), sun = SunReaches(wp, float3(0, 0, 0));
    half3 light = lerp(_AmbLow.rgb, _AmbHigh.rgb, 0.5 + 0.5 * n.y) * lerp(0.6, 1.0, seen);
    light += _SunCol.rgb * max(dot(n, _SunDir.xyz), 0.0) * sun + float3(1.0, 0.43, 0.15) * 0.42 * _Night.x * exp(-wp.y * 0.12);
    float3 r = reflect(v, n), mirror = lerp(_AmbLow.rgb * 0.4, SkyBase(r), smoothstep(-0.1, 0.3, r.y)) * lerp(0.4, 1.0, seen);
    half metal = clad * step(3.5, skin.x) * step(skin.x, 4.5);
    half3 c = base * light + Shine(v, n, rough, sun, mirror) + base * mirror * metal * (0.25 + skin.y) * 0.7;
    return Fogged(c, wp, cam);
}
#endif
