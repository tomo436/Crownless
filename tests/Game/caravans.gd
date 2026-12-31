# Checks the trading post, the caravan panel and a whole journey in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/caravans.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/game_test.gd"

func save_path() -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--save="): return argument.trim_prefix("--save=")
	return ""

# Saves, replaces the first match in the save game and loads it again.
func change_save(what: String, pattern: String, replacement: String) -> void:
	await tap(KEY_F5)
	var text := FileAccess.get_file_as_string(save_path())
	var changed := RegEx.create_from_string(pattern).sub(text, replacement)
	check(what, changed != text)
	var file := FileAccess.open(save_path(), FileAccess.WRITE)
	file.store_string(changed)
	file.close()
	await tap(KEY_F9)

func press(b: Button) -> void:
	await mouse(MOUSE_BUTTON_LEFT, b.get_global_rect().get_center())

func visible_label(main: Node, text: String) -> bool:
	return main.find_children("*", "Label", true, false).any(func(l): return text in l.text and l.is_visible_in_tree())

# Amount of a good from the supply display.
func amount(main: Node, ware: String) -> int:
	return int(RegEx.create_from_string(ware + " (\\d+)").search(label_with(main, "Residents: ").text).get_string(1))

# All buttons of the caravan panel with this text. For every good, taking along comes first and buying second.
func steps(panel: Control, text: String) -> Array:
	return panel.find_children("*", "Button", true, false).filter(func(b): return b.text == text)

func wait_for(main: Node, state: String, seconds: float) -> bool:
	await tap(KEY_3)
	var waited := 0.0
	while button_with(main, state) == null and waited < seconds:
		await create_timer(0.1).timeout
		waited += 0.1
	await tap(KEY_SPACE)
	return waited < seconds

