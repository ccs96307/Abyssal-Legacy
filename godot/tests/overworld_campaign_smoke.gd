extends SceneTree

const CAMP := Vector2i(4, 3)
const SECTOR := Vector2(960, 640)
var grid_origin: Vector2
var capture_dir := OS.get_environment("ABYSSAL_OVERWORLD_CAPTURE")

func _initialize() -> void:
	call_deferred("_run")

func check(condition: bool, message: String) -> bool:
	if condition: return true
	push_error(message)
	quit(1)
	return false

func tick(frames: int = 2) -> void:
	for i in frames: await process_frame

func key(code: Key) -> void:
	var e := InputEventKey.new()
	e.keycode = code
	e.physical_keycode = code
	e.pressed = true
	root.push_input(e, true)
	await tick()

func press(main: Node, id: String) -> bool:
	var button := main.find_child(id, true, false) as BaseButton
	if not check(button != null and button.is_visible_in_tree(), "Missing button: " + id): return false
	button.pressed.emit()
	await tick()
	return true

func snapshot(main: Node) -> Dictionary:
	return main.call("CaptureSnapshot")

func world_state(main: Node) -> Dictionary:
	return JSON.parse_string(snapshot(main)["overworld_state"])

func explore_count(main: Node) -> int:
	return world_state(main)["visited"].count(true)

func capture(name: String) -> void:
	if DisplayServer.get_name() == "headless" or capture_dir.is_empty(): return
	await RenderingServer.frame_post_draw
	DirAccess.make_dir_recursive_absolute(capture_dir)
	root.get_texture().get_image().save_png(capture_dir.path_join("overworld-" + name + ".png"))

func check_camp_road_width(main: Node) -> bool:
	if DisplayServer.get_name() == "headless": return true
	for cell in [CAMP, CAMP + Vector2i.RIGHT]:
		var ground := main.get_node("World/" + region_name(cell) + "/ContinuousGround") as Sprite2D
		var mask := ground.texture.get_image()
		var east_side: bool = cell == CAMP
		for offset in [2, 6, 10, 14]:
			var x: int = mask.get_width() - 1 - offset if east_side else offset
			var road_pixels := 0
			for y in mask.get_height():
				if mask.get_pixel(x, y).r >= .5: road_pixels += 1
			if not check(road_pixels in range(12, 15),
				"Road width left the 48–56 px tolerance beside the camp seam"): return false
	return true

func interact(main: Node, marker_name: String) -> bool:
	var world := main.get_node("World")
	var marker := world.get_node_or_null(marker_name) as Node2D
	if not check(marker != null, "Trail or stair not found: " + marker_name): return false
	var player := world.get_node("Player") as Node2D
	player.position = marker.position
	await tick(3)
	Input.action_press("interact")
	await tick(3)
	Input.action_release("interact")
	await tick(3)
	return true

func region_name(cell: Vector2i) -> String:
	return "OverworldRegion_%d_%d" % [cell.x, cell.y]

func active_cell(main: Node) -> Vector2i:
	return main.get_node("World").get_meta("overworld_cell", Vector2i(-1, -1))

func live_chunk_count(world: Node) -> int:
	var count := 0
	for child in world.get_children():
		if str(child.name).begins_with("OverworldRegion_"): count += 1
	return count

func site_enemies(world: Node, site_id: String) -> Array:
	var result: Array = []
	var prefix := "surface-%s-" % site_id
	for child in world.get_children():
		if str(child.name).begins_with(prefix): result.append(child)
	return result

func surface_road_masks(main: Node) -> Dictionary:
	var result := {}
	for y in range(7):
		for x in range(9):
			result[Vector2i(x, y)] = int(main.call("SurfaceRoadExitMaskForTesting", x, y))
	return result

