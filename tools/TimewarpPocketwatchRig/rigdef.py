"""V3 25-Bone Authentic Horological Mechanical Rig Definition for ThingsTimewarpPocketwatch (时间扭曲之怀表).

Built directly on the approved V2 chunky matte-gouache artwork (`source/timewarp_pocketwatch_hero_rgba.png`
& `source/timewarp_pocketwatch_fx_rgba.png`) plus V3 companion matte-gouache `watch_lid_outer` & `second_hand`:
  - Top bow-ring suspension: `body_root -> suspend_pivot` both anchored at `(622.0, 206.0)` so the heavy
    cast-brass `watch_case` hangs & counter-rocks naturally around its top bow ring (Newton's 3rd law!).
  - Exact 3D orthographic hinged hunter lid via `R(+LID_HINGE_DEG + tilt) · diag(1, sy) · R(-LID_HINGE_DEG)`:
      * `lid_hinge_axis -> watch_lid` (open lid, drawn IN FRONT OF `watch_case` & hands!)
      * `lid_outer_axis -> watch_lid_outer` (closed brass dome, hidden at rest, swaps cleanly at edge-on!)
    Strictly positive scale `sy >= 0.08` on every frame -> ZERO negative scales & ZERO triangle inversions!
  - Exact 2-bone additive C# clock-hand contract (`NTimewarpPocketwatchClockSync`):
      * `hour_hand -> hour_hand_fx`     (mesh 100% on `hour_hand_fx`; `hour_hand` has 0 Spine keyframes!)
      * `minute_hand -> minute_hand_fx` (mesh 100% on `minute_hand_fx`; `minute_hand` has 0 Spine keyframes!)
      * `second_hand -> second_hand_fx` (mesh 100% on `second_hand_fx`; `second_hand` has 0 Spine keyframes!)
    C# drives real-time hour/minute/2Hz-second rotations on the parent bones while Spine animates mechanical
    tick impulses, temporal rewinds, and midnight whirls additively on the `*_hand_fx` children!
"""
from __future__ import annotations

import numpy as np

NAME = 'timewarp_pocketwatch'
ORIGIN = (500, 1082)
VIEW = dict(scale=0.36, W=640, H=480, ox=320, oy=440)

# Exact hinge axis angle along painted 3-knuckle barrel (294,390)->(366,300) in Spine Y-up!
LID_HINGE_DEG = 50.5

# Exact back-to-front slot draw order (13 clean modular parts)
# Note: `watch_lid` & `watch_lid_outer` are IN FRONT OF `watch_case` & all 3 hands so the hunter lid
# swings authentically OVER the watch face!
ORDER = [
    'gear_left',
    'gear_right',
    'chain',
    'pendulum',
    'winding_crown',
    'watch_case',
    'hour_hand',
    'minute_hand',
    'second_hand',
    'watch_lid',
    'watch_lid_outer',
    'fx_clock_ripple',
    'fx_time_slash',
]

GLOW_OF: dict[str, str] = {}
GLOW_ALPHA = 0.90
GLOW_SCALE = 0.5

ADDITIVE_SLOTS: set[str] = set()

HIDDEN_AT_REST = (
    'watch_lid_outer',
    'fx_clock_ripple',
    'fx_time_slash',
)

NULL_ATTACHMENT_AT_SETUP: tuple[str, ...] = ()
ATTACHMENT_SWAPPED_SLOTS: tuple[str, ...] = ()

FORCE_RGBA_SLOTS = (
    'watch_lid',
    'watch_lid_outer',
    'fx_clock_ripple',
    'fx_time_slash',
)

CHAINS: dict = {}

SPACING = {
    'gear_left':       36,
    'gear_right':      40,
    'chain':           18,
    'pendulum':        18,
    'winding_crown':   18,
    'watch_case':      36,
    'hour_hand':       18,
    'minute_hand':     18,
    'second_hand':     18,
    'watch_lid':       32,
    'watch_lid_outer': 32,
    'fx_clock_ripple': 32,
    'fx_time_slash':   32,
}

