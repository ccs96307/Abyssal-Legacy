extends SceneTree

## Run with --headless --fixed-fps 60 and isolated XDG_DATA_HOME; settings writes user://settings.cfg.
## Headless route and stream checks. Audio is intentionally not played by the dummy driver.
const CUES := ["Title", "Camp", "Wilderness", "Town", "Coast", "Night", "Workshop",
	"Catacombs", "Stronghold", "Caves", "Necropolis", "Threshold", "Guardian"]
const DUNGEON := ["Catacombs", "Stronghold", "Caves", "Necropolis", "Threshold", "Guardian"]

func _initialize() -> void:
	call_deferred("_run")

func _check(ok: bool, message: String) -> bool:
	if not ok:
		push_error(message)
		quit(1)
	return ok

func _frames(count: int = 5) -> void:
	for i in count:
		await process_frame

func _cue(score: Node, expected: String) -> bool:
	return _check(score.RequestedCue == expected,
		"Expected %s, got %s" % [expected, score.RequestedCue])

func _stream_present(score: Node, cue: String) -> bool:
	for voice in score.get_children():
		if voice is AudioStreamPlayer and voice.stream != null:
			if voice.stream.resource_path.ends_with("/%s.ogg" % cue):
				return _check(voice.stream.loop, cue + " does not loop")
	return _check(false, "No loaded voice for " + cue)

func _settings_button(main: Node, button_name: String) -> bool:
	var ui := main.get_node("GameUI/UIRoot")
	(ui.get_node("SettingsGear") as Button).pressed.emit()
	await _frames(3)
	var button := ui.find_child(button_name, true, false) as Button
	if not _check(button != null and button.is_visible_in_tree(), "Missing settings button " + button_name): return false
	button.pressed.emit()
	await _frames(5)
	return true

func _run() -> void:
	for cue in CUES:
		var folder := "Dungeon" if cue in DUNGEON else "Surface"
		var path := "res://Assets/Audio/Music/%s/%s.ogg" % [folder, cue]
		if not _check(ResourceLoader.exists(path), "Missing " + path): return
		var stream := load(path) as AudioStreamOggVorbis
		if not _check(stream != null and stream.get_length() > 5.0, "Invalid or too short: " + path): return

	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-music-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await _frames()
	var score := main.get_node("AdventureMusic")
	if not _cue(score, "Title") or not _stream_present(score, "Title"): return
	if not await _settings_button(main, "EnterWorkshop"): return
	await _frames(120)
	var workshop := main.get_node_or_null("WorkshopSession")
	if not _check(workshop != null, "Workshop did not open"): return
	if not _cue(score, "Workshop") or not _stream_present(score, "Workshop"): return
	if not await _settings_button(workshop, "LeaveWorkshop"): return
	if not _cue(score, "Title"): return
	var ui := main.get_node("GameUI/UIRoot")
	(ui.get_node("SettingsGear") as Button).pressed.emit()
	await _frames(3)
	var slider := ui.find_child("MusicVolume", true, false) as HSlider
	if not _check(slider != null and slider.is_visible_in_tree(), "Music slider missing"): return
	slider.value = 42
	await _frames(2)
	if not _check(is_equal_approx(score.MusicVolume, 0.42), "Music slider did not update score"): return
	var config := ConfigFile.new()
	if not _check(config.load("user://settings.cfg") == OK and is_equal_approx(float(config.get_value("audio", "music_volume", -1)), 0.42), "Music slider was not persisted"): return
	(ui.find_child("CloseSettings", true, false) as Button).pressed.emit()
	await _frames(3)
	main.StartNewWorld("Music QA")
	await _frames(120)
	if not _cue(score, "Camp") or not _stream_present(score, "Camp"): return
	var snapshot: Dictionary = main.CaptureSnapshot()
	var surface: Dictionary = JSON.parse_string(snapshot["overworld_state"])
	if not _check(not surface.towns.is_empty(), "No campaign towns"): return
	if not _check(main.VisitCampaignTown(str(surface.towns[0].id)), "Town visit failed"): return
	await _frames(120)
	if not _cue(score, "Town") or not _stream_present(score, "Town"): return
	main.RestoreSnapshot(snapshot)
	await _frames(120)
	if not _cue(score, "Camp"): return
	var night: Dictionary = snapshot.duplicate(true)
	night["overworld_seconds"] = 40.0
	main.RestoreSnapshot(night)
	await _frames(120)
	if not _cue(score, "Night") or not _stream_present(score, "Night"): return
	main.RestoreSnapshot(snapshot)
	await _frames()
	if not _cue(score, "Camp"): return

	# Restore a fixture at each floor to exercise the same BuildFloor path as normal travel.
	for floor in range(1, 6):
		var fixture: Dictionary = snapshot.duplicate(true)
		fixture["floor"] = floor
		main.RestoreSnapshot(fixture)
		await _frames(120)
		var expected: String = ["Catacombs", "Stronghold", "Caves", "Necropolis", "Threshold"][floor - 1]
		if not _check(main.CurrentFloor == floor, "Floor restore failed") or not _cue(score, expected): return
		if not _stream_present(score, expected): return
	var guardian := main.get_node_or_null("World/Abyssal Guardian") as Node2D
	if not _check(guardian != null, "Floor 5 guardian missing"): return
	var player := main.get_node("World/Player") as Node2D
	player.global_position = guardian.global_position + Vector2(80, 0)
	await _frames(30)
	if not _cue(score, "Guardian"): return
	await _frames(120)
	if not _stream_present(score, "Guardian"): return
	var health = guardian.get_node("Health")
	health.Restore(0.0, health.MaxHealth)
	health.emit_signal("Died", null)
	await _frames(120)
	if not _cue(score, "Threshold"): return

	# Repeated requests for the same cue must retain the same stream and two-deck pool.
	var voices := score.get_children()
	if not _check(voices.size() == 2, "Expected exactly two music decks"): return
	var before: Array = [voices[0].stream, voices[1].stream]
	await _frames(12)
	if not _check(before == [voices[0].stream, voices[1].stream], "Repeated cue restarted or replaced a stream"): return
	score.SetVolume(0.25)
	if not _check(is_equal_approx(score.MusicVolume, 0.25), "Music volume did not apply"): return
	score.SetVolume(0.0)
	if not _check(is_zero_approx(score.MusicVolume), "Music mute did not apply"): return
	main.queue_free()
	await _frames(2)
	print("PASS: music assets, title/workshop/camp/town/night/floor routes, looping, stable decks and persisted volume")
	quit(0)
