using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    public enum FoeKind { Runner, Gunner, Cutter, Shield, Spotter, Drone, Loader, Baton }
    /// Reel: knocked off balance. Out: finished, but never dead.
    public enum Mood { Stand, Fight, Wind, Strike, Rest, Reel, Air, Down, Out }
    public enum Part { Head, Body, Legs, Gear }
    public enum Move { Straight, Slash, Bash, Slam, Shoot, Charge, Toss }
    /// How a foe ended up.
    public enum Fate { None, Lying, Stuck, Hanging }

    /// What a kind of foe can do. Metres, seconds, m/s.
    public struct Trait
    {
        public float health, pace, near, far, wind, strike, rest, hurt, radius, tall; public bool shoots;
        static Trait T_(float health, float pace, float near, float far, float wind, float strike, float rest, float hurt, float radius, float tall, bool shoots = false) =>
            new Trait { health = health, pace = pace, near = near, far = far, wind = wind, strike = strike, rest = rest, hurt = hurt, radius = radius, tall = tall, shoots = shoots };
        /// near..far: how close they like to be when it is their turn. wind: the warning you get.
        public static readonly Trait[] All = {
            T_(60, 4.2f, 0.95f, 1.30f, 0.90f, 0.24f, 1.3f, 18, 0.32f, 1.80f),                 // Runner
            T_(45, 3.2f, 7f, 15f, 0.95f, 0.10f, 1.9f, 20, 0.32f, 1.80f, true),               // Gunner
            T_(55, 4.8f, 0.95f, 1.25f, 0.85f, 0.30f, 1.2f, 24, 0.32f, 1.80f),                 // Cutter
            T_(80, 2.7f, 1.10f, 1.60f, 0.95f, 0.34f, 1.6f, 16, 0.38f, 1.86f),                 // Shield
            T_(35, 2.0f, 18f, 110f, 1.90f, 0.10f, 2.6f, 40, 0.32f, 1.80f, true),             // Spotter
            T_(20, 13f, 4.5f, 10f, 0.95f, 0.10f, 2.2f, 10, 0.34f, 0.40f, true),              // Drone
            T_(640, 2.3f, 1.50f, 2.10f, 1.05f, 0.40f, 1.7f, 34, 0.58f, 2.45f),                // Loader
            T_(60, 4.0f, 1.00f, 1.40f, 0.78f, 0.20f, 1.2f, 20, 0.32f, 1.80f),                 // Baton
        };
    }

    /// Something that can be webbed and thrown about: a person, a crate, a pistol.
    public class Body
    {
        public Vector3 pos, vel, was;             // feet of a person, middle of a thing
        public float radius = 0.3f, tall = 0.6f;
        public bool heavy, ground, gone;          // heavy: one arm is not enough
        public float spin;                        // how far it has tumbled, for drawing
        public virtual Vector3 Middle => pos;
        public virtual Vector3 At(Part p) => pos;
    }

    /// Crates and bins to swing, and the gear you take off people.
    public class Thing : Body { public const int BRICK = 2, BOTTLE = 3; public int look; public bool hot, caught, mine; public Basis turn; public float age; internal Foe mark; internal bool spent; public Foe held, from; public bool Small => look == BRICK || look == BOTTLE; }      // hot: flying because of you. held: in whose hand it is; from: who threw it at you; caught: you took it out of the air; mine: in your hand, held like turn

    public class Foe : Body
    {
        public readonly Flesh body; public readonly Stance stance; public float rise = 1f; internal Vector3 velWas; internal int by = -1; internal float settle, slammed, grabbed, poise = 1f, struck; internal int air; internal bool hot, smash, still, cheer; internal float gut; public float juggle;      // the body you see and hit; rise: 0 just getting up
        public float detour, round = 1f;                      // walking round something: how much longer, and which way
        public readonly FoeKind kind; public readonly Trait can; public readonly int id;
        public Mood mood = Mood.Stand; public Fate fate; public float t;                   // seconds in this mood
        public float health, yaw, walked, lean;
        public bool gear = true, beaten;                                                  // still holds what it came with
        public int shots; public float bound, freed;                                      // web bullets on them; full of it: seconds they still stand there stuck; just burst out of it
        internal int caked; internal float dry; public readonly List<Glob> globs = new List<Glob>();          // since the last one; where they sit
        public int Need => Flies ? 1 : heavy ? 10 : 5;                                    // how many it takes
        public float Web => bound > 0f ? 1f : shots / (float)Need;
        public bool tripped;                                                              // off his legs with your webs: he gets up dizzy
        public float open;                                                                // after a clean dodge: hits count double
        public Move move; public int side;                                                // this attack: how, and with which arm
        public Vector3 aim, fist, fistWas, from; public bool locked, landed;               // where it goes, where the fist is
        public Vector3 floorAt, hangFrom; public float home;                               // height they fight at
        internal Vector3 off, offV;                                                        // the fist from the feet, and how it moves
        public float stun, dazed, high; public Opening opening; internal float opened; internal int sides; internal Opening showed; public React react; internal int form, jolts, joltBy; internal float joltT, jolt; internal float ready, quiet, says = -1f, nerves, spookT = -9f; internal int said, spook; internal Vector3 spookBy; internal readonly Vector3[] calm = new Vector3[3]; internal bool calmed; internal readonly int[] did = new int[14]; internal float didT = -99f; internal Thing load; internal bool unseen; public bool parry; internal float parryAt;          // high: his shield is over his head. did, didT: how often he has had each kind of hit, and when last. load: what he is about to throw. stun: web in the face: seconds; they come from the side and can be turned round now
        internal float stride, cool, seen, kicked, stuck; internal bool go; internal Vector3 slot, way, hop; internal int hitBy, chain; internal float late, quick = 1f, rush, slip, pinned, wary; public float jam; internal Vector3 stood;          // way: where he runs. chain: blows still to come. late, quick: this blow held back, or shorter. wary: covers his eyes; jam: his gun does nothing; stood: where your head was when his blade came up

        /// act: the big move he is in, how far, which way round, how wide, from where and which way. comes: on his way to you at the end of a web, seconds.
        public Act act; internal int backs, bagged; internal float rose, bagT, arm, lidT; internal int stage; internal Thing lid;          // stage: how often the big one has had it. lid: his helmet, on its way back to him
        internal Vector2 sway, swayV; internal bool tied, alone;          // tied: wrapped up in the middle of a string, and the marks go on. alone: where he lands is his own business, he takes nobody with him
        internal float comes, actT, actSide, actK, actY; internal Vector3 actAt, actWay; internal Vector3[] actFrom; internal Swinger actBy;

        /// real: what hits you is his hand and what is in it, not a path. stick: where that points; wring: how it turns. trying: this blow can still land.
        public bool real; public Vector3 stick; internal Vector3 wring, point, handWas, tipWas; internal bool trying;

        public Foe(FoeKind k, int n, Vector3 at, float turn, float tough = 0f)
        {
            kind = k; can = Trait.All[(int)k]; if (tough > 0f) can.health = tough; id = n; pos = was = floorAt = at; yaw = turn; health = can.health; radius = can.radius; tall = can.tall; heavy = k == FoeKind.Loader; home = at.y;
            gear = k != FoeKind.Runner && k != FoeKind.Drone; fist = fistWas = pos + G.Up;
            if (!Flies) { body = new Flesh { scale = Scale }; stance = new Stance(); stance.Aim(this, 0f, body.goal); body.Place(); }
            fist = fistWas = At(Part.Gear); off = fist - pos;
        }

        public bool Flies => kind == FoeKind.Drone;
        public bool Up => mood != Mood.Air && mood != Mood.Down && mood != Mood.Out;
        public bool Attacking => mood == Mood.Wind || mood == Mood.Strike;
        public bool Free => bound <= 0f && freed <= 0f;
        public float Scale => Flies ? 1f : tall / 1.8f;
        public Vector3 Ahead => new Vector3(-Mathf.Sin(yaw), 0, -Mathf.Cos(yaw));
        public Vector3 Side => new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw));
        public override Vector3 Middle => Flies ? pos : Up ? pos + G.Up * (0.95f * Scale) : body.Middle;
        public Vector3 Shoulder(int s) => pos + (G.Up * 1.42f + Side * (s == 0 ? -0.2f : 0.2f)) * Scale;

        /// Where a web or a fist finds this part.
        public override Vector3 At(Part p)
        {
            if (Flies) return pos;
            if (!Up) return body.At(p); if (p == Part.Gear && real && gear) return body.p[Flesh.FIST + (kind == FoeKind.Shield ? 0 : 1)] + (kind == FoeKind.Shield ? Ahead * 0.06f : stick * 0.12f); return Held(p);
        }
        internal Vector3 Held(Part p)
        {
            float s = Scale;
            switch (p)
            {
                case Part.Head: return pos + G.Up * (1.64f * s) + Ahead * 0.04f;
                case Part.Legs: return pos + G.Up * (0.45f * s);
                case Part.Gear: return kind == FoeKind.Shield ? pos + G.Up * (1.1f + 0.95f * high) + Ahead * (0.42f - 0.30f * high) : mood == Mood.Wind || mood == Mood.Strike ? fist : pos + (G.Up * 1.15f + Side * 0.24f + Ahead * 0.30f) * s;
                default: return pos + G.Up * (1.2f * s);
            }
        }

        public void Turn(Mood m) { mood = m; t = 0f; }
    }

    /// A bit of web on a body: on which joint, and where from there, as they stand.
    public struct Glob { public int joint; public Vector3 off; public float size; }
    /// A web bullet on its way to a joint of somebody.
    public struct Pellet { public Vector3 pos, was, vel; public Foe foe; public int joint, hand; public float age; public bool hard; }
    /// A bullet, a dart.
    public struct Bolt { public Vector3 pos, vel; public float hurt, age; public Foe foe; public bool near, past; }          // near: it came close. past: and missed
    /// A ring running out over the ground. Jump.
    public struct Shock { public Vector3 at; public float r; public bool hit; public Foe foe; }

    public enum Hit { Warn, Swing, Shot, Hurt, Dodge, Punch, Clang, Kick, Web, Tie, Yank, Slam, Stuck, Out, Cut, Caught, Slow, Dash, Shock, Grab, Strike, Launch, Finish, Throw, Shoot, Splat, Burst, Lunge, Smash, Ground, Mark, Crit, Counter, Quake, Stun, Drive, Beat, Empty, Pin, Behind, Touch, Zap, Sweep, Vault, Charged, Takedown, Spark, Drawn, Used, Jam, Blast, Aimed, Mix, Spring, Stumble, Cool, Hurl, Return, Live, Freed, Snag, Trip, Clap, Crash, Along, Ending, Big, Off, Next, Flow, Repay, Timed }
    public struct Blow { public Hit type; public Vector3 at, way; public float power; public int hand; public Foe foe; public Swing how; }
}
