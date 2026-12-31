Shader "Duskline/Additive"
{
    // Light with no surface: beams, laser, rings. With 1 in the tint's w it covers what is behind it, so a colour stays that colour in front of a bright wall.
    Properties
    {
        _Tint ("Tint", Vector) = (1, 1, 1, 0)
        _Level ("Level", Float) = 1
        _Fall ("Fades with height", Float) = 0
        _Scan ("Fine lines, per metre of height", Float) = 0
        _Near ("Metres it may lie behind something and still show", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Air.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            float _Level, _Fall, _Scan, _Near;
            CBUFFER_END
            struct A { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 h : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(i.pos.xyz); o.h = float2(i.pos.y, (TransformObjectToWorld(i.pos.xyz).y - TransformObjectToWorld(float3(0, 0, 0)).y) * _Scan);
                float3 w = TransformObjectToWorld(i.pos.xyz); float4 n = TransformWorldToHClip(w + normalize(GetCameraPositionWS() - w) * _Near); if (_Near > 0) o.pos.z = n.z / n.w * o.pos.w;
                return o;
            }

            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return float4(Tone(_Tint.rgb * lerp(_Level, min(_Level, 1.0), _Tint.w) * exp(-i.h.x * _Fall) * (_Scan > 0 ? 0.80 + 0.20 * sin(i.h.y) : 1.0)), saturate(_Tint.w * _Level));
            }
            ENDHLSL
        }
    }
}
