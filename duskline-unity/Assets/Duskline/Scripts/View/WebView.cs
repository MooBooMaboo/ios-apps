using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// Webs left behind: one still strip each, from wall to wall round every corner, with a splat at both ends.
    public class WebView
    {
        readonly Transform _root; readonly Strands _webs; readonly Material _line, _splat; readonly Mesh _web;
        readonly Dictionary<Strand, GameObject> _made = new Dictionary<Strand, GameObject>(); readonly List<Strand> _gone = new List<Strand>();
        int _seen;

        public WebView(Transform root, Strands webs)
        {
            _root = root; _webs = webs;
            _line = Looks.Make("Line"); _line.SetVector("_Accent", Looks.Accent(0)); _line.SetFloat("_Load", 0.12f);       // lengths are in metres already
            _splat = Looks.Make("Prop"); Pack.Shapes("web").TryGetValue("Web", out _web);
        }

        public void Update()
        {
            if (_seen == _webs.version) return;
            _seen = _webs.version; _gone.Clear();
            foreach (Strand s in _made.Keys) if (!_webs.all.Contains(s)) _gone.Add(s);
            foreach (Strand s in _gone) { Object.Destroy(_made[s].GetComponent<MeshFilter>().sharedMesh); Object.Destroy(_made[s]); _made.Remove(s); }
            foreach (Strand s in _webs.all) if (!_made.ContainsKey(s)) _made[s] = Make(s);
        }

        GameObject Make(Strand s)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>(); float at = 0f;
            for (int k = 1; k < s.at.Length; k++)
            {
                Vector3 a = s.at[k - 1], b = s.at[k], t = U.Pos(G.Norm(b - a)); float l = G.Dist(a, b); int cut = Mathf.Clamp(Mathf.CeilToInt(l / 4f), 1, 40);      // the shader sizes it by distance at every cut
                for (int q = 0; q <= cut; q++)
                {
                    float f = (float)q / cut; int i = v.Count;
                    if (q > 0) { idx.Add(i - 2); idx.Add(i - 1); idx.Add(i); idx.Add(i - 1); idx.Add(i + 1); idx.Add(i); }
                    for (int side = -1; side < 2; side += 2) { v.Add(U.Pos(Vector3.Lerp(a, b, f))); n.Add(t); uv.Add(new Vector2(side, at + f * l)); }
                }
                at += l;
            }
            var m = new Mesh { name = "Web left behind" }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(idx, 0); m.RecalculateBounds(); Bounds r = m.bounds; r.Expand(0.5f); m.bounds = r;
            GameObject go = Looks.Put("Web left behind", _root, m, _line);
            for (int e = 0; e < 2; e++)
            {
                Vector3 face = e == 0 ? s.n0 : s.n1, p = (e == 0 ? s.at[0] : s.at[s.at.Length - 1]) - face * T.PAD; Transform w = Looks.Put("Splat", go.transform, _web, _splat).transform;
                w.localPosition = U.Pos(p); w.localRotation = U.Rot(LineView.Face(face) * G.Around(G.Up, s.id * 2.4f + e)); w.localScale = Vector3.one * 1.3f;
            }
            return go;
        }
    }
}
