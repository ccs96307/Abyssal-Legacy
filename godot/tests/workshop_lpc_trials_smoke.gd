extends SceneTree

const ROLES := ["skeleton_guard", "skeleton_archer", "heavy_knight", "blacksmith", "miner", "farmer", "fisher"]
const DIRECTIONS := ["down", "left", "right", "up"]
const AIM := [Vector2.DOWN, Vector2.LEFT, Vector2.RIGHT, Vector2.UP]
const LPC_ASSETS := "res://Assets/Art/WorkshopLpc/"
const CELL := 192
const ROOM := Rect2(2112, 1536, 960, 576)
var capture_dir := OS.get_environment("ABYSSAL_WORKSHOP_LPC_CAPTURE_DIR")


func _initialize() -> void:
	call_deferred("run")


func check(condition: bool, reason: String) -> bool:
	if condition:
		return true
	push_error(reason)
	quit(1)
	return false


func tick(count: int = 3) -> void:
	for frame in count:
		await process_frame


func capture(name: String) -> void:
	if capture_dir.is_empty() or DisplayServer.get_name() == "headless":
		return
	await tick()
	RenderingServer.force_draw(false)
	DirAccess.make_dir_recursive_absolute(capture_dir)
	root.get_texture().get_image().save_png(capture_dir.path_join(name + ".png"))


func use_settings(main: Node, control_name: String) -> bool:
	(main.find_child("SettingsGear", true, false) as Button).pressed.emit()
	await tick()
	var control := main.find_child(control_name, true, false) as Button
	if not check(control != null and control.is_visible_in_tree(), "Missing settings control " + control_name):
		return false
	control.pressed.emit()
	await tick(6)
	return true


func press_visible_button(main: Node, control_name: String, wait_frames: int = 8) -> bool:
	var control := main.find_child(control_name, true, false) as Button
	if not check(control != null and control.is_visible_in_tree(), "Missing visible button " + control_name):
		return false
	control.pressed.emit()
	await tick(wait_frames)
	return true


func use_station(workshop: Node, station_name: String, wait_frames: int = 6) -> bool:
	var station := workshop.get_node_or_null("World/" + station_name) as Node2D
	if not check(station != null, "Missing interaction point " + station_name):
		return false
	var player := workshop.get_node("World/Player") as Node2D
	player.global_position = station.global_position + Vector2(0, 26)
	await tick()
	Input.action_press("interact")
	await tick(2)
	Input.action_release("interact")
	await tick(wait_frames)
	return true


func mouse_button(player: Node2D, button: MouseButton, pressed: bool, direction: Vector2) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = button
	event.pressed = pressed
	event.position = player.get_global_transform_with_canvas().origin + direction * 65
	if button == MOUSE_BUTTON_RIGHT:
		Input.parse_input_event(event)
	else:
		root.push_input(event, true)


func check_role_atlas(sprite: AnimatedSprite2D, role: String, native_scale: float) -> bool:
	if not check(sprite != null and sprite.is_visible_in_tree() and sprite.texture_filter == CanvasItem.TEXTURE_FILTER_NEAREST
		and sprite.scale.is_equal_approx(Vector2.ONE * native_scale), "Wrong source-pixel scale or filtering for " + role):
		return false
	var frames := sprite.sprite_frames
	var actions := ["idle", "walk", "attack", "dodge"]
	if role in ["skeleton_guard", "heavy_knight"]:
		actions.append_array(["guard", "guardwalk"])
	for action in actions:
		var images: Dictionary = {}
		var rows: Array[PackedByteArray] = []
		for row in DIRECTIONS.size():
			var clip: String = action + "_" + DIRECTIONS[row]
			if not check(frames.has_animation(clip), "Missing " + clip + " for " + role):
				return false
			var frame_count := frames.get_frame_count(clip)
			if not check(frame_count >= 2, "Too few cels for " + role + "/" + clip):
				return false
			var poses: Array[PackedByteArray] = []
			for frame in frame_count:
				var atlas := frames.get_frame_texture(clip, frame) as AtlasTexture
				if not check(atlas != null and atlas.atlas.resource_path.begins_with(LPC_ASSETS + role + "/")
					and atlas.region.size == Vector2(CELL, CELL) and atlas.region.position.y == row * CELL,
					"Wrong unscaled cardinal cel in " + role + "/" + clip):
					return false
				var path := atlas.atlas.resource_path
				if not images.has(path):
					var imported := atlas.atlas.get_image()
					var source := Image.load_from_file(ProjectSettings.globalize_path(path))
					if not check(imported != null and source != null and imported.get_size() == source.get_size(),
						"The imported atlas changed the source resolution " + path):
						return false
					imported.convert(Image.FORMAT_RGBA8)
					source.convert(Image.FORMAT_RGBA8)
					if not check(imported.get_data() == source.get_data(), "The imported atlas changed the source pixels " + path):
						return false
					images[path] = imported
				var image: Image = images[path]
				var pixels := image.get_region(Rect2i(atlas.region))
				if not check(pixels.get_used_rect().has_area(), "Blank cel in " + role + "/" + clip):
					return false
				var data := pixels.get_data()
				if not poses.has(data):
					poses.append(data)
			if not check(poses.size() > 1, "Only one unique pose in " + role + "/" + clip):
				return false
			if not check(not rows.has(poses[0]), "Duplicated facing in " + role + "/" + clip):
				return false
			rows.append(poses[0])
	return true


