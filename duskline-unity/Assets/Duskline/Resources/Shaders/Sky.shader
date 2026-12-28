Shader "Duskline/Sky"
{
    Properties { }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Pass
        {
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Air.hlsl"
            struct A { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(i.pos.xyz);
                o.dir = Game(i.pos.xyz);
                return o;
            }
            float fbm(float2 p) { return vnoise(p) * 0.5 + vnoise(p * 2.1 + 7.0) * 0.27 + vnoise(p * 4.3 + 3.0) * 0.15 + vnoise(p * 8.7) * 0.08; }

            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d = normalize(i.dir), c = SkyBase(d);
                float s = max(dot(d, _SunDir.xyz), 0.0);
                c += _HaloCol.rgb * (pow(s, 24.0) * 0.45 + pow(s, 260.0) * 0.9);
                float disc = smoothstep(0.99945, 0.99965, s) * smoothstep(-0.005, 0.01, d.y);
                c = lerp(c, _DiscCol.rgb, disc * min(1.0, _DiscCol.r * 4.0));
                if (d.y > 0.01)
                {
                    // Long thin cloud streets.
                    float2 p = d.xz / (d.y + 0.16);
                    float n = fbm(float2(p.x * 0.9, p.y * 2.6) + _Clock.x * float2(0.004, 0.0015));
                    float m = smoothstep(0.50, 0.80, n) * smoothstep(0.01, 0.12, d.y) * (1.0 - smoothstep(0.40, 0.75, d.y));
                    c = lerp(c, lerp(_CloudDark.rgb, _CloudLit.rgb, pow(s * 0.5 + 0.5, 6.0)), m * 0.55);
                    if (_Night.z > 0.01)
                    {
                        float2 g = d.xz / (1.0 + d.y) * 170.0, id = floor(g);
                        float h = hash12(id);
                        c += _Night.z * step(0.976, h) * (1.0 - smoothstep(0.0, 0.26, length(frac(g) - 0.5))) * lerp(smoothstep(0.22, 0.65, d.y), smoothstep(0.05, 0.3, d.y), saturate(_Night.z - 0.6)) * (1.0 - m) * (0.25 + 0.6 * hash12(id + 9.0));
                    }
                }
                return float4(Tone(c + Dither(i.pos.xy)), 1.0);
            }
            ENDHLSL
        }
    }
}
