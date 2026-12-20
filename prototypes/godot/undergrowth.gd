class_name Undergrowth
extends Node3D

## Island-floor details follow the player. Never add collision or modify the terrain.
const CELL := 12
const SAMPLES := 432
enum Kind { GRASS, FERN, BLOOM, PEBBLES, WRACK }

var _land: Landscape
var _material := ShaderMaterial.new()
var _meshes: Array[ArrayMesh] = []
var _cells: Dictionary = {}
var _pending: Array[Vector2i] = []
var _centre := Vector2i(-1000, -1000)


func build(land: Landscape) -> void:
	_land = land
	_material.shader = preload("res://undergrowth.gdshader")
	for kind in range(Kind.size()):
		_meshes.append(_mesh(kind))


func update_focus(point: Vector3, time_s: float) -> void:
	_material.set_shader_parameter("breeze_s", time_s)
	var centre := Vector2i(floori(point.x / CELL), floori(point.z / CELL))
	if centre != _centre:
		var jump := centre.distance_squared_to(_centre) > 2
		_centre = centre
		_pending.clear()
		for cell in _cells.keys():
			if absi(cell.x - centre.x) > 2 or absi(cell.y - centre.y) > 2:
				_cells[cell].queue_free()
				_cells.erase(cell)
		for z in range(-2, 3):
			for x in range(-2, 3):
				var id := centre + Vector2i(x, z)
				if not _cells.has(id):
					_pending.append(id)
		# Fill the initial view. During ordinary movement only one edge cell
		# enters per tick, while the new edge is still outside the fade band.
		if jump:
			while not _pending.is_empty():
				_populate(_pending.pop_back())
	if not _pending.is_empty():
		_populate(_pending.pop_back())


func _populate(id: Vector2i) -> void:
	var holder := Node3D.new()
	holder.position = Vector3(id.x * CELL, 0.0, id.y * CELL)
	add_child(holder)
	_cells[id] = holder
	if id.x < 0 or id.y < 0 or id.x * CELL >= 1500 or id.y * CELL >= 1500:
		return
	var rng := RandomNumberGenerator.new()
	rng.seed = 1701 + id.x * 1543 + id.y * 7919
	var poses := [[], [], [], [], []]
	var paints := [[], [], [], [], []]
	for i in range(SAMPLES):
		var x := holder.position.x + rng.randf() * CELL
		var z := holder.position.z + rng.randf() * CELL
		var biome := _land.class_at(x, z)
		if biome != 1 and biome != 2 and biome != 3 and biome != 6:
			continue
		var h := _land.height_at(x, z)
		if h < -0.12:
			continue
		# Irregular bands of dune grass and loose patches under the trees.
		var patch := 0.5 + 0.22 * sin(x * 0.88 + sin(z * 0.68)) + 0.19 * sin(1.51 * z - x * 0.32) + 0.09 * cos(x * 3.7 + z * 3.1)
		var roll := rng.randf()
		var kind := Kind.GRASS
		var pigment := Color(0.185, 0.245, 0.058)
		var size := rng.randf_range(0.58, 1.36) * (0.53 + patch)
		if biome == 1:
			if h > 1.5 and patch > 0.62 and roll < 0.49:
				pigment = Color(0.63, 0.455, 0.184)
			elif h > 0.12 and h < 0.67 and roll < 0.23 * patch:
				kind = Kind.WRACK
				pigment = Color(0.133, 0.091, 0.039)
			elif roll < 0.135 * patch:
				kind = Kind.PEBBLES
				pigment = Color(0.28, 0.246, 0.21)
			else:
				continue
		else:
			if roll > patch * 1.36:
				continue
			if biome == 6:
				pigment = Color(0.34, 0.243, 0.088)
			elif biome == 3:
				pigment = Color(0.128, 0.19, 0.045)
				if roll < 0.107 * patch:
					kind = Kind.FERN
			elif roll < 0.038 * patch:
				kind = Kind.BLOOM
		var spin := Basis(Vector3.UP, rng.randf() * TAU)
		var offset := Vector3(x, h, z) - holder.position
		var tint := rng.randf_range(0.62, 1.22)
		if kind == Kind.GRASS or kind == Kind.BLOOM:
			# Pale straw at patch edges. Reuse the scatter roll so no
			# change in foliage treatment shifts the next plant.
			var straw := smoothstep(0.34, 0.92, 0.68 * (1.0 - patch) + roll * 0.54)
			pigment.r *= lerpf(0.77, 1.43, straw)
			pigment.g *= lerpf(0.96, 0.86, straw)
			pigment.b *= lerpf(1.08, 0.72, straw)
		poses[kind].append(Transform3D(spin.scaled(Vector3.ONE * size), offset))
		paints[kind].append(Color(pigment.r * tint, pigment.g * tint, pigment.b * tint))
	for kind in range(Kind.size()):
		if poses[kind].is_empty():
			continue
		var batch := MultiMeshInstance3D.new()
		var mm := MultiMesh.new()
		mm.transform_format = MultiMesh.TRANSFORM_3D
		mm.use_colors = true
		mm.mesh = _meshes[kind]
		mm.instance_count = poses[kind].size()
		for i in range(mm.instance_count):
			mm.set_instance_transform(i, poses[kind][i])
			mm.set_instance_color(i, paints[kind][i])
		batch.multimesh = mm
		batch.extra_cull_margin = 0.25
		batch.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		holder.add_child(batch)


