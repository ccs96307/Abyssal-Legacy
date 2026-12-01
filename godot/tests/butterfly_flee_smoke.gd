extends SceneTree

## Run from godot/:
## DOTNET_ROOT=../tools/dotnet PATH=../tools/dotnet:$PATH ../tools/godot/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64 --headless --fixed-fps 60 --path . --script res://tests/butterfly_flee_smoke.gd -- --camp

var failures: Array[String] = []

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	if not OS.get_cmdline_user_args().has("--camp"):
		_fail("Pass --camp after --")
		_finish()
		return
	var main_scene := load("res://Scenes/Main.tscn") as PackedScene
	var main := main_scene.instantiate()
	main.WorldSeed = 71337
	root.add_child(main)
	await process_frame
	await process_frame
	var player := get_first_node_in_group("player") as Node2D
	var flower := root.get_node("Main/World/WesternFlowers") as Node2D
	var wildlife := root.get_node("Main/World/CampWildlife") as Node2D
	if player == null or flower == null or wildlife == null:
		_fail("Main camp did not create player, registered flower and wildlife")
		_finish()
		return
	var butterflies := [wildlife.get_node("Butterfly1") as Sprite2D, wildlife.get_node("Butterfly2") as Sprite2D]
	var atmosphere := main.get_node("World/CampAtmosphere")
	# At 3s both butterflies are flying between other flowers. Cutting HillsideFlowers
	# must keep their later route from treating that empty perch as a destination.
	while float(atmosphere.get("elapsed")) < 3.0: await physics_frame
	var hillside := root.get_node("Main/World/HillsideFlowers") as Node2D
	await _swing_at(player, hillside)
	_check(bool(hillside.get("IsCut")), "live blade input cuts HillsideFlowers while both butterflies are in flight")
	for _i in range(150): await physics_frame
	_check(butterflies[0].visible and butterflies[1].visible, "cutting an unoccupied flower does not scare unrelated butterflies")
	for _i in range(480): await physics_frame
	for i in range(2):
		if butterflies[i].visible:
			_check(butterflies[i].position.distance_to(Vector2(89,-95)) > 12,
				"butterfly %d does not later hover over the empty hillside flower" % (i + 1))
	main.queue_free()
	await process_frame
	main = (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 71337
	root.add_child(main)
	await process_frame
	await process_frame
	player = get_first_node_in_group("player") as Node2D
	flower = root.get_node("Main/World/WesternFlowers") as Node2D
	wildlife = root.get_node("Main/World/CampWildlife") as Node2D
	butterflies = [wildlife.get_node("Butterfly1") as Sprite2D, wildlife.get_node("Butterfly2") as Sprite2D]
	atmosphere = main.get_node("World/CampAtmosphere")
	# Place the hero 30px west of the live clump and send a normal mouse swing east.
	player.global_position = flower.global_position + Vector2(-30, 0)
	player.set("Velocity", Vector2.ZERO)
	await _swing_at(player, flower)
	if not bool(flower.get("IsCut")):
		_fail("Live blade input did not cut WesternFlowers")
		_finish()
		return
	var initial := [butterflies[0].position, butterflies[1].position]
	var departure_time: float = float(atmosphere.get("elapsed"))
	var departure_start: Vector2 = butterflies[1].position
	var max_distance := [0.0, 0.0]
	var mid_departure := Vector2.ZERO
	for frame in range(150):
		await physics_frame
		for i in range(2):
			if butterflies[i].visible:
				max_distance[i] = maxf(max_distance[i], butterflies[i].position.distance_to(initial[i]))
		if frame == 71:
			mid_departure = butterflies[1].position
	var hidden_count := 0
	for i in range(2):
		if not butterflies[i].visible:
			hidden_count += 1
			_check(max_distance[i] > 70.0, "departing butterfly %d flies visibly high and far before fading" % (i + 1))
		elif max_distance[i] < 0.1:
			_fail("butterfly %d unexpectedly stood still" % (i + 1))
	_check(hidden_count == 1, "only the butterfly heading to the cut flower departs and disappears")
		# Let the orbit schedule run beyond its full 8.5s leg: a cut flower must never receive a later hover.
	for _i in range(420): await physics_frame
	for i in range(2):
		if butterflies[i].visible:
			_check(butterflies[i].position.distance_to(Vector2(-73,72)) > 12,
				"butterfly %d does not hover over the empty cut flower" % (i + 1))
	var departed := 1 if not butterflies[0].visible else 2
	print("PASS: live blade cut at elapsed %.3fs; Butterfly%d starts %s, at +1.2s %s, and hides after 2.4s; other butterfly remains visible" % [departure_time, departed, departure_start, mid_departure])
	_finish()

func _swing_at(player: Node2D, flower: Node2D) -> void:
	player.global_position = flower.global_position + Vector2(-30, 0)
	player.set("Velocity", Vector2.ZERO)
	var point: Vector2 = root.get_canvas_transform() * (player.global_position + Vector2.RIGHT * 100)
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	root.push_input(motion, true)
	await physics_frame
	var click := InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_LEFT
	click.pressed = true
	click.position = point
	click.global_position = point
	root.push_input(click, true)
	for _i in range(45):
		await physics_frame
		if bool(flower.get("IsCut")): break
	click.pressed = false
	root.push_input(click, true)

func _check(ok: bool, message: String) -> void:
	if not ok: _fail(message)

func _fail(message: String) -> void:
	failures.append(message)
	push_error(message)

func _finish() -> void:
	if failures.is_empty():
		print("PASS: live camp flower cut drives butterfly departure and prevents empty-air hover")
		quit(0)
	else:
		quit(1)
