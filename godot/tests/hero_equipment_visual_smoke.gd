extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var host := Node2D.new()
	root.add_child(host)
	var sprite := AnimatedSprite2D.new()
	sprite.name = "RpgMakerSprite"
	host.add_child(sprite)
	var animator := RpgMakerCharacterAnimator.new()
	animator.name = "RpgMakerCharacterAnimator"
	animator.SpritePath = NodePath("../RpgMakerSprite")
	host.add_child(animator)
	await process_frame
	await process_frame

	var visual := sprite.get_node_or_null("EquipmentVisual")
	var blade: Sprite2D = (visual.get_node_or_null("EquippedBlade") as Sprite2D) if visual else null
	if blade == null or sprite.sprite_frames == null:
		push_error("Hero equipment layer or player SpriteFrames failed to initialize.")
		quit(1)
		return
	# The steel foreshortens along its length in guard. Its painted width and grip stay fixed.
	var steel_scale := sprite.scale.x * 1.16 / 2.0
	if blade.texture == null or not blade.texture.resource_path.ends_with("AdventurerLongsword.png") \
		or blade.offset != Vector2(-11, -13) \
		or not is_equal_approx(blade.global_scale.y, steel_scale) \
		or not is_equal_approx(blade.global_scale.x, steel_scale * 0.76):
		push_error("Equipment did not place the full-width longsword at its authored guard projection and grip.")
		quit(1)
		return
	var motion_data: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://Assets/Art/CharactersRpgMaker/hero_v2_swing.json"))
	if blade.visible:
		push_error("The blade must be hidden when the weapon slot is empty.")
		quit(1)
		return

	for pair in [[Vector2.DOWN, "down"], [Vector2.LEFT, "left"], [Vector2.RIGHT, "right"], [Vector2.UP, "up"]]:
		animator.Face(pair[0])
		await process_frame
		var pose := "idle_%s" % pair[1]
		if sprite.animation != pose or visual.Facing != pair[1]:
			push_error("Base and rigid blade do not share the %s facing." % pair[1])
			quit(1)
			return
		if sprite.flip_h:
			push_error("A directional pose was mirrored instead of using authored pixels.")
			quit(1)
			return
		var idle_grip: Array = motion_data.walkGrips[pair[1]][8]
		var expected_grip := Vector2(idle_grip[0], idle_grip[1]) - Vector2(24, 24)
		if blade.global_position.distance_to(sprite.to_global(expected_grip)) > 0.01:
			push_error("Rigid sword grip is not pinned to the authored %s idle hand." % pair[1])
			quit(1)
			return
		animator.SetEquipment("Rustbound Sword", "")
		if not blade.visible:
			push_error("Equipped weapon did not show the rigid longsword for %s." % pair[1])
			quit(1)
			return

	# Diagonal input must meet the same physical guard at either end of the strip.
	animator.Face(Vector2.DOWN)
	var guard_angle := blade.global_rotation
	animator.set_process(false)
	for aim in [Vector2(0.6, 0.8), Vector2(-0.6, 0.8)]:
		animator.PlayAttack(aim)
		if absf(angle_difference(guard_angle, blade.global_rotation)) > 0.001:
			push_error("A diagonal attack rotated the sword before the first body pose.")
			quit(1)
			return
		animator._process(27.0 / 60.0)
		if sprite.frame != 27 or absf(angle_difference(guard_angle, blade.global_rotation)) > 0.001:
			push_error("A diagonal attack ended at a different angle from the idle guard.")
			quit(1)
			return
		animator._process(2.0 / 60.0)
	animator.set_process(true)

	animator.PlayAttack(Vector2.LEFT)
	if sprite.animation != "attack_left" or not blade.visible:
		push_error("Attack pose did not retain the rigid equipped blade.")
		quit(1)
		return
	animator.SetMotion(Vector2.RIGHT * 95)
	if animator.FacingDirection != "left" or sprite.get_node("EquipmentVisual").Facing != "left":
		push_error("Movement changed the hilt anchor of a committed left-facing strike.")
		quit(1)
		return
	if not sprite.sprite_frames.has_animation("dodge_left") or sprite.sprite_frames.get_frame_count("dodge_left") != 6:
		push_error("The authored six-frame directional roll sequence is missing.")
		quit(1)
		return
	if not animator.PlayAction("dodge", Vector2.LEFT) or sprite.animation != "dodge_left" or blade.visible:
		push_error("Roll did not select the authored left sequence and hide the rigid blade.")
		quit(1)
		return
	await create_timer(0.08).timeout
	if animator.CurrentAction != "dodge" or blade.visible:
		push_error("Roll did not remain active with the blade hidden.")
		quit(1)
		return
	await create_timer(0.36).timeout
	if not blade.visible or animator.CurrentAction == "dodge":
		push_error("Roll did not finish and restore the equipped blade.")
		quit(1)
		return
	animator.SetEquipment("Echo Fang", "Wayfarer Mail")
	var material := sprite.material as ShaderMaterial
	if not blade.visible or blade.modulate == Color.WHITE or material == null or not material.get_shader_parameter("palette_enabled"):
		push_error("Equipped weapon tint or Wayfarer Mail cloak palette did not apply.")
		quit(1)
		return
	animator.SetEquipment("", "")
	if blade.visible or material.get_shader_parameter("palette_enabled"):
		push_error("Disarming must remove the blade and restore the original cloak colors.")
		quit(1)
		return

	print("PASS: four authored facings, walk/strike blade sync, weapon tint, chest palette, and empty-slot removal")
	quit(0)
