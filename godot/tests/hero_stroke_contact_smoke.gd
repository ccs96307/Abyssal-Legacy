extends SceneTree

## Exercises the live PlayerCombatController against stationary damageable nodes.
## Run with --fixed-fps 60 so the windup and active sweep are repeatable.

const TARGET_HEALTH := 100.0
const EXPECTED_DAMAGE := 16.0
const SPRITE_TIP := Vector2(75, 13)
const SPRITE_OFFSET := Vector2(-11, -13)
const GRIP_PIXEL := Vector2(11, 13)

class BladeSampler:
	extends Node
	var player: Node
	var blade: Sprite2D
	var fist: Sprite2D
	var sprite: AnimatedSprite2D
	var samples: Array[Dictionary] = []

	func _process(_delta: float) -> void:
		if player == null or blade == null or not bool(player.get("IsAttacking")): return
		# The compact chamber is authored on frames 6–8. Measure the broad
		# outbound pass itself so its direction and reach cannot be credited to it.
		if sprite == null or sprite.frame < 9 or sprite.frame > 17: return
		var hilt := blade.to_global(Vector2(11, 13) + Vector2(-11, -13))
		var tip := blade.to_global(Vector2(75, 13) + Vector2(-11, -13))
		var seated := fist.visible and fist.global_position.distance_to(hilt) < 0.01 \
			and fist.global_transform.x.normalized().dot(blade.global_transform.x.normalized()) > 0.999
		samples.append({"frame": sprite.frame, "seated": seated, "visible": blade.visible, "length": hilt.distance_to(tip), "angle": (tip - hilt).angle(), "hilt": hilt, "tip": tip})

