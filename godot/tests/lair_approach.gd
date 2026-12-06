extends "res://tests/town_bridge_walk.gd"

var vitals: Control
var dock := Vector2.ZERO
var dock_frame := -100

func _process(_delta):
	if is_instance_valid(vitals) and vitals.position != dock:
		var frame := Engine.get_process_frames()
		if frame - dock_frame < 4:
			fail("Unstable HUD dock")
		dock = vitals.position
		dock_frame = frame
		print("DOCK ", frame, " ", dock)
	return false

# Steer instead of teleporting between waypoints, including the sector boundary.
func steer(player: CharacterBody2D, goal: Vector2) -> bool:
	var peak := 0
	for frame in 240:
		var direction := goal - player.position
		if direction.length() < 5:
			print("WALK ",goal," frames ",frame," peak_us ",peak)
			return true
		var actions := actions_for(direction.normalized())
		for action in actions: Input.action_press(action)
		var started := Time.get_ticks_usec()
		await physics_frame
		var elapsed := Time.get_ticks_usec()-started
		if elapsed > 16667: print("SLOW ",frame," ",player.position," us ",elapsed)
		peak = maxi(peak,elapsed)
		for action in actions: Input.action_release(action)
	print("STUCK ",player.position," GOAL ",goal)
	await capture("stuck")
	return false

