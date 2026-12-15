extends SceneTree

## Focused regression for the long range skeleton archer and the three elite bow
## patterns.  This deliberately uses the real combat scene/tick loop, not mocks.

const ENEMY_SCENE := "res://Scenes/CombatEnemy.tscn"
const PLAYER_SCENE := "res://Actors/Player.tscn"
const BASIC := "ranged_bolt"
const ELITE_PATTERNS := ["homing_arrow", "explosive_arrow", "arrow_rain"]

var _errors: Array[String] = []

func _initialize() -> void:
	call_deferred("_run")

func _check(condition: bool, message: String) -> void:
	if not condition:
		_errors.append(message)
		push_error(message)

func _make_pair(pattern: String = "", species: String = "skeleton_archer") -> Array[Node2D]:
	var enemy := (load(ENEMY_SCENE) as PackedScene).instantiate() as Node2D
	enemy.name = "SkeletonArcherQA"
	var sprite := AnimatedSprite2D.new()
	sprite.name = "CreatureSprite"
	enemy.add_child(sprite)
	var animator = load("res://Art/CreatureAnimationComponent.cs").new()
	animator.name = "CreatureAnimator"
	animator.set("AssetId", species)
	animator.set("TexturePath", "res://Assets/Art/CreaturesV3/%s_actions.png" % species)
	animator.set("SpritePath", NodePath("../CreatureSprite"))
	enemy.add_child(animator)
	var hero := (load(PLAYER_SCENE) as PackedScene).instantiate() as Node2D
	hero.name = "ArcherTargetQA"
	root.add_child(enemy)
	if not pattern.is_empty():
		enemy.call("ConfigureEliteArchery", pattern)
	root.add_child(hero)
	return [enemy, hero]

func _remove_pair(pair: Array[Node2D]) -> void:
	for node in root.get_children():
		if node.has_method("Launch") and node.get("Source") == pair[0]:
			node.queue_free()
	for node in pair:
		if is_instance_valid(node): node.queue_free()
	await process_frame

func _run() -> void:
	await _test_long_range("skeleton_archer", 816.0, 650.0, 22.0)
	await _test_long_range("goblin_archer", 696.0, 590.0, 18.0)
	_check(await _sidestep_hit(20.0), "A small sidestep evaded a skeleton arrow")
	_check(not await _sidestep_hit(23.0), "A skeleton arrow hit outside its widened radius")
	_check(not await _sidestep_hit(20.0, true), "A widened arrow hit sideways through cover")
	for pattern in ELITE_PATTERNS:
		await _test_elite_pattern(pattern)
	await _test_homing_turn_rate()
	await _test_explosive_wall_and_dodge()
	await _test_arrow_rain_pulses()
	if _errors.is_empty():
		print("PASS: long-range skeleton and goblin arrow flight, actual damage, cover, and all elite bow patterns")
		quit(0)
	else:
		quit(1)

func _test_long_range(species: String, distance: float, expected_speed: float, hit_radius: float) -> void:
	var pair := _make_pair("", species)
	var enemy := pair[0]
	var hero := pair[1]
	hero.global_position = enemy.global_position + Vector2(distance, 0)
	var health := hero.get_node("Health")
	var before: float = health.get("CurrentHealth")
	var committed: Array[String] = []
	enemy.connect("AttackCommitted", func(_direction: Vector2, attack: String): committed.append(attack))
	for _frame in 180:
		await physics_frame
		if not committed.is_empty(): break
	_check(not committed.is_empty() and committed[0] == BASIC,
		"%s failed to release its ordinary arrow at %.0f units" % [species, distance])
	var shot: Node2D
	for node in root.get_children():
		if node.has_method("Launch") and node.get("Source") == enemy:
			shot = node
			break
	_check(shot != null, "Long-range archer telegraphed but released no projectile")
	if shot != null:
		var start := shot.global_position
		for _frame in 6: await physics_frame
		var observed := start.distance_to(shot.global_position) * 10.0
		_check(absf(observed - expected_speed) < 2.0,
			"%s launched at %.1fpx/s instead of %.1fpx/s" % [species, observed, expected_speed])
		_check(is_equal_approx(float(shot.get("HitRadius")), hit_radius), "Incorrect arrow collision radius")
		for _frame in 84:
			await physics_frame
			if health.get("CurrentHealth") < before: break
		_check(health.get("CurrentHealth") < before, "%s arrow fell short of a stationary target" % species)
		print("%s shot at %.0fpx, measured %.0fpx/s over six ticks" % [species, distance, observed])
	await _remove_pair(pair)

