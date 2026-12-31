Shader "Duskline/Line"
{
    // Web line, a few threads twisted together: a strip that turns to face each eye. Normal = the way it runs, uv = side, share of its length.
    Properties
    {
        _Accent ("Accent", Vector) = (1, 1, 1, 0)
        _Load ("Tension", Float) = 0
        _Len ("Length", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Air.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Accent;
            float _Load, _Len;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float2 uv : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(i.pos.xyz), v = p - _WorldSpaceCameraPos.xyz; float d = length(v);
                float3 s = normalize(cross(i.n + float3(1e-6, 0, 0), v / max(d, 1e-4)) + 1e-6);
                p += s * i.uv.x * max(0.0026, d * 0.00085);
                o.pos = TransformWorldToHClip(p); o.wp = Game(p); o.uv = i.uv;
                return o;
            }

            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 cam = Eye(); float d = distance(i.wp, cam), core = sqrt(max(1.0 - i.uv.x * i.uv.x, 0.0));
                float s = i.uv.y * _Len, close = 1.0 - smoothstep(0.8, 5.0, d);
                float a = sin(s * 900.0 + i.uv.x * 2.6), b = sin(s * 900.0 - i.uv.x * 2.6 + 1.6);
                float3 fibre = lerp(float3(0.46, 0.44, 0.52), float3(0.96, 0.95, 0.99), core);
                fibre *= lerp(1.0, 0.62 + 0.38 * smoothstep(-0.2, 0.7, max(a, b)), close);
                fibre = lerp(fibre, _Accent.rgb, step(0.72, sin(s * 225.0 + i.uv.x * 1.3)) * 0.25 * close);          // tracer thread
                fibre *= max(1.0, dot(_AmbHigh.rgb + _SunCol.rgb * 0.5, 0.333));                                       // in sunlight white has to outshine the wall behind it
                float pulse = smoothstep(0.90, 1.0, sin(s * 0.9 + _Clock.x * 22.0)) * _Load;
                fibre += _Accent.rgb * (0.03 + 0.35 * _Load * core + pulse * 0.9);
                return float4(Tone(Fogged(fibre, i.wp, cam)), 1.0);
            }
            ENDHLSL
        }
    }
}
