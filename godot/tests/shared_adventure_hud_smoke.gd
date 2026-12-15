extends SceneTree

const BARS := ["HpBar", "StaminaBar", "ManaBar", "XpBar"]

func _initialize() -> void:
	call_deferred("_run")

func _frames(count: int = 12) -> void:
	for i in count:
		await process_frame

func _check(ok: bool, message: String) -> bool:
	if not ok:
		push_error(message)
		quit(1)
	return ok

func _measure(main: Node, stage: String) -> Dictionary:
	var hud := main.get_node("GameUI/UIRoot/TopHud") as Control
	if not _check(hud.is_visible_in_tree(), stage + ": HUD hidden"): return {}
	var header := hud.find_child("Header", true, false) as Control
	var hero := hud.find_child("HeroLevel", true, false) as Label
	var objective := hud.find_child("Objective", true, false) as Label
	if not _check(header != null and hero != null and objective != null, stage + ": shared header missing"): return {}
	var result := {"hud": hud.size, "header": header.size, "hero": hero.text, "bars": []}
	for bar_name in BARS:
		var bar := hud.find_child(bar_name, true, false) as ProgressBar
		if not _check(bar != null and bar.is_visible_in_tree(), stage + ": missing " + bar_name): return {}
		if not _check(bar.size.x > 0 and bar.size.y > 0, stage + ": empty " + bar_name): return {}
		result.bars.append(bar.size)
	print(stage, " ", result, " objective=", objective.text)
	return result

func _same(baseline: Dictionary, current: Dictionary, stage: String) -> bool:
	if not _check(not baseline.is_empty() and not current.is_empty(), stage + ": no HUD measurements"): return false
	for key in ["hud", "header", "hero", "bars"]:
		if not _check(baseline[key] == current[key], stage + ": " + key + " differs from baseline"): return false
	return true

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-shared-hud-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await _frames(4)
	main.StartNewWorld("HUD QA")
	await _frames()
	var initial: Dictionary = main.CaptureSnapshot()
	var baseline := _measure(main, "surface")
	if baseline.is_empty(): return
	var state: Dictionary = JSON.parse_string(initial["overworld_state"])
	if not _check(not state.towns.is_empty(), "No generated towns"): return
	if not _check(main.VisitCampaignTown(str(state.towns[0].id)), "Town visit failed"): return
	await _frames(20)
	if not _same(baseline, _measure(main, "campaign town"), "campaign town"): return
	main.RestoreSnapshot(initial)
	await _frames(20)
	if not _same(baseline, _measure(main, "surface restored"), "surface restored"): return
	var stair := main.get_node("World/Marker_stair_0") as Node2D
	var player := main.get_node("World/Player") as Node2D
	player.global_position = stair.global_position
	await _frames(4)
	var key := InputEventKey.new()
	key.keycode = KEY_SPACE
	key.physical_keycode = KEY_SPACE
	key.pressed = true
	Input.parse_input_event(key)
	await _frames(3)
	key.pressed = false
	Input.parse_input_event(key)
	if not _check(main.CurrentFloor == 1, "Space did not enter floor 1"): return
	await _frames(20)
	if not _same(baseline, _measure(main, "dungeon"), "dungeon"): return
	var recall := main.get_node("World/Marker_recall_1") as Node2D
	player = main.get_node("World/Player") as Node2D
	player.global_position = recall.global_position
	await _frames(4)
	key.pressed = true
	Input.parse_input_event(key)
	await _frames(3)
	key.pressed = false
	Input.parse_input_event(key)
	if not _check(main.CurrentFloor == 0, "Space did not recall to surface"): return
	await _frames(20)
	if not _same(baseline, _measure(main, "return"), "return"): return
	print("PASS: shared adventure HUD dimensions, meter sizes and character identity across surface, town, dungeon and return")
	main.queue_free()
	await _frames(2)
	quit(0)
