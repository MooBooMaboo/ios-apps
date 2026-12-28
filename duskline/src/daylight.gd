class_name Daylight
extends Node
## Time of day: four hand-tuned skies, soft changes between them, a slow cycle through all four, and
## the shadow map that follows the sun.

const NAMES: Array[String] = ["dawn", "day", "dusk", "night", "cycle"]
const HOLD := 75.0                  ## cycle: seconds spent at each time
const MAP := Vector2i(608, 714)     ## 1.5 m per texel
const STRIPS := 17                  ## the map redraws in slices so no frame pays for all of it

static func _v(x: float, y: float, z: float) -> Vector3: return Vector3(x, y, z)

static var TIMES := {
	dawn = {
		sun_dir = _v(-0.42, 0.20, 0.885).normalized(), sun_col = _v(1.75, 0.98, 0.58), disc_col = _v(5.0, 3.6, 2.2), halo_col = _v(1.0, 0.62, 0.36),
		far_col = _v(0.50, 0.42, 0.56), near_col = _v(1.10, 0.68, 0.44), mid_far = _v(0.30, 0.33, 0.56), mid_near = _v(0.62, 0.50, 0.58), top_col = _v(0.085, 0.145, 0.36),
		amb_low = _v(0.30, 0.25, 0.30), amb_high = _v(0.42, 0.45, 0.66), warm_col = _v(0.22, 0.14, 0.12), cloud_dark = _v(0.42, 0.36, 0.50), cloud_lit = _v(1.30, 0.80, 0.62), night = Vector4(0.45, 0.50, 0.10, 1.9)},
	day = {
		sun_dir = _v(0.40, 0.84, -0.42).normalized(), sun_col = _v(2.10, 1.85, 1.50), disc_col = _v(7.0, 6.6, 6.0), halo_col = _v(0.55, 0.50, 0.42),
		far_col = _v(0.50, 0.66, 0.86), near_col = _v(0.66, 0.77, 0.90), mid_far = _v(0.26, 0.47, 0.82), mid_near = _v(0.38, 0.57, 0.86), top_col = _v(0.085, 0.225, 0.56),
		amb_low = _v(0.80, 0.75, 0.72), amb_high = _v(0.90, 1.00, 1.18), warm_col = _v(0.10, 0.09, 0.07), cloud_dark = _v(0.66, 0.72, 0.82), cloud_lit = _v(1.35, 1.30, 1.25), night = Vector4(0.0, 0.07, 0.0, 0.95)},
	dusk = {
		sun_dir = _v(0.0992, 0.0843, -0.9915).normalized(), sun_col = _v(1.45, 0.54, 0.22), disc_col = _v(5.0, 2.8, 1.3), halo_col = _v(1.30, 0.50, 0.18),
		far_col = _v(0.200, 0.105, 0.215), near_col = _v(1.05, 0.40, 0.175), mid_far = _v(0.085, 0.060, 0.170), mid_near = _v(0.330, 0.120, 0.220), top_col = _v(0.018, 0.020, 0.072),
		amb_low = _v(0.230, 0.150, 0.210), amb_high = _v(0.350, 0.325, 0.470), warm_col = _v(0.460, 0.170, 0.140), cloud_dark = _v(0.130, 0.080, 0.170), cloud_lit = _v(1.10, 0.40, 0.27), night = Vector4(1.0, 1.0, 0.6, 1.0)},
	night = {
		sun_dir = _v(-0.45, 0.52, -0.73).normalized(), sun_col = _v(0.30, 0.40, 0.68), disc_col = _v(1.6, 1.7, 1.9), halo_col = _v(0.10, 0.13, 0.22),
		far_col = _v(0.150, 0.095, 0.145), near_col = _v(0.180, 0.130, 0.190), mid_far = _v(0.040, 0.050, 0.120), mid_near = _v(0.060, 0.075, 0.165), top_col = _v(0.010, 0.016, 0.050),
		amb_low = _v(0.235, 0.170, 0.225), amb_high = _v(0.215, 0.260, 0.460), warm_col = _v(0.045, 0.030, 0.045), cloud_dark = _v(0.045, 0.045, 0.085), cloud_lit = _v(0.22, 0.24, 0.36), night = Vector4(1.25, 1.18, 1.3, 0.9)},
}

var choice := "dusk"
var sun: Vector3 = TIMES.dusk.sun_dir
var _from: Dictionary = TIMES.dusk
var _to: Dictionary = TIMES.dusk
var _now := {}
var _k := 1.0
var _length := 2.6
var _held := 0.0
var _step := 2                      ## cycle: index of the time we are at
var _view := SubViewport.new()
var _slate := Control.new()
var _bake := ShaderMaterial.new()
var _strip := STRIPS                ## next slice to draw; STRIPS = up to date


