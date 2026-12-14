"""V18 Supple 12-Bone Hero Whip-Vine & 5-Bone Companion Canopy Tendrils Spine 4.2 Skeleton & Skinning
for ThingsSnappingJaxtree (闪光贾克斯树 — Colossal Right-Wall Ancient Overgrowth Tree Boss).

62 Bones / 31 Slots on native 1344x756 coordinate space (+110px top sway bleed & +280px ultrawide right bleed):
- Monumental right-wall braided trunk & sweeping left floor root (`trunk_base -> trunk_mid -> trunk_upper`).
- Overhanging top canopy ceiling (`canopy_crown`) articulated across 4 spring-damped cantilevered canopy boughs.
- 5 DISTINCT Companion Hanging Overgrowth Vines (`hang_vine_1..hang_vine_5`, 25 articulated pendulum bones `hv1_0..hv5_4`)
  layered across background canopy depth & foreground trunk flank with perpetual sinuous breeze drape.
- 4 hanging pendulum Jaxfruits (`fruit_1_b..fruit_4_b`) hung directly under the 4 russet calyxes `(606,128)..(923,160)`.
- 100% UNBROKEN tapered 12-bone Hero Whip-Liana (`vine_0..vine_7` + intermediate articulation `vine_1b..vine_4b`, `seg=65px`) anchored
  at `V0=(995, 142)` (`parent = trunk_upper`) in `+54°` down-left setup pose, overlapped by `trunk_vine_collar`."""
from __future__ import annotations

import math
import numpy as np

NAME = "snapping_jaxtree"
ORIGIN = (1042.0, 576.0)  # Exact camera-compensated floor anchor (cam_scale=0.88, vis_scale=1.50 -> right edge=1920, canopy=0..21%, root floor=797!)

ORDER = [
    "root_shadow",
    "hang_vine_1",
    "hang_vine_2",
    "hang_vine_3",
    "canopy_crown",
    "trunk_body",
    "hang_vine_4",
    "hang_vine_5",
    "burrow_trail",
    "entry_crater_back",
    "entry_clip",
    "giant_vine",
    "vine_sap_glow",
    "entry_crater_front",
    "entry_debris",
    "trunk_vine_collar",
    "trunk_absorb_glow",
    "trunk_veins_glow",
    "juice_splatter_trunk",
    "bloom_mist",
    "fruit_4",
    "fruit_4_glow",
    "fruit_3",
    "fruit_3_glow",
    "fruit_2",
    "fruit_2_glow",
    "fruit_1",
    "fruit_1_glow",
    "sap_siphon_streams",
    "vine_fruit_bundle",
    "juice_burst_core",
    "juice_spray_left",
    "juice_spray_up",
    "juice_spray_down",
    "juice_absorb_wisps",
    "slam_shockwave",
    "slam_debris",
    "emerge_slit_back_b",
    "emerge_back_clip",
    "emerge_vine_1",
    "emerge_sap_1",
    "emerge_vine_3",
    "emerge_sap_3",
    "emerge_slit_back_f",
    "emerge_slit_front_b",
    "emerge_front_clip",
    "emerge_vine_2",
    "emerge_sap_2",
    "emerge_vine_4",
    "emerge_sap_4",
    "emerge_slit_front_f",
    "emerge_debris",
]

ADDITIVE_SLOTS = {
    "trunk_absorb_glow",
    "trunk_veins_glow",
    "bloom_mist",
    "fruit_1_glow",
    "fruit_2_glow",
    "fruit_3_glow",
    "fruit_4_glow",
    "vine_sap_glow",
    "sap_siphon_streams",
    "juice_absorb_wisps",
    "emerge_sap_1",
    "emerge_sap_2",
    "emerge_sap_3",
    "emerge_sap_4",
}

NULL_ATTACHMENT_AT_SETUP = {
    "entry_clip",
    "emerge_back_clip",
    "emerge_front_clip",
}

