# Checks founding a daughter village, resettling a ruin and settlers on the road in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/settlers.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/kingdom.gd"

const CENTER := Vector2(640, 360)

func residents(main: Node) -> int:
	return int(RegEx.create_from_string("Residents: (\\d+)").search(label_with(main, "Residents: ").text).get_string(1))

func jump_to(main: Node, tile: Vector2) -> void:
	await open_from_map(main, {"X": tile.x - 1, "Y": tile.y - 1})

func village_data() -> Dictionary:
	return JSON.parse_string(FileAccess.get_file_as_string(save_path())).Village

# The settlers skip most of the way.
func skip_way() -> bool:
	var steps: int = village_data().Settlers[0].Route.size() / 2
	return edit('("Step":)\\d+,"StepElapsed":\\d+,"Supplies"', '${1}%d,"StepElapsed":0,"Supplies"' % (steps - 8))

func _initialize() -> void:
	var main := await start_game()
	var home := root.get_camera_2d().position / TILE
	await tap(KEY_SPACE)
	await change_save("Supplies are prepared", '"Stock":\\[[^\\]]*\\]', '"Stock":[900,900,0,900,0,300,0,0,0,0,200,0,0]')
	var text := FileAccess.get_file_as_string(save_path())
	var person := RegEx.create_from_string('\\{"Id":2,"Name":.*?"LevyOf":0[^{}]*\\}').search(text).get_string()
	var people := person
	for i in 26: people += "," + person.replace('"Id":2,', '"Id":%d,' % (900 + i))
	var file := FileAccess.open(save_path(), FileAccess.WRITE)
	file.store_string(text.replace(person, people))
	file.close()
	var villages: Array = village_data().Neighbors
	villages.sort_custom(func(a, b): return Vector2(a.X, a.Y).distance_to(home) < Vector2(b.X, b.Y).distance_to(home))
	var ruin: Dictionary = villages[0]
	var other: Dictionary = villages[1]
	var is_ready := edit('"NextResidentId":\\d+', '"NextResidentId":950')
	is_ready = edit('"Tick":\\d+,"Map"', '"Tick":12310,"Map"') and is_ready
	is_ready = edit('("Id":%d,"Name":"[^"]*","Biome":.*?"HouseCount":\\d+,"Residents":)\\d+' % ruin.Id, '${1}0') and is_ready
	check("A full village and a ruin are prepared", is_ready)
	await tap(KEY_F9)
	var before := residents(main)
	check("Many people live here", before >= 29, before)

	# Look for a place
	await tap(KEY_K)
	check("The map offers founding a village", shown(main, "Found a village") and fits(panel_of(label_with(main, "Overview map"))))
	await shot("settlers_map")
	await press(button_with(main, "Found a village"))
	check("The map closes", not visible_label(main, "Overview map"))
	await mouse_move(CENTER)
	await frames(15)
	check("Home is too close", visible_label(main, "Too close to your village"))
	await mouse(MOUSE_BUTTON_LEFT, CENTER)
	check("A click there does nothing", not shown(main, "Send settlers"))
	await shot("settlers_too_close")
	var found := false
	for i in 48:
		var tile: Vector2 = home + Vector2.from_angle(i * TAU / 16) * (60 + 15 * (i / 16))
		if villages.any(func(v): return Vector2(v.X, v.Y).distance_to(tile) < 65): continue
		await jump_to(main, tile.round())
		await mouse_move(CENTER + Vector2(i % 2, 0))
		await frames(15)
		found = visible_label(main, "Click to found the village here")
		if found: break
	check("There is a suitable place", found)
	if not found:
		finish()
		return
	await shot("settlers_place")

	# Plan and send
	await mouse(MOUSE_BUTTON_LEFT, CENTER)
	check("A click opens the panel", shown(main, "Send settlers"))
	var panel := panel_of(button_with(main, "Send settlers"))
	check("It names people and supplies", visible_label(panel, "8 of %d people are going" % before) and visible_label(panel, "40 Wood") and fits(panel))
	await press(button_with(panel, "+"))
	await press(button_with(panel, "+"))
	check("More people can go", visible_label(panel, "10 of %d people are going" % before) and visible_label(panel, "50 Wood"))
	await shot("settlers_plan")
	await press(button_with(panel, "Send settlers"))
	check("They are missing at home", residents(main) == before - 10, residents(main))
	check("The settlers are selected", visible_label(main, "Your settlers") and visible_label(main, "They are going to found a new village"))
	check("The list names them", shown(main, "Your settlers, arrival in about"))
	await tap(KEY_ESCAPE)
	await pass_days(3.0)
	await press(button_with(main, "Your settlers, arrival"))
	await frames(5)
	check("The button jumps to them", fits(panel_of(button_with(main, "Show destination"))))
	await shot("settlers_road")
	await tap(KEY_ESCAPE)
	await mouse(MOUSE_BUTTON_LEFT, Vector2(640, 354))
	check("A click selects them", visible_label(main, "They are going to found a new village"))
	await tap(KEY_K)
	check("Only one group at a time", button_with(main, "Found a village").disabled)
	await tap(KEY_K)
	await tap(KEY_F5)
	check("They are almost there", skip_way())
	await tap(KEY_F9)
	await press(button_with(main, "Your settlers, arrival"))
	await press(button_with(main, "Show destination"))
	check("The village is founded", await wait_until(func(): return visible_label(main, "Your settlers have founded the village of"), 20.0))
	await tap(KEY_F5)
	var daughter: Dictionary = village_data().Neighbors[-1]
	await open_from_map(main, daughter)
	await create_timer(0.3).timeout
	check("It is your vassal", visible_label(main, daughter.Name) and shown(main, "Tribute") and visible_label(main, "Residents: 10"), daughter.Name)
	await shot("settlers_village")

	# The ruin
	await open_from_map(main, ruin)
	check("The ruin can be resettled", visible_label(main, "The village is abandoned.") and shown(main, "Resettle"))
	check("The list names your realm", shown(main, "vassals: 1"))
	await shot("settlers_ruin")
	await press(button_with(main, "Resettle"))
	check("The panel names the ruin", visible_label(main, "Resettle " + ruin.Name))
	await press(button_with(main, "Cancel"))
	check("Cancel closes it", not shown(main, "Send settlers"))
	await open_from_map(main, ruin)
	await press(button_with(main, "Resettle"))
	await press(button_with(main, "Send settlers"))
	check("They go to the ruin", visible_label(main, "They are going to settle in " + ruin.Name))
	await press(button_with(main, "Show destination"))
	check("The ruin is taken", visible_label(main, "Settlers are on their way here.") and not shown(main, "Resettle"))
	await tap(KEY_F5)
	check("They are almost there", skip_way())
	await tap(KEY_F9)
	check("People live there again", await wait_until(func(): return visible_label(main, "Your settlers live in %s again" % ruin.Name), 20.0))
	await tap(KEY_F9)

	# The same group, but from another village
	check("Foreign settlers are prepared", edit('"HomeId":0', '"HomeId":%d' % other.Id))
	await tap(KEY_F9)
	check("The list only names your own", not shown(main, "Your settlers"))
	check("They live there afterwards", await wait_until(func(): return visible_label(main, "Settlers from %s live in %s again" % [other.Name, ruin.Name]), 20.0))
	await open_from_map(main, ruin)
	check("The village is independent", shown(main, "Campaign"))
	finish()
