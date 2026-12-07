extends SceneTree

var _failed := false
const UNIT := 32.0 / 60.0

func _check(value: bool, message: String) -> void:
	if not value:
		_failed = true
		push_error(message)

func _player(at: Vector2) -> CharacterBody2D:
	var actor := (load("res://Actors/Player.tscn") as PackedScene).instantiate() as CharacterBody2D
	actor.set("WorldUnit", UNIT)
	actor.get_node("CollisionShape2D").scale = Vector2.ONE * UNIT
	actor.global_position = at
	return actor

func _enemy(at: Vector2) -> CharacterBody2D:
	var actor := (load("res://Scenes/CombatEnemy.tscn") as PackedScene).instantiate() as CharacterBody2D
	actor.global_position = at
	actor.set("WorldUnit", UNIT)
	return actor

func _run() -> void:
	# Melee attack reach and damage remain aligned after the enemy is scaled.
	var player := _player(Vector2(12, 0))
	root.add_child(player)
	var melee := _enemy(Vector2.ZERO)
	root.add_child(melee)
	melee.set("TargetGroup", "player")
	melee.set("AttackRange", 26.0)
	melee.set("AttackRadius", 45.0)
	melee.set("TelegraphDuration", 0.05)
	melee.set("Cooldown", 0.0)
	for i in range(35): await physics_frame
	var hp: Node = player.get_node("Health")
	_check(melee.scale.is_equal_approx(Vector2.ONE * UNIT), "surface enemy applies WorldUnit to its visual/collision root")
	_check(float(hp.get("CurrentHealth")) < float(hp.get("MaxHealth")), "scaled melee enemy attacks and hits within scaled reach")
	player.queue_free()
	melee.queue_free()
	await process_frame

	# Contact aura size and its overlap damage use the same root unit scale.
	player = _player(Vector2(12, 0))
	root.add_child(player)
	var contact := _enemy(Vector2.ZERO)
	root.add_child(contact)
	contact.set("TargetGroup", "surface_contact_test_no_target")
	contact.call("ConfigureContactDamage", 4.0, 0.25)
	for i in range(70): await physics_frame
	hp = player.get_node("Health")
	_check(float(hp.get("CurrentHealth")) < float(hp.get("MaxHealth")), "scaled contact aura collides and damages the player")
	player.queue_free()
	contact.queue_free()
	await process_frame

	# A ranged surface enemy emits a scaled projectile that reaches and damages its target.
	player = _player(Vector2(45, 0))
	root.add_child(player)
	var archer := _enemy(Vector2.ZERO)
	root.add_child(archer)
	archer.call("ConfigureAttackArchetype", 1)
	archer.set("TargetGroup", "player")
	archer.set("AttackRange", 100.0)
	archer.set("TelegraphDuration", 0.05)
	archer.set("Cooldown", 0.0)
	var projectile_seen := false
	var projectile_scaled := false
	for i in range(80):
		await physics_frame
		for child in root.get_children():
			if child.name == "EnemyBolt":
				projectile_seen = true
				projectile_scaled = child.scale.is_equal_approx(Vector2.ONE * UNIT) and is_equal_approx(float(child.get("WorldUnit")), UNIT)
	var archer_hp: Node = player.get_node("Health")
	_check(projectile_seen, "scaled archer launches a projectile")
	_check(projectile_scaled, "emitted projectile receives the surface WorldUnit")
	_check(float(archer_hp.get("CurrentHealth")) < float(archer_hp.get("MaxHealth")), "scaled ranged projectile reaches and damages the player")
	player.queue_free()
	archer.queue_free()
	if _failed:
		quit(1)
	else:
		print("PASS: scaled surface melee, contact aura, and ranged projectile combat")
		quit(0)

func _initialize() -> void:
	call_deferred("_run")
