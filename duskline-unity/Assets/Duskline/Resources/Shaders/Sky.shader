Shader "Duskline/Sky"
{
    Properties { _CloudMap ("Clouds", 2D) = "black" {} }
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
            TEXTURE2D(_CloudMap); SAMPLER(sampler_CloudMap);      // r: how thick the heaps are, g: high wisps, b: fine billows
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
            float Heap(float2 p, float fine)
            {
                float3 c = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, p).rgb;
                return saturate((c.r - 0.46 - fine * 0.20 * (1.0 - SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, p * 4.3 + 0.17).b)) * 2.4);
            }

            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d = normalize(i.dir), c = SkyBase(d);
                float s = max(dot(d, _SunDir.xyz), 0.0);
                c += _HaloCol.rgb * (pow(s, 24.0) * 0.45 + pow(s, 260.0) * 0.9);
                half disc = smoothstep(0.99945, 0.99965, s) * smoothstep(-0.005, 0.01, d.y), cover = 0.0;
                half3 cloud = 0.0;
                if (d.y > 0.008)
                {
                    // Two decks: heaps lit from the sun's side with shaded bellies, and wisps far above them.
                    float2 drift = _Clock.x * float2(0.00040, 0.00015), p = d.xz / (d.y + 0.10) * 0.105 + drift;
                    float2 to = _SunFlat.xy * (0.010 + 0.022 * (1.0 - saturate(_SunDir.y)));
                    half t0 = Heap(p, 1.0), t1 = Heap(p + to, 0.6), t2 = Heap(p + to * 2.6, 0.3);
                    half through = exp(-(t0 * 0.7 + t1 * 1.5 + t2 * 1.6)), rim = exp(-t0 * 4.5);
                    half toward = pow(s * 0.5 + 0.5, 6.0);
                    half3 lit = lerp(_CloudLit.rgb, _SunCol.rgb * 0.75 + _CloudLit.rgb * 0.45, 0.45 * toward + 0.2);
                    half3 belly = lerp(_CloudDark.rgb, SkyBase(float3(d.x, 0.25, d.z)), 0.35);
                    cloud = lerp(belly, lit, saturate(through * 1.15)) + _HaloCol.rgb * rim * pow(s, 10.0) * 0.8;                       // silver lining
                    half seen = smoothstep(0.012, 0.11, d.y);
                    cover = smoothstep(0.0, 0.42, t0) * seen * 0.94;
                    half wisp = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, d.xz / (d.y + 0.22) * float2(0.10, 0.13) + drift * 0.5 + 0.4).g;
                    wisp = smoothstep(0.42, 0.95, wisp) * 0.60 * seen;
                    c = lerp(c, lerp(_CloudLit.rgb, _CloudDark.rgb, 0.25 + 0.35 * (1.0 - toward)), wisp);
                    if (_Night.z > 0.01)
                    {
                        float2 g = d.xz / (1.0 + d.y) * 170.0, id = floor(g);
                        float h = hash12(id);
                        c += _Night.z * step(0.976, h) * (1.0 - smoothstep(0.0, 0.26, length(frac(g) - 0.5))) * lerp(smoothstep(0.22, 0.65, d.y), smoothstep(0.05, 0.3, d.y), saturate(_Night.z - 0.6)) * (1.0 - wisp) * (0.25 + 0.6 * hash12(id + 9.0));
                    }
                }
                c = lerp(c, _DiscCol.rgb, disc * min(1.0, _DiscCol.r * 4.0));
                c = lerp(c, cloud, cover);
                return float4(Tone(c + Dither(i.pos.xy)), 1.0);
            }
            ENDHLSL
        }
    }
}
