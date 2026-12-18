class_name Outing
extends RefCounted

## Disposable seed 1701 state. The same clock drives local and distant work.
## The caller owns physics, patrol rendering and the loaded scene.
const MINUTE := 3600
const LIFETIME := 30 * MINUTE
var tick := 0
var actions_done := 0
var player_scrap := 0
var scrap_capacity := 9
var storage_scrap := 9
var storage_open := false
var door_open := false
var vehicle_occupied := false
var car_east := 960.0
var car_south := 1264.0
var cargo := 0
var condition_pct := 100
var energy := 360
var blanks := 180
var fittings := 0
var output_capacity := 90

# Interaction fixture. One support socket and one balcony slot.
var timber := 2
var support := false
var balcony := false
var chest_scrap := 0
var learned_recipe := false
var worn := 0
var torch_in_hand := false
var bag_scrap := 0
var bag_gear := 0
var bag_floating := false
var bag_until := 0
var torch_sunk := false
var torch_until := 0


func advance() -> void:
	tick += 1
	if tick % MINUTE == 0 and energy >= 4 and blanks >= 2 and fittings < output_capacity:
		energy -= 4
		blanks -= 2
		fittings += 1
	if tick == bag_until:
		bag_until = 0
		bag_gear = 0
		bag_scrap = 0
		bag_floating = false
	if tick == torch_until:
		torch_until = 0
		torch_sunk = false


func transfer(request: int) -> int:
	if not storage_open or request <= 0:
		return 0
	var count := maxi(0, mini(request, mini(storage_scrap, scrap_capacity - player_scrap)))
	storage_scrap -= count
	player_scrap += count
	return count


func interact(action: String, east: float, south: float) -> bool:
	if action.is_empty():
		return true
	var p := Vector2(east, south)
	if not p.is_finite() or (vehicle_occupied and action != "park_exit"):
		return false
	match action:
		"open_storage", "take_scrap", "close_storage":
			if p.distance_squared_to(Vector2(985, 1104)) > 4.0:
				return false
			if action == "take_scrap":
				if transfer(1) != 1:
					return false
			else:
				if storage_open == (action == "open_storage"):
					return false
				storage_open = not storage_open
		"board", "park_exit":
			if storage_open or vehicle_occupied == (action == "board"):
				return false
			if p.distance_squared_to(Vector2(car_east, car_south)) > 4.0:
				return false
			vehicle_occupied = not vehicle_occupied
		"open_in", "open_out", "close_in", "close_out":
			if p.distance_squared_to(Vector2(861, 1236)) > 4.0:
				return false
			if door_open == action.begins_with("open"):
				return false
			door_open = not door_open
		_:
			return false
	actions_done += 1
	return true


func add_support() -> bool:
	if support or timber < 1:
		return false
	timber -= 1
	support = true
	return true


func build_balcony() -> bool:
	if not support or balcony or timber < 1:
		return false
	timber -= 1
	balcony = true
	return true


## The harbour fixture has one bag and one loose torch slot.
## Do not overwrite unclaimed drops if a second death needs the same slot.
func drop_gear(water: bool) -> bool:
	if bag_until > 0 or (torch_in_hand and torch_until > 0):
		return false
	if torch_in_hand:
		torch_in_hand = false
		torch_sunk = water
		torch_until = tick + LIFETIME
	if worn + player_scrap > 0:
		bag_gear = worn
		bag_scrap = player_scrap
		worn = 0
		player_scrap = 0
		bag_floating = water
		bag_until = tick + LIFETIME
	return true


func collect_bag() -> bool:
	if not bag_until or player_scrap + bag_scrap > scrap_capacity:
		return false
	player_scrap += bag_scrap
	worn += bag_gear
	bag_scrap = 0
	bag_gear = 0
	bag_until = 0
	bag_floating = false
	return true


# Preserve primitive types and reject an incomplete or damaged snapshot
# before replacing either copy. Only the probe supplies a temporary path.
func _pack() -> PackedByteArray:
	var fields := {}
	for field in get_property_list():
		if int(field.usage) & PROPERTY_USAGE_SCRIPT_VARIABLE:
			fields[field.name] = get(field.name)
	var payload := var_to_bytes(fields)
	var hash_ctx := HashingContext.new()
	hash_ctx.start(HashingContext.HASH_SHA256)
	hash_ctx.update(payload)
	return hash_ctx.finish() + payload


static func _unpack(bytes: PackedByteArray) -> Outing:
	if bytes.size() <= 32:
		return null
	var payload := bytes.slice(32)
	var hash_ctx := HashingContext.new()
	hash_ctx.start(HashingContext.HASH_SHA256)
	hash_ctx.update(payload)
	if hash_ctx.finish() != bytes.slice(0, 32):
		return null
	var fields: Variant = bytes_to_var(payload)
	if not fields is Dictionary:
		return null
	var restored := Outing.new()
	for field in restored.get_property_list():
		if int(field.usage) & PROPERTY_USAGE_SCRIPT_VARIABLE:
			if typeof(fields.get(field.name)) != field.type:
				return null
			restored.set(field.name, fields[field.name])
	return restored


