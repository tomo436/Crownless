# Checks your village as a vassal in the real game: submission, tribute, helpers, ransom and revolt.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/vassal.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/kingdom.gd"

func saved_tick() -> int:
	return int(RegEx.create_from_string('"Tick":(\\d+),"Map"').search(FileAccess.get_file_as_string(save_path())).get_string(1))

func _initialize() -> void:
	var main := await start_game()
	var home := root.get_camera_2d().position
	await tap(KEY_SPACE)
	await change_save("Supplies are prepared", '"Stock":\\[[^\\]]*\\]', '"Stock":[125,200,0,300,0,30,0,0,0,0,200,0,0]')
	var text := FileAccess.get_file_as_string(save_path())
	var villages: Array = JSON.parse_string(text).Village.Neighbors
	villages.sort_custom(func(a, b): return Vector2(a.X, a.Y).distance_to(home / TILE) < Vector2(b.X, b.Y).distance_to(home / TILE))
	var capital: Dictionary = villages[0]
	var vassal: Dictionary = villages[1]
	var is_ready := edit('("Name":"%s".*?"Fealty":)null' % vassal.Name, '${1}{"LordId":%d,"Bond":{"Loyalty":50,"Gold":1,"Goods":0,"Troops":0,"KnownUnrest":0}}' % capital.Id)
	is_ready = edit('("Name":"%s".*?"HouseCount":)\\d+,"Residents":\\d+' % capital.Name, '${1}10,"Residents":40') and is_ready
	is_ready = edit('"Kingdoms":\\[\\]', '"Kingdoms":[{"CapitalId":%d,"Color":0,"Tribute":1,"NextConquestTick":0,"PeaceUntilTick":0,"IsAngry":false,"Payments":0,"Delays":0,"March":null,"NextWarTick":0,"Ruler":{"Name":"Uta","IsFemale":true,"BornTick":-360000}}]' % capital.Id) and is_ready
	var person := RegEx.create_from_string('\\{"Id":2,"Name":.*?"LevyOf":0[^{}]*\\}').search(text).get_string().replace('"Id":2,', '"Id":900,')
	is_ready = edit('"NextResidentId":\\d+', '"NextResidentId":901') and is_ready
	is_ready = edit('"Envoy":null', '"Envoy":{"Person":%s,"KingdomId":%d,"Demand":[{"Resource":3,"Amount":75}],"Gift":[{"Resource":3,"Amount":24}],"ArmySize":6,"LeavesTick":0,"IsWaiting":false,"IsLeaving":false}' % [person, capital.Id]) and is_ready
	check("A kingdom and its envoy are prepared", is_ready)
	await tap(KEY_F9)
	var before := banners(main)

	# Submission
	await wait_until(func(): return time_stands(main), 10.0)
	if not time_stands(main): await tap(KEY_SPACE)
	await press(button_with(main, "Submit"))
	check("The button asks first", shown(main, "Yes, become a vassal!") and fits(panel_of(button_with(main, "Yes, become a vassal!"))) and not shown(main, "Vassal of"))
	await shot("vassal_envoy")
	await press(button_with(main, "Yes, become a vassal!"))
	var panel := panel_of(button_with(main, "Start a revolt"))
	check("The lord's panel opens", visible_label(panel, "Your lord: " + capital.Name) and visible_label(panel, "Tribute: Low") and visible_label(panel, "Ruled by Queen Uta, aged 30") and fits(panel))
	check("It names price and army", shown(main, "Buy freedom for 52 gold") and visible_label(panel, "A revolt would bring "))
	check("A message says so", visible_label(main, "Your village is now a vassal of " + capital.Name) and time_stands(main))
	await open_tab(main, "Realm")
	check("The list names the lord", shown(main, "Vassal of %s, tribute in " % capital.Name))
	check("The lord's banner flies above the village", banners(main) == before + 1, [before, banners(main)])
	await shot("vassal_panel")
	await tap(KEY_F5)
	await tap(KEY_K)
	await shot("vassal_map")
	await tap(KEY_K)
	await open_tab(main, "Realm")
	await press(button_with(main, "Vassal of " + capital.Name))
	await press(button_with(main, "Go to capital"))
	check("The button leads to the capital", visible_label(main, "Capital of your lord"))
	await shot("vassal_capital")

	# Tribute
	check("It is shortly before summer", edit('"Tick":\\d+,"Map"', '"Tick":2990,"Map"') and edit('"LeavesTick":\\d+', '"LeavesTick":3600'))
	await tap(KEY_F9)
	var gold := supply(main, "Gold")
	await pass_days(0.8)
	check("The tribute is paid", visible_label(main, "Tribute to %s: " % capital.Name) and supply(main, "Gold") == gold - int(gold * 0.1), supply(main, "Gold"))
	await shot("vassal_tribute")

	# Ransom
	await tap(KEY_F9)
	await open_tab(main, "Realm")
	await press(button_with(main, "Vassal of " + capital.Name))
	await press(button_with(main, "Buy freedom for"))
	check("Buying freedom asks first", shown(main, "Yes, pay 52 gold!") and supply(main, "Gold") == gold)
	await press(button_with(main, "Yes, pay 52 gold!"))
	check("Afterwards the village is free", visible_label(main, "Your village is free again!") and supply(main, "Gold") == gold - 52 and not shown(main, "Vassal of") and not panel.visible)
	await shot("vassal_free")

	# Helpers against bandits
	text = FileAccess.get_file_as_string(save_path())
	var start := home / TILE
	is_ready = edit("\"Camp\":null", "\"Camp\":{\"X\":%d,\"Y\":%d,\"Loot\":[0,0,0,0,0,0,0,0,0,0,0,0,0],\"Plundered\":[0,0,0,0,0,0,0,0,0,0,0,0,0],\"NextRaidTick\":%d,\"Demand\":[],\"HasRefused\":false,\"RaidSize\":0,\"EmptyDays\":0,\"Payments\":0}" % [int(start.x) - 23, int(start.y), saved_tick() + 603])
	is_ready = edit("\"Bandits\":\\[\\]", "\"Bandits\":[{\"Id\":%d,\"Health\":50,\"WaitTicks\":0,\"X\":%d,\"Y\":%d,\"Path\":[],\"StepElapsed\":0,\"StepDuration\":0,\"TargetId\":0,\"AttackCooldown\":0,\"State\":0,\"Look\":9,\"Carrying\":null,\"SearchTicks\":0}]" % [int(RegEx.create_from_string("\"NextAnimalId\":(\\d+)").search(text).get_string(1)), int(start.x) - 22, int(start.y) + 2]) and is_ready
	is_ready = edit("\"NextAnimalId\":\\d+", "\"NextAnimalId\":%d" % (int(RegEx.create_from_string("\"NextAnimalId\":(\\d+)").search(text).get_string(1)) + 1)) and is_ready
	check("A bandit camp is prepared", is_ready)
	await tap(KEY_F9)
	await open_tab(main, "Troops")
	await wait_until(func(): return shown(main, "Levy 1"), 8.0)
	if not time_stands(main): await tap(KEY_SPACE)
	check("The lord sends helpers", visible_label(main, "%s sends you " % capital.Name) and visible_label(main, "against the bandits") and shown(main, "Levy 1"))
	await press(button_with(main, "Levy 1"))
	check("The squad panel explains them", visible_label(main, "Your lord sends them against the bandits.") and fits(panel_of(button_with(main, "Send home"))))
	await shot("vassal_helpers")
	check("The alarm still calls the militia", button(main, "Alarm") != null)
	await tap(KEY_M)
	check("The helpers stay with you", visible_label(main, "Alarm! ") and shown(main, "Levy 1") and shown(main, "All-clear"))
	await tap(KEY_M)
	await open_tab(main, "Troops")
	check("The all-clear only sends the militia back", shown(main, "Levy 1") and button(main, "Alarm") != null)
	var restored := FileAccess.open(save_path(), FileAccess.WRITE)
	restored.store_string(text)
	restored.close()

	# Revolt
	await tap(KEY_F9)
	await open_tab(main, "Realm")
	await press(button_with(main, "Vassal of " + capital.Name))
	await press(button_with(main, "Start a revolt"))
	await press(button_with(main, "Yes, we fight!"))
	check("The lord sends an army", visible_label(main, "no longer obeys %s" % capital.Name) and shown(main, "Army from %s: " % capital.Name) and not shown(main, "Vassal of"))
	await shot("vassal_revolt")
	await tap(KEY_F5)
	# Fixed dice, so that your leader never falls in this fight.
	check("It is about to set out", edit('"StartsTick":\\d+', '"StartsTick":%d' % (saved_tick() + 5)) and edit('"Random":\\d+', '"Random":3'))
	await tap(KEY_F9)
	check("It attacks", await wait_until(func(): return visible_label(main, "is attacking your village!"), 40.0))
	if not time_stands(main): await tap(KEY_SPACE)
	check("Without resistance the village loses", await wait_until(func(): return panel.visible, 30.0))
	if not time_stands(main): await tap(KEY_SPACE)
	check("The tribute is high now", visible_label(panel, "Tribute: High") and visible_label(main, "has plundered your village"))
	check("Nothing works while the army is there", button_with(main, "Buy freedom for").disabled and button_with(main, "Start a revolt").disabled and visible_label(panel, "The lord's army has to leave first"))
	await shot("vassal_defeat")
	finish()

func supply(main: Node, resource: String) -> int:
	return stock(main, resource)