func run():
	var main = load("res://Scenes/Main.tscn").instantiate()
	main.WorldSeed = int(OS.get_environment("TOWN_SEED")) if OS.has_environment("TOWN_SEED") else 852227
	var persistence = main.get_node("PersistenceBridge")
	persistence.RestoreOnReady = false
	persistence.SaveOnExit = false
	persistence.SetSavePathOverride(ProjectSettings.globalize_path("user://lair-%d.json" % OS.get_process_id()))
	root.add_child(main)
	await tick(6)
	main.StartNewWorld("Lair approach")
	await tick(8)
	var world: Node = main.get_node("World")
	var player: CharacterBody2D = world.get_node("Player")
	var camp: Vector2i = world.get_meta("surface_cell")
	var state = JSON.parse_string(main.CaptureSnapshot().overworld_state)
	var site = state.lairSpur
	print("SPUR ",site)
	var end := Vector2i(site.x, site.y)
	var direction := Vector2i(site.junctionX, site.junctionY) - end
	var origin: Vector2 = world.get_node("OverworldRegion_%d_%d" % [camp.x, camp.y]).position + Vector2(end-camp)*Vector2(960,640)
	# Set up the fixture on the approach, never inside the lair sector.
	player.position = origin + Vector2(480,320) + Vector2(direction)*Vector2(525,375)
	await tick(20)
	var cave = world.get_node("OverworldRegion_%d_%d" % [end.x, end.y])
	var gate: Vector2 = origin + cave.TrailGateAt(direction)
	var sector = world.get_node("OverworldRegion_%d_%d" % [site.junctionX, site.junctionY])
	if gate.distance_to(sector.position + sector.TrailGateAt(-direction)) > 1:
		return fail("Different gates across the lair seam")
	var start := gate + Vector2(direction) * 72
	if site.has("from"):
		var path = load("res://tests/LairSurvey.cs").new().BendPath(main.WorldSeed)
		var base: Vector2 = sector.position
		var outside: Vector2 = (path[0]-path[1]).normalized()
		player.position = base + path[0] + outside*44
		await tick(20)
		player.get_node("Camera2D").zoom = Vector2.ONE*.66
		for i in path.size():
			if Vector2(path[i]).distance_to(path[-1]) < 96: break
			if not await steer(player,base+path[i]): return fail("Blocked coastal bend")
			if i % 4 == 0: await capture("bend"+str(i))
		if not await steer(player,start): return fail("Bend misses lair gate")
		cave = world.get_node("OverworldRegion_%d_%d" % [end.x, end.y])
	else:
		player.position = start
	await tick(20)
	var camera: Camera2D = player.get_node("Camera2D")
	camera.zoom = Vector2.ONE*.66
	await tick(15)
	await key(KEY_M)
	await capture("fog")
	var panel = main.find_child("PlayerWorldMap",true,false)
	if not panel or panel.find_child("Icon_dragon_lair",true,false): return fail("Lair exposed before visit")
	await key(KEY_M)
	await capture("outside")
	var card := main.get_node("GameUI/UIRoot/TopHud") as Control
	vitals = card
	var route: Array[Vector2] = [gate,gate - Vector2(direction)*95]
	if direction == Vector2i.UP:
		route.append(origin + Vector2(435,134))
		route.append(origin + Vector2(435,316))
	if direction == Vector2i.LEFT:
		route.append(origin + Vector2(107,326))
	if direction == Vector2i.RIGHT:
		route.append(origin + Vector2(801,313))
		route.append(origin + Vector2(542,313))
	route.append_array([origin + Vector2(348,313),origin + Vector2(224,313),origin + Vector2(224,234)])
	for n in route.size():
		if not await steer(player,route[n]): return fail("Approach blocked at " + str(n))
		await tick(6)
		await capture("out"+str(n))
		var portal := world.get_node_or_null("LairArch") as Sprite2D
		if portal:
			var bounds := portal.get_global_transform_with_canvas() * portal.get_rect()
			var opening := Rect2(bounds.position + bounds.size * Vector2(.29,.33),
				bounds.size * Vector2(.42,.66))
			if card.get_global_rect().intersects(opening): return fail("Vitals obscure portal at "+str(n))
		print("CARD ", n, " ", card.get_global_rect())
	if world.get_meta("surface_cell") != end: return fail("Wrong entrance sector")
	# A sector change can reapply the gameplay zoom. Explicitly test the
	# distant composition on the same marker before switching to close-up.
	camera.zoom = Vector2.ONE*.66
	await tick(10)
	await capture("panorama")
	if not hint_clear(main, world): return fail("Entrance hint overlaps arch in panorama")
	camera.zoom = Vector2.ONE*1.5
	await tick(12)
	await capture("mouth")
	if not hint_clear(main, world): return fail("Entrance hint overlaps arch in mouth")
	for id in ["dragon_bones","dragon_hoard","dragon_eggs"]:
		var relic := world.get_node_or_null(id) as Sprite2D
		if not relic: return fail("Absent "+id)
		print(id, " ", relic.position-origin)
	if OS.has_environment("TOWN_CAPTURE"):
		var hud = main.find_child("GameUI",true,false)
		hud.hide()
		await tick(2)
		await capture("portrait")
		hud.show()
	if main.call("FootstepSurface") != "Stone": return fail("Expected stone at lair threshold")
	await key(KEY_M)
	await capture("map")
	panel = main.find_child("PlayerWorldMap",true,false)
	if not panel or not panel.find_child("Icon_dragon_lair",true,false): return fail("No discovered lair icon")
	var icon = panel.find_child("Icon_dragon_lair",true,false) as TextureRect
	var expected = {"Vault":"lair_vault_icon.svg","Geode":"lair_geode_icon.svg","Caldera":"dragon_map_icon.png"}
	if not icon.texture.resource_path.ends_with(expected[str(cave.get_meta("lair_form"))]):
		return fail("Lair silhouette does not match the chart")
	await key(KEY_M)
	await key(KEY_N)
	await key(KEY_N)
	await tick(150)
	await capture("night")
	await tick(21)
	await capture("pulse")
	if not await steer(player, origin+Vector2(224,272)): return fail("Blocked landing")
	if not await steer(player, origin+Vector2(224,261)): return fail("Blocked return to stairs")
	await tick(8)
	await capture("landing")
	print("FORM ",cave.get_meta("lair_form"))
	var arch = world.get_node("LairArch")
	await key(KEY_E)
	if arch.material.get_shader_parameter("echo")<.8: return fail("No lair response")
	await tick(22)
	await capture("echo")
	await tick(85)
	if arch.material.get_shader_parameter("echo")>.01: return fail("Lingering lair response")
	camera.zoom=Vector2.ONE*.66
	route.reverse()
	route.append(start)
	for n in route.size():
		if not await steer(player,route[n]): return fail("Return blocked at " + str(n))
		await tick(4)
		await capture("back"+str(n))
	if world.get_meta("surface_cell") == end: return fail("Still in lair")
	player.position = origin + Vector2(220,100)
	camera.zoom = Vector2.ONE*1.5
	await tick(18)
	await capture("rear")
	print("PASS branch, mouth and return ",end)
	main.queue_free()
	await tick(28)
	quit()

func hint_clear(main: Node, world: Node) -> bool:
	var prompt = main.find_child("Prompt", true, false) as Control
	var arch = world.get_node("LairArch") as Sprite2D
	return prompt.is_visible_in_tree() and not prompt.get_global_rect().intersects(
		arch.get_global_transform_with_canvas() * arch.get_rect())
