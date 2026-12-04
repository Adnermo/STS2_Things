"""25-Bone Articulated Spine 4.2 Skeleton + 2-Segment Avian Figure-8 Wings + Expressive Clamping Jaw
+ Live `beak_card` Bone + 240Hz Pendulum Brass Luggage Tag for ThingsSootSeagull (煤烟海鸥).

Key Rig Architecture:
- `body_root -> torso`: Plump hovering gull body (`y_spine ~ +178..+1139` above `ORIGIN` floor shadow!).
- `wing_far_in -> wing_far_out` (behind torso) & `wing_near_in -> wing_near_out` (in front of torso):
  2-segment anatomical shoulder + carpal wrist split with overlapping scalloped coverts for true avian
  figure-8 wingbeats (wrist folds on upstroke, whips open on downstroke!) with ZERO cracks!
- `neck -> head -> jaw_lower` + **`beak_card`**:
  * `jaw_lower` hinges cleanly behind `head` at mouth corner `(356, 496)`.
    - Rest `0 deg`: slightly ajar as painted.
    - Clamped `-15.0 deg`: bites firmly shut around `beak_card`!
    - Wide open `+22..+26 deg`: snatch windup, startled card drop, squawk!
  * **`beak_card`** (`parent: head`, `(236, 512)` -> Spine setup `(-324.0, +753.0)`, local `(-169.0, -7.0)`):
    Exact gripping pinch-point between upper hooked beak & closed lower mandible for Godot's `SpineBoneNode`
    to attach `%StolenCardPos` and the live stolen `NCard`!
- `leg_l -> foot_l`, `leg_r -> foot_r`, and **`leg_r -> tag_1`**:
  * Brass ankle band (`y <= 936`) is 100% rigid on `leg_r`, keeping `tag_1` (`(666, 924)`) locked at
    0.0000px onto the ring while swinging freely on 240Hz spring-pendulum physics!
- Refined Mega Crit gouache VFX (`HIDDEN_AT_REST`): `soot_puff_1/2`, `feather_1/2/3`, `swoop_smear` (`ADDITIVE`).
"""
from __future__ import annotations

import numpy as np

NAME = 'soot_seagull'
ORIGIN = (560.0, 1265.0)

# Exact measured joint & landmark coordinates in 1200x1200 master canvas
BODY_CENTER = (530.0, 680.0)
NECK_PIVOT = (432.0, 575.0)
HEAD_PIVOT = (405.0, 505.0)
JAW_PIVOT = (356.0, 496.0)
BEAK_CARD_POS = (236.0, 512.0)

WING_FAR_SH = (505.0, 470.0)
WING_FAR_WR = (432.0, 282.0)
WING_NEAR_SH = (538.0, 558.0)
WING_NEAR_WR = (722.0, 330.0)

TAIL_PIVOT = (735.0, 735.0)
TAIL_TIP = (880.0, 752.0)

LEG_L_HIP = (564.0, 834.0)
FOOT_L_ANKLE = (530.0, 916.0)
LEG_R_HIP = (648.0, 822.0)
FOOT_R_ANKLE = (648.0, 944.0)
TAG_PIVOT = (666.0, 924.0)

SOOT_1_POS = (320.0, 540.0)
SOOT_2_POS = (350.0, 580.0)
FEATHER_1_POS = (460.0, 540.0)
FEATHER_2_POS = (520.0, 560.0)
FEATHER_3_POS = (490.0, 600.0)
SMEAR_POS = (185.0, 515.0)

VIEW = dict(scale=0.30, W=720, H=520, ox=390, oy=455)

ORDER = [
    'ground_shadow',
    'wing_far_out',
    'wing_far_in',
    'tail',
    'leg_l',
    'leg_r',
    'tag_1',
    'torso',
    'neck',
    'jaw_lower',
    'head',
    'wing_near_out',
    'wing_near_in',
    'soot_puff_1',
    'soot_puff_2',
    'feather_1',
    'feather_2',
    'feather_3',
    'swoop_smear',
]

GLOW_OF = {}
GLOW_ALPHA = 0.96
GLOW_SCALE = 1.0

ADDITIVE_SLOTS = (
    'swoop_smear',
)

HIDDEN_AT_REST = (
    'soot_puff_1',
    'soot_puff_2',
    'feather_1',
    'feather_2',
    'feather_3',
    'swoop_smear',
)

# Force explicit RGBA timelines on `ground_shadow` in EVERY clip so cross-carriage airborne
# fade (`1.0 -> 0.12 -> 1.0`) ALWAYS restores deterministically when mixing back to perch clips!
FORCE_RGBA_SLOTS = (
    'ground_shadow',
)

SPACING = {
    'ground_shadow': 48,
    'wing_far_out':  22,
    'wing_far_in':   22,
    'tail':          22,
    'leg_l':         18,
    'leg_r':         18,
    'tag_1':         16,
    'torso':         24,
    'neck':          20,
    'jaw_lower':     18,
    'head':          22,
    'wing_near_out': 24,
    'wing_near_in':  24,
    'soot_puff_1':   28,
    'soot_puff_2':   28,
    'feather_1':     18,
    'feather_2':     18,
    'feather_3':     18,
    'swoop_smear':   24,
}

# 240Hz Second-Order Spring-Pendulum Physics on the Tarnished Brass Ankle Luggage Tag (`tag_1`)!
CHAINS = {
    'luggage_tag': dict(
        bones=['tag_1'],
        mode='pendulum',
        freq=2.65,
        zeta=0.22,
        gravity_mix=0.88,
        clamp=58.0,
        gain=0.022,
        rgain=0.015,
        taper=0.0,
    ),
}

