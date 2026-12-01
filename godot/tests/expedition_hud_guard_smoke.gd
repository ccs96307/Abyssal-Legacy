extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _require(value: bool, failure: String) -> bool:
	if value: return true
	push_error(failure)
	quit(1)
	return false

func _key(code: Key) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.pressed = true
	root.push_input(event, true)
	await process_frame

func _button(the_root: Node, english: String, chinese: String) -> Button:
	for child in the_root.find_children("*", "Button", true, false):
		if child.text.begins_with(english) or child.text.begins_with(chinese): return child
	return null

func _right(down: bool) -> void:
	var button := InputEventMouseButton.new()
	button.button_index = MOUSE_BUTTON_RIGHT
	button.pressed = down
	Input.parse_input_event(button)
	await physics_frame
	await physics_frame

func _capture(name: String) -> void:
	var output := OS.get_environment("ABYSSAL_HUD_CAPTURE")
	if output.is_empty() or DisplayServer.get_name() == "headless": return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-hud-guard-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	main.StartNewWorld("HUD and shield QA")
	await process_frame
	var snapshot: Dictionary = main.CaptureSnapshot()
	snapshot.characters[0].equipment.offhand = "Aegis Buckler"
	snapshot.characters[0].xp = 39
	main.RestoreSnapshot(snapshot)
	await process_frame
	var ui := main.get_node("GameUI/UIRoot")
	var player := main.get_node("World/Player") as CharacterBody2D
	var minimap := ui.get_node("FogMinimap") as Control
	if not _require(minimap.anchor_bottom == 1 and minimap.anchor_right == 0
			and ui.get_node("TopHud").get_theme_stylebox("panel").bg_color.a < .35
			and ui.find_child("XpBar", true, false).value == 39,
			"Map, transparent status background and XP did not appear in the requested HUD positions"): return

	await _key(KEY_R)
	if not _require(player.RunMode, "R did not enable persistent running"): return
	await _key(KEY_R)
	if not _require(not player.RunMode, "R did not toggle back to walking"): return
	await _key(KEY_R)

	var routes := ui.get_node("CampRoutes") as Button
	if not _require(routes.visible, "Camp waystone control is missing"): return
	routes.pressed.emit()
	await process_frame
	var destination := _button(ui.get_node("Overlay"), "Floor 2", "第 2 層")
	if not _require(destination != null and destination.is_visible_in_tree(), "Camp waystone cannot choose Floor 2"): return
	destination.pressed.emit()
	await process_frame
	if not _require(main.CurrentFloor == 2, "Camp waystone did not arrive at Floor 2"): return

	player = main.get_node("World/Player") as CharacterBody2D
	if not _require(player.RunMode and player.HasShield, "The transition dropped run mode or equipped shield"): return
	var world := main.get_node("World")
	var enemies: Array[CharacterBody2D] = []
	for node in world.get_children():
		if node is CharacterBody2D and str(node.name).begins_with("enemy-2-"):
			node.set_physics_process(false)
			enemies.append(node)
	if not _require(enemies.size() >= 30, "Floor 2 did not contain a larger live enemy roster"): return
	var initial_pos := player.global_position
	var guard := player.get_node("ShieldGuard") as Node2D
	await _right(true)
	for i in range(10): await physics_frame
	if not _require(player.IsGuarding and guard.visible, "Right-click did not raise the shield animation"): return
	var attacker = enemies[0]
	attacker.global_position = player.global_position + player.GuardFacing * 27
	attacker.AttackPattern = "bite"
	attacker.AttackRadius = 45
	attacker.TelegraphDuration = .18
	attacker.AttackDamage = 18
	attacker.set_physics_process(true)
	var health := player.get_node("Health")
	var hp_before: float = health.CurrentHealth
	var ap_before: float = player.Stamina
	for frame in range(90):
		await physics_frame
		if health.CurrentHealth < hp_before: break
	attacker.set_physics_process(false)
	if not _require(health.CurrentHealth < hp_before and hp_before - health.CurrentHealth < 8 and player.Stamina < ap_before,
			"Frontal block did not reduce real enemy damage and spend stamina"): return
	await _capture("shield-guard")
	await _right(false)
	if not _require(not player.IsGuarding, "Releasing RMB did not end guard"): return

	player.global_position = initial_pos
	for i in range(3):
		var enemy := enemies[i]
		enemy.global_position = player.global_position + [Vector2(22, -18), Vector2(23, 15), Vector2(-26, 2)][i]
		var enemy_health := enemy.get_node("Health")
		if i == 2: enemy_health.MaxHealth = 58
		enemy_health.CurrentHealth = 58 if i == 2 else 1
	await _key(KEY_F)
	await physics_frame
	await process_frame
	var notice := ui.get_node("AttributeNotice") as Button
	if not _require(ui.get_node("TargetHud").visible and ui.find_child("TargetName", true, false).text.length() > 0
			and ui.find_child("TargetHealth", true, false).value > 0
			and notice.visible and int(notice.text) >= 5,
			"Enemy target HUD or level point notification failed after actual combat"): return
	await _capture("combat-hud")
	notice.pressed.emit()
	await process_frame
	if not _require(ui.get_node("InventoryPanel").visible and ui.find_child("CloseInventory", true, false).icon != null,
			"Clicking the level-up notice did not open attributes with the pixel close button"): return
	ui.find_child("CloseInventory", true, false).pressed.emit()

	var coin_positions: Array[Vector2] = []
	for child in world.get_children():
		if child is Node2D and str(child.name).begins_with("Marker_drop_coins"):
			coin_positions.append(child.global_position)
	if not _require(coin_positions.size() >= 2, "Combat did not create multiple separate coin piles"): return
	player.global_position = coin_positions[0].lerp(coin_positions[1], .5)
	await process_frame
	await process_frame
	var magnet_count := 0
	for child in world.get_children():
		if str(child.name).contains("GoldPickupFlight") or child is Sprite2D and child.texture != null 				and str(child.texture.resource_path).ends_with("DungeonCoins.png") and child.z_index == 27:
			magnet_count += 1
	if not _require(magnet_count >= 2, "Two nearby piles did not start independent immediate pickup flights"): return

	await _capture("parallel-gold-pickups")
	var before_reset: Dictionary = main.CaptureSnapshot()
	before_reset.floor = 0
	main.RestoreSnapshot(before_reset)
	await process_frame
	routes.pressed.emit()
	await process_frame
	var reset_menu := _button(ui.get_node("Overlay"), "Reset all dungeon", "重置所有地城")
	if not _require(reset_menu != null, "Camp reset command missing"): return
	reset_menu.pressed.emit()
	await process_frame
	var confirm := _button(ui.get_node("Overlay"), "Reset floors 1", "重置第 1")
	if not _require(confirm != null, "Camp reset has no confirmation"): return
	confirm.pressed.emit()
	await process_frame
	var after_reset: Dictionary = main.CaptureSnapshot()
	if not _require(after_reset.characters[0].coins == before_reset.characters[0].coins
			and after_reset.floors["2"].generation == before_reset.floors["2"].generation + 1
			and after_reset.floors["5"].objective == 0,
			"Reset lost acquired gold or left dungeon generation untouched"): return
	print("PASS: transparent vitals and XP, lower-left map, level-up click, run toggle, shield, active target, parallel loot flights, Floor 2 travel and dungeon reset")
	main.queue_free()
	call_deferred("_finish")

func _finish() -> void:
	await process_frame
	await process_frame
	var gc_probe := ManagedGarbageCollectionProbe.new()
	root.add_child(gc_probe)
	gc_probe.CollectAndWaitForFinalizers()
	await process_frame
	gc_probe.CollectAndWaitForFinalizers()
	await process_frame
	gc_probe.queue_free()
	await process_frame
	quit(0)
