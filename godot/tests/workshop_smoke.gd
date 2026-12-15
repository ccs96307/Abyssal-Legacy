extends SceneTree

const DOOR := "WorkshopDoor_"
const PREVIEW := "WorkshopPreview_"
var capture_dir := OS.get_environment("ABYSSAL_WORKSHOP_CAPTURE_DIR")

func _initialize() -> void:
	call_deferred("_run")

func check(condition: bool, message: String) -> bool:
	if condition: return true
	push_error(message)
	quit(1)
	return false

func settle(frames: int = 3) -> void:
	for frame in frames: await process_frame

func photograph(name: String) -> void:
	if capture_dir.is_empty() or DisplayServer.get_name() == "headless": return
	DirAccess.make_dir_recursive_absolute(capture_dir)
	await settle(12)
	await RenderingServer.frame_post_draw
	var shot := root.get_texture().get_image()
	if not shot.is_empty(): shot.save_png(capture_dir.path_join(name + ".png"))

func take_settings_button(main: Node, name: String) -> bool:
	var ui := main.get_node("GameUI/UIRoot")
	(ui.get_node("SettingsGear") as Button).pressed.emit()
	await settle()
	var button := ui.find_child(name, true, false) as Button
	if not check(button != null and button.is_visible_in_tree(), "Settings did not expose " + name): return false
	button.pressed.emit()
	await settle(5)
	return true

func set_language(main: Node, label: String) -> bool:
	var ui := main.get_node("GameUI/UIRoot")
	(ui.get_node("SettingsGear") as Button).pressed.emit()
	await settle()
	var language := ui.find_child("LanguageToggle", true, false) as Button
	if not check(language != null and language.is_visible_in_tree(), "Settings did not expose the language selector"): return false
	if language.text != label:
		language.pressed.emit()
		await settle()
		language = ui.find_child("LanguageToggle", true, false) as Button
	if not check(language.text == label, "The language control did not select " + label): return false
	(ui.find_child("CloseSettings", true, false) as Button).pressed.emit()
	await settle()
	return true

func enter_at(main: Node, station: Node2D, use_input: bool = false) -> void:
	var is_door := String(station.name).begins_with(DOOR)
	main.get_node("World/Player").global_position = station.global_position + Vector2(0, 26)
	await settle()
	if use_input:
		Input.action_press("interact")
		await settle(2)
		Input.action_release("interact")
	else:
		main.InteractNearest()
	await settle(17 if is_door else 4)

