class_name Swinger
extends RefCounted
## The player: a body on two lines. pos is the rig origin (the floor under the play space).
## Input says where head and hands are relative to that origin, in world axes.

class HandInput:
	var pos := Vector3(0, 1.2, -0.35)   ## the fist that holds the line, relative to the rig
	var tip := Vector3(0, 1.2, -0.45)   ## and the fingertips
	var vel := Vector3.ZERO             ## real arm motion only
	var fire := false
	var reel := false
	var target := []                    ## [point, normal, assisted, mover] from SwingLine.pick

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

var movers: Movers                    ## null while the autopilot is only imagining
var ground_vel := Vector3.ZERO        ## what you stand on may be a train
var skid := Vector3.ZERO              ## hands dragging along a wall
var vaulting := 0.0                   ## seconds left in the climb over an edge
var hand_at: PackedVector3Array = [Vector3.ZERO, Vector3.ZERO]     ## fists, stopped by whatever they touch
var hand_n: PackedVector3Array = [Vector3.ZERO, Vector3.ZERO]      ## surface under each hand, zero = none

var _grab_key: PackedInt32Array = [-1, -1]
var _grab_local: PackedVector3Array = [Vector3.ZERO, Vector3.ZERO]
var _grab_lo: PackedVector3Array = [Vector3.ZERO, Vector3.ZERO]    ## the box each hand is on
var _grab_hi: PackedVector3Array = [Vector3.ZERO, Vector3.ZERO]
var _set := 0                         ## which hands were holding last substep
var _give := Vector3.ZERO
var _give_v := Vector3.ZERO
var _give_w := T.ARMS_GIVE
var _vault_top := 0.0
var _vault_dir := Vector3.ZERO
var _vault_speed := 0.0
var _vault_vel := Vector3.ZERO        ## of the thing you vault
var _vault_rest := 0.0
var _slap := [0.0, 0.0]
var _hand_ok: Array[bool] = [false, false]
var _was_fire: Array[bool] = [false, false]
var _was_reel: Array[bool] = [false, false]
var _was_jump := false
var _slip_turn := 0.0
var _floor := [0.0, 0.0]


func _init(w: SolidWorld) -> void:
	world = w
	movers = w.movers
	lines = [SwingLine.new(w), SwingLine.new(w)]


func teleport(p: Vector3) -> void:
	pos = p; vel = Vector3.ZERO
	for l in lines:
		l.release(); l.events.clear()
	grabbing = [false, false]; _was_fire = [false, false]; _was_reel = [false, false]
	grounded = false; air_time = 0.0; vaulting = 0.0; skid = Vector3.ZERO; ground_vel = Vector3.ZERO; _set = 0
	_hand_ok = [false, false]


## Step the movers first: they hand over where everything is at the start of this frame.
func step(dt: float, c: Controls) -> void:
	dt = minf(dt, 0.05)
	var steps := maxi(1, ceili(dt / substep - 1e-6))
	var before := vel
	_buttons(c)
	_survey(c)
	_look_for_edge(dt, c)
	for i in steps:
		if movers: _ride(dt / steps)
		_substep(dt / steps, c)
	if movers:
		for i in 2: lines[i].rethread(pos + c.hands[i].pos)
	accel = (vel - before) / dt
	_touch(dt, c)


