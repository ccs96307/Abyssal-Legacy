extends SceneTree

const LAYERS := ["Terrain", "RoadGraph", "Blocks", "Parcels", "Footprints",
	"Districts", "Entrances", "Collision", "FinalRender", "Massing", "PixelArt"]
var capture_dir := OS.get_environment("ABYSSAL_TOWN_LAB_CAPTURE")

func _initialize() -> void:
	call_deferred("_run")

func check(condition: bool, detail: String) -> bool:
	if condition: return true
	push_error(detail)
	quit(1)
	return false

func tick(frames: int = 3) -> void:
	for _frame in frames: await process_frame

func photograph(name: String) -> void:
	if capture_dir.is_empty() or DisplayServer.get_name() == "headless": return
	DirAccess.make_dir_recursive_absolute(capture_dir)
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(capture_dir.path_join(name + ".png"))

# Test the visible ends (off the anchor tile), not just the center.
func bump_prop(street: Node2D, hero: Node2D, key: String, side: int) -> bool:
	for child in street.get_children():
		if child.get_meta("asset_key", "") != key: continue
		var prop := child as Sprite2D
		var size := prop.texture.get_size() * prop.scale
		var edge := prop.position.x + (size.x if side == 1 else 0.0)
		var depth := 7.5 if key == "civic_lamp" else 0.22 * size.y
		hero.position = Vector2(edge + side * 17.0, prop.position.y - depth)
		var event := InputEventKey.new()
		event.keycode = KEY_A if side == 1 else KEY_D
		event.physical_keycode = KEY_A if side == 1 else KEY_D
		event.pressed = true
		root.push_input(event, true)
		await tick(20)
		event.pressed = false
		root.push_input(event, true)
		var gap := (hero.position.x - edge) * side
		if gap >= 14: continue # This approach had no run-up.
		return check(gap >= 0 and gap <= 10, "%s side %d missed the visual edge by %.1f px" % [key, side, gap])
	return check(false, "No clear approach to " + key)

func use_setting(session: Node, id: String) -> bool:
	var ui := session.get_node("GameUI/UIRoot")
	(ui.get_node("SettingsGear") as Button).pressed.emit()
	await tick()
	var button := ui.find_child(id, true, false) as Button
	if not check(button != null and button.is_visible_in_tree(), "Settings missing " + id): return false
	button.pressed.emit()
	await tick(7)
	return true

