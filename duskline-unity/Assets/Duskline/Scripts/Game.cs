using System;
using System.Collections.Generic;
using UnityEngine;

namespace Duskline
{
    /// One controller as the headset reports it, in Unity's tracking space.
    public struct Pad
    {
        public bool live, aims, a, b, menu, thumb;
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
        public Vector2 mouse, walk;                     // moved this frame, degrees; WASD
        public bool left, right, reel, space, menu, view, click;
        public Vector3 rayFrom, rayDir = Vector3.forward;   // under the pointer, for the menu
    }

    /// Duskline itself: steps the swing physics and moves everything you see, hear and feel.
    /// Knows nothing about headsets or keyboards; Main feeds it.
    public class Game
    {
        static readonly string[] Hints = { "Walk out to the balcony and jump: press A", "Point up at a building and hold TRIGGER", "Swing down, then LET GO on the way up", "Now the other hand. Chain them.", "Hold GRIP mid-swing to reel in for speed", "Press A in the air to flip", "Yank your arm back to launch yourself" };
        static readonly string[] DeskHints = { "Walk out to the balcony (WASD) and jump: SPACE", "Look up at a building and hold LEFT MOUSE", "Swing down, then LET GO on the way up", "Now RIGHT MOUSE. Chain them.", "Hold SHIFT mid-swing to reel in for speed", "SPACE in the air flips, WASD picks which way", "M: routes and settings.  V: see yourself" };
        static readonly string[] Vignettes = { "off", "low", "high" }, Flips = { "full", "legs only", "off" };
        static readonly string[] FlipNames = { "Front flip", "Back flip", "Side flip", "Side flip" };

        public readonly City city; public readonly Swinger player; public readonly Daylight light; public readonly Actor who; public readonly Sound sound;
        public readonly Menu menu; public readonly Hud hud; public readonly MiniMap map;
        public readonly Ctl[] ctl = { new Ctl(), new Ctl() };
        public readonly Controls input = new Controls();
        public readonly Inputs from;
        public Run run;
        public bool auto, outside, keep = true;         // autopilot; seen from behind (PC); write settings to disk
        public Action<int, float, float> buzz;          // hand, strength 0..1, milliseconds
        public Action quit;
        public Xform head = new Xform(Basis.Identity, new Vector3(0, 1.65f, 0));
        public float yaw, time;

        // Settings
        int _vignette = 1, _flips; bool _smooth, _assist = true, _mapOn = true; string _day = "dusk";

        readonly Camera _cam; readonly Transform _root, _eye;
        readonly LineView[] _lines = new LineView[2]; readonly Fx _fx; readonly Traffic _traffic; readonly Fittings _fittings; readonly HomeView _home;
        readonly List<(float, Action)> _later = new List<(float, Action)>();
        Bot _bot; string _note = ""; float _noteT;
        int _hint, _start, _frame, _lastHand = -1; bool _hinted;
        float _fade = 1f, _narrow, _sunlit = 1f, _indoors, _hudT; Action _respawn;
        Vector3 _chest, _menuAt; bool _menuKey, _viewKey, _click, _turned, _tilted, _jumped, _hudNew = true, _placed;
        Basis _hudTurn = Basis.Identity, _mapTurn = Basis.Identity;
        float _lookYaw, _lookPitch, _lift, _stand = 1.65f; float _outYaw; readonly bool[] _touching = new bool[2];

        public Game(Transform root, Camera cam, Inputs inputs)
        {
            _root = root; _cam = cam; _eye = cam.transform; from = inputs;
            Load();
            Shader.SetGlobalFloat("_Rooms", 1f); Shader.SetGlobalFloat("_Sunlit", 1f); Shader.SetGlobalFloat("_Street", 0f); Shader.SetGlobalFloat("_Indoors", 0f);
            city = new City(); player = new Swinger(city.world);
            light = new Daylight(city); light.SetTime(_day, true);
            RenderSettings.skybox = Looks.Sky();
            CityMesh.Build(city, root);
            _home = new HomeView(city, root);
            _traffic = new Traffic(city.world.movers, root); _fittings = new Fittings(city);
            who = new Actor(root); who.steady = _flips == 1;
            _eye.SetParent(who.frame, false);
            for (int i = 0; i < 2; i++) _lines[i] = new LineView(i, root);
            _fx = new Fx(root);
            hud = new Hud(root); map = new MiniMap(root, city, light); menu = new Menu(root);
            sound = new Sound(_eye, root) { music = _music };
            GoTo(0);
        }
        bool _music = true;

