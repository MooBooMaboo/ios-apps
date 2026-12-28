class_name CityMesh
extends Node3D
## Turns City data into a few dozen merged meshes. The look lives in the shaders.

## Window cell size in metres per facade style.
const CELLS := {City.PUNCHED: Vector2(3.1, 3.7), City.RIBBON: Vector2(2.6, 3.9), City.GLASS: Vector2(1.9, 3.8), City.PIERS: Vector2(2.5, 3.6), City.PLAIN: Vector2(2, 2), City.STEEL: Vector2(2, 2)}
const FACES := [
	[Vector3(1, 0, 0), [Vector3(1, 0, 1), Vector3(1, 0, 0), Vector3(1, 1, 0), Vector3(1, 1, 1)]],
	[Vector3(-1, 0, 0), [Vector3(0, 0, 0), Vector3(0, 0, 1), Vector3(0, 1, 1), Vector3(0, 1, 0)]],
	[Vector3(0, 0, 1), [Vector3(0, 0, 1), Vector3(1, 0, 1), Vector3(1, 1, 1), Vector3(0, 1, 1)]],
	[Vector3(0, 0, -1), [Vector3(1, 0, 0), Vector3(0, 0, 0), Vector3(0, 1, 0), Vector3(1, 1, 0)]],
	[Vector3(0, 1, 0), [Vector3(0, 1, 1), Vector3(1, 1, 1), Vector3(1, 1, 0), Vector3(0, 1, 0)]],
	[Vector3(0, -1, 0), [Vector3(0, 0, 0), Vector3(1, 0, 0), Vector3(1, 0, 1), Vector3(0, 0, 1)]],
]
var _prop := Looks.shader("prop")



var _shadows: Texture2D


func _init(city: City, shadows: Texture2D) -> void:
	_shadows = shadows
	_prop.set_shader_parameter("shadow_map", shadows)
	_facades(city)
	_ground()
	_props(city)
	_traffic()
	_shore()


func _put(mesh: Mesh, mat: Material, always := false) -> MeshInstance3D:
	var m := MeshInstance3D.new()
	m.mesh = mesh
	m.material_override = mat
	m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	m.layers = 1
	if always: m.extra_cull_margin = 16384.0
	add_child(m)
	return m


func _facades(city: City) -> void:
	var mat := Looks.shader("facade")
	mat.set_shader_parameter("shadow_map", _shadows)
	var chunks := {}                                     # 5 x 5: cheap to draw, small enough to cull behind you
	for p in city.parts:
		var c := (p.lo + p.hi) / 2.0
		var key := Vector2i(floori((c.x + City.HALF_X) / (City.HALF_X * 0.4)), floori((c.z + City.HALF_Z) / (City.HALF_Z * 0.4)))
		if not chunks.has(key): chunks[key] = []
		chunks[key].append(p)
	for list: Array in chunks.values(): _put(_boxes(list), mat)


func _boxes(parts: Array) -> ArrayMesh:
	var pos: PackedVector3Array = []
	var nor: PackedVector3Array = []
	var uv: PackedVector2Array = []
	var uv2: PackedVector2Array = []
	var col: PackedColorArray = []
	var fac: PackedFloat32Array = []
	var idx: PackedInt32Array = []
	for p: City.Part in parts:
		var size := p.hi - p.lo
		var cs: Vector2 = CELLS[p.style]
		var windows: bool = p.style <= City.PIERS
		for fi in 6:
			if fi == 5 and p.lo.y < 0.5: continue
			var flat := fi >= 4
			var n: Vector3 = FACES[fi][0]
			var wide := size.x if flat or n.z != 0.0 else size.z
			var tall := size.z if flat else size.y
			# Whole windows only: cells stretch to fit the wall.
			var nu := maxi(1, roundi(wide / cs.x))
			var nv := float(maxi(1, roundi(tall / cs.y))) if windows and not flat else tall / cs.y
			var at := pos.size()
			for k in 4:
				pos.append(p.lo + size * FACES[fi][1][k])
				nor.append(n)
				uv.append(Vector2((nu if windows else wide / cs.x) if k == 1 or k == 2 else 0.0, nv if k >= 2 else 0.0))
				uv2.append(Vector2(nu, 0 if p.lo.y < 0.5 else 1))
				col.append(Color(p.tint.x, p.tint.y, p.tint.z))
				fac.append_array([p.style, p.seed * 0.97 + fi * 0.0041, p.sun, 0.0])
			idx.append_array([at, at + 2, at + 1, at, at + 3, at + 2])
	var a := []
	a.resize(Mesh.ARRAY_MAX)
	a[Mesh.ARRAY_VERTEX] = pos; a[Mesh.ARRAY_NORMAL] = nor; a[Mesh.ARRAY_TEX_UV] = uv; a[Mesh.ARRAY_TEX_UV2] = uv2
	a[Mesh.ARRAY_COLOR] = col; a[Mesh.ARRAY_CUSTOM0] = fac; a[Mesh.ARRAY_INDEX] = idx
	var m := ArrayMesh.new()
	m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, a, [], {}, Mesh.ARRAY_CUSTOM_RGBA_FLOAT << Mesh.ARRAY_FORMAT_CUSTOM0_SHIFT)
	return m