var _failures: Array[String] = []
var _player: CharacterBody2D
var _sampler: BladeSampler

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var packed := load("res://Actors/Player.tscn") as PackedScene
	if packed == null:
		_fail("real Player.tscn failed to load")
		_finish()
		return
	_player = packed.instantiate() as CharacterBody2D
	root.add_child(_player)
	for _i in range(3): await physics_frame

	var blade := _player.get_node("RpgMakerSprite/EquipmentVisual/EquippedBlade") as Sprite2D
	_check(blade != null and blade.texture != null, "player scene loads the equipped sword sprite")
	_sampler = BladeSampler.new()
	_sampler.player = _player
	_sampler.blade = blade
	_sampler.sprite = _player.get_node("RpgMakerSprite") as AnimatedSprite2D
	_sampler.process_priority = 100
	root.add_child(_sampler)
	if blade != null:
		var scaled_length := blade.to_global(SPRITE_TIP + SPRITE_OFFSET).distance_to(blade.to_global(GRIP_PIXEL + SPRITE_OFFSET))
		_check(absf(scaled_length - 32.0 * 1.16 * 0.95 * 0.76) < 0.2, "idle guard uses .76 projection while preserving 32px base length")
	var fist := _player.get_node("RpgMakerSprite/EquipmentVisual/EquippedFist") as Sprite2D
	_sampler.fist = fist
	_check(fist.visible and fist.z_index > blade.z_index, "closed fist renders over the metal grip")
	_check(fist.global_position.distance_to(blade.global_position) < 0.01,
		"fist and handle share the same physical pivot")
	_check(fist.global_transform.x.normalized().dot(blade.global_transform.x.normalized()) > 0.999,
		"the fist turns with the handle")

	# Center target at ~33 world px from the player, inside the visible sword reach.
	await _reset_player(Vector2.ZERO)
	var center := _target("center_reach", Vector2(33, 0))
	var center_hp := _health(center)
	var center_before := float(center_hp.get("CurrentHealth"))
	await _strike(Vector2.RIGHT, 25)
	_check(float(center_hp.get("CurrentHealth")) < center_before, "center target at 33px is within blade reach")
	_check(is_equal_approx(center_before - float(center_hp.get("CurrentHealth")), EXPECTED_DAMAGE), "one stroke damages the same target only once")
	await _reset_player(Vector2.ZERO)
	var grass_script := load("res://World/BladeCuttableGrass.cs") as Script
	var grass := grass_script.new() as Node2D
	grass.global_position = Vector2(33, 0)
	root.add_child(grass)
	for _i in range(2): await physics_frame
	await _strike(Vector2.RIGHT, 25)
	_check(bool(grass.get("IsCut")), "live sword sweep cuts a meadow grass tuft at blade contact")
	grass.queue_free()
	await _reset_player(Vector2.ZERO)
	var flower_script := load("res://World/BladeCuttableFlowers.cs") as Script
	var flowers := flower_script.new() as Node2D
	flowers.call("Configure", load("res://Assets/Art/SunlitCamp/Native27/Variants/Flowers_38.png"), false)
	flowers.global_position = Vector2(33, 0)
	root.add_child(flowers)
	for _i in range(2): await physics_frame
	await _strike(Vector2.RIGHT, 25)
	_check(bool(flowers.get("IsCut")), "live sword sweep cuts a registered flower clump at blade contact")
	flowers.queue_free()

	# Exercise real directional viewport clicks and sample the blade while it is active.
	var aims := [Vector2.UP, Vector2.DOWN, Vector2.LEFT, Vector2.RIGHT,
		Vector2(1, -1).normalized(), Vector2(1, 1).normalized(),
		Vector2(-1, -1).normalized(), Vector2(-1, 1).normalized()]
	for i in range(aims.size()):
		var direction: Vector2 = aims[i]
		await _reset_player(Vector2.ZERO)
		var distance := 29.0 if absf(direction.x) > 0 and absf(direction.y) > 0 else 31.0
		var aimed_target := _target("aim_%d" % i, direction * distance)
		var aimed_hp := _health(aimed_target)
		var aimed_before := float(aimed_hp.get("CurrentHealth"))
		var sweep := await _sample_sweep(direction)
		_check(float(aimed_hp.get("CurrentHealth")) < aimed_before, "center target at %.0fpx is hit for aim %s" % [distance, direction])
		_check(bool(sweep.seated), "fist and handle stay aligned during attack %s" % direction)
		_check(bool(sweep.visible), "equipped blade stays visible during active aim %s" % direction)
		_check(int(sweep.samples) >= 8, "active sweep is sampled at multiple physics ticks for aim %s" % direction)
		_check(float(sweep.first_frame) == 9.0 and float(sweep.last_frame) == 17.0,
			"outbound measurement covers displayed frames 9–17 for aim %s" % direction)
		_check(bool(sweep.controlled_length), "blade keeps bounded pose projection for aim %s" % direction)
		var facing := str(_player.get_node("RpgMakerCharacterAnimator").get("FacingDirection"))
		var signed_direction := 1.0 if facing in ["down", "up", "right"] else -1.0
		_check(float(sweep.angular_travel) * signed_direction > deg_to_rad(90.0),
			"blade follows one signed cut without a fan reversal for aim %s (%.1f°)" % [direction, rad_to_deg(float(sweep.angular_travel))])
		if i == 1:
			_check(float(sweep.tip_x_travel) < -18.0, "down-facing blade clearly travels screen-right to screen-left across the lower semicircle")
			_check(bool(sweep.tip_below_hilt), "down-facing steel passes through the lower semicircle below the gripping hand")
		if i == 0:
			_check(float(sweep.tip_x_travel) > 18.0, "up-facing blade clearly travels screen-left to screen-right across the upper semicircle")
			_check(bool(sweep.tip_above_hilt), "up-facing tip travels through space above the gripping hand")

	# Beyond endpoint plus the normal 8px target radius must remain out of contact.
	await _reset_player(Vector2.ZERO)
	var far := _target("beyond_reach", Vector2(65, 0))
	var far_hp := _health(far)
	var far_before := float(far_hp.get("CurrentHealth"))
	await _strike(Vector2.RIGHT, 25)
	_check(is_equal_approx(float(far_hp.get("CurrentHealth")), far_before), "target beyond wrist travel, full reach and contact radius is missed")

	# Both points are measured from the visible steel's real outbound and follow-through
	# positions at the normal player scale, so contact can happen on both sides of one cut.
	await _reset_player(Vector2.ZERO)
	var early := _target("early_outbound", Vector2(13, -31))
	var late := _target("late_follow", Vector2(40, 23))
	var early_hp := _health(early)
	var late_hp := _health(late)
	var early_before := float(early_hp.get("CurrentHealth"))
	var late_before := float(late_hp.get("CurrentHealth"))
	await _strike(Vector2.RIGHT, 25)
	_check(is_equal_approx(early_before - float(early_hp.get("CurrentHealth")), EXPECTED_DAMAGE),
		"outbound visible steel hits its first target exactly once")
	_check(is_equal_approx(late_before - float(late_hp.get("CurrentHealth")), EXPECTED_DAMAGE),
		"follow-through visible steel hits a second target exactly once")

	# Normal directional input continues through the active and recovery phases. The lunge
	# adds a short committed step and the collision sweep follows the moving player origin.
	await _reset_player(Vector2.ZERO)
	var moving_target := _target("moving_cut", Vector2(45, 0))
	var moving_hp := _health(moving_target)
	var moving_before := float(moving_hp.get("CurrentHealth"))
	Input.action_press("move_right")
	await _strike(Vector2.RIGHT, 28)
	Input.action_release("move_right")
	_check(_player.global_position.x > 20, "movement blends through recovery with a short forward step")
	_check(float(moving_hp.get("CurrentHealth")) < moving_before, "moving sweep still contacts its aimed target")

	# A layer-1 wall intersects the origin-to-target ray and blocks contact.
	await _reset_player(Vector2.ZERO)
	var blocked := _target("wall_blocked", Vector2(33, 0))
	var wall := _wall(Vector2(17, 0), Vector2(3, 24))
	var blocked_hp := _health(blocked)
	var blocked_before := float(blocked_hp.get("CurrentHealth"))
	await _strike(Vector2.RIGHT, 25)
	_check(is_equal_approx(float(blocked_hp.get("CurrentHealth")), blocked_before), "wall occludes the strike ray")
	wall.queue_free()

	# Cancel during windup; a dodge before the active window prevents impact.
	await _reset_player(Vector2.ZERO)
	var dodged_target := _target("dodge_cancel", Vector2(33, 0))
	var dodge_hp := _health(dodged_target)
	var dodge_before := float(dodge_hp.get("CurrentHealth"))
	_aim(Vector2.RIGHT)
	Input.action_press("attack")
	for _i in range(3): await physics_frame
	Input.action_press("dodge")
	for _i in range(24): await physics_frame
	Input.action_release("attack")
	Input.action_release("dodge")
	await physics_frame
	_check(not bool(_player.get("IsAttacking")), "dodge cancels the committed swing")
	_check(is_equal_approx(float(dodge_hp.get("CurrentHealth")), dodge_before), "pre-strike dodge prevents damage")

	# A weapon removed during a roll must stay hidden after the roll ends.
	await _reset_player(Vector2.ZERO)
	var animator: Node = _player.get_node("RpgMakerCharacterAnimator")
	var blade_after_roll := _player.get_node("RpgMakerSprite/EquipmentVisual/EquippedBlade") as Sprite2D
	Input.action_press("dodge")
	await physics_frame
	_check(bool(_player.get("IsDodging")), "roll begins before changing equipment")
	animator.call("SetEquipment", "", "")
	_check(not blade_after_roll.visible, "disarmed blade remains hidden during roll")
	Input.action_release("dodge")
	for _i in range(28): await physics_frame
	await process_frame
	_check(not blade_after_roll.visible, "disarmed blade stays hidden after roll")

	if _failures.is_empty():
		print("PASS: bounded sword reach, live grass cutting, eight signed cardinal/diagonal cuts, two points in one stroke, moving contact, occlusion, dodge cancellation, and disarmed roll")
		quit(0)
	else:
		for failure in _failures: push_error(failure)
		quit(1)

