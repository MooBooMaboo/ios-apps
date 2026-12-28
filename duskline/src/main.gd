extends Node3D
## Duskline. Reads the headset (or a mouse and keyboard on a PC), steps the swing physics, and
## moves everything you see, hear and feel.

const HINTS: Array[String] = ["Point up at a building and hold TRIGGER", "Swing down, then LET GO on the way up", "Now the other hand. Chain them.", "Hold GRIP mid-swing to reel in for speed", "Yank your arm back to launch yourself"]
const HINTS_PC: Array[String] = ["Look up at a building and hold LEFT MOUSE", "Swing down, then LET GO on the way up", "Now RIGHT MOUSE. Chain them.", "Hold SHIFT mid-swing to reel in for speed", "M opens routes and settings"]

class Ctl:
	var grip := Transform3D()              ## relative to the rig origin, world axes
	var aim := Vector3.FORWARD
	var from := Vector3.ZERO
	var vel := Vector3.ZERO
	var trigger := 0.0
	var squeeze := 0.0
	var thumb := true                      ## resting on the buttons
	var was := Vector3.ZERO
	var live := false
	var seen := false
	var down := false
	var armed := false
	var target := []
	var pose_age := 9.0
	var rotor := 0.0

var xr: OpenXRInterface
var auto := false                          ## the autopilot flies (films and tests)
var keep := true                           ## write settings and best times to disk
var city := City.new()
var player := Swinger.new(city.world)
var input := Swinger.Controls.new()
var run: Routes.Run
var hands: Array[HandView] = [HandView.new(0), HandView.new(1)]
var ctl: Array[Ctl] = [Ctl.new(), Ctl.new()]
var menu := Panel3.Menu.new()
var hud := Panel3.Hud.new()
var sound := Sound.new()
var head := Vector3(0, 1.65, 0)
var head_basis := Basis()
var yaw := 0.0
var settings := {vignette = 1, turn = "snap", assist = true, music = true, time = "dusk"}
var best := {}

var light := Daylight.new(city)

var _rig := XROrigin3D.new()
var _cam := XRCamera3D.new()
var _pads: Array[XRController3D] = []
var _aims: Array[XRController3D] = []
var _lines: Array[LineView] = [LineView.new(0), LineView.new(1)]
var _marks: Array[MeshInstance3D] = [Fx.marker(0), Fx.marker(1)]
var _lasers: Array[MeshInstance3D] = [Fx.laser(0), Fx.laser(1)]
var _gates := Fx.Gates.new()
var _wind := Fx.wind()
var _shade := Fx.shade()
var _bot: Bot
var _later: Array = []
var _note := ""
var _note_t := 0.0
var _hint := 0
var _hinted := false
var _fade := 1.0
var _respawn := Callable()
var _pad := 0
var _chest := Vector3.ZERO
var _last_hand := -1
var _brace := 0.0
var _narrow := 0.0
var _sunlit := 1.0
var _hud_basis := Basis()
var _hud_t := 0.0
var _hud_new := true
var _menu_at := Vector3.ZERO
var _menu_key := false
var _click := false
var _turned := false
var _focus := true
var _greeted := false
var _frame := 0
var _time := 0.0
var _rate := 0.0
var _owed := 0.0
var _slow := 0
var _count := 0
var _look := Vector2.ZERO                  ## PC: yaw, pitch


