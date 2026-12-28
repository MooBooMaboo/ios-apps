Shader "Duskline/Marker"
{
    // Where the hand would hook: three ticks and a dot. Hollow when assist bends the shot.
    Properties
    {
        _Tint ("Tint", Vector) = (1, 1, 1, 0)
        _Solid ("Solid", Float) = 1
        _Turn ("Turn", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" }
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
            float4 _Tint;
            float _Solid, _Turn;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 at = TransformObjectToWorld(float3(0, 0, 0)), v = at - _WorldSpaceCameraPos.xyz; float d = length(v);
                float3 f = v / max(d, 1e-4), r = normalize(cross(float3(0, 1, 0), f) + float3(1e-5, 0, 0)), u = cross(f, r);

                o.pos = TransformWorldToHClip(at + (r * i.pos.x + u * i.pos.y) * max(0.10, d * 0.017)); o.uv = i.uv;
                return o;
            }

            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = (i.uv - 0.5) * 2.0;
                float r = length(p), aa = fwidth(r) * 1.2;
                float seg = abs(frac((atan2(p.y, p.x) + _Turn) / 6.28318 * 3.0 + 3.0) - 0.5);
                float ring = smoothstep(0.62 - aa, 0.62, r) * (1.0 - smoothstep(0.86, 0.86 + aa, r)) * (1.0 - smoothstep(0.29, 0.31, seg));
                float spot = 1.0 - smoothstep(0.15, 0.15 + aa, r);
                float dark = (1.0 - smoothstep(0.80, 0.98, r)) * smoothstep(0.42, 0.62, r) * 0.25;
                float a = max(max(ring, spot) * (0.6 + 0.4 * _Solid), dark);
                return float4(Tone(lerp(float3(0.02, 0.01, 0.03), _Tint.rgb * (0.7 + 0.6 * _Solid), max(ring, spot))), a);
            }
            ENDHLSL
        }
    }
}
