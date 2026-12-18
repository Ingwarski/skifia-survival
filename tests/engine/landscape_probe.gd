extends SceneTree

## The runner stages this outside the shipped app. The rendering pass uses a
## separate inspection camera. The movement pass never sets a body transform.
var game
var failure := ""


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	game = load("res://main.tscn").instantiate()
	root.add_child(game)
	if not game.initialized:
		quit(1)
		return
	game.set_physics_process(false)
	if "--mouse" in OS.get_cmdline_user_args():
		await _mouse_probe()
	elif "--outing" in OS.get_cmdline_user_args():
		await _outing()
	elif "--views" in OS.get_cmdline_user_args():
		await _views()
	else:
		await _exercise()
	if not failure.is_empty():
		push_error(failure)
		quit(1)
		return
	print("ISLAND_PROBE_OK")
	quit(0)


func check(condition: bool, reason: String) -> void:
	if not condition and failure.is_empty():
		failure = reason
		print("FIRST_MISMATCH ", reason)


func _ground(x: float, z: float, lift: float = 0) -> void:
	var top := Vector3(x, 220, z)
	var query := PhysicsRayQueryParameters3D.create(top, Vector3(x, -50, z))
	query.exclude = [game.walker.get_rid()]
	var space: PhysicsDirectSpaceState3D = root.world_3d.direct_space_state
	var hit := space.intersect_ray(query)
	check(not hit.is_empty(), "Missing collision at %s" % top)
	if hit.is_empty():
		return
	var gap: float = hit.position.y - game.land.height_at(x, z)
	check(gap > lift if lift > 0 else absf(gap) < 0.05, "Collision gap %.3f at %s" % [gap, top])


func _exercise() -> void:
	var player: Walker = game.walker
	check(Engine.max_fps == 30 and Engine.physics_ticks_per_second == 60, "Cadence")
	check(game.land.tile_count == 64 and game.grove.pine_count == 1800 and game.grove.boulder_count == 240, "Geometry counts")
	for i in range(30):
		await physics_frame
		game.advance(1.0 / 60.0)
	check(player.is_on_floor(), "Spawn contact")
	for at in [Vector2(650.390625, 873.046875), Vector2(708.984375, 1321.2890625),
			Vector2(749.99, 1293), Vector2(750, 1293), Vector2(750.01, 1293), Vector2(602, 1125)]:
		_ground(at.x, at.y)
	_ground(888, 369, 8)
	_ground(1058, 725, 0.5)
	var saved := player.global_position
	game.set_suspended(true)
	for i in range(6):
		await physics_frame
		game.advance(1.0 / 60.0)
	check(game.tick == 30 and player.global_position == saved and game.hud.panel.visible and Engine.max_fps == 10, "Pause")
	game.hud.switch_language()
	check(game.hud.back.text == "Resume", "English controls")
	game.hud.switch_language()
	check(game.hud.back.text == "Продовжити", "Ukrainian controls")
	game.set_suspended(false)
	player.look(Vector2(1250, 1300))
	check(absf(player.pitch_deg + 89.0) < 0.001 and absf(player.yaw_deg - 9.59) < 0.01, "Camera wrap/clamp")
	_key(KEY_T, true)
	_key(KEY_T, false)
	check(game.guided, "Start guided movement at spawn")
	var route: Array = JSON.parse_string(FileAccess.get_file_as_string("res://route.json"))
	var peak_error := 0.0
	var high_y := 0.0
	var wet_ticks := 0
	var min_cells: int = game.grove.active_cells
	var max_cells := min_cells
	var misses := 0
	for t in range(18000):
		await physics_frame
		game.advance(1.0 / 60.0)
		var p := player.global_position
		if not p.is_finite() or p.y < -6:
			check(false, "Lost contact at tick %d" % t)
			break
		high_y = maxf(high_y, p.y)
		if player.swimming:
			wet_ticks += 1
		if (t+1) % 60 != 0:
			continue
		var row: Dictionary = route[(t+1)/60]
		var error := Vector2(p.x, p.z).distance_to(Vector2(row.east_m, row.south_m))
		peak_error = maxf(peak_error, error)
		var limit := 1.5 if row.mode == "walk" else 2.0
		if error > limit or row.locomotion != player.locomotion:
			misses += 1
			if misses < 5 or (t+1) % 1800 == 0:
				print("ROUTE ", t+1, " error=", error, " state=", player.locomotion, " expected=", row.locomotion, " at=", p)
		check(absf(wrapf(player.yaw_deg - row.yaw_deg, -180, 180)) <= 2 and absf(player.pitch_deg - row.pitch_deg) <= 2, "View at tick %d" % t)
		min_cells = mini(min_cells, game.grove.active_cells)
		max_cells = maxi(max_cells, game.grove.active_cells)
	print("LANDSCAPE_METRICS checkpoints=300 misses=%d peak_error_m=%.4f high_m=%.2f swim_ticks=%d cells=%d..%d" % [
		misses, peak_error, high_y, wet_ticks, min_cells, max_cells])
	check(misses == 0, "Movement exceeded requested limits")
	check(high_y >= 93.0 and wet_ticks > 2300 and not player.swimming, "Incomplete sea to ridge traversal")
	check(min_cells > 0 and min_cells < max_cells, "No change in streaming")
	check(game.guide_tick == 18000 and not game.guided, "Guided leg must hand back control")
	game.toggle_guide()
	check(not game.guided, "Cannot restart by teleporting to the beach")
	await _manual_input(player)
	await _clearance_probe(player)
	await _stance_controls(player)
	await _dive_probe(player)
	game.tick = game.LIMIT_TICKS - 1
	game.advance(1.0 / 60.0)
	game.set_suspended(false)
	check(game.suspended and not game.hud.back.visible, "Test must stop at fifteen minutes")


