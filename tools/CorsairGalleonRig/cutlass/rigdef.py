"""Spine 4.2 (4.2.43) skeleton, slot draw order, multi-bone cloth skinning & analytic 2-bone IK post()
for corsair_cutlass_bot (弯刀登船机, facing LEFT).

Source canvas: 924 x 864 (visible bbox (10,10)..(913,853) = 904 x 844).
Target Godot scale=(1,1) size: ~286 x 268 px (WORLD_SCALE = 266.0 / 844.0, body ~236 px + top pulley ~30 px).
ORIGIN = (608.0, 851.0): exact bottom-center foot/peg-leg ground plane.
Mandatory tracker bone: `trolley_hook` at exact center of rear-top brass pulley wheel (645.5, 82.0).
"""
from __future__ import annotations

import math
import numpy as np
from rigutil import clamp, lerp, solve_2bone_ik_delta, wrap_deg

NAME = 'corsair_cutlass_bot'
SPINE_VERSION = '4.2.43'
ORIGIN = (608.0, 851.0)
WORLD_SCALE = 266.0 / 844.0   # ~0.315166 -> height ~268 px, width ~286 px at Godot scale=(1,1)
ATLAS_SCALE = 0.80            # Supersampled ~2.54x over display size, auto-fits <= 1024x1024 POT
MAX_ATLAS_SIZE = 1024

# Exact 3/4 foreshortened pulley wheel plane so 360° spin has ZERO coin wobble!
BONE_SETUP = {
    'trolley_wheel_plane': (0.0, 30.0 / 38.0, 1.0, 0.0, 0.0),
}

# Rigid metal plate bones strictly enforced to max|shear| <= 3.0 deg
RIGID_METAL_BONES = (
    'torso_chest', 'pelvis', 'head_cyl', 'pauldron_r',
    'arm_r_upper', 'arm_r_fore', 'cutlass_hand',
    'arm_l_upper', 'arm_l_fore', 'boarding_hook',
    'leg_r_thigh', 'leg_r_shin', 'foot_r',
    'leg_l_thigh', 'peg_leg', 'trolley_rod',
)

# Grounded IK target points in native image coords
ANKLE_R_NATIVE = (458.0, 816.0)
PEG_TIP_NATIVE = (801.0, 849.0)
WHEEL_CENTER_NATIVE = (645.5, 82.0)

