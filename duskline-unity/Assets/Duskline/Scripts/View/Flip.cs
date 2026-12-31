using UnityEngine;

namespace Duskline
{
    public enum FlipKind { Front, Back, Left, Right }

    /// Somersaults in the air, for as long as you hold the button. The swing physics stays upright; this turns
    /// everything you see and are around the middle of your body, and the legs act it out (BodyView).
    public class Flip
    {
        public const float TIME = 0.85f;              // once round and to a stop, from nothing
        const float SPIN = 9.6f, BRAKE = 34f;         // radians a second, and how gently it ends
        public FlipKind kind;
        public bool on, held, rolled;                 // held: keep going. rolled: the one you just finished was along the ground
        public float t, pose;                         // how far round, 0..1; and what the legs do: they stay tucked while you keep going
        public int inRow;                             // flips since your feet last touched something
        bool _more, _roll, _go; FlipKind _next; float _a, _w;

        /// Head over heels along the ground.
        public void Roll() { kind = FlipKind.Front; on = _roll = true; t = pose = _a = _w = 0f; _more = _go = false; }

        /// Seconds until the ground, falling freely.
        public static float Left(Swinger sw, float below)
        {
            float fall = Mathf.Max(-sw.vel.y, 0f);
            return (-fall + Mathf.Sqrt(fall * fall + 2f * T.GRAVITY * Mathf.Max(below, 0f))) / T.GRAVITY + 2f * Mathf.Max(sw.vel.y, 0f) / T.GRAVITY;
        }

        /// False if there is no room for one right now. Asked for during one, it follows straight on.
        public bool Start(FlipKind k, Swinger sw, float below)
        {
            if (on) { _more = !_roll; _next = k; return false; }
            if (sw.grounded || sw.Holding || sw.wallRun != Vector3.zero || sw.vaulting > 0f || sw.lines[0].taut || sw.lines[1].taut) return false;
            if (Left(sw, below) < TIME * 0.8f) return false;
            kind = k; on = true; _roll = _more = _go = false; t = pose = _a = _w = 0f; inRow++;
            return true;
        }

        public void Cancel() { on = _more = false; t = pose = 0f; }

        /// True on the frame one is completed. below: how far down the ground is.
        public bool Step(float dt, Swinger sw, float below = 999f)
        {
            if (sw.grounded || sw.Holding) inRow = 0;
            if (!on) return false;
            bool hurry = !_roll && (sw.lines[0].taut || sw.lines[1].taut || sw.Holding || sw.grounded || sw.vaulting > 0f || sw.climbs);     // caught on something: finish it fast
            float r = G.Tau - _a; bool room = !_roll && !hurry && Left(sw, below) > r / SPIN + TIME;
            _go = room && (held || _more || (_go && r < 0.5f));                      // let go too late to stop gently: once more
            float top = _roll ? 13f : hurry ? 17f : SPIN, hard = _roll || hurry ? 4f : 1f, want = _go ? top : Mathf.Min(top, Mathf.Sqrt(2f * BRAKE * hard * r) + 0.8f);
            _w = Mathf.MoveTowards(_w, want, (want > _w ? 70f * hard : 400f) * dt); _a += _w * dt;
            bool round = _a >= G.Tau;
            if (round)
            {
                rolled = _roll;
                if (_go) { _a -= G.Tau; inRow++; if (_more) { kind = _next; _more = false; } pose = 0.5f; }
                else { on = false; _a = _w = 0f; }
            }
            t = _a / G.Tau; pose = !on ? 0f : _go ? Mathf.Clamp(t, Mathf.Min(pose, 0.5f), 0.5f) : Mathf.Max(t, Mathf.Min(pose, 0.5f));
            return round;
        }

        /// The turn itself, for a body facing yaw. Game space.
        public Quaternion Turn(float yaw)
        {
            if (!on) return Quaternion.identity;
            var b = new Basis(G.Up, yaw); float a = t * G.Tau;
            return kind == FlipKind.Front ? G.Around(b.x * -1f, a) : kind == FlipKind.Back ? G.Around(b.x, a) : kind == FlipKind.Left ? G.Around(b.z, a) : G.Around(b.z * -1f, a);
        }
    }
}
