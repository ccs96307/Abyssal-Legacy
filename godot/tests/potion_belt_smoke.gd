extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _check(condition: bool, problem: String) -> bool:
	if condition: return true
	push_error(problem)
	quit(1)
	return false

func _key(key: Key) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = key
		event.pressed = down
		root.push_input(event, true)
		await process_frame

func _run() -> void:
	var game := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var bridge := game.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-belt-%d/world.json" % OS.get_process_id())
	root.add_child(game)
	await process_frame
	game.StartNewWorld("Belt QA")
	await process_frame
	var belt := game.find_child("PotionBelt", true, false) as Control
	var potion_button := belt.find_child("PotionSlotQ", true, false) as Button
	if not _check(belt.visible and potion_button != null and potion_button.icon != null and potion_button.text.contains("3"),
		"HUD did not show one Q slot with the shared three-potion stock"): return
	var player := game.get_node("World/Player") as Node2D
	var health := player.get_node("Health")
	health.Restore(21.0, 74.0)
	await _key(KEY_4)
	if not _check(health.CurrentHealth == 55 and game.CaptureSnapshot().characters[0].inventory.count("Healing Draught") == 2,
		"Legacy number alias did not use the shared potion stock"): return
	await _key(KEY_2)
	if not _check(health.CurrentHealth == 74 and game.CaptureSnapshot().characters[0].inventory.count("Healing Draught") == 1,
		"Filled shortcut failed to consume one potion and heal"): return
	await _key(KEY_1)
	if not _check(health.CurrentHealth == 74 and game.CaptureSnapshot().characters[0].inventory.count("Healing Draught") == 1,
		"Using the belt at full health consumed a potion"): return
	health.Restore(21.0, 74.0)
	await _key(KEY_Q)
	if not _check(health.CurrentHealth == 55 and game.CaptureSnapshot().characters[0].inventory.count("Healing Draught") == 0,
		"Q did not use the same healing draught mechanic as the belt"): return
	health.Restore(21.0, 74.0)
	await _key(KEY_Q)
	if not _check(health.CurrentHealth == 21 and game.CaptureSnapshot().characters[0].inventory.count("Healing Draught") == 0,
		"Q consumed or healed without a draught in the backpack"): return
	var output := OS.get_environment("ABYSSAL_FEEDBACK_SHOTS")
	if not output.is_empty():
		for i in range(10): await process_frame
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(output.path_join("belt.png"))
	var inventory_case: Dictionary = game.CaptureSnapshot()
	inventory_case.characters[0].inventory.append("Rustbound Sword")
	inventory_case.characters[0].inventory.append("Rustbound Sword")
	game.RestoreSnapshot(inventory_case)
	await process_frame
	var restored: Dictionary = game.CaptureSnapshot()
	var copies := 0
	for key in restored.characters[0].inventory:
		if not restored.weapon_rolls.has(key): continue
		var weapon = JSON.parse_string(restored.weapon_rolls[key])
		if weapon.BaseName == "Rustbound Sword" and weapon.Affixes.is_empty(): copies += 1
	if not _check(copies == 2 and restored.characters[0].equipment.weapon == "Rustbound Sword",
		"Old identical swords did not become two independent, plain weapon instances"): return
	print("PASS: single Q stock slot, Q and number aliases, empty stock, full-health guard, and independent legacy weapons")
	quit(0)
