using System;
using UnityEngine;

namespace Duskline
{
    public static class G
    {
        public const float Tau = 6.28318530718f;
        public static readonly Vector3 Up = new Vector3(0, 1, 0), Down = new Vector3(0, -1, 0), Forward = new Vector3(0, 0, -1), Right = new Vector3(1, 0, 0), Back = new Vector3(0, 0, 1);
        public static readonly Vector3 Inf = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);

        public static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
        public static float PosMod(float x, float m) { float r = x % m; return r < 0f ? r + m : r; }
        public static double PosMod(double x, double m) { double r = x % m; return r < 0.0 ? r + m : r; }
        public static float Sign(float x) => x > 0f ? 1f : x < 0f ? -1f : 0f;
        /// l as it is, but over the last bit it only creeps up to most: an arm or a leg that locks straight throws its elbow or knee about.
        public static float Soft(float l, float most, float soft) => l < most - soft ? l : most - soft * Mathf.Exp((most - soft - l) / soft);
        public static float Ease(float dt, float rate) => 1f - Mathf.Exp(-dt * rate);
        /// A spring that never overshoots: it starts and stops without a jerk, where Ease starts with one. w: about 5/w seconds to get there.
        public static Vector3 Settle(Vector3 x, ref Vector3 v, Vector3 to, float w, float dt) { Vector3 d = x - to, t = (v + d * w) * dt; float e = Mathf.Exp(-w * dt); v = (v - t * w) * e; return to + (d + t) * e; }
        public static float Settle(float x, ref float v, float to, float w, float dt) { float d = x - to, t = (v + d * w) * dt, e = Mathf.Exp(-w * dt); v = (v - t * w) * e; return to + (d + t) * e; }
        public static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);
        public static float Len(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z);
        public static Vector3 Norm(Vector3 v) { float l = Len(v); return l > 0f ? v / l : Vector3.zero; }
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        public static Vector3 Mul(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        public static Vector3 Min(Vector3 a, Vector3 b) => new Vector3(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Min(a.z, b.z));
        public static Vector3 Max(Vector3 a, Vector3 b) => new Vector3(Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y), Mathf.Max(a.z, b.z));
        public static Vector3 Clamp(Vector3 v, Vector3 a, Vector3 b) => new Vector3(Mathf.Clamp(v.x, a.x, b.x), Mathf.Clamp(v.y, a.y, b.y), Mathf.Clamp(v.z, a.z, b.z));
        public static Vector3 Limit(Vector3 v, float max) { float l = Len(v); return l > max && l > 0f ? v * (max / l) : v; }
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * t;
        public static float Dist(Vector3 a, Vector3 b) => Len(a - b);
        public static float Dist2(Vector3 a, Vector3 b) { Vector3 d = a - b; return d.x * d.x + d.y * d.y + d.z * d.z; }
        public static bool IsFinite(Vector3 v) => !(float.IsNaN(v.x + v.y + v.z) || float.IsInfinity(v.x + v.y + v.z));

        /// Hamilton rotation of v by q.
        public static Vector3 Turn(Quaternion q, Vector3 v)
        {
            var u = new Vector3(q.x, q.y, q.z); Vector3 t = Cross(u, v) * 2f;
            return v + t * q.w + Cross(u, t);
        }
        public static Quaternion Around(Vector3 axis, float radians) { float s = Mathf.Sin(radians * .5f); return new Quaternion(axis.x * s, axis.y * s, axis.z * s, Mathf.Cos(radians * .5f)); }
        /// Shortest turn that takes unit vector a to unit vector b.
        public static Quaternion Arc(Vector3 a, Vector3 b)
        {
            float d = Dot(a, b);
            if (d < -0.99999f) { Vector3 x = Cross(Mathf.Abs(a.x) < 0.9f ? Right : Up, a); x = Norm(x); return new Quaternion(x.x, x.y, x.z, 0f); }
            Vector3 c = Cross(a, b); float s = Mathf.Sqrt((1f + d) * 2f);
            return new Quaternion(c.x / s, c.y / s, c.z / s, s * .5f);
        }
        public static float LerpAngle(float a, float b, float t)
        {
            float d = PosMod(b - a + Mathf.PI, Tau) - Mathf.PI;
            return a + d * t;
        }

        /// Closest points of segments p1-q1 and p2-q2.
        public static void Closest(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out Vector3 a, out Vector3 b)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float A = Dot(d1, d1), E = Dot(d2, d2), F = Dot(d2, r), s, t;
            if (A <= 1e-12f && E <= 1e-12f) { a = p1; b = p2; return; }
            if (A <= 1e-12f) { s = 0f; t = Mathf.Clamp01(F / E); }
            else
            {
                float c = Dot(d1, r);
                if (E <= 1e-12f) { t = 0f; s = Mathf.Clamp01(-c / A); }
                else
                {
                    float B = Dot(d1, d2), den = A * E - B * B;
                    s = den > 1e-9f * A * E ? Mathf.Clamp01((B * F - c * E) / den) : 0f;
                    t = (B * s + F) / E;
                    if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / A); }
                    else if (t > 1f) { t = 1f; s = Mathf.Clamp01((B - c) / A); }
                }
            }
            a = p1 + d1 * s; b = p2 + d2 * t;
        }
        public static Vector3 OnSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; float l = Dot(d, d);
            return l > 1e-12f ? a + d * Mathf.Clamp01(Dot(p - a, d) / l) : a;
        }
    }

    /// Three columns, like a rotation matrix. Game space.
    public struct Basis
    {
        public Vector3 x, y, z;
        public static readonly Basis Identity = new Basis(new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, 1));
        public Basis(Vector3 x, Vector3 y, Vector3 z) { this.x = x; this.y = y; this.z = z; }
        public Basis(Quaternion q) { x = G.Turn(q, new Vector3(1, 0, 0)); y = G.Turn(q, new Vector3(0, 1, 0)); z = G.Turn(q, new Vector3(0, 0, 1)); }
        public Basis(Vector3 axis, float radians) : this(G.Around(axis, radians)) { }
        /// Yaw, then pitch, then roll.
        public static Basis Euler(float pitch, float yaw, float roll) => new Basis(G.Up, yaw) * new Basis(G.Right, pitch) * new Basis(G.Back, roll);
        public static Vector3 operator *(in Basis b, Vector3 v) => b.x * v.x + b.y * v.y + b.z * v.z;
        public static Basis operator *(in Basis a, in Basis b) => new Basis(a * b.x, a * b.y, a * b.z);
        /// Undo a pure rotation.
        public Vector3 Undo(Vector3 v) => new Vector3(G.Dot(x, v), G.Dot(y, v), G.Dot(z, v));
        public Basis Inverse() => new Basis(new Vector3(x.x, y.x, z.x), new Vector3(x.y, y.y, z.y), new Vector3(x.z, y.z, z.z));
        public Quaternion Quat()
        {
            float t = x.x + y.y + z.z;
            if (t > 0f) { float s = Mathf.Sqrt(t + 1f) * 2f; return new Quaternion((y.z - z.y) / s, (z.x - x.z) / s, (x.y - y.x) / s, s * .25f); }
            if (x.x > y.y && x.x > z.z) { float s = Mathf.Sqrt(1f + x.x - y.y - z.z) * 2f; return new Quaternion(s * .25f, (y.x + x.y) / s, (z.x + x.z) / s, (y.z - z.y) / s); }
            if (y.y > z.z) { float s = Mathf.Sqrt(1f + y.y - x.x - z.z) * 2f; return new Quaternion((y.x + x.y) / s, s * .25f, (z.y + y.z) / s, (z.x - x.z) / s); }
            { float s = Mathf.Sqrt(1f + z.z - x.x - y.y) * 2f; return new Quaternion((z.x + x.z) / s, (z.y + y.z) / s, s * .25f, (x.y - y.x) / s); }
        }
        public static Basis Slerp(in Basis a, in Basis b, float t) => new Basis(Quaternion.Slerp(a.Quat(), b.Quat(), t));
    }

    /// A pose in game space.
    public struct Xform
    {
        public Basis b; public Vector3 o;
        public static readonly Xform Identity = new Xform(Basis.Identity, Vector3.zero);
        public Xform(in Basis b, Vector3 o) { this.b = b; this.o = o; }
        public static Vector3 operator *(in Xform t, Vector3 v) => t.b * v + t.o;
        public static Xform operator *(in Xform a, in Xform c) => new Xform(a.b * c.b, a.b * c.o + a.o);
        public Vector3 Undo(Vector3 v) => b.Undo(v - o);
    }
}