# True hand-painted multi-stage attachments: liquid explosion flipbook, progressive fruit shriveling & directional sap siphon flow!
SLOT_ATTACHMENTS = {
    "juice_burst_core": ["jb_f0", "jb_f1", "jb_f2", "jb_f3", "jb_f4", "jb_f5"],
    "fruit_1": ["fruit_1", "fruit_1_wilt", "fruit_1_dry"],
    "fruit_2": ["fruit_2", "fruit_2_wilt", "fruit_2_dry"],
    "fruit_3": ["fruit_3", "fruit_3_wilt", "fruit_3_dry"],
    "fruit_4": ["fruit_4", "fruit_4_wilt", "fruit_4_dry"],
    "sap_siphon_streams": ["ss_f0", "ss_f1", "ss_f2", "ss_f3", "ss_f4", "ss_f5"],
}

HIDDEN_AT_REST = {
    "trunk_absorb_glow",
    "trunk_veins_glow",
    "bloom_mist",
    "sap_siphon_streams",
    "fruit_1",
    "fruit_1_glow",
    "fruit_2",
    "fruit_2_glow",
    "fruit_3",
    "fruit_3_glow",
    "fruit_4",
    "fruit_4_glow",
    "juice_splatter_trunk",
    "vine_sap_glow",
    "vine_fruit_bundle",
    "juice_burst_core",
    "juice_spray_left",
    "juice_spray_up",
    "juice_spray_down",
    "juice_absorb_wisps",
    "slam_shockwave",
    "slam_debris",
    "burrow_trail",
    "entry_crater_back",
    "entry_crater_front",
    "entry_debris",
    "emerge_slit_back_b",
    "emerge_vine_1",
    "emerge_sap_1",
    "emerge_vine_3",
    "emerge_sap_3",
    "emerge_slit_back_f",
    "emerge_slit_front_b",
    "emerge_vine_2",
    "emerge_sap_2",
    "emerge_vine_4",
    "emerge_sap_4",
    "emerge_slit_front_f",
    "emerge_debris",
}

# 12-bone 100% unbroken V18 slender tapered liana anchored under overhanging canopy bough `V0=(995, 142)`,
# placed along `+54°` down-left diagonal setup axis (`seg=65px`, exposed `765px`) for high-inflection S-waves with |r_i| <= 30°!
VINE_V0 = (995.0, 142.0)
VINE_SETUP_DEG = 54.0
VINE_SEG = 65.0
VINE_BONES = [
    "vine_0",
    "vine_1",
    "vine_1b",
    "vine_2",
    "vine_2b",
    "vine_3",
    "vine_3b",
    "vine_4",
    "vine_4b",
    "vine_5",
    "vine_6",
    "vine_7",
]
_V_RAD = math.radians(VINE_SETUP_DEG)
VINE_UX, VINE_UY = -math.cos(_V_RAD), math.sin(_V_RAD)
VINE_PTS = [(VINE_V0[0] + VINE_SEG * i * VINE_UX, VINE_V0[1] + VINE_SEG * i * VINE_UY) for i in range(len(VINE_BONES))]
_BUNDLE_PT = (VINE_PTS[9][0] + 42.0 * VINE_UX + 46.0 * (-VINE_UY), VINE_PTS[9][1] + 42.0 * VINE_UY + 46.0 * VINE_UX)
# Fixed arena floor impact anchor right at 1P's feet (`(295, 540)` in 1344x756 -> screen `(535, 716)`!)
_GROUND_SLAM_PT = (295.0, 540.0)
_ENTRY_PT = (518.0, 544.0)
_EMERGE_PT = (242.0, 536.0)
_TIP_PT = (VINE_V0[0] + (11.0 * VINE_SEG + 44.0) * VINE_UX, VINE_V0[1] + (11.0 * VINE_SEG + 44.0) * VINE_UY)

CLIPS = {
    "entry_clip": {
        "bone": "root",
        "end": "vine_sap_glow",
        # Keep everything above the soil plunge line (`y <= 548` in canvas -> Spine `y >= +28`) cleanly visible
        "poly": [(-200.0, 548.0), (1900.0, 548.0), (1900.0, -350.0), (-200.0, -350.0)],
    },
    "emerge_back_clip": {
        "bone": "emerge_root",
        "end": "emerge_sap_3",
        # Keep back-row independent vines emerging strictly above their slit lips (`y <= 534` in canvas)
        "poly": [(_EMERGE_PT[0] - 260.0, 534.0), (_EMERGE_PT[0] + 260.0, 534.0), (_EMERGE_PT[0] + 260.0, 80.0), (_EMERGE_PT[0] - 260.0, 80.0)],
    },
    "emerge_front_clip": {
        "bone": "emerge_root",
        "end": "emerge_sap_4",
        # Keep front-row independent vines emerging strictly above their slit lips (`y <= 548` in canvas)
        "poly": [(_EMERGE_PT[0] - 260.0, 548.0), (_EMERGE_PT[0] + 260.0, 548.0), (_EMERGE_PT[0] + 260.0, 80.0), (_EMERGE_PT[0] - 260.0, 80.0)],
    },
}

