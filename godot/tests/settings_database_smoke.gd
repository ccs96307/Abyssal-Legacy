extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _check(ok: bool, message: String) -> bool:
	if ok: return true
	push_error(message)
	quit(1)
	return false

func _click(button: Control) -> void:
	var point := button.get_global_rect().get_center()
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = point
		event.global_position = point
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		root.push_input(event, true)
		await process_frame

func _text(node: Node) -> String:
	var result: String = node.text + "\n" if node is Label else ""
	for child in node.get_children(): result += _text(child)
	return result

func _capture(file: String) -> void:
	var dest := OS.get_environment("ABYSSAL_SETTINGS_SHOTS")
	if dest.is_empty(): return
	for frame in range(5): await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(dest.path_join(file))

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-settings-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Mira")
	await process_frame
	var gear := main.get_node("GameUI/UIRoot/SettingsGear") as Button
	var overlay := main.get_node("GameUI/UIRoot/SettingsOverlay") as Control
	if not _check(gear.icon != null and gear.text.is_empty(), "Visible settings entry was not a pixel icon"): return
	await _click(gear)
	if not _check(overlay.visible and paused, "Settings did not open as a paused modal"): return
	var language := overlay.find_child("LanguageToggle", true, false) as Button
	if language.text == "English": await _click(language)
	await _capture("settings.png")
	var slider := overlay.find_child("MasterVolume", true, false) as HSlider
	slider.value = 40
	if not _check(is_equal_approx(AudioServer.get_bus_volume_db(0), linear_to_db(0.4)), "Master volume slider did not apply to the audio bus"): return

	await _click(overlay.find_child("CatalogTab", true, false))
	var category := overlay.find_child("CatalogCategory", true, false) as OptionButton
	var list := overlay.find_child("CatalogEntries", true, false)
	if not _check("鏽鎖長劍" in _text(list) and "stormworn_blade" in _text(list), "Developer database did not expose starter and generated weapons"): return
	category.select(2)
	category.item_selected.emit(2)
	await process_frame
	if not _check("鉛重" in _text(list) and "空蝕" in _text(list), "Database is missing curse descriptions"): return
	await _capture("database.png")
	category.select(4)
	category.item_selected.emit(4)
	var filter := overlay.find_child("CatalogSearch", true, false) as LineEdit
	filter.text = "death.title"
	filter.text_changed.emit(filter.text)
	await process_frame
	var matched := _text(list)
	if not _check("has fallen" in matched and "已殞落" in matched and not "giant_rat" in matched, "Filtered death dictionary did not show both locales"): return
	await _capture("death-database.png")
	await _click(overlay.find_child("CloseSettings", true, false))
	if not _check(not overlay.visible and not paused, "Closing Settings did not restore gameplay"): return

	var stair := main.get_node("World/Marker_stair_0") as Node2D
	main.get_node("World/Player").global_position = stair.global_position
	await process_frame
	main.InteractNearest()
	await process_frame
	if not _check(main.CurrentFloor == 1, "Test did not reach the dungeon through the stair"): return
	var rat: Node
	for foe in get_nodes_in_group("damageable"):
		var animator := foe.get_node_or_null("CreatureAnimator")
		if animator != null and animator.AssetId == "giant_rat":
			rat = foe
			break
	if not _check(rat != null, "Dungeon test did not find any rats"): return
	main.get_node("World/Player/Health").emit_signal("Died", rat)
	await process_frame
	var death := main.get_node("GameUI/UIRoot/Overlay") as Control
	if not _check(death.visible and paused and "Mira 已殞落" in _text(death) and "巨鼠" in _text(death),
		"Death overlay did not show the actual rat cause in Traditional Chinese"): return
	await _capture("death.png")

	await _click(gear)
	await _click(overlay.find_child("PreferencesTab", true, false))
	await _click(overlay.find_child("LanguageToggle", true, false))
	await _click(overlay.find_child("CloseSettings", true, false))
	if not _check(paused and death.visible and "Mira has fallen" in _text(death) and "Giant Rat" in _text(death),
		"Changing the language did not refresh the death message or preserve its pause"): return
	print("PASS: pixel gear, settings pause/audio, weapons and affix database, bilingual death entries, actual cause, and language change while dead")
	quit(0)
