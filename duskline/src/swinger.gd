class_name Swinger
extends RefCounted
## The player: a body on two lines. pos is the rig origin (the floor under the play space).
## Input says where head and hands are relative to that origin, in world axes.

class HandInput:
	var pos := Vector3(0, 1.2, -0.35)   ## the fist that holds the line, relative to the rig
	var vel := Vector3.ZERO             ## real arm motion only
	var fire := false
	var reel := false
	var target := []                    ## [point, normal, assisted] from SwingLine.pick

class Controls:
	var head := Vector3(0, 1.65, 0)
	var look := Vector3(0, 0, -1)       ## where you face, horizontal
	var move := Vector3.ZERO            ## stick, world axes, length 0..1
	var jump := false
	var assist := true                  ## false = raw physics
	var hands: Array[HandInput] = [HandInput.new(), HandInput.new()]
	func _init() -> void:
		hands[0].pos.x = -0.25; hands[1].pos.x = 0.25

var world: SolidWorld
var pos := Vector3.ZERO
var vel := Vector3.ZERO
var lines: Array[SwingLine]
var grabbing: Array[bool] = [false, false]
var grab_at: PackedVector3Array = [Vector3.ZERO, Vector3.ZERO]
var grab_n: PackedVector3Array = [Vector3.UP, Vector3.UP]
var grounded := false
var air_time := 0.0
var accel := Vector3.ZERO
var wall_near := 0.0
var events: Array[Dictionary] = []
var substep := T.SUBSTEP              ## the autopilot plans with a coarser one

var _was_fire: Array[bool] = [false, false]
var _was_reel: Array[bool] = [false, false]
var _was_jump := false
var _slip_turn := 0.0
var _floor := [0.0, 0.0]


func _init(w: SolidWorld) -> void:
	world = w
	lines = [SwingLine.new(w), SwingLine.new(w)]


func teleport(p: Vector3) -> void:
	pos = p; vel = Vector3.ZERO
	for l in lines:
		l.release(); l.events.clear()
	grabbing = [false, false]; _was_fire = [false, false]; _was_reel = [false, false]
	grounded = false; air_time = 0.0


func step(dt: float, c: Controls) -> void:
	dt = minf(dt, 0.05)
	var steps := maxi(1, ceili(dt / substep - 1e-6))
	var before := vel
	_buttons(c)
	_survey(c)
	for i in steps: _substep(dt / steps, c)
	accel = (vel - before) / dt


func holding() -> bool:
	return grabbing[0] or grabbing[1]


func _buttons(c: Controls) -> void:
	for i in 2:
		var hi := c.hands[i]
		var l := lines[i]
		var h := pos + hi.pos
		if hi.fire and not _was_fire[i]:
			grabbing[i] = false
			if hi.target.is_empty(): l.miss(h)
			else: l.fire(h, hi.target[0], hi.target[1])
		if not hi.fire and l.state != SwingLine.IDLE:
			var swung := l.state == SwingLine.ATTACHED and l.taut
			var p := l.pivot() if swung else Vector3.ZERO
			l.release()
			if swung and c.assist: _boost(p, h)
		if hi.reel and not _was_reel[i] and l.state == SwingLine.IDLE: _try_grab(i, h)
		if not hi.reel and grabbing[i]:
			grabbing[i] = false
			if not grabbing[1 - i]:
				vel *= T.VAULT_GAIN
				events.append({type = &"vault", hand = i})
		_was_fire[i] = hi.fire; _was_reel[i] = hi.reel
	if c.jump and not _was_jump:
		if grounded:
			vel.y = T.JUMP; grounded = false
			events.append({type = &"jump"})
		elif holding():                       # kick off a wall you are holding
			vel = (grab_n[0] if grabbing[0] else grab_n[1]) * 6.0 + Vector3.UP * T.JUMP
			grabbing = [false, false]
			events.append({type = &"jump"})
	_was_jump = c.jump


## Letting go while rising past the bottom of the arc pays a little extra.
func _boost(p: Vector3, hand: Vector3) -> void:
	var speed := vel.length()
	if vel.y < 2.0 or speed < 8.0: return
	var past := acos(clampf(-(hand - p).normalized().y, -1.0, 1.0))   # angle from hanging straight down
	var q := smoothstep(0.3, 0.65, past) * (1.0 - smoothstep(1.15, 1.5, past)) * (1.0 - smoothstep(T.BOOST_MAX_SPEED * 0.7, T.BOOST_MAX_SPEED, speed))
	if q <= 0.05: return
	vel *= 1.0 + T.RELEASE_BOOST * q / speed
	events.append({type = &"boost", q = q})


