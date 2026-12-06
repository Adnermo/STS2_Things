"""Spine 4.2.43 skeleton definition, 3-bone weighted bellows mesh & pendulum hierarchy for corsair_bosun_bot."""
from __future__ import annotations

import math

import numpy as np
from rigutil import world_rot_deg, wrap_deg

NAME = 'corsair_bosun_bot'
SPINE_VERSION = '4.2.43'
MAX_ATLAS_DIM = 1024

# Source RGBA: 501x914, visible solid bbox x=[11,490] (w=480), y=[10,902] (h=893).
# Target at Godot scale=(1,1): ~286 px tall (~156 px wide) — player-scale eccentric naval foghorn quartermaster!
ORIGIN = (340.0, 892.0)
SKEL_SCALE = 286.0 / 893.0  # 0.3202688 -> ~156w x 288h px visible at 1:1 Godot scale

TEX_SCALE_CANDIDATES = [0.94, 0.92, 0.90, 0.88, 0.86, 0.84, 0.80, 0.76, 0.72]
PART_TEX_SCALE = {
    'ground_shadow': 0.60,
    'sound_wave_a': 0.78,
    'sound_wave_b': 0.72,
    'sound_wave_c': 0.68,
    'horn_glow': 0.65,
    'jewel_glow': 0.85,
}

# (bone_name, parent_name, (canvas_x, canvas_y))
BONES = [
    ('root',                 None,                   (340.0, 892.0)),
    ('ground_shadow',        'root',                 (340.0, 892.0)),
    ('land_dust_l',          'root',                 (242.0, 892.0)),
    ('land_dust_r',          'root',                 (426.0, 892.0)),
    # hang_pivot sits at exact center of rear-top brass zip-line pulley wheel (444, 147)!
    ('hang_pivot',           'root',                 (444.0, 147.0)),
    # Twin dark-slate ski skids (pinned 0.0000px drift in idle_loop!)
    ('skids_base',           'hang_pivot',           (340.0, 868.0)),
    ('stalk_leg',            'skids_base',           (362.0, 846.0)),
    ('coat_torso',           'stalk_leg',            (356.0, 650.0)),
    ('whistle_pipes',        'coat_torso',           (434.0, 344.0)),
    ('pipe_steam_a',         'whistle_pipes',        (446.0, 298.0)),
    ('pipe_steam_b',         'whistle_pipes',        (468.0, 326.0)),
    # Viewer's-left articulated iron mallet arm positioned right below brass ship's bell
    ('arm_upper',            'coat_torso',           (274.0, 412.0)),
    ('arm_fore',             'arm_upper',            (254.0, 514.0)),
    ('bell_mallet',          'arm_fore',             (168.0, 608.0)),
    # 3-bone flexible weighted accordion leather neck!
    ('bellows_0',            'coat_torso',           (356.0, 306.0)),
    ('bellows_1',            'bellows_0',            (361.0, 267.0)),
    ('bellows_2',            'bellows_1',            (366.0, 228.0)),
    # Giant octagonal brass-and-slate foghorn head!
    ('horn_head',            'bellows_2',            (352.0, 188.0)),
    ('sound_wave_a',         'horn_head',            (92.0,  168.0)),
    ('sound_wave_b',         'horn_head',            (92.0,  168.0)),
    ('sound_wave_c',         'horn_head',            (92.0,  168.0)),
    # Tiny slate-blue officer cap perched atop foghorn (hops off on loud horn blasts!)
    ('bosun_cap',            'horn_head',            (286.0,  78.0)),
    # Rear-top brass zip-line bracket + spinning pulley wheel + mini-pendulum hook tip
    ('trolley_arm',          'horn_head',            (352.0,  88.0)),
    # MANDATORY tracker bone: exact center of rear-top brass zip-line pulley wheel!
    ('trolley_hook',         'trolley_arm',          (444.0, 147.0)),
    ('trolley_wheel_squash', 'trolley_arm',          (444.0, 147.0)),
    ('trolley_wheel',        'trolley_wheel_squash', (444.0, 147.0)),
    ('trolley_hook_tip',     'trolley_arm',          (476.0, 180.0)),
    ('slide_spark_a',        'trolley_arm',          (460.0, 138.0)),
    ('slide_spark_b',        'trolley_arm',          (466.0, 148.0)),
    # True 2-stage double pendulum brass ship's bell & clapper!
    ('ship_bell',            'horn_head',            (248.0, 224.0)),
    ('bell_clapper',         'ship_bell',            (248.0, 294.0)),
    ('bell_ring_a',          'ship_bell',            (218.0, 298.0)),
    ('bell_ring_b',          'ship_bell',            (278.0, 298.0)),
]

