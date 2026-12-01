extends SceneTree

func _initialize() -> void:
    call_deferred("_run")

func _run() -> void:
    var player_scene := load("res://Actors/Player.tscn") as PackedScene
    var enemy_scene := load("res://Scenes/CombatEnemy.tscn") as PackedScene
    assert(player_scene != null and enemy_scene != null)
    var player := player_scene.instantiate() as CharacterBody2D
    var enemy := enemy_scene.instantiate() as CharacterBody2D
    player.global_position = Vector2(160, 160)
    enemy.global_position = Vector2(140, 140)
    root.add_child(player)
    root.add_child(enemy)
    for i in range(3): await physics_frame

    var hp := enemy.get_node("Health")
    var before: float = hp.get("CurrentHealth")
    Input.action_press("attack")
    for i in range(18): await physics_frame
    Input.action_release("attack")
    var after: float = hp.get("CurrentHealth")
    if after >= before:
        push_error("Directional melee did not damage an enemy in its arc")
        quit(1)
        return
    print("Melee passed: enemy HP ", before, " -> ", after)

    var playerHealth := player.get_node("Health")
    var playerBefore: float = playerHealth.get("CurrentHealth")
    for i in range(100): await physics_frame
    var playerAfter: float = playerHealth.get("CurrentHealth")
    if playerAfter >= playerBefore:
        push_error("Enemy did not complete its telegraph-to-strike loop")
        quit(1)
        return
    print("Enemy telegraph/strike passed: player HP ", playerBefore, " -> ", playerAfter)
    quit(0)
