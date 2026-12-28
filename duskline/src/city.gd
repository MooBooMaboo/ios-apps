class_name City
extends RefCounted
## The island: deterministic city layout. Data only: solids go into SolidWorld, looks go into lists
## that CityMesh turns into geometry.

const PITCH_X := 88.0
const PITCH_Z := 104.0
const BLOCK_X := 62.0
const BLOCK_Z := 86.0
const COLS := 10
const ROWS := 10
const HALF_X := COLS * PITCH_X / 2.0 + 16.0
const HALF_Z := ROWS * PITCH_Z / 2.0 + 16.0
const SEA := -5.0

## Facade styles, matched in facade.gdshader.
enum { PUNCHED, RIBBON, GLASS, PIERS, PLAIN, STEEL }

const TINTS := {
	PUNCHED: [Vector3(0.62, 0.36, 0.30), Vector3(0.70, 0.52, 0.42), Vector3(0.48, 0.40, 0.46), Vector3(0.56, 0.30, 0.34), Vector3(0.72, 0.62, 0.54)],
	RIBBON: [Vector3(0.44, 0.40, 0.52), Vector3(0.62, 0.56, 0.58), Vector3(0.34, 0.32, 0.44), Vector3(0.58, 0.44, 0.46)],
	GLASS: [Vector3(0.16, 0.20, 0.30), Vector3(0.20, 0.17, 0.30), Vector3(0.12, 0.24, 0.30)],
	PIERS: [Vector3(0.74, 0.62, 0.52), Vector3(0.52, 0.44, 0.52), Vector3(0.40, 0.34, 0.42), Vector3(0.66, 0.48, 0.42)],
}
const PARKS := [Vector2i(2, 1), Vector2i(-3, -3)]
const CRANES := [Vector2i(1, 1), Vector2i(-2, -3), Vector2i(-4, 2), Vector2i(3, -4)]

class Part:
	var lo: Vector3
	var hi: Vector3
	var style: int
	var tint: Vector3
	var sun: float
	var seed: float

## mulberry32, so the layout never depends on an engine version.
class Rng:
	var s := 0
	func _init(v: int) -> void: s = v
	static func imul(a: int, b: int) -> int:
		return ((a & 0xffff) * b + ((((a >> 16) * b) & 0xffff) << 16)) & 0xffffffff
	func next() -> float:
		s = (s + 0x6d2b79f5) & 0xffffffff
		var t := imul(s ^ (s >> 15), 1 | s)
		t = ((t + imul(t ^ (t >> 7), 61 | t)) & 0xffffffff) ^ t
		return float((t ^ (t >> 14)) & 0xffffffff) / 4294967296.0

var world := SolidWorld.new()
var parts: Array[Part] = []
var trees: Array = []        ## [Vector3, scale, turn]
var tanks: PackedVector3Array = []
var lamps: Array = []        ## [x, z, side]
var beacons: PackedVector3Array = []
var masts: Array = []        ## [Vector3, height]
var pads: PackedVector3Array = []
var _r: Rng


func _init(seed_value := 7) -> void:
	_r = Rng.new(seed_value)
	# Ground slab: a real box, so everything above it uses one collision path.
	world.add(Vector3(-HALF_X, SEA - 20.0, -HALF_Z), Vector3(HALF_X, 0, HALF_Z))
	_blocks()
	_street_furniture()
	_landmarks()


func _solid(a: Vector3, b: Vector3, style: int, tint: Vector3, sun: float, sd := -1.0) -> void:
	world.add(a, b)
	_deco(a, b, style, tint, sun, _r.next() if sd < 0.0 else sd)


func _deco(a: Vector3, b: Vector3, style: int, tint: Vector3, sun: float, sd := 0.5) -> void:
	var p := Part.new()
	p.lo = a; p.hi = b; p.style = style; p.tint = tint; p.sun = sun; p.seed = sd
	parts.append(p)


func _skyline(x: float, z: float) -> float:
	var g := func(cx: float, cz: float, r: float) -> float: return exp(-((x - cx) ** 2 + (z - cz) ** 2) / (r * r))
	return 34.0 + 95.0 * g.call(-40.0, -170.0, 190.0) + 80.0 * g.call(230.0, 190.0, 150.0) + 45.0 * g.call(-280.0, 230.0, 170.0) + 30.0 * g.call(40.0, 330.0, 130.0)