# 36-bone articulated hierarchy (parent strictly before child!)
BONES = [
    ('root',                None,                  (608.0, 851.0)),
    ('shadow_b',            'root',                (608.0, 851.0)),
    ('body_root',           'root',                (608.0, 851.0)),

    # Core pelvis & armored verdigris torso
    ('pelvis',              'body_root',           (586.0, 560.0)),
    ('torso_chest',         'pelvis',              (576.0, 518.0)),

    # Rear-top zip-line pulley trolley assembly (`trolley_hook` = exact wheel center!)
    ('trolley_rod',         'torso_chest',         (590.0, 174.0)),
    ('trolley_hook',        'trolley_rod',         WHEEL_CENTER_NATIVE),
    ('trolley_wheel_plane', 'trolley_hook',        WHEEL_CENTER_NATIVE),
    ('trolley_wheel',       'trolley_wheel_plane', WHEEL_CENTER_NATIVE),
    ('trolley_hook_tip',    'trolley_hook',        (667.0, 108.0)),
    ('vfx_spark_a',         'trolley_hook',        (648.0, 52.0)),
    ('vfx_spark_b',         'trolley_hook',        (648.0, 52.0)),

    # Head cylinder + glowing eye + independent tipping tricorne hat
    ('head_cyl',            'torso_chest',         (502.0, 198.0)),
    ('eye_glow_b',          'head_cyl',            (475.2, 138.7)),
    ('hat_tricorne',        'head_cyl',            (494.0, 106.0)),

    # Viewer's RIGHT (rear/robot-left) boarding hook arm
    ('arm_l_upper',         'torso_chest',         (710.0, 282.0)),
    ('arm_l_fore',          'arm_l_upper',         (795.0, 368.0)),
    ('boarding_hook',       'arm_l_fore',          (845.0, 484.0)),

    # Viewer's LEFT (front/robot-right) cutlass arm + ochre shoulder hood cap
    ('pauldron_r',          'torso_chest',         (416.0, 280.0)),
    ('arm_r_upper',         'torso_chest',         (408.0, 312.0)),
    ('arm_r_fore',          'arm_r_upper',         (388.0, 424.0)),
    ('cutlass_hand',        'arm_r_fore',          (314.0, 538.0)),
    ('vfx_guard_glint',     'cutlass_hand',        (205.0, 460.0)),

    # Crimson waist sash + dual 3-bone fluttering tattered cloth meshes!
    ('sash_waist',          'torso_chest',         (576.0, 486.0)),
    ('sash_l_0',            'sash_waist',          (615.0, 514.0)),
    ('sash_l_1',            'sash_l_0',            (616.0, 582.0)),
    ('sash_l_2',            'sash_l_1',            (616.0, 650.0)),
    ('sash_r_0',            'sash_waist',          (640.0, 512.0)),
    ('sash_r_1',            'sash_r_0',            (648.0, 590.0)),
    ('sash_r_2',            'sash_r_1',            (658.0, 668.0)),

    # Legs: tapered verdigris cone leg (R) + brass cuff walnut peg leg (L)
    ('leg_r_thigh',         'pelvis',              (512.0, 558.0)),
    ('leg_r_shin',          'leg_r_thigh',         (464.0, 672.0)),
    ('foot_r',              'leg_r_shin',          ANKLE_R_NATIVE),

    ('leg_l_thigh',         'pelvis',              (674.0, 556.0)),
    ('peg_leg',             'leg_l_thigh',         (735.0, 654.0)),

    # World-space lineless Mega Crit matte-gouache VFX anchors
    ('vfx_slash_a',         'body_root',           (275.0, 415.0)),
    ('vfx_slash_b',         'body_root',           (255.0, 415.0)),
    ('vfx_dust_a',          'root',                (455.0, 846.0)),
    ('vfx_dust_b',          'root',                (750.0, 846.0)),
]

# Slot draw order (back to front — 34 slots)
ORDER = [
    'ground_shadow',
    'trolley_rod',
    'trolley_wheel',
    'trolley_yoke',
    'trolley_hook_tip',
    'slide_spark_b',
    'slide_spark_a',
    'arm_l_upper',
    'arm_l_fore',
    'boarding_hook',
    'pelvis',
    'leg_l_thigh',
    'peg_leg',
    'leg_r_thigh',
    'foot_r',
    'leg_r_shin',
    'torso_chest',
    'head_cyl',
    'eye_dot',
    'eye_glow',
    'collar_front',
    'hat_tricorne',
    'sash_tail_r',
    'sash_tail_l',
    'sash_waist',
    'arm_r_upper',
    'arm_r_fore',
    'cutlass_hand',
    'pauldron_r',
    'dust_puff_a',
    'dust_puff_b',
    'slash_arc_a',
    'slash_arc_b',
    'guard_glint',
]

ADDITIVE_SLOTS = ('eye_glow', 'guard_glint', 'slide_spark_a', 'slide_spark_b')
HIDDEN_AT_REST = (
    'slash_arc_a', 'slash_arc_b', 'guard_glint',
    'slide_spark_a', 'slide_spark_b',
    'dust_puff_a', 'dust_puff_b',
)
FORCE_RGBA_SLOTS = ('eye_dot', 'eye_glow', 'ground_shadow')

