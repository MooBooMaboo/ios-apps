Shader "Duskline/Leaf"
{
    // Crowns of trees: sprigs cut out of a texture, stirred by the wind, with the sun shining through them.
    // Vertex colour: the tree's own green; alpha = how deep inside the crown.
    Properties { _LeafTex ("Sprigs", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            AlphaToMask On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Air.hlsl"
            TEXTURE2D(_LeafTex); SAMPLER(sampler_LeafTex);
            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float4 col : TEXCOORD2; float2 uv : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.pos.xyz);
                float t = _Clock.x * 1.3 + dot(w.xz, float2(0.35, 0.27)), tip = 1.0 - frac(i.uv.y * 2.0 - 0.002);           // twig ends move most
                w += float3(sin(t) + 0.4 * sin(t * 2.7 + w.y * 2.0), 0.35 * sin(t * 1.9 + w.x * 3.0), cos(t * 0.8)) * 0.030 * (0.35 + tip) * smoothstep(1.5, 5.0, w.y);
                o.pos = TransformWorldToHClip(w); o.wp = Game(w); o.n = Game(TransformObjectToWorldDir(i.n)); o.col = i.col; o.uv = i.uv;
                return o;
            }
            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float4 s = SAMPLE_TEXTURE2D(_LeafTex, sampler_LeafTex, i.uv);
                float a = saturate((s.a - 0.42) / max(fwidth(s.a), 0.06) + 0.5); clip(a - 0.12);
                float3 cam = Eye(), v = normalize(i.wp - cam), n = normalize(i.n);
                float seen = SkySeen(i.wp, float3(0, 0, 0)), sun = SunReaches(i.wp, float3(0, 0, 0)), deep = i.col.a;
                float3 base = i.col.rgb * lerp(float3(0.90, 1.05, 0.95), float3(1.35, 1.10, 0.75), s.b) * s.r * 2.1;
                float3 light = lerp(_AmbLow.rgb, _AmbHigh.rgb, 0.55 + 0.45 * n.y) * lerp(0.55, 1.0, seen);
                light += _SunCol.rgb * sun * saturate(0.35 + 0.65 * dot(n, _SunDir.xyz)) * 0.9 + float3(1.0, 0.50, 0.20) * 0.50 * _Night.x * exp(-abs(i.wp.y - 5.0) * 0.18);
                float back = saturate(dot(v, _SunDir.xyz)); back *= back;
                float3 c = base * light * lerp(0.34, 1.12, deep) + base * float3(1.5, 1.7, 0.6) * _SunCol.rgb * sun * back * s.g * deep * 1.1;
                c += _SunCol.rgb * sun * pow(saturate(dot(normalize(_SunDir.xyz - v), n)), 24.0) * 0.05 * deep;
                return float4(Tone(Fogged(c, i.wp, cam) + Dither(i.pos.xy)), a);
            }
            ENDHLSL
        }
    }
}