func _try_grab(i: int, hand: Vector3) -> void:
	var best := T.CLIMB_REACH
	var n := Vector3.ZERO
	for id in world.near(hand, T.CLIMB_REACH):
		var d := hand - hand.clamp(world.lo[id], world.hi[id])
		var dist := d.length()
		if dist < best:
			best = dist
			n = d / dist if dist > 1e-4 else world.nearest_face(hand, id)
	if n == Vector3.ZERO: return
	grabbing[i] = true; grab_at[i] = hand; grab_n[i] = n
	events.append({type = &"grab", hand = i})


## Slow-changing surroundings, looked up once a frame instead of once a substep.
func _survey(c: Controls) -> void:
	wall_near = 0.0
	_slip_turn = 0.0
	var hs := Vector2(vel.x, vel.z).length()
	if c.assist and not grounded and hs > 7.0: _slip_turn = _slip(c, hs)
	for i in 2:
		if lines[i].state == SwingLine.ATTACHED and c.assist and vel.y < 1.0:
			_floor[i] = world.floor_below(Vector3(pos.x + vel.x * 0.35, pos.y + 0.5, pos.z + vel.z * 0.35))


## Look down the path; if it grazes a wall, turn along it. Head-on hits are left alone.
func _slip(c: Controls, hs: float) -> float:
	var a := pos + Vector3(c.head.x, c.head.y * 0.6, c.head.z)
	var dir := Vector3(vel.x / hs, 0, vel.z / hs)
	var by := 0.0
	var look := hs * T.SLIP_LOOK + T.SLIP_MARGIN
	if world.raycast(a, dir, look) and world.hit_n.y == 0.0:
		var n := world.hit_n
		var into := -(dir.x * n.x + dir.z * n.z)              # 1 = head-on
		if into < 0.88:
			by = signf(-dir.z * n.x + dir.x * n.z) * (1.0 - world.hit_t / look) * (1.0 - smoothstep(0.6, 0.88, into))
	for s: float in [-1.0, 1.0]:                             # keep an arm's length from walls alongside
		if world.raycast(a, Vector3(-dir.z * s, 0, dir.x * s), T.SLIP_MARGIN):
			var k := 1.0 - world.hit_t / T.SLIP_MARGIN
			by -= s * k * 0.5
			wall_near = maxf(wall_near, k)
	return clampf(by, -1.0, 1.0)


func _substep(dt: float, c: Controls) -> void:
	for i in 2:
		if lines[i].state == SwingLine.FLYING: lines[i].fly(dt, pos + c.hands[i].pos)
	if holding():
		_climb(dt, c)
		return

	vel.y -= T.GRAVITY * dt
	var speed := vel.length()
	var drag := T.DRAG * speed
	if speed > T.FALL_SOFT_CAP: drag += T.FALL_CAP_DRAG * (speed - T.FALL_SOFT_CAP)
	vel /= 1.0 + drag * dt

	if grounded: _run(dt, c)
	else: _fly(dt, c)

	for i in 2:
		if lines[i].state == SwingLine.ATTACHED: _winch(i, dt, c)
	_solve(dt, c)
	pos += vel * dt
	for i in 2:
		var l := lines[i]
		if l.state == SwingLine.ATTACHED and not l.wrap(pos + c.hands[i].pos): l.release()
	_collide(c)
	air_time = 0.0 if grounded else air_time + dt


func _run(dt: float, c: Controls) -> void:
	var gs := Vector2(vel.x, vel.z).length()
	var m := c.move
	if gs > T.RUN_SPEED * 1.05:                              # landed fast: slide it out, steerable
		var k := maxf(0.0, gs - T.SLIDE_DECEL * dt) / gs
		vel.x = vel.x * k + m.x * T.STEER * dt
		vel.z = vel.z * k + m.z * T.STEER * dt
		return
	var d := Vector2(m.x * T.RUN_SPEED - vel.x, m.z * T.RUN_SPEED - vel.z)
	d = d.limit_length((6.0 if lines[0].taut or lines[1].taut else T.RUN_ACCEL) * dt)
	vel.x += d.x; vel.z += d.y


