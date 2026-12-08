extends SceneTree
## Compile check for BLOCK_SHADER: headless Godot reports no shader errors, so this opens a window,
## draws every textured block kind for ~1.5 s and quits.
## Run: godot --path /Users/janimatkala/dev/nethack/game -s res://tests/shader_check.gd 2>&1 | grep -iE "shader|error"; echo done
## Expected: only "done".

func _initialize() -> void:
	var v := LevelView.new()
	root.add_child(v)
	await process_frame
	var n := 80*21
	var t := PackedByteArray(); t.resize(n); t.fill(3)
	for x in 80: t[x] = 2
	t[5*80+5] = 4; t[5*80+6] = 7; t[3*80+8]=2
	t[4*80+5] = 1; t[6*80+5] = 1 # stone beside the corridor: rock and front_rock
	var f := PackedByteArray(); f.resize(n); f.fill(1)
	var c := Camera3D.new(); root.add_child(c); c.position = Vector3(6,6,10); c.rotation_degrees = Vector3(-50,0,0)
	var g := PackedByteArray(); g.resize(n)
	var m := PackedInt32Array(); m.resize(n); m.fill(-1)
	var ch := PackedInt32Array(); ch.resize(n)
	v.apply({"terrain":t,"flags":f,"hero":Vector2i(3,5),"chars":ch,"gclass":g,"color":g,"monsters":m,"lights":[]})
	await create_timer(1.5).timeout
	quit()
