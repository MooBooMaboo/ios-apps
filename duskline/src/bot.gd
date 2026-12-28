class_name Bot
extends RefCounted
## Autopilot. Plays through the same inputs a person has: two hands, trigger, grip, stick.
## Before each shot it imagines a few swings with the real physics and takes the best one.
## Sets the medal times and proves every route is flyable.

const RELEASES := [0.3, 0.5, 0.75]
var sim: Swinger
var sim_in := Swinger.Controls.new()
var side := 0
var hold := 0.0
var rest := 0.0
var plan := {}
var fwd := Vector3.FORWARD


func _init(w: SolidWorld) -> void:
	sim = Swinger.new(w)
	sim.movers = null                                        # daydreams do not drive the traffic
	sim.substep = 1.0 / 60.0


static func heading(p: Vector3, goal: Vector3, after: Variant) -> Vector3:
	var to := Vector3(goal.x - p.x, 0, goal.z - p.z)
	var dist := to.length()
	var out := to.normalized()
	if after != null and dist < 24.0:
		out = out.lerp(Vector3(after.x - p.x, 0, after.z - p.z).normalized(), (1.0 - dist / 24.0) * 0.5).normalized()
	return out


static func steer(sw: Swinger, c: Swinger.Controls, dir: Vector3) -> void:
	c.move = dir; c.look = dir
	var speed := Vector2(sw.vel.x, sw.vel.z).length()
	if speed > 6.0:
		var lat := (-sw.vel.x * dir.z + sw.vel.z * dir.x) / speed
		c.move = (c.move + Vector3(dir.z, 0, -dir.x) * lat * 2.0).limit_length(1.0)


static func swing_angle(sw: Swinger, i: int, c: Swinger.Controls, dir: Vector3) -> float:
	var d := sw.pos + c.hands[i].pos - sw.lines[i].pivot()
	return atan2(d.x * dir.x + d.z * dir.z, maxf(0.1, -d.y))


func drive(dt: float, sw: Swinger, c: Swinger.Controls, goal: Vector3, after: Variant) -> void:
	fwd = heading(sw.pos, goal, after)
	steer(sw, c, fwd)
	c.jump = sw.grounded
	rest -= dt
	var i := side
	var line := sw.lines[i]
	var hand := c.hands[i]
	if line.state == SwingLine.IDLE:
		hand.fire = false; hand.reel = false
		if rest <= 0.0 and not sw.grounded and sw.vel.y < 6.0: _shoot(sw, c, i, goal, after)
		return
	hold += dt
	if line.state != SwingLine.ATTACHED: return
	var ang := swing_angle(sw, i, c, fwd)
	hand.reel = plan.reel and ang < 0.15
	if ang > plan.release or hold > 4.0 or (ang > 0.2 and sw.vel.y < 0.0):
		hand.fire = false; hand.reel = false
		side = 1 - i; hold = 0.0; rest = 0.1


func _shoot(sw: Swinger, c: Swinger.Controls, i: int, goal: Vector3, after: Variant) -> void:
	var speed := Vector2(sw.vel.x, sw.vel.z).length()
	var h := sw.pos + c.hands[i].pos
	var found := []
	for s: float in ([1.0, -1.0] if i else [-1.0, 1.0]):
		for yaw: float in [0.0, 0.2, 0.4, 0.65]:
			for pitch: float in [0.45, 0.65, 0.85, 1.05]:
				var co := cos(pitch)
				var sn := sin(yaw * s)
				var cs := cos(yaw * s)
				var aim := Vector3((fwd.x * cs - fwd.z * sn) * co, sin(pitch), (fwd.x * sn + fwd.z * cs) * co)
				var pick := SwingLine.pick(sw.world, h, aim, false)
				if pick.is_empty(): continue
				var d: Vector3 = pick[0] - h
				if d.y < 8.0 or d.length() > 90.0: continue
				found.append([-absf(d.dot(fwd) - 10.0 - speed * 0.5) - absf(d.length() - 32.0) * 0.4, pick])
	found.sort_custom(func(a: Array, b: Array) -> bool: return a[0] > b[0])
	var best := _imagine(sw, c, i, [], 0.0, false, goal, after)
	var chosen := {}
	for f: Array in found.slice(0, 7):
		for release: float in RELEASES:
			for reel: bool in ([true, false] if speed < 26.0 else [false]):
				var score := _imagine(sw, c, i, f[1], release, reel, goal, after)
				if score > best + 1.0:
					best = score
					chosen = {target = f[1], release = release, reel = reel}
	rest = 0.12
	if chosen.is_empty():
		if found.is_empty(): side = 1 - i
		return
	plan = chosen
	c.hands[i].target = chosen.target
	c.hands[i].fire = true
	hold = 0.0


## Fly one candidate forward at a coarse step and score how it treats the next gate.
func _imagine(sw: Swinger, c: Swinger.Controls, i: int, target: Array, release: float, reel: bool, goal: Vector3, after: Variant) -> float:
	var q := sim_in
	var dt := 1.0 / 60.0
	sim.teleport(sw.pos)
	sim.vel = sw.vel
	for k in 2:
		q.hands[k].pos = c.hands[k].pos
		q.hands[k].fire = false; q.hands[k].reel = false
	q.head = c.head; q.jump = false
	var held := not target.is_empty()
	if held:
		q.hands[i].target = target; q.hands[i].fire = true
	var near := 1e9
	var hit := false
	var score := 0.0
	var tail := 0.9 if held else 1.4
	var g := goal
	var nx: Variant = after
	var prev := 1e9
	var t := 0.0
	while t < 4.5 and tail > 0.0:
		var dir := heading(sim.pos, g, nx)
		var dist := Vector2(g.x - sim.pos.x, g.z - sim.pos.z).length()
		steer(sim, q, dir)
		if held and sim.lines[i].state == SwingLine.ATTACHED:
			var ang := swing_angle(sim, i, q, dir)
			q.hands[i].reel = reel and ang < 0.15
			if ang > release or (ang > 0.2 and sim.vel.y < 0.0):
				held = false
				q.hands[i].fire = false; q.hands[i].reel = false
		sim.step(dt, q)
		for e in sim.events:
			if e.type == &"bump" or e.type == &"land": score -= 12.0 + e.speed * 2.0
		sim.events.clear()
		var d3 := (sim.pos + Vector3(0, 1.2, 0)).distance_to(g)
		near = minf(near, d3)
		if not hit and near < 7.0 and d3 > near:
			hit = true
			score += 90.0 - t * 8.0 - near * 2.0
			if nx != null: g = nx; nx = null
		elif not hit and dist > prev + 0.05 and d3 > 7.0 and prev < 20.0: score -= 1.6   # sailing past it
		prev = dist
		if sim.pos.y < g.y - 24.0: score -= 0.8
		if not held: tail -= dt
		t += dt
	var along := sim.vel.dot(heading(sim.pos, g, null))
	var high := sim.pos.y - g.y
	return score - Vector2(sim.pos.x - g.x, sim.pos.z - g.z).length() * 0.9 + minf(along, 34.0) * 1.1 - maxf(0.0, high - 14.0) * 1.5 - maxf(0.0, -high - 8.0) * 1.5
