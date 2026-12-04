extends SceneTree

# Native Godot 4.5.1 + SpineSprite stage renderer for 贪婪巨著 (ThingsGreedyTome V2).
# Directly exercises Godot's libspine_godot runtime (7-DOF shear, setup_rot, 3-bone
# turning pages, 4-bone S-whip crimson tongue, peristaltic gullet, 3-bone flying
# parchment blades, pendulum brass clasp chain, twin ribbons, additive maw_glow).
#
# Usage:
#   godot --path d:\Things\Things-Workspace\STS2_Things --rendering-method gl_compatibility \
#         --resolution 540x540 --script res://tools/GreedyTomeRig/render_native.gd -- <OUT_DIR> [FPS]

const ATLAS_PATH := "res://STS2_Things/animations/monsters/greedy_tome/greedy_tome.atlas"
const SPJSON_PATH := "res://STS2_Things/animations/monsters/greedy_tome/greedy_tome.spjson"

const CLIPS := [
	{"name": "idle_loop",   "dur": 5.20, "loop": true},
	{"name": "hungry_loop", "dur": 1.80, "loop": true},
	{"name": "devour_snap", "dur": 1.30, "loop": false},
	{"name": "attack",      "dur": 1.30, "loop": false},
	{"name": "slam",        "dur": 1.45, "loop": false},
	{"name": "flurry",      "dur": 1.65, "loop": false},
	{"name": "cast",        "dur": 1.50, "loop": false},
	{"name": "hurt",        "dur": 0.55, "loop": false},
	{"name": "die",         "dur": 1.35, "loop": false},
	{"name": "summon",      "dur": 1.20, "loop": false},
]


func _initialize() -> void:
	call_deferred("_run")


func _prepare_clean_dir(dir_path: String) -> void:
	DirAccess.make_dir_recursive_absolute(dir_path)
	var d := DirAccess.open(dir_path)
	if d != null:
		d.list_dir_begin()
		var fname := d.get_next()
		while fname != "":
			if not d.current_is_dir() and fname.ends_with(".png"):
				d.remove(fname)
			fname = d.get_next()
		d.list_dir_end()


func _run() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() < 1:
		push_error("usage: <OUTPUT_DIR> [FPS]")
		quit(2)
		return
	var out_root: String = args[0]
	var fps: float = float(args[1]) if args.size() > 1 else 20.0
	DirAccess.make_dir_recursive_absolute(out_root)

	var atlas := SpineAtlasResource.new()
	if atlas.load_from_atlas_file(ATLAS_PATH) != OK:
		push_error("Failed to load Spine atlas: " + ATLAS_PATH)
		quit(3)
		return
	var skel_file := SpineSkeletonFileResource.new()
	if skel_file.load_from_file(ProjectSettings.globalize_path(SPJSON_PATH)) != OK:
		push_error("Failed to load spjson: " + SPJSON_PATH)
		quit(3)
		return
	var skel_data := SpineSkeletonDataResource.new()
	skel_data.atlas_res = atlas
	skel_data.skeleton_file_res = skel_file
	skel_data.default_mix = 0.0
	if not skel_data.is_skeleton_data_loaded():
		push_error("Skeleton data failed to initialize")
		quit(3)
		return

	var vp_w := 540
	var vp_h := 540
	var viewport := SubViewport.new()
	viewport.size = Vector2i(vp_w, vp_h)
	viewport.disable_3d = true
	viewport.transparent_bg = false
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	get_root().add_child(viewport)

	# Clean Infinite Library dark slate stage with grounded stone floor line
	var bg := ColorRect.new()
	bg.color = Color(0.082, 0.088, 0.118, 1.0)
	bg.size = Vector2(vp_w, vp_h)
	viewport.add_child(bg)

	var floor_band := ColorRect.new()
	floor_band.color = Color(0.058, 0.062, 0.086, 1.0)
	floor_band.position = Vector2(0, 444)
	floor_band.size = Vector2(vp_w, vp_h - 444)
	viewport.add_child(floor_band)

	var horizon := ColorRect.new()
	horizon.color = Color(0.24, 0.20, 0.26, 0.50)
	horizon.position = Vector2(0, 443)
	horizon.size = Vector2(vp_w, 2)
	viewport.add_child(horizon)

	var sprite := SpineSprite.new()
	sprite.skeleton_data_res = skel_data
	# Root is at floor baseline (500, 1070); balanced margin so tall wide-open jaws & left blades never kiss frame edges!
	sprite.position = Vector2(342.0, 474.0)
	sprite.scale = Vector2(0.345, 0.345)
	sprite.set_update_mode(SpineConstant.UpdateMode_Manual)
	viewport.add_child(sprite)

	await process_frame
	await process_frame

	var st = sprite.get_animation_state()
	var skel = sprite.get_skeleton()
	var dt := 1.0 / fps

	for clip in CLIPS:
		var cname: String = clip["name"]
		var dur: float = clip["dur"]
		var is_loop: bool = clip["loop"]
		var out_dir := out_root.path_join(cname)
		_prepare_clean_dir(out_dir)

		st.clear_tracks()
		skel.set_to_setup_pose()
		skel.set_slots_to_setup_pose()
		var entry = st.set_animation(cname, is_loop, 0)
		entry.set_mix_duration(0.0)

		var steps := maxi(1, int(round(dur * fps)))
		for i in range(steps):
			if i == 0:
				sprite.update_skeleton(0.0001)
			else:
				sprite.update_skeleton(dt)
			await process_frame
			RenderingServer.force_draw(false)
			var img := viewport.get_texture().get_image()
			img.save_png(out_dir.path_join("%04d.png" % i))
		print("NATIVE_RENDER_CLIP_DONE %s (%d frames @ %.1ffps)" % [cname, steps, fps])

	print("NATIVE_RENDER_ALL_DONE")
	quit(0)
