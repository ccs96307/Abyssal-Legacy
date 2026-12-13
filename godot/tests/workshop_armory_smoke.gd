extends SceneTree

const OUTFIT := {
	"head": "LarkspurCap", "chest": "ChitinMail", "hands": "WayfarerGloves",
	"feet": "TrailBoots", "offhand": "AegisBuckler"
}
const DIRECTIONS := [Vector2.DOWN, Vector2.LEFT, Vector2.RIGHT, Vector2.UP]
const FACING_NAMES := ["down", "left", "right", "up"]

func _initialize() -> void:
	call_deferred("_run")

func check(ok: bool, reason: String) -> bool:
	if ok: return true
	push_error(reason)
	quit(1)
	return false

func tick(count: int = 3) -> void:
	for frame in count: await process_frame

func press(node: Node, label: String) -> bool:
	var button := node.find_child(label, true, false) as Button
	if not check(button != null and button.is_visible_in_tree(), "Missing visible armory control " + label): return false
	button.pressed.emit()
	await tick()
	return true

func guard(pressed: bool) -> void:
	var button := InputEventMouseButton.new()
	button.button_index = MOUSE_BUTTON_RIGHT
	button.pressed = pressed
	Input.parse_input_event(button)
	await tick(15)

func capture(name: String) -> void:
	var folder := OS.get_environment("ABYSSAL_ARMORY_CAPTURE_DIR")
	if folder.is_empty() or DisplayServer.get_name() == "headless": return
	await RenderingServer.frame_post_draw
	DirAccess.make_dir_recursive_absolute(folder)
	root.get_texture().get_image().save_png(folder.path_join(name + ".png"))

func gear(main: Node) -> Dictionary:
	return main.CaptureSnapshot().characters[0].equipment

func pose_matches(sprite: AnimatedSprite2D, action: String, row: int) -> bool:
	if not str(sprite.animation).begins_with(action + "_"): return false
	for slot in OUTFIT:
		var attachment := sprite.get_node("Wardrobe_" + slot) as Sprite2D
		if not attachment.visible or attachment.region_rect.position != Vector2(sprite.frame * 128, row * 128):
			return false
	var back := sprite.get_node_or_null("Wardrobe_offhand_back") as Sprite2D
	if back == null or not back.visible or not back.show_behind_parent \
			or back.region_rect != (sprite.get_node("Wardrobe_offhand") as Sprite2D).region_rect:
		return false
	return true

func shield_covers_facing(sprite: AnimatedSprite2D, row: int) -> bool:
	if row == 0 or row == 3: return true
	var layer_name := "Wardrobe_offhand_back" if row == 1 else "Wardrobe_offhand"
	var layer := sprite.get_node(layer_name) as Sprite2D
	var footprint := layer.texture.get_image().get_region(Rect2i(layer.region_rect)).get_used_rect()
	if not footprint.has_area(): return false
	return footprint.get_center().x < 58 if row == 1 else footprint.get_center().x > 70

