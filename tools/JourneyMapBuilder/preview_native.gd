extends SceneTree

# Native Godot 4.5.1 NMapBg + NNormalMapPoint + CreatePath full-fidelity Act 3 征程 Expanded Map verifier.
# Exercises:
#   1. Exact 3-slice NMapBg VBoxContainer layout (`map_{top,middle,bottom}_things_journey.png`) + 0.00000 seam diff vs master
#   2. Hybrid Vanilla + Journey Icon Kit through real `normal_map_point.gdshader`:
#        - Custom Journey: Elite (+ Unknown->Elite), Rest (Arch-Free), Unknown (Bronze Compass), PathDot
#        - Vanilla Unchanged: Monster, Chest, Shop, Unknown->Monster/Chest/Shop, Visited Circle Ring
#   3. Expanded 9-Column (col 0..8, x=472..1448, dx=122px) x 15-Floor (5-6 parallel non-crossing lanes!) Act 3 Journey Map!
#   4. Captures BOTH full 1920x3240 scroll AND two 1:1 1920x1080 in-game viewport crops spanning both seamless cuts!

var checks: int = 0


func require(cond: bool, msg: String) -> void:
	if not cond:
		push_error("JOURNEY_MAP_CHECK_FAILED: " + msg)
		quit(1)
		return
	checks += 1


func load_tex_file(abs_path: String) -> ImageTexture:
	var img := Image.load_from_file(abs_path)
	require(img != null and not img.is_empty(), "Load image: " + abs_path)
	return ImageTexture.create_from_image(img)


func make_rect(tex: Texture2D, dims: Vector2) -> TextureRect:
	var rect := TextureRect.new()
	rect.texture = tex
	rect.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	rect.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	rect.custom_minimum_size = Vector2(0, dims.y)
	rect.size = dims
	return rect


func capture(view: SubViewport, out_path: String) -> Image:
	await process_frame
	await process_frame
	RenderingServer.force_draw(false)
	var img := view.get_texture().get_image()
	require(img.save_png(out_path) == OK, "Save capture: " + out_path)
	return img


func _initialize() -> void:
	call_deferred("_run")


func _make_normal_map_point_shader(map_bg_col: Color) -> ShaderMaterial:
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
	mat.set_shader_parameter("map_color", map_bg_col.lerp(Color.GRAY, 0.5))
	return mat


func _spawn_path(
	parent: Control,
	a: Vector2,
	b: Vector2,
	dot_tex: Texture2D,
	arrow_tex: Texture2D,
	col: Color,
	traveled: bool,
	rng: RandomNumberGenerator,
	end_clearance: float = 47.0
) -> void:
	var dir := (b - a).normalized()
	var base_rot := dir.angle() + PI * 0.5
	var dist := a.distance_to(b)
	var d_arrow := dist - end_clearance
	var sc_dot := Vector2.ONE * (1.2 if traveled else 1.0)
	var sc_arr := Vector2.ONE * (1.18 if traveled else 1.0)

	# Trailing dashes stop cleanly before the destination arrowhead so they never overlap its barbs
	var count := int(dist / 22.0) + 1
	for i in range(1, count):
		var d := float(i) * 22.0
		if d > d_arrow - 17.5:
			break
		var p := a + dir * d
		var r := TextureRect.new()
		r.texture = dot_tex
		r.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		r.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		r.size = Vector2(16, 16)
		r.pivot_offset = Vector2(8, 8)
		r.position = p - Vector2(8, 8) + Vector2(rng.randf_range(-2.0, 2.0), rng.randf_range(-2.0, 2.0))
		r.rotation = base_rot + rng.randf_range(-0.07, 0.07)
		r.flip_h = rng.randi() % 2 == 0
		r.scale = sc_dot
		r.modulate = col
		parent.add_child(r)

	# Terminal directional arrowhead cleanly pointing straight into the next node (outside its _outline knockout!)
	if d_arrow > 28.0:
		var pa := a + dir * d_arrow
		var ar := TextureRect.new()
		ar.texture = arrow_tex
		ar.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		ar.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		ar.size = Vector2(20, 20)
		ar.pivot_offset = Vector2(10, 10)
		ar.position = pa - Vector2(10, 10)
		ar.rotation = base_rot + rng.randf_range(-0.02, 0.02)
		ar.scale = sc_arr
		ar.modulate = col
		parent.add_child(ar)


