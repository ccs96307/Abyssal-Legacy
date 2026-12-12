extends SceneTree

## Runtime coverage for the four cast sheets through their real Main projections.
## Every Main has an isolated /tmp save path; captures preserve the live viewport.

const MAIN_SCENE := "res://Scenes/Main.tscn"
const OUTPUTS := {
	"camp": "abyssal-cast-camp.png",
	"survivor": "abyssal-cast-floor-2-survivor.png",
	"mara": "abyssal-cast-floor-3-mara.png",
}
const EXPECTED := {
	"keeper": "res://Assets/Art/CharactersRpgMaker/ilyra_lpc_idle.png",
	"mara": "res://Assets/Art/CharactersRpgMaker/mara_lpc_idle.png",
	"survivor": "res://Assets/Art/CharactersRpgMaker/survivor_lpc_idle.png",
	"legacy": "res://Assets/Art/SwordReference/lpc_idle.png",
	"merchant": "res://Assets/Art/CharactersRpgMaker/merchant_lpc_idle.png",
}
const IDLE_DIRS := [
	{"name": "down", "row": 0, "offset": Vector2(0, 24)},
	{"name": "left", "row": 1, "offset": Vector2(-24, 0)},
	{"name": "right", "row": 2, "offset": Vector2(24, 0)},
	{"name": "up", "row": 3, "offset": Vector2(0, -24)},
]
var _capture_dir := ""
var _run_id := ""

func _initialize() -> void:
	call_deferred("_run")

func _require(condition: bool, message: String) -> bool:
	if condition:
		return true
	push_error(message)
	return false

func _new_main(tag: String) -> Node:
	var scene := load(MAIN_SCENE) as PackedScene
	if scene == null:
		return null
	var main: Node = scene.instantiate()
	main.WorldSeed = 803172
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(ProjectSettings.globalize_path("user://abyssal-cast-smoke-%s/%s/world.json" % [_run_id, tag]))
	root.add_child(main)
	await process_frame
	return main

func _close_main(main: Node) -> void:
	if is_instance_valid(main):
		main.queue_free()
		await process_frame

func _capture(main: Node, output_path: String) -> bool:
	if _capture_dir.is_empty():
		return true
	var camera := main.get_node("World/Player/Camera2D") as Camera2D
	camera.reset_smoothing()
	camera.force_update_scroll()
	for frame in range(3):
		await process_frame
	var target := main.get_viewport().get_texture()
	if not _require(target != null, "Capture requested, but the active renderer has no viewport texture: " + output_path):
		return false
	var image: Image = target.get_image()
	if not _require(not image.is_empty() and image.get_width() >= 960 and image.get_height() >= 540,
		"Live viewport capture is empty or below the normal project viewport size: " + output_path):
		return false
	var full_path := _capture_dir.path_join(output_path)
	DirAccess.make_dir_recursive_absolute(_capture_dir)
	var error := image.save_png(full_path)
	return _require(error == OK, "Could not save live capture %s: %s" % [full_path, error_string(error)])

func _floor_fixture(main: Node, floor: int) -> void:
	var snapshot: Dictionary = main.CaptureSnapshot()
	snapshot["floor"] = floor
	snapshot["highest_floor"] = maxi(3, floor)
	snapshot["player_position"] = Vector2(248, 408)
	var floors: Dictionary = snapshot["floors"]
	floors[str(floor)] = {"objective": 0, "stable": false, "generation": 0,
		"boss_defeated": false, "altars": [], "explored": []}
	snapshot["floors"] = floors
	main.RestoreSnapshot(snapshot)
	await process_frame
	await process_frame
	var player: Node2D = main.get_node("World/Player")
	var dungeon: Node = main.get_node("World/DungeonWorld")
	player.global_position = dungeon.GetSpawnPosition()
	await process_frame