# 25 Bones (1024x1024 hero pixel coords -> Spine Y-up via ORIGIN = (500, 1082))
BONES = [
    ('root',                 None,             ORIGIN),

    # Top Bow-Ring Levitation Anchor & Pendular Counter-Rock Suspension Pivot
    ('body_root',            'root',           (622.0, 206.0)),
    ('suspend_pivot',        'body_root',      (622.0, 206.0)),

    # Rigid Cast-Brass Watch Case Body
    ('watch_case',           'suspend_pivot',  (495.0, 495.5)),

    # Two Complete 360-deg 8-Tooth Bronze Side Cogwheels
    ('gear_left',            'watch_case',     (314.0, 610.0)),
    ('gear_right',           'watch_case',     (754.0, 441.0)),

    # Top Winding Crown Plunger + Arched Bow Hoop (2-Bone Click & Rattle)
    ('crown_root',           'watch_case',     (600.0, 268.0)),
    ('bow_ring',             'crown_root',     (622.0, 206.0)),

    # Hanging Brass Crescent Pendulum (2-Bone Rod + Heavy Crescent Bob Lag)
    ('pendulum_0',           'watch_case',     (486.0, 750.0)),
    ('pendulum_1',           'pendulum_0',     (486.0, 872.0)),

    # Chunky 6-Link Brass Fob Chain (3-Bone Trailing Catenary Whip)
    ('chain_0',              'watch_case',     (654.0, 720.0)),
    ('chain_1',              'chain_0',        (692.0, 840.0)),
    ('chain_2',              'chain_1',        (790.0, 908.0)),

    # 3D Hinged Hunter Lid Pair: R(+LID_HINGE_DEG + tilt) · diag(1, sy) · R(-LID_HINGE_DEG)
    ('lid_hinge_axis',       'watch_case',     (330.0, 338.0)),
    ('watch_lid',            'lid_hinge_axis', (330.0, 338.0)),
    ('lid_outer_axis',       'watch_case',     (330.0, 338.0)),
    ('watch_lid_outer',      'lid_outer_axis', (330.0, 338.0)),

    # 2-Bone Additive Clock-Hand Hierarchy (C# owns parents; Spine animates *_fx children!)
    ('hour_hand',            'watch_case',     (495.0, 495.5)),
    ('hour_hand_fx',         'hour_hand',      (495.0, 495.5)),
    ('minute_hand',          'watch_case',     (495.0, 495.5)),
    ('minute_hand_fx',       'minute_hand',    (495.0, 495.5)),
    ('second_hand',          'watch_case',     (495.0, 495.5)),
    ('second_hand_fx',       'second_hand',    (495.0, 495.5)),

    # Two Painterly Temporal VFX Bones
    ('fx_clock_ripple_bone', 'watch_case',     (495.0, 495.5)),
    ('fx_time_slash_bone',   'root',           (230.0, 520.0)),
]

SKIN = {
    'gear_left':       [('gear_left', (314.0, 610.0), (174.0, 610.0))],
    'gear_right':      [('gear_right', (754.0, 441.0), (938.0, 441.0))],
    'chain':           [
        ('chain_0', (654.0, 720.0), (692.0, 840.0)),
        ('chain_1', (692.0, 840.0), (790.0, 908.0)),
        ('chain_2', (790.0, 908.0), (906.0, 868.0)),
    ],
    'pendulum':        [
        ('pendulum_0', (486.0, 750.0), (486.0, 872.0)),
        ('pendulum_1', (486.0, 872.0), (486.0, 985.0)),
    ],
    'winding_crown':   [
        ('crown_root', (600.0, 268.0), (622.0, 206.0)),
        ('bow_ring',   (622.0, 206.0), (648.0, 76.0)),
    ],
    'watch_case':      [('watch_case', (495.0, 495.5), (538.0, 358.0))],
    'hour_hand':       [('hour_hand_fx', (495.0, 495.5), (526.0, 398.0))],
    'minute_hand':     [('minute_hand_fx', (495.0, 495.5), (538.0, 360.0))],
    'second_hand':     [('second_hand_fx', (495.0, 495.5), (542.0, 348.0))],
    'watch_lid':       [('watch_lid', (330.0, 338.0), (160.0, 210.0))],
    'watch_lid_outer': [('watch_lid_outer', (330.0, 338.0), (495.0, 495.5))],
    'fx_clock_ripple': [('fx_clock_ripple_bone', (495.0, 495.5), (495.0, 265.0))],
    'fx_time_slash':   [('fx_time_slash_bone', (230.0, 520.0), (50.0, 520.0))],
}


