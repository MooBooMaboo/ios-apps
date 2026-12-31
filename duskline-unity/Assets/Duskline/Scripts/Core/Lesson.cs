using System;
using UnityEngine;
using Stage = Duskline.City.Stage;

namespace Duskline
{
    /// What the tutorial teaches. Which order you learn it in is up to Lesson.Path.
    public enum Skill
    {
        Walk, Jump, Climb, Release, Other, Kickoff, Climbing, Zip, Flip, Dive, Roll, Sling, Trick, Run, Tie, Perch, Reel, Glide, Haul, Flow,          // getting about
        Lock, Follow, Star, Call, Rise, Dodge, Side, Wrap, Arms, Kick, Throw, Slow, Back, Pass,                                                         // fighting
        Big, Gang,                                                                                                                                     // for real, with what you have learned
        Hands, Round, Bent, Next
    }

    /// The tutorial, which is mission one: over the roofs of the docks to the warehouse where they cut the light. Fifteen short steps, one thing at a time, and at the end you use all of it.
    /// You cannot lose it or get stuck in it: falling puts you back on the last roof, and whoever you practise on is replaced when they are gone. You can start at any part. The parts after it are extra.
    public class Lesson
    {
        public class Step
        {
            public Skill skill; public string name, why, vr, desk, then, hint;          // why: what you hear on the radio. vr, desk: what to do. then: what to do once you are at it. hint: when it takes you long
            public int to, from, times; public string who, part, tune;                        // to: the roof you have to get to, or -1. from: you are taken to this one first. who: who you need for it, as in Bout. tune: the signs he shows, as in Fight. part: a new part starts here
            public bool free;                                                           // getting there is all it asks
        }

        static Step S(Skill skill, string name, string why, string vr, string desk = null, string then = null, string hint = null, Stage to = Stage.Start, string who = null, int times = 1, string part = null, Stage from = Stage.Start, bool free = false, string tune = null) =>
            new Step { skill = skill, name = name, why = why, vr = vr, desk = desk ?? vr, then = then, hint = hint, to = to == Stage.Start ? -1 : (int)to, from = from == Stage.Start ? -1 : (int)from, who = who, times = times, part = part, free = free, tune = tune };

