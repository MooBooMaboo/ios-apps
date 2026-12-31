using UnityEngine;

namespace Duskline
{
    /// Off the ground, and only because you want to: A or X as your punch lands, and you are off him, up and back, and the world waits while you pick the next one.
    /// The longer you stay up the more they come at you. Touch a wall, a pole, a tower or the floor and they calm down.
    public partial class Fight
    {
        // First guesses, to be tuned with a headset on.
        const float LATE = 0.30f, EARLY = 0.30f, WITH = 1.5f;          // seconds: how long after a hit you can still spring off it; how early you may press; how long you can still go up with somebody
        const float OFF_UP = 7f, OFF_BACK = 2.6f, HANG = 0.9f, OVER_HIM = 0.5f;          // m/s off him: a hop of about a second. HANG: real seconds the world waits at the top. OVER_HIM: metres above his floor a lunge out of the air ends, so you are still in the air
        public const int THROWS = 3, LEADS = 4, GRABS = 6;    // hops in a row: they throw things; the gunman aims ahead of you and the drone comes up; the big one goes for your web

        public int hops; public bool high; public Foe lamp, drags; public readonly float[] live = new float[2]; public readonly Vector3[] spill = new Vector3[2];          // high: nothing under your feet. lamp: whose light is on you. drags: who pulls you in. live: how far a shock has run up that web, 0 to 1, and spill: where it got in
        Foe _hit, _risen, _pairA, _pairB; float _hitAt = -9f, _risenAt = -9f, _spring, _springAt, _cold, _noFeet, _litT, _pairT, _dragT; bool _jumpKey, _ate, _hung, _claps; int _dragHand; Vector3 _vel; readonly float[] _snip = new float[2], _hold = new float[2];

        void ClearAir()
        {
            hops = 0; high = false; _above = 0f; lamp = drags = _hit = _risen = _pairA = _pairB = null; _hitAt = _risenAt = -9f; _spring = _cold = _noFeet = _litT = _inT = 0f; _ate = _hung = _claps = false; tempo.free = 0f; for (int i = 0; i < 2; i++) live[i] = _snip[i] = _hold[i] = 0f;
        }

        // --- A or X: up ------------------------------------------------------------------------------------------------------

        void Landed(Foe f) { _hit = f; _hitAt = _clock; }
        bool Rides => !free && _risen != null && up == null && _clock - _risenAt < WITH && (_risen.mood == Mood.Air || pure && _risen.Up && G.Flat(_risen.Middle - head) < 2f) && foes.Contains(_risen);
        /// He would go up with you now.
        public Foe Riding => pure && Rides && !lost ? _risen : null;
        bool Fresh => _hit != null && _hit.act == null && _clock - _hitAt < LATE && foes.Contains(_hit);
        /// A fist on its way to somebody: pressed a moment too early still counts.
        bool Coming(Swinger p)
        {
            if (_leap != null || _strike != null) return true; if (locked == null || locked.Flies || G.Flat(locked.Middle - head) > 1.6f) return false;
            for (int i = 0; i < 2; i++) if (_moving[i] && _peak[i] > 2.4f && G.Dot(_velWas[i], G.Norm(locked.Middle - head)) > 1.5f) return true; return false;
        }
        /// Would A or X mean up off somebody now? Then it means nothing else.
        public bool Springs(Swinger p) => On && !lost && (Rides || Fresh || Coming(p));

        /// It only ever means up: with him when he is on his way, off him when you have just hit him, and a jump any other time.
        void Press(Swinger p, Controls c)
        {
            bool edge = c.jump && !_jumpKey; _jumpKey = c.jump; if (!c.jump) _ate = false; _spring -= _step;
            if (edge && !lost)
            {
                if (Rides) { _ate = true; hops++; _hung = true; Foe f = _risen; _risen = null; TakeUp(f, f.Middle, 1f, 1, p); }
                else if (Fresh) { _ate = true; Spring(_hit, p); }
                else if (Coming(p)) { _ate = true; _springAt = _clock; _spring = EARLY + (_leap != null ? _leapT : _strike != null ? _strikeT : 0f); }
            }
            if (_ate) c.jump = false;
        }

