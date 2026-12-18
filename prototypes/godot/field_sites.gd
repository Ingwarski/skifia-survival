class_name FieldSites
extends Node3D

var patrols := Patrols.new()
var groups := {}
var origin := {}
var gate: CollisionShape3D
var door_open := false
var land: Landscape
var rain := MultiMeshInstance3D.new()


func build(surface: Landscape) -> void:
	land = surface
	var layout: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://fixture/sites.json"))
	add_child(patrols)
	patrols.build(land, layout.paths)
	patrols.step(0)
	for anchor in layout.anchors:
		var holder := StaticBody3D.new()
		add_child(holder)
		holder.name = anchor.group
		holder.position = Vector3(anchor.x, land.height_at(anchor.x, anchor.z), anchor.z)
		groups[anchor.group] = holder
		origin[anchor.group] = holder.position
	var by_paint := {}
	for part in layout.parts:
		var key: String = part.group + part.color
		if not by_paint.has(key):
			by_paint[key] = []
		by_paint[key].append(part)
		if part.solid:
			var hit := CollisionShape3D.new()
			var box := BoxShape3D.new()
			box.size = Vector3(part.w, part.h, part.d)
			hit.shape = box
			hit.position = Vector3(part.x, part.y, part.z)
			groups[part.group].add_child(hit)
			if part.group == "door":
				gate = hit
	for parts in by_paint.values():
		var draw := MultiMeshInstance3D.new()
		var mesh := BoxMesh.new()
		var paint := StandardMaterial3D.new()
		paint.albedo_color = Color(parts[0].color)
		paint.roughness = 0.68
		mesh.material = paint
		var batch := MultiMesh.new()
		batch.transform_format = MultiMesh.TRANSFORM_3D
		batch.mesh = mesh
		batch.instance_count = parts.size()
		for i in range(parts.size()):
			var part: Dictionary = parts[i]
			batch.set_instance_transform(i, Transform3D(Basis.from_scale(Vector3(part.w, part.h, part.d)),
					Vector3(part.x, part.y, part.z)))
		draw.multimesh = batch
		groups[parts[0].group].add_child(draw)
	var drops := MultiMesh.new()
	drops.transform_format = MultiMesh.TRANSFORM_3D
	var drop := BoxMesh.new()
	drop.size = Vector3(0.009, 0.24, 0.009)
	var tint := StandardMaterial3D.new()
	tint.albedo_color = Color(0.48, 0.60, 0.69)
	drop.material = tint
	drops.mesh = drop
	drops.instance_count = 480
	rain.multimesh = drops
	rain.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	rain.visible = false
	add_child(rain)


func update_state(state: Outing, at: Vector3, heading: float, coast: Coast) -> void:
	patrols.step(state.tick)
	if door_open != state.door_open:
		door_open = state.door_open
		gate.disabled = door_open
		groups.door.position = origin.door + Vector3.UP * (2.7 if door_open else 0.0)
	groups.lid.position = origin.lid + Vector3.UP * (0.7 if state.storage_open else 0.0)
	var car: Node3D = groups.car
	car.position = Vector3(state.car_east, land.height_at(state.car_east, state.car_south), state.car_south)
	car.rotation.y = -heading
	var seconds := float(state.tick % 36000) / 60.0
	var day := smoothstep(112.0, 137.0, seconds) * (1.0 - smoothstep(274.0, 300.0, seconds))
	var dusk := smoothstep(274.0, 300.0, seconds) * (1.0 - smoothstep(557.0, 600.0, seconds))
	var storm := smoothstep(478.0, 493.0, seconds) * (1.0 - smoothstep(554.0, 592.0, seconds))
	var light: DirectionalLight3D = coast.get_node("MorningSun")
	light.light_energy = 2.1 + 0.7 * day - 0.92 * dusk - 0.81 * storm
	light.light_color = Color(1.0, 0.855, 0.70).lerp(Color.WHITE, day).lerp(Color(0.56, 0.65, 0.76), storm)
	coast.environment.tonemap_exposure = 1.0 - 0.22 * dusk - 0.28 * storm
	if not coast.underwater:
		coast.environment.fog_light_color = Color(0.64, 0.73, 0.80).lerp(Color(0.28, 0.35, 0.42), storm)
		coast.environment.fog_density = 0.00051 + storm * 0.007
		coast.environment.fog_sky_affect = 0.025 + storm * 0.86
	rain.visible = storm > 0.05
	if rain.visible:
		rain.position = at
		var count := roundi(480.0 * storm)
		rain.multimesh.visible_instance_count = count
		for i in range(count):
			var p := Vector3(fposmod(i * 5.23 + seconds * 2.0, 14.0) - 7.0,
					fposmod(i * 1.13 - seconds * 13.0, 8.0) - 1.0, fposmod(i * 2.61, 14.0) - 7.0)
			rain.multimesh.set_instance_transform(i, Transform3D(Basis(Vector3(0, 0, 1), 0.15), p))