def _gauss_norm(values: np.ndarray, centers, sigmas) -> np.ndarray:
    v = np.asarray(values, float)[:, None]
    c = np.asarray(centers, float)[None, :]
    s = np.asarray(sigmas, float)[None, :]
    scaled = ((v - c) / s) ** 2
    scaled -= scaled.min(axis=1, keepdims=True)
    w = np.exp(-scaled)
    return w / np.maximum(w.sum(axis=1, keepdims=True), 1e-300)


def _pack_weights(w_mat: np.ndarray, names: list[str], thresh: float = 0.005) -> list[list[tuple[str, float]]]:
    out = []
    for row in w_mat:
        acc: dict[str, float] = {}
        for i, val in enumerate(row):
            if val > thresh:
                acc[names[i]] = acc.get(names[i], 0.0) + float(val)
        if not acc:
            bi = int(np.argmax(row))
            acc[names[bi]] = 1.0
        tot = sum(acc.values())
        out.append([(k, val / tot) for k, val in acc.items()])
    return out


def _blend_1d(values: np.ndarray, centers, sigmas, names) -> list[list[tuple[str, float]]]:
    return _pack_weights(_gauss_norm(values, centers, sigmas), list(names))


def weights(name: str, points) -> list[list[tuple[str, float]]]:
    pts = np.asarray(points, float)
    px, py = pts[:, 0], pts[:, 1]

    rigid_map = {
        'gear_left':       'gear_left',
        'gear_right':      'gear_right',
        'watch_case':      'watch_case',
        'hour_hand':       'hour_hand_fx',
        'minute_hand':     'minute_hand_fx',
        'second_hand':     'second_hand_fx',
        'watch_lid':       'watch_lid',
        'watch_lid_outer': 'watch_lid_outer',
        'fx_clock_ripple': 'fx_clock_ripple_bone',
        'fx_time_slash':   'fx_time_slash_bone',
    }
    if name in rigid_map:
        b = rigid_map[name]
        return [[(b, 1.0)] for _ in range(len(pts))]

    # 2-Bone Winding Crown: stem + chunky brass knob (`crown_root`) -> arched bow hoop (`bow_ring`)
    if name == 'winding_crown':
        s = (px - 600.0) * 0.31 + (268.0 - py) * 0.95
        return _blend_1d(s, centers=[16.0, 128.0], sigmas=[56.0, 62.0], names=['crown_root', 'bow_ring'])

    # 2-Bone Hanging Crescent Pendulum: stiff brass rod (`pendulum_0`) -> crescent bob (`pendulum_1`)
    if name == 'pendulum':
        return _blend_1d(py, centers=[788.0, 918.0], sigmas=[60.0, 64.0], names=['pendulum_0', 'pendulum_1'])

    # 3-Bone Chunky 6-Link Fob Chain: branch-cut-free C-infinity polar-arc parameterization around (840, 640)
    if name == 'chain':
        theta = np.degrees(np.arctan2(py - 640.0, px - 840.0)) % 360.0
        return _blend_1d(theta, centers=[152.0, 122.0, 86.0], sigmas=[34.0, 34.0, 36.0], names=['chain_0', 'chain_1', 'chain_2'])

    raise KeyError(f'Unknown TimewarpPocketwatch V3 part {name}')
