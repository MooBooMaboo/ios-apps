class_name SwingLine
extends RefCounted
## One swing line: flight, attachment, wrapping round building edges, winch length.

enum { IDLE, FLYING, ATTACHED }

var world: SolidWorld
var state := IDLE
var pivots: PackedVector3Array = []   ## [anchor, corner, corner...]; you swing from the last one
var outs: PackedVector3Array = []     ## for each corner, the direction away from its building
var fixed := 0.0                      ## line lying between pivots
var length := 0.0                     ## total line paid out
var tension := 0.0
var taut := false
var slip := false
var reel := 0.0                       ## current winch speed
var yank := 0.0
var age := 0.0                        ## seconds in the current state
var tip := Vector3.ZERO
var target := Vector3.ZERO
var normal := Vector3.UP
var key := -1                         ## the car or train it is stuck to, -1 for the city
var local := Vector3.ZERO             ## and where on it
var events: Array[StringName] = []

# Solver scratch, filled by Swinger
var n := Vector3.ZERO
var k := Vector3.ZERO
var km := 1.0
var stretch := 0.0
var hand_speed := 0.0
var impulse := 0.0


func _init(w: SolidWorld) -> void:
	world = w


func pivot() -> Vector3:
	return pivots[pivots.size() - 1]


func free_length() -> float:
	return length - fixed


func fire(from: Vector3, point: Vector3, face: Vector3, on := -1) -> void:
	key = on if world.movers else -1
	if key >= 0: local = point + face * T.PAD - world.movers.origin(key)
	state = FLYING
	age = 0.0
	tip = from
	normal = face
	target = point + face * T.PAD
	events.append(&"fire")


func miss(from: Vector3) -> void:
	tip = from
	events.append(&"miss")


func release() -> void:
	if state == ATTACHED: events.append(&"release")
	state = IDLE
	key = -1
	pivots.clear(); outs.clear()
	fixed = 0.0; tension = 0.0; taut = false; reel = 0.0; yank = 0.0; slip = false; age = 0.0


func fly(dt: float, hand: Vector3) -> void:
	age += dt
	var d := target - tip
	var left := d.length()
	if left > T.SHOT_SPEED * dt:
		tip += d * (T.SHOT_SPEED * dt / left)
		return
	tip = target
	state = ATTACHED
	age = 0.0
	pivots = [target]; outs = [Vector3.ZERO]
	fixed = 0.0
	length = hand.distance_to(target)
	events.append(&"attach")


## Stuck to something that drives? Go with it. False when it is gone.
func carry() -> bool:
	if key < 0 or state == IDLE: return true
	var p := world.movers.origin(key) + local
	if state == FLYING:
		if p.distance_squared_to(target) > 25.0: return false
		target = p
		return true
	if p.distance_squared_to(pivots[0]) > 25.0: return false
	if pivots.size() > 1: fixed += p.distance_to(pivots[1]) - pivots[0].distance_to(pivots[1])
	pivots[0] = p
	return true


func pull() -> Vector3:
	return world.movers.velocity(key) if key >= 0 and pivots.size() == 1 else Vector3.ZERO


## Corners slide along their edges when the far end moves, so find them afresh.
func rethread(hand: Vector3) -> void:
	if key < 0 or state != ATTACHED or pivots.size() < 2: return
	var had := pivots.size()
	var heard := events.size()
	pivots.resize(1); outs.resize(1)
	fixed = 0.0
	self.wrap(hand)
	if pivots.size() <= had: events.resize(heard)


func _blocked(a: Vector3, b: Vector3) -> bool:
	var d := b - a
	var l := d.length()
	return l >= 0.2 and world.raycast(a, d / l, l - 0.12)


