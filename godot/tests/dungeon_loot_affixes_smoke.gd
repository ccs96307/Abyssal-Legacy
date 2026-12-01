extends SceneTree

var save_path := "/tmp/abyssal-dungeon-loot-%d/world.json" % OS.get_process_id()

func _initialize() -> void:
	call_deferred("_run")

func _check(condition: bool, why: String) -> bool:
	if condition: return true
	push_error(why)
	quit(1)
	return false

func _new_main() -> Node:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(save_path)
	root.add_child(main)
	var gear := main.get_node("GameUI/UIRoot/SettingsGear") as Button
	if gear.tooltip_text == "設定":
		gear.pressed.emit()
		(main.find_child("LanguageToggle", true, false) as Button).pressed.emit()
		(main.find_child("CloseSettings", true, false) as Button).pressed.emit()
	return main

func _key(key: Key) -> void:
	if key == KEY_E:
		Input.action_press("interact")
		await process_frame
		await process_frame
		Input.action_release("interact")
		await process_frame
		return
	var event := InputEventKey.new()
	event.keycode = key
	event.pressed = true
	root.push_input(event, true)
	await process_frame
	event = InputEventKey.new()
	event.keycode = key
	root.push_input(event, true)
	await process_frame

func _marker(main: Node, id: String) -> Node2D:
	return main.get_node_or_null("World/Marker_" + id.replace("-", "_")) as Node2D

