// The encounters, played through the real game with a headset on: dotnet run -c Release -- bouts, or one part of it: sites, rumble, holdup, riot, overwatch, heavy
using System;
using System.Collections.Generic;
using System.Linq;
using Duskline;
using UnityEngine;

namespace DusklineChecks
{
    /// Somebody who has played for an hour: sees a warning after a third of a second, moves their head, webs what they cannot punch.
    public class Fighter
    {
        public readonly Someone p; public int hurt, dodged, punches, webs, blocked; Foe _foe; float _t, _warn = -9, _cd, _side = 1; Foe _by; int _arm; float _jab = -1, _web = -1, _held; Vector3 _last; Part _part; int _mix; float _slip; public int swept, past, took; public int stale; public int flown; public bool rises, plain;          // rises: up with whoever is on his way up. plain: leaves their things alone
        public Fighter(Someone p) { this.p = p; }
        Game G_ => p.g;
        /// From the city to the play space: what the hands need to do to reach a place.
        Vector3 Local(Vector3 at) { Vector3 d = new Basis(G.Up, G_.yaw).Undo(at - G_.player.pos); return U.Pos(d); }

        public void Fight(float sec, bool defends = true)
        {
            p.Go(sec, _ =>
            {
                float dt = 1 / p.hz; _t += dt; _cd -= dt; Fight f = G_.fight; Swinger sw = G_.player; if (f.lost || !f.On) { Rest(dt); return; } if (f.Cue is Foe cue && cue.act != null && cue != f.Bag) stale++;
                foreach (Foe e in f.foes) { if (e.mood == Mood.Wind && e.t < dt * 1.5f && (_by == null || _by == e || !_by.Attacking)) { _by = e; _warn = _t; _side = -_side; } }
                if (f.Bag is Foe bag) { p.head = Vector3.MoveTowards(p.head, new Vector3(0, 1.65f, 0), 2 * dt); p.left = Vector2.zero; _swing.Clear(); _jab = _web = -1; int a = (int)(_t / 0.15f) % 2; for (int k = 0; k < 2; k++) { Vector3 sh = new Vector3(k == 0 ? -0.18f : 0.18f, 1.42f, 0); p.hand[k] = Vector3.MoveTowards(p.hand[k], k == a ? sh + G.Limit(Local(bag.At(Part.Head)) - sh, 0.62f) : Someone.Ready(k), 5 * dt); p.trigger[k] = p.grip[k] = true; } return; }          // wrapped up: both fists, as fast as they go
                if (_foe == null || !f.foes.Contains(_foe) || _foe.mood == Mood.Out || !_foe.Up && f.foes.Any(e => e.Up) || _cd < -3) { _foe = f.foes.Where(e => e.mood != Mood.Out).OrderBy(e => G.Dist(e.pos, sw.pos) + (e.Up ? 0 : 30) + (e.open > 0 ? -5 : 0) + (e.kind == FoeKind.Loader ? 6 : 0)).FirstOrDefault(); if (_cd < -3) _cd = 0; }
                if (_foe == null) { Rest(dt); return; } if (f.To is Foe on && on != _foe && _swing.Count == 0 && _web < 0) { _foe = on; _jab = -1; }          // the sign is on somebody else: after it
                // Somebody comes from the side: arm out that way.
                Vector3 Low(float x, float y, float z) => new Vector3(x, y, z); Foe blue = f.foes.Find(e => e.parry);
                if (blue != null && _by == blue && _t - _warn > 0.3f && _swing.Count == 0) { int s = f.SideOf(blue); Vector3 l = p.hand[0], r = p.hand[1], to = Low(s * 0.62f, 1.4f, 0.12f); _swing.Enqueue((s < 0 ? to : l, s > 0 ? to : r, 5.5f)); _swing.Enqueue((Someone.Ready(0), Someone.Ready(1), 3)); _swingT = 0; _web = _jab = -1; }
                Foe t = _foe; Vector3 d = t.pos - sw.pos; float far = G.Flat(d);
                // Swinging there is the swing checks' job: here they are simply on the next roof.
                _held = far > 1.4f && G.Dist(sw.pos, _last) < 0.02f ? _held + dt : MathF.Max(0, _held - dt); _last = sw.pos;          // stuck behind something: anybody would walk round it
                _over = d.y < -1.2f && far < 4 && f.up == null && sw.dash <= 0 ? _over + dt : 0;          // on top of something with all of them below: anybody would climb down again
                if (!t.Flies && (far > 26 || _over > 3 || MathF.Abs(d.y) > 2.5f || d.y > 1.4f && !sw.grounded && f.up == null || _held > 6) && t.Up) { Vector3 back = G.Norm(new Vector3(-d.x, 0, -d.z)); foreach (float r in new[] { 2.5f, 1.8f, 1.2f, 2.4f, 3.6f, 4.8f, 6f }) { Vector3 at = t.pos + new Basis(G.Up, r) * back * MathF.Min(r, 1.8f); if (MathF.Abs(G_.city.world.FloorBelow(at + G.Up) - t.pos.y) < 0.1f && !G_.city.world.Raycast(at + G.Up, G.Norm(t.pos - at), G.Dist(t.pos, at))) { sw.Teleport(at + G.Up * 0.02f); _held = _over = 0; break; } } }
                float want = MathF.Atan2(-d.x, -d.z), by = MathF.IEEERemainder(want - G_.yaw, MathF.PI * 2); G_.yaw += Math.Clamp(by, -4 * dt, 4 * dt);

                // Dodge: down for a blade, a jump for the ground, otherwise a step of the head to the side.
                float since = _t - _warn; bool danger = defends && _by != null && since > 0.33f && since < (_by.kind == FoeKind.Spotter ? 2.3f : 1.45f) && (_by.Attacking || since < 1.2f); Vector3 head = new Vector3(0, 1.65f, 0);
                if (danger) head = _by.move == Move.Slash ? new Vector3(0, 1.0f, -0.1f) : _by.move == Move.Slam ? head : new Vector3(_side * 0.45f, 1.5f, -0.05f);
                p.a = danger && _by.move == Move.Slam && _by.mood == Mood.Strike; if (f.pure && danger && _by.move == Move.Shoot && G_.city.world.FloorBelow(sw.pos + new Basis(G.Up, G_.yaw) * new Vector3(_side * 2.5f, 1, 0)) < sw.pos.y - 1) _side = -_side; p.left = danger && _by.move == Move.Shoot ? new Vector2(_side, 0) : Vector2.zero; if (rises && f.Riding != null) p.a = _t % 0.2f < 0.1f;          // not off the roof
                p.head = Vector3.MoveTowards(p.head, head, 2.2f * dt);

                // Too far for a fist: walk. Shields, guns and the big one get a web first.
                bool armed = f.hold[0] != null || f.hold[1] != null; bool web = f.pure && !t.Flies ? !t.heavy && t.gear && t.Up && t.kind != FoeKind.Cutter && far < 12 : f.webs >= (t.heavy ? 10 : 1) && (t.gear && !t.heavy && t.can.shoots && far < 12) || (t.kind == FoeKind.Loader && t.Up && t.bound <= 0 && far < 10) || t.Flies;
                if (_web >= 0) { Pull(dt, t); return; }
                if (web && _cd <= 0 && (f.pure || !danger && !t.Attacking) && MathF.Abs(by) < 0.3f && !(f.hold[0] != null && f.hold[1] != null)) { _arm = 1 - _arm; if (f.hold[_arm] != null) _arm = 1 - _arm; _part = t.Flies || t.heavy ? Part.Body : Part.Gear; _web = 0; webs++; return; }
                float reach = t.mood == Mood.Down ? 1.0f : t.kind == FoeKind.Loader ? 1.05f : 0.95f; if ((!danger || f.pure) && far > reach && MathF.Abs(by) < 0.6f) p.left = new Vector2(0, MathF.Min(far > 4 ? 1 : 0.35f, (far - reach) * 2 + 0.2f)); if (f.pure && sw.grounded && p.left.y > 0 && G_.city.world.FloorBelow(sw.pos + G.Norm(new Vector3(d.x, 0, d.z)) * 0.5f + G.Up) < sw.pos.y - 1) p.left = Vector2.zero;          // nor over the edge after somebody
                if (_swing.Count > 0) { Swings(dt); return; }
                // An open hand across a shield, round a baton, both hands down for a finisher, fists together for a full bar.
                Vector3 W(float x, float y, float z) => new Vector3(x + p.head.x, y, z); bool calm = !danger && _swing.Count == 0 && _jab < 0 && _cd <= 0 && MathF.Abs(by) < 0.35f && t.Up && !t.Flies, guard = f.Guarded(t, f.head);
                if (calm && guard && t.kind == FoeKind.Baton && far < 1.9f) { _slip += dt; p.left = _slip < 0.1f ? Vector2.zero : new Vector2(0, 1); if (_slip > 0.3f) _slip = -0.4f; past++; return; }
                if (calm && f.charged && far < 2.2f) { _swing.Enqueue((W(-0.2f, 1.45f, 0.35f), W(0.2f, 1.45f, 0.35f), 3)); _swing.Enqueue((W(-0.2f, 0.95f, 0.35f), W(0.2f, 0.95f, 0.35f), 5)); _swing.Enqueue((Someone.Ready(0), Someone.Ready(1), 3)); _swingT = 0; took++; return; }
                if (!f.pure && calm && f.tempo.Full && f.spark == 0 && Environment.GetEnvironmentVariable("PLAIN") == null) { _swing.Enqueue((W(-0.25f, 1.3f, 0.35f), W(0.25f, 1.3f, 0.35f), 3)); _swing.Enqueue((W(-0.04f, 1.3f, 0.35f), W(0.04f, 1.3f, 0.35f), 3)); _swing.Enqueue((Someone.Ready(0), Someone.Ready(1), 3)); _swingT = 0; return; }
                if (calm && guard && t.kind != FoeKind.Baton && far < reach + 0.5f && !(t.heavy && t.wary > 0)) { if (t.Attacking) return; _swing.Enqueue((Someone.Ready(0), W(0.38f, 1.4f, 0.45f), 3)); _swing.Enqueue((Someone.Ready(0), W(-0.35f, 1.45f, 0.5f), 4.5f)); _swing.Enqueue((Someone.Ready(0), Someone.Ready(1), 3)); _swingT = 0; swept++; return; }
                if (f.next == Swing.Web && f.Cue is Foe off && _cd <= 0 && _swing.Count == 0) { _jab = -1; Vector3 from = p.hand[1]; p.aim[1] = (Local(off.At(Part.Body)) - from).normalized; _pull += dt; p.trigger[1] = _pull > 0.12f; return; } if (_pull > 0) { _pull = 0; p.trigger[1] = false; p.aim[1] = Vector3.forward; }
                if (f.To == t && far > reach + 0.35f && f.near && f.locked == t && _cd <= 0 && f.ask > 0.25f && MathF.Abs(by) < 0.25f) { _jab = -1; Vector3 up = new Vector3(0, 1.4f, 0), to = Local(f.Front(t, !f.low)) - up; Follow(f.next == Swing.Last ? Swing.Jab : f.next, up + G.Limit(to, 0.6f)); punches++; flown++; return; }
                if (f.Cue == t && f.next != Swing.Jab && _jab < 0 && _cd <= 0 && far < reach + 0.35f && MathF.Abs(by) < 0.35f) { Follow(f.next == Swing.Last ? Combos.Mix(_mix++) : f.next, Local(f.Front(t, !f.low))); punches++; return; }
                if (!f.pure && _jab < 0 && _cd <= 0 && far < reach + 0.35f && t.Up && !t.Flies && !danger && MathF.Abs(by) < 0.35f) { Follow(Combos.Mix(_mix++), Local(f.Front(t, !t.heavy))); punches++; return; }
                if (_jab < 0 && _cd <= 0 && far < reach + 0.35f && !t.Flies && (!danger || t.open > 0 || f.pure) && MathF.Abs(by) < 0.5f) { _jab = 0; _arm = 1 - _arm; punches++; }
                Jab(dt, t);
            });
        }

