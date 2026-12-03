extends SceneTree

func _initialize():
	var probe = load("res://tests/TownRoofBreachProbe.cs").new()
	var problem: String = probe.Check()
	if not problem.is_empty():
		push_error(problem)
		quit(1)
	else:
		quit()
