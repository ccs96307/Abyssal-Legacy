extends SceneTree

const MAIN_SCENE := "res://Scenes/Main.tscn"
const SEED := 482915
const TILE := 48

var _save_path := ""

func _toggle_language(main: Node, gear: Button) -> void:
	await _click(gear.get_global_rect().get_center())
	var overlay := main.get_node("GameUI/UIRoot/SettingsOverlay") as Control
	var toggle := overlay.find_child("LanguageToggle", true, false) as Button
	await _click(toggle.get_global_rect().get_center())
	var close := overlay.find_child("CloseSettings", true, false) as Button
	await _click(close.get_global_rect().get_center())

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _check_fps_readout(main: Node, phase: String) -> bool:
	var ui := main.get_node("GameUI/UIRoot") as Control
	var minimap := ui.get_node("FogMinimap") as Control
	var panel := ui.get_node("EngineFpsReadout") as Control
	var value: Label
	if panel != null: value = panel.find_child("EngineFpsLabel", true, false) as Label
	if panel == null or value == null or not panel.visible \
		or not value.text.begins_with("FPS ") or not value.text.trim_prefix("FPS ").is_valid_int():
		_fail("Live engine FPS is missing below the minimap " + phase)
		return false
	var map_rect := minimap.get_global_rect()
	var fps_rect := panel.get_global_rect()
	var screen_rect := ui.get_global_rect()
	if fps_rect.position.y < map_rect.end.y - 1.0 or fps_rect.end.y > screen_rect.end.y - 1.0 \
		or fps_rect.position.x < screen_rect.position.x or fps_rect.end.x > screen_rect.end.x:
		_fail("FPS readout is overlapping the map or clipped by the viewport " + phase)
		return false
	return true

func _capture_depth_view(main: Node, filename: String) -> bool:
	var dir := OS.get_environment("ABYSSAL_DEPTH_CAPTURE_DIR").strip_edges()
	if dir.is_empty() or DisplayServer.get_name() == "headless": return true
	await RenderingServer.frame_post_draw
	DirAccess.make_dir_recursive_absolute(dir)
	return main.get_viewport().get_texture().get_image().save_png(dir.path_join(filename)) == OK

func _new_main(scene: PackedScene) -> Node:
	var main: Node = scene.instantiate()
	main.WorldSeed = SEED
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(_save_path)
	return main

