extends "res://tests/town_bridge_walk.gd"

func run():
	var seed := int(OS.get_environment("TOWN_SEED"))
	var target := OS.get_environment("MARKET_TOWN")
	if target.is_empty():
		seed = 446593
		target = "frontier-36"
	var main = load("res://Scenes/Main.tscn").instantiate()
	main.WorldSeed = seed
	var persistence = main.get_node("PersistenceBridge")
	persistence.RestoreOnReady = false
	persistence.SaveOnExit = false
	persistence.SetSavePathOverride("/tmp/town-entry-%d/campaign.json" % OS.get_process_id())
	root.add_child(main)
	await tick(6)
	var t := Time.get_ticks_usec()
	main.StartNewWorld("Night entry perf")
	await tick(8)
	print("WORLD seed=",seed," ms=",(Time.get_ticks_usec()-t)/1000.0)
	if target == "polar":
		var towns = JSON.parse_string(main.CaptureSnapshot().overworld_state).towns
		towns.sort_custom(func(a,b): return a.y < b.y)
		target = towns[0].id
		print("POLAR ",target," ",towns[0].x," ",towns[0].y)
	var world = main.get_node("World")
	var player = world.get_node("Player")
	t = Time.get_ticks_usec()
	if not main.VisitCampaignTown(target): return fail("Cannot visit "+target)
	await tick(16)
	print("TOWN seed=",seed," id=",target," ms=",(Time.get_ticks_usec()-t)/1000.0)
	var camera: Camera2D = player.get_node("Camera2D")
	var scene_scale := float(camera.get_meta("scene_scale",1.0))
	if OS.has_environment("TOWN_CAPTURE"):
		camera.zoom=Vector2.ONE*scene_scale*.56
		await tick(12)
		await capture("plaza")
	var door: Node2D
	for child in world.get_children():
		if child.has_meta("town_id") and child.get_meta("town_id") == target and child.has_meta("building_id") and not child.get_meta("unsafe"):
			door = child
			break
	if door == null: return fail("No safe door")
	var town = world.get_node("WorldTown_"+target)
	var home = town.find_child("SurfaceHome_"+str(door.get_meta("building_id")),true,false)
	if home == null: return fail("Missing door interior for "+str(door.get_meta("building_id")))
	var panel = home.get_node("HomeFacade") as Sprite2D
	var gate = home.get_node("HomeGateBlocker/GateBlocker")
	if gate.disabled: return fail("Door started open")
	var front: Vector2 = door.position + Vector2.DOWN*29
	var approach: Array[Vector2] = []
	var outside: Vector2i
	if OS.has_environment("FOREST_WALK"):
		if seed != 71611 or target != "frontier-36": return fail("Forest walk needs 71611 frontier-36")
		# A fixed path across two sector boundaries, around the hall and
		# into the plaza. Only the starting point is set directly.
		for distance in [1144,968,792,616,440,264,88,0]:
			approach.append(front+Vector2(110,-distance))
		approach.append(front)
		player.position=approach[0]
		await tick(30)
		outside=world.get_meta("surface_cell")
		camera.zoom=Vector2.ONE*scene_scale*.78
		await tick(8)
		await capture("woods")
		await tick(30)
		await capture("boughs")
		for i in range(1,approach.size()):
			if not await steer(player,approach[i]):return fail("Blocked approach "+str(i))
			await capture("street"+str(i))
		if outside.y+2 != world.get_meta("surface_cell").y: return fail("Missing crossings")
	else:
		player.position = front
	await tick(16)
	if OS.has_environment("TOWN_CAPTURE"):
		camera.zoom=Vector2.ONE*scene_scale*.56
		await tick(15)
		await capture("wide")
		await tick(24)
		await capture("wind")
		await key(KEY_M)
		await capture("map")
		if not approach.is_empty():
			var chart = main.find_child("PlayerWorldMap",true,false)
			var snow = chart.find_child("Icon_snowfield",true,false) as TextureRect
			if not snow or not snow.texture: return fail("Missing winter atlas symbol")
		await key(KEY_M)
		camera.zoom=Vector2.ONE*scene_scale*1.20
		await tick(15)
		await capture("front")
	await key(KEY_N)
	await key(KEY_N)
	await tick(185)
	if OS.has_environment("TOWN_CAPTURE"): await capture("night")
	var fill = world.get_node_or_null("CampFireLighting/TravelerFill") as PointLight2D
	if not fill or not fill.visible or fill.energy > .13 or fill.energy < .06:
		return fail("Unbalanced frontage light")
	var revision: int = persistence.GetCurrentRevision()
	var open_peak := 0
	var open_frames := []
	t = Time.get_ticks_usec()
	for frame in 25:
		if frame == 0 or frame == 4:
			var press := InputEventKey.new()
			press.keycode = KEY_SPACE
			press.physical_keycode = KEY_SPACE
			press.pressed = frame == 0
			Input.parse_input_event(press)
		await process_frame
		var now := Time.get_ticks_usec()
		open_frames.append(now - t)
		open_peak = maxi(open_peak, now - t)
		t = now
	print("OPEN PEAK ",open_peak / 1000.0, " ms FRAMES_US ", open_frames)
	if not gate.disabled or not panel.visible: return fail("Not at open door")
	if persistence.GetCurrentRevision() <= revision: return fail("Door save was not flushed")
	for lap in 2:
		var peak := 0
		var reveal := -1
		var measured := []
		Input.action_press("move_up")
		t = Time.get_ticks_usec()
		for frame in ceili(31*scene_scale):
			await process_frame
			var now := Time.get_ticks_usec()
			var elapsed := now - t
			t = now
			measured.append(elapsed)
			peak = maxi(peak, elapsed)
			if not panel.visible and reveal < 0: reveal = frame
		Input.action_release("move_up")
		if reveal < 0 or not home.get_node("TownInterior/RoomLamplight").is_visible_in_tree():
			return fail("Failed to enter lit room")
		print("LAP ",lap," SEED ",seed," ",door.get_meta("building_id")," REVEAL ",reveal,
			" PEAK ",peak / 1000.0," ms FRAMES_US ",measured)
		if fill.visible: return fail("Outdoor fill leaks into room")
		if OS.has_environment("TOWN_CAPTURE"): await capture("inside"+str(lap))
		var hero: Rect2 = player.get_global_transform_with_canvas() * Rect2(Vector2(-31,-82)/scene_scale,Vector2(62,86)/scene_scale)
		if not camera.get_viewport_rect().encloses(hero): return fail("Player cropped indoors at "+str(hero))
		if not await drive(player,door.position+Vector2.DOWN*29): return fail("Blocked exit")
		await tick(12)
		if not panel.visible: return fail("Missing facade after exit")
	if OS.has_environment("TOWN_CAPTURE"): await capture("exit")
	if not approach.is_empty():
		camera.zoom=Vector2.ONE*scene_scale*.78
		approach.reverse()
		for i in range(1,approach.size()):
			if not await steer(player,approach[i]):return fail("Blocked departure "+str(i))
			await capture("return"+str(i))
		await tick(30)
		if outside != world.get_meta("surface_cell"): return fail("Did not return")
		await capture("forestnight")
		if not fill.visible or fill.energy < .28 or fill.global_position.distance_to(player.global_position+Vector2.UP*28) > 1:
			return fail("Lost forest lighting after crossing")
		await key(KEY_N)
		await key(KEY_N)
		await tick(75)
		if fill.visible: return fail("Outdoor fill stayed on after sunrise")
	main.queue_free()
	await tick(60)
	print("PASS night entry")
	quit()
