extends SceneTree

func _initialize():
	call_deferred("run")

func tick(n):
	for i in n: await process_frame

func capture(label):
	var dir=OS.get_environment("TOWN_CAPTURE")
	if dir.is_empty(): return
	DirAccess.make_dir_recursive_absolute(dir)
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(dir.path_join(label+".png"))

func fail(msg):
	push_error(msg)
	quit(1)

func run():
	var main=load("res://Scenes/Main.tscn").instantiate()
	main.WorldSeed=33989
	var bridge=main.get_node("PersistenceBridge")
	bridge.RestoreOnReady=false
	bridge.SaveOnExit=false
	bridge.SetSavePathOverride("/tmp/town-test-%d/campaign.json"%OS.get_process_id())
	root.add_child(main)
	await tick(6)
	main.StartNewWorld("Survey")
	await tick(8)
	var world=main.get_node("World")
	var player=world.get_node("Player")
	var camp:Vector2i=world.get_meta("surface_cell")
	var extent=Vector2(960,640)
	var origin:Vector2=world.get_node("OverworldRegion_%d_%d"%[camp.x,camp.y]).position-Vector2(camp)*extent
	var sounds=get_first_node_in_group("expedition_audio")
	var patterns={}
	for step in ["WalkA","WalkB","RunA","RunB"]:
		var track=sounds.get_node("FootWood"+step).stream as AudioStreamWAV
		if not track or track.data.size()<256: return fail("Missing wooden step")
		patterns[hash(track.data)]=true
	if patterns.size()!=4: return fail("Missing gait variations")
	var center=origin+Vector2(126.8,132.0)*extent
	player.position=center+Vector2.DOWN*75
	await tick(10)
	for enemy in world.get_children():
		if enemy.scene_file_path=="res://Scenes/CombatEnemy.tscn":
			enemy.process_mode=Node.PROCESS_MODE_DISABLED
			enemy.hide()
	var camera=player.get_node("Camera2D")
	camera.zoom=Vector2.ONE
	var dirt=[]
	var meadow=false
	for dx in range(-320,1,2):
		player.position=center+Vector2(dx,75)
		var surface=main.call("FootstepSurface")
		if surface=="Dirt": dirt.append(dx)
		if surface=="Grass": meadow=true
	if dirt.is_empty() or not meadow: return fail("Field lacks trail or grass")
	print("dirt ", dirt)
	var x:float=dirt[dirt.size()/2]
	player.position=center+Vector2(x,75)
	await tick(30)
	var from=player.position
	await capture("field")
	for lap in 2:
		var action="move_up" if lap==0 else "move_down"
		Input.action_press(action)
		var last=""
		var samples=[]
		for k in 32:
			await tick(1)
			var mat=main.call("FootstepSurface")
			if mat=="Grass": return fail("False grass step on the street seam")
			if mat!=last:
				print("MAT ",mat," ",player.position," ",world.get_meta("surface_cell"))
				samples.append(mat)
				last=mat
		Input.action_release(action)
		await tick(4)
		if lap==0:
			await capture("town")
			if not "Stone" in samples: return fail("Stone frontage lost")
		else:
			await capture("return")
			if not "Dirt" in samples or player.position.distance_to(from)>7: return fail("Trail return blocked")
	print("PASS approach, step surfaces and return")
	main.queue_free()
	await tick(10)
	OS.delay_msec(125)
	quit()
