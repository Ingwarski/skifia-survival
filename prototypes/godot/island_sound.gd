class_name IslandSound
extends Node

## Original procedural first-person sound cues for the disposable island.
## Synthesize once. Playback and resampling use the engine audio mixer.
const RATE := 16000
const CROSSFADE := 512
enum Surface { SOFT, ROCK, SNOW, WATER }

var _rng := RandomNumberGenerator.new()
var _surf: AudioStreamPlayer
var _wind: AudioStreamPlayer
var _feet: Array[AudioStreamPlayer] = []
var _sounds: Array[AudioStreamWAV] = []
var _next_foot := 0
var _time := 0.0
var _distance := 0.0
var _previous := Vector3.ZERO
var _tracking := false
var _was_swimming := false
var _paused := false
# The server and software renderer have no audio device draining the mix.
# Generate the same samples there without queuing playback on a dummy driver.
var _audible := DisplayServer.get_name() != "headless" and AudioServer.get_driver_name() != "Dummy"


func build() -> void:
	if not _sounds.is_empty():
		return
	_rng.seed = 1701
	_surf = AudioStreamPlayer.new()
	_wind = AudioStreamPlayer.new()
	_feet = [AudioStreamPlayer.new(), AudioStreamPlayer.new()]
	_surf.stream = _air(48000, true)
	_wind.stream = _air(60000, false)
	for voice in [_surf, _wind]:
		voice.volume_db = -80.0
		voice.autoplay = _audible
		add_child(voice)
	for foot in _feet:
		add_child(foot)
	for surface in [Surface.SOFT, Surface.ROCK, Surface.SNOW, Surface.WATER]:
		_sounds.append(_impact(surface))
	pause_sound(_paused)


func pause_sound(paused: bool) -> void:
	_paused = paused
	if _sounds.is_empty():
		return
	_surf.stream_paused = paused
	_wind.stream_paused = paused
	for foot in _feet:
		foot.stream_paused = paused


func listen(player: Walker, biome: int, delta: float) -> void:
	if _paused or delta <= 0.0 or _sounds.is_empty():
		return
	_time += delta
	var position_m := player.global_position
	var swimming := player.swimming
	var y := position_m.y
	var submerged := smoothstep(-0.07, 0.23, -player.camera.global_position.y)
	var shore := 1.0 - smoothstep(0.0, 10.0, y)
	var swell := sin(_time * 0.95) * 3.5 + sin(_time * 1.41) * 1.6
	var gust := sin(_time * 0.45) * 2.8 + sin(_time * 1.16)
	var exposure := smoothstep(10.0, 95.0, y)
	var blend := 1.0 - exp(-delta * 5.0)
	_surf.volume_db = lerpf(_surf.volume_db, -62.0 + shore * 41.0 + swell - submerged * 12.0, blend)
	_wind.volume_db = lerpf(_wind.volume_db, -28.0 + exposure * 8.0 + gust - submerged * 28.0, blend)

	var movement := position_m - _previous
	_previous = position_m
	var entered := swimming and not _was_swimming
	_was_swimming = swimming
	# Spawn or reinitialization is never a stride.
	if not _tracking or movement.length_squared() > 4.0:
		_tracking = true
		_distance = 0.0
		return
	if not swimming and not player.is_on_floor():
		_distance = 0.0
		return
	var travel := movement.length() if swimming else Vector2(movement.x, movement.z).length()
	var speed := travel / delta
	var pace := smoothstep(2.0, 5.8, speed)
	var stride := 1.35 if swimming else lerpf(0.88, 1.65, pace)
	var soft_step := player.crouching and not swimming
	if soft_step:
		stride = 0.70
	if speed <= 0.12 and not entered:
		return
	_distance += travel
	if not entered and _distance < stride:
		return
	_distance = 0.0 if entered else fmod(_distance, stride)
	var surface := Surface.SOFT
	if swimming or y < -0.04:
		surface = Surface.WATER
	elif biome == 4:
		surface = Surface.ROCK
	elif biome == 5:
		surface = Surface.SNOW
	var foot := _feet[_next_foot]
	_next_foot = 1 - _next_foot
	foot.stream = _sounds[surface]
	foot.volume_db = -12.0 + pace * 3.0 - submerged * 11.0 + _rng.randf_range(-1.0, 1.0)
	if soft_step:
		foot.volume_db -= 6.0
	foot.pitch_scale = _rng.randf_range(0.94, 1.07) * (1.0 - 0.4 * submerged)
	if _audible:
		foot.play()


func _wave(bytes: PackedByteArray, loop: bool) -> AudioStreamWAV:
	var wave := AudioStreamWAV.new()
	wave.format = AudioStreamWAV.FORMAT_16_BITS
	wave.mix_rate = RATE
	wave.stereo = false
	wave.data = bytes
	if loop:
		wave.loop_mode = AudioStreamWAV.LOOP_FORWARD
		wave.loop_end = bytes.size() >> 1
	return wave


func _air(frames: int, surf: bool) -> AudioStreamWAV:
	var bytes := PackedByteArray()
	bytes.resize(frames * 2)
	var low := 0.0
	var middle := 0.0
	var high := 0.0
	for i in range(frames + CROSSFADE):
		var noise := _rng.randf_range(-1.0, 1.0)
		low += (noise - low) * 0.025
		middle += (noise - middle) * 0.12
		high += (noise - high) * 0.52
		var sample := (middle - low) * 1.45 + (high - middle) * 0.13
		if surf:
			sample = (middle - low) * 1.15 + (high - middle) * 0.48 + (noise - high) * 0.10
		var index := (i % frames) * 2
		# Blend the filter tail into the start so the seam remains continuous.
		if i >= frames:
			var start := bytes.decode_s16(index) / 32767.0
			sample = lerpf(sample, start, float(i - frames) / CROSSFADE)
		bytes.encode_s16(index, roundi(32767.0 * clampf(sample, -1.0, 1.0)))
	return _wave(bytes, true)


func _impact(surface: Surface) -> AudioStreamWAV:
	var frames := 7200 if surface == Surface.WATER else 4096
	var bytes := PackedByteArray()
	bytes.resize(2 * frames)
	var soft := 0.0
	var rumble := 0.0
	for i in range(frames):
		var t := float(i) / RATE
		var noise := _rng.randf_range(-1.0, 1.0)
		soft += (noise - soft) * 0.5
		rumble += (noise - rumble) * 0.075
		var grain := soft - rumble
		# Boot heel, then a quieter roll across the sole.
		var heel := exp(-t * 38.0)
		var sole := exp(-absf(t - 0.074) * 29.0)
		var sample := (0.46 * sin(TAU * (105.0 - 170.0 * t) * t) + rumble) * heel
		match surface:
			Surface.ROCK:
				sample += grain * (heel + 0.54 * sole) + 0.2 * sin(TAU * 915.0 * t) * exp(-t * 126.0)
			Surface.SNOW:
				sample += (noise - soft) * (0.4 * heel + 0.66 * sole)
			Surface.WATER:
				var wash := exp(-absf(t - 0.034) * 13.0)
				var bubble := sin(TAU * t * (360.0 + t * 1760.0))
				sample = (rumble * 1.4 + grain * 0.78) * wash + 0.14 * bubble * sole
			_:
				sample += (0.58 * grain + 0.7 * rumble) * (heel + 0.65 * sole)
		sample *= minf(1.0, float(i) / 48.0) * minf(1.0, float(frames - i) / 180.0)
		bytes.encode_s16(2 * i, roundi(clampf(sample, -1.0, 1.0) * 32767.0))
	return _wave(bytes, false)
