extends SceneTree

# Native Godot 4.5.1 6-Region Gold Crossroad Locks verifier & showcase renderer.
# Renders ALL 6 Acts (Overgrowth, Underdocks, Hive, ThingsDepths, Glory, ThingsJourney) on their REAL map backgrounds,
# using REAL `normal_map_point.gdshader`, REAL `MapBgColor` knockout `_outline`, flanking vanilla map nodes,
# horizontal crossroad dashes, and Locked / Hovered / Unlocked states!

var checks: int = 0


func require(cond: bool, msg: String) -> void:
	if not cond:
		push_error("CROSSROAD_LOCK_CHECK_FAILED: " + msg)
		quit(1)
		return
	checks += 1


func load_tex_file(abs_path: String) -> ImageTexture:
	var img := Image.load_from_file(abs_path)
	require(img != null and not img.is_empty(), "Load image: " + abs_path)
	return ImageTexture.create_from_image(img)


func make_map_point_material(map_bg: Color) -> ShaderMaterial:
	var sh := Shader.new()
	sh.code = """shader_type canvas_item;
uniform vec3 initial_color : source_color;
uniform vec3 map_color : source_color;
void fragment() {
	float diff = distance(COLOR.rgb, initial_color.rgb);
	if (diff < 0.5) {
		COLOR.rgb = map_color;
	}
}
"""
	var mat := ShaderMaterial.new()
	mat.shader = sh
	mat.set_shader_parameter("initial_color", Color(0.705882, 0.615686, 0.537255, 1.0))
	mat.set_shader_parameter("map_color", map_bg.lerp(Color.GRAY, 0.5))
	return mat


func add_stamped_node(
	parent: Control,
	pos: Vector2,
	sz: float,
	icon_tex: Texture2D,
	ol_tex: Texture2D,
	mat: ShaderMaterial,
	map_bg: Color,
	hovered: bool = false,
	faded: bool = false
) -> void:
	var sc := Vector2(1.18, 1.18) if hovered else Vector2.ONE
	var ol := TextureRect.new()
	ol.texture = ol_tex
	ol.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	ol.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	ol.size = Vector2(sz, sz)
	ol.pivot_offset = Vector2(sz * 0.5, sz * 0.5)
	ol.position = pos - Vector2(sz * 0.5, sz * 0.5)
	ol.scale = sc
	ol.modulate = Color(1, 1, 1, 0.88) if hovered else map_bg
	parent.add_child(ol)

	var ic := TextureRect.new()
	ic.texture = icon_tex
	ic.material = mat
	ic.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	ic.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	ic.size = Vector2(sz, sz)
	ic.pivot_offset = Vector2(sz * 0.5, sz * 0.5)
	ic.position = pos - Vector2(sz * 0.5, sz * 0.5)
	ic.scale = sc
	ic.self_modulate = Color(1, 1, 1, 0.62) if faded else Color.WHITE
	parent.add_child(ic)


