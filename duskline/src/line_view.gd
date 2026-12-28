class_name LineView
extends Node3D
## Draws one line: off the winch, through the fist once you have caught it, then out to every corner
## it bends round. Also the claw that bites the wall.

const N := 72
const HAND := 20                    ## samples spent between the winch and the fist

var _mat := Looks.shader("line")
var _strip := MeshInstance3D.new()
var _claw := MeshInstance3D.new()
var _ping := MeshInstance3D.new()
var _ping_mat := Looks.shader("additive")
var _ping_t := 1.0
var _pts := PackedVector3Array()
var _gone := 1.0
var _last := Vector3.ZERO
var _time := 0.0


func _init(side: int) -> void:
	var c := Looks.accent(side)
	var tint := Vector3(c.r, c.g, c.b)
	_pts.resize(N)
	var pos := PackedVector3Array()
	var uv := PackedVector2Array()
	var idx := PackedInt32Array()
	for i in N:
		for s: float in [-1.0, 1.0]:
			pos.append(Vector3(s, i, 0)); uv.append(Vector2(s, i))
		if i < N - 1: idx.append_array([i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 1, i * 2 + 3, i * 2 + 2])
	_uv = uv; _pos = pos; _idx = idx
	_mat.set_shader_parameter("accent", tint)
	_strip.material_override = _mat
	_strip.custom_aabb = AABB(Vector3.ONE * -20000, Vector3.ONE * 40000)
	_build()
	var b := CityMesh.Builder.new()
	b.tube(0.0, 0.10, 0.10, Vector3(0, 0.06, 0), Color(1, 1, 1)).tube(0.13, 0.13, 0.03, Vector3(0, 0.012, 0), Color(1, 1, 1))
	for k in 3:
		var q := Vector2.from_angle(k * TAU / 3.0) * 0.19
		b.box(Vector3(0.07, 0.05, 0.07), Vector3(q.x, 0.02, q.y), Color(1, 1, 1)).box(Vector3(0.03, 0.03, 0.03) + Vector3(absf(q.x), 0, absf(q.y)) * 0.7, Vector3(q.x, 0.04, q.y) * 0.5, Color(1, 1, 1))
	_claw.mesh = b.done()
	var cm := Looks.shader("glow")
	cm.set_shader_parameter("tint", tint * 0.9)
	_claw.material_override = cm
	var ring := TorusMesh.new()
	ring.inner_radius = 0.90; ring.outer_radius = 1.0; ring.rings = 6; ring.ring_segments = 4
	_ping.mesh = ring
	_ping_mat.set_shader_parameter("tint", tint)
	_ping.material_override = _ping_mat
	for m: MeshInstance3D in [_strip, _claw, _ping]:
		m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		m.visible = false
		add_child(m)


var _uv: PackedVector2Array
var _pos: PackedVector3Array
var _idx: PackedInt32Array
var _share := PackedVector2Array()

func _build() -> void:
	var a := []
	a.resize(Mesh.ARRAY_MAX)
	a[Mesh.ARRAY_VERTEX] = _pos; a[Mesh.ARRAY_TEX_UV] = _uv; a[Mesh.ARRAY_INDEX] = _idx
	_share.resize(N * 2)
	for i in N: _share[i * 2] = Vector2(_param(i), 0); _share[i * 2 + 1] = _share[i * 2]
	a[Mesh.ARRAY_TEX_UV2] = _share
	var m := ArrayMesh.new()
	m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, a)
	_strip.mesh = m


## How far along the free line a sample sits: crowded near the hand, where you can see it.
static func _param(i: int) -> float:
	if i < HAND: return 0.0
	var u := float(i - HAND) / (N - 1 - HAND)
	return u * u * 0.6 + u * 0.4


static func _face(n: Vector3) -> Basis:
	return Basis(Quaternion(Vector3.UP, n)) if n.y > -0.999 else Basis(Vector3.RIGHT, PI)


func bite(p: Vector3, n: Vector3) -> void:
	_ping_t = 0.0
	_ping.transform = Transform3D(_face(n), p)