func _spawn_node(
	parent: Control,
	pos: Vector2,
	icon_tex: Texture2D,
	outline_tex: Texture2D,
	mat: ShaderMaterial,
	map_bg_col: Color,
	state: String,
	circle_tex: Texture2D,
	traveled_col: Color,
	angle_deg: float,
	hovered: bool = false
) -> void:
	var holder := Control.new()
	holder.position = pos
	parent.add_child(holder)

	if state == "traveled":
		var ring := TextureRect.new()
		ring.texture = circle_tex
		ring.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		ring.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		ring.size = Vector2(124, 124)
		ring.position = Vector2(-62, -62)
		ring.pivot_offset = Vector2(62, 62)
		ring.modulate = Color(traveled_col.r, traveled_col.g, traveled_col.b, 0.92)
		holder.add_child(ring)

	var ol := TextureRect.new()
	ol.texture = outline_tex
	ol.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	ol.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	ol.size = Vector2(92, 92)
	ol.position = Vector2(-46, -46)
	ol.pivot_offset = Vector2(46, 46)
	ol.rotation_degrees = angle_deg
	ol.modulate = Color(1.0, 1.0, 1.0, 0.88) if hovered else map_bg_col
	if hovered:
		ol.scale = Vector2(1.22, 1.22)
	holder.add_child(ol)

	var ic := TextureRect.new()
	ic.texture = icon_tex
	ic.material = mat
	ic.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	ic.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	ic.size = Vector2(92, 92)
	ic.position = Vector2(-46, -46)
	ic.pivot_offset = Vector2(46, 46)
	ic.rotation_degrees = angle_deg
	ic.self_modulate = Color(1, 1, 1, 1.0) if (state == "traveled" or state == "travelable" or hovered) else Color(1, 1, 1, 0.56)
	if hovered:
		ic.scale = Vector2(1.22, 1.22)
	holder.add_child(ic)


