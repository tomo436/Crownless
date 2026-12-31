# Checks the battle for a village in the real game: attacking, winning, plundering, captives and ransom.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/battle.gd -- --seed=42 --save=C:/Temp/test.json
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

func reputation(main: Node) -> int:
	return int(RegEx.create_from_string("Reputation: (\\d+)").search(label_with(main, "Residents: ").text).get_string(1))

func gold(main: Node) -> int:
	return int(RegEx.create_from_string("Gold (\\d+)").search(label_with(main, "Residents: ").text).get_string(1))

func residents(main: Node) -> int:
	return int(RegEx.create_from_string("Residents: (\\d+)").search(label_with(main, "Residents: ").text).get_string(1))

func shown(main: Node, text: String) -> bool:
	var found := button_with(main, text)
	return found != null and found.is_visible_in_tree()

func _initialize() -> void:
	var main := await start_game()
	var home := root.get_camera_2d().position
	await tap(KEY_SPACE)
	# Order: wood, coal, grain, bread, meat, stone, iron, tools, swords, bows, gold, salt, clothing
	await change_save("Supplies are prepared", '"Stock":\\[[^\\]]*\\]', '"Stock":[125,200,0,300,0,30,0,0,0,0,30,0,0]')
	var villages: Array = JSON.parse_string(FileAccess.get_file_as_string(save_path())).Village.Neighbors
	villages.sort_custom(func(a, b): return Vector2(a.X, a.Y).distance_to(home / TILE) < Vector2(b.X, b.Y).distance_to(home / TILE))
	var target: String = villages[0].Name
	await change_save("The village is small but armed", '("Name":"' + target + '",[^{]*?"Residents":)\\d+(,"ResidentsAtNewYear":\\d+,"Stock":)\\[[^\\]]*\\]', '${1}12${2}[80,20,0,120,40,0,0,2,1,1,60,20,4]')

	# Approach
	await tap(KEY_M)
	await open_from_map(main, villages[0])
	await click(main, "Campaign")
	check("The campaign panel names the defenders", visible_label(main, "Defenders: about 3, weapons unknown"))
	await click(main, "Set out")
	check("The campaign arrives", await wait_for(main, "Camping outside the village", 45.0))
	await change_all("The squads get swords", '"Weapon":0', '"Weapon":2')
	await press(button_with(main, "Camping outside the village"))
	var before := reputation(main)

	# Attack
	await click(main, "Attack village")
	check("A question comes before the attack", visible_label(main, "Really attack " + target + "?") and visible_label(main, "About 3 people would resist") and reputation(main) == before)
	await shot("battle_question")
	await tap(KEY_ESCAPE)
	await press(button_with(main, "Camping outside the village"))
	check("Closing the panel asks again next time", shown(main, "Attack village"))
	await click(main, "Attack village")
	await click(main, "Yes, attack!")
	check("The attack costs reputation", reputation(main) == before - 6, [before, reputation(main)])
	check("The village resists", visible_label(main, "Battle for " + target) and visible_label(main, "3 of 3 are still") and visible_label(main, "takes up arms"))
	check("The squad attacks", button_with(main, "Attacking the village") != null)
	check("The squad panel fits on the screen", fits(panel_of(button(main, "Hold"))))
	await tap(KEY_F5)
	await tap(KEY_F9)
	await press(button_with(main, "Attacking the village"))
	check("The battle survives loading", visible_label(main, "Battle for " + target))
	await mouse(MOUSE_BUTTON_WHEEL_UP, Vector2(640, 360), 1)
	await tap(KEY_2)
	await create_timer(3.0).timeout
	await press(button_with(main, "Attacking the village") if button_with(main, "Attacking the village") != null else button_with(main, "Camping outside the village"))
	await shot("combat")

	# Victory
	var waited := 0.0
	await tap(KEY_3)
	while button(main, "Plunder") == null or not button(main, "Plunder").is_visible_in_tree():
		await create_timer(0.1).timeout
		waited += 0.1
		if waited > 20: break
	check("The panel opens after the victory", waited < 20 and visible_label(main, target + " surrenders"))
	if waited > 20:
		finish()
		return
	check("A message names the victory", visible_label(main, "Victory! " + target))
	check("Time stands still", button(main, "Pause").button_pressed)
	await shot("battle_victory")
	await change_all("Two defenders lie on the ground", '("AttackCooldown":\\d+,"State":)1,', '${1}2,')
	await press(button_with(main, "Camping outside the village"))
	await press(button_with(main, "Decide about " + target))
	var panel := panel_of(button(main, "Plunder"))
	check("The panel can be opened again", panel.visible and fits(panel))
	check("No other panel covers the buttons", not shown(main, "Squad 1 (") and shown(panel, "Spare the village"))
	check("It shows the loot", visible_label(panel, "Loot when plundering") and visible_label(panel, " Gold"))
	var captives := button_with(panel, " along")
	check("The wounded can be taken captive", captives != null and captives.is_visible_in_tree() and captives.text.begins_with("[  ]"))
	await press(captives)
	check("The box is ticked", captives.text.begins_with("[x]"), captives.text)
	await mouse(MOUSE_BUTTON_WHEEL_DOWN, Vector2(640, 360), 1)
	await shot("battle_decision")
	before = reputation(main)
	var gold_before := gold(main)
	await click(panel, "Plunder")
	check("Plundering costs even more reputation", reputation(main) == before - 10, [before, reputation(main)])
	check("Messages name loot and captives", visible_label(main, "You plunder " + target) and visible_label(main, " along."))
	check("The campaign heads home", button_with(main, "On the way home") != null and shown(main, "Captives from villages"))
	await tap(KEY_2)
	await create_timer(4.0).timeout
	await tap(KEY_SPACE)
	await click(main, button_with(main, "Captives from villages").text)
	check("Nothing can be decided on the road yet", visible_label(main, "On the way to your village") and button(main, "Release").disabled)
	await shot("captives_on_the_road")

	# Captives
	check("The campaign comes home", await wait_for(main, "Holding position", 45.0))
	check("The loot is in storage", gold(main) > gold_before and visible_label(main, "Loot from " + target), [gold_before, gold(main)])
	await click(main, button_with(main, "Captives from villages").text)
	panel = panel_of(button(main, "Release"))
	check("The captive panel names village and time limit", visible_label(panel, "Fought for " + target) and visible_label(panel, "leave in 10 days") and fits(panel))
	check("Persuading shows the chance", RegEx.create_from_string("stay \\(\\d+%\\)").search(button_with(panel, "Persuade to stay").text) != null)
	await shot("captives_panel")
	await tap(KEY_F5)
	before = reputation(main)
	await click(panel, "Release")
	check("Releasing raises the reputation", reputation(main) == before + 1 and visible_label(main, "thanks you and goes home"), [before, reputation(main)])
	await tap(KEY_F9)
	await click(main, button_with(main, "Captives from villages").text)
	gold_before = gold(main)
	await press(button_with(panel, "Return for ransom"))
	check("Ransom brings gold", gold(main) > gold_before, [gold_before, gold(main)])
	await tap(KEY_F9)
	await click(main, button_with(main, "Captives from villages").text)
	await press(button_with(panel, "Persuade to stay"))
	if visible_label(main, "does not want to stay with you"): await press(button_with(panel, "Persuade to stay"))
	check("They stay or no longer talk about it", visible_label(main, "stays and moves to your village!") or shown(panel, "Does not want to stay with you"))

	# Our people in captivity
	await tap(KEY_F9)
	await change_all("Captives become our people", '"IsOurs":false', '"IsOurs":true')
	check("A warning shows who is held captive", shown(main, "Our people held captive"))
	await click(main, button_with(main, "Our people held captive").text)
	check("The panel explains the ransom", visible_label(panel, "Held captive in " + target) and visible_label(panel, "stays there forever") and not button(main, "Release").is_visible_in_tree())
	await shot("our_people_captive")
	var people := residents(main)
	gold_before = gold(main)
	await press(button_with(panel, "Pay ransom (20 gold)"))
	check("The ransom costs gold", gold(main) == gold_before - 20 and residents(main) == people + 1, [gold_before, gold(main), residents(main)])
	finish()
