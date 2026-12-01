extends SceneTree
## GPU-backed composition check for the camp motion shaders. Saves a frame to /tmp.

const Atmosphere = preload("res://Art/CampAtmosphere.gd")

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	Engine.max_fps = 60
	var world := Node2D.new()
	get_root().add_child(world)
	var ground := Sprite2D.new()
	ground.texture = load("res://Assets/Art/SunlitCamp/Ground/Ridge.png")
	ground.position = Vector2(480, 270)
	ground.z_index = -5
	world.add_child(ground)
	var atmosphere = Atmosphere.new()
	world.add_child(atmosphere)
	atmosphere.register_dapple(ground, 0.75)
	atmosphere.add_canopy_shadow(Vector2(690, 155), Vector2(190, 120), 0.9)
	_register_sprite(world, atmosphere, "Tree/tree.png", Vector2(680, 150), "tree")
	_register_sprite(world, atmosphere, "Tent/tent.png", Vector2(385, 325), "tent")
	_register_sprite(world, atmosphere, "Pennant/pennant.png", Vector2(520, 270), "banner")
	_register_sprite(world, atmosphere, "Flowers/flowers.png", Vector2(590, 370), "flowers")
	_register_sprite(world, atmosphere, "Firepit/firepit.png", Vector2(445, 405), "fire")
	_register_sprite(world, atmosphere, "Clothesline.png", Vector2(780, 360), "clothesline")
	await create_timer(1.0).timeout
	get_root().get_texture().get_image().save_png("/tmp/camp-atmosphere.png")
	print("Saved GPU composition frame to /tmp/camp-atmosphere.png")
	quit()

func _register_sprite(world: Node2D, atmosphere: Node, resource_path: String, at: Vector2, category: String) -> void:
	var sprite := Sprite2D.new()
	sprite.texture = load("res://Assets/Art/SunlitCamp/%s" % resource_path)
	sprite.position = at
	world.add_child(sprite)
	atmosphere.register_prop(sprite, category)