func _same_stature(actor: Rect2i, hero: Rect2i) -> bool:
	# Headwear, hair, shoulder silhouettes and carried tools may extend the cel.
	# Keep the foot line exact and bound the body scale without requiring identical
	# full-cel outlines from distinct professions and named cast members.
	return actor.end.y == hero.end.y \
		and actor.size.y >= hero.size.y - 8 \
		and actor.size.y <= hero.size.y + 20 \
		and actor.size.x >= hero.size.x - 12 \
		and actor.size.x <= hero.size.x + 22 \
		and absf(actor.get_center().x - hero.get_center().x) <= 8

func _distinct_faces() -> bool:
	# Sample inside the front-facing brow, eyes and cheeks rather than the
	# surrounding hair or outfit.
	var face_region := Rect2i(57, 58, 14, 7)
	var seen: Array[PackedByteArray] = []
	for identity in EXPECTED:
		var texture := load(EXPECTED[identity]) as Texture2D
		var face := texture.get_image().get_region(face_region).get_data()
		if not _require(not seen.has(face), "Duplicated facial pixels on the live cast: " + identity):
			return false
		seen.append(face)
	return true

func _actor_body(main: Node, visual_path: NodePath, sheet_path: String) -> Sprite2D:
	var visual := main.get_node_or_null(visual_path) as Node2D
	if not _require(visual != null, "Missing runtime HumanNpcVisual at %s" % visual_path):
		return null
	var body := visual.get_node_or_null("Body") as Sprite2D
	if not _require(body != null, "HumanNpcVisual has no Sprite2D Body: %s" % visual_path):
		return null
	if not _require(body.texture != null and body.texture.resource_path == sheet_path,
		"Wrong live sheet at %s: %s" % [visual_path, body.texture.resource_path if body.texture else "null"]):
		return null
	if not _require(body.texture.get_size() == Vector2(256, 512)
			and body.hframes == 2 and body.vframes == 4,
		"Human idle sheet must use 128-pixel cells, two idle columns and four facings: " + sheet_path):
		return null
	if not _require(body.texture_filter == CanvasItem.TEXTURE_FILTER_NEAREST,
		"Human NPC sprite is not using nearest-neighbor filtering: " + sheet_path):
		return null
	if sheet_path != EXPECTED.legacy:
		var source := Image.load_from_file(ProjectSettings.globalize_path(sheet_path))
		var imported := body.texture.get_image()
		if not _require(source != null and source.get_size() == imported.get_size(),
			"Named human atlas was resized during import: " + sheet_path):
			return null
		source.convert(Image.FORMAT_RGBA8)
		imported.convert(Image.FORMAT_RGBA8)
		if not _require(source.get_data() == imported.get_data(),
			"Named human atlas pixels changed during import: " + sheet_path):
			return null
	var player: Node2D = main.get_node("World/Player")
	var hero_anim = player.get_node("RpgMakerCharacterAnimator")
	# These NPC sheets were drawn against the original hero's anatomy.
	hero_anim.SetAppearanceStyle("original")
	var hero_sprite: AnimatedSprite2D = player.get_node("RpgMakerSprite")
	if not _require(body.scale.is_equal_approx(Vector2.ONE * hero_anim.NativeScale),
		"NPC scale differs from the active hero: " + sheet_path):
		return null
	var coords := body.frame_coords
	var cell := body.texture.get_image().get_region(Rect2i(coords * 128, Vector2i(128, 128)))
	var hero_atlas := hero_sprite.sprite_frames.get_frame_texture("idle_" + str(IDLE_DIRS[coords.y].name), coords.x) as AtlasTexture
	var hero_cell := hero_atlas.atlas.get_image().get_region(Rect2i(hero_atlas.region))
	if not _require(_same_stature(cell.get_used_rect(), hero_cell.get_used_rect()),
		"NPC anatomy drifted from the hero in the live idle cel: " + sheet_path):
		return null
	var foot := (body.position + (body.offset + Vector2.DOWN * 32.0) * body.scale).y
	var hero_foot := (hero_sprite.position + (hero_sprite.offset + Vector2.DOWN * 32.0) * hero_sprite.scale).y
	if not _require(absf(foot - hero_foot) < 0.05,
		"NPC foot origin differs from the live hero: " + sheet_path):
		return null
	return body

