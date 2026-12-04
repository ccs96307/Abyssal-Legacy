extends SceneTree

const SEED := 45271
const LAND := Vector2(400, 490)
const BERTH := Vector2(284, 490)
const STREET := Vector2(436, 490)
const SCALE := Vector2(960.0 / 832, .8)

func _initialize() -> void:
	run.call_deferred()

func tick(frames: int) -> void:
	for i in frames: await process_frame

func fail(message: String) -> void:
	push_error(message)
	quit(1)

func capture(label: String) -> void:
	var dir := OS.get_environment("PIER_CAPTURE")
	if dir.is_empty() or DisplayServer.get_name() == "headless": return
	DirAccess.make_dir_recursive_absolute(dir)
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(dir.path_join(label + ".png"))

func input(action: String, pressed: bool) -> void:
	if pressed: Input.action_press(action)
	else: Input.action_release(action)

func walk(player: CharacterBody2D, target: Vector2, action: String, max_frames := 150) -> bool:
	input(action, true)
	for i in max_frames:
		await tick(1)
		if player.global_position.distance_to(target) <= 3.0: break
	input(action, false)
	await tick(3)
	print("walk ", action, " target=", target, " actual=", player.global_position)
	return player.global_position.distance_to(target) < 15

func enemies(world: Node) -> Array:
	var result: Array = []
	for node in world.get_children():
		if node.scene_file_path == "res://Scenes/CombatEnemy.tscn" and node.is_inside_tree(): result.append(node)
	return result

func spacing(world: Node) -> float:
	var pack := enemies(world)
	var gap := INF
	for i in pack.size():
		for j in i:
			gap = minf(gap, pack[i].global_position.distance_to(pack[j].global_position))
	return gap

func run() -> void:
	var main = load("res://Scenes/Main.tscn").instantiate()
	main.WorldSeed = SEED
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/lumenwatch-live-%d/save.json" % OS.get_process_id())
	root.add_child(main)
	await tick(6)
	main.StartNewWorld("Lumenwatch live retreat")
	await tick(8)
	var world = main.get_node("World")
	var player = world.get_node("Player")
	var health = player.get_node("Health")
	if not main.VisitCampaignTown("town-lumenwatch"): return fail("Cannot visit Lumenwatch")
	await tick(20)
	var town: Node2D = world.get_node("WorldTown_town-lumenwatch")
	var axis := LAND.direction_to(BERTH)
	var start: Vector2 = town.global_position + LAND * SCALE - axis * 34
	var tip: Vector2 = town.global_position + BERTH * SCALE - axis * 21
	var street: Vector2 = town.global_position + STREET * SCALE
	player.global_position = start
	await tick(45)
	var live := enemies(world)
	print("seed=", SEED, " start=", start, " tip=", tip, " street=", street, " live_enemies=", live.size())
	if live.is_empty(): return fail("No live CombatEnemy instances at Lumenwatch approach")
	if live.size() != 4: return fail("Expected the full rat pack")
	await capture("01-street-live")
	if not await walk(player, tip, "move_left", 180):
		await capture("02-approach-blocked")
		return fail("Could not reach Lumenwatch berth with live enemies")
	for frame in 250:
		await tick(1)
		if health.CurrentHealth < health.MaxHealth: break
	await tick(85)
	await capture("03-live-at-berth")
	var min_enemy_distance := 999999.0
	for enemy in enemies(world): min_enemy_distance = minf(min_enemy_distance, player.global_position.distance_to(enemy.global_position))
	print("berth player=", player.global_position, " min_enemy_distance=", min_enemy_distance, " hp=", health.CurrentHealth, " enemy_count=", enemies(world).size())
	if min_enemy_distance > 115.0: return fail("Live enemies never approached attack range")
	if health.CurrentHealth >= health.MaxHealth: return fail("No live enemy hit registered before retreat")
	var at_berth := spacing(world)
	print("pack spacing at berth ", at_berth)
	if enemies(world).size() != 4 or at_berth < 32: return fail("Overlapping or missing pursuers")
	var before_roll: Vector2 = player.global_position
	input("move_right", true)
	input("dodge", true)
	await tick(2)
	input("dodge", false)
	await tick(7)
	await capture("03b-mid-roll")
	await tick(11)
	input("move_right", false)
	await tick(15)
	var after_roll: Vector2 = player.global_position
	print("retreat roll before=", before_roll, " after=", after_roll, " displacement=", after_roll-before_roll, " hp=", health.CurrentHealth)
	await capture("04-after-streetward-roll")
	print("pack spacing after roll ", spacing(world))
	if spacing(world) < 32: return fail("Pursuers piled up during escape")
	if after_roll.x <= before_roll.x + 150.0: return fail("Streetward roll did not move the player away from the berth")
	if after_roll.distance_to(tip) < before_roll.distance_to(tip): return fail("Streetward roll moved toward the water")
	if player.global_position.distance_to(street) > 145.0: return fail("Roll escaped the visible street/approach area")
	# Continue retreating under enemy pressure and check forward progress remains possible.
	var retreat_target: Vector2 = player.global_position + Vector2(70, 0)
	if not await walk(player, retreat_target, "move_right", 90):
		await capture("05-retreat-stuck")
		return fail("Player remained overlapped or stuck during retreat")
	var distance_after_retreat: float = player.global_position.distance_to(tip)
	await tick(30)
	await capture("06-retreat-complete")
	if player.global_position.distance_to(tip) < distance_after_retreat - 12.0: return fail("Enemy overlap pulled player back toward the berth")
	if health.IsDead: return fail("Player died during the live retreat regression")
	print("PASS lumenwatch live retreat seed=", SEED)
	main.queue_free()
	await tick(8)
	quit()
