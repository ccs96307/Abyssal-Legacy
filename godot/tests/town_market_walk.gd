extends "res://tests/town_bridge_walk.gd"

func run():
	var coast := OS.get_environment("TOWN_SEED") == "330059"
	var dry := OS.get_environment("TOWN_SEED") == "446593"
	var target := "frontier-36" if dry else "town-willowstead" if coast else "town-stonehearth"
	var main = load("res://Scenes/Main.tscn").instantiate()
	main.WorldSeed = 446593 if dry else 330059 if coast else 224779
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
	if dry:
		await dry_market(main, world, player, target)
		return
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
	await key(KEY_SPACE)
	if not await drive(player,door+Vector2.UP*66): return fail("Unable to enter hall")
	await capture("room")
	var home = town.find_child("SurfaceHome_"+hall.get_meta("building_id"),true,false)
	if home.get_node("HomeFacade").visible or main.call("FootstepSurface") != "Stone":
		return fail("Hall interior or stone footfall missing")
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

func dry_market(main, world, player, target):
	var town = world.get_node("WorldTown_" + target)
	var hall = town.find_child("SurfaceHome_b-block-001-p00-00",true,false)
	var door:Vector2 = hall.get_node("HomeGateBlocker").global_position
	var way = [door+Vector2(496,44), door+Vector2(285,44), door+Vector2(240,44), door+Vector2(0,44)]
	player.position = way[0]
	await tick(28)
	var origin = world.get_meta("surface_cell")
	# A side with no road gate used to end in an opaque wall of paving.
	var stones = world.get_node("OverworldRegion_113_178/TownStreet").texture.get_image()
	for y in range(215,345,8):
		if stones.get_pixel(831,y).a > 0.1 or stones.get_pixel(811,y).a < 0.95:
			return fail("Missing eastern plaza rim at "+str(y))
	for leg in 2:
		for n in way.size():
			if not await drive(player,way[n],260):
				await capture("fail")
				return fail("Stopped at "+str(player.position)+" to "+str(way[n]))
			var expected = "Dirt" if world.get_meta("surface_cell") == origin else "Stone"
			if main.call("FootstepSurface") != expected: return fail("Wrong material on coastal approach")
			print("SURFACE ",leg,"/",n, " ",player.position, " ",world.get_meta("surface_cell")," ",main.call("FootstepSurface"))
			await capture("walk%d-%d" % [leg,n])
		if leg == 0:
			if origin == world.get_meta("surface_cell"):return fail("Did not cross")
			await key(KEY_SPACE)
			if not await drive(player, door+Vector2.UP*56):return fail("Door blocked")
			if hall.get_node("HomeFacade").visible:return fail("Still outside")
			if main.call("FootstepSurface") != "Stone": return fail("Wrong civic floor sound")
			await capture("room")
			await key(KEY_N)
			await key(KEY_N)
			await tick(190)
			var light := hall.get_node_or_null("TownInterior/RoomLamplight") as PointLight2D
			if not light or not light.is_visible_in_tree() or light.energy <= 0:
				return fail("Hall went dark after entering at night")
			if not check_room_mask(light): return fail("Light leaks outside hall")
			await capture("inside-night")
			await tick(17)
			await capture("inside-pulse")
		way.reverse()
	if hall.get_node("TownInterior/RoomLamplight").is_visible_in_tree():
		return fail("Interior light still visible outdoors")
	var spill = hall.get_node_or_null("ThresholdLight")
	if spill == null or not spill.visible: return fail("Dark doorstep at night")
	if origin != world.get_meta("surface_cell"): return fail("Did not return")
	main.queue_free()
	await tick(32)
	print("PASS coastal plaza traversal")
	quit()

# Measure the projected L-shaped room from its visible tiles, including
# the two rows occupied by the rear wall but excluding the open corner.
func check_room_mask(light: PointLight2D) -> bool:
	var cells := {}
	for tile in light.get_parent().get_children():
		if tile is Sprite2D and tile.texture is AtlasTexture and "clean_floor_" in tile.texture.atlas.resource_path:
			cells[Vector2i(tile.position / Vector2(32, 22))] = true
	var img := light.texture.get_image()
	var black := 0
	var bright := 0
	for y in img.get_height():
		for x in img.get_width():
			var pt := light.position + (Vector2(x + 0.5, y + 0.5) - Vector2(img.get_size()) * 0.5) * light.texture_scale
			var cell := Vector2i((pt / Vector2(32, 22)).floor())
			var pixel := img.get_pixel(x, y)
			if cell not in cells and cell + Vector2i.DOWN not in cells and cell + Vector2i.DOWN * 2 not in cells:
				if pixel.a > 0 or pixel.r > 0: return false
				black += 1
			elif pixel.r > 0.65:
				bright += 1
	return black > 0 and bright > 0
