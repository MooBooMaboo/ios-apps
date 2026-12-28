extends SceneTree
## Lets the autopilot fly the real game and saves frames.
##   godot -s test/film.gd -- <out dir> <route> <first s> <every s> <count> <time> [menu|hud]
func _initialize() -> void:
	var a := OS.get_cmdline_user_args()
	root.size = Vector2i(1280, 800)
	var game: Node = load("res://main.tscn").instantiate()
	game.auto = true
	root.add_child(game)
	game.set_process(false)
	await process_frame
	await process_frame
	game.light.set_time(a[5], true)
	var r := int(a[1])
	game.run = Routes.Run.new(Routes.ALL[r])
	game._gates.show_run(game.run)
	game._place(Routes.ALL[r].pad)
	RenderingServer.render_loop_enabled = false
	var t := 0.0
	var next := float(a[2])
	var n := 0
	while n < int(a[4]):
		game.tick(1.0 / 72.0)
		t += 1.0 / 72.0
		if t < next: continue
		next += float(a[3])
		if a.size() > 6:
			game.auto = false
			if a[6] != "menu": game._hud_t = 0.0
			if a[6] == "menu": game.open_menu()
			game.settings.assist = true
			for i in 2: game.ctl[i].target = SwingLine.pick(game.city.world, game.player.pos + game.head, (-game.head_basis.z + Vector3(0.3 * (i * 2 - 1), 0.35, 0)).normalized(), true)
			game._show(0.0001, a[6] == "menu")
			game.auto = true
		RenderingServer.render_loop_enabled = true
		for k in 2: await process_frame
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("%s/f%d_%s_%02d.png" % [a[0], r, a[5] + ("_" + a[6] if a.size() > 6 else ""), n])
		RenderingServer.render_loop_enabled = false
		print("frame ", n, " t ", snappedf(t, 0.01), " speed ", roundi(game.player.vel.length() * 3.6), " km/h  pos ", game.player.pos.round(), " lines ", game.player.lines[0].state, game.player.lines[1].state, " poses ", game.hands[0].pose, " ", game.hands[1].pose)
		n += 1
	quit()
