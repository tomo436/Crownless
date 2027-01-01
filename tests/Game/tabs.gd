# Checks the tabs at the bottom in the real game: build menu, residents, villages, chronicle and keys.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures):
#   godot --path . --script tests/Game/tabs.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/neighbors.gd"

const TABS := ["Build", "Village", "Troops", "Realm", "Chronicle"]

func open_tabs(main: Node) -> Array:
	return TABS.filter(func(t): return main.find_child("Tab_" + t, true, false).button_pressed)

func _initialize() -> void:
	var main := await start_game()
	await tap(KEY_SPACE)
	check("No window covers the village at first", open_tabs(main).is_empty() and not button(main, "Hut\n10 wood").is_visible_in_tree())
	check("Beginners see what to do next", visible_label(main, "Appoint a successor ("))
	var keys := [KEY_B, KEY_V, KEY_T, KEY_R, KEY_C]
	for i in TABS.size():
		await tap(keys[i])
		check("A key opens only %s" % TABS[i], open_tabs(main) == [TABS[i]], open_tabs(main))
		await shot("tab_" + TABS[i].to_lower())
	await tap(KEY_C)
	check("The same key closes it", open_tabs(main).is_empty())
	await tap(KEY_V)
	await tap(KEY_ESCAPE)
	check("Esc closes it too", open_tabs(main).is_empty() and button_with(main, "Back to the game") == null)

	# Build menu
	await open_tab(main, "Build")
	check("Homes come first", button(main, "Hut\n10 wood").is_visible_in_tree() and not button(main, "Farm\n15 wood").is_visible_in_tree())
	await click(main, "Food")
	check("A click shows another group", not button(main, "Hut\n10 wood").is_visible_in_tree() and button(main, "Farm\n15 wood").is_visible_in_tree())
	for group in ["Homes", "Food", "Crafts", "Trade and defence"]:
		await click(main, group)
		await frames(3)
		var window: Control = button(main, group).get_parent().get_parent().get_parent().get_parent()
		check("%s fits on the screen" % group, root.get_visible_rect().encloses(window.get_global_rect()), window.get_global_rect())

	# Residents
	await open_tab(main, "Village")
	check("Everyone is listed", main.find_children("*", "Button", true, false).filter(func(b): return b.is_visible_in_tree() and b.get_parent().get_script() != null and b.get_parent().get_script().resource_path.ends_with("Pages.cs")).size() == residents(main))
	var leader := button_with(main, "(Leader)")
	await mouse(MOUSE_BUTTON_LEFT, leader.get_global_rect().get_center())
	check("A click shows the person", visible_label(main, "Charisma: "))
	await tap(KEY_ESCAPE)
	check("Esc first closes the details", not visible_label(main, "Charisma: ") and open_tabs(main) == ["Village"])

	# Workplaces
	await click(main, "Workplaces")
	await frames(3)
	var jobs: Array = figure(main, "Work").split(" / ")
	check("The top bar counts filled and all workplaces", jobs.size() == 2 and int(jobs[1]) > 0 and int(jobs[0]) <= int(jobs[1]), jobs)
	check("The tab shows the same number", visible_label(main, "Workplaces: %s   Filled: %s   Free: " % [jobs[1], jobs[0]]))
	check("It no longer lists people", button_with(main, "(Leader)") == null)
	await shot("tab_workplaces")
	await mouse(MOUSE_BUTTON_LEFT, button_with(main, "Builder's Hut").get_global_rect().get_center())
	check("A click shows such a building", visible_label(main, "Workers: "))
	await tap(KEY_ESCAPE)
	await click(main, "People")
	check("And back to the people", button_with(main, "(Leader)") != null)

	# Villages
	await open_tab(main, "Realm")
	var village: Dictionary = (await saved_neighbors(main))[0]
	await mouse(MOUSE_BUTTON_LEFT, button_with(main, village.Name + ", ").get_global_rect().get_center())
	check("A click shows the village", visible_label(main, "Relationship with you: "))
	await tap(KEY_ESCAPE)

	# Chronicle
	await open_tab(main, "Chronicle")
	check("It is empty at first", visible_label(main, "Nothing has happened yet."))
	await tap(KEY_3)
	var waited := 0.0
	while visible_label(main, "Nothing has happened yet.") and waited < 30.0:
		await create_timer(0.25).timeout
		waited += 0.25
	check("It remembers what was reported", waited < 30.0, waited)
	await shot("tab_chronicle_filled")
	finish()

func saved_neighbors(main: Node) -> Array:
	await tap(KEY_F5)
	return load_save().Village.Neighbors
