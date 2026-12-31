using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// Collision world: axis-aligned boxes in a uniform grid. Deterministic, no engine physics, so the
    /// whole game can be simulated without a scene.
    public class SolidWorld
    {
        const float CELL = 24f;
        public readonly List<Vector3> lo = new List<Vector3>(), hi = new List<Vector3>();
        /// Two layers: walls, and small things (lamp posts, trunks, railings) that bodies and hands feel but lines ignore.
        readonly Dictionary<int, List<int>> _grid = new Dictionary<int, List<int>>(), _small = new Dictionary<int, List<int>>();
        readonly List<int> _stamp = new List<int>();
        int _tick;
        public Movers movers;                 // cars and trains, if this world has any
        public readonly Strands webs;         // left behind by people
        public float top = float.NegativeInfinity;   // nothing is built above this

        // Last raycast result
        public float hitT; public Vector3 hitN; public int hitBox = -1;

        public SolidWorld() { webs = new Strands(this); }

        static int Cell(float v) => Mathf.FloorToInt(v / CELL);

        public int Add(Vector3 a, Vector3 b, bool thin = false)
        {
            int id = lo.Count;
            lo.Add(a); hi.Add(b); _stamp.Add(0);
            if (!thin) top = Mathf.Max(top, b.y);
            var into = thin ? _small : _grid;
            for (int i = Cell(a.x); i <= Cell(b.x); i++)
                for (int k = Cell(a.z); k <= Cell(b.z); k++)
                {
                    int key = i * 4096 + k;
                    if (!into.TryGetValue(key, out var c)) into[key] = c = new List<int>(8);
                    c.Add(id);
                }
            return id;
        }

        /// Direction must be normalised. True on a hit; read hitT, hitN and hitBox.
        /// Rays that start inside a box ignore it.
        public bool Raycast(Vector3 o, Vector3 d, float maxT, bool thin = false)
        {
            _tick++;
            hitBox = -1; hitT = maxT;
            float end = maxT;
            if (d.y > 1e-6f) end = Mathf.Min(end, (top - o.y) / d.y + 0.01f);     // rays into the sky stop at the rooftops
            int i = Cell(o.x), k = Cell(o.z), si = d.x > 0f ? 1 : -1, sk = d.z > 0f ? 1 : -1;
            float ax = Mathf.Abs(d.x), az = Mathf.Abs(d.z);
            float dti = ax > 1e-9f ? CELL / ax : float.PositiveInfinity, dtk = az > 1e-9f ? CELL / az : float.PositiveInfinity;
            float ti = ax > 1e-9f ? (d.x > 0f ? (i + 1) * CELL - o.x : o.x - i * CELL) / ax : float.PositiveInfinity;
            float tk = az > 1e-9f ? (d.z > 0f ? (k + 1) * CELL - o.z : o.z - k * CELL) / az : float.PositiveInfinity;
            var inv = new Vector3(ax > 1e-9f ? 1f / d.x : 1e18f, Mathf.Abs(d.y) > 1e-9f ? 1f / d.y : 1e18f, az > 1e-9f ? 1f / d.z : 1e18f);
            float entry = 0f;
            while (entry <= end)
            {
                int key = i * 4096 + k;
                for (int layer = 0; layer < (thin ? 2 : 1); layer++)
                {
                    if (!(layer == 0 ? _grid : _small).TryGetValue(key, out var cell)) continue;
                    for (int c = 0; c < cell.Count; c++)
                    {
                        int id = cell[c];
                        if (_stamp[id] == _tick) continue;
                        _stamp[id] = _tick;
                        Vector3 a = lo[id], b = hi[id];
                        float px = (a.x - o.x) * inv.x, qx = (b.x - o.x) * inv.x, py = (a.y - o.y) * inv.y, qy = (b.y - o.y) * inv.y, pz = (a.z - o.z) * inv.z, qz = (b.z - o.z) * inv.z;
                        float nx = px < qx ? px : qx, ny = py < qy ? py : qy, nz = pz < qz ? pz : qz;
                        float fx = px < qx ? qx : px, fy = py < qy ? qy : py, fz = pz < qz ? qz : pz;
                        float t0 = Mathf.Max(nx, Mathf.Max(ny, nz));
                        if (t0 < 0f || t0 > hitT || t0 >= Mathf.Min(fx, Mathf.Min(fy, fz))) continue;
                        hitT = t0; end = t0; hitBox = id;
                        hitN = t0 == nx ? new Vector3(-si, 0, 0) : t0 == ny ? new Vector3(0, d.y > 0f ? -1f : 1f, 0) : new Vector3(0, 0, -sk);
                    }
                }
                if (ti < tk) { entry = ti; ti += dti; i += si; }
                else { entry = tk; tk += dtk; k += sk; }
                if (float.IsPositiveInfinity(entry)) break;
            }
            return hitBox >= 0;
        }

        /// Boxes of both layers whose bounds touch the sphere, into a list you own.
        public void Near(Vector3 p, float r, List<int> found)
        {
            found.Clear();
            _tick++;
            for (int i = Cell(p.x - r); i <= Cell(p.x + r); i++)
                for (int k = Cell(p.z - r); k <= Cell(p.z + r); k++)
                    for (int layer = 0; layer < 2; layer++)
                    {
                        if (!(layer == 0 ? _grid : _small).TryGetValue(i * 4096 + k, out var cell)) continue;
                        for (int c = 0; c < cell.Count; c++)
                        {
                            int id = cell[c];
                            if (_stamp[id] == _tick) continue;
                            _stamp[id] = _tick;
                            Vector3 a = lo[id], b = hi[id];
                            if (p.x + r > a.x && p.x - r < b.x && p.y + r > a.y && p.y - r < b.y && p.z + r > a.z && p.z - r < b.z) found.Add(id);
                        }
                    }
        }

        public float FloorBelow(Vector3 p, bool thin = false) => Raycast(p, G.Down, 1000f, thin) ? p.y - hitT : -1000f;

        readonly List<int> _tmp = new List<int>();
        public bool Contains(Vector3 p)
        {
            Near(p, 0.001f, _tmp);
            foreach (int id in _tmp)
            {
                Vector3 a = lo[id], b = hi[id];
                if (p.x > a.x && p.x < b.x && p.y > a.y && p.y < b.y && p.z > a.z && p.z < b.z) return true;
            }
            return false;
        }

        /// Outward normal of the face of a box nearest to a point inside it.
        public static Vector3 FaceOf(Vector3 p, Vector3 lo, Vector3 hi)
        {
            Vector3 a = p - lo, b = hi - p;
            float best = a.x; var n = new Vector3(-1, 0, 0);
            if (b.x < best) { best = b.x; n = new Vector3(1, 0, 0); }
            if (a.y < best) { best = a.y; n = new Vector3(0, -1, 0); }
            if (b.y < best) { best = b.y; n = new Vector3(0, 1, 0); }
            if (a.z < best) { best = a.z; n = new Vector3(0, 0, -1); }
            if (b.z < best) n = new Vector3(0, 0, 1);
            return n;
        }
    }
}
