extends SceneTree

const SAVE_PATH := "/tmp/abyssal-legacy-game-loop-smoke/world.json"

func _initialize() -> void:
    call_deferred("_run")

func _run() -> void:
    var scene := load("res://Scenes/Main.tscn") as PackedScene
    if scene == null:
        push_error("Main scene failed to load")
        quit(1)
        return
    var main := scene.instantiate()
    var bridge = main.get_node("PersistenceBridge")
    bridge.RestoreOnReady = false
    bridge.SaveOnExit = false
    DirAccess.make_dir_recursive_absolute(SAVE_PATH.get_base_dir())
    for suffix in ["", ".tmp", ".bak", ".bak.tmp", ".restore.tmp"]:
        var path: String = SAVE_PATH + str(suffix)
        if FileAccess.file_exists(path): DirAccess.remove_absolute(path)
    bridge.SetSavePathOverride(SAVE_PATH)
    root.add_child(main)
    await process_frame
    if not main.has_method("StartNewWorld"):
        push_error("Main does not expose the normal title flow")
        quit(1)
        return
    main.StartNewWorld("Smoke Wanderer")
    await process_frame
    if main.CurrentFloor != 0 or not main.HasStarted:
        push_error("New world did not begin at the entrance")
        quit(1)
        return
    var world: Node2D = main.get_node("World")
    var player: Node2D = world.get_node("Player")
    var camp_animator = player.get_node("RpgMakerCharacterAnimator")
    if not camp_animator.UseLpcWarrior:
        push_error("A new world did not use the temporary bald hero in camp")
        quit(1)
        return
    var exit_marker: Node2D = world.get_node("Marker_stair_0")
    player.global_position = exit_marker.global_position
    await process_frame
    main.InteractNearest()
    await process_frame
    if main.CurrentFloor != 1:
        push_error("Interacting with entrance arch did not reach Floor 1")
        quit(1)
        return
    world = main.get_node("World")
    player = world.get_node("Player")
    var hero_animator = player.get_node("RpgMakerCharacterAnimator")
    var player_sprite: AnimatedSprite2D = player.get_node("RpgMakerSprite")
    var idle := player_sprite.sprite_frames.get_frame_texture("idle_down", 0) as AtlasTexture
    if not hero_animator.UseLpcWarrior or hero_animator.UseCampRhythm or idle == null \
        or not idle.atlas.resource_path.ends_with("/lpc_idle.png"):
        push_error("The normal descent changed the active LPC hero")
        quit(1)
        return
    var animated_enemy := false
    for child in world.get_children():
        if str(child.name).begins_with("enemy-") and child.get_node_or_null("CreatureAnimator") != null:
            animated_enemy = true
            break
    if not animated_enemy:
        push_error("Floor 1 did not spawn an enemy with its v3 creature action sheet")
        quit(1)
        return
    var surveyed := 0
    for _i in range(3):
        var target: Node2D = null
        for marker in world.get_children():
            if str(marker.name).begins_with("Marker_objective_1_") and not marker.IsUsed:
                target = marker
                break
        if target == null:
            push_error("Expected survey cache was missing")
            quit(1)
            return
        player.global_position = target.global_position
        await process_frame
        main.InteractNearest()
        surveyed += 1
        await process_frame
    var snapshot: Dictionary = main.CaptureSnapshot()
    var floor_states: Dictionary = snapshot.get("floors", {})
    var floor_one: Dictionary = floor_states.get("1", {})
    if surveyed != 3 or int(floor_one.get("objective", 0)) < 3:
        push_error("Floor 1 exploration objective did not persist to the world snapshot")
        quit(1)
        return
    var next_exit: Node2D = world.get_node("Marker_stair_1")
    player.global_position = next_exit.global_position
    await process_frame
    main.InteractNearest()
    await process_frame
    if main.CurrentFloor != 2:
        push_error("Floor 1 objective completion did not enable normal descent")
        quit(1)
        return
    print("PASS: new character, art animation wiring, Floor 0→1, survey objective, snapshot and Floor 2 descent")
    main.queue_free()
    call_deferred("_finish")

func _finish() -> void:
    # Release the scene and its managed wrappers before the engine tears down Mono.
    await process_frame
    await process_frame
    var gc_probe := ManagedGarbageCollectionProbe.new()
    root.add_child(gc_probe)
    gc_probe.CollectAndWaitForFinalizers()
    await process_frame
    gc_probe.CollectAndWaitForFinalizers()
    gc_probe.queue_free()
    await process_frame
    quit(0)
