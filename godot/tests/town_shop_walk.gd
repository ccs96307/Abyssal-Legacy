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
	var doors = {}
	for entry in world.get_children():
		if entry.has_meta("shop_trade") and entry.get_meta("town_id") == target:
			doors[entry.get_meta("shop_trade")] = [entry.position, entry.get_meta("building_id")]
	if not (doors.has("Herbalist") and doors.has("Bakery")):
		return fail("Missing street pair")
	player.position = doors["Herbalist"][0] + Vector2.DOWN * 34
	await tick(16)
	for trade in ["Herbalist", "Bakery"]:
		var door: Vector2 = doors[trade][0]
		if not await drive(player, door + Vector2.DOWN * 34):
			return fail("Blocked frontage at " + str(player.position))
		await capture(trade + "-outside")
		await key(KEY_SPACE)
		if not await drive(player, door + Vector2.UP * 51):
			return fail("Blocked entrance " + trade)
		await tick(12)
		var home = world.get_node("WorldTown_" + target).find_child("SurfaceHome_" + doors[trade][1], true, false)
		var facade = home.get_node("HomeFacade")
		if facade.visible or not facade.material.get_shader_parameter("glazing").get_image().get_data().has(255):
			return fail("Missing cutaway or enamel " + trade)
		var counter = "bakery_counter.svg" if trade == "Bakery" else "apothecary_bench.png"
		var found := false
		for item in home.get_node("TownInterior").get_children():
			if item is Sprite2D and item.texture.resource_path.ends_with(counter):
				found = true
		if not found: return fail("Wrong shop interior " + trade)
		await capture(trade + "-inside")
		if not await drive(player, door + Vector2.DOWN * 40):
			return fail("Blocked exit " + trade)
		await key(KEY_N)
		await key(KEY_N)
		await tick(150)
	if not await drive(player, doors["Herbalist"][0] + Vector2.DOWN * 34):
		return fail("Blocked return")
	await capture("return")
	print("PASS shop street return")
	main.queue_free()
	await tick(32)
	quit()
