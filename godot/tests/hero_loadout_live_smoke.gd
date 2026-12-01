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

	print("PASS: Same LPC hero in camp and dungeon, directional gait/roll, armed and unarmed attack cels.")
	quit(0)