func check_role_manifest() -> bool:
	var parsed: Variant = JSON.parse_string(FileAccess.get_file_as_string(LPC_ASSETS + "roles.json"))
	if not check(parsed is Dictionary and parsed.has("roles"), "LPC role manifest is missing or malformed"):
		return false
	var manifest_ids: Array[String] = []
	for role in parsed.roles:
		if not check(role is Dictionary and role.has("id") and role.has("behavior"),
			"LPC role manifest entry is missing its id or behavior"):
			return false
		manifest_ids.append(str(role.id))
	return check(manifest_ids == ROLES,
		"LPC trial room roster and QA role roster differ: %s vs %s" % [manifest_ids, ROLES])


func exercise_role(player: Node2D, sprite: AnimatedSprite2D, role: String) -> bool:
	player.position = ROOM.get_center()
	(player.get_node("Camera2D") as Camera2D).force_update_scroll()
	await tick(6)
	for row in DIRECTIONS.size():
		var facing: String = DIRECTIONS[row]
		var move := "move_" + facing
		Input.action_press(move)
		await tick(7)
		Input.action_release(move)
		if not check(sprite.animation == "walk_" + facing, "Movement input did not select " + role + "/" + facing):
			return false
		await tick(4)
		if not check(sprite.animation == "idle_" + facing, "Idle changed facing for " + role + "/" + facing):
			return false
		if facing == "down":
			await capture(role + "-idle")
		var attack_clip := "attack_" + facing
		mouse_button(player, MOUSE_BUTTON_LEFT, true, AIM[row])
		await tick(6)
		mouse_button(player, MOUSE_BUTTON_LEFT, false, AIM[row])
		if not check(sprite.animation == attack_clip, "Left click did not select " + role + "/" + facing):
			return false
		var early_frame := sprite.frame
		await tick(11)
		if not check(sprite.animation != attack_clip or early_frame != sprite.frame,
			"The action animation stalled for " + role + "/" + facing):
			return false
		if facing == "left":
			await capture(role + "-action")
		var seconds := sprite.sprite_frames.get_frame_count(attack_clip) / sprite.sprite_frames.get_animation_speed(attack_clip)
		await tick(maxi(3, ceili(seconds * 60) - 13))
	if role in ["skeleton_guard", "heavy_knight"]:
		mouse_button(player, MOUSE_BUTTON_RIGHT, true, Vector2.UP)
		await tick(10)
		var guarding: bool = player.IsGuarding and str(sprite.animation).begins_with("guard_") and sprite.frame > 0
		await capture(role + "-guard")
		Input.action_press("move_left")
		await tick(6)
		Input.action_release("move_left")
		var walking_guard := str(sprite.animation).begins_with("guardwalk_")
		mouse_button(player, MOUSE_BUTTON_RIGHT, false, Vector2.UP)
		await tick(3)
		if not check(guarding and walking_guard and not player.IsGuarding, "Shield did not raise, walk and lower for " + role):
			return false
	return true


func check_arena(workshop: Node) -> bool:
	if not await use_station(workshop, "WorkshopLpcExit"):
		return false
	if not await use_station(workshop, "WorkshopDoor_giant_rat", 22):
		return false
	var player := workshop.get_node("World/Player") as Node2D
	var sprite := player.get_node_or_null("WorkshopLpcSprite") as AnimatedSprite2D
	var rat := workshop.get_node_or_null("World/WorkshopEnemy-giant_rat") as Node2D
	if not check(rat != null and sprite != null and sprite.is_visible_in_tree() and player.position.x > 2112,
		"The selected archer did not travel to the enemy arena"):
		return false
	# Freeze the target at bow range so a close-range hidden melee hit cannot pass.
	rat.set_physics_process(false)
	rat.global_position = player.global_position + Vector2.UP * 180
	var health := rat.get_node("Health")
	var initial_health: float = health.CurrentHealth
	mouse_button(player, MOUSE_BUTTON_LEFT, true, Vector2.UP)
	await tick(4)
	mouse_button(player, MOUSE_BUTTON_LEFT, false, Vector2.UP)
	await tick(43)
	if not check(workshop.has_node("World/WorkshopLpcArrow"), "The bow animation did not launch a visible shot"):
		return false
	await tick(36)
	return check(not is_instance_valid(rat) or health.CurrentHealth < initial_health, "The skeleton archer did not hit at bow range")


