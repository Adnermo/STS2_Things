extends SceneTree

# Native Godot 4.5.1 + SpineSprite stage renderer for 瓦库之余孽 (Vakuu's Remnant V5).
# Directly exercises Godot's libspine_godot runtime (setup_rot, 7-DOF shear, stepped
# card-back attachment swaps, 3-bone cardstock bending, S-curve whips, additive glows).
#
# Usage:
#   godot --path d:\Things\Things-Workspace\STS2_Things --rendering-method gl_compatibility \
#         --resolution 540x540 --script res://tools/VakuuRemnantRig/render_native.gd -- <OUT_DIR> [FPS]

const ATLAS_PATH := "res://STS2_Things/animations/monsters/vakuu_remnant/vakuu_remnant.atlas"
const SPJSON_PATH := "res://STS2_Things/animations/monsters/vakuu_remnant/vakuu_remnant.spjson"

const CLIPS := [
	{"name": "idle_loop", "dur": 5.20, "loop": true},
	{"name": "attack", "dur": 1.35, "loop": false},
	{"name": "cast", "dur": 1.45, "loop": false},
	{"name": "power_up", "dur": 1.35, "loop": false},
	{"name": "fumble", "dur": 1.30, "loop": false},
	{"name": "plan_card", "dur": 0.64, "loop": false},
	{"name": "hurt", "dur": 0.60, "loop": false},
	{"name": "die", "dur": 1.45, "loop": false},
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

	# Clean dark Infinite Library slate stage + subtle grounded shadow ellipse
	var bg := ColorRect.new()
	bg.color = Color(0.086, 0.098, 0.129, 1.0)
	bg.size = Vector2(vp_w, vp_h)
	viewport.add_child(bg)

	var floor_band := ColorRect.new()
	floor_band.color = Color(0.062, 0.070, 0.095, 1.0)
	floor_band.position = Vector2(0, 442)
	floor_band.size = Vector2(vp_w, vp_h - 442)
	viewport.add_child(floor_band)

	var horizon := ColorRect.new()
	horizon.color = Color(0.20, 0.19, 0.28, 0.45)
	horizon.position = Vector2(0, 441)
	horizon.size = Vector2(vp_w, 2)
	viewport.add_child(horizon)

	var sprite := SpineSprite.new()
	sprite.skeleton_data_res = skel_data
	# Skeleton spans approx x=[-520..420], y=[0..960] in Spine-up -> y=[-960..0] in Godot-down.
	# Place root at (332, 474) with scale 0.405 so extreme left-thrown cards and full claws stay inside frame.
	sprite.position = Vector2(332.0, 474.0)
	sprite.scale = Vector2(0.405, 0.405)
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
			var t := float(i) * dt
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
