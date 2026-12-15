extends SceneTree

var save_path := ""

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _refresh_pack() -> void:
	paused = false
	var close_key := InputEventKey.new()
	close_key.keycode = KEY_ESCAPE
	close_key.pressed = true
	Input.parse_input_event(close_key)
	await process_frame
	var close_release := InputEventKey.new()
	close_release.keycode = KEY_ESCAPE
	Input.parse_input_event(close_release)
	await process_frame
	var open_key := InputEventKey.new()
	open_key.keycode = KEY_B
	open_key.pressed = true
	Input.parse_input_event(open_key)
	await process_frame
	var open_release := InputEventKey.new()
	open_release.keycode = KEY_B
	Input.parse_input_event(open_release)
	await process_frame

func _run() -> void:
	root.get_window().size = Vector2i(1280, 720)
	save_path = "/tmp/abyssal-inventory-capacity-%d/world.json" % OS.get_process_id()
	DirAccess.make_dir_recursive_absolute(save_path.get_base_dir())
	var scene := load("res://Scenes/Main.tscn") as PackedScene
	if scene == null:
		_fail("Main scene failed to load")
		return
	var main := scene.instantiate()
	main.WorldSeed = 781223
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(save_path)
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Capacity Smoke")
	await process_frame
	var current_sword: String = main.GearItemKey("Ironbound Blade", "inventory-smoke-current-sword")
	var greatsword: String = main.GearItemKey("Deepstone Greatsword", "inventory-smoke-greatsword")
	var dagger: String = main.GearItemKey("Ratfang Dagger", "inventory-smoke-dagger")
	var amulet: String = main.GearItemKey("Silver Amulet", "inventory-smoke-amulet")
	var fixture: Dictionary = main.CaptureSnapshot()
	var hero: Dictionary = fixture.characters[0]
	var items: Array[String] = []
	for index in range(33):
		items.append("Legacy Keepsake %02d" % index)
	items.append(greatsword)
	items.append(dagger)
	hero.inventory = items
	hero.inventory_slots = {}
	hero.equipment = {"weapon": current_sword, "offhand": "Aegis Buckler", "accessory": "Ember Band", "amulet": amulet}
	fixture.characters[0] = hero
	var full_fixture: Dictionary = fixture.duplicate(true)
	main.RestoreSnapshot(fixture)
	await process_frame
	await process_frame
	if main.CanAcquireIntoBackpack("New Timber") or main.TryAddItemToBackpack("New Timber"):
		_fail("A full 40-cell backpack accepted another item")
		return
	var bag: Control = main.get_node("GameUI/UIRoot/InventoryPanel")
	var input := InputEventKey.new()
	input.keycode = KEY_B
	input.pressed = true
	Input.parse_input_event(input)
	await process_frame
	var grid: Control = bag.find_child("InventoryGrid", true, false)
	if grid == null or grid.custom_minimum_size.y > 4.0 * 44.0:
		_fail("Normal 10x4 backpack expanded beyond its single page")
		return
	if bag.find_child("Slot_ring", true, false) == null or bag.find_child("Slot_amulet", true, false) == null:
		_fail("Separate ring and amulet slots are missing")
		return
	var snapshot: Dictionary = main.CaptureSnapshot()
	var restored_equipment: Dictionary = snapshot.characters[0].equipment
	if restored_equipment.get("ring", "") != "Ember Band" or restored_equipment.get("amulet", "") != amulet:
		_fail("Legacy accessory migration dropped or misrouted ring/amulet equipment")
		return
	var normal_fixture: Dictionary = full_fixture.duplicate(true)
	var normal_hero: Dictionary = normal_fixture.characters[0]
	normal_hero.inventory = [greatsword, dagger, "Healing Draught", "Timber", "Stone", "Survey Rubbing", "Luminous Mycena", "Goblin Hood", "Wayfarer Mail", "Bone Greaves"]
	normal_hero.inventory_slots = {}
	normal_fixture.characters[0] = normal_hero
	main.RestoreSnapshot(normal_fixture)
	await _refresh_pack()
	if not bag.visible:
		_fail("Normal comparison panel was closed during fixture reload")
		return
	grid = bag.find_child("InventoryGrid", true, false)
	var scroll := bag.find_child("InventoryScroll", true, false) as ScrollContainer
	var draught_button: Button
	for child in grid.get_children():
		if child is Button and ((child as Button).tooltip_text.contains("Healing Draught") or (child as Button).tooltip_text.contains("治療藥劑")):
			draught_button = child
			break
	if draught_button == null or draught_button.size != Vector2(42, 42):
		_fail("A Healing Draught must occupy exactly one 42×42 backpack cell")
		return
	var discard_footer := bag.find_child("DiscardItem", true, false) as Button
	var selection_footer := bag.find_child("SelectionInfo", true, false) as Control
	if scroll.size.y < 174.0 or selection_footer.get_global_rect().end.y > bag.get_global_rect().end.y:
		_fail("Normal four-row grid and discard footer do not fit inside the inventory panel")
		return
	var greatsword_button: Button
	for child in grid.get_children():
		if child is Button and ((child as Button).tooltip_text.contains("Deepstone Greatsword") or (child as Button).tooltip_text.contains("深岩巨劍")):
			greatsword_button = child
			break
	if greatsword_button == null:
		_fail("Two-handed greatsword is not visible in legacy overflow")
		return
	greatsword_button.emit_signal("pressed")
	await process_frame
	await process_frame
	if DisplayServer.get_name() != "headless":
		var viewport_image := root.get_texture().get_image()
		viewport_image.save_png("/tmp/abyssal-inventory-comparison-live.png")
	var weapon_slot := bag.find_child("Slot_weapon", true, false) as Button
	weapon_slot.emit_signal("pressed")
	await process_frame
	snapshot = main.CaptureSnapshot()
	restored_equipment = snapshot.characters[0].equipment
	if restored_equipment.get("weapon", "") != current_sword or restored_equipment.get("offhand", "") != "Aegis Buckler" or not snapshot.characters[0].inventory.has(greatsword):
		_fail("A two-handed weapon displaced the current weapon or off-hand instead of being rejected")
		return
	var overflow_fixture: Dictionary = main.CaptureSnapshot()
	var overflow_hero: Dictionary = overflow_fixture.characters[0]
	var overflow_items: Array[String] = []
	for index in range(42): overflow_items.append("Legacy Keepsake %02d" % index)
	overflow_items.append_array([greatsword, dagger])
	overflow_hero.inventory = overflow_items
	overflow_hero.inventory_slots = {}
	overflow_fixture.characters[0] = overflow_hero
	main.RestoreSnapshot(overflow_fixture)
	await _refresh_pack()
	if not bag.visible:
		_fail("Legacy overflow panel was closed during fixture reload")
		return
	grid = bag.find_child("InventoryGrid", true, false)
	if grid.custom_minimum_size.y <= 4.0 * 44.0:
		_fail("Legacy overflow did not expand into scrollable rows")
		return
	var overflow_scroll := bag.find_child("InventoryScroll", true, false) as ScrollContainer
	if overflow_scroll.get_global_rect().end.y > bag.get_global_rect().end.y:
		_fail("Legacy overflow scroll viewport escaped the inventory panel")
		return
	if DisplayServer.get_name() != "headless":
		root.get_texture().get_image().save_png("/tmp/abyssal-inventory-overflow-live.png")
	var legacy_button: Button
	for child in grid.get_children():
		if child is Button and (child as Button).tooltip_text.contains("Legacy Keepsake 00"):
			legacy_button = child
			break
	if legacy_button == null:
		_fail("Legacy overflow item could not be selected for discard")
		return
	legacy_button.emit_signal("pressed")
	await process_frame
	var discard: Button = bag.find_child("DiscardItem", true, false) as Button
	if discard == null or discard.disabled:
		_fail("Discard action did not enable for a selected legacy item")
		return
	discard.emit_signal("pressed")
	await process_frame
	var dropped: Node2D
	for child in main.get_node("World").get_children():
		if child.get("Kind") == "dropped_item" and child.get("Detail") == "Legacy Keepsake 00":
			dropped = child
			break
	var player: Node2D = main.get_node("World/Player")
	if dropped == null or player.global_position.distance_to(dropped.global_position) < 28.0:
		_fail("Discarded item was not left as a persistent ground marker outside touch range")
		return
	for index in range(1, 10):
		var target := "Legacy Keepsake %02d" % index
		var target_button: Button
		for child in grid.get_children():
			if child is Button and (child as Button).tooltip_text.contains(target):
				target_button = child
				break
		if target_button == null:
			_fail("Could not select overflow item for capacity cleanup: " + target)
			return
		target_button.emit_signal("pressed")
		await process_frame
		(bag.find_child("DiscardItem", true, false) as Button).emit_signal("pressed")
		await process_frame
	if main.CaptureSnapshot().characters[0].inventory.has("Legacy Keepsake 00"):
		_fail("Discarded item remained in the backpack")
		return
	var close := InputEventKey.new()
	close.keycode = KEY_ESCAPE
	close.pressed = true
	Input.parse_input_event(close)
	await process_frame
	player.global_position = dropped.global_position
	for frame in range(4): await process_frame
	if not main.TryPickupGroundGearAtWorldPosition(dropped.global_position):
		_fail("Discarded item did not respond to intentional ground pickup")
		return
	if not main.CaptureSnapshot().characters[0].inventory.has("Legacy Keepsake 00"):
		_fail("A discarded item was not collectible after making room")
		return
	for record in main.CaptureSnapshot().persistent_markers:
		if record.kind == "dropped_item" and record.detail == "Legacy Keepsake 00":
			_fail("Collected discarded item remained in persistent ground records")
			return
	print("PASS: capacity denial, legacy overflow visibility, accessory migration, two-hand rejection, comparison and discard")
	main.queue_free()
	await process_frame
	quit(0)