func _key(code: Key, pressed: bool) -> void:
	var input := InputEventKey.new()
	input.keycode = code
	input.physical_keycode = code
	input.pressed = pressed
	Input.parse_input_event(input)
	Input.flush_buffered_events()


func _advance_ticks(count: int) -> void:
	for t in range(count):
		await physics_frame
		game.advance(1.0 / 60.0)


func _metres_in_one_second(player: Walker) -> float:
	await _advance_ticks(18) # Allow acceleration and changes of posture to settle.
	var start := player.global_position
	await _advance_ticks(60)
	var displacement := player.global_position - start
	return Vector2(displacement.x, displacement.z).length()


func _manual_input(player: Walker) -> void:
	# Exercise the keyboard path only after the timed reference has finished.
	_key(KEY_W, true)
	var walked := await _metres_in_one_second(player)
	_key(KEY_SHIFT, true)
	var ran := await _metres_in_one_second(player)
	_key(KEY_CTRL, true)
	var low := await _metres_in_one_second(player)
	check(player.crouching and absf(low - 1.8) < 0.05, "Crouch overrides held sprint")
	_key(KEY_CTRL, false)
	_key(KEY_SHIFT, false)
	_key(KEY_W, false)
	await _advance_ticks(18)
	var finish := player.global_position
	_key(KEY_SPACE, true)
	var lift := 0.0
	for t in range(75):
		await physics_frame
		game.advance(1.0/60.0)
		lift = maxf(lift, player.global_position.y - finish.y)
	_key(KEY_SPACE, false)
	print("CONTROL_CHECK walk_m=%.2f run_m=%.2f crouch_m=%.2f jump_m=%.2f" % [walked, ran, low, lift])
	check(absf(walked - 3.5) < 0.05 and absf(ran - 6.4) < 0.05, "Physical walk or sprint pace")
	check(lift > 0.65 and player.is_on_floor(), "Physical jump and landing")


func _stance_controls(player: Walker) -> void:
	var ui: FieldDisplay = game.hud
	check(not ui.toggle_sprint.button_pressed and not ui.toggle_crouch.button_pressed, "Default hold controls")
	_key(KEY_C, true)
	await _advance_ticks(3)
	var eye := player.camera.position.y
	check(eye > 1.02 and eye < 1.62, "Crouch should lower the view gradually")
	game.set_suspended(true)
	_key(KEY_C, false)
	await _advance_ticks(12)
	check(is_equal_approx(player.camera.position.y, eye), "Stance changed during pause")
	ui.toggle_crouch.button_pressed = true
	ui.toggle_sprint.button_pressed = true
	game.set_suspended(false)
	await _advance_ticks(12)
	_check_stance(player, 1.80, 1.62)
	_key(KEY_C, true)
	_key(KEY_C, false)
	await _advance_ticks(12)
	check(player.crouching and ui.region.text.contains("У присіді"), "Toggle crouch and HUD")
	_key(KEY_CTRL, true)
	_key(KEY_CTRL, false)
	await _advance_ticks(12)
	_check_stance(player, 1.80, 1.62)
	_key(KEY_SHIFT, true)
	_key(KEY_SHIFT, false)
	_key(KEY_S, true)
	await _advance_ticks(20)
	check(absf(Vector2(player.velocity.x, player.velocity.z).length() - 6.4) < 0.1, "Latched sprint")
	_key(KEY_SHIFT, true)
	_key(KEY_SHIFT, false)
	await _advance_ticks(12)
	check(absf(Vector2(player.velocity.x, player.velocity.z).length() - 3.5) < 0.1, "Toggle sprint off")
	_key(KEY_S, false)
	ui.toggle_crouch.button_pressed = false
	ui.toggle_sprint.button_pressed = false
	await _advance_ticks(15)
	if failure.is_empty():
		print("STANCE_CHECK hold smooth pause crouch_toggle sprint_toggle")


