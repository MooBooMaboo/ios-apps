Shader "Duskline/Fitting"
{
    // The same as Prop, for things drawn by the hundred: each has its own colour, worn where vertex alpha is 0.9.
    Properties { _Tint ("Tint", Vector) = (1, 1, 1, 1) }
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
            #include "Stuff.hlsl"
            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
            UNITY_INSTANCING_BUFFER_END(Props)
            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 wn : TEXCOORD1; float4 col : TEXCOORD2; float2 skin : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(w); o.wp = Game(w); o.col = i.col; o.skin = i.uv;
                float3x3 m = (float3x3)GetObjectToWorldMatrix();                 // stretched pieces need their normals squeezed
                float3 s = m[0] * m[0] + m[1] * m[1] + m[2] * m[2];
                o.wn = Game(normalize(mul(m, i.n / s)));
                float4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _Tint);
                if (abs(i.col.a - 0.9) < 0.05) o.col.rgb *= tint.rgb;
                return o;
            }
            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return float4(Tone(Stuff(i.wp, normalize(i.wn), i.col, i.skin, Eye()) + Dither(i.pos.xy)), 1.0);
            }
            ENDHLSL
        }
    }
}
