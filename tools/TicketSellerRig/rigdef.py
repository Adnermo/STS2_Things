"""Articulated 28-Bone Spine 4.2 Skeleton + 240Hz Spring-Pendulum Physics for ThingsTicketSeller (列车售票员)."""
from __future__ import annotations

import numpy as np

NAME = 'ticket_seller'
ORIGIN = (540, 932)
VIEW = dict(scale=0.36, W=760, H=520, ox=400, oy=440)

ORDER = [
    'ground_shadow',
    'arm_l_upper',
    'arm_l_forearm',
    'hand_bell',
    'reel',
    'reel_knob',
    'ribbon',
    'leg_l',
    'leg_r',
    'neck',
    'torso',
    'head',
    'cap',
    'coin_case',
    'arm_r_upper',
    'arm_r_forearm',
    'bell_wave',
    'ticket_1',
    'ticket_2',
]

GLOW_OF = {
    'eyes_glow': 'head',
    'cap_glow': 'cap',
    'window_glow': 'torso',
}
GLOW_ALPHA = 0.95
GLOW_SCALE = 1.0

ADDITIVE_SLOTS = (
    'eyes_glow',
    'cap_glow',
    'window_glow',
    'bell_wave',
)

HIDDEN_AT_REST = (
    'bell_wave',
    'ticket_1',
    'ticket_2',
)

SPACING = {
    'ground_shadow': 54,
    'arm_l_upper': 22,
    'arm_l_forearm': 22,
    'hand_bell': 22,
    'reel': 22,
    'reel_knob': 14,
    'ribbon': 10,
    'leg_l': 18,
    'leg_r': 18,
    'neck': 20,
    'torso': 28,
    'head': 24,
    'cap': 24,
    'coin_case': 26,
    'arm_r_upper': 22,
    'arm_r_forearm': 22,
    'eyes_glow': 22,
    'cap_glow': 22,
    'window_glow': 26,
    'bell_wave': 28,
    'ticket_1': 26,
    'ticket_2': 26,
}

# 28 Bones in 1024x1024 canvas coordinates (exact measured pivots on ticket_seller_rgba.png)
BONES = [
    ('root',          None,           ORIGIN),
    ('ground_shadow', 'root',         (540, 932)),
    ('body_root',     'root',         (516, 650)),
    ('hips',          'body_root',    (516, 650)),
    ('torso',         'hips',         (520, 628)),

    # Bolted 3/4 ticket-paper reel housing + independent ratcheting brass axle knob!
    ('reel',          'torso',        (730, 186)),
    ('reel_knob',     'reel',         (776, 168)),

    # 4-bone continuous paper ticket ribbon chain (true S-curve bending!)
    ('ribbon_0',      'torso',        (762, 396)),
    ('ribbon_1',      'ribbon_0',     (774, 428)),
    ('ribbon_2',      'ribbon_1',     (786, 464)),
    ('ribbon_3',      'ribbon_2',     (792, 498)),

    # Ribbed neck -> angular bronze head -> removable peaked clerk cap!
    ('neck',          'torso',        (512, 290)),
    ('head',          'neck',         (418, 250)),
    ('cap',           'head',         (406, 178)),

    # Front/Left bell & stamping mallet arm
    ('arm_l_sh',      'torso',        (342, 366)),
    ('arm_l_el',      'arm_l_sh',     (308, 504)),
    ('hand_bell',     'arm_l_el',     (168, 470)),
    ('bell_wave',     'hand_bell',    (118, 354)),

    # Rear/Right arm + heavy riveted fare coin-case pendulum
    ('arm_r_sh',      'torso',        (756, 326)),
    ('arm_r_el',      'arm_r_sh',     (892, 434)),
    ('coin_case',     'arm_r_el',     (862, 628)),

    # Tapered polygonal mechanical legs + independent flat-sole ankles!
    ('thigh_l',       'hips',         (426, 650)),
    ('shin_l',        'thigh_l',      (400, 746)),
    ('ankle_l',       'shin_l',       (426, 854)),
    ('thigh_r',       'hips',         (662, 646)),
    ('shin_r',        'thigh_r',      (650, 754)),
    ('ankle_r',       'shin_r',       (680, 868)),

    # 2 real painted Scrap Tickets printed from belly slot (448, 578)
    ('ticket_1',      'root',         (448, 578)),
    ('ticket_2',      'root',         (448, 578)),
]

