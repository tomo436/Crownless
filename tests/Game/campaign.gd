# Checks the hunter's lodge, the campaign panel and a whole campaign in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/campaign.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/game_test.gd"

const TILE := 16.0

func save_path() -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--save="): return argument.trim_prefix("--save=")
	return ""

# Saves, replaces the first match in the save game and loads it again.
func change_save(what: String, pattern: String, replacement: String) -> void:
	await tap(KEY_F5)
	var text := FileAccess.get_file_as_string(save_path())
	var changed := RegEx.create_from_string(pattern).sub(text, replacement)
	check(what, changed != text)
	var file := FileAccess.open(save_path(), FileAccess.WRITE)
	file.store_string(changed)
	file.close()
	await tap(KEY_F9)

func visible_label(main: Node, text: String) -> bool:
	return main.find_children("*", "Label", true, false).any(func(l): return text in l.text and l.is_visible_in_tree())

func press(b: Button) -> void:
	if b == null:
		check("A button is missing", false)
		finish()
		return
	await mouse(MOUSE_BUTTON_LEFT, b.get_global_rect().get_center())

func food(main: Node) -> int:
	var text := label_with(main, "Residents: ").text
	return int(RegEx.create_from_string("Bread (\\d+)").search(text).get_string(1)) + int(RegEx.create_from_string("Meat (\\d+)").search(text).get_string(1))

func panel_of(control: Control) -> Control:
	while not control is PanelContainer: control = control.get_parent()
	return control

func fits(control: Control) -> bool:
	return root.get_visible_rect().encloses(control.get_global_rect())

func open_from_map(main: Node, village: Dictionary) -> void:
	await tap(KEY_K)
	for rect in main.find_children("*", "TextureRect", true, false):
		if rect.size.x == 512.0:
			await mouse(MOUSE_BUTTON_LEFT, rect.get_global_rect().position + Vector2(village.X + 1, village.Y + 1))
			return

func wait_for(main: Node, state: String, seconds: float) -> bool:
	await tap(KEY_3)
	var waited := 0.0
	while button_with(main, state) == null and waited < seconds:
		await create_timer(0.1).timeout
		waited += 0.1
	await tap(KEY_SPACE)
	return waited < seconds

