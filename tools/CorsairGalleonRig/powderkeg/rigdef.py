"""Spine 4.2 (4.2.43) skeleton, 2.5D elliptical trolley wheel plane, 4-bone weighted stave-pressure
barrel mesh (`hoop_top`, `hoop_bot`, `stave_bulge_l`, `stave_bulge_r`), 3-bone flexible curved fuse
mesh skinning, and slot order for corsair_powderkeg_bot (火药桶工兵机 — V2 220px Overhaul, facing LEFT).

Source RGBA: 815x874 (content bbox (10,10)..(804,863), span 795x854).
Target height at Godot scale = Vector2(1, 1): ~220.0 px tall (~210x222 px).
Origin (0, 0) at bottom-center skid contact line (407.0, 860.0).
Mandatory tracker bone: `trolley_hook` at exact center of top-left brass zip-line pulley wheel (269.0, 54.0).
"""
from __future__ import annotations

import math
import numpy as np

NAME = 'corsair_powderkeg_bot'
SPINE_VERSION = '4.2.43'

# Bottom-center skid contact line in source 815x874 coords
ORIGIN = (407.0, 860.0)
WORLD_SCALE = 220.0 / 854.0  # 0.25761124 -> ~210x222 px at Godot scale (1, 1)!

COG_C = (488.0, 741.0)
TROLLEY_C = (269.0, 54.0)
EYE_C = (242.4, 303.2)
BARREL_C = (455.0, 435.0)
HOOP_TOP_C = (422.0, 265.0)
HOOP_BOT_C = (478.0, 622.0)
STAVE_L_C = (252.0, 456.0)
STAVE_R_C = (626.0, 404.0)
STEAM_A_C = (468.0, 108.0)
STEAM_B_C = (348.0, 104.0)
DUST_L_C = (240.0, 845.0)
DUST_R_C = (700.0, 852.0)

# Exact fitted quadratic curves along the inner wooden-belly borders of the two dark iron hoops:
# Top hoop lower border y_top_bot(x) and bottom hoop upper border y_bot_top(x) in source px.
_TOP_HOOP_POLY = (-0.000535019, 0.275101057, 289.484351681)
_BOT_HOOP_POLY = (-0.000648551, 0.441946054, 549.095824176)

# Exact 2.5D perspective planes for wobble-free spinning wheels!
BONE_SETUP = {
    'trolley_wheel_plane': (-3.0, 0.84, 1.0, 0.0, 0.0),
    'cogwheel_plane':      (0.0,  1.00, 0.98, 0.0, 0.0),
}

# Rigid iron/metal/carrier bones checked against max|shear| <= 3° AND ZERO cheap jelly sx/sy!
RIGID_BONES = (
    'skid_front',
    'skid_back',
    'barrel_body',
    'hoop_top',
    'hoop_bot',
    'eye_lens',
    'trolley_bracket',
    'trolley_hook_tip',
)

SKID_BONES = ('skid_front', 'skid_back')

# 3-bone curved fuse centerline spline points (source canvas coords, grommet -> tip)
FUSE_SPLINE = np.array([
    [228.0, 152.0],
    [216.0, 124.0],
    [194.0, 97.0],
    [172.0, 88.0],
    [148.0, 96.0],
    [126.0, 122.0],
    [104.0, 139.0],
    [82.0,  140.0],
    [57.0,  131.0],
], dtype=np.float64)

