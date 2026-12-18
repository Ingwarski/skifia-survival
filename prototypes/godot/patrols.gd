class_name Patrols
extends Node3D

## Unarmed site patrols and deer. Absolute distance keeps distant actors
## on schedule without running any background animation or pathfinding.
const GUARDS := 20
const TOTAL := 23
const COLORS := ["434939", "59614e", "343d36", "242a2b", "a18c65", "516675", "181c21", "b95f39", "9a5730", "bb8452", "edd2a2", "70513c", "fffdf3", "ffffff", "ffffff", "ffffff"]


class Actor:
	var id: String
	var origin: Vector2
	var delta: Vector2
	var yaw: float
	var length: float
	var body: MeshInstance3D
	var head: MeshInstance3D
	var upper: Array[MeshInstance3D] = []
	var lower: Array[MeshInstance3D] = []


var _land: Landscape
var _actors: Array[Actor] = []


func _part(anchor: Node3D, mesh: ArrayMesh, x: float, y: float, forward: float) -> MeshInstance3D:
	var piece := MeshInstance3D.new()
	piece.mesh = mesh
	anchor.add_child(piece)
	piece.position = Vector3(x, y, -forward)
	return piece


func build(land: Landscape, paths: Array) -> void:
	assert(paths.size() == TOTAL and _actors.is_empty())
	_land = land
	var palette := Image.create(16, 1, false, Image.FORMAT_RGBA8)
	for i in range(COLORS.size()):
		palette.set_pixel(i, 0, Color.html(COLORS[i]))
	var material := StandardMaterial3D.new()
	material.albedo_texture = ImageTexture.create_from_image(palette)
	material.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST
	material.roughness = 0.78
	var parts: Array[ArrayMesh] = []
	for rows in [GUARD_VEST, GUARD_HEAD, THIGH, BOOT, SLEEVE, GLOVE, STAG_BODY, STAG_HEAD, HAUNCH, HOOF]:
		parts.append(_bake(rows, material))
	for i in range(TOTAL):
		var deer := i >= GUARDS
		var a := Actor.new()
		_actors.append(a)
		var p: Dictionary = paths[i]
		a.id = "wildlife_%02d" % (i - GUARDS + 1) if deer else "guard_%02d" % (i + 1)
		a.origin = Vector2(p.x, p.y)
		a.delta = Vector2(p.z - p.x, p.w - p.y)
		a.length = sqrt(a.delta.length_squared())
		assert(a.length > 0.0)
		a.yaw = atan2(a.delta.x, -a.delta.y)
		a.body = _part(self, parts[6 if deer else 0], 0, 0, 0)
		a.body.name = a.id
		a.head = _part(a.body, parts[7 if deer else 1], 0, 1.5 if deer else 1.52, 0.62 if deer else 0.025)
		for leg in range(4):
			var arm := not deer and leg >= 2
			var id := 8 if deer else (4 if arm else 2)
			var side := (-1.0 if leg % 2 == 0 else 1.0) * (0.122 if deer else (0.242 if arm else 0.106))
			var fwd := (-0.37 if leg < 2 else 0.35) if deer else 0.0
			a.upper.append(_part(a.body, parts[id], side, 1.425 if arm else 0.89, fwd))
			a.lower.append(_part(a.upper[leg], parts[id + 1], 0, -0.293 if arm else -0.425, 0))
		a.body.visible = false


