"""Articulated 27-Bone 2.5D Spine 4.2 Skeleton for ThingsMisprintTypeImp (错印活字偶).

Coordinate system:
  - 1 Spine unit = 1 hero canvas pixel (1024x1024)
  - ORIGIN = (515, 950): torso/feet horizontal midpoint -> Spine x = 0, boot ground plane -> Spine y = 0.
  - At SetupSkins scale 0.295 (front) / 0.278 (rear), renders at ~255px / ~241px tall!

2.5D Articulation & Sub-Part Architecture:
  - `neck` -> `head` -> `optic_eye` (+ `optic_glow`):
      * Separate ribbed hydraulic neck cylinder (`neck_collar`) tucked behind both torso bronze collar and stone head.
      * Heavy stone block head supporting dynamic perspective shear (`shx`/`shy`).
      * Independent peach-triangle `optic_eye` gliding/squinting/widening inside a clean dark-slate visor cavity.
  - `torso` -> `chest_core` (+ `core_glow`):
      * Pale turquoise orb + brass bezel separated from continuous bronze/verdigris drum band for real 2.5D torso-twist parallax!
  - True 2-bone knee-bend corrugated legs (`hip -> knee -> ankle`, rigid brass boots for y >= 856).
  - True 3-segment S-curve corrugated whip arms (`sh -> mid -> cuff -> wrist`) with 2.5D shoulder depth shifts.
  - 3-bone perspective-aligned forehead stamp flip (`stamp_frame -> stamp_flip -> stamp_plate`) with discrete slot `'stamp'`.
"""
from __future__ import annotations

import numpy as np

NAME = 'misprint_type_imp'
ORIGIN = (515, 950)
VIEW = dict(scale=0.32, W=520, H=420, ox=265, oy=365)

# Draw order back -> front (`core_glow` auto-inserted after `chest_core`; `optic_glow` after `optic_eye`)
ORDER = [
    'ground_shadow',
    'leg_far',
    'leg_near',
    'roller_drum',
    'arm_roller',
    'neck_collar',
    'torso',
    'chest_core',
    'head',
    'optic_eye',
    'stamp',
    'arm_stamp',
    'ink_splash_blade',
    'ink_splash_shield',
]

# Multi-attachment slots: slot_name -> [default_attachment, alternate_attachment, ...]
SLOT_ATTACHMENTS = {
    'stamp': ['stamp_blade', 'stamp_shield'],
}

ATTACHMENT_SWAPPED_SLOTS = (
    'stamp',
)

# Restrained additive pulse overlays parented directly to moving `chest_core` & `optic_eye`
GLOW_OF = {
    'core_glow': 'chest_core',
    'optic_glow': 'optic_eye',
}
GLOW_ALPHA = 0.78
GLOW_SCALE = 1.0

ADDITIVE_SLOTS = (
    'core_glow',
    'optic_glow',
)

# Matte woodblock ink splatters hidden in idle and bursting on slam/press/roller/swap
HIDDEN_AT_REST = (
    'ink_splash_blade',
    'ink_splash_shield',
)

SPACING = {
    'ground_shadow': 48,
    'leg_far': 16,
    'leg_near': 16,
    'roller_drum': 24,
    'arm_roller': 16,
    'neck_collar': 20,
    'torso': 24,
    'chest_core': 24,
    'head': 28,
    'optic_eye': 20,
    'stamp_blade': 24,
    'stamp_shield': 24,
    'arm_stamp': 16,
    'core_glow': 26,
    'optic_glow': 24,
    'ink_splash_blade': 36,
    'ink_splash_shield': 36,
}

