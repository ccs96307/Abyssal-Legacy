extends SceneTree

# Seed, landward end, berth and street anchor in unprojected town pixels.
const PIERS := {
	"town-lumenwatch@852227": [852227, Vector2(380, 336), Vector2(208, 336), Vector2(400, 336)],
	"frontier-36@446593": [446593, Vector2(240, 596), Vector2(240, 768), Vector2(240, 528)],
	"town-willowstead@330059": [330059, Vector2(96, 1876), Vector2(96, 2048), Vector2(96, 1440)],
	"frontier-37@217967": [217967, Vector2(1144, 931), Vector2(1224, 931), Vector2(1144, 931)],
	"town-stonehearth@224779": [224779, Vector2(268, 397), Vector2(168, 397), Vector2(336, 379)],
	"town-lumenwatch@273643": [273643, Vector2(864, 1454), Vector2(864, 1586), Vector2(864, 1472)],
	"town-lumenwatch@99301": [99301, Vector2(374, 1090), Vector2(202, 1090), Vector2(410, 1090)],
	"town-lumenwatch@57283": [57283, Vector2(166, 400), Vector2(10, 400), Vector2(250, 400)],
	"town-lumenwatch@33989": [33989, Vector2(380, 384), Vector2(208, 384), Vector2(384, 384)],
	"town-ashcross@33989": [33989, Vector2(1172, 64), Vector2(1280, 64), Vector2(1056, 64)],
	"frontier-01@33989": [33989, Vector2(832, 1422), Vector2(832, 1522), Vector2(832, 1408)],
	"town-ashcross": [67491, Vector2(1508, 192), Vector2(1648, 192), Vector2(1152, 192)],
	"town-firford@67491": [67491, Vector2(64, 814), Vector2(64, 914), Vector2(64, 800)],
	"town-reedhaven": [19371, Vector2(735, 173), Vector2(735, 41), Vector2(735, 225)],
	"frontier-05": [19371, Vector2(64, 1550), Vector2(64, 1714), Vector2(64, 1504)],
	"frontier-11": [19371, Vector2(1344, 1024), Vector2(1264, 1024), Vector2(1344, 1024)],
	"frontier-27": [19371, Vector2(320, 1460), Vector2(320, 1584), Vector2(320, 1120)],
	"town-firford": [917, Vector2(444, 64), Vector2(272, 64), Vector2(768, 64)],
	"frontier-32": [917, Vector2(818, 992), Vector2(818, 1096), Vector2(800, 992)],
	"town-lumenwatch": [45271, Vector2(400, 490), Vector2(284, 490), Vector2(436, 490)],
	"town-saltreach": [45271, Vector2(1056, 1184), Vector2(976, 1184), Vector2(1056, 1184)],
}

func _initialize(): run.call_deferred()

func tick(n: int) -> void:
	for i in n: await process_frame

func key(code: Key, shift := false) -> void:
	for down in [true, false]:
		var e := InputEventKey.new()
		e.keycode = code
		e.physical_keycode = code
		e.shift_pressed = shift
		e.pressed = down
		Input.parse_input_event(e)
		await tick(4)

func fail(s: String) -> void:
	push_error(s)
	quit(1)

func capture(label: String) -> void:
	var dir := OS.get_environment("PIER_CAPTURE")
	if dir.is_empty() or DisplayServer.get_name() == "headless": return
	DirAccess.make_dir_recursive_absolute(dir)
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(dir.path_join(label + ".png"))

func walk(player: CharacterBody2D, target: Vector2, action: String) -> bool:
	var axis := player.global_position.direction_to(target)
	Input.action_press(action)
	for i in 110:
		await tick(1)
		if (target - player.global_position).dot(axis) <= 3: break
	Input.action_release(action)
	await tick(3)
	print(action, " target=",target," reached=",player.global_position)
	return player.global_position.distance_to(target) < 12

# Read back the street texture. A collision probe alone can walk over a gap.
func continuous(world: Node, from: Vector2, to: Vector2) -> bool:
	var images := {}
	var steps := ceili(from.distance_to(to))
	for i in steps + 1:
		var point := from.lerp(to, float(i) / maxi(steps, 1))
		var found := false
		for node in world.get_children():
			if not str(node.name).begins_with("OverworldRegion_"): continue
			var sprite := node.get_node_or_null("TownStreet") as Sprite2D
			if not sprite: continue
			var pixel := Vector2i(sprite.to_local(point).floor())
			if not Rect2i(Vector2i.ZERO,Vector2i(sprite.texture.get_size())).has_point(pixel): continue
			if not images.has(sprite): images[sprite] = sprite.texture.get_image()
			found = images[sprite].get_pixelv(pixel).a > .9
			break
		if not found:
			print("Missing street at ",point)
			return false
	return true

