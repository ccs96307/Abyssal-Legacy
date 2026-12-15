extends SceneTree

var save_path := ""
var native_pointer := DisplayServer.get_name() != "headless"

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _main(scene: PackedScene) -> Node:
	var main := scene.instantiate()
	main.WorldSeed = 5904289
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(save_path)
	return main

func _pack_state(snapshot: Dictionary) -> Dictionary:
	var hero: Dictionary = snapshot.characters[0]
	return {
		"inventory": hero.inventory.duplicate(),
		"equipment": hero.equipment.duplicate(),
		"placements": hero.inventory_slots.duplicate(),
	}

func _check_pack(main: Node, expected: Dictionary, phase: String) -> bool:
	var actual := _pack_state(main.CaptureSnapshot())
	if actual != expected:
		_fail("Backpack state changed " + phase + ": expected %s, got %s" % [expected, actual])
		return false
	return true

func _has_ground_item(main: Node, item: String) -> bool:
	for child in main.get_node("World").get_children():
		if child.get("Kind") == "dropped_item" and child.get("Detail") == item and not child.get("IsUsed"):
			return true
	return false

func _check_paperdoll_matches_live_wardrobe(main: Node, expected_pixels: PackedByteArray, phase: String) -> bool:
	var preview := main.get_node("GameUI/UIRoot/InventoryPanel").find_child("HeroPaperdoll", true, false) as TextureRect
	var animator := main.get_node("World/Player/RpgMakerCharacterAnimator")
	var live_portrait := animator.get("WardrobePortrait") as Texture2D
	if preview == null or live_portrait == null or preview.texture == null:
		_fail("Composed wardrobe portrait is missing " + phase)
		return false
	var shown_pixels := preview.texture.get_image().get_data()
	var live_pixels := live_portrait.get_image().get_data()
	if preview.texture.get_size() != live_portrait.get_size() or shown_pixels != live_pixels:
		_fail("Paperdoll portrait differs from the live wardrobe composition " + phase)
		return false
	if not expected_pixels.is_empty() and shown_pixels != expected_pixels:
		_fail("Paperdoll portrait pixels changed across floors " + phase)
		return false
	return true

func _check_layout(main: Node, phase: String) -> bool:
	var ui: Control = main.get_node("GameUI/UIRoot")
	var bag: Control = ui.get_node("InventoryPanel")
	var grid: Control = bag.find_child("InventoryGrid", true, false)
	var paperdoll: Control = bag.find_child("Paperdoll", true, false)
	var selection: Control = bag.find_child("SelectionInfo", true, false)
	var scroll: Control = bag.find_child("InventoryScroll", true, false)
	var rect := bag.get_global_rect()
	if not bag.visible or grid == null or paperdoll == null or scroll == null or selection == null:
		_fail("Backpack UI is missing " + phase)
		return false
	if not paperdoll.visible or not scroll.visible or grid.get_child_count() < 40 \
		or grid.custom_minimum_size.x < 438.0 or rect.position.x < 0.0 \
		or rect.end.x > ui.size.x or rect.position.y < 0.0 or rect.end.y > ui.size.y:
		_fail("Backpack geometry or combined equipment/grid view changed " + phase)
		return false
	var hero_preview := bag.find_child("HeroPaperdoll", true, false) as Control
	var stage: Control = paperdoll.find_child("PortraitStage", true, false)
	var stats: Control = bag.find_child("EquipmentStatsRail", true, false)
	var weapon: Control = paperdoll.get_node("Slot_weapon")
	var shield: Control = paperdoll.get_node("Slot_offhand")
	if hero_preview == null or stage == null or stats == null \
			or hero_preview.get_global_rect().get_center().distance_to(stage.get_global_rect().get_center()) > 2.0 \
			or stats.get_global_rect().end.x > paperdoll.get_global_rect().position.x \
			or weapon.get_global_rect().position.y < stage.get_global_rect().end.y \
			or shield.get_global_rect().position.y < stage.get_global_rect().end.y:
		_fail("Equipment showcase lost its stat rail, centered portrait, or separate weapon row " + phase)
		return false
	if selection.size.x < bag.size.x * 0.8 or selection.get_global_rect().end.y > rect.end.y - 1.0:
		_fail("Inventory hint/footer is clipped outside the panel " + phase)
		return false
	var filters := ["BackpackFilterAll", "BackpackFilterGear", "BackpackFilterSupplies"]
	for filter_name in filters:
		if bag.find_child(filter_name, true, false) is not Button:
			_fail("Backpack category control is missing: " + filter_name + " " + phase)
			return false
	return true

