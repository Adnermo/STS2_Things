extends SceneTree

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var shader := load("res://shaders/monsters/imagination_beast_doodle.gdshader") as Shader
	if shader == null:
		push_error("Failed to load imagination_beast_doodle.gdshader")
		quit(2)
		return
	var mat := load("res://materials/monsters/imagination_beast_doodle.tres") as ShaderMaterial
	if mat == null:
		push_error("Failed to load imagination_beast_doodle.tres")
		quit(3)
		return

	# Verify exact shader parameters exist and respond to SetShaderParameter
	var tex_img := Image.load_from_file(ProjectSettings.globalize_path("res://tools/ImaginationBeastRig/work/imagination_beast_clean.png"))
	if tex_img == null:
		push_error("Failed to load imagination_beast_clean.png")
		quit(4)
		return
	var tex := ImageTexture.create_from_image(tex_img)

	var vp := SubViewport.new()
	vp.size = Vector2i(1440, 840)
	vp.disable_3d = true
	vp.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	get_root().add_child(vp)

	var bg := ColorRect.new()
	bg.color = Color(0.08, 0.10, 0.16, 1.0)
	bg.size = Vector2(1440, 840)
	vp.add_child(bg)

	var configs := [
		{"title": "Stage 0: starry=0.0, surge=0.0", "pos": Vector2(10, 10), "starry": 0.0, "surge": 0.0, "t": 1.2},
		{"title": "Stage 1.5: starry=0.5, surge=0.0", "pos": Vector2(730, 10), "starry": 0.5, "surge": 0.0, "t": 2.4},
		{"title": "Stage 3: starry=1.0, surge=0.0", "pos": Vector2(10, 430), "starry": 1.0, "surge": 0.0, "t": 3.6},
		{"title": "Paint Surge: starry=1.0, surge=0.9", "pos": Vector2(730, 430), "starry": 1.0, "surge": 0.9, "t": 4.2},
	]
	for cfg in configs:
		var m := mat.duplicate() as ShaderMaterial
		m.set_shader_parameter("h", 1.0)
		m.set_shader_parameter("starry_intensity", cfg["starry"])
		m.set_shader_parameter("paint_surge", cfg["surge"])
		m.set_shader_parameter("flow_speed", 1.0)
		m.set_shader_parameter("time_sec", cfg["t"])

		var r := TextureRect.new()
		r.texture = tex
		r.material = m
		r.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		r.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		r.position = cfg["pos"]
		r.size = Vector2(700, 400)
		vp.add_child(r)

		var lbl := Label.new()
		lbl.text = cfg["title"]
		lbl.position = cfg["pos"] + Vector2(8, 4)
		vp.add_child(lbl)

	await process_frame
	await process_frame
	RenderingServer.force_draw(false)
	var out_path := ProjectSettings.globalize_path("res://tools/ImaginationBeastRig/work/shader_godot_audit.png")
	vp.get_texture().get_image().save_png(out_path)
	print("SHADER_GODOT_VERIFY_OK:", out_path)
	quit(0)