static func _write(path: String, bytes: PackedByteArray) -> bool:
	var file := FileAccess.open(path, FileAccess.WRITE)
	if not file:
		return false
	file.store_buffer(bytes)
	file.close()
	return FileAccess.get_file_as_bytes(path) == bytes


static func _recover(path: String) -> Outing:
	for copy in [path, path + ".bak"]:
		if FileAccess.file_exists(copy):
			var recovered := _unpack(FileAccess.get_file_as_bytes(copy))
			if recovered != null:
				return recovered
	return null


func _save(path: String) -> bool:
	if FileAccess.file_exists(path):
		var previous := FileAccess.get_file_as_bytes(path)
		if _unpack(previous) != null and not _write(path + ".bak", previous):
			return false
	return _write(path, _pack())


func wipe(confirmed: bool) -> Outing:
	if not confirmed:
		return self
	var fresh := Outing.new()
	fresh.learned_recipe = learned_recipe
	return fresh


static func verify() -> bool:
	var path := "user://outing-%d-%d.tmp" % [OS.get_process_id(), Time.get_ticks_usec()]
	if FileAccess.file_exists(path) or FileAccess.file_exists(path + ".bak"):
		return false
	var ok := _exercise(path)
	for copy in [path, path + ".bak"]:
		if FileAccess.file_exists(copy) and DirAccess.remove_absolute(ProjectSettings.globalize_path(copy)) != OK:
			ok = false
	return ok


static func _exercise(path: String) -> bool:
	var s := Outing.new()
	s.storage_scrap = 5
	s.scrap_capacity = 2
	if s.interact("open_storage", 786, 1280) or not s.interact("open_storage", 985, 1104):
		return false
	if s.transfer(5) != 2 or s.transfer(1) != 0 or not s.interact("close_storage", 985, 1104):
		return false
	if s.build_balcony() or s.timber != 2:
		return false
	if not s.add_support() or s.add_support():
		return false
	if not s.build_balcony() or s.build_balcony() or s.timber != 0:
		return false
	s.chest_scrap = 4
	s.learned_recipe = true
	s.condition_pct = 79
	s.cargo = 7
	if not s.interact("board", 960, 1264) or not s.interact("park_exit", 960, 1264):
		return false
	s.worn = 1
	s.torch_in_hand = true
	if not s.drop_gear(true) or not s.torch_sunk or not s.bag_floating or s.torch_in_hand:
		return false
	if s.player_scrap != 0 or s.worn != 0 or s.bag_gear != 1 or s.bag_scrap != 2:
		return false
	for i in range(12 * MINUTE):
		s.advance()
	if not s.collect_bag() or s.collect_bag() or not s._save(path):
		return false
	var r := _recover(path)
	if r == null or r.tick != s.tick or r.wipe(false) != r or not r.learned_recipe:
		return false
	if r.torch_until - r.tick != 18 * MINUTE or not r.torch_sunk or r.bag_until or r.worn != 1:
		return false
	if r.storage_scrap != 3 or r.player_scrap != 2 or r.timber != 0 or not r.support or not r.balcony or r.chest_scrap != 4:
		return false
	if r.cargo != 7 or r.condition_pct != 79 or r.vehicle_occupied or r.car_east != 960 or r.car_south != 1264:
		return false
	for i in range(5 * MINUTE):
		r.advance()
	if not r.drop_gear(false) or r.torch_until - r.tick != 13 * MINUTE:
		return false
	for i in range(13 * MINUTE):
		r.advance()
	if r.torch_until or r.bag_until - r.tick != 17 * MINUTE or r.bag_floating:
		return false
	if not r._save(path) or not _write(path, PackedByteArray([1, 2])):
		return false
	r = _recover(path)
	if r == null or r.tick != s.tick or r.wipe(true).tick != 0 or not r.wipe(true).learned_recipe:
		return false
	return _workshop(false) and _workshop(true)


static func _workshop(unload: bool) -> bool:
	var factory := Outing.new()
	factory.energy = 12
	factory.blanks = 10
	factory.output_capacity = 2
	for i in range(5 * MINUTE):
		if unload and i == MINUTE:
			# Retire the local state and keep only a serialized distant copy.
			var snapshot := factory._pack()
			factory = _unpack(snapshot)
			if factory == null:
				return false
		factory.advance()
	if factory.energy != 4 or factory.blanks != 6 or factory.fittings != 2:
		return false
	factory.fittings -= 1
	for i in range(MINUTE):
		factory.advance()
	return factory.energy == 0 and factory.blanks == 4 and factory.fittings == 2
