class_name SolidWorld
extends RefCounted
## Collision world: axis-aligned boxes in a uniform grid. Deterministic, no engine physics, so the
## whole game can be simulated headless.

const CELL := 24.0
const DOWN := Vector3(0, -1, 0)

var lo: PackedVector3Array = []
var hi: PackedVector3Array = []
var grid := {}
var small := {}                       ## lamp posts, trunks, railings: felt by bodies and hands, not by lines
var movers: Movers                    ## cars and trains, if this world has any
var top := -INF                       ## nothing is built above this
var _stamp: PackedInt32Array = []
var _tick := 0
var _solid: Array[Dictionary] = [grid]
var _both: Array[Dictionary] = [grid, small]

# Last raycast result
var hit_t := 0.0
var hit_n := Vector3.ZERO
var hit_box := -1


func add(a: Vector3, b: Vector3, thin := false) -> int:
	var id := lo.size()
	lo.append(a); hi.append(b); _stamp.append(0)
	if not thin: top = maxf(top, b.y)
	var into := small if thin else grid
	for i in range(floori(a.x / CELL), floori(b.x / CELL) + 1):
		for k in range(floori(a.z / CELL), floori(b.z / CELL) + 1):
			var key := i * 4096 + k
			if not into.has(key): into[key] = PackedInt32Array()
			var c: PackedInt32Array = into[key]
			c.append(id)
			into[key] = c
	return id


## Direction must be normalised. True on a hit; read hit_t, hit_n and hit_box.
## Rays that start inside a box ignore it.
func raycast(o: Vector3, d: Vector3, max_t: float, thin := false) -> bool:
	_tick += 1
	hit_box = -1
	hit_t = max_t
	var end := max_t
	if d.y > 1e-6: end = minf(end, (top - o.y) / d.y + 0.01)      # rays into the sky stop at the rooftops
	var i := floori(o.x / CELL)
	var k := floori(o.z / CELL)
	var si := 1 if d.x > 0.0 else -1
	var sk := 1 if d.z > 0.0 else -1
	var ax := absf(d.x)
	var az := absf(d.z)
	var dti := CELL / ax if ax > 1e-9 else INF
	var dtk := CELL / az if az > 1e-9 else INF
	var ti := ((((i + 1) * CELL - o.x) if d.x > 0.0 else (o.x - i * CELL)) / ax) if ax > 1e-9 else INF
	var tk := ((((k + 1) * CELL - o.z) if d.z > 0.0 else (o.z - k * CELL)) / az) if az > 1e-9 else INF
	var inv := Vector3(1.0 / d.x if ax > 1e-9 else 1e18, 1.0 / d.y if absf(d.y) > 1e-9 else 1e18, 1.0 / d.z if az > 1e-9 else 1e18)
	var entry := 0.0
	while entry <= end:
		for layer: Dictionary in (_both if thin else _solid):
			var cell: Variant = layer.get(i * 4096 + k)
			if cell == null: continue
			for id: int in (cell as PackedInt32Array):
				if _stamp[id] == _tick: continue
				_stamp[id] = _tick
				var p := (lo[id] - o) * inv
				var q := (hi[id] - o) * inv
				var near := p.min(q)
				var far := p.max(q)
				var t0 := maxf(near.x, maxf(near.y, near.z))
				if t0 < 0.0 or t0 > hit_t or t0 >= minf(far.x, minf(far.y, far.z)): continue
				hit_t = t0; end = t0
				hit_box = id
				if t0 == near.x: hit_n = Vector3(-si, 0, 0)
				elif t0 == near.y: hit_n = Vector3(0, -1.0 if d.y > 0.0 else 1.0, 0)
				else: hit_n = Vector3(0, 0, -sk)
		if ti < tk:
			entry = ti; ti += dti; i += si
		else:
			entry = tk; tk += dtk; k += sk
		if entry == INF: break
	return hit_box >= 0


## Boxes whose bounds touch the sphere.
func near(p: Vector3, r: float) -> PackedInt32Array:
	var out: PackedInt32Array = []
	_tick += 1
	for i in range(floori((p.x - r) / CELL), floori((p.x + r) / CELL) + 1):
		for k in range(floori((p.z - r) / CELL), floori((p.z + r) / CELL) + 1):
			for layer in _both:
				var cell: Variant = layer.get(i * 4096 + k)
				if cell == null: continue
				for id: int in (cell as PackedInt32Array):
					if _stamp[id] == _tick: continue
					_stamp[id] = _tick
					var a := lo[id]
					var b := hi[id]
					if p.x + r > a.x and p.x - r < b.x and p.y + r > a.y and p.y - r < b.y and p.z + r > a.z and p.z - r < b.z: out.append(id)
	return out


func floor_below(p: Vector3) -> float:
	return p.y - hit_t if raycast(p, DOWN, 1000.0) else -1000.0


func contains(p: Vector3) -> bool:
	for id in near(p, 0.001):
		var a := lo[id]
		var b := hi[id]
		if p.x > a.x and p.x < b.x and p.y > a.y and p.y < b.y and p.z > a.z and p.z < b.z: return true
	return false


## Outward normal of the face of a box nearest to a point inside it.
static func face_of(p: Vector3, lo_: Vector3, hi_: Vector3) -> Vector3:
	var a := p - lo_
	var b := hi_ - p
	var best := a.x
	var n := Vector3(-1, 0, 0)
	if b.x < best: best = b.x; n = Vector3(1, 0, 0)
	if a.y < best: best = a.y; n = Vector3(0, -1, 0)
	if b.y < best: best = b.y; n = Vector3(0, 1, 0)
	if a.z < best: best = a.z; n = Vector3(0, 0, -1)
	if b.z < best: n = Vector3(0, 0, 1)
	return n
