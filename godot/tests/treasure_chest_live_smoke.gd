extends SceneTree

var save_path := "/tmp/abyssal-chest-live-smoke-%d/world.json" % OS.get_process_id()

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _new_main(scene: PackedScene) -> Node:
	var main := scene.instantiate()
	main.WorldSeed = 5904289
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(save_path)
	root.add_child(main)
	await process_frame
	return main

func _enter_floor_one(main: Node) -> bool:
	var stair: Node2D = main.get_node("World/Marker_stair_0")
	main.get_node("World/Player").global_position = stair.global_position
	await process_frame
	main.InteractNearest()
	await process_frame
	return main.CurrentFloor == 1

func _chest(main: Node) -> Node2D:
	return main.get_node_or_null("World/Marker_treasure_chest_1") as Node2D

func _check_placement(main: Node, label: String) -> bool:
	var chest := _chest(main)
	if chest == null:
		_fail(label + ": chest marker missing")
		return false
	var dungeon = main.get_node("World/DungeonWorld")
	var cell: Vector2i = dungeon.WorldToCell(chest.global_position)
	if not dungeon.IsWalkable(cell):
		_fail(label + ": chest is not on a walkable tile")
		return false
	for node in main.get_node("World").get_children():
		if str(node.name).begins_with("enemy-") or str(node.name) == "Abyssal Guardian":
			if (node as Node2D).global_position.distance_to(chest.global_position) < 68.0:
				_fail(label + ": chest overlaps an enemy")
				return false
	return true

func _count(items: Array, item: String) -> int:
	var total := 0
	for value in items:
		if str(value) == item: total += 1
	return total

