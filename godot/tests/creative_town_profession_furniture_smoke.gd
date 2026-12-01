extends "res://tests/creative_town_build_smoke.gd"

const JOBS := [
	["smith_forge", "smith_anvil", "smith_tool_rack"],
	["farmer_grain_bin", "farmer_seed_table", "farmer_drying_rack"],
	["apothecary_bench", "apothecary_cabinet", "apothecary_herb_stand"],
	["cook_range", "cook_prep_table", "cook_dish_rack"],
	["mason_bench", "mason_stone_bin", "mason_tool_stand"],
	["cartographer_desk", "cartographer_map_cabinet", "cartographer_chart_stand"],
]
const WOOD := "oak_boards_east_west"
const PARTIAL := Vector2i(92, 55)
const FORGE := Vector2i(70, 49)
const FINAL_BUDGET := {"wood": 999941, "stone": 999978, "gold": 999998}

func seed_building() -> void:
	var fixtures: Array[Dictionary] = []
	var surfaces: Array[Dictionary] = []
	for y in range(47, 60):
		for x in range(69, 91):
			if y == 59 and x in [79, 80]:
				continue
			if x in [69, 90] or y in [47, 59]:
				fixtures.append({"id": "timber_wall", "x": x, "y": y, "width": 1, "height": 1, "rotation": 0})
			else:
				surfaces.append({"id": WOOD if y < 54 else "weathered_boards_east_west", "x": x, "y": y})
	fixtures.append({"id": "wood_gate", "x": 79, "y": 59, "width": 2, "height": 1, "rotation": 0})
	for x in [76, 83]:
		for y in [48, 49, 50, 55, 56, 57]:
			fixtures.append({"id": "rail_fence", "x": x, "y": y, "width": 1, "height": 1, "rotation": 0})
	surfaces.append({"id": WOOD, "x": PARTIAL.x, "y": PARTIAL.y})
	var file := FileAccess.open(SAVE, FileAccess.WRITE)
	file.store_string(JSON.stringify({"version": 1, "width": 160, "height": 112,
		"fixtures": fixtures, "surfaces": surfaces}))
	file.close()

func focus(town: Node2D, cell: Vector2i) -> void:
	var camera := root.get_camera_2d()
	camera.position = Vector2(80.0, cell.y + 3.5) * 32.0
	camera.force_update_scroll()
	await click(town, cell)

func common_budget(data: Dictionary) -> Dictionary:
	var actual: Dictionary = data.get("budget", {})
	return {"wood": int(actual.get("wood", 0)), "stone": int(actual.get("stone", 0)),
		"gold": int(actual.get("gold", 0))}

func note_capture(town: Node2D, camera: Camera2D) -> void:
	town.set_process(false)
	camera.position = Vector2(80, 53.4) * 32.0
	camera.zoom = Vector2.ONE
	camera.force_update_scroll()
	await capture("profession-furniture-buildings")
	town.set_process(true)

