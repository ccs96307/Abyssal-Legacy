extends SceneTree

var save_path := "/tmp/abyssal-attributes-%d/world.json" % OS.get_process_id()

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
	return main

func _hero(main: Node) -> Dictionary:
	return main.CaptureSnapshot().characters[0]

func _key(key: Key) -> void:
	var event := InputEventKey.new()
	event.keycode = key
	event.pressed = true
	root.push_input(event, true)
	await process_frame
	event = InputEventKey.new()
	event.keycode = key
	root.push_input(event, true)
	await process_frame

func _run() -> void:
	var main := _new_main()
	main.StartNewWorld("Attributes QA")
	await process_frame
	var initial := _hero(main)
	if not _check(initial.attribute_points == 0 and initial.strength == 10 and initial.dexterity == 10
			and initial.vitality == 10 and initial.energy == 10, "New adventurer has incorrect attributes"): return
	var stair := main.get_node("World/Marker_stair_0") as Node2D
	main.get_node("World/Player").global_position = stair.global_position
	await process_frame
	main.InteractNearest()
	await process_frame
	if not _check(main.CurrentFloor == 1, "Could not descend through the real entrance stair"): return
	var player := main.get_node("World/Player") as Node2D
	var prepared := 0
	var offsets := [Vector2(47, 20), Vector2(36, -15), Vector2(-16, 42)]
	for foe in get_nodes_in_group("damageable"):
		if not str(foe.name).begins_with("enemy-1-"): continue
		foe.set_physics_process(false)
		foe.global_position = player.global_position + offsets[prepared]
		foe.get_node("Health").CurrentHealth = 1
		prepared += 1
		if prepared == 3: break
	if not _check(prepared == 3, "Could not prepare enemies for the XP test"): return
	await _key(KEY_F)
	await physics_frame
	var levelled := _hero(main)
	if not _check(levelled.level == 2 and levelled.attribute_points == 5, "Enemy kills did not grant five attribute points"): return
	await _key(KEY_I)
	var panel := main.get_node("GameUI/UIRoot/InventoryPanel")
	var cards := panel.find_child("AttributePanel", true, false) as Control
	if not _check(cards != null and cards.is_visible_in_tree(), "I did not open the attributes page"): return
	for stat in ["strength", "dexterity", "vitality", "energy", "energy"]:
		var spend := cards.find_child("Spend_" + stat, true, false) as Button
		if not _check(spend != null and not spend.disabled, "Missing or disabled attribute spend button: " + stat): return
		spend.pressed.emit()
	var budget := _hero(main)
	if not _check(budget.attribute_points == 0 and budget.strength == 11 and budget.dexterity == 11
			and budget.vitality == 11 and budget.energy == 12 and budget.max_hp == levelled.max_hp + 4
			and budget.damage > levelled.damage and budget.mana == levelled.mana + 6, "Allocated attributes did not affect derived stats"): return
	var energy := cards.find_child("Spend_energy", true, false) as Button
	if not _check(energy.disabled, "Zero remaining points did not disable further allocation"): return
	energy.pressed.emit()
	if not _check(_hero(main).energy == 12, "A zero-point spend still raised a stat"): return
	await _key(KEY_ESCAPE)
	if not _check(player.MaximumStamina == 62 and player.DodgeCost < 22 and player.MeleeCriticalChance > 0,
			"Player combat controller did not receive the allocated stats"): return
	var victim: Node2D
	for foe in get_nodes_in_group("damageable"):
		if str(foe.name).begins_with("enemy-1-") and not foe.is_queued_for_deletion():
			victim = foe
			break
	if not _check(victim != null, "No live enemy for the Ember Pulse test"): return
	victim.set_physics_process(false)
	player.global_position = victim.global_position + Vector2(18, 0)
	for tick in range(59): await physics_frame
	var before_cast := _hero(main)
	var hp := float(victim.get_node("Health").CurrentHealth)
	await _key(KEY_F)
	await physics_frame
	await physics_frame
	var cast := _hero(main)
	var did_damage: bool = not is_instance_valid(victim) or victim.get_node("Health").CurrentHealth < hp
	if not _check(absf(cast.mana - before_cast.mana + 16.0) < 0.2 and did_damage,
			"Ember Pulse did not spend mana and hit the nearby enemy"): return
	main.queue_free()
	await process_frame
	var resumed := _new_main()
	if not _check(resumed.get_node("PersistenceBridge").RestoreFromDisk(), "Could not reload the character save"): return
	var loaded := _hero(resumed)
	for stat in ["strength", "dexterity", "vitality", "energy", "attribute_points", "mana"]:
		if not _check(is_equal_approx(float(loaded[stat]), float(cast[stat])), "Changed after reloading: " + stat): return
	resumed.queue_free()
	await process_frame
	print("PASS: campaign earned and spent five points, applied derived stats, cast Ember Pulse and reloaded its attributes")
	call_deferred("_finish")

func _finish() -> void:
	await process_frame
	var gc_probe := ManagedGarbageCollectionProbe.new()
	root.add_child(gc_probe)
	gc_probe.CollectAndWaitForFinalizers()
	await process_frame
	gc_probe.queue_free()
	await process_frame
	quit(0)