BONES = [
    ('root',                None,                  ORIGIN),
    ('shadow_b',            'root',                (465.0, 852.0)),

    # Skids parented directly to `root` so in grounded clips they have 0.0000px floor drift!
    ('skid_back',           'root',                (684.0, 860.0)),
    ('skid_front',          'root',                (284.0, 850.0)),

    # Hang pivot positioned right at top-left trolley wheel center `trolley_hook`!
    ('hang_pivot',          'root',                TROLLEY_C),
    ('trolley_hook',        'hang_pivot',          TROLLEY_C),  # MANDATORY tracker bone!

    # Heavy walnut barrel body carrier (rigid tilt/translate ONLY — ZERO uniform jelly scale!)
    ('barrel_body',         'hang_pivot',          (472.0, 690.0)),

    # NEW 4-bone weighted stave-pressure barrel structure:
    # Hard unyielding iron hoops (`hoop_top`, `hoop_bot`) + outward-swelling wooden belly staves!
    ('hoop_top',            'barrel_body',         HOOP_TOP_C),
    ('hoop_bot',            'barrel_body',         HOOP_BOT_C),
    ('stave_bulge_l',       'barrel_body',         STAVE_L_C),
    ('stave_bulge_r',       'barrel_body',         STAVE_R_C),

    # Bottom 9-tooth bronze cogwheel (true 360° spinning wheel under bottom hoop; flies & bounces in boom!)
    ('cogwheel_plane',      'hoop_bot',            COG_C),
    ('cogwheel',            'cogwheel_plane',      COG_C),

    # Front optic eye dot mounted directly on `hoop_top` + amber gouache glow
    ('eye_lens',            'hoop_top',            EYE_C),
    ('eye_glow_b',          'eye_lens',            EYE_C),

    # Top-left brass zip-line trolley assembly mounted on barrel lid (`hoop_top`)
    ('trolley_bracket',     'hoop_top',            (282.0, 128.0)),
    ('trolley_wheel_plane', 'trolley_bracket',     TROLLEY_C),
    ('trolley_wheel',       'trolley_wheel_plane', TROLLEY_C),
    ('trolley_hook_tip',    'trolley_bracket',     (302.0, 48.0)),

    # 3-bone flexible weighted curved fuse chain mounted on lid (`hoop_top`) + counter-rotating spark star!
    ('fuse_0',              'hoop_top',            (228.0, 152.0)),
    ('fuse_1',              'fuse_0',              (172.0, 88.0)),
    ('fuse_2',              'fuse_1',              (110.0, 138.0)),
    ('fuse_spark_rays_b',   'fuse_2',              (56.5,  130.0)),
    ('fuse_spark_core_b',   'fuse_2',              (56.5,  130.0)),

    # V3 Upward-curling translucent lid-seam steam wisps rising cleanly from top lid seams!
    ('vfx_crack_steam_a',   'hoop_top',            STEAM_A_C),
    ('vfx_crack_steam_b',   'hoop_top',            STEAM_B_C),

    # NEW Twin floor dust puffs for `zipline_land` touchdown!
    ('vfx_land_dust_l',     'root',                DUST_L_C),
    ('vfx_land_dust_r',     'root',                DUST_R_C),

    # Lineless Mega Crit matte-gouache explosion & zip-line spark VFX
    ('vfx_slide_spark_a',   'trolley_hook',        TROLLEY_C),
    ('vfx_slide_spark_b',   'trolley_hook',        TROLLEY_C),
    ('vfx_boom_fire_a',     'root',                BARREL_C),
    ('vfx_boom_fire_b',     'root',                BARREL_C),
    ('vfx_boom_flash',      'root',                BARREL_C),
    ('vfx_boom_smoke',      'root',                (BARREL_C[0], BARREL_C[1] - 40.0)),
    ('vfx_shard_a',         'root',                (340.0, 390.0)),
    ('vfx_shard_b',         'root',                (570.0, 390.0)),
    ('vfx_shard_c',         'root',                (450.0, 310.0)),
    ('vfx_shard_d',         'root',                (460.0, 520.0)),
]

# Slot draw order (back -> front)
ORDER = [
    'ground_shadow',
    'skid_back',
    'cogwheel',
    'skid_front',
    'land_dust_l',
    'land_dust_r',
    'trolley_hook_tip',
    'trolley_wheel_groove',
    'trolley_wheel',
    'barrel_body',
    'crack_glow',
    'crack_steam_a',
    'crack_steam_b',
    'eye_lens',
    'eye_glow',
    'trolley_bracket',
    'fuse_rope',
    'fuse_spark_rays',
    'fuse_spark_core',
    'slide_spark_a',
    'slide_spark_b',
    'boom_fire_a',
    'boom_smoke_skull',
    'boom_fire_b',
    'boom_flash',
    'stave_shard_d',
    'stave_shard_c',
    'stave_shard_b',
    'stave_shard_a',
]

ADDITIVE_SLOTS = ('crack_glow', 'eye_glow', 'slide_spark_a', 'slide_spark_b')
HIDDEN_AT_REST = (
    'crack_glow', 'eye_glow',
    'crack_steam_a', 'crack_steam_b',
    'land_dust_l', 'land_dust_r',
    'slide_spark_a', 'slide_spark_b',
    'boom_fire_a', 'boom_fire_b', 'boom_flash', 'boom_smoke_skull',
    'stave_shard_a', 'stave_shard_b', 'stave_shard_c', 'stave_shard_d',
)
BODY_SLOTS = (
    'skid_back', 'cogwheel', 'skid_front',
    'trolley_hook_tip', 'trolley_wheel_groove', 'trolley_wheel',
    'barrel_body', 'eye_lens', 'trolley_bracket',
    'fuse_rope', 'fuse_spark_rays', 'fuse_spark_core',
)
FORCE_RGBA_SLOTS = ('ground_shadow', *BODY_SLOTS, *HIDDEN_AT_REST)
EXCLUDE_BOUNDS = set(HIDDEN_AT_REST) | {'ground_shadow'}

