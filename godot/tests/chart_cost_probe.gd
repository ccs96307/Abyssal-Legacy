extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var result: String = load("res://tests/ChartCostProbe.cs").new().Run()
	print(result)
	quit(0 if result.begins_with("PASS") else 1)