func _ground() -> void:
	var mat := Looks.shader("ground")
	mat.set_shader_parameter("shadow_map", _shadows)
	var isle := PlaneMesh.new()
	isle.size = Vector2(City.HALF_X, City.HALF_Z) * 2.0
	_put(isle, mat, true)
	var sea := PlaneMesh.new()
	sea.size = Vector2(9000, 9000)
	sea.subdivide_width = 20; sea.subdivide_depth = 20
	_put(sea, mat, true).position.y = City.SEA
	var b := Builder.new()
	var wall := Color(0.20, 0.15, 0.20)
	for q: Array in [[0, City.HALF_Z, 2 * City.HALF_X, 1], [0, -City.HALF_Z, 2 * City.HALF_X, 1], [City.HALF_X, 0, 1, 2 * City.HALF_Z], [-City.HALF_X, 0, 1, 2 * City.HALF_Z]]:
		b.box(Vector3(q[2], 6.2, q[3]), Vector3(q[0], -2.2, q[1]), wall)
	_put(b.done(), _prop)


## Small helper that merges coloured primitives into one mesh.
class Builder:
	var st := SurfaceTool.new()
	func _init() -> void: st.begin(Mesh.PRIMITIVE_TRIANGLES)
	func add(m: PrimitiveMesh, at: Vector3, c: Color) -> Builder:
		var a := m.get_mesh_arrays()
		for i: int in a[Mesh.ARRAY_INDEX]:
			st.set_color(c); st.set_normal(a[Mesh.ARRAY_NORMAL][i]); st.add_vertex(a[Mesh.ARRAY_VERTEX][i] + at)
		return self
	func box(size: Vector3, at: Vector3, c: Color) -> Builder:
		var m := BoxMesh.new(); m.size = size
		return add(m, at, c)
	func ball(r: float, at: Vector3, c: Color) -> Builder:
		var m := SphereMesh.new(); m.radius = r; m.height = r * 1.7; m.radial_segments = 7; m.rings = 4
		return add(m, at, c)
	func tube(top: float, bottom: float, h: float, at: Vector3, c: Color) -> Builder:
		var m := CylinderMesh.new(); m.top_radius = top; m.bottom_radius = bottom; m.height = h; m.radial_segments = 12; m.rings = 0
		return add(m, at, c)
	func done() -> ArrayMesh: return st.commit()


func _scatter(mesh: Mesh, mat: Material, list: Array[Transform3D], custom: Array[Color] = []) -> void:
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_custom_data = not custom.is_empty()
	mm.use_colors = mm.use_custom_data                      # without its own colour a custom instance draws black
	mm.mesh = mesh
	mm.instance_count = list.size()
	for i in list.size():
		mm.set_instance_transform(i, list[i])
		if custom:
			mm.set_instance_custom_data(i, custom[i])
			mm.set_instance_color(i, Color.WHITE)
	var m := MultiMeshInstance3D.new()
	m.multimesh = mm; m.material_override = mat
	m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	if custom: m.custom_aabb = AABB(Vector3(-600, 0, -600), Vector3(1200, 10, 1200))
	add_child(m)


