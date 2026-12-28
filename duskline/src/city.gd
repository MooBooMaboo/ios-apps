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
var starts: Array[Dictionary] = []   ## {pos, yaw}: the apartment first, then where each route begins
var stations: PackedFloat32Array = []
var glass: Array = []        ## [lo, hi] panes in the apartment
var rails: Array = []        ## [lo, hi] balcony ironwork
var _r: Rng
var _mute := false           ## roll the dice, build nothing


func _init(seed_value := 7) -> void:
	_r = Rng.new(seed_value)
	# Ground slab: a real box, so everything above it uses one collision path.
	world.add(Vector3(-HALF_X, SEA - 20.0, -HALF_Z), Vector3(HALF_X, 0, HALF_Z))
	_blocks()
	_street_furniture()
	_landmarks()
	_line()
	_home()
	world.movers = Movers.new(Rng.new(3))


func _box(a: Vector3, b: Vector3, thin := false) -> void:
	if not _mute: world.add(a, b, thin)


func _solid(a: Vector3, b: Vector3, style: int, tint: Vector3, sun: float, sd := -1.0) -> void:
	_box(a, b)
	_deco(a, b, style, tint, sun, _r.next() if sd < 0.0 else sd)


func _deco(a: Vector3, b: Vector3, style: int, tint: Vector3, sun: float, sd := 0.5) -> void:
	var p := Part.new()
	p.lo = a; p.hi = b; p.style = style; p.tint = tint; p.sun = sun; p.seed = sd
	if not _mute: parts.append(p)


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
		_box(Vector3(tx - 1.7, h, tz - 1.7), Vector3(tx + 1.7, h + 7.4, tz + 1.7))
		if not _mute: tanks.append(Vector3(tx, h, tz))
	if h > 120.0 and _r.next() < 0.75:
		var mh := 16.0 + _r.next() * 22.0
		var m := Vector3(bx + w * 0.14, h + rh, bz + l * 0.14)
		_box(m - Vector3(0.35, 0, 0.35), m + Vector3(0.35, mh, 0.35))
		if _mute: return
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
					_tree(Vector3(tx, 0, tz), ts, _r.next())
				continue
			_mute = Vector2i(i, j) == HOME                    # this one is built by hand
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
			_mute = false


func _tree(at: Vector3, size: float, turn: float) -> void:
	trees.append([at, size, turn])
	world.add(at + Vector3(-0.17, 0, -0.17) * size, at + Vector3(0.17, 3.2, 0.17) * size, true)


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
					world.add(Vector3(x - 0.09, 0, z - 0.09), Vector3(x + 0.09, 7.05, z + 0.09), true)
					world.add(Vector3(minf(x, x - s * 2.2), 6.95, z - 0.06), Vector3(maxf(x, x - s * 2.2), 7.05, z + 0.06), true)
					if _r.next() < 0.55:
						var ts := 0.55 + _r.next() * 0.3
						_tree(Vector3(i * PITCH_X + s * 10.6, 0, z + 13.0), ts, _r.next())
			z += 26.0


## Skybridges, cranes.
func _landmarks() -> void:
	# Skybridges across avenues: things to swing from, under and over.
	for b: Array in [[0, 60, 46], [0, -150, 74], [1, -95, 58], [1, 250, 40], [-1, 170, 42], [-1, -60, 66], [2, 60, 30], [-2, -250, 44], [3, 160, 50], [-3, 60, 34], [2, -330, 38], [-1, -390, 30]]:
		_solid(Vector3(b[0] * PITCH_X - 13.4, b[2], b[1] - 2.4), Vector3(b[0] * PITCH_X + 13.4, b[2] + 4.2, b[1] + 2.4), RIBBON, Vector3(0.5, 0.42, 0.5), 60.0)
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


