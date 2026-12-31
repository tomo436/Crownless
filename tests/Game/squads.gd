# Checks alarm, squads and orders in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/squads.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/game_test.gd"

func save_path() -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--save="): return argument.trim_prefix("--save=")
	return ""

func number(text: String, key: String) -> int:
	return int(RegEx.create_from_string("\"%s\":\\s*(\\d+)" % key).search(text).get_string(1))

# Saves, puts a wolf next to the village and loads the save game again.
func add_wolf() -> void:
	await tap(KEY_F5)
	var text := FileAccess.get_file_as_string(save_path())
	var x := number(text, "StartX") + 12
	var y := number(text, "StartY") + 3
	var wolf := ('"Animals":[{"Id":1,"Kind":0,"Health":40,"WaitTicks":300,"X":%d,"Y":%d,"Path":[],"StepElapsed":0,"StepDuration":0,'
		+ '"TargetId":0,"AttackCooldown":0,"HomeX":%d,"HomeY":%d,"LeavesTick":100000,"IsLeaving":false}]') % [x, y, x, y]
	var changed := RegEx.create_from_string("\"Animals\":\\s*\\[\\s*\\]").sub(text, wolf)
	changed = RegEx.create_from_string("\"NextAnimalId\":\\s*1").sub(changed, '"NextAnimalId":2')
	check("The save game is prepared", changed != text)
	var file := FileAccess.open(save_path(), FileAccess.WRITE)
	file.store_string(changed)
	file.close()
	await tap(KEY_F9)

func visible_label(main: Node, text: String) -> bool:
	return main.find_children("*", "Label", true, false).any(func(l): return text in l.text and l.is_visible_in_tree())

func _initialize() -> void:
	var main := await start_game()
	var cam: Camera2D = root.get_camera_2d()
	var home := cam.position
	await tap(KEY_SPACE)
	await click(main, "Alarm")
	check("The alarm calls three residents", label_with(main, "Alarm! 3 residents") != null and button(main, "All-clear") != null)
	check("The first squad is selected", visible_label(main, "Squad 1") and button_with(main, "Squad 1 (3): Holding position") != null)
	await tap(KEY_ESCAPE)
	check("Esc clears the selection", button_with(main, "Retreat") == null)
	await click(main, "Squad 1 (3): Holding position")
	check("Clicking the list selects it again", button_with(main, "Retreat") != null)
	await tap(KEY_H)

	# Sending. Zoomed out so that destination and wolf do not lie behind a panel.
	await mouse(MOUSE_BUTTON_WHEEL_DOWN, Vector2(640, 360), 2)
	await create_timer(0.5).timeout
	var goal := home + Vector2(7, 4) * 16
	await right_click(root.get_canvas_transform() * goal)
	await tap(KEY_3)
	await create_timer(3.0).timeout
	await tap(KEY_SPACE)
	var guards := sprites(main, "characters/villagers").filter(func(s): return s.position.distance_to(goal) < 40)
	check("The squad goes to the right click", guards.size() == 3, guards.size())
	if guards.is_empty():
		await shot("squad_error")
		finish()
		return
	await tap(KEY_ESCAPE)
	await mouse(MOUSE_BUTTON_LEFT, root.get_canvas_transform() * (guards[0].position + Vector2(0, -8)))
	check("Clicking a member selects the squad", button_with(main, "Disband") != null)
	await shot("squad")

	# Attacking
	await add_wolf()
	check("Squads survive loading", button_with(main, "Squad 1 (3)") != null)
	await click(main, "Squad 1 (3): Holding position")
	await tap(KEY_H)
	var wolf: Sprite2D = sprites(main, "animals/wolves")[0]
	await right_click(root.get_canvas_transform() * (wolf.position + Vector2(0, -8)))
	check("A right click on the wolf attacks", button_with(main, "Squad 1 (3): Attacking") != null)
	await tap(KEY_1)
	await create_timer(2.2).timeout
	await shot("squad_fight")
	await tap(KEY_3)
	var waited := 0.0
	while button_with(main, "): Attacking") != null and waited < 20.0:
		await create_timer(0.25).timeout
		waited += 0.25
	check("Afterwards the squad holds its position", waited < 20.0 and button_with(main, "): Holding position") != null, waited)
	await tap(KEY_SPACE)

	# Retreat and all-clear
	await click(main, "Retreat")
	check("The retreat is shown", button_with(main, "Retreating to the fire") != null)
	await click(main, "Hold")
	check("Hold cancels the retreat", button_with(main, "): Holding position") != null)
	await tap(KEY_M)
	check("M gives the all-clear", button(main, "Alarm") != null and button_with(main, "Squad 1") == null and button_with(main, "Retreat") == null)
	await tap(KEY_M)
	await click(main, "Disband")
	check("Disbanding ends the squad", button(main, "Alarm") != null and button_with(main, "Squad 1") == null)

	# A long list stays on screen and can be scrolled
	await tap(KEY_M)
	var scroll: ScrollContainer = button_with(main, "Squad 1").find_parent("*ScrollContainer*")
	var zoom: Vector2 = root.get_camera_2d().zoom
	root.content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	root.size = Vector2i(1280, 120)
	await frames(5)
	var list := scroll.get_global_rect()
	check("The long list stays on screen", list.position.y >= 0.0 and list.end.y <= 120.0 and scroll.scroll_vertical == 0, list)
	await mouse(MOUSE_BUTTON_WHEEL_DOWN, list.get_center(), 20)
	await frames(5)
	check("The mouse wheel scrolls it without zooming", scroll.scroll_vertical > 0 and list.intersects(button_with(main, "Squad 1").get_global_rect()) and root.get_camera_2d().zoom == zoom, scroll.scroll_vertical)
	finish()
