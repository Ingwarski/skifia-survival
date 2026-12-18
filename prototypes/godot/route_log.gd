class_name RouteLog
extends RefCounted

## One attempt per process. No world data, camera correction or per-frame I/O.
var _file: FileAccess
var _epoch: int
var _start: int
var cap: int


func begin(rate: int) -> bool:
	if rate not in [30, 40, 45, 60] or _file != null:
		return false
	_epoch = roundi(Time.get_unix_time_from_system() * 1000.0)
	_file = FileAccess.open("user://island-%d-%d.csv" % [OS.get_process_id(), _epoch], FileAccess.WRITE)
	if _file == null:
		return false
	cap = rate
	_file.store_line("epoch_ms,elapsed_ms,tick,cap,vsync,east,south,height,yaw,pitch,swim,status")
	_start = Time.get_ticks_usec()
	return true


func sample(tick: int, player: Walker, status: String) -> void:
	var p := player.global_position
	var elapsed := (Time.get_ticks_usec() - _start) / 1000.0
	_file.store_line("%d,%.3f,%d,%d,%d,%.4f,%.4f,%.4f,%.3f,%.3f,%d,%s" % [
			_epoch, elapsed, tick, Engine.max_fps, DisplayServer.window_get_vsync_mode(),
			p.x, p.z, p.y, player.yaw_deg, player.pitch_deg, int(player.swimming), status])
	_file.flush()
	if status != "run":
		_file.close()
