class_name Grove
extends Node3D

## Seed 1701. Keep ground contacts resident while streaming the draw batches.
const SIDE := 64.0
const DETAIL := 130.0
const RANGE_M := 840.0
const MARGIN := 16.0
const BARK := Color(0.135, 0.076, 0.041, 0.25)
const NEEDLES := Color(0.045, 0.107, 0.060, 1.0)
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
	batch.extra_cull_margin = 0.3
	batch.multimesh = mm


func _face(tool: SurfaceTool, a: Vector3, b: Vector3, c: Vector3, hint: Vector3, paint: Color) -> void:
	var n := (c - a).cross(b - a).normalized()
	if n.dot(hint) < 0.0:
		var swap := b
		b = c
		c = swap
		n = -n
	tool.set_normal(n)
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
		var shade := _shade(paint, 0.9 + 0.14 * sin(i * 5.0))
		_face(tool, lower[i], lower[j], upper[j], hint, shade)
		_face(tool, lower[i], upper[j], upper[i], hint, shade)


func _spray(tool: SurfaceTool, base: Vector3, tip: Vector3, span: Vector3, paint: Color) -> void:
	# Fold the central rib upwards and let each shoulder hang below the tip.
	var mid := base.lerp(tip, 0.47)
	var rib := mid + Vector3.UP * span.length() * 0.51
	var skirt := mid - Vector3.UP * span.length() * 0.46
	var core := _shade(paint, 0.66)
	_face(tool, base, rib, skirt + span, Vector3.UP, core)
	_face(tool, base, rib, skirt - span, Vector3.UP, core)
	_face(tool, tip, rib, skirt + span, Vector3.UP, paint)
	_face(tool, tip, rib, skirt - span, Vector3.UP, paint)


func _pine(close: bool) -> ArrayMesh:
	var tool := SurfaceTool.new()
	tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	tool.set_material(_material)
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

	# Both meshes share branch tips. Only close branches carry lateral sprays.
	var rng := RandomNumberGenerator.new()
	rng.seed = 1701
	for level in range(11):
		var u := level / 10.0
		var count := 7 - int(u * 3.0)
		var height := 2.88 + u * 9.44
		var length_m := 0.42 + 2.13 * pow(1.0 - u, 0.71)
		for j in range(count):
			var angle := TAU * j / count + 2.4 * level + rng.randf_range(-0.22, 0.22)
			var outward := Vector3(cos(angle), 0.0, sin(angle))
			var side := outward.cross(Vector3.UP)
			var base := Vector3.UP * (height + rng.randf_range(-0.33, 0.33))
			var reach := length_m * rng.randf_range(0.78, 1.16)
			var tip := base + outward * reach + Vector3.UP * (u * 1.6 - 0.45 + rng.randf_range(-0.27, 0.27))
			var width := reach * 0.37
			var paint := _shade(NEEDLES, rng.randf_range(0.71, 1.05) + 0.35 * u)
			_spray(tool, base, tip, side * width, paint)
			if close:
				for k in range(3):
					var t := 0.18 + 0.22 * k
					var root := base.lerp(tip, t) + Vector3.UP * width * (0.46 - absf(t - 0.47))
					for sign_x in [-1.0, 1.0]:
						var fan := side * float(sign_x) * width * (1.4 - t)
						var end := root + fan + (tip - base) * 0.28 - Vector3.UP * width * (0.62 - t * 0.5)
						_spray(tool, root, end, side * width * (0.41 - t * 0.24), _shade(paint, 1.18))
	return tool.commit()


func _boulder() -> ArrayMesh:
	var tool := SurfaceTool.new()
	tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	tool.set_material(_material)
	var previous := PackedVector3Array()
	for section in [Vector2(-0.98, 1.11), Vector2(0.29, 1.48), Vector2(1.11, 1.06), Vector2(1.41, 0.66)]:
		var ring := PackedVector3Array()
		for i in range(8):
			var theta := TAU * i / 8.0 + 0.13 * sin(i * 7.0)
			var radius := float(section.y) * (1.0 + 0.09 * cos(i * 2.1))
			var y := float(section.x) + 0.17 * cos(theta + section.y)
			ring.append(Vector3(cos(theta) * radius - 0.13 * y, y, sin(theta) * radius * 0.76))
		_rock_points.append_array(ring)
		if not previous.is_empty():
			_join(tool, previous, ring, STONE)
		previous = ring
	for i in range(8):
		var j := (i + 1) % 8
		_face(tool, previous[i], previous[j], Vector3(-0.15, 1.46, 0), Vector3.UP, STONE)
		_face(tool, _rock_points[i], _rock_points[j], Vector3(0, -0.98, 0), Vector3.DOWN, STONE)
	return tool.commit()