## Cars and trains move on; whatever is stuck to them goes along.
func _ride(h: float) -> void:
	movers.advance(h)
	for i in 2:
		if not lines[i].carry(): lines[i].release()
		if grabbing[i] and _grab_key[i] >= 0:
			var p := movers.origin(_grab_key[i]) + _grab_local[i]
			var d := p - grab_at[i]
			if d.length_squared() > 25.0: grabbing[i] = false; continue
			grab_at[i] = p; _grab_lo[i] += d; _grab_hi[i] += d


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
			else: l.fire(h, hi.target[0], hi.target[1], hi.target[3] if movers and hi.target.size() > 3 else -1)
		if not hi.fire and l.state != SwingLine.IDLE:
			var swung := l.state == SwingLine.ATTACHED and l.taut
			var p := l.pivot() if swung else Vector3.ZERO
			l.release()
			if swung and c.assist: _boost(p, h)
		# Keep the grip squeezed and the hand takes hold of the first thing it reaches.
		if hi.reel and not grabbing[i] and l.state == SwingLine.IDLE and vaulting <= 0.0 and (not _was_reel[i] or (not grounded and air_time > 0.15)): _try_grab(i, h)
		if not hi.reel and grabbing[i]:
			grabbing[i] = false
			if not grabbing[1 - i]:
				var base := movers.velocity(_grab_key[i]) if _grab_key[i] >= 0 else Vector3.ZERO
				var pull := vel - base
				if skid == Vector3.ZERO: vel = base + pull * T.VAULT_GAIN
				skid = Vector3.ZERO
				if pull.length() > 1.0: events.append({type = &"throw", hand = i})
		_was_fire[i] = hi.fire; _was_reel[i] = hi.reel
	if c.jump and not _was_jump:
		if grounded:
			vel.y = T.JUMP; grounded = false
			events.append({type = &"jump"})
		elif holding():
			var i := 0 if grabbing[0] else 1
			if c.move.dot(-grab_n[i]) > 0.3 and _grab_hi[i].y < pos.y + 2.5 and _mantle(i, c): pass      # up and over
			else:                                 # kick off the wall
				vel = grab_n[i] * 6.0 + Vector3.UP * T.JUMP + (movers.velocity(_grab_key[i]) if _grab_key[i] >= 0 else Vector3.ZERO)
				grabbing = [false, false]
				skid = Vector3.ZERO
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
	var on := -1
	var a := Vector3.ZERO
	var b := Vector3.ZERO
	for id in world.near(hand, T.CLIMB_REACH):
		var d := hand - hand.clamp(world.lo[id], world.hi[id])
		var dist := d.length()
		if dist < best:
			best = dist; a = world.lo[id]; b = world.hi[id]
			n = d / dist if dist > 1e-4 else SolidWorld.face_of(hand, a, b)
	if movers:
		for k in movers.lo.size():
			var d := hand - hand.clamp(movers.lo[k], movers.hi[k])
			var dist := d.length()
			if dist < best:
				best = dist; a = movers.lo[k]; b = movers.hi[k]; on = movers.key[k]
				n = d / dist if dist > 1e-4 else SolidWorld.face_of(hand, a, b)
	if n == Vector3.ZERO: return
	var k0 := n.abs().max_axis_index()
	n = Vector3.ZERO
	n[k0] = signf((hand - (a + b) * 0.5)[k0])                 # the face, never a diagonal
	var base := movers.velocity(on) if on >= 0 else Vector3.ZERO
	grabbing[i] = true; grab_at[i] = hand; grab_n[i] = n
	_grab_key[i] = on; _grab_lo[i] = a; _grab_hi[i] = b
	if on >= 0: _grab_local[i] = hand - movers.origin(on)
	# Too fast to just stop: on a wide wall your hands drag along it first.
	var rel := vel - base
	var side := rel - n * rel.dot(n)
	var wide := (b - a) * (Vector3.ONE - n.abs())
	if not grabbing[1 - i]:
		skid = side if side.length() > T.SKID_FROM and wide.length() > 8.0 and on < 0 else Vector3.ZERO
	events.append({type = &"grab", hand = i, speed = rel.length()})


## Hands hold an edge and you are up at it: go over.
func _mantle(i: int, c: Controls) -> bool:
	var dir := _onto(i, c)
	var top := _grab_hi[i].y
	if dir == Vector3.ZERO or not _clear(pos + Vector3(c.head.x, 0, c.head.z) + dir * 0.75, top): return false
	grabbing = [false, false]
	skid = Vector3.ZERO
	_begin_vault(top, dir, 2.4, movers.velocity(_grab_key[i]) if _grab_key[i] >= 0 else Vector3.ZERO)
	return true


## From the body towards the thing a hand is holding; zero when you are above it.
func _onto(i: int, c: Controls) -> Vector3:
	var body := Vector3(pos.x + c.head.x, 0, pos.z + c.head.z)
	var d := body.clamp(Vector3(_grab_lo[i].x, 0, _grab_lo[i].z), Vector3(_grab_hi[i].x, 0, _grab_hi[i].z)) - body
	return d.normalized() if d.length() > 0.05 else Vector3.ZERO


