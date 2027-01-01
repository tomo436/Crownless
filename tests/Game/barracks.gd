# Checks barracks, training and soldiers in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/barracks.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/game_test.gd"

func save_path() -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--save="): return argument.trim_prefix("--save=")
	return ""

# Saves, replaces text in the save game and loads it again.
func change_save(what: String, pattern: String, replacement: String) -> void:
	await tap(KEY_F5)
	var text := FileAccess.get_file_as_string(save_path())
	var changed := RegEx.create_from_string(pattern).sub(text, replacement, true)
	check(what, changed != text)
	var file := FileAccess.open(save_path(), FileAccess.WRITE)
	file.store_string(changed)
	file.close()
	await tap(KEY_F9)

func press_toggle(main: Node, text: String) -> void:
	await mouse(MOUSE_BUTTON_LEFT, button_with(main, text).get_global_rect().get_center())

func visible_label(main: Node, text: String) -> bool:
	return main.find_children("*", "Label", true, false).any(func(l): return text in l.text and l.is_visible_in_tree())

func _initialize() -> void:
	var main := await start_game()
	var cam: Camera2D = root.get_camera_2d()
	var home := cam.position
	await tap(KEY_SPACE)
	# Zoomed out so that nothing important lies behind a panel.
	await mouse(MOUSE_BUTTON_WHEEL_DOWN, Vector2(640, 360), 2)
	await create_timer(0.5).timeout
	check("Without stone the barracks are locked", button(main, "Barracks\n20 wood, 15 stone").disabled)
	# Order: wood, coal, grain, bread, meat, stone, iron, tools, swords, bows, gold, salt, clothing
	await change_save("Supplies are prepared", '"Stock":\\[[^\\]]*\\]', '"Stock":[60,50,0,90,0,30,0,0,1,1,0,0,0]')

	# Building
	await choose(main, "Barracks\n20 wood, 15 stone")
	var site := home + Vector2(2, 6) * 16
	await mouse_move(root.get_canvas_transform() * site)
	await mouse(MOUSE_BUTTON_LEFT, root.get_canvas_transform() * site)
	check("The construction site stands and is paid for", stock(main, "Wood") == 40 and stock(main, "Stone") == 15 and sprites(main, "buildings/barracks").size() > 0)
	await change_save("The barracks are finished", '("Kind":13,[^}]*"WorkDone":)0', '${1}1400')
	await mouse(MOUSE_BUTTON_LEFT, root.get_canvas_transform() * site)
	check("The panel shows free places", visible_label(main, "Soldiers: 0 of 4"))
	if not visible_label(main, "Soldiers: 0 of 4"):
		await shot("barracks_error")
		finish()
		return

	# Training
	await click(main, "Swordsman")
	check("A recruit is training", visible_label(main, "Soldiers: 1 of 4") and visible_label(main, "still training (0"))
	check("Without a sword nothing happens", button(main, "Swordsman").disabled and visible_label(main, "There is no sword in storage."))
	await click(main, "Archer")
	check("Both weapons are taken", stock(main, "Swords") + stock(main, "Bows") == 0 and visible_label(main, "Soldiers: 2 of 4"))
	check("The panel shows the pay", button_with(main, "Pay: 2 gold per day").button_pressed)
	await press_toggle(main, "Pay: 2 gold per day")
	check("The pay can be turned off", button_with(main, "Pay: not being paid") != null)
	await press_toggle(main, "Pay: not being paid")
	await shot("barracks")
	await change_save("The training is almost over", '("Soldier":[12],"Training":)\\d+', '${1}850')
	await tap(KEY_3)
	var waited := 0.0
	await open_tab(main, "Troops")
	while button_with(main, "Soldiers 1 (2)") == null and waited < 20.0:
		await create_timer(0.25).timeout
		waited += 0.25
	await tap(KEY_SPACE)
	check("Both are in the soldiers' squad", waited < 20.0, waited)
	check("They look like soldiers", sprites(main, "characters/swordsmen").size() == 1 and sprites(main, "characters/archers").size() == 1)
	if button_with(main, "Soldiers 1 (2)") == null:
		await shot("barracks_error")
		finish()
		return

	# Squad and alarm
	await click(main, button_with(main, "Soldiers 1 (2)").text)
	check("The squad panel shows the weapons", visible_label(main, ", sword") and visible_label(main, ", bow") and button_with(main, "Retreat") != null)
	check("Soldiers cannot be disbanded here", button_with(main, "Disband") == null)
	await tap(KEY_3)
	await create_timer(1.5).timeout
	await tap(KEY_SPACE)
	await shot("soldiers")
	check("The alarm button stays free", button(main, "Alarm") != null)
	await tap(KEY_M)
	check("The alarm only calls the others", button(main, "All-clear") != null and button_with(main, "Squad 2 (1)") != null)
	await tap(KEY_M)
	await open_tab(main, "Troops")
	check("The all-clear leaves the soldiers standing", button(main, "Alarm") != null and button_with(main, "Soldiers 1 (2)") != null and button_with(main, "Squad 2") == null)

	# Discharging
	await tap(KEY_H)
	await mouse(MOUSE_BUTTON_LEFT, root.get_canvas_transform() * site)
	await click(main, "Discharge")
	check("Discharging returns the weapon", visible_label(main, "Soldiers: 1 of 4") and stock(main, "Swords") + stock(main, "Bows") == 1)
	await click(main, button_with(main, "Demolish").text)
	check("Demolishing discharges everyone", stock(main, "Swords") == 1 and stock(main, "Bows") == 1 and button_with(main, "Soldiers 1") == null)
	finish()
