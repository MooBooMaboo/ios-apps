class_name Fx
## The small stuff: aim marks, gates, wind and the shell for vignette and fades.


static func _node(mesh: Mesh, mat: Material, huge := false) -> MeshInstance3D:
	var m := MeshInstance3D.new()
	m.mesh = mesh
	m.material_override = mat
	m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	if huge: m.custom_aabb = AABB(Vector3.ONE * -20000, Vector3.ONE * 40000)
	return m


static func marker(side: int) -> MeshInstance3D:
	var q := QuadMesh.new()
	q.size = Vector2(2, 2)
	var mat := Looks.shader("marker")
	var c := Looks.accent(side)
	mat.set_shader_parameter("tint", Vector3(c.r, c.g, c.b))
	mat.set_shader_parameter("turn", 0.0 if side else PI / 3.0)     # both hands on one spot still read as two marks
	mat.render_priority = 20
	var m := _node(q, mat, true)
	m.visible = false
	return m


static func wind(count := 150) -> MeshInstance3D:
	var r := City.Rng.new(5)
	var pos := PackedVector3Array()
	var uv := PackedVector2Array()
	var idx := PackedInt32Array()
	for i in count:
		var v := Vector3(r.next(), r.next(), r.next())
		for k in 4:
			pos.append(v); uv.append(Vector2(-1.0 if k % 2 == 0 else 1.0, k / 2))
		idx.append_array([i * 4, i * 4 + 1, i * 4 + 2, i * 4 + 1, i * 4 + 3, i * 4 + 2])
	var a := []
	a.resize(Mesh.ARRAY_MAX)
	a[Mesh.ARRAY_VERTEX] = pos; a[Mesh.ARRAY_TEX_UV] = uv; a[Mesh.ARRAY_INDEX] = idx
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, a)
	return _node(mesh, Looks.shader("wind"), true)


static func shade() -> MeshInstance3D:
	var s := SphereMesh.new()
	s.radius = 0.5; s.height = 1.0; s.radial_segments = 24; s.rings = 12
	var mat := Looks.shader("shade")
	mat.render_priority = 100
	return _node(s, mat, true)


static func laser(side: int) -> MeshInstance3D:
	var c := CylinderMesh.new()
	c.top_radius = 0.0012; c.bottom_radius = 0.0012; c.height = 1.0; c.radial_segments = 6; c.rings = 0
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.albedo_color = Looks.accent(side)
	mat.no_depth_test = true
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.render_priority = 62
	var m := _node(c, mat, true)
	m.visible = false
	return m


## The next two gates: hexagons of floating bars, the nearer one gold with a beam above it.
class Gates:
	extends Node3D
	var _gate: Array[Node3D] = []

	func _init() -> void:
		var r := Routes.GATE_R - 1.4
		for k in 2:
			var g := Node3D.new()
			var b := CityMesh.Builder.new()
			for i in 6:
				var a := i / 6.0 * TAU
				var box := BoxMesh.new()
				box.size = Vector3(r * 0.78, 0.34, 0.6)
				var arr := box.get_mesh_arrays()
				var at := Transform3D(Basis(Vector3.BACK, -a), Vector3(sin(a), cos(a), 0) * r * 0.93)
				for j: int in arr[Mesh.ARRAY_INDEX]:
					b.st.set_color(Color(1, 1, 1, i / 6.0))
					b.st.set_normal(at.basis * arr[Mesh.ARRAY_NORMAL][j])
					b.st.add_vertex(at * arr[Mesh.ARRAY_VERTEX][j])
			var mat := Looks.shader("glow")
			mat.set_shader_parameter("tint", Vector3(1.0, 0.54, 0.10) if k == 0 else Vector3(0.44, 0.22, 0.62))
			mat.set_shader_parameter("ripple", 0.7 if k == 0 else 0.0)
			g.add_child(Fx._node(b.done(), mat))
			if k == 0:
				var c := CylinderMesh.new()
				c.top_radius = 0.5; c.bottom_radius = 0.5; c.height = 260; c.radial_segments = 8; c.rings = 12
				c.cap_top = false; c.cap_bottom = false
				var bm := Looks.shader("additive")
				bm.set_shader_parameter("tint", Vector3(1.0, 0.70, 0.20)); bm.set_shader_parameter("level", 0.010); bm.set_shader_parameter("fall", 0.016)
				var beam := Fx._node(c, bm)
				beam.position.y = 130 + r
				g.add_child(beam)
			g.visible = false
			add_child(g)
			_gate.append(g)

	func show_run(run: Routes.Run) -> void:
		for k in 2:
			var g := _gate[k]
			var p: Variant = run.gate(k) if run and not run.done else null
			g.visible = p != null
			if p == null: continue
			var list: Array = run.route.gates
			var i := run.next + k
			var prev: Vector3 = list[i - 1] if i > 0 else p + Vector3(0, 0, 1)
			var next: Vector3 = list[i + 1] if i + 1 < list.size() else p
			g.position = p
			g.rotation.y = atan2(next.x - prev.x, next.z - prev.z)
