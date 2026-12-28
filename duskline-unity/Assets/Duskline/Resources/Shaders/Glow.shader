Shader "Duskline/Glow"
{
    // Gates and anchors: lit solids. Vertex alpha is the place of a bar in the ripple.
    Properties
    {
        _Tint ("Tint", Vector) = (1, 1, 1, 0)
        _Ripple ("Ripple", Float) = 0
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
            float4 _Tint;
            float _Ripple;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float a : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(w); o.wp = Game(w); o.n = Game(TransformObjectToWorldDir(i.n)); o.a = i.col.a;
                return o;
            }

            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 cam = Eye();
                float k = 1.0 + _Ripple * (0.35 + 0.65 * pow(0.5 + 0.5 * sin(_Clock.x * 5.0 - i.a * 6.2831), 3.0));
                float edge = 0.72 + 0.28 * abs(dot(normalize(i.n), normalize(cam - i.wp)));
                float3 c = _Tint.rgb * k * edge;
                return float4(Tone(lerp(c, Fogged(c, i.wp, cam), 0.35)), 1.0);
            }
            ENDHLSL
        }
    }
}