func _begin_vault(top: float, dir: Vector3, speed: float, base: Vector3) -> void:
	_vault_top = top; _vault_dir = dir; _vault_speed = speed; _vault_vel = base
	vaulting = 0.7
	grounded = false
	events.append({type = &"vault", speed = speed})


## Room for a crouched person standing at height y here?
func _clear(at: Vector3, y: float) -> bool:
	var p := Vector3(at.x, y + 0.72, at.z)
	for id in world.near(p, 0.6):
		if world.lo[id].y < y + 1.3 and world.hi[id].y > y + 0.08 and _over(at, world.lo[id], world.hi[id], 0.2): return false
	if movers:
		for k in movers.lo.size():
			if movers.lo[k].y < y + 1.3 and movers.hi[k].y > y + 0.08 and _over(at, movers.lo[k], movers.hi[k], 0.2): return false
	return true


static func _over(p: Vector3, a: Vector3, b: Vector3, r: float) -> bool:
	return p.x > a.x - r and p.x < b.x + r and p.z > a.z - r and p.z < b.z + r


## Running at a railing, a car or a parapet, or clipping a roof edge in flight: carry on over the top.
func _look_for_edge(dt: float, c: Controls) -> void:
	_vault_rest -= dt
	if vaulting > 0.0 or _vault_rest > 0.0 or not c.assist: return
	if holding():
		for i in 2:
			if not grabbing[i] or skid != Vector3.ZERO or _grab_hi[i].y > pos.y + 1.2 or _grab_hi[i].y < pos.y + 0.2: continue
			var dir := _onto(i, c)
			if dir != Vector3.ZERO and (c.move.dot(dir) > 0.4 or c.hands[i].vel.y < -0.6) and _mantle(i, c): return
		return
	var rel := vel - ground_vel
	var hs := Vector2(rel.x, rel.z).length()
	var dir := c.move
	var most := T.VAULT_HIGH
	if not grounded:
		if hs < 3.0 or lines[0].taut or lines[1].taut or vel.y > 7.0: return
		dir = Vector3(rel.x, 0, rel.z)
		most = T.VAULT_AIR
	elif dir.length() < 0.5: return
	dir = dir.normalized()
	var body := pos + Vector3(c.head.x, 0, c.head.z)
	var ahead := body + dir * (T.BODY_RADIUS + clampf(hs * 0.075, 0.12, 0.9))
	var p := ahead + Vector3.UP * (most * 0.5 + 0.2)
	var top := -INF
	var base := Vector3.ZERO
	for id in world.near(p, most * 0.5 + 0.3):
		if _in_way(body, ahead, world.lo[id], world.hi[id], most): top = maxf(top, world.hi[id].y)
	if movers:
		for k in movers.lo.size():
			if _in_way(body, ahead, movers.lo[k], movers.hi[k], most) and movers.hi[k].y > top: top = movers.hi[k].y; base = movers.vel[k]
	if top == -INF or top > pos.y + most or not _clear(ahead + dir * 0.25, top): return
	_begin_vault(top, dir, maxf(hs, T.VAULT_OUT), base)


## A box between here and there that is too tall to step on.
func _in_way(p: Vector3, q: Vector3, a: Vector3, b: Vector3, most: float) -> bool:
	if b.y < pos.y + T.VAULT_LOW or a.y > pos.y + most: return false
	return _over(q, a, b, 0.05) or _over((p + q) * 0.5, a, b, 0.05)


