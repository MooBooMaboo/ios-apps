class_name HandView
extends Node3D
## One glove: 31 bones, a pose library on springs, the forearm hinged at the wrist, and the winch.
## Local space is the controller's grip space: back of the hand +X on the right hand, fingers -Y,
## thumb -Z. The left hand is the mirror image.

const FINGERS: Array[String] = ["index", "middle", "ring", "pinky"]
const WRIST := Vector3(0.0362, 0.052, 0.0095)
const NOZZLE := Vector3(0.0697, 0.060, 0.0095)
const ROTOR := Vector3(0.0795, 0.152, 0.0095)
## Where a held line runs: the middle of the closed fist.
const PALM := Vector3(0.0005, -0.026, 0.010)
## The line's way through the hand, from the winch round the heel and up through the fist.
const THREAD: Array[Vector3] = [Vector3(0.050, 0.030, 0.062), Vector3(0.012, 0.000, 0.066), PALM + Vector3(0.001, 0.003, 0.028), PALM, PALM + Vector3(-0.001, -0.004, -0.030)]

## Radians. Fingers: spread (towards the little finger), knuckle, middle joint, end joint.
## Thumb: flex, sideways, twist, middle joint, end joint.
const POSES := {
	rest = [[-0.03, 0.22, 0.38, 0.22], [0.0, 0.32, 0.46, 0.26], [0.03, 0.40, 0.52, 0.28], [0.08, 0.44, 0.54, 0.28], [0.10, 0.0, 0.0, 0.20, 0.22]],
	aim = [[-0.02, 0.08, 0.10, 0.06], [0.02, 0.78, 1.10, 0.60], [0.03, 0.95, 1.25, 0.65], [0.05, 1.02, 1.25, 0.65], [0.55, 0.32, -0.70, 0.25, 0.30]],
	splay = [[-0.20, -0.20, 0.05, 0.02], [-0.05, -0.26, 0.04, 0.02], [0.11, -0.22, 0.06, 0.03], [0.30, -0.14, 0.10, 0.05], [-0.28, 0.16, -0.10, -0.12, -0.14]],
	hold = [[0.02, 1.05, 1.48, 0.85], [0.0, 1.12, 1.55, 0.88], [-0.02, 1.16, 1.56, 0.88], [-0.05, 1.16, 1.52, 0.86], [0.59, 0.28, -0.79, 0.22, 0.73]],
	squeeze = [[0.02, 1.22, 1.70, 1.05], [0.0, 1.30, 1.74, 1.08], [-0.02, 1.34, 1.76, 1.08], [-0.06, 1.34, 1.72, 1.05], [0.52, 0.14, -0.66, 0.39, 1.00]],
	cling = [[-0.16, -0.12, 0.62, 0.55], [-0.04, -0.16, 0.66, 0.58], [0.09, -0.12, 0.66, 0.58], [0.24, -0.04, 0.60, 0.52], [-0.15, 0.12, 0.0, 0.18, 0.45]],
	glide = [[-0.12, 0.02, 0.20, 0.12], [-0.03, 0.06, 0.24, 0.14], [0.07, 0.10, 0.28, 0.16], [0.20, 0.12, 0.30, 0.16], [-0.12, 0.10, 0.0, 0.05, 0.05]],
	brace = [[-0.18, -0.30, 0.18, 0.08], [-0.05, -0.34, 0.16, 0.08], [0.10, -0.32, 0.18, 0.08], [0.26, -0.24, 0.22, 0.10], [-0.22, 0.14, -0.05, 0.0, 0.0]],
	thumbs_up = [[0.02, 1.22, 1.70, 1.05], [0.0, 1.30, 1.74, 1.08], [-0.02, 1.34, 1.76, 1.08], [-0.06, 1.34, 1.72, 1.05], [-0.40, -0.36, -0.11, -0.30, 0.10]],
}
## Seconds before each finger follows a new pose: [index, middle, ring, little, thumb].
const RIPPLE := {hold = [0.105, 0.075, 0.045, 0.02, 0.13], splay = [0.0, 0.012, 0.024, 0.036, 0.0], rest = [0.06, 0.03, 0.0, 0.05, 0.02]}
const SNAP := {hold = 34.0, squeeze = 30.0, splay = 42.0, aim = 24.0, brace = 26.0, cling = 28.0}

var side := 1
var mirror := 1.0
var accent: Color
var pose := &"rest"
var held := 0.0              ## 0 = the line runs straight from the winch, 1 = through the fist
var rotor_speed := 0.0
var elbow_bend := Quaternion.IDENTITY