func _run() -> void:
	var main := _new_main()
	main.StartNewWorld("Loot QA")
	await process_frame
	main.get_node("World/Player").global_position = _marker(main, "stair-0").global_position
	await process_frame
	await _key(KEY_E)
	if not _check(main.CurrentFloor == 1, "E did not reach the first dungeon floor"): return
	var player := main.get_node("World/Player") as Node2D
	var spawn := player.global_position
	var prepared := 0
	var offsets := [Vector2(-47, -34), Vector2(-15, -43), Vector2(21, -36),
		Vector2(44, -16), Vector2(51, 24), Vector2(14, 48), Vector2(-25, 38), Vector2(-53, 17)]
	for foe in get_nodes_in_group("damageable"):
		if not str(foe.name).begins_with("enemy-1-"): continue
		foe.set_physics_process(false)
		foe.global_position = spawn + offsets[prepared]
		foe.get_node("Health").CurrentHealth = 1
		prepared += 1
		if prepared == offsets.size(): break
	await _key(KEY_F)
	await physics_frame
	await process_frame
	var snapshot: Dictionary = main.CaptureSnapshot()
	var coins: Array[Dictionary] = []
	var supplies: Array[Dictionary] = []
	for drop in snapshot.persistent_markers:
		if drop.kind == "coins": coins.append(drop)
		if str(drop.id).begins_with("drop-supply-"): supplies.append(drop)
	if not _check(prepared >= 4 and coins.size() == prepared, "Every defeated foe should drop gold"): return
	if not _check(not snapshot.weapon_rolls.is_empty() and snapshot.weapon_rolls.size() < prepared
		and not supplies.is_empty() and supplies.size() < prepared, "Expected a mix of probabilistic weapons and supplies"): return

	var coin: Dictionary = coins[0]
	var coin_marker := _marker(main, coin.id)
	await _key(KEY_E)
	if not _check(_marker(main, coin.id) != null and main.CaptureSnapshot().characters[0].coins == 0,
		"Ground loot should require touching, including when E is pressed nearby"): return
	player.global_position = coin_marker.global_position
	await process_frame
	await process_frame
	snapshot = main.CaptureSnapshot()
	if not _check(_marker(main, coin.id) == null and snapshot.characters[0].coins == coin.amount, "Touch did not collect the correct amount of nearby gold"): return

	var weapon_id: String = snapshot.weapon_rolls.keys()[0]
	var weapon := _marker(main, weapon_id)
	if not _check(weapon != null, "Rolled weapon had no ground marker"): return
	if not _check(not main.TryPickupItemAtWorldPosition(weapon.global_position),
		"Clicking a weapon should not collect it from a distance"): return
	player.global_position = weapon.global_position
	await process_frame
	await process_frame
	snapshot = main.CaptureSnapshot()
	if not _check(_marker(main, weapon_id) == null and weapon_id in snapshot.characters[0].inventory,
		"Picking up the weapon did not move its exact instance into the pack"): return
	var base_name: String = JSON.parse_string(snapshot.weapon_rolls[weapon_id]).BaseName

	# Put a known curse next to two possible targets to detect amplification of the wrong neighbor.
	snapshot.weapon_rolls[weapon_id] = JSON.stringify({"BaseName": base_name, "Affixes": ["keen", "lead_weight", "heavy"]})
	main.RestoreSnapshot(snapshot)
	await process_frame
	await _key(KEY_B)
	var panel := main.get_node("GameUI/UIRoot/InventoryPanel")
	var cell: Button
	for child in panel.find_children("*", "Button", true, false):
		if base_name in child.tooltip_text:
			cell = child
			break
	if not _check(cell != null, "B did not expose the weapon's display name in the pack"): return
	cell.pressed.emit()
	var card := panel.find_child("WeaponAffixes", true, false) as Control
	var curse_line := ""
	for label in card.find_children("*", "Label", true, false):
		if "Lead Weight" in label.text: curse_line = label.text
	if not _check(card.visible and "16 percentage points" in curse_line and "Keen" in curse_line,
		"Tooltip did not describe the effective bonus of the immediately preceding affix"): return
	panel.find_child("Slot_weapon", true, false).pressed.emit()
	await process_frame
	player = main.get_node("World/Player") as Node2D
	snapshot = main.CaptureSnapshot()
	if not _check(snapshot.characters[0].equipment.weapon == weapon_id and is_equal_approx(player.MeleeCriticalChance, 0.16)
		and is_equal_approx(player.DodgeCost, 29.7), "Equipping the cursed drop did not change live combat stats"): return
	var baseline_damage: float = player.AttackDamage
	var bases := {"Ironbound Blade": 17.0, "Moonlit Blade": 16.0, "Ashen Blade": 16.5,
		"Wayfarer Blade": 15.0, "Deepstone Blade": 18.0, "Stormworn Blade": 16.0,
		"Ratfang Dagger": 13.0, "Wayfarer Staff": 18.0, "Deepstone Greatsword": 22.0}
	var scaled_base: float = bases[base_name] + (snapshot.characters[0].level - 1) * 2.0
	if not _check(is_equal_approx(baseline_damage, scaled_base * 1.15),
		"Amplifying the preceding affix also affected the following affix"): return
	var expected_roll: String = snapshot.weapon_rolls[weapon_id]
	if not _check(main.get_node("PersistenceBridge").SaveSnapshot(snapshot), "Unable to save affixes and gold"): return
	main.queue_free()
	await process_frame
	main = _new_main()
	if not _check(main.get_node("PersistenceBridge").RestoreFromDisk(), "Unable to reload affixes and gold"): return
	await process_frame
	snapshot = main.CaptureSnapshot()
	player = main.get_node("World/Player") as Node2D
	if not _check(snapshot.weapon_rolls[weapon_id] == expected_roll and snapshot.characters[0].equipment.weapon == weapon_id
		and snapshot.characters[0].coins == coin.amount and _marker(main, coin.id) == null
		and is_equal_approx(player.AttackDamage, baseline_damage) and is_equal_approx(player.MeleeCriticalChance, 0.16),
		"Reload changed the equipped weapon, roll, derived stats or collected gold"): return

	snapshot.weapon_rolls[weapon_id] = JSON.stringify({"BaseName": base_name, "Affixes": ["keen", "hollowing", "heavy"]})
	main.RestoreSnapshot(snapshot)
	await process_frame
	player = main.get_node("World/Player") as Node2D
	if not _check(is_equal_approx(player.MeleeCriticalChance, 0.08) and is_equal_approx(player.DodgeCost, 22)
		and is_equal_approx(player.StaminaRecoveryMultiplier, 0.7)
		and is_equal_approx(player.AttackDamage, baseline_damage / 1.15 * 1.30),
		"The following-affix curse amplified the wrong effect or failed to apply its cost"): return

	snapshot.weapon_rolls[weapon_id] = JSON.stringify({"BaseName": base_name, "Affixes": ["heavy", "blood_price"]})
	main.RestoreSnapshot(snapshot)
	await process_frame
	player = main.get_node("World/Player") as Node2D
	if not _check(is_equal_approx(player.AttackDamage, baseline_damage + 12.0 * 1.15)
		and is_equal_approx(player.get_node("Health").DamageTakenMultiplier, 1.2),
		"Blood Price did not strengthen the weapon base and increase damage taken"): return

	var stair := _marker(main, "stair-1")
	player.global_position = stair.global_position
	await process_frame
	await _key(KEY_E)
	snapshot = main.CaptureSnapshot()
	if not _check(main.CurrentFloor == 2 and snapshot.weapon_rolls.has(weapon_id)
		and snapshot.characters[0].coins == coin.amount, "Leaving the unfinished floor removed already claimed loot"): return
	for drop in snapshot.persistent_markers:
		if not _check(drop.floor != 1 or not str(drop.id).begins_with("drop-"),
			"Unclaimed drops from the discarded floor instance were retained"): return
	print("PASS: touch pickup for gold and probabilistic drops, ordered curse UI and combat math, save and fresh restore")
	main.queue_free()
	call_deferred("_finish")

func _finish() -> void:
	await process_frame
	await process_frame
	var gc_probe := ManagedGarbageCollectionProbe.new()
	root.add_child(gc_probe)
	gc_probe.CollectAndWaitForFinalizers()
	await process_frame
	gc_probe.CollectAndWaitForFinalizers()
	gc_probe.queue_free()
	await process_frame
	quit(0)
