extends SceneTree

const SAVE_PATH := "/tmp/abyssal-legacy-persistence-bridge-smoke/world.json"
const OLD_ROOT := "/tmp/abyssal-legacy-migration-smoke/Project Abyssal Legacy"
const NEW_ROOT := "/tmp/abyssal-legacy-migration-smoke/Abyssal Legacy"

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var args := OS.get_cmdline_user_args()
	var phase := args[0] if args.size() > 0 else "write"
	if phase == "write":
		await _write_phase()
	elif phase == "read":
		await _read_phase()
	elif phase == "migrate":
		await _migration_phase()
	else:
		push_error("Unknown phase argument: " + phase)
		quit(2)

func _write_phase() -> void:
	_clear_directory(OLD_ROOT)
	_clear_directory(NEW_ROOT)
	DirAccess.make_dir_recursive_absolute(SAVE_PATH.get_base_dir())
	for suffix in ["", ".tmp", ".bak", ".bak.tmp", ".restore.tmp"]:
		var p: String = SAVE_PATH + str(suffix)
		if FileAccess.file_exists(p): DirAccess.remove_absolute(p)

	var first := _make_main(false)
	root.add_child(first)
	await process_frame
	first.StartNewWorld("Mira")
	await process_frame
	var bridge = first.get_node("PersistenceBridge")
	bridge.SaveOnExit = false # Keep the hand-built fixture as the final snapshot in this test process.
	var snapshot: Dictionary = _fixture()
	var created: Dictionary = first.CaptureSnapshot()
	snapshot.world_id = created.world_id
	snapshot.world_seed = created.world_seed
	if not bridge.SaveSnapshot(snapshot):
		push_error("Bridge refused valid fixture: " + bridge.GetLastError())
		quit(1)
		return
	if bridge.GetCurrentRevision() != 2:
		push_error("Expected event autosave plus fixture save to reach revision 2")
		quit(1)
		return
	first.queue_free()
	await process_frame
	DirAccess.make_dir_recursive_absolute(OLD_ROOT + "/saves/abyssal-legacy/autosave")
	DirAccess.make_dir_recursive_absolute(OLD_ROOT + "/saves/abyssal-legacy/backup-only")
	DirAccess.make_dir_recursive_absolute(OLD_ROOT + "/saves/abyssal-legacy/newer-slot")
	DirAccess.make_dir_recursive_absolute(NEW_ROOT)
	for path in [OLD_ROOT + "/saves/abyssal-legacy/autosave/world.json", OLD_ROOT + "/saves/abyssal-legacy/autosave/world.json.bak"]:
		if FileAccess.file_exists(path): DirAccess.remove_absolute(path)
	DirAccess.copy_absolute(SAVE_PATH, OLD_ROOT + "/saves/abyssal-legacy/autosave/world.json")
	DirAccess.copy_absolute(SAVE_PATH, OLD_ROOT + "/saves/abyssal-legacy/autosave/world.json.bak")
	DirAccess.copy_absolute(SAVE_PATH, OLD_ROOT + "/saves/abyssal-legacy/backup-only/world.json.bak")
	DirAccess.copy_absolute(SAVE_PATH, OLD_ROOT + "/saves/abyssal-legacy/newer-slot/world.json")
	DirAccess.make_dir_recursive_absolute(NEW_ROOT + "/saves/abyssal-legacy/newer-slot")
	var newer_backup := FileAccess.open(NEW_ROOT + "/saves/abyssal-legacy/newer-slot/world.json.bak", FileAccess.WRITE)
	newer_backup.store_string("newer-backup")
	newer_backup.close()
	var old_settings := FileAccess.open(OLD_ROOT + "/settings.cfg", FileAccess.WRITE)
	old_settings.store_string("legacy-settings")
	old_settings.close()
	var old_audio := FileAccess.open(OLD_ROOT + "/audio.cfg", FileAccess.WRITE)
	old_audio.store_string("legacy-audio")
	old_audio.close()
	var new_settings := FileAccess.open(NEW_ROOT + "/settings.cfg", FileAccess.WRITE)
	new_settings.store_string("new-settings")
	new_settings.close()

	var migration_output: Array[String] = []
	var migration_status: int = OS.execute(OS.get_executable_path(), ["--headless", "--path", ProjectSettings.globalize_path("res://"), "--script", "res://tests/persistence_bridge_process_smoke.gd", "--", "migrate"], migration_output, true)
	if migration_status != 0:
		push_error("Isolated legacy migration failed (%d): %s" % [migration_status, "\n".join(migration_output)])
		quit(1)
		return

	var output: Array[String] = []
	var project: String = ProjectSettings.globalize_path("res://")
	var status: int = OS.execute(OS.get_executable_path(), ["--headless", "--path", project, "--script", "res://tests/persistence_bridge_process_smoke.gd", "--", "read"], output, true)
	if status != 0:
		push_error("Fresh-process Main/bridge restore failed (%d): %s" % [status, "\n".join(output)])
		quit(1)
		return
	print("PASS: Main bridge autosaves and a separate Godot process restores the full snapshot")
	quit(0)