func _sidestep_hit(lateral_offset: float, cover: bool = false) -> bool:
	var pair := _make_pair()
	var source: Node2D = pair[0]
	var hero: Node2D = pair[1]
	source.global_position = Vector2(1800, 1900)
	hero.global_position = Vector2(2000, 2000)
	var hp: Node = hero.get_node("Health")
	var before: float = hp.get("CurrentHealth")
	var wall: StaticBody2D
	if cover:
		wall = StaticBody2D.new()
		wall.position = hero.position + Vector2(0, 10)
		var shape := CollisionShape2D.new()
		var rectangle := RectangleShape2D.new()
		rectangle.size = Vector2(120, 3)
		shape.shape = rectangle
		wall.add_child(shape)
		root.add_child(wall)

	var arrow = load("res://Combat/EnemyProjectile.cs").new()
	arrow.Source = source
	arrow.Target = hero
	arrow.Speed = 120
	arrow.MaxTravel = 75
	arrow.HitRadius = 22
	arrow.Damage = 5
	root.add_child(arrow)
	arrow.global_position = hero.global_position + Vector2(-30, lateral_offset)
	arrow.Launch(hero.global_position + Vector2(50, lateral_offset))
	for _frame in 45:
		await physics_frame
		if not is_instance_valid(arrow): break
	var hit := float(hp.get("CurrentHealth")) < before
	if wall != null: wall.queue_free()
	await _remove_pair(pair)
	return hit

func _test_elite_pattern(pattern: String) -> void:
	var pair := _make_pair(pattern)
	var enemy := pair[0]
	var hero := pair[1]
	hero.global_position = enemy.global_position + Vector2(330, 0)
	var warnings: Array[String] = []
	enemy.connect("TelegraphStarted", func(_point: Vector2, _duration: float, attack: String): warnings.append(attack))
	for _frame in 1500:
		await physics_frame
		if warnings.size() >= 2: break
	_check(warnings.size() >= 2, "Elite archer never reached its special shot: " + pattern)
	if warnings.size() >= 2:
		_check(warnings[0] == BASIC and warnings[1] == pattern,
			"Elite special order must be ordinary shot then its unique technique: " + str(warnings))
		_check(warnings.count(pattern) == 1,
			"Elite special should not repeat before its cooldown: " + pattern)
	await _remove_pair(pair)

func _test_homing_turn_rate() -> void:
	var pair := _make_pair()
	var enemy: Node2D = pair[0]
	var hero: Node2D = pair[1]
	hero.global_position = Vector2(0, 220)
	var arrow = load("res://Combat/EnemyProjectile.cs").new()
	arrow.Mode = 1 # EnemyArrowMode.Homing
	arrow.Source = enemy
	arrow.Target = hero
	arrow.Speed = 60
	arrow.TurnRateRadiansPerSecond = 1.2
	root.add_child(arrow)
	arrow.global_position = Vector2.ZERO
	arrow.Launch(Vector2(220, 0))
	await physics_frame
	for _frame in 5: await physics_frame
	var changed := absf(arrow.Direction.angle())
	_check(changed > 0.01 and changed <= 1.2 * 6.0 / 60.0 + 0.03,
		"Homing arrow did not steer smoothly within its configured turn-rate limit")
	arrow.queue_free()
	await _remove_pair(pair)

