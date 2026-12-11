"""V3 Anti-Cheapness Spine 4.2 mechanical skeleton for ThingsFoghornSignalman (雾笛信号灯守).
- Heavy grounded railway carriage (`chassis`) with zero cheap cardboard tilt or rubber scaling.
- 6 articulated sub-mechanisms:
  1. 4 true-circular 360-deg clockwise-spinning spoked wheels behind stationary foreground leaf-spring axle boxes.
  2. Live animated analog pressure gauge needle (`gauge_needle_b`).
  3. Free-swinging 240Hz gravity-pendulum hanging amber cage lantern (`deck_lantern_b`) + lantern halo.
  4. Split articulated brass foghorn (`horn_mount` rigid base + `horn_barrel_b` swiveling/recoiling trunnion barrel).
  5. Telescopic signal post (`signal_post_b`) + heavy cast-iron traffic-light head (`traffic_light`) + live `lantern_lens`.
  6. Staggered independently-travelling painterly acoustic wave bones (`wave_1_b`, `wave_2_b`, `mist_b`) & 2-frame plasma arcs!"""
from __future__ import annotations

import numpy as np

NAME = "foghorn_signalman"
ORIGIN = (512.0, 940.0)

ORDER = [
    "far_wheel_l",
    "far_wheel_r",
    "wheel_l",
    "wheel_r",
    "carriage_body",
    "axle_box_l",
    "axle_box_r",
    "gauge_needle",
    "deck_lantern",
    "lantern_warm_glow",
    "smoke_burnout",
    "arc_a",
    "arc_b",
    "horn_barrel",
    "horn_mount",
    "signal_post",
    "traffic_light_head",
    "dim_red_lens",
    "dim_green_lens",
    "lens_green_glow",
    "lens_red_glow",
    "beam_green",
    "beam_red",
    "flare_red",
    "flare_green",
    "horn_mist_green",
    "horn_mist_red",
    "horn_wave_g1",
    "horn_wave_g2",
    "horn_wave_r1",
    "horn_wave_r2",
    "rail_sparks_l",
    "rail_sparks_r",
]

ADDITIVE_SLOTS = {
    "lantern_warm_glow",
    "arc_a",
    "arc_b",
    "lens_green_glow",
    "lens_red_glow",
    "beam_green",
    "beam_red",
    "flare_red",
    "flare_green",
    "horn_mist_green",
    "horn_mist_red",
    "horn_wave_g1",
    "horn_wave_g2",
    "horn_wave_r1",
    "horn_wave_r2",
    "rail_sparks_l",
    "rail_sparks_r",
}

HIDDEN_AT_REST = {
    "dim_green_lens",
    "smoke_burnout",
    "arc_a",
    "arc_b",
    "lens_red_glow",
    "beam_red",
    "flare_red",
    "flare_green",
    "horn_mist_green",
    "horn_mist_red",
    "horn_wave_g1",
    "horn_wave_g2",
    "horn_wave_r1",
    "horn_wave_r2",
    "rail_sparks_l",
    "rail_sparks_r",
}

FORCE_RGBA_SLOTS = {
    "dim_red_lens",
    "dim_green_lens",
    "lantern_warm_glow",
    "smoke_burnout",
    "arc_a",
    "arc_b",
    "lens_green_glow",
    "lens_red_glow",
    "beam_green",
    "beam_red",
    "flare_red",
    "flare_green",
    "horn_mist_green",
    "horn_mist_red",
    "horn_wave_g1",
    "horn_wave_g2",
    "horn_wave_r1",
    "horn_wave_r2",
    "rail_sparks_l",
    "rail_sparks_r",
    "traffic_light_head",
    "carriage_body",
}

GLOW_OF: dict[str, str] = {}
GLOW_ALPHA = 1.0

# Exact joint pivots measured on v3_subparts_zoom.png & signalman_parallel_car_grid.png (1024x1024, Y-down)
BONES = [
    ("root", None, (512.0, 940.0)),
    ("undercarriage", "root", (512.0, 860.0)),
    # 4 true-circular spoked wheels spinning clockwise (-deg) behind stationary axle boxes
    ("far_wheel_l_b", "undercarriage", (298.0, 850.0)),
    ("far_wheel_r_b", "undercarriage", (720.0, 850.0)),
    ("wheel_l_b", "undercarriage", (266.0, 860.0)),
    ("wheel_r_b", "undercarriage", (752.0, 860.0)),
    # Heavy sprung flatbed signal carriage body
    ("chassis", "undercarriage", (512.0, 770.0)),
    # Live analog pressure gauge needle pivoted at exact dial center (691, 571)
    ("gauge_needle_b", "chassis", (691.0, 571.0)),
    # Free-swinging 240Hz gravity-pendulum hanging bulkhead cage lantern pivoted at iron hook (753, 540)
    ("deck_lantern_b", "chassis", (753.0, 540.0)),
    # Electrical burnout smoke emitter above broken relay cabinet
    ("smoke_b", "chassis", (710.0, 480.0)),
    # Twin ceramic insulator plasma arc emitter
    ("arc_b", "chassis", (711.0, 466.0)),
    # Swiveling / pneumatically recoiling brass foghorn barrel pivoted on bolted iron trunnion pin (274, 504)!
    ("horn_barrel_b", "chassis", (274.0, 504.0)),
    # Live tracker `horn_muzzle` (asserted by C# probe!) + staggered independent acoustic wave bones!
    ("horn_muzzle", "horn_barrel_b", (132.0, 486.0)),
    ("horn_wave1_b", "horn_muzzle", (132.0, 486.0)),
    ("horn_wave2_b", "horn_muzzle", (132.0, 486.0)),
    # Telescopic riveted signal column + heavy cast-iron vertical Red-over-Green Traffic Light + live `lantern_lens`!
    ("signal_post_b", "chassis", (500.0, 540.0)),
    ("traffic_light", "signal_post_b", (500.0, 452.0)),
    ("lantern_lens", "traffic_light", (468.0, 287.0)),
    # Leftward rail friction spark needles shooting off clockwise wheels
    ("sparks_l", "undercarriage", (256.0, 936.0)),
    ("sparks_r", "undercarriage", (742.0, 936.0)),
]