func _tower(x0: float, z0: float, x1: float, z1: float, scale := 1.0) -> void:
	var base := _skyline((x0 + x1) / 2.0, (z0 + z1) / 2.0) * scale
	var h := base * (0.62 + _r.next() * 0.85)
	if _r.next() < 0.07: h *= 1.45
	h = clampf(h, 22.0, 236.0)
	var r := _r.next()
	var style: int
	if h > 110.0: style = GLASS if r < 0.38 else PIERS if r < 0.7 else RIBBON
	else: style = PUNCHED if r < 0.46 else RIBBON if r < 0.72 else PIERS if r < 0.88 else GLASS
	var set_: Array = TINTS[style]
	var pick: Vector3 = set_[int(_r.next() * set_.size())]
	var tint := Vector3(pick.x * (0.88 + _r.next() * 0.22), pick.y * (0.88 + _r.next() * 0.22), pick.z * (0.88 + _r.next() * 0.22))
	var trim := (tint * 1.25 + Vector3.ONE * 0.03).min(Vector3.ONE)
	var sun := base * 0.75
	var sd := _r.next()
	var tiers := 3 if h > 95.0 else 2 if h > 55.0 and _r.next() < 0.65 else 1
	var y := 0.0
	var a := x0
	var b := z0
	var c := x1
	var d := z1
	for t in tiers:
		var top := h
		if t < tiers - 1: top = h * ([0.46, 0.8][t] if tiers == 3 else 0.62) * (0.9 + _r.next() * 0.2)
		_solid(Vector3(a, y, b), Vector3(c, top, d), style, tint, sun, sd)
		_deco(Vector3(a - 0.45, top - 0.9, b - 0.45), Vector3(c + 0.45, top + 0.35, d + 0.45), PLAIN, trim, sun)      # cornice
		if t == 0 and style != GLASS: _deco(Vector3(a - 0.3, 5.0, b - 0.3), Vector3(c + 0.3, 5.7, d + 0.3), PLAIN, trim, sun)
		y = top
		if t < tiers - 1:
			var ix := (c - a) * (0.09 + _r.next() * 0.08)
			var iz := (d - b) * (0.09 + _r.next() * 0.08)
			a += ix; c -= ix; b += iz; d -= iz
	var w := c - a
	var l := d - b
	if w <= 10.0 or l <= 10.0: return
	# Roofs you can land on and hook to.
	var bx := a + w * (0.2 + _r.next() * 0.35)
	var bz := b + l * (0.2 + _r.next() * 0.35)
	var rh := 3.0 + _r.next() * 3.0
	_solid(Vector3(bx, h, bz), Vector3(bx + w * 0.28, h + rh, bz + l * 0.28), PLAIN, tint * 0.8, sun)
	if h < 95.0 and _r.next() < 0.5:
		var tx := a + w * 0.8
		var tz := b + l * 0.78
		world.add(Vector3(tx - 1.7, h, tz - 1.7), Vector3(tx + 1.7, h + 7.4, tz + 1.7))
		tanks.append(Vector3(tx, h, tz))
	if h > 120.0 and _r.next() < 0.75:
		var mh := 16.0 + _r.next() * 22.0
		var m := Vector3(bx + w * 0.14, h + rh, bz + l * 0.14)
		world.add(m - Vector3(0.35, 0, 0.35), m + Vector3(0.35, mh, 0.35))
		masts.append([m, mh])
		beacons.append(m + Vector3(0, mh + 0.4, 0))


func _blocks() -> void:
	for i in range(-COLS / 2, COLS / 2):
		for j in range(-ROWS / 2, ROWS / 2):
			var cx := (i + 0.5) * PITCH_X
			var cz := (j + 0.5) * PITCH_Z
			var x0 := cx - BLOCK_X / 2.0
			var x1 := cx + BLOCK_X / 2.0
			var z0 := cz - BLOCK_Z / 2.0
			if Vector2i(i, j) in PARKS:
				for k in 46: 
					var tx := x0 + 4.0 + _r.next() * (BLOCK_X - 8.0)
					var tz := z0 + 4.0 + _r.next() * (BLOCK_Z - 8.0)
					var ts := 0.8 + _r.next() * 0.8
					trees.append([Vector3(tx, 0, tz), ts, _r.next()])
				continue
			var n := 2 + int(_r.next() * 2.4)                  # rows of lots along z
			var cuts: Array[float] = [z0]
			for k in range(1, n): cuts.append(z0 + BLOCK_Z * k / n + (_r.next() - 0.5) * 9.0)
			cuts.append(z0 + BLOCK_Z)
			for k in n:
				var a := cuts[k] + (0.6 if k else 0.0)
				var b := cuts[k + 1] - (0.6 if k < n - 1 else 0.0)
				if _r.next() < 0.3: _tower(x0, a, x1, b, 1.12)
				else:
					var m := cx + (_r.next() - 0.5) * 14.0
					_tower(x0, a, m - 0.6, b)
					_tower(m + 0.6, a, x1, b)