func check_profession_gallery(workshop: Node, hall: Node) -> bool:
	var gate := hall.get_node("WorkshopProfessionGate") as Node2D
	await enter_at(workshop, gate, true)
	var hero := hall.get_node("Player") as Node2D
	var court := hall.get_node("WorkshopProfessionRoom") as Node2D
	if not check(hero.position.x > 2112 and hero.position.y > 864 and court != null,
		"Real E input did not enter the profession gallery"): return false
	var professions := ["smith", "farmer", "apothecary", "cook", "mason", "cartographer"]
	var hero_animator := hero.get_node("RpgMakerCharacterAnimator") as RpgMakerCharacterAnimator
	var faces: Array[PackedByteArray] = []
	for id in professions:
		var actor := hall.get_node_or_null("WorkshopProfession_" + id) as Node2D
		if not check(actor != null and not actor.is_in_group("damageable"), "Missing peaceful profession: " + id): return false
		var station := hall.get_node_or_null("WorkshopProfessionStation_" + id) as Sprite2D
		if not check(station != null and station.texture.resource_path.contains("/Professions/" + id + "_"),
			"Missing matching profession furniture: " + id): return false
		var body := actor.get_node("Body") as Sprite2D
		if not check(body.texture.resource_path.ends_with("job_" + id + "_lpc_idle.png")
			and body.hframes == 2 and body.vframes == 4 and body.scale.is_equal_approx(Vector2.ONE * hero_animator.NativeScale)
			and absf(body.position.y + 32.0 * body.scale.y) < .05,
			"Incorrect profession atlas, scale or foot origin: " + id): return false
		var source := Image.load_from_file(ProjectSettings.globalize_path(body.texture.resource_path))
		var imported := body.texture.get_image()
		if not check(source != null and source.get_size() == imported.get_size(),
			"Profession atlas was resized during import: " + id): return false
		source.convert(Image.FORMAT_RGBA8)
		imported.convert(Image.FORMAT_RGBA8)
		if not check(source.get_data() == imported.get_data(),
			"Profession source pixels changed during import: " + id): return false
		var face := body.texture.get_image().get_region(Rect2i(57, 58, 14, 9)).get_data()
		if not check(not faces.has(face), "Duplicated face in profession gallery: " + id): return false
		faces.append(face)
	var model := hall.get_node("WorkshopProfession_smith") as Node2D
	var animated := model.get_node("Body") as Sprite2D
	var home := model.position
	await enter_at(workshop, model, true)
	var directions := {}
	for frame in range(116):
		if animated.texture.resource_path.ends_with("job_smith_lpc_walk.png") and animated.hframes == 9:
			directions[animated.frame_coords.y] = true
		await process_frame
	if not check(directions.size() == 4 and model.position.is_equal_approx(home)
		and animated.texture.resource_path.ends_with("_idle.png"), "Walk preview did not show all directions and reset"): return false
	hero.position = court.position + Vector2(573, 302)
	(hero.get_node("Camera2D") as Camera2D).force_update_scroll()
	if not capture_dir.is_empty():
		await settle(165)
	await photograph("npc-profession-gallery")
	await enter_at(workshop, hall.get_node("WorkshopProfessionExit") as Node2D, true)
	if not check((hall.get_node("Player") as Node2D).position.x < 1920,
		"Profession gallery exit did not return to the test hall"): return false
	return true

