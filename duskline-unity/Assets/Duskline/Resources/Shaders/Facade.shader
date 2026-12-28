Shader "Duskline/Facade"
{
    // Windows, rooms, brick and steel are all drawn here, so a neighbourhood is one draw call.
    // uv0: window cells. uv1: cells across, 0 on street level. uv2: style, seed, sunlit-above. Colour: wall tint.
    Properties { }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Air.hlsl"

            float _Rooms;      // 0 = flat lit windows, for headsets that need the time back

            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float4 uv2 : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 cell : TEXCOORD0; float3 wp : TEXCOORD1; float3 wn : TEXCOORD2; nointerpolation float4 fac : TEXCOORD3; nointerpolation float2 dim : TEXCOORD4; nointerpolation float3 tint : TEXCOORD5; UNITY_VERTEX_OUTPUT_STEREO };

            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(w);
                o.wp = Game(w); o.wn = Game(i.n);
                o.cell = i.uv; o.dim = i.uv1; o.fac = i.uv2; o.tint = i.col.rgb;
                return o;
            }

            float3 LampColor(float h) { return h < 0.72 ? float3(1.0, 0.52, 0.20) : h < 0.88 ? float3(1.0, 0.74, 0.46) : h < 0.95 ? float3(0.50, 0.78, 0.86) : float3(1.0, 0.34, 0.42); }

            // A box room behind the glass, traced in window-cell space.
            float3 Room(float2 f, float3 dir, float3 lamp, float h)
            {
                float3 p = float3(f, 0.0);
                float3 way = step(float3(0, 0, 0), dir);
                float3 t = (way - p) / ((way * 2.0 - 1.0) * max(abs(dir), 1e-4));
                float m = min(t.x, min(t.y, t.z));
                float3 q = p + dir * m;
                float3 wall = lerp(float3(0.62, 0.42, 0.30), float3(0.30, 0.38, 0.44), frac(h * 7.3)) * (0.45 + 0.55 * q.y);
                if (m == t.z) wall *= 1.0 - 0.72 * step(q.y, 0.30 + 0.25 * frac(h * 31.0)) * step(frac(q.x * 1.7 + h * 5.0), 0.55);   // furniture
                else if (m == t.y) wall = dir.y > 0.0 ? float3(0.7, 0.7, 0.7) + 3.0 * step(abs(q.x - 0.5), 0.22) * step(abs(q.z - 0.45), 0.1) : float3(0.18, 0.12, 0.09);
                return wall * lamp * (1.25 - 0.7 * q.z);
            }

            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 cam = Eye(), wp = i.wp;
                float3 v = wp - cam; float dist = length(v); v /= dist;
                float3 n = round(i.wn);
                float style = i.fac.x, seed = i.fac.y, sunTop = i.fac.z;
                bool wallFace = abs(n.y) < 0.5;
                float2 cell = i.cell, w = max(fwidth(cell), 1e-4);

                // Light: sky above, warm bounce from the street, sun on whatever stands clear of its neighbours.
                float open = lerp(0.40, 1.0, smoothstep(0.0, max(sunTop, 20.0), wp.y)) * lerp(0.62, 1.0, SkySeen(wp, n));
                float facing = dot(n, _SunDir.xyz);
                float sunned = facing > 0.0 ? SunReaches(wp, n) : 0.0;
                float3 light = lerp(_AmbLow.rgb, _AmbHigh.rgb, 0.5 + 0.5 * n.y) * open;
                light += _SunCol.rgb * max(facing, 0.0) * sunned;
                light += _WarmCol.rgb * (max(dot(n.xz, normalize(_SunDir.xz)), 0.0) + 0.36 * abs(n.x)) * open;
                light += float3(1.0, 0.44, 0.15) * 0.46 * _Night.x * exp(-wp.y * 0.12) * (wallFace ? 1.0 : 0.3);
                float3 base = i.tint, col;

                if (style > 3.5 || !wallFace)
                {
                    float ww = max(w.x, w.y) * 1.5;
                    if (style > 4.5 && wallFace)
                    {
                        float x = stripe(cell.x + cell.y, 0.0, 0.16, ww) + stripe(cell.x - cell.y, 0.0, 0.16, ww);
                        base *= lerp(0.35, 1.1, saturate(x));
                    }
                    else if (style > 4.5)                                   // walkway: tread plate with lit edges
                    {
                        float seam = max(stripe(cell.x, 0.0, 0.015, w.x), stripe(cell.y, 0.0, 0.015, w.y));
                        float2 q = cell * 14.0; float close = 1.0 - smoothstep(3.0, 14.0, dist);
                        float2 diamond = gmod(floor(q.x) + floor(q.y), 2.0) > 0.5 ? float2(1, 3) : float2(3, 1);
                        float tread = 1.0 - smoothstep(0.18, 0.30, length((frac(q) - 0.5) * diamond));
                        base *= (1.0 - 0.6 * seam) * (1.0 + 0.55 * tread * close);
                    }
                    else if (!wallFace)
                    {
                        float close = 1.0 - smoothstep(20.0, 90.0, dist);
                        base = lerp(i.tint, float3(0.24, 0.21, 0.26), 0.65) * (0.84 + 0.20 * vnoise(wp.xz * 0.7) + 0.12 * (hash12(floor(wp.xz * 6.0)) - 0.5) * close);
                    }
                    col = base * light;
                }
                else
                {
                    float2 id = floor(cell), f = frac(cell);
                    bool shop = wp.y < 5.0 && i.dim.y < 0.5;
                    float4 r = style < 0.5 ? float4(0.24, 0.76, 0.20, 0.80) : style < 1.5 ? float4(0.03, 0.97, 0.34, 0.86) : style < 2.5 ? float4(0.035, 0.965, 0.03, 0.97) : float4(0.27, 0.73, 0.10, 0.90);
                    if (shop) r = float4(0.06, 0.94, 0.0, 0.86);
                    float2 cs = style < 0.5 ? float2(3.1, 3.7) : style < 1.5 ? float2(2.6, 3.9) : style < 2.5 ? float2(1.9, 3.8) : float2(2.5, 3.6);
                    float3 t = abs(n.z) > 0.5 ? float3(n.z, 0, 0) : float3(0, 0, -n.x);
                    float3 rd = float3(dot(v, t) / cs.x, v.y / cs.y, -dot(v, n) / 4.5);       // the view ray, in cells and room depths

                    float cx = stripe(cell.x, r.x, r.y, w.x), cy = stripe(cell.y, r.z, r.w, w.y);
                    float corner = smoothstep(0.0, w.x + 0.01, cell.x - 0.12) * smoothstep(0.0, w.x + 0.01, i.dim.x - 0.12 - cell.x);
                    float glass = cx * cy * corner;
                    float close = 1.0 - smoothstep(25.0, 110.0, dist);
                    float ledge = stripe(cell.y, r.w, min(r.w + 0.05, 1.0), w.y) * cx;                      // shadow under the lintel
                    if (style < 0.5)
                    {
                        float row = floor(cell.y * 14.0), bx = cell.x * 9.0 + gmod(row, 2.0) * 0.5;
                        float mort = max(stripe(cell.y * 14.0, 0.0, 0.16, w.y * 14.0), stripe(bx, 0.0, 0.05, w.x * 9.0)) * close;
                        base *= 1.0 - 0.30 * mort;
                        base *= 0.88 + 0.24 * hash12(float2(floor(bx), row)) * close;
                        base *= 1.0 + 0.40 * stripe(cell.y, 0.13, 0.20, w.y) * cx;
                    }
                    else if (style < 1.5)
                    {
                        base *= 1.0 + 0.25 * stripe(cell.y, 0.26, 0.34, w.y) - 0.3 * stripe(cell.y, 0.0, 0.05, w.y);
                        base *= 1.0 - 0.18 * stripe(cell.x * 0.5, 0.0, 0.01, w.x * 0.5) * close;
                    }
                    else if (style > 2.5)
                    {
                        base *= 1.0 + 0.25 * stripe(cell.x, 0.0, 0.2, w.x) - 0.35 * stripe(cell.x, 0.2, 0.27, w.x);
                        base *= lerp(1.0, 0.62, cx * (1.0 - cy));
                    }
                    base *= 0.92 + 0.16 * vnoise(float2(cell.x * 0.35 + seed * 40.0, cell.y * 0.12));       // weathering
                    base *= 1.0 - 0.10 * vnoise(float2(cell.x * 3.0 + seed * 11.0, cell.y * 0.35)) * close;  // rain streaks
                    col = base * light * (1.0 - 0.35 * ledge);

                    // The glass sits a hand's breadth behind the wall: follow the ray in, and see the reveal where it misses.
                    float reveal = 0.0; float3 side = 0.0;
                    if (dist < 60.0 && glass > 0.01 && rd.z > 0.0)
                    {
                        float2 g = f + rd.xy * ((style > 1.5 && style < 2.5 ? 0.05 : 0.22) / 4.5 / max(rd.z, 0.02));
                        float2 lo = float2(r.x, r.z), hi = float2(r.y, r.w);
                        float2 miss = max(lo - g, g - hi);
                        reveal = smoothstep(0.0, 0.006 + max(w.x, w.y), max(miss.x, miss.y)) * (1.0 - smoothstep(40.0, 60.0, dist));
                        side = base * light * (miss.y > miss.x ? (g.y > hi.y ? 0.42 : 1.15) : 0.68);
                        f = clamp(g, lo, hi);
                    }

                    float blur = smoothstep(0.45, 1.3, max(w.x, w.y));
                    float h = hash12(id + floor(seed * 9173.0)), h2 = hash12(id.yx * 1.7 + floor(seed * 5557.0)), hf = hash12(float2(id.y, floor(seed * 7331.0)));
                    // Offices light whole runs of a floor, homes light one window at a time.
                    float p = style < 0.5 || style > 2.5 ? 0.33 : hf < 0.26 ? 0.72 : 0.17;
                    if (shop) p = 0.86;
                    p *= _Night.y;
                    float lit = lerp(step(h, p), p, blur);
                    float3 lamp = lerp(LampColor(style < 0.5 || style > 2.5 ? h2 : frac(hf * 9.7 + step(0.9, h2) * 0.3)), float3(0.98, 0.56, 0.27), blur);
                    float level = lerp(0.45 + 0.95 * frac(h2 * 13.0), 0.85, blur);

                    float3 inside = lamp * 0.80;
                    if (dist < 75.0 * _Rooms && h < p && glass > 0.01) inside = lerp(Room(f, rd, lamp, h2), inside, smoothstep(45.0, 75.0, dist));
                    float blind = step(0.62, frac(h2 * 23.0)) * step(1.0 - f.y, 0.14 + 0.5 * frac(h * 41.0)) * (1.0 - blur);
                    inside = lerp(inside, lamp * float3(0.55, 0.46, 0.38) * (0.85 + 0.15 * stripe(f.y * 22.0, 0.0, 0.5, w.y * 22.0)), blind);

                    // Panes are never perfectly flat: each one mirrors a slightly different piece of sky.
                    float3 gn = normalize(n + (t * (h - 0.5) + float3(0, h2 - 0.5, 0)) * 0.035 * (1.0 - blur));
                    float3 rf = reflect(v, gn);
                    float fr = 0.12 + 0.75 * pow(1.0 - max(-dot(v, n), 0.0), 4.0);
                    float roof = smoothstep(sunTop * 0.5, sunTop * 1.3, wp.y);
                    float skyline = 0.10 + 0.16 * hash12(floor(float2(atan2(rf.x, rf.z) * 9.0, 0.0))) + 0.10 * vnoise(float2(atan2(rf.x, rf.z) * 23.0, 1.0));     // the block across the street
                    float3 across = (_AmbLow.rgb * 0.30 + float3(0.02, 0.008, 0.0) * _Night.x) * (0.6 + 0.8 * vnoise(rf.xz * 6.0 + id * 0.13));
                    float3 mirror = lerp(across, SkyBase(float3(rf.x, abs(rf.y), rf.z)), smoothstep(skyline - 0.02, skyline + 0.02, rf.y + 0.30 * roof));
                    float3 pane = lerp(_AmbHigh.rgb * lerp(0.16, 0.07, saturate(_Night.x)), mirror, 0.10 + fr + (style > 1.5 && style < 2.5 ? 0.20 : 0.0));
                    pane += inside * lit * level * (shop ? 1.5 : 1.15) * lerp(0.55, 1.0, saturate(_Night.x));
                    pane += _SunCol.rgb * sunned * pow(max(dot(rf, _SunDir.xyz), 0.0), 220.0) * 1.3;
                    if (style < 0.5 || style > 2.5) pane *= 1.0 - 0.85 * stripe(cell.x, 0.485, 0.515, w.x) - (style < 0.5 ? 0.7 : 0.0) * stripe(cell.y, 0.50, 0.525, w.y);
                    else pane *= 1.0 - 0.45 * stripe(cell.y, 0.60, 0.625, w.y);
                    pane = lerp(pane, side, reveal);
                    // Frame edge catches a little light
                    float frame = saturate(stripe(cell.x, r.x, r.x + 0.025, w.x) + stripe(cell.x, r.y - 0.025, r.y, w.x)) * cy + saturate(stripe(cell.y, r.z, r.z + 0.02, w.y)) * cx;
                    pane = lerp(pane, base * light * 0.55, saturate(frame) * 0.8 * (1.0 - reveal));
                    col = lerp(col, pane, glass);
                }
                return float4(Tone(Fogged(col, wp, cam) + Dither(i.pos.xy)), 1.0);
            }
            ENDHLSL
        }
    }
}
