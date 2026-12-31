# Checks leader controls and persuasion in the real game with simulated input.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures):
#   godot --path . --script tests/Game/recruiting.gd -- --seed=42 --tick=300 --save=C:/Temp/test2.json
extends "res://tests/Game/game_test.gd"

func _initialize() -> void:
	var main := await start_game()
	var half := root.get_visible_rect().size / 2.0
	var cam: Camera2D = root.get_camera_2d()
	var leader: Sprite2D = sprites(main, "characters/leader")[0]

	# Sending the leader
	var village := cam.position
	var goal := Vector2(half.x + 2 * 64, half.y + 64)
	await click(main, "5x")
	await right_click(goal)
	await create_timer(2.5).timeout
	var world_goal := village + (goal - half) / cam.zoom.x
	check("A right click sends the leader", leader.position.distance_to(world_goal) < 16, leader.position - world_goal)
	await tap(KEY_SPACE)
	var before := cam.position
	mouse_down(MOUSE_BUTTON_RIGHT, half)
	await drag(Vector2(-80, 0))
	mouse_up(MOUSE_BUTTON_RIGHT, half + Vector2(-80, 0))
	await frames(3)
	check("Dragging with the right button only moves the map", cam.position != before and label_with(main, "no way to get there") == null)
	await right_click(goal + Vector2(-1280, -720))

	# Strangers
	check("The first stranger is announced", button_with(main, " left") != null)
	check("Strangers wear a cape", sprites(main, "characters/strangers").size() == 1)
	await mouse(MOUSE_BUTTON_LEFT, button_with(main, " left").get_global_rect().get_center())
	check("Clicking the list shows the stranger", label_with(main, "Wish: still unknown") != null)
	var stranger: Vector2 = sprites(main, "characters/strangers")[0].global_position
	check("The camera jumps to it", cam.position != village and cam.position.distance_to(stranger) < 32, [cam.position, stranger])
	await shot("stranger")
	await mouse(MOUSE_BUTTON_LEFT, button_with(main, "Send leader there").get_global_rect().get_center())
	await tap(KEY_3)
	var waited := 0.0
	while button_with(main, "What do you need?") == null and waited < 15.0:
		await create_timer(0.25).timeout
		waited += 0.25
	check("The conversation begins", waited < 15.0, waited)
	check("The game is paused during the conversation", button(main, "Pause").button_pressed)
	await click(main, "What do you need?")
	var offers := main.find_children("*", "Button", true, false).filter(func(b): return "%)" in b.text and b.is_visible_in_tree())
	check("There are two offers after the question", offers.size() == 2, offers.map(func(b): return b.text))
	await mouse(MOUSE_BUTTON_LEFT, button_with(main, "Share a meal").get_global_rect().get_center())
	check("Sharing works only once", button_with(main, "Share a meal") == null and label_with(main, "Thank you") != null)
	await shot("conversation")
	for i in 2:
		if button_with(main, "Just come with me") == null: break
		await mouse(MOUSE_BUTTON_LEFT, offers[0].get_global_rect().get_center())
	check("The conversation ends with a result", button_with(main, "Farewell") == null
		and (label_with(main, "moves to your village!") != null or label_with(main, "refuses") != null))
	if label_with(main, "moves to your village!") != null:
		check("In the village the cape comes off", sprites(main, "characters/strangers").is_empty() and sprites(main, "characters/villagers").size() == 4)
	check("Time continues afterwards", button(main, "5x").button_pressed)
	await shot("afterwards")
	finish()