func _run() -> void:
	var scene := load("res://Scenes/Main.tscn") as PackedScene
	var main := scene.instantiate()
	main.WorldSeed = 5904289
	var persistence := main.get_node("PersistenceBridge")
	persistence.RestoreOnReady = false
	persistence.SaveOnExit = false
	var save_path := ProjectSettings.globalize_path("user://abyssal-workshop-%d/world.json" % OS.get_process_id())
	persistence.SetSavePathOverride(save_path)
	root.add_child(main)
	await settle()

	if not await take_settings_button(main, "EnterWorkshop"): return
	var test := main.get_node_or_null("WorkshopSession")
	if not check(test != null and test.get_node_or_null("PersistenceBridge") == null,
		"Title access did not open an isolated workshop"): return
	await photograph("combat-hall")
	if not await take_settings_button(test, "LeaveWorkshop"): return
	if not check(main.get_node_or_null("WorkshopSession") == null and not main.HasStarted,
		"Leaving a title-started trial did not restore the title"): return
	if not await set_language(main, "English"): return
	if not await take_settings_button(main, "EnterWorkshop"): return
	test = main.get_node("WorkshopSession")
	if not check(test.get_node("World/WorkshopExhibitSign").text == "Interactive exhibits",
		"The workshop did not inherit the English setting"): return
	if not await take_settings_button(test, "LeaveWorkshop"): return
	if not await set_language(main, "繁體中文"): return

	main.StartNewWorld("Workshop QA")
	await settle()
	var campaign := main.get_node("World")
	var hero := campaign.get_node("Player") as Node2D
	var original_position := hero.global_position
	var saved: Dictionary = main.CaptureSnapshot()
	if not check(persistence.SaveSnapshot(saved), "Could not create the campaign fixture"): return
	var disk_hash := FileAccess.get_sha256(save_path)

	if not await take_settings_button(main, "EnterWorkshop"): return
	test = main.get_node("WorkshopSession")
	if not check(campaign.get_parent() == null and get_nodes_in_group("player").size() == 1,
		"The campaign remained in the trial's combat groups"): return
	var hall := test.get_node("World")
	if not await check_profession_gallery(test, hall): return
	var entries: Array[Node2D] = []
	for child in hall.get_children():
		var id := String(child.name)
		if id.begins_with(DOOR):
			entries.append(child)
			var display := hall.get_node_or_null(PREVIEW + id.trim_prefix(DOOR))
			if not check(display != null and display.has_node("CreatureAnimator") and not display.is_in_group("damageable"),
				"A door has no peaceful live sprite display: " + id): return
	if not check(entries.size() == 33 and get_nodes_in_group("damageable").is_empty(),
		"Unexpected roster, or the display actors can fight"): return

	for door in entries:
		await enter_at(test, door, door == entries[0])
		var tag := String(door.name).trim_prefix(DOOR)
		var enemy := hall.get_node_or_null("WorkshopEnemy-" + tag)
		if not check(enemy != null and get_nodes_in_group("damageable").size() == 1
			and hall.get_node("Player").position.x > 2112, "Door did not start its named encounter: " + tag): return
		var pattern_by_door := {"elite_homing_arrow": "homing_arrow", "elite_explosive_arrow": "explosive_arrow", "elite_arrow_rain": "arrow_rain"}
		if tag in pattern_by_door and not check(enemy.get("EliteArcheryPattern") == pattern_by_door[tag],
			"Elite archer door selected the wrong technique: " + tag): return
		if tag == "giant_rat":
			await photograph("rat-arena")
			var trial_hero := hall.get_node("Player") as Node2D
			var hp := trial_hero.get_node("Health")
			var initial: float = hp.CurrentHealth
			var rat_animator := enemy.get_node("CreatureAnimator") as CreatureAnimationComponent
			var bite_cels: Array[int] = []
			enemy.AttackCommitted.connect(func(_direction: Vector2, pattern: String):
				if pattern == "contact_bite": bite_cels.append(rat_animator.Sprite.frame)
			)
			trial_hero.global_position = enemy.global_position + Vector2(15, 0)
			for frame in 130: await physics_frame
			if not check(hp.CurrentHealth < initial, "The real rat did not attack in its arena"): return
			if not check(not bite_cels.is_empty() and bite_cels.all(func(cel: int): return cel == 3),
				"The contact bite did not begin on its authored impact cel"): return
		if tag == "abyssal_guardian":
			if not check(enemy.get_node("CreatureAnimator").AssetId == "jade_colossus", "Boss used the wrong sprite"): return
			await photograph("guardian-arena")
		await enter_at(test, hall.get_node("WorkshopArenaExit"))
		if not check(get_nodes_in_group("damageable").is_empty()
			and hall.get_node("Player").position.x < 1920, "A duel actor survived return to the hall: " + tag): return

	var chest := hall.get_node_or_null("Workshop_chest") as Node2D
	if not check(chest != null and not chest.IsUsed, "Chest exhibit missing its untouched state"): return
	for prop_name in ["Workshop_chest", "Workshop_objective_cache", "Workshop_event_cache", "Workshop_merchant", "Workshop_bed"]:
		var solid_prop := hall.get_node_or_null(prop_name) as Node2D
		var footprint := solid_prop.get_node_or_null("Footprint") as StaticBody2D if solid_prop != null else null
		if not check(footprint != null, "Solid workshop prop has no footprint: " + prop_name): return
		if not await blocks_footprint(hall, footprint, prop_name): return
	var exhibits := hall.get_children().filter(func(child): return String(child.name).begins_with("Workshop_"))
	if not check(exhibits.size() == 26, "An interactive object family was omitted"): return
	hall.get_node("Player").position = chest.position + Vector2(46, 36)
	await photograph("exhibits")
	await enter_at(test, chest, true)
	var chest_image := chest.get_node("PropArt") as Sprite2D
	if not check(chest.IsUsed and chest_image.frame == 1, "Chest interaction did not produce opened art"): return
	hall.get_node("Player").position = chest.position + Vector2(46, 36)
	await photograph("exhibits-chest-open")

	await enter_at(test, hall.get_node("Workshop_loot"))
	var sample := hall.get_node_or_null("Marker_workshop_sample_buckler") as Node2D
	if not check(sample != null, "The loot display did not produce world pickups"): return
	hall.get_node("Player").position = sample.position
	await settle()
	if not check(is_instance_valid(sample), "Walking over workshop gear picked it up automatically"): return
	await enter_at(test, sample, true)
	if not check(not is_instance_valid(sample) and test.CaptureSnapshot().characters[0].inventory.has("Aegis Buckler"),
		"The workshop loot did not use the campaign pickup path"): return

	var spring := hall.get_node("Workshop_event_spring") as Node2D
	var test_health := hall.get_node("Player/Health")
	test_health.Restore(10.0, test_health.MaxHealth)
	await enter_at(test, spring)
	if not check(spring.IsUsed and test_health.CurrentHealth > 10, "The spring neither reacted nor restored health"): return
	await photograph("spring-spent")
	var flowers := hall.get_node("Workshop_foliage") as Node2D
	if not check(flowers.TryCut(flowers.global_position + Vector2(-20, -9), flowers.global_position + Vector2(20, -9))
		and flowers.IsUsed and not flowers.get_node("PropArt").visible, "A blade hit did not remove the flower tops"): return
	var ambush := hall.get_node("Workshop_event_ambush") as Node2D
	await enter_at(test, ambush)
	if not check(ambush.IsUsed and get_nodes_in_group("damageable").size() == 2, "The ambush did not release its two combatants"): return
	if not await take_settings_button(test, "ResetWorkshop"): return
	hall = test.get_node("World")
	if not check(not hall.get_node("Workshop_chest").IsUsed and get_nodes_in_group("damageable").is_empty(),
		"Reset did not restore exhibit art and remove the ambush"): return

	if not await take_settings_button(test, "LeaveWorkshop"): return
	if not check(main.get_node_or_null("WorkshopSession") == null and main.get_node("World") == campaign
		and campaign.get_node("Player") == hero and hero.global_position.distance_to(original_position) < 1,
		"Workshop did not restore the same campaign actors and position"): return
	var restored: Dictionary = main.CaptureSnapshot()
	for field in ["world_id", "world_seed", "characters", "persistent_markers", "dead_enemy_ids", "floor"]:
		if not check(restored.get(field) == saved.get(field), "Workshop modified live campaign field " + field): return
	if not check(FileAccess.get_sha256(save_path) == disk_hash, "Workshop wrote to the campaign SAVE"): return

	await enter_at(main, campaign.get_node("Marker_stair_0"))
	if not check(main.CurrentFloor == 1, "Could not prepare an active dungeon"): return
	var dungeon_world := main.get_node("World")
	var before_enemies := get_nodes_in_group("damageable")
	if not check(not before_enemies.is_empty(), "Dungeon fixture has no live combatants"): return
	if not await take_settings_button(main, "EnterWorkshop"): return
	test = main.get_node("WorkshopSession")
	if not check(get_nodes_in_group("damageable").is_empty(), "Campaign dungeon enemies leaked into the lobby"): return
	if not await take_settings_button(test, "LeaveWorkshop"): return
	if not check(main.get_node("World") == dungeon_world and get_nodes_in_group("damageable").size() == before_enemies.size()
		and before_enemies[0].is_inside_tree(), "Returning did not restore the same active dungeon"): return
	print("PASS: Settings from title, camp and dungeon; 33 named duels and peaceful previews; 26 props; six professions; four-way walk; live changes, reset, and unchanged campaign/save")
	quit()

func blocks_footprint(world: Node2D, body: StaticBody2D, label: String) -> bool:
	var probe := CharacterBody2D.new()
	probe.collision_layer = 0
	probe.collision_mask = 1
	var shape := CollisionShape2D.new()
	shape.shape = CircleShape2D.new()
	shape.shape.radius = 6
	probe.add_child(shape)
	world.add_child(probe)
	probe.global_position = body.global_position + Vector2.DOWN * 64
	await physics_frame
	var collision := probe.move_and_collide(Vector2.UP * 128)
	var blocked := collision != null and collision.get_collider() == body
	probe.queue_free()
	await process_frame
	return check(blocked, "Walking through " + label + " did not hit its footprint collider")
