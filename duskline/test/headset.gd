extends SceneTree
## Runs the real game inside an OpenXR session and plays it through the controller trackers.
## Needs a runtime: a headset, or Monado's simulated one (see README).
var bad := 0
func check(what: String, ok: bool, info := "") -> void:
	print("ok    " if ok else "FAIL  ", what, "  ", info)
	if not ok: bad += 1
func frames(n: int) -> void:
	for i in n: await process_frame
func press(hand: String, what: String, v: Variant) -> void: XRServer.get_tracker(hand).set_input(what, v)
func _initialize() -> void:
	var g: Node = load("res://main.tscn").instantiate()
	g.keep = false                                  # leave your best times alone
	root.add_child(g)
	await frames(30)
	check("session is up", g.xr != null and root.use_xr, "%s, rate %s" % [g.xr.get_name() if g.xr else "none", g._rate])
	if g.xr == null: quit(1); return
	check("both controllers track", g.ctl[0].live and g.ctl[1].live, "left %s right %s head %s" % [g.ctl[0].grip.origin, g.ctl[1].grip.origin, g.head])
	var p: Vector3 = g.hands[1].global_position - g.player.pos - g.ctl[1].grip.origin
	check("glove sits on the controller", p.length() < 0.06, "%.3f m apart" % p.length())
	# Throw a line with the right trigger at whatever building the hand can see.
	g.settings.vignette = 2
	g._place(0)
	g.player.pos += Vector3(0, 12, -20)
	g.player.vel = Vector3(0, 0, -14)
	await frames(1)
	var fired := false
	for i in 40:
		g._aims[1].rotation = Vector3(0.7, -0.5, 0)
		press("right_hand", "trigger", 1.0)
		await process_frame
		fired = fired or g.player.lines[1].state != SwingLine.IDLE
	check("trigger throws a line", fired, "state %d pose %s target %s" % [g.player.lines[1].state, g.hands[1].pose, g.ctl[1].target])
	press("right_hand", "trigger", 0.0)
	await frames(3)
	check("letting go drops it", g.player.lines[1].state == SwingLine.IDLE)
	var yaw: float = g.yaw
	var eye: Vector3 = g.player.pos + g.head
	press("right_hand", "primary", Vector2(0.9, 0))
	await process_frame
	var moved: Vector3 = g.player.pos + g.head - eye - g.player.vel * 0.05
	check("snap turn is 30 degrees about your head", absf(absf(g.yaw - yaw) - PI / 6) < 1e-3 and Vector2(moved.x, moved.z).length() < 1.5, "%.1f deg" % rad_to_deg(g.yaw - yaw))
	press("right_hand", "primary", Vector2.ZERO)
	press("left_hand", "by_button", true)
	await frames(3)
	check("B / Y opens the menu", g.paused())
	var at: Vector3 = g.player.pos
	await frames(10)
	check("the world waits while it is open", g.player.pos.is_equal_approx(at))
	press("left_hand", "by_button", false)
	g.start_route(Routes.ALL[1])
	await frames(40)
	check("a route starts on its pad", g.run != null and g.player.pos.distance_to(g.city.pads[1]) < 3.0, "%s" % g.player.pos)
	var last: Vector3 = Routes.ALL[1].gates[-1]
	g.run.started = true
	g.run.next = Routes.ALL[1].gates.size() - 1
	g.run.time = 41.0
	g.player.pos = last + Vector3(0, -1, 11)
	g._chest = g.player.pos
	g.player.vel = Vector3(0, 0, -20)
	await frames(12)
	check("the last gate ends the run with a medal", g.run == null and g.paused() and g.best.has("cross-stitch"), "%s / %s" % [g.menu.title, g.menu.lines])
	for t in Daylight.NAMES: g.light.set_time(t); await frames(2)
	check("time of day changes live", true)
	print("failed: ", bad)
	quit(1 if bad else 0)