        public static readonly Step[] Path = {
            S(Skill.Walk, "Walk", "The Night Crew cut the lighthouse, and a ferry is coming in blind. Move!", "Walk to the light: [move], and [turn] to look round", to: Stage.Landing, free: true, part: "Get moving"),
            S(Skill.Jump, "Jump", "Mind the alley.", "Run up and press [jump]", hint: "Run first, and [jump] at the edge", to: Stage.Step),
            S(Skill.Climb, "Climb", "The next roof is higher. Good, so are you.", "Hold [reel] on the wall and pull yourself up", "Run, and [jump] a few steps before the wall: over you go", hint: "One hand holds on, the other one reaches higher", to: Stage.Ledge, free: true),
            S(Skill.Release, "Swing", "Too far to jump from here. So we do not jump. We swing.", "Hold [web] on the crane ahead, jump off, let go on the way up", then: "Let go of [web] on the way up", hint: "The big yellow crane. Hold [web] the whole way down, let go when you swing up again", to: Stage.Quay),

            S(Skill.Lock, "Run up and hit", "One of them, right there. You do not have to walk all the way.", "Look at him and swing your [punch], hard: you fly right at him", "Look at him from a few steps away and press [punch]", hint: "From a few steps away, and straight at him. Your fist takes you there", who: "R", times: 2, part: "Fists and webs", tune: "JH"),
            S(Skill.Follow, "Follow the signs", "He shows you where the next one goes. Go along with it, and he cannot stop you.", "Yellow ring: [punch] straight in. Two: both fists. Arrow: swing round that way", "One ring or two: [punch]. Arrow to the side: [hook]", hint: "Wait for the sign, then swing. The harder you hit, the more it hurts him", who: "R", times: 6, tune: "HJBJ"),
            S(Skill.Star, "The star", "Nearly done, and he shows a star. That one is all yours.", "Star on him: one [punch]. Is he wrapped up? Then punch his face, fast!", hint: "Hit the star, any way you like. If your web wraps him up, both fists, as fast as you can", who: "R", times: 2, tune: "JH"),
            S(Skill.Call, "Web sign", "Your webs belong to it too.", "White web on him: one [web], right at him. Then go on punching", "White web on him: look at him and press [web]", hint: "Point at him and tap [web] once. Then the next sign shows", who: "R", times: 2, tune: "TJH"),
            S(Skill.Rise, "Up with him", "Up there you have him to yourself. But only when you feel like it!", "Arrow up: swing your [punch] up, and press [up] right after it", "Arrow up: [upper], and press [up] right after it", then: "Follow the signs up here, until the star", hint: "Green arrows over his head: press [up] now, and you go up with him", who: "R", tune: "HU"),

            S(Skill.Dodge, "Red means move", "A fist cannot stop a stick. So be somewhere else.", "Red on him: lean away from his stick, or [duck]", "Red on him: [duck]", hint: "Wait until the stick comes, then move your head out of its way", who: "B", times: 2, part: "They hit back", from: Stage.Far, tune: "JH"),
            S(Skill.Side, "Blue means punch", "Watch your sides! They love to sneak up on you.", "Blue at the edge of your eye: [punch] straight out that way", "Blue at the edge of your eye: press [punch]", hint: "Keep looking ahead. Blue on your left or right? Your arm out, that way", who: "R", times: 2, tune: "JH"),
            S(Skill.Wrap, "Web shots", "Three of them, and he cannot move a finger.", "Point at him and squeeze [reel] twice, quick. Then keep squeezing", "Look at him and press [reel] twice, quick. Then keep tapping", hint: "Hold your hand still. The first squeeze does nothing, from the second on you shoot", who: "R", tune: "JH"),
            S(Skill.Arms, "Take his stick", "He will not need that any more.", "[web] on his stick, then [grab]: it is yours. Swing, and let go to throw it", "[web] on his stick, then [reel]: it is yours. Let go to throw it", hint: "Point at the stick in his hand, hold [web], and squeeze [grab] with the same hand", who: "B", tune: "JH"),

            S(Skill.Big, "The big one", "Oh no. That is their boss. He has a helmet, you have your webs.", "Follow the signs on his belly. His arm comes round: [duck]. Fists up: [jump]", hint: "Stay close and hit low, until he shows the star. Fists up means he hits the floor: [jump]", who: "L", part: "The real thing", from: Stage.Main),
            S(Skill.Gang, "For real", "Three more, and the light is ours. Show them what you have learned!", "Signs, stars and webs: put all three of them down", hint: "Red: move. Blue: punch that way. Star: finish him", who: "RBR"),

            // Up to here is the tutorial. The rest is there for whoever wants more.
            S(Skill.Kick, "Kick", "Another one in your way. Do not even slow down.", "Jump or swing into him, feet first: [jump]", hint: "Run at him, and [jump] when he is two steps away", who: "R", part: "More fighting", from: Stage.Quay),
            S(Skill.Throw, "Throw", "He looks light. Is he light?", "Hold [grab] on him, pull him over, let go in the swing", "Up close, hold [grab], look where to, let go", hint: "Close your hand on his arm, keep it still a moment, then swing him round and let go", who: "R"),
            S(Skill.Slow, "Slow motion", "Too fast for you? Then take your time. No, really.", "Press [slow]", hint: "The bar at the bottom pays for it. Hits and flips fill it", who: "R"),

            S(Skill.Back, "Miss me, hit you", "He swings, he misses, and he stands there like a fool. Say thank you.", "Red on him: lean away. A yellow ring on him? [punch] him, now!", "Red on him: [duck]. A yellow ring on him? [punch] him, now!", hint: "Let his stick go past your head first. Your punch hits harder then, and it heals you", who: "B", times: 2, tune: "JH"),
            S(Skill.Pass, "From one to the next", "Three of them? Then never stop. The signs know who is next.", "The sign jumps to somebody else: turn to him and swing. You fly there", "The sign jumps to somebody else: look at him and [punch]. You fly there", hint: "Yellow arrows at the edge of your eye? Turn that way, he is waiting for you", who: "RRR", times: 4, tune: "J+J"),

            S(Skill.Other, "Swing on", "Three cranes in a row. One hand after the other.", "[web] with one hand, let go, [web] with the other", "Left [web], let go, right [web], let go", "Let go, then the other hand", "Always web the next crane. Throw your arm forward as you let go: faster", Stage.Far, part: "More swinging", from: Stage.Quay),
            S(Skill.Kickoff, "Jump off a wall", "That silo is the way up. Try how it feels first.", "Run at the wall and [jump]. On the wall, [jump] again: off you go", hint: "The first [jump] puts you on the wall, the second one throws you off it"),
            S(Skill.Climbing, "Run up a wall", "Now all the way. A wall is only a floor that stands up.", "Run at the wall and [jump]. Keep [move] forward", then: "Keep [move] forward, off the top!", hint: "Hold [move] straight at the wall when you [jump]", to: Stage.High),
            S(Skill.Zip, "Zip", "Faster? One hard pull, and off you go.", "Web the crane ahead, then [zip], hard", "Web the crane ahead, then tap [zip]", "Now pull: [zip]", "Hold [web] on the far crane, jump, and pull that arm back fast", Stage.Bridge),

            S(Skill.Flip, "Flip", "Show-off time. Every flip fills your focus, and you will need it.", "Jump off and press [flip] on the way down", then: "Hold [flip] for another one. Let go to land", hint: "[flip] works in the air, when you are not on a web", to: Stage.Shelf, part: "Tricks"),
            S(Skill.Dive, "Dive", "Once more, and quick this time. Down before anybody looks up.", "Jump off, [dive]: you drop like a stone", "Jump off and hold [dive]: you drop like a stone", hint: "Both arms close along your sides, hands down", to: Stage.Shelf, from: Stage.Bridge),
            S(Skill.Roll, "Landing roll", "Roll, and what you fell with is what you run with.", "Jump down, and tap [jump] just before you land", then: "Tap [jump] just before you land", hint: "Wait for it: when your feet are nearly there", to: Stage.Flats),
            S(Skill.Sling, "Slingshot", "No run-up? Make your own.", "[web] both chimneys, walk well back, let go of both", "Left [web] on one chimney, right on the other, walk back, let go", hint: "One web on each chimney. The further back, the harder it throws you"),
            S(Skill.Trick, "Keep flipping", "And round, and round. As long as you hold it.", "In the air: hold [flip], and keep holding", then: "Keep holding [flip]", hint: "The slingshot gives you all the height you need for it", to: Stage.Pier),

            S(Skill.Run, "Wall run", "A gap, and a wall beside it. You stay on for as long as you hold on.", "[jump] beside the wall and keep holding [move] along it. [run] to go faster", "[jump] beside the wall and keep holding [move] along it", "Keep holding [move] along the wall", "The wall on the right. Run along it, and [jump] at the edge of the roof", Stage.Wharf, part: "Up high"),
            S(Skill.Tie, "Leave a web", "Make your own bridge. Or hang from one by one hand, and slide down it.", "Web the post across, then [leave]: it stays", "Web the post across, then press [leave]: it stays", hint: "The dark post on the next roof. Hold [web], then [leave]"),
            S(Skill.Perch, "Perch", "Now walk over on it. Do not look down. Or do.", "Jump onto your web and [crouch]. Then [move] along it", "Jump onto your web holding [crouch]. Then [move] along it", "Stay low, and [move] along it", "Come down on it with your knees bent", Stage.Post),
            S(Skill.Reel, "Reel in", "The best view of the docks is up there.", "Web the crane up there and hold [reel]", then: "Up! Then let go, over the edge", hint: "Hold [web] on the crane, then hold [reel] with the same hand", to: Stage.Lookout),
            S(Skill.Glide, "Glide", "There. Pier 9. Land on the roof, quiet as a bat.", "Jump off, [glide], and sail down", "Jump off and hold [glide]", "Hold it: [glide]", "Both arms straight out to the sides, like wings", Stage.Roof),
            S(Skill.Haul, "Up the lighthouse", "And now all the way up the lighthouse. Out the back!", "Run up the lighthouse. Web the wall ahead and [pull]", "Run up the lighthouse. Web the wall ahead and tap [zip]", "[web] the wall ahead, and [pull]", "Out of the back door. [jump] at the tower with [move] forward", Stage.Beacon, from: Stage.Main),
            S(Skill.Flow, "Free flow", "The best view there is. Now come down in style.", "Jump off to the pier, [flow], and turn yourself with [spin]", "Jump off to the pier, then press [flow]", "[flow], then [spin] turns you any way you like", "[flow] in the air, and turn yourself with [spin]", Stage.Dock),

            S(Skill.Hands, "Look at his hands", "No signs on this one. Watch his hands: where they are not, that is where you hit him.", "Hands down? [punch] his face. Hands up at his face? [punch] his belly", hint: "Aim with your real fist. First high, then low, then high again", who: "R", times: 4, part: "The new fight", from: Stage.Far),
            S(Skill.Round, "From the side", "One arm out of the way, and that whole side of him is yours.", "The side of his head is open? [hook], right at it", hint: "Open on your right? Swing your right arm round. On your left? The left one", who: "R", times: 4),
            S(Skill.Bent, "Low and wide", "Bent over, or arms wide open. He is asking for it.", "Bent over? [upper] at his chin. Arms wide open? Both fists, at his chest", hint: "Bent over: from below. Arms wide: push both fists straight in, together", who: "R", times: 4),
            S(Skill.Next, "The next one is coming", "Nearly done with him? Look round. The next one is on his way already.", "His knees give way? One hard [punch]. Then turn to the next man and swing", hint: "He waits beside you with his hands up. Swing at him, and you fly there", who: "RRR", times: 3),
        };