# Primary bone assignment per slot
SKIN = {
    'ground_shadow':    [('shadow_b', 1.0)],
    'trolley_rod':      [('trolley_rod', 1.0)],
    'trolley_wheel':    [('trolley_wheel', 1.0)],
    'trolley_yoke':     [('trolley_hook', 1.0)],
    'trolley_hook_tip': [('trolley_hook_tip', 1.0)],
    'slide_spark_a':    [('vfx_spark_a', 1.0)],
    'slide_spark_b':    [('vfx_spark_b', 1.0)],
    'arm_l_upper':      [('arm_l_upper', 1.0)],
    'arm_l_fore':       [('arm_l_fore', 1.0)],
    'boarding_hook':    [('boarding_hook', 1.0)],
    'pelvis':           [('pelvis', 1.0)],
    'leg_l_thigh':      [('leg_l_thigh', 1.0)],
    'peg_leg':          [('peg_leg', 1.0)],
    'leg_r_thigh':      [('leg_r_thigh', 1.0)],
    'foot_r':           [('foot_r', 1.0)],
    'leg_r_shin':       [('leg_r_shin', 1.0)],
    'torso_chest':      [('torso_chest', 1.0)],
    'head_cyl':         [('head_cyl', 1.0)],
    'eye_dot':          [('head_cyl', 1.0)],
    'eye_glow':         [('eye_glow_b', 1.0)],
    'collar_front':     [('torso_chest', 1.0)],
    'hat_tricorne':     [('hat_tricorne', 1.0)],
    'sash_waist':       [('sash_waist', 1.0)],
    'sash_tail_l':      [('sash_l_0', 1.0)],
    'sash_tail_r':      [('sash_r_0', 1.0)],
    'arm_r_upper':      [('arm_r_upper', 1.0)],
    'arm_r_fore':       [('arm_r_fore', 1.0)],
    'cutlass_hand':     [('cutlass_hand', 1.0)],
    'pauldron_r':       [('pauldron_r', 1.0)],
    'dust_puff_a':      [('vfx_dust_a', 1.0)],
    'dust_puff_b':      [('vfx_dust_b', 1.0)],
    'slash_arc_a':      [('vfx_slash_a', 1.0)],
    'slash_arc_b':      [('vfx_slash_b', 1.0)],
    'guard_glint':      [('vfx_guard_glint', 1.0)],
}

# Tight mesh spacing for multi-bone cloth meshes; efficient spacing for rigid plates
SPACING = {
    'sash_tail_l': 14,
    'sash_tail_r': 14,
    'sash_waist':  32,
    'trolley_wheel': 22,
    'cutlass_hand': 48,
    'torso_chest': 48,
    'slash_arc_a': 64,
    'slash_arc_b': 64,
    'ground_shadow': 80,
}


def _chain3_weights(y: float, y0: float, y1: float, y2: float, b0: str, b1: str, b2: str) -> list[tuple[str, float]]:
    """Smooth C1 partition-of-unity weights across a 3-bone dangling cloth strip."""
    if y <= y0 + 8.0:
        return [(b0, 1.0)]
    if y < y1:
        u = clamp((y - (y0 + 8.0)) / max(1.0, (y1 - (y0 + 8.0))))
        w1 = u * u * (3.0 - 2.0 * u) * 0.85
        return [(b0, 1.0 - w1), (b1, w1)]
    if y < y2:
        u = clamp((y - y1) / max(1.0, (y2 - y1)))
        s = u * u * (3.0 - 2.0 * u)
        w0 = (1.0 - s) * 0.15
        w2 = s * 0.88
        w1 = 1.0 - w0 - w2
        wl = [(b0, w0), (b1, w1), (b2, w2)]
        return [(bn, w) for bn, w in wl if w > 1e-4]
    u = clamp((y - y2) / 36.0)
    w2 = lerp(0.88, 1.0, u * u * (3.0 - 2.0 * u))
    w1 = 1.0 - w2
    return [(b1, w1), (b2, w2)] if w1 > 1e-4 else [(b2, 1.0)]


def weights(name: str, world_pts: np.ndarray) -> list[list[tuple[str, float]]]:
    if name == 'sash_tail_l':
        return [_chain3_weights(float(p[1]), 514.0, 582.0, 650.0, 'sash_l_0', 'sash_l_1', 'sash_l_2') for p in world_pts]
    if name == 'sash_tail_r':
        return [_chain3_weights(float(p[1]), 512.0, 590.0, 668.0, 'sash_r_0', 'sash_r_1', 'sash_r_2') for p in world_pts]
    if name == 'sash_waist':
        # Soft belt coupling: bottom edge follows pelvis 25% so waist seam stays plush & organic
        out = []
        for p in world_pts:
            u = clamp((float(p[1]) - 462.0) / 62.0)
            wp = 0.25 * u * u * (3.0 - 2.0 * u)
            out.append([('torso_chest', 1.0 - wp), ('pelvis', wp)] if wp > 1e-4 else [('sash_waist', 1.0)])
        # Keep knot anchored cleanly to sash_waist so dangling tails never offset from knot!
        return [[('sash_waist', 1.0)] for _ in world_pts]
    base = SKIN[name]
    return [list(base) for _ in range(len(world_pts))]


