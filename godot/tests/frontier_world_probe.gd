extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var result: String = load("res://tests/FrontierWorldProbe.cs").new().Check()
	print(result)
	if not result.begins_with("PASS:"):
		push_error(result)
		quit(1)
		return
	if OS.has_environment("TOWN_SWEEP"):
		var seeds = [19371,20261205,917,45271,217967,224779,273643,330059,446593]
		if OS.has_environment("EXTRA_TOWN_SEED"): seeds.append(int(OS.get_environment("EXTRA_TOWN_SEED")))
		for seed_value in seeds:
			result=load("res://tests/FrontierWorldProbe.cs").new().Sweep(seed_value)
			print(result)
			if not result.begins_with("PASS:"):
				quit(1)
				return
	quit()
