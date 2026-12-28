Shader "Duskline/Home"
{
    // The apartment: baked light. uv0 = bake, vertex colour = material. Two bakes, daylight through the windows and the lamps, mixed by the time of day.
    Properties
    {
        _AlbedoTex ("Colour", 2D) = "grey" {}
        _DayTex ("Light from the sky", 2D) = "black" {}
        _LampTex ("Light from the lamps", 2D) = "black" {}
    }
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
            TEXTURE2D(_AlbedoTex); SAMPLER(sampler_AlbedoTex);
            TEXTURE2D(_DayTex); SAMPLER(sampler_DayTex);
            TEXTURE2D(_LampTex); SAMPLER(sampler_LampTex);
            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 wp : TEXCOORD1; float3 n : TEXCOORD2; float4 col : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };

            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(w); o.wp = Game(w); o.n = Game(TransformObjectToWorldDir(i.n)); o.uv = i.uv; o.col = i.col;
                return o;
            }

            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 base = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, i.uv).rgb;
                float3 day = SAMPLE_TEXTURE2D(_DayTex, sampler_DayTex, i.uv).rgb, lamp = SAMPLE_TEXTURE2D(_LampTex, sampler_LampTex, i.uv).rgb;
                day *= day * 4.0; lamp *= lamp * 4.0;                                                      // stored as square roots
                float3 n = normalize(i.n), v = normalize(i.wp - Eye());
                float3 sky = _AmbHigh.rgb * 1.1 + _SunCol.rgb * 0.12 + SkyBase(float3(-0.8, 0.2, -0.6)) * 0.5;
                float3 light = day * sky + lamp * float3(1.0, 0.66, 0.38) * (0.35 + 0.65 * saturate(_Night.x));
                float gloss = i.col.a;                                                                     // 1 = matt, 0 = polished, above 1 never
                float3 r = reflect(v, n);
                float fr = (1.0 - gloss) * (0.06 + 0.6 * pow(1.0 - max(-dot(v, n), 0.0), 5.0));
                float3 c = base * light + (day * SkyBase(float3(r.x, abs(r.y), r.z)) + lamp * 0.5) * fr;
                c = lerp(c, base * float3(3.4, 2.5, 1.6) * (0.5 + 0.5 * saturate(_Night.x)), step(i.col.r, 0.25));        // lampshades
                return float4(Tone(c + Dither(i.pos.xy)), 1.0);
            }
            ENDHLSL
        }
    }
}