func _ready() -> void:
	_load()
	var we := WorldEnvironment.new()
	we.environment = Looks.environment()
	add_child(we)
	add_child(light)
	light.set_time(settings.time, true)
	add_child(CityMesh.new(city, light.shadow_texture()))
	_cam.near = 0.04; _cam.far = 4500.0; _cam.fov = 78.0
	_rig.add_child(_cam)
	add_child(_rig)
	_cam.add_child(_shade)
	for i in 2:
		for pose: StringName in [&"grip", &"aim"]:
			var c := XRController3D.new()
			c.tracker = [&"left_hand", &"right_hand"][i]
			c.pose = pose
			_rig.add_child(c)
			(_pads if pose == &"grip" else _aims).append(c)
		for n: Node3D in [hands[i], _lines[i], _marks[i], _lasers[i]]: add_child(n)
	for n: Node in [_gates, _wind, hud, menu, sound]: add_child(n)
	sound.music = settings.music

	xr = XRServer.find_interface("OpenXR")
	if xr and xr.is_initialized():
		get_viewport().use_xr = true
		xr.session_begun.connect(_session)
		xr.session_focussed.connect(func() -> void: _focus = true)
		xr.session_visible.connect(func() -> void: _focus = false)
		xr.pose_recentered.connect(func() -> void: _hud_new = true)
	else: xr = null
	_place(0)
	_warm()


## The headset is up: pick the best refresh rate and ask for full clocks.
func _session() -> void:
	var rates: Array = xr.get_available_display_refresh_rates()
	var pick := 0.0
	for r: float in rates: if r <= 91.0: pick = maxf(pick, r)
	_set_rate(pick if pick > 0.0 else 72.0)
	xr.set_cpu_level(OpenXRInterface.PERF_SETTINGS_LEVEL_SUSTAINED_HIGH)
	xr.set_gpu_level(OpenXRInterface.PERF_SETTINGS_LEVEL_SUSTAINED_HIGH)
	if not _greeted: after(0.4, func() -> void: _go(_again))      # by now we know which way you face
	_greeted = true                                               # putting the headset back on is not a restart


func _set_rate(r: float) -> void:
	_rate = r
	xr.display_refresh_rate = r
	Engine.physics_ticks_per_second = roundi(r)


## Draw everything once behind the opening fade, so no shader compiles mid-swing.
func _warm() -> void:
	for i in 2:
		_marks[i].visible = true; _lasers[i].visible = true
	menu.visible = true
	await get_tree().process_frame
	await get_tree().process_frame
	if _menu_at == Vector3.ZERO: menu.visible = false
	for m in _lasers: m.visible = false


# --- saved things -----------------------------------------------------------------------------

func _load() -> void:
	var f := ConfigFile.new()
	if f.load("user://duskline.cfg") != OK: return
	for k: String in settings: settings[k] = f.get_value("settings", k, settings[k])
	for r: Dictionary in Routes.ALL: if f.has_section_key("best", r.id): best[r.id] = float(f.get_value("best", r.id))
	_hinted = f.get_value("seen", "hints", false)


func _save() -> void:
	if auto or not keep: return
	var f := ConfigFile.new()
	for k: String in settings: f.set_value("settings", k, settings[k])
	for k: String in best: f.set_value("best", k, best[k])
	f.set_value("seen", "hints", _hinted)
	f.save("user://duskline.cfg")


# --- small helpers ------------------------------------------------------------------------------

func say(s: String, sec := 2.4) -> void:
	_note = s; _note_t = sec


func after(sec: float, what: Callable) -> void:
	_later.append([_time + sec, what])


func buzz(i: int, level: float, ms: float) -> void:
	if xr and _focus: _pads[i].trigger_haptic_pulse("haptic", 0.0, clampf(level, 0.0, 1.0), ms / 1000.0, 0.0)


func _teach(n: int) -> void:
	if _hinted or auto or _hint != n: return
	_hint += 1
	if _hint >= HINTS.size():
		_hinted = true
		_save()


## Fade out, do it in the dark, fade in.
func _go(what: Callable) -> void:
	if not _respawn.is_valid(): _respawn = what


func _place(pad: int) -> void:
	_pad = pad
	var turn := -yaw
	yaw = -atan2(head_basis.z.x, head_basis.z.z) + yaw if xr else 0.0          # you start facing the avenue
	turn += yaw
	_spin(turn)
	var p := city.pads[pad]
	player.teleport(Vector3(p.x - head.x, p.y, p.z - head.z))
	_look = Vector2(0, 0.02)
	_chest = p + Vector3(0, 1.2, 0)


