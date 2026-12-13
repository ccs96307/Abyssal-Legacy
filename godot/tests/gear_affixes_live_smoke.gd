extends SceneTree

var save_path := "/tmp/abyssal-gear-affixes-%d/world.json" % OS.get_process_id()

func _initialize() -> void:
	call_deferred("_run")

func _check(ok: bool, why: String) -> bool:
	if ok: return true
	push_error(why)
	quit(1)
	return false

func _game() -> Node:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	main.WorldSeed = 5904289
	var bridge := main.get_node("PersistenceBridge")
	bridge.RestoreOnReady = false
	bridge.SaveOnExit = false
	bridge.SetSavePathOverride(save_path)
	root.add_child(main)
	return main

func _blade_colors_are_isolated(player: Node) -> bool:
	var sprite: AnimatedSprite2D = player.get_node("RpgMakerSprite")
	var frame := sprite.sprite_frames.get_frame_texture("attack_down", 3) as AtlasTexture
	var recolored_image := frame.atlas.get_image()
	var original_image := (load("res://Assets/Art/SwordReference/Combat/slash_attack.png") as Texture2D).get_image()
	var mask_image := (load("res://Assets/Art/SwordReference/Combat/slash_blade_mask.png") as Texture2D).get_image()
	for image: Image in [recolored_image, original_image, mask_image]: image.convert(Image.FORMAT_RGBA8)
	var recolored := recolored_image.get_data()
	var original := original_image.get_data()
	var mask := mask_image.get_data()
	if recolored.size() != original.size() or mask.size() != original.size(): return false
	var changed := [0, 0, 0, 0]
	for i in range(0, original.size(), 4):
		if recolored[i + 3] != original[i + 3]: return false
		var color_changed := recolored[i] != original[i] or recolored[i + 1] != original[i + 1] or recolored[i + 2] != original[i + 2]
		if not color_changed: continue
		if mask[i + 3] == 0: return false
		var row := int(i / (4.0 * 768 * 128))
		changed[row] += 1
	return changed.all(func(count: int) -> bool: return count > 0)

func _run() -> void:
	var main := _game()
	main.StartNewWorld("Gear QA")
	await process_frame
	var armor: String = main.CreateGearInstance("Chitin Mail", "test-mail", 3)
	var shield: String = main.CreateGearInstance("Aegis Buckler", "test-shield", 3)
	var ring: String = main.CreateGearInstance("Ember Band", "test-ring", 3)
	var sword: String = main.CreateGearInstance("Rustbound Sword", "test-sword", 3)
	var snapshot: Dictionary = main.CaptureSnapshot()
	if not _check(snapshot.gear_rolls.has(shield) and JSON.parse_string(snapshot.gear_rolls[shield]).Slot == "offhand"
		and snapshot.gear_rolls.has(ring) and JSON.parse_string(snapshot.gear_rolls[ring]).Slot == "ring",
		"The shield and ring must use their distinct loot pools and equipment slots"): return
	var hero: Dictionary = snapshot.characters[0]
	hero.equipment.weapon = sword
	snapshot.weapon_rolls[sword] = JSON.stringify({"BaseName":"Rustbound Sword","Affixes":["ember"]})
	hero.equipment.chest = armor
	hero.equipment.offhand = shield
	hero.equipment.ring = ring
	snapshot.gear_rolls[armor] = JSON.stringify({"BaseName":"Chitin Mail","Slot":"chest","Affixes":["stout"]})
	snapshot.gear_rolls[shield] = JSON.stringify({"BaseName":"Aegis Buckler","Slot":"offhand","Affixes":["bastion"]})
	snapshot.gear_rolls[ring] = JSON.stringify({"BaseName":"Ember Band","Slot":"ring","Affixes":["sapphire"]})
	hero.mana = 47.0
	main.RestoreSnapshot(snapshot)
	await process_frame
	var player := main.get_node("World/Player")
	if DisplayServer.get_name() != "headless":
		if not _check(_blade_colors_are_isolated(player),
			"Prefix blade color must change all four facings without tinting any character pixels"): return
		print("PASS: prefix tint changes only metal in all four facings")
	var health = player.get_node("Health")
	if not _check(health.MaxHealth == hero.max_hp + 8 and is_equal_approx(health.DamageReduction, .36)
		and main.get_node("World/Player").DodgeCost > 0,
		"Armor and shield affixes did not alter live stats, or gear broke dodge cost"): return
	health.Restore(health.MaxHealth, health.MaxHealth)
	snapshot = main.CaptureSnapshot()
	var bridge := main.get_node("PersistenceBridge")
	if not _check(bridge.SaveSnapshot(snapshot), "Gear-buffed life and mana could not be saved"): return
	main.queue_free()
	await process_frame
	main = _game()
	if not _check(main.get_node("PersistenceBridge").RestoreFromDisk(), "Gear save could not be loaded"): return
	await process_frame
	var loaded: Dictionary = main.CaptureSnapshot()
	var found: Dictionary = loaded.characters[0]
	if not _check(found.max_hp == snapshot.characters[0].max_hp and found.hp == found.max_hp and found.mana >= 47
		and found.equipment == snapshot.characters[0].equipment and loaded.gear_rolls == snapshot.gear_rolls,
		"Reopening changed gear mods, max life, mana, or an equipped reference"): return
	print("PASS: armor, shield and ring retain live buffs across disk reload")
	quit(0)
