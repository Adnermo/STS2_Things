"""Articulated 28-Bone Spine 4.2 Skeleton + 240Hz Cloth & Pendulum Physics for ThingsDiningCarWaiter (餐车侍者)."""
from __future__ import annotations

import numpy as np

NAME = 'dining_car_waiter'
ORIGIN = (616, 944)
VIEW = dict(scale=0.35, W=760, H=520, ox=400, oy=440)

ORDER = [
    'ground_shadow',
    'arm_l_upper',
    'hand_l',
    'arm_l_forearm',
    'napkin',
    'platter',
    'steam_puff',
    'tray_cloche',
    'coattails',
    'leg_l',
    'leg_r',
    'neck',
    'torso',
    'head',
    'head_cloche',
    'arm_r_upper',
    'teapot',
    'arm_r_forearm',
    'platter_slash',
    'tea_splash',
]

GLOW_OF = {
    'eyes_glow': 'head',
    'dial_glow': 'torso',
}
GLOW_ALPHA = 0.95
GLOW_SCALE = 1.0

ADDITIVE_SLOTS = (
    'eyes_glow',
    'dial_glow',
    'steam_puff',
    'platter_slash',
    'tea_splash',
)

HIDDEN_AT_REST = (
    'steam_puff',
    'platter_slash',
    'tea_splash',
)

SPACING = {
    'ground_shadow': 54,
    'arm_l_upper': 22,
    'hand_l': 18,
    'arm_l_forearm': 18,
    'napkin': 12,
    'platter': 22,
    'steam_puff': 26,
    'tray_cloche': 22,
    'coattails': 26,
    'leg_l': 18,
    'leg_r': 18,
    'neck': 20,
    'torso': 28,
    'head': 24,
    'head_cloche': 24,
    'arm_r_upper': 22,
    'teapot': 24,
    'arm_r_forearm': 22,
    'eyes_glow': 22,
    'dial_glow': 24,
    'platter_slash': 28,
    'tea_splash': 28,
}

# True 240Hz second-order gravity-pendulum & 3-bone linen cloth wave physics
CHAINS = {
    'teapot_pendulum': dict(
        bones=['teapot'],
        mode='pendulum',
        freq=1.55,
        zeta=0.22,
        gravity_mix=0.92,
        clamp=98.0,
        gain=0.024,
        rgain=0.016,
    ),
    'linen_napkin': dict(
        bones=['napkin_0', 'napkin_1', 'napkin_2'],
        mode='pendulum',
        freq=2.55,
        zeta=0.24,
        gravity_mix=0.50,
        clamp=32.0,
        gain=0.024,
        rgain=0.016,
        taper=0.08,
    ),
}

# 28 Articulated Bones in 1024x1024 canvas coordinates (exact measured joints on dining_waiter_rgba.png)
BONES = [
    ('root',          None,           ORIGIN),
    ('ground_shadow', 'root',         (616, 944)),
    ('body_root',     'root',         (624, 594)),
    ('hips',          'body_root',    (624, 594)),
    ('torso',         'hips',         (600, 480)),

    # Articulated ribbed neck -> bronze monocle head -> removable silver cloche hat!
    ('neck',          'torso',        (536, 268)),
    ('head',          'neck',         (452, 224)),
    ('head_cloche',   'head',         (418, 174)),

    # Front/Left serving arm: shoulder -> elbow -> 3-bone linen napkin + counter-tilting platter wrist -> platter -> hinged cloche + VFX!
    ('arm_l_sh',      'torso',        (436, 368)),
    ('arm_l_el',      'arm_l_sh',     (404, 532)),
    ('napkin_0',      'arm_l_el',     (334, 486)),
    ('napkin_1',      'napkin_0',     (336, 558)),
    ('napkin_2',      'napkin_1',     (338, 636)),
    ('tray_wrist',    'arm_l_el',     (240, 492)),
    ('platter',       'tray_wrist',   (192, 434)),
    ('tray_cloche',   'platter',      (298, 422)),
    ('steam_puff',    'platter',      (190, 390)),
    ('platter_slash', 'platter',      (110, 420)),

    # Rear/Right riveted-drum pouring arm + 240Hz pendulum brass teapot + scalding tea splash arc!
    ('arm_r_sh',      'torso',        (748, 304)),
    ('arm_r_el',      'arm_r_sh',     (872, 392)),
    ('teapot',        'arm_r_el',     (864, 576)),
    ('tea_splash',    'teapot',       (760, 650)),

    # Continuous 3-bone flat-sole legs (hip -> knee -> ankle)
    ('thigh_l',       'hips',         (544, 608)),
    ('shin_l',        'thigh_l',      (486, 738)),
    ('ankle_l',       'shin_l',       (536, 876)),
    ('thigh_r',       'hips',         (708, 596)),
    ('shin_r',        'thigh_r',      (744, 760)),
    ('ankle_r',       'shin_r',       (792, 892)),
]

