extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _run() -> void:
	if OS.get_environment("XDG_DATA_HOME").is_empty() or FileAccess.file_exists("user://settings.cfg"):
		_fail("Run the legacy style smoke test with a fresh, isolated XDG_DATA_HOME.")
		return
	var settings := ConfigFile.new()
	settings.set_value("game", "hero_style", "custom_base")
	if settings.save("user://settings.cfg") != OK:
		_fail("Could not write the isolated legacy hero-style preference.")
		return

	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(ProjectSettings.globalize_path("user://legacy-style-smoke/world.json"))
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Legacy Hero Style")
	await process_frame

	var selector := main.find_child("HeroAppearanceStyle", true, false) as OptionButton
	if selector == null or selector.item_count != 3 \
			or selector.get_item_metadata(selector.selected) != "original":
		_fail("Legacy custom_base settings did not load as Original with only the supported appearance choices.")
		return
	var migrated := ConfigFile.new()
	migrated.load("user://settings.cfg")
	if migrated.get_value("game", "hero_style", "") != "original":
		_fail("Legacy custom_base preference was not migrated to Original.")
		return
	var sprite := main.get_node("World/Player/RpgMakerSprite") as AnimatedSprite2D
	var frame := sprite.sprite_frames.get_frame_texture("idle_down", 0) as AtlasTexture
	if frame == null or not frame.atlas.resource_path.ends_with("/lpc_idle.png"):
		_fail("Legacy custom_base settings did not render the Original LPC adventurer.")
		return

	print("PASS: Legacy custom_base preference loads and displays Original with three appearance choices.")
	quit(0)
