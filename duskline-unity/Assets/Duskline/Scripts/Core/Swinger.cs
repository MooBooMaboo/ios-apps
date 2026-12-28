using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    public enum Did { Grab, Throw, Jump, Boost, Vault, Slap, Land, Bump }
    public struct Deed { public Did type; public int hand; public float speed; }

    /// Where one hand is and what it wants.
    public class HandInput
    {
        public Vector3 pos = new Vector3(0, 1.2f, -0.35f);    // the fist that holds the line, relative to the rig
        public Vector3 tip = new Vector3(0, 1.2f, -0.45f);    // and the fingertips
        public Vector3 vel;                                   // real arm motion only
        public bool fire, reel;
        public Pick target = Pick.None;
    }

    public class Controls
    {
        public Vector3 head = new Vector3(0, 1.65f, 0);
        public Vector3 look = new Vector3(0, 0, -1);          // where you face, horizontal
        public Vector3 move;                                  // stick, world axes, length 0..1
        public bool jump, assist = true;                      // assist false = raw physics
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
        float _slipTurn;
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
        }

        /// Step the movers first: they hand over where everything is at the start of this frame.
        public void Step(float dt, Controls c)
        {
            dt = Mathf.Min(dt, 0.05f);
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / substep - 1e-4f));
            Vector3 before = vel;
            Buttons(c);
            Survey(c);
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
        Vector3 HoldVel(int i) => _grabKey[i] >= 0 ? movers.Velocity(_grabKey[i]) : Vector3.zero;

        void Buttons(Controls c)
        {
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
                    if (swung && c.assist) Boost(p, h);
                }
                // Keep the grip squeezed and the hand takes hold of the first thing it reaches.
                if (hi.reel && !grabbing[i] && l.state == LineState.Idle && vaulting <= 0f && (!_wasReel[i] || (!grounded && airTime > 0.15f))) TryGrab(i, h);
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
            if (c.jump && !_wasJump)
            {
                if (grounded) { vel.y = T.JUMP; grounded = false; events.Add(new Deed { type = Did.Jump }); }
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
            _wasJump = c.jump;
        }

        /// Letting go while rising past the bottom of the arc pays a little extra.
        void Boost(Vector3 p, Vector3 hand)
        {
            float speed = G.Len(vel);
            if (vel.y < 2f || speed < 8f) return;
            float past = Mathf.Acos(Mathf.Clamp(-G.Norm(hand - p).y, -1f, 1f));      // angle from hanging straight down
            float q = G.Smooth(0.3f, 0.65f, past) * (1f - G.Smooth(1.15f, 1.5f, past)) * (1f - G.Smooth(T.BOOST_MAX_SPEED * 0.7f, T.BOOST_MAX_SPEED, speed));
            if (q <= 0.05f) return;
            vel *= 1f + T.RELEASE_BOOST * q / speed;
            events.Add(new Deed { type = Did.Boost, speed = q });
        }

        void TryGrab(int i, Vector3 hand)
        {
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
            if (!found) return;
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
            if (vaulting > 0f || _vaultRest > 0f || !c.assist) return;
            if (Holding)
            {
                for (int i = 0; i < 2; i++)
                {
                    if (!grabbing[i] || skid != Vector3.zero || _grabHi[i].y > pos.y + 1.2f || _grabHi[i].y < pos.y + 0.2f) continue;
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
            foreach (int id in _ids) if (InWay(body, ahead, world.lo[id], world.hi[id], most)) top = Mathf.Max(top, world.hi[id].y);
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
                if (grabbing[i]) { handAt[i] = want; handN[i] = Vector3.zero; _handOk[i] = true; continue; }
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
                if (n == Vector3.zero || !c.assist || vaulting > 0f) continue;
                float into = -G.Dot(hi.vel, n);
                if (into > (grounded ? T.SHOVE_FROM * 1.9f : T.SHOVE_FROM) && _slap[i] <= 0f && lines[i].state == LineState.Idle)
                {
                    _slap[i] = 0.35f;
                    float give = Mathf.Min(into * T.SHOVE_GAIN, T.SHOVE_MAX), now = G.Dot(vel, n);
                    if (now < give) vel += n * (give - now);
                    if (n.y > 0.6f) grounded = false;
                    events.Add(new Deed { type = Did.Slap, hand = i, speed = into });
                }
            }
        }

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
                by -= s * near * 0.5f;
                wallNear = Mathf.Max(wallNear, near);
            }
            return Mathf.Clamp(by, -1f, 1f);
        }

        void Substep(float dt, Controls c)
        {
            for (int i = 0; i < 2; i++) if (lines[i].state == LineState.Flying) lines[i].Fly(dt, pos + c.hands[i].pos);
            if (Holding) { Climb(dt, c); return; }
            _set = 0;
            if (vaulting > 0f) { GoOver(dt, c); return; }

            vel.y -= T.GRAVITY * dt;
            float speed = G.Len(vel), drag = T.DRAG * speed;
            if (speed > T.FALL_SOFT_CAP) drag += T.FALL_CAP_DRAG * (speed - T.FALL_SOFT_CAP);
            vel /= 1f + drag * dt;

            if (grounded) Run(dt, c); else FlyBody(dt, c);

            for (int i = 0; i < 2; i++) if (lines[i].state == LineState.Attached) Winch(i, dt, c);
            Solve(dt, c);
            pos += vel * dt;
            for (int i = 0; i < 2; i++)
                if (lines[i].state == LineState.Attached && !lines[i].Wrap(pos + c.hands[i].pos)) lines[i].Release();
            Collide(c);
            airTime = grounded ? 0f : airTime + dt;
        }

        /// Everything here is relative to what you stand on.
        void Run(float dt, Controls c)
        {
            Vector3 g = groundVel, m = c.move;
            float gs = G.Flat(vel - g);
            if (gs > T.RUN_SPEED * 1.05f)                                     // landed fast: slide it out, steerable
            {
                float k = Mathf.Max(0f, gs - T.SLIDE_DECEL * dt) / gs;
                vel.x = g.x + (vel.x - g.x) * k + m.x * T.STEER * dt;
                vel.z = g.z + (vel.z - g.z) * k + m.z * T.STEER * dt;
                return;
            }
            var d = new Vector3(g.x + m.x * T.RUN_SPEED - vel.x, 0, g.z + m.z * T.RUN_SPEED - vel.z);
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

            // Yank: arm speed away from the anchor, multiplied.
            l.yank = Mathf.Max(0f, G.Dot(hi.vel, n) - T.YANK_THRESHOLD);
            cut += l.yank * T.YANK_GAIN;

            if (l.FreeLength - dist > 0.05f) cut += T.SLACK_TAKE_UP;          // loose line comes in by itself

            // Ground guard: on the way down, shorten towards an arc that clears what is below.
            if (c.assist && vel.y < 1f && !grounded && p.y > h.y)
            {
                float over = l.FreeLength - Mathf.Max(p.y - _floor[i] - T.GUARD_CLEARANCE - hi.pos.y, 4f);
                if (over > 0f) cut += Mathf.Min(T.GUARD_RATE, over * 4f);
            }
            l.length = Mathf.Max(l.fixedLen + T.MIN_LENGTH, l.length - cut * dt);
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
            if (skid != Vector3.zero)                                         // dragging down the wall, slowing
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
        void Collide(Controls c)
        {
            const float r = T.BODY_RADIUS;
            float top = Mathf.Max(0.9f, c.head.y);
            _onGround = false;
            // One broad query round the whole body; most substeps end here.
            var mid = new Vector3(pos.x + c.head.x, pos.y + top * 0.5f, pos.z + c.head.z);
            float wide = top * 0.5f + r + 0.3f;
            world.Near(mid, wide, _ids2);
            _close.Clear();
            if (movers != null)
                for (int k = 0; k < movers.lo.Count; k++)
                    if (G.Dist2(mid, G.Clamp(mid, movers.lo[k], movers.hi[k])) < wide * wide) _close.Add(k);
            if (_ids2.Count > 0 || _close.Count > 0)
                for (int k = 0; k < 3; k++)
                {
                    float oy = k == 0 ? r : k == 1 ? top * 0.55f : top;
                    foreach (int id in _ids2) Push(c, k, oy, world.lo[id], world.hi[id], Vector3.zero);
                    foreach (int id in _close) Push(c, k, oy, movers.lo[id], movers.hi[id], movers.vel[id]);
                }
            grounded = _onGround;
            if (!grounded) groundVel = Vector3.zero;
        }

        void Push(Controls c, int k, float oy, Vector3 a, Vector3 b, Vector3 moving)
        {
            const float r = T.BODY_RADIUS;
            var p = new Vector3(pos.x + c.head.x, pos.y + oy, pos.z + c.head.z);
            Vector3 n = p - G.Clamp(p, a, b); float d = G.Len(n);
            if (d >= r) return;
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
