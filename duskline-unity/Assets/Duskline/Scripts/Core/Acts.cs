using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Duskline
{
    /// A big move, made beforehand, key by key: where he is, which way up, what his limbs do, when your webs are on him and when it bangs. In between it runs in a smooth curve.
    public class Act
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// What a body does with itself, as if it stood there facing you: bend (back is plus), twist and roll of the trunk, the head on top of that, both hands, both feet.
        public readonly struct Pose
        {
            public readonly float[] c;
            public Pose(float bend, float twist, float roll, Vector3 nod, Vector3 l, Vector3 r, Vector3 a, Vector3 b) { c = new[] { bend, twist, roll, nod.x, nod.y, nod.z, l.x, l.y, l.z, r.x, r.y, r.z, a.x, a.y, a.z, b.x, b.y, b.z }; }
        }
        static readonly Pose
            Guard = new Pose(-0.07f, 0.2f, 0, V(0, 0, 0), V(-0.15f, 1.33f, -0.40f), V(0.16f, 1.27f, -0.30f), V(-0.16f, 0.04f, -0.17f), V(0.16f, 0.04f, 0.17f)),
            Fold = new Pose(-1.00f, 0.05f, 0, V(0, 0.02f, -0.05f), V(-0.24f, 1.02f, -0.50f), V(0.22f, 0.98f, -0.52f), V(-0.15f, 0.10f, -0.26f), V(0.16f, 0.06f, -0.10f)),          // over your fist
            Blown = new Pose(-0.72f, 0.05f, 0, V(0, 0.02f, -0.06f), V(-0.28f, 1.38f, -0.60f), V(0.30f, 1.32f, -0.60f), V(-0.17f, 0.36f, -0.66f), V(0.18f, 0.28f, -0.56f)),          // through the air, arms and legs still where he was
            Chin = new Pose(0.55f, 0.08f, 0.03f, V(0, 0.01f, 0.08f), V(-0.46f, 0.98f, 0.10f), V(0.46f, 0.96f, 0.12f), V(-0.15f, 0.02f, 0.06f), V(0.16f, 0.06f, 0.20f)),
            Arch = new Pose(0.72f, 0, 0, V(0, 0.01f, 0.07f), V(-0.58f, 1.42f, 0.30f), V(0.56f, 1.36f, 0.32f), V(-0.17f, 0.30f, 0.46f), V(0.16f, 0.18f, 0.56f)),          // the web has his chest, and the rest comes after
            Spread = new Pose(0.18f, 0.1f, 0.05f, V(0, 0, 0.03f), V(-0.66f, 1.66f, -0.08f), V(0.64f, 1.58f, 0.02f), V(-0.40f, 0.16f, -0.12f), V(0.42f, 0.10f, 0.10f)),
            Ball = new Pose(-1.15f, 0, 0, V(0, -0.02f, -0.05f), V(-0.24f, 0.72f, -0.40f), V(0.24f, 0.70f, -0.40f), V(-0.13f, 0.62f, -0.42f), V(0.13f, 0.60f, -0.40f)),
            Hung = new Pose(0.10f, 0.05f, 0, V(0, 0, 0.02f), V(-0.42f, 1.92f, -0.05f), V(0.38f, 1.86f, 0.05f), V(-0.09f, 0.00f, 0.02f), V(0.09f, 0.02f, 0.06f)),          // by the feet: arms over his head
            Twirl = new Pose(0.06f, 0.35f, 0.08f, V(0.03f, 0, 0), V(-0.60f, 1.30f, -0.12f), V(0.60f, 1.24f, 0.12f), V(-0.09f, 0.05f, -0.03f), V(0.08f, 0.02f, 0.07f)),
            Wrapped = new Pose(0.0f, 0, 0, V(0, 0, 0), V(0.05f, 1.16f, -0.21f), V(-0.05f, 1.10f, -0.22f), V(-0.08f, 0.01f, 0), V(0.08f, 0.01f, 0.01f)),
            Hits = new Pose(-0.14f, 0.05f, 0, V(0, -0.01f, 0.05f), V(-0.62f, 1.50f, -0.40f), V(0.60f, 1.36f, -0.40f), V(-0.20f, 0.46f, -0.52f), V(0.22f, 0.38f, -0.44f)),          // back on the ground, everything else flies up
            Limp = new Pose(-0.20f, 0.04f, 0, V(0, -0.01f, -0.04f), V(-0.60f, 1.40f, -0.12f), V(0.56f, 1.20f, -0.10f), V(-0.22f, 0.18f, -0.20f), V(0.23f, 0.22f, -0.28f)),
            Knelt = new Pose(-0.22f, 0.04f, 0, V(0, -0.01f, -0.04f), V(-0.34f, 0.92f, -0.16f), V(0.34f, 0.90f, -0.14f), V(-0.17f, 0.42f, 0.40f), V(0.17f, 0.42f, 0.40f)),          // on both knees
            Bound = new Pose(-0.06f, 0, 0, V(0, 0, 0), V(0.05f, 1.16f, -0.21f), V(-0.05f, 1.10f, -0.22f), V(-0.17f, 0.42f, 0.40f), V(0.17f, 0.42f, 0.40f)),
            Propped = new Pose(-0.50f, 0.15f, 0.05f, V(0, -0.02f, -0.06f), V(-0.30f, 0.62f, -0.42f), V(0.26f, 0.98f, -0.40f), V(-0.17f, 0.42f, 0.40f), V(0.18f, 0.41f, -0.30f)),          // one knee and one hand on the ground
            Sat = new Pose(-0.25f, 0.05f, 0, V(0, 0, -0.03f), V(-0.42f, 0.74f, 0.30f), V(0.42f, 0.74f, 0.30f), V(-0.22f, 0.66f, -0.62f), V(0.22f, 0.64f, -0.58f)),          // on his backside, both hands behind him
            Yanked = new Pose(-0.62f, 0, 0, V(0, -0.02f, -0.12f), V(-0.52f, 1.05f, 0.22f), V(0.50f, 1.08f, 0.20f), V(-0.17f, 0.04f, -0.24f), V(0.17f, 0.04f, 0.18f)),          // by the head
            Bald = new Pose(0.04f, -0.15f, 0, V(0, -0.01f, 0), V(-0.15f, 1.66f, -0.14f), V(0.15f, 1.66f, -0.12f), V(-0.17f, 0.04f, -0.10f), V(0.17f, 0.04f, 0.12f)),          // where is my helmet
            Flung = new Pose(-0.18f, 0.75f, 0.18f, V(0.05f, -0.01f, 0), V(-0.10f, 1.18f, -0.50f), V(0.72f, 1.36f, -0.10f), V(-0.24f, 0.05f, -0.10f), V(0.26f, 0.04f, 0.14f));

        // Away from you, to your right, how high his hips are; turned, laid over (back is plus) and rolled; then the pose.
        public const int OUT = 0, SIDE = 1, HIGH = 2, SPIN = 3, LIE = 4, TILT = 5, GROUND = 6, POSE = 7, N = POSE + 18;
        public class Key { public float t; public float[] c; public bool hard; }
        /// hard: he runs into something there, so he comes in at full speed and leaves the other way.
        static Key K(float t, float o, float side, float high, float spin, float lie, float tilt, Pose p, bool hard = false, float ground = 1f) { var c = new float[N]; c[OUT] = o; c[SIDE] = side; c[HIGH] = high; c[SPIN] = spin; c[LIE] = lie; c[TILT] = tilt; c[GROUND] = ground; p.c.CopyTo(c, POSE); return new Key { t = t, c = c, hard = hard }; }
        /// The same, but round you: so many metres from you and so many degrees to your right, and he turns with it. FAR is where he stands when you hit him.
        const float FAR = 0.88f;
        static Key R(float t, float far, float degrees, float high, float spin, float lie, float tilt, Pose p, bool hard = false) { float a = degrees * Mathf.Deg2Rad; return K(t, far * Mathf.Cos(a) - FAR, far * Mathf.Sin(a), high, spin - a, lie, tilt, p, hard); }
        /// Off the ground: how high counts from where you both hang.
        static Key A(float t, float o, float side, float up, float spin, float lie, float tilt, Pose p, bool hard = false) => K(t, o, side, up, spin, lie, tilt, p, hard, 0f);

        public enum Does { Bang, Snap, Bind, Slam, Strip }          // Bang: hit again. Snap: the web goes tight. Bind: wrapped up. Slam: into the ground. Strip: off with his helmet, and LID seconds later he has it back in his face
        public struct Cue { public float t; public Does what; public float size; }
        static Cue C(float t, Does what, float size = 1f) => new Cue { t = t, what = what, size = size };
        /// Your webs on him, from one moment to another. hands: 1 left, 2 right, 3 both; the hand that hit him is the right one, and the other way round if not.
        public struct Line { public float from, to; public int hands; public Part part; }
        static Line L(float from, float to, int hands, Part part) => new Line { from = from, to = to, hands = hands, part = part };

        public string name; public Key[] keys; public Cue[] cues; public Line[] webs = new Line[0]; public float length, bag = -1f; public bool air, stays, sweeps;          // sweeps: he is what you hit the others with. Any other one is between him and you. stays: he lands on his feet in front of you, and the fight goes on. bag: seconds, there he waits for your fists
        public const int PUNCHES = 10; public const float LID = 0.62f;
        static Act Make(string name, Key[] keys, Cue[] cues, params Line[] webs) => new Act { name = name, keys = keys, cues = cues, webs = webs, length = keys[keys.Length - 1].t };

        // --- the moves -----------------------------------------------------------------------------------------------------------

        public static readonly Act
            /// Blown back, both webs on his chest, over the top and down on his back in front of you.
            Whip = Make("Whip", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.05f, .06f, 0, .90f, 0, -.05f, 0, Fold), K(.14f, .10f, 0, .92f, 0, 0, 0, Fold), K(.32f, 2.3f, 0, 1.12f, 0, .30f, 0, Blown), K(.46f, 3.3f, 0, 1.15f, 0, .45f, 0, Blown), K(.54f, 3.45f, 0, 1.22f, 0, .10f, 0, Arch), K(.62f, 3.40f, 0, 1.35f, 0, 0, 0, Arch),
                K(.84f, 2.7f, 0, 2.95f, 0, .25f, 0, Arch), K(.96f, 2.3f, 0, 3.20f, 0, .85f, 0, Spread), K(1.08f, 2.05f, 0, 3.12f, 0, 1.30f, 0, Spread), K(1.23f, 1.6f, 0, .16f, 0, 1.52f, 0, Hits, true), K(1.36f, 1.66f, 0, .50f, 0, 1.40f, 0, Limp) },
                new[] { C(.54f, Does.Snap), C(1.23f, Does.Slam, .9f) }, L(.30f, 1.23f, 3, Part.Body)),
            /// Everything you have. A long blink, and then he is gone: once head over heels, and down on his back.
            Cannon = Make("Cannon", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.05f, .08f, 0, .92f, 0, -.05f, 0, Fold), K(.22f, .16f, 0, 1.00f, 0, .02f, 0, Fold), K(.38f, 1.7f, 0, 1.30f, 0, .55f, 0, Blown), K(.56f, 2.9f, 0, 1.85f, 0, 3.0f, 0, Ball), K(.74f, 3.7f, 0, 1.40f, 0, 6.1f, 0, Ball), K(.88f, 4.2f, 0, .17f, 0, 7.80f, 0, Hits, true), K(1.02f, 4.5f, 0, .62f, 0, 7.72f, 0, Limp) },
                new[] { C(.22f, Does.Bang, .9f), C(.88f, Does.Slam, 1.1f) }),
            /// Round he goes like a top, your web round him all the way, and over he goes like a tree.
            Top = Make("Top", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.05f, .05f, .02f, .92f, .4f, 0, .04f, Twirl), K(.13f, .12f, .08f, .93f, 1.3f, 0, .06f, Twirl), K(.35f, .45f, .30f, .98f, 6.6f, -.05f, .10f, Twirl), K(.55f, .75f, .45f, .97f, 12.2f, .04f, -.06f, Twirl), K(.72f, .95f, .52f, .94f, 16.2f, 0, .05f, Wrapped), K(.90f, 1.05f, .56f, .92f, 18.4f, 0, -.05f, Wrapped), K(1.02f, 1.07f, .57f, .92f, 18.85f, -.05f, .03f, Wrapped),
                K(1.16f, 1.08f, .57f, .92f, 18.85f, .06f, 0, Wrapped), K(1.36f, 1.35f, .57f, .84f, 18.85f, .45f, 0, Wrapped), K(1.52f, 1.95f, .57f, .16f, 18.85f, 1.52f, 0, Wrapped, true), K(1.62f, 2.0f, .57f, .26f, 18.85f, 1.50f, 0, Wrapped) },
                new[] { C(.66f, Does.Bind), C(1.52f, Does.Slam, .6f) }, L(.20f, .95f, 1, Part.Body)),
            /// By his feet, from one side to the other, through whoever stands there, and down. Never further round than you can see.
            Carousel = Sweeps(Make("Carousel", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), R(.05f, .92f, 2, .92f, .2f, 0, .05f, Twirl), R(.13f, .98f, 7, .95f, .5f, .05f, .08f, Twirl), R(.32f, 2.1f, 25, 1.10f, .3f, .75f, .05f, Blown), R(.46f, 2.7f, 33, 1.15f, 0, 1.30f, 0, Hung), R(.54f, 2.75f, 34, 1.12f, 0, 1.40f, 0, Hung), R(.68f, 2.75f, 18, .95f, 0, 1.45f, 0, Hung), R(.82f, 2.7f, -6, .95f, 0, 1.40f, 0, Hung), R(.96f, 2.7f, -25, 1.45f, 0, 1.20f, 0, Hung), R(1.06f, 2.7f, -31, 1.65f, 0, 1.15f, 0, Spread), R(1.20f, 2.75f, -33, .16f, 0, 1.54f, 0, Hits, true), R(1.33f, 2.8f, -34, .60f, 0, 1.38f, 0, Limp) },
                new[] { C(.54f, Does.Snap), C(1.20f, Does.Slam, .8f) }, L(.30f, 1.20f, 3, Part.Legs))),
            /// Up as high as a house, and back down on the end of a web.
            Yoyo = Make("Yoyo", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.05f, .02f, 0, .98f, 0, .10f, 0, Chin), K(.15f, .06f, 0, 1.06f, 0, .16f, 0, Chin), K(.36f, .85f, 0, 2.60f, .3f, .50f, 0, Arch), K(.54f, 1.45f, 0, 3.25f, .5f, .95f, .1f, Spread), K(.74f, 1.70f, 0, 3.35f, .3f, 1.35f, .1f, Spread), K(.90f, 1.70f, 0, .16f, 0, 1.54f, 0, Hits, true), K(1.05f, 1.76f, 0, .72f, 0, 1.36f, 0, Limp) },
                new[] { C(.66f, Does.Snap), C(.90f, Does.Slam, 1f) }, L(.44f, .90f, 3, Part.Body)),

            /// In the air: hit, away from you, two webs, and straight down.
            Spike = Air(Make("Spike", new[] { A(0, 0, 0, 0, 0, 0, 0, Guard), A(.05f, .04f, 0, 0, 0, -.05f, 0, Fold), A(.14f, .10f, 0, .02f, 0, 0, 0, Fold), A(.30f, .85f, 0, .55f, 0, .55f, 0, Blown), A(.44f, 1.15f, 0, .75f, 0, 1.05f, 0, Spread), A(.56f, 1.20f, 0, .72f, 0, 1.30f, 0, Spread), K(.88f, 4.2f, 0, .16f, 0, 1.54f, 0, Hits, true), K(1.02f, 4.5f, 0, .75f, 0, 1.36f, 0, Limp) },
                new[] { C(.52f, Does.Snap), C(.88f, Does.Slam, 1.2f) }, L(.30f, .88f, 3, Part.Body))),
            /// In the air: he goes round like a wheel, twice, and then you throw the wheel away.
            Wheel = Air(Make("Wheel", new[] { A(0, 0, 0, 0, 0, 0, 0, Guard), A(.05f, .05f, .03f, 0, .2f, 0, .15f, Twirl), A(.13f, .12f, .06f, .02f, .1f, 0, .5f, Twirl), A(.34f, .70f, .10f, .25f, 0, .05f, 5.2f, Spread), A(.54f, .95f, .10f, .35f, 0, .10f, 10.4f, Spread), A(.68f, 1.05f, .05f, .35f, 0, .30f, 12.57f, Hung), K(1.00f, 4.6f, 0, .16f, 0, 1.54f, 12.57f, Hits, true), K(1.14f, 5.0f, 0, .60f, 0, 1.40f, 12.57f, Limp) },
                new[] { C(.62f, Does.Snap), C(1.00f, Does.Slam, 1.2f) }, L(.40f, 1.00f, 3, Part.Legs))),

            /// The last one, straight: away, back into your fist, up, wrapped while the world waits, and down.
            Encore = Make("Encore", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.05f, .06f, 0, .92f, 0, -.05f, 0, Fold), K(.18f, .12f, 0, .95f, 0, 0, 0, Fold), K(.36f, 2.2f, 0, 1.15f, 0, .35f, 0, Blown), K(.50f, 3.1f, 0, 1.20f, 0, .45f, 0, Blown), K(.58f, 3.25f, 0, 1.25f, 0, .05f, 0, Arch), K(.68f, 3.15f, 0, 1.28f, 0, -.10f, 0, Arch), K(.88f, .42f, 0, 1.12f, 0, -.20f, 0, Arch, true),
                K(.92f, .45f, 0, 1.10f, 0, -.05f, 0, Fold), K(1.05f, .52f, 0, 1.15f, 0, .02f, 0, Fold), K(1.28f, 1.45f, 0, 2.75f, 0, .50f, 0, Arch), K(1.46f, 1.95f, 0, 3.35f, .6f, 1.05f, .1f, Spread), K(1.70f, 2.10f, 0, 3.50f, 2.9f, 1.25f, .1f, Wrapped), K(1.98f, 2.15f, 0, 3.55f, 5.9f, 1.38f, 0, Wrapped), K(2.08f, 2.15f, 0, 3.60f, 6.283f, 1.45f, 0, Wrapped), K(2.28f, 1.75f, 0, .16f, 6.283f, 1.54f, 0, Wrapped, true), K(2.44f, 1.80f, 0, .85f, 6.283f, 1.40f, 0, Wrapped) },
                new[] { C(.58f, Does.Snap), C(.88f, Does.Bang, 1f), C(1.62f, Does.Bind), C(2.02f, Does.Snap), C(2.28f, Does.Slam, 1.5f) }, L(.32f, .88f, 3, Part.Body), L(1.22f, 2.28f, 3, Part.Body)),
            /// The last one, round: out to one side, all the way across to the other, up over the middle, and down.
            Hammer = Sweeps(Make("Hammer", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), R(.05f, .92f, 2, .92f, .2f, 0, .05f, Twirl), R(.16f, .98f, 7, .95f, .5f, .05f, .08f, Twirl), R(.36f, 2.1f, 25, 1.10f, .3f, .75f, .05f, Blown), R(.50f, 2.8f, 33, 1.15f, 0, 1.30f, 0, Hung), R(.60f, 2.85f, 35, 1.12f, 0, 1.40f, 0, Hung), R(.76f, 2.8f, 18, .95f, 0, 1.45f, 0, Hung), R(.92f, 2.75f, -8, .90f, 0, 1.46f, 0, Hung), R(1.08f, 2.8f, -28, 1.02f, 0, 1.42f, 0, Hung), R(1.20f, 2.85f, -35, 1.35f, 0, 1.25f, 0, Hung), R(1.30f, 2.85f, -35, 1.70f, 0, 1.10f, 0, Hung),
                R(1.54f, 2.95f, -16, 2.95f, 0, .70f, 0, Hung), R(1.74f, 3.0f, -4, 3.45f, 0, .75f, .6f, Spread), R(2.04f, 3.0f, 0, 3.55f, 0, 1.20f, 5.6f, Spread), R(2.14f, 3.0f, 0, 3.55f, 0, 1.40f, 6.283f, Spread), R(2.34f, 2.7f, 0, .16f, 0, 1.54f, 6.283f, Hits, true), R(2.50f, 2.75f, 0, .85f, 0, 1.38f, 6.283f, Limp) },
                new[] { C(.60f, Does.Snap), C(1.25f, Does.Snap), C(2.08f, Does.Snap), C(2.34f, Does.Slam, 1.5f) }, L(.32f, 2.34f, 3, Part.Legs))),
            /// The last one, in the air: up over you both, wrapped, and all the way down.
            Meteor = Air(Make("Meteor", new[] { A(0, 0, 0, 0, 0, 0, 0, Guard), A(.05f, .04f, 0, 0, 0, .05f, 0, Chin), A(.18f, .10f, 0, .05f, 0, .12f, 0, Chin), A(.42f, .95f, 0, 1.30f, .4f, .55f, 0, Arch), A(.60f, 1.35f, 0, 1.75f, 1.2f, .95f, .1f, Spread), A(.84f, 1.55f, 0, 1.90f, 3.6f, 1.20f, .1f, Wrapped), A(1.10f, 1.60f, 0, 1.95f, 5.9f, 1.38f, 0, Wrapped), A(1.20f, 1.60f, 0, 1.98f, 6.283f, 1.45f, 0, Wrapped), K(1.52f, 4.4f, 0, .16f, 6.283f, 1.54f, 0, Wrapped, true), K(1.68f, 4.6f, 0, .85f, 6.283f, 1.40f, 0, Wrapped) },
                new[] { C(.76f, Does.Bind), C(1.14f, Does.Snap), C(1.52f, Does.Slam, 1.8f) }, L(.36f, 1.52f, 3, Part.Body))),

            /// Wrapped up like a punching bag, and he is yours: ten in the face, as fast as you like, and the last one sends him.
            Barrage = Bag(.36f, Make("Barrage", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.05f, .06f, 0, .92f, 0, .05f, 0, Chin), K(.18f, .12f, 0, .93f, 0, .14f, 0, Chin), K(.30f, .08f, 0, .92f, 0, -.04f, 0, Wrapped), K(.36f, .06f, 0, .92f, 0, 0, 0, Wrapped), K(.42f, .14f, 0, .95f, 0, .12f, 0, Wrapped), K(.60f, 1.5f, 0, 1.35f, 1.6f, .50f, 0, Wrapped), K(.84f, 2.9f, 0, 1.60f, 4.8f, .95f, 0, Wrapped), K(1.06f, 3.7f, 0, .16f, 6.283f, 1.54f, 0, Wrapped, true), K(1.20f, 3.85f, 0, .55f, 6.283f, 1.40f, 0, Wrapped) },
                new[] { C(.22f, Does.Bind), C(1.06f, Does.Slam, 1.1f) })),
            /// By his feet: down on one side, down on the other, and once more in the middle. Like a carpet.
            Flail = Make("Flail", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), R(.05f, .92f, 2, .92f, .2f, 0, .05f, Twirl), R(.13f, .98f, 6, .95f, .5f, .05f, .08f, Twirl), R(.30f, 1.9f, 18, 1.10f, .3f, .80f, .05f, Blown), R(.44f, 2.4f, 24, 1.70f, 0, 1.15f, 0, Hung), R(.54f, 2.55f, 20, 2.10f, 0, 1.05f, 0, Hung), R(.74f, 2.6f, -22, .16f, 0, 1.54f, 0, Hits, true), R(.94f, 2.55f, -8, 2.10f, 0, 1.20f, 0, Hung), R(1.14f, 2.6f, 22, .16f, 0, 1.54f, 0, Hits, true), R(1.38f, 2.55f, 6, 2.70f, 0, 1.10f, 0, Hung), R(1.60f, 2.6f, 0, .16f, 0, 1.54f, 0, Hits, true), R(1.74f, 2.65f, 0, .60f, 0, 1.38f, 0, Limp) },
                new[] { C(.44f, Does.Snap), C(.74f, Does.Slam, .7f), C(1.14f, Does.Slam, .8f), C(1.60f, Does.Slam, 1.2f) }, L(.30f, 1.60f, 3, Part.Legs)),
            /// Arms and legs out, and round like the sails of a mill, three times.
            Windmill = Make("Windmill", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.05f, .05f, .03f, .92f, .2f, 0, .10f, Twirl), K(.14f, .14f, .04f, .98f, .1f, 0, .5f, Twirl), K(.36f, 1.4f, .05f, 1.65f, 0, .05f, 4.4f, Spread), K(.62f, 1.8f, 0, 1.95f, 0, .06f, 10.2f, Spread), K(.86f, 1.95f, 0, 2.15f, 0, .15f, 15.7f, Spread), K(1.02f, 2.0f, 0, 2.25f, 0, .55f, 18.2f, Spread), K(1.10f, 2.0f, 0, 2.25f, 0, .85f, 18.85f, Spread), K(1.28f, 2.1f, 0, .16f, 0, 1.54f, 18.85f, Hits, true), K(1.42f, 2.15f, 0, .62f, 0, 1.38f, 18.85f, Limp) },
                new[] { C(.34f, Does.Snap), C(1.08f, Does.Snap), C(1.28f, Does.Slam, 1f) }, L(.26f, 1.28f, 3, Part.Body)),
            /// Away and back into your fist, off to the side and back into the other one, up, and down.
            Pinball = Make("Pinball", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.05f, .06f, 0, .92f, 0, -.05f, 0, Fold), K(.13f, .10f, 0, .93f, 0, 0, 0, Fold), K(.30f, 1.7f, -.5f, 1.08f, 0, .32f, 0, Blown), K(.40f, 2.0f, -.6f, 1.12f, 0, .12f, 0, Arch), K(.58f, .40f, 0, 1.05f, 0, -.12f, 0, Arch, true), K(.62f, .42f, .05f, 1.04f, 0, -.05f, 0, Fold), K(.82f, 1.6f, 1.2f, 1.12f, 0, .30f, .15f, Blown), K(.92f, 1.8f, 1.35f, 1.15f, 0, .10f, .10f, Arch), K(1.10f, .40f, .05f, 1.05f, 0, -.12f, 0, Arch, true), K(1.15f, .45f, 0, 1.08f, 0, .05f, 0, Chin), K(1.36f, 1.2f, 0, 2.60f, 0, .50f, 0, Arch), K(1.52f, 1.6f, 0, 2.95f, 0, 1.10f, 0, Spread), K(1.70f, 1.7f, 0, .16f, 0, 1.54f, 0, Hits, true), K(1.84f, 1.75f, 0, .62f, 0, 1.38f, 0, Limp) },
                new[] { C(.40f, Does.Snap), C(.58f, Does.Bang, .7f), C(.92f, Does.Snap), C(1.10f, Does.Bang, .9f), C(1.50f, Does.Snap), C(1.70f, Does.Slam, 1.1f) }, L(.26f, .58f, 3, Part.Body), L(.78f, 1.10f, 3, Part.Body), L(1.40f, 1.70f, 3, Part.Body)),
            /// The floor pulled out from under him, over the roof on his back to your feet, up, and down again.
            Carpet = Make("Carpet", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.05f, .06f, 0, .92f, 0, -.05f, 0, Fold), K(.13f, .10f, 0, .93f, 0, 0, 0, Fold), K(.32f, 1.7f, 0, 1.05f, 0, .50f, 0, Blown), K(.46f, 2.3f, 0, .60f, 0, 1.20f, 0, Blown), K(.54f, 2.5f, 0, .16f, 0, 1.54f, 0, Hits, true), K(.68f, 2.6f, 0, .22f, 0, 1.50f, 0, Limp), K(.92f, 1.3f, 0, .22f, 0, 1.46f, 0, Hung), K(1.10f, 1.0f, 0, 1.40f, 0, 1.15f, 0, Hung), K(1.30f, 1.3f, 0, 2.70f, 0, 1.00f, 0, Hung), K(1.44f, 1.6f, 0, 2.95f, 0, 1.15f, 0, Spread), K(1.62f, 1.9f, 0, .16f, 0, 1.54f, 0, Hits, true), K(1.76f, 1.95f, 0, .62f, 0, 1.38f, 0, Limp) },
                new[] { C(.54f, Does.Slam, .5f), C(.70f, Does.Snap), C(1.40f, Does.Snap), C(1.62f, Does.Slam, 1.1f) }, L(.58f, 1.62f, 3, Part.Legs)),
            /// Out in a wide bow, spinning, and round and back to where your arm is.
            Boomerang = Make("Boomerang", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), R(.05f, .92f, 2, .92f, .3f, 0, .05f, Twirl), R(.13f, 1.0f, 6, .95f, 1.2f, 0, .08f, Twirl), R(.34f, 2.4f, 20, 1.25f, 5.0f, .15f, .1f, Spread), R(.56f, 3.7f, 14, 1.60f, 9.4f, .20f, .1f, Spread), R(.76f, 3.9f, -4, 1.70f, 13.4f, .20f, 0, Spread), R(.96f, 2.7f, -14, 1.45f, 17.0f, .05f, 0, Spread), R(1.12f, 1.35f, -3, 1.12f, 18.85f, -.12f, 0, Arch, true), R(1.17f, 1.40f, -2, 1.14f, 18.85f, .10f, 0, Chin), R(1.34f, 1.80f, 0, 1.35f, 18.85f, .95f, 0, Spread), R(1.50f, 2.1f, 0, .16f, 18.85f, 1.54f, 0, Hits, true), R(1.64f, 2.2f, 0, .55f, 18.85f, 1.40f, 0, Limp) },
                new[] { C(.60f, Does.Snap), C(1.12f, Does.Bang, 1f), C(1.50f, Does.Slam, .9f) }, L(.42f, 1.12f, 1, Part.Body)),
            /// Heels over head, twice, and flat on his back.
            Somersault = Make("Somersault", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.05f, .02f, 0, .98f, 0, .10f, 0, Chin), K(.15f, .06f, 0, 1.08f, 0, .20f, 0, Chin), K(.34f, .60f, 0, 2.05f, 0, 1.9f, 0, Arch), K(.52f, .95f, 0, 2.65f, 0, 5.4f, 0, Ball), K(.70f, 1.20f, 0, 2.70f, 0, 9.2f, 0, Ball), K(.90f, 1.45f, 0, 1.70f, 0, 12.9f, 0, Spread), K(1.04f, 1.55f, 0, .16f, 0, 14.106f, 0, Hits, true), K(1.18f, 1.6f, 0, .62f, 0, 13.95f, 0, Limp) },
                new[] { C(1.04f, Does.Slam, 1f) }),
            /// Up, and down, and up, and down. He is a ball, and you have him on a string.
            Dribble = Make("Dribble", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.05f, .02f, 0, .98f, 0, .10f, 0, Chin), K(.15f, .06f, 0, 1.06f, 0, .16f, 0, Chin), K(.32f, .75f, 0, 2.05f, 0, .60f, 0, Arch), K(.46f, 1.10f, 0, 2.35f, 0, 1.15f, 0, Spread), K(.62f, 1.20f, 0, .16f, 0, 1.54f, 0, Hits, true), K(.82f, 1.25f, 0, 1.55f, 0, 1.50f, 0, Limp), K(.98f, 1.25f, 0, .16f, 0, 1.54f, 0, Hits, true), K(1.18f, 1.30f, 0, 2.15f, 0, 1.45f, 0, Limp), K(1.28f, 1.30f, 0, 2.25f, 0, 1.48f, 0, Spread), K(1.44f, 1.35f, 0, .16f, 0, 1.54f, 0, Hits, true), K(1.58f, 1.4f, 0, .62f, 0, 1.38f, 0, Limp) },
                new[] { C(.44f, Does.Snap), C(.62f, Does.Slam, .7f), C(.98f, Does.Slam, .8f), C(1.26f, Does.Snap), C(1.44f, Does.Slam, 1.2f) }, L(.40f, 1.44f, 3, Part.Body)),

            /// In the air: head down, round and round, and into the roof like a drill.
            Drill = Air(Make("Drill", new[] { A(0, 0, 0, 0, 0, 0, 0, Guard), A(.05f, .04f, 0, 0, 0, -.05f, 0, Fold), A(.14f, .10f, 0, .04f, 0, .2f, 0, Chin), A(.34f, .75f, 0, .75f, 1.5f, 1.9f, 0, Arch), A(.50f, 1.05f, 0, 1.05f, 6.0f, 2.95f, 0, Wrapped), A(.62f, 1.15f, 0, 1.05f, 11.0f, 3.14f, 0, Wrapped), K(.96f, 3.6f, 0, .86f, 25.13f, 3.14f, 0, Wrapped, true), K(1.10f, 3.9f, 0, .95f, 25.13f, 2.55f, 0, Limp) },
                new[] { C(.44f, Does.Bind), C(.60f, Does.Snap), C(.96f, Does.Slam, 1.3f) }, L(.34f, .60f, 3, Part.Body))),
            /// In the air: on the end of your web from one side to the other, over the top, and down.
            Pendulum = Air(Make("Pendulum", new[] { A(0, 0, 0, 0, 0, 0, 0, Guard), A(.05f, .05f, .03f, 0, .1f, 0, .1f, Twirl), A(.14f, .12f, .06f, .02f, .1f, 0, .1f, Twirl), A(.32f, 1.2f, .8f, .10f, 0, .3f, .2f, Blown), A(.44f, 1.5f, 1.2f, .05f, 0, .2f, .5f, Hung), A(.62f, 1.7f, .5f, -.75f, 0, .1f, .2f, Hung), A(.80f, 1.7f, -.5f, -.75f, 0, .1f, -.2f, Hung), A(.96f, 1.6f, -1.2f, .10f, 0, .2f, -.7f, Hung), A(1.10f, 1.4f, -1.0f, .95f, 0, .6f, -.5f, Spread), A(1.24f, 1.4f, -.3f, 1.25f, 0, 1.10f, -.1f, Spread), K(1.56f, 4.2f, 0, .16f, 0, 1.54f, 0, Hits, true), K(1.70f, 4.5f, 0, .70f, 0, 1.38f, 0, Limp) },
                new[] { C(.42f, Does.Snap), C(1.22f, Does.Snap), C(1.56f, Does.Slam, 1.3f) }, L(.30f, 1.56f, 3, Part.Body))),
            /// In the air: down on a string, back up into your fist, and down without one.
            Double = Air(Make("Double", new[] { A(0, 0, 0, 0, 0, 0, 0, Guard), A(.05f, .04f, 0, 0, 0, -.05f, 0, Fold), A(.14f, .10f, 0, -.02f, 0, 0, 0, Fold), A(.32f, 1.2f, 0, -1.10f, 0, .55f, 0, Blown), A(.44f, 1.45f, 0, -1.50f, 0, .40f, 0, Arch), A(.66f, .32f, 0, .02f, 0, -.10f, 0, Arch, true), A(.70f, .36f, 0, .02f, 0, 0, 0, Fold), A(.88f, 1.0f, 0, .55f, 0, .60f, 0, Blown), A(1.00f, 1.3f, 0, .65f, 0, 1.10f, 0, Spread), K(1.32f, 4.4f, 0, .16f, 0, 1.54f, 0, Hits, true), K(1.46f, 4.7f, 0, .72f, 0, 1.38f, 0, Limp) },
                new[] { C(.44f, Does.Snap), C(.66f, Does.Bang, 1f), C(1.32f, Does.Slam, 1.3f) }, L(.26f, .66f, 3, Part.Body))),

            /// The last one, by hand: ten in the face, up into the sky, and the world waits for him to come down.
            Finale = Bag(.36f, Make("Finale", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.05f, .06f, 0, .92f, 0, .05f, 0, Chin), K(.18f, .12f, 0, .93f, 0, .14f, 0, Chin), K(.30f, .08f, 0, .92f, 0, -.04f, 0, Wrapped), K(.36f, .06f, 0, .92f, 0, 0, 0, Wrapped), K(.42f, .10f, 0, 1.02f, 0, .12f, 0, Wrapped), K(.62f, .9f, 0, 2.60f, 1.4f, .45f, 0, Wrapped), K(.84f, 1.5f, 0, 3.60f, 5.0f, .85f, 0, Wrapped), K(1.10f, 1.8f, 0, 3.95f, 10.4f, 1.20f, 0, Wrapped), K(1.34f, 1.9f, 0, 4.00f, 12.57f, 1.45f, 0, Wrapped), K(1.56f, 1.9f, 0, .16f, 12.57f, 1.54f, 0, Wrapped, true), K(1.72f, 1.95f, 0, .90f, 12.57f, 1.38f, 0, Wrapped) },
                new[] { C(.22f, Does.Bind), C(1.28f, Does.Snap), C(1.56f, Does.Slam, 1.6f) }, L(1.00f, 1.56f, 3, Part.Body))),
            /// The last one, in a whirlwind: round and round and up, faster and faster, and down out of the middle of it.
            Tornado = Make("Tornado", Whirl(), new[] { C(.34f, Does.Snap), C(1.72f, Does.Snap), C(1.96f, Does.Slam, 1.6f) }, L(.26f, 1.96f, 3, Part.Body)),
            /// The last one, in the air: a ball, thrown as high as you can, and past you all the way to the roof.
            Comet = Air(Make("Comet", new[] { A(0, 0, 0, 0, 0, 0, 0, Guard), A(.05f, .04f, 0, 0, 0, .05f, 0, Chin), A(.18f, .10f, 0, .05f, 0, .15f, 0, Chin), A(.42f, .95f, 0, 1.35f, 0, 1.6f, 0, Arch), A(.64f, 1.35f, 0, 1.95f, 0, 5.2f, 0, Ball), A(.90f, 1.60f, 0, 2.15f, 0, 9.6f, 0, Ball), A(1.12f, 1.65f, 0, 2.15f, 0, 12.6f, 0, Ball), A(1.24f, 1.65f, 0, 2.15f, 0, 13.6f, 0, Spread), K(1.56f, 4.4f, 0, .16f, 0, 14.106f, 0, Hits, true), K(1.72f, 4.6f, 0, .90f, 0, 13.95f, 0, Limp) },
                new[] { C(1.20f, Does.Snap), C(1.56f, Does.Slam, 1.9f) }, L(1.06f, 1.56f, 3, Part.Body)));

        // --- in the middle of a string: he comes out of it on his feet ---------------------------------------------------------------

        public static readonly Act
            /// Your hook takes his head with it, and the rest of him follows: once round.
            Spin = Stays(Make("Spin", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.05f, .05f, .03f, .92f, .4f, 0, .06f, Twirl), K(.16f, .12f, .07f, .94f, 2.1f, 0, .09f, Twirl), K(.34f, .13f, .05f, .93f, 5.1f, -.02f, -.05f, Twirl), K(.46f, .08f, 0, .91f, 6.283f, .08f, 0, Chin), K(.56f, .04f, 0, .92f, 6.283f, 0, 0, Guard) }, new Cue[0])),
            /// Away he goes, and your web fetches him back before he knows it.
            Snapback = Stays(Make("Snapback", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.05f, .06f, 0, .92f, 0, -.05f, 0, Fold), K(.12f, .10f, 0, .93f, 0, 0, 0, Fold), K(.28f, 1.4f, 0, 1.06f, 0, .30f, 0, Blown), K(.38f, 1.65f, 0, 1.08f, 0, .10f, 0, Arch), K(.58f, .25f, 0, .97f, 0, -.05f, 0, Arch), K(.70f, .05f, 0, .92f, 0, 0, 0, Guard) }, new[] { C(.38f, Does.Snap) }, L(.22f, .58f, 3, Part.Body))),
            /// Your web takes his feet away, and he goes head over heels, and there he stands again.
            Flip = Stays(Make("Flip", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.08f, .04f, 0, 1.02f, 0, .15f, 0, Arch), K(.24f, .22f, 0, 1.60f, 0, 2.3f, 0, Ball), K(.40f, .24f, 0, 1.55f, 0, 4.7f, 0, Ball), K(.54f, .12f, 0, .94f, 0, 6.283f, 0, Fold, true), K(.66f, .05f, 0, .92f, 0, 6.283f, 0, Guard) }, new[] { C(.06f, Does.Snap) }, L(0f, .22f, 3, Part.Legs)));

        // --- the big one: slow, heavy, and only his ---------------------------------------------------------------------------------

        public static readonly Act
            /// Both webs on his helmet and off it comes, past you, and back into his face.
            Helmet = Stays(Make("Helmet", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.10f, .02f, 0, .92f, 0, .03f, 0, Guard), K(.24f, .04f, 0, .88f, 0, -.10f, 0, Yanked), K(.34f, .06f, 0, .90f, 0, -.06f, 0, Yanked), K(.50f, .10f, 0, .92f, 0, .06f, 0, Bald), K(.88f, .10f, 0, .92f, 0, .02f, 0, Bald), K(.94f, .16f, 0, .92f, 0, .16f, 0, Chin), K(1.12f, .62f, 0, .82f, 0, .42f, 0, Spread), K(1.32f, .85f, 0, .30f, 0, .30f, 0, Sat, true), K(1.70f, .85f, 0, .29f, 0, .22f, 0, Sat), K(2.05f, .55f, 0, .53f, 0, 0, 0, Propped), K(2.40f, .15f, 0, .92f, 0, 0, 0, Guard) },
                new[] { C(.22f, Does.Snap), C(.28f, Does.Strip), C(.28f + LID, Does.Bang, 1.3f), C(1.32f, Does.Slam, .9f) }, L(.06f, .28f + LID, 3, Part.Head))),
            /// A web on each leg, and he goes over like a tree.
            Timber = Stays(Make("Timber", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.08f, .15f, 0, .92f, 0, .08f, 0, Chin), K(.24f, .50f, 0, .92f, 0, .10f, 0, Chin), K(.36f, .62f, 0, .92f, 0, .22f, 0, Spread), K(.56f, .85f, 0, .74f, 0, .72f, 0, Spread), K(.76f, 1.05f, 0, .17f, 0, 1.54f, 0, Hits, true), K(.90f, 1.06f, 0, .46f, 0, 1.42f, 0, Limp), K(1.04f, 1.06f, 0, .17f, 0, 1.52f, 0, Hits, true), K(1.40f, 1.06f, 0, .17f, 0, 1.50f, 0, Hits), K(1.80f, 1.0f, 0, .30f, 0, .30f, 0, Sat), K(2.12f, .65f, 0, .53f, 0, 0, 0, Propped), K(2.50f, .20f, 0, .92f, 0, 0, 0, Guard) },
                new[] { C(.30f, Does.Snap), C(.76f, Does.Slam, 2f) }, L(.14f, .76f, 3, Part.Legs))),
            /// The end of a string: your hook takes him over sideways.
            Lurch = Stays(Make("Lurch", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.06f, .04f, .04f, .92f, .15f, 0, .06f, Flung), K(.24f, .10f, .30f, .84f, .35f, 0, .22f, Flung), K(.42f, .12f, .48f, .53f, .35f, -.05f, .12f, Propped, true), K(.64f, .12f, .48f, .54f, .30f, -.05f, .08f, Propped), K(.98f, .08f, .15f, .92f, 0, 0, 0, Guard) }, new[] { C(.42f, Does.Slam, .5f) })),
            /// Folded over your fists, off his feet, and down on one knee.
            Buckle = Stays(Make("Buckle", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.06f, .06f, 0, .95f, 0, 0, 0, Fold), K(.22f, .45f, 0, 1.02f, 0, .04f, 0, Fold), K(.38f, .75f, 0, .53f, 0, -.05f, 0, Propped, true), K(.64f, .78f, 0, .54f, 0, -.05f, 0, Propped), K(1.00f, .25f, 0, .92f, 0, 0, 0, Guard) }, new[] { C(.38f, Does.Slam, .5f) })),
            /// Right on the chin: back on his heels, arms going round, and only just not over.
            Totter = Stays(Make("Totter", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.06f, .05f, 0, .94f, 0, .08f, 0, Chin), K(.24f, .30f, 0, .93f, 0, .30f, 0, Arch), K(.42f, .42f, 0, .90f, 0, .40f, 0, Spread), K(.60f, .36f, 0, .90f, 0, .08f, 0, Spread), K(.76f, .30f, 0, .86f, 0, -.16f, 0, Yanked), K(1.00f, .15f, 0, .92f, 0, 0, 0, Guard) }, new Cue[0])),
            /// Your web has his legs: on both knees, right in front of you.
            Knees = Stays(Make("Knees", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.08f, .05f, 0, .90f, 0, .05f, 0, Chin), K(.20f, .12f, 0, .76f, 0, -.05f, .05f, Yanked), K(.34f, .14f, 0, .52f, 0, -.08f, 0, Knelt, true), K(.64f, .14f, 0, .53f, 0, -.04f, 0, Knelt), K(.84f, .12f, 0, .60f, 0, 0, 0, Propped), K(1.05f, .08f, 0, .92f, 0, 0, 0, Guard) }, new[] { C(.06f, Does.Snap), C(.34f, Does.Slam, .6f) }, L(0f, .34f, 3, Part.Legs))),
            /// The end of him: on his knees, tied up, and his face is where your fists are. Ten, and then he gets up once more and falls like a house.
            Demolish = Bag(.62f, Make("Demolish", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.08f, .05f, 0, .90f, 0, .05f, 0, Chin), K(.20f, .10f, 0, .76f, 0, -.05f, .05f, Yanked), K(.36f, .10f, 0, .52f, 0, -.08f, 0, Knelt, true), K(.50f, .08f, 0, .53f, 0, 0, 0, Bound), K(.62f, .06f, 0, .52f, 0, 0, 0, Bound), K(.72f, .12f, 0, .54f, 0, .16f, 0, Bound), K(.98f, .16f, 0, .90f, 0, .10f, 0, Wrapped), K(1.18f, .14f, 0, .92f, 0, -.05f, .03f, Wrapped), K(1.40f, .20f, 0, .92f, 0, .10f, 0, Wrapped), K(1.62f, .52f, 0, .84f, 0, .48f, 0, Wrapped), K(1.90f, 1.20f, 0, .17f, 0, 1.54f, 0, Wrapped, true), K(2.04f, 1.22f, 0, .42f, 0, 1.44f, 0, Wrapped) },
                new[] { C(.06f, Does.Snap), C(.36f, Does.Slam, .6f), C(.46f, Does.Bind), C(1.90f, Does.Slam, 2.2f) }, L(0f, .36f, 3, Part.Legs))),
            /// A hundred and fifty kilos, up over the roof and straight down again.
            Wrecker = Make("Wrecker", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.08f, .06f, 0, .92f, 0, .06f, 0, Chin), K(.26f, .30f, 0, .84f, 0, -.05f, 0, Yanked), K(.40f, .50f, 0, 1.05f, 0, .10f, 0, Arch), K(.70f, 1.10f, 0, 2.60f, .3f, .45f, .05f, Arch), K(.98f, 1.60f, 0, 3.55f, .6f, .95f, .1f, Spread), K(1.20f, 1.80f, 0, 3.75f, .4f, 1.35f, .1f, Spread), K(1.34f, 1.85f, 0, 3.75f, 0, 1.45f, 0, Spread), K(1.62f, 1.9f, 0, .17f, 0, 1.54f, 0, Hits, true), K(1.80f, 1.95f, 0, .85f, 0, 1.40f, 0, Limp), K(1.98f, 2.0f, 0, .17f, 0, 1.52f, 0, Hits, true), K(2.10f, 2.0f, 0, .30f, 0, 1.46f, 0, Limp) },
                new[] { C(.36f, Does.Snap), C(1.30f, Does.Snap), C(1.62f, Does.Slam, 2.4f), C(1.98f, Does.Slam, .8f) }, L(.20f, 1.62f, 3, Part.Body)),
            /// By the legs, low from one side to the other and back, and whoever stands there goes with him. Then up, and down.
            Titan = Sweeps(Make("Titan", new[] { K(0, 0, 0, .92f, 0, 0, 0, Guard), R(.08f, .94f, 2, .92f, .2f, 0, .05f, Flung), R(.20f, 1.05f, 8, .92f, .4f, .10f, .08f, Flung), R(.44f, 2.2f, 24, .95f, .3f, .80f, .05f, Blown), R(.62f, 2.8f, 33, .88f, 0, 1.38f, 0, Hung), R(.72f, 2.85f, 34, .86f, 0, 1.42f, 0, Hung), R(1.06f, 2.85f, -30, .80f, 0, 1.46f, 0, Hung), R(1.18f, 2.85f, -34, .84f, 0, 1.46f, 0, Hung), R(1.48f, 2.85f, 28, .84f, 0, 1.46f, 0, Hung), R(1.60f, 2.85f, 33, .98f, 0, 1.40f, 0, Hung), R(1.86f, 2.95f, 14, 2.60f, 0, 1.00f, 0, Hung), R(2.08f, 3.0f, 2, 3.20f, 0, 1.15f, 0, Spread), R(2.18f, 3.0f, 0, 3.22f, 0, 1.30f, 0, Spread), R(2.42f, 2.8f, 0, .17f, 0, 1.54f, 0, Hits, true), R(2.58f, 2.85f, 0, .60f, 0, 1.40f, 0, Limp) },
                new[] { C(.62f, Does.Snap), C(1.14f, Does.Snap), C(2.12f, Does.Snap), C(2.42f, Does.Slam, 2.2f) }, L(.34f, 2.42f, 3, Part.Legs)));

        /// Up in a screw, two and a half times round a spot in front of you.
        static Key[] Whirl()
        {
            var k = new List<Key> { K(0, 0, 0, .92f, 0, 0, 0, Guard), K(.05f, .05f, .03f, .92f, .3f, 0, .05f, Twirl), K(.14f, .14f, .08f, .95f, 1.2f, 0, .08f, Twirl) };
            for (int n = 0; n <= 10; n++) { float u = n / 10f, turn = 0.9f + u * 5f * Mathf.PI, wide = 0.75f - 0.35f * u; k.Add(K(.36f + 1.20f * u, 1.65f - wide * Mathf.Cos(turn), wide * Mathf.Sin(turn), 1.15f + 2.2f * u, 3.5f + 21.633f * u, .10f + .25f * u, .10f, n < 6 ? Spread : Twirl)); }
            k.Add(K(1.74f, 1.75f, 0, 3.55f, 25.133f, 1.20f, 0, Spread)); k.Add(K(1.96f, 1.8f, 0, .16f, 25.133f, 1.54f, 0, Hits, true)); k.Add(K(2.12f, 1.85f, 0, .88f, 25.133f, 1.38f, 0, Limp)); return k.ToArray();
        }

        static Act Air(Act a) { a.air = true; return a; }
        static Act Sweeps(Act a) { a.sweeps = true; return a; }
        static Act Stays(Act a) { a.stays = true; return a; }
        static Act Bag(float t, Act a) { a.bag = t; return a; }
        public static readonly Act[] All = { Whip, Cannon, Top, Carousel, Yoyo, Barrage, Flail, Windmill, Pinball, Carpet, Boomerang, Somersault, Dribble, Spike, Wheel, Drill, Pendulum, Double, Encore, Hammer, Finale, Tornado, Meteor, Comet, Spin, Snapback, Flip }, Big = { Helmet, Timber, Lurch, Buckle, Totter, Knees, Demolish, Wrecker, Titan };
        static readonly Act[] BIGEND = { Demolish, Wrecker, Titan }, AIR = { Spike, Drill, Double, Wheel, Pendulum }, AIRSIDE = { Wheel, Pendulum, Spike, Drill, Double }, AIREND = { Meteor, Comet }, END = { Finale, Encore, Tornado, Hammer }, ENDSIDE = { Hammer, Tornado, Finale, Encore },
            ROUND = { Carousel, Barrage, Flail, Top, Boomerang, Pinball, Windmill, Cannon, Whip }, RISE = { Yoyo, Dribble, Somersault, Barrage, Windmill, Whip }, PUSH = { Cannon, Carpet, Boomerang, Barrage, Whip, Flail }, AHEAD = { Barrage, Whip, Pinball, Carpet, Cannon, Dribble, Yoyo };
        /// What fits a swing, best first.
        public static Act[] For(Swing how, bool last, bool air, bool big = false) { if (big) return BIGEND; bool side = how == Swing.Left || how == Swing.Right; return air ? last ? AIREND : side ? AIRSIDE : AIR : last ? side ? ENDSIDE : END : side ? ROUND : how == Swing.Upper ? RISE : how == Swing.Both ? PUSH : AHEAD; }

        // --- in between the keys --------------------------------------------------------------------------------------------------

        /// Smooth, and never past a key: where he stops or turns round he really does. side -1: the other way round.
        public void At(float t, float side, float[] to)
        {
            int n = keys.Length, i = 0; while (i < n - 2 && keys[i + 1].t <= t) i++; Key a = keys[i], b = keys[i + 1], o = i > 0 ? keys[i - 1] : null, z = i + 2 < n ? keys[i + 2] : null;
            float h = b.t - a.t, u = Mathf.Clamp01((t - a.t) / h), u2 = u * u, u3 = u2 * u;
            for (int c = 0; c < N; c++)
            {
                float s = (b.c[c] - a.c[c]) / h, m0 = Bend(o == null ? s : (a.c[c] - o.c[c]) / (a.t - o.t), s, a.hard, false), m1 = Bend(s, z == null ? s : (z.c[c] - b.c[c]) / (z.t - b.t), b.hard, true);
                to[c] = (2f * u3 - 3f * u2 + 1f) * a.c[c] + (u3 - 2f * u2 + u) * h * m0 + (3f * u2 - 2f * u3) * b.c[c] + (u3 - u2) * h * m1;
            }
            if (side > 0f) return; to[SIDE] *= -1f; to[SPIN] *= -1f; to[TILT] *= -1f; to[POSE + 1] *= -1f; to[POSE + 2] *= -1f; to[POSE + 3] *= -1f;
            for (int g = POSE + 6; g < N; g += 6) for (int q = 0; q < 3; q++) { float w = to[g + q]; to[g + q] = to[g + 3 + q]; to[g + 3 + q] = w; if (q == 0) { to[g] *= -1f; to[g + 3] *= -1f; } }
        }
        static float Bend(float into, float from, bool hard, bool coming) => hard ? (coming ? into : from) * 1.4f : into * from <= 0f ? 0f : 2f * into * from / (into + from);

        /// Every joint, with his feet on the floor under at and high metres up from there.
        public static void Shape(float[] c, Vector3 at, float yaw, float scale, Vector3[] goal)
        {
            Basis body = new Basis(G.Up, yaw + c[SPIN]) * new Basis(V(0, 0, 1), c[TILT]) * new Basis(G.Right, c[LIE]); Vector3 World(Vector3 p) => at + body * (p - Stance.Hips) * scale; const int P = POSE;
            Basis Turned(float k) => new Basis(G.Up, c[P + 1] * (0.35f + 0.65f * k)) * new Basis(G.Right, c[P] * k) * new Basis(V(0, 0, 1), c[P + 2] * k);
            Basis mid = Turned(0.45f), top = Turned(1f), hip = new Basis(G.Up, c[P + 1] * 0.35f); Vector3 chest = Stance.Hips + hip * (Stance.Spine - Stance.Hips) + mid * (Stance.Chest - Stance.Spine); goal[Flesh.HEAD] = World(chest + top * (Flesh.Rest[Flesh.HEAD] - Stance.Chest + V(c[P + 3], c[P + 4], c[P + 5])));
            for (int k = 0; k < 2; k++)
            {
                float m = k == 0 ? -1f : 1f; int h = P + 6 + 3 * k, g = P + 12 + 3 * k; Vector3 a = Stance.Hips + hip * (Flesh.Rest[Flesh.HIP + k] - Stance.Hips), foot = V(c[g], c[g + 1] + Flesh.Rest[Flesh.FOOT].y, c[g + 2]), knee = Stance.Joint(a, ref foot, Stance.THIGH, Stance.SHIN, V(m * 0.22f, 0, -1));
                Vector3 sh = chest + top * (Flesh.Rest[Flesh.SHO + k] - Stance.Chest), hand = chest + top * (V(c[h], c[h + 1], c[h + 2]) - Stance.Chest); float over = G.Smooth(-0.08f, 0.40f, hand.y - sh.y); Vector3 elbow = Stance.Joint(sh, ref hand, Stance.UPPER, Stance.LOWER, Vector3.Lerp(V(m * 0.6f, -0.6f, 0.35f), V(m, -0.25f, 0.1f), over));
                goal[Flesh.HIP + k] = World(a); goal[Flesh.KNEE + k] = World(knee); goal[Flesh.FOOT + k] = World(foot); goal[Flesh.SHO + k] = World(sh); goal[Flesh.ELB + k] = World(elbow); goal[Flesh.FIST + k] = World(hand);
            }
        }
    }

    /// The big moves in a fight: which one, is there room for it, and one frame of it after the other. The man and the webs are made beforehand, your view and your hands stay yours. When it is over he is only a body again.
    public partial class Fight
    {
        readonly float[] _key = new float[Act.N]; static readonly float[] _turns = { 0f, 0.4f, -0.4f, 0.8f, -0.8f }, _sides = { 1.2f, -1.2f, 1.6f, -1.6f, 2f, -2f };          // the last one goes along the edge sooner than without his move

        bool Play(Foe f, Swing how, bool last, Swinger p)
        {
            foreach (Act a in Act.For(how, last, f == up, f.heavy).OrderBy(Seen)) if (Perform(a, f, how == Swing.Left ? -1f : 1f, p)) { _done[a] = Seen(a) + 1; return true; }          // whatever you have seen least comes first, so none comes back before you have had the others
            return false;
        }
        readonly Dictionary<Act, int> _done = new Dictionary<Act, int>(); int Seen(Act a) => _done.TryGetValue(a, out int n) ? n : 0;
        /// This one, if there is room for it: straight ahead, a bit to the side, or smaller.
        public bool Perform(Act a, Foe f, float side, Swinger p)
        {
            Vector3 way = f.Middle - head; way.y = 0f; way = G.Norm(way); if (way == Vector3.zero) way = _look; Vector3 hips = (f.body.p[0] + f.body.p[1]) * 0.5f; float floor = a.air ? f.home : world.FloorBelow(hips + G.Up * 0.3f); if (hips.y - floor > (a.air ? 15f : 1.7f)) return false;          // from the air it goes into the roof he stood on, never past it into the street
           
            for (int far = 0; far < (Lone(f) ? 2 : 1); far++) foreach (float k in _wide) foreach (float t in far == 0 ? _turns : _sides) { Vector3 w = new Basis(G.Up, t) * way; if (Room(a, hips, floor, w, side, k, f.Scale)) { Begin(f, a, hips, floor, w, side, k, p); return true; } }
            return false;
        }
        static readonly float[] _wide = { 1f, 0.75f, 0.55f };

        Vector3 Hip(Act a, float t, Vector3 hips, float floor, Vector3 way, float side, float wide, float scale)
        {
            a.At(t, side, _key); var right = new Vector3(-way.z, 0, way.x); float y = Mathf.Lerp(hips.y + _key[Act.HIGH], floor + _key[Act.HIGH] * scale, _key[Act.GROUND]); Vector3 at = hips + way * (_key[Act.OUT] * wide) + right * (_key[Act.SIDE] * wide); at.y = y; return at;
        }

        /// Nothing in the way, a floor where he needs one, and not through you.
        bool Room(Act a, Vector3 hips, float floor, Vector3 way, float side, float wide, float scale)
        {
            Vector3 was = hips; for (float t = 0.05f; ; t += 0.05f)
            {
                bool end = t >= a.length; Vector3 at = Hip(a, Mathf.Min(t, a.length), hips, floor, way, side, wide, scale), d = at - was; float l = G.Len(d); if (l > 0.02f && world.Raycast(was, d / l, l, true)) return false; d.y = 0f; l = G.Len(d); if (l > 0.02f && world.Raycast(at, d / l, 0.6f, true)) return false; Act.Shape(_key, at, Mathf.Atan2(way.x, way.z), scale, _pose); if (Behind(at, _pose[Flesh.HEAD]) || Behind(at, (_pose[Flesh.FOOT] + _pose[Flesh.FOOT + 1]) * 0.5f) || Behind(at, _pose[Flesh.FIST]) || Behind(at, _pose[Flesh.FIST + 1])) return false; if (t > 0.3f && G.Flat(at - head) < 0.8f && Mathf.Abs(at.y - head.y) < 1.3f && G.Dot(at - head, _look) < 0.4f) return false;
                if (_key[Act.GROUND] > 0.99f && _key[Act.HIGH] < 1.6f && Mathf.Abs(world.FloorBelow(new Vector3(at.x, floor + 1.2f, at.z), true) - floor) > 0.2f) return false; if (end) return !world.Raycast(at, way, 1.1f, true) && Mathf.Abs(world.FloorBelow(new Vector3(at.x, floor + 1.2f, at.z) + way * 0.9f, true) - floor) < 0.2f; was = at;
            }
        }

        readonly Vector3[] _pose = new Vector3[Flesh.N];
        /// Is there a wall between his hips and that part of him? The floor does not count.
        bool Behind(Vector3 at, Vector3 q) { Vector3 d = q - at; float l = G.Len(d); return l > 0.05f && world.Raycast(at, d / l, l + 0.08f, true) && Mathf.Abs(world.hitN.y) < 0.5f; }

        void Begin(Foe f, Act a, Vector3 hips, float floor, Vector3 way, float side, float wide, Swinger p)
        {
            Drop(f); for (int i = 0; i < 2; i++) { f.body.held[i] = -1; if (grip[i] == f) grip[i] = null; } if (f == up) { up = null; p.hover = 0.2f; } f.act = a; f.bagged = 0; f.bagT = f.arm = 0f; f.sway = f.swayV = Vector2.zero; if (a.stays || a.bag > 0f) _shown = f; f.actT = 0f; f.actSide = side; f.actK = wide; f.actAt = new Vector3(hips.x, floor, hips.z); f.actY = hips.y; f.actWay = way; f.actBy = p; f.actFrom ??= new Vector3[Flesh.N]; f.body.p.CopyTo(f.actFrom, 0);
            f.bound = f.stun = f.juggle = f.comes = 0f; f.tied = false; f.hot = f.smash = false; f.vel = Vector3.zero; f.Turn(Mood.Out); _gap = Mathf.Max(_gap, a.length * (wits && level > 0 ? 0.3f : 0.6f)); _safe = Mathf.Max(_safe, a.length * 0.7f); trace?.Invoke($"big move: {a.name}, {wide:0.00} wide");
        }

        /// One frame. Your time, not theirs: how slow it is, is part of the move.
        void Acts(Foe f, Flesh b)
        {
            Act a = f.act; Swinger p = f.actBy; float was = f.actT, dt = _step; f.actT += dt; if (Bagged(f)) { f.actT = Mathf.Min(f.actT, a.bag); f.bagT += dt; _gap = Mathf.Max(_gap, 0.7f); _safe = Mathf.Max(_safe, 0.5f); } if (a.air) f.actY += head.y - _headWas.y;          // you may still be on your way up
             float t = Mathf.Min(f.actT, a.length); Vector3 hips = new Vector3(f.actAt.x, f.actY, f.actAt.z), at = Hip(a, t, hips, f.actAt.y, f.actWay, f.actSide, f.actK, f.Scale);
            if (a.bag > 0f) { if (f.actT <= a.bag) f.arm = Mathf.MoveTowards(f.arm, Mathf.Clamp(G.Dot(at - head, f.actWay) - ARM * Mathf.Min(f.Scale, 1.1f), -0.5f, 0.6f), dt * 1.6f); at -= f.actWay * f.arm; f.swayV += (f.sway * -90f - f.swayV * 7f) * dt; f.sway += f.swayV * dt; var right = new Vector3(-f.actWay.z, 0, f.actWay.x); at += (f.actWay * Mathf.Sin(f.sway.x) + right * Mathf.Sin(f.sway.y)) * (0.9f * f.Scale); _key[Act.LIE] += f.sway.x; _key[Act.TILT] -= f.sway.y; _key[Act.POSE + 5] += f.sway.x * 0.35f; _key[Act.POSE + 3] += f.sway.y * 0.35f; }          // a bag hangs on to the floor and swings from there
            Act.Shape(_key, at, Mathf.Atan2(f.actWay.x, f.actWay.z), f.Scale, b.goal); float into = G.Smooth(0f, 0.09f, f.actT); if (into < 1f) for (int k = 0; k < Flesh.N; k++) b.goal[k] = G.Lerp(f.actFrom[k], b.goal[k], into);
            b.light = 1f; b.tied = b.roped = f.bound > 0f; b.Follow(dt, f.actAt.y); f.vel = f.velWas = b.Vel; f.pos = b.Middle - G.Up * (0.95f * f.Scale);
            foreach (Act.Cue c in a.cues) if (c.t > was && c.t <= f.actT) Does(f, a, c, b);
            if (a.air && f.actT < a.length) p.hover = 0.2f;
            int best = 0; Part on_ = Part.Body; foreach (Act.Line l in a.webs) if (f.actT >= l.from && f.actT < l.to) { best = l.hands; on_ = l.part; } if (f.actSide < 0f && best != 3) best = best == 1 ? 2 : best == 2 ? 1 : 0;
            for (int i = 0; i < 2; i++)
            {
                bool want = (best & (1 << i)) != 0 && p.lines[i].state == LineState.Idle && !p.grabbing[i] && hold[i] == null && grip[i] == null; if (!want) { if (on[i] == f) { lines[i].Release(); on[i] = null; } continue; }
                if (on[i] != f && lines[i].state == LineState.Idle && was < LastFrom(a, was) + 0.1f) { Vector3 to = b.At(on_); on[i] = f; part[i] = on_; _pulled[i] = true; lines[i].Fire(p.pos + _own + _trail[i, _head[i]].at, to, Vector3.zero); lines[i].Fly(9f, p.pos + _own + _trail[i, _head[i]].at); }
            }
            if (f.lid != null)
            {   // Past you and round and back at him, on the same two webs.
                float u = Mathf.Clamp01((f.actT - f.lidT) / Act.LID); var side = new Vector3(-f.actWay.z, 0, f.actWay.x) * f.actSide; Vector3 face = b.p[Flesh.HEAD], you = head + f.actWay * 0.85f + side * 0.55f - G.Up * 0.1f; f.lid.pos = u < 0.5f ? G.Lerp(face, you, G.Smooth(0f, 1f, u * 2f)) : G.Lerp(you, face, (u * 2f - 1f) * (u * 2f - 1f)); f.lid.vel = Vector3.zero; f.lid.ground = false;
                if (u >= 1f) { for (int i = 0; i < 2; i++) if (on[i] == f.lid) { lines[i].Release(); on[i] = null; } f.lid.vel = f.actWay * 2f + side * 1.5f + G.Up * 3f; f.lid = null; }
            }
            float speed = G.Len(f.vel); if (speed > 4f && a.sweeps) foreach (Foe e in foes)
            {
                if (e == f || !e.Up || e.Flies || e.kicked > 0f) continue; bool hit = false; for (int k = 0; k < Flesh.N && !hit; k++) hit = G.Dist(b.p[k], G.OnSegment(b.p[k], e.pos + G.Up * 0.2f, e.pos + G.Up * (e.tall - 0.2f))) < e.radius + 0.12f; if (!hit) continue;
                e.kicked = 0.8f; Tell(Hit.Kick, e.Middle, 0.8f, e); Harm(e, Mathf.Min(12f, e.health - 1f), G.Limit(f.vel, 8f) * (e.heavy ? 0.4f : 0.7f) + G.Up * 1.5f, -1, e.Middle); if (e.Up && !e.heavy) Topple(e, G.Limit(f.vel, 8f) * 0.6f + G.Up * 1.2f);
            }
            if (f.actT < a.length) return; if (a.stays) Lands(f, b); else Leave(f);
        }
        static float LastFrom(Act a, float t) { float s = -9f; foreach (Act.Line l in a.webs) if (l.from <= t + 0.05f) s = l.from; return s; }

        /// On his feet again, right in front of you, and the string goes on.
        void Lands(Foe f, Flesh b)
        {
            f.act = null; f.lid = null; Drop(f); _shown = null; Vector3 m = b.Middle; f.pos = f.was = f.floorAt = new Vector3(m.x, f.actAt.y, m.z); f.home = f.actAt.y; f.yaw = Mathf.Atan2(f.actWay.x, f.actWay.z); f.vel = f.velWas = Vector3.zero; f.rise = 1f; f.rose = 0f; f.hot = f.go = false; f.calmed = false; b.tone = 1f; f.Turn(Mood.Reel); f.struck = 1.4f; f.cool = Mathf.Max(f.cool, 1.2f); Take(f); _string = WAITS; ask = 0f;
        }

        /// The one in a move that is still going to be yours, or waits for your fists.
        Foe _shown; const float ARM = 0.74f;          // how far from your eyes the bag hangs: a real arm gets there
        static bool Bagged(Foe f) => f.act != null && f.act.bag > 0f && f.actT >= f.act.bag - 1e-4f && f.bagged < Act.PUNCHES && f.bagT < (f.bagged == 0 ? 2.5f : 1.3f);
        public bool Hinted => Bag == null || Bag.bagged == 0 || Bag.bagT > 0.6f;          // once you are at it nothing hides his face
        public Foe Bag => _shown != null && _shown.act != null && Bagged(_shown) ? _shown : null;

        /// One of the ten. Any swing will do, as long as it is one.
        void Pummel(int i, Foe f, Vector3 at, float speed)
        {          // speed: now. _peak: at its fastest
            Vector3 d = Went(i, 0.2f); if (G.Len(d) < 0.05f || G.Dot(d, f.actWay) < -0.02f) return; Vector3 face = f.body.p[Flesh.HEAD], way = G.Norm(d); float reach = G.Dot(at - head, f.actWay); if (G.Dist(at, face) > 0.30f && Near(f, at - way * 0.12f, at, out _, out _) > FIST && !(reach > 0.55f || reach > 0.42f && speed < _peak[i] * 0.8f)) return;          // as far as your arm goes is far enough
            _used[i] = _began[i]; _rest[i] = 0.12f; _way[i] = way; _hitT[i] = 0f; f.bagged++; f.bagT = 0f; float k = Mathf.Clamp01((_peak[i] - 1.5f) / 4.5f); var right = new Vector3(-f.actWay.z, 0, f.actWay.x); float side = i == 0 ? 1f : -1f; f.swayV += new Vector2(1.2f + 1.4f * k, Mathf.Clamp(G.Dot(way, right) * 2f + side * 0.8f, -2f, 2f)); f.actSide = side; Count(k); _stop = Mathf.Max(_stop, 0.05f); _string = WAITS;
            Vector3 hit = G.Lerp(at, face, 0.6f); Tell(Hit.Punch, hit, 0.5f + 0.5f * k, f, i, way, Swing.Any); Tell(Hit.Along, hit, f.bagged / (float)Act.PUNCHES, f, i, way, Swing.Jab); if (f.bagged < Act.PUNCHES) return; Tell(Hit.Big, hit, 1f, f, i, way); slow = Mathf.Max(slow, 0.5f); trace?.Invoke("ten");
        }

        /// It is over, or you swung off in the middle of it: from here on he falls by himself.
        void Leave(Foe f)
        {
            Act a = f.act; f.act = null; f.lid = null; if (_shown == f) _shown = null; Drop(f); for (int k = 0; k < Flesh.N; k++) { f.body.v[k] = G.Limit(f.body.v[k], 11f); f.body.firm[k] = 0f; } Launch(f, f.body.Vel); f.velWas = f.vel; f.alone = !a.sweeps; f.body.tone = 0.3f; f.home = f.actAt.y; f.floorAt = new Vector3(f.pos.x, f.actAt.y, f.pos.z); if (a.air) { f.actBy.hover = 0f; f.actBy.vel = G.Up * -5f; _drop = true; }
        }

        void Does(Foe f, Act a, Act.Cue c, Flesh b)
        {
            Vector3 m = b.Middle; switch (c.what)
            {
                case Act.Does.Snap: Tell(Hit.Yank, b.At(Part.Body), 1f, f); break;
                case Act.Does.Bind: f.bound = 99f; Tell(Hit.Tie, m, 1f, f); break;
                case Act.Does.Strip:
                    if (!f.gear) break; Bare(f, f.actWay * -1f); f.lid = things[things.Count - 1]; f.lidT = f.actT; for (int i = 0; i < 2; i++) if (on[i] == f && lines[i].state == LineState.Attached) { on[i] = f.lid; part[i] = Part.Body; } break;
                case Act.Does.Bang: Tell(Hit.Big, m, c.size, f, 0, f.actWay); break;
                default: Tell(Hit.Big, new Vector3(m.x, f.actAt.y + 0.2f, m.z), c.size, f, -1, G.Up); Shake(f, m, 2.6f * c.size); break;
            }
        }
    }
}