func _run() -> void:
	var scene := load("res://Scenes/Main.tscn") as PackedScene
	DirAccess.make_dir_recursive_absolute(save_path.get_base_dir())
	var main := await _new_main(scene)
	main.StartNewWorld("Chest QA")
	await process_frame
	if not await _enter_floor_one(main):
		_fail("Nearest-marker interaction did not reach Floor 1")
		return
	if not _check_placement(main, "first visit"): return
	var chest := _chest(main)
	var pre_claim_snapshot: Dictionary = main.CaptureSnapshot()
	var timber_before_claim: int = _count(main.CaptureSnapshot().characters[0].inventory, "Timber")
	var player: CharacterBody2D = main.get_node("World/Player")
	player.global_position = chest.global_position + Vector2(0, 47)
	await process_frame
	Input.action_press("move_up")
	var blocked_by_chest := false
	for frame in range(38):
		await physics_frame
		for index in range(player.get_slide_collision_count()):
			var collider := player.get_slide_collision(index).get_collider() as Node
			if collider != null and str(collider.name) == "ChestBody": blocked_by_chest = true
	Input.action_release("move_up")
	if not blocked_by_chest or player.global_position.y <= chest.global_position.y:
		_fail("Walking north passed into the chest instead of hitting its solid base")
		return
	if not main.TryPickupItemAtWorldPosition(chest.global_position + Vector2(0, -28)):
		_fail("The visible chest lid did not receive the click")
		return
	await process_frame
	if not chest.IsUsed:
		_fail("Clicking the chest did not open it")
		return
	var animated_rewards := 0
	for node in main.get_node("World").get_children():
		if node is Sprite2D and str(node.name).begins_with("ChestReward"): animated_rewards += 1
	if animated_rewards < 1 or main.get_node_or_null("Sound/ChestOpen") == null:
		_fail("Chest did not project loot animation and its dedicated cue")
		return
	var output := OS.get_environment("ABYSSAL_FEEDBACK_SHOTS")
	if not output.is_empty():
		for frame in range(13): await process_frame
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(output.path_join("chest-reward.png"))
	var claimed_snapshot: Dictionary = main.CaptureSnapshot()
	var claimed_items: Array = claimed_snapshot.characters[0].inventory
	var timber_after_claim := _count(claimed_items, "Timber")
	if timber_after_claim != timber_before_claim + 1:
		_fail("Floor 1 chest did not award exactly one Timber")
		return
	if not main.get_node("PersistenceBridge").SaveSnapshot(claimed_snapshot):
		_fail("Could not save claimed chest")
		return
	main.queue_free()
	await process_frame
	main = await _new_main(scene)
	if not main.get_node("PersistenceBridge").RestoreFromDisk():
		_fail("Fresh Main did not restore the saved chest world")
		return
	await process_frame
	chest = _chest(main)
	if chest == null or not chest.IsUsed or str(chest.Kind) != "chest":
		_fail("Reload did not project the opened chest as open scenery")
		return
	if not _check_placement(main, "process restart"): return
	claimed_snapshot = main.CaptureSnapshot()
	claimed_items = claimed_snapshot.characters[0].inventory
	if _count(claimed_items, "Timber") != timber_after_claim:
		_fail("Reload duplicated or removed chest loot")
		return
	# Leave the unfinished floor through its actual recall marker and come back through the stair.
	# A fresh generation gets one fresh sealed chest; its claim is still one-shot within that visit.
	var previous_generation := int(claimed_snapshot.floors["1"].generation)
	player = main.get_node("World/Player")
	player.global_position = main.get_node("World/Marker_recall_1").global_position
	await process_frame
	main.InteractNearest()
	await process_frame
	if main.CurrentFloor != 0:
		_fail("Recall did not return from the unfinished floor")
		return
	player = main.get_node("World/Player")
	player.global_position = main.get_node("World/Marker_stair_0").global_position
	await process_frame
	main.InteractNearest()
	await process_frame
	await process_frame
	chest = _chest(main)
	if int(main.CaptureSnapshot().floors["1"].generation) != previous_generation + 1:
		_fail("Returning to an unfinished floor did not create a new generation")
		return
	if chest == null or chest.IsUsed or not _check_placement(main, "fresh generation"): return
	if _count(main.CaptureSnapshot().characters[0].inventory, "Timber") != timber_after_claim:
		_fail("Generating a new chest changed inventory before it was opened")
		return
	player = main.get_node("World/Player")
	player.global_position = chest.global_position + Vector2(-43, 10)
	await process_frame
	main.InteractNearest()
	await process_frame
	var fresh_claim: Dictionary = main.CaptureSnapshot()
	var fresh_timber := _count(fresh_claim.characters[0].inventory, "Timber")
	if not chest.IsUsed or fresh_timber != timber_after_claim + 1:
		_fail("Freshly generated chest did not grant exactly one claim")
		return
	main.InteractNearest()
	await process_frame
	if _count(main.CaptureSnapshot().characters[0].inventory, "Timber") != fresh_timber:
		_fail("Opened chest duplicated its reward on the same visit")
		return
	# Simulate a pre-chest save: migrate it by creating one new persistent chest, then claim it once.
	var legacy: Dictionary = pre_claim_snapshot.duplicate(true)
	var old_markers: Array = legacy.get("persistent_markers", [])
	var migrated_markers: Array = []
	for marker in old_markers:
		if str(marker.get("kind", "")) != "chest": migrated_markers.append(marker)
	legacy["persistent_markers"] = migrated_markers
	main.RestoreSnapshot(legacy)
	await process_frame
	chest = _chest(main)
	if chest == null or chest.IsUsed or not _check_placement(main, "old save migration"): return
	var before_migration_claim: int = _count(main.CaptureSnapshot().characters[0].inventory, "Timber")
	player = main.get_node("World/Player")
	player.global_position = chest.global_position + Vector2(-43, 10)
	await process_frame
	main.InteractNearest()
	await process_frame
	if not chest.IsUsed or _count(main.CaptureSnapshot().characters[0].inventory, "Timber") != before_migration_claim + 1:
		_fail("Migrated old-save chest did not award exactly one claim")
		return
	var migrated_claim: Dictionary = main.CaptureSnapshot()
	main.RestoreSnapshot(migrated_claim)
	await process_frame
	if _chest(main) == null or not _chest(main).IsUsed:
		_fail("Migrated chest did not remain open after another restore")
		return
	if _count(main.CaptureSnapshot().characters[0].inventory, "Timber") != before_migration_claim + 1:
		_fail("Migrated chest claim duplicated after restore")
		return
	print("PASS: solid chest base, click and nearest-marker interactions, disk reload, open projection, fresh-generation sealed chest, walkable placement, one claim per visit, and old-save migration")
	quit(0)
