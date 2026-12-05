extends "res://tests/campaign_towns_smoke.gd"

func run():
	var main=load("res://Scenes/Main.tscn").instantiate()
	main.WorldSeed=int(OS.get_environment("TOWN_SEED")) if OS.has_environment("TOWN_SEED") else 19371
	var bridge=main.get_node("PersistenceBridge")
	bridge.RestoreOnReady=false
	bridge.SaveOnExit=false
	bridge.SetSavePathOverride("/tmp/town-test-%d/campaign.json"%OS.get_process_id())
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
	print(town_id," area ",town.get_meta("territory")," buildings ",town.get_meta("buildings"))
	var pictures={}
	for s in world.find_children("HomeFacade","Sprite2D",true,false):
		pictures[s]=s.texture.get_image()
	var n=0
	for entry in world.get_children():
		if not entry.has_meta("building_id") or entry.get_meta("unsafe"): continue
		var container=world.get_node("WorldTown_"+entry.get_meta("town_id"))
		var house=container.find_child("SurfaceHome_"+entry.get_meta("building_id"),true,false)
		n+=1
		var front: Sprite2D = house.get_node("HomeFacade")
		var frame: Vector4 = front.material.get_shader_parameter("door_frame")
		var bay := Rect2i(int(frame.x), int(frame.y), int(frame.z), int(frame.w))
		if bay.size.y < 55 or bay.size.x < 24: return fail("Missing or undersized frame at "+str(entry.position))
		var anchor = front.to_local(entry.position) - front.offset
		if not Rect2(bay).grow(1).has_point(anchor): return fail("Door separated from threshold")
		# All campaign elevations share a single projection. Check complete
		# drawn frames, including double leaves shifted off the routed axis.
		var corner = front.to_global(front.offset + Vector2(bay.position))
		for other in pictures:
			if other == front or other.global_position.y < house.global_position.y: continue
			var offset = Vector2i((other.to_local(corner) - other.offset).round())
			var image: Image = pictures[other]
			var box = Rect2i(offset, bay.size).intersection(Rect2i(Vector2i.ZERO, image.get_size()))
			for y in range(box.position.y, box.end.y):
				for x in range(box.position.x, box.end.x):
					if image.get_pixel(x,y).a > .5:
						return fail("Hidden frame %s behind %s at %s" % [entry.name, other.get_parent().name, entry.position])
	print("FRONTS ",n)
	var home=town.find_child("SurfaceHome_"+house_id,true,false)
	var facade=home.get_node("HomeFacade")
	if not facade.material.get_shader_parameter("glazing"): return fail("No window mask on hall")
	if main.WorldSeed==19371 and target=="town-lumenwatch":
		player.position=Vector2(201,376.7272)
		await tick(15)
		var focus=facade.material.get_shader_parameter("head_px")
		if focus==null or focus.x<0: return fail("No cutaway at left shoulder")
		if DisplayServer.get_name()!="headless": await capture("corner")
	main.queue_free()
	await tick(30)
	print("PASS panel sampling")
	quit()
