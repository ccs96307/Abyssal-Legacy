extends SceneTree

## Enters through the campaign stair, then checks camera centering while walking left.
## Run this against the regular game scene so floor transitions and input use production paths.

func _initialize() -> void:
	call_deferred("_run")

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _screen_position(player: Node2D) -> Vector2:
	return player.get_global_transform_with_canvas().origin

func _run() -> void:
	if FileAccess.file_exists("user://settings.cfg"):
		_fail("Run dungeon_camera_follow_smoke with a fresh temporary XDG_DATA_HOME")
		return
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-dungeon-camera-follow-%d/world.json" % Time.get_ticks_usec())
	root.add_child(main)
	for _frame in 5: await process_frame
	main.StartNewWorld("Dungeon Camera Follow")
	for _frame in 5: await process_frame
	var settings := main.find_child("SettingsGear", true, false) as Button
	if settings == null:
		_fail("The surface camera settings button is missing")
		return
	settings.pressed.emit()
	await process_frame
	var zoom_slider := main.find_child("CameraZoom", true, false) as HSlider
	if zoom_slider == null:
		_fail("The camera zoom slider is missing")
		return
	zoom_slider.value = 50
	await process_frame
	var close_settings := main.find_child("CloseSettings", true, false) as Button
	if close_settings == null:
		_fail("The settings close button is missing")
		return
	close_settings.pressed.emit()
	for _frame in 2: await process_frame

	var surface: Node = main.get_node("World")
	var surface_player := surface.get_node("Player") as Node2D
	var stair := surface.get_node("Marker_stair_0") as Node2D
	surface_player.global_position = stair.global_position
	await physics_frame
	main.InteractNearest()
	for _frame in 5: await process_frame
	if main.CurrentFloor != 1:
		_fail("The campaign stair did not enter Floor 1")
		return

	var world: Node = main.get_node("World")
	var player := world.get_node("Player") as CharacterBody2D
	var camera := player.get_node("Camera2D") as Camera2D
	await process_frame
	if not camera.zoom.is_equal_approx(Vector2(0.5, 0.5)):
		_fail("The UI-selected 50% zoom did not carry into Floor 1")
		return
	var screen_center := root.get_visible_rect().get_center()
	var arrival_offset := _screen_position(player).distance_to(screen_center)
	if arrival_offset > 1.5:
		_fail("The zoomed Floor 1 arrival left the hero %.1fpx from screen center" % arrival_offset)
		return

	var position_before := player.global_position
	var screen_before := _screen_position(player)
	var camera_center_before := camera.get_screen_center_position()
	Input.action_press("move_left")
	for _frame in 14: await physics_frame
	Input.action_release("move_left")
	player.velocity = Vector2.ZERO
	await physics_frame
	for _frame in 2: await process_frame
	var traveled := position_before.x - player.global_position.x
	var screen_after := _screen_position(player)
	var camera_screen_delta := screen_before.distance_to(screen_after)
	if traveled < 30.0:
		_fail("The hero could not walk left from the Floor 1 entrance (%.1fpx)" % traveled)
		return
	if camera_screen_delta > 1.5:
		_fail("Walking left moved the hero across screen by %.1fpx instead of keeping it centered" % camera_screen_delta)
		return
	if screen_after.distance_to(screen_center) > 1.5:
		_fail("The camera stopped centering the hero after the leftward walk")
		return
	var camera_world_delta := camera.get_screen_center_position().x - camera_center_before.x
	if absf(camera_world_delta + traveled) > 3.0:
		_fail("Camera center shifted %.1fpx for a %.1fpx leftward walk" % [camera_world_delta, traveled])
		return

	main.queue_free()
	for _frame in 3: await process_frame
	print("PASS: UI-selected 50%% zoom centered Floor 1 arrival; walking left %.1fpx kept hero centered and moved camera %.1fpx" % [traveled, camera_world_delta])
	quit(0)
