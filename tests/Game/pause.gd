# Checks in the real game that nothing moves while it is paused: water, trees, clouds, smoke, animals and people.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures):
#   godot --path . --script tests/Game/pause.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/game_test.gd"

func picture() -> Image:
	await RenderingServer.frame_post_draw
	return root.get_texture().get_image()

## Share of the pixels that change within the next two seconds, in percent.
func changes() -> float:
	var before := await picture()
	await create_timer(2.0).timeout
	var after := await picture()
	var count := 0
	var total := 0
	for y in range(0, before.get_height(), 2):
		for x in range(0, before.get_width(), 2):
			total += 1
			if before.get_pixel(x, y) != after.get_pixel(x, y): count += 1
	return 100.0 * count / total

func _initialize() -> void:
	var main := await start_game()
	await mouse_move(Vector2(640, 20))
	await tap(KEY_1)
	for zoom in [1, 2, 2]:
		await mouse(MOUSE_BUTTON_WHEEL_DOWN, Vector2(640, 360), zoom)
		await mouse_move(Vector2(640, 20))
		var zoomed := root.get_camera_2d().zoom.x
		await tap(KEY_1)
		await create_timer(1.5).timeout
		var moving := await changes()
		check("The world lives at zoom %s" % zoomed, moving > 0.0, moving)
		await tap(KEY_SPACE)
		# Messages leave after a while, even during a pause.
		await create_timer(6.0).timeout
		var still := await changes()
		check("Nothing moves during a pause at zoom %s" % zoomed, still == 0.0, still)
	await shot("pause")
	finish()