func _breathing_cycle(hero: AnimatedSprite2D, keeper: Sprite2D, trader: Sprite2D) -> bool:
	var seen := {}
	for frame in 40:
		await process_frame
		seen[hero.frame] = true
		if not _require(hero.frame == keeper.frame_coords.x and hero.frame == trader.frame_coords.x,
			"Camp NPCs are out of phase with the live hero"):
			return false
		for body in [keeper, trader]:
			var foot: float = body.position.y + (body.offset.y + 32.0) * body.scale.y
			if not _require(body.scale.is_equal_approx(hero.scale) and absf(foot) < 0.05,
				"NPC idle stretched the source pixels or moved the foot anchor"):
				return false
	return _require(seen.size() == 2, "The shared hero and NPC idle phase did not advance")

func _turn_from_actual_player(main: Node, marker: Node2D, body: Sprite2D) -> bool:
	var player: Node2D = main.get_node("World/Player")
	for facing in IDLE_DIRS:
		player.global_position = marker.global_position + facing.offset
		for frame in range(2):
			await process_frame
		var facing_ok: bool = body.frame_coords.y == facing.row and body.frame_coords.x < 2
		if not _require(facing_ok,
			"NPC did not turn toward the real player (%s), frame=%d" % [facing.name, body.frame]):
			return false
	return true

func _base_fixture(main: Node, resident: String, worker: String) -> void:
	var snapshot: Dictionary = main.CaptureSnapshot()
	var spawn: Vector2 = main.get_node("World/DungeonWorld").GetSpawnPosition()
	snapshot["floor"] = 0
	snapshot["highest_floor"] = 3
	snapshot["player_position"] = spawn
	snapshot["bases"] = [{
		"id": "base-0", "name": "Saved Room", "floor": 0,
		"position": spawn + Vector2(130, 56), "integrity": 100, "destroyed": false,
		"buildings": ["Bed", "Door", "Wall", "Wall", "Wall", "Wall"],
		"storage": [], "residents": [resident], "room_id": -1,
		"worker": worker, "trade": "Timber", "work_seconds": 0.0, "stock": 0,
	}]
	main.RestoreSnapshot(snapshot)
	await process_frame
	await process_frame

func _run_worker_case(tag: String, resident: String, sheet: String) -> bool:
	var main := await _new_main(tag)
	if not _require(main != null, "Main scene failed to instantiate for worker " + resident):
		return false
	main.StartNewWorld("Cast QA")
	await process_frame
	await _base_fixture(main, resident, resident)
	var worker := main.get_node_or_null("World/CampFurnishings/HumanVisual") as Node2D
	if not _require(worker != null, "Restored saved room did not create worker " + resident):
		await _close_main(main)
		return false
	var body := _actor_body(main, NodePath("World/CampFurnishings/HumanVisual"), sheet)
	if body == null:
		await _close_main(main)
		return false
	var player: Node2D = main.get_node("World/Player")
	player.global_position = worker.global_position + Vector2(45, 0)
	var start_x := worker.global_position.x
	var seen_walk_columns := {}
	for frame in range(112):
		await process_frame
		if body.hframes == 9 and body.texture.resource_path == sheet.replace("_idle.png", "_walk.png"):
			seen_walk_columns[body.frame_coords.x] = true
	if not _require(worker.global_position.x < start_x - 12 and body.frame_coords.y == 1 and seen_walk_columns.size() >= 2,
		"Worker %s did not face left and show a gait pose during its real tween (x %.1f→%.1f frame %d)" % [resident, start_x, worker.global_position.x, body.frame]):
		await _close_main(main)
		return false
	for frame in range(140):
		await process_frame
	if not _require(body.frame_coords.y == 2,
		"Worker %s did not turn right on the return leg of its tween (frame %d)" % [resident, body.frame]):
		await _close_main(main)
		return false
	await _close_main(main)
	return true

