extends SceneTree

var capture_dir := OS.get_environment("ABYSSAL_ENEMY_CAPTURES")
var lab: Node
var hall: Node

func _initialize() -> void:
	call_deferred("_run")

func require(condition: bool, message: String) -> bool:
	if condition: return true
	push_error(message)
	quit(1)
	return false

func frames(count: int) -> void:
	for i in count: await physics_frame

func shot(name: String) -> void:
	if capture_dir.is_empty() or DisplayServer.get_name() == "headless": return
	DirAccess.make_dir_recursive_absolute(capture_dir)
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(capture_dir.path_join(name + ".png"))

func report_scale(label: String, foe: Node, hero: Node) -> bool:
	var sprite := foe.get_node("CreatureSprite") as AnimatedSprite2D
	var animator := foe.get_node("CreatureAnimator") as CreatureAnimationComponent
	var hero_animator := hero.get_node("RpgMakerCharacterAnimator") as RpgMakerCharacterAnimator
	hero_animator.SetAppearanceStyle("original")
	var frame := sprite.sprite_frames.get_frame_texture("idle_south", 0) as AtlasTexture
	if not require(frame != null, label + " has no idle frame for scale inspection"): return false
	var image := frame.get_image()
	var used := image.get_used_rect()
	var density: float = animator.TexturePixelsPerUnit
	var logical_opaque_origin := (frame.margin.position + Vector2(used.position)) / density
	var logical_opaque_size := Vector2(used.size) / density
	var logical_bounds := Rect2(logical_opaque_origin, logical_opaque_size)
	var rendered := Vector2(used.size) * sprite.scale
	var rendered_foot_offset := sprite.offset.y * sprite.scale.y
	var hero_scale: float = hero_animator.NativeScale
	print("GOBLIN_SCALE ", label, " source_cell=", animator.CellSize,
		" density=", density, " logical_cell=", Vector2(animator.CellSize) / density,
		" atlas_region=", frame.region, " virtual_margin=", frame.margin,
		" idle_opaque_rect=", logical_bounds, " idle_rendered_bbox=", rendered,
		" sprite_foot_offset=", rendered_foot_offset,
		" hero_native_scale=", hero_scale, " scale_ratio=", sprite.scale.x * density / hero_scale)
	return require(density > 1.0 and (Vector2(animator.CellSize) / density).is_equal_approx(Vector2(128, 128))
		and (sprite.scale * density).is_equal_approx(Vector2.ONE * hero_scale)
		and logical_bounds.position.x >= 0 and logical_bounds.position.y >= 0
		and logical_bounds.end.x <= 128 and logical_bounds.end.y <= 128
		and absf(rendered.x) <= 128 and absf(rendered.y) <= 128
		and is_equal_approx(rendered_foot_offset, -48.0)
		and sprite.texture_filter == CanvasItem.TEXTURE_FILTER_NEAREST_WITH_MIPMAPS,
		label + " idle frame lost its source density, foot line or measured world scale")

func enter_door(id: String) -> Node2D:
	var door: Node2D = hall.get_node("WorkshopDoor_" + id)
	hall.get_node("Player").global_position = door.global_position + Vector2(0, 26)
	lab.InteractNearest()
	await frames(21)
	return hall.get_node_or_null("WorkshopEnemy-" + id)

func leave_arena() -> void:
	var seal: Node2D = hall.get_node("WorkshopArenaExit")
	hall.get_node("Player").global_position = seal.global_position + Vector2(0, 26)
	lab.InteractNearest()
	await frames(5)

func watch_contact(foe: Node, sprite: AnimatedSprite2D) -> Dictionary:
	var cast := {"frame": -1, "direction": Vector2.ZERO, "kind": ""}
	foe.connect("AttackCommitted", func(direction: Vector2, kind: String):
		if cast.frame >= 0: return
		cast.frame = sprite.frame
		cast.direction = direction
		cast.kind = kind)
	return cast

