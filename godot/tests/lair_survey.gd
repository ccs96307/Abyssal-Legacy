extends SceneTree
func _initialize():
	for s in [19371,852227,224779,446593,330059,71611,946943,952061,970187,987211,1000003,1015549,1031713,1049881,1070083,1088089,1105027,1130569,1150021,1171003]:
		var msg=load("res://tests/LairSurvey.cs").new().Check(s)
		if msg!="PASS": push_error(msg);quit(1);return
	print("PASS lair survey")
	quit(0)
