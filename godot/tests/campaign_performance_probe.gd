extends "res://tests/town_bridge_walk.gd"

# Compare builds using the same resolution, renderer, seed and frame pacing.
# Measurements are wall times. Simulation advances by one step with --fixed-fps 60.
func sample_frames(period: String) -> void:
	await tick(20)
	var intervals: Array[int] = []
	var previous := Time.get_ticks_usec()
	for frame in 240:
		await process_frame
		var now := Time.get_ticks_usec()
		intervals.append(now - previous)
		previous = now
	intervals.sort()
	print("FRAME_US ", period, " n=", intervals.size(), " median=", intervals[119],
		" p95=", intervals[227], " p99=", intervals[237], " max=", intervals.back(),
		" draw_calls=", RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_DRAW_CALLS_IN_FRAME))

func run():
	var seed_text := OS.get_environment("TOWN_SEED")
	var seed := 71611 if seed_text.is_empty() else seed_text.to_int()
	var town_id := OS.get_environment("MARKET_TOWN")
	if town_id.is_empty(): town_id = "frontier-36"
	var main = load("res://Scenes/Main.tscn").instantiate()
	main.WorldSeed = seed
	var persistence = main.get_node("PersistenceBridge")
	persistence.RestoreOnReady = false
	persistence.SaveOnExit = false
	persistence.SetSavePathOverride("/tmp/campaign-performance-%d/campaign.json" % OS.get_process_id())
	root.add_child(main)
	await tick(5)
	var start := Time.get_ticks_usec()
	main.StartNewWorld("Performance")
	print("START_WORLD_US ", Time.get_ticks_usec() - start, " seed=", seed)
	await tick(80)
	start = Time.get_ticks_usec()
	if not main.VisitCampaignTown(town_id): return fail("Town missing on seed %d: %s" % [seed, town_id])
	print("VISIT_TOWN_US ", Time.get_ticks_usec() - start, " town=", town_id)
	await tick(40)
	await sample_frames("day")
	await key(KEY_N)
	await key(KEY_N)
	await tick(185)
	await sample_frames("night")
	quit()
