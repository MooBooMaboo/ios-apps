using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// Shapes of cars and trains, built in code. Vertex alpha picks the finish; see Car.shader.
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

        static void Wheel(MeshKit k, float x, float z, float r, float w)
        {
            float s = Mathf.Sign(x);
            k.Disc(V(x + s * 0.004f, r + 0.02f, z), V(s, 0, 0), r * 1.17f, Black, 18);                      // the arch, a dark mouth in the wing
            k.Rod(V(x - s * w, r, z), V(x + s * 0.012f, r, z), r, r, Black, 18, false);
            k.Disc(V(x + s * 0.012f, r, z), V(s, 0, 0), r, Black, 18);
            k.Rod(V(x + s * 0.010f, r, z), V(x + s * 0.024f, r, z), r * 0.66f, r * 0.60f, Alloy, 14, false);
            k.Disc(V(x + s * 0.016f, r, z), V(s, 0, 0), r * 0.62f, C(0.10f, 0.10f, 0.12f, 0.75f), 14);
            for (int q = 0; q < 5; q++)
            {
                float a = q * G.Tau / 5f; var d = V(0, Mathf.Cos(a), Mathf.Sin(a)); var e = V(0, -d.z, d.y);
                Vector3 m = V(x + s * 0.022f, r, z);
                k.Quad(m - e * (r * 0.10f), m + e * (r * 0.10f), m + d * (r * 0.60f) + e * (r * 0.07f), m + d * (r * 0.60f) - e * (r * 0.07f), Alloy, V(s, 0, 0));
            }
        }

        static void Mirror(MeshKit k, float x, float y, float z)
        {
            for (int s = -1; s <= 1; s += 2) k.Box(V(0.20f, 0.13f, 0.09f), V(s * (x + 0.09f), y, z), Paint, 0.03f).Box(V(0.15f, 0.09f, 0.012f), V(s * (x + 0.09f), y, z + 0.05f), Glass);
        }

        /// Windows with pillars between them, set into a cabin of slanted sides.
        static void SideGlass(MeshKit k, float w0, float w1, float y0, float y1, float[] zLow, float[] zHigh)
        {
            for (int s = -1; s <= 1; s += 2)
                for (int q = 0; q + 1 < zLow.Length; q += 2)
                    k.Quad(V(s * w0, y0, zLow[q]), V(s * w0, y0, zLow[q + 1]), V(s * w1, y1, zHigh[q + 1]), V(s * w1, y1, zHigh[q]), Glass, G.Norm(V(s, 0.32f, 0)));
        }

        public static Mesh Car(Movers.Kind kind)
        {
            var k = new MeshKit();
            switch (kind)
            {
                case Movers.Kind.Truck:
                    k.Span(V(-1.0f, 0.62f, -3.36f), V(1.0f, 1.35f, -1.62f), Paint, 0.09f);
                    Hull(k, new[] { new Rib(-3.30f, 1.30f, 2.02f, 0.99f, 2.04f), new Rib(-3.05f, 1.30f, 2.18f, 1.0f, 2.22f), new Rib(-1.80f, 1.30f, 2.20f, 1.0f, 2.25f), new Rib(-1.62f, 1.30f, 2.12f, 0.98f, 2.16f) }, Paint, Paint, 0.10f, 0.12f);
                    k.Quad(V(-0.88f, 1.38f, -3.318f), V(0.88f, 1.38f, -3.318f), V(0.80f, 1.98f, -3.318f), V(-0.80f, 1.98f, -3.318f), Glass, G.Norm(V(0, 0.15f, -1)));
                    SideGlass(k, 1.006f, 0.985f, 1.42f, 1.95f, new[] { -3.0f, -2.1f }, new[] { -2.9f, -2.1f });
                    k.Span(V(-1.10f, 0.72f, -1.48f), V(1.10f, 3.04f, 3.44f), C(0.62f, 0.60f, 0.58f, 0.75f), 0.05f);
                    for (int q = 1; q < 6; q++) for (int s = -1; s <= 1; s += 2) k.Box(V(0.02f, 2.2f, 0.05f), V(s * 1.105f, 1.88f, -1.48f + q * 0.82f), C(0.48f, 0.47f, 0.46f, 0.75f));
                    k.Box(V(2.0f, 2.1f, 0.02f), V(0, 1.84f, 3.45f), C(0.50f, 0.49f, 0.48f, 0.75f));
                    k.Span(V(-0.96f, 0.42f, -3.30f), V(0.96f, 0.72f, 3.30f), Trim).Box(V(2.04f, 0.26f, 0.16f), V(0, 0.52f, -3.36f), Trim, 0.04f).Box(V(1.9f, 0.16f, 0.10f), V(0, 0.50f, 3.42f), Trim);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        k.Box(V(0.36f, 0.20f, 0.03f), V(s * 0.76f, 0.88f, -3.37f), Head, 0.01f).Box(V(0.22f, 0.12f, 0.03f), V(s * 0.90f, 0.66f, 3.45f), Tail);
                        foreach (float z in new[] { -2.45f, 1.55f, 2.45f }) Wheel(k, s * 1.03f, z, 0.45f, 0.30f);
                    }
                    k.Box(V(0.9f, 0.24f, 0.02f), V(0, 0.95f, -3.37f), Black); Mirror(k, 1.0f, 1.55f, -3.0f);
                    break;
                case Movers.Kind.Bus:
                    k.Span(V(-1.25f, 0.42f, -5.68f), V(1.25f, 3.10f, 5.68f), Paint, 0.14f);
                    k.Span(V(-1.0f, 3.05f, -3.0f), V(1.0f, 3.24f, 1.4f), C(0.55f, 0.55f, 0.56f, 0.75f), 0.06f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        for (int q = 0; q < 8; q++) if (s < 0 || (q != 0 && q != 4)) k.Quad(V(s * 1.256f, 1.42f, -5.30f + q * 1.32f), V(s * 1.256f, 1.42f, -4.08f + q * 1.32f), V(s * 1.256f, 2.62f, -4.08f + q * 1.32f), V(s * 1.256f, 2.62f, -5.30f + q * 1.32f), Glass, V(s, 0, 0));
                            else k.Quad(V(s * 1.256f, 0.56f, -5.30f + q * 1.32f), V(s * 1.256f, 0.56f, -4.08f + q * 1.32f), V(s * 1.256f, 2.62f, -4.08f + q * 1.32f), V(s * 1.256f, 2.62f, -5.30f + q * 1.32f), Glass, V(s, 0, 0));
                        k.Box(V(0.012f, 0.10f, 11.0f), V(s * 1.255f, 1.22f, 0), C(0.85f, 0.42f, 0.10f, 0.75f)).Box(V(0.02f, 0.25f, 11.2f), V(s * 1.245f, 0.52f, 0), Trim);
                        foreach (float z in new[] { -3.75f, 3.1f }) Wheel(k, s * 1.255f, z, 0.48f, 0.30f);
                        k.Box(V(0.30f, 0.16f, 0.03f), V(s * 0.98f, 0.78f, -5.69f), Head, 0.01f).Box(V(0.16f, 0.36f, 0.03f), V(s * 1.05f, 1.0f, 5.69f), Tail);
                    }
                    k.Quad(V(-1.10f, 1.10f, -5.692f), V(1.10f, 1.10f, -5.692f), V(1.10f, 2.55f, -5.692f), V(-1.10f, 2.55f, -5.692f), Glass, V(0, 0, -1));
                    k.Quad(V(-0.95f, 1.55f, 5.692f), V(0.95f, 1.55f, 5.692f), V(0.95f, 2.5f, 5.692f), V(-0.95f, 2.5f, 5.692f), Glass, V(0, 0, 1));
                    k.Box(V(1.7f, 0.26f, 0.02f), V(0, 2.80f, -5.69f), C(1.0f, 0.55f, 0.12f, 0.25f)).Box(V(2.44f, 0.24f, 0.10f), V(0, 0.52f, -5.68f), Trim, 0.03f).Box(V(2.44f, 0.24f, 0.10f), V(0, 0.52f, 5.68f), Trim, 0.03f);
                    Mirror(k, 1.25f, 2.1f, -5.5f);
                    break;
                default:
                    bool wagon = kind == Movers.Kind.Wagon;
                    if (wagon)
                    {
                        Hull(k, new[] { new Rib(-2.36f, 0.36f, 0.78f, 0.80f, 0.80f), new Rib(-2.24f, 0.29f, 0.90f, 0.91f, 0.94f), new Rib(-1.75f, 0.27f, 0.98f, 0.96f, 1.03f), new Rib(-0.95f, 0.27f, 1.03f, 0.965f, 1.08f), new Rib(0.8f, 0.27f, 1.04f, 0.965f, 1.08f), new Rib(1.9f, 0.27f, 1.04f, 0.955f, 1.08f), new Rib(2.26f, 0.30f, 1.03f, 0.92f, 1.06f), new Rib(2.36f, 0.38f, 0.95f, 0.84f, 0.98f) }, Paint, Paint, 0.085f, 0.12f);
                        Hull(k, new[] { new Rib(-1.02f, 1.00f, 1.05f, 0.84f, 1.08f), new Rib(-0.30f, 1.00f, 1.60f, 0.83f, 1.64f), new Rib(0.10f, 1.00f, 1.66f, 0.82f, 1.71f), new Rib(1.6f, 1.00f, 1.66f, 0.82f, 1.71f), new Rib(2.05f, 1.00f, 1.60f, 0.80f, 1.64f), new Rib(2.26f, 1.00f, 1.10f, 0.80f, 1.12f) }, Paint, Paint, 0.16f, 0.10f);
                        k.Quad(V(-0.74f, 1.10f, -0.985f), V(0.74f, 1.10f, -0.985f), V(0.64f, 1.58f, -0.375f), V(-0.64f, 1.58f, -0.375f), Glass, G.Norm(V(0, 0.75f, -0.62f)));
                        k.Quad(V(-0.70f, 1.12f, 2.262f), V(0.70f, 1.12f, 2.262f), V(0.62f, 1.56f, 2.092f), V(-0.62f, 1.56f, 2.092f), Glass, G.Norm(V(0, 0.38f, 1f)));
                        SideGlass(k, 0.850f, 0.758f, 1.09f, 1.55f, new[] { -0.72f, 0.28f, 0.36f, 1.22f, 1.30f, 1.98f }, new[] { -0.22f, 0.28f, 0.36f, 1.22f, 1.30f, 1.86f });
                        for (int s = -1; s <= 1; s += 2) k.Box(V(0.04f, 0.04f, 1.9f), V(s * 0.62f, 1.73f, 0.85f), Trim);
                    }
                    else
                    {
                        Hull(k, new[] { new Rib(-2.30f, 0.34f, 0.66f, 0.76f, 0.68f), new Rib(-2.18f, 0.26f, 0.75f, 0.86f, 0.79f), new Rib(-1.75f, 0.24f, 0.82f, 0.905f, 0.88f), new Rib(-0.95f, 0.24f, 0.88f, 0.915f, 0.95f), new Rib(0.6f, 0.24f, 0.90f, 0.915f, 0.96f), new Rib(1.6f, 0.24f, 0.91f, 0.905f, 0.97f), new Rib(2.16f, 0.27f, 0.88f, 0.87f, 0.93f), new Rib(2.30f, 0.36f, 0.78f, 0.78f, 0.82f) }, Paint, Paint, 0.095f, 0.14f);
                        Hull(k, new[] { new Rib(-0.92f, 0.86f, 0.90f, 0.77f, 0.94f), new Rib(-0.12f, 0.86f, 1.31f, 0.76f, 1.36f), new Rib(0.25f, 0.86f, 1.36f, 0.75f, 1.42f), new Rib(0.85f, 0.86f, 1.34f, 0.75f, 1.40f), new Rib(1.25f, 0.86f, 1.24f, 0.75f, 1.30f), new Rib(1.80f, 0.86f, 0.92f, 0.76f, 0.97f) }, Paint, Paint, 0.18f, 0.10f);
                        k.Quad(V(-0.68f, 0.95f, -0.86f), V(0.68f, 0.95f, -0.86f), V(0.57f, 1.31f, -0.175f), V(-0.57f, 1.31f, -0.175f), Glass, G.Norm(V(0, 0.88f, -0.46f)));
                        k.Quad(V(-0.64f, 0.99f, 1.755f), V(0.64f, 0.99f, 1.755f), V(0.55f, 1.275f, 1.265f), V(-0.55f, 1.275f, 1.265f), Glass, G.Norm(V(0, 0.86f, 0.50f)));
                        SideGlass(k, 0.776f, 0.688f, 0.95f, 1.285f, new[] { -0.62f, 0.32f, 0.40f, 1.36f }, new[] { -0.08f, 0.32f, 0.40f, 1.02f });
                    }
                    float hw = wagon ? 0.955f : 0.905f, r = wagon ? 0.36f : 0.33f, f = wagon ? 0.06f : 0f, y = wagon ? 0.76f : 0.62f;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Wheel(k, s * hw, -1.45f, r, 0.24f); Wheel(k, s * hw, 1.45f, r, 0.24f);
                        k.Box(V(0.40f, 0.10f, 0.10f), V(s * 0.60f, y, -2.245f - f), Head, 0.03f).Box(V(0.42f, 0.09f, 0.08f), V(s * 0.58f, y + 0.12f, 2.255f + f), Tail, 0.02f);
                        k.Box(V(0.008f, 0.02f, 0.16f), V(s * (hw + 0.012f), y + 0.15f, 0.16f), Trim).Box(V(0.008f, 0.02f, 0.16f), V(s * (hw + 0.012f), y + 0.15f, 1.10f), Trim);
                        foreach (float z in new[] { -0.78f, 0.36f, 1.28f }) k.Box(V(0.006f, y - 0.32f, 0.010f), V(s * (hw + 0.006f), y - 0.10f, z), Black);
                        k.Box(V(0.04f, 0.09f, 2.3f), V(s * (hw - 0.03f), 0.27f, 0), Trim);
                    }
                    k.Box(V(1.0f, 0.16f, 0.06f), V(0, y - 0.13f, -2.31f - f), Black, 0.02f).Box(V(1.5f, 0.10f, 0.08f), V(0, 0.40f, -2.28f - f), Trim, 0.02f).Box(V(1.5f, 0.12f, 0.08f), V(0, 0.42f, 2.28f + f), Trim, 0.02f);
                    k.Box(V(0.50f, 0.11f, 0.012f), V(0, y - 0.02f, 2.312f + f), C(0.75f, 0.72f, 0.66f, 0.75f)).Box(V(0.50f, 0.11f, 0.012f), V(0, 0.40f, -2.322f - f), C(0.75f, 0.72f, 0.66f, 0.75f));
                    Mirror(k, wagon ? 0.90f : 0.84f, wagon ? 1.12f : 0.96f, wagon ? -0.62f : -0.55f);
                    if (kind == Movers.Kind.Cab) k.Box(V(0.52f, 0.17f, 0.20f), V(0, 1.50f, 0.40f), C(1.0f, 0.80f, 0.42f, 0.25f), 0.03f);
                    break;
            }
            return k.Done(kind.ToString());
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
        public static Mesh TrainCar()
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
            var k = new MeshKit(); const float F = Movers.Rail.FLOOR, W = Movers.Rail.DOOR_W; Color steel = C(0.42f, 0.43f, 0.47f, 1f);
            foreach (var q in new[] { new Vector4(0, W, F, F + 0.85f), new Vector4(0, W, F + 1.85f, 15.66f), new Vector4(0, 0.13f, F + 0.85f, F + 1.85f), new Vector4(W - 0.13f, W, F + 0.85f, F + 1.85f) }) k.Span(V(-0.02f, q.z, q.x), V(0.02f, q.w, q.y), steel);
            k.Box(V(0.035f, 0.98f, W - 0.28f), V(0, F + 1.35f, W * 0.5f), Glass);
            return k.Done("Train door");
        }
    }
}