func wait_for_contact(cast: Dictionary) -> bool:
	for tick in 76:
		await physics_frame
		if cast.frame >= 0: return true
	return false

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var bridge := main.get_node("PersistenceBridge")
	bridge.SaveOnExit = false
	bridge.RestoreOnReady = false
	bridge.SetSavePathOverride(ProjectSettings.globalize_path("user://abyssal-enemy-redraw-%s/world.json" % OS.get_process_id()))
	root.add_child(main)
	await process_frame
	var ui := main.get_node("GameUI/UIRoot")
	ui.get_node("SettingsGear").pressed.emit()
	await process_frame
	ui.find_child("EnterWorkshop", true, false).pressed.emit()
	await frames(4)
	lab = main.get_node("WorkshopSession")
	hall = lab.get_node("World")
	var warrior := await enter_door("skeleton_warrior")
	if not require(warrior != null, "Skeleton workshop door failed"): return
	var hero: Node2D = hall.get_node("Player")
	var hero_animator := hero.get_node("RpgMakerCharacterAnimator") as RpgMakerCharacterAnimator
	var steel: AnimatedSprite2D = warrior.get_node("CreatureSprite")
	if not require((steel.scale * warrior.get_node("CreatureAnimator").TexturePixelsPerUnit).is_equal_approx(Vector2.ONE * hero_animator.NativeScale)
		and is_equal_approx(steel.offset.y * steel.scale.y, -48.0),
		"Skeleton and LPC adventurer do not share rendered pitch and the registered ground line"): return
	var frame_art := steel.sprite_frames.get_frame_texture("idle_south", 0) as AtlasTexture
	var rendered_height := frame_art.region.size.y * steel.scale.y
	if not require(rendered_height >= 70 and rendered_height <= 82, "Skeleton's rendered height is outside the protagonist family"): return

	hero.global_position = warrior.global_position + Vector2(0, 75)
	await frames(4)
	var hero_health := hero.get_node("Health")
	var health_before: float = hero_health.CurrentHealth
	var old_x := warrior.global_position.x
	hero.global_position = warrior.global_position + Vector2(warrior.NoticeRange + 46, 0)
	await frames(18)
	if not require(warrior.IsAlerted and warrior.global_position.x > old_x + 7,
		"The acquired skeleton stopped chasing beyond its initial detection range"): return

	hero.global_position = warrior.global_position + Vector2(32, 0)
	var contact_position := hero.global_position
	var melee := watch_contact(warrior, steel)
	if not require(await wait_for_contact(melee) and melee.frame == 4 and melee.kind == "sweeping_strike",
		"The skeleton released its sword on the wrong contact cel"): return
	await shot("skeleton-sword-contact")
	await frames(8)
	if not require(hero_health.CurrentHealth < health_before and hero.global_position.x > contact_position.x + 3,
		"The sword hit failed to apply damage and a small physical recoil"): return
	await leave_arena()

	var archer := await enter_door("goblin_archer")
	if not require(archer != null, "Goblin archer workshop door failed"): return
	hero = hall.get_node("Player")
	hero_health = hero.get_node("Health")
	hero.global_position = archer.global_position + Vector2(90, 0)
	health_before = hero_health.CurrentHealth
	var bow := watch_contact(archer, archer.get_node("CreatureSprite"))
	if not report_scale("goblin_archer", archer, hero): return
	await shot("baseline-archer-idle-with-hero")
	if not require(await wait_for_contact(bow) and bow.frame == 2 and bow.kind == "ranged_bolt",
		"The archer released on the wrong bow cel"): return
	var arrow := hall.get_node_or_null("EnemyBolt")
	if not require(arrow != null and arrow.Direction.x > .95 and arrow.ArrowTexturePath.ends_with("/arrow.png")
		and ResourceLoader.exists(arrow.ArrowTexturePath) and hero_health.CurrentHealth == health_before,
		"The arrow was missing, crossed an unrelated direction, or dealt instant damage"): return
	await frames(15)
	await shot("goblin-arrow-flight")
	await frames(42)
	if not require(hero_health.CurrentHealth < health_before, "The physical arrow passed through its target"): return
	await leave_arena()

	var captain := await enter_door("goblin_captain")
	if not require(captain != null, "Goblin captain workshop door failed"): return
	hero = hall.get_node("Player")
	hero.global_position = captain.global_position + Vector2(0, 75)
	if not report_scale("goblin_captain", captain, hero): return
	await shot("baseline-captain-idle-with-hero")
	await leave_arena()

	var rush := await enter_door("goblin_rush")
	if not require(rush != null, "Goblin rush door failed"): return
	hero = hall.get_node("Player")
	hero_health = hero.get_node("Health")
	hero.global_position = rush.global_position + Vector2(70, 0)
	health_before = hero_health.CurrentHealth
	var before_charge := rush.global_position
	if not report_scale("goblin_captain-rush", rush, hero): return
	await shot("baseline-captain-rush-ready-with-hero")
	var charge := watch_contact(rush, rush.get_node("CreatureSprite"))
	if not require(await wait_for_contact(charge) and charge.frame == 1 and charge.kind == "charge_line"
		and hero_health.CurrentHealth == health_before, "The charge dealt damage before its body started moving"): return
	await frames(4)
	if not require(rush.IsCharging and rush.global_position.x > before_charge.x + 8,
		"The charge did not retain the braced pose during physical travel"): return
	await shot("goblin-shoulder-charge")
	await frames(26)
	if not require(rush.global_position.x > before_charge.x + 36 and hero_health.CurrentHealth < health_before,
		"The charge skidded short or did not hit on body contact"): return

	print("PASS: native LPC scale and foot line, persistent pursuit, exact sword/bow/charge cels, physical arrow flight and impact, melee recoil, and moving charge contact")
	quit(0)