func _clear_directory(path: String) -> void:
	if not DirAccess.dir_exists_absolute(path): return
	var dir := DirAccess.open(path)
	if dir == null: return
	for name in dir.get_files(): DirAccess.remove_absolute(path.path_join(name))
	for name in dir.get_directories(): _clear_directory(path.path_join(name))
	DirAccess.remove_absolute(path)

func _migration_phase() -> void:
	var migrated := _make_main(false, false)
	migrated.get_node("PersistenceBridge").SetMigrationPathOverridesForTests(OLD_ROOT, NEW_ROOT)
	root.add_child(migrated)
	await process_frame
	var bridge = migrated.get_node("PersistenceBridge")
	var continue_button: Button = migrated.find_child("Continue", true, false) as Button
	if continue_button is not Button or not continue_button.visible:
		push_error("Migrated save did not enable the title Continue action")
		quit(1)
		return
	continue_button.pressed.emit()
	if not migrated.HasStarted or migrated.CurrentFloor != 4:
		push_error("Migrated legacy save could not be continued (started=%s floor=%s status=%s): %s" % [migrated.HasStarted, migrated.CurrentFloor, bridge.GetLastLoadStatus(), bridge.GetLastError()])
		quit(1)
		return
	var migrated_world := NEW_ROOT + "/saves/abyssal-legacy/autosave/world.json"
	if not FileAccess.file_exists(migrated_world) or not FileAccess.file_exists(migrated_world + ".bak"):
		push_error("Migration did not copy primary and recovery sibling")
		quit(1)
		return
	var cfg := FileAccess.get_file_as_string(NEW_ROOT + "/settings.cfg")
	if cfg != "new-settings" or FileAccess.get_file_as_string(NEW_ROOT + "/audio.cfg") != "legacy-audio":
		push_error("Migration overwrote newer settings or missed the legacy audio config")
		quit(1)
		return
	if FileAccess.file_exists(NEW_ROOT + "/saves/abyssal-legacy/newer-slot/world.json") or FileAccess.get_file_as_string(NEW_ROOT + "/saves/abyssal-legacy/newer-slot/world.json.bak") != "newer-backup":
		push_error("Migration mixed a legacy primary into a newer backup-only destination slot")
		quit(1)
		return
	var backup_only := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	backup_only.WorldSeed = 5904289
	var backup_bridge = backup_only.get_node("PersistenceBridge")
	backup_bridge.RestoreOnReady = false
	backup_bridge.SaveOnExit = false
	backup_bridge.SaveSlot = "backup-only"
	backup_bridge.SetMigrationPathOverridesForTests(OLD_ROOT, NEW_ROOT)
	root.add_child(backup_only)
	await process_frame
	var backup_status: int = backup_bridge.GetLastLoadStatus()
	if backup_status != 2 or not backup_bridge.RestoreFromDisk() or backup_only.CurrentFloor != 4:
		push_error("Backup-only legacy slot did not migrate and recover (floor=%s status=%s error=%s)" % [backup_only.CurrentFloor, backup_bridge.GetLastLoadStatus(), backup_bridge.GetLastError()])
		quit(1)
		return
	print("PASS: legacy save/config migration, recovery sibling and Continue restore are isolated")
	quit(0)

