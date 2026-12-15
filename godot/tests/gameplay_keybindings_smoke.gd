extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _key(code: Key, pressed: bool) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.pressed = pressed
	Input.parse_input_event(event)

func _tap(code: Key) -> void:
	_key(code, true)
	for frame in range(4): await process_frame
	_key(code, false)
	await process_frame

func _button(main: Node, name: String) -> Button:
	return main.find_child(name, true, false) as Button

func _new_main() -> Node:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-keybindings-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	return main

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _run() -> void:
	var main := _new_main()
	await process_frame
	_button(main, "SettingsGear").pressed.emit()
	_button(main, "KeyBindingsTab").pressed.emit()
	if _button(main, "Rebind_interact").text != "E" or _button(main, "Rebind_dodge").text != "Space":
		# Start from defaults even when rerunning with the same user data directory.
		_button(main, "ResetKeyBindings").pressed.emit()
	if _button(main, "Rebind_interact").text != "E" or _button(main, "Rebind_dodge").text != "Space":
		_fail("Default bindings must be E and Space")
		return
	_button(main, "CloseSettings").pressed.emit()
	main.StartNewWorld("Key bindings")
	await process_frame
	var player: CharacterBody2D = main.get_node("World/Player")
	var guide: Node2D = main.get_node("World/Marker_entrance_guide")
	player.global_position = guide.global_position + Vector2.DOWN * 12
	await physics_frame
	await _tap(KEY_E)
	var toast: PanelContainer = main.get_node("GameUI/UIRoot/MessageToast")
	var dialogue := toast.get_child(0) as Label
	if not toast.visible or not (dialogue.text.begins_with("Ilyra") or dialogue.text.begins_with("伊萊拉")):
		_fail("E did not talk to the guide")
		return

	player.global_position = main.get_node("World/Marker_stair_0").global_position
	await physics_frame
	_key(KEY_SPACE, true)
	await process_frame
	for frame in range(2): await physics_frame
	if not player.IsDodging or main.CurrentFloor != 0:
		_fail("Space must dodge without activating the stair")
		return
	_key(KEY_SPACE, false)
	for frame in range(35): await physics_frame
	player.global_position = main.get_node("World/Marker_stair_0").global_position
	await physics_frame
	await _tap(KEY_E)
	if main.CurrentFloor != 1:
		_fail("E did not descend through the stair")
		return
	player = main.get_node("World/Player")
	var gear: Node2D = main.get_node("World/Marker_mail_traveller")
	player.global_position = gear.global_position
	await physics_frame
	await _tap(KEY_E)
	if not main.CaptureSnapshot().characters[0].inventory.has("Wayfarer Mail"):
		_fail("E did not pick up equipment")
		return

	_button(main, "SettingsGear").pressed.emit()
	_button(main, "KeyBindingsTab").pressed.emit()
	_button(main, "Rebind_dodge").pressed.emit()
	await _tap(KEY_E)
	if _button(main, "Rebind_dodge").text == "E" or not _button(main, "CancelKeyBinding").visible:
		_fail("Conflicting binding was accepted or capture ended")
		return
	await _tap(KEY_ESCAPE)
	if _button(main, "Rebind_dodge").text != "Space":
		_fail("Escape did not cancel capture")
		return
	_button(main, "Rebind_interact").pressed.emit()
	await _tap(KEY_K)
	_button(main, "Rebind_dodge").pressed.emit()
	await _tap(KEY_L)
	if _button(main, "Rebind_interact").text != "K" or _button(main, "Rebind_dodge").text != "L":
		_fail("Custom bindings were not shown")
		return
	_button(main, "CloseSettings").pressed.emit()
	await process_frame
	player = main.get_node("World/Player")
	var recall: Node2D = main.get_node("World/Marker_recall_1")
	player.global_position = recall.global_position
	await physics_frame
	await _tap(KEY_E)
	if main.CurrentFloor != 1:
		_fail("Old interact key still activated the recall")
		return
	await _tap(KEY_K)
	if main.CurrentFloor != 0:
		_fail("Custom interact key did not activate the recall")
		return
	player = main.get_node("World/Player")
	await physics_frame
	_key(KEY_SPACE, true)
	await process_frame
	for frame in range(2): await physics_frame
	if player.IsDodging:
		_fail("Old dodge key remained active")
		return
	_key(KEY_SPACE, false)
	await process_frame
	_key(KEY_L, true)
	await process_frame
	for frame in range(2): await physics_frame
	if not player.IsDodging:
		_fail("Custom dodge key did not trigger a roll")
		return
	_key(KEY_L, false)
	main.queue_free()
	await process_frame
	main = _new_main()
	await process_frame
	_button(main, "SettingsGear").pressed.emit()
	_button(main, "KeyBindingsTab").pressed.emit()
	if _button(main, "Rebind_interact").text != "K" or _button(main, "Rebind_dodge").text != "L":
		_fail("Custom bindings did not persist across a new scene")
		return
	_button(main, "ResetKeyBindings").pressed.emit()
	if _button(main, "Rebind_interact").text != "E" or _button(main, "Rebind_dodge").text != "Space":
		_fail("Reset did not restore defaults")
		return
	print("PASS: E interacts, Space dodges, rebinding, conflicts, cancel, persistence and reset")
	quit(0)
