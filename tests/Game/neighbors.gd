# Checks neighbouring villages on the map, the village panel and a visit in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/neighbors.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/game_test.gd"

const TILE := 16.0
const MIDDLE := Vector2(640, 360)

func visible_label(main: Node, text: String) -> bool:
	return main.find_children("*", "Label", true, false).any(func(l): return text in l.text and l.is_visible_in_tree())

func save_path() -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--save="): return argument.trim_prefix("--save=")
	return ""

func load_save() -> Dictionary:
	return JSON.parse_string(FileAccess.get_file_as_string(save_path()))

func open_from_map(main: Node, village: Dictionary) -> void:
	await tap(KEY_K)
	for rect in main.find_children("*", "TextureRect", true, false):
		if rect.size.x == 512.0:
			await mouse(MOUSE_BUTTON_LEFT, rect.get_global_rect().position + Vector2(village.X + 1, village.Y + 1))
			return

func figures(main: Node, place: Vector2) -> Array:
	return sprites(main, "characters/villagers").filter(func(s): return s.global_position.distance_to(place) < 14 * TILE)

func _initialize() -> void:
	var main := await start_game()
	var cam: Camera2D = root.get_camera_2d()
	await tap(KEY_SPACE)
	await tap(KEY_F5)
	var save := load_save()
	var villages: Array = save.Village.Neighbors
	check("There are five to seven neighbouring villages", villages.size() >= 5 and villages.size() <= 7, villages.size())
	var start := cam.position / TILE
	villages.sort_custom(func(a, b): return Vector2(a.X, a.Y).distance_to(start) < Vector2(b.X, b.Y).distance_to(start))
	await tap(KEY_K)
	await shot("neighbors_map")
	await tap(KEY_K)

	for village in villages:
		await open_from_map(main, village)
		var place := Vector2(village.X + 1, village.Y + 1) * TILE
		check("A click on the map opens " + village.Name, visible_label(main, village.Name) and cam.position.distance_to(place) < 20)
		await frames(3)
		var expected := int(ceil(village.Residents / 2.0))
		check("People are visible", figures(main, place).size() == expected, figures(main, place).size())
		await shot("neighbor_" + str(int(village.Id)))
	var next: Dictionary = villages[0]
	await tap(KEY_ESCAPE)
	check("Esc closes the panel", not visible_label(main, "Sells: "))

	await open_from_map(main, next)
	check("Prices are still unknown", visible_label(main, "Prices unknown") and not visible_label(main, "Prices in gold"))
	var center := Vector2(next.X + 1, next.Y + 1) * TILE
	var still := figures(main, center).map(func(s): return s.global_position)
	await create_timer(0.5).timeout
	check("Everyone stands still while paused", figures(main, center).map(func(s): return s.global_position) == still)
	await tap(KEY_1)
	await create_timer(4.0).timeout
	var moved := figures(main, center).map(func(s): return s.global_position)
	await shot("neighbor_walking")
	check("Otherwise they walk around", moved != still, [still.size(), moved.size(), still.slice(0, 3), moved.slice(0, 3), label_with(main, "Year ").text])
	await tap(KEY_SPACE)

	await tap(KEY_ESCAPE)
	await mouse(MOUSE_BUTTON_LEFT, MIDDLE)
	check("Clicking the village opens the panel", visible_label(main, "Sells: "))
	await tap(KEY_ESCAPE)
	await mouse(MOUSE_BUTTON_LEFT, button_with(main, "Hut").get_global_rect().get_center())
	await mouse_move(MIDDLE + Vector2(30, 120))
	await shot("neighbor_building")
	check("Nothing can be built in a neighbouring village", visible_label(main, "There is a neighbouring village here"))
	await tap(KEY_ESCAPE)

	await open_from_map(main, next)
	await click(main, "Visit")
	await tap(KEY_3)
	var waited := 0.0
	while not visible_label(main, "Prices in gold") and waited < 40.0:
		await create_timer(0.25).timeout
		waited += 0.25
	await tap(KEY_SPACE)
	check("The prices are known after arrival", waited < 40.0, waited)
	check("A message says so", visible_label(main, "You are in " + next.Name))
	await shot("neighbor_visit")
	var panel: Control = label_with(main, "Sells: ").get_parent().get_parent().get_parent()
	check("The panel fits on the screen", root.get_visible_rect().encloses(panel.get_global_rect()), panel.get_global_rect())
	await tap(KEY_F5)
	await tap(KEY_F9)
	await open_from_map(main, next)
	check("The save game remembers the visit", visible_label(main, "as of today"))

	# An abandoned village remains as a ruin.
	await tap(KEY_F5)
	var text := FileAccess.get_file_as_string(save_path())
	var residents := text.find("\"Residents\":", text.find("\"Name\":\"" + next.Name + "\""))
	text = text.substr(0, residents) + "\"Residents\":0" + text.substr(text.find(",", residents))
	var file := FileAccess.open(save_path(), FileAccess.WRITE)
	file.store_string(text)
	file.close()
	await tap(KEY_F9)
	await open_from_map(main, next)
	check("An abandoned village is recognisable as such", visible_label(main, "The village is abandoned.") and button_with(main, "Visit") == null)
	check("Nobody lives there any more", figures(main, center).size() <= 1, figures(main, center).size())
	await shot("neighbor_ruin")
	finish()