func _spin(by: float) -> void:
	var r := Basis(Vector3.UP, by)
	head = r * head; head_basis = r * head_basis
	for c in ctl:
		c.grip = Transform3D(r) * c.grip
		c.from = r * c.from; c.aim = r * c.aim; c.vel = r * c.vel


func start_route(r: Dictionary) -> void:
	close_menu()
	_go(func() -> void:
		run = Routes.Run.new(r)
		_place(r.pad)
		_gates.show_run(run)
		say("%s: jump when you are ready" % r.name, 4.0))


func free_roam() -> void:
	close_menu()
	_go(func() -> void:
		run = null
		_gates.show_run(null)
		_place(_pad))


func _again() -> void:
	if run: run = Routes.Run.new(run.route)
	_gates.show_run(run)
	_place(_pad)


# --- menu --------------------------------------------------------------------------------------------

func open_menu(title := "", lines := []) -> void:
	var items: Array[Dictionary] = []
	for i in Routes.ALL.size():
		var r: Dictionary = Routes.ALL[i]
		var t: float = best.get(r.id, 0.0)
		var m := -1
		for k in 3: if t > 0.0 and m < 0 and t <= r.medals[k]: m = k
		items.append({rect = Rect2(56, 230 + i * 108, 560, 96), label = r.name, sub = r.note, value = Panel3.clock(t) if t > 0.0 else "gold %ds" % r.medals[0], color = Panel3.MEDAL[m] if m >= 0 else Panel3.DIM, act = start_route.bind(r)})
	items.append({rect = Rect2(56, 554, 560, 96), label = "Free roam", sub = "The whole island, no clock", act = free_roam})
	items.append({rect = Rect2(56, 676, 560, 72), label = "Keep flying" if title else "Resume", primary = true, act = close_menu})
	var again := open_menu.bind(title, lines)
	var opt := func(i: int, label: String, value: String, act: Callable) -> void:
		items.append({rect = Rect2(644, 230 + i * 76, 420, 66), label = label, value = value, act = act})
	opt.call(0, "Time of day", settings.time, func() -> void: settings.time = Daylight.NAMES[(Daylight.NAMES.find(settings.time) + 1) % 5]; light.set_time(settings.time); _save(); again.call())
	opt.call(1, "Vignette", ["off", "low", "high"][settings.vignette], func() -> void: settings.vignette = (settings.vignette + 1) % 3; _save(); again.call())
	opt.call(2, "Turning", settings.turn, func() -> void: settings.turn = "smooth" if settings.turn == "snap" else "snap"; _save(); again.call())
	opt.call(3, "Swing assist", "on" if settings.assist else "raw", func() -> void: settings.assist = not settings.assist; _save(); again.call())
	opt.call(4, "Music", "on" if settings.music else "off", func() -> void: settings.music = not settings.music; sound.music = settings.music; _save(); again.call())
	opt.call(5, "Back to pad", "", func() -> void: close_menu(); _go(_again))
	opt.call(6, "Quit", "", func() -> void: get_tree().quit())
	menu.fill(title if title else "Duskline", lines if title else [["Trigger: throw a line.  Grip: reel in, or hold a wall.", Panel3.DIM], ["Yank your arm back to launch.  A jumps.  Let go on the upswing.", Panel3.DIM]], items)
	if menu.visible and _menu_at != Vector3.ZERO: return
	var f := Vector3(-head_basis.z.x, 0, -head_basis.z.z).normalized()
	_menu_at = f * (1.7 if xr else 1.25)
	menu.visible = true
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE


func close_menu() -> void:
	menu.visible = false
	_menu_at = Vector3.ZERO
	for i in 2:
		_lasers[i].visible = false
		ctl[i].armed = false                              # the click that closed the menu is not a shot


func paused() -> bool:
	return menu.visible and _menu_at != Vector3.ZERO


func _press() -> void:
	if menu.hover < 0: return
	sound.play(&"click")
	menu.items[menu.hover].act.call()


