using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Duskline
{
    /// Builds meshes from simple solids, in game space. Done() hands Unity its own handedness.
    public class MeshKit
    {
        public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        public readonly List<Color> c = new List<Color>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> i = new List<int>();
        /// Everything added passes through this pose first.
        public Xform at = Xform.Identity;
        public float scale = 1f;
        /// What it is made of: a layer of the surface textures plus one (0 is bare), and how polished it is.
        public Vector2 skin;
        /// For shapes seen from far off: fewer sides, no bevels.
        public bool coarse;
        public MeshKit Of(int layer, float polish = 0f) { skin = new Vector2(layer + 1, polish); return this; }
        public MeshKit Bare(float polish = 0f) { skin = new Vector2(0, polish); return this; }

        public int Vert(Vector3 p, Vector3 normal, Color col, Vector2 t = default)
        {
            v.Add(at * (p * scale)); n.Add(at.b * normal); c.Add(col); uv.Add(t.x == 0f && t.y == 0f ? skin : t);
            return v.Count - 1;
        }

        /// Wound so that it faces along the normals of its corners.
        public void Tri(int a, int b, int d)
        {
            if (G.Dot(G.Cross(v[b] - v[a], v[d] - v[a]), n[a] + n[b] + n[d]) > 0f) { int t = b; b = d; d = t; }
            i.Add(a); i.Add(b); i.Add(d);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color col, Vector3? face = null)
        {
            Vector3 f = face ?? G.Norm(G.Cross(b - a, e - a));
            int k = Vert(a, f, col); Vert(b, f, col); Vert(d, f, col); Vert(e, f, col);
            Tri(k, k + 1, k + 2); Tri(k, k + 2, k + 3);
        }

        /// A box from corner to corner, edges optionally cut at 45 degrees so they catch light.
        public MeshKit Span(Vector3 lo, Vector3 hi, Color col, float cut = 0f)
        {
            Vector3 mid = (lo + hi) * 0.5f, h = (hi - lo) * 0.5f;
            if (coarse) cut = 0f;
            cut = Mathf.Min(cut, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.9f);
            for (int axis = 0; axis < 3; axis++)
            {
                int u = (axis + 1) % 3, w = (axis + 2) % 3;
                for (int s = -1; s <= 1; s += 2)
                {
                    var f = Vector3.zero; f[axis] = s;
                    Vector3 P(float a, float b) { var p = Vector3.zero; p[axis] = s * h[axis]; p[u] = a * (h[u] - cut); p[w] = b * (h[w] - cut); return mid + p; }
                    Quad(P(-1, -1), P(1, -1), P(1, 1), P(-1, 1), col, f);
                }
                if (cut <= 0f) continue;
                for (int s = -1; s <= 1; s += 2)
                    for (int t = -1; t <= 1; t += 2)
                    {
                        var f = Vector3.zero; f[u] = s * 0.7071f; f[w] = t * 0.7071f;
                        Vector3 P(float along, bool first)
                        {
                            var p = Vector3.zero; p[axis] = along * (h[axis] - cut);
                            p[u] = s * (first ? h[u] : h[u] - cut); p[w] = t * (first ? h[w] - cut : h[w]);
                            return mid + p;
                        }
                        Quad(P(-1, true), P(1, true), P(1, false), P(-1, false), col, f);
                    }
            }
            return this;
        }

        public MeshKit Box(Vector3 size, Vector3 mid, Color col, float cut = 0f) => Span(mid - size * 0.5f, mid + size * 0.5f, col, cut);

        /// Upright tube with a cap on top and bottom. Radii may differ.
        public MeshKit Tube(float top, float bottom, float h, Vector3 mid, Color col, int sides = 12, bool caps = true) =>
            Rod(mid - G.Up * (h * 0.5f), mid + G.Up * (h * 0.5f), bottom, top, col, sides, caps);

        public MeshKit Rod(Vector3 a, Vector3 b, float ra, float rb, Color col, int sides = 8, bool caps = true)
        {
            Vector3 d = G.Norm(b - a), x = G.Norm(G.Cross(Mathf.Abs(d.y) < 0.9f ? G.Up : G.Right, d)), y = G.Cross(d, x);
            if (coarse) { sides = Mathf.Max(3, sides / 2); caps &= ra > 0.5f; }
            float slope = (ra - rb) / Mathf.Max(G.Dist(a, b), 1e-4f);
            int k = v.Count;
            for (int s = 0; s <= sides; s++)
            {
                float t = s * G.Tau / sides; Vector3 o = x * Mathf.Cos(t) + y * Mathf.Sin(t), nn = G.Norm(o + d * slope);
                Vert(a + o * ra, nn, col); Vert(b + o * rb, nn, col);
            }
            for (int s = 0; s < sides; s++) { int q = k + s * 2; Tri(q, q + 1, q + 3); Tri(q, q + 3, q + 2); }
            if (caps) { if (ra > 1e-3f) Disc(a, d * -1f, ra, col, sides); if (rb > 1e-3f) Disc(b, d, rb, col, sides); }
            return this;
        }

        public MeshKit Disc(Vector3 mid, Vector3 face, float r, Color col, int sides = 12)
        {
            Vector3 x = G.Norm(G.Cross(Mathf.Abs(face.y) < 0.9f ? G.Up : G.Right, face)), y = G.Cross(face, x);
            int k = Vert(mid, face, col);
            for (int s = 0; s <= sides; s++) { float t = s * G.Tau / sides; Vert(mid + (x * Mathf.Cos(t) + y * Mathf.Sin(t)) * r, face, col); }
            for (int s = 1; s <= sides; s++) Tri(k, k + s, k + s + 1);
            return this;
        }

        public MeshKit Ball(Vector3 mid, Vector3 radii, Color col, int around = 12, int rings = 7)
        {
            int k = v.Count;
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s <= around; s++)
                {
                    float a = r * Mathf.PI / rings, b = s * G.Tau / around;
                    var o = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                    Vert(mid + G.Mul(o, radii), G.Norm(new Vector3(o.x / radii.x, o.y / radii.y, o.z / radii.z)), col);
                }
            int w = around + 1;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < around; s++)
                {
                    int q = k + r * w + s;
                    if (r > 0) Tri(q, q + 1, q + w + 1);
                    if (r < rings - 1) Tri(q, q + w + 1, q + w);
                }
            return this;
        }

        public Mesh Done(string name, bool always = false)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            var pv = new List<Vector3>(v.Count); var pn = new List<Vector3>(v.Count);
            for (int k = 0; k < v.Count; k++) { pv.Add(U.Pos(v[k])); pn.Add(U.Pos(n[k])); }
            m.SetVertices(pv); m.SetNormals(pn); m.SetColors(c); m.SetUVs(0, uv);
            m.SetTriangles(i, 0);
            if (always) Looks.Always(m); else m.RecalculateBounds();
            return m;
        }
    }
}
