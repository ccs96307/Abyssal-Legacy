extends SceneTree

const TOWN_ID := "town-reedhaven"

var main: Node
var pristine: Dictionary
var energy := 0

func _initialize() -> void:
	call_deferred("run")

func tick(frames: int = 6) -> void:
	for _i in frames:
		await process_frame

func fail(message: String) -> void:
	push_error(message)
	quit(1)

func snapshot_with_integrity(base: Dictionary, town_id: String, integrity: int) -> Dictionary:
	var result := base.duplicate(true)
	var encoded := str(result.get("overworld_state", ""))
	var pattern := RegEx.new()
	pattern.compile('("id":"' + town_id + '"[^}]*"integrity":)[0-9]+([^}]*"isRuined":)(true|false)')
	var found := pattern.search(encoded)
	if found == null:
		return {}
	var ruined := "true" if integrity == 0 else "false"
	result["overworld_state"] = encoded.replace(found.get_string(),
		found.get_string(1) + str(integrity) + found.get_string(2) + ruined)
	return result

func visit_state(integrity: int) -> bool:
	var snapshot := snapshot_with_integrity(pristine, TOWN_ID, integrity)
	if snapshot.is_empty():
		return false
	main.call("RestoreSnapshot", snapshot)
	await tick(12)
	return bool(main.call("VisitCampaignTown", TOWN_ID))

func home_glazing_counts() -> Dictionary:
	energy = 0
	var counts: Dictionary = {}
	var town := main.get_node_or_null("World/WorldTown_" + TOWN_ID)
	if town == null:
		return counts
	for home in town.find_children("SurfaceHome_*", "Node2D", true, false):
		var facade := home.get_node_or_null("HomeFacade") as Sprite2D
		if facade == null or facade.material == null:
			continue
		var glazing := facade.material.get_shader_parameter("glazing") as Texture2D
		if glazing == null:
			counts[str(home.name)] = 0
			continue
		var image := glazing.get_image()
		var lit_pixels := 0
		for value in image.get_data(): # R8 glazing
			energy += value
			if value >= 13: lit_pixels += 1
		counts[str(home.name)] = lit_pixels
	return counts

func total_for(counts: Dictionary, homes: Array[String]) -> int:
	var total := 0
	for home in homes:
		total += int(counts.get(home, 0))
	return total

func run() -> void:
	main = load("res://Scenes/Main.tscn").instantiate()
	if OS.has_environment("WORLD_SEED"):
		main.set("WorldSeed", int(OS.get_environment("WORLD_SEED")))
	else:
		main.set("WorldSeed", 19371)
	var bridge: Node = main.get_node("PersistenceBridge")
	bridge.set("RestoreOnReady", false)
	bridge.set("SaveOnExit", false)
	bridge.call("SetSavePathOverride", "/tmp/town-aftermath-lighting-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await tick(6)
	main.call("StartNewWorld", "Survey")
	await tick(12)
	pristine = main.call("CaptureSnapshot")
	var world: Variant = JSON.parse_string(str(pristine.get("overworld_state", "")))
	if not world is Dictionary or not (world.get("towns", []) as Array).any(func(t): return str(t.get("id", "")) == TOWN_ID):
		return fail("Campaign snapshot does not contain " + TOWN_ID)

	if not await visit_state(100):
		return fail("Could not visit intact " + TOWN_ID)
	await tick(16)
	var intact := home_glazing_counts()
	var intact_energy := energy
	var intact_homes: Array[String] = []
	for home in intact:
		if int(intact[home]) > 0:
			intact_homes.append(str(home))
	if intact_homes.is_empty():
		return fail("Intact town has no window glazing masks")

	if not await visit_state(68):
		return fail("Could not visit damaged " + TOWN_ID)
	await tick(16)
	var damaged := home_glazing_counts()
	var shared: Array[String] = []
	for home in intact_homes:
		if damaged.has(home):
			shared.append(home)
	if shared.size() != intact_homes.size() or energy >= intact_energy:
		return fail("Missing houses or no soot attenuation in the damaged view")
	var intact_pixels := total_for(intact, shared)
	var damaged_pixels := total_for(damaged, shared)
	for home in shared:
		if int(damaged[home]) <= 0 or int(damaged[home]) > int(intact[home]):
			return fail("Damaged usable home %s changed its glazing mask (%d vs %d pixels)" % [home, int(damaged.get(home, 0)), int(intact[home])])

	if not await visit_state(0):
		return fail("Could not visit destroyed " + TOWN_ID)
	await tick(16)
	var destroyed := home_glazing_counts()
	var destroyed_pixels := total_for(destroyed, shared)
	for home in shared:
		if not destroyed.has(home) or int(destroyed[home]) != 0:
			return fail("Destroyed home %s retained a window-light mask or disappeared" % home)

	if not await visit_state(100):
		return fail("Could not restore intact " + TOWN_ID)
	await tick(16)
	var restored := home_glazing_counts()
	var restored_pixels := total_for(restored, shared)
	if restored != intact or energy != intact_energy:
		return fail("Restoring intact town changed glazing masks (%d vs %d pixels)" % [restored_pixels, intact_pixels])
	print("PASS town aftermath lighting: %d shared usable homes, intact %d, damaged %d pixels, destroyed %d, restored %d" % [shared.size(), intact_pixels, damaged_pixels, destroyed_pixels, restored_pixels])
	quit(0)
