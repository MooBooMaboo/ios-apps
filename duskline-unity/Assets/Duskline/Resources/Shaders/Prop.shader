Shader "Duskline/Prop"
{
    // Lit-and-fogged props tinted by vertex colour; vertex alpha below 0.5 means it glows.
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
            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 wn : TEXCOORD1; float4 col : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(w); o.wp = Game(w); o.wn = Game(TransformObjectToWorldDir(i.n)); o.col = i.col;
                return o;
            }
            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 cam = Eye(), n = normalize(i.wn);
                float seen = lerp(0.6, 1.0, SkySeen(i.wp, float3(0, 0, 0)));
                float3 light = lerp(_AmbLow.rgb, _AmbHigh.rgb, 0.5 + 0.5 * n.y) * seen + _SunCol.rgb * max(dot(n, _SunDir.xyz), 0.0) * SunReaches(i.wp, float3(0, 0, 0)) + float3(1.0, 0.43, 0.15) * 0.42 * _Night.x * exp(-i.wp.y * 0.12);
                float3 c = i.col.a < 0.5 ? i.col.rgb * lerp(0.5, 3.2, saturate(_Night.x)) : i.col.rgb * light;
                return float4(Tone(Fogged(c, i.wp, cam)), 1.0);
            }
            ENDHLSL
        }
    }
}