        // --- saved things ---------------------------------------------------------------------------------------------

        void Load()
        {
            _vignette = PlayerPrefs.GetInt("vignette", 1); _flips = PlayerPrefs.GetInt("flips", 0); _smooth = PlayerPrefs.GetInt("smooth", 0) == 1; _assist = PlayerPrefs.GetInt("assist", 1) == 1;
            _mapOn = PlayerPrefs.GetInt("map", 1) == 1; _music = PlayerPrefs.GetInt("music", 1) == 1; _hinted = PlayerPrefs.GetInt("hinted", 0) == 1;
            _day = PlayerPrefs.GetString("time", "dusk"); if (Array.IndexOf(Daylight.Names, _day) < 0) _day = "dusk";
        }

        void Save()
        {
            if (auto || !keep) return;
            PlayerPrefs.SetInt("vignette", _vignette); PlayerPrefs.SetInt("flips", _flips); PlayerPrefs.SetInt("smooth", _smooth ? 1 : 0); PlayerPrefs.SetInt("assist", _assist ? 1 : 0);
            PlayerPrefs.SetInt("map", _mapOn ? 1 : 0); PlayerPrefs.SetInt("music", _music ? 1 : 0); PlayerPrefs.SetInt("hinted", _hinted ? 1 : 0); PlayerPrefs.SetString("time", _day);
            PlayerPrefs.Save();
        }

        static float Best(Route r) => PlayerPrefs.GetFloat("best " + r.id, 0f);

        // --- small helpers --------------------------------------------------------------------------------------------

        public void Say(string s, float sec = 2.4f) { _note = s; _noteT = sec; }
        void After(float sec, Action what) => _later.Add((time + sec, what));
        void Buzz(int i, float level, float ms) { if (from.focus) buzz?.Invoke(i, Mathf.Clamp01(level), ms); }
        void Buzz(float level, float ms) { Buzz(0, level, ms); Buzz(1, level, ms); }
        static float Pan(int hand) => hand == 0 ? -0.4f : 0.4f;

        void Teach(int n)
        {
            if (_hinted || auto || n < _hint) return;
            if (n > _hint && !(_hint == 0 && n == 1)) return;       // in order, though you may leave home any way you like
            _hint = n + 1;
            if (_hint >= Hints.Length) { _hinted = true; Save(); }
        }

        /// Fade out, do it in the dark, fade in.
        void Dark(Action what) { if (_respawn == null) _respawn = what; }

        /// Stand at a start: 0 is home, the others are where routes begin.
        void GoTo(int k)
        {
            _start = k; City.Start s = city.starts[k];
            if (from.headset) { float by = s.yaw - BodyView.Facing(head.b); Spin(by); yaw += by; }
            _lookYaw = s.yaw; _lookPitch = 0.02f; _outYaw = s.yaw;
            player.Teleport(new Vector3(s.pos.x - head.o.x, s.pos.y + 0.02f, s.pos.z - head.o.z));
            who.flip.Cancel(); who.body.Reset(); who.body.yaw = s.yaw;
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
            if (run != null) run = new Run(run.route);
            _fx.Show(run);
            GoTo(_start);
        }

        void StartRoute(Route r)
        {
            CloseMenu();
            Dark(() => { run = new Run(r); GoTo(r.start); _fx.Show(run); Say(r.name + ": jump when you are ready", 4f); });
        }

        void GoHome() { CloseMenu(); Dark(() => { run = null; _fx.Show(null); GoTo(0); }); }

        // --- menu -----------------------------------------------------------------------------------------------------

        public bool Paused => menu.sheet.Shown && _menuAt != Vector3.zero;

