Shader "Duskline/Halo"
{
    // The glow of the evening air round street lamps and signals. All four corners sit on the lamp; uv1.x = radius, alpha 0.25 blinks.
    Properties { }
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
            struct A { float4 pos : POSITION; float4 col : COLOR; float2 uv : TEXCOORD0; float2 size : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half3 col : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 at = TransformObjectToWorld(i.pos.xyz), v = at - _WorldSpaceCameraPos.xyz; float d = length(v);
                float3 f = v / max(d, 1e-4), r = normalize(cross(float3(0, 1, 0), f) + float3(1e-5, 0, 0)), u = cross(f, r);
                float2 q = i.uv * 2.0 - 1.0; bool blinks = i.col.a < 0.5;
                float on = blinks ? step(0.5, frac(_Clock.x * 0.9)) : saturate(_Night.x), near = smoothstep(1.5, 6.0, d), away = exp(-d * 0.0045);
                float size = i.size.x * on > 0.01 && d < 700.0 ? i.size.x * max(1.0, d * 0.010) : 0.0;                      // nothing to draw by day
                o.pos = TransformWorldToHClip(at + (r * q.x + u * q.y) * size - f * min(0.35, d * 0.5));
                o.uv = q; o.col = Tone(i.col.rgb * (0.98 * on * near * away * (blinks ? 0.5 + _Night.x : 1.0)));
                return o;
            }
            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half d = saturate(1.0 - length(i.uv)); d *= d;
                return half4(i.col * (d * d * 0.80 + d * 0.20), 0.0);
            }
            ENDHLSL
        }
    }
}