func _run() -> void:
	_save_path = "/tmp/abyssal-camp-visit-%d/world.json" % Time.get_ticks_usec()
	DirAccess.make_dir_recursive_absolute(_save_path.get_base_dir())
	for suffix in ["", ".tmp", ".bak", ".bak.tmp", ".restore.tmp"]:
		var path: String = _save_path + suffix
		if FileAccess.file_exists(path): DirAccess.remove_absolute(path)
	var scene := load(MAIN_SCENE) as PackedScene
	if scene == null:
		_fail("Main scene failed to load")
		return

	# Establish a real normal world and leave a durable Floor 1 snapshot behind.
	var main := _new_main(scene)
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Visit Isolation")
	await process_frame
	if main.CurrentFloor != 0 or not main.HasStarted:
		_fail("Normal world did not start at Floor 0")
		return
	if not _check_fps_readout(main, "on the campaign surface"): return
	if not await _capture_depth_view(main, "surface-hud-local-map.png"):
		_fail("Could not capture the shared surface HUD and local map")
		return
	var normal_hud := main.get_node("GameUI/UIRoot/TopHud") as Control
	if not normal_hud.visible:
		_fail("Regular Floor 0 must show the HP and AP/stamina HUD")
		return
	await physics_frame
	var sign := main.get_node("World/EastTrailSignPost") as StaticBody2D
	var walker := main.get_node("World/Player") as CharacterBody2D
	var approach := Transform2D(0.0, sign.global_position + Vector2(28, -5))
	var impact := KinematicCollision2D.new()
	if not walker.test_move(approach, Vector2(-30, 0), impact) or impact.get_collider() != sign:
		_fail("The camp trail sign post did not block the player")
		return
	var entrance: Node2D = main.get_node("World/Marker_stair_0")
	main.get_node("World/Player").global_position = entrance.global_position
	await process_frame
	main.InteractNearest()
	await process_frame
	if main.CurrentFloor != 1:
		_fail("Normal entrance stair did not reach Floor 1")
		return
	var normal_snapshot: Dictionary = main.CaptureSnapshot()
	var bridge = main.get_node("PersistenceBridge")
	if not bridge.SaveSnapshot(normal_snapshot):
		_fail("Could not save normal Floor 1 world: " + bridge.GetLastError())
		return
	var saved_hash := FileAccess.get_sha256(_save_path)
	var expected_world_id: String = normal_snapshot.world_id
	var expected_seed: int = normal_snapshot.world_seed
	main.queue_free()
	await process_frame

	# A fresh Main instance makes the title buttons follow the actual saved-world route.
	main = _new_main(scene)
	root.add_child(main)
	await process_frame
	var visit := main.find_child("VisitCamp", true, false) as Button
	var continue_button := main.find_child("Continue", true, false) as Button
	if visit == null or continue_button == null or not visit.visible or not continue_button.visible:
		_fail("A usable save must expose both Continue and Visit Camp title actions")
		return
	visit.pressed.emit()
	await process_frame
	if not main.HasStarted or main.CurrentFloor != 0:
		_fail("Visit Camp did not start its isolated entrance preview")
		return
	if not _check_fps_readout(main, "in the isolated preview"): return
	var top_hud := main.get_node("GameUI/UIRoot/TopHud") as Control
	var hp_label := main.find_child("HpLabel", true, false) as Label
	var ap_label := main.find_child("StaminaLabel", true, false) as Label
	var hp_bar := main.find_child("HpBar", true, false) as ProgressBar
	var ap_bar := main.find_child("StaminaBar", true, false) as ProgressBar
	if top_hud == null or not top_hud.visible or hp_label == null or ap_label == null \
		or hp_bar == null or ap_bar == null or not hp_bar.visible or not ap_bar.visible:
		_fail("Camp Visit must show visible HP and AP/stamina bars")
		return
	var xp: ProgressBar = top_hud.find_child("XpBar", true, false)
	var header := top_hud.find_child("Header", true, false) as Control
	var objective := top_hud.find_child("Objective", true, false) as Control
	var hero_label := top_hud.find_child("HeroLevel", true, false) as Label
	if top_hud.size.y < 130.0 or xp == null or not xp.visible \
		or header == null or not header.visible or objective == null or not objective.visible \
		or hero_label == null or hero_label.text.is_empty():
		_fail("Camp HUD should share the complete floor, hero-level, objective, HP, AP and XP frame")
		return
	var gear := main.get_node("GameUI/UIRoot/SettingsGear") as Button
	var starts_chinese := gear.tooltip_text == "設定"
	await _toggle_language(main, gear)
	var toggled_to_english := starts_chinese
	if hp_label.text != ("HP" if toggled_to_english else "HP 生命") \
		or ap_label.text != ("AP" if toggled_to_english else "AP 體力"):
		_fail("Camp vitals labels did not follow the language toggle")
		return
	var health = main.get_node("World/Player/Health")
	health.Restore(44.0, 70.0)
	await process_frame
	if not is_equal_approx(hp_bar.value, 44.0):
		_fail("Camp HP bar did not update live from the health signal")
		return
	Input.action_press("move_right")
	for _frame in range(4): await physics_frame
	var language_after_click := gear.tooltip_text
	_send_key(KEY_SPACE, true)
	for _frame in range(2): await physics_frame
	var roll_sprite := main.get_node("World/Player/RpgMakerSprite") as AnimatedSprite2D
	if roll_sprite.animation != &"dodge_right":
		_fail("Space did not play the bald warrior's roll")
		return
	_send_key(KEY_SPACE, false)
	if gear.tooltip_text != language_after_click or gear.has_focus():
		_fail("Space activated the language toggle after clicking it")
		return
	await _toggle_language(main, gear)
	if hp_label.text != ("HP 生命" if starts_chinese else "HP") \
		or ap_label.text != ("AP 體力" if starts_chinese else "AP"):
		_fail("Camp vitals labels did not restore the original language")
		return
	Input.action_release("move_right")
	await physics_frame
	var stamina_after_roll := ap_bar.value
	if stamina_after_roll >= ap_bar.max_value:
		_fail("Camp AP/stamina bar did not update when a roll spent stamina")
		return
	for _frame in range(110): await physics_frame
	if ap_bar.value <= stamina_after_roll:
		_fail("Camp AP/stamina bar did not update during regeneration")
		return
	var preview_snapshot: Dictionary = main.CaptureSnapshot()
	if preview_snapshot.world_id == expected_world_id or preview_snapshot.floor != 0:
		_fail("Camp preview reused the saved world identity or floor")
		return
	if FileAccess.get_sha256(_save_path) != saved_hash:
		_fail("Starting the camp preview changed the normal world save")
		return

	# Check the bespoke camp topology and its rendered 20x12 ground plate.
	var world: Node = main.get_node("World")
	var dungeon: Node = world.get_node("DungeonWorld")
	var plate := world.get_node_or_null("RidgeMeadow") as TileMapLayer
	if dungeon.GetRoomCount() != 1 or dungeon.GetRoomConnectionCount() != 0:
		_fail("Camp preview must contain one unconnected playable area")
		return
	if plate == null or plate.get_used_cells().size() != 240:
		_fail("Camp preview ground plate must contain exactly 240 atlas tiles")
		return
	var native_scale := 48.0 / 27.0
	var valley := world.get_node_or_null("CampWildlife/FarValley")
	if plate.tile_set.tile_size != Vector2i(27, 27) or not is_equal_approx(plate.scale.x, native_scale) \
		or valley != null:
		_fail("The streamed camp ground has the wrong pixel pitch or still uses a horizon backdrop")
		return
	for prop in ["RidgeTent", "Campfire", "DescentShelter", "TrailPennant", "OldOak",
			"WestSupplies", "SouthFence0", "WesternFlowers/FlowerClump", "DryingLine"]:
		var prop_sprite := world.get_node_or_null(prop) as Sprite2D
		if prop_sprite == null or not is_equal_approx(prop_sprite.scale.x, native_scale):
			_fail("Camp prop does not share the hero's native pixel pitch: " + prop)
			return
	var firepit := world.get_node("Campfire") as Sprite2D
	var flame := world.get_node_or_null("CampfireFlame") as Sprite2D
	if flame == null or flame.hframes != 8 or flame.position != firepit.position \
		or flame.scale != firepit.scale or flame.z_index != firepit.z_index:
		_fail("Campfire should animate over the fixed pit on the same ground plane")
		return
	var first_flame_cel := flame.frame
	await create_timer(0.25).timeout
	if flame.frame == first_flame_cel or firepit.material != null or flame.material != null:
		_fail("Campfire must advance real flame cels over an unwarped pit")
		return
	var pennant := world.get_node("TrailPennant") as Sprite2D
	var pennant_cloth := pennant.get_node_or_null("PennantCloth") as Sprite2D
	var pole := pennant.material as ShaderMaterial
	if pennant_cloth == null or not pennant_cloth.material is ShaderMaterial \
		or not pole or not pole.shader.resource_path.ends_with("TravelerProp.gdshader"):
		_fail("The pennant should only animate its separate cloth layer")
		return

	# The main camp player uses the approved bald warrior on the real combat actor.
	var player: Node2D = world.get_node("Player")
	var hero_sprite := player.get_node_or_null("RpgMakerSprite") as AnimatedSprite2D
	var hero_animator = player.get_node_or_null("RpgMakerCharacterAnimator")
	if hero_sprite == null or hero_animator == null or not hero_sprite.visible \
		or not hero_animator.UseLpcWarrior or hero_sprite.get_node_or_null("EquipmentVisual") != null:
		_fail("Camp did not select the bald warrior or still draws the old weapon attachment")
		return
	var expected_atlases := {
		"idle": "lpc_idle.png", "walk": "lpc_walk.png", "attack": "slash_attack.png",
		"unarmed": "lpc_unarmed_attack.png", "dodge": "lpc_roll.png"
	}
	var native_ratio: float = hero_animator.NativeScale / hero_sprite.scale.y
	for action in expected_atlases:
		for direction in ["down", "left", "right", "up"]:
			var name := "%s_%s" % [action, direction]
			if action == "dodge" and hero_sprite.sprite_frames.get_frame_count(name) != 12:
				_fail("Camp roll is missing cels in " + direction)
				return
			var cel := hero_sprite.sprite_frames.get_frame_texture(name, 0) as AtlasTexture
			if cel == null or not cel.get_size().is_equal_approx(Vector2(128, 128) * native_ratio) \
				or cel.atlas.resource_path.get_file() != expected_atlases[action] \
					or (native_ratio == 1.0 and cel.region.position.y != 128 * ["down", "left", "right", "up"].find(direction)):
				_fail("Camp warrior loaded the wrong sheet or facing for " + name)
				return
	var feet := hero_sprite.position + (hero_sprite.offset + Vector2(0, 32) * native_ratio) * hero_sprite.scale
	if feet.length() > 0.05 or hero_sprite.texture_filter != CanvasItem.TEXTURE_FILTER_NEAREST:
		_fail("Camp warrior sprite origin does not keep its feet on the movement plane")
		return
	# Send a live attack and verify that the atlas switches back to unarmed idle afterward.
	var aim := player.get_global_transform_with_canvas().origin + Vector2(80, 0)
	await _click(aim)
	if hero_sprite.animation != &"attack_right":
		_fail("Live camp attack did not draw the bald warrior's right slash")
		return
	for _frame in range(35): await physics_frame
	if hero_sprite.animation != &"idle_right":
		_fail("Bald warrior kept the sword after the attack ended")
		return
	hero_animator.SetEquipment("", "")
	await _click(player.get_global_transform_with_canvas().origin + Vector2(80, 0))
	if hero_sprite.animation != &"unarmed_right":
		_fail("Bald warrior drew a weapon with an empty weapon slot")
		return
	for _frame in range(35): await physics_frame
	hero_animator.SetEquipment("Rustbound Sword", "")

	# Floor 0 keeps a local surface projection visible; Tab expands and contracts it.
	var minimap: Control = main.get_node("GameUI/UIRoot/FogMinimap")
	if not minimap.visible or minimap.IsOverview:
		_fail("Camp preview should start with its compact local surface map visible")
		return
	await _press_key(KEY_TAB)
	if not minimap.visible or not minimap.IsOverview:
		_fail("Tab did not expand the camp map to the regional overview")
		return
	if not await _capture_depth_view(main, "surface-hud-region-map.png"):
		_fail("Could not capture the surface regional map")
		return
	await _press_key(KEY_TAB)
	if not minimap.visible or minimap.IsOverview:
		_fail("Tab did not return the camp map to its local view")
		return

	# Use the normal mapped WASD input for movement in the isolated camp.
	# QA settings are shared across test runs; begin from a known walking state.
	player.RunMode = false
	var before_move := player.global_position
	var walk_distance := await _measure_travel(player, false)
	player.global_position = before_move
	var sprint_distance := await _measure_travel(player, true)
	player.global_position = before_move
	var release_distance := await _measure_travel(player, false)
	var unit := float(player.get("WorldUnit"))
	if absf(walk_distance / unit - 33.0) > 3.1 or sprint_distance < walk_distance * 1.45 \
		or absf(release_distance - walk_distance) > 0.5:
		_fail("WASD travel did not accelerate while Shift was held and return to walking on release (walk %.1f, run %.1f, released %.1f)" % [walk_distance, sprint_distance, release_distance])
		return

	# Walk the whole east trail from spawn, without jumping to a chunk boundary.
	player.global_position = dungeon.GetSpawnPosition()
	await physics_frame
	var camp_cell: Vector2i = world.get_meta("overworld_cell")
	_send_key(KEY_D, true)
	for _frame in ceili(216 / unit):
		await physics_frame
		if world.get_meta("overworld_cell") != camp_cell: break
	_send_key(KEY_D, false)
	await process_frame
	if world.get_meta("overworld_cell") != camp_cell + Vector2i.RIGHT:
		_fail("Holding D from the camp spawn did not reach the neighboring surface region")
		return
	await _press_key(KEY_M)
	var world_map := main.find_child("PlayerWorldMap", true, false) as Control
	if world_map == null or world_map.get_meta("visible_cells") != 2:
		_fail("Camp preview M did not reveal exactly the starting and entered regions")
		return
	await _press_key(KEY_M)
	if FileAccess.get_sha256(_save_path) != saved_hash:
		_fail("Exploring the surface from camp preview overwrote the campaign save")
		return

	# A physical approach checks the gate footprint and leaves the marker usable.
	var stair: Node2D = world.get_node("Marker_stair_0")
	player.global_position = stair.global_position + Vector2(0, 48)
	await physics_frame
	_send_key(KEY_W, true)
	for _frame in ceili(36 / unit): await physics_frame
	_send_key(KEY_W, false)
	await physics_frame
	if player.global_position.distance_to(stair.global_position) > 55.0 \
		or player.global_position.y < stair.global_position.y - 2.0 - 6.0 * (1.0 - unit):
		_fail("The east stair footprint did not stop the live WASD approach within interaction range")
		return
	player.global_position = stair.global_position + Vector2(0, -18)
	await physics_frame
	if not await _capture_depth_view(main, "camp-east-stair-behind.png"):
		_fail("Could not capture the camp stair occlusion view")
		return
	player.global_position = stair.global_position + Vector2(0, 6)
	await physics_frame
	await _press_action("interact")
	await process_frame
	var title := main.find_child("TitleScreen", true, false) as Control
	if main.HasStarted or title == null or not title.visible:
		_fail("E at the preview stair did not return to the title screen")
		return
	if FileAccess.get_sha256(_save_path) != saved_hash:
		_fail("Leaving the camp preview changed the normal world save")
		return

	# Continue the same campaign through its title button and check the unfinished floor is renewed.
	continue_button = main.find_child("Continue", true, false) as Button
	if continue_button == null or not continue_button.visible:
		_fail("Returning from the camp did not restore the title Continue action")
		return
	continue_button.pressed.emit()
	await process_frame
	var restored: Dictionary = main.CaptureSnapshot()
	if not main.HasStarted or main.CurrentFloor != 1 \
		or restored.world_id != expected_world_id \
		or restored.world_seed != expected_seed \
		or restored.floor != 1:
		_fail("Continue did not restore the same Floor 1 campaign")
		return
	if not main.get_node("World/Player/RpgMakerCharacterAnimator").UseLpcWarrior:
		_fail("Continuing inside the dungeon replaced the LPC hero")
		return
	if not top_hud.visible or not hp_bar.visible or not ap_bar.visible:
		_fail("Continued save must keep the HP and AP/stamina HUD visible")
		return
	if restored.floors["1"].generation != normal_snapshot.floors["1"].generation + 1:
		_fail("Continue did not regenerate the formerly untouched unfinished floor")
		return

	print("PASS: camp preview crossed east from spawn using D, M revealed exactly two regions, campaign save stayed intact, and the stair still returns to title")
	main.queue_free()
	call_deferred("_finish")

