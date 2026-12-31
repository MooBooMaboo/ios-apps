using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// A body with weight: thirteen joints, bones between them, and muscles that hold a stance. Where it is hit the muscles give,
    /// and what is left of the push goes through the bones. Pushed too far off its feet it falls, and then it is only bones.
    public class Flesh
    {
        public const int HIP = 0, SHO = 2, HEAD = 4, ELB = 5, FIST = 7, KNEE = 9, FOOT = 11, N = 13;       // left; right is one more
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        /// Standing at rest, arms out: the model's own measures (Tools/build_foes.py), 1.8 m tall.
        public static readonly Vector3[] Rest = {
            V(-0.107f, 0.959f, 0.005f), V(0.107f, 0.959f, 0.005f), V(-0.217f, 1.416f, -0.019f), V(0.217f, 1.416f, -0.019f), V(0, 1.665f, -0.040f),
            V(-0.410f, 1.1995f, -0.019f), V(0.410f, 1.1995f, -0.019f), V(-0.5684f, 1.0218f, -0.019f), V(0.5684f, 1.0218f, -0.019f),
            V(-0.144f, 0.525f, -0.028f), V(0.144f, 0.525f, -0.028f), V(-0.198f, 0.073f, -0.013f), V(0.198f, 0.073f, -0.013f) };
        static readonly float[] Mass = { 11, 11, 11, 11, 5, 2.2f, 2.2f, 1.4f, 1.4f, 6, 6, 2.5f, 2.5f }, Thick = { 0.11f, 0.11f, 0.10f, 0.10f, 0.11f, 0.05f, 0.05f, 0.05f, 0.05f, 0.07f, 0.07f, 0.06f, 0.06f };

        struct Bone { public int a, b, kind; public float len; }                                               // kind 0: exactly this long, 1: at least, 2: at most
        static readonly Bone[] Bones = Build();
        static Bone[] Build()
        {
            var l = new List<Bone>(); void B(int a, int b) => l.Add(new Bone { a = a, b = b, len = G.Dist(Rest[a], Rest[b]) }); void Least(int a, int b, float d) => l.Add(new Bone { a = a, b = b, kind = 1, len = d });
            B(HIP, HIP + 1); B(SHO, SHO + 1); B(HIP, SHO); B(HIP + 1, SHO + 1); B(HIP, SHO + 1); B(HIP + 1, SHO); Least(HEAD, SHO, 0.20f); Least(HEAD, SHO + 1, 0.20f); Least(HEAD, HIP, 0.632f); Least(HEAD, HIP + 1, 0.632f);
            for (int s = 0; s < 2; s++) { B(SHO + s, ELB + s); B(ELB + s, FIST + s); B(HIP + s, KNEE + s); B(KNEE + s, FOOT + s); Least(SHO + s, FIST + s, 0.16f); Least(HIP + s, FOOT + s, 0.30f); Least(ELB + s, SHO + 1 - s, 0.30f); Least(FIST + s, HIP + 1 - s, 0.16f); }
            Least(KNEE, KNEE + 1, 0.13f); Least(FOOT, FOOT + 1, 0.11f); l.Add(new Bone { a = KNEE, b = KNEE + 1, kind = 2, len = 0.58f }); return l.ToArray();
        }

        public readonly Vector3[] p = new Vector3[N], v = new Vector3[N], goal = new Vector3[N]; public readonly float[] firm = new float[N];      // firm: 1 the muscle has it, 0 it hangs
        public bool busy, posed;          // swinging at somebody: every muscle does its own work
        public readonly int[] held = { -1, -1 }; public readonly Vector3[] hand = new Vector3[2];              // a joint in your left or right fist
        public readonly bool[] near = new bool[2]; public float light = 1f;      // your empty hands are close; how much of gravity it feels
        public float flail; public bool claws; public Vector3 claw; float _air;                                                                        // off the ground and not happy about it: how wildly the limbs go
        public Vector3 turn; Vector3 _spin;                                                                    // the head wrenched round by a blow, on top of where the neck holds it: an axis times radians
        public float tone = 1f;          // how much hold it still has on itself off its feet
        public bool asleep, tied, roped, stuck; public Vector3 rope; public float ropeLen = -1f, scale = 1f; public Vector3 wall; public bool touching;
        readonly Vector3[] _was = new Vector3[N], _goalWas = new Vector3[N], _n = new Vector3[N]; float _still; bool _slack;
        static readonly List<int> _ids = new List<int>();

        public Vector3 Middle => (p[0] + p[1] + p[2] + p[3]) * 0.25f;
        public Vector3 Goal => (goal[0] + goal[1] + goal[2] + goal[3]) * 0.25f;
        public Vector3 Vel { get { Vector3 s = Vector3.zero; float m = 0f; for (int k = 0; k < N; k++) { s += v[k] * Mass[k]; m += Mass[k]; } return s / m; } }
        /// All it has in it, height and speed; go: only the speed.
        float Energy(out float go) { go = 0f; float high = 0f; for (int k = 0; k < N; k++) { go += 0.5f * Mass[k] * G.Dot(v[k], v[k]); high += Mass[k] * T.GRAVITY * light * p[k].y; } return go + high; }
        /// How fast the trunk goes, without the limbs.
        public Vector3 pushed;          // what blows did to the speed of his trunk, wearing off
        public Vector3 Trunk => (v[0] + v[1] + v[2] + v[3]) * 0.25f;
        /// Which way the chest looks, whatever way up it is.
        public Basis Chest { get { Vector3 x = G.Norm(p[SHO + 1] - p[SHO]), z = G.Norm(G.Cross(x, p[SHO] + p[SHO + 1] - p[HIP] - p[HIP + 1])); return new Basis(x, G.Cross(z, x), z); } }

        public static int Of(Part q) => q == Part.Head ? HEAD : q == Part.Legs ? FOOT : q == Part.Gear ? FIST + 1 : SHO;
        public Vector3 At(Part q) => q == Part.Body ? Middle : q == Part.Legs ? (p[FOOT] + p[FOOT + 1]) * 0.5f : p[Of(q)];

        /// A blow lands at a place: the joints near it take it, and go soft for a moment.
        public void Hit(Vector3 at, Vector3 dv, float limp)
        {
            asleep = false; Vector3 had = Trunk;
            float face = G.Dist(p[HEAD], at) / scale; Vector3 wrench = G.Cross(at - (p[SHO] + p[SHO + 1]) * 0.5f, dv) * (WHIP * Mathf.Exp(-face * face * 11f) / scale); wrench.y *= 2.2f; _spin += wrench;
            for (int k = 0; k < N; k++) { float d = G.Dist(p[k], at) / scale; d *= d; bool trunk = k < HEAD; v[k] += dv * (Mathf.Exp(-d * 11f) * 5f / (Mass[k] + 2.5f) + (trunk ? ROCK : 0f)); firm[k] = Mathf.Min(firm[k], 1f - limp * Mathf.Max(trunk ? 0.8f : k >= KNEE ? 0.6f : 0f, Mathf.Exp(-d * 3.5f))); } pushed += Trunk - had;
        }

        const float ROCK = 0.16f, WHIP = 3.2f, NECK = 15f, GRIP = 9f;          // ROCK: how much of a blow goes through all of him. GRIP: m/s² a floor or a wall takes off whatever slides on it

        /// The whole body changes speed by dv. A part that is pulled takes three times its share, so the rest trails behind it.
        public void Shove(Vector3 dv, int by = -1)
        {
            asleep = false; float all = 0f, share = 0f; bool Near(int k) => by == FOOT ? k >= KNEE : by == HEAD ? k == HEAD || k == SHO || k == SHO + 1 : by == FIST + 1 ? k == FIST + 1 || k == ELB + 1 || k == SHO + 1 : false;
            for (int k = 0; k < N; k++) { all += Mass[k]; share += Mass[k] * (Near(k) ? 2.2f : 0.7f); }
            for (int k = 0; k < N; k++) v[k] += by < 0 ? dv : dv * ((Near(k) ? 2.2f : 0.7f) * all / share);
        }

        /// Taken along by something: no push, no lag.
        public void Carry(Vector3 d) { for (int k = 0; k < N; k++) { p[k] += d; _goalWas[k] += d; } asleep = false; }

        /// Getting up: what the muscles go for starts where he lies and ends where he stands, so nobody shoots up off the floor.
        public void Lie(Vector3 at) { for (int k = 0; k < N; k++) { _lay[k] = p[k] - at; _goalWas[k] = p[k]; v[k] = Vector3.zero; firm[k] = 1f; } }
        public void Lead(Vector3 at, float up) { for (int k = 0; k < N; k++) goal[k] = G.Lerp(at + _lay[k], goal[k], up); }
        readonly Vector3[] _lay = new Vector3[N];
        /// Just here, standing.
        public void Place() { for (int k = 0; k < N; k++) { p[k] = _goalWas[k] = goal[k]; v[k] = Vector3.zero; firm[k] = 1f; } }
        /// Exactly there, no muscle in it: a move made beforehand. What the joints did in between is the speed they have when it is over. floor: nothing goes below that.
        public void Follow(float dt, float floor) { for (int k = 0; k < N; k++) { Vector3 to = goal[k]; to.y = Mathf.Max(to.y, floor + Thick[k] * scale); v[k] = dt > 1e-4f ? (to - p[k]) / dt : Vector3.zero; p[k] = _goalWas[k] = goal[k] = to; firm[k] = 1f; } asleep = false; pushed = _spin = turn = Vector3.zero; }
        public void Limp() { for (int k = 0; k < N; k++) firm[k] = 0f; asleep = false; }

        /// One frame. up: the muscles know where to be. Otherwise only a little tension is left. Returns the hardest knock the trunk took.
        /// still: his time all but stands still after a hit. Your fist does not, so what it moves then must not count as speed: it would all come out at once afterwards.
        public float Step(float dt, SolidWorld w, bool up, float rate, float tone, bool still = false)
        {
            touching = false; if (dt <= 0f) return 0f; _air += dt; _slack = !up || held[0] >= 0 || held[1] >= 0;          // a pose somebody made is right as it is
            _spin += (turn * (-NECK * NECK) - _spin * (0.7f * NECK)) * dt; turn = G.Limit(turn + _spin * dt, 0.95f);       // a neck is a spring: back, past the middle, still
            bool any = held[0] >= 0 || held[1] >= 0 || near[0] || near[1];
            if (up)
            {
                bool calm = !any && !busy; for (int k = 0; k < N; k++) { firm[k] = Mathf.Min(1f, firm[k] + dt * rate); calm &= firm[k] >= 1f && G.Dist2(p[k], _goalWas[k]) < 0.0009f; }
                if (calm) { for (int k = 0; k < N; k++) { v[k] = (goal[k] - p[k]) / dt; p[k] = _goalWas[k] = goal[k]; } return 0f; }
            }
            else if (asleep && !any) return 0f;
            bool alone = !up && !any && ropeLen < 0f; float had = alone ? Energy(out _) : 0f;
            float top = 0f, knock = 0f; for (int k = 0; k < N; k++) { float s = G.Len(v[k]); if (s > 28f) v[k] *= 28f / s; top = Mathf.Max(top, s); }
            int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Min(top, 28f) * dt / 0.08f), 2, 10); float h = dt / n; w.Near(Middle, 1.3f * scale + Mathf.Min(top, 28f) * dt, _ids);
            Vector3 drift = Vel; Basis chest = Chest; Vector3 mid = Middle, own = (Rest[0] + Rest[1] + Rest[2] + Rest[3]) * 0.25f; var from = _goalWas;
            for (int q = 0; q < n; q++)
            {
                Vector3 lent = Vector3.zero;
                for (int k = 0; k < N; k++)
                {
                    _was[k] = p[k]; _n[k] = Vector3.zero; float m = up ? firm[k] : 0f; v[k].y -= T.GRAVITY * light * (1f - m) * h;
                    if (up) { v[k] += (G.Lerp(from[k], goal[k], (q + 1f) / n) - p[k]) * (900f * m * m * h); v[k] = G.Lerp(v[k], (goal[k] - from[k]) / dt, 1f - Mathf.Exp(-52f * m * Mathf.Sqrt(m) * h)); }
                    else if (tone > 0f && k > HEAD) { Vector3 to = mid + (drift * (q * h)) + chest * (Loose(k) + (flail > 0f ? Kick(k, _air) * flail : Vector3.zero) - own) * scale; bool arm = claws && (k == FIST || k == FIST + 1); if (arm) to = claw + chest.x * (k == FIST ? -0.06f : 0.06f); Vector3 dv = (to - p[k]) * (tone * (arm ? 150f : claws ? 90f : 60f) * h); v[k] += dv; lent += dv * Mass[k]; }
                    v[k] *= 1f - (up || top > 1.2f ? 0.35f : 9f) * h; p[k] += v[k] * h;
                }
                if (!up) Drag(h);
                if (lent != Vector3.zero) for (int k = 0; k < HEAD; k++) { v[k] -= lent / 44f; p[k] -= lent * (h / 44f); }          // limbs push off the trunk, not off thin air: nobody creeps along the floor
                for (int it = 0; it < 8; it++) { if (it % 4 == 3 && _slack) Joints(); Hold(); Touch(w); }
                if (!stuck) { Pull(HIP, HIP + 1, 0.214f * scale, 0); Pull(SHO, SHO + 1, 0.434f * scale, 0); }
                for (int s = 0; s < 2; s++) { Last(HIP + s, KNEE + s); Last(KNEE + s, FOOT + s); Last(SHO + s, ELB + s); Last(ELB + s, FIST + s); }
                for (int k = 0; k < N; k++)
                {
                    Vector3 u = v[k]; v[k] = (p[k] - _was[k]) / h; if (still && k < HEAD) v[k] = G.Limit(v[k], Mathf.Max(G.Len(u), 1.5f)); if (_n[k] == Vector3.zero) continue;
                    touching = true; float into = -G.Dot(u, _n[k]); if (k <= HEAD && into > knock) { knock = into; wall = _n[k]; }
                    Vector3 off = _n[k] * G.Dot(v[k], _n[k]); Vector3 slide = (v[k] - off) * Mathf.Exp(-(up ? 2f : 11f) * h); float fast = G.Len(slide); if (!up && fast > 1e-4f) slide *= Mathf.Max(0f, 1f - GRIP * h / fast); v[k] = slide + (G.Dot(off, _n[k]) > 0f ? off * 0.25f : off);
                }
            }
            if (alone) { float has = Energy(out float go); Vector3 all = Vel; for (int k = 0; k < N; k++) go -= 0.5f * Mass[k] * G.Dot(all, all); if (has > had && go > 1e-4f) { float less = Mathf.Sqrt(Mathf.Max(0f, 1f - (has - had) / go)); for (int k = 0; k < N; k++) v[k] = all + (v[k] - all) * less; } }          // nobody off his feet gets livelier by himself; where he is going stays as it is
            for (int k = 0; k < N; k++) _goalWas[k] = goal[k];
            top = 0f; for (int k = 0; k < N; k++) top = Mathf.Max(top, G.Dot(v[k], v[k])); _still = top < 0.16f ? _still + dt : 0f; asleep = !up && _still > 0.6f;
            return knock;
        }

        /// Limbs of somebody off their feet: half bent, never quite dead.
        static Vector3 Loose(int k) { float m = k % 2 == 1 ? -1f : 1f; return k < FIST ? V(m * 0.42f, 1.30f, -0.12f) : k < KNEE ? V(m * 0.42f, 1.36f, -0.34f) : k < FOOT ? V(m * 0.17f, 0.62f, -0.26f) : V(m * 0.18f, 0.24f, -0.06f); }

        /// Arms that grab at the air and legs that run in it.
        static Vector3 Kick(int k, float t) { float m = k % 2 == 1 ? 0f : Mathf.PI, a = t * (k < KNEE ? 10f : 8.5f) + m; return k < KNEE ? V(0, 0.20f * Mathf.Sin(a), 0.18f * Mathf.Cos(a)) * (k < FIST ? 0.5f : 1f) : V(0, 0.05f * Mathf.Cos(a), 0.20f * Mathf.Sin(a)) * (k < FOOT ? 0.6f : 1f); }

        /// A fist, as wide as r, against a face, a chest or an arm. They give way by no more than head and trunk, and at is put back to where it stops.
        public bool Meet(ref Vector3 at, float r, float head, float trunk, int spare = -1)
        {
            bool met = false; Vector3 side = Chest.x;
            for (int s = 0; s < 2; s++) for (int j = 0; j < 2; j++)                      // arms are light: they are simply knocked aside
            {
                int u = (j == 0 ? SHO : ELB) + s, w = (j == 0 ? ELB : FIST) + s; Vector3 e = G.OnSegment(at, p[u], p[w]), o = e - at; float n = G.Len(o), least = 0.045f * scale + r; if (n >= least || n < 1e-4f || s == spare || spare == 2 || held[0] == w || held[1] == w) continue;
                float t = G.Dist(e, p[u]) / Mathf.Max(G.Dist(p[u], p[w]), 1e-4f); o *= (least - n) / n; if (j == 1) Move(u, o * (1f - t)); Move(w, o * Mathf.Max(t, 0.4f)); firm[w] = Mathf.Min(firm[w], 0.45f);
            }
            Vector3 a = (p[HIP] + p[HIP + 1]) * 0.5f, b = (p[SHO] + p[SHO + 1]) * 0.5f, q = G.OnSegment(at, a, b), d = q - at; float l = G.Len(d), far = l > 1e-4f ? (0.125f + 0.06f * Mathf.Abs(G.Dot(d / l, side))) * scale + r : 0f;
            if (l < far) { d /= l; float give = Mathf.Min(trunk, far - l), t = G.Dist(q, a) / Mathf.Max(G.Dist(a, b), 1e-4f); for (int k = 0; k < HEAD; k++) Move(k, d * (give * (k < SHO ? 1f - t : t))); at -= d * (far - l - give); met = true; }
            d = p[HEAD] - at; l = G.Len(d); far = 0.108f * scale + r;
            if (l < far && l > 1e-4f) { d /= l; float give = Mathf.Min(head, far - l); Move(HEAD, d * give); at -= d * (far - l - give); met = true; }
            if (met) { asleep = false; Neck(); }
            return met;
        }
        /// Out of the way, without a push it would keep.
        void Move(int k, Vector3 d) { if (!stuck && Free(k) > 0f) p[k] += d; }

        /// The head sits on the neck and can go any way from there: back, down, or over one shoulder.
        void Neck()
        {
            Vector3 mid = (p[SHO] + p[SHO + 1]) * 0.5f, d = p[HEAD] - mid; float l = G.Len(d), h = Free(HEAD), s = (Free(SHO) + Free(SHO + 1)) * 0.25f; if (l < 1e-5f || h + s <= 0f) return;
            d *= (l - NAPE * scale) / (l * (h + s)); p[HEAD] -= d * h; for (int k = SHO; k < HEAD; k++) if (Free(k) > 0f) p[k] += d * s;
        }
        static readonly float NAPE = G.Dist(Rest[HEAD], (Rest[SHO] + Rest[SHO + 1]) * 0.5f);

        void Pull(int a, int b, float len, int kind)
        {
            Vector3 d = p[b] - p[a]; float l = G.Len(d); if (l < 1e-5f || (kind == 1 && l >= len) || (kind == 2 && l <= len)) return;
            float ia = Free(a), ib = Free(b); if (ia + ib <= 0f) return; d *= (l - len) / (l * (ia + ib)); p[a] += d * ia; p[b] -= d * ib;
        }

        void Hold()
        {
            foreach (Bone b in Bones) Pull(b.a, b.b, b.len * scale, b.kind);
            Neck();
            if (tied) for (int s = 0; s < 2; s++) { Pull(FIST + s, HIP + s, 0.13f * scale, 2); Pull(ELB + s, SHO + s, 0.29f * scale, 0); }
            if (roped) { Pull(KNEE, KNEE + 1, 0.15f * scale, 2); Pull(FOOT, FOOT + 1, 0.12f * scale, 2); }
            // Knees go one way, elbows the other.
            Vector3 back = Chest.z;
            for (int s = 0; s < 2; s++) { Bend(HIP + s, KNEE + s, FOOT + s, back * -1f); Bend(SHO + s, ELB + s, FIST + s, posed ? G.Norm(goal[ELB + s] - (goal[SHO + s] + goal[FIST + s]) * 0.5f) : back); }
            if (ropeLen >= 0f) for (int s = 0; s < 2; s++) { Vector3 d = p[SHO + s] - rope; float l = G.Len(d); if (l > ropeLen) p[SHO + s] = rope + d * (ropeLen / l); }
            for (int i = 0; i < 2; i++) if (held[i] >= 0) p[held[i]] = hand[i];
        }
        // --- bones do not go every way ------------------------------------------------------------------------------------------

        // Which way a thigh and an upper arm point in the middle of all they can do, seen from the trunk (left; right is mirrored), and how far they get from there, in radians.
        static readonly Vector3 THIGH = G.Norm(V(-0.16f, -0.80f, -0.58f)), ARM = G.Norm(V(-0.72f, -0.30f, -0.62f)); const float HIPS = 1.10f, SHOULDERS = 1.50f, NAPES = 0.80f, WAIST = 0.55f;

        /// Hips, shoulders, neck and waist stop where a person's do.
        void Joints()
        {
            if (stuck) return; Vector3 a = (p[HIP] + p[HIP + 1]) * 0.5f, b = (p[SHO] + p[SHO + 1]) * 0.5f, spine = b - a; float l = G.Len(spine); if (l < 1e-3f) return; spine /= l;
            // The waist: shoulders and hips turn against each other only so far.
            Vector3 x = p[SHO + 1] - p[SHO], y = p[HIP + 1] - p[HIP]; x = G.Norm(x - spine * G.Dot(x, spine)); y = G.Norm(y - spine * G.Dot(y, spine)); float twist = Mathf.Atan2(G.Dot(G.Cross(y, x), spine), G.Dot(y, x)), over = twist - Mathf.Clamp(twist, -WAIST, WAIST);
            if (Mathf.Abs(over) > 1e-3f) { Round(SHO, b, spine, -over * 0.5f); Round(HIP, a, spine, over * 0.5f); }
            Basis top = Frame(SHO, spine), low = Frame(HIP, spine);
            for (int s = 0; s < 2; s++) { float m = s == 0 ? 1f : -1f; Cone(HIP + s, KNEE + s, low * new Vector3(THIGH.x * m, THIGH.y, THIGH.z), HIPS); Cone(SHO + s, ELB + s, top * new Vector3(ARM.x * m, ARM.y, ARM.z), SHOULDERS); }
            Vector3 mid = (p[SHO] + p[SHO + 1]) * 0.5f, d = p[HEAD] - mid; float n = G.Len(d); if (n > 1e-4f && Free(HEAD) > 0f) { Vector3 off = (mid + Within(d / n, spine, NAPES) * n - p[HEAD]) * 0.6f; float t = Mass[HEAD] / (Mass[HEAD] + 2f * Mass[SHO]); p[HEAD] += off * (1f - t); for (int s = 0; s < 2; s++) if (Free(SHO + s) > 0f) p[SHO + s] -= off * t; }          // whatever pushes the head pushes the shoulders back, or he takes off
        }
        /// The trunk's own axes at the hips or at the shoulders: right, up, back.
        Basis Frame(int k, Vector3 spine) { Vector3 x = p[k + 1] - p[k]; x = G.Norm(x - spine * G.Dot(x, spine)); return new Basis(x, spine, G.Cross(x, spine)); }
        void Round(int k, Vector3 at, Vector3 axis, float by) { for (int s = 0; s < 2; s++) if (Free(k + s) > 0f) { Vector3 d = p[k + s] - at; float c = Mathf.Cos(by), z = Mathf.Sin(by); p[k + s] = at + d * c + G.Cross(axis, d) * z + axis * (G.Dot(axis, d) * (1f - c)); } }
        static Vector3 Within(Vector3 d, Vector3 axis, float most)
        {
            float c = Mathf.Clamp(G.Dot(d, axis), -1f, 1f); if (c >= Mathf.Cos(most)) return d; Vector3 side = d - axis * c; float l = G.Len(side); if (l < 1e-4f) return d; return axis * Mathf.Cos(most) + side * (Mathf.Sin(most) / l);
        }
        /// A limb that wants further than its socket goes takes the trunk along.
        void Cone(int a, int b, Vector3 axis, float most)
        {
            Vector3 d = p[b] - p[a]; float l = G.Len(d), ia = Free(a), ib = Free(b); if (l < 1e-4f || ia + ib <= 0f) return; Vector3 off = p[a] + Within(d / l, axis, most) * l - p[b]; if (off == Vector3.zero) return;
            off *= 0.6f; p[b] += off * (ib / (ia + ib)); p[a] -= off * (ia / (ia + ib));
        }

        /// Joints are not oiled: a knee slows down against its hip, a foot against its knee, and the trunk gets what they lose.
        const float STIFF = 7f;
        void Drag(float h)
        {
            float k = 1f - Mathf.Exp(-STIFF * h); void D(int a, int b) { Vector3 dv = (v[a] - v[b]) * k; float m = Mass[a] + Mass[b]; v[b] += dv * (Mass[a] / m); v[a] -= dv * (Mass[b] / m); }
            for (int s = 0; s < 2; s++) { D(HIP + s, KNEE + s); D(KNEE + s, FOOT + s); D(SHO + s, ELB + s); D(ELB + s, FIST + s); } Vector3 nod = ((v[SHO] + v[SHO + 1]) * 0.5f - v[HEAD]) * k; float share = Mass[HEAD] / (Mass[HEAD] + 2f * Mass[SHO]); v[HEAD] += nod * (1f - share); v[SHO] -= nod * share; v[SHO + 1] -= nod * share;
        }

        /// Whatever happened, an arm is as long as an arm.
        void Last(int a, int b) { if (Free(b) <= 0f) return; Vector3 d = p[b] - p[a]; float l = G.Len(d); if (l > 1e-5f) p[b] = p[a] + d * (G.Dist(Rest[a], Rest[b]) * scale / l); }
        float Free(int k) => held[0] == k || held[1] == k || (stuck && k < KNEE) ? 0f : 1f / Mass[k];

        void Bend(int a, int m, int b, Vector3 way)
        {
            Vector3 d = p[b] - p[a]; way = way - d * (G.Dot(way, d) / Mathf.Max(G.Dot(d, d), 1e-5f)); float l = G.Len(way); if (l < 0.2f) return;
            way /= l; float x = G.Dot(p[m] - (p[a] + p[b]) * 0.5f, way); if (x >= 0f || Free(m) <= 0f) return; p[m] -= way * (_slack ? x : x * 0.5f);
        }

        void Touch(SolidWorld w)
        {
            if (stuck) for (int k = 0; k < KNEE; k++) p[k] = _was[k];
            foreach (int id in _ids)
            {
                Vector3 lo = w.lo[id], hi = w.hi[id];
                for (int k = 0; k < N; k++)
                {
                    float r = Thick[k] * scale; Vector3 q = p[k]; if (q.x < lo.x - r || q.x > hi.x + r || q.y < lo.y - r || q.y > hi.y + r || q.z < lo.z - r || q.z > hi.z + r || Free(k) <= 0f) continue;
                    Vector3 c = G.Clamp(q, lo, hi), d = q - c; float l = G.Len(d); if (l >= r) continue;
                    if (l > 1e-4f) { d /= l; p[k] = c + d * r; }
                    else { d = SolidWorld.FaceOf(_was[k], lo, hi); p[k] = q + d * (r + (d.x + d.y + d.z > 0f ? G.Dot(hi - q, d) : G.Dot(lo - q, d))); }
                    _n[k] = d;
                }
                // The belly: nobody folds round a corner of a wall.
                Vector3 m = Middle, e = G.Clamp(m, lo, hi), o = m - e; float s = G.Len(o), fat = 0.12f * scale; if (s >= fat || stuck) continue;
                if (s > 1e-4f) o *= (fat - s) / s; else { o = SolidWorld.FaceOf(m, lo, hi); o *= fat + (o.x + o.y + o.z > 0f ? G.Dot(hi - m, o) : G.Dot(lo - m, o)); }
                for (int k = 0; k < HEAD; k++) if (Free(k) > 0f) p[k] += o;
            }
        }
    }

    /// What the muscles want: where every joint of somebody on their feet should be right now.
    public class Stance
    {
        internal const float UPPER = 0.29f, LOWER = 0.238f, THIGH = 0.4369f, SHIN = 0.4554f;
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        internal static readonly Vector3 Hips = V(0, 0.968f, 0.008f), Spine = V(0, 1.055f, 0.020f), Chest = V(0, 1.185f, 0.025f), Neck = V(0, 1.475f, 0.005f);
        readonly Vector3[] _hand = { V(-0.2f, 1.1f, -0.25f), V(0.2f, 1.1f, -0.25f) }, _foot = { V(-0.15f, 0, 0), V(0.15f, 0, 0) };
        readonly Vector3[] _handV = new Vector3[2], _footV = new Vector3[2]; Vector3 _was, _vel, _lunge, _lungeV; float _walked, _phase, _time, _crouch, _twist, _bend, _crouchV, _twistV, _bendV, _roll, _rollV; Vector3 _nod, _nodV; readonly float[] _own = new float[2]; bool _fresh = true; public readonly float[] tip = new float[2];

        internal static Vector3 Joint(Vector3 a, ref Vector3 b, float l1, float l2, Vector3 pole)
        {
            Vector3 d = b - a; float far = Mathf.Clamp(G.Len(d), 0.17f, (l1 + l2) * 0.998f); d = G.Norm(d); b = a + d * far;
            Vector3 p = G.Norm(pole - d * G.Dot(pole, d)); float x = (l1 * l1 - l2 * l2 + far * far) / (2f * far); return a + d * x + p * Mathf.Sqrt(Mathf.Max(l1 * l1 - x * x, 0f));
        }

        public void Aim(Foe f, float dt, Vector3[] goal)
        {
            float scale = f.Scale, step = Mathf.Max(dt, 1e-4f); _time += dt; if (_fresh) { _was = f.pos; _walked = f.walked; _time = f.id * 1.7f; }
            _vel = Vector3.Lerp(_vel, (f.pos - _was) / step, dt > 0f ? G.Ease(dt, 14f) : 0f); _was = f.pos;
            var face = new Basis(G.Up, f.yaw); Vector3 Local(Vector3 p) => face.Undo(p - f.pos) / scale;
            Vector3 go = face.Undo(_vel) / scale; float speed = f.Up ? G.Flat(go) : 0f;

            bool armed = f.gear, two = f.kind == FoeKind.Spotter && armed, blade = f.kind == FoeKind.Cutter && armed, shield = f.kind == FoeKind.Shield && armed; int side = blade || f.move == Move.Shoot || f.move == Move.Slash && armed && f.kind == FoeKind.Baton ? 1 : f.side;
            bool act = f.Attacking || (f.mood == Mood.Rest && f.t < 0.16f), wind = f.mood == Mood.Wind, hit = f.mood == Mood.Strike; Vector3 fist = Local(f.fist), lunge = Vector3.zero; float ready = Mathf.Clamp01(f.t / Mathf.Max(f.can.wind, 0.1f));
            float crouch = 0.045f, twist = 0.22f, bend = -0.07f - Mathf.Min(speed * 0.045f, 0.24f), rate = 9f; Vector3 lean = Vector3.zero;
            FoeKind who = f.kind; bool big = who == FoeKind.Loader, aloft = f.mood == Mood.Air; float now = _time, roll = 0f, shift = 0f, toes = 0f; Vector3 nod = Vector3.zero;                                       // roll: shoulders to one side; shift: hips over one foot; toes: heels off the ground; nod: where the head goes besides
            float sway = (f.mood == Mood.Fight || f.mood == Mood.Rest ? 1f - Mathf.Clamp01(speed / 0.7f) : 0f) * (1f - 0.55f * f.quiet); crouch += 0.012f * sway * Mathf.Sin(_time * 7f);                       // nobody in a fight stands quite still
            Vector3 l = V(-0.15f, 1.33f + 0.012f * sway * Mathf.Sin(_time * 7f + 1f), -0.40f), r = V(0.16f, 1.27f + 0.012f * sway * Mathf.Sin(_time * 7f + 2f), -0.30f); float swing = Mathf.Clamp01((speed - 2.2f) / 1.6f), beat = _phase * G.Tau;
            if (swing > 0f && !act) { l = Vector3.Lerp(l, V(-0.25f, 1.12f + 0.10f * Mathf.Cos(beat), -0.10f - 0.30f * Mathf.Cos(beat)), swing); r = Vector3.Lerp(r, V(0.25f, 1.12f - 0.10f * Mathf.Cos(beat), -0.10f + 0.30f * Mathf.Cos(beat)), swing); twist = Mathf.Lerp(twist, 0.18f * Mathf.Cos(beat), swing); }
            float step2 = Mathf.Cos(beat), run = swing;
            if (!act) switch (who)
            {
                case FoeKind.Runner:                                                                              // a boxer: on his toes, never still, hands high
                    float hop = Mathf.Abs(Mathf.Sin(now * 5.2f)); crouch += (0.06f - 0.085f * hop) * sway; toes = 0.9f * sway; shift = 0.075f * Mathf.Sin(now * 2.6f) * sway; twist += 0.20f * Mathf.Sin(now * 2.6f + 0.6f) * sway; roll = 0.09f * Mathf.Sin(now * 2.6f) * sway;
                    l += V(0.02f * Mathf.Sin(now * 5.2f), 0.03f + 0.012f * Mathf.Sin(now * 5.2f), 0.03f * Mathf.Cos(now * 2.6f)) * sway; r += V(-0.02f, 0.05f + 0.012f * Mathf.Sin(now * 5.2f + 1f), 0.02f * Mathf.Sin(now * 2.6f)) * sway; bend -= 0.08f * run; break;
                case FoeKind.Gunner:
                    if (armed) { r = V(0.14f, 1.12f, -0.34f); l = V(-0.02f, 1.10f, -0.36f); } twist += 0.24f * Mathf.Sin(now * 1.1f) * sway; shift = 0.05f * Mathf.Sin(now * 0.8f) * sway; crouch += 0.03f * run; break;
                case FoeKind.Cutter:                                                                              // low and side on, the blade drawing circles; runs with his arms behind him
                    crouch += 0.055f * (1f - run); twist += 0.20f * sway + 0.10f * Mathf.Sin(now * 1.7f) * sway; bend -= 0.06f + 0.14f * run; shift = 0.06f * Mathf.Sin(now * 1.7f) * sway;
                    if (blade) r = Vector3.Lerp(V(0.32f, 1.14f, -0.18f) + V(0.05f * Mathf.Cos(now * 3.4f), 0.07f * Mathf.Sin(now * 3.4f), 0.05f * Mathf.Sin(now * 1.7f)) * sway, V(0.33f, 1.02f, 0.20f), run); l = Vector3.Lerp(V(-0.10f, 1.24f, -0.44f) + V(0.03f * Mathf.Sin(now * 1.7f), 0.03f * Mathf.Cos(now * 2.3f), 0) * sway, V(-0.33f, 1.02f, 0.20f), run); break;
                case FoeKind.Baton:                                                                               // square to you, the baton out in front, and it never sinks
                    if (armed) { r = V(0.13f, 1.24f, -0.46f) + V(0.02f * Mathf.Sin(now * 9f), 0.02f * Mathf.Sin(now * 7f), 0) * sway; l = V(-0.20f, 1.30f, -0.24f); twist = -0.10f + 0.08f * Mathf.Sin(now * 1.9f) * sway; } crouch += 0.03f; shift = 0.05f * Mathf.Sin(now * 1.9f) * sway; break;
                case FoeKind.Shield:                                                                              // leans into the shield and looks round it
                    crouch += 0.04f; bend -= 0.02f; r = V(0.27f, 1.24f, -0.14f) + V(0, 0.03f * Mathf.Sin(now * 2.1f), 0) * sway; shift = 0.05f * Mathf.Sin(now * 1.2f) * sway; nod = V(0.05f * Mathf.Sin(now * 1.2f), 0, 0) * sway; roll = 0.05f * step2 * moving0(speed); break;
                case FoeKind.Spotter:
                    if (two) { r = V(0.14f, 1.20f, -0.20f); l = V(0.02f, 1.22f, -0.50f); } bend += 0.02f * Mathf.Sin(now * 1.3f) * sway; break;
                case FoeKind.Loader:                                                                              // heavy: the breath goes through all of him, and he rolls from foot to foot
                    float breath = Mathf.Sin(now * 2.2f), walk = moving0(speed); bend += (-0.06f + 0.05f * breath) * (1f - walk) - 0.06f * walk; roll = 0.12f * step2 * walk + 0.03f * Mathf.Sin(now * 1.1f) * sway; shift = 0.07f * step2 * walk + 0.04f * Mathf.Sin(now * 1.1f) * sway; twist = 0.12f * step2 * walk;
                    l = V(-0.40f, 0.98f + 0.03f * breath, -0.24f - 0.14f * step2 * walk); r = V(0.40f, 0.98f + 0.03f * breath, -0.24f + 0.14f * step2 * walk); break;
            }
            if (f.mood == Mood.Stand && !act)
            {   // Has not seen you: weight on one leg, arms down.
                crouch = 0.012f; bend = 0.01f + 0.01f * Mathf.Sin(now * 1.6f); shift = 0.05f * Mathf.Sin(now * 0.45f); roll = 0.03f * Mathf.Sin(now * 0.45f); twist = 0.12f * Mathf.Sin(now * 0.31f); nod = Vector3.zero;
                l = big ? V(-0.42f, 0.90f, -0.08f) : V(-0.27f, 0.88f, -0.05f); r = big ? V(0.42f, 0.90f, -0.08f) : armed ? V(0.25f, 0.95f, -0.16f) : V(0.27f, 0.88f, -0.05f); if (two) { r = V(0.18f, 1.02f, -0.20f); l = V(-0.12f, 1.16f, -0.32f); }
            }
            if (f.mood == Mood.Fight && f.t < 0.55f && f.freed <= 0f && f.shots == 0 && !f.go && _calm > 1f) { float e = Mathf.Sin(f.t / 0.55f * Mathf.PI); bend += 0.20f * e; crouch += 0.04f * e; l += V(-0.08f, 0.10f, 0.05f) * e; r += V(0.08f, 0.10f, 0.05f) * e; nod.z += 0.04f * e; }          // there he is!
            _calm = f.mood == Mood.Stand ? _calm + dt : f.t > 0.6f ? 0f : _calm;
            Taunt(f, sway * (f.go && f.cool < 0.7f ? 0f : 1f), now, shield, two, ref l, ref r, ref bend, ref twist, ref crouch, ref nod);
            if (f.ready > 0f && !act && f.kind == FoeKind.Runner) { float e = G.Smooth(0f, 1f, f.ready); l = Vector3.Lerp(l, V(-0.14f, 1.45f, -0.36f), e); r = Vector3.Lerp(r, V(0.15f, 1.41f, -0.30f), e); bend = Mathf.Lerp(bend, -0.13f, e); crouch = Mathf.Lerp(crouch, 0.08f, e); }
            if (f.cheer) { float up2 = Mathf.Abs(Mathf.Sin(now * 5f)); crouch = 0.05f - 0.06f * up2; toes = 1f; bend = 0.10f; twist = 0.15f * Mathf.Sin(now * 2.5f); r = V(0.24f, 1.72f + 0.14f * up2, -0.10f); if (!shield) l = V(-0.26f, 1.66f + 0.14f * up2, -0.08f); }
            if (shield) l = Vector3.Lerp(fist + V(0, 0, 0.05f), V(-0.04f, 1.96f, -0.14f), f.high);          // over his head when you are over his head
            if (act)
            {
                rate = hit ? 30f : wind ? 9f : 12f; crouch = wind ? 0.05f + 0.06f * ready : 0.08f;
                switch (f.move)
                {
                    case Move.Straight: if (side == 0) l = fist; else r = fist; twist = (side == 0 ? -1f : 1f) * (wind ? -0.25f - 0.40f * ready : hit ? 0.65f : 0.45f); bend = wind ? -0.02f : -0.20f; lunge = fist; if (wind) lean = V(0, 0, 0.08f * ready); if (side == 0) r = V(0.11f, 1.42f, -0.20f); else if (!shield) l = V(-0.11f, 1.42f, -0.20f); roll = (side == 0 ? 1f : -1f) * (wind ? 0.10f * ready : -0.08f); toes = hit ? 0.7f : 0f; break;          // the other fist stays at the chin
                    case Move.Slash:
                        Vector3 mid = V(0, fist.y, 0), way = fist - mid; float hold = f.heavy ? 0.80f : 0.50f; Vector3 at = mid + G.Norm(way) * Mathf.Min(hold, G.Len(way)); if (side == 0) l = at; else r = at;
                        twist = Mathf.Clamp(-Mathf.Atan2(way.x, -way.z), -1.2f, 1.2f) * 0.7f; if (f.heavy) lunge = fist * 0.92f; if (wind) lean = V(0, 0, 0.05f * ready); break;
                    case Move.Charge: twist = -0.25f; bend = wind ? -0.25f * ready : -0.62f; crouch = wind ? 0.05f + 0.20f * ready : 0.18f; l = V(-0.24f, 1.18f, -0.36f); r = V(0.24f, 1.18f, -0.36f); if (wind) lean = V(0, 0, 0.12f * ready); break;          // head down like a bull
                    case Move.Bash: twist = 0.1f; bend = wind ? 0.08f * ready : -0.32f; crouch = wind ? 0.04f + 0.09f * ready : 0.07f; if (wind) lean = V(0, 0, 0.09f * ready); break;
                    case Move.Slam: l = fist + V(-0.13f, 0, 0); r = fist + V(0.13f, 0, 0); twist = 0f; bend = wind ? 0.26f * ready : f.heavy ? -0.80f : -1.20f; crouch = wind ? 0.02f : f.heavy ? 0.46f : 0.36f; lunge = fist * 0.8f; if (wind) lean = V(0, 0, 0.06f * ready); break;
                    case Move.Toss: r = fist; l = wind ? V(-0.16f, 1.46f, -0.30f - 0.18f * ready) : V(-0.24f, 1.08f, -0.06f); twist = wind ? -0.30f - 0.50f * ready : 0.70f; bend = wind ? 0.10f * ready : -0.28f; lunge = fist; toes = hit ? 0.8f : 0f; if (wind) lean = V(0, 0, 0.08f * ready); break;          // the other hand points at you, and then the whole body goes after the brick
                    case Move.Shoot: r = fist; Vector3 aim = G.Norm(Local(f.aim) - fist); l = two ? fist + aim * 0.36f : fist + V(-0.05f, -0.05f, 0.03f); twist = two ? 0.55f : 0.15f; if (two) r = fist - aim * 0.02f; bend = f.mood == Mood.Strike ? 0.08f : -0.04f; break;
                }
            }
            Reaction took = default; float body = 0f, whip = 0f, arms = 0f, steps = 0f, hops = 0f;
            if (f.react != React.None)
            {
                f.joltT += dt; float u = f.joltT, more = f.form == Reaction.STUMBLE ? Reaction.LONGER : 0f; took = Reaction.For(f.react, f.joltBy);
                float fades = 1f - G.Smooth(Reaction.FULL, Reaction.OVER + more, u); body = fades * f.jolt * Reaction.Body(f.form); whip = fades * f.jolt * Reaction.Head(f.form); arms = 1f - G.Smooth(Reaction.ARMS, Reaction.ARMS_OVER, u);
                steps = (1f - G.Smooth(Reaction.STANDS + more, Reaction.HOME + more, u)) * f.jolt * Reaction.Steps(f.form); hops = Hop(u, 0f, 0.15f) + Hop(u, Reaction.STANDS + more, Reaction.HOME + more); if (f.form == Reaction.STUMBLE) hops += Hop(u, 0.17f, 0.32f) * 0.7f;
                if (u >= Reaction.HOME + more) f.react = React.None;
            }
            bool reacts = f.react != React.None;
            if (f.mood == Mood.Reel && !reacts)
            {   // Rocked: the arms go out for balance and the body goes on after the blow.
                float e = Mathf.Clamp01(1f - f.t / 0.55f) * (big ? 0.6f : 1f); Vector3 away = face.Undo(f.from); away.y = 0f; away = G.Norm(away) * e; crouch = 0.07f + 0.07f * e; lean += away * -0.14f; bend += away.z * -0.22f; roll += away.x * 0.22f; nod += away * -0.05f;
                if (!shield) l = Vector3.Lerp(l, V(-0.46f, 1.30f, -0.16f), e); r = Vector3.Lerp(r, V(0.48f, 1.20f, -0.12f), e);
            }
            if (big && f.mood == Mood.Reel && f.t < 0f) { crouch = 0.34f; bend = -0.55f + 0.05f * Mathf.Sin(now * 5f); l = V(-0.30f, 0.62f, -0.40f); r = V(0.32f, 0.70f, -0.34f); nod.y -= 0.03f; }          // the big one on one knee
            if (f.stun > 0f && f.Up && f.mood != Mood.Reel)
            {   // Web in the face: tears at it, and staggers about.
                float a = now * 13f; l = V(-0.09f, 1.63f + 0.03f * Mathf.Sin(a), -0.20f); r = V(0.10f, 1.60f - 0.03f * Mathf.Sin(a), -0.19f); bend = 0.06f + 0.14f * Mathf.Sin(now * 3.1f); twist = 0.35f * Mathf.Sin(now * 4.3f); roll = 0.16f * Mathf.Sin(now * 2.7f); shift = 0.09f * Mathf.Sin(now * 2.7f); crouch = 0.09f; nod = V(0.04f * Mathf.Sin(a), 0, 0.02f); rate = 14f;
            }
            if (f.open > 0f && f.mood == Mood.Rest) { bend = -0.30f; crouch = 0.12f; roll = 0.10f * Mathf.Sin(now * 6f); if (!act) { l = V(-0.26f, 0.98f, -0.30f); r = V(0.28f, 0.92f, -0.24f); } }                 // off balance: go on, hit back
            bool tied = f.bound > 0f, roped = tied;
            if (tied)
            {   // Stuck fast: he throws himself about in it, in fits, and harder the nearer he is to getting out.
                float near2 = 1f + 1.3f * Mathf.Clamp01(1f - f.bound / 2f), fit = Mathf.Clamp01(Mathf.Sin(now * 2.3f) * 1.6f + 0.5f), w = Mathf.Sin(now * 15f) * 0.018f * near2; l = V(-0.215f + w, 0.97f, -0.03f); r = V(0.215f + w, 0.97f, -0.03f);
                twist = 0.30f * Mathf.Sin(now * 7.3f) * fit * near2; bend = (-0.16f + 0.20f * Mathf.Sin(now * 3.1f)) * fit; roll = 0.13f * Mathf.Sin(now * 5.1f) * fit * near2; crouch = 0.05f + 0.05f * fit; shift = 0f; toes = 0f; nod = V(0.06f * Mathf.Sin(now * 9f), 0, 0.03f * Mathf.Sin(now * 6f)) * fit; rate = 20f;
            }
            else if (f.freed > 0f && f.Up) { float e = G.Smooth(0f, 0.35f, f.freed); l = Vector3.Lerp(l, V(-0.62f, 1.44f, 0.04f), e); r = Vector3.Lerp(r, V(0.62f, 1.44f, 0.04f), e); bend = Mathf.Lerp(bend, 0.30f, e); crouch = Mathf.Lerp(crouch, 0.02f, e); nod.z += 0.05f * e; twist *= 1f - e; rate = 26f; }          // and out: arms flung wide
            if (aloft) { float a = now * 10f; l = V(-0.46f, 1.40f + 0.22f * Mathf.Sin(a), -0.20f + 0.20f * Mathf.Cos(a)); r = V(0.46f, 1.40f - 0.22f * Mathf.Sin(a), -0.20f - 0.20f * Mathf.Cos(a)); bend = 0.12f; twist = 0.18f * Mathf.Sin(now * 5f); crouch = 0f; }
            float gut = 0f, face_ = 0f;
            if (aloft && f.gut != 0f)
            {   // Hit up there: doubled over a fist in the belly, or thrown back by one in the face.
                gut = G.Smooth(0f, 0.55f, f.gut); face_ = G.Smooth(0f, 0.55f, f.gut * -1f); f.gut = Mathf.MoveTowards(f.gut, 0f, dt / 0.60f); rate = 30f;
                l = Vector3.Lerp(Vector3.Lerp(l, V(-0.25f, 1.02f, -0.62f), gut), V(-0.50f, 1.34f, 0.26f), face_); r = Vector3.Lerp(Vector3.Lerp(r, V(0.25f, 1.02f, -0.62f), gut), V(0.50f, 1.34f, 0.26f), face_);
                bend += -1.05f * gut + 0.50f * face_; twist += 0.45f * f.side * face_; nod += V(0, -0.03f, -0.05f) * gut + V(0, 0, 0.05f) * face_; lean.z += 0.06f * gut;
            }
            float low = 1f - f.rise; crouch += low * 0.42f; bend -= low * 0.7f;                                    // getting up: a hand on the ground, one knee, and up
            if (low > 0f && !tied) { float push = G.Smooth(0.25f, 0.7f, low); if (!shield) l = Vector3.Lerp(l, V(-0.26f, 0.52f, -0.36f), push); r = Vector3.Lerp(r, V(0.22f, 0.86f, -0.30f), push); roll += 0.16f * push; nod.y -= 0.02f * push; }

            float spooked = f.spookT > 0f && f.Up && !act && !tied ? G.Smooth(0f, 0.12f, f.spookT) * (1f - G.Smooth(0.34f, 0.75f, f.spookT)) : 0f;

            if (spooked > 0f)

            {

                Vector3 off = face.Undo(f.spookBy) * -1f; float duck = f.spook == 2 ? 1f : 0f, back = f.spook == 1 ? 1f : 0f; lean += off * (0.10f * spooked); nod += off * (0.07f * spooked); crouch += (0.05f + 0.17f * duck) * spooked; roll += off.x * 0.22f * spooked;

                bend = Mathf.Lerp(bend, off.z * 0.20f - 0.32f * duck, spooked); twist = Mathf.Lerp(twist, off.x * 0.5f, spooked); if (!shield) l = Vector3.Lerp(l, back > 0f ? V(-0.24f, 1.34f, -0.46f) : V(-0.12f, 1.60f - 0.06f * duck, -0.24f), spooked); r = Vector3.Lerp(r, back > 0f ? V(0.26f, 1.30f, -0.42f) : V(0.15f, 1.55f - 0.06f * duck, -0.20f), spooked);

            }

            bool opens = f.opening != Opening.None && f.dazed > 0f; OpenPose show = OpenPose.For(f.opening, now); float open = opens ? G.Smooth(0f, 1f, f.dazed) : 0f, quick = 12f, settle = 10f, leans = 11f; if (spooked > 0f) { quick = 22f; settle = 18f; leans = 18f; }
            if (opens) { roll = Mathf.Lerp(roll, show.roll, open); nod = Vector3.Lerp(nod, show.nod, open); quick = show.spring; settle = 16f; leans = 16f; rate = Mathf.Max(rate, 22f); }
            if (reacts)
            {
                roll = Mathf.LerpUnclamped(roll, took.roll, body); nod = Vector3.LerpUnclamped(nod, took.nod, whip); lean += took.sway * body; quick = Mathf.Max(quick, 30f); settle = 24f; leans = 30f; rate = 34f;
                if (f.form == Reaction.STUMBLE) { float totter = Mathf.Sin(f.joltT * 13f) * body; roll += 0.14f * totter; lean.x += 0.04f * totter; }
            }
            // Hips first, then the shoulders, then the arm: each on a spring, so one attack runs into the next without a seam.
            _roll = G.Settle(_roll, ref _rollV, roll, tied ? 22f : leans, dt); _nod = G.Settle(_nod, ref _nodV, nod, tied ? 22f : leans, dt);
            if (f.dazed > 0f)
            {   // In the middle of your string: the guard is down and they sway on their feet, wide open.
                float k = G.Smooth(0f, 1f, f.dazed), a = _time * 3.1f + f.id; if (f.kind != FoeKind.Shield) l = Vector3.Lerp(l, V(-0.33f, 0.92f + 0.02f * Mathf.Sin(a), -0.10f), k); r = Vector3.Lerp(r, V(0.33f, 0.92f - 0.02f * Mathf.Sin(a), -0.10f), k);
                bend += 0.07f * k; twist += 0.09f * k * Mathf.Sin(a); nod.z += 0.10f * k * Mathf.Sin(a * 0.7f); crouch += 0.02f * k;
            }
            if (opens)
            {
                if (!shield) l = Vector3.Lerp(l, show.left, open); r = Vector3.Lerp(r, show.right, open);
                bend = Mathf.Lerp(bend, show.bend, open); crouch = Mathf.Lerp(crouch, show.crouch, open); twist = Mathf.Lerp(twist, show.twist, open);
            }
            if (reacts)
            {
                bend = Mathf.LerpUnclamped(bend, took.bend, body); twist = Mathf.LerpUnclamped(twist, took.twist, body); crouch = Mathf.LerpUnclamped(crouch, 0.04f + took.crouch, body); if (!shield) l = Vector3.Lerp(l, took.left, arms); r = Vector3.Lerp(r, took.right, arms);
            }
            if (_fresh) { _crouch = crouch; _twist = twist; _bend = bend; _hand[0] = l; _hand[1] = r; }
            _crouch = G.Settle(_crouch, ref _crouchV, crouch, settle, dt); _twist = G.Settle(_twist, ref _twistV, twist, rate, dt); _bend = G.Settle(_bend, ref _bendV, bend, rate * 0.8f, dt);
            for (int k = 0; k < 2; k++)
            {
                // The arm that strikes is exactly where the fight says it is by the time it goes, and only then.
                bool mine = (act && (k == side || f.move == Move.Slam)) || (shield && k == 0); _own[k] = Mathf.MoveTowards(_own[k], mine ? 1f : 0f, dt / 0.30f);
                Vector3 to = k == 0 ? l : r, old = _hand[k]; _hand[k] = G.Settle(old, ref _handV[k], to, mine ? 30f : quick, dt); if (!mine || dt <= 0f) continue;
                _hand[k] = Vector3.Lerp(_hand[k], to, G.Smooth(0f, 1f, _own[k])); _handV[k] = (_hand[k] - old) / dt;
            }
            // Too far for the arm? Then the whole body goes along: a step into the punch. Before it the weight goes back.
            Vector3 want = lean; if (lunge != Vector3.zero && f.mood == Mood.Strike) { Vector3 d = lunge - Flesh.Rest[Flesh.SHO + side]; float over = G.Len(d) - (UPPER + LOWER) * 0.97f; if (over > 0f) want = G.Limit(V(d.x, 0, d.z), Mathf.Min(over * 1.3f, 0.50f)); }
            _lunge = G.Settle(_lunge, ref _lungeV, want + V(shift, 0, 0), hit ? 42f : reacts ? 20f : 9f, dt);

            // Legs. They cover the ground the fight says they covered, in whichever direction.
            float cycle = Mathf.Lerp(1.05f, 2.5f, Mathf.Clamp01(speed / 4.6f)); _phase = (_phase + (f.walked - _walked) / scale / cycle) % 1f; _walked = f.walked;
            Vector3 dir = speed > 0.05f ? V(go.x, 0, go.z) / speed : V(0, 0, -1); float moving = Mathf.Clamp01(speed / 0.7f), bob = 0f;
            for (int k = 0; k < 2; k++)
            {
                float m = k == 0 ? -1f : 1f; Vector3 to = V(m * 0.16f, 0, k == 0 ? -0.17f : 0.17f) + V(_lunge.x - shift, 0, _lunge.z) * (k == 0 ? 1.1f : 0.2f); float lift = 0f; tip[k] = 0f;
                if (aloft) { float a = now * 8.5f + (k == 0 ? 0f : Mathf.PI); to = V(m * 0.15f, 0.12f + 0.07f * Mathf.Cos(a), 0.06f + 0.24f * Mathf.Sin(a)); tip[k] = -0.5f; to += V(0, 0.22f, -0.42f) * gut + V(0, 0.04f, -0.24f) * face_; }
                else if (roped) to = V(m * 0.075f, 0, 0);
                else
                {
                    float s = G.PosMod(_phase + k * 0.5f, 1f), stance = Mathf.Lerp(0.62f, 0.42f, Mathf.Clamp01(speed / 4.6f)), reach = cycle * stance * 0.5f, along = s < stance ? 1f - 2f * s / stance : -1f + 2f * G.Smooth(0f, 1f, (s - stance) / (1f - stance));
                    if (s >= stance) { float u = Mathf.Sin((s - stance) / (1f - stance) * Mathf.PI); lift = u * (0.07f + 0.05f * speed); tip[k] = -u * 0.5f * Mathf.Clamp01(speed / 3f); }
                    to = Vector3.Lerp(to, V(m * 0.10f, 0, 0) + dir * (along * reach), moving); lift *= moving; tip[k] *= moving; bob = (big ? 0.045f : 0.02f + 0.025f * run) * Mathf.Cos(beat * 2f) * moving;
                    if (low > 0f && k == 1) { to.z += 0.26f * low; tip[k] -= 0.7f * low; } if (f.mood == Mood.Reel) to += V(_lunge.x, 0, _lunge.z) * (k == 1 ? 1.6f : 0.4f);
                    float heel = toes * (k == 0 ? 0.6f + 0.4f * Mathf.Sin(now * 5.2f) : 0.6f - 0.4f * Mathf.Sin(now * 5.2f)) * (1f - moving); lift += 0.045f * heel; tip[k] -= 0.38f * heel;
                }
                float treads = Mathf.Lerp(15f, 60f, moving); if (reacts && !aloft && !roped) { to += (k == 0 ? took.near : took.far) * steps; lift += 0.055f * hops * f.jolt + 0.075f * took.heels * body; tip[k] -= 0.7f * took.heels * body + 0.25f * hops; treads = Mathf.Max(treads, 28f); }
                if (k == 0) lift += Mathf.Min(0.07f, 0.035f * G.Len(_lungeV)) * (1f - moving); to.y += lift; _foot[k] = _fresh ? to : G.Settle(_foot[k], ref _footV[k], to, treads, dt);
            }

            Vector3 World(Vector3 p) => f.pos + face * p * scale;
            Vector3 pel = Hips + V(0, bob - _crouch, 0) + _lunge * 0.8f; var hip = new Basis(G.Up, _twist * 0.35f + (roped ? 0f : 0.12f)); Basis Turned(float k) => new Basis(G.Up, _twist * (0.35f + 0.65f * k)) * new Basis(G.Right, _bend * k) * new Basis(V(0, 0, 1), _roll * k);
            Basis mid2 = Turned(0.45f), top = Turned(1f); Vector3 chest = pel + hip * (Spine - Hips) + mid2 * (Chest - Spine); goal[Flesh.HEAD] = World(chest + top * (Flesh.Rest[Flesh.HEAD] - Chest + _nod));
            for (int k = 0; k < 2; k++)
            {
                float m = k == 0 ? -1f : 1f; Vector3 a = pel + hip * (Flesh.Rest[Flesh.HIP + k] - Hips), foot = _foot[k] + V(0, Flesh.Rest[Flesh.FOOT].y, 0), knee = Joint(a, ref foot, THIGH, SHIN, V(m * (roped ? 0f : 0.16f), 0, -1));
                Vector3 sh = chest + top * (Flesh.Rest[Flesh.SHO + k] - Chest), hand = _hand[k] + (pel - Hips) * (1f - G.Smooth(0f, 1f, _own[k]));
                float over = G.Smooth(-0.08f, 0.40f, hand.y - sh.y);                                // an arm over the head bends outwards, one below it down and back
                Vector3 elbow = Joint(sh, ref hand, UPPER, LOWER, tied ? V(m, 0, 0.4f) : Vector3.Lerp(V(m * 0.28f, -0.8f, 0.75f), V(m, -0.25f, 0.1f), over));
                goal[Flesh.HIP + k] = World(a); goal[Flesh.KNEE + k] = World(knee); goal[Flesh.FOOT + k] = World(foot); goal[Flesh.SHO + k] = World(sh); goal[Flesh.ELB + k] = World(elbow); goal[Flesh.FIST + k] = World(hand);
            }
            _fresh = false;
        }
        float _calm;
        static float moving0(float speed) => Mathf.Clamp01(speed / 0.7f);
        static float Hop(float t, float from, float to) => t > from && t < to ? Mathf.Sin((t - from) / (to - from) * Mathf.PI) : 0f;

        /// Not his turn, and nothing better to do: every few seconds he lets you know what he thinks of you.
        static void Taunt(Foe f, float free, float now, bool shield, bool two, ref Vector3 l, ref Vector3 r, ref float bend, ref float twist, ref float crouch, ref Vector3 nod)
        {
            float every = 5.5f + f.id % 3 * 1.3f, u = f.says < 0f ? (now % every) / 1.7f : f.says / 1.7f; if (u >= 1f || free <= 0f || f.mood != Mood.Fight || f.t < 1f || f.shots > 0) return;
            float e = G.Smooth(0f, 0.2f, u) * G.Smooth(1f, 0.8f, u) * free, twice = Mathf.Sin(u * G.Tau * 2f); bool other = (f.says < 0f ? (int)(now / every) + f.id : f.said) % 2 == 0; if (f.says >= 0f) e *= 1f - f.quiet; Vector3 a = l, b = r; float chest = bend, turn = twist;
            switch (f.kind)
            {
                case FoeKind.Runner: case FoeKind.Cutter:
                    if (other) { a = V(-0.60f, 1.12f, -0.22f); b = V(0.60f, 1.12f, -0.22f); chest = 0.14f; turn = 0f; nod.z += 0.05f * e; }                                   // arms wide: well, come on then
                    else if (f.kind == FoeKind.Runner) { a = V(-0.12f, 1.30f + 0.09f * twice, -0.48f + 0.05f * twice); turn = -0.15f; }                                                  // this way, this way
                    else { b = V(0.08f, 1.42f, -0.50f + 0.03f * twice); turn = 0.55f; } break;                                                                     // you. next.
                case FoeKind.Gunner: float go = Mathf.Clamp01(Mathf.Sin(u * G.Tau * 2f) + 0.5f); a = Vector3.Lerp(V(-0.40f, 1.52f, -0.26f), V(-0.24f, 1.46f, -0.46f), go); turn = -0.1f; break;          // go, go
                case FoeKind.Shield: b = Vector3.Lerp(V(0.24f, 1.28f, -0.20f), V(0.06f, 1.14f, -0.25f), Mathf.Clamp01(Mathf.Sin(u * G.Tau * 3f) * 2f)); chest = bend - 0.06f; break;                      // fist against the shield
                case FoeKind.Spotter: if (!two) return; a = V(-0.14f, 1.52f, -0.34f); break;                                                                       // sets the lens
                case FoeKind.Loader: float clap = Mathf.Clamp01(0.5f - 1.2f * Mathf.Cos(u * G.Tau * 2f)); a = V(Mathf.Lerp(-0.50f, -0.13f, clap), 1.24f, -0.40f); b = V(-a.x, 1.24f, -0.40f); chest = Mathf.Lerp(0.10f, -0.14f, clap); turn = 0f; crouch += 0.04f * clap * e; break;          // steel on steel
            }
            if (!shield) l = Vector3.Lerp(l, a, e); r = Vector3.Lerp(r, b, e); bend = Mathf.Lerp(bend, chest, e); twist = Mathf.Lerp(twist, turn, e);
        }
    }
}
