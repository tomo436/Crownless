# Checks refused tribute, troops as tribute, stationed squads and revolts in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/unrest.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/campaign.gd"

const MAX_TRIES := 60

func edit(pattern: String, replacement: String) -> bool:
	var text := FileAccess.get_file_as_string(save_path())
	var changed := RegEx.create_from_string(pattern).sub(text, replacement)
	var file := FileAccess.open(save_path(), FileAccess.WRITE)
	file.store_string(changed)
	file.close()
	return changed != text

func shown(main: Node, text: String) -> bool:
	var found := button_with(main, text)
	return found != null and found.is_visible_in_tree()

func pass_days(seconds: float) -> void:
	await tap(KEY_3)
	await create_timer(seconds).timeout
	await tap(KEY_SPACE)

func _initialize() -> void:
	var main := await start_game()
	var home := root.get_camera_2d().position
	await tap(KEY_SPACE)
	await change_save("Supplies are prepared", '"Stock":\\[[^\\]]*\\]', '"Stock":[125,200,0,300,0,30,0,0,0,0,30,0,0]')
	var villages: Array = JSON.parse_string(FileAccess.get_file_as_string(save_path())).Village.Neighbors
	villages.sort_custom(func(a, b): return Vector2(a.X, a.Y).distance_to(home / TILE) < Vector2(b.X, b.Y).distance_to(home / TILE))
	var vassal: Dictionary = villages[0]
	var vassal_part := '("Name":"%s".*?"Vassalage":)' % vassal.Name
	check("The nearest village is a vassal", edit(vassal_part + "null", '${1}{"Loyalty":20,"Gold":1,"Goods":1,"Troops":0,"KnownUnrest":0}') and edit('"Realm":null', '"Realm":{"Name":"Wasdford","Color":1}'))
	check("It is shortly before summer", edit('"Tick":\\d+,"Map"', '"Tick":2990,"Map"'))
	await tap(KEY_F9)

	# Refused tribute
	await open_tab(main, "Realm")
	await press(button_with(main, "Realm of Wasdford"))
	var panel := panel_of(button_with(main, "Station"))
	check("The realm panel warns", visible_label(panel, "Pays nothing while loyalty is below 25") and fits(panel))
	await shot("unrest_realm")
	await pass_days(0.8)
	check("The tribute is not paid", visible_label(main, vassal.Name + " refuses to pay tribute!") and not visible_label(main, "Tribute from "))

	# Troops as tribute
	await tap(KEY_F9)
	check("The loyalty is better", edit('"Loyalty":20', '"Loyalty":60'))
	await tap(KEY_F9)
	await open_tab(main, "Realm")
	await press(button_with(main, "Realm of Wasdford"))
	var high := panel.find_children("*", "Button", true, false).filter(func(b): return b.text == "High")
	await press(high[2])
	check("Troops cost loyalty", visible_label(panel, "about -13 per year"))
	check("The panel names the number of people", visible_label(panel, "people until winter"))
	await tap(KEY_F5)
	await tap(KEY_ESCAPE)
	var before := residents(main)
	await pass_days(1.2)
	await open_tab(main, "Troops")
	check("The village sends people", visible_label(main, vassal.Name + " sends you ") and shown(main, "Levy 1"))
	check("They do not count as residents", residents(main) == before, before)
	await press(button_with(main, "Levy 1"))
	check("The squad panel names their village", visible_label(main, "People from " + vassal.Name) and shown(main, "Send home"))
	await shot("unrest_levy")
	await press(button_with(main, "Send home"))
	check("They go home on request", visible_label(main, "home to " + vassal.Name) and not shown(main, "Levy"))

	# Stationing
	await tap(KEY_F9)
	check("The village has enough to eat", edit('("Name":"%s",[^{]*?"Residents":)\\d+(,"ResidentsAtNewYear":\\d+,"Stock":)\\[[^\\]]*\\]' % vassal.Name, '${1}20${2}[80,20,0,900,40,0,0,2,0,0,60,20,4]'))
	await tap(KEY_F9)
	await tap(KEY_M)
	await open_tab(main, "Realm")
	await press(button_with(main, "Realm of Wasdford"))
	await press(button_with(main, "Station"))
	check("The panel explains stationing", visible_label(main, "Squads for " + vassal.Name) and visible_label(main, "They stay there even in winter"))
	await shot("unrest_stationing")
	await click(main, "Set out")
	await open_tab(main, "Troops")
	check("The squads arrive", await wait_for(main, "Guarding " + vassal.Name, 45.0))
	await press(button_with(main, "Guarding " + vassal.Name))
	check("The squad panel shows that they are stationed", visible_label(main, "Stationed in " + vassal.Name) and shown(main, "Everyone go home") and not shown(main, "Attack village"))
	await shot("unrest_guard")
	await open_tab(main, "Realm")
	await press(button_with(main, "Realm of Wasdford"))
	check("The realm panel counts them", visible_label(panel, "Stationed: "))

	# Revolt: repeat the same morning with different random numbers until it happens.
	await tap(KEY_F5)
	check("The loyalty is at rock bottom", edit('"Loyalty":[\\d.]+', '"Loyalty":1') and edit('"KnownUnrest":\\d', '"KnownUnrest":2'))
	check("The day is about to begin", edit('"Tick":\\d+,"Map"', '"Tick":4498,"Map"'))
	await tap(KEY_F9)
	await open_tab(main, "Realm")
	await press(button_with(main, "Realm of Wasdford"))
	check("The panel names the danger", visible_label(panel, "Risk of a revolt: ") and fits(panel))
	await open_from_map(main, vassal)
	check("The village panel warns too", visible_label(main, "Revolt looming: ") and visible_label(main, "pays nothing"))
	await shot("unrest_danger")
	var tries := 0
	while not visible_label(main, "Revolt in " + vassal.Name) and tries < MAX_TRIES:
		tries += 1
		edit('"Random":\\d+', '"Random":%d' % (tries * 7919 + 13))
		await tap(KEY_F9)
		await tap(KEY_1)
		await create_timer(0.25).timeout
		await tap(KEY_SPACE)
	check("The village rises up", tries < MAX_TRIES, tries)
	if tries >= MAX_TRIES:
		finish()
		return
	await tap(KEY_ESCAPE)
	await open_tab(main, "Troops")
	check("The squads defend themselves", shown(main, "Fighting the revolt"))
	await press(button_with(main, "Fighting the revolt"))
	await pass_days(0.6)
	await shot("unrest_revolt")
	await tap(KEY_3)
	var waited := 0.0
	while not visible_label(main, "has been put down") and not visible_label(main, "is free again") and waited < 25:
		await create_timer(0.1).timeout
		waited += 0.1
	await tap(KEY_SPACE)
	check("The revolt ends", waited < 25)
	check("There is nothing to decide", not shown(main, "Plunder"))
	await shot("unrest_end")
	finish()