func _dive_probe(player: Walker) -> void:
	# A separate swimmer starts on the submerged reference sample. Leave the
	# timed player's transform and the shared replay untouched.
	var swimmer := Walker.new()
	root.add_child(swimmer)
	# The input pair is east and south. Walker samples elevation itself.
	swimmer.build(game.land, {"position_m": [708.984375, 1321.2890625],
			"camera": {"vertical_fov_deg": 65, "yaw_deg": 0, "pitch_deg": 0}})
	var initial := swimmer.global_position
	check(initial.distance_to(Vector3(708.984375, -3.1375, 1321.2890625)) < 0.01, "Swimmer spawn sample")
	for i in range(150):
		await physics_frame
		swimmer.step_player(1.0 / 60.0)
	var surface := swimmer.camera.global_position.y
	print("FLOAT_CHECK initial=", initial, " position=", swimmer.global_position, " eye=", surface, " swim=", swimmer.swimming)
	check(swimmer.swimming and surface > 0.0, "Swimmer did not reach the surface")
	_key(KEY_CTRL, true)
	for i in range(30):
		await physics_frame
		swimmer.step_player(1.0 / 60.0)
	var deep := swimmer.camera.global_position.y
	print("WATER_CHECK position=", swimmer.global_position, " eye=", deep, " swim=", swimmer.swimming,
			" crouch=", swimmer.crouching, " ctrl=", Input.is_physical_key_pressed(KEY_CTRL))
	_key(KEY_CTRL, false)
	check(swimmer.swimming and not swimmer.crouching and deep < 0.0, "Control must still dive while swimming")
	_check_stance(swimmer, 1.80, 1.62)
	for i in range(120):
		await physics_frame
		swimmer.step_player(1.0 / 60.0)
	check(swimmer.swimming and swimmer.camera.global_position.y > 0.0, "Release Control to float back up")
	swimmer.queue_free()
	player.camera.current = true
	if failure.is_empty():
		print("DIVE_CHECK control_underwater")


func _motion(delta: Vector2, scaled: Vector2 = Vector2.ZERO) -> void:
	var event := InputEventMouseMotion.new()
	event.position = root.get_visible_rect().get_center()
	event.global_position = event.position
	event.relative = scaled
	event.screen_relative = delta
	Input.parse_input_event(event)
	Input.flush_buffered_events()


func _click(point: Vector2) -> void:
	# GUI positions are already in viewport coordinates.
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = point
		event.global_position = point
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		root.push_input(event, true)