func _read_phase() -> void:
	var second := _make_main(true)
	root.add_child(second)
	await process_frame
	await process_frame
	if not second.HasStarted or second.CurrentFloor != 4:
		push_error("Bridge did not hydrate Main on startup: " + second.get_node("PersistenceBridge").GetLastError())
		quit(1)
		return
	var restored: Dictionary = second.CaptureSnapshot()
	if restored.get("world_id", "").length() != 32 or restored.world_seed != 5904289:
		push_error("World identity/seed did not survive the restart")
		quit(1)
		return
	var chars: Array = restored.characters
	if chars.size() != 2 or chars[1].id != "character-002" or chars[1].inventory != ["Healing Draught", "Keepsake of the First Descent"]:
		push_error("Character identity or inventory did not survive the restart")
		quit(1)
		return
	if chars[0].attribute_points != 10 or chars[1].energy != 13 or chars[1].dexterity != 11 \
			or chars[1].attribute_points != 3 or absf(chars[1].mana - 22.5) > 0.25:
		push_error("Character attributes or mana did not survive the restart")
		quit(1)
		return
	if chars[0].alive or restored.graves.size() != 2 or restored.graves[0].loot != ["Old Iron Sword"]:
		push_error("Dead character / grave / grave loot did not survive the restart")
		quit(1)
		return
	if not restored.graves[1].consumed or restored.graves[1].loot_transferred:
		push_error("Independent grave consumed / loot-transferred state did not survive the restart")
		quit(1)
		return
	var marker_ids := []
	for marker in restored.persistent_markers: marker_ids.append(marker.id)
	if not marker_ids.has("camp-safe-1") or not marker_ids.has("camp-stone-4") \
			or restored.floors["1"].objective != 4 or restored.floors["4"].altars != [1, 3]:
		push_error("Persistent markers or per-floor progress did not survive the restart")
		quit(1)
		return
	if restored.potion_count != 2 or not restored.portal_network_active or restored.player_position.distance_to(Vector2(504, 504)) > 1:
		push_error("Session flags / clamped position did not survive the restart: %s" % restored.player_position)
		quit(1)
		return
	if restored.bases.size() != 1:
		push_error("Base record did not survive the restart")
		quit(1)
		return
	var base: Dictionary = restored.bases[0]
	if base.id != "base-home" or base.floor != 3 or base.integrity != 73 or base.destroyed or base.buildings != ["Hearth", "Resurrection Altar"] or base.storage != ["Ash", "Timber"] or base.residents != ["Tarin", "Mira"]:
		push_error("Base state did not survive the restart")
		quit(1)
		return
	if restored.cleric_recruited or not restored.resurrection_rite_known or not is_equal_approx(restored.raid_countdown, 23.625) or not restored.raid_warning_sent:
		push_error("Resurrection / raid runtime state did not survive the restart")
		quit(1)
		return
	var explored: Array = restored.floors["4"].explored
	if chars[1].equipment.get("weapon", "") != "Ashen Blade" or not explored.has(Vector2i(5, 7)) or not explored.has(Vector2i(6, 7)):
		push_error("Equipment or saved explored fog cells did not survive the restart")
		quit(1)
		return
	if restored.bases[0].worker != "Tarin" or restored.bases[0].stock != 4:
		push_error("Camp worker or stock did not survive the restart")
		quit(1)
		return

	var bridge = second.get_node("PersistenceBridge")
	var invalid := restored.duplicate(true)
	invalid.characters[1].hp = -1
	if bridge.SaveSnapshot(invalid):
		push_error("Invalid character health was accepted")
		quit(1)
		return
	var stillValid: Dictionary = bridge.LoadSnapshot()
	if stillValid.characters[1].hp < 0 or stillValid.world_id != restored.world_id:
		push_error("Rejected data changed the committed save")
		quit(1)
		return
	print("PASS: characters, graves, bases, floor progress, markers, raid state and flags survive restart; invalid data is rejected")
	quit(0)