func _check_category_filters(main: Node, bag: Control) -> bool:
	var grid: Control = bag.find_child("InventoryGrid", true, false)
	var mail: Control
	var timber: Control
	for child in grid.get_children():
		if child is Button:
			if child.tooltip_text.begins_with("Wayfarer Mail") or child.tooltip_text.begins_with("行旅鎖甲"):
				mail = child
			elif child.tooltip_text.begins_with("Timber") or child.tooltip_text.begins_with("木材"):
				timber = child
	if mail == null or timber == null:
		_fail("Category fixture gear or supply item is missing")
		return false
	var mail_position := mail.position
	var timber_position := timber.position
	var expected := _pack_state(main.CaptureSnapshot())
	(bag.find_child("BackpackFilterGear", true, false) as Button).emit_signal("pressed")
	await process_frame
	if mail.modulate.a < 0.99 or timber.modulate.a > 0.3 or timber.mouse_filter != Control.MOUSE_FILTER_IGNORE:
		_fail("Equipment filter should emphasize gear and leave filtered supplies as occupied ghost cells")
		return false
	(bag.find_child("BackpackFilterSupplies", true, false) as Button).emit_signal("pressed")
	await process_frame
	if mail.modulate.a > 0.3 or timber.modulate.a < 0.99 or mail.mouse_filter != Control.MOUSE_FILTER_IGNORE:
		_fail("Supplies filter should emphasize supplies and leave filtered gear as occupied ghost cells")
		return false
	if mail.position != mail_position or timber.position != timber_position or _pack_state(main.CaptureSnapshot()) != expected:
		_fail("Changing backpack categories moved items or changed saved inventory state")
		return false
	(bag.find_child("BackpackFilterAll", true, false) as Button).emit_signal("pressed")
	await process_frame
	if mail.modulate.a < 0.99 or timber.modulate.a < 0.99:
		_fail("All Items filter did not restore every item")
		return false
	return true

func _check_compact_viewport(main: Node, bag: Control) -> bool:
	var window := root.get_window()
	var original_size := window.size
	window.size = Vector2i(960, 540)
	await process_frame
	await process_frame
	var ui: Control = main.get_node("GameUI/UIRoot")
	var paperdoll: Control = bag.find_child("Paperdoll", true, false)
	var scroll: Control = bag.find_child("InventoryScroll", true, false)
	var selection: Control = bag.find_child("SelectionInfo", true, false)
	var rect := bag.get_global_rect()
	var scroll_rect := scroll.get_global_rect() if scroll != null else Rect2()
	var selection_rect := selection.get_global_rect() if selection != null else Rect2()
	var valid: bool = paperdoll != null and paperdoll.size.y < 210.0 and rect.position.y >= 0.0 \
		and rect.end.y <= ui.size.y and scroll != null and scroll.size.y > 0.0 \
		and scroll_rect.position.y >= rect.position.y and scroll_rect.end.y <= rect.end.y \
		and selection != null and selection_rect.end.y <= rect.end.y
	window.size = original_size
	await process_frame
	if not valid:
		_fail("Reduced-height viewport did not keep the compact paperdoll and backpack inside the panel")
		return false
	return true

func _capture(main: Node, filename: String) -> void:
	var directory := OS.get_environment("ABYSSAL_INVENTORY_CAPTURE_DIR").strip_edges()
	if directory.is_empty() or DisplayServer.get_name() == "headless": return
	await RenderingServer.frame_post_draw
	DirAccess.make_dir_recursive_absolute(directory)
	main.get_viewport().get_texture().get_image().save_png(directory.path_join(filename))

func _mouse_motion(point: Vector2, previous: Vector2, held: bool) -> void:
	if native_pointer:
		root.warp_mouse(point)
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	motion.relative = point - previous
	motion.button_mask = MOUSE_BUTTON_MASK_LEFT if held else 0
	root.push_input(motion, true)