BONES = [
    ("root", None, ORIGIN),
    # 3-segment colossal right-wall braided trunk & sweeping floor root
    ("trunk_base", "root", (1042.0, 576.0)),
    ("trunk_mid", "trunk_base", (1160.0, 445.0)),
    ("trunk_upper", "trunk_mid", (1140.0, 268.0)),
    # 4 articulated overhanging top canopy ceiling bones
    ("bough_left_base", "trunk_upper", (870.0, 118.0)),
    ("bough_left_tip", "bough_left_base", (630.0, 95.0)),
    ("bough_center", "trunk_upper", (1160.0, 68.0)),
    ("bough_right", "trunk_upper", (1410.0, 90.0)),
    # 5 DISTINCT Companion Hanging Overgrowth Vines (25 articulated pendulum bones across canopy & trunk flank!)
    ("hv1_0", "bough_left_tip", (556.0, 114.0)),
    ("hv1_1", "hv1_0", (556.0, 148.0)),
    ("hv1_2", "hv1_1", (556.0, 182.0)),
    ("hv1_3", "hv1_2", (556.0, 216.0)),
    ("hv1_4", "hv1_3", (556.0, 248.0)),
    ("hv2_0", "bough_left_base", (762.0, 148.0)),
    ("hv2_1", "hv2_0", (762.0, 202.0)),
    ("hv2_2", "hv2_1", (762.0, 256.0)),
    ("hv2_3", "hv2_2", (762.0, 310.0)),
    ("hv2_4", "hv2_3", (762.0, 364.0)),
    ("hv3_0", "trunk_upper", (952.0, 138.0)),
    ("hv3_1", "hv3_0", (952.0, 206.0)),
    ("hv3_2", "hv3_1", (952.0, 274.0)),
    ("hv3_3", "hv3_2", (952.0, 342.0)),
    ("hv3_4", "hv3_3", (952.0, 410.0)),
    ("hv4_0", "trunk_upper", (1120.0, 132.0)),
    ("hv4_1", "hv4_0", (1120.0, 181.0)),
    ("hv4_2", "hv4_1", (1120.0, 230.0)),
    ("hv4_3", "hv4_2", (1120.0, 279.0)),
    ("hv4_4", "hv4_3", (1120.0, 328.0)),
    ("hv5_0", "trunk_upper", (1270.0, 148.0)),
    ("hv5_1", "hv5_0", (1270.0, 191.0)),
    ("hv5_2", "hv5_1", (1270.0, 234.0)),
    ("hv5_3", "hv5_2", (1270.0, 277.0)),
    ("hv5_4", "hv5_3", (1270.0, 320.0)),
    # 4 hanging pendulum Jaxfruit bones aligned directly beneath V11's 4 painted russet calyxes!
    ("fruit_1_b", "bough_left_tip", (606.0, 128.0)),
    ("fruit_2_b", "bough_left_tip", (705.0, 158.0)),
    ("fruit_3_b", "bough_left_base", (818.0, 166.0)),
    ("fruit_4_b", "bough_left_base", (923.0, 160.0)),
    # 12-bone unbroken slender tapered vine (`V0=(995, 142)`, `parent = trunk_upper`)
    ("vine_0", "trunk_upper", VINE_PTS[0]),
    ("vine_1", "vine_0", VINE_PTS[1]),
    ("vine_1b", "vine_1", VINE_PTS[2]),
    ("vine_2", "vine_1b", VINE_PTS[3]),
    ("vine_2b", "vine_2", VINE_PTS[4]),
    ("vine_3", "vine_2b", VINE_PTS[5]),
    ("vine_3b", "vine_3", VINE_PTS[6]),
    ("vine_4", "vine_3b", VINE_PTS[7]),
    ("vine_4b", "vine_4", VINE_PTS[8]),
    ("vine_5", "vine_4b", VINE_PTS[9]),
    ("vine_6", "vine_5", VINE_PTS[10]),
    ("vine_7", "vine_6", VINE_PTS[11]),
    # Live VFX & gameplay tracker bones
    ("vine_bundle_b", "vine_5", _BUNDLE_PT),
    ("slam_shock_b", "root", _GROUND_SLAM_PT),
    ("slam_debris_b", "root", _GROUND_SLAM_PT),
    ("juice_burst_b", "trunk_mid", (1160.0, 485.0)),
    ("juice_splatter_b", "trunk_mid", (1160.0, 485.0)),
    ("juice_spray_l_b", "trunk_mid", (1130.0, 473.0)),
    ("juice_spray_u_b", "trunk_mid", (1156.0, 443.0)),
    ("juice_spray_d_b", "trunk_mid", (1172.0, 513.0)),
    ("juice_absorb_b", "trunk_mid", (1160.0, 485.0)),
    ("trunk_core", "trunk_mid", (1160.0, 485.0)),
    ("vine_tip", "vine_7", _TIP_PT),
    # T4 Subterranean burrow & 4-vine independent staggered upward ambush bones
    ("burrow_0", "root", (455.0, 541.0)),
    ("burrow_1", "root", (395.0, 541.0)),
    ("burrow_2", "root", (335.0, 540.0)),
    ("burrow_3", "root", (280.0, 539.0)),
    ("entry_crater_b", "root", _ENTRY_PT),
    ("entry_debris_b", "root", _ENTRY_PT),
    ("emerge_root", "root", _EMERGE_PT),
    ("emerge_slit_back_pos", "emerge_root", (226.0, 530.0)),
    ("emerge_slit_front_pos", "emerge_root", (258.5, 544.0)),
    ("emerge_debris_b", "emerge_root", _EMERGE_PT),
    ("ev1_0", "emerge_root", (184.0, 528.0)),
    ("ev1_1", "ev1_0", (176.0, 434.0)),
    ("ev1_2", "ev1_1", (175.0, 355.0)),
    ("ev2_0", "emerge_root", (220.0, 546.0)),
    ("ev2_1", "ev2_0", (224.0, 458.0)),
    ("ev2_2", "ev2_1", (232.0, 388.0)),
    ("ev3_0", "emerge_root", (260.0, 532.0)),
    ("ev3_1", "ev3_0", (253.0, 420.0)),
    ("ev3_2", "ev3_1", (248.0, 315.0)),
    ("ev4_0", "emerge_root", (300.0, 542.0)),
    ("ev4_1", "ev4_0", (300.0, 470.0)),
    ("ev4_2", "ev4_1", (298.0, 410.0)),
]

