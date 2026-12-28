using UnityEngine;

namespace Duskline
{
    public enum FlipKind { Front, Back, Left, Right }

    /// A somersault in the air. The swing physics stays upright; this turns everything you see and are
    /// around the middle of your body, once round, and the legs act it out (BodyView).
    public class Flip
    {
        public const float TIME = 0.78f;
        public FlipKind kind;
        public bool on;
        public float t;                               // 0..1
        public int inRow;                             // flips since your feet last touched something
        bool _more; FlipKind _next;

        /// False if there is no room for one right now.
        public bool Start(FlipKind k, Swinger sw, float below)
        {
            if (on) { if (t > 0.45f) { _more = true; _next = k; } return false; }
            if (sw.grounded || sw.Holding || sw.vaulting > 0f || sw.lines[0].taut || sw.lines[1].taut) return false;
            // About to land? Then there is no time to get round.
            float fall = Mathf.Max(-sw.vel.y, 0f), left = (-fall + Mathf.Sqrt(fall * fall + 2f * T.GRAVITY * Mathf.Max(below, 0f))) / T.GRAVITY + Mathf.Max(sw.vel.y, 0f) / T.GRAVITY;
            if (left < TIME * 0.8f) return false;
            kind = k; on = true; t = 0f; _more = false; inRow++;
            return true;
        }

        public void Cancel() { on = false; t = 0f; _more = false; }

        /// True on the frame one is completed.
        public bool Step(float dt, Swinger sw)
        {
            if (sw.grounded || sw.Holding) inRow = 0;
            if (!on) return false;
            bool hurry = sw.lines[0].taut || sw.lines[1].taut || sw.Holding || sw.grounded || sw.vaulting > 0f;     // caught on something: finish it fast
            t += dt / TIME * (hurry ? 2.4f : 1f);
            if (t < 1f) return false;
            if (_more && !hurry) { t -= 1f; kind = _next; _more = false; inRow++; }
            else { on = false; t = 0f; }
            return true;
        }

        /// How far round, in turns: a gather, a whip, and an unhurried end.
        public float Turns => on ? Round(t) : 0f;
        static float Round(float t) { float s = Mathf.Clamp01(t); return s * s * s * (s * (s * 6f - 15f) + 10f) * 0.72f + s * s * (3f - 2f * s) * 0.28f; }

        /// The turn itself, for a body facing yaw. Game space.
        public Quaternion Turn(float yaw)
        {
            if (!on) return Quaternion.identity;
            var b = new Basis(G.Up, yaw); float a = Turns * G.Tau;
            return kind == FlipKind.Front ? G.Around(b.x * -1f, a) : kind == FlipKind.Back ? G.Around(b.x, a) : kind == FlipKind.Left ? G.Around(b.z, a) : G.Around(b.z * -1f, a);
        }
    }
}