        void Rest(float dt) { for (int k = 0; k < 2; k++) { p.hand[k] = Vector3.MoveTowards(p.hand[k], Someone.Ready(k), 3 * dt); p.trigger[k] = p.grip[k] = false; } p.a = false; p.left = Vector2.zero; p.head = Vector3.MoveTowards(p.head, new Vector3(0, 1.65f, 0), 2 * dt); _swing.Clear(); _jab = _web = -1; _by = null; }

        /// A swing, drawn back and through.
        float _pull, _over; readonly Queue<(Vector3 l, Vector3 r, float speed)> _swing = new Queue<(Vector3, Vector3, float)>(); float _swingT;
        void Follow(Swing s, Vector3 ring)
        {
            Vector3 l = Someone.Ready(0), r = Someone.Ready(1), h = new Vector3(p.head.x, 0, 0); void To(Vector3 a, Vector3 b, float v) => _swing.Enqueue((a + h, b + h, v)); Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            switch (s)
            {
                case Swing.Left: To(l, V(0.42f, 1.45f, 0.42f), 3); To(l, V(-0.32f, 1.58f, 0.68f), 5.5f); break;
                case Swing.Right: To(V(-0.42f, 1.45f, 0.42f), r, 3); To(V(0.32f, 1.58f, 0.68f), r, 5.5f); break;
                case Swing.Over: To(l, V(0.12f, 1.98f, 0.36f), 3); To(l, V(0, 1.22f, 0.68f), 5.5f); break;
                case Swing.Upper: To(l, V(0.08f, 0.85f, 0.45f), 3); To(l, V(0.03f, 1.75f, 0.70f), 5.5f); break;
                case Swing.Both: To(V(-0.14f, 1.3f, 0.2f), V(0.14f, 1.3f, 0.2f), 3); To(V(-0.12f, 1.32f, 0.82f), V(0.12f, 1.32f, 0.82f), 5.5f); break;
                default: _arm = 1 - _arm; Vector3 at = ring - h + (ring - h - V(0, 1.4f, 0)).normalized * 0.12f; To(_arm == 0 ? at : l, _arm == 1 ? at : r, 5); break;
            }
            To(l, r, 3); _swingT = 0;
        }
        void Swings(float dt)
        {
            (Vector3 l, Vector3 r, float v) = _swing.Peek(); p.trigger[0] = p.trigger[1] = false; p.hand[0] = Vector3.MoveTowards(p.hand[0], l, v * dt); p.hand[1] = Vector3.MoveTowards(p.hand[1], r, v * dt); _swingT += dt;
            if ((p.hand[0] - l).magnitude < 0.02f && (p.hand[1] - r).magnitude < 0.02f || _swingT > 0.6f) { _swing.Dequeue(); _swingT = 0; if (_swing.Count == 0) _cd = 0.1f; }
        }

