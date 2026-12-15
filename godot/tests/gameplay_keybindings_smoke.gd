extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _key(code: Key, pressed: bool) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.pressed = pressed
	Input.parse_input_event(event)

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _run() -> void:
	var main = (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-keybindings-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Key bindings")
	await process_frame
	var player: CharacterBody2D = main.get_node("World/Player")
	var guide: Node2D = main.get_node("World/Marker_entrance_guide")
	player.global_position = guide.global_position + Vector2.DOWN * 12
	await physics_frame
	_key(KEY_SPACE, true)
	for frame in range(3): await process_frame
	_key(KEY_SPACE, false)
	var toast: PanelContainer = main.get_node("GameUI/UIRoot/MessageToast")
	var dialogue := toast.get_child(0) as Label
	if not toast.visible or not (dialogue.text.begins_with("Ilyra") or dialogue.text.begins_with("伊萊拉")):
		_fail("Space did not prompt a reply from the camp guide")
		return

	player.global_position = main.get_node("World/Marker_stair_0").global_position
	await physics_frame
	_key(KEY_E, true)
	for frame in range(3): await process_frame
	_key(KEY_E, false)
	if main.CurrentFloor != 0:
		_fail("E still activated the stair")
		return
	_key(KEY_CTRL, true)
	for frame in range(2): await physics_frame
	if not player.IsDodging or main.CurrentFloor != 0:
		_fail("Ctrl must roll without interacting")
		return
	_key(KEY_CTRL, false)
	for frame in range(35): await physics_frame
	player.global_position = main.get_node("World/Marker_stair_0").global_position
	await physics_frame
	_key(KEY_SPACE, true)
	for frame in range(4): await process_frame
	_key(KEY_SPACE, false)
	if main.CurrentFloor != 1:
		_fail("Space did not descend through the stair")
		return
	player = main.get_node("World/Player")
	if player.IsDodging:
		_fail("Space still triggered a roll")
		return
	var gear: Node2D = main.get_node("World/Marker_mail_traveller")
	player.global_position = gear.global_position
	await physics_frame
	_key(KEY_SPACE, true)
	for frame in range(4): await process_frame
	_key(KEY_SPACE, false)
	if not main.CaptureSnapshot().characters[0].inventory.has("Wayfarer Mail"):
		_fail("Space did not pick up equipment")
		return
	print("PASS: Space talks to the guide, descends, and picks up gear; E is inactive and Ctrl rolls")
	quit(0)
