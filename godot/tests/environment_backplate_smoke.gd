extends SceneTree

const TILE_SIZE := 48

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var scene := load("res://Scenes/Main.tscn") as PackedScene
	var main := scene.instantiate()
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(ProjectSettings.globalize_path("user://env-smoke-%d/world.json" % Time.get_ticks_usec()))
	root.add_child(main)
	await process_frame
	main.StartNewWorld("Environment Smoke")
	await process_frame
	var dungeon: Node = main.get_node("World/DungeonWorld")
	var names := ["entrance", "dungeon", "goblin_hold", "gloom_cavern", "necropolis", "abyss"]
	for floor in range(6):
		var resource_path := "res://Assets/Art/Environment/%02d_%s.png" % [floor, names[floor]]
		var texture := load(resource_path) as Texture2D
		if texture == null or texture.get_width() != 960 or texture.get_height() != 540:
			push_error("Floor %d has no 960x540 runtime scene plate" % floor)
			quit(1)
			return
		dungeon.Generate(77129, floor)
		await process_frame
		var spawn: Vector2 = dungeon.GetSpawnPosition()
		var exit_point: Vector2 = dungeon.GetExitPosition()
		var start := Vector2i(int(spawn.x / TILE_SIZE), int(spawn.y / TILE_SIZE))
		var finish := Vector2i(int(exit_point.x / TILE_SIZE), int(exit_point.y / TILE_SIZE))
		if not dungeon.IsWalkable(start) or not dungeon.IsWalkable(finish) or not _connected(dungeon, start, finish):
			push_error("Floor %d's scene-backed chamber route is not walkable and connected" % floor)
			quit(1)
			return
		var first_spawn: Vector2 = dungeon.GetSpawnPosition()
		dungeon.Generate(77129, floor)
		await process_frame
		if dungeon.GetSpawnPosition() != first_spawn:
			push_error("Floor %d changed layout for the same seed" % floor)
			quit(1)
			return
	print("PASS: six 960x540 art plates import, deterministic floor layout and connected spawn-to-exit routes validate")
	quit(0)

func _connected(dungeon: Node, start: Vector2i, finish: Vector2i) -> bool:
	var queue: Array[Vector2i] = [start]
	var seen := {start: true}
	var index := 0
	var directions := [Vector2i.LEFT, Vector2i.RIGHT, Vector2i.UP, Vector2i.DOWN]
	while index < queue.size():
		var cell := queue[index]
		index += 1
		if cell == finish: return true
		for direction in directions:
			var next: Vector2i = cell + direction
			if dungeon.IsWalkable(next) and not seen.has(next):
				seen[next] = true
				queue.append(next)
	return false