func _blade(tool: SurfaceTool, root: Vector3, side: Vector3, tip: Vector3, bright: float, tag: float) -> void:
	tool.set_normal((Vector3.UP + tip - root).normalized())
	tool.set_color(Color(0.19, 0.25, 0.23, tag))
	tool.add_vertex(root - side)
	tool.add_vertex(root + side)
	tool.set_color(Color(bright, bright, bright * 0.86, tag))
	tool.add_vertex(tip)


func _grass(tool: SurfaceTool) -> void:
	# Three loose fans share one instance. Separate the roots so the
	# ground doesn't alternate between circular clumps and empty gaps.
	for i in range(15):
		var a := i * 2.39996
		var ray := Vector3(cos(a), 0, sin(a))
		var side := ray.cross(Vector3.UP) * (0.009 + 0.0035 * cos(i * 1.9))
		var fan := 0.5 + 0.5 * sin(i * 4.32)
		var anchor := Vector3.ZERO
		if i >= 10:
			anchor = Vector3(-0.18, 0.0, 0.12)
		elif i >= 5:
			anchor = Vector3(0.21, 0.0, -0.052)
		var root := anchor + ray * (0.021 + 0.105 * fan) - Vector3.UP * 0.061
		var length_m := 0.38 - 0.17 * fan + 0.072 * sin(i * 3.5)
		var bend := ray * (0.07 + 0.16 * fan) + Vector3(0.042, 0, 0.017)
		var mid := root + Vector3.UP * (length_m * (0.59 + 0.42 * fan)) + bend * 0.29
		mid += side * sin(a * 1.45) * 1.28
		var tip := root + Vector3.UP * length_m + bend
		var points := [root - side, root + side, mid - side * 0.72, mid + side * 0.72, tip]
		var tones := [0.24, 0.31, 0.64, 0.88, 1.0]
		# Alpha carries the signed distance to the blade's central vein.
		var tags := [0.34, 0.66, 0.34, 0.66, 0.5]
		tool.set_normal((Vector3.UP + ray * 0.25).normalized())
		for index in [0, 1, 2, 2, 1, 3, 2, 3, 4]:
			var tone: float = tones[index]
			tool.set_color(Color(tone, tone, tone * 0.87, tags[index]))
			tool.add_vertex(points[index])


func _mesh(kind: int) -> ArrayMesh:
	var tool := SurfaceTool.new()
	tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	tool.set_material(_material)
	if kind == Kind.PEBBLES:
		for k in range(3):
			var p := Vector3(0.079 * k, -0.034, 0.063 * (k % 2))
			var r := 0.079 - k * 0.02
			for i in range(6):
				var angle := i * TAU / 6.0
				var a := p + Vector3(cos(angle) * r, 0, sin(angle) * r * 0.84)
				var b := p + Vector3(cos(angle + TAU / 6.0) * r, 0, sin(angle + TAU / 6.0) * r * 0.84)
				_blade(tool, (a + b) * 0.5, (a - b) * 0.5, p + Vector3.UP * r, 0.92, 0.0)
	elif kind == Kind.WRACK:
		for i in range(7):
			var twig := Vector3(0.13 + i * 0.023, 0.0, sin(i * 2.4) * 0.093)
			_blade(tool, -twig * 0.42, Vector3(0, 0.015, 0.018), twig, 0.85, 0.0)
	elif kind == Kind.FERN:
		for i in range(7):
			var angle := 2.4 * i
			var ray := Vector3(cos(angle), 0, sin(angle))
			var side := ray.cross(Vector3.UP)
			var root := ray * 0.065 * sin(4.32 * i) - Vector3.UP * 0.052
			var bend := ray * 0.42 + Vector3.UP * (0.225 + 0.089 * cos(i * 3.5))
			_blade(tool, root, side * 0.012, root + bend, 0.98, 0.5)
			for j in range(4):
				var p := root + bend * (j * 0.17 + 0.22)
				var wing := side * (0.15 - 0.023 * j)
				for direction in [-1, 1]:
					var lift := Vector3.UP * (0.07 - 0.028 * j)
					var tip := p + wing * float(direction) + bend * (0.22 + 0.04 * float(direction))
					_blade(tool, p, bend * 0.075, tip + lift, 0.87, 0.5)
	else:
		_grass(tool)
		if kind == Kind.BLOOM:
			for j in range(3):
				var head := Vector3(0.09 * (j - 1), 0.325 + 0.088 * sin(j * 4.2), j * 0.031)
				_blade(tool, Vector3.DOWN * 0.03, Vector3(0.006, 0, 0.003), head, 0.84, 0.5)
				for i in range(6):
					var petal := Vector3(cos(i * TAU / 6), 0.51, sin(i * TAU / 6)) * 0.031
					_blade(tool, head + petal, petal.cross(Vector3.UP) * 0.42, head, 0.95, 1.0)
	tool.index()
	return tool.commit()
