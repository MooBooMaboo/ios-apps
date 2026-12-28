class_name Movers
extends RefCounted
## Everything solid that moves: street traffic and the trains on the elevated line. Positions come
## from a clock, so the shaders and the physics always agree on where a car is.
##
## Traffic rides a green wave: every light runs a 16 s cycle, neighbours half a cycle apart. At 13 m/s
## (avenues) and 11 m/s (cross streets) a block takes exactly 8 s, so whoever leaves on green never
## meets red, and cross traffic never meets the avenues. The whole city repeats every 80 s.

const CYCLE := 16.0
const LOOP := 80.0
const TRAIN := 100000                 ## keys from here up are train cars

enum { SEDAN, WAGON, CAB, TRUCK, BUS }
## Per kind: solid boxes as [lo, hi]; the car drives towards -Z.
const SHAPES := {
	SEDAN: [[Vector3(-0.92, 0.22, -2.30), Vector3(0.92, 0.90, 2.30)], [Vector3(-0.74, 0.90, -0.75), Vector3(0.74, 1.42, 1.72)]],
	WAGON: [[Vector3(-0.97, 0.25, -2.36), Vector3(0.97, 1.02, 2.36)], [Vector3(-0.82, 1.02, -1.00), Vector3(0.82, 1.72, 2.26)]],
	CAB: [[Vector3(-0.92, 0.22, -2.30), Vector3(0.92, 0.90, 2.30)], [Vector3(-0.74, 0.90, -0.75), Vector3(0.74, 1.42, 1.72)]],
	TRUCK: [[Vector3(-1.05, 0.35, -3.40), Vector3(1.05, 2.25, -1.55)], [Vector3(-1.12, 0.55, -1.50), Vector3(1.12, 3.05, 3.45)]],
	BUS: [[Vector3(-1.26, 0.30, -5.70), Vector3(1.26, 3.12, 5.70)]],
}
const HALF := {SEDAN: 2.3, WAGON: 2.36, CAB: 2.3, TRUCK: 3.45, BUS: 5.7}

class Lane:
	var axis := 0                     ## 0 runs along z, 1 along x
	var off := 0.0                    ## where it lies across the other axis
	var dir := 1.0
	var speed := 13.0
	var length := 1040.0
	var cars: PackedInt32Array = []   ## front car first
	var busy := false                 ## somebody is braking; otherwise the clock says it all

var clock := 0.0
var back := 0.0                       ## seconds between now and the end of this frame
var lanes: Array[Lane] = []
var s0: PackedFloat32Array = []
var lag: PackedFloat32Array = []      ## metres behind schedule
var pace: PackedFloat32Array = []     ## present speed
var kind: PackedByteArray = []
var lane_of: PackedInt32Array = []
var tint: PackedFloat32Array = []
var changed: PackedInt32Array = []    ## cars whose lag moved this frame, for the renderer
var rail: Rail

# What the player could touch this frame.
var lo: PackedVector3Array = []
var hi: PackedVector3Array = []
var vel: PackedVector3Array = []
var key: PackedInt32Array = []
var honk := Vector3.INF               ## somebody just leaned on the horn here
var _honked := 0.0

# Last ray
var hit_t := 0.0
var hit_n := Vector3.ZERO
var hit_key := -1


func _init(r: City.Rng) -> void:
	for i in range(-5, 6):
		for d: float in [-1.0, 1.0]:
			for outer in 2:
				# Lanes keep clear of the pillars under the elevated line.
				var off := 5.7 if outer else (1.35 if i == -2 else 2.1)
				var l := _lane(0, i * City.PITCH_X - d * off, d, 13.0, 1040.0)
				for n in 5:
					for slot in 2:
						var a := r.next(); var b := r.next(); var c := r.next()
						if a > 0.76: continue
						_car(l, 13.0 * (8.0 * i + 8.0 - (0.5 + slot * 4.0 + b * 2.6)) + 208.0 * n, c, outer == 1 and slot == 0)
				_sort(l)
	for j in range(-4, 5):
		for d: float in [-1.0, 1.0]:
			var l := _lane(1, j * City.PITCH_Z + d * 2.6, d, 11.0, 880.0)
			for n in 5:
				for slot in 2:
					var a := r.next(); var b := r.next(); var c := r.next()
					if a > 0.8: continue
					_car(l, 11.0 * (8.0 * j + 8.0 - (10.5 + slot * 2.6 + b * 0.9)) + 176.0 * n, c, false)
			_sort(l)
	rail = Rail.new()


func _lane(axis: int, off: float, dir: float, speed: float, length: float) -> Lane:
	var l := Lane.new()
	l.axis = axis; l.off = off; l.dir = dir; l.speed = speed; l.length = length
	lanes.append(l)
	return l