SKIN = {
    "root_shadow": [("root", 1.0)],
    "hang_vine_1": [("hv1_0", 1.0)],
    "hang_vine_2": [("hv2_0", 1.0)],
    "hang_vine_3": [("hv3_0", 1.0)],
    "hang_vine_4": [("hv4_0", 1.0)],
    "hang_vine_5": [("hv5_0", 1.0)],
    "canopy_crown": [("bough_center", 1.0)],
    "trunk_body": [("trunk_mid", 1.0)],
    "trunk_vine_collar": [("trunk_mid", 1.0)],
    "trunk_absorb_glow": [("trunk_mid", 1.0)],
    "trunk_veins_glow": [("trunk_mid", 1.0)],
    "bloom_mist": [("trunk_upper", 1.0)],
    "fruit_1": [("fruit_1_b", 1.0)],
    "fruit_1_glow": [("fruit_1_b", 1.0)],
    "fruit_2": [("fruit_2_b", 1.0)],
    "fruit_2_glow": [("fruit_2_b", 1.0)],
    "fruit_3": [("fruit_3_b", 1.0)],
    "fruit_3_glow": [("fruit_3_b", 1.0)],
    "fruit_4": [("fruit_4_b", 1.0)],
    "fruit_4_glow": [("fruit_4_b", 1.0)],
    "sap_siphon_streams": [("trunk_upper", 1.0)],
    "juice_splatter_trunk": [("juice_splatter_b", 1.0)],
    "giant_vine": [("vine_0", 1.0)],
    "vine_sap_glow": [("vine_0", 1.0)],
    "vine_fruit_bundle": [("vine_bundle_b", 1.0)],
    "juice_burst_core": [("juice_burst_b", 1.0)],
    "juice_spray_left": [("juice_spray_l_b", 1.0)],
    "juice_spray_up": [("juice_spray_u_b", 1.0)],
    "juice_spray_down": [("juice_spray_d_b", 1.0)],
    "juice_absorb_wisps": [("juice_absorb_b", 1.0)],
    "slam_shockwave": [("slam_shock_b", 1.0)],
    "slam_debris": [("slam_debris_b", 1.0)],
    "burrow_trail": [("burrow_0", 1.0)],
    "entry_crater_back": [("entry_crater_b", 1.0)],
    "entry_clip": [("root", 1.0)],
    "entry_crater_front": [("entry_crater_b", 1.0)],
    "entry_debris": [("entry_debris_b", 1.0)],
    "emerge_slit_back_b": [("emerge_slit_back_pos", 1.0)],
    "emerge_back_clip": [("emerge_root", 1.0)],
    "emerge_vine_1": [("ev1_0", 1.0)],
    "emerge_sap_1": [("ev1_0", 1.0)],
    "emerge_vine_3": [("ev3_0", 1.0)],
    "emerge_sap_3": [("ev3_0", 1.0)],
    "emerge_slit_back_f": [("emerge_slit_back_pos", 1.0)],
    "emerge_slit_front_b": [("emerge_slit_front_pos", 1.0)],
    "emerge_front_clip": [("emerge_root", 1.0)],
    "emerge_vine_2": [("ev2_0", 1.0)],
    "emerge_sap_2": [("ev2_0", 1.0)],
    "emerge_vine_4": [("ev4_0", 1.0)],
    "emerge_sap_4": [("ev4_0", 1.0)],
    "emerge_slit_front_f": [("emerge_slit_front_pos", 1.0)],
    "emerge_debris": [("emerge_debris_b", 1.0)],
}