# --- headset ----------------------------------------------------------------------------------------------

func _read_headset(dt: float) -> void:
	var r := Basis(Vector3.UP, yaw)
	head = r * _cam.position
	head_basis = r * _cam.basis.orthonormalized()
	input.move = Vector3.ZERO
	input.jump = false
	var key := false
	var stick := 0.0
	for i in 2:
		var c := ctl[i]
		var p := _pads[i]
		c.live = p.get_has_tracking_data()
		if not c.live:
			c.trigger = 0.0; c.squeeze = 0.0; c.vel = Vector3.ZERO; c.seen = false
			continue
		var g := p.transform.orthonormalized()
		# Arm speed at the fist, in play space, so turning the rig never counts as a yank.
		var at := g * hands[i].side_of(HandView.PALM)
		if c.seen:
			var v := (at - c.was) / maxf(dt, 1e-3)
			if v.length() < 14.0: c.vel = c.vel.lerp(r * v, 0.65)
		c.was = at; c.seen = true
		c.grip = Transform3D(r) * g
		var a := _aims[i]
		var ray := a.transform if a.get_has_tracking_data() else p.transform
		c.aim = (r * -ray.basis.z).normalized()
		c.from = r * ray.origin
		c.trigger = p.get_float("trigger"); c.squeeze = p.get_float("grip")
		c.thumb = p.is_button_pressed("ax_touch") or p.is_button_pressed("by_touch") or p.is_button_pressed("primary_touch")
		var s := p.get_vector2("primary")
		if i == 0:
			if s.length() > 0.14:
				var f := Vector3(-head_basis.z.x, 0, -head_basis.z.z).normalized()
				input.move = (f * s.y + Vector3(-f.z, 0, f.x) * s.x).limit_length(1.0)
		else: stick = s.x
		if p.is_button_pressed("ax_button"): input.jump = true
		if p.is_button_pressed("by_button") or p.is_button_pressed("menu_button"): key = true
	if key and not _menu_key:
		if paused(): close_menu()
		else: open_menu()
	_menu_key = key
	# Turning pivots on your head, not on the middle of the room.
	var by := 0.0
	if settings.turn == "snap":
		if absf(stick) > 0.65 and not _turned: by = -signf(stick) * PI / 6.0; _turned = true
		elif absf(stick) < 0.35: _turned = false
	elif absf(stick) > 0.15: by = -stick * 2.1 * dt
	if by != 0.0:
		var old := head
		_spin(by)
		yaw += by
		player.pos += Vector3(old.x - head.x, 0, old.z - head.z)


# --- mouse and keyboard -------------------------------------------------------------------------------------

func _unhandled_input(e: InputEvent) -> void:
	if xr or auto: return
	if e is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		_look.x -= e.relative.x * 0.0023
		_look.y = clampf(_look.y - e.relative.y * 0.0023, -1.45, 1.45)
	elif e is InputEventMouseButton and e.pressed:
		if paused(): _press()
		else: Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	elif e is InputEventKey and e.pressed and not e.echo and e.keycode in [KEY_M, KEY_TAB, KEY_ESCAPE]:
		if paused(): close_menu()
		else: open_menu()


## Fingers along fwd, back of the hand towards up.
func _orient(i: int, fwd: Vector3, up: Vector3) -> Basis:
	var y := -fwd
	var x := (up - y * up.dot(y)).normalized() * (1.0 if i else -1.0)
	return Basis(x, y, x.cross(y))


