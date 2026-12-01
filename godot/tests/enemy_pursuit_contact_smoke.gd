extends SceneTree

var _failed := false

func _initialize() -> void:
	call_deferred("_run")

func _check(value: bool, message: String) -> void:
	if not value:
		_failed = true
		push_error(message)

func _player(at: Vector2) -> CharacterBody2D:
	var scene := load("res://Actors/Player.tscn") as PackedScene
	var actor := scene.instantiate() as CharacterBody2D
	actor.global_position = at
	return actor

func _enemy(at: Vector2, archetype: int = 0) -> CharacterBody2D:
	var scene := load("res://Scenes/CombatEnemy.tscn") as PackedScene
	var actor := scene.instantiate() as CharacterBody2D
	actor.global_position = at
	actor.call("ConfigureAttackArchetype", archetype)
	return actor

func _wall(at: Vector2, size: Vector2) -> StaticBody2D:
	var body := StaticBody2D.new()
	body.collision_layer = 1
	body.collision_mask = 0
	var shape := CollisionShape2D.new()
	var rectangle := RectangleShape2D.new()
	rectangle.size = size
	shape.shape = rectangle
	body.add_child(shape)
	body.global_position = at
	return body

func _run() -> void:
	var dungeon_script = load("res://Scripts/DungeonWorld.cs")
	var dungeon := dungeon_script.new() as Node2D
	dungeon.name = "DungeonWorld"
	dungeon.set("InitialFloor", 0)
	root.add_child(dungeon)
	await physics_frame
	var start: Vector2 = dungeon.call("GetSpawnPosition")
	var player := _player(start + Vector2(35, 0))
	var chaser := _enemy(start)
	chaser.set("NoticeRange", 80.0)
	chaser.set("MoveSpeed", 60.0)
	root.add_child(player)
	root.add_child(chaser)
	await physics_frame
	_check(bool(chaser.get("IsAlerted")), "enemy acquires a nearby player before obstruction")
	chaser.set("AttackRange", 140.0)
	var wall := _wall(start + Vector2(58, 22), Vector2(12, 80))
	root.add_child(wall)
	player.global_position = start + Vector2(105, 60)
	var before := chaser.global_position
	for i in range(28): await physics_frame
	_check(chaser.global_position.distance_to(player.global_position) > float(chaser.get("NoticeRange")), "test target has stepped outside the acquisition radius")
	_check(bool(chaser.get("IsAlerted")), "enemy retains awareness beyond acquire range while target is occluded")
	_check(chaser.global_position.distance_to(before) > 5.0, "enemy continues pursuit around an obstructing wall")
	_check(not bool(chaser.get("IsTelegraphing")), "enemy does not attack through a wall")
	player.queue_free()
	chaser.queue_free()
	wall.queue_free()
	dungeon.queue_free()
	await process_frame

	# A charging body damages on its actual swept collision path.
	player = _player(Vector2(460, 220))
	var charger := _enemy(Vector2(395, 220), 2)
	charger.set("NoticeRange", 180.0)
	charger.set("AttackRange", 100.0)
	charger.set("TelegraphDuration", 0.1)
	charger.set("ChargeSpeed", 440.0)
	charger.set("Cooldown", 0.0)
	player.add_to_group("charger_test_player")
	charger.set("TargetGroup", "charger_test_player")
	root.add_child(player)
	root.add_child(charger)
	for i in range(36): await physics_frame
	var hp: Node = player.get_node("Health")
	_check(float(hp.get("CurrentHealth")) < float(hp.get("MaxHealth")), "charger shoulder contact damages after real body movement")
	player.queue_free()
	charger.queue_free()
	await process_frame

	# Trigger dodge exactly when the charge launches so the swept body still respects i-frames.
	player = _player(Vector2(660, 320))
	charger = _enemy(Vector2(595, 320), 2)
	charger.set("NoticeRange", 180.0)
	charger.set("AttackRange", 100.0)
	charger.set("TelegraphDuration", 0.1)
	charger.set("ChargeSpeed", 440.0)
	charger.set("Cooldown", 0.0)
	player.add_to_group("charger_dodge_test_player")
	charger.set("TargetGroup", "charger_dodge_test_player")
	var observations := {
		"direction": Vector2.ZERO,
		"sweep_contact_during_iframes": false,
		"charge_started": false,
		"previous_relative": player.global_position - charger.global_position,
	}
	var start_dodge := func(direction: Vector2, pattern: String) -> void:
		if pattern == "charge_line":
			observations["charge_started"] = true
			observations["direction"] = direction
			observations["previous_relative"] = player.global_position - charger.global_position
			Input.action_press("move_left")
			Input.action_press("dodge")
	charger.connect("AttackCommitted", start_dodge, CONNECT_ONE_SHOT)
	root.add_child(player)
	root.add_child(charger)
	for i in range(36):
		await physics_frame
		if not observations["charge_started"] or observations["sweep_contact_during_iframes"] or not bool(charger.get("IsCharging")):
			continue
		var relative := player.global_position - charger.global_position
		var nearest := Geometry2D.get_closest_point_to_segment(Vector2.ZERO, observations["previous_relative"], relative)
		if nearest.length() <= 15.0 and bool(player.get("IsInvulnerable")):
			observations["sweep_contact_during_iframes"] = true
		observations["previous_relative"] = relative
	Input.action_release("dodge")
	Input.action_release("move_left")
	hp = player.get_node("Health")
	_check(observations["direction"].x > 0.9, "charger commits toward the target's position")
	_check(observations["charge_started"], "charger begins its committed charge")
	_check(observations["sweep_contact_during_iframes"], "charger's swept body path reaches the dodging player during i-frames")
	_check(float(hp.get("CurrentHealth")) == float(hp.get("MaxHealth")), "charger preserves dodge invulnerability")
	if _failed:
		quit(1)
	else:
		print("PASS: occluded pursuit, wall-safe melee intent, moving charge contact, and dodge invulnerability")
		quit(0)