func _init(city: City) -> void:
	# Height map: roofs only. Things that hang in the air (bridges, cranes) cast nothing.
	var parts: Array = city.parts.filter(func(p: City.Part) -> bool: return p.style <= City.PLAIN and p.hi.y - p.lo.y > 2.5 and (p.lo.y < 1.0 or p.lo.y > 20.0) and p.hi.x - p.lo.x != 26.8)
	parts.sort_custom(func(a: City.Part, b: City.Part) -> bool: return a.hi.y < b.hi.y)
	var img := Image.create(912, 1072, false, Image.FORMAT_R8)
	for p: City.Part in parts:
		var a := Vector2i(roundi(p.lo.x) + 456, roundi(p.lo.z) + 536)
		img.fill_rect(Rect2i(a, Vector2i(roundi(p.hi.x) + 456, roundi(p.hi.z) + 536) - a), Color(p.hi.y / 300.0, 0, 0))
	_bake.shader = load("res://shaders/shadow_bake.gdshader")
	_bake.set_shader_parameter("heights", ImageTexture.create_from_image(img))
	_view.size = MAP
	_view.disable_3d = true
	_view.render_target_clear_mode = SubViewport.CLEAR_MODE_NEVER
	_view.render_target_update_mode = SubViewport.UPDATE_DISABLED
	_slate.size = MAP
	_slate.material = _bake
	_slate.draw.connect(func() -> void:
		var h := float(MAP.y) / STRIPS
		var n := STRIPS if _strip < 0 else 1
		var at := maxi(_strip, 0)
		_slate.draw_texture_rect_region(_blank, Rect2(0, at * h, MAP.x, h * n), Rect2(0, float(at) / STRIPS, 1, float(n) / STRIPS)))
	_view.add_child(_slate)
	add_child(_view)


var _blank := ImageTexture.create_from_image(Image.create(1, 1, false, Image.FORMAT_RGB8))


func shadow_texture() -> Texture2D:
	return _view.get_texture()


## Pick a time by name. now = no fade.
func set_time(what: String, now := false) -> void:
	choice = what
	_held = 0.0
	if what == "cycle":
		what = NAMES[_step]
	else: _step = NAMES.find(what)
	_go(TIMES[what], 0.0 if now else 2.6)


func _go(to: Dictionary, seconds: float) -> void:
	_from = _now.duplicate() if _now else to
	_to = to
	_length = seconds
	_k = 0.0 if seconds > 0.0 else 1.0
	if seconds == 0.0:
		_swing_sun(to.sun_dir)
		_strip = -1                                          # draw it all at once
	_apply()


func _swing_sun(d: Vector3) -> void:
	sun = d
	_bake.set_shader_parameter("toward", d)
	_strip = 0


func update(dt: float) -> void:
	if _strip < STRIPS:
		_slate.queue_redraw()
		_view.render_target_update_mode = SubViewport.UPDATE_ONCE
		_drawn = _strip
	if _drawn != -2:
		var was := _drawn
		_drawn = -2
		RenderingServer.frame_post_draw.connect(func() -> void: if _strip == was: _strip = STRIPS if was < 0 else was + 1, CONNECT_ONE_SHOT)
	if choice == "cycle" and _k >= 1.0:
		_held += dt
		if _held > HOLD:
			_held = 0.0
			_step = (_step + 1) % 4
			_go(TIMES[NAMES[_step]], 14.0)
	if _k < 1.0:
		_k = minf(1.0, _k + dt / _length)
		_apply()

var _drawn := -2


## The old sun fades out, the new one fades in from where it belongs.
func _apply() -> void:
	var s := smoothstep(0.0, 1.0, _k)
	if _k >= 0.5 and sun != _to.sun_dir: _swing_sun(_to.sun_dir)
	var lamp := absf(2.0 * s - 1.0)
	for key: String in _to:
		if key == "sun_dir": _now[key] = sun; RenderingServer.global_shader_parameter_set(key, sun); continue
		var v: Variant
		if key in ["sun_col", "disc_col", "halo_col"] and _from != _to and _k < 1.0: v = (_from[key] if s < 0.5 else _to[key]) * lamp
		else: v = _from[key].lerp(_to[key], s)
		_now[key] = v
		RenderingServer.global_shader_parameter_set(key, v)