        // --- the parts --------------------------------------------------------------------------------------------------

        public static readonly int[] Parts = Starts();
        static int[] Starts() { var all = new System.Collections.Generic.List<int>(); for (int k = 0; k < Path.Length; k++) if (Path[k].part != null) all.Add(k); return all.ToArray(); }
        public static int Find(Skill s) => Array.FindIndex(Path, q => q.skill == s);
        /// So long you get to read a new card before anybody swings at you.
        const float READ = 5f, NEARLY = 44f;
        /// So many steps are the tutorial, in so many parts. What comes after them is extra.
        public static readonly int MAIN = Find(Skill.Gang) + 1, PARTS = PartOf(MAIN - 1) + 1, NEW = Find(Skill.Hands);

        /// Which part this step is in, where that ends, and what you learn in it.
        public static int PartOf(int step) { int k = Parts.Length - 1; while (k > 0 && Parts[k] > step) k--; return k; }
        public static int End(int part) => part + 1 < Parts.Length ? Parts[part + 1] : Path.Length;
        public static string[] Moves(int part) { var names = new string[End(part) - Parts[part]]; for (int k = 0; k < names.Length; k++) names[k] = Path[Parts[part] + k].name; return names; }

        // --- where you are in it ----------------------------------------------------------------------------------------

