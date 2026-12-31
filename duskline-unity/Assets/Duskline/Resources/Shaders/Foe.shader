Shader "Duskline/Foe"
{
    // The Night Crew: baked cloth, leather, skin and steel (Tools/build_foes.py) under the city's light.
    Properties
    {
        _AlbedoTex ("Colour, a = 1 - glow", 2D) = "grey" {}
        _KeyA ("Cloth to dye: which way its colour points, a = how near counts", Vector) = (0, 0, 0, 2)
        _DyeA ("What it becomes, a = brighter than this is left alone", Vector) = (0, 0, 0, 0)
        _KeyB ("The same for a second cloth", Vector) = (0, 0, 0, 2)
        _DyeB ("", Vector) = (0, 0, 0, 0)
        _NormalTex ("Slope x, slope y, roughness (below a half: metal), sky seen", 2D) = "grey" {}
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
            TEXTURE2D(_NormalTex); SAMPLER(sampler_NormalTex);
            float4 _KeyA, _DyeA, _KeyB, _DyeB;
            /// Everybody buys their own hoodie: one cloth changes colour, its folds, stitches and dirt stay.
            half3 Dyed(half3 c, float4 key, float4 dye) { half l = dot(c, half3(0.3, 0.59, 0.11)); return lerp(c, dye.rgb * l, smoothstep(key.w, lerp(key.w, 1.0, 0.45), dot(c, key.xyz) / max(length(c), 1e-3)) * step(l, dye.w)); }
            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 wp : TEXCOORD1; float3 n : TEXCOORD2; float3 t : TEXCOORD3; float3 b : TEXCOORD4; half2 open : TEXCOORD5; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(w); o.wp = Game(w); o.uv = i.uv;
                o.n = Game(TransformObjectToWorldDir(i.n)); o.t = Game(TransformObjectToWorldDir(i.t.xyz)); o.b = cross(o.n, o.t) * i.t.w;
                o.open = half2(SkySeen(o.wp, float3(0, 0, 0)), SunReaches(o.wp, float3(0, 0, 0)));                      // a person is small: once a corner is plenty
                return o;
            }
            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 a = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, i.uv), f = SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, i.uv);
                a.rgb = Dyed(Dyed(a.rgb, _KeyA, _DyeA), _KeyB, _DyeB);
                float2 s = f.rg * 2.0 - 1.0; half metal = step(f.b, 0.497), rough = clamp(f.b * 2.0 - 1.0 + metal, 0.06, 1.0);
                float3 n = normalize(normalize(i.t) * s.x + normalize(i.b) * s.y + normalize(i.n) * sqrt(max(1.0 - dot(s, s), 0.05)));
                float3 cam = Eye(), v = i.wp - cam; v /= max(length(v), 1e-3);
                half3 light = lerp(_AmbLow.rgb, _AmbHigh.rgb, 0.5 + 0.5 * n.y) * lerp(0.6, 1.0, i.open.x) * lerp(0.45, 1.0, f.a);
                half sun = saturate(dot(n, _SunDir.xyz)); light += _SunCol.rgb * (sun * i.open.y) + float3(1.0, 0.43, 0.15) * 0.42 * _Night.x * exp(-i.wp.y * 0.12);
                float3 r = reflect(v, n); half3 mirror = lerp(_AmbLow.rgb * 0.4, SkyBase(r), smoothstep(-0.1, 0.3, r.y)) * lerp(0.4, 1.0, i.open.x) * f.a;
                half edge = 1.0 - saturate(-dot(v, n)); edge *= edge * edge;
                half3 c = a.rgb * light * (1.0 - 0.75 * metal) + Shine(v, n, rough, i.open.y, mirror) + a.rgb * mirror * metal * (1.35 - rough) * 1.6;
                c += (a.rgb * 0.7 + 0.09) * max(_AmbHigh.rgb, float3(0.26, 0.31, 0.44)) * (edge * 0.85 * f.a);          // never less than this, or they sink into the night                                                 // the sky behind catches cloth at its edge, and they stand out from the wall
                c = lerp(c, a.rgb * lerp(1.1, 3.2, saturate(_Night.x)), 1.0 - a.a);
                return float4(Tone(Fogged(c, i.wp, cam) + Dither(i.pos.xy)), 1.0);
            }
            ENDHLSL
        }
    }
}
