extends SceneTree
## Renders the gloves in every pose.  godot -s test/hands.gd -- <out dir> [names...]
const VIEWS := {
	back = [Vector3(1, -0.15, -0.35), Vector3(0, -1, 0)], palm = [Vector3(-1, -0.12, 0.25), Vector3(0, -1, 0)],
	thumb = [Vector3(0.25, -0.35, -1), Vector3(0, -1, 0)], top = [Vector3(0.9, 0.75, -0.55), Vector3(0, -1, 0)],
}
func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	var out := args[0]
	root.size = Vector2i(700, 800)
	root.msaa_3d = Viewport.MSAA_4X
	var we := WorldEnvironment.new()
	we.environment = Looks.environment()
	root.add_child(we)
	var cam := Camera3D.new()
	cam.fov = 26; cam.near = 0.05; cam.far = 4000
	root.add_child(cam); cam.make_current()
	RenderingServer.global_shader_parameter_set("sunlit", 0.7)
	for a in args.slice(1):                       # pose:view:side:zoom
		var s := a.split(":")
		var side := int(s[2])
		var h := HandView.new(side)
		root.add_child(h)
		h.settle(s[0])
		h.bend_to(Vector3(0, 1, 0), 1.0)
		var zoom := float(s[3]) if s.size() > 3 else 1.0
		var v: Array = VIEWS[s[1]]
		var mid := h.side_of(Vector3(0.03, -0.03, 0.0) if s[1] != "top" else Vector3(0.05, 0.06, 0.0))
		var d: Vector3 = h.side_of(v[0].normalized())
		# Stand the hand upright in the world: fingers up.
		h.transform = Transform3D(Basis(Vector3(0, 0, 1), PI).rotated(Vector3.UP, 0.0), Vector3(0, 100, 0))
		cam.look_at_from_position(h.transform * (mid + d * 0.62 * zoom), h.transform * mid, Vector3.UP)
		for i in 3: await process_frame
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("%s/h_%s_%s_%d.png" % [out, s[0], s[1], side])
		h.free()
	quit()
