class_name Grove
extends Node3D

## Seed 1701. Keep ground contacts resident while streaming the draw batches.
const SIDE := 64.0
const DETAIL := 130.0
const RANGE_M := 840.0
const MARGIN := 16.0
const BARK := Color(0.135, 0.076, 0.041, 0.25)
const NEEDLES := Color(0.054, 0.108, 0.051, 1.0)
const STONE := Color(0.195, 0.178, 0.161, 0.0)

class Cell:
	var body := StaticBody3D.new()
	var trees: Array[Transform3D] = []
	var stones: Array[Transform3D] = []
	var canopy := MultiMeshInstance3D.new()
	var rocks := MultiMeshInstance3D.new()
	var tier := 0

var pine_count := 0
var boulder_count := 0
var active_cells := 0
var detail_cells := 0
var _cells: Dictionary = {}
var _focus := Vector2(-5000, -5000)
var _material := ShaderMaterial.new()
var _near: ArrayMesh
var _far: ArrayMesh
var _stone: ArrayMesh
var _rock_points := PackedVector3Array()


func build(land: Landscape, scatter: Dictionary) -> void:
	if not _cells.is_empty():
		push_error("Build the grove once per island.")
		return
	_material.shader = preload("res://grove.gdshader")
	_material.set_shader_parameter("stone_tex", preload("res://stone.jpg"))
	_material.set_shader_parameter("bark_tex", preload("res://bark.jpg"))
	_near = _pine(true)
	_far = _pine(false)
	_stone = _boulder()
	pine_count = scatter.pine.size()
	boulder_count = scatter.boulder.size()
	_place(land, scatter.pine, true)
	_place(land, scatter.boulder, false)
	# Register one finished compound per cell rather than rebuilding it per tree.
	for entry in _cells.values():
		var cell: Cell = entry
		add_child(cell.body)


func _place(land: Landscape, rows: Array, trees: bool) -> void:
	# Shape sizes are shared by integer scale percentage, never scaled bodies.
	var shapes: Dictionary = {}
	for row in rows:
		var x := float(row[0])
		var z := float(row[1])
		var key := Vector2i(floori(x / SIDE), floori(z / SIDE))
		var cell: Cell = _cells.get(key)
		if cell == null:
			cell = Cell.new()
			_cells[key] = cell
			cell.body.position = Vector3(key.x + 0.5, 0, key.y + 0.5) * SIDE
			cell.body.add_child(cell.canopy)
			cell.body.add_child(cell.rocks)
		var pct := int(row[3])
		var size := pct * 0.01
		var turn := Basis(Vector3.UP, -deg_to_rad(float(row[2])))
		var p := Vector3(x, land.height_at(x, z), z) - cell.body.position
		var draw := Transform3D(turn.scaled(Vector3.ONE * size), p)
		if trees:
			cell.trees.append(draw)
			p.y += 3.9 * size
		else:
			cell.stones.append(draw)
		if not shapes.has(pct):
			if trees:
				var trunk := CylinderShape3D.new()
				trunk.radius = 0.22 * size
				trunk.height = 9.2 * size
				shapes[pct] = trunk
			else:
				var stone := ConvexPolygonShape3D.new()
				var hull := PackedVector3Array()
				for point in _rock_points:
					hull.append(point * size)
				stone.points = hull
				shapes[pct] = stone
		var id := cell.body.create_shape_owner(cell.body)
		cell.body.shape_owner_set_transform(id, Transform3D(turn, p))
		cell.body.shape_owner_add_shape(id, shapes[pct])


func update_focus(point: Vector3, time_s: float = 0.0) -> void:
	_material.set_shader_parameter("seconds", time_s)
	var here := Vector2(point.x, point.z)
	if here.distance_squared_to(_focus) < 16.0:
		return
	_focus = here
	active_cells = 0
	detail_cells = 0
	for entry in _cells.values():
		var cell: Cell = entry
		var centre := cell.body.position
		var d := here.distance_to(Vector2(centre.x, centre.z))
		var tier := 0
		if d < RANGE_M + (MARGIN if cell.tier > 0 else 0.0):
			tier = 2 if d < DETAIL + (MARGIN if cell.tier == 2 else 0.0) else 1
			active_cells += 1
			if tier == 2:
				detail_cells += 1
		if tier != cell.tier:
			cell.tier = tier
			_stream(cell.canopy, cell.trees, _near if tier == 2 else _far, tier)
			_stream(cell.rocks, cell.stones, _stone, tier)


