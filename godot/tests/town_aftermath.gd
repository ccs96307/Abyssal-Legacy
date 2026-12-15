extends SceneTree

func _initialize():
	call_deferred("run")

func tick(n = 5):
	for i in n:
		await process_frame

func press(key, frames = 3):
	var k = InputEventKey.new()
	k.keycode = key
	k.physical_keycode = key
	k.pressed = true
	root.push_input(k, true)
	await tick(frames)
	k.pressed = false
	root.push_input(k, true)
	await tick()

func fail(message):
	push_error(message)
	quit(1)

func run():
	var lab = load("res://Scenes/ProceduralTownLaboratory.tscn").instantiate()
	root.add_child(lab)
	await tick()
	var states = lab.find_child("TownCondition", true, false)
	var directions = lab.find_child("AttackSide", true, false)
	var images = []
	for stage in [0, 3, 4, 0]:
		states.select(stage)
		states.item_selected.emit(stage)
		await tick()
		lab.find_child("ExportTownPlan", true, false).pressed.emit()
		images.push_back(FileAccess.get_sha256(lab.ExportLastPath))
		lab.find_child("WalkPixelTown", true, false).pressed.emit()
		await tick()
		var walk = lab.get_node("ProceduralTownArtWalk")
		var world = walk.get_node("TownWalkWorld")
		var hero = world.get_node("TownAdventurer")
		var state_name = {0:"Sound",3:"Ruined",4:"Rebuilding"}[stage]
		var site = null
		for building in world.get_children():
			if building.get_meta("condition", "") == state_name:
				if site == null or building.get_meta("portal_height") > site.get_meta("portal_height"):
					site = building
		if site == null: return fail("No lot for " + state_name)
		var threshold = site.get_meta("portal_position")
		hero.position = threshold + Vector2.DOWN * 88
		await tick(60)
		var capture = OS.get_environment("ABYSSAL_RUIN_CAPTURE")
		if capture and DisplayServer.get_name() != "headless":
			await press(KEY_Z)
			await RenderingServer.frame_post_draw
			root.get_texture().get_image().save_png(capture.path_join(state_name + ".png"))
		hero.position = threshold + Vector2.DOWN * 18
		await press(KEY_W, 10)
		if hero.position.y >= threshold.y+18 or hero.position.y < threshold.y:
			return fail("Threshold collision or movement failed")
		await press(KEY_E)
		if world.has_node("TownInterior") != (stage == 0):
			return fail("Incorrect door state for " + state_name)
		if stage == 0: await press(KEY_E)
		await press(KEY_ESCAPE)
	if images[0] == "" or images[0] != images[3] or images[0] == images[1] or images[1] == images[2]:
		return fail("Switching states failed to restore the original artwork")
	states.select(2)
	states.item_selected.emit(2)
	lab.find_child("ExportTownPlan", true, false).pressed.emit()
	var west = FileAccess.get_sha256(lab.ExportLastPath)
	directions.select(1)
	directions.item_selected.emit(1)
	lab.find_child("ExportTownPlan", true, false).pressed.emit()
	if west == FileAccess.get_sha256(lab.ExportLastPath): return fail("Attack direction ignored")
	print("PASS town conditions, doors, collision, direction and visual round trip")
	quit()