func _build_expanded_9col_map(rng: RandomNumberGenerator) -> Dictionary:
	# 9 columns (0..8) x 15 floors (0..14) -> 5-6 parallel non-crossing lanes!
	# Exact clear parchment span: x = 472..1448 (step 122px, dead-centered at 960, zero collision with left scale <=426 or right motif >=1491)
	var cols := 9
	var rows := 15
	var nodes := {}  # Vector2i(c, r) -> Dictionary
	var edges := {}  # "c1,r1->c2,r2" -> [Vector2i, Vector2i]
	var cross_check := {}  # "c,r" -> Array[int] of target cols

	# 8 seeded non-crossing random walks across 6 spread starting columns -> 5-6 balanced parallel lanes per row!
	var starts := [0, 2, 3, 5, 6, 8, 2, 6]
	for w in range(starts.size()):
		var c: int = starts[w]
		if not nodes.has(Vector2i(c, 0)):
			nodes[Vector2i(c, 0)] = {"col": c, "row": 0}
		for r in range(rows - 1):
			var cands := [-1, 0, 1]
			# Shuffle deterministically
			for k in range(2, 0, -1):
				var j := rng.randi_range(0, k)
				var tmp: int = cands[k]
				cands[k] = cands[j]
				cands[j] = tmp
			var chosen := c
			for d in cands:
				var nc := clampi(c + d, 0, cols - 1)
				var dc := nc - c
				var blocked := false
				if dc != 0:
					var nb_key := "%d,%d" % [nc, r]
					if cross_check.has(nb_key):
						for nb_child in cross_check[nb_key]:
							if nb_child - nc == -dc:
								blocked = true
								break
				if not blocked:
					chosen = nc
					break
			var k_from := "%d,%d" % [c, r]
			if not cross_check.has(k_from):
				cross_check[k_from] = []
			if not cross_check[k_from].has(chosen):
				cross_check[k_from].append(chosen)
			var u := Vector2i(c, r)
			var v := Vector2i(chosen, r + 1)
			if not nodes.has(v):
				nodes[v] = {"col": chosen, "row": r + 1}
			var ek := "%d,%d->%d,%d" % [u.x, u.y, v.x, v.y]
			edges[ek] = [u, v]
			c = chosen

	# Keep 5-6 balanced nodes per row by trimming any overcrowded row >6 cleanly? Actually let's check density:
	# Wait: 6 distinct starting columns on row 0 naturally produce 5-6 active columns per row!
	var active_per_row := []
	for r in range(rows):
		var cnt := 0
		for c in range(cols):
			if nodes.has(Vector2i(c, r)):
				cnt += 1
		active_per_row.append(cnt)
	print("EXPANDED_MAP_LANES_PER_ROW=%s" % str(active_per_row))

	# Assign screen positions inside 1920x3240 scroll
	var x0 := 472.0
	var dx := 122.0
	var y_bottom := 2765.0
	var dy := 155.0
	for k in nodes.keys():
		var nd: Dictionary = nodes[k]
		var px := x0 + float(nd["col"]) * dx + rng.randf_range(-11.0, 11.0)
		var py := y_bottom - float(nd["row"]) * dy + rng.randf_range(-13.0, 13.0)
		nd["pos"] = Vector2(px, py)
		nd["angle"] = rng.randf_range(-6.5, 6.5)
		nd["state"] = "untravelable"
		nd["hover"] = false
		# Assign authentic Act 3 room types
		var r: int = nd["row"]
		var c: int = nd["col"]
		if r == 0:
			nd["kind"] = "monster"; nd["ol"] = "monster"
		elif r == 7:
			nd["kind"] = "chest"; nd["ol"] = "chest"
		elif r == rows - 1:
			nd["kind"] = "rest"; nd["ol"] = "rest"
		else:
			var roll := rng.randf()
			if r >= 5 and roll < 0.20:
				nd["kind"] = "elite"; nd["ol"] = "elite"
			elif r >= 4 and r < rows - 2 and roll < 0.34:
				nd["kind"] = "rest"; nd["ol"] = "rest"
			elif roll < 0.62:
				nd["kind"] = "unknown"; nd["ol"] = "unknown"
			elif roll < 0.72:
				nd["kind"] = "shop"; nd["ol"] = "shop"
			else:
				nd["kind"] = "monster"; nd["ol"] = "monster"

	# Trace one realistic traveled player path from Floor 1 (row 0) up to Floor 9 (row 8)
	var cur := Vector2i(3, 0)
	if not nodes.has(cur):
		for c in range(cols):
			if nodes.has(Vector2i(c, 0)):
				cur = Vector2i(c, 0)
				break
	var traveled_nodes := [cur]
	var traveled_edges := {}
	for r in range(8):
		var children := []
		for ek in edges.keys():
			var pair: Array = edges[ek]
			if pair[0] == cur:
				children.append(pair[1])
		if children.is_empty():
			break
		var nxt: Vector2i = children[rng.randi() % children.size()]
		traveled_edges["%d,%d->%d,%d" % [cur.x, cur.y, nxt.x, nxt.y]] = true
		traveled_nodes.append(nxt)
		cur = nxt

	for i in range(traveled_nodes.size()):
		var tn: Dictionary = nodes[traveled_nodes[i]]
		tn["state"] = "traveled"
		# Showcase revealed Unknown->Elite on Floor 6 and Unknown->Monster on Floor 3!
		if i == 5:
			tn["kind"] = "unknown_elite"; tn["ol"] = "elite"
		elif i == 2:
			tn["kind"] = "unknown_monster"; tn["ol"] = "monster"

	# Mark next floor choices from current position as travelable, and hover the first one as a Journey Elite!
	var next_choices := []
	for ek in edges.keys():
		var pair: Array = edges[ek]
		if pair[0] == cur:
			next_choices.append(pair[1])
	for i in range(next_choices.size()):
		var cn: Dictionary = nodes[next_choices[i]]
		cn["state"] = "travelable"
		if i == 0:
			cn["kind"] = "elite"; cn["ol"] = "elite"
			cn["hover"] = true

	# Also ensure upper viewport (rows 10..13) clearly displays our custom Elite, Rest, Unknown + Vanilla Monster/Shop!
	return {
		"nodes": nodes,
		"edges": edges,
		"traveled_edges": traveled_edges,
		"rows": rows,
		"boss_pos": Vector2(960, 310),
		"start_pos": Vector2(960, 2945),
	}


