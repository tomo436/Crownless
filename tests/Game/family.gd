# Checks weddings, children, illness, fire, storm and the choice of a homeland in the real game.
# Run in the project folder (briefly opens a window, --shots=folder saves pictures). The save game is modified:
#   godot --path . --script tests/Game/family.gd -- --seed=42 --save=C:/Temp/test.json
extends "res://tests/Game/kingdom.gd"

func _initialize() -> void:
	var main := await start_game()
	await tap(KEY_SPACE)
	await change_save("Supplies are prepared", '"Stock":\\[[^\\]]*\\]', '"Stock":[125,200,0,300,0,30,0,0,0,0,30,0,0]')
	var people: Array = JSON.parse_string(FileAccess.get_file_as_string(save_path())).Village.Residents
	var partner: Dictionary = people[1]
	check("Everyone is content", edit_all('"Contentment":[\\d.]+', '"Contentment":90'))
	await tap(KEY_F9)

	# Wedding
	check("The list suggests a wedding or a successor", visible_label(main, "Appoint a successor"))
	await select_person(main, partner)
	var panel := panel_of(button(main, "Marry your leader"))
	check("The resident can marry the leader", panel != null and visible_label(panel, "Administration: "))
	await shot("family_partner")
	await click(main, "Marry your leader")
	check("The wedding is announced", visible_label(main, "are married! The whole village celebrates."))
	check("The partner belongs to the family now", visible_label(panel, "Married to ") and visible_label(panel, "(Successor)"))
	check("Nobody can marry twice", not button(main, "Marry your leader").is_visible_in_tree())
	await shot("family_wedding")

	# A child of six years
	await tap(KEY_F5)
	var leader: Dictionary = people.filter(func(p): return p.IsLeader)[0]
	check("A child is added", edit('("Residents":\\[)(\\{.*?\\})', '${1}${2},' + child_of(partner, leader)) and edit('"NextResidentId":5', '"NextResidentId":6'))
	await tap(KEY_F9)
	await select_person(main, {"Name": "Wido"})
	check("The child plays", visible_label(panel, "Plays until the age of 16") and visible_label(panel, "Child of ") and visible_label(panel, "Belongs to the ruling family"))
	check("A child can neither marry nor be appointed", not button(main, "Marry your leader").is_visible_in_tree() and not button(main, "Appoint as successor").is_visible_in_tree())
	await shot("family_child")

	# Illness and fire
	await tap(KEY_F5)
	check("Someone is ill", edit('("Name":"Wido".*?"SickTicks":)0', '${1}900'))
	var hut: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(save_path())).Village.Structures.filter(func(s): return s.Kind == 1)[0]
	check("A hut is burning", edit('("Kind":1,"X":%d,"Y":%d,.*?"Fire":)0' % [hut.X, hut.Y], '${1}85'))
	await tap(KEY_F9)
	check("Illness and fire are listed", button_with(main, "Illness in the village: one person") != null and button_with(main, "Fire: Hut") != null)
	await click(main, "Fire: Hut")
	check("The burning hut is shown", visible_label(main, "On fire! ") and not button_with(main, "Demolish"))
	await frames(20)
	await shot("family_fire")
	await click(main, "Illness in the village: one person")
	check("The patient is shown", visible_label(main, "Is ill, recovers in about 3 days"))
	await tap(KEY_3)
	for i in 1200:
		await process_frame
		if visible_label(main, "The fire is out. Saved: Hut."): break
	check("The residents put out the fire", visible_label(main, "The fire is out. Saved: Hut."))
	await tap(KEY_SPACE)

	# Snowstorm in winter
	await tap(KEY_F5)
	check("A storm is raging", edit('"Tick":\\d+,"Map"', '"Tick":10000,"Map"') and edit('"StormTick":\\d+', '"StormTick":9900'))
	await tap(KEY_F9)
	check("The storm is listed", visible_label(main, "Snowstorm: twice as cold"))
	await frames(150)
	await shot("family_storm")

	# Homeland
	await tap(KEY_N)
	check("The choice of a homeland opens", visible_label(main, "The easiest start"))
	await shot("family_homeland")
	await tap(KEY_ESCAPE)
	check("Esc closes it", not visible_label(main, "The easiest start"))
	for home in ["Desert", "Snow"]:
		await tap(KEY_N)
		await click(main, home)
		await click(main, "Set out")
		await frames(5)
		check("A village in the %s starts" % home, visible_label(main, "Year 1, Spring, day 1") and visible_label(main, "no winter fire needed") == (home == "Desert"))
		await tap(KEY_SPACE)
		await shot("family_" + home.to_lower())
	finish()

func edit_all(pattern: String, replacement: String) -> bool:
	var text := FileAccess.get_file_as_string(save_path())
	var changed := RegEx.create_from_string(pattern).sub(text, replacement, true)
	FileAccess.open(save_path(), FileAccess.WRITE).store_string(changed)
	return changed != text

# Finds the person on the screen by clicking on all of them.
func select_person(main: Node, person: Dictionary) -> void:
	for sprite in main.find_children("*", "CreatureSprite", true, false) + sprites(main, "characters/"):
		if not sprite.is_visible_in_tree(): continue
		await mouse(MOUSE_BUTTON_LEFT, root.get_canvas_transform() * (sprite.global_position + Vector2(0, -6)))
		for label in main.find_children("*", "Label", true, false):
			if label.is_visible_in_tree() and (label.text == person.Name or label.text.begins_with(person.Name + " (")): return
	check("%s is on the screen" % person.Name, false)

func child_of(mother: Dictionary, father: Dictionary) -> String:
	var child := mother.duplicate(true)
	child.merge({"Id": 5, "Name": "Wido", "IsFemale": false, "IsChild": true, "BornTick": -36000, "MotherId": mother.Id, "FatherId": father.Id, "SpouseId": 0, "IsOfRulingFamily": true, "EmployerId": null}, true)
	return RegEx.create_from_string("\\.0(?=[,}\\]])").sub(JSON.stringify(child), "", true)
