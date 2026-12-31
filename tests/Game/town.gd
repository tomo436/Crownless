# Checks the buildings of large towns in the real game: building with wall pieces in a row, wool, chapel, towers and arrows.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/town.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/kingdom.gd"

func _initialize() -> void:
	var main := await start_game()
	await tap(KEY_SPACE)
	check("Without stone there are no walls", button(main, "Wall\n4 stone").disabled)
	await change_save("Supplies are prepared", '"Stock":\\[[^\\]]*\\]', '"Stock":[300,200,0,300,0,300,0,0,0,0,30,0,0,8]')
	await tap(KEY_F9)
	check("Wool is listed", visible_label(main, "Wool 8"))
	await shot("town_menu")
	await tap(KEY_B)
	check("B hides the build menu", not button(main, "Wall\n4 stone").is_visible_in_tree())
	await tap(KEY_B)
	for i in 2: await mouse(MOUSE_BUTTON_WHEEL_DOWN, Vector2(760, 360))
	for text in ["Townhouse\n15 wood, 20 stone", "Chapel\n20 wood, 30 stone", "Watchtower\n10 wood, 20 stone", "Pasture\n15 wood", "Weaver\n15 wood, 5 stone"]:
		check("%s can be built" % text.get_slice("\n", 0), await build_somewhere(main, text) != Vector2.ZERO)

	# The wall stays selected, so that a row can be built with a click each.
	var before := count_walls()
	await click(main, "Wall\n4 stone")
	for distance in 10:
		if await click_row(main, distance): break
	await tap(KEY_ESCAPE)
	await tap(KEY_F5)
	check("Several wall pieces were built in a row", count_walls() - before >= 4, count_walls())
	await shot("town_sites")

	# Everything is finished.
	check("All buildings are finished", finish_buildings())
	await tap(KEY_F9)
	await frames(30)
	await shot("town_built")
	check("The flock grazes", main.find_children("*", "Node2D", true, false).any(func(n): return n.get_script() != null and "Flock" in n.get_script().resource_path))

	# A bear attacks the leader near the tower, but away from the fire, where nobody would be attacked
	await tap(KEY_F5)
	var tower: Dictionary = saved_structures().filter(func(s): return s.Kind == 21)[0]
	var bear := '{"Id":%d,"Kind":1,"Health":130,"WaitTicks":0,"X":%d,"Y":%d,"Path":[],"StepElapsed":0,"StepDuration":0,"TargetId":1,"AttackCooldown":0,"HomeX":%d,"HomeY":%d,"LeavesTick":100000,"IsLeaving":false}'
	var id: int = JSON.parse_string(FileAccess.get_file_as_string(save_path())).Village.NextAnimalId
	var place := Vector2i(tower.X + 1, tower.Y - 5)
	bear = bear % [id, place.x, place.y, place.x, place.y]
	var others: bool = JSON.parse_string(FileAccess.get_file_as_string(save_path())).Village.Animals.size() > 0
	check("The leader stands next to it", edit('("Id":1,"Name":.*?"X":)\\d+,"Y":\\d+', "${1}%d,\"Y\":%d" % [place.x + 3, place.y]))
	check("A bear is added", edit('"NextAnimalId":\\d+,"Animals":\\[', '"NextAnimalId":%d,"Animals":[%s%s' % [id + 1, bear, "," if others else ""]))
	await tap(KEY_F9)
	await tap(KEY_1)
	var arrows: Node = main.find_children("*", "Node2D", true, false).filter(func(n): return n.get_script() != null and "ArrowLayer" in n.get_script().resource_path)[0]
	var has_flown := false
	var end := Time.get_ticks_msec() + 20000
	while Time.get_ticks_msec() < end:
		await process_frame
		if arrows.IsFlying:
			has_flown = true
			await frames(4)
			await shot("town_arrow")
			break
	check("The watchtower shoots at the bear", has_flown)
	await tap(KEY_3)
	var supplies := label_with(main, "Wood ")
	for i in 1500:
		await process_frame
		if clothing(supplies) > 0: break
	check("Wool becomes clothing", clothing(supplies) > 0, supplies.text)
	await tap(KEY_SPACE)
	finish()

func clothing(supplies: Label) -> int:
	return int(supplies.text.get_slice("Clothing ", 1))

func count_walls() -> int:
	return saved_structures().filter(func(s): return s.Kind == 22).size()

func saved_structures() -> Array:
	if not FileAccess.file_exists(save_path()): return []
	return JSON.parse_string(FileAccess.get_file_as_string(save_path())).Village.Structures

func finish_buildings() -> bool:
	var text := FileAccess.get_file_as_string(save_path())
	var changed := text
	for s in saved_structures():
		if s.Kind < 17: continue
		var pattern := RegEx.create_from_string('("Id":%d,"Priority":\\d,"WorkDone":)\\d+' % s.Id)
		changed = pattern.sub(changed, "${1}%d" % build_work(s.Kind))
	FileAccess.open(save_path(), FileAccess.WRITE).store_string(changed)
	return changed != text

# As in StructureInfo.cs: 40 per wood and stone.
func build_work(kind: float) -> int:
	return 40 * {17: 35, 18: 15, 19: 20, 20: 50, 21: 30, 22: 4}[int(kind)]

# Places a building on a free spot in view.
func build_somewhere(main: Node, button_text: String) -> Vector2:
	await click(main, button_text)
	for y in range(200, 600, 34):
		for x in range(500, 960, 34):
			await mouse_move(Vector2(x, y))
			if label_with(main, "Click to build") == null: continue
			await mouse(MOUSE_BUTTON_LEFT, Vector2(x, y))
			return Vector2(x, y)
	await tap(KEY_ESCAPE)
	return Vector2.ZERO

# Four pieces of wall side by side, if there is room.
func click_row(main: Node, row: int) -> bool:
	var step := 2 * TILE * root.get_camera_2d().zoom.x
	for x in range(430, 700, TILE):
		var spots: Array = range(4).map(func(i): return Vector2(x + i * step, 150 + row * 40))
		var free := true
		for spot in spots:
			await mouse_move(spot)
			if label_with(main, "Click to build") == null:
				free = false
				break
		if not free: continue
		for spot in spots: await mouse(MOUSE_BUTTON_LEFT, spot)
		return true
	return false