        readonly City.Deck[] _decks; readonly SolidWorld _world; readonly int _end; float _gone, _low, _seen, _on; int _from, _side = 1, _ground = -1; bool _sent, _met;
        public int at, done, misses; public float since, time; public bool used, news, moved, busy, plain;      // since: seconds in this step; used: you made the move, now get there; misses: you got there without it; moved: you have to be taken to the start of it; busy: you are at it; plain: you have this switched off, just get there
        public readonly int first; public int left, spared;              // first: where you came in. left: how many are still up. spared: how many you were let through without making the move
        public readonly Run trail;                                       // the lights that show where to go

        /// at: the step to carry on from.
        public Lesson(City city, int from = 0)
        {
            _decks = city.rig; _world = city.world; var gates = new Vector3[_decks.Length]; for (int k = 0; k < gates.Length; k++) gates[k] = _decks[k].start.pos + G.Up * 7f;
            trail = new Run(new Route { id = "rig", name = "The docks", note = "", gates = gates });
            first = Mathf.Clamp(from, 0, Path.Length - 1); _end = first < MAIN ? MAIN : first < NEW ? NEW : Path.Length; while (at < first) Next(); Point(); news = moved = false;
        }

        public City.Start start => _decks[_from].start;
        public City.Deck Deck => _decks[_from];
        public bool Over => at >= _end;
        public bool Real => Now == Skill.Gang || Now == Skill.Big;                           // this is what it is like out there
        public bool Fights => Here.who != null && !Over;
        public bool New => !Over && at >= NEW;
        static readonly Opening[] HighLow = { Opening.Face, Opening.Belly }, LeftRight = { Opening.SideRight, Opening.SideLeft }, LowWide = { Opening.Under, Opening.Wide };
        public Opening[] Drill => Now == Skill.Hands ? HighLow : Now == Skill.Round ? LeftRight : Now == Skill.Bent ? LowWide : null;
        public bool Meters => !Fights || Real || at >= MAIN || Now == Skill.Wrap;            // the bars are for when you need them
        public Skill Now => Over ? (Skill)999 : Path[at].skill;
        public Step Here => Path[Mathf.Min(at, _end - 1)];
        void Point() { trail.done = Over || Path[at].to < 0; if (!trail.done) trail.next = Path[at].to; }

