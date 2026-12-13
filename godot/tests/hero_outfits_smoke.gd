extends SceneTree

const MODULES = {
	"ridgewalker": ["hood", "Ratfang Dagger", 0.23],
	"forgeguard": ["helm", "Ironbound Blade", 0.39],
	"runekeeper": ["hat", "Wayfarer Staff", 0.12],
}
const SLOTS = ["head", "chest", "hands", "feet"]

func _initialize() -> void:
	call_deferred("_run")

func _ticks(count := 3) -> void:
	for i in count: await process_frame

func _check(result: bool, message: String) -> bool:
	if result: return true
	push_error(message)
	quit(1)
	return false

func _push_button(parent: Node, id: String) -> bool:
	var button := parent.find_child(id, true, false) as Button
	if not _check(button != null and button.is_visible_in_tree(), "Missing " + id): return false
	button.pressed.emit()
	await _ticks()
	return true

func _visible_pieces(hero: AnimatedSprite2D, id: String, state: String, row: int) -> bool:
	var prefixes: Array = [MODULES[id][0], "chest", "gloves", "boots"]
	for index in range(SLOTS.size()):
		var layer := hero.get_node("Wardrobe_" + SLOTS[index]) as Sprite2D
		if layer.texture == null or (state != "dodge" and not layer.is_visible_in_tree()): return false
		var wanted: String = prefixes[index] + "_" + id + "_" + state
		if not layer.texture.resource_path.get_file().begins_with(wanted): return false
		if layer.region_rect.position != Vector2(hero.frame * 128, row * 128): return false
		if state != "dodge" and not layer.texture.get_image().get_region(Rect2i(layer.region_rect)).get_used_rect().has_area(): return false
	return true

func _run() -> void:
	var main := (load("res://Scenes/Main.tscn") as PackedScene).instantiate()
	var persistence := main.get_node("PersistenceBridge")
	persistence.RestoreOnReady = false
	persistence.SaveOnExit = false
	persistence.SetSavePathOverride(ProjectSettings.globalize_path("user://outfit-review-%d/world.json" % OS.get_process_id()))
	root.add_child(main)
	await _ticks()
	main.StartNewWorld("Outfit review")
	await _ticks(10)
	var starting: Dictionary = main.CaptureSnapshot().characters[0].equipment.duplicate()
	if not await _push_button(main, "SettingsGear"): return
	if not await _push_button(main, "EnterArmory"): return
	var workshop := main.get_node("WorkshopSession")
	var player := workshop.get_node("World/Player")
	var health := player.get_node("Health")
	var initial_dodge: float = player.DodgeCost
	var initial_crit: float = player.MeleeCriticalChance
	var initial_life: float = health.MaxHealth
	var mana_bar := workshop.find_child("ManaBar", true, false) as Range
	var initial_mana := mana_bar.max_value
	var sprite := player.get_node("RpgMakerSprite") as AnimatedSprite2D
	var animator := workshop.get_node("World/Player/RpgMakerCharacterAnimator") as RpgMakerCharacterAnimator
	var portrait := workshop.find_child("ArmoryPortrait", true, false) as TextureRect
	var portraits: Dictionary = {}
	for id: String in MODULES:
		if not await _push_button(workshop, "ArmoryOutfit_" + id): return
		var equipped: Dictionary = workshop.CaptureSnapshot().characters[0].equipment
		if not _check(equipped.weapon == MODULES[id][1] and equipped.get("offhand", "") == ("" if id == "runekeeper" else "Aegis Buckler"),
			id + " has incorrect weapon or shield"): return
		if not _check(is_equal_approx(health.DamageReduction, MODULES[id][2]),
			id + " armor not reflected in combat stats"): return
		match id:
			"ridgewalker":
				if not _check(is_equal_approx(player.MeleeCriticalChance, initial_crit + .02)
					and is_equal_approx(player.DodgeCost, initial_dodge * .9), "Ridgewalker garment modifiers missing"): return
			"forgeguard":
				if not _check(is_equal_approx(health.MaxHealth, initial_life + 6)
					and is_equal_approx(player.DodgeCost, initial_dodge * 1.08), "Forgeguard garment modifiers missing"): return
			"runekeeper":
				if not _check(is_equal_approx(mana_bar.max_value, initial_mana + 14)
					and is_equal_approx(player.StaminaRecoveryMultiplier, 1.12), "Runekeeper garment modifiers missing"): return
		var family: Dictionary = {}
		for direction in range(4):
			var digest := hash(portrait.texture.get_image().get_data())
			family[digest] = true
			portraits[digest] = true
			if not await _push_button(workshop, "ArmoryTurnRight"): return
		if not _check(family.size() == 4, id + " mirror repeats a facing"): return
		if not await _push_button(workshop, "TryArmoryLoadout"): return
		animator.Face(Vector2.DOWN)
		await _ticks()
		if not _check(_visible_pieces(sprite, id, "idle", 0), id + " stand does not use fitted pieces"): return
		Input.action_press("move_right")
		await _ticks(6)
		if not _check(_visible_pieces(sprite, id, "walk", 2), id + " walk clothing mismatch"): return
		Input.action_release("move_right")
		await _ticks(5)
		animator.PlayAction("dodge", Vector2.LEFT)
		await _ticks(8)
		if not _check(_visible_pieces(sprite, id, "dodge", 1), id + " roll clothing mismatch"): return
		await _ticks(35)
		animator.PlayAttack(Vector2.UP)
		await _ticks(17)
		if not _check(_visible_pieces(sprite, id, "attack", 3), id + " attack clothing mismatch"): return
		await _ticks(35)
		if not await _push_button(workshop, "SettingsGear"): return
		if not await _push_button(workshop, "EnterArmory"): return
	if not _check(portraits.size() == 12, "Duplicate character fitting views"): return
	if not await _push_button(workshop, "ArmorySlot_head"): return
	if not await _push_button(workshop, "Armory_ForgeguardHelm"): return
	var mixed: Dictionary = workshop.CaptureSnapshot().characters[0].equipment
	if not _check(mixed.head == "Forgeguard Helm" and mixed.chest == "Runekeeper Robe", "Mix-and-match failed"): return
	if not await _push_button(workshop, "CloseArmory"): return
	if not await _push_button(workshop, "SettingsGear"): return
	if not await _push_button(workshop, "LeaveWorkshop"): return
	if not _check(main.CaptureSnapshot().characters[0].equipment == starting, "Trial altered campaign gear"): return
	print("PASS: Twelve unique mirror views, combat stats, fitted idle/walk/roll/attack, mix-and-match and campaign isolation.")
	main.queue_free()
	await _ticks()
	quit()
