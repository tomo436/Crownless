# Checks the goals of the game, their progress and a victory in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/goals.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/kingdom.gd"

func _initialize() -> void:
	var main := await start_game()
	check("The help names the key", visible_label(main, "G: goals"))
	await click(main, "Goals")
	var panel := panel_of(label_with(main, "Your goals"))
	check("All three goals are shown and time stands still", visible_label(panel, "Your own kingdom") and visible_label(panel, "The richest town") and visible_label(panel, "All realms united") and time_stands(main) and fits(panel))
	check("They show the progress", visible_label(panel, "Vassals: 0 of 3") and visible_label(panel, "New years so far: 0 of 3") and visible_label(panel, "Richest neighbour: ") and visible_label(panel, "Villages on your side: 0 of "))
	await shot("goals_open")
	await click(main, "Close")
	check("Closing lets time go on", not panel.is_visible_in_tree() and not time_stands(main))
	await tap(KEY_G)
	check("The key opens them", panel.is_visible_in_tree())
	await tap(KEY_ESCAPE)
	check("Escape closes them", not panel.is_visible_in_tree())
	await tap(KEY_SPACE)

	# Three vassals the next morning
	await change_save("Supplies are prepared", '"Stock":\\[[^\\]]*\\]', '"Stock":[125,200,0,300,0,30,0,0,0,0,30,0,0]')
	var is_ready := edit('"Realm":null', '"Realm":{"Name":"Crownhill","Color":0}')
	var villages: Array = JSON.parse_string(FileAccess.get_file_as_string(save_path())).Village.Neighbors
	for village in villages.slice(0, 3):
		is_ready = edit('("Name":"%s".*?"Vassalage":)null' % village.Name, '${1}{"Loyalty":70,"Gold":1,"Goods":0,"Troops":0,"KnownUnrest":0}') and is_ready
	is_ready = edit('"Tick":\\d+,"Map"', '"Tick":12590,"Map"') and is_ready
	is_ready = edit('"RichYears":0', '"RichYears":2') and is_ready
	check("Three vassals are prepared", is_ready)
	await tap(KEY_F9)
	await tap(KEY_G)
	check("The progress counts them", visible_label(panel, "Vassals: 3 of 3") and visible_label(panel, "New years so far: 2 of 3"))
	await tap(KEY_G)
	await tap(KEY_1)
	for i in 300:
		await process_frame
		if panel.is_visible_in_tree(): break
	check("The victory is celebrated", visible_label(panel, "Victory!") and visible_label(panel, "three villages follow you") and visible_label(panel, "Your own kingdom: reached in year 2") and visible_label(panel, "Most residents: "))
	check("Time stands still for it", time_stands(main) and fits(panel))
	await shot("goals_victory")
	await click(main, "Keep playing")
	check("The game goes on afterwards", not panel.is_visible_in_tree() and not time_stands(main))
	check("The list counts the goal", button_with(main, "Goals: 1 of 3 reached") != null)
	await tap(KEY_SPACE)
	await tap(KEY_F5)
	await tap(KEY_F9)
	check("The goal survives saving", button_with(main, "Goals: 1 of 3 reached") != null and not panel.is_visible_in_tree())
	await switch_language(main)
	await tap(KEY_G)
	panel = panel_of(label_with(main, "Deine Ziele"))
	check("It fits in German too", visible_label(panel, "Dein eigenes Königreich: erreicht in Jahr 2") and fits(panel))
	await shot("goals_german")
	finish()
