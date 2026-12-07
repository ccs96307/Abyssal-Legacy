extends "res://tests/town_bridge_walk.gd"

# An opaque fountain once hid the whole player. Measure actual pixels on
# the face with the water running, with and without the actor. The clear
# view of that same pose gives the control for time of day and zoom.
func sample(player, source, visible_player: bool, visible_prop: bool, box: Rect2i) -> Image:
	player.modulate.a = 1.0 if visible_player else 0.0
	source.visible = visible_prop
	await RenderingServer.frame_post_draw
	return root.get_texture().get_image().get_region(box)

func contrast(a: Image, b: Image) -> float:
	var total := 0.0
	for y in a.get_height():
		for x in a.get_width():
			var d := a.get_pixel(x,y) - b.get_pixel(x,y)
			total += absf(d.r) + absf(d.g) + absf(d.b)
	return total

# Freeze a real inverted roll cel so all four reads share the same pose.
# A standing head mask leaves a grass hole and hides the rolling body.
func check_roll(world) -> bool:
	var player = world.get_node("Player")
	var tent = world.get_node("RidgeTent")
	player.position = tent.position - Vector2(67,33)
	await tick(12)
	Input.action_press("move_right")
	Input.action_press("dodge")
	await physics_frame
	await physics_frame
	Input.action_release("move_right")
	Input.action_release("dodge")
	await tick(7)
	if not player.IsDodging: return false
	await RenderingServer.frame_post_draw
	paused = true
	var screen: Transform2D = root.get_final_transform() * player.get_global_transform_with_canvas()
	var box := Rect2i(screen * Rect2(-22,-43,44,46))
	var behind := await sample(player,tent,true,true,box)
	var obscured := await sample(player,tent,false,true,box)
	var ground := await sample(player,tent,false,false,box)
	var clear := await sample(player,tent,true,false,box)
	tent.show()
	paused = false
	await tick(30)
	var base := contrast(ground, clear)
	var ratio := contrast(behind, obscured) / maxf(base,1.0)
	print("Roll contrast ",ratio)
	return base > 100 and ratio > 0.57 and ratio < 0.75

func run():
	if DisplayServer.get_name() == "headless": return fail("Visibility needs a graphics context")
	var main = load("res://Scenes/Main.tscn").instantiate()
	main.WorldSeed = 19371
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/town-reveal-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await tick(6)
	main.StartNewWorld("Visibility")
	await tick(8)
	if not await check_roll(main.get_node("World")): return fail("Roll must stay visible through foreground canvas")
	if not main.VisitCampaignTown("town-ashcross"): return fail("Town missing")
	await tick(16)
	var player = main.get_node("World/Player")
	var camera = player.get_node("Camera2D")
	var basin: Sprite2D
	for sprite in main.get_node("World/WorldTown_town-ashcross").find_children("*","Sprite2D",true,false):
		if sprite.material is ShaderMaterial and sprite.material.shader.resource_path.ends_with("TownFountainWater.gdshader"):
			basin = sprite
			break
	if not basin: return fail("No fountain")
	var footprint := basin.global_transform * basin.get_rect()
	var rear := Vector2(footprint.get_center().x, footprint.position.y + 70)
	player.global_position = rear - Vector2(62,0)
	await tick(16)
	var zoom: Vector2 = camera.zoom
	for i in 2:
		if i:
			await key(KEY_N)
			await key(KEY_N)
			await tick(185)
			camera.zoom = zoom * .5
		if not await steer(player, rear): return fail("Blocked basin approach")
		await tick(12)
		await capture("rear%d" % i)
		var screen: Transform2D = root.get_final_transform() * player.get_global_transform_with_canvas()
		var box := Rect2i(screen * Rect2(-6,-41,12,13))
		var behind := await sample(player,basin,true,true,box)
		var obscured := await sample(player,basin,false,true,box)
		var ground := await sample(player,basin,false,false,box)
		var clear := await sample(player,basin,true,false,box)
		basin.show()
		var base := contrast(ground,clear)
		var ratio := contrast(behind,obscured)/maxf(base,1.0)
		print("Head contrast ",ratio," at ",player.global_position," box ",box)
		if base < 10 or ratio < .72: return fail("Head disappears behind fountain")
		if not await steer(player, rear + Vector2(62,0)): return fail("Blocked basin departure")
	main.queue_free()
	await tick(16)
	print("PASS: tent roll, live fountain crossing and daylight/night head contrast")
	quit()