func _mouse_probe() -> void:
	var player: Walker = game.walker
	var ui: FieldDisplay = game.hud
	await process_frame
	check(ui.overlay.is_visible_in_tree() and player.camera.current, "Camera and HUD must be live")
	check(Input.mouse_mode == Input.MOUSE_MODE_CAPTURED, "Capture on start")
	var heading := player.yaw_deg
	var pitch := player.pitch_deg
	var view := player.camera.global_basis
	_motion(Vector2(40, -20), Vector2(20, -10))
	check(is_equal_approx(player.yaw_deg, heading + 4.0) and is_equal_approx(player.pitch_deg, pitch + 2.0)
			and not player.camera.global_basis.is_equal_approx(view), "Look through HUD using screen pixels")
	_key(KEY_ESCAPE, true)
	_key(KEY_ESCAPE, false)
	await process_frame
	check(game.suspended and Input.mouse_mode == Input.MOUSE_MODE_VISIBLE, "Release cursor in menu")
	view = player.camera.global_basis
	_motion(Vector2(200, 120))
	check(player.camera.global_basis.is_equal_approx(view), "View moved during pause")
	ui.scale_bar.value = 0.5
	_click(ui.toggle_crouch.get_global_rect().get_center())
	check(ui.toggle_crouch.button_pressed and not ui.toggle_sprint.button_pressed, "Independent toggle controls")
	_click(ui.toggle_crouch.get_global_rect().get_center())
	_click(ui.detail.get_global_rect().get_center())
	check(ui.detail.button_pressed and game.suspended, "Sharper image menu switch")
	check(is_equal_approx(game.scene_scale(Vector2i(2560, 1600), true), 0.75)
			and is_equal_approx(game.scene_scale(Vector2i(2560, 1600), false), 0.625)
			and is_equal_approx(game.scene_scale(Vector2i(1280, 800), false), 1.0), "Scene pixel budgets")
	_click(ui.detail.get_global_rect().get_center())
	_click(ui.back.get_global_rect().get_center())
	check(not game.suspended and not ui.detail.button_pressed and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED, "Click Resume")
	_motion(Vector2(40, -20))
	check(is_equal_approx(player.yaw_deg, heading + 6.0) and is_equal_approx(player.pitch_deg, pitch + 3.0), "Sensitivity after resume")
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	_motion(Vector2(200, 100))
	_click(root.get_visible_rect().get_center())
	check(Input.mouse_mode == Input.MOUSE_MODE_CAPTURED, "Click did not recapture mouse")
	_motion(Vector2.ZERO, Vector2(-120, 60))
	print("RELATIVE_CHECK window=", root.size, " scale=", root.get_screen_transform().get_scale(),
			" yaw_error=", player.yaw_deg - heading, " pitch_error=", player.pitch_deg - pitch)
	check(is_equal_approx(player.yaw_deg, heading) and is_equal_approx(player.pitch_deg, pitch), "Relative input after recapture")
	ui.scale_bar.value = 1
	_key(KEY_T, true)
	_key(KEY_T, false)
	_motion(Vector2(70, -40))
	await physics_frame
	game.advance(1.0 / 60.0)
	check(game.guided and game.guide_tick == 1 and is_equal_approx(player.yaw_deg, heading + 7)
			and is_equal_approx(player.pitch_deg, pitch + 4), "Guided view snapped back")
	_key(KEY_C, true)
	await physics_frame
	game.advance(1.0 / 60.0)
	check(not game.guided and player.crouching, "Crouch must take over the guided walk")
	_key(KEY_C, false)
	_motion(Vector2(-70, 40))
	game._refresh()
	check(not game.guided and is_equal_approx(player.yaw_deg, heading), "Manual look after guided mode")
	game.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	await process_frame
	game.notification(Node.NOTIFICATION_WM_WINDOW_FOCUS_IN)
	check(game.suspended and ui.panel.visible and Input.mouse_mode == Input.MOUSE_MODE_VISIBLE,
			"Focus return must leave pause in control")
	_click(ui.back.get_global_rect().get_center())
	_motion(Vector2(50, 0))
	check(not game.suspended and is_equal_approx(player.yaw_deg, heading + 5), "Look after focus loss")
	_motion(Vector2(-50, 0))
	if failure.is_empty():
		print("MOUSE_CHECK hud pause sensitivity resume recapture guided manual focus ", DisplayServer.get_name(),
				" ", RenderingServer.get_current_rendering_driver_name())


func _views() -> void:
	var camera := Camera3D.new()
	root.add_child(camera)
	camera.fov = 65.0
	camera.near = 0.05
	camera.far = 1500
	camera.current = true
	var output := OS.get_environment("VIEW_DIR")
	for pose in [["beach", 786, 1280, 244.59, -6], ["forest", 570, 1130, 335, 3],
			["ridge", 650, 874, 107, -12], ["below", 734, 1317, 270, 4], ["menu", 786, 1280, 333, -4]]:
		var y: float = game.land.height_at(pose[1], pose[2]) + 1.62
		camera.global_position = Vector3(pose[1], y, pose[2])
		camera.rotation_degrees = Vector3(pose[4], -pose[3], 0)
		game.grove.update_focus(camera.global_position)
		game.cover.update_focus(camera.global_position, 5)
		game.coast.update_view(camera.global_position, 5)
		check(game.coast.underwater == (pose[0] == "below"), "Waterline transition")
		game.hud.overlay.visible = pose[0] == "beach"
		game.hud.menu(pose[0] == "menu", false)
		for i in range(4):
			await RenderingServer.frame_post_draw
		var frame := root.get_texture().get_image()
		check(frame.get_width() >= 720 and not frame.is_empty(), "Missing render")
		var span := 0.0
		for i in range(1, 20):
			span += absf(frame.get_pixel(20, 20).get_luminance() - frame.get_pixel(i * 31, i * 20).get_luminance())
		check(span > 0.1, "Flat render " + pose[0])
		check(frame.save_jpg(output.path_join(pose[0]+".jpg"), 0.93) == OK, "Failed to save review frame")
	check(root.screen_space_aa == Viewport.SCREEN_SPACE_AA_FXAA and root.msaa_3d == Viewport.MSAA_2X, "Edge smoothing")
	print("RENDER_CHECK ", RenderingServer.get_current_rendering_method(), " ", RenderingServer.get_current_rendering_driver_name(),
			" output=", root.size, " scale=", root.scaling_3d_scale)
	camera.queue_free()
	game.walker.camera.current = true
	game.hud.menu(false, false)
	game.hud.overlay.visible = true
	await _mouse_probe()


