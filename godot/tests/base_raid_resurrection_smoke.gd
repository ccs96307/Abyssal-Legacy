extends SceneTree

func _initialize() -> void:
    call_deferred("_run")

func _find_button(node: Node, wanted: String) -> Button:
    if node is Button and (node as Button).text == wanted:
        return node as Button
    for child in node.get_children():
        var found := _find_button(child, wanted)
        if found != null:
            return found
    return null

func _press(main: Node, wanted: String) -> bool:
    var button := _find_button(main, wanted)
    if button == null:
        var localized := wanted
        localized = localized.replace("LIGHT THE HEARTH · 2 TIMBER", "點燃營火 · 2 木材")
        localized = localized.replace("BED · 2 TIMBER", "床鋪 · 2 木材")
        localized = localized.replace("DOOR · 1 TIMBER", "木門 · 1 木材")
        localized = localized.replace("WALL · 1 TIMBER", "木牆 · 1 木材")
        localized = localized.replace("RITE ALTAR · 2 STONE + 2 ASH", "復甦祭壇 · 2 石材 + 2 聖灰")
        localized = localized.replace("RESURRECTION RITE", "復活儀式")
        localized = localized.replace("REVIVE ", "復活 ").replace(" · 2 ASH", " · 2 聖灰")
        button = _find_button(main, localized)
    if button == null:
        push_error("Missing UI action: " + wanted)
        return false
    button.emit_signal("pressed")
    return true

