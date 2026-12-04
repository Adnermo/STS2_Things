"""Articulated 28-Bone Spine 4.2 Skeleton, 26-Slot Draw Order & 240Hz Eyestalk Physics
for ThingsTeapotHermitCrab (茶壶寄居蟹).

Architecture:
- `shell_root` carries `shell_cave_back` (behind crab & legs) and `teapot_body` (in front of crab forehead
  & leg hips), plus child `teapot_lid`, `lid_steam`, `spout_steam_1/2`, and `scalding_jet`!
- `crab_body` carries the grumpy coral-terracotta face & carapace, independent `eye_l` & `eye_r` stalks
  (with staggered 240Hz spring-jiggle!), giant articulated left crusher claw (`claw_l_arm -> claw_l_upper -> claw_l_jaw`),
  smaller articulated right pincer (`claw_r_arm -> claw_r -> claw_r_jaw`), and 4 articulated 2-segment walking legs
  (`leg_fl`, `leg_ml`, `leg_mr`, `leg_fr`) with rounded zero-crack crustacean knee sockets!
- 100% rigid porcelain/brass/chitin per-segment skinning guarantees ZERO mesh inversions across all 10 clips!
"""
from __future__ import annotations

import numpy as np

NAME = 'teapot_hermit_crab'

# Exact measured landmarks in 1200x1200 master canvas (shared with extract_parts.py & anims.py!)
ORIGIN = (605.0, 995.0)
BODY_ROOT = (615.0, 775.0)
SHELL_ROOT = (615.0, 620.0)
LID_PIVOT = (576.0, 336.0)
SPOUT_TIP = (168.0, 454.0)
LID_STEAM_ORIGIN = (596.0, 326.0)

CRAB_BODY_PIVOT = (615.0, 780.0)
EYE_L_BASE = (566.0, 722.0)
EYE_R_BASE = (672.0, 718.0)

CLAW_L_SH = (522.0, 808.0)
CLAW_L_WRIST = (376.0, 796.0)
CLAW_L_JAW_PIVOT = (306.0, 886.0)
CLAW_SMEAR_PIVOT = (210.0, 820.0)

CLAW_R_SH = (766.0, 774.0)
CLAW_R_WRIST = (812.0, 834.0)
CLAW_R_JAW_PIVOT = (796.0, 914.0)

LEG_FL_HIP = (488.0, 812.0)
LEG_FL_KNEE = (462.0, 912.0)
LEG_FL_TIP = (464.0, 988.0)

LEG_ML_HIP = (552.0, 824.0)
LEG_ML_KNEE = (544.0, 898.0)
LEG_ML_TIP = (556.0, 964.0)

LEG_MR_HIP = (812.0, 766.0)
LEG_MR_KNEE = (906.0, 812.0)
LEG_MR_TIP = (902.0, 997.0)

LEG_FR_HIP = (878.0, 746.0)
LEG_FR_KNEE = (966.0, 774.0)
LEG_FR_TIP = (1012.0, 973.0)

VIEW = dict(scale=0.32, W=760, H=520, ox=390, oy=455)

# Back-to-front Spine slot draw order (26 slots)
ORDER = [
    'ground_shadow',
    'shell_cave_back',
    'leg_fr_u',
    'leg_fr_tip',
    'leg_ml_u',
    'leg_ml_tip',
    'leg_mr_u',
    'leg_mr_tip',
    'leg_fl_u',
    'leg_fl_tip',
    'crab_body',
    'claw_r_arm',
    'claw_r_jaw',
    'claw_r',
    'teapot_body',
    'spout_steam_2',
    'spout_steam_1',
    'scalding_jet',
    'lid_steam',
    'teapot_lid',
    'eye_l',
    'eye_r',
    'claw_l_arm',
    'claw_l_jaw',
    'claw_l_upper',
    'claw_smear',
]

GLOW_OF: dict[str, str] = {}
GLOW_ALPHA = 0.96
GLOW_SCALE = 1.0

ADDITIVE_SLOTS = (
    'claw_smear',
)

HIDDEN_AT_REST = (
    'spout_steam_1',
    'spout_steam_2',
    'lid_steam',
    'scalding_jet',
    'claw_smear',
)

SPACING = {
    'ground_shadow':   56,
    'shell_cave_back': 36,
    'teapot_body':     34,
    'teapot_lid':      26,
    'crab_body':       24,
    'eye_l':           18,
    'eye_r':           18,
    'claw_l_arm':      22,
    'claw_l_jaw':      20,
    'claw_l_upper':    24,
    'claw_r_arm':      20,
    'claw_r_jaw':      18,
    'claw_r':          22,
    'leg_fl_u':        20,
    'leg_fl_tip':      18,
    'leg_ml_u':        20,
    'leg_ml_tip':      18,
    'leg_mr_u':        20,
    'leg_mr_tip':      22,
    'leg_fr_u':        20,
    'leg_fr_tip':      22,
    'spout_steam_1':   26,
    'spout_steam_2':   26,
    'lid_steam':       26,
    'scalding_jet':    26,
    'claw_smear':      28,
}