func _car(l: Lane, at: float, rnd: float, long: bool) -> void:
	l.cars.append(s0.size())
	s0.append(fposmod(at, l.length)); lag.append(0.0); pace.append(l.speed)
	var k := fposmod(rnd * 13.7, 1.0)
	kind.append(BUS if long and k < 0.16 else TRUCK if k < 0.13 else CAB if k < 0.31 else WAGON if k < 0.58 else SEDAN)
	lane_of.append(lanes.size() - 1); tint.append(rnd)


func _sort(l: Lane) -> void:
	var list := Array(l.cars)
	list.sort_custom(func(a: int, b: int) -> bool: return s0[a] > s0[b])
	l.cars = PackedInt32Array(list)


## Distance along the lane at the end of this frame, -length/2 .. length/2.
func along(i: int) -> float:
	var l := lanes[lane_of[i]]
	return fposmod(s0[i] + l.speed * clock - lag[i], l.length) - l.length * 0.5


func _car_origin(i: int) -> Vector3:
	var l := lanes[lane_of[i]]
	var s := (along(i) - pace[i] * back) * l.dir
	return Vector3(s, 0, l.off) if l.axis else Vector3(l.off, 0, s)


func _car_vel(i: int) -> Vector3:
	var l := lanes[lane_of[i]]
	return Vector3(pace[i] * l.dir, 0, 0) if l.axis else Vector3(0, 0, pace[i] * l.dir)


## Where the thing with this key is right now, and how fast.
func origin(k: int) -> Vector3:
	return rail.origin(k - TRAIN, back) if k >= TRAIN else _car_origin(k)


func velocity(k: int) -> Vector3:
	return rail.velocity(k - TRAIN) if k >= TRAIN else _car_vel(k)


## Turn a box from "driving towards -Z" into the lane's direction.
static func _face(l: Lane, a: Vector3, b: Vector3) -> Array[Vector3]:
	if l.axis: return [Vector3(-b.z, a.y, a.x), Vector3(-a.z, b.y, b.x)] if l.dir > 0.0 else [Vector3(a.z, a.y, -b.x), Vector3(b.z, b.y, -a.x)]
	return [Vector3(-b.x, a.y, -b.z), Vector3(-a.x, b.y, -a.z)] if l.dir > 0.0 else [a, b]


## Move everything to the end of the coming frame, then list what is within reach of the player.
func step(dt: float, who: Vector3) -> void:
	clock = fposmod(clock + dt, LOOP)
	_honked -= dt
	honk = Vector3.INF
	changed.clear()
	rail.step(dt)
	lo.clear(); hi.clear(); vel.clear(); key.clear()
	back = dt                                                 # the list starts where this frame starts
	var low := who.y < 12.0
	for n in lanes.size():
		var l := lanes[n]
		var across := absf((who.z if l.axis else who.x) - l.off)
		var here := low and across < 14.0
		if l.busy or (here and across < 1.7 and who.y < 2.2): _drive(dt, l, who, here and across < 1.7 and who.y < 2.2)
		if not here: continue
		var p := (who.x if l.axis else who.z) * l.dir
		for i in l.cars:
			if absf(along(i) - p) < 14.0: _list(i, l)
	rail.list(self, who)


## The frame has moved on by h seconds.
func advance(h: float) -> void:
	back = maxf(0.0, back - h)
	for n in lo.size():
		var d := vel[n] * h
		lo[n] += d; hi[n] += d


func _list(i: int, l: Lane) -> void:
	var at := _car_origin(i)
	var v := _car_vel(i)
	for s: Array in SHAPES[kind[i]]:
		var b := _face(l, s[0], s[1])
		lo.append(at + b[0]); hi.append(at + b[1]); vel.append(v); key.append(i)


## Somebody is in the road, or the queue behind them has not cleared yet.
func _drive(dt: float, l: Lane, who: Vector3, blocked: bool) -> void:
	var p := (who.x if l.axis else who.z) * l.dir
	var count := l.cars.size()
	var late := false
	for n in count:
		var i := l.cars[n]
		var s := along(i)
		var nose := HALF[kind[i]] as float
		var room := INF
		if blocked and p > s: room = p - s - nose - 2.2
		if count > 1:
			var f := l.cars[(n - 1 + count) % count]
			var gap := fposmod(along(f) - s, l.length) - nose - (HALF[kind[f]] as float) - 1.6
			if lag[f] > 0.0 or lag[i] > 0.0: room = minf(room, gap)
		var want := l.speed * (1.3 if lag[i] > 0.0 else 1.0)
		if room < 40.0: want = minf(want, sqrt(maxf(0.0, 2.0 * 6.5 * room)))
		if blocked and p > s and room < 9.0 and pace[i] > 3.0 and _honked <= 0.0:
			honk = _car_origin(i); _honked = 1.6 + tint[i]
		var was := pace[i]
		pace[i] = move_toward(was, want, (11.0 if want < was else 4.0) * dt)
		lag[i] += (l.speed - pace[i]) * dt
		if lag[i] <= 0.0 and want >= l.speed: lag[i] = 0.0; pace[i] = l.speed
		elif lag[i] >= l.length: lag[i] -= l.length
		if lag[i] != 0.0: late = true
		changed.append(i)
	l.busy = late