func validate_surface_roads(main: Node, state: Dictionary, lair: Vector2i, masks: Dictionary) -> bool:
	const DIRECTIONS := [Vector2i.UP, Vector2i.RIGHT, Vector2i.DOWN, Vector2i.LEFT]
	const FLAGS := [1, 2, 4, 8]
	const OPPOSITE := [4, 8, 1, 2]
	var degree_total := 0
	for cell in masks:
		var mask: int = masks[cell]
		for index in range(4):
			if mask & FLAGS[index] == 0: continue
			degree_total += 1
			var neighbor: Vector2i = cell + DIRECTIONS[index]
			if not masks.has(neighbor) or (int(masks[neighbor]) & OPPOSITE[index]) == 0:
				return check(false, "Seeded trail edge did not join matching region exits")
	if not check(int(masks[CAMP]) == 2, "Camp trail should leave only through its east edge"): return false
	if not check(degree_total / 2 <= 35, "Trail graph is too dense to read as a sparse network"): return false
	var pending: Array[Vector2i] = [CAMP]
	var seen := {CAMP: true}
	while not pending.is_empty():
		var cell: Vector2i = pending.pop_front()
		for index in range(4):
			if int(masks[cell]) & FLAGS[index] == 0: continue
			var neighbor: Vector2i = cell + DIRECTIONS[index]
			if seen.has(neighbor): continue
			seen[neighbor] = true
			pending.append(neighbor)
	var targets: Array[Vector2i] = [lair]
	var bandit: Dictionary = state["banditCamp"]
	targets.append(Vector2i(int(bandit["x"]), int(bandit["y"])))
	var camps: Array = state["banditSites"]
	var scales := {}
	var counts := {}
	for site in camps:
		scales[site["scale"]] = true
		counts[site["scale"]] = int(site["headcount"])
		targets.append(Vector2i(int(site["x"]), int(site["y"])))
	if not check(camps.size() == 3 and scales.size() == 3
		and counts.get("small", 0) == 7 and counts.get("medium", 0) == 12
		and counts.get("large", 0) == 18,
		"Bandit sites did not include deterministic 7/12/18 small, medium, and large camps"): return false
	for town in state["towns"]:
		targets.append(Vector2i(int(town["x"]), int(town["y"])))
	for target in targets:
		if not check(seen.has(target), "Trail network did not connect a campaign landmark: " + str(target)): return false
	return true

func validate_bandit_roster(main: Node, site: Dictionary) -> bool:
	var expected := int(site["headcount"])
	var enemies := site_enemies(main.get_node("World"), str(site["id"]))
	if not check(enemies.size() == expected,
		"%s bandit site spawned %d enemies instead of %d" % [site["scale"], enemies.size(), expected]): return false
	var roles := {}
	var active_chunk := chunk(main)
	var hero_anim := main.get_node("World/Player/RpgMakerCharacterAnimator") as RpgMakerCharacterAnimator
	for enemy in enemies:
		var animator := enemy.get_node_or_null("CreatureAnimator") as CreatureAnimationComponent
		if animator != null:
			roles[animator.AssetId] = true
			if animator.AssetId in ["goblin_archer", "goblin_captain"]:
				var body: AnimatedSprite2D = animator.Sprite
				var density: float = animator.TexturePixelsPerUnit
				var definition := CreatureAnimationComponent.FindAssetDefinition(animator.ManifestPath, animator.AssetId)
				var proportion: Array = definition["display_scale"]
				var expected_scale: Vector2 = Vector2(proportion[0], proportion[1]) * hero_anim.NativeScale
				if not check(body != null and density > 1.0
					and (Vector2(animator.CellSize) / density).is_equal_approx(Vector2(128, 128))
					and body.texture_filter == CanvasItem.TEXTURE_FILTER_NEAREST_WITH_MIPMAPS
					and (body.global_scale * density).is_equal_approx(expected_scale),
					"Streamed goblin proportions diverged from the surface hero in the %s camp" % site["scale"]): return false
		if not check(active_chunk.call("IsWalkable", enemy.global_position),
			"Bandit spawn landed outside a walkable tile at " + str(site["scale"])): return false
	return check(roles.size() >= 3, "%s camp did not mix melee, ranged, and heavy roles" % site["scale"])

