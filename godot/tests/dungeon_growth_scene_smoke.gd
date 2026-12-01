extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 61137
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-growth-scene-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Growth QA")
	await process_frame
	var stair := main.get_node("World/Marker_stair_0") as Node2D
	main.get_node("World/Player").global_position = stair.global_position
	await physics_frame
	main.InteractNearest()
	await process_frame
	var map := main.get_node("World/DungeonWorld")
	if map.InitialGenerationScheme != 4 or map.GetJailPocketCount() == 0 or map.GetJailGateCount() == 0:
		_fail("New Floor 1 did not generate its irregular rooms and jail pocket")
		return
	var gate: Vector2i = map.GetJailGate(0)
	if map.IsWalkable(gate):
		_fail("Portcullis gate must block movement and enemy placement")
		return
	var found_portcullis := false
	for child in main.get_node("World").get_children():
		if child is Sprite2D and child.texture != null and child.texture.resource_path.ends_with("Portcullis.png"):
			found_portcullis = true
			break
	if not found_portcullis:
		_fail("F1 did not dress its barred pocket with Portcullis.png")
		return
	var torches := 0
	var blockers := 0
	var barrel: Sprite2D
	var barrel_body: StaticBody2D
	var torch: AnimatedSprite2D
	for child in main.get_node("World").get_children():
		if child is StaticBody2D and (child.name == "BarrelFootprint" or child.name == "ColumnFootprint"):
			blockers += 1
			if child.name == "BarrelFootprint" and (barrel_body == null or child.global_position.distance_to(main.get_node("World/Player").global_position) < barrel_body.global_position.distance_to(main.get_node("World/Player").global_position)):
				barrel_body = child
		if child is Sprite2D:
			if child.get_node_or_null("TorchFlame") is AnimatedSprite2D:
				torches += 1
				if torch == null: torch = child.get_node("TorchFlame") as AnimatedSprite2D
			if child.name == "SolidBarrel" and (barrel == null or child.global_position.distance_to(main.get_node("World/Player").global_position) < barrel.global_position.distance_to(main.get_node("World/Player").global_position)):
				barrel = child
	if blockers == 0 or torches == 0:
		_fail("F1 lacked solid tall-prop footprints or animated wall torches")
		return
	if barrel_body == null or barrel == null or not main.get_node("World").y_sort_enabled:
		_fail("F1 did not expose a Y-sorted barrel with a solid footprint")
		return
	if torch == null or not torch.is_playing() or torch.sprite_frames.get_frame_count("burn") != 8:
		_fail("Wall sconces did not play the eight authored flame cels")
		return
	var cel_offsets := {}
	for frame in range(8):
		var cel := torch.sprite_frames.get_frame_texture("burn", frame) as AtlasTexture
		if cel != null and cel.region.size == Vector2(24, 21): cel_offsets[cel.region.position] = true
	if cel_offsets.size() != 8:
		_fail("Wall fire repeated the entire spritesheet instead of individual cels")
		return
	var light: PointLight2D
	for sibling in torch.get_parent().get_children():
		if sibling is PointLight2D: light = sibling
	var first_energy := light.energy if light != null else 0.0
	var first_cel := torch.frame
	var changed_light := false
	var changed_cel := false
	for frame in range(24):
		await physics_frame
		await process_frame
		changed_light = changed_light or (light != null and absf(light.energy - first_energy) > 0.01)
		changed_cel = changed_cel or torch.frame != first_cel
	if not changed_light or not changed_cel:
		_fail("Wall sconce did not visibly change both flame and light")
		return
	var player: Node2D = main.get_node("World/Player")
	player.global_position = barrel_body.global_position + Vector2(0, 60)
	await physics_frame
	_send_key(KEY_W, true)
	for _frame in range(36): await physics_frame
	_send_key(KEY_W, false)
	await physics_frame
	if player.global_position.y < barrel_body.global_position.y + 8:
		_fail("WASD walked through the Catacomb barrel footprint")
		return
	player.global_position = barrel.global_position + Vector2(0, -18)
	await physics_frame
	var capture_dir := OS.get_environment("ABYSSAL_DEPTH_CAPTURE_DIR").strip_edges()
	if not capture_dir.is_empty() and DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		DirAccess.make_dir_recursive_absolute(capture_dir)
		if main.get_viewport().get_texture().get_image().save_png(capture_dir.path_join("catacomb-barrel-behind.png")) != OK:
			_fail("Could not capture the Catacomb barrel occlusion view")
			return
	print("PASS: irregular Floor 1, solid portcullis and barrel, eight unique torch cels and flickering light")
	main.queue_free()
	call_deferred("_finish")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _send_key(keycode: Key, pressed: bool) -> void:
	var event := InputEventKey.new()
	event.keycode = keycode
	event.physical_keycode = keycode
	event.pressed = pressed
	Input.parse_input_event(event)

func _finish() -> void:
	# Release the scene and its managed wrappers before the engine tears down Mono.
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
