Shader "Duskline/Facade"
{
    // Walls, windows, rooms and roofs of every building, so a neighbourhood is one draw call.
    // uv0: window cells. uv1: cells across, 0 on street level. uv2: style, seed, sunlit-above, surface. Colour: wall tint.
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
            #include "Surface.hlsl"

            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float4 uv2 : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 cell : TEXCOORD0; float3 wp : TEXCOORD1; float3 wn : TEXCOORD2; nointerpolation float4 fac : TEXCOORD3; nointerpolation float4 dim : TEXCOORD4; nointerpolation half3 tint : TEXCOORD5; nointerpolation float4 hole : TEXCOORD6; nointerpolation float4 make : TEXCOORD7; nointerpolation half3 paint : TEXCOORD8; UNITY_VERTEX_OUTPUT_STEREO };

            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(w);
                o.wp = Game(w); o.wn = Game(i.n);
                o.cell = i.uv; o.dim = float4(i.uv1, SKINS[(int)i.uv2.w]); o.fac = i.uv2; o.tint = i.col.rgb;
                // What this kind of building's windows are like: the opening in its cell, the cell in metres, how deep they sit, how wide the frame is.
                float style = i.uv2.x, pick = frac(i.uv2.y * 19.0);
                o.hole = style < 0.5 ? float4(0.25, 0.75, 0.21, 0.79) : style < 1.5 ? float4(0.02, 0.98, 0.34, 0.86) : style < 2.5 ? float4(0.035, 0.965, 0.03, 0.97) : float4(0.26, 0.74, 0.11, 0.89);
                o.make = style < 0.5 ? float4(3.1, 3.7, 0.20, 0.065) : style < 1.5 ? float4(2.6, 3.9, 0.14, 0.065) : style < 2.5 ? float4(1.9, 3.8, 0.05, 0.04) : float4(2.5, 3.6, 0.30, 0.065);
                o.paint = pick < 0.42 ? float3(0.075, 0.065, 0.075) : pick < 0.62 ? float3(0.62, 0.58, 0.55) : pick < 0.80 ? float3(0.095, 0.150, 0.135) : float3(0.20, 0.135, 0.095);
                return o;
            }

            half3 LampColor(float h) { return h < 0.72 ? float3(1.0, 0.52, 0.20) : h < 0.88 ? float3(1.0, 0.74, 0.46) : h < 0.95 ? float3(0.50, 0.78, 0.86) : float3(1.0, 0.34, 0.42); }

            // A box room behind the glass, traced in window-cell space. Shops get shelves of goods, flats a picture and a sofa back.
            half3 Room(float2 f, float3 dir, half3 lamp, float h, float shop)
            {
                float3 p = float3(f, 0.0), way = step(0.0, dir);
                float3 t = (way - p) / ((way * 2.0 - 1.0) * max(abs(dir), 1e-4));
                float m = min(t.x, min(t.y, t.z));
                float3 q = p + dir * m;
                half3 wall = lerp(float3(0.62, 0.42, 0.30), float3(0.30, 0.38, 0.44), frac(h * 7.3)) * (0.45 + 0.55 * q.y);
                if (m == t.y) wall = dir.y > 0.0 ? 0.7 + 3.0 * step(abs(frac(q.x * (1.0 + shop)) - 0.5), 0.22) * step(abs(q.z - 0.45), 0.1) : float3(0.20, 0.135, 0.095) * (0.75 + 0.5 * step(0.5, frac(q.x * 6.0)));
                else
                {
                    float along = m == t.z ? q.x : q.z;
                    if (shop > 0.5)                                                       // shelves, full of things
                    {
                        float2 s = float2(along * 9.0, q.y * 5.5), k = floor(s), g = frac(s); float u = hash12(k + floor(h * 91.0));
                        half3 goods = lerp(float3(0.75, 0.50, 0.34), 0.35 + 0.65 * float3(frac(u * 7.1), frac(u * 13.7), frac(u * 23.3)), 0.6);
                        half full = step(g.y, 0.25 + 0.55 * frac(u * 31.0)) * step(abs(g.x - 0.5), 0.40) * step(q.y, 0.72) * step(0.12, u);
                        wall = lerp(wall * 0.8, goods * (0.55 + 0.45 * g.y), full); wall *= 1.0 - 0.45 * step(0.90, g.y) * step(q.y, 0.74);
                    }
                    else
                    {
                        float2 a = abs(float2(along - 0.35 - 0.3 * frac(h * 17.0), q.y - 0.62)) - float2(0.10, 0.10 + 0.05 * frac(h * 5.0)); float edge = max(a.x, a.y);
                        wall = lerp(wall, edge < -0.018 ? 0.30 + 0.5 * float3(frac(h * 11.0), frac(h * 19.0), frac(h * 29.0)) : float3(0.08, 0.06, 0.05), step(edge, 0.0));
                        wall *= 1.0 - 0.72 * step(q.y, 0.26 + 0.12 * frac(h * 31.0)) * step(frac(along * 1.3 + h * 5.0), 0.62);         // furniture
                    }
                    wall *= 0.72 + 0.28 * smoothstep(0.0, 0.12, min(min(along, 1.0 - along), min(q.y, 1.0 - q.y)) + 0.02);                  // corners gather shade
                }
                return wall * lamp * (1.25 - 0.7 * q.z);
            }

            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 cam = Eye(), wp = i.wp;
                float3 v = wp - cam; float dist = length(v); v /= dist;
                float3 n = round(i.wn);
                float style = i.fac.x, seed = i.fac.y, sunTop = i.fac.z, layer = i.fac.w;
                bool wallFace = abs(n.y) < 0.5;
                float3 grow = fwidth(float3(i.cell, wp.y));
                float2 cell = i.cell, w = max(grow.xy, 1e-4);
                float3 t = !wallFace ? float3(1, 0, 0) : abs(n.z) > 0.5 ? float3(n.z, 0, 0) : float3(0, 0, -n.x), up = wallFace ? float3(0, 1, 0) : float3(0, 0, -n.y);
                float2 m = wallFace ? float2(dot(wp, t), wp.y) : float2(wp.x, -wp.z);                                                   // metres along the wall
                half close = 1.0 - smoothstep(25.0, 110.0, dist);

                // What the wall is made of
                Skin skin = Covering(m, layer, i.dim.zw);
                float3 nn = normalize(n + (t * skin.slope.x + up * skin.slope.y) * (1.0 - smoothstep(30.0, 90.0, dist)));

                // Light: sky above, warm bounce from the street, sun on whatever stands clear of its neighbours.
                half open = lerp(0.40, 1.0, smoothstep(0.0, max(sunTop, 20.0), wp.y)) * lerp(0.62, 1.0, SkySeen(wp, n));
                float facing = dot(n, _SunDir.xyz); half sunned = 0.0; if (facing > 0.0) sunned = SunReaches(wp, n);
                half3 ambient = _WarmCol.rgb * ((max(dot(nn.xz, _SunFlat.xy), 0.0) + 0.36 * abs(n.x)) * open) + float3(1.0, 0.44, 0.15) * (0.46 * _Night.x * exp(-wp.y * 0.12) * (wallFace ? 1.0 - 0.5 * nn.y : 0.3));
                half3 light = lerp(_AmbLow.rgb, _AmbHigh.rgb, saturate(0.5 + 0.75 * nn.y)) * open + ambient + _SunCol.rgb * (saturate(dot(nn, _SunDir.xyz)) * sunned);
                half3 base = i.tint * skin.tone, col;
                half rough = skin.rough;

                if (style > 3.5 || !wallFace)
                {
                    if (!wallFace)
                    {
                        if (dist < 90.0) skin.tone = skin.tone * 0.5 + 0.5 * Tone1(float2(m.x * 0.292 + m.y * 0.956, m.y * 0.292 - m.x * 0.956) * 0.41, layer, i.dim.zw);      // hides the repeat
                        if (dist > 70.0) skin.tone = lerp(skin.tone, SAMPLE_TEXTURE2D_ARRAY_LOD(_SurfaceLook, sampler_SurfaceLook, float2(0.5, 0.5), layer, 10.0).rgb * i.dim.w, smoothstep(70.0, 200.0, dist));      // from the air a roof is one colour
                        base = i.tint * skin.tone;
                        if (style < 3.5)                                    // roofs: felt or gravel, with old puddle rings
                        {
                            base = lerp(i.tint, float3(0.27, 0.245, 0.27), 0.72) * lerp(1.0, skin.tone, 0.85);
                            half pond = vnoise(wp.xz * 0.21 + seed * 50.0) + 0.25 * noise4(wp.xz * 1.3).g;
                            base *= 0.90 + 0.22 * smoothstep(0.35, 0.60, pond) - 0.16 * smoothstep(0.62, 0.66, pond) * smoothstep(0.75, 0.68, pond);
                        }
                    }
                    col = base * light;
                    if (_Rooms > 0.75 && dist < 60.0) col += Shine(v, nn, rough, sunned, SkyBase(reflect(v, nn)) * open);
                }
                else
                {
                    float2 id = floor(cell), f = frac(cell);
                    bool shop = wp.y < 5.0 && i.dim.y < 0.5, homes = style < 0.5 || style > 2.5;
                    float2 cs = i.make.xy; float4 r = i.hole; float deep = i.make.z, frameW = i.make.w, tall = cell.y;
                    if (shop)
                    {
                        cs.y = 5.0; tall = f.y = wp.y / 5.0; id.y = -3.0; w.y = max(grow.z / 5.0, 1e-4);
                        r = float4(0.05, 0.95, 0.11, 0.63); deep = 0.30; frameW = 0.07;
                    }
                    half corner = saturate((min(cell.x, i.dim.x - cell.x) - 0.12) / (w.x + 0.01));
                    float cx = stripe(cell.x, r.x, r.y, w.x), cy = stripe(tall, r.z, r.w, w.y), glass = cx * cy * corner;
                    half blur = smoothstep(0.45, 1.3, max(w.x, w.y));
                    half3 dressed = style > 1.5 && style < 2.5 ? i.tint : lerp(i.tint, float3(0.70, 0.62, 0.57), shop ? 0.45 : 0.6);

                    // Who is in? Offices light whole runs of a floor, homes light one window at a time.
                    float h = hash12(id + floor(seed * 9173.0)), h2 = frac(h * 57.31 + 0.37), hf = homes ? 0.5 : hash12(float2(id.y, floor(seed * 7331.0)));
                    float p = (shop ? 0.86 : homes ? 0.33 : hf < 0.26 ? 0.72 : 0.17) * _Night.y;
                    half lit = lerp(step(h, p), p, blur);
                    half3 lamp = lerp(LampColor(homes ? h2 : frac(hf * 9.7 + step(0.9, h2) * 0.3)), float3(0.98, 0.56, 0.27), blur);
                    half level = lerp(0.45 + 0.95 * frac(h2 * 13.0), 0.85, blur) * (shop ? 1.5 : 1.15) * lerp(0.55, 1.0, saturate(_Night.x));

                    base *= 0.90 + 0.20 * vnoise(float2(cell.x * 0.35 + seed * 40.0, cell.y * 0.12));       // weathering
                    base *= lerp(0.72, 1.0, smoothstep(0.0, 1.6, wp.y));                                    // street grime

                    half bands = 0.0;
                    if (!shop && (style < 1.5 || style > 2.5))
                    {
                        float every = 3.0 + floor(frac(seed * 37.0) * 4.0);
                        bands = stripe(cell.y / every, 0.0, 0.088 / every, w.y / every) * step(5.8, wp.y);
                    }
                    if (dist > lerp(26.0, 125.0, saturate(_Rooms * 2.0)))
                    {
                        // From across the block: the openings, what shines in them and what they mirror.
                        base = lerp(base, dressed, shop ? 1.0 : bands * (1.0 - glass));
                        if (style > 2.5 && !shop) base *= lerp(1.0, 0.70, cx * (1.0 - cy));
                        half graze = 1.0 - max(-dot(v, n), 0.0), fr = 0.10 + 0.78 * graze * graze * graze * graze; float3 rf = v - n * (2.0 * dot(v, n));
                        half3 mirror = lerp(_AmbLow.rgb * 0.30, SkyBase(float3(rf.x, abs(rf.y), rf.z)), smoothstep(0.12, 0.34, rf.y + 0.30 * smoothstep(sunTop * 0.5, sunTop * 1.3, wp.y) + 0.08 * (h - 0.5)));
                        half3 pane = lerp(_AmbHigh.rgb * lerp(0.13, 0.06, saturate(_Night.x)), mirror, saturate(0.08 + fr + (homes || style < 1.5 ? 0.0 : 0.24)));
                        pane += lamp * (0.80 * lit * level * (1.0 - 0.6 * fr)) + _SunCol.rgb * (sunned * max(facing, 0.0) * 0.035);
                        float2 rim = min(f - r.xz, r.yw - f) * cs;                                             // what is left of the frames from here
                        pane = lerp(pane, i.paint * light, 0.55 * saturate((frameW - min(rim.x, rim.y)) / max(max(w.x * cs.x, w.y * cs.y), frameW)) * (1.0 - smoothstep(110.0, 260.0, dist)));
                        col = lerp(base * light, pane, glass);
                    }
                    else
                    {
                    float2 wm = w * cs;                                                                         // a pixel, in metres
                    float3 rd = float3(dot(v, t), v.y, max(-dot(v, n), 0.02));                                   // the view ray in wall space, metres
                    float2 edgeIn = (f - r.xz) * cs, edgeOut = (r.yw - f) * cs;                                   // metres in from each side of the opening
                    half3 fine = lerp(1.0, skin.tone, 0.3 * close); col = 0.0;

                    // Dressed stone round the openings, bands between floors, long and short blocks up the corners.
                    if (glass < 0.999)
                    {
                        float2 beside = max(-edgeIn, -edgeOut); half trim = shop ? 1.0 : bands * (1.0 - glass), shade = 0.0;
                        half2 grime = noise4(float2(cell.x * 3.0 + seed * 11.0, cell.y * 0.35)).rg;
                        if (!shop && homes)
                        {
                            half sill = step(beside.x, 0.10) * smoothstep(0.0, wm.y + 0.004, 0.13 + edgeIn.y) * step(edgeIn.y, 0.0);
                            half lintel = style < 0.5 ? step(beside.x, 0.14) * smoothstep(0.0, wm.y + 0.004, 0.24 + edgeOut.y) * step(edgeOut.y, 0.0) : 0.0;
                            trim = max(trim, max(sill, lintel) * corner);
                            shade = step(beside.x, 0.11) * smoothstep(0.10, 0.0, -0.13 - edgeIn.y) * step(edgeIn.y, -0.13) * corner;                 // under the sill
                            half drip = smoothstep(0.16, 0.0, abs(beside.x)) * smoothstep(1.5, 0.1, -edgeIn.y) * step(edgeIn.y, -0.12) * close;       // rain runs off its ends
                            base *= 1.0 - 0.22 * drip * (0.5 + grime.g);
                        }
                        if (style < 0.5 && frac(seed * 71.0) < 0.55)
                        {
                            float fromEnd = min(cell.x, i.dim.x - cell.x) * cs.x, big = step(0.5, frac(m.y / 0.8));
                            trim = max(trim, smoothstep(0.0, wm.x + 0.01, lerp(0.30, 0.52, big) - fromEnd) * (1.0 - 0.8 * step(0.95, frac(m.y / 0.4)) * close));
                        }
                        base = lerp(base, dressed * fine, trim);
                        if (style > 0.5 && style < 1.5) base *= 1.0 - 0.45 * stripe(cell.y, 0.0, 0.012, w.y) * close;
                        if (style > 2.5 && !shop) base *= lerp(1.0, 0.70, cx * (1.0 - cy));                         // spandrels sit back between the piers
                        base *= 1.0 - 0.14 * grime.r * close;                                                     // rain streaks
                        col = base * light * (1.0 - 0.55 * shade);
                        if (!shop && style > 0.5) col *= 1.0 - 0.30 * cx * corner * smoothstep(0.30, 0.0, -edgeOut.y) * step(edgeOut.y, 0.0);
                        if (_Rooms > 0.75 && dist < 40.0) col += Shine(v, nn, lerp(rough, 0.7, trim), sunned, SkyBase(reflect(v, nn)) * open);
                    }

                    half3 paint = i.paint;
                    if (shop) { float s = hash12(float2(floor(cell.x / 3.0), floor(seed * 811.0))); paint = s < 0.22 ? float3(0.075, 0.130, 0.125) : s < 0.40 ? float3(0.205, 0.075, 0.095) : s < 0.60 ? float3(0.070, 0.062, 0.075) : s < 0.74 ? float3(0.115, 0.095, 0.165) : s < 0.88 ? float3(0.36, 0.32, 0.29) : float3(0.27, 0.185, 0.085); }

                    if (glass > 0.001)
                    {
                        // Follow the ray to the window at the back of the opening, and on through its frame to the glass.
                        float2 lo = r.xz, hi = r.yw, into = rd.xy / rd.z / cs, g = f + into * deep, gg = f + into * (deep + 0.05);
                        half fade = 1.0 - smoothstep(60.0, 90.0, dist);
                        float2 miss = max(lo - g, g - hi);
                        half reveal = saturate(max(miss.x, miss.y) / (0.004 + max(w.x, w.y))) * fade;
                        half back = saturate(max(miss.x * cs.x, miss.y * cs.y) / deep);                         // 0 at the window, 1 at the wall face
                        half3 side = dressed * fine * light * ((miss.y > miss.x ? (g.y > hi.y ? 0.40 : 1.20) : 0.70) * lerp(0.62, 1.0, back));
                        g = clamp(lerp(f, g, fade), lo, hi); gg = clamp(lerp(f, gg, fade), lo, hi);
                        half3 pane = side;
                        if (reveal < 0.99)
                        {
                            half3 inside = lamp * (0.80 * lit); float2 pf = (gg - lo) / (hi - lo);
                            if (dist < 75.0 * _Rooms)
                            {
                                inside = lerp(Room(pf, float3(rd.xy / cs, rd.z / 4.5), h < p ? lamp : lerp(_AmbHigh.rgb, _AmbLow.rgb, 0.5) * 0.30, h2, shop ? 1.0 : 0.0), inside, smoothstep(45.0, 75.0, dist));
                                if (!shop)
                                {
                                    half blind = step(0.62, frac(h2 * 23.0)) * step(1.0 - pf.y, 0.14 + 0.5 * frac(h * 41.0)) * (1.0 - blur);
                                    half cloth = homes ? step(frac(h2 * 37.0), 0.5) * smoothstep(0.24, 0.22, min(pf.x, 1.0 - pf.x) + 0.02 * sin(pf.y * 9.0 + h * 20.0)) * (1.0 - blind) : 0.0;
                                    half3 behind = lit > 0.5 ? lamp : ambient * 0.35 + _AmbHigh.rgb * 0.18 * open;
                                    inside = lerp(inside, behind * float3(0.55, 0.46, 0.38) * (0.82 + 0.18 * stripe(pf.y * 22.0, 0.0, 0.5, w.y * 40.0)), blind);
                                    inside = lerp(inside, behind * lerp(float3(0.70, 0.62, 0.52), float3(0.42, 0.34, 0.46), frac(h * 53.0)) * (0.62 + 0.30 * sin(pf.x * 95.0) * close), cloth);
                                }
                            }

                            // Panes are never perfectly flat: each one mirrors a slightly different piece of the city across the street.
                            float2 wave = (noise4(m * 0.7 + h * 9.0).xy - 0.5) * 0.20 * close, bend = (float2(h, h2) - 0.5 + wave) * 0.030 * (1.0 - blur);
                            float3 gn = n + t * bend.x + up * bend.y, rf = v - gn * (2.0 * dot(v, gn));
                            half graze = 1.0 - max(-dot(v, n), 0.0), fr = 0.10 + 0.78 * graze * graze * graze * graze;
                            half3 mirror;
                            if (dist < 80.0 && _Rooms > 0.75) mirror = CityRay(wp + n * 2.0, rf, blur, float2(0.0, 0.002));
                            else
                            {
                                half4 there = noise4(rf.xz * 5.0 + id * 0.13); half skyline = 0.10 + 0.26 * there.g;                      // roofs of a street that might be there
                                half3 across = (_AmbLow.rgb * 0.30 + float3(0.02, 0.008, 0.0) * _Night.x) * (0.6 + 0.8 * there.r);
                                mirror = lerp(across, SkyBase(float3(rf.x, abs(rf.y), rf.z)), smoothstep(skyline - 0.02, skyline + 0.02, rf.y + 0.30 * smoothstep(sunTop * 0.5, sunTop * 1.3, wp.y)));
                            }
                            pane = lerp(_AmbHigh.rgb * lerp(0.13, 0.06, saturate(_Night.x)), mirror, saturate(0.08 + fr + (homes || style < 1.5 ? 0.0 : 0.24)));
                            pane += inside * (level * (1.0 - 0.6 * fr));
                            // Sun comes in at a slant, so the top and one side of the opening throw a shadow on the window.
                            half inSun = 0.0;
                            if (sunned > 0.001)
                            {
                                float2 sunAt = g + float2(dot(_SunDir.xyz, t), _SunDir.y) / max(facing, 0.05) * deep / cs;
                                inSun = sunned * lerp(1.0, step(lo.x, sunAt.x) * step(sunAt.x, hi.x) * step(sunAt.y, hi.y), fade);
                                pane += _SunCol.rgb * (inSun * (pow(max(dot(rf, _SunDir.xyz), 0.0), 220.0) * 1.3 + max(facing, 0.0) * 0.035));
                            }
                            pane *= 1.0 - 0.20 * smoothstep(0.25, 0.0, min((gg.x - lo.x) * cs.x, min((hi.x - gg.x) * cs.x, (hi.y - gg.y) * cs.y))) * close;

                            // The frame: a border, and the bars that belong to this kind of window.
                            float2 fm = (g - lo) * cs, fe = (hi - g) * cs; float px = max(wm.x, wm.y) * 0.7 + 0.002, sharp = 0.5 / px;
                            half bar = frameW - min(min(fm.x, fe.x), min(fm.y, fe.y)), midX = abs(fm.x - fe.x) * 0.5, midY = abs(fm.y - (shop ? 0.80 : style < 0.5 ? 0.52 : 0.68) * (fm.y + fe.y));
                            if (shop ? h2 > 0.45 : homes) bar = max(bar, 0.028 - midX);
                            bar = max(bar, (style < 0.5 ? 0.034 : 0.024) - midY);
                            if (shop && h2 < 0.45 && fm.y < 0.80 * (fm.y + fe.y)) bar = max(bar, max(0.045 - abs(midX - 0.55), fm.y < 0.24 ? 0.55 - midX : -1.0));      // a door
                            bar = saturate(bar * sharp + 0.5);
                            half3 rail = paint * (light * (sunned > 0.01 ? 0.55 + 0.45 * inSun / sunned : 0.55) + lamp * (lit * 0.10)) * (0.85 + 0.35 * saturate(min(fm.y, fe.x) / frameW));
                            pane = lerp(pane, rail, bar * lerp(1.0, 0.55, blur) * (1.0 - smoothstep(110.0, 260.0, dist) * 0.6));
                            pane = lerp(pane, side, reveal);
                        }
                        col = lerp(col, pane, glass);
                    }

                    // Shop front: panelled stall riser below, painted fascia for the sign above.
                    if (shop)
                    {
                        float fascia = stripe(f.y, 0.66, 0.90, w.y), riser = stripe(f.y, 0.02, 0.11, w.y) * cx;
                        half3 board = paint * light * (1.0 + 0.5 * stripe(f.y, 0.885, 0.90, w.y) - 0.45 * stripe(f.y, 0.66, 0.672, w.y));
                        col = lerp(col, board, max(fascia, riser) * corner);
                    }
                    }
                }
                return float4(Tone(Fogged(col, wp, v, dist) + Dither(i.pos.xy)), 1.0);
            }
            ENDHLSL
        }
    }
}
