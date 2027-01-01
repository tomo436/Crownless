# Shared helpers for the checks in the real game.
extends SceneTree

var fails := 0

func check(what: String, passed: bool, info = "") -> void:
	print(("OK   " if passed else "FAIL ") + what + "  " + str(info))
	if not passed: fails += 1

func frames(count: int) -> void:
	for i in count: await process_frame

func key(code: Key, down: bool) -> void:
	var e := InputEventKey.new()
	e.keycode = code
	e.physical_keycode = code
	e.pressed = down
	Input.parse_input_event(e)

func tap(code: Key) -> void:
	key(code, true)
	key(code, false)
	await frames(3)

func mouse(button: MouseButton, position: Vector2, count := 1) -> void:
	for i in count:
		send_button(button, position, true)
		send_button(button, position, false)
	await frames(3)

func mouse_move(position: Vector2) -> void:
	var e := InputEventMouseMotion.new()
	e.position = position
	e.global_position = position
	Input.parse_input_event(e)
	await frames(3)

func mouse_down(button: MouseButton, position: Vector2) -> void:
	send_button(button, position, true)

func mouse_up(button: MouseButton, position: Vector2) -> void:
	send_button(button, position, false)

func send_button(button: MouseButton, position: Vector2, down: bool) -> void:
	var e := InputEventMouseButton.new()
	e.button_index = button
	e.pressed = down
	e.position = position
	e.global_position = position
	Input.parse_input_event(e)

func drag(relative: Vector2) -> void:
	var e := InputEventMouseMotion.new()
	e.relative = relative
	e.button_mask = MOUSE_BUTTON_MASK_RIGHT
	e.position = Vector2(640, 360)
	Input.parse_input_event(e)
	await frames(2)

func label_with(main: Node, text: String) -> Label:
	for label in main.find_children("*", "Label", true, false):
		if text in label.text: return label
	return null

func button(main: Node, text: String) -> Button:
	for b in main.find_children("*", "Button", true, false):
		if b.text == text: return b
	return null

# Clicks the visible button with exactly this text, several panels have a "Close" for example.
func click(main: Node, text: String) -> void:
	var visible: Array = main.find_children("*", "Button", true, false).filter(
		func(b): return b.text == text and b.is_visible_in_tree())
	await mouse(MOUSE_BUTTON_LEFT, visible[0].get_global_rect().get_center())

# The text in the current language, {0} and so on are replaced by the values.
func text(english: String, values := []) -> String:
	return String(TranslationServer.translate(english)).format(values)

# Switches between English and German in the settings of the menu, whose texts depend on the language.
func switch_language(main: Node) -> void:
	await click(main, text("Menu"))
	await click(main, text("Settings"))
	var language := button_with(main, "Language: English" if TranslationServer.get_locale() == "en" else "Sprache: Deutsch")
	await mouse(MOUSE_BUTTON_LEFT, language.get_global_rect().get_center())
	await click(main, text("Back"))
	await click(main, text("Back to the game"))

# A number or text of the bar at the top: Date, People, Reputation, Food or Heat.
func figure(main: Node, name: String) -> String:
	return main.find_child("Figure_" + name, true, false).text

func residents(main: Node) -> int:
	return int(figure(main, "People").get_slice("/", 0))

# How much of a resource is in storage.
func stock(main: Node, resource: String) -> int:
	return int(main.find_child("Stock_" + resource, true, false).text)

# Opens Build, Village, Troops, Realm or Chronicle if it is not open yet.
func open_tab(main: Node, name: String) -> void:
	var tab: Button = main.find_child("Tab_" + name, true, false)
	if not tab.button_pressed: await mouse(MOUSE_BUTTON_LEFT, tab.get_global_rect().get_center())

func close_tab(main: Node) -> void:
	for tab in main.find_children("Tab_*", "Button", true, false):
		if tab.button_pressed: await mouse(MOUSE_BUTTON_LEFT, tab.get_global_rect().get_center())

# Chooses a building and closes the build menu again, so that it does not cover the place.
func choose(main: Node, building: String) -> void:
	await open_tab(main, "Build")
	for group in ["Homes", "Food", "Crafts", "Trade and defence"]:
		if button(main, building).is_visible_in_tree(): break
		await click(main, text(group))
	await click(main, building)
	await close_tab(main)

func right_click(position: Vector2) -> void:
	await mouse(MOUSE_BUTTON_RIGHT, position)

# Visible button whose text contains the given one.
func button_with(main: Node, text: String) -> Button:
	for b in main.find_children("*", "Button", true, false):
		if text in b.text and b.is_visible_in_tree(): return b
	return null

func sprites(main: Node, sheet: String) -> Array:
	return main.find_children("*", "Sprite2D", true, false).filter(
		func(s): return s.texture != null and s.texture.resource_path.contains(sheet))

# Saves a picture if --shots=folder is given.
func shot(name: String) -> void:
	for argument in OS.get_cmdline_user_args():
		if not argument.begins_with("--shots="): continue
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(argument.trim_prefix("--shots=") + "/" + name + ".png")

func start_game() -> Node:
	var main = load("res://game/Main.tscn").instantiate()
	main.Language = "en"
	root.add_child(main)
	await frames(5)
	return main

func finish() -> void:
	print("Failed: ", fails)
	quit(1 if fails > 0 else 0)