func _run() -> void:
    var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
    var restored: Node
    var bridge = main.get_node("PersistenceBridge")
    bridge.RestoreOnReady = false
    bridge.SaveOnExit = false
    var save_path := "/tmp/abyssal-base-raid-smoke-%d/world.json" % OS.get_process_id()
    DirAccess.make_dir_recursive_absolute(save_path.get_base_dir())
    for suffix in ["", ".tmp", ".bak", ".bak.tmp", ".restore.tmp"]:
        if FileAccess.file_exists(save_path + suffix): DirAccess.remove_absolute(save_path + suffix)
    bridge.SetSavePathOverride(save_path)
    root.add_child(main)
    await process_frame
    main.StartNewWorld("Base Test")
    var world: Node2D = main.get_node("World")
    var player: Node2D = world.get_node("Player")
    player.global_position = world.get_node("Marker_stair_0").global_position
    await process_frame
    main.InteractNearest()
    await process_frame
    if main.CurrentFloor != 1:
        push_error("Cannot reach the building layer")
        quit(1)
        return

    main.OpenBaseManagement()
    await process_frame
    if not _press(main, "LIGHT THE HEARTH · 2 TIMBER"):
        quit(1)
        return
    await process_frame
    for action in ["BED · 2 TIMBER", "DOOR · 1 TIMBER", "WALL · 1 TIMBER", "WALL · 1 TIMBER", "WALL · 1 TIMBER", "WALL · 1 TIMBER"]:
        if not _press(main, action):
            quit(1)
            return
        await process_frame
    var snapshot: Dictionary = main.CaptureSnapshot()
    var bases: Array = snapshot.get("bases", [])
    if bases.size() != 1:
        push_error("Base progression was not persisted")
        quit(1)
        return
    var base: Dictionary = bases[0]
    if base.get("buildings", []).count("Wall") != 4 or not base.get("buildings", []).has("Bed") or not base.get("buildings", []).has("Door"):
        push_error("UI construction did not establish the camp")
        quit(1)
        return

    main.TriggerRaidForTesting()
    await process_frame
    main.DamageRaidTargetForTesting(30.0)
    var damaged: Dictionary = main.CaptureSnapshot()["bases"][0]
    if int(damaged.get("integrity", 100)) != 70:
        push_error("Raid attack did not damage camp integrity")
        quit(1)
        return
    var active_raid: Dictionary = main.CaptureSnapshot()
    active_raid["raid_countdown"] = 27.5
    active_raid["raid_warning_sent"] = true
    var raid_ids: Array = active_raid.get("raid_enemy_ids", [])
    var started_before: int = active_raid.get("history", []).filter(func(entry): return str(entry).contains("Raiders attacked")).size()
    if not active_raid.get("raid_active", false) or raid_ids.size() != 2:
        push_error("Active raid state was missing from the snapshot")
        quit(1)
        return
    main.queue_free()
    await process_frame
    await process_frame
    var restart_main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
    var restart_bridge = restart_main.get_node("PersistenceBridge")
    restart_bridge.RestoreOnReady = false
    restart_bridge.SaveOnExit = false
    var restart_path := "/tmp/abyssal-base-raid-smoke-%d/restart/world.json" % OS.get_process_id()
    DirAccess.make_dir_recursive_absolute(restart_path.get_base_dir())
    for suffix in ["", ".tmp", ".bak", ".bak.tmp", ".restore.tmp"]:
        if FileAccess.file_exists(restart_path + suffix): DirAccess.remove_absolute(restart_path + suffix)
    restart_bridge.SetSavePathOverride(restart_path)
    root.add_child(restart_main)
    await process_frame
    if not restart_bridge.SaveSnapshot(active_raid):
        push_error("Active raid snapshot could not be saved")
        quit(1)
        return
    var loaded_raid: Dictionary = restart_bridge.LoadSnapshot()
    if not loaded_raid.get("raid_active", false) or loaded_raid.get("raid_enemy_ids", []).size() != raid_ids.size():
        push_error("Persistence adapter did not round-trip active raid state")
        quit(1)
        return
    restart_main.RestoreSnapshot(loaded_raid)
    main = restart_main
    await process_frame
    world = main.get_node("World")
    var resumed_count := 0
    for child in world.get_children():
        if str(child.name).begins_with("raid-"):
            resumed_count += 1
    var target_health: Node = world.get_node_or_null("CampRaidTarget/Health")
    if resumed_count != raid_ids.size() or target_health == null or int(target_health.CurrentHealth) != 70:
        push_error("Reload did not resume the raid at saved base integrity")
        quit(1)
        return
    var after_resume: Dictionary = main.CaptureSnapshot()
    var started_after: int = after_resume.get("history", []).filter(func(entry): return str(entry).contains("Raiders attacked")).size()
    if started_after != started_before or not after_resume.get("raid_warning_sent", false) or abs(float(after_resume.get("raid_countdown", 0.0)) - 27.5) > 1.0:
        push_error("Resuming an active raid duplicated its event or lost the saved warning timer")
        quit(1)
        return
    main.DefeatRaidersForTesting()
    await process_frame
    snapshot = main.CaptureSnapshot()
    var history: Array = snapshot.get("history", [])
    if not history.any(func(entry): return str(entry).contains("raid was repelled")):
        push_error("Defending the camp did not record its reward consequence")
        quit(1)
        return
    # The next section reconstructs a third Main instance. Release the second live
    # world first so old floors, physics shapes and sprite resources do not keep ticking.
    main.queue_free()
    await process_frame
    await process_frame
    restored = (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
    var restore_bridge = restored.get_node("PersistenceBridge")
    restore_bridge.RestoreOnReady = false
    restore_bridge.SaveOnExit = false
    restore_bridge.SetSavePathOverride(save_path)
    root.add_child(restored)
    await process_frame
    restore_bridge.LoadSnapshot()
    restored.RestoreSnapshot(snapshot)
    await process_frame
    var round_trip: Dictionary = restored.CaptureSnapshot()
    if round_trip.get("bases", []).size() != 1 or not round_trip.get("bases", [])[0].get("buildings", []).has("Wall"):
        push_error("Base state failed snapshot restore")
        quit(1)
        return
    # Return to the actual cleric encounter with the persistent settlement present.
    round_trip["floor"] = 3
    round_trip["highest_floor"] = 3
    round_trip["bases"][0]["floor"] = 3
    restored.RestoreSnapshot(round_trip)
    await process_frame
    world = restored.get_node("World")
    player = world.get_node("Player")
    for child in world.get_children():
        if str(child.name).begins_with("enemy-"):
            child.queue_free()
    var cleric: Node2D = world.get_node_or_null("Marker_cleric_encounter")
    if cleric == null:
        push_error("Sister Mara encounter was missing")
        quit(1)
        return
    player.global_position = cleric.global_position
    await process_frame
    restored.InteractNearest()
    await process_frame
    var after_cleric: Dictionary = restored.CaptureSnapshot()
    if not after_cleric.get("cleric_recruited", false) or not after_cleric.get("resurrection_rite_known", false):
        push_error("Cleric interaction did not grant the resurrection rite")
        quit(1)
        return

    # A recovered grave is revived through the camp UI. Two ash are an explicit consumed cost.
    after_cleric["characters"][0]["inventory"].append("Consecrated Ash")
    after_cleric["characters"][0]["inventory"].append("Consecrated Ash")
    restored.RestoreSnapshot(after_cleric)
    await process_frame
    world = restored.get_node("World")
    player = world.get_node("Player")
    for child in world.get_children():
        if str(child.name).begins_with("enemy-"):
            child.queue_free()
    restored.OpenBaseManagement()
    await process_frame
    if not _press(restored, "RITE ALTAR · 2 STONE + 2 ASH"):
        quit(1)
        return
    await process_frame
    var resurrection_seed: Dictionary = restored.CaptureSnapshot()
    var fallen: Dictionary = resurrection_seed["characters"][0].duplicate(true)
    fallen["id"] = "fallen-test"
    fallen["name"] = "Fallen Test"
    fallen["alive"] = false
    fallen["hp"] = 0.0
    fallen["inventory"] = []
    resurrection_seed["characters"].append(fallen)
    resurrection_seed["graves"].append({"id": "grave-fallen-test", "character_id": "fallen-test", "name": "Fallen Test", "floor": 3, "position": player.global_position, "cause": "smoke fixture", "recovered": true, "consumed": false, "loot_transferred": true, "loot": []})
    resurrection_seed["characters"][0]["inventory"].append("Keepsake")
    resurrection_seed["characters"][0]["inventory"].append("Consecrated Ash")
    resurrection_seed["characters"][0]["inventory"].append("Consecrated Ash")
    restored.RestoreSnapshot(resurrection_seed)
    await process_frame
    world = restored.get_node("World")
    player = world.get_node("Player")
    for child in world.get_children():
        if str(child.name).begins_with("enemy-"):
            child.queue_free()
    restored.OpenBaseManagement()
    await process_frame
    if not _press(restored, "RESURRECTION RITE"):
        quit(1)
        return
    await process_frame
    if not _press(restored, "REVIVE Fallen Test · 2 ASH"):
        quit(1)
        return
    await process_frame
    var resurrected: Dictionary = restored.CaptureSnapshot()
    var dead_character: Dictionary = resurrected["characters"][1]
    var revived_grave: Dictionary = resurrected["graves"][0]
    if not dead_character.get("alive", false) or not revived_grave.get("consumed", false) or resurrected["characters"][0]["inventory"].count("Consecrated Ash") != 0 or not resurrected["characters"][0]["inventory"].has("Keepsake"):
        push_error("Resurrection did not atomically consume ash/grave while preserving recovered keepsakes")
        quit(1)
        return
    paused = false
    restored.queue_free()
    await process_frame
    await process_frame
    # Returning releases all scene locals before the deferred collector runs.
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
    gc_probe = null
    print("PASS: base UI/building snapshot, active raid restart/integrity/timer, defender reward, cleric recruitment and ash/grave resurrection transaction")
    quit(0)