func _props(city: City) -> void:
	var dark := Color(0.10, 0.08, 0.13)
	var tree := Builder.new().box(Vector3(0.35, 3.2, 0.35), Vector3(0, 1.6, 0), Color(0.13, 0.08, 0.07)).ball(1.9, Vector3(0, 4.6, 0), Color(0.13, 0.14, 0.07)).ball(1.4, Vector3(0.9, 5.7, 0.4), Color(0.20, 0.15, 0.07)).ball(1.3, Vector3(-0.8, 5.5, -0.5), Color(0.16, 0.16, 0.08)).done()
	# Split big scatters by quarter so whole groups can be culled.
	var quarters := {}
	for t: Array in city.trees:
		var key := Vector2i(floori(t[0].x / 220.0), floori(t[0].z / 260.0))
		if not quarters.has(key): quarters[key] = [] as Array[Transform3D]
		quarters[key].append(Transform3D(Basis(Vector3.UP, t[2] * TAU).scaled(Vector3.ONE * t[1]), t[0]))
	for q: Array[Transform3D] in quarters.values(): _scatter(tree, _prop, q)

	var lamp := Builder.new().box(Vector3(0.14, 7, 0.14), Vector3(0, 3.5, 0), dark).box(Vector3(2.1, 0.1, 0.1), Vector3(0.95, 7, 0), dark).box(Vector3(0.8, 0.12, 0.26), Vector3(1.8, 6.9, 0), Color(1.0, 0.55, 0.22, 0.0)).done()
	var ls: Array[Transform3D] = []
	for l: Array in city.lamps: ls.append(Transform3D(Basis(Vector3.UP, 0.0 if l[2] > 0 else PI), Vector3(l[0], 0, l[1])))
	_scatter(lamp, _prop, ls)

	var tank := Builder.new()
	for c: Vector2 in [Vector2(-1, -1), Vector2(1, -1), Vector2(-1, 1), Vector2(1, 1)]: tank.box(Vector3(0.2, 2.6, 0.2), Vector3(c.x * 1.1, 1.3, c.y * 1.1), dark)
	tank.tube(1.7, 1.7, 3.4, Vector3(0, 4.2, 0), Color(0.26, 0.14, 0.10)).tube(0.05, 1.95, 1.5, Vector3(0, 6.6, 0), Color(0.13, 0.10, 0.13))
	var ts: Array[Transform3D] = []
	for p in city.tanks: ts.append(Transform3D(Basis(), p))
	_scatter(tank.done(), _prop, ts)
	var ms: Array[Transform3D] = []
	for m: Array in city.masts: ms.append(Transform3D(Basis.from_scale(Vector3(1, m[1], 1)), m[0]))
	_scatter(Builder.new().box(Vector3(0.5, 1, 0.5), Vector3(0, 0.5, 0), Color(0.22, 0.17, 0.24)).done(), _prop, ms)

	# Aircraft beacons
	var q := QuadMesh.new(); q.size = Vector2(3, 3)
	var bs: Array[Transform3D] = []
	for p in city.beacons: bs.append(Transform3D(Basis(), p))
	_scatter(q, Looks.shader("beacon"), bs)


func _traffic() -> void:
	var car := Builder.new().box(Vector3(1.8, 0.62, 4.3), Vector3(0, 0.62, 0), Color.WHITE).box(Vector3(1.55, 0.55, 2.2), Vector3(0, 1.15, 0.2), Color(0.05, 0.04, 0.08)).box(Vector3(1.6, 0.2, 0.06), Vector3(0, 0.72, -2.17), Color(0.95, 0.78, 0.52, 0.0)).box(Vector3(1.6, 0.2, 0.06), Vector3(0, 0.80, 2.17), Color(0.95, 0.06, 0.05, 0.0)).done()
	var r := City.Rng.new(3)
	var at: Array[Transform3D] = []
	var lanes: Array[Color] = []
	for i in range(-5, 6):
		for s: float in [-1.0, 1.0]:
			for k in 15: lanes.append(Color(i * City.PITCH_X + s * (2.1 if k % 2 else 5.7), 0, -s, r.next()))
	for j in range(-4, 5):
		for s: float in [-1.0, 1.0]:
			for k in 9: lanes.append(Color(j * City.PITCH_Z + s * 2.5, 1, s, r.next()))
	at.resize(lanes.size()); at.fill(Transform3D())
	var paint := Looks.shader("traffic")
	paint.set_shader_parameter("shadow_map", _shadows)
	_scatter(car, paint, at, lanes)


## Far shore: a low silhouette of the mainland.
func _shore() -> void:
	var b := Builder.new()
	var r := City.Rng.new(21)
	for i in 230:
		var a := r.next() * TAU
		var d := 1900.0 + r.next() * 700.0
		var h := 16.0 + r.next() ** 3 * 190.0
		var w := 26.0 + r.next() * 50.0
		b.box(Vector3(w, h, w), Vector3(sin(a) * d, h / 2.0 + City.SEA, cos(a) * d), Color(0.11, 0.08, 0.14))
	_put(b.done(), _prop)