func step(tick: int) -> void:
	var local := tick % SharedReplay.LAP_TICKS
	for i in range(_actors.size()):
		var deer := i >= GUARDS
		var active := (local >= 7200 and local < 18000) if deer else (local >= 18000 and local < 28800)
		var a := _actors[i]
		if a.body.visible != active:
			a.body.visible = active
		if not active:
			continue

		var metres := tick / 60.0 * (1.5 if deer else 1.0)
		var d := fmod(metres, 2.0 * a.length)
		var p := a.origin + a.delta * (1.0 - absf(d / a.length - 1.0))
		# Turn through the endpoint without changing its arrival tick.
		var turn := smoothstep(a.length - 0.16, a.length + 0.16, d)
		turn += smoothstep(-0.16, 0.16, -d) - smoothstep(-0.16, 0.16, d - 2.0 * a.length)
		var stride := 1.64 if deer else 1.32
		var phase := fmod(metres, stride) / stride * TAU + i * 2.39
		var y := _land.height_at(p.x, p.y) - 0.008 - 0.021 * (1.0 - cos(2.0 * phase))
		a.body.global_transform = Transform3D(Basis(Vector3.UP, -a.yaw - PI * turn), Vector3(p.x, y, p.y))
		a.head.rotation_degrees = Vector3((-7.0 if deer else -2.0) * sin(phase), -14.0 * sin(tick / 86.0 + i), 0)
		for leg in range(4):
			var arm := not deer and leg >= 2
			var t := phase + (leg % 2) * PI + (0.0 if leg < 2 else (1.85 if deer else PI))
			var bend := maxf(0.0, cos(t)) * (38.0 if deer else 32.0)
			if deer and leg < 2:
				bend = -bend
			var swing := sin(t) * (24.0 if deer else 19.0)
			a.upper[leg].rotation.x = deg_to_rad(swing - 8.0 if arm else swing + 0.5 * bend)
			a.lower[leg].rotation.x = deg_to_rad(25.0 + 0.3 * swing if arm else -bend)


func active_positions() -> Dictionary:
	var result := {}
	for a in _actors:
		if a.body.visible:
			var p := a.body.global_position
			result[a.id] = [p.x, p.z]
	return result


# Each joint combines its ellipsoids into one shared, indexed surface. Rows
# describe centre, radii, pitch and palette index. Forward maps to negative Z.
func _bake(rows: Array, material: Material) -> ArrayMesh:
	var vertices := PackedVector3Array()
	var normals := PackedVector3Array()
	var uv := PackedVector2Array()
	var faces := PackedInt32Array()
	for row in rows:
		var first := vertices.size()
		var centre := Vector3(row[0], row[1], -row[2])
		var r := Vector3(row[3], row[4], row[5])
		var tilt := Basis(Vector3.RIGHT, deg_to_rad(row[6]))
		for j in range(6):
			var pitch := (j * 0.2 - 0.5) * PI
			for k in range(1 if j == 0 or j == 5 else 8):
				var u := k * PI / 4.0
				var v := Vector3(cos(u) * cos(pitch), sin(pitch), -sin(u) * cos(pitch))
				vertices.append(centre + tilt * (v * r))
				normals.append(tilt * (v / r).normalized())
				uv.append(Vector2((row[7] + 0.5) / 16.0, 0.5))
		for k in range(8):
			var a := first + 1 + k
			var b := first + 1 + (k + 1) % 8
			faces.append_array(PackedInt32Array([first, a, b, a + 24, first + 33, b + 24]))
			for j in range(3):
				faces.append_array(PackedInt32Array([a, a + 8, b, b, a + 8, b + 8]))
				a += 8
				b += 8
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = vertices
	arrays[Mesh.ARRAY_NORMAL] = normals
	arrays[Mesh.ARRAY_TEX_UV] = uv
	arrays[Mesh.ARRAY_INDEX] = faces
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	mesh.surface_set_material(0, material)
	return mesh


const GUARD_VEST := [
	[0, 1, 0, 0.19, 0.155, 0.14, 0, 0],
	[0, 1.28, 0.02, 0.224, 0.334, 0.147, 3, 1],
	[0, 1.31, 0.073, 0.205, 0.234, 0.125, 5, 2],
	[0, 1.05, 0.025, 0.213, 0.064, 0.166, 0, 3],
	[0, 1.06, 0.186, 0.053, 0.036, 0.011, 0, 4],
	[0, 1.315, -0.151, 0.18, 0.24, 0.109, 3, 2],
	[0, 1.49, -0.189, 0.164, 0.066, 0.09, 0, 3],
	[0.145, 1.568, -0.17, 0.009, 0.168, 0.009, 0, 3],
	[-0.136, 1.212, 0.165, 0.05, 0.098, 0.044, 4, 0],
	[0, 1.212, 0.19, 0.058, 0.098, 0.044, 4, 0],
	[0.136, 1.212, 0.165, 0.05, 0.098, 0.044, 4, 0],
	[0, 1.492, 0.027, 0.089, 0.132, 0.09, 0, 3],
]

