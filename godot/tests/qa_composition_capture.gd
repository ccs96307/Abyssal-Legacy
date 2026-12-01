extends SceneTree

## QA-only screenshots from the live Godot viewport after room/camera composition fixes.
const OUT := "res://../docs/art/qa_gameplay_screenshots"

func _initialize() -> void:
	call_deferred("_run")

func _capture(main: Node, filename: String) -> void:
	var tree := main.get_tree()
	tree.paused = false
	var toast := main.get_node_or_null("GameUI/UIRoot/MessageToast")
	if toast != null: toast.visible = false
	var overlay := main.get_node_or_null("GameUI/UIRoot/Overlay")
	if overlay != null: overlay.visible = false
	for i in range(4): await process_frame
	if toast != null: toast.visible = false
	if overlay != null: overlay.visible = false
	await RenderingServer.frame_post_draw
	var image: Image = main.get_viewport().get_texture().get_image()
	var path := ProjectSettings.globalize_path(OUT + "/" + filename)
	var err := image.save_png(path)
	if err != OK: push_error("capture failed %s: %s" % [path, error_string(err)])
	else: print("CAPTURE %s %dx%d" % [path, image.get_width(), image.get_height()])

func _floor_snapshot(main: Node, floor: int) -> void:
	var snapshot: Dictionary = main.CaptureSnapshot()
	snapshot["floor"] = floor
	snapshot["highest_floor"] = 5
	snapshot["player_position"] = Vector2(248, 408)
	var progress: Dictionary = snapshot["floors"]
	progress[str(floor)] = {"objective": 0, "stable": false, "generation": 0, "boss_defeated": false, "altars": []}
	snapshot["floors"] = progress
	main.RestoreSnapshot(snapshot)
	var dungeon: Node = main.get_node("World/DungeonWorld")
	main.get_node("World/Player").global_position = dungeon.GetSpawnPosition()
	await process_frame

func _button(node: Node, wanted: String) -> bool:
	if node is Button and node.text == wanted:
		node.emit_signal("pressed")
		return true
	for child in node.get_children():
		if _button(child, wanted): return true
	return false

func _run() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	DirAccess.make_dir_recursive_absolute("/tmp/abyssal-qa-composition")
	for suffix in ["", ".tmp", ".bak", ".bak.tmp", ".restore.tmp"]:
		var old_save: String = "/tmp/abyssal-qa-composition/world.json" + suffix
		if FileAccess.file_exists(old_save): DirAccess.remove_absolute(old_save)
	var scene: PackedScene = load("res://Scenes/Main.tscn")
	var main: Node = scene.instantiate()
	main.WorldSeed = 5904289
	var bridge: Node = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-qa-composition/world.json")
	root.add_child(main)
	await process_frame
	main.StartNewWorld("艾琳")
	var pack_key := InputEventKey.new()
	pack_key.keycode = KEY_B
	pack_key.pressed = true
	Input.parse_input_event(pack_key)
	await process_frame
	await _capture(main, "inventory-panel.png")
	var close_key := InputEventKey.new()
	close_key.keycode = KEY_ESCAPE
	close_key.pressed = true
	Input.parse_input_event(close_key)
	await process_frame
	await _capture(main, "floor-00-entrance.png")
	for floor in range(1, 6):
		await _floor_snapshot(main, floor)
		await _capture(main, "floor-%02d-live-scene.png" % floor)
		if floor == 1:
			var player: Node2D = main.get_node("World/Player")
			var enemy: Node2D
			for child in main.get_node("World").get_children():
				if str(child.name).begins_with("enemy-1-"):
					enemy = child
					break
			if enemy != null:
				player.global_position = enemy.global_position + Vector2(18, 18)
				for i in range(4): await process_frame
				print("MELEE QA PLAYER=%s SPAWN=%s CAMERA=%s" % [str(player.global_position), str(main.get_node("World/DungeonWorld").GetSpawnPosition()), str(player.get_node("Camera2D").get_screen_center_position())])
				Input.action_press("attack")
				for i in range(4): await physics_frame
				Input.action_release("attack")
				await _capture(main, "floor-01-live-melee.png")
				if OS.get_cmdline_user_args().has("--melee-only"):
					print("PASS: refreshed live melee capture at player position %s" % str(player.global_position))
					quit(0)
					return
		if floor == 5:
			var boss: Node2D = main.get_node("World/Abyssal Guardian")
			main.get_node("World/Player").global_position = boss.global_position + Vector2(40, 111)
			Input.action_press("move_up")
			for i in range(5): await physics_frame
			Input.action_release("move_up")
			await _capture(main, "floor-05-guardian-scene.png")
	print("PASS: refreshed live viewport captures for Floors 0–5 and live melee")
	quit(0)
