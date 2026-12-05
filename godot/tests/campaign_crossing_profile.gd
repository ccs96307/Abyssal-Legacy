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
	if dir.is_empty() or DisplayServer.get_name()=="headless": return
	DirAccess.make_dir_recursive_absolute(dir)
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(dir.path_join(label+".png"))

func fail(msg):
	push_error(msg)
	quit(1)

func run():
	var main=load("res://Scenes/Main.tscn").instantiate()
	main.WorldSeed=int(OS.get_environment("TOWN_SEED")) if OS.has_environment("TOWN_SEED") else 19371
	var bridge=main.get_node("PersistenceBridge")
	bridge.RestoreOnReady=false
	bridge.SaveOnExit=false
	bridge.SetSavePathOverride("/tmp/town-test-%d/campaign.json"%OS.get_process_id())
	root.add_child(main)
	await tick(6)
	# Same straight, collision-tested line for three out-and-back trips.
	# Exclude texture readback and screenshot time from each measured walk.
	main.StartNewWorld("Survey")
	await tick(8)
	var world=main.get_node("World")
	var player=world.get_node("Player")
	await key(KEY_F6)
	await tick(150)
	var cell: Vector2i=world.get_meta("surface_cell")
	var chunk=world.get_node("OverworldRegion_%d_%d"%[cell.x,cell.y])
	var base: Vector2=chunk.position
	for enemy in world.get_children():
		if enemy.scene_file_path=="res://Scenes/CombatEnemy.tscn":
			enemy.process_mode=Node.PROCESS_MODE_DISABLED
	var found=false
	for x in range(120,850,22):
		var point=base+Vector2(x,96)
		if not player.test_move(Transform2D(0,point),Vector2.UP*202,null,0.08,true):
			player.position=point
			found=true
			break
	if not found: return fail("No crossing")
	await tick(24)
	print("START ",cell," ",player.position, " base ",base)
	var sample: Dictionary={}
	for lap in 6:
		var action="move_up" if lap%2==0 else "move_down"
		Input.action_press(action)
		var peak=0
		var t=Time.get_ticks_usec()
		for frame in 64:
			await tick(1)
			var now=Time.get_ticks_usec()
			if now-t>12000: print("SLOW ",frame," ", (now-t)/1000.0," ",now/1000.0)
			peak=max(peak,now-t)
			t=now
		Input.action_release(action)
		await tick(3)
		var sector=world.get_meta("surface_cell")
		print("LAP ",lap," PEAK ",peak/1000.0," ms ",sector," ",player.position)
		if sector != (cell+Vector2i.UP if lap%2==0 else cell): return fail("No transition")
		if world.get_meta("surface_active_chunks")>9: return fail("Exceeded stream budget")
		for terrain in world.get_children():
			var spr=terrain.get_node_or_null("ContinuousGround") as Sprite2D
			if not spr: continue
			var h=[hash(spr.texture.get_image().get_data()),hash(spr.material.get_shader_parameter("waterways_mask").get_image().get_data())]
			if spr.material.get_shader_parameter("climate_enabled"):
				h.append(hash(spr.material.get_shader_parameter("climate_mask").get_image().get_data()))
			if sample.has(terrain.position) and h!=sample[terrain.position]: return fail("Changed terrain on revisit")
			sample[terrain.position]=h
		if lap<2: await capture("lap"+str(lap))
	print("MASKS ",sample)
	# Stress changing direction while the outer ring is still loading.
	var camera: Camera2D = player.get_node("Camera2D")
	var zoom := camera.zoom
	player.position.y = base.y + 1
	await tick(2)
	for lap in 12:
		var action = "move_up" if lap % 2 == 0 else "move_down"
		Input.action_press(action)
		await tick(2)
		Input.action_release(action)
		camera.zoom = Vector2.ONE * 0.55 if lap % 3 == 0 else zoom
		await tick(1)
		var expected = cell + Vector2i.UP if lap % 2 == 0 else cell
		if world.get_meta("surface_cell") != expected: return fail("Quick reversal missed seam")
		if not world.has_node("OverworldRegion_%d_%d" % [expected.x, expected.y]): return fail("No ground after reversal")
		if world.get_meta("surface_active_chunks") > 9: return fail("Ring grew during reversal")
	camera.zoom = zoom
	await tick(24)
	print("PASS quick reversal and zoom")
	main.queue_free()
	await tick(60)
	print("PASS crossing")
	quit()