# 25 Articulated Bones in 1200x1200 master canvas coordinates
BONES = [
    ('root',          None,           ORIGIN),
    ('ground_shadow', 'root',         ORIGIN),

    # Hovering Core Body & Aerodynamic Tail Rudder
    ('body_root',     'root',         BODY_CENTER),
    ('torso',         'body_root',    BODY_CENTER),
    ('tail',          'torso',        TAIL_PIVOT),
    ('tail_tip',      'tail',         TAIL_TIP),

    # 2-Segment Articulated Wings (Far behind torso, Near in front of torso!)
    ('wing_far_in',   'torso',        WING_FAR_SH),
    ('wing_far_out',  'wing_far_in',  WING_FAR_WR),
    ('wing_near_in',  'torso',        WING_NEAR_SH),
    ('wing_near_out', 'wing_near_in', WING_NEAR_WR),

    # Articulated Neck, Deadpan Head, Clamping Lower Jaw & LIVE `beak_card` Attachment Bone!
    ('neck',          'torso',        NECK_PIVOT),
    ('head',          'neck',         HEAD_PIVOT),
    ('jaw_lower',     'head',         JAW_PIVOT),
    ('beak_card',     'head',         BEAK_CARD_POS),

    # Dangling Webbed Feet + 240Hz Pendulum Brass Luggage Tag (`tag_1`, direct child of `leg_r`!)
    ('leg_l',         'torso',        LEG_L_HIP),
    ('foot_l',        'leg_l',        FOOT_L_ANKLE),
    ('leg_r',         'torso',        LEG_R_HIP),
    ('foot_r',        'leg_r',        FOOT_R_ANKLE),
    ('tag_1',         'leg_r',        TAG_PIVOT),

    # Refined Mega Crit Atmospheric VFX Bones (`HIDDEN_AT_REST`)
    ('soot_puff_1',   'body_root',    SOOT_1_POS),
    ('soot_puff_2',   'body_root',    SOOT_2_POS),
    ('feather_1',     'body_root',    FEATHER_1_POS),
    ('feather_2',     'body_root',    FEATHER_2_POS),
    ('feather_3',     'body_root',    FEATHER_3_POS),
    ('swoop_smear',   'body_root',    SMEAR_POS),
]

SKIN = {
    'ground_shadow': [('ground_shadow', 1.0)],
    'wing_far_out':  [('wing_far_out', 1.0)],
    'wing_far_in':   [('wing_far_in', 1.0)],
    'tail':          [('tail', 0.6), ('tail_tip', 0.4)],
    'leg_l':         [('leg_l', 0.6), ('foot_l', 0.4)],
    'leg_r':         [('leg_r', 0.6), ('foot_r', 0.4)],
    'tag_1':         [('tag_1', 1.0)],
    'torso':         [('torso', 1.0)],
    'neck':          [('neck', 1.0)],
    'jaw_lower':     [('jaw_lower', 1.0)],
    'head':          [('head', 1.0)],
    'wing_near_out': [('wing_near_out', 1.0)],
    'wing_near_in':  [('wing_near_in', 1.0)],
    'soot_puff_1':   [('soot_puff_1', 1.0)],
    'soot_puff_2':   [('soot_puff_2', 1.0)],
    'feather_1':     [('feather_1', 1.0)],
    'feather_2':     [('feather_2', 1.0)],
    'feather_3':     [('feather_3', 1.0)],
    'swoop_smear':   [('swoop_smear', 1.0)],
}


def _linramp(a: float, b: float, x: float) -> float:
    return max(0.0, min(1.0, (x - a) / max(b - a, 1e-6)))


def _blend_pair(b0: str, b1: str, w1: float):
    if w1 <= 1e-4:
        return [(b0, 1.0)]
    if w1 >= 1.0 - 1e-4:
        return [(b1, 1.0)]
    return [(b0, 1.0 - w1), (b1, w1)]


def weights(part: str, world_pts: np.ndarray):
    out = []
    if part == 'tail':
        # Smooth aerodynamic tail-tip bend along X (`815..930`) with zero mesh inversions
        for x, _ in world_pts:
            xf = float(x)
            if xf <= 815.0:
                out.append([('tail', 1.0)])
            elif xf < 930.0:
                out.append(_blend_pair('tail', 'tail_tip', _linramp(815.0, 930.0, xf)))
            else:
                out.append([('tail_tip', 1.0)])
        return out
    if part == 'leg_l':
        # Upper leg rigid on `leg_l`; webbed foot flexes smoothly below ankle (`896..938`)
        for _, y in world_pts:
            yf = float(y)
            if yf <= 896.0:
                out.append([('leg_l', 1.0)])
            elif yf < 938.0:
                out.append(_blend_pair('leg_l', 'foot_l', _linramp(896.0, 938.0, yf)))
            else:
                out.append([('foot_l', 1.0)])
        return out
    if part == 'leg_r':
        # Brass ankle band (`y <= 936`) stays 100% rigid on `leg_r` so `tag_1` stays dead-locked on the ring!
        for _, y in world_pts:
            yf = float(y)
            if yf <= 936.0:
                out.append([('leg_r', 1.0)])
            elif yf < 974.0:
                out.append(_blend_pair('leg_r', 'foot_r', _linramp(936.0, 974.0, yf)))
            else:
                out.append([('foot_r', 1.0)])
        return out
    # Head, jaw, wings, torso, neck, tag_1 & VFX are 100% rigid per bone -> ZERO eye/beak distortion & 0 inversions!
    fixed = SKIN[part]
    return [list(fixed) for _ in range(len(world_pts))]
