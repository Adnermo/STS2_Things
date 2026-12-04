"""Rigid Multi-Drum Architectural Spine 4.2 Skeleton for ThingsCrumblingPillar (残破拱柱).

All marble stone sections are 100% rigid single-bone blocks (zero rubbery stretching!)
pivoted cleanly at their physical load-bearing seams so the pillar stands monumentally
solid at rest, fractures & leans precariously LEFT toward the player in `teeter_loop`,
and crashes full-length forward-left onto the player in `collapse`!
"""
from __future__ import annotations

import numpy as np

NAME = 'crumbling_pillar'
ORIGIN = (460, 1138)
VIEW = dict(scale=0.30, W=760, H=520, ox=520, oy=455)

ORDER = [
    'ground_shadow',
    'base_plinth',
    'drum_low',
    'drum_mid_lower',
    'drum_mid_upper',
    'drum_top_capital',
    'crack_glow',
    'rubble_a',
    'rubble_b',
    'rubble_c',
    'dust_puff_1',
    'dust_puff_2',
]

GLOW_OF = {}
GLOW_ALPHA = 0.95
GLOW_SCALE = 1.0

ADDITIVE_SLOTS = (
    'crack_glow',
)

HIDDEN_AT_REST = (
    'crack_glow',
    'rubble_a',
    'rubble_b',
    'rubble_c',
    'dust_puff_1',
    'dust_puff_2',
)

SPACING = {
    'ground_shadow': 48,
    'base_plinth': 36,
    'drum_low': 34,
    'drum_mid_lower': 30,
    'drum_mid_upper': 30,
    'drum_top_capital': 34,
    'crack_glow': 32,
    'rubble_a': 24,
    'rubble_b': 24,
    'rubble_c': 24,
    'dust_puff_1': 36,
    'dust_puff_2': 40,
}

# 12 Bones in 896x1200 canvas coordinates (Y-down -> Spine Y-up via ORIGIN)
BONES = [
    ('root',             None,              ORIGIN),
    ('ground_shadow',    'root',            (460, 1138)),
    # Base plinth anchored to corridor floor
    ('base_plinth',      'root',            (455, 1110)),
    # Lower fluted drum hinges on the left-bottom fulcrum (345, 955) so tipping LEFT rotates naturally!
    ('drum_low',         'base_plinth',     (350, 956)),
    # Right-lower wedge of middle drum stays perched atop drum_low
    ('drum_mid_lower',   'drum_low',        (490, 682)),
    # Left-upper wedge of middle drum pivots at the left-bottom corner of the diagonal fault crack (355, 680)!
    ('drum_mid_upper',   'drum_low',        (355, 680)),
    # Upper fluted drum + sheared Ionic capital hinges on drum_mid_upper at the top horizontal seam (350, 382)!
    ('drum_top_capital', 'drum_mid_upper',  (350, 382)),
    # Warning fault glow rides on drum_mid_upper so it moves directly with the opening crack
    ('crack_glow',       'drum_mid_upper',  (465, 520)),
    # Independent marble rubble chunks & dust clouds anchored to root for free ballistic arcs
    ('rubble_a',         'root',            (440, 560)),
    ('rubble_b',         'root',            (490, 470)),
    ('rubble_c',         'root',            (395, 620)),
    ('dust_puff_1',      'root',            (430, 590)),
    ('dust_puff_2',      'root',            (460, 1060)),
]

SKIN = {
    'ground_shadow':    [('ground_shadow', 1.0)],
    'base_plinth':      [('base_plinth', 1.0)],
    'drum_low':         [('drum_low', 1.0)],
    'drum_mid_lower':   [('drum_mid_lower', 1.0)],
    'drum_mid_upper':   [('drum_mid_upper', 1.0)],
    'drum_top_capital': [('drum_top_capital', 1.0)],
    'crack_glow':       [('crack_glow', 1.0)],
    'rubble_a':         [('rubble_a', 1.0)],
    'rubble_b':         [('rubble_b', 1.0)],
    'rubble_c':         [('rubble_c', 1.0)],
    'dust_puff_1':      [('dust_puff_1', 1.0)],
    'dust_puff_2':      [('dust_puff_2', 1.0)],
}


def weights(part: str, world_pts: np.ndarray):
    bone = SKIN[part][0][0]
    return [[(bone, 1.0)] for _ in range(len(world_pts))]
