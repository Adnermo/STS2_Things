"""Articulated 22-Bone Spine 4.2 Skeleton & 22-Slot Draw Order for V4 ThingsLagavulinHatchling (乐加维林幼体).

100% Original Juvenile Lagavulin 4-Lobe Brood Shell in Authentic Lineless STS2 Matte Gouache:
- `shell_cave_back` (spotless pitch-black hollow opening + dark burnt-brown inner ribs + curved pale lower rim)
  sits BEHIND the two emerging serrated claws (`claw_l`, `claw_r`), while `shell_dome` (4-lobe fused calcified
  ivory carapace with golden-amber inter-lobe sutures & Underdocks sea-teal rim patina) sits IN FRONT —
  so both claws literally emerge out of and retract back into the real 3D hollow brood-shell cavity!
- In `sleep_loop`, all 5 orange legs & 2 serrated claws retract 100% inside the pitch-black cavity (`alpha = 0`),
  and the smooth 4-lobe shell rests flush on y=0 like a dormant calcified brood-shell!
- 100% rigid per-segment skinning guarantees ZERO mesh inversions (`flips == 0`) across all 16 clips!
"""
from __future__ import annotations

import numpy as np

NAME = 'lagavulin_hatchling'

# Exact measured V4 landmarks in 1304x1304 master canvas (shared with extract_parts.py & anims.py!)
ORIGIN = (680.0, 966.0)
BODY_ROOT = (680.0, 620.0)
SHELL_ROOT = (680.0, 560.0)

CLAW_L_SH = (472.0, 650.0)
CLAW_L_WRIST = (388.0, 672.0)
CLAW_L_JAW_PIVOT = (304.0, 742.0)

CLAW_R_SH = (616.0, 706.0)
CLAW_R_WRIST = (566.0, 744.0)
CLAW_R_JAW_PIVOT = (472.0, 778.0)

CLAW_SMEAR_PIVOT = (290.0, 760.0)
SIPHON_MIST_PIVOT = (520.0, 678.0)

LEG_FL_HIP = (524.0, 778.0)
LEG_FL_KNEE = (508.0, 854.0)
LEG_FL_TIP = (514.0, 934.0)

LEG_ML_HIP = (644.0, 784.0)
LEG_ML_KNEE = (645.0, 854.0)
LEG_ML_TIP = (655.0, 922.0)

LEG_MR_HIP = (734.0, 744.0)
LEG_MR_KNEE = (728.0, 850.0)
LEG_MR_TIP = (727.0, 974.0)

LEG_RR_HIP = (792.0, 778.0)
LEG_RR_KNEE = (874.0, 706.0)
LEG_RR_TIP = (898.0, 958.0)

LEG_RF_HIP = (854.0, 772.0)
LEG_RF_KNEE = (974.0, 746.0)
LEG_RF_TIP = (1054.0, 924.0)

VIEW = dict(scale=0.31, W=760, H=520, ox=390, oy=445)

# Back-to-front Spine slot draw order (22 slots)
ORDER = [
    'ground_shadow',
    'leg_rf_u',
    'leg_rf_tip',
    'leg_rr_u',
    'leg_rr_tip',
    'leg_mr_u',
    'leg_mr_tip',
    'leg_ml_u',
    'leg_ml_tip',
    'leg_fl_u',
    'leg_fl_tip',
    'shell_cave_back',
    'claw_l_arm',
    'claw_l_jaw',
    'claw_l_upper',
    'claw_r_arm',
    'claw_r_jaw',
    'claw_r_upper',
    'shell_dome',
    'shell_amber_glow',
    'siphon_mist',
    'claw_smear',
]

GLOW_OF: dict[str, str] = {}
GLOW_ALPHA = 0.95
GLOW_SCALE = 1.0

ADDITIVE_SLOTS = (
    'shell_amber_glow',
    'siphon_mist',
    'claw_smear',
)

HIDDEN_AT_REST = (
    'shell_amber_glow',
    'siphon_mist',
    'claw_smear',
)

FORCE_RGBA_SLOTS = (
    'claw_l_arm',
    'claw_l_upper',
    'claw_l_jaw',
    'claw_r_arm',
    'claw_r_upper',
    'claw_r_jaw',
    'leg_fl_u',
    'leg_fl_tip',
    'leg_ml_u',
    'leg_ml_tip',
    'leg_mr_u',
    'leg_mr_tip',
    'leg_rr_u',
    'leg_rr_tip',
    'leg_rf_u',
    'leg_rf_tip',
)

SPACING = {
    'ground_shadow':    56,
    'shell_cave_back':  32,
    'shell_dome':       34,
    'shell_amber_glow': 34,
    'claw_l_arm':       20,
    'claw_l_upper':     22,
    'claw_l_jaw':       18,
    'claw_r_arm':       20,
    'claw_r_upper':     22,
    'claw_r_jaw':       18,
    'leg_fl_u':         18,
    'leg_fl_tip':       18,
    'leg_ml_u':         18,
    'leg_ml_tip':       18,
    'leg_mr_u':         20,
    'leg_mr_tip':       22,
    'leg_rr_u':         20,
    'leg_rr_tip':       22,
    'leg_rf_u':         20,
    'leg_rf_tip':       22,
    'siphon_mist':      30,
    'claw_smear':       26,
}

