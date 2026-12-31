using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// What ties a fight together. The next sign jumps to somebody else and you go after it, whoever has just missed you is wide open, and a big move leads straight on to the next one.
    public partial class Fight
    {
        /// flows: strings pass from one man to the next. repays: get out of the way of a blow, and his is the next one. In real fights, and in the lessons about them.
        public bool flows, repays;
        /// How many times in a row you have followed the sign to somebody else.
        public int passes;
        const float WIDE = -0.42f, OPEN = 2.4f, REPAY = 1.7f, HEALS = 8f, OFTEN = 0.65f;          // WIDE: how far round you the next one may stand. OPEN: seconds you have for somebody who missed you. REPAY: what that punch does on top. HEALS: what it gives you back. OFTEN: how many of the strings pass

        /// The letters are those of Tunes. A + and the next sign is on somebody else. With nobody there the string goes on where it is, and the one after that jumps.
        static readonly string[] Passes = {
            "J+J", "H+J", "J+H+J", "H+H+H", "JH+H", "HH+J", "JJ+HU", "HJ+JH", "J+J+U", "JB+J", "HB+HH", "jh+U", "JT+HJ", "JF+HH", "HU+JH", "JH+JH+J", "TJH+H", "jj+HB" };
        static int Notes(string tune) { int n = 0; foreach (char c in tune) if (c != '+') n++; return n; }

        Foe _to, _owes; float _owesAt = -9f; bool _due;          // _due: somebody else is next as soon as there is one
        /// Who has the next sign, as long as it is not on the one you have just hit.
        public Foe To => _to != null && Takes(_to) && due != Swing.Any && due != Swing.Web ? _to : null;
        /// On his feet, within one leap, and nothing in front of him.
        bool Takes(Foe f) => f.Up && !f.Flies && !f.beaten && f.act == null && !f.parry && G.Flat(f.Middle - head) < LUNGE && Mathf.Abs(f.pos.y - _posWas.y) < 1f && !Guarded(f, head);

        /// Who is next: the one you have to turn least for, and near rather than far. Nobody who is about to hit you.
        Foe Other(Foe but)
        {
            Foe best = null; float least = float.PositiveInfinity; Vector3 look = G.Norm(new Vector3(_look.x, 0, _look.z)); foreach (Foe f in foes)
            {
                if (f == but || f.heavy || f.Attacking || f.mood == Mood.Stand || f.rise < 1f || f.bound > 0f || !Takes(f)) continue; Vector3 d = f.Middle - head; d.y = 0f; float a = G.Dot(G.Norm(d), look), s = G.Len(d) * 0.3f + Mathf.Acos(Mathf.Clamp(a, -1f, 1f)) * 2f; if (free && f == _comes) s -= 3f;
                if (a > WIDE && s < least && Sees(f, chest) && Free(f)) { least = s; best = f; }
            }
            return best;
        }

        /// While a string is going one of the others steps up beside the one you are hitting, where you can see him: he is the next. The rest stay all around you.
        void Steps()
        {
            if (free) { Comes(); return; } _beside = null; if (beat == 0 || mark == null || !mark.Up || up != null) return; Vector3 to = mark.Middle - head; to.y = 0f; to = G.Norm(to); float most = -9f; foreach (Foe f in _line)
            {
                if (f == mark || f.heavy || f.Attacking || f.bound > 0f || G.Flat(f.Middle - head) > 6f) continue; Vector3 d = f.Middle - head; d.y = 0f; float a = G.Dot(G.Norm(d), to) + (f == _besideWas ? 0.5f : 0f); if (a > most) { most = a; _beside = f; }
            }
            _besideWas = _beside; if (_beside == null) return; Vector3 way = _beside.Middle - head; float s = G.Cross(to, way).y < 0f ? -1f : 1f; _beside.slot = new Basis(G.Up, s * 0.80f) * to;
        }
        Foe _beside, _besideWas;

        /// The sign jumps over to him. He waits for you, he does not hit you on your way there.
        bool Pass(Foe from)
        {
            _to = Other(from); if (_to == null) return false; if (free) { due = Swing.Jab; low = true; Show(_to, Opening.Belly); } if (due == Swing.Both) due = Swing.Jab; _to.cool = Mathf.Max(_to.cool, 0.7f); tempo.Gain(3f); Tell(Hit.Next, from != null ? Front(from, true) : head + _look * 0.8f, 0f, _to); trace?.Invoke($"passes on, {G.Flat(_to.Middle - head):0.0} m"); return true;
        }

        /// That was the end of one of them, and the string does not stop for it.
        void GoOn(Foe f, int hand, int kept) { if (!flows || lost || up != null || Other(f) == null) return; if (free) { beat = kept; _string = WAITS; Pass(f); return; } Ask(hand); beat = kept; _string = WAITS; Pass(f); }

        /// He hit nothing but air. For a moment he is all yours.
        void Missed(Foe f)
        {
            if (!repays || !pure || lost || f == null || up != null || f.Flies || !f.Up || f.beaten || f.act != null || G.Flat(f.Middle - head) > LUNGE - 0.5f || Mathf.Abs(f.pos.y - _posWas.y) > 1f || !Free(f)) return;
            _owes = _to = f; _owesAt = _clock; f.open = Mathf.Max(f.open, OPEN); f.struck = Mathf.Max(f.struck, 1.2f); f.cool = Mathf.Max(f.cool, 1.4f); _gap = Mathf.Max(_gap, 0.5f); _auto = Mathf.Max(_auto, 0.45f);
            if (free) { due = Swing.Both; low = false; Show(f, Opening.Wide); } else if (due == Swing.Any || due == Swing.Web || f.heavy) { if (due == Swing.Any) beat = 0; _tune = ""; _note = 0; _blown = null; due = Swing.Jab; low = f.heavy; _fresh = true; }
            ask = 0f; _miss = 0; _string = WAITS; Tell(Hit.Next, head + _look * 0.8f, 1f, f); trace?.Invoke($"missed you: {f.kind}");
        }
        /// Paid back in time? He is so close by then that any punch will do.
        bool Repaid(Foe f) => f == _owes && _clock - _owesAt < OPEN;
        void Repay(int i, Foe f, Vector3 at, Vector3 way) { _owes = null; focus = Mathf.Min(FOCUS, focus + HEALS); tempo.Gain(8f); slow = Mathf.Max(slow, 0.18f); Tell(Hit.Repay, at, 1f, f, i, way); }
    }
}