func _initialize() -> void:
	var main := await start_game()
	var cam: Camera2D = root.get_camera_2d()
	var home := cam.position
	await tap(KEY_SPACE)
	# Order: wood, coal, grain, bread, meat, stone, iron, tools, swords, bows, gold, salt, clothing
	await change_save("Supplies are prepared", '"Stock":\\[[^\\]]*\\]', '"Stock":[125,200,0,90,0,30,0,0,0,0,30,0,0]')
	var villages: Array = JSON.parse_string(FileAccess.get_file_as_string(save_path())).Village.Neighbors
	villages.sort_custom(func(a, b): return Vector2(a.X, a.Y).distance_to(home / TILE) < Vector2(b.X, b.Y).distance_to(home / TILE))
	var target: Dictionary = villages[0]

	# Hunter's lodge
	var lodge: Button = button_with(main, "Hunter's Lodge")
	await press(lodge)
	var site := home + Vector2(2, 6) * TILE
	await mouse_move(root.get_canvas_transform() * site)
	await mouse(MOUSE_BUTTON_LEFT, root.get_canvas_transform() * site)
	await change_save("The hunter's lodge is finished", '("Kind":5,[^}]*"WorkDone":)0', '${1}400')
	await mouse(MOUSE_BUTTON_LEFT, root.get_canvas_transform() * site)
	check("It shows the game nearby", visible_label(main, "Game nearby: 100") and visible_label(main, "In the long run the area feeds"))
	await shot("hunters_lodge")

	# Without a squad
	await open_from_map(main, target)
	await click(main, "Campaign")
	var panel := panel_of(button_with(main, "Set out"))
	check("The panel names the destination", visible_label(panel, "Campaign to " + target.Name))
	check("Nothing starts without a squad", button(main, "Set out").disabled and visible_label(panel, "No squad is free"))
	await click(panel, "Cancel")
	check("It can be closed", not panel.visible)

	# Planning
	await tap(KEY_M)
	await open_from_map(main, target)
	await shot("campaign_village")
	await click(main, "Campaign")
	check("The free squad is already chosen", button_with(panel, "[x] ") != null and not button(main, "Set out").disabled)
	await press(button_with(panel, "[x] "))
	check("Nothing starts without a selection", button(main, "Set out").disabled and visible_label(panel, "Choose at least one squad"))
	await press(button_with(panel, "[  ] "))
	check("The panel fits on the screen", fits(panel), panel.get_global_rect())
	await shot("campaign_panel")
	var before := food(main)
	await click(main, "Set out")
	check("The provisions come from storage", food(main) < before, [before, food(main)])
	check("The squad gathers", not panel.visible and button_with(main, "Gathering at the storage") != null)
	await click(main, "Cancel campaign")
	check("Cancelling returns everything", food(main) == before, food(main))

	# March
	await open_from_map(main, target)
	await click(main, "Campaign")
	await click(main, "Set out")
	check("It sets out", await wait_for(main, "On the march", 20.0))
	await tap(KEY_3)
	await create_timer(3.0).timeout
	await tap(KEY_SPACE)
	await press(button_with(main, "On the march"))
	check("A click jumps to it", cam.position.distance_to(home) > 100, cam.position.distance_to(home))
	check("It does not listen on the road", visible_label(main, "The squad takes no orders") and button(main, "Hold").disabled and button(main, "Disband").disabled)
	check("Nobody leads a donkey", sprites(main, "animals/donkeys").all(func(s): return not s.is_visible_in_tree()))
	check("The alarm is still called alarm", button(main, "Alarm") != null)
	await shot("campaign_on_the_road")
	await tap(KEY_K)
	await shot("campaign_map")
	await tap(KEY_K)
	await tap(KEY_F5)
	await tap(KEY_F9)
	check("It survives loading", button_with(main, "On the march") != null)

	# Field camp
	check("It arrives", await wait_for(main, "Camping outside the village", 40.0))
	check("A message names the village", visible_label(main, "Your squads are camping outside " + target.Name))
	await tap(KEY_1)
	await create_timer(3.0).timeout
	await tap(KEY_SPACE)
	await press(button_with(main, "Camping outside the village"))
	var camp := cam.position
	check("A fire burns outside the village", sprites(main, "buildings/campfires").any(func(s): return s.is_visible_in_tree() and s.global_position.distance_to(camp) < 8 * TILE))
	check("Here it listens again", visible_label(main, "Right click: send") and not button(main, "Hold").disabled)
	check("The provisions are listed", visible_label(main, "Provisions for "))
	check("The squad panel fits on the screen", fits(panel_of(button(main, "Hold"))))
	check("The buttons are above the names", button(main, "Everyone go home").get_global_rect().end.y < button(main, "Hold").get_global_rect().position.y and button(main, "Hold").get_global_rect().end.y < label_with(main, " health").get_global_rect().position.y)
	await mouse(MOUSE_BUTTON_WHEEL_UP, Vector2(640, 360), 2)
	await create_timer(0.5).timeout
	await shot("campaign_camp")
	await right_click(Vector2(640, 360) + Vector2(60, 60))
	await tap(KEY_H)
	await right_click(Vector2(640, 420))
	check("Going home is only possible together", visible_label(main, "Too far from the field camp."))

	# Return
	await click(main, "Everyone go home")
	check("It turns back", button_with(main, "On the way home") != null and not button(main, "Everyone go home").is_visible_in_tree())
	check("It comes back", await wait_for(main, "Holding position", 40.0))
	check("A message names the return", visible_label(main, "The campaign to " + target.Name + " is back"))
	check("The fire in the field is out", sprites(main, "buildings/campfires").all(func(s): return s.global_position.distance_to(camp) > 8 * TILE))
	check("The militia can be disbanded", button_with(main, "All-clear") != null)
	finish()
