extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var probe = load("res://tests/TownSnapshotProbe.cs").new()
	var failure: String = probe.Check()
	if not failure.is_empty():
		push_error(failure)
		quit(1)
		return
	print("Town snapshot storage round-trip passed")
	quit(0)
