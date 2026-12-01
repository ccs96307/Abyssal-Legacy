extends SceneTree

## Saves real Godot game viewport captures. Several states use deterministic fixture
## positioning/raid/recovered-grave setup; all scene art and actors are runtime assets.

const OUTPUT_DIR := "res://../docs/art/qa_gameplay_screenshots"
const SAVE_PATH := "/tmp/abyssal-qa-screenshot-pack/world.json"

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _configure(main: Node) -> void:
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(SAVE_PATH)

func _capture(main: Node, filename: String) -> bool:
	var toast := main.get_node_or_null("GameUI/UIRoot/MessageToast")
	if toast != null: toast.visible = false
	var overlay := main.get_node_or_null("GameUI/UIRoot/Overlay")
	if overlay != null: overlay.visible = false
	main.get_tree().paused = false
	await process_frame
	await RenderingServer.frame_post_draw
	var image: Image = main.get_viewport().get_texture().get_image()
	if image.is_empty() or image.get_width() < 960 or image.get_height() < 540:
		push_error("Invalid live viewport capture: " + filename)
		return false
	var output := ProjectSettings.globalize_path(OUTPUT_DIR + "/" + filename)
	var error := image.save_png(output)
	if error != OK:
		push_error("Could not save live viewport capture %s (%s)" % [filename, error_string(error)])
		return false
	print("CAPTURE: %s %dx%d" % [output, image.get_width(), image.get_height()])
	return true

func _interact(main: Node, marker: String) -> bool:
	var node := main.get_node_or_null("World/" + marker) as Node2D
	if node == null:
		push_error("Missing runtime marker " + marker)
		return false
	main.get_node("World/Player").global_position = node.global_position
	for frame in range(2): await process_frame
	var prompt = main.get_node_or_null("GameUI/UIRoot/Prompt/Label")
	print("QA interact %s floor=%d prompt=%s dist=%.1f" % [marker, main.CurrentFloor, prompt.text if prompt != null else "missing", main.get_node("World/Player").global_position.distance_to(node.global_position)])
	main.InteractNearest()
	await process_frame
	return true

func _reach_floor(main: Node, floor: int) -> bool:
	if floor == 1:
		return await _interact(main, "Marker_stair_0")
	if floor == 2:
		for i in range(3):
			if not await _interact(main, "Marker_objective_1_0_%d" % i): return false
		return await _interact(main, "Marker_stair_1")
	if floor == 3:
		for child in main.get_node("World").get_children():
			if str(child.name).begins_with("enemy-2-"):
				var hp = child.get_node("Health")
				hp.Restore(0.0, hp.MaxHealth)
				hp.emit_signal("Died", null)
				await process_frame
		return await _interact(main, "Marker_stair_2")
	if floor == 4:
		for i in range(3):
			if not await _interact(main, "Marker_objective_3_0_%d" % i): return false
		return await _interact(main, "Marker_stair_3")
	if floor == 5:
		for i in range(3):
			if not await _interact(main, "Marker_objective_4_0_%d" % i): return false
		if not await _interact(main, "Marker_waystone_awakening"): return false
		return await _interact(main, "Marker_stair_4")
	return false

func _find_button(node: Node, wanted: String) -> Button:
	if node is Button and (node as Button).text == wanted: return node as Button
	for child in node.get_children():
		var found := _find_button(child, wanted)
		if found != null: return found
	return null

func _press(main: Node, wanted: String) -> bool:
	var button := _find_button(main, wanted)
	if button == null:
		push_error("Missing UI button: " + wanted)
		return false
	button.emit_signal("pressed")
	return true

