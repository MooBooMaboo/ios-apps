class_name Panel3
extends MeshInstance3D
## A sheet of UI in the world: a canvas that only redraws when something on it changes.

const INK := Color("f7ead9")
const DIM := Color("b59bb0")
const GOLD := Color("ffd23f")
const MINT := Color("4dffb4")
const PINK := Color("ff5c92")
const MEDAL := [Color("ffd23f"), Color("d9dbe8"), Color("e08a55")]

var size := Vector2i.ZERO
var _view := SubViewport.new()
var _canvas := Control.new()
var _bold := FontVariation.new()


func _init(px: Vector2i, metres_per_px: float, priority: int) -> void:
	size = px
	_bold.base_font = ThemeDB.fallback_font
	_bold.variation_embolden = 0.7
	_view.size = px
	_view.transparent_bg = true
	_view.disable_3d = true
	_view.render_target_update_mode = SubViewport.UPDATE_ONCE
	_canvas.set_anchors_preset(Control.PRESET_FULL_RECT)
	_canvas.draw.connect(_paint)
	_view.add_child(_canvas)
	add_child(_view)
	var q := QuadMesh.new()
	q.size = Vector2(px) * metres_per_px
	mesh = q
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.blend_mode = BaseMaterial3D.BLEND_MODE_PREMULT_ALPHA
	m.no_depth_test = true
	m.disable_fog = true
	m.albedo_texture = _view.get_texture()
	m.render_priority = priority
	material_override = m
	cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	custom_aabb = AABB(Vector3.ONE * -20000, Vector3.ONE * 40000)


func refresh() -> void:
	_canvas.queue_redraw()
	_view.render_target_update_mode = SubViewport.UPDATE_ONCE


func _paint() -> void: pass


static func clock(t: float) -> String:
	return "%d:%05.2f" % [int(t / 60.0), fmod(t, 60.0)]


