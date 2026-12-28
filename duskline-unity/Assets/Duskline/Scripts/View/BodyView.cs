using UnityEngine;

namespace Duskline
{
    /// Your whole body, from what the headset and hands say and what the physics is doing. The torso hangs
    /// from your head, the arms reach your hands, and the legs run, plant, hang, climb, vault, flip and land.
    /// Works in rig space: game axes, measured from the floor under the play space (Swinger.pos).
    public class BodyView
    {
        // Joints of the model at rest: metres, +Y up, -Z forwards, right side. Same numbers as Tools/hero/frames.py.
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static readonly Vector3 HIP = V(0.1073f, 0.9591f, 0.0051f), KNEE = V(0.1439f, 0.5252f, -0.0278f), ANKLE = V(0.1979f, 0.0731f, -0.0128f), BALL = V(0.2019f, 0.028f, -0.1413f);
        static readonly Vector3 SHOULDER = V(0.2167f, 1.4156f, -0.0188f), ARM = V(0.6654f, -0.7465f, 0f), PELVIS = V(0, 0.968f, 0.008f), SPINE = V(0, 1.055f, 0.020f), CHEST = V(0, 1.185f, 0.025f), NECK = V(0, 1.475f, 0.005f), SKULL = V(0, 1.595f, -0.032f), EYE = V(0, 1.655f, -0.130f);
        const float EYES = 1.655f, SOLE = 0.0731f;
        // The model stands with its feet apart; legs that hang free go straight down instead.
        static readonly Vector3 THIGH = V(0.012f, -0.4346f, -0.020f), SHIN = V(0.004f, -0.4553f, 0.010f);

        /// One leg's shape in the air: thigh forwards, thigh outwards, knee, ankle (+ = toes up), thigh twist.
        struct Leg
        {
            public float a, b, c, d, e;
            public Leg(float flex, float spread, float knee, float ankle, float twist = 0f) { a = flex; b = spread; c = knee; d = ankle; e = twist; }
            public static Leg Mix(in Leg p, in Leg q, float t) => new Leg(p.a + (q.a - p.a) * t, p.b + (q.b - p.b) * t, p.c + (q.c - p.c) * t, p.d + (q.d - p.d) * t, p.e + (q.e - p.e) * t);
            public float this[int i] => i == 0 ? a : i == 1 ? b : i == 2 ? c : i == 3 ? d : e;
        }

        class Foot
        {
            public readonly float[] x = new float[5], v = new float[5];     // the air pose, on springs
            public Vector3 at, from, to, n = G.Up, toN = G.Up;               // planted sole, world space
            public float yaw, fromYaw, toYaw, step = 1f, plant, pitch;
            public Vector3 ankle; public Basis turn = Basis.Identity;        // as drawn, rig space
            public bool wall, fresh = true;
        }

        public readonly Transform root;
        public float scale = 1f;
        public float yaw;                                    // which way the hips face
        public Vector3 hips, neck;                           // rig space
        public Basis chest = Basis.Identity, pelvis = Basis.Identity;
        public readonly Vector3[] shoulder = new Vector3[2];
        public bool firstPerson = true;
        public float Phase => _phase;
        public float stepped;                                // set above zero when a foot comes down: how hard

        readonly Pack _pack; readonly Material _suit; readonly GameObject _mask;
        readonly Foot[] _feet = { new Foot(), new Foot() };
        readonly int[,] _limb = new int[2, 9];               // arm_h arm thigh_h thigh shin_h shin foot_h foot toe
        readonly int _hips, _spine, _chest, _neck, _head;
        Vector3 _hang = G.Down, _hangV, _accel, _was, _drift;
        float _phase, _gait, _slide, _time, _land, _landV, _lead = 1f, _curl, _curlV, _bob;
        bool _taut, _ground = true, _fresh = true;

        public BodyView(Transform frame)
        {
            root = new GameObject("Body").transform; root.SetParent(frame, false);
            _pack = new Pack("body"); _pack.Rig(root);
            _suit = Pack.Suit("body");
            _pack.Put("body", root, _suit);
            _mask = _pack.Put("helmet", root, _suit).gameObject;
            _hips = _pack.bone["hips"]; _spine = _pack.bone["spine"]; _chest = _pack.bone["chest"]; _neck = _pack.bone["neck"]; _head = _pack.bone["head"];
            string[] names = { "arm_h", "arm", "thigh_h", "thigh", "shin_h", "shin", "foot_h", "foot", "toe" };
            for (int s = 0; s < 2; s++) for (int k = 0; k < 9; k++) _limb[s, k] = _pack.bone[names[k] + (s == 0 ? "_l" : "_r")];
            for (int s = 0; s < 2; s++) { Foot f = _feet[s]; f.x[0] = 0.1f; f.x[2] = 0.2f; }
        }