func _street_furniture() -> void:
	for i in range(-COLS / 2, COLS / 2 + 1):
		var z := -HALF_Z + 20.0
		while z < HALF_Z - 10.0:
			var in_cross := absf(fmod(fmod(z / PITCH_Z, 1.0) + 1.5, 1.0) - 0.5) * PITCH_Z < 11.0
			if not in_cross:
				for s: float in [-1.0, 1.0]:
					var x := i * PITCH_X + s * 9.2
					if absf(x) > HALF_X - 3.0: continue
					lamps.append([x, z, -s])
					if _r.next() < 0.55:
						var ts := 0.55 + _r.next() * 0.3
						trees.append([Vector3(i * PITCH_X + s * 10.6, 0, z + 13.0), ts, _r.next()])
			z += 26.0


func _landmarks() -> void:
	# Skybridges across avenues: things to swing from, under and over.
	for b: Array in [[0, 60, 46], [0, -150, 74], [1, -95, 58], [1, 250, 40], [-1, 170, 42], [-1, -60, 66], [2, 60, 30], [-2, -250, 44], [3, 160, 50], [-3, 60, 34], [2, -330, 38], [-1, -390, 30]]:
		_solid(Vector3(b[0] * PITCH_X - 13.4, b[2], b[1] - 2.4), Vector3(b[0] * PITCH_X + 13.4, b[2] + 4.2, b[1] + 2.4), RIBBON, Vector3(0.5, 0.42, 0.5), 60.0)
	# Elevated line down one avenue.
	var steel := Vector3(0.36, 0.32, 0.42)
	var lx := -2.0 * PITCH_X
	var z := -HALF_Z + 20.0
	while z < HALF_Z - 20.0:
		_solid(Vector3(lx - 3.6, 11.4, z), Vector3(lx + 3.6, 12.6, z + 40.0), STEEL, steel, 90.0)
		z += 40.0
	z = -HALF_Z + 30.0
	while z < HALF_Z - 20.0:
		for s: float in [-1.0, 1.0]: _solid(Vector3(lx + s * 3.0 - 0.45, 0, z - 0.45), Vector3(lx + s * 3.0 + 0.45, 11.4, z + 0.45), STEEL, steel, 90.0)
		z += 40.0
	# Tower cranes: long arms over open air, the best hooks in town.
	var amber := Vector3(0.86, 0.56, 0.20)
	for c: Vector2i in CRANES:
		var x := c.x * PITCH_X + 13.0
		var cz := c.y * PITCH_Z + 9.0
		var h := 88.0 + _r.next() * 40.0
		_solid(Vector3(x - 1, 0, cz - 1), Vector3(x + 1, h, cz + 1), STEEL, amber, 40.0)
		_solid(Vector3(x - 58, h, cz - 0.9), Vector3(x + 20, h + 1.8, cz + 0.9), STEEL, amber, 40.0)
		_solid(Vector3(x + 14, h - 4, cz - 1.6), Vector3(x + 19, h, cz + 1.6), PLAIN, Vector3(0.4, 0.38, 0.42), 40.0)
		_solid(Vector3(x - 1.6, h + 1.8, cz - 1.2), Vector3(x + 1.6, h + 8, cz + 1.2), STEEL, amber, 40.0)
		beacons.append(Vector3(x, h + 8.6, cz)); beacons.append(Vector3(x - 57.5, h + 2.4, cz))
	# Launch gantries: footbridges over an avenue where runs begin.
	for g: Array in [[0, 44], [1, 52], [-1, 60]]:
		var x: float = g[0] * PITCH_X
		_solid(Vector3(x - 13.4, g[1] - 1.2, 410), Vector3(x + 13.4, g[1], 418), STEEL, Vector3(0.30, 0.27, 0.36), 60.0)
		pads.append(Vector3(x, g[1], 414))
