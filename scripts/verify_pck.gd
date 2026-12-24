extends SceneTree

var failures: Array[String] = []


func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() != 1:
		_fail("usage: verify_pck.gd <absolute-pck-path>")
		_finish()
		return

	var pck_path := args[0]
	if not ProjectSettings.load_resource_pack(pck_path, true):
		_fail("could not mount PCK: %s" % pck_path)
		_finish()
		return

	var background_slugs := [
		"things_gravetide_slug_boss_encounter",
		"things_origin_fogmog_boss_encounter",
		"things_scale_beetle_boss_encounter",
		"things_snapping_jaxtree_boss_encounter",
		"things_the_legacy_boss_encounter",
		"things_bowlbug_progenitor_boss_encounter",
		"things_cave_god_boss_encounter",
	]
	for slug in background_slugs:
		_verify_background(slug, true)
	# Depths & Act 3 Infinite Library layers reuse vanilla res://images/vfx/* particles mounted at game runtime.
	_verify_background("things_depths", false)
	_verify_background("things_vakuu_remnant_elite", false)

	_verify_texture("res://images/powers/things_quirk_power.png", Vector2i(256, 256))
	_verify_texture("res://images/powers/things_quirk_power_packed.png", Vector2i(64, 64))
	_verify_texture("res://images/powers/things_quirky_flutter_power.png", Vector2i(256, 256))
	_verify_texture("res://images/powers/things_quirky_flutter_power_packed.png", Vector2i(64, 64))
	for power in ["things_absorbent_sponge_power", "things_sponge_reservoir_power", "things_sponge_rinse_power", "things_lantern_blindness_power", "things_leech_infestation_power", "things_quicksilver_drop_power", "things_shared_kettle_power", "things_destroy_evidence_power", "things_compute_reallocation_power"]:
		_verify_texture("res://images/powers/%s.png" % power, Vector2i(256, 256))
		_verify_texture("res://images/powers/%s_packed.png" % power, Vector2i(64, 64))
	_verify_texture("res://images/atlases/power_atlas.sprites/things_quicksilver_drop_power.tres", Vector2i(64, 64))
	_verify_texture("res://images/atlases/power_atlas.sprites/things_shared_kettle_power.tres", Vector2i(64, 64))
	_verify_texture("res://images/atlases/power_atlas.sprites/things_destroy_evidence_power.tres", Vector2i(64, 64))
	_verify_texture("res://images/atlases/power_atlas.sprites/things_compute_reallocation_power.tres", Vector2i(64, 64))
	_verify_absent("res://images/powers/sponge_rinse_intent.png")
	_verify_absent("res://STS2_Things/Monsters/SpongeRinseIntent.cs")
	_verify_absent("res://STS2_Things/Compatibility/SpongeIntentRegistration.cs")
	_verify_absent("res://STS2_Things/Visuals/NThingsCreatureVisuals.cs")
	_verify_absent("res://STS2_Things/Visuals/GeneratedCutoutRigData.cs")
	_verify_absent("res://STS2_Things/Cards/ThingsRecall.cs")
	_verify_absent("res://STS2_Things/Powers/ThingsRecallPower.cs")
	_verify_absent("res://STS2_Things/Powers/ThingsSoulfyshDiseasePower.cs")
	_verify_absent("res://STS2_Things/Hooks/DrawFromDiscardPatch.cs")
	_verify_absent("res://images/packed/card_portraits/silent/things_recall.png")
	_verify_absent("res://images/powers/things_recall_power.png")
	_verify_absent("res://images/powers/things_recall_power_packed.png")
	_verify_absent("res://images/atlases/power_atlas.sprites/things_recall_power.tres")
	_verify_absent("res://images/powers/things_soulfysh_disease_power.png")
	_verify_absent("res://images/powers/things_soulfysh_disease_power_packed.png")
	_verify_absent("res://images/atlases/power_atlas.sprites/things_soulfysh_disease_power.tres")
	var card_portraits := [
		"res://images/packed/card_portraits/defect/things_reuse.png",
		"res://images/packed/card_portraits/defect/things_gene_reprogramming.png",
		"res://images/packed/card_portraits/defect/things_compute_reallocation.png",
		"res://images/packed/card_portraits/ironclad/things_collision.png",
		"res://images/packed/card_portraits/silent/things_pack_up.png",
		"res://images/packed/card_portraits/silent/things_destroy_evidence.png",
		"res://images/packed/card_portraits/silent/things_soulfysh_disease.png",
		"res://images/packed/card_portraits/necrobinder/things_pamper.png",
		"res://images/packed/card_portraits/necrobinder/things_soul_plunder.png",
	]
	for portrait_path in card_portraits:
		_verify_texture(portrait_path, Vector2i(1000, 760))
	for merchant_hand in [
		["res://images/ui/merchant_bargain/merchant_paper.png", 360],
		["res://images/ui/merchant_bargain/merchant_rock.png", 320],
		["res://images/ui/merchant_bargain/merchant_scissors.png", 360],
	]:
		_verify_texture_visible_width(
			merchant_hand[0],
			Vector2i(422, 1200),
			merchant_hand[1],
		)
	_verify_absent("res://images/relics/energy_bottle.png")
	_verify_absent("res://images/atlases/relic_atlas.sprites/energy_bottle.tres")
	_verify_absent(
		"res://images/atlases/relic_outline_atlas.sprites/energy_bottle.tres"
	)
	for relic_slug in [
		"things_almond_water",
		"things_amber_comb_core",
		"things_anesthetic_chart",
		"things_borrowed_ember",
		"things_bottled_echo",
		"things_chilled_wax_parcel",
		"things_curse_remover",
		"things_hot_wax_parcel",
		"things_magic_glove",
		"things_medusa_hair",
		"things_mycelial_deposit",
		"things_narrow_viewfinder",
		"things_return_receipt",
		"things_shadow_claim_ticket",
		"things_white_flag",
	]:
		_verify_texture("res://images/relics/%s.png" % relic_slug, Vector2i(256, 256))
		_verify_texture("res://images/relics/%s_packed.png" % relic_slug, Vector2i(85, 85))
		_verify_texture(
			"res://images/atlases/relic_outline_atlas.sprites/%s_outline.png" % relic_slug,
			Vector2i(85, 85),
		)
		_verify_texture(
			"res://images/atlases/relic_atlas.sprites/%s.tres" % relic_slug,
			Vector2i(85, 85),
		)
		_verify_texture(
			"res://images/atlases/relic_outline_atlas.sprites/%s.tres" % relic_slug,
			Vector2i(85, 85),
		)
	_verify_texture(
		"res://images/events/things_cutting_it_close.png",
		Vector2i(3440, 1616),
	)
	_verify_texture(
		"res://images/enchantments/things_split.png",
		Vector2i(64, 64),
	)
	_verify_texture(
		"res://images/enchantments/things_counterfeit_approval.png",
		Vector2i(64, 64),
	)
	for potion_slug in [
		"things_sealing_wax",
		"things_scalding_draught",
		"things_slick_oil",
		"things_vitreous_serum",
		"things_knell_oil",
		"things_sovereign_polish",
		"things_porcelain_seal",
		"things_prism_phial",
		"things_hearthside_brew",
		"things_cinder_jar",
		"things_sifting_tonic",
		"things_quicksilver_drop",
		"things_supercoolant",
		"things_toll_ash",
		"things_starlight_quench",
		"things_lancet_vinegar",
		"things_starforge_grit",
		"things_miasma_sac",
		"things_sleight_ink",
		"things_shared_kettle",
		"things_negentropy",
	]:
		_verify_texture("res://images/potions/large/%s.png" % potion_slug, Vector2i(256, 256))
		_verify_texture("res://images/potions/%s_packed.png" % potion_slug, Vector2i(80, 80))
		_verify_texture(
			"res://images/atlases/potion_outline_atlas.sprites/%s_outline.png" % potion_slug,
			Vector2i(80, 80),
		)
		_verify_texture(
			"res://images/atlases/potion_atlas.sprites/%s.tres" % potion_slug,
			Vector2i(80, 80),
		)
		_verify_texture(
			"res://images/atlases/potion_outline_atlas.sprites/%s.tres" % potion_slug,
			Vector2i(80, 80),
		)
	_verify_potion_localization("eng")
	_verify_potion_localization("zhs")
	_verify_event_localization("eng")
	_verify_event_localization("zhs")
	_verify_intentgraph_resources()
	_verify_texture(
		"res://STS2_Things/animations/monsters/quirky_hopper/quirkyhopper.png",
		Vector2i(1269, 269),
	)
	_verify_texture(
		"res://STS2_Things/animations/monsters/quirky_hopper/quirky_hopper_bow.png",
		Vector2i(141, 91),
	)
	_verify_file("res://scenes/creature_visuals/quirky_hopper.tscn")
	_verify_texture(
		"res://STS2_Things/animations/monsters/gravetide_slug/gravetide_slug.png",
		Vector2i(3132, 608),
	)
	_verify_file(
		"res://STS2_Things/animations/monsters/gravetide_slug/gravetide_slug.spatlas"
	)
	_verify_file(
		"res://STS2_Things/animations/monsters/gravetide_slug/gravetide_slug_skel_data.tres"
	)
	_verify_file("res://scenes/creature_visuals/gravetide_slug.tscn")
	_verify_file("res://animations/monsters/cave_god/cave_god.spatlas")
	_verify_file("res://animations/monsters/cave_god/cave_god.spskel")
	_verify_file("res://animations/monsters/cave_god/cave_god.spjson")
	_verify_file("res://animations/monsters/cave_god/cave_god_skeleton_data.tres")
	_verify_file("res://scenes/creature_visuals/things_cave_god.tscn")
	_verify_file("res://scenes/creature_visuals/things_cave_god_left_hand.tscn")
	_verify_file("res://scenes/creature_visuals/things_cave_god_right_hand.tscn")
	_verify_file("res://scenes/creature_visuals/things_the_legacy.tscn")
	_verify_file("res://STS2_Things/animations/monsters/the_legacy/the_legacy_skel_data.tres")
	_verify_wav_loop("res://music/gravetide_slug/gravetide_slug_boss_theme.wav", 6500000)
	_verify_wav_loop("res://music/human_face_tower/human_face_tower_boss_theme.wav", 5500000)
	_verify_wav_loop("res://music/cave_god/cave_god_boss_theme.wav", 5800000)
	_verify_wav_loop("res://music/bowlbug_progenitor/bowlbug_progenitor_boss_theme.wav", 6000000)
	_verify_wav_loop("res://music/abyssal_inkmaw/abyssal_inkmaw_boss_theme.wav", 5500000)
	_verify_wav_loop("res://music/origin_fogmog/origin_fogmog_boss_theme.wav", 5000000)
	_verify_wav_loop("res://music/scale_beetle/scale_beetle_boss_theme.wav", 4000000)
	_verify_wav_loop("res://music/depths/depths_a1_combat.wav", 4500000)
	_verify_wav_loop("res://music/depths/depths_a1_explore.wav", 2000000)
	_verify_wav_loop("res://music/depths/depths_a2_combat.wav", 4000000)
	_verify_wav_loop("res://music/depths/depths_a2_explore.wav", 1000000)
	_verify_wav_loop("res://music/journey/journey_rest_site_theme.wav", 9000000)
	_verify_wav_loop("res://sfx/journey/ice_cellar_ambience.wav", 400000)
	_verify_wav_loop("res://sfx/journey/corridor_shop_ambience.wav", 400000)
	for region in ["overgrowth", "underdocks", "hive", "things_depths", "glory", "things_journey"]:
		for state in ["locked", "unlocked"]:
			_verify_texture(
				"res://images/packed/map/crossroad_locks/crossroad_lock_%s_%s.png" % [region, state],
				Vector2i(128, 128),
			)
			_verify_texture(
				"res://images/packed/map/crossroad_locks/crossroad_lock_%s_%s_outline.png" % [region, state],
				Vector2i(128, 128),
			)
	for sfx_path in [
		"res://sfx/abyssal_inkmaw/inkmaw_ink_drench-01.wav",
		"res://sfx/abyssal_inkmaw/inkmaw_ink_wash-01.wav",
		"res://sfx/abyssal_inkmaw/inkmaw_ink_wash-02.wav",
		"res://sfx/bosses/gravetide_goop-01.wav",
		"res://sfx/bosses/gravetide_goop-02.wav",
		"res://sfx/cave_god/cave_god_hurt-01.wav",
		"res://sfx/cave_god/cave_god_hurt-02.wav",
		"res://sfx/cave_god/cave_god_hurt-03.wav",
		"res://sfx/cave_god/cave_god_hurt-04.wav",
		"res://sfx/cave_god/cave_god_hurt-05.wav",
		"res://sfx/events/event_coin_scale-01.wav",
		"res://sfx/events/event_coin_scale-02.wav",
		"res://sfx/events/event_electric_zap-01.wav",
		"res://sfx/events/event_electric_zap-02.wav",
		"res://sfx/events/event_scissors_snip-01.wav",
		"res://sfx/events/event_scissors_snip-02.wav",
		"res://sfx/events/event_stone_door-01.wav",
		"res://sfx/events/event_vending_clunk-01.wav",
		"res://sfx/events/event_vending_clunk-02.wav",
		"res://sfx/gravetide_slug/gravetide_slug_attack-01.wav",
		"res://sfx/gravetide_slug/gravetide_slug_attack-02.wav",
		"res://sfx/gravetide_slug/gravetide_slug_attack_light-01.wav",
		"res://sfx/gravetide_slug/gravetide_slug_attack_light-02.wav",
		"res://sfx/gravetide_slug/gravetide_slug_attack_light-03.wav",
		"res://sfx/gravetide_slug/gravetide_slug_devour-01.wav",
		"res://sfx/gravetide_slug/gravetide_slug_devour-02.wav",
		"res://sfx/gravetide_slug/gravetide_slug_devour_end-01.wav",
		"res://sfx/gravetide_slug/gravetide_slug_devour_end-02.wav",
		"res://sfx/gravetide_slug/gravetide_slug_die-01.wav",
		"res://sfx/gravetide_slug/gravetide_slug_die-02.wav",
		"res://sfx/gravetide_slug/gravetide_slug_hurt-01.wav",
		"res://sfx/gravetide_slug/gravetide_slug_hurt-02.wav",
		"res://sfx/gravetide_slug/gravetide_slug_hurt-03.wav",
		"res://sfx/gravetide_slug/gravetide_slug_hurt-04.wav",
		"res://sfx/minigames/bilge_flag-01.wav",
		"res://sfx/minigames/bilge_flag-02.wav",
		"res://sfx/minigames/bilge_flood-01.wav",
		"res://sfx/minigames/bilge_mine-01.wav",
		"res://sfx/minigames/bilge_probe-01.wav",
		"res://sfx/minigames/bilge_probe-02.wav",
		"res://sfx/minigames/cauldron_countdown-01.wav",
		"res://sfx/minigames/cauldron_gong-01.wav",
		"res://sfx/minigames/cauldron_grab-01.wav",
		"res://sfx/minigames/cauldron_grab-02.wav",
		"res://sfx/minigames/cauldron_miss-01.wav",
		"res://sfx/minigames/clam_clamp-01.wav",
		"res://sfx/minigames/clam_clamp-02.wav",
		"res://sfx/minigames/clam_drop-01.wav",
		"res://sfx/minigames/clam_slip-01.wav",
		"res://sfx/minigames/clam_winch-01.wav",
		"res://sfx/minigames/loom_rune_step-01.wav",
		"res://sfx/minigames/loom_rune_step-02.wav",
		"res://sfx/minigames/loom_rune_step-03.wav",
		"res://sfx/minigames/loom_rune_step-04.wav",
		"res://sfx/minigames/loom_undo-01.wav",
		"res://sfx/minigames/loom_weave-01.wav",
		"res://sfx/minigames/minigame_lose-01.wav",
		"res://sfx/minigames/plinko_bumper-01.wav",
		"res://sfx/minigames/plinko_bumper-02.wav",
		"res://sfx/minigames/plinko_drop-01.wav",
		"res://sfx/minigames/plinko_peg-01.wav",
		"res://sfx/minigames/plinko_peg-02.wav",
		"res://sfx/minigames/plinko_peg-03.wav",
		"res://sfx/minigames/plinko_tick-01.wav",
		"res://sfx/minigames/plinko_tick-02.wav",
		"res://sfx/minigames/rps_pump-01.wav",
		"res://sfx/minigames/rps_pump-02.wav",
		"res://sfx/minigames/rps_reveal-01.wav",
		"res://sfx/minigames/ui_click-01.wav",
		"res://sfx/minigames/ui_click-02.wav",
		"res://sfx/monsters/myco_pulse-01.wav",
		"res://sfx/monsters/myco_pulse-02.wav",
		"res://sfx/monsters/stone_crumble-01.wav",
		"res://sfx/monsters/stone_crumble-02.wav",
		"res://sfx/monsters/train_mg_shot-01.wav",
		"res://sfx/monsters/train_mg_shot-02.wav",
		"res://sfx/monsters/train_mg_shot-03.wav",
		"res://sfx/monsters/train_car_wreck-01.wav",
		"res://sfx/monsters/train_car_wreck-02.wav",
		"res://sfx/monsters/train_car_shift-01.wav",
		"res://sfx/monsters/train_car_shift-02.wav",
		"res://sfx/journey/rail_chest_hover-01.wav",
		"res://sfx/journey/rail_chest_hover-02.wav",
		"res://sfx/journey/rail_chest_open-01.wav",
		"res://sfx/journey/rail_chest_open-02.wav",
		"res://sfx/journey/corridor_chest_hover-01.wav",
		"res://sfx/journey/corridor_chest_hover-02.wav",
		"res://sfx/journey/corridor_chest_open-01.wav",
		"res://sfx/journey/corridor_chest_open-02.wav",
		"res://sfx/journey/ice_cellar_rug_open-01.wav",
		"res://sfx/journey/ice_cellar_rug_open-02.wav",
		"res://sfx/journey/ice_cellar_rug_close-01.wav",
		"res://sfx/journey/ice_cellar_rug_close-02.wav",
		"res://sfx/journey/ice_cellar_ice_break-01.wav",
		"res://sfx/journey/ice_cellar_ice_break-02.wav",
		"res://sfx/journey/corridor_shop_rug_open-01.wav",
		"res://sfx/journey/corridor_shop_rug_open-02.wav",
		"res://sfx/journey/corridor_shop_rug_close-01.wav",
		"res://sfx/journey/corridor_shop_rug_close-02.wav",
		"res://sfx/journey/corridor_shop_purchase-01.wav",
		"res://sfx/journey/corridor_shop_purchase-02.wav",
		"res://sfx/monsters/train_turret_aim-01.wav",
		"res://sfx/monsters/train_turret_aim-02.wav",
		"res://sfx/origin_fogmog/origin_fogmog_attack-01.wav",
		"res://sfx/origin_fogmog/origin_fogmog_attack-02.wav",
		"res://sfx/origin_fogmog/origin_fogmog_attack-03.wav",
		"res://sfx/origin_fogmog/origin_fogmog_die-01.wav",
		"res://sfx/origin_fogmog/origin_fogmog_die-02.wav",
		"res://sfx/origin_fogmog/origin_fogmog_die-03.wav",
		"res://sfx/origin_fogmog/origin_fogmog_hurt-01.wav",
		"res://sfx/origin_fogmog/origin_fogmog_hurt-02.wav",
		"res://sfx/origin_fogmog/origin_fogmog_hurt-03.wav",
		"res://sfx/origin_fogmog/origin_fogmog_hurt-04.wav",
		"res://sfx/origin_fogmog/origin_fogmog_hurt-05.wav",
		"res://sfx/origin_fogmog/origin_fogmog_hurt-06.wav",
		"res://sfx/origin_fogmog/origin_fogmog_summon-01.wav",
		"res://sfx/origin_fogmog/origin_fogmog_summon-02.wav",
		"res://sfx/origin_fogmog/origin_fogmog_summon-03.wav",
		"res://sfx/vfx/card_ink_wash-01.wav",
		"res://sfx/vfx/card_ink_wash-02.wav",
	]:
		_verify_wav_oneshot(sfx_path)
	_verify_texture(
		"res://images/rooms/journey_train/journey_train_parallel_turret.png",
		Vector2i(512, 288),
	)
	_verify_texture(
		"res://images/rooms/journey_train/journey_train_parallel_turret_wrecked.png",
		Vector2i(512, 288),
	)
	_verify_texture("res://images/rooms/journey_rail_treasure/platform_pool.png", Vector2i(1320, 520))
	_verify_texture("res://images/rooms/journey_rail_treasure/trunk_closed.png", Vector2i(1218, 804))
	_verify_texture("res://images/rooms/journey_rail_treasure/trunk_stroke.png", Vector2i(1218, 804))
	_verify_texture("res://images/rooms/journey_rail_treasure/trunk_base.png", Vector2i(1218, 804))
	_verify_texture("res://images/rooms/journey_rail_treasure/trunk_base_open.png", Vector2i(1218, 804))
	_verify_texture("res://images/rooms/journey_rail_treasure/trunk_interior_cavity.png", Vector2i(1218, 804))
	_verify_texture("res://images/rooms/journey_rail_treasure/trunk_lid_closed.png", Vector2i(1218, 804))
	_verify_texture("res://images/rooms/journey_rail_treasure/trunk_lid_open.png", Vector2i(1218, 804))
	_verify_texture("res://images/rooms/journey_rail_treasure/chest_shine.png", Vector2i(1040, 680))
	_verify_texture("res://images/rooms/journey_rail_treasure/ticket_tag_hanging.png", Vector2i(145, 300))
	_verify_texture("res://images/rooms/journey_rail_treasure/ticket_burst_ochre.png", Vector2i(220, 140))
	_verify_texture("res://images/rooms/journey_rail_treasure/ticket_burst_coral.png", Vector2i(190, 131))
	_verify_texture("res://images/rooms/journey_rail_treasure/ticket_burst_teal.png", Vector2i(220, 132))
	_verify_texture("res://images/rooms/journey_rail_treasure/trunk_strap_left.png", Vector2i(69, 148))
	_verify_texture("res://images/rooms/journey_rail_treasure/trunk_strap_right.png", Vector2i(78, 162))
	var rail_chest_shader := ResourceLoader.load("res://shaders/vfx/journey_rail_chest.gdshader")
	if not (rail_chest_shader is Shader):
		_fail("Missing or invalid res://shaders/vfx/journey_rail_chest.gdshader")
	_verify_texture("res://images/rooms/journey_corridor_treasure/corridor_floor_pool.png", Vector2i(1320, 520))
	_verify_texture("res://images/rooms/journey_corridor_treasure/coffer_closed.png", Vector2i(1218, 804))
	_verify_texture("res://images/rooms/journey_corridor_treasure/coffer_stroke.png", Vector2i(1218, 804))
	_verify_texture("res://images/rooms/journey_corridor_treasure/coffer_base.png", Vector2i(1218, 804))
	_verify_texture("res://images/rooms/journey_corridor_treasure/coffer_interior_cavity.png", Vector2i(1218, 804))
	_verify_texture("res://images/rooms/journey_corridor_treasure/coffer_lid_closed.png", Vector2i(1218, 804))
	_verify_texture("res://images/rooms/journey_corridor_treasure/coffer_lid_open.png", Vector2i(1218, 804))
	_verify_texture("res://images/rooms/journey_corridor_treasure/coffer_shine.png", Vector2i(1040, 680))
	_verify_texture("res://images/rooms/journey_corridor_treasure/astrolabe_dial.png", Vector2i(220, 220))
	_verify_texture("res://images/rooms/journey_corridor_treasure/prop_amber_prism.png", Vector2i(180, 220))
	_verify_texture("res://images/rooms/journey_corridor_treasure/prop_sapphire_pane.png", Vector2i(170, 220))
	_verify_texture("res://images/rooms/journey_corridor_treasure/prop_gallery_bookmark.png", Vector2i(140, 280))
	var corridor_chest_shader := ResourceLoader.load("res://shaders/vfx/journey_corridor_chest.gdshader")
	if not (corridor_chest_shader is Shader):
		_fail("Missing or invalid res://shaders/vfx/journey_corridor_chest.gdshader")
	# Christmas Hats (seasonal non-Factory monster hats)
	_verify_texture("res://images/vfx/christmas_hat/santa_hat_left_base.png", Vector2i(262, 197))
	_verify_texture("res://images/vfx/christmas_hat/santa_hat_left_tail.png", Vector2i(132, 113))
	_verify_texture("res://images/vfx/christmas_hat/santa_hat_right_base.png", Vector2i(239, 224))
	_verify_texture("res://images/vfx/christmas_hat/santa_hat_right_tail.png", Vector2i(122, 122))
	_verify_texture("res://images/vfx/christmas_hat/santa_hat_perky_base.png", Vector2i(206, 267))
	_verify_texture("res://images/vfx/christmas_hat/santa_hat_perky_tail.png", Vector2i(133, 115))
	# Stamp Book rework relic & rest-site icon
	_verify_texture("res://images/relics/things_shop_stamp.png", Vector2i(256, 256))
	_verify_texture("res://images/relics/things_shop_stamp_packed.png", Vector2i(85, 85))
	_verify_texture("res://images/atlases/relic_atlas.sprites/things_shop_stamp.tres", Vector2i(85, 85))
	_verify_texture("res://images/atlases/relic_outline_atlas.sprites/things_shop_stamp.tres", Vector2i(85, 85))
	_verify_texture("res://images/ui/rest_site/option_things_stamp_book.png", Vector2i(256, 169))
	_verify_texture("res://images/rooms/journey_rail_ice_cellar/ice_cellar_carriage_bg.png", Vector2i(2560, 1200))
	_verify_texture("res://images/rooms/journey_rail_ice_cellar/window_vista_far.png", Vector2i(3840, 480))
	_verify_texture("res://images/rooms/journey_rail_ice_cellar/window_vista_near.png", Vector2i(3072, 480))
	_verify_texture("res://images/rooms/journey_rail_ice_cellar/ice_cellar_rug.png", Vector2i(1920, 1075))
	_verify_texture("res://images/rooms/journey_rail_ice_cellar/ice_veil_card_01.png", Vector2i(344, 462))
	_verify_texture("res://images/rooms/journey_rail_ice_cellar/ice_veil_card_02.png", Vector2i(344, 462))
	_verify_texture("res://images/rooms/journey_rail_ice_cellar/ice_veil_card_03.png", Vector2i(344, 462))
	_verify_texture("res://images/rooms/journey_rail_ice_cellar/ice_veil_item_01.png", Vector2i(210, 210))
	_verify_texture("res://images/rooms/journey_rail_ice_cellar/ice_veil_item_02.png", Vector2i(210, 210))
	_verify_texture("res://images/rooms/journey_rail_ice_cellar/ice_veil_card_back.png", Vector2i(344, 462))
	_verify_texture("res://images/rooms/journey_rail_ice_cellar/ice_veil_item_back.png", Vector2i(210, 210))
	var ice_bg_shader := ResourceLoader.load("res://shaders/vfx/journey_rail_ice_cellar_bg.gdshader")
	if not (ice_bg_shader is Shader):
		_fail("Missing or invalid res://shaders/vfx/journey_rail_ice_cellar_bg.gdshader")
	var ice_window_snow_shader := ResourceLoader.load("res://shaders/vfx/journey_rail_ice_cellar_window_snow.gdshader")
	if not (ice_window_snow_shader is Shader):
		_fail("Missing or invalid res://shaders/vfx/journey_rail_ice_cellar_window_snow.gdshader")
	var ice_rug_shader := ResourceLoader.load("res://shaders/vfx/journey_rail_ice_cellar_rug.gdshader")
	if not (ice_rug_shader is Shader):
		_fail("Missing or invalid res://shaders/vfx/journey_rail_ice_cellar_rug.gdshader")
	_verify_texture("res://images/rooms/journey_corridor_skybridge/corridor_shop_room_bg.png", Vector2i(2560, 1200))
	_verify_texture("res://images/rooms/journey_corridor_skybridge/corridor_shop_sky_mask.png", Vector2i(2560, 1200))
	_verify_texture("res://images/rooms/journey_corridor_skybridge/corridor_shop_rug.png", Vector2i(1920, 1075))
	var corridor_shop_bg_shader := ResourceLoader.load("res://shaders/vfx/journey_corridor_shop_bg.gdshader")
	if not (corridor_shop_bg_shader is Shader):
		_fail("Missing or invalid res://shaders/vfx/journey_corridor_shop_bg.gdshader")
	var corridor_shop_sky_shader := ResourceLoader.load("res://shaders/vfx/journey_corridor_shop_sky.gdshader")
	if not (corridor_shop_sky_shader is Shader):
		_fail("Missing or invalid res://shaders/vfx/journey_corridor_shop_sky.gdshader")
	var corridor_shop_rug_shader := ResourceLoader.load("res://shaders/vfx/journey_corridor_shop_rug.gdshader")
	if not (corridor_shop_rug_shader is Shader):
		_fail("Missing or invalid res://shaders/vfx/journey_corridor_shop_rug.gdshader")
	_verify_texture(
		"res://images/rooms/journey_train/journey_train_parallel_turret_base.png",
		Vector2i(512, 288),
	)
	_verify_texture(
		"res://images/rooms/journey_train/journey_train_parallel_turret_housing.png",
		Vector2i(512, 288),
	)
	_verify_texture(
		"res://images/rooms/journey_train/journey_train_parallel_turret_mantlet_front.png",
		Vector2i(512, 288),
	)
	_verify_texture(
		"res://images/rooms/journey_train/journey_train_parallel_turret_gear.png",
		Vector2i(128, 128),
	)
	_verify_texture(
		"res://images/rooms/journey_train/journey_train_parallel_turret_barrel.png",
		Vector2i(320, 128),
	)
	_verify_texture(
		"res://images/rooms/journey_train/journey_train_parallel_turret_cupola_wrap.png",
		Vector2i(1024, 256),
	)
	_verify_texture(
		"res://images/rooms/journey_train/journey_train_parallel_turret_dome_cap.png",
		Vector2i(256, 256),
	)
	_verify_texture(
		"res://images/rooms/journey_train/journey_train_parallel_turret_drum.png",
		Vector2i(144, 144),
	)
	_verify_texture(
		"res://images/rooms/journey_train/journey_train_parallel_turret_lamp.png",
		Vector2i(96, 96),
	)
	_verify_texture(
		"res://images/rooms/journey_train/journey_train_parallel_turret_lamp_front.png",
		Vector2i(96, 96),
	)
	_verify_texture(
		"res://images/rooms/journey_train/journey_train_parallel_turret_muzzle_front.png",
		Vector2i(96, 96),
	)
	_verify_file("res://shaders/backgrounds/train_parallel_turret_2d.gdshader")
	if _verify_csharp_placeholder_tree("res://STS2_Things") == 0:
		_fail("PCK exposes no C# script placeholders under res://STS2_Things")

	_finish()


