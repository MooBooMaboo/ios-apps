// Stand-ins for the parts of UnityEngine the drawing code uses. Nothing is drawn here: Frame.Dump writes what
// would be drawn, and picture.py renders it with the game's own shaders.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace UnityEngine
{
    public struct Color32 { public byte r, g, b, a; public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; } }
    public struct Rect { public float x, y, width, height; public Rect(float x, float y, float w, float h) { this.x = x; this.y = y; width = w; height = h; } }
    public struct Bounds { public Vector3 center, size; public Bounds(Vector3 c, Vector3 s) { center = c; size = s; }
        public Vector3 extents => size * 0.5f; public Vector3 min => center - size * 0.5f; public Vector3 max => center + size * 0.5f;
        public void Encapsulate(Bounds b) { Vector3 a = min, c = max, e = b.min, f = b.max, lo = new Vector3(Mathf.Min(a.x, e.x), Mathf.Min(a.y, e.y), Mathf.Min(a.z, e.z)), hi = new Vector3(Mathf.Max(c.x, f.x), Mathf.Max(c.y, f.y), Mathf.Max(c.z, f.z)); center = (lo + hi) * 0.5f; size = hi - lo; }
        public void Expand(float a) { size += Vector3.one * a; }
        public float SqrDistance(Vector3 p) { Vector3 d = p - center; float x = Mathf.Max(0f, Mathf.Abs(d.x) - size.x * 0.5f), y = Mathf.Max(0f, Mathf.Abs(d.y) - size.y * 0.5f), z = Mathf.Max(0f, Mathf.Abs(d.z) - size.z * 0.5f); return x * x + y * y + z * z; } }

    public struct Matrix4x4
    {
        public float m00, m01, m02, m03, m10, m11, m12, m13, m20, m21, m22, m23, m30, m31, m32, m33;
        public static Matrix4x4 identity => TRS(Vector3.zero, Quaternion.identity, Vector3.one);
        public static Matrix4x4 TRS(Vector3 p, Quaternion q, Vector3 s)
        {
            Vector3 x = q * Vector3.right * s.x, y = q * Vector3.up * s.y, z = q * Vector3.forward * s.z;
            return new Matrix4x4 { m00 = x.x, m10 = x.y, m20 = x.z, m01 = y.x, m11 = y.y, m21 = y.z, m02 = z.x, m12 = z.y, m22 = z.z, m03 = p.x, m13 = p.y, m23 = p.z, m33 = 1 };
        }
        public static Matrix4x4 Translate(Vector3 p) => TRS(p, Quaternion.identity, Vector3.one);
        public static Matrix4x4 operator *(Matrix4x4 a, Matrix4x4 b)
        {
            var A = a.Row(); var B = b.Row(); var o = new float[16];
            for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) for (int k = 0; k < 4; k++) o[r * 4 + c] += A[r * 4 + k] * B[k * 4 + c];
            return Of(o);
        }
        public float[] Row() => new[] { m00, m01, m02, m03, m10, m11, m12, m13, m20, m21, m22, m23, m30, m31, m32, m33 };
        static Matrix4x4 Of(float[] o) => new Matrix4x4 { m00 = o[0], m01 = o[1], m02 = o[2], m03 = o[3], m10 = o[4], m11 = o[5], m12 = o[6], m13 = o[7], m20 = o[8], m21 = o[9], m22 = o[10], m23 = o[11], m30 = o[12], m31 = o[13], m32 = o[14], m33 = o[15] };
        public Vector3 MultiplyPoint3x4(Vector3 v) => new Vector3(m00 * v.x + m01 * v.y + m02 * v.z + m03, m10 * v.x + m11 * v.y + m12 * v.z + m13, m20 * v.x + m21 * v.y + m22 * v.z + m23);
        public Vector3 MultiplyVector(Vector3 v) => new Vector3(m00 * v.x + m01 * v.y + m02 * v.z, m10 * v.x + m11 * v.y + m12 * v.z, m20 * v.x + m21 * v.y + m22 * v.z);
        public Matrix4x4 inverse
        {
            get
            {
                if (!System.Numerics.Matrix4x4.Invert(new System.Numerics.Matrix4x4(m00, m01, m02, m03, m10, m11, m12, m13, m20, m21, m22, m23, m30, m31, m32, m33), out var i)) return identity;
                return Of(new[] { i.M11, i.M12, i.M13, i.M14, i.M21, i.M22, i.M23, i.M24, i.M31, i.M32, i.M33, i.M34, i.M41, i.M42, i.M43, i.M44 });
            }
        }
    }

    public class Object
    {
        public string name = ""; static int _ids; readonly int _id = ++_ids; public bool gone;
        public int GetInstanceID() => _id;
        public static void Destroy(Object o) { if (o is GameObject g) { g.SetActive(false); g.gone = true; } }
        public static void DestroyImmediate(Object o) => Destroy(o);
        public static T Instantiate<T>(T o) where T : Object => (T)(o as Mesh).Copy();
        public static void DontDestroyOnLoad(Object o) { }
        public static bool operator ==(Object a, Object b) => ReferenceEquals(a, b) || (a is null && b.gone) || (b is null && a.gone);
        public static bool operator !=(Object a, Object b) => !(a == b);
        public static implicit operator bool(Object o) => o != null;
        public override bool Equals(object o) => ReferenceEquals(this, o);
        public override int GetHashCode() => _id;
    }

    public class Component : Object
    {
        public GameObject gameObject; public Transform transform => gameObject.transform;
        public T GetComponent<T>() where T : Component => gameObject.GetComponent<T>();
        public T[] GetComponentsInChildren<T>(bool off = false) where T : Component => gameObject.parts.OfType<T>().Concat(transform.kids.SelectMany(k => k.GetComponentsInChildren<T>(off))).ToArray();
    }
    public class Behaviour : Component { public bool enabled = true; }
    public class MonoBehaviour : Behaviour { }

    public sealed class GameObject : Object
    {
        public static readonly List<GameObject> All = new List<GameObject>();
        public readonly Transform transform; public readonly List<Component> parts = new List<Component>(); bool _on = true;
        public int layer; public string tag = "";
        public GameObject(string name = "New Game Object") { this.name = name; transform = new Transform { gameObject = this }; parts.Add(transform); All.Add(this); }
        public T AddComponent<T>() where T : Component, new() { var c = new T { gameObject = this }; parts.Add(c); return c; }
        public T GetComponent<T>() where T : Component => parts.OfType<T>().FirstOrDefault();
        public void SetActive(bool on) => _on = on;
        public bool activeSelf => _on;
        public bool activeInHierarchy => _on && (transform.parent is null || transform.parent.gameObject.activeInHierarchy);
    }

    public class Transform : Component
    {
        Transform _parent; public Vector3 localPosition; public Quaternion localRotation = Quaternion.identity; public Vector3 localScale = Vector3.one;
        public readonly List<Transform> kids = new List<Transform>();
        public Transform parent { get => _parent; set => SetParent(value, true); }
        public int childCount => kids.Count;
        public Transform GetChild(int i) => kids[i];
        public void SetParent(Transform p, bool stay = true)
        {
            Vector3 at = position; Quaternion q = rotation;
            _parent?.kids.Remove(this); _parent = p; p?.kids.Add(this);
            if (stay) SetPositionAndRotation(at, q);
        }
        public Matrix4x4 localToWorldMatrix { get { var m = Matrix4x4.TRS(localPosition, localRotation, localScale); return _parent is null ? m : _parent.localToWorldMatrix * m; } }
        public Matrix4x4 worldToLocalMatrix => localToWorldMatrix.inverse;
        public Vector3 position { get => _parent is null ? localPosition : _parent.localToWorldMatrix.MultiplyPoint3x4(localPosition); set => localPosition = _parent is null ? value : _parent.worldToLocalMatrix.MultiplyPoint3x4(value); }
        public Quaternion rotation { get => _parent is null ? localRotation : _parent.rotation * localRotation; set => localRotation = _parent is null ? value : Quaternion.Inverse(_parent.rotation) * value; }
        public void SetPositionAndRotation(Vector3 p, Quaternion q) { position = p; rotation = q; }
        public void SetLocalPositionAndRotation(Vector3 p, Quaternion q) { localPosition = p; localRotation = q; }
        public Vector3 TransformPoint(Vector3 p) => localToWorldMatrix.MultiplyPoint3x4(p);
        public Vector3 forward => rotation * Vector3.forward;
    }

    public class MeshFilter : Component { public Mesh sharedMesh; public Mesh mesh { get => sharedMesh; set => sharedMesh = value; } }
    public enum MotionVectorGenerationMode { Camera, Object, ForceNoMotion }
    public class Renderer : Component
    {
        public Material sharedMaterial; public Material material { get => sharedMaterial; set => sharedMaterial = value; } public bool enabled = true, receiveShadows, allowOcclusionWhenDynamic;
        public Rendering.ShadowCastingMode shadowCastingMode; public Rendering.LightProbeUsage lightProbeUsage; public Rendering.ReflectionProbeUsage reflectionProbeUsage; public MotionVectorGenerationMode motionVectorGenerationMode;
        public MaterialPropertyBlock block; public void SetPropertyBlock(MaterialPropertyBlock b) { block = b; }
    }
    public class MeshRenderer : Renderer { }
    public enum SkinQuality { Auto = 0, Bone1 = 1, Bone2 = 2, Bone4 = 4 }
    public class SkinnedMeshRenderer : Renderer { public Mesh sharedMesh; public Transform[] bones; public Transform rootBone; public Bounds localBounds; public bool updateWhenOffscreen; public SkinQuality quality; public bool skinnedMotionVectors; }
    public struct BoneWeight { public int boneIndex0, boneIndex1, boneIndex2, boneIndex3; public float weight0, weight1, weight2, weight3; }

    public class Mesh : Object
    {
        public Vector3[] v = Array.Empty<Vector3>(), n; public Vector4[] t, c; public Vector4[][] uvs = new Vector4[4][]; public int[] tri = Array.Empty<int>(); public int version = 1;
        public Rendering.IndexFormat indexFormat; public Bounds bounds; public BoneWeight[] boneWeights; public Matrix4x4[] bindposes;
        public int vertexCount => v.Length; public Vector3[] vertices => v; public int[] triangles => tri; public bool isReadable => true;
        public Object Copy() { var m = (Mesh)MemberwiseClone(); var u = new Vector4[4][]; uvs.CopyTo(u, 0); m.uvs = u; return m; }
        static Vector4 V2(Vector2 q) => new Vector4(q.x, q.y, 0, 0);
        public void SetVertices(List<Vector3> a) { v = a.ToArray(); version++; }
        public void SetVertices(Vector3[] a) { v = (Vector3[])a.Clone(); version++; }
        public void SetNormals(List<Vector3> a) { n = a.ToArray(); version++; }
        public void SetNormals(Vector3[] a) { n = (Vector3[])a.Clone(); version++; }
        public void SetTangents(List<Vector4> a) { t = a.ToArray(); version++; }
        public void SetTangents(Vector4[] a) { t = (Vector4[])a.Clone(); version++; }
        public void GetUVs(int k, List<Vector2> a) { a.Clear(); a.AddRange(uvs[k].Select(q => new Vector2(q.x, q.y))); }
        public void GetColors(List<Color> a) { a.Clear(); a.AddRange(c.Select(q => new Color(q.x, q.y, q.z, q.w))); }
        public void SetColors(List<Color> a) { c = a.Select(q => (Vector4)q).ToArray(); version++; }
        public void SetColors(Color[] a) { c = a.Select(q => (Vector4)q).ToArray(); version++; }
        public void SetColors(Color32[] a) { c = a.Select(q => new Vector4(q.r / 255f, q.g / 255f, q.b / 255f, q.a / 255f)).ToArray(); version++; }
        public void SetUVs(int k, List<Vector2> a) { uvs[k] = a.Select(V2).ToArray(); version++; }
        public void SetUVs(int k, Vector2[] a) { uvs[k] = a.Select(V2).ToArray(); version++; }
        public void SetUVs(int k, List<Vector4> a) { uvs[k] = a.ToArray(); version++; }
        public void SetUVs(int k, Vector4[] a) { uvs[k] = (Vector4[])a.Clone(); version++; }
        public void SetTriangles(List<int> a, int sub) { tri = a.ToArray(); version++; }
        public void SetTriangles(int[] a, int sub) { tri = (int[])a.Clone(); version++; }
        public void SetTriangles(int[] a, int sub, bool bounds) => SetTriangles(a, sub);
        public void SetTriangles(List<int> a, int sub, bool bounds) => SetTriangles(a, sub);
        public void Clear() { v = Array.Empty<Vector3>(); n = null; t = c = null; tri = Array.Empty<int>(); for (int k = 0; k < 4; k++) uvs[k] = null; version++; }
        public void Clear(bool keep) => Clear();
        public void RecalculateBounds() { if (v == null || v.Length == 0) return; Vector3 lo = v[0], hi = v[0]; foreach (Vector3 q in v) { lo = new Vector3(Mathf.Min(lo.x, q.x), Mathf.Min(lo.y, q.y), Mathf.Min(lo.z, q.z)); hi = new Vector3(Mathf.Max(hi.x, q.x), Mathf.Max(hi.y, q.y), Mathf.Max(hi.z, q.z)); } bounds = new Bounds((lo + hi) * 0.5f, hi - lo); }
        public void MarkDynamic() { }
        public void UploadMeshData(bool noLongerReadable) { }
    }

    public class Shader : Object
    {
        public static readonly Dictionary<string, object> Globals = new Dictionary<string, object>();
        static readonly List<string> _ids = new List<string>();
        public static string NameOf(int id) => _ids[id];
        public static int PropertyToID(string s) { int k = _ids.IndexOf(s); if (k < 0) { k = _ids.Count; _ids.Add(s); } return k; }
        public static void SetGlobalVector(string s, Vector4 v) => Globals[s] = v;
        public static void SetGlobalVector(int s, Vector4 v) => Globals[NameOf(s)] = v;
        public static void SetGlobalFloat(string s, float v) => Globals[s] = v;
        public static void SetGlobalFloat(int s, float v) => Globals[NameOf(s)] = v;
        public static void SetGlobalTexture(string s, Texture v) => Globals[s] = v;
    }

    public class Props
    {
        public readonly Dictionary<string, object> set = new Dictionary<string, object>();
        public void SetFloat(string s, float v) => set[s] = v;
        public void SetFloat(int s, float v) => set[Shader.NameOf(s)] = v;
        public void SetVector(string s, Vector4 v) => set[s] = v;
        public void SetVector(int s, Vector4 v) => set[Shader.NameOf(s)] = v;
        public void SetTexture(string s, Texture v) => set[s] = v;
        public void SetTexture(int s, Texture v) => set[Shader.NameOf(s)] = v;
    }
    public class MaterialPropertyBlock : Props
    {
        public void Clear() => set.Clear();
        public void SetVectorArray(int s, List<Vector4> v) => set[Shader.NameOf(s)] = v.ToArray();
        public void SetVectorArray(int s, Vector4[] v) => set[Shader.NameOf(s)] = (Vector4[])v.Clone();
    }
    public class Material : Object
    {
        public Shader shader; public bool enableInstancing; public int renderQueue = -1; public readonly Props p = new Props();
        public Material(Shader s) { shader = s; name = s?.name; }
        public Material(Material m) { shader = m.shader; name = m.name; foreach (var k in m.p.set) p.set[k.Key] = k.Value; }
        public void SetFloat(string s, float v) => p.SetFloat(s, v);
        public void SetFloat(int s, float v) => p.SetFloat(s, v);
        public void SetVector(string s, Vector4 v) => p.SetVector(s, v);
        public void SetVector(int s, Vector4 v) => p.SetVector(s, v);
        public void SetTexture(string s, Texture v) => p.SetTexture(s, v);
    }

    public enum TextureFormat { RGBA32, RHalf, RGHalf, RGBAHalf, R8, RGB24, Alpha8 }
    public enum TextureWrapMode { Repeat, Clamp }
    public enum FilterMode { Point, Bilinear, Trilinear }
    public class Texture : Object { public int width, height, anisoLevel; public TextureWrapMode wrapMode; public FilterMode filterMode; public string file; public byte[] data; public string format = "file"; public int version = 1; public bool linear, mips; }
    public class Texture2D : Texture
    {
        public Texture2D(int w, int h, TextureFormat f, bool mips, bool linear) { width = w; height = h; format = f.ToString(); this.linear = linear; this.mips = mips; }
        internal Texture2D(string path) { file = path; name = Path.GetFileNameWithoutExtension(path); }
        public void SetPixelData<T>(T[] a, int mip) where T : struct { int n = Buffer.ByteLength(a); data = new byte[n]; Buffer.BlockCopy(a, 0, data, 0, n); }
        public void SetPixels32(Color32[] a) { data = new byte[a.Length * 4]; for (int k = 0; k < a.Length; k++) { data[k * 4] = a[k].r; data[k * 4 + 1] = a[k].g; data[k * 4 + 2] = a[k].b; data[k * 4 + 3] = a[k].a; } }
        public void Apply(bool mips, bool drop) { version++; }
        public void Apply() { version++; }
    }

    public class Texture2DArray : Texture { internal Texture2DArray(string path) { file = path; name = Path.GetFileNameWithoutExtension(path); } }
    public class TextAsset : Object { public byte[] bytes; public string text => Encoding.UTF8.GetString(bytes); }
    public class AudioClip : Object { public float length = 1f; public string file; public int samples = 48000, frequency = 48000; }
    public static class AudioSettings { public static double dspTime; }
    public class AudioSource : Behaviour
    {
        public AudioClip clip; public float volume = 1, pitch = 1, spatialBlend, minDistance, maxDistance, dopplerLevel, spread, panStereo, time; public bool loop, playOnAwake, isPlaying, mute, bypassReverbZones; public int priority; public AudioRolloffMode rolloffMode;
        public static readonly List<string> Log = new List<string>(); public int timeSamples; public double from; public void PlayScheduled(double t) { from = t; Play(); }
        public void Play() { isPlaying = true; if (clip != null) Log.Add(clip.name); }
        public void PlayDelayed(float d) => Play();
        public void Stop() { isPlaying = false; }
        public void PlayOneShot(AudioClip c, float v = 1f) { if (c != null) Log.Add(c.name); }
    }
    public enum AudioRolloffMode { Logarithmic, Linear, Custom }
    public class AudioListener : Behaviour { public static float volume = 1f; public static bool pause; }

    public static class Resources
    {
        public static string Root = "";
        static readonly Dictionary<string, Object> _had = new Dictionary<string, Object>();
        public static T Load<T>(string path) where T : Object
        {
            string key = typeof(T).Name + path;
            if (!_had.TryGetValue(key, out Object o)) _had[key] = o = Find<T>(path);
            return (T)o;
        }
        static Object Find<T>(string path)
        {
            string p = Path.Combine(Root, path);
            if (typeof(T) == typeof(Shader)) return File.Exists(p + ".shader") ? new Shader { name = Path.GetFileName(path) } : null;
            if (typeof(T) == typeof(TextAsset)) foreach (string e in new[] { ".bytes", ".txt", ".json" }) if (File.Exists(p + e)) return new TextAsset { name = Path.GetFileName(path), bytes = File.ReadAllBytes(p + e) };
            if (typeof(T) == typeof(Texture2D)) foreach (string e in new[] { ".png", ".jpg" }) if (File.Exists(p + e)) return new Texture2D(p + e);
            if (typeof(T) == typeof(Texture2DArray)) foreach (string e in new[] { ".png", ".jpg" }) if (File.Exists(p + e)) return new Texture2DArray(p + e);
            if (typeof(T) == typeof(AudioClip)) foreach (string e in new[] { ".wav", ".ogg" }) if (File.Exists(p + e)) return new AudioClip { name = Path.GetFileName(path), file = p + e };
            return null;
        }
    }

    public struct RenderParams { public Material material; public MaterialPropertyBlock matProps; public Bounds worldBounds; public Rendering.ShadowCastingMode shadowCastingMode; public bool receiveShadows; public RenderParams(Material m) { this = default; material = m; } }
    public static class Graphics
    {
        public static readonly List<(Mesh, Material, MaterialPropertyBlock, Matrix4x4[], Vector4[])> Sent = new List<(Mesh, Material, MaterialPropertyBlock, Matrix4x4[], Vector4[])>();
        public static void RenderMeshInstanced(in RenderParams rp, Mesh m, int sub, Matrix4x4[] at, int count = -1, int start = 0) => RenderMeshInstanced(rp, m, sub, at.ToList(), count, start);
        public static void RenderMeshInstanced(in RenderParams rp, Mesh m, int sub, List<Matrix4x4> at, int count = -1, int start = 0)
        {
            Vector4[] tint = rp.matProps != null && rp.matProps.set.TryGetValue("_Tint", out object o) ? (Vector4[])o : null;
            Sent.Add((m, rp.material, rp.matProps, at.Skip(start).Take(count < 0 ? at.Count : count).ToArray(), tint));
        }
    }

    public enum CameraClearFlags { Skybox, SolidColor }
    public enum StereoTargetEyeMask { None, Left, Right, Both }
    public class Camera : Behaviour { public float nearClipPlane = 0.3f, farClipPlane = 1000f, fieldOfView = 60f; public Color backgroundColor; public CameraClearFlags clearFlags; public bool allowHDR, allowMSAA, useOcclusionCulling, stereoEnabled; public StereoTargetEyeMask stereoTargetEye; }
    public static class RenderSettings { public static Material skybox; public static bool fog; public static Rendering.AmbientMode ambientMode; public static Color ambientLight; }
    public static class Time { public static float deltaTime = 1f / 72f, unscaledDeltaTime = 1f / 72f, time; }
    public static class Debug { public static void Log(object o) => Console.WriteLine(o); public static void LogWarning(object o) => Console.WriteLine("WARNING " + o); public static void LogError(object o) => Console.WriteLine("ERROR " + o); }
    public static class PlayerPrefs
    { public static bool HasKey(string k) => true;
        static readonly Dictionary<string, object> _d = new Dictionary<string, object>();
        public static string GetString(string k, string d = "") => _d.TryGetValue(k, out object v) ? (string)v : d;
        public static void SetString(string k, string v) => _d[k] = v;
        public static float GetFloat(string k, float d = 0) => _d.TryGetValue(k, out object v) ? (float)v : d;
        public static void SetFloat(string k, float v) => _d[k] = v;
        public static int GetInt(string k, int d = 0) => _d.TryGetValue(k, out object v) ? (int)v : d;
        public static void SetInt(string k, int v) => _d[k] = v;
        public static void Save() { }
        public static void DeleteAll() => _d.Clear();
    }
}