func capture_bandit_camp(main: Node, scale: String) -> void:
	if capture_dir.is_empty(): return
	var player := main.get_node("World/Player") as Node2D
	var before := player.position
	player.position = chunk(main).position + Vector2(486, 379)
	await tick(3)
	await capture("bandits-" + scale)
	player.position = before
	await tick(3)

func travel(main: Node, destination: Vector2i) -> bool:
	var world := main.get_node("World")
	var start := active_cell(main)
	var direction := destination - start
	if not check(absi(direction.x) + absi(direction.y) == 1, "Test tried a non-adjacent boundary"): return false
	var player := world.get_node("Player") as Node2D
	var camera := player.get_node("Camera2D") as Camera2D
	var original_zoom := camera.zoom
	var entrance := grid_origin + (Vector2(start) + Vector2.ONE * .5) * SECTOR + Vector2(direction) * SECTOR / 2.0
	player.position = entrance - Vector2(direction) * 33.0
	await tick(3)
	var neighbor := world.get_node_or_null(region_name(destination))
	if not check(neighbor != null, "Adjacent sector not loaded before the player walked across: " + str(destination)): return false
	var current := world.get_node(region_name(start))
	var edge_span := Vector2(direction).orthogonal() * (SECTOR.y if direction.x != 0 else SECTOR.x) * .5
	for offset in range(-8, 9):
		var sample := entrance + edge_span * (offset / 8.0)
		if not check(is_equal_approx(current.OceanCoverageAt(sample), neighbor.OceanCoverageAt(sample)),
			"Neighboring chunks disagree on their shared ocean contour"): return false
	var action: String = {
		Vector2i.UP: "move_up", Vector2i.DOWN: "move_down",
		Vector2i.LEFT: "move_left", Vector2i.RIGHT: "move_right",
	}[direction]
	var last := player.position
	var jumped := false
	Input.action_press(action)
	for i in range(36):
		await process_frame
		jumped = jumped or player.position.distance_to(last) > 9.0
		last = player.position
		if active_cell(main) == destination: break
	Input.action_release(action)
	await tick(3)
	return check(active_cell(main) == destination and not jumped
		and world.get_node("Player") == player and camera.zoom == original_zoom
		and world.get_node_or_null(region_name(destination)) == neighbor
		and live_chunk_count(world) <= 9 and not world.has_node("Marker_surface_trail_%d_%d" % [destination.x, destination.y]),
		"Boundary %s → %s failed: at %s (%s), jumped=%s, live=%s" % [start, destination, player.position,
			active_cell(main), jumped, live_chunk_count(world)])

func town_position(main: Node, id: String) -> Vector2i:
	for town in world_state(main)["towns"]:
		if town["id"] == id: return Vector2i(int(town["x"]), int(town["y"]))
	return Vector2i(-1, -1)

func trail_route(main: Node, start: Vector2i, finish: Vector2i) -> bool:
	var passable := {}
	for cell in world_state(main)["cells"]:
		if cell["passable"]: passable[Vector2i(int(cell["x"]), int(cell["y"]))] = true
	var open: Array[Vector2i] = [start]
	var predecessor := {start: start}
	while not open.is_empty():
		var origin: Vector2i = open.pop_front()
		if origin == finish: break
		for direction in [Vector2i.UP, Vector2i.RIGHT, Vector2i.DOWN, Vector2i.LEFT]:
			var neighbor: Vector2i = origin + direction
			if not passable.has(neighbor) or predecessor.has(neighbor): continue
			predecessor[neighbor] = origin
			open.append(neighbor)
	if not check(predecessor.has(finish), "World map did not connect two land sectors"): return false
	var path: Array[Vector2i] = []
	var stop := finish
	while stop != start:
		path.push_front(stop)
		stop = predecessor[stop]
	for cell in path:
		if not await travel(main, cell): return false
	return true

func chunk(main: Node) -> Node2D:
	return main.get_node("World").get_node_or_null(region_name(active_cell(main))) as Node2D

