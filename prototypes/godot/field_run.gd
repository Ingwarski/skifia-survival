class_name FieldRun
extends RefCounted

## The whole outing is driven by the same physics clock. No waypoint positions
## are read by the controller. All motion still goes through collision.
var sites := FieldSites.new()
var state := Outing.new()
var stop_tick: int
var failed := ""
var stream: FileAccess
var _start: int
var _heading := deg_to_rad(77.0)
var _speed := 0.0
var _after_action := false


func begin(game, laps: int, logging: bool) -> bool:
	if laps not in [1, 6, 9] or not Outing.verify():
		return false
	game.add_child(sites)
	sites.build(game.land)
	sites.update_state(state, game.walker.global_position, _heading, game.coast)
	stop_tick = laps * SharedReplay.LAP_TICKS
	if logging:
		var epoch := roundi(Time.get_unix_time_from_system() * 1000.0)
		stream = FileAccess.open("user://outing-%d-%d.jsonl" % [OS.get_process_id(), epoch], FileAccess.WRITE)
		if not stream:
			return false
	_start = Time.get_ticks_usec()
	return true


func _checkpoint(game, command: Dictionary) -> void:
	var t := state.tick
	var p: Walker = game.walker
	var at := p.global_position
	var phase := t % 36000
	var weather := "clear_dawn" if phase < 7200 else "clear_daylight"
	if phase >= 18000:
		weather = "dusk_before_storm" if phase < 28800 else "storm_clearing_to_dawn"
	var actors := sites.patrols.active_positions()
	if actors.size() != (3 if phase >= 7200 and phase < 18000 else (20 if phase >= 18000 and phase < 28800 else 0)):
		failed = "patrol count"
	if not stream:
		return
	var row := {
		"tick": t, "elapsed_s": (Time.get_ticks_usec() - _start) / 1000000.0,
		"mode": command.mode, "weather": weather,
		"locomotion": "vehicle" if state.vehicle_occupied else p.locomotion,
		"east_m": at.x, "south_m": at.z, "yaw_deg": p.yaw_deg,
		"pitch_deg": p.pitch_deg, "vertical_fov_deg": p.camera.fov,
		"actions_done": state.actions_done, "player_scrap": state.player_scrap,
		"storage_scrap": state.storage_scrap, "storage_open": state.storage_open,
		"vehicle_occupied": state.vehicle_occupied, "vehicle_m": [state.car_east, state.car_south],
		"door_open": state.door_open, "actors": actors, "energy": state.energy,
		"blanks": state.blanks, "fittings": state.fittings,
	}
	stream.store_line(JSON.stringify(row, "", false, true))
	stream.flush()


func step(game, delta: float) -> void:
	var player: Walker = game.walker
	var frame: Dictionary = game.replay.sample(state.tick)
	var at := player.global_position
	if state.tick % 60 == 0 or _after_action or frame.action != "":
		_checkpoint(game, frame)
	_after_action = frame.action != ""
	if not state.interact(frame.action, at.x, at.z):
		failed = "%s out of range at %s" % [frame.action, at]
		return
	if state.vehicle_occupied:
		# Rate-limited steering and throttle. Preserve the last heading when parked.
		var wish: Vector3 = frame.wish_velocity
		_speed = move_toward(_speed, wish.length(), delta * 13.0)
		if wish.length() > 0.001:
			_heading = rotate_toward(_heading, atan2(wish.x, -wish.z), delta * 2.6)
		frame.wish_velocity = Vector3(sin(_heading), 0.0, -cos(_heading)) * _speed
	player.step_player(delta, frame, true)
	if state.vehicle_occupied:
		state.car_east = player.global_position.x
		state.car_south = player.global_position.z
	state.advance()
	sites.update_state(state, player.global_position, _heading, game.coast)
	if state.tick == stop_tick:
		_checkpoint(game, game.replay.sample(state.tick))


func close() -> void:
	if stream:
		stream.close()
		stream = null