        /// You made a move.
        public void Did(Skill s)
        {
            if (Over || used || s != Now) return;
            news = true; if (++done < Path[at].times) return;
            used = true; if (Path[at].to < 0) Next();
        }

        void Next() { if (Over) return; if (Path[at].to >= 0) _from = Path[at].to; at++; done = misses = 0; since = 0f; used = busy = plain = _sent = _met = false; news = true; if (!Over && Path[at].from >= 0) { _from = Path[at].from; moved = true; } if (Over && _end == MAIN) { _from = (int)Stage.Dock; moved = true; } Point(); }          // the end of it: on the pier, with the light on and the ferry coming in

        /// True when you have to be taken to where the next step starts.
        public bool Skip() { bool move = !Over && Path[at].to >= 0; Next(); return move || moved; }

        /// A hand on your back between the decks: towards the middle while you swing, and never over the far end. You still have to make the move yourself.
        public void Guide(float dt, Swinger p)
        {
            p.careful = !Over; if (Over || Path[at].to < 0 || p.grounded || p.Holding || p.perch != null || p.vaulting > 0f || p.wallRun != Vector3.zero) return;
            City.Deck d = _decks[Path[at].to]; Vector3 v = p.vel; float mid = (d.lo.x + d.hi.x) * 0.5f;
            if (p.lines[0].state == LineState.Attached || p.lines[1].state == LineState.Attached)
            {
                p.vel.x += Mathf.Clamp((mid - p.pos.x) * 1.5f - v.x * 2f, -SIDE, SIDE) * dt;
                if (p.pos.z < d.lo.z + 6f && v.z < 0f) p.vel.z += Mathf.Min(BRAKE, -v.z / dt) * dt;                    // past it, and still on the line
                return;
            }
            // Where you come down if nothing changes.
            float high = p.pos.y - d.hi.y, sink = p.glide > 0.5f ? T.GLIDE_SINK : 0f, t = sink > 0f ? high / sink : (v.y + Mathf.Sqrt(Mathf.Max(v.y * v.y + 2f * T.GRAVITY * high, 0f))) / T.GRAVITY; if (t < 0.05f) return;
            float x = p.pos.x + v.x * t, z = p.pos.z + v.z * t, half = (d.hi.x - d.lo.x) * 0.5f - 4f, end = d.lo.z + Mathf.Min(9f, (d.hi.z - d.lo.z) * 0.5f), edge = d.hi.z - 2f;
            bool aboard = Path[at].to == (int)Stage.Dock && x > d.hi.x + 2f;                             // off to the ferry: by all means
            if ((Now != Skill.Run || used) && !aboard) p.vel.x += Mathf.Clamp((mid + Mathf.Clamp(x - mid, -half, half) - x) / t * 4f, -SIDE, SIDE) * dt;          // the wall is off to the side: never away from it
            if (z < end) p.vel.z += Mathf.Min((end - z) / t * 4f, BRAKE) * dt; else if (z > edge && z - edge < 9f) p.vel.z -= Mathf.Min((z - edge) / t * 4f, 9f) * dt;
        }
        const float SIDE = 16f, BRAKE = 30f;

