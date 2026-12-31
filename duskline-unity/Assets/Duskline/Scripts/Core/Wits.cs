using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// What makes them hard: they come from the sides, hold a punch back, jump out of the way of webs and tear each other loose, and the big one runs you down.
    /// And what it costs you: so many shots of web, a wall to stick them to, and eighty kilos on the end of your arm.
    public partial class Fight
    {
        public const int WEBS = 12; const float RUSH = 10.5f;
        public bool wits, pins = true; public float webs = WEBS; float _spent;          // wits: a real fight, not a lesson. pins: one shot more and they stick to the wall
        public readonly List<(Vector3 at, Vector3 n)> splats = new List<(Vector3, Vector3)>();
        readonly Vector3[] _load = new Vector3[2], _loadV = new Vector3[2];

        // --- shots of web -----------------------------------------------------------------------------------------------------

        /// One press, one shot. They fill up by themselves, faster when you fight well.
        bool Spend(int i, Vector3 at)
        {
            if (webs < 1f) { Tell(Hit.Empty, at, 1f, null, i); return false; }
            webs -= 1f; _spent = 0f; return true;
        }
        void Refill(float dt) { _spent += dt; if (_spent > 1.2f) webs = Mathf.Min(WEBS, webs + 1.1f * dt); }
        void Earn(int n) { webs = Mathf.Min(WEBS, webs + n); }

        /// A shot that is for nobody, or that somebody got out of the way of. It sticks to whatever it meets. True when it is done.
        bool Stray(ref Pellet b, float dt)
        {
            b.age += dt; b.was = b.pos; float l = G.Len(b.vel) * dt; if (l < 1e-5f) return false; Vector3 d = b.vel * (dt / l);
            bool wall = world.Raycast(b.pos, d, l + 0.03f); if (wall) l = world.hitT; Vector3 n = world.hitN, to = b.pos + d * l;
            foreach (Foe f in foes) if (f.mood != Mood.Out && f.slip <= 2.2f) { G.Closest(b.pos, to, f.Up ? f.pos + G.Up * 0.2f : f.Middle, f.Up ? f.pos + G.Up * (f.tall - 0.1f) : f.Middle, out Vector3 p, out Vector3 q); if (G.Dist(p, q) < f.radius * 0.8f) { Glue(f, b.joint, d, b.hand); return true; } }
            foreach (Thing t in things) if (G.Dist(t.pos, G.OnSegment(t.pos, b.pos, to)) < t.radius) { if (!t.heavy) { t.vel += d * 4f + G.Up; t.ground = false; } Tell(Hit.Splat, to, 0.4f, null, b.hand, d); return true; }
            b.pos = to; if (wall) { Mess(to, n); Tell(Hit.Splat, to, 0.4f, null, b.hand, d); }
            return wall || b.age > 1.2f;
        }
        void Mess(Vector3 at, Vector3 n) { if (splats.Count >= 24) splats.RemoveAt(0); splats.Add((at, n)); }

        /// Seen it coming, from far enough away: a quick step to the side.
        bool Slips(Foe f, Vector3 from)
        {
            if (!wits || f.kind != FoeKind.Runner && f.kind != FoeKind.Cutter || f.mood != Mood.Fight || f.shots > 0 || f.bound > 0f || f.stun > 0f || f.slip > 0f || f.still || G.Dist(f.pos, from) < 4.5f || _r.Next() > 0.35f) return false;
            Vector3 d = f.pos - from; d.y = 0f; d = G.Norm(d); f.hop = new Vector3(-d.z, 0, d.x) * (_r.Next() < 0.5 ? -4.8f : 4.8f); f.slip = 2.5f; return true;
        }

        /// Webbed up, and a wall somewhere behind them: one more and that is where they stay.
        bool Pin(Foe f, Vector3 way)
        {
            if (!pins || f.heavy || f.Flies || f.mood == Mood.Out || Lone(f)) return false; Vector3 d = new Vector3(way.x, 0, way.z), m = f.body.Middle; if (G.Len(d) < 0.1f) d = f.Ahead * -1f; d = G.Norm(d);
            bool Wall(Vector3 e, float l) => world.Raycast(m, e, l) && Mathf.Abs(world.hitN.y) < 0.3f;
            if (!Wall(d, 6f))
            {
                float best = 2.6f; Vector3 to = Vector3.zero; for (int k = -3; k <= 3; k++) { Vector3 e = new Basis(G.Up, k * 0.45f) * d; if (Wall(e, best)) { best = world.hitT; to = e; } }
                if (to == Vector3.zero) return false; d = to;
            }
            f.bound = 0f; f.shots = f.Need; f.juggle = 0f; f.pinned = 0.9f; Launch(f, d * 13f + G.Up * 2f); Tell(Hit.Pin, m, 1f, f, -1, d); return true;
        }

        // --- weight ----------------------------------------------------------------------------------------------------------

        /// Eighty kilos on the end of your arm. They follow, but it takes them a moment, and they never hang still.
        Vector3 Heave(int i, Foe f, Vector3 at)
        {
            bool two = grip[0] == f && grip[1] == f, off = !f.Up; Vector3 to = at;
            if (off && !two) to.y -= 0.07f;
            if (off && !f.beaten && f.bound <= 0f && f.stun <= 0f) { float a = _heldFor[i] * 13f + i * 2f; to += new Vector3(Mathf.Sin(a), 0.7f * Mathf.Sin(a * 1.37f), Mathf.Cos(a * 0.83f)) * (two ? 0.020f : 0.034f); }
            _load[i] = G.Settle(_load[i] + _drift, ref _loadV[i], to, f.Up ? 30f : two ? 19f : 12f, _step); return _load[i] = at + G.Limit(_load[i] - at, 0.30f);
        }

        /// Held, and not having it: their hands go for your wrist and they throw their weight about.
        void Wriggle(Foe f, Flesh b)
        {
            int i = grip[0] == f ? 0 : 1; Vector3 sway = f.Side * (Mathf.Sin(_heldFor[i] * 9f) * 0.06f) - f.Ahead * 0.05f; for (int k = 0; k <= Flesh.HEAD; k++) b.goal[k] += sway;
            for (int s = 0; s < 2; s++) if (b.held[0] != Flesh.FIST + s && b.held[1] != Flesh.FIST + s) b.goal[Flesh.FIST + s] = G.Lerp(b.goal[Flesh.FIST + s], b.hand[i] + f.Side * (s == 0 ? -0.05f : 0.05f), 0.85f);
        }

        // --- the big one -----------------------------------------------------------------------------------------------------

        /// 0 calm, 1 angry, 2 furious: the less he has left the less he waits.
        int Rage(Foe f) => !wits || !f.heavy || f.health > f.can.health * 0.65f ? 0 : f.health > f.can.health * 0.33f ? 1 : 2;

        bool Charges(Foe f, float far) => wits && f.heavy && f.rush <= 0f && far > 3.4f && far < 14f && Mathf.Abs(f.pos.y - _posWas.y) < 0.6f && Sees(f, chest);

        /// Head down and straight at where you were. Step aside, and what stops him is the wall.
        void Rush(Foe f, float dt)
        {
            float by = RUSH * G.Smooth(0f, 0.25f, f.t) * dt; Vector3 old = f.pos; Walk(f, f.way * by); f.yaw = Mathf.Atan2(-f.way.x, -f.way.z); Carry(f, f.pos + G.Up * 1.1f + f.Ahead * 0.55f, 14f, dt);
            Vector3 d = head - G.OnSegment(new Vector3(head.x, f.pos.y, head.z), old, f.pos); d.y = 0f;
            if (!f.landed && G.Len(d) < f.radius + 0.30f && _posWas.y - f.pos.y < 1.6f && _posWas.y - f.pos.y > -1f) { f.landed = true; Hurt(f, 42f, chest); f.rush = 4f; f.Turn(Mood.Rest); return; }
            foreach (Foe e in foes) if (e != f && e.Up && !e.Flies && e.kicked <= 0f && G.Dist(e.pos, f.pos) < f.radius + e.radius + 0.15f) { e.kicked = 0.8f; Tell(Hit.Kick, e.Middle, 1f, e, -1, f.way); Harm(e, 34f, f.way * 8f + G.Up * 3f); }
            float past = G.Dot(new Vector3(f.pos.x - head.x, 0, f.pos.z - head.z), f.way); bool stop = f.t > 0.2f && dt > 0f && G.Dot(f.pos - old, f.way) < by * 0.35f;
            if (!stop && past < 2.6f && f.t < 2.2f) return;
            f.rush = Rage(f) == 2 ? 3f : 5.5f; f.vel = Vector3.zero; if (!f.landed) { f.open = stop ? 3.4f : 1.8f; Tell(Hit.Dodge, f.Middle, 1f, f); }
            if (!stop) { f.Turn(Mood.Rest); return; }
            Tell(Hit.Slam, f.pos + G.Up * 1.2f + f.way * f.radius, 1f, f); f.health -= 30f; if (f.health < 1f) f.health = 1f; f.from = f.way * -1f; f.Turn(Mood.Reel); f.t = -2.4f; f.cool = 1f;          // flat into it: on one knee, seeing stars
        }

        /// Not one swing but two, or three. Only after the last of them is he open.
        bool Again(Foe f)
        {
            if (f.chain <= 0 || lost || G.Flat(f.pos - head) > (f.heavy ? 3.4f : 2f) || !f.Free) return false;
            f.chain--; f.move = !f.heavy ? f.move : f.move == Move.Slash && _r.Next() < 0.55 ? Move.Slash : f.move == Move.Slash ? Move.Slam : Move.Slash; f.side = pure && f.move == Move.Straight && (Blade(f) || Baton(f)) ? 1 : 1 - f.side; f.landed = f.locked = false; f.late = 0f; f.quick = f.heavy ? 0.66f : 0.85f; f.aim = Target(f); f.Turn(Mood.Wind); Tell(Hit.Warn, f.At(Part.Gear), 1f, f); return true;
        }

        /// How this one goes: how long they hold it back, and whether there is another one behind it.
        void Plan(Foe f, float far)
        {
            f.quick = 1f; f.late = 0f; f.chain = 0; if (!wits) return;
            if (f.heavy) { int rage = Rage(f); f.quick = 1f - 0.10f * rage; if (Charges(f, far)) { f.move = Move.Charge; return; } f.chain = _r.Next() < 0.35 + 0.3 * rage ? 1 + (rage == 2 && _r.Next() < 0.5 ? 1 : 0) : 0; return; }
            if (Shoots(f)) return;
            if (_r.Next() < 0.35) f.late = 0.15f + 0.30f * (float)_r.Next(); if (f.kind == FoeKind.Cutter && f.gear && _r.Next() < 0.4) f.chain = 1;
            if ((f.kind == FoeKind.Runner || f.kind == FoeKind.Baton) && level > 0 && _r.Next() < (level == 2 ? 0.45 : 0.28)) f.chain = 1;          // a one-two
        }
    }
}