func _verify_background(slug: String, load_layers: bool = true) -> void:
	var root := "res://scenes/backgrounds/%s" % slug
	var main_scene := "%s/%s_background.tscn" % [root, slug]
	if not FileAccess.file_exists(main_scene):
		_fail("missing background scene in PCK: %s" % main_scene)

	var layer_dir_path := "%s/layers" % root
	var layer_dir := DirAccess.open(layer_dir_path)
	if layer_dir == null:
		_fail("missing background layer directory in PCK: %s" % layer_dir_path)
		return

	var layer_count := 0
	layer_dir.list_dir_begin()
	var entry := layer_dir.get_next()
	while not entry.is_empty():
		if layer_dir.current_is_dir():
			_fail("unexpected subdirectory in background layers: %s/%s" % [layer_dir_path, entry])
		elif entry.ends_with(".remap"):
			_fail("runtime directory exposes unloadable remap entry: %s/%s" % [layer_dir_path, entry])
		elif not entry.ends_with(".tscn"):
			_fail("unexpected background layer entry: %s/%s" % [layer_dir_path, entry])
		else:
			layer_count += 1
			var scene_path := "%s/%s" % [layer_dir_path, entry]
			if not FileAccess.file_exists(scene_path):
				_fail("missing background layer scene in PCK: %s" % scene_path)
			elif load_layers:
				var resource := ResourceLoader.load(scene_path, "PackedScene")
				if not resource is PackedScene:
					_fail("background layer is not loadable as PackedScene: %s" % scene_path)
		entry = layer_dir.get_next()
	layer_dir.list_dir_end()

	if layer_count == 0:
		_fail("background has no loadable layer scenes: %s" % slug)


