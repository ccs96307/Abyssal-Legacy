extends SceneTree

const FLOOR_COUNT := 6
const SEEDS := 1000
const TILE_SIZE := 48
const DIRECTIONS := [Vector2i.UP, Vector2i.RIGHT, Vector2i.DOWN, Vector2i.LEFT]

func _initialize() -> void:
    call_deferred("_run")

func _run() -> void:
    var total := 0
    for i in range(SEEDS):
        var floor_index := i % FLOOR_COUNT
        var seed := 0xA51B0000 + i * 7919
        var world = load("res://Scripts/DungeonWorld.cs").new()
        world.Generate(seed, floor_index)
        var spawn := Vector2i(int(world.GetSpawnPosition().x / TILE_SIZE), int(world.GetSpawnPosition().y / TILE_SIZE))
        var exit := Vector2i(int(world.GetExitPosition().x / TILE_SIZE), int(world.GetExitPosition().y / TILE_SIZE))
        if not world.IsWalkable(spawn):
            push_error("Seed %d floor %d has a blocked spawn" % [seed, floor_index])
            quit(1)
            return
        if not world.IsWalkable(exit):
            push_error("Seed %d floor %d has a blocked exit" % [seed, floor_index])
            quit(1)
            return
        var visited := {spawn: true}
        var queue: Array[Vector2i] = [spawn]
        var cursor := 0
        while cursor < queue.size():
            var here := queue[cursor]
            cursor += 1
            for dir in DIRECTIONS:
                var next: Vector2i = here + dir
                if visited.has(next) or not world.IsWalkable(next):
                    continue
                visited[next] = true
                queue.append(next)
        if not visited.has(exit):
            push_error("Seed %d floor %d has no spawn-to-exit path" % [seed, floor_index])
            quit(1)
            return
        if visited.size() < 80:
            push_error("Seed %d floor %d has an unusably small connected area (%d)" % [seed, floor_index, visited.size()])
            quit(1)
            return
        total += 1
        world.free()
    print("PASS: %d generated maps across Floors 0–5; every spawn/exit walkable and connected" % total)
    quit(0)