        /// Off him: up, and back the way you came. Your view stays yours.
        public void Spring(Foe f, Swinger p)
        {
            Vector3 back = head - f.Middle; back.y = 0f; back = G.Len(back) > 0.05f ? G.Norm(back) : _look * -1f; Drop(f); _leap = _strike = null; _spring = _inT = 0f; _hit = null; _noFeet = 0.45f; f.kicked = Mathf.Max(f.kicked, 0.8f);
            p.dash = p.hover = p.vaulting = 0f; p.perch = null; p.grounded = false; p.vel = back * OFF_BACK + G.Up * OFF_UP; hops++; _hung = false; _cold = 0f; tempo.Gain(5f); Tell(Hit.Spring, f.Middle, Mathf.Clamp01(hops / 6f), f, -1, back);
            if (f.Up && !f.heavy && !f.Flies && f.bound <= 0f) { f.vel = back * -2.4f; f.Turn(Mood.Reel); f.cool = Mathf.Max(f.cool, 0.8f); }
        }

        // --- how hot it is up there -----------------------------------------------------------------------------------------

        void Heat(float dt, Swinger p)
        {
            Perch(dt);
            bool touch = p.grounded && p.dash <= 0f || p.Holding || p.perch != null || p.wallRun != Vector3.zero; _cold = touch ? _cold + dt : 0f; if (hops > 0 && _cold > (p.grounded ? 0.3f : 0.05f)) { if (hops >= THROWS) Tell(Hit.Cool, head, 1f); hops = 0; }
            high = !touch && p.pos.y - world.FloorBelow(p.pos + G.Up * 0.3f) > 0.4f; _vel = p.vel; _noFeet -= dt;
            if (_spring > 0f && _hit != null && _hitAt >= _springAt) Spring(_hit, p);          // pressed before it landed, and now it has
            if (_leap != null || p.dash > 0f || touch) tempo.free = 0f; else if (hops > 0 && !_hung && up == null && p.vel.y < 2.5f) { _hung = true; tempo.free = HANG; }          // the top of a hop: take your time
            _litT -= dt; if (_litT <= 0f) { _litT = 0.2f; lamp = high ? foes.Find(f => f.kind == FoeKind.Spotter && f.gear && f.Up && f.mood != Mood.Stand && f.stun <= 0f && f.jam <= 0f && Sees(f, chest)) : null; } if (lamp != null && (!lamp.Up || !high)) lamp = null;
            foreach (Foe f in foes) if (f.kind == FoeKind.Shield) f.high = Mathf.MoveTowards(f.high, f.gear && f.Up && f.Free && f.stun <= 0f && high && p.pos.y > f.pos.y + 0.8f && G.Flat(f.Middle - head) < 9f ? 1f : 0f, dt * 2.5f);          // you are over him: so is his shield
        }

        /// One or two hops and they only stare. After that whoever has nothing in his hands finds something to throw.
        bool Stares => high && hops > 0 && hops < THROWS;
        public bool hurls;                                    // in the training: they throw without that
        bool Throws(Foe f) => (high && hops >= THROWS || hurls || Perched) && !f.heavy && !f.Flies && (!f.gear || f.kind == FoeKind.Runner);
        /// On top of something, or hanging off its side, where nobody's fists get to you: good for a breather, and no more. After that they step back and throw. In real fights, and not on easy.
        bool Perched => _above > BREATHER; float _above; const float BREATHER = 2.5f;
        void Perch(float dt)
        {
            bool over = false; if (wits && level > 0 && up == null && !lost) foreach (Foe f in foes) { if (!f.Up || f.Flies || Shoots(f) || G.Flat(f.Middle - head) > 9f) continue; if (_posWas.y - f.pos.y < 1f || _posWas.y - f.pos.y > 7f) { over = false; break; } over = true; }
            _above = over ? _above + dt : 0f;
        }
        static bool Flings(Foe f) => f.move == Move.Shoot || f.move == Move.Toss;