var _skeleton: Skeleton3D
var _bones: Array = []       # per finger: 3 pairs of [bone, half bone]
var _rest := {}
var _cuff := 0
var _cuff_rest := Quaternion.IDENTITY
var _arm: Node3D
var _rotor: Node3D
var _mats: Array[ShaderMaterial] = []
var _x := PackedFloat32Array()
var _v := PackedFloat32Array()
var _from := &"rest"
var _since := 9.0
var _held_v := 0.0
var _kick := Vector3.ZERO
var _kick_v := Vector3.ZERO
var _twist := Vector3.ZERO
var _twist_v := Vector3.ZERO
var _clock := 0.0
var _glow := 1.0


func _init(which: int) -> void:
	side = which
	mirror = 1.0 if side == 1 else -1.0
	accent = Looks.accent(side)
	_clock = side * 3.7
	var model: Node3D = load("res://assets/glove_%s.glb" % ["left", "right"][side]).instantiate()
	add_child(model)
	_skeleton = model.find_children("*", "Skeleton3D", true, false)[0]
	for f: String in FINGERS + (["thumb"] as Array[String]):
		var chain := []
		for k in 3:
			var pair := [_skeleton.find_bone("%s_%d" % [f, k + 1]), _skeleton.find_bone("%s_%dh" % [f, k + 1])]
			for b: int in pair: _rest[b] = _skeleton.get_bone_rest(b).basis.get_rotation_quaternion()
			chain.append(pair)
		_bones.append(chain)
	_cuff = _skeleton.find_bone("cuff")
	_cuff_rest = _skeleton.get_bone_rest(_cuff).basis.get_rotation_quaternion()
	_arm = Node3D.new()
	add_child(_arm)
	_arm.position = side_of(WRIST)
	for part: String in ["arm_mesh", "rotor_mesh"]:
		var m := model.find_child(part, true, false) as Node3D
		m.get_parent().remove_child(m)
		m.owner = null
		_arm.add_child(m)
		m.position = -side_of(WRIST) + (side_of(ROTOR) if part == "rotor_mesh" else Vector3.ZERO)
		if part == "rotor_mesh": _rotor = m
	for m: MeshInstance3D in find_children("*", "MeshInstance3D", true, false):
		var set_ := "glove" if m.name == "glove_mesh" else "arm"
		var mat := Looks.shader("hand")
		for k: String in ["albedo", "orm", "normal"]: mat.set_shader_parameter(k + "_tex", load("res://assets/%s_%s.png" % [set_, k]))
		mat.set_shader_parameter("accent", Vector3(accent.r, accent.g, accent.b))
		m.material_override = mat
		m.extra_cull_margin = 1.0
		m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_mats.append(mat)
	_x.resize(21); _v.resize(21)
	settle(&"rest")


func side_of(p: Vector3) -> Vector3:
	return Vector3(p.x * mirror, p.y, p.z)


func set_pose(p: StringName) -> void:
	if p == pose: return
	_from = pose
	pose = p
	_since = 0.0


## Jump straight to a pose, no animation.
func settle(p: StringName) -> void:
	pose = p; _from = p; _since = 9.0
	for i in 21:
		_x[i] = _target(i, p); _v[i] = 0.0
	_apply()


static func _target(i: int, p: StringName) -> float:
	return POSES[p][mini(i / 4, 4)][i - mini(i / 4, 4) * 4]


## A shove felt by the whole hand, in local metres (and a little wrist roll).
func kick(v: Vector3, turn := Vector3.ZERO) -> void:
	_kick_v += v
	_twist_v += turn


## The line has bitten: catch it.
func catch_line(toward: Vector3) -> void:
	var local := global_basis.inverse() * toward
	kick(local * 0.85, Vector3(0, 0, -5.0 * mirror))
	_glow = 3.2


func throw_line() -> void:
	kick(Vector3(0.18 * mirror, 0.55, 0), Vector3(0, 0, 4.0 * mirror))
	_glow = 2.4