func _run() -> void:
	if not check(not FileAccess.file_exists(SAVE), "Profession furniture smoke requires a fresh profile"): return
	seed_building()
	var initial := snapshot()
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	root.add_child(main)
	await tick(8)
	if not await press(main, "CreativeTownButton"): return
	var town := main.get_node("CreativeTown") as Node2D
	if not await pick(town, "Professions", "smith_forge"): return
	await focus(town, PARTIAL)
	await tick(24)
	if not check(snapshot()["fixtures"].size() == initial["fixtures"].size(),
		"A double-width forge was allowed on a partly floored footprint"): return

	var positions := {}
	for job in range(JOBS.size()):
		var base := Vector2i(70 + (job % 3) * 7, 49 + (job / 3) * 5)
		var offsets := [Vector2i.ZERO, Vector2i(3, 0), Vector2i(2, 2)]
		for index in range(JOBS[job].size()):
			var id: String = JOBS[job][index]
			var at: Vector2i = base + offsets[index]
			positions[id] = at
			if not await press(town, "Asset_" + id): return
			await focus(town, at)
			var sprite := town.get_node_or_null("TownActors/Fixture_%d_%d" % [at.x, at.y]) as Sprite2D
			var button := town.find_child("Asset_" + id, true, false)
			var thumb := button.find_child("AssetThumbnail", true, false) as TextureRect
			if not check(sprite != null and sprite.texture.resource_path.ends_with("/Professions/" + id + ".png")
				and thumb != null and thumb.texture == sprite.texture
				and thumb.stretch_mode == TextureRect.STRETCH_KEEP_CENTERED,
				"Incorrect placement or thumbnail scale for " + id): return

	if not await press(town, "Asset_smith_anvil"): return
	await focus(town, FORGE + Vector2i.RIGHT)
	if not await pick(town, "Garden", "meadow"): return
	await focus(town, FORGE)
	await tick(24)
	var furnished := snapshot()
	if not check(furnished["fixtures"].size() == initial["fixtures"].size() + 18
		and common_budget(furnished) == FINAL_BUDGET,
		"Furniture overlap was accepted or construction costs are incorrect: " + str(furnished["budget"])): return
	var forge_floor: Array = furnished["surfaces"].filter(func(tile): return tile["x"] == FORGE.x and tile["y"] == FORGE.y)
	if not check(forge_floor.size() == 1 and forge_floor[0]["id"] == WOOD,
		"Painting grass removed the completed flooring under a furniture item"): return

	if not await press(town, "Category_Professions"): return
	var scroll := town.find_child("CreativeTownCatalogScroll", true, false) as ScrollContainer
	var dock := town.find_child("CreativeTownDock", true, false) as Control
	if not check(dock.get_global_rect().end.y <= root.get_visible_rect().end.y
		and scroll.get_v_scroll_bar().max_value > scroll.get_v_scroll_bar().page, "Profession cards do not fit the scrollable dock"): return
	scroll.scroll_vertical = 0
	await tick()
	await capture("profession-furniture-catalog")

	var adventurer := town.get_node("TownActors/TownAdventurer") as Node2D
	adventurer.position = (Vector2(FORGE) + Vector2(1.5, 1.75)) * 32.0
	await key(KEY_TAB)
	Input.action_press("move_up")
	await tick(25)
	Input.action_release("move_up")
	if not check(adventurer.position.y >= (FORGE.y + 1) * 32 + 6 and adventurer.position.y <= (FORGE.y + 1) * 32 + 11,
		"Walking crossed the far half of the forge footprint: " + str(adventurer.position)): return
	adventurer.position = Vector2(79.5, 53.0) * 32.0
	await note_capture(town, root.get_camera_2d())

	await key(KEY_ESCAPE)
	if not await press(main, "CreativeTownButton"): return
	town = main.get_node("CreativeTown") as Node2D
	for id in positions:
		var at: Vector2i = positions[id]
		var restored := town.get_node_or_null("TownActors/Fixture_%d_%d" % [at.x, at.y]) as Sprite2D
		if not check(restored != null and restored.texture.resource_path.ends_with("/Professions/" + id + ".png"),
			"Furniture did not reload: " + id): return
	if not check(common_budget(snapshot()) == FINAL_BUDGET, "Budget changed during save/reload"): return
	await key(KEY_X)
	await focus(town, FORGE + Vector2i.RIGHT)
	await tick(24)
	if not check(snapshot()["fixtures"].size() == furnished["fixtures"].size() - 1
		and town.get_node_or_null("TownActors/Fixture_70_49") == null, "Far-cell demolition did not remove the whole forge"): return
	await key(KEY_ESCAPE)
	main.queue_free()
	await tick()
	print("PASS: 18 profession sprites placed with mouse input, floor/overlap/cost guards, multi-cell collision and demolition, and save/reload.")
	quit(0)
