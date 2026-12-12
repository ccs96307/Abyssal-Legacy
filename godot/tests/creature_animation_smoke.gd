extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var goblin_host := Node2D.new()
	root.add_child(goblin_host)
	var goblin := CreatureAnimationComponent.new()
	goblin.AssetId = "goblin_archer"
	goblin.TexturePath = "res://Assets/Art/CreaturesV3/goblin_archer_actions.png"
	goblin.SpritePath = NodePath("../CreatureSprite")
	goblin_host.add_child(goblin)
	await process_frame
	var goblin_density: float = goblin.TexturePixelsPerUnit
	if goblin_density <= 1.0 or not (Vector2(goblin.CellSize) / goblin_density).is_equal_approx(Vector2(128, 128)):
		push_error("Goblin sheet did not preserve its high-density logical cell")
		quit(1)
		return
	var goblin_sprite: AnimatedSprite2D = goblin.Sprite
	if goblin_sprite == null or not goblin_sprite.sprite_frames.has_animation("attack_east"):
		push_error("Goblin directional attack animations were not built")
		quit(1)
		return
	var goblin_frame: AtlasTexture = goblin_sprite.sprite_frames.get_frame_texture("attack_east", 2) as AtlasTexture
	var goblin_data := CreatureAnimationComponent.FindAssetDefinition(goblin.ManifestPath, goblin.AssetId)
	var release_region := CreatureAnimationComponent.GetFrameRect(goblin_data, "attack", "east", 2)
	if goblin_frame == null or goblin_frame.region != release_region \
		or not (goblin_frame.get_size() / goblin_density).is_equal_approx(Vector2(128, 128)) \
		or not is_equal_approx(goblin_sprite.offset.y / goblin_density, -32.0) or not goblin_frame.filter_clip:
		push_error("Goblin attack release or foot line uses incorrect imported metadata")
		quit(1)
		return
	goblin.PlayAction("attack", Vector2.LEFT)
	if goblin_sprite.animation != "attack_west" or goblin.CurrentDirection != "west":
		push_error("Explicit action did not select west-facing attack")
		quit(1)
		return
	goblin.SetMotion(Vector2.UP)
	if goblin_sprite.animation != "attack_north":
		push_error("Locked attack did not preserve action while changing facing")
		quit(1)
		return
	if goblin_sprite.texture_filter != CanvasItem.TEXTURE_FILTER_NEAREST_WITH_MIPMAPS:
		push_error("High-detail goblins are not using nearest texture filtering with mipmaps")
		quit(1)
		return
	var fit := goblin_sprite.scale
	var proportions: Array = goblin_data["display_scale"]
	goblin.ConfigureFromManifest(goblin.AssetId, goblin.TexturePath, goblin.ManifestPath)
	if not goblin_sprite.scale.is_equal_approx(fit) \
			or not (fit * goblin_density).is_equal_approx(Vector2(proportions[0], proportions[1])):
		push_error("Goblin fitting accumulated across atlas reconfiguration or lost the authored proportions")
		quit(1)
		return
	goblin.PlayAction("walk", Vector2.LEFT)
	goblin_sprite.set_frame_and_progress(2, .6)
	goblin.Face(Vector2.DOWN)
	if goblin_sprite.animation != "walk_south" or goblin_sprite.frame != 2 or not is_equal_approx(goblin_sprite.frame_progress, .6):
		push_error("Changing direction reset the creature's gait mid-stride")
		quit(1)
		return

	var boss_host := Node2D.new()
	root.add_child(boss_host)
	var boss := CreatureAnimationComponent.new()
	boss.AssetId = "abyssal_guardian"
	boss.TexturePath = "res://Assets/Art/CreaturesV3/abyssal_guardian_actions.png"
	boss.SpritePath = NodePath("../CreatureSprite")
	boss_host.add_child(boss)
	await process_frame
	var boss_sprite: AnimatedSprite2D = boss.Sprite
	if boss.CellSize != Vector2i(64, 64) or boss_sprite == null or not boss_sprite.sprite_frames.has_animation("rift_east"):
		push_error("Guardian sheet/action metadata was not imported")
		quit(1)
		return
	var boss_frame: AtlasTexture = boss_sprite.sprite_frames.get_frame_texture("rift_east", 4) as AtlasTexture
	if boss_frame == null or boss_frame.region != Rect2(256, 1152, 64, 64):
		push_error("Guardian rift/east/fifth frame uses an incorrect sheet rect")
		quit(1)
		return
	boss.PlayAction("slam", Vector2.DOWN)
	if boss_sprite.animation != "slam_south" or boss.CurrentAction != "slam":
		push_error("Guardian explicit slam action did not select south-facing animation")
		quit(1)
		return
	for asset_id in ["goblin_captain", "skeleton_warrior", "skeleton_archer", "tomb_guardian", "cave_spider", "giant_rat"]:
		var host := Node2D.new()
		root.add_child(host)
		var animator := CreatureAnimationComponent.new()
		animator.AssetId = asset_id
		animator.TexturePath = "res://Assets/Art/CreaturesV3/%s_actions.png" % asset_id
		animator.SpritePath = NodePath("../CreatureSprite")
		host.add_child(animator)
		await process_frame
		if animator.Sprite == null or not animator.Sprite.sprite_frames.has_animation("idle_south") or not animator.Sprite.sprite_frames.has_animation("death_west"):
			push_error("Creature sheet did not produce the complete idle/death direction set: " + asset_id)
			quit(1)
			return
		if asset_id == "skeleton_warrior":
			var skeleton_sprite: AnimatedSprite2D = animator.Sprite
			if animator.CellSize != Vector2i(1408, 1408) or animator.TexturePixelsPerUnit != 11.0:
				push_error("Skeleton warrior did not import its high-resolution logical cel density")
				quit(1)
				return
			var original_scale := skeleton_sprite.scale
			var first_frame: AtlasTexture = skeleton_sprite.sprite_frames.get_frame_texture("idle_north", 0) as AtlasTexture
			var definition: Dictionary = CreatureAnimationComponent.FindAssetDefinition(animator.ManifestPath, asset_id)
			var expected_rect: Rect2 = CreatureAnimationComponent.GetFrameRect(definition, "idle", "north", 0)
			if first_frame == null or first_frame.region != expected_rect or first_frame.margin.position != Vector2(564, 501) or skeleton_sprite.offset.y != -352:
				push_error("Skeleton warrior trimmed frame region or logical-cel margin is incorrect")
				quit(1)
				return
			if skeleton_sprite.texture_filter != CanvasItem.TEXTURE_FILTER_NEAREST_WITH_MIPMAPS:
				push_error("High-resolution skeleton warrior did not enable nearest mipmapped filtering")
				quit(1)
				return
			animator.ConfigureFromManifest(asset_id, "res://Assets/Art/CreaturesV3/%s_actions.png" % asset_id, animator.ManifestPath)
			if not skeleton_sprite.scale.is_equal_approx(original_scale):
				push_error("Repeated skeleton Configure changed its normalized world scale")
				quit(1)
				return
		elif asset_id == "skeleton_archer" or asset_id == "tomb_guardian":
			if not _check_skeleton_variant(animator, asset_id):
				quit(1)
				return
	print("PASS: creature frame rects, actions, gait phase, filtering, and scale and contact poses across the skeleton family")
	quit(0)

