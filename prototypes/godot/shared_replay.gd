class_name SharedReplay
extends RefCounted

## Load the verified seed 1701 replay once. Only input repeats at the lap boundary.
const TICK_HZ := 60
const LAP_TICKS := 36000
const VERTICAL_FOV_DEG := 65
const MODES := ["walk", "swim", "run", "idle", "drive"]

var _motion: Array
var _camera: Array
var _actions := {}


static func decode(json_text: String) -> SharedReplay:
	var data: Variant = JSON.parse_string(json_text)
	if not data is Dictionary or data.get("status") != "proposed":
		push_error("Expected the proposed replay.")
		return null
	var header := {
		"version": 1, "seed": 1701, "tick_hz": TICK_HZ,
		"lap_ticks": LAP_TICKS, "vertical_fov_deg": VERTICAL_FOV_DEG,
	}
	for field in header:
		if not _number(data.get(field)) or data[field] != header[field]:
			push_error("Invalid replay field %s." % field)
			return null
	for track in ["motion", "camera", "actions"]:
		if not _valid_track(data.get(track), track):
			push_error("Invalid replay track %s." % track)
			return null
	var replay := SharedReplay.new()
	replay._motion = data.motion
	replay._camera = data.camera
	for edge in data.actions:
		replay._actions[int(edge.tick)] = edge.action
	return replay


static func _number(value: Variant) -> bool:
	return (value is float or value is int) and is_finite(value)


static func _valid_track(keys: Variant, track: String) -> bool:
	if not keys is Array:
		return false
	var previous := -1
	for key in keys:
		if not key is Dictionary or not _number(key.get("tick")):
			return false
		var tick: float = key.tick
		if tick != floorf(tick) or tick <= previous or tick > LAP_TICKS:
			return false
		previous = int(tick)
		match track:
			"motion":
				if not _number(key.get("east_mps")) or not _number(key.get("south_mps")):
					return false
				if key.get("mode") not in MODES:
					return false
				if not Vector3(key.east_mps, 0, key.south_mps).is_finite():
					return false
			"camera":
				if not _number(key.get("yaw_deg")) or not _number(key.get("pitch_deg")):
					return false
				if key.yaw_deg < 0 or key.yaw_deg >= 360 or absf(key.pitch_deg) > 90:
					return false
			"actions":
				if tick == LAP_TICKS or not key.get("action") is String:
					return false
				if key.action.strip_edges().is_empty():
					return false
	return track == "actions" or (previous == LAP_TICKS and keys[0].tick == 0)


## The last key is the right endpoint of the last interval.
static func _interval(keys: Array, tick: int) -> int:
	var left := 0
	var right := keys.size() - 1
	while right - left > 1:
		var mid := (left + right) >> 1
		if keys[mid].tick <= tick:
			left = mid
		else:
			right = mid
	return left


## Pass the wish to normal locomotion. World +X points east and +Z points south.
func sample(absolute_tick: int) -> Dictionary:
	if absolute_tick < 0:
		push_error("Replay tick must be nonnegative.")
		return {}
	var tick := absolute_tick % LAP_TICKS
	var i := _interval(_motion, tick)
	var a: Dictionary = _motion[i]
	var b: Dictionary = _motion[i + 1]
	var mode: String = a.mode
	var u: float = (tick + 0.5 - a.tick) / (b.tick - a.tick)
	var east := lerpf(a.east_mps, b.east_mps, u)
	var south := lerpf(a.south_mps, b.south_mps, u)

	i = _interval(_camera, tick)
	a = _camera[i]
	b = _camera[i + 1]
	u = (float(tick) - a.tick) / (b.tick - a.tick)
	u = u * u * (3.0 - 2.0 * u)
	var arc := fposmod(b.yaw_deg - a.yaw_deg + 180.0, 360.0) - 180.0
	var yaw := fposmod(a.yaw_deg + u * arc, 360.0)
	var pitch := lerpf(a.pitch_deg, b.pitch_deg, u)
	var y := deg_to_rad(yaw)
	var p := deg_to_rad(pitch)
	return {
		"wish_velocity": Vector3(east, 0, south),
		"view_direction": Vector3(sin(y) * cos(p), sin(p), -cos(y) * cos(p)),
		"yaw_deg": yaw,
		"pitch_deg": pitch,
		"mode": mode,
		"action": _actions.get(tick, ""),
	}
