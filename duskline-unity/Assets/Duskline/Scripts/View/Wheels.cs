using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Duskline
{
    /// Shapes of cars (loaded) and trains (built in code). Vertex alpha picks the finish; see Car.shader.
    public static class Wheels
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Color C(float r, float g, float b, float a) => new Color(r, g, b, a);
        static readonly Color Paint = C(1, 1, 1, 1), Black = C(0.028f, 0.026f, 0.032f, 0.75f), Trim = C(0.060f, 0.056f, 0.066f, 0.75f), Glass = C(0.045f, 0.050f, 0.070f, 0.5f), Alloy = C(0.36f, 0.36f, 0.40f, 0.5f), Head = C(1.0f, 0.86f, 0.62f, 0.25f), Tail = C(0.95f, 0.05f, 0.04f, 0.25f), Amber = C(0.95f, 0.42f, 0.05f, 0.25f);

        /// One rib of a body: where along the car, sill height, shoulder height, half width, height of the middle.
        struct Rib { public float z, lo, hi, w, mid; public Rib(float z, float lo, float hi, float w, float mid) { this.z = z; this.lo = lo; this.hi = hi; this.w = w; this.mid = mid; } }

        /// Skin stretched over ribs, smooth all the way round. The top may be a different finish.
        static void Hull(MeshKit k, Rib[] ribs, Color side, Color top, float tuck, float round)
        {
            const int N = 9;
            var ring = new Vector3[ribs.Length, N];
            for (int r = 0; r < ribs.Length; r++)
            {
                Rib b = ribs[r]; float h = b.hi - b.lo;
                float[] xs = { b.w * 0.90f, b.w * 0.985f, b.w, b.w * (1f - tuck * 0.35f), b.w * (1f - tuck) }, ys = { b.lo, b.lo + h * 0.18f, b.lo + h * 0.55f, b.lo + h * (1f - round), b.hi };
                for (int q = 0; q < 5; q++) ring[r, q] = V(xs[q], ys[q], b.z);
                ring[r, 5] = V(b.w * (1f - tuck) * 0.55f, Mathf.Lerp(b.hi, b.mid, 0.75f), b.z);
                ring[r, 6] = V(0, b.mid, b.z);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                int k0 = k.v.Count; const int W = 7;
                for (int r = 0; r < ribs.Length; r++)
                    for (int q = 0; q < W; q++)
                    {
                        Vector3 along = ring[Mathf.Min(r + 1, ribs.Length - 1), q] - ring[Mathf.Max(r - 1, 0), q], up = ring[r, Mathf.Min(q + 1, W - 1)] - ring[r, Mathf.Max(q - 1, 0)];
                        Vector3 n = G.Norm(G.Cross(up, along)); if (n.x < 0f && q < 5) n = n * -1f; if (q >= 5 && n.y < 0f) n = n * -1f;
                        Vector3 p = ring[r, q]; p.x *= s; n.x *= s;
                        k.Vert(p, n, q >= 4 ? top : side);
                    }
                for (int r = 0; r + 1 < ribs.Length; r++)
                    for (int q = 0; q + 1 < W; q++) { int a = k0 + r * W + q; k.Tri(a, a + 1, a + W + 1); k.Tri(a, a + W + 1, a + W); }
                foreach (int r in new[] { 0, ribs.Length - 1 })                        // close the ends
                {
                    var f = V(0, 0, r == 0 ? -1 : 1); int c0 = k.Vert(V(0, ribs[r].lo, ribs[r].z), f, side), first = k.v.Count;
                    for (int q = 0; q < W; q++) { Vector3 p = ring[r, q]; p.x *= s; k.Vert(p, f, side); }
                    for (int q = 0; q + 1 < W; q++) k.Tri(c0, first + q, first + q + 1);
                }
            }
        }

        /// Shadow and lamp light on the road, one flat sheet; see Under.shader.
        public static Mesh Under(Movers.Kind kind)
        {
            Box b = Movers.Shapes[(int)kind][0]; float w = b.hi.x, l = b.hi.z; foreach (Box q in Movers.Shapes[(int)kind]) { w = Mathf.Max(w, q.hi.x); l = Mathf.Max(l, q.hi.z); }
            float x = w + 2.2f, z0 = -l - 13f, z1 = l + 3f; var m = new Mesh { name = kind + " under" }; var at = new[] { V(-x, 0.02f, z0), V(x, 0.02f, z0), V(x, 0.02f, z1), V(-x, 0.02f, z1) }; var v = new List<Vector3>(); var uv = new List<Vector2>(); var half = new List<Vector2>();
            foreach (Vector3 p in at) { v.Add(U.Pos(p)); uv.Add(new Vector2(p.x, p.z)); half.Add(new Vector2(w, l)); }
            m.SetVertices(v); m.SetUVs(0, uv); m.SetUVs(1, half); m.SetTriangles(new List<int> { 0, 1, 2, 0, 2, 3 }, 0); m.RecalculateBounds(); return m;
        }

        /// The modelled cars, made by Tools/build_cars.py: [kind, level], finest first.
        public static Mesh[,] Cars()
        {
            var all = new Mesh[5, 3]; TextAsset file = Resources.Load<TextAsset>("Models/cars");
            if (file == null) { Debug.LogError("Duskline: Resources/Models/cars.bytes is missing; run Tools/build_cars.py"); return all; }
            using (var r = new BinaryReader(new MemoryStream(file.bytes)))
            {
                r.ReadInt32(); int n = r.ReadInt32();
                for (int k = 0; k < n; k++)
                {
                    string name = System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte())); int nv = r.ReadInt32(), ni = r.ReadInt32();
                    var idx = new int[ni]; for (int q = 0; q < ni; q++) idx[q] = r.ReadUInt16();
                    Vector3 Read() { float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(); return U.Pos(new Vector3(x, y, z)); }
                    var v = new Vector3[nv]; for (int q = 0; q < nv; q++) v[q] = Read();
                    var m = new Vector3[nv]; for (int q = 0; q < nv; q++) m[q] = Read();
                    var c = new Color32[nv]; for (int q = 0; q < nv; q++) { byte a = r.ReadByte(), b = r.ReadByte(), d = r.ReadByte(); c[q] = new Color32(a, b, d, r.ReadByte()); }
                    var mesh = new Mesh { name = name }; mesh.SetVertices(v); mesh.SetNormals(m); mesh.SetColors(c); mesh.SetTriangles(idx, 0); mesh.RecalculateBounds(); mesh.UploadMeshData(true);
                    string[] part = name.Split(' ');
                    all[(int)(Movers.Kind)System.Enum.Parse(typeof(Movers.Kind), part[0]), int.Parse(part[1])] = mesh;
                }
            }
            return all;
        }

        /// Far away a car is two boxes and its lamps.
        public static Mesh CarFar(Movers.Kind kind)
        {
            var k = new MeshKit(); Box[] s = Movers.Shapes[(int)kind];
            k.Span(s[0].lo, s[0].hi, Paint);
            if (s.Length > 1) k.Span(s[1].lo, s[1].hi, kind == Movers.Kind.Truck ? C(0.62f, 0.60f, 0.58f, 0.75f) : Glass);
            float z0 = s[0].lo.z, z1 = s[s.Length - 1].hi.z > s[0].hi.z ? s[1].hi.z : s[0].hi.z, w = s[0].hi.x;
            for (int q = -1; q <= 1; q += 2) k.Box(V(0.36f, 0.16f, 0.06f), V(q * w * 0.68f, 0.70f, z0 - 0.02f), Head).Box(V(0.36f, 0.14f, 0.06f), V(q * w * 0.68f, 0.78f, z1 + 0.02f), Tail);
            return k.Done(kind + " far");
        }

        /// One hollow train car, its middle at x = 0, z = 0. Doors are separate.
        public static Mesh TrainCar(bool shut = false)
        {
            var k = new MeshKit();
            const float F = Movers.Rail.FLOOR, D = Movers.Rail.DOOR, DW = Movers.Rail.DOOR_W;
            Color steel = C(0.42f, 0.43f, 0.47f, 1f), cream = C(0.60f, 0.55f, 0.46f, 0.75f), floor = C(0.13f, 0.12f, 0.14f, 0.75f), seat = C(0.62f, 0.27f, 0.10f, 0.75f), pole = C(0.52f, 0.50f, 0.46f, 0.75f), stripe = C(0.10f, 0.36f, 0.38f, 1f), glow = C(1.0f, 0.90f, 0.74f, 0.25f);
            k.Span(V(-1.45f, 12.98f, -8.5f), V(1.45f, F - 0.02f, 8.5f), steel, 0.05f).Span(V(-1.37f, F - 0.02f, -8.38f), V(1.37f, F, 8.38f), floor);
            Hull(k, new[] { new Rib(-8.5f, 15.90f, 16.18f, 1.45f, 16.34f), new Rib(8.5f, 15.90f, 16.18f, 1.45f, 16.34f) }, steel, steel, 0.20f, 0.5f);
            k.Span(V(-1.37f, 15.90f, -8.38f), V(1.37f, 15.95f, 8.38f), cream);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(V(0.16f, 0.035f, 15.6f), V(s * 0.62f, 15.885f, 0), glow);
                float X(float d) => s * d;
                void Wall(float z0, float z1, bool window)
                {
                    float len = z1 - z0;
                    void Slab(float y0, float y1, float a, float b)
                    {
                        k.Quad(V(X(1.45f), y0, a), V(X(1.45f), y0, b), V(X(1.45f), y1, b), V(X(1.45f), y1, a), steel, V(s, 0, 0));
                        k.Quad(V(X(1.37f), y0, a), V(X(1.37f), y0, b), V(X(1.37f), y1, b), V(X(1.37f), y1, a), cream, V(-s, 0, 0));
                    }
                    if (!window) { Slab(F, 15.95f, z0, z1); return; }
                    float w0 = F + 0.92f, w1 = F + 1.92f; int panes = Mathf.Max(1, Mathf.RoundToInt(len / 1.7f)); float each = len / panes;
                    Slab(F, w0, z0, z1); Slab(w1, 15.95f, z0, z1);
                    k.Quad(V(X(1.455f), F + 0.62f, z0), V(X(1.455f), F + 0.62f, z1), V(X(1.455f), F + 0.80f, z1), V(X(1.455f), F + 0.80f, z0), stripe, V(s, 0, 0));
                    k.Quad(V(X(1.45f), w0, z0), V(X(1.45f), w0, z1), V(X(1.37f), w0, z1), V(X(1.37f), w0, z0), cream, G.Up);
                    for (int q = 0; q <= panes; q++) { float m = z0 + q * each; Slab(w0, w1, Mathf.Max(z0, m - 0.11f), Mathf.Min(z1, m + 0.11f)); }
                }
                Wall(-8.5f, -D - DW, true); Wall(-D + DW, D - DW, true); Wall(D + DW, 8.5f, true);
                foreach (float d in new[] { -D, D }) { k.Box(V(0.10f, 0.30f, DW * 2f), V(X(1.41f), 15.80f, d), steel); foreach (float e in new[] { -DW, DW }) k.Box(V(0.09f, 2.3f, 0.05f), V(X(1.41f), F + 1.15f, d + e), Trim); }
                k.Span(V(Mathf.Min(X(1.37f), X(0.93f)), F + 0.36f, -2.6f), V(Mathf.Max(X(1.37f), X(0.93f)), F + 0.46f, 2.6f), seat, 0.03f).Span(V(Mathf.Min(X(1.37f), X(1.28f)), F + 0.50f, -2.6f), V(Mathf.Max(X(1.37f), X(1.28f)), F + 0.90f, 2.6f), seat, 0.03f);
                k.Span(V(Mathf.Min(X(1.30f), X(1.05f)), F, -2.5f), V(Mathf.Max(X(1.30f), X(1.05f)), F + 0.36f, 2.5f), Trim);
                k.Rod(V(X(0.72f), F + 1.95f, -3.2f), V(X(0.72f), F + 1.95f, 3.2f), 0.018f, 0.018f, pole, 6, false);
                foreach (float z in new[] { -6.1f, 6.1f })
                {
                    k.Span(V(-1.15f, 12.62f, z - 1.4f), V(1.15f, 12.98f, z + 1.4f), Black);
                    foreach (float q in new[] { -0.95f, 0.95f }) k.Rod(V(X(0.70f), 13.22f - 0.02f, z + q), V(X(0.86f), 13.22f - 0.02f, z + q), 0.43f, 0.43f, Trim, 14);
                }
                foreach (float e in new[] { -8.5f, 8.5f })                       // end walls: door in the middle, windows either side
                {
                    float g = Mathf.Sign(e);
                    foreach (var q in new[] { new Vector4(0.0f, 1.45f, F, F + 0.92f), new Vector4(0.0f, 1.45f, F + 1.92f, 15.95f), new Vector4(0.40f, 0.52f, F + 0.92f, F + 1.92f), new Vector4(1.25f, 1.45f, F + 0.92f, F + 1.92f) })
                        for (int inside = 0; inside < 2; inside++)
                        {
                            float z = inside == 0 ? e : e - g * 0.12f;
                            k.Quad(V(X(q.x), q.z, z), V(X(q.y), q.z, z), V(X(q.y), q.w, z), V(X(q.x), q.w, z), inside == 0 ? steel : cream, V(0, 0, inside == 0 ? g : -g));
                        }
                    k.Box(V(0.26f, 0.16f, 0.04f), V(X(1.12f), F + 0.30f, e + g * 0.01f), e < 0 ? Head : Tail, 0.01f);
                }
                k.Box(V(0.40f, 0.26f, 0.05f), V(X(0.2f), 13.2f, -8.55f), Trim).Box(V(0.40f, 0.26f, 0.05f), V(X(0.2f), 13.2f, 8.55f), Trim);
            }
            foreach (float z in new[] { -D, 0f, D }) k.Rod(V(0, F, z), V(0, 15.95f, z), 0.024f, 0.024f, pole, 8, false);
            // From far off the doors are part of it.
            if (shut) for (int d = 0; d < 8; d++) { k.at = new Xform(Basis.Identity, V((d & 1) == 0 ? -1.41f : 1.41f, 0, ((d & 2) == 0 ? -D : D) - ((d & 4) == 0 ? DW : 0f))); Door(k); }
            return k.Done("Train car");
        }

        /// The panes of a train car, drawn see-through.
        public static Mesh TrainGlass()
        {
            var k = new MeshKit(); const float F = Movers.Rail.FLOOR, D = Movers.Rail.DOOR, DW = Movers.Rail.DOOR_W;
            for (int s = -1; s <= 1; s += 2)
            {
                foreach (Vector2 w in new[] { new Vector2(-8.4f, -D - DW), new Vector2(-D + DW, D - DW), new Vector2(D + DW, 8.4f) })
                    k.Quad(V(s * 1.42f, F + 0.92f, w.x), V(s * 1.42f, F + 0.92f, w.y), V(s * 1.42f, F + 1.92f, w.y), V(s * 1.42f, F + 1.92f, w.x), Color.white, V(s, 0, 0));
                foreach (float e in new[] { -8.45f, 8.45f }) k.Quad(V(-1.25f, F + 0.92f, e), V(1.25f, F + 0.92f, e), V(1.25f, F + 1.92f, e), V(-1.25f, F + 1.92f, e), Color.white, V(0, 0, Mathf.Sign(e)));
            }
            return k.Done("Train glass");
        }

        /// One leaf of a sliding door, hinge edge at z = 0, reaching to +z.
        public static Mesh TrainDoor()
        {
            var k = new MeshKit(); Door(k); return k.Done("Train door");
        }
        static void Door(MeshKit k)
        {
            const float F = Movers.Rail.FLOOR, W = Movers.Rail.DOOR_W; Color steel = C(0.42f, 0.43f, 0.47f, 1f);
            foreach (var q in new[] { new Vector4(0, W, F, F + 0.85f), new Vector4(0, W, F + 1.85f, 15.66f), new Vector4(0, 0.13f, F + 0.85f, F + 1.85f), new Vector4(W - 0.13f, W, F + 0.85f, F + 1.85f) }) k.Span(V(-0.02f, q.z, q.x), V(0.02f, q.w, q.y), steel);
            k.Box(V(0.035f, 0.98f, W - 0.28f), V(0, F + 1.35f, W * 0.5f), Glass);
        }
    }
}