## Direct ray against traffic and trains. Direction normalised; read hit_t, hit_n, hit_key.
func raycast(o: Vector3, d: Vector3, max_t: float) -> bool:
	hit_t = max_t; hit_key = -1
	var inv := Vector3(1.0 / d.x if absf(d.x) > 1e-9 else 1e18, 1.0 / d.y if absf(d.y) > 1e-9 else 1e18, 1.0 / d.z if absf(d.z) > 1e-9 else 1e18)
	# Cars live below 3.2 m: only the stretch of the ray down there matters.
	var a := 0.0
	var b := max_t
	if o.y > 3.2: a = (3.2 - o.y) * inv.y if d.y < 0.0 else INF
	elif d.y > 0.0: b = minf(b, (3.2 - o.y) * inv.y)
	if a < b:
		var p := o + d * a
		var q := o + d * b
		var small := p.min(q)
		var big := p.max(q)
		for l in lanes:
			if l.off < (small.z if l.axis else small.x) - 1.3 or l.off > (big.z if l.axis else big.x) + 1.3: continue
			var s1 := (small.x if l.axis else small.z) - 6.0
			var s2 := (big.x if l.axis else big.z) + 6.0
			for i in l.cars:
				var s := along(i) * l.dir
				if s < s1 or s > s2: continue
				var at := _car_origin(i)
				for box: Array in SHAPES[kind[i]]:
					var f := _face(l, box[0], box[1])
					_slab(o, inv, at + f[0], at + f[1], i)
	rail.raycast(self, o, d, inv)
	return hit_key >= 0


func _slab(o: Vector3, inv: Vector3, a: Vector3, b: Vector3, k: int) -> void:
	var p := (a - o) * inv
	var q := (b - o) * inv
	var near := p.min(q)
	var far := p.max(q)
	var t := maxf(near.x, maxf(near.y, near.z))
	if t < 0.0 or t >= hit_t or t >= minf(far.x, minf(far.y, far.z)): return
	hit_t = t; hit_key = k
	if t == near.x: hit_n = Vector3(-signf(inv.x), 0, 0)
	elif t == near.y: hit_n = Vector3(0, -signf(inv.y), 0)
	else: hit_n = Vector3(0, 0, -signf(inv.z))


