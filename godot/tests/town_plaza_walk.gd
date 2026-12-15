extends SceneTree

func _initialize():
	run.call_deferred()

func key(code, frames):
	for held in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.physical_keycode = code
		event.pressed = held
		root.push_input(event, true)
		for i in (frames if held else 2):
			await process_frame

func run():
	var lab = load("res://Scripts/ProceduralTownLaboratory.cs").new()
	root.add_child(lab)
	await process_frame
	var walk = lab.get_node("ProceduralTownArtWalk")
	var world = walk.get_node("TownWalkWorld")
	var hero = world.get_node("TownAdventurer")
	var start: Vector2 = hero.position
	var capture := OS.get_environment("PLAZA_CAPTURE")
	if not capture.is_empty():
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(capture)
		await key(KEY_Z, 2)
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(capture.get_basename() + "-near.png")
		await key(KEY_Z, 2)
	await key(KEY_W, 90)
	var door: Vector2 = walk.get_meta("hall_door")
	if hero.position.distance_to(door * Vector2(1,22.0/32)) > 12:
		push_error("Blocked approach")
		quit(1)
		return
	await key(KEY_E, 4)
	if not world.has_node("TownInterior"):
		push_error("Unable to enter hall")
		quit(1)
		return
	await key(KEY_E, 4)
	await key(KEY_S, 65)
	if world.has_node("TownInterior") or hero.position.y < start.y-10:
		push_error("Unable to return to plaza")
		quit(1)
		return
	print("PASS hall approach, entry and return")
	quit()
