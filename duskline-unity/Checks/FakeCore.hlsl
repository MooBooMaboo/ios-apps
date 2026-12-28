// Stand-in for URP's Core.hlsl, just enough to compile and draw the game's shaders without Unity.
#define TEXTURE2D(t) Texture2D t
#define SAMPLER(s) SamplerState s
#define TEXTURE2D_ARRAY(t) Texture2DArray t
#define SAMPLE_TEXTURE2D_ARRAY(t, s, uv, i) t.Sample(s, float3(uv, i))
#define SAMPLE_TEXTURE2D_ARRAY_LOD(t, s, uv, i, l) t.SampleLevel(s, float3(uv, i), l)
#define SAMPLE_TEXTURE2D(t, s, uv) t.Sample(s, uv)
#define SAMPLE_TEXTURE2D_LOD(t, s, uv, l) t.SampleLevel(s, uv, l)
#define CBUFFER_START(n) cbuffer n {
#define CBUFFER_END };
#define UNITY_VERTEX_INPUT_INSTANCE_ID
#define UNITY_VERTEX_OUTPUT_STEREO
#define UNITY_SETUP_INSTANCE_ID(i)
#define UNITY_TRANSFER_INSTANCE_ID(i, o)
#define UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o)
#define UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i)
#define UNITY_INSTANCING_BUFFER_START(n) cbuffer n {
#define UNITY_DEFINE_INSTANCED_PROP(t, n) t n;
#define UNITY_INSTANCING_BUFFER_END(n) };
#define UNITY_ACCESS_INSTANCED_PROP(b, n) n
float4x4 unity_ObjectToWorld;
float4x4 unity_MatrixVP;
float3 _WorldSpaceCameraPos;
float4x4 GetObjectToWorldMatrix() { return unity_ObjectToWorld; }
float3 TransformObjectToWorld(float3 p) { return mul(unity_ObjectToWorld, float4(p, 1.0)).xyz; }
float3 TransformObjectToWorldDir(float3 d) { return normalize(mul((float3x3)unity_ObjectToWorld, d)); }
float4 TransformWorldToHClip(float3 p) { return mul(unity_MatrixVP, float4(p, 1.0)); }
float4 TransformObjectToHClip(float3 p) { return TransformWorldToHClip(TransformObjectToWorld(p)); }
