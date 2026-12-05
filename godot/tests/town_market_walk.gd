extends "res://tests/town_bridge_walk.gd"

func run():
	var coast := OS.get_environment("TOWN_SEED") == "330059"
	var target := "town-willowstead" if coast else "town-stonehearth"
	var main = load("res://Scenes/Main.tscn").instantiate()
	main.WorldSeed = 330059 if coast else 224779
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
	if coast:
		await shore_walk(main, world, player, target)
		return
	var hall: Node2D
	for child in world.get_children():
		if child.has_meta("town_id") and str(child.get_meta("town_id")) == target \
		and child.has_meta("building_id") and str(child.get_meta("building_id")) == "b-block-001-p00-00":
			hall = child
			break
	if hall == null: return fail("Could not find generated central hall door marker")
	var town := world.get_node("WorldTown_" + target)
	var crossings: PackedVector2Array = town.get_meta("river_crossings")
	if crossings.size() < 2: return fail("Missing crossing to market")
	var door := hall.global_position
	print("HALL ", hall.get_meta("building_id"), " door ", door, " player ", player.global_position)
	var north := crossings[0] - Vector2.DOWN*18
	var south := crossings[1] + Vector2.DOWN*92
	var route = [north, Vector2(door.x-88,north.y),door+Vector2(-88,62),door+Vector2(0,62),door+Vector2(0,24)]
	player.position=south
	await tick(30)
	print("START ",south," route ", route)
	await capture("outside")
	for n in route.size():
		if not await drive(player,route[n],300):
			await capture("fail")
			return fail("Stopped "+str(player.position)+" target "+str(route[n]))
		await tick(5)
		await capture("step"+str(n))
	await key(KEY_E)
	if not await drive(player,door+Vector2.UP*66): return fail("Unable to enter hall")
	await capture("room")
	if main.call("FootstepSurface") != "Wood": return fail("Not inside")
	await key(KEY_N)
	await key(KEY_N)
	await tick(200)
	route.reverse()
	route.append(south)
	for n in route.size():
		if not await drive(player,route[n],300):
			await capture("fail")
			return fail("Return stopped "+str(player.position))
		await tick(7)
		await capture("return"+str(n))
	main.queue_free()
	await tick(32)
	print("PASS walked from neighbouring town to hall interior and back")
	quit()

# Re-steer at the diagonal landing; check every footfall on both legs.
func shore_walk(main, world, player, target):
	var corner:Vector2 = world.get_node("WorldTown_"+target).global_position+Vector2(0,1920)
	player.position=corner+Vector2(455,20)
	await tick(32)
	var path=[]
	for y in [100,60,22,2,-2,-24,-66,-100]:
		var hits=[]
		for x in range(380,720):
			player.position=corner+Vector2(x,y)
			if main.call("FootstepSurface")==("Dirt" if y>0 else "Stone"):hits.append(x)
		print("WIDTH ",y," ",hits.size())
		if hits.size() < 32: return fail("Narrow or missing pavement")
		path.append(corner+Vector2(hits[hits.size()/2],y))
	print("ROUTE ",path)
	player.position=path[0]
	await tick(16)
	await capture("start")
	for leg in 2:
		for point in path:
			for frame in 90:
				if player.position.distance_to(point) < 5: break
				var actions = actions_for(player.position.direction_to(point))
				for action in actions: Input.action_press(action)
				await physics_frame
				for action in actions: Input.action_release(action)
				if main.call("FootstepSurface") not in ["Dirt", "Stone"]:
					return fail("Off road "+str(player.position))
			if player.position.distance_to(point) >= 5:
				return fail("Blocked "+str(player.position)+" heading to "+str(point))
		await capture("end"+str(leg))
		path.reverse()
	main.queue_free()
	await tick(32)
	print("PASS shore walk")
	quit()
