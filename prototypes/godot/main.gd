extends Node3D

const DATA := "res://fixture/"
const LIMIT_TICKS := 15 * 60 * 60

var land := Landscape.new()
var grove := Grove.new()
var cover := Undergrowth.new()
var walker := Walker.new()
var coast := Coast.new()
var sound := IslandSound.new()
var hud := FieldDisplay.new()
var tick := 0
var hour_pending := false
var reviewing := false
var trial: RouteLog
var outing: FieldRun
var replay: SharedReplay
var guided := false
var guide_free_look := false
var guide_tick := 0
var at_start := true
var origin: Vector3
var suspended := false
var initialized := false
var sensitivity := 1.0
var _headless := DisplayServer.get_name() == "headless"


func _ready() -> void:
	Engine.max_fps = 30
	var world: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(DATA + "initial_world.json"))
	var layout: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(DATA + "placements_and_paths.json"))
	var field := SharedTerrain.decode(FileAccess.get_file_as_bytes(DATA + "heights.r16"),
			FileAccess.get_file_as_bytes(DATA + "biomes.r8"))
	replay = SharedReplay.decode(FileAccess.get_file_as_string(DATA + "input_and_camera_replay.json"))
	if not field or not replay or world.get("seed") != 1701 or layout.get("seed") != 1701:
		push_error("Invalid island data.")
		get_tree().quit(1)
		return
	add_child(land)
	land.build(field)
	add_child(grove)
	grove.build(land, layout.scatter)
	add_child(cover)
	cover.build(land)
	add_child(coast)
	coast.build()
	add_child(walker)
	walker.build(land, world.player)
	origin = walker.global_position
	grove.update_focus(walker.global_position)
	cover.update_focus(walker.global_position, 0.0)
	coast.update_view(walker.camera.global_position, 0.0)
	add_child(sound)
	sound.build()
	add_child(hud)
	hud.build()
	hud.resume.connect(set_suspended.bind(false))
	hud.leave.connect(get_tree().quit)
	hud.adjust.connect(_adjust)
	hud.toggle_crouch.toggled.connect(walker.set_crouch_toggle)
	hud.toggle_sprint.toggled.connect(walker.set_sprint_toggle)
	initialized = true
	hour_pending = not _headless and OS.get_cmdline_user_args().has("--skifia-hour")
	reviewing = not _headless and OS.get_cmdline_user_args().has("--skifia-views")
	if reviewing and hour_pending:
		get_tree().quit(1)
		return
	if not _headless:
		hud.detail.toggled.connect(func(_on: bool): _resize_scene())
		get_window().size_changed.connect(_resize_scene)
		_resize_scene()
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	if reviewing:
		hud.visible = false
		DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
		var complete: bool = await IslandViews.record(self)
		get_tree().quit(0 if complete else 1)
		return
	_refresh()


## Only scale the world. Keep the interface at full output resolution.
static func scene_scale(pixels: Vector2i, detail: bool) -> float:
	var limit := Vector2(1920, 1200) if detail else Vector2(1600, 1000)
	var fit := limit / Vector2(pixels.maxi(1))
	return minf(1.0, minf(fit.x, fit.y))


func _resize_scene() -> void:
	var window := get_window()
	window.scaling_3d_scale = scene_scale(window.size, hud.detail.button_pressed)


func _adjust(value: float) -> void:
	sensitivity = value


func start_outing(laps: int) -> void:
	if suspended or not at_start or hud.detail.button_pressed or walker.global_position.distance_to(origin) >= 0.15:
		return
	outing = FieldRun.new()
	if not outing.begin(self, laps, true):
		push_error("Interaction or storage check failed")
		get_tree().quit(1)
		return
	hud.diagnostics = true
	at_start = false
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	Engine.max_fps = 60 if laps == 6 else 30


func start_trial(cap: int) -> void:
	if not at_start or suspended or tick >= LIMIT_TICKS - 18000 or hud.detail.button_pressed:
		return
	if trial or walker.global_position.distance_to(origin) >= 0.15:
		return
	var logbook := RouteLog.new()
	if not logbook.begin(cap):
		return
	trial = logbook
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	Engine.max_fps = cap
	hud.diagnostics = true
	toggle_guide()
	trial.sample(0, walker, "run")


func finish_trial(status: String) -> void:
	trial.sample(guide_tick, walker, status)
	trial = null
	suspended = true
	Engine.max_fps = 10
	get_tree().quit()


func set_suspended(value: bool) -> void:
	if value and (hour_pending or reviewing):
		hour_pending = false
		get_tree().quit(1)
		return
	if value and outing:
		outing.close()
		suspended = true
		get_tree().quit()
		return
	if value and trial:
		finish_trial("interrupted")
		return
	if not initialized or (not value and tick >= LIMIT_TICKS):
		return
	suspended = value
	Engine.max_fps = 10 if value else 30
	sound.pause_sound(value)
	hud.menu(value, tick >= LIMIT_TICKS)
	if not _headless:
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE if value else Input.MOUSE_MODE_CAPTURED


