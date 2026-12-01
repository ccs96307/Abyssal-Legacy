extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _make_actor(asset_id: String) -> CreatureAnimationComponent:
	var host := Node2D.new()
	root.add_child(host)
	var animator := CreatureAnimationComponent.new()
	animator.AssetId = asset_id
	animator.TexturePath = "res://Assets/Art/CreaturesV3/%s_actions.png" % asset_id
	animator.SpritePath = NodePath("../CreatureSprite")
	host.add_child(animator)
	return animator

func _run() -> void:
	for asset_id in ["wanderer_hero", "sister_mara"]:
		var animator := _make_actor(asset_id)
		await process_frame
		if animator.CellSize != Vector2i(36, 48) or animator.Sprite == null:
			push_error("Actor art manifest did not load cell size/sprite: " + asset_id)
			quit(1)
			return
		var frames: SpriteFrames = animator.Sprite.sprite_frames
		var actions := ["idle", "walk", "attack", "dodge", "hit", "death"]
		var directions := ["north", "west", "east", "south"]
		var expected_counts := {"idle": 4, "walk": 4, "attack": 4, "dodge": 4, "hit": 2, "death": 4}
		for action_index in actions.size():
			var action: String = actions[action_index]
			for direction_index in directions.size():
				var direction: String = directions[direction_index]
				var key := "%s_%s" % [action, direction]
				if not frames.has_animation(key):
					push_error("Missing animation %s/%s for %s" % [action, direction, asset_id])
					quit(1)
					return
				if frames.get_frame_count(key) != expected_counts[action]:
					push_error("Wrong frame count for %s/%s in %s" % [action, direction, asset_id])
					quit(1)
					return
				for frame_index in expected_counts[action]:
					var atlas := frames.get_frame_texture(key, frame_index) as AtlasTexture
					var expected_region := Rect2(frame_index * 36, (action_index * 4 + direction_index) * 48, 36, 48)
					if atlas == null or atlas.region != expected_region:
						push_error("Wrong atlas region for %s/%s frame %d in %s" % [action, direction, frame_index, asset_id])
						quit(1)
						return
		if not animator.PlayAction("dodge", Vector2.RIGHT) or animator.CurrentDirection != "east":
			push_error("Cardinal action selection failed for " + asset_id)
			quit(1)
			return
	print("PASS: Wanderer and Sister Mara action sheets load and expose all six actions in four directions")
	quit(0)