SPACING = {
    "root_shadow": 64,
    "hang_vine_1": 6,
    "hang_vine_2": 6,
    "hang_vine_3": 6,
    "hang_vine_4": 7,
    "hang_vine_5": 7,
    "giant_vine": 5,
    "vine_sap_glow": 7,
    "burrow_trail": 16,
    "entry_crater_back": 28,
    "entry_crater_front": 28,
    "entry_debris": 28,
    "emerge_slit_back_b": 24,
    "emerge_slit_back_f": 24,
    "emerge_slit_front_b": 24,
    "emerge_slit_front_f": 24,
    "emerge_debris": 28,
    "emerge_vine_1": 12,
    "emerge_sap_1": 14,
    "emerge_vine_2": 12,
    "emerge_sap_2": 14,
    "emerge_vine_3": 12,
    "emerge_sap_3": 14,
    "emerge_vine_4": 12,
    "emerge_sap_4": 14,
    "trunk_body": 36,
    "trunk_vine_collar": 24,
    "trunk_veins_glow": 36,
    "juice_splatter_trunk": 34,
    "canopy_crown": 38,
    "fruit_1": 28,
    "fruit_2": 28,
    "fruit_3": 28,
    "fruit_4": 28,
    "fruit_1_glow": 32,
    "fruit_2_glow": 32,
    "fruit_3_glow": 32,
    "fruit_4_glow": 32,
    "sap_siphon_streams": 28,
    "vine_fruit_bundle": 34,
    "juice_burst_core": 46,
    "juice_spray_left": 46,
    "juice_spray_up": 46,
    "juice_spray_down": 46,
    "juice_absorb_wisps": 46,
    "slam_shockwave": 34,
    "slam_debris": 34,
    "bloom_mist": 64,
    "trunk_absorb_glow": 48,
}

