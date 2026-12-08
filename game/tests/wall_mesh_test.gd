extends SceneTree
## Unit tests for WallMesh: valid 3D masonry geometry, outward unit normals,
## angled bevel/facet normals for light reflection, and mortar/stone vertex colors.
## Run: godot --headless --path game -s res://tests/wall_mesh_test.gd

var fails := 0


func check(name: String, ok: bool, detail := "") -> void:
	print(("✅ " if ok else "❌ ") + name + ("" if detail == "" else " (" + detail + ")"))
	if not ok:
		fails += 1


func _check_mesh(label: String, height: float, courses: int) -> void:
	var mesh := WallMesh.build(height, courses)
	check("%s has surface" % label, mesh.get_surface_count() == 1)
	var arrays := mesh.surface_get_arrays(0)
	var verts: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	var norms: PackedVector3Array = arrays[Mesh.ARRAY_NORMAL]
	var cols: PackedColorArray = arrays[Mesh.ARRAY_COLOR]
	var tris := verts.size() / 3
	check("%s polygon count" % label, tris > 100 and tris < 1500, "%d tris" % tris)
	check("%s arrays aligned" % label, verts.size() == norms.size() and verts.size() == cols.size())

	var unit_ok := true
	var angled_normals := 0
	var mortar_verts := 0
	var stone_verts := 0
	for i in verts.size():
		var n := norms[i]
		if not is_equal_approx(n.length(), 1.0):
			unit_ok = false
		if absf(n.x) < 0.99 and absf(n.y) < 0.99 and absf(n.z) < 0.99:
			angled_normals += 1
		if cols[i].r < 0.5:
			mortar_verts += 1
		else:
			stone_verts += 1
	check("%s unit normals" % label, unit_ok)
	check("%s has angled bevel/facet normals" % label, angled_normals > 50, "%d verts" % angled_normals)
	check("%s has mortar and stone" % label, mortar_verts > 0 and stone_verts > mortar_verts,
		"%d mortar, %d stone" % [mortar_verts, stone_verts])

	var aabb := mesh.get_aabb()
	check("%s horizontal bounds within relief" % label,
		aabb.position.x >= -0.6 and aabb.end.x <= 0.6 and aabb.position.z >= -0.6 and aabb.end.z <= 0.6,
		str(aabb))
	check("%s vertical bounds match height" % label,
		aabb.position.y >= -height * 0.5 - 0.01 and aabb.end.y <= height * 0.5 + 0.1,
		str(aabb))


func _check_env(label: String, mesh: ArrayMesh, min_tris: int, want_angled: bool) -> void:
	check("%s has surface" % label, mesh.get_surface_count() == 1)
	var arrays := mesh.surface_get_arrays(0)
	var verts: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	var norms: PackedVector3Array = arrays[Mesh.ARRAY_NORMAL]
	var cols: PackedColorArray = arrays[Mesh.ARRAY_COLOR]
	var tris := verts.size() / 3
	check("%s polygon count" % label, tris >= min_tris and tris < 1500, "%d tris" % tris)
	var unit_ok := true
	var angled := 0
	for i in verts.size():
		if not is_equal_approx(norms[i].length(), 1.0):
			unit_ok = false
		if absf(norms[i].x) < 0.99 and absf(norms[i].y) < 0.99 and absf(norms[i].z) < 0.99:
			angled += 1
	check("%s unit normals" % label, unit_ok)
	check("%s colors aligned" % label, cols.size() == verts.size())
	if want_angled:
		check("%s has angled bevel normals" % label, angled > 12, "%d verts" % angled)


## Vertex alpha is a stone id for the shader's mineral tint: it moves with the
## stone when a Tile is turned. One id per triangle, and stones differ.
func _check_stone_ids(label: String, mesh: ArrayMesh, min_ids: int) -> void:
	var cols: PackedColorArray = mesh.surface_get_arrays(0)[Mesh.ARRAY_COLOR]
	var one_per_tri := true
	var ids := {}
	for i in range(0, cols.size(), 3):
		var a := cols[i].a
		if not (is_equal_approx(a, cols[i + 1].a) and is_equal_approx(a, cols[i + 2].a)):
			one_per_tri = false
		if cols[i].r > 0.5:
			ids[snappedf(a, 0.001)] = true
	check("%s one stone id per triangle" % label, one_per_tri)
	check("%s stones have distinct ids" % label, ids.size() >= min_ids, "%d ids" % ids.size())


func _initialize() -> void:
	_check_stone_ids("wall", WallMesh.build(LevelView.WALL_H, 4), 16)
	_check_stone_ids("front_wall", WallMesh.build(LevelView.FRONT_WALL_H, 1), 8)
	_check_stone_ids("floor", EnvMesh.floor(), 4)
	_check_mesh("wall", LevelView.WALL_H, 4)
	_check_mesh("front_wall", LevelView.FRONT_WALL_H, 1)
	_check_env("floor", EnvMesh.floor(), 40, true)
	_check_env("door", EnvMesh.door(1.3, 2), 100, true)
	_check_env("front_door", EnvMesh.door(LevelView.FRONT_WALL_H + 0.05, 1), 80, true)
	_check_env("stairs_up", EnvMesh.stairs_up(), 50, true)
	_check_env("stairs_down", EnvMesh.stairs_down(), 60, true)
	_check_env("bars", EnvMesh.bars(LevelView.WALL_H), 40, false)
	_check_env("feature", EnvMesh.feature(), 40, true)

	var view := LevelView.new()
	root.add_child(view)
	await process_frame
	for k in ["wall", "front_wall", "floor", "door", "front_door",
			"stairs_up", "stairs_down", "bars", "feature"]:
		check("LevelView %s uses ArrayMesh" % k, view._blocks[k].multimesh.mesh is ArrayMesh)

	print("all passed" if fails == 0 else "%d failed" % fails)
	quit(1 if fails else 0)
