"""Spine 4.2.43 skeleton definition, mesh weights & 2-bone IK post-solver for corsair_bulwark_bot."""
from __future__ import annotations

import numpy as np
from rigutil import solve_2bone_ik, solve_point_at, world_rot_deg, wrap_deg

NAME = 'corsair_bulwark_bot'
SPINE_VERSION = '4.2.43'
MAX_ATLAS_DIM = 1024

# Source RGBA: 829x883, visible solid bbox x=[11,818] (w=808), y=[10,872] (h=863).
# Target at Godot scale=(1,1): ~284 px tall (~268 px wide), body ~260 px + top pulley ~24 px (player-scale sentinel!).
ORIGIN = (415.0, 860.0)
SKEL_SCALE = 284.0 / 863.0  # 0.3290846 -> ~268w x 287h px at 1:1 Godot scale

TEX_SCALE_CANDIDATES = [0.70, 0.68, 0.64, 0.60, 0.56, 0.52, 0.48, 0.44, 0.40]
PART_TEX_SCALE = {
    'ground_shadow': 0.55,
    'ward_ring': 0.72,
    'shield_bash_wave': 0.72,
    'porthole_glow': 0.70,
    'visor_glow': 0.85,
}

# (bone_name, parent_name, (canvas_x, canvas_y))
BONES = [
    ('root',                 None,                   (415.0, 860.0)),
    ('ground_shadow',        'root',                 (415.0, 860.0)),
    ('land_dust_l',          'root',                 (95.0,  860.0)),
    ('land_dust_r',          'root',                 (340.0, 860.0)),
    # hang_pivot sits at exact center of top diving-bell brass pulley wheel (480, 38)!
    ('hang_pivot',           'root',                 (480.0,  38.0)),
    ('pelvis',               'hang_pivot',           (526.0, 574.0)),
    # Viewer's-left (front) leg
    ('leg_r_thigh',          'pelvis',               (442.0, 576.0)),
    ('leg_r_shin',           'leg_r_thigh',          (402.0, 686.0)),
    ('boot_r',               'leg_r_shin',           (404.0, 822.0)),
    # Viewer's-right (rear) leg
    ('leg_l_thigh',          'pelvis',               (578.0, 578.0)),
    ('leg_l_shin',           'leg_l_thigh',          (690.0, 672.0)),
    ('boot_l',               'leg_l_shin',           (740.0, 822.0)),
    # Upper body & diving bell head + top brass zip-line trolley
    ('torso_prism',          'pelvis',               (522.0, 540.0)),
    ('pauldron_l',           'torso_prism',          (644.0, 266.0)),
    ('arm_r_shield',         'torso_prism',          (374.0, 344.0)),
    ('head_dome',            'torso_prism',          (468.0, 202.0)),
    ('trolley_bracket',      'head_dome',            (474.0,  96.0)),
    # MANDATORY tracker bone: exact center of top diving-bell brass pulley wheel!
    ('trolley_hook',         'trolley_bracket',      (480.0,  38.0)),
    ('trolley_wheel_squash', 'trolley_bracket',      (480.0,  38.0)),
    ('trolley_wheel',        'trolley_wheel_squash', (480.0,  38.0)),
    ('slide_spark_a',        'trolley_bracket',      (494.0,  34.0)),
    ('slide_spark_b',        'trolley_bracket',      (500.0,  42.0)),
    # Rear connected iron arm holding chunky brass mallet (solidly connected elbow!)
    ('arm_l_upper',          'torso_prism',          (672.0, 286.0)),
    ('arm_l_fore',           'arm_l_upper',          (754.0, 390.0)),
    ('brass_mallet',         'arm_l_fore',           (758.0, 550.0)),
    # Tall oak tower shield grounded at bottom rim (205, 860)
    ('shield_pivot',         'hang_pivot',           (205.0, 860.0)),
    ('oak_shield',           'shield_pivot',         (205.0, 480.0)),
    ('ward_ring',            'oak_shield',           (142.0, 453.0)),
    ('clang_sparks_a',       'oak_shield',           (204.0, 453.0)),
    ('clang_sparks_b',       'oak_shield',           (204.0, 453.0)),
    ('shield_bash_wave',     'oak_shield',           (22.0,  495.0)),
]

