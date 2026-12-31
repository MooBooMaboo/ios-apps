using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Duskline
{
    /// Loads a model packed by Tools/pack_models.py: bones, and meshes with everything the suit shader needs.
    public class Pack
    {
        public class Bone { public string name; public int parent; public Vector3 at; public Quaternion turn; public Transform t; }
        public readonly List<Bone> bones = new List<Bone>();
        public readonly Dictionary<string, int> bone = new Dictionary<string, int>();
        public readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        readonly HashSet<string> _skinned = new HashSet<string>();

        static string Word(BinaryReader r) => System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte()));
        static Vector3 V3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        /// What the hero wears. Files in Resources/OtherSuit win over the ones in Resources, so another suit is one folder:
        /// put it there to wear it, delete it to get the game's own suit back.
        static T Worn<T>(string path) where T : Object { T t = Resources.Load<T>("OtherSuit/" + path); return t != null ? t : Resources.Load<T>(path); }

        /// Plain painted shapes, by name: what Tools/build_cars.py and build_web.py write.
        public static Dictionary<string, Mesh> Shapes(string path)
        {
            if (_shapes.TryGetValue(path, out Dictionary<string, Mesh> all) && Alive(all)) return all;
            _shapes[path] = all = new Dictionary<string, Mesh>(); TextAsset file = Resources.Load<TextAsset>("Models/" + path);
            if (file == null) { Debug.LogError("Duskline: Resources/Models/" + path + ".bytes is missing; run its script in Tools"); return all; }
            using (var r = new BinaryReader(new MemoryStream(file.bytes)))
            {
                r.ReadInt32(); int n = r.ReadInt32();
                for (int k = 0; k < n; k++)
                {
                    string name = Word(r); int nv = r.ReadInt32(), ni = r.ReadInt32();
                    var idx = new int[ni]; for (int q = 0; q < ni; q++) idx[q] = r.ReadUInt16();
                    var v = new Vector3[nv]; for (int q = 0; q < nv; q++) v[q] = U.Pos(V3(r));
                    var m = new Vector3[nv]; for (int q = 0; q < nv; q++) m[q] = U.Pos(V3(r));
                    var c = new Color32[nv]; for (int q = 0; q < nv; q++) c[q] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
                    var mesh = all[name] = new Mesh { name = name }; mesh.SetVertices(v); mesh.SetNormals(m); mesh.SetColors(c); mesh.SetTriangles(idx, 0); mesh.RecalculateBounds(); mesh.UploadMeshData(true);
                }
            }
            return all;
        }

        // Read once: friends wear the same meshes.
        static readonly Dictionary<string, Dictionary<string, Mesh>> _shapes = new Dictionary<string, Dictionary<string, Mesh>>(); static readonly Dictionary<string, Pack> _read = new Dictionary<string, Pack>();
        static bool Alive(Dictionary<string, Mesh> all) { foreach (Mesh m in all.Values) return m != null; return false; }

        public Pack(string path)
        {
            if (_read.TryGetValue(path, out Pack had) && Alive(had.meshes))
            {
                foreach (Bone b in had.bones) { bone[b.name] = bones.Count; bones.Add(new Bone { name = b.name, parent = b.parent, at = b.at, turn = b.turn }); }
                foreach (KeyValuePair<string, Mesh> m in had.meshes) meshes[m.Key] = m.Value;
                _skinned.UnionWith(had._skinned);
                return;
            }
            _read[path] = this;
            TextAsset file = Worn<TextAsset>("Models/" + path);
            if (file == null) { Debug.LogError("Duskline: model " + path + " is missing from Resources/Models"); return; }
            using (var r = new BinaryReader(new MemoryStream(file.bytes)))
            {
                r.ReadInt32();
                int nb = r.ReadInt32();
                for (int k = 0; k < nb; k++)
                {
                    var b = new Bone { name = Word(r), parent = r.ReadInt32(), at = V3(r), turn = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) };
                    bone[b.name] = k; bones.Add(b);
                }
                int nm = r.ReadInt32();
                for (int k = 0; k < nm; k++) Read(r);
            }
        }

        /// How much of the texture one metre of this mesh takes: the shader lays the knit at its true size with it.
        static float Density(Vector3[] v, Vector2[] uv, int[] idx)
        {
            double cloth = 0, paint = 0;
            for (int k = 0; k < idx.Length; k += 3)
            {
                int a = idx[k], b = idx[k + 1], c = idx[k + 2]; Vector2 p = uv[b] - uv[a], q = uv[c] - uv[a];
                cloth += Vector3.Cross(v[b] - v[a], v[c] - v[a]).magnitude; paint += Mathf.Abs(p.x * q.y - p.y * q.x);
            }
            return cloth > 0 ? Mathf.Sqrt((float)(paint / cloth)) : 1f;
        }

        void Read(BinaryReader r)
        {
            string name = Word(r); int nv = r.ReadInt32(), ni = r.ReadInt32(); bool skin = r.ReadInt32() != 0;
            var idx = new int[ni]; for (int k = 0; k < ni; k++) idx[k] = r.ReadInt32();
            var v = new Vector3[nv]; for (int k = 0; k < nv; k++) v[k] = U.Pos(V3(r));
            var n = new Vector3[nv]; for (int k = 0; k < nv; k++) n[k] = U.Pos(V3(r));
            var t = new Vector4[nv]; for (int k = 0; k < nv; k++) { Vector3 q = U.Pos(V3(r)); t[k] = new Vector4(q.x, q.y, q.z, r.ReadSingle()); }
            var uv = new Vector2[nv]; for (int k = 0; k < nv; k++) uv[k] = new Vector2(r.ReadSingle(), r.ReadSingle());
            float dense = Density(v, uv, idx) / 8f;
            var c = new Color[nv]; for (int k = 0; k < nv; k++) c[k] = new Color(r.ReadSingle(), dense, 0, 1);
            var m = new Mesh { name = name, indexFormat = nv > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetTangents(t); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(idx, 0);
            if (skin)
            {
                byte[] j = r.ReadBytes(nv * 4); var w = new BoneWeight[nv];
                for (int k = 0; k < nv; k++) w[k] = new BoneWeight { boneIndex0 = j[k * 4], boneIndex1 = j[k * 4 + 1], boneIndex2 = j[k * 4 + 2], boneIndex3 = j[k * 4 + 3], weight0 = r.ReadSingle(), weight1 = r.ReadSingle(), weight2 = r.ReadSingle(), weight3 = r.ReadSingle() };
                m.boneWeights = w;
                var bind = new Matrix4x4[bones.Count]; var pose = new Matrix4x4[bones.Count];
                for (int k = 0; k < bones.Count; k++)
                {
                    Matrix4x4 l = Matrix4x4.TRS(U.Pos(bones[k].at), U.Rot(bones[k].turn), Vector3.one);
                    pose[k] = bones[k].parent < 0 ? l : pose[bones[k].parent] * l;
                    bind[k] = pose[k].inverse;
                }
                m.bindposes = bind;
                _skinned.Add(name);
            }
            m.RecalculateBounds();
            meshes[name] = m;
        }

        /// Puts the skeleton under a parent, once.
        public void Rig(Transform root)
        {
            foreach (Bone b in bones)
            {
                b.t = new GameObject(b.name).transform;
                b.t.SetParent(b.parent < 0 ? root : bones[b.parent].t, false);
                b.t.localPosition = U.Pos(b.at); b.t.localRotation = U.Rot(b.turn);
            }
        }

        public Renderer Put(string mesh, Transform parent, Material mat)
        {
            Mesh m = meshes[mesh];
            if (!_skinned.Contains(mesh)) return Looks.Put(mesh, parent, m, mat).GetComponent<MeshRenderer>();
            var go = new GameObject(mesh); go.transform.SetParent(parent, false);
            var s = go.AddComponent<SkinnedMeshRenderer>();
            var t = new Transform[bones.Count]; for (int k = 0; k < t.Length; k++) t[k] = bones[k].t;
            s.sharedMesh = m; s.bones = t; s.rootBone = parent; s.sharedMaterial = mat;
            s.localBounds = new Bounds(Vector3.zero, Vector3.one * 6f);              // always near the camera: never worth culling
            s.quality = SkinQuality.Bone4; s.skinnedMotionVectors = false;
            Looks.Quiet(s);
            return s;
        }

        public static Material Suit(string set)
        {
            Material m = Looks.Make("Suit");
            m.SetTexture("_AlbedoTex", Worn<Texture2D>("Textures/" + set + "_albedo"));
            m.SetTexture("_OrmTex", Worn<Texture2D>("Textures/" + set + "_orm"));
            m.SetTexture("_NormalTex", Worn<Texture2D>("Textures/" + set + "_normal"));
            m.SetVector("_Left", Looks.Left); m.SetVector("_Right", Looks.Right);
            return m;
        }
    }
}