func _verify_texture(path: String, expected_size: Vector2i) -> void:
	var resource := ResourceLoader.load(path, "Texture2D")
	if not resource is Texture2D:
		_fail("texture is not loadable as Texture2D: %s" % path)
		return

	var texture := resource as Texture2D
	var actual_size := Vector2i(texture.get_width(), texture.get_height())
	if actual_size != expected_size:
		_fail("texture has size %s, expected %s: %s" % [actual_size, expected_size, path])


func _verify_texture_visible_width(
	path: String,
	expected_size: Vector2i,
	minimum_visible_width: int,
) -> void:
	_verify_texture(path, expected_size)
	var texture := ResourceLoader.load(path, "Texture2D") as Texture2D
	if texture == null:
		return
	var image := texture.get_image()
	var visible_bounds := image.get_used_rect()
	if visible_bounds.size.x < minimum_visible_width:
		_fail(
			"texture visible width is %d, expected at least %d: %s"
			% [visible_bounds.size.x, minimum_visible_width, path]
		)
	var cuff_color := image.get_pixel(211, 610)
	if cuff_color.a < 0.95 or cuff_color.g >= 0.55 or cuff_color.b <= cuff_color.g * 1.35:
		_fail("merchant sleeve is absent at the top-edge sample: %s" % path)
	if path.ends_with("merchant_rock.png"):
		for y in range(0, 160):
			for x in range(40, 310):
				var color := image.get_pixel(x, y)
				if (
					color.a > 0.2
					and color.r > 0.72
					and color.g > 0.68
					and color.b > 0.62
				):
					_fail(
						"dorsal rock fist exposes a four-finger nail at (%d, %d): %s"
						% [x, y, path]
					)
					return