func _mouse_button(point: Vector2, pressed: bool) -> void:
	var mouse := InputEventMouseButton.new()
	mouse.position = point
	mouse.global_position = point
	mouse.button_index = MOUSE_BUTTON_LEFT
	mouse.pressed = pressed
	root.push_input(mouse, true)

func _drag_item(source: Control, destination: Control, local_point: Vector2) -> bool:
	var start := source.get_global_transform_with_canvas() * (source.size * 0.5)
	var finish := destination.get_global_transform_with_canvas() * local_point
	_mouse_motion(start, start, false)
	_mouse_button(start, true)
	await process_frame
	_mouse_motion(finish, start, true)
	await process_frame
	if not root.gui_is_dragging():
		_fail("Real mouse movement did not start an inventory drag")
		return false
	_mouse_motion(finish, finish, true)
	await process_frame
	var preview := root.find_child("InventoryDragPreview", true, false) as Control
	var icon := preview.get_child(0) as TextureRect if preview != null else null
	var icon_center := icon.get_global_transform_with_canvas() * (icon.size * 0.5) if icon != null else Vector2.INF
	var pointer := root.get_mouse_position() if native_pointer else finish
	if icon == null or icon.texture == null or icon.modulate.a != 1.0 or icon_center.distance_to(pointer) > 1.0:
		_fail("Held icon must be opaque and centered on the cursor: center=%s pointer=%s root=%s image=%s size=%s" % [
			icon_center, pointer, preview.get_global_transform_with_canvas().origin if preview != null else Vector2.INF,
			icon.position if icon != null else Vector2.INF, icon.size if icon != null else Vector2.ZERO])
		return false
	# The engine uses the physical pointer for drop hit-testing. Headless can
	# still verify the moving preview and cancellation during the same trip.
	if not native_pointer:
		root.gui_cancel_drag()
	_mouse_button(finish, false)
	await process_frame
	if root.gui_is_dragging():
		_fail("Releasing the mouse did not end the inventory drag.")
		return false
	return true

