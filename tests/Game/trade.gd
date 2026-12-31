# Checks merchant, trade panel and pay in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/trade.gd -- --seed=42 --tick=1790 --save=C:/Temp/test.json
extends "res://tests/Game/game_test.gd"

func visible_label(main: Node, text: String) -> bool:
	return main.find_children("*", "Label", true, false).any(func(l): return text in l.text and l.is_visible_in_tree())

func save_path() -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--save="): return argument.trim_prefix("--save=")
	return ""

# Amount of a good from the supply display.
func amount(main: Node, ware: String) -> int:
	return int(RegEx.create_from_string(ware + " (\\d+)").search(label_with(main, "Residents: ").text).get_string(1))

# The nth button in the trade panel, for every good first buying, then selling.
func deal(panel: Control, row: int, is_sale: bool) -> Button:
	return panel.find_children("*", "Button", true, false)[row * 2 + (1 if is_sale else 0)]

func press(b: Button) -> void:
	await mouse(MOUSE_BUTTON_LEFT, b.get_global_rect().get_center())

func _initialize() -> void:
	var main := await start_game()
	await tap(KEY_3)
	var waited := 0.0
	while button_with(main, "by the fire, ") == null and waited < 30.0:
		await create_timer(0.25).timeout
		waited += 0.25
	check("A merchant waits by the fire", waited < 30.0, waited)
	check("A message announces the merchant", visible_label(main, "is waiting by the campfire."))
	await tap(KEY_SPACE)
	# Order: wood, coal, grain, bread, meat, stone, iron, tools, swords, bows, gold, salt, clothing
	await tap(KEY_F5)
	var text := FileAccess.get_file_as_string(save_path())
	var stock := RegEx.create_from_string('"Stock":\\[[^\\]]*\\]')
	var changed := stock.sub(text, '"Stock":[60,50,0,90,0,30,0,0,1,1,0,0,0]')
	var start := changed.find('"Merchant":')
	changed = changed.substr(0, start) + stock.sub(changed.substr(start), '"Stock":[40,40,30,40,30,30,15,4,3,3,80,10,0]')
	var file := FileAccess.open(save_path(), FileAccess.WRITE)
	file.store_string(changed)
	file.close()
	await tap(KEY_F9)
	await press(button_with(main, "by the fire, "))
	var panel: Control = button_with(main, "-10 for").get_parent().get_parent().get_parent().get_parent()
	check("The trade panel shows both purses", visible_label(main, "Gold: you 0, merchant 80"))
	check("Without gold nothing can be bought", deal(panel, 0, false).disabled and deal(panel, 10, false).disabled)
	check("What the merchant lacks is not available", deal(panel, 11, false).disabled and deal(panel, 11, false).text == "Buy")
	var before := deal(panel, 3, true).text
	await press(deal(panel, 3, true))
	check("Bread brings gold", amount(main, "Bread") == 80 and amount(main, "Gold") > 0, amount(main, "Gold"))
	await press(deal(panel, 3, true))
	check("The price drops with every sale", int(deal(panel, 3, true).text.get_slice(" ", 2)) < int(before.get_slice(" ", 2)), deal(panel, 3, true).text)
	for i in 3: await press(deal(panel, 5, true))
	await shot("trade")
	var gold := amount(main, "Gold")
	await press(deal(panel, 10, false))
	check("Salt can be bought", amount(main, "Salt") == 5 and amount(main, "Gold") < gold, amount(main, "Gold"))
	var window := root.get_visible_rect()
	check("The panel fits on the screen", window.encloses(panel.get_global_rect()), panel.get_global_rect())
	var overlaps := main.find_children("*", "PanelContainer", true, false).filter(
		func(p): return p != panel and p.is_visible_in_tree() and p.get_global_rect().intersects(panel.get_global_rect()))
	check("It covers no other panel", overlaps.is_empty(), overlaps.map(func(p): return p.get_global_rect()))
	var texts := main.find_children("*", "Label", true, false).filter(func(l): return l.is_visible_in_tree() and "Loaded" in l.text)
	check("Messages stay readable beside the panel", texts.all(func(l): return not l.get_global_rect().intersects(panel.get_global_rect())), texts.map(func(l): return l.get_global_rect()))
	await tap(KEY_ESCAPE)
	check("Esc closes the panel", not panel.is_visible_in_tree())
	await tap(KEY_F5)
	await tap(KEY_F9)
	check("The trade survives loading", amount(main, "Salt") == 5 and button_with(main, "by the fire, ") != null)
	# A right click on the merchant opens the panel instead of sending the leader.
	var person: Sprite2D = sprites(main, "characters/merchants")[0]
	await right_click(root.get_canvas_transform() * (person.position + Vector2(0, -6)))
	check("A right click opens the panel", panel.is_visible_in_tree())
	await shot("merchant")
	await tap(KEY_ESCAPE)
	await tap(KEY_3)
	waited = 0.0
	while button_with(main, "by the fire, ") != null and waited < 30.0:
		await create_timer(0.25).timeout
		waited += 0.25
	check("The merchant moves on after two days", waited < 30.0, waited)
	finish()
