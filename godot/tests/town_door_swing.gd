extends "res://tests/town_bridge_walk.gd"

func run():
	var target = "town-willowstead"
	var main = load("res://Scenes/Main.tscn").instantiate()
	main.WorldSeed = 330059
	var persistence = main.get_node("PersistenceBridge")
	persistence.RestoreOnReady = false
	persistence.SaveOnExit = false
	persistence.SetSavePathOverride(ProjectSettings.globalize_path("user://market-walk-%d.json" % OS.get_process_id()))
	root.add_child(main)
	await tick(6)
	main.StartNewWorld("Plaza route")
	await tick(8)
	var world: Node = main.get_node("World")
	var player: CharacterBody2D = world.get_node("Player")
	if not main.VisitCampaignTown(target): return fail("Cannot visit campaign town " + target)
	await tick(16)
	var town = world.get_node("WorldTown_" + target)
	var visited = {}
	for entry in world.get_children():
		if not entry.has_meta("building_id") or entry.get_meta("town_id") != target or entry.get_meta("unsafe"):
			continue
		var home = town.find_child("SurfaceHome_" + entry.get_meta("building_id"), true, false)
		var panel: Sprite2D = home.get_node("HomeFacade")
		var frame: Vector4 = panel.material.get_shader_parameter("door_frame")
		var kind = "double" if panel.material.get_shader_parameter("paired") else "hall" if frame.z == 52 else "single"
		if visited.has(kind): continue
		visited[kind] = true
		var centre = panel.to_global(panel.offset + Vector2(frame.x + frame.z/2, frame.y + frame.w))
		var side = -1 if centre.x > entry.position.x + 1 else 1
		player.position = entry.position + Vector2(50 * side, 15)
		await tick(18)
		player.get_node("Camera2D").zoom = Vector2.ONE * 1.9
		await tick(6)
		var texture = panel.texture
		var blocker = home.get_node("HomeGateBlocker/GateBlocker")
		if blocker.disabled: return fail("New door open")
		await capture(kind+"00")
		var event := InputEventKey.new()
		event.keycode = KEY_SPACE
		event.physical_keycode = KEY_SPACE
		event.pressed = true
		Input.parse_input_event(event)
		var last := 0.0
		var moving := 0
		for n in range(1,20):
			await tick(1)
			if n == 2:
				var release := InputEventKey.new()
				release.keycode = KEY_SPACE
				release.physical_keycode = KEY_SPACE
				Input.parse_input_event(release)
			var value = panel.material.get_shader_parameter("swing")
			if value != null:
				if value < last: return fail("Door reversed")
				if value > last and value < 1: moving += 1
				last = value
			await capture("%s%02d" % [kind, n])
		if not blocker.disabled or last != 1 or moving < 4 or panel.texture != texture:
			return fail("Open: "+str(blocker.disabled)+" phase: "+str(last)+" frames: "+str(moving)+" Incomplete swing or replacement texture at "+str(entry.position))
		var floor_tex: Texture2D = panel.material.get_shader_parameter("entry_floor")
		var expected = "clean_floor_oak.png" if kind == "single" else "clean_floor_flagstone.png"
		if not floor_tex or not floor_tex.resource_path.ends_with(expected):
			return fail("Threshold material mismatch at "+str(entry.position))
		print("DOOR ",kind," moving frames ",moving," ",entry.position)
		if visited.size() == 3: break
	if visited.size() != 3: return fail("Missing door type")
	main.queue_free()
	await tick(32)
	print("PASS three door animations")
	quit()