# 2 Independent subtle 240Hz second-order spring chains on the crustacean eyestalks!
CHAINS = {
    'eye_l_spring': dict(
        bones=['eye_l'],
        mode='inverted',
        freq=3.85,
        zeta=0.38,
        gravity_mix=0.22,
        clamp=9.0,
        gain=0.006,
        rgain=0.005,
        taper=0.0,
    ),
    'eye_r_spring': dict(
        bones=['eye_r'],
        mode='inverted',
        freq=3.40,
        zeta=0.36,
        gravity_mix=0.22,
        clamp=9.0,
        gain=0.006,
        rgain=0.005,
        taper=0.0,
    ),
}

# 28 Articulated Bones
BONES = [
    ('root',           None,            ORIGIN),
    ('ground_shadow',  'root',          ORIGIN),
    ('body_root',      'root',          BODY_ROOT),

    # Heavy chipped porcelain teapot shell + rattling brass lid + steam/spray VFX
    ('shell_root',     'body_root',     SHELL_ROOT),
    ('teapot_lid',     'shell_root',    LID_PIVOT),
    ('lid_steam',      'shell_root',    LID_STEAM_ORIGIN),
    ('spout_steam_1',  'shell_root',    SPOUT_TIP),
    ('spout_steam_2',  'shell_root',    SPOUT_TIP),
    ('scalding_jet',   'shell_root',    SPOUT_TIP),

    # Grumpy crab face/carapace + independent eyestalks
    ('crab_body',      'body_root',     CRAB_BODY_PIVOT),
    ('eye_l',          'crab_body',     EYE_L_BASE),
    ('eye_r',          'crab_body',     EYE_R_BASE),

    # Giant left crusher claw (`claw_l_arm -> claw_l_upper -> claw_l_jaw`) + foreground `claw_smear`
    ('claw_l_arm',     'crab_body',     CLAW_L_SH),
    ('claw_l_upper',   'claw_l_arm',    CLAW_L_WRIST),
    ('claw_l_jaw',     'claw_l_upper',  CLAW_L_JAW_PIVOT),
    ('claw_smear',     'body_root',     CLAW_SMEAR_PIVOT),

    # Smaller right pincer claw (`claw_r_arm -> claw_r -> claw_r_jaw`)
    ('claw_r_arm',     'crab_body',     CLAW_R_SH),
    ('claw_r',         'claw_r_arm',    CLAW_R_WRIST),
    ('claw_r_jaw',     'claw_r',        CLAW_R_JAW_PIVOT),

    # 4 Articulated 2-segment crustacean walking legs
    ('leg_fl_u',       'crab_body',     LEG_FL_HIP),
    ('leg_fl_tip',     'leg_fl_u',      LEG_FL_KNEE),
    ('leg_ml_u',       'crab_body',     LEG_ML_HIP),
    ('leg_ml_tip',     'leg_ml_u',      LEG_ML_KNEE),
    ('leg_mr_u',       'crab_body',     LEG_MR_HIP),
    ('leg_mr_tip',     'leg_mr_u',      LEG_MR_KNEE),
    ('leg_fr_u',       'crab_body',     LEG_FR_HIP),
    ('leg_fr_tip',     'leg_fr_u',      LEG_FR_KNEE),
]

SKIN = {
    'ground_shadow':   [('ground_shadow', 1.0)],
    'shell_cave_back': [('shell_root', 1.0)],
    'teapot_body':     [('shell_root', 1.0)],
    'teapot_lid':      [('teapot_lid', 1.0)],
    'lid_steam':       [('lid_steam', 1.0)],
    'spout_steam_1':   [('spout_steam_1', 1.0)],
    'spout_steam_2':   [('spout_steam_2', 1.0)],
    'scalding_jet':    [('scalding_jet', 1.0)],
    'crab_body':       [('crab_body', 1.0)],
    'eye_l':           [('eye_l', 1.0)],
    'eye_r':           [('eye_r', 1.0)],
    'claw_l_arm':      [('claw_l_arm', 1.0)],
    'claw_l_upper':    [('claw_l_upper', 1.0)],
    'claw_l_jaw':      [('claw_l_jaw', 1.0)],
    'claw_smear':      [('claw_smear', 1.0)],
    'claw_r_arm':      [('claw_r_arm', 1.0)],
    'claw_r':          [('claw_r', 1.0)],
    'claw_r_jaw':      [('claw_r_jaw', 1.0)],
    'leg_fl_u':        [('leg_fl_u', 1.0)],
    'leg_fl_tip':      [('leg_fl_tip', 1.0)],
    'leg_ml_u':        [('leg_ml_u', 1.0)],
    'leg_ml_tip':      [('leg_ml_tip', 1.0)],
    'leg_mr_u':        [('leg_mr_u', 1.0)],
    'leg_mr_tip':      [('leg_mr_tip', 1.0)],
    'leg_fr_u':        [('leg_fr_u', 1.0)],
    'leg_fr_tip':      [('leg_fr_tip', 1.0)],
}


def weights(part: str, world_pts: np.ndarray):
    fixed = SKIN[part]
    return [list(fixed) for _ in range(len(world_pts))]
