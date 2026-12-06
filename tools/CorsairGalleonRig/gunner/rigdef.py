"""Spine 4.2 (4.2.43) skeleton, slot draw order, 3-bone bandana cloth skinning & pivot post()
for corsair_gunner_bot (火铳炮手机, facing LEFT).

Source canvas: 769 x 822 (visible bbox (10,10)..(758,811) = 749 x 802).
Target Godot scale=(1,1) size: ~218 x 234 px (WORLD_SCALE = 232.0 / 802.0).
ORIGIN = (396.0, 810.0): exact bottom-center tripod foot ground plane.
Mandatory tracker bone: `trolley_hook` at exact center of top brass pulley wheel (438.0, 118.5).
"""
from __future__ import annotations

import math
import numpy as np
from rigutil import clamp, lerp

NAME = 'corsair_gunner_bot'
SPINE_VERSION = '4.2.43'
ORIGIN = (396.0, 810.0)
WORLD_SCALE = 232.0 / 802.0   # ~0.289277 -> height ~234 px, width ~218 px at Godot scale=(1,1)
ATLAS_SCALE = 0.80            # Supersampled ~2.76x over display size, auto-fits <= 1024x1024 POT
MAX_ATLAS_SIZE = 1024

# Exact 3/4 foreshortened pulley wheel plane so 360° spin has ZERO coin wobble!
BONE_SETUP = {
    'trolley_wheel_plane': (0.0, 35.5 / 38.5, 1.0, 0.0, 0.0),
}

# Rigid metal plate bones strictly enforced to max|shear| <= 3.0 deg
RIGID_METAL_BONES = (
    'dome_body', 'blunderbuss_barrel', 'optic_rim',
    'foot_front', 'foot_mid', 'foot_back', 'trolley_mount',
)

WHEEL_CENTER_NATIVE = (438.0, 118.5)
BACK_FOOT_PIVOT_NATIVE = (636.0, 775.0)

# 28-bone articulated hierarchy (parent strictly before child!)
BONES = [
    ('root',                None,                  (396.0, 810.0)),
    ('shadow_b',            'root',                (396.0, 810.0)),

    # Grounded tripod base (frozen at 0.0000px drift in idle_loop!)
    ('tripod_base',         'root',                (396.0, 810.0)),
    ('foot_back',           'tripod_base',         (572.0, 650.0)),
    ('foot_front',          'tripod_base',         (228.0, 650.0)),
    ('foot_mid',            'tripod_base',         (398.0, 666.0)),

    # Squat faceted verdigris-teal dome turret (suspends on top of tripod feet!)
    ('dome_body',           'tripod_base',         (398.0, 626.0)),

    # Headscarf wrap + dual 3-bone fluttering ochre/burgundy striped bandana tails!
    ('bandana_wrap',        'dome_body',           (418.0, 252.0)),
    ('btail_t0',            'bandana_wrap',        (618.0, 304.0)),
    ('btail_t1',            'btail_t0',            (666.0, 286.0)),
    ('btail_t2',            'btail_t1',            (716.0, 264.0)),
    ('btail_b0',            'bandana_wrap',        (618.0, 322.0)),
    ('btail_b1',            'btail_b0',            (666.0, 338.0)),
    ('btail_b2',            'btail_b1',            (718.0, 358.0)),

    # Top zip-line pulley trolley (`trolley_hook` = exact center of `trolley_wheel`!)
    ('trolley_mount',       'dome_body',           (438.0, 174.0)),
    ('trolley_hook',        'trolley_mount',       WHEEL_CENTER_NATIVE),
    ('trolley_wheel_plane', 'trolley_hook',        WHEEL_CENTER_NATIVE),
    ('trolley_wheel',       'trolley_wheel_plane', WHEEL_CENTER_NATIVE),
    ('trolley_hook_tip',    'trolley_hook',        (438.0, 70.0)),
    ('vfx_spark_a',         'trolley_hook',        (438.0, 82.0)),
    ('vfx_spark_b',         'trolley_hook',        (438.0, 82.0)),
    ('vfx_reload_puff',     'dome_body',           (438.0, 172.0)),

    # Offset riveted bronze optic eyepiece + pale-yellow lens glow
    ('optic_rim',           'dome_body',           (274.0, 296.0)),
    ('optic_glow_b',        'optic_rim',           (200.8, 296.2)),

    # Flared ochre-brass blunderbuss cannon barrel + muzzle VFX anchors
    ('blunderbuss_barrel',  'dome_body',           (256.0, 404.0)),
    ('vfx_muzzle_flash',    'blunderbuss_barrel',  (48.0, 404.0)),
    ('vfx_muzzle_ring',     'blunderbuss_barrel',  (18.0, 404.0)),
    ('vfx_pellet_streaks',  'blunderbuss_barrel',  (36.0, 404.0)),
    ('vfx_smoke_a',         'blunderbuss_barrel',  (24.0, 392.0)),
    ('vfx_smoke_b',         'blunderbuss_barrel',  (30.0, 382.0)),

    ('vfx_die_dust',        'root',                (396.0, 796.0)),
]