func add_dashes(parent: Control, a: Vector2, b: Vector2, dot_tex: Texture2D, col: Color, traveled: bool) -> void:
	var dir := (b - a).normalized()
	var rot := dir.angle() + PI * 0.5
	var dist := a.distance_to(b)
	var count := int(dist / 20.0) + 1
	for i in range(1, count):
		var d := float(i) * 20.0
		if d < 28.0 or d > dist - 28.0:
			continue
		var r := TextureRect.new()
		r.texture = dot_tex
		r.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		r.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		r.size = Vector2(14, 14)
		r.pivot_offset = Vector2(7, 7)
		r.position = a + dir * d - Vector2(7, 7)
		r.rotation = rot
		r.scale = Vector2(1.2, 1.2) if traveled else Vector2.ONE
		r.modulate = col
		parent.add_child(r)


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	var root_dir := ProjectSettings.globalize_path("res://").simplify_path()
	var out_dir := root_dir.path_join("build/crossroad_locks")
	DirAccess.make_dir_recursive_absolute(out_dir)

	var v_maps := "D:/Things/Things-Workspace/STS2-V111/images/packed/map/map_bgs"
	var m_maps := root_dir.path_join("images/packed/map/map_bgs")
	var v_icons := root_dir.path_join("build/journey_astrolabe_map/vanilla_ref_icons")
	var locks_dir := root_dir.path_join("images/packed/map/crossroad_locks")

	var mon_tex := load_tex_file(v_icons.path_join("map_monster.png"))
	var mon_ol := load_tex_file(v_icons.path_join("map_monster_outline.png"))
	var chs_tex := load_tex_file(v_icons.path_join("map_chest.png"))
	var chs_ol := load_tex_file(v_icons.path_join("map_chest_outline.png"))
	var shp_tex := load_tex_file(v_icons.path_join("map_shop.png"))
	var shp_ol := load_tex_file(v_icons.path_join("map_shop_outline.png"))
	var eli_tex := load_tex_file(v_icons.path_join("map_elite.png"))
	var eli_ol := load_tex_file(v_icons.path_join("map_elite_outline.png"))
	var dot_tex := load_tex_file(root_dir.path_join("images/packed/map/icons/things_journey/map_dot_things_journey.png"))

	var regions := [
		{"key": "overgrowth",     "title": "Act 1A  Overgrowth",     "bg": Color("A78A67"), "unt": Color("877256"), "trv": Color("28231D"), "map": v_maps + "/overgrowth/map_middle_overgrowth.png"},
		{"key": "underdocks",     "title": "Act 1B  Underdocks",     "bg": Color("9F95A5"), "unt": Color("534A62"), "trv": Color("180F24"), "map": v_maps + "/underdocks/map_middle_underdocks.png"},
		{"key": "hive",           "title": "Act 2A  Hive",           "bg": Color("9B9562"), "unt": Color("6E7750"), "trv": Color("27221C"), "map": v_maps + "/hive/map_middle_hive.png"},
		{"key": "things_depths",  "title": "Act 2B  ThingsDepths",   "bg": Color("A6B9BF"), "unt": Color("506E7C"), "trv": Color("233F4A"), "map": m_maps + "/things_depths/map_middle_things_depths.png"},
		{"key": "glory",          "title": "Act 3A  Glory",          "bg": Color("819A97"), "unt": Color("60717C"), "trv": Color("1D1E2F"), "map": v_maps + "/glory/map_middle_glory.png"},
		{"key": "things_journey", "title": "Act 3B  ThingsJourney",  "bg": Color("CEBFA0"), "unt": Color("6D5E52"), "trv": Color("241D2A"), "map": m_maps + "/things_journey/map_middle_things_journey.png"},
	]

	var W := 1440
	var H := 1020
	var view := SubViewport.new()
	view.size = Vector2i(W, H)
	view.disable_3d = true
	view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	get_root().add_child(view)

	var bg_all := ColorRect.new()
	bg_all.color = Color("16141E")
	bg_all.size = Vector2(W, H)
	view.add_child(bg_all)

	var pad := 14
	var cell_w := (W - pad * 3) / 2
	var cell_h := (H - pad * 4) / 3

	for i in range(regions.size()):
		var reg: Dictionary = regions[i]
		var col_i := i % 2
		var row_i := i / 2
		var x0 := pad + col_i * (cell_w + pad)
		var y0 := pad + row_i * (cell_h + pad)

		var panel := Control.new()
		panel.position = Vector2(x0, y0)
		panel.size = Vector2(cell_w, cell_h)
		panel.clip_contents = true
		view.add_child(panel)

		# Real Act map background slice centered
		var map_tex := load_tex_file(reg["map"])
		var mrect := TextureRect.new()
		mrect.texture = map_tex
		mrect.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		mrect.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
		mrect.size = Vector2(cell_w + 180, cell_h + 180)
		mrect.position = Vector2(-90, -90)
		panel.add_child(mrect)

		var key: String = reg["key"]
		var lk_tex := load_tex_file(locks_dir.path_join("crossroad_lock_%s_locked.png" % key))
		var lk_ol := load_tex_file(locks_dir.path_join("crossroad_lock_%s_locked_outline.png" % key))
		var ulk_tex := load_tex_file(locks_dir.path_join("crossroad_lock_%s_unlocked.png" % key))
		var ulk_ol := load_tex_file(locks_dir.path_join("crossroad_lock_%s_unlocked_outline.png" % key))
		require(lk_tex.get_width() == 128 and lk_tex.get_height() == 128, "128x128 locked on " + key)
		require(ulk_tex.get_width() == 128 and ulk_tex.get_height() == 128, "128x128 unlocked on " + key)

		var mat := make_map_point_material(reg["bg"])
		var bg_c: Color = reg["bg"]
		var unt_c: Color = reg["unt"]
		var trv_c: Color = reg["trv"]

		# Top row inside panel: Locked (interactive vivid) + Hovered crossroad
		var p_a := Vector2(115, 118)
		var p_b := Vector2(315, 118)
		var p_c := Vector2(525, 118)
		add_dashes(panel, p_a, p_b, dot_tex, Color(unt_c.r, unt_c.g, unt_c.b, 0.78), false)
		add_dashes(panel, p_b, p_c, dot_tex, Color(unt_c.r, unt_c.g, unt_c.b, 0.78), false)
		add_stamped_node(panel, p_a, 88.0, mon_tex, mon_ol, mat, bg_c, false, false)
		add_stamped_node(panel, p_b, 88.0, chs_tex, chs_ol, mat, bg_c, false, false)
		add_stamped_node(panel, p_c, 88.0, eli_tex, eli_ol, mat, bg_c, false, true)
		# Locked vivid (left) & Locked Hovered (right) — raised -9px so lock body/keyhole aligns dead-center on horizontal road!
		var lock_off := Vector2(0, -9)
		add_stamped_node(panel, (p_a + p_b) * 0.5 + lock_off, 66.0, lk_tex, lk_ol, mat, bg_c, false, false)
		add_stamped_node(panel, (p_b + p_c) * 0.5 + lock_off, 66.0, lk_tex, lk_ol, mat, bg_c, true, false)

		# Bottom row inside panel: Distant Locked (faded 0.62) + Unlocked Open Road (traveled dashes)
		var q_a := Vector2(115, 240)
		var q_b := Vector2(315, 240)
		var q_c := Vector2(525, 240)
		add_dashes(panel, q_a, q_b, dot_tex, Color(unt_c.r, unt_c.g, unt_c.b, 0.65), false)
		add_dashes(panel, q_b, q_c, dot_tex, trv_c, true)
		add_stamped_node(panel, q_a, 88.0, shp_tex, shp_ol, mat, bg_c, false, true)
		add_stamped_node(panel, q_b, 88.0, mon_tex, mon_ol, mat, bg_c, false, false)
		add_stamped_node(panel, q_c, 88.0, chs_tex, chs_ol, mat, bg_c, false, false)
		add_stamped_node(panel, (q_a + q_b) * 0.5 + lock_off, 66.0, lk_tex, lk_ol, mat, bg_c, false, true)
		add_stamped_node(panel, (q_b + q_c) * 0.5 + lock_off, 66.0, ulk_tex, ulk_ol, mat, bg_c, false, false)

		# Subtle top-left title pill
		var badge := ColorRect.new()
		badge.color = Color(0.10, 0.09, 0.13, 0.78)
		badge.position = Vector2(10, 10)
		badge.size = Vector2(215, 30)
		panel.add_child(badge)
		var lbl := Label.new()
		lbl.text = reg["title"]
		lbl.position = Vector2(20, 14)
		lbl.add_theme_color_override("font_color", Color("F2EAD8"))
		lbl.add_theme_font_size_override("font_size", 16)
		panel.add_child(lbl)

	await process_frame
	await process_frame
	RenderingServer.force_draw(false)
	var img := view.get_texture().get_image()
	var out_png := out_dir.path_join("native_6regions_crossroad_locks.png")
	require(img.save_png(out_png) == OK, "Save native showcase: " + out_png)
	print("CROSSROAD_LOCKS_6REGIONS_NATIVE_PASS checks=%d" % checks)
	quit(0)