        public void Show(bool on) { if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on); }
        public void Glow(float g) { _suit.SetFloat("_Glow", g); }
        /// After a teleport, forget where the feet were.
        public void Reset() { _fresh = true; _feet[0].fresh = _feet[1].fresh = true; _hang = G.Down; _hangV = Vector3.zero; _feet[0].plant = _feet[1].plant = 1f; }

        /// You were turned on the spot by the stick: everything goes round with you. pivot in world space, was = the same point before the turn.
        public void Spin(float by, Vector3 was, Vector3 pivot)
        {
            var r = new Basis(G.Up, by); yaw += by;
            hips = r * hips; neck = r * neck; _was = r * _was;
            foreach (Foot f in _feet)
            {
                f.at = pivot + r * (f.at - was); f.from = pivot + r * (f.from - was); f.to = pivot + r * (f.to - was);
                f.yaw += by; f.fromYaw += by; f.toYaw += by; f.ankle = r * f.ankle; f.turn = r * f.turn;
            }
        }

        static Vector3 Side(Vector3 p, float s) => V(p.x * s, p.y, p.z);
        /// Which way a head faces, even looking straight up or down.
        public static float Facing(in Basis b)
        {
            Vector3 f = b.z * -1f, h = V(f.x, 0, f.z) - V(b.y.x, 0, b.y.z) * f.y;
            return Mathf.Atan2(-h.x, -h.z);
        }
        static float Diff(float a, float b) => G.PosMod(b - a + Mathf.PI, G.Tau) - Mathf.PI;

        // ---- pose library ------------------------------------------------------------------------------------------

        // lead leg, other leg
        static readonly Leg[] DOWNSWING = { new Leg(-0.10f, 0.03f, 0.55f, -0.55f), new Leg(-0.32f, 0.05f, 0.85f, -0.60f) };
        static readonly Leg[] UPSWING = { new Leg(0.95f, 0.05f, 0.35f, -0.25f), new Leg(0.55f, 0.07f, 0.70f, -0.35f) };
        static readonly Leg[] SOAR = { new Leg(1.45f, 0.10f, 1.80f, -0.30f), new Leg(-0.28f, 0.06f, 0.40f, -0.65f) };
        static readonly Leg[] FALL = { new Leg(0.55f, 0.20f, 1.00f, -0.15f), new Leg(0.18f, 0.26f, 0.85f, -0.30f) };
        static readonly Leg[] REEL = { new Leg(0.75f, 0.03f, 1.45f, -0.45f), new Leg(0.45f, 0.04f, 1.25f, -0.50f) };
        static readonly Leg[] REACH = { new Leg(0.62f, 0.12f, 0.50f, 0.18f), new Leg(0.38f, 0.14f, 0.45f, 0.10f) };
        static readonly Leg[] DANGLE = { new Leg(0.28f, 0.05f, 0.55f, -0.40f), new Leg(0.05f, 0.07f, 0.35f, -0.50f) };
        static readonly Leg[] VAULT = { new Leg(1.95f, 0.45f, 1.70f, -0.20f), new Leg(1.55f, -0.25f, 1.95f, -0.35f) };
        static readonly Leg[] TUCK = { new Leg(2.20f, 0.12f, 2.35f, -0.45f), new Leg(2.05f, 0.14f, 2.25f, -0.50f) };
        static readonly Leg[] WHIP_FRONT = { new Leg(1.55f, 0.10f, 0.95f, -0.55f), new Leg(2.10f, 0.12f, 2.20f, -0.45f) };
        static readonly Leg[] SPLIT_BACK = { new Leg(1.35f, 0.06f, 0.25f, -0.65f), new Leg(-0.45f, 0.08f, 0.55f, -0.65f) };
        static readonly Leg[] STRADDLE = { new Leg(0.55f, 0.95f, 0.15f, -0.60f), new Leg(0.35f, 0.85f, 0.20f, -0.60f) };
        static readonly Leg[] OPEN = { new Leg(0.05f, 0.05f, 0.06f, -0.45f), new Leg(-0.10f, 0.06f, 0.10f, -0.50f) };

