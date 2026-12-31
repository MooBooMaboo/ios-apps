using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    public enum BoutEvent { None, Wave, Won, Lost }

    /// One encounter: where it is, who comes, and whether you have won. Each asks for something else from you.
    public class Bout
    {
        public enum Place { Roof, Park, Roofs }

        public class Plan { public string id, name, note, tip, arms; public Place place; public int room, small, heavy; public string[] waves; public bool Free => id == "freeflow"; }

        // R runner, G gunner, C cutter, S shield, P spotter, D drone, L loader, B baton
        public static readonly Plan[] All = {
            new Plan { id = "rumble", name = "Rooftop Rumble", note = "Webs and fists", tip = "Swing the way the mark goes. Web sign: [web] at him. Star: finish him, any way you like", arms = "Blue at your side? Punch that way. Green arrows: [up] takes you up with him", place = Place.Roof, room = 90, small = 2, waves = new[] { "RR", "RBG", "RBSG" } },
            new Plan { id = "holdup", name = "Park Hold-Up", note = "Pistols among the trees", tip = "[web] on his gun, then [grab]: it is in your hand. Throw it! Red line on you? Move", place = Place.Park, room = 200, small = 3, waves = new[] { "GG", "GRR", "GGRR" } },
            new Plan { id = "riot", name = "Riot Line", note = "Shields, batons and blades", tip = "Shield: [web] on it, then [grab]. Red means move, and a blade most of all", place = Place.Roof, room = 90, small = 2, heavy = 1, waves = new[] { "SR", "SBC", "SBCG" } },
            new Plan { id = "overwatch", name = "Overwatch", note = "Rifles and drones", tip = "Red line on you: do not hang still. Get the shooters, and their drones drop too", place = Place.Roofs, room = 60, small = 1, waves = new[] { "PPDD", "PDDD" } },
            new Plan { id = "heavy", name = "Heavy Lift", note = "The big one, and friends", arms = "His fists hit the floor: [jump]. He has your web? Let go", tip = "The big one: follow the arrows, at his belly. His arm comes round: [duck]", place = Place.Roof, room = 110, small = 3, heavy = 2, waves = new[] { "L", "LRR", "LCRR" } },
            new Plan { id = "freeflow", name = "Freeflow Test", note = "New way to fight, a test", tip = "Hit him where his hands are not", place = Place.Roof, room = 90, small = 2, waves = new[] { "RRR" } },
        };

        // What goes on in the city. The more of them you have stopped, the further down this list they come from.
        static readonly (string name, string[] waves)[] Trades = {
            ("Mugging", new[] { "RR" }), ("Break-in", new[] { "RRB" }), ("Arms deal", new[] { "GGR" }), ("Gang on the roof", new[] { "RRRC" }), ("Robbery", new[] { "SRG" }), ("Ambush", new[] { "RR", "RCC" }),
            ("Armed robbery", new[] { "SGBR" }), ("Stolen goods", new[] { "RRC", "SGR" }), ("The big one", new[] { "L" }), ("Raid", new[] { "RBCC", "LR" }) };
        /// Where one of them is, for the map in the menu.
        public static Vector3 Where(City c, Plan p) => Find(c)[p].mid;
        static City _townOf; static List<City.Part> _tops; static Site _green; public readonly bool street; public Vector3 mid => _mid;

        Bout(Plan p, Site s, Fight fight) { plan = p; _fight = fight; street = true; _free = s.free; _mid = s.mid; Vector3 d = _mid - s.start; start = new City.Start { pos = s.start, yaw = Mathf.Atan2(-d.x, -d.z) }; }

        /// The roofs they pick from. Once, while the city loads.
        public static void Scout(City c)
        {
            if (_townOf != c) { _townOf = c; Find(c); _green = new Site(Park(c)); _tops = new List<City.Part>(); foreach (City.Part p in c.parts) if (p.rim > 0f && p.hi.x - p.lo.x > 16f && p.hi.z - p.lo.z > 16f && p.hi.y > 12f && p.hi.y < 95f) _tops.Add(p); }
        }

        /// Trouble somewhere around you: a roof or the park, not too close and not too far. Null when there is no such place.
        public static Bout Near(City c, Fight fight, Vector3 you, int seed, int hard)
        {
            var r = new City.Rng((uint)(seed * 7919 + 17)); Scout(c);
            (string name, string[] waves) t = Trades[Mathf.Clamp((int)(r.Next() * (3 + hard)), 0, Trades.Length - 1)]; Site s = null; string where = "roof";
            if (r.Next() < 0.25) { float d = G.Dist(_green.mid, you); if (d > 85f && d < 260f) { s = _green; where = "park"; } }
            int from = (int)(r.Next() * _tops.Count); bool looked = false;
            for (int k = 0; k < _tops.Count && s == null && !looked; k++)
            {
                City.Part p = _tops[(from + k * 7) % _tops.Count]; float d = G.Dist((p.lo + p.hi) * 0.5f, you); if (d < 85f || d > 230f) continue; looked = true;          // one roof a call: it is a millisecond or two
                List<Vector3> free = Ground(c, p); if (free.Count < 40) continue; var q = new Site(free); if (Hooks(c, q.mid + G.Up)) s = q;
            }
            return s == null ? null : new Bout(new Plan { id = "", name = t.name, note = where, tip = "", place = where == "park" ? Place.Park : Place.Roof, small = 1, waves = t.waves }, s, fight);
        }

        public readonly Plan plan; public City.Start start; public int wave = -1; public float time;
        readonly Fight _fight; readonly List<Vector3> _free; readonly List<(Vector3 at, float yaw)> _nests; readonly Vector3 _mid; float _rest; int _turn; bool _over;

        public Bout(Plan p, City city, Fight fight)
        {
            plan = p; _fight = fight; Site s = Find(city)[p]; _free = s.free; _nests = s.nests; _mid = s.mid;
            Vector3 d = _mid - s.start; start = new City.Start { pos = s.start, yaw = Mathf.Atan2(-d.x, -d.z) };
        }

        // --- places -------------------------------------------------------------------------------------------------------

        class Site
        {
            public readonly List<Vector3> free; public List<(Vector3 at, float yaw)> nests; public readonly Vector3 mid, start;
            public Site(List<Vector3> floor)
            {
                free = floor; foreach (Vector3 q in free) mid += q / free.Count;
                // You come in from the side: the corner of a roof, or a stone's throw in a park.
                float Edge(Vector3 q) { float d = G.Dist(q, mid); return d > 16f ? 32f - d : d; }
                start = free[0]; foreach (Vector3 q in free) if (Edge(q) > Edge(start)) start = q;
            }
        }

        static City _known; static Dictionary<Plan, Site> _sites;
        /// Every encounter gets a place of its own, always the same one.
        static Dictionary<Plan, Site> Find(City c)
        {
            if (_known == c) return _sites;
            var found = new Dictionary<Plan, Site>(); var roofs = new List<City.Part>(); Vector3 home = c.starts[0].pos;
            foreach (City.Part p in c.parts) if (p.rim > 0f && p.hi.x - p.lo.x > 18f && p.hi.z - p.lo.z > 18f && p.hi.y > 20f && p.hi.y < 90f) roofs.Add(p);
            float Far(City.Part p) => G.Flat((p.lo + p.hi) * 0.5f - home); roofs.Sort((a, b) => Far(a).CompareTo(Far(b)));
            foreach (Plan p in All)
            {
                if (p.Free) { found[p] = found[All[0]]; continue; }
                if (p.place == Place.Park) { found[p] = new Site(Park(c)); continue; }
                foreach (City.Part r in roofs)
                {
                    List<Vector3> free = Ground(c, r); if (free.Count < p.room) continue;
                    var s = new Site(free); bool taken = false; foreach (Site o in found.Values) taken |= G.Dist(o.start, s.start) < 60f;
                    if (taken || !Hooks(c, s.start) || !Hooks(c, s.mid) || p.place == Place.Roofs && (s.nests = Nests(c, roofs, r, free)) == null) continue;
                    found[p] = s; break;
                }
            }
            _known = c; return _sites = found;
        }

        /// Can you swing away from here?
        static bool Hooks(City c, Vector3 at)
        {
            int n = 0; for (int k = 0; k < 12; k++) if (c.world.Raycast(at + G.Up * 2.5f, G.Norm(new Vector3(Mathf.Cos(k * 0.5236f), 0.7f, Mathf.Sin(k * 0.5236f))), T.LINE_RANGE)) n++;
            return n >= 3;
        }

        /// Room to stand: level floor, and nothing within arm's reach.
        static bool Clear(SolidWorld w, Vector3 p, float r, List<int> ids)
        {
            if (Mathf.Abs(w.FloorBelow(p + G.Up * 0.9f) - p.y) > 0.05f) return false;
            w.Near(p + G.Up, r + 0.6f, ids);
            foreach (int id in ids) if (w.hi[id].y > p.y + 0.3f && w.lo[id].y < p.y + 2.2f) { Vector3 q = G.Clamp(p, w.lo[id], w.hi[id]); q.y = p.y; if (G.Dist(p, q) < r) return false; }
            return true;
        }

        static List<Vector3> Floor(SolidWorld w, Vector3 lo, Vector3 hi, float y, float r)
        {
            var free = new List<Vector3>(); var ids = new List<int>();
            for (float x = lo.x; x <= hi.x; x += 2f) for (float z = lo.z; z <= hi.z; z += 2f) { var p = new Vector3(x, y, z); if (Clear(w, p, r, ids)) free.Add(p); }
            // Only what hangs together: nobody starts on the wrong side of a wall.
            List<Vector3> best = new List<Vector3>(); var left = new HashSet<Vector3>(free); var hop = new[] { new Vector3(2, 0, 0), new Vector3(-2, 0, 0), new Vector3(0, 0, 2), new Vector3(0, 0, -2) };
            foreach (Vector3 p in free)
            {
                if (!left.Remove(p)) continue;
                var part = new List<Vector3> { p }; for (int k = 0; k < part.Count; k++) foreach (Vector3 h in hop) if (left.Contains(part[k] + h) && Clear(w, part[k] + h * 0.5f, r, ids)) { left.Remove(part[k] + h); part.Add(part[k] + h); }
                if (part.Count > best.Count) best = part;
            }
            return best;
        }

        static List<Vector3> Park(City c) => Floor(c.world, new Vector3(2f * City.PITCH_X + 18f, 0, City.PITCH_Z + 20f), new Vector3(3f * City.PITCH_X - 18f, 0, 2f * City.PITCH_Z - 20f), 0f, 0.8f);

        static List<Vector3> Ground(City c, City.Part p) => Floor(c.world, p.lo + new Vector3(2f, 0, 2f), p.hi - new Vector3(2f, 0, 2f), c.world.FloorBelow(new Vector3(p.lo.x + 1.2f, p.hi.y + 0.5f, p.lo.z + 1.2f)), 0.7f);

        /// Three other roofs that look down on this one: that is where the rifles are.
        static List<(Vector3, float)> Nests(City c, List<City.Part> roofs, City.Part here, List<Vector3> free)
        {
            var nests = new List<(Vector3, float)>(); Vector3 mid = (here.lo + here.hi) * 0.5f, eye = free[free.Count / 2] + G.Up * 1.5f;
            foreach (City.Part p in roofs)
            {
                Vector3 d = (p.lo + p.hi) * 0.5f - mid; if (G.Flat(d) < 35f || G.Flat(d) > 105f || nests.Exists(n => G.Dist(n.Item1, p.lo) < 50f)) continue;
                Vector3 at = Vector3.zero; float near = float.PositiveInfinity;
                foreach (Vector3 q in Ground(c, p)) { Vector3 to = eye - q - G.Up * 1.5f; float l = G.Len(to); if (l < near && !c.world.Raycast(q + G.Up * 1.5f, to / l, l - 1f)) { near = l; at = q; } }
                if (at != Vector3.zero) nests.Add((at, Mathf.Atan2(at.x - eye.x, at.z - eye.z)));
                if (nests.Count == 3) return nests;
            }
            return null;
        }

        // --- the fight -------------------------------------------------------------------------------------------------------

        /// From the top: you at your corner, the first of them opposite.
        public void Begin()
        {
            float left = _fight.tempo.left; _fight.Clear(); _fight.free = plan.Free; _fight.tempo.left = street ? left : 50f; wave = -1; time = _rest = 0f; _turn = 0; _over = false;
            for (int k = 0; k < plan.small + plan.heavy; k++)
            {
                bool heavy = k >= plan.small; float r = heavy ? 0.6f : 0.34f; Vector3 at = Pick(6f, start.pos, 0.35f); _fight.Put(at + G.Up * r, r, heavy, heavy ? 1 : 0);
            }
            Next(start.pos);
        }

        /// A free spot this far from you and not on top of somebody else.
        Vector3 Pick(float least, Vector3 you, float phase)
        {
            for (int k = 0; k < _free.Count; k++)
            {
                Vector3 p = _free[(int)((_turn++ * 0.618034f + phase) % 1f * _free.Count)]; float d = G.Dist(p, you); if (d < least || d > 24f) continue;
                bool taken = false; foreach (Foe f in _fight.foes) taken |= G.Dist(f.pos, p) < 1.8f; foreach (Thing t in _fight.things) taken |= G.Flat(t.pos - p) < t.radius + 1.2f;
                if (!taken) return p;
            }
            return least > 3f ? Pick(least - 2f, you, phase) : _free[_turn++ % _free.Count];
        }

        public static FoeKind Kind(char k) => k == 'G' ? FoeKind.Gunner : k == 'C' ? FoeKind.Cutter : k == 'S' ? FoeKind.Shield : k == 'P' ? FoeKind.Spotter : k == 'D' ? FoeKind.Drone : k == 'L' ? FoeKind.Loader : k == 'B' ? FoeKind.Baton : FoeKind.Runner;

        void Next(Vector3 you)
        {
            wave++; _fight.final = wave + 1 >= plan.waves.Length; _rest = 0f; int nest = wave; if (G.Dist(you, _mid) > 30f) you = start.pos;       // down in the street: they wait where it began
            foreach (char k in Who(wave))
            {
                FoeKind kind = Kind(k);
                if (kind == FoeKind.Spotter) { for (int q = 0; q < _nests.Count && _fight.foes.Exists(f => f.mood != Mood.Out && G.Dist(f.pos, _nests[nest % _nests.Count].at) < 3f); q++) nest++; (Vector3 at, float yaw) n = _nests[nest++ % _nests.Count]; _fight.Add(kind, n.at, n.yaw); continue; }
                Vector3 p = Pick(kind == FoeKind.Gunner ? 9f : 7f, you, 0f);
                if (kind == FoeKind.Drone) p += G.Up * 6f;
                Vector3 d = you - p; Foe f = _fight.Add(kind, p, Mathf.Atan2(-d.x, -d.z)); if (!street || wave > 0) f.Turn(Mood.Fight); else f.yaw += _turn * 2.1f;          // out in the city they are busy with something else until they see you
            }
        }

        /// Who comes. One more than on easy with every wave but the first; on hard with that one too. And where the others only shoot from far away, two who come for you.
        string Who(int n) => plan.waves[n] + (_fight.level == 0 ? "" : plan.place == Place.Roofs ? "RB" : _fight.level == 2 || n > 0 ? "R" : "");

        /// The next ones do not wait for the last of these: you are never alone with one of them, and there is always somebody to go on with. Not on easy, and not while the big one is still up.
        bool Soon => _fight.level > 0 && wave + 1 < plan.waves.Length && _fight.Left == 1 && !_fight.foes.Exists(f => f.heavy && (f.mood != Mood.Out || f.act != null));

        public BoutEvent Update(float dt, Vector3 you)
        {
            if (_over) return BoutEvent.None;
            if (_fight.lost) { _over = true; return BoutEvent.Lost; }
            time += dt; bool soon = Soon; if (_fight.Left > 0 && !soon) { _rest = 0f; return BoutEvent.None; }
            _rest += dt; if (_rest < (soon ? 0.6f : 1.4f)) return BoutEvent.None;
            if (wave + 1 < plan.waves.Length) { _fight.foes.RemoveAll(f => f.mood == Mood.Out && f.act == null && G.Dist(f.pos, you) > 4f && _fight.foes.Count > 6); Next(you); return BoutEvent.Wave; }
            _over = true; return BoutEvent.Won;
        }
    }
}