## align: 0 left, 1 centre, 2 right. y is the baseline.
func _text(s: String, x: float, y: float, px: int, c: Color, bold := false, align := 0, halo := false) -> float:
	var f: Font = _bold if bold else ThemeDB.fallback_font
	var w := f.get_string_size(s, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x
	var at := Vector2(x - w * align / 2.0, y)
	if halo: _canvas.draw_string_outline(f, at, s, HORIZONTAL_ALIGNMENT_LEFT, -1, px, 9, Color(0.07, 0.03, 0.11, 0.75))
	_canvas.draw_string(f, at, s, HORIZONTAL_ALIGNMENT_LEFT, -1, px, c)
	return w


func _pill(r: Rect2, radius: int, c: Color, edge := Color.TRANSPARENT) -> void:
	var b := StyleBoxFlat.new()
	b.bg_color = c
	b.set_corner_radius_all(radius)
	b.corner_detail = 10
	b.anti_aliasing_size = 1.2
	if edge.a > 0.0:
		b.border_color = edge
		b.set_border_width_all(3)
	_canvas.draw_style_box(b, r)


## Speed, clock and gates, floating low in view.
class Hud:
	extends Panel3
	var speed := 0.0
	var run: Routes.Run
	var line := ""
	var loud := false
	var dist := 0.0
	var _key := ""

	func _init() -> void: super(Vector2i(640, 300), 0.00105, 50)

	func put(v: float, r: Routes.Run, text: String, is_note: bool, d: float) -> void:
		speed = v; run = r; line = text; loud = is_note; dist = d
		var key := "%d|%s|%s|%s|%d" % [roundi(v * 3.6), ("%.1f %d" % [r.time, r.next]) if r and not r.done else "", text, is_note, roundi(d)]
		if key == _key: return
		_key = key
		refresh()

	func _paint() -> void:
		var c := Vector2(320, 330)
		for i in 41:
			var a := -PI / 2.0 + (i / 40.0 - 0.5) * 1.5
			var on := i / 40.0 <= speed / 45.0
			var d := Vector2.from_angle(a)
			var col := (PINK if i > 31 else GOLD if i > 20 else MINT) if on else Color(INK, 0.28)
			var r := 184.0 if i % 10 == 0 else 195.0
			_canvas.draw_line(c + d * 212, c + d * (r - 2), Color(0.07, 0.03, 0.11, 0.55), 9.0, true)
			_canvas.draw_line(c + d * 210, c + d * r, col, 5.0, true)
		_text(str(roundi(speed * 3.6)), 320, 224, 78, INK, true, 1, true)
		_text("km/h", 320, 254, 22, DIM, true, 1, true)
		if run and not run.done:
			var m := -1
			for i in 3: if m < 0 and run.time <= run.route.medals[i]: m = i
			_text(clock(run.time), 206, 240, 34, INK, true, 2, true)
			_text("no medal" if m < 0 else "%s %ds" % [Routes.MEDALS[m], run.route.medals[m]], 206, 269, 21, DIM if m < 0 else MEDAL[m], true, 2, true)
			_text("%d/%d" % [run.next, run.route.gates.size()], 434, 240, 34, GOLD, true, 0, true)
			_text("%d m" % roundi(dist), 434, 269, 21, DIM, true, 0, true)
		if line != "":
			var w := _bold.get_string_size(line, HORIZONTAL_ALIGNMENT_LEFT, -1, 28).x + 48
			_pill(Rect2(320 - w / 2.0, 18, w, 54), 27, Color(0.09, 0.04, 0.14, 0.86))
			_text(line, 320, 55, 28, GOLD if loud else INK, true, 1)


## Routes and settings.
class Menu:
	extends Panel3
	var title := ""
	var lines: Array = []            ## [text, colour]
	var items: Array[Dictionary] = []  ## {rect, label, sub, value, color, primary, act}
	var hover := -1

	func _init() -> void:
		super(Vector2i(1120, 800), 0.00125, 60)
		visible = false

	func fill(t: String, l: Array, i: Array[Dictionary]) -> void:
		title = t; lines = l; items = i; hover = -1
		refresh()

	## Local hit point on the sheet, or null. True when a new button lights up.
	func point(at: Variant) -> bool:
		var n := -1
		if at != null:
			var p := Vector2(at.x, -at.y) / 0.00125 + Vector2(size) / 2.0
			for i in items.size(): if items[i].rect.has_point(p): n = i
		if n == hover: return false
		hover = n
		refresh()
		return n >= 0

	## Where a ray meets the sheet, in its own plane; null when it misses.
	func trace(from: Vector3, dir: Vector3) -> Variant:
		var inv := global_transform.affine_inverse()
		var o := inv * from
		var d := inv.basis * dir
		if absf(d.z) < 1e-5 or -o.z / d.z < 0.0: return null
		var p := o + d * (-o.z / d.z)
		return p if absf(p.x) < size.x * 0.000625 and absf(p.y) < size.y * 0.000625 else null

	func _paint() -> void:
		_pill(Rect2(4, 4, size.x - 8, size.y - 8), 38, Color(0.085, 0.040, 0.130, 0.96), Color(INK, 0.16))
		_text(title, 56, 98, 58, INK, true)
		for i in lines.size(): _text(lines[i][0], 56, 142 + i * 36, 26, lines[i][1])
		for i in items.size():
			var b := items[i]
			var hot := i == hover
			var main: bool = b.get("primary", false)
			var r: Rect2 = b.rect
			_pill(r, 20, INK if hot else PINK if main else Color(INK, 0.10))
			var ink := Color("26102f") if hot or main else INK
			var sub: String = b.get("sub", "")
			_text(b.label, r.position.x + 26, r.position.y + (46.0 if sub else r.size.y / 2.0 + 11.0), 30, ink, true)
			if sub: _text(sub, r.position.x + 26, r.position.y + 78, 22, Color("5b3d63") if hot else DIM)
			if b.get("value", ""): _text(b.value, r.end.x - 26, r.position.y + r.size.y / 2.0 + 10, 27, Color("5b3d63") if hot else b.get("color", MINT), true, 2)
