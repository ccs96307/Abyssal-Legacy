extends "res://tests/campaign_towns_smoke.gd"

# The old east approach skimmed a river bend. Probe the physical street,
# not just the graph endpoints, then leave and return on foot.
func run():
	var main=load("res://Scenes/Main.tscn").instantiate()
	main.WorldSeed=157949
	var bridge=main.get_node("PersistenceBridge")
	bridge.RestoreOnReady=false
	bridge.SaveOnExit=false
	bridge.SetSavePathOverride("/tmp/town-test-%d/campaign.json"%OS.get_process_id())
	root.add_child(main)
	await tick(6)
	main.StartNewWorld("Survey")
	await tick(8)
	if not main.VisitCampaignTown("town-stonehearth"): return fail("Lost river town")
	await tick(10)
	var world=main.get_node("World")
	var player=world.get_node("Player")
	var town=world.get_node("WorldTown_town-stonehearth")
	var edge=town.global_position+Vector2(1920,640)
	player.position=edge+Vector2(44,280)
	await tick(20)
	var path=[]
	for y in range(48,570,3):
		player.position=edge+Vector2(20,y)
		if main.call("FootstepSurface")!="Dirt": continue
		player.position=edge+Vector2(-12,y)
		if main.call("FootstepSurface")=="Stone": path.append(y)
	if path.is_empty(): return fail("Neither side shares a road")
	var y0=path[int(path.size()/2)]
	player.position=edge+Vector2(42,y0)
	print("SEAM ",edge," offset ",y0)
	await tick(12)
	await capture("outside")
	for leg in 2:
		var action="move_left" if leg==0 else "move_right"
		Input.action_press(action)
		await tick(32)
		Input.action_release(action)
		await tick(8)
		var signed_distance=player.position.x-edge.x
		if (leg==0 and signed_distance>-22) or (leg==1 and signed_distance<22):
			return fail("Blocked at "+str(player.position-edge))
		await capture("inside" if leg==0 else "return")
	print("PASS river shoulder both ways")
	quit()
