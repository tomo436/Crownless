# Checks switching between English and German in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
# godot --path . --script tests/Game/language.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/game_test.gd"

# The text in the current language, {0} and so on are replaced by the values.
func text(english: String, values := []) -> String:
	return String(TranslationServer.translate(english)).format(values)

func building(kind: String, wood: int) -> String:
	return text(kind) + "\n" + text("{0} wood", [wood])

func _initialize() -> void:
	var main := await start_game()
	check("The game starts in English", label_with(main, "Year 1, Spring, day 1") != null and button(main, "Load") != null)
	await tap(KEY_SPACE)
	await click(main, "Farm\n15 wood")
	await mouse_move(Vector2(640, 300))
	check("The hint is English", label_with(main, "Click to build") != null or label_with(main, "no free space") != null)
	await shot("language_english")

	await click(main, "DE")
	check("The translation is loaded", TranslationServer.get_locale() == "de" and text("Load") != "Load")
	check("A click switches everything to German", label_with(main, text("Year {0}, {1}, day {2} of {3}   (world {4})", [1, text("Spring"), 1, 10, 42])) != null and button(main, text("Load")) != null and button(main, building("Farm", 15)) != null)
	check("No English text is left", label_with(main, "Year") == null and button(main, "Load") == null and label_with(main, "Space: pause") == null)
	check("The game is still paused", button(main, text("Pause")).button_pressed)
	check("Build mode continues", button(main, building("Farm", 15)).button_pressed and (label_with(main, text("Click to build, Esc to cancel")) != null or label_with(main, text("There is no free space here")) != null))
	await tap(KEY_ESCAPE)
	check("There is only one display", main.find_children("*", "CanvasLayer", false, false).size() == 1)

	await tap(KEY_M)
	check("Messages are German", label_with(main, text("Alarm! {0} residents hurry to the fire.", [3])) != null and button(main, text("All-clear")) != null)
	check("Panels are German", button_with(main, text("Squad {0}", [1]) + " (3)") != null and button(main, text("Disband")) != null and button(main, "Disband") == null)
	await shot("language_german")

	await click(main, text("Save"))
	check("Saving works", label_with(main, text("Saved")) != null)
	await click(main, text("Load"))
	check("Loading keeps the language", label_with(main, text("Loaded, the game is paused")) != null and button(main, text("All-clear")) != null)

	var german := text("Load")
	await click(main, "EN")
	check("A click switches back to English", button(main, "Load") != null and button(main, "All-clear") != null and button(main, german) == null)
	check("The selected squad is still shown", button(main, "Disband") != null)
	finish()