func _fly(dt: float, c: Controls) -> void:
	var m := c.move
	var hs := Vector2(vel.x, vel.z).length()
	if m.length_squared() > 0.01:
		if hs > 3.0:
			var fx := vel.x / hs
			var fz := vel.z / hs
			var fwd := m.x * fx + m.z * fz
			_turn((-m.x * fz + m.z * fx) * T.STEER * dt / maxf(hs, 8.0))
			var push := fwd * T.AIR_PUSH * dt * ((1.0 - smoothstep(T.AIR_PUSH_MAX_SPEED * 0.6, T.AIR_PUSH_MAX_SPEED, hs)) if fwd > 0.0 else 1.4)
			vel.x += fx * push; vel.z += fz * push
		else:
			vel.x += m.x * T.AIR_PUSH * 1.6 * dt; vel.z += m.z * T.AIR_PUSH * 1.6 * dt
	if _slip_turn != 0.0 and hs > 7.0: _turn(_slip_turn * T.SLIP_ACCEL * dt / hs)


## Rotate horizontal velocity. Speed is untouched.
func _turn(ang: float) -> void:
	var co := cos(ang)
	var sn := sin(ang)
	var x := vel.x
	vel.x = x * co - vel.z * sn
	vel.z = x * sn + vel.z * co


func _winch(i: int, dt: float, c: Controls) -> void:
	var l := lines[i]
	var hi := c.hands[i]
	l.age += dt
	var h := pos + hi.pos
	var p := l.pivot()
	var dist := maxf(h.distance_to(p), 1e-3)
	var n := (h - p) / dist

	# Grip: powered reel, ramped so it never starts with a jolt and eased when the line is loaded.
	var want := T.REEL_SPEED * (1.0 - smoothstep(T.REEL_TENSION_LIMIT * 0.6, T.REEL_TENSION_LIMIT, l.tension)) if hi.reel else 0.0
	l.reel += clampf(want - l.reel, -T.REEL_SPEED * dt / 0.12, T.REEL_SPEED * dt / T.REEL_RAMP)
	var cut := l.reel

	# Yank: arm speed away from the anchor, multiplied.
	l.yank = maxf(0.0, hi.vel.dot(n) - T.YANK_THRESHOLD)
	cut += l.yank * T.YANK_GAIN

	if l.free_length() - dist > 0.05: cut += T.SLACK_TAKE_UP     # loose line comes in by itself

	# Ground guard: on the way down, shorten towards an arc that clears what is below.
	if c.assist and vel.y < 1.0 and not grounded and p.y > h.y:
		var most: float = p.y - _floor[i] - T.GUARD_CLEARANCE - hi.pos.y
		var over := l.free_length() - maxf(most, 4.0)
		if over > 0.0: cut += minf(T.GUARD_RATE, over * 4.0)
	l.length = maxf(l.fixed + T.MIN_LENGTH, l.length - cut * dt)