CHAINS = {
    # Cantilevered Overgrowth canopy boughs: living weighted flex without loose wobbling
    "canopy_l_spring": {
        "bones": ["bough_left_base", "bough_left_tip"],
        "mode": "elastic",
        "freq": 1.35,
        "zeta": 0.56,
        "gain": 0.0014,
        "rgain": 0.0012,
        "clamp": 3.4,
    },
    "canopy_c_spring": {
        "bones": ["bough_center"],
        "mode": "elastic",
        "freq": 1.48,
        "zeta": 0.60,
        "gain": 0.0010,
        "rgain": 0.0010,
        "clamp": 2.4,
    },
    "canopy_r_spring": {
        "bones": ["bough_right"],
        "mode": "elastic",
        "freq": 1.42,
        "zeta": 0.60,
        "gain": 0.0011,
        "rgain": 0.0010,
        "clamp": 2.6,
    },
    # Ripe weighted plum fruits hanging naturally beneath the calyxes
    "fruit_1_pend": {
        "bones": ["fruit_1_b"],
        "mode": "pendulum",
        "freq": 1.50,
        "zeta": 0.44,
        "gravity_mix": 0.82,
        "gain": 0.0052,
        "rgain": 0.0032,
        "clamp": 9.0,
    },
    "fruit_2_pend": {
        "bones": ["fruit_2_b"],
        "mode": "pendulum",
        "freq": 1.44,
        "zeta": 0.42,
        "gravity_mix": 0.82,
        "gain": 0.0052,
        "rgain": 0.0032,
        "clamp": 9.0,
    },
    "fruit_3_pend": {
        "bones": ["fruit_3_b"],
        "mode": "pendulum",
        "freq": 1.56,
        "zeta": 0.45,
        "gravity_mix": 0.82,
        "gain": 0.0048,
        "rgain": 0.0030,
        "clamp": 8.5,
    },
    "fruit_4_pend": {
        "bones": ["fruit_4_b"],
        "mode": "pendulum",
        "freq": 1.62,
        "zeta": 0.45,
        "gravity_mix": 0.82,
        "gain": 0.0048,
        "rgain": 0.0030,
        "clamp": 8.5,
    },
    # 240Hz tapered Newtonian whip-inertia chain on distal 12-bone vine segments (`vine_2..vine_7`), giving natural tip lag & silky recoil!
    "vine_whip_inertia": {
        "bones": ["vine_2", "vine_2b", "vine_3", "vine_3b", "vine_4", "vine_4b", "vine_5", "vine_6", "vine_7"],
        "mode": "elastic",
        "freq": 2.15,
        "zeta": 0.32,
        "taper": 0.0,
        "gain": 0.0028,
        "rgain": 0.0024,
        "clamp": 13.5,
    },
    # Supple Overgrowth 5-joint hanging liana pendulum chains (silky tip lag & soft sway!)
    "hv1_pend": {
        "bones": ["hv1_0", "hv1_1", "hv1_2", "hv1_3", "hv1_4"],
        "mode": "pendulum",
        "freq": 1.24,
        "zeta": 0.32,
        "gravity_mix": 0.74,
        "gain": 0.0068,
        "rgain": 0.0046,
        "clamp": 14.0,
    },
    "hv2_pend": {
        "bones": ["hv2_0", "hv2_1", "hv2_2", "hv2_3", "hv2_4"],
        "mode": "pendulum",
        "freq": 1.08,
        "zeta": 0.33,
        "gravity_mix": 0.76,
        "gain": 0.0064,
        "rgain": 0.0042,
        "clamp": 13.5,
    },
    "hv3_pend": {
        "bones": ["hv3_0", "hv3_1", "hv3_2", "hv3_3", "hv3_4"],
        "mode": "pendulum",
        "freq": 1.02,
        "zeta": 0.34,
        "gravity_mix": 0.76,
        "gain": 0.0062,
        "rgain": 0.0040,
        "clamp": 13.0,
    },
    "hv4_pend": {
        "bones": ["hv4_0", "hv4_1", "hv4_2", "hv4_3", "hv4_4"],
        "mode": "pendulum",
        "freq": 1.16,
        "zeta": 0.34,
        "gravity_mix": 0.72,
        "gain": 0.0058,
        "rgain": 0.0038,
        "clamp": 12.5,
    },
    "hv5_pend": {
        "bones": ["hv5_0", "hv5_1", "hv5_2", "hv5_3", "hv5_4"],
        "mode": "pendulum",
        "freq": 1.20,
        "zeta": 0.33,
        "gravity_mix": 0.74,
        "gain": 0.0060,
        "rgain": 0.0040,
        "clamp": 13.0,
    },
}