## The elevated line, with a station at every stop.
func _line() -> void:
	var steel := Vector3(0.36, 0.32, 0.42)
	var x := Movers.Rail.X
	var z := -HALF_Z + 20.0
	while z < HALF_Z - 20.0:
		_solid(Vector3(x - 3.6, 11.4, z), Vector3(x + 3.6, 12.6, z + 40.0), STEEL, steel, 90.0, 0.5)
		z += 40.0
	z = -HALF_Z + 30.0
	while z < HALF_Z - 20.0:
		for s: float in [-1.0, 1.0]: _solid(Vector3(x + s * 3.0 - 0.45, 0, z - 0.45), Vector3(x + s * 3.0 + 0.45, 11.4, z + 0.45), STEEL, steel, 90.0, 0.5)
		z += 40.0
	for at: float in Movers.Rail.STOPS:
		stations.append(at)
		for s: float in [-1.0, 1.0]:
			var side := func(a: float, b: float, y0: float, y1: float, z0: float, z1: float, thin: bool) -> void:
				_box(Vector3(x + minf(s * a, s * b), y0, at + z0), Vector3(x + maxf(s * a, s * b), y1, at + z1), thin)
			side.call(3.42, 6.6, 12.6, 13.65, -30.0, 30.0, false)            # platform
			side.call(3.9, 6.8, 17.4, 17.6, -22.0, 22.0, false)              # canopy
			side.call(6.5, 6.6, 13.65, 14.75, -30.0, 30.0, true)             # back rail
			for k in 5: side.call(5.92, 6.08, 13.65, 17.4, k * 10.0 - 20.08, k * 10.0 - 19.92, true)
			for k in 2: side.call(5.3, 5.8, 13.65, 14.10, k * 20.0 - 11.2, k * 20.0 - 8.8, true)      # benches


const HOME := Vector2i(0, 4)
const FLOOR := 44.0                  ## of the apartment
## The apartment's inside. Its walls, floor and furniture come from tools/build_home.py.
const ROOM_LO := Vector3(13.3, FLOOR, 425.3)
const ROOM_HI := Vector3(25.0, FLOOR + 3.2, 434.4)
## Furniture you can bump into, stand on, grab and vault. Kept in step with tools/build_home.py.
const FURNITURE := [
	[Vector3(14.10, 0, 433.10), Vector3(16.90, 0.42, 434.10)], [Vector3(14.10, 0.42, 433.78), Vector3(16.90, 0.84, 434.20)],      # sofa, its back
	[Vector3(14.10, 0.42, 433.10), Vector3(14.34, 0.62, 434.10)], [Vector3(16.66, 0.42, 433.10), Vector3(16.90, 0.62, 434.10)],
	[Vector3(14.75, 0, 431.55), Vector3(16.15, 0.40, 432.20)],                                                                 # coffee table
	[Vector3(19.30, 0, 433.75), Vector3(24.10, 0.92, 434.40)], [Vector3(19.30, 1.50, 434.05), Vector3(24.10, 2.30, 434.40)],      # kitchen
	[Vector3(24.18, 0, 433.60), Vector3(25.00, 2.05, 434.40)],                                                                 # fridge
	[Vector3(19.70, 0, 431.10), Vector3(22.30, 0.94, 431.95)],                                                                 # island
	[Vector3(20.10, 0, 430.45), Vector3(20.46, 0.66, 430.81)], [Vector3(21.40, 0, 430.45), Vector3(21.76, 0.66, 430.81)],         # stools
	[Vector3(22.75, 0, 425.45), Vector3(25.00, 0.52, 427.15)], [Vector3(24.88, 0, 425.40), Vector3(25.00, 1.15, 427.20)],         # bed
	[Vector3(24.45, 0, 427.32), Vector3(25.00, 0.48, 427.80)],                                                                 # night stand
	[Vector3(15.30, 0.68, 425.40), Vector3(17.40, 0.74, 426.12)], [Vector3(15.30, 0, 425.40), Vector3(15.36, 0.68, 426.12)], [Vector3(17.34, 0, 425.40), Vector3(17.40, 0.68, 426.12)],      # desk
	[Vector3(24.62, 0, 427.95), Vector3(25.00, 2.10, 428.95)],                                                                 # shelves
]