        /// Somersault: gather, tuck, one leg whips out ahead of the other, then both shoot open to land.
        Leg FlipPose(Flip f, int k)
        {
            float t = f.t; bool side = f.kind == FlipKind.Left || f.kind == FlipKind.Right;
            Leg[] mid = side ? STRADDLE : f.kind == FlipKind.Back ? SPLIT_BACK : WHIP_FRONT;
            // On a side flip the leg on the far side goes first.
            float tuck = G.Smooth(0f, 0.20f, t + (k == 0 ? 0.03f : 0f)), whip = G.Smooth(0.34f + 0.05f * k, 0.52f + 0.05f * k, t), open = G.Smooth(0.68f + 0.04f * k, 0.84f + 0.04f * k, t);
            Leg q = Leg.Mix(DOWNSWING[k], TUCK[k], tuck);
            q = Leg.Mix(q, mid[k], whip * (side ? 1f : 0.85f));
            return Leg.Mix(q, OPEN[k], open);
        }

        Leg AirPose(Swinger sw, Flip flip, float ttg, int k)
        {
            if (flip.on) return FlipPose(flip, k);
            if (sw.vaulting > 0f) return VAULT[k];
            if (sw.Holding)
            {
                Leg h = DANGLE[k]; float sway = Mathf.Sin(_time * 2.1f + k * 1.9f) * 0.06f;
                return new Leg(h.a + sway, h.b, h.c - sway, h.d);
            }
            float speed = Mathf.Max(G.Len(sw.vel), 1f), vy = sw.vel.y;
            Leg p;
            if (sw.lines[0].taut || sw.lines[1].taut)
            {
                float reel = Mathf.Clamp01(Mathf.Max(sw.lines[0].reel, sw.lines[1].reel) / 12f);
                p = Leg.Mix(DOWNSWING[k], UPSWING[k], G.Smooth(-0.30f, 0.42f, vy / speed));
                p = Leg.Mix(p, REEL[k], reel * 0.75f);
            }
            else
            {
                p = Leg.Mix(FALL[k], SOAR[k], G.Smooth(-7f, 3f, vy));
                float kick = Mathf.Sin(_time * 6.4f + k * Mathf.PI) * 0.16f * G.Smooth(-4f, -14f, vy);
                p = new Leg(p.a + kick, p.b, p.c + kick * 0.8f, p.d);
            }
            // The street is coming up: feet first.
            return Leg.Mix(p, REACH[k], G.Smooth(0.55f, 0.18f, ttg));
        }

        // ---- frame -------------------------------------------------------------------------------------------------

        /// head: the eyes, upright, rig space. stand: how high they are when you stand straight.
        public void Update(float dt, Swinger sw, in Xform head, float stand, HandView[] hands, Flip flip)
        {
            _time += dt;
            scale = Mathf.Clamp(stand / EYES, 0.75f, 1.25f);
            bool taut = sw.lines[0].taut || sw.lines[1].taut, air = !sw.grounded;
            if (taut && !_taut) _lead = -_lead;                                                  // the other leg leads each swing
            _taut = taut;
            _accel += (G.Limit(sw.accel, 90f) - _accel) * G.Ease(dt, 9f);
            Vector3 rel = sw.vel - sw.groundVel; rel.y = 0f;
            if (_fresh) { _was = head.o; _drift = Vector3.zero; }
            Vector3 stepIn = (head.o - _was) / Mathf.Max(dt, 1e-3f); stepIn.y = 0f; _was = head.o;     // walking about the room counts too
            _drift += (G.Limit(stepIn, 3f) - _drift) * G.Ease(dt, 8f);
            Vector3 going = rel + _drift; float speed = G.Len(going);

            // Hips follow the head, lazily when you stand still.
            float want = Facing(head.b), off = Diff(yaw, want);
            if (_fresh) yaw = want;
            else
            {
                float free = air || speed > 0.8f ? 0f : 0.55f, turn = Mathf.Abs(off) > free ? off - Mathf.Sign(off) * free : 0f;
                yaw += turn * G.Ease(dt, air ? 9f : 7f);
                float left = Diff(yaw, want); yaw += left - Mathf.Clamp(left, -1.1f, 1.1f);          // a neck only turns so far
            }
            var face = new Basis(G.Up, yaw); Vector3 fwd = face.z * -1f;

            // Landing: knees soak it up and come back.
            if (sw.grounded && !_ground) { _land = Mathf.Clamp(_landV * 0.030f, 0f, 0.55f); _feet[0].fresh = _feet[1].fresh = true; stepped = Mathf.Clamp01(_landV / 14f); }
            _ground = sw.grounded; _landV = Mathf.Max(0f, -sw.vel.y);
            _land *= Mathf.Exp(-dt * 5.5f);

            Torso(dt, sw, head, stand, face, fwd, speed, going, hands, flip);
            Legs(dt, sw, face, fwd, going, speed, flip);
            Arms(dt, hands);
            _fresh = false;
        }

