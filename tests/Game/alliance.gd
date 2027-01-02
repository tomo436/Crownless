# Checks alliances in the real game: negotiating, a call for help, helpers for your village, an offer and breaking your word.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/alliance.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/vassal.gd"

func write_save(text: String) -> void:
	var file := FileAccess.open(save_path(), FileAccess.WRITE)
	file.store_string(text)
	file.close()

func _initialize() -> void:
	var main := await start_game()
	var home := root.get_camera_2d().position
	await tap(KEY_SPACE)
	await change_save("Supplies are prepared", '"Stock":\\[[^\\]]*\\]', '"Stock":[125,200,0,300,0,30,0,0,0,0,200,0,0]')
	var text := FileAccess.get_file_as_string(save_path())
	var villages: Array = JSON.parse_string(text).Village.Neighbors
	villages.sort_custom(func(a, b): return Vector2(a.X, a.Y).distance_to(home / TILE) < Vector2(b.X, b.Y).distance_to(home / TILE))
	var friend: Dictionary = villages[0]
	var capital: Dictionary = villages[1]
	var vassal: Dictionary = villages[2]
	var is_ready := edit('("Id":%d,"Name":"[^"]*","Biome":.*?"Fealty":)null' % vassal.Id, '${1}{"LordId":%d,"Bond":{"Loyalty":50,"Gold":1,"Goods":0,"Troops":0,"KnownUnrest":0}}' % capital.Id)
	is_ready = edit('("Id":%d,"Name":"[^"]*","Biome":.*?"HouseCount":)\\d+,"Residents":\\d+' % friend.Id, '${1}8,"Residents":32') and is_ready
	is_ready = edit('("Id":%d,"Name":"[^"]*","Biome":.*?"Relation":)[\\d.]+' % friend.Id, '${1}90') and is_ready
	is_ready = edit('"Reputation":[\\d.]+', '"Reputation":80') and is_ready
	is_ready = edit('"Kingdoms":\\[\\]', '"Kingdoms":[{"CapitalId":%d,"Color":0,"Tribute":1,"NextConquestTick":0,"PeaceUntilTick":0,"IsAngry":false,"Payments":0,"Delays":0,"March":null,"NextWarTick":0,"Ruler":{"Name":"Uta","IsFemale":true,"BornTick":-360000}}]' % capital.Id) and is_ready
	is_ready = edit('("IsLeader":true,[^{}]*?"X":)\\d+(,"Y":)\\d+(,"Path":)\\[[^\\]]*\\](,"StepElapsed":)\\d+(,"StepDuration":)\\d+', '${1}%d${2}%d${3}[]${4}0${5}0' % [friend.X + 2, friend.Y + 2]) and is_ready
	check("A friend, a kingdom and the leader's visit are prepared", is_ready)
	if not is_ready:
		finish()
		return
	await tap(KEY_F9)

	# Negotiating
	await open_from_map(main, capital)
	check("From afar only the chance is shown", not shown(main, "Alliance (") and not shown(main, "Break alliance"))
	await tap(KEY_ESCAPE)
	await open_from_map(main, friend)
	check("On site both can be negotiated", shown(main, "Alliance (") and shown(main, "Negotiate (") and fits(panel_of(button_with(main, "Alliance ("))))
	await shot("alliance_negotiation")
	await switch_language(main)
	var wide := panel_of(button_with(main, String(TranslationServer.translate("Campaign"))))
	check("The German panel fits too", fits(wide) and wide.global_position.x > 420, wide.global_position.x)
	await shot("alliance_german")
	await switch_language(main)
	var tries := 0
	await press(button_with(main, "Alliance ("))
	while visible_label(main, friend.Name + " does not want an alliance") and tries < 8:
		await tap(KEY_F9)
		await tap(KEY_1)
		await create_timer(0.15 + 0.1 * tries).timeout
		await tap(KEY_SPACE)
		await open_from_map(main, friend)
		await press(button_with(main, "Alliance ("))
		tries += 1
	check("The village agrees", visible_label(main, friend.Name + " is now your ally") and visible_label(main, "Your ally, trust 50 of 100"), tries)
	check("Breaking it asks first", shown(main, "Break alliance") and not shown(main, "Alliance ("))
	await press(button_with(main, "Break alliance"))
	check("The question can be left open", shown(main, "Yes, break it!") and visible_label(main, "Your ally, trust 50 of 100") and fits(panel_of(button_with(main, "Yes, break it!"))))
	await shot("alliance_ally")
	await tap(KEY_ESCAPE)
	await tap(KEY_K)
	check("The map shows allies", visible_label(main, "Allies"))
	await shot("alliance_map")
	await tap(KEY_K)
	await tap(KEY_F5)
	var allied := FileAccess.get_file_as_string(save_path())

	# A call for help
	var person := RegEx.create_from_string('\\{"Id":2,"Name":.*?"LevyOf":0[^{}]*\\}').search(text).get_string().replace('"Id":2,', '"Id":900,')
	var messenger := '"Messenger":{"Person":%s,"VillageId":%d,"IsOffer":%s,"LeavesTick":0,"IsWaiting":false,"IsLeaving":false}'
	is_ready = edit('"NextResidentId":\\d+', '"NextResidentId":901')
	is_ready = edit('"Plea":null', '"Plea":{"VillageId":%d,"KingdomId":0,"Strength":7,"StrikesTick":%d,"State":0}' % [friend.Id, saved_tick() + 1500]) and is_ready
	is_ready = edit('"Messenger":null', messenger % [person, friend.Id, "false"]) and is_ready
	check("A messenger is prepared", is_ready)
	var asked := FileAccess.get_file_as_string(save_path())
	await tap(KEY_F9)
	await wait_until(func(): return time_stands(main), 10.0)
	if not time_stands(main): await tap(KEY_SPACE)
	check("The messenger's panel opens", shown(main, "Promise help") and visible_label(main, "Messenger from " + friend.Name) and visible_label(main, "Bandits want to raid " + friend.Name) and fits(panel_of(button_with(main, "Promise help"))))
	check("The list names the messenger", shown(main, "Messenger from %s waiting" % friend.Name))
	check("The messenger has a figure of their own", sprites(main, "envoys").size() == 1)
	await shot("alliance_messenger")
	await press(button_with(main, "Promise help"))
	check("The village and the way to help are shown", shown(main, "Send help") and not shown(main, "Promise help"))
	await tap(KEY_ESCAPE)
	check("The list reminds you of the promise", shown(main, "Help promised: %s, attack in " % friend.Name))
	await tap(KEY_M)
	await press(button_with(main, "Help promised: "))
	await press(button_with(main, "Send help"))
	check("The panel explains the help", visible_label(main, "The village feeds them until the danger is over.") and fits(panel_of(label_with(main, "Squads for " + friend.Name))))
	await shot("alliance_send_help")
	await press(button_with(main, "Set out"))
	check("The squad sets out", visible_label(main, "The squads are gathering at the storage"))
	check("It arrives in time", await wait_until(func(): return visible_label(main, "You kept your word: " + friend.Name), 40.0))
	if not time_stands(main): await tap(KEY_SPACE)
	await shot("alliance_helped")
	check("The danger is over", not shown(main, "Help promised: "))
	await open_from_map(main, friend)
	check("The trust has grown", visible_label(main, "Your ally, trust 7"), label_with(main, "Your ally, trust").text if visible_label(main, "Your ally, trust") else "")

	# A refusal
	write_save(asked)
	await tap(KEY_F9)
	await wait_until(func(): return time_stands(main), 10.0)
	if not time_stands(main): await tap(KEY_SPACE)
	await press(button_with(main, "Refuse help"))
	check("A refusal is remembered", visible_label(main, "You refuse to help " + friend.Name) and shown(main, "Your ally %s: attack in " % friend.Name))

	# Helpers for your village
	write_save(allied)
	var start := home / TILE
	var animal := int(RegEx.create_from_string('"NextAnimalId":(\\d+)').search(allied).get_string(1))
	is_ready = edit('"Camp":null', '"Camp":{"X":%d,"Y":%d,"Loot":[0,0,0,0,0,0,0,0,0,0,0,0,0],"Plundered":[0,0,0,0,0,0,0,0,0,0,0,0,0],"NextRaidTick":%d,"Demand":[],"HasRefused":false,"RaidSize":0,"EmptyDays":0,"Payments":0}' % [int(start.x) - 23, int(start.y), saved_tick() + 603])
	is_ready = edit('"Bandits":\\[\\]', '"Bandits":[{"Id":%d,"Health":50,"WaitTicks":0,"X":%d,"Y":%d,"Path":[],"StepElapsed":0,"StepDuration":0,"TargetId":0,"AttackCooldown":0,"State":0,"Look":9,"Carrying":null,"SearchTicks":0}]' % [animal, int(start.x) - 22, int(start.y) + 2]) and is_ready
	is_ready = edit('"NextAnimalId":\\d+', '"NextAnimalId":%d' % (animal + 1)) and is_ready
	check("A bandit camp is prepared", is_ready)
	await tap(KEY_F9)
	await open_tab(main, "Troops")
	await wait_until(func(): return shown(main, "Levy 1"), 8.0)
	if not time_stands(main): await tap(KEY_SPACE)
	check("The ally sends helpers", visible_label(main, "Your ally %s sends you " % friend.Name) and shown(main, "Levy 1"))
	await press(button_with(main, "Levy 1"))
	check("The squad panel explains them", visible_label(main, "Your ally sends them to help you.") and fits(panel_of(button_with(main, "Send home"))))
	await shot("alliance_helpers")

	# An offer from the kingdom
	write_save(allied)
	is_ready = edit('"NextResidentId":\\d+', '"NextResidentId":901')
	is_ready = edit('"Messenger":null', messenger % [person, capital.Id, "true"]) and is_ready
	check("An offer is prepared", is_ready)
	await tap(KEY_F9)
	await wait_until(func(): return time_stands(main), 10.0)
	if not time_stands(main): await tap(KEY_SPACE)
	check("The kingdom offers an alliance", visible_label(main, "Queen Uta of %s offers you an alliance." % capital.Name) and shown(main, "Decline") and fits(panel_of(button_with(main, "Accept the alliance"))))
	check("The offer shows the queen", visible_portrait(panel_of(button_with(main, "Accept the alliance")), "Queen Uta"))
	await shot("alliance_offer")
	await press(button_with(main, "Accept the alliance"))
	check("The capital is your ally now", visible_label(main, capital.Name + " is now your ally") and visible_label(main, "Capital of your ally, trust 50, fighters: ") and fits(panel_of(button_with(main, "Break alliance"))))
	await shot("alliance_kingdom")
	await press(button_with(main, "Break alliance"))
	await press(button_with(main, "Yes, break it!"))
	check("Now it is broken", visible_label(main, "You have broken the alliance with " + capital.Name) and not shown(main, "Break alliance"))
	finish()