# True 240Hz second-order gravity-pendulum & multi-link wave physics chains (V6 Fluid Spec)
CHAINS = {
    'coin_case_pendulum': dict(
        bones=['coin_case'],
        mode='pendulum',
        freq=1.50,
        zeta=0.22,
        gravity_mix=0.90,
        clamp=48.0,
        gain=0.024,
        rgain=0.016,
    ),
    'paper_ribbon': dict(
        bones=['ribbon_0', 'ribbon_1', 'ribbon_2', 'ribbon_3'],
        mode='pendulum',
        freq=2.65,
        zeta=0.22,
        gravity_mix=0.32,
        clamp=30.0,
        gain=0.024,
        rgain=0.016,
        taper=0.08,
    ),
}

SKIN = {
    'ground_shadow': [('ground_shadow', 1.0)],
    'arm_l_upper':   [('arm_l_sh', 1.0)],
    'arm_l_forearm': [('arm_l_el', 1.0)],
    'hand_bell':     [('hand_bell', 1.0)],
    'reel':          [('reel', 1.0)],
    'reel_knob':     [('reel_knob', 1.0)],
    'ribbon':        [('ribbon_0', 1.0)],
    'leg_l':         [('thigh_l', 0.5), ('shin_l', 0.5)],
    'leg_r':         [('thigh_r', 0.5), ('shin_r', 0.5)],
    'neck':          [('neck', 1.0)],
    'torso':         [('torso', 1.0)],
    'head':          [('head', 1.0)],
    'cap':           [('cap', 1.0)],
    'coin_case':     [('coin_case', 1.0)],
    'arm_r_upper':   [('arm_r_sh', 1.0)],
    'arm_r_forearm': [('arm_r_el', 1.0)],
    'bell_wave':     [('bell_wave', 1.0)],
    'ticket_1':      [('ticket_1', 1.0)],
    'ticket_2':      [('ticket_2', 1.0)],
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
        # Solid riveted brass cash-register carapace stays 100% rigid on `torso` (zero box distortion!)
        return [[('torso', 1.0)] for _ in range(len(world_pts))]
    if part == 'ribbon':
        # 4-bone continuous paper strip along measured centerline y: 396 -> 428 -> 464 -> 498 (14px collars)
        for _, y in world_pts:
            yf = float(y)
            if yf <= 421.0:
                out.append([('ribbon_0', 1.0)])
            elif yf < 435.0:
                out.append(_blend_pair('ribbon_0', 'ribbon_1', _smoothstep(421.0, 435.0, yf)))
            elif yf <= 457.0:
                out.append([('ribbon_1', 1.0)])
            elif yf < 471.0:
                out.append(_blend_pair('ribbon_1', 'ribbon_2', _smoothstep(457.0, 471.0, yf)))
            elif yf <= 491.0:
                out.append([('ribbon_2', 1.0)])
            elif yf < 505.0:
                out.append(_blend_pair('ribbon_2', 'ribbon_3', _smoothstep(491.0, 505.0, yf)))
            else:
                out.append([('ribbon_3', 1.0)])
        return out
    if part == 'leg_l':
        # 3-bone continuous leg: thigh_l -> knee collar (702..786) -> shin_l -> ankle collar (828..866) -> ankle_l
        for _, y in world_pts:
            yf = float(y)
            if yf <= 702.0:
                out.append([('thigh_l', 1.0)])
            elif yf < 786.0:
                out.append(_blend_pair('thigh_l', 'shin_l', _linramp(702.0, 786.0, yf)))
            elif yf <= 828.0:
                out.append([('shin_l', 1.0)])
            elif yf < 866.0:
                out.append(_blend_pair('shin_l', 'ankle_l', _linramp(828.0, 866.0, yf)))
            else:
                out.append([('ankle_l', 1.0)])
        return out
    if part == 'leg_r':
        # 3-bone continuous leg: thigh_r -> knee collar (710..792) -> shin_r -> ankle collar (842..880) -> ankle_r
        for _, y in world_pts:
            yf = float(y)
            if yf <= 710.0:
                out.append([('thigh_r', 1.0)])
            elif yf < 792.0:
                out.append(_blend_pair('thigh_r', 'shin_r', _linramp(710.0, 792.0, yf)))
            elif yf <= 842.0:
                out.append([('shin_r', 1.0)])
            elif yf < 880.0:
                out.append(_blend_pair('shin_r', 'ankle_r', _linramp(842.0, 880.0, yf)))
            else:
                out.append([('ankle_r', 1.0)])
        return out
    fixed = SKIN[part]
    return [list(fixed) for _ in range(len(world_pts))]
