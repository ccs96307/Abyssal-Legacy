extends Node2D
## Small, deterministic camp motion controller. Register only movable art nodes;
## keep ropes, stakes, trunks, and ground layers out of prop registration.

const DAPPLE_SHADER: Shader = preload("res://Art/CampDapple.gdshader")
const PROP_SHADER: Shader = preload("res://Art/CampPropMotion.gdshader")

@export_range(0.0, 2.0, 0.01) var wind_amount: float = 1.0
@export_range(0.0, 1.0, 0.01) var dapple_amount: float = 0.65

## Shared camp clock. Runtime characters, props, and firelight read this value so
## their idle and ambient cycles stay phase-locked after scene entry.
var elapsed: float = 0.0
const FIRE_RATE := 1.0 / 9.0
const BANNER_RATE := 3.0
var fire_elapsed: float:
	get:
		return elapsed * FIRE_RATE
var _records: Array[Dictionary] = []
var _dapple_materials: Array[Dictionary] = []
var _shadow_sources: Array[Dictionary] = []
var _next_phase := 0.0

const CATEGORY_SWAY := {
	"tent": 0,
	"tree": 1,
	"flowers": 2,
	"banner": 3,
	"fire": 4,
	"clothesline": 5,
}

func _ready() -> void:
	process_priority = -5
	set_process(true)

## Register a sprite for category-specific UV deformation.
## Supply an optional grayscale mask: white deforms, black stays rigid.
## Tent ridge/stakes and pennant pole should be black in this mask.
func register_prop(item: CanvasItem, category: String, strength: float = 1.0, support_mask: Texture2D = null, reveal_enabled: bool = false) -> void:
	if not is_instance_valid(item):
		return
	var normalized_category := category.to_lower()
	if not CATEGORY_SWAY.has(normalized_category):
		push_warning("CampAtmosphere: unknown category '%s'" % category)
		return
	for record in _records:
		if record.node == item:
			return
	var material := ShaderMaterial.new()
	material.shader = PROP_SHADER
	material.set_shader_parameter("motion_category", CATEGORY_SWAY[normalized_category])
	material.set_shader_parameter("motion_strength", maxf(strength, 0.0))
	material.set_shader_parameter("motion_rate", BANNER_RATE if normalized_category == "banner" else 1.0)
	material.set_shader_parameter("phase_offset", _next_phase)
	material.set_shader_parameter("support_mask_enabled", support_mask != null)
	material.set_shader_parameter("traveler_reveal_enabled", reveal_enabled)
	if support_mask != null:
		material.set_shader_parameter("support_mask", support_mask)
	_records.append({"node": item, "old_material": item.material, "material": material,
		"is_fire": normalized_category == "fire"})
	item.material = material
	_next_phase += 1.618

## Add moving, soft leaf-shadow patches to a meadow/ground CanvasItem.
## Uses a private material copy and leaves the node transform untouched.
func register_dapple(item: CanvasItem, strength: float = 1.0) -> void:
	if not is_instance_valid(item):
		return
	for record in _dapple_materials:
		if record.node == item:
			return
	var material := ShaderMaterial.new()
	material.shader = DAPPLE_SHADER
	material.set_shader_parameter("shadow_strength", dapple_amount * maxf(strength, 0.0))
	material.set_shader_parameter("time_seconds", elapsed)
	var record := {"node": item, "old_material": item.material, "material": material, "strength": maxf(strength, 0.0)}
	_dapple_materials.append(record)
	item.material = material
	_update_shadow_uniforms(record)

## Add a projected canopy shadow in world pixels. The shadow falls toward +Y
## (the earth side in Godot's downward-positive screen coordinates).
func add_canopy_shadow(world_center: Vector2, world_radius: Vector2, strength: float = 1.0) -> void:
	if _shadow_sources.size() >= 8:
		push_warning("CampAtmosphere supports at most eight canopy shadow sources")
		return
	_shadow_sources.append({"center": world_center, "radius": world_radius.abs(), "strength": clampf(strength, 0.0, 1.0)})
	for record in _dapple_materials:
		_update_shadow_uniforms(record)

func clear_canopy_shadows() -> void:
	_shadow_sources.clear()
	for record in _dapple_materials:
		_update_shadow_uniforms(record)

func _update_shadow_uniforms(record: Dictionary) -> void:
	var centers := PackedVector2Array()
	var radii := PackedVector2Array()
	var strengths := PackedFloat32Array()
	for i in range(8):
		if i < _shadow_sources.size():
			centers.append(_shadow_sources[i].center)
			radii.append(_shadow_sources[i].radius)
			strengths.append(_shadow_sources[i].strength)
		else:
			centers.append(Vector2.ZERO)
			radii.append(Vector2.ZERO)
			strengths.append(0.0)
	var material: ShaderMaterial = record.material
	material.set_shader_parameter("shadow_centers", centers)
	material.set_shader_parameter("shadow_radii", radii)
	material.set_shader_parameter("source_strengths", strengths)
	material.set_shader_parameter("shadow_count", _shadow_sources.size())

func unregister_prop(item: CanvasItem) -> void:
	for i in range(_records.size() - 1, -1, -1):
		var record: Dictionary = _records[i]
		if record.node == item:
			if is_instance_valid(item) and item.material == record.material:
				item.material = record.old_material
			_records.remove_at(i)

func unregister_dapple(item: CanvasItem) -> void:
	for i in range(_dapple_materials.size() - 1, -1, -1):
		var record: Dictionary = _dapple_materials[i]
		if record.node == item:
			if is_instance_valid(item) and item.material == record.material:
				item.material = record.old_material
			_dapple_materials.remove_at(i)

func clear_props() -> void:
	for record in _records:
		if is_instance_valid(record.node) and record.node.material == record.material:
			record.node.material = record.old_material
	_records.clear()
	for record in _dapple_materials:
		if is_instance_valid(record.node) and record.node.material == record.material:
			record.node.material = record.old_material
	_dapple_materials.clear()
	clear_canopy_shadows()

func _exit_tree() -> void:
	clear_props()

func _process(delta: float) -> void:
	elapsed += delta
	# A slow prevailing breeze plus a rounded, shared gust every ~9 seconds.
	var gust_cycle := fposmod(elapsed + 1.7, 9.0)
	var gust := exp(-pow((gust_cycle - 5.5) / 1.15, 2.0))
	var breeze := 0.52 + 0.16 * sin(elapsed * TAU * 0.5) + 0.58 * gust
	for i in range(_records.size() - 1, -1, -1):
		var record: Dictionary = _records[i]
		if not is_instance_valid(record.node):
			_records.remove_at(i)
			continue
		var material: ShaderMaterial = record.material
		material.set_shader_parameter("time_seconds", elapsed)
		material.set_shader_parameter("wind_amount", wind_amount * breeze)
		if record.is_fire:
			material.set_shader_parameter("flame_time", fire_elapsed)
	for i in range(_dapple_materials.size() - 1, -1, -1):
		var record: Dictionary = _dapple_materials[i]
		if not is_instance_valid(record.node):
			_dapple_materials.remove_at(i)
			continue
		(record.material as ShaderMaterial).set_shader_parameter("time_seconds", elapsed)