func _make_main(restore: bool, use_save_override: bool = true) -> Node:
	var scene := load("res://Scenes/Main.tscn") as PackedScene
	var main := scene.instantiate()
	main.WorldSeed = 5904289
	var bridge = main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = restore
	if use_save_override: bridge.SetSavePathOverride(SAVE_PATH)
	return main

func _fixture() -> Dictionary:
	return {
		"schema_version": 1, "world_id": "", "world_seed": 922337, "floor": 4, "highest_floor": 4,
		"active_character_id": "character-002", "potion_count": 2, "portal_network_active": true, "completion_recorded": false,
		"cleric_recruited": false, "resurrection_rite_known": true, "raid_countdown": 23.625, "raid_warning_sent": true,
		"player_position": Vector2(504, 504), "characters": [
			{"id":"character-001","name":"Mira","alive":false,"floor":2,"position":Vector2(89,144),"hp":0,"max_hp":84,"strength":9,"vitality":8,"damage":17,"level":3,"xp":12,"xp_next":90,"talent":"Iron Will","inventory":[]},
			{"id":"character-002","name":"Tarin","alive":true,"floor":4,"position":Vector2(504,504),"hp":62,"max_hp":78,"strength":11,"dexterity":11,"vitality":10,"energy":13,"attribute_points":3,"mana":22.5,"damage":21,"level":2,"xp":8,"xp_next":60,"talent":"Keen Edge","inventory":["Healing Draught","Keepsake of the First Descent"],"equipment":{"weapon":"Ashen Blade"}},
		],
		"graves": [
			{"id":"grave-character-001","character_id":"character-001","name":"Mira","floor":2,"position":Vector2(89,144),"cause":"Goblin Captain","recovered":false,"loot":["Old Iron Sword"]},
			{"id":"grave-character-002","character_id":"character-002","name":"Tarin","floor":3,"position":Vector2(210,330),"cause":"Old wound","recovered":false,"consumed":true,"loot_transferred":false,"loot":["Lost Token"]},
		],
		"history": ["World founded.", "Mira fell on Floor 2."],
		"floors": {
			"0":{"objective":0,"stable":true,"generation":0,"boss_defeated":false,"altars":[]},
			"1":{"objective":4,"stable":true,"generation":1,"boss_defeated":false,"altars":[]},
			"2":{"objective":2,"stable":false,"generation":2,"boss_defeated":false,"altars":[]},
			"4":{"objective":1,"stable":false,"generation":0,"boss_defeated":false,"altars":[1,3],"explored":[Vector2i(5,7),Vector2i(6,7)]},
		},
		"dead_enemy_ids":["enemy-2-0-1"], "collected_item_ids":["relic-crypt-west"],
		"persistent_markers":[
			{"id":"camp-safe-1","floor":1,"kind":"camp","name":"Lantern Camp","detail":"Rest under warm light.","position":Vector2(224,311),"icon":"res://Assets/Art/Icons/relic.png","used":false},
			{"id":"camp-stone-4","floor":4,"kind":"camp","name":"Stone Refuge","detail":"An old refuge persists.","position":Vector2(290,470),"icon":"res://Assets/Art/Icons/relic.png","used":true},
		],
		"bases":[{"id":"base-home","name":"Mira's Refuge","floor":3,"position":Vector2(250,390),"integrity":73,"destroyed":false,"buildings":["Hearth","Resurrection Altar"],"storage":["Ash","Timber"],"residents":["Tarin","Mira"],"worker":"Tarin","stock":4}],
	}