# Slot draw order (back to front — 25 slots)
ORDER = [
    'ground_shadow',
    'foot_back',
    'foot_front',
    'trolley_mount',
    'trolley_wheel',
    'trolley_yoke',
    'trolley_hook_tip',
    'reload_puff',
    'slide_spark_b',
    'slide_spark_a',
    'bandana_tail_top',
    'bandana_tail_bot',
    'dome_body',
    'foot_mid',
    'bandana_wrap',
    'blunderbuss_barrel',
    'optic_rim',
    'optic_lens',
    'optic_glow',
    'die_dust',
    'muzzle_smoke_b',
    'muzzle_smoke_a',
    'muzzle_ring',
    'pellet_streaks',
    'muzzle_flash',
]

ADDITIVE_SLOTS = ('optic_glow', 'slide_spark_a', 'slide_spark_b')
HIDDEN_AT_REST = (
    'muzzle_flash', 'muzzle_ring', 'pellet_streaks',
    'muzzle_smoke_a', 'muzzle_smoke_b', 'reload_puff',
    'slide_spark_a', 'slide_spark_b', 'die_dust',
)
FORCE_RGBA_SLOTS = ('optic_lens', 'optic_glow', 'ground_shadow')

SKIN = {
    'ground_shadow':      [('shadow_b', 1.0)],
    'foot_back':          [('foot_back', 1.0)],
    'foot_front':         [('foot_front', 1.0)],
    'foot_mid':           [('foot_mid', 1.0)],
    'reload_puff':        [('vfx_reload_puff', 1.0)],
    'trolley_mount':      [('trolley_mount', 1.0)],
    'trolley_wheel':      [('trolley_wheel', 1.0)],
    'trolley_yoke':       [('trolley_hook', 1.0)],
    'trolley_hook_tip':   [('trolley_hook_tip', 1.0)],
    'slide_spark_a':      [('vfx_spark_a', 1.0)],
    'slide_spark_b':      [('vfx_spark_b', 1.0)],
    'bandana_tail_top':   [('btail_t0', 1.0)],
    'bandana_tail_bot':   [('btail_b0', 1.0)],
    'dome_body':          [('dome_body', 1.0)],
    'bandana_wrap':       [('bandana_wrap', 1.0)],
    'blunderbuss_barrel': [('blunderbuss_barrel', 1.0)],
    'optic_rim':          [('optic_rim', 1.0)],
    'optic_lens':         [('optic_rim', 1.0)],
    'optic_glow':         [('optic_glow_b', 1.0)],
    'die_dust':           [('vfx_die_dust', 1.0)],
    'muzzle_smoke_b':     [('vfx_smoke_b', 1.0)],
    'muzzle_smoke_a':     [('vfx_smoke_a', 1.0)],
    'muzzle_ring':        [('vfx_muzzle_ring', 1.0)],
    'pellet_streaks':     [('vfx_pellet_streaks', 1.0)],
    'muzzle_flash':       [('vfx_muzzle_flash', 1.0)],
}