SKIN = {
    'ground_shadow': [('ground_shadow', 1.0)],
    'arm_l_upper':   [('arm_l_sh', 1.0)],
    'hand_l':        [('tray_wrist', 1.0)],
    'arm_l_forearm': [('arm_l_el', 1.0)],
    'napkin':        [('napkin_0', 1.0)],
    'platter':       [('platter', 1.0)],
    'steam_puff':    [('steam_puff', 1.0)],
    'tray_cloche':   [('tray_cloche', 1.0)],
    'coattails':     [('hips', 1.0)],
    'leg_l':         [('thigh_l', 0.4), ('shin_l', 0.3), ('ankle_l', 0.3)],
    'leg_r':         [('thigh_r', 0.4), ('shin_r', 0.3), ('ankle_r', 0.3)],
    'neck':          [('neck', 1.0)],
    'torso':         [('torso', 0.85), ('hips', 0.15)],
    'head':          [('head', 1.0)],
    'head_cloche':   [('head_cloche', 1.0)],
    'arm_r_upper':   [('arm_r_sh', 1.0)],
    'teapot':        [('teapot', 1.0)],
    'arm_r_forearm': [('arm_r_el', 1.0)],
    'platter_slash': [('platter_slash', 1.0)],
    'tea_splash':    [('tea_splash', 1.0)],
}


def _linramp(a: float, b: float, x: float) -> float:
    return max(0.0, min(1.0, (x - a) / max(b - a, 1e-6)))


def _smoothstep(a: float, b: float, x: float) -> float:
    t = _linramp(a, b, x)
    return t * t * (3.0 - 2.0 * t)


def _blend_pair(b0: str, b1: str, w1: float):
    if w1 <= 1e-4:
        return [(b0, 1.0)]
    if w1 >= 1.0 - 1e-4:
        return [(b1, 1.0)]
    return [(b0, 1.0 - w1), (b1, w1)]


def weights(part: str, world_pts: np.ndarray):
    out = []
    if part == 'torso':
        # Keep tuxedo vest & waist oven dial (y <= 604) 100% rigid on `torso`, smooth waist blend into `hips` below
        for _, y in world_pts:
            yf = float(y)
            w_h = _smoothstep(604.0, 638.0, yf)
            out.append(_blend_pair('torso', 'hips', w_h))
        return out
    if part == 'napkin':
        # Continuous 3-bone linen cloth: top drape locked on forearm (`napkin_0`), smoothstep collars at y=558 & y=636!
        for _, y in world_pts:
            yf = float(y)
            if yf <= 548.0:
                out.append([('napkin_0', 1.0)])
            elif yf < 584.0:
                out.append(_blend_pair('napkin_0', 'napkin_1', _smoothstep(548.0, 584.0, yf)))
            elif yf <= 618.0:
                out.append([('napkin_1', 1.0)])
            elif yf < 654.0:
                out.append(_blend_pair('napkin_1', 'napkin_2', _smoothstep(618.0, 654.0, yf)))
            else:
                out.append([('napkin_2', 1.0)])
        return out
    if part == 'leg_l':
        # 3-bone continuous leg: thigh_l -> knee collar (706..770) -> shin_l -> ankle collar (854..892) -> ankle_l
        for _, y in world_pts:
            yf = float(y)
            if yf <= 706.0:
                out.append([('thigh_l', 1.0)])
            elif yf < 770.0:
                out.append(_blend_pair('thigh_l', 'shin_l', _linramp(706.0, 770.0, yf)))
            elif yf <= 854.0:
                out.append([('shin_l', 1.0)])
            elif yf < 892.0:
                out.append(_blend_pair('shin_l', 'ankle_l', _linramp(854.0, 892.0, yf)))
            else:
                out.append([('ankle_l', 1.0)])
        return out
    if part == 'leg_r':
        # 3-bone continuous leg: thigh_r -> knee collar (726..794) -> shin_r -> ankle collar (870..908) -> ankle_r
        for _, y in world_pts:
            yf = float(y)
            if yf <= 726.0:
                out.append([('thigh_r', 1.0)])
            elif yf < 794.0:
                out.append(_blend_pair('thigh_r', 'shin_r', _linramp(726.0, 794.0, yf)))
            elif yf <= 870.0:
                out.append([('shin_r', 1.0)])
            elif yf < 908.0:
                out.append(_blend_pair('shin_r', 'ankle_r', _linramp(870.0, 908.0, yf)))
            else:
                out.append([('ankle_r', 1.0)])
        return out
    fixed = SKIN[part]
    return [list(fixed) for _ in range(len(world_pts))]
