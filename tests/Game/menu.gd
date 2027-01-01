# Checks the main menu, the menu during a game, save slots, automatic saves and settings in the real game.
# Run in the project folder without --seed, so that the main menu opens (--shots=folder saves pictures):
#   godot --path . --script tests/Game/menu.gd -- --save=C:/Temp/test.json
extends "res://tests/Game/game_test.gd"

func path(suffix: String) -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--save="): return argument.trim_prefix("--save=").get_basename() + suffix + ".json"
	return ""

func visible_label(main: Node, text: String) -> bool:
	return main.find_children("*", "Label", true, false).any(func(l): return text in l.text and l.is_visible_in_tree())

func save_button(main: Node, start: String) -> Button:
	for b in main.find_children("*", "Button", true, false):
		if b.text.begins_with(start) and b.is_visible_in_tree(): return b
	return null

func press(b: Button) -> void:
	await mouse(MOUSE_BUTTON_LEFT, b.get_global_rect().get_center())

func _initialize() -> void:
	for suffix in ["", "_auto", "_1", "_2", "_3", "_4", "_5"]: DirAccess.remove_absolute(path(suffix))
	var main := await start_game()

	# Main menu
	check("The game starts with the main menu", visible_label(main, "Crownless") and button_with(main, "New game") != null)
	check("The village behind it shows no displays", not visible_label(main, "Year 1") and button_with(main, "Pause") == null and button_with(main, "Goals") == null)
	check("Without a save there is nothing to continue", button_with(main, "Continue") == null)
	await frames(30)
	await shot("menu_title")
	await tap(KEY_ESCAPE)
	await tap(KEY_F5)
	check("Esc and F5 do nothing here", button_with(main, "New game") != null and not FileAccess.file_exists(path("")))
	await click(main, "Load game")
	check("All slots are empty", save_button(main, "Slot 1: empty").disabled and save_button(main, "Automatic: empty").disabled)
	await tap(KEY_ESCAPE)

	# Settings
	await click(main, "Settings")
	var sliders := main.find_children("*", "HSlider", true, false)
	check("There are two volumes", sliders.size() == 2 and visible_label(main, "60 %"))
	sliders[0].value = 0.25
	await frames(2)
	check("The music gets quieter", visible_label(main, "25 %") and AudioServer.get_bus_index("Music") > 0 and absf(db_to_linear(AudioServer.get_bus_volume_db(AudioServer.get_bus_index("Music"))) - 0.25) < 0.01)
	await shot("menu_settings")
	await press(save_button(main, "Language: English"))
	check("The menu stays open in the new language", save_button(main, "Sprache: Deutsch") != null and button_with(main, "Zurück") != null)
	await shot("menu_settings_german")
	await click(main, text("Day and night: on"))
	check("Nights can be switched off", button(main, text("Day and night: off")) != null)
	await click(main, text("Day and night: off"))
	await press(save_button(main, "Sprache: Deutsch"))
	await click(main, "Back")
	await click(main, "Licences")
	var licenses: TextEdit = main.find_children("*", "TextEdit", true, false)[0]
	check("The licences are complete", "Permission is hereby granted" in licenses.text and "FreeType" in licenses.text and ".NET" in licenses.text, licenses.text.length())
	await shot("menu_licences")
	await click(main, "Back")

	await click(main, "Controls")
	check("The keys are explained", visible_label(main, "Build, village, troops, realm, chronicle"))
	await shot("menu_controls")
	await click(main, "Back")

	# A new game
	await click(main, "New game")
	check("The homeland is asked for", visible_label(main, "The easiest start"))
	await tap(KEY_ESCAPE)
	check("Esc leads back to the menu", not visible_label(main, "The easiest start") and button_with(main, "Settings") != null)
	await click(main, "New game")
	await click(main, "Set out")
	await frames(5)
	check("The game begins", visible_label(main, "Year 1, Spring, day 1") and button_with(main, "Settings") == null)
	await tap(KEY_3)
	await frames(60)

	# Menu during the game
	await tap(KEY_ESCAPE)
	check("Esc opens the menu", button_with(main, "Back to the game") != null and button(main, "Pause").button_pressed)
	await shot("menu_game")
	await tap(KEY_SPACE)
	check("Time stands still while it is open", button(main, "Pause").button_pressed)
	await click(main, "Save game")
	await press(save_button(main, "Slot 2: empty"))
	check("Saving closes the menu and time goes on", FileAccess.file_exists(path("_2")) and visible_label(main, "Saved") and button(main, "5x").button_pressed)
	await click(main, "Menu")
	await click(main, "Save game")
	check("The slot describes the game", save_button(main, "Slot 2: Year 1, Spring") != null)
	await shot("menu_slots")
	await press(save_button(main, "Slot 2: Year 1"))
	check("Overwriting asks first", save_button(main, "Slot 2: click again to overwrite") != null)
	await press(save_button(main, "Slot 2: click again"))
	check("The second click overwrites", button_with(main, "Back to the game") == null)

	# Esc cancels first
	await choose(main, "Hut\n10 wood")
	await tap(KEY_ESCAPE)
	check("Esc only cancels building", not button(main, "Hut\n10 wood").button_pressed and button_with(main, "Back to the game") == null)

	# Leaving saves
	await tap(KEY_ESCAPE)
	await click(main, "Main menu")
	check("Leaving saves automatically", FileAccess.file_exists(path("_auto")) and button_with(main, "Continue") != null)
	await click(main, "Continue")
	check("Continue loads the last game", visible_label(main, "Loaded, the game is paused") and visible_label(main, "Year 1, Spring"))
	DirAccess.remove_absolute(path("_auto"))

	# Damaged file
	FileAccess.open(path("_3"), FileAccess.WRITE).store_string("{}")
	await tap(KEY_ESCAPE)
	await click(main, "Load game")
	check("A damaged save game cannot be chosen", save_button(main, "Slot 3: not readable").disabled)
	await press(save_button(main, "Slot 2: Year 1"))
	check("A slot can be loaded", visible_label(main, "Loaded, the game is paused") and button_with(main, "Load game") == null)

	# Automatic save at the start of a season
	await tap(KEY_F5)
	var text := FileAccess.get_file_as_string(path(""))
	FileAccess.open(path(""), FileAccess.WRITE).store_string(RegEx.create_from_string('"Tick":\\d+,"Map"').sub(text, '"Tick":2995,"Map"'))
	await tap(KEY_F9)
	await tap(KEY_3)
	for i in 300:
		await process_frame
		if FileAccess.file_exists(path("_auto")): break
	check("Every season is saved automatically", FileAccess.file_exists(path("_auto")) and visible_label(main, "Summer"))
	finish()
