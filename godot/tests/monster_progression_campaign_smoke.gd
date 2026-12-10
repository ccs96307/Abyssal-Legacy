extends SceneTree

var _save_path := "/tmp/abyssal-monster-growth-%d/world.json" % OS.get_process_id()

func _initialize() -> void:
	call_deferred("_run")

func require(ok: bool, message: String) -> bool:
	if ok: return true
	push_error(message)
	quit(1)
	return false

func new_campaign() -> Node:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(_save_path)
	root.add_child(main)
	return main

func enter_first_floor(main: Node) -> void:
	var stair := main.get_node("World/Marker_stair_0") as Node2D
	main.get_node("World/Player").global_position = stair.global_position
	main.InteractNearest()
	await process_frame

func _run() -> void:
	var main := new_campaign()
	await process_frame
	main.StartNewWorld("Monster progression QA")
	await enter_first_floor(main)
	var generation_zero := main.get_node("World/enemy-1-0-0") as CharacterBody2D
	var world := generation_zero.get_parent()
	var levels := {}
	for child in world.get_children():
		if not String(child.name).begins_with("enemy-1-0-"): continue
		var level := int(child.get_meta("monster_level", 0))
		if not require(level >= 1 and level <= 5, "Floor 1 creature outside level 1–5"): return
		levels[level] = true
		if child != generation_zero: child.set_physics_process(false)
	if not require(levels.size() == 5, "Seeded floor did not produce a range of monster levels"): return

	var initial_level := int(generation_zero.get_meta("monster_level"))
	var initial_damage := float(generation_zero.get("AttackDamage"))
	var initial_hp := float(generation_zero.get_node("Health").get("MaxHealth"))
	var player := main.get_node("World/Player") as CharacterBody2D
	var health := player.get_node("Health")
	if not require(initial_damage > 10.5, "Giant rat has no base damage increase"): return
	health.Restore(2.0, health.MaxHealth)
	player.global_position = generation_zero.global_position + Vector2(14, 0)
	for _i in 20:
		await physics_frame
		if bool(health.get("IsDead")): break
	if not require(bool(health.get("IsDead")) and int(generation_zero.get_meta("monster_kills", 0)) == 1
		and float(generation_zero.get("AttackDamage")) > initial_damage
		and not str(generation_zero.get_meta("monster_prefix_zh", "")).is_empty(),
		"A lethal real contact hit did not credit and strengthen the rat"): return
	var awarded: Dictionary = JSON.parse_string(main.CaptureSnapshot().monster_effort)
	if not require(awarded.size() == 1 and awarded.has("enemy-1-0-0"), "Campaign did not snapshot the winning rat"): return
	var grown_damage := float(generation_zero.get("AttackDamage"))
	var first_prefix := str(generation_zero.get_meta("monster_prefix_zh"))

	main.queue_free()
	await process_frame
	main = new_campaign()
	await process_frame
	if not require(main.get_node("PersistenceBridge").RestoreFromDisk(), "Monster growth did not reach the campaign save"): return
	await process_frame
	var reopened := main.get_node("World/enemy-1-0-0")
	if not require(int(reopened.get_meta("monster_kills", 0)) == 1
		and is_equal_approx(float(reopened.get("AttackDamage")), grown_damage), "Disk restore changed the rat's effort"): return

	var continued := false
	for node in main.find_children("*", "Button", true, false):
		if node.is_visible_in_tree() and node.text in ["BEGIN A NEW LIFE", "開始新的旅程"]:
			node.pressed.emit()
			continued = true
			break
	if not require(continued, "Saved death did not offer the new traveler"): return
	await process_frame
	await enter_first_floor(main)
	var returning := main.get_node_or_null("World/enemy-1-1-0")
	if not require(returning != null and int(returning.get_meta("monster_kills", 0)) == 1
		and int(returning.get_meta("monster_level", 0)) == initial_level
		and returning.get_node("CreatureAnimator").AssetId == "giant_rat"
		and float(returning.get_node("Health").get("MaxHealth")) > initial_hp
		and is_equal_approx(float(returning.get("AttackDamage")), grown_damage),
		"Unsettled dungeon regeneration replaced the rat's identity or stats"): return

	# A combat NPC opts into faction targeting before joining the world.
	var live_world := main.get_node("World")
	player = live_world.get_node("Player")
	var center: Vector2 = live_world.get_node("DungeonWorld").GetSpawnPosition()
	player.global_position = center + Vector2(0, 70)
	returning.global_position = center
	for enemy in live_world.get_children():
		if enemy != returning and str(enemy.name).begins_with("enemy-"):
			enemy.set_physics_process(false)
			enemy.global_position += Vector2(600, 600)

	var npc := Node2D.new()
	npc.add_to_group("killable_npc")
	var npc_health: Node = load("res://Combat/HealthComponent.cs").new()
	npc_health.name = "Health"
	npc_health.MaxHealth = 2.0
	npc_health.CurrentHealth = 2.0
	npc.add_child(npc_health)
	npc.position = center + Vector2(30, -12)
	live_world.add_child(npc)
	for _i in 100:
		await physics_frame
		if bool(npc_health.get("IsDead")): break
	if not require(bool(npc_health.get("IsDead")) and int(returning.get_meta("monster_kills", 0)) == 2,
		"A real killable NPC defeat did not grant effort"): return
	npc.queue_free()

	var rival: Node2D
	for candidate in live_world.get_children():
		if candidate != returning and str(candidate.name).begins_with("enemy-1-") \
			and str(candidate.get_node("CreatureAnimator").AssetId) != "giant_rat":
			rival = candidate as Node2D
			break
	if not require(rival != null, "Could not find a rival for the kill credit check"): return
	var old_xp: int = main.CaptureSnapshot().characters.back().xp
	var rival_hp := rival.get_node("Health")
	rival_hp.Restore(2.0, rival_hp.MaxHealth)
	rival.global_position = returning.global_position + Vector2(21, 0)
	for _i in 120:
		await physics_frame
		if int(returning.get_meta("monster_kills", 0)) == 3: break
	if not require(int(returning.get_meta("monster_kills", 0)) == 3
		and str(returning.get_meta("monster_prefix_zh")) != first_prefix
		and main.CaptureSnapshot().characters.back().xp == old_xp, "Rival kill did not evolve the prefix without awarding hero XP"): return

	var rat_hp := returning.get_node("Health")
	rat_hp.Restore(0.0, rat_hp.MaxHealth)
	rat_hp.Died.emit(main.get_node("World/Player"))
	if not require(JSON.parse_string(main.CaptureSnapshot().monster_effort).is_empty(),
		"A defeated veteran remained in the save and could pass on its growth"): return
	print("PASS authentic rat kill, disk/reload, floor reroll, NPC and rival kill credit, prefix evolution, and veteran death")
	print("QA rat level %d and attack damage %.2f → %.2f after the first kill" % [initial_level, initial_damage, grown_damage])
	main.queue_free()
	await process_frame
	quit(0)
