extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _key(code: Key, down: bool) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.pressed = down
	Input.parse_input_event(event)

func _run() -> void:
	var main = (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-drop-quantity-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Drop Quantity")
	await process_frame
	var fixture: Dictionary = main.CaptureSnapshot()
	fixture.characters[0].inventory = ["Timber", "Timber", "Timber", "Timber", "Stone"]
	fixture.characters[0].inventory_slots = {}
	main.RestoreSnapshot(fixture)
	await process_frame
	await process_frame
	_key(KEY_B, true)
	await process_frame
	_key(KEY_B, false)
	var bag: Control = main.get_node("GameUI/UIRoot/InventoryPanel")
	var grid: Control = bag.find_child("InventoryGrid", true, false)
	var discard: Button = bag.find_child("DiscardItem", true, false)
	var timber: Button
	for child in grid.get_children():
		if child is Button and child.get_node_or_null("StackQuantity") != null:
			timber = child
			break
	if timber == null or not bag.visible:
		_fail("Stack fixture or inventory missing: visible=%s items=%s" % [bag.visible, main.CaptureSnapshot().characters[0].inventory])
		return
	timber.pressed.emit()
	await process_frame
	discard.pressed.emit()
	await process_frame
	var dialog := root.find_child("DropQuantity", true, false) as AcceptDialog
	if dialog == null or not dialog.visible:
		_fail("Stack discard did not open quantity dialog")
		return
	var quantity := dialog.find_child("DropCount", true, false) as SpinBox
	if quantity == null or quantity.max_value != 4:
		_fail("Quantity range does not match the stack")
		return
	quantity.value = 2
	(dialog.find_child("CancelDrop", true, false) as Button).pressed.emit()
	await process_frame
	if main.CaptureSnapshot().characters[0].inventory.count("Timber") != 4:
		_fail("Cancel changed inventory")
		return
	discard.pressed.emit()
	await process_frame
	dialog = root.find_child("DropQuantity", true, false) as AcceptDialog
	if dialog == null:
		_fail("Could not reopen quantity dialog")
		return
	quantity = dialog.find_child("DropCount", true, false) as SpinBox
	quantity.value = 2
	dialog.get_ok_button().pressed.emit()
	await process_frame
	var snapshot: Dictionary = main.CaptureSnapshot()
	if snapshot.characters[0].inventory.count("Timber") != 2:
		_fail("Confirmed exact count was not removed")
		return
	var drops := []
	for record in snapshot.persistent_markers:
		if record.kind == "dropped_item" and record.detail == "Timber":
			drops.append(record)
	if drops.size() != 1 or drops[0].amount != 2:
		_fail("Drop must be one persisted stack of two")
		return
	# Reload verifies the persisted count survives the snapshot round trip.
	main.RestoreSnapshot(snapshot)
	await process_frame
	var restored: Dictionary = main.CaptureSnapshot()
	var found := false
	for record in restored.persistent_markers:
		if record.id == drops[0].id and record.amount == 2:
			found = true
	if not found:
		_fail("Ground stack count was lost on reload")
		return
	_key(KEY_ESCAPE, true)
	await process_frame
	_key(KEY_ESCAPE, false)
	await process_frame
	# Move within interaction range before clicking the ground stack.
	main.get_node("World/Player").global_position = drops[0].position
	await physics_frame
	if not main.TryPickupGroundGearAtWorldPosition(drops[0].position):
		_fail("Ground stack could not be picked up")
		return
	await process_frame
	if main.CaptureSnapshot().characters[0].inventory.count("Timber") != 4:
		_fail("Pickup did not restore the entire stack")
		return
	_key(KEY_B, true)
	await process_frame
	_key(KEY_B, false)
	grid = bag.find_child("InventoryGrid", true, false)
	for child in grid.get_children():
		if child is Button and child.get_node_or_null("StackQuantity") != null:
			child.pressed.emit()
			break
	await process_frame
	discard.pressed.emit()
	await process_frame
	dialog = root.find_child("DropQuantity", true, false) as AcceptDialog
	if dialog == null:
		_fail("Could not open full-stack drop")
		return
	(dialog.find_child("AllDrop", true, false) as Button).pressed.emit()
	dialog.get_ok_button().pressed.emit()
	await process_frame
	if main.CaptureSnapshot().characters[0].inventory.count("Timber") != 0:
		_fail("All did not remove the full stack")
		return
	print("Inventory quantity cancellation, exact/all drop, atomic pickup and persistence passed")
	quit(0)