        public void OpenMenu(string title = "", params (string, Color)[] lines)
        {
            menu.title = title != "" ? title : "Duskline"; menu.lines.Clear(); menu.items.Clear(); menu.hover = -1;
            if (title != "") menu.lines.AddRange(lines);
            else if (from.headset) { menu.lines.Add(("Trigger: throw a line.  Grip: reel in, or hold on to anything.  A: jump, and flip in the air.", Sheet.Dim)); menu.lines.Add(("Yank your arm back to launch.  Let go on the upswing.  Push off walls, climb over ledges.", Sheet.Dim)); }
            else { menu.lines.Add(("Mouse buttons: throw a line.  Shift: reel in.  Space: jump, and flip in the air.", Sheet.Dim)); menu.lines.Add(("WASD: run and steer.  V: see yourself from outside.  Let go on the upswing.", Sheet.Dim)); }
            for (int i = 0; i < Routes.All.Length; i++)
            {
                Route r = Routes.All[i]; float t = Best(r); int m = -1; for (int k = 0; k < 3; k++) if (t > 0f && m < 0 && t <= r.medals[k]) m = k;
                menu.items.Add(new Menu.Item { at = new Rect(56, 222 + i * 112, 560, 100), label = r.name, sub = r.note, value = t > 0f ? Sheet.Clock(t) : "gold " + r.medals[0] + "s", tint = m >= 0 ? Sheet.Medal[m] : Sheet.Dim, act = () => StartRoute(r) });
            }
            menu.items.Add(new Menu.Item { at = new Rect(56, 558, 560, 100), label = "Home", sub = "Your apartment, and the whole island to roam", act = GoHome });
            menu.items.Add(new Menu.Item { at = new Rect(56, 754, 560, 90), label = title != "" ? "Keep swinging" : "Resume", main = true, act = CloseMenu });
            int row = 0;
            void Opt(string label, string value, Action act) { menu.items.Add(new Menu.Item { at = new Rect(644, 222 + row++ * 78, 440, 68), label = label, value = value, act = () => { act(); Save(); OpenMenu(title, lines); } }); }
            Opt("Time of day", _day, () => { _day = Daylight.Names[(Array.IndexOf(Daylight.Names, _day) + 1) % Daylight.Names.Length]; light.SetTime(_day); });
            Opt("Flips", Flips[_flips], () => { _flips = (_flips + 1) % 3; who.steady = _flips == 1; });
            Opt("Vignette", Vignettes[_vignette], () => _vignette = (_vignette + 1) % 3);
            Opt("Turning", _smooth ? "smooth" : "snap", () => _smooth = !_smooth);
            Opt("Swing assist", _assist ? "on" : "raw", () => _assist = !_assist);
            Opt("Map", _mapOn ? "on" : "off", () => _mapOn = !_mapOn);
            Opt("Music", _music ? "on" : "off", () => { _music = !_music; sound.music = _music; });
            if (from.headset) menu.items.Add(new Menu.Item { at = new Rect(644, 222 + row++ * 78, 214, 68), label = "Set height", act = () => { Measure(); CloseMenu(); Say("Standing height set"); } });
            menu.items.Add(new Menu.Item { at = new Rect(from.headset ? 870 : 644, from.headset ? 222 + (row - 1) * 78 : 222 + row * 78, from.headset ? 214 : 440, 68), label = "Quit", act = () => quit?.Invoke() });
            menu.items.Add(new Menu.Item { at = new Rect(56, 670, 560, 72), label = run != null ? "Restart " + run.route.name : "Back to the last start", act = () => { CloseMenu(); Dark(Again); } });
            menu.Draw();
            if (Paused) return;
            _menuAt = Level(head.b) * (from.headset ? 1.7f : 1.25f);
            menu.sheet.Show(true);
        }

        public void CloseMenu()
        {
            menu.sheet.Show(false); _menuAt = Vector3.zero;
            for (int i = 0; i < 2; i++) { _fx.Laser(i, false); ctl[i].armed = false; }              // the click that closed the menu is not a shot
        }

        void Press() { if (menu.hover < 0) return; sound.Play("click"); menu.items[menu.hover].act(); }

        static Vector3 Level(in Basis b) { float a = BodyView.Facing(b); return new Vector3(-Mathf.Sin(a), 0, -Mathf.Cos(a)); }

        // --- headset --------------------------------------------------------------------------------------------------

