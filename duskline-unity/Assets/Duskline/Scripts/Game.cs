using System;
using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// One controller as the headset reports it, in Unity's tracking space.
    public struct Pad
    {
        public bool live, aims, a, b, menu, thumb, click;
        public Vector3 pos, aimPos; public Quaternion rot, aimRot;
        public float trigger, squeeze; public Vector2 stick;
    }

    /// Everything that comes in from outside. Main fills it from the headset, or from mouse and keyboard.
    public class Inputs
    {
        public bool headset, focus = true;
        public Vector3 headPos = new Vector3(0, 1.65f, 0); public Quaternion headRot = Quaternion.identity;
        public readonly Pad[] pads = new Pad[2];
        // Without a headset
        public Vector2 mouse, walk, spin;                     // moved this frame, degrees; WASD
        public bool left, right, slow, grab, reel, yank, space, menu, view, click, leave, dive, glide, crouch, punch, flow, sweep, clash; public int tool;
        public Vector3 rayFrom, rayDir = Vector3.forward;   // under the pointer, for the menu
    }

    /// Duskline itself: steps the swing physics and moves everything you see, hear and feel.
    /// Knows nothing about headsets or keyboards; Main feeds it.
    public partial class Game
    {
        static readonly string[] Vignettes = { "off", "low", "high" }, Flips = { "full", "level view", "off" }, Assists = { "raw", "aim only", "full" }, Turns = { "snap 30", "snap 45", "smooth" };
        static readonly string[] FlipNames = { "Front flip", "Back flip", "Side flip", "Side flip" };

        public readonly City city; public readonly Swinger player; public readonly Daylight light; public readonly Actor who; public readonly Sound sound;
        public readonly Menu menu; public readonly Hud hud; public readonly Card card; public readonly MiniMap map;
        public readonly Ctl[] ctl = { new Ctl(), new Ctl() };
        public readonly Controls input = new Controls();
        public readonly Inputs from;
        public Run run;
        public readonly Fight fight; public Bout bout; public Lesson lesson;
        public bool auto, outside, keep = true, wait;   // autopilot; seen from behind (PC); write to disk; stay dark until Greet
        public Action<int, float, float> buzz;          // hand, strength 0..1, milliseconds
        public Action quit;
        public Xform head = new Xform(Basis.Identity, new Vector3(0, 1.65f, 0));
        public float yaw, time;

        // Settings
        int _vignette = 1, _flips; int _assist = 2, _turning, _level = 1; bool _mapOn = true; string _day = "dusk";

        readonly Camera _cam; readonly Transform _root, _eye;
        readonly LineView[] _lines = new LineView[2], _ropes = new LineView[2]; readonly FightView _crew; readonly WebView _webs; readonly Fx _fx; Coach _coach; readonly Traffic _traffic; readonly Fittings _fittings; readonly HomeView _home;
        readonly List<(float, Action)> _later = new List<(float, Action)>();
        Bot _bot; string _note = ""; float _noteT;
        readonly Harbour _harbour; bool _lit;
        int _start, _frame, _lastHand = -1; int _reached; bool _tutored, _lobby;       // how far you got in the tutorial; it is over or you walked out of it; you are at the main menu
        float _fade = 1f, _narrow, _sunlit = 1f, _indoors, _hudT; Action _respawn;
        Vector3 _chest, _menuAt; bool _menuKey, _viewKey, _click, _turned, _tilted, _jumped, _hudNew = true, _placed;
        Basis _hudTurn = Basis.Identity, _mapTurn = Basis.Identity;
        float _lookYaw, _lookPitch, _lift, _stand = 1.65f; float _outYaw; readonly bool[] _touching = new bool[2];

        public Game(Transform root, Camera cam, Inputs inputs)
        {
            _root = root; _cam = cam; _eye = cam.transform; from = inputs;
            Load();
            Shader.SetGlobalFloat("_Rooms", 1f); Shader.SetGlobalFloat("_Sunlit", 1f); Shader.SetGlobalFloat("_Street", 0f); Shader.SetGlobalFloat("_Indoors", 0f);
            city = new City(); Bout.Scout(city); player = new Swinger(city.world); fight = new Fight(city.world);
            light = new Daylight(city); light.SetTime(_day, true);
            RenderSettings.skybox = Looks.Sky();
            CityMesh.Build(city, root);
            _home = new HomeView(city, root); _harbour = new Harbour(city, root);
            _traffic = new Traffic(city.world.movers, root); _fittings = new Fittings(city);
            who = new Actor(root); who.steady = _flips == 1;
            _eye.SetParent(who.frame, false);
            for (int i = 0; i < 2; i++) { _lines[i] = new LineView(i, root); _ropes[i] = new LineView(i, root) { size = 0.4f }; }
            _crew = new FightView(root);
            _webs = new WebView(root, city.world.webs);
            _fx = new Fx(root);
            hud = new Hud(root); card = new Card(root); map = new MiniMap(root, city, light); menu = new Menu(root, map.art);
            sound = new Sound(_eye, root) { music = _music };
            _link = new Link(city.world.webs, city.world.movers); if (_together) _link.Open();
            GoTo(0);
        }
        bool _music = true, _together;
        readonly Link _link; readonly List<Friend> _friends = new List<Friend>(); readonly Snap _mine = new Snap();

        // --- saved things ---------------------------------------------------------------------------------------------

        void Load()
        {
            _vignette = PlayerPrefs.GetInt("vignette", 1); _flips = PlayerPrefs.GetInt("flip", 0); _turning = Mathf.Clamp(PlayerPrefs.GetInt("turning", PlayerPrefs.GetInt("smooth", 0) * 2), 0, 2); _level = Mathf.Clamp(PlayerPrefs.GetInt("level", 1), 0, 2); _assist = Mathf.Clamp(PlayerPrefs.GetInt("help", PlayerPrefs.GetInt("assist", 1) * 2), 0, 2);
            _mapOn = PlayerPrefs.GetInt("map", 1) == 1; _music = PlayerPrefs.GetInt("music", 1) == 1; _together = Link.READY && PlayerPrefs.GetInt("together", 0) == 1; _tutored = PlayerPrefs.GetInt("tutored", 0) == 1; _stopped = PlayerPrefs.GetInt("crimes", 0); _reached = PlayerPrefs.GetInt("lessons", 0);
            _day = PlayerPrefs.GetString("time", "dusk"); if (Array.IndexOf(Daylight.Names, _day) < 0) _day = "dusk";
        }

        void Save()
        {
            if (auto || !keep) return;
            PlayerPrefs.SetInt("vignette", _vignette); PlayerPrefs.SetInt("flip", _flips); PlayerPrefs.SetInt("turning", _turning); PlayerPrefs.SetInt("help", _assist); PlayerPrefs.SetInt("level", _level);
            PlayerPrefs.SetInt("map", _mapOn ? 1 : 0); PlayerPrefs.SetInt("music", _music ? 1 : 0); PlayerPrefs.SetInt("together", _together ? 1 : 0); PlayerPrefs.SetInt("tutored", _tutored ? 1 : 0); PlayerPrefs.SetInt("lessons", _reached); PlayerPrefs.SetString("time", _day);
            PlayerPrefs.Save();
        }

        /// Raw flying keeps its own times.
        string Board(Route r) => (_assist == 2 ? "best " : _assist == 1 ? "best aim " : "best raw ") + r.id;
        float Best(Route r) => PlayerPrefs.GetFloat(Board(r), 0f);

        // --- small helpers --------------------------------------------------------------------------------------------

        public void Say(string s, float sec = 2.4f) { _note = s; _noteT = sec; }
        void After(float sec, Action what) => _later.Add((time + sec, what));
        /// i below 0: no hand of its own, so both.
        void Buzz(int i, float level, float ms) { if (i < 0) Buzz(level, ms); else if (from.focus) buzz?.Invoke(i, Mathf.Clamp01(level), ms); }
        void Buzz(float level, float ms) { Buzz(0, level, ms); Buzz(1, level, ms); }
        static float Pan(int hand) => hand == 0 ? -0.4f : 0.4f;

        // --- the tutorial ---------------------------------------------------------------------------------------------

        /// Out on the docks: from the start, from where you stopped, or from any part of it. The very first time comfort comes before anything else. Call it in the dark.
        void Learn(int from = 0)
        {
            Leave(false); NoFight(); run = null; _start = 0; _lastHand = -1; _harbour.Restart(); lesson = new Lesson(city, from);
            Again(); if (!_tutored && _reached == 0 && from == 0) Settings(true);
        }

        void Teach(Skill s) => lesson?.Did(s);

        void School(float dt)
        {
            lesson.Tick(dt, fight, player, input.look);
            if (_flips == 2 && (lesson.Now == Skill.Flip || lesson.Now == Skill.Trick) || _flips != 0 && lesson.Now == Skill.Flow) lesson.used = lesson.plain = true;
            if (lesson.news)
            {
                lesson.news = false; bool next = lesson.since < 0.1f; sound.Play(next ? "gate" + lesson.at % 5 : "open", 0.7f); Buzz(0.5f, 60); _fx.Show(lesson.trail);
                if (lesson.at > _reached && lesson.first <= _reached || lesson.Over && !_tutored) { _reached = Mathf.Max(_reached, lesson.first <= _reached ? lesson.at : 0); _tutored |= lesson.Over; Save(); }          // starting further on does not count for what you jumped over
            }
            if (lesson.Fell(player)) { sound.Play("whirl", 0.6f); Dark(Again); }
            if (lesson.moved) Dark(Again);
            if (!lesson.Over || lesson.since < (lesson.first < Lesson.MAIN ? 14f : 9f)) return;          // long enough to see the ferry in
            float t = lesson.time; string say = lesson.first < Lesson.MAIN ? "The light is on and the ferry is safe. Want more moves? They are in the main menu, under Tutorial." : lesson.first >= Lesson.NEW ? "Now for real: Fights, Freeflow Test." : "Now you know every move there is.";
            Dark(() => { NoFight(); GoTo(0); OpenMenu("Mission complete", say, t); });
        }

        /// The tutorial is over or you walked out of it: it does not come back by itself. Not for good: Play carries on with it.
        void Leave(bool good = true) { if (lesson == null) return; lesson = null; _fx.Show(null); if (good) { _tutored = true; Save(); } }

        /// Fade out, do it in the dark, fade in.
        void Dark(Action what) { if (_respawn == null) _respawn = what; }

        /// Stand at a start: 0 is home, the others are where routes begin.
        void GoTo(int k) { _start = k; Stand(city.starts[k]); }

        void Stand(City.Start s)
        {
            _lobby = false;
            if (from.headset) { float by = s.yaw - BodyView.Facing(head.b); Spin(by); yaw += by; }
            _lookYaw = s.yaw; _lookPitch = 0.02f; _outYaw = s.yaw;
            player.Teleport(new Vector3(s.pos.x - head.o.x, s.pos.y + 0.02f, s.pos.z - head.o.z));
            who.Reset(); who.body.yaw = s.yaw; _free = false;
            _chest = s.pos + G.Up * 1.2f; _hudNew = true;
        }

        void Spin(float by)
        {
            var r = new Basis(G.Up, by);
            head = new Xform(r * head.b, r * head.o);
            foreach (Ctl c in ctl) { c.grip = new Xform(r * c.grip.b, r * c.grip.o); c.from = r * c.from; c.aim = r * c.aim; c.vel = r * c.vel; }
        }

        void Again()
        {
            if (lesson != null) { lesson.Again(fight); Stand(lesson.start); _fx.Show(lesson.trail); return; }
            if (run != null) run = new Run(run.route);
            _fx.Show(run);
            if (bout != null && !bout.street) { bout.Begin(); Stand(bout.start); } else { if (bout != null) { Over(20f); fight.Clear(); } GoTo(_start); }
        }

        // --- fights ---------------------------------------------------------------------------------------------------

        void StartBout(Bout.Plan p)
        {
            CloseMenu();
            Dark(() => { Leave(); run = null; _start = -1; bout = new Bout(p, city, fight); Again(); if (p.id == "rumble" || PlayerPrefs.GetFloat(Board(p), 0f) <= 0f) Say(p.tip, 7f); });
        }

        void NoFight() { Leave(); bout = crime = null; _left = false; _crimeT = 20f; _start = Mathf.Max(_start, 0); fight.Clear(); }
        static string Board(Bout.Plan p) => "fight " + p.id;

        void StartRoute(Route r)
        {
            CloseMenu();
            Dark(() => { NoFight(); run = new Run(r); GoTo(r.start); _fx.Show(run); Say(r.name + ": [jump] when you are ready", 4f); });
        }

        void GoHome() { CloseMenu(); Dark(Home); }
        void Home() { NoFight(); run = null; _fx.Show(null); GoTo(0); }

        // --- friends --------------------------------------------------------------------------------------------------

        /// Leaving the game, or the headset comes off for good: tell the others.
        public void Close() { _link.Dispose(); }

        void Together(bool on)
        {
            _together = on; if (!on) _link.Dispose(); else if (!_link.On && !_link.Open()) { _together = false; Say("The network is not available"); }
        }

        void Friends(float dt, Vector3 eye)
        {
            if (_link.On) { Friend.Tell(_mine, player, who, head, ctl); _link.Tick(time, dt, _mine); }
            for (int k = _friends.Count - 1; k >= 0; k--) if (!_link.friends.Exists(f => f.id == _friends[k].id)) { _friends[k].Gone(); _friends.RemoveAt(k); if (!auto) Say("Your friend left"); }
            foreach (Link.Friend f in _link.friends)
            {
                Friend v = _friends.Find(q => q.id == f.id);
                if (v == null) { if (f.snaps.Count == 0) continue; _friends.Add(v = new Friend(f.id, _root, city.world)); sound.Play("gate2", 0.6f); Say("A friend is here. Look for the green mark"); }
                v.Update(dt, f, time, sound, eye);
            }
        }

        /// Next to a friend who stands somewhere, or above and behind one who is swinging.
        void GoToFriend()
        {
            CloseMenu(); if (_friends.Count == 0) return;
            Dark(() =>
            {
                if (_friends.Count == 0) return;
                Leave(); _lobby = false; Friend f = _friends[0]; Vector3 back = G.Flat(f.Vel) > 2f ? G.Norm(new Vector3(-f.Vel.x, 0, -f.Vel.z)) : Level(head.b) * -1f, at = f.Pos + back * 1.6f + G.Up * (f.Standing ? 0.1f : 2f);
                if (city.world.Contains(at + G.Up)) at = f.Pos + G.Up * 2f;
                player.Teleport(new Vector3(at.x - head.o.x, at.y, at.z - head.o.z)); if (!f.Standing) player.vel = f.Vel;
                who.Reset(); _hudNew = true;
            });
        }

        // --- menu -----------------------------------------------------------------------------------------------------

        public bool Paused => menu.sheet.Shown && _menuAt != Vector3.zero;

        /// A clean page with a big title. The same page again keeps the row you are on.
        void Page(string title)
        {
            if (!Paused || menu.title != title) { menu.hover = -1; menu.kept = 0; }
            menu.title = title; menu.foot = ""; menu.items.Clear();
        }
        Menu.Item Row(string label, Action act, string sub = "", string value = "") { var b = new Menu.Item { label = label, sub = sub, value = value, act = act }; menu.items.Add(b); return b; }
        void Back() => Row("Back", () => OpenMenu(), "Back to the menu.").back = true;

        /// The main menu is a place: up on the roof, by the sign. Nothing you did is lost by going there. Call it in the dark.
        void Front() { Leave(false); NoFight(); run = null; _fx.Show(null); Stand(city.lobby); _lobby = true; OpenMenu(); }

        void Title()
        {
            int routes = 0, fights = 0; foreach (Route r in Routes.All) if (Done(r)) routes++; Bout.Plan[] five = Array.FindAll(Bout.All, p => !p.Free); foreach (Bout.Plan p in five) if (PlayerPrefs.GetFloat(Board(p), 0f) > 0f) fights++;
            bool on = !_tutored && _reached > 0; Page("Main menu");
            Menu.Item play = Row(on ? "Continue" : "Play", () => { CloseMenu(); Dark(() => { if (_tutored) Home(); else Learn(_reached); }); }); play.main = true;
            if (_tutored) { play.head = "The city"; play.sub = "Swing wherever you like, and stop the crimes that show up on your map."; play.you = city.starts[0].pos; play.spots = new Vector3[0]; play.facts.Add(("Crimes stopped", _stopped.ToString(), Sheet.Ink)); } else Tour(play);
            Bout.Plan test = Array.Find(Bout.All, p => p.Free); float best = PlayerPrefs.GetFloat(Board(test), 0f); Menu.Item b = Row("New fight", () => StartBout(test), "The new combat. " + test.tip + ".", best > 0f ? Sheet.Clock(best) : "new"); b.spots = new[] { Bout.Where(city, test) }; b.spot = 0; b.facts.Add(("Your best", Time(best), Sheet.Ink));
            b = Row("Tutorial", OpenTutorial, "", _reached >= Lesson.MAIN ? "done" : _reached > 0 ? _reached + " of " + Lesson.MAIN : "new"); Tour(b);
            b = Row("Fights", OpenFights, "", fights + " of " + five.Length); b.spots = Array.ConvertAll(five, p => Bout.Where(city, p)); foreach (Bout.Plan p in five) b.facts.Add((p.name, Time(PlayerPrefs.GetFloat(Board(p), 0f)), Sheet.Ink));
            b = Row("Routes", OpenRoutes, "", routes + " of " + Routes.All.Length); b.paths = Array.ConvertAll(Routes.All, r => r.gates); foreach (Route r in Routes.All) b.facts.Add((r.name, Time(Best(r)), Medal(r) >= 0 ? Sheet.Medal[Medal(r)] : Sheet.Ink));
            b = Row("Settings", () => Settings(), "Comfort, controls, time of day and music."); b.facts.Add(("Vignette", Vignettes[_vignette], Sheet.Ink)); b.facts.Add(("Turning", Turns[_turning], Sheet.Ink)); b.facts.Add(("Flips", Flips[_flips], Sheet.Ink)); b.facts.Add(("Swing assist", Assists[_assist], Sheet.Ink)); b.facts.Add(("Difficulty", Levels[_level], Sheet.Ink)); b.facts.Add(("Time of day", _day, Sheet.Ink));
            Menu.Item bye = Row("Quit", null, "Everything you did is saved.");                 // your hands rest about here: it takes two presses
            bye.act = () => { if (bye.value != "") quit?.Invoke(); else { bye.value = "press again"; menu.Draw(); } };
            Unfold();
        }
        static string Time(float t) => t > 0f ? Sheet.Clock(t) : "–";
        void Tour(Menu.Item b) { b.head = "Light the way"; b.stops = new string[Lesson.PARTS]; for (int k = 0; k < b.stops.Length; k++) b.stops[k] = Lesson.Path[Lesson.Parts[k]].part; b.mark = _reached >= Lesson.MAIN ? b.stops.Length : Lesson.PartOf(_reached); }
        int Medal(Route r) { float t = Best(r); for (int k = 0; k < 3; k++) if (t > 0f && t <= r.medals[k]) return k; return -1; }

        static bool Done(Route r) { foreach (string how in new[] { "best ", "best aim ", "best raw " }) if (PlayerPrefs.GetFloat(how + r.id, 0f) > 0f) return true; return false; }

        /// Every part of the tutorial. The one you are in the middle of goes on where you stopped, the others start at the top.
        void OpenTutorial()
        {
            Page("Tutorial");
            for (int n = 0, all_ = Lesson.Parts.Length; n < all_; n++)
            {
                int k = n < Lesson.PARTS ? n : n == Lesson.PARTS ? all_ - 1 : n - 1; int from = Lesson.Parts[k], all = Lesson.End(k) - from, got = Mathf.Clamp(_reached - from, 0, all); if (got > 0 && got < all) from = _reached;
                Menu.Item b = Row(Lesson.Path[Lesson.Parts[k]].part, () => { CloseMenu(); Dark(() => Learn(from)); }, k < Lesson.PARTS ? "" : Lesson.Parts[k] >= Lesson.NEW ? "The way you fight in the Freeflow Test: hit him where his hands are not." : "Extra moves. You can do without them, but they are fun.", got == all ? "done" : got > 0 ? got + " of " + all : k < Lesson.PARTS ? all.ToString() : Lesson.Parts[k] >= Lesson.NEW ? "new" : "extra"); b.stops = Lesson.Moves(k); b.mark = got;
            }
            Back(); Unfold();
        }

        /// What you see when you stop for a moment. With a title it also tells you how something went. By the sign it is the main menu.
        public void OpenMenu(string title = "", string sub = "", float took = 0f, Route route = null, Vector3? at = null, params (string, string, Color)[] facts)
        {
            if (_lobby) { Title(); return; }
            Page(title != "" ? title : "Paused");
            Menu.Item go = Row(title != "" ? "Keep swinging" : "Resume", CloseMenu, sub); go.main = true; if (title == "") Here(go); else { go.big = took > 0f; go.head = go.big ? Sheet.Clock(took) : title; go.facts.AddRange(facts); if (route != null) go.paths = new[] { route.gates }; if (at != null) go.spots = new[] { at.Value }; }
            bool on = bout != null && !bout.street || run != null;
            if (lesson != null) Row("Skip", () => { CloseMenu(); if (lesson != null && lesson.Skip()) Dark(Again); }, "Skip this part and go on with the next one."); else Row(on ? "Restart" : "Go back", Restart, on ? "Once more, from the top." : "Back to where you last started.");
            if (_friends.Count > 0) Row("Go to friend", GoToFriend, "Over to where your friend is.");
            Row("Fights", OpenFights, "Five fights with the Night Crew, against the clock."); Row("Routes", OpenRoutes, "Three races through the gates, for a medal.");
            Menu.Item b = Row("Controls", () => { }); foreach ((string name, string key) in Buttons) b.facts.Add((name, key, Sheet.Ink));
            Row("Settings", () => Settings(), "Comfort, controls, time of day and music.");
            if (lesson != null) Row("Leave", GoHome, "Stop here and go to the city. Your progress is saved."); else Row("Home", GoHome, "Back to your apartment.");
            Row("Main menu", () => { CloseMenu(); Dark(Front); }, "Back to the roof with the sign. Your progress is saved.");
            Unfold();
        }
        static readonly (string, string)[] Buttons = { ("Web", "[web]"), ("Reel in", "[reel]"), ("Zip along a web", "[zip]"), ("Leave a web", "[leave]"), ("Jump", "[jump]"), ("Flip, hold for more", "[flip]"), ("Free flow", "[flow]"), ("Dive", "[dive]"), ("Glide", "[glide]"), ("Punch", "[punch]"), ("Uppercut", "[upper]"), ("Web shot", "[reel] twice"), ("Grab", "[grab]"), ("Up with him", "[up]"), ("Take a weapon", "[web], then [grab]"), ("Slow motion", "[slow]"), ("Menu", "[menu]") };

        /// What you are in the middle of, for the right side of the pause page.
        void Here(Menu.Item b)
        {
            if (lesson != null && !lesson.Over)
            {
                int part = Lesson.PartOf(lesson.at); b.head = Lesson.Path[Lesson.Parts[part]].part; b.stops = Lesson.Moves(part); b.mark = lesson.at - Lesson.Parts[part]; return;
            }
            b.you = player.pos; b.spots = new Vector3[0];
            if (bout != null) { b.head = bout.plan.name; b.spots = new[] { bout.mid }; b.facts.Add(("Wave", bout.wave + 1 + " of " + bout.plan.waves.Length, Sheet.Ink)); b.facts.Add(("Still up", fight.Left.ToString(), Sheet.Ink)); }
            else if (run != null) { b.head = run.route.name; b.paths = new[] { run.route.gates }; b.facts.Add(("Time", Sheet.Clock(run.time), Sheet.Ink)); b.facts.Add(("Gates", run.next + " of " + run.route.gates.Length, Sheet.Ink)); }
            else { b.head = "The city"; if (crime != null) b.spots = new[] { crime.mid }; b.facts.Add(("Crimes stopped", _stopped.ToString(), Sheet.Ink)); }
        }
        void Restart() { CloseMenu(); Dark(Again); }

        void OpenRoutes()
        {
            Page("Routes");
            foreach (Route r in Routes.All)
            {
                float t = Best(r); int m = Medal(r); Menu.Item b = Row(r.name, () => StartRoute(r), r.note + ". The clock starts when you leave the roof.", t > 0f ? Sheet.Clock(t) : ""); b.paths = new[] { r.gates };
                b.facts.Add(("Your best", Time(t), m >= 0 ? Sheet.Medal[m] : Sheet.Ink)); for (int k = 0; k < 3; k++) b.facts.Add((char.ToUpper(Routes.Medals[k][0]) + Routes.Medals[k].Substring(1), Sheet.Clock(r.medals[k]), Sheet.Medal[k]));
            }
            Back(); Unfold();
        }

        /// Settings, and the very first page you see: the same choices, with a word about comfort.
        void Settings(bool first = false)
        {
            Page(first ? "Before you swing" : "Settings"); if (first) menu.foot = "New to VR? Set the vignette to high, turning to snap and flips to level view. Sitting down is fine. If you feel sick, take a break.";
            void Opt(string label, string sub, string[] choices, int pick, Action act) { Menu.Item b = Row(label, () => { act(); Save(); Settings(first); }, sub, choices[pick]); b.choices = choices; b.pick = pick; }
            Opt("Vignette", "Darkens the edges of your view while you move. Easier on your stomach.", Vignettes, _vignette, () => _vignette = (_vignette + 1) % 3);
            Opt("Turning", "How the right stick turns you. In steps is easier on your stomach.", Turns, _turning, () => _turning = (_turning + 1) % 3);
            Opt("Flips", "Whether the world goes round with you when you flip.", Flips, _flips, () => { _flips = (_flips + 1) % 3; who.steady = _flips == 1; });
            if (from.headset) Row("Set height", () => { Measure(); Save(); Settings(first); }, "Stand up straight and press. If you play sitting down, sit up straight.", _stand.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m");
            Opt("Swing assist", "Helps your webs find something to hold on to, and keeps your swing going.", Assists, _assist, () => _assist = (_assist + 2) % 3);
            Opt("Difficulty", "How hard they hit, how soon the next one comes, and how long you have to get out of the way.", Levels, _level, () => _level = (_level + 1) % 3);
            Opt("Time of day", "The light over the city.", Daylight.Names, Array.IndexOf(Daylight.Names, _day), () => { _day = Daylight.Names[(Array.IndexOf(Daylight.Names, _day) + 1) % Daylight.Names.Length]; light.SetTime(_day); });
            Opt("Map", "The round map at the side of your view.", OnOff, _mapOn ? 1 : 0, () => _mapOn = !_mapOn);
            Opt("Music", "Starts when you swing.", OnOff, _music ? 1 : 0, () => { _music = !_music; sound.music = _music; });
            if (Link.READY) Row("Play together", () => { Together(!_together); Save(); Settings(first); }, "Swing with somebody else on the same network.", !_together ? "off" : _link.friends.Count == 0 ? "looking..." : _link.friends.Count == 1 ? "1 friend" : _link.friends.Count + " friends");
            if (first) { Row("Start mission 1", CloseMenu, "The Night Crew cut the lighthouse, and a ferry is coming in blind.").main = true; Row("Skip to the city", GoHome, "No mission, straight to the city. You can play it later from the main menu."); } else Back();
            Unfold();
        }
        static readonly string[] OnOff = { "off", "on" }, Levels = { "easy", "normal", "hard" };

        void Unfold()
        {
            menu.Lay(); menu.Draw();
            if (Paused) return;
            _menuAt = Level(head.b) * (from.headset ? 1.7f : 1.25f);
            menu.sheet.Show(true); _click = true;                      // a trigger you were still holding is not a choice
        }

        /// Everywhere the Night Crew is up to something.
        void OpenFights()
        {
            Page("Fights"); Vector3[] spots = Array.ConvertAll(Bout.All, p => Bout.Where(city, p));
            for (int i = 0; i < Bout.All.Length; i++)
            {
                Bout.Plan p = Bout.All[i]; float t = PlayerPrefs.GetFloat(Board(p), 0f); Menu.Item b = Row(p.name, () => StartBout(p), p.note + ".", t > 0f ? Sheet.Clock(t) : ""); b.spots = spots; b.spot = i;
                b.facts.Add(("Your best", Time(t), Sheet.Ink)); b.facts.Add(("Waves", p.waves.Length.ToString(), Sheet.Ink));
            }
            Back(); Unfold();
        }

        public void CloseMenu()
        {
            menu.sheet.Show(false); _menuAt = Vector3.zero;
            for (int i = 0; i < 2; i++) { _fx.Laser(i, false); ctl[i].armed = false; }              // the click that closed the menu is not a shot
        }

        /// The menu button. By the sign there is nothing to go back to but the front page.
        void MenuKey() { if (_respawn != null) return; if (Paused && !_lobby) CloseMenu(); else OpenMenu(); }

        void Press() { if (menu.hover < 0) return; sound.Play("click"); menu.items[menu.hover].act(); }

        static Vector3 Level(in Basis b) { float a = BodyView.Facing(b); return new Vector3(-Mathf.Sin(a), 0, -Mathf.Cos(a)); }

        // --- headset --------------------------------------------------------------------------------------------------

        /// You are standing straight (or sitting): this is how tall you are.
        public void Measure()
        {
            float raw = from.headPos.y;
            if (raw < 1.30f) { _stand = 1.62f; _lift = _stand - raw; } else { _stand = Mathf.Min(raw, 2.1f); _lift = 0f; }
        }

        /// The first good look at you: which way you face, how tall you are. Then the main menu.
        public void Greet()
        {
            wait = false; Measure(); Dark(() => { Measure(); Front(); });
        }

        /// Rig space from tracking space.
        Xform Track(Vector3 p, Quaternion q) { Xform x = U.From(p + Vector3.up * _lift, q); var r = new Basis(G.Up, yaw); return new Xform(r * x.b, r * x.o); }

        /// The very latest head pose, just before drawing.
        public void LateHead(Vector3 p, Quaternion q)
        {
            if (!from.headset) return;
            Xform h = Track(p, q);
            U.PutLocal(_eye, h);
        }

        /// And the hands. The arms follow.
        public void LateHand(int i, Vector3 p, Quaternion q) { if (!from.headset || Paused || fight.hold[i] != null || fight.grip[i] != null) return; who.Late(i, Track(p, q), player, ctl[i]); who.body.Arms(0f, who.hands); if (player.lines[i].state != LineState.Idle) _lines[i].Update(0f, player.lines[i], who, i); if (fight.lines[i].state != LineState.Idle) _ropes[i].Update(0f, fight.lines[i], who, i); }

        /// Turning pivots on your head, not on the middle of the room.
        void TurnRig(float by)
        {
            Vector3 old = head.o, pos = player.pos;
            Spin(by); yaw += by;
            player.pos += new Vector3(old.x - head.o.x, 0, old.z - head.o.z);
            who.Turned(by, old, head.o, pos);
            _hudTurn = new Basis(G.Up, by) * _hudTurn; _mapTurn = new Basis(G.Up, by) * _mapTurn;
            fight.Spin(by);
        }

        /// You hit somebody you could not see: round to them, quickly, so you can go on. Quick and over: that is easier on your stomach than slow.
        void Round(float dt)
        {
            Foe f = fight.turn; if (f == null) return; if (f.mood == Mood.Out || !fight.foes.Contains(f) || Paused) { fight.turn = null; return; }
            Vector3 d = f.Middle - who.World(head.o); float now = from.headset ? BodyView.Facing(head.b) : _lookYaw, by = Mathf.Repeat(Mathf.Atan2(-d.x, -d.z) - now + Mathf.PI, G.Tau) - Mathf.PI; if (Mathf.Abs(by) < 0.10f) { fight.turn = null; return; }
            by = Mathf.Clamp(by, -13f * dt, 13f * dt); if (from.headset) TurnRig(by); else { _lookYaw += by; fight.Spin(by); }
        }

        void ReadHeadset(float dt)
        {
            head = Track(from.headPos, from.headRot);
            if (head.o.y > _stand + 0.02f && player.grounded) _stand = Mathf.Min(2.1f, _stand + (head.o.y - _stand) * G.Ease(dt, 0.8f));
            input.move = Vector3.zero; input.crouch = head.o.y < _stand * (_lift > 0f ? 0.82f : 0.72f); bool key = false, a = false, b = false; Vector2 stick = Vector2.zero; var r = new Basis(G.Up, yaw);
            for (int i = 0; i < 2; i++)
            {
                Ctl c = ctl[i]; Pad p = from.pads[i];
                c.live = p.live;
                if (!p.live) { c.trigger = c.squeeze = 0f; c.vel = Vector3.zero; c.seen = false; continue; }
                Xform g = U.From(p.pos + Vector3.up * _lift, p.rot);
                // Arm speed at the fist, in play space, so turning the rig never counts as a yank.
                Vector3 at = g * who.hands[i].Side(HandView.PALM);
                if (c.seen) { Vector3 v = (at - c.was) / Mathf.Max(dt, 1e-3f); if (G.Len(v) < 14f) c.vel = Vector3.Lerp(c.vel, r * v, 0.65f); }
                c.was = at; c.seen = true;
                c.grip = new Xform(r * g.b, r * g.o);
                Xform ray = p.aims ? U.From(p.aimPos + Vector3.up * _lift, p.aimRot) : new Xform(g.b * new Basis(G.Right, -0.75f), g.o);
                c.aim = G.Norm(r * (ray.b.z * -1f)); c.from = r * ray.o;
                c.trigger = p.trigger; c.squeeze = p.squeeze; c.thumb = p.thumb;
                if (i == 0)
                {
                    float l = Mathf.Sqrt(p.stick.x * p.stick.x + p.stick.y * p.stick.y);
                    if (l > 0.14f) { Vector3 f = Level(head.b); input.move = G.Limit(f * p.stick.y + new Vector3(-f.z, 0, f.x) * p.stick.x, 1f); }
                }
                else stick = p.stick;
                a |= p.a; key |= p.menu || (i == 0 && p.b); b |= i == 1 && p.b;
            }
            // The right hand: A does things, B slows them down. In the menu B goes back.
            if (Paused) { key |= b; _bWait = true; } else if (!b) _bWait = false;
            ButtonA(a, dt); ButtonB(b && !_bWait);
            float pump = 0f; input.dive = input.glide = input.bank = 0f;
            if (ctl[0].live && ctl[1].live)
            {
                Vector3 l = ctl[0].grip * who.hands[0].Side(HandView.PALM), m = ctl[1].grip * who.hands[1].Side(HandView.PALM);
                Arms.InAir(head.o, l, m, _stand, out input.dive, out input.glide, out input.bank); pump = Arms.Pump(ctl[0].vel, ctl[1].vel);
            }
            input.pump = pump > input.pump ? Mathf.MoveTowards(input.pump, pump, dt * 3.5f) : Mathf.Max(0f, input.pump - dt * 1.2f);       // arms stand still for a moment at each end of a swing
            if (key && !_menuKey) MenuKey();
            _menuKey = key;
            // Turning pivots on your head, not on the middle of the room.
            float by = 0f, side = Mathf.Abs(stick.x), tilt = Mathf.Abs(stick.y);
            if (side < tilt) side = 0f;
            if (FreeFlow(dt, stick, from.pads[1].click)) { _turned = _tilted = true; return; }
            if (_turning < 2) { if (side > 0.65f && !_turned) { by = -Mathf.Sign(stick.x) * Mathf.PI / (_turning == 0 ? 6f : 4f); _turned = true; } else if (side < 0.35f) _turned = false; }
            else if (side > 0.15f) by = -stick.x * 2.1f * dt;
            if (by != 0f) TurnRig(by);
            // Right stick up or down flips you forwards or back.
            if (tilt > 0.7f && Mathf.Abs(stick.x) < 0.5f) { if (!_tilted) TryFlip(stick.y > 0f ? FlipKind.Front : FlipKind.Back); _tilted = true; } else if (tilt < 0.4f) _tilted = false;
        }

        /// What A means is settled as it goes down: up off whoever you have just hit, your own web, or a jump.
        /// On a web in the air a tap is a flip for when you let go, and holding it leaves the web there.
        void ButtonA(bool a, float dt)
        {
            bool At(SwingLine l) => l.state == LineState.Attached;
            if (a && !_aDown) { _aWhat = fight.Springs(player) ? 0 : from.headset && !player.climbs && (At(player.lines[0]) || At(player.lines[1])) ? 1 : 0; _aT = 0f; }
            _aT += dt; bool web = _aWhat == 1, hold = player.grounded || _aT > 0.25f;
            if (web && !a && _aDown && !hold) TryFlip(Way());
            _aDown = a; input.jump = a && _aWhat == 0; input.leave = a && web && hold;
        }
        /// B in free flight is a flip, and another for as long as you hold it. On your feet, on a web, in a fight or in free flow it slows the world.
        void ButtonB(bool b)
        {
            if (b && !_bDown) { _bFlip = !_free && (!fight.On || lesson != null && !lesson.Fights) && _flips != 2 && !player.grounded && !player.Holding && player.wallRun == Vector3.zero && player.lines[0].state != LineState.Attached && player.lines[1].state != LineState.Attached; if (_bFlip && !TryFlip(Way())) _rollT = 0.6f; }
            _bDown = b; input.slow = b && !_bFlip;
        }
        bool _bDown, _bFlip;
        bool _aDown, _bWait; int _aWhat; float _aT, _wishT; FlipKind _wish;

        // --- mouse and keyboard -----------------------------------------------------------------------------------------

        void ReadDesk(float dt)
        {
            bool stop = Paused;
            if (!stop && !auto) { _lookYaw -= from.mouse.x * Mathf.Deg2Rad; _lookPitch = Mathf.Clamp(_lookPitch + from.mouse.y * Mathf.Deg2Rad, -1.45f, 1.45f); }
            _low = Mathf.MoveTowards(_low, from.crouch && !stop ? 0.72f : 0f, dt * 4f); input.crouch = _low > 0.4f && from.crouch;
            _stand = 1.65f; head = Desk.Head(_lookPitch, _lookYaw, _stand - _low);
            float body = outside ? _outYaw : _lookYaw;
            if (outside) { float v = G.Flat(player.vel - player.groundVel); if (v > 1.5f) _outYaw = G.LerpAngle(_outYaw, Mathf.Atan2(-(player.vel.x - player.groundVel.x), -(player.vel.z - player.groundVel.z)), G.Ease(dt, 7f)); head = Desk.Head(0f, _outYaw, _stand - _low); }
            _tug = from.yank && !_tugKey ? 0.1f : _tug - dt; _tugKey = from.yank;
            for (int i = 0; i < 2; i++)
            {
                Ctl c = ctl[i];
                Desk.Pose(c, i, dt, time, player, head, body, who, outside);
                Basis look = Basis.Euler(_lookPitch, _lookYaw, 0); c.aim = look.z * -1f; c.from = outside ? _outEye - player.pos : head.o;
                if (auto) continue;
                bool held = !stop && (i == 0 ? from.left : from.right);
                c.trigger = held ? 1f : 0f; c.squeeze = !stop && from.reel && (held || i == 1 && !from.left && fight.On) ? 1f : 0f;          // on its own the reel key is the right hand: twice is a web shot
                // No arm to yank with: the key stands in for one hard pull.
                if (_tug > 0f) foreach (SwingLine l in new[] { player.lines[i], fight.lines[i] }) if (l.state == LineState.Attached) c.vel = G.Norm(player.pos + c.grip.o - l.Pivot) * 6f;
                if (!held && fight.lines[i].state == LineState.Attached && fight.on[i] is Thing || fight.hold[i] != null && c.squeeze < 0.5f) c.vel = G.Norm(c.aim + G.Up * 0.08f) * 6f;          // let go of it: there it goes
                Jab(c, i, dt); if (i == 1) Clutch(c, dt);
            }
            if (!auto) Moves(stop);
            if (from.menu && !_menuKey) MenuKey();
            _menuKey = from.menu;
            if (from.view && !_viewKey && !stop) { outside = !outside; _outYaw = who.body.yaw; }
            _viewKey = from.view;
            if (auto) return;
            input.move = new Basis(G.Up, _lookYaw) * G.Limit(new Vector3(from.walk.x, 0, -from.walk.y), 1f);
            ButtonA(from.space, dt); FreeFlow(dt, from.spin, from.flow); input.leave = from.leave; input.slow = from.slow && !Paused; input.dive = from.dive ? 1f : 0f; input.glide = from.glide ? 1f : 0f; input.bank = from.walk.x; input.pump = from.walk.y > 0.5f && !player.grounded ? 1f : 0f;
        }

        /// Keys for what takes two hands, or none.
        void Moves(bool stop)
        {
            bool Tap(int k, bool on) { bool was = (_taps >> k & 1) != 0; _taps = on ? _taps | 1 << k : _taps & ~(1 << k); return on && !was && !stop && fight.On; }
            Vector3 f = Level(head.b), side = new Vector3(-f.z, 0, f.x);
            if (Tap(0, from.sweep)) { fight.Sweep(1, side * -1f); _jab = 0f; _jabHand = 1; _jabWay = Swing.Left; _jabOut = false; }
            if (Tap(1, from.leave) && fight.charged) fight.Takedown(player, head.o); if (Tap(2, from.clash)) { if (fight.on[0] is Foe a && fight.on[1] is Foe b && a != b) fight.Together(a, b); else fight.Ignite(); }
            for (int k = 0; k < 4; k++) if (Tap(3 + k, from.tool == k + 1) && fight.kit && !fight.Use((Tool)k, 1, who.World(ctl[1].grip.o), who.WorldDir(ctl[1].aim))) sound.Play("miss", 0.6f, 0f, 1.4f);
        }
        int _taps; Foe _blue;

        /// A key for a fist: straight out at what you look at, and back. One hand, then the other.
        void Jab(Ctl c, int i, float dt)
        {
            if (i == 0) { _jab += dt; if (from.punch && !_jabKey && _jab > 0.26f && !Paused) 
                {
                    Foe blue = fight.On ? fight.foes.Find(q => q.parry) : null; bool lies = blue == null && fight.up == null && Lying() != null; _jab = 0f; _jabHand = 1 - _jabHand; _jabs = time - _jabAt > 2f ? 0 : _jabs + 1; _jabAt = time;
                    if (_clutch && fight.grip[1] != null && !fight.grip[1].heavy) { fight.Drive(fight.grip[1], player); _jab = 9f; } else if (from.crouch && fight.On && fight.tempo.Full && player.grounded) { fight.Burst(player); _jab = 9f; }
                    _jabOut = blue != null; _blue = blue; _jabWay = lies ? Swing.Over : _jabOut ? fight.SideOf(blue) > 0 ? Swing.Right : Swing.Left : fight.Cue != null && fight.next != Swing.Any && fight.next != Swing.Last && fight.next != Swing.Web ? fight.next : from.reel ? Swing.Upper : from.walk.y < -0.5f ? Swing.Over : from.walk.x < -0.5f || _jabs % 4 == 2 ? Swing.Left : from.walk.x > 0.5f || _jabs % 4 == 3 ? Swing.Right : Swing.Jab;          // left, right, and a hook from either side: that is a combo
                    if (_jabWay == Swing.Left && _jabOut) _jabHand = 0; else if (_jabWay == Swing.Left || _jabWay == Swing.Over || _jabWay == Swing.Upper) _jabHand = 1; else if (_jabWay == Swing.Right) _jabHand = _jabOut ? 1 : 0;
                } _jabKey = from.punch; Face(dt); }
            if (i != _jabHand && _jabWay != Swing.Both || _jab > 0.30f) return;
            float At(float t) => Mathf.Sin(Mathf.Clamp01(t / 0.30f) * Mathf.PI); Vector3 f = Level(head.b), side = new Vector3(-f.z, 0, f.x), lo = c.grip.o, to = head.o + To(c) * 0.90f;
            if (_jabWay == Swing.Upper) { lo = head.o + f * 0.55f - G.Up * 0.75f; to = head.o + f * 0.80f + G.Up * 0.05f; } else if (_jabWay == Swing.Over) { lo = head.o + f * 0.40f + G.Up * 0.42f; to = head.o + f * 0.80f - G.Up * 0.45f; }
            else if (_jabWay == Swing.Left || _jabWay == Swing.Right) { float s = _jabWay == Swing.Left ? -1f : 1f; lo = head.o + f * 0.42f - side * (0.45f * s) - G.Up * 0.12f; to = head.o + f * 0.72f + side * (0.42f * s) - G.Up * 0.04f; if (_jabOut && _blue != null) { Vector3 at = _blue.Middle - who.World(head.o); at.y = 0f; at = G.Norm(at); lo = head.o + at * 0.10f - G.Up * 0.20f; to = head.o + at * 0.72f - G.Up * 0.16f; } }          // at him, wherever you look by now
            else if (_jabWay == Swing.Both) to += side * (i == 0 ? -0.12f : 0.12f) - G.Up * 0.15f; else lo -= f * 0.24f;          // drawn back first: a punch has to have an arm behind it
            c.grip.o = Vector3.Lerp(lo, to, At(_jab)); c.vel = (to - lo) * ((At(_jab) - At(_jab - dt)) / Mathf.Max(dt, 1e-3f));
        }
        /// Where a jab goes: at whoever you are locked on to when they are about in front of you, or where you look.
        Vector3 To(Ctl c)
        {
            if (Lying() is Foe low) return G.Norm(low.Middle - who.World(head.o));
            Foe f = fight.On ? fight.locked : null; Vector3 eye = who.World(head.o), d = f == null ? Vector3.zero : f.Up && f.calmed && !f.Flies && player.grounded ? fight.Front(f, _jabHand == 1 && !f.heavy) - eye : f.At(_jabHand == 0 || f.heavy || f == fight.up ? Part.Body : Part.Head) - eye;
            return f != null && G.Flat(d) < 5f && G.Dot(G.Norm(d), c.aim) > 0.3f ? G.Norm(d) : G.Norm(c.aim + G.Up * -0.06f);
        }

        /// Somebody at your feet who is not done yet.
        Foe Lying() => fight.On && player.grounded ? fight.foes.Find(f => f.mood == Mood.Down && !f.beaten && f.body != null && G.Flat(f.Middle - who.World(head.o)) < 1.2f) : null;
        /// While you hit somebody the mouse need not follow them: your eyes do, gently. Never with a headset on.
        void Face(float dt)
        {
            Foe f = fight.On ? fight.locked : null; if (outside || f == null || f.Flies || !(fight.up == f || _jab < 0.7f && fight.near)) return;
            Vector3 d = (fight.up == f ? f.Middle : f.body.p[Flesh.HEAD]) - who.World(head.o); float k = G.Ease(dt, fight.up == f ? 7f : 5f); _lookYaw = G.LerpAngle(_lookYaw, Mathf.Atan2(-d.x, -d.z), k); _lookPitch = Mathf.Lerp(_lookPitch, Mathf.Atan2(d.y, Mathf.Max(G.Flat(d), 0.4f)), k * 0.6f);
        }
        float _jab = 9f, _jabAt; int _jabHand, _jabs; bool _jabKey, _jabOut; Swing _jabWay;

        /// A key for a grip: the right hand goes to the nearest bit of somebody and holds on. Let go and it throws them where you look.
        void Clutch(Ctl c, float dt)
        {
            if (Paused || !from.grab) { if (_clutch && fight.grip[1] != null) c.vel = G.Norm(c.aim + G.Up * 0.25f) * 6f; _clutch = false; _reachT = 0f; return; }
            c.squeeze = 1f; Vector3 palm = c.grip.b * who.hands[1].Side(HandView.PALM);
            if (fight.grip[1] != null) { c.grip.o = head.o + Level(head.b) * 0.62f + G.Up * 0.05f - palm; _clutch = true; return; }
            float best = 1.5f; Vector3 eye = who.World(head.o), at = Vector3.zero;
            foreach (Foe f in fight.foes) if (f.body != null) for (int k = 0; k < Flesh.N; k++) { float d = G.Dist(f.body.p[k], eye) - (k == Flesh.SHO || k == Flesh.SHO + 1 ? 0.2f : 0f); if (d < best) { best = d; at = f.body.p[k]; } }
            _reachT += dt; if (best < 1.5f && _reachT < 0.35f) { c.grip.o = at - player.pos - palm; c.vel = Vector3.zero; _clutch = true; } else c.squeeze = 0f;          // long enough to take hold
        }
        bool _clutch; float _reachT;
        Vector3 _outEye; float _tug, _low; bool _tugKey;

        void Autopilot(float dt)
        {
            if (_bot == null) _bot = new Bot(city.world);
            if (run == null) { run = new Run(Routes.All[0]); GoTo(run.route.start); _fx.Show(run); }
            if (!run.Gate(0, out Vector3 g)) g = run.route.gates[0];
            bool more = run.Gate(1, out Vector3 next);
            _bot.Drive(dt, player, input, g, more, next);
            for (int i = 0; i < 2; i++) { ctl[i].trigger = input.hands[i].fire ? 1f : 0f; ctl[i].squeeze = input.hands[i].reel ? 1f : 0f; }
            Vector3 v = player.vel; float k = G.Ease(dt, 1.8f);
            if (G.Flat(v) > 4f) _lookYaw = G.LerpAngle(_lookYaw, Mathf.Atan2(-v.x, -v.z), k);
            _lookPitch = Mathf.Lerp(_lookPitch, Mathf.Clamp(v.y * 0.012f, -0.22f, 0.25f) + 0.06f, k);
        }

        // --- flips ------------------------------------------------------------------------------------------------------

        float _rollT;          // you asked for it just before the ground: come down rolling

        /// Free flow: click the stick in and it turns your whole body, any way you like, for as long as you are in the air.
        /// It keeps a little of its swing when you let go, and puts you back on your feet by itself before you land.
        bool FreeFlow(float dt, Vector2 stick, bool click)
        {
            bool press = click && !_flowKey, air = !player.grounded && !player.Holding && player.wallRun == Vector3.zero && player.vaulting <= 0f && player.perch == null && player.dash <= 0f, loose = air && !player.lines[0].taut && !player.lines[1].taut && player.hover <= 0f; _flowKey = click;
            float left = air ? Flip.Left(player, player.pos.y - city.world.FloorBelow(player.pos + G.Up)) : 0f;
            if (press && !Paused && _respawn == null)
            {
                if (_free) { _free = false; sound.Play("whirl", 0.4f, 0f, 1.3f); }
                else if (_flips != 0) Say("Free flow needs full flips. Settings, Flips", 3f);
                else if (!air) Say("Free flow is for the air", 2f);
                else if (left > 0.8f) { _free = true; _spin = Vector2.zero; _round = 0f; if (who.flip.on) { who.SetTilt(who.flip.Turn(who.body.yaw)); who.flip.Cancel(); } sound.Play("whirl", 0.7f, 0f, 0.8f); Buzz(0.5f, 60); Say("Free flow", 1.5f); Teach(Skill.Flow); }
            }
            if (!air || left < 0.5f || _flips != 0) _free = false;
            if (!_free || !loose) { _spin = Vector2.zero; return _free; }
            _spin += (stick * 6.4f - _spin) * G.Ease(dt, 7f);
            Vector3 f = Level(head.b), side = new Vector3(-f.z, 0, f.x); float go = Mathf.Sqrt(_spin.x * _spin.x + _spin.y * _spin.y);
            if (go > 0.01f) { Quaternion q = who.tilt * G.Around((f * _spin.x - side * _spin.y) / go, go * dt); float l = Mathf.Sqrt(Quaternion.Dot(q, q)); who.SetTilt(new Quaternion(q.x / l, q.y / l, q.z / l, q.w / l)); }
            who.turning = go; _round += go * dt;
            if (_round > G.Tau) { _round -= G.Tau; int n = ++who.flip.inRow; fight.tempo.Gain(12f); sound.Play("whirl", 0.45f); Buzz(0.2f, 40); Say("Free flow ×" + n, 1.3f); }
            return true;
        }
        bool _free, _flowKey; Vector2 _spin; float _round;

        /// Up is out of the wall you run up. Everywhere else it is up, and you come back to it.
        void Balance(float dt)
        {
            bool loose = _free && !player.lines[0].taut && !player.lines[1].taut && player.hover <= 0f; if (loose && !Paused) return;
            if (player.climbs && !Paused && !who.steady) who.Lean(G.Arc(G.Up, player.wallRun), dt, 11f);
            else who.Lean(Quaternion.identity, dt, player.grounded || player.Holding || player.vaulting > 0f ? 14f : _outT > 0f ? 4.2f : 9f);
            _outT -= dt;
        }
        float _outT;

        /// False when there is no time left for one.
        public bool TryFlip(FlipKind k)
        {
            if (_flips == 2 || Paused || _respawn != null) return _flips != 2;
            if (!player.grounded && !player.Holding && (player.lines[0].state == LineState.Attached || player.lines[1].state == LineState.Attached)) { _wish = k; _wishT = 2f; return true; }       // on a web: the moment you let go
            Vector3 up = player.pos + G.Up, on = up + new Vector3(player.vel.x, 0f, player.vel.z) * 0.35f;                             // the roof you are about to land on counts before you are over it. The inside of a building does not
            if (!who.flip.Start(k, player, player.pos.y - Mathf.Max(city.world.FloorBelow(up), city.world.Contains(on) ? -1000f : city.world.FloorBelow(on)))) return who.flip.on;
            sound.Play("whirl", 0.55f); Buzz(0.25f, 60);
            Teach(Skill.Flip); return true;
        }

        /// Which way the stick points, seen from where you look.
        FlipKind Way()
        {
            Vector3 f = Level(head.b), m = input.move; float ahead = G.Dot(m, f), side = G.Dot(m, new Vector3(-f.z, 0, f.x));
            if (Mathf.Abs(side) > Mathf.Abs(ahead) && Mathf.Abs(side) > 0.35f) return side < 0f ? FlipKind.Left : FlipKind.Right;
            return ahead < -0.35f ? FlipKind.Back : FlipKind.Front;
        }

        // --- frame ------------------------------------------------------------------------------------------------------

        public void Tick(float dt)
        {
            time += dt; _frame++; Keys.Headset = from.headset;
            for (int i = _later.Count - 1; i >= 0; i--) if (time >= _later[i].Item1) { Action what = _later[i].Item2; _later.RemoveAt(i); what(); }
            if (from.headset) ReadHeadset(dt); else ReadDesk(dt); Round(dt);

            bool stop = Paused || !from.focus, dark = _respawn != null;
            input.head = head.o; input.look = Level(head.b); input.assist = _assist == 2;
            who.stand = _stand; Balance(dt); who.Place(player, head.o); player.stands = who.steady ? 0.55f : who.Middle;
            for (int i = 0; i < 2; i++)
            {
                Ctl c = ctl[i]; HandInput h = input.hands[i]; HandView hand = who.hands[i]; SwingLine line = player.lines[i];
                h.pos = c.grip * hand.Side(HandView.PALM); h.tip = c.grip * hand.Side(HandView.TIPS); h.vel = c.vel; h.turn = c.grip.b;
                if (auto) continue;
                c.down = c.trigger > (c.down ? 0.25f : 0.45f);
                if (stop) { c.armed = false; h.reel = false; h.fire = h.fire && line.state != LineState.Idle && c.down; continue; }      // a pause does not drop your line
                if (!c.down) c.armed = true;
                // Aim help is a cone of rays: look with one hand per frame unless that hand is pulling the trigger.
                if (line.state == LineState.Idle && ((_frame + i) % 2 == 0 || (c.down && !h.fire)))
                    c.target = SwingLine.Find(city.world, who.World(from.headset ? h.pos : c.from), who.WorldDir(c.aim), _assist > 0, true);          // cars, trains and lamp posts too
                if (player.climbs) c.target = player.UpWall(who.World(from.headset ? h.pos : c.from), who.WorldDir(c.aim), c.target);
                h.target = c.target; h.fire = c.down && (c.armed || h.fire); h.reel = c.squeeze > 0.5f;
            }
            for (int i = 0; i < 2; i++)
            {
                HandInput h = input.hands[i]; _hand[i] = h.pos; if (!who.tilted) continue;
                h.pos = who.Tilted(h.pos); h.tip = who.Tilted(h.tip); h.turn = who.lean * h.turn; if (from.headset) h.vel = who.lean * h.vel;                       // your arms are tilted like you are (the pull of a key is not)
            }
            if (who.tilted) { Vector3 at = who.Tilted(new Vector3(head.o.x, who.Middle, head.o.z)); input.head = new Vector3(at.x, head.o.y, at.z); }
            if (auto) Autopilot(dt);
            if (stop) input.leave = false;

            if (!stop && !dark)
            {
                bool brawl = fight.On && !auto; ctl[0].fist = ctl[1].fist = false;
                if (brawl)
                {
                    fight.help = _assist > 0; for (int i = 0; i < 2; i++) if (ctl[i].live || !from.headset) fight.Aim(i, who.World(from.headset ? _hand[i] : ctl[i].from), who.WorldDir(ctl[i].aim), _assist > 0); else fight.pick[i] = null;
                    fight.Hands(player, input);
                    for (int i = 0; i < 2; i++) ctl[i].fist = input.hands[i].busy;
                }
                float world = dt * fight.tempo.Step(dt, input.slow, fight.On);
                if (fight.tempo.on != _slowOn) { _slowOn = fight.tempo.on; sound.Play("slowly", _slowOn ? 0.9f : 0.5f, 0f, _slowOn ? 1f : 1.4f); Buzz(0.5f, 60); if (_slowOn) Teach(Skill.Slow); }
                if (_wishT > 0f) { _wishT -= dt; if (player.lines[0].state != LineState.Attached && player.lines[1].state != LineState.Attached) { _wishT = 0f; TryFlip(_wish); } }
                bool hop = input.jump && !_jumped, air = !player.grounded && !player.Holding && player.wallRun == Vector3.zero;
                city.world.movers.Step(world, player.pos);
                if (lesson != null) lesson.Guide(world, player); else player.careful = false;
                input.pace = player.Holding || dt <= 0f ? 1f : world / dt; player.Step(player.Holding ? dt : world, input);          // hands move in real time, so what they hold does too
                fight.wits = bout != null || lesson != null && lesson.Real; fight.flows = fight.wits || lesson?.Now == Skill.Pass || lesson?.Now == Skill.Next; fight.repays = fight.wits || lesson?.Now == Skill.Back; fight.pure = true; fight.free = bout != null && bout.plan.Free || lesson != null && lesson.New; fight.practice = lesson?.Drill; fight.level = lesson != null ? 1 : _level; fight.kit = fight.fists = false; if (brawl) fight.Step(dt, player, input); for (int i = 0; i < 2; i++) { ctl[i].stop = brawl && !who.tilted ? fight.palm[i] - player.pos - input.hands[i].pos : Vector3.zero; ctl[i].twist = brawl && !who.tilted ? fight.twist[i] : Basis.Identity; }
                Trouble(dt); if (bout != null) { BoutEvent e = bout.Update(dt, player.pos); if (bout.street) Justice(e); else Referee(e); }
                if (lesson != null) School(dt);
                if (hop && air && player.kicked == Vector3.zero && !TryFlip(Way())) _rollT = 0.6f;          // too late for a flip is just right for a roll
                _rollT -= dt; Flip flip = who.flip; flip.held = _bFlip && _bDown || input.jump || _tilted && !_free;
                if (flip.Step(world, player, flip.on ? player.pos.y - city.world.FloorBelow(player.pos + G.Up) : 0f) && !flip.rolled)
                {
                    int n = flip.on ? flip.inRow - 1 : flip.inRow; fight.tempo.Gain(12f); if (flip.on) { sound.Play("whirl", 0.45f); Buzz(0.2f, 40); }
                    if (!auto) Say(FlipNames[(int)flip.kind] + (n > 1 ? " ×" + n : ""), 1.3f); if (n > 1) Teach(Skill.Trick);
                }
            }
            else if (_lobby && !dark) city.world.movers.Step(dt, player.pos);                                  // the city goes on behind the sign
            _jumped = input.jump;
            if (player.pos.y < -3.6f && !dark) { Say("Fished out"); sound.Play("splash", 0.9f); Buzz(0.8f, 200); Dark(Again); }

            Events();
            Vector3 chest = player.pos + new Vector3(head.o.x, 1.2f, head.o.z);
            if (run != null && !stop && !dark)
                switch (run.Update(dt, _chest, chest, city.starts[run.route.start].pos))
                {
                    case RunEvent.Gate: sound.Play("gate" + run.next % 5, 0.6f); Buzz(0.5f, 40); _fx.Show(run); break;
                    case RunEvent.Finish: Finish(); break;
                }
            _chest = chest;
            Show(dt, stop);
        }

        bool _slowOn; float _brawl; readonly Vector3[] _hand = new Vector3[2];          // your fists in the rig, before any tilt

        void Referee(BoutEvent e)
        {
            if (e == BoutEvent.Wave) { if (bout.wave == 1 && bout.plan?.arms != null) Say(bout.plan.arms, 8f); else Say("Wave " + (bout.wave + 1), 2f); sound.Play("gate" + bout.wave % 5, 0.6f); }
            else if (e == BoutEvent.Lost) { Say("They got you. Again", 3f); Buzz(1f, 400); sound.Play("down", 1f); Dark(Again); }
            else if (e == BoutEvent.Won)
            {
                Bout.Plan p = bout.plan; float t = bout.time, old = PlayerPrefs.GetFloat(Board(p), 0f); sound.Play("finish", 0.8f);
                if (keep && (old == 0f || t < old)) { PlayerPrefs.SetFloat(Board(p), t); PlayerPrefs.Save(); }
                NoFight(); _start = 0;
                OpenMenu(p.name, Beat(t, old), t, null, Bout.Where(city, p), ("Your best", Sheet.Clock(old == 0f ? t : Mathf.Min(t, old)), Sheet.Ink));
            }
        }

        /// A hit in your hand: one hard knock as it lands, then what is left of it. hand -1: both.
        void Thump(int hand, float p)
        {
            for (int i = 0; i < 2; i++) { int h = i; bool own = hand < 0 || hand == i; Buzz(h, own ? 1f : 0.2f * p, own ? 45 : 30); if (own) After(0.05f, () => Buzz(h, 0.25f + 0.45f * p, 50f + 90f * p)); }
        }

        /// What you hear and feel of a fight.
        void Blows()
        {
            foreach (Blow b in fight.blows)
            {
                _crew.Hit(b); float far = G.Dist(b.at, player.pos + G.Up * 1.5f), p = b.power; int h = b.hand; void At(string s, float v, float pitch = 1f) => sound.PlayAt(s, b.at, v, far, pitch);
                switch (b.type)
                {
                    case Hit.Warn:
                        if (Fight.Blade(b.foe)) { At("cut", 1f, 1.5f); At("clang", 0.4f, 1.9f); Buzz(0.8f, 40); After(0.09f, () => Buzz(0.8f, 40)); } else if (Fight.Baton(b.foe)) At("hiss", 0.9f, 1.7f);          // steel: that one you cannot turn round
                        At("warn", 1f, b.foe.kind == FoeKind.Loader ? 0.75f : b.foe.can.shoots ? 1.2f : 1f); break;
                    case Hit.Slow: sound.Play("slowly", 0.8f); break;
                    case Hit.Swing: At("swing", 0.9f, b.foe.kind == FoeKind.Loader ? 0.7f : 1f); break;
                    case Hit.Shot: At(b.foe.kind == FoeKind.Spotter ? "snipe" : b.foe.Flies ? "dart" : "shot", 1f); break;
                    case Hit.Hurt: sound.Play("ouch", 0.5f + 0.4f * p); if (b.foe != null && b.foe.move != Move.Shoot && b.foe.move != Move.Toss) sound.Play("heavy", 0.5f + 0.3f * p, 0f, 0.9f); Buzz(1f, 180); _hurt = 1f; break;
                    case Hit.Dodge: sound.Play("open", 0.7f); Teach(Skill.Dodge); break;
                    case Hit.Strike: sound.Play("heavy", 1f); sound.Play("punch", 0.7f, 0f, 0.9f); Thump(-1, 1f); break;
                    case Hit.Launch: sound.Play("whirl", 0.7f, Pan(h), 1.2f); if (fight.up != null) { sound.Play("zip", 0.7f, 0f, 0.8f); Buzz(0.8f, 260); } break;
                    case Hit.Finish: sound.Play("heavy", 1f, 0f, 0.8f); sound.Play("slam", 0.7f, 0f, 0.7f); sound.Play("slowly", 0.8f); if (p > 0.9f) sound.Play("whirl", 0.8f, 0f, 0.6f); Thump(-1, 1f); After(0.1f, () => Buzz(0.7f, 260)); break;
                    // Along the mark: a tone higher every time, so you hear how far you are.
                    case Hit.Along: { float up = Mathf.Round(p * 5f) - 1f; sound.Play("heavy", 0.75f, Pan(h) * 0.3f, 0.95f + 0.09f * up); sound.Play("open", 0.45f, Pan(h) * 0.3f, 1.05f + 0.16f * up); Thump(h, 0.8f + 0.2f * p); Teach(b.how == Swing.Web ? Skill.Call : Skill.Follow); Teach(b.how == Swing.Left || b.how == Swing.Right ? Skill.Round : b.how == Swing.Upper || b.how == Swing.Both ? Skill.Bent : Skill.Hands); break; }
                    case Hit.Big: sound.Play("slam", Mathf.Min(1f, 0.6f + 0.4f * p), 0f, 1.05f - 0.25f * p); sound.Play("heavy", 1f, 0f, 0.95f - 0.2f * p); Thump(-1, 1f); After(0.07f, () => Buzz(0.5f + 0.3f * p, 120 + (int)(140 * p))); break;
                    case Hit.Ending: sound.Play("heavy", 1f, 0f, 0.78f); sound.Play("slam", 0.8f, 0f, 0.8f); sound.Play("whirl", 0.7f, Pan(h) * 0.3f, 0.75f); sound.Play("slowly", 0.8f); Thump(-1, 1f); After(0.09f, () => Buzz(0.7f, 220)); Teach(Skill.Star); break;
                    // The sign is on somebody else now: a breath of air that goes his way. He has just missed you: a low bell.
                    case Hit.Next: { int s = fight.SideOf(b.foe); if (p > 0.5f) { sound.Play("open", 0.8f, 0f, 0.8f); Buzz(0.6f, 70); } else { sound.Play("whirl", 0.35f, fight.Hidden(b.foe) ? s * 0.8f : 0f, 1.7f); if (fight.Hidden(b.foe)) Buzz(s > 0 ? 1 : 0, 0.5f, 60); } break; }
                    case Hit.Flow: sound.Play("vault", 0.5f + 0.2f * p, 0f, 1f + 0.25f * p); sound.Play("open", 0.5f, 0f, 1.2f + 0.4f * p); Teach(Skill.Pass); Teach(Skill.Next); break;
                    case Hit.Repay: sound.Play("heavy", 1f, 0f, 0.88f); sound.Play("slam", 0.5f, 0f, 1.1f); sound.Play("open", 0.7f, 0f, 1.5f); Thump(-1, 1f); Teach(Skill.Back); break;
                    case Hit.Timed: sound.Play("open", 0.35f, Pan(h) * 0.3f, 1.7f + 0.3f * p); break;
                    case Hit.Off: sound.Play("grip", 0.5f, Pan(h), 0.7f); for (int k = 0; k < 2; k++) After(k * 0.09f, () => Buzz(h, 0.5f, 35)); break;          // two short ones: the other way
                    case Hit.Mix: sound.Play("open", 0.7f, 0f, 1.3f); Buzz(0.6f, 70); break;
                    case Hit.Spring: sound.Play("vault", 1f); sound.Play("whirl", 0.6f, 0f, 1.1f + 0.08f * fight.hops); Buzz(0.7f, 120); After(0.13f, () => Buzz(0.3f, 160)); break;
                    case Hit.Cool: sound.Play("grip", 0.4f, 0f, 0.8f); break;
                    case Hit.Stumble: At("slam", 0.9f, 0.7f); At("step", 1f, 0.6f); Buzz(0.7f, 160); break;
                    case Hit.Hurl: At("swing", 1f, 1.3f); break; case Hit.Return: At("heavy", 0.9f, 1.1f); break;
                    case Hit.Freed: sound.Play("release0", 0.8f, h < 0 ? 0f : Pan(h)); Buzz(0.4f, 60); break;
                    case Hit.Snag: At("grip", 1f, 0.6f); At("strain", 0.8f); Buzz(h, 1f, 260); Say("He has your web. Let go of it", 1.6f); break;
                    case Hit.Trip: At("zip", 1f, 0.7f); At("slam", 1f, 0.6f); Buzz(1f, 220); break;
                    case Hit.Clap: sound.Play("punch", 0.7f, 0f, 1.3f); sound.Play("zip", 1f, 0f, 1.1f); sound.Play("slowly", 0.6f); Thump(-1, 0.8f); break;
                    case Hit.Crash: At("heavy", 1f, 0.8f); At("slam", 1f, 0.9f); At("kick", 1f, 0.8f); Buzz(1f, 200); break;
                    case Hit.Drive: At("swing", 1f, 0.7f); break;
                    case Hit.Behind: sound.Play("whirl", 0.9f, 0f, 1.2f); break; case Hit.Touch: sound.Play("grip", 0.25f, Pan(h), 1.3f); Buzz(h, 0.25f, 20); break;
                    case Hit.Crit: sound.Play("heavy", 1f, Pan(h) * 0.3f, 0.95f); sound.Play("punch", 1f, Pan(h) * 0.5f, 0.82f); Thump(h, 1f); Buzz(1 - h, 0.4f, 60); break;
                    case Hit.Counter: sound.Play("block", 1f, Pan(h), 0.9f); sound.Play("heavy", 1f, 0f, 0.92f); if (p > 0.9f) { sound.Play("whirl", 0.7f, 0f, 1.1f); sound.Play("slowly", 0.6f, 0f, 1.2f); } Thump(-1, 1f); Teach(Skill.Side); break;
                    case Hit.Quake: sound.Play("slam", 1f, 0f, 0.55f); sound.Play("heavy", 1f, 0f, 0.6f); sound.Play("slowly", 0.9f, 0f, 0.8f); Thump(-1, 1f); After(0.12f, () => Buzz(1f, 350)); break;
                    case Hit.Stun: At("attach", 1f, 0.8f); At("wrap", 0.7f, 1.2f); if (h >= 0) for (int k = 0; k < 3; k++) After(k * 0.07f, () => Buzz(h, 0.7f, 30)); break;          // a flutter
                    case Hit.Sweep: sound.Play("whirl", 0.7f, Pan(h), 1.5f); Buzz(h, 0.5f, 120); break;
                    case Hit.Vault: sound.Play("vault", 0.9f); sound.Play("whirl", 0.6f, 0f, 1.3f); Buzz(0.4f, 140); break;
                    case Hit.Zap: At("hiss", 1f, 1.5f); At("dart", 1f, 0.6f); sound.Play("ouch", 0.4f, 0f, 1.1f); _hurt = Mathf.Max(_hurt, 0.6f); Shocked(8, 1f); break;
                    case Hit.Charged: sound.Play("open", 1f, 0f, 1.2f); sound.Play("slowly", 0.7f, 0f, 1.5f); Buzz(0.5f, 90); After(0.12f, () => Buzz(0.9f, 160)); break;
                    case Hit.Takedown: sound.Play("whirl", 0.9f, 0f, 0.7f); break;
                    case Hit.Spark: if (p > 0.9f) { sound.Play("heavy", 0.9f, 0f, 1.2f); sound.Play("hiss", 1f, 0f, 1.2f); Shocked(12, 0.8f); } else { At("dart", 0.9f, 0.7f); for (int k = 0; k < 4; k++) After(k * 0.035f, () => Buzz(h, 1f, 18)); } break;
                    case Hit.Drawn: sound.Play("grip", 0.9f, Pan(h), 1.2f); sound.Play("slowly", 0.5f, 0f, 1.3f); Buzz(h, 0.8f, 45); break;
                    case Hit.Used: sound.Play(p < 0.5f || p > 1.5f && p < 2.5f ? "fire" : "hiss", 1f, Pan(h), p < 0.5f ? 1.4f : p < 2.5f ? 0.8f : 1.8f); Buzz(h, 0.7f, 70); break;
                    case Hit.Aimed: At("click", 1f, 1.7f); At("warn", 0.7f, 1.7f); break;          // they have you: move now
                    case Hit.Jam: At("dart", 0.8f, 0.5f); break; case Hit.Blast: At("slam", 1f, 1.2f); At("attach", 1f, 0.6f); Buzz(0.6f, 150); break;
                    case Hit.Mark: sound.Play("open", 0.45f, 0f, 1.5f); Buzz(0.35f, 40); break;
                    case Hit.Grab: sound.Play("grip", 0.8f, Pan(h)); Buzz(h, 0.6f, 60); break;
                    case Hit.Throw: Teach(b.foe == null ? Skill.Arms : Skill.Throw); break;
                    case Hit.Punch:
                        // The harder, the deeper: a crack for a jab, a thud underneath it for one with your shoulder in it.
                        sound.Play("punch", 0.55f + 0.45f * p, Pan(h) * 0.6f, 1.10f - 0.14f * p); if (p > 0.7f) sound.Play("heavy", (p - 0.7f) * 2.4f, Pan(h) * 0.3f, 1.08f);
                        Thump(h, p); who.hands[h].Kick(who.hands[h].at.b.Undo(b.way) * -(0.5f + 0.9f * p), new Vector3((h == 0 ? 2f : -2f) * p, 0, 0)); break;
                    case Hit.Clang: At("clang", 0.3f + 0.7f * p); if (h >= 0) Buzz(h, 0.6f, 60); break;
                    case Hit.Kick: At("heavy", 0.6f + 0.4f * p); At("kick", 0.4f + 0.3f * p); Buzz(0.5f + 0.5f * p, 110); if (b.way != Vector3.zero) Teach(Skill.Kick); break;
                    case Hit.Tie: At("attach", 1f); At("wrap", 1f, b.foe.heavy ? 0.7f : 0.9f); Buzz(h, 0.8f, 90); Teach(Skill.Wrap); break;
                    case Hit.Shoot: sound.Play("fire", 0.7f, Pan(h), 1.3f); who.hands[h].ThrowLine(); Buzz(h, 0.6f, 22); break;
                    case Hit.Splat: At("attach", 0.55f, b.foe == null ? 1.05f : 1.2f + 0.3f * b.foe.Web); break; case Hit.Empty: sound.Play("miss", 0.6f, Pan(h), 1.4f); Buzz(h, 0.3f, 15); break; case Hit.Pin: At("zip", 0.9f, 0.8f); Buzz(0.6f, 70); break;
                    case Hit.Burst: At("cut", 0.8f, 0.8f); At("wrap", 0.8f, 0.7f); break;
                    case Hit.Lunge: sound.Play("swing", 0.6f, Pan(h), 0.8f); Buzz(0.3f, 60); Teach(Skill.Lock); break;
                    case Hit.Smash: sound.Play("heavy", 1f, 0f, 0.85f); sound.Play("whirl", 0.8f, 0f, 0.7f); Thump(-1, 1f); break;
                    case Hit.Ground: At("slam", 1f, 0.75f); At("heavy", 0.8f, 0.7f); Buzz(p, 200); break;
                    case Hit.Yank: sound.Play("zip", 0.7f, Pan(h), 1.15f); Buzz(h, 0.9f, 110); break;
                    case Hit.Dash: sound.Play("zip", 1f, 0f, 0.9f); Buzz(1f, 180); break;
                    case Hit.Slam: At("slam", 0.45f + 0.55f * p, 1.15f - 0.3f * p); Buzz(0.3f + 0.5f * p, 90); break;
                    case Hit.Shock: At("slam", 1f, 0.8f); Buzz(0.8f, 160); break;
                    case Hit.Cut: At("cut", 1f); if (h >= 0) { Buzz(h, 0.7f, 50); Say("Cut! Get away from the blade", 1.6f); } break;
                    case Hit.Stuck: At("attach", 1f, 0.8f); At("slam", 0.5f, 1.3f); break;
                    case Hit.Out: At("down", 0.9f); break;
                    case Hit.Caught: At("zip", 0.7f, 0.8f); break;
                }
            }
            fight.blows.Clear();
            // Danger beats everything else a hand could feel: the one nearest to it buzzes until it is over.
            for (int i = 0; i < 2; i++) if (fight.grip[i] != null && !fight.grip[i].beaten && _frame % 3 == 0) Buzz(i, fight.grip[i].Up ? 0.18f : 0.22f + 0.16f * Mathf.Sin(time * 13f), 35);          // they do not hang still
            for (int i = 0; i < 2; i++) { who.hands[i].lit = fight.spark > 0 ? 1f : fight.live[i]; if (fight.live[i] > 0f && _frame % 2 == 0) Buzz(i, 0.25f + 0.75f * fight.live[i], 30); if (fight.touch[i] != Tool.None && fight.held[i] == Tool.None && _frame % 5 == 0) Buzz(i, 0.35f, 20); }          // your hand is on something you carry
            Foe sneak = fight.foes.Find(q => (q.parry || fight.pure && q.unseen && q.Attacking && !q.landed) && fight.Hidden(q)); if (sneak != null) { int side = fight.SideOf(sneak) > 0 ? 1 : 0; if (_frame % 4 == 0) Buzz(side, 0.9f, 55); if (sneak != _sneak) { float off = G.Dist(sneak.Middle, player.pos + G.Up * 1.5f); sound.PlayAt("warn", sneak.Middle, 1f, off, 1.25f); sound.PlayAt("step", sneak.pos, 1f, off, 0.9f); sound.PlayAt("swing", sneak.Middle, 0.7f, off, 0.6f); } }          // from where they are
            _sneak = sneak; if (sneak != null) return;
            if (fight.threat == null) return;
            int near = G.Dist(who.World(_hand[0]), fight.threatAt) < G.Dist(who.World(_hand[1]), fight.threatAt) ? 0 : 1;
            if (_frame % 5 == 0) Buzz(near, 0.6f, 70);
        }
        /// Current: hard and quick, from one hand to the other.
        void Shocked(int n, float level) { for (int k = 0; k < n; k++) { int h = k % 2; After(k * 0.04f, () => Buzz(h, level, 26)); } }
        float _hurt; Foe _sneak;

        static string Beat(float t, float old) => old == 0f ? "Your first time here." : t < old ? "A new best, " + (old - t).ToString("0.00") + "s faster." : (t - old).ToString("0.00") + "s off your best.";

        void Finish()
        {
            Route r = run.route; float t = run.time, old = Best(r); int m = run.Medal();
            run = null; _fx.Show(null);
            if (auto) return;
            sound.Play("finish", 0.8f);
            bool best = old == 0f || t < old;
            if (best && keep) { PlayerPrefs.SetFloat(Board(r), t); PlayerPrefs.Save(); }
            OpenMenu(r.name, Beat(t, old), t, r, null, ("Your best", Sheet.Clock(best ? t : old), Sheet.Ink), ("Medal", m >= 0 ? Routes.Medals[m] : "bronze is " + r.medals[2] + "s", m >= 0 ? Sheet.Medal[m] : Sheet.Dim));
        }

        void Events()
        {
            for (int i = 0; i < 2; i++)
            {
                HandView hand = who.hands[i]; int h = i;
                for (int q = 0; q < 2; q++)
                {
                SwingLine l = q == 0 ? player.lines[i] : fight.lines[i]; LineView view = q == 0 ? _lines[i] : _ropes[i]; bool swing = q == 0;
                foreach (LineEvent e in l.events)
                    switch (e)
                    {
                        case LineEvent.Fire: sound.Play("fire", 0.85f, Pan(i)); hand.ThrowLine(); Buzz(i, 0.55f, 25); break;
                        case LineEvent.Miss: sound.Play("miss", 0.7f, Pan(i)); Buzz(i, 0.2f, 15); break;
                        case LineEvent.Attach:
                            view.Bite(l.target, l.normal);
                            hand.CatchLine(G.Norm(who.Rel(l.target) - hand.Palm));
                            sound.PlayAt("attach", l.target, 1f, G.Dist(l.target, player.pos)); sound.Play("wrap", 0.35f, Pan(i), 1.2f);
                            // The catch: a knock as it lands in your palm, a second as the fist closes.
                            Buzz(i, 0.95f, 40);
                            After(0.045f, () => sound.Play("grip", 0.9f, Pan(h))); After(0.11f, () => Buzz(h, 0.6f, 35));
                            if (!swing) break;
                            if (_lastHand == 1 - i) Teach(Skill.Other);
                            _lastHand = i; break;
                        case LineEvent.Wrap: sound.Play("wrap", 0.6f, Pan(i)); Buzz(i, 0.4f, 20); break;
                        case LineEvent.Release: sound.Play("release", 0.75f, Pan(i)); hand.ThrowLine(); if (swing && player.vel.y > 0f) Teach(Skill.Release); break;
                    }
                l.events.Clear();
                if (l.state == LineState.Attached)
                {
                    if (swing && l.reel > 8f) Teach(Skill.Reel);
                    // Feel the load: a buzz that grows with tension, coarser when the clutch slips.
                    if (l.taut && l.age > 0.2f && _frame % 2 == 0 && fight.threat == null) { float k = Mathf.Clamp01(l.tension / T.MAX_TENSION); Buzz(i, l.slip ? 0.7f : k * k * 0.42f, 30); }
                    if (l.slip && _frame % 6 == 0) sound.Play("slip", 0.35f, Pan(i));
                }
                }
                bool touch = player.handN[i] != Vector3.zero && !player.grabbing[i];
                if (touch && !_touching[i]) { Buzz(i, 0.35f, 18); sound.Play("step", 0.25f, Pan(i), 1.35f); }
                _touching[i] = touch;
            }
            foreach (Deed e in player.events)
                switch (e.type)
                {
                    case Did.Land: case Did.Bump:
                        float q = Mathf.Clamp(e.speed / 25f, 0.15f, 1f);
                        sound.Play(e.type == Did.Land ? "land" : "bump", 0.25f + q * 0.75f); Buzz(q, 70);
                        if (e.type == Did.Land && _rollT > 0f && e.speed > 5f) { _rollT = 0f; player.Roll(e.speed, Level(head.b)); if (_flips != 2) who.flip.Roll(); sound.Play("whirl", 0.6f, 0f, 0.8f); Buzz(0.6f, 260); fight.tempo.Gain(10f); Say("Roll", 1f); Teach(Skill.Roll); }
                        else if (e.speed > 6f) who.brace = 0.35f;
                        break;
                    case Did.Grab: sound.Play("grab", 0.8f, Pan(e.hand)); Buzz(e.hand, 0.6f, 30); break;
                    case Did.Throw: sound.Play("jump", 0.7f); Buzz(e.hand, 0.5f, 50); break;
                    case Did.Sling: sound.Play("zip", 1f, 0f, 0.85f); sound.Play("boost", 0.5f + 0.5f * e.speed); Buzz(1f, 220); Teach(Skill.Sling); break;
                    case Did.Run: sound.Play("wallstep", 1f); Buzz(e.hand, 0.5f, 40); Teach(Skill.Run); break;
                    case Did.Climb: sound.Play("wallstep", 1f); sound.Play("whirl", 0.5f, 0f, 0.7f); Buzz(0.8f, 90); Teach(Skill.Climbing); break;
                    case Did.FlyOut: sound.Play("boost", 0.9f); sound.Play("whirl", 0.6f, 0f, 0.7f); Buzz(0.9f, 160); _outT = 1.2f; break;
                    case Did.Haul: sound.Play("zip", 0.8f, Pan(e.hand), 1.15f); Buzz(e.hand, 1f, 110); Teach(Skill.Haul); break;
                    case Did.Kick: sound.Play("wallstep", 1f); sound.Play("jump", 0.8f, 0f, 1.1f); Buzz(0.7f, 60); Teach(Skill.Kickoff); break;
                    case Did.Tie: sound.Play("attach", 0.8f, Pan(e.hand)); sound.Play("wrap", 0.7f, Pan(e.hand), 0.9f); Buzz(e.hand, 0.7f, 60); Teach(Skill.Tie); break;
                    case Did.NoTie: sound.Play("miss", 0.6f, Pan(e.hand)); Buzz(e.hand, 0.2f, 20); if (!auto) Say("Point your other hand at a wall, then [leave]"); break;
                    case Did.Perch: sound.Play("grab", 0.6f, 0f, 0.85f); Buzz(0.35f, 40); Teach(Skill.Perch); break;
                    case Did.Slap: sound.Play("slap", Mathf.Clamp01(0.3f + e.speed * 0.12f), Pan(e.hand)); Buzz(e.hand, 0.8f, 45); break;
                    case Did.Vault: sound.Play("vault", 0.8f); Buzz(0.55f, 60); break;
                    case Did.Zip: sound.Play("zip", 0.95f, Pan(e.hand)); Buzz(e.hand, 1f, 160); Buzz(1 - e.hand, 0.35f, 60); Teach(Skill.Zip); break;
                    case Did.Boost: sound.Play("boost", 0.35f + 0.5f * e.speed); Buzz(0.3f, 90); break;
                    default: sound.Play("jump", 0.7f); Teach(Skill.Jump); break;
                }
            player.events.Clear();
            Blows();
            if (player.sling > 0.03f && _frame % 3 == 0) Buzz(0.15f + 0.6f * player.sling, 35);       // the further back, the harder it pulls
            for (int i = 0; i < 2; i++) if (player.grabbing[i] && G.Len(player.skid) > 3f && _frame % 4 == 0) Buzz(i, 0.25f, 25);
            if (who.body.stepped > 0f)
            {
                // Along a wall every foot slams into it, on the side the wall is.
                if (player.wallRun != Vector3.zero) { sound.Play("wallstep", 1f, Mathf.Clamp(G.Dot(player.wallRun, G.Cross(Level(head.b), G.Up)) * -0.35f, -0.35f, 0.35f)); Buzz(0.25f, 25); }
                else sound.Play("step", 0.45f * who.body.stepped);
                who.body.stepped = 0f;
            }
        }

        // --- everything you see ---------------------------------------------------------------------------------------------

        void Show(float dt, bool stop)
        {
            for (int i = 0; i < 2; i++) ctl[i].live &= from.focus || !from.headset;
            who.body.firstPerson = !outside;
            who.Update(stop ? Mathf.Min(dt, 0.02f) : dt, player, head, ctl, Paused);
            Vector3 eye = who.World(head.o); float speed = G.Len(player.vel);

            // The camera hangs in the rig, so a flip takes it round. From outside it follows on a boom instead.
            if (!outside) { if (_eye.parent != who.frame) _eye.SetParent(who.frame, false); U.PutLocal(_eye, head); }
            else
            {
                Basis look = Basis.Euler(_lookPitch * 0.8f - 0.10f, _lookYaw, 0); Vector3 mid = player.pos + G.Up * 1.35f + look.x * 0.45f, back = look.z; float far = 3.7f + speed * 0.03f;
                if (city.world.Raycast(mid, back, far + 0.3f)) far = Mathf.Max(0.6f, city.world.hitT - 0.3f);
                if (_eye.parent != _root) _eye.SetParent(_root, false);
                _outEye = mid + back * far; U.PutLocal(_eye, new Xform(look, _outEye)); eye = _outEye;
            }

            _sunlit = Mathf.Lerp(_sunlit, city.world.Raycast(eye, light.sun, 900f) ? 0f : 1f, G.Ease(dt, 9f));
            bool inRoom = eye.x > City.RoomLo.x && eye.x < City.RoomHi.x && eye.z > City.RoomLo.z && eye.z < City.RoomHi.z && eye.y > City.RoomLo.y - 0.2f && eye.y < City.RoomHi.y;
            _indoors = Mathf.Lerp(_indoors, inRoom ? 1f : 0f, G.Ease(dt, 5f));
            Shader.SetGlobalFloat("_Sunlit", _sunlit); Shader.SetGlobalFloat("_Indoors", _indoors);
            Shader.SetGlobalFloat("_Street", Mathf.Exp(-Mathf.Max(eye.y - 2f, 0f) * 0.10f));
            Shader.SetGlobalVector("_Clock", new Vector4(time % 2000f, 0, 0, 0));
            light.Update(dt);
            // The lighthouse burns once you have lit it; the ferry is on its way for as long as you are.
            bool story = lesson != null, lit = story ? lesson.Over || lesson.at >= Lesson.MAIN : _tutored; if (lit && !_lit && story) { sound.Play("heavy", 1f, 0f, 0.6f); sound.Play("boost", 1f, 0f, 0.7f); Buzz(1f, 500); }
            _lit = lit; _harbour.Update(stop ? 0f : dt, time, lit, story ? Mathf.Max(0f, 1f - lesson.at / (Lesson.MAIN - 1f)) : -1f);
            bool moved = Sight.Look(eye); _home.Update(eye);
            Vector3 ahead = who.WorldDir(outside ? Basis.Euler(_lookPitch, _lookYaw, 0).z * -1f : head.b.z * -1f);
            _traffic.Draw(eye, ahead); _fittings.Draw(eye, ahead, moved);

            for (int i = 0; i < 2; i++)
            {
                Ctl c = ctl[i]; SwingLine l = player.lines[i];
                _lines[i].Update(stop ? 0f : dt, l, who, i); _ropes[i].Update(stop ? 0f : dt, fight.lines[i], who, i); bool foe = fight.On && fight.pick[i] != null;
                _fx.Mark(i, !auto && !stop && c.live && (foe ? G.Dist(fight.pickAt[i], eye) > 2.1f : c.target.ok) && l.state == LineState.Idle && fight.lines[i].state == LineState.Idle && !player.grabbing[i] && time > 0.1f, foe ? fight.pickAt[i] : c.target.point, foe || c.target.assisted);
            }
            Friends(dt, eye); _webs.Update(); _crew.Update(stop ? 0f : dt, time, fight, eye, bout != null);
            sound.hum = 0f; foreach (Foe f in fight.foes) if (f.Flies && f.Up) sound.hum = Mathf.Max(sound.hum, 1f - G.Dist(f.pos, eye) / 25f);
            _fx.Wind(player.vel, speed);

            // Vignette closes with speed, hard acceleration and flips. Headset only.
            float want = from.headset ? (_vignette == 0 ? 0f : _vignette == 1 ? 0.55f : 1f) * Mathf.Clamp01(Mathf.Max(0f, speed - 15f) / 28f + G.Len(player.accel) / 260f + (_turning == 2 ? Mathf.Abs(from.pads[1].stick.x) * 0.5f : 0f)) : 0f;
            if (from.headset && !who.steady && _vignette > 0 && (who.flip.on || who.tilted)) want = Mathf.Max(want, (_vignette == 1 ? 0.8f : 1f) * (who.flip.on ? 1f : Mathf.Clamp01(who.turning / 4f)));
            _hurt = Mathf.Max(0f, _hurt - dt * 2.2f); want = Mathf.Max(want, _hurt * 0.75f);
            _narrow = Mathf.Lerp(_narrow, want, G.Ease(dt, who.flip.on || who.tilted ? 14f : 6f));
            if (_respawn != null)
            {
                _fade = Mathf.Min(1f, _fade + dt * 6f);
                if (_fade >= 1f) { Action f = _respawn; _respawn = null; f(); _hudNew = true; }
            }
            else if (!wait) _fade = Mathf.Max(0f, _fade - dt * 3f);
            _fx.Shade(_eye, _narrow, _fade);

            Readout(dt, stop, eye, speed);
            if (Paused) { MenuFrame(eye); menu.Tick(dt); }
            sound.roam = bout == null;                                                      // quiet until you swing. A fight brings its own
            sound.Update(dt, player, stop ? 0f : speed, eye.y + _indoors * 60f, stop);
        }

        /// The readouts trail your gaze a little, so they feel like objects and not stickers.
        void Readout(float dt, bool stop, Vector3 eye, float speed)
        {
            Basis view = outside ? Basis.Euler(_lookPitch * 0.8f - 0.10f, _lookYaw, 0) : head.b; Vector3 f = view.z * -1f; bool vr = from.headset;
            float turn = BodyView.Facing(view), tip = Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * 0.85f;
            bool top = _brawl > 0f && lesson == null;          // in a fight it hangs above them: the circles are on their chest
            Basis low = Basis.Euler(top ? tip + 0.34f : tip - (vr ? 0.44f : 0.36f) - (lesson != null && lesson.Fights ? vr ? 0.20f : 0.09f : 0f), turn, 0), side = Basis.Euler(tip - (vr ? 0.36f : 0.33f), turn + (vr ? 0.46f : 0.56f), 0);
            _hudTurn = _hudNew ? low : Basis.Slerp(_hudTurn, low, G.Ease(dt, 9f)); _mapTurn = _hudNew ? side : Basis.Slerp(_mapTurn, side, G.Ease(dt, 9f)); _hudNew = false;
            bool on = !stop && !auto;
            hud.sheet.Show(on && (lesson == null || lesson.Meters)); _brawl = fight.On && fight.near && fight.locked != null && G.Flat(fight.locked.Middle - eye) < 3.5f ? 1.5f : _brawl - dt; map.sheet.Show(on && _mapOn && lesson == null && _brawl <= 0f);          // not in front of whoever you are hitting
            card.sheet.Show(on && lesson != null);
            float off = vr ? 1.5f : 1.25f;
            // The readouts stay upright while you go round, but not while a wall is the floor.
            Basis up = outside ? Basis.Identity : who.lean; void Hang(Transform t, Basis b, float far) { b = up * b; U.PutLocal(t, new Xform(b, eye + b.z * -far)); }
            Hang(hud.sheet.root, _hudTurn, off); Hang(map.sheet.root, _mapTurn, off);
            // The tutorial hangs above where you look, so whoever you hit stays in view.
            if (lesson != null) { Hang(card.sheet.root, Basis.Euler(Mathf.Asin(Mathf.Clamp(-_hudTurn.z.y, -1f, 1f)) + (vr ? 0.82f : 0.70f), BodyView.Facing(_hudTurn), 0), 1.9f); card.Put(lesson, vr); }
            if (lesson != null)          // and beside it somebody who shows you
            {
                Xform c = new Xform(Basis.Euler(0, BodyView.Facing(_hudTurn), 0), Vector3.zero); Vector3 at = U.Pos(card.sheet.root.localPosition); _coach ??= new Coach(_root); float near = lesson.Fights ? 0.6f : 1f;          // in front of whoever comes up to you
                _coach.Update(dt, new Xform(c.b * new Basis(G.Up, -0.55f), eye + (at + c.b.x * -0.74f + G.Up * -0.30f - eye) * near), near, lesson.Now, on && !lesson.Over && !lesson.used && !lesson.busy && !card.title);
            }
            else if (_coach != null) { _coach.Gone(); _coach = null; }
            _noteT -= dt; _hudT -= dt;
            if (map.sheet.Shown) map.Draw(eye, Level(view), run, city, _friends, fight.foes, bout == null ? crime : null, time);
            if (_hudT > 0f || !hud.sheet.Shown) return;
            _hudT = 0.09f;
            float dist = run != null && run.Gate(0, out Vector3 g) ? G.Dist(_chest, g) : 0f;
            hud.Put(speed, run, _noteT > 0f ? _note : "", dist, who.flip.inRow, fight, bout);
        }

        void MenuFrame(Vector3 eye)
        {
            Transform t = menu.sheet.root; Vector3 at = _lobby ? city.board.pos : eye + _menuAt + G.Up * -0.05f;
            t.localPosition = U.Pos(at); t.localRotation = U.Rot(new Basis(G.Up, _lobby ? city.board.yaw : BodyView.Facing(new Basis(G.Up, Mathf.Atan2(-_menuAt.x, -_menuAt.z))))); t.localScale = Vector3.one * (_lobby ? 2.75f : 1f);
            if (from.headset)
            {
                int hand = -1; Vector3 hit = Vector3.zero;
                for (int i = 0; i < 2; i++)
                {
                    Ctl c = ctl[i]; Vector3 o = U.Pos(who.World(c.from)), d = U.Pos(who.WorldDir(c.aim)); bool on = menu.Trace(o, d, out Vector3 p) && c.live;
                    _fx.Laser(i, on || (_lobby && c.live), o, on ? t.position + t.rotation * p : o + d * 6f);      // by the sign you always see where you point
                    if (on && (hand < 0 || c.down)) { hand = i; hit = p; }
                }
                if (menu.Point(hand >= 0, hit)) { sound.Play("click", 0.4f); Buzz(hand, 0.25f, 12); }
                bool down = hand >= 0 && ctl[hand].down;
                if (down && !_click) Press();
                _click = down;
            }
            else
            {
                bool on = menu.Trace(from.rayFrom, from.rayDir, out Vector3 p);
                if (menu.Point(on, p)) sound.Play("click", 0.4f);
                if (from.click && !_click) Press();
                _click = from.click;
            }
        }
    }
}
