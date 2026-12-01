extends SceneTree

const SAVE_PATH := "/tmp/abyssal-legacy-runtime-hydration-smoke/world.json"

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var scene := load("res://Scenes/Main.tscn") as PackedScene
	var first := scene.instantiate()
	_configure_test_bridge(first)
	root.add_child(first)
	await process_frame
	first.StartNewWorld("Persistent Wanderer")
	await process_frame
	var exit_marker: Node2D = first.get_node("World/Marker_stair_0")
	first.get_node("World/Player").global_position = exit_marker.global_position
	await process_frame
	first.InteractNearest()
	await process_frame
	var world: Dictionary = first.CaptureSnapshot()
	var character: Dictionary = world.characters[0]
	character.inventory.append("Keepsake of the First Descent")
	world.characters[0] = character
	world.potion_count = 2
	world.persistent_markers = [{"id":"camp-restored","floor":1,"kind":"camp","name":"Recovered Camp","detail":"A persisted safe place.","position":Vector2(280,260),"icon":"res://Assets/Art/Icons/relic.png","used":false}]
	var second := scene.instantiate()
	_configure_test_bridge(second)
	root.add_child(second)
	await process_frame
	second.RestoreSnapshot(world)
	await process_frame
	var restored: Dictionary = second.CaptureSnapshot()
	if not second.HasStarted or second.CurrentFloor != 1:
		push_error("Runtime restore did not resume the current floor")
		quit(1)
		return
	if restored.active_character_id != world.active_character_id or restored.world_seed != world.world_seed:
		push_error("Runtime restore changed world or active character identity")
		quit(1)
		return
	if restored.potion_count != 2 or not restored.characters[0].inventory.has("Keepsake of the First Descent"):
		push_error("Runtime restore lost character inventory or potion state")
		quit(1)
		return
	var retained := false
	for marker in restored.persistent_markers:
		if marker.id == "camp-restored" and marker.kind == "camp" and marker.name == "Recovered Camp" and not marker.used:
			retained = true
			break
	if not retained:
		push_error("Runtime restore lost persistent marker state")
		quit(1)
		return
	if restored.floors["1"].objective != world.floors["1"].objective:
		push_error("Runtime restore lost floor progress")
		quit(1)
		return
	print("PASS: runtime hydration preserves active life, floor progress, inventory, world flags and custom markers")
	quit(0)

func _configure_test_bridge(main: Node) -> void:
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	DirAccess.make_dir_recursive_absolute(SAVE_PATH.get_base_dir())
	for suffix in ["", ".tmp", ".bak", ".bak.tmp", ".restore.tmp"]:
		var path: String = SAVE_PATH + str(suffix)
		if FileAccess.file_exists(path): DirAccess.remove_absolute(path)
	bridge.SetSavePathOverride(SAVE_PATH)
