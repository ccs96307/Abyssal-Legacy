extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	root.add_child(main)
	await process_frame
	main.WorldSeed = 5904289
	var selected: Node2D
	for i in range(80):
		var enemy := (load("res://Scenes/CombatEnemy.tscn") as PackedScene).instantiate() as Node2D
		enemy.name = "EliteProbe_%d" % i
		enemy.set("MoveSpeed", 30.0)
		enemy.set("AttackDamage", 10.0)
		var original_child_count: int = enemy.get_child_count()
		var health := enemy.get_node("Health")
		health.set("MaxHealth", 40.0)
		health.set("CurrentHealth", 40.0)
		main.add_child(enemy)
		await process_frame
		main.ApplyEliteRoll(enemy, "elite-smoke-%d" % i, 2)
		if enemy.get_child_count() > original_child_count:
			selected = enemy
			break
		await process_frame
		enemy.queue_free()
	if selected == null:
		_fail("Deterministic elite selection produced no test elite")
		return
	var modified: bool = float(selected.get("AttackDamage")) != 10.0 or float(selected.get("MoveSpeed")) != 30.0 or float(selected.get_node("Health").get("MaxHealth")) > 40.0
	if not modified:
		_fail("Elite indicator appeared without any combat-stat modifier")
		return
	if not str(selected.name).begins_with("EliteProbe_"):
		_fail("Elite affix changed the stable enemy node name")
		return
	print("PASS: deterministic elite received a live combat modifier and visible indicator")
	quit(0)