## Hands stop at surfaces. Slap one hard enough and it throws you the other way.
func _touch(dt: float, c: Controls) -> void:
	for i in 2:
		_slap[i] -= dt
		var hi := c.hands[i]
		var want := pos + hi.pos
		if grabbing[i]:
			hand_at[i] = want; hand_n[i] = Vector3.ZERO; _hand_ok[i] = true
			continue
		var tip := hi.tip - hi.pos
		# Sweep from where the hand last was, carried along by the body, so nothing thin is skipped.
		var at := hand_at[i] + vel * dt if _hand_ok[i] else want
		var gap := want - at
		if gap.length() > 0.55: at = want; gap = Vector3.ZERO
		var steps := clampi(ceili(gap.length() / 0.05), 1, 8)
		var n := Vector3.ZERO
		var ids := world.near(want, 0.45 + gap.length())
		var close: PackedInt32Array = []
		if movers:
			for k in movers.lo.size():
				if want.distance_squared_to(want.clamp(movers.lo[k], movers.hi[k])) < 0.36: close.append(k)
		if ids.is_empty() and close.is_empty():
			hand_at[i] = want; hand_n[i] = n; _hand_ok[i] = true
			continue
		for s in steps:
			at += (want - at) / (steps - s)
			for id in ids:
				var m := _out(at, tip, world.lo[id], world.hi[id])
				if m != Vector3.ZERO: at += m; n = m
			for k in close:
				var m := _out(at, tip, movers.lo[k], movers.hi[k])
				if m != Vector3.ZERO: at += m; n = m
		hand_at[i] = at; _hand_ok[i] = true
		hand_n[i] = n.normalized() if n != Vector3.ZERO else n
		if n == Vector3.ZERO or not c.assist or vaulting > 0.0: continue
		var into := -hi.vel.dot(hand_n[i])
		if into > (T.SHOVE_FROM if not grounded else T.SHOVE_FROM * 1.9) and _slap[i] <= 0.0 and lines[i].state == SwingLine.IDLE:
			_slap[i] = 0.35
			var give := minf(into * T.SHOVE_GAIN, T.SHOVE_MAX)
			var now := vel.dot(hand_n[i])
			if now < give: vel += hand_n[i] * (give - now)
			if hand_n[i].y > 0.6: grounded = false
			events.append({type = &"slap", hand = i, speed = into})


## How far a hand must move to leave a box: fist and fingertips, whichever is deeper.
static func _out(at: Vector3, tip: Vector3, a: Vector3, b: Vector3) -> Vector3:
	var m := _ball_out(at, T.FIST, a, b)
	var q := _ball_out(at + tip + m, T.TIP, a, b)
	return m + q


static func _ball_out(p: Vector3, r: float, a: Vector3, b: Vector3) -> Vector3:
	var d := p - p.clamp(a, b)
	var l := d.length()
	if l >= r: return Vector3.ZERO
	if l > 1e-5: return d * ((r - l) / l)
	var n := SolidWorld.face_of(p, a, b)
	return n * (r + ((b - p).dot(n) if n.x + n.y + n.z > 0.0 else (a - p).dot(n)))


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
	_set = 0
	if vaulting > 0.0:
		_go_over(dt, c)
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


## Everything here is relative to what you stand on.
func _run(dt: float, c: Controls) -> void:
	var g := ground_vel
	var gs := Vector2(vel.x - g.x, vel.z - g.z).length()
	var m := c.move
	if gs > T.RUN_SPEED * 1.05:                              # landed fast: slide it out, steerable
		var k := maxf(0.0, gs - T.SLIDE_DECEL * dt) / gs
		vel.x = g.x + (vel.x - g.x) * k + m.x * T.STEER * dt
		vel.z = g.z + (vel.z - g.z) * k + m.z * T.STEER * dt
		return
	var d := Vector2(g.x + m.x * T.RUN_SPEED - vel.x, g.z + m.z * T.RUN_SPEED - vel.z)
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
		l.hand_speed = (c.hands[i].vel - l.pull()).dot(l.n) if l.key >= 0 else c.hands[i].vel.dot(l.n)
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
	var base := Vector3.ZERO
	var count := 0
	var mask := 0
	if skid != Vector3.ZERO:                                  # dragging down the wall, slowing
		var v := skid.length()
		skid = skid * (maxf(0.0, v - T.SKID_DECEL * dt) / v) if v > 2.5 else Vector3.ZERO
		for i in 2:
			if not grabbing[i]: continue
			grab_at[i] += skid * dt
			var a := _grab_lo[i] - Vector3.ONE * (T.CLIMB_REACH + 0.05)
			var b := _grab_hi[i] + Vector3.ONE * (T.CLIMB_REACH + 0.05)
			if grab_at[i] != grab_at[i].clamp(a, b): grabbing[i] = false      # ran out of wall
		if not holding():
			vel = skid; skid = Vector3.ZERO
			return
	for i in 2:
		if not grabbing[i]: continue
		to += grab_at[i] - c.hands[i].pos
		if _grab_key[i] >= 0: base = movers.velocity(_grab_key[i])
		count += 1; mask |= 1 << i
	to /= count
	if mask != _set:                                          # new hold: arms soak up the speed you came in with
		if _set == 0:
			_give_v = (vel - base - skid).limit_length(26.0)
			_give_w = T.ARMS_GIVE if _give_v.length() < 12.0 else T.ARMS_GIVE * 0.7
		_give = pos - to
		_set = mask
	var w := _give_w
	_give_v += (-_give * w * w - _give_v * 2.0 * w) * dt
	_give += _give_v * dt
	if _give.length_squared() < 1e-6 and _give_v.length_squared() < 1e-4: _give = Vector3.ZERO; _give_v = Vector3.ZERO
	pos = to + _give
	var meant := pos
	_collide(c)
	_give += pos - meant
	vel = base + (vel - base).lerp((pos - from) / dt - base, 1.0 - exp(-dt * 22.0)).limit_length(maxf(9.0, skid.length()))
	grounded = false; air_time = 0.0