func _verify_absent(path: String) -> void:
	if ResourceLoader.exists(path) or FileAccess.file_exists(path):
		_fail("unpublished asset is present in PCK: %s" % path)


func _verify_potion_localization(language: String) -> void:
	var path := "res://STS2_Things/localization/%s/potions.json" % language
	if not FileAccess.file_exists(path):
		_fail("missing potion localization table in PCK: %s" % path)
		return
	var file := FileAccess.open(path, FileAccess.READ)
	if file == null:
		_fail("could not open potion localization table in PCK: %s" % path)
		return
	var parsed: Variant = JSON.parse_string(file.get_as_text())
	if not parsed is Dictionary:
		_fail("potion localization table is not valid JSON: %s" % path)
		return
	var table := parsed as Dictionary
	var required_potion_keys := [
		"THINGS_SEALING_WAX.title",
		"THINGS_SEALING_WAX.description",
		"THINGS_SCALDING_DRAUGHT.title",
		"THINGS_SCALDING_DRAUGHT.description",
		"THINGS_SLICK_OIL.title",
		"THINGS_SLICK_OIL.description",
		"THINGS_SLICK_OIL.selectionScreenPrompt",
		"THINGS_SLICK_OIL.discardSelectionPrompt",
		"THINGS_VITREOUS_SERUM.title",
		"THINGS_VITREOUS_SERUM.description",
		"THINGS_KNELL_OIL.title",
		"THINGS_KNELL_OIL.description",
		"THINGS_SOVEREIGN_POLISH.title",
		"THINGS_SOVEREIGN_POLISH.description",
		"THINGS_PORCELAIN_SEAL.title",
		"THINGS_PORCELAIN_SEAL.description",
		"THINGS_PRISM_PHIAL.title",
		"THINGS_PRISM_PHIAL.description",
		"THINGS_PRISM_PHIAL.selectionScreenPrompt",
		"THINGS_HEARTHSIDE_BREW.title",
		"THINGS_HEARTHSIDE_BREW.description",
		"THINGS_CINDER_JAR.title",
		"THINGS_CINDER_JAR.description",
		"THINGS_CINDER_JAR.selectionScreenPrompt",
		"THINGS_SIFTING_TONIC.title",
		"THINGS_SIFTING_TONIC.description",
		"THINGS_SIFTING_TONIC.selectionScreenPrompt",
		"THINGS_QUICKSILVER_DROP.title",
		"THINGS_QUICKSILVER_DROP.description",
		"THINGS_SUPERCOOLANT.title",
		"THINGS_SUPERCOOLANT.description",
		"THINGS_TOLL_ASH.title",
		"THINGS_TOLL_ASH.description",
		"THINGS_STARLIGHT_QUENCH.title",
		"THINGS_STARLIGHT_QUENCH.description",
		"THINGS_LANCET_VINEGAR.title",
		"THINGS_LANCET_VINEGAR.description",
		"THINGS_STARFORGE_GRIT.title",
		"THINGS_STARFORGE_GRIT.description",
		"THINGS_MIASMA_SAC.title",
		"THINGS_MIASMA_SAC.description",
		"THINGS_SLEIGHT_INK.title",
		"THINGS_SLEIGHT_INK.description",
		"THINGS_SLEIGHT_INK.selectionScreenPrompt",
		"THINGS_SHARED_KETTLE.title",
		"THINGS_SHARED_KETTLE.description",
		"THINGS_NEGENTROPY.title",
		"THINGS_NEGENTROPY.description",
	]
	for key in required_potion_keys:
		if not table.has(key) or not table[key] is String or (table[key] as String).strip_edges().is_empty():
			_fail("missing or empty potion localization key %s in %s" % [key, path])
	if table.has("THINGS_SEALING_WAX.description") and not str(table["THINGS_SEALING_WAX.description"]).contains("{Block}"):
		_fail("THINGS_SEALING_WAX.description missing {Block} placeholder in %s" % path)


