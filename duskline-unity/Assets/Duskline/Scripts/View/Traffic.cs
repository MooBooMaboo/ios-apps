using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// Draws the cars and trains where Movers says they are.
    public class Traffic
    {
        const float NEAR = 130f, FAR = 620f;
        readonly Movers m;
        readonly Mesh[] _near = new Mesh[5], _far = new Mesh[5];
        readonly Material _paint;
        readonly List<Matrix4x4>[] _nearAt = new List<Matrix4x4>[5], _farAt = new List<Matrix4x4>[5];
        readonly List<Vector4>[] _nearTint = new List<Vector4>[5], _farTint = new List<Vector4>[5];
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        readonly Transform[] _cars = new Transform[Movers.Rail.CARS * 2];
        readonly Transform[] _doors = new Transform[Movers.Rail.CARS * 2 * 8];
        static readonly int Tint = Shader.PropertyToID("_Tint");
        static readonly Quaternion[] Turns = { U.Rot(Basis.Identity), U.Rot(new Basis(G.Up, Mathf.PI)), U.Rot(new Basis(G.Up, -Mathf.PI / 2f)), U.Rot(new Basis(G.Up, Mathf.PI / 2f)) };

        static readonly Vector4[] Paints = {
            new Vector4(0.42f, 0.055f, 0.075f, 1), new Vector4(0.055f, 0.065f, 0.15f, 1), new Vector4(0.42f, 0.39f, 0.36f, 1), new Vector4(0.030f, 0.030f, 0.036f, 1),
            new Vector4(0.62f, 0.60f, 0.57f, 1), new Vector4(0.10f, 0.20f, 0.19f, 1), new Vector4(0.24f, 0.24f, 0.27f, 1), new Vector4(0.30f, 0.18f, 0.09f, 1) };

        public Traffic(Movers movers, Transform root)
        {
            m = movers;
            _paint = Looks.Make("Car"); _paint.enableInstancing = true;
            for (int k = 0; k < 5; k++)
            {
                _near[k] = Wheels.Car((Movers.Kind)k); _far[k] = Wheels.CarFar((Movers.Kind)k);
                _nearAt[k] = new List<Matrix4x4>(64); _farAt[k] = new List<Matrix4x4>(256); _nearTint[k] = new List<Vector4>(64); _farTint[k] = new List<Vector4>(256);
            }
            Material train = Looks.Make("Car"); train.SetFloat("_Inside", 1f); train.SetVector("_Tint", new Vector4(1, 1, 1, 1));
            Material pane = Looks.Make("Pane");
            Mesh body = Wheels.TrainCar(), glass = Wheels.TrainGlass(), leaf = Wheels.TrainDoor();
            for (int k = 0; k < _cars.Length; k++)
            {
                _cars[k] = Looks.Put("Train " + (k / Movers.Rail.CARS + 1) + " car " + (k % Movers.Rail.CARS + 1), root, body, train).transform;
                Looks.Put("Glass", _cars[k], glass, pane);
                for (int d = 0; d < 8; d++) _doors[k * 8 + d] = Looks.Put("Door " + d, _cars[k], leaf, train).transform;
            }
        }

        public static Vector4 PaintOf(Movers.Kind kind, float rnd)
        {
            if (kind == Movers.Kind.Cab) return new Vector4(0.78f, 0.40f, 0.035f, 1);
            if (kind == Movers.Kind.Bus) return new Vector4(0.10f, 0.33f, 0.35f, 1);
            return Paints[(int)(rnd * 977f) % Paints.Length];
        }

        /// eye and look in game space.
        public void Draw(Vector3 eye, Vector3 look)
        {
            for (int k = 0; k < 5; k++) { _nearAt[k].Clear(); _farAt[k].Clear(); _nearTint[k].Clear(); _farTint[k].Clear(); }
            for (int i = 0; i < m.kind.Count; i++)
            {
                Vector3 at = m.Origin(i), d = at - eye;
                float dist = G.Len(d);
                if (dist > FAR || (dist > 16f && G.Dot(d, look) < dist * 0.25f)) continue;       // behind you
                Movers.Lane l = m.lanes[m.laneOf[i]];
                int k = (int)m.kind[i], turn = l.axis == 0 ? (l.dir < 0f ? 0 : 1) : (l.dir > 0f ? 2 : 3);
                Matrix4x4 pose = Matrix4x4.TRS(U.Pos(at), Turns[turn], Vector3.one);
                Vector4 tint = PaintOf(m.kind[i], m.tint[i]);
                if (dist < NEAR) { _nearAt[k].Add(pose); _nearTint[k].Add(tint); } else { _farAt[k].Add(pose); _farTint[k].Add(tint); }
            }
            for (int k = 0; k < 5; k++) { Send(_near[k], _nearAt[k], _nearTint[k]); Send(_far[k], _farAt[k], _farTint[k]); }

            for (int k = 0; k < _cars.Length; k++)
            {
                _cars[k].localPosition = U.Pos(m.rail.Origin(k, 0f));
                float open = m.rail.doors[k / Movers.Rail.CARS] * (Movers.Rail.DOOR_W - 0.06f);
                for (int d = 0; d < 8; d++)
                {
                    float x = (d & 1) == 0 ? -1.41f : 1.41f, z = (d & 2) == 0 ? -Movers.Rail.DOOR : Movers.Rail.DOOR;
                    bool back = (d & 4) == 0;
                    _doors[k * 8 + d].localPosition = U.Pos(new Vector3(x, 0, back ? z - Movers.Rail.DOOR_W - open : z + open));
                }
            }
        }

        void Send(Mesh mesh, List<Matrix4x4> at, List<Vector4> tint)
        {
            if (at.Count == 0) return;
            _block.Clear();
            tint.Capacity = Mathf.Max(tint.Capacity, 256);
            while (tint.Count < 256) tint.Add(Vector4.zero);              // an array keeps the size it was first given
            _block.SetVectorArray(Tint, tint);
            var rp = new RenderParams(_paint) { matProps = _block, worldBounds = new Bounds(Vector3.zero, Vector3.one * 3000f), shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false };
            Graphics.RenderMeshInstanced(rp, mesh, 0, at, Mathf.Min(at.Count, 256));
        }
    }
}