def _normalize_weights(pairs: list[tuple[str, float]]) -> list[tuple[str, float]]:
    kept = [(b, w) for b, w in pairs if w > 1e-3]
    if not kept:
        return [pairs[0]]
    s = sum(w for _, w in kept)
    return [(b, w / s) for b, w in kept]


_COMPANION_CHAINS = {
    "hang_vine_1": ("bough_left_tip", [("hv1_0", 114.0), ("hv1_1", 148.0), ("hv1_2", 182.0), ("hv1_3", 216.0), ("hv1_4", 248.0)], 24.0),
    "hang_vine_2": ("bough_left_base", [("hv2_0", 148.0), ("hv2_1", 202.0), ("hv2_2", 256.0), ("hv2_3", 310.0), ("hv2_4", 364.0)], 36.0),
    "hang_vine_3": ("trunk_upper", [("hv3_0", 138.0), ("hv3_1", 206.0), ("hv3_2", 274.0), ("hv3_3", 342.0), ("hv3_4", 410.0)], 46.0),
    "hang_vine_4": ("trunk_upper", [("hv4_0", 132.0), ("hv4_1", 181.0), ("hv4_2", 230.0), ("hv4_3", 279.0), ("hv4_4", 328.0)], 34.0),
    "hang_vine_5": ("trunk_upper", [("hv5_0", 148.0), ("hv5_1", 191.0), ("hv5_2", 234.0), ("hv5_3", 277.0), ("hv5_4", 320.0)], 30.0),
}


def _canopy_anchor_weights(x: float, y: float) -> list[tuple[str, float]]:
    anchors = [
        ("bough_left_tip", 615.0, 95.0, 235.0),
        ("bough_left_base", 870.0, 118.0, 240.0),
        ("bough_center", 1160.0, 65.0, 280.0),
        ("bough_right", 1420.0, 85.0, 290.0),
        ("trunk_upper", 1140.0, 268.0, 210.0),
    ]
    raw = []
    for bn, ax, ay, sig in anchors:
        d2 = ((x - ax) ** 2 + (y - ay) ** 2) / (sig * sig)
        raw.append((bn, float(np.exp(-0.5 * d2))))
    raw.sort(key=lambda kv: -kv[1])
    return _normalize_weights(raw[:4])


