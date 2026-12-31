# Checks subjugation, tribute and the realm panel in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/realm.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/campaign.gd"

func change_all(what: String, pattern: String, replacement: String) -> void:
	await tap(KEY_F5)
	var text := FileAccess.get_file_as_string(save_path())
	var changed := RegEx.create_from_string(pattern).sub(text, replacement, true)
	check(what, changed != text)
	var file := FileAccess.open(save_path(), FileAccess.WRITE)
	file.store_string(changed)
	file.close()
	await tap(KEY_F9)

func number(main: Node, pattern: String) -> int:
	return int(RegEx.create_from_string(pattern).search(label_with(main, "Residents: ").text).get_string(1))

func shown(main: Node, text: String) -> bool:
	var found := button_with(main, text)
	return found != null and found.is_visible_in_tree()

func write(text: String) -> void:
	for letter in text:
		for down in [true, false]:
			var e := InputEventKey.new()
			e.keycode = letter.to_upper().unicode_at(0)
			e.unicode = letter.unicode_at(0)
			e.pressed = down
			Input.parse_input_event(e)
	await frames(3)

func banners(main: Node) -> Array:
	return main.find_children("*", "Sprite2D", true, false).filter(func(s): return s.visible and s.texture != null and s.texture.get_size() == Vector2(16, 16))

func halls(main: Node) -> Array:
	return main.find_children("*", "Sprite2D", true, false).filter(func(s): return s.is_visible_in_tree() and s.texture != null and s.texture.resource_path.ends_with("royal_halls.png"))