namespace UnityEngine.Rendering
{
    public enum IndexFormat { UInt16, UInt32 }
    public enum ShadowCastingMode { Off, On }
    public enum LightProbeUsage { Off }
    public enum ReflectionProbeUsage { Off }
    public enum AmbientMode { Skybox, Trilight, Flat = 3 }
}

namespace DusklineChecks
{
    using UnityEngine;

    /// Writes one frame: which mesh, where, with which shader and settings.
    public static class Frame
    {
        static readonly HashSet<string> _written = new HashSet<string>();
        static string F(float f) => f.ToString("R", CultureInfo.InvariantCulture);
        static string Arr(float[] a) => "[" + string.Join(",", a.Select(F)) + "]";
        static string Dir;

        static string Tex(Texture t)
        {
            if (t.file != null) return "{\"file\":\"" + t.file + "\"" + (t is Texture2DArray ? ",\"array\":1" : "") + "}";
            string f = $"t{t.GetInstanceID()}_{t.version}.bin";
            if (_written.Add(Dir + f)) File.WriteAllBytes(Path.Combine(Dir, f), t.data);
            return $"{{\"bin\":\"{f}\",\"w\":{t.width},\"h\":{t.height},\"format\":\"{t.format}\",\"clamp\":{(t.wrapMode == TextureWrapMode.Clamp ? 1 : 0)},\"mips\":{(t.mips ? 1 : 0)},\"linear\":{(t.linear ? 1 : 0)},\"point\":{(t.filterMode == FilterMode.Point ? 1 : 0)}}}";
        }
        static string Val(object o) => o switch
        {
            float f => F(f), Vector4 v => Arr(new[] { v.x, v.y, v.z, v.w }), Texture t => Tex(t), Vector4[] _ => "null", _ => "null"
        };
        static string Set(IEnumerable<KeyValuePair<string, object>> d) => "{" + string.Join(",", d.Where(k => !(k.Value is Vector4[]) && k.Value != null).Select(k => $"\"{k.Key}\":{Val(k.Value)}")) + "}";

