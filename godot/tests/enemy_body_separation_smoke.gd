extends SceneTree

var _failed := false

func _initialize() -> void:
	call_deferred("_run")

func _check(condition: bool, message: String) -> void:
	if condition: return
	_failed = true
	push_error(message)

func _frames(count: int) -> void:
	for frame in count: await physics_frame

func _run() -> void:
	var hero := (load("res://Actors/Player.tscn") as PackedScene).instantiate() as CharacterBody2D
	var enemy := (load("res://Scenes/CombatEnemy.tscn") as PackedScene).instantiate() as CharacterBody2D
	hero.position = Vector2(448, 392)
	enemy.position = Vector2(448, 346)
	enemy.set("TelegraphDuration", 1.25)
	enemy.set("AttackDamage", 0.0)
	root.add_child(hero)
	root.add_child(enemy)
	await _frames(3)

	# Reproduce entering the enemy's footprint with straight movement while it winds up.
	Input.action_press("move_up")
	var minimum := INF
	for frame in 22:
		await physics_frame
		minimum = minf(minimum, hero.position.distance_to(enemy.position))
	Input.action_release("move_up")
	_check(minimum >= 12.75 and minimum <= 14.0, "Walking crosses the enemy footprint or the player never reaches it (%s)" % minimum)
	var at_contact := hero.position
	var inherited_speed := 0.0
	Input.action_press("move_left")
	for frame in 14:
		await physics_frame
		inherited_speed = maxf(inherited_speed, enemy.get_platform_velocity().length())
	Input.action_release("move_left")
	_check(is_zero_approx(inherited_speed), "Enemy inherited the player's movement as platform velocity")
	_check(hero.position.x < at_contact.x - 34 and hero.position.distance_to(enemy.position) > 35,
		"Player cannot peel away from a close enemy with lateral input")

	# A hit does not consume lateral input for its entire recoil window.
	hero.position = Vector2(448, 310)
	enemy.position = Vector2(448, 346)
	hero.call("ReceiveEnemyImpact", enemy.position, 72.0, 0.12)
	Input.action_press("move_right")
	await _frames(5)
	Input.action_release("move_right")
	_check(hero.position.x > 460 and hero.position.y < 307, "Steering stopped during recoil or canceled its outward motion")

	# The player can still roll through a live body, including when starting in recoil.
	hero.position = Vector2(448, 292)
	enemy.position = Vector2(448, 346)
	await _frames(2)
	hero.call("ReceiveEnemyImpact", enemy.position, 90.0, 0.14)
	Input.action_press("move_down")
	Input.action_press("dodge")
	await _frames(2)
	_check(bool(hero.get("IsDodging")), "Recoil prevented an attempted escape roll")
	Input.action_release("dodge")
	await _frames(23)
	Input.action_release("move_down")
	_check(hero.position.y > enemy.position.y + 35, "Escape roll failed to move through the enemy (hero %s, enemy %s)" % [hero.position, enemy.position])
	_check(hero.get_collision_mask_value(3) and hero.get_collision_layer_value(4)
		and hero.get_collision_layer_value(2), "Escape roll left an ordinary collision layer disabled")

	# Ending a roll inside a foe, with a wall behind it, must not pin the player.
	hero.call("RecoverStamina", 60.0)
	hero.position = Vector2(448, 241)
	enemy.position = Vector2(448, 346)
	enemy.set("TelegraphDuration", 3.0)
	var wall := StaticBody2D.new()
	wall.position = Vector2(448, 369)
	var collider := CollisionShape2D.new()
	var rectangle := RectangleShape2D.new()
	rectangle.size = Vector2(250, 22)
	collider.shape = rectangle
	wall.add_child(collider)
	root.add_child(wall)
	await _frames(2)
	Input.action_press("move_down")
	Input.action_press("dodge")
	await _frames(2)
	Input.action_release("dodge")
	Input.action_release("move_down")
	for frame in 25:
		if not bool(hero.get("IsDodging")): break
		await physics_frame
	_check(hero.position.distance_to(enemy.position) <= 13.1, "Wall-side roll did not actually end at a touching footprint")
	at_contact = hero.position
	Input.action_press("move_right")
	await _frames(18)
	Input.action_release("move_right")
	_check(hero.position.x > at_contact.x + 40 and hero.position.distance_to(enemy.position) > 35,
		"Ending a roll at an occupied footprint beside a wall trapped the player")
	_check(hero.position.y < 358.0, "Contact recovery pushed the player inside the wall")
	if not _failed:
		print("PASS: straight walk contact %.2f px, lateral retreat, recoil steering and escape roll, restored body collision, and wall-side separation" % minimum)
	quit(1 if _failed else 0)
