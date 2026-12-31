using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    public enum Did { Grab, Throw, Jump, Boost, Vault, Slap, Land, Bump, Zip, Sling, Run, Tie, NoTie, Perch, Kick, Climb, FlyOut, Haul }
    public struct Deed { public Did type; public int hand; public float speed; }

    /// Where one hand is and what it wants.
    public class HandInput
    {
        public Vector3 pos = new Vector3(0, 1.2f, -0.35f);    // the fist that holds the line, relative to the rig
        public Vector3 tip = new Vector3(0, 1.2f, -0.45f);    // and the fingertips
        public Vector3 vel;                                   // real arm motion only
        public Basis turn;                                    // how it is held: −z is out of the top of a closed hand
        public bool fire, reel, busy;                         // busy: next to somebody you are fighting, so walls do not push back
        public Pick target = Pick.None;
    }

    public class Controls
    {
        public Vector3 head = new Vector3(0, 1.65f, 0);
        public Vector3 look = new Vector3(0, 0, -1);          // where you face, horizontal
        public Vector3 move;                                  // stick, world axes, length 0..1
        public bool jump, assist = true;                      // assist false = raw physics
        public bool slow;                                     // slow motion on or off
        public float pace = 1f;                               // seconds of the world for one of yours
        public bool leave;                                    // tie the web down and let go of it
        public bool crouch;                                   // low: hold a ledge or a web like this and your feet take over
        public float dive, glide, bank, pump;                 // what the arms say, 0..1; bank -1..1, right is positive
        public readonly HandInput[] hands = { new HandInput(), new HandInput() };
        public Controls() { hands[0].pos.x = -0.25f; hands[1].pos.x = 0.25f; }
    }

    /// The player: a body on two lines. pos is the rig origin (the floor under the play space).
    /// Input says where head and hands are relative to that origin, in world axes.
    public class Swinger
    {
        public readonly SolidWorld world;
        public Vector3 pos, vel;
        public readonly SwingLine[] lines;
        public readonly bool[] grabbing = new bool[2];
        public readonly Vector3[] grabAt = new Vector3[2];
        public readonly Vector3[] grabN = { G.Up, G.Up };
        public bool grounded;
        public float airTime;
        public Vector3 accel;
        public float wallNear;
        public readonly List<Deed> events = new List<Deed>();
        public float substep = T.SUBSTEP;                     // the autopilot plans with a coarser one

        public Movers movers;                                 // null while the autopilot is only imagining
        public Vector3 groundVel;                             // what you stand on may be a train
        public Vector3 skid;                                  // hands dragging along a wall
        public float vaulting;                                // seconds left in the climb over an edge
        public Vector3 wallRun;                               // out of the wall you run along, zero = not running
        public bool climbs => _up && wallRun != Vector3.zero;      // straight up it: from here on the wall is your floor
        public float stands = 1.05f;                          // from the soles of your feet to your middle, then
        bool _up; float _idle, _on, _rise;
        public Vector3 kicked;                                // out of the wall you kicked off this frame
        public float rolling; float _kickRest, _dt;           // seconds left of a roll: you keep your speed
        public float sling;                                   // how far the slingshot is drawn, 0..1
        public float dive, glide;                             // as the arms ask, eased
        public bool careful;                                  // you stop at an edge instead of running off it, and slide less: the tutorial
        public Strand perch;                                  // the web you crouch on, hands free
        float _dashEase = T.DASH_EASE, _dashTop = T.DASH_SPEED; public Vector3 dashTo; public float dash;             // on your way to somebody, seconds left
        public Vector3 hoverAt; public float hover;           // held up in the air here, seconds left: a fight does that
        public readonly Vector3[] handAt = new Vector3[2];    // fists, stopped by whatever they touch
        public readonly Vector3[] handN = new Vector3[2];     // surface under each hand, zero = none

        readonly int[] _grabKey = { -1, -1 };
        readonly Vector3[] _grabLocal = new Vector3[2], _grabLo = new Vector3[2], _grabHi = new Vector3[2];
        int _set;                                             // which hands were holding last substep
        Vector3 _give, _giveV;
        float _giveW = T.ARMS_GIVE;
        float _vaultTop, _vaultSpeed, _vaultRest;
        Vector3 _vaultDir, _vaultVel;                         // _vaultVel: of the thing you vault
        readonly float[] _slap = new float[2], _floor = new float[2];
        readonly bool[] _handOk = new bool[2], _wasReel = new bool[2];
        internal readonly bool[] wasFire = new bool[2];
        bool _wasJump, _onGround;
        float _slipTurn, _bank;
        readonly Strand[] _web = new Strand[2]; readonly int[] _leg = new int[2]; float _hang;      // webs you hang from; seconds on one hand
        Vector3 _push, _slingDir; float _pushT, _slingT, _runGap, _runRest, _runOff, _lean; bool _wasLeave, _slinging, _leapt;
        int _perchLeg; float _perchAt; bool _edge;
        readonly float[] _slingFrom = new float[2], _shoved = new float[2];
        readonly List<int> _ids = new List<int>(), _ids2 = new List<int>(), _close = new List<int>();

        public Swinger(SolidWorld w)
        {
            world = w; movers = w.movers;
            lines = new[] { new SwingLine(w), new SwingLine(w) };
        }

        public void Teleport(Vector3 p)
        {
            pos = p; vel = Vector3.zero;
            foreach (SwingLine l in lines) { l.Release(); l.events.Clear(); }
            for (int i = 0; i < 2; i++) { grabbing[i] = false; wasFire[i] = false; _wasReel[i] = false; _handOk[i] = false; }
            grounded = false; airTime = 0f; vaulting = 0f; skid = Vector3.zero; groundVel = Vector3.zero; _set = 0;
            wallRun = Vector3.zero; sling = _slingT = dive = glide = _pushT = _runRest = 0f; _slinging = _leapt = false; _shoved[0] = _shoved[1] = 0f; perch = null; dash = hover = 0f;
        }

        /// Both webs on somebody and both arms pulled: straight there, and to a stop in front of them.
        float _pace = 1f;
        public void Dash(Vector3 to, float most, float ease = T.DASH_EASE, float top = T.DASH_SPEED)
        {
            dashTo = to; dash = most; _dashEase = ease; _dashTop = top; grounded = false; perch = null; grabbing[0] = grabbing[1] = false; skid = wallRun = Vector3.zero; _pushT = vaulting = 0f;
        }

        /// Step the movers first: they hand over where everything is at the start of this frame.
        public void Step(float dt, Controls c)
        {
            dt = Mathf.Min(dt, 0.05f);
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / substep - 1e-4f));
            _dt = dt; _pace = Mathf.Max(c.pace, 0.1f); Vector3 before = vel;
            Buttons(c);
            Sling(dt, c);
            Survey(c);
            Posture(dt, c);
            AlongWall(dt, c);
            Perch(c);
            LookForEdge(dt, c);
            for (int i = 0; i < steps; i++)
            {
                if (movers != null) Ride(dt / steps);
                Substep(dt / steps, c);
            }
            if (movers != null) for (int i = 0; i < 2; i++) lines[i].Rethread(pos + c.hands[i].pos);
            accel = (vel - before) / dt;
            Touch(dt, c);
        }

        /// Cars and trains move on; whatever is stuck to them goes along.
        void Ride(float h)
        {
            movers.Advance(h);
            for (int i = 0; i < 2; i++)
            {
                if (!lines[i].Carry()) lines[i].Release();
                if (!grabbing[i] || _grabKey[i] < 0) continue;
                Vector3 p = movers.Origin(_grabKey[i]) + _grabLocal[i], d = p - grabAt[i];
                if (G.Dot(d, d) > 25f) { grabbing[i] = false; continue; }
                grabAt[i] = p; _grabLo[i] += d; _grabHi[i] += d;
            }
        }

        public bool Holding => grabbing[0] || grabbing[1];
        public bool Hanging(int i) => lines[i].state == LineState.Attached && lines[i].taut;
        bool OnWeb(int i) => grabbing[i] && _web[i] != null;
        Vector3 HoldVel(int i) => _grabKey[i] >= 0 ? movers.Velocity(_grabKey[i]) : Vector3.zero;

        void Buttons(Controls c)
        {
            if (c.leave && !_wasLeave) Leave(c);
            _wasLeave = c.leave;
            for (int i = 0; i < 2; i++)
            {
                HandInput hi = c.hands[i]; SwingLine l = lines[i];
                Vector3 h = pos + hi.pos;
                if (hi.fire && !wasFire[i])
                {
                    grabbing[i] = false;
                    if (!hi.target.ok) l.Miss(h);
                    else l.Fire(h, hi.target.point, hi.target.normal, movers != null ? hi.target.key : -1);
                }
                if (!hi.fire && l.state != LineState.Idle)
                {
                    bool swung = l.state == LineState.Attached && l.taut;
                    Vector3 p = swung ? l.Pivot : Vector3.zero;
                    l.Release();
                    if (swung) { if (c.assist) Boost(p, h); Throw(hi, i); }
                }
                // Keep the grip squeezed and the hand takes hold of the first thing it reaches.
                if (hi.reel && !grabbing[i] && l.state == LineState.Idle && vaulting <= 0f && (!_wasReel[i] || (!grounded && airTime > 0.15f && wallRun == Vector3.zero))) TryGrab(i, h);
                if (!hi.reel && grabbing[i])
                {
                    grabbing[i] = false;
                    if (!grabbing[1 - i])
                    {
                        Vector3 b = HoldVel(i), pull = vel - b;
                        if (skid == Vector3.zero) vel = b + pull * T.VAULT_GAIN;
                        skid = Vector3.zero;
                        if (G.Len(pull) > 1f) events.Add(new Deed { type = Did.Throw, hand = i, speed = G.Len(pull) });
                    }
                }
                wasFire[i] = hi.fire; _wasReel[i] = hi.reel;
            }
            kicked = Vector3.zero;
            if (c.jump && !_wasJump)
            {
                if (grounded) { vel.y = T.JUMP; grounded = false; _leapt = true; events.Add(new Deed { type = Did.Jump }); }
                else if (wallRun != Vector3.zero) { kicked = wallRun; WallJump(wallRun, c.look); events.Add(new Deed { type = Did.Kick }); }
                else if (!Holding && !OnWeb(0) && !OnWeb(1) && WallBy(c, out Vector3 by))                          // a wall within reach of your feet: push off it, up and away
                {
                    Vector3 v = vel - by * G.Dot(vel, by); vel = new Vector3(v.x, 0, v.z) * 0.7f + by * 6.5f + G.Up * Mathf.Max(vel.y, 8.5f); kicked = by; _kickRest = 0.35f; _runRest = 0.45f; _slap[0] = _slap[1] = 0.35f; events.Add(new Deed { type = Did.Kick });
                }
                else if (OnWeb(0) || OnWeb(1))                                                                      // hop off a web, with the speed you slid at
                {
                    vel = skid + G.Up * T.JUMP; grabbing[0] = grabbing[1] = false; skid = Vector3.zero;
                    events.Add(new Deed { type = Did.Jump });
                }
                else if (Holding)
                {
                    int i = grabbing[0] ? 0 : 1;
                    if (!(G.Dot(c.move, grabN[i] * -1f) > 0.3f && _grabHi[i].y < pos.y + 2.5f && Mantle(i, c)))      // up and over, or
                    {
                        vel = grabN[i] * 6f + G.Up * T.JUMP + HoldVel(i);                                           // kick off the wall
                        grabbing[0] = grabbing[1] = false;
                        skid = Vector3.zero;
                        events.Add(new Deed { type = Did.Jump });
                    }
                }
            }
            _wasJump = c.jump; _kickRest -= _dt; rolling -= _dt;
        }

        /// Letting go while rising past the bottom of the arc pays a little extra: a push, not a kick, so it comes over a tenth of a second.
        float _pushing;
        void Boost(Vector3 p, Vector3 hand)
        {
            float speed = G.Len(vel);
            if (vel.y < 2f || speed < 8f) return;
            float past = Mathf.Acos(Mathf.Clamp(-G.Norm(hand - p).y, -1f, 1f));      // angle from hanging straight down
            float q = G.Smooth(0.3f, 0.65f, past) * (1f - G.Smooth(1.15f, 1.5f, past)) * (1f - G.Smooth(T.BOOST_MAX_SPEED * 0.7f, T.BOOST_MAX_SPEED, speed));
            if (q <= 0.05f) return;
            _pushing = Mathf.Max(_pushing, T.RELEASE_BOOST * q);
            events.Add(new Deed { type = Did.Boost, speed = q });
        }

        /// A forward throw of the arm as you let go adds up to a fifth of your speed.
        void Throw(HandInput hi, int i)
        {
            float speed = G.Len(vel);
            if (speed < 6f) return;
            Vector3 dir = vel / speed;
            float q = G.Smooth(T.THROW_FROM, T.THROW_FULL, G.Dot(hi.vel, dir)) * (1f - G.Smooth(T.BOOST_MAX_SPEED * 0.7f, T.BOOST_MAX_SPEED, speed));
            if (q <= 0.05f) return;
            Push(dir * (speed * T.THROW_GAIN * q), T.THROW_TIME);
            events.Add(new Deed { type = Did.Throw, hand = i, speed = speed * T.THROW_GAIN * q });
        }

        /// Speed that arrives over a moment. The one way the moves add any.
        void Push(Vector3 v, float seconds) { _push = v; _pushT = seconds; }

        /// Both lines out, feet on the ground: step back to draw it, let go of both to fly.
        void Sling(float dt, Controls c)
        {
            bool both = grounded && lines[0].state == LineState.Attached && lines[1].state == LineState.Attached && !c.hands[0].reel && !c.hands[1].reel && lines[0].zip <= 0f && lines[1].zip <= 0f;
            if (both)
            {
                float back = 0f; Vector3 dir = Vector3.zero;
                for (int i = 0; i < 2; i++)
                {
                    Vector3 to = lines[i].Pivot - pos - c.hands[i].pos; float d = G.Len(to);
                    _slingFrom[i] = _slinging ? Mathf.Min(_slingFrom[i], d) : d;
                    back += (d - _slingFrom[i]) * 0.5f; dir += to / Mathf.Max(d, 0.1f);
                }
                _slingDir = G.Norm(dir); sling = Mathf.Clamp01(back / T.SLING_FULL); _slingT = T.SLING_GRACE;
            }
            else if (_slingT > 0f)
            {
                _slingT -= dt;
                if (lines[0].state == LineState.Idle && lines[1].state == LineState.Idle)
                {
                    if (sling > 0.1f)
                    {
                        Vector3 d = _slingDir; d.y = Mathf.Max(d.y, T.SLING_LIFT); d = G.Norm(d);
                        grounded = false; vel.y = Mathf.Max(vel.y, 0.6f);
                        Push(d * (T.SLING_SPEED * sling) + G.Up * (T.GRAVITY * T.SLING_TIME), T.SLING_TIME);      // weightless until it lets you go
                        events.Add(new Deed { type = Did.Sling, speed = sling });
                    }
                    _slingT = 0f;
                }
                if (_slingT <= 0f) sling = 0f;
            }
            else sling = 0f;
            _slinging = both;
        }

        /// Tie the web down. Both lines out: to each other. One: to whatever is at your hand, or else where your free hand points.
        void Leave(Controls c)
        {
            bool l = lines[0].state == LineState.Attached && lines[0].key < 0, r = lines[1].state == LineState.Attached && lines[1].key < 0;
            if (!l && !r) return;
            int i = l ? 0 : 1; Strand s = null;
            if (l && r) s = world.webs.Tie(lines[0].pivots, lines[1].pivots, lines[0].normal, lines[1].normal);
            else
            {
                Vector3 h = pos + c.hands[i].pos, p = Vector3.zero, n = G.Up; float best = T.WEB_TIE; bool ok = false;
                world.Near(h, T.WEB_TIE, _ids);
                foreach (int id in _ids)
                {
                    Vector3 q = G.Clamp(h, world.lo[id], world.hi[id]); float d = G.Dist(h, q);
                    if (d < best && d > 1e-3f) { best = d; p = q; n = (h - q) / d; ok = true; }
                }
                Pick aim = c.hands[1 - i].target;
                if (!ok && aim.ok && aim.key < 0) { p = aim.point; n = aim.normal; ok = true; }
                if (ok) s = world.webs.Tie(lines[i].pivots, new List<Vector3> { p + n * T.PAD }, lines[i].normal, n);
            }
            events.Add(new Deed { type = s != null ? Did.Tie : Did.NoTie, hand = i });
            if (s == null) return;
            if (l) lines[0].Release();
            if (r) lines[1].Release();
        }

        /// The arms ask for a dive or a glide; the body follows a moment later.
        void Posture(float dt, Controls c)
        {
            bool free = !grounded && airTime > 0.3f && !Holding && vaulting <= 0f && wallRun == Vector3.zero && lines[0].state == LineState.Idle && lines[1].state == LineState.Idle;
            float k = G.Ease(dt, 6f);
            dive += ((free ? c.dive : 0f) - dive) * k; glide += ((free ? c.glide : 0f) - glide) * k; _bank += ((free ? c.bank : 0f) - _bank) * k;
            if (dive < 1e-3f) dive = 0f;
            if (glide < 1e-3f) glide = 0f;
        }

        /// Past a wall with the stick held, or your arms pumping: your feet take to it, and you stay on it for as long as you keep going.
        void AlongWall(float dt, Controls c)
        {
            _runRest -= dt; if (grounded || lines[0].taut || lines[1].taut) _leapt = false;
            if (climbs) { KeepUp(dt, c); return; }
            float hs = G.Flat(vel), m = G.Len(c.move); bool stick = m > 0.3f, arms = c.pump > 0.35f; var dir = hs > 0.1f ? new Vector3(vel.x / hs, 0, vel.z / hs) : Vector3.zero;
            if (StepOnto(c, m > 0.5f ? c.move / m : arms && !grounded ? c.look : Vector3.zero) || wallRun != Vector3.zero && stick && hs > 3f && StepOnto(c, dir)) return;          // the second: a corner, and the next wall is right ahead
            bool can = !grounded && !Holding && vaulting <= 0f && !lines[0].taut && !lines[1].taut && lines[0].state != LineState.Attached && lines[1].state != LineState.Attached;
            if (wallRun != Vector3.zero)
            {
                Vector3 n = wallRun; float to = stick ? G.Dot(c.move, n) / m : 0f; Vector3 way = G.Norm(new Vector3(vel.x, 0, vel.z) - n * G.Dot(vel, n));
                _runOff = Beside(c, n, way, hs) ? 0f : _runOff + dt;
                // Looking round is free, wherever that points the stick: only back, or pushed off sideways, means stop.
                _idle = stick && G.Dot(c.move, way) > -0.5f * m && !(to > 0.8f && G.Dot(c.look, n) < 0.5f) || c.pump > 0.15f ? 0f : _idle + dt;
                if (can && _runOff < 0.12f && _idle < 0.4f && hs > 3f) return;
                wallRun = Vector3.zero; _runRest = 0.45f; if (!can) return;
                if (_runOff <= 0f) vel += n * 1.5f; else if (vel.y > 2f && to < -0.2f) { vel += n * (-3f - G.Dot(vel, n)); vel.y = Mathf.Max(vel.y, 6f); } else vel.y = Mathf.Max(vel.y, 3f);          // let go, over the top, or off the end with a last push
                return;
            }
            bool on = stick && G.Dot(c.move, dir) > 0.3f * m; if (!can || _runRest > 0f || !(on || arms) || hs < (on ? 3.5f : T.WALL_RUN_FROM) || airTime < 0.08f || c.dive > 0.5f) return;
            Vector3 chest = pos + new Vector3(c.head.x, c.head.y * 0.55f, c.head.z), side = new Vector3(-dir.z, 0, dir.x);
            for (int k = 0; k < 4; k++)                                       // right beside you, then a step ahead on either side
            {
                Vector3 d = side * (k % 2 == 0 ? -1f : 1f); if (k > 1) d = G.Norm(d + dir);
                if (!world.Raycast(chest, d, k > 1 ? Reach * 1.4f : Reach) || world.hitN.y != 0f) continue;
                Vector3 n = world.hitN; float off = -G.Dot(d, n) * world.hitT, into = -G.Dot(dir, n), lean = stick ? -G.Dot(c.move, n) / m : 0f;
                if (into > 0.8f || into < -0.15f && lean < 0.3f) continue;
                if (vel.y > 1f && !careful && !_leapt && !arms && lean < 0.3f) continue;          // on the way up out of a swing you only pass by
                Vector3 way = G.Norm(dir + n * into);
                if (!world.Raycast(chest + way * 1.2f, n * -1f, off + 0.8f) || world.hitN != n || !world.Raycast(chest + G.Up * 1.5f, n * -1f, off + 0.8f) || world.hitN != n) continue;          // a post, or too low to run on
                wallRun = n; _up = false; _runGap = off; _runOff = _idle = _lean = 0f;
                events.Add(new Deed { type = Did.Run, hand = k % 2, speed = hs });
                return;
            }
        }

        const float ACROSS = 1.8f;                            // sticks out further than this: it is in your way, not beside you
        /// How far your feet are from what you run past: the nearest of it, from right behind you to a moment ahead, so whatever sticks out lifts you over and a gap does not drop you. False: there is no more wall.
        bool Beside(Controls c, Vector3 n, Vector3 way, float hs)
        {
            float ahead = Mathf.Clamp(hs * 0.4f, 1.5f, 9f), gap = float.PositiveInfinity; bool there = false; var body = new Vector3(pos.x + c.head.x, pos.y, pos.z + c.head.z);
            float at = G.Dot(body, n), s = G.Dot(body, way), low = pos.y + Mathf.Min(vel.y, 0f) * 0.3f, high = pos.y + Mathf.Max(0.9f, c.head.y) + 0.4f + Mathf.Max(vel.y, 0f) * 0.3f;
            world.Near(body + G.Up + way * (ahead * 0.5f), ahead * 0.5f + Reach + 0.5f, _ids);
            foreach (int id in _ids)
            {
                Vector3 a = world.lo[id], b = world.hi[id]; if (b.y < low || a.y > high) continue;
                float face = Mathf.Max(G.Dot(a, n), G.Dot(b, n)), p = G.Dot(a, way) - s, q = G.Dot(b, way) - s, from = Mathf.Min(p, q);
                if (Mathf.Max(p, q) < -0.4f || from > ahead || face > at + ACROSS || face < at - Reach - 0.8f) continue;          // behind you, too far on, right across your way, or another wall
                gap = Mathf.Min(gap, at - face); there |= from < 4f && b.y > pos.y + 0.1f && a.y < pos.y + 1.2f;
            }
            if (gap < float.PositiveInfinity) _runGap = gap;
            return there;
        }

        /// The same way, with the wall for a floor: at it is up.
        static Vector3 Upon(Vector3 v, Vector3 n) { float at = G.Dot(v, n); return v - n * at - G.Up * at; }
        Vector3 Middle(Controls c) => pos + new Vector3(c.head.x, 1.05f, c.head.z);

        /// Straight at a wall, and you mean it: your feet take to it and what you came with goes up.
        bool StepOnto(Controls c, Vector3 way)
        {
            if (Holding || vaulting > 0f || dash > 0f || hover > 0f || perch != null || _runRest > 0f || c.dive > 0.5f || rolling > 0f) return false;
            if (way == Vector3.zero) return false;
            if (grounded ? c.pump < 0.5f || G.Flat(vel) < 4f || c.hands[0].busy || c.hands[1].busy : airTime < 0.05f) return false;
            Vector3 mid = Middle(c); float going = Mathf.Max(G.Dot(vel, way), 0f);
            if (!world.Raycast(mid, way, stands + Mathf.Clamp(going * 0.08f, 0.25f, 2.2f)) || world.hitN.y != 0f || G.Dot(way, world.hitN) > -0.7f) return false;
            if (world.hitN == wallRun && (G.Dot(way, wallRun) > -0.9f || (_lean += _dt) < 0.25f)) return false;                // the wall you run along: a glance at it is not enough
            Vector3 n = world.hitN; float off = -G.Dot(way, n) * world.hitT, into = Mathf.Max(-G.Dot(vel, n), 0f);
            if (wallRun == Vector3.zero && into < 2.5f && vel.y < 2f) return false;                                // only leaning on it
            if (!world.Raycast(mid + G.Up * 2.4f + n * 0.5f, n * -1f, off + 1.2f) || world.hitN != n) return false;        // too low to run on: go over it
            Vector3 side = vel - n * G.Dot(vel, n); side.y = 0f;
            _rise = Mathf.Clamp(Mathf.Max(vel.y, 0f) + into * 0.8f, T.CLIMB_FROM, T.CLIMB_MAX); vel = side * 0.6f - n * into + G.Up * Mathf.Max(vel.y, 1f);      // round the corner in a tenth of a second, not in no time
            if (grounded) { pos.y += 0.05f; grounded = false; }
            foreach (SwingLine l in lines) if (l.state == LineState.Attached && l.Pivot.y < mid.y + 1.5f) l.Release();
            wallRun = n; _up = true; _runGap = off; _idle = _on = 0f;
            events.Add(new Deed { type = Did.Climb, speed = _rise });
            return true;
        }

        /// Where the wall is under you and just ahead: ledges lift you over, and where it ends you fly.
        void KeepUp(float dt, Controls c)
        {
            Vector3 n = wallRun, mid = Middle(c), v = vel - n * G.Dot(vel, n); float s = G.Len(v), near = float.PositiveInfinity; Vector3 dir = s > 0.5f ? v / s : G.Up; bool here = false; _on += dt;
            if (Holding || vaulting > 0f || dash > 0f || hover > 0f || c.dive > 0.5f || (grounded && _on > 0.1f)) { StepOff(false); return; }
            for (int k = -1; k < 4; k++)
                if (world.Raycast(mid + dir * (k < 0 ? -0.9f : k * (0.4f + s * 0.07f)) + n * 1.6f, n * -1f, (_on < 0.3f ? 4.2f : 2.6f) + stands, true) && world.hitN == n) { near = Mathf.Min(near, world.hitT - 1.6f); here |= k == 0; }
            if (!here) { StepOff(true); return; }
            _runGap = near < _runGap ? near : Mathf.MoveTowards(_runGap, near, 5f * dt);
            _idle = G.Len(c.move) > 0.3f || c.pump > 0.15f || lines[0].state != LineState.Idle || lines[1].state != LineState.Idle ? 0f : _idle + dt;
            if (_idle > 0.45f || (s < 1f && _on > 0.6f)) StepOff(false);
        }

        /// Off the wall: over its edge with everything you have, or just away from it.
        void StepOff(bool over)
        {
            Vector3 n = wallRun; wallRun = Vector3.zero; _up = false; _runRest = 0.5f;
            if (!over) { vel += n * 1.5f; return; }
            if (vel.y < 4f) return;                                             // round the side of it, or down off the bottom
            vel += n * (-3f - G.Dot(vel, n)); vel.y = Mathf.Max(vel.y * 1.1f, T.CLIMB_OUT); _vaultRest = 0.6f;
            foreach (SwingLine l in lines) if (l.state == LineState.Attached && l.Pivot.y < pos.y + 2f) l.Release();
            events.Add(new Deed { type = Did.FlyOut, speed = vel.y });
        }

        /// Up the wall: as on the ground, only it stands up.
        void RunUp(float dt, Controls c)
        {
            Vector3 n = wallRun, m = Upon(c.move, n), v = vel - n * G.Dot(vel, n); if (G.Len(m) < 0.2f && c.pump > 0.15f) m = Upon(c.look, n);
            if (m.y > 0f) { float up = m.y, wide = G.Len(m - G.Up * up) / Mathf.Max(G.Len(m), 0.01f) / 0.45f; if (wide < 1f) m = (m - G.Up * up) * (wide * wide) + G.Up * up; }          // nearly straight up is straight up
            float pace = T.CLIMB_SPEED * (1f + 0.25f * c.pump), s = G.Len(v), k = G.Len(m);
            if (_rise > 0f) { v.y = Mathf.MoveTowards(v.y, _rise, 170f * dt); if (v.y >= _rise || _on > 0.4f) _rise = 0f; }
            else if (k < 0.2f) v -= G.Up * (T.GRAVITY * 0.6f * dt);
            else if (s <= pace || G.Dot(m, v) < 0f) v += G.Limit(m * pace - v, T.RUN_ACCEL * dt);
            else { Vector3 to = m / k * s - v; v = G.Norm(v + G.Limit(to, 30f * dt)) * (s - 5f * dt); }             // faster than your legs: it runs out slowly, and you steer
            float into = Mathf.MoveTowards(G.Dot(vel, n), Mathf.Clamp((stands - _runGap) * 9f, -14f, 9f), 190f * dt);
            _runGap += into * dt; vel = v + n * into;
        }

        /// A web up the wall ahead of you is a rope to pull on: every stroke of your arm throws you further up it. Past where it sticks it lets go.
        void Haul(int i, float dt, Controls c)
        {
            SwingLine l = lines[i]; HandInput hi = c.hands[i]; l.age += dt; l.taut = false; l.tension = l.yank = l.reel = l.zip = 0f;
            Vector3 to = l.Pivot - pos - hi.pos, along = to - wallRun * G.Dot(to, wallRun); float far = G.Len(along);
            if (far < 1.3f || G.Dot(along, vel) < -1f) { l.Release(); return; }
            l.length = Mathf.Max(l.fixedLen + T.MIN_LENGTH, l.fixedLen + G.Len(to));
            Vector3 d = along / far; float arm = -G.Dot(hi.vel, d), room = 1f - G.Smooth(T.CLIMB_MAX * 0.75f, T.CLIMB_MAX, G.Dot(vel, d));
            if (arm > T.YANK_THRESHOLD)
            {
                vel += d * (arm * T.HAUL_GAIN * room * dt); l.yank = arm; l.tension = T.MAX_TENSION * 0.7f; l.tug += arm * dt / _pace;
                if (l.tug > 0.10f) { l.tug = float.NegativeInfinity; events.Add(new Deed { type = Did.Haul, hand = i, speed = arm }); }
            }
            else if (arm < 0.5f) l.tug = 0f;
            if (hi.reel) { l.reel = T.REEL_SPEED; l.tension = Mathf.Max(l.tension, 25f); if (G.Dot(vel, d) < T.CLIMB_SPEED * 1.6f) vel += d * (22f * dt); }
        }

        /// Pointing along the wall you run up hits nothing: then the web goes on the wall itself, that way.
        public Pick UpWall(Vector3 from, Vector3 aim, Pick was)
        {
            Vector3 n = wallRun; float off = G.Dot(aim, n); Vector3 d = aim - n * off; float l = G.Len(d);
            if (off > 0.75f || l < 0.3f || (was.ok && was.key < 0 && was.normal == n && G.Dist(was.point, from) > 5f && G.Dist(was.point, from) < 24f)) return was;
            for (float far = 20f; far > 4f; far -= 5f)
            {
                Vector3 o = from + d / l * far + n * 2.5f;
                if (world.Raycast(o, n * -1f, 4.5f + stands) && world.hitN == n) return new Pick { ok = true, assisted = true, point = o - n * world.hitT, normal = n, key = -1 };
            }
            return was;
        }

        float Reach => careful ? 3.8f : 1.6f;                  // the tutorial's wall catches you from further off

        /// The stick held the way you fly: you want to keep going.
        bool Along(Controls c) { float hs = G.Flat(vel); return hs > 1f && c.move.x * vel.x + c.move.z * vel.z > 0.5f * hs; }

        /// Crouch while you hold a ledge or a web, or as you come down on a web, and you sit on it with both hands free.
        void Perch(Controls c)
        {
            _edge = false;
            if (perch != null)
            {
                bool off = !grounded || Holding || !world.webs.all.Contains(perch);
                for (int i = 0; i < 2; i++) off |= lines[i].state == LineState.Attached && c.hands[i].reel;
                if (off) { perch = null; grounded = false; }
                return;
            }
            if (!(c.crouch || (careful && grounded)) || vaulting > 0f) return;
            if (grounded)                                                     // crouched at an edge you do not walk off it
            {
                var ahead = pos + new Vector3(c.head.x, 0.3f, c.head.z) + G.Norm(c.move) * 0.4f;
                _edge = c.move != Vector3.zero && groundVel == Vector3.zero && world.FloorBelow(ahead) < pos.y - 0.7f;
                return;
            }
            Strand s = null; int leg = 0; Vector3 at = Vector3.zero;
            for (int i = 0; i < 2; i++)
            {
                if (!grabbing[i]) continue;
                if (_web[i] != null) { s = _web[i]; leg = _leg[i]; at = grabAt[i]; break; }
                if (skid == Vector3.zero && _grabHi[i].y < grabAt[i].y + 0.7f && Mantle(i, c)) { _vaultSpeed = 1.3f; events.Add(new Deed { type = Did.Perch }); return; }
            }
            if (s == null && !Holding && vel.y < 0f && lines[0].state != LineState.Attached && lines[1].state != LineState.Attached) s = world.webs.Near(pos + new Vector3(c.head.x, 0, c.head.z), T.PERCH_CATCH, out leg, out at);
            if (s == null) return;
            grabbing[0] = grabbing[1] = false; skid = Vector3.zero; wallRun = Vector3.zero; _pushT = 0f;
            perch = s; _perchLeg = leg; _perchAt = G.Dist(at, s.at[leg]); grounded = true;
            events.Add(new Deed { type = Did.Perch });
        }

        /// On a web: a spring under your feet carries you to it, the stick walks you along it.
        void Balance(float dt, Controls c)
        {
            Vector3 a = perch.at[_perchLeg], b = perch.at[_perchLeg + 1]; float len = G.Dist(a, b); Vector3 d = (b - a) / Mathf.Max(len, 1e-3f);
            _perchAt += G.Dot(c.move, d) * T.PERCH_WALK * dt;
            if (_perchAt < 0f && _perchLeg > 0) { _perchLeg--; _perchAt += G.Dist(perch.at[_perchLeg], a); }
            else if (_perchAt > len && _perchLeg < perch.at.Length - 2) { _perchLeg++; _perchAt -= len; }
            else _perchAt = Mathf.Clamp(_perchAt, Mathf.Min(_perchLeg == 0 ? 0.6f : 0f, len * 0.5f), Mathf.Max(len - (_perchLeg == perch.at.Length - 2 ? 0.6f : 0f), len * 0.5f));
            Vector3 to = G.Lerp(perch.at[_perchLeg], perch.at[_perchLeg + 1], _perchAt / Mathf.Max(G.Dist(perch.at[_perchLeg], perch.at[_perchLeg + 1]), 1e-3f)) - new Vector3(c.head.x, 0, c.head.z);
            const float w = T.PERCH_PULL;
            vel += ((to - pos) * (w * w) - vel * (2f * w)) * dt; pos += vel * dt;
            for (int i = 0; i < 2; i++)
            {
                if (lines[i].state != LineState.Attached) continue;
                Winch(i, dt, c);
                if (!lines[i].Wrap(pos + c.hands[i].pos)) lines[i].Release();
            }
            bool stay = grounded;                                             // a zip has already lifted you off
            Collide(c);
            grounded = stay; airTime = 0f;
            if (!stay) perch = null;
        }

        /// A wall you could put a foot against: the nearest one, no more than a step away.
        bool WallBy(Controls c, out Vector3 n)
        {
            n = Vector3.zero; if (airTime < 0.12f || _kickRest > 0f || vaulting > 0f || dash > 0f || lines[0].taut || lines[1].taut) return false;
            float best = 1.0f; Vector3 at = pos + new Vector3(c.head.x, 0.7f, c.head.z);
            for (int k = 0; k < 8; k++) { var d = new Vector3(Mathf.Cos(k * 0.7854f), 0, Mathf.Sin(k * 0.7854f)); if (world.Raycast(at, d, best) && Mathf.Abs(world.hitN.y) < 0.2f) { best = world.hitT; n = world.hitN; } }
            return n != Vector3.zero;
        }

        /// Over your shoulder and up again: what you fell with you keep, forwards.
        public void Roll(float fall, Vector3 look)
        {
            Vector3 v = vel - groundVel; v.y = 0f; float s = G.Len(v); Vector3 d = s > 2f ? v / s : look; float to = Mathf.Min(s + fall * 0.35f, careful ? 6f : 19f); vel = groundVel + d * (careful ? to : Mathf.Max(to, s)); rolling = 0.62f;
        }

        /// Off it with all the speed you have: the way you look, if that is away from the wall.
        void WallJump(Vector3 n, Vector3 look)
        {
            float now = G.Dot(vel, n); _leapt = true;
            if (now < T.WALL_JUMP_OUT) vel += n * (T.WALL_JUMP_OUT - now);
            if (G.Dot(look, n) > 0.35f) { float s = G.Flat(vel); vel.x = look.x * s; vel.z = look.z * s; }
            vel.y = Mathf.Max(vel.y, T.WALL_JUMP_UP);
            wallRun = Vector3.zero; _runRest = 0.45f; _shoved[0] = _shoved[1] = 0f; _slap[0] = _slap[1] = 0.35f;
            events.Add(new Deed { type = Did.Jump });
        }

        void TryGrab(int i, Vector3 hand)
        {
            _web[i] = null;
            float best = T.CLIMB_REACH;
            int on = -1; bool found = false;
            Vector3 a = Vector3.zero, b = Vector3.zero;
            world.Near(hand, T.CLIMB_REACH, _ids);
            foreach (int id in _ids)
            {
                float dist = G.Dist(hand, G.Clamp(hand, world.lo[id], world.hi[id]));
                if (dist < best) { best = dist; a = world.lo[id]; b = world.hi[id]; found = true; }
            }
            if (movers != null)
                for (int k = 0; k < movers.lo.Count; k++)
                {
                    float dist = G.Dist(hand, G.Clamp(hand, movers.lo[k], movers.hi[k]));
                    if (dist < best) { best = dist; a = movers.lo[k]; b = movers.hi[k]; on = movers.key[k]; found = true; }
                }
            if (!found)
            {
                Strand s = world.webs.Near(hand, T.WEB_REACH, out int leg, out Vector3 p);
                if (s == null) return;
                Vector3 way = G.Norm(s.at[leg + 1] - s.at[leg]);
                _web[i] = s; _leg[i] = leg; _hang = 0f;
                grabbing[i] = true; grabAt[i] = _grabLo[i] = _grabHi[i] = p; grabN[i] = G.Up; _grabKey[i] = -1;
                skid = grabbing[1 - i] ? Vector3.zero : way * G.Dot(vel, way);
                events.Add(new Deed { type = Did.Grab, hand = i, speed = G.Len(vel) });
                return;
            }
            Vector3 d = hand - G.Clamp(hand, a, b);
            Vector3 n = best > 1e-4f ? d / best : SolidWorld.FaceOf(hand, a, b), abs = G.Abs(n);
            int axis = abs.x >= abs.y && abs.x >= abs.z ? 0 : abs.y >= abs.z ? 1 : 2;
            n = Vector3.zero; n[axis] = G.Sign((hand - (a + b) * 0.5f)[axis]);        // the face, never a diagonal
            Vector3 baseVel = on >= 0 ? movers.Velocity(on) : Vector3.zero;
            grabbing[i] = true; grabAt[i] = hand; grabN[i] = n;
            _grabKey[i] = on; _grabLo[i] = a; _grabHi[i] = b;
            if (on >= 0) _grabLocal[i] = hand - movers.Origin(on);
            // Too fast to just stop: on a wide wall your hands drag along it first.
            Vector3 rel = vel - baseVel, side = rel - n * G.Dot(rel, n), wide = G.Mul(b - a, Vector3.one - G.Abs(n));
            if (!grabbing[1 - i]) skid = G.Len(side) > T.SKID_FROM && G.Len(wide) > 8f && on < 0 ? side : Vector3.zero;
            events.Add(new Deed { type = Did.Grab, hand = i, speed = G.Len(rel) });
        }

        /// Hands hold an edge and you are up at it: go over.
        bool Mantle(int i, Controls c)
        {
            Vector3 dir = Onto(i, c);
            float top = _grabHi[i].y;
            if (dir == Vector3.zero || !Clear(pos + new Vector3(c.head.x, 0, c.head.z) + dir * 0.75f, top)) return false;
            Vector3 b = HoldVel(i);
            grabbing[0] = grabbing[1] = false;
            skid = Vector3.zero;
            BeginVault(top, dir, 2.4f, b);
            return true;
        }

        /// From the body towards the thing a hand is holding; zero when you are above it.
        Vector3 Onto(int i, Controls c)
        {
            var body = new Vector3(pos.x + c.head.x, 0, pos.z + c.head.z);
            Vector3 d = G.Clamp(body, new Vector3(_grabLo[i].x, 0, _grabLo[i].z), new Vector3(_grabHi[i].x, 0, _grabHi[i].z)) - body;
            return G.Len(d) > 0.05f ? G.Norm(d) : Vector3.zero;
        }

        void BeginVault(float top, Vector3 dir, float speed, Vector3 on)
        {
            _vaultTop = top; _vaultDir = dir; _vaultSpeed = speed; _vaultVel = on;
            vaulting = 0.7f; grounded = false;
            events.Add(new Deed { type = Did.Vault, speed = speed });
        }

        /// Room for a crouched person standing at height y here?
        bool Clear(Vector3 at, float y)
        {
            world.Near(new Vector3(at.x, y + 0.72f, at.z), 0.6f, _ids);
            foreach (int id in _ids)
                if (world.lo[id].y < y + 1.3f && world.hi[id].y > y + 0.08f && Over(at, world.lo[id], world.hi[id], 0.2f)) return false;
            if (movers != null)
                for (int k = 0; k < movers.lo.Count; k++)
                    if (movers.lo[k].y < y + 1.3f && movers.hi[k].y > y + 0.08f && Over(at, movers.lo[k], movers.hi[k], 0.2f)) return false;
            return true;
        }

        static bool Over(Vector3 p, Vector3 a, Vector3 b, float r) => p.x > a.x - r && p.x < b.x + r && p.z > a.z - r && p.z < b.z + r;

        /// Running at a railing, a car or a parapet, or clipping a roof edge in flight: carry on over the top.
        void LookForEdge(float dt, Controls c)
        {
            _vaultRest -= dt;
            if (vaulting > 0f || _vaultRest > 0f || climbs || !c.assist) return;
            if (Holding)
            {
                for (int i = 0; i < 2; i++)
                {
                    if (!grabbing[i] || _web[i] != null || skid != Vector3.zero || _grabHi[i].y > pos.y + 1.2f || _grabHi[i].y < pos.y + 0.2f) continue;
                    Vector3 onto = Onto(i, c);
                    if (onto != Vector3.zero && (G.Dot(c.move, onto) > 0.4f || c.hands[i].vel.y < -0.6f) && Mantle(i, c)) return;
                }
                return;
            }
            Vector3 rel = vel - groundVel, dir = c.move;
            float hs = G.Flat(rel), most = T.VAULT_HIGH;
            if (!grounded)
            {
                if (hs < 3f || lines[0].taut || lines[1].taut || vel.y > 7f) return;
                dir = new Vector3(rel.x, 0, rel.z); most = T.VAULT_AIR;
            }
            else if (G.Len(dir) < 0.5f) return;
            dir = G.Norm(dir);
            Vector3 body = pos + new Vector3(c.head.x, 0, c.head.z);
            Vector3 ahead = body + dir * (T.BODY_RADIUS + Mathf.Clamp(hs * 0.075f, 0.12f, 0.9f));
            float top = float.NegativeInfinity; Vector3 on = Vector3.zero;
            world.Near(ahead + G.Up * (most * 0.5f + 0.2f), most * 0.5f + 0.3f, _ids);
            foreach (int id in _ids) if (InWay(body, ahead, world.lo[id], world.hi[id], most) && (wallRun == Vector3.zero || Mathf.Max(G.Dot(world.lo[id], wallRun), G.Dot(world.hi[id], wallRun)) > G.Dot(body, wallRun) + ACROSS)) top = Mathf.Max(top, world.hi[id].y);
            if (movers != null)
                for (int k = 0; k < movers.lo.Count; k++)
                    if (movers.hi[k].y > top && InWay(body, ahead, movers.lo[k], movers.hi[k], most)) { top = movers.hi[k].y; on = movers.vel[k]; }
            if (float.IsNegativeInfinity(top) || top > pos.y + most || !Clear(ahead + dir * 0.25f, top)) return;
            BeginVault(top, dir, Mathf.Max(hs, T.VAULT_OUT), on);
        }

        /// A box between here and there that is too tall to step on.
        bool InWay(Vector3 p, Vector3 q, Vector3 a, Vector3 b, float most)
        {
            if (b.y < pos.y + T.VAULT_LOW || a.y > pos.y + most) return false;
            return Over(q, a, b, 0.05f) || Over((p + q) * 0.5f, a, b, 0.05f);
        }

        /// Hands stop at surfaces. Slap one hard enough and it throws you the other way.
        void Touch(float dt, Controls c)
        {
            for (int i = 0; i < 2; i++)
            {
                _slap[i] -= dt;
                HandInput hi = c.hands[i];
                Vector3 want = pos + hi.pos;
                if (grabbing[i]) { handAt[i] = want; handN[i] = Vector3.zero; _handOk[i] = true; _shoved[i] = 0f; continue; }
                Vector3 tip = hi.tip - hi.pos;
                // Sweep from where the hand last was, carried along by the body, so nothing thin is skipped.
                Vector3 at = _handOk[i] ? handAt[i] + vel * dt : want, gap = want - at;
                if (G.Len(gap) > 0.55f) { at = want; gap = Vector3.zero; }
                int steps = Mathf.Clamp(Mathf.CeilToInt(G.Len(gap) / 0.05f), 1, 8);
                Vector3 n = Vector3.zero;
                world.Near(want, 0.45f + G.Len(gap), _ids);
                _close.Clear();
                if (movers != null)
                    for (int k = 0; k < movers.lo.Count; k++)
                        if (G.Dist2(want, G.Clamp(want, movers.lo[k], movers.hi[k])) < 0.36f) _close.Add(k);
                _handOk[i] = true;
                if (_ids.Count == 0 && _close.Count == 0) { handAt[i] = want; handN[i] = n; continue; }
                for (int s = 0; s < steps; s++)
                {
                    at += (want - at) / (steps - s);
                    foreach (int id in _ids) { Vector3 m = Out(at, tip, world.lo[id], world.hi[id]); if (m != Vector3.zero) { at += m; n = m; } }
                    foreach (int k in _close) { Vector3 m = Out(at, tip, movers.lo[k], movers.hi[k]); if (m != Vector3.zero) { at += m; n = m; } }
                }
                handAt[i] = at;
                handN[i] = n = G.Norm(n);
                // Both hands at once is a jump: out and up. A hand running along the wall never shoves by itself.
                _shoved[i] -= dt;
                Vector3 wall = wallRun != Vector3.zero ? wallRun : Mathf.Abs(n.y) < 0.3f ? n : Vector3.zero;
                if (hi.busy) { _shoved[i] = 0f; continue; }
                if (wall != Vector3.zero && !grounded && vaulting <= 0f && lines[i].state == LineState.Idle && !climbs && Shoves(hi.vel, wall, wallRun != Vector3.zero ? 2.4f : T.SHOVE_FROM)) _shoved[i] = 0.15f;
                if (_shoved[0] > 0f && _shoved[1] > 0f && wall != Vector3.zero) { WallJump(wall, c.look); continue; }
                if (n == Vector3.zero || !c.assist || vaulting > 0f || wallRun != Vector3.zero) continue;
                float into = -G.Dot(hi.vel, n);
                if (Shoves(hi.vel, n, grounded ? T.SHOVE_FROM * 1.9f : c.pump > 0.25f || Along(c) ? 2.4f : T.SHOVE_FROM) && _slap[i] <= 0f && lines[i].state == LineState.Idle)
                {
                    _slap[i] = 0.35f;
                    float give = Mathf.Min(into * T.SHOVE_GAIN, T.SHOVE_MAX), now = G.Dot(vel, n);
                    if (now < give) vel += n * (give - now);
                    if (n.y > 0.6f) grounded = false;
                    events.Add(new Deed { type = Did.Slap, hand = i, speed = into });
                }
            }
        }

        /// Straight at the wall, and meant. Arms pumping beside it brush it all the time.
        static bool Shoves(Vector3 hand, Vector3 n, float from) { float into = -G.Dot(hand, n); return into > from && into > 0.7f * G.Len(hand); }

        /// How far a hand must move to leave a box: fist and fingertips, whichever is deeper.
        static Vector3 Out(Vector3 at, Vector3 tip, Vector3 a, Vector3 b)
        {
            Vector3 m = BallOut(at, T.FIST, a, b);
            return m + BallOut(at + tip + m, T.TIP, a, b);
        }

        static Vector3 BallOut(Vector3 p, float r, Vector3 a, Vector3 b)
        {
            Vector3 d = p - G.Clamp(p, a, b); float l = G.Len(d);
            if (l >= r) return Vector3.zero;
            if (l > 1e-5f) return d * ((r - l) / l);
            Vector3 n = SolidWorld.FaceOf(p, a, b);
            return n * (r + (n.x + n.y + n.z > 0f ? G.Dot(b - p, n) : G.Dot(a - p, n)));
        }

        /// Slow-changing surroundings, looked up once a frame instead of once a substep.
        void Survey(Controls c)
        {
            wallNear = 0f; _slipTurn = 0f;
            float hs = G.Flat(vel);
            if (c.assist && !grounded && hs > 7f) _slipTurn = Slip(c, hs);
            for (int i = 0; i < 2; i++)
                if (lines[i].state == LineState.Attached && c.assist && vel.y < 1f)
                    _floor[i] = world.FloorBelow(new Vector3(pos.x + vel.x * 0.35f, pos.y + 0.5f, pos.z + vel.z * 0.35f));
        }

        /// Look down the path; if it grazes a wall, turn along it. Head-on hits are left alone.
        float Slip(Controls c, float hs)
        {
            Vector3 a = pos + new Vector3(c.head.x, c.head.y * 0.6f, c.head.z), dir = new Vector3(vel.x / hs, 0, vel.z / hs);
            float by = 0f, look = hs * T.SLIP_LOOK + T.SLIP_MARGIN;
            if (world.Raycast(a, dir, look) && world.hitN.y == 0f)
            {
                Vector3 n = world.hitN;
                float into = -(dir.x * n.x + dir.z * n.z);                    // 1 = head-on
                if (into < 0.88f) by = G.Sign(-dir.z * n.x + dir.x * n.z) * (1f - world.hitT / look) * (1f - G.Smooth(0.6f, 0.88f, into));
            }
            for (int k = 0; k < 2; k++)                                       // keep an arm's length from walls alongside
            {
                float s = k == 0 ? -1f : 1f;
                if (!world.Raycast(a, new Vector3(-dir.z * s, 0, dir.x * s), T.SLIP_MARGIN)) continue;
                float near = 1f - world.hitT / T.SLIP_MARGIN;
                bool free = _runRest <= 0f && lines[0].state == LineState.Idle && lines[1].state == LineState.Idle; by += s * near * (free && (c.pump > 0.35f || Along(c)) ? 0.9f : free ? 0f : -0.5f);          // unless you are about to run on it
                wallNear = Mathf.Max(wallNear, near);
            }
            return Mathf.Clamp(by, -1f, 1f);
        }

        void Substep(float dt, Controls c)
        {
            for (int i = 0; i < 2; i++) if (lines[i].state == LineState.Flying) lines[i].Fly(dt, pos + c.hands[i].pos);
            if (Holding) { Climb(dt, c); return; }
            _set = 0;
            if (perch != null) { Balance(dt, c); return; }
            if (vaulting > 0f) { GoOver(dt, c); return; }

            if (_pushT > 0f) { float k = Mathf.Min(1f, dt / _pushT); vel += _push * k; _push -= _push * k; _pushT -= dt; }
            if (hover > 0f)
            {
                Vector3 d = hoverAt - pos; float l = G.Len(d); hover -= dt;
                vel = Vector3.MoveTowards(vel, d * (Mathf.Min(T.DASH_SPEED, l * 4.5f) / Mathf.Max(l, 0.01f)), T.DASH_PULL * dt);
            }
            else if (dash > 0f)
            {
                Vector3 d = dashTo - pos; float l = G.Len(d); dash = l < 2.1f / _dashEase ? 0f : dash - dt;
                vel = Vector3.MoveTowards(vel, d * (Mathf.Min(_dashTop, l * _dashEase) / Mathf.Max(l, 0.01f)), (_dashTop > T.DASH_SPEED ? 20f : _dashEase > T.DASH_EASE ? 1.6f : 1f) * T.DASH_PULL * dt);
            }
            else if (climbs) RunUp(dt, c);
            else if (wallRun != Vector3.zero) RunWall(dt, c);
            else if (lines[0].zip > 0f && lines[1].zip > 0f) { }                // both arms: straight there, no sag
            else vel.y -= (T.GRAVITY + (vel.y < 4f ? T.DIVE_PULL * dive : 0f)) * dt;
            if (grounded || dash > 0f || hover > 0f) _pushing = 0f; else if (_pushing > 0f) { float a = Mathf.Min(_pushing, T.RELEASE_BOOST * 9f * dt); _pushing -= a; vel += G.Norm(vel) * a; }
            float speed = G.Len(vel), drag = T.DRAG * speed;
            if (speed > T.FALL_SOFT_CAP) drag += T.FALL_CAP_DRAG * (speed - T.FALL_SOFT_CAP);
            vel /= 1f + drag * dt;

            if (dash > 0f || hover > 0f) { } else if (grounded) Run(dt, c); else if (wallRun == Vector3.zero) FlyBody(dt, c);

            for (int i = 0; i < 2; i++) if (lines[i].state == LineState.Attached) { if (climbs) Haul(i, dt, c); else Winch(i, dt, c); }
            if (!climbs) Solve(dt, c);
            pos += vel * dt;
            for (int i = 0; i < 2; i++)
                if (lines[i].state == LineState.Attached && !lines[i].Wrap(pos + c.hands[i].pos)) lines[i].Release();
            Collide(c);
            airTime = grounded ? 0f : airTime + dt;
        }

        /// Everything here is relative to what you stand on.
        void Run(float dt, Controls c)
        {
            Vector3 g = groundVel, m = _edge ? Vector3.zero : c.move;
            float gs = G.Flat(vel - g);
            if (gs > T.RUN_SPEED * 1.05f)                                     // landed fast: slide it out, steerable
            {
                float k = rolling > 0f ? 1f : Mathf.Max(0f, gs - (careful ? T.SLIDE_DECEL * 4f : T.SLIDE_DECEL) * dt) / gs;
                vel.x = g.x + (vel.x - g.x) * k + m.x * T.STEER * dt;
                vel.z = g.z + (vel.z - g.z) * k + m.z * T.STEER * dt;
                return;
            }
            float pace = T.RUN_SPEED * (1f - 0.75f * sling);                  // the slingshot pulls back
            var d = new Vector3(g.x + m.x * pace - vel.x, 0, g.z + m.z * pace - vel.z);
            vel += G.Limit(d, (lines[0].taut || lines[1].taut ? 6f : T.RUN_ACCEL) * dt);
        }

        void FlyBody(float dt, Controls c)
        {
            Vector3 m = c.move; float hs = G.Flat(vel);
            if (G.Dot(m, m) > 0.01f)
            {
                if (hs > 3f)
                {
                    float fx = vel.x / hs, fz = vel.z / hs, fwd = m.x * fx + m.z * fz;
                    Turn((-m.x * fz + m.z * fx) * T.STEER * dt / Mathf.Max(hs, 8f));
                    float push = fwd * T.AIR_PUSH * dt * (fwd > 0f ? 1f - G.Smooth(T.AIR_PUSH_MAX_SPEED * 0.6f, T.AIR_PUSH_MAX_SPEED, hs) : 1.4f);
                    vel.x += fx * push; vel.z += fz * push;
                }
                else { vel.x += m.x * T.AIR_PUSH * 1.6f * dt; vel.z += m.z * T.AIR_PUSH * 1.6f * dt; }
            }
            if (_slipTurn != 0f && hs > 7f) Turn(_slipTurn * T.SLIP_ACCEL * dt / hs);
            if (glide <= 0f) return;
            // Arms wide: you sink slower, carry forward, and lean into turns.
            if (vel.y < -T.GLIDE_SINK) vel.y += Mathf.Min(T.GLIDE_LIFT, (-T.GLIDE_SINK - vel.y) * 8f + T.GRAVITY) * glide * dt;
            if (hs < T.GLIDE_SPEED) { Vector3 f = hs > 3f ? new Vector3(vel.x / hs, 0, vel.z / hs) : c.look; vel += f * (T.GLIDE_PUSH * glide * dt); }
            Turn(_bank * T.GLIDE_TURN * glide * dt);
        }

        /// Along the wall, level, held an arm's length off it. Pumping your arms is faster, and leaning into the wall takes you up it.
        void RunWall(float dt, Controls c)
        {
            Vector3 n = wallRun, along = vel - n * G.Dot(vel, n); along.y = 0f; float hs = G.Len(along), pace = T.WALL_RUN_SPEED * (1f + 0.3f * c.pump);
            along = hs > 0.1f ? along / hs : Vector3.zero;
            bool on = _idle <= 0f; hs = !on ? hs - 12f * dt : hs < pace ? Mathf.Min(pace, hs + 30f * dt) : hs - 1.5f * dt;
            float lift = on ? T.WALL_RUN_LIFT * Mathf.Clamp01((-G.Dot(c.move, n) - 0.2f) / 0.6f) : -4f, up = Mathf.MoveTowards(vel.y, lift, (vel.y > 0f && vel.y > lift ? T.GRAVITY : 40f) * dt);          // a jump runs out by itself, a fall is caught
            float into = Mathf.MoveTowards(G.Dot(vel, n), Mathf.Clamp((T.WALL_RUN_GAP - _runGap) * 8f, -4f, 7f), 70f * dt);      // walls step in and out; you never jerk after them
            _runGap += into * dt;
            vel = along * Mathf.Max(hs, 0f) + n * into + G.Up * up;
        }

        /// Rotate horizontal velocity. Speed is untouched.
        void Turn(float ang)
        {
            float co = Mathf.Cos(ang), sn = Mathf.Sin(ang), x = vel.x;
            vel.x = x * co - vel.z * sn; vel.z = x * sn + vel.z * co;
        }

        void Winch(int i, float dt, Controls c)
        {
            SwingLine l = lines[i]; HandInput hi = c.hands[i];
            l.age += dt;
            Vector3 h = pos + hi.pos, p = l.Pivot;
            float dist = Mathf.Max(G.Dist(h, p), 1e-3f);
            Vector3 n = (h - p) / dist;

            // Grip: powered reel, ramped so it never starts with a jolt and eased when the line is loaded.
            float want = hi.reel ? T.REEL_SPEED * (1f - G.Smooth(T.REEL_TENSION_LIMIT * 0.6f, T.REEL_TENSION_LIMIT, l.tension)) : 0f;
            l.reel += Mathf.Clamp(want - l.reel, -T.REEL_SPEED * dt / 0.12f, T.REEL_SPEED * dt / T.REEL_RAMP);
            float cut = l.reel;

            // Yank: arm speed away from the anchor, multiplied. Past the bottom of the arc "away" is also where you are
            // going, and an arm thrown that way is the start of a throw.
            float arm = G.Dot(hi.vel, n), hs = G.Flat(vel);
            if (!grounded && hs > 6f && n.x * vel.x + n.z * vel.z > 0.25f * hs && G.Dot(hi.vel, vel) > 0.6f * G.Len(hi.vel) * G.Len(vel)) arm = 0f;
            l.yank = Mathf.Max(0f, arm - T.YANK_THRESHOLD);
            cut += l.yank * T.YANK_GAIN;

            if (l.FreeLength - dist > 0.05f) cut += T.SLACK_TAKE_UP;          // loose line comes in by itself

            // Ground guard: on the way down, shorten towards an arc that clears what is below.
            if (c.assist && vel.y < 1f && !grounded && p.y > h.y)
            {
                float over = l.FreeLength - Mathf.Max(p.y - _floor[i] - T.GUARD_CLEARANCE - hi.pos.y, 4f);
                if (over > 0f) cut += Mathf.Min(T.GUARD_RATE, over * 4f);
            }
            if (_slinging) { l.length = l.fixedLen + dist; l.yank = 0f; cut = 0f; }
            l.length = Mathf.Max(l.fixedLen + T.MIN_LENGTH, l.length - cut * dt);
            Zip(i, dt, arm, dist);
        }

        /// Yank really hard and the line hauls you in. One pull per yank: the arm has to slow down before the next.
        void Zip(int i, float dt, float arm, float dist)
        {
            SwingLine l = lines[i];
            l.tug = arm < T.ZIP_FROM * 0.6f ? 0f : l.tug + arm * dt / _pace;             // your arm moves in real time, however slowly the world does
            if (arm > T.ZIP_FROM && l.tug > T.ZIP_STROKE)
            {
                l.tug = float.NegativeInfinity; l.zip = T.ZIP_TIME;
                if (grounded) { vel.y = Mathf.Max(vel.y, T.ZIP_HOP); grounded = false; }
                sling = _slingT = 0f; _slinging = false;
                events.Add(new Deed { type = Did.Zip, hand = i, speed = arm });
            }
            if (l.zip <= 0f) return;
            l.zip -= dt;
            // Solve() damps the line, so holding it this much too short settles at that speed and never overshoots.
            float lead = Mathf.Min(T.ZIP_SPEED, dist * T.ZIP_EASE) * 2f * T.ROPE_DAMPING / (G.Tau * T.ROPE_HZ);
            l.length = Mathf.Max(l.fixedLen + T.MIN_LENGTH, l.fixedLen + dist - lead);      // instead of the winch, not on top of it
        }

        readonly SwingLine[] _active = new SwingLine[2];

        /// Lines only pull. Each is a soft one-sided distance constraint on the hand, so arm motion, body
        /// motion and winch all meet in the same equation. Solved together when both are out.
        void Solve(float dt, Controls c)
        {
            int count = 0;
            for (int i = 0; i < 2; i++)
            {
                SwingLine l = lines[i];
                l.taut = false; l.tension = 0f;
                if (l.state != LineState.Attached) continue;
                if (_slinging) { l.tension = sling * T.MAX_TENSION * 0.8f; continue; }      // runs out freely, but creaks
                Vector3 d = pos + c.hands[i].pos - l.Pivot; float dist = G.Len(d);
                l.n = d / Mathf.Max(dist, 1e-3f);
                l.stretch = dist - l.FreeLength;
                l.handSpeed = G.Dot(c.hands[i].vel - l.Pull(), l.n);
                l.impulse = 0f;
                if (l.stretch > -0.5f) { _active[count++] = l; Keel(l, c); }
            }
            if (count == 0) return;

            Vector3 v0 = vel;
            const float w = G.Tau * T.ROPE_HZ;
            float a1 = 2f * T.ROPE_DAMPING + dt * w, a2 = dt * w * a1, a3 = 1f / (1f + a2), cap = T.MAX_TENSION * dt;
            for (int it = 0; it < (count > 1 ? 6 : 1); it++)
                for (int q = 0; q < count; q++)
                {
                    SwingLine l = _active[q];
                    float cdot = G.Dot(vel, l.n) + l.handSpeed;
                    float j = l.stretch <= 0f ? cdot + l.stretch / dt : a2 * a3 * (cdot + (w / a1) * l.stretch) - a3 * l.impulse;
                    float next = Mathf.Clamp(l.impulse + j, 0f, cap);
                    vel += l.k * ((l.impulse - next) / l.km);
                    l.impulse = next;
                }
            for (int q = 0; q < count; q++)
            {
                SwingLine l = _active[q];
                l.tension = l.impulse / dt; l.taut = l.impulse > 1e-6f; l.slip = false;
                if (l.impulse >= cap * 0.999f)                                // clutch slips
                {
                    float past = G.Dot(vel, l.n) + l.handSpeed;
                    if (past > 0f) { l.length += past * dt; l.slip = true; }
                }
            }

            // Catch: when a line stops outward motion, most of that speed is steered into the swing instead
            // of vanishing. Falling dead straight under the anchor still just stops you.
            if (count == 1 && _active[0].taut)
            {
                SwingLine l = _active[0];
                float before = G.Dot(v0, v0), after = G.Dot(vel, vel);
                if (after < before)
                {
                    Vector3 side = vel - l.n * G.Dot(vel, l.n);
                    float vt = G.Len(side), share = G.Smooth(0.04f, 0.35f, vt / Mathf.Sqrt(before));
                    if (vt > 1f && share > 0f)
                    {
                        float away = G.Dot(v0, l.n);
                        float keep = c.assist ? 1f - (1f - T.CATCH_KEEP) * G.Smooth(0.4f, 2f, away) : away < 0.4f ? 1f : 0f;
                        vel += side * (Mathf.Min(T.REDIRECT_MAX * dt, Mathf.Sqrt(vt * vt + (before - after) * keep * share) - vt) / vt);
                    }
                }
            }
        }

        /// l.k is the direction the line may push you in; l.km its share along the line itself.
        void Keel(SwingLine l, Controls c)
        {
            l.k = l.n; l.km = 1f;
            float hs = G.Flat(vel);
            if (!c.assist || grounded || hs < 3f) return;
            var side = new Vector3(-vel.z / hs, 0, vel.x / hs);               // sideways, pointed at the anchor
            float off = -G.Dot(l.n, side);
            if (off < 0f) { off = -off; side = side * -1f; }
            if (off < 1e-3f) return;
            float wants = Mathf.Max(G.Dot(c.look, side), G.Dot(c.move, side) * 0.8f);
            float amount = T.KEEL * G.Smooth(3f, 9f, hs) * (1f - G.Smooth(0.22f, 0.6f, wants));
            amount = Mathf.Min(amount, 0.55f / (off * off));                  // never fake more than about half the pull
            l.k += side * (amount * off);
            l.km = G.Dot(l.k, l.n);
        }

        void Climb(float dt, Controls c)
        {
            Vector3 from = pos, to = Vector3.zero, on = Vector3.zero;
            int count = 0, mask = 0;
            if (OnWeb(0) || OnWeb(1)) Slide(dt);
            else if (skid != Vector3.zero)                                    // dragging down the wall, slowing
            {
                float v = G.Len(skid);
                skid = v > 2.5f ? skid * (Mathf.Max(0f, v - T.SKID_DECEL * dt) / v) : Vector3.zero;
                Vector3 m = Vector3.one * (T.CLIMB_REACH + 0.05f);
                for (int i = 0; i < 2; i++)
                {
                    if (!grabbing[i]) continue;
                    grabAt[i] += skid * dt;
                    if (G.Dist2(grabAt[i], G.Clamp(grabAt[i], _grabLo[i] - m, _grabHi[i] + m)) > 0f) grabbing[i] = false;      // ran out of wall
                }
                if (!Holding) { vel = skid; skid = Vector3.zero; return; }
            }
            for (int i = 0; i < 2; i++)
            {
                if (!grabbing[i]) continue;
                to += grabAt[i] - c.hands[i].pos;
                if (_grabKey[i] >= 0) on = movers.Velocity(_grabKey[i]);
                count++; mask |= 1 << i;
            }
            to /= count;
            if (mask != _set)                                                 // new hold: arms soak up the speed you came in with
            {
                if (_set == 0)
                {
                    _giveV = G.Limit(vel - on - skid, 26f);
                    _giveW = G.Len(_giveV) < 12f ? T.ARMS_GIVE : T.ARMS_GIVE * 0.7f;
                }
                _give = pos - to;
                _set = mask;
            }
            float w = _giveW;
            _giveV += (_give * (-w * w) - _giveV * (2f * w)) * dt;
            _give += _giveV * dt;
            if (G.Dot(_give, _give) < 1e-6f && G.Dot(_giveV, _giveV) < 1e-4f) _give = _giveV = Vector3.zero;
            pos = to + _give;
            Vector3 meant = pos;
            Collide(c);
            _give += pos - meant;
            vel = on + G.Limit(G.Lerp(vel - on, (pos - from) / dt - on, 1f - Mathf.Exp(-dt * 22f)), Mathf.Max(9f, G.Len(skid)));
            grounded = false; airTime = 0f;
        }

        /// Hanging from a web. One hand slides down a steep one, both hands hold.
        void Slide(float dt)
        {
            int i = OnWeb(0) ? 0 : 1; Strand s = _web[i]; Vector3 a = s.at[_leg[i]], b = s.at[_leg[i] + 1]; float len = G.Dist(a, b), at = G.Dist(grabAt[i], a);
            Vector3 d = (b - a) / Mathf.Max(len, 1e-3f); float v = G.Dot(skid, d); bool two = Holding && grabbing[0] && grabbing[1];
            _hang = two ? 0f : _hang + dt;
            if (!two && Mathf.Abs(d.y) > T.WEB_HANG) v -= d.y * T.GRAVITY * G.Smooth(0.15f, 0.6f, _hang + Mathf.Abs(v) * 0.2f) * dt;
            v = Mathf.MoveTowards(v, 0f, ((two ? T.WEB_BRAKE : Mathf.Abs(d.y) > T.WEB_HANG ? 0.6f : 4f) + T.WEB_DRAG * v * v) * dt);
            float room = Mathf.Max(0f, (v > 0f ? len - at : at) - 0.7f), most = Mathf.Sqrt(2f * T.WEB_BRAKE * room);
            v = Mathf.Clamp(v, -most, most);
            skid = d * v;
            for (int k = 0; k < 2; k++) if (grabbing[k]) grabAt[k] += skid * dt;
        }

        /// Up the face, then away over the top with the speed you had.
        void GoOver(float dt, Controls c)
        {
            vaulting -= dt;
            float need = _vaultTop + 0.06f - pos.y;
            if (need > 0f && vaulting > 0f) vel = _vaultVel + _vaultDir * Mathf.Min(_vaultSpeed, 2f) + G.Up * Mathf.Clamp(need / 0.16f, 3.2f, 8.5f);
            else { vel = _vaultVel + _vaultDir * _vaultSpeed + G.Up * 1.6f; vaulting = 0f; _vaultRest = 0.35f; }
            pos += vel * dt;
            Vector3 keep = vel;
            Collide(c);
            if (vaulting > 0f) vel = keep;
            airTime += dt;
        }

        /// Feet, chest and head spheres against the boxes. Slide along whatever is hit.
        bool _hopOut;
        void Collide(Controls c)
        {
            const float r = T.BODY_RADIUS;
            float top = Mathf.Max(0.9f, c.head.y);
            _onGround = false;
            // One broad query round the whole body; most substeps end here.
            var mid = new Vector3(pos.x + c.head.x, pos.y + top * 0.5f, pos.z + c.head.z);
            float wide = top * 0.5f + r + 0.3f;
            world.Near(mid, wide, _ids2);
            _close.Clear(); Vector3 stood = pos; bool jammed = false; _hopOut &= vel.y > 0f;
            if (movers != null && !_hopOut)
                for (int k = 0; k < movers.lo.Count; k++)
                    if (G.Dist2(mid, G.Clamp(mid, movers.lo[k], movers.hi[k])) < wide * wide) _close.Add(k);
            if (_ids2.Count > 0 || _close.Count > 0)
                for (int k = 0; k < 3; k++)
                {
                    float oy = k == 0 ? r : k == 1 ? top * 0.55f : top;
                    foreach (int id in _ids2) Push(c, k, oy, world.lo[id], world.hi[id], Vector3.zero);
                    foreach (int id in _close) { Vector3 was = pos; Push(c, k, oy, movers.lo[id], movers.hi[id], movers.vel[id]); jammed |= G.Dot(pos - was, was - stood) < -1e-4f; }
                }
            if (jammed) { pos = stood; vel = G.Up * 9.5f; _hopOut = true; _onGround = false; }          // between two cars, or a car and the road, the only way out is up: over the roof
            if (grounded && !_onGround && !jammed && vel.y <= 0f && vel.y > -1f && world.Raycast(new Vector3(mid.x, pos.y + 0.2f, mid.z), G.Down, 0.2f + T.STEP) && world.hitN.y > 0.9f) { pos.y += 0.2f - world.hitT; vel.y = 0f; _onGround = true; groundVel = Vector3.zero; }          // and down one, too
            grounded = _onGround;
            if (!grounded) groundVel = Vector3.zero;
        }

        void Push(Controls c, int k, float oy, Vector3 a, Vector3 b, Vector3 moving)
        {
            const float r = T.BODY_RADIUS;
            var p = new Vector3(pos.x + c.head.x, pos.y + oy, pos.z + c.head.z);
            Vector3 n = p - G.Clamp(p, a, b); float d = G.Len(n);
            if (d >= r) return;
            // A kerb or a step is something you walk up, not something you bump into.
            if (k == 0 && grounded && vel.y < 1f && b.y > pos.y - 0.01f && b.y < pos.y + T.STEP) { pos.y = b.y + Mathf.Sqrt(Mathf.Max(0f, r * r - n.x * n.x - n.z * n.z)) - r; vel.y = Mathf.Max(vel.y, moving.y); _onGround = true; groundVel = moving; return; }
            float push = r - d;
            if (d > 1e-6f) n /= d;
            else                                                              // centre inside: leave by the nearest face
            {
                n = SolidWorld.FaceOf(p, a, b);
                push = r + (n.x + n.y + n.z < 0f ? G.Dot(a - p, n) : G.Dot(b - p, n));
            }
            pos += n * push;
            float vn = G.Dot(vel - moving, n);
            if (vn < 0f)
            {
                vel -= n * vn;
                if (vn < -3f)
                {
                    events.Add(new Deed { type = n.y > 0.6f ? Did.Land : Did.Bump, speed = -vn });
                    if (G.Len(moving) > 4f && n.y < 0.5f) vel.y = Mathf.Max(vel.y, 4.5f);      // up over the bonnet
                }
            }
            if (n.y > 0.6f && k == 0) { _onGround = true; groundVel = moving; }
        }
    }
}
