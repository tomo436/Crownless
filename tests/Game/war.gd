# Checks a war between two foreign kingdoms and its marching army in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/war.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/kingdom.gd"

# The people of an army, recognisable by their tint in the colour of the kingdom.
func marchers(main: Node) -> Array:
	return main.find_children("*", "Sprite2D", true, false).filter(func(s): return s.visible and s.modulate != Color.WHITE and s.texture != null and "characters" in s.texture.resource_path)

func _initialize() -> void:
	var main := await start_game()
	var home := root.get_camera_2d().position
	await tap(KEY_SPACE)
	await change_save("Supplies are prepared", '"Stock":\\[[^\\]]*\\]', '"Stock":[125,200,0,300,0,30,0,0,0,0,30,0,0]')
	var villages: Array = JSON.parse_string(FileAccess.get_file_as_string(save_path())).Village.Neighbors
	villages.sort_custom(func(a, b): return Vector2(a.X, a.Y).distance_to(home / TILE) < Vector2(b.X, b.Y).distance_to(home / TILE))
	var capital: Dictionary = villages[0]
	var vassal: Dictionary = villages[1]
	var other: Dictionary = villages[2]
	var target: Dictionary = villages[3]
	var bond := '{"LordId":%d,"Bond":{"Loyalty":50,"Gold":1,"Goods":0,"Troops":0,"KnownUnrest":0}}'
	var kingdom := '{"CapitalId":%d,"Color":%d,"Tribute":1,"NextConquestTick":0,"PeaceUntilTick":0,"IsAngry":false,"Payments":0,"Delays":0,"March":null,"NextWarTick":0,"Ruler":{"Name":"Uta","IsFemale":true,"BornTick":-360000}}'
	var side := '{"KingdomId":%d,"Weariness":0,"NextMarchTick":%d}'
	var is_ready := edit('("Id":%d,"Name":"[^"]*","Biome":.*?"Fealty":)null' % vassal.Id, "${1}" + bond % capital.Id)
	is_ready = edit('("Id":%d,"Name":"[^"]*","Biome":.*?"Fealty":)null' % target.Id, "${1}" + bond % other.Id) and is_ready
	is_ready = edit('("Id":%d,"Name":"[^"]*","Biome":.*?"HouseCount":)\\d+,"Residents":\\d+' % capital.Id, '${1}10,"Residents":50') and is_ready
	is_ready = edit('("Id":%d,"Name":"[^"]*","Biome":.*?"HouseCount":)\\d+,"Residents":\\d+' % other.Id, '${1}8,"Residents":40') and is_ready
	is_ready = edit('("Id":%d,"Name":"[^"]*","Biome":.*?"HouseCount":)\\d+,"Residents":\\d+' % target.Id, '${1}8,"Residents":9') and is_ready
	is_ready = edit('"Kingdoms":\\[\\]', '"Kingdoms":[%s,%s]' % [kingdom % [capital.Id, 0], kingdom % [other.Id, 1]]) and is_ready
	is_ready = edit('"Wars":\\[\\]', '"Wars":[{"Attacker":%s,"Defender":%s,"StartTick":0}]' % [side % [capital.Id, 0], side % [other.Id, 999999]]) and is_ready
	check("Two kingdoms at war are prepared", is_ready)
	if not is_ready:
		finish()
		return
	await tap(KEY_F9)
	await open_tab(main, "Realm")
	var war := "War: %s against %s" % [capital.Name, other.Name]
	check("The list names the war", shown(main, war))
	check("No army is on the road yet", marchers(main).is_empty())
	await press(button_with(main, war))
	check("Without an army the button opens the map", visible_label(main, "Overview map") and visible_label(main, "Kingdom of %s, at war" % capital.Name))
	check("The map fits on the screen", fits(panel_of(label_with(main, "Overview map"))))
	await shot("war_map")
	await tap(KEY_K)
	await open_from_map(main, capital)
	check("The capital names the enemy", visible_label(main, "At war with " + other.Name) and fits(panel_of(button_with(main, "Campaign"))))
	await shot("war_capital")
	await tap(KEY_ESCAPE)

	# The army gathers for two days.
	check("The army sets out", await wait_until(func(): return marchers(main).size() >= 6, 25.0), marchers(main).size())
	await press(button_with(main, war))
	var panel := panel_of(button_with(main, "Show destination"))
	check("The button jumps to the army", visible_label(panel, "Army from " + capital.Name) and visible_label(panel, "Marching against " + target.Name) and fits(panel), label_with(panel, "Size: ").text)
	var front: Vector2 = root.get_camera_2d().position
	await pass_days(1.5)
	var figures := marchers(main)
	var moved := figures.filter(func(s): return s.global_position.distance_to(front) > 3 * TILE).size()
	check("Everyone walks along", moved >= figures.size() / 2 and figures.size() >= 6, "%d of %d" % [moved, figures.size()])
	await tap(KEY_ESCAPE)
	check("The panel closes", not panel.is_visible_in_tree())
	await press(button_with(main, war))
	await mouse(MOUSE_BUTTON_LEFT, Vector2(640, 354))
	check("A click selects the army", panel.is_visible_in_tree())
	await shot("war_march")
	await tap(KEY_K)
	await shot("war_map_army")
	await tap(KEY_K)
	await tap(KEY_F5)
	await tap(KEY_F9)
	check("The army is still there after loading", marchers(main).size() == figures.size(), marchers(main).size())

	# The battle is only calculated. The army skips most of the way.
	var route: Array = JSON.parse_string(FileAccess.get_file_as_string(save_path())).Village.Kingdoms[0].March.Route
	check("The army is almost there", edit('"Step":\\d+,"StepElapsed":\\d+', '"Step":%d,"StepElapsed":0' % (route.size() / 2 - 12)))
	await tap(KEY_F9)
	check("The battle is decided", await wait_until(func(): return visible_label(main, "%s has taken %s from %s" % [capital.Name, target.Name, other.Name]) or visible_label(main, target.Name + " repelled the army"), 20.0))
	await press(button_with(main, war))
	check("The army goes home", visible_label(main, "On the way home from " + target.Name))
	await shot("war_return")
	await press(button_with(main, "Show destination"))
	check("The button leads to the village", visible_label(main, "Vassal of "))
	await shot("war_village")
	finish()
