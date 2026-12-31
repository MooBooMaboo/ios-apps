Shader "Duskline/Panel"
{
    // Menus, HUD and map, one draw each. uv1: kind (0 box, 1 letters, 2 round map, 3 square map), then half width, half height, corner radius; uv2.x = outline width of a box, or how much fatter to draw a letter. Colours are linear and go out as they are.
    Properties
    {
        _FontTex ("Letters (distance field)", 2D) = "black" {}
        _MapTex ("Map", 2D) = "black" {}
        _Alpha ("Alpha", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+60" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Air.hlsl"
            TEXTURE2D(_FontTex); SAMPLER(sampler_FontTex);
            TEXTURE2D(_MapTex); SAMPLER(sampler_MapTex);
            CBUFFER_START(UnityPerMaterial)
            float _Alpha;
            CBUFFER_END
            struct A { float4 pos : POSITION; float4 col : COLOR; float2 uv : TEXCOORD0; float4 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float4 col : COLOR; float2 uv : TEXCOORD0; nointerpolation float4 box : TEXCOORD1; float2 line_ : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(i.pos.xyz); o.col = i.col; o.uv = i.uv; o.box = i.uv1; o.line_ = i.uv2;
                return o;
            }

            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float4 c = i.col;
                if (i.box.x < 0.5)
                {
                    float2 q = abs(i.uv) - i.box.yz + i.box.w;
                    float d = min(max(q.x, q.y), 0.0) + length(max(q, 0.0)) - i.box.w;
                    if (i.line_.x > 0.0) d = abs(d + i.line_.x * 0.5) - i.line_.x * 0.5;
                    c.a *= saturate(0.5 - d / max(fwidth(d), 1e-5));
                }
                else if (i.box.x < 1.5)
                {
                    float d = SAMPLE_TEXTURE2D(_FontTex, sampler_FontTex, i.uv).r - 0.5 + i.line_.x;
                    c.a *= saturate(0.5 + d / max(fwidth(d), 1e-4));
                }
                else
                {
                    float3 m = SAMPLE_TEXTURE2D(_MapTex, sampler_MapTex, i.uv).rgb;
                    if (i.box.x > 2.5) return float4(m * c.rgb, c.a * _Alpha);
                    float d = length(i.line_) - 1.0;
                    c = float4(m * c.rgb, c.a * saturate(0.5 - d / max(fwidth(d), 1e-5)) * lerp(1.0, 0.75, smoothstep(-0.5, 0.0, d)));
                }
                return float4(c.rgb, c.a * _Alpha);
            }
            ENDHLSL
        }
    }
}