# 240Hz physics chains:
# 1. Free-hanging amber bulkhead lantern swings authentically under inertia & gravity on every jolt/recoil!
# 2. Heavy cast-iron signal mast has ultra-stiff damped metallic resonance (no rubbery wobble!).
CHAINS = {
    "hanging_lantern": {
        "bones": ["deck_lantern_b"],
        "freq": 2.15,
        "zeta": 0.24,
        "gain": 0.0085,
        "rgain": 0.014,
        "taper": 0.0,
        "clamp": 22.0,
        "gravity_mix": 0.92,
        "mode": "pendulum",
    },
    "heavy_signal_mast": {
        "bones": ["signal_post_b", "traffic_light"],
        "freq": 4.2,
        "zeta": 0.54,
        "gain": 0.0008,
        "rgain": 0.0022,
        "taper": 0.50,
        "clamp": 3.5,
        "gravity_mix": 0.0,
        "mode": "spring",
    },
}

SPACING = {
    "carriage_body": 36,
    "axle_box_l": 24,
    "axle_box_r": 24,
    "gauge_needle": 14,
    "deck_lantern": 18,
    "horn_barrel": 22,
    "horn_mount": 18,
    "traffic_light_head": 28,
    "wheel_l": 24,
    "wheel_r": 24,
    "far_wheel_l": 26,
    "far_wheel_r": 26,
    "signal_post": 22,
    "beam_green": 48,
    "beam_red": 48,
    "lens_green_glow": 32,
    "lens_red_glow": 32,
    "lantern_warm_glow": 28,
    "smoke_burnout": 32,
    "arc_a": 22,
    "arc_b": 22,
    "dim_red_lens": 28,
    "dim_green_lens": 28,
    "horn_mist_green": 34,
    "horn_mist_red": 34,
    "horn_wave_g1": 32,
    "horn_wave_g2": 32,
    "horn_wave_r1": 32,
    "horn_wave_r2": 32,
    "flare_red": 36,
    "flare_green": 36,
    "rail_sparks_l": 28,
    "rail_sparks_r": 28,
}

SKIN = {
    "far_wheel_l": [("far_wheel_l_b",)],
    "far_wheel_r": [("far_wheel_r_b",)],
    "wheel_l": [("wheel_l_b",)],
    "wheel_r": [("wheel_r_b",)],
    "carriage_body": [("chassis",)],
    "axle_box_l": [("undercarriage",)],
    "axle_box_r": [("undercarriage",)],
    "gauge_needle": [("gauge_needle_b",)],
    "deck_lantern": [("deck_lantern_b",)],
    "lantern_warm_glow": [("deck_lantern_b",)],
    "smoke_burnout": [("smoke_b",)],
    "arc_a": [("arc_b",)],
    "arc_b": [("arc_b",)],
    "horn_barrel": [("horn_barrel_b",)],
    "horn_mount": [("chassis",)],
    "signal_post": [("signal_post_b",)],
    "traffic_light_head": [("traffic_light",)],
    "dim_red_lens": [("traffic_light",)],
    "dim_green_lens": [("traffic_light",)],
    "lens_green_glow": [("traffic_light",)],
    "lens_red_glow": [("traffic_light",)],
    "beam_green": [("traffic_light",)],
    "beam_red": [("traffic_light",)],
    "flare_red": [("traffic_light",)],
    "flare_green": [("traffic_light",)],
    "horn_mist_green": [("horn_muzzle",)],
    "horn_mist_red": [("horn_muzzle",)],
    "horn_wave_g1": [("horn_wave1_b",)],
    "horn_wave_g2": [("horn_wave2_b",)],
    "horn_wave_r1": [("horn_wave1_b",)],
    "horn_wave_r2": [("horn_wave2_b",)],
    "rail_sparks_l": [("sparks_l",)],
    "rail_sparks_r": [("sparks_r",)],
}


def weights(part: str, world_pts: np.ndarray) -> list[list[tuple[str, float]]]:
    primary = SKIN[part][0][0]
    return [[(primary, 1.0)] for _ in world_pts]