func _run() -> void:
	if not _distinct_faces():
		quit(1)
		return
	_capture_dir = OS.get_environment("ABYSSAL_CAST_CAPTURE_DIR").strip_edges()
	_run_id = "%d-%d" % [OS.get_process_id(), Time.get_ticks_usec()]
	var main := await _new_main("camp")
	if not _require(main != null, "Could not instantiate the normal Main scene"):
		quit(1)
		return
	main.StartNewWorld("Cast QA")
	await process_frame
	await process_frame
	var hud := main.get_node_or_null("GameUI/UIRoot/TopHud") as Control
	if not _require(hud != null and hud.visible, "Normal Floor 0 HUD is not visible"):
		quit(1)
		return
	var keeper_marker := main.get_node_or_null("World/Marker_entrance_guide") as Node2D
	if not _require(keeper_marker != null, "Normal new game camp does not contain Keeper Ilyra"):
		quit(1)
		return
	var keeper := _actor_body(main, NodePath("World/Marker_entrance_guide/HumanVisual"), EXPECTED.keeper)
	if keeper == null:
		quit(1)
		return
	var trader := _actor_body(main, NodePath("World/Marker_camp_merchant/HumanVisual"),
		EXPECTED.merchant)
	if trader == null:
		quit(1)
		return
	var hero_sprite := main.get_node("World/Player/RpgMakerSprite") as AnimatedSprite2D
	var hero_atlas := hero_sprite.sprite_frames.get_frame_texture("idle_down", 0) as AtlasTexture
	var hero_bounds := hero_atlas.atlas.get_image().get_region(Rect2i(hero_atlas.region)).get_used_rect()
	var keeper_bounds := keeper.texture.get_image().get_region(Rect2i(0, 0, 128, 128)).get_used_rect()
	if not _require(_same_stature(keeper_bounds, hero_bounds),
			"Hero and Ilyra must agree on visible front-facing scale and foot baseline"):
		quit(1)
		return
	if not await _turn_from_actual_player(main, keeper_marker, keeper):
		quit(1)
		return
	# Restore the player to camp's center and capture the unaltered normal HUD/view.
	main.get_node("World/Player").global_position = main.get_node("World/DungeonWorld").GetSpawnPosition()
	if not await _breathing_cycle(hero_sprite, keeper, trader):
		quit(1)
		return
	if not await _capture(main, OUTPUTS.camp):
		quit(1)
		return
	main.get_node("World/Player").global_position = keeper_marker.global_position + Vector2(75, 0)
	if not await _capture(main, "abyssal-cast-ilyra-scale.png"):
		quit(1)
		return
	var camp_trader := main.get_node("World/Marker_camp_merchant") as Node2D
	main.get_node("World/Player").global_position = camp_trader.global_position + Vector2(-62, 0)
	if not await _capture(main, "abyssal-cast-merchant-scale.png"):
		quit(1)
		return
	var camp_snapshot: Dictionary = main.CaptureSnapshot()
	await _close_main(main)

	# Real Floor 2 survivor encounter restored through Main's supported snapshot path.
	main = await _new_main("floor-2")
	main.StartNewWorld("Cast QA")
	await process_frame
	main.RestoreSnapshot(camp_snapshot)
	await process_frame
	await _floor_fixture(main, 2)
	var survivor_marker := main.get_node_or_null("World/Marker_survivor_encounter") as Node2D
	if not _require(survivor_marker != null, "Floor 2 fixture is missing the real survivor encounter"):
		quit(1)
		return
	var survivor := _actor_body(main, NodePath("World/Marker_survivor_encounter/HumanVisual"), EXPECTED.survivor)
	if survivor == null or not await _turn_from_actual_player(main, survivor_marker, survivor):
		quit(1)
		return
	main.get_node("World/Player").global_position = survivor_marker.global_position + Vector2(60, 0)
	if not await _capture(main, OUTPUTS.survivor):
		quit(1)
		return
	await _close_main(main)

	# Real Floor 3 cleric encounter restored through the same snapshot integration.
	main = await _new_main("floor-3")
	main.StartNewWorld("Cast QA")
	await process_frame
	main.RestoreSnapshot(camp_snapshot)
	await process_frame
	await _floor_fixture(main, 3)
	var mara_marker := main.get_node_or_null("World/Marker_cleric_encounter") as Node2D
	if not _require(mara_marker != null, "Floor 3 fixture is missing the real Sister Mara encounter"):
		quit(1)
		return
	var mara := _actor_body(main, NodePath("World/Marker_cleric_encounter/HumanVisual"), EXPECTED.mara)
	if mara == null or not await _turn_from_actual_player(main, mara_marker, mara):
		quit(1)
		return
	main.get_node("World/Player").global_position = mara_marker.global_position + Vector2(-62, 0)
	if not await _capture(main, OUTPUTS.mara):
		quit(1)
		return
	await _close_main(main)

	# Previously saved room residents as both possible workers, with live camp tween gait.
	if not await _run_worker_case("worker-mara", "Sister Mara", EXPECTED.mara):
		quit(1)
		return
	if not await _run_worker_case("worker-wayfinder", "Wayfinder", EXPECTED.survivor):
		quit(1)
		return

	# A revived legacy avatar uses the current hero walk atlas, not an NPC sheet.
	main = await _new_main("legacy")
	main.StartNewWorld("Cast QA")
	await process_frame
	var legacy_snapshot: Dictionary = main.CaptureSnapshot()
	var characters: Array = legacy_snapshot["characters"]
	characters.append({"id": "restored-wanderer", "name": "Restored Wanderer", "alive": true,
		"floor": 0, "position": Vector2.ZERO, "hp": 40.0, "max_hp": 80.0,
		"strength": 8, "vitality": 8, "damage": 16.0, "level": 1, "xp": 0,
		"xp_next": 40, "talent": "Iron Will", "inventory": [], "equipment": {"weapon": "Rustbound Sword"}})
	legacy_snapshot["characters"] = characters
	legacy_snapshot["bases"] = [{"id": "base-0", "name": "Saved Room", "floor": 0,
		"position": main.get_node("World/DungeonWorld").GetSpawnPosition() + Vector2(130, 56),
		"integrity": 100, "destroyed": false,
		"buildings": ["Bed", "Door", "Wall", "Wall", "Wall", "Wall"],
		"storage": [], "residents": ["Restored Wanderer"], "room_id": -1,
		"worker": "", "trade": "Timber", "work_seconds": 0.0, "stock": 0}]
	main.RestoreSnapshot(legacy_snapshot)
	await process_frame
	var legacy_marker := main.get_node_or_null("World/Marker_legacy_restored_wanderer") as Node2D
	if not _require(legacy_marker != null, "Restored legacy avatar is missing from its saved room"):
		quit(1)
		return
	var legacy := _actor_body(main, NodePath("World/Marker_legacy_restored_wanderer/HumanVisual"), EXPECTED.legacy)
	if legacy == null:
		quit(1)
		return
	await _close_main(main)
	print("PASS: keeper camp, Floor 2 survivor, Floor 3 Sister Mara, both saved-room workers and clean-sheet legacy avatar")
	if not _capture_dir.is_empty():
		print("CAPTURES: %s" % _capture_dir)
	# Scene wrappers hold textures until the test function has unwound.
	call_deferred("_finish")

func _finish() -> void:
	var gc_probe := ManagedGarbageCollectionProbe.new()
	root.add_child(gc_probe)
	gc_probe.CollectAndWaitForFinalizers()
	await process_frame
	gc_probe.CollectAndWaitForFinalizers()
	await process_frame
	gc_probe.queue_free()
	await process_frame
	quit(0)