        /// A brick or a bottle, up behind the shoulder. You can see it, and you can web it.
        void PickUp(Foe f) { var t = new Thing { pos = f.fist, was = f.fist, radius = 0.10f, tall = 0.2f, look = _r.Next() < 0.5 ? Thing.BRICK : Thing.BOTTLE, held = f, from = f }; f.load = t; things.Add(t); }
        void Hurl(Foe f)
        {
            Thing t = f.load; f.load = null; if (t == null || t.held != f) return; Vector3 to = f.aim - t.pos; float takes = Mathf.Max(0.25f, G.Len(to) / 12f); t.held = null; t.ground = false; t.age = 0f;
            t.vel = to / takes + G.Up * (0.5f * T.GRAVITY * takes); Tell(Hit.Hurl, t.pos, 1f, f);
        }
        /// On its way to you. True when it has got there.
        bool Hits(Thing t)
        {
            if (t.from == null || !Touches(t.was + head - _headWas, t.pos, t.radius)) return false;
            Hurt(t.from, 12f, t.pos); t.from = null; t.vel *= -0.2f; return true;
        }

        // --- what they do to a web ------------------------------------------------------------------------------------------

        /// A blade near it cuts it. A baton sends a shock up it. The big one takes hold of it and pulls.
        void Snags(float dt, Swinger p, Controls c)
        {
            if (drags != null) { Drag(dt, p); return; }
            for (int i = 0; i < 2; i++)
            {
                bool mine = lines[i].state == LineState.Attached, swing = !mine && p.lines[i].state == LineState.Attached; bool cut = false, hum = false, hold = false; Foe by = null;
                if ((mine || swing) && (wits || sly) && !lost)
                {
                    Vector3 a = p.pos + c.hands[i].pos, b = mine ? lines[i].target : p.lines[i].Pivot;
                    foreach (Foe f in foes)
                    {
                        if (!f.Up || !f.Free || f.Flies || f.mood == Mood.Stand || f.mood == Mood.Reel || f.stun > 0f || f.grabbed > 0f) continue; bool own = mine && on[i] == f; Vector3 m = f.At(Part.Body) + G.Up * 0.5f; float d = own ? 0f : G.Dist(m, G.OnSegment(m, a, b));
                        if (Blade(f) && swing && d < 2f) { cut = true; by = f; } else if (Baton(f) && d < 1.6f) { hum = true; by = f; spill[i] = m; } else if (f.heavy && f.open <= 0f && (own && on[1 - i] != f || swing && hops >= GRABS && d < 5f)) { hold = true; by = f; }
                    }
                }
                _snip[i] = cut ? _snip[i] + dt : 0f; _hold[i] = hold ? _hold[i] + dt : 0f;
                if (!hum && live[i] > 0.15f && !mine && !swing) Tell(Hit.Freed, p.pos + c.hands[i].pos, 0.5f, null, i); live[i] = hum ? live[i] + dt / 0.9f : 0f;          // you let go of it in time
                if (_snip[i] > 0.45f) { _snip[i] = 0f; Tell(Hit.Cut, by.fist, 1f, by, i); p.lines[i].Release(); }
                if (live[i] >= 1f) { live[i] = 0f; combo = 0; focus = Mathf.Max(1f, focus - 8f); _calm = 2f; jolted = 0.4f; Tell(Hit.Zap, p.pos + c.hands[i].pos, 1f, by, i); if (mine) { lines[i].Release(); on[i] = null; } else p.lines[i].Release(); }
                if (_hold[i] > (mine ? 0.8f : 0.4f)) { _hold[i] = 0f; drags = by; _dragHand = i; _dragT = 0f; if (mine) part[i] = Part.Gear; by.vel = Vector3.zero; by.Turn(Mood.Fight); Tell(Hit.Snag, by.fist, 1f, by, i); return; }
            }
        }

        /// He has your web and brings you in with it. Let go, and he sits down.
        void Drag(float dt, Swinger p)
        {
            Foe f = drags; int i = _dragHand; bool mine = on[i] == f; SwingLine l = mine ? lines[i] : p.lines[i]; _dragT += dt;
            if (l.state != LineState.Attached) { drags = null; if (f.Up && _dragT > 0.1f) { Stumble(f, f.Ahead * -1f, 2.6f); Tell(Hit.Freed, f.Middle, 1f, f, i); } return; }
            if (!f.Up || f.mood != Mood.Fight || f.stun > 0f || f.bound > 0f || f.open > 0f || lost || on[0] == f && on[1] == f || _dragT > 3f) { drags = null; return; }
            Vector3 to = f.Middle - chest; float far = G.Len(to); if (far > f.radius + 1.1f) { p.vel = Vector3.MoveTowards(p.vel, to * (8f / far), 60f * dt); return; }
            drags = null; if (mine) on[i] = null; l.Release(); Tell(Hit.Kick, chest, 1f, f); Hurt(f, 30f, chest); to.y = 0f; _shove = G.Norm(to) * -6f; f.cool = 1.5f; f.Turn(Mood.Rest);
        }

