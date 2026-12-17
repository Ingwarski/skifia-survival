class_name Coast
extends Node3D

## One frozen dawn for both free exploration and the landscape rehearsal.
const WATER := preload("res://ocean.gdshader")
const DAWN := preload("res://sky.gdshader")
const SUN_DIRECTION := Vector3(-0.7464, 0.2250, 0.6263)

var environment := Environment.new()
var sea := MeshInstance3D.new()
var water := ShaderMaterial.new()
var underwater := false


func build() -> void:
	var sun := DirectionalLight3D.new()
	sun.name = "MorningSun"
	sun.basis = Basis.looking_at(-SUN_DIRECTION.normalized(), Vector3.UP)
	sun.light_color = Color(1.0, 0.855, 0.70)
	sun.light_energy = 2.1
	sun.light_specular = 0.47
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
	environment.ambient_light_energy = 1.40
	environment.reflected_light_source = Environment.REFLECTION_SOURCE_SKY
	environment.tonemap_mode = Environment.TONE_MAPPER_ACES
	environment.tonemap_exposure = 1.0
	environment.fog_enabled = true
	var air := WorldEnvironment.new()
	air.name = "CoastalAtmosphere"
	air.environment = environment
	add_child(air)

	# A single tileable greyscale field supplies the crossing wavelets and foam.
	var wind := FastNoiseLite.new()
	wind.seed = 1701
	wind.noise_type = FastNoiseLite.TYPE_SIMPLEX
	wind.frequency = 0.031
	wind.fractal_octaves = 4
	var ripples := NoiseTexture2D.new()
	ripples.width = 256
	ripples.height = 256
	ripples.seamless = true
	ripples.generate_mipmaps = true
	ripples.noise = wind
	water.shader = WATER
	water.set_shader_parameter("wave_noise", ripples)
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


func _set_submerged(value: bool) -> void:
	underwater = value
	water.set_shader_parameter("submerged", value)
	environment.fog_light_color = Color(0.11, 0.44, 0.51) if value else Color(0.64, 0.73, 0.80)
	environment.fog_density = 0.12 if value else 0.00051
	environment.fog_sky_affect = 0.90 if value else 0.025
	environment.fog_sun_scatter = 0.02 if value else 0.025


func update_view(camera_position: Vector3, time_s: float) -> void:
	# The mesh follows the eye, while the wave phases stay in world space.
	sea.position = Vector3(camera_position.x, 0.0, camera_position.z)
	water.set_shader_parameter("seconds", time_s)
	if underwater and camera_position.y > 0.04:
		_set_submerged(false)
	elif not underwater and camera_position.y < -0.04:
		_set_submerged(true)
