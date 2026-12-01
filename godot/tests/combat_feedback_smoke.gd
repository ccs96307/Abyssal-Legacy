extends SceneTree
var _failed := false

func _initialize() -> void:
	call_deferred("_run")

func _check(value: bool, message: String) -> void:
	if not value:
		_failed = true
		push_error(message)

func _creature_enemy(asset_id: String, pos: Vector2) -> CharacterBody2D:
	var scene := load("res://Scenes/CombatEnemy.tscn") as PackedScene
	var enemy := scene.instantiate() as CharacterBody2D
	enemy.position = pos
	enemy.name = "test-" + asset_id
	var sprite := AnimatedSprite2D.new()
	sprite.name = "CreatureSprite"
	enemy.add_child(sprite)
	var animator = load("res://Art/CreatureAnimationComponent.cs").new()
	animator.name = "CreatureAnimator"
	animator.set("AssetId", asset_id)
	animator.set("TexturePath", "res://Assets/Art/CreaturesV3/%s_actions.png" % asset_id)
	enemy.add_child(animator)
	return enemy

func _run() -> void:
	var player_scene := load("res://Actors/Player.tscn") as PackedScene
	var player := player_scene.instantiate() as CharacterBody2D
	player.position = Vector2(210, 210)
	root.add_child(player)
	var rat_scene := load("res://Scenes/CombatEnemy.tscn") as PackedScene
	var rat := rat_scene.instantiate() as CharacterBody2D
	rat.position = Vector2(270, 210)
	root.add_child(rat)
	for i in range(3): await physics_frame
	var feedback: Node = rat.get_node("EnemyFeedbackVisuals")
	_check(bool(feedback.get("IsHealthVisible")), "enemy health bar is visible")
	_check(bool(rat.get("IsAlerted")) and bool(feedback.get("IsAlertVisible")), "nearby player raises enemy alert icon")
	var health: Node = rat.get_node("Health")
	health.call("Restore", 12.0, 24.0)
	_check(is_equal_approx(float(feedback.get("DisplayedHealthRatio")), 0.5), "overhead health fill tracks health changes")
	player.global_position = Vector2(900, 210)
	for i in range(3): await physics_frame
	_check(not bool(rat.get("IsAlerted")) and not bool(feedback.get("IsAlertVisible")), "alert icon clears when player leaves notice range")
	rat.queue_free()
	player.queue_free()
	await process_frame

	# A goblin archer's normal creature identity selects the bolt archetype.
	player = player_scene.instantiate() as CharacterBody2D
	player.position = Vector2(340, 260)
	root.add_child(player)
	var archer := _creature_enemy("goblin_archer", Vector2(250, 260))
	archer.set("NoticeRange", 180.0)
	archer.set("AttackRange", 125.0)
	archer.set("Cooldown", 0.0)
	root.add_child(archer)
	for i in range(4): await physics_frame
	_check(int(archer.get("Archetype")) == 1, "goblin selects ranged archetype")
	_check(bool(archer.get("IsTelegraphing")) and str(archer.get("CurrentPattern")) == "ranged_bolt", "goblin announces a ranged bolt")
	for i in range(42): await physics_frame
	var bolts := 0
	for child in root.get_children():
		if child.name == "EnemyBolt": bolts += 1
	_check(bolts > 0, "ranged attack creates a travel-time projectile")
	archer.queue_free()
	player.queue_free()
	for child in root.get_children():
		if child.name == "EnemyBolt": child.queue_free()
	await process_frame

	# Spiders telegraph and move through a short charge rather than using a static melee hit.
	player = player_scene.instantiate() as CharacterBody2D
	player.position = Vector2(380, 380)
	root.add_child(player)
	var spider := _creature_enemy("cave_spider", Vector2(315, 380))
	spider.set("NoticeRange", 180.0)
	spider.set("AttackRange", 92.0)
	spider.set("Cooldown", 0.0)
	root.add_child(spider)
	for i in range(4): await physics_frame
	_check(int(spider.get("Archetype")) == 2, "spider selects charger archetype")
	_check(bool(spider.get("IsTelegraphing")) and str(spider.get("CurrentPattern")) == "charge_line", "spider shows a charge lane warning")
	var before := spider.global_position
	for i in range(55): await physics_frame
	_check(spider.global_position.distance_to(before) > 4, "spider executes visible charge movement")
	spider.queue_free()
	player.queue_free()
	await process_frame

	# A consumed ground-item click suppresses the matching attack until button-up.
	player = player_scene.instantiate() as CharacterBody2D
	player.position = Vector2(500, 500)
	var click_rat := rat_scene.instantiate() as CharacterBody2D
	click_rat.position = Vector2(480, 480)
	root.add_child(player)
	root.add_child(click_rat)
	for i in range(3): await physics_frame
	var click_health: Node = click_rat.get_node("Health")
	var hp_before := float(click_health.get("CurrentHealth"))
	Input.action_press("attack")
	player.call("SuppressAttackUntilRelease")
	for i in range(18): await physics_frame
	Input.action_release("attack")
	_check(is_equal_approx(float(click_health.get("CurrentHealth")), hp_before), "consumed item click does not attack while held")
	for i in range(2): await physics_frame
	Input.action_press("attack")
	# The physical edge reaches each angle at a different time within the stroke.
	var recoiled_on_contact := false
	for i in range(26):
		await physics_frame
		if float(click_health.get("CurrentHealth")) < hp_before and float(click_rat.get("KnockbackRemaining")) > 0:
			recoiled_on_contact = true
	_check(recoiled_on_contact, "small rat recoils briefly from a successful strike")
	Input.action_release("attack")
	_check(float(click_health.get("CurrentHealth")) < hp_before, "attack input works normally after release")
	print("PASS: enemy HP/aggro feedback, distinct archer/spider combat, and click attack suppression")
	quit(1 if _failed else 0)
