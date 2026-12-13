extends SceneTree

## Exercises optional dungeon event choices through the normal campaign and UI,
## then verifies deterministic placement, retry behavior, one-shot rewards and save reload.

var _save_path := ""
var _campaign_nonce := 0
var _scene: PackedScene

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _new_campaign(seed: int) -> Node:
	_campaign_nonce += 1
	_save_path = "/tmp/abyssal-event-choice-smoke-%d-%d/world.json" % [OS.get_process_id(), _campaign_nonce]
	var main := _scene.instantiate()
	main.WorldSeed = seed
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(_save_path)
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Event QA")
	await process_frame
	var stair := main.get_node("World/Marker_stair_0") as Node2D
	main.get_node("World/Player").global_position = stair.global_position
	await physics_frame
	main.InteractNearest()
	await process_frame
	if main.CurrentFloor != 1:
		_fail("Normal campaign stair did not enter Floor 1")
	return main

func _event_markers(main: Node) -> Array:
	var result: Array = []
	for child in main.get_node("World").get_children():
		if child.get("Kind") == "dungeon_event": result.append(child)
	return result

func _site_digest(main: Node) -> Array[String]:
	var result: Array[String] = []
	for marker in _event_markers(main):
		var point: Vector2 = marker.global_position
		result.append("%s|%.2f|%.2f" % [str(marker.MarkerId), point.x, point.y])
	result.sort()
	return result

func _buttons(node: Node, result: Array[Button]) -> void:
	if node is Button and node.is_visible_in_tree(): result.append(node)
	for child in node.get_children(): _buttons(child, result)

func _click_choice(main: Node, expected_count: int, index: int) -> bool:
	var overlay := main.get_node("GameUI/UIRoot/Overlay")
	var choices: Array[Button] = []
	_buttons(overlay, choices)
	if choices.size() != expected_count:
		_fail("Event choice overlay exposed %d selectable buttons; expected %d" % [choices.size(), expected_count])
		return false
	choices[index].pressed.emit()
	await process_frame
	return true

func _interact_event(main: Node, marker: Node2D) -> void:
	main.get_node("World/Player").global_position = marker.global_position
	await physics_frame
	main.InteractNearest()
	await process_frame

func _coin_count(main: Node) -> int:
	return int(main.CaptureSnapshot().characters[0].coins)