func _read_desk(dt: float) -> void:
	head = Vector3(0, 1.65, 0)
	head_basis = Basis.from_euler(Vector3(_look.y, _look.x, 0))
	var flat := Basis(Vector3.UP, _look.x)
	for i in 2:
		var c := ctl[i]
		var s := 1.0 if i else -1.0
		var line := player.lines[i]
		var out := line.state != SwingLine.IDLE
		var at := head + head_basis * Vector3(0.24 * s, -0.24, -0.50) + Vector3(0, sin(_time * 1.7 + i * 2.0) * 0.006, 0)
		var fwd := (head_basis * Vector3(-0.22 * s, 0.35, -1.0)).normalized()
		if out:
			var p := line.pivot() if line.state == SwingLine.ATTACHED else line.target
			var d := (p - player.pos - head).normalized()
			at = head + flat * Vector3(0.22 * s, -0.18, -0.14) + d * 0.48
			fwd = d
		var want := Transform3D(_orient(i, fwd, flat * Vector3(0.5 * s, 0.75, 0.45)), at)
		var k := 1.0 - exp(-dt * (16.0 if out else 11.0)) if c.seen else 1.0
		c.grip = Transform3D(Basis(c.grip.basis.get_rotation_quaternion().slerp(want.basis.get_rotation_quaternion(), k)), c.grip.origin.lerp(want.origin, k))
		c.seen = true; c.live = true; c.vel = Vector3.ZERO
		c.aim = -head_basis.z; c.from = head
		if auto: continue
		var held := Input.is_mouse_button_pressed(MOUSE_BUTTON_RIGHT if i else MOUSE_BUTTON_LEFT)
		c.trigger = 1.0 if held else 0.0
		c.squeeze = 1.0 if held and (Input.is_key_pressed(KEY_SHIFT) or Input.is_key_pressed(KEY_E)) else 0.0
	if auto: return
	var m := Vector2(Input.is_key_pressed(KEY_D) as int - (Input.is_key_pressed(KEY_A) as int), Input.is_key_pressed(KEY_S) as int - (Input.is_key_pressed(KEY_W) as int))
	input.move = flat * Vector3(m.x, 0, m.y).limit_length(1.0)
	input.jump = Input.is_key_pressed(KEY_SPACE)


func _autopilot(dt: float) -> void:
	if _bot == null: _bot = Bot.new(city.world)
	if run == null: run = Routes.Run.new(Routes.ALL[0]); _gates.show_run(run)
	var g: Variant = run.gate()
	_bot.drive(dt, player, input, g if g != null else run.route.gates[0], run.gate(1))
	for i in 2: ctl[i].trigger = 1.0 if input.hands[i].fire else 0.0; ctl[i].squeeze = 1.0 if input.hands[i].reel else 0.0
	var v := player.vel
	var k := 1.0 - exp(-dt * 1.8)
	if Vector2(v.x, v.z).length() > 4.0: _look.x = lerp_angle(_look.x, atan2(-v.x, -v.z), k)
	_look.y = lerpf(_look.y, clampf(v.y * 0.012, -0.22, 0.25) + 0.06, k)


# --- frame ------------------------------------------------------------------------------------------------------

func _process(delta: float) -> void:
	var dt := clampf(delta, 0.001, 0.05)
	if xr and _rate > 0.0: dt = _even(delta)
	tick(dt)


## The display shows frames at an exact beat; the measured delta wobbles around it. Stepping by whole
## beats keeps the city from shivering at speed.
func _even(delta: float) -> float:
	var beat := 1.0 / _rate
	_owed = clampf(_owed + delta, 0.0, 0.1)
	var n := clampi(roundi(_owed / beat), 1, 4)
	_owed -= n * beat
	_count += 1
	if delta > beat * 1.5: _slow += 1
	if _count >= 700:                                     # cannot hold it? Settle lower, for good.
		if _slow > 70 and _time > 12.0:
			if _rate > 73.0: _set_rate(72.0)
			else: RenderingServer.global_shader_parameter_set("rooms", 0.0)
		_count = 0; _slow = 0
	return n * beat