func _stream(batch: MultiMeshInstance3D, poses: Array[Transform3D], mesh: Mesh, tier: int) -> void:
	if poses.is_empty():
		return
	if tier == 0:
		batch.multimesh = null
		return
	batch.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_DOUBLE_SIDED if tier == 2 else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	if batch.multimesh != null:
		batch.multimesh.mesh = mesh
		return
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = mesh
	mm.use_colors = true
	mm.instance_count = poses.size()
	for i in range(poses.size()):
		var p := poses[i].origin
		var tint := 0.5 + 0.5 * sin(p.x * 11.1 + p.z * 2.7)
		mm.set_instance_color(i, Color(0.68 + 0.32 * tint, 0.76 + 0.24 * tint, 0.96 - 0.19 * tint))
		mm.set_instance_transform(i, poses[i])
	# Cover the widest per-tree crown variation and the wind displacement.
	batch.extra_cull_margin = 1.3
	batch.multimesh = mm


func _face(tool: SurfaceTool, a: Vector3, b: Vector3, c: Vector3, hint: Vector3, paint: Color) -> void:
	var n := (c - a).cross(b - a).normalized()
	if n.dot(hint) < 0.0:
		var swap := b
		b = c
		c = swap
	tool.set_color(paint)
	tool.add_vertex(a)
	tool.add_vertex(b)
	tool.add_vertex(c)


func _shade(paint: Color, amount: float) -> Color:
	return Color(paint.r * amount, paint.g * amount, paint.b * amount, paint.a)


func _join(tool: SurfaceTool, lower: PackedVector3Array, upper: PackedVector3Array, paint: Color) -> void:
	for i in range(lower.size()):
		var j := (i + 1) % lower.size()
		var hint := Vector3(lower[i].x, 0.0, lower[i].z)
		_face(tool, lower[i], lower[j], upper[j], hint, paint)
		_face(tool, lower[i], upper[j], upper[i], hint, paint)


func _frond(tool: SurfaceTool, start: Vector3, rib: Vector3, wing: Vector3, paint: Color, shoulder: Vector2, tip: bool) -> void:
	# U runs along the branch. V is zero on the spine and signed at
	# either shoulder so individual sprays can be cut into the edge.
	tool.set_color(_shade(paint, 1.32 if tip else 0.51))
	tool.set_uv(Vector2(1.0 if tip else 0.0, 0.0))
	tool.add_vertex(start)
	tool.set_color(paint)
	var rib_uv := Vector2(0.46, 0.0)
	var flip := (wing - start).cross(rib - start).y < 0.0
	tool.set_uv(shoulder if flip else rib_uv)
	tool.add_vertex(wing if flip else rib)
	tool.set_uv(rib_uv if flip else shoulder)
	tool.add_vertex(rib if flip else wing)


func _spray(tool: SurfaceTool, base: Vector3, tip: Vector3, span: Vector3, paint: Color) -> void:
	# A drooping rib and upswept tip break up the planar silhouette.
	var lift := Vector3.UP * span.length()
	var rib := base.lerp(tip, 0.46) - lift * 0.34
	var left := base.lerp(tip, 0.37) + span - lift * 0.59
	var right := base.lerp(tip, 0.59) - span * 0.86 - lift * 0.87
	_frond(tool, base, rib, left, paint, Vector2(0.37, 1.0), false)
	_frond(tool, base, rib, right, paint, Vector2(0.59, -1.0), false)
	_frond(tool, tip, rib, left, paint, Vector2(0.37, 1.0), true)
	_frond(tool, tip, rib, right, paint, Vector2(0.59, -1.0), true)


