extends SceneTree

const SAVE_PATH := "/tmp/abyssal-art-integration-capture/world.json"

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	root.get_viewport().size = Vector2i(1280, 720)
	var scene := load("res://Scenes/Main.tscn") as PackedScene
	if scene == null:
		push_error("Main scene unavailable for art capture")
		quit(1)
		return
	var main := scene.instantiate()
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	DirAccess.make_dir_recursive_absolute(SAVE_PATH.get_base_dir())
	for suffix in ["", ".tmp", ".bak", ".bak.tmp", ".restore.tmp"]:
		var path: String = SAVE_PATH + str(suffix)
		if FileAccess.file_exists(path): DirAccess.remove_absolute(path)
	bridge.SetSavePathOverride(SAVE_PATH)
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Art Review")
	for _i in range(4): await process_frame
	for floor in range(6):
		var file := "res://Assets/Art/Environment/%02d_%s.png" % [floor, ["entrance", "dungeon", "goblin_hold", "gloom_cavern", "necropolis", "abyss"][floor]]
		var art := load(file) as Texture2D
		if art == null or art.get_width() != 960 or art.get_height() != 540:
			push_error("Missing or incorrectly sized runtime backplate: " + file)
			quit(1)
			return
	await process_frame
	await process_frame
	var viewport_texture := root.get_viewport().get_texture()
	if viewport_texture == null:
		push_error("Rendering viewport did not produce a screenshot")
		quit(1)
		return
	var image := viewport_texture.get_image()
	var output := ProjectSettings.globalize_path("res://../docs/art/runtime_floor00_art_integration.png")
	var err := image.save_png(output)
	if err != OK:
		push_error("Failed to save runtime art capture: %s" % error_string(err))
		quit(1)
		return
	print("PASS: all six 960x540 environment backplates load; captured in-game Floor 0 view at %dx%d -> %s" % [image.get_width(), image.get_height(), output])
	quit(0)