        /// In the water. Or down in the street for a while: any wall will take you up again, but not everybody knows that yet.
        public bool Fell(Swinger p) => !Over && (p.pos.y < City.SEA + 1.5f || _low > 7f);

        /// Back on the last roof.
        public void Again(Fight f) { f.Clear(); _gone = _low = 0f; moved = _sent = _met = false; }

        /// Every frame: have you got there, and can what this step asks for be done?
        public void Tick(float dt, Fight f, Swinger p, Vector3 look)
        {
            since += dt; if (Over) return; busy = !p.grounded && (p.airTime > 0.35f || p.climbs);
            time += dt; if (p.dive > 0.6f) Did(Skill.Dive); if (p.glide > 0.6f) Did(Skill.Glide);
            if (moved) return;
            int to = Path[at].to; bool there = false, past = false;
            if (to >= 0 && p.grounded && p.perch == null) { there = There(to, p.pos); foreach (City.Deck d in _decks) past |= !there && d.start.pos.z < _decks[to].start.pos.z - 8f && d.Holds(p.pos); }
            // Without the move it was about you go again (not at once: a roll is only one after you have landed). Twice: after that it is only a roof.
            _on = there || past ? _on + dt : 0f;
            if (_on > (used ? 0f : 0.35f)) { if (used || plain || Path[at].free || misses > 1) { if (!used && !plain && !Path[at].free) spared++; Next(); moved |= past; } else { misses++; since = 0f; moved = true; } if (Over || moved) return; }
            to = Path[at].to; _low = !p.grounded || p.pos.y > Mathf.Min(15f, Mathf.Min(start.pos.y, to < 0 ? start.pos.y : _decks[to].hi.y) - 5f) ? Mathf.Max(0f, _low - dt) : _low + dt;
            if (!Fights) { if (f.On) { foreach (Foe q in f.foes) Beaten(f, q); if (G.Dist(f.foes[0].pos, p.pos) > 40f) f.Clear(); } return; }
            if (_ground != _from) { _ground = _from; f.Clear(); }
            if (Real) Gang(dt, f, p.pos, look); else Crew(dt, f, p, look);
        }

        /// The hole in the roof counts as the roof, and the ferry as the pier.
        bool There(int to, Vector3 feet) => _decks[to].Holds(feet) || to == (int)Stage.Roof && _decks[(int)Stage.Main].Holds(feet) || to == (int)Stage.Dock && feet.z < _decks[to].hi.z;

        // --- who you do it on ---------------------------------------------------------------------------------------------

        /// Had enough: down he goes, and he stays there.
        static void Beaten(Fight f, Foe q) { if (q.mood == Mood.Out || q.beaten || q.act != null) return; if (q.Flies) { q.Turn(Mood.Out); return; } f.Floor(q); q.health = 0f; q.beaten = true; }

        Foe Send(Fight f, FoeKind kind, Vector3 at, Vector3 you) { Vector3 to = you - at; Foe q = f.Add(kind, at + (kind == FoeKind.Drone ? G.Up * 4f : Vector3.zero), Mathf.Atan2(-to.x, -to.z)); q.Turn(Mood.Fight); return q; }

