extends SceneTree

# Run with --fixed-fps 60 and user arguments --seed=1008 --dock.
func _initialize():
	run.call_deferred()

func press(axis: Vector2, frames: int):
	var key = KEY_D if axis.x > 0 else KEY_A if axis.x < 0 else KEY_W if axis.y < 0 else KEY_S
	for held in [true, false]:
		var event := InputEventKey.new()
		event.keycode = key
		event.pressed = held
		root.push_input(event, true)
		for i in (frames if held else 2):
			await process_frame

func fail(message: String):
	push_error(message)
	quit(1)

func run():
	var lab = load("res://Scripts/ProceduralTownLaboratory.cs").new()
	root.add_child(lab)
	await process_frame
	var walk = lab.get_node("ProceduralTownArtWalk")
	if not walk.has_meta("dock_end"):
		fail("Missing pier")
		return
	var hero = walk.get_node("TownWalkWorld/TownAdventurer")
	var end: Vector2 = walk.get_meta("dock_end")
	var start: Vector2 = walk.get_meta("dock_start")
	var scale := Vector2(1, 22.0/32)
	var axis := (end - start).normalized()
	await press(axis, 160)
	var stop: Vector2 = hero.position / scale
	if not (stop.distance_to(end) >= 11 and stop.distance_to(end) < 15):
		fail("Could not reach the pier tip safely")
		return
	for flank in [axis.orthogonal(), -axis.orthogonal()]:
		hero.position = stop * scale
		await press(flank, 35)
		var gap: float = (hero.position / scale - stop).dot(flank)
		if gap < 5 or gap >= walk.get_meta("dock_width") / 2.0:
			fail("Incorrect lateral water collision")
			return
	hero.position = stop * scale
	await press(-axis, 20)
	var dest = OS.get_environment("PIER_CAPTURE")
	if not dest.is_empty() and DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(dest)
	await press(-axis, 145)
	if (hero.position / scale - start).dot(axis) >= 0:
		fail("Could not return to shore")
		return
	print("PASS pier boarding, tip, both water edges and return ", axis)
	quit(0)