func _finish() -> void:
	await process_frame
	await process_frame
	var gc_probe := ManagedGarbageCollectionProbe.new()
	root.add_child(gc_probe)
	gc_probe.CollectAndWaitForFinalizers()
	await process_frame
	gc_probe.CollectAndWaitForFinalizers()
	gc_probe.queue_free()
	await process_frame
	quit(0)

func _click(point: Vector2) -> void:
	for pressed in [true, false]:
		var click := InputEventMouseButton.new()
		click.position = point
		click.button_index = MOUSE_BUTTON_LEFT
		click.pressed = pressed
		root.push_input(click, true)
		await process_frame

func _send_key(keycode: Key, pressed: bool) -> void:
	var event := InputEventKey.new()
	event.keycode = keycode
	event.physical_keycode = keycode
	event.pressed = pressed
	Input.parse_input_event(event)

func _measure_travel(player: Node2D, sprinting: bool) -> float:
	var before := player.global_position
	if sprinting: Input.action_press("sprint")
	else: Input.action_release("sprint")
	_send_key(KEY_SHIFT, sprinting)
	_send_key(KEY_D, true)
	for _frame in range(12): await physics_frame
	var distance := player.global_position.distance_to(before)
	_send_key(KEY_D, false)
	_send_key(KEY_SHIFT, false)
	Input.action_release("sprint")
	await physics_frame
	return distance