func _verify_event_localization(language: String) -> void:
	var path := "res://STS2_Things/localization/%s/events.json" % language
	if not FileAccess.file_exists(path):
		_fail("missing event localization table in PCK: %s" % path)
		return

	var file := FileAccess.open(path, FileAccess.READ)
	if file == null:
		_fail("could not open Cutting It Close localization table in PCK: %s" % path)
		return
	var parsed: Variant = JSON.parse_string(file.get_as_text())
	if not parsed is Dictionary:
		_fail("Cutting It Close localization table is not valid JSON: %s" % path)
		return

	var table := parsed as Dictionary
	var expected_prefix_counts := {
		"THINGS_ROBBERY_FAKE_MERCHANT.": 11,
		"THINGS_BACKROOMS.": 30,
		"THINGS_MEDUSA.": 18,
		"THINGS_CUTTING_IT_CLOSE.": 18,
	}
	for prefix in expected_prefix_counts:
		var actual_count := 0
		for key in table:
			if str(key).begins_with(prefix):
				actual_count += 1
		if actual_count != expected_prefix_counts[prefix]:
			_fail(
				"unexpected %s localization key count in %s: %d"
				% [prefix, path, actual_count]
			)

	if table.has("THINGS_ROBBERY_FAKE_MERCHANT.pages.TAKERGOLDS.description"):
		_fail("stale fake-merchant gold result key remains in %s" % path)

	var required_fragments := {}
	if language == "eng":
		required_fragments = {
			"THINGS_ROBBERY_FAKE_MERCHANT.pages.INITIAL.description": "100% genuine!",
			"THINGS_ROBBERY_FAKE_MERCHANT.pages.TAKEGOLDS.description": "genuine [gold]Gold[/gold]",
			"THINGS_BACKROOMS.pages.SEARCH_FAIL.description": "This place is learning you...",
			"THINGS_MEDUSA.pages.GREET.description": "solid [aqua]rock[/aqua]",
		}
	else:
		required_fragments = {
			"THINGS_ROBBERY_FAKE_MERCHANT.pages.INITIAL.description": "如假包换！",
			"THINGS_ROBBERY_FAKE_MERCHANT.pages.TAKEGOLDS.description": "货真价实的[gold]金币[/gold]",
			"THINGS_BACKROOMS.pages.SEARCH_FAIL.description": "这个地方正在记住你……",
			"THINGS_MEDUSA.pages.GREET.description": "实心的[aqua]石头[/aqua]",
		}
	for key in required_fragments:
		if not table.has(key) or not str(table[key]).contains(required_fragments[key]):
			_fail("event localization is stale for %s in %s" % [key, path])

	_verify_event_narrative_wraps(table, path)

	var required_placeholders := {
		"THINGS_ROBBERY_FAKE_MERCHANT.pages.INITIAL.options.TAKEGOLDS.description": ["{GoldsCount}"],
		"THINGS_ROBBERY_FAKE_MERCHANT.pages.INITIAL.options.BEGINFIGHT.description": ["{FakeRelicsCount}"],
		"THINGS_BACKROOMS.pages.INITIAL.options.SEARCH_EXIT.description": ["{HpLoss}", "{SearchChance}"],
		"THINGS_BACKROOMS.pages.INITIAL.options.REST.description": ["{MaxHpLoss}", "{Heal}"],
		"THINGS_BACKROOMS.pages.SEARCH_FAIL.options.SEARCH_EXIT.description": ["{HpLoss}", "{SearchChance}"],
		"THINGS_BACKROOMS.pages.SEARCH_FAIL.options.REST.description": ["{MaxHpLoss}", "{Heal}"],
		"THINGS_BACKROOMS.pages.EXIT.options.ENCHANT_DISSOLVE.description": ["{Cards}"],
		"THINGS_MEDUSA.pages.INITIAL.options.OFFER_GOLD.description": ["{Gold}"],
		"THINGS_MEDUSA.pages.INITIAL.options.OFFER_GOLD_LOCKED.description": ["{Gold}"],
	}
	for key in required_placeholders:
		if not table.has(key):
			_fail("missing event localization key %s in %s" % [key, path])
			continue
		var value := str(table[key])
		for placeholder in required_placeholders[key]:
			if not value.contains(placeholder):
				_fail("missing placeholder %s in %s (%s)" % [placeholder, key, path])

	var required_keys := [
		"THINGS_CUTTING_IT_CLOSE.title",
		"THINGS_CUTTING_IT_CLOSE.pages.INITIAL.description",
		"THINGS_CUTTING_IT_CLOSE.pages.INITIAL.options.IMPROVISE.title",
		"THINGS_CUTTING_IT_CLOSE.pages.INITIAL.options.IMPROVISE.description",
		"THINGS_CUTTING_IT_CLOSE.pages.INITIAL.options.IMPROVISE_LOCKED.title",
		"THINGS_CUTTING_IT_CLOSE.pages.INITIAL.options.IMPROVISE_LOCKED.description",
		"THINGS_CUTTING_IT_CLOSE.pages.INITIAL.options.THROW.title",
		"THINGS_CUTTING_IT_CLOSE.pages.INITIAL.options.THROW.description",
		"THINGS_CUTTING_IT_CLOSE.pages.IMPROVISE.selectionScreenPrompt",
		"THINGS_CUTTING_IT_CLOSE.pages.THROW.selectionScreenPrompt",
		"THINGS_CUTTING_IT_CLOSE.pages.ABORTED.description",
		"THINGS_CUTTING_IT_CLOSE.pages.IMPROVISE.description",
		"THINGS_CUTTING_IT_CLOSE.pages.THROW.description",
	]
	for key in required_keys:
		if not table.has(key):
			_fail("missing localization key %s in %s" % [key, path])
		elif not table[key] is String or (table[key] as String).strip_edges().is_empty():
			_fail("empty localization key %s in %s" % [key, path])

	var improvise_key := "THINGS_CUTTING_IT_CLOSE.pages.INITIAL.options.IMPROVISE.description"
	if table.has(improvise_key):
		var description := str(table[improvise_key])
		if not description.contains("{Enchantment}") or not description.contains("[blue]2[/blue]"):
			_fail("improvise option does not describe two enchanted copies in %s" % path)


