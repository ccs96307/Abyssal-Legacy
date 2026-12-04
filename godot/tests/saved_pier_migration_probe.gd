extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var result: String = load("res://tests/SavedPierMigrationProbe.cs").new().Check()
	if result.is_empty():
		print("PASS: saved pier migration")
		quit()
		return
	push_error("FAIL: " + result)
	quit(1)
