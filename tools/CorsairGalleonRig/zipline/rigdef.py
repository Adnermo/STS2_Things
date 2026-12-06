"""Spine 4.2 (4.2.43) skeleton, 2.5D elliptical pulley plane, slot order & mesh skinning
for corsair_zipline (滑索锚座 / Zipline Anchor) — V2 Player-Scale Overhaul.

Source RGBA: 718x866 (content bbox (10,10)..(707,855), span 698x846).
Target height at Godot scale = Vector2(1, 1): ~166.0 px tall (~137.0 px wide).
Origin (0, 0) at bottom-center anchor claw floor line (358.5, 855.0).
Mandatory tracker bone: `cable_ring` at exact center of top brass eye-ring hole (374.5, 70.9).
"""
from __future__ import annotations

import numpy as np

NAME = 'corsair_zipline'
SPINE_VERSION = '4.2.43'

# Bottom-center anchor claw floor line in source 718x866 coords
ORIGIN = (358.5, 855.0)
WORLD_SCALE = 166.0 / 846.0  # 0.196217494 -> ~138x167 px at Godot scale (1, 1)!

# Exact eye-ring inner hole center & front pulley wheel center (source coords)
CABLE_RING_SRC = (374.5, 70.9)
PULLEY_C = (481.5, 369.0)

# Exact 2.5D foreshortened elliptical plane for wobble-free 360°/720°+ brass wheel spin!
BONE_SETUP = {
    'pulley_plane': (0.54, 0.734, 1.0, 0.0, 0.0),
}

# Rigid mechanical parts checked against max|shear| <= 3°
RIGID_BONES = (
    'pedestal_body',
    'claw_back_l',
    'claw_back_r',
    'claw_front_l',
    'claw_front_r',
    'eye_ring',
    'signal_bulb',
    'spool_drum',
    'pulley_unit',
)

# Grounded claw bones locked to 0.0000 px floor drift in `idle_loop` & `summon` (and `hurt`)
CLAW_BONES = ('claw_back_l', 'claw_back_r', 'claw_front_l', 'claw_front_r')

BONES = [
    ('root',             None,             ORIGIN),
    ('shadow_b',         'root',           (358.5, 804.0)),

    # 4 bolted anchor claws parented directly to `root` at their exact deck tips -> 0.0000px floor drift!
    ('claw_back_l',      'root',           (53.0,  776.0)),
    ('claw_back_r',      'root',           (481.5, 755.0)),
    ('claw_front_l',     'root',           (200.0, 855.0)),
    ('claw_front_r',     'root',           (676.0, 822.0)),

    # Heavy faceted verdigris pedestal mounted at anchor base center
    ('pedestal_body',    'root',           (356.0, 560.0)),

    # Top brass eye-ring (pivots at collar seat) + MANDATORY tracker bone `cable_ring`
    ('eye_ring',         'pedestal_body',  (372.0, 148.0)),
    ('cable_ring',       'eye_ring',       CABLE_RING_SRC),

    # Top-left warm amber signal beacon + flat gouache polygonal halo
    ('signal_bulb',      'pedestal_body',  (276.0, 166.0)),
    ('signal_glow_b',    'signal_bulb',    (258.0, 134.0)),

    # Right rope spool drum + scrolling diagonal hemp rope bands
    ('spool_drum',       'pedestal_body',  (564.0, 366.0)),
    ('spool_rope_bands', 'spool_drum',     (610.0, 362.0)),

    # Front brass spoke wheel assembly (breaks loose in `die`!)
    ('pulley_unit',      'pedestal_body',  PULLEY_C),
    ('pulley_plane',     'pulley_unit',    PULLEY_C),   # 2.5D elliptical squash plane (BONE_SETUP!)
    ('pulley_spokes',    'pulley_plane',   PULLEY_C),   # spins freely 0..720°+ with zero coin wobble!

    # Lineless Mega Crit matte-gouache VFX
    ('vfx_spark_a',      'cable_ring',     CABLE_RING_SRC),
    ('vfx_spark_b',      'cable_ring',     CABLE_RING_SRC),
    ('vfx_spark_c',      'pulley_unit',    PULLEY_C),
    ('vfx_smoke_a',      'root',           (355.0, 260.0)),
    ('vfx_smoke_b',      'root',           (390.0, 310.0)),
    ('vfx_bolt_a',       'root',           (255.0, 535.0)),
    ('vfx_bolt_b',       'root',           (495.0, 530.0)),
]

# Slot draw order (back -> front)
ORDER = [
    'ground_shadow',
    'claw_back_l',
    'claw_back_r',
    'spool_drum',
    'spool_rope_bands',
    'pedestal_body',
    'claw_front_l',
    'claw_front_r',
    'signal_bulb',
    'eye_ring',
    'pulley_spokes',
    'pulley_rim_outer',
    'signal_glow',
    'bolt_shard_a',
    'bolt_shard_b',
    'smoke_b',
    'smoke_a',
    'spark_a',
    'spark_b',
    'spark_c',
]

