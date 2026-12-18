class_name Walker
extends CharacterBody3D

## The origin is the player's feet. Keep the camera independent of the collider.
const RADIUS := 0.32
const HEIGHT := 1.80
const EYE_HEIGHT := 1.62
const CROUCH_HEIGHT := 1.20
const STANCE_SPEED := 4.0
const FLOAT_Y := -1.30
const WALK_SPEED := 3.5
const RUN_SPEED := 6.4
const CROUCH_SPEED := 1.8
const SWIM_SPEED := 2.1
const GRAVITY := 19.6
const LOOK_DEGREES_PER_PIXEL := 0.10

var camera: Camera3D
var yaw_deg: float
var pitch_deg: float
var swimming := false
var crouching := false
var locomotion := "foot"
var _capsule := CapsuleShape3D.new()
var _collider := CollisionShape3D.new()
var _headroom := PhysicsShapeQueryParameters3D.new()
var _toggle_crouch := false
var _toggle_sprint := false
var _crouch_latched := false
var _sprint_latched := false
var _land: Landscape
var _stride := Vector3.ZERO
var _space_held := false
var _fraction := Vector3.ZERO


func build(land: Landscape, player: Dictionary) -> void:
	_land = land
	floor_max_angle = deg_to_rad(47.0)
	floor_constant_speed = true
	floor_snap_length = 0.28

	_capsule.radius = RADIUS
	_capsule.height = HEIGHT
	_collider.shape = _capsule
	_collider.position.y = HEIGHT * 0.5
	add_child(_collider)
	# Sweep the top hemisphere from crouch to standing. Keep the feet and
	# terrain out of the query so the floor cannot block standing up.
	var overhead := CapsuleShape3D.new()
	overhead.radius = RADIUS
	overhead.height = HEIGHT - CROUCH_HEIGHT + 2.0 * RADIUS
	_headroom.shape = overhead
	_headroom.exclude = [get_rid()]
	_headroom.collision_mask = collision_mask

	var x: float = player.position_m[0]
	var z: float = player.position_m[1]
	global_position = Vector3(x, land.height_at(x, z) + 0.05, z)
	camera = Camera3D.new()
	camera.position.y = EYE_HEIGHT
	camera.keep_aspect = Camera3D.KEEP_HEIGHT
	camera.fov = player.camera.vertical_fov_deg
	camera.near = 0.05
	camera.far = 1500.0
	add_child(camera)
	camera.current = true
	_aim(player.camera.yaw_deg, player.camera.pitch_deg)


func _aim(yaw: float, pitch: float) -> void:
	yaw_deg = fposmod(yaw, 360.0)
	pitch_deg = clampf(pitch, -89.0, 89.0)
	camera.rotation_degrees = Vector3(pitch_deg, -yaw_deg, 0.0)


func look(relative: Vector2) -> void:
	_aim(yaw_deg + relative.x * LOOK_DEGREES_PER_PIXEL,
			pitch_deg - relative.y * LOOK_DEGREES_PER_PIXEL)


func set_crouch_toggle(enabled: bool) -> void:
	_toggle_crouch = enabled
	_crouch_latched = false


func set_sprint_toggle(enabled: bool) -> void:
	_toggle_sprint = enabled
	_sprint_latched = false


func press_modifier(key: Key) -> void:
	if swimming:
		return
	if (key == KEY_CTRL or key == KEY_C) and _toggle_crouch:
		_crouch_latched = not _crouch_latched
	elif key == KEY_SHIFT and _toggle_sprint:
		_sprint_latched = not _sprint_latched


func _update_stance(delta: float, manual: bool) -> void:
	if swimming or not manual:
		_crouch_latched = false
		_sprint_latched = false
	var held := Input.is_physical_key_pressed(KEY_CTRL) or Input.is_physical_key_pressed(KEY_C)
	var lower := manual and not swimming and (_crouch_latched if _toggle_crouch else held)
	if not lower and not crouching:
		return
	if not lower:
		var centre := global_position + Vector3.UP * ((HEIGHT + CROUCH_HEIGHT) * 0.5 - RADIUS)
		_headroom.transform = Transform3D(Basis.IDENTITY, centre)
		lower = not get_world_3d().direct_space_state.intersect_shape(_headroom, 1).is_empty()
	var target := CROUCH_HEIGHT if lower else HEIGHT
	if not is_equal_approx(_capsule.height, target):
		# The eye and collision volume move together, with the feet fixed.
		_capsule.height = move_toward(_capsule.height, target, STANCE_SPEED * delta)
		_collider.position.y = 0.5 * _capsule.height
		camera.position.y = _capsule.height - (HEIGHT - EYE_HEIGHT)
	crouching = not is_equal_approx(_capsule.height, HEIGHT)


