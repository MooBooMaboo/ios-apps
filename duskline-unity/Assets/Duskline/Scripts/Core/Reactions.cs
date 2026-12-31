using UnityEngine;

namespace Duskline
{
    public enum React { None, Straight, Belly, Left, Right, Upper }

    public readonly struct Reaction
    {
        public readonly float bend, twist, roll, crouch, heels; public readonly Vector3 nod, left, right, sway, near, far;
        Reaction(float bend, float twist, float roll, float crouch, Vector3 nod, Vector3 left, Vector3 right, Vector3 sway, Vector3 near, Vector3 far, float heels)
        {
            this.bend = bend; this.twist = twist; this.roll = roll; this.crouch = crouch; this.nod = nod; this.left = left; this.right = right; this.sway = sway; this.near = near; this.far = far; this.heels = heels;
        }
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public const int SOFT = 0, HARD = 1, STUMBLE = 2;
        public const float FULL = 0.13f, OVER = 0.42f, LONGER = 0.13f, ARMS = 0.05f, ARMS_OVER = 0.15f, STANDS = 0.34f, HOME = 0.62f;

        public static Reaction For(React r, int hand)
        {
            float m = hand == 1 ? -1f : 1f;
            switch (r)
            {
                case React.Straight: return new Reaction(0.50f, 0.24f * m, 0.08f * m, 0f, V(-0.03f * m, 0.01f, 0.10f), V(-0.44f, 1.16f, -0.30f), V(0.44f, 1.16f, -0.30f), V(0f, 0f, 0.09f), V(0f, 0f, 0.05f), V(0.02f, 0f, 0.22f), 0f);
                case React.Belly: return new Reaction(-0.75f, 0.14f * m, 0f, 0.12f, V(0f, -0.02f, -0.06f), V(-0.14f, 1.02f, -0.24f), V(0.14f, 1.02f, -0.24f), V(0f, 0f, 0.12f), V(-0.03f, 0f, 0.10f), V(0.03f, 0f, 0.14f), 0f);
                case React.Left: return new Reaction(0f, -1.15f, -0.40f, 0f, V(0.10f, 0f, 0f), V(-0.20f, 1.10f, -0.40f), V(0.50f, 1.20f, 0.10f), V(0.10f, 0f, 0f), V(0.24f, 0f, -0.03f), V(0.10f, 0f, 0.03f), 0f);
                case React.Right: return new Reaction(0f, 1.15f, 0.40f, 0f, V(-0.10f, 0f, 0f), V(-0.50f, 1.20f, 0.10f), V(0.20f, 1.10f, -0.40f), V(-0.10f, 0f, 0f), V(-0.10f, 0f, -0.03f), V(-0.24f, 0f, 0.03f), 0f);
                case React.Upper: return new Reaction(0.62f, 0.16f * m, 0f, -0.05f, V(0f, 0.05f, 0.12f), V(-0.37f, 1.19f, -0.13f), V(0.37f, 1.19f, -0.13f), V(0f, 0f, 0.04f), V(0f, 0f, 0f), V(0f, 0f, 0f), 1f);
                default: return default;
            }
        }

        public static float Body(int form) => form == SOFT ? 0.88f : form == HARD ? 1.06f : 1f;
        public static float Head(int form) => form == SOFT ? 1.25f : form == HARD ? 1f : 0.9f;
        public static float Steps(int form) => form == SOFT ? 0.7f : form == HARD ? 1f : 1.5f;
    }

    public partial class Fight
    {
        const float LIGHTLY = 0.60f, HEAVILY = 1.20f, GLANCING = 0.75f;

        static React Went(Foe f, Part where, Vector3 at, Swing how)
        {
            if (how == Swing.Left) return React.Left; if (how == Swing.Right) return React.Right; if (how == Swing.Upper) return React.Upper; if (how == Swing.Both) return React.Straight;
            return where == Part.Body && at.y < f.pos.y + f.calm[1].y + 0.03f ? React.Belly : React.Straight;
        }

        void Jolt(Foe f, int hand, Part where, Vector3 at, Swing how, float speed, bool into)
        {
            f.form = f.react == React.None && f.jolts == 0 ? _r.Next() < 0.5 ? Reaction.HARD : Reaction.SOFT : (f.form + 1 + (_r.Next() < 0.5 ? 0 : 1)) % 3;
            f.react = Went(f, where, at, how); f.jolts++; f.joltT = 0f; f.joltBy = hand; f.jolt = Mathf.Lerp(LIGHTLY, HEAVILY, Mathf.Clamp01((speed - 2.2f) / 4.8f)) * (into ? 1f : GLANCING);
        }
    }
}