## Two three-car trains shuttling along the elevated line, one per track.
class Rail:
	const CARS := 3
	const LENGTH := 17.0
	const PITCH := 17.7
	const STOPS: Array[float] = [-480.0, -156.0, 156.0, 480.0]
	const SPEED := 20.0
	const ACCEL := 2.4
	const DWELL := 10.0
	const FLOOR := 13.65
	const X := -2.0 * City.PITCH_X
	const TRACK := 1.8
	const DOOR := 4.2
	const DOOR_W := 0.85

	## Solid boxes of one car, relative to its middle at rail height 0. The last four are the doors.
	static var BOXES: Array = _boxes()
	var time := 0.0
	var period := 0.0
	var z: Array[float] = [0.0, 0.0]
	var v: Array[float] = [0.0, 0.0]
	var doors: Array[float] = [1.0, 1.0]       ## 1 = open
	var stopped: Array[bool] = [true, true]
	var arrived := -1                          ## train that opened its doors this frame
	var left := -1
	var _legs: Array = []                      ## [start time, from, to, seconds under way]

	static func _boxes() -> Array:
		var f := FLOOR
		var out := [
			[Vector3(-1.45, 12.85, -8.5), Vector3(1.45, f, 8.5)], [Vector3(-1.45, 15.95, -8.5), Vector3(1.45, 16.35, 8.5)],
			[Vector3(-1.45, f, -8.5), Vector3(1.45, 15.95, -8.38)], [Vector3(-1.45, f, 8.38), Vector3(1.45, 15.95, 8.5)]]
		for s: float in [-1.0, 1.0]:
			for w: Array in [[-8.5, -DOOR - DOOR_W], [-DOOR + DOOR_W, DOOR - DOOR_W], [DOOR + DOOR_W, 8.5]]:
				out.append([Vector3(minf(s * 1.45, s * 1.37), f, w[0]), Vector3(maxf(s * 1.45, s * 1.37), 15.95, w[1])])
			out.append([Vector3(minf(s * 1.37, s * 0.93), f, -2.6), Vector3(maxf(s * 1.37, s * 0.93), f + 0.46, 2.6)])
		for p: float in [-DOOR, 0.0, DOOR]: out.append([Vector3(-0.03, f, p - 0.03), Vector3(0.03, 15.95, p + 0.03)])
		for s: float in [-1.0, 1.0]:
			for d: float in [-DOOR, DOOR]: out.append([Vector3(minf(s * 1.45, s * 1.39), f, d - DOOR_W), Vector3(maxf(s * 1.45, s * 1.39), 15.95, d + DOOR_W)])
		return out

	func _init() -> void:
		var t := 0.0
		var order := [0, 1, 2, 3, 2, 1, 0]
		for k in 6:
			t += DWELL
			var a := STOPS[order[k]]
			var b := STOPS[order[k + 1]]
			var gone := 2.0 * SPEED / ACCEL + (absf(b - a) - SPEED * SPEED / ACCEL) / SPEED
			_legs.append([t, a, b, gone])
			t += gone
		period = t
		time = DWELL + 14.0
		step(0.0)

	func step(dt: float) -> void:
		time = fposmod(time + dt, period)
		arrived = -1; left = -1
		for n in 2:
			var t := fposmod(time + n * period * 0.5, period)
			z[n] = STOPS[0]; v[n] = 0.0
			var open := 0.0
			for g: Array in _legs:
				if t < g[0]:
					open = minf(clampf((g[0] - t - 0.4) / 0.9, 0.0, 1.0), clampf((t - (g[0] - DWELL) - 0.3) / 0.9, 0.0, 1.0))
					break
				var u: float = t - g[0]
				var way := signf(g[2] - g[1])
				if u < g[3]:
					var ramp := SPEED / ACCEL
					var d := 0.0
					if u < ramp: d = 0.5 * ACCEL * u * u; v[n] = ACCEL * u
					elif u < g[3] - ramp: d = 0.5 * ACCEL * ramp * ramp + SPEED * (u - ramp); v[n] = SPEED
					else: d = absf(g[2] - g[1]) - 0.5 * ACCEL * (g[3] - u) ** 2; v[n] = ACCEL * (g[3] - u)
					z[n] = g[1] + way * d
					v[n] *= way
					break
				z[n] = g[2]
			var still := v[n] == 0.0
			if doors[n] == 0.0 and open > 0.0: arrived = n
			if stopped[n] and not still: left = n
			doors[n] = open; stopped[n] = still

	func origin(k: int, back: float) -> Vector3:
		var n := k / CARS
		return Vector3(X + (TRACK if n else -TRACK), 0, z[n] - v[n] * back + (k % CARS - 1) * PITCH)

	func velocity(k: int) -> Vector3:
		return Vector3(0, 0, v[k / CARS])

	func list(m: Movers, who: Vector3) -> void:
		if absf(who.x - X) > 12.0 or who.y > 22.0 or who.y < 6.0: return
		for k in CARS * 2:
			var at := origin(k, m.back)
			if absf(who.z - at.z) > LENGTH * 0.5 + 4.0: continue
			var count := BOXES.size() - (4 if doors[k / CARS] > 0.6 else 0)
			for b in count:
				var a: Vector3 = at + BOXES[b][0]
				var c: Vector3 = at + BOXES[b][1]
				if a.z > who.z + 5.0 or c.z < who.z - 5.0: continue
				m.lo.append(a); m.hi.append(c); m.vel.append(velocity(k)); m.key.append(TRAIN + k)

	func raycast(m: Movers, o: Vector3, d: Vector3, inv: Vector3) -> void:
		for n in 2:
			var c := origin(n * CARS + 1, m.back)
			var h := PITCH * 1.5
			var p := (c + Vector3(-1.45, 12.8, -h) - o) * inv
			var q := (c + Vector3(1.45, 16.4, h) - o) * inv
			var near := p.min(q)
			var far := p.max(q)
			if maxf(near.x, maxf(near.y, near.z)) > minf(m.hit_t, minf(far.x, minf(far.y, far.z))) or minf(far.x, minf(far.y, far.z)) < 0.0: continue
			for k in range(n * CARS, n * CARS + CARS):
				var at := origin(k, m.back)
				for b in BOXES.size() - (4 if doors[n] > 0.6 else 0): m._slab(o, inv, at + BOXES[b][0], at + BOXES[b][1], TRAIN + k)
