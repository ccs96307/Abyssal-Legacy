extends SceneTree

func _initialize():
	call_deferred("run")

func tick(n):
	for i in n: await process_frame

func key(code, shift=false, ctrl=false):
	for down in [true,false]:
		var ev=InputEventKey.new()
		ev.keycode=code
		ev.physical_keycode=code
		ev.shift_pressed=shift
		ev.ctrl_pressed=ctrl
		ev.pressed=down
		Input.parse_input_event(ev)
		await tick(4)

func capture(label):
	var dir=OS.get_environment("TOWN_CAPTURE")
	if dir.is_empty(): return
	DirAccess.make_dir_recursive_absolute(dir)
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(dir.path_join(label+".png"))

func fail(msg):
	push_error(msg)
	quit(1)

func check_generated_human(main: Node, town_id: String, suffix: String) -> String:
	var world := main.get_node("World")
	var marker := world.get_node_or_null("Marker_" + (town_id + suffix).replace("-", "_"))
	if marker == null:
		fail("Generated town is missing persistent human marker " + town_id + suffix)
		return ""
	var body := marker.get_node_or_null("HumanVisual/Body") as Sprite2D
	if body == null or body.texture == null:
		fail("Generated town human has no rendered HumanNpcVisual body: " + town_id + suffix)
		return ""
	var path: String = body.texture.resource_path
	var is_job_sheet := path.contains("/job_") and path.ends_with("_lpc_idle.png")
	var is_fisher_sheet := path.ends_with("/fisher/idle.png")
	if not (is_job_sheet or is_fisher_sheet) or body.vframes != 4 or body.hframes not in [2, 3] \
		or body.texture_filter != CanvasItem.TEXTURE_FILTER_NEAREST:
		fail("Generated town human is not using its native four-way idle atlas: " + path)
		return ""
	var animator := world.get_node("Player/RpgMakerCharacterAnimator") as RpgMakerCharacterAnimator
	if not body.scale.is_equal_approx(Vector2.ONE * animator.NativeScale) \
		or absf(body.position.y + 32.0 * body.scale.y) > .05:
		fail("Generated town human scale/foot origin diverges from the live hero: " + path)
		return ""
	var source := Image.load_from_file(ProjectSettings.globalize_path(path))
	var imported := body.texture.get_image()
	var cell := 192 if is_fisher_sheet else 128
	if source == null or imported.get_size() != source.get_size() \
		or imported.get_width() != cell * body.hframes or imported.get_height() != cell * 4:
		fail("Generated town human atlas was resized on import: " + path)
		return ""
	source.convert(Image.FORMAT_RGBA8)
	imported.convert(Image.FORMAT_RGBA8)
	if source.get_data() != imported.get_data():
		fail("Generated town human atlas pixels changed on import: " + path)
		return ""
	return path

