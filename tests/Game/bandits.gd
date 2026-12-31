# Checks the bandit camp, tribute, inviting, a raid and an attack in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/bandits.gd -- --seed=5 --save=C:/Temp/test.json
# World 5 has open land east of the village for camp and animals.
extends "res://tests/Game/game_test.gd"

const DAY := 300
var original := ""

func save_path() -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--save="): return argument.trim_prefix("--save=")
	return ""

func number(text: String, key: String) -> int:
	return int(RegEx.create_from_string("\"%s\":\\s*(\\d+)" % key).search(text).get_string(1))

func bandit(id: int, x: int, y: int) -> String:
	return ('{"Id":%d,"Health":50,"WaitTicks":0,"X":%d,"Y":%d,"Path":[],"StepElapsed":0,"StepDuration":0,'
		+ '"TargetId":0,"AttackCooldown":0,"State":0,"Look":%d,"Carrying":null,"SearchTicks":0}') % [id, x, y, id * 9]

# Puts a camp with two weakened bandits into the save game and loads it.
func load_camp(raid_in: int, reputation: int) -> void:
	var x := number(original, "StartX") + 23
	var y := number(original, "StartY") + 2
	var camp := ('"Camp":{"X":%d,"Y":%d,"Loot":[0,0,0,0,0,0,0,7,2,0,0,0,0],"Plundered":[0,0,0,0,0,0,0,0,0,0,0,0,0],"NextRaidTick":%d,'
		+ '"Demand":[],"HasRefused":false,"RaidSize":0,"EmptyDays":0,"Payments":0}') % [x, y, number(original, "Tick") + raid_in]
	var text := RegEx.create_from_string("\"Camp\":\\s*null").sub(original, camp)
	check("The camp is in the save game", text != original)
	text = RegEx.create_from_string("\"Bandits\":\\s*\\[\\s*\\]").sub(text, '"Bandits":[%s,%s]' % [bandit(1, x + 1, y + 2), bandit(2, x, y + 2)])
	text = RegEx.create_from_string("\"NextAnimalId\":\\s*1").sub(text, '"NextAnimalId":3')
	text = RegEx.create_from_string("\"Reputation\":\\s*[\\d.]+").sub(text, '"Reputation":%d' % reputation)
	var file := FileAccess.open(save_path(), FileAccess.WRITE)
	file.store_string(text)
	file.close()
	await tap(KEY_F9)

func visible_label(main: Node, text: String) -> bool:
	return main.find_children("*", "Label", true, false).any(func(l): return text in l.text and l.is_visible_in_tree())

func click_with(main: Node, text: String) -> void:
	await mouse(MOUSE_BUTTON_LEFT, button_with(main, text).get_global_rect().get_center())

func wait_for(condition: Callable, seconds: float) -> bool:
	var waited := 0.0
	while not condition.call() and waited < seconds:
		await create_timer(0.1).timeout
		waited += 0.1
	return condition.call()

func _initialize() -> void:
	var main := await start_game()
	await tap(KEY_SPACE)
	check("There are no bandits at the start", button_with(main, "Bandit camp") == null and sprites(main, "characters/bandits").is_empty())
	await tap(KEY_F5)
	original = FileAccess.get_file_as_string(save_path())

	await load_camp(2 * DAY + 3, 50)
	await click(main, "Bandit camp")
	check("Clicking the list shows the camp", visible_label(main, "Bandits: 2") and visible_label(main, "7 Tools"))
	check("Camp and bandits are visible", sprites(main, "buildings/bandit_camps").size() == 1 and sprites(main, "characters/bandits").size() == 2)
	await shot("bandit_camp")
	await tap(KEY_ESCAPE)
	await tap(KEY_1)
	check("The messenger demands tribute", await wait_for(func(): return visible_label(main, "Their messenger demands:\n18 Bread"), 5.0))
	check("Time stops for it", button(main, "Pause").button_pressed)
	check("With a fair reputation they cannot be invited", button_with(main, "from reputation 60").disabled)
	await shot("bandit_demand")
	await click(main, "Pay tribute")
	check("Paying costs bread and ends the demand", visible_label(main, "Bread 42") and button_with(main, "Pay tribute") == null)

	await load_camp(2 * DAY + 3, 100)
	await tap(KEY_1)
	check("With a good reputation they can be invited", await wait_for(func(): return button_with(main, "Invite to the village (") != null, 5.0)
		and not button_with(main, "Invite to the village (").disabled)
	await click_with(main, "Invite to the village (")
	var joined := visible_label(main, "move to your village")
	check("They answer", (joined and visible_label(main, "Residents: 6")) or (visible_label(main, "laugh at you") and button_with(main, "do not want") != null), joined)

	await load_camp(2, 50)
	await tap(KEY_1)
	check("The raid begins", await wait_for(func(): return button_with(main, "Raid! Bandits: 2") != null, 5.0))
	await click(main, "Raid! Bandits: 2")
	check("A click shows a raider", visible_label(main, "Wants to plunder your storage!"))
	await tap(KEY_M)
	check("The alarm calls the militia", button_with(main, "Squad 1 (3)") != null)
	await tap(KEY_3)
	await create_timer(4.0).timeout
	await tap(KEY_H)
	await shot("raid")
	check("The raid is repelled", await wait_for(func(): return visible_label(main, "The raid has been repelled!"), 25.0))

	await load_camp(8 * DAY, 50)
	await tap(KEY_M)
	await click(main, "Bandit camp")
	await tap(KEY_ESCAPE)
	var camp: Sprite2D = sprites(main, "buildings/bandit_camps")[0]
	var spot: Vector2 = root.get_canvas_transform() * (camp.position + Vector2(0, -24))
	await mouse(MOUSE_BUTTON_LEFT, spot)
	check("Clicking the tent shows the camp", visible_label(main, "Loot in the camp"))
	await click_with(main, "Let leader attack")
	await click_with(main, "Squad 1 (3)")
	await click(main, "Bandit camp")
	await tap(KEY_ESCAPE)
	await tap(KEY_H)
	await click_with(main, "Squad 1 (3)")
	await mouse(MOUSE_BUTTON_WHEEL_DOWN, Vector2(640, 360), 2)
	await create_timer(0.5).timeout
	await right_click(root.get_canvas_transform() * (camp.position + Vector2(0, -24)))
	check("A right click on the camp makes the squad attack", button_with(main, "Squad 1 (3): Attacking") != null)
	await tap(KEY_3)
	await create_timer(5.0).timeout
	await shot("camp_fight")
	check("The camp is destroyed", await wait_for(func(): return visible_label(main, "The bandit camp is destroyed!"), 35.0))
	check("The loot is in your own storage", visible_label(main, "Tools 7   Swords 2") and sprites(main, "buildings/bandit_camps").all(func(s): return not s.is_visible_in_tree()))
	await shot("camp_destroyed")
	finish()