# 240Hz second-order spring-pendulum follow-through chains (evaluated by rigkit.py simulate()!).
# Controlled cleanly per-frame via `f.extra['spring_mix']` (0.0 during sleep & final death rest).
CHAINS: dict = {
    'shell_inertia': dict(
        bones=['shell_root'],
        freq=2.85,
        zeta=0.52,
        gain=0.0024,
        rgain=0.0042,
        clamp=8.5,
        mode='inertial',
        gravity_mix=0.0,
    ),
    'claw_l_whip': dict(
        bones=['claw_l_upper', 'claw_l_jaw'],
        freq=4.4,
        zeta=0.58,
        gain=0.0036,
        rgain=0.0055,
        taper=0.14,
        clamp=12.0,
        mode='pendulum',
        gravity_mix=0.0,
    ),
    'claw_r_whip': dict(
        bones=['claw_r_upper', 'claw_r_jaw'],
        freq=4.2,
        zeta=0.58,
        gain=0.0034,
        rgain=0.0052,
        taper=0.14,
        clamp=12.0,
        mode='pendulum',
        gravity_mix=0.0,
    ),
}

# 22 Articulated Bones
BONES = [
    ('root',          None,           ORIGIN),
    ('ground_shadow', 'root',         ORIGIN),
    ('body_root',     'root',         BODY_ROOT),
    ('shell_root',    'body_root',    SHELL_ROOT),

    ('claw_l_arm',    'body_root',    CLAW_L_SH),
    ('claw_l_upper',  'claw_l_arm',   CLAW_L_WRIST),
    ('claw_l_jaw',    'claw_l_upper', CLAW_L_JAW_PIVOT),

    ('claw_r_arm',    'body_root',    CLAW_R_SH),
    ('claw_r_upper',  'claw_r_arm',   CLAW_R_WRIST),
    ('claw_r_jaw',    'claw_r_upper', CLAW_R_JAW_PIVOT),

    ('leg_fl_u',      'body_root',    LEG_FL_HIP),
    ('leg_fl_tip',    'leg_fl_u',     LEG_FL_KNEE),
    ('leg_ml_u',      'body_root',    LEG_ML_HIP),
    ('leg_ml_tip',    'leg_ml_u',     LEG_ML_KNEE),
    ('leg_mr_u',      'body_root',    LEG_MR_HIP),
    ('leg_mr_tip',    'leg_mr_u',     LEG_MR_KNEE),
    ('leg_rr_u',      'body_root',    LEG_RR_HIP),
    ('leg_rr_tip',    'leg_rr_u',     LEG_RR_KNEE),
    ('leg_rf_u',      'body_root',    LEG_RF_HIP),
    ('leg_rf_tip',    'leg_rf_u',     LEG_RF_KNEE),

    ('siphon_mist',   'body_root',    SIPHON_MIST_PIVOT),
    ('claw_smear',    'body_root',    CLAW_SMEAR_PIVOT),
]

SKIN = {
    'ground_shadow':    [('ground_shadow', 1.0)],
    'shell_cave_back':  [('shell_root', 1.0)],
    'shell_dome':       [('shell_root', 1.0)],
    'shell_amber_glow': [('shell_root', 1.0)],
    'claw_l_arm':       [('claw_l_arm', 1.0)],
    'claw_l_upper':     [('claw_l_upper', 1.0)],
    'claw_l_jaw':       [('claw_l_jaw', 1.0)],
    'claw_r_arm':       [('claw_r_arm', 1.0)],
    'claw_r_upper':     [('claw_r_upper', 1.0)],
    'claw_r_jaw':       [('claw_r_jaw', 1.0)],
    'leg_fl_u':         [('leg_fl_u', 1.0)],
    'leg_fl_tip':       [('leg_fl_tip', 1.0)],
    'leg_ml_u':         [('leg_ml_u', 1.0)],
    'leg_ml_tip':       [('leg_ml_tip', 1.0)],
    'leg_mr_u':         [('leg_mr_u', 1.0)],
    'leg_mr_tip':       [('leg_mr_tip', 1.0)],
    'leg_rr_u':         [('leg_rr_u', 1.0)],
    'leg_rr_tip':       [('leg_rr_tip', 1.0)],
    'leg_rf_u':         [('leg_rf_u', 1.0)],
    'leg_rf_tip':       [('leg_rf_tip', 1.0)],
    'siphon_mist':      [('siphon_mist', 1.0)],
    'claw_smear':       [('claw_smear', 1.0)],
}


def weights(part: str, world_pts: np.ndarray):
    fixed = SKIN[part]
    return [list(fixed) for _ in range(len(world_pts))]
