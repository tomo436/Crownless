# Checks the ruler of a foreign kingdom and what happens after the ruler's death in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/ruler.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/kingdom.gd"

func _initialize() -> void:
	var main := await start_game()
	var home := root.get_camera_2d().position
	await tap(KEY_SPACE)
	await change_save("Supplies are prepared", '"Stock":\\[[^\\]]*\\]', '"Stock":[125,200,0,300,0,30,0,0,0,0,30,0,0]')
	var villages: Array = JSON.parse_string(FileAccess.get_file_as_string(save_path())).Village.Neighbors
	villages.sort_custom(func(a, b): return Vector2(a.X, a.Y).distance_to(home / TILE) < Vector2(b.X, b.Y).distance_to(home / TILE))
	var capital: Dictionary = villages[0]
	var loyal: Dictionary = villages[1]
	var unhappy: Dictionary = villages[2]
	var village := '("Id":%d,"Name":"[^"]*","Biome":.*?"Fealty":)null'
	var bond := '${1}{"LordId":%d,"Bond":{"Loyalty":%d,"Gold":2,"Goods":0,"Troops":0,"KnownUnrest":0}}'
	var is_ready := edit(village % loyal.Id, bond % [capital.Id, 70])
	is_ready = edit(village % unhappy.Id, bond % [capital.Id, 20]) and is_ready
	is_ready = edit('"Kingdoms":\\[\\]', '"Kingdoms":[{"CapitalId":%d,"Color":0,"Tribute":2,"NextConquestTick":999999,"PeaceUntilTick":999999,"IsAngry":false,"Payments":0,"Delays":0,"March":null,"NextWarTick":999999,"Ruler":{"Name":"Odo","IsFemale":false,"BornTick":-720000}}]' % capital.Id) and is_ready
	check("A kingdom with an old ruler is prepared", is_ready)
	if not is_ready:
		finish()
		return
	await tap(KEY_F9)
	await open_from_map(main, capital)
	var panel := panel_of(button_with(main, "Campaign"))
	check("The capital names its ruler", visible_label(panel, "Ruled by King Odo, aged 60, greedy") and fits(panel))
	check("Both villages belong to the kingdom", visible_label(panel, loyal.Name) and visible_label(panel, unhappy.Name))
	await shot("ruler_capital")

	# So old that death comes with the next morning.
	check("The ruler grows very old", edit('"BornTick":-720000', '"BornTick":-60000000') and edit('"Tick":\\d+,"Map"', '"Tick":290,"Map"'))
	await tap(KEY_F9)
	await open_from_map(main, capital)
	await pass_days(1.3)
	check("The death is announced", visible_label(main, "King Odo of %s has died" % capital.Name))
	check("The unhappy village leaves", visible_label(main, unhappy.Name + " does not follow the heir"))
	check("Someone else rules now", visible_label(panel, "Ruled by ") and not visible_label(panel, "Odo") and visible_label(panel, "Rules over: " + loyal.Name))
	await shot("ruler_heir")
	await tap(KEY_ESCAPE)
	await tap(KEY_F5)
	var heir: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(save_path())).Village.Kingdoms[0].Ruler
	await tap(KEY_F9)
	await open_from_map(main, capital)
	check("The heir is still there after loading", visible_label(panel, ("Queen " if heir.IsFemale else "King ") + heir.Name))
	await open_from_map(main, unhappy)
	check("The village is free", visible_label(main, "Consent to becoming a vassal") and not visible_label(main, "Vassal of "))
	await press(button_with(main, "DE"))
	await open_from_map(main, capital)
	check("The ruler is also shown in German", visible_label(main, "Es herrscht "))
	await shot("ruler_german")
	finish()