        /// You are standing straight (or sitting): this is how tall you are.
        public void Measure()
        {
            float raw = from.headPos.y;
            if (raw < 1.30f) { _stand = 1.62f; _lift = _stand - raw; } else { _stand = Mathf.Min(raw, 2.1f); _lift = 0f; }
        }

        /// The first good look at you: which way you face, how tall you are.
        public void Greet() { Measure(); Dark(() => { Measure(); Again(); }); }

        /// Rig space from tracking space.
        Xform Track(Vector3 p, Quaternion q) { Xform x = U.From(p + Vector3.up * _lift, q); var r = new Basis(G.Up, yaw); return new Xform(r * x.b, r * x.o); }

        /// The very latest head pose, just before drawing.
        public void LateHead(Vector3 p, Quaternion q)
        {
            if (!from.headset) return;
            Xform h = Track(p, q);
            U.PutLocal(_eye, h);
        }

        void ReadHeadset(float dt)
        {
            head = Track(from.headPos, from.headRot);
            if (head.o.y > _stand + 0.02f && player.grounded) _stand = Mathf.Min(2.1f, _stand + (head.o.y - _stand) * G.Ease(dt, 0.8f));
            input.move = Vector3.zero; input.jump = false;
            bool key = false; Vector2 stick = Vector2.zero; var r = new Basis(G.Up, yaw);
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
                input.jump |= p.a; key |= p.b || p.menu;
            }
            if (key && !_menuKey) { if (Paused) CloseMenu(); else OpenMenu(); }
            _menuKey = key;
            // Turning pivots on your head, not on the middle of the room.
            float by = 0f, side = Mathf.Abs(stick.x), tilt = Mathf.Abs(stick.y);
            if (side < tilt) side = 0f;
            if (!_smooth) { if (side > 0.65f && !_turned) { by = -Mathf.Sign(stick.x) * Mathf.PI / 6f; _turned = true; } else if (side < 0.35f) _turned = false; }
            else if (side > 0.15f) by = -stick.x * 2.1f * dt;
            if (by != 0f)
            {
                Vector3 old = head.o, was = player.pos + old;
                Spin(by); yaw += by;
                player.pos += new Vector3(old.x - head.o.x, 0, old.z - head.o.z);
                who.body.Spin(by, was, player.pos + head.o);
                _hudTurn = new Basis(G.Up, by) * _hudTurn; _mapTurn = new Basis(G.Up, by) * _mapTurn;
            }
            // Right stick up or down flips you forwards or back.
            if (tilt > 0.7f && Mathf.Abs(stick.x) < 0.5f) { if (!_tilted) TryFlip(stick.y > 0f ? FlipKind.Front : FlipKind.Back); _tilted = true; } else if (tilt < 0.4f) _tilted = false;
        }

        // --- mouse and keyboard -----------------------------------------------------------------------------------------

        void ReadDesk(float dt)
        {
            bool stop = Paused;
            if (!stop && !auto) { _lookYaw -= from.mouse.x * Mathf.Deg2Rad; _lookPitch = Mathf.Clamp(_lookPitch + from.mouse.y * Mathf.Deg2Rad, -1.45f, 1.45f); }
            _stand = 1.65f; head = Desk.Head(_lookPitch, _lookYaw, _stand);
            float body = outside ? _outYaw : _lookYaw;
            if (outside) { float v = G.Flat(player.vel - player.groundVel); if (v > 1.5f) _outYaw = G.LerpAngle(_outYaw, Mathf.Atan2(-(player.vel.x - player.groundVel.x), -(player.vel.z - player.groundVel.z)), G.Ease(dt, 7f)); head = Desk.Head(0f, _outYaw, _stand); }
            for (int i = 0; i < 2; i++)
            {
                Ctl c = ctl[i];
                Desk.Pose(c, i, dt, time, player, head, body, who, outside);
                Basis look = Basis.Euler(_lookPitch, _lookYaw, 0); c.aim = look.z * -1f; c.from = outside ? _outEye - player.pos : head.o;
                if (auto) continue;
                bool held = !stop && (i == 0 ? from.left : from.right);
                c.trigger = held ? 1f : 0f; c.squeeze = held && from.reel ? 1f : 0f;
            }
            if (from.menu && !_menuKey) { if (Paused) CloseMenu(); else OpenMenu(); }
            _menuKey = from.menu;
            if (from.view && !_viewKey && !stop) { outside = !outside; _outYaw = who.body.yaw; }
            _viewKey = from.view;
            if (auto) return;
            input.move = new Basis(G.Up, _lookYaw) * G.Limit(new Vector3(from.walk.x, 0, -from.walk.y), 1f);
            input.jump = from.space;
        }
        Vector3 _outEye;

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