## grip: the controller's pose. trigger, squeeze: 0..1. wind: 0..1. wants_line: the fist holds it.
func update(dt: float, grip: Transform3D, trigger: float, squeeze: float, wind: float, wants_line: bool, tension: float) -> void:
	_clock += dt
	_since += dt
	var w := 260.0
	_kick_v += (-_kick * w * 1.4 - _kick_v * 24.0) * dt
	_kick += _kick_v * dt
	_twist_v += (-_twist * w - _twist_v * 20.0) * dt
	_twist += _twist_v * dt
	# A loaded line trembles.
	var shake := Vector3(sin(_clock * 71.0), sin(_clock * 83.0 + 1.0), sin(_clock * 64.0 + 2.0)) * 0.0009 * smoothstep(0.35, 1.0, tension)
	transform = grip * Transform3D(Basis.from_euler(_twist.limit_length(0.5)), _kick.limit_length(0.05) + shake)

	# The line jumps into the palm a beat before the fingers land on it.
	var goal := 1.0 if wants_line else 0.0
	var hw := 26.0 if wants_line else 40.0
	_held_v += (hw * hw * (goal - held) - 2.0 * (0.62 if wants_line else 1.0) * hw * _held_v) * dt
	held = clampf(held + _held_v * dt, -0.1, 1.25)

	var late: Array = RIPPLE.get(pose, [0.0, 0.0, 0.0, 0.0, 0.0])
	var snap: float = SNAP.get(pose, 17.0)
	for i in 21:
		var f := mini(i / 4, 4)
		var j := i - f * 4
		var t := _target(i, pose if _since >= late[f] else _from)
		# Life: slow drift at rest, flutter in the wind, trigger and grip squeeze through.
		var loose := 1.0 if pose == &"rest" or pose == &"glide" else 0.35 if pose == &"aim" else 0.1
		if j == 1 and f < 4: t += (sin(_clock * (0.9 + f * 0.13) + f * 1.9) * 0.045 + sin(_clock * (17.0 + f * 2.3) + f) * 0.05 * wind) * loose
		if j == 0 and f < 4: t += sin(_clock * (13.0 + f * 1.7) + f * 2.0) * 0.02 * wind * loose
		if j > 0:
			if f == 0 and (pose == &"rest" or pose == &"glide"): t += trigger * [0.0, 0.35, 0.55, 0.3][j]
			elif f in [1, 2, 3] and (pose == &"rest" or pose == &"glide"): t += squeeze * [0.0, 0.75, 0.9, 0.5][j]
			elif pose == &"hold" and f < 4: t += squeeze * [0.0, 0.10, 0.10, 0.10][j]
		_v[i] += (snap * snap * (t - _x[i]) - 2.0 * 0.72 * snap * _v[i]) * dt
		_x[i] += _v[i] * dt
	_apply()

	if _rotor: _rotor.rotate_x(rotor_speed * dt)
	_glow = lerpf(_glow, 1.0 + 0.5 * tension, 1.0 - exp(-dt * 7.0))
	for m in _mats: m.set_shader_parameter("glow", _glow)
	_mats[1].set_shader_parameter("gauge", tension); _mats[2].set_shader_parameter("gauge", tension)


func _apply() -> void:
	for f in 5:
		var thumb := f == 4
		var o := f * 4
		var side_turn := (_x[o + 1] if thumb else _x[o]) * mirror
		for k in 3:
			var flex := (_x[o] if k == 0 else _x[o + 2 + k]) if thumb else _x[o + 1 + k]
			for half in 2:
				var q := Quaternion(Vector3.RIGHT, flex * (0.5 if half else 1.0))
				if k == 0:
					var s := side_turn * (0.5 if half else 1.0)
					q = Quaternion(Vector3.BACK, s) * q
					if thumb: q = q * Quaternion(Vector3.UP, _x[o + 2] * mirror * (0.5 if half else 1.0))
				var b: int = _bones[f][k][half]
				_skeleton.set_bone_pose_rotation(b, _rest[b] * q)


## Forearm: from the wrist towards where your elbow must be.
func reach_from(head: Transform3D, dt: float) -> void:
	var yaw := Basis(Vector3.UP, atan2(head.basis.z.x, head.basis.z.z))
	var shoulder := head.origin + yaw * Vector3(0.17 * mirror, -0.23, 0.05)
	var wrist := global_transform * side_of(WRIST)
	var d := wrist - shoulder
	var l := clampf(d.length(), 0.12, 0.555)
	var u := d.normalized()
	var a := 0.29
	var b := 0.27
	var along := (a * a - b * b + l * l) / (2.0 * l)
	var pole := yaw * Vector3(0.55 * mirror, -1.0, 0.45)
	pole = (pole - u * pole.dot(u)).normalized()
	var elbow := shoulder + u * along + pole * sqrt(maxf(a * a - along * along, 0.0))
	bend_to(global_basis.inverse() * (elbow - wrist).normalized(), 1.0 - exp(-dt * 24.0))


func bend_to(local_dir: Vector3, k: float) -> void:
	var axis := Vector3.UP.cross(local_dir)
	var ang := minf(Vector3.UP.angle_to(local_dir), 0.80)
	var q := Quaternion(axis.normalized(), ang) if axis.length() > 1e-4 else Quaternion.IDENTITY
	elbow_bend = elbow_bend.slerp(q, k)
	_arm.quaternion = elbow_bend
	_skeleton.set_bone_pose_rotation(_cuff, _cuff_rest * elbow_bend)


func nozzle() -> Vector3:
	return _arm.global_transform * (side_of(NOZZLE) - side_of(WRIST))


func palm() -> Vector3:
	return global_transform * side_of(PALM)
