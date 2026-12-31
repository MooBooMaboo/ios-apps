using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// A fight: who is in it, whose turn it is, and what fists, feet and webs do to them.
    /// It moves foes, never you; only a dash asks the Swinger to. No engine calls, so all of it can be checked.
    public partial class Fight
    {
        public const float FOCUS = 100f, RANGE = 32f, SLOW = 0.3f, EASY = 0.55f;
        float Berth => pure ? 0.54f : 0.46f;          // how far in front of him a lunge leaves you: near enough to hit, far enough to see him
        const float FIST = 0.10f, HEAD = 0.13f, TORSO = 0.17f, LOCK = 0.25f, REACH = 0.82f, BOX = 0.35f, CLOSE = 0.85f, TWICE = 0.42f, STUCK = 6.5f, LUNGE = 9f, PUNCH = 3.6f, HIGH = 11f;                 // CLOSE: where an arm that is really yours still gets to them. TWICE: from one squeeze of the grip to the next, for a web shot. STUCK: seconds
        /// The new rules: your fists, your webs and what they carry, and bodies that do the rest. shortcut: only Rooftop Rumble has them, the old moves go when the other fights and the tutorial follow.
        public bool pure;
        const int AT_ONCE = 2;                                // never more than this many attack together

        public readonly SolidWorld world;
        public readonly List<Foe> foes = new List<Foe>(); public readonly List<Thing> things = new List<Thing>();
        public readonly List<Bolt> bolts = new List<Bolt>(); public readonly List<Shock> shocks = new List<Shock>(); public readonly List<Blow> blows = new List<Blow>(); public readonly List<Pellet> pellets = new List<Pellet>();
        public readonly SwingLine[] lines; public readonly Body[] on = new Body[2]; public readonly Part[] part = new Part[2];       // webs on people and things
        public readonly Body[] pick = new Body[2]; public readonly Part[] pickPart = new Part[2]; public readonly Vector3[] pickAt = new Vector3[2];      // what each hand points at
        public readonly Tempo tempo = new Tempo(); public float pace = 1f; public int combo;                                      // pace: how fast time runs for them; combo: hits in a row
        public float focus = FOCUS, slow; public bool help = true, lost;
        public Foe threat; public Vector3 threatAt;           // who is about to hit you, and from where
        public Foe locked; public bool near;                  // who your fists go for, and are they close enough to jump at
        public Foe up; public int hits;                       // who you took up into the air with you, and how often you hit them there
        public Vector3 head, chest, belly;

        readonly City.Rng _r; readonly List<int> _ids = new List<int>(); readonly List<Foe> _line = new List<Foe>();
        readonly bool[] _mine = new bool[2], _fire = new bool[2], _reel = new bool[2], _pulled = new bool[2], _seen = new bool[2];
        readonly Vector3[] _fist = new Vector3[2]; readonly float[] _rest = new float[2], _tug = new float[2], _len = new float[2], _hidden = new float[2], _cut = new float[2];
        Vector3 _look = new Vector3(0, 0, -1), _headWas, _posWas, _front = new Vector3(0, 0, -1), _drift; float _slowRest, _safe, _gap, _calm, _comboT, _stop, _strikeT; bool _met; int _n; Foe _strike;

        public Fight(SolidWorld w, uint seed = 11) { world = w; _r = new City.Rng(seed); lines = new[] { new SwingLine(w), new SwingLine(w) }; }

        float Roll(float a, float b) => a + (float)_r.Next() * (b - a);
        /// What real hands do, for whoever wants to know: only the Editor listens.
        public static System.Action<string> trace;
        void Tell(Hit type, Vector3 at, float power = 0f, Foe foe = null, int hand = -1, Vector3 way = default, Swing how = Swing.Any) { blows.Add(new Blow { type = type, at = at, power = power, foe = foe, hand = hand, way = way, how = how }); if (type == Hit.Dodge) { tempo.Gain(10f); Missed(foe); } }
        /// One more in a row. Every hit stops them for a blink, so you feel it land.
        internal void Count(float k) { combo++; _comboT = 2.6f; tempo.Gain(3f + 4f * k); _stop = 0.045f + 0.065f * k; }

        public Foe Add(FoeKind k, Vector3 at, float yaw = 0f) { var f = new Foe(k, _n++, at, yaw, free && k == FoeKind.Runner ? TOUGH : 0f) { cool = Roll(0.2f, 1.2f) }; foes.Add(f); if (!f.Flies) _men = true; return f; }
        bool _men;          // somebody came with the drones: when the last of them is out, so are they
        public Thing Put(Vector3 at, float size, bool heavy, int look) { var t = new Thing { pos = at, was = at, radius = size, tall = size * 2f, heavy = heavy, look = look, ground = true }; things.Add(t); return t; }

        public void Clear()
        { sly = hurls = _men = false; tune = null;
            webs = WEBS; pins = true; splats.Clear();
            ClearCombo(); ClearOpenings(); tunes.Clear(); _shown = null; ClearAnswers(); ClearAir(); grip[0] = grip[1] = null; hold[0] = hold[1] = null; _strike = _leap = up = locked = null; _drop = false; pellets.Clear(); combo = 0; pace = 1f; _stop = 0f; tempo.Off();
            foes.Clear(); things.Clear(); bolts.Clear(); shocks.Clear(); threat = null; focus = FOCUS; slow = _slowRest = _safe = _gap = _calm = 0f; lost = _met = near = false; _wayTo = null;
            for (int i = 0; i < 2; i++) { lines[i].Release(); on[i] = pick[i] = null; _mine[i] = false; }
        }

        public bool On => foes.Count > 0;
        public int Left { get { int n = 0; foreach (Foe f in foes) if ((f.mood != Mood.Out || f.act != null) && !(f.beaten && (grip[0] == f || grip[1] == f))) n++; return n; } }          // beaten, and you will not let go of him: he does not hold up the fight

        /// Without what it came with, everybody fights with their fists.
        Trait Way(Foe f) { Trait w = f.gear || f.kind == FoeKind.Drone || f.heavy ? f.can : Trait.All[0]; if (lamp != null && f != lamp) w.wind *= 0.75f; w.wind = w.wind * f.quick * (level == 0 ? 1.3f : level == 2 ? 0.8f : 1f) + f.late; w.hurt *= level == 0 ? 0.7f : level == 2 ? 1.35f : wits && !f.heavy ? 1.15f : 1f; if (Real(f) && Baton(f) && f.move == Move.Slash) w.strike = 0.44f; return w; }          // a baton swung round is a big thing: you see it come
        static bool Shoots(Foe f) => f.can.shoots && (f.gear || f.Flies);

        // --- your hands ------------------------------------------------------------------------------------------------

        /// What a hand would web if it fired now: only something you really point at, so it never steals a swing.
        public void Aim(int i, Vector3 from, Vector3 dir, bool ease)
        {
            pick[i] = null; _dir[i] = dir; float best = 1f;
            void Try(Body b, Part p, Vector3 at, float r, float first = 0f)
            {
                Vector3 d = at - from; float t = G.Dot(d, dir);
                if (t < (p == Part.Gear ? 0.2f : 0.6f) || t > RANGE) return;
                float s = G.Len(d - dir * t) / (r + t * (ease ? 0.045f : 0.012f)); if (s >= 1f) return; s -= first;          // what is on its way to you, then what he holds, then the man behind it
                if (s >= best) return;
                float l = G.Len(d); if (l > 0.4f && world.Raycast(from, d / l, l - 0.35f)) return;
                best = s; pick[i] = b; pickPart[i] = p; pickAt[i] = at;
            }
            foreach (Foe f in foes)
            {
                if (f.mood == Mood.Out) continue;
                if (!f.Up || f.Flies) { Try(f, Part.Body, f.Middle, f.Flies ? 0.36f : 0.45f); continue; }
                if (f.gear && !f.heavy) Try(f, Part.Gear, f.At(Part.Gear), f.kind == FoeKind.Shield && G.Dot(f.Ahead, dir) < 0f ? 0.42f : pure ? 0.30f : 0.15f, pure ? 1f : 0f);
                Try(f, Part.Head, f.At(Part.Head), 0.16f * f.Scale); Try(f, Part.Body, f.At(Part.Body), 0.28f * f.Scale); Try(f, Part.Legs, f.At(Part.Legs), 0.26f * f.Scale);
            }
            foreach (Thing q in things) if (!q.mine) { bool his = pure && (q.from != null || q.held != null); Try(q, Part.Body, q.pos, q.radius + (his ? 0.35f : pure ? 0.15f : 0.05f), his ? 2f : 0f); }
        }

        /// Before the swing looks at the buttons: a web for a person, or a fist next to one, is not for swinging.
        public void Hands(Swinger p, Controls c)
        {
            Press(p, c);
            for (int i = 0; i < 2; i++)
            {
                HandInput h = c.hands[i]; Vector3 at = p.pos + h.pos; bool edge = h.fire && !_fire[i]; _fire[i] = h.fire; _clench[i] = h.fire || h.reel; _open[i] = _clench[i] ? 0f : _open[i] + _step;
                _tap[i] += _step; _twin[i] += _step; bool grab = h.reel && _squeezed[i] <= 0f, pair = grab && _twin[i] < TWICE && !h.fire && G.Len(h.vel) < 1.8f && _hitT[i] > 0.4f && !p.grabbing[i] && grip[i] == null && hold[i] == null && Bag == null && lines[i].state == LineState.Idle && p.lines[i].state == LineState.Idle; Foe twice = pair ? Again(i, at) : null;          // a hand that swings is a fist and shoots nothing
                if (edge) _tap[i] = 0f; if (grab) _twin[i] = 0f; if (edge || grab) _aimed[i] = pick[i] as Foe ?? twice;
                _squeezed[i] = h.reel ? _squeezed[i] + _step : 0f;
                if (pure && hold[i] != null) { if (edge) Tell(Hit.Empty, at, 0.3f, null, i); edge = h.fire = false; }          // a hand with something in it shoots no web, and a taken gun only clicks
                if (pure && h.fire && (edge && Bag != null || h.reel && (edge || grab && _tap[i] < 0.12f)) && grip[i] == null && !p.grabbing[i] && Beside()) { lines[i].Release(); on[i] = null; _mine[i] = true; }          // both at once with somebody in front of you: a fist
                else if (edge && next == Swing.Web && Cue is Foe back && G.Dot(G.Norm(back.Middle - at), _dir[i]) > 0.80f && grip[i] == null && !p.grabbing[i])          // roughly his way is enough, fist or no fist
                {
                    lines[i].Release(); p.lines[i].Release(); _mine[i] = true; _call = i; on[i] = back; part[i] = Part.Body; _pulled[i] = false; _tug[i] = _hidden[i] = _cut[i] = 0f; lines[i].Fire(at, back.At(Part.Body), Vector3.zero);
                }
                else if (edge && Punching(i, h, at, p)) _mine[i] = true;             // a fist, not a web: nothing leaves it until you let go
                else if (twice != null)                                       // the second squeeze of two, and every one after it: a shot, not a rope
                {
                    lines[i].Release(); p.lines[i].Release(); on[i] = null; _mine[i] = true;
                    if (!Spend(i, at)) { _mine[i] = true; h.fire = h.reel = false; continue; }
                    bool gone = Slips(twice, at); pellets.Add(new Pellet { pos = at, was = at, foe = gone ? null : twice, vel = G.Norm(twice.Middle - at) * 42f, joint = pick[i] == twice && pickPart[i] == Part.Head ? Flesh.HEAD : Spots[(twice.shots + _shot++) % Spots.Length], hand = i }); Tell(Hit.Shoot, at, 0.6f, twice, i, G.Norm(twice.Middle - at));
                }
                else if (wits && p.grounded && pair && pick[i] == null && _dir[i] != Vector3.zero)          // at nobody: it sticks to whatever is there
                {
                    lines[i].Release(); p.lines[i].Release(); on[i] = null; _mine[i] = true; if (Spend(i, at)) { pellets.Add(new Pellet { pos = at, was = at, vel = G.Norm(_dir[i]) * 42f, joint = Flesh.SHO, hand = i }); Tell(Hit.Shoot, at, 0.6f, null, i, _dir[i]); }
                }
                else if (edge && pick[i] != null && lines[i].state == LineState.Idle && p.lines[i].state == LineState.Idle && !p.grabbing[i])
                {
                    _mine[i] = true; on[i] = pick[i]; part[i] = pickPart[i]; _pulled[i] = false; _tug[i] = _hidden[i] = _cut[i] = 0f;
                    lines[i].Fire(at, on[i].At(part[i]), Vector3.zero);
                }
                if (_mine[i] && !h.fire) { _mine[i] = false; if (lines[i].state == LineState.Attached) LetGo(i, h); }
                _reel[i] = h.reel && _mine[i];
                if (_mine[i]) h.fire = h.reel = false;
                if (!Carrying(i, h, at, p) && !(pure && grip[i] == null && Arm(i, h, at, p))) Grip(i, h, at, p);
                h.busy = false;
                foreach (Foe f in foes) if (f.mood != Mood.Out && G.Dist(at, G.OnSegment(at, f.pos, f.pos + G.Up * f.tall)) < f.radius + 0.75f) { h.busy = true; break; }
                if (h.busy && !p.grabbing[i] && p.lines[i].state == LineState.Idle) h.reel = false;
            }
        }

        /// Who the second press of a pair is for: whoever you point at now, or did a moment ago, or are locked on to.
        Foe Again(int i, Vector3 at)
        {
            if (pick[i] is Foe f) return f;
            foreach (Foe e in new[] { _aimed[i], locked }) if (e != null && e.mood != Mood.Out && foes.Contains(e) && G.Dist(e.Middle, at) < RANGE && G.Dot(G.Norm(e.Middle - at), _dir[i]) > 0.94f && !world.Raycast(at, G.Norm(e.Middle - at), G.Dist(e.Middle, at) - 0.4f)) return e;
            return null;
        }
        static readonly int[] Spots = { Flesh.SHO, Flesh.HIP + 1, Flesh.ELB, Flesh.KNEE + 1, Flesh.SHO + 1, Flesh.HIP, Flesh.ELB + 1, Flesh.KNEE };
        readonly float[] _tap = { 9f, 9f }, _twin = { 9f, 9f }; readonly Foe[] _aimed = new Foe[2]; readonly Vector3[] _dir = { new Vector3(0, 0, -1), new Vector3(0, 0, -1) }; int _shot;

        /// Your grip on somebody: a wrist, an ankle, the scruff of the neck. Pull and they come, let go in the swing of it and they fly.
        /// People squeeze everything when they punch. Going at somebody within reach, or pressed right at the one you are working on: that is a fist.
        bool Punching(int i, HandInput h, Vector3 at, Swinger p)
        {
            bool busy = mark != null; Foe f = mark ?? locked; if (f == null || f.Flies || pure && (pick[i] is Thing || pick[i] != null && pickPart[i] == Part.Gear && G.Dist(pickAt[i], at) > 0.9f)) return false;
            bool close = G.Flat(f.Middle - head) < 1.9f; if (!close && !(f == locked && near) || !p.grounded && p.dash <= 0f && hops == 0 && !close) return false;
            return busy && close && _dir[i].y < 0.5f && !(pick[i] is Foe him && him != f) || G.Dot(h.vel, G.Norm(f.Middle - at)) > (close ? 2.5f : PUNCH);
        }

        /// Somebody near enough to hit.
        bool Beside() { foreach (Foe f in foes) if ((f.Up || f == _shown) && G.Flat(f.Middle - head) < 1.6f) return true; return false; }
        const float STILL = 0.18f; readonly float[] _squeezed = new float[2], _hush = { 9f, 9f };          // new rules: a hand that shuts and stays where it is takes hold, one that swings is a fist

        void Grip(int i, HandInput h, Vector3 at, Swinger p)
        {
            Foe f = grip[i]; bool edge = h.reel && !_grips[i]; _grips[i] = h.reel; if (pure && f == null) { float was = _hush[i]; _hush[i] = !h.reel || !edge && G.Len(h.vel) > 1.5f ? 9f : edge ? 0f : Mathf.Min(was + _step, 9f); edge = was < STILL && _hush[i] >= STILL && _hush[i] < 9f; }
            if (f != null)
            {
                f.body.hand[i] = Heave(i, f, at); f.grabbed = 0.3f; _heldFor[i] += _step; bool slips = !f.Up ? wits && !f.beaten && f.bound <= 0f && _heldFor[i] > (grip[0] == grip[1] ? 7f : 4.5f) : (f.heavy ? G.Dist(at, f.body.goal[f.body.held[i]]) > 0.30f : _heldFor[i] > 2.4f && f.bound <= 0f);
                if (h.reel && !slips && foes.Contains(f)) { h.reel = false; return; }
                f.body.held[i] = -1; grip[i] = null; f.cool = Mathf.Max(f.cool, 0.5f);
                if (!f.Up && !f.heavy && G.Len(h.vel) > 1.5f && foes.Contains(f) && f.mood != Mood.Out) { Launch(f, h.vel * 1.7f); f.hot = true; Tell(Hit.Throw, at, 1f, f, i); }
                return;
            }
            if (!edge || p.grabbing[i] || _mine[i] || p.lines[i].state != LineState.Idle || Punching(i, h, at, p)) return;
            float best = 0.17f; int k = -1;
            foreach (Foe e in foes) if (e.body != null && !e.body.stuck && e != up && e.act == null && G.Dist(e.body.Middle, at) < 1.5f * e.Scale) for (int q = 0; q < Flesh.N; q++) { float d = G.Dist(e.body.p[q], at) - 0.05f * e.Scale; if (d < best) { best = d; k = q; f = e; } }
            if (f == null) return;
            grip[i] = f; _heldFor[i] = 0f; _load[i] = at; _loadV[i] = Vector3.zero; f.body.held[i] = k; f.body.hand[i] = at; f.body.asleep = false; h.reel = false; f.floorAt = f.Up ? f.pos : f.floorAt; Tell(Hit.Grab, at, 0.6f, f, i);
            if (f.Attacking && !f.heavy && !Blade(f) && k >= Flesh.ELB && k < Flesh.KNEE) { f.vel = Vector3.zero; f.Turn(Mood.Reel); }          // caught it
        }
        public readonly Foe[] grip = new Foe[2]; readonly bool[] _grips = new bool[2]; readonly float[] _heldFor = new float[2]; float _step; Swinger _me;

        // --- frame -----------------------------------------------------------------------------------------------------

        public void Step(float dt, Swinger p, Controls c)
        {
            dt = _step = Mathf.Min(dt, 0.05f); _me = p;
            head = p.pos + c.head; chest = head - G.Up * 0.30f; belly = p.pos + new Vector3(c.head.x, c.head.y * 0.5f, c.head.z);
            if (!_met || G.Dist(p.pos, _posWas) > 5f) { _met = true; _headWas = head; _posWas = p.pos; _front = c.look; for (int i = 0; i < 2; i++) _fist[i] = palm[i] = p.pos + c.hands[i].pos; }
            _look = c.look; _own = c.head; _drift = p.pos - _posWas; _front = G.Norm(G.Lerp(_front, c.look, G.Ease(dt, 2.5f)));
            slow -= dt; _slowRest -= dt; _safe -= dt; _gap -= dt; _calm -= dt; _auto -= dt; jolted -= dt; for (int k = 0; k < 4; k++) wait[k] -= dt;
            _stop -= dt; _comboT -= dt; if (_comboT <= 0f) combo = 0;
            float w = dt * tempo.rate, f = slow > 0f ? Mathf.Min(w, dt * SLOW) : _auto > 0f ? Mathf.Min(w, dt * EASY) : w; if (_stop > 0f) f *= 0.1f;             // they slow down, your body never does
            if (dt > 0f) pace = f / dt;
            Turns(); Refill(dt); Remember(dt, p, c); Lapse(dt); Counters(p, c); if (!pure) { Sweeps(p, c); Slam(p, c); Quake(p, c); Takedown(p, c); Clash(c); Charge(); Slip(dt, p, c); }
            foreach (Foe e in foes) { e.was = e.pos; e.fistWas = e.fist; Think(e, f, dt); }
            Lock(p); Crowd(); Aloft(w, dt, p); Meet(w); Bodies(f);
            Haul(dt, c); if (pure) Blows(f, dt, p); Fists(dt, p, c); if (pure) Wield(dt, p); Feet(p); Land(p, w); Leap(w, p, c); Pellets(w); Mines(w); Claps(c); Webs(dt, w, p, c); Snags(dt, p, c); Toss(w, f); Bolts(f, p); Shocks(f, p); Heat(dt, p);
            if (_shove != Vector3.zero) { p.vel += _shove; _shove = Vector3.zero; }
            if (_calm <= 0f && !lost) focus = Mathf.Min(FOCUS, focus + Heals * dt);
            Solid(dt, p, c); Danger();
            _headWas = head; _posWas = p.pos; for (int i = 0; i < 2; i++) _fist[i] = p.pos + c.hands[i].pos;
        }

        bool Sees(Foe f, Vector3 at) { Vector3 from = f.Flies ? f.pos : f.At(Part.Head), d = at - from; float l = G.Len(d); return l < 0.5f || !world.Raycast(from, d / l, l - 0.2f); }

        /// Who goes next, and where the others wait: spread out ahead of you, never in a heap behind your back.
        void Turns()
        {
            _line.Clear(); foreach (Foe f in foes) if (f.Up && f.mood != Mood.Stand && !Shoots(f)) _line.Add(f);
            if (pure) { Ring(); return; }
            float Eager(Foe f) => (f == mark && !f.heavy && !Throws(f) ? 50f : 0f) + f.cool + (wits && f.health < f.can.health * 0.4f ? 1.5f : 0f);          // whoever is hurt lets a fresh one go first
            _line.Sort((a, b) => Eager(a) != Eager(b) ? Eager(a).CompareTo(Eager(b)) : a.id.CompareTo(b.id));
            for (int k = 0; k < _line.Count; k++) _line[k].go = k < AT_ONCE;
            // Everybody the way round that is nearest to them; in a real fight they come round your sides.
            float Round(Foe f) { Vector3 d = f.pos - head; return Mathf.Atan2(G.Cross(_front, d).y, G.Dot(_front, d)); }
            if (wits) _line.Sort((a, b) => { int o = Round(a).CompareTo(Round(b)); return o != 0 ? o : a.id.CompareTo(b.id); }); else _line.Sort((a, b) => a.id.CompareTo(b.id));
            float step = wits ? Mathf.Min(1.15f, 3.4f / Mathf.Max(1, _line.Count - 1)) : 0.85f;
            for (int k = 0; k < _line.Count; k++) { Foe f = _line[k]; float a = (k - (_line.Count - 1) * 0.5f) * step; if (wits && f.go && f.cool < 0.8f) a = !f.heavy && !Blade(f) && !Guarded(f, head) ? (Round(f) < 0f ? -1.9f : 1.9f) : Mathf.Clamp(a, -1.0f, 1.0f); f.slot = new Basis(G.Up, a) * _front; }
        }

        /// All the way round you, evenly, and it stays where it is in the room: turn your head and they do not come along. Everybody takes the place nearest to him.
        void Ring()
        {
            _line.Sort((a, b) => a.cool != b.cool ? a.cool.CompareTo(b.cool) : a.id.CompareTo(b.id)); for (int k = 0; k < _line.Count; k++) _line[k].go = k < Most;
            float Way(Foe f) { Vector3 d = f.pos - head; return Mathf.Atan2(d.x, d.z); } _line.Sort((a, b) => { int o = Way(a).CompareTo(Way(b)); return o != 0 ? o : a.id.CompareTo(b.id); });
            float step = G.Tau / Mathf.Max(1, _line.Count), x = 0f, y = 0f; for (int k = 0; k < _line.Count; k++) { float a = Way(_line[k]) - k * step; x += Mathf.Cos(a); y += Mathf.Sin(a); } float turn = Mathf.Atan2(y, x);
            for (int k = 0; k < _line.Count; k++) { float a = turn + k * step; _line[k].slot = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); }
            if (flows) Steps();
        }
        /// How many may go for you together.
        int Most => free ? beat > 3 ? 1 : AT_ONCE : wits && level > 0 ? Left > (level == 2 ? 2 : 3) ? 3 : AT_ONCE : pure && Left > 4 && combo == 0 ? 3 : AT_ONCE;

        // --- how hard a real fight is. A lesson stays as gentle as it was ---
        /// How fast your health comes back, and how many seconds after a hit it starts to.
        float Heals => !wits || level == 0 ? 14f : level == 2 ? 3.5f : 5f;
        float Winded => !wits || level == 0 ? 3f : level == 2 ? 6f : 5f;
        /// Seconds until somebody else may start as well. Hitting one of them does not keep the others off you for long.
        float Pause => wits && level > 0 ? combo > 0 ? level == 2 ? Roll(0.25f, 0.7f) : Roll(0.35f, 0.85f) : Roll(0.15f, 0.55f) : combo > 0 ? Roll(0.7f, 1.4f) : Roll(0.25f, 0.8f);
        /// They come at a run as long as they are far off.
        float Hurries(Foe f, float far) => wits && !f.heavy && !Shoots(f) ? 1f + (level == 0 ? 0.2f : 0.45f) * G.Smooth(4f, 7f, far) : 1f;

        bool Ready(Foe f, float far, Trait w)
        {
            if (f.cool > 0f || f.jam > 0f || !f.Free || _gap > 0f || lost || Stares || up != null && hops < THROWS || f == drags || f.grabbed > 0f || f.rise < 1f || f.stun > 0f || (f == mark && f.struck > 0f && !(wits && f.heavy))) return false;          // the big one hits back while you hit him: get out of the way first, then go on
            int busy = 0; foreach (Foe e in foes) if (e.Attacking) busy++;
            if (busy >= Most || free && Hidden(f) && foes.Exists(e => e.Attacking && (e.unseen || Hidden(e)))) return false;
            if (Throws(f)) return far > 1.5f && far < 16f && Sees(f, chest);
            if (pure) return Charges(f, far) || (Shoots(f) ? G.Dist(f.Middle, chest) < w.far * 1.35f && Sees(f, chest) : far <= w.far + 0.1f && Mathf.Abs(f.pos.y - _posWas.y) < 1f);          // from any side
            if ((wits || sly) && !Shoots(f) && !f.heavy && !Blade(f) && !Guarded(f, head)) return f != mark && Hidden(f) && far <= w.far + 0.1f && Mathf.Abs(f.pos.y - _posWas.y) < 1f;          // from the side, never from the front while you are at it. A blade does: nobody turns that round, so you had better see it. And whoever your fists do nothing to: otherwise they would only stand there
            Vector3 to = f.Middle - head; to.y = 0f;
            if ((G.Dot(to, _front) < 0f || G.Dot(G.Norm(to), _look) < -0.2f)) return false;          // from where you can see it coming, or close enough for the ring at the edge of your eye to tell you
            if (Charges(f, far)) return true;
            if (!Shoots(f)) return far <= w.far + 0.1f && Mathf.Abs(f.pos.y - _posWas.y) < 1f;
            return G.Dist(f.Middle, chest) < w.far * 1.35f && Sees(f, chest);
        }

        void Begin(Foe f)
        {
            f.Turn(Mood.Wind); f.unseen = pure ? Hidden(f) : (wits || sly) && !Throws(f) && Hidden(f) && !Shoots(f) && !f.heavy && !Blade(f); if (f.unseen) { f.t = pure ? -0.35f : -0.5f; if (!pure) _auto = 0.5f; } f.stood = _own; f.locked = f.landed = false; if (free) f.opening = Opening.None;          // you get longer for whoever you cannot see
            f.side = _r.Next() < 0.5 ? 0 : 1; _gap = pure ? Pause : _r.Next() < (wits ? 0.15 : 0.28) ? 0.12f : mark != null ? (wits ? Mathf.Max(1.6f, 3f - 0.25f * foes.Count) : 1.3f) : wits ? 0.4f : 0.55f;          // now and then two of them come at the same time
            f.move = Shoots(f) ? Move.Shoot : Throws(f) ? Move.Toss : Blade(f) ? _r.Next() < 0.35 ? Move.Straight : Move.Slash : pure && Baton(f) && _r.Next() < 0.75 ? Move.Slash : f.kind == FoeKind.Shield && f.gear ? Move.Bash : f.kind == FoeKind.Loader ? (_r.Next() < 0.5 ? Move.Slash : Move.Slam) : Move.Straight;
            if (f.move == Move.Straight && (Blade(f) || Baton(f))) f.side = 1; if (f.move == Move.Toss) { f.side = 1; f.quick = 1f; f.late = 0f; f.chain = 0; PickUp(f); } else Plan(f, G.Flat(head - f.pos)); f.aim = Target(f); Tell(Hit.Warn, f.At(Part.Gear), f.move == Move.Charge ? 1.5f : 1f, f);
        }

        /// Straight punches go for the head, now and then the chest. A blade goes for the neck: duck. Stay up long enough and whoever shoots aims where you are going to be.
        Vector3 Target(Foe f) => f.move == Move.Toss ? chest + _vel * 0.35f : f.move == Move.Shoot && hops >= LEADS && !f.Flies ? chest + _vel * (0.25f + G.Dist(f.fist, chest) / (f.kind == FoeKind.Spotter ? 120f : 26f)) : f.move == Move.Slash ? head - G.Up * 0.08f : f.move == Move.Straight ? (f.id + _n + (int)(f.home * 7f)) % 3 == 0 ? chest : head : f.move == Move.Shoot ? chest + G.Up * 0.12f : chest;

        void Face(Foe f, Vector3 at, float dt, float rate = 8f)
        {
            Vector3 d = at - f.pos; if (G.Flat(d) < 0.05f) return;
            float yaw = G.LerpAngle(f.yaw, Mathf.Atan2(-d.x, -d.z), G.Ease(dt, rate)), most = (f.kind == FoeKind.Shield ? 2.8f : f.heavy ? 2.4f : 8f) * dt; f.yaw += Mathf.Clamp(yaw - f.yaw, -most, most);          // nobody spins on the spot: get round behind the shield, or the big one
        }

        void Think(Foe f, float dt, float real)
        {
            f.t += dt; f.cheer = lost && f.Up; f.cool -= dt; f.open -= real; f.freed -= dt; f.rush -= dt; f.slip -= dt; f.pinned -= dt; f.wary -= dt; f.jam -= dt; f.kicked -= real; f.grabbed -= real; f.slammed -= dt; f.juggle -= dt; f.struck -= dt; if (f.struck <= 0f) f.poise = Mathf.Min(1f, f.poise + 0.4f * dt);
            if (f.bound > 0f) { f.bound -= dt; if (f.bound <= 0f) Loose(f); else if (f.Up) { f.vel = Vector3.zero; if (f.mood != Mood.Fight) f.Turn(Mood.Fight); Carry(f, f.Held(Part.Gear), 11f, dt); return; } }      // stuck where they stand
            else if (f.shots > 0) { f.dry += dt; if (f.dry > 5f) { f.dry -= 1.3f; f.shots--; if (f.globs.Count > 0) f.globs.RemoveAt(0); } }
            if (f.stun > 0f) { f.stun -= dt; if (f.mood == Mood.Fight) { Carry(f, f.Held(Part.Gear), 11f, dt); return; } }
            if (f == drags) { Face(f, head, dt); f.vel = Vector3.zero; Carry(f, f.pos + (G.Up * 1.25f + f.Ahead * (0.42f + 0.16f * Mathf.Sin(_dragT * 9f))) * f.Scale, 14f, dt); return; }          // hand over hand
            Trait w = Way(f); Vector3 d = head - f.pos; d.y = 0f; float far = G.Len(d); Vector3 dir = far > 0.01f ? d / far : f.Ahead;
            if (f.Flies && f.Up && f == _strike) { f.vel = Vector3.zero; return; }          // you have hold of it, and you are on your way
            if (f.Flies && f.Up) { Hover(f, dt, w); if (f.mood == Mood.Reel) { if (f.t > 0.5f) f.Turn(Mood.Fight); return; } }
            switch (f.mood)
            {
                case Mood.Stand:
                    if (far < Mathf.Max(38f, w.far) && Mathf.Abs(d.y) < 60f && Sees(f, chest) || f.t > 0.7f && foes.Exists(e => e.mood != Mood.Stand && G.Dist(e.pos, f.pos) < 16f)) f.Turn(Mood.Fight);          // sees you, or hears the others
                    break;
                case Mood.Fight:
                    Face(f, head, dt); if (f.freed > 0f) break;
                    if (f.slip > 2.2f) { Walk(f, f.hop * dt); break; }
                    if (!f.Flies) Go(f, dt, w, dir, far);
                    if (Ready(f, far, w)) Begin(f);
                    break;
                case Mood.Wind: Wind(f, dt, w, dir, far); break;
                case Mood.Strike: Strike(f, dt, w); break;
                case Mood.Rest:
                    Face(f, head, dt, 5f);
                    if (!f.Flies && !Shoots(f) && far < 2.4f && f.t > 0.35f) Walk(f, dir * (-1.4f * dt));
                    Carry(f, f.Held(Part.Gear), 9f, dt);
                    if (f.t > 0.75f) { f.cool = w.rest * Roll(0.6f, 1.3f) * (wits ? f.heavy ? 0.55f - 0.15f * Rage(f) : level > 0 ? 0.4f : 0.5f : 1f) * (level == 0 ? 1.4f : level == 2 ? 0.65f : 1f); f.Turn(Mood.Fight); }
                    break;
                case Mood.Reel:
                    if (!f.Flies) { Walk(f, new Vector3(f.vel.x, 0, f.vel.z) * dt); f.vel *= Mathf.Exp(-6f * dt); }
                    if (f.struck > 0f && f.t > 0.22f && !f.heavy && !f.Flies && far > CLOSE && far < 2.6f) Walk(f, dir * Mathf.Min((1.5f + 3f * Mathf.Clamp01((far - 1.0f) * 2.5f)) * dt, far - CLOSE));          // reeling, but still in front of you
                    if (f.t > (f.heavy ? 0.35f : f.struck > 0f ? 0.85f : 0.55f)) f.Turn(Mood.Fight);
                    break;
                case Mood.Air: if (f.Flies) Tumble(f, dt); break;
                case Mood.Down:
                    if (f.grabbed > 0f) f.t = Mathf.Min(f.t, 1f);
                    if (f.Flies) f.vel *= Mathf.Exp(-5f * dt);
                    if (f.beaten && f.t > 0.5f) End(f, Fate.Lying);
                    else if (f.tripped && f.t > 1.8f && f.bound <= 0f) { f.tripped = false; Rise(f, Mood.Fight); Stumble(f, f.Ahead * -1f, 4f); f.cool = 3f; }          // up again, but he has no idea where he is: now
                    else if (f.t > (f.heavy ? 4f : 1.8f) && f.bound <= 0f) Rise(f, Mood.Fight);
                    break;
            }
            if (f.mood == Mood.Fight || f.mood == Mood.Stand || f.mood == Mood.Reel) Carry(f, f.Held(Part.Gear), 11f, dt);
        }

        /// Bring a fist somewhere, carried along by whoever it belongs to.
        void Carry(Foe f, Vector3 to, float w, float dt) { f.off = G.Settle(f.off, ref f.offV, to - f.pos, w, dt); f.fist = f.pos + f.off; }

        void Go(Foe f, float dt, Trait w, Vector3 dir, float far)
        {
            if (f.body != null && f.rise < 1f) return; Vector3 want;          // first on your feet, then walk
            bool blade = f.kind == FoeKind.Cutter && f.gear; Foe tied = blade || wits && !f.go && !f.heavy && !Shoots(f) ? foes.Find(e => e != f && e.bound > 0f && e.Up && G.Dist(e.pos, f.pos) < 12f) : null;
            if (tied != null)                                                             // a blade frees its friends first; anybody else when it is not their turn, by hand
            {
                want = tied.pos - f.pos; want.y = 0f;
                if (G.Len(want) < 1.1f) { f.stuck += dt; if (f.stuck > (blade ? 1.2f : 2.4f)) { f.stuck = 0f; Loose(tied); Tell(Hit.Cut, tied.Middle, 0.6f, tied); } return; }
            }
            else if (Perched && Throws(f)) want = far < 3.2f ? dir * -1f : far > 7f ? dir : Vector3.zero;          // room to throw
            else if (f == mark && !f.heavy) want = far > CLOSE + 0.12f ? dir : Vector3.zero;          // you are not done with each other: he stays in front of you
            else if (Shoots(f))
            {
                bool sees = Sees(f, chest);
                want = far < w.near && sees ? dir * -1f : far > w.far || (!sees && f.kind != FoeKind.Spotter) ? dir : G.Dot(dir, _front) > -0.1f && f.kind != FoeKind.Spotter ? _front - dir * G.Dot(dir, _front) : new Vector3(-dir.z, 0, dir.x) * (Mathf.Sin(f.t * 0.9f + f.id * 2f) * 0.35f);
            }
            else
            {
                float ring = f.go && f.cool < 0.5f ? (w.near + w.far) * 0.5f : 2.3f + 0.35f * (f.id % 3);
                want = head + f.slot * ring - f.pos; want.y = 0f;
                bool mine = f.go && f.cool < 0.5f; if (pure && (!mine || G.Dot(f.slot, dir) > -0.7f))          // round you, not through you; and whoever goes for you comes from his own side
                {
                    var side = new Vector3(dir.z, 0, -dir.x); float off = Mathf.Atan2(G.Dot(f.slot, side) * -1f, -G.Dot(f.slot, dir)), over = ring - far; want = side * (-off * ring) - dir * over; if (Mathf.Abs(off) > 0.35f) want = side * (off > 0f ? -1.2f : 1.2f) - dir * Mathf.Clamp(over, -0.8f, 0.8f);
                }
                else
                if (mine && far < w.far) want = far < w.near ? dir * -1f : Vector3.zero;
            }
            float l = G.Len(want); if (l < 0.12f || f.still && far < 5f) return;
            float pace = !(pure && !f.go) && !(flows && f == _beside) && !Perched && !Shoots(f) && tied == null && far < 2.6f && G.Dot(want, dir) < 0f ? (far < 1.4f ? 0.12f : 0.5f) : w.pace * Hurries(f, far);                  // step up to somebody and they stand their ground. Not whoever is next: he is on his way round to where you can see him
            if (free) pace = Shuffles(f, far, pace);
            float go = Mathf.Min(pace, l * 3f) * (1f - 0.55f * f.Web); if (pure) go = f.stride = Mathf.Min(go, f.stride + 9f * dt); Head(f, want / l, go * dt, l, dt);          // nobody is at a run in one step
        }

        void Wind(Foe f, float dt, Trait w, Vector3 dir, float far)
        {
            float lockAt = f.move == Move.Charge ? w.wind - 0.22f : Flings(f) ? w.wind - (f.kind == FoeKind.Spotter ? 0.35f : 0.25f) : LOCK;
            if (free && !f.locked && f.t >= lockAt && Early(f, w.wind - f.t)) f.t = lockAt - 0.001f;
            if (!f.locked) { f.aim = Target(f); if (f.t >= lockAt) { f.locked = true; if (f.move == Move.Shoot) Tell(Hit.Aimed, f.At(Part.Gear), 1f, f); } }
            Face(f, f.aim, dt, 10f);
            if (f.move == Move.Shoot)
            {
                if (f.Flies) f.fist = f.pos; else Carry(f, f.Shoulder(1) + G.Norm(f.aim - f.Shoulder(1)) * 0.62f, 13f, dt);
                if (!f.locked && !Sees(f, chest)) { f.cool = 0.7f; f.Turn(Mood.Fight); return; }                // get behind something
            }
            else if (f.move == Move.Toss) Carry(f, f.Shoulder(1) + (f.Ahead * -0.22f + G.Up * 0.34f + f.Side * 0.10f) * f.Scale, 13f, dt);          // up behind his shoulder
            else
            {
                if (far > w.near + 0.1f && f.move != Move.Charge && !(Real(f) && f.locked)) Walk(f, dir * (Mathf.Min(1.6f, (far - w.near) * 3f) * dt));
                // Drawn back slowly, and a little further just before it comes: that is the bit your eye catches.
                float coil = G.Smooth(w.wind - 0.30f, w.wind - 0.05f, f.t);
                Vector3 back = f.move == Move.Slam ? f.pos + (G.Up * (1.98f + 0.10f * coil) + f.Ahead * (0.10f - 0.14f * coil)) * f.Scale : f.move == Move.Slash ? Arc(f, dir, 0f) : f.move == Move.Bash || f.move == Move.Charge ? f.pos + G.Up * 1.1f + f.Ahead * (0.32f - 0.10f * coil)
                    : f.Shoulder(f.side) + (f.Ahead * (0.20f - 0.11f * coil) + G.Up * (-0.10f - 0.07f * coil) + f.Side * ((f.side == 0 ? -1f : 1f) * (0.06f + 0.06f * coil))) * f.Scale;
                Carry(f, back, 9f + 6f * coil, dt);
            }
            if (help && f.t >= w.wind - 0.10f && _slowRest <= 0f && G.Dist(f.Middle, head) < 40f) { slow = 0.5f; _slowRest = 4f; Tell(Hit.Slow, f.fist, 1f, f); }
            if (f.t < w.wind) return; _blewAt = _clock;
            f.from = f.off; f.way = G.Norm(new Vector3(f.aim.x - f.pos.x, 0, f.aim.z - f.pos.z)); f.Turn(Mood.Strike); f.fistWas = f.fist; f.trying = Real(f) && !Flings(f);
            if (f.move == Move.Toss) { Hurl(f); return; }
            if (f.move != Move.Shoot) { Tell(Hit.Swing, f.fist, 0.6f, f); return; }
            f.offV = G.Norm(f.fist - f.aim) * 1.6f + G.Up * 1.2f;                                  // it kicks
            Vector3 from = Real(f) ? f.At(Part.Gear) : f.fist, way = Real(f) ? f.stick : G.Norm(f.aim - f.fist); float speed = f.kind == FoeKind.Spotter ? 120f : f.Flies ? 15f : 26f;          // where the gun really points
            bolts.Add(new Bolt { pos = from + way * 0.15f, vel = way * speed, hurt = w.hurt, foe = f }); Tell(Hit.Shot, from, f.kind == FoeKind.Spotter ? 1f : f.Flies ? 0.3f : 0.6f, f);
        }

        /// Where the end of a blade is on its way round, s from 0 to 1. The big one's arm stays up: duck as early as you like, it goes over you.
        Vector3 Arc(Foe f, Vector3 way, float s)
        {
            float a = Mathf.Lerp(-1.3f, 1.3f, G.Smooth(0f, 0.8f, s)) * (f.side == 0 ? -1f : 1f);
            return new Vector3(f.pos.x, Mathf.Clamp(f.aim.y, f.pos.y + (f.heavy ? 1.40f : 0.5f), f.pos.y + 1.75f * f.Scale), f.pos.z) + new Basis(G.Up, a) * way * (f.heavy ? 1.55f : 1.05f);
        }

        void Strike(Foe f, float dt, Trait w)
        {
            if (f.move == Move.Charge) { Rush(f, dt); return; } if (Real(f) && f.landed) { if (!Again(f)) f.Turn(Mood.Rest); return; }          // it met something: back with it
            float s = f.t / w.strike, k = G.Smooth(0f, 0.6f, s); Vector3 way = f.aim - f.pos; way.y = 0f; way = G.Norm(way); float radius = 0.07f;
            Vector3 old = f.fist, start = f.pos + f.from;
            switch (f.move)
            {
                case Move.Toss: f.fist = Vector3.Lerp(start, f.Shoulder(1) + (f.Ahead * 0.62f - G.Up * 0.10f) * f.Scale, k); break;
                case Move.Straight:
                    Vector3 sh = f.Shoulder(f.side); float need = Mathf.Clamp(G.Dist(sh, f.aim) - REACH * f.Scale * 0.85f - Steel(f), 0f, 0.7f);
                    if (s < 0.6f && need > 0.02f) Walk(f, way * Mathf.Min(need, 5.0f * Mathf.Sin(s / 0.6f * Mathf.PI) * dt));
                    sh = f.Shoulder(f.side); start = f.pos + f.from; f.fist = Vector3.Lerp(start, sh + G.Limit(f.aim + G.Norm(f.aim - sh) * 0.15f - sh, Steel(f) > 0f ? Mathf.Clamp(G.Dist(sh, f.aim) - Steel(f), 0.15f, REACH * f.Scale) : REACH * f.Scale), k); break;          // the point stops at your skin, not behind your eyes
                case Move.Slash:
                    if (Real(f) && s < 0.6f) Walk(f, way * Mathf.Min(Mathf.Clamp(G.Flat(f.aim - f.pos) - 1f, 0f, 0.4f), 4f * Mathf.Sin(s / 0.6f * Mathf.PI) * dt)); radius = f.heavy ? 0.13f : 0.045f; f.fist = Vector3.Lerp(start, Arc(f, way, s), G.Smooth(0f, 0.25f, s)); break;
                case Move.Bash:
                    Walk(f, way * (5.6f * G.Smooth(0f, 0.25f, s) * (1f - G.Smooth(0.6f, 0.95f, s)) * dt));
                    f.fist = Vector3.Lerp(f.pos + f.from, f.pos + G.Up * 1.1f + f.Ahead * 0.55f, G.Smooth(0f, 0.45f, s)); radius = 0.20f; break;
                case Move.Slam:
                    float down = G.Smooth(0f, 0.7f, s); f.fist = Vector3.Lerp(start, f.pos + way * (0.72f * f.Scale) + G.Up * 0.12f, down) + way * (0.42f * f.Scale * Mathf.Sin(down * Mathf.PI)); radius = 0.26f;         // over the top and out in front, not through their own face
                    if (s >= 0.7f && f.landed == false) { f.landed = true; shocks.Add(new Shock { at = f.fist, r = 0.3f, foe = f }); Tell(Hit.Shock, f.fist, 1f, f); }
                    break;
            }
            if (dt > 0f) { f.offV = (f.fist - f.pos - f.off) / dt; f.off = f.fist - f.pos; }
            if (!Real(f) && !Flings(f) && !(f.landed && f.move != Move.Slam) && s < 0.9f && Reaches(f, old, f.fist, radius)) f.landed = true;
            if (f.t < w.strike) return; if (Again(f)) return;
            // It went past you, and you were there: now is your chance.
            if (!Real(f) && !f.landed && !Flings(f) && G.Dist(f.aim, head) < 1.5f) { f.open = f.heavy && wits ? 2f : 1f; Tell(Hit.Dodge, f.Middle, 1f, f); }
            f.Turn(Mood.Rest);
        }

        /// Does a fist or a blade that moved from a to b touch you? Nothing you hold in front of it stops it: get out of the way.
        bool Reaches(Foe f, Vector3 a, Vector3 b, float r)
        {
            if ((Blade(f) || Baton(f)) && Leant(f)) return false; if (f.move == Move.Straight) b += G.Norm(f.aim - f.Shoulder(f.side)) * Steel(f);
            Vector3 root = f.move == Move.Slash ? new Vector3(f.pos.x, b.y, f.pos.z) : b;
            for (int q = 0; q < (f.move == Move.Slash ? 3 : 1); q++)
            {
                Vector3 e = G.Lerp(b, root, q * 0.27f), s = G.Lerp(a, new Vector3(f.was.x, a.y, f.was.z), f.move == Move.Slash ? q * 0.27f : 0f) + (head - _headWas);
                if (!Touches(s, e, r)) continue;
                if (f.move == Move.Bash && _safe <= 0f) { Vector3 d = head - f.pos; d.y = 0f; _shove = G.Norm(d) * 7f; } Hurt(f, Way(f).hurt, b); return true;
            }
            return false;
        }
        readonly Vector3[] _hands = new Vector3[2];

        bool Touches(Vector3 a, Vector3 b, float r)
        {
            if (G.Dist(head, G.OnSegment(head, a, b)) < r + HEAD) return true;
            G.Closest(a, b, chest, belly, out Vector3 p, out Vector3 q); return G.Dist(p, q) < r + TORSO;
        }

        internal void Hurt(Foe f, float much, Vector3 at)
        {
            if (_safe > 0f || lost || up != null && hops < THROWS) return;
            combo = 0; charged = false; if (pure) Lost(); focus -= much; _safe = 0.45f; _calm = Winded; Tell(Hit.Hurt, at, much / 40f, f);
            if (focus <= 0f) { focus = 0f; lost = true; }
        }

        // --- how they get about --------------------------------------------------------------------------------------------

        /// Somewhere to go, and maybe a box in the way: along it, the same way round all the time, until the straight line is free.
        void Head(Foe f, Vector3 dir, float by, float far, float dt)
        {
            bool Open(float a, float to) { Vector3 d = new Basis(G.Up, a) * dir; for (float q = 0.4f; q <= to + 0.01f; q += 0.4f) if (!Fits(f, f.pos + d * q, d, out _)) return false; return true; }
            f.detour -= dt;
            if (Open(0f, f.detour > 0f ? Mathf.Min(1.6f, far) : 0.4f)) { f.detour = 0f; Walk(f, dir * by); return; }
            if (f.detour <= 0f) { f.round = 1f; for (float a = 0.4f; a < 2f; a += 0.4f) { if (Open(a, 0.8f)) break; if (Open(-a, 0.8f)) { f.round = -1f; break; } } }
            f.detour = 1f;
            for (float a = 0.4f; a < 2.9f; a += 0.4f) if (Open(a * f.round, 0.4f)) { Walk(f, new Basis(G.Up, a * f.round) * dir * by); return; }
            f.round = -f.round; Walk(f, dir * by);
        }

        /// Could they stand at q, coming from where they are?
        bool Fits(Foe f, Vector3 q, Vector3 way, out float y)
        {
            y = world.FloorBelow(q + G.Up * 0.8f);
            return Mathf.Abs(y - f.pos.y) <= 0.45f && Mathf.Abs(world.FloorBelow(q + way * (f.radius * 0.8f) + G.Up * 0.8f) - f.pos.y) <= 0.45f && Room(new Vector3(q.x, y, q.z), f.radius, f.tall, f.pos);
        }

        /// One step over the ground. Never off an edge, never through a wall.
        bool Walk(Foe f, Vector3 by)
        {
            for (int k = 0; k < 3; k++)
            {
                Vector3 d = k == 0 ? by : k == 1 ? new Vector3(by.x, 0, 0) : new Vector3(0, 0, by.z); if (d == Vector3.zero) continue;
                Vector3 q = f.pos + d; if (!Fits(f, q, G.Norm(d), out float y)) continue;
                f.walked += G.Len(d); f.pos = new Vector3(q.x, y, q.z); f.home = y; f.floorAt = f.pos; return true;
            }
            return false;
        }

        /// Room for somebody here? Leaving a tight spot is always allowed.
        bool Room(Vector3 at, float r, float tall, Vector3 was)
        {
            world.Near(at + G.Up * (tall * 0.5f + 0.2f), Mathf.Max(r, tall * 0.5f), _ids);
            foreach (int id in _ids)
            {
                Vector3 a = world.lo[id], b = world.hi[id]; if (b.y < at.y + 0.45f || a.y > at.y + tall) continue;
                Vector3 m = at + G.Up * (b.y > at.y + 1f ? 1f : 0.45f), q = G.Clamp(m, a, b); q.y = m.y; float now = G.Dist(m, q);
                if (now < r) { Vector3 o = new Vector3(was.x, m.y, was.z), e = G.Clamp(o, a, b); e.y = o.y; if (now <= G.Dist(o, e)) return false; }
            }
            return true;
        }

        /// Nobody gets up in the middle of a crate: the nearest spot there is room, on the same floor.
        Vector3 Beside(Foe f, Vector3 at)
        {
            for (int r = 0; r < 9; r++) for (int k = 0; k < (r == 0 ? 1 : 12); k++)
            {
                Vector3 d = new Basis(G.Up, k * 0.5236f) * G.Forward, q = at + d * (r * 0.3f);
                if (Room(q, f.radius, f.tall, q) && Mathf.Abs(world.FloorBelow(q + G.Up * 0.8f) - at.y) < 0.3f && (r == 0 || !world.Raycast(at + G.Up, d, r * 0.3f + f.radius))) return q;
            }
            return at;
        }

        void Crowd()
        {
            for (int i = 0; i < foes.Count; i++)
            {
                Foe f = foes[i]; if (!f.Up || f.Flies) continue;
                Vector3 d = f.pos - head; d.y = 0f; float l = G.Len(d), least = f.radius + 0.40f;      // they give way to you, you never to them
                if (l < least && Mathf.Abs(f.pos.y - _posWas.y) < 1.6f) Walk(f, (l > 0.01f ? d / l : f.Ahead * -1f) * Mathf.Min(least - l, 0.12f));
                for (int k = i + 1; k < foes.Count; k++)
                {
                    Foe e = foes[k]; if (!e.Up || e.Flies) continue;
                    d = f.pos - e.pos; d.y = 0f; l = G.Len(d); least = f.radius + e.radius + 0.12f;
                    if (l < least && l > 0.01f && Mathf.Abs(f.pos.y - e.pos.y) < 1.5f) { Vector3 m = d / l * Mathf.Min((least - l) * 0.5f, 0.05f); if (f.bound <= 0f) Walk(f, m); if (e.bound <= 0f) Walk(e, m * -1f); }
                }
            }
        }

        void Hover(Foe f, float dt, Trait w)
        {
            Vector3 goal;
            if (f.mood == Mood.Stand) goal = f.floorAt != Vector3.zero ? f.floorAt : (f.floorAt = f.pos);
            else
            {
                float a = f.id * 2.1f + f.t * 0.25f; Vector3 off = new Basis(G.Up, Mathf.Sin(a) * 0.9f) * _front * (hops >= LEADS ? 2.6f : Mathf.Lerp(w.near, w.far, 0.35f));
                goal = head + off + G.Up * (1.1f + 0.7f * Mathf.Sin(a * 1.7f)) + _drift / Mathf.Max(dt, 1e-3f) * 0.15f;
            }
            Vector3 want = G.Limit((goal - f.pos) * 2.2f, w.pace + G.Len(_drift) / Mathf.Max(dt, 1e-3f));
            float sp = G.Len(f.vel); if (sp > 1f && world.Raycast(f.pos, f.vel / sp, sp * 0.4f + 0.6f)) want += world.hitN * 9f + G.Up * 3f;
            if (f.mood != Mood.Reel) f.vel = Vector3.MoveTowards(f.vel, want, 34f * dt); else f.vel *= Mathf.Exp(-3f * dt);
            f.pos += f.vel * dt; Free(f, 0.38f, out _);
        }

        /// Push a ball out of whatever it went into. True when it touched something, with how hard in knock.
        bool Free(Body b, float r, out float knock)
        {
            knock = 0f; bool hit = false; Vector3 lift = b.Middle - b.pos; world.Near(b.pos + lift, r, _ids);
            foreach (int id in _ids)
            {
                Vector3 m = b.pos + lift, q = G.Clamp(m, world.lo[id], world.hi[id]), d = m - q; float l = G.Len(d); if (l >= r) continue;
                Vector3 n = l > 1e-4f ? d / l : SolidWorld.FaceOf(m, world.lo[id], world.hi[id]);
                b.pos += l > 1e-4f ? n * (r - l) : n * (r + Mathf.Abs(n.x + n.y + n.z > 0f ? G.Dot(world.hi[id] - m, n) : G.Dot(world.lo[id] - m, n)));
                float into = -G.Dot(b.vel, n); if (into > 0f) { b.vel += n * into; if (into > knock) { knock = into; _wall = n; } }
                hit = true;
            }
            return hit;
        }
        Vector3 _wall;

        // --- being knocked about ---------------------------------------------------------------------------------------------

        void End(Foe f, Fate how) { f.fate = how; f.vel = Vector3.zero; f.Turn(Mood.Out); Drop(f); Tell(how == Fate.Stuck ? Hit.Stuck : how == Fate.Hanging ? Hit.Caught : Hit.Out, f.Middle, 1f, f); }

        /// Webs let go of somebody who is done.
        void Drop(Body b) { for (int i = 0; i < 2; i++) if (on[i] == b) { lines[i].Release(); on[i] = null; } }

        /// Off their feet. by: the joint that is pulled goes first, the rest is dragged along.
        void Launch(Foe f, Vector3 v, int by = -1) { f.vel = v; if (f.body != null) f.body.tone = f.beaten ? 0.7f : 1f; f.by = by; f.settle = 0f; if (f.Flies) f.pos += G.Up * 0.04f; f.ground = false; f.Turn(Mood.Air); }

        /// His balance is gone. Whatever speed his body has it keeps, and the push comes on top: head first, the feet stay behind.
        void Topple(Foe f, Vector3 push, int by = Flesh.HEAD) { if (f.body == null) { Launch(f, push); return; } f.velWas = f.body.Vel; Launch(f, f.velWas + push, by); }

        /// Back up, from wherever the body lies.
        void Rise(Foe f, Mood m)
        {
            if (f.body != null)
            {
                Vector3 at = f.body.Middle; float y = world.FloorBelow(at + G.Up * 0.5f); f.pos = f.was = at.y - y < 1.3f * f.Scale ? new Vector3(at.x, y, at.z) : f.floorAt; if (pure && !f.beaten) f.pos = f.was = Beside(f, f.pos);
                f.body.Limp(); f.body.stuck = false; f.body.ropeLen = -1f; f.rise = f.rose = f.stride = 0f; f.alone = false; f.home = f.pos.y; f.floorAt = f.pos; f.body.Lie(f.pos);
            }
            f.hot = false; f.vel = Vector3.zero; f.cool = Mathf.Max(f.cool, 0.6f); f.Turn(m);
        }

        const float LEAN = 0.38f, STEP = 2.6f, AHEAD = 0.11f;          // metres his weight can be off his feet; m/s he steps after it; seconds he feels it coming
        /// Everybody's bones, one frame on.
        void Bodies(float dt)
        {
            foreach (Foe f in foes)
            {
                Flesh b = f.body; if (b == null) continue; if (f.act != null) { Acts(f, b); continue; } if (f.comes > 0f) Arrive(f, b, dt); if (f == up) { b.tied = b.roped = false; b.light = 0.3f; f.stance.Aim(f, dt, b.goal); b.Step(dt, world, true, 5f, 0f); f.velWas = b.Vel; continue; }
                for (int i = 0; i < 2; i++) b.near[i] = _seen[i] && grip[i] != f && G.Dist(_hands[i], b.Middle) < 0.75f * f.Scale;
                b.tied = b.roped = f.bound > 0f; b.busy = Real(f) && f.Attacking; b.posed = f.opening != Opening.None;
                if (f.Up)
                {
                    f.rise = Mathf.Min(1f, f.rise + dt / (free ? GETS_UP : 1.1f)); f.stance.Aim(f, dt, b.goal); if (f.rise < 1f) b.Lead(f.pos, G.Smooth(f.rose, 1f, f.rise)); if (f.grabbed > 0f && !f.heavy && f.bound <= 0f && f.stun <= 0f && (grip[0] == f || grip[1] == f)) Wriggle(f, b); b.Step(dt, world, true, f.heavy ? 3f : f.grabbed > 0f ? 0.4f : f.opening != Opening.None ? RECOVERS : 2.6f, 0f, _stop > 0f); f.velWas = b.Vel;
                    // Balance. The body leads and the feet step after it, as fast as feet go. Further out than that, or on its way there, and he falls.
                    Vector3 off = b.Middle - b.Goal; off.y = 0f; b.pushed *= Mathf.Exp(-6f * dt); Vector3 lean = off + new Vector3(b.pushed.x, 0, b.pushed.z) * AHEAD;          // a step, a stop or a blow of his own never throws him, only what somebody else does
                    if (G.Len(off) > 0.05f && f.bound <= 0f && f.rise >= 1f) Walk(f, G.Limit(off * (1f - Mathf.Exp(-7f * dt)), STEP * dt));
                    float least = f.heavy ? 0.60f : LEAN * f.Scale * (0.75f + 0.25f * Mathf.Clamp01(f.health / f.can.health)); if (free && f.struck > 0f) least += FIRMER; bool pulled = false;
                    for (int i = 0; i < 2; i++) if (b.held[i] >= 0 && !f.heavy) pulled |= G.Dist(b.hand[i], b.goal[b.held[i]]) > 0.42f;
                    if (f.rise >= 1f && (G.Len(lean) > least && f.bound <= 0f || pulled)) if (free && !pulled && !f.beaten && Brink(f, lean)) Teeter(b, lean); else { trace?.Invoke($"falls: {(pulled ? "pulled over" : "off balance")}, weight {G.Len(off):0.00} m out, {G.Len(lean):0.00} of {least:0.00} with its speed, {f.mood} for {f.t:0.00} s"); Topple(f, Vector3.zero); }
                    continue;
                }
                b.light = f.pinned > 0f ? 0.2f : 1f;
                if (f.juggle > 0f && f.mood == Mood.Air && f.grabbed <= 0f)                        // up for a combo: they hang there in front of you
                {
                    Vector3 to = b.Middle - head; to.y = 0f; float away = G.Len(to);
                    if (away < 2.3f) { b.light = 0.42f; to = G.Norm(to) * (0.85f - away) * 3f; float k = G.Ease(dt, 9f); f.vel = new Vector3(Mathf.Lerp(f.vel.x, to.x, k), f.vel.y > 0f && b.Middle.y > head.y - 0.15f ? Mathf.Lerp(f.vel.y, 0f, k) : f.vel.y, Mathf.Lerp(f.vel.z, to.z, k)); }      // and never over your head
                }
                Vector3 dv = f.vel - f.velWas; if (G.Dot(dv, dv) > 1e-4f && f.mood != Mood.Out) b.Shove(dv, f.by);
                b.claws = f.grabbed > 0f && !f.beaten && f.bound <= 0f && f.stun <= 0f; if (b.claws) b.claw = b.hand[grip[0] == f ? 0 : 1];
                b.flail = b.claws ? 1f : f.mood == Mood.Air && !f.beaten && !b.touching ? 0.45f * G.Smooth(0.9f, 1.8f, b.Middle.y - world.FloorBelow(b.Middle + G.Up * 0.3f)) : 0f; float knock = b.Step(dt, world, false, 0f, b.tone = Mathf.MoveTowards(b.tone, !f.beaten && f.mood != Mood.Out ? 1f : b.touching && G.Len(b.Vel) < 1.5f ? 0f : 0.3f, dt * (b.touching ? 2f : 0.9f))); f.vel = f.velWas = b.Vel; Vector3 m = b.Middle; float y = world.FloorBelow(m + G.Up * 0.3f);
                f.pos = f.mood == Mood.Down && m.y - y < 1.2f ? new Vector3(m.x, y, m.z) : m - G.Up * (0.95f * f.Scale); if (b.ropeLen >= 0f) b.ropeLen = Mathf.MoveTowards(b.ropeLen, Mathf.Min(b.ropeLen, 4.5f), 5f * dt);
                if (dt <= 0f || b.stuck || b.ropeLen >= 0f) continue;
                if (!Caught(f, b, m) && f.mood != Mood.Out) Fallen(f, b, knock, m, y, dt);
            }
        }

        /// Nobody falls to the street here, awake or not: a line catches them first.
        bool Caught(Foe f, Flesh b, Vector3 m)
        {
            if (Back(f, m)) return true; if (f.vel.y >= 0f || m.y > f.home - 4f || f.grabbed > 0f) return false;
            // Tied to the edge they went over.
            Vector3 edge = f.floorAt, way = m - edge; way.y = 0f; float far = G.Len(way); way = G.Norm(way);
            for (float q = 0.25f; q < far; q += 0.25f) { Vector3 e = f.floorAt + way * q; if (Mathf.Abs(world.FloorBelow(new Vector3(e.x, f.home + 1.2f, e.z)) - f.home) > 1.4f) break; edge = e; }
            f.hangFrom = new Vector3(edge.x, f.home + 0.15f, edge.z) + way * 0.2f; b.rope = f.hangFrom; b.ropeLen = G.Dist(f.hangFrom, (b.p[Flesh.SHO] + b.p[Flesh.SHO + 1]) * 0.5f) + 0.3f; End(f, Fate.Hanging); return true;
        }

        void Fallen(Foe f, Flesh b, float knock, Vector3 m, float y, float dt)
        {
            bool side = b.wall.y < 0.6f;
            if ((knock > 1.5f || f.pinned > 0f && knock > 1.2f) && side && f.mood == Mood.Air && !f.heavy && f.grabbed <= 0f && f.Web >= 0.5f) { f.from = b.wall; b.stuck = true; End(f, Fate.Stuck); return; }      // web and wall: that is that
            if (knock > (side ? 3.5f : 8.5f) && f.slammed <= 0f) { f.slammed = 0.4f; f.health -= f.hot && !f.heavy && !pure ? 999f : knock * (side ? pure ? 6f : 3f : 4f); Tell(Hit.Slam, m, Mathf.Clamp01(knock / 15f), f); if (f.smash) { f.smash = false; Shake(f, m, 3.2f); } }
            if ((Lone(f) || pure && (f == _blown || f.comes > 0f)) && !f.beaten) f.health = Mathf.Max(1f, f.health); if (f.health <= 0f) f.beaten = true;
            float speed = G.Len(f.vel);
            if (!f.alone && (speed > 5f || (f.hot && speed > 3f))) foreach (Foe e in foes)                 // into somebody else: both go down
                if (e != f && e.Up && e.kicked <= 0f)
                {
                    float near = float.PositiveInfinity; Vector3 at = m; for (int k = 0; k < Flesh.N; k++) { Vector3 q = G.OnSegment(b.p[k], e.pos + G.Up * 0.2f, e.pos + G.Up * (e.tall - 0.2f)); float d = G.Dist(q, b.p[k]); if (d < near) { near = d; at = q; } }
                    if (near > e.radius + 0.10f) continue;
                    e.kicked = 0.6f; Vector3 v = f.vel; Tell(Hit.Kick, at, 0.6f, e); Harm(e, 24f, v * (e.heavy ? 0.5f : 0.9f) + G.Up * 1.5f, -1, at); f.vel *= 0.5f; if (f.hot && !f.heavy) { f.health = 0f; f.beaten = true; } break;          // a slam, a wall or a friend: that ends it for whoever you sent
                }
            if (f.mood != Mood.Air) return;
            f.settle = b.asleep || (b.touching && speed < 2.6f && (m.y - y < 0.75f * f.Scale || f.t > 2f)) ? f.settle + dt : 0f;          // draped over an edge there is no floor right below
            if (f.settle > 0.10f && f.grabbed <= 0f) { if (f.smash && !f.heavy) { f.health = 0f; f.beaten = true; Tell(Hit.Slam, m, 1f, f); Shake(f, m, 3.2f); } f.smash = false; f.home = y; f.floorAt = new Vector3(m.x, y, m.z); f.hot = false; if (f.bound > 0f && pins && !f.heavy) { f.beaten = true; End(f, Fate.Lying); } else f.Turn(Mood.Down); }
        }

        /// Hurt somebody and shove them. The bigger the shove the further they go.
        public void Harm(Foe f, float much, Vector3 push, int hand = -1, Vector3? at = null, Vector3? blow = null)
        {
            bool fist = hand >= 0; float hard = G.Len(push);
            f.body?.Hit(at ?? f.Middle, (blow ?? push) * (f.Up ? 0.9f : 2.6f), Mathf.Clamp01(0.45f + hard * 0.1f));
            if (f.mood == Mood.Out) return;
            if (f.heavy && f.gear && f.health < f.can.health * 0.5f) Bare(f, push);
            if (f.open > 0f || (f.mood == Mood.Air && !fist)) much *= fist ? 1.6f : pure ? 1.2f : 2f;
            bool steady = f.heavy && f.Up && f.open <= 0f && f.bound <= 0f; if (steady) { much *= fist ? wits ? 0.3f : 0.7f : 0.35f; push *= 0.2f; }
            if (f == up) { f.health = Mathf.Max(1f, f.health - much); f.struck = 1f; return; }                        // what ends it is the floor
            if (f.bound > 0f && !steady) much *= 1.25f;
            f.health -= much; if (Lone(f)) f.health = Mathf.Max(1f, f.health); if (f.health < 1f) { f.health = 0f; f.beaten = true; }
            if (f.bound > 0f && f.Up && !f.beaten && (fist || f.heavy)) { f.struck = 1f; return; }                      // stuck fast: they rock, and stand there for the next one
            if (fist && !f.Flies)
            {
                f.struck = 1f; if (!f.Up) return; push = Vector3.zero;          // your feet at the end of a web: he is rocked, and right in front of you
            }
            if (f.beaten && G.Len(push) < 4.5f) { Vector3 d = f.Middle - head; d.y = 0f; push = G.Norm(d) * 4.5f + G.Up * 2.5f; }
            if (f.beaten || (G.Len(push) > 6.5f && !f.heavy) || f.mood == Mood.Air || (f.Flies && G.Len(push) > 6f)) { if (f.Up && !f.Flies && push.y <= 4f) Topple(f, push * 0.6f); else Launch(f, push); return; }
            if (f.mood == Mood.Down) return;
            if (steady && (f.Attacking || wits)) return;                                  // you do not stop somebody this big with a tap: he hits back right through it
            f.vel = f.Flies ? new Vector3(push.x, 0, push.z) : Vector3.zero; f.Turn(Mood.Reel); f.cool = Mathf.Max(f.cool, 0.5f);
        }

        void Tumble(Foe f, float dt)
        {
            float sole = f.Flies ? BOX + 0.02f : 0f;          // a drone comes down on its belly
            int n = Mathf.Clamp(Mathf.CeilToInt(G.Len(f.vel) * dt / 0.15f), 1, 12); float h = dt / n; f.spin += G.Flat(f.vel) * dt;
            for (int k = 0; k < n; k++)
            {
                f.vel.y -= T.GRAVITY * h; float fall = -f.vel.y; f.pos += f.vel * h;
                float y = world.FloorBelow(f.pos + G.Up * 0.75f);
                if (f.pos.y - sole <= y && fall >= 0f)
                {
                    f.pos.y = y + sole; f.vel = new Vector3(f.vel.x * 0.45f, 0, f.vel.z * 0.45f); f.home = y; f.floorAt = f.pos;
                    if (fall > 8.5f) { f.health -= fall * 4f; Tell(Hit.Slam, f.pos, Mathf.Clamp01(fall / 16f), f); }
                    if (f.health <= 0f || f.Flies) f.beaten = true;
                    f.Turn(Mood.Down); return;
                }
                if (Free(f, BOX, out float knock) && knock > 4f)
                {
                    if (!f.heavy && f.Web >= 0.5f) { f.from = _wall; End(f, Fate.Stuck); return; }        // web and wall: that is that
                    if (knock > 6f) { f.health -= knock * 3f; Tell(Hit.Slam, f.Middle, Mathf.Clamp01(knock / 14f), f); if (f.health <= 0f) f.beaten = true; }
                    f.vel += _wall * (knock * 0.25f);
                }
                foreach (Foe e in foes)                                                   // into somebody else
                    if (e != f && e.Up && e.kicked <= 0f && G.Len(f.vel) > 5f && G.Dist(e.Middle, f.Middle) < 0.75f + e.radius * 0.5f) { e.kicked = 0.6f; Vector3 v = f.vel; Harm(e, 24f, v * 0.5f + G.Up * 2f); f.vel *= 0.5f; Tell(Hit.Kick, e.Middle, 0.6f, e); }
                // Nobody falls to the street here: a line catches them first.
                if (f.vel.y < 0f && f.pos.y < f.home - 5f) { f.hangFrom = new Vector3(f.floorAt.x, f.home, f.floorAt.z); if (f.Flies) { f.beaten = true; f.home = -999f; continue; } End(f, Fate.Hanging); return; }
            }
        }

        /// You are as solid as they are. Where a fist meets somebody they give, as fast as flesh does, and for the rest the fist stops: palm is the hand you see.
        /// In real time, whatever time does to them, so it holds in slow motion and in the blink after a hit.
        void Solid(float dt, Swinger p, Controls c)
        {
            for (int i = 0; i < 2; i++)
            {
                bool full = hold[i] != null; Vector3 at = p.pos + (full ? _at[i] : c.hands[i].pos), was = palm[i] + _drift, q = was; bool met = false;
                if (grip[i] != null) { palm[i] = G.Dist(_load[i], at) < 0.31f ? _load[i] : at; continue; } if (p.grabbing[i] || G.Dist(q, at) > 0.6f) { palm[i] = at; continue; }          // what you hold holds you back
                float len = 0f, thick = 0f; Vector3 axis = Vector3.zero; if (hold[i] != null) { Size(hold[i], out len, out thick, out _); axis = Out(i); }
                float speed = G.Len(full ? _go[i] : c.hands[i].vel); int n = Mathf.Clamp(Mathf.CeilToInt(G.Dist(q, at) / 0.03f), 1, 20); float step = G.Dist(q, at) / n, h = dt / n;
                foreach (Foe f in foes)
                {
                    if (f.act != null || G.Dist(at, f.Middle) > 1.3f * f.Scale + len) continue;
                    Vector3 off = Vector3.zero; if (f.body != null && f.Up) { off = f.body.Middle - f.body.Goal; off.y = 0f; }
                    // A hand alone never pushes anybody off their feet: past a point it just stops.
                    float soft = f.heavy ? 0.25f : 1f, head = Mathf.Max(1.5f, 0.8f * speed) * soft * h, trunk = G.Len(off) > 0.24f * f.Scale ? 0f : Mathf.Max(2.2f, 0.45f * speed) * soft * h;
                    q = was; bool hit = false;
                    for (int k = 0; k < n; k++)
                    {
                        q = Vector3.MoveTowards(q, at, step);
                        if (f.Flies) { Vector3 d = q - f.pos; float l = G.Len(d); if (l < 0.24f && l > 1e-4f) { q = f.pos + d * (0.24f / l); hit = true; } continue; }
                        if (f.kind == FoeKind.Shield && f.gear && f.Up)
                        {
                            Vector3 d = q - f.body.p[Flesh.FIST]; float deep = G.Dot(d, f.Ahead); if (Mathf.Abs(G.Dot(d, f.Side)) < 0.33f && Mathf.Abs(d.y) < 0.52f && deep < 0.09f + KNUCKLE && deep > -0.10f) { q += f.Ahead * (0.09f + KNUCKLE - deep); hit = true; }
                        }
                        int spare = Real(f) && f.mood == Mood.Strike ? Arm(f) : f.opening != Opening.None && _hitT[i] < CLEARS ? 2 : -1; hit |= f.body.Meet(ref q, Mathf.Max(KNUCKLE, len > 0f ? 0f : thick), head, trunk, spare); for (int z = 1; z <= 3 && len > 0f; z++) { Vector3 w = q + axis * (len * z / 3f), w0 = w; if (f.body.Meet(ref w, thick, head, trunk, spare)) { q += w - w0; hit = true; } }          // and what sticks out of it
                    }
                    if (hit) { met = true; break; }
                }
                if (!met) q = at + Vector3.MoveTowards(was - at, Vector3.zero, 6f * dt + G.Dist(at, _fist[i] + _drift));       // back to where your hand really is, not in one jump
                palm[i] = G.Dist(q, at) > 0.5f ? at : q; if (full && met && dt > 0f) { _at[i] = palm[i] - p.pos; _go[i] = G.Limit(_go[i] + (palm[i] - at) / dt, G.Len(_go[i])); }
            }
            for (int i = 0; i < 2; i++) Carry(i, p);
        }
        public readonly Vector3[] palm = new Vector3[2]; readonly Vector3[] _way = new Vector3[2]; const float KNUCKLE = 0.05f;

        void Fists(float dt, Swinger p, Controls c)
        {
            for (int i = 0; i < 2; i++)
            {
                HandInput h = c.hands[i]; Vector3 at = p.pos + h.pos, a = _fist[i] + _drift; _rest[i] -= dt; _hands[i] = at; _seen[i] = true;
                if (hold[i] != null) continue; float speed = G.Len(h.vel); if (speed < 1f || G.Dot(h.vel, _way[i]) < -1.5f) _rest[i] = Mathf.Min(_rest[i], 0f);          // drawn back: ready for the next
                if (speed < 1.5f || _rest[i] > 0f || p.grabbing[i] || grip[i] != null) continue; if (Bag is Foe bag) { if (_used[i] != _began[i] && _peak[i] > 2f && G.Flat(bag.Middle - head) < 2.4f) Pummel(i, bag, at, speed); continue; }
                Vector3 way = h.vel / speed;
                foreach (Foe f in foes)
                {
                    if (f.mood == Mood.Out || f.mood == Mood.Down && way.y > -0.3f || G.Dist(at, f.Middle) > 2f * f.Scale + 0.5f) continue;          // on the floor: only from above
                    Vector3 s = f == up ? a : a + (f.pos - f.was); float near = Near(f, s, at, out Part where, out _);
                    if (near > FIST || G.Dot(way, (f.Flies ? f.pos : where == Part.Head ? f.body.p[Flesh.HEAD] : f.body.Middle) - at) < -0.25f) continue;
                    if (G.Dot(way, _way[i]) < -0.3f && (_rest[i] > -0.45f || speed < PUNCH && _rest[i] > -2f)) continue;                          // that is your hand coming back, not another punch; swung back hard it is one
                    float k = Mathf.Clamp01((speed - 1.5f) / 4.5f); _rest[i] = 0.35f; _way[i] = way;
                    if (where != Part.Legs && Bounce(i, f, at, way, k)) break;
                    if (_leap == f && !_poor[i]) _leap = null;
                    Smack(i, f, where, at, way, k, p); break;
                }
                Meant(i, h, p);
                if (_rest[i] <= 0f && _leap == null && Far(i, h, at, way, speed, p, c)) _rest[i] = 0.35f;
            }
        }

        /// How far a line is from the skin of somebody, where that is on them, and where on the line.
        static float Near(Foe f, Vector3 a, Vector3 b, out Part where, out Vector3 at)
        {
            float near = float.PositiveInfinity; Part part = Part.Body; Vector3 on = a;
            void Try(Part q, Vector3 lo, Vector3 hi, float r) { G.Closest(a, b, lo, hi, out Vector3 u, out Vector3 v); float l = G.Dist(u, v) - r; if (l < near) { near = l; part = q; on = u; } }
            if (f.Flies) Try(Part.Body, f.Middle, f.Middle, 0.26f);
            else
            {
                Vector3[] j = f.body.p; float z = f.Scale; Try(Part.Head, j[Flesh.HEAD], j[Flesh.HEAD], 0.13f * z); Try(Part.Body, (j[0] + j[1]) * 0.5f, (j[2] + j[3]) * 0.5f, 0.19f * z);
                for (int q = 0; q < 2; q++) { Try(Part.Legs, j[Flesh.HIP + q], j[Flesh.KNEE + q], 0.09f * z); Try(Part.Legs, j[Flesh.KNEE + q], j[Flesh.FOOT + q], 0.07f * z); Try(Part.Body, j[Flesh.SHO + q], j[Flesh.ELB + q], 0.05f * z); }
            }
            where = part; at = on; return near;
        }

        readonly float[] _brush = new float[2]; public bool sly;          // sly: they may come from where you do not look
        /// A fist lands. k: how hard, 0 to 1. went: how it goes, when that is known already; behind: how much of you is behind it.
        void Smack(int i, Foe f, Part where, Vector3 at, Vector3 way, float k, Swinger p, Swing? went = null, float behind = 0f)
        {
            // Only brushing past them, or an arm on its way back: they feel it, and that is all. It may still become a punch.
            if (went == null && !f.Flies && (_used[i] == _began[i] || !(f.stun > 0f ? _peak[i] > 2.4f : Thrown(i))))
            { _rest[i] = 0f; if (_used[i] == _began[i]) return; _poor[i] = true; if (_clock < _brush[i]) return; _brush[i] = _clock + 0.12f; f.body.Hit(at, way * (0.6f + 1.6f * k), 0.15f); Tell(Hit.Touch, at, k, f, i, way); return; }
            _poor[i] = false; _used[i] = _began[i]; if (_leap == f) _leap = null; k = Mathf.Max(k, Mathf.Clamp01((_peak[i] - 1.5f) / 4.5f) * 0.9f); if (behind <= 0f) behind = Behind(p); _inT = 0f;          // one swing, one hit
            Arcs(i, f, at); Swing how = went ?? (f.Flies ? Swing.Jab : How(i, way, f)); Vector3 flat = new Vector3(way.x, 0, way.z);
            if (f.Flies) { Count(k); Landed(f); Tell(Hit.Punch, at, 0.35f + 0.65f * k, f, i, way, how); Harm(f, 2f * Mathf.Lerp(WEAK, STRONG, k) * behind * _zest, flat * (1.2f + 4f * k), i, at, way * (1.2f + 4f * k)); return; }
            if (f == up)
            {
                Count(k); hits++; Tell(Hit.Punch, at, 0.35f + 0.65f * k, f, i, way, how); Harm(f, Mathf.Lerp(WEAK, STRONG, k) * _zest, flat * (1.2f + 4f * k), i, at, way * (1.2f + 4f * k));
                f.gut = where == Part.Head ? -1f : 1f; f.side = i; f.body.Limp(); f.body.Hit(at, way * ((5f + 7f * k) * Mathf.Clamp(3.6f - 2.8f * G.Flat(f.Middle - head), 0.3f, 1f)), 1f); _knock = G.Limit(_knock + (flat * 0.22f + G.Up * (0.10f * way.y)) * (0.5f + k), 0.28f); _upT = Mathf.Max(_upT, 1.8f); if (pure) { Beat(i, f, where, at, way, p, how); return; } if (hits >= 4 || how == Swing.Over) Smash(f, way, i, p); return;
            }
            if (pure) { Beat(i, f, where, at, way, p, how); return; }
            if (f.Up) Real(i, f, where, at, way, k, behind, how, p); else if (f.mood == Mood.Down) Stomp(i, f, at, way, k, behind, p); else Volley(i, f, at, way, k, behind, how);
        }

        // --- who your fists go for ----------------------------------------------------------------------------------------------

        /// A closed hand points: at whoever it is on, the closer to the middle the better.
        float Points(Foe f) { float most = 0f; for (int i = 0; i < 2; i++) if (_clench[i]) most = Mathf.Max(most, 1f - Mathf.Acos(Mathf.Clamp(G.Dot(G.Norm(f.Middle - _hands[i]), _dir[i]), -1f, 1f)) / 0.35f); return most * 1.8f; }
        /// A fist is made: you mean it, and the mark on them shows it.
        public bool Clenched => _clench[0] || _clench[1]; public bool drill;          // drill: a lesson, the only place that marks where to hit

        /// Whoever you look at, the near ones first, and it stays with them until somebody else is clearly the one you mean.
        void Lock(Swinger p)
        {
            Foe best = null, next_ = To; float least = float.PositiveInfinity; float down = p.grounded ? 3.2f : 9f;          // out of the air you reach further down
            foreach (Foe f in foes)
            {
                if (f.mood == Mood.Out || f.mood == Mood.Stand) continue; Vector3 d = f.Middle - head; float far = G.Flat(d), turn = Mathf.Acos(Mathf.Clamp(G.Dot(G.Norm(new Vector3(d.x, 0, d.z)), _look), -1f, 1f));
                if (far > 16f || d.y > 5f || d.y < -down - 1.8f || turn > (far < 2.5f ? 1.7f : 1.0f)) continue;
                float s = far * 0.35f + turn * 5f - Points(f) + (f.Flies ? 3f : 0f) + (f.Up ? 0f : 1f) - (f == locked ? 1.4f : 0f) - (f == next_ ? 5f : f == mark && beat > 0 && p.grounded && next_ == null ? 2.2f : 0f) + (f == _pairA || f == _pairB || f.beaten ? 9f : 0f) - (pick[0] == f || pick[1] == f ? 0.8f : 0f); if (f == up) s = -99f;
                if (s < least && (far < 2.5f || Sees(f, chest))) { least = s; best = f; }
            }
            locked = best; near = best != null && !best.Flies && G.Flat(best.Middle - head) < (!pure && (combo >= 3 || spark > 0) ? FLOW : LUNGE) && best.pos.y - _posWas.y < 1f && best.pos.y - _posWas.y > -down;
            if (near && (best != _wayTo || _clock - _wayAt > 0.1f)) { _wayTo = best; _wayAt = _clock; _wayFree = Free(best); } near &= _wayFree;          // the mark only shows when you would really get there
        }

        Foe _wayTo; float _wayAt; bool _wayFree;
        /// A floor all the way to them, and nothing in between.
        static readonly float[] _knee = { 0.5f, 0.85f };
        bool Free(Foe f)
        {
            Vector3 d = f.pos - head; d.y = 0f; float far = G.Len(d), stop = f.radius + 0.46f, y = _posWas.y; if (far <= stop) return true; Vector3 dir = d / far, low = head - G.Up * 0.6f, to = f.pos + G.Up * 1f - dir * stop - low; float l = G.Len(to);
            if (l > 0.01f && world.Raycast(low, to / l, l)) return false;
            foreach (float h in _knee) if (world.Raycast(new Vector3(head.x, Mathf.Max(y, f.pos.y) + h, head.z), dir, far - stop)) return false;          // nothing at your hips or knees either: you go through, not over
            for (float q = 0.5f; q < far; q += 0.5f) { float floor = world.FloorBelow(new Vector3(head.x, Mathf.Max(y, f.pos.y) + 0.6f, head.z) + dir * q); if (floor < f.pos.y - 0.45f || floor > Mathf.Max(y, f.pos.y) + 0.45f) return false; }
            return true;
        }

        /// You swing at somebody a few steps away: your legs do the rest, and the fist lands when you get there.
        bool Far(int i, HandInput h, Vector3 at, Vector3 way, float speed, Swinger p, Controls c)
        {
            Foe f = locked; if (f == null || !near || !f.Up || speed < 2.5f || !p.grounded && (_drop || p.pos.y - f.pos.y > 9f) || p.perch != null || p.dash > 0f || p.hover > 0f || _strike != null || p.Holding) return false;
            // A fist is a squeezed controller: a web that has only just gone out to them does not hold you back, one on a building does.
            for (int k = 0; k < 2; k++) if (grip[k] != null || p.lines[k].state == LineState.Attached && !(k == i && _tap[k] < 0.3f) || lines[k].state != LineState.Idle && (on[k] != f || speed < 4.2f) && !(on[k] is Foe a && a.act != null)) return false;
            Vector3 d = f.pos - head; d.y = 0f; float far = G.Len(d), stop = f.radius + Berth; Vector3 dir = d / Mathf.Max(far, 0.01f), flat = G.Norm(new Vector3(way.x, 0, way.z)); bool under = way.y > 0.7f, air = !p.grounded; Vector3 aim = air ? G.Norm(f.Middle - head) : dir; Vector3 went = Went(i, 0.2f), side = new Vector3(-dir.z, 0, dir.x);
            bool round = !under && !air && G.Dot(went, dir) > G.Len(went) * -0.25f && Through(at - head, went, side) && (Mathf.Abs(G.Dot(went, side)) > 0.28f || went.y < -0.28f); if (!under && !air && !round && G.Flat(way) < 0.4f) return false;          // round: a hook or one from above, as it goes through the middle
            if (far < stop + 0.14f && !(air && p.pos.y - f.pos.y > OVER_HIM + 0.4f) || !under && !round && (air ? G.Dot(way, aim) < 0.60f : G.Dot(flat, dir) < 0.70f)) return false; float arm = G.Dot(at - p.pos - c.head, aim), swung = under ? went.y : round ? G.Len(went) : G.Dot(went, aim);          // out of the air you punch down at him
            bool soon = pure && !round && !under;          // straight at him: go as soon as it is clear that this is a punch
            if (speed < PUNCH || arm < (soon ? 0.20f : under ? 0.28f : 0.36f) || swung < (soon ? 0.12f : 0.26f)) { if (trace != null && _clock - _toldAt > 0.4f) { _toldAt = _clock; trace($"no lunge: {speed:0.0} m/s, arm {arm:0.00} m out, went {swung:0.00} m{(under ? ", upwards" : "")}"); } return false; }          // a real punch: hard, at them, and with your arm behind it. Reaching, aiming and running arms do nothing
            if (!Free(f)) { trace?.Invoke("no lunge: something in the way"); return false; }
            for (int k = 0; k < 2; k++) if (lines[k].state != LineState.Idle) { lines[k].Release(); on[k] = null; }
            if (p.lines[i].state != LineState.Idle) { p.lines[i].Release(); _mine[i] = true; }          // squeezed a moment before the punch
            float takes = Mathf.Max(0.55f, far / T.DASH_SPEED + 0.30f), ease = pure ? Mathf.Clamp(Mathf.Log(Mathf.Max(1f, (far - stop) / 0.28f)) / (0.10f + 0.012f * far), 6f, 20f) : 12f;          // the fist lands a tenth of a second after you go, or it feels late
            _in = Behind(p); _inT = _clock + takes + 0.15f; Vector3 to = f.pos - dir * stop; p.Dash(new Vector3(to.x - c.head.x, air ? f.pos.y + OVER_HIM : Mathf.Max(f.pos.y, p.pos.y) + 0.03f, to.z - c.head.z), takes, ease, pure ? 60f : T.DASH_SPEED); _wentAt = _clock; _leap = f; _leapT = takes; _leapHand = i; _leapK = Mathf.Clamp01((speed - 1.5f) / 4.5f); _leapUp = under; _leapHow = How(i, way, f);
            if (!f.Attacking && f.bound <= 0f && !(wits && f.heavy)) { f.cool = Mathf.Max(f.cool, takes + 0.2f); f.vel = Vector3.zero; f.Turn(Mood.Rest); } Tell(Hit.Lunge, f.Middle, Mathf.Clamp01(far / LUNGE), f, i, dir);
            trace?.Invoke($"lunge from {far:0.0} m: {speed:0.0} m/s, arm {G.Dot(at - p.pos - c.head, dir):0.00} m out, went {G.Dot(Went(i, 0.2f), dir):0.00} m");
            if (!pure && !Guarded(f, head)) { Take(f); _string = STRING; } return true;
        }

        /// On its way through the middle of him, or just past it.
        static bool Through(Vector3 at, Vector3 went, Vector3 side) { float x = G.Dot(at, side) * (G.Dot(went, side) < 0f ? -1f : 1f); return x > -0.14f && x < 0.30f; }

        void Leap(float dt, Swinger p, Controls c)
        {
            if (_leap == null) return; Foe f = _leap; _leapT -= dt; _leapK = Mathf.Max(_leapK, Mathf.Clamp01((G.Len(c.hands[_leapHand].vel) - 1.5f) / 4.5f)); float far = G.Flat(f.Middle - head);
            if (f.mood == Mood.Out || !f.Up || _leapT <= 0f || p.dash <= 0f && far > f.radius + 1.0f) { _leap = null; return; }
            if (far > f.radius + Berth + 0.28f && p.dash > 0f) { Vector3 on = f.pos - head; on.y = 0f; on = f.pos - G.Norm(on) * (f.radius + Berth); p.dashTo = new Vector3(on.x - c.head.x, p.dashTo.y, on.z - c.head.z); return; }          // wherever they have got to by now
            _leap = null; Part q = _leapUp || Goes(_leapHand, f, p.pos + c.hands[_leapHand].pos) > f.body.p[Flesh.HEAD].y - 0.26f ? Part.Head : Part.Body; Vector3 to = f.body.p[Flesh.HEAD]; if (q == Part.Body) to = f.body.Middle + G.Up * 0.12f; Vector3 dir = to - head; dir.y = 0f; dir = G.Norm(dir);
            _rest[_leapHand] = 0.30f; Vector3 way = _leapUp ? G.Norm(dir * 0.3f + G.Up) : G.Norm(dir + G.Up * 0.05f); _way[_leapHand] = way;
            if (Bounce(_leapHand, f, head, dir, 0.8f)) return;
            Smack(_leapHand, f, q, to - dir * 0.1f, way, Mathf.Max(_leapK, 0.45f), p, _leapHow, _in);
        }
        float _toldAt, _wentAt = -9f; Foe _leap; float _leapT, _leapK; int _leapHand; bool _leapUp; Swing _leapHow;

        // --- up in the air, the two of you ----------------------------------------------------------------------------------------

        /// You go up with him, high over the roof, and there you hang face to face.
        void TakeUp(Foe f, Vector3 at, float k, int hand, Swinger p)
        {
            float top = pure ? 5f : HIGH; float Room(Vector3 from) => world.Raycast(from, G.Up, top + 2f) ? world.hitT - 1.2f : top;          // pure: no higher than you can still see him land
            float high = Mathf.Min(top, Mathf.Min(Room(head), Room(f.Middle + G.Up * 0.8f))); if (high < 0.8f) { Launch(f, G.Up * 2f); f.juggle = 1.5f; return; }
            foreach (SwingLine l in lines) l.Release(); on[0] = on[1] = null; f.body.held[0] = f.body.held[1] = -1; if (grip[0] == f) grip[0] = null; if (grip[1] == f) grip[1] = null;
            up = f; hits = 0; _apart = 0f; f.bound = 0f; f.tied = false; f.hot = false; f.juggle = 0f; f.floorAt = f.pos; f.vel = Vector3.zero; f.Turn(Mood.Air); f.health = Mathf.Max(f.health, 1f); f.beaten = false; _knock = Vector3.zero;          // what ends it is the floor
            _upT = 3.2f; _upAge = 0f; _upWay = f.pos - head; _upWay.y = 0f; _upWay = G.Norm(_upWay);
            p.dash = 0f; p.grounded = false; p.perch = null; p.hoverAt = p.pos + G.Up * high; p.hover = 0.2f; Tell(Hit.Launch, at, k, f, hand, G.Up); if (pure) { _tune = ""; _note = 0; _string = WAITS; if (beat == 0) beat = 1; Ask(_lastHand); }
        }

        /// They stay right in front of you, wherever you and time go.
        void Aloft(float dt, float real, Swinger p)
        {
            if (_drop && p.grounded) { _drop = false; Shake(null, p.pos, 4f); }
            if (_drop && (p.lines[0].state == LineState.Attached || p.lines[1].state == LineState.Attached)) _drop = false;
            Foe f = up; if (f == null) { _apart = 0f; return; } if (_apart > 0f && (due != Swing.Web && _clock - _blownAt > 0.3f || ask > 1.8f)) { _apart = 0f; if (due == Swing.Web) Ask(_lastHand); } _upT -= dt; _upAge += dt;
            if (f.mood == Mood.Out || _upT <= 0f || p.lines[0].state == LineState.Attached || p.lines[1].state == LineState.Attached || p.Holding) { up = null; p.hover = 0f; if (f.mood == Mood.Air) { f.velWas = f.body.Vel; f.body.Limp(); Launch(f, G.Up * 0.5f); } return; }
            p.hover = 0.2f; p.vaulting = 0f; float turn = G.Dot(_upWay, _look); if (turn < 0.8f) _upWay = G.Norm(G.Lerp(_upWay, _look, G.Ease(real, 3f)));
            _knock *= Mathf.Exp(-5f * dt); Vector3 was = f.pos, with = head - _headWas, want = head + _upWay * (0.84f + _apart) + _knock - G.Up * (1.52f * f.Scale); f.pos += with; f.pos += (want - f.pos) * G.Ease(dt, 10f); f.body.Carry(f.pos - was); f.yaw = Mathf.Atan2(_upWay.x, _upWay.z); f.vel = Vector3.zero; f.rise = 1f; f.floorAt = G.Dist(f.floorAt, f.pos) > 40f ? f.pos : f.floorAt;
        }

        /// The fourth: down they go, and you after them.
        void Smash(Foe f, Vector3 way, int hand, Swinger p)
        {
            up = null; f.body.Limp(); f.velWas = f.body.Vel; f.hot = f.smash = true; f.alone = pure;
            f.home = f.floorAt.y; Launch(f, new Vector3(way.x, 0, way.z) * 2.5f - G.Up * 27f); f.hot = true;
            p.hover = 0f; p.vel = _upWay * 1.2f - G.Up * 7f; _drop = true; _stop = 0.12f; slow = Mathf.Max(slow, 0.25f); Tell(Hit.Smash, f.Middle, 1f, f, hand, G.Up * -1f);
        }

        /// Something hits the floor hard enough to knock over whoever stands around it.
        /// Off their feet, not off the roof.
        void Shake(Foe but, Vector3 at, float wide)
        {
            float y = world.FloorBelow(at + G.Up * 0.5f); if (at.y - y > 2f) return; at.y = y; Tell(Hit.Ground, at, but != null ? 1f : 0.7f, but);
            foreach (Foe e in foes) { if (e == but || !e.Up || e.Flies || e.heavy || e.kicked > 0f) continue; Vector3 d = e.pos - at; if (Mathf.Abs(d.y) > 1f) continue; d.y = 0f; float l = G.Len(d); if (l > wide) continue; e.kicked = 0.6f;
                if (pure) { if (l < wide * 0.6f && e.bound <= 0f && e.stun <= 0f && e.rise >= 1f && !e.Attacking) { e.vel = G.Norm(d) * 2.2f; e.Turn(Mood.Reel); e.cool = Mathf.Max(e.cool, 0.5f); } continue; }          // the new rules: they jump back from it, and stay on their feet
                Harm(e, pure ? Mathf.Min(8f, e.health - 1f) : 18f, G.Norm(d) * 2.4f + G.Up * 4.4f, -1, e.pos + G.Up * 0.4f); if (e.Up) Launch(e, G.Norm(d) * 2.4f + G.Up * 4.4f); }
        }
        Vector3 _upWay, _knock; float _upT, _upAge; bool _drop;

        /// Something they had on them flies off.
        void Shed(Foe f, Vector3 at, float size, Vector3 vel, bool hot) { f.gear = false; things.Add(new Thing { pos = at, was = at, radius = size, tall = 0.3f, look = 10 + (int)f.kind, vel = vel, hot = hot }); }

        /// Half way through, the big one loses its helmet.
        void Bare(Foe f, Vector3 push)
        {
            Shed(f, f.At(Part.Head) + G.Up * 0.15f, 0.2f, G.Norm(push + f.Side) * 3f + G.Up * 4.5f, false); Tell(Hit.Clang, f.At(Part.Head), 1f, f);
        }

        // --- web bullets --------------------------------------------------------------------------------------------------------

        void Pellets(float dt)
        {
            for (int q = pellets.Count - 1; q >= 0; q--)
            {
                Pellet b = pellets[q]; if (b.foe == null) { if (Stray(ref b, dt)) pellets.RemoveAt(q); else pellets[q] = b; continue; }
                Foe f = b.foe; b.age += dt; b.was = b.pos; if (f.mood == Mood.Out || !foes.Contains(f) || b.age > 1.5f) { pellets.RemoveAt(q); continue; }
                Vector3 to = f.Flies ? f.pos : f.body.p[b.joint], d = to - b.pos; float l = G.Len(d), by = 42f * dt; if (l > 0.5f && dt > 0f && world.Raycast(b.pos, d / l, Mathf.Min(by, l - 0.45f))) { Vector3 wall = b.pos + d * (world.hitT / l); Mess(wall, world.hitN); Tell(Hit.Splat, wall, 0.4f, null, b.hand, d / l); pellets.RemoveAt(q); continue; }          // behind something
                if (l > by + 0.12f) { b.pos += d * (by / l); pellets[q] = b; continue; }
                pellets.RemoveAt(q); Vector3 go = l > 0.01f ? d / l : f.Ahead * -1f; if (b.hard) Smite(f, b.hand, go); else Glue(f, b.joint, go, b.hand);
            }
        }

        /// One more bit of web on them. It slows them down, and enough of it holds them where they are.
        public void Glue(Foe f, int joint, Vector3 way, int hand)
        {
            if (f.mood == Mood.Out) return; Vector3 at = f.Flies ? f.pos : f.body.p[joint] - way * (0.10f * f.Scale);
            if (f.Flies) { Tell(Hit.Splat, at, 1f, f, hand, way); Tell(Hit.Tie, at, 1f, f, hand); f.beaten = true; f.home = -999f; Launch(f, f.vel * 0.4f); return; }
            if (f.kind == FoeKind.Shield && f.gear && f.Up && f.open <= 0f && f.bound <= 0f && G.Dot(f.Ahead, way) < -0.3f)       // it lands on the shield, and three are too heavy to hold up
            {
                Tell(Hit.Splat, f.At(Part.Gear), 0.2f, f, hand, way); if (++f.caked < 3) return; Shed(f, f.At(Part.Gear) + G.Up * 0.3f, 0.36f, way * 2.5f + G.Up * 1.5f, false); f.vel = way * 1.5f; f.Turn(Mood.Reel); Tell(Hit.Clang, f.At(Part.Gear), 1f, f, hand); return;
            }
            Tell(Hit.Splat, at, 0.6f, f, hand, way); f.body.Hit(at, way * 1.1f, 0.12f); f.dry = 0f;
            var turn = new Basis(G.Up, f.yaw); if (f.globs.Count < 14) f.globs.Add(new Glob { joint = joint, off = turn.Undo(way * -1f), size = Roll(0.8f, 1.25f) });
            if (!pure && joint == Flesh.HEAD && f.Up && f.stun <= 0f && !(f.heavy && f.gear)) Blind(f, hand, way);          // in the face: they see nothing
            if (f.bound > 0f || f.shots >= 3 && f.mood == Mood.Air && f != up) { if (Pin(f, way)) return; if (f.bound > 0f) { f.bound = Mathf.Min(STUCK, f.bound + 0.4f); return; } }
            if (++f.shots < (pure && !f.heavy ? 3 : f.Need)) return;
            if (f.mood == Mood.Down && !f.heavy && pins && !Lone(f)) { Tell(Hit.Tie, f.Middle, 1f, f, hand); f.shots = f.Need; f.beaten = true; End(f, Fate.Lying); return; }          // webbed to the floor
            f.bound = f.heavy && wits ? 4.6f - Rage(f) : STUCK; f.tied = pure; f.shots = f.Need; if (f.Attacking || f.mood == Mood.Reel) f.Turn(Mood.Fight); f.open = 0f; Tell(Hit.Tie, f.Middle, 1f, f, hand);
        }

        /// Out of the web, one way or another.
        void Loose(Foe f) { bool tied = f.tied; f.tied = false; f.bound = 0f; f.shots = 0; f.dry = 0f; f.globs.Clear(); if (f.mood == Mood.Out || !f.Up) return; f.freed = 0.7f; f.cool = Mathf.Max(f.cool, 1.1f); f.Turn(Mood.Fight); Tell(Hit.Burst, f.Middle, 1f, f); if (f.heavy && wits && !tied) { shocks.Add(new Shock { at = f.pos + G.Up * 0.1f, r = 0.3f, foe = f }); Tell(Hit.Shock, f.pos, 1f, f); } }

        /// Feet first at speed: the faster you come in, the further they go. You lose nothing.
        void Feet(Swinger p)
        {
            if (p.grounded || p.Holding || up != null || _drop || p.dash > 0f || _noFeet > 0f) return;
            float speed = G.Len(p.vel); if (speed < 6f) return;
            foreach (Foe f in foes)
            {
                if (f.mood == Mood.Out || f.mood == Mood.Down || f.kicked > 0f) continue;
                G.Closest(p.pos + new Vector3(head.x - p.pos.x, 0.1f, head.z - p.pos.z) - _drift, head, f.pos + G.Up * 0.1f, f.pos + G.Up * f.tall, out Vector3 a, out Vector3 b);
                if (G.Dist(a, b) > f.radius + 0.42f || G.Dot(p.vel, f.vel) > speed * speed * 0.8f) continue;
                int fist = _used[0] != _began[0] && _moving[0] && Thrown(0) ? 0 : _used[1] != _began[1] && _moving[1] && Thrown(1) ? 1 : -1; if (fist >= 0 && grip[fist] == null && hold[fist] == null) { f.kicked = 0.7f; Smack(fist, f, Part.Body, b, G.Norm(p.vel / speed + G.Norm(Went(fist)) * 0.5f), 1f, p); continue; }          // your fist was on its way: that is what gets there
                f.kicked = 0.7f; Tell(Hit.Kick, b, Mathf.Clamp01(speed / 25f), f, -1, p.vel / speed); Landed(f); Count(Mathf.Clamp01(speed / 20f)); Vector3 push = G.Limit(new Vector3(p.vel.x, 0, p.vel.z) * 0.5f, 8.5f) + G.Up * 2.4f; Harm(f, speed * 3.4f, push, -1, b); if (f.Up && !f.heavy && !f.Flies) Topple(f, push);
            }
        }

        // --- webs on people and things ------------------------------------------------------------------------------------------

        /// Hold on and pull, and it is a rope. Let go in the swing of it and what hangs on it flies.
        void LetGo(int i, HandInput h)
        {
            Body b = on[i]; if (b is Foe a && a.act != null) return; bool quick = lines[i].age < 0.45f && !_pulled[i]; lines[i].Release(); on[i] = null; if (b == null) return;
            if (!quick && G.Len(h.vel) > 1.5f && (b is Thing || !((Foe)b).Up)) { b.vel += h.vel * (b.heavy ? 1.2f : 2f); if (b is Thing t) { t.hot = true; t.from = null; t.ground = t.spent = false; t.mark = null; } }
        }

        void Webs(float dt, float world, Swinger p, Controls c)
        {
            for (int i = 0; i < 2; i++)
            {
                SwingLine l = lines[i]; HandInput h = c.hands[i]; if (l.state == LineState.Idle) continue;
                Vector3 hand = p.pos + h.pos; Body b = on[i]; if (b == null || b.gone) { l.Release(); on[i] = null; continue; }
                l.target = b.At(part[i]); if (b is Foe acts && (acts.act != null || acts == _back && _clock - _backAt < 0.45f)) { if (l.state == LineState.Flying) { l.Fly(world, hand); continue; } l.pivots[0] = l.target; l.length = G.Dist(hand, l.target); l.taut = true; l.tension = 25f; l.age += dt; continue; }
                if (l.state == LineState.Flying)
                {
                    l.Fly(world, hand); if (l.state != LineState.Attached) continue;
                    _len[i] = G.Dist(hand, l.target); Tell(Hit.Web, l.target, 0.6f, b as Foe, i); if (b is Thing got && got.from != null) { got.from = got.held = null; got.caught = _pulled[i] = true; }          // out of the air, or out of his hand: it is yours, and it goes where your arm goes
                    if (_call == i && b is Foe back && (!back.heavy || Wraps)) { Vector3 g = hand - l.target; Calls(i, back, g / Mathf.Max(G.Len(g), 0.01f), G.Len(g)); if (l.state != LineState.Attached) continue; }
                    if (!_mine[i]) { LetGo(i, h); continue; }
                }
                l.age += dt; l.pivots[0] = l.target; Vector3 d = hand - l.target; float dist = Mathf.Max(G.Len(d), 0.01f); Vector3 n = d / dist; l.normal = n;
                _hidden[i] = l.Blocked(l.target, hand) ? _hidden[i] + dt : 0f;
                if (dist > RANGE * 1.5f || _hidden[i] > 0.35f) { l.Release(); on[i] = null; continue; }
                if (Sliced(i, hand, l.target, dt)) continue;
                if (pure && _reel[i] && part[i] == Part.Gear && l.age > 0.10f && b is Foe armed && armed.gear && !armed.heavy) { Yank(i, b, armed, n, dist, 4f, false); continue; }
                if (pure && _reel[i] && b is Thing mine && Held(mine)) { b.vel = n * Mathf.Min(14f, 5f + dist * 3f); mine.ground = mine.hot = false; _len[i] = dist; l.length = dist; l.taut = true; l.tension = 20f; l.reel = 8f; continue; }          // squeeze, and it comes to your hand

                // Grip winds them in, a hard pull brings them all the way.
                float arm = G.Dot(h.vel, n); _tug[i] = arm < 1.5f ? 0f : _tug[i] + arm * dt; Foe f = b as Foe; bool both = on[0] == on[1] && lines[0].state == LineState.Attached && lines[1].state == LineState.Attached;
                float other = both ? G.Dot(c.hands[1 - i].vel, n) : 0f; l.length = _len[i]; l.taut = dist > _len[i] - 0.05f; l.tension = Mathf.Clamp((dist - _len[i]) * 60f + Mathf.Max(arm, 0f) * 12f + (_reel[i] ? 18f : 0f), 0f, T.MAX_TENSION); l.reel = _reel[i] ? 8f : 0f;
                if (_reel[i]) _len[i] = Mathf.Max(1.2f, _len[i] - 7f * dt); else _len[i] = Mathf.Max(_len[i] - Mathf.Max(arm, 0f) * dt, 1.2f);
                if (arm > 2.6f && _tug[i] > 0.10f && !_claps && (drags == null || f != drags))
                {
                    if (both && f != null && f.heavy && part[0] == Part.Legs && part[1] == Part.Legs && other > 1.2f) { _tug[0] = _tug[1] = float.NegativeInfinity; Trip(f, G.Norm(new Vector3(n.x, 0, n.z))); return; }
                    if (both && f != null && other > 1.5f && dist > 2.6f) { _tug[0] = _tug[1] = float.NegativeInfinity; _pulled[0] = _pulled[1] = true; DashTo(p, c, f); continue; }
                    if (!both || other < 1f || b.heavy) { _tug[i] = float.NegativeInfinity; _pulled[i] = true; Yank(i, b, f, n, dist, arm, both); if (lines[i].state == LineState.Idle) continue; }
                }
                // In the air, or loose: it goes where your arm goes.
                if ((f == null || f.mood == Mood.Air) && (!b.heavy || both) && G.Len(h.vel) > 2.2f && _pulled[i] && !(f != null && f.comes > 0f && G.Dot(h.vel, n) > 0.6f * G.Len(h.vel)))          // on his way to you already: only a swing to the side changes that
                { if (f != null) f.comes = 0f; b.vel = Vector3.MoveTowards(b.vel, h.vel * (b.heavy ? 2.4f : 3.4f), 110f * dt); if (b is Thing t) { t.hot = true; t.ground = false; } if (f != null) f.floorAt = f.pos; }
                else if (dist > _len[i] + 0.1f)
                {
                    float by = Mathf.Min(dist - _len[i], 6f * dt);
                    if (f == null) { if (!b.heavy || both) b.vel = Vector3.MoveTowards(b.vel, n * Mathf.Min(8f, (dist - _len[i]) * 6f), 60f * dt); if (G.Len(b.vel) > 1f) b.ground = false; }
                    else if (f.mood == Mood.Air) f.vel += n * (24f * dt);
                    else if (!f.heavy || both) { Walk(f, new Vector3(n.x, 0, n.z) * by); if (f.Up && !f.Attacking && _reel[i]) { f.vel = Vector3.zero; f.Turn(Mood.Reel); } if (f.Flies) f.vel += n * (40f * dt); }
                }
            }
        }

        /// A blade near your web goes through it.
        bool Sliced(int i, Vector3 a, Vector3 b, float dt)
        {
            foreach (Foe f in foes)
            {
                if (f.kind != FoeKind.Cutter || !f.gear || !f.Up || !f.Free || f == on[i] || f.mood == Mood.Reel) continue;
                Vector3 m = f.At(Part.Body); if (G.Dist(m, G.OnSegment(m, a, b)) > 1.15f) continue;
                _cut[i] += dt; if (_cut[i] < 0.4f) return false;
                Vector3 at = G.OnSegment(m, a, b); lines[i].Release(); on[i] = null; Tell(Hit.Cut, at, 1f, f, i); return true;
            }
            return false;
        }

        void Yank(int i, Body b, Foe f, Vector3 n, float dist, float arm, bool both)
        {
            float k = Mathf.Clamp01((arm - 2.6f) / 4f); Tell(Hit.Yank, b.At(part[i]), 0.5f + 0.5f * k, f, i);
            if (f == null) { if (b.heavy && !both) return; b.vel = n * Mathf.Clamp(dist * 1.8f, 6f, 15f) + G.Up * 3f; var q = (Thing)b; q.from = q.held = null; q.hot = true; q.ground = q.spent = false; q.mark = null; return; }
            if (part[i] == Part.Gear && f.gear)
            {
                var t = new Thing { pos = f.At(Part.Gear), radius = f.kind == FoeKind.Shield ? 0.36f : 0.16f, tall = 0.3f, look = 10 + (int)f.kind, vel = n * Mathf.Clamp(dist * 1.8f, 6f, 14f) + G.Up * 2.5f, hot = true }; t.was = t.pos; things.Add(t);
                f.gear = false; f.vel = new Vector3(n.x, 0, n.z) * 2.5f; f.cool = 1.2f; f.open = 0.8f; f.Turn(Mood.Reel); on[i] = t; part[i] = Part.Body; return;
            }
            if (f.heavy) { f.open = Mathf.Max(f.open, 0.4f); return; }                       // too big to pull off its feet
            if (f.mood == Mood.Air && b.vel.y > -3f && G.Len(f.vel) > 0f && _call != i) return;         // already flying: your arm steers it
            if (pure) { Vector3 to = head - f.Middle; to.y = 0f; float far = G.Len(to), takes = Mathf.Clamp(0.34f + 0.05f * far, 0.42f, 0.9f), up = Mathf.Max(0f, _posWas.y + 0.9f - f.Middle.y); Launch(f, to / Mathf.Max(far, 0.1f) * (Mathf.Max(0f, far - 0.9f) / takes) + G.Up * (0.5f * T.GRAVITY * takes + up / takes), part[i] == Part.Body ? -1 : Flesh.Of(part[i])); f.open = 1.2f; f.comes = takes + 0.6f; return; }          // just so hard that he lands in front of you
            Launch(f, new Vector3(n.x, 0, n.z) * Mathf.Clamp(dist * 1.15f, 3.5f, 13f) * (0.75f + 0.25f * k) + G.Up * Mathf.Clamp(3.2f + n.y * dist * 1.2f, 3.2f, 9f), part[i] == Part.Body ? -1 : Flesh.Of(part[i])); f.open = 1.2f; f.juggle = 1.6f;
        }

        /// Both arms: you go to them along your own webs, and arrive feet first.
        void DashTo(Swinger p, Controls c, Foe f)
        {
            Vector3 d = f.pos - head; d.y = 0f; Vector3 dir = G.Norm(d), to = f.pos - dir * (f.radius + 0.50f);
            if (f.Flies) to.y -= 1.5f;
            float takes = 0.6f + G.Len(d) / T.DASH_SPEED; _in = Behind(p); _inT = _clock + takes + 0.4f; if (!p.grounded && !f.Flies) to.y += OVER_HIM; p.Dash(to - new Vector3(c.head.x, -0.02f, c.head.z), takes); f.open = takes + 0.7f; f.cool = takes + 0.6f; _strike = f; _strikeT = takes + 0.4f; if (f.Up && !f.Flies) { f.vel = Vector3.zero; f.Turn(Mood.Reel); f.t = -takes; } Drop(f); Tell(Hit.Dash, f.Middle, 1f, f);
        }

        /// The end of that. They are rocked back, open, and right in front of you.
        void Land(Swinger p, float dt)
        {
            if (_strike == null) return;
            Foe f = _strike; _strikeT -= dt; if (_strikeT > 0f && p.dash > 0f && G.Flat(f.Middle - head) > f.radius + 0.70f) return;
            _strike = null; Vector3 d = f.Middle - chest; if (f.mood == Mood.Out || G.Len(d) > 2.2f * f.Scale) return;
            d.y = 0f; d = G.Norm(d); f.kicked = 0.7f; f.open = 0f; Landed(f); Count(1f); tempo.Gain(8f); Tell(Hit.Strike, f.At(Part.Body), 1f, f, -1, d);
            if (f.kind == FoeKind.Shield && f.gear) Shed(f, f.At(Part.Gear) + G.Up * 0.3f, 0.36f, d * 6f + G.Up * 4f, true);
            if (f.Flies) { Harm(f, 99f, d * 8f + G.Up * 2f); return; }
            Harm(f, f.heavy ? 40f : 24f, d * 4.6f, 0, f.At(Part.Body)); if (f.mood == Mood.Air) f.juggle = 1.2f; if (!f.beaten) f.open = 1.6f;
        }

        // --- things that fly ------------------------------------------------------------------------------------------------

        /// What you throw finds somebody: who you are locked on to, or whoever is nearest to the way it goes. It flies straight at them, and fast.
        void Home(Thing t, float dt)
        {
            float sp = G.Len(t.vel); if (sp < 4f || G.Dot(t.vel, t.pos - head) < 0f) { t.mark = null; return; } Vector3 way = t.vel / sp, flat = G.Norm(new Vector3(way.x, 0, way.z));
            if (t.mark != null && (t.mark.mood == Mood.Out || t.mark.kicked > 0f)) t.mark = null;
            if (t.mark == null)
            {
                float best = 0.70f; foreach (Foe f in foes) { if (f.mood == Mood.Out || f.kicked > 0f) continue; Vector3 d = f.Middle - t.pos; float l = G.Len(d); d.y = 0f; if (l < 0.3f || l > 26f) continue; float c = G.Dot(G.Norm(d), flat) + (f == locked ? 0.2f : 0f) - l * 0.004f; if (c > best) { best = c; t.mark = f; } }
                if (t.mark == null) return; if (G.Dist(t.mark.Middle, t.pos) > 2f) Tell(Hit.Mark, t.pos, 1f, t.mark);
            }
            way = G.Norm(G.Lerp(way, G.Norm(t.mark.Middle - t.pos), G.Ease(dt, 12f))); t.vel = way * Mathf.MoveTowards(sp, Mathf.Max(sp, t.heavy ? 13f : 17f), 60f * dt) + G.Up * (T.GRAVITY * dt);
        }

        /// real: how fast time runs for them, and for what they throw.
        void Toss(float real, float theirs)
        {
            for (int q = things.Count - 1; q >= 0; q--)
            {
                Thing t = things[q]; if (t.mine) continue; float dt = t.from != null ? theirs : real; t.was = t.pos; t.age += dt; if (t.Small && t.ground && t.age > 6f) { t.gone = true; things.RemoveAt(q); continue; }
                if (t.held != null) { if (t.held.Attacking && t.held.move == Move.Toss && t.held.load == t) { t.pos = t.held.fist; t.vel = Vector3.zero; continue; } if (t.held.load == t) t.held.load = null; t.held = t.from = null; }          // knocked out of his hand
                if (t.ground) continue;
                float sp = G.Len(t.vel); int n = Mathf.Clamp(Mathf.CeilToInt(sp * dt / 0.12f), 1, 12); float h = dt / n; t.spin += sp * dt; if (t.hot && !t.spent && sp > 5f) Home(t, dt);
                for (int k = 0; k < n && !t.ground; k++)
                {
                    t.vel.y -= T.GRAVITY * h; t.pos += t.vel * h;
                    if (Free(t, t.radius, out float knock)) { t.from = null; t.caught &= t.hot; if (_wall.y > 0.6f && Mathf.Abs(t.vel.y) < 1.5f) { t.vel *= 1f - Mathf.Min(1f, 9f * h); if (G.Len(t.vel) < 0.4f) { t.ground = true; t.hot = false; t.vel = Vector3.zero; } } if (knock > 3f) { t.vel += _wall * (knock * 0.3f); Tell(Hit.Clang, t.pos, Mathf.Clamp01(knock / 14f) * 0.6f); } }
                    if (!t.hot) continue;
                    foreach (Foe f in foes)
                    {
                        if (f.mood == Mood.Out || f.kicked > 0f) continue;
                        Vector3 m = f.Up && !f.Flies ? G.OnSegment(t.pos, f.pos + G.Up * 0.3f, f.pos + G.Up * (f.tall - 0.2f)) : f.Middle; if (G.Dist(t.pos, m) > t.radius + f.radius * 0.8f) continue;
                        float hit = G.Len(t.vel - f.vel); if (hit < 4.5f || (t.look == 10 + (int)f.kind && t.age < 0.4f)) continue;
                        f.kicked = 0.5f; Vector3 v = t.vel; Tell(Hit.Kick, t.pos, Mathf.Clamp01(hit / 14f), f); Harm(f, Mathf.Min(90f, hit * (t.heavy ? 8f : t.radius > 0.25f ? 5f : 3f) * (pure ? 0.6f : 1f)), v * (t.heavy ? 0.8f : 0.5f) + G.Up * 2f, -1, t.pos); t.vel *= t.heavy ? 0.7f : 0.35f; t.spent = true; if (t.caught) { t.caught = false; Landed(f); Tell(Hit.Return, t.pos, 1f, f); }          // one throw, one enemy
                    }
                }
                if (Hits(t)) continue;
                if (t.pos.y < City.SEA - 3f) { t.gone = true; things.RemoveAt(q); }
            }
        }

        void Bolts(float dt, Swinger p)
        {
            for (int q = bolts.Count - 1; q >= 0; q--)
            {
                Bolt b = bolts[q]; Vector3 a = b.pos + (head - _headWas); float sp = G.Len(b.vel), l = sp * dt; b.age += dt;
                bool wall = world.Raycast(b.pos, b.vel / sp, l); Vector3 e = wall ? b.pos + b.vel / sp * world.hitT : b.pos + b.vel * dt;
                if (pure && Shelter(a, e, p, out int by, out Vector3 on)) { Tell(Hit.Clang, on, 0.7f, null, by); Lose(by, b.vel * 0.1f); bolts.RemoveAt(q); continue; }
                if (Touches(a, e, 0.04f)) { Hurt(b.foe, b.hurt, e); bolts.RemoveAt(q); continue; }
                b.near |= G.Dist(chest, G.OnSegment(chest, a, e)) < 2.5f; b.pos = e;          // a step aside is as good as a lean
                if (b.near && !b.past && G.Dot(chest - e, b.vel) < 0f) { b.past = true; if (_safe <= 0f && G.Len(p.vel) < 10f) { b.foe.open = 1f; Tell(Hit.Dodge, b.foe.Middle, 0.6f, b.foe); } }
                if (wall || b.age > 3f)
                {
                    if (wall) Tell(Hit.Clang, e, 0.25f);
                    bolts.RemoveAt(q); continue;
                }
                bolts[q] = b;
            }
        }

        void Shocks(float dt, Swinger p)
        {
            for (int q = shocks.Count - 1; q >= 0; q--)
            {
                Shock s = shocks[q]; float was = s.r; s.r += 7.5f * dt; float d = G.Flat(new Vector3(head.x - s.at.x, 0, head.z - s.at.z));
                if (!s.hit && d > was - 0.1f && d < s.r + 0.1f) { s.hit = true; if (p.pos.y < s.at.y + 0.22f && p.pos.y > s.at.y - 1f) Hurt(s.foe, 20f, new Vector3(head.x, s.at.y, head.z)); else { s.foe.open = 1f; Tell(Hit.Dodge, s.foe.Middle, 1f, s.foe); } }
                if (s.r > 7f) shocks.RemoveAt(q); else shocks[q] = s;
            }
        }

        /// The one to worry about now. Your nearest hand keeps buzzing until it is over.
        void Danger()
        {
            threat = null; float best = float.PositiveInfinity;
            foreach (Foe f in foes)
            {
                if (!f.Attacking || (f.mood == Mood.Strike && (f.landed || Flings(f)))) continue;
                float left = f.mood == Mood.Strike ? 0f : Way(f).wind - f.t; if (Flings(f) && left > 0.65f) continue;
                if (left < best) { best = left; threat = f; threatAt = f.fist; }
            }
            foreach (Bolt b in bolts)
            {
                Vector3 d = chest - b.pos; float sp = G.Len(b.vel), t = G.Dot(d, b.vel) / (sp * sp); if (t < 0f || t > 0.6f || t > best || G.Len(d - b.vel * t) > 0.5f) continue;
                best = t; threat = b.foe; threatAt = b.pos;
            }
        }
    }
}
