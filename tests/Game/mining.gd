# Checks rocks, quarry and smithy in the real game.
# Run in the project folder (briefly opens a window):
#   godot --path . --script tests/Game/mining.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/game_test.gd"

const TILE := 16

# Places a building on the free spot closest to this point of the world.
func place(main: Node, button_text: String, near: Vector2) -> Vector2:
	var cam: Camera2D = root.get_camera_2d()
	cam.position = near
	await frames(3)
	await click(main, button_text)
	for distance in range(0, 8):
		for y in range(-distance, distance + 1):
			for x in range(-distance, distance + 1):
				if maxi(absi(x), absi(y)) != distance: continue
				var at: Vector2 = root.get_canvas_transform() * (near + Vector2(x, y) * TILE)
				if at.x < 500 or at.x > 1000 or at.y < 60 or at.y > 600: continue
				await mouse_move(at)
				if label_with(main, "Click to build") == null: continue
				await mouse(MOUSE_BUTTON_LEFT, at)
				return near + Vector2(x, y) * TILE
	return Vector2.ZERO

func wait_for(main: Node, condition: Callable, seconds: float) -> float:
	var waited := 0.0
	while not condition.call() and waited < seconds:
		await create_timer(0.25).timeout
		waited += 0.25
	return waited

func amount(supplies: Label, resource: String) -> int:
	return int(supplies.text.get_slice(resource + " ", 1).get_slice(" ", 0).get_slice("\n", 0))

func _initialize() -> void:
	var main := await start_game()
	var cam: Camera2D = root.get_camera_2d()
	var home := cam.position
	var supplies := label_with(main, "Wood 50")
	var deposits: TileMapLayer = main.find_children("*", "TileMapLayer", true, false).filter(
		func(l): return l.tile_set.get_source_count() == 3)[0]
	var rocks := deposits.get_used_cells_by_id(1)
	var ores := deposits.get_used_cells_by_id(2)
	check("Rocks and iron ore are on the map", rocks.size() > 20 and ores.size() > 10, [rocks.size(), ores.size()])
	check("The smithy is locked without stone", button(main, "Smithy\n15 wood, 10 stone").disabled)

	await tap(KEY_SPACE)
	await click(main, "Quarry\n10 wood")
	await mouse_move(Vector2(740, 460))
	check("The quarry needs rocks", label_with(main, "quarries need rocks") != null)
	await tap(KEY_ESCAPE)

	rocks.sort_custom(func(a, b): return deposits.map_to_local(a).distance_to(home) < deposits.map_to_local(b).distance_to(home))
	var rock := deposits.map_to_local(rocks[0])
	var quarry := await place(main, "Quarry\n10 wood", rock)
	await wait_for(main, func(): return amount(supplies, "Wood") == 40, 2.0)
	check("The quarry stands by the rocks", quarry != Vector2.ZERO and amount(supplies, "Wood") == 40, supplies.text)
	await shot("quarry")
	await tap(KEY_3)
	var waited := await wait_for(main, func(): return amount(supplies, "Stone") >= 10, 40.0)
	check("The quarry supplies stone", waited < 40.0, waited)
	await tap(KEY_SPACE)

	var smithy := await place(main, "Smithy\n15 wood, 10 stone", home + Vector2(5, 4) * TILE)
	check("The smithy costs wood and stone", smithy != Vector2.ZERO and amount(supplies, "Wood") == 25 and amount(supplies, "Stone") < 10, supplies.text)
	await mouse(MOUSE_BUTTON_LEFT, root.get_canvas_transform() * smithy)
	check("A click shows the smithy", button_with(main, "Swords") != null)
	await tap(KEY_3)
	waited = await wait_for(main, func(): return label_with(main, "Workers: ") != null, 30.0)
	check("The smithy gets finished", waited < 30.0, waited)
	await tap(KEY_SPACE)
	check("Tools are produced first", button(main, "Tools").button_pressed and label_with(main, "Tools: 1 Iron each and 1 coal") != null)
	check("The smithy says what is missing", label_with(main, "Waiting") != null)
	await click(main, "Bows")
	check("Bows can be chosen", button(main, "Bows").button_pressed and label_with(main, "Bows: 4 Wood each") != null)
	await shot("smithy")
	await tap(KEY_3)
	waited = await wait_for(main, func(): return amount(supplies, "Bows") >= 1, 30.0)
	check("The smithy supplies bows", waited < 30.0, waited)
	await tap(KEY_SPACE)
	await tap(KEY_F5)
	await tap(KEY_N)
	await click(main, "Set out")
	await click(main, "Load")
	check("Bows and smithy survive loading", amount(supplies, "Bows") >= 1 and sprites(main, "smithies").size() >= 1)

	finish()
