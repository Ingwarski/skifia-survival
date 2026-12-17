class_name SharedTerrain
extends RefCounted

## Seed 1701. Source columns run east and rows south from the northwest corner.
const SIDE := 513
const EXTENT_M := 1500.0
const STEP_M := EXTENT_M / (SIDE - 1)

var heights_m := PackedFloat32Array()
var biomes := PackedByteArray()


static func decode(height_bytes: PackedByteArray, biome_bytes: PackedByteArray) -> SharedTerrain:
	if height_bytes.size() != SIDE * SIDE * 2 or biome_bytes.size() != SIDE * SIDE:
		push_error("Expected a 513-square R16 height grid and R8 biome grid.")
		return null

	var field := SharedTerrain.new()
	field.heights_m.resize(SIDE * SIDE)
	for i in range(SIDE * SIDE):
		var code := height_bytes[2 * i] | (height_bytes[2 * i + 1] << 8)
		var kind := biome_bytes[i]
		var water := kind == 0 or kind == 7
		if kind > 7 or water != (code <= 8192):
			push_error("Invalid biome or waterline at sample %d." % i)
			return null
		field.heights_m[i] = code / 256.0 - 32.0
	field.biomes = biome_bytes.duplicate()
	return field


func vertex(column: int, row: int) -> Vector3:
	if column < 0 or column >= SIDE or row < 0 or row >= SIDE:
		push_error("Vertex outside the island grid.")
		return Vector3.INF
	return Vector3(column * STEP_M, heights_m[row * SIDE + column], row * STEP_M)


func biome_id(column: int, row: int) -> int:
	if column < 0 or column >= SIDE or row < 0 or row >= SIDE:
		return -1
	return biomes[row * SIDE + column]


## Attach the returned node to an unscaled StaticBody3D at the world origin.
func static_collider() -> CollisionShape3D:
	var shape := HeightMapShape3D.new()
	shape.map_width = SIDE
	shape.map_depth = SIDE
	# Uniform scale spaces the vertices and also multiplies their heights.
	var samples := heights_m.duplicate()
	for i in range(samples.size()):
		samples[i] /= STEP_M
	shape.map_data = samples
	var collider := CollisionShape3D.new()
	collider.shape = shape
	collider.position = Vector3(EXTENT_M / 2, 0, EXTENT_M / 2)
	collider.scale = Vector3.ONE * STEP_M
	return collider
