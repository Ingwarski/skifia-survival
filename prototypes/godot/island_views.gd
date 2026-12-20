class_name IslandViews
extends RefCounted

## Native inspection only. No camera cuts or readbacks during the timed runs.
## Keep in sync with IslandViews.cs. Metres east/south, yaw, pitch, day, dusk.
const VIEWS := [
	["beach", 786, 1280, 244.59, -6, 0, 0],
	["surf", 782, 1294, 217, -18, 0, 1],
	["forest", 570, 1130, 335, 3, 1, 0],
	["boulder", 920, 927, 66, -8, 0, 0],
	["meadow", 746, 1215, 320, -5, 0, 0],
	["ridge", 650, 874, 107, -12, 1, 0],
]


static func record(game) -> bool:
	var window: Window = game.get_window()
	var eye: Camera3D = game.walker.camera
	var epoch := roundi(Time.get_unix_time_from_system() * 1000.0)
	var directory := "user://views-%d-%d" % [OS.get_process_id(), epoch]
	if DirAccess.make_dir_absolute(ProjectSettings.globalize_path(directory)) != OK:
		return false
	# Let the window settle on the target display and noise textures finish.
	for i in range(60):
		await RenderingServer.frame_post_draw
	var pixels := window.size
	if pixels.x < 720 or pixels.y < 450 or pixels.x > 4096 or pixels.y > 2560:
		return false
	for pose in VIEWS:
		var height: float = game.land.height_at(pose[1], pose[2]) + 1.62
		eye.global_position = Vector3(pose[1], height, pose[2])
		eye.global_rotation_degrees = Vector3(pose[4], -pose[3], 0.0)
		game.coast.weather(pose[5], pose[6], 0.0)
		for i in range(12):
			game.grove.update_focus(eye.global_position, 5.0)
			game.cover.update_focus(eye.global_position, 5.0)
			game.coast.update_view(eye.global_position, 5.0)
			await RenderingServer.frame_post_draw
		if not window.has_focus() or window.size != pixels:
			return false
		var frame := window.get_texture().get_image()
		if frame == null or frame.get_size() != pixels:
			return false
		var bytes := frame.save_jpg_to_buffer(0.96)
		if bytes.is_empty() or bytes.size() > 8 * 1024 * 1024:
			return false
		var file := FileAccess.open(directory.path_join(pose[0] + ".jpg"), FileAccess.WRITE)
		if not file:
			return false
		file.store_buffer(bytes)
		file.flush()
		var written := file.get_error() == OK and file.get_length() == bytes.size()
		file.close()
		if not written:
			return false
	print("SKIFIA_VIEWS_COMPLETE ", directory, " pixels=", pixels, " count=", VIEWS.size())
	return true
