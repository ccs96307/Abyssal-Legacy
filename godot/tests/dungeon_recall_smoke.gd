extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 91237
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-recall-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Recall QA")
	await process_frame
	if not await _interact(main, "Marker_stair_0"): return
	var before: Dictionary = main.CaptureSnapshot().floors["1"]
	if not await _interact(main, "Marker_recall_1"): return
	if main.CurrentFloor != 0:
		_fail("Recall marker did not return the player to camp")
		return
	if not await _interact(main, "Marker_stair_0"): return
	var after: Dictionary = main.CaptureSnapshot().floors["1"]
	if after.generation != before.generation + 1 or main.CurrentFloor != 1:
		_fail("Returning to camp did not reroll the unfinished floor")
		return
	print("PASS: entrance recall returns from Floor 1 and advances its unfinished generation")
	quit(0)

func _interact(main: Node, marker_name: String) -> bool:
	var marker := main.get_node_or_null("World/" + marker_name) as Node2D
	if marker == null:
		_fail("Missing marker: " + marker_name)
		return false
	main.get_node("World/Player").global_position = marker.global_position
	await physics_frame
	main.InteractNearest()
	await process_frame
	return true

func _fail(message: String) -> void:
	push_error(message)
	quit(1)
