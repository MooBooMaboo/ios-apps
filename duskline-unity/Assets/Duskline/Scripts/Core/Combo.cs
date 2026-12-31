using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// How a fist goes. Left and Right are where it goes to, seen by you. Both: two at once, straight ahead. Last: he is nearly done, and any swing ends it. Web: no swing at all, fire one at him.
    public enum Swing { Any, Jab, Left, Right, Upper, Over, Both, Last, Web }

    /// Your arm decides, and nobody tells it what to do. Straight: he goes back. Round the side: he spins off that way. Up: up he goes. Down: into the floor.
    /// Every real one hurts, stops what he was doing and moves him a step that way. The one that empties him sends him there.
    public partial class Fight
    {
        // First guesses, all of them here, to be tuned with a headset on.
        const float WEAK = 15f, STRONG = 24f, DOWNWARD = 1.3f;          // what a punch takes, from only just one to all you have; a thug has 60. DOWNWARD: on top of that for one from above
        const float HARD = 3.2f, TRAVEL = 0.30f;              // m/s at its fastest: real ones are 4 to 6, an arm on its way back about 2.5 (the new rules take 2.2: there the way it goes tells them apart). TRAVEL: metres since it got going, which is some 35 cm of arm
        const float FORGETS = 4f, STRING = 2.2f, NEAR = 2.6f, FLOW = 12f;          // seconds until the same hit is a surprise again; seconds you stay busy with somebody; from how far you can turn a blow round; how far you leap once you are going
        static float Worth(int stale) => stale == 0 ? 1f : stale < 3 ? 0.6f : 0.3f;          // the same hit on the same man again. Every other one you throw takes the edge off it

        public Foe mark; public int beat;                     // who you are busy with, and how many real ones he has had
        public Foe turn; public Swing lastEnd; float _string; int _mix;          // turn: look at this one now. mix: how many different ones in a row
        readonly float[] _peak = new float[2], _hitT = { 9f, 9f }, _used = { -99f, -99f }; readonly Vector3[] _velWas = new Vector3[2]; readonly bool[] _poor = new bool[2];          // poor: that hand touches somebody, but it is no punch yet

        struct Spot { public Vector3 at; public float t; }
        const int KEEPS = 64; readonly Spot[,] _trail = new Spot[2, KEEPS]; readonly int[] _head = new int[2]; float _clock; readonly float[] _began = { -9f, -9f }; readonly bool[] _moving = new bool[2];

        /// Where they stand, whatever a blow has just done to their head: so the next punch is never behind.
        void Calm(float dt)
        {
            foreach (Foe f in foes)
            {
                if (f.body == null || !f.Up || f.rise < 1f) { f.calmed = false; continue; }
                Vector3[] j = f.body.p; var stand = new Basis(G.Up, f.yaw); float k = !f.calmed ? 1f : G.Ease(dt, f.mood == Mood.Reel ? 0.8f : 9f); f.calmed = true;
                f.calm[0] = G.Lerp(f.calm[0], stand.Undo(j[Flesh.HEAD] - f.pos), k); f.calm[1] = G.Lerp(f.calm[1], stand.Undo((j[Flesh.SHO] + j[Flesh.SHO + 1]) * 0.5f - f.pos), k); f.calm[2] = G.Lerp(f.calm[2], stand.Undo((j[Flesh.HIP] + j[Flesh.HIP + 1]) * 0.5f - f.pos), k);
            }
        }
        /// Just in front of their face, or of their chest.
        public Vector3 Front(Foe f, bool face)
        {
            Vector3[] j = f.body.p; Vector3 d = f.Middle - head; d.y = 0f; d = G.Norm(d); var stand = new Basis(G.Up, f.yaw); bool calm = f.calmed && f.Up;
            Vector3 neck = calm ? f.pos + stand * f.calm[0] : j[Flesh.HEAD], top = calm ? f.pos + stand * f.calm[1] : (j[Flesh.SHO] + j[Flesh.SHO + 1]) * 0.5f, low = calm ? f.pos + stand * f.calm[2] : (j[Flesh.HIP] + j[Flesh.HIP + 1]) * 0.5f;
            return face ? neck - d * (0.17f * f.Scale) : G.Lerp(top, low, 0.22f) - d * (0.20f * f.Scale);
        }
        /// Behind you, or too far to the side to see properly.
        public bool Hidden(Foe f) { Vector3 to = f.Middle - head; to.y = 0f; return G.Dot(G.Norm(to), _look) < 0.64f; }
        /// On which side of you: 1 right, -1 left.
        public int SideOf(Foe f) => G.Dot(f.Middle - head, new Vector3(-_look.z, 0, _look.x)) < 0f ? -1 : 1;
        public Vector3 Look => _look;

        void ClearCombo() { Lost(); mark = null; beat = _mix = 0; lastEnd = Swing.Any; _string = 0f; turn = null; for (int i = 0; i < 2; i++) { _hitT[i] = 9f; _began[i] = -9f; _used[i] = -99f; _moving[i] = _poor[i] = false; } }

        // --- what your arms did ---------------------------------------------------------------------------------------------

        /// You turned round, and the room with you: that was not your arm.
        public void Spin(float by) { var r = new Basis(G.Up, by); for (int i = 0; i < 2; i++) { for (int k = 0; k < KEEPS; k++) _trail[i, k].at = r * _trail[i, k].at; _velWas[i] = r * _velWas[i]; _way[i] = r * _way[i]; _seen[i] = false; } _look = r * _look; _front = r * _front; }
        /// Off their feet, for whoever is going to practise on that.
        public void Floor(Foe f) => Topple(f, G.Norm(new Vector3(f.pos.x - head.x, 0, f.pos.z - head.z)) * 2f + G.Up * 0.5f);

        /// Where each fist has been, seen from your body, so a swing is read from its whole way and not from the moment it lands.
        void Remember(float dt, Swinger p, Controls c)
        {
            _clock += dt;
            for (int i = 0; i < 2; i++)
            {
                _head[i] = (_head[i] + 1) % KEEPS; _trail[i, _head[i]] = new Spot { at = c.hands[i].pos - c.head, t = _clock }; _hitT[i] += dt;
                float speed = G.Len(c.hands[i].vel); if (speed > 1.7f && (!_moving[i] || G.Dot(c.hands[i].vel, _velWas[i]) < 0f)) { _moving[i] = true; _began[i] = _clock; _peak[i] = 0f; } else if (_moving[i] && speed < 1.0f) _moving[i] = false;          // it stops or turns round: that is another one
                _peak[i] = Mathf.Max(_peak[i], speed); _velWas[i] = c.hands[i].vel;
            }
        }

        /// The way a fist went over the last bit of a second.
        Vector3 Went(int i, float over = 0.12f)
        {
            Spot now = _trail[i, _head[i]]; Vector3 from = now.at, u = now.at - _trail[i, (_head[i] + KEEPS - 1) % KEEPS].at;          // back to where the arm turned round, no further
            for (int k = 1; k < KEEPS; k++) { Spot s = _trail[i, (_head[i] - k + KEEPS) % KEEPS]; if (s.t <= 0f || now.t - s.t > over || s.t < _began[i] - 0.03f || k > 1 && G.Dot(from - s.at, u) < 0f) break; from = s.at; }
            return now.at - from;
        }

        /// How far that fist has come this way since it was furthest from there, and how far any other way meanwhile. A real arm goes round in a bow and lands half way through it: from its first to its last bit it looks like a straight one.
        (float way, float past, bool late) Bow(int i, Vector3 way, float much)
        {
            Spot now = _trail[i, _head[i]]; float most = 0f, past = 0f, run = 0f; bool late = false; Vector3 last = now.at; for (int k = 1; k < KEEPS; k++) { Spot s = _trail[i, (_head[i] - k + KEEPS) % KEEPS]; if (s.t <= 0f || now.t - s.t > 0.4f) break; Vector3 d = now.at - s.at; float w = G.Dot(d, way); if (w > most) { most = w; past = G.Len(d - way * w); } if (run < 0.12f && (run += G.Dist(s.at, last)) >= 0.12f) late = w > G.Len(d - way * w) * much; last = s.at; }          // late: the last hand's width of it, where a hook turns in. A straight one goes the same way from end to end
            return (most, past, late);
        }

        /// What kind of swing that is, seen along the line from you to them.
        Swing How(int i, Vector3 way, Foe f)
        {
            Vector3 d = Went(i); if (G.Len(d) < 0.06f) d = way; d = G.Norm(G.Norm(d) + way * 0.5f);
            Vector3 ahead = f.Middle - head; ahead.y = 0f; ahead = G.Norm(ahead); var side = new Vector3(-ahead.z, 0, ahead.x); float s = G.Dot(d, side), a = G.Dot(d, ahead);
            Vector3 other = Went(1 - i); bool two = _hitT[1 - i] < 0.16f || (_moving[1 - i] && G.Dot(other, ahead) > 0.07f && G.Dist(_trail[0, _head[0]].at, _trail[1, _head[1]].at) < 0.75f);
            if (two && a > 0.45f) return Swing.Both;
            if (d.y > 0.74f) return Swing.Upper; if (d.y < -0.62f && !pure) return Swing.Over;          // steeper than half way: from a low guard to a face, or down to a belly, is still a straight one
            return s > 0.52f ? Swing.Right : s < -0.52f ? Swing.Left : Swing.Jab;
        }

        /// Somebody means it: fast, with an arm behind it, and not on its way back to you.
        /// A fist that drops from below your chin is on its way to an uppercut.
        bool Dips(int i) { Vector3 d = Went(i, 0.3f); return d.y < -0.5f * G.Len(d) && _hands[i].y - d.y < head.y - 0.22f; }
        bool Thrown(int i) { Vector3 d = Went(i, 0.3f); if (pure && _peak[i] < 3.6f && Dips(i)) return false; return _peak[i] > (pure ? 2.2f : HARD) && G.Len(d) > (pure ? 0.12f : TRAVEL) && G.Dot(d, _look) > -0.06f; }

        /// How much of you is behind it. On your feet 1, off a hop one and a half, out of a full swing 2.
        float Behind(Swinger p)
        {
            if (p.dash > 0f || _clock < _inT) return _in;          // a lunge is only your legs: what counts is how you came
            float s = G.Len(p.vel - p.groundVel), k = s < T.RUN_SPEED ? 1f + 0.5f * Mathf.Clamp01((s - 2f) / (T.RUN_SPEED - 2f)) : 1.5f + 0.5f * Mathf.Clamp01((s - T.RUN_SPEED) / 12f); return p.grounded ? k : Mathf.Max(k, 1.5f);
        }
        float _in = 1f, _inT;

        // --- a fist on somebody -------------------------------------------------------------------------------------------------

        void Lapse(float dt)
        {
            Calm(dt); if (!free) foreach (Foe e in foes) e.dazed = Mathf.MoveTowards(e.dazed, e == mark && e.stun <= 0f && e.Up && !e.Attacking && !e.parry ? 1f : 0f, dt * 5f);
            ask += dt; off += dt; _string -= dt; if (_to != null) { if (!foes.Contains(_to)) _to = null; else if (foes.Exists(e => e.act != null)) _string = Mathf.Max(_string, 1.6f); }          // you may watch how he goes first
            if (pure && _string <= 0f && up == null) Lost(); if (free) Openings(dt); else Chain();
            // nobody left to fly them
            if (pure && _men && !foes.Exists(e => !e.Flies && e.mood != Mood.Out)) foreach (Foe e in foes) if (e.Flies && e.mood != Mood.Out && !e.beaten) { e.beaten = true; e.home = -999f; Launch(e, e.vel * 0.4f); }
            if (due == Swing.Web && !Webbable(_blown)) Ask(_lastHand); if (mark != null && (_string <= 0f || mark.mood == Mood.Out || !foes.Contains(mark))) Take(null);
        }

        void Take(Foe f) { if (mark == f) return; if (pure && f != null && mark != null && f.heavy != mark.heavy) { _tune = ""; _note = 0; } mark = f; _mix = 0; if (!pure) beat = 0; }          // the new rules: the string goes on with the next one

        /// One that counts, on somebody who stands.
        void Real(int i, Foe f, Part where, Vector3 at, Vector3 way, float k, float behind, Swing how, Swinger p)
        {
            if (f.Attacking && f.unseen) { Turned(f, i, way, true, p); return; }          // you got there first
            bool blind = f.stun > 0f, open = f.open > 0f || blind || f.bound > 0f; if (_clock - f.didT > FORGETS) System.Array.Clear(f.did, 0, f.did.Length);
            int key = (how == Swing.Both ? 0 : i) * 7 + (int)how, n = blind ? 0 : f.did[key]; for (int q = 0; q < f.did.Length; q++) f.did[q] = q == key ? Mathf.Min(f.did[q] + 2, 4) : Mathf.Max(f.did[q] - 1, 0); f.didT = _clock; float worth = Worth(n);          // what he cannot see he cannot get used to
            float much = Mathf.Lerp(WEAK, STRONG, k) * (where == Part.Head ? 1.2f : where == Part.Legs ? 0.7f : 1f) * (how == Swing.Over ? DOWNWARD : 1f) * worth * behind * _zest * (f.open > 0f && !blind ? 1.5f : f.bound > 0f ? 1.25f : 1f); if (f.heavy && !open) much *= 0.3f;
            Take(f); _string = STRING; beat++; _hitT[i] = 0f; f.struck = 1.2f; if (blind) { _rest[i] = 0.14f; f.stun = Mathf.Max(f.stun, 0.8f); } if (f.open > 0f && (f.kind == FoeKind.Shield || f.kind == FoeKind.Baton)) f.open = Mathf.Max(f.open, Keep(f));
            trace?.Invoke($"hit: {how}, hand {i}, {_peak[i]:0.0} m/s, went {G.Len(Went(i, 0.3f)):0.00} m, x{worth:0.0} for doing it again, x{behind:0.0} for speed: {much:0} of {f.health:0}");
            float felt = Mathf.Clamp01((0.35f + 0.65f * k) * (0.55f + 0.45f * worth) * (0.6f + 0.4f * behind)); Count(k * worth); Tell(Hit.Punch, at, felt, f, i, way, how); if (behind > 1.4f && worth >= 1f) Tell(Hit.Crit, at, 1f, f, i, way); Landed(f);
            _mix = n == 0 ? _mix + 1 : 0; if (_mix == 3) { _mix = 0; Tell(Hit.Mix, at, 1f, f, i, way); }          // three different ones, and he has no idea what comes next
            f.health -= much; if (f.heavy && f.gear && f.health < f.can.health * 0.5f) Bare(f, way * 3f); f.from = way; f.body.Hit(at, way * ((where == Part.Head ? 4f + 4f * k : 2.5f + 3f * k) * (f.heavy ? 0.6f : 1f)), f.heavy ? 0.3f : 0.55f + 0.25f * k);          // a head is light and whips, a trunk is heavy and rocks
            if (f.health < 1f) { if (blind) Tell(Hit.Beat, at, 1f, f, i, way); End(f, how, i, at, way, p); return; }
            if (f.heavy) { f.poise -= 0.15f * worth * behind * behind; if (f.poise <= 0f && f.open <= 0f) Stumble(f, way); else if (f.mood == Mood.Fight && f.bound <= 0f) Walk(f, new Vector3(way.x, 0, way.z) * (0.10f * worth)); return; }          // a hundred and fifty kilos: he feels it, and enough of it has him on one knee
            if (f.bound > 0f) return;                         // stuck fast: he rocks, and stands there for the next one
            if (how == Swing.Upper && worth > 0.5f) { Lift(f, at, k, i); return; }
            if (behind > 1.7f && worth > 0.5f) { Send(f, how, 0.7f); return; }          // that fast, and nobody stays on his feet
            f.vel = Vector3.zero; f.cool = Mathf.Max(f.cool, 0.6f); f.Turn(Mood.Reel);
        }

        // --- the beat ---------------------------------------------------------------------------------------------------------------

        /// What the string asks for. Any: start with whatever you like. low: at his belly. ask: seconds it has been showing.
        public Swing due; public bool low; public float ask; string _tune = ""; int _note, _miss, _lastHand = 1; Foe _blown; float _blownAt = -9f; readonly List<string>[] _bag = { new List<string>(), new List<string>(), new List<string>(), new List<string>() };
        const float WAITS = 3.2f, ON = 1.6f, OFF = 0.25f, READY = 18f;          // seconds a string waits for you; what a punch does along the mark, and one that does not; so little left in him, and the star shows
        /// J straight, H a hook with the other hand than the last one, U uppercut, B both fists, W a web to bring him back, T one that wraps him up where he stands, F one that has him head over heels. Small letters: at the belly. The first punch of all is yours.
        static readonly string[] Tunes = {
            "JH", "HH", "JJH", "HJU", "HHJ", "jhU", "JUH", "hHU", "UJH", "HJHJ", "JHJU", "jjHU", "UHJ", "hjHH",
            "TJJH", "THH", "HTJU", "JTHJ", "TjjU", "JHTJJ", "UTHH",
            "FJ", "FHH", "JFU", "HFJH", "JJFH",
            "BWJ", "BWH", "BWU", "JBWH", "HBWU", "jBWH", "hBWJ", "UBWJ", "TJBWH", "FHBWJ" },
            /// The big one: all of it at his belly, and no string takes him off his feet for long.
            Giant = { "jjb", "jhu", "hhjb", "jfju", "fjh", "fhu", "tjhb", "tjjhu", "jtjhj", "hhtju", "jhjhb", "bjju", "fjtjb", "ujjh", "bhhj" },
            Above = { "JJH", "HHU", "JHJ", "HUH", "jHH", "UJH", "HhJ", "JUJ", "jjU", "BWH", "BWU", "JBWJ", "HBWH", "UBWJ", "HHBWJ", "JBWHU" };

        /// The mark somebody shows. The star is his own, whatever the string asks for.
        public Swing next { get { Foe f = Cue; return f == null ? due : Wants(f); } }
        Swing Wants(Foe f) => f == Bag ? Swing.Jab : free ? Spent(f) ? Swing.Last : Asks(f.opening) : due == Swing.Web && f == _blown && (f.mood != Mood.Reel || Wraps) ? Swing.Web : Spent(f) ? Swing.Last : due;
        static float Nearly(Foe f) => f.heavy ? 55f : READY;
        bool Spent(Foe f) => pure && f.health < Nearly(f) && !f.Flies && (free || f != mark && f != up || due == Swing.Any || _fresh || _over > 1);          // in the middle of a string it goes on to its end first, two more at most
        bool _fresh; int _over;          // fresh: a new string that nothing has been done with yet. over: marks he has had since he was nearly done
        /// The last of them all. He goes down with a bang or not at all.
        bool Lone(Foe f) { if (!pure || !final || f.Flies) return false; foreach (Foe e in foes) if (e != f && !e.Flies && (e.mood != Mood.Out || e.act != null) && !e.beaten) return false; return true; }          // whoever is beaten and still in the air does not count
        public bool final = true;          // nobody comes after these

        void Lost() { due = Swing.Any; ask = 0f; _fresh = false; _over = 0; _miss = _note = passes = 0; _tune = ""; _blown = _to = _owes = null; _due = false; _webs = 'W'; if (pure) beat = 0; }
        /// Somebody has just had his big move: the next one in front of you is a web away. Or walk up and hit him, as ever.
        void Chain()
        {
            if (!pure || lost || due != Swing.Any || up != null || _clock - _endAt > 2f) return; Foe best = null; float near_ = 9f;
            foreach (Foe f in foes) { if (f.act != null) { _endAt = _clock; return; } if (!f.Up && f.mood != Mood.Down || f.Flies || f.heavy || f.beaten || f.bound > 0f) continue; Vector3 d = f.Middle - head; float far = G.Flat(d); if (G.Dot(G.Norm(new Vector3(d.x, 0, d.z)), G.Norm(new Vector3(_look.x, 0, _look.z))) < 0.6f) continue; if (far < 1.5f && f.Up) return; if (far > 1.9f && far < near_ && Sees(f, chest)) { best = f; near_ = far; } }          // somebody within reach: hit him
            if (best == null) return; _webs = 'W'; _endAt = _blownAt = -9f; _blown = best; due = Swing.Web; low = false; ask = 0f; _string = WAITS;
        }
        float _endAt = -9f;
        /// In a lesson: the only string there is. Never one of nothing but webs.
        public string tune;
        /// Every one of them once before any comes back.
        string Deal(int air) { if (tune != null && air == 0) return tune; if (air == 0 && flows && Left > 1 && _r.Next() < OFTEN) air = 3; List<string> b = _bag[air]; if (b.Count == 0) b.AddRange(air == 1 ? Above : air == 2 ? Giant : air == 3 ? Passes : Tunes); int k = (int)(_r.Next() * b.Count) % b.Count; if (b[k] == _tune) k = (k + 1) % b.Count; string t = b[k]; b.RemoveAt(k); return t; }
        void Ask(int hand)
        {
            if (free) { _lastHand = hand; return; } ask = 0f; _miss = 0; _lastHand = hand; if (_note >= _tune.Length) { if (_tune != "") tunes.Add(_tune); if (up != null && _tune != "") { due = Swing.Last; low = false; return; } _tune = Deal(up != null ? 1 : mark != null && mark.heavy ? 2 : 0); _note = 0; _fresh = true; } else _fresh = false;
            _to = null; bool pass = _tune[_note] == '+'; if (pass) _note++; pass |= _due; char c = _tune[_note++]; low = char.IsLower(c); c = char.ToUpperInvariant(c); _webs = c; if (c == 'T' || c == 'F') _blown = up ?? mark; if (up != null && c == 'W') { _blown = up; _blownAt = _clock; } due = c == 'H' ? hand == 0 ? Swing.Left : Swing.Right : c == 'U' ? Swing.Upper : c == 'B' ? Swing.Both : c == 'W' || c == 'T' || c == 'F' ? Swing.Web : Swing.Jab; if (due == Swing.Web && !Webbable(_blown)) Ask(hand); _due = pass && flows && up == null && !Pass(mark);
        }
        char _webs = 'W'; public readonly HashSet<string> tunes = new HashSet<string>();          // what the web of the moment does; the strings you have got to the end of in this fight
        bool Wraps => _webs == 'T' || _webs == 'F'; bool Near(Foe f) => Wraps && f.Up && G.Flat(f.Middle - head) < 3.5f;
        bool Webbable(Foe f) { if (f == null || f.beaten || !foes.Contains(f)) return false; if (f.act != null) return true; if (f.mood == Mood.Out) return false; float far = G.Flat(f.Middle - head); return _clock - _blownAt < 0.7f || (far > 1.3f || !f.Up || Near(f)) && far < 11f && Sees(f, chest); }          // on the floor right in front of you: up he comes. In the middle of a move he comes back out of: the sign waits for him

        /// Who shows where the next one goes. Look at somebody else, and it is his.
        public Foe Cue
        {
            get
            {
                if (!pure || lost) return null; if (_shown != null && _shown.act != null && (To == null || Bagged(_shown))) return Bag; if (up != null) return due != Swing.Any && !up.beaten ? up : null; if (due == Swing.Web && Webbable(_blown)) return _blown; if (To != null) return _to;
                Foe f = locked; return f != null && (due != Swing.Any && due != Swing.Web || Spent(f)) && f.Up && !f.Flies && !f.beaten && !f.parry && (near || G.Flat(f.Middle - head) < (f.heavy ? 2.4f : 2f)) && !Guarded(f, head) ? f : null;
            }
        }

        /// Is that the way it goes? A real arm goes round in a bow, not along a ruler, and only a swing that is clearly another one is no. The second try has it easier and the third always counts, for whoever has had the time to see it: a mark never keeps you waiting.
        bool Fits(int i, Vector3 way, Foe f, Swing how, Swing want)
        {
            if (want == Swing.Any || want == Swing.Last) return true; if (want == Swing.Web) return false; bool again = _miss > 0 && ask > 0.6f; if (_miss > 1 && ask > 0.9f) return true;
            Vector3 ahead = f.Middle - head; ahead.y = 0f; ahead = G.Norm(ahead); var side = new Vector3(-ahead.z, 0, ahead.x);
            bool Goes(Vector3 to, float much, float least) { float m = again ? much * 0.6f : much; (float w, float past, bool late) = Bow(i, to, m); return w > least && (w > past * m || late); }
            if (want == Swing.Both) return how == Swing.Both || _hitT[1 - i] < 0.4f || _moving[1 - i] && G.Dot(Went(1 - i, 0.2f), ahead) > 0.06f;          // two hands never land in the same frame
            if (want == Swing.Upper) return how == Swing.Upper || Goes(G.Up, 0.42f, 0.09f);
            if (want == Swing.Jab) return !(how == Swing.Upper || how == Swing.Left || how == Swing.Right) || again || G.Dot(G.Norm(Went(i, 0.2f)), ahead) > 0.35f;
            return how == want || Goes(want == Swing.Left ? side * -1f : side, 0.40f, 0.08f) || again && Goes(want == Swing.Left ? side : side * -1f, 0.8f, 0.12f);          // round the other way, twice: you mean a hook
        }
        const float SOON = 0.22f;          // seconds a mark has to show before a swing can have been about it: nobody is faster than that
        /// Seconds since a swing went another way than the mark: it shakes its head at you.
        public float off = 9f;

        float Hard => level == 0 ? 1.25f : level == 2 ? 0.8f : 1f;          // how much of a punch counts: on hard they take more

        /// A punch, in the rhythm of the fight. Along the mark it does more and the next one shows. Any other does a quarter, the mark waits, and the star does not come from it.
        void Beat(int i, Foe f, Part where, Vector3 at, Vector3 way, Swinger p, Swing how)
        {
            if (free) { FreeHit(i, f, where, at, way, p, how); return; } if (f.parry) { Turned(f, i, way, true, p); return; }          // you got there first
            bool air = f == up, passed = f == To; Swing want = Spent(f) ? Swing.Last : !air && (due == Swing.Web || !passed && To != null) ? Swing.Any : due; bool on = (f.Up || air) && !f.Flies && !f.beaten && (f.bound <= 0f || f.tied || want == Swing.Last) && (want == Swing.Any || due == Swing.Any || ask > SOON) && (Repaid(f) || Fits(i, way, f, how, want)); if (f.Up && !f.beaten) Take(f); if (f.Up || air) _string = WAITS;
            trace?.Invoke($"beat {beat}: wants {want}, went {how}, hand {i}, {(on ? "right" : "other")}, {_peak[i]:0.0} m/s, {ask:0.00} s"); if (on && passed && _owes != f) { passes++; tempo.Gain(5f); Tell(Hit.Flow, at, Mathf.Min(1f, passes / 5f), f, i, way); } bool paid = on && Repaid(f); if (paid) Repay(i, f, at, way); if (on && want == Swing.Last) { Ending(i, f, at, way, p, how); return; }
            bool first = want == Swing.Any, other = !on && Cue == f && ask > SOON; if (!air) Struck(i, f, where, at, way, p, _peak[i], 1f, (other && want != Swing.Both ? OFF : on && !first ? f.heavy ? GIANT : ON : 1f) * (f.tied ? 1.25f : 1f) * (paid ? REPAY : 1f) * Hard, f.mood != Mood.Down || Lone(f)); if (other && !air && f.health < Nearly(f)) f.health = Nearly(f); if (!air && f.Up && !f.heavy && !f.Flies && !f.beaten && (f.bound <= 0f || f.tied) && (on && want == Swing.Upper || how == Swing.Upper)) { if (f.tied) Untie(f); _risen = f; _risenAt = _clock; f.body.Hit(at, G.Up * 3f, 0.3f); }          // any uppercut: A or X now, and up you go with him
            if (!on) { if (other) { _miss++; if (want != Swing.Both) { off = 0f; Tell(Hit.Off, at, 1f, f, i, way, want); } if (trace != null) { string path = ""; for (int k = 28; k >= 0; k -= 4) { Vector3 q = _trail[i, (_head[i] - k + KEEPS) % KEEPS].at; Vector3 ah = G.Norm(new Vector3(f.Middle.x - head.x, 0, f.Middle.z - head.z)); path += $" ({G.Dot(q, new Vector3(-ah.z, 0, ah.x)):0.00} {q.y:0.00} {G.Dot(q, ah):0.00})"; } trace($"not {want}: side, up, ahead{path}"); } } return; }
            if (due == Swing.Any) { beat = _note = 0; _tune = ""; } beat++; if (f.health < Nearly(f)) _over++; f.struck = 1.2f; if (!first) { tempo.Gain(3f); _stop = Mathf.Max(_stop, 0.07f); Tell(Hit.Along, at, Mathf.Min(1f, beat / 7f), f, i, way, want); }
            if (want == Swing.Both) { _rest[0] = Mathf.Max(_rest[0], 0.3f); _rest[1] = Mathf.Max(_rest[1], 0.3f); if (f.heavy) f.body.Hit(at, way * 6f, 0.6f); else if (!air) { if (f.tied) Untie(f); Send(f, Swing.Both, 1.45f); _blown = f; _blownAt = _clock; } else if (_note < _tune.Length && _tune[_note] == 'W') _apart = 1.55f; }
            bool end = Notes(_tune) > 2 && _note >= _tune.Length; Ask(i); if (f.heavy) { Batter(f, want, end, way, p); return; } if (!end || air || !f.Up || f.beaten || f.health < READY) { if (end && f.tied) Untie(f); return; }
            if (f.tied) Untie(f); if (want == Swing.Left || want == Swing.Right) Perform(Act.Spin, f, want == Swing.Left ? 1f : -1f, p); else if (want == Swing.Jab) Perform(Act.Snapback, f, 1f, p);          // the end of a string shows on him, and he comes out of it on his feet
        }

        /// What the big one shows of it. A third gone, and off comes his helmet; two thirds, and he goes over like a tree; the end of a string has him on one knee. No room for it: he stumbles.
        void Batter(Foe f, Swing want, bool end, Vector3 way, Swinger p)
        {
            int s = f.health > f.can.health * 0.65f ? 0 : f.health > f.can.health * 0.33f ? 1 : 2; bool worse = s > f.stage && !Spent(f); if (!worse && !end || f.beaten) return; if (f.tied) Untie(f); float side = want == Swing.Left ? -1f : 1f; if (!worse && Spent(f)) return;
            Act a = !worse ? want == Swing.Upper ? Act.Totter : want == Swing.Left || want == Swing.Right ? Act.Lurch : Act.Buckle : f.stage == 0 && f.gear ? Act.Helmet : Act.Timber;
            if (worse) { f.stage = a == Act.Helmet ? 1 : s; _stop = 0.14f; slow = Mathf.Max(slow, 0.45f); _slowRest = Mathf.Max(_slowRest, 2f); tempo.Gain(12f); Earn(3); Tell(Hit.Crit, f.Middle, 1f, f, 0, way); } if (!Perform(a, f, side, p)) Stumble(f, way);
        }
        const float GIANT = 5.2f;          // what a mark does to the big one: about eight of them and the next thing happens to him

        /// The star, and that one is yours: how you swing says how he goes. One of the big moves when there is room for it, and off his feet the way your arm went when there is not.
        void Ending(int i, Foe f, Vector3 at, Vector3 way, Swinger p, Swing how)
        {
            bool last = Lone(f); lastEnd = how; _hitT[i] = 0f; _rest[0] = Mathf.Max(_rest[0], 0.2f); _rest[1] = Mathf.Max(_rest[1], 0.2f); Count(1f); Landed(f); tempo.Gain(12f); f.from = way;
            _stop = 0.14f; slow = Mathf.Max(slow, last ? 1.2f : 0.45f); _slowRest = Mathf.Max(_slowRest, 2f); _safe = Mathf.Max(_safe, 0.4f); _gap = Mathf.Max(_gap, 0.6f); f.bound = f.stun = 0f; f.kicked = 0.2f; f.health = 0f; f.beaten = true;
            trace?.Invoke($"the end: {how}{(last ? ", the last one" : "")}"); Tell(Hit.Ending, at, last ? 1f : 0.8f, f, i, way, how); Tell(Hit.Finish, at, last ? 1f : 0.8f, f, i, way, how);
            if (!Play(f, how, last, p)) { if (f.heavy) { Launch(f, Where(f, Swing.Jab) * 3f + G.Up * 2.5f); f.smash = true; } else if (f == up) Smash(f, way, i, p); else { f.body.Hit(at, way * 5f, 1f); if (how == Swing.Upper) Lift(f, at, 1f, i); else Send(f, how, 1.35f); } } int kept = beat, went = passes; Take(null); Lost(); _endAt = _clock; GoOn(f, i, kept); if (To != null) passes = went;
        }

        /// Out of the web with him, before he goes anywhere.
        void Untie(Foe f) { f.bound = 0f; f.tied = false; f.shots = 0; f.globs.Clear(); Tell(Hit.Burst, f.Middle, 0.7f, f); }
        float _apart;          // in the air: how much further off he is, until your web has him back

        /// Your web is on somebody who was sent off: in he comes, and the string goes on.
        void Calls(int i, Foe f, Vector3 n, float dist)
        {
            _pulled[i] = true; _tug[i] = float.NegativeInfinity; bool asked = due == Swing.Web, here = asked && Wraps && f.Up;
            if (f == up) { _apart = 0f; Drop(f); Tell(Hit.Yank, f.Middle, 1f, f, i); _upT = Mathf.Max(_upT, 1.8f); f.body.Hit(f.Middle, n * 5f, 0.5f); }
            else if (here) { Drop(f); if (_webs == 'T' || !Perform(f.heavy ? Act.Knees : Act.Flip, f, 1f, f.actBy ?? _me)) { f.bound = 3f; f.tied = true; f.vel = Vector3.zero; f.cool = Mathf.Max(f.cool, 2f); Tell(Hit.Tie, f.Middle, 1f, f, i); } }
            else Yank(i, f, f, n, dist, 5f, false); _call = -1; if (!asked) return; trace?.Invoke("pulled in");
            _used[i] = _began[i]; beat++; _string = WAITS; tempo.Gain(3f); Tell(Hit.Along, f.At(Part.Body), Mathf.Min(1f, beat / 7f), f, i, n, Swing.Web); _blown = null; Ask(_lastHand);
        }
        int _call = -1;

        /// He lands on his feet right in front of you, and has no idea where he is. Dragged over the floor he may stop a bit short: there will do.
        void Arrive(Foe f, Flesh b, float dt)
        {
            f.comes -= dt; if (f.mood != Mood.Air && f.mood != Mood.Down || f.grabbed > 0f || f.beaten) { f.comes = 0f; return; } Vector3 m = b.Middle, d = m - head; d.y = 0f; float far = G.Len(d), y = world.FloorBelow(m + G.Up * 0.3f); if (far > (f.comes < 0.5f || f.mood == Mood.Down ? 2.1f : 1.35f) || far < 0.05f || m.y - y > 1.7f || Mathf.Abs(y - _posWas.y) > 0.5f) return;
            Vector3 v = b.Vel, to = head + d * (Mathf.Max(far, f.radius + Berth + 0.05f) / far); f.comes = f.juggle = 0f; Drop(f); f.yaw = Mathf.Atan2(d.x, d.z); f.pos = f.was = f.floorAt = Beside(f, new Vector3(to.x, y, to.z)); f.home = y; f.body.Lie(f.pos); f.rise = f.rose = 0.35f; f.vel = new Vector3(v.x, 0, v.z) * 0.15f; f.hot = false; f.Turn(Mood.Reel); f.struck = 1.4f; f.cool = Mathf.Max(f.cool, 1.4f); f.go = false;
            Tell(Hit.Touch, f.Middle, 1f, f); Take(f); _string = WAITS; ask = 0f; if (free) Show(f, Opening.Face); else if (due == Swing.Any) { beat = 0; Ask(_lastHand); }
        }

        /// The last of them does not get away over the edge: your web has him, and he is back in front of you for the end he has coming.
        bool Back(Foe f, Vector3 m)
        {
            if (f.vel.y >= 0f || f.beaten || f.Up || f.mood == Mood.Out || f.backs > 3 || f.grabbed > 0f || m.y > f.home + 1.2f || !Lone(f) || _posWas.y < f.home - 0.5f || _posWas.y > f.home + 8f || world.FloorBelow(m + G.Up * 0.3f) > f.home - 1.4f) return false;
            Vector3 d = m - head; d.y = 0f; float far = G.Len(d), takes = m.y < f.home - 0.5f ? 1.6f : 0.9f, turn = 9f; if (far > 14f) return false; f.backs++; d = far > 0.05f ? d / far : _front;
            foreach (float r in AROUND) if (Roof(head + new Basis(G.Up, r) * d * 1f, f.home) && Roof(head + new Basis(G.Up, r) * d * 1.4f, f.home)) { turn = r; break; }          // you may be at the edge yourself: wherever there is roof next to you, or else where he last stood
            Vector3 to = (turn < 8f ? head + new Basis(G.Up, turn) * d * 1f : f.floorAt) - m; to.y = 0f; Launch(f, to / takes + G.Up * (0.5f * T.GRAVITY * takes + (f.home + 0.9f - m.y) / takes)); f.open = 1.2f; f.comes = takes + 0.6f; f.hot = f.smash = false; _back = f; _backAt = _clock; Tell(Hit.Yank, m, 1f, f); trace?.Invoke($"back over the edge from {far:0.0} m");
            for (int i = 0; i < 2; i++) if (on[i] == null && lines[i].state == LineState.Idle && hold[i] == null && grip[i] == null) { Vector3 at = _posWas + _own + _trail[i, _head[i]].at; on[i] = f; part[i] = Part.Body; _pulled[i] = true; lines[i].Fire(at, m, Vector3.zero); lines[i].Fly(9f, at); break; }
            return true;
        }
        static readonly float[] AROUND = { 0f, 0.6f, -0.6f, 1.2f, -1.2f, 1.8f, -1.8f, 2.4f, -2.4f }; bool Roof(Vector3 at, float y) => Mathf.Abs(world.FloorBelow(new Vector3(at.x, y + 0.6f, at.z)) - y) < 0.3f;
        Foe _back; float _backAt = -9f;

        const float LIGHT = 3f, SOLID = 9f, FACE = 1.45f, USUAL = 5.7f, WORTH = 8.6f, STEEP = 1.8f;          // LIGHT, SOLID: what a thing in your hand takes at 1.5 m/s and at 6, out of a thug's 60. A fist: WORTH at the speed people really punch at, and STEEP says how much more a harder one does: a tap 3, half as fast again 18
        static float Bite(float speed) => WORTH * Mathf.Clamp(Mathf.Pow(speed / USUAL, STEEP), 0.3f, 2.5f);
        /// A fist, or what is in it, and nothing else: how fast it was, how heavy, and where it landed. His body does the rest, on his feet or off them.
        void Struck(int i, Foe f, Part where, Vector3 at, Vector3 way, Swinger p, float fast, float weight = 1f, float worth = 1f, bool stands = false)
        {
            float speed = fast * Mathf.Clamp(1f + Mathf.Max(0f, G.Dot(p.vel - p.groundVel, way)) / 12f, 1f, _clock - _wentAt < 0.6f ? 1.15f : 1.5f), k = Mathf.Clamp01((speed - 1.5f) / 4.5f); bool face = where == Part.Head;          // running or swinging into it helps, up to half as much again
            float much = (hold[i] != null ? Mathf.LerpUnclamped(LIGHT, SOLID, Mathf.Clamp((speed - 1.5f) / 4.5f, 0f, 1.4f)) : Bite(speed)) * weight * worth * (face ? FACE : where == Part.Legs ? 0.6f : 1f) * (f.heavy ? 0.6f : 1f) * (f.mood == Mood.Down ? 0.5f : 1f);
            _hitT[i] = 0f; Count(k); Landed(f); f.struck = 0.5f; f.from = way; Tell(Hit.Punch, at, 0.3f + 0.7f * k, f, i, way, Swing.Any); if (speed > USUAL * 1.25f) Tell(Hit.Crit, at, Mathf.Clamp01(speed / (USUAL * 1.8f)), f, i, way); trace?.Invoke($"hit: {where}, {speed:0.0} m/s, {much:0} of {f.health:0}, {f.mood}{(grip[0] == f || grip[1] == f ? ", held" : "")}{(_clock - _wentAt < 0.6f ? $", {(_clock - _wentAt) * 1000f:0} ms after the lunge" : "")}");
            f.body.Hit(at, way * (Mathf.Min(speed, 5f) * (face ? 1.6f : 1.4f) * (f.heavy ? 0.5f : 1f) * Mathf.Sqrt(weight)), 0.5f + 0.3f * k); if (f.beaten) return;
            f.health -= much; if (f.heavy && f.gear && f.health < f.can.health * 0.5f) Bare(f, way * 3f);
            if (stands || Lone(f)) f.health = Mathf.Max(1f, f.health);
            if (f.health < 1f) { f.health = 0f; f.beaten = true; f.bound = f.stun = 0f; tempo.Gain(12f); if (Left <= 1) { slow = Mathf.Max(slow, 1f); _slowRest = Mathf.Max(_slowRest, 2f); } Tell(Hit.Finish, at, Left <= 1 ? 1f : 0.8f, f, i, way, Swing.Any); if (f.mood != Mood.Down) Topple(f, new Vector3(way.x, 0, way.z) * (1f + k)); return; }          // out on his feet: the legs go, and he drops the way he was leaning
            if (f.Up && !f.heavy && f.bound <= 0f && k > 0.35f) { f.vel = Vector3.zero; f.Turn(Mood.Reel); f.cool = Mathf.Max(f.cool, 0.35f); }          // a good one stops whatever he was doing
        }

        /// Which way he goes for a swing like that, over the ground.
        Vector3 Where(Foe f, Swing how) { Vector3 ahead = f.Middle - head; ahead.y = 0f; ahead = G.Norm(ahead); var side = new Vector3(-ahead.z, 0, ahead.x); return how == Swing.Left ? G.Norm(ahead * 0.4f - side) : how == Swing.Right ? G.Norm(ahead * 0.4f + side) : how == Swing.Over ? ahead * 0.4f : ahead; }

        /// Off his feet the way your arm went, and whoever stands there goes with him.
        void Send(Foe f, Swing how, float far = 1f)
        {
            Vector3 to = Where(f, how); bool round = how == Swing.Left || how == Swing.Right;
            Topple(f, how == Swing.Over ? to * 1.2f - G.Up * 3f : round ? to * (3.4f * far) : to * (3.8f * far) + G.Up * 0.8f);
            f.hot = true; f.smash = how == Swing.Over;
        }

        /// The last one he needed.
        void End(Foe f, Swing how, int hand, Vector3 at, Vector3 way, Swinger p)
        {
            lastEnd = how; if (mark == f) Take(null); _rest[0] = Mathf.Max(_rest[0], 0.2f); _rest[1] = Mathf.Max(_rest[1], 0.2f); bool last = Left <= 1;
            Earn(3); tempo.Gain(12f); _stop = 0.14f; slow = Mathf.Max(slow, last && !f.heavy ? 1.2f : 0.3f); _slowRest = Mathf.Max(_slowRest, 2f); _safe = Mathf.Max(_safe, 0.4f); _gap = Mathf.Max(_gap, 0.7f);
            Tell(Hit.Finish, at, last ? 1f : 0.8f, f, hand, way, how); f.body.Hit(at, way * 5f, 1f); f.bound = f.stun = 0f; f.kicked = 0.2f;
            if (f.heavy)
            {
                if (_big) { f.health -= 170f; if (f.health >= 1f) { Stumble(f, way); return; } }
                f.health = 0f; f.beaten = true; if (f.Up) { Launch(f, Where(f, Swing.Jab) * 3f + G.Up * 2.5f); f.smash = true; } return;
            }
            f.health = 0f; f.beaten = true;
            if (f.mood == Mood.Down) { Shake(f, f.pos, 3.2f); f.body.Hit(at, G.Up * -5f, 0.6f); return; }
            if (how == Swing.Upper) Lift(f, at, 1f, hand); else Send(f, how);
        }

        /// The big one, down on one knee and wide open.
        void Stumble(Foe f, Vector3 way, float open = 1.9f)
        {
            f.poise = 1f; f.stun = 0f; f.open = Mathf.Max(f.open, open); f.from = way; f.vel = Vector3.zero; f.Turn(Mood.Reel); f.t = -1.2f; f.struck = 2f; f.cool = Mathf.Max(f.cool, 0.4f); f.rush = Mathf.Max(f.rush, 1.5f); Tell(Hit.Stumble, f.Middle, 1f, f, -1, way);
        }

        /// Up he goes, by himself. Go with him, or web him down.
        void Lift(Foe f, Vector3 at, float k, int hand)
        {
            float room = world.Raycast(f.Middle, G.Up, 4f) ? Mathf.Max(0.3f, world.hitT - 0.9f) : 3.1f;
            for (int i = 0; i < 2; i++) { f.body.held[i] = -1; if (grip[i] == f) grip[i] = null; }
            f.bound = 0f; f.juggle = 0f; f.floorAt = f.pos; Launch(f, Where(f, Swing.Jab) * 0.5f + G.Up * Mathf.Min(6.5f + 1.5f * k, Mathf.Sqrt(2f * T.GRAVITY * room))); f.hot = true; _risen = f; _risenAt = _clock; Tell(Hit.Launch, at, k, f, hand, G.Up);
        }

        /// Somebody in the air already: he goes on from there, the way your arm goes.
        void Volley(int i, Foe f, Vector3 at, Vector3 way, float k, float behind, Swing how)
        {
            if (f.beaten) { f.body.Hit(at, way * (2f + 3f * k), 0.4f); Tell(Hit.Touch, at, k, f, i, way); return; }          // it is over: let him fall
            _hitT[i] = 0f; Count(k); Tell(Hit.Punch, at, 0.5f + 0.5f * k, f, i, way, how); Landed(f); f.health -= Mathf.Lerp(WEAK, STRONG, k) * 1.4f * behind * _zest; f.body.Hit(at, way * (3f + 4f * k), 0.6f);
            if (f.health < 1f) { f.health = 0f; f.beaten = true; Earn(3); tempo.Gain(12f); lastEnd = how; Tell(Hit.Finish, at, Left <= 1 ? 1f : 0.8f, f, i, way, how); }
            Vector3 to = Where(f, how); Launch(f, how == Swing.Upper ? to * 0.6f + G.Up * 5.5f : how == Swing.Over ? to * 2f - G.Up * 13f : how == Swing.Left || how == Swing.Right ? to * 8f + G.Up * 2f : to * 10f + G.Up * 2.2f); f.hot = true; f.smash = how == Swing.Over; if (how == Swing.Upper) f.juggle = 0.9f;
        }

        /// He lies there. One more from above and that was it.
        void Stomp(int i, Foe f, Vector3 at, Vector3 way, float k, float behind, Swinger p)
        {
            if (f.beaten || way.y > -0.3f) return; _hitT[i] = 0f; Count(k); Tell(Hit.Punch, at, 1f, f, i, way, Swing.Over); Landed(f);
            if (f.heavy) { f.health -= STRONG * 2f * behind * _zest; f.body.Hit(at, way * 6f, 0.5f); if (f.health >= 1f) return; }
            End(f, Swing.Over, i, at, way, p);
        }

        /// He stood there when the punch began, and the punch was real. His head may be anywhere just then, that does not matter.
        void Meant(int i, HandInput h, Swinger p)
        {
            Foe f = free ? Cue ?? locked : pure ? Cue : mark ?? locked; if (f == null || !f.Up || !f.calmed || f.Flies || _rest[i] > 0f || _used[i] == _began[i] || p.dash > 0f || G.Len(h.vel) < 1.8f || !Thrown(i) || Guarded(f, head) || pure && !free && !Repaid(f) && !Fits(i, G.Norm(h.vel), f, How(i, G.Norm(h.vel), f), next)) return;
            Vector3 to = f.pos - head, hand = p.pos + h.pos, at = hand - head, d = G.Norm(Went(i, 0.14f)); to.y = 0f; float far = G.Len(to); if (far > (f.heavy ? 1.6f : 1.3f) || far < 0.1f) return; to /= far;
            float reach = G.Dot(at, to), y = hand.y - f.pos.y; bool round = G.Dot(d, to) < 0.6f; if (reach < (round ? 0.42f : 0.46f) || round && far > f.radius + (free ? HOOKS : 0.65f) || G.Dot(d, to) < -0.25f || (round ? !Through(at, d, new Vector3(-to.z, 0, to.x)) : G.Flat(at - to * reach) > 0.26f * f.Scale) || y > f.calm[0].y + 0.2f || y < f.calm[2].y - 0.1f) return;
            bool face = (free ? Goes(i, f, hand) - f.pos.y : y) > f.calm[1].y; _rest[i] = 0.25f; _way[i] = d; Smack(i, f, face ? Part.Head : Part.Body, Front(f, face), d, Mathf.Max(0.4f, Mathf.Clamp01((_peak[i] - 1.5f) / 4.5f)), p);
        }

        // --- counters -----------------------------------------------------------------------------------------------------------

        /// Can this blow be turned round now? Only the ones from the side: whoever you are busy with does not hit back.
        /// The new rules: once it shows it stays until the blow is on you, so turning to look does not take it away. Red ones, nobody turns round.
        bool Open(Foe f) => pure ? f.Attacking && f.unseen && !f.landed && !f.heavy && !Blade(f) && !Shoots(f) && !Throws(f) && !Guarded(f, head) && G.Flat(f.Middle - head) < NEAR && (f.mood == Mood.Wind || f.t < Way(f).strike * 0.6f) : f.Attacking && f.unseen && !f.landed && up == null && G.Flat(f.Middle - head) < NEAR && (f.mood == Mood.Wind || f.t < Way(f).strike * 0.6f) && (level < 2 || f.t > 0f) && Hidden(f);          // on hard you have less time for it

        /// Somebody comes at you from the side: your arm straight out that way, and round you go to face them. Two on that side go down in one.
        void Counters(Swinger p, Controls c)
        {
            foreach (Foe f in foes) { bool can = Open(f); if (!f.Attacking) f.unseen = false; if (can && !f.parry) { f.parryAt = _clock; if (pure) _auto = Mathf.Max(_auto, 0.35f); } f.parry = can; }
            if (up != null || lost) return;
            for (int i = 0; i < 2; i++)
            {
                if (grip[i] != null || p.grabbing[i] || p.lines[i].state != LineState.Idle || _peak[i] < HARD) continue;
                Vector3 d = Went(i, 0.25f); float len = G.Len(d); if (len < 0.24f) continue; d /= len; var side = new Vector3(-c.look.z, 0, c.look.x);
                foreach (Foe f in foes)
                {
                    int to = SideOf(f); Vector3 at = pure ? G.Norm(new Vector3(f.Middle.x - head.x, 0, f.Middle.z - head.z)) : side * to;          // the new rules: at him, wherever you look by now
                    if (!f.parry || _began[i] < f.parryAt + (pure ? 0.05f : 0.12f) || G.Dot(d, at) < 0.62f || G.Dot(c.hands[i].pos - c.head, at) < (pure ? 0.42f : 0.48f)) continue;
                    Turned(f, i, d, true, p); turn = f; Tell(Hit.Behind, f.Middle, 1f, f, i, d); foreach (Foe q in foes) if (q != f && q.parry && SideOf(q) == to) Turned(q, i, d, false, p); return;
                }
            }
        }

        /// Their own blow, and yours on top of it.
        void Turned(Foe f, int hand, Vector3 way, bool main, Swinger p)
        {
            Vector3 at = f.At(Part.Head), away = f.Middle - head; away.y = 0f; away = G.Norm(away); f.parry = f.unseen = f.trying = false; f.landed = true; Count(1f); Earn(2); tempo.Gain(12f); _safe = Mathf.Max(_safe, 0.6f); _gap = Mathf.Max(_gap, wits ? 2f : 0.9f); _stop = 0.12f; slow = Mathf.Max(slow, 0.5f); _slowRest = Mathf.Max(_slowRest, 1.5f); _rest[hand] = 0.25f; _used[hand] = _began[hand];
            trace?.Invoke($"turned round: {f.kind}"); Tell(Hit.Counter, at, main ? 1f : 0.7f, f, hand, way); f.from = way; f.health = Mathf.Max(1f, f.health - 20f); f.body.Hit(at, way * 7f, 0.7f); f.vel = Vector3.zero;
            if (!main) { Topple(f, away * 2.4f + way * 2f + G.Up * 0.8f); f.hot = true; return; }
            f.Turn(Mood.Reel); f.struck = 1.4f; f.open = 2f; f.cool = Mathf.Max(f.cool, 1.5f); Take(f); _string = pure ? WAITS : STRING + 0.6f; if (pure) { if (due == Swing.Any) beat = 0; beat++; Ask(hand); if (free) Show(f, Opening.Wide); } Landed(f);          // and he is next, wide open
        }

        // --- two hands on somebody -----------------------------------------------------------------------------------------------

        /// Both fists full of them, and down: through the floor they go.
        void Slam(Swinger p, Controls c)
        {
            Foe f = grip[0]; if (f == null || f != grip[1] || f.heavy || f.mood == Mood.Out || f.beaten) return;
            if (c.hands[0].vel.y > -1.7f || c.hands[1].vel.y > -1.7f || Went(0, 0.2f).y > -0.16f || Went(1, 0.2f).y > -0.16f) return;
            Drive(f, p);
        }

        public void Drive(Foe f, Swinger p)
        {
            for (int i = 0; i < 2; i++) { f.body.held[i] = -1; grip[i] = null; _hitT[i] = 0f; _used[i] = _began[i]; }
            Tell(Hit.Drive, f.Middle, 1f, f); f.grabbed = 0f; Count(1f); Landed(f); End(f, Swing.Over, 1, f.Middle, G.Up * -1f, p);
        }

        // --- everything you have, all around you -----------------------------------------------------------------------------------

        /// Both fists into the ground with your focus full: the roof jumps, and so does everybody on it.
        void Quake(Swinger p, Controls c)
        {
            if (!tempo.Full || !p.grounded || grip[0] != null || grip[1] != null || up != null || !On) return;
            for (int i = 0; i < 2; i++) if (c.hands[i].pos.y > 0.62f || Went(i, 0.2f).y > -0.22f || c.hands[i].vel.y > -1.2f) return;
            Burst(p);
        }

        public void Burst(Swinger p)
        {
            Vector3 at = p.pos + new Vector3(head.x - p.pos.x, 0, head.z - p.pos.z); tempo.left = 0f; _safe = 1f; _gap = 1.5f; slow = Mathf.Max(slow, 0.8f); _stop = 0.16f; Count(1f); Tell(Hit.Quake, at, 1f, null, -1, G.Up);
            foreach (Foe f in foes)
            {
                if (f.mood == Mood.Out || f == up) continue; Vector3 d = f.Middle - at; if (Mathf.Abs(d.y) > (f.Flies ? 6f : 2.5f)) continue; d.y = 0f; float l = G.Len(d); if (l > 8f) continue; d = G.Norm(d); f.kicked = 0.4f; combo++;
                if (f.Flies) { f.beaten = true; f.home = -999f; Launch(f, d * 5f); continue; }
                if (f.heavy) { f.health -= 70f; f.open = 2.4f; f.from = d; f.vel = Vector3.zero; f.Turn(Mood.Reel); f.t = -1f; if (f.health <= 0f) { f.beaten = true; Launch(f, d * 3f + G.Up * 2f); } continue; }
                f.health -= 34f; if (f.health <= 0f) f.beaten = true; f.bound = 0f; Launch(f, d * (3.6f - 0.2f * l) + G.Up * 5.5f); f.hot = true;
            }
        }

        // --- web in the face ---------------------------------------------------------------------------------------------------------

        /// They cannot see a thing: hit them as fast as your arms go, and never mind doing the same thing twice.
        void Blind(Foe f, int hand, Vector3 way)
        {
            f.stun = f.heavy ? 2.2f : 3.4f; f.open = Mathf.Max(f.open, f.stun); f.cool = Mathf.Max(f.cool, f.stun); f.vel = Vector3.zero; if (f.Up) f.Turn(Mood.Fight); f.body.Hit(f.body.p[Flesh.HEAD] - way * 0.1f, way * 2.5f, 0.2f); Tell(Hit.Stun, f.body.p[Flesh.HEAD], 1f, f, hand, way);
        }
    }
}