        /// A real one: they all come, and they mean it. You cannot lose, but you do have to win.
        void Gang(float dt, Fight f, Vector3 you, Vector3 look)
        {
            f.sly = f.hurls = false; f.final = true; f.tune = null; f.focus = Mathf.Max(f.focus, Fight.FOCUS * 0.5f);
            if (!_sent)
            {
                _sent = true; string who = Path[at].who; foreach (Foe q in f.foes) Beaten(f, q); while (f.foes.Count > 2) f.foes.RemoveAt(0);
                for (int k = 0; k < who.Length; k++) { FoeKind kind = Bout.Kind(who[k]); Foe q = Send(f, kind, Spot(f, you, look, kind == FoeKind.Loader ? 8f : 6f), you); q.cool = (q.heavy ? READ : 1.2f) + k; if (q.heavy) q.health = 0.66f * q.can.health; }          // the big one: just before his helmet comes off
            }
            left = 0; foreach (Foe q in f.foes) { if (q.mood != Mood.Out && q.Middle.y < Mathf.Max(City.SEA, Deck.hi.y - 12f)) q.Turn(Mood.Out); if (q.mood != Mood.Out && !q.beaten) left++; }
            _gone = left > 0 ? 0f : _gone + dt; if (_gone > 1.2f) { _gone = 0f; Did(Now); }
        }

        /// Who you practise on. He shows the signs this step is about and no others, he is as good as new after every hit, and he only hits back when that is the lesson.
        void Crew(float dt, Fight f, Swinger p, Vector3 look)
        {
            Vector3 you = p.pos; FoeKind kind = Bout.Kind(Here.who[0]); float floor = Deck.hi.y; bool Fits(Foe q) => q.kind == kind && (q.gear || kind == FoeKind.Runner || Now == Skill.Arms);
            f.sly = f.hurls = f.final = false; f.tune = Here.tune; f.focus = Mathf.Max(f.focus, Fight.FOCUS); if (Now == Skill.Slow && !f.tempo.on) f.tempo.left = Tempo.FULL;
            if (since <= dt && Now is Skill.Side or Skill.Arms) foreach (Foe q in f.foes) Beaten(f, q);          // a new one, right beside you or with something in his hand
            Foe him = null;
            foreach (Foe q in f.foes)
            {
                if (q.mood == Mood.Out) continue;
                if (q.act == null && q != f.up && q.Middle.y < Mathf.Max(City.SEA, floor - 12f)) { q.Turn(Mood.Out); continue; }                                  // over the edge is out
                if (Fits(q) && q.Middle.y > floor - 2f) him = q; else if (!Fits(q)) Beaten(f, q);
            }
            foreach (Foe q in f.foes) if (q != him) q.cool = Mathf.Max(q.cool, 0.5f);          // one at a time
            if (Now == Skill.Rise) { if (f.up != null) _met = true; else if (_met && p.grounded && !f.foes.Exists(q => q.act != null)) { Did(Skill.Rise); return; } }          // up, and down again
            // The one beside you stands just out of sight. Seen him, or turned round to him: then there is another one on your other side.
            if (Now == Skill.Side && him != null) { _seen = him.mood == Mood.Fight && !f.Hidden(him) ? _seen + dt : 0f; if (!f.Hidden(him) && !him.Attacking) him.cool = Mathf.Max(him.cool, 0.9f); if (_seen > 1.2f) { f.foes.Remove(him); him = null; _gone = 1.2f; _seen = 0f; } }
            // His stick is gone, and you do not have it either: somebody else comes with one.
            if (Now == Skill.Arms && him != null && !him.gear) { _seen = f.hold[0] == null && f.hold[1] == null ? _seen + dt : 0f; if (_seen > 3f) { _seen = 0f; Beaten(f, him); } }
            int here = 0; foreach (Foe q in f.foes) if (q.mood != Mood.Out && Fits(q)) here++;
            if (him == null || here < Here.who.Length)
            {
                _gone += dt; if (_gone < (here == 0 ? 1.4f : 0.35f)) { if (him == null) return; }
                else
                {
                    _gone = 0f; if (f.foes.Count > 4) f.foes.RemoveAt(0);
                    him = Send(f, kind, Now == Skill.Side ? Beside(you, look) : Now is Skill.Pass or Skill.Next ? Corner(f, you, look, here) : Spot(f, you, look, Now == Skill.Follow || Now == Skill.Call || Now == Skill.Rise || New ? 4f : 6f), you); him.cool = 1f;
                }
            }
            foreach (Foe q in f.foes)
            {
                if (Here.who.Length == 1 ? q != him : q.mood == Mood.Out || !Fits(q)) continue; if (q == f.up || q.act != null) continue;
                if (!q.beaten) q.health = Now == Skill.Star ? Mathf.Min(q.health, 10f) : Now == Skill.Next ? Mathf.Min(q.health, NEARLY) : q.can.health;
                q.still = Now == Skill.Side ? G.Flat(q.pos - you) < 1.6f : !(Now is Skill.Kick or Skill.Throw or Skill.Dodge or Skill.Back or Skill.Pass or Skill.Next);
                q.cool = Now is Skill.Dodge or Skill.Side or Skill.Back && since > READ ? Mathf.Min(q.cool, 0.8f) : Mathf.Max(q.cool, 0.5f);          // read the card first
            }
        }