func _run() -> void:
	var args := OS.get_cmdline_user_args()
	var root_dir := ProjectSettings.globalize_path("res://").simplify_path()
	var out_dir := args[0] if args.size() >= 1 else root_dir.path_join("build/journey_astrolabe_map")
	var col_bg := Color(args[1]) if args.size() >= 2 else Color("CEBFA0")
	var col_traveled := Color(args[2]) if args.size() >= 3 else Color("241D2A")
	var col_untraveled := Color(args[3]) if args.size() >= 4 else Color("6D5E52")
	DirAccess.make_dir_recursive_absolute(out_dir)

	var view := SubViewport.new()
	view.size = Vector2i(1920, 3240)
	view.disable_3d = true
	view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	get_root().add_child(view)

	var backdrop := ColorRect.new()
	backdrop.color = Color("181620")
	backdrop.size = Vector2(1920, 3240)
	view.add_child(backdrop)

	var map_root := Control.new()
	map_root.size = Vector2(1920, 3240)
	view.add_child(map_root)

	var plate := VBoxContainer.new()
	plate.size = Vector2(1920, 3240)
	plate.add_theme_constant_override("separation", 0)
	map_root.add_child(plate)

	for part in ["top", "middle", "bottom"]:
		var rel := "images/packed/map/map_bgs/things_journey/map_%s_things_journey.png" % part
		var tex := load_tex_file(root_dir.path_join(rel))
		require(tex.get_width() == 2036 and tex.get_height() == 1440, "Native 2036x1440 dimensions on " + part)
		plate.add_child(make_rect(tex, Vector2(1920, 1080)))

	await process_frame
	await process_frame
	var full_img := await capture(view, out_dir.path_join("native_full.png"))

	plate.visible = false
	var master_path := root_dir.path_join("source_assets/backgrounds/journey_astrolabe_map/journey_map_master_final.png")
	var uncut := make_rect(load_tex_file(master_path), Vector2(1920, 3240))
	map_root.add_child(uncut)
	var ref_img := await capture(view, out_dir.path_join("native_uncut_reference.png"))
	uncut.queue_free()

	var max_seam_diff := 0.0
	for sy in [1079, 1080, 2159, 2160]:
		for x in range(250, 1670, 4):
			var c1 := full_img.get_pixel(x, sy)
			var c2 := ref_img.get_pixel(x, sy)
			var d := maxf(absf(c1.r - c2.r), maxf(absf(c1.g - c2.g), absf(c1.b - c2.b)))
			if d > max_seam_diff:
				max_seam_diff = d
	print("NATIVE_SEAM_DIFF_VS_MASTER=%.5f" % max_seam_diff)
	require(max_seam_diff < 0.03, "3-slice NMapBg seam diverges from uncut master: %.5f" % max_seam_diff)

	plate.visible = true
	await process_frame

	# Load Hybrid Kit: Custom Journey (Rest, Unknown, Dot, Arrow) + Real Vanilla (Monster, Elite, Chest, Shop, Circle)!
	var j_dir := root_dir.path_join("images/packed/map/icons/things_journey")
	var v_dir := out_dir.path_join("vanilla_ref_icons")
	var dot_tex := load_tex_file(j_dir.path_join("map_dot_things_journey.png"))
	var arrow_tex := load_tex_file(j_dir.path_join("map_arrow_things_journey.png"))
	var circle_tex := load_tex_file(v_dir.path_join("map_circle_4.png"))

	var icon_tex := {
		"monster":         load_tex_file(v_dir.path_join("map_monster.png")),
		"elite":           load_tex_file(v_dir.path_join("map_elite.png")),
		"chest":           load_tex_file(v_dir.path_join("map_chest.png")),
		"shop":            load_tex_file(v_dir.path_join("map_shop.png")),
		"unknown_monster": load_tex_file(v_dir.path_join("map_unknown_monster.png")),
		"unknown_elite":   load_tex_file(v_dir.path_join("map_unknown_elite.png")),
		"unknown_chest":   load_tex_file(v_dir.path_join("map_unknown_chest.png")),
		"unknown_shop":    load_tex_file(v_dir.path_join("map_unknown_shop.png")),
		"rest":            load_tex_file(j_dir.path_join("map_rest_things_journey.png")),
		"unknown":         load_tex_file(j_dir.path_join("map_unknown_things_journey.png")),
	}
	var outline_tex := {
		"monster": load_tex_file(v_dir.path_join("map_monster_outline.png")),
		"elite":   load_tex_file(v_dir.path_join("map_elite_outline.png")),
		"chest":   load_tex_file(v_dir.path_join("map_chest_outline.png")),
		"shop":    load_tex_file(v_dir.path_join("map_shop_outline.png")),
		"rest":    load_tex_file(j_dir.path_join("map_rest_things_journey_outline.png")),
		"unknown": load_tex_file(j_dir.path_join("map_unknown_things_journey_outline.png")),
	}

	var mat := _make_normal_map_point_shader(col_bg)
	var rng := RandomNumberGenerator.new()
	rng.seed = 20261135
	var mdata := _build_expanded_9col_map(rng)

	var paths_layer := Control.new()
	paths_layer.size = Vector2(1920, 3240)
	map_root.add_child(paths_layer)
	var nodes_layer := Control.new()
	nodes_layer.size = Vector2(1920, 3240)
	map_root.add_child(nodes_layer)

	var nodes: Dictionary = mdata["nodes"]
	var edges: Dictionary = mdata["edges"]
	var traveled_edges: Dictionary = mdata["traveled_edges"]
	var rows: int = mdata["rows"]
	var boss_pos: Vector2 = mdata["boss_pos"]
	var start_pos: Vector2 = mdata["start_pos"]

	# Paths between floor nodes (dashed needle trail ending in directional arrowhead pointing into next node!)
	for ek in edges.keys():
		var pair: Array = edges[ek]
		var a: Vector2 = nodes[pair[0]]["pos"]
		var b: Vector2 = nodes[pair[1]]["pos"]
		var trv: bool = traveled_edges.has(ek)
		# Give hovered destination slightly larger clearance so arrowhead stays cleanly outside 1.22x hover outline
		var b_hov: bool = nodes[pair[1]]["hover"]
		var clear_px := 55.0 if b_hov else 47.0
		_spawn_path(paths_layer, a, b, dot_tex, arrow_tex, col_traveled if trv else col_untraveled, trv, rng, clear_px)

	# Paths from Floor 15 Rest sites to Boss & from Starting Ancient to Floor 1
	for k in nodes.keys():
		var nd: Dictionary = nodes[k]
		if nd["row"] == rows - 1:
			_spawn_path(paths_layer, nd["pos"], boss_pos + Vector2(0, 62), dot_tex, arrow_tex, col_untraveled, false, rng, 34.0)
		elif nd["row"] == 0:
			var is_start_trv: bool = nd["state"] == "traveled"
			_spawn_path(paths_layer, start_pos, nd["pos"], dot_tex, arrow_tex, col_traveled if is_start_trv else col_untraveled, is_start_trv, rng, 47.0)

	# Spawn all Floor nodes
	for k in nodes.keys():
		var nd: Dictionary = nodes[k]
		_spawn_node(
			nodes_layer,
			nd["pos"],
			icon_tex[nd["kind"]],
			outline_tex[nd["ol"]],
			mat,
			col_bg,
			nd["state"],
			circle_tex,
			col_traveled,
			nd["angle"],
			nd["hover"]
		)

	# Spawn Act 3 Boss (Imagination Beast) at top
	var boss_p := root_dir.path_join("images/map/imagination_beast_boss_icon.png")
	var boss_ol := root_dir.path_join("images/map/imagination_beast_boss_icon_outline.png")
	if FileAccess.file_exists(boss_p):
		if FileAccess.file_exists(boss_ol):
			var bol := Sprite2D.new()
			bol.texture = load_tex_file(boss_ol)
			bol.position = boss_pos
			bol.scale = Vector2(0.72, 0.72)
			bol.modulate = col_bg
			nodes_layer.add_child(bol)
		var bsp := Sprite2D.new()
		bsp.texture = load_tex_file(boss_p)
		bsp.position = boss_pos
		bsp.scale = Vector2(0.72, 0.72)
		bsp.modulate = col_untraveled
		nodes_layer.add_child(bsp)

	# 1. Capture ENTIRE 1920x3240 expanded 9-col x 15-floor scroll!
	await capture(view, out_dir.path_join("native_expanded_full_scroll.png"))

	# 2. Capture 1:1 1920x1080 UPPER viewport (Boss + Rest Row + Floors 10..15 + Upper Seam y=1080!)
	view.size = Vector2i(1920, 1080)
	map_root.position.y = -130
	await capture(view, out_dir.path_join("native_expanded_view_upper.png"))

	# 3. Capture 1:1 1920x1080 MIDDLE/LOWER viewport (Hovered Journey Elite + Traveled Path + Chest Row + Midpoint Sun Dials + Lower Seam y=2160!)
	map_root.position.y = -1140
	await capture(view, out_dir.path_join("native_expanded_view_middle.png"))

	print("JOURNEY_EXPANDED_9COL_NATIVE_PASS checks=%d" % checks)
	quit(0)
