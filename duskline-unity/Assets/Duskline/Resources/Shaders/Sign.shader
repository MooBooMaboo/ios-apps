Shader "Duskline/Sign"
{
    // Words in the city: raised letters by day, lit tubes with a halo after dark. uv1.x = how bright.
    Properties { _FontTex ("Letters", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-60" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Air.hlsl"
            TEXTURE2D(_FontTex); SAMPLER(sampler_FontTex);
            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; float2 uv : TEXCOORD0; float2 glow : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float3 col : TEXCOORD2; float3 uv : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(w); o.wp = Game(w); o.n = Game(i.n); o.col = i.col.rgb; o.uv = float3(i.uv, i.glow.x);
                return o;
            }
            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 cam = Eye(), n = normalize(i.n);
                float d = SAMPLE_TEXTURE2D(_FontTex, sampler_FontTex, i.uv.xy).r, w = max(fwidth(d), 1e-4);
                float ink = saturate(0.5 + (d - 0.5) / w), core = saturate((d - 0.56) * 6.0);
                float3 light = lerp(_AmbLow.rgb, _AmbHigh.rgb, 0.5) * lerp(0.6, 1.0, SkySeen(i.wp, n)) + _SunCol.rgb * saturate(dot(n, _SunDir.xyz)) * SunReaches(i.wp, n);
                float on = i.uv.z * saturate(_Night.x) * lerp(0.94, 1.0, step(0.04, hash12(floor(float2(_Clock.x * 11.0, i.wp.y + i.wp.x)))));
                float3 c = i.col * light * 0.9 + (i.col * (0.8 + 0.5 * core) + 0.30 * core) * on;
                float halo = smoothstep(0.06, 0.5, d) * (1.0 - ink) * saturate(on) * 0.42;
                float away = 1.0 - exp(-length(i.wp - cam) * 0.0022 * _Night.w);
                return float4(Tone(Fogged(c, i.wp, cam)) * ink + Tone(i.col * halo * (1.0 - away)), ink);
            }
            ENDHLSL
        }
    }
}