        public void TryFlip(FlipKind k)
        {
            if (_flips == 2 || Paused || _respawn != null) return;
            if (!who.flip.Start(k, player, player.pos.y - city.world.FloorBelow(player.pos + G.Up))) return;
            sound.Play("whirl", 0.55f); Buzz(0.25f, 60);
            Teach(5);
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
            time += dt; _frame++;
            for (int i = _later.Count - 1; i >= 0; i--) if (time >= _later[i].Item1) { Action what = _later[i].Item2; _later.RemoveAt(i); what(); }
            if (from.headset) ReadHeadset(dt); else ReadDesk(dt);

            bool stop = Paused || !from.focus, dark = _respawn != null;
            input.head = head.o; input.look = Level(head.b); input.assist = _assist;
            who.stand = _stand; who.Place(player, head.o);
            for (int i = 0; i < 2; i++)
            {
                Ctl c = ctl[i]; HandInput h = input.hands[i]; HandView hand = who.hands[i]; SwingLine line = player.lines[i];
                h.pos = c.grip * hand.Side(HandView.PALM); h.tip = c.grip * hand.Side(HandView.TIPS); h.vel = c.vel;
                if (auto) continue;
                c.down = c.trigger > (c.down ? 0.25f : 0.45f);
                if (stop) { c.armed = false; h.reel = false; h.fire = h.fire && line.state != LineState.Idle && c.down; continue; }      // a pause does not drop your line
                if (!c.down) c.armed = true;
                // Aim help is a cone of rays: look with one hand per frame unless that hand is pulling the trigger.
                if (line.state == LineState.Idle && ((_frame + i) % 2 == 0 || (c.down && !h.fire)))
                    c.target = SwingLine.Find(city.world, who.World(from.headset ? h.pos : c.from), who.WorldDir(c.aim), _assist);
                h.target = c.target; h.fire = c.down && (c.armed || h.fire); h.reel = c.squeeze > 0.5f;
            }
            if (auto) Autopilot(dt);

            if (!stop && !dark)
            {
                bool hop = input.jump && !_jumped, air = !player.grounded && !player.Holding;
                city.world.movers.Step(dt, player.pos);
                player.Step(dt, input);
                if (hop && air) TryFlip(Way());
                if (who.flip.Step(dt, player)) { int n = who.flip.inRow; if (!auto) Say(n > 1 ? FlipNames[(int)who.flip.kind] + " ×" + n : FlipNames[(int)who.flip.kind], 1.3f); }
            }
            _jumped = input.jump;
            if (player.pos.y < -3.6f && !dark) { Say("Fished out"); sound.Play("splash", 0.9f); Buzz(0.8f, 200); Dark(Again); }

            Events();
            Vector3 chest = player.pos + new Vector3(head.o.x, 1.2f, head.o.z);
            if (_start == 0 && player.airTime > 0.5f && player.pos.y < City.FLOOR + 3f) Teach(0);
            if (run != null && !stop && !dark)
                switch (run.Update(dt, _chest, chest, city.starts[run.route.start].pos))
                {
                    case RunEvent.Gate: sound.Play("gate" + run.next % 5, 0.6f); Buzz(0.5f, 40); _fx.Show(run); break;
                    case RunEvent.Finish: Finish(); break;
                }
            _chest = chest;
            Show(dt, stop);
        }