def weights(name: str, pts: np.ndarray) -> list[list[tuple[str, float]]]:
    if name in _COMPANION_CHAINS:
        parent_b, segs, sig = _COMPANION_CHAINS[name]
        y0 = segs[0][1]
        out = []
        for _x, y in pts:
            yf = float(y)
            dr = (yf - (y0 - 20.0)) / (sig * 0.85)
            raw = [(parent_b, float(np.exp(-0.5 * dr * dr)) * 1.15)]
            for bn, by in segs:
                d = (yf - (by + sig * 0.40)) / sig
                raw.append((bn, float(np.exp(-0.5 * d * d))))
            raw.sort(key=lambda kv: -kv[1])
            out.append(_normalize_weights(raw[:4]))
        return out

    if name in ("giant_vine", "vine_sap_glow"):
        # Smooth continuous 12-bone + collar Gaussian skinning (`sig = 56.0`, top 4 weights, zero hard cutoff steps)
        out = []
        sig = 56.0
        for x, y in pts:
            s = (float(x) - VINE_V0[0]) * VINE_UX + (float(y) - VINE_V0[1]) * VINE_UY
            d_root = (s + 72.0) / 44.0
            raw = [("trunk_upper", float(np.exp(-0.5 * d_root * d_root)))]
            for i, bn in enumerate(VINE_BONES):
                cs = i * VINE_SEG + 24.0
                d = (s - cs) / sig
                raw.append((bn, float(np.exp(-0.5 * d * d))))
            raw.sort(key=lambda kv: -kv[1])
            out.append(_normalize_weights(raw[:4]))
        return out

    if name in ("trunk_body", "trunk_vine_collar", "trunk_veins_glow"):
        # Continuous wide-span trunk + upper canopy-seam blend (zero seam divergence between upper bark and canopy!)
        y_lo = 545.0
        y_mid = 395.0
        y_hi = 225.0
        out = []
        for x, y in pts:
            yf = float(y)
            if yf >= y_lo:
                out.append([("trunk_base", 1.0)])
            elif yf >= y_mid:
                t = (y_lo - yf) / (y_lo - y_mid)
                out.append(_normalize_weights([("trunk_base", 1.0 - t), ("trunk_mid", t)]))
            elif yf >= y_hi:
                t = (y_mid - yf) / (y_mid - y_hi)
                out.append(_normalize_weights([("trunk_mid", 1.0 - t), ("trunk_upper", t)]))
            else:
                # Smoothly blend upper bark collar above y=225 into canopy anchors (eliminating upper seam shear)
                u_can = min(max((245.0 - yf) / 110.0, 0.0), 1.0)
                sm = u_can * u_can * (3.0 - 2.0 * u_can)
                can_w = dict(_canopy_anchor_weights(float(x), yf))
                can_w["trunk_upper"] = can_w.get("trunk_upper", 0.0) * sm + (1.0 - sm)
                for k in list(can_w.keys()):
                    if k != "trunk_upper":
                        can_w[k] *= sm
                out.append(_normalize_weights(sorted(can_w.items(), key=lambda kv: -kv[1])))
        return out

    if name == "sap_siphon_streams":
        # Continuous smooth Gaussian field spanning left bough tips -> gnarled bough shoulder -> down into trunk fissures
        anchors = [
            ("bough_left_tip", 620.0, 118.0, 215.0),
            ("bough_left_base", 860.0, 130.0, 215.0),
            ("trunk_upper", 1110.0, 235.0, 215.0),
            ("trunk_mid", 1160.0, 445.0, 225.0),
        ]
        out = []
        for x, y in pts:
            raw = []
            for bn, ax, ay, sig in anchors:
                d2 = ((float(x) - ax) ** 2 + (float(y) - ay) ** 2) / (sig * sig)
                raw.append((bn, float(np.exp(-0.5 * d2))))
            raw.sort(key=lambda kv: -kv[1])
            out.append(_normalize_weights(raw[:4]))
        return out

    if name == "canopy_crown":
        return [_canopy_anchor_weights(float(x), float(y)) for x, y in pts]

    if name == "burrow_trail":
        anchors = [("burrow_0", 455.0), ("burrow_1", 395.0), ("burrow_2", 335.0), ("burrow_3", 280.0)]
        out = []
        sig = 42.0
        for x, _y in pts:
            raw = [(bn, float(np.exp(-0.5 * ((float(x) - ax) / sig) ** 2))) for bn, ax in anchors]
            raw.sort(key=lambda kv: -kv[1])
            out.append(_normalize_weights(raw[:4]))
        return out

    _EMERGE_VINES = {
        "emerge_vine_1": [("ev1_0", 528.0), ("ev1_1", 434.0), ("ev1_2", 355.0)],
        "emerge_sap_1": [("ev1_0", 528.0), ("ev1_1", 434.0), ("ev1_2", 355.0)],
        "emerge_vine_2": [("ev2_0", 546.0), ("ev2_1", 458.0), ("ev2_2", 388.0)],
        "emerge_sap_2": [("ev2_0", 546.0), ("ev2_1", 458.0), ("ev2_2", 388.0)],
        "emerge_vine_3": [("ev3_0", 532.0), ("ev3_1", 420.0), ("ev3_2", 315.0)],
        "emerge_sap_3": [("ev3_0", 532.0), ("ev3_1", 420.0), ("ev3_2", 315.0)],
        "emerge_vine_4": [("ev4_0", 542.0), ("ev4_1", 470.0), ("ev4_2", 410.0)],
        "emerge_sap_4": [("ev4_0", 542.0), ("ev4_1", 470.0), ("ev4_2", 410.0)],
    }
    if name in _EMERGE_VINES:
        segs = _EMERGE_VINES[name]
        out = []
        sig = 64.0
        for _x, y in pts:
            raw = [(bn, float(np.exp(-0.5 * ((float(y) - by) / sig) ** 2))) for bn, by in segs]
            raw.sort(key=lambda kv: -kv[1])
            out.append(_normalize_weights(raw))
        return out

    wl = SKIN[name]
    return [wl] * len(pts)