ADDITIVE_SLOTS = ('signal_glow', 'spark_a', 'spark_b', 'spark_c')
HIDDEN_AT_REST = ('signal_glow', 'spark_a', 'spark_b', 'spark_c', 'smoke_a', 'smoke_b', 'bolt_shard_a', 'bolt_shard_b')
FORCE_RGBA_SLOTS = ('signal_bulb', 'spool_rope_bands', 'ground_shadow', *HIDDEN_AT_REST)
EXCLUDE_BOUNDS = set(HIDDEN_AT_REST) | {'ground_shadow', 'spool_rope_bands'}

SKIN = {
    'ground_shadow':    [('shadow_b', 1.0)],
    'claw_back_l':      [('claw_back_l', 1.0)],
    'claw_back_r':      [('claw_back_r', 1.0)],
    'claw_front_l':     [('claw_front_l', 1.0)],
    'claw_front_r':     [('claw_front_r', 1.0)],
    'pedestal_body':    [('pedestal_body', 1.0)],
    'eye_ring':         [('eye_ring', 1.0)],
    'signal_bulb':      [('signal_bulb', 1.0)],
    'signal_glow':      [('signal_glow_b', 1.0)],
    'spool_drum':       [('spool_drum', 1.0)],
    'spool_rope_bands': [('spool_rope_bands', 1.0)],
    'pulley_spokes':    [('pulley_spokes', 1.0)],
    'pulley_rim_outer': [('pulley_unit', 1.0)],
    'spark_a':          [('vfx_spark_a', 1.0)],
    'spark_b':          [('vfx_spark_b', 1.0)],
    'spark_c':          [('vfx_spark_c', 1.0)],
    'smoke_a':          [('vfx_smoke_a', 1.0)],
    'smoke_b':          [('vfx_smoke_b', 1.0)],
    'bolt_shard_a':     [('vfx_bolt_a', 1.0)],
    'bolt_shard_b':     [('vfx_bolt_b', 1.0)],
}

SPACING = {
    'pedestal_body': 48,
    'pulley_spokes': 28,
    'pulley_rim_outer': 32,
    'spool_drum': 36,
    'ground_shadow': 80,
}


def weights(part_name: str, world_pts: np.ndarray) -> list[list[tuple[str, float]]]:
    entry = SKIN[part_name]
    return [list(entry) for _ in range(len(world_pts))]


def post(P, Wm, f, sk) -> None:
    """1. Solve exact local transforms for world-space detached parts during `die`
       (flying `eye_ring` and ballistic double-bouncing `pulley_unit`) so they follow
       true world-space gravity arcs independent of `pedestal_body`'s sideways topple!
    2. Solve `socket_claws` during `die` so hinged/wrenched anchor claws track their exact
       `pedestal_body` sockets as the heavy riveted turret pitches & collapses onto the sill
       (ZERO detached floating triangles in mid-air!). Grounded clips stay untouched => 0.0000px drift!
    """
    sc = f.extra.get('socket_claws')
    if sc:
        Mp = Wm['pedestal_body']
        px0, py0 = sk.setup['pedestal_body']
        ped_rot_deg = float(np.degrees(np.arctan2(Mp[1, 0], Mp[0, 0])))
        for cname, cfg in sc.items():
            sock_src, rel_rot_deg, dx_off, dy_off = cfg
            sx0, sy0 = sk.setup[cname]
            sock_x = (float(sock_src[0]) - ORIGIN[0]) * WORLD_SCALE
            sock_y = (ORIGIN[1] - float(sock_src[1])) * WORLD_SCALE
            lx_s, ly_s = sock_x - px0, sock_y - py0
            wsx = Mp[0, 0] * lx_s + Mp[0, 1] * ly_s + Mp[0, 2] + float(dx_off)
            wsy = Mp[1, 0] * lx_s + Mp[1, 1] * ly_s + Mp[1, 2] + float(dy_off)
            r_tot = ped_rot_deg + float(rel_rot_deg)
            th = np.radians(r_tot)
            ct, st = float(np.cos(th)), float(np.sin(th))
            vx, vy = sx0 - sock_x, sy0 - sock_y
            nx = wsx + ct * vx - st * vy
            ny = wsy + st * vx + ct * vy
            P[cname] = (r_tot, nx - sx0, ny - sy0, 1.0, 1.0, 0.0, 0.0)

    fw = f.extra.get('free_world')
    if not fw:
        return
    for bname, (wx, wy, w_rot) in fw.items():
        par = sk.parent[bname]
        lx0, ly0 = sk.local[bname]
        if par is None:
            P[bname] = (float(w_rot), float(wx - lx0), float(wy - ly0), 1.0, 1.0, 0.0, 0.0)
            continue
        Mp = Wm[par]
        Mp_inv = np.linalg.inv(Mp)
        loc = Mp_inv @ np.array([float(wx), float(wy), 1.0], dtype=np.float64)
        p_rot = float(np.degrees(np.arctan2(Mp[1, 0], Mp[0, 0])))
        P[bname] = (float(w_rot) - p_rot, float(loc[0] - lx0), float(loc[1] - ly0), 1.0, 1.0, 0.0, 0.0)
