# Checks foreign kingdoms, their envoy and an army against the own village in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/kingdom.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/unrest.gd"

func wait_until(condition: Callable, seconds: float) -> bool:
	await tap(KEY_3)
	var waited := 0.0
	while not condition.call() and waited < seconds:
		await create_timer(0.1).timeout
		waited += 0.1
	await tap(KEY_SPACE)
	return waited < seconds

func banners(main: Node) -> int:
	return main.find_children("*", "Sprite2D", true, false).filter(func(s): return s.visible and s.texture is ImageTexture and s.texture.get_size() == Vector2(16, 16)).size()

# The picture of a king or queen beside the title of a panel.
func visible_portrait(panel: Node, ruler: String) -> bool:
	return panel.find_children("*", "TextureRect", true, false).any(
		func(r): return r.is_visible_in_tree() and r.tooltip_text == ruler and r.texture != null and r.size.x >= 32)

func bread(main: Node) -> int:
	return stock(main, "Bread")

func time_stands(main: Node) -> bool:
	return button(main, "Pause").button_pressed

func _initialize() -> void:
	var main := await start_game()
	var home := root.get_camera_2d().position
	await tap(KEY_SPACE)
	await change_save("Supplies are prepared", '"Stock":\\[[^\\]]*\\]', '"Stock":[125,200,0,300,0,30,0,0,0,0,30,0,0]')
	var text := FileAccess.get_file_as_string(save_path())
	var villages: Array = JSON.parse_string(text).Village.Neighbors
	villages.sort_custom(func(a, b): return Vector2(a.X, a.Y).distance_to(home / TILE) < Vector2(b.X, b.Y).distance_to(home / TILE))
	var capital: Dictionary = villages[0]
	var vassal: Dictionary = villages[1]
	var other: Dictionary = villages[2]
	var other_vassal: Dictionary = villages[3]
	var bond := '{"LordId":%d,"Bond":{"Loyalty":50,"Gold":1,"Goods":0,"Troops":0,"KnownUnrest":0}}'
	var kingdom := '{"CapitalId":%d,"Color":%d,"Tribute":1,"NextConquestTick":0,"PeaceUntilTick":0,"IsAngry":false,"Payments":0,"Delays":0,"March":null,"NextWarTick":0,"Ruler":{"Name":"Uta","IsFemale":true,"BornTick":-360000}}'
	var is_ready := edit('("Name":"%s".*?"Fealty":)null' % vassal.Name, "${1}" + bond % capital.Id)
	is_ready = edit('("Name":"%s".*?"Fealty":)null' % other_vassal.Name, "${1}" + bond % other.Id) and is_ready
	is_ready = edit('("Name":"%s".*?"HouseCount":)\\d+,"Residents":\\d+' % capital.Name, '${1}10,"Residents":40') and is_ready
	is_ready = edit('"Kingdoms":\\[\\]', '"Kingdoms":[%s,%s]' % [kingdom % [capital.Id, 0], kingdom % [other.Id, 1]]) and is_ready
	# The envoy is a copy of a resident with a new number and already stands in the village.
	var person := RegEx.create_from_string('\\{"Id":2,"Name":.*?"LevyOf":0[^{}]*\\}').search(text).get_string().replace('"Id":2,', '"Id":900,')
	is_ready = edit('"NextResidentId":\\d+', '"NextResidentId":901') and is_ready
	is_ready = edit('"Envoy":null', '"Envoy":{"Person":%s,"KingdomId":%d,"Demand":[{"Resource":3,"Amount":75},{"Resource":0,"Amount":31},{"Resource":10,"Amount":7}],"Gift":[{"Resource":3,"Amount":24},{"Resource":0,"Amount":10}],"ArmySize":6,"LeavesTick":0,"IsWaiting":false,"IsLeaving":false}' % [person, capital.Id]) and is_ready
	check("Two kingdoms and an envoy are prepared", is_ready)
	await tap(KEY_F9)
	check("Four banners fly", banners(main) == 4, banners(main))

	# The envoy
	check("The envoy arrives", await wait_until(func(): return time_stands(main), 10.0))
	if not time_stands(main): await tap(KEY_SPACE)
	var panel := panel_of(button_with(main, "Meet the demand"))
	check("The envoy's panel opens", shown(main, "Meet the demand") and visible_label(panel, "Envoy from " + capital.Name) and fits(panel))
	check("It names demand, gift and army", visible_label(panel, "Queen Uta of %s demands:" % capital.Name) and visible_label(panel, "75 Bread") and visible_label(panel, "24 Bread") and visible_label(panel, "they send 6 people"))
	check("It shows the queen", visible_portrait(panel, "Queen Uta"))
	check("The envoy has a figure of their own", sprites(main, "envoys").size() == 1, sprites(main, "envoys").size())
	check("The list names the envoy", shown(main, "Envoy from %s waiting, 2 days left" % capital.Name))
	await shot("kingdom_envoy")
	await tap(KEY_F5)
	var before := bread(main)
	await press(button_with(main, "Buy time with the gift"))
	check("The gift costs bread", bread(main) == before - 24 and not shown(main, "waiting, "), bread(main))
	await tap(KEY_F9)
	await press(button_with(main, "Envoy from %s waiting" % capital.Name))
	await press(button_with(main, "Meet the demand"))
	check("Paying costs more", bread(main) == before - 75 and visible_label(main, "There is peace for a year"), bread(main))
	check("No army threatens afterwards", not shown(main, "Army from"))

	# Map and villages
	await tap(KEY_F9)
	await tap(KEY_K)
	check("The map names both kingdoms", visible_label(main, "Kingdom of " + capital.Name) and visible_label(main, "Kingdom of " + other.Name))
	check("The map fits on the screen", fits(panel_of(label_with(main, "Overview map"))))
	await shot("kingdom_map")
	await tap(KEY_K)
	await open_from_map(main, vassal)
	check("The village panel names the lord", visible_label(main, "Vassal of " + capital.Name))
	check("A vassal shows no ruler", not visible_portrait(panel_of(button_with(main, "Campaign")), "Queen Uta"))
	await open_from_map(main, capital)
	check("The capital names its vassals", visible_label(main, "Rules over: " + vassal.Name) and fits(panel_of(button_with(main, "Campaign"))))
	check("The capital shows its queen", visible_portrait(panel_of(button_with(main, "Campaign")), "Queen Uta"))
	await shot("kingdom_capital")

	# The army
	await tap(KEY_ESCAPE)
	await press(button_with(main, "Envoy from %s waiting" % capital.Name))
	await press(button_with(main, "Refuse"))
	check("The army is announced", visible_label(main, "%s is gathering 6 people against you" % capital.Name) and shown(main, "Army from %s: 6, about " % capital.Name))
	await shot("kingdom_refusal")
	await press(button_with(main, "Army from " + capital.Name))
	check("The button leads to the capital", visible_label(main, "Capital of a kingdom"))
	await tap(KEY_F5)
	var tick := int(RegEx.create_from_string('"Tick":(\\d+),"Map"').search(FileAccess.get_file_as_string(save_path())).get_string(1))
	check("It is about to set out", edit('"StartsTick":\\d+', '"StartsTick":%d' % (tick + 5)))
	await tap(KEY_F9)
	check("The army marches", await wait_until(func(): return visible_label(main, "has set out, "), 10.0))
	await create_timer(0.2).timeout
	await pass_days(2.0)
	await press(button_with(main, "Army from " + capital.Name))
	check("The button jumps to the army", visible_label(main, "Marching against your village") and shown(main, "Let leader attack"))
	await shot("kingdom_march")
	await tap(KEY_K)
	await shot("kingdom_map_army")
	await tap(KEY_K)
	await tap(KEY_M)
	check("The arrival stops time", await wait_until(func(): return visible_label(main, "is attacking your village!"), 45.0))
	if not time_stands(main): await tap(KEY_SPACE)
	check("The list shows the attack", shown(main, "Army from %s attacking: " % capital.Name))
	await shot("kingdom_attack")
	check("The battle ends", await wait_until(func(): return visible_label(main, "Victory! The army from") or visible_label(main, "has plundered your village"), 60.0))
	check("The game goes on", not shown(main, "Army from"))
	await shot("kingdom_end")
	finish()
