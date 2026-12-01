extends SceneTree

const Atmosphere = preload("res://Art/CampAtmosphere.gd")

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var root := Node2D.new()
	root.name = "CampAtmosphereSmokeRoot"
	get_root().add_child(root)
	var atmosphere = Atmosphere.new()
	root.add_child(atmosphere)
	var prop := Sprite2D.new()
	prop.name = "FlowerPivot"
	prop.rotation = 0.1
	root.add_child(prop)
	var ground := Sprite2D.new()
	ground.name = "Meadow"
	ground.material = CanvasItemMaterial.new()
	root.add_child(ground)
	var original_material = ground.material
	var original_prop_material = prop.material
	atmosphere.register_prop(prop, "flowers", 1.0)
	var flag := Sprite2D.new()
	var fire := Sprite2D.new()
	root.add_child(flag)
	root.add_child(fire)
	atmosphere.register_prop(flag, "banner", 1.0)
	atmosphere.register_prop(fire, "fire", 1.0)
	atmosphere.register_dapple(ground, 0.5)
	if ground.material == original_material or prop.material == original_prop_material:
		quit(1)
		return
	atmosphere.add_canopy_shadow(Vector2(100.0, 80.0), Vector2(70.0, 50.0))
	await create_timer(1.0).timeout
	if is_equal_approx((prop.material as ShaderMaterial).get_shader_parameter("time_seconds"), 0.0):
		push_error("Registered flower did not receive continuous shader animation")
		quit(1)
		return
	var flag_shader := flag.material as ShaderMaterial
	var fire_shader := fire.material as ShaderMaterial
	if not is_equal_approx(float(flag_shader.get_shader_parameter("motion_rate")), 3.0) \
		or not is_equal_approx(float(fire_shader.get_shader_parameter("flame_time")), atmosphere.elapsed / 9.0):
		push_error("Banner or flame speed was not registered on the camp clock")
		quit(1)
		return
	atmosphere.clear_props()
	if not is_equal_approx(prop.rotation, 0.1) or ground.material != original_material or prop.material != original_prop_material:
		push_error("Camp atmosphere cleanup did not restore registration-time state")
		quit(1)
		return
	print("Camp atmosphere registration, threefold banner speed, fire time and cleanup smoke passed")
	quit(0)