        /// A web on both his legs, and one hard pull: the bigger they are.
        void Trip(Foe f, Vector3 n)
        {
            Drop(f); drags = null; f.open = 0f; f.health = Mathf.Max(1f, f.health - 40f); f.poise = 1f; Count(1f); Landed(f); Tell(Hit.Trip, f.Middle, 1f, f, -1, n); f.smash = f.tripped = true; Topple(f, n * 3f + G.Up * 1.5f, Flesh.FOOT);
        }

        // --- two of them, and a clap ------------------------------------------------------------------------------------------

        bool Two => lines[0].state == LineState.Attached && lines[1].state == LineState.Attached && on[0] is Foe a && on[1] is Foe b && a != b && a.mood != Mood.Out && b.mood != Mood.Out;
        /// A web on each of two of them, and your hands together. So do they.
        void Claps(Controls c)
        {
            _claps = false; if (!Two) return; Vector3 d = c.hands[1].pos - c.hands[0].pos; float l = Mathf.Max(G.Len(d), 0.01f), shut = G.Dot(c.hands[0].vel - c.hands[1].vel, d / l);
            _claps = shut > 1f && l < 0.9f; if (l < 0.30f && shut > 1.6f) Together((Foe)on[0], (Foe)on[1]);
        }

        public void Together(Foe a, Foe b)
        {
            for (int i = 0; i < 2; i++) { lines[i].Release(); on[i] = null; _pulled[i] = true; _used[i] = _began[i]; _rest[i] = 0.3f; } Vector3 d = b.Middle - a.Middle; float l = Mathf.Max(G.Len(d), 0.1f), takes = Mathf.Clamp(l / 16f, 0.22f, 0.9f);
            void Go(Foe f, Vector3 way, bool alone) { f.kicked = 1.2f; if (f.heavy) return; f.bound = f.juggle = 0f; f.open = 0f; f.hot = false; Launch(f, way * ((alone ? l : l * 0.5f) / takes) + G.Up * (0.5f * T.GRAVITY * takes)); }
            Go(a, d / l, b.heavy); Go(b, d / -l, a.heavy); _pairA = a; _pairB = b; _pairT = takes + 0.6f; Count(1f); Tell(Hit.Clap, (a.Middle + b.Middle) * 0.5f, 1f, a, -1, d / l);
        }

        /// The two of them on their way to each other.
        void Meet(float dt)
        {
            if (_pairA == null) return; Foe a = _pairA, b = _pairB; _pairT -= dt; Vector3 d = b.Middle - a.Middle; float l = Mathf.Max(G.Len(d), 0.01f); bool met = l < 0.75f + (a.heavy || b.heavy ? 0.5f : 0f);
            void To(Foe f, Vector3 way) { if (f.heavy || f.mood != Mood.Air) return; float s = Mathf.Max(6f, G.Flat(f.vel)); Vector3 v = way * s; f.vel = new Vector3(Mathf.Lerp(f.vel.x, v.x, G.Ease(dt, 14f)), Mathf.Max(f.vel.y, v.y), Mathf.Lerp(f.vel.z, v.z, G.Ease(dt, 14f))); }
            if (!met && _pairT > 0f) { To(a, d / l); To(b, d / -l); return; }
            _pairA = _pairB = null; if (!met) return;          // something in between: the wall has seen to them
            Vector3 mid = (a.Middle + b.Middle) * 0.5f; Tell(Hit.Crash, mid, 1f, a, -1, d / l); _stop = 0.16f; slow = Mathf.Max(slow, Left <= 2 ? 1.2f : 0.5f); Earn(4); tempo.Gain(18f); combo++;
            void Bang(Foe f, Vector3 way) { if (f.mood == Mood.Out) return; f.body?.Hit(mid, way * 9f, 1f); if (f.heavy) { f.health -= 110f; if (f.health < 1f) End(f, Swing.Jab, 1, mid, way, null); else Stumble(f, way); return; } f.health = 0f; f.beaten = true; if (f.Flies) f.home = -999f; Launch(f, way * 2.6f + G.Up * 2f); }
            Bang(a, d / -l); Bang(b, d / l);
        }
    }
}