func _pine(close: bool) -> ArrayMesh:
	var tool := SurfaceTool.new()
	tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	tool.set_material(_material)
	tool.set_uv(Vector2.ZERO)
	var sides := 10 if close else 5
	var previous := PackedVector3Array()
	for section in [Vector2(-0.7, 0.42), Vector2(0.55, 0.24), Vector2(5.5, 0.18), Vector2(13.1, 0.028)]:
		var ring := PackedVector3Array()
		for i in range(sides):
			var theta := TAU * i / sides
			var radius := float(section.y) * (1.0 + 0.06 * sin(i * 17.0))
			ring.append(Vector3(cos(theta) * radius, section.x, sin(theta) * radius))
		if not previous.is_empty():
			_join(tool, previous, ring, BARK)
		previous = ring

	# Spiral rather than stacking regular skirts. Keep the lateral RNG
	# separate so the same primary boughs survive a change of LOD.
	var rng := RandomNumberGenerator.new()
	rng.seed = 1701
	var shoots := RandomNumberGenerator.new()
	shoots.seed = 1702
	for i in range(65):
		var u := i / 64.0
		var angle := 2.39996 * i + rng.randf_range(-0.39, 0.39)
		var outward := Vector3(cos(angle), 0.0, sin(angle))
		var side := outward.cross(Vector3.UP)
		# Uneven whorls form gaps around groups of old branches. Do not
		# spend RNG draws here, so the two LODs share identical boughs.
		var whorl := sin(i * 1.12 + 0.46 * sin(i * 0.27))
		var height := 2.86 + 9.62 * u + 0.115 * whorl + rng.randf_range(-0.13, 0.13)
		var base := Vector3.UP * height
		# Short old limbs below, a broad middle crown and a fine leader.
		var crown := smoothstep(0.0, 0.28, u)
		var reach := (0.21 + (1.86 + 0.92 * crown) * pow(1.0 - u, 0.82)) * rng.randf_range(0.63, 1.18)
		reach *= 0.93 + 0.11 * sin(3.0 * angle + 0.67 * height)
		var rise := -0.58 + 1.52 * u + rng.randf_range(-0.42, 0.33)
		var tip := base + outward * reach + Vector3.UP * rise
		var width := reach * rng.randf_range(0.28, 0.44)
		var paint := _shade(NEEDLES, rng.randf_range(0.77, 1.13) + 0.31 * u)
		var span := side * width * (0.41 if close else 1.05)
		_spray(tool, base, tip, span, paint)
		if close:
			var rib := base.lerp(tip, 0.46) - Vector3.UP * span.length() * 0.34
			for k in range(6):
				var t := 0.12 + 0.13 * k + shoots.randf_range(-0.05, 0.05)
				var root := base.lerp(rib, t / 0.46) if t < 0.46 else rib.lerp(tip, (t - 0.46) / 0.54)
				var fan := side * (1.0 if k % 2 == 0 else -1.0)
				var end := root + fan * width * (1.52 - t) * shoots.randf_range(0.79, 1.25)
				end += (tip - base) * minf(1.02 - t, shoots.randf_range(0.17, 0.42))
				# Older fans weep, new growth near the tip lifts skyward.
				end.y += width * (shoots.randf_range(-1.04, -0.07) + 0.96 * t)
				var across := (end - root).cross(Vector3.UP).normalized()
				_spray(tool, root, end, across * width * (0.41 - t * 0.19), _shade(paint, 0.95 + 0.45 * t))
	tool.generate_normals()
	tool.index()
	return tool.commit()


func _boulder() -> ArrayMesh:
	var tool := SurfaceTool.new()
	tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	tool.set_material(_material)
	# Warp a rounded profile along sloping strata. Use alternate longitudes
	# on four rings for collision, keeping the tilted crest in the hull.
	var profile := [
		Vector2(-0.94, 0.87), Vector2(-0.48, 1.29), Vector2(0.04, 1.49),
		Vector2(0.49, 1.44), Vector2(0.88, 1.24), Vector2(1.21, 0.94), Vector2(1.4, 0.51)]
	var bottom := Vector3(0.07, -1.12, 0)
	var summit := Vector3(-0.32, 1.48, 0.1)
	_rock_points.append(bottom)
	_rock_points.append(summit)
	var previous := PackedVector3Array()
	for level in range(profile.size()):
		var h: float = profile[level].x
		var r: float = profile[level].y
		var ring := PackedVector3Array()
		for i in range(16):
			var t := TAU * i / 16.0 + 0.12 * h
			var d := r * (1.0 + 0.082 * cos(3.0 * t + 0.9 * h) + 0.04 * sin(5.0 * t - 1.2 * h))
			var y := h + r * (0.098 * sin(t + 0.1) + 0.053 * cos(3.0 * t + 0.67 * h))
			var p := Vector3(d * cos(t) - 0.21 * h, y, d * 0.76 * sin(t) + 0.065 * h)
			ring.append(p)
			if level % 2 == 0 and i % 2 == 0:
				_rock_points.append(p)
		if previous.is_empty():
			for i in range(16):
				_face(tool, ring[i], ring[(i + 1) % 16], bottom, Vector3.DOWN, STONE)
		else:
			_join(tool, previous, ring, STONE)
		previous = ring
	for i in range(16):
		_face(tool, previous[i], previous[(i + 1) % 16], summit, Vector3.UP, STONE)
	tool.generate_normals()
	tool.index()
	return tool.commit()