        void Torso(float dt, Swinger sw, in Xform head, float stand, in Basis face, Vector3 fwd, float speed, Vector3 going, HandView[] hands, Flip flip)
        {
            float s = scale;
            // Which way "down" feels: along the line while you swing, trailing behind you in free flight.
            Vector3 felt;
            if (sw.grounded)
            {
                float duck = Mathf.Max(0f, stand - head.o.y), run = Mathf.Clamp01(speed / 8f);
                float lean = Mathf.Min(duck * 1.25f, 1.0f) + run * 0.16f * (G.Dot(going, fwd) >= 0f ? 1f : -0.5f) + _land * 0.5f - _slide * 0.30f;
                felt = G.Up * -Mathf.Cos(lean) - fwd * Mathf.Sin(lean);
            }
            else if (sw.Holding) felt = G.Norm(G.Down + Wall(sw) * -0.10f);
            else if (_taut) felt = G.Norm(G.Down * T.GRAVITY - _accel);
            else felt = G.Norm(G.Down * 9f - V(sw.vel.x, 0, sw.vel.z) * 0.20f);
            if (felt.y > -0.42f) { felt.y = 0f; felt = G.Norm(felt) * 0.9f; felt.y = -0.42f; felt = G.Norm(felt); }
            // Legs and hips are a pendulum of their own: they arrive late and swing through.
            float w = sw.grounded ? 14f : 8.5f, z = sw.grounded ? 1f : 0.42f;
            _hangV += ((felt - _hang) * (w * w) - _hangV * (2f * z * w)) * dt;
            _hang = G.Norm(_hang + _hangV * dt);
            if (_fresh) { _hang = felt; _hangV = Vector3.zero; }

            // Curl up for flips and vaults.
            float curl = flip.on ? G.Smooth(0f, 0.2f, flip.t) * (1f - G.Smooth(0.62f, 0.85f, flip.t)) * (flip.kind == FlipKind.Front ? 0.95f : flip.kind == FlipKind.Back ? 0.15f : 0.25f) - (flip.kind == FlipKind.Back ? 0.45f * G.Smooth(0.25f, 0.5f, flip.t) * (1f - G.Smooth(0.7f, 0.9f, flip.t)) : 0f)
                : sw.vaulting > 0f ? 0.7f : 0f;
            _curlV += ((curl - _curl) * 400f - _curlV * 30f) * dt; _curl += _curlV * dt;

            Vector3 up = _hang * -1f;
            Basis hb = Upright(up, face), cb = Upright(G.Norm(Vector3.Lerp(G.Up, up, sw.grounded ? 0.75f : 0.45f)), face);
            hb = hb * new Basis(G.Right, _curl * 0.9f); cb = cb * new Basis(G.Right, -_curl * 0.35f);

            // Shoulders turn and tip towards whichever hand reaches further.
            float twist = 0f, tip = 0f;
            for (int i = 0; i < 2; i++)
            {
                Vector3 r = cb.Undo(hands[i].at.o - neck); float m = i == 1 ? 1f : -1f;
                twist += m * Mathf.Clamp(-r.z - 0.15f, -0.4f, 0.55f) * 0.55f; tip += m * Mathf.Clamp(r.y + 0.15f, -0.5f, 0.6f) * 0.30f;
            }
            if (!_fresh) cb = cb * new Basis(G.Up, Mathf.Clamp(twist, -0.45f, 0.45f)) * new Basis(G.Back, Mathf.Clamp(tip, -0.3f, 0.3f));
            // A run twists the hips against the shoulders.
            hb = hb * new Basis(G.Up, Mathf.Sin(_phase * G.Tau) * 0.14f * _gait) * new Basis(G.Back, Mathf.Cos(_phase * G.Tau) * 0.05f * _gait);

            Vector3 skull = head.o + head.b * ((SKULL - EYE) * s);
            neck = skull + cb * ((NECK - SKULL) * s);
            if (firstPerson) neck += cb.z * (0.085f * G.Smooth(0.15f, 0.95f, head.b.z.y) * s);      // looking down, your chest makes way for your feet
            chest = cb; pelvis = hb;
            Basis mb = Basis.Slerp(cb, hb, 0.5f);
            Vector3 at = neck + cb * ((CHEST - NECK) * s), mid = at + mb * ((SPINE - CHEST) * s);
            hips = mid + hb * ((PELVIS - SPINE) * s);
            Put(_chest, cb, at); Put(_spine, mb, mid); Put(_hips, hb, hips);
            for (int i = 0; i < 2; i++) shoulder[i] = at + cb * ((Side(SHOULDER, i == 1 ? 1f : -1f) - CHEST) * s);

            // The mask is one piece with the collar: the neck bends half way between the chest and the head.
            if (_mask.activeSelf == firstPerson) _mask.SetActive(!firstPerson);
            Basis nb = Basis.Slerp(cb, head.b, 0.5f); Vector3 stem = SKULL - NECK;
            Put(_neck, new Basis(G.Arc(G.Norm(nb * stem), G.Norm(skull - neck)) * nb.Quat()), neck); Put(_head, head.b, skull);
        }