SPACING = {
    'bandana_tail_top': 12,
    'bandana_tail_bot': 12,
    'trolley_wheel':    20,
    'dome_body':        48,
    'bandana_wrap':     42,
    'blunderbuss_barrel': 38,
    'muzzle_flash':     56,
    'pellet_streaks':   56,
    'ground_shadow':    80,
}


def _chain3_x_weights(x: float, x0: float, x1: float, x2: float, b0: str, b1: str, b2: str) -> list[tuple[str, float]]:
    """Smooth C1 partition-of-unity weights across a 3-bone horizontal fluttering cloth tail."""
    if x <= x0 + 6.0:
        return [(b0, 1.0)]
    if x < x1:
        u = clamp((x - (x0 + 6.0)) / max(1.0, (x1 - (x0 + 6.0))))
        w1 = u * u * (3.0 - 2.0 * u) * 0.86
        return [(b0, 1.0 - w1), (b1, w1)]
    if x < x2:
        u = clamp((x - x1) / max(1.0, (x2 - x1)))
        s = u * u * (3.0 - 2.0 * u)
        w0 = (1.0 - s) * 0.14
        w2 = s * 0.88
        w1 = 1.0 - w0 - w2
        return [(bn, w) for bn, w in ((b0, w0), (b1, w1), (b2, w2)) if w > 1e-4]
    u = clamp((x - x2) / 32.0)
    w2 = lerp(0.88, 1.0, u * u * (3.0 - 2.0 * u))
    w1 = 1.0 - w2
    return [(b1, w1), (b2, w2)] if w1 > 1e-4 else [(b2, 1.0)]


def weights(name: str, world_pts: np.ndarray) -> list[list[tuple[str, float]]]:
    if name == 'bandana_tail_top':
        return [_chain3_x_weights(float(p[0]), 618.0, 666.0, 716.0, 'btail_t0', 'btail_t1', 'btail_t2') for p in world_pts]
    if name == 'bandana_tail_bot':
        return [_chain3_x_weights(float(p[0]), 618.0, 666.0, 718.0, 'btail_b0', 'btail_b1', 'btail_b2') for p in world_pts]
    base = SKIN[name]
    return [list(base) for _ in range(len(world_pts))]


def post(P, W, f, sk) -> None:
    """Keep `trolley_hook` locked dead-steady on the cable in `zipline_slide`, or rock cleanly about rear tripod foot."""
    if f.extra.get('pin_trolley', False):
        Wt = sk.world(P)
        cur = Wt['trolley_hook'][:2, 2]
        tgt = sk.rest_world['trolley_hook'][:2, 2]
        P.add('tripod_base', x=float(tgt[0] - cur[0]), y=float(tgt[1] - cur[1]))
        return

    # Optional: rock whole tripod around back foot sole (636, 775) so rear foot stays planted while front foot kicks up!
    rock_deg = float(f.extra.get('rock_back_deg', 0.0))
    if abs(rock_deg) > 1e-5:
        px = (BACK_FOOT_PIVOT_NATIVE[0] - ORIGIN[0]) * WORLD_SCALE
        py = (ORIGIN[1] - BACK_FOOT_PIVOT_NATIVE[1]) * WORLD_SCALE
        rad = math.radians(rock_deg)
        c, s = math.cos(rad), math.sin(rad)
        # Rotate tripod_base (at 0,0) around pivot (px, py)
        dx = px - (c * px - s * py)
        dy = py - (s * px + c * py)
        P.add('tripod_base', r=rock_deg, x=dx, y=dy)