func _run() -> void:
	save_path = "/tmp/abyssal-inventory-camp-roundtrip-%d/world.json" % OS.get_process_id()
	DirAccess.make_dir_recursive_absolute(save_path.get_base_dir())
	for suffix in ["", ".tmp", ".bak", ".bak.tmp", ".restore.tmp"]:
		if FileAccess.file_exists(save_path + suffix): DirAccess.remove_absolute(save_path + suffix)
	var scene := load("res://Scenes/Main.tscn") as PackedScene
	if scene == null:
		_fail("Main scene failed to load")
		return
	var main := _main(scene)
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Pack Roundtrip")
	await process_frame
	var fixture: Dictionary = main.CaptureSnapshot()
	var hero: Dictionary = fixture.characters[0]
	hero.inventory = ["Healing Draught", "Healing Draught", "Wayfarer Mail", "Timber", "Survey Rubbing", "Ashen Herb"]
	hero.inventory_slots = {"Healing Draught":"2,1", "Wayfarer Mail":"5,0", "Timber":"0,0", "Survey Rubbing":"8,2"}
	hero.equipment = {"weapon":"Rustbound Sword", "head":"Ashen Hood"}
	hero.damage = 18.0
	fixture.characters[0] = hero
	fixture.portal_network_active = true
	fixture.highest_floor = 1
	main.RestoreSnapshot(fixture)
	await process_frame
	var expected: Dictionary
	var bag: Control = main.get_node("GameUI/UIRoot/InventoryPanel")
	var minimap: Control = main.get_node("GameUI/UIRoot/FogMinimap")
	var fps_readout: Control = main.get_node("GameUI/UIRoot/EngineFpsReadout")
	var backpack_view: Control = bag.find_child("BackpackColumn", true, false)
	var attributes_view: Control = bag.find_child("EquipmentColumn", true, false)
	if not minimap.visible or minimap.IsOverview:
		_fail("Floor 0 should start with the shared local surface minimap visible")
		return
	var camp_map_key := InputEventKey.new()
	camp_map_key.keycode = KEY_TAB
	camp_map_key.pressed = true
	Input.parse_input_event(camp_map_key)
	await process_frame
	if not minimap.visible or not minimap.IsOverview:
		_fail("Floor 0 Tab did not expand the local minimap to the region overview")
		return
	var open_key := InputEventKey.new()
	open_key.keycode = KEY_B
	open_key.pressed = true
	Input.parse_input_event(open_key)
	await process_frame
	if minimap.visible or fps_readout.visible or not backpack_view.visible:
		_fail("The shared backpack did not hide the Floor 0 minimap and FPS readout")
		return
	var attributes_key := InputEventKey.new()
	attributes_key.keycode = KEY_I
	attributes_key.pressed = true
	Input.parse_input_event(attributes_key)
	await process_frame
	if backpack_view.visible or not attributes_view.visible:
		_fail("I did not switch the shared panel to attributes on Floor 0")
		return
	var backpack_key := InputEventKey.new()
	backpack_key.keycode = KEY_B
	backpack_key.pressed = true
	Input.parse_input_event(backpack_key)
	await process_frame
	if not _check_layout(main, "at the real camp"): return
	if not await _check_category_filters(main, bag): return
	if not await _check_compact_viewport(main, bag): return
	await _capture(main, "floor0-inventory.png")
	var close_floor0_bag := InputEventKey.new()
	close_floor0_bag.keycode = KEY_ESCAPE
	close_floor0_bag.pressed = true
	Input.parse_input_event(close_floor0_bag)
	await process_frame
	if not minimap.visible or not minimap.IsOverview or not fps_readout.visible:
		_fail("Closing the shared backpack did not restore the Floor 0 regional minimap and FPS readout")
		return
	var close_camp_map := InputEventKey.new()
	close_camp_map.keycode = KEY_TAB
	close_camp_map.pressed = true
	Input.parse_input_event(close_camp_map)
	await process_frame
	var reopen_floor0_bag := InputEventKey.new()
	reopen_floor0_bag.keycode = KEY_B
	reopen_floor0_bag.pressed = true
	Input.parse_input_event(reopen_floor0_bag)
	await process_frame
	expected = _pack_state(main.CaptureSnapshot())
	var camp_grid := bag.find_child("InventoryGrid", true, false) as Control
	var camp_weapon := bag.find_child("Slot_weapon", true, false) as Control
	if native_pointer:
		var potion_button: Control
		for child in camp_grid.get_children():
			if child is Button and ((child as Button).tooltip_text.contains("Healing Draught") or (child as Button).tooltip_text.contains("治療藥劑")):
				potion_button = child
				break
		var world_drop: Control = main.get_node("GameUI/UIRoot/InventoryWorldDropTarget")
		if potion_button == null or not world_drop.visible:
			_fail("Backpack potion or ground drop target was unavailable for native drag")
			return
		if not await _drag_item(potion_button, world_drop, Vector2(250, 360)): return
		var drop_dialog := root.find_child("DropQuantity", true, false) as AcceptDialog
		if drop_dialog == null or not drop_dialog.visible:
			_fail("Dragging a potion stack outside did not ask how many to drop")
			return
		if not _check_pack(main, expected, "before confirming the drop quantity"): return
		(drop_dialog.find_child("DropCount", true, false) as SpinBox).value = 1
		drop_dialog.get_ok_button().pressed.emit()
		await process_frame
		expected.inventory.erase("Healing Draught")
		if not _check_pack(main, expected, "after dragging a potion outside the inventory"): return
		var dropped_potion: Node2D
		for child in main.get_node("World").get_children():
			if child.get("Kind") == "dropped_item" and child.get("Detail") == "Healing Draught":
				dropped_potion = child
				break
		if dropped_potion == null or dropped_potion.global_position.distance_to(main.get_node("World/Player").global_position) < 28.0:
			_fail("Native outside-panel drag did not leave a reachable ground potion")
			return
	# The dummy display backend has no physical pointer for Godot's drag threshold.
	# Run pointer checks on X11; headless still exercises layout, transitions and persistence.
	if native_pointer:
		if not await _drag_item(camp_weapon, camp_grid, Vector2(5 * 44 + 21, 65)): return
		if not _check_pack(main, expected, "after an occupied sword drop"): return
		if not await _drag_item(camp_weapon, camp_grid, Vector2(9 * 44 + 21, 65)): return
		expected.inventory.append("Rustbound Sword")
		expected.equipment.erase("weapon")
		expected.placements["Rustbound Sword"] = "9,0"
		if not _check_pack(main, expected, "after the camp weapon slot → backpack drag"): return
	var camp_rect := bag.get_global_rect()
	var campaign_id: String = main.CaptureSnapshot().world_id
	var active_id: String = main.CaptureSnapshot().active_character_id
	var inventory_ornament := bag.find_child("InventoryOrnament", true, false) as NinePatchRect
	if inventory_ornament == null or inventory_ornament.texture == null or inventory_ornament.texture.get_size() != Vector2(96, 96):
		_fail("Inventory panel must use the original 96×96 pixel etched frame.")
		return
	var frame_texture := inventory_ornament.texture
	var hero_preview := bag.find_child("HeroPaperdoll", true, false) as TextureRect
	var animator := main.get_node("World/Player/RpgMakerCharacterAnimator")
	var live_portrait := animator.get("WardrobePortrait") as Texture2D
	if hero_preview == null or live_portrait == null or hero_preview.texture == null \
			or hero_preview.texture.get_size() != live_portrait.get_size() \
			or hero_preview.texture.get_image().get_data() != live_portrait.get_image().get_data():
		_fail("Equipment paperdoll must display the live composed wardrobe portrait.")
		return
	var portrait_pixels := hero_preview.texture.get_image().get_data()
	if not main.get_node("PersistenceBridge").SaveSnapshot(main.CaptureSnapshot()):
		_fail("Could not save camp backpack: " + main.get_node("PersistenceBridge").GetLastError())
		return
	var close_key := InputEventKey.new()
	close_key.keycode = KEY_ESCAPE
	close_key.pressed = true
	Input.parse_input_event(close_key)
	var release_key := InputEventKey.new()
	release_key.keycode = KEY_ESCAPE
	release_key.pressed = false
	Input.parse_input_event(release_key)
	await process_frame
	var player: Node2D = main.get_node("World/Player")
	var stair: Node2D = main.get_node("World/Marker_stair_0")
	player.global_position = stair.global_position
	await process_frame
	main.InteractNearest()
	await process_frame
	if main.CurrentFloor != 1:
		_fail("Could not descend from camp to Floor 1")
		return
	if not _check_pack(main, expected, "after descending"): return
	var dungeon_minimap: Control = main.get_node("GameUI/UIRoot/FogMinimap")
	var dungeon_fps_readout: Control = main.get_node("GameUI/UIRoot/EngineFpsReadout")
	if not dungeon_minimap.visible or dungeon_minimap.IsOverview or not dungeon_fps_readout.visible:
		_fail("The dungeon minimap was not restored after the surface transition")
		return
	var dungeon_tab := InputEventKey.new()
	dungeon_tab.keycode = KEY_TAB
	dungeon_tab.pressed = true
	Input.parse_input_event(dungeon_tab)
	await process_frame
	if not dungeon_minimap.visible or not dungeon_minimap.IsOverview:
		_fail("Dungeon Tab did not expand the local fog minimap")
		return
	Input.parse_input_event(dungeon_tab)
	await process_frame
	if dungeon_minimap.IsOverview:
		_fail("Dungeon Tab did not restore the local fog minimap")
		return
	var dungeon_map_key := InputEventKey.new()
	dungeon_map_key.keycode = KEY_M
	dungeon_map_key.pressed = true
	Input.parse_input_event(dungeon_map_key)
	await process_frame
	if not dungeon_minimap.IsOverview:
		_fail("M did not open the dungeon floor chart")
		return
	Input.parse_input_event(dungeon_map_key)
	await process_frame
	var dungeon_open := InputEventKey.new()
	dungeon_open.keycode = KEY_B
	dungeon_open.pressed = true
	Input.parse_input_event(dungeon_open)
	await process_frame
	if dungeon_minimap.visible or dungeon_fps_readout.visible or not backpack_view.visible:
		_fail("The shared backpack did not hide the dungeon minimap and FPS readout")
		return
	var dungeon_attributes := InputEventKey.new()
	dungeon_attributes.keycode = KEY_I
	dungeon_attributes.pressed = true
	Input.parse_input_event(dungeon_attributes)
	await process_frame
	if backpack_view.visible or not attributes_view.visible:
		_fail("I did not switch the shared panel to attributes in the dungeon")
		return
	var dungeon_backpack := InputEventKey.new()
	dungeon_backpack.keycode = KEY_B
	dungeon_backpack.pressed = true
	Input.parse_input_event(dungeon_backpack)
	await process_frame
	if not _check_layout(main, "in the dungeon"): return
	await _capture(main, "dungeon-inventory.png")
	if not _check_paperdoll_matches_live_wardrobe(main, portrait_pixels, "after descending"): return
	var dungeon_ornament := bag.find_child("InventoryOrnament", true, false) as NinePatchRect
	if bag != main.get_node("GameUI/UIRoot/InventoryPanel") or bag.get_global_rect() != camp_rect \
			or dungeon_ornament == null or dungeon_ornament.texture != frame_texture:
		_fail("The dungeon opened a different backpack interface.")
		return
	var close_dungeon_bag := InputEventKey.new()
	close_dungeon_bag.keycode = KEY_ESCAPE
	close_dungeon_bag.pressed = true
	Input.parse_input_event(close_dungeon_bag)
	await process_frame
	if not dungeon_minimap.visible or not dungeon_fps_readout.visible:
		_fail("Closing the shared backpack did not restore the dungeon minimap and FPS readout")
		return
	var reopen_dungeon_bag := InputEventKey.new()
	reopen_dungeon_bag.keycode = KEY_B
	reopen_dungeon_bag.pressed = true
	Input.parse_input_event(reopen_dungeon_bag)
	await process_frame
	if native_pointer and not await _check_dungeon_sword_drag(main, bag, expected): return
	var world_id: String = main.CaptureSnapshot().world_id
	if world_id != campaign_id or main.CaptureSnapshot().active_character_id != active_id:
		_fail("The actual stair replaced the campaign or player identity.")
		return
	if not main.get_node("PersistenceBridge").SaveSnapshot(main.CaptureSnapshot()):
		_fail("Could not save dungeon backpack")
		return
	main.queue_free()
	await process_frame
	var resumed := _main(scene)
	root.add_child(resumed)
	await process_frame
	if not resumed.get_node("PersistenceBridge").RestoreFromDisk():
		_fail("Could not reload saved dungeon backpack")
		return
	await process_frame
	if resumed.CurrentFloor != 1 or resumed.CaptureSnapshot().world_id != world_id:
		_fail("Reload did not resume the same world on the saved dungeon floor")
		return
	if not _check_pack(resumed, expected, "after save/reload in the dungeon"): return
	var resumed_bag: Control = resumed.get_node("GameUI/UIRoot/InventoryPanel")
	var key := InputEventKey.new()
	key.keycode = KEY_B
	key.pressed = true
	Input.parse_input_event(key)
	await process_frame
	if not _check_layout(resumed, "after save/reload in the dungeon"): return
	if not _check_paperdoll_matches_live_wardrobe(resumed, portrait_pixels, "after save/reload in the dungeon"): return
	var restored_grid: Control = resumed_bag.find_child("InventoryGrid", true, false)
	var mail_cell: Button
	var timber_cell: Button
	for child in restored_grid.get_children():
		if child is Button and ((child as Button).tooltip_text.contains("Wayfarer Mail") or (child as Button).tooltip_text.contains("行旅鎖甲")):
			mail_cell = child
		if child is Button and ((child as Button).tooltip_text.contains("Timber") or (child as Button).tooltip_text.contains("木材")):
			timber_cell = child
	if mail_cell == null or mail_cell.position != Vector2(5 * 44, 0) or timber_cell == null or timber_cell.position != Vector2.ZERO:
		_fail("Manual item positions changed after adding an alphabetically earlier item or reloading")
		return
	# Return by the supported waystone menu; the active world ID and pack remain the same.
	var close_inventory := InputEventKey.new()
	close_inventory.keycode = KEY_ESCAPE
	close_inventory.pressed = true
	Input.parse_input_event(close_inventory)
	await process_frame
	var waystone: Node2D = resumed.get_node("World/Marker_waystone_1")
	resumed.get_node("World/Player").global_position = waystone.global_position
	for frame_index in 3:
		await process_frame
	Input.action_press("interact")
	await process_frame
	await process_frame
	Input.action_release("interact")
	var camp_button: Button
	for button in resumed.find_children("*", "Button", true, false):
		if (button as Button).text.begins_with("FLOOR 00") or (button as Button).text.begins_with("第 00"):
			camp_button = button
			break
	if camp_button == null:
		_fail("Waystone menu did not offer the saved camp floor")
		return
	camp_button.emit_signal("pressed")
	await process_frame
	if resumed.CurrentFloor != 0 or resumed.CaptureSnapshot().world_id != world_id:
		_fail("Waystone return did not reach camp in the same world")
		return
	if not _check_pack(resumed, expected, "after returning to camp"): return
	if native_pointer and not _has_ground_item(resumed, "Healing Draught"):
		_fail("Dragged ground potion did not persist through floor travel and save/reload")
		return
	if not resumed.get_node("PersistenceBridge").SaveSnapshot(resumed.CaptureSnapshot()):
		_fail("Could not save after returning to camp")
		return
	resumed.queue_free()
	await process_frame
	var camp_reload := _main(scene)
	root.add_child(camp_reload)
	await process_frame
	if not camp_reload.get_node("PersistenceBridge").RestoreFromDisk():
		_fail("Could not reload the same world at camp")
		return
	await process_frame
	if camp_reload.CurrentFloor != 0 or camp_reload.CaptureSnapshot().world_id != world_id:
		_fail("Save/reload after the real return trip changed camp floor or world identity")
		return
	if not _check_pack(camp_reload, expected, "after camp return save/reload"): return
	if native_pointer and not _has_ground_item(camp_reload, "Healing Draught"):
		_fail("Dragged ground potion was not restored from the existing marker save format")
		return
	paused = false
	camp_reload.queue_free()
	await process_frame
	await process_frame
	# Begin managed cleanup only after the scenario's C# scene wrappers go out of scope.
	call_deferred("_finish")