## A corner building with one hollow floor: where you wake up.
func _home() -> void:
	var brick := Vector3(0.60, 0.36, 0.30)
	var trim := Vector3(0.74, 0.62, 0.56)
	var y := FLOOR
	var r := Rng.new(41)
	_solid(Vector3(13, 0, 425), Vector3(43, y - 0.25, 468), PUNCHED, brick, 50.0, 0.37)
	_solid(Vector3(25.0, y - 0.25, 425), Vector3(43, y + 3.45, 468), PUNCHED, brick, 50.0, 0.37)
	_solid(Vector3(13, y - 0.25, 434.4), Vector3(25.0, y + 3.45, 468), PUNCHED, brick, 50.0, 0.37)
	_solid(Vector3(13, y + 3.2, 425), Vector3(43, y + 18.0, 468), PUNCHED, brick, 50.0, 0.37)
	_deco(Vector3(12.55, y + 17.1, 424.55), Vector3(43.45, y + 18.4, 468.45), PLAIN, trim, 50.0)
	_deco(Vector3(12.7, 5.0, 424.7), Vector3(43.3, 5.7, 468.3), PLAIN, trim, 50.0)
	_solid(Vector3(22, y + 18.0, 440), Vector3(31, y + 22.0, 452), PLAIN, brick * 0.8, 50.0, 0.5)
	# Street walls of the apartment, with a sliding door to the west and a long window to the north.
	var wall := func(a: Vector3, b: Vector3) -> void: _solid(a + Vector3.UP * y, b + Vector3.UP * y, PLAIN, brick, 50.0, 0.5)
	wall.call(Vector3(13, -0.25, 425), Vector3(25, 0, 434.4))                 # floor
	wall.call(Vector3(13, 0, 425), Vector3(13.3, 3.2, 427.0)); wall.call(Vector3(13, 0, 431.6), Vector3(13.3, 3.2, 434.4)); wall.call(Vector3(13, 2.55, 427.0), Vector3(13.3, 3.2, 431.6))
	wall.call(Vector3(13.3, 0, 425), Vector3(15.0, 3.2, 425.3)); wall.call(Vector3(23.0, 0, 425), Vector3(25, 3.2, 425.3)); wall.call(Vector3(15.0, 0, 425), Vector3(23.0, 0.55, 425.3)); wall.call(Vector3(15.0, 2.6, 425), Vector3(23.0, 3.2, 425.3))
	for g: Array in [[Vector3(13.13, 0, 429.3), Vector3(13.17, 2.55, 431.6)], [Vector3(15.0, 0.55, 425.13), Vector3(23.0, 2.6, 425.17)]]:
		_box(g[0] + Vector3.UP * y, g[1] + Vector3.UP * y)
		glass.append([g[0] + Vector3.UP * y, g[1] + Vector3.UP * y])
	for f: Array in FURNITURE: _box(f[0] + Vector3.UP * y, f[1] + Vector3.UP * y, true)
	# Balcony round the corner, with a board to jump from.
	var slab := Vector3(0.46, 0.42, 0.46)
	_solid(Vector3(8.6, y - 0.25, 420.6), Vector3(13, y, 434.7), PLAIN, slab, 50.0, 0.5)
	_solid(Vector3(13, y - 0.25, 420.6), Vector3(25.3, y, 425), PLAIN, slab, 50.0, 0.5)
	_solid(Vector3(9.1, y - 0.14, 417.4), Vector3(10.7, y, 420.6), STEEL, Vector3(0.86, 0.56, 0.20), 50.0, 0.5)
	for q: Array in [[8.6, 420.6, 8.66, 434.7], [8.6, 434.64, 13.0, 434.7], [10.9, 420.6, 25.3, 420.66], [25.24, 420.6, 25.3, 425.0]]:
		var a := Vector3(q[0], y, q[1])
		var b := Vector3(q[2], y + 1.05, q[3])
		_box(a, b, true)
		rails.append([a, b])
	# The rest of the block, from the same kit as everywhere else.
	var keep := _r
	_r = r
	_tower(44.2, 425, 75, 466)
	_tower(13, 469.2, 75, 511)
	_r = keep
	starts.append({pos = Vector3(20.6, y, 429.0), yaw = PI / 2.0})
	starts.append({pos = Vector3(9.9, y, 419.2), yaw = 0.0})
	starts.append({pos = Vector3(102.2, 45.1, 426.2), yaw = 0.0})      # corner roofs for the other routes
	starts.append({pos = Vector3(-73.8, 45.3, 426.2), yaw = 0.0})