SKIN = {
    'ground_shadow':        [('shadow_b', 1.0)],
    'skid_back':            [('skid_back', 1.0)],
    'skid_front':           [('skid_front', 1.0)],
    'cogwheel':             [('cogwheel', 1.0)],
    'barrel_body':          [('barrel_body', 1.0)],  # smoothly weighted across hoop_top/hoop_bot/stave_bulge_l/r!
    'crack_glow':           [('barrel_body', 1.0)],  # IDENTICAL 4-bone stave-pressure weighting!
    'crack_steam_a':        [('vfx_crack_steam_a', 1.0)],
    'crack_steam_b':        [('vfx_crack_steam_b', 1.0)],
    'land_dust_l':          [('vfx_land_dust_l', 1.0)],
    'land_dust_r':          [('vfx_land_dust_r', 1.0)],
    'eye_lens':             [('eye_lens', 1.0)],
    'eye_glow':             [('eye_glow_b', 1.0)],
    'trolley_hook_tip':     [('trolley_hook_tip', 1.0)],
    'trolley_wheel_groove': [('trolley_bracket', 1.0)],
    'trolley_wheel':        [('trolley_wheel', 1.0)],
    'trolley_bracket':      [('trolley_bracket', 1.0)],
    'fuse_rope':            [('fuse_0', 1.0)],       # smoothly weighted across fuse_0, fuse_1, fuse_2!
    'fuse_spark_rays':      [('fuse_spark_rays_b', 1.0)],
    'fuse_spark_core':      [('fuse_spark_core_b', 1.0)],
    'slide_spark_a':        [('vfx_slide_spark_a', 1.0)],
    'slide_spark_b':        [('vfx_slide_spark_b', 1.0)],
    'boom_fire_a':          [('vfx_boom_fire_a', 1.0)],
    'boom_fire_b':          [('vfx_boom_fire_b', 1.0)],
    'boom_flash':           [('vfx_boom_flash', 1.0)],
    'boom_smoke_skull':     [('vfx_boom_smoke', 1.0)],
    'stave_shard_a':        [('vfx_shard_a', 1.0)],
    'stave_shard_b':        [('vfx_shard_b', 1.0)],
    'stave_shard_c':        [('vfx_shard_c', 1.0)],
    'stave_shard_d':        [('vfx_shard_d', 1.0)],
}

SPACING = {
    'fuse_rope': 10,         # dense smooth mesh for 3-bone flexible curved fuse wave
    'barrel_body': 32,       # smooth weighted stave-bulge mesh between rigid iron hoops
    'crack_glow': 30,        # lockstep weighted crack-glow mesh matching barrel_body!
    'cogwheel': 40,
    'trolley_wheel': 26,
    'ground_shadow': 80,
    'boom_flash': 72,
    'boom_fire_a': 72,
    'boom_fire_b': 72,
    'boom_smoke_skull': 72,
}


def _fuse_arc_param(pt: np.ndarray) -> float:
    """Project source-canvas point onto FUSE_SPLINE polyline -> normalized arc length s in [0, 1]."""
    segs = FUSE_SPLINE[1:] - FUSE_SPLINE[:-1]
    lens = np.hypot(segs[:, 0], segs[:, 1])
    cum = np.concatenate([[0.0], np.cumsum(lens)])
    total = float(cum[-1])
    best_d2 = 1e18
    best_s = 0.0
    for i in range(len(segs)):
        l2 = float(lens[i] * lens[i])
        u = float(np.clip(np.dot(pt - FUSE_SPLINE[i], segs[i]) / max(l2, 1e-9), 0.0, 1.0))
        proj = FUSE_SPLINE[i] + u * segs[i]
        d2 = float(np.sum((pt - proj) ** 2))
        if d2 < best_d2:
            best_d2 = d2
            best_s = (float(cum[i]) + u * float(lens[i])) / total
    return best_s


def _smoothstep(edge0: float, edge1: float, x: float) -> float:
    t = float(np.clip((x - edge0) / (edge1 - edge0), 0.0, 1.0))
    return t * t * (3.0 - 2.0 * t)


