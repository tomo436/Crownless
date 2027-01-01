# Checks escorts, the danger display and an ambush on a caravan in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/ambush.gd -- --seed=42 --save=C:/Temp/test.json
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

func steps(panel: Control, text: String) -> Array:
	return panel.find_children("*", "Button", true, false).filter(func(b): return b.text == text)

func wait_until(condition: Callable, seconds: float) -> bool:
	await tap(KEY_3)
	var waited := 0.0
	while not condition.call() and waited < seconds:
		await create_timer(0.05).timeout
		waited += 0.05
	await tap(KEY_SPACE)
	return waited < seconds

func _initialize() -> void:
	var main := await start_game()
	var cam: Camera2D = root.get_camera_2d()
	var home := cam.position
	await tap(KEY_SPACE)
	await mouse(MOUSE_BUTTON_WHEEL_DOWN, Vector2(640, 360), 2)
	await create_timer(0.5).timeout
	await change_save("The second year begins", '"Tick":\\d+', '"Tick":12001')
	# Order: wood, coal, grain, bread, meat, stone, iron, tools, swords, bows, gold, salt, clothing
	await change_save("Supplies are prepared", '"Stock":\\[[^\\]]*\\]', '"Stock":[125,50,0,190,0,30,0,0,0,0,60,0,0]')
	await choose(main, "Trading Post\n25 wood")
	var site := home + Vector2(2, 6) * 16
	await mouse_move(root.get_canvas_transform() * site)
	await mouse(MOUSE_BUTTON_LEFT, root.get_canvas_transform() * site)
	await change_save("The trading post is finished", '("Kind":14,[^}]*"WorkDone":)0', '${1}1000')

	# A militia squad comes along, one of its members returns to work and becomes a carrier.
	await click(main, "Alarm")
	await tap(KEY_ESCAPE)
	await change_save("One of them is free again", '"SquadId":1\\b', '"SquadId":0')
	await mouse(MOUSE_BUTTON_LEFT, root.get_canvas_transform() * site)
	await click(main, "Equip caravan")
	var panel: Control = button_with(main, "Send out").get_parent().get_parent().get_parent()
	check("At first no squad comes along", visible_label(panel, "none"))
	check("Without cargo there is no danger", visible_label(panel, "Danger: none"))
	var plus := steps(panel, "+")
	for i in 3: await press(plus[0])
	for i in 4: await press(plus[24])
	check("With cargo it becomes dangerous", visible_label(panel, "%, about"))
	await shot("ambush_without_escort")
	var percent := func() -> int: return int(RegEx.create_from_string("\\((\\d+)%").search(label_with(main, "Danger: ").text).get_string(1))
	var meals := func() -> int: return int(RegEx.create_from_string("Provisions: (\\d+)").search(label_with(main, "Provisions: ").text).get_string(1))
	var alone: int = percent.call()
	var food: int = meals.call()
	await press(steps(panel, ">")[1])
	check("The squad can be chosen", visible_label(panel, "Squad 1 (2)"))
	check("It lowers the danger", percent.call() < alone, [alone, percent.call()])
	check("It needs provisions", meals.call() > food, [food, meals.call()])
	check("The order is possible", not button_with(main, "Send out").disabled)
	check("The panel fits on the screen", root.get_visible_rect().encloses(panel.get_global_rect()), panel.get_global_rect())
	await shot("ambush_escort")
	await press(button_with(main, "Send out"))
	await open_tab(main, "Troops")
	check("The squad is taken", button_with(main, "Escorting a caravan") != null)
	await press(button_with(main, "Escorting a caravan"))
	check("It takes no orders", button(main, "Hold").disabled and button(main, "Retreat").disabled and button(main, "Disband").disabled)
	check("The alarm leaves it alone", button_with(main, "All-clear") == null)
	await shot("ambush_squad")
	await tap(KEY_ESCAPE)
	await mouse(MOUSE_BUTTON_LEFT, root.get_canvas_transform() * site)
	check("The trading post names the escorts", visible_label(main, "Escort: "))
	await tap(KEY_ESCAPE)

	await open_tab(main, "Realm")
	check("It sets out", await wait_until(func(): return button_with(main, "on the way there") != null, 40.0))
	await change_save("An ambush lies on the route", '"AmbushStep":\\d+', '"AmbushStep":60')
	check("Bandits attack it", await wait_until(func(): return button_with(main, "under attack!") != null, 40.0))
	check("A message warns", visible_label(main, "Ambush!"))
	await press(button_with(main, "under attack!"))
	await mouse(MOUSE_BUTTON_WHEEL_UP, Vector2(640, 360), 2)
	await create_timer(0.5).timeout
	check("Bandits are visible", sprites(main, "bandit").size() >= 2, sprites(main, "bandit").size())
	await shot("ambush_start")
	await tap(KEY_1)
	await create_timer(4.0).timeout
	await tap(KEY_SPACE)
	await shot("ambush_fight")
	await tap(KEY_K)
	await shot("ambush_map")
	await tap(KEY_K)
	await tap(KEY_F5)
	await tap(KEY_F9)
	check("The ambush ends", await wait_until(func(): return button_with(main, "under attack!") == null, 40.0))
	check("A message names the outcome", visible_label(main, "driven off") or visible_label(main, "stole"))
	await shot("ambush_end")
	check("Everyone comes home", await wait_until(func(): return button_with(main, "Caravan ") == null, 60.0))
	await open_tab(main, "Troops")
	check("The squad is free again", button_with(main, "Escorting a caravan") == null)
	finish()