BONE_SETUP = {
    'trolley_wheel_squash': (0.0, 0.90, 1.0, 0.0, 0.0),
}
UNSCALED_LOCAL_ATTS = {'trolley_wheel'}
SPIN_BONES = {'trolley_wheel'}

# Rigid brass/slate plates audited for shear <= 3.0 deg in validate_motion.py
# (bellows_0/1/2 intentionally excluded — they are the flexible leather accordion neck!)
RIGID_PLATE_BONES = {
    'skids_base', 'stalk_leg', 'coat_torso', 'horn_head', 'bosun_cap',
    'ship_bell', 'bell_clapper', 'arm_upper', 'arm_fore', 'bell_mallet', 'whistle_pipes',
}

# Back -> front draw order
ORDER = [
    'ground_shadow',
    'land_dust_l',
    'land_dust_r',
    'pipe_steam_a',
    'pipe_steam_b',
    'whistle_pipes',
    'coat_lining',
    'skids_base',
    'stalk_leg',
    'arm_upper',
    'collar_inner',
    'bellows_neck',
    'coat_torso',
    'trolley_arm_back',
    'trolley_hook_tip',
    'trolley_wheel',
    'trolley_arm',
    'bell_clapper',
    'ship_bell',
    'horn_head',
    'bosun_cap',
    'bell_mallet',
    'arm_fore',
    'bell_ring_a',
    'bell_ring_b',
    'sound_wave_c',
    'sound_wave_b',
    'sound_wave_a',
    'slide_spark_a',
    'slide_spark_b',
]

GLOW_OF = {
    'jewel_glow': 'coat_torso',
    'horn_glow': 'horn_head',
}
GLOW_ALPHA = 0.92

ADDITIVE_SLOTS = {
    'jewel_glow',
    'horn_glow',
    'bell_ring_a',
    'bell_ring_b',
    'slide_spark_a',
    'slide_spark_b',
}

HIDDEN_AT_REST = {
    'sound_wave_a',
    'sound_wave_b',
    'sound_wave_c',
    'bell_ring_a',
    'bell_ring_b',
    'pipe_steam_a',
    'pipe_steam_b',
    'slide_spark_a',
    'slide_spark_b',
    'land_dust_l',
    'land_dust_r',
}

FORCE_RGBA_SLOTS = {'ground_shadow'}

SKIN = {
    'ground_shadow':    [('ground_shadow', 1.0)],
    'land_dust_l':      [('land_dust_l', 1.0)],
    'land_dust_r':      [('land_dust_r', 1.0)],
    'pipe_steam_a':     [('pipe_steam_a', 1.0)],
    'pipe_steam_b':     [('pipe_steam_b', 1.0)],
    'whistle_pipes':    [('whistle_pipes', 1.0)],
    'coat_lining':      [('coat_torso', 1.0)],
    'skids_base':       [('skids_base', 1.0)],
    'stalk_leg':        [('stalk_leg', 1.0)],
    'arm_upper':        [('arm_upper', 1.0)],
    'collar_inner':     [('coat_torso', 1.0)],
    'bellows_neck':     [('bellows_0', 0.34), ('bellows_1', 0.33), ('bellows_2', 0.33)],
    'coat_torso':       [('coat_torso', 1.0)],
    'jewel_glow':       [('coat_torso', 1.0)],
    'trolley_arm_back': [('trolley_arm', 1.0)],
    'trolley_hook_tip': [('trolley_hook_tip', 1.0)],
    'trolley_wheel':    [('trolley_wheel', 1.0)],
    'trolley_arm':      [('trolley_arm', 1.0)],
    'bell_clapper':     [('bell_clapper', 1.0)],
    'ship_bell':        [('ship_bell', 1.0)],
    'horn_head':        [('horn_head', 1.0)],
    'horn_glow':        [('horn_head', 1.0)],
    'bosun_cap':        [('bosun_cap', 1.0)],
    'bell_mallet':      [('bell_mallet', 1.0)],
    'arm_fore':         [('arm_fore', 1.0)],
    'bell_ring_a':      [('bell_ring_a', 1.0)],
    'bell_ring_b':      [('bell_ring_b', 1.0)],
    'sound_wave_a':     [('sound_wave_a', 1.0)],
    'sound_wave_b':     [('sound_wave_b', 1.0)],
    'sound_wave_c':     [('sound_wave_c', 1.0)],
    'slide_spark_a':    [('slide_spark_a', 1.0)],
    'slide_spark_b':    [('slide_spark_b', 1.0)],
}

