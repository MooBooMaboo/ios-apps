extends SceneTree
## Films the throw, catch, hold and release from the player's eyes.  godot -s test/grab.gd -- <out dir>
const SHOTS := [0.0, 0.05, 0.10, 0.16, 0.20, 0.24, 0.30, 0.42, 0.62, 0.84, 0.88, 0.96]
func _initialize() -> void:
	var out := OS.get_cmdline_user_args()[0]
	root.size = Vector2i(800, 700)
	root.msaa_3d = Viewport.MSAA_4X
	var city := City.new()
	var light := Daylight.new(city)
	root.add_child(light)
	light.set_time("dusk", true)
	light.update(0.01)
	root.add_child(CityMesh.new(city, light.shadow_texture()))
	var we := WorldEnvironment.new()
	we.environment = Looks.environment()
	root.add_child(we)
	var cam := Camera3D.new()
	cam.fov = 42; cam.near = 0.05; cam.far = 4000
	root.add_child(cam); cam.make_current()
	var hand := HandView.new(1)
	var view := LineView.new(1)
	root.add_child(hand); root.add_child(view)
	await process_frame
	var eye := Vector3(2, 62, 262)
	var anchor := Vector3(23, 88, 226)
	var at := eye + Vector3(0.17, -0.02, -0.46)
	var up := (anchor - at).normalized()
	# Reaching up at the anchor, the back of the hand towards you.
	var y := -up
	var x := (Vector3(0.62, 0.15, 0.85) - y * y.dot(Vector3(0.62, 0.15, 0.85))).normalized()
	var grip := Transform3D(Basis(x, y, x.cross(y)), at)
	var line := SwingLine.new(city.world)
	var t := 0.0
	var n := 0
	var dt := 1.0 / 72.0
	for i in 30: hand.update(dt, grip, 0, 0, 0, false, 0); hand.reach_from(Transform3D(Basis(), eye), 1.0)
	cam.look_at_from_position(eye, at + Vector3(0.0, 0.0, 0))
	while n < SHOTS.size():
		if t >= SHOTS[n] - 1e-4:
			view.update(0.0, line, hand)
			await process_frame
			await RenderingServer.frame_post_draw
			root.get_texture().get_image().save_png("%s/grab_%02d.png" % [out, n])
			n += 1
		t += dt
		if line.state == SwingLine.IDLE and t < 0.5 and t >= 0.03: line.fire(hand.palm(), anchor, Vector3(-1, 0, 0)); hand.set_pose(&"splay"); hand.throw_line()
		if line.state == SwingLine.FLYING:
			for k in 4: if line.state == SwingLine.FLYING: line.fly(dt / 4, hand.palm())
			if line.state == SwingLine.ATTACHED: hand.set_pose(&"hold"); hand.catch_line((anchor - hand.palm()).normalized()); view.bite(line.target, line.normal)
		elif line.state == SwingLine.ATTACHED: line.age += dt; line.tension = 40.0 * smoothstep(0.2, 0.5, t)
		if t > 0.85 and line.state == SwingLine.ATTACHED: line.release(); hand.set_pose(&"splay"); hand.throw_line()
		hand.rotor_speed = 60.0 if line.state == SwingLine.FLYING else 0.0
		hand.update(dt, grip, 1, 0, 0, line.state == SwingLine.ATTACHED, line.tension / 80.0)
		hand.reach_from(Transform3D(Basis(), eye), dt)
		view.update(dt, line, hand)
	quit()