func gear_pixel_opaque(layer: Sprite2D, x: int, y: int) -> bool:
	var image := layer.texture.get_image().get_region(Rect2i(layer.region_rect))
	return image.get_pixel(x, y).a > 0.5

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var persistence := main.get_node("PersistenceBridge")
	persistence.RestoreOnReady = false
	persistence.SaveOnExit = false
	var path := ProjectSettings.globalize_path("user://abyssal-armory-%d/world.json" % OS.get_process_id())
	persistence.SetSavePathOverride(path)
	root.add_child(main)
	await tick()
	main.StartNewWorld("Armory QA")
	await tick(12)
	var original: Dictionary = gear(main).duplicate()
	if not check(persistence.SaveSnapshot(main.CaptureSnapshot()), "Armory save fixture failed"): return
	var initial_hash := FileAccess.get_sha256(path)
	if not await press(main, "SettingsGear"): return
	if not await press(main, "EnterArmory"): return
	var test := main.get_node_or_null("WorkshopSession")
	if not check(test != null and paused, "Settings did not travel directly to the armory"): return
	var portrait := test.find_child("ArmoryPortrait", true, false) as TextureRect
	var bare := portrait.texture.get_image().get_data()
	for slot in OUTFIT:
		if not await press(test, "ArmorySlot_" + slot): return
		if not await press(test, "Armory_" + OUTFIT[slot]): return
	if not check(gear(test).size() >= OUTFIT.size() and portrait.texture.get_image().get_data() != bare,
		"Equipment choices did not reach the hero or update the fitting mirror"): return

	var player := test.get_node("World/Player") as Node2D
	var sprite := player.get_node("RpgMakerSprite") as AnimatedSprite2D
	var animator := player.get_node("RpgMakerCharacterAnimator") as RpgMakerCharacterAnimator
	if not check(pose_matches(sprite, "idle", 0), "Idle gear is not aligned with the visible hero cel"): return
	var shield_idle := sprite.get_node("Wardrobe_offhand") as Sprite2D
	var mirror_shield_pixel := portrait.texture.get_image().get_pixel(52 - 32, 79 - 30)
	if not check(gear_pixel_opaque(shield_idle, 52, 79)
			and mirror_shield_pixel.is_equal_approx(shield_idle.texture.get_image().get_pixel(52, 79)),
		"The fitting mirror covered the shield face with the resting wrist"): return
	var dressed := portrait.texture.get_image().get_data()
	for jewelry in [["amulet", "SilverAmulet", "Silver Amulet"], ["ring", "EmberBand", "Ember Band"]]:
		if not await press(test, "ArmorySlot_" + jewelry[0]): return
		if not await press(test, "Armory_" + jewelry[1]): return
		if not check(gear(test).get(jewelry[0]) == jewelry[2] and portrait.texture.get_image().get_data() == dressed
			and sprite.get_node_or_null("Wardrobe_" + jewelry[0]) == null,
			"An equipped accessory changed the character sprite or portrait"): return
	if not await press(test, "ArmorySlot_head"): return
	if not await press(test, "Armory_GoblinHood"): return
	if not check(portrait.texture.get_image().get_data() != dressed, "The leather coif did not change the portrait"): return
	await capture("workshop-leather-coif")
	if not await press(test, "Armory_LarkspurCap"): return
	if not await press(test, "ArmorySlot_weapon"): return
	await capture("workshop-armory")
	for pair in [["RatfangDagger", "dagger_attack.png"], ["WayfarerStaff", "staff_attack.png"],
			["DeepstoneGreatsword", "greatsword_attack.png"], ["RustboundSword", "slash_attack.png"]]:
		if not await press(test, "Armory_" + pair[0]): return
		var attack := sprite.sprite_frames.get_frame_texture("attack_down", 4) as AtlasTexture
		if not check(attack.atlas.resource_path.get_file() == pair[1], "Incorrect visible weapon " + pair[0]): return
		if pair[0] in ["WayfarerStaff", "DeepstoneGreatsword"] and not check(not gear(test).has("offhand"),
			"Two-handed trial allowed a shield in the other hand"): return
	if not await press(test, "ArmorySlot_offhand"): return
	if not await press(test, "Armory_AegisBuckler"): return
	if not await press(test, "TryArmoryLoadout"): return
	await tick(8)
	await capture("workshop-fitted-idle")
	var facing_count := 1 if DisplayServer.get_name() == "headless" else FACING_NAMES.size()
	for index in facing_count:
		if facing_count > 1:
			root.warp_mouse(player.get_global_transform_with_canvas().origin + DIRECTIONS[index] * 80)
			await tick()
		await guard(true)
		var active_facing: String = animator.FacingDirection
		var row := FACING_NAMES.find(active_facing)
		var body := sprite.sprite_frames.get_frame_texture(sprite.animation, sprite.frame) as AtlasTexture
		var shield := sprite.get_node("Wardrobe_offhand") as Sprite2D
		var detached := player.get_node_or_null("ShieldGuard/GuardShield") as CanvasItem
		if not check(player.IsGuarding and row >= 0 and (facing_count == 1 or row == index)
				and pose_matches(sprite, "guard", row) and body != null
				and body.atlas.resource_path.ends_with("/lpc_guard.png")
				and shield.texture.resource_path.ends_with("/shield_aegis_guard.png")
				and shield_covers_facing(sprite, row)
				and (detached == null or not detached.is_visible_in_tree()),
			"Raised %s shield lost the body cel, offhand layers, or occlusion" % active_facing): return
		await capture("workshop-fitted-guard-" + active_facing)
		await guard(false)
		if not check(shield.visible and shield.texture.resource_path.ends_with("/shield_aegis_idle.png"),
			"Lowering the shield did not return to the carried cel"): return
	Input.action_press("move_right")
	await tick(6)
	if not check(pose_matches(sprite, "walk", 2), "Walk gear slipped off its facing or animation frame"): return
	await capture("workshop-fitted-walk")
	Input.action_release("move_right")
	await tick(4)
	animator.PlayAction("dodge", Vector2.LEFT)
	await tick(5)
	if not check(pose_matches(sprite, "dodge", 1), "Roll gear did not use the matching moving pose"): return
	await tick(5)
	await capture("workshop-fitted-roll")
	await tick(31)
	animator.PlayAttack(Vector2.UP)
	await tick(20)
	if not check(pose_matches(sprite, "attack", 3), "Attack gear did not use the matching strike frame"): return
	var armed_armor := sprite.get_node("Wardrobe_chest") as Sprite2D
	if not check(armed_armor.texture.resource_path.ends_with("chest_plate_attack_sword.png"),
		"Armed poses did not select the wardrobe sheet clipped against the sword"): return
	await capture("workshop-equipped-attack")
	# Freeze the hero animator while checking each registered render cel.
	# Pausing the sprite alone still lets the animator advance its strike.
	animator.set_process(false)
	var shield_front := sprite.get_node("Wardrobe_offhand") as Sprite2D
	var wrists := [
		[Vector2i(52, 79), Vector2i(53, 78), Vector2i(53, 80),
		 Vector2i(55, 79), Vector2i(55, 79), Vector2i(55, 79)],
		[Vector2i(75, 79), Vector2i(74, 75), Vector2i(73, 74),
		 Vector2i(75, 71), Vector2i(74, 79), Vector2i(74, 79)]
	]
	for facing_index in 2:
		var row := 0 if facing_index == 0 else 3
		sprite.animation = "attack_" + FACING_NAMES[row]
		for frame in 6:
			sprite.set_frame_and_progress(frame, 0)
			var wrist: Vector2i = wrists[facing_index][frame]
			var cel := shield_front.texture.get_image().get_region(Rect2i(shield_front.region_rect))
			var around_wrist := cel.get_region(Rect2i(wrist - Vector2i(2, 2), Vector2i(5, 5)))
			var sword := Vector2i(83, 69) if row == 0 else Vector2i(38, 66)
			if not check(pose_matches(sprite, "attack", row) and not shield_front.show_behind_parent
					and around_wrist.get_used_rect().has_area()
					and cel.get_pixelv(sword).a == 0,
				"The shield left the %s off-hand at cel %d" % [FACING_NAMES[row], frame]): return
	animator.set_process(true)
	await tick(30)
	var station := test.get_node("World/WorkshopArmory") as Node2D
	player.global_position = station.global_position + Vector2(0, 26)
	await tick()
	test.InteractNearest()
	await tick()
	if not check(test.find_child("ArmoryOverlay", true, false).is_visible_in_tree(),
		"The physical workshop armory did not open"): return
	if not await press(test, "CloseArmory"): return
	await press_pack_key()
	await tick(6)
	var paperdoll := test.find_child("HeroPaperdoll", true, false) as TextureRect
	if not check(paperdoll.is_visible_in_tree() and paperdoll.texture.get_image().get_data() != bare,
		"The open backpack did not show the equipped adventurer"): return
	await capture("workshop-equipped-pack")
	await press_pack_key()
	await tick()
	var door := test.get_node("World/WorkshopDoor_giant_rat") as Node2D
	player.global_position = door.global_position + Vector2(0, 26)
	await tick()
	test.InteractNearest()
	await tick(19)
	var arena_player := test.get_node("World/Player") as Node2D
	if not check(arena_player.global_position.x > 2100 and pose_matches(arena_player.get_node("RpgMakerSprite"), "idle", 0),
		"The chosen gear was not visible when entering a combat door"): return
	var rat := test.get_node("World/WorkshopEnemy-giant_rat") as Node2D
	rat.set_physics_process(false)
	rat.global_position = arena_player.global_position + Vector2.UP * 36
	var health := rat.get_node("Health")
	var initial_hp: float = health.CurrentHealth
	var strike := InputEventMouseButton.new()
	strike.button_index = MOUSE_BUTTON_LEFT
	strike.position = root.get_canvas_transform() * rat.global_position
	strike.global_position = strike.position
	strike.pressed = true
	root.push_input(strike, true)
	await tick(4)
	strike.pressed = false
	root.push_input(strike, true)
	await tick(30)
	if not check(health.CurrentHealth < initial_hp, "The fitted north cut missed a target directly ahead"): return
	var original_title := (test.find_child("ArmoryTitle", true, false) as Label).text
	if not await press(test, "SettingsGear"): return
	if not await press(test, "LanguageToggle"): return
	if not await press(test, "EnterArmory"): return
	var translated_title := (test.find_child("ArmoryTitle", true, false) as Label).text
	if not check(original_title != translated_title and translated_title in ["WORKSHOP ARMORY", "測試武器庫"],
		"The armory kept stale labels after the language switch"): return
	if not await press(test, "CloseArmory"): return
	if not await press(test, "SettingsGear"): return
	if not await press(test, "LeaveWorkshop"): return
	if not check(gear(main) == original and FileAccess.get_sha256(path) == initial_hash,
		"Trial equipment altered the campaign or its disk save"): return
	print("PASS: Direct and physical armory, free trials, modular pose and pack, weapon types, two-handed rules, isolated campaign.")
	main.queue_free()
	await tick()
	quit(0)


func press_pack_key() -> void:
	for pressed in [true, false]:
		var key := InputEventKey.new()
		key.keycode = KEY_B
		key.pressed = pressed
		Input.parse_input_event(key)
		await tick()
