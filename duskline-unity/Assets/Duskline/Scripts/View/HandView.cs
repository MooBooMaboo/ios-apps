using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    public enum Pose { Rest, Aim, Splay, Hold, Squeeze, Cling, Glide, Brace, ThumbsUp, Tuck }

    /// One glove: 31 bones, a pose library on springs, the forearm hinged at the wrist, and the winch.
    /// Its own space is the controller's grip space: back of the hand +X on the right hand, fingers -Y,
    /// thumb -Z. The left hand is the mirror image. Everything outside is relative to the rig.
    public class HandView
    {
        static readonly string[] Fingers = { "index", "middle", "ring", "pinky", "thumb" };
        public static readonly Vector3 WRIST = new Vector3(0.0362f, 0.052f, 0.0095f), NOZZLE = new Vector3(0.0697f, 0.060f, 0.0095f), ROTOR = new Vector3(0.0795f, 0.152f, 0.0095f);
        /// Where a held line runs: the middle of the closed fist.
        public static readonly Vector3 PALM = new Vector3(0.0005f, -0.026f, 0.010f);
        public static readonly Vector3 TIPS = new Vector3(0.010f, -0.115f, -0.004f);
        /// The line's way through the hand, from the winch round the heel and up through the fist.
        public static readonly Vector3[] THREAD = { new Vector3(0.050f, 0.030f, 0.062f), new Vector3(0.012f, 0f, 0.066f), PALM + new Vector3(0.001f, 0.003f, 0.028f), PALM, PALM + new Vector3(-0.001f, -0.004f, -0.030f) };
        public const float UPPER = 0.29f, FORE = 0.238f;

        /// Radians. Four fingers: spread (towards the little finger), knuckle, middle joint, end joint.
        /// Thumb: flex, sideways, twist, middle joint, end joint.
        static readonly float[][] Poses = {
            new[] { -0.03f, 0.22f, 0.38f, 0.22f, 0.0f, 0.32f, 0.46f, 0.26f, 0.03f, 0.40f, 0.52f, 0.28f, 0.08f, 0.44f, 0.54f, 0.28f, 0.10f, 0.0f, 0.0f, 0.20f, 0.22f },
            new[] { -0.02f, 0.08f, 0.10f, 0.06f, 0.02f, 0.78f, 1.10f, 0.60f, 0.03f, 0.95f, 1.25f, 0.65f, 0.05f, 1.02f, 1.25f, 0.65f, 0.55f, 0.32f, -0.70f, 0.25f, 0.30f },
            new[] { -0.20f, -0.20f, 0.05f, 0.02f, -0.05f, -0.26f, 0.04f, 0.02f, 0.11f, -0.22f, 0.06f, 0.03f, 0.30f, -0.14f, 0.10f, 0.05f, -0.28f, 0.16f, -0.10f, -0.12f, -0.14f },
            new[] { 0.02f, 1.05f, 1.48f, 0.85f, 0.0f, 1.12f, 1.55f, 0.88f, -0.02f, 1.16f, 1.56f, 0.88f, -0.05f, 1.16f, 1.52f, 0.86f, 0.59f, 0.28f, -0.79f, 0.22f, 0.73f },
            new[] { 0.02f, 1.22f, 1.70f, 1.05f, 0.0f, 1.30f, 1.74f, 1.08f, -0.02f, 1.34f, 1.76f, 1.08f, -0.06f, 1.34f, 1.72f, 1.05f, 0.52f, 0.14f, -0.66f, 0.39f, 1.00f },
            new[] { -0.16f, -0.12f, 0.62f, 0.55f, -0.04f, -0.16f, 0.66f, 0.58f, 0.09f, -0.12f, 0.66f, 0.58f, 0.24f, -0.04f, 0.60f, 0.52f, -0.15f, 0.12f, 0.0f, 0.18f, 0.45f },
            new[] { -0.12f, 0.02f, 0.20f, 0.12f, -0.03f, 0.06f, 0.24f, 0.14f, 0.07f, 0.10f, 0.28f, 0.16f, 0.20f, 0.12f, 0.30f, 0.16f, -0.12f, 0.10f, 0.0f, 0.05f, 0.05f },
            new[] { -0.18f, -0.30f, 0.18f, 0.08f, -0.05f, -0.34f, 0.16f, 0.08f, 0.10f, -0.32f, 0.18f, 0.08f, 0.26f, -0.24f, 0.22f, 0.10f, -0.22f, 0.14f, -0.05f, 0.0f, 0.0f },
            new[] { 0.02f, 1.22f, 1.70f, 1.05f, 0.0f, 1.30f, 1.74f, 1.08f, -0.02f, 1.34f, 1.76f, 1.08f, -0.06f, 1.34f, 1.72f, 1.05f, -0.40f, -0.36f, -0.11f, -0.30f, 0.10f },
            new[] { 0.0f, 0.55f, 0.85f, 0.45f, 0.0f, 0.62f, 0.92f, 0.48f, 0.0f, 0.68f, 0.95f, 0.50f, 0.02f, 0.70f, 0.95f, 0.50f, 0.25f, 0.10f, -0.30f, 0.20f, 0.35f },
        };
        /// Seconds before each finger follows a new pose: index, middle, ring, little, thumb.
        static readonly float[] None = { 0, 0, 0, 0, 0 };
        static float[] Ripple(Pose p) => p == Pose.Hold ? _hold : p == Pose.Splay ? _splay : p == Pose.Rest ? _rest_ : None;
        static readonly float[] _hold = { 0.105f, 0.075f, 0.045f, 0.02f, 0.13f }, _splay = { 0f, 0.012f, 0.024f, 0.036f, 0f }, _rest_ = { 0.06f, 0.03f, 0f, 0.05f, 0.02f };
        static float Snap(Pose p) => p == Pose.Hold ? 34f : p == Pose.Squeeze ? 30f : p == Pose.Splay ? 42f : p == Pose.Aim ? 24f : p == Pose.Brace ? 26f : p == Pose.Cling ? 28f : 17f;

        public readonly int side; public readonly float mirror;
        public Pose pose = Pose.Rest;
        public float held;                          // 0 = the line runs straight from the winch, 1 = through the fist
        public float rotorSpeed;
        public Xform at = Xform.Identity;           // the hand, relative to the rig
        public Vector3 elbow, wrist;                // relative to the rig
        public readonly Transform root;

        readonly Pack _pack; readonly Transform _arm, _rotor; readonly Material _glove, _sleeve;
        readonly int[] _bones = new int[30]; readonly Quaternion[] _rest; readonly int _cuff;
        readonly float[] _x = new float[21], _v = new float[21];
        Pose _from = Pose.Rest; float _since = 9f, _heldV, _clock, _glow = 1f, _turn; public float lit;          // lit: this is the hand to hit with
        Vector3 _kick, _kickV, _twist, _twistV;
        Quaternion _bend = Quaternion.identity;

        public HandView(int which, Transform frame)
        {
            side = which; mirror = which == 1 ? 1f : -1f; _clock = which * 3.7f;
            root = new GameObject(which == 1 ? "Right hand" : "Left hand").transform;
            root.SetParent(frame, false);
            _pack = new Pack(which == 1 ? "glove_right" : "glove_left");
            _pack.Rig(root);
            _rest = new Quaternion[_pack.bones.Count];
            for (int k = 0; k < _rest.Length; k++) _rest[k] = _pack.bones[k].turn;
            for (int f = 0; f < 5; f++)
                for (int k = 0; k < 3; k++) { _bones[f * 6 + k * 2] = _pack.bone[Fingers[f] + "_" + (k + 1)]; _bones[f * 6 + k * 2 + 1] = _pack.bone[Fingers[f] + "_" + (k + 1) + "h"]; }
            _cuff = _pack.bone["cuff"];
            _glove = Pack.Suit("glove"); _sleeve = Pack.Suit("arm");
            _pack.Put("glove_mesh", root, _glove);
            _arm = new GameObject("Forearm").transform; _arm.SetParent(root, false); _arm.localPosition = U.Pos(Side(WRIST));
            _pack.Put("arm_mesh", _arm, _sleeve).transform.localPosition = U.Pos(Side(WRIST) * -1f);
            _rotor = _pack.Put("rotor_mesh", _arm, _sleeve).transform; _rotor.localPosition = U.Pos(Side(ROTOR) - Side(WRIST));
            Settle(Pose.Rest);
        }

        public Vector3 Side(Vector3 p) => new Vector3(p.x * mirror, p.y, p.z);
        public void Show(bool on) { if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on); }

        public void SetPose(Pose p) { if (p == pose) return; _from = pose; pose = p; _since = 0f; }

        /// Jump straight to a pose, no animation.
        public void Settle(Pose p)
        {
            pose = p; _from = p; _since = 9f;
            for (int i = 0; i < 21; i++) { _x[i] = Poses[(int)p][i]; _v[i] = 0f; }
            Apply();
        }

        /// A shove felt by the whole hand, in its own metres (and a little wrist roll).
        public void Kick(Vector3 v, Vector3 turn) { _kickV += v; _twistV += turn; }

        /// The line has bitten: catch it. toward: relative to the rig.
        public void CatchLine(Vector3 toward) { Kick(at.b.Undo(toward) * 0.85f, new Vector3(0, 0, -5f * mirror)); _glow = 3.2f; }
        public void ThrowLine() { Kick(new Vector3(0.18f * mirror, 0.55f, 0), new Vector3(0, 0, 4f * mirror)); _glow = 2.4f; }

        /// grip: the controller's pose. trigger, squeeze, wind: 0..1. wantsLine: the fist holds it.
        public void Update(float dt, in Xform grip, float trigger, float squeeze, float wind, bool wantsLine, float tension)
        {
            // Fingers are stiff springs: at ten frames a second they fly apart for good unless they get there in small steps.
            while (dt > 0.02f) { Update(0.0167f, grip, trigger, squeeze, wind, wantsLine, tension); dt -= 0.0167f; }
            _clock += dt; _since += dt;
            const float w = 260f;
            _kickV += (_kick * (-w * 1.4f) - _kickV * 24f) * dt; _kick += _kickV * dt;
            _twistV += (_twist * -w - _twistV * 20f) * dt; _twist += _twistV * dt;
            // A loaded line trembles.
            Vector3 shake = new Vector3(Mathf.Sin(_clock * 71f), Mathf.Sin(_clock * 83f + 1f), Mathf.Sin(_clock * 64f + 2f)) * (0.0009f * G.Smooth(0.35f, 1f, tension));
            Vector3 tw = G.Limit(_twist, 0.5f);
            at = grip * new Xform(Basis.Euler(tw.x, tw.y, tw.z), G.Limit(_kick, 0.05f) + shake);
            U.PutLocal(root, at);

            // The line jumps into the palm a beat before the fingers land on it.
            float goal = wantsLine ? 1f : 0f, hw = wantsLine ? 26f : 40f;
            _heldV += (hw * hw * (goal - held) - 2f * (wantsLine ? 0.62f : 1f) * hw * _heldV) * dt;
            held = Mathf.Clamp(held + _heldV * dt, -0.1f, 1.25f);

            float[] late = Ripple(pose); float snap = Snap(pose);
            bool easy = pose == Pose.Rest || pose == Pose.Glide;
            for (int i = 0; i < 21; i++)
            {
                int f = Mathf.Min(i / 4, 4), j = i - f * 4;
                float t = Poses[(int)(_since >= late[f] ? pose : _from)][i];
                // Life: slow drift at rest, flutter in the wind, trigger and grip squeeze through.
                float loose = easy ? 1f : pose == Pose.Aim ? 0.35f : 0.1f;
                if (j == 1 && f < 4) t += (Mathf.Sin(_clock * (0.9f + f * 0.13f) + f * 1.9f) * 0.045f + Mathf.Sin(_clock * (17f + f * 2.3f) + f) * 0.05f * wind) * loose;
                if (j == 0 && f < 4) t += Mathf.Sin(_clock * (13f + f * 1.7f) + f * 2f) * 0.02f * wind * loose;
                if (j > 0 && f < 4)
                {
                    if (f == 0 && easy) t += trigger * (j == 1 ? 0.35f : j == 2 ? 0.55f : 0.3f);
                    else if (f > 0 && easy) t += squeeze * (j == 1 ? 0.75f : j == 2 ? 0.9f : 0.5f);
                    else if (pose == Pose.Hold) t += squeeze * 0.10f;
                }
                _v[i] += (snap * snap * (t - _x[i]) - 2f * 0.72f * snap * _v[i]) * dt;
                _x[i] += _v[i] * dt;
            }
            Apply();

            _turn = Mathf.Repeat(_turn + rotorSpeed * dt, G.Tau);
            _rotor.localRotation = U.Rot(G.Around(G.Right, _turn));
            _glow = Mathf.Lerp(_glow, 1f + 0.5f * tension, G.Ease(dt, 7f));
            _glove.SetFloat("_Glow", _glow + 3f * lit); _sleeve.SetFloat("_Glow", _glow); _sleeve.SetFloat("_Gauge", tension);
        }

        void Apply()
        {
            for (int f = 0; f < 5; f++)
            {
                bool thumb = f == 4; int o = f * 4;
                float sideways = (thumb ? _x[o + 1] : _x[o]) * mirror;
                for (int k = 0; k < 3; k++)
                {
                    float flex = thumb ? (k == 0 ? _x[o] : _x[o + 2 + k]) : _x[o + 1 + k];
                    for (int h = 0; h < 2; h++)
                    {
                        float part = h == 1 ? 0.5f : 1f;
                        Quaternion q = G.Around(G.Right, flex * part);
                        if (k == 0)
                        {
                            q = G.Around(G.Back, sideways * part) * q;
                            if (thumb) q = q * G.Around(G.Up, _x[o + 2] * mirror * part);
                        }
                        int b = _bones[f * 6 + k * 2 + h];
                        _pack.bones[b].t.localRotation = U.Rot(_rest[b] * q);
                    }
                }
            }
        }

        /// A last nudge, relative to the rig.
        public void Move(in Xform by) { at = by * at; U.PutLocal(root, at); }

        /// Finds the elbow between the wrist and a shoulder, and turns the forearm to it. All relative to the rig.
        /// Returns how far the hand is out of reach.
        public float Reach(Vector3 shoulder, in Basis torso, float dt, float scale)
        {
            wrist = at * Side(WRIST);
            float a = UPPER * scale, b = FORE;
            Vector3 d = wrist - shoulder; float full = G.Len(d), l = Mathf.Max(0.12f, G.Soft(full, (a + b) * 0.998f, 0.07f));
            Vector3 u = G.Norm(d);
            float along = (a * a - b * b + l * l) / (2f * l);
            // Elbows hang down and out, and swing behind you when the hand is high.
            Vector3 pole = torso * new Vector3(0.55f * mirror, -1f, 0.45f) + at.b * new Vector3(0.25f * mirror, 0.35f, 0f);
            pole = G.Norm(pole - u * G.Dot(pole, u));
            elbow = shoulder + u * along + pole * Mathf.Sqrt(Mathf.Max(a * a - along * along, 0f));
            BendTo(at.b.Undo(G.Norm(elbow - wrist)), G.Ease(dt, 24f));
            return Mathf.Max(0f, full - (a + b) * 0.995f);
        }

        public void BendTo(Vector3 dir, float k)
        {
            Vector3 axis = G.Cross(G.Up, dir); float l = G.Len(axis), ang = Mathf.Min(Mathf.Atan2(l, dir.y), 1.05f);
            Quaternion q = l > 1e-4f ? G.Around(axis / l, ang) : Quaternion.identity;
            _bend = Quaternion.Slerp(_bend, q, k);
            _arm.localRotation = U.Rot(_bend);
            _pack.bones[_cuff].t.localRotation = U.Rot(_rest[_cuff] * _bend);
        }

        /// Relative to the rig.
        public Vector3 Nozzle => at * (Side(WRIST) + G.Turn(_bend, Side(NOZZLE) - Side(WRIST)));
        public Vector3 Palm => at * Side(PALM);
        /// Where the forearm's own elbow end is drawn, which can lag the solved one a little.
        public Vector3 SleeveEnd => at * (Side(WRIST) + G.Turn(_bend, G.Up * FORE));
    }
}
