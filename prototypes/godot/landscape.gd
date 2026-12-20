class_name Landscape
extends Node3D

## The 64 meshes share a single heightfield. The axes are east, up, south.
const SIDE := SharedTerrain.SIDE
const PITCH := SharedTerrain.STEP_M
const CELLS := 64
const STRIDE := CELLS + 1
const GROUND := preload("res://ground.gdshader")

# Material weights may blend. The source IDs themselves remain discrete.
# RGBA = sand, pine litter, rock, snow. UV = dry scrub, deep seabed.
# Meadow is the base material. Shallows and beaches share a sand layer.
const LAYERS := [
	Color(1, 0, 0, 0), Color(1, 0, 0, 0), Color(0, 0, 0, 0), Color(0, 1, 0, 0),
	Color(0, 0, 1, 0), Color(0, 0, 0, 1), Color(0, 0, 0, 0), Color(1, 0, 0, 0),
]
const EXTRAS := [
	Vector2.DOWN, Vector2.ZERO, Vector2.ZERO, Vector2.ZERO,
	Vector2.ZERO, Vector2.ZERO, Vector2.RIGHT, Vector2.ZERO,
]

var tile_count := 0
var _field: SharedTerrain


func build(field: SharedTerrain) -> void:
	if field == null or _field != null:
		push_error("Build the landscape once from a valid shared heightfield.")
		return
	_field = field
	var solid := StaticBody3D.new()
	solid.name = "IslandFloor"
	solid.add_child(field.static_collider())
	add_child(solid)

	var material := ShaderMaterial.new()
	material.shader = GROUND
	material.set_shader_parameter("grain_map", _grain_map())
	material.set_shader_parameter("meadow_tex", preload("res://meadow.jpg"))
	material.set_shader_parameter("sand_tex", preload("res://sand.jpg"))
	material.set_shader_parameter("stone_tex", preload("res://stone.jpg"))
	var indices := _tile_indices()
	var shading := _shading_heights()
	# One shared normal field for continuous lighting across triangle diagonals.
	var slopes := Image.create_empty(SIDE, SIDE, false, Image.FORMAT_RG8)
	for row in range(0, SIDE - 1, CELLS):
		for col in range(0, SIDE - 1, CELLS):
			var tile := MeshInstance3D.new()
			tile.name = "Ground_%d_%d" % [col, row]
			tile.mesh = _tile_mesh(col, row, indices, shading, slopes)
			tile.material_override = material
			add_child(tile)
			tile_count += 1
	material.set_shader_parameter("slope_map", ImageTexture.create_from_image(slopes))


func class_at(x: float, z: float) -> int:
	var col := clampi(roundi(x / PITCH), 0, SIDE - 1)
	var row := clampi(roundi(z / PITCH), 0, SIDE - 1)
	return _field.biomes[row * SIDE + col]


func height_at(x: float, z: float) -> float:
	# Clamp the last sample to the far edge of the last cell. Interpolate
	# the two planes either side of the NE–SW diagonal used by HeightMapShape3D.
	var u := clampf(x / PITCH, 0.0, SIDE - 1)
	var v := clampf(z / PITCH, 0.0, SIDE - 1)
	var col := mini(floori(u), SIDE - 2)
	var row := mini(floori(v), SIDE - 2)
	u -= col
	v -= row
	var i := row * SIDE + col
	var h := _field.heights_m
	if u + v <= 1.0:
		return h[i] * (1.0 - u - v) + h[i + 1] * u + h[i + SIDE] * v
	return h[i + SIDE + 1] * (u + v - 1.0) + h[i + 1] * (1.0 - v) + h[i + SIDE] * (1.0 - u)


static func _tile_indices() -> PackedInt32Array:
	var indices := PackedInt32Array()
	indices.resize(CELLS * CELLS * 6)
	var cursor := 0
	for row in range(CELLS):
		for col in range(CELLS):
			var i := row * STRIDE + col
			indices[cursor] = i
			indices[cursor + 1] = i + 1
			indices[cursor + 2] = i + STRIDE
			indices[cursor + 3] = i + 1
			indices[cursor + 4] = i + STRIDE + 1
			indices[cursor + 5] = i + STRIDE
			cursor += 6
	return indices


