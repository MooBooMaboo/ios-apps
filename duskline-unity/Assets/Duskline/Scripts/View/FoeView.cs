using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// One of the Night Crew as you see them: skin and clothes over the joints of Core/Flesh.
    /// Bones and shapes come from Tools/build_foes.py, in its space: +Y up, -Z forwards, metres.
    public class FoeView
    {
        const int HIPS = 0, SPINE = 1, CHEST = 2, NECK = 3, HEAD = 4, ARM = 5, FORE = 7, THIGH = 9, SHIN = 11, FOOT = 13;      // left; right is one more
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public readonly Foe foe; public Vector3 hilt, tip; public Transform shade;          // of what they hold, for the light on it; and the dark under their feet
        readonly Pack _pack; readonly GameObject _go; readonly Transform _root; readonly Transform[] _rotor; Transform _gear; readonly GameObject _bound, _hobble; readonly List<Transform> _globs = new List<Transform>(); readonly Mesh _web; readonly Material _mat;
        readonly Vector3[] _rest; readonly Transform _splat; Vector3 _was, _vel; float _phase, _time, _twist, _bend, _lookYaw, _lookPitch; bool _fresh = true;

        // --- colours --------------------------------------------------------------------------------------------------------

        // mask skin coat legs boots gloves vest accent metal dark glow web
        static Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);
        static Color[] Wears(FoeKind k)
        {
            Color coat = C(0.62f, 0.20f, 0.17f), legs = C(0.20f, 0.19f, 0.27f), vest = C(0.27f, 0.27f, 0.35f), accent = C(0.95f, 0.55f, 0.20f);
            switch (k)
            {
                case FoeKind.Gunner: coat = C(0.27f, 0.36f, 0.29f); accent = C(0.95f, 0.72f, 0.16f); break;
                case FoeKind.Cutter: coat = C(0.13f, 0.13f, 0.17f); legs = C(0.24f, 0.20f, 0.31f); accent = C(0.16f, 0.88f, 0.68f); break;
                case FoeKind.Shield: coat = C(0.20f, 0.27f, 0.50f); vest = C(0.23f, 0.27f, 0.40f); accent = C(0.30f, 0.62f, 1.0f); break;
                case FoeKind.Spotter: coat = C(0.38f, 0.25f, 0.50f); accent = C(0.95f, 0.22f, 0.28f); break;
                case FoeKind.Loader: coat = C(0.42f, 0.36f, 0.30f); accent = C(0.98f, 0.60f, 0.12f); vest = C(0.30f, 0.29f, 0.33f); break;
                case FoeKind.Baton: coat = C(0.62f, 0.80f, 0.10f); legs = C(0.05f, 0.05f, 0.07f); accent = C(0.45f, 0.80f, 1.0f); break;
                case FoeKind.Drone: vest = C(0.30f, 0.30f, 0.40f); accent = C(0.95f, 0.30f, 0.34f); break;
            }
            Color glow = accent * 0.9f; glow.a = 0.1f;                                                                   // below 0.2 the shader reads it as a lamp
            return new[] { C(0.12f, 0.11f, 0.16f), C(0.66f, 0.45f, 0.36f), coat, legs, C(0.13f, 0.12f, 0.15f), C(0.16f, 0.15f, 0.20f), vest, accent, C(0.52f, 0.53f, 0.60f), C(0.10f, 0.10f, 0.13f), glow, C(0.93f, 0.94f, 0.98f) };
        }

        static readonly Dictionary<string, Mesh> _dressed = new Dictionary<string, Mesh>();
        /// The model says which part of the outfit a point is and how much sky it sees; who wears it says the colour.
        static Mesh Dress(Pack pack, string name, FoeKind k)
        {
            string key = name + k; if (_dressed.TryGetValue(key, out Mesh m) && m != null) return m;
            Mesh from = pack.meshes[name]; m = Object.Instantiate(from); m.name = key; var uv = new List<Vector2>(); var c = new List<Color>(); from.GetUVs(0, uv); from.GetColors(c); Color[] wears = Wears(k);
            for (int q = 0; q < c.Count; q++) { Color p = wears[Mathf.Min((int)(uv[q].x * 16f), wears.Length - 1)]; float sky = p.a < 0.5f ? 1f : c[q].r; c[q] = new Color(p.r * sky, p.g * sky, p.b * sky, p.a); uv[q] = new Vector2(0f, uv[q].y); }
            m.SetColors(c); m.SetUVs(0, uv); return _dressed[key] = m;
        }

        static Pack _shared; static readonly Dictionary<string, Material> _cloth = new Dictionary<string, Material>();
        /// People and the loader's helmet have pictures of their own; everything they carry shares one.
        /// What they wear: the two cloths of each kind as they were painted, how near a colour has to be, how bright it may be, and what else they come in (0: as painted). Not the big one: there is only one of him.
        static readonly Dictionary<string, (int key, float near, float most, int[] dye)[]> Wardrobe = new Dictionary<string, (int, float, float, int[])[]> {
            { "Runner", new[] { (0xC83730, 0.975f, 1f, new[] { 0, 0xE0A62A, 0x2A86A8, 0x3F8F4E, 0xD8D6CE, 0x7C46B0, 0xE2701E, 0x3A3D46 }), (0x40434E, 0.965f, 0.09f, new[] { 0, 0x23242A, 0x7A6B52, 0x2C3A66, 0x3A3D46, 0x565A3C, 0x23242A, 0x6A2A2E }) } },
            { "Baton", new[] { (0xC83730, 0.975f, 1f, new[] { 0xC9F01E }), (0x40434E, 0.965f, 0.09f, new[] { 0x17181C }) } },
            { "Cutter", new[] { (0x30B096, 0.95f, 1f, new[] { 0, 0xF0428E, 0xFF8A1E, 0x9EE03A, 0x4AA2FF }), (0x443C4E, 0.985f, 0.09f, new[] { 0, 0x2A3350, 0x5E2A2C, 0x3C4434, 0x6E6250 }) } },
            { "Gunner", new[] { (0x3C4B2D, 0.985f, 0.12f, new[] { 0, 0x4A5A78, 0x8E6E44, 0x6E2C2A }), (0x645C48, 0.985f, 0.16f, new[] { 0, 0x4C525E, 0x6C5236, 0x3E3A3C }) } },
            { "Shield", new[] { (0x2D3A5F, 0.955f, 0.16f, new[] { 0, 0x6A2226, 0x34363C, 0x2C5A3E, 0x7C7F84 }) } },
            { "Spotter", new[] { (0x553773, 0.955f, 0.20f, new[] { 0, 0x2E6E5A, 0x8C2844, 0x4A6A94, 0x8A7448 }) } } };
        static Vector4 Hue(int c) { float L(int s) => Mathf.Pow((c >> s & 255) / 255f, 2.2f); return new Vector4(L(16), L(8), L(0), 0f); }
        static void Dye(Material m, string slot, (int key, float near, float most, int[] dye) w, int look)
        {
            int to = w.dye[look % w.dye.Length]; if (to == 0) return; Vector4 k = Hue(w.key), d = Hue(to); float l = Mathf.Sqrt(k.x * k.x + k.y * k.y + k.z * k.z), lum = 0.3f * k.x + 0.59f * k.y + 0.11f * k.z;
            m.SetVector("_Key" + slot, new Vector4(k.x / l, k.y / l, k.z / l, w.near)); m.SetVector("_Dye" + slot, new Vector4(d.x / lum, d.y / lum, d.z / lum, w.most));
        }

        static Material Cloth(string name, int look = 0)
        {
            var wear = Wardrobe.TryGetValue(name, out var all) ? all : null; look = wear == null ? 0 : look % wear[0].dye.Length; string which = name + look;
            if (_cloth.TryGetValue(which, out Material m) && m != null) return m; m = Looks.Make("Foe"); string at = "Textures/foe_" + (name == "Baton" ? "runner" : name.ToLowerInvariant()); if (wear != null) { Dye(m, "A", wear[0], look); if (wear.Length > 1) Dye(m, "B", wear[1], look); }
            m.SetTexture("_AlbedoTex", Resources.Load<Texture2D>(at + "_albedo")); m.SetTexture("_NormalTex", Resources.Load<Texture2D>(at + "_normal")); return _cloth[which] = m;
        }
        /// Something out of the same box: a pistol on the ground, a crate.
        public static Transform Shape(string name, FoeKind k, Transform parent, Material mat)
        {
            if (_shared == null || _shared.meshes.Count == 0 || _shared.meshes["crate"] == null) _shared = new Pack("foe");
            if (name == "baton")
            {
                if (_stick == null) { Color grip = C(0.05f, 0.05f, 0.06f), steel = C(0.34f, 0.36f, 0.40f), live = C(0.05f, 0.22f, 0.75f, 0.35f); _stick = new MeshKit().Rod(V(0, 0, 0.10f), V(0, 0, -0.10f), 0.021f, 0.021f, grip, 8).Rod(V(0, 0, -0.10f), V(0, 0, -0.50f), 0.016f, 0.016f, steel, 8).Rod(V(0, 0, -0.50f), V(0, 0, -0.62f), 0.020f, 0.020f, live, 8).Rod(V(0, 0, -0.36f), V(0, 0, -0.39f), 0.021f, 0.021f, live, 8).Done("Baton"); }
                return Looks.Put(name, parent, _stick, mat).transform;
            }
            if (name == "brick") return Looks.Put(name, parent, _brick != null ? _brick : _brick = new MeshKit().Span(V(-0.105f, -0.035f, -0.05f), V(0.105f, 0.035f, 0.05f), C(0.46f, 0.17f, 0.10f), 0.006f).Done("Brick"), mat).transform;
            if (name == "bottle") { Color glass = C(0.05f, 0.24f, 0.11f); return Looks.Put(name, parent, _bottle != null ? _bottle : _bottle = new MeshKit().Rod(V(0, -0.13f, 0), V(0, 0.04f, 0), 0.036f, 0.036f, glass, 10).Rod(V(0, 0.04f, 0), V(0, 0.08f, 0), 0.036f, 0.014f, glass, 10, false).Rod(V(0, 0.08f, 0), V(0, 0.15f, 0), 0.014f, 0.014f, glass, 8).Done("Bottle"), mat).transform; }
            bool plain = name == "rotor" || name == "bound" || name == "hobble"; return Looks.Put(name, parent, plain ? Dress(_shared, name, k) : _shared.meshes[name], plain ? mat : Cloth(name == "helm" ? name : "gear")).transform;
        }
        static Mesh _stick, _brick, _bottle;
        public static string Carries(FoeKind k) => k == FoeKind.Baton ? "baton" : k == FoeKind.Gunner ? "pistol" : k == FoeKind.Spotter ? "rifle" : k == FoeKind.Cutter ? "blade" : k == FoeKind.Shield ? "riot" : "";
        /// What comes off them when they lose it.
        public static string Drops(FoeKind k) => k == FoeKind.Loader ? "helm" : Carries(k);

        public FoeView(Foe f, Transform parent, Material mat, Mesh web)
        {
            foe = f; _web = web; _mat = mat; _go = new GameObject(f.kind.ToString()); _root = _go.transform; _root.SetParent(parent, false); _root.localScale = Vector3.one * f.Scale; _pack = new Pack("foe");
            _rest = new Vector3[_pack.bones.Count]; for (int k = 0; k < _rest.Length; k++) _rest[k] = _pack.bones[k].at;
            if (f.Flies)
            {
                Shape("Drone", f.kind, _root, mat); _rotor = new Transform[4];
                for (int k = 0; k < 4; k++) { _rotor[k] = Shape("rotor", f.kind, _root, mat); _rotor[k].localPosition = U.Pos(V(k % 2 == 0 ? -0.27f : 0.27f, 0.078f, k < 2 ? -0.25f : 0.25f)); }
                return;
            }
            _pack.Rig(_root); string name = f.kind.ToString(); _pack.Put(f.kind == FoeKind.Baton ? "Runner" : name, _root, Cloth(name, f.id));
            if (Drops(f.kind) != "") _gear = Shape(Drops(f.kind), f.kind, f.kind == FoeKind.Loader ? _pack.bones[HEAD].t : _root, mat);
            _bound = Shape("bound", f.kind, _pack.bones[CHEST].t, mat).gameObject; _bound.transform.localPosition = U.Pos(_rest[CHEST] * -1f); _hobble = Shape("hobble", f.kind, _root, mat).gameObject;
            _splat = Looks.Put("Splat", _root, web, mat).transform;
        }

        public void Gone() { Object.Destroy(_go); }

        // --- bones -----------------------------------------------------------------------------------------------------------

        void Put(int bone, in Basis b, Vector3 at) { Transform t = _pack.bones[bone].t; t.localPosition = U.Pos(at); t.localRotation = U.Rot(b); }

        static Basis Along(Vector3 y, Vector3 pole) { y = G.Norm(y); Vector3 z = pole - y * G.Dot(pole, y); z = G.Dot(z, z) < 1e-6f ? G.Norm(G.Cross(y, V(0.3f, 0.1f, 1f))) : G.Norm(z); return new Basis(G.Cross(y, z), y, z); }

        /// Two bones through the joints a, m and b. Where the limb is nearly straight, pole says which way it would bend.
        void Limb(int upper, int lower, Vector3 a, Vector3 m, Vector3 b, Vector3 rest1, Vector3 rest2, Vector3 restPole, Vector3 pole)
        {
            Vector3 d = G.Norm(b - a), o = m - a; o -= d * G.Dot(o, d); pole = G.Norm(G.Lerp(pole, G.Norm(o), Mathf.Clamp01(G.Len(o) * 25f)));
            Put(upper, Along(m - a, pole) * Along(rest1, restPole).Inverse(), a); Put(lower, Along(b - m, pole) * Along(rest2, restPole).Inverse(), m);
        }

        /// The body is where its joints are: nothing here moves by itself.
        public void Update(float dt, Vector3 head)
        {
            Foe f = foe; _time += dt; float scale = f.Scale, step = Mathf.Max(dt, 1e-4f); if (_fresh) _was = f.pos;
            _vel = Vector3.Lerp(_vel, (f.pos - _was) / step, dt > 0f ? G.Ease(dt, 14f) : 0f); _was = f.pos; var face = new Basis(G.Up, f.yaw);
            if (f.Flies) { Hover(dt, face, head); _fresh = false; return; }
            Vector3 root = f.body.Middle; U.PutLocal(_root, new Xform(face, root)); Vector3 L(int k) => face.Undo(f.body.p[k] - root) / scale;
            Vector3 hl = L(Flesh.HIP), hr = L(Flesh.HIP + 1), sl = L(Flesh.SHO), sr = L(Flesh.SHO + 1), hm = (hl + hr) * 0.5f, sm = (sl + sr) * 0.5f, up = G.Norm(sm - hm);
            Basis Square(Vector3 x) { x = G.Norm(x); Vector3 z = G.Norm(G.Cross(x, up)); return new Basis(x, G.Cross(z, x), z); }
            Basis hip = Square(hr - hl), top = Square(sr - sl), low = Basis.Slerp(hip, top, 0.45f); Vector3 rh = (_rest[THIGH] + _rest[THIGH + 1]) * 0.5f, rs = (_rest[ARM] + _rest[ARM + 1]) * 0.5f;
            Vector3 pel = hm + hip * (_rest[HIPS] - rh), chest = sm + top * (_rest[CHEST] - rs), neck = chest + top * (_rest[NECK] - _rest[CHEST]);
            Put(HIPS, hip, pel); Put(SPINE, low, Vector3.Lerp(pel + hip * (_rest[SPINE] - _rest[HIPS]), chest + top * (_rest[SPINE] - _rest[CHEST]), 0.45f)); Put(CHEST, top, chest);

            // The head: carried by the neck, and turned to you while they can see and stand.
            Vector3 hd = L(Flesh.HEAD) - neck; var nod = new Basis(G.Arc(G.Norm(top * (Flesh.Rest[Flesh.HEAD] - _rest[NECK])), G.Norm(hd))); Basis lean = nod * top; Vector3 see = lean.Undo(face.Undo(head - root) / scale - neck);
            bool watch = f.Up && f.rise > 0.6f; float yaw = watch ? Mathf.Clamp(Mathf.Atan2(-see.x, -see.z), -1.2f, 1.2f) : 0f, pitch = watch ? Mathf.Clamp(Mathf.Atan2(see.y - 0.1f, G.Flat(see)), -0.6f, 0.7f) : 0f;
            _lookYaw = Mathf.Lerp(_lookYaw, yaw, G.Ease(step, 9f)); _lookPitch = Mathf.Lerp(_lookPitch, pitch, G.Ease(step, 9f)); float eyes = !f.Up ? 0f : G.Smooth(0.35f, 1f, f.body.firm[Flesh.HEAD]), wrench = G.Len(f.body.turn);              // nobody keeps looking at you while their head snaps back
            Basis gaze = lean * new Basis(G.Up, _lookYaw * eyes) * new Basis(G.Right, _lookPitch * eyes); if (wrench > 1e-3f) gaze = new Basis(face.Undo(f.body.turn) / wrench, wrench) * gaze; Basis half = Basis.Slerp(top, gaze, 0.5f);
            Put(NECK, half, neck); Put(HEAD, gaze, neck + half * (_rest[HEAD] - _rest[NECK]));

            for (int k = 0; k < 2; k++)
            {
                float m = k == 0 ? -1f : 1f; Vector3 ankle = L(Flesh.FOOT + k), knee = L(Flesh.KNEE + k), rest = _rest[FORE + k] - _rest[ARM + k];
                Limb(THIGH + k, SHIN + k, L(Flesh.HIP + k), knee, ankle, _rest[SHIN + k] - _rest[THIGH + k], _rest[FOOT + k] - _rest[SHIN + k], V(0, 0, -1), hip.z * -1f);
                Basis flat = new Basis(G.Up, m * -0.18f) * new Basis(G.Right, f.stance.tip[k]), hang = Along(knee - ankle, hip.z) * new Basis(G.Right, -0.5f); _flat = Mathf.MoveTowards(_flat, f.Up && f.rise > 0.5f ? 1f : 0f, step * 3f);
                Put(FOOT + k, Basis.Slerp(hang, flat, _flat), ankle); Limb(ARM + k, FORE + k, L(Flesh.SHO + k), L(Flesh.ELB + k), L(Flesh.FIST + k), rest, rest, V(0, 0, 1), top.z);
            }

            if (_gear != null)
            {
                if (_gear.gameObject.activeSelf != f.gear) _gear.gameObject.SetActive(f.gear);
                if (f.gear && f.kind != FoeKind.Loader)                 // his helmet goes where his head goes
                {
                    bool act = f.Attacking || (f.mood == Mood.Rest && f.t < 0.16f), shield = f.kind == FoeKind.Shield; Vector3 g = L(shield ? Flesh.FIST : Flesh.FIST + 1), z;
                    if (act && f.move == Move.Shoot) z = face.Undo(f.aim - f.body.p[Flesh.FIST + 1]); else if (act && f.move == Move.Straight && (f.kind == FoeKind.Cutter || f.kind == FoeKind.Baton)) z = face.Undo((f.mood == Mood.Wind ? f.aim : f.fist + f.Ahead) - f.body.p[Flesh.FIST + 1]); else if (act && f.move == Move.Slash) { z = face.Undo(f.fist - f.pos); z.y = 0f; }
                    else z = shield ? V(0, 0.9f * f.high, -1f + 0.58f * f.high) : top * (f.kind == FoeKind.Cutter ? V(-0.25f, 0.75f, -0.6f) : f.kind == FoeKind.Baton ? V(-0.35f, 0.65f, -0.7f) : f.kind == FoeKind.Spotter ? V(-0.35f, -0.25f, -0.9f) : V(-0.1f, -0.75f, -0.65f));
                    if (shield) { z = f.Up ? z : top * z; g += z * 0.06f; } else if (f.real) z = face.Undo(f.stick);          // it hangs on his wrist
                    if (f.kind == FoeKind.Cutter && !act && f.Up && !f.real) { Vector3 arm = G.Norm(g - L(Flesh.SHO + 1)); z = G.Lerp(G.Norm(z), arm, G.Smooth(0.75f, 0.95f, arm.z * -1f)); }          // an arm held out points the sword too
                    z = G.Norm(z) * -1f; Vector3 u = Mathf.Abs(z.y) > 0.95f ? V(0, 0, -1) : G.Up, x = G.Norm(G.Cross(u, z)); U.PutLocal(_gear, new Xform(new Basis(x, G.Cross(z, x), z), g)); hilt = root + face * (g * scale); tip = root + face * ((g - z * (f.kind == FoeKind.Baton ? 0.60f : 0.72f)) * scale);
                }
            }
            bool tied = f.body.tied, roped = f.body.roped; if (_bound.activeSelf != tied) _bound.SetActive(tied); if (_hobble.activeSelf != roped) _hobble.SetActive(roped);
            if (roped) { Vector3 a = (L(Flesh.FOOT) + L(Flesh.FOOT + 1)) * 0.5f, b = (L(Flesh.KNEE) + L(Flesh.KNEE + 1)) * 0.5f; Basis way = Along(b - a, hip.z); U.PutLocal(_hobble.transform, new Xform(way, a - way.y * 0.073f)); }
            // Every bullet stays where it hit, until they tear loose.
            for (int k = 0; k < Mathf.Max(f.globs.Count, _globs.Count); k++)
            {
                if (k == _globs.Count) { Transform t = Looks.Put("Glob", _root, _web, _mat).transform; _globs.Add(t); }
                bool there = k < f.globs.Count; if (_globs[k].gameObject.activeSelf != there) _globs[k].gameObject.SetActive(there); if (!there) continue;
                Glob b = f.globs[k]; U.PutLocal(_globs[k], new Xform(new Basis(G.Arc(G.Up, G.Norm(b.off))), L(b.joint) + b.off * 0.115f)); _globs[k].localScale = Vector3.one * (0.22f * b.size);
            }
            if (_splat.gameObject.activeSelf != f.body.stuck) _splat.gameObject.SetActive(f.body.stuck);
            if (f.body.stuck) { Vector3 n = face.Undo(f.from); U.PutLocal(_splat, new Xform(new Basis(G.Arc(G.Up, n)), n * 0.14f)); _splat.localScale = Vector3.one * 0.85f; }
            _fresh = false;
        }
        float _flat = 1f;

        void Hover(float dt, in Basis face, Vector3 head)
        {
            Foe f = foe; bool live = f.Up; Vector3 v = face.Undo(_vel);
            _bend = Mathf.Lerp(_bend, live ? Mathf.Clamp(v.z * 0.05f, -0.5f, 0.5f) : 0f, G.Ease(dt, 6f)); _twist = Mathf.Lerp(_twist, live ? Mathf.Clamp(v.x * -0.05f, -0.5f, 0.5f) : 0f, G.Ease(dt, 6f));
            Vector3 d = head - f.pos; float pitch = live && f.mood != Mood.Stand ? Mathf.Clamp(Mathf.Atan2(d.y, G.Flat(d)), -0.5f, 0.3f) * 0.5f : 0f; if (f.mood == Mood.Air) _phase += dt * 9f; else if (!live) _phase = 0.35f;
            U.PutLocal(_root, new Xform(face * new Basis(G.Right, _bend + pitch) * new Basis(V(0, 0, 1), _twist + (live ? 0f : _phase)), f.pos + (live ? V(0, 0.03f * Mathf.Sin(_time * 3f), 0) : V(0, -0.20f, 0))));
            if (f.mood != Mood.Out) for (int k = 0; k < 4; k++) _rotor[k].localRotation = Quaternion.Euler(0, _time * (k % 3 == 0 ? 2900f : -2900f), 0);
        }
    }

    /// Everybody in the fight, what flies about in it, and the sparks.
    public class FightView
    {
        readonly Transform _root; readonly Material _mat, _dark; readonly Mesh _pool, _web, _rod, _ring, _ball; readonly List<FoeView> _foes = new List<FoeView>(); readonly Dictionary<Thing, Transform> _things = new Dictionary<Thing, Transform>();
        readonly List<Glow> _glows = new List<Glow>(); readonly List<(Vector3 at, float t, float size, Vector4 tint)> _sparks = new List<(Vector3, float, float, Vector4)>(); readonly List<(Vector3 at, float t, float wide)> _waves = new List<(Vector3, float, float)>(); readonly List<(Transform t, Material m)> _marks = new List<(Transform, Material)>(); int _used;
        static readonly Vector4 Red = new Vector4(1f, 0.16f, 0.22f, 0), White = new Vector4(1f, 0.92f, 0.80f, 0), Mint = new Vector4(0.3f, 1f, 0.75f, 0), Silk = new Vector4(0.8f, 0.85f, 1f, 0);
        class Glow { public GameObject go; public Material m; public MeshFilter f; }

        public FightView(Transform root)
        {
            _root = new GameObject("Fight").transform; _root.SetParent(root, false); _mat = Looks.Make("Prop"); _dark = Looks.Make("Contact");
            _pool = new Mesh { name = "Shade" }; _pool.SetVertices(new List<Vector3> { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1) }); _pool.SetUVs(0, new List<Vector2> { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) }); _pool.SetTriangles(new List<int> { 0, 1, 2, 0, 2, 3 }, 0); _pool.RecalculateBounds(); Pack.Shapes("web").TryGetValue("Web", out _web);
            _rod = new MeshKit().Rod(Vector3.zero, new Vector3(0, 1, 0), 0.5f, 0.5f, Color.white, 6).Done("Streak"); _ball = new MeshKit().Ball(Vector3.zero, Vector3.one, Color.white, 10, 6).Done("Spark");
            var k = new MeshKit(); const int N = 40; for (int i = 0; i < N; i++) { float a = i * G.Tau / N; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); k.Vert(d, G.Up, Color.white); k.Vert(d * 0.86f, G.Up, Color.white); }
            for (int i = 0; i < N; i++) { int a = i * 2, b = (i + 1) % N * 2; k.Tri(a, b, b + 1); k.Tri(a, b + 1, a + 1); } _ring = k.Done("Ring");
            // Marks, flat, seen from +z: x to your right, y up.
            var z = new Vector3(0, 0, 1); Vector3 On(float a, float r) => new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0);
            k = new MeshKit(); for (int i = 0; i < N; i++) k.Quad(Vector3.zero, On(i * G.Tau / N, 1f), On((i + 1) * G.Tau / N, 1f), Vector3.zero, Color.white, z); _disc = k.Done("Disc");
            k = new MeshKit(); for (int q = 0; q < 7; q++) for (int i = 0; i < 24; i++) { Vector3 P(int s, int r) { float a = s * G.Tau / 24, w = r / 7f; return new Vector3(Mathf.Cos(a) * w, w * w, Mathf.Sin(a) * w); } k.Quad(P(i, q), P(i + 1, q), P(i + 1, q + 1), P(i, q + 1), Color.white, G.Up); } _soft = k.Done("Soft");          // its height is how far from the middle: the light fades with it
            k = new MeshKit(); for (int s = -2; s <= 2; s++) { float a = Mathf.PI + s * 0.60f; k.Quad(On(a, 0.62f), On(a - 0.085f, 1.02f), On(a, s % 2 == 0 ? 1.75f : 1.55f), On(a + 0.085f, 1.02f), Color.white, z); }
            for (int i = 0; i < 16; i++) { float a = Mathf.PI * (0.5f + i / 16f), b = Mathf.PI * (0.5f + (i + 1) / 16f); k.Quad(On(a, 0.30f), On(a, 0.48f), On(b, 0.48f), On(b, 0.30f), Color.white, z); } _sun = k.Done("Sun");
            // Rings of light: a broad one, a finer one inside it and a bit of a third; the glow round them; and the one that says you can lunge.
            Mesh Rings(string name, params (float lo, float hi, float from, float to)[] bands) { var q = new MeshKit(); foreach ((float lo, float hi, float a0, float a1) in bands) { int n = Mathf.Max(3, Mathf.CeilToInt((a1 - a0) * 48f)); for (int i = 0; i < n; i++) { float a = (a0 + (a1 - a0) * i / n) * G.Tau, b = (a0 + (a1 - a0) * (i + 1) / n) * G.Tau; q.Quad(On(a, lo), On(a, hi), On(b, hi), On(b, lo), Color.white, z); } } return q.Done(name); }
            _gold = Rings("Gold", (0.84f, 1f, 0, 1), (0.73f, 0.775f, 0, 1), (0.64f, 0.665f, 0.05f, 0.36f), (0.64f, 0.665f, 0.55f, 0.84f));
            _ring2 = Rings("Closing", (0.93f, 1f, 0, 1)); _reticle = Rings("Reticle", (0.86f, 1f, 0.03f, 0.22f), (0.86f, 1f, 0.28f, 0.47f), (0.86f, 1f, 0.53f, 0.72f), (0.86f, 1f, 0.78f, 0.97f), (0.72f, 0.76f, 0, 1));
            k = new MeshKit(); float[] at_ = { 0.70f, 0.80f, 0.90f, 1.0f, 1.12f, 1.26f, 1.42f }; for (int q = 0; q + 1 < at_.Length; q++) for (int i = 0; i < N; i++) { Vector3 P(int s, float r) { float a = s * G.Tau / N, e = r < 0.95f ? (0.95f - r) / 0.25f : (r - 0.95f) / 0.47f; return new Vector3(Mathf.Cos(a) * r, e * e, Mathf.Sin(a) * r); } k.Quad(P(i, at_[q]), P(i + 1, at_[q]), P(i + 1, at_[q + 1]), P(i, at_[q + 1]), Color.white, G.Up); } _halo = k.Done("Halo");
            k = new MeshKit(); foreach (int s in new[] { -1, 1 }) k.Quad(new Vector3(-0.62f, s * 0.95f, 0), new Vector3(0.02f, s * 0.95f, 0), new Vector3(0.62f, 0, 0), new Vector3(-0.02f, 0, 0), Color.white, z); _chevron = k.Done("Chevron");
            // A closed left hand seen from the back of it, knuckles down: four fingers side by side and the thumb over them. Filled.
            (float x, float y, float w, float h)[] hand = { (-0.60f, -0.34f, 0.36f, 0.62f), (-0.21f, -0.44f, 0.36f, 0.72f), (0.18f, -0.44f, 0.36f, 0.72f), (0.55f, -0.36f, 0.34f, 0.62f), (-0.02f, 0.20f, 1.42f, 0.60f), (0.72f, 0.42f, 0.42f, 0.46f) };
            Vector3[] Round((float x, float y, float w, float h) b, float grow) { var p = new Vector3[16]; float c = Mathf.Min(b.w, b.h) * 0.36f, hw = b.w * 0.5f - c, hh = b.h * 0.5f - c; for (int i = 0; i < 16; i++) { float a = (i / 4 * 3 + i % 4) / 12f * G.Tau * 0.999f; a = (i / 4) * G.Tau / 4f + (i % 4) / 3f * G.Tau / 4f; int s = i / 4; p[i] = new Vector3(b.x + (s == 0 || s == 3 ? hw : -hw) + Mathf.Cos(a) * (c + grow), b.y + (s < 2 ? hh : -hh) + Mathf.Sin(a) * (c + grow), 0); } return p; }
            k = new MeshKit(); foreach (var b in hand) { Vector3[] p = Round(b, 0f); for (int i = 1; i + 1 < 16; i++) k.Quad(p[0], p[i], p[i + 1], p[0], Color.white, z); } _knuckles = k.Done("Knuckles");
            // What the string shows you, flat, seen from above: x the way it goes, and the height of a point is how dim it is there.
            k = new MeshKit(); const int SL = 18; int[] was = null; for (int i = 0; i <= SL; i++)
            {   // A stroke of a brush: thin where it starts, broad behind the point.
                float x = -1f + 2f * i / SL, w = x < 0.30f ? 0.03f + 0.17f * Mathf.Pow((x + 1f) / 1.30f, 1.6f) : x < 0.36f ? 0.44f : 0.44f * (1f - x) / 0.64f, bow = 0.16f * (1f - x * x), dim = x < 0.2f ? (0.2f - x) * 0.75f : 0f;
                var row = new int[3]; for (int q = 0; q < 3; q++) row[q] = k.Vert(new Vector3(x, dim * dim, bow + (q - 1) * w), G.Up, Color.white); if (was != null) for (int q = 0; q < 2; q++) { k.Tri(was[q], row[q], row[q + 1]); k.Tri(was[q], row[q + 1], was[q + 1]); } was = row;
            }
            _stroke = k.Done("Stroke");
            Mesh Star(string name, int n, float low, uint seed) { var q = new MeshKit(); var rnd = new City.Rng(seed); int mid = q.Vert(Vector3.zero, G.Up, Color.white), first = -1, last = -1; for (int i = 0; i < n * 2; i++) { float a = (i + (i % 2 == 0 ? 0.35f * ((float)rnd.Next() - 0.5f) : 0f)) * G.Tau / (n * 2), r = i % 2 == 0 ? 0.72f + 0.55f * (float)rnd.Next() : low; int p = q.Vert(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), G.Up, Color.white); if (last >= 0) q.Tri(mid, last, p); else first = p; last = p; } q.Tri(mid, last, first); return q.Done(name); }
            for (int i = 0; i < _star.Length; i++) _star[i] = Star("Star", 11 + i, 0.46f, (uint)(3 + i)); _nova = Star("Nova", 8, 0.36f, 9);
            // A web: eight threads and three rounds of it, hanging in between them. The plate is what lies behind it.
            k = new MeshKit(); void Thread(Vector3 a, Vector3 b, float w) { Vector3 u = G.Norm(b - a), n = new Vector3(-u.z, 0, u.x) * w; int p = k.Vert(a - n, G.Up, Color.white); k.Vert(a + n, G.Up, Color.white); k.Vert(b + n, G.Up, Color.white); k.Vert(b - n, G.Up, Color.white); k.Tri(p, p + 1, p + 2); k.Tri(p, p + 2, p + 3); }
            Vector3 Spoke(float i, float r) => new Vector3(Mathf.Cos(i * G.Tau / 8f) * r, 0, Mathf.Sin(i * G.Tau / 8f) * r); for (int i = 0; i < 8; i++) { Thread(Vector3.zero, Spoke(i, 1f), 0.028f); foreach (float r in new[] { 0.32f, 0.60f, 0.90f }) { Vector3 m = Spoke(i + 0.5f, r * 0.80f); Thread(Spoke(i, r), m, 0.026f); Thread(m, Spoke(i + 1, r), 0.026f); } } _net = k.Done("Net");
            k = new MeshKit(); int hub = k.Vert(Vector3.zero, G.Up, Color.white); for (int i = 0; i < 16; i++) k.Vert(Spoke(i * 0.5f, i % 2 == 0 ? 1f : 0.82f), G.Up, Color.white); for (int i = 0; i < 16; i++) k.Tri(hub, hub + 1 + i, hub + 1 + (i + 1) % 16); _plate = k.Done("Plate");
            // The little crooked lines round your head when something is about to happen.
            k = new MeshKit(); for (int s = -1; s <= 1; s++) { float a = s * 0.55f, l = s == 0 ? 0.80f : 0.62f; Vector3 u = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), n = new Vector3(-u.z, 0, u.x); int p0 = 0, p1 = 0; for (int i = 0; i <= 18; i++) { float q = i / 18f, w = 0.012f + 0.050f * Mathf.Sin(q * Mathf.PI); Vector3 p = u * (0.45f + l * q) + n * (0.085f * Mathf.Sin(q * 3f * G.Tau) * Mathf.Min(1f, q * 5f)); int a0 = k.Vert(p - n * w, G.Up, Color.white), a1 = k.Vert(p + n * w, G.Up, Color.white); if (i > 0) { k.Tri(p0, p1, a1); k.Tri(p0, a1, a0); } p0 = a0; p1 = a1; } } _sense = k.Done("Sense");
            for (int i = 0; i < 2; i++) { _ribbon[i] = new Mesh { name = "Trail" }; _ribbon[i].MarkDynamic(); _trailM[i] = Looks.Make("Additive"); _trail[i] = Looks.Put("Trail", _root, _ribbon[i], _trailM[i]); _trail[i].SetActive(false); }
        }

        Mesh _stroke, _nova, _sense, _net, _plate; readonly Mesh[] _star = new Mesh[3], _ribbon = new Mesh[2]; readonly Material[] _trailM = new Material[2]; readonly GameObject[] _trail = new GameObject[2];
        const int TAIL = 12; readonly Vector3[,] _swept = new Vector3[2, TAIL]; readonly float[,] _haste = new float[2, TAIL]; readonly float[] _quick = new float[2]; readonly List<Vector3> _pts = new List<Vector3>(); static readonly int[] _strip = Strip();
        static int[] Strip() { var t = new int[(TAIL - 1) * 6]; for (int k = 0; k < TAIL - 1; k++) { int a = k * 2, q = k * 6; t[q] = a; t[q + 1] = a + 1; t[q + 2] = a + 3; t[q + 3] = a; t[q + 4] = a + 3; t[q + 5] = a + 2; } return t; }

        /// How far you are into it: everything that lights up gets bigger with it. 0 to 1 at a dozen hits.
        static float Heat(Fight f) => Mathf.Clamp01((f.combo - 2) / 10f);
        /// Lies flat towards your eyes, x along the way it goes.
        static Quaternion Laid(Vector3 to, Vector3 d) { Vector3 x = G.Norm(to - d * G.Dot(to, d)); return U.Rot(new Basis(x, d, G.Cross(x, d))); }
        void Flat(Mesh m, Vector3 at, Quaternion turn, float size, Vector4 tint, float level, float fall = 0f, float thin = 1f) => Light(m, at, turn, new Vector3(size, 0.0001f, size * thin), tint, level, fall);

        /// He would go up with you now: two arrows over his head.
        void Lifts(Fight fight, Vector3 eye)
        {
            Foe f = fight.Riding; if (f == null) return; Vector3 c = f.Middle + G.Up * (0.98f * f.Scale), d = G.Norm(eye - c), x = G.Norm(G.Cross(G.Up, d)); Quaternion q = U.Rot(new Basis(G.Cross(d, x), x * -1f, d)); float s = 0.085f * f.Scale * Mathf.Clamp(0.7f + 0.35f * G.Dist(c, eye), 1f, 2f);
            for (int k = 0; k < 2; k++) { float w = Mathf.Repeat(_t * 1.8f + k * 0.5f, 1f); Vector3 at = c + G.Up * (s * (0.4f + 2.2f * w)); Light(_chevron, at - d * 0.006f, q, Vector3.one * (s * 1.22f), Ink, 1f); Light(_chevron, at, q, Vector3.one * s, Leaf, 0.7f + 0.5f * Mathf.Sin(w * Mathf.PI)); }
        }
        static readonly Vector4 Leaf = new Vector4(0.10f, 0.95f, 0.42f, 1);

        /// This is where your next one goes, square to your eyes, or the black layer ends up on top. A stroke: along it. A ring: straight in. The star: the end, any way you like.
        void Next(Fight fight, Vector3 eye)
        {
            Foe f = fight.Cue; if (f == null || fight.ask < 0.10f || !fight.Hinted) return; Vector3 d = G.Norm(eye - f.Middle), ahead = Flat(f.Middle - eye), side = new Vector3(-ahead.z, 0, ahead.x), c = fight.Front(f, !fight.low || fight.next == Swing.Last) + side * (fight.off < 0.35f ? 0.07f * Mathf.Sin(fight.off * 40f) * (1f - fight.off / 0.35f) : 0f); float far = G.Flat(f.Middle - eye), z = f.Scale * Mathf.Clamp(0.55f + 0.30f * far, 1f, 2.6f), t = fight.ask - 0.10f, pop = 1f + 0.35f * Mathf.Exp(-14f * t), beat = 1f + 0.05f * Mathf.Sin(t * 13f);
            if (fight.next == Swing.Last)
            {
                c = Clear(G.Lerp(c, fight.Front(f, false), 0.45f) - ahead * 0.05f, eye); d = G.Norm(eye - c); float s = 0.19f * z * pop * beat; Quaternion a = Laid(side * Mathf.Cos(t * 1.4f) + G.Up * Mathf.Sin(t * 1.4f), d), b = Laid(side * Mathf.Cos(-t * 2.1f) + G.Up * Mathf.Sin(-t * 2.1f), d);
                Flat(_nova, c, a, s * 1.22f, Ink, 1f); Flat(_nova, c + d * 0.008f, a, s * 1.06f, Scarlet, 1f); Flat(_nova, c + d * 0.016f, b, s * 0.72f, Amber, 1f); Flat(_nova, c + d * 0.024f, a, s * 0.34f, Bone, 1f); return;
            }
            if (fight.next == Swing.Web)
            {   // Fire one at him.
                d = G.Norm(eye - f.Middle); c = Clear(f.Middle + d * 0.55f, eye); float s = 0.17f * z * pop * beat;          // in front of him, whichever way he tumbles
                Vector3 x = G.Norm(G.Cross(G.Up, d)); Quaternion a = Laid(x * Mathf.Cos(t * 0.8f) + G.Cross(d, x) * Mathf.Sin(t * 0.8f), d);
                Flat(_plate, c, a, s * 1.12f, Ink, 0.75f); Flat(_net, c + d * 0.010f, a, s, Bone, 1f); Light(_ring2, c + d * 0.014f, U.Rot(new Basis(x, G.Cross(d, x), d)), Vector3.one * (s * (1.05f + 0.9f * Mathf.Exp(-5f * Mathf.Repeat(t, 0.9f)))), Bone, 0.9f); return;
            }
            if (fight.next == Swing.Both)
            {   // Both fists: a ring for each, on his chest. Yellow like every punch: red is for what you get away from.
                c = Clear(c - ahead * 0.05f - G.Up * (0.27f * f.Scale), eye); d = G.Norm(eye - c); Vector3 x = G.Norm(G.Cross(G.Up, d)); Quaternion a = U.Rot(new Basis(x, G.Cross(d, x), d)); float r = 0.082f * z;
                for (int q = -1; q <= 1; q += 2) { Vector3 at = c + x * (q * r * 1.22f); Light(_disc, at - d * 0.006f, a, Vector3.one * (r * 1.16f), Ink, 0.42f); Light(_gold, at, a, Vector3.one * (r * beat), Amber, 1f); Light(_ring2, at + d * 0.003f, a, Vector3.one * (r * (1f + 0.8f * Mathf.Exp(-6f * t))), Bone, 0.9f); } return;
            }
            if (fight.next == Swing.Jab)
            {
                c = Clear(c - ahead * 0.03f, eye); Quaternion a = U.Rot(new Basis(side, G.Up, G.Norm(G.Cross(side, G.Up)))); Vector3 x = G.Norm(G.Cross(G.Up, d)); a = U.Rot(new Basis(x, G.Cross(d, x), d)); float r = 0.105f * z;
                Light(_disc, c - d * 0.006f, a, Vector3.one * (r * 1.16f), Ink, 0.42f); Light(_gold, c, a, Vector3.one * (r * beat), Amber, 1f); Light(_ring2, c + d * 0.003f, a, Vector3.one * (r * (1f + 0.8f * Mathf.Exp(-6f * t))), Bone, 0.9f); return;
            }
            Vector3 to = fight.next == Swing.Left ? side * -1f + G.Up * 0.10f : fight.next == Swing.Right ? side + G.Up * 0.10f : fight.next == Swing.Upper ? G.Up : G.Up * -1f; to = G.Norm(to);
            c = Clear(c - ahead * 0.06f - to * (0.05f * z), eye); d = G.Norm(eye - c); to = G.Norm(to - d * G.Dot(to, d)); float l = 0.23f * z * pop; Quaternion lay = Laid(to, d); float run = Mathf.Repeat(t * 2.2f, 1f), slide = 0.10f * l * Mathf.Sin(run * Mathf.PI); c += to * slide;
            Flat(_stroke, c - d * 0.012f + to * (0.02f * l), lay, l * 1.13f, Ink, 1f, 0f, 1.25f); Flat(_stroke, c, lay, l, Amber, 1f); Flat(_stroke, c + d * 0.012f + to * (0.10f * l), lay, l * 0.72f, Bone, 1f, 0f, 0.62f);
            Light(_soft, c + d * 0.024f + to * (l * (1.9f * run - 1f)), Laid(to, d), new Vector3(l * 0.26f, 0.0001f, l * 0.26f), Hot, 1.3f * Mathf.Sin(run * Mathf.PI), 3f);
        }
        /// Off it goes to the next one: a spark flies over to him, and you look where it goes. Is he out of your sight, then yellow arrows at the edge of your eye say which way to turn.
        void Openings(Fight fight, Vector3 eye, float now)
        {
            _jumps.Clear();
            foreach (Foe f in fight.foes)
            {
                if (f.opening == Opening.None || f.dazed <= 0f || !fight.Shows(f, out Vector3 at, out Vector3 way, out float size)) continue; float on = Mathf.Clamp01(f.dazed);
                if (f.opening == Opening.Spent) { Vector3 d = G.Norm(eye - at); Light(_soft, at - d * (0.32f * f.Scale), U.Rot(G.Arc(G.Up, d)), new Vector3(size, 0.0001f, size * 1.35f), Glare, on * (0.75f + 0.12f * Mathf.Sin(now * 3.5f)), 3.4f); continue; }
                float late = fight.level == 0 ? 1f : fight.level > 1 ? 0f : G.Smooth(0.6f, 1.0f, f.opened); if (late <= 0f) continue;
                Light(_soft, at + way * 0.012f, U.Rot(G.Arc(G.Up, way)), new Vector3(size, 0.0001f, size), Glare, 0.85f * on * late, 2.6f);
            }
        }

        void Leads(Fight fight, float dt, Vector3 eye, float now)
        {
            for (int k = _jumps.Count - 1; k >= 0; k--)
            {
                (Vector3 from, Foe foe, float t) s = _jumps[k]; float was = s.t; s.t += dt / 0.26f; if (s.t >= 1f || !s.foe.Up) { _jumps.RemoveAt(k); continue; } _jumps[k] = s;
                Vector3 to = fight.Front(s.foe, true); Vector3 At(float q) => G.Lerp(s.from, to, G.Smooth(0f, 1f, q)) + G.Up * (0.22f * Mathf.Sin(Mathf.Clamp01(q) * Mathf.PI)); Vector3 p = Clear(At(s.t), eye), d = G.Norm(eye - p), x = G.Norm(G.Cross(G.Up, d)); float size = 0.055f * Mathf.Clamp(G.Dist(p, eye), 0.8f, 3f); Quaternion turn = Laid(x * Mathf.Cos(now * 9f) + G.Cross(d, x) * Mathf.Sin(now * 9f), d);
                Flat(_nova, p, turn, size * 1.25f, Ink, 1f); Flat(_nova, p + d * 0.006f, turn, size, Amber, 1f); Flat(_nova, p + d * 0.012f, turn, size * 0.5f, Bone, 1f); for (int n = 0; n < 5; n++) Streak(Clear(At(s.t - 0.09f * (n + 1)), eye), Clear(At(s.t - 0.09f * n), eye), size * (0.34f - 0.06f * n), Hot, 0.9f - 0.16f * n);
            }
            Foe f = fight.To; if (f == null || fight.ask < 0.10f) return; Vector3 look = Flat(fight.Look), way = new Vector3(-look.z, 0, look.x) * fight.SideOf(f); float ahead = G.Dot(Flat(f.Middle - eye), look); if (ahead > 0.72f) return;
            Vector3 at = eye + look * 0.80f + way * 0.36f + G.Up * 0.02f; Arrows(at, way - look * 0.35f, eye, now, 0.075f, Amber, Glare, Mathf.Clamp01((0.72f - ahead) * 8f));
        }
        readonly List<(Vector3 from, Foe foe, float t)> _jumps = new List<(Vector3, Foe, float)>();
        static readonly Vector4 Ink = new Vector4(0.012f, 0.008f, 0.030f, 1), Scarlet = new Vector4(0.95f, 0.05f, 0.07f, 1), Bone = new Vector4(1f, 0.95f, 0.78f, 1), Azure = new Vector4(0.05f, 0.35f, 1f, 1);

        /// A blow out of a comic: black, a colour, a lighter one and white, with points all round. It stands behind him, so it frames him and never hides him, and goes where he goes.
        readonly List<(Foe foe, Vector3 at, float t, float size, int kind, int shape)> _pows = new List<(Foe, Vector3, float, float, int, int)>(); int _nth; bool _pure;          // kind: 0 along the mark, 1 the end, 2 turned round, 3 flat on the ground
        void Pow(Foe f, Vector3 at, float size, int kind) { if (_pows.Count > 2) _pows.RemoveAt(0); _pows.Add((f, f != null ? at - f.Middle : at, 0f, size, kind, _nth++ % 3)); }
        void Pows(float dt, Vector3 eye)
        {
            for (int k = _pows.Count - 1; k >= 0; k--)
            {
                (Foe foe, Vector3 at, float t, float size, int kind, int shape) s = _pows[k]; s.t += dt / (s.kind == 3 ? 2.2f : s.kind == 1 ? 0.50f : 0.20f); if (s.t >= 1f) { _pows.RemoveAt(k); continue; } _pows[k] = s;
                float open = 1f - Mathf.Pow(1f - Mathf.Clamp01(s.t * 3.2f), 3f), shut = Mathf.Clamp01((s.t - 0.45f) / 0.55f), w = s.size * (0.35f + 0.65f * open), rim = 1f - shut * shut; if (s.foe != null) s.at += s.foe.Middle; Vector3 d = G.Norm(eye - s.at);
                if (s.kind == 3) { Quaternion lay = Laid(new Vector3(Mathf.Cos(s.shape * 2.1f), 0, Mathf.Sin(s.shape * 2.1f)), G.Up); w = s.size * (0.6f + 0.4f * Mathf.Min(1f, open * 1.5f)) * rim; Flat(_star[s.shape], s.at, lay, w, Ink, 0.85f); Flat(_star[(s.shape + 1) % 3], s.at + G.Up * 0.008f, lay, w * 0.62f * (1f - Mathf.Clamp01(s.t * 5f)), Amber, 1f); continue; }          // what is left on the ground
                s.at -= d * (s.foe == null ? 0f : (s.kind == 1 ? 0.42f : 0.30f) * s.foe.Scale); Vector3 x = G.Norm(G.Cross(G.Up, d)); float a = s.shape * 2.1f; Quaternion q = Laid(x * Mathf.Cos(a) + G.Cross(d, x) * Mathf.Sin(a), d); Mesh m = _star[s.shape];
                Vector4 outer = s.kind == 2 ? Azure : Scarlet, inner = s.kind == 2 ? new Vector4(0.45f, 0.85f, 1f, 1) : Amber; Flat(m, s.at, q, w * 1.16f * rim, Ink, 1f); Flat(m, s.at + d * 0.010f, q, w * rim, outer, 1f); Flat(m, s.at + d * 0.020f, q, w * 0.70f * (1f - shut), inner, 1f); Flat(m, s.at + d * 0.030f, q, w * 0.40f * (1f - Mathf.Clamp01(s.t * 1.9f)), Bone, 1f);
            }
        }

        /// What a fast fist leaves in the air, from your shoulder's point of view: thin and pale at first, then gold, then red on one side and blue on the other.
        void Trails(Fight fight, float dt, Vector3 eye)
        {
            float heat = Heat(fight); for (int i = 0; i < 2; i++)
            {
                Vector3 now = fight.palm[i] - eye; float v = dt > 0f ? G.Dist(now, _swept[i, 0]) / dt : 0f; if (dt > 0f) { bool jump = v > 14f; for (int k = TAIL - 1; k > 0; k--) { _swept[i, k] = jump ? now : _swept[i, k - 1]; _haste[i, k] = jump ? 0f : _haste[i, k - 1]; } _swept[i, 0] = now; _haste[i, 0] = jump ? 0f : Mathf.Clamp01((v - 2.8f) / 2.2f); _quick[i] = Mathf.Max(jump ? 0f : Mathf.Clamp01((v - 2.2f) / 2.5f), _quick[i] - dt * 7f); }
                bool on = _quick[i] > 0.02f && (fight.combo > 0 || fight.near); if (_trail[i].activeSelf != on) _trail[i].SetActive(on); if (!on) continue;
                _pts.Clear(); for (int k = 0; k < TAIL; k++) { Vector3 p = _swept[i, k], u = G.Norm(_swept[i, Mathf.Max(0, k - 1)] - _swept[i, Mathf.Min(TAIL - 1, k + 1)]), n = G.Norm(G.Cross(u, p)) * ((0.030f + 0.030f * heat) * Mathf.Min(_quick[i], _haste[i, k]) * (1f - k / (TAIL - 1f)) * Mathf.Clamp01(0.4f + k * 0.4f)); _pts.Add(U.Pos(eye + p - n)); _pts.Add(U.Pos(eye + p + n)); }
                Mesh m = _ribbon[i]; m.Clear(); m.SetVertices(_pts); m.SetTriangles(_strip, 0); m.bounds = new Bounds(U.Pos(eye), Vector3.one * 4f); Vector4 tint = heat < 0.15f ? Silk : heat < 0.55f ? Gold : i == 0 ? Azure : Scarlet; tint.w = 0f; _trailM[i].SetVector("_Tint", tint); _trailM[i].SetFloat("_Level", (0.5f + 0.9f * heat) * _quick[i]);
            }
        }

        /// The air goes by when you fly at somebody: thin lines that hang where they are, all round the way you take.
        readonly List<(Vector3 a, Vector3 b, float t)> _rush = new List<(Vector3, Vector3, float)>();
        void Rush(Vector3 from, Vector3 to) { Vector3 d = to - from; float l = G.Len(d); if (l < 1.6f) return; d /= l; Vector3 x = G.Norm(G.Cross(d, G.Up)), y = G.Cross(x, d); _rush.Clear(); for (int k = 0; k < 12; k++) { float a = (k + (float)_r.Next()) * G.Tau / 12f, r = 0.75f + 0.6f * (float)_r.Next(), s = l * (0.15f + 0.6f * (float)_r.Next()); Vector3 p = from + d * s + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * r; _rush.Add((p, p + d * (0.5f + 0.9f * (float)_r.Next()), 0f)); } }

        /// Somebody you may not see: crooked lines at that side of your eyes, a stroke that points at him, and one on himself.
        void Sense(Fight fight, Vector3 eye, float now)
        {
            // Red, on both sides of his head: this one is coming at you, and a fist does not stop it. As big from far away as from near.
            foreach (Foe f in fight.foes) if (f.Attacking && !f.parry && !f.Flies && f.Up)
            {
                Vector3 at = f.At(Part.Head); at.y = Mathf.Min(at.y, eye.y + 0.22f + 0.1f * G.Flat(f.Middle - eye)); if (f.heavy) at = G.Lerp(at, eye, 0.4f); at = Clear(at, eye); Vector3 e = G.Norm(eye - at), x = G.Norm(G.Cross(G.Up, e));
                float s = 0.30f * Mathf.Clamp(G.Dist(at, eye) / 2.5f, f.heavy ? 1f : 0.9f, 4f) * Mathf.Clamp01((_clockIn(f) + 0.02f) * 9f) * (0.85f + 0.15f * Mathf.Sin(now * 34f)); for (int k = -1; k <= 1; k += 2) { Quaternion q = Laid(x * k + G.Up * 0.25f, e); Flat(_sense, at, q, 1.03f * s, Ink, 1f, 0f, 1.12f); Flat(_sense, at + e * 0.008f, q, s, Scarlet, 1f, 0f, 0.97f); }
            }
            foreach (Foe f in fight.foes) if (f.parry)
            {
                Vector3 look = Flat(fight.Look), to = Flat(f.Middle - eye), way = new Vector3(-look.z, 0, look.x) * fight.SideOf(f); float ahead = G.Dot(to, look), k = Mathf.Clamp01((_clockIn(f) + 0.02f) * 9f), throb = 0.8f + 0.2f * Mathf.Sin(now * 34f);
                if (ahead < 0.80f) { Vector3 p = eye + look * 0.74f + way * 0.40f - G.Up * 0.03f, d = G.Norm(eye - p); Quaternion q = Laid(way, d); Flat(_sense, p - way * 0.16f, q, 0.27f * k * throb, Ink, 1f, 0f, 1.12f); Flat(_sense, p - way * 0.158f + d * 0.006f, q, 0.262f * k * throb, Ice, 1f, 0f, 0.97f); Vector3 s = p - way * 0.04f - G.Up * 0.17f; d = G.Norm(eye - s); q = Laid(way, d); Flat(_stroke, s, q, 0.115f * k, Ink, 1f, 0f, 1.2f); Flat(_stroke, s + d * 0.008f, q, 0.10f * k, Ice, 1f); }
                Vector3 on = fight.Front(f, true) - to * 0.08f, e = G.Norm(eye - on); on = Clear(on, eye); Flat(_nova, on, Laid(G.Up, e), 0.19f * f.Scale * throb, Ink, 1f); Flat(_nova, on + e * 0.005f, Laid(G.Up, e), 0.165f * f.Scale * throb, Ice, 1f); Flat(_nova, on + e * 0.010f, Laid(G.Up, e), 0.07f * f.Scale, Bone, 1f);
            }
        }
        readonly Dictionary<Foe, float> _blue = new Dictionary<Foe, float>(); float _clockIn(Foe f) { if (!_blue.TryGetValue(f, out float t) || _t < t || _t - t > 3f) _blue[f] = t = _t; return _t - t; }

        Mesh _disc, _ring2, _soft, _sun, _chevron, _gold, _halo, _reticle, _knuckles;

        /// A bit of light for this frame.
        void Light(Mesh mesh, Vector3 at, Quaternion turn, Vector3 size, Vector4 tint, float level, float fall = 0f, float scan = 0f)
        {
            if (_used == _glows.Count) { Material m = Looks.Make("Additive"); GameObject go = Looks.Put("Light", _root, mesh, m); _glows.Add(new Glow { go = go, m = m, f = go.GetComponent<MeshFilter>() }); }
            Glow g = _glows[_used++]; if (g.f.sharedMesh != mesh) g.f.sharedMesh = mesh; if (!g.go.activeSelf) g.go.SetActive(true);
            Transform t = g.go.transform; t.localPosition = U.Pos(at); t.localRotation = turn; t.localScale = size; g.m.SetVector("_Tint", tint); g.m.SetFloat("_Level", level); g.m.SetFloat("_Fall", fall); g.m.SetFloat("_Scan", scan); g.m.SetFloat("_Near", scan > 0f || fall > 0f ? 0.10f : 0f);
        }
        void Streak(Vector3 a, Vector3 b, float wide, Vector4 tint, float level) { Vector3 d = b - a; float l = G.Len(d); if (l > 0.01f) Light(_rod, a, U.Rot(G.Arc(G.Up, d / l)), new Vector3(wide, l, wide), tint, level); }

        /// Short bright lines that fly off the way the blow went: which way it went and how hard, without filling your view.
        void Burst(in Blow b, int n, float fast, Vector4 tint)
        {
            Vector3 way = G.Norm(b.way), x = G.Norm(G.Cross(way, Mathf.Abs(way.y) > 0.9f ? G.Right : G.Up)), y = G.Cross(x, way);
            for (int i = 0; i < n && _bits.Count < 24; i++) { float a = (i + (float)_r.Next()) * G.Tau / n, wide = 0.45f + 0.75f * (float)_r.Next(); _bits.Add((b.at, (way + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * wide) * (fast * (0.6f + 0.6f * (float)_r.Next())), 0f, tint)); }
        }
        readonly List<(Vector3 at, Vector3 vel, float t, Vector4 tint)> _bits = new List<(Vector3, Vector3, float, Vector4)>(); readonly City.Rng _r = new City.Rng(5);

        public void Hit(in Blow b)
        {
            if (b.type == Duskline.Hit.Punch) Burst(b, 3 + (int)(5f * b.power), 1.2f + 1.8f * b.power, White);
            else if (b.type == Duskline.Hit.Kick || b.type == Duskline.Hit.Strike) Burst(b, 9, 4f, White);
            else if (b.type == Duskline.Hit.Crit) Burst(b, 12, 4.5f, Gold); else if (b.type == Duskline.Hit.Counter) { Burst(b, 14, 5f, Blue); if (_pure) Pow(b.foe, b.foe.Middle + G.Up * 0.25f, 0.85f, 2); }
            else if (b.type == Duskline.Hit.Finish || b.type == Duskline.Hit.Crash || b.type == Duskline.Hit.Smash) Burst(b, 14, 5f, new Vector4(1f, 0.82f, 0.25f, 0)); else if (b.type == Duskline.Hit.Splat) Burst(b, 4, 1.6f, Silk);
            if (b.type == Duskline.Hit.Mix) { _flash.Add((b.at, 0f, 0.15f, false)); Burst(b, 8, 3.5f, Gold); } else if (b.type == Duskline.Hit.Crit || b.type == Duskline.Hit.Counter) _flash.Add((b.at, 0f, _pure ? 0.05f : 0.17f, !_pure)); else if (b.type == Duskline.Hit.Finish && !_pure || b.type == Duskline.Hit.Crash || b.type == Duskline.Hit.Smash) _flash.Add((b.at, 0f, 0.25f, true));
            switch (b.type)
            {
                case Duskline.Hit.Along: Pow(b.foe, b.at, (0.24f + 0.10f * b.power) * (1f + 0.4f * _heat), 0); _flash.Add((b.at, 0f, 0.035f, false)); Burst(b, 6 + (int)(8f * _heat), 3.5f + 2f * _heat, Gold); break;
                case Duskline.Hit.Ending: Pow(b.foe, b.foe.Middle, 0.95f + 0.25f * _heat, 1); _flash.Add((b.at, 0f, 0.05f, false)); Burst(b, 16, 6.5f, Gold); _waves.Add((b.foe.pos + G.Up * 0.06f, 0f, 2.6f)); break;
                case Duskline.Hit.Big: if (b.hand < 0) { _pows.Add((null, b.at - G.Up * 0.15f, 0f, 1.25f * b.power, 3, _nth++ % 3)); Pow(null, b.at + G.Up * 0.35f, 0.90f * b.power, 1); _waves.Add((b.at - G.Up * 0.12f, 0f, 4f * b.power)); } else Pow(b.foe, b.at, 1.15f * b.power, 1); _flash.Add((b.at, 0f, 0.05f, false)); Burst(b, 18, 6f + 2f * b.power, Gold); break;
                case Duskline.Hit.Next: _jumps.Add((b.at, b.foe, 0f)); break;
                case Duskline.Hit.Flow: _waves.Add((b.foe.pos + G.Up * 0.06f, 0f, 1.6f + 0.8f * b.power)); break;
                case Duskline.Hit.Repay: Pow(b.foe, b.at, 0.62f, 1); _flash.Add((b.at, 0f, 0.05f, false)); _sparks.Add((b.at, 0f, 0.5f, Gold)); Burst(b, 14, 5.5f, Gold); break;
                case Duskline.Hit.Lunge: if (b.way != Vector3.zero) Rush(_eye, b.at); break;
                case Duskline.Hit.Zap: _volts.Add((b.at, b.at - G.Norm(b.way) * 0.7f, 0f)); _volts.Add((b.at, b.at - G.Norm(b.way) * 0.6f + G.Up * 0.2f, -0.2f)); _sparks.Add((b.at, 0f, 0.45f, Volt)); Burst(b, 12, 4f, Volt); break;
                case Duskline.Hit.Spark: if (b.way != Vector3.zero) for (int k = 0; k < 2; k++) _volts.Add((b.at, b.at + b.way, -0.15f * k)); _sparks.Add((b.at, 0f, 0.22f, Volt)); break;
                case Duskline.Hit.Sweep: _sparks.Add((b.at, 0f, 0.6f, Silk)); Burst(b, 14, 4.5f, Silk); break; case Duskline.Hit.Charged: _flash.Add((b.at + G.Norm(_eye - b.at) * -0.5f, 0f, 0.3f, false)); break;
                case Duskline.Hit.Blast: _waves.Add((b.at + G.Up * 0.05f, 0f, 3f)); _sparks.Add((b.at, 0f, 1f, Silk)); _flash.Add((b.at, 0f, 0.5f, false)); break; case Duskline.Hit.Jam: _sparks.Add((b.at, 0f, 0.35f, Volt)); break;
                case Duskline.Hit.Used: if (b.power > 0.5f && b.power < 1.5f) for (int k = 0; k < 14; k++) { float a = k * 2.4f; _puffs.Add((b.at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.4f - G.Up * 0.5f, new Vector3(Mathf.Cos(a) * (1.5f + 2.5f * (float)_r.Next()), 0.5f * (float)_r.Next(), Mathf.Sin(a) * (1.5f + 2.5f * (float)_r.Next())), -0.02f * k, 1.6f + 1.2f * (float)_r.Next())); } break;
                case Duskline.Hit.Punch: _sparks.Add((b.at, 0f, 0.07f + 0.12f * b.power, White)); break;
                case Duskline.Hit.Kick: case Duskline.Hit.Slam: case Duskline.Hit.Dash: case Duskline.Hit.Strike: _sparks.Add((b.at, 0f, 0.15f + 0.30f * b.power, White)); break;
                case Duskline.Hit.Clang: _sparks.Add((b.at, 0f, 0.12f + 0.2f * b.power, new Vector4(1f, 0.75f, 0.3f, 0))); break;
                case Duskline.Hit.Crit: _sparks.Add((b.at, 0f, 0.5f, Gold)); break; case Duskline.Hit.Counter: _sparks.Add((b.at, 0f, 0.6f, Blue)); break; case Duskline.Hit.Stun: _sparks.Add((b.at, 0f, 0.4f, Silk)); break;
                case Duskline.Hit.Quake: _waves.Add((b.at + G.Up * 0.06f, 0f, 8f)); _waves.Add((b.at + G.Up * 0.10f, -0.25f, 8f)); break;
                case Duskline.Hit.Hurt: _sparks.Add((b.at, 0f, 0.25f, Red)); break;
                case Duskline.Hit.Splat: _sparks.Add((b.at, 0f, 0.10f, Silk)); break;
                case Duskline.Hit.Ground: _waves.Add((b.at + G.Up * 0.06f, 0f, 4.5f * b.power)); break; case Duskline.Hit.Burst: _sparks.Add((b.at, 0f, 0.6f, Silk)); break;
                case Duskline.Hit.Trip: case Duskline.Hit.Stumble: _waves.Add((b.at - G.Up * 0.9f, 0f, 2.5f)); break; case Duskline.Hit.Clap: case Duskline.Hit.Return: _sparks.Add((b.at, 0f, 0.5f, Silk)); break;
                case Duskline.Hit.Finish when _pure: break; case Duskline.Hit.Finish: case Duskline.Hit.Crash: case Duskline.Hit.Smash: _sparks.Add((b.at, 0f, 0.8f, new Vector4(1f, 0.82f, 0.25f, 0))); break;
                case Duskline.Hit.Launch: case Duskline.Hit.Dodge: case Duskline.Hit.Spring: _sparks.Add((b.at, 0f, 0.28f, Mint)); break;
                case Duskline.Hit.Tie: case Duskline.Hit.Stuck: case Duskline.Hit.Cut: case Duskline.Hit.Yank: _sparks.Add((b.at, 0f, 0.35f, Silk)); break;
            }
        }

        /// Over whoever your fists go for: what they have left, how much web is on them, and a point that lights up when a punch will take you there.
        /// Punch, and you are there: a white ring with a fist in it.
        void Reach(Vector3 c, Vector3 eye, float scale, bool fist = true)
        {
            Vector3 e = G.Norm(eye - c), s = G.Norm(G.Cross(G.Up, e)); float r = 0.13f * scale * Mathf.Clamp(G.Len(eye - c) * 0.40f, 0.75f, 2.4f) * (1f + 0.04f * Mathf.Sin(8f * _t)) * (fist ? 1f : 0.86f); c += e * 0.06f; float lit = fist ? 1.15f : 0.55f;          // make a fist and it lights up
            Quaternion flat = U.Rot(new Basis(s, G.Cross(e, s), e)); Light(_reticle, c, flat, Vector3.one * r, Glass, lit); Light(_knuckles, c + e * 0.002f, flat, Vector3.one * (r * 0.42f), Glass, lit);
        }

        /// What gets you past a guard: an open hand across it, or your feet round it.
        void Way(Fight fight, Foe f, Vector3 eye, float now)
        {
            if (f.heavy && (f.Attacking || f.wary > 0f) || G.Flat(f.Middle - eye) > 2.6f) return; Vector3 d = Flat(f.Middle - eye), side = new Vector3(-d.z, 0, d.x), c = fight.Front(f, false) - d * (f.kind == FoeKind.Shield ? 0.42f : f.heavy ? 0.62f : 0.12f); float s = Mathf.Repeat(now, 2.4f) < 1.2f ? 1f : -1f, k = Mathf.Repeat(now, 1.2f) / 1.2f;
            if (Fight.Baton(f)) { for (int q = -1; q <= 1; q += 2) Arrows(Clear(c + side * (0.40f * q), eye), side * q + d * 0.9f, eye, now, 0.085f, Amber, Glare, q == s ? 1f : 0.35f); return; }
            Arrows(Clear(c + side * (Mathf.Lerp(-0.34f, 0.34f, G.Smooth(0f, 1f, k)) * s), eye), side * s, eye, now, 0.10f * Mathf.Lerp(1f, f.Scale, 0.6f), Amber, Glare, Mathf.Sin(k * Mathf.PI));
        }

        /// Current from a to b: a crooked line, another one every frame.
        void Bolt(Vector3 a, Vector3 b, float wide, float level)
        {
            Vector3 was = a, d = b - a; float off = G.Len(d) * 0.13f; const int N = 5;
            for (int k = 1; k <= N; k++) { Vector3 at = a + d * (k / (float)N); if (k < N) at += new Vector3((float)_r.Next() - 0.5f, (float)_r.Next() - 0.5f, (float)_r.Next() - 0.5f) * (2f * off); Streak(was, at, wide, k % 2 == 0 ? White : Volt, level); was = at; }
        }
        static readonly Vector4 Volt = new Vector4(0.25f, 0.62f, 1f, 0); readonly List<(Vector3 a, Vector3 b, float t)> _volts = new List<(Vector3, Vector3, float)>(); readonly List<(Vector3 at, Vector3 vel, float t, float size)> _puffs = new List<(Vector3, Vector3, float, float)>();

        /// What you carry, the thing in your hand, and what you threw.
        void Kit(Fight fight, float dt)
        {
            Vector4 Tint(Tool t) => t == Tool.Ball ? new Vector4(0.55f, 0.58f, 0.62f, 0) : t == Tool.Smoke ? new Vector4(0.36f, 0.12f, 0.62f, 0) : t == Tool.Mine ? new Vector4(0.62f, 0.30f, 0.04f, 0) : new Vector4(0.04f, 0.26f, 0.62f, 0);
            if (fight.kit) for (int k = 0; k < 4; k++) { var t = (Tool)k; bool on = fight.touch[0] == t || fight.touch[1] == t, taken = fight.held[0] == t || fight.held[1] == t; if (!taken) Light(_ball, fight.Anchor(t), Quaternion.identity, Vector3.one * (on ? 0.030f : 0.017f), Tint(t), fight.wait[k] > 0f ? 0.12f : on ? 1.8f : 0.8f); }
            for (int i = 0; i < 2; i++)
            {
                if (fight.held[i] != Tool.None) { Light(_ball, fight.palm[i], Quaternion.identity, Vector3.one * 0.038f, Tint(fight.held[i]), 1.3f); Light(_ball, fight.palm[i], Quaternion.identity, Vector3.one * (0.052f + 0.008f * Mathf.Sin(_t * 9f)), Tint(fight.held[i]), 0.35f); }
                if (fight.spark > 0) for (int q = 0; q < 2; q++) { Vector3 o = new Vector3((float)_r.Next() - 0.5f, (float)_r.Next() - 0.5f, (float)_r.Next() - 0.5f) * 0.20f; Bolt(fight.palm[i] - o * 0.5f, fight.palm[i] + o, 0.004f, 1.3f); }
            }
            foreach (Fight.Mine m in fight.mines) { Light(_ball, m.pos, Quaternion.identity, Vector3.one * 0.05f, Silk, 1f); if (Mathf.Sin(_t * (m.stuck ? 50f : 22f)) > 0f) Light(_ball, m.pos, Quaternion.identity, Vector3.one * 0.075f, Red, 0.9f); }
            for (int k = _volts.Count - 1; k >= 0; k--) { (Vector3 a, Vector3 b, float t) s = _volts[k]; s.t += dt * 4.5f; if (s.t >= 1f) { _volts.RemoveAt(k); continue; } _volts[k] = s; Bolt(s.a, s.b, 0.010f, 1.8f * (1f - s.t)); }
            for (int k = _puffs.Count - 1; k >= 0; k--)
            {
                (Vector3 at, Vector3 vel, float t, float size) s = _puffs[k]; s.t += dt * 0.30f; if (s.t >= 1f) { _puffs.RemoveAt(k); continue; } s.at += s.vel * dt; s.vel *= Mathf.Exp(-1.6f * dt); _puffs[k] = s;
                Vector3 d = G.Norm(_eye - s.at); float w = s.size * (0.35f + 0.9f * Mathf.Sqrt(s.t)); Light(_soft, s.at, U.Rot(G.Arc(G.Up, d)), new Vector3(w, 0.0001f, w), new Vector4(0.30f, 0.32f, 0.36f, 0), 0.34f * (1f - s.t) * Mathf.Clamp01(s.t * 12f), 2.2f);
            }
        }
        Vector3 _eye;

        void Lock(Fight fight, Foe f, Vector3 eye)
        {
            bool near = fight.near;
            Vector3 at = f.Flies ? f.pos + G.Up * 0.35f : f.body.p[Flesh.HEAD] + G.Up * (0.36f * f.Scale), d = eye - at; float far = G.Len(d), z = Mathf.Clamp(far * 0.22f, 0.55f, 2.4f); Vector3 x = G.Norm(G.Cross(G.Up, d)), up = G.Up; float half = (f.heavy ? 0.24f : 0.15f) * z, life = Mathf.Clamp01(f.health / f.can.health);
            at += up * (0.05f * z); Streak(at - x * half, at + x * half, 0.012f * z, White, 0.16f); if (life > 0.02f) Streak(at - x * half, at + x * (half * (2f * life - 1f)), 0.014f * z, life > 0.5f ? Mint : life > 0.25f ? new Vector4(1f, 0.75f, 0.3f, 0) : Red, 1.1f);
            for (int k = 0; k < f.Need && !f.Flies; k++) { bool on = f.bound > 0f ? k < f.bound / 6.5f * f.Need : k < f.shots; float w = f.Need > 1 ? half * (2f * k / (f.Need - 1f) - 1f) : 0f; Light(_ball, at + x * w + up * (0.045f * z), Quaternion.identity, Vector3.one * ((on ? 0.013f : 0.007f) * z), on ? Silk : White, on ? 1.5f : 0.35f); }
            if (fight.drill && near && f.Up && !f.parry && f != fight.up && (f != fight.mark || fight.high)) { if (fight.Guarded(f, eye) && far < 2.9f) Way(fight, f, eye, _t); else Reach(fight.Front(f, false), eye, f.Scale, fight.Clenched); }
        }

        static readonly Vector4 Gold = new Vector4(1f, 0.56f, 0.03f, 1), Blue = new Vector4(0.03f, 0.30f, 1f, 1);
        /// Never closer to your eyes than half a metre.
        static Vector3 Clear(Vector3 at, Vector3 eye) { Vector3 d = at - eye; float l = G.Len(d); return l > 0.55f || l < 0.01f ? at : eye + d * (0.55f / l); }
        static Vector3 Flat(Vector3 d) { d.y = 0f; return G.Norm(d); }

        float _t, _heat; readonly List<(Vector3 at, float t, float size, bool hot)> _flash = new List<(Vector3, float, float, bool)>();
        static readonly Vector4 Glass = new Vector4(0.86f, 0.95f, 1f, 1), Cyan = new Vector4(0.02f, 0.80f, 1f, 1), Dark = new Vector4(0.01f, 0.05f, 0.10f, 1), Hot = new Vector4(1f, 0.94f, 0.55f, 0);

        static readonly Vector4 Amber = new Vector4(1f, 0.60f, 0.02f, 1), Glare = new Vector4(1f, 0.42f, 0.01f, 0), Pale = new Vector4(1f, 0.84f, 0.42f, 1), Ice = new Vector4(0.03f, 0.55f, 1f, 1), IceGlare = new Vector4(0.02f, 0.30f, 1f, 0);
        const float LINES = 560f;                             // the fine lines across everything that lights up, per metre of height

        /// Blue: they are about to hit you, and wide open.
        void Ring2(Vector3 at, Vector3 eye, float r)
        {
            Vector3 d = G.Norm(eye - at), x = G.Norm(G.Cross(G.Up, d)); Light(_halo, at - d * 0.004f, U.Rot(G.Arc(G.Up, d)), new Vector3(r, 0.0001f, r), IceGlare, 0.95f, 2.6f); Light(_gold, at, U.Rot(new Basis(x, G.Cross(d, x), d)), Vector3.one * r, Ice, 1f, 0f, LINES);
        }

        /// This way: two broad arrows, one behind the other, that push along it.
        void Arrows(Vector3 at, Vector3 to, Vector3 eye, float t, float size, Vector4 c, Vector4 glare, float level = 1f)
        {
            Vector3 d = G.Norm(eye - at), x = G.Norm(to - d * G.Dot(to, d)); Quaternion flat = U.Rot(new Basis(x, G.Cross(d, x), d)), lay = U.Rot(G.Arc(G.Up, d)); float push = 0.30f * Mathf.Abs(Mathf.Sin(t * 5f));
            for (int k = 0; k < 2; k++)
            {
                Vector3 p = at + x * (size * (k * 1.15f - 0.75f + push)); float beat = level * (0.75f + 0.25f * Mathf.Sin(t * 10f - k * 1.6f)); Light(_soft, p - d * 0.006f, lay, new Vector3(size * 1.7f, 0.0001f, size * 1.7f), glare, 0.55f * beat, 3.2f); Light(_chevron, p, flat, Vector3.one * size, c, beat, 0f, LINES);
            }
        }

        /// Web that hit no one: it stays where it stuck.
        void Messes(Fight fight)
        {
            for (int k = 0; k < Mathf.Max(_mess.Count, fight.splats.Count); k++)
            {
                if (k == _mess.Count) _mess.Add(Looks.Put("Mess", _root, _web, _mat).transform); bool there = k < fight.splats.Count; if (_mess[k].gameObject.activeSelf != there) _mess[k].gameObject.SetActive(there); if (!there) continue;
                var s = fight.splats[k]; U.PutLocal(_mess[k], new Xform(new Basis(G.Arc(G.Up, s.n)), s.at + s.n * 0.012f)); _mess[k].localScale = Vector3.one * (0.40f + 0.05f * (k % 4));
            }
        }
        readonly List<Transform> _mess = new List<Transform>();

        public void Update(float dt, float now, Fight fight, Vector3 eye, bool marks)
        {
            _used = 0; _t = now; _eye = eye; _heat = Heat(fight); _pure = fight.pure; int marked = 0;
            for (int k = _foes.Count - 1; k >= 0; k--) if (!fight.foes.Contains(_foes[k].foe)) { Object.Destroy(_foes[k].shade.gameObject); _foes[k].Gone(); _foes.RemoveAt(k); }
            foreach (Foe f in fight.foes)
            {
                FoeView v = null; foreach (FoeView q in _foes) if (q.foe == f) { v = q; break; }
                if (v == null) { _foes.Add(v = new FoeView(f, _root, _mat, _web)); v.shade = Looks.Put("Shade", _root, _pool, _dark).transform; }
                float foeTime = dt * fight.pace; v.Update(foeTime, fight.head);
                // The dark under them: where they stand, and how high up they are.
                Vector3 feet = f.Flies || !f.Up ? f.Middle : f.pos; float floor = fight.world.FloorBelow(feet + G.Up * 0.5f), up = feet.y - floor; bool shown = f.mood != Mood.Out && up < 14f && !f.body?.stuck != false; if (v.shade.gameObject.activeSelf != shown) v.shade.gameObject.SetActive(shown);
                if (shown) { v.shade.localPosition = U.Pos(new Vector3(feet.x, floor + 0.025f, feet.z)); v.shade.localScale = Vector3.one * ((f.radius + (f.Up ? 0.34f : 0.55f)) * (1f + up * 0.05f)); }
                if (f.gear && f.Up && Fight.Baton(f)) { Light(_ball, v.tip, Quaternion.identity, Vector3.one * (0.024f + 0.008f * (float)_r.Next()), Volt, 0.55f); if (_r.Next() < (f.Attacking ? 1.0 : 0.55)) Bolt(G.Lerp(v.hilt, v.tip, 0.35f + 0.3f * (float)_r.Next()), v.tip + new Vector3((float)_r.Next() - 0.5f, (float)_r.Next() - 0.5f, (float)_r.Next() - 0.5f) * 0.22f, 0.005f, 1.6f); }
                if (Fight.Blade(f) && f.Attacking) { float k = f.mood == Mood.Strike ? 1f : Mathf.Clamp01((f.t + 0.1f) / f.can.wind), beat = 0.75f + 0.25f * Mathf.Sin(now * 26f); Streak(v.hilt, v.tip, 0.030f, Red, (0.7f + 1.1f * k) * beat); Vector3 e = G.Norm(eye - v.hilt), x = G.Norm(G.Cross(G.Up, e)); if (f.mood == Mood.Wind) Light(_gold, Clear(v.hilt + e * 0.05f, eye), U.Rot(new Basis(x, G.Cross(e, x), e)), Vector3.one * Mathf.Lerp(0.30f, 0.15f, k), Red, 1.2f * beat); }          // red: this one you get out of the way of
                if (f.jam > 0f && f.Up && _r.Next() < 0.3) Bolt(f.Flies ? f.pos : v.hilt, (f.Flies ? f.pos : v.hilt) + new Vector3((float)_r.Next() - 0.5f, (float)_r.Next() - 0.5f, (float)_r.Next() - 0.5f) * 0.4f, 0.004f, 1.2f);
                if (f.fate == Fate.Hanging && f.mood == Mood.Out) Streak(f.hangFrom + G.Up * 0.1f, (f.body.p[Flesh.SHO] + f.body.p[Flesh.SHO + 1]) * 0.5f, 0.022f, Silk, 0.8f);
                if (f.mood == Mood.Out) continue;
                // About to hit you: a glint where it will come from, growing until it does.
                if (f.mood == Mood.Wind) { float k = Mathf.Clamp01(f.t / f.can.wind); Light(_ball, f.fist, Quaternion.identity, Vector3.one * (0.022f + 0.040f * k * f.Scale), Red, 0.45f + 0.75f * k); if (f.move == Move.Shoot && !f.Flies) { bool far = f.kind == FoeKind.Spotter; Vector3 to = f.locked ? f.aim + G.Norm(f.aim - f.fist) * 3f : f.aim, run = to - f.fist; if (far && G.Dist(eye, G.OnSegment(eye, f.fist, to)) < 1f) to = f.fist + G.Norm(run) * Mathf.Max(G.Dot(eye - f.fist, G.Norm(run)) - 2.2f, 0.5f);          // on you: stops short, or it fills your view
                    Streak(f.fist, to, far ? 0.03f + 0.05f * k : 0.012f, Red, f.locked ? (Mathf.Sin(now * 70f) > 0f ? 1.6f : 0.5f) : 0.35f + 0.4f * k); } }
                if (f.open > 0f && !fight.free) { float w = 0.32f + 0.04f * Mathf.Sin(now * 20f); Light(_ring, f.pos + G.Up * 0.05f, Quaternion.identity, new Vector3(w * 1.8f, 1f, w * 1.8f) * f.Scale, Mint, 1.1f); }
                float away = G.Dist(f.Middle, eye); if (!marks || away < 16f || marked >= 8) continue;
                if (marked == _marks.Count) { Transform t = Fx.Point(_root, Red); _marks.Add((t, null)); }
                Transform mark = _marks[marked++].t; if (!mark.gameObject.activeSelf) mark.gameObject.SetActive(true); mark.localPosition = U.Pos(f.Middle + G.Up * (1.1f + away * 0.02f));
            }
            for (int k = marked; k < _marks.Count; k++) if (_marks[k].t.gameObject.activeSelf) _marks[k].t.gameObject.SetActive(false);

            List<Thing> gone = null; foreach (Thing t in _things.Keys) if (!fight.things.Contains(t)) (gone ??= new List<Thing>()).Add(t);
            if (gone != null) foreach (Thing t in gone) { Object.Destroy(_things[t].gameObject); _things.Remove(t); }
            foreach (Thing t in fight.things)
            {
                if (!_things.TryGetValue(t, out Transform v)) { bool gear = t.look >= 10; var kind = gear ? (FoeKind)(t.look - 10) : t.look == 1 ? FoeKind.Loader : FoeKind.Spotter; _things[t] = v = FoeView.Shape(gear ? FoeView.Drops(kind) : t.look == Thing.BRICK ? "brick" : t.look == Thing.BOTTLE ? "bottle" : "crate", kind, _root, _mat); if (!gear && !t.Small) v.localScale = Vector3.one * (t.radius * 2f / 1.02f); }
                if (t.mine) { v.localPosition = U.Pos(t.pos); v.localRotation = U.Rot(t.turn); continue; } bool flat = t.ground && t.look >= 10; v.localPosition = U.Pos(t.pos - (flat ? G.Up * (t.radius - 0.03f) : Vector3.zero)); v.localRotation = t.ground ? U.Rot(new Basis(G.Up, t.spin) * new Basis(new Vector3(0, 0, 1), flat ? 1.57f : 0f)) : U.Rot(new Basis(G.Norm(new Vector3(0.4f, 0.3f, 1f)), t.spin * 1.6f));
            }
            foreach (Pellet b in fight.pellets) { Streak(b.was - G.Norm(b.pos - b.was) * 0.5f, b.pos, 0.03f, Silk, 0.9f); Light(_ball, b.pos, Quaternion.identity, Vector3.one * 0.045f, Silk, 1.8f); }
            Kit(fight, dt); Messes(fight); if (fight.locked != null) Lock(fight, fight.locked, eye);
            // The light the one with the rifle keeps on you, and a shock on its way up your web.
            if (fight.lamp != null) { Vector3 from = fight.lamp.At(Part.Head) + fight.lamp.Ahead * 0.15f, to = eye - G.Up * 0.35f; to += G.Norm(from - to) * 2.2f; Streak(from, to, 0.07f, Hot, 0.05f); Streak(from, to, 0.02f, Hot, 0.12f);          // stops short of you, so it does not fill your view
                 Light(_ball, from, Quaternion.identity, Vector3.one * 0.06f, Hot, 1.6f); }
            for (int i = 0; i < 2; i++) if (fight.live[i] > 0f) { Vector3 a = fight.spill[i], b = G.Lerp(a, fight.palm[i], fight.live[i]); Bolt(a, b, 0.012f, 1.8f); Light(_ball, b, Quaternion.identity, Vector3.one * (0.05f + 0.02f * (float)_r.Next()), Volt, 1.8f); }
            Trails(fight, dt, eye); Pows(dt, eye); if (fight.pure) { if (fight.free) Openings(fight, eye, now); else Next(fight, eye); Leads(fight, dt, eye, now); if (!fight.free) Lifts(fight, eye); Sense(fight, eye, now); }
            for (int k = _rush.Count - 1; k >= 0; k--) { (Vector3 a, Vector3 b, float t) s = _rush[k]; s.t += dt * 3.2f; if (s.t >= 1f) { _rush.RemoveAt(k); continue; } _rush[k] = s; Streak(s.a, s.b, 0.007f, Silk, 0.55f * (1f - s.t)); }
            if (fight.pure) foreach (Foe f in fight.foes) if (f.hot && f.mood == Mood.Air && f.body != null) { Vector3 u = f.body.Vel; float l = G.Len(u); if (l > 2.2f) for (int k = 0; k < 4; k++) { Vector3 p = f.body.p[k < 2 ? Flesh.SHO + k : Flesh.HIP + k - 2]; Streak(p - u * 0.13f, p, 0.012f, Bone, 0.5f * Mathf.Clamp01((l - 2.2f) / 2f)); } }          // whoever you sent off draws lines behind him
            if (fight.drill) foreach (Foe f in fight.foes) if (f.parry)
            {   // In a lesson, where somebody comes from the side. In a real fight the buzz in that hand and his steps say so: at the edge of your eye, pointing the way your arm has to go.
                Vector3 look = Flat(fight.Look), way = new Vector3(-look.z, 0, look.x) * fight.SideOf(f); Vector3 p = eye + look * 0.80f + way * 0.42f - G.Up * 0.06f; Arrows(p, way - look * 0.35f, eye, now, 0.095f, Ice, IceGlare); Ring2(p - way * 0.20f, eye, 0.060f);
            }
            foreach (Bolt b in fight.bolts) { Vector3 d = G.Norm(b.vel); float l = G.Len(b.vel) > 60f ? 6f : 1.0f; Streak(b.pos - d * l, b.pos, 0.035f, Red, 1.2f); Light(_ball, b.pos, Quaternion.identity, Vector3.one * 0.05f, White, 1.8f); }
            foreach (Shock s in fight.shocks) Light(_ring, s.at + G.Up * 0.05f, Quaternion.identity, new Vector3(s.r, 1f, s.r), Red, Mathf.Clamp01(1.4f - s.r / 7f) * 1.4f);
            for (int k = _waves.Count - 1; k >= 0; k--) { (Vector3 at, float t, float wide) s = _waves[k]; s.t += dt * 2.2f; if (s.t >= 1f) { _waves.RemoveAt(k); continue; } _waves[k] = s; if (s.t < 0f) continue; float w = s.wide * Mathf.Sqrt(s.t); Light(_ring, s.at, Quaternion.identity, new Vector3(w, 1f, w), White, (1f - s.t) * 1.3f); }
            for (int k = _flash.Count - 1; k >= 0; k--)
            {   // A good one: a white-hot flash with a red edge.
                (Vector3 at, float t, float size, bool hot) s = _flash[k]; s.t += dt * 4.5f; if (s.t >= 1f) { _flash.RemoveAt(k); continue; }
                _flash[k] = s; float w = s.size * (0.55f + 0.75f * Mathf.Sqrt(s.t)), left = 1f - s.t; Vector3 d = G.Norm(eye - s.at); Quaternion face = U.Rot(G.Arc(G.Up, d));
                var flat = new Vector3(w * 1.7f, 0.0001f, w * 1.7f); if (s.hot) { Light(_soft, s.at + d * 0.02f, face, flat * 1.5f, Red, 0.9f * left, 3f); Vector3 x = G.Norm(G.Cross(G.Up, d)), y = G.Cross(d, x); for (int q = -1; q <= 1; q += 2) Light(_sun, s.at + d * 0.02f, U.Rot(new Basis(x * q, y * q, d)), Vector3.one * (w * 0.8f), Red, 0.8f * left); }
                Light(_soft, s.at + d * 0.03f, face, flat, Hot, 1.1f * left, 4.5f); Light(_soft, s.at + d * 0.034f, face, flat * 0.5f, White, 1.7f * left, 3.5f);
            }
            for (int k = _sparks.Count - 1; k >= 0; k--)
            {
                (Vector3 at, float t, float size, Vector4 tint) s = _sparks[k]; s.t += dt * 5.5f; if (s.t >= 1f) { _sparks.RemoveAt(k); continue; }
                _sparks[k] = s; s.size *= Mathf.Clamp(G.Dist(eye, s.at) * 0.55f, 0.3f, 1f); float w = s.size * (0.4f + 1.4f * Mathf.Sqrt(s.t)); Light(_ring, s.at, U.Rot(G.Arc(G.Up, G.Norm(eye - s.at))), new Vector3(w, 1f, w), s.tint, (1f - s.t) * 1.5f); if (s.t < 0.35f) Light(_ball, s.at, Quaternion.identity, Vector3.one * (s.size * 0.28f), s.tint, 1.2f);
            }
            for (int k = _bits.Count - 1; k >= 0; k--)
            {
                (Vector3 at, Vector3 vel, float t, Vector4 tint) s = _bits[k]; s.t += dt * 6f; if (s.t >= 1f) { _bits.RemoveAt(k); continue; }
                s.at += s.vel * dt; s.vel *= Mathf.Exp(-7f * dt); _bits[k] = s; float left = 1f - s.t; Streak(s.at, s.at + s.vel * (0.035f * left), 0.006f * left + 0.002f, s.tint, 1.6f * left);
            }
            for (int k = _used; k < _glows.Count; k++) if (_glows[k].go.activeSelf) _glows[k].go.SetActive(false);
        }
    }
}
