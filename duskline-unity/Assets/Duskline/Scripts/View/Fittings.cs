using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Duskline
{
    /// Draws thousands of City.Fittings as instances: only what is near enough and in front of you, detailed only up close.
    public class Fittings
    {
        const float CELL = 44f; const int BATCH = 250;
        class Batch { public readonly Matrix4x4[] at = new Matrix4x4[BATCH]; public readonly Vector4[] tint = new Vector4[BATCH]; public int count; public readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); }
        struct Item { public Vector3 at; public Matrix4x4 pose; public Vector4 tint; public int kind; public float wide, low, high; }
        struct Cell { public Vector3 lo, hi; public Item[] items; }

        readonly Mesh[] _near = new Mesh[(int)Fit.Count], _far = new Mesh[(int)Fit.Count];
        readonly float[] _reach = new float[(int)Fit.Count], _close = new float[(int)Fit.Count];
        readonly List<Batch>[] _batches = new List<Batch>[(int)Fit.Count * 2];
        readonly List<Cell> _cells = new List<Cell>();
        readonly Material _mat; float _most;
        Vector3 _eye = Vector3.one * 1e9f, _look;
        static readonly int Tint = Shader.PropertyToID("_Tint");

        public Fittings(City city)
        {
            _mat = Looks.Make("Fitting"); _mat.enableInstancing = true;
            for (int f = 0; f < (int)Fit.Count; f++)
            {
                _near[f] = Pieces.Make((Fit)f, false).Done(((Fit)f).ToString()); _far[f] = Pieces.Make((Fit)f, true).Done((Fit)f + " far");
                _reach[f] = Pieces.Reach((Fit)f); _close[f] = Pieces.Close((Fit)f); _most = Mathf.Max(_most, _reach[f]);
                _batches[f * 2] = new List<Batch>(); _batches[f * 2 + 1] = new List<Batch>();
            }
            var by = new Dictionary<int, List<Item>>();
            foreach (City.Fitting q in city.fittings)
            {
                int key = Mathf.FloorToInt(q.at.x / CELL) * 1000 + Mathf.FloorToInt(q.at.z / CELL);
                if (!by.TryGetValue(key, out var list)) by[key] = list = new List<Item>();
                Bounds b = _near[(int)q.kind].bounds; Vector3 e = b.extents + new Vector3(Mathf.Abs(b.center.x), 0, Mathf.Abs(b.center.z));
                list.Add(new Item { wide = Mathf.Sqrt(e.x * e.x * q.size.x * q.size.x + e.z * e.z * q.size.z * q.size.z), low = b.min.y * q.size.y, high = b.max.y * q.size.y, at = q.at, pose = Matrix4x4.TRS(U.Pos(q.at), U.Rot(new Basis(G.Up, q.yaw)), q.size), tint = new Vector4(q.tint.x, q.tint.y, q.tint.z, q.rnd), kind = (int)q.kind });
            }
            foreach (var kv in by)
            {
                Vector3 lo = kv.Value[0].at, hi = lo;
                foreach (Item q in kv.Value) { lo = G.Min(lo, q.at + new Vector3(-q.wide, q.low, -q.wide)); hi = new Vector3(Mathf.Max(hi.x, q.at.x + q.wide), Mathf.Max(hi.y, q.at.y + q.high), Mathf.Max(hi.z, q.at.z + q.wide)); }
                _cells.Add(new Cell { lo = lo, hi = hi, items = kv.Value.ToArray() });
            }
        }

        /// eye and look in game space. The choice is made anew only when you have moved (then Sight.Look says so) or turned.
        public void Draw(Vector3 eye, Vector3 look, bool moved)
        {
            if (moved || G.Dot(look, _look) < 0.995f) { _eye = eye; _look = look; Choose(); }
            var rp = new RenderParams(_mat) { worldBounds = new Bounds(Vector3.zero, Vector3.one * 3000f), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
            for (int f = 0; f < _batches.Length; f++)
                foreach (Batch b in _batches[f])
                {
                    if (b.count == 0) break;
                    rp.matProps = b.block; Graphics.RenderMeshInstanced(rp, (f & 1) == 0 ? _near[f >> 1] : _far[f >> 1], 0, b.at, b.count);
                }
        }

        void Choose()
        {
            foreach (var list in _batches) foreach (Batch b in list) b.count = 0;
            foreach (Cell c in _cells)
            {
                var mid = new Vector3(Mathf.Clamp(_eye.x, c.lo.x, c.hi.x), Mathf.Clamp(_eye.y, c.lo.y, c.hi.y), Mathf.Clamp(_eye.z, c.lo.z, c.hi.z)); float gap = (mid - _eye).sqrMagnitude;
                float most = _most * Sight.Detail; if (gap > most * most || !Sight.Sees(c.lo, c.hi)) continue;
                for (int k = 0; k < c.items.Length; k++)
                {
                    ref readonly Item q = ref c.items[k];
                    Vector3 d = q.at - _eye; float r = _reach[q.kind] * Sight.Detail, s = d.sqrMagnitude; if (s > r * r) continue;
                    float dist = Mathf.Sqrt(s); if (dist > 14f && G.Dot(d, _look) < dist * 0.22f) continue;
                    if (dist > 20f && !Sight.Sees(new Vector3(q.at.x - q.wide, q.at.y + q.low, q.at.z - q.wide), new Vector3(q.at.x + q.wide, q.at.y + q.high, q.at.z + q.wide))) continue;
                    var list = _batches[q.kind * 2 + (dist < _close[q.kind] * Sight.Detail ? 0 : 1)]; Batch b = null;
                    foreach (Batch w in list) if (w.count < BATCH) { b = w; break; }
                    if (b == null) list.Add(b = new Batch());
                    b.at[b.count] = q.pose; b.tint[b.count++] = q.tint;
                }
            }
            foreach (var list in _batches) foreach (Batch b in list) if (b.count > 0) b.block.SetVectorArray(Tint, b.tint);
        }
    }
}