func _check_stance(player: Walker, height: float, eye: float) -> void:
	check(absf(player.camera.position.y - eye) < 0.01, "Unexpected eye height for stance")
	for child in player.get_children():
		var collider := child as CollisionShape3D
		if collider == null or collider.disabled or not collider.shape is CapsuleShape3D:
			continue
		var capsule := collider.shape as CapsuleShape3D
		check(absf(capsule.height - height) < 0.01, "Unexpected capsule height for stance")
		check(absf(collider.position.y - capsule.height * 0.5) < 0.01, "Capsule left the feet")
		return
	check(false, "Missing active player capsule")


func _clearance_probe(player: Walker) -> void:
	# Keep the player at the end of the manual walk. Only the test ceiling moves.
	check(player.is_on_floor() and not player.crouching, "Clearance test must start standing")
	_check_stance(player, 1.80, 1.62)
	var feet := player.global_position
	_key(KEY_CTRL, true)
	for i in range(15):
		await physics_frame
		game.advance(1.0 / 60.0)
	check(player.crouching, "Control must lower the player")
	_check_stance(player, 1.20, 1.02)

	# The underside is 1.40 m above the feet, between the two capsule heights.
	var ceiling := StaticBody3D.new()
	var collider := CollisionShape3D.new()
	var slab := BoxShape3D.new()
	slab.size = Vector3(3.0, 0.20, 3.0)
	collider.shape = slab
	ceiling.add_child(collider)
	ceiling.position = feet + Vector3.UP * 1.50
	root.add_child(ceiling)
	await physics_frame
	game.advance(1.0 / 60.0)
	var ray := PhysicsRayQueryParameters3D.create(feet + Vector3.UP * 1.25, feet + Vector3.UP * 1.75)
	ray.exclude = [player.get_rid()]
	check(root.world_3d.direct_space_state.intersect_ray(ray).get("collider") == ceiling, "Missing low ceiling")
	_key(KEY_CTRL, false)
	for i in range(30):
		if i == 15:
			_key(KEY_SPACE, true)
		if i == 17:
			_key(KEY_SPACE, false)
		await physics_frame
		game.advance(1.0 / 60.0)
		check(player.crouching, "Stood under a low ceiling")
		check(player.global_position.distance_to(feet) < 0.03, "Moved or jumped under a low ceiling")
		_check_stance(player, 1.20, 1.02)

	ceiling.queue_free()
	for i in range(18):
		await physics_frame
		game.advance(1.0 / 60.0)
	check(not player.crouching and player.is_on_floor(), "Did not stand after clearing the ceiling")
	check(player.global_position.distance_to(feet) < 0.03, "Standing displaced the player")
	_check_stance(player, 1.80, 1.62)
	if failure.is_empty():
		print("CLEARANCE_CHECK crouch blocked_stand blocked_jump auto_stand")

func _outing() -> void:
	for i in range(30):
		await physics_frame
		game.advance(1.0 / 60.0)
	var run := FieldRun.new()
	if not run.begin(game, 6, false):
		check(false, "Interaction recovery check failed")
		return
	for i in range(6 * 36000):
		await physics_frame
		run.step(game, 1.0 / 60.0)
		if i % 36000 == 35999 or (i < 36000 and i % 1800 == 1799) or not run.failed.is_empty():
			print("FIELD ", run.state.tick, " ", game.walker.global_position, " ", run.failed)
		if not run.failed.is_empty():
			check(false, run.failed)
			return
	var s := run.state
	check(s.actions_done == 54 and s.fittings == 60 and s.energy == 120 and s.blanks == 60, "Incomplete work")
	check(not s.door_open and not s.vehicle_occupied and s.player_scrap == 6 and s.storage_scrap == 3, "Incomplete return")
	check(Vector2(game.walker.position.x, game.walker.position.z).distance_to(Vector2(786, 1280)) <= 0.5, "Return drift")
	print("OUTING_PROBE ", s.tick, " ", game.walker.position)
