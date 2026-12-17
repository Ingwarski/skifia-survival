extends Node3D

const DATA := "res://fixture/"
const LIMIT_TICKS := 15 * 60 * 60

var land := Landscape.new()
var grove := Grove.new()
var walker := Walker.new()
var coast := Coast.new()
var sound := IslandSound.new()
var hud := FieldDisplay.new()
var tick := 0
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
	if not field or world.get("seed") != 1701 or layout.get("seed") != 1701:
		push_error("Invalid island data.")
		get_tree().quit(1)
		return
	add_child(land)
	land.build(field)
	add_child(grove)
	grove.build(land, layout.scatter)
	add_child(coast)
	coast.build()
	add_child(walker)
	walker.build(land, world.player)
	grove.update_focus(walker.global_position)
	coast.update_view(walker.camera.global_position, 0.0)
	add_child(sound)
	sound.build()
	add_child(hud)
	hud.build()
	hud.resume.connect(set_suspended.bind(false))
	hud.leave.connect(get_tree().quit)
	hud.adjust.connect(_adjust)
	if not _headless:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	initialized = true
	_refresh()


func _adjust(value: float) -> void:
	sensitivity = value


func set_suspended(value: bool) -> void:
	if not initialized or (not value and tick >= LIMIT_TICKS):
		return
	suspended = value
	sound.pause_sound(value)
	if not _headless:
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE if value else Input.MOUSE_MODE_CAPTURED
	hud.menu(value, tick >= LIMIT_TICKS)


func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT and not _headless and initialized:
		set_suspended(true)


func _unhandled_input(event: InputEvent) -> void:
	if not initialized:
		return
	if event is InputEventKey and event.pressed and not event.echo:
		match event.keycode:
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
	if not suspended and event is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		walker.look(event.screen_relative * sensitivity)


func _refresh() -> void:
	var p := walker.global_position
	hud.update_readout(walker, land.class_at(p.x, p.z), tick, grove.active_cells)


func _physics_process(delta: float) -> void:
	advance(delta)


func advance(delta: float, frame: Dictionary = {}) -> void:
	if suspended or not initialized:
		return
	walker.step_player(delta, frame)
	tick += 1
	var p := walker.global_position
	grove.update_focus(p, float(tick) / 60.0)
	coast.update_view(walker.camera.global_position, float(tick) / 60.0)
	sound.listen(p, walker.is_on_floor(), walker.swimming, land.class_at(p.x, p.z), delta)
	if tick % 3 == 0:
		_refresh()
	if tick == 30 and walker.is_on_floor() and land.tile_count == 64 and grove.pine_count == 1800 and grove.boulder_count == 240:
		print("ISLAND_A_READY seed=1701 fps_cap=%d physics_hz=%d tiles=%d trees=%d rocks=%d" % [
			Engine.max_fps, Engine.physics_ticks_per_second, land.tile_count, grove.pine_count, grove.boulder_count])
	if tick >= LIMIT_TICKS:
		set_suspended(true)
