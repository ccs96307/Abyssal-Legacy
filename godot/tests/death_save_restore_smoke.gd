extends SceneTree

const SAVE_PATH := "/tmp/abyssal-legacy-death-restore-smoke/world.json"

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	for suffix in ["", ".tmp", ".bak", ".bak.tmp", ".restore.tmp"]:
		var path: String = SAVE_PATH + suffix
		if FileAccess.file_exists(path): DirAccess.remove_absolute(path)
	DirAccess.make_dir_recursive_absolute(SAVE_PATH.get_base_dir())

	var first := _make_main(false)
	root.add_child(first)
	await process_frame
	first.StartNewWorld("Mira")
	await process_frame
	var snapshot: Dictionary = first.CaptureSnapshot()
	var fallen_id: String = snapshot.active_character_id
	var fallen: Dictionary = snapshot.characters[0]
	fallen.inventory = ["Keepsake"]
	fallen.equipment = {"weapon": "Old Iron Sword"}
	first.RestoreSnapshot(snapshot)
	await process_frame
	first.find_child("Health", true, false).emit_signal("Died", null)
	await process_frame
	var bridge = first.get_node("PersistenceBridge")
	if not bridge.SaveSnapshot(first.CaptureSnapshot()):
		push_error("Death snapshot rejected: " + bridge.GetLastError())
		quit(1)
		return
	first.queue_free()
	await process_frame

	var second := _make_main(true)
	root.add_child(second)
	await process_frame
	var restored: Dictionary = second.CaptureSnapshot()
	if restored.characters.size() != 1 or restored.characters[0].alive or restored.active_character_id != fallen_id:
		push_error("Saved death did not reopen on the fallen character screen")
		quit(1)
		return
	if restored.graves.size() != 1 or restored.graves[0].loot != ["Keepsake", "Old Iron Sword"]:
		push_error("Grave loot lost inventory or equipped item")
		quit(1)
		return
	var overlay_stack: Node = second.get_node("GameUI/UIRoot/Overlay/OverlayCard").get_child(0)
	var begin_button: Node = overlay_stack.get_child(overlay_stack.get_child_count() - 1)
	begin_button.emit_signal("pressed")
	await process_frame
	var next_life: Dictionary = second.CaptureSnapshot()
	if next_life.characters.size() != 2 or not next_life.characters[1].alive or next_life.active_character_id == fallen_id:
		push_error("Beginning the next life did not create a new active character")
		quit(1)
		return
	print("PASS: death save reopens on death screen, retains grave inventory and equipment, and starts a new life")
	quit(0)

func _make_main(restore: bool) -> Node:
	var scene := load("res://Scenes/Main.tscn") as PackedScene
	var main := scene.instantiate()
	main.WorldSeed = 5904289
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = restore
	bridge.SetSavePathOverride(SAVE_PATH)
	return main

