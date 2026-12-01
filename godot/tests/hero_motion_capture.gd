extends SceneTree

## Deterministic Movie Maker capture of the normal combat controller in the camp.
## Run with: godot --path . --write-movie /tmp/hero_motion_capture.avi \
##   --fixed-fps 60 --script res://tests/hero_motion_capture.gd -- --camp
const STARTUP_FRAMES := 18
const WALK_TAP_FRAMES := 8
const IDLE_FRAMES := 12
const ATTACK_SHOW_FRAMES := 35
const DODGE_INTERVAL_FRAMES := 108 # 1.8s; allows the 22 stamina cost to recharge.

var _main: Node
var _player: Node2D
var _sprite: AnimatedSprite2D
var _attack_started := 0
var _attack_ended := 0
var _dodge_started := 0
var _dodge_ended := 0
var _action_observation := ""
var _attack_directions: Array[Vector2] = []
var _active_frames: Array[int] = []
var _attack_frame_sets: Array[Array] = []
var _dodge_frame_sets: Array[Array] = []

func _initialize() -> void:
	call_deferred("_run_capture")

func _run_capture() -> void:
	if not OS.get_cmdline_user_args().has("--camp"):
		push_error("Pass --camp after -- so Main starts through its no-save Camp Visit flow.")
		quit(1)
		return

	var scene := load("res://Scenes/Main.tscn") as PackedScene
	if scene == null:
		push_error("Could not load the normal Main scene.")
		quit(1)
		return
	_main = scene.instantiate()
	_main.WorldSeed = 71337
	root.add_child(_main)
	# Main._Ready sees --camp and calls StartCampVisit, disabling SaveOnExit before
	# any world is created. Do not call StartNewWorld a second time.
	await process_frame
	await process_frame
	_player = get_first_node_in_group("player") as Node2D
	if _player == null:
		push_error("Camp Visit did not create the normal player. Ensure --camp is passed after --.")
		quit(1)
		return
	_sprite = _player.get_node_or_null("RpgMakerSprite") as AnimatedSprite2D
	if _sprite == null:
		push_error("The normal player has no RPG Maker sprite to inspect.")
		quit(1)
		return
	var camera := _player.get_node_or_null("Camera2D") as Camera2D
	if camera != null:
		camera.zoom = Vector2.ONE * 2.2
		camera.position_smoothing_enabled = false
		camera.reset_smoothing()

	var controller := _player
	if not _connect_signal(controller, "attack_started", _on_attack_started): return
	if not _connect_signal(controller, "attack_ended", _on_attack_ended): return
	if not _connect_signal(controller, "dodge_started", _on_dodge_started): return
	if not _connect_signal(controller, "dodge_ended", _on_dodge_ended): return

	# One calm establishing beat, followed by a brief walk in each cardinal
	# direction and a clear stationary idle in that same facing.
	await _physics_frames(STARTUP_FRAMES)
	for action in ["move_up", "move_left", "move_right", "move_down"]:
		Input.action_press(action)
		await _physics_frames(WALK_TAP_FRAMES)
		Input.action_release(action)
		await _physics_frames(IDLE_FRAMES)

	# Click four screen-space points through the live viewport. The combat
	# controller receives ordinary mouse-button input and plays its full swing.
	for direction in [Vector2.UP, Vector2.LEFT, Vector2.RIGHT, Vector2.DOWN]:
		_action_observation = "attack"
		_active_frames.clear()
		_strike(direction)
		_sample_action_frame() # Capture frame 0, which is emitted synchronously by the input callback.
		await _physics_frames(ATTACK_SHOW_FRAMES)
		_action_observation = ""
		_attack_frame_sets.append(_active_frames.duplicate())

	# The directions alternate in opposite pairs, keeping the close camp framing
	# while each roll starts through Space + cardinal movement on the live player.
	var rolls := [
		{"action": "move_up", "duration": DODGE_INTERVAL_FRAMES},
		{"action": "move_down", "duration": DODGE_INTERVAL_FRAMES},
		{"action": "move_right", "duration": DODGE_INTERVAL_FRAMES},
		{"action": "move_left", "duration": 36},
	]
	for roll in rolls:
		Input.action_press(roll.action)
		await _physics_frames(4)
		Input.action_press("dodge")
		_action_observation = "dodge"
		_active_frames.clear()
		await _physics_frames(2)
		Input.action_release("dodge")
		await _physics_frames(26)
		Input.action_release(roll.action)
		var remaining: int = roll.duration - 32
		if remaining > 0:
			await _physics_frames(remaining)
		_action_observation = ""
		_dodge_frame_sets.append(_active_frames.duplicate())

	_release_inputs()
	if not _validate_observations():
		quit(1)
		return
	print("PASS: Movie Maker sequence saw attacks %s and four complete six-frame rolls." % [_attack_directions])
	await create_timer(0.1).timeout
	_main.queue_free()
	await process_frame
	quit(0)