func run() -> void:
	var id := OS.get_environment("PIER_TOWN")
	if id.is_empty(): id = "frontier-05"
	var fixture: Array = PIERS[id]
	id = id.get_slice("@", 0)
	var main = load("res://Scenes/Main.tscn").instantiate()
	main.WorldSeed = fixture[0]
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/pier-campaign-%d/save.json" % OS.get_process_id())
	root.add_child(main)
	await tick(6)
	main.StartNewWorld("Pier survey")
	await tick(8)
	var world = main.get_node("World")
	var player = world.get_node("Player")
	var camera = player.get_node("Camera2D")
	for visit in 2:
		if not main.VisitCampaignTown(id): return fail("Cannot visit " + id)
		await tick(12)
		var town: Node2D = world.get_node("WorldTown_" + id)
		var axis: Vector2 = fixture[1].direction_to(fixture[2])
		var scale := Vector2(960.0 / 832, .8)
		var start: Vector2 = town.global_position + fixture[1] * scale - axis * 34
		var tip: Vector2 = town.global_position + fixture[2] * scale - axis * 21
		player.global_position = start
		# Measure the route in isolation. Live raids apply knockback while capturing.
		for enemy in world.get_children():
			if enemy.scene_file_path == "res://Scenes/CombatEnemy.tscn":
				enemy.process_mode = Node.PROCESS_MODE_DISABLED
				enemy.hide()
		await tick(30)
		if player.global_position.distance_to(start) > 6: return fail("Blocked pier approach")
		var action := "move_right" if axis.x > 0 else "move_left" if axis.x < 0 else "move_down" if axis.y > 0 else "move_up"
		var reverse := "move_left" if axis.x > 0 else "move_right" if axis.x < 0 else "move_up" if axis.y > 0 else "move_down"
		var approach: Vector2 = town.global_position + fixture[3] * scale
		if player.test_move(Transform2D(0,approach),start-approach):
			return fail("Road to pier blocked " + id)
		var reached: bool = await walk(player, tip, action)
		await tick(290)
		camera.zoom = Vector2.ONE
		await tick(4)
		await capture("day" if not visit else "return")
		if not reached: return fail("Blocked pier " + id)
		if main.call("FootstepSurface") != "Wood": return fail("Wrong step material at berth " + id)
		var sector: Vector2i = world.get_meta("surface_cell")
		var chunk = world.get_node("OverworldRegion_%d_%d" % [sector.x,sector.y])
		if fixture[0] == 917 and id == "town-firford":
			# Reject abrupt changes of slope inside the visible surf band.
			var tip_origin: Vector2 = chunk.global_position + Vector2(-340, -140)
			var samples := 0
			var bend := 0.0
			for x in range(-110, 111, 4):
				for y in range(-110, 111, 4):
					var p := tip_origin + Vector2(x, y)
					var h: float = chunk.OceanCoverageAt(p)
					if h < .32 or h > .68: continue
					samples += 1
					for step in [Vector2(4, 0), Vector2(0, 4)]:
						bend = maxf(bend, absf(chunk.OceanCoverageAt(p + step)
							+ chunk.OceanCoverageAt(p - step) - 2*h))
			print("Surf samples ", samples, " peak bend ", bend)
			if samples < 100 or bend > .003: return fail("Sharp coastal junction")
		var berth: Vector2 = tip + axis * 14
		if max(chunk.OceanCoverageAt(berth),chunk.LakeCoverageAt(berth),chunk.RiverCoverageAt(berth)) < .50:
			return fail("Dry berth " + id)
		var outside: Vector2 = tip + axis * 39
		if max(chunk.OceanCoverageAt(outside),chunk.LakeCoverageAt(outside),chunk.RiverCoverageAt(outside)) >= .55:
			if not player.test_move(player.global_transform,outside-player.global_position):
				return fail("Can walk into water beyond " + id)
		if not visit:
			if not continuous(world,approach,start + axis * 34): return fail("Visible break in pier approach " + id)
			await tick(15)
			await capture("wind")
			var t := Time.get_ticks_msec()
			await tick(120)
			print("120 frames ms ",Time.get_ticks_msec()-t," sector ",world.get_meta("surface_cell"))
			camera.zoom = Vector2.ONE * .58
			await tick(4)
			await capture("zoom")
			await key(KEY_M)
			await capture("map")
			await key(KEY_M)
		else:
			await key(KEY_N)
			await key(KEY_N)
			await tick(150)
			await capture("night")
			var lantern := town.get_node_or_null("PierLight_0") as PointLight2D
			if not lantern or not lantern.visible or lantern.energy <= 0: return fail("Unlit pier " + id)
		if not await walk(player, start, reverse):
			return fail("Blocked pier return " + id)
		await key(KEY_F6, true)
		await tick(20)
		# A town near spawn can remain streamed at camp. Tour until it retires.
		for hop in 6:
			if not world.get_node_or_null("WorldTown_" + id): break
			await key(KEY_F6)
		if world.get_node_or_null("WorldTown_" + id): return fail("Town never unloaded")
	main.queue_free()
	# Render tests run faster than real time. Give the audio driver time
	# to release any playing buffers after the scene exits.
	await tick(10)
	OS.delay_msec(125)
	print("PASS pier ",id)
	quit()