func tick(dt: float) -> void:
	_time += dt
	_frame += 1
	for i in range(_later.size() - 1, -1, -1):
		if _time >= _later[i][0]:
			var what: Callable = _later[i][1]
			_later.remove_at(i)
			what.call()
	if xr: _read_headset(dt)
	else: _read_desk(dt)

	var stop := paused() or not _focus
	input.head = head
	input.look = Vector3(-head_basis.z.x, 0, -head_basis.z.z).normalized()
	input.assist = settings.assist
	for i in 2:
		var c := ctl[i]
		var h := input.hands[i]
		h.pos = c.grip * hands[i].side_of(HandView.PALM)
		h.vel = c.vel
		if auto: continue
		c.down = c.trigger > (0.25 if c.down else 0.45)
		if stop:
			c.armed = false
			h.reel = false
			h.fire = h.fire and player.lines[i].state != SwingLine.IDLE and c.down      # a pause does not drop your line
			continue
		if not c.down: c.armed = true
		# Aim help is a cone of rays: look with one hand per frame unless that hand is pulling the trigger.
		if player.lines[i].state == SwingLine.IDLE and ((_frame + i) % 2 == 0 or (c.down and not h.fire)):
			c.target = SwingLine.pick(city.world, player.pos + (h.pos if xr else c.from), c.aim, settings.assist)
		h.target = c.target
		h.fire = c.down and (c.armed or h.fire)
		h.reel = c.squeeze > 0.5
	if auto: _autopilot(dt)

	if not stop and not _respawn.is_valid(): player.step(dt, input)
	if player.pos.y < -3.6 and not _respawn.is_valid():
		say("Fished out")
		_go(_again)

	_events(dt)
	var chest := player.pos + Vector3(head.x, 1.2, head.z)
	if run and not stop and not _respawn.is_valid():
		match run.update(dt, _chest, chest, city.pads[run.route.pad]):
			&"gate":
				sound.play(StringName("gate%d" % (run.next % 5)), 0.6)
				buzz(0, 0.5, 40); buzz(1, 0.5, 40)
				_gates.show_run(run)
			&"finish": _finish()
	_chest = chest
	_show(dt, stop)


func _finish() -> void:
	var r := run.route
	var t := run.time
	var m := run.medal()
	var old: float = best.get(r.id, 0.0)
	run = null
	_gates.show_run(null)
	if auto: return
	sound.play(&"finish", 0.8)
	if old == 0.0 or t < old:
		best[r.id] = t
		_save()
	var lines := [["%s medal" % String(Routes.MEDALS[m]).capitalize(), Panel3.MEDAL[m]] if m >= 0 else ["Bronze is %ds. You were %.2fs off." % [r.medals[2], t - r.medals[2]], Panel3.DIM]]
	lines.append([("First time on the board" if old == 0.0 else "New best, %.2fs faster" % (old - t)) if old == 0.0 or t < old else "Your best is " + Panel3.clock(old), Panel3.DIM])
	open_menu("%s  %s" % [r.name, Panel3.clock(t)], lines)


func _events(dt: float) -> void:
	_brace -= dt
	for i in 2:
		var l := player.lines[i]
		for e in l.events:
			sound.play(e, 0.8 if e != &"wrap" else 0.6)
			match e:
				&"fire":
					hands[i].throw_line()
					buzz(i, 0.55, 25)
				&"attach":
					_lines[i].bite(l.target, l.normal)
					hands[i].catch_line((l.target - hands[i].palm()).normalized())
					# The catch: a knock as it lands in your palm, a second as the fist closes.
					buzz(i, 0.95, 40)
					after(0.045, sound.play.bind(&"grip", 0.9))
					after(0.11, buzz.bind(i, 0.6, 35))
					_teach(0)
					if _last_hand == 1 - i: _teach(2)
					_last_hand = i
				&"wrap": buzz(i, 0.4, 20)
				&"release":
					hands[i].throw_line()
					if player.vel.y > 0.0: _teach(1)
		l.events.clear()
		if l.state == SwingLine.ATTACHED:
			if l.reel > 8.0: _teach(3)
			if l.yank > 1.0: _teach(4)
			# Feel the load: a buzz that grows with tension, coarser when the clutch slips.
			if l.taut and l.age > 0.2 and _frame % 2 == 0:
				var k := clampf(l.tension / T.MAX_TENSION, 0.0, 1.0)
				buzz(i, 0.7 if l.slip else k * k * 0.42, 30)
	for e in player.events:
		match e.type:
			&"land", &"bump":
				var k := clampf(e.speed / 25.0, 0.15, 1.0)
				sound.play(e.type, 0.25 + k * 0.9)
				buzz(0, k, 70); buzz(1, k, 70)
				if e.speed > 6.0: _brace = 0.35
			&"grab": sound.play(&"grab", 0.8); buzz(e.hand, 0.6, 30)
			&"boost": sound.play(&"boost", 0.35 + 0.5 * e.q); buzz(0, 0.3, 90); buzz(1, 0.3, 90)
			_: sound.play(&"jump", 0.7)
	player.events.clear()