        /// Three of them in a ring, with room to fly from one to the next.
        Vector3 Corner(Fight f, Vector3 you, Vector3 look, int n)
        {
            City.Deck d = Deck; Vector3 lo = d.lo + new Vector3(5f, 0, 5f), hi = d.hi - new Vector3(5f, 0, 5f); look.y = 0f; look = G.Norm(look); if (n == 0) _mid = G.Clamp(you + look * 3.2f, lo, hi);
            for (int q = 0; q < 12; q++) { Vector3 p = _mid + new Basis(G.Up, (n * 4 + (q % 2 == 0 ? q / 2 : -(q + 1) / 2)) * G.Tau / 12f) * new Vector3(0, 0, 2.3f); p.y = d.hi.y; if (Clear(p) && G.Flat(p - you) > 1.2f && !f.foes.Exists(e => e.mood != Mood.Out && G.Flat(e.pos - p) < 2.2f)) return p; }
            return Spot(f, you, look, 4f);
        }
        Vector3 _mid;

        /// Just out of sight, first on one side and then on the other.
        Vector3 Beside(Vector3 you, Vector3 look)
        {
            City.Deck d = Deck; look.y = 0f; look = G.Norm(look); Vector3 at = you; for (int k = 0; k < 2; k++) { _side = -_side; at = you + new Basis(G.Up, _side * 1.9f) * look * 1.25f; if (at.x > d.lo.x + 1f && at.x < d.hi.x - 1f && at.z > d.lo.z + 1f && at.z < d.hi.z - 1f && Clear(at)) break; } at.y = d.hi.y; return at;
        }

        /// On this roof, this far off, in front of you if there is room.
        Vector3 Spot(Fight f, Vector3 you, Vector3 look, float far)
        {
            City.Deck d = Deck; Vector3 lo = d.lo + new Vector3(5f, 0, 3f), hi = d.hi - new Vector3(5f, 0, 3f), best = d.start.pos; float most = -1f;
            for (int q = 0; q < 8; q++)
            {
                Vector3 p = G.Clamp(you + new Basis(G.Up, (q % 2 == 0 ? 1 : -1) * ((q + 1) / 2) * 0.8f) * look * far, lo, hi); p.y = d.hi.y; if (!Clear(p)) continue;
                float room = Mathf.Min(G.Flat(p - you), far); foreach (Foe e in f.foes) room = Mathf.Min(room, G.Dist(e.pos, p) * 1.5f); foreach (Thing e in f.things) room = Mathf.Min(room, G.Flat(e.pos - p) * 2f);
                if (room > most + 0.5f) { most = room; best = p; }
            }
            return best;
        }

        /// Nothing in the way there: roofs have things on them.
        bool Clear(Vector3 p) { for (int k = 0; k < 5; k++) { Vector3 q = p + new Vector3(k == 1 ? 0.5f : k == 2 ? -0.5f : 0f, 0f, k == 3 ? 0.5f : k == 4 ? -0.5f : 0f); q.y = Deck.hi.y + 2f; if (Mathf.Abs(_world.FloorBelow(q) - Deck.hi.y) > 0.3f) return false; } return true; }
    }
}