        /// y along up, facing as near to face as that allows.
        static Basis Upright(Vector3 up, in Basis face)
        {
            Vector3 x = G.Norm(face.x - up * G.Dot(face.x, up)), z = G.Cross(x, up);
            return new Basis(x, up, z);
        }

        void Put(int bone, in Basis b, Vector3 at)
        {
            Transform t = _pack.bones[bone].t;
            t.localPosition = U.Pos(at); t.localRotation = U.Rot(b); t.localScale = Vector3.one * scale;
        }

        // ---- arms --------------------------------------------------------------------------------------------------

        void Arms(float dt, HandView[] hands)
        {
            for (int i = 0; i < 2; i++)
            {
                float m = i == 1 ? 1f : -1f;
                Vector3 to = hands[i].at.o - shoulder[i]; float far = G.Len(to);
                // The whole shoulder goes along with a long reach.
                Vector3 sh = shoulder[i] + G.Norm(to) * (0.055f * G.Smooth(0.40f, 0.62f, far) * scale) + chest.y * (0.030f * G.Smooth(0.1f, 0.5f, G.Dot(to, chest.y)) * scale);
                hands[i].Reach(sh, chest, dt, scale);
                // Ends exactly where the drawn forearm begins, whatever that costs at the shoulder.
                Vector3 end = hands[i].SleeveEnd, dir = G.Norm(end - sh);
                Quaternion rest = chest.Quat(); Vector3 was = chest * Side(ARM, m);
                var arm = new Basis(G.Arc(was, dir) * rest);
                Vector3 at = end - dir * (HandView.UPPER * scale), slack = at - sh;
                at = sh + G.Limit(slack, 0.10f);
                Put(_limb[i, 1], arm, at);
                Put(_limb[i, 0], Basis.Slerp(chest, arm, 0.5f), Vector3.Lerp(shoulder[i], at, 0.5f));
            }
        }

        // ---- legs --------------------------------------------------------------------------------------------------

        /// Points out of the wall you hold on to, level.
        static Vector3 Wall(Swinger sw)
        {
            Vector3 n = Vector3.zero;
            for (int i = 0; i < 2; i++) if (sw.grabbing[i]) n += V(sw.grabN[i].x, 0, sw.grabN[i].z);
            return G.Norm(n);
        }

        float FloorAt(Swinger sw, Vector3 rel)
        {
            Vector3 p = sw.pos + V(rel.x, 0.45f, rel.z);
            if (G.Len(sw.groundVel) < 0.01f && sw.world.Raycast(p, G.Down, 0.85f)) return p.y - sw.world.hitT;
            return sw.pos.y;
        }

