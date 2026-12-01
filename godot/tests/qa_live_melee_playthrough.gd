extends SceneTree

## Uses the PlayerCombatController input action and world aiming against a spawned floor enemy.

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	var path := "/tmp/abyssal-qa-melee/world.json"
	DirAccess.make_dir_recursive_absolute(path.get_base_dir())
	for suffix in ["", ".tmp", ".bak", ".bak.tmp", ".restore.tmp"]:
		if FileAccess.file_exists(path + suffix): DirAccess.remove_absolute(path + suffix)
	bridge.SetSavePathOverride(path)
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Combat QA")
	await process_frame
	main.get_node("World/Player").global_position = main.get_node("World/Marker_stair_0").global_position
	await process_frame
	main.InteractNearest()
	await process_frame
	var player: CharacterBody2D = main.get_node("World/Player")
	var target: CharacterBody2D = null
	for child in main.get_node("World").get_children():
		if str(child.name).begins_with("enemy-1-"):
			target = child
			break
	if target == null:
		push_error("No floor 1 target spawned")
		quit(1)
		return
	# The headless cursor starts at viewport (0,0); position the target in that
	# normal aim arc without disabling the live enemy/player physics.
	player.global_position = target.global_position + Vector2(18, 18)
	await physics_frame
	var health = target.get_node("Health")
	var before: float = health.CurrentHealth
	for hit in range(5):
		Input.action_press("attack")
		for frame in range(12): await physics_frame
		Input.action_release("attack")
		for frame in range(24): await physics_frame
		if not is_instance_valid(target): break
	var after := 0.0 if not is_instance_valid(target) else float(health.CurrentHealth)
	if after >= before:
		push_error("Mouse-aimed LMB attacks did not damage the live floor-1 enemy")
		quit(1)
		return
	print("PASS: in-world LMB input hit live floor enemy (HP %s → %s); player normal combat path observed" % [before, after])
	quit(0)