func _notification(what: int) -> void:
	if not initialized or _headless:
		return
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT:
		set_suspended(true)
	elif what == NOTIFICATION_WM_WINDOW_FOCUS_IN and not suspended:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


# Captured motion lands at the centre of the HUD. Read it before GUI dispatch.
# During pause, all motion and clicks go to the normal menu controls.
func _input(event: InputEvent) -> void:
	if not initialized or suspended or _headless or trial or outing or reviewing:
		return
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		if Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
			Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
			get_viewport().set_input_as_handled()
	elif event is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		var motion: Vector2 = event.screen_relative
		if motion.is_zero_approx():
			# The fallback is in stretched viewport units. Restore the physical
			# pixel delta so Retina and scaled windows have the same sensitivity.
			motion = get_viewport().get_screen_transform().basis_xform(event.relative)
		if motion.is_finite() and not motion.is_zero_approx():
			guide_free_look = guided
			walker.look(motion * sensitivity)
			get_viewport().set_input_as_handled()


func _unhandled_input(event: InputEvent) -> void:
	if not initialized:
		return
	if event is InputEventKey and event.pressed and not event.echo:
		if hour_pending or trial or outing or reviewing:
			if event.physical_keycode == KEY_ESCAPE:
				set_suspended(true)
			return
		match event.physical_keycode:
			KEY_7, KEY_8, KEY_9:
				start_outing({KEY_7: 1, KEY_8: 6, KEY_9: 9}[event.physical_keycode])
			KEY_3, KEY_4, KEY_5, KEY_6:
				start_trial({KEY_3: 30, KEY_4: 40, KEY_5: 45, KEY_6: 60}[event.physical_keycode])
			KEY_T:
				if not suspended:
					toggle_guide()
			KEY_W, KEY_S, KEY_A, KEY_D, KEY_SPACE, KEY_CTRL, KEY_C:
				if not suspended:
					guided = false
					at_start = false
					if event.physical_keycode == KEY_CTRL or event.physical_keycode == KEY_C:
						walker.press_modifier(event.physical_keycode)
			KEY_SHIFT:
				if not suspended and not guided:
					walker.press_modifier(KEY_SHIFT)
			KEY_ESCAPE:
				set_suspended(not suspended)
			KEY_F1:
				hud.diagnostics = not hud.diagnostics
				_refresh()
			KEY_F2:
				hud.switch_language()
				_refresh()
			KEY_H:
				hud.toggle_display()


func toggle_guide() -> void:
	if guided:
		guided = false
	elif at_start and walker.global_position.distance_to(origin) < 0.15:
		guided = true
		guide_free_look = false
		at_start = false
	_refresh()


func _refresh() -> void:
	var p := walker.global_position
	hud.update_readout(walker, land.class_at(p.x, p.z), tick, grove.active_cells, guided, at_start)


func _physics_process(delta: float) -> void:
	if reviewing:
		return
	if hour_pending and tick >= 120:
		hour_pending = false
		if get_window().has_focus() and not outing and not trial:
			start_outing(6)
		if not outing:
			get_tree().quit(1)
			return
	advance(delta)


func advance(delta: float) -> void:
	if suspended or not initialized:
		return
	if outing:
		outing.step(self, delta)
		if not outing.failed.is_empty() or outing.state.tick == outing.stop_tick:
			outing.close()
			suspended = true
			get_tree().quit(0 if outing.failed.is_empty() else 1)
			return
	elif guided:
		walker.step_player(delta, replay.sample(guide_tick), not guide_free_look)
		guide_tick += 1
		if trial and guide_tick % SharedReplay.TICK_HZ == 0:
			if guide_tick == 300 * SharedReplay.TICK_HZ:
				finish_trial("complete")
				return
			trial.sample(guide_tick, walker, "run")
		if guide_tick == 300 * SharedReplay.TICK_HZ:
			guided = false
	else:
		walker.step_player(delta)
	tick += 1
	var p := walker.global_position
	grove.update_focus(p, float(tick) / 60.0)
	cover.update_focus(p, float(tick) / 60.0)
	coast.update_view(walker.camera.global_position, float(tick) / 60.0)
	sound.listen(walker, land.class_at(p.x, p.z), delta)
	if tick % 3 == 0:
		_refresh()
	if tick == 30 and walker.is_on_floor() and land.tile_count == 64 and grove.pine_count == 1800 and grove.boulder_count == 240:
		print("ISLAND_A_READY seed=1701 fps_cap=%d physics_hz=%d tiles=%d trees=%d rocks=%d" % [
			Engine.max_fps, Engine.physics_ticks_per_second, land.tile_count, grove.pine_count, grove.boulder_count])
	if tick >= LIMIT_TICKS and not outing:
		set_suspended(true)