# 27 Articulated 2.5D Bones in 1024x1024 hero canvas coordinates
BONES = [
    ('root',             None,              ORIGIN),
    ('ground_shadow',    'root',            (515, 950)),
    ('body_root',        'root',            (515, 755)),
    ('hips',             'body_root',       (515, 755)),
    ('torso',            'hips',            (522, 682)),
    ('chest_core',       'torso',           (497, 692)),

    # Hydraulic ribbed neck -> heavy weathered stone head -> expressive optic & revolving forehead stamp
    ('neck',             'torso',           (522, 588)),
    ('head',             'neck',            (522, 558)),
    ('optic_eye',        'head',            (452, 480)),
    ('stamp_frame',      'head',            (485, 229)),
    ('stamp_flip',       'stamp_frame',     (485, 229)),
    ('stamp_plate',      'stamp_flip',      (485, 229)),
    ('ink_splash',       'head',            (485, 229)),

    # True 2-bone knee-bend corrugated legs with flat left-facing brass boots planted on y = 950
    ('leg_far_hip',      'hips',            (432, 785)),
    ('leg_far_knee',     'leg_far_hip',     (431, 826)),
    ('leg_far_ankle',    'leg_far_knee',    (430, 868)),
    ('leg_near_hip',     'hips',            (642, 782)),
    ('leg_near_knee',    'leg_near_hip',    (644, 825)),
    ('leg_near_ankle',   'leg_near_knee',   (646, 868)),

    # Screen-left (far) 3-segment corrugated whip arm + rigid wrist-pivoted ink roller drum
    ('arm_roller_sh',    'torso',           (350, 610)),
    ('arm_roller_mid',   'arm_roller_sh',   (306, 634)),
    ('arm_roller_cuff',  'arm_roller_mid',  (276, 676)),
    ('roller_wrist',     'arm_roller_cuff', (255, 776)),

    # Screen-right (near) 3-segment corrugated whip arm + brass gauntlet + wrist-pivoted hand stamp
    ('arm_stamp_sh',     'torso',           (704, 602)),
    ('arm_stamp_mid',    'arm_stamp_sh',    (748, 626)),
    ('arm_stamp_cuff',   'arm_stamp_mid',   (776, 668)),
    ('arm_stamp_wrist',  'arm_stamp_cuff',  (782, 758)),
]

# Slot primary bone assignment (first tuple's bone name becomes the slot's Spine parent bone)
SKIN = {
    'ground_shadow':     [('ground_shadow', 1.0)],
    'leg_far':           [('leg_far_hip', 0.34), ('leg_far_knee', 0.33), ('leg_far_ankle', 0.33)],
    'leg_near':          [('leg_near_hip', 0.34), ('leg_near_knee', 0.33), ('leg_near_ankle', 0.33)],
    'roller_drum':       [('roller_wrist', 1.0)],
    'arm_roller':        [('arm_roller_sh', 0.33), ('arm_roller_mid', 0.33), ('arm_roller_cuff', 0.34)],
    'neck_collar':       [('neck', 0.6), ('torso', 0.4)],
    'torso':             [('torso', 0.8), ('hips', 0.2)],
    'chest_core':        [('chest_core', 1.0)],
    'head':              [('head', 1.0)],
    'optic_eye':         [('optic_eye', 1.0)],
    'stamp':             [('stamp_plate', 1.0)],
    'arm_stamp':         [('arm_stamp_sh', 0.25), ('arm_stamp_mid', 0.25), ('arm_stamp_cuff', 0.25), ('arm_stamp_wrist', 0.25)],
    'ink_splash_blade':  [('ink_splash', 1.0)],
    'ink_splash_shield': [('ink_splash', 1.0)],
}


def _lin(a: float, b: float, x: float) -> float:
    return max(0.0, min(1.0, (x - a) / max(b - a, 1e-6)))


def _smoothstep(a: float, b: float, x: float) -> float:
    t = _lin(a, b, x)
    return t * t * (3.0 - 2.0 * t)


def _prune(wl: list[tuple[str, float]]) -> list[tuple[str, float]]:
    kept = [(b, w) for b, w in wl if w > 1e-4]
    tot = sum(w for _, w in kept)
    return [(b, w / tot) for b, w in kept]


