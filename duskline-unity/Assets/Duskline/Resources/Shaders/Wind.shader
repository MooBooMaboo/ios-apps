Shader "Duskline/Wind"
{
    // Streaks of air. They exist only at speed and never cross the middle of the view.
    Properties
    {
        _Vel ("Velocity", Vector) = (0, 0, 0, 0)
        _Level ("Level", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Air.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Vel;      // Unity axes
            float _Level;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float f : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                const float S = 26.0;
                float3 eye = _WorldSpaceCameraPos.xyz, w = eye + (frac(i.pos.xyz - eye / S) - 0.5) * S, d = w - eye;
                float3 dir = normalize(_Vel.xyz + 1e-4);
                float r = length(d), off = length(d - dir * dot(d, dir));
                o.f = _Level * (1.0 - i.uv.y * 0.9) * smoothstep(3.0, 6.0, off) * (1.0 - smoothstep(9.0, 13.0, r));
                float3 s = normalize(cross(dir, d + 1e-4));
                o.pos = TransformWorldToHClip(w - _Vel.xyz * i.uv.y * 0.045 + s * i.uv.x * 0.007);
                return o;
            }

            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return float4(Tone(float3(1.0, 0.82, 0.74) * i.f * 0.42), 0.0);
            }
            ENDHLSL
        }
    }
}
