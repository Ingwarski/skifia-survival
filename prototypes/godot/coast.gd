class_name Coast
extends Node3D

## The sky bakes once. The loaded route changes shadow colour, fog and wind from its clock.
const WATER := preload("res://ocean.gdshader")
const DAWN := preload("res://sky.gdshader")
const SUN_DIRECTION := Vector3(-0.7464, 0.2250, 0.6263)

var environment := Environment.new()
var sea := MeshInstance3D.new()
var water := ShaderMaterial.new()
var underwater := false
var sun := DirectionalLight3D.new()
var _weather := Vector3.ZERO


func build() -> void:
	sun.name = "MorningSun"
	sun.basis = Basis.looking_at(-SUN_DIRECTION.normalized(), Vector3.UP)
	sun.light_color = Color(1.0, 0.875, 0.735)
	sun.light_energy = 1.90
	sun.light_specular = 0.52
	sun.shadow_enabled = true
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
	sun.directional_shadow_max_distance = 80.0
	sun.directional_shadow_blend_splits = true
	add_child(sun)

	var sky_material := ShaderMaterial.new()
	sky_material.shader = DAWN
	sky_material.set_shader_parameter("sun_direction", SUN_DIRECTION.normalized())
	var sky := Sky.new()
	sky.radiance_size = Sky.RADIANCE_SIZE_256
	sky.process_mode = Sky.PROCESS_MODE_QUALITY
	sky.sky_material = sky_material
	environment.background_mode = Environment.BG_SKY
	environment.sky = sky
	environment.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	environment.ambient_light_energy = 1.32
	environment.reflected_light_source = Environment.REFLECTION_SOURCE_SKY
	environment.tonemap_mode = Environment.TONE_MAPPER_ACES
	environment.tonemap_exposure = 1.0
	environment.fog_enabled = true
	var air := WorldEnvironment.new()
	air.name = "CoastalAtmosphere"
	air.environment = environment
	add_child(air)

	water.shader = WATER
	water.set_shader_parameter("wave_noise", _ripples())
	var grid := PlaneMesh.new()
	grid.size = Vector2(3600, 3600)
	grid.subdivide_width = 159
	grid.subdivide_depth = 159
	sea.name = "Sea"
	sea.mesh = grid
	sea.extra_cull_margin = 0.2
	sea.material_override = water
	sea.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(sea)
	_set_submerged(false)


# The same 16-bit lattice drives the two players and the baked sky.
static func _ripples() -> ImageTexture:
	var lattice := PackedFloat32Array()
	var samples := PackedFloat32Array()
	var pixels := PackedByteArray()
	lattice.resize(65536)
	samples.resize(65536)
	samples.fill(0.0)
	pixels.resize(65536 * 4)
	for i in range(65536):
		var n := (i * 25173 + 1701) & 65535
		n = ((n ^ (n >> 7)) * 13807 + 12345) & 65535
		n = ((n ^ (n >> 5)) * 31243) & 65535
		lattice[i] = float(n) / 65535.0
	for size in [8, 16, 32, 64]:
		var cell_rate := float(size) / 256.0
		var mask := int(size) - 1
		var weight := 4.25 / float(size)
		for z in range(256):
			var v := z * cell_rate
			var top := int(v) * 256
			var bottom := ((int(v) + 1) & mask) * 256
			var fy := smoothstep(0.0, 1.0, v - floorf(v))
			for x in range(256):
				var u := x * cell_rate
				var left := int(u)
				var right := (left + 1) & mask
				var fx := smoothstep(0.0, 1.0, u - floorf(u))
				var a := lerpf(lattice[top + left], lattice[top + right], fx)
				var b := lerpf(lattice[bottom + left], lattice[bottom + right], fx)
				samples[x + z * 256] += weight * lerpf(a, b, fy)
	# One trilinear read yields both slopes, foam coverage and individual bubbles.
	for i in range(65536):
		var right := i - 255 if (i & 255) == 255 else i + 1
		var dx := samples[right] - samples[i]
		var dz := samples[(i + 256) & 65535] - samples[i]
		pixels[i * 4] = clampi(roundi(128.0 + 1020.0 * dx), 0, 255)
		pixels[i * 4 + 1] = clampi(roundi(128.0 + 1020.0 * dz), 0, 255)
		pixels[i * 4 + 2] = clampi(roundi(255.0 * samples[i]), 0, 255)
		pixels[i * 4 + 3] = roundi(255.0 * lattice[i])
	var image := Image.create_from_data(256, 256, false, Image.FORMAT_RGBA8, pixels)
	image.generate_mipmaps()
	return ImageTexture.create_from_image(image)


func weather(day: float, dusk: float, storm: float) -> void:
	var phase := Vector3(day, dusk, storm)
	if _weather == phase:
		return
	_weather = phase
	var light := Color(1.0, 0.875, 0.735).lerp(Color(1.0, 0.972, 0.925), day)
	sun.light_color = light.lerp(Color(1.0, 0.745, 0.555), dusk).lerp(Color(0.66, 0.74, 0.84), storm)
	sun.light_energy = 1.90 + 0.56 * day - 0.64 * dusk - 0.80 * storm
	environment.ambient_light_energy = 1.32 + 0.12 * day - 0.16 * dusk
	environment.tonemap_exposure = 1.0 - 0.16 * dusk - 0.22 * storm
	water.set_shader_parameter("weather_phase", phase)
	if not underwater:
		_set_fog()


func _set_fog() -> void:
	if underwater:
		environment.fog_light_color = Color(0.095, 0.415, 0.485)
		environment.fog_density = 0.095
		environment.fog_sky_affect = 0.90
		environment.fog_sun_scatter = 0.02
		return
	var air := Color(0.705, 0.774, 0.827).lerp(Color(0.625, 0.751, 0.843), _weather.x)
	air = air.lerp(Color(0.745, 0.615, 0.565), _weather.y)
	environment.fog_light_color = air.lerp(Color(0.31, 0.38, 0.46), _weather.z)
	environment.fog_density = 0.00069 - 0.00018 * _weather.x + 0.007 * _weather.z
	environment.fog_sky_affect = 0.025 + 0.86 * _weather.z
	environment.fog_sun_scatter = 0.025


func _set_submerged(value: bool) -> void:
	underwater = value
	water.set_shader_parameter("submerged", value)
	_set_fog()


func update_view(camera_position: Vector3, time_s: float) -> void:
	# The mesh follows the eye, while the wave phases stay in world space.
	sea.position = Vector3(camera_position.x, 0.0, camera_position.z)
	water.set_shader_parameter("seconds", time_s)
	if underwater and camera_position.y > 0.04:
		_set_submerged(false)
	elif not underwater and camera_position.y < -0.04:
		_set_submerged(true)
