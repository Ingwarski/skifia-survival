class_name FieldDisplay
extends CanvasLayer

signal resume
signal leave
signal adjust(value: float)

const AMBER := Color("#ffb079")
const PAPER := Color("#fff9e8")
const SURFACES := [
	["Море", "Пляж", "Луки", "Сосновий ліс", "Скелі", "Сніг", "Сухий степ", "Мілководдя"],
	["Open sea", "Beach", "Meadow", "Pine forest", "Rock", "Snow", "Scrub", "Shallows"]
]
var lang := 0
var diagnostics := false
var overlay := Control.new()
var panel := ColorRect.new()
var compass := Label.new()
var region := Label.new()
var hints := Label.new()
var stats := Label.new()
var headline := Label.new()
var buttons := HBoxContainer.new()
var back := Button.new()
var language := Button.new()
var exit := Button.new()
var controls := Label.new()
var mouse := Label.new()
var scale_bar := HSlider.new()
var toggle_sprint := CheckButton.new()
var toggle_crouch := CheckButton.new()
var detail := CheckButton.new()
var _finished := false


func _text(uk: String, en: String) -> String:
	return uk if lang == 0 else en


func _label(parent: Node, label: Label, size: int, color: Color = PAPER) -> void:
	parent.add_child(label)
	label.add_theme_font_size_override("font_size", size)
	label.add_theme_color_override("font_color", color)
	label.add_theme_color_override("font_shadow_color", Color(0.015, 0.04, 0.045, 0.9))
	label.add_theme_constant_override("shadow_outline_size", 1)
	label.add_theme_constant_override("shadow_offset_x", 0)
	label.add_theme_constant_override("shadow_offset_y", 1)
	label.add_theme_color_override("font_outline_color", Color(0.008, 0.024, 0.019, 0.85))
	label.add_theme_constant_override("outline_size", 4)


func _button(button: Button, action: Callable, primary := false) -> void:
	buttons.add_child(button)
	button.custom_minimum_size = Vector2(142, 46)
	button.add_theme_font_size_override("font_size", 17)
	for state in ["normal", "hover", "pressed", "focus"]:
		var style := StyleBoxFlat.new()
		style.bg_color = Color("#e89a69") if primary else Color("#294344")
		if state != "normal":
			style.bg_color = style.bg_color.lightened(0.22)
		style.set_corner_radius_all(3)
		button.add_theme_stylebox_override(state, style)
		button.add_theme_color_override("font_" + state + "_color", Color("#102122") if primary else PAPER)
	button.add_theme_color_override("font_color", Color("#102122") if primary else PAPER)
	button.pressed.connect(action)


func build() -> void:
	add_child(overlay)
	overlay.mouse_behavior_recursive = Control.MOUSE_BEHAVIOR_DISABLED
	overlay.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_label(overlay, compass, 17)
	compass.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	compass.set_anchors_and_offsets_preset(Control.PRESET_CENTER_TOP)
	compass.grow_horizontal = Control.GROW_DIRECTION_BOTH
	compass.position.y = 26
	var reticle := ColorRect.new()
	overlay.add_child(reticle)
	reticle.set_anchors_and_offsets_preset(Control.PRESET_CENTER)
	reticle.size = Vector2(4, 4)
	reticle.position -= Vector2(2, 2)
	reticle.color = Color(1, 0.98, 0.9, 0.78)
	_label(overlay, region, 19)
	region.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_LEFT)
	region.position += Vector2(36, -80)
	_label(overlay, hints, 15)
	hints.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_LEFT)
	hints.position += Vector2(36, -50)
	_label(overlay, stats, 15)
	stats.position = Vector2(34, 30)

	add_child(panel)
	panel.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	panel.color = Color(0.022, 0.06, 0.069, 0.74)
	var center := CenterContainer.new()
	panel.add_child(center)
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var stack := VBoxContainer.new()
	center.add_child(stack)
	stack.add_theme_constant_override("separation", 18)
	var title := HBoxContainer.new()
	stack.add_child(title)
	title.add_theme_constant_override("separation", 16)
	var mark := TextureRect.new()
	mark.texture = preload("res://trident.svg")
	mark.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	mark.custom_minimum_size = Vector2(66, 66)
	title.add_child(mark)
	var nameplate := Label.new()
	_label(title, nameplate, 43)
	nameplate.text = "Скіфія"
	_label(stack, headline, 21, AMBER)
	_label(stack, controls, 17)
	_label(stack, mouse, 15, AMBER)
	stack.add_child(scale_bar)
	scale_bar.min_value = 0.25
	scale_bar.max_value = 2
	scale_bar.step = 0.05
	scale_bar.value = 1
	scale_bar.value_changed.connect(func(v: float): adjust.emit(v))
	var options := VBoxContainer.new()
	stack.add_child(options)
	options.add_theme_constant_override("separation", 6)
	for option in [toggle_sprint, toggle_crouch, detail]:
		options.add_child(option)
		option.add_theme_font_size_override("font_size", 17)
		option.add_theme_color_override("font_color", PAPER)
	stack.add_child(buttons)
	buttons.add_theme_constant_override("separation", 12)
	_button(back, func(): resume.emit(), true)
	_button(language, switch_language)
	_button(exit, func(): leave.emit())
	menu(false, false)


