extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _region_diff(image: Image, row: int, frame_a: int, frame_b: int, rect: Rect2i) -> int:
	var changed := 0
	for y in range(rect.position.y, rect.end.y):
		for x in range(rect.position.x, rect.end.x):
			var pixel_a := image.get_pixel(frame_a * 48 + x, row * 48 + y)
			var pixel_b := image.get_pixel(frame_b * 48 + x, row * 48 + y)
			if pixel_a.a > 0.01 or pixel_b.a > 0.01:
				if pixel_a != pixel_b:
					changed += 1
	return changed

func _opaque_color_histogram(image: Image, row: int, frame: int, rect: Rect2i) -> Dictionary:
	var histogram := {}
	for y in range(rect.position.y, rect.end.y):
		for x in range(rect.position.x, rect.end.x):
			var color := image.get_pixel(frame * 48 + x, row * 48 + y)
			if color.a > 0.01:
				var key := color.to_rgba32()
				histogram[key] = histogram.get(key, 0) + 1
	return histogram

func _cell_diff(image: Image, row: int, frame_a: int, frame_b: int) -> int:
	var changed := 0
	for y in range(48):
		for x in range(48):
			var a := image.get_pixel(frame_a * 48 + x, row * 48 + y)
			var b := image.get_pixel(frame_b * 48 + x, row * 48 + y)
			if a.a > 0.01 or b.a > 0.01:
				if a != b:
					changed += 1
	return changed