func update(dt: float, line: SwingLine, hand: HandView) -> void:
	_time += dt
	_ping_t = minf(1.0, _ping_t + dt * 3.0)
	_ping.visible = _ping_t < 1.0
	if _ping.visible:
		_ping.basis = _ping.basis.orthonormalized() * Basis.from_scale(Vector3.ONE * (0.3 + _ping_t * 1.5))
		_ping_mat.set_shader_parameter("level", (1.0 - _ping_t) * 1.1)

	var nozzle := hand.nozzle()
	var ends := PackedVector3Array()
	var wob := 0.0
	var sag := 0.0
	var palm := hand.palm()
	var from := nozzle.lerp(palm, clampf(hand.held, 0.0, 1.0))
	match line.state:
		SwingLine.FLYING:
			ends = [line.tip]; wob = 1.0; _gone = 0.0
		SwingLine.ATTACHED:
			for k in range(line.pivots.size() - 1, -1, -1): ends.append(line.pivots[k])
			var d := from.distance_to(ends[0])
			var slack := maxf(0.0, line.free_length() - d)
			sag = 0.35 * minf(d * 0.35, sqrt(0.375 * slack * d)); wob = exp(-line.age * 9.0) * 0.6; _gone = 0.0
		_:
			if _gone < 1.0:                                      # let go: the tail whips home
				_gone = minf(1.0, _gone + dt * 5.0)
				ends = [_last.lerp(from, _gone * _gone)]; wob = 0.7; sag = _gone * 2.0
	_strip.visible = not ends.is_empty() and _gone < 1.0
	_claw.visible = line.state == SwingLine.ATTACHED
	if _claw.visible: _claw.transform = Transform3D(_face(line.normal), line.pivots[0] - line.normal * T.PAD)
	if not _strip.visible: return
	_last = ends[ends.size() - 1]

	# Through the hand: a smooth curve that swings from "straight off the winch" into the fist.
	var out := (ends[0] - from).normalized()
	var ctl := PackedVector3Array([nozzle - out * 0.03, nozzle])
	var g := hand.held
	for k in HandView.THREAD.size():
		ctl.append((nozzle + out * 0.028 * (k + 1)).lerp(hand.global_transform * hand.side_of(HandView.THREAD[k]), g))
	var exit := ctl[ctl.size() - 1] + (ends[0] - ctl[ctl.size() - 1]).normalized() * 0.06
	ctl.append(exit)
	ctl.append(exit + (ends[0] - exit).normalized() * 0.06)
	var spans := ctl.size() - 3
	for i in HAND + 1:
		var u := float(i) / HAND * spans
		var k := mini(int(u), spans - 1)
		var f := u - k
		_pts[i] = ctl[k + 1].cubic_interpolate(ctl[k + 2], ctl[k], ctl[k + 3], f)

	# Out to the city.
	var total := exit.distance_to(ends[0])
	for k in range(1, ends.size()): total += ends[k].distance_to(ends[k - 1])
	var n1 := Vector3(-out.z, 0, out.x)
	n1 = n1.normalized() if n1.length_squared() > 1e-4 else Vector3.RIGHT
	var n2 := out.cross(n1)
	var leg := 0
	var a := exit
	var b := ends[0]
	var done := 0.0
	var l := a.distance_to(b)
	for i in range(HAND, N):
		var u := _param(i)
		var s := u * total
		while leg < ends.size() - 1 and s > done + l:
			done += l; leg += 1; a = b; b = ends[leg]; l = a.distance_to(b)
		var f := clampf((s - done) / maxf(l, 1e-4), 0.0, 1.0)
		var p := a.lerp(b, f)
		if leg == 0:
			var env := 4.0 * f * (1.0 - f)
			p.y -= sag * env
			if wob > 0.004:
				var ph := u * 30.0 - _time * 60.0
				p += (n1 * sin(ph) + n2 * cos(ph)) * (wob * env * minf(0.9, total * 0.016))
		_pts[i] = p
	_mat.set_shader_parameter("pts", _pts)
	_mat.set_shader_parameter("len", total)
	_mat.set_shader_parameter("load", clampf(line.tension / T.MAX_TENSION, 0.0, 1.0))