func _check_skeleton_variant(animator: CreatureAnimationComponent, asset_id: String) -> bool:
	var sprite: AnimatedSprite2D = animator.Sprite
	var density: float = animator.TexturePixelsPerUnit
	var cell_size := Vector2(animator.CellSize)
	var archer := asset_id == "skeleton_archer"
	var attack_count := 6 if archer else 8
	var contact := 2 if archer else 4
	if density <= 1.0 or not (cell_size / density).is_equal_approx(Vector2(128, 128)) \
		or not is_equal_approx(sprite.offset.y / density, -32.0) \
		or sprite.texture_filter != CanvasItem.TEXTURE_FILTER_NEAREST_WITH_MIPMAPS:
		push_error(asset_id + " did not preserve the warrior's logical scale, foot line and filtering")
		return false

	var definition := CreatureAnimationComponent.FindAssetDefinition(animator.ManifestPath, asset_id)
	for direction in ["north", "west", "east", "south"]:
		var animation: String = "attack_" + direction
		if sprite.sprite_frames.get_frame_count(animation) != attack_count:
			push_error(asset_id + " lost authored attack frames for " + direction)
			return false
		var frame := sprite.sprite_frames.get_frame_texture(animation, contact) as AtlasTexture
		if frame == null or not frame.filter_clip or not frame.get_size().is_equal_approx(cell_size):
			push_error(asset_id + " has an invalid packed attack contact frame for " + direction)
			return false
		if archer:
			var point: Array = definition["projectile_release_px"][direction]
			var cel_bounds := Rect2(frame.margin.position, frame.region.size)
			if not cel_bounds.has_point(Vector2(point[0], point[1])):
				push_error("Skeleton archer release point misses the contact pose for " + direction)
				return false
	return true
