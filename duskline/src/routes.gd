class_name Routes
## Gate centres sit on street lines. Medal times come from test/run.gd: gold is the autopilot's own
## time, rounded up.

const GATE_R := 9.0
const X := City.PITCH_X
const Z := City.PITCH_Z

const ALL := [
	{id = "first-light", name = "First Light", note = "One avenue, end to end", start = 1, medals = [27.0, 36.0, 50.0],
		gates = [Vector3(0, 38, 350), Vector3(0, 34, 285), Vector3(0, 40, 215), Vector3(0, 34, 145), Vector3(0, 36, 75), Vector3(0, 42, 0), Vector3(0, 38, -75), Vector3(0, 46, -105), Vector3(0, 48, -210), Vector3(0, 44, -290), Vector3(0, 38, -370)]},
	{id = "cross-stitch", name = "Cross Stitch", note = "Four corners, no brakes", start = 2, medals = [44.0, 58.0, 80.0],
		gates = [Vector3(X, 42, 350), Vector3(X, 36, 270), Vector3(X + 8, 38, 2 * Z + 4), Vector3(X + 50, 38, 2 * Z), Vector3(2 * X - 6, 38, 2 * Z - 6), Vector3(2 * X, 40, 150), Vector3(2 * X, 44, 70), Vector3(2 * X - 8, 40, 5), Vector3(X + 44, 40, 0), Vector3(X + 6, 42, -6), Vector3(X, 40, -60), Vector3(X, 40, -140), Vector3(X, 42, -230), Vector3(X, 38, -310)]},
	{id = "high-wire", name = "High Wire", note = "Downtown, above the lamps", start = 3, medals = [42.0, 55.0, 76.0],
		gates = [Vector3(-X, 50, 345), Vector3(-X, 46, 265), Vector3(-X, 58, 185), Vector3(-X, 52, 100), Vector3(-X, 60, 20), Vector3(-X, 54, -50), Vector3(-X, 64, -130), Vector3(-X + 6, 62, -2 * Z + 4), Vector3(-X + 46, 62, -2 * Z), Vector3(-4, 62, -2 * Z - 6), Vector3(0, 58, -280), Vector3(0, 48, -360)]},
]
const MEDALS := ["gold", "silver", "bronze"]


class Run:
	var route: Dictionary
	var next := 0
	var time := 0.0
	var started := false
	var done := false

	func _init(r: Dictionary) -> void: route = r

	func gate(k := 0) -> Variant:
		return route.gates[next + k] if next + k < route.gates.size() else null

	## Returns &"start", &"gate", &"finish" or &"".
	func update(dt: float, prev: Vector3, now: Vector3, pad: Vector3) -> StringName:
		if done: return &""
		if not started:
			if Vector2(now.x - pad.x, now.z - pad.z).length() < 4.6 and absf(now.y - pad.y) < 3.0: return &""
			started = true
			return &"start"
		time += dt
		var g: Vector3 = route.gates[next]
		if Geometry3D.get_closest_point_to_segment(g, prev, now).distance_to(g) > GATE_R: return &""
		next += 1
		done = next == route.gates.size()
		return &"finish" if done else &"gate"

	func medal() -> int:
		for i in 3: if time <= route.medals[i]: return i
		return -1