## Bend round a corner when a building gets in the way, straighten when it clears.
## False means the line is hopelessly tangled and should be dropped.
func wrap(hand: Vector3) -> bool:
	if pivots.size() > 1:
		var last := pivot()
		var prev := pivots[pivots.size() - 2]
		var out := outs[outs.size() - 1]
		# The corner holds the line only while tension presses it into the building.
		var d := (hand - last).normalized() + (prev - last).normalized()
		var lift := maxf(d.x * signf(out.x), maxf(d.y * signf(out.y), d.z * signf(out.z)))
		if lift > 0.02 and not _blocked(prev, hand):
			fixed = 0.0 if pivots.size() == 2 else fixed - last.distance_to(prev)
			pivots.remove_at(pivots.size() - 1); outs.remove_at(outs.size() - 1)
	for guard in 3:
		var p := pivot()
		if not _blocked(p, hand): return true
		if pivots.size() >= 10: return false
		if not _corner(world.hit_box, p, hand) or _cp.distance_squared_to(p) < 0.0004: return true
		var spare := minf(free_length(), _cp.distance_to(hand))
		fixed += _cp.distance_to(p)
		# Going round a corner must never yank: line that is not there yet is paid out.
		length = maxf(length, fixed + spare)
		pivots.append(_cp); outs.append(_co)
		events.append(&"wrap")
	return true


var _cp := Vector3.ZERO
var _co := Vector3.ZERO

## The edge of a box lying closest to segment a-h: nearest point into _cp, outward diagonal into _co.
func _corner(id: int, a: Vector3, h: Vector3) -> bool:
	var best := INF
	var b := [world.lo[id], world.hi[id]]
	for axis in 3:
		var u := (axis + 1) % 3
		var v := (axis + 2) % 3
		for i in 2:
			for j in 2:
				var e0 := Vector3.ZERO
				e0[axis] = b[0][axis]; e0[u] = b[i][u]; e0[v] = b[j][v]
				var e1 := e0
				e1[axis] = b[1][axis]
				var c := Geometry3D.get_closest_points_between_segments(a, h, e0, e1)
				var d2 := c[0].distance_squared_to(c[1])
				if d2 < best and c[0].distance_squared_to(a) > 1e-6:
					best = d2
					_co = Vector3.ZERO
					_co[u] = 1.0 if i else -1.0
					_co[v] = 1.0 if j else -1.0
					_co *= sqrt(0.5)
					_cp = c[1] + _co * T.PAD
	return best < INF


const RINGS := [[0.05, 6], [0.11, 8], [0.18, 10], [0.26, 12]]

## Where a hand would attach if it fired now: [point, normal, assisted, mover] or []. A direct hit
## always wins; only a shot at open sky gets help, from a cone that prefers small corrections.
## all = also consider lamp posts, cars and trains.
static func pick(w: SolidWorld, from: Vector3, dir: Vector3, assist: bool, all := false) -> Array:
	var hit := w.raycast(from, dir, T.LINE_RANGE, all)
	if all and w.movers and w.movers.raycast(from, dir, w.hit_t if hit else T.LINE_RANGE):
		var m := w.movers
		return [from + dir * m.hit_t, m.hit_n, false, m.hit_key] if m.hit_t > 1.0 else []
	if hit and w.hit_t > 1.0:
		return [from + dir * w.hit_t, w.hit_n, false, -1]
	if not assist: return []
	var side := Vector3(-dir.z, 0, dir.x)
	side = side.normalized() if side.length_squared() > 1e-6 else Vector3.RIGHT
	var up := side.cross(dir).normalized()
	for ring: Array in RINGS:
		var ang: float = ring[0]
		var best := INF
		var out := []
		for i: int in ring[1]:
			var a: float = float(i) / ring[1] * TAU
			var r := dir * cos(ang) + side * (cos(a) * sin(ang)) + up * (sin(a) * sin(ang))
			if not w.raycast(from, r, T.LINE_RANGE) or w.hit_t < 6.0: continue
			var score := w.hit_t * 0.006 + (3.0 if r.y * w.hit_t < 4.0 else 0.0)
			if score < best:
				best = score
				out = [from + r * w.hit_t, w.hit_n, true, -1]
		if not out.is_empty(): return out
	return []