func _initialize() -> void:
	var main := await start_game()
	var cam: Camera2D = root.get_camera_2d()
	var home := cam.position
	await tap(KEY_SPACE)
	await mouse(MOUSE_BUTTON_WHEEL_DOWN, Vector2(640, 360), 2)
	await create_timer(0.5).timeout
	var help: Control = label_with(main, "Space: pause")
	var last: Control = button_with(main, "Trading Post")
	check("The build menu does not reach into the help", last.get_global_rect().end.y < help.get_global_rect().position.y, [last.get_global_rect(), help.get_global_rect()])
	# Order: wood, coal, grain, bread, meat, stone, iron, tools, swords, bows, gold, salt, clothing
	await change_save("Supplies are prepared", '"Stock":\\[[^\\]]*\\]', '"Stock":[125,50,0,90,0,30,0,0,0,0,30,0,0]')
	await click(main, "Trading Post\n25 wood")
	var site := home + Vector2(2, 6) * 16
	await mouse_move(root.get_canvas_transform() * site)
	await mouse(MOUSE_BUTTON_LEFT, root.get_canvas_transform() * site)
	check("The construction site is paid for", amount(main, "Wood") == 100, amount(main, "Wood"))
	await change_save("The trading post is finished", '("Kind":14,[^}]*"WorkDone":)0', '${1}1000')
	await mouse(MOUSE_BUTTON_LEFT, root.get_canvas_transform() * site)
	check("The panel knows no caravan yet", visible_label(main, "No caravan on the road."))
	await shot("trading_post")

	# Equipping
	await click(main, "Equip caravan")
	var panel: Control = button_with(main, "Send out").get_parent().get_parent().get_parent()
	check("Prices are still unknown", visible_label(main, "Prices unknown: none of us"))
	var plus := steps(panel, "+")
	check("Thirteen goods and gold", plus.size() == 27, plus.size())
	for i in 3: await press(plus[0])
	check("A carrier takes at most 30", plus[0].disabled and visible_label(main, "Cargo 30 of 30"))
	await press(steps(panel, "2")[0])
	await press(plus[0])
	check("Two carriers carry more", visible_label(main, "Cargo 40 of 60"))
	await press(steps(panel, "-")[0])
	await press(plus[0])
	await press(plus[4 * 2 + 1 + 14])
	await press(plus[26])
	check("The order is possible", not button_with(main, "Send out").disabled)
	check("The panel fits on the screen", root.get_visible_rect().encloses(panel.get_global_rect()), panel.get_global_rect())
	await shot("caravan_panel")
	var first_target: String = main.find_children("*", "Label", true, false).filter(func(l): return l.custom_minimum_size.x == 150.0)[0].text
	await press(steps(panel, ">")[0])
	check("The destination can be changed", not visible_label(panel, first_target))
	await press(steps(panel, "<")[0])
	await press(button_with(main, "Send out"))
	check("The cargo comes from storage", amount(main, "Wood") == 60 and amount(main, "Gold") == 20, [amount(main, "Wood"), amount(main, "Gold")])
	check("The panel closes", not panel.visible)
	check("The caravan is listed on the right", button_with(main, "Caravan " + first_target + ": loading the donkeys") != null)

	# Cancel and send out again
	await mouse(MOUSE_BUTTON_LEFT, root.get_canvas_transform() * site)
	await click(main, "Cancel caravan")
	check("Cancelling returns everything", amount(main, "Wood") == 100 and amount(main, "Gold") == 30 and amount(main, "Bread") == 90)
	await click(main, "Equip caravan")
	check("The last order is still there", visible_label(main, "Cargo 40 of 60"))
	await press(button_with(main, "Send out"))
	check("It sets out", await wait_for(main, "on the way there", 20.0))
	await tap(KEY_3)
	await create_timer(3.0).timeout
	await tap(KEY_SPACE)
	await press(button_with(main, "on the way there"))
	check("A click jumps to it", cam.position.distance_to(home) > 100 and visible_label(main, "On the road with a caravan"), cam.position.distance_to(home))
	await mouse(MOUSE_BUTTON_WHEEL_UP, Vector2(640, 360), 3)
	await create_timer(0.5).timeout
	await shot("caravan_on_the_road")
	await tap(KEY_K)
	await shot("caravan_map")
	await tap(KEY_K)
	await tap(KEY_F5)
	await tap(KEY_F9)
	check("It survives loading", button_with(main, "on the way there") != null)

	check("It arrives", await wait_for(main, "resting", 40.0))
	check("A message names the trade", visible_label(main, "Caravan in " + first_target + ":"))
	await press(button_with(main, "resting"))
	await shot("caravan_village")
	await tap(KEY_ESCAPE)
	# The village lies under the screen, a click beside the people opens it.
	await mouse(MOUSE_BUTTON_LEFT, Vector2(640, 440))
	check("The prices are known afterwards", visible_label(main, "as of today") and visible_label(main, "Relationship with you: "))
	var village: Control = label_with(main, "Sells: ").get_parent().get_parent().get_parent()
	for l in main.find_children("*", "Label", true, false):
		if "Relationship with you" in l.text: village = l.get_parent().get_parent().get_parent()
	check("The village panel fits on the screen", root.get_visible_rect().encloses(village.get_global_rect()), village.get_global_rect())
	check("Without a free trading post no second one sets out", button_with(main, "Caravan").disabled)
	await shot("caravan_relationship")
	await change_save("There is famine in the village", '("Name":"' + first_target + '".*?"HungryDays":)\\d+', "${1}5")
	await change_save("The village has been raided", '("Name":"' + first_target + '".*?"LastRaidTick":)(null|\\d+)', "${1}1")
	await press(button_with(main, "resting"))
	await tap(KEY_ESCAPE)
	await mouse(MOUSE_BUTTON_LEFT, Vector2(640, 440))
	check("The village panel names the raid", visible_label(main, "Bandits raided it"))
	check("It also fits with a famine warning", visible_label(main, "There is famine here") and root.get_visible_rect().encloses(village.get_global_rect()), village.get_global_rect())
	await shot("caravan_famine")
	await tap(KEY_ESCAPE)
	await tap(KEY_3)
	var waited := 0.0
	while button_with(main, "Caravan ") != null and waited < 40.0:
		await create_timer(0.1).timeout
		waited += 0.1
	await tap(KEY_SPACE)
	check("It comes back", waited < 40.0, waited)
	check("A message names the goods", visible_label(main, "is back and brings"))
	await tap(KEY_H)
	await mouse(MOUSE_BUTTON_LEFT, root.get_canvas_transform() * site)
	if button(main, "Equip caravan").is_visible_in_tree():
		await click(main, "Equip caravan")
		check("There is an estimate now", visible_label(main, "Sells about"))
		await shot("caravan_estimate")
	else: check("The trading post is free again", false)
	finish()
