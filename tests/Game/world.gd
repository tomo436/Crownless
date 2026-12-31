# Checks the large world, the overview map and whether the display stays smooth.
# Run in the project folder (briefly opens a window):
#   godot --path . --script tests/Game/world.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/game_test.gd"

const WORLD := 512.0 * 16.0

# Clicks on the open overview map, positions from 0 to 1.
func click_map(main: Node, place: Vector2) -> void:
	var picture := map_picture(main)
	await mouse(MOUSE_BUTTON_LEFT, picture.get_global_rect().position + place * picture.size)

func map_picture(main: Node) -> TextureRect:
	for rect in main.find_children("*", "TextureRect", true, false):
		if rect.size.x == 512.0: return rect
	return null

# Moves the camera and measures the duration of every frame in milliseconds.
func measure(what: String) -> void:
	var times: Array[float] = []
	key(KEY_D, true)
	await frames(10)
	var last := Time.get_ticks_usec()
	var end := last + 1500000
	while last < end:
		await process_frame
		var now := Time.get_ticks_usec()
		times.append((now - last) / 1000.0)
		last = now
	key(KEY_D, false)
	await frames(2)
	times.sort()
	var average: float = times.reduce(func(sum, t): return sum + t, 0.0) / times.size()
	var slow: float = times[times.size() * 95 / 100]
	check(what + " is smooth", slow < 16.7, "average %.1f ms, 95 %% below %.1f ms, slowest %.1f ms" % [average, slow, times[-1]])

func _initialize() -> void:
	var started := Time.get_ticks_msec()
	var main := await start_game()
	var needed := Time.get_ticks_msec() - started
	check("A new world appears quickly", needed < 4000, "%d ms" % needed)
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	var cam: Camera2D = root.get_camera_2d()
	var village := cam.position

	await click(main, "Map")
	check("The button opens the overview map", map_picture(main).is_visible_in_tree())
	await shot("world_map")
	await click(main, "Close")
	check("Close closes it", not map_picture(main).is_visible_in_tree())
	await tap(KEY_K)
	check("Key K opens it again", map_picture(main).is_visible_in_tree())
	await tap(KEY_ESCAPE)
	check("Esc closes it", not map_picture(main).is_visible_in_tree())

	# In world 42 the mountains lie in the west.
	for place in [["snow", Vector2(0.24, 0.22)], ["mountains", Vector2(0.14, 0.45)], ["desert", Vector2(0.85, 0.79)], ["border", Vector2(0.24, 0.62)]]:
		await tap(KEY_K)
		await click_map(main, place[1])
		var error: Vector2 = cam.position - place[1] * WORLD
		check("A click jumps there: " + place[0], error.length() < 20 and not map_picture(main).is_visible_in_tree(), error)
		await shot("world_" + place[0])
	await measure("Mountains and desert up close")
	await mouse(MOUSE_BUTTON_WHEEL_DOWN, Vector2(640, 360), 20)
	await shot("world_far")
	await measure("Largest distance")
	await tap(KEY_3)
	await measure("Largest distance at 5x")
	await tap(KEY_K)
	await measure("Open overview map at 5x")
	await tap(KEY_K)
	await tap(KEY_H)
	check("H jumps back to the village", absf(cam.position.x - village.x) < 700, cam.position - village)
	finish()
