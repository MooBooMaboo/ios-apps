using UnityEngine;

namespace Duskline
{
    public partial class Fight
    {
        const float TWO_LEFT = 21f, NEAREST = 0.70f, WIDEST = 1.75f, WAITS_AT = 1.9f, SPOOKS = 2.5f, PASSES_BY = 1.5f, NERVES = 1.7f, SPOOKED = 0.75f, SAYS = 1.7f, EDGES = 1.6f, BEHIND = 3f, FLIES = 7f;
        Foe _comes, _speaker; float _angle, _angleWas; Vector3 _toward = new Vector3(0, 0, -1);

        void ClearHandoff() { _comes = _speaker = null; _angle = _angleWas = 0f; }

        bool Soon(Foe f) => f.opening == Opening.Spent || f.opening == Opening.Wide || f.opening == Opening.Under || f.health < Nearly(f) + TWO_LEFT;
        bool Steady(Foe f) => f.Up && !f.heavy && !f.Flies && !f.beaten && !f.Attacking && f.act == null && f.bound <= 0f && f.stun <= 0f && f.rise >= 1f && f != mark;

        float Shuffles(Foe f, float far, float pace) => beat > 0 && far < 4.5f && f != _comes && f != To && !(f.go && f.cool < 0.5f) ? Mathf.Min(pace, G.Dot(f.Middle - head, _toward) < -0.25f * far ? BEHIND : EDGES) : pace;


        static float Bearing(Vector3 from, Vector3 to) => Mathf.Atan2(G.Cross(from, to).y, G.Dot(from, to));

        void Comes()
        {
            _beside = null; if (beat == 0 || up != null) { _comes = null; return; }
            if (mark != null && mark.Up) { Vector3 d = mark.Middle - head; d.y = 0f; if (G.Len(d) > 0.1f) _toward = G.Norm(d); }
            if (_comes != null && (!Steady(_comes) || _comes == mark || G.Flat(_comes.Middle - head) > 7f)) _comes = null;
            if (_comes == null && mark != null && mark.Up && Soon(mark) && _to == null) Beckon();
            Sides(); if (_comes == null) return;
            _beside = _comes; _comes.slot = new Basis(G.Up, _angle) * _toward; _comes.cool = Mathf.Max(_comes.cool, 0.4f);
        }

        bool Brink(Foe f, Vector3 lean) { lean.y = 0f; lean = G.Norm(lean); return f.pos.y - world.FloorBelow(f.pos + lean * 0.9f + G.Up * 0.8f) > 0.6f || f.pos.y - world.FloorBelow(f.pos + lean * 0.5f + G.Up * 0.8f) > 0.6f; }
        static void Teeter(Flesh b, Vector3 lean) { lean.y = 0f; lean = G.Norm(lean); b.pushed = Vector3.zero; for (int k = 0; k < Flesh.N; k++) { float s = G.Dot(b.v[k], lean); if (s > -0.6f) b.v[k] -= lean * (s + 0.6f); } }

        void Knocks(Foe f)
        {
            Vector3 to = Where(f, Swing.Both); float room = 1f; for (float d = 0.6f; d < FLIES; d += 0.4f) if (Mathf.Abs(world.FloorBelow(f.pos + to * d + G.Up * 0.8f) - f.pos.y) > 0.6f) { room = d / FLIES; break; }
            if (room > 0.55f) { Send(f, Swing.Both, 1.45f * (room < 1f ? room - 0.15f : 1f)); return; }
            f.alone = true; for (int k = 0; k < Flesh.N; k++) f.body.v[k] = G.Limit(f.body.v[k], 1f); f.vel = f.velWas = Vector3.zero; Topple(f, to * -2.4f + G.Up * 0.6f, Flesh.HIP);
        }

        void Sides()
        {
            float left = 0f, right = 0f; foreach (Foe f in _line)
            {
                if (f == mark || f.heavy || f == _comes || f == _to || f.go && f.cool < 0.5f) continue; Vector3 d = f.Middle - head; d.y = 0f; float a = Bearing(_toward, G.Norm(d)), off = Mathf.Clamp(Mathf.Abs(a), 0.9f, 1.7f); bool l = a < 0f; float had = l ? left : right; if (had > 0f && off < had + 0.6f) off = had + 0.6f; if (l) left = off; else right = off;
                f.slot = new Basis(G.Up, l ? -off : off) * _toward;
            }
        }

