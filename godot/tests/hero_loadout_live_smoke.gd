extends SceneTree

const FACINGS := {
	"down": Vector2.DOWN, "left": Vector2.LEFT, "right": Vector2.RIGHT, "up": Vector2.UP
}

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _atlas(sprite: AnimatedSprite2D, pose: String) -> String:
	var frame := sprite.sprite_frames.get_frame_texture(pose, 0) as AtlasTexture
	return frame.atlas.resource_path.get_file() if frame != null else ""

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-hero-loadout-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Hero Visual QA")
	await process_frame

	var camp_sprite := main.get_node("World/Player/RpgMakerSprite") as AnimatedSprite2D
	var camp_idle := _atlas(camp_sprite, "idle_down")
	var entrance := main.get_node("World/Marker_stair_0") as Node2D
	main.get_node("World/Player").global_position = entrance.global_position
	await process_frame
	main.InteractNearest()
	await process_frame
	if main.CurrentFloor != 1:
		_fail("Could not enter the dungeon to check the shared loadout.")
		return

	var animator: RpgMakerCharacterAnimator = main.get_node("World/Player/RpgMakerCharacterAnimator")
	var sprite: AnimatedSprite2D = animator.Sprite
	if camp_idle != "lpc_idle.png" or _atlas(sprite, "idle_down") != camp_idle \
			or sprite.get_node_or_null("EquipmentVisual") != null:
		_fail("Camp and dungeon did not use the same unarmed idle atlas.")
		return
	for action in ["idle", "walk", "attack", "unarmed", "dodge"]:
		for direction in FACINGS:
			var pose := "%s_%s" % [action, direction]
			if not sprite.sprite_frames.has_animation(pose):
				_fail("Dungeon LPC pose is missing: " + pose)
				return

	animator.SetEquipment("Echo Fang", "Wayfarer Mail")
	if not animator.HasWeapon or not animator.PlayAttack(Vector2.RIGHT) \
			or _atlas(sprite, str(sprite.animation)) != "slash_attack.png":
		_fail("Equipped dungeon warrior did not use the approved armed slash.")
		return
	for frame in 32:
		await process_frame
	if _atlas(sprite, str(sprite.animation)) != "lpc_idle.png":
		_fail("Armed slash did not finish in the shared idle pose.")
		return
	animator.SetEquipment("", "")
	if animator.HasWeapon or not animator.PlayAttack(Vector2.LEFT) \
			or _atlas(sprite, str(sprite.animation)) != "lpc_unarmed_attack.png":
		_fail("Disarmed dungeon warrior drew a sword.")
		return
	# A visual swap must not reset an action already underway or put a blade into an empty hand.
	sprite.set_frame_and_progress(2, .35)
	animator.SetAppearanceStyle("ranger")
	var ranger_frame := sprite.sprite_frames.get_frame_texture("unarmed_left", 2) as AtlasTexture
	if sprite.animation != "unarmed_left" or sprite.frame != 2 or not is_equal_approx(sprite.frame_progress, .35) \
			or animator.HasWeapon or ranger_frame == null or not ranger_frame.atlas.resource_path.contains("HeroVariants/ranger/"):
		_fail("The appearance switch reset an unarmed strike or left the original body atlas active.")
		return
	animator.SetAppearanceStyle("knight")
	var knight_roll := sprite.sprite_frames.get_frame_texture("dodge_up", 4) as AtlasTexture
	if knight_roll == null or not knight_roll.atlas.resource_path.contains("HeroVariants/knight/"):
		_fail("The alternate appearance did not include the directional roll.")
		return

	var previous_position := sprite.position
	var previous_scale := sprite.scale
	var previous_offset := sprite.offset
	animator.SetAppearanceStyle("custom_base")
	if sprite.position != previous_position or not (sprite.scale * 12).is_equal_approx(previous_scale) \
			or not (sprite.offset * sprite.scale).is_equal_approx(previous_offset * previous_scale):
		_fail("The high-density appearance changed the world-scale foot anchor.")
		return
	for action in ["idle", "walk", "unarmed", "dodge"]:
		for direction in FACINGS:
			if not _check_custom_base_frames(sprite, "%s_%s" % [action, direction]): return
	for weapon in ["Rustbound Sword", "Ratfang Dagger", "Deepstone Greatsword", "Wayfarer Staff"]:
		animator.SetEquipment(weapon, "")
		for direction in FACINGS:
			if not _check_custom_base_frames(sprite, "attack_" + direction): return

	print("PASS: Shared hero loadout, in-progress appearance swaps and four-direction high-density gameplay cels.")
	quit(0)

func _check_custom_base_frames(sprite: AnimatedSprite2D, pose: String) -> bool:
	for index in sprite.sprite_frames.get_frame_count(pose):
		var cel := sprite.sprite_frames.get_frame_texture(pose, index) as AtlasTexture
		if cel == null or cel.get_size() != Vector2(1536, 1536) \
				or not cel.atlas.resource_path.contains("HeroVariants/custom_base/"):
			_fail("The gameplay pose did not load the native-density cel: %s/%d" % [pose, index])
			return false
	return true