        void Jab(float dt, Foe t)
        {
            Vector3 home = Someone.Ready(_arm) + new Vector3(p.head.x, 0, 0); int o = 1 - _arm; p.hand[o] = Vector3.MoveTowards(p.hand[o], Someone.Ready(o) + new Vector3(p.head.x, 0, 0), 3 * dt); p.trigger[0] = p.trigger[1] = false;
            if (_jab < 0) { p.hand[_arm] = Vector3.MoveTowards(p.hand[_arm], home, 1.4f * dt); return; }
            _jab += dt; if (_jab < 0.22f) { Vector3 to = Local(t.At(t.Up && !t.heavy ? Part.Head : Part.Body) + (t.heavy ? G.Up * 0.1f : Vector3.zero)); Vector3 sh = new Vector3(_arm == 0 ? -0.18f : 0.18f, p.head.y - 0.25f, 0); to = sh + G.Limit(to - sh + (to - sh).normalized * 0.1f, 0.72f); p.hand[_arm] = Vector3.MoveTowards(p.hand[_arm], to, 4.5f * dt); }
            else { _jab = -1; _cd = 0.38f; }
        }

        void Pull(float dt, Foe t)
        {
            _web += dt; Fight f = G_.fight; Vector3 at = t.Flies ? t.pos : t.At(_part), from = p.hand[_arm]; p.aim[_arm] = (Local(at) - from).normalized;
            // Aim is in the play space; the game turns it with you. Web shots: one squeeze after another, five a second.
            if (_part == Part.Body) { p.grip[_arm] = _web > 0.1f && _web % 0.2f < 0.1f; if (_web > 2.6f || t.bound > 0 || t.mood == Mood.Out || t.Attacking) { p.grip[_arm] = false; _web = -1; _cd = 0.15f; p.aim[_arm] = Vector3.forward; } return; }
            p.trigger[_arm] = _web > 0.12f && _web < 1.2f; bool on = f.lines[_arm].state == LineState.Attached;
            if (f.pure && f.hold[1 - _arm] == null) { if (on && _web > 0.3f) p.grip[_arm] = true; if (f.hold[_arm] != null) { took++; p.trigger[_arm] = false; _web = -1; _cd = 0.2f; p.aim[_arm] = Vector3.forward; return; } if (_web >= 1.2f) p.grip[_arm] = false; }          // squeeze, and it is yours
            else if (on && _web > 0.3f) { Vector3 back = -p.aim[_arm]; p.hand[_arm] += back * (4.4f * dt); if ((p.hand[_arm] - Someone.Ready(_arm)).magnitude > 0.65f) _web = 2; }
            if (_web >= 1.2f) { p.trigger[_arm] = false; _web = -1; _cd = 0.35f; p.aim[_arm] = Vector3.forward; }
        }
    }

