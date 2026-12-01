extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 721691
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride("/tmp/abyssal-wood-props-%d/world.json" % OS.get_process_id())
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Wood Prop QA")
	await process_frame
	var world := main.get_node("World") as Node2D
	var campCrate := world.get_node_or_null("WestSuppliesFootprint") as StaticBody2D
	if campCrate == null:
		_fail("Starting camp wood supplies lack a footprint body")
		return
	if not await _blocks(world, campCrate, "starting camp supplies"):
		return
	var stair := world.get_node("Marker_stair_0") as Node2D
	world.get_node("Player").global_position = stair.global_position
	await physics_frame
	main.InteractNearest()
	await process_frame
	world = main.get_node("World") as Node2D
	if not await _blocks(world, world.get_node("Marker_treasure_chest_1/ChestBody") as StaticBody2D, "dungeon treasure chest"):
		return
	var objectiveMarker := world.get_node_or_null("Marker_objective_1_0_0") as Node2D
	if objectiveMarker == null:
		_fail("Floor 1 survey cache marker is missing")
		return
	var objectiveProp := objectiveMarker.get_node_or_null("PhysicalProp_objective_1_0_0") as Node2D
	var objectiveBody: StaticBody2D
	if objectiveProp != null: objectiveBody = objectiveProp.get_node_or_null("Footprint") as StaticBody2D
	if objectiveProp == null or objectiveBody == null or objectiveMarker.z_index != 0 or not world.y_sort_enabled:
		_fail("Floor 1 objective crate is missing its foot collision or depth sort")
		return
	if not await _blocks(world, objectiveBody, "Floor 1 objective crate"):
		return
	var eventMarker: Node2D
	for child in world.get_children():
		if String(child.name).begins_with("Marker_dungeon_event_1_0_") and String(child.name).ends_with("_cache"):
			eventMarker = child as Node2D
			break
	if eventMarker == null:
		_fail("Floor 1 event cache marker is missing")
		return
	var eventProp := eventMarker.get_node_or_null(String(eventMarker.name).replace("Marker_", "PhysicalProp_")) as Node2D
	var eventBody: StaticBody2D
	if eventProp != null: eventBody = eventProp.get_node_or_null("Footprint") as StaticBody2D
	if eventProp == null or eventBody == null or eventMarker.z_index != 0:
		_fail("Event cache is not a y-sorted physical crate")
		return
	if not await _blocks(world, eventBody, "Floor 1 event cache crate"):
		return

	# Build a real camp chest in the dungeon and verify its sorted world projection blocks movement.
	main.OpenBaseManagement()
	await process_frame
	var hearthButton := _find_button(main, "LIGHT THE HEARTH")
	if hearthButton == null:
		_fail("Could not open the camp building menu")
		return
	hearthButton.pressed.emit()
	await process_frame
	var chestButton := _find_button(main, "STORAGE CHEST")
	if chestButton == null:
		_fail("Could not create a camp hearth for the chest test")
		return
	chestButton.pressed.emit()
	await process_frame
	world = main.get_node("World") as Node2D
	var campChest := world.get_node_or_null("CampFixture_ChestBody") as StaticBody2D
	if campChest == null or world.get_node_or_null("CampFixture_Chest") == null or not world.y_sort_enabled:
		_fail("Built camp chest lacks a world-sorted visual and footprint")
		return
	main.get_tree().paused = false
	if not await _blocks(world, campChest, "built camp chest"):
		return
	print("PASS: camp supplies, objective/event crates, treasure chest and built camp chest block movement at their y-sorted foot")
	main.queue_free()
	call_deferred("_finish")

func _blocks(world: Node2D, body: StaticBody2D, label: String) -> bool:
	if body == null:
		_fail(label + " has no collision body")
		return false
	var probe := CharacterBody2D.new()
	probe.collision_layer = 0
	probe.collision_mask = 1
	var shape := CollisionShape2D.new()
	shape.shape = CircleShape2D.new()
	shape.shape.radius = 6
	probe.add_child(shape)
	world.add_child(probe)
	probe.global_position = body.global_position + Vector2.DOWN * 64
	await physics_frame
	var collision := probe.move_and_collide(Vector2.UP * 128)
	var blocked_by_target := collision != null and collision.get_collider() == body
	probe.queue_free()
	await process_frame
	if not blocked_by_target:
		_fail("Walking through " + label + " did not hit its footprint collider")
		return false
	return true

func _find_button(node: Node, prefix: String) -> Button:
	if node is Button:
		var localized := "點燃營火" if prefix == "LIGHT THE HEARTH" else "儲物箱" if prefix == "STORAGE CHEST" else prefix
		if String(node.text).begins_with(prefix) or String(node.text).begins_with(localized): return node as Button
	for child in node.get_children():
		var found := _find_button(child, prefix)
		if found != null: return found
	return null

func _finish() -> void:
	await process_frame
	await process_frame
	quit(0)

func _fail(message: String) -> void:
	push_error(message)
	quit(1)
