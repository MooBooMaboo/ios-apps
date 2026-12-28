extends SceneTree
## Renders still views of the city.  godot -s test/look.gd -- <out dir> <time> [views...]
var views := [
	["canyon", Vector3(0, 52, 330), Vector3(0, 40, 0)],
	["street", Vector3(-6, 3, 250), Vector3(20, 16, 120)],
	["roof", Vector3(-30, 150, 120), Vector3(60, 60, -200)],
	["close", Vector3(4, 30, 200), Vector3(31, 30, 178)],
	["pad", Vector3(0, 45.7, 415), Vector3(0, 42, 300)],
	["down", Vector3(0, 90, 60), Vector3(8, 0, 20)],
]
func _initialize() -> void:
	var out: String = OS.get_cmdline_user_args()[0]
	root.size = Vector2i(1200, 750)
	root.msaa_3d = Viewport.MSAA_4X
	var t := Time.get_ticks_msec()
	var city := City.new()
	var t1 := Time.get_ticks_msec()
	var light := Daylight.new(city)
	root.add_child(light)
	root.add_child(CityMesh.new(city, light.shadow_texture()))
	print("city ", t1 - t, " ms, mesh ", Time.get_ticks_msec() - t1, " ms, parts ", city.parts.size())
	var we := WorldEnvironment.new()
	we.environment = Looks.environment()
	root.add_child(we)
	var cam := Camera3D.new()
	cam.fov = 75; cam.far = 4000; cam.near = 0.05
	root.add_child(cam)
	cam.make_current()
	var only := OS.get_cmdline_user_args().slice(2)
	var time: String = OS.get_cmdline_user_args()[1]
	light.set_time(time, true)
	light.update(0.01)
	for v: Array in views:
		if only and v[0] not in only: continue
		cam.look_at_from_position(v[1], v[2])
		for i in 3: await process_frame
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(out + "/v_" + time + "_" + v[0] + ".png")
		print(v[0], " draws ", Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME), " tris ", Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME))
	quit()
