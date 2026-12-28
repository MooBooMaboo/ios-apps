Shader "Duskline/Car"
{
    // Cars and trains: paint under clear coat, glass, chrome and lamps. Vertex alpha: 1 = paint (times the tint), 0.75 = as is, 0.5 = glass, 0.25 = head or tail lamp.
    Properties
    {
        _Tint ("Paint", Vector) = (1, 1, 1, 1)
        _Inside ("Lit inside", Float) = 0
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
            #include "Surface.hlsl"
            float _Inside;
            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
            UNITY_INSTANCING_BUFFER_END(Props)
            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float4 col : TEXCOORD2; float inside : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };

            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(w); o.wp = Game(w); o.n = Game(TransformObjectToWorldDir(i.n)); o.col = i.col;
                float4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _Tint);
                if (i.col.a > 0.9) o.col.rgb *= tint.rgb;
                o.inside = _Inside * step(abs(i.pos.x), 1.375) * step(13.6, i.pos.y) * step(i.pos.y, 15.96);
                return o;
            }

            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 cam = Eye(), v = normalize(i.wp - cam), n = normalize(i.n), r = reflect(v, n);
                float2 spread = float2(0.0, length(fwidth(r)));
                half seen = lerp(0.55, 1.0, SkySeen(i.wp, float3(0, 0, 0))), sun = SunReaches(i.wp, float3(0, 0, 0));
                half under = lerp(0.35, 1.0, smoothstep(0.05, 0.75, i.wp.y));                                  // darker down by the road
                half3 light = lerp(_AmbLow.rgb, _AmbHigh.rgb, 0.5 + 0.5 * n.y) * 0.85 * seen * under + _SunCol.rgb * max(dot(n, _SunDir.xyz), 0.0) * sun + float3(1.0, 0.43, 0.15) * 0.34 * _Night.x * (0.6 + 0.4 * n.y);
                half fr = 0.05 + 0.75 * pow(1.0 - max(-dot(v, n), 0.0), 5.0);
                half3 road = _AmbLow.rgb * 0.13 + _Night.x * float3(0.10, 0.055, 0.025), above = lerp(_AmbLow.rgb * 0.35, SkyBase(r), smoothstep(0.05, 0.35, r.y));
                if (r.y > 0.0 && _Rooms > 0.75 && length(i.wp - cam) < 30.0) above = CityRay(i.wp, r, i.col.a > 0.9 ? 0.50 : 0.42, spread);                       // the street itself slides over the coat
                half3 env = lerp(road, above, smoothstep(-0.03, 0.05, r.y));
                env += _Night.x * float3(1.6, 0.85, 0.36) * pow(max(sin(i.wp.z * 0.2417 + r.z * 3.0), 0.0), 14.0) * smoothstep(0.35, 0.8, r.y);      // street lamps sliding over the coat
                half glint = pow(max(dot(r, _SunDir.xyz), 0.0), 160.0) * sun;
                half3 c;
                if (i.col.a < 0.3) c = i.col.rgb * lerp(0.9, 4.0, saturate(_Night.x));
                else if (i.col.a < 0.6) c = lerp(i.col.rgb * light * 0.35, env, 0.16 + fr) + _SunCol.rgb * glint * 1.6;
                else if (i.col.a < 0.9) c = i.col.rgb * light;
                else c = i.col.rgb * light * 0.92 + env * (0.07 + fr) + _SunCol.rgb * glint * 0.9;
                c = lerp(c, i.col.rgb * float3(1.0, 0.86, 0.68) * (0.55 + 0.30 * n.y + 0.25 * abs(n.x)), i.inside * step(0.6, i.col.a));
                return float4(Tone(Fogged(c, i.wp, cam)), 1.0);
            }
            ENDHLSL
        }
    }
}