# True 3/4 perspective squash on spinning circular brass sheave
BONE_SETUP = {
    'trolley_wheel_squash': (0.0, 0.78, 1.0, 0.0, 0.0),
}
UNSCALED_LOCAL_ATTS = {'trolley_wheel'}
SPIN_BONES = {'trolley_wheel'}

# Rigid metal/oak plates audited for shear <= 2.5 deg in validate_motion.py
RIGID_PLATE_BONES = {
    'pelvis', 'torso_prism', 'pauldron_l', 'head_dome', 'oak_shield',
    'arm_l_upper', 'arm_l_fore', 'brass_mallet',
    'leg_r_thigh', 'leg_r_shin', 'boot_r',
    'leg_l_thigh', 'leg_l_shin', 'boot_l',
}

# Back -> front draw order
ORDER = [
    'ground_shadow',
    'land_dust_l',
    'land_dust_r',
    'leg_l_thigh',
    'leg_l_shin',
    'boot_l',
    'leg_r_thigh',
    'leg_r_shin',
    'boot_r',
    'pelvis',
    'arm_r_shield',
    'torso_prism',
    'trolley_bracket_back',
    'trolley_wheel',
    'trolley_bracket',
    'head_dome',
    'oak_shield',
    'arm_l_upper',
    'pauldron_l',
    'arm_l_fore',
    'brass_mallet',
    'arm_l_fingers',
    'ward_ring',
    'shield_bash_wave',
    'clang_sparks_a',
    'clang_sparks_b',
    'slide_spark_a',
    'slide_spark_b',
]

GLOW_OF = {
    'visor_glow': 'head_dome',
    'porthole_glow': 'oak_shield',
}
GLOW_ALPHA = 0.92

ADDITIVE_SLOTS = {
    'visor_glow',
    'porthole_glow',
    'clang_sparks_a',
    'clang_sparks_b',
    'slide_spark_a',
    'slide_spark_b',
}

HIDDEN_AT_REST = {
    'ward_ring',
    'shield_bash_wave',
    'clang_sparks_a',
    'clang_sparks_b',
    'slide_spark_a',
    'slide_spark_b',
    'land_dust_l',
    'land_dust_r',
}

FORCE_RGBA_SLOTS = {'ground_shadow'}

SKIN = {
    'ground_shadow':        [('ground_shadow', 1.0)],
    'land_dust_l':          [('land_dust_l', 1.0)],
    'land_dust_r':          [('land_dust_r', 1.0)],
    'leg_l_thigh':          [('leg_l_thigh', 1.0)],
    'leg_l_shin':           [('leg_l_shin', 1.0)],
    'boot_l':               [('boot_l', 1.0)],
    'leg_r_thigh':          [('leg_r_thigh', 1.0)],
    'leg_r_shin':           [('leg_r_shin', 1.0)],
    'boot_r':               [('boot_r', 1.0)],
    'pelvis':               [('pelvis', 1.0)],
    'arm_r_shield':         [('arm_r_shield', 1.0)],
    'torso_prism':          [('torso_prism', 1.0)],
    'pauldron_l':           [('pauldron_l', 1.0)],
    'trolley_bracket_back': [('trolley_bracket', 1.0)],
    'trolley_wheel':        [('trolley_wheel', 1.0)],
    'trolley_bracket':      [('trolley_bracket', 1.0)],
    'head_dome':            [('head_dome', 1.0)],
    'visor_glow':           [('head_dome', 1.0)],
    'oak_shield':           [('oak_shield', 1.0)],
    'porthole_glow':        [('oak_shield', 1.0)],
    'arm_l_upper':          [('arm_l_upper', 1.0)],
    'arm_l_fore':           [('arm_l_fore', 1.0)],
    'brass_mallet':         [('brass_mallet', 1.0)],
    'arm_l_fingers':        [('arm_l_fore', 1.0)],
    'ward_ring':            [('ward_ring', 1.0)],
    'shield_bash_wave':     [('shield_bash_wave', 1.0)],
    'clang_sparks_a':       [('clang_sparks_a', 1.0)],
    'clang_sparks_b':       [('clang_sparks_b', 1.0)],
    'slide_spark_a':        [('slide_spark_a', 1.0)],
    'slide_spark_b':        [('slide_spark_b', 1.0)],
}

