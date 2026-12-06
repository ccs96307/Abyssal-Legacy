extends SceneTree

func _initialize():
	call_deferred("run")

func tick(n):
	for i in n: await process_frame

func key(code):
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.physical_keycode = code
		event.pressed = down
		Input.parse_input_event(event)
		await tick(4)

func capture(label):
	var dir := OS.get_environment("TOWN_CAPTURE")
	if dir.is_empty() or DisplayServer.get_name() == "headless": return
	DirAccess.make_dir_recursive_absolute(dir)
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(dir.path_join(label + ".png"))

func fail(message):
	push_error(message)
	quit(1)

func actions_for(direction: Vector2) -> Array[String]:
	var actions: Array[String] = []
	if direction.x > .25: actions.append("move_right")
	elif direction.x < -.25: actions.append("move_left")
	if direction.y > .25: actions.append("move_down")
	elif direction.y < -.25: actions.append("move_up")
	return actions

# Steer instead of teleporting between waypoints, including the sector boundary.
func steer(player: CharacterBody2D, goal: Vector2) -> bool:
	var peak := 0
	for frame in 240:
		var direction := goal - player.position
		if direction.length() < 5:
			print("WALK ",goal," frames ",frame," peak_us ",peak)
			return true
		var actions := actions_for(direction.normalized())
		for action in actions: Input.action_press(action)
		var started := Time.get_ticks_usec()
		await physics_frame
		var elapsed := Time.get_ticks_usec()-started
		if elapsed > 16667: print("SLOW ",frame," ",player.position," us ",elapsed)
		peak = maxi(peak,elapsed)
		for action in actions: Input.action_release(action)
	print("STUCK ",player.position," GOAL ",goal)
	await capture("stuck")
	return false

func drive(player: CharacterBody2D, target: Vector2, max_frames := 240) -> bool:
	var direction := player.global_position.direction_to(target)
	var actions := actions_for(direction)
	if actions.is_empty(): return player.global_position.distance_to(target) < 12
	for action in actions: Input.action_press(action)
	for frame in max_frames:
		await physics_frame
		if player.global_position.distance_to(target) < 10: break
	for action in actions: Input.action_release(action)
	await physics_frame
	return player.global_position.distance_to(target) < 18

func rail_probe(player: CharacterBody2D, center: Vector2, perpendicular: Vector2) -> bool:
	var action := actions_for(perpendicular)[0]
	player.global_position = center
	player.velocity = Vector2.ZERO
	await tick(3)
	Input.action_press(action)
	for i in 20: await physics_frame
	Input.action_release(action)
	await tick(2)
	var moved := (player.global_position - center).dot(perpendicular)
	player.global_position = center
	player.velocity = Vector2.ZERO
	await tick(3)
	print("RAIL ", action, " moved ", moved)
	return moved >= 5 and moved <= 30.0

func run():
	var target := OS.get_environment("MARKET_TOWN")
	if target.is_empty(): return fail("MARKET_TOWN must name the campaign town to visit")
	var seed := int(OS.get_environment("TOWN_SEED")) if OS.has_environment("TOWN_SEED") else 19371
	var main = load("res://Scenes/Main.tscn").instantiate()
	main.WorldSeed = seed
	var persistence = main.get_node("PersistenceBridge")
	persistence.RestoreOnReady = false
	persistence.SaveOnExit = false
	persistence.SetSavePathOverride("/tmp/town-bridge-%d/campaign.json" % OS.get_process_id())
	root.add_child(main)
	await tick(6)
	main.StartNewWorld("Bridge survey")
	await tick(8)
	var world: Node = main.get_node("World")
	var player: CharacterBody2D = world.get_node("Player")
	if not main.VisitCampaignTown(target): return fail("Cannot visit campaign town " + target)
	await tick(12)
	var town := world.get_node_or_null("WorldTown_" + target)
	if town == null: return fail("Visited town node missing: " + target)
	var crossings: PackedVector2Array = town.get_meta("river_crossings")
	if crossings.size() < 2 or crossings.size() % 2 != 0:
		return fail("Expected bridge landing-point pairs")
	for enemy in world.get_children():
		if enemy.scene_file_path == "res://Scenes/CombatEnemy.tscn":
			enemy.process_mode = Node.PROCESS_MODE_DISABLED
			enemy.hide()
	var camera: Camera2D = player.get_node("Camera2D")
	for bridge_index in range(0, crossings.size(), 2):
		var first: Vector2 = crossings[bridge_index]
		var second: Vector2 = crossings[bridge_index + 1]
		var axis := first.direction_to(second)
		if first.distance_to(second) < 40: return fail("Invalid bridge landing pair %d" % (bridge_index / 2))
		first -= axis * 26
		second += axis * 26
		print("Bridge ",first," to ",second)
		player.global_position = first
		player.velocity = Vector2.ZERO
		await tick(6)
		if not await drive(player, second): return fail("Could not cross bridge %d forward" % (bridge_index / 2))
		await tick(12) # Let the streamed neighborhood settle before returning.
		if world.get_node_or_null("WorldTown_" + target) == null: return fail("Town unloaded after bridge crossing")
		if not await drive(player, first): return fail("Could not cross bridge %d back" % (bridge_index / 2))
		await tick(12)
		var middle := (first + second) * .5
		var perpendicular := axis.orthogonal()
		if not await rail_probe(player, middle, perpendicular): return fail("Bridge rail failed on positive side, bridge %d" % (bridge_index / 2))
		if not await rail_probe(player, middle, -perpendicular): return fail("Bridge rail failed on negative side, bridge %d" % (bridge_index / 2))
		if not await drive(player, second): return fail("Could not resume bridge crossing %d" % (bridge_index / 2))
		await tick(12)
		if bridge_index == 0:
			player.global_position=middle
			await tick(210)
			camera.zoom=Vector2.ONE
			await tick(6)
			if main.call("FootstepSurface") != "Wood": return fail("Bridge does not sound wooden")
			await capture("bridge-day-normal")
			camera.zoom=Vector2.ONE*.60
			await tick(6)
			await capture("bridge-day-wide")
			await tick(23)
			await capture("bridge-wind")
			await key(KEY_M)
			await capture("atlas")
			await key(KEY_M)
			await key(KEY_N)
			await key(KEY_N)
			await tick(210)
			await capture("bridge-night-wide")
			camera.zoom=Vector2.ONE
			await tick(6)
			await capture("bridge-night-normal")
			main.RestoreSnapshot(main.CaptureSnapshot())
			await tick(10)
			world=main.get_node("World")
			player=world.get_node("Player")
			town=world.get_node_or_null("WorldTown_" + target)
			if not town or crossings != town.get_meta("river_crossings"): return fail("Restored bridge geometry lost")
			player.global_position=first
			await tick(6)
			if not await drive(player, second): return fail("Restored bridge deck failed walkability check")
			await tick(8)
			print("PASS restored bridge deck")
	print("PASS town bridges: ", crossings.size() / 2, " forward/back crossings, rails, day/night framing and restore")
	main.queue_free()
	await tick(30)
	quit()
