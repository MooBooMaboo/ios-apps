Shader "Duskline/Beacon"
{
    // Aircraft lights. One mesh for all: position = centre, uv = corner.
    Properties
    {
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

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float a : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 at = TransformObjectToWorld(i.pos.xyz), v = at - _WorldSpaceCameraPos.xyz; float d = length(v);
                float3 f = v / max(d, 1e-4), r = normalize(cross(float3(0, 1, 0), f) + float3(1e-5, 0, 0)), u = cross(f, r);
                float2 q = i.uv * 2.0 - 1.0;
                o.pos = TransformWorldToHClip(at + (r * q.x + u * q.y) * 1.5 * max(1.0, d * 0.006));
                o.uv = q; o.a = 0.25 + 0.75 * smoothstep(0.5, 1.0, sin(_Clock.x * 2.4 + at.x));
                return o;
            }

            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return float4(Tone(float3(1.0, 0.10, 0.12) * i.a * pow(max(1.0 - length(i.uv), 0.0), 2.0) * (0.5 + 2.0 * _Night.x)), 0.0);
            }
            ENDHLSL
        }
    }
}