func _target(label: String, position: Vector2) -> Node2D:
	var target := Node2D.new()
	target.name = label
	target.global_position = position
	target.add_to_group("damageable")
	var health_script := load("res://Combat/HealthComponent.cs") as Script
	var health := health_script.new() as Node
	health.name = "Health"
	health.set("MaxHealth", TARGET_HEALTH)
	health.set("CurrentHealth", TARGET_HEALTH)
	target.add_child(health)
	root.add_child(target)
	return target

func _health(target: Node2D) -> Node:
	return target.get_node("Health")

func _wall(position: Vector2, half_extents: Vector2) -> StaticBody2D:
	var wall := StaticBody2D.new()
	wall.name = "StrikeOcclusionWall"
	wall.collision_layer = 1
	wall.collision_mask = 0
	var shape := CollisionShape2D.new()
	var rectangle := RectangleShape2D.new()
	rectangle.size = half_extents * 2.0
	shape.shape = rectangle
	wall.add_child(shape)
	wall.global_position = position
	root.add_child(wall)
	return wall

func _strike(direction: Vector2, ticks: int) -> void:
	_aim(direction)
	await physics_frame
	_click_attack(direction)
	for _i in range(ticks): await physics_frame
	_release_attack_click(direction)
	for _i in range(10): await physics_frame

