extends SceneTree
## godot --headless -s test/run.gd [-- routes|unit]     Physics tests and route flights.

var failed := 0
func ok(cond: bool, name: String, info := "") -> void:
	print("%s  %s  %s" % ["ok  " if cond else "FAIL", name, info])
	if not cond: failed += 1

func rig(w: SolidWorld, assist := false) -> Array:
	var sw := Swinger.new(w)
	var c := Swinger.Controls.new()
	c.assist = assist
	for h in c.hands: h.pos = Vector3(0, 1.2, 0)
	return [sw, c]

func ceiling() -> SolidWorld:
	var w := SolidWorld.new()
	w.add(Vector3(-500, 200, -500), Vector3(500, 210, 500))
	return w

func hang(sw: Swinger, c: Swinger.Controls, l: float, deg: float) -> void:
	var a := deg_to_rad(deg)
	sw.teleport(Vector3(sin(a) * l, 200 - T.PAD - cos(a) * l - 1.2, 0))
	var hand := sw.pos + c.hands[0].pos
	c.hands[0].fire = true; sw._was_fire[0] = true
	sw.lines[0].fire(hand, Vector3(0, 200, 0), Vector3.DOWN)
	sw.lines[0].tip = sw.lines[0].target
	sw.lines[0].fly(1.0 / 240, hand)

func sim(sw: Swinger, c: Swinger.Controls, sec: float, hz := 72.0, each := Callable()) -> void:
	for i in roundi(sec * hz):
		sw.step(1.0 / hz, c)
		if each.is_valid(): each.call(i / hz)

func unit() -> void:
	var r := rig(ceiling()); var sw: Swinger = r[0]; var c: Swinger.Controls = r[1]
	hang(sw, c, 40, 12)
	var cross := []; var px := [sw.pos.x]
	sim(sw, c, 30, 72, func(t): 
		if px[0] > 0 and sw.pos.x <= 0: cross.append(t)
		px[0] = sw.pos.x)
	var period: float = (cross[-1] - cross[0]) / (cross.size() - 1)
	var theory := TAU * sqrt(40.0 / T.GRAVITY) * (1 + deg_to_rad(12) ** 2 / 16)
	ok(absf(period / theory - 1) < 0.02, "pendulum period matches theory", "%.2f s vs %.2f s" % [period, theory])

	r = rig(ceiling()); sw = r[0]; c = r[1]; hang(sw, c, 40, 70)
	var e := func() -> float: return 0.5 * sw.vel.length_squared() + T.GRAVITY * (sw.pos.y - 158.8)
	sim(sw, c, 0.5); var e0: float = e.call(); sim(sw, c, 6); var e1: float = e.call()
	ok(e1 / e0 > 0.85 and e1 / e0 <= 1.0, "raw swing loses only air drag", "keeps %.0f%% after 6 s" % (100 * e1 / e0))

	var ends := []
	for hz in [72.0, 90.0, 120.0]:
		r = rig(ceiling()); sw = r[0]; c = r[1]; hang(sw, c, 40, 60); sim(sw, c, 5, hz); ends.append(sw.pos)
	ok(ends[0].distance_to(ends[1]) < 0.6 and ends[0].distance_to(ends[2]) < 0.6, "same swing at 72, 90 and 120 Hz", "drift %.2f m" % ends[0].distance_to(ends[2]))

	var tops := []
	for reel in [false, true]:
		r = rig(ceiling()); sw = r[0]; c = r[1]; hang(sw, c, 45, 60); var best := [0.0]
		sim(sw, c, 4, 72, func(_t): c.hands[0].reel = reel and absf(sw.pos.x) < 20 and sw.lines[0].length > 30; best[0] = maxf(best[0], sw.vel.length()))
		tops.append(best[0])
	ok(tops[1] > tops[0] * 1.12, "reeling through the bottom adds speed", "%.1f -> %.1f m/s" % tops)

	var rises := []
	for v: float in [0.9, 4.0]:
		r = rig(ceiling()); sw = r[0]; c = r[1]; hang(sw, c, 30, 0); sim(sw, c, 1); var y: float = sw.pos.y
		c.hands[0].vel = Vector3(0, -v, 0)
		for k in roundi(0.5 / v * 72): sw.step(1.0 / 72, c); c.hands[0].pos.y -= v / 72
		c.hands[0].vel = Vector3.ZERO; sim(sw, c, 0.4); rises.append(sw.pos.y - y)
	ok(rises[0] > 0.35 and rises[0] < 0.7 and rises[1] > rises[0] * 1.8, "arm pull lifts 1:1, a yank lifts more", "%.2f m, %.2f m" % rises)

	r = rig(ceiling(), true); sw = r[0]; c = r[1]; sw.teleport(Vector3(18, 172, 0)); sw.vel = Vector3(-14, -30, 0)
	c.hands[0].target = [Vector3(0, 200, 0), Vector3.DOWN, false]; c.hands[0].fire = true
	var v0 := sw.vel.length(); var peak := [0.0]
	sim(sw, c, 1.2, 72, func(_t): peak[0] = maxf(peak[0], sw.accel.length()))
	ok(peak[0] < 100 and sw.vel.length() > v0 * 0.6, "catching a 33 m/s fall is firm, never a jerk", "peak %.0f m/s2, kept %.0f%%" % [peak[0], 100 * sw.vel.length() / v0])

	var w := SolidWorld.new(); w.add(Vector3(-10, 0, -10), Vector3(10, 100, 10))
	r = rig(w); sw = r[0]; c = r[1]; sw.teleport(Vector3(14, 40, 14))
	c.hands[0].target = [Vector3(10, 60, 0), Vector3.RIGHT, false]; c.hands[0].fire = true; sim(sw, c, 0.3)
	var l := sw.lines[0]; sw.pos = Vector3(-2, 40, 16); l.length = 40; l.wrap(sw.pos + c.hands[0].pos)
	ok(l.pivots.size() >= 2 and Vector2(l.pivots[1].x - 10, l.pivots[1].z - 10).length() < 0.2, "line bends round a corner", str(l.pivots))
	sw.pos = Vector3(24, 40, 6); l.wrap(sw.pos + c.hands[0].pos); l.wrap(sw.pos + c.hands[0].pos)
	ok(l.pivots.size() == 1 and l.fixed == 0.0, "and straightens again")

	w = SolidWorld.new(); w.add(Vector3(-500, -5, -500), Vector3(500, 0, 500)); w.add(Vector3(-500, 60, -2), Vector3(500, 62, 2))
	r = rig(w, true); sw = r[0]; c = r[1]; sw.teleport(Vector3(0, 40, 40)); sw.vel = Vector3(0, -5, -12)
	c.hands[0].target = [Vector3(0, 60, 0), Vector3.DOWN, false]; c.hands[0].fire = true; var low := [99.0]
	sim(sw, c, 4, 72, func(_t): low[0] = minf(low[0], sw.pos.y))
	ok(low[0] > 1.0, "ground guard keeps the swing off the street", "lowest %.1f m" % low[0])

	w = SolidWorld.new(); w.add(Vector3(-10, 0, -10), Vector3(10, 100, 0))
	r = rig(w); sw = r[0]; c = r[1]; sw.teleport(Vector3(0, 50, 0.5)); c.hands[0].pos = Vector3(-0.2, 1.7, -0.45); c.hands[0].reel = true
	sw.step(1.0 / 72, c); var y1: float = sw.pos.y
	for k in 36: c.hands[0].pos.y -= 0.5 / 36; sw.step(1.0 / 72, c)
	sim(sw, c, 0.2)
	ok(absf(sw.pos.y - y1 - 0.5) < 0.05, "climbing moves you exactly as far as your arm", "%.2f m" % (sw.pos.y - y1))

