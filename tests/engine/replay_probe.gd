extends SceneTree

const LIMIT := 0.00001
const FIELDS := ["east_mps", "south_mps", "yaw_deg", "pitch_deg", "view_east", "view_up", "view_south"]


func _initialize() -> void:
	if not _probe():
		quit(1)
		return
	print("GODOT_REPLAY_OK")
	quit(0)


func _probe() -> bool:
	var terrain := SharedTerrain.decode(
		FileAccess.get_file_as_bytes("res://heights.r16"),
		FileAccess.get_file_as_bytes("res://biomes.r8")
	)
	if terrain == null:
		push_error("Terrain decode failed.")
		return false
	if (terrain.vertex(222, 298) != Vector3(650.390625, 94, 873.046875)
			or terrain.biome_id(222, 298) != 5):
		push_error("Snow probe failed at 222,298.")
		return false
	if (terrain.vertex(242, 451) != Vector3(708.984375, -3.1875, 1321.2890625)
			or terrain.biome_id(242, 451) != 7):
		push_error("Shallows probe failed at 242,451.")
		return false

	var replay := SharedReplay.decode(FileAccess.get_file_as_string("res://input_and_camera_replay.json"))
	var reference := FileAccess.open("res://reference.tsv", FileAccess.READ)
	if replay == null or reference == null:
		push_error("Cannot load replay or reference.")
		return false
	for tick in range(36001):
		var row := reference.get_line().split("\t")
		if row.size() != 10 or row[0] != str(tick):
			push_error("Missing, malformed or out-of-order reference at tick %d." % tick)
			return false
		if not _matches(tick, row, replay.sample(tick)):
			return false
	if reference.get_position() != reference.get_length():
		push_error("Trailing reference data after tick 36000.")
		return false
	return true


func _matches(tick: int, row: PackedStringArray, frame: Dictionary) -> bool:
	var action := "" if row[2] == "-" else row[2]
	if frame.get("mode") != row[1] or frame.get("action") != action:
		push_error("Mode or action mismatch at tick %d." % tick)
		return false
	var wish: Vector3 = frame.get("wish_velocity", Vector3.INF)
	var view: Vector3 = frame.get("view_direction", Vector3.INF)
	var yaw: float = frame.get("yaw_deg", NAN)
	var pitch: float = frame.get("pitch_deg", NAN)
	if not wish.is_finite() or absf(wish.y) > LIMIT or not view.is_finite():
		push_error("Invalid input vector at tick %d." % tick)
		return false
	var values: Array[float] = [wish.x, wish.z, yaw, pitch, view.x, view.y, view.z]
	for i in range(values.size()):
		var cell := row[i + 3]
		var expected := cell.to_float()
		if not cell.is_valid_float() or not is_finite(expected) or not is_finite(values[i]):
			push_error("Invalid %s at tick %d." % [FIELDS[i], tick])
			return false
		var error := values[i] - expected
		if FIELDS[i] == "yaw_deg":
			error = fposmod(error + 180.0, 360.0) - 180.0
		if absf(error) > LIMIT:
			push_error("Tick %d %s expected %s, got %.9f." % [tick, FIELDS[i], cell, values[i]])
			return false
	return true
