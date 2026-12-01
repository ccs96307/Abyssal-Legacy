extends SceneTree

func _initialize() -> void:
    call_deferred("_run")

func _run() -> void:
    var paths := [
        "res://Actors/Player.tscn",
        "res://Scenes/CombatEnemy.tscn",
        "res://Scenes/CombatGuardian.tscn",
    ]
    for path in paths:
        var packed := load(path) as PackedScene
        if packed == null:
            push_error("Could not load combat scene: " + path)
            quit(1)
            return
        var instance := packed.instantiate()
        root.add_child(instance)
        print("Loaded combat scene: ", path)
    await process_frame
    quit(0)