func _sample_sweep(direction: Vector2) -> Dictionary:
	_aim(direction)
	await physics_frame
	_click_attack(direction)
	_sampler.samples.clear()
	for _i in range(40):
		await physics_frame
		if not bool(_player.get("IsAttacking")): break
	_release_attack_click(direction)
	for _i in range(10): await physics_frame
	var samples := _sampler.samples.duplicate()
	var visible_during_active := not samples.is_empty()
	var seated := not samples.is_empty()
	var controlled_length := true
	var angular_travel := 0.0
	var have_previous := false
	var previous_angle := 0.0
	var min_tip_x := INF
	var max_tip_x := -INF
	var tip_above_hilt := true
	var tip_below_hilt := false
	var first_tip_x := 0.0
	var last_tip_x := 0.0
	var first_frame := -1
	var last_frame := -1
	var have_tip := false
	for item in samples:
		if first_frame < 0: first_frame = int(item.frame)
		last_frame = int(item.frame)
		seated = seated and bool(item.seated)
		visible_during_active = visible_during_active and bool(item.visible)
		var lower_projection := 0.48 if direction.y > 0.0 and absf(direction.y) >= absf(direction.x) else 0.78
		if float(item.length) < 32.0 * 1.16 * 0.95 * lower_projection or float(item.length) > 32.0 * 1.16 * 0.95 * 1.0:
			controlled_length = false
		var tip: Vector2 = item.tip
		var hilt: Vector2 = item.hilt
		if tip.y >= hilt.y: tip_above_hilt = false
		if tip.y > hilt.y: tip_below_hilt = true
		min_tip_x = minf(min_tip_x, tip.x)
		max_tip_x = maxf(max_tip_x, tip.x)
		if not have_tip: first_tip_x = tip.x
		last_tip_x = tip.x
		have_tip = true
		var angle := float(item.angle)
		if have_previous: angular_travel += wrapf(angle - previous_angle, -PI, PI)
		previous_angle = angle
		have_previous = true
	return {"seated": seated, "visible": visible_during_active, "controlled_length": controlled_length,
		"samples": samples.size(), "angular_travel": angular_travel,
		"tip_x_travel": last_tip_x - first_tip_x, "tip_x_span": max_tip_x - min_tip_x,
		"first_frame": first_frame, "last_frame": last_frame,
		"tip_above_hilt": tip_above_hilt, "tip_below_hilt": tip_below_hilt}

func _reset_player(position: Vector2) -> void:
	Input.action_release("attack")
	Input.action_release("dodge")
	_player.global_position = position
	_player.set("Velocity", Vector2.ZERO)
	for target in get_nodes_in_group("damageable"):
		target.queue_free()
	for _i in range(3): await physics_frame

func _aim(direction: Vector2) -> void:
	var point: Vector2 = root.get_canvas_transform() * (_player.global_position + direction.normalized() * 100.0)
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	root.push_input(motion, true)

func _click_attack(direction: Vector2) -> void:
	var point: Vector2 = root.get_canvas_transform() * (_player.global_position + direction.normalized() * 100.0)
	var click := InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_LEFT
	click.pressed = true
	click.position = point
	click.global_position = point
	root.push_input(click, true)

func _release_attack_click(direction: Vector2) -> void:
	var point: Vector2 = root.get_canvas_transform() * (_player.global_position + direction.normalized() * 100.0)
	var click := InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_LEFT
	click.pressed = false
	click.position = point
	click.global_position = point
	root.push_input(click, true)

func _check(ok: bool, message: String) -> void:
	if not ok: _failures.append(message)

func _fail(message: String) -> void:
	_failures.append(message)

func _finish() -> void:
	for failure in _failures: push_error(failure)
	quit(1)