# --- everything you see --------------------------------------------------------------------------------------------

func _pose(i: int) -> StringName:
	var c := ctl[i]
	var l := player.lines[i]
	if l.state == SwingLine.FLYING: return &"splay"
	if l.state == SwingLine.ATTACHED: return &"squeeze" if l.reel > 2.0 or l.yank > 0.5 else &"hold"
	if player.grabbing[i]: return &"cling"
	if hands[i].pose == &"splay" and c.pose_age < 0.16: return &"splay"          # let go with an open hand
	if paused(): return &"aim"
	if _brace > 0.0: return &"brace"
	if c.squeeze > 0.7: return &"squeeze" if c.thumb else &"thumbs_up"
	if not player.grounded and player.air_time > 0.8 and c.target.is_empty(): return &"glide"
	if not c.target.is_empty() and c.aim.y > 0.12 and not player.grounded: return &"aim"
	return &"rest" if player.air_time < 1.6 else &"glide"


func _show(dt: float, stop: bool) -> void:
	_rig.transform = Transform3D(Basis(Vector3.UP, yaw if xr else 0.0), player.pos)
	if not xr: _cam.transform = Transform3D(head_basis, head)
	var eye := player.pos + head
	var speed := player.vel.length()
	var gust := clampf((speed - 12.0) / 30.0, 0.0, 1.0)

	_sunlit = lerpf(_sunlit, 0.0 if city.world.raycast(eye, light.sun, 900.0) else 1.0, 1.0 - exp(-dt * 9.0))
	RenderingServer.global_shader_parameter_set("sunlit", _sunlit)
	RenderingServer.global_shader_parameter_set("street", exp(-maxf(eye.y - 2.0, 0.0) * 0.10))

	light.update(dt)
	var head_at := Transform3D(head_basis, eye)
	for i in 2:
		var c := ctl[i]
		var l := player.lines[i]
		var hand := hands[i]
		hand.visible = c.live and (_focus or not xr)
		c.pose_age += dt
		var p := _pose(i)
		if p != hand.pose and (c.pose_age > 0.14 or p in [&"splay", &"hold", &"cling", &"brace"]):
			hand.set_pose(p)
			c.pose_age = 0.0
		var spin := 0.0
		if l.state == SwingLine.FLYING: spin = -95.0
		elif l.state == SwingLine.ATTACHED: spin = l.reel * 4.0 + l.yank * 14.0 - (40.0 if l.slip else 0.0)
		c.rotor = lerpf(c.rotor, spin, 1.0 - exp(-dt * (30.0 if absf(spin) > absf(c.rotor) else 3.5)))
		hand.rotor_speed = c.rotor
		var at := Transform3D(c.grip.basis, player.pos + c.grip.origin)
		hand.update(dt, at, c.trigger, c.squeeze, gust, l.state == SwingLine.ATTACHED, clampf(l.tension / T.MAX_TENSION, 0.0, 1.0))
		hand.reach_from(head_at, dt)
		_lines[i].update(dt, l, hand)
		var m := _marks[i]
		m.visible = not auto and not stop and not c.target.is_empty() and l.state == SwingLine.IDLE and not player.grabbing[i] and _time > 0.1
		if m.visible:
			m.position = c.target[0]
			(m.material_override as ShaderMaterial).set_shader_parameter("solid", 0.25 if c.target[2] else 1.0)
	var wm := _wind.material_override as ShaderMaterial
	_wind.visible = speed > 14.0
	wm.set_shader_parameter("vel", player.vel)
	wm.set_shader_parameter("level", clampf((speed - 14.0) / 26.0, 0.0, 1.0))

	# Vignette closes with speed and hard acceleration. Headset only.
	var want: float = ([0.0, 0.55, 1.0][settings.vignette] if xr else 0.0) * clampf((speed - 9.0) / 34.0 + player.accel.length() / 260.0, 0.0, 1.0)
	_narrow = lerpf(_narrow, want, 1.0 - exp(-dt * 6.0))
	if _respawn.is_valid():
		_fade = minf(1.0, _fade + dt * 6.0)
		if _fade >= 1.0:
			var f := _respawn
			_respawn = Callable()
			f.call()
			_hud_new = true
	else: _fade = maxf(0.0, _fade - dt * 3.0)
	var sm := _shade.material_override as ShaderMaterial
	sm.set_shader_parameter("narrow", _narrow); sm.set_shader_parameter("fade", _fade)
	_shade.visible = _fade > 0.0 or _narrow > 0.01

	_readout(dt, stop, eye, speed)
	if paused(): _menu_frame(eye)
	sound.update(dt, 0.0 if stop else speed, eye.y, player.lines, player.wall_near)