func run():
	var main=load("res://Scenes/Main.tscn").instantiate()
	main.WorldSeed=int(OS.get_environment("TOWN_SEED")) if OS.has_environment("TOWN_SEED") else 19371
	var bridge=main.get_node("PersistenceBridge")
	bridge.RestoreOnReady=false
	bridge.SaveOnExit=false
	bridge.SetSavePathOverride(ProjectSettings.globalize_path("user://town-test-%d/campaign.json" % OS.get_process_id()))
	root.add_child(main)
	await tick(6)
	var start=Time.get_ticks_msec()
	main.StartNewWorld("Survey")
	await tick(8)
	var world=main.get_node("World")
	var player=world.get_node("Player")
	var camp=world.get_meta("surface_cell")
	var state=JSON.parse_string(main.CaptureSnapshot().overworld_state)
	print("World ms ",Time.get_ticks_msec()-start," towns ",state.towns.size())
	start=Time.get_ticks_msec()
	var target=OS.get_environment("MARKET_TOWN")
	if target.is_empty():
		await key(KEY_F6)
	else:
		if not main.VisitCampaignTown(target): return fail("No compact plan "+target)
		await tick(8)
	print("Travel ms ",Time.get_ticks_msec()-start, " ",world.get_meta("surface_cell"))
	var door=null
	for child in world.get_children():
		if child.has_meta("building_id") and not child.get_meta("unsafe") and (target.is_empty() or target==child.get_meta("town_id")):
			if door==null or player.position.distance_to(child.position)<player.position.distance_to(door.position): door=child
	if door==null: return fail("No campaign doors")
	var town_id=door.get_meta("town_id")
	var house_id=door.get_meta("building_id")
	var town=world.get_node("WorldTown_"+town_id)
	var civic_sheet := check_generated_human(main, town_id, "")
	if civic_sheet.is_empty(): return
	var trader_sheet := check_generated_human(main, town_id, "-trader")
	if trader_sheet.is_empty(): return
	if civic_sheet == trader_sheet: return fail("Town civic and assigned-trade residents reused the same job cast")
	var civic_spawn: Vector2 = world.get_node("Marker_" + town_id.replace("-", "_")).global_position
	var trader_spawn: Vector2 = world.get_node("Marker_" + (town_id + "-trader").replace("-", "_")).global_position
	print(town_id," area ",town.get_meta("territory")," buildings ",town.get_meta("buildings"))
	var camera=player.get_node("Camera2D")
	if OS.has_environment("TOWN_CAPTURE"):
		await tick(220)
		var sample=Time.get_ticks_msec()
		await tick(120)
		print("Idle 120 frames ms ",Time.get_ticks_msec()-sample)
	await capture("arrival")
	var zoom=camera.zoom
	camera.zoom=Vector2.ONE*0.55
	await tick(5)
	await capture("plaza")
	camera.zoom=zoom
	var threshold=door.position
	player.position=threshold+Vector2.DOWN*28
	await tick(5)
	Input.action_press("move_up")
	await tick(24)
	Input.action_release("move_up")
	await tick(5)
	if player.position.y<threshold.y: return fail("Walked through closed door")
	if main.call("FootstepSurface") != "Stone": return fail("Threshold paving sounds wrong")
	await key(KEY_SPACE)
	var home=town.find_child("SurfaceHome_"+house_id,true,false)
	if not home.get_node("HomeGateBlocker/GateBlocker").disabled: return fail("E did not open door at "+str(player.position-threshold))
	Input.action_press("move_up")
	await tick(20)
	Input.action_release("move_up")
	await tick(6)
	if home.get_node("HomeFacade").visible: return fail("Interior not revealed "+str(player.position-threshold))
	var material = ""
	for tile in home.get_node("TownInterior").get_children():
		if tile is Sprite2D and tile.texture is AtlasTexture and tile.get_rect().has_point(tile.to_local(player.global_position)):
			var atlas: String = tile.texture.atlas.resource_path
			if atlas.ends_with("clean_floor_flagstone.png"): material = "Stone"
			if atlas.ends_with("clean_floor_oak.png"): material = "Wood"
	if main.call("FootstepSurface") != material: return fail("House footfall differs from floor tile: "+material)
	await capture("interior")
	if not target.is_empty():
		Input.action_press("move_down")
		await tick(30)
		Input.action_release("move_down")
		await tick(5)
		if not home.get_node("HomeFacade").visible: return fail("Facade failed to return")
		camera.zoom=Vector2.ONE*.55
		await key(KEY_N)
		await key(KEY_N)
		await tick(220)
		await capture("night")
		await tick(19)
		await capture("wind")
		await key(KEY_M)
		await capture("map")
		await key(KEY_M)
		main.RestoreSnapshot(main.CaptureSnapshot())
		await tick(8)
		if not main.VisitCampaignTown(target): return fail("Compact plan missing on restore")
		await tick(5)
		world = main.get_node("World")
		if check_generated_human(main, town_id, "") != civic_sheet \
			or check_generated_human(main, town_id, "-trader") != trader_sheet:
			return fail("Town NPC identities changed after persistent unload/revisit")
		if not world.get_node("Marker_" + town_id.replace("-", "_")).global_position.is_equal_approx(civic_spawn) \
			or not world.get_node("Marker_" + (town_id + "-trader").replace("-", "_")).global_position.is_equal_approx(trader_spawn):
			return fail("Town NPC spawn positions changed after persistent unload/revisit")
		town=main.get_node("World/WorldTown_"+target)
		home=town.find_child("SurfaceHome_"+house_id,true,false)
		if not home.get_node("HomeGateBlocker/GateBlocker").disabled: return fail("Door state lost")
		if home.get_node("HomeFacade").material.get_shader_parameter("swing") != 1.0: return fail("Restored leaf appears closed")
		print("PASS market entry, exit and restore")
		main.queue_free()
		await tick(30)
		quit()
		return
	# Find an unobstructed spot on an internal seam and cross using real movement.
	var crossed=false
	var seam=town.position.x+960
	for dy in range(70,610,28):
		var start_point=Vector2(seam-23,town.position.y+dy)
		if player.test_move(Transform2D(0,start_point),Vector2.RIGHT*90): continue
		player.global_position=start_point
		await tick(5)
		var before=world.get_meta("surface_cell")
		Input.action_press("move_right")
		await tick(25)
		Input.action_release("move_right")
		await tick(5)
		if before!=world.get_meta("surface_cell") and player.position.x>seam:
			crossed=true
			break
	if not crossed or world.get_node("WorldTown_"+town_id)!=town: return fail("Internal seam crossing lost town")
	print("Crossed internal sector boundary on foot")
	await key(KEY_F6)
	if world.has_node("WorldTown_"+town_id): return fail("Previous town still resident")
	print("Remote sector ",world.get_meta("surface_cell"))
	await capture("remote")
	if OS.has_environment("TOWN_CAPTURE"):
		camera.zoom=Vector2.ONE*.56
		await tick(6)
		await capture("snow")
		await tick(15)
		await capture("snow-wind")
		await key(KEY_M)
		await capture("map")
		await key(KEY_M)
		camera.zoom=zoom
	if not main.VisitCampaignTown(town_id): return fail("Revisit failed")
	await tick(5)
	town=world.get_node("WorldTown_"+town_id)
	home=town.find_child("SurfaceHome_"+house_id,true,false)
	if not home.get_node("HomeGateBlocker/GateBlocker").disabled: return fail("Revisit lost door")
	await key(KEY_F6,true)
	if world.get_meta("surface_cell")!=camp: return fail("Return to camp failed")
	for i in 3: main.AdvanceSurfaceDayForTesting()
	state=JSON.parse_string(main.CaptureSnapshot().overworld_state)
	var damaged=""
	for item in state.towns:
		if item.id.begins_with("frontier-") and item.integrity<80:
			damaged=item.id
			break
	await key(KEY_F6,false,true)
	if damaged=="" or not world.has_node("WorldTown_"+damaged): return fail("No remote damaged plan: "+damaged)
	await tick(4)
	var remote=world.get_node("WorldTown_"+damaged)
	if remote.get_meta("damage")<20: return fail("Pre-arrival attack lost")
	print("Pre-arrival damage ",damaged," ",remote.get_meta("damage"), " area ",remote.get_meta("territory"))
	camera.zoom=Vector2.ONE*0.50
	await tick(5)
	await capture("raid")
	var save=main.CaptureSnapshot()
	main.RestoreSnapshot(save)
	await tick(8)
	world=main.get_node("World")
	if not world.has_node("WorldTown_"+damaged) or not main.VisitCampaignTown(town_id): return fail("Lost town after campaign snapshot")
	await tick(5)
	home=world.get_node("WorldTown_"+town_id).find_child("SurfaceHome_"+house_id,true,false)
	if not home.get_node("HomeGateBlocker/GateBlocker").disabled: return fail("Door state lost on restore")
	print("PASS campaign travel, door, interior, unload and revisit")
	quit()