        void Legs(float dt, Swinger sw, in Basis face, Vector3 fwd, Vector3 going, float speed, Flip flip)
        {
            float s = scale, thigh = G.Dist(HIP, KNEE) * s, shin = G.Dist(KNEE, ANKLE) * s;
            bool climb = sw.Holding; Vector3 wn = climb ? Wall(sw) : Vector3.zero;
            float run = Mathf.Clamp01((speed - 1.4f) / 5.5f);
            bool sliding = sw.grounded && speed > T.RUN_SPEED * 1.12f;
            _slide += ((sliding ? 1f : 0f) - _slide) * G.Ease(dt, 10f);
            _gait += ((sw.grounded && !sliding && speed > 0.7f ? 1f : 0f) - _gait) * G.Ease(dt, 11f);
            float beat = Mathf.Lerp(0.95f, 2.45f, run), duty = Mathf.Lerp(0.62f, 0.28f, run), reach = Mathf.Min(speed * duty / (2f * beat), 0.46f * s);
            float before = _phase; if (sw.grounded) _phase = Mathf.Repeat(_phase + dt * beat * Mathf.Clamp01(speed / 0.9f), 1f);
            Vector3 dir = speed > 0.05f ? going / speed : fwd;

            // Seconds until the ground, looking along the way you fall.
            float ttg = 9f;
            if (!sw.grounded && !climb && sw.vel.y < -1f)
            {
                float d = 40f; Vector3 v = G.Norm(sw.vel);
                if (sw.world.Raycast(sw.pos + G.Up * 0.3f, v, d) && sw.world.hitN.y > 0.5f) ttg = sw.world.hitT / Mathf.Max(G.Len(sw.vel), 1f);
            }

            for (int i = 0; i < 2; i++)
            {
                Foot f = _feet[i]; float m = i == 1 ? 1f : -1f; int k = (m > 0f) == (_lead > 0f) ? 0 : 1;
                if (flip.on && flip.kind == FlipKind.Left) k = i == 1 ? 0 : 1;
                if (flip.on && flip.kind == FlipKind.Right) k = i == 0 ? 0 : 1;
                Vector3 joint = hips + pelvis * ((Side(HIP, m) - PELVIS) * s);

                // 1. In the air: joint angles on springs, so legs swing through and settle.
                Leg goal = AirPose(sw, flip, ttg, k);
                float w = flip.on ? 24f : sw.vaulting > 0f ? 20f : 10.5f, z = flip.on ? 0.72f : 0.55f;
                for (int q = 0; q < 5; q++)
                {
                    f.v[q] += (w * w * (goal[q] - f.x[q]) - 2f * z * w * f.v[q]) * dt; f.x[q] += f.v[q] * dt;
                    if (_fresh) { f.x[q] = goal[q]; f.v[q] = 0f; }
                }
                if (f.x[2] < 0.03f) { f.x[2] = 0.03f; f.v[2] = Mathf.Max(f.v[2], 0f); }           // knees do not bend forwards
                Basis tb = pelvis * new Basis(G.Back, f.x[1] * m) * new Basis(G.Right, f.x[0]) * new Basis(G.Up, f.x[4] * m), sb = tb * new Basis(G.Right, -f.x[2]), fb = sb * new Basis(G.Right, f.x[3]);
                Vector3 kneeAir = joint + tb * (Side(THIGH, m) * s), ankleAir = kneeAir + sb * (Side(SHIN, m) * s);

                // 2. On something: where this foot belongs.
                Vector3 pole = tb.z * -1f, ankle = ankleAir; Basis foot = fb; float toe = 0f, want = 0f;
                if (sw.grounded)
                {
                    want = 1f; f.wall = false;
                    Ground(dt, sw, f, i, m, face, fwd, dir, going, speed, run, duty, reach, before, out Vector3 a, out Basis b, out toe);
                    ankle = a; foot = b;
                    pole = G.Norm(fwd + face.x * (0.14f * m) + G.Up * 0.15f);
                }
                else if (climb && wn != Vector3.zero && OnWall(dt, sw, f, i, m, face, wn, out Vector3 a, out Basis b))
                {
                    want = 1f; ankle = a; foot = b; toe = 0.35f;
                    pole = G.Norm(wn * -0.35f + G.Up * 0.75f + face.x * (0.70f * m));
                }
                else f.fresh = true;
                f.plant += (want - f.plant) * G.Ease(dt, want > 0.5f ? 18f : 9f);
                if (_fresh) f.plant = want;
                if (want < 0.5f) { ankle = f.ankle; foot = f.turn; } else { f.ankle = ankle; f.turn = foot; }
                ankle = ankleAir + (ankle - ankleAir) * f.plant; foot = Basis.Slerp(fb, foot, f.plant); pole = G.Norm(tb.z * -(1f - f.plant) + pole * f.plant); toe *= f.plant;

                // 3. Knee between hip and ankle.
                Vector3 d = ankle - joint; float full = G.Len(d), l = Mathf.Clamp(full, 0.16f * s, (thigh + shin) * 0.9985f); Vector3 u = full > 1e-4f ? d / full : G.Down;
                ankle = joint + u * l;
                float along = (thigh * thigh - shin * shin + l * l) / (2f * l);
                Vector3 side = pole - u * G.Dot(pole, u); side = G.Len(side) > 1e-3f ? G.Norm(side) : fwd;
                Vector3 knee = joint + u * along + side * Mathf.Sqrt(Mathf.Max(thigh * thigh - along * along, 0f));
                Basis tq = Aim(knee - joint, side) * Aim(Side(KNEE, m) - Side(HIP, m), G.Forward).Inverse(), sq = Aim(ankle - knee, side) * Aim(Side(ANKLE, m) - Side(KNEE, m), G.Forward).Inverse();
                Put(_limb[i, 2], Basis.Slerp(pelvis, tq, 0.5f), joint); Put(_limb[i, 3], tq, joint);
                Put(_limb[i, 4], Basis.Slerp(tq, sq, 0.5f), knee); Put(_limb[i, 5], sq, knee);
                Put(_limb[i, 6], Basis.Slerp(sq, foot, 0.5f), ankle); Put(_limb[i, 7], foot, ankle);
                Put(_limb[i, 8], foot * new Basis(G.Right, toe), ankle + foot * ((Side(BALL, m) - Side(ANKLE, m)) * s));
            }
        }

