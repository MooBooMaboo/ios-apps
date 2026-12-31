using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// What you carry on you: a ball of hard web on your chest, a smoke pellet on your left forearm, a web mine on your right hip, and on your left hip something no gun likes.
    public enum Tool { None = -1, Ball, Smoke, Mine, Jammer }

    /// Everybody needs something else from you. A shield or a big one: an open hand across their face. A live baton: get behind it. A blade: get out of its way.
    /// And what you get for a good fight: a finisher after nine in a row, charged fists for a full bar.
    public partial class Fight
    {
        public const int CHARGE = 9, SPARKS = 6;              // hits in a row for a finisher; how many hits charged fists last
        public bool charged, kit, fists; public int spark, level = 1; public float jolted;          // kit: you have your things on you; fists: you know that a full bar charges them; level: 0 easy, 1 normal, 2 hard; jolted: seconds since a baton got you, for showing
        int _paid; float _auto, _zapped, _zest = 1f; Vector3 _own, _shove;                  // _auto: the world holds its breath for you; _own: your head, seen from your feet
        readonly float[] _open = new float[2], _swept = { -9f, -9f }; readonly bool[] _clench = new bool[2];

        public static bool Blade(Foe f) => f.kind == FoeKind.Cutter && f.gear;
        public static bool Baton(Foe f) => f.kind == FoeKind.Baton && f.gear;

        /// What sticks out of their fist: nobody steps up to your nose with one of those in hand.
        float Steel(Foe f) => (Blade(f) ? 0.80f : Baton(f) ? 0.70f : 0f) - (Real(f) && (Blade(f) || Baton(f)) ? 0.10f : 0f);

        /// From there your fists do nothing to them: a shield in the way, or a live baton.
        public bool Guarded(Foe f, Vector3 from)
        {
            if (f == null || spark > 0 || !f.Up || f.open > 0f || f.bound > 0f || f.stun > 0f || !(f.kind == FoeKind.Shield && f.gear || Baton(f) && !pure)) return false;
            if (f.high > 0.5f) return from.y > f.pos.y + 1.75f * f.Scale;          // over his head: nothing from above, everything from below
            Vector3 to = from - f.pos; to.y = 0f; return G.Dot(f.Ahead, G.Norm(to)) > 0.25f;
        }
        /// Once you are through it stays that way for as long as you keep hitting.
        float Keep(Foe f) => f.kind == FoeKind.Shield || f.kind == FoeKind.Baton ? 1.8f : f.heavy ? 1.1f : 0.6f;

        /// Your fist on all that. True when it goes no further.
        bool Bounce(int i, Foe f, Vector3 at, Vector3 way, float k)
        {
            if (!Guarded(f, at)) return false; Vector3 to = f.pos - head; to.y = 0f; if (k < 0.15f || G.Dot(way, G.Norm(to)) < 0.35f) return true;          // only touching it, or an open hand on its way across
            if (Baton(f))
            {
                if (_clock < _zapped) return true; _zapped = _clock + 0.6f; combo = 0; focus = Mathf.Max(1f, focus - 5f); _calm = 2f; jolted = 0.4f; if (mark == f) Take(null); Tell(Hit.Zap, f.At(Part.Gear), 1f, f, i, way); return true;
            }
            Tell(Hit.Clang, at, 0.4f + 0.5f * k, f, i); if (!f.heavy && k > 0.75f && f.mood == Mood.Fight) { f.vel = way * 2f; f.Turn(Mood.Reel); } return true;
        }

        /// An open hand across them, no fist: a sheet of web in their eyes, and the guard is down.
        void Sweeps(Swinger p, Controls c)
        {
            if (up != null || lost) return; var side = new Vector3(-_look.z, 0, _look.x);
            for (int i = 0; i < 2; i++)
            {
                if (_open[i] < 0.15f || grip[i] != null || p.grabbing[i] || _peak[i] < 2.2f || _swept[i] == _began[i] || G.Dot(c.hands[i].pos - c.head, _look) < 0.15f) continue;
                Vector3 d = Went(i, 0.3f); float s = Mathf.Abs(G.Dot(d, side)); if (s < 0.34f || s < 0.8f * G.Len(d)) continue;
                if (Sweep(i, G.Norm(d))) _swept[i] = _began[i];
            }
        }
        public bool Sweep(int i, Vector3 way)
        {
            bool any = false;
            foreach (Foe f in foes)
            {
                if (Baton(f) || !(Guarded(f, head) || f.heavy && wits && f.Up && f.open <= 0f && f.stun <= 0f && !f.Attacking && f.wary <= 0f)) continue; Vector3 to = f.pos - head; to.y = 0f; if (G.Len(to) > 2.4f || G.Dot(G.Norm(to), _look) < 0.5f) continue;
                Blind(f, i, way); if (f.heavy) f.wary = 9f; any = true; Tell(Hit.Sweep, f.At(Part.Head), 1f, f, i, way);          // the big one covers up for a while after that
            }
            return any;
        }

        // --- past them ----------------------------------------------------------------------------------------------------------

        Foe _past; Vector3 _pastFrom; float _pastT, _pastWay, _lax; bool _pushed; const float PAST = 0.42f;
        Vector3 Past(Foe f, float k) { float l = G.Len(_pastFrom); return f.pos + new Basis(G.Up, _pastWay * Mathf.PI * G.Smooth(0f, 1f, k)) * (_pastFrom / l) * Mathf.Lerp(l, f.radius + 0.62f, Mathf.Clamp01(k * 2f)); }

        /// Push the stick at a baton or a shield when you stand in front of it: round them in one go, and there is their back.
        void Slip(float dt, Swinger p, Controls c)
        {
            Foe f = _past; if (f != null)
            {
                _pastT += dt / PAST; if (!foes.Contains(f) || !f.Up || lost) { _past = null; p.dash = 0f; return; }
                if (_pastT < 1f) { Vector3 q = Past(f, Mathf.Min(1f, _pastT + 0.18f)); p.dashTo = new Vector3(q.x - c.head.x, p.dashTo.y, q.z - c.head.z); p.dash = Mathf.Max(p.dash, 0.1f); f.t = Mathf.Min(f.t, -1f); return; }
                _past = null; p.dash = 0f; p.vel *= 0.1f; turn = f; f.open = 2.4f; f.t = -1.1f; f.cool = Mathf.Max(f.cool, 1.5f); _gap = Mathf.Max(_gap, 0.8f); Tell(Hit.Vault, f.Middle, 1f, f); return;
            }
            float push = G.Len(c.move); if (push < 0.35f) { _lax = 0f; _pushed = false; return; } _lax += dt;
            if (push < 0.75f || _lax > 0.2f || _pushed || !p.grounded || p.dash > 0f || p.Holding || up != null || lost || grip[0] != null || grip[1] != null) return;
            float near2 = 2.0f; foreach (Foe e in foes) { if (e.heavy || !Guarded(e, head)) continue; Vector3 d = e.pos - head; d.y = 0f; float l = G.Len(d); if (l < near2 && G.Dot(d / Mathf.Max(l, 0.01f), c.move / push) > 0.8f) { near2 = l; f = e; } }
            if (f != null && Round(f, p, c)) _pushed = true;
        }
        /// The side with room for you.
        bool Round(Foe f, Swinger p, Controls c)
        {
            _pastFrom = head - f.pos; _pastFrom.y = 0f; int first = _r.Next() < 0.5 ? -1 : 1;
            for (int k = 0; k < 2; k++)
            {
                _pastWay = k == 0 ? first : -first; bool free = true; Vector3 a = Past(f, 0f);
                for (int q = 1; q <= 6 && free; q++) { Vector3 b = Past(f, q / 6f), d = b - a; float l = G.Len(d); foreach (float h in new[] { 0.5f, 1.4f }) free &= !world.Raycast(a + G.Up * h, d / l, l + 0.25f); free &= Mathf.Abs(world.FloorBelow(b + G.Up * 0.6f) - f.pos.y) < 0.4f; a = b; }
                if (!free) continue; _past = f; _pastT = 0f; Take(null); f.vel = Vector3.zero; f.Turn(Mood.Reel); f.t = -1f; p.Dash(new Vector3(p.pos.x, p.pos.y + 0.03f, p.pos.z), 0.3f, 12f); return true;
            }
            return false;
        }

        // --- nine in a row ------------------------------------------------------------------------------------------------------

        void Charge()
        {
            if (combo < _paid) _paid = 0; if (charged || combo - _paid < CHARGE) return;
            charged = true; _auto = Mathf.Max(_auto, 0.6f); Tell(Hit.Charged, chest, 1f);
        }

        /// Both hands down, or both flung wide: whoever is in front of you is done.
        void Takedown(Swinger p, Controls c)
        {
            if (!charged || grip[0] != null || grip[1] != null || p.grabbing[0] || p.grabbing[1] || _peak[0] < 2.4f || _peak[1] < 2.4f) return;
            Vector3 a = Went(0, 0.25f), b = Went(1, 0.25f); var side = new Vector3(-_look.z, 0, _look.x);
            if (a.y < -0.24f && b.y < -0.24f || G.Dot(a, side) < -0.24f && G.Dot(b, side) > 0.24f) Takedown(p, c.head);
        }
        public bool Takedown(Swinger p, Vector3 own)
        {
            Foe f = mark != null && mark.Up ? mark : locked; if (!charged || f == null || !f.Up || f.Flies || !near && f != mark || up != null || p.dash > 0f || p.Holding || lost) return false;
            Vector3 to = f.pos - head; to.y = 0f; float far = G.Len(to), stop = f.radius + 0.5f; if (far > 4.5f) return false; to = G.Norm(to);
            if (far > stop + 0.35f) { Vector3 at = f.pos - to * stop; p.Dash(new Vector3(at.x - own.x, p.pos.y + 0.03f, at.z - own.z), 0.45f, 12f); }
            charged = false; _paid = combo + 1; _leap = null; f.stun = 0f; _big = true; Swing[] ways = { Swing.Over, Swing.Both, Swing.Left, Swing.Right }; Swing how = ways[(int)(_r.Next() * 4) % 4]; if (how == lastEnd) how = how == Swing.Over ? Swing.Both : Swing.Over;
            Tell(Hit.Takedown, f.Middle, 1f, f, 1, to); End(f, how, 1, f.At(Part.Body), to, p); _big = false; turn = f; slow = Mathf.Max(slow, 1.2f); return true;
        }
        bool _big;

        // --- charged fists ------------------------------------------------------------------------------------------------------

        /// The bar full and your fists knocked together: for a few hits nothing stops them.
        void Clash(Controls c)
        {
            if (!tempo.Full || tempo.on || spark > 0 || Two || grip[0] != null || grip[1] != null || up != null || !On) return;
            Vector3 a = c.hands[0].pos, b = c.hands[1].pos, m = (a + b) * 0.5f - c.head, d = b - a, side = new Vector3(-_look.z, 0, _look.x), l = Went(0, 0.15f), r = Went(1, 0.15f); if (G.Len(d) > 0.20f || m.y < -0.85f || G.Dot(m, _look) < 0.08f) return;
            // From both sides, at each other. Two fists that pass on their way out and back are only a quick one-two.
            float x = G.Dot(l, side), y = G.Dot(r, side); if (Mathf.Abs(G.Dot(d, side)) < 0.6f * G.Len(d) || x < 0.14f || y > -0.14f || x < 0.75f * G.Len(l) || -y < 0.75f * G.Len(r)) return;
            Ignite();
        }
        public void Ignite() { if (!tempo.Full) return; tempo.left = 0f; spark = SPARKS; Tell(Hit.Spark, (_fist[0] + _fist[1]) * 0.5f, 1f); }

        /// One of those hits: it jumps over to whoever stands nearest.
        void Arcs(int i, Foe f, Vector3 at)
        {
            _zest = spark > 0 ? 1.7f : 1f; if (spark <= 0) return; spark--; Foe to = null; float least = 3.4f;
            foreach (Foe e in foes) { if (e == f || !e.Up) continue; float l = G.Dist(e.Middle, at); if (l < least) { least = l; to = e; } }
            Tell(Hit.Spark, at, 0.5f, f, i, to != null ? to.Middle - at : Vector3.zero); if (to == null) return; to.health = Mathf.Max(1f, to.health - 8f); to.cool = Mathf.Max(to.cool, 1f); if (!to.heavy && !to.Flies) { to.vel = Vector3.zero; to.Turn(Mood.Reel); to.body.Hit(to.Middle, G.Norm(to.Middle - at) * 4f, 0.5f); }
        }

        // --- what you carry -----------------------------------------------------------------------------------------------------

        public readonly Tool[] held = { Tool.None, Tool.None }, touch = { Tool.None, Tool.None }; public readonly float[] wait = new float[4]; readonly float[] _rests = new float[2];          // touch: a hand rests on it; wait: seconds until there is another one
        public static readonly float[] Every = { 7f, 22f, 25f, 20f };
        public struct Mine { public Vector3 pos, vel; public float t; public bool stuck; } public readonly List<Mine> mines = new List<Mine>();

        /// Where on you it sits.
        public Vector3 Anchor(Tool k)
        {
            var side = new Vector3(-_front.z, 0, _front.x); float tall = Mathf.Max(0.9f, head.y - _posWas.y);
            if (k == Tool.Ball) return head - G.Up * 0.45f + _front * 0.04f;          // against your chest, not where you hold your guard
            if (k == Tool.Smoke) { Vector3 elbow = head - G.Up * 0.52f - side * 0.34f + _front * 0.10f; return _fist[0] + G.Norm(elbow - _fist[0]) * 0.16f; }          // on the arm, about where a watch strap ends
            return new Vector3(head.x, _posWas.y + tall * 0.56f, head.z) + side * (k == Tool.Mine ? 0.25f : -0.25f);
        }

        /// A hand that rests on one of them, and closes: it comes along. Open it again, and there it goes. True while that hand is busy with it.
        bool Carrying(int i, HandInput h, Vector3 at, Swinger p)
        {
            if (held[i] != Tool.None) { if (h.reel) { h.reel = false; return true; } Tool k = held[i]; held[i] = Tool.None; _grips[i] = false; Use(k, i, at, G.Len(h.vel) > 1.6f ? G.Norm(h.vel) : _dir[i]); return true; }
            Tool on = Tool.None; if (kit && !lost && grip[i] == null && !_mine[i] && !p.grabbing[i] && p.lines[i].state == LineState.Idle && G.Len(h.vel) < 0.9f) for (int k = 0; k < 4; k++) if (!(i == 0 && k == (int)Tool.Smoke) && G.Dist(at, Anchor((Tool)k)) < (k == (int)Tool.Ball ? 0.12f : 0.15f)) on = (Tool)k;
            _rests[i] = on == Tool.None ? 0f : _rests[i] + _step; touch[i] = _rests[i] > 0.10f ? on : Tool.None;
            if (touch[i] == Tool.None || !h.reel || _grips[i]) return false; _grips[i] = true; h.reel = false;
            if (wait[(int)on] > 0f) { Tell(Hit.Empty, at, 0f, null, i); return true; }
            held[i] = on; _auto = Mathf.Max(_auto, 0.9f); Tell(Hit.Drawn, at, 1f, null, i); return true;
        }

        public bool Use(Tool k, int i, Vector3 at, Vector3 way)
        {
            if (wait[(int)k] > 0f) return false; wait[(int)k] = Every[(int)k]; Tell(Hit.Used, at, (int)k, null, i, way);
            switch (k)
            {
                case Tool.Ball:
                    Foe to = null; float best = 0.75f; foreach (Foe f in foes) { if (f.mood == Mood.Out || !f.Up || G.Dist(f.Middle, at) > RANGE) continue; float s = G.Dot(G.Norm(f.Middle - at), way) + (f == locked ? 0.08f : 0f) + (f.Attacking ? 0.10f : 0f); if (s > best) { best = s; to = f; } } to = to ?? locked;
                    pellets.Add(new Pellet { pos = at, was = at, foe = to, vel = way * 30f, joint = to == null || to.Flies ? 0 : Flesh.HEAD, hand = i, hard = true }); break;
                case Tool.Smoke:
                    foreach (Foe f in foes) { if (f.mood == Mood.Out || G.Dist(f.Middle, at) > 5f) continue; f.cool = Mathf.Max(f.cool, 3.5f); if (f.Attacking) f.Turn(Mood.Fight); if (f.Up && !f.Flies) { f.stun = f.heavy ? 1f : 2.6f; f.open = Mathf.Max(f.open, f.stun); f.vel = Vector3.zero; f.Turn(Mood.Fight); } }
                    _gap = Mathf.Max(_gap, 2.5f); threat = null; break;
                case Tool.Mine: mines.Add(new Mine { pos = at, vel = way * 11f + G.Up * 2.5f }); break;
                case Tool.Jammer:
                    foreach (Foe f in foes) { if (!f.Up || !Shoots(f) || G.Dist(f.Middle, at) > 60f) continue; f.jam = 8f; f.cool = Mathf.Max(f.cool, 8f); if (f.Attacking) f.Turn(Mood.Fight); Tell(Hit.Jam, f.Flies ? f.pos : f.At(Part.Gear), 1f, f, i); } break;
            }
            return true;
        }

        /// The ball of web, and it is a hard one: whoever comes at you stops, and your combo gets a moment longer.
        void Smite(Foe f, int hand, Vector3 way)
        {
            if (Guarded(f, head) && f.kind == FoeKind.Shield) { Tell(Hit.Clang, f.At(Part.Gear), 0.8f, f, hand); return; }
            _comboT = Mathf.Max(_comboT, 6f); Count(0.6f); if (f.Flies) { Glue(f, 0, way, hand); return; }
            if (f.heavy) { bool rush = f.move == Move.Charge && f.Attacking; f.stun = 0f; f.open = Mathf.Max(f.open, rush ? 2.4f : 1f); if (rush || !f.Attacking) { f.vel = Vector3.zero; f.Turn(Mood.Reel); if (rush) f.t = -1.2f; } f.body.Hit(f.At(Part.Head), way * 4f, 0.4f); Tell(Hit.Crit, f.At(Part.Head), 1f, f, hand, way); return; }
            Blind(f, hand, way);
        }

        void Mines(float dt)
        {
            for (int k = mines.Count - 1; k >= 0; k--)
            {
                Mine m = mines[k]; m.t += dt; bool hit = false;
                if (!m.stuck)
                {
                    m.vel -= G.Up * (12f * dt); Vector3 d = m.vel * dt; float l = G.Len(d); if (l > 1e-4f && world.Raycast(m.pos, d / l, l + 0.05f)) { m.pos += d * (Mathf.Max(0f, world.hitT - 0.05f) / l); m.stuck = true; m.t = 0f; } else m.pos += d;
                    foreach (Foe f in foes) hit |= f.Up && G.Dist(f.Middle, m.pos) < 0.7f; hit |= m.t > 4f;
                }
                else hit = m.t > 0.45f;
                if (!hit) { mines[k] = m; continue; } mines.RemoveAt(k); Tell(Hit.Blast, m.pos, 1f);
                foreach (Foe f in foes)
                {
                    if (f.mood == Mood.Out || f == up || G.Dist(f.Middle, m.pos) > 3f) continue; if (f.Flies) { Glue(f, 0, G.Up, -1); continue; }
                    f.shots = f.heavy ? Mathf.Min(f.Need, f.shots + 5) : f.Need; f.dry = 0f; if (f.shots < f.Need || !f.Up) continue; f.bound = f.heavy && wits ? 3f : 4.5f; f.open = 0f; f.vel = Vector3.zero; f.Turn(Mood.Fight); Tell(Hit.Tie, f.Middle, 0.6f, f);
                    for (int q = 0; q < 6; q++) if (f.globs.Count < 14) f.globs.Add(new Glob { joint = Spots[q], off = G.Norm(new Basis(G.Up, f.yaw).Undo(m.pos - f.Middle) + new Vector3(Roll(-0.6f, 0.6f), Roll(-0.4f, 0.6f), Roll(-0.6f, 0.6f))), size = Roll(0.8f, 1.25f) });
                }
            }
        }

        /// You leaned out of the way of a blade: far enough is far enough, whichever way.
        bool Leant(Foe f) { Vector3 d = _own - f.stood; return G.Flat(d) > 0.22f || d.y < -0.24f; }

        void ClearAnswers()
        {
            charged = false; spark = _paid = 0; _auto = _zapped = jolted = 0f; _zest = 1f; _past = null; _shove = Vector3.zero; mines.Clear(); for (int k = 0; k < 4; k++) wait[k] = 0f; for (int i = 0; i < 2; i++) { held[i] = touch[i] = Tool.None; _open[i] = _rests[i] = 0f; }
        }
    }
}