func _run() -> void:
	var output_path := ProjectSettings.globalize_path(OUTPUT_DIR)
	DirAccess.make_dir_recursive_absolute(output_path)
	DirAccess.make_dir_recursive_absolute(SAVE_PATH.get_base_dir())
	for suffix in ["", ".tmp", ".bak", ".bak.tmp", ".restore.tmp"]:
		if FileAccess.file_exists(SAVE_PATH + suffix): DirAccess.remove_absolute(SAVE_PATH + suffix)
	var scene := load("res://Scenes/Main.tscn") as PackedScene
	var main := scene.instantiate()
	_configure(main)
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Screenshot QA")
	await process_frame
	if not await _capture(main, "floor-00-entrance.png"):
		_fail("Floor 0 capture failed")
		return
	# Floor 1 combat and action frame: real input and physics against a spawned v3 enemy.
	if not await _reach_floor(main, 1): _fail("Could not enter Floor 1"); return
	if main.CurrentFloor != 1:
		_fail("Entrance interaction did not enter Floor 1 (current=%d)" % main.CurrentFloor)
		return
	var player: Node2D = main.get_node("World/Player")
	var live_enemy: Node2D = null
	for child in main.get_node("World").get_children():
		if str(child.name).begins_with("enemy-1-"): live_enemy = child; break
	if live_enemy == null: _fail("Floor 1 combat target is missing"); return
	player.global_position = live_enemy.global_position + Vector2(18, 18)
	for frame in range(3): await process_frame
	if not await _capture(main, "floor-01-live-scene.png"): _fail("Floor 1 capture failed"); return
	Input.action_press("attack")
	for frame in range(4): await physics_frame
	Input.action_release("attack")
	for frame in range(3): await process_frame
	if not await _capture(main, "floor-01-live-melee.png"): _fail("Combat capture failed"); return

	# Base and raid presentation; the raid uses the explicit QA trigger while attackers
	# and damageable structures remain normal runtime scene objects.
	main.get_node("World/Player").global_position = main.get_node("World/Marker_stair_1").global_position + Vector2(-35, 0)
	main.OpenBaseManagement()
	await process_frame
	if not _press(main, "LIGHT THE HEARTH · 2 TIMBER"): _fail("Base creation action missing"); return
	await process_frame
	for action in ["BED · 2 TIMBER", "DOOR · 1 TIMBER", "WALL · 1 TIMBER", "WALL · 1 TIMBER", "WALL · 1 TIMBER", "WALL · 1 TIMBER"]:
		if not _press(main, action): _fail("Base build action missing: " + action); return
		await process_frame
	main.get_node("GameUI/UIRoot/Overlay").visible = false
	main.get_tree().paused = false
	main.TriggerRaidForTesting()
	for frame in range(24): await physics_frame
	if not await _capture(main, "floor-01-base-raid.png"): _fail("Base/raid capture failed"); return

	# Restore a recovered fallen character fixture, open the real rite UI, and capture it.
	var fixture: Dictionary = main.CaptureSnapshot()
	fixture["cleric_recruited"] = true
	fixture["resurrection_rite_known"] = true
	fixture["characters"][0]["inventory"].append("Consecrated Ash")
	fixture["characters"][0]["inventory"].append("Consecrated Ash")
	fixture["characters"].append({"id":"fallen-qa","name":"Fallen QA","alive":false,"floor":2,"position":Vector2(120,120),"hp":0.0,"max_hp":80.0,"strength":9,"vitality":9,"damage":18.0,"level":2,"xp":0,"xp_next":60,"talent":"Iron Will","inventory":[]})
	fixture["graves"].append({"id":"grave-fallen-qa","character_id":"fallen-qa","name":"Fallen QA","floor":1,"position":Vector2(160,150),"cause":"raider","recovered":true,"consumed":false,"loot_transferred":true,"loot":[]})
	fixture["bases"][0]["buildings"].append("Resurrection Altar")
	fixture["bases"][0]["residents"].append("Sister Mara")
	main.RestoreSnapshot(fixture)
	await process_frame
	main.OpenBaseManagement()
	await process_frame
	if not _press(main, "RESURRECTION RITE"): _fail("Rite menu action missing"); return
	await process_frame
	if not await _capture(main, "floor-01-resurrection-rite.png"): _fail("Resurrection capture failed"); return

	# Continue the normal floor sequence after saving the side-system captures.
	if not await _reach_floor(main, 2): _fail("Could not reach Floor 2"); return
	var world: Node2D = main.get_node("World")
	player = world.get_node("Player")
	var floor_enemy: Node2D = null
	for child in world.get_children():
		if str(child.name).begins_with("enemy-2-"): floor_enemy = child; break
	if floor_enemy != null: player.global_position = floor_enemy.global_position + Vector2(24, 12)
	if not await _capture(main, "floor-02-live-scene.png"): _fail("Floor 2 capture failed"); return
	if not await _reach_floor(main, 3): _fail("Could not reach Floor 3"); return
	player = main.get_node("World/Player")
	player.global_position = main.get_node("World/Marker_objective_3_0_0").global_position
	if not await _capture(main, "floor-03-live-scene.png"): _fail("Floor 3 capture failed"); return
	if not await _reach_floor(main, 4): _fail("Could not reach Floor 4"); return
	player = main.get_node("World/Player")
	player.global_position = main.get_node("World/Marker_objective_4_0_0").global_position
	if not await _capture(main, "floor-04-live-scene.png"): _fail("Floor 4 capture failed"); return
	if not await _reach_floor(main, 5): _fail("Could not reach Floor 5"); return
	world = main.get_node("World")
	player = world.get_node("Player")
	player.global_position = world.get_node("Abyssal Guardian").global_position + Vector2(-58, 0)
	for frame in range(3): await process_frame
	if not await _capture(main, "floor-05-guardian-scene.png"): _fail("Guardian capture failed"); return
	print("PASS: saved real runtime viewport captures for Floors 0–5, live melee, base/raid and resurrection UI in %s" % output_path)
	quit(0)