def weights(part: str, world_pts: np.ndarray) -> list[list[tuple[str, float]]]:
    """Compute smooth, inversion-free linear blend skinning weights in 1024x1024 canvas space."""
    out: list[list[tuple[str, float]]] = []

    if part == 'neck_collar':
        # Wide 120px linear blend across hidden overlap (y=516..636) -> zero inversions even at 30° neck tilt!
        for _, y in world_pts:
            w_to = _lin(516.0, 636.0, float(y))
            out.append(_prune([('neck', 1.0 - w_to), ('torso', w_to)]))
        return out

    if part == 'torso':
        # Keep chest & seamless bronze/verdigris band (y < 744) 100% rigid on `torso`; softly blend pelvis bowl to `hips`
        for _, y in world_pts:
            w_hp = _lin(744.0, 818.0, float(y)) * 0.60
            out.append(_prune([('torso', 1.0 - w_hp), ('hips', w_hp)]))
        return out

    if part == 'leg_far':
        # Non-overlapping 60px linear bands across full corrugated hose (736..796, 796..856); boot (y >= 856) 100% rigid!
        for _, y in world_pts:
            yf = float(y)
            u_k = _lin(736.0, 796.0, yf)
            u_a = _lin(796.0, 856.0, yf)
            w_hip = 1.0 - u_k
            w_ank = u_a
            w_knee = u_k - u_a
            out.append(_prune([('leg_far_hip', w_hip), ('leg_far_knee', w_knee), ('leg_far_ankle', w_ank)]))
        return out

    if part == 'leg_near':
        # Non-overlapping 60px linear bands across full corrugated hose (734..796, 796..856); boot (y >= 856) 100% rigid!
        for _, y in world_pts:
            yf = float(y)
            u_k = _lin(734.0, 796.0, yf)
            u_a = _lin(796.0, 856.0, yf)
            w_hip = 1.0 - u_k
            w_ank = u_a
            w_knee = u_k - u_a
            out.append(_prune([('leg_near_hip', w_hip), ('leg_near_knee', w_knee), ('leg_near_ankle', w_ank)]))
        return out

    if part == 'arm_roller':
        # 3-segment corrugated S-curve whip hose; entire brass gauntlet & mitten (s2 >= 46) 100% rigid on `arm_roller_cuff`!
        for x, y in world_pts:
            xf, yf = float(x), float(y)
            s1 = (xf - 350.0) * (-0.878) + (yf - 610.0) * 0.479
            s2 = (xf - 306.0) * (-0.479) + (yf - 634.0) * 0.878
            u_mid = _lin(-8.0, 50.0, s1)
            u_cuff = _lin(4.0, 48.0, s2)
            w_sh = 1.0 - u_mid
            w_mid = u_mid * (1.0 - u_cuff)
            w_cuff = u_mid * u_cuff
            out.append(_prune([('arm_roller_sh', w_sh), ('arm_roller_mid', w_mid), ('arm_roller_cuff', w_cuff)]))
        return out

    if part == 'arm_stamp':
        # 3-segment corrugated S-curve hose -> rigid brass gauntlet (`arm_stamp_cuff`) -> rigid mitten + hand-stamp (`arm_stamp_wrist`)!
        for x, y in world_pts:
            xf, yf = float(x), float(y)
            s1 = (xf - 704.0) * 0.878 + (yf - 602.0) * 0.479
            s2 = (xf - 748.0) * 0.324 + (yf - 626.0) * 0.946
            u_mid = _lin(-8.0, 50.0, s1)
            u_cuff = _lin(4.0, 50.0, s2)
            # Linear 48px band across lower gauntlet wrist crease -> keeps entire stamp & wooden handle butt inversion-free!
            u_wr = _lin(700.0, 748.0, yf)
            w_sh = 1.0 - u_mid
            w_mid = u_mid * (1.0 - u_cuff)
            w_cuff = u_mid * u_cuff * (1.0 - u_wr)
            w_wr = u_mid * u_cuff * u_wr
            out.append(_prune([
                ('arm_stamp_sh', w_sh),
                ('arm_stamp_mid', w_mid),
                ('arm_stamp_cuff', w_cuff),
                ('arm_stamp_wrist', w_wr),
            ]))
        return out

    if part == 'core_glow':
        return [[('chest_core', 1.0)] for _ in range(len(world_pts))]

    if part == 'optic_glow':
        return [[('optic_eye', 1.0)] for _ in range(len(world_pts))]

    bone = SKIN[part][0][0]
    return [[(bone, 1.0)] for _ in range(len(world_pts))]