SPACING = {
    # Fine grid on 3-bone weighted accordion leather neck for silky compression & bending!
    'bellows_neck': 14,
    'horn_head': 76,
    'coat_torso': 76,
    'ground_shadow': 96,
    'sound_wave_a': 64,
    'sound_wave_b': 84,
    'sound_wave_c': 96,
    'trolley_wheel': 32,
}


def weights(slot_name: str, world_pts: np.ndarray) -> list[list[tuple[str, float]]]:
    if slot_name == 'bellows_neck':
        # Smooth C1 quadratic B-spline weights following the exact slant of the leather accordion pleats!
        out = []
        for x, y in world_pts:
            # Pleats tilt gently up-right (~0.18 slope: right side x=410 is ~18px higher than left x=310)
            y_pleat = float(y) + (float(x) - 360.0) * 0.18
            u = float(np.clip((312.0 - y_pleat) / (312.0 - 222.0), 0.0, 1.0))
            w0 = (1.0 - u) * (1.0 - u)
            w1 = 2.0 * u * (1.0 - u)
            w2 = u * u
            wl = [(b, w) for b, w in (('bellows_0', w0), ('bellows_1', w1), ('bellows_2', w2)) if w > 1e-4]
            s = sum(w for _, w in wl)
            out.append([(b, w / s) for b, w in wl])
        return out
    base = SKIN[slot_name]
    return [[(b, float(w)) for b, w in base] for _ in range(len(world_pts))]


def post(P, W, f, sk) -> None:
    """Exact rigid-head shear cancellation over weighted leather bellows + exact 0.0000 px zipline trolley_hook lock!"""
    # 1. Keep horn_head (and all rigid brass/slate children: bosun_cap, ship_bell, trolley_arm, trolley_wheel)
    #    at EXACT 0.0000 deg world shear & 1.0000 isotropic world scale regardless of bellows_0/1/2 bulge & bend!
    if f.extra.get('keep_horn_rigid', True):
        W0 = sk.world(P)
        Mb2 = W0['bellows_2'][:2, :2]
        # Check if bellows_2 linear basis departs from pure orthonormal rotation
        ortho_err = float(np.max(np.abs(Mb2.T @ Mb2 - np.eye(2))))
        if ortho_err > 1e-6:
            hv = P.get('horn_head', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
            theta_deg = world_rot_deg(W0['bellows_2']) + hv[0]
            th = math.radians(theta_deg)
            R_tgt = np.array([[math.cos(th), -math.sin(th)], [math.sin(th), math.cos(th)]], dtype=float)
            L = np.linalg.solve(Mb2, R_tgt)
            sx = float(np.hypot(L[0, 0], L[1, 0]))
            sy = float(np.hypot(L[0, 1], L[1, 1]))
            r_x = math.degrees(math.atan2(L[1, 0], L[0, 0]))
            r_y = math.degrees(math.atan2(L[1, 1], L[0, 1]))
            shy = wrap_deg(r_y - r_x - 90.0)
            P['horn_head'] = (wrap_deg(r_x), hv[1], hv[2], sx, sy, 0.0, shy)

    # 2. In zipline_slide, keep rear brass trolley_arm upright on cable & lock trolley_hook to EXACT 0.0000 px drift!
    ta_wrot = f.extra.get('trolley_arm_world_rot')
    if ta_wrot is not None:
        W1 = sk.world(P)
        parent_rot = world_rot_deg(W1[sk.parent['trolley_arm']])
        cur_ta = P.get('trolley_arm', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
        P['trolley_arm'] = (wrap_deg(float(ta_wrot) - parent_rot), cur_ta[1], cur_ta[2], cur_ta[3], cur_ta[4], cur_ta[5], cur_ta[6])

    if f.extra.get('pin_trolley_hook', False):
        W2 = sk.world(P)
        cur_th = W2['trolley_hook'][:2, 2]
        rest_th = sk.setup['trolley_hook']
        dx_fix = float(rest_th[0] - cur_th[0])
        dy_fix = float(rest_th[1] - cur_th[1])
        hp = P.get('hang_pivot', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
        P['hang_pivot'] = (hp[0], hp[1] + dx_fix, hp[2] + dy_fix, hp[3], hp[4], hp[5], hp[6])
