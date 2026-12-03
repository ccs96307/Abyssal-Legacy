extends SceneTree

# Real display required. Render the walk materials at native size, with
# gutters so an expanded crown or lantern halo cannot bleed into a neighbor.
const CASES = [["linden", 0], ["cherry", 0], ["flowers", 1], ["stall", 2], ["lamp", 3], ["basin", 4]]

func _initialize():
	run.call_deferred()

func run():
	if DisplayServer.get_name() == "headless":
		push_error("Use a real rendering driver for pixel checks")
		quit(1)
		return
	var view := SubViewport.new()
	view.size = Vector2i(656, 154)
	view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(view)
	var backdrop := ColorRect.new()
	backdrop.color = Color("#29374a")
	backdrop.size = view.size
	view.add_child(backdrop)
	var x := 10
	var rects: Array[Rect2i] = []
	for c in CASES:
		var sprite := Sprite2D.new()
		sprite.centered = false
		sprite.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
		sprite.texture = load("res://Assets/Art/ProceduralTown/Modular/civic_%s.png" % c[0])
		var effect := ShaderMaterial.new()
		effect.shader = load("res://World/TownFountainWater.gdshader" if c[1] == 4 else "res://World/TownBreeze.gdshader")
		if c[1] != 4:
			effect.set_shader_parameter("kind", c[1])
		sprite.material = effect
		if c[1] != 4:
			sprite.set_instance_shader_parameter("phase", x * 0.012)
		var size := Vector2i(sprite.texture.get_size())
		sprite.position = Vector2(x, 143 - size.y)
		rects.append(Rect2i(Vector2i(sprite.position), size))
		view.add_child(sprite)
		x += size.x + 32
	var output := OS.get_environment("TOWN_MOTION_FRAMES")
	var first: Image
	var moved := {}
	for frame in range(120):
		await RenderingServer.frame_post_draw
		var image := view.get_texture().get_image()
		if not output.is_empty():
			image.save_png(output.path_join("%03d.png" % frame))
		if frame == 0:
			first = image
		elif frame % 11 == 0:
			for i in range(rects.size()):
				var full := rects[i]
				var base := Rect2i(full.position.x, full.end.y - 5, full.size.x, 5)
				if image.get_region(base).get_data() != first.get_region(base).get_data():
					push_error("%s lost its fixed base" % CASES[i][0])
					quit(1)
					return
				if image.get_region(full).get_data() != first.get_region(full).get_data():
					moved[CASES[i][0]] = true
	print("Animated with stable bases ", moved.keys())
	quit(0 if moved.size() == CASES.size() else 1)