func _run_choice(main: Node, kind: String, take_amulet := false) -> bool:
	var chosen: Node2D
	for marker in _event_markers(main):
		if str(marker.MarkerId).ends_with("-" + kind): chosen = marker as Node2D
	if chosen == null:
		_fail("Floor 1 generation did not place the required optional event: " + kind)
		return false
	var player: Node2D = main.get_node("World/Player")
	var health = player.get_node("Health")
	health.Restore(health.MaxHealth - 35.0, health.MaxHealth)
	var coins_before := _coin_count(main)
	var inventory_before: Array = main.CaptureSnapshot().characters[0].inventory
	await _interact_event(main, chosen)
	if not await _click_choice(main, 4, 2): return false
	if chosen.IsUsed:
		_fail("Leaving an event consumed it before a choice")
		return false
	await _interact_event(main, chosen)
	if not await _click_choice(main, 4, 1 if kind == "cistern" or take_amulet else 0): return false
	if not chosen.IsUsed:
		_fail("Selecting an event option did not resolve its marker")
		return false
	var hp_after: float = health.CurrentHealth
	var coins_after := _coin_count(main)
	var claimed: Dictionary = main.CaptureSnapshot()
	var amulet_id := ""
	if kind == "cistern":
		if coins_after != coins_before + 22 or hp_after >= health.MaxHealth - 35.0:
			_fail("Cistern purse choice did not award its coins and bounded damage")
			return false
	elif take_amulet:
		var inventory_after: Array = claimed.characters[0].inventory
		for item_id in inventory_after:
			if not inventory_before.has(item_id):
				amulet_id = str(item_id)
		if inventory_after.size() != inventory_before.size() + 1 or not str(claimed.gear_rolls.get(amulet_id, "")).contains("Silver Amulet") \
		or hp_after >= health.MaxHealth - 35.0 or coins_after != coins_before:
			_fail("Reliquary risk choice did not add a rolled Silver Amulet and apply damage")
			return false
	else:
		if coins_after != coins_before or hp_after <= health.MaxHealth - 35.0:
			_fail("Reliquary prayer choice did not restore health without coins")
			return false
	# Exercise the public resolver directly after use; the durable used bit must gate it.
	main.ResolveDungeonEvent(chosen)
	await process_frame
	if _coin_count(main) != coins_after or health.CurrentHealth != hp_after \
	or main.CaptureSnapshot().characters[0].inventory != claimed.characters[0].inventory:
		_fail("Public event resolution awarded its effect more than once")
		return false
	var claimed_id := str(chosen.MarkerId)
	if not main.get_node("PersistenceBridge").SaveSnapshot(claimed):
		_fail("Could not save the resolved dungeon event")
		return false
	main.queue_free()
	await process_frame
	main = _scene.instantiate()
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(_save_path)
	root.add_child(main)
	await process_frame
	if not bridge.RestoreFromDisk():
		_fail("Could not reload the event save")
		return false
	await process_frame
	var restored: Node2D
	for marker in _event_markers(main):
		if str(marker.MarkerId) == claimed_id: restored = marker as Node2D
	if restored == null or not restored.IsUsed:
		_fail("Resolved event ID/state did not survive save and reload")
		return false
	if _coin_count(main) != coins_after:
		_fail("Event save reload changed or duplicated its coin result")
		return false
	if take_amulet:
		var restored_snapshot: Dictionary = main.CaptureSnapshot()
		if restored_snapshot.characters[0].inventory.count(amulet_id) != 1 \
		or restored_snapshot.gear_rolls.get(amulet_id) != claimed.gear_rolls.get(amulet_id):
			_fail("Event save reload changed or duplicated its amulet")
			return false
	main.queue_free()
	await process_frame
	return true

func _run() -> void:
	_scene = load("res://Scenes/Main.tscn") as PackedScene
	if _scene == null:
		_fail("Could not load the campaign scene")
		return
	var seen := {"cistern": false, "reliquary": false}
	var choice_seed := {"cistern": 0, "reliquary": 0}
	var verified_seeds := 0
	for seed in [5904289, 190418, 482915, 61137, 738293, 123019]:
		verified_seeds += 1
		var main := await _new_campaign(seed)
		var first := _site_digest(main)
		if _event_markers(main).size() not in [5, 6]:
			_fail("Normal Floor 1 did not generate five or six optional event sites")
			return
		var saved: Dictionary = main.CaptureSnapshot()
		main.RestoreSnapshot(saved)
		await process_frame
		if _site_digest(main) != first:
			_fail("Restoring an in-floor snapshot changed deterministic event IDs or sites")
			return
		for marker in _event_markers(main):
			for kind in ["cistern", "reliquary"]:
				if str(marker.MarkerId).ends_with("-" + kind) and not seen[kind]:
					seen[kind] = true
					choice_seed[kind] = seed
		main.queue_free()
		await process_frame
		if verified_seeds >= 3 and seen.cistern and seen.reliquary: break
	if not seen.cistern or not seen.reliquary:
		_fail("Seed set did not expose both new optional event types: " + str(seen))
		return
	for kind in ["cistern", "reliquary"]:
		var main := await _new_campaign(choice_seed[kind])
		if not await _run_choice(main, kind): return
	var main := await _new_campaign(choice_seed.reliquary)
	if not await _run_choice(main, "reliquary", true): return
	print("PASS: deterministic event sites, visible choices, cancel/retry, one-shot effects, and disk reload of coins and the rolled amulet")
	quit(0)