func _test_explosive_wall_and_dodge() -> void:
	var pair := _make_pair()
	var enemy: Node2D = pair[0]
	var hero: Node2D = pair[1]
	hero.global_position = Vector2(104, 0)
	var wall := StaticBody2D.new()
	wall.position = Vector2(60, 0)
	var wall_shape := CollisionShape2D.new()
	var rect := RectangleShape2D.new()
	rect.size = Vector2(6, 64)
	wall_shape.shape = rect
	wall.add_child(wall_shape)
	root.add_child(wall)
	await physics_frame
	var hp: Node = hero.get_node("Health")
	var before: float = hp.get("CurrentHealth")
	var explosive = load("res://Combat/EnemyProjectile.cs").new()
	explosive.Mode = 2 # EnemyArrowMode.Explosive
	explosive.Source = enemy
	explosive.Target = hero
	explosive.Speed = 620
	explosive.Damage = 20
	explosive.MaxTravel = 300
	explosive.BlastRadius = 50
	explosive.BlastWindup = .12
	root.add_child(explosive)
	explosive.global_position = Vector2.ZERO
	explosive.Launch(Vector2(180, 0))
	for _frame in 35: await physics_frame
	_check(is_equal_approx(hp.CurrentHealth, before),
		"Explosive arrow blast damaged its target through a blocking wall")
	wall.queue_free()
	await physics_frame

	hero.global_position = Vector2(100, 80)
	Input.action_press("dodge")
	await physics_frame
	_check(hero.IsInvulnerable, "Player dodge did not expose its invulnerable frame to hostile arrows")
	before = hp.CurrentHealth
	var dodge_arrow = load("res://Combat/EnemyProjectile.cs").new()
	dodge_arrow.Source = enemy
	dodge_arrow.Target = hero
	dodge_arrow.Speed = 1800
	dodge_arrow.Damage = 20
	root.add_child(dodge_arrow)
	dodge_arrow.global_position = hero.global_position - Vector2(5, 0)
	dodge_arrow.Launch(hero.global_position + Vector2(80, 0))
	for _frame in 4: await physics_frame
	_check(is_equal_approx(hp.CurrentHealth, before), "An arrow hit during the player's dodge invulnerability window")
	Input.action_release("dodge")
	await _remove_pair(pair)

func _test_arrow_rain_pulses() -> void:
	var pair := _make_pair("arrow_rain")
	var enemy: Node2D = pair[0]
	var hero: Node2D = pair[1]
	hero.global_position = enemy.global_position + Vector2(72, 0)
	var ally := Node2D.new()
	ally.name = "NearbyAllyQA"
	var ally_hp = load("res://Combat/HealthComponent.cs").new()
	ally.add_child(ally_hp)
	ally.global_position = hero.global_position
	root.add_child(ally)
	var hero_hp: Node = hero.get_node("Health")
	var ally_before: float = ally_hp.get("CurrentHealth")
	var damage_events: Array = []
	hero_hp.connect("Damaged", func(amount, kind, _source, _current): damage_events.append([float(amount), str(kind)]))
	var rain: Node2D
	var rain_position := Vector2.ZERO
	for _frame in 700:
		await physics_frame
		for node in root.get_children():
			if node.name == "EnemyArrowRain":
				rain = node
				rain_position = node.global_position
				break
		if rain != null: break
	_check(rain != null, "Elite archer failed to create the arrow-rain telegraph/volley")
	if rain == null:
		await _remove_pair(pair)
		ally.queue_free()
		return
	for node in root.get_children():
		if node.name == "EnemyBolt": node.queue_free()
	hero_hp.call("Restore", 65.0, 65.0)
	var event_start := damage_events.size()
	hero.global_position = rain_position
	ally.global_position = rain_position
	for _frame in 115: await physics_frame
	var arrow_events := damage_events.slice(event_start).filter(func(event): return event[1] == "arrow_rain")
	var rain_damage := 0.0
	for event in arrow_events: rain_damage += event[0]
	_check(arrow_events.size() == 3 and rain_damage > 0,
		"Arrow rain did not resolve exactly one damage pulse per marked volley")
	_check(is_equal_approx(ally_before, float(ally_hp.get("CurrentHealth"))),
		"Arrow rain caused collateral damage to an ally standing inside the marked zone")
	await _remove_pair(pair)
	ally.queue_free()
