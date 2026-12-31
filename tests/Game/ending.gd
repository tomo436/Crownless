# Checks successor, defeat and new game in the real game with simulated input.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/ending.gd -- --seed=42 --save=C:/Temp/test3.json
extends "res://tests/Game/game_test.gd"

func save_path() -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--save="): return argument.trim_prefix("--save=")
	return ""

# Saves, makes the leader deathly ill in the save game and loads it again.
func doom_leader() -> void:
	await tap(KEY_F5)
	var text := FileAccess.get_file_as_string(save_path())
	var pattern := RegEx.create_from_string("(?s)(\"IsLeader\":\\s*true.*?\"Satiety\":\\s*)[^,]+(.*?\"Health\":\\s*)[^,]+")
	var doomed := pattern.sub(text, "${1}0${2}0.01")
	check("The save game is prepared", doomed != text)
	var file := FileAccess.open(save_path(), FileAccess.WRITE)
	file.store_string(doomed)
	file.close()
	await tap(KEY_F9)

func _initialize() -> void:
	var main := await start_game()
	await tap(KEY_SPACE)
	check("Goals are listed at the edge", label_with(main, "Appoint a successor (") != null and label_with(main, "Survive the first winter") != null)
	check("Supplies show how long they last", label_with(main, "Lasts for: food 22 days, winter fire 0 days") != null)

	# Successor
	var villager: Sprite2D = sprites(main, "characters/villagers_female")[0]
	await mouse(MOUSE_BUTTON_LEFT, root.get_canvas_transform() * (villager.position + Vector2(0, -8)))
	await click(main, "Appoint as successor")
	check("The resident is successor", label_with(main, "(Successor)") != null and button_with(main, "Appoint as successor") == null)
	check("The goal is done", label_with(main, "Appoint a successor (") == null)
	await shot("successor")
	await doom_leader()
	await tap(KEY_1)
	await create_timer(0.5).timeout
	check("The successor takes over", label_with(main, "now leads your village") != null)
	check("They wear the red cape", sprites(main, "characters/leader_female").size() == 1 and sprites(main, "characters").size() == 3)
	await shot("new_leader")
	check("The game goes on", not label_with(main, "Your village is lost").is_visible_in_tree() and button(main, "1x").button_pressed)
	check("A new successor is missing", label_with(main, "Appoint a successor (") != null)

	# Defeat
	await doom_leader()
	var saved := FileAccess.get_file_as_string(save_path())
	await tap(KEY_1)
	await create_timer(0.5).timeout
	check("Without a successor the village is lost", label_with(main, "Your village is lost").is_visible_in_tree())
	check("The summary is correct", label_with(main, "Died: 2") != null and label_with(main, "Most residents: 4") != null)
	check("The cause of death is listed", label_with(main, "Your leader ") != null and label_with(main, "starved to death.\nThere is no successor.") != null)
	await shot("defeat")
	await tap(KEY_SPACE)
	check("Time stays stopped", button(main, "Pause").button_pressed)
	await tap(KEY_F5)
	check("The save game is not overwritten", FileAccess.get_file_as_string(save_path()) == saved and label_with(main, "is not saved") != null)
	await click(main, "Load game")
	check("Loading brings the village back", not label_with(main, "Your village is lost").is_visible_in_tree())
	await tap(KEY_1)
	await create_timer(0.5).timeout
	await click(main, "Start a new world")
	await click(main, "Set out")
	check("The new world runs right away", not label_with(main, "Your village is lost").is_visible_in_tree()
		and button(main, "1x").button_pressed and label_with(main, "Residents: 4") != null)
	finish()
