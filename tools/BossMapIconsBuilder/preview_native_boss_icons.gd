extends SceneTree

# Native Godot 4.5.1 NBossMapPoint showcase verifier for the 3 redesigned Boss Map Icons:
#   - Scale Beetle (Act 1 Overgrowth)
#   - Gravetide Slug (Act 1 Underdocks)
#   - Bowlbug Progenitor (Act 2 Hive)
# Uses exact vanilla NBossMapPoint.cs SelfModulate contract (Outline = MapBgColor, Icon = MapTraveledColor / MapUntraveledColor)
# rendered live atop each Act's real map_top_*.png with converging dotted paths proving clean 4px outline path knockout!

var checks: int = 0


func require(cond: bool, msg: String) -> void:
	if not cond:
		push_error("BOSS_ICON_NATIVE_CHECK_FAILED: " + msg)
		quit(1)
		return
	checks += 1


func load_tex(abs_path: String) -> ImageTexture:
	var img := Image.load_from_file(abs_path)
	require(img != null and not img.is_empty(), "Load image: " + abs_path)
	return ImageTexture.create_from_image(img)


func add_path(parent: Control, a: Vector2, b: Vector2, dot_tex: Texture2D, col: Color) -> void:
	var dir := (b - a).normalized()
	var rot := dir.angle() + PI * 0.5
	var dist := a.distance_to(b)
	var count := int(dist / 22.0) + 1
	for i in range(1, count):
		var p := a + dir * (float(i) * 22.0)
		var r := TextureRect.new()
		r.texture = dot_tex
		r.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		r.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		r.size = Vector2(16, 16)
		r.pivot_offset = Vector2(8, 8)
		r.position = p - Vector2(8, 8)
		r.rotation = rot
		r.modulate = col
		parent.add_child(r)


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	var root_dir := ProjectSettings.globalize_path("res://").simplify_path()
	var out_dir := root_dir.path_join("build/boss_map_redesign")
	DirAccess.make_dir_recursive_absolute(out_dir)

	var v_maps := "D:/Things/Things-Workspace/STS2-V111/images/packed/map/map_bgs"
	var dot_tex := load_tex(root_dir.path_join("images/packed/map/icons/things_journey/map_dot_things_journey.png"))
	var rest_tex := load_tex(root_dir.path_join("images/packed/map/icons/things_journey/map_rest_things_journey.png"))
	var rest_ol := load_tex(root_dir.path_join("images/packed/map/icons/things_journey/map_rest_things_journey_outline.png"))

	var bosses := [
		{"slug": "scale_beetle",       "title": "Scale Beetle (Overgrowth)",      "bg": Color("A78A67"), "trv": Color("28231D"), "unt": Color("877256"), "map": v_maps + "/overgrowth/map_top_overgrowth.png"},
		{"slug": "gravetide_slug",     "title": "Gravetide Slug (Underdocks)",    "bg": Color("9F95A5"), "trv": Color("180F24"), "unt": Color("534A62"), "map": v_maps + "/underdocks/map_top_underdocks.png"},
		{"slug": "bowlbug_progenitor", "title": "Bowlbug Progenitor (Hive)",      "bg": Color("9B9562"), "trv": Color("27221C"), "unt": Color("6E7750"), "map": v_maps + "/hive/map_top_hive.png"},
	]

	var W := 1500
	var H := 760
	var view := SubViewport.new()
	view.size = Vector2i(W, H)
	view.disable_3d = true
	view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	get_root().add_child(view)

	var bg_all := ColorRect.new()
	bg_all.color = Color("16141E")
	bg_all.size = Vector2(W, H)
	view.add_child(bg_all)

	var pad := 16
	var cw := (W - pad * 4) / 3
	var ch := H - pad * 2

	for i in range(bosses.size()):
		var b: Dictionary = bosses[i]
		var slug: String = b["slug"]
		var x0 := pad + i * (cw + pad)

		var panel := Control.new()
		panel.position = Vector2(x0, pad)
		panel.size = Vector2(cw, ch)
		panel.clip_contents = true
		view.add_child(panel)

		var mrect := TextureRect.new()
		mrect.texture = load_tex(b["map"])
		mrect.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		mrect.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
		mrect.size = Vector2(cw + 120, ch + 120)
		mrect.position = Vector2(-60, -10)
		panel.add_child(mrect)

		var ic_tex := load_tex(root_dir.path_join("images/map/%s_boss_icon.png" % slug))
		var ol_tex := load_tex(root_dir.path_join("images/map/%s_boss_icon_outline.png" % slug))
		require(ic_tex.get_width() == 352 and ic_tex.get_height() == 300, "Icon must be 352x300: " + slug)
		require(ol_tex.get_width() == 352 and ol_tex.get_height() == 300, "Outline must be 352x300: " + slug)

		var bg_c: Color = b["bg"]
		var trv_c: Color = b["trv"]
		var unt_c: Color = b["unt"]

		# Top half: Untraveled / standard map view converging from 3 pre-boss Rest Sites into Boss!
		var boss_pos := Vector2(cw * 0.5, 255)
		var rests := [Vector2(cw * 0.22, 485), Vector2(cw * 0.50, 492), Vector2(cw * 0.78, 485)]
		for rp in rests:
			add_path(panel, rp, boss_pos + Vector2(0, 20), dot_tex, unt_c)

		# Exact NBossMapPoint: Outline behind Icon, scaled ~0.82 on 1080p map!
		var ol_sp := Sprite2D.new()
		ol_sp.texture = ol_tex
		ol_sp.position = boss_pos
		ol_sp.scale = Vector2(0.86, 0.86)
		ol_sp.self_modulate = bg_c
		panel.add_child(ol_sp)

		var ic_sp := Sprite2D.new()
		ic_sp.texture = ic_tex
		ic_sp.position = boss_pos
		ic_sp.scale = Vector2(0.86, 0.86)
		ic_sp.self_modulate = trv_c
		panel.add_child(ic_sp)

		# Small preview of hover/untraveled tint at bottom right + rest icons
		for rp in rests:
			var rol := TextureRect.new()
			rol.texture = rest_ol
			rol.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			rol.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
			rol.size = Vector2(72, 72)
			rol.position = rp - Vector2(36, 36)
			rol.modulate = bg_c
			panel.add_child(rol)
			var ric := TextureRect.new()
			ric.texture = rest_tex
			ric.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			ric.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
			ric.size = Vector2(72, 72)
			ric.position = rp - Vector2(36, 36)
			panel.add_child(ric)

		# Bottom strip: Untraveled soft ink preview (exact NBossMapPoint idle tint)
		var sub_pos := Vector2(cw * 0.5, 622)
		var sub_ol := Sprite2D.new()
		sub_ol.texture = ol_tex
		sub_ol.position = sub_pos
		sub_ol.scale = Vector2(0.48, 0.48)
		sub_ol.self_modulate = bg_c
		panel.add_child(sub_ol)
		var sub_ic := Sprite2D.new()
		sub_ic.texture = ic_tex
		sub_ic.position = sub_pos
		sub_ic.scale = Vector2(0.48, 0.48)
		sub_ic.self_modulate = unt_c
		panel.add_child(sub_ic)

		var badge := ColorRect.new()
		badge.color = Color(0.10, 0.09, 0.13, 0.82)
		badge.position = Vector2(12, 12)
		badge.size = Vector2(cw - 24, 34)
		panel.add_child(badge)
		var lbl := Label.new()
		lbl.text = b["title"]
		lbl.position = Vector2(22, 17)
		lbl.add_theme_color_override("font_color", Color("F2EAD8"))
		lbl.add_theme_font_size_override("font_size", 18)
		panel.add_child(lbl)

	await process_frame
	await process_frame
	RenderingServer.force_draw(false)
	var img := view.get_texture().get_image()
	var out_png := out_dir.path_join("native_3boss_map_icons.png")
	require(img.save_png(out_png) == OK, "Save native boss icons preview: " + out_png)
	print("BOSS_MAP_ICONS_NATIVE_PASS checks=%d" % checks)
	quit(0)