func fuzz(city: City) -> void:
	var rnd := City.Rng.new(99); var worst := 0.0; var bad := ""
	for game in 4:
		var sw := Swinger.new(city.world); var c := Swinger.Controls.new(); sw.teleport(city.starts[game].pos)
		for f in 72 * 12:
			if rnd.next() < 0.05: c.move = Vector3(rnd.next() - 0.5, 0, rnd.next() - 0.5).normalized()
			for h in c.hands:
				if rnd.next() < 0.04:
					h.fire = not h.fire
					h.target = SwingLine.pick(city.world, sw.pos + h.pos, Vector3(rnd.next() - 0.5, rnd.next() * 0.9, rnd.next() - 0.5).normalized(), true)
				if rnd.next() < 0.05: h.reel = not h.reel
				h.vel = Vector3(rnd.next() - 0.5, rnd.next() - 0.5, rnd.next() - 0.5) * (8.0 if rnd.next() < 0.05 else 0.5)
			c.jump = rnd.next() < 0.05
			sw.step(1.0 / 72, c)
			var hit := sw.events.any(func(e): return e.type != &"boost"); sw.events.clear()
			if not hit and not sw.grounded and not sw.holding(): worst = maxf(worst, sw.accel.length())
			if not sw.pos.is_finite() or not sw.vel.is_finite(): bad = "not finite"
			elif city.world.contains(sw.pos + Vector3.UP): bad = "inside a wall at %s" % sw.pos
			elif sw.vel.length() > 110: bad = "speed %.0f" % sw.vel.length()
	ok(bad == "" and worst < 260, "48 s of button mashing in the real city", bad if bad else "worst free-flight accel %.0f m/s2" % worst)

func fly(city: City, idx: int, verbose := false) -> void:
	var route: Dictionary = Routes.ALL[idx]
	var sw := Swinger.new(city.world); var c := Swinger.Controls.new(); var bot := Bot.new(city.world); var run := Routes.Run.new(route)
	var pad: Vector3 = city.starts[route.start].pos; sw.teleport(pad)
	var prev := sw.pos + Vector3(0, 1.2, 0); var top := 0.0; var bumps := 0; var t := 0.0; var us := 0; var frames := 0; var slow := 0
	while t < 120 and not run.done:
		bot.drive(1.0 / 72, sw, c, run.gate(), run.gate(1))
		var t0 := Time.get_ticks_usec(); sw.step(1.0 / 72, c); var d := Time.get_ticks_usec() - t0; us += d; frames += 1; slow = maxi(slow, d)
		var now := sw.pos + Vector3(0, 1.2, 0); var ev := run.update(1.0 / 72, prev, now, pad); prev = now; t += 1.0 / 72
		if verbose and ev: print("   ", run.next, " ", snappedf(run.time, 0.1), "s ", roundi(sw.vel.length()), " m/s")
		top = maxf(top, sw.vel.length()); bumps += sw.events.filter(func(e): return e.type == &"bump").size(); sw.events.clear()
	ok(run.done, "autopilot flies %s" % route.name, "%.2f s, top %d km/h, %d bumps, physics %.2f ms/frame avg, %.2f worst" % [run.time, roundi(top * 3.6), bumps, us / 1000.0 / frames, slow / 1000.0])

func _init() -> void:
	var what := OS.get_cmdline_user_args(); var city := City.new()
	print("solids ", city.world.lo.size(), "  parts ", city.parts.size())
	if what.is_empty() or "unit" in what: unit(); fuzz(city)
	for i in 3: if what.is_empty() or str(i) in what: fly(city, i, "-v" in what)
	print("failed: ", failed); quit(1 if failed else 0)