        /// Bone frame: y back along the bone, -z towards the bend.
        static Basis Aim(Vector3 along, Vector3 bend)
        {
            Vector3 y = G.Norm(along) * -1f, z = G.Norm(bend - y * G.Dot(bend, y)) * -1f;
            return new Basis(G.Cross(y, z), y, z);
        }

        void Ground(float dt, Swinger sw, Foot f, int i, float m, in Basis face, Vector3 fwd, Vector3 dir, Vector3 going, float speed, float run, float duty, float reach, float before, out Vector3 ankle, out Basis foot, out float toe)
        {
            float s = scale;
            var under = V(hips.x, 0, hips.z);
            // Standing: feet stay where they are until they are out of place, then one steps.
            Vector3 home = under + face.x * (0.105f * m * s) + fwd * (0.02f - 0.035f * m) * s; float homeYaw = yaw - 0.12f * m;
            Vector3 homeW = sw.pos + home; homeW.y = FloorAt(sw, home);
            if (f.fresh) { f.at = homeW; f.yaw = homeYaw; f.step = 1f; f.fresh = false; f.n = G.Up; }
            f.at += sw.groundVel * dt; f.from += sw.groundVel * dt; f.to += sw.groundVel * dt;
            Foot other = _feet[1 - i];
            if (f.step >= 1f && other.step >= 0.65f && _gait < 0.5f && _slide < 0.5f)
            {
                Vector3 e = homeW - f.at;
                if (G.Flat(e) > 0.15f * s || Mathf.Abs(e.y) > 0.05f || Mathf.Abs(Diff(f.yaw, homeYaw)) > 0.5f)
                {
                    f.from = f.at; f.fromYaw = f.yaw; f.step = 0f;
                    f.to = homeW + G.Limit(going, 2f) * 0.10f; f.toYaw = homeYaw;
                }
            }
            float lift = 0f, pitch = 0f;
            Vector3 still = f.at; float turn = f.yaw;
            if (f.step < 1f)
            {
                f.step = Mathf.Min(1f, f.step + dt / 0.24f);
                float q = G.Smooth(0f, 1f, f.step);
                still = f.from + (f.to - f.from) * q; turn = f.fromYaw + Diff(f.fromYaw, f.toYaw) * q;
                lift = Mathf.Sin(f.step * Mathf.PI) * 0.075f; pitch = Mathf.Sin(f.step * G.Tau) * -0.28f;
                f.at = still; f.yaw = turn;
                if (f.step >= 1f) stepped = 0.25f;
            }
            Vector3 p = still - sw.pos; toe = 0f;

            // Moving: a planted foot travels back exactly as fast as you go forwards, the other one swings through.
            if (_gait > 0.01f)
            {
                float ph = Mathf.Repeat(_phase + (i == 1 ? 0.5f : 0f), 1f), x, y, tilt, bend = 0f;
                if (ph < duty)
                {
                    float q = ph / duty; x = reach * (1f - 2f * q); y = 0f;
                    tilt = Mathf.Lerp(0.30f, 0.05f, run) * (1f - G.Smooth(0f, 0.25f, q)) - Mathf.Lerp(0.55f, 0.75f, run) * G.Smooth(0.55f, 1f, q);
                    bend = G.Smooth(0.55f, 1f, q) * Mathf.Lerp(0.5f, 0.7f, run);
                }
                else
                {
                    float q = (ph - duty) / (1f - duty); x = -reach * Mathf.Cos(q * Mathf.PI) - reach * 0.25f * Mathf.Sin(q * G.Tau) * run;
                    float up = Mathf.Sin(Mathf.PI * Mathf.Pow(q, Mathf.Lerp(0.85f, 0.62f, run)));
                    y = up * Mathf.Lerp(0.085f, 0.40f, run) * s;
                    tilt = -Mathf.Lerp(0.55f, 0.75f, run) * (1f - G.Smooth(0f, 0.35f, q)) - Mathf.Lerp(0f, 0.75f, run) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(q * 1.6f)) + Mathf.Lerp(0.30f, 0.05f, run) * G.Smooth(0.7f, 1f, q);
                }
                float last = Mathf.Repeat(before + (i == 1 ? 0.5f : 0f), 1f);
                if (last > 0.8f && ph < 0.2f && _gait > 0.6f) stepped = Mathf.Lerp(0.35f, 0.9f, run);
                Vector3 g = under + face.x * (Mathf.Lerp(0.095f, 0.065f, run) * m * s) + dir * (x + 0.03f * run) + fwd * (0.02f * s);
                g.y = FloorAt(sw, g) - sw.pos.y;
                p += (g - p) * _gait; lift = Mathf.Lerp(lift, y, _gait); pitch = Mathf.Lerp(pitch, tilt, _gait); toe = bend * _gait;
                turn += Diff(turn, yaw - 0.06f * m) * _gait;
                f.at = sw.pos + p; f.yaw = turn;                                        // stop here and this is where you stand
            }
            // Sliding out a fast landing: skater's stance, soles down.
            if (_slide > 0.01f)
            {
                Vector3 g = under + dir * ((k(i) ? 0.40f : -0.20f) * s) + face.x * (0.13f * m * s); g.y = FloorAt(sw, g) - sw.pos.y;
                p += (g - p) * _slide; lift *= 1f - _slide; pitch = Mathf.Lerp(pitch, k(i) ? 0.22f : -0.30f, _slide); toe = Mathf.Lerp(toe, k(i) ? 0f : 0.30f, _slide);
                f.at = sw.pos + p;
            }
            // Tilting pivots on the heel or the ball of the foot, whichever is down.
            foot = new Basis(G.Up, turn) * new Basis(G.Right, pitch);
            Vector3 pivot = pitch > 0f ? V(0, -SOLE, 0.055f) : V(0, -SOLE, BALL.z - ANKLE.z);
            var level = new Basis(G.Up, turn);
            ankle = V(p.x, p.y + lift + SOLE * s, p.z) + level * (pivot * s) - foot * (pivot * s);
            bool k(int leg) => (leg == 1) == (_lead > 0f);
        }

        /// Climbing: the balls of your feet on the wall, stepping up one after the other.
        bool OnWall(float dt, Swinger sw, Foot f, int i, float m, in Basis face, Vector3 n, out Vector3 ankle, out Basis foot)
        {
            float s = scale; ankle = Vector3.zero; foot = Basis.Identity;
            Vector3 right = G.Norm(G.Cross(n * -1f, G.Up));
            bool drag = sw.skid != Vector3.zero;
            Vector3 home = sw.pos + hips + right * (0.15f * m * s) + G.Up * ((drag ? -0.62f : -0.47f - 0.13f * m) * s);
            // Is there wall there at all? It may be the lip of a roof, or a lamp post.
            if (!sw.world.Raycast(home + n * 0.25f, n * -1f, 1.15f)) return false;
            home = home + n * 0.25f - n * sw.world.hitT;
            if (f.fresh || !f.wall) { f.at = home; f.step = 1f; f.fresh = false; f.wall = true; }
            if (drag) f.at = home;
            else if (f.step >= 1f && _feet[1 - i].step >= 0.7f && G.Dist(home, f.at) > 0.20f * s) { f.from = f.at; f.to = home + G.Limit(sw.vel, 3f) * 0.08f; f.step = 0f; }
            float off = 0f;
            if (f.step < 1f)
            {
                f.step = Mathf.Min(1f, f.step + dt / 0.20f);
                f.at = f.from + (f.to - f.from) * G.Smooth(0f, 1f, f.step); off = Mathf.Sin(f.step * Mathf.PI) * 0.09f;
                if (f.step >= 1f) stepped = 0.35f;
            }
            // Toes up the wall, heel hanging back.
            Vector3 toes = G.Norm(G.Up * 0.80f - n * 0.62f + right * (0.25f * m)), y = G.Norm(n * 0.80f + G.Up * 0.62f); y = G.Norm(y - toes * G.Dot(y, toes));
            foot = new Basis(G.Cross(y, toes * -1f), y, toes * -1f);
            Vector3 ball = (Side(BALL, m) - Side(ANKLE, m)) * s;
            ankle = f.at - sw.pos + n * (off + 0.035f * s) - foot * ball;
            return true;
        }
    }
}