func run() -> void:
	if not check_role_manifest():
		return
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	var persistence := main.get_node("PersistenceBridge")
	persistence.RestoreOnReady = false
	persistence.SaveOnExit = false
	var save_path := ProjectSettings.globalize_path("user://lpc-trials-%d/world.json" % OS.get_process_id())
	persistence.SetSavePathOverride(save_path)
	root.add_child(main)
	await tick()
	# Direct title access should open the role room without starting a campaign
	# or requiring the player to find the test workshop and its LPC gate.
	if not await press_visible_button(main, "TitleLpcTrials", 16):
		return
	var titleWorkshop := main.get_node_or_null("WorkshopSession")
	if not check(titleWorkshop != null and ROOM.has_point((titleWorkshop.get_node("World/Player") as Node2D).position),
		"The title-screen LPC button did not open the trial room directly"):
		return
	if not await use_station(titleWorkshop, "WorkshopLpc_skeleton_guard"):
		return
	if not await use_settings(titleWorkshop, "LeaveWorkshop"):
		return
	if not check(main.get_node_or_null("WorkshopSession") == null and main.get_node_or_null("World") == null
		and main.find_child("TitleScreen", true, false) != null,
		"Leaving title-screen LPC trials started or damaged the campaign/title state"):
		return
	await tick(3)
	main.StartNewWorld("LPC Trials QA")
	await tick(8)
	var original: Dictionary = main.CaptureSnapshot().characters[0].equipment.duplicate()
	var campaign_player := main.get_node("World/Player")
	var campaign_position: Vector2 = (campaign_player as Node2D).global_position
	if not check(persistence.SaveSnapshot(main.CaptureSnapshot()), "Could not write campaign save fixture"):
		return
	var saved_hash := FileAccess.get_sha256(save_path)
	# Direct access from the live campaign should park and restore the same world
	# while leaving its serialized save byte-for-byte unchanged.
	if not await use_settings(main, "EnterLpcTrials"):
		return
	var directWorkshop := main.get_node_or_null("WorkshopSession")
	if not check(directWorkshop != null and ROOM.has_point((directWorkshop.get_node("World/Player") as Node2D).position),
		"The campaign Settings LPC button did not open the trial room directly"):
		return
	if not await use_settings(directWorkshop, "LeaveWorkshop"):
		return
	if not check(main.get_node_or_null("WorkshopSession") == null and main.get_node("World/Player") == campaign_player
		and (campaign_player as Node2D).global_position.is_equal_approx(campaign_position)
		and FileAccess.get_sha256(save_path) == saved_hash,
		"Direct campaign LPC access did not restore the same world position and save"):
		return
	if not await use_settings(main, "EnterWorkshop"):
		return
	var workshop := main.get_node("WorkshopSession")
	if not await use_station(workshop, "WorkshopLpcGate"):
		return
	var player := workshop.get_node("World/Player") as Node2D
	if not check(ROOM.has_point(player.position), "E did not enter the LPC trial room"):
		return
	if not await use_station(workshop, "WorkshopLpcExit"):
		return
	if not await use_settings(workshop, "EnterLpcTrials"):
		return
	player = workshop.get_node("World/Player") as Node2D
	if not check(ROOM.has_point(player.position), "Settings did not open LPC trials"):
		return
	var animator := player.get_node("RpgMakerCharacterAnimator") as RpgMakerCharacterAnimator
	var native_scale: float = animator.NativeScale
	player.position = ROOM.get_center()
	(player.get_node("Camera2D") as Camera2D).force_update_scroll()
	await tick()
	await capture("original")
	for role in ROLES:
		if not await use_station(workshop, "WorkshopLpc_" + role):
			return
		player = workshop.get_node("World/Player") as Node2D
		var sprite := player.get_node_or_null("WorkshopLpcSprite") as AnimatedSprite2D
		if not check_role_atlas(sprite, role, native_scale):
			return
		if not check(not player.get_node("RpgMakerSprite").visible, "Original hero overdraws " + role):
			return
		if not await exercise_role(player, sprite, role):
			return
	if not await use_station(workshop, "WorkshopLpc_original"):
		return
	player = workshop.get_node("World/Player") as Node2D
	var trial := player.get_node_or_null("WorkshopLpcSprite") as AnimatedSprite2D
	if not check(player.get_node("RpgMakerSprite").visible and (trial == null or not trial.visible),
		"The original traveler was not restored by the trial station"):
		return
	if not await use_station(workshop, "WorkshopLpc_skeleton_archer") or not await check_arena(workshop):
		return
	if not await use_settings(workshop, "LeaveWorkshop"):
		return
	if not check(main.get_node_or_null("WorkshopSession") == null and main.get_node("World/Player") == campaign_player
		and campaign_player.get_node_or_null("WorkshopLpcSprite") == null
		and main.CaptureSnapshot().characters[0].equipment == original and FileAccess.get_sha256(save_path) == saved_hash,
		"The trial changed the campaign player, equipment or saved data"):
		return
	print("PASS: title and campaign direct entry, seven LPC roles, original pixels and hero scale, four-facing inputs, guard, ranged arena hit, isolated campaign")
	main.queue_free()
	await tick()
	quit(0)
