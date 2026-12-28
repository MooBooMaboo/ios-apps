using UnityEngine;

namespace Duskline
{
    /// Materials and accent colours. Every material starts from Resources/Shaders; if a tuned copy exists in
    /// Resources/Materials (Duskline > Set up makes them) that one is used, so you can tweak looks in the Inspector.
    public static class Looks
    {
        public static readonly Vector4 Left = new Vector4(1f, 0.24f, 0.50f, 0), Right = new Vector4(0.20f, 1f, 0.68f, 0), Gold = new Vector4(1f, 0.68f, 0.22f, 0);
        public static Vector4 Accent(int hand) => hand == 0 ? Left : Right;

        public static Material Make(string name)
        {
            Material kept = Resources.Load<Material>("Materials/" + name);
            if (kept != null) return new Material(kept);
            Shader s = Resources.Load<Shader>("Shaders/" + name);
            if (s == null) Debug.LogError("Duskline: shader " + name + " is missing from Resources/Shaders");
            return new Material(s) { enableInstancing = true };
        }

        /// Unity throws away textures that only shaders point to (Main clears out unused assets once the city stands), so these are held on to here.
        static readonly Texture2DArray[] _surfaces = new Texture2DArray[3];

        /// The tiling materials every wall, roof and street is covered with. One set for the whole game.
        public static void Surfaces()
        {
            int n = 0;
            foreach (string s in new[] { "Look", "Form", "Weave" })
            {
                Texture2DArray t = _surfaces[n++] = Resources.Load<Texture2DArray>("Textures/" + (s == "Look" ? "surface_look" : s == "Form" ? "surface_form_orm" : "weave_orm"));
                if (t == null) Debug.LogError("Duskline: the surface textures were not imported as texture arrays. Run Duskline > Set up again.");
                else Shader.SetGlobalTexture("_Surface" + s, t);
            }
        }

        public static Material Sky()
        {
            Material m = Make("Sky"); m.SetTexture("_CloudMap", Resources.Load<Texture2D>("Textures/cloud_orm"));
            return m;
        }

        public static GameObject Put(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            Quiet(r);
            return go;
        }

        /// None of the engine's own lighting is used.
        public static void Quiet(Renderer r)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        public static void Always(Mesh m) { m.bounds = new Bounds(Vector3.zero, Vector3.one * 20000f); }
    }
}