func _initialize() -> void:
	var main := await start_game()
	var home := root.get_camera_2d().position
	await tap(KEY_SPACE)
	check("There is no realm at the start", not shown(main, "Kingdom of ") and banners(main).is_empty() and halls(main).is_empty())
	await change_save("Supplies are prepared", '"Stock":\\[[^\\]]*\\]', '"Stock":[125,200,0,300,0,30,0,0,0,0,30,0,0]')
	var villages: Array = JSON.parse_string(FileAccess.get_file_as_string(save_path())).Village.Neighbors
	villages.sort_custom(func(a, b): return Vector2(a.X, a.Y).distance_to(home / TILE) < Vector2(b.X, b.Y).distance_to(home / TILE))
	var first: Dictionary = villages[0]
	var second: Dictionary = villages[1]

	# Consent
	await open_from_map(main, second)
	check("Nobody wants to become a vassal at the start", visible_label(main, "Consent to becoming a vassal: no prospect"))
	await change_all("The second village likes us", '("Name":"' + second.Name + '",[^{]*?"Relation":)[\\d.]+', '${1}100')
	await change_all("It is starving and small", '("Name":"' + second.Name + '",[^{]*?"Residents":)\\d+([^{]*?"HungryDays":)\\d+', '${1}10${2}5')
	await change_all("Our reputation is good", '"Reputation":[\\d.]+', '"Reputation":100')
	await open_from_map(main, second)
	check("The panel now names a chance", visible_label(main, "% chance") and shown(main, "Visit") and not shown(main, "Negotiate"))
	await change_all("The leader stands by the village fire", '("IsLeader":true,[^{}]*?"X":)\\d+(,"Y":)\\d+(,"Path":)\\[[^\\]]*\\](,"StepElapsed":)\\d+(,"StepDuration":)\\d+', '${1}%d${2}%d${3}[]${4}0${5}0' % [second.X + 2, second.Y + 2])
	await open_from_map(main, second)
	check("On site they can negotiate", shown(main, "Negotiate (") and not shown(main, "Visit"))
	await shot("realm_negotiation")
	var tries := 0
	await press(button_with(main, "Negotiate ("))
	while visible_label(main, second.Name + " wants to stay free") and not shown(main, "Kingdom of ") and tries < 6:
		check("After a refusal you have to wait", button_with(main, "Negotiate (").disabled and visible_label(main, "Refuses to talk about submission"))
		await tap(KEY_F9)
		await tap(KEY_1)
		await create_timer(0.15 + 0.1 * tries).timeout
		await tap(KEY_SPACE)
		await open_from_map(main, second)
		await press(button_with(main, "Negotiate ("))
		tries += 1
	check("The village agrees", visible_label(main, second.Name + " trusts you") and visible_label(main, "You have a realm!"))
	var panel := panel_of(button_with(main, "Release into freedom"))
	check("The realm panel opens", panel.visible and fits(panel) and visible_label(panel, "Vassals: 1") and visible_label(panel, "Loyalty: 60 of 100"))
	check("Banners fly in both villages", banners(main).size() == 2, banners(main).size())
	check("The leader now lives in a royal hall", halls(main).size() == 1)
	await shot("realm_panel")
	root.get_camera_2d().position = halls(main)[0].global_position
	await frames(3)
	await shot("realm_hall")
	root.get_camera_2d().position = Vector2(second.X + 1, second.Y + 1) * TILE
	await frames(3)
	await shot("realm_banner")

	# Name and colour
	var line: LineEdit = panel.find_children("*", "LineEdit", true, false)[0]
	await mouse(MOUSE_BUTTON_LEFT, line.get_global_rect().get_center())
	line.select_all()
	var camera := root.get_camera_2d().position
	await write("Wasdford")
	check("Nothing moves while typing", line.text == "Wasdford" and root.get_camera_2d().position == camera, line.text)
	await tap(KEY_ENTER)
	check("The realm has a new name", not line.has_focus() and line.text == "Wasdford")
	var colors := panel.find_children("*", "Button", true, false).filter(func(b): return b.tooltip_text == "Colour of your realm")
	var old: Texture2D = banners(main)[0].texture
	await press(colors[3])
	check("The banners have the new colour", colors[3].button_pressed and banners(main).all(func(b): return b.texture != old))

	# Tribute
	await press(button(panel, "Medium"))
	check("More gold costs loyalty", visible_label(panel, "about -23 per year") and button(panel, "Medium").button_pressed)
	var goods := panel.find_children("*", "Button", true, false).filter(func(b): return b.text == "High")
	await press(goods[1])
	check("Many goods even more", visible_label(panel, "about -34 per year") and button(panel, "Medium").button_pressed)
	check("The panel names the next payment", visible_label(panel, "Next payment in ") and visible_label(panel, " Gold"))
	await shot("realm_tribute")
	await tap(KEY_ESCAPE)
	check("Esc closes the panel", not panel.visible)
	await open_from_map(main, second)
	check("The village panel shows the vassal", visible_label(main, "Your vassal, loyalty 60") and shown(main, "Tribute") and not shown(main, "Campaign") and visible_label(main, "as of today"))
	check("It fits on the screen", fits(panel_of(button_with(main, "Tribute"))), panel_of(button_with(main, "Tribute")).get_global_rect())
	await shot("realm_village")
	await press(button_with(main, "Tribute"))
	check("From there it leads to the realm", panel.visible)
	await tap(KEY_ESCAPE)
	await tap(KEY_F5)
	await tap(KEY_F9)
	await press(button_with(main, "Realm of Wasdford, vassals: 1"))
	check("The save game keeps everything", line.text == "Wasdford" and colors[3].button_pressed and visible_label(panel, "about -34 per year"))
	await tap(KEY_ESCAPE)

	# Skip to day 10 of spring: the tribute arrives at the start of summer.
	await change_all("It is shortly before summer", '"Tick":\\d+,"Map"', '"Tick":2990,"Map"')
	var gold := number(main, "Gold (\\d+)")
	await tap(KEY_3)
	await create_timer(0.8).timeout
	await tap(KEY_SPACE)
	check("The tribute arrives", number(main, "Gold (\\d+)") > gold and visible_label(main, "Tribute from " + second.Name), [gold, number(main, "Gold (\\d+)")])
	await shot("realm_payday")

	# Victory and subjugation
	await change_all("The first village is small", '("Name":"' + first.Name + '",[^{]*?"Residents":)\\d+(,"ResidentsAtNewYear":\\d+,"Stock":)\\[[^\\]]*\\]', '${1}8${2}[80,20,0,120,40,0,0,2,0,0,60,20,4]')
	await tap(KEY_M)
	await open_from_map(main, first)
	await click(main, "Campaign")
	await click(main, "Set out")
	check("The campaign arrives", await wait_for(main, "Camping outside the village", 45.0))
	await change_all("The squads get swords", '"Weapon":0', '"Weapon":2')
	await press(button_with(main, "Camping outside the village"))
	await click(main, "Attack village")
	await click(main, "Yes, attack!")
	await tap(KEY_3)
	var waited := 0.0
	while not shown(main, "Subjugate") and waited < 20:
		await create_timer(0.1).timeout
		waited += 0.1
	check("Subjugating is an option after the victory", waited < 20)
	if waited >= 20:
		finish()
		return
	check("The victory panel fits on the screen", fits(panel_of(button(main, "Subjugate"))))
	await shot("realm_victory")
	var before := number(main, "Reputation: (\\d+)")
	await click(main, "Subjugate")
	check("Subjugating costs some reputation", number(main, "Reputation: (\\d+)") == before - 4, [before, number(main, "Reputation: (\\d+)")])
	check("The realm panel shows the new vassal", panel.visible and visible_label(panel, "Vassals: 2") and visible_label(panel, first.Name + ": ") and visible_label(panel, "Loyalty: 30 of 100"))
	check("All squads head home", button_with(main, "Attack village") == null)
	await press(button_with(panel, second.Name + ": loyalty"))
	check("A click switches the vassal", visible_label(panel, second.Name + ": "))
	await shot("realm_two")
	await tap(KEY_K)
	await shot("kingdom_map")
	check("The map explains the colour", visible_label(main, "Your realm"))
	await tap(KEY_K)

	# Releasing
	await click(main, "Release into freedom")
	check("Releasing asks first", shown(panel, "Yes, release!") and visible_label(panel, "Vassals: 2"))
	await click(main, "Yes, release!")
	check("The village is free", visible_label(panel, "Vassals: 1") and visible_label(main, second.Name + " is free again"))
	await click(main, "Go to village")
	check("Go to village jumps there", visible_label(main, "Your vassal") and root.get_camera_2d().position.distance_to(Vector2(first.X + 1, first.Y + 1) * TILE) < 20)

	# All villages at once
	await change_all("All villages are vassals", '"Vassalage":null', '"Vassalage":{"Loyalty":100,"Gold":3,"Goods":3}')
	await change_all("There is famine everywhere", '"HungryDays":\\d+', '"HungryDays":5')
	await press(button_with(main, "Realm of Wasdford"))
	check("The panel fits even then", visible_label(panel, "Vassals: %d" % villages.size()) and fits(panel), panel.get_global_rect())
	await shot("realm_all")
	finish()