SPACING = {
    'oak_shield': 96,
    'torso_prism': 80,
    'ground_shadow': 140,
    'ward_ring': 96,
    'shield_bash_wave': 96,
    'trolley_wheel': 32,
    'head_dome': 48,
    'brass_mallet': 64,
}


def weights(slot_name: str, world_pts: np.ndarray) -> list[list[tuple[str, float]]]:
    base = SKIN[slot_name]
    return [[(b, float(w)) for b, w in base] for _ in range(len(world_pts))]


# Key canvas reference points converted to Spine Y-up world pixels
SHIELD_GRIP_CANVAS = (242.0, 410.0)


def post(P, W, f, sk) -> None:
    """Exact zipline trolley_hook pinning + analytical 2-bone leg IK + shield-supporting arm auto-tracking."""
    # 0. In zipline_slide, keep brass trolley bracket upright on cable & lock trolley_hook world pos to 0.0000 px drift!
    tb_wrot = f.extra.get('trolley_bracket_world_rot')
    if tb_wrot is not None:
        W0 = sk.world(P)
        parent_rot = world_rot_deg(W0[sk.parent['trolley_bracket']])
        cur_tb = P.get('trolley_bracket', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
        P['trolley_bracket'] = (wrap_deg(float(tb_wrot) - parent_rot), cur_tb[1], cur_tb[2], cur_tb[3], cur_tb[4], cur_tb[5], cur_tb[6])

    if f.extra.get('pin_trolley_hook', False):
        W1 = sk.world(P)
        cur_th = W1['trolley_hook'][:2, 2]
        rest_th = sk.setup['trolley_hook']
        dx_fix = float(rest_th[0] - cur_th[0])
        dy_fix = float(rest_th[1] - cur_th[1])
        hp = P.get('hang_pivot', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
        P['hang_pivot'] = (hp[0], hp[1] + dx_fix, hp[2] + dy_fix, hp[3], hp[4], hp[5], hp[6])

    # 1. Exact 2-bone leg IK when ankles are pinned/stepping on deck
    ik_r = f.extra.get('ik_r')  # (target_world_xy, boot_world_rot, blend)
    if ik_r is not None:
        tgt, brot, bl = ik_r
        solve_2bone_ik(sk, P, 'leg_r_thigh', 'leg_r_shin', 'boot_r', tgt, brot, bl)
    ik_l = f.extra.get('ik_l')
    if ik_l is not None:
        tgt, brot, bl = ik_l
        solve_2bone_ik(sk, P, 'leg_l_thigh', 'leg_l_shin', 'boot_l', tgt, brot, bl)

    # 2. Keep left supporting iron arm (arm_r_shield) mechanically pointed at shield inner handle grip!
    if f.extra.get('track_shield_arm', True):
        W2 = sk.world(P)
        Ms = W2['oak_shield']
        os0 = sk.setup['oak_shield']
        gx0 = (SHIELD_GRIP_CANVAS[0] - ORIGIN[0]) * SKEL_SCALE
        gy0 = (ORIGIN[1] - SHIELD_GRIP_CANVAS[1]) * SKEL_SCALE
        lx, ly = gx0 - os0[0], gy0 - os0[1]
        tx = float(Ms[0, 0] * lx + Ms[0, 1] * ly + Ms[0, 2])
        ty = float(Ms[1, 0] * lx + Ms[1, 1] * ly + Ms[1, 2])
        solve_point_at(sk, P, 'arm_r_shield', (gx0, gy0), (tx, ty), stretch_x=True, max_stretch=0.18)