## Up the face, then away over the top with the speed you had.
func _go_over(dt: float, c: Controls) -> void:
	vaulting -= dt
	var need := _vault_top + 0.06 - pos.y
	if need > 0.0 and vaulting > 0.0:
		var rise := clampf(need / 0.16, 3.2, 8.5)
		vel = _vault_vel + _vault_dir * minf(_vault_speed, 2.0) + Vector3.UP * rise
	else:
		vel = _vault_vel + _vault_dir * _vault_speed + Vector3.UP * 1.6
		vaulting = 0.0
		_vault_rest = 0.35
	pos += vel * dt
	var keep := vel
	_collide(c)
	vel = keep if vaulting > 0.0 else vel
	air_time += dt


## Feet, chest and head spheres against the boxes. Slide along whatever is hit.
func _collide(c: Controls) -> void:
	var r := T.BODY_RADIUS
	var top := maxf(0.9, c.head.y)
	_on_ground = false
	# One broad query round the whole body; most substeps end here.
	var mid := Vector3(pos.x + c.head.x, pos.y + top * 0.5, pos.z + c.head.z)
	var wide := top * 0.5 + r + 0.3
	var ids := world.near(mid, wide)
	var close: PackedInt32Array = []
	if movers:
		for k in movers.lo.size():
			if mid.distance_squared_to(mid.clamp(movers.lo[k], movers.hi[k])) < wide * wide: close.append(k)
	if not ids.is_empty() or not close.is_empty():
		for k in 3:
			var oy := r if k == 0 else top * 0.55 if k == 1 else top
			for id in ids: _push(c, k, oy, world.lo[id], world.hi[id], Vector3.ZERO)
			for id in close: _push(c, k, oy, movers.lo[id], movers.hi[id], movers.vel[id])
	grounded = _on_ground
	if not grounded: ground_vel = Vector3.ZERO

var _on_ground := false


func _push(c: Controls, k: int, oy: float, a: Vector3, b: Vector3, moving: Vector3) -> void:
	var r := T.BODY_RADIUS
	var p := Vector3(pos.x + c.head.x, pos.y + oy, pos.z + c.head.z)
	var n := p - p.clamp(a, b)
	var d := n.length()
	if d >= r: return
	var push := r - d
	if d > 1e-6: n /= d
	else:                                             # centre inside: leave by the nearest face
		n = SolidWorld.face_of(p, a, b)
		push = r + ((p - a).dot(-n) if n.x + n.y + n.z < 0.0 else (b - p).dot(n))
	pos += n * push
	var vn := (vel - moving).dot(n)
	if vn < 0.0:
		vel -= n * vn
		if vn < -3.0:
			events.append({type = &"land" if n.y > 0.6 else &"bump", speed = -vn})
			if moving.length() > 4.0 and n.y < 0.5: vel.y = maxf(vel.y, 4.5)      # up over the bonnet
	if n.y > 0.6 and k == 0: _on_ground = true; ground_vel = moving