func _press_key(keycode: Key) -> void:
	var event := InputEventKey.new()
	event.keycode = keycode
	event.physical_keycode = keycode
	event.pressed = true
	Input.parse_input_event(event)
	await process_frame
	event = InputEventKey.new()
	event.keycode = keycode
	event.physical_keycode = keycode
	event.pressed = false
	Input.parse_input_event(event)
	await process_frame

func _press_action(action: String) -> void:
	Input.action_press(action)
	await process_frame
	Input.action_release(action)
	await process_frame

func _path_cells(world: Node, start_world: Vector2, target_world: Vector2) -> Array[Vector2]:
	var start := Vector2i(int(start_world.x / TILE), int(start_world.y / TILE))
	var goal := Vector2i(int(target_world.x / TILE), int(target_world.y / TILE))
	var queue: Array[Vector2i] = [start]
	var previous := {start: Vector2i(-1, -1)}
	var directions := [Vector2i.RIGHT, Vector2i.LEFT, Vector2i.UP, Vector2i.DOWN]
	var head := 0
	while head < queue.size() and not previous.has(goal):
		var cell: Vector2i = queue[head]
		head += 1
		for direction in directions:
			var next: Vector2i = cell + direction
			if next.x < 0 or next.y < 0 or next.x >= 152 or next.y >= 112 or previous.has(next):
				continue
			if not world.IsWalkable(next):
				continue
			previous[next] = cell
			queue.append(next)
	if not previous.has(goal):
		return []
	var reverse: Array[Vector2i] = []
	var cursor := goal
	while cursor != start:
		reverse.append(cursor)
		cursor = previous[cursor]
	reverse.reverse()
	var points: Array[Vector2] = []
	for cell in reverse:
		points.append(Vector2((cell.x + 0.5) * TILE, (cell.y + 0.5) * TILE))
	points.append(target_world)
	return points

func _walk_to(player: Node2D, world: Node, target: Vector2) -> bool:
	var points := _path_cells(world, player.global_position, target)
	if points.is_empty():
		return false
	for point in points:
		var chunks := 0
		while player.global_position.distance_to(point) > 24.0 and chunks < 100:
			var delta := point - player.global_position
			for action in ["move_left", "move_right", "move_up", "move_down"]: Input.action_release(action)
			if absf(delta.x) > 8.0: Input.action_press("move_right" if delta.x > 0 else "move_left")
			if absf(delta.y) > 8.0: Input.action_press("move_down" if delta.y > 0 else "move_up")
			for _frame in range(8): await physics_frame
			for action in ["move_left", "move_right", "move_up", "move_down"]: Input.action_release(action)
			chunks += 1
		if chunks >= 100 and player.global_position.distance_to(point) > 24.0:
			return false
	return true
