Shader "Duskline/Shade"
{
    // Comfort vignette and fades, on a shell round the head.
    Properties
    {
        _Narrow ("Narrow", Float) = 0
        _Fade ("Fade", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+90" }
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
            CBUFFER_START(UnityPerMaterial)
            float _Narrow, _Fade;
            CBUFFER_END
            struct A { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 d : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(i.pos.xyz); o.d = i.pos.xyz;
                return o;
            }

            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float ang = acos(clamp(normalize(i.d).z, -1.0, 1.0)), e = lerp(1.35, 0.52, _Narrow);
                return float4(Tone(float3(0.005, 0.005, 0.007)), max(smoothstep(e, e + 0.22, ang) * min(1.0, _Narrow * 4.0), _Fade));
            }
            ENDHLSL
        }
    }
}
