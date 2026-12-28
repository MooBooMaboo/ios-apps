Shader "Duskline/Ground"
{
    // Streets, pavements, parks and sea. Vertex colour: r = 1 on pavements, g = 1 on kerb stones. The rest comes from where it is.
    Properties { }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }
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
            #define PITCH float2(88.0, 104.0)
            #define ROAD float2(8.0, 5.5)      // half road widths
            #define WALLS float2(13.0, 9.0)    // street centre to building line
            #define LAMP0 516.0

            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float2 kind : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(w); o.wp = Game(w); o.n = Game(i.n); o.kind = i.col.rg;
                return o;
            }
            float mark(float x, float hw, float w) { return saturate((hw + w * 0.5 - abs(x)) / w); }

            float3 Sea(float3 wp, float3 v, float dist)
            {
                float calm = 1.0 / (1.0 + dist * 0.006), time = _Clock.x;
                float2 p = wp.xz * 0.22;
                float2 g = float2(vnoise(p + time * 0.35) - vnoise(p * 1.3 - time * 0.3 + 5.0), vnoise(p.yx * 1.1 + time * 0.28 + 9.0) - vnoise(p.yx - time * 0.33)) * calm;
                g += float2(vnoise(wp.xz * 1.1 + time * 0.8) - 0.5, vnoise(wp.zx * 1.2 - time * 0.7) - 0.5) * 0.5 * calm * calm;
                float3 n = normalize(float3(g.x * 0.5, 1.0, g.y * 0.5)), r = reflect(v, n); r.y = abs(r.y);
                float3 c = lerp(_AmbHigh.rgb * float3(0.022, 0.030, 0.052), SkyBase(r), 0.06 + 0.9 * pow(1.0 - max(-dot(v, n), 0.0), 4.0));
                return c + _SunCol.rgb * pow(max(dot(r, _SunDir.xyz), 0.0), 90.0) * 1.7;
            }

            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 cam = Eye(), wp = i.wp, v = wp - cam; float dist = length(v); v /= dist;
                if (wp.y < -1.0) return float4(Tone(Fogged(Sea(wp, v, dist), wp, v, dist) + Dither(i.pos.xy)), 1.0);

                float3 n = normalize(i.n);
                float2 q = wp.xz / PITCH, a = (frac(q + 0.5) - 0.5) * PITCH, b = abs(a);         // metres from the nearest street centres
                float2 w = max(fwidth(wp.xz), 1e-3), blk = floor(q);
                bool paved = i.kind.x > 0.5, kerb = i.kind.y > 0.5, flat = n.y > 0.7;
                bool park = paved && !kerb && all(b > WALLS - 2.6) && (all(blk == float2(2.0, 1.0)) || all(blk == float2(-3.0, -3.0)));
                half away = smoothstep(30.0, 120.0, dist), near = 1.0 - smoothstep(14.0, 40.0, dist);
                half4 wideN = noise4(wp.xz * 0.16), midN = noise4(wp.xz * 1.6), roadN = noise4(wp.xz * 0.58 + 9.0); half macro = wideN.r, mid = midN.r;

                float2 m = float2(wp.x, -wp.z); float layer = !paved ? ASPHALT : kerb ? GRANITE : park ? GRASS : PAVING;
                if (kerb) m = flat ? (abs(n.x) + abs(n.z) > 0.02 ? m : m) : float2(abs(n.x) > abs(n.z) ? -wp.z : wp.x, wp.y);
                Skin s = Covering(m, layer);
                if (dist < 80.0 && (layer == ASPHALT || layer == GRASS)) { float3 wide = Tone1(float2(m.x * 0.292 + m.y * 0.956, m.y * 0.292 - m.x * 0.956) * 0.37, layer, SKINS[(int)layer]); s.tone = s.tone * 0.55 + wide * 0.45; }       // hides the repeat
                half3 base, up = n; half rough = s.rough, wetness = 0.0;
                float3 sx = flat ? float3(1, 0, 0) : float3(abs(n.z), 0, -abs(n.x)), sy = flat ? float3(0, 0, -1) : float3(0, 1, 0);
                n = normalize(n + (sx * s.slope.x + sy * s.slope.y) * near);
                half damp = lerp(0.25, 1.0, saturate(_Night.x));                                                                             // evenings are wetter

                if (!paved)
                {
                    bool rx = b.x < ROAD.x + 3.0 && b.y > ROAD.y, rz = !rx && b.y < ROAD.y + 3.0 && b.x > ROAD.x;
                    base = float3(0.108, 0.094, 0.122) * s.tone * (0.90 + 0.20 * mid * (1.0 - away) + 0.10 * away);
                    float across = rz ? b.y : b.x;
                    if (dist < 110.0)
                    {
                    // Trenches dug up and filled in again, newer and darker than what they were cut from.
                    float2 cellAt = wp.xz / float2(3.7, 6.1) + 0.31 * floor(wp.zx / float2(6.1, 3.7)), cid = floor(cellAt), cf = frac(cellAt); float ch = hash12(cid + 3.0);
                    float inset = min(min(cf.x, 1.0 - cf.x) * 3.7, min(cf.y, 1.0 - cf.y) * 6.1) - 0.5 - 0.9 * frac(ch * 91.0);
                    half patch = step(ch, 0.16) * smoothstep(0.0, w.x + 0.01, inset);
                    base *= 1.0 - (0.28 * patch + 0.30 * step(ch, 0.16) * smoothstep(0.05 + w.x, 0.0, abs(inset))) * (1.0 - 0.6 * away);
                    float lane = rz ? 2.6 : across < 4.0 ? 2.1 : 5.7;
                    base *= 1.0 - 0.15 * smoothstep(0.38, 0.0, abs(abs(across - lane) - 0.78)) * (1.0 - away) + 0.05 * smoothstep(0.35, 0.0, abs(across - lane)) * mid;       // tyre tracks, oil between them
                    float crack = abs(roadN.g - 0.5) + 0.02 * midN.b;
                    base *= 1.0 - 0.55 * smoothstep(0.012, 0.004, crack) * (1.0 - smoothstep(10.0, 40.0, dist));
                    }
                    half paint = 0.0;
                    if (rx)
                    {
                        float c = b.y - ROAD.y - 2.6;
                        paint = max(mark(b.x - 0.22, 0.07, w.x), mark(b.x - 4.0, 0.07, w.x) * step(0.5, frac(wp.z / 9.0)));
                        if (c < 3.4) paint = 0.0;
                        if (abs(c) < 1.6) paint = step(0.5, frac(a.x / 1.25)) * mark(c, 1.5, w.y);
                        paint = max(paint, mark(c - 2.8, 0.2, w.y) * step(0.0, -a.x * a.y));
                    }
                    else if (rz)
                    {
                        float c = b.x - ROAD.x - 2.6;
                        paint = c < 1.9 ? 0.0 : mark(a.y, 0.08, w.y) * step(0.5, frac(wp.x / 9.0));
                        if (abs(c) < 1.6) paint = step(0.5, frac(a.y / 1.25)) * mark(c, 1.5, w.x);
                    }
                    if (paint > 0.004) { half worn = smoothstep(0.30, 0.62, midN.g + 0.25 * midN.a) * lerp(1.0, saturate(s.tone.g * 1.2), near);
                    base = lerp(base, float3(0.56, 0.49, 0.47) * lerp(1.0, s.tone, 0.35), paint * 0.84 * lerp(worn, 0.8, away)); }
                    // Manhole covers
                    if (dist < 60.0) {
                    float2 mh = (frac(wp.xz / float2(44.0, 34.67) + 0.27) - 0.5) * float2(44.0, 34.67); float md = length(mh);
                    if (md < 0.52)
                    {
                        float2 k = frac(mh * 9.0 + 0.5) - 0.5; float ang = atan2(mh.y, mh.x);
                        float raised = md < 0.36 ? step(0.20, max(abs(k.x), abs(k.y))) : md < 0.42 ? step(0.5, frac(ang * 4.0)) : 0.0;
                        base = md > 0.44 ? base * 0.8 : float3(0.125, 0.105, 0.105) * (0.55 + 0.75 * raised) * (md > 0.415 ? 0.35 : 1.0); rough = md > 0.44 ? rough : 0.42;
                    }
                    }
                    // Gutter, and grates where it drains
                    float edge = rx ? ROAD.x - b.x : ROAD.y - b.y;
                    base *= lerp(0.70, 1.0, smoothstep(0.0, 0.55, edge));
                    float2 gr = float2(edge - 0.32, (frac((rx ? wp.z : wp.x) / 26.0 + 0.37) - 0.5) * 26.0);
                    if (abs(gr.x) < 0.26 && abs(gr.y) < 0.45 && edge > 0.0) { base = float3(0.10, 0.09, 0.095) * (step(0.45, frac(gr.y * 11.0)) * step(abs(gr.x), 0.20) > 0.5 ? 0.15 : 1.0); rough = 0.5; }
                    // Puddles sit in the low places and along the kerb.
                    float low = macro * 0.75 + 0.25 * roadN.r + 0.16 * smoothstep(0.9, 0.0, edge) + 0.05 * (mid - 0.5);
                    wetness = smoothstep(0.44, 0.64, low) * damp;
                    half pool = smoothstep(0.625, 0.65, low - 0.10 * (1.0 - damp) - 0.012 * lerp(1.0, dot(s.tone, 0.33), near)) * (paint > 0.5 ? 0.6 : 1.0);
                    base = lerp(base, float3(0.108, 0.094, 0.122) * 0.9, pool * 0.65) * (1.0 - 0.45 * max(wetness * 0.7, pool));
                    rough = lerp(lerp(rough, 0.50, wetness), 0.03, pool); n = normalize(lerp(n, up, pool * 0.97)); wetness = max(wetness, pool);
                }
                else if (kerb) base = float3(0.30, 0.265, 0.28) * s.tone * (0.84 + 0.24 * mid) * (flat ? 1.0 : 0.80 + 1.0 * saturate(wp.y + 0.13));
                else if (park) base = lerp(float3(0.052, 0.082, 0.036), float3(0.100, 0.108, 0.044), macro) * lerp(1.0, s.tone, 0.8);
                else
                {
                    float2 slab = floor(wp.xz / 1.8); float r = hash12(slab);
                    base = float3(0.205, 0.168, 0.186) * s.tone * (0.86 + 0.24 * r * (1.0 - away) + 0.12 * away) * (0.84 + 0.30 * macro);
                    base *= lerp(1.0, 0.78, step(0.94, frac(r * 17.0)) * (1.0 - away));                                                    // replaced slabs
                    // Studded slabs where people cross
                    float2 k = b - ROAD, c = float2(abs(b.y - ROAD.y - 2.6), abs(b.x - ROAD.x - 2.6));
                    if (dist < 70.0 && (k.x > 0.34 && k.x < 1.0 && c.x < 1.5 || k.y > 0.34 && k.y < 1.0 && c.y < 1.5))
                        base = float3(0.40, 0.27, 0.10) * (0.72 + 0.40 * mid) * lerp(1.0, 0.75 + 0.5 * smoothstep(0.34, 0.24, length(frac(wp.xz * 15.0) - 0.5)), near);
                    wetness = 0.35 * smoothstep(0.55, 0.75, macro) * damp; base *= 1.0 - 0.45 * wetness;
                }

                // Lamp pools line the avenues; shop windows spill over the pavement.
                float fromWall = max(WALLS.x - b.x, WALLS.y - b.y), shut = lerp(0.58, 1.0, smoothstep(-0.2, 1.5, fromWall)); if (park) shut = 1.0;
                float seen = SkySeen(wp, float3(0, 0, 0)) * shut, sun = SunReaches(wp, float3(0, 0, 0));
                float lz = (frac((wp.z + LAMP0) / 26.0 + 0.5) - 0.5) * 26.0, lx = b.x - 7.4;
                half3 light = lerp(_AmbLow.rgb, _AmbHigh.rgb, saturate(0.75 * n.y)) * lerp(0.45, 1.05, seen) + float3(1.0, 0.56, 0.30) * 0.10 * _Night.x;
                light += _SunCol.rgb * saturate(dot(n, _SunDir.xyz)) * sun * 0.75;
                light += _Night.x * float3(1.45, 0.86, 0.44) * exp(-(lx * lx + lz * lz) * 0.030) * 1.35 * (0.4 + 0.6 * n.y);
                if (!park) light += _Night.x * float3(1.0, 0.62, 0.34) * 0.62 * exp(-max(fromWall, 0.0) * 0.55) * (0.65 + 0.7 * wideN.g) * (b.x < WALLS.x + 1.0 || b.y < WALLS.y + 1.0 ? 1.0 : 0.0);
                half3 col = base * light * 1.5;

                // What the wet holds of the street above it
                float graze = 1.0 - max(-v.y, 0.0), g2 = graze * graze, fr = 0.03 + 0.80 * g2 * g2 * graze;
                half hold = flat ? fr * (paved ? wetness * 0.8 : lerp(0.32 + 0.45 * wetness, 1.0, smoothstep(0.35, 0.05, rough))) * (1.0 - 0.75 * saturate(rough - 0.05)) : 0.0;
                if (hold > 0.012)
                {
                    float3 r = reflect(v, normalize(lerp(up, n, saturate(rough * 0.5)))); r.y = abs(r.y);
                    float2 h2 = r.xz / max(length(r.xz), 1e-3); float down = max(abs(h2.x), abs(h2.y)); down *= down; down *= down * down;                       // looking along a street there is more sky in it
                    half3 blur = lerp(lerp(_AmbLow.rgb, _AmbHigh.rgb, 0.4) * float3(0.42, 0.37, 0.40) + _Night.x * float3(0.16, 0.09, 0.045), SkyBase(r), saturate(0.12 + 0.60 * down + r.y * 0.8));
                    half3 image = blur; if (rough < 0.3 && dist < 110.0 && _Rooms > 0.25) image = lerp(blur, CityRay(wp, r, saturate(dist * 0.008), float2(max(w.x, w.y), 0.002)), smoothstep(0.30, 0.10, rough) * smoothstep(110.0, 70.0, dist));
                    col = lerp(col, image * 0.95, hold);
                    half smear = exp(-lx * lx * 0.10) * exp(-abs(lz) * 0.16);
                    col += _Night.x * float3(1.2, 0.66, 0.30) * smear * hold * 0.8;
                }
                if (sun > 0.01) col += Shine(v, n, max(rough, 0.12), sun, 0.0) * 0.6;
                return float4(Tone(Fogged(col, wp, v, dist) + Dither(i.pos.xy)), 1.0);
            }
            ENDHLSL
        }
    }
}
