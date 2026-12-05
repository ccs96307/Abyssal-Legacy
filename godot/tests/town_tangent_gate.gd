extends "res://tests/town_bridge_walk.gd"

# The north road used to follow the river itself. Find the meeting of dirt
# and paving in live collision space, then walk through the elbow and back.
func run():
	var main = load("res://Scenes/Main.tscn").instantiate()
	main.WorldSeed = 217967
	var save = main.get_node("PersistenceBridge")
	save.RestoreOnReady = false
	save.SaveOnExit = false
	save.SetSavePathOverride("/tmp/town-tangent-%d/campaign.json" % OS.get_process_id())
	root.add_child(main)
	await tick(6)
	main.StartNewWorld("Bank survey")
	await tick(10)
	if not main.VisitCampaignTown("frontier-37"): return fail("Missing river town")
	await tick(12)
	var world = main.get_node("World")
	var player: CharacterBody2D = world.get_node("Player")
	var town = world.get_node("WorldTown_frontier-37")
	var edge: Vector2 = town.global_position + Vector2(960,0)
	player.position = edge + Vector2(300,-80)
	await tick(30)
	var xs = []
	for x in range(96,860,2):
		player.position = edge + Vector2(x,-14)
		if main.call("FootstepSurface") != "Dirt": continue
		player.position = edge + Vector2(x,10)
		if main.call("FootstepSurface") == "Stone": xs.append(x)
	if xs.size() < 12: return fail("Shared gate narrower than the adventurer")
	var gate: Vector2 = edge + Vector2(xs[int(xs.size()/2)],0)
	var outside = gate + Vector2.UP * 124
	var turn = gate + Vector2.DOWN * 38
	var street = turn + Vector2.LEFT * 180
	print("GATE ",gate," shared width ",xs.size()*2)
	# A navigable grass gap still fails. Sample across the handoff and
	# along the bend in campaign pixels before driving the same route.
	for y in range(-24,39):
		player.position = gate + Vector2(0,y)
		if main.call("FootstepSurface") not in ["Dirt","Stone"]:
			return fail("Unpaved seam at "+str(player.position))
	for x in range(181):
		player.position = turn + Vector2.LEFT*x
		if main.call("FootstepSurface") != "Stone":
			return fail("Broken curb at "+str(player.position))
	player.position = outside
	await tick(10)
	var sector = world.get_meta("surface_cell")
	await capture("outside")
	for target in [turn,street,turn,outside]:
		if not await drive(player,target): return fail("Gate blocked near "+str(player.position))
		await tick(5)
		if target == street:
			if world.get_meta("surface_cell") == sector or main.call("FootstepSurface") != "Stone":
				return fail("Did not reach town pavement")
			await capture("street")
	if world.get_meta("surface_cell") != sector: return fail("Did not return to field")
	await capture("return")
	main.queue_free()
	await tick(30)
	print("PASS tangent gate, turn and return")
	quit()
