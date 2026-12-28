Shader "Duskline/Under"
{
    // What a car leaves on the road: its shadow, the pool of its headlamps and the red behind it.
    // The mesh is flat; uv = metres from the middle (z forward is negative), uv1 = half width and half length.
    Properties { }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-80" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Air.hlsl"
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; float2 half_ : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float4 uv : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(w); o.wp = Game(w); o.uv = float4(i.uv, i.half_);
                return o;
            }
            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.uv.xy, h = i.uv.zw, q = abs(p) - h + 0.25;
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0), shade = smoothstep(0.85, -0.12, d); shade *= shade * 0.30 + 0.62;
                float ahead = -p.y - h.y, behind = p.y - h.y;                                    // metres in front of the lamps, or behind
                float spread = 0.55 + max(ahead, 0.0) * 0.20, beam = 0.0;
                for (int s = -1; s <= 1; s += 2) { float x = (p.x - s * h.x * 0.68) / spread; beam += exp(-x * x); }
                beam *= smoothstep(-0.2, 1.6, ahead) * exp(-max(ahead - 1.0, 0.0) * 0.26);
                float red = exp(-p.x * p.x * 0.8) * smoothstep(-0.3, 0.3, behind) * exp(-max(behind, 0.0) * 1.1);
                float fade = exp(-length(i.wp - Eye()) * 0.006 * _Night.w) * saturate(_Night.x);
                return float4(Tone((float3(0.42, 0.34, 0.25) * beam * 0.55 + float3(0.30, 0.02, 0.02) * red) * fade), shade * exp(-length(i.wp - Eye()) * 0.003));
            }
            ENDHLSL
        }
    }
}