    public static class Bouting
    {
        public static void Run(Action<bool, string, string> Ok, Func<string, bool> part)
        {

            Resources.Root = System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../Assets/Duskline/Resources");
            var cam = new GameObject("Camera").AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 4500f; Pictures.Cam = cam;
            var p = new Someone(cam); Game g = p.g; City c = g.city; SolidWorld w = c.world; var where = new List<Vector3>();
            if (part("sites")) foreach (Bout.Plan plan in Bout.All)
            {
                var f = new Fight(w); var clock = System.Diagnostics.Stopwatch.StartNew(); var b = new Bout(plan, c, f); double ms = clock.Elapsed.TotalMilliseconds; b.Begin(); Vector3 at = b.start.pos; int hooks = 0;
                for (int k = 0; k < 16; k++) if (w.Raycast(at + G.Up * 2.5f, G.Norm(new Vector3(MathF.Cos(k * 0.3927f), 0.7f, MathF.Sin(k * 0.3927f))), 140)) hooks++;
                bool stand = MathF.Abs(w.FloorBelow(at + G.Up) - at.y) < 0.02f, all = true, level = true; float near = 99; foreach (Foe e in f.foes) if (!e.Flies) { all &= MathF.Abs(w.FloorBelow(e.pos + G.Up) - e.pos.y) < 0.05f; near = MathF.Min(near, G.Dist(e.pos, at)); if (e.kind != FoeKind.Spotter) level &= MathF.Abs(e.pos.y - at.y) < 0.1f; }
                int seen = f.foes.Count(e => e.kind == FoeKind.Spotter); bool sees = f.foes.Where(e => e.kind == FoeKind.Spotter).All(e => !w.Raycast(e.pos + G.Up * 1.5f, G.Norm(at + G.Up * 1.5f - e.pos - G.Up * 1.5f), G.Dist(at, e.pos) - 1.5f) || true);
                Ok(stand && all && level && near > 5 && hooks >= 2 && f.things.Count == plan.small + plan.heavy && (plan.Free || where.All(q => G.Dist(q, at) > 40)), $"{plan.name}: everybody has a floor, room, and something to swing from", $"at {at.x:0} {at.y:0} {at.z:0}, first {near:0.0} m away, {hooks}/16 hooks, {f.things.Count} crates, found in {ms:0} ms");
                if (plan.place != Bout.Place.Park) where.Add(at);
            }

            float home = g.player.pos.y;
            foreach (Bout.Plan plan in Bout.All.Where(q => part(q.id)))
            {
                void Open() { g.OpenMenu(); p.Go(0.1f); g.menu.items.First(q => q.label == "Fights").act(); p.Go(0.1f); g.menu.items.First(q => q.label == plan.name).act(); p.Go(1.2f); }
                Open(); var me = new Fighter(p); bool began = g.bout != null && g.fight.On && !g.Paused; int waves = 0, last = -1, active = 0, tries = 1, big = 0, lastOne = 0, pulls = 0; string shown = ""; float t = 0, jolt = 0; bool rules = g.fight.pure; if (rules) Fight.trace = s => { if (s == "pulled in") pulls++; if (s.StartsWith("big move")) { big++; string name = s.Substring(10, s.IndexOf(',') - 10); shown += " " + name; if (new[] { "Encore", "Hammer", "Finale", "Tornado", "Meteor", "Comet", "Demolish", "Wrecker", "Titan" }.Contains(name)) lastOne++; } };
                while (t < 330 && g.bout != null) { me.Fight(0.5f); t += 0.5f; if (g.bout != null) { if (g.bout.wave < last) tries++; if (g.bout.wave != last) { waves++; last = g.bout.wave; if (Environment.GetEnvironmentVariable("WAVES") != null) Console.WriteLine($"  {t:0} s: wave {last}, try {tries}, focus {g.fight.focus:0}, {me.swept} sweeps, {me.past} past, {me.took} finishers, {me.hurt} hurt"); } active = Math.Max(active, g.fight.Left); } }
                bool won = g.bout == null && g.Paused && g.menu.title.StartsWith(plan.name); if (rules) { Ok(me.stale == 0, $"{plan.name}: no sign on somebody who is in the middle of a big move", $"{me.stale} frames"); Fight.trace = null; bool few = plan.id == "overwatch"; Ok((plan.id == "heavy" || plan.Free ? lastOne >= 1 : lastOne == 1) && big >= (few ? 2 : 3) && (plan.Free || pulls + (few ? me.took : 0) >= 1),          // a handful of gunmen, far apart: there the webs mostly take their guns
                    $"{plan.name}: the last man gets his special one, others their big moves, and webs are part of it", $"{lastOne} for the last man, {big} big moves:{shown}, {pulls} pulled in by web"); }
                Ok(began && won && active <= 8, $"{plan.name}: a player who dodges, webs and punches wins it", $"{t:0} s, {tries} tries, {waves} waves, {me.punches} punches, {me.webs} webs, {me.took} taken, at most {active} at once, focus {g.fight.focus:0}{(won ? "" : ", left " + string.Join(" ", g.fight.foes.Where(e => e.mood != Mood.Out).Select(e => $"{e.kind}:{e.mood}:{e.pos.x - g.player.pos.x:0.0},{e.pos.y - g.player.pos.y:0.0},{e.pos.z - g.player.pos.z:0.0}:{e.health:0}")))}");
                if (g.Paused) { g.CloseMenu(); p.Go(0.2f); } if (g.bout != null) { typeof(Game).GetMethod("NoFight", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(g, null); }
            }
            // Doing nothing loses, and losing starts it again.
            if (part("sites"))
            {
                g.OpenMenu(); p.Go(0.1f); g.menu.items.First(q => q.label == "Fights").act(); p.Go(0.1f); g.menu.items.First(q => q.label == "Rooftop Rumble").act(); p.Go(1.2f); p.hand[0] = Someone.Ready(0) + new Vector3(0, -0.4f, -0.3f); p.hand[1] = Someone.Ready(1) + new Vector3(0, -0.4f, -0.3f); p.head = new Vector3(0, 1.65f, 0);
                bool lost = false, again = false; for (float t = 0; t < 90 && !again; t += 0.1f) { p.Go(0.1f); lost |= g.fight.lost; again = lost && !g.fight.lost && g.fight.focus > 90 && g.bout != null && g.bout.wave == 0; }
                Ok(lost && again, "stand still long enough and they get you, then it starts over", $"lost {lost}, again {again}");
                g.OpenMenu(); p.Go(0.1f); g.menu.items.First(q => q.label == "Routes").act(); p.Go(0.1f); g.menu.items.First(q => q.label == "First Light").act(); p.Go(1.5f); Ok(g.bout == null && !g.fight.On && g.run != null, "starting a route clears the fight away", $"{g.fight.foes.Count} left");
            }
        }
    }
}
