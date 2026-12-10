extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _check(value: bool, message: String) -> bool:
	if not value:
		push_error(message)
		quit(1)
		return false
	return true

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	var save_path := "/tmp/abyssal-pickup-inventory-%d/world.json" % OS.get_process_id()
	DirAccess.make_dir_recursive_absolute(save_path.get_base_dir())
	for suffix in ["", ".tmp", ".bak", ".bak.tmp", ".restore.tmp"]:
		if FileAccess.file_exists(save_path + suffix): DirAccess.remove_absolute(save_path + suffix)
	bridge.SetSavePathOverride(save_path)
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Pack Test")
	await process_frame
	var ui: Control = main.get_node("GameUI/UIRoot")
	var settings_gear: Button = ui.get_node("SettingsGear")
	settings_gear.pressed.emit()
	var overlay := ui.get_node("SettingsOverlay") as Control
	var language := overlay.find_child("LanguageToggle", true, false) as Button
	var previous_language := language.text
	var was_english := previous_language == "English"
	language.pressed.emit()
	await process_frame
	language = overlay.find_child("LanguageToggle", true, false) as Button
	if not _check(language.text != previous_language, "language toggle did not display the active language"): return
	(overlay.find_child("CloseSettings", true, false) as Button).pressed.emit()
	await process_frame
	var bag: Control = ui.get_node("InventoryPanel")
	var key := InputEventKey.new()
	key.keycode = KEY_B
	key.pressed = true
	Input.parse_input_event(key)
	await process_frame
	if not _check(bag.visible, "B did not open the right-side bag"): return
	var bag_rect := bag.get_global_rect()
	var viewport_size := ui.size
	var width_ratio := bag_rect.size.x / viewport_size.x
	if not _check(is_equal_approx(bag.anchor_left, 1.0) and is_equal_approx(bag.anchor_right, 1.0)
		and width_ratio >= 0.40 and width_ratio <= 0.62
		and absf(bag_rect.end.x - (viewport_size.x - 18.0)) < 1.0
		and bag_rect.position.y >= 0.0 and bag_rect.end.y <= viewport_size.y,
		"bag panel is not right-aligned within the viewport"): return
	var grid: Control = bag.find_child("InventoryGrid", true, false)
	if not _check(grid != null and grid.get_child_count() >= 40 and grid.custom_minimum_size.x >= 438.0,
		"bag does not expose a full-width ten-column cell board"): return
	var equipment_view: Control = bag.find_child("Paperdoll", true, false)
	var backpack_view: Control = bag.find_child("InventoryScroll", true, false)
	if not _check(equipment_view.visible and backpack_view.visible, "B should show equipment and the backpack grid together"): return
	var attributes_key := InputEventKey.new()
	attributes_key.keycode = KEY_I
	attributes_key.pressed = true
	Input.parse_input_event(attributes_key)
	await process_frame
	var attributes_view := bag.find_child("AttributePanel", true, false) as Control
	if not _check(bag.visible and attributes_view != null and attributes_view.is_visible_in_tree()
			and not backpack_view.is_visible_in_tree(), "I did not switch to the attributes page"): return
	var backpack_key := InputEventKey.new()
	backpack_key.keycode = KEY_B
	backpack_key.pressed = true
	Input.parse_input_event(backpack_key)
	await process_frame
	if not _check(equipment_view.is_visible_in_tree() and backpack_view.is_visible_in_tree(),
			"B did not switch back to the equipment and backpack page"): return
	var bag_scroll: ScrollContainer = bag.find_child("InventoryScroll", true, false)
	if not _check(bag_scroll != null and bag_scroll.size.y >= 174.0,
		"the default viewport does not show all four bag rows"): return
	var doll: Control = bag.find_child("Paperdoll", true, false)
	if not _check(doll != null and doll.get_node_or_null("Slot_head") != null and doll.get_node_or_null("Slot_chest") != null
		and doll.get_node_or_null("Slot_weapon") != null and doll.get_node_or_null("Slot_feet") != null,
		"equipment slots are not arranged around the paperdoll"): return
	var slots := []
	for slot_name in ["head", "chest", "hands", "weapon", "offhand", "feet", "ring", "amulet"]:
		slots.append(doll.get_node("Slot_" + slot_name) as Button)
	for i in slots.size():
		for j in range(i + 1, slots.size()):
			if not _check(slots[i].get_global_rect().intersection(slots[j].get_global_rect()).size == Vector2.ZERO,
				"paperdoll equipment sockets overlap"): return
	var close_key := InputEventKey.new()
	close_key.keycode = KEY_ESCAPE
	close_key.pressed = true
	Input.parse_input_event(close_key)
	await process_frame
	var world: Node2D = main.get_node("World")
	var player: Node2D = world.get_node("Player")
	var pickup = load("res://Application/WorldMarker.cs").new()
	pickup.Configure("mouse-pickup-test", "cache", "Survey Cache", "A test rubbing.", "")
	pickup.position = player.position + Vector2(12, 0) * float(player.get("WorldUnit"))
	world.add_child(pickup)
	await process_frame
	await process_frame
	await process_frame
	if not _check(not is_instance_valid(pickup), "walking over did not remove the picked-up item from the ground"): return
	var snapshot: Dictionary = main.CaptureSnapshot()
	var character: Dictionary = snapshot.characters[0]
	if not _check(character.inventory.has("Survey Rubbing"), "walking over did not collect the ground item"): return
	if not _check(character.equipment.get("weapon", "") == "Rustbound Sword", "character equipment was not included in the snapshot"): return
	var gear = load("res://Application/WorldMarker.cs").new()
	gear.Configure("mouse-gear-test", "gear", "Rat Fang", "A test weapon.", "")
	gear.position = player.position + Vector2(12, 0) * float(player.get("WorldUnit"))
	world.add_child(gear)
	await process_frame
	await process_frame
	await process_frame
	if not _check(not is_instance_valid(gear), "picked-up gear remained on the ground"): return
	var open_pack := InputEventKey.new()
	open_pack.keycode = KEY_B
	open_pack.pressed = true
	Input.parse_input_event(open_pack)
	await process_frame
	grid = bag.find_child("InventoryGrid", true, false)
	var fang_button: Button
	var expected_fang := "鼠牙刃" if was_english else "Rat Fang"
	for cell in grid.get_children():
		if cell is Button and (cell as Button).tooltip_text.begins_with(expected_fang):
			fang_button = cell
			break
	if not _check(fang_button != null, "gear was missing from the inventory grid"): return
	if not _check(fang_button.icon != null, "gear cell did not display its item artwork"): return
	if not _check(fang_button.size.y >= 124.0, "long weapon did not occupy a multi-cell bag footprint"): return
	fang_button.emit_signal("pressed")
	await process_frame
	var info: Label = bag.find_child("SelectionInfo", true, false)
	if not _check(info != null and info.get_global_rect().position.y >= bag_rect.position.y and info.get_global_rect().end.y <= bag_rect.end.y,
		"selected-item information is clipped outside the visible panel"): return
	var weapon_slot: Button = bag.find_child("Slot_weapon", true, false)
	weapon_slot.emit_signal("pressed")
	var equipped: Dictionary = main.CaptureSnapshot().characters[0]
	if not _check(equipped.equipment.get("weapon", "") == "Rat Fang" and not equipped.inventory.has("Rat Fang"), "selected gear did not equip into the weapon slot"): return
	var close_pack := InputEventKey.new()
	close_pack.keycode = KEY_ESCAPE
	close_pack.pressed = true
	Input.parse_input_event(close_pack)
	await process_frame
	language.emit_signal("pressed")
	await process_frame
	print("PASS: language toggle, right-side bag, touch pickup/removal, gear equip, and equipment snapshot")
	quit(0)