func _run() -> void:
	var texture := load("res://Assets/Art/CharactersRpgMaker/wanderer_motion_walk.png") as Texture2D
	var stroke_texture := load("res://Assets/Art/CharactersRpgMaker/wanderer_sword_motion.png") as Texture2D
	var stroke_data: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://Assets/Art/CharactersRpgMaker/wanderer_sword_motion.json"))
	var stroke_grips: Dictionary = stroke_data.grips
	var blade_keys: Dictionary = stroke_data.bladeKeys
	var weapon_texture := load("res://Assets/Art/CharactersRpgMaker/wanderer_motion_weapon.png") as Texture2D
	if texture == null or texture.get_size() != Vector2(576, 192) or weapon_texture == null or weapon_texture.get_size() != Vector2(576, 192):
		push_error("Expanded hero body/legacy mask sheets did not import as twelve 48px poses per direction.")
		quit(1)
		return
	var down_keys: Array = blade_keys.down
	var down_start_tip: Vector2 = Vector2(down_keys[2].tip[0], down_keys[2].tip[1])
	var down_end_tip: Vector2 = Vector2(down_keys[5].tip[0], down_keys[5].tip[1])
	if down_end_tip.x - down_start_tip.x > -30.0:
		push_error("Down slash no longer sweeps visibly from screen-right to screen-left.")
		quit(1)
		return
	var up_keys: Array = blade_keys.up
	var up_start_tip: Vector2 = Vector2(up_keys[2].tip[0], up_keys[2].tip[1])
	var up_end_tip: Vector2 = Vector2(up_keys[5].tip[0], up_keys[5].tip[1])
	if up_end_tip.x - up_start_tip.x < 24.0:
		push_error("Up slash no longer sweeps visibly from screen-left to screen-right.")
		quit(1)
		return
	var up_hand_start: Vector2 = Vector2(stroke_grips.up[9][0], stroke_grips.up[9][1])
	var up_hand_end: Vector2 = Vector2(stroke_grips.up[17][0], stroke_grips.up[17][1])
	if up_hand_start.distance_to(up_hand_end) < 12.0:
		push_error("Up slash wrist travel collapsed during the broad cut.")
		quit(1)
		return
	var image := texture.get_image()
	var weapon_image := weapon_texture.get_image()
	var stroke_image := stroke_texture.get_image()
	for row in range(4):
		var directions: Array[String] = ["down", "left", "right", "up"]
		var direction: String = directions[row]
		for frame in range(28):
			var grip: Array = stroke_grips[direction][frame]
			var pixel := stroke_image.get_pixel(frame * 48 + roundi(grip[0]), row * 48 + roundi(grip[1]))
			if pixel.a < 0.01:
				push_error("Measured %s grip misses opaque source arm pixels at frame %d." % [direction, frame])
				quit(1)
				return
	for row in range(4):
		# Walk follows complete authored poses: c0,c0,c1,c1,c2,c2,c1,c1.
		for pair in [[0, 1], [2, 3], [4, 5], [6, 7]]:
			if _cell_diff(image, row, pair[0], pair[1]) != 0:
				push_error("Repeated authored walk pose differs between frames %d/%d in row %d." % [pair[0], pair[1], row])
				quit(1)
				return
		if _cell_diff(image, row, 2, 6) != 0 or _cell_diff(image, row, 2, 8) != 0 \
			or _cell_diff(weapon_image, row, 2, 6) != 0 or _cell_diff(weapon_image, row, 2, 8) != 0:
			push_error("Walk return and idle do not reuse the intact authored c1 pose in row %d." % row)
			quit(1)
			return
		if _region_diff(image, row, 0, 2, Rect2i(0, 36, 48, 12)) < 2 or _region_diff(image, row, 2, 4, Rect2i(0, 36, 48, 12)) < 2:
			push_error("Authored walk poses did not alternate their intact boots in row %d." % row)
			quit(1)
			return
		# Idle columns all repeat the centered authored c1 silhouette byte-for-byte.
		if _cell_diff(image, row, 8, 9) != 0 or _cell_diff(image, row, 8, 10) != 0 or _cell_diff(image, row, 8, 11) != 0:
			push_error("Idle cells translated or tore the authored silhouette in row %d." % row)
			quit(1)
			return
		# Foot rows remain inside the cell with one consistent bottom anchor.
		for frame in range(12):
			var foot_y := -1
			for y in range(48):
				for x in range(48):
					var pixel := image.get_pixel(frame * 48 + x, row * 48 + y)
					if pixel.a > 0.01:
						foot_y = maxi(foot_y, y)
			if foot_y != 45:
				push_error("Authored foot silhouette was cropped or shifted in row %d frame %d." % [row, frame])
				quit(1)
				return
			for y in range(48):
				for x in range(48):
					if image.get_pixel(frame * 48 + x, row * 48 + y).a > 0.01 and weapon_image.get_pixel(frame * 48 + x, row * 48 + y).a > 0.01:
						push_error("Restored body pixels overlap legacy blade cutout in row %d frame %d." % [row, frame])
						quit(1)
						return
	var host := Node2D.new()
	root.add_child(host)
	var camera := Camera2D.new()
	camera.zoom = Vector2(1.18, 1.18)
	host.add_child(camera)
	var sprite := AnimatedSprite2D.new()
	sprite.name = "RpgMakerSprite"
	sprite.position = Vector2(0, -21)
	sprite.scale = Vector2(1.66, 1.66)
	var foot_anchor_y: float = sprite.position.y + 21 * sprite.scale.y
	host.add_child(sprite)
	var animator := RpgMakerCharacterAnimator.new()
	# This probe preserves coverage of the retired but archived sheet pipeline.
	animator.WalkSheetPath = "res://Assets/Art/CharactersRpgMaker/wanderer_motion_walk.png"
	animator.AttackSheetPath = "res://Assets/Art/CharactersRpgMaker/wanderer_sword_motion.png"
	animator.AttackGripPath = "res://Assets/Art/CharactersRpgMaker/wanderer_sword_motion.json"
	animator.RollSheetPath = "res://Assets/Art/CharactersRpgMaker/wanderer_roll.png"
	animator.SpritePath = NodePath("../RpgMakerSprite")
	host.add_child(animator)
	await process_frame
	if animator.RollSheetPath != "res://Assets/Art/CharactersRpgMaker/wanderer_roll.png":
		push_error("Animator did not use the authored four-row roll sheet.")
		quit(1)
		return
	if sprite.sprite_frames.get_frame_count("walk_down") != 8 or sprite.sprite_frames.get_frame_count("idle_down") != 4:
		push_error("Runtime animator did not use the eight-beat walk and four-frame idle cycle.")
		quit(1)
		return
	if sprite.sprite_frames.get_frame_count("dodge_down") != 6:
		push_error("Runtime animator did not load all six authored roll frames.")
		quit(1)
		return
	if not is_equal_approx(sprite.position.y + 21 * sprite.scale.y, foot_anchor_y):
		push_error("Idle breath did not preserve the authored foot anchor at local y=21.")
		quit(1)
		return
	animator.SetEquipment("Rustbound Sword", "Wayfarer Mail")
	await create_timer(0.14).timeout
	var visual = sprite.get_node("EquipmentVisual")
	var blade := sprite.get_node("EquipmentVisual/EquippedBlade") as Sprite2D
	if not is_equal_approx(sprite.scale.x, 1.66) or sprite.position.x != 0 or blade == null or blade.z_index != 1:
		push_error("Camp-scale articulation changed the foot anchor or uniform rigid-blade scale.")
		quit(1)
		return
	if absf(blade.global_scale.x / blade.global_scale.y - 0.76) > 0.02:
		push_error("Idle guard lost its authored .76 length projection.")
		quit(1)
		return
	if absf(blade.global_scale.y - 1.66 * 1.16 / 2.0) > 0.02:
		push_error("Blade thickness scale does not compensate for the 2x source.")
		quit(1)
		return
	if blade.texture == null or not blade.texture.resource_path.ends_with("AdventurerLongsword.png") or blade.offset != Vector2(-11, -13):
		push_error("Blade is not the single longsword with its authored grip origin.")
		quit(1)
		return
	var grips := {"down": Vector2(16, 31), "left": Vector2(21, 27), "right": Vector2(26, 28), "up": Vector2(31, 30)}
	for facing in [[Vector2.DOWN, "down"], [Vector2.LEFT, "left"], [Vector2.RIGHT, "right"], [Vector2.UP, "up"]]:
		animator.Face(facing[0])
		await process_frame
		var anchor_local: Vector2 = grips[facing[1]] - Vector2(24, 24)
		if blade.global_position.distance_to(sprite.to_global(anchor_local)) > 0.01:
			push_error("Rigid sword grip is not pinned to the authored %s idle hand." % facing[1])
			quit(1)
			return
		var tip_on_cell: Vector2 = sprite.to_local(blade.to_global(Vector2(64, 0))) + Vector2(24, 24)
		if tip_on_cell.y > 45.0:
			push_error("Idle %s guard tip falls below the feet baseline (y=%.1f)." % [facing[1], tip_on_cell.y])
			quit(1)
			return
	animator.PlayAttack(Vector2.DOWN)
	var start_rotation: float = blade.rotation
	await create_timer(0.08).timeout
	var swing_rotation: float = blade.rotation
	await create_timer(0.08).timeout
	var recovery_rotation: float = blade.rotation
	if is_equal_approx(start_rotation, swing_rotation) or is_equal_approx(swing_rotation, recovery_rotation):
		push_error("Sword arc did not interpolate through swing and recovery independently of sprite frame progress.")
		quit(1)
		return
	animator.PlayAttack(Vector2.DOWN)
	var previous_hilt := blade.global_position
	var maximum_hilt_step := 0.0
	for _frame in range(34):
		await physics_frame
		maximum_hilt_step = maxf(maximum_hilt_step, previous_hilt.distance_to(blade.global_position))
		previous_hilt = blade.global_position
		if animator.CurrentAction == "attack":
			var frame := sprite.frame
			var expected: Array = stroke_grips["down"][frame]
			var actual := sprite.to_local(blade.global_position) + Vector2(24, 24)
			if actual.distance_to(Vector2(expected[0], expected[1])) > 0.05:
				push_error("Rendered hilt detached from the source-art wrist at frame %d." % frame)
				quit(1)
				return
	if maximum_hilt_step > 6.5 * sprite.scale.x:
		push_error("Source-art hand anchor moved %0.2f world pixels in one tick at scale %.2f." % [maximum_hilt_step, sprite.scale.x])
		quit(1)
		return
	var rest_hilt := sprite.to_global(Vector2(16, 31) - Vector2(24, 24))
	if blade.global_position.distance_to(rest_hilt) > 0.05:
		push_error("The real swing recovery did not return the grip to the down idle hand.")
		quit(1)
		return
	if not animator.PlayAction("dodge", Vector2.DOWN) or blade.visible:
		push_error("Roll did not hide the rigid blade while the hero recovers.")
		quit(1)
		return
	await create_timer(0.4).timeout
	if not blade.visible:
		push_error("Roll completion did not restore the equipped longsword.")
		quit(1)
		return
	# A down-facing cut has one signed outbound pass; it must not reverse across the face.
	animator.PlayAttack(Vector2.DOWN)
	var cut_angles: Array[float] = []
	for _frame in range(28):
		await physics_frame
		if animator.CurrentAction == "attack" and sprite.frame >= 9 and sprite.frame <= 17:
			cut_angles.append(blade.rotation)
	var signed_cut := 0.0
	for i in range(1, cut_angles.size()):
		signed_cut += wrapf(cut_angles[i] - cut_angles[i - 1], -PI, PI)
	if cut_angles.size() < 8 or signed_cut < deg_to_rad(100):
		push_error("Down cut lost its continuous clockwise right-to-left pass (signed travel %.1f°)." % rad_to_deg(signed_cut))
		quit(1)
		return
	# Diagonal click rotation fades out before the neutral endpoint, so the guard does not snap.
	animator.PlayAttack(Vector2(1, 1).normalized())
	var end_angle := blade.rotation
	for _frame in range(32):
		await physics_frame
		if animator.CurrentAction == "attack" and sprite.frame == 27:
			end_angle = blade.rotation
	var guard_angle := blade.rotation
	if absf(wrapf(guard_angle - end_angle, -PI, PI)) > deg_to_rad(6):
		push_error("Diagonal attack endpoint snapped into idle guard by %.1f°." % rad_to_deg(wrapf(guard_angle - end_angle, -PI, PI)))
		quit(1)
		return
	print("PASS: authored grips, projected idle guards above the feet, signed cut travel, diagonal endpoint continuity, six-frame roll, and motion-driven hilt")
	quit(0)