func _check_dungeon_sword_drag(main: Node, bag: Control, expected: Dictionary) -> bool:
	var grid := bag.find_child("InventoryGrid", true, false) as Control
	var sword: Button
	for child in grid.get_children():
		if child is Button and child.position == Vector2(9 * 44, 0):
			sword = child
			break
	if sword == null:
		_fail("The same sword was not at the camp drop position in the dungeon.")
		return false
	var weapon := bag.find_child("Slot_weapon", true, false) as Control
	if not await _drag_item(sword, weapon, weapon.size * 0.5): return false
	var equipped := _pack_state(main.CaptureSnapshot())
	var animator: RpgMakerCharacterAnimator = main.get_node("World/Player/RpgMakerCharacterAnimator")
	if equipped.equipment.get("weapon") != "Rustbound Sword" or equipped.inventory.has("Rustbound Sword") \
			or equipped.placements.has("Rustbound Sword") or not animator.HasWeapon:
		_fail("The dungeon drag did not equip the sword on the active hero.")
		return false
	# Its footprint would overlap Survey Rubbing in row 2.
	if not await _drag_item(weapon, grid, Vector2(8 * 44 + 21, 109)): return false
	if not _check_pack(main, equipped, "after the occupied dungeon drop"): return false
	if not await _drag_item(weapon, grid, Vector2(9 * 44 + 21, 65)): return false
	return _check_pack(main, expected, "after the dungeon weapon slot → backpack drag")

func _finish() -> void:
	var gc_probe := ManagedGarbageCollectionProbe.new()
	root.add_child(gc_probe)
	gc_probe.CollectAndWaitForFinalizers()
	await process_frame
	gc_probe.CollectAndWaitForFinalizers()
	await process_frame
	gc_probe.queue_free()
	await process_frame
	print("PASS: real camp → dungeon → waystone camp trip preserves one backpack and world across save/reload")
	quit(0)
