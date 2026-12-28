Shader "Duskline/Suit"
{
    // Suit, gloves and helmet: baked detail under the same light as the city. Vertex colour r picks the accent.
    Properties
    {
        _AlbedoTex ("Albedo, a = lit parts", 2D) = "grey" {}
        _OrmTex ("Occlusion, roughness, metal, a = cloth: 0 pebbled, 0.25 lens, 0.5 ribbed, 1 none", 2D) = "white" {}
        _NormalTex ("Normal (plain RGB, not a Unity normal map)", 2D) = "grey" {}
        _Left ("Left accent", Vector) = (1.0, 0.24, 0.50, 0)
        _Right ("Right accent", Vector) = (0.20, 1.0, 0.68, 0)
        _Glow ("Glow", Float) = 1
        _Gauge ("Line tension, winch only", Float) = -1
        _Cut ("Hide above this height (first person)", Float) = 100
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
            TEXTURE2D(_OrmTex); SAMPLER(sampler_OrmTex);
            TEXTURE2D(_NormalTex); SAMPLER(sampler_NormalTex);
            TEXTURE2D_ARRAY(_SurfaceWeave); SAMPLER(sampler_SurfaceWeave);      // cloths and lens foil, from Tools/build_weave.py: slope x, slope y, height
            #define BOLT 0.0360     // metres of cloth in one tile
            CBUFFER_START(UnityPerMaterial)
            float4 _Left, _Right;
            float _Glow, _Gauge, _Cut;
            CBUFFER_END
            float _Sunlit;       // 1 = the sun reaches you
            float _Street;       // 1 = down among the lamps
            float _Indoors;      // 1 = in the apartment
            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 t : TANGENT; float4 col : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 wp : TEXCOORD1; float3 n : TEXCOORD2; float3 t : TEXCOORD3; float3 b : TEXCOORD4; float side : TEXCOORD5; float2 knit : TEXCOORD6; UNITY_VERTEX_OUTPUT_STEREO };

            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(w); o.wp = Game(w);
                o.n = Game(TransformObjectToWorldDir(i.n)); o.t = Game(TransformObjectToWorldDir(i.t.xyz));
                o.b = cross(o.n, o.t) * i.t.w;
                o.uv = i.uv; o.side = i.col.r;
                o.knit = i.uv / (max(i.col.g, 0.01) * 8.0 * BOLT);         // col.g = how much of the texture a metre takes, / 8
                return o;
            }

            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float4 a = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, i.uv);
                float4 orm = SAMPLE_TEXTURE2D(_OrmTex, sampler_OrmTex, i.uv);
                float2 t = SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, i.uv).rg * 2.0 - 1.0;
                // The knit is tiled over the baked paint, so it stays sharp with your hand in front of your face.
                // Which page, how deep, how dark its gaps are, how much it shines: the red drinks light, the lens and the blue throw it back.
                float4 kind = orm.a < 0.125 ? float4(0.0, 1.10, 0.34, 0.60) : orm.a < 0.375 ? float4(2.0, 0.50, 0.45, 1.30) : float4(1.0, 0.90, 0.30, 2.00);
                float cloth = saturate((0.9 - orm.a) * 4.0);
                float3 knit = SAMPLE_TEXTURE2D_ARRAY(_SurfaceWeave, sampler_SurfaceWeave, i.knit, kind.x).rgb;
                t -= (knit.xy * 2.0 - 1.0) * (cloth * kind.y);
                a.rgb *= lerp(1.0, lerp(knit.z * 1.38, 1.0, kind.z), cloth);
                float gloss = lerp(1.0, kind.w * knit.z, cloth);
                float3 n = normalize(normalize(i.t) * t.x + normalize(i.b) * t.y + normalize(i.n) * sqrt(max(1.0 - dot(t, t), 0.02)));
                float3 v = normalize(Eye() - i.wp);
                float dusky = min(_Night.x, 1.0);
                float ao = orm.r, rough = orm.g, metal = orm.b;
                float nv = max(dot(n, v), 0.03);
                float3 f0 = lerp(float3(0.045, 0.045, 0.045), a.rgb, metal);
                f0 *= gloss;
                float3 fres = f0 + (max(1.0 - rough, f0) - f0) * pow(1.0 - nv, 5.0) * gloss;

                float3 amb = lerp(_AmbLow.rgb * 1.6, _AmbHigh.rgb * 1.35, 0.5 + 0.5 * n.y) * lerp(0.55, 1.0, dusky);
                amb += _WarmCol.rgb * 1.3 * max(dot(n.xz, _SunFlat.xy) * 0.85 + 0.15, 0.0) + float3(1.0, 0.52, 0.22) * _Street * _Night.x * (0.35 - 0.25 * n.y);
                amb = lerp(amb, float3(1.0, 0.70, 0.44) * (0.42 + 0.22 * n.y) + _AmbHigh.rgb * 0.25, _Indoors);
                float3 col = a.rgb * (1.0 - metal) * amb * ao;
                float3 r = reflect(-v, n);
                float3 env = lerp(SkyBase(float3(r.x, abs(r.y), r.z)) * lerp(1.25, 0.25, _Indoors) + _AmbHigh.rgb * 0.12, amb * 0.42, saturate(rough * 1.25));
                env *= lerp(0.35, 1.0, smoothstep(lerp(-0.5, -0.25, cloth), lerp(0.25, 0.75, cloth), r.y));      // cloth picks up the open sky, less of the skyline
                col += env * fres * ao;

                // Sun, and a soft key from over your shoulder so nothing goes flat.
                float al = rough * rough;
                for (int k = 0; k < 2; k++)
                {
                    float3 l = k == 0 ? _SunDir.xyz : normalize(float3(-0.45, 0.80, 0.50));
                    float3 c = k == 0 ? _SunCol.rgb * 1.7 * _Sunlit : lerp(_AmbHigh.rgb * lerp(0.55, 1.35, dusky), float3(1.0, 0.66, 0.38) * 0.5, _Indoors);
                    float3 h = normalize(l + v);
                    float nl = max(dot(n, l), 0.0), nh = max(dot(n, h), 0.0), d = nh * nh * (al * al - 1.0) + 1.0;
                    float spec = al * al / (d * d) * 0.25 / max(lerp(nl * nv, 1.0, al * 0.5), 0.05);
                    col += c * nl * (a.rgb * (1.0 - metal) + f0 * min(spec, 12.0)) * lerp(ao, 1.0, 0.35);
                }
                float3 accent = lerp(_Left.rgb, _Right.rgb, i.side), lamp = accent * _Glow;
                if (_Gauge >= 0.0) lamp = lerp(lamp, float3(1.0, 0.75, 0.35) * 2.0, smoothstep(0.55, 1.0, _Gauge));
                col = lerp(col, lamp + 0.25 * _Glow * dot(accent, float3(0.33, 0.33, 0.33)), a.a);
                return float4(Tone(col), 1.0);
            }
            ENDHLSL
        }
    }
}
