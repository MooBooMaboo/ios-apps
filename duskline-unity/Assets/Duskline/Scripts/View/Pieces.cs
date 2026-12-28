using UnityEngine;

namespace Duskline
{
    /// The models behind City.Fitting: one detailed, one for far away (null: not worth drawing there).
    /// Local axes: x along the wall, y up, z out of it. Vertex alpha 0.9 takes the fitting's own colour, below 0.5 glows.
    public static class Pieces
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);
        static readonly Color Iron = C(0.085f, 0.070f, 0.090f), Zinc = C(0.42f, 0.41f, 0.45f), Pale = C(0.55f, 0.52f, 0.54f), Dark = C(0.045f, 0.040f, 0.055f), Own = C(1, 1, 1, 0.9f), Warm = C(1.0f, 0.62f, 0.30f, 0f), Leaf = C(0.085f, 0.125f, 0.050f), Wood = C(0.27f, 0.170f, 0.105f);
        const int Metal = CityMesh.Metal, Steel = CityMesh.Steel, Planks = CityMesh.Planks, Concrete = CityMesh.Concrete, Granite = CityMesh.Granite, Brick = CityMesh.Brick, Grass = CityMesh.Grass;

        /// How far away each kind is still drawn, and up to where in detail.
        public static float Reach(Fit f)
        {
            switch (f)
            {
                case Fit.FireEscape: case Fit.Ladder: return 260f;
                case Fit.Cornice: case Fit.Rib: return 170f;
                case Fit.Plant: case Fit.Duct: case Fit.Chimney: case Fit.SignFrame: case Fit.Garden: case Fit.Solar: case Fit.Blade: case Fit.Scaffold: return 300f;
                case Fit.Awning: case Fit.Skylight: case Fit.Condenser: case Fit.Door: case Fit.Signal: case Fit.Shelter: return 190f;
                case Fit.Cooler: return 95f;
                case Fit.Vent: case Fit.Dish: case Fit.Aerial: return 120f;
                case Fit.Pit: return 60f;
                default: return 100f;
            }
        }
        public static float Close(Fit f)
        {
            switch (f)
            {
                case Fit.FireEscape: case Fit.Ladder: return 42f;
                case Fit.Cornice: case Fit.Rib: return 45f;
                case Fit.Plant: case Fit.Garden: case Fit.SignFrame: return 60f;
                default: return 38f;
            }
        }

        /// Four sides of a bar, no ends.
        static void Bar(MeshKit k, Vector3 a, Vector3 b, float w, Color c) => k.Rod(a, b, w * 0.7071f, w * 0.7071f, c, 4, false);
        static void Leaves(MeshKit k, Vector3 mid, Vector3 r, int n, uint seed, Color c)
        {
            var g = new City.Rng(seed); float F() => (float)g.Next();
            for (int q = 0; q < n; q++)
            {
                float a = F() * G.Tau, y = F() * 1.6f - 0.6f, s = Mathf.Sqrt(Mathf.Max(0.05f, 1f - y * y)); Vector3 d = V(Mathf.Cos(a) * s, y, Mathf.Sin(a) * s), p = mid + G.Mul(d, r) * (0.55f + 0.5f * F());
                Vector3 x = G.Norm(G.Cross(d, V(F() - 0.5f, F() - 0.5f, F() - 0.5f))), z = G.Norm(G.Cross(d, x) + d * 0.4f); float w = (0.10f + 0.09f * F()) * Mathf.Max(0.6f, r.x * 1.6f), t = 0.6f + 0.9f * F() * (0.6f + 0.4f * y); var col = C(c.r * t, c.g * t, c.b * t);
                Vector3 nn = G.Norm(d + G.Up * 0.4f); int i0 = k.Vert(p - x * w, nn, col), i1 = k.Vert(p + z * w * 0.6f, nn, col), i2 = k.Vert(p + x * w, nn, col), i3 = k.Vert(p - z * w * 0.6f, nn, col);
                k.i.AddRange(new[] { i0, i1, i2, i0, i2, i3, i0, i2, i1, i0, i3, i2 });
            }
        }
        /// Fan guard: a dark well with rings, spokes and blades.
        static void Fan(MeshKit k, Vector3 at, float r)
        {
            k.Bare(); k.Disc(at + G.Up * 0.012f, G.Up, r, Dark, 14);
            for (int q = 0; q < 4; q++) { float a = q * G.Tau / 4f + 0.4f; Vector3 d = V(Mathf.Cos(a), 0, Mathf.Sin(a)), s = V(-d.z, 0, d.x); k.Quad(at + G.Up * 0.02f + d * r * 0.15f, at + G.Up * 0.02f + d * r * 0.9f - s * r * 0.12f, at + G.Up * 0.028f + d * r * 0.86f + s * r * 0.36f, at + G.Up * 0.02f + d * r * 0.2f + s * r * 0.12f, C(0.16f, 0.15f, 0.18f), G.Up); }
            k.Of(Metal, 0.2f);
            for (int q = 0; q < 14; q++) { float a = q * G.Tau / 14f, b = (q + 1) * G.Tau / 14f; for (int e = 1; e <= 3; e++) { float rr = r * e / 3f; Vector3 p = V(Mathf.Cos(a), 0, Mathf.Sin(a)), u = V(Mathf.Cos(b), 0, Mathf.Sin(b)), y = G.Up * 0.06f; k.Quad(at + y + p * (rr - 0.012f), at + y + p * rr, at + y + u * rr, at + y + u * (rr - 0.012f), Zinc, G.Up); } }
            k.Tube(r + 0.05f, r + 0.05f, 0.10f, at + G.Up * 0.03f, Zinc, 14, false); k.Tube(r * 0.18f, r * 0.18f, 0.07f, at + G.Up * 0.03f, Zinc, 8);
        }
        /// Louvres on a face looking along z.
        static void Louvres(MeshKit k, float x0, float x1, float y0, float y1, float z, int n, Color c)
        {
            k.Bare(); k.Quad(V(x0, y0, z + 0.004f), V(x1, y0, z + 0.004f), V(x1, y1, z + 0.004f), V(x0, y1, z + 0.004f), Dark, V(0, 0, z < 0f ? -1 : 1));
            float s = z < 0f ? -1f : 1f, h = (y1 - y0) / n; k.Of(Metal, 0.1f);
            for (int q = 0; q < n; q++) { float y = y0 + q * h; k.Quad(V(x0, y, z + s * 0.035f), V(x1, y, z + s * 0.035f), V(x1, y + h * 0.8f, z + s * 0.008f), V(x0, y + h * 0.8f, z + s * 0.008f), c, G.Norm(V(0, 0.4f, s))); }
        }
        static void Rails(MeshKit k, bool far)
        {
            for (int s = -1; s <= 1; s += 2) { Bar(k, V(s * 2.7f, 0.95f, 0), V(s * 2.7f, 0.95f, 1.13f), 0.04f, Iron); if (!far) { Bar(k, V(s * 2.7f, 0.5f, 0), V(s * 2.7f, 0.5f, 1.13f), 0.025f, Iron); for (int q = 1; q < 4; q++) Bar(k, V(s * 2.7f, 0, q * 0.3f), V(s * 2.7f, 0.95f, q * 0.3f), 0.016f, Iron); } }
            Bar(k, V(-2.7f, 0.95f, 1.13f), V(2.7f, 0.95f, 1.13f), 0.045f, Iron); Bar(k, V(-2.7f, 0.10f, 1.13f), V(2.7f, 0.10f, 1.13f), 0.03f, Iron);
            int n = far ? 6 : 36; for (int q = 0; q <= n; q++) Bar(k, V(-2.7f + 5.4f * q / n, 0, 1.13f), V(-2.7f + 5.4f * q / n, 0.95f, 1.13f), far ? 0.05f : q % 12 == 0 ? 0.045f : 0.014f, Iron);
        }
        static void Landing(MeshKit k, bool far)
        {
            k.Of(Steel);
            if (far) k.Span(V(-2.7f, -0.06f, 0), V(2.7f, 0, 1.15f), Iron);
            else
            {
                for (int q = 0; q < 11; q++) k.Span(V(-2.68f, -0.025f, 0.03f + q * 0.1f), V(2.68f, 0, 0.09f + q * 0.1f), Iron);
                k.Span(V(-2.7f, -0.09f, 1.11f), V(2.7f, 0.015f, 1.15f), Iron); for (int s = -1; s <= 1; s += 2) k.Span(V(s * 2.7f - 0.02f, -0.09f, 0), V(s * 2.7f + 0.02f, 0.015f, 1.15f), Iron);
                foreach (float x in new[] { -2.3f, 0f, 2.3f }) { Bar(k, V(x, -0.75f, 0.02f), V(x, -0.07f, 1.0f), 0.045f, Iron); Bar(k, V(x, -0.8f, 0.03f), V(x, -0.03f, 0.03f), 0.045f, Iron); }
            }
            Rails(k, far);
        }

        public static MeshKit Make(Fit f, bool far)
        {
            var k = new MeshKit();
            switch (f)
            {
                case Fit.FireEscape:
                    Landing(k, far);
                    for (int s = 0; s < 2; s++) Bar(k, V(-1.75f, 0.02f, 0.30f + s * 0.52f), V(1.55f, 3.68f, 0.30f + s * 0.52f), far ? 0.07f : 0.05f, Iron);
                    if (!far)
                    {
                        for (int q = 0; q < 14; q++) { float t = (q + 0.7f) / 14.4f; Vector3 p = V(Mathf.Lerp(-1.75f, 1.55f, t), Mathf.Lerp(0.02f, 3.68f, t), 0.56f); k.Box(V(0.20f, 0.02f, 0.50f), p, Iron); }
                        Bar(k, V(-1.75f, 0.85f, 0.84f), V(1.1f, 4.0f, 0.84f), 0.028f, Iron); for (int q = 0; q < 4; q++) { float t = q / 4.2f; Vector3 p = V(Mathf.Lerp(-1.75f, 1.55f, t), Mathf.Lerp(0.02f, 3.68f, t), 0.84f); Bar(k, p, p + G.Up * 0.84f, 0.02f, Iron); }
                    }
                    return k;
                case Fit.Ladder:
                    Landing(k, far);
                    for (int s = -1; s <= 1; s += 2) { Bar(k, V(1.7f + s * 0.22f, 0, 0.22f), V(1.7f + s * 0.22f, 3.9f, 0.22f), 0.04f, Iron); Bar(k, V(1.7f + s * 0.22f, 3.9f, 0.22f), V(1.7f + s * 0.22f, 4.3f, -0.2f), 0.04f, Iron); }
                    if (!far) for (int q = 1; q < 13; q++) Bar(k, V(1.48f, q * 0.3f, 0.22f), V(1.92f, q * 0.3f, 0.22f), 0.022f, Iron);
                    return k;
                case Fit.Cooler:
                    k.Of(Metal); k.Span(V(-0.34f, 0.0f, 0.02f), V(0.34f, 0.42f, 0.46f), far ? C(0.40f, 0.37f, 0.38f) : C(0.50f, 0.47f, 0.46f), far ? 0f : 0.02f);
                    if (!far) { Louvres(k, -0.30f, 0.30f, 0.05f, 0.37f, 0.46f, 8, C(0.46f, 0.44f, 0.44f)); Bar(k, V(-0.26f, -0.30f, 0.0f), V(-0.26f, 0.0f, 0.40f), 0.03f, Iron); Bar(k, V(0.26f, -0.30f, 0.0f), V(0.26f, 0.0f, 0.40f), 0.03f, Iron); }
                    return k;
                case Fit.Cornice:
                    k.Of(CityMesh.Stone); k.Span(V(-3f, -0.12f, -0.02f), V(3f, 0.0f, 0.34f), Own); k.Span(V(-3f, -0.62f, -0.02f), V(3f, -0.50f, 0.08f), Own);
                    if (far) return k;
                    for (int q = 0; q < 15; q++) { float x = -2.8f + q * 0.4f; k.Span(V(x - 0.11f, -0.26f, 0), V(x + 0.11f, -0.12f, 0.20f), Own); }
                    for (int q = 0; q < 3; q++)
                    {
                        // Scrolled brackets
                        float x = -2f + q * 2f, w = 0.12f; var s = new[] { V(0, -0.12f, 0.36f), V(0, -0.26f, 0.33f), V(0, -0.40f, 0.20f), V(0, -0.60f, 0.16f), V(0, -0.72f, 0.06f) };
                        for (int e = 0; e < 4; e++) { Vector3 a = s[e], b = s[e + 1], n = G.Norm(V(0, -(a.z - b.z), a.y - b.y)); k.Quad(V(x - w, a.y, a.z), V(x + w, a.y, a.z), V(x + w, b.y, b.z), V(x - w, b.y, b.z), Own, n); for (int m = -1; m <= 1; m += 2) k.Quad(V(x + m * w, a.y, 0), V(x + m * w, a.y, a.z), V(x + m * w, b.y, b.z), V(x + m * w, b.y, 0), Own, V(m, 0, 0)); }
                    }
                    return k;
                case Fit.Awning:
                {
                    // Striped cloth on a frame, with a scalloped edge.
                    int n = far ? 1 : 20; Color a = Own, b = C(2.0f, 1.9f, 1.8f, 0.9f);
                    for (int q = 0; q < n; q++)
                    {
                        float x0 = -3f + 6f * q / n, x1 = -3f + 6f * (q + 1) / n; Color c = far ? C(1.4f, 1.35f, 1.3f, 0.9f) : (q & 1) == 0 ? a : b; Vector3 up = G.Norm(V(0, 1.35f, 0.75f));
                        k.Quad(V(x0, 0.35f, 0.02f), V(x1, 0.35f, 0.02f), V(x1, -0.38f, 1.35f), V(x0, -0.38f, 1.35f), c, up); k.Quad(V(x0, 0.33f, 0.02f), V(x1, 0.33f, 0.02f), V(x1, -0.40f, 1.35f), V(x0, -0.40f, 1.35f), C(c.r * 0.6f, c.g * 0.6f, c.b * 0.6f, 0.9f), up * -1f);
                        float m = (x0 + x1) * 0.5f, low = far ? -0.60f : -0.66f;
                        for (int s = -1; s <= 1; s += 2) { Vector3 f1 = V(0, 0, s); int i0 = k.Vert(V(x0, -0.38f, 1.35f), f1, c), i1 = k.Vert(V(x1, -0.38f, 1.35f), f1, c), i2 = k.Vert(V(x1, -0.56f, 1.36f), f1, c), i3 = k.Vert(V(m, low, 1.36f), f1, c), i4 = k.Vert(V(x0, -0.56f, 1.36f), f1, c); k.Tri(i0, i1, i2); k.Tri(i0, i2, i3); k.Tri(i0, i3, i4); }
                    }
                    for (int s = -1; s <= 1; s += 2) for (int e = -1; e <= 1; e += 2) { int i0 = k.Vert(V(s * 3f, 0.35f, 0.02f), V(e, 0, 0), a), i1 = k.Vert(V(s * 3f, -0.38f, 1.35f), V(e, 0, 0), a), i2 = k.Vert(V(s * 3f, -0.38f, 0.02f), V(e, 0, 0), a); k.Tri(i0, i1, i2); }
                    return k;
                }
                case Fit.Door:
                    k.Of(Metal); k.Span(V(-0.56f, 0, 0), V(0.56f, 2.22f, 0.05f), C(0.30f, 0.28f, 0.32f)); k.Span(V(-0.46f, 0.03f, 0.04f), V(0.46f, 2.12f, 0.075f), C(0.23f, 0.33f, 0.34f), 0.01f);
                    k.Box(V(0.04f, 0.14f, 0.06f), V(0.36f, 1.05f, 0.10f), Zinc); k.Span(V(-0.75f, 2.5f, 0), V(0.75f, 2.56f, 0.8f), C(0.34f, 0.32f, 0.36f)); k.Box(V(0.22f, 0.10f, 0.12f), V(0, 2.38f, 0.08f), Warm);
                    if (!far) { k.Of(Concrete).Span(V(-0.8f, 0, 0), V(0.8f, 0.07f, 1.1f), C(0.4f, 0.37f, 0.39f), 0.02f); Louvres(k, -0.30f, 0.30f, 0.25f, 0.65f, 0.076f, 5, C(0.20f, 0.29f, 0.30f)); }
                    return k;
                case Fit.Blade:
                    // One metre tall; stretched to fit the word.
                    k.Of(Metal); k.Span(V(-0.08f, -0.5f, 0.20f), V(0.08f, 0.5f, 1.06f), C(0.10f, 0.075f, 0.125f)); k.Bare();
                    foreach (float z in new[] { 0.23f, 1.03f }) for (int s = -1; s <= 1; s += 2) Bar(k, V(s * 0.088f, -0.485f, z), V(s * 0.088f, 0.485f, z), 0.022f, C(1.0f, 0.42f, 0.30f, 0f));
                    foreach (float y in new[] { -0.36f, 0.36f }) Bar(k, V(0, y, 0), V(0, y, 0.22f), 0.05f, Iron);
                    return k;
                case Fit.Plant:
                {
                    Color body = C(0.50f, 0.49f, 0.52f), dim = C(0.40f, 0.39f, 0.43f); k.Of(Metal);
                    k.Span(V(-1.9f, 0.22f, -1.2f), V(1.9f, 2.0f, 1.2f), body, far ? 0f : 0.03f); foreach (float z in new[] { -0.8f, 0.8f }) k.Span(V(-1.95f, 0, z - 0.1f), V(1.95f, 0.22f, z + 0.1f), Iron);
                    if (far) { k.Bare(); foreach (float x in new[] { -0.95f, 0.95f }) k.Disc(V(x, 2.02f, 0), G.Up, 0.7f, Dark, 8); return k; }
                    foreach (float x in new[] { -0.95f, 0.95f }) Fan(k, V(x, 2.0f, 0), 0.72f);
                    foreach (float z in new[] { -1.2f, 1.2f }) { Louvres(k, -1.75f, -0.1f, 0.45f, 1.8f, z, 13, dim); Louvres(k, 0.1f, 1.0f, 0.45f, 1.8f, z, 13, dim); k.Of(Metal, 0.1f).Box(V(0.62f, 1.3f, 0.03f), V(1.45f, 1.1f, z), dim, 0.008f); k.Box(V(0.03f, 0.14f, 0.05f), V(1.22f, 1.1f, z * 1.02f), Zinc); }
                    k.Rod(V(1.9f, 0.6f, 0.5f), V(2.15f, 0.6f, 0.5f), 0.05f, 0.05f, C(0.40f, 0.21f, 0.12f), 6, false).Rod(V(2.15f, 0.65f, 0.5f), V(2.15f, 0.05f, 0.5f), 0.05f, 0.05f, C(0.40f, 0.21f, 0.12f), 6, false);
                    return k;
                }
                case Fit.Condenser:
                    k.Of(Metal); k.Span(V(-0.45f, 0.12f, -0.4f), V(0.45f, 0.92f, 0.4f), C(0.56f, 0.54f, 0.54f), far ? 0f : 0.03f); if (far) return k;
                    Fan(k, V(0, 0.92f, 0), 0.33f); foreach (float z in new[] { -0.4f, 0.4f }) Louvres(k, -0.38f, 0.38f, 0.2f, 0.84f, z, 8, C(0.42f, 0.41f, 0.43f));
                    k.Of(Concrete).Span(V(-0.5f, 0, -0.45f), V(0.5f, 0.12f, 0.45f), C(0.36f, 0.33f, 0.35f)); return k;
                case Fit.Vent:
                    k.Of(Metal, 0.2f); k.Tube(0.13f, 0.13f, 0.62f, V(0, 0.31f, 0), Zinc, far ? 5 : 10, false); k.Tube(0.05f, 0.25f, 0.14f, V(0, 0.80f, 0), Zinc, far ? 5 : 10); k.Tube(0.25f, 0.22f, 0.12f, V(0, 0.67f, 0), Zinc, far ? 5 : 10);
                    if (!far) k.Tube(0.15f, 0.26f, 0.08f, V(0, 0.04f, 0), C(0.13f, 0.12f, 0.14f), 10); return k;
                case Fit.Duct:
                    // One metre long; stretched.
                    k.Of(Metal, 0.25f); k.Span(V(-0.5f, 0.32f, -0.34f), V(0.5f, 0.94f, 0.34f), Zinc); if (far) return k;
                    for (int q = 0; q <= 4; q++) k.Span(V(-0.5f + q * 0.2475f, 0.30f, -0.36f), V(-0.49f + q * 0.2475f, 0.96f, 0.36f), Pale);
                    foreach (float x in new[] { -0.36f, 0.36f }) foreach (float z in new[] { -0.25f, 0.25f }) k.Span(V(x - 0.007f, 0, z - 0.02f), V(x + 0.007f, 0.32f, z + 0.02f), Iron); return k;
                case Fit.Skylight:
                {
                    k.Of(Metal); k.Span(V(-1.5f, 0, -1f), V(1.5f, 0.28f, 1f), C(0.34f, 0.32f, 0.36f)); Color pane = C(0.42f, 0.36f, 0.27f, 0f); k.Bare(0.9f);
                    foreach (int s in new[] { -1, 1 }) k.Quad(V(-1.4f, 0.28f, s * 0.92f), V(1.4f, 0.28f, s * 0.92f), V(1.4f, 0.78f, 0), V(-1.4f, 0.78f, 0), pane, G.Norm(V(0, 0.92f, s * 0.5f)));
                    foreach (int s in new[] { -1, 1 }) { int a = k.Vert(V(s * 1.4f, 0.28f, -0.92f), V(s, 0, 0), pane), b = k.Vert(V(s * 1.4f, 0.28f, 0.92f), V(s, 0, 0), pane), c = k.Vert(V(s * 1.4f, 0.78f, 0), V(s, 0, 0), pane); k.Tri(a, b, c); }
                    k.Of(Metal); Bar(k, V(-1.42f, 0.79f, 0), V(1.42f, 0.79f, 0), 0.07f, Zinc); if (far) return k;
                    for (int q = 0; q <= 5; q++) foreach (int s in new[] { -1, 1 }) Bar(k, V(-1.4f + q * 0.56f, 0.28f, s * 0.93f), V(-1.4f + q * 0.56f, 0.80f, 0), 0.045f, Zinc); return k;
                }
                case Fit.Chimney:
                    k.Of(Brick); k.Span(V(-0.6f, 0, -0.4f), V(0.6f, 1.75f, 0.4f), C(0.50f, 0.30f, 0.26f)); k.Of(Concrete).Span(V(-0.68f, 1.75f, -0.48f), V(0.68f, 1.90f, 0.48f), C(0.50f, 0.45f, 0.45f), 0.02f);
                    foreach (float x in new[] { -0.35f, 0f, 0.35f }) { k.Tube(0.10f, 0.13f, 0.40f, V(x, 2.10f, 0), C(0.50f, 0.26f, 0.18f), far ? 5 : 9, false); k.Bare().Disc(V(x, 2.28f, 0), G.Up, 0.10f, Dark, far ? 5 : 9).Of(Concrete); } return k;
                case Fit.Dish:
                {
                    k.Of(Metal, 0.1f); k.Tube(0.03f, 0.03f, 0.7f, V(0, 0.35f, 0), Zinc, 6, false); Vector3 mid = V(0, 0.78f, 0), n = G.Norm(V(0.2f, 0.7f, 0.8f)), x = G.Norm(G.Cross(G.Up, n)), y = G.Cross(n, x); int S = far ? 7 : 14;
                    for (int side = -1; side <= 1; side += 2) { int hub = k.Vert(mid - n * 0.12f, n * side, Pale), first = k.v.Count; for (int q = 0; q <= S; q++) { float a = q * G.Tau / S; Vector3 d = x * Mathf.Cos(a) + y * Mathf.Sin(a); k.Vert(mid + d * 0.45f, G.Norm(n - d * 0.5f) * side, Pale); } for (int q = 0; q < S; q++) k.Tri(hub, first + q, first + q + 1); }
                    Bar(k, mid - y * 0.4f, mid + n * 0.42f, 0.02f, Iron); k.Box(Vector3.one * 0.09f, mid + n * 0.42f, Dark); return k;
                }
                case Fit.Aerial:
                    k.Of(Metal, 0.2f); Bar(k, Vector3.zero, V(0, 2.6f, 0), 0.04f, Zinc); Bar(k, V(-0.7f, 2.5f, 0), V(0.7f, 2.5f, 0), 0.025f, Zinc); if (far) return k;
                    for (int q = 0; q < 7; q++) { float x = -0.66f + q * 0.22f, h = 0.45f - q * 0.045f; Bar(k, V(x, 2.5f, -h), V(x, 2.5f, h), 0.012f, Zinc); } Bar(k, V(0, 1.6f, 0), V(0.8f, 0, 0.5f), 0.008f, Iron); Bar(k, V(0, 1.6f, 0), V(-0.8f, 0, 0.5f), 0.008f, Iron); return k;
                case Fit.Solar:
                {
                    Vector3 a = V(-2.6f, 0.18f, 0.8f), b = V(2.6f, 0.18f, 0.8f), c = V(2.6f, 0.88f, -0.75f), d = V(-2.6f, 0.88f, -0.75f), n = G.Norm(V(0, 1.55f, 0.7f)); k.Bare(0.95f); k.Quad(a, b, c, d, C(0.030f, 0.045f, 0.110f), n); k.Of(Metal); k.Quad(a - n * 0.04f, b - n * 0.04f, c - n * 0.04f, d - n * 0.04f, Zinc, n * -1f);
                    if (far) return k;
                    for (int q = 0; q <= 5; q++) { Vector3 o = V(q * 1.04f, 0, 0) + n * 0.01f; Bar(k, a + o, d + o, 0.035f, Zinc); } for (int q = 0; q <= 2; q++) { Vector3 o = Vector3.Lerp(a, d, q * 0.5f) + n * 0.012f; Bar(k, o, o + V(5.2f, 0, 0), q == 1 ? 0.02f : 0.035f, Zinc); }
                    foreach (float x in new[] { -2f, 2f }) { Bar(k, V(x, 0, -0.7f), V(x, 0.84f, -0.7f), 0.04f, Zinc); Bar(k, V(x, 0, 0.75f), V(x, 0.2f, 0.75f), 0.04f, Zinc); } return k;
                }
                case Fit.Garden:
                {
                    k.Of(Planks); k.Span(V(-3.2f, 0, -2.2f), V(3.2f, 0.09f, 2.2f), C(0.36f, 0.25f, 0.18f)); Color box = C(0.30f, 0.20f, 0.15f);
                    foreach (var b in new[] { new Vector4(0, -1.95f, 3.0f, 0.24f), new Vector4(-2.95f, 0.2f, 0.24f, 1.6f), new Vector4(2.95f, 0.2f, 0.24f, 1.6f) })
                    { k.Of(Planks); k.Span(V(b.x - b.z, 0.05f, b.y - b.w), V(b.x + b.z, 0.55f, b.y + b.w), box); k.Bare(); int n = far ? 4 : 9; for (int q = 0; q < n; q++) { float t = (q + 0.5f) / n * 2f - 1f; Leaves(k, V(b.x + (b.z > 1f ? t * b.z : 0), 0.72f, b.y + (b.w > 1f ? t * b.w : 0)), V(0.32f, 0.34f, 0.32f), far ? 5 : 16, (uint)(q + 3), q % 3 == 1 ? C(0.17f, 0.10f, 0.12f) : Leaf); } }
                    // A pergola with a string of lights, a table and two benches.
                    k.Of(Planks); foreach (float x in new[] { -2.2f, 2.2f }) foreach (float z in new[] { -1.2f, 1.7f }) k.Span(V(x - 0.06f, 0.09f, z - 0.06f), V(x + 0.06f, 2.4f, z + 0.06f), Wood);
                    foreach (float z in new[] { -1.2f, 1.7f }) k.Span(V(-2.5f, 2.4f, z - 0.05f), V(2.5f, 2.55f, z + 0.05f), Wood); for (int q = 0; q < (far ? 5 : 11); q++) { float x = -2.4f + q * (far ? 1.2f : 0.48f); k.Span(V(x - 0.03f, 2.55f, -1.5f), V(x + 0.03f, 2.66f, 2.0f), Wood); }
                    k.Span(V(-0.9f, 0.78f, -0.15f), V(0.9f, 0.84f, 0.65f), Wood); if (!far) { foreach (float x in new[] { -0.75f, 0.75f }) k.Span(V(x - 0.04f, 0.09f, -0.05f), V(x + 0.04f, 0.78f, 0.55f), Wood); foreach (float z in new[] { -0.6f, 1.1f }) k.Span(V(-0.85f, 0.42f, z - 0.15f), V(0.85f, 0.50f, z + 0.15f), Wood); }
                    k.Bare(); for (int q = 0; q < (far ? 6 : 12); q++) { float t = (q + 0.5f) / (far ? 6f : 12f); foreach (float z in new[] { -1.2f, 1.7f }) k.Ball(V(-2.2f + 4.4f * t, 2.30f - 0.16f * Mathf.Sin(t * Mathf.PI * 3f) * Mathf.Sin(t * Mathf.PI * 3f), z), Vector3.one * (far ? 0.06f : 0.035f), C(1.0f, 0.72f, 0.38f, 0f), 4, 2); }
                    return k;
                }
                case Fit.SignFrame:
                    // Twelve metres wide.
                    k.Of(Steel); for (int q = 0; q <= 6; q++) { float x = -6f + q * 2f; Bar(k, V(x, 0, 0), V(x, 5.2f, 0), 0.10f, Iron); Bar(k, V(x, 3.8f, -0.02f), V(x, 0, -1.3f), 0.07f, Iron); if (q < 6 && !far) { Bar(k, V(x, 1.2f, 0), V(x + 2f, 5.0f, 0), 0.045f, Iron); Bar(k, V(x + 2f, 1.2f, 0), V(x, 5.0f, 0), 0.045f, Iron); } }
                    foreach (float y in new[] { 1.2f, 3.1f, 5.0f }) Bar(k, V(-6f, y, 0), V(6f, y, 0), 0.08f, Iron); if (!far) k.Span(V(-6f, 1.0f, -0.6f), V(6f, 1.05f, -0.05f), Iron); return k;
                case Fit.Signal:
                {
                    Color pole = C(0.16f, 0.17f, 0.18f), box = C(0.62f, 0.40f, 0.07f); k.Of(Metal); int n = far ? 5 : 8;
                    k.Rod(Vector3.zero, V(0, 0.35f, 0), 0.17f, 0.12f, pole, n, false).Rod(V(0, 0.35f, 0), V(0, 5.6f, 0), 0.095f, 0.075f, pole, n, false).Rod(V(0, 5.3f, 0), V(-5.0f, 5.75f, 0), 0.065f, 0.045f, pole, n, false); if (!far) Bar(k, V(0, 5.95f, 0), V(-2.4f, 5.54f, 0), 0.02f, pole);
                    foreach (Vector3 p in new[] { V(-4.7f, 5.3f, 0.10f), V(-2.0f, 5.05f, 0.10f), V(0.0f, 3.2f, 0.20f) })
                    {
                        k.Of(Metal, 0.1f).Box(V(0.34f, 1.0f, 0.24f), p, box, far ? 0f : 0.03f); if (!far) k.Box(V(0.56f, 1.24f, 0.02f), p - V(0, 0, 0.09f), Dark);
                        for (int q = 0; q < 3; q++) { Vector3 at = p + V(0, 0.32f - q * 0.32f, 0.125f); k.Bare().Disc(at, V(0, 0, 1), 0.115f, q == 1 ? C(1.0f, 0.52f, 0.10f, 0.3f) : q == 0 ? C(0.10f, 0.02f, 0.02f) : C(0.015f, 0.06f, 0.04f), far ? 5 : 10); if (!far) { k.Of(Metal); for (int e = 0; e < 5; e++) { float a = e * Mathf.PI / 5f, b = (e + 1) * Mathf.PI / 5f; Vector3 u = V(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.13f, w = V(Mathf.Cos(b), Mathf.Sin(b), 0) * 0.13f, m = G.Norm(u + w); k.Quad(at + u, at + w, at + w + V(0, 0, 0.16f), at + u + V(0, 0, 0.16f), box, m); k.Quad(at + u, at + w, at + w + V(0, 0, 0.16f), at + u + V(0, 0, 0.16f), Dark, m * -1f); } } }
                    }
                    k.Of(Metal).Box(V(0.40f, 0.42f, 0.22f), V(0.05f, 2.35f, -0.16f), Dark); k.Bare().Quad(V(-0.10f, 2.2f, -0.275f), V(0.20f, 2.2f, -0.275f), V(0.20f, 2.5f, -0.275f), V(-0.10f, 2.5f, -0.275f), C(0.65f, 0.62f, 0.56f, 0f), V(0, 0, -1));
                    if (!far) k.Of(Metal).Box(V(0.10f, 0.16f, 0.10f), V(0, 1.15f, 0.12f), box, 0.01f); return k;
                }
                case Fit.NamePlate:
                    k.Of(Metal); k.Rod(Vector3.zero, V(0, 3.0f, 0), 0.035f, 0.035f, Zinc, far ? 4 : 7, false); k.Box(V(0.035f, 0.27f, 1.08f), V(0, 2.93f, 0), C(0.070f, 0.165f, 0.160f)); k.Box(V(1.08f, 0.27f, 0.035f), V(0, 2.67f, 0), C(0.070f, 0.165f, 0.160f)); return k;
                case Fit.Hydrant:
                {
                    int n = far ? 6 : 12; Color c = C(0.55f, 0.33f, 0.08f); k.Of(Metal, 0.1f); k.Tube(0.17f, 0.17f, 0.05f, V(0, 0.03f, 0), Zinc, n); k.Tube(0.10f, 0.115f, 0.50f, V(0, 0.29f, 0), c, n, false); k.Tube(0.15f, 0.15f, 0.045f, V(0, 0.55f, 0), c, n); k.Ball(V(0, 0.57f, 0), V(0.125f, 0.14f, 0.125f), Zinc, n, 5); if (far) return k;
                    k.Tube(0.03f, 0.03f, 0.06f, V(0, 0.73f, 0), Zinc, 5); foreach (float s in new[] { -1f, 1f }) { k.Rod(V(s * 0.08f, 0.42f, 0), V(s * 0.19f, 0.42f, 0), 0.055f, 0.055f, Zinc, 8); k.Rod(V(s * 0.19f, 0.42f, 0), V(s * 0.215f, 0.42f, 0), 0.025f, 0.025f, c, 5); } k.Rod(V(0, 0.38f, 0.08f), V(0, 0.38f, 0.21f), 0.075f, 0.075f, Zinc, 10); return k;
                }
                case Fit.Bin:
                    k.Of(Metal); if (far) { k.Tube(0.29f, 0.23f, 0.85f, V(0, 0.45f, 0), Iron, 7); return k; }
                    for (int q = 0; q < 26; q++) { float a = q * G.Tau / 26f; Vector3 d = V(Mathf.Cos(a), 0, Mathf.Sin(a)); Bar(k, d * 0.22f + G.Up * 0.05f, d * 0.29f + G.Up * 0.88f, 0.014f, Iron); } foreach (var q in new[] { new Vector2(0.05f, 0.23f), new Vector2(0.45f, 0.262f), new Vector2(0.88f, 0.30f) }) k.Tube(q.y, q.y, 0.045f, V(0, q.x, 0), Iron, 14, false);
                    k.Tube(0.262f, 0.20f, 0.76f, V(0, 0.44f, 0), C(0.055f, 0.052f, 0.062f), 12); k.Bare().Ball(V(0.05f, 0.82f, 0.02f), V(0.19f, 0.09f, 0.18f), C(0.34f, 0.31f, 0.31f), 7, 4); return k;
                case Fit.Mailbox:
                    k.Of(Metal, 0.1f); k.Span(V(-0.27f, 0.14f, -0.25f), V(0.27f, 1.0f, 0.25f), C(0.12f, 0.30f, 0.30f)); for (int q = 0; q < (far ? 3 : 8); q++) { int n = far ? 3 : 8; float a = q * Mathf.PI / n, b = (q + 1) * Mathf.PI / n; Vector3 u = V(0, Mathf.Sin(a) * 0.25f + 1f, Mathf.Cos(a) * 0.25f), w = V(0, Mathf.Sin(b) * 0.25f + 1f, Mathf.Cos(b) * 0.25f); k.Quad(u - G.Right * 0.27f, u + G.Right * 0.27f, w + G.Right * 0.27f, w - G.Right * 0.27f, C(0.12f, 0.30f, 0.30f), G.Norm(u + w - G.Up * 2f)); foreach (int s in new[] { -1, 1 }) { int i = k.Vert(V(s * 0.27f, 1, 0), V(s, 0, 0), C(0.12f, 0.30f, 0.30f)), j = k.Vert(u + V(s * 0.27f, 0, 0), V(s, 0, 0), C(0.12f, 0.30f, 0.30f)), m = k.Vert(w + V(s * 0.27f, 0, 0), V(s, 0, 0), C(0.12f, 0.30f, 0.30f)); k.Tri(i, j, m); } }
                    foreach (float x in new[] { -0.22f, 0.22f }) foreach (float z in new[] { -0.2f, 0.2f }) k.Span(V(x - 0.025f, 0, z - 0.025f), V(x + 0.025f, 0.14f, z + 0.025f), Iron); if (!far) { k.Box(V(0.42f, 0.03f, 0.03f), V(0, 1.12f, 0.235f), Zinc); k.Box(V(0.34f, 0.24f, 0.01f), V(0, 0.75f, 0.253f), C(0.60f, 0.56f, 0.50f)); } return k;
                case Fit.Papers:
                    for (int q = 0; q < 3; q++) { float x = -0.5f + q * 0.5f; Color c = q == 0 ? C(0.42f, 0.13f, 0.13f) : q == 1 ? C(0.52f, 0.36f, 0.09f) : C(0.13f, 0.24f, 0.30f); k.Of(Metal, 0.15f).Span(V(x - 0.21f, 0.38f, -0.19f), V(x + 0.21f, 1.02f, 0.19f), c, far ? 0f : 0.025f).Span(V(x - 0.05f, 0, -0.1f), V(x + 0.05f, 0.38f, 0.1f), Iron); if (!far) { k.Bare(0.8f).Box(V(0.33f, 0.30f, 0.01f), V(x, 0.80f, 0.193f), C(0.36f, 0.34f, 0.32f)); k.Bare().Box(V(0.27f, 0.10f, 0.012f), V(x, 0.88f, 0.194f), Dark); k.Box(V(0.20f, 0.03f, 0.03f), V(x, 0.58f, 0.20f), Zinc); } } return k;
                case Fit.Shelter:
                {
                    k.Of(Metal, 0.1f); foreach (float x in new[] { -1.95f, 1.95f }) foreach (float z in new[] { -0.6f, 0.68f }) Bar(k, V(x, 0, z), V(x, 2.36f, z), 0.07f, Iron); k.Span(V(-2.1f, 2.36f, -0.85f), V(2.1f, 2.48f, 0.78f), Iron, 0.03f); k.Bare(); k.Span(V(-1.8f, 2.33f, -0.1f), V(1.8f, 2.355f, 0.0f), C(0.75f, 0.70f, 0.62f, 0f));
                    k.Of(Metal, 0.1f); foreach (float y in new[] { 0.25f, 1.25f, 2.2f }) Bar(k, V(-1.95f, y, 0.68f), V(1.95f, y, 0.68f), 0.035f, Iron); foreach (float x in new[] { -0.65f, 0.65f }) Bar(k, V(x, 0.25f, 0.68f), V(x, 2.2f, 0.68f), 0.03f, Iron);
                    // A lit poster at one end, a bench inside.
                    k.Span(V(1.88f, 0.2f, -0.55f), V(2.0f, 2.1f, 0.6f), Iron); foreach (int s in new[] { -1, 1 }) { float x = s < 0 ? 1.876f : 2.004f; k.Bare().Quad(V(x, 0.3f, -0.45f), V(x, 0.3f, 0.5f), V(x, 1.1f, 0.5f), V(x, 1.1f, -0.45f), C(0.60f, 0.24f, 0.26f, 0f), V(s, 0, 0)); k.Quad(V(x, 1.1f, -0.45f), V(x, 1.1f, 0.5f), V(x, 2.0f, 0.5f), V(x, 2.0f, -0.45f), C(0.75f, 0.50f, 0.26f, 0f), V(s, 0, 0)); if (!far) for (int q = 0; q < 3; q++) k.Quad(V(x + s * 0.003f, 0.45f + q * 0.14f, -0.35f), V(x + s * 0.003f, 0.45f + q * 0.14f, 0.3f - q * 0.2f), V(x + s * 0.003f, 0.52f + q * 0.14f, 0.3f - q * 0.2f), V(x + s * 0.003f, 0.52f + q * 0.14f, -0.35f), C(0.9f, 0.85f, 0.75f, 0f), V(s, 0, 0)); }
                    k.Of(Planks); for (int q = 0; q < 3; q++) k.Span(V(-1.6f, 0.44f, 0.18f + q * 0.13f), V(0.9f, 0.47f, 0.29f + q * 0.13f), Wood); k.Of(Metal); foreach (float x in new[] { -1.4f, 0.7f }) k.Span(V(x - 0.03f, 0, 0.22f), V(x + 0.03f, 0.44f, 0.52f), Iron); return k;
                }
                case Fit.Bench:
                    k.Of(Planks); for (int q = 0; q < 4; q++) k.Span(V(-0.9f, 0.43f, -0.24f + q * 0.12f), V(0.9f, 0.46f, -0.14f + q * 0.12f), Wood, far ? 0f : 0.008f); for (int q = 0; q < 3; q++) k.Span(V(-0.9f, 0.56f + q * 0.13f, -0.30f - q * 0.02f), V(0.9f, 0.66f + q * 0.13f, -0.27f - q * 0.02f), Wood, far ? 0f : 0.008f);
                    k.Of(Metal, 0.1f); foreach (float x in new[] { -0.78f, 0.78f }) { Bar(k, V(x, 0, 0.18f), V(x, 0.43f, 0.18f), 0.045f, Iron); Bar(k, V(x, 0, -0.32f), V(x, 0.43f, -0.24f), 0.045f, Iron); Bar(k, V(x, 0.42f, -0.24f), V(x, 0.95f, -0.36f), 0.045f, Iron); Bar(k, V(x, 0.41f, -0.26f), V(x, 0.41f, 0.24f), 0.04f, Iron); if (!far) { Bar(k, V(x, 0.64f, -0.3f), V(x, 0.62f, 0.2f), 0.04f, Iron); Bar(k, V(x, 0.62f, 0.18f), V(x, 0.42f, 0.18f), 0.035f, Iron); } } return k;
                case Fit.Hoops:
                {
                    k.Of(Metal, 0.35f); int n = far ? 4 : 9;
                    for (int h = 0; h < 2; h++) { float x = -0.62f + h * 1.24f; Bar(k, V(x, 0, -0.3f), V(x, 0.6f, -0.3f), 0.05f, Zinc); Bar(k, V(x, 0, 0.3f), V(x, 0.6f, 0.3f), 0.05f, Zinc); for (int q = 0; q < n; q++) { float a = q * Mathf.PI / n, b = (q + 1) * Mathf.PI / n; Bar(k, V(x, 0.6f + 0.25f * Mathf.Sin(a), 0.3f * Mathf.Cos(a)), V(x, 0.6f + 0.25f * Mathf.Sin(b), 0.3f * Mathf.Cos(b)), 0.05f, Zinc); } }
                    // A bicycle leaning there.
                    float X = -0.50f; int S = far ? 7 : 16; Color paint = C(0.10f, 0.32f, 0.30f); k.Of(Metal, 0.4f);
                    foreach (float z in new[] { -0.52f, 0.52f }) { for (int q = 0; q < S; q++) { float a = q * G.Tau / S, b = (q + 1) * G.Tau / S; Bar(k, V(X, 0.34f + 0.33f * Mathf.Sin(a), z + 0.33f * Mathf.Cos(a)), V(X, 0.34f + 0.33f * Mathf.Sin(b), z + 0.33f * Mathf.Cos(b)), 0.035f, Dark); if (!far && (q & 1) == 0) Bar(k, V(X, 0.34f, z), V(X, 0.34f + 0.32f * Mathf.Sin(a), z + 0.32f * Mathf.Cos(a)), 0.006f, Zinc); } }
                    Vector3 crank = V(X, 0.32f, -0.08f), seat = V(X, 0.82f, -0.25f), neck = V(X, 0.80f, 0.36f), rear = V(X, 0.34f, -0.52f), front = V(X, 0.34f, 0.52f); foreach (var e in new[] { (crank, seat), (crank, neck), (seat, neck), (seat, rear), (rear, crank), (neck, front) }) Bar(k, e.Item1, e.Item2, 0.032f, paint); Bar(k, neck, neck + V(0, 0.16f, -0.02f), 0.025f, Zinc); Bar(k, neck + V(-0.26f, 0.16f, -0.02f), neck + V(0.26f, 0.16f, -0.02f), 0.028f, Dark); k.Bare().Box(V(0.13f, 0.05f, 0.24f), seat + G.Up * 0.05f, Dark, 0.015f); return k;
                }
                case Fit.Pit:
                    k.Bare(); k.Quad(V(-0.72f, 0.012f, -0.72f), V(0.72f, 0.012f, -0.72f), V(0.72f, 0.012f, 0.72f), V(-0.72f, 0.012f, 0.72f), C(0.075f, 0.055f, 0.050f), G.Up); if (far) return k;
                    k.Of(Metal); for (int q = 0; q < 24; q++) { float a = q * G.Tau / 24f; Vector3 d = V(Mathf.Cos(a), 0, Mathf.Sin(a)); float r = 0.72f / Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z)); Bar(k, d * 0.30f + G.Up * 0.02f, d * r + G.Up * 0.02f, 0.030f, Iron); } foreach (int s in new[] { -1, 1 }) { k.Span(V(-0.76f, 0, s * 0.74f - 0.03f), V(0.76f, 0.035f, s * 0.74f + 0.03f), Iron); k.Span(V(s * 0.74f - 0.03f, 0, -0.76f), V(s * 0.74f + 0.03f, 0.035f, 0.76f), Iron); } return k;
                case Fit.Bollard:
                    k.Of(Metal, 0.1f); k.Tube(0.055f, 0.075f, 0.78f, V(0, 0.39f, 0), Iron, far ? 5 : 10, false).Tube(0.075f, 0.075f, 0.05f, V(0, 0.80f, 0), Iron, far ? 5 : 10).Ball(V(0, 0.86f, 0), Vector3.one * 0.065f, Iron, far ? 5 : 10, 5); if (!far) k.Bare().Tube(0.068f, 0.068f, 0.05f, V(0, 0.66f, 0), C(0.60f, 0.54f, 0.48f), 10, false); return k;
                case Fit.Planter:
                    k.Of(Concrete); k.Span(V(-0.7f, 0, -0.3f), V(0.7f, 0.55f, 0.3f), C(0.44f, 0.41f, 0.43f), far ? 0f : 0.03f); k.Bare().Quad(V(-0.62f, 0.552f, -0.22f), V(0.62f, 0.552f, -0.22f), V(0.62f, 0.552f, 0.22f), V(-0.62f, 0.552f, 0.22f), C(0.07f, 0.05f, 0.045f), G.Up); for (int q = 0; q < 4; q++) Leaves(k, V(-0.48f + q * 0.32f, 0.72f, 0), V(0.27f, 0.30f, 0.26f), far ? 6 : 26, (uint)(q + 11), q == 1 ? C(0.40f, 0.16f, 0.20f) : q == 3 ? C(0.42f, 0.27f, 0.08f) : Leaf); return k;
                case Fit.Parasol:
                {
                    k.Of(Metal, 0.2f); int S = 8; k.Tube(0.34f, 0.34f, 0.03f, V(0, 0.72f, 0), Zinc, far ? 6 : 16); k.Tube(0.03f, 0.03f, 2.2f, V(0, 1.1f, 0), Zinc, 6, false); k.Tube(0.22f, 0.24f, 0.05f, V(0, 0.025f, 0), Iron, far ? 6 : 12);
                    for (int q = 0; q < S; q++) { float a = q * G.Tau / S, b = (q + 1) * G.Tau / S; Vector3 u = V(Mathf.Cos(a) * 1.25f, 2.05f, Mathf.Sin(a) * 1.25f), w = V(Mathf.Cos(b) * 1.25f, 2.05f, Mathf.Sin(b) * 1.25f), t = V(0, 2.5f, 0); Color c = (q & 1) == 0 ? Own : C(1.9f, 1.85f, 1.75f, 0.9f); Vector3 n = G.Norm(G.Cross(w - t, u - t)); if (n.y < 0f) n *= -1f; k.Bare(); foreach (int s in new[] { 1, -1 }) { Color cc = s > 0 ? c : C(c.r * 0.55f, c.g * 0.55f, c.b * 0.55f, 0.9f); int i0 = k.Vert(t, n * s, cc), i1 = k.Vert(u, n * s, cc), i2 = k.Vert(w, n * s, cc); k.Tri(i0, i1, i2); Vector3 o = G.Norm(V(u.x + w.x, 0, u.z + w.z)); k.Quad(u, w, w - G.Up * 0.16f, u - G.Up * 0.16f, cc, o * s); } }
                    if (far) return k; k.Of(Metal, 0.2f); foreach (int s in new[] { -1, 1 }) { float z = s * 0.62f; k.Tube(0.19f, 0.19f, 0.03f, V(0, 0.45f, z), Wood, 10); foreach (float x in new[] { -0.13f, 0.13f }) foreach (float e in new[] { -0.13f, 0.13f }) Bar(k, V(x * 1.2f, 0, z + e * 1.2f), V(x, 0.45f, z + e), 0.02f, Iron); for (int q = 0; q < 3; q++) Bar(k, V(-0.14f + q * 0.14f, 0.45f, z + s * 0.17f), V(-0.12f + q * 0.12f, 0.86f, z + s * 0.23f), 0.018f, Iron); Bar(k, V(-0.15f, 0.86f, z + s * 0.23f), V(0.15f, 0.86f, z + s * 0.23f), 0.025f, Iron); } return k;
                }
                case Fit.Scaffold:
                    k.Of(Metal, 0.3f); foreach (float x in new[] { -1.5f }) foreach (float z in new[] { 0.25f, 2.78f }) Bar(k, V(x, 0, z), V(x, 4.0f, z), 0.06f, Zinc); Bar(k, V(-1.5f, 0.2f, 2.78f), V(1.5f, 2.9f, 2.78f), 0.04f, Zinc); Bar(k, V(-1.5f, 2.9f, 0.1f), V(-1.5f, 2.9f, 2.9f), 0.06f, Zinc); Bar(k, V(-1.5f, 1.6f, 0.25f), V(1.5f, 1.6f, 0.25f), 0.04f, Zinc);
                    k.Of(Planks); k.Span(V(-1.5f, 3.0f, 0.05f), V(1.5f, 3.2f, 2.95f), C(0.34f, 0.27f, 0.20f)); k.Span(V(-1.5f, 3.2f, 2.88f), V(1.5f, 4.05f, 2.93f), C(0.11f, 0.24f, 0.22f)); k.Bare().Box(V(0.30f, 0.08f, 0.10f), V(0, 2.94f, 1.5f), Warm); return k;
                case Fit.Rib:
                    k.Of(Steel); Color g = C(0.36f, 0.32f, 0.42f); k.Span(V(-2f, 0.0f, 0), V(2f, 0.10f, 0.16f), g); k.Span(V(-2f, 1.08f, 0), V(2f, 1.2f, 0.16f), g); foreach (float x in new[] { -1f, 1f }) k.Span(V(x - 0.04f, 0.1f, 0), V(x + 0.04f, 1.08f, 0.13f), g); if (far) return k;
                    k.Of(Metal, 0.1f); for (int q = 0; q < 16; q++) foreach (float y in new[] { 0.17f, 1.0f }) k.Ball(V(-1.88f + q * 0.25f, y, 0.005f), Vector3.one * 0.028f, g, 4, 2); return k;
            }
            return k;
        }
    }
}
