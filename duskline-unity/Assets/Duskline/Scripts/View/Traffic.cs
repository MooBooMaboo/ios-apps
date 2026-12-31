using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// Draws the cars and trains where Movers says they are.
    public class Traffic
    {
        public const int LEVELS = 4; const float FAR = 620f;
        static readonly float[] Reach = { 20f, 60f, 160f, FAR };          // metres each level is good for
        readonly Movers m;
        readonly Mesh[] _mesh = new Mesh[5 * LEVELS], _under = new Mesh[5];
        readonly Material _paint, _shade;
        readonly List<Matrix4x4>[] _at = new List<Matrix4x4>[5 * LEVELS], _shadeAt = new List<Matrix4x4>[5];
        readonly int[] _level;                                               // what each car was drawn as last
        readonly List<Vector4>[] _tint = new List<Vector4>[5 * LEVELS];
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        readonly Transform[] _cars = new Transform[Movers.Rail.CARS * 2];
        readonly Renderer[] _whole = new Renderer[Movers.Rail.CARS * 2], _shut = new Renderer[Movers.Rail.CARS * 2], _pane = new Renderer[Movers.Rail.CARS * 2];
        readonly Renderer[] _leaf = new Renderer[Movers.Rail.CARS * 2 * 8];
        readonly int[] _shown = new int[Movers.Rail.CARS * 2];                      // 0 near, 1 far, 2 out of sight
        readonly Transform[] _doors = new Transform[Movers.Rail.CARS * 2 * 8];
        static readonly int Tint = Shader.PropertyToID("_Tint");
        static readonly Quaternion[] Turns = { U.Rot(Basis.Identity), U.Rot(new Basis(G.Up, Mathf.PI)), U.Rot(new Basis(G.Up, -Mathf.PI / 2f)), U.Rot(new Basis(G.Up, Mathf.PI / 2f)) };

        static readonly Vector4[] Paints = {
            new Vector4(0.42f, 0.055f, 0.075f, 1), new Vector4(0.055f, 0.065f, 0.15f, 1), new Vector4(0.42f, 0.39f, 0.36f, 1), new Vector4(0.030f, 0.030f, 0.036f, 1),
            new Vector4(0.62f, 0.60f, 0.57f, 1), new Vector4(0.10f, 0.20f, 0.19f, 1), new Vector4(0.24f, 0.24f, 0.27f, 1), new Vector4(0.30f, 0.18f, 0.09f, 1) };

        public Traffic(Movers movers, Transform root)
        {
            m = movers; _level = new int[m.kind.Count];
            _paint = Looks.Make("Car"); _paint.enableInstancing = true; _shade = Looks.Make("Under"); _shade.enableInstancing = true;
            Mesh[,] cars = Wheels.Cars();
            for (int k = 0; k < 5; k++)
            {
                _under[k] = Wheels.Under((Movers.Kind)k); _shadeAt[k] = new List<Matrix4x4>(128);
                for (int q = 0; q < LEVELS; q++) { int at = k * LEVELS + q; _mesh[at] = cars[k, q]; _at[at] = new List<Matrix4x4>(64); _tint[at] = new List<Vector4>(256); }
            }
            Material train = Looks.Make("Car"); train.SetFloat("_Inside", 1f); train.SetVector("_Tint", new Vector4(1, 1, 1, 1));
            Material pane = Looks.Make("Pane");
            Mesh body = Wheels.TrainCar(), shut = Wheels.TrainCar(true), glass = Wheels.TrainGlass(), leaf = Wheels.TrainDoor();
            for (int k = 0; k < _cars.Length; k++)
            {
                _cars[k] = Looks.Put("Train " + (k / Movers.Rail.CARS + 1) + " car " + (k % Movers.Rail.CARS + 1), root, body, train).transform; _whole[k] = _cars[k].GetComponent<MeshRenderer>();
                _pane[k] = Looks.Put("Glass", _cars[k], glass, pane).GetComponent<MeshRenderer>(); _shut[k] = Looks.Put("Far", _cars[k], shut, train).GetComponent<MeshRenderer>(); _shut[k].enabled = false;
                for (int d = 0; d < 8; d++) { _doors[k * 8 + d] = Looks.Put("Door " + d, _cars[k], leaf, train).transform; _leaf[k * 8 + d] = _doors[k * 8 + d].GetComponent<MeshRenderer>(); }
            }
        }

        public static Vector4 PaintOf(Movers.Kind kind, float rnd)
        {
            if (kind == Movers.Kind.Cab) return new Vector4(0.78f, 0.40f, 0.035f, 1);
            if (kind == Movers.Kind.Bus) return new Vector4(0.10f, 0.33f, 0.35f, 1);
            return Paints[(int)(rnd * 977f) % Paints.Length];
        }

        /// Which level to draw at this distance. A car keeps the one it has until it is well past the line, so none flickers on it.
        public static int Level(int now, float dist)
        {
            while (now < LEVELS - 1 && dist > Reach[now] * 1.06f) now++;
            while (now > 0 && dist < Reach[now - 1] * 0.94f) now--;
            return now;
        }

        /// eye and look in game space.
        public void Draw(Vector3 eye, Vector3 look)
        {
            for (int k = 0; k < _at.Length; k++) { _at[k].Clear(); _tint[k].Clear(); }
            for (int k = 0; k < 5; k++) _shadeAt[k].Clear();
            for (int i = 0; i < m.kind.Count; i++)
            {
                Vector3 at = m.Origin(i), d = at - eye;
                float dist = G.Len(d);
                if (dist > FAR || (dist > 16f && G.Dot(d, look) < dist * 0.25f)) continue;       // behind you
                if (dist > 12f && !Sight.Sees(at, 6.5f, 3.6f)) continue;                            // behind a building
                Movers.Lane l = m.lanes[m.laneOf[i]];
                int k = (int)m.kind[i], turn = l.axis == 0 ? (l.dir < 0f ? 0 : 1) : (l.dir > 0f ? 2 : 3);
                Matrix4x4 pose = Matrix4x4.TRS(U.Pos(at), Turns[turn], Vector3.one);
                Vector4 tint = PaintOf(m.kind[i], m.tint[i]);
                int level = _level[i] = Level(_level[i], dist / Sight.Detail);
                _at[k * LEVELS + level].Add(pose); _tint[k * LEVELS + level].Add(tint); _shadeAt[k].Add(pose);
            }
            for (int k = 0; k < _at.Length; k++) Send(_paint, _mesh[k], _at[k], _tint[k]);
            for (int k = 0; k < 5; k++) Send(_shade, _under[k], _shadeAt[k], null);

            for (int k = 0; k < _cars.Length; k++)
            {
                Vector3 mid = m.rail.Origin(k, 0f); float dist = G.Dist(mid, eye); int show = !Sight.Sees(mid - new Vector3(10f, 1f, 10f), mid + new Vector3(10f, 5f, 10f)) ? 2 : dist > (_shown[k] == 1 ? 85f : 92f) * Sight.Detail ? 1 : 0;
                if (show != _shown[k])
                {
                    _shown[k] = show; _whole[k].enabled = _pane[k].enabled = show == 0; _shut[k].enabled = show == 1;
                    for (int d = 0; d < 8; d++) _leaf[k * 8 + d].enabled = show == 0;
                }
                if (show == 2) continue;
                _cars[k].localPosition = U.Pos(mid);
                if (show == 1) continue;
                float open = m.rail.doors[k / Movers.Rail.CARS] * (Movers.Rail.DOOR_W - 0.06f);
                for (int d = 0; d < 8; d++)
                {
                    float x = (d & 1) == 0 ? -1.41f : 1.41f, z = (d & 2) == 0 ? -Movers.Rail.DOOR : Movers.Rail.DOOR;
                    bool back = (d & 4) == 0;
                    _doors[k * 8 + d].localPosition = U.Pos(new Vector3(x, 0, back ? z - Movers.Rail.DOOR_W - open : z + open));
                }
            }
        }

        void Send(Material mat, Mesh mesh, List<Matrix4x4> at, List<Vector4> tint)
        {
            if (at.Count == 0) return;
            _block.Clear();
            if (tint != null)
            {
                tint.Capacity = Mathf.Max(tint.Capacity, 256);
                while (tint.Count < 256) tint.Add(Vector4.zero);          // an array keeps the size it was first given
                _block.SetVectorArray(Tint, tint);
            }
            var rp = new RenderParams(mat) { matProps = tint != null ? _block : null, worldBounds = new Bounds(Vector3.zero, Vector3.one * 3000f), shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false };
            Graphics.RenderMeshInstanced(rp, mesh, 0, at, Mathf.Min(at.Count, 256));
        }
    }
}