func _verify_event_narrative_wraps(table: Dictionary, path: String) -> void:
	for key in table:
		var key_text := str(key)
		if not key_text.ends_with(".description") or key_text.contains(".options."):
			continue
		var body := str(table[key])
		if body.contains("\r") or body.contains("\t"):
			_fail(
				"event narrative contains CR or tab characters: %s in %s"
				% [key_text, path]
			)


func _verify_intentgraph_resources() -> void:
	var def_path := "res://STS2_Things/intentgraph.json"
	if not FileAccess.file_exists(def_path):
		_fail("missing IntentGraph2 definitions in PCK: %s" % def_path)
	else:
		var def_file := FileAccess.open(def_path, FileAccess.READ)
		if def_file == null:
			_fail("could not open IntentGraph2 definitions in PCK: %s" % def_path)
		else:
			var parsed_def: Variant = JSON.parse_string(def_file.get_as_text())
			if not parsed_def is Dictionary or (parsed_def as Dictionary).is_empty():
				_fail("IntentGraph2 definitions JSON is invalid or empty: %s" % def_path)

	for language in ["eng", "zhs"]:
		var loc_path := "res://STS2_Things/localization/%s/intentgraph.json" % language
		if not FileAccess.file_exists(loc_path):
			_fail("missing IntentGraph2 localization table in PCK: %s" % loc_path)
			continue
		var loc_file := FileAccess.open(loc_path, FileAccess.READ)
		if loc_file == null:
			_fail("could not open IntentGraph2 localization table in PCK: %s" % loc_path)
			continue
		var parsed_loc: Variant = JSON.parse_string(loc_file.get_as_text())
		if not parsed_loc is Dictionary or (parsed_loc as Dictionary).is_empty():
			_fail("IntentGraph2 localization JSON is invalid or empty: %s" % loc_path)


