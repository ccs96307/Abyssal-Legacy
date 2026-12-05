extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var probe = load("res://tests/StoredTownAccessProbe.cs").new()
	var inputs: Array[String] = []
	var snapshot_dir := OS.get_environment("TOWN_SNAPSHOT_DIR")
	if not snapshot_dir.is_empty() and DirAccess.dir_exists_absolute(snapshot_dir):
		for file_name in DirAccess.get_files_at(snapshot_dir):
			if file_name.get_extension().to_lower() != "json":
				continue
			var count := inputs.size()
			_append_world(inputs, FileAccess.get_file_as_string(snapshot_dir.path_join(file_name)))
			if inputs.size() == count:
				push_error("Invalid world fixture " + file_name)
				quit(1)
				return
	if inputs.is_empty():
		if not snapshot_dir.is_empty():
			push_error("No worlds in requested fixture directory")
			quit(1)
			return
		var result: String = probe.Check("")
		if result.is_empty():
			print("PASS: stored town access (generated fixture)")
			quit()
		else:
			push_error("FAIL: " + result)
			quit(1)
		return
	for raw_world in inputs:
		var result: String = probe.Check(raw_world)
		if not result.is_empty():
			push_error("FAIL: " + result)
			quit(1)
			return
	print("PASS: stored town access (", inputs.size(), " snapshots)")
	quit()

func _append_world(inputs: Array[String], text: String) -> void:
	if text.is_empty():
		return
	var parsed = JSON.parse_string(text)
	if parsed is Dictionary:
		var runtime = parsed.get("runtimeState", {})
		if runtime is Dictionary and runtime.has("main.overworld_state"):
			var snapshot = runtime.get("main.overworld_state", "")
			if snapshot is String and not snapshot.is_empty():
				inputs.append(snapshot)
			return
		# TOWN_SNAPSHOT_DIR may contain either world snapshots or campaign wrappers.
	if parsed is Dictionary and parsed.has("seed") and parsed.has("towns"):
		inputs.append(text)