func _keyboard_wish() -> Vector3:
	var x := int(Input.is_physical_key_pressed(KEY_D)) - int(Input.is_physical_key_pressed(KEY_A))
	var z := int(Input.is_physical_key_pressed(KEY_S)) - int(Input.is_physical_key_pressed(KEY_W))
	var sprint := _sprint_latched if _toggle_sprint else Input.is_physical_key_pressed(KEY_SHIFT)
	var speed := RUN_SPEED if sprint else WALK_SPEED
	if swimming:
		speed = SWIM_SPEED
	elif crouching:
		speed = CROUCH_SPEED
	var local := Vector3(x, 0.0, z).normalized()
	return local.rotated(Vector3.UP, -deg_to_rad(yaw_deg)) * speed


func _water_state() -> void:
	# Enter only when immersed. Different thresholds keep surf transitions stable.
	var depth := -_land.height_at(global_position.x, global_position.z)
	if swimming:
		swimming = depth > 1.32
	else:
		swimming = depth >= 1.48 and global_position.y < -1.05
	locomotion = "swim" if swimming else "foot"
	floor_snap_length = 0.0 if swimming else 0.28


func _swim_vertical(delta: float, dive: bool, rise: bool) -> float:
	var target := clampf((FLOAT_Y - global_position.y) * 3.5, -1.7, 0.95)
	if dive:
		target = -1.7
	elif rise and global_position.y < FLOAT_Y:
		target = minf(2.5, (FLOAT_Y - global_position.y) * 5.0)
	return move_toward(velocity.y, target, 9.0 * delta)


func _ground_velocity() -> Vector3:
	# Inputs describe horizontal speed. Constant floor speed travels the longer
	# tangent on a slope. Derive its length from the contact beneath the feet.
	if _stride.is_zero_approx():
		return Vector3.ZERO
	var normal := get_floor_normal()
	var grade := normal.dot(_stride.normalized()) / maxf(normal.y, 0.65)
	return _stride * sqrt(1.0 + grade * grade)


## Call once per physics tick. Both input paths use the same collision and water rules.
func step_player(delta: float, frame: Dictionary = {}, follow_view := true) -> void:
	_water_state()
	var manual := frame.is_empty()
	_update_stance(delta, manual)
	var wish: Vector3
	if manual:
		wish = _keyboard_wish()
	else:
		if follow_view:
			_aim(frame.yaw_deg, frame.pitch_deg)
		wish = frame.wish_velocity
	var pressed := manual and Input.is_physical_key_pressed(KEY_SPACE)
	var jump := pressed and not _space_held and is_on_floor() and not swimming and not crouching
	_space_held = pressed
	var acceleration := 24.0 if is_on_floor() else 6.0
	if swimming:
		acceleration = 8.0
	_stride = _stride.move_toward(wish, acceleration * delta)
	var horizontal := _stride
	var vertical := velocity.y
	if swimming:
		vertical = _swim_vertical(delta, manual and Input.is_physical_key_pressed(KEY_CTRL), pressed)
	elif jump:
		vertical = 6.1
	elif is_on_floor():
		horizontal = _ground_velocity()
		vertical = 0.0
	else:
		vertical = maxf(vertical - GRAVITY * delta, -35.0)

	# Slow the outward component at the map edge without changing position.
	var extent := SharedTerrain.EXTENT_M - RADIUS
	horizontal.x = clampf(horizontal.x, (RADIUS - global_position.x) / delta,
			(extent - global_position.x) / delta)
	horizontal.z = clampf(horizontal.z, (RADIUS - global_position.z) / delta,
			(extent - global_position.z) / delta)
	# Accumulate sub-millimetre displacement remainders across floor sweeps.
	# Never carry blocked motion, an obstacle correction or any route target.
	var before := global_position
	var intended := _stride * delta + _fraction
	velocity = Vector3(horizontal.x, vertical, horizontal.z) + _fraction / delta
	move_and_slide()
	_fraction = Vector3.ZERO
	if not manual and not is_on_wall():
		var remainder := intended - (global_position - before)
		if absf(remainder.x) < 0.00095:
			_fraction.x = remainder.x
		if absf(remainder.z) < 0.00095:
			_fraction.z = remainder.z