func toggle_display() -> void:
	overlay.visible = not overlay.visible


func switch_language() -> void:
	lang = 1 - lang
	menu(panel.visible, _finished)


func menu(open: bool, finished: bool) -> void:
	panel.visible = open
	if not open:
		get_viewport().gui_release_focus()
	_finished = finished
	back.visible = not finished
	back.text = _text("Продовжити", "Resume")
	language.text = _text("English", "Українська")
	exit.text = _text("Вийти", "Quit")
	mouse.text = _text("Чутливість миші", "Mouse sensitivity")
	toggle_sprint.text = _text("Біг без утримання Shift", "Toggle sprint with Shift")
	toggle_crouch.text = _text("Присідання без утримання Ctrl або C", "Toggle crouch with Ctrl or C")
	detail.text = _text("Вища чіткість  ·  до 1920 × 1200", "Sharper image  ·  up to 1920 × 1200")
	headline.text = _text("Пауза   /   Острів 1701", "Paused   /   Island 1701")
	if finished:
		headline.text = _text("Минуло 15 хвилин. Дайте Mac охолонути.", "15 minutes complete. Let the Mac cool.")
	controls.text = _text("WASD   Рух         Shift   Біг         Миша   Огляд\nCtrl або C   Присісти         Пробіл   Стрибнути\nУ воді     Ctrl   Пірнути         Пробіл   Спливти\nF1   Показники         F2   Мова         H   Інтерфейс",
			"WASD   Move         Shift   Sprint         Mouse   Look\nCtrl or C   Crouch         Space   Jump\nIn water     Ctrl   Dive         Space   Surface\nF1   Statistics         F2   Language         H   Interface")


func update_readout(player: Walker, biome: int, tick: int, cells: int, guided: bool, at_start: bool) -> void:
	var yaw := player.yaw_deg
	var directions := ["N", "NE", "E", "SE", "S", "SW", "W", "NW"]
	if lang == 0:
		directions = ["Пн", "ПнСх", "Сх", "ПдСх", "Пд", "ПдЗх", "Зх", "ПнЗх"]
	compass.text = "—   %s    %03d°   —" % [directions[roundi(yaw / 45.0) % 8], roundi(yaw) % 360]
	var p := player.global_position
	var state: String = SURFACES[lang][biome]
	if player.swimming:
		state = _text("Під водою", "Underwater") if player.camera.global_position.y < 0 else _text("Плавання", "Swimming")
	elif player.crouching:
		state += _text("   /   У присіді", "   /   Crouched")
	region.text = "%s   /   %.1f %s" % [state, p.y, _text("м", "m")]
	hints.text = _text("WASD   Рух     Миша   Огляд     Shift   Біг     Ctrl / C   Присісти     Пробіл   Стрибок     Esc   Меню     F2   English",
			"WASD   Move     Mouse   Look     Shift   Sprint     Ctrl / C   Crouch     Space   Jump     Esc   Menu     F2   Українська")
	if player.swimming:
		hints.text = _text("Ctrl   Пірнути     Пробіл   Спливти", "Ctrl   Dive     Space   Surface")
	if at_start:
		hints.text += _text("     T   Маршрут", "     T   Guided route")
	if guided:
		hints.text = _text("Маршрут   /   Миша   Огляд     T   Керувати рухом", "Guided route   /   Mouse   Look     T   Take control")
	var recapture := not panel.visible and Input.mouse_mode != Input.MOUSE_MODE_CAPTURED
	if recapture:
		hints.text = _text("Клацніть лівою кнопкою миші, щоб озирнутися", "Left click to look around")
	hints.visible = recapture or tick < 720 or player.swimming or guided or at_start
	stats.visible = diagnostics
	if diagnostics:
		stats.text = "%02d:%02d    %d FPS\nX %.1f   Z %.1f\n%s %d" % [tick / 3600, (tick / 60) % 60,
			Engine.get_frames_per_second(), p.x, p.z, _text("Ділянок", "Cells"), cells]
