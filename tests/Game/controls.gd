# Checks the controls in the real game with simulated input.
# Run in the project folder (briefly opens a window):
#   godot --path . --script tests/Game/controls.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/game_test.gd"

func _initialize() -> void:
	var main := await start_game()
	var cam: Camera2D = root.get_camera_2d()
	var half := root.get_visible_rect().size / 2.0
	var season: ProgressBar = main.find_children("*", "ProgressBar", true, false)[0]
	var date := label_with(main, "Year ")
	check("The window is 1280x720", half == Vector2(640, 360), half)
	check("Date at the start", date.text.begins_with("Year 1, Spring, day 1 "), date.text)

	# Camera
	var start := cam.position
	key(KEY_D, true)
	await frames(20)
	key(KEY_D, false)
	await frames(3)
	check("D moves to the right", cam.position.x > start.x and cam.position.y == start.y)
	await tap(KEY_H)
	check("H jumps to the village", cam.position == start)
	var at := Vector2(900, 500)
	var before := cam.position + (at - half) / cam.zoom.x
	await mouse(MOUSE_BUTTON_WHEEL_UP, at)
	check("Zoom keeps the point under the mouse", cam.zoom.x == 6.0 and before.distance_to(cam.position + (at - half) / cam.zoom.x) < 0.5)
	await mouse(MOUSE_BUTTON_WHEEL_UP, at, 12)
	check("Largest zoom", cam.zoom.x == 8.0)
	await mouse(MOUSE_BUTTON_WHEEL_DOWN, at, 20)
	check("Smallest zoom", cam.zoom.x == 0.25, cam.position)
	await mouse(MOUSE_BUTTON_WHEEL_UP, half, 3)
	var from := cam.position
	await drag(Vector2(-100, 40))
	check("The right mouse button drags the map", cam.position.is_equal_approx(from + Vector2(50, -20)), cam.position - from)
	for i in 30: await drag(Vector2(900, 900))
	check("The camera stays within the world", cam.position.is_equal_approx(half / 2.0), cam.position)

	# Time
	await tap(KEY_SPACE)
	var paused := season.value
	await create_timer(0.7).timeout
	check("Space stops time", season.value == paused and button(main, "Pause").button_pressed)
	await click(main, "5x")
	check("Clicking 5x", button(main, "5x").button_pressed and not button(main, "Pause").button_pressed)
	var t := season.value
	await create_timer(2.0).timeout
	var fast := (season.value - t) * 3000.0
	check("5x runs at about 50 ticks per second", fast > 85 and fast < 115, fast / 2)
	await tap(KEY_SPACE)
	check("Space pauses after a click", button(main, "Pause").button_pressed)
	await tap(KEY_SPACE)
	check("Space resumes at 5x", button(main, "5x").button_pressed)
	await tap(KEY_1)
	check("Key 1", button(main, "1x").button_pressed)

	# Residents
	await tap(KEY_H)
	await tap(KEY_SPACE)
	# The people of the neighbouring villages stand further away.
	var people := sprites(main, "characters").filter(func(p): return p.global_position.distance_to(root.get_camera_2d().position) < 960)
	check("Four residents are visible", people.size() == 4, people.size())
	var on_screen: Vector2 = root.get_canvas_transform() * (people[0].position + Vector2(0, -8))
	await mouse(MOUSE_BUTTON_LEFT, on_screen)
	check("A click shows the leader", label_with(main, "(Leader") != null and label_with(main, "(Leader").is_visible_in_tree())
	await mouse(MOUSE_BUTTON_LEFT, Vector2(700, 650))
	check("Clicking empty space closes the info panel", not label_with(main, "(Leader").is_visible_in_tree())
	var places := people.map(func(p): return p.position)
	await tap(KEY_3)
	var moved := {}
	var watched := 0.0
	while moved.size() < people.size() and watched < 12.0:
		await create_timer(0.25).timeout
		watched += 0.25
		for i in people.size():
			if people[i].position != places[i]: moved[i] = true
	check("All residents move", moved.size() == people.size(), [moved.size(), watched])
	await tap(KEY_1)

	# Building
	await tap(KEY_SPACE)
	var supplies := label_with(main, "Wood 50")
	check("Starting supply of wood", supplies != null)
	var site := half + Vector2(144, 112)
	await click(main, "Farm\n15 wood")
	await mouse_move(site)
	check("Hint while placing", label_with(main, "Click to build") != null)
	await tap(KEY_ESCAPE)
	await mouse(MOUSE_BUTTON_LEFT, site)
	check("Esc cancels building", "Wood 50" in supplies.text)
	await click(main, "Farm\n15 wood")
	await mouse(MOUSE_BUTTON_LEFT, half)
	check("Nothing can be built on the campfire", "Wood 50" in supplies.text and label_with(main, "no free space") != null)
	await mouse(MOUSE_BUTTON_LEFT, site)
	check("Building costs wood", "Wood 35" in supplies.text, supplies.text)
	check("The charcoal kiln is affordable, then build mode ends", not button(main, "Charcoal Kiln\n5 wood").disabled and not button(main, "Farm\n15 wood").button_pressed)
	await mouse(MOUSE_BUTTON_LEFT, site)
	check("A click shows the construction site", label_with(main, "Construction site: ") != null)
	await tap(KEY_3)
	var waited := 0.0
	while label_with(main, "Workers: ") == null and waited < 15.0:
		await create_timer(0.25).timeout
		waited += 0.25
	check("The farm gets finished", waited < 15.0, waited)
	await create_timer(1.0).timeout
	check("The farm gets workers", label_with(main, "Workers: 2 of 2") != null)
	await tap(KEY_SPACE)
	await click(main, "Off")
	check("Priority Off dismisses the workers", label_with(main, "Workers: 0 of 2") != null)
	await click(main, "Demolish (+7 wood)")
	check("Demolishing refunds wood", "Wood 42" in supplies.text and not label_with(main, "Workers: ").is_visible_in_tree(), supplies.text)

	# A woodcutter counts the trees nearby.
	await click(main, "Woodcutter\n5 wood")
	await mouse(MOUSE_BUTTON_LEFT, site)
	await mouse(MOUSE_BUTTON_LEFT, site)
	await tap(KEY_3)
	waited = 0.0
	while label_with(main, "Trees nearby: ") == null and waited < 15.0:
		await create_timer(0.25).timeout
		waited += 0.25
	await tap(KEY_SPACE)
	check("The woodcutter counts the trees nearby", waited < 15.0, waited)
	await shot("woodcutter")
	await tap(KEY_1)

	# Saving and loading
	await tap(KEY_F9)
	check("Loading without a save game reports it", label_with(main, "no saved game yet") != null)
	await tap(KEY_SPACE)
	await tap(KEY_F5)
	check("Saving reports success", label_with(main, "Saved") != null)
	var saved_value := season.value
	var saved_text := date.text
	await tap(KEY_N)
	await click(main, "Set out")
	check("N creates a new world from day 1", date.text != saved_text and season.value < saved_value, date.text)
	await click(main, "Load")
	check("Loading restores world and time", date.text == saved_text and season.value == saved_value, date.text)
	check("The game is paused after loading", button(main, "Pause").button_pressed and not button(main, "1x").button_pressed)
	var views := 0
	for child in main.get_children():
		if child.get_script() != null and child.get_script().resource_path.ends_with("WorldView.cs"): views += 1
	check("Old worlds are removed", views == 1, views)

	finish()