func _physics_frames(count: int) -> void:
	for _i in range(count):
		await physics_frame
		_sample_action_frame()

func _sample_action_frame() -> void:
	if _action_observation.is_empty() or _sprite == null:
		return
	var expected_prefix := "attack_" if _action_observation == "attack" else "dodge_"
	if not str(_sprite.animation).begins_with(expected_prefix):
		return
	var frame := _sprite.frame
	var max_frame := 27 if _action_observation == "attack" else 5
	if frame >= 0 and frame <= max_frame and not _active_frames.has(frame):
		_active_frames.append(frame)

func _strike(direction: Vector2) -> void:
	var position: Vector2 = _player.get_canvas_transform() * (_player.global_position + direction * 120.0)
	var press := InputEventMouseButton.new()
	press.button_index = MOUSE_BUTTON_LEFT
	press.pressed = true
	press.position = position
	root.push_input(press, true)
	var release := press.duplicate() as InputEventMouseButton
	release.pressed = false
	root.push_input(release, true)

func _connect_signal(node: Node, target: String, callback: Callable) -> bool:
	for descriptor in node.get_signal_list():
		var signal_name := str(descriptor["name"])
		if signal_name.replace("_", "").to_lower() == target.replace("_", "").to_lower():
			var error := node.connect(StringName(signal_name), callback)
			if error == OK:
				return true
			push_error("Could not connect player signal %s (error %s)." % [signal_name, error_string(error)])
			return false
	push_error("Player signal %s was not found." % target)
	return false

func _on_attack_started(direction: Vector2) -> void:
	_attack_started += 1
	_attack_directions.append(direction)
	_sample_action_frame()

func _on_attack_ended() -> void:
	_attack_ended += 1

func _on_dodge_started(_direction: Vector2) -> void:
	_dodge_started += 1

func _on_dodge_ended() -> void:
	_dodge_ended += 1

func _validate_observations() -> bool:
	if _attack_started != 4 or _attack_ended != 4:
		push_error("Expected 4 complete attack signals; started=%d ended=%d." % [_attack_started, _attack_ended])
		return false
	var expected_directions: Array[Vector2] = [Vector2.UP, Vector2.LEFT, Vector2.RIGHT, Vector2.DOWN]
	for index in range(4):
		var expected: Vector2 = expected_directions[index]
		if _attack_directions[index].dot(expected) < 0.94:
			push_error("Attack %d aimed %s, expected %s." % [index, _attack_directions[index], expected])
			return false
	if _dodge_started != 4 or _dodge_ended != 4:
		push_error("Expected 4 complete dodge signals; started=%d ended=%d." % [_dodge_started, _dodge_ended])
		return false
	if _attack_frame_sets.size() != 4 or _dodge_frame_sets.size() != 4:
		push_error("Expected four observed action frame sequences; attacks=%d rolls=%d." % [_attack_frame_sets.size(), _dodge_frame_sets.size()])
		return false
	for index in range(4):
		for frame in range(28):
			if not _attack_frame_sets[index].has(frame):
				push_error("Attack %d never displayed frame %d: %s" % [index, frame, _attack_frame_sets[index]])
				return false
		for frame in range(6):
			if not _dodge_frame_sets[index].has(frame):
				push_error("Roll %d never displayed frame %d: %s" % [index, frame, _dodge_frame_sets[index]])
				return false
	return true

func _release_inputs() -> void:
	for action in ["move_up", "move_left", "move_right", "move_down", "dodge"]:
		Input.action_release(action)