func _verify_file(path: String) -> void:
	if not FileAccess.file_exists(path):
		_fail("missing required file in PCK: %s" % path)


func _verify_wav_loop(path: String, min_loop_end: int) -> void:
	var stream := ResourceLoader.load(path, "AudioStreamWAV") as AudioStreamWAV
	if stream == null:
		_fail("AudioStreamWAV is not loadable from PCK: %s" % path)
		return
	if stream.loop_mode != AudioStreamWAV.LOOP_FORWARD or stream.loop_end < min_loop_end:
		_fail("AudioStreamWAV loop contract failed (mode=%d, end=%d): %s" % [stream.loop_mode, stream.loop_end, path])


func _verify_wav_oneshot(path: String) -> void:
	var stream := ResourceLoader.load(path, "AudioStreamWAV") as AudioStreamWAV
	if stream == null:
		_fail("One-shot SFX AudioStreamWAV is not loadable from PCK: %s" % path)
		return
	if stream.loop_mode != AudioStreamWAV.LOOP_DISABLED or stream.get_length() <= 0.04:
		_fail("One-shot SFX contract failed (mode=%d, len=%.3fs): %s" % [stream.loop_mode, stream.get_length(), path])


func _verify_csharp_script_placeholder(path: String) -> void:
	if not FileAccess.file_exists(path):
		_fail("missing C# script path placeholder in PCK: %s" % path)
		return
	var file := FileAccess.open(path, FileAccess.READ)
	if file == null:
		_fail("could not open C# script path placeholder in PCK: %s" % path)
		return
	if file.get_length() > 1:
		_fail("C# source content leaked into PCK placeholder: %s" % path)


func _verify_csharp_placeholder_tree(root: String) -> int:
	var dir := DirAccess.open(root)
	if dir == null:
		_fail("missing C# placeholder directory in PCK: %s" % root)
		return 0

	var entries: Array[Dictionary] = []
	dir.list_dir_begin()
	var entry := dir.get_next()
	while not entry.is_empty():
		entries.append({"name": entry, "is_dir": dir.current_is_dir()})
		entry = dir.get_next()
	dir.list_dir_end()

	var placeholder_count := 0
	for item in entries:
		var path := "%s/%s" % [root, item["name"]]
		if item["is_dir"]:
			placeholder_count += _verify_csharp_placeholder_tree(path)
		elif path.ends_with(".cs"):
			placeholder_count += 1
			_verify_csharp_script_placeholder(path)
	return placeholder_count


func _fail(message: String) -> void:
	failures.append(message)
	printerr("PCK VERIFY: %s" % message)


func _finish() -> void:
	if failures.is_empty():
		print("STS2_Things PCK runtime asset contract: PASS")
		quit(0)
	else:
		printerr("STS2_Things PCK runtime asset contract: FAIL (%d)" % failures.size())
		quit(1)