func _shading_heights() -> PackedFloat32Array:
	# Filter only the lighting field. A 3 × 3 binomial kernel softens the
	# slope break at the foot of a cliff without moving the walkable surface.
	var h := _field.heights_m
	var smooth := h.duplicate()
	for z in range(1, SIDE - 1):
		for i in range(z * SIDE + 1, (z + 1) * SIDE - 1):
			var sides := h[i - 1] + h[i + 1] + h[i - SIDE] + h[i + SIDE]
			var corners := h[i - SIDE - 1] + h[i - SIDE + 1] + h[i + SIDE - 1] + h[i + SIDE + 1]
			smooth[i] = (4.0 * h[i] + 2.0 * sides + corners) / 16.0
	return smooth


func _tile_mesh(x0: int, z0: int, indices: PackedInt32Array, shading: PackedFloat32Array, slopes: Image) -> ArrayMesh:
	var vertices := PackedVector3Array()
	var normals := PackedVector3Array()
	var layers := PackedColorArray()
	var extras := PackedVector2Array()
	vertices.resize(STRIDE * STRIDE)
	normals.resize(STRIDE * STRIDE)
	layers.resize(STRIDE * STRIDE)
	extras.resize(STRIDE * STRIDE)
	var h := _field.heights_m
	var classes := _field.biomes
	var cursor := 0
	for z in range(z0, z0 + STRIDE):
		# Central differences cross tile borders. Only the island's outside
		# edges need one-sided differences.
		var north := maxi(0, z - 1)
		var south := mini(SIDE - 1, z + 1)
		for x in range(x0, x0 + STRIDE):
			var west := maxi(0, x - 1)
			var east := mini(SIDE - 1, x + 1)
			var w := z * SIDE + west
			var e := z * SIDE + east
			var n := north * SIDE + x
			var s := south * SIDE + x
			var dx := (shading[w] - shading[e]) / ((east - west) * PITCH)
			var dz := (shading[n] - shading[s]) / ((south - north) * PITCH)
			var i := z * SIDE + x
			vertices[cursor] = Vector3(x * PITCH, h[i], z * PITCH)
			normals[cursor] = Vector3(dx, 1.0, dz).normalized()
			slopes.set_pixel(x, z, Color(0.5 + normals[cursor].x * 0.5, 0.5 + normals[cursor].z * 0.5, 0.0))
			# Feather coverage across the four neighbours, including those
			# in adjacent tiles. Never interpolate the source biome IDs.
			layers[cursor] = (LAYERS[classes[i]] * 4.0 + LAYERS[classes[w]]
					+ LAYERS[classes[e]] + LAYERS[classes[n]] + LAYERS[classes[s]]) * 0.125
			extras[cursor] = (EXTRAS[classes[i]] * 4.0 + EXTRAS[classes[w]]
					+ EXTRAS[classes[e]] + EXTRAS[classes[n]] + EXTRAS[classes[s]]) * 0.125
			cursor += 1

	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = vertices
	arrays[Mesh.ARRAY_NORMAL] = normals
	arrays[Mesh.ARRAY_COLOR] = layers
	arrays[Mesh.ARRAY_TEX_UV] = extras
	arrays[Mesh.ARRAY_INDEX] = indices
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	return mesh


static func _grain_map() -> ImageTexture:
	# Shared, deterministic 256² R8 grain. Mips suppress distant shimmer.
	var state := 1701  # Same unsigned 32-bit steps and row order as IslandLandscape.Grain.
	var bytes := PackedByteArray()
	bytes.resize(256 * 256)
	for i in range(bytes.size()):
		state ^= (state << 13) & 0xffffffff
		state ^= state >> 17
		state ^= (state << 5) & 0xffffffff
		bytes[i] = state >> 24
	var image := Image.create_from_data(256, 256, false, Image.FORMAT_R8, bytes)
	image.generate_mipmaps()
	return ImageTexture.create_from_image(image)
