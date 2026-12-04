"""Articulated 20-Bone Spine 4.2 Skeleton for ThingsCorridorMason V3 (Forward-Grip 正握).

Separates `arm_back_sleeve` (shoulder -> elbow) and `hand_mallet` (rigid forward-grip fist + heavy iron mallet)
plus adds `arm_front_elbow` so both arms achieve fluid, weighty 140° blacksmith swings with 0 triangle inversions!
"""
from __future__ import annotations

import numpy as np

NAME = 'corridor_mason'
ORIGIN = (490, 916)
VIEW = dict(scale=0.34, W=720, H=500, ox=380, oy=420)

ORDER = [
    'ground_shadow',
    'hanging_hook',
    'back_crane',
    'cloak_tail',
    'leg_far',
    'leg_near',
    'arm_front_chisel',
    'torso_apron',
    'head_hood',
    'arm_back_sleeve',
    'hand_mallet',
    'chisel_spark',
]

GLOW_OF = {
    'goggle_glow': 'head_hood',
}
GLOW_ALPHA = 0.90
GLOW_SCALE = 1.0

ADDITIVE_SLOTS = (
    'goggle_glow',
    'chisel_spark',
)

HIDDEN_AT_REST = (
    'chisel_spark',
)

SPACING = {
    'ground_shadow': 48,
    'hanging_hook': 24,
    'back_crane': 32,
    'cloak_tail': 26,
    'leg_far': 24,
    'leg_near': 24,
    'arm_front_chisel': 20,
    'torso_apron': 28,
    'head_hood': 26,
    'goggle_glow': 24,
    'arm_back_sleeve': 18,
    'hand_mallet': 24,
    'chisel_spark': 30,
}

# 20 Bones in 1024x1024 canvas coordinates (corridor_mason_v3_grid.jpg)
BONES = [
    ('root',             None,              ORIGIN),
    ('ground_shadow',    'root',            (490, 916)),
    ('body_root',        'root',            (490, 720)),
    ('hips',             'body_root',       (490, 720)),
    ('chest',            'hips',            (485, 515)),

    # Back riveted brass crane yoke + physics-pendulum iron chain & hook pivoted dead-on crane tip (728, 134)!
    ('back_crane',       'chest',           (565, 340)),
    ('hanging_hook',     'back_crane',      (728, 134)),

    # Trailing tattered slate-blue cloak hem behind right leg
    ('cloak_tail',       'chest',           (652, 530)),

    # Hooded grumpy goggled head + pointed goblin ears
    ('head',             'chest',           (385, 432)),

    # Crouched legs planted cleanly along floor line y=916
    ('leg_far_hip',      'hips',            (365, 695)),
    ('leg_far_ankle',    'leg_far_hip',     (372, 868)),
    ('leg_near_hip',     'hips',            (592, 705)),
    ('leg_near_ankle',   'leg_near_hip',    (636, 872)),

    # Front/Left arm gripping dark-iron stone chisel (3-bone chain: shoulder -> elbow -> wrist!)
    ('arm_front_sh',     'chest',           (324, 565)),
    ('arm_front_elbow',  'arm_front_sh',    (264, 612)),
    ('arm_front_wrist',  'arm_front_elbow', (204, 648)),

    # Back/Right forward-grip mallet arm (separate sleeve + rigid wrist-mounted mallet for 140° blacksmith swings!)
    ('arm_back_sh',      'chest',           (688, 514)),
    ('arm_back_elbow',   'arm_back_sh',     (736, 558)),
    ('arm_back_wrist',   'arm_back_elbow',  (784, 588)),

    # Impact spark burst near chisel tip
    ('chisel_spark',     'arm_front_wrist', (215, 695)),
]

SKIN = {
    'ground_shadow':    [('ground_shadow', 1.0)],
    'back_crane':       [('back_crane', 1.0)],
    'hanging_hook':     [('hanging_hook', 1.0)],
    'cloak_tail':       [('cloak_tail', 1.0)],
    'leg_far':          [('leg_far_hip', 0.5), ('leg_far_ankle', 0.5)],
    'leg_near':         [('leg_near_hip', 0.5), ('leg_near_ankle', 0.5)],
    'arm_front_chisel': [('arm_front_sh', 0.34), ('arm_front_elbow', 0.33), ('arm_front_wrist', 0.33)],
    'torso_apron':      [('hips', 0.5), ('chest', 0.5)],
    'head_hood':        [('head', 1.0)],
    'arm_back_sleeve':  [('arm_back_sh', 0.5), ('arm_back_elbow', 0.5)],
    'hand_mallet':      [('arm_back_wrist', 1.0)],
    'chisel_spark':     [('chisel_spark', 1.0)],
}


def _smoothstep(a: float, b: float, x: float) -> float:
    t = max(0.0, min(1.0, (x - a) / max(b - a, 1e-6)))
    return t * t * (3.0 - 2.0 * t)


def weights(part: str, world_pts: np.ndarray):
    out = []
    if part == 'torso_apron':
        for x, y in world_pts:
            w_ch = 1.0 - _smoothstep(510.0, 725.0, float(y))
            w_hp = 1.0 - w_ch
            out.append([(b, w) for b, w in [('hips', w_hp), ('chest', w_ch)] if w > 1e-4])
        return out

    if part == 'leg_far':
        for x, y in world_pts:
            w_an = _smoothstep(805.0, 875.0, float(y))
            w_hp = 1.0 - w_an
            out.append([(b, w) for b, w in [('leg_far_hip', w_hp), ('leg_far_ankle', w_an)] if w > 1e-4])
        return out

    if part == 'leg_near':
        for x, y in world_pts:
            w_an = _smoothstep(808.0, 878.0, float(y))
            w_hp = 1.0 - w_an
            out.append([(b, w) for b, w in [('leg_near_hip', w_hp), ('leg_near_ankle', w_an)] if w > 1e-4])
        return out

    if part == 'arm_front_chisel':
        for x, y in world_pts:
            # Smooth 1D projection from shoulder (324,565) -> elbow (264,612) -> wrist/chisel (204,648)
            fx = float(x)
            w_wr = 1.0 - _smoothstep(218.0, 268.0, fx)
            w_el = _smoothstep(218.0, 268.0, fx) * (1.0 - _smoothstep(276.0, 322.0, fx))
            w_sh = _smoothstep(276.0, 322.0, fx)
            tot = w_sh + w_el + w_wr
            out.append([(b, w / tot) for b, w in [
                ('arm_front_sh', w_sh), ('arm_front_elbow', w_el), ('arm_front_wrist', w_wr)
            ] if w / tot > 1e-4])
        return out

    if part == 'arm_back_sleeve':
        for x, y in world_pts:
            # Pure smooth 1D blend along straight forearm axis (688,514) -> (784,588)
            s = (float(x) - 688.0) * 0.78 + (float(y) - 514.0) * 0.62
            w_el = _smoothstep(32.0, 76.0, s)
            w_sh = 1.0 - w_el
            out.append([(b, w) for b, w in [('arm_back_sh', w_sh), ('arm_back_elbow', w_el)] if w > 1e-4])
        return out

    bone = SKIN[part][0][0]
    return [[(bone, 1.0)] for _ in range(len(world_pts))]
