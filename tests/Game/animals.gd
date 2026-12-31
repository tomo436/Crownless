# Checks wolves, bears and combat in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/animals.gd -- --seed=5 --save=C:/Temp/test.json
# World 5 has open land east of the village for camp and animals.
extends "res://tests/Game/game_test.gd"

func save_path() -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--save="): return argument.trim_prefix("--save=")
	return ""

func number(text: String, key: String) -> int:
	return int(RegEx.create_from_string("\"%s\":\\s*(\\d+)" % key).search(text).get_string(1))

func animal(id: int, kind: int, health: int, x: int, y: int) -> String:
	return ('{"Id":%d,"Kind":%d,"Health":%d,"WaitTicks":100,"X":%d,"Y":%d,"Path":[],"StepElapsed":0,"StepDuration":0,'
		+ '"TargetId":0,"AttackCooldown":0,"HomeX":%d,"HomeY":%d,"LeavesTick":100000,"IsLeaving":false}') % [id, kind, health, x, y, x, y]

# Saves, puts a wolf and a bear into the save game and loads it again.
func add_animals() -> void:
	await tap(KEY_F5)
	var text := FileAccess.get_file_as_string(save_path())
	var x := number(text, "StartX")
	var y := number(text, "StartY")
	var animals := RegEx.create_from_string("\"Animals\":\\s*\\[\\s*\\]")
	var changed := animals.sub(text, '"Animals":[%s,%s]' % [animal(1, 0, 40, x + 13, y), animal(2, 1, 130, x + 24, y + 4)])
	changed = RegEx.create_from_string("\"NextAnimalId\":\\s*1").sub(changed, '"NextAnimalId":3')
	check("The save game is prepared", changed != text)
	var file := FileAccess.open(save_path(), FileAccess.WRITE)
	file.store_string(changed)
	file.close()
	await tap(KEY_F9)

func _initialize() -> void:
	var main := await start_game()
	var cam: Camera2D = root.get_camera_2d()
	await tap(KEY_SPACE)
	check("There are no animals at the start", sprites(main, "animals/").is_empty() and button_with(main, "Wolves") == null)
	await add_animals()
	check("Wolf and bear are visible", sprites(main, "animals/wolves").size() == 1 and sprites(main, "animals/bears").size() == 1)
	check("The list warns about both", button_with(main, "Wolves near the village: 1") != null and button_with(main, "Bear in the forest") != null)

	await click(main, "Bear in the forest")
	check("Clicking the list shows the bear", label_with(main, "Health: 130 of 130") != null)
	var bear: Sprite2D = sprites(main, "animals/bears")[0]
	check("The camera jumps to it", cam.position.distance_to(bear.position) < 20)
	await tap(KEY_ESCAPE)
	check("Esc closes the panel", not label_with(main, "Health: ").is_visible_in_tree())
	var wolf: Sprite2D = sprites(main, "animals/wolves")[0]
	await click(main, "Wolves near the village: 1")
	await tap(KEY_ESCAPE)
	await mouse(MOUSE_BUTTON_LEFT, root.get_canvas_transform() * (wolf.position + Vector2(0, -8)))
	check("Clicking the wolf shows it", label_with(main, "Health: 40 of 40") != null)

	await right_click(root.get_canvas_transform() * (wolf.position + Vector2(0, -8)))
	check("A right click orders an attack", button_with(main, "Let leader attack").disabled)
	await tap(KEY_1)
	var waited := 0.0
	while is_instance_valid(wolf) and label_with(main, "Health: 40 of 40") != null and waited < 25.0:
		await create_timer(0.1).timeout
		waited += 0.1
	check("The leader hits the wolf", waited < 25.0, waited)
	await create_timer(0.3).timeout
	await tap(KEY_H)
	await shot("combat")
	await tap(KEY_3)
	waited = 0.0
	while not sprites(main, "animals/wolves").is_empty() and waited < 30.0:
		await create_timer(0.25).timeout
		waited += 0.25
	check("The wolf is defeated or has fled", waited < 30.0 and button_with(main, "Wolves") == null, waited)
	check("The leader is alive", label_with(main, "Your village is lost") == null or not label_with(main, "Your village is lost").is_visible_in_tree())
	finish()
