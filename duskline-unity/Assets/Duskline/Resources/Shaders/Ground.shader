Shader "Duskline/Ground"
{
    // Streets, pavements, parks and sea, drawn from world position alone.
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
            #define PITCH float2(88.0, 104.0)
            #define ROAD float2(8.0, 5.5)      // half road widths
            #define LAMP0 516.0

            struct A { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(w); o.wp = Game(w);
                return o;
            }
            float mark(float x, float hw, float w) { return saturate((hw + w * 0.5 - abs(x)) / w); }

            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 cam = Eye(), wp = i.wp, v = wp - cam; float dist = length(v); v /= dist;
                float3 col; float time = _Clock.x;
                if (wp.y < -1.0)
                {
                    float calm = 1.0 / (1.0 + dist * 0.006);
                    float2 p = wp.xz * 0.22;
                    float2 g = float2(vnoise(p + time * 0.35) - vnoise(p * 1.3 - time * 0.3 + 5.0), vnoise(p.yx * 1.1 + time * 0.28 + 9.0) - vnoise(p.yx - time * 0.33)) * calm;
                    float3 n = normalize(float3(g.x * 0.5, 1.0, g.y * 0.5)), r = reflect(v, n); r.y = abs(r.y);
                    col = lerp(_AmbHigh.rgb * float3(0.022, 0.030, 0.052), SkyBase(r), 0.06 + 0.9 * pow(1.0 - max(-dot(v, n), 0.0), 4.0));
                    col += _SunCol.rgb * pow(max(dot(r, _SunDir.xyz), 0.0), 90.0) * 1.7;
                }
                else
                {
                    float2 q = wp.xz / PITCH, a = (frac(q + 0.5) - 0.5) * PITCH;          // metres from the nearest street centres
                    float2 w = max(fwidth(wp.xz), 1e-3);
                    bool rx = abs(a.x) < ROAD.x, rz = abs(a.y) < ROAD.y, road = rx || rz;
                    float away = smoothstep(30.0, 120.0, dist);
                    float grain = lerp(vnoise(wp.xz * 1.6) * 0.6 + vnoise(wp.xz * 7.0) * 0.4, 0.5, away);
                    float grit = (hash12(floor(wp.xz * 46.0)) - 0.5) * (1.0 - smoothstep(4.0, 16.0, dist));      // the stones in the tarmac
                    float3 base; float3 up = float3(0, 1, 0);
                    if (road)
                    {
                        base = float3(0.105, 0.090, 0.120) * (0.70 + 0.6 * grain + 0.35 * grit);
                        base *= 1.0 - 0.35 * smoothstep(0.62, 0.70, vnoise(wp.xz * 0.16)) * (1.0 - away);           // patched tarmac
                        // Tyre-polished tracks down each lane, and the cracks nobody fixed.
                        float across = rx && !rz ? a.x : a.y;
                        float tracks = smoothstep(0.55, 0.0, abs(abs(abs(across) - 3.9 + (rx && !rz ? 0.0 : 1.3)) - (rx && !rz ? 1.0 : 0.8)));
                        base *= 1.0 - 0.13 * tracks * (1.0 - away);
                        float crack = abs(vnoise(wp.xz * 0.55 + 31.0) - 0.5) + 0.02 * vnoise(wp.xz * 6.0);
                        base *= 1.0 - 0.45 * smoothstep(0.016, 0.006, crack) * (1.0 - smoothstep(10.0, 40.0, dist));
                        float paint = 0.0;
                        if (rx && !rz)
                        {
                            float c = abs(a.y) - ROAD.y - 2.6;
                            paint = max(mark(abs(a.x) - 0.22, 0.07, w.x), mark(abs(a.x) - 4.0, 0.07, w.x) * step(0.5, frac(wp.z / 9.0)));
                            if (abs(c) < 1.6) paint = step(0.5, frac(a.x / 1.25)) * mark(c, 1.5, w.y);
                            paint = max(paint, mark(abs(a.y) - ROAD.y - 5.4, 0.2, w.y));
                        }
                        else if (rz && !rx)
                        {
                            float c = abs(a.x) - ROAD.x - 2.6;
                            paint = mark(a.y, 0.08, w.y) * step(0.5, frac(wp.x / 9.0));
                            if (abs(c) < 1.6) paint = step(0.5, frac(a.y / 1.25)) * mark(c, 1.5, w.x);
                        }
                        float worn = smoothstep(0.30, 0.62, vnoise(wp.xz * 2.3 + 17.0) + 0.25 * vnoise(wp.xz * 9.0));
                        base = lerp(base, float3(0.52, 0.44, 0.42), paint * 0.80 * lerp(worn, 0.8, away));
                        // Manhole covers
                        float2 mh = (frac(wp.xz / float2(44.0, 34.67) + 0.27) - 0.5) * float2(44.0, 34.67);
                        float md = length(mh);
                        if (md < 0.42 && dist < 60.0)
                        {
                            float2 k = frac(mh * 9.0) - 0.5;
                            base = float3(0.085, 0.078, 0.095) * (0.75 + 0.5 * step(0.22, max(abs(k.x), abs(k.y)))) * (md > 0.37 ? 0.45 : 1.0);
                        }
                    }
                    else
                    {
                        float2 s = abs(frac(wp.xz / 1.8) - 0.5), slab = floor(wp.xz / 1.8);
                        float joint = step(0.488, max(s.x, s.y)) * (1.0 - smoothstep(20.0, 60.0, dist));
                        base = float3(0.185, 0.145, 0.165) * (0.75 + 0.4 * grain + 0.18 * grit) * (1.0 - 0.45 * joint) * (0.93 + 0.14 * hash12(slab) * (1.0 - away));
                        float gum = smoothstep(0.045, 0.03, length(frac(wp.xz * 0.9 + hash12(floor(wp.xz * 0.9))) - 0.5) * (1.0 + 2.0 * hash12(floor(wp.xz * 0.9) + 3.0)));
                        base *= 1.0 - 0.4 * gum * (1.0 - smoothstep(6.0, 20.0, dist));
                        // Granite kerb, a shade lighter than the slabs
                        float2 kerb = abs(a) - ROAD; float edge = min(abs(a.x) > ROAD.x ? kerb.x : 9.0, abs(a.y) > ROAD.y ? kerb.y : 9.0);
                        base = lerp(base, float3(0.27, 0.235, 0.25) * (0.8 + 0.3 * grain), step(edge, 0.22));
                        float2 b = floor(q);
                        if (all(b == float2(2.0, 1.0)) || all(b == float2(-3.0, -3.0)))
                        {
                            float blade = vnoise(wp.xz * float2(23.0, 9.0)) * vnoise(wp.xz * float2(11.0, 29.0) + 5.0);
                            base = lerp(float3(0.040, 0.066, 0.034), float3(0.075, 0.085, 0.036), grain) * (0.75 + 0.9 * blade * (1.0 - away) + 0.25 * away);
                        }
                    }
                    // Lamp pools line the avenues.
                    float seen = SkySeen(wp, float3(0, 0, 0));
                    float lz = (frac((wp.z + LAMP0) / 26.0 + 0.5) - 0.5) * 26.0, lx = abs(a.x) - 8.4;
                    float3 light = lerp(_AmbLow.rgb, _AmbHigh.rgb, 0.75) * lerp(0.45, 1.05, seen) + float3(1.0, 0.56, 0.30) * 0.10 * _Night.x;
                    light += _SunCol.rgb * max(_SunDir.y, 0.0) * SunReaches(wp, float3(0, 0, 0)) * 0.75;
                    light += _Night.x * float3(1.45, 0.86, 0.44) * exp(-(lx * lx + lz * lz) * 0.026) * 1.25;
                    col = base * light * 1.5;
                    if (road)                                                            // damp: holds sky and lamplight at low angles
                    {
                        float3 r = reflect(v, up);
                        float wet = smoothstep(0.35, 0.75, vnoise(wp.xz * 0.11 + 3.0));
                        float hold = pow(1.0 - max(-v.y, 0.0), 5.0) * (0.30 + 0.45 * wet) * (0.6 + 0.5 * grain);
                        col = lerp(col, SkyBase(r) * 0.9, hold);
                        // Long warm smears under each lamp
                        float smear = exp(-lx * lx * 0.10) * exp(-abs(lz) * 0.16);
                        col += _Night.x * float3(1.2, 0.66, 0.30) * smear * hold * 0.8;
                    }
                }
                return float4(Tone(Fogged(col, wp, cam) + Dither(i.pos.xy)), 1.0);
            }
            ENDHLSL
        }
    }
}