## Lines only pull. Each is a soft one-sided distance constraint on the hand, so arm motion, body
## motion and winch all meet in the same equation. Solved together when both are out.
func _solve(dt: float, c: Controls) -> void:
	var active: Array[SwingLine] = []
	for i in 2:
		var l := lines[i]
		l.taut = false; l.tension = 0.0
		if l.state != SwingLine.ATTACHED: continue
		var d := pos + c.hands[i].pos - l.pivot()
		var dist := d.length()
		l.n = d / maxf(dist, 1e-3)
		l.stretch = dist - l.free_length()
		l.hand_speed = c.hands[i].vel.dot(l.n)
		l.impulse = 0.0
		if l.stretch > -0.5:
			active.append(l)
			_keel(l, c)
	if active.is_empty(): return

	var v0 := vel
	var w := TAU * T.ROPE_HZ
	var a1 := 2.0 * T.ROPE_DAMPING + dt * w
	var a2 := dt * w * a1
	var a3 := 1.0 / (1.0 + a2)
	var cap := T.MAX_TENSION * dt
	for it in (6 if active.size() > 1 else 1):
		for l in active:
			var cdot := vel.dot(l.n) + l.hand_speed
			var j := cdot + l.stretch / dt if l.stretch <= 0.0 else a2 * a3 * (cdot + (w / a1) * l.stretch) - a3 * l.impulse
			var next := clampf(l.impulse + j, 0.0, cap)
			vel += l.k * ((l.impulse - next) / l.km)
			l.impulse = next
	for l in active:
		l.tension = l.impulse / dt
		l.taut = l.impulse > 1e-6
		l.slip = false
		if l.impulse >= cap * 0.999:                          # clutch slips
			var out := vel.dot(l.n) + l.hand_speed
			if out > 0.0: l.length += out * dt; l.slip = true

	# Catch: when a line stops outward motion, most of that speed is steered into the swing instead
	# of vanishing. Falling dead straight under the anchor still just stops you.
	if active.size() == 1 and active[0].taut:
		var l := active[0]
		var before := v0.length_squared()
		var after := vel.length_squared()
		if after < before:
			var side := vel - l.n * vel.dot(l.n)
			var vt := side.length()
			var share := smoothstep(0.04, 0.35, vt / sqrt(before))
			if vt > 1.0 and share > 0.0:
				var out := v0.dot(l.n)
				var keep := 1.0 - (1.0 - T.CATCH_KEEP) * smoothstep(0.4, 2.0, out) if c.assist else (1.0 if out < 0.4 else 0.0)
				vel += side * (minf(T.REDIRECT_MAX * dt, sqrt(vt * vt + (before - after) * keep * share) - vt) / vt)


## l.k is the direction the line may push you in; l.km its share along the line itself.
func _keel(l: SwingLine, c: Controls) -> void:
	l.k = l.n; l.km = 1.0
	var hs := Vector2(vel.x, vel.z).length()
	if not c.assist or grounded or hs < 3.0: return
	var side := Vector3(-vel.z / hs, 0, vel.x / hs)            # sideways, pointed at the anchor
	var off := -l.n.dot(side)
	if off < 0.0: off = -off; side = -side
	if off < 1e-3: return
	var wants := maxf(c.look.dot(side), c.move.dot(side) * 0.8)
	var amount := T.KEEL * smoothstep(3.0, 9.0, hs) * (1.0 - smoothstep(0.22, 0.6, wants))
	amount = minf(amount, 0.55 / (off * off))                  # never fake more than about half the pull
	l.k += side * (amount * off)
	l.km = l.k.dot(l.n)


func _climb(dt: float, c: Controls) -> void:
	var from := pos
	var to := Vector3.ZERO
	var count := 0
	for i in 2:
		if grabbing[i]: to += grab_at[i] - c.hands[i].pos; count += 1
	pos = pos.lerp(to / count, 1.0 - exp(-dt * 60.0))
	_collide(c)
	vel = vel.lerp((pos - from) / dt, 1.0 - exp(-dt * 22.0)).limit_length(9.0)
	grounded = false; air_time = 0.0


## Feet, chest and head spheres against the boxes. Slide along whatever is hit.
func _collide(c: Controls) -> void:
	var r := T.BODY_RADIUS
	var top := maxf(0.9, c.head.y)
	var ground := false
	# One broad query round the whole body; most substeps end here.
	var mid := Vector3(pos.x + c.head.x, pos.y + top * 0.5, pos.z + c.head.z)
	var ids := world.near(mid, top * 0.5 + r + 0.3)
	if not ids.is_empty():
		for k in 3:
			var oy := r if k == 0 else top * 0.55 if k == 1 else top
			for id in ids:
				var p := Vector3(pos.x + c.head.x, pos.y + oy, pos.z + c.head.z)
				var n := p - p.clamp(world.lo[id], world.hi[id])
				var d := n.length()
				if d >= r: continue
				var push := r - d
				if d > 1e-6: n /= d
				else:                                             # centre inside: leave by the nearest face
					n = world.nearest_face(p, id)
					push = r + (minf((p - world.lo[id]).dot(-n), INF) if n.x + n.y + n.z < 0.0 else (world.hi[id] - p).dot(n))
				pos += n * push
				var vn := vel.dot(n)
				if vn < 0.0:
					vel -= n * vn
					if vn < -3.0: events.append({type = &"land" if n.y > 0.6 else &"bump", speed = -vn})
				if n.y > 0.6 and k == 0: ground = true
	grounded = ground