const GUARD_HEAD := [
	[0, 0.117, 0.011, 0.111, 0.146, 0.122, 0, 3],
	[0, 0.138, 0.095, 0.116, 0.047, 0.065, -6, 5],
	[0, 0.219, 0.005, 0.134, 0.098, 0.146, -7, 1],
	[0, 0.189, 0.107, 0.124, 0.019, 0.083, -6, 0],
	[-0.126, 0.111, 0, 0.03, 0.069, 0.052, 2, 2],
	[0.126, 0.111, 0, 0.03, 0.069, 0.052, 2, 2],
]

const THIGH := [
	[0, -0.208, 0, 0.102, 0.279, 0.119, 0, 1],
	[0, -0.28, 0.011, 0.103, 0.104, 0.14, 0, 0],
	[0, -0.412, 0.05, 0.087, 0.095, 0.08, 0, 2],
]

const BOOT := [
	[0, -0.175, 0, 0.083, 0.232, 0.094, 0, 1],
	[0, -0.318, 0, 0.078, 0.121, 0.09, 0, 3],
	[0, -0.399, 0.052, 0.082, 0.064, 0.159, 0, 3],
	[0, -0.432, 0.055, 0.086, 0.036, 0.161, 0, 6],
]

const SLEEVE := [
	[0, -0.13, 0, 0.087, 0.192, 0.09, 0, 1],
	[0, -0.04, 0, 0.099, 0.088, 0.106, 0, 0],
	[0, -0.14, 0.01, 0.088, 0.034, 0.091, 0, 7],
]

const GLOVE := [
	[0, -0.12, 0, 0.072, 0.173, 0.074, 0, 1],
	[0, -0.246, 0, 0.062, 0.053, 0.062, 0, 0],
	[0, -0.325, 0.008, 0.055, 0.081, 0.068, 0, 3],
]

const STAG_BODY := [
	[0, 0.945, 0, 0.223, 0.272, 0.619, 1, 8],
	[0, 0.865, 0, 0.185, 0.176, 0.53, -4, 9],
	[0, 0.986, -0.37, 0.216, 0.26, 0.266, 0, 8],
	[0, 1.06, -0.601, 0.057, 0.135, 0.06, -33, 10],
	[0, 1.249, 0.488, 0.136, 0.383, 0.157, -31, 8],
	[0, 1.245, 0.577, 0.093, 0.297, 0.097, -32, 10],
]

const STAG_HEAD := [
	[0, 0.04, 0.045, 0.116, 0.135, 0.181, -14, 8],
	[0, -0.004, 0.182, 0.083, 0.077, 0.153, -19, 9],
	[0, -0.048, 0.304, 0.063, 0.053, 0.048, -16, 6],
	[-0.103, 0.139, -0.033, 0.044, 0.119, 0.052, 29, 8],
	[0.103, 0.139, -0.033, 0.044, 0.119, 0.052, 29, 8],
	[-0.103, 0.07, 0.097, 0.018, 0.02, 0.024, 0, 6],
	[0.103, 0.07, 0.097, 0.018, 0.02, 0.024, 0, 6],
	[-0.074, 0.257, -0.05, 0.02, 0.159, 0.021, 20, 11],
	[-0.074, 0.417, -0.034, 0.014, 0.085, 0.014, -53, 11],
	[-0.074, 0.308, 0.031, 0.015, 0.1, 0.016, -37, 11],
	[-0.074, 0.485, 0.017, 0.011, 0.065, 0.013, 6, 11],
	[0.074, 0.257, -0.05, 0.02, 0.159, 0.021, 20, 11],
	[0.074, 0.417, -0.034, 0.014, 0.085, 0.014, -53, 11],
	[0.074, 0.308, 0.031, 0.015, 0.1, 0.016, -37, 11],
	[0.074, 0.485, 0.017, 0.011, 0.065, 0.013, 6, 11],
]

const HAUNCH := [
	[0, -0.024, 0, 0.095, 0.237, 0.147, -14, 8],
	[0, -0.252, 0.004, 0.062, 0.227, 0.079, 0, 9],
]

const HOOF := [
	[0, -0.196, 0, 0.037, 0.231, 0.045, 0, 9],
	[0, -0.403, 0.014, 0.047, 0.062, 0.073, 0, 6],
]