        static string MeshFile(Mesh m, Vector3[] v, Vector3[] n, Vector4[] t, string tag)
        {
            string f = $"m{m.GetInstanceID()}_{m.version}{tag}.bin";
            if (!_written.Add(Dir + f)) return f;
            using var w = new BinaryWriter(File.Create(Path.Combine(Dir, f)));
            void Put3(string id, Vector3[] a) { if (a == null || a.Length != v.Length) return; w.Write(id[0]); w.Write(3); foreach (Vector3 q in a) { w.Write(q.x); w.Write(q.y); w.Write(q.z); } }
            void Put4(string id, Vector4[] a) { if (a == null || a.Length != v.Length) return; w.Write(id[0]); w.Write(4); foreach (Vector4 q in a) { w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w); } }
            w.Write(v.Length); w.Write(m.tri.Length); foreach (int q in m.tri) w.Write(q);
            Put3("p", v); Put3("n", n); Put4("t", t); Put4("c", m.c); for (int k = 0; k < 4; k++) Put4(k.ToString(), m.uvs[k]);
            return f;
        }

        public static void Dump(string file, Camera cam)
        {
            Dir = Path.GetDirectoryName(Path.GetFullPath(file)); Directory.CreateDirectory(Dir);
            var s = new StringBuilder("{\"globals\":" + Set(Shader.Globals));
            Transform ct = cam.transform; Vector3 cp = ct.position; Quaternion cq = ct.rotation;
            s.Append($",\"cam\":{{\"pos\":{Arr(new[] { cp.x, cp.y, cp.z })},\"rot\":{Arr(new[] { cq.x, cq.y, cq.z, cq.w })},\"fov\":{F(cam.fieldOfView)},\"near\":{F(cam.nearClipPlane)},\"far\":{F(cam.farClipPlane)}}}");
            s.Append(",\"sky\":" + (RenderSettings.skybox == null ? "null" : $"{{\"shader\":\"{RenderSettings.skybox.shader.name}\",\"props\":{Set(RenderSettings.skybox.p.set)}}}") + ",\"draws\":[");
            bool first = true;
            void Draw(string name, Mesh m, Material mat, Props over, string meshFile, List<Matrix4x4> at, Vector4[] tint)
            {
                if (mat == null || mat.shader == null || m.tri.Length == 0) return;
                var p = new Dictionary<string, object>(mat.p.set); if (over != null) foreach (var k in over.set) p[k.Key] = k.Value;
                if (!first) s.Append(","); first = false;
                s.Append($"\n{{\"name\":\"{name}\",\"mesh\":\"{meshFile}\",\"shader\":\"{mat.shader.name}\",\"queue\":{mat.renderQueue},\"props\":{Set(p)},\"at\":[{string.Join(",", at.Select(q => Arr(q.Row())))}]");
                if (tint != null) s.Append($",\"tint\":[{string.Join(",", tint.Take(at.Count).Select(q => Val(q)))}]");
                s.Append("}");
            }
            foreach (GameObject g in GameObject.All)
            {
                if (g.gone || !g.activeInHierarchy) continue;
                var mr = g.GetComponent<MeshRenderer>(); var mf = g.GetComponent<MeshFilter>();
                if (mr != null && mr.enabled && mf != null && mf.sharedMesh != null)
                    Draw(g.name, mf.sharedMesh, mr.sharedMaterial, mr.block, MeshFile(mf.sharedMesh, mf.sharedMesh.v, mf.sharedMesh.n, mf.sharedMesh.t, ""), new List<Matrix4x4> { g.transform.localToWorldMatrix }, null);
                var sk = g.GetComponent<SkinnedMeshRenderer>();
                if (sk != null && sk.enabled && sk.sharedMesh != null)
                {
                    Mesh m = sk.sharedMesh; var pose = new Matrix4x4[sk.bones.Length];
                    for (int k = 0; k < pose.Length; k++) pose[k] = sk.bones[k].localToWorldMatrix * m.bindposes[k];
                    var v = new Vector3[m.v.Length]; var n = new Vector3[v.Length]; var t = m.t == null ? null : new Vector4[v.Length];
                    for (int k = 0; k < v.Length; k++)
                    {
                        BoneWeight b = m.boneWeights[k]; Vector3 pv = Vector3.zero, pn = Vector3.zero, pt = Vector3.zero; Vector3 t3 = t == null ? Vector3.zero : new Vector3(m.t[k].x, m.t[k].y, m.t[k].z);
                        void Add(int i, float w) { if (w <= 0) return; pv += pose[i].MultiplyPoint3x4(m.v[k]) * w; pn += pose[i].MultiplyVector(m.n[k]) * w; pt += pose[i].MultiplyVector(t3) * w; }
                        Add(b.boneIndex0, b.weight0); Add(b.boneIndex1, b.weight1); Add(b.boneIndex2, b.weight2); Add(b.boneIndex3, b.weight3);
                        v[k] = pv; n[k] = pn.normalized; if (t != null) { pt = pt.normalized; t[k] = new Vector4(pt.x, pt.y, pt.z, m.t[k].w); }
                    }
                    Draw(g.name, m, sk.sharedMaterial, sk.block, MeshFile(m, v, n, t, "_" + Path.GetFileNameWithoutExtension(file)), new List<Matrix4x4> { Matrix4x4.identity }, null);
                }
            }
            foreach (var q in Graphics.Sent) Draw("instanced " + q.Item1.name, q.Item1, q.Item2, null, MeshFile(q.Item1, q.Item1.v, q.Item1.n, q.Item1.t, ""), q.Item4.ToList(), q.Item5);
            s.Append("]}");
            File.WriteAllText(file, s.ToString());
        }
    }
}