## Trails your gaze a little, so it feels like an object and not a sticker.
func _readout(dt: float, stop: bool, eye: Vector3, speed: float) -> void:
	var f := -head_basis.z
	var want := Basis.from_euler(Vector3(asin(clampf(f.y, -1.0, 1.0)) * 0.85 - 0.44, atan2(-f.x, -f.z), 0))
	_hud_basis = want if _hud_new else Basis(_hud_basis.get_rotation_quaternion().slerp(want.get_rotation_quaternion(), 1.0 - exp(-dt * 9.0)))
	_hud_new = false
	hud.visible = not stop and not auto
	hud.transform = Transform3D(_hud_basis, eye + _hud_basis * Vector3(0, 0, -1.5 if xr else -1.25))
	_note_t -= dt
	_hud_t -= dt
	if _hud_t > 0.0 or not hud.visible: return
	_hud_t = 0.09
	var note := _note if _note_t > 0.0 else ""
	var tip := "" if _hinted or run else (HINTS if xr else HINTS_PC)[_hint]
	var g: Variant = run.gate() if run else null
	hud.put(speed, run, note if note else tip, note != "", _chest.distance_to(g) if g != null else 0.0)


func _menu_frame(eye: Vector3) -> void:
	menu.position = eye + _menu_at + Vector3(0, -0.05, 0)
	menu.look_at(eye, Vector3.UP, true)
	var who := -1
	var at: Variant = null
	if xr:
		for i in 2:
			var c := ctl[i]
			_lasers[i].visible = false
			if not c.live: continue
			var o := player.pos + c.from
			var p: Variant = menu.trace(o, c.aim)
			if p == null: continue
			var end := menu.global_transform * (p as Vector3)
			_lasers[i].visible = true
			_lasers[i].transform = Transform3D(Basis(Quaternion(Vector3.UP, (end - o).normalized())) * Basis.from_scale(Vector3(1, o.distance_to(end), 1)), (o + end) / 2.0)
			if at == null or c.down: at = p; who = i
		if menu.point(at): sound.play(&"click", 0.4); buzz(who, 0.25, 12)
		var down := who >= 0 and ctl[who].down
		if down and not _click: _press()
		_click = down
	else:
		var m := get_viewport().get_mouse_position()
		if menu.point(menu.trace(_cam.project_ray_origin(m), _cam.project_ray_normal(m))): sound.play(&"click", 0.4)