        void Beckon()
        {
            float least = float.PositiveInfinity, at = 0f; foreach (Foe f in _line)
            {
                if (!Steady(f) || G.Flat(f.Middle - head) > 6f) continue; Vector3 d = f.Middle - head; d.y = 0f; float a = Bearing(_toward, G.Norm(d)), off = Mathf.Abs(a), cost = Mathf.Max(0f, Mathf.Max(NEAREST - off, off - WIDEST)) + 0.25f * Mathf.Abs(G.Len(d) - WAITS_AT);
                if (cost < least) { least = cost; at = a; _comes = f; }
            }
            if (_comes == null) return;
            float side = at < 0f ? -1f : 1f, to = Roll(NEAREST, WIDEST); if (Mathf.Abs(side * to - _angleWas) < 0.3f) to = to + 0.5f > WIDEST ? to - 0.5f : to + 0.5f;
            to = Mathf.Clamp(to, Mathf.Max(NEAREST, Mathf.Abs(at) - 1.2f), Mathf.Min(WIDEST, Mathf.Abs(at) + 1.0f)); _angle = _angleWas = side * Mathf.Clamp(to, NEAREST, WIDEST);
            trace?.Invoke($"next man {_comes.id} starts in, {_angle * 57.3f:0} degrees round, he has {mark.health:0} left and shows {mark.opening}");
        }

        void Leftover()
        {
            if (_to != null && !_to.Up) _to = null; if (beat == 0 || _to != null || up != null || mark != null && mark.Up && !mark.beaten) return;
            Foe best = null; float least = 5f; foreach (Foe f in foes) { float far = G.Flat(f.Middle - head); if (!f.heavy && f != mark && Opens(f) && (far < least || f == _comes)) { least = far; best = f; } }
            if (best != null) mark = best;
        }

        bool Busy(Foe f) => f.act != null || f.Attacking || f.mood == Mood.Air || f.react != React.None && f.joltT < 0.35f || f.spookT >= 0f && f.spookT < SPOOKED;

        void Company(float dt)
        {
            Leftover(); bool big = false; foreach (Foe f in foes) big |= Busy(f);
            if (_speaker != null && (!Steady(_speaker) || _speaker.says >= SAYS)) _speaker = null;
            _lull -= dt; if (big) _lull = Mathf.Max(_lull, 0.4f); if (_speaker == null && _lull <= 0f)
            {
                int n = 0; foreach (Foe f in foes) if (Steady(f) && f != _comes && f != _to && f.mood == Mood.Fight && f.stride < 0.6f && G.Flat(f.Middle - head) < 5f && _r.Next() * ++n < 1f) _speaker = f;
                if (_speaker != null) { _speaker.says = 0f; _speaker.said++; _lull = SAYS + Roll(0.5f, 1.8f); }
            }
            foreach (Foe f in foes)
            {
                if (f.Flies) continue; bool next = f == _comes || f == To;
                f.says = f == _speaker ? f.says + dt : Mathf.Max(f.says, SAYS); f.quiet = Mathf.MoveTowards(f.quiet, f == _speaker && !big ? 0f : f == mark || next ? 0.5f : 1f, dt * 5f); f.ready = Mathf.MoveTowards(f.ready, next && f.Up && !f.Attacking ? 1f : 0f, dt * 4f);
                f.nerves = Mathf.Max(0f, f.nerves - dt); if (f.spookT > -1f) { f.spookT += dt; if (f.spookT >= SPOOKED) f.spookT = -9f; else if (f.spookT > 0.05f && f.spookT < 0.34f && f.spook == 1 && f.Up && f.opening == Opening.None && !f.Attacking) Walk(f, f.spookBy * -(1.5f * dt)); }
                if (!f.Up || f.heavy || f.nerves > 0f || f.Attacking || f.act != null || f.bound > 0f || f.stun > 0f || f.rise < 1f || f.react != React.None || f.mood == Mood.Stand) continue;
                foreach (Foe a in foes)
                {
                    if (a == f || a.body == null || a.act == null && (a.mood != Mood.Air || G.Len(a.body.Vel) < 2.5f)) continue; Vector3 d = a.body.Middle - f.Middle; d.y = 0f; float far = G.Len(d); if (far > (a.act != null ? SPOOKS : PASSES_BY)) continue;
                    f.nerves = NERVES; f.spook = (f.spook + 1 + (_r.Next() < 0.5 ? 0 : 1)) % 3; f.spookT = -Roll(0f, 0.16f); f.spookBy = far > 0.05f ? d / far : f.Ahead; trace?.Invoke($"man {f.id} flinches, {far:0.0} m"); break;
                }
            }
        }
        float _lull;
    }
}