func pixels_keep_fog(panel: Control) -> bool:
	if DisplayServer.get_name() == "headless": return true
	var map := panel.find_child("OverworldMapCanvas", true, false) as Control
	await RenderingServer.frame_post_draw
	var img := root.get_texture().get_image()
	var scale := Vector2(img.get_size()) / root.get_visible_rect().size
	var chart: Rect2 = map.call("GetAtlasRect")
	var origin := map.get_global_rect().position + chart.position
	var sector_size := chart.size / Vector2(9, 7)
	var hidden := img.get_pixelv(Vector2i((origin + Vector2(.25, .25) * sector_size) * scale))
	var camp := img.get_pixelv(Vector2i((origin + Vector2(4.33, 3.73) * sector_size) * scale))
	var edge := img.get_pixelv(Vector2i((origin + Vector2(4.02, 3.73) * sector_size) * scale))
	return check(hidden.v < .16 and camp.v > .27 and edge.v < .19,
		"Player map revealed an unvisited sector, hid the starting camp or drew a hard fog edge")

func has_icon(panel: Node, key: String) -> bool:
	var icon := panel.find_child("Icon_" + key, true, false) as TextureRect
	return icon != null and icon.texture != null and icon.texture_filter == CanvasItem.TEXTURE_FILTER_NEAREST

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 54821
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	root.add_child(main)
	await tick(8)
	main.call("StartLegacySurfaceForTesting", "Map tester")
	await tick(8)
	var main_world := main.get_node("World")
	var dungeon := main_world.get_node("DungeonWorld")
	grid_origin = dungeon.GetSpawnPosition() + Vector2(-456, -360) - Vector2(CAMP) * SECTOR
	if not check(active_cell(main) == CAMP and live_chunk_count(main_world) in range(2, 10),
		"New campaign failed to preload only neighboring sectors"): return

	await key(KEY_M)
	var player_map := main.find_child("PlayerWorldMap", true, false) as Control
	if not check(player_map != null and player_map.get_meta("visible_cells") == 1
		and player_map.get_meta("visible_markers") == 1, "M did not open the camp-only explored map"): return
	if not check(has_icon(player_map, "camp") and has_icon(player_map, "meadow")
		and not has_icon(player_map, "lantern") and not has_icon(player_map, "ember") and not has_icon(player_map, "dragon_lair"),
		"The fogged map is missing pixel art or exposes undiscovered faction banners"): return
	if not await pixels_keep_fog(player_map): return
	await capture("player-fog")
	await key(KEY_M)
	if not check(main.find_child("PlayerWorldMap", true, false) == null and not paused, "M did not close the map"): return

	if not await press(main, "SettingsGear"): return
	if not await press(main, "CatalogTab"): return
	var before := snapshot(main)
	if not await press(main, "DeveloperWorldMapButton"): return
	var developer := main.find_child("DeveloperWorldMap", true, false) as Control
	if not check(developer != null and developer.get_meta("visible_cells") == 63
		and developer.get_meta("visible_markers") >= 8, "Developer map did not include the world"): return
	var terrain_index := developer.find_child("VisibleAreaCatalog", true, false)
	if not check(has_icon(developer, "lantern") and has_icon(developer, "ember")
		and has_icon(terrain_index, "highland") and has_icon(terrain_index, "forest")
		and has_icon(terrain_index, "ocean") and has_icon(developer, "info"),
		"Developer map missing distinct faction, terrain, or cartography art"): return
	var lair: Vector2i = developer.get_meta("dragon_lair_cell", Vector2i(-1, -1))
	if not check(has_icon(developer, "dragon_lair") and lair != CAMP and lair.x >= 0,
		"The developer map omitted the dragon lair"): return
	var initial_road_masks := surface_road_masks(main)
	if not validate_surface_roads(main, world_state(main), lair, initial_road_masks): return
	await capture("developer-full")
	await key(KEY_ESCAPE)
	if not check(paused and snapshot(main)["overworld_state"] == before["overworld_state"]
		and explore_count(main) == 1, "Developer map leaked visibility or changed the world"): return
	await key(KEY_ESCAPE)

	var camp_edge := snapshot(main)
	camp_edge["player_position"] = grid_origin + Vector2(CAMP) * SECTOR + Vector2(910, 320)
	main.call("RestoreSnapshot", camp_edge)
	await tick(8)
	if not check(snapshot(main)["player_position"] == camp_edge["player_position"] and active_cell(main) == CAMP,
		"Reloading near the edge of camp returned the player to its old playable rectangle"): return

	if not await travel(main, Vector2i(5, 3)): return
	if not check_camp_road_width(main): return
	await capture("seam-crossing")
	var flower_region := chunk(main)
	var flower_player := main.get_node("World/Player") as Node2D
	var crossing_position := flower_player.position
	var traversed_flower := false
	for node in get_nodes_in_group("surface_wildflowers"):
		var flower := node as Sprite2D
		if not Rect2(flower_region.position, SECTOR).has_point(flower.position): continue
		var at := flower.position
		if not flower_region.call("IsWalkable", at - Vector2(25, 0)) \
			or not flower_region.call("IsWalkable", at + Vector2(25, 0)): continue
		flower_player.position = at - Vector2(25, 0)
		await tick(3)
		Input.action_press("move_right")
		await tick(36)
		Input.action_release("move_right")
		traversed_flower = flower_player.position.x > at.x + 5
		break
	if not check(traversed_flower, "The player did not walk through the visible wildflowers"): return
	flower_player.position = crossing_position
	await tick(3)
	if not check(explore_count(main) == 2 and chunk(main) != null, "Walking across did not reveal exactly one sector"): return
	var saved_here := snapshot(main)
	main.call("RestoreSnapshot", saved_here)
	await tick(8)
	if not check(chunk(main) != null and explore_count(main) == 2
		and snapshot(main)["player_position"] == saved_here["player_position"]
		and surface_road_masks(main) == initial_road_masks,
		"Sector, position, fog, or deterministic trail network failed to reload"): return
	var legacy := saved_here.duplicate(true)
	var old_cell := Vector2i(5, 3)
	var local := Vector2(40, 320)
	legacy["player_position"] = Vector2(8320, 1024) + Vector2(old_cell) * SECTOR + local
	main.call("RestoreSnapshot", legacy)
	await tick(8)
	var migrated_position: Vector2 = snapshot(main)["player_position"]
	if not check(active_cell(main) == old_cell
		and migrated_position.distance_to(grid_origin + Vector2(old_cell) * SECTOR + local) < 1,
		"Legacy remote coordinates did not land in the original sector"): return
	var old_chunk := chunk(main)
	var settlement := town_position(main, "town-reedhaven")
	if not await trail_route(main, Vector2i(5, 3), settlement): return
	var known := explore_count(main)
	if not check(known >= 3 and chunk(main) != null, "The frontier settlement was not materialized"): return
	await capture("settlement")
	var residents := main.get_node("World").find_children("SurfaceTownResident*", "", false, false)
	var resident: Node2D
	for candidate in residents:
		var at := Vector2i(((candidate.position - grid_origin) / SECTOR).floor())
		if at == settlement: resident = candidate
	if not check(resident != null, "No resident in the streamed settlement"): return
	var npc_body := resident.get_node("Body") as Sprite2D
	var surface_hero := main.get_node("World/Player") as Node2D
	var hero_anim := surface_hero.get_node("RpgMakerCharacterAnimator") as RpgMakerCharacterAnimator
	if not check(npc_body.texture.resource_path.ends_with("/fisher/idle.png")
		and npc_body.scale.is_equal_approx(Vector2.ONE * hero_anim.NativeScale),
		"Reedhaven's fisher does not share the surface hero's native pixel pitch"): return
	surface_hero.global_position = resident.global_position + Vector2(64, 5)
	var camera := surface_hero.get_node("Camera2D") as Camera2D
	camera.reset_smoothing()
	camera.force_update_scroll()
	await tick(8)
	await capture("settlement-cast")

	await key(KEY_M)
	var explored_map := main.find_child("PlayerWorldMap", true, false) as Control
	if not check(explored_map != null and has_icon(explored_map, "lantern") and not has_icon(explored_map, "ember"),
		"The player map did not restrict faction art to discovered settlements"): return
	await capture("player-explored")
	await key(KEY_M)


	if not await trail_route(main, settlement, lair): return
	var lair_chunk := chunk(main)
	var lair_origin := grid_origin + Vector2(lair) * SECTOR
	if not check(lair_chunk != null and lair_chunk.call("IsWalkableCell", Vector2i(6, 8))
		and lair_chunk.call("IsWalkableCell", Vector2i(6, 7)), "The dragon cavern entrance cannot be walked into"): return
	var adventurer := main.get_node("World/Player") as Node2D
	adventurer.position = lair_origin + Vector2(224, 300)
	await tick(3)
	Input.action_press("move_up")
	await tick(36)
	Input.action_release("move_up")
	if not check(adventurer.position.y < lair_origin.y + 256, "Walking did not enter the dragon cavern"): return
	adventurer.position = lair_origin + Vector2(462, 315)
	(adventurer.get_node("Camera2D") as Camera2D).force_update_scroll()
	await tick(5)
	await capture("dragon-lair")
	await key(KEY_M)
	var lair_map := main.find_child("PlayerWorldMap", true, false) as Control
	if not check(lair_map != null and has_icon(lair_map, "dragon_lair"), "Visited dragon lair did not reveal its marker"): return
	await key(KEY_M)

	var shore := Vector2i(1, 3)
	if not await trail_route(main, lair, shore): return
	await tick(4)
	if not check(not is_instance_valid(old_chunk) and live_chunk_count(main.get_node("World")) <= 9,
		"Old terrain remained in memory after leaving its neighborhood"): return
	adventurer = main.get_node("World/Player") as Node2D
	var shore_origin := grid_origin + Vector2(shore) * SECTOR
	adventurer.position = shore_origin + Vector2(340, 320)
	await tick(3)
	Input.action_press("move_left")
	await tick(171)
	Input.action_release("move_left")
	await tick(4)
	if not check(active_cell(main) == shore, "A player walked into the ocean"): return
	await capture("coastline")
	if not capture_dir.is_empty():
		await tick(34)
		await capture("coastline-wave")
	if not await trail_route(main, shore, CAMP): return
	known = explore_count(main)

	var campaign_state := world_state(main)
	var bandit_data: Dictionary = campaign_state["banditCamp"]
	var bandit_cell := Vector2i(int(bandit_data["x"]), int(bandit_data["y"]))
	if not await trail_route(main, CAMP, bandit_cell): return
	var bandit_chunk := chunk(main)
	var bandit_player := main.get_node("World/Player") as Node2D
	var bandit_position := bandit_player.position
	var bandit_kind: String = bandit_chunk.get("Kind")
	var site_records: Array = world_state(main)["banditSites"]
	var primary_site: Dictionary = site_records.filter(func(site): return site["scale"] == "medium")[0]
	if not validate_bandit_roster(main, primary_site): return
	await capture_bandit_camp(main, "medium")
	var secondary_sites: Array = site_records.filter(func(site): return site["scale"] != "medium")
	for site in secondary_sites:
		var site_cell := Vector2i(int(site["x"]), int(site["y"]))
		if not await trail_route(main, bandit_cell, site_cell): return
		if not validate_bandit_roster(main, site): return
		await capture_bandit_camp(main, str(site["scale"]))
		bandit_cell = site_cell
	if not await trail_route(main, bandit_cell, Vector2i(int(bandit_data["x"]), int(bandit_data["y"]))): return
	bandit_chunk = chunk(main)
	bandit_player = main.get_node("World/Player") as Node2D
	bandit_position = bandit_player.position
	bandit_kind = bandit_chunk.get("Kind")
	main.call("DefeatSurfaceEncounterForTesting", "bandit")
	await tick(4)
	var remaining_bandits := 0
	for child in main.get_node("World").get_children():
		if str(child.name).begins_with("surface-%s-" % bandit_data["id"]): remaining_bandits += 1
	if not check(chunk(main) == bandit_chunk and bandit_player.position == bandit_position
		and bandit_chunk.get("Kind") == bandit_kind and remaining_bandits == 0,
		"Clearing the bandit camp replaced the active terrain or displaced the player"): return
	var inward := grid_origin + (Vector2(bandit_cell) + Vector2.ONE * .5) * SECTOR - bandit_position
	var inward_action := ("move_right" if inward.x > 0 else "move_left") if absf(inward.x) > absf(inward.y) else (
		"move_down" if inward.y > 0 else "move_up")
	Input.action_press(inward_action)
	await tick(15)
	Input.action_release(inward_action)
	if not check(bandit_player.position.distance_to(bandit_position) > 4,
		"The player could not move after clearing the bandit camp"): return
	var bandit_victory_save := snapshot(main)
	var legacy_victory_save := bandit_victory_save.duplicate(true)
	var legacy_json: String = legacy_victory_save["overworld_state"]
	var sites_start := legacy_json.find(",\"banditSites\":[")
	if not check(sites_start >= 0, "Current overworld save omitted bandit-site state"): return
	var sites_end := legacy_json.find("]", sites_start)
	legacy_victory_save["overworld_state"] = legacy_json.substr(0, sites_start) + legacy_json.substr(sites_end + 1)
	main.call("RestoreSnapshot", legacy_victory_save)
	await tick(8)
	var migrated_world := world_state(main)
	var migrated_camps: Array = migrated_world["banditSites"]
	var migrated_primary: Dictionary = migrated_camps.filter(func(site): return site["scale"] == "medium")[0]
	if not check(migrated_world["banditCamp"]["defeated"] and migrated_primary["defeated"]
		and migrated_primary["x"] == bandit_data["x"] and migrated_primary["y"] == bandit_data["y"]
		and migrated_primary["id"] == bandit_data["id"]
		and migrated_primary["targetTownId"] == bandit_data["targetTownId"]
		and migrated_camps.size() == 3,
		"Legacy migration failed to preserve the primary camp's position, defeated state, faction target, or ID"): return
	main.call("RestoreSnapshot", bandit_victory_save)
	await tick(8)
	if not check(chunk(main).get("Kind") == bandit_kind
		and main.get_node("World/Player").position == bandit_victory_save["player_position"],
		"Reloading a cleared encounter changed its region terrain or player position"): return
	if not await trail_route(main, bandit_cell, CAMP): return

	campaign_state = world_state(main)
	var beast_data: Dictionary = campaign_state["megabeast"]
	var beast_cell := Vector2i(int(beast_data["x"]), int(beast_data["y"]))
	if not await trail_route(main, CAMP, beast_cell): return
	var beast_chunk := chunk(main)
	var beast_player := main.get_node("World/Player") as Node2D
	beast_player.position = grid_origin + Vector2(beast_cell) * SECTOR + Vector2(120, 320)
	await tick(3)
	var school := beast_chunk.get_node_or_null("LakeSchool")
	if not check(school != null and school.get_child_count() == 3, "Freshwater lake did not have all three fish sizes"): return
	var fresh_cells := 0
	for y in range(20):
		for x in range(30):
			var sample := beast_chunk.global_position + (Vector2(x, y) + Vector2.ONE * .5) * 32
			if beast_chunk.LakeCoverageAt(sample) < .5: continue
			fresh_cells += 1
			if not check(beast_chunk.IsWaterCell(Vector2i(x, y))
				and not beast_chunk.IsWalkable(sample), "A rendered freshwater cell was not solid water"): return
			for angle in range(8):
				if not check(beast_chunk.OceanCoverageAt(sample + Vector2.from_angle(angle * TAU / 8) * 64) < .01,
					"Freshwater does not have a dry land buffer from the sea"): return
	if not check(fresh_cells > 5, "The separated freshwater basin no longer exists"): return
	var fish_positions: Array[Vector2] = []
	var fish_widths: Array[int] = []
	for fish in school.get_children():
		fish_positions.append(fish.position)
		fish_widths.append(fish.texture.get_width())
	if not capture_dir.is_empty():
		var large_fish := school.get_node("LakeFish_large") as Node2D
		for candidate in [Vector2(-128, 0), Vector2(0, -128), Vector2(0, 124), Vector2(128, 0)]:
			var bank: Vector2 = large_fish.global_position + candidate
			if not beast_chunk.IsWalkable(bank): continue
			beast_player.position = bank
			break
		await tick(3)
		await capture("lake-fish")
	await tick(28)
	if not check(fish_widths[0] < fish_widths[1] and fish_widths[1] < fish_widths[2],
		"Freshwater silhouettes did not preserve the three size classes"): return
	for index in range(school.get_child_count()):
		var fish := school.get_child(index) as Node2D
		if not check(fish_positions[index].distance_to(fish.position) > 1.0
			and beast_chunk.IsWaterCell(Vector2i((fish.position / 32.0).floor())), "A fish did not swim within freshwater"): return
	beast_player.position = grid_origin + Vector2(beast_cell) * SECTOR + Vector2(56, 320)
	await tick(3)
	var beast_position := beast_player.position
	for _day in 2: main.call("AdvanceSurfaceDayForTesting")
	await tick(4)
	var migrated_beast: Dictionary = world_state(main)["megabeast"]
	if not check(Vector2i(int(migrated_beast["x"]), int(migrated_beast["y"])) != beast_cell
		and chunk(main) == beast_chunk and beast_player.position == beast_position,
		"A roaming megabeast changed active terrain or displaced the player during migration"): return
	var migrated_cell := Vector2i(int(migrated_beast["x"]), int(migrated_beast["y"]))
	if not await trail_route(main, beast_cell, migrated_cell): return
	var before_beast_defeat := snapshot(main)
	beast_chunk = chunk(main)
	beast_position = beast_player.position
	main.call("DefeatSurfaceEncounterForTesting", "beast")
	await tick(4)
	if not check(not world_state(main)["megabeast"]["alive"] and chunk(main) == beast_chunk
		and beast_player.position == beast_position, "Megabeast defeat changed terrain or displaced the player"): return
	main.call("RestoreSnapshot", before_beast_defeat)
	await tick(8)
	if not await trail_route(main, migrated_cell, CAMP): return
	known = explore_count(main)

	if not await interact(main, "Marker_stair_0"): return
	if not check(snapshot(main)["floor"] == 1, "Eastern stair no longer descends"): return

	for i in range(10):
		var state := snapshot(main)
		state["overworld_seconds"] = 44.995
		main.call("RestoreSnapshot", state)
		await tick(9)
	var evolved := world_state(main)
	var target: Dictionary = evolved["towns"].filter(func(town): return town["id"] == "town-ashcross")[0]
	if not check(evolved["day"] >= 8 and target["isRuined"] and explore_count(main) == known,
		"Time underground failed to ruin the distant town, or revealed the fog"): return
	if not await interact(main, "Marker_recall_1"): return
	if not await trail_route(main, Vector2i(4, 3), town_position(main, "town-ashcross")): return
	if not check(chunk(main) != null, "The ruined town did not load"): return
	var ruined_at := active_cell(main)
	for candidate in main.get_node("World").find_children("SurfaceTownResident*", "", false, false):
		var at := Vector2i(((candidate.position - grid_origin) / SECTOR).floor())
		if not check(at != ruined_at, "The ruined town retained its resident"): return
	await capture("ruined-town")
	if not capture_dir.is_empty():
		var forest := Vector2i(2, 4)
		if not await trail_route(main, ruined_at, forest): return
		main.get_node("World/Player").position = grid_origin + Vector2(forest) * SECTOR + Vector2(480, 343)
		await tick(4)
		await capture("forest")
		await tick(28)
		await capture("forest-wind")
	main.queue_free()
	await tick(2)
	print("PASS: streamed terrain; physical seams; map fog and saves; reachable dragon lair and coast; stable terrain through bandit victory, megabeast migration and defeat, and distant ruin simulation.")
	quit(0)