func _run() -> void:
	var probe = load("res://tests/TownElevationProbe.cs").new()
	var massing_error: String = probe.Check()
	if not check(massing_error.is_empty(), massing_error): return
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 19371
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	var save_path := "/tmp/abyssal-town-lab-%d/world.json" % OS.get_process_id()
	bridge.SetSavePathOverride(save_path)
	root.add_child(main)
	await tick()
	main.StartNewWorld("Surveyor")
	await tick(6)
	if not check(bridge.SaveSnapshot(main.CaptureSnapshot()), "Could not prepare an ordinary campaign save"): return
	var save_before := FileAccess.get_sha256(save_path)
	if not await use_setting(main, "EnterWorkshop"): return
	var workshop := main.get_node("WorkshopSession")
	var world := workshop.get_node("World")
	var station := world.get_node_or_null("TownLaboratoryStation") as Node2D
	if not check(station != null, "Missing physical workshop station"): return
	var player := world.get_node("Player") as Node2D
	player.global_position = station.global_position + Vector2(0, 32)
	await tick(7)
	Input.action_press("interact")
	await tick(2)
	Input.action_release("interact")
	await tick(3)

	var ui := workshop.get_node("GameUI/UIRoot")
	var lab := ui.get_node_or_null("ProceduralTownLaboratory") as Control
	if not check(lab != null and paused, "E did not open a modal town laboratory"): return
	var map := lab.find_child("TownMap", true, false) as TextureRect
	(lab.find_child("WalkPixelTown", true, false) as Button).pressed.emit()
	await tick(10)
	var walk := lab.get_node_or_null("ProceduralTownArtWalk")
	if not check(walk != null, "Missing walk view for the active seed"): return
	var street := walk.get_node("TownWalkWorld") as Node2D
	var hero := street.get_node("TownAdventurer") as Node2D
	var hero_animator := hero.get_node("TownAnimator") as RpgMakerCharacterAnimator
	var hero_height: float = 48.0 * hero_animator.NativeScale
	var hero_width: float = 30.0 * hero_animator.NativeScale
	var front_dist := INF
	var effects := {}
	for decoration in street.get_children():
		if decoration.has_meta("asset_key") and decoration.material is ShaderMaterial:
			effects[decoration] = decoration.material
	if not check(effects.size() > 0, "No environment effects loaded"): return
	for enabled in [false, true]:
		var toggle := InputEventKey.new()
		toggle.keycode = KEY_V
		toggle.physical_keycode = KEY_V
		toggle.pressed = true
		root.push_input(toggle, true)
		await tick(2)
		for decoration in effects:
			if not check(decoration.material == (effects[decoration] if enabled else null),
				"V must detach or restore every environment material"): return
	var front_door := Vector2.ZERO
	var selected_frontage: Sprite2D
	var door_count := 0
	var ground := street.get_node("RenderedTown") as Sprite2D
	var art_bounds := Rect2(ground.position, ground.texture.get_size())
	for elevation in street.get_children():
		if not elevation.has_meta("portal_height"): continue
		var exterior := elevation as Sprite2D
		var drawn_bounds := Rect2(exterior.position + exterior.get_rect().position, exterior.get_rect().size)
		if not check(art_bounds.encloses(drawn_bounds), "Exterior projects beyond the town art canvas"): return
		door_count += 1
		var ratio := float(elevation.get_meta("portal_height")) / hero_height
		if not check(ratio >= 1.26 and ratio <= 1.55, "A doorway is out of scale with the hero"): return
		if not check(float(elevation.get_meta("portal_width")) > hero_width,
			"A doorway is narrower than the hero's shoulder span"): return
		if not check(elevation.get_meta("portal_faces_route") and elevation.get_meta("portal_facing") == Vector2i.DOWN,
			"Generated portal must open south onto its route"): return
		var portal := elevation.get_meta("portal_position") as Vector2
		var outside := portal + Vector2(0, 14)
		if frontage_obscured(street, outside, hero_height): continue
		var distance := portal.distance_squared_to(hero.position)
		if distance < front_dist:
			front_dist = distance
			front_door = portal
			selected_frontage = elevation
	if not check(street.y_sort_enabled and door_count > 0 and front_dist < INF,
		"Walk view needs depth-sorted buildings with accessible frontage"): return
	var start := hero.position
	for move_key in [KEY_D, KEY_A, KEY_S, KEY_W]:
		var movement := InputEventKey.new()
		movement.keycode = move_key
		movement.physical_keycode = move_key
		movement.pressed = true
		Input.parse_input_event(movement)
		await tick(14)
		movement = InputEventKey.new()
		movement.keycode = move_key
		movement.physical_keycode = move_key
		Input.parse_input_event(movement)
		if hero.position.distance_to(start) > 3.0:
			break
	if not check(hero.position.distance_to(start) > 3.0, "Adventurer could not walk near the plaza"): return
	await photograph("town-walk")
	for asset in ["oak_bench", "civic_lamp", "civic_basin"]:
		for side in [-1, 1]:
			if not await bump_prop(street, hero, asset, side): return
	hero.position = front_door + Vector2(0, 14)
	await tick(40)
	await photograph("town-frontage")
	var enter_building := InputEventKey.new()
	enter_building.keycode = KEY_E
	enter_building.physical_keycode = KEY_E
	enter_building.pressed = true
	root.push_input(enter_building, true)
	await tick(5)
	var interior := street.get_node_or_null("TownInterior") as Node2D
	if not check(interior != null and not selected_frontage.visible, "E failed to reveal the matching town interior"): return
	if not check(interior.get_meta("active_building_id") == selected_frontage.get_meta("building_id")
		and interior.get_meta("floor_cell_count") == selected_frontage.get_meta("floor_area")
		and int(interior.get_meta("floor_cell_count")) >= 25 and int(interior.get_meta("furniture_count")) > 0,
		"The furnished interior does not use the exact exterior footprint"): return
	var floor_tiles: Array = []
	for child in interior.get_children():
		if child is Sprite2D and child.texture is AtlasTexture and child.z_index == -2:
			var floor_scale_matches := is_equal_approx(child.scale.x, 1.0) and is_equal_approx(child.scale.y, 22.0 / 32.0)
			if floor_scale_matches:
				floor_tiles.append(child)
	var projected_floor_grid_ok := floor_tiles.size() == int(interior.get_meta("floor_cell_count"))
	for floor_node in floor_tiles:
		var floor_sprite := floor_node as Sprite2D
		var size: Vector2i = floor_sprite.texture.get_size()
		var projected_size_matches := (
			is_equal_approx(size.x * floor_sprite.scale.x, 32.0)
			and is_equal_approx(size.y * floor_sprite.scale.y, 22.0))
		var projected_origin_matches := (
			is_equal_approx(fposmod(floor_sprite.position.x, 32.0), 0.0)
			and is_equal_approx(fposmod(floor_sprite.position.y, 22.0), 0.0))
		projected_floor_grid_ok = projected_floor_grid_ok and projected_size_matches and projected_origin_matches
	var projected_floor_detail := "floor_count=%d expected=%d" % [floor_tiles.size(), int(interior.get_meta("floor_cell_count"))]
	if not floor_tiles.is_empty():
		var sample_floor := floor_tiles[0] as Sprite2D
		var sample_size: Vector2i = sample_floor.texture.get_size()
		projected_floor_detail += " sample=%s size=%s scale=%s" % [sample_floor.position, sample_size, sample_floor.scale]
	if not check(projected_floor_grid_ok,
		"Playable interior floors lost their projected 32×22 size or shared grid origin: " + projected_floor_detail): return
	if not check((street.get_node("RenderedTown") as Sprite2D).z_index < interior.z_index
		and hero.z_index == selected_frontage.z_index, "Town floor or adventurer depth planes are inconsistent"): return
	await photograph("town-interior")
	root.push_input(enter_building, true)
	await tick(5)
	if not check(street.get_node_or_null("TownInterior") == null and selected_frontage.visible,
		"E failed to return to the street and restore the elevation"): return
	# A clear doorway no longer doubles as the roof cutaway fixture.
	# Find a covered point farther down the alley, then return to its door.
	var cutaway_tested := false
	for entry in street.get_children():
		if not entry.has_meta("portal_facing"): continue
		var threshold: Vector2 = entry.get_meta("portal_position")
		var covered := false
		for offset in [45, 65, 86, 100]:
			hero.position = threshold + Vector2.DOWN * offset
			await tick(3)
			for candidate in street.get_children():
				if not candidate.has_meta("building_id"): continue
				var focus = candidate.material.get_shader_parameter("head_px")
				if focus is Vector2 and focus.x >= 0:
					covered = true
					break
			if covered: break
		if not covered: continue
		await tick(32)
		await photograph("town-alley")
		hero.position = threshold + Vector2.DOWN * 11
		await tick(3)
		root.push_input(enter_building, true)
		await tick(4)
		var alley_interior := street.get_node_or_null("TownInterior")
		if not check(alley_interior != null and alley_interior.get_meta("active_building_id") == entry.get_meta("building_id"),
			"Alley threshold opened the wrong interior"): return
		root.push_input(enter_building, true)
		await tick(3)
		cutaway_tested = true
		break
	if not check(cutaway_tested, "No alley exercised local roof cutaway"): return
	var leave_walk := InputEventKey.new()
	leave_walk.keycode = KEY_ESCAPE
	leave_walk.physical_keycode = KEY_ESCAPE
	leave_walk.pressed = true
	root.push_input(leave_walk, true)
	await tick()
	if not check(lab.get_node_or_null("ProceduralTownArtWalk") == null and paused,
		"Escape did not return to the lab after walking"): return

	var textures := []
	for layer in LAYERS:
		var button := lab.find_child("TownLayer" + layer, true, false) as Button
		if not check(button != null and button.is_visible_in_tree(), "Missing lab layer " + layer): return
		button.pressed.emit()
		await tick()
		if not check(map.texture != null and not map.texture in textures, "Layer didn't render independently: " + layer): return
		textures.append(map.texture)
		if layer == "RoadGraph": await photograph("road-layer")

	var field := lab.find_child("TownSeed", true, false) as LineEdit
	field.text = "1024"
	field.grab_focus()
	var enter := InputEventKey.new()
	enter.keycode = KEY_ENTER
	enter.physical_keycode = KEY_ENTER
	enter.pressed = true
	root.push_input(enter, true)
	await tick(4)
	if not check(field.text == "1024" and not map.texture in textures, "Explicit seed did not regenerate"): return
	(lab.find_child("PreviousTownSeed", true, false) as Button).pressed.emit()
	await tick()
	(lab.find_child("NextTownSeed", true, false) as Button).pressed.emit()
	await tick()
	if not check(field.text == "1024", "Seed browsing did not return to the same seed"): return
	await photograph("town-lab")
	(lab.find_child("ExportTownPlan", true, false) as Button).pressed.emit()
	await tick()
	var art_path := str(lab.get("ExportLastPath"))
	var full_art := Image.load_from_file(art_path)
	if not check(art_path.ends_with("town-1024-art.png") and full_art != null
		and full_art.get_width() >= 2560 and full_art.get_height() >= 64 * 22
		and full_art.get_width() % 32 == 0 and full_art.get_height() % 22 == 0,
		"The full art export does not match the projected 32×22 ground grid"): return
	var art_hash := FileAccess.get_sha256(art_path)
	(lab.find_child("GenerateTown", true, false) as Button).pressed.emit()
	(lab.find_child("ExportTownPlan", true, false) as Button).pressed.emit()
	if not check(art_hash != "" and art_hash == FileAccess.get_sha256(art_path), "Art export changed for the same seed"): return

	(lab.find_child("TownLayerFinalRender", true, false) as Button).pressed.emit()
	(lab.find_child("ExportTownPlan", true, false) as Button).pressed.emit()
	await tick()
	var exported := str(lab.get("ExportLastPath"))
	var image := Image.load_from_file(exported)
	if not check(exported.ends_with("town-1024-full.png") and image != null and image.get_size() == Vector2i(2560, 2048),
		"The complete PNG was not exported at 32 px per grid cell"): return
	var first_hash := FileAccess.get_sha256(exported)
	(lab.find_child("GenerateTown", true, false) as Button).pressed.emit()
	(lab.find_child("ExportTownPlan", true, false) as Button).pressed.emit()
	await tick()
	if not check(first_hash != "" and first_hash == FileAccess.get_sha256(exported), "Same seed exported different pixels"): return

	var reference := lab.find_child("ReferenceStreet", true, false) as Button
	if not check(reference != null, "Missing reference street toggle"): return
	reference.pressed.emit()
	(lab.find_child("TownLayerMassing", true, false) as Button).pressed.emit()
	var massing_region := (map.texture as AtlasTexture).region
	(lab.find_child("ExportTownPlan", true, false) as Button).pressed.emit()
	if not check(str(lab.get("ExportLastPath")).ends_with("reference-1024-massing.png"), "Reference export used the wrong model"): return
	(lab.find_child("TownLayerPixelArt", true, false) as Button).pressed.emit()
	if not check((map.texture as AtlasTexture).region == massing_region, "Massing and art used different framing"): return
	reference.pressed.emit()

	var escape := InputEventKey.new()
	escape.keycode = KEY_ESCAPE
	escape.physical_keycode = KEY_ESCAPE
	escape.pressed = true
	root.push_input(escape, true)
	await tick()
	if not check(ui.get_node_or_null("ProceduralTownLaboratory") == null and not paused,
		"Escape did not return to the workshop"): return
	if not await use_setting(workshop, "OpenTownLaboratory"): return
	lab = ui.get_node("ProceduralTownLaboratory") as Control
	(lab.find_child("LeaveTownLab", true, false) as Button).pressed.emit()
	await tick()
	if not await use_setting(workshop, "LeaveWorkshop"): return
	if not check(main.get_node_or_null("WorkshopSession") == null and FileAccess.get_sha256(save_path) == save_before,
		"Workshop lab changed the campaign autosave"): return
	main.queue_free()
	await tick()
	print("PASS: lab station, nine geometry layers, reference geometry, building massing and pixel art, seed browsing, deterministic PNGs, street movement, furnished footprint entry and exit, workshop return, unchanged campaign save")
	quit(0)

func frontage_obscured(street: Node2D, feet: Vector2, height: float) -> bool:
	for child in street.get_children():
		var sprite := child as Sprite2D
		if sprite == null or sprite.position.y <= feet.y: continue
		var target := sprite.get_rect()
		var ground_point := street.to_global(feet - Vector2(0, 4))
		var shoulder := street.to_global(feet - Vector2(0, height * 0.65))
		if target.has_point(sprite.to_local(ground_point)) or target.has_point(sprite.to_local(shoulder)):
			return true
	return false