        void Finish()
        {
            Route r = run.route; float t = run.time, old = Best(r); int m = run.Medal();
            run = null; _fx.Show(null);
            if (auto) return;
            sound.Play("finish", 0.8f);
            bool best = old == 0f || t < old;
            if (best && keep) { PlayerPrefs.SetFloat("best " + r.id, t); PlayerPrefs.Save(); }
            (string, Color) a = m >= 0 ? (char.ToUpper(Routes.Medals[m][0]) + Routes.Medals[m].Substring(1) + " medal", Sheet.Medal[m]) : ("Bronze is " + r.medals[2] + "s. You were " + (t - r.medals[2]).ToString("0.00") + "s off.", Sheet.Dim);
            (string, Color) b = (old == 0f ? "First time on the board" : best ? "New best, " + (old - t).ToString("0.00") + "s faster" : "Your best is " + Sheet.Clock(old), Sheet.Dim);
            OpenMenu(r.name + "  " + Sheet.Clock(t), a, b);
        }

        void Events()
        {
            for (int i = 0; i < 2; i++)
            {
                SwingLine l = player.lines[i]; HandView hand = who.hands[i]; int h = i;
                foreach (LineEvent e in l.events)
                    switch (e)
                    {
                        case LineEvent.Fire: sound.Play("fire", 0.85f, Pan(i)); hand.ThrowLine(); Buzz(i, 0.55f, 25); break;
                        case LineEvent.Miss: sound.Play("miss", 0.7f, Pan(i)); Buzz(i, 0.2f, 15); break;
                        case LineEvent.Attach:
                            _lines[i].Bite(l.target, l.normal);
                            hand.CatchLine(G.Norm(who.Rel(l.target) - hand.Palm));
                            sound.PlayAt("attach", l.target, 1f, G.Dist(l.target, player.pos)); sound.Play("wrap", 0.35f, Pan(i), 1.2f);
                            // The catch: a knock as it lands in your palm, a second as the fist closes.
                            Buzz(i, 0.95f, 40);
                            After(0.045f, () => sound.Play("grip", 0.9f, Pan(h))); After(0.11f, () => Buzz(h, 0.6f, 35));
                            Teach(1); if (_lastHand == 1 - i) Teach(3);
                            _lastHand = i; break;
                        case LineEvent.Wrap: sound.Play("wrap", 0.6f, Pan(i)); Buzz(i, 0.4f, 20); break;
                        case LineEvent.Release: sound.Play("release", 0.75f, Pan(i)); hand.ThrowLine(); if (player.vel.y > 0f) Teach(2); break;
                    }
                l.events.Clear();
                if (l.state == LineState.Attached)
                {
                    if (l.reel > 8f) Teach(4);
                    if (l.yank > 1f) Teach(6);
                    // Feel the load: a buzz that grows with tension, coarser when the clutch slips.
                    if (l.taut && l.age > 0.2f && _frame % 2 == 0) { float k = Mathf.Clamp01(l.tension / T.MAX_TENSION); Buzz(i, l.slip ? 0.7f : k * k * 0.42f, 30); }
                    if (l.slip && _frame % 6 == 0) sound.Play("slip", 0.35f, Pan(i));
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
                        if (e.speed > 6f) who.brace = 0.35f;
                        break;
                    case Did.Grab: sound.Play("grab", 0.8f, Pan(e.hand)); Buzz(e.hand, 0.6f, 30); break;
                    case Did.Throw: sound.Play("jump", 0.7f); Buzz(e.hand, 0.5f, 50); break;
                    case Did.Slap: sound.Play("slap", Mathf.Clamp01(0.3f + e.speed * 0.12f), Pan(e.hand)); Buzz(e.hand, 0.8f, 45); break;
                    case Did.Vault: sound.Play("vault", 0.8f); Buzz(0.55f, 60); break;
                    case Did.Boost: sound.Play("boost", 0.35f + 0.5f * e.speed); Buzz(0.3f, 90); break;
                    default: sound.Play("jump", 0.7f); break;
                }
            player.events.Clear();
            if (who.body.stepped > 0f) { sound.Play("step", 0.45f * who.body.stepped); who.body.stepped = 0f; }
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
            bool moved = Sight.Look(eye); _home.Update(eye);
            Vector3 ahead = who.WorldDir(outside ? Basis.Euler(_lookPitch, _lookYaw, 0).z * -1f : head.b.z * -1f);
            _traffic.Draw(eye, ahead); _fittings.Draw(eye, ahead, moved);

            for (int i = 0; i < 2; i++)
            {
                Ctl c = ctl[i]; SwingLine l = player.lines[i];
                _lines[i].Update(stop ? 0f : dt, l, who, i);
                _fx.Mark(i, !auto && !stop && c.live && c.target.ok && l.state == LineState.Idle && !player.grabbing[i] && time > 0.1f, c.target.point, c.target.assisted);
            }
            _fx.Wind(player.vel, speed);

            // Vignette closes with speed, hard acceleration and flips. Headset only.
            float want = from.headset ? (_vignette == 0 ? 0f : _vignette == 1 ? 0.55f : 1f) * Mathf.Clamp01((speed - 9f) / 34f + G.Len(player.accel) / 260f) : 0f;
            if (from.headset && who.flip.on && !who.steady && _vignette > 0) want = Mathf.Max(want, _vignette == 1 ? 0.8f : 1f);
            _narrow = Mathf.Lerp(_narrow, want, G.Ease(dt, who.flip.on ? 14f : 6f));
            if (_respawn != null)
            {
                _fade = Mathf.Min(1f, _fade + dt * 6f);
                if (_fade >= 1f) { Action f = _respawn; _respawn = null; f(); _hudNew = true; }
            }
            else _fade = Mathf.Max(0f, _fade - dt * 3f);
            _fx.Shade(_eye, _narrow, _fade);

            Readout(dt, stop, eye, speed);
            if (Paused) MenuFrame(eye);
            sound.Update(dt, player, stop ? 0f : speed, eye.y + _indoors * 60f, stop);
        }

        /// The readouts trail your gaze a little, so they feel like objects and not stickers.
        void Readout(float dt, bool stop, Vector3 eye, float speed)
        {
            Basis view = outside ? Basis.Euler(_lookPitch * 0.8f - 0.10f, _lookYaw, 0) : head.b; Vector3 f = view.z * -1f; bool vr = from.headset;
            float turn = BodyView.Facing(view), tip = Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * 0.85f;
            Basis low = Basis.Euler(tip - (vr ? 0.44f : 0.36f), turn, 0), side = Basis.Euler(tip - (vr ? 0.36f : 0.33f), turn + (vr ? 0.46f : 0.56f), 0);
            _hudTurn = _hudNew ? low : Basis.Slerp(_hudTurn, low, G.Ease(dt, 9f)); _mapTurn = _hudNew ? side : Basis.Slerp(_mapTurn, side, G.Ease(dt, 9f)); _hudNew = false;
            bool on = !stop && !auto;
            hud.sheet.Show(on); map.sheet.Show(on && _mapOn);
            float off = vr ? 1.5f : 1.25f;
            // The readouts stay upright while you go round.
            U.PutLocal(hud.sheet.root, new Xform(_hudTurn, eye + _hudTurn.z * -off)); U.PutLocal(map.sheet.root, new Xform(_mapTurn, eye + _mapTurn.z * -off));
            _noteT -= dt; _hudT -= dt;
            if (map.sheet.Shown) map.Draw(eye, Level(view), run, city);
            if (_hudT > 0f || !hud.sheet.Shown) return;
            _hudT = 0.09f;
            string tip_ = _hinted || run != null ? "" : (vr ? Hints : DeskHints)[_hint];
            float dist = run != null && run.Gate(0, out Vector3 g) ? G.Dist(_chest, g) : 0f;
            hud.Put(speed, run, _noteT > 0f ? _note : tip_, _noteT > 0f, dist, who.flip.inRow);
        }

        void MenuFrame(Vector3 eye)
        {
            Transform t = menu.sheet.root; Vector3 at = eye + _menuAt + G.Up * -0.05f;
            t.localPosition = U.Pos(at); t.localRotation = U.Rot(new Basis(G.Up, BodyView.Facing(new Basis(G.Up, Mathf.Atan2(-_menuAt.x, -_menuAt.z)))));
            if (from.headset)
            {
                int hand = -1; Vector3 hit = Vector3.zero;
                for (int i = 0; i < 2; i++)
                {
                    Ctl c = ctl[i]; Vector3 o = U.Pos(who.World(c.from)), d = U.Pos(who.WorldDir(c.aim)); bool on = menu.Trace(o, d, out Vector3 p) && c.live;
                    _fx.Laser(i, on, o, t.position + t.rotation * p);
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