def _barrel_stave_weights(x: float, y: float) -> list[tuple[str, float]]:
    """Compute exact 4-bone stave-pressure weights (`hoop_top`, `hoop_bot`, `stave_bulge_l`, `stave_bulge_r`).

    - Vertices on/above top iron hoop lower edge -> 100% rigid `hoop_top` (zero iron distortion!).
    - Vertices on/below bottom iron hoop upper edge -> 100% rigid `hoop_bot` (zero iron distortion!).
    - Wooden belly staves strictly between the two hoops swell smoothly outward via `stave_bulge_l/r`!
    """
    a_t, b_t, c_t = _TOP_HOOP_POLY
    a_b, b_b, c_b = _BOT_HOOP_POLY
    xc = float(np.clip(x, 120.0, 775.0))
    y_top = a_t * xc * xc + b_t * xc + c_t + 3.0
    y_bot = a_b * xc * xc + b_b * xc + c_b - 3.0

    if y <= y_top:
        return [('hoop_top', 1.0)]
    if y >= y_bot:
        return [('hoop_bot', 1.0)]

    u = float(np.clip((y - y_top) / max(1.0, y_bot - y_top), 0.0, 1.0))
    # Fuller rounded oak-stave bell curve (zero pointy diamond pinch!) tapering cleanly to 0 at rigid iron hoops
    w_mid = math.sin(math.pi * u) ** 0.85
    w_rem = 1.0 - w_mid
    t_top = 1.0 - _smoothstep(0.0, 1.0, u)
    w_top = w_rem * t_top
    w_bot = w_rem * (1.0 - t_top)

    # Tilted barrel centerline from top-middle (426, 260) to bottom-middle (486, 620)
    x_mid = 426.0 + (y - 260.0) * 0.165
    s_r = _smoothstep(x_mid - 155.0, x_mid + 155.0, x)
    w_l = w_mid * (1.0 - s_r)
    w_r = w_mid * s_r

    wl = [
        (b, w) for b, w in (
            ('hoop_top', w_top),
            ('hoop_bot', w_bot),
            ('stave_bulge_l', w_l),
            ('stave_bulge_r', w_r),
        )
        if w > 1e-4
    ]
    tot = sum(w for _, w in wl)
    return [(b, round(w / tot, 4)) for b, w in wl]


def weights(part_name: str, world_pts: np.ndarray) -> list[list[tuple[str, float]]]:
    if part_name in ('barrel_body', 'crack_glow'):
        return [_barrel_stave_weights(float(p[0]), float(p[1])) for p in world_pts]
    if part_name == 'fuse_rope':
        out = []
        for p in world_pts:
            s = _fuse_arc_param(np.asarray(p, dtype=np.float64))
            if s <= 0.12:
                wl = [('fuse_0', 1.0)]
            elif s < 0.48:
                w1 = _smoothstep(0.12, 0.48, s)
                wl = [('fuse_0', 1.0 - w1), ('fuse_1', w1)]
            elif s < 0.80:
                w2 = _smoothstep(0.48, 0.80, s)
                wl = [('fuse_1', 1.0 - w2), ('fuse_2', w2)]
            else:
                wl = [('fuse_2', 1.0)]
            wl = [(b, round(w, 4)) for b, w in wl if w > 1e-4]
            tot = sum(w for _, w in wl)
            out.append([(b, w / tot) for b, w in wl])
        return out
    entry = SKIN[part_name]
    return [list(entry) for _ in range(len(world_pts))]


def post(P, Wm, f, sk) -> None:
    """1. When `air_skids` is set (zipline_slide / airborne land / attack leap), keep both skids
       rigidly bolted to their `hoop_bot` sockets + optional slipstream kick-back!
       In grounded clips (`idle_loop`, `idle_lit`, `cast`, `hurt`, `power_up`), skids stay untouched
       => strict 0.0000 px floor drift!
    2. When `free_world` is set (flying ballistic bronze `cogwheel_plane` in `attack` & `die`),
       place the bone at exact world-space (wx, wy, w_rot) independent of parent barrel!
    """
    cfg = f.extra.get('air_skids')
    if cfg:
        kick_f = float(cfg.get('kick_front', 0.0))
        kick_b = float(cfg.get('kick_back', 0.0))
        Mb = Wm['hoop_bot']
        bx0, by0 = sk.setup['hoop_bot']
        bar_rot_deg = float(np.degrees(np.arctan2(Mb[1, 0], Mb[0, 0])))
        for sname, sock_src, kick_deg in (
            ('skid_front', (340.0, 760.0), kick_f),
            ('skid_back',  (626.0, 724.0), kick_b),
        ):
            sx0, sy0 = sk.setup[sname]
            sock_x = (sock_src[0] - ORIGIN[0]) * WORLD_SCALE
            sock_y = (ORIGIN[1] - sock_src[1]) * WORLD_SCALE
            lx_s, ly_s = sock_x - bx0, sock_y - by0
            wsx = Mb[0, 0] * lx_s + Mb[0, 1] * ly_s + Mb[0, 2]
            wsy = Mb[1, 0] * lx_s + Mb[1, 1] * ly_s + Mb[1, 2]
            r_tot = bar_rot_deg + kick_deg
            th = np.radians(r_tot)
            ct, st = float(np.cos(th)), float(np.sin(th))
            vx, vy = sx0 - sock_x, sy0 - sock_y
            nx = wsx + ct * vx - st * vy
            ny = wsy + st * vx + ct * vy
            P[sname] = (r_tot, nx - sx0, ny - sy0, 1.0, 1.0, 0.0, 0.0)

    fw = f.extra.get('free_world')
    if fw:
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
