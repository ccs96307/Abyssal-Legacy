extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var walk := load("res://Assets/Art/CharactersRpgMaker/hero_v2_walk.png") as Texture2D
	var motion := load("res://Assets/Art/CharactersRpgMaker/hero_v2_swing.png") as Texture2D
	var icon := load("res://Assets/Art/CharactersRpgMaker/hero_v2_icon.png") as Texture2D
	var motion_data: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://Assets/Art/CharactersRpgMaker/hero_v2_swing.json"))
	if walk == null or motion == null or walk.get_size() != Vector2(576, 192) \
		or motion.get_size() != Vector2(1344, 192) or icon == null or icon.get_size() != Vector2(48, 48):
		push_error("Hero v2 walk, 28×4 motion, or 48px icon has invalid dimensions.")
		quit(1)
		return
	if not motion_data.has("walkGrips") or not motion_data.has("walkElbows"):
		push_error("Hero v2 motion metadata is missing authored walk hand and elbow anchors.")
		quit(1)
		return
	for direction in ["down", "left", "right", "up"]:
		if not motion_data.walkGrips.has(direction) or not motion_data.walkElbows.has(direction) \
			or motion_data.walkGrips[direction].size() != 12 or motion_data.walkElbows[direction].size() != 12:
			push_error("Hero v2 walk metadata must include 12 grip and elbow poses for " + direction)
			quit(1)
			return
	var walk_image := walk.get_image()
	for row in range(4):
		var direction: String = ["down", "left", "right", "up"][row]
		for pose in range(12):
			for anchor_name in ["walkGrips", "walkElbows"]:
				var anchor: Array = motion_data[anchor_name][direction][pose]
				if anchor.size() != 2 or anchor[0] < 0 or anchor[0] >= 48 or anchor[1] < 0 or anchor[1] >= 48:
					push_error("Hero v2 %s contains an out-of-cell anchor at %s pose %d" % [anchor_name, direction, pose])
					quit(1)
					return
				var x: int = roundi(anchor[0])
				var y: int = roundi(anchor[1])
				if walk_image.get_pixel(pose * 48 + x, row * 48 + y).a < 0.5:
					push_error("Hero v2 %s misses visible character pixels at %s pose %d" % [anchor_name, direction, pose])
					quit(1)
					return
	var host := Node2D.new()
	root.add_child(host)
	var sprite := AnimatedSprite2D.new()
	sprite.name = "RpgMakerSprite"
	host.add_child(sprite)
	var anim := RpgMakerCharacterAnimator.new()
	anim.name = "RpgMakerAnimator"
	anim.WalkSheetPath = "res://Assets/Art/CharactersRpgMaker/hero_v2_walk.png"
	anim.SpritePath = NodePath("../RpgMakerSprite")
	host.add_child(anim)
	await process_frame
	var frames: SpriteFrames = sprite.sprite_frames
	for direction in ["down", "left", "right", "up"]:
		for action in ["idle", "walk", "attack"]:
			var key := "%s_%s" % [action, direction]
			if not frames.has_animation(key):
				push_error("Missing RPG Maker animation " + key)
				quit(1)
				return
		var row := ["down", "left", "right", "up"].find(direction)
		var idle := frames.get_frame_texture("idle_%s" % direction, 0) as AtlasTexture
		var walk_first := frames.get_frame_texture("walk_%s" % direction, 0) as AtlasTexture
		var attack_first := frames.get_frame_texture("attack_%s" % direction, 0) as AtlasTexture
		var attack_last := frames.get_frame_texture("attack_%s" % direction, 27) as AtlasTexture
		if idle.region != Rect2(384, row * 48, 48, 48) or walk_first.region != Rect2(0, row * 48, 48, 48) \
			or attack_first.region != Rect2(0, row * 48, 48, 48) or attack_last.region != Rect2(1296, row * 48, 48, 48):
			push_error("Direction row or 48px atlas region is wrong for " + direction)
			quit(1)
			return
	if frames.get_frame_count("walk_down") != 8 or frames.get_frame_count("idle_down") != 4 or frames.get_frame_count("attack_left") != 28:
		push_error("Hero v2 walking and idle must use authored poses; attack must play all 28 articulation frames.")
		quit(1)
		return
	for facing in [[Vector2.DOWN, "down"], [Vector2.LEFT, "left"], [Vector2.RIGHT, "right"], [Vector2.UP, "up"]]:
		anim.Face(facing[0])
		if anim.FacingDirection != facing[1] or sprite.flip_h:
			push_error("Facing was mirrored or mapped to the wrong row: " + str(facing[1]))
			quit(1)
			return
	if not anim.PlayAttack(Vector2.LEFT) or sprite.animation != "attack_left" or sprite.flip_h:
		push_error("Directional attack did not select the left-facing standard attack row.")
		quit(1)
		return
	print("PASS: RPG Maker MV/MZ 3×4 48px charsets load; Down/Left/Right/Up rows and rigid directional attack atlas validated")
	quit(0)