def _to_spine(p: tuple[float, float]) -> tuple[float, float]:
    return ((p[0] - ORIGIN[0]) * WORLD_SCALE, (ORIGIN[1] - p[1]) * WORLD_SCALE)


def post(P, W, f, sk) -> None:
    """Apply exact 2-bone analytic IK stance pinning or exact zip-line trolley_hook pinning."""
    # Optional: pin `trolley_hook` dead-steady on its rest world point during `zipline_slide`!
    if f.extra.get('pin_trolley', False):
        Wt = sk.world(P)
        cur = Wt['trolley_hook'][:2, 2]
        tgt = sk.rest_world['trolley_hook'][:2, 2]
        dx = float(tgt[0] - cur[0])
        dy = float(tgt[1] - cur[1])
        P.add('body_root', x=dx, y=dy)
        return

    pin_r = float(f.extra.get('pin_r', 0.0))
    pin_l = float(f.extra.get('pin_l', 0.0))
    if pin_r <= 1e-5 and pin_l <= 1e-5:
        return

    W_cur = sk.world(P)
    Mp = W_cur['pelvis']
    pel_rot_deg = math.degrees(math.atan2(Mp[1, 0], Mp[0, 0]))

    if pin_r > 1e-5:
        hip_r = (float(W_cur['leg_r_thigh'][0, 2]), float(W_cur['leg_r_thigh'][1, 2]))
        tgt_r_native = f.extra.get('target_r_native', ANKLE_R_NATIVE)
        tgt_r = _to_spine(tgt_r_native)
        hr_s = sk.setup['leg_r_thigh']
        kr_s = sk.setup['leg_r_shin']
        ar_s = sk.setup['foot_r']
        v1 = (kr_s[0] - hr_s[0], kr_s[1] - hr_s[1])
        v2 = (ar_s[0] - kr_s[0], ar_s[1] - kr_s[1])
        bend_r = 1.0 if (v1[0] * v2[1] - v1[1] * v2[0]) >= 0.0 else -1.0
        dr1, dr2 = solve_2bone_ik_delta(hip_r, tgt_r, v1, v2, pel_rot_deg, bend_r)
        dr_foot = wrap_deg(-(pel_rot_deg + dr1 + dr2) + float(f.extra.get('foot_r_rot', 0.0)))
        cur1 = P.get('leg_r_thigh', (0.0,) * 7)[0]
        cur2 = P.get('leg_r_shin', (0.0,) * 7)[0]
        curf = P.get('foot_r', (0.0,) * 7)[0]
        P.set_rot('leg_r_thigh', lerp(cur1, dr1, pin_r))
        P.set_rot('leg_r_shin', lerp(cur2, dr2, pin_r))
        P.set_rot('foot_r', lerp(curf, dr_foot, pin_r))

    if pin_l > 1e-5:
        hip_l = (float(W_cur['leg_l_thigh'][0, 2]), float(W_cur['leg_l_thigh'][1, 2]))
        tgt_l_native = f.extra.get('target_l_native', PEG_TIP_NATIVE)
        tgt_l = _to_spine(tgt_l_native)
        hl_s = sk.setup['leg_l_thigh']
        kl_s = sk.setup['peg_leg']
        pt_s = _to_spine(PEG_TIP_NATIVE)
        v1 = (kl_s[0] - hl_s[0], kl_s[1] - hl_s[1])
        v2 = (pt_s[0] - kl_s[0], pt_s[1] - kl_s[1])
        # Natural knee outward-right bend for viewer's right peg leg
        bend_l = -1.0
        dr1, dr2 = solve_2bone_ik_delta(hip_l, tgt_l, v1, v2, pel_rot_deg, bend_l)
        cur1 = P.get('leg_l_thigh', (0.0,) * 7)[0]
        cur2 = P.get('peg_leg', (0.0,) * 7)[0]
        P.set_rot('leg_l_thigh', lerp(cur1, dr1, pin_l))
        P.set_rot('peg_leg', lerp(cur2, dr2, pin_l))
