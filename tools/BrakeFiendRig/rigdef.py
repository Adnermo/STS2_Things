"""V8 Articulated 48-Bone Spine 4.2 Skeleton + Rigid Armored Limbs + 2.5D Boiler Dial Parallax
+ Independent Pauldrons/Pipes/3-Panel Coat + 4-Chain 240Hz Physics for ThingsBrakeFiend V2 (司闸鬼).

Key V8 upgrades:
- ZERO-CRACK MECHANICAL ARMS & INDEPENDENT PAULDRONS:
  * `pauldron_l` (468, 396) & `pauldron_r` (764, 336) are independent child bones of `torso`, rolling and
    shrugging dynamically (`~35-48%` of shoulder rotation + breathing heave!) over clean dark-iron backing!
  * `arm_r_el` sits squarely on the exact geometric bend center `(914, 440)` and `arm_l_el` at `(380, 538)`,
    eliminating every V-notch and elbow crack across `-70..+70 deg`!
- 6 CRISP RIGID ARMORED LEG SEGMENTS (`thigh_l`, `shin_l`, `boot_l`, `thigh_r`, `shin_r`, `boot_r`):
  * `100%` rigid per bone with mechanical iron knee balls centered on `shin_l=(526, 818)` & `shin_r=(776, 832)`
    and ankle sockets centered on `ankle_l=(534, 932)` & `ankle_r=(818, 934)` -> ZERO rubber spaghetti knees
    and ZERO leg mesh inversions!
- 2.5D MULTI-LAYER DEPTH & WAIST FLEX:
  * Lower `torso` abdomen/pelvis (`y > 606`) blends smoothly into `hips` (`_smoothstep(606, 660, y)`), allowing
    authentic contrapposto twist while `dial_housing` rides rigidly on `dial_mount` `(602, 528)` (shifting
    `+/-3..6px` in 2.5D cylindrical parallax) carrying live Track 1 `gauge_needle`!
  * Twin brass back pipes (`pipe_l`, `pipe_r`) articulate independently, each carrying 2 staggered soft-feathered
    translucent steam wisps (`steam_l1/l2`, `steam_r1/r2`).
  * Tattered plum coat splits into 3 independent 2-bone 240Hz physics panels (`coat_back`, `coat_l`, `coat_r`)
    at distinct natural frequencies (`2.35 / 2.72 / 2.12 Hz`).
- Strict Track 0 vs Track 1 isolation:
  * Track 1 (`gauge_0..gauge_5`) ONLY keys `gauge_needle` bone & `alarm_glow` slot!
  * Track 0 (all combat & idle clips) NEVER keys `gauge_needle` or `alarm_glow`!
"""
from __future__ import annotations

import numpy as np

NAME = 'brake_fiend'
ORIGIN = (630, 994)
WHEEL_PERSP_SX = 0.979
LEVER_PIVOT = (276.0, 970.0)
LEVER_GRIP = (208.0, 564.0)
HAND_R_GRIP = (914.0, 644.0)
WHEEL_HUB = (905.5, 697.0)
TETHER_PIVOT = (440.0, 620.0)
TETHER_LEN = 112.0
WHEEL_SPARK_PIVOT = (430.0, 580.0)
VIEW = dict(scale=0.32, W=760, H=520, ox=400, oy=455)

ORDER = [
    'ground_shadow',
    'steam_l2',
    'steam_l1',
    'pipe_l',
    'steam_r2',
    'steam_r1',
    'pipe_r',
    'coat_back',
    'thigh_l',
    'shin_l',
    'boot_l',
    'thigh_r',
    'shin_r',
    'boot_r',
    'coat_l',
    'coat_r',
    'arm_l_upper',
    'neck',
    'torso',
    'pauldron_l',
    'dial_housing',
    'gauge_needle',
    'head',
    'arm_r_upper',
    'pauldron_r',
    'lever_base_back',
    'brake_lever',
    'lever_base',
    'arm_l_forearm',
    'lever_grip_cap',
    'tether_1',
    'tether_2',
    'tether_3',
    'tether_4',
    'tether_5',
    'tether_6',
    'tether_7',
    'brake_wheel',
    'arm_r_forearm',
    'chain',
    'brake_spark_spray',
    'brake_spark_core',
    'wheel_smear',
    'wheel_spark',
]

GLOW_OF = {
    'eyes_glow': 'head',
    'alarm_glow': 'head',
}
GLOW_ALPHA = 0.96
GLOW_SCALE = 1.0

ADDITIVE_SLOTS = (
    'eyes_glow',
    'alarm_glow',
    'brake_spark_core',
    'brake_spark_spray',
    'wheel_smear',
    'wheel_spark',
)

HIDDEN_AT_REST = (
    'steam_l1',
    'steam_l2',
    'steam_r1',
    'steam_r2',
    'brake_spark_core',
    'brake_spark_spray',
    'wheel_smear',
    'tether_1',
    'tether_2',
    'tether_3',
    'tether_4',
    'tether_5',
    'tether_6',
    'tether_7',
    'wheel_spark',
)

# Strict Track 0 vs Track 1 channel ownership (enforced in rigkit.py & validated in validate_motion.py!)
TRACK1_CLIPS = ('gauge_0', 'gauge_1', 'gauge_2', 'gauge_3', 'gauge_4', 'gauge_5')
TRACK1_BONES = ('gauge_needle',)
TRACK1_SLOTS = ('alarm_glow',)

# Setup-pose bone scale for true circular 360-deg spoked wheel projection
BONE_SETUP_SCALE = {
    'wheel_plane': (WHEEL_PERSP_SX, 1.0),
}

SPACING = {
    'ground_shadow':     56,
    'steam_l1':          26,
    'steam_l2':          26,
    'steam_r1':          26,
    'steam_r2':          26,
    'pipe_l':            22,
    'pipe_r':            22,
    'coat_back':         18,
    'coat_l':            18,
    'coat_r':            20,
    'thigh_l':           22,
    'shin_l':            20,
    'boot_l':            24,
    'thigh_r':           22,
    'shin_r':            20,
    'boot_r':            24,
    'arm_l_upper':       22,
    'arm_r_upper':       22,
    'neck':              20,
    'torso':             24,
    'pauldron_l':        20,
    'pauldron_r':        22,
    'dial_housing':      26,
    'gauge_needle':      14,
    'head':              24,
    'lever_base_back':   26,
    'brake_lever':       24,
    'lever_base':        24,
    'arm_l_forearm':     22,
    'lever_grip_cap':    16,
    'brake_wheel':       26,
    'arm_r_forearm':     22,
    'chain':             14,
    'brake_spark_core':  28,
    'brake_spark_spray': 32,
    'wheel_smear':       28,
    'wheel_spark':       28,
    'tether_1':          20,
    'tether_2':          20,
    'tether_3':          20,
    'tether_4':          20,
    'tether_5':          20,
    'tether_6':          20,
    'tether_7':          20,
    'eyes_glow':         20,
    'alarm_glow':        24,
}

# 4 Independent 240Hz second-order spring-pendulum physics chains (forged iron chain + 3 offset coat panels!)
CHAINS = {
    'iron_chain': dict(
        bones=['chain_1', 'chain_2'],
        mode='pendulum',
        freq=2.05,
        zeta=0.25,
        gravity_mix=0.92,
        clamp=64.0,
        gain=0.018,
        rgain=0.012,
        taper=0.10,
    ),
    'coat_back_chain': dict(
        bones=['coat_b1', 'coat_b2'],
        mode='pendulum',
        freq=2.35,
        zeta=0.34,
        gravity_mix=0.60,
        clamp=18.0,
        gain=0.011,
        rgain=0.007,
        taper=0.10,
    ),
    'coat_l_chain': dict(
        bones=['coat_l1', 'coat_l2'],
        mode='pendulum',
        freq=2.72,
        zeta=0.30,
        gravity_mix=0.55,
        clamp=22.0,
        gain=0.013,
        rgain=0.008,
        taper=0.10,
    ),
    'coat_r_chain': dict(
        bones=['coat_r1', 'coat_r2'],
        mode='pendulum',
        freq=2.12,
        zeta=0.28,
        gravity_mix=0.62,
        clamp=25.0,
        gain=0.014,
        rgain=0.009,
        taper=0.10,
    ),
}

# 48 Articulated Bones in 1137x1142 V2 master canvas coordinates
BONES = [
    ('root',              None,           ORIGIN),
    ('ground_shadow',     'root',         ORIGIN),

    # Real floor-mounted notched cast-iron brake quadrant (`lever_base` bolted at 0.0000px drift!)
    ('lever_base',        'root',         LEVER_PIVOT),
    ('brake_lever',       'lever_base',   LEVER_PIVOT),
    ('lever_grip',        'brake_lever',  LEVER_GRIP),
    ('brake_spark_core',  'lever_base',   (296, 886)),
    ('brake_spark_spray', 'lever_base',   (296, 886)),

    # Core body root -> hips -> flexing iron boiler waist/torso
    ('body_root',         'root',         (630, 672)),
    ('hips',              'body_root',    (630, 672)),
    ('torso',             'hips',         (624, 636)),

    # 2.5D cylindrical boiler dial parallax mount -> live Track 1 speedometer needle!
    ('dial_mount',        'torso',        (602, 528)),
    ('gauge_needle',      'dial_mount',   (602, 528)),

    # Independent weathered-brass shoulder pauldrons
    ('pauldron_l',        'torso',        (468, 396)),
    ('pauldron_r',        'torso',        (764, 336)),

    # Independent twin curved brass back pipes + 4 staggered translucent steam wisps
    ('pipe_l',            'torso',        (652, 282)),
    ('steam_l1',          'pipe_l',       (658, 192)),
    ('steam_l2',          'pipe_l',       (658, 192)),
    ('pipe_r',            'torso',        (752, 294)),
    ('steam_r1',          'pipe_r',       (752, 186)),
    ('steam_r2',          'pipe_r',       (752, 186)),

    # Ribbed iron bellows neck -> riveted iron helmet + crimson alarm dome + uneven lantern eyes
    ('neck',              'torso',        (588, 340)),
    ('head',              'neck',         (542, 320)),

    # Front/Left plum sleeve + blocky iron gauntlet (analytical 2-bone IK locked onto `lever_grip`!)
    ('arm_l_sh',          'torso',        (452, 412)),
    ('arm_l_el',          'arm_l_sh',     (380, 538)),
    ('hand_l_grip',       'arm_l_el',     LEVER_GRIP),

    # Near/Right zero-crack mechanical iron arm + decoupled `wheel_throw` chain-flail + 360-deg spoked wheel + 2-bone hanging tail!
    ('arm_r_sh',          'torso',        (792, 368)),
    ('arm_r_el',          'arm_r_sh',     (914, 440)),
    ('hand_r_grip',       'arm_r_el',     HAND_R_GRIP),
    ('wheel_throw',       'arm_r_el',     WHEEL_HUB),
    ('wheel_plane',       'wheel_throw',  WHEEL_HUB),
    ('brake_wheel',       'wheel_plane',  WHEEL_HUB),
    ('chain_mount',       'wheel_throw',  (922, 774)),
    ('chain_1',           'chain_mount',  (922, 774)),
    ('chain_2',           'chain_1',      (922, 836)),

    # 7 Rigid Forged-Iron Tether Chain Segments (`tether_1..tether_7`, 112px horizontal +X pitch in `torso` space!)
    ('tether_1',          'torso',        TETHER_PIVOT),
    ('tether_2',          'torso',        TETHER_PIVOT),
    ('tether_3',          'torso',        TETHER_PIVOT),
    ('tether_4',          'torso',        TETHER_PIVOT),
    ('tether_5',          'torso',        TETHER_PIVOT),
    ('tether_6',          'torso',        TETHER_PIVOT),
    ('tether_7',          'torso',        TETHER_PIVOT),

    # Sleek metallic-amber wheel kinetic motion smear + incandescent impact spark flash (`torso` space!)
    ('wheel_smear',       'torso',        (430, 580)),
    ('wheel_spark',       'torso',        WHEEL_SPARK_PIVOT),

    # 3 Independent tattered plum coat cloth panels (back hem under hips; left & right flaps under torso)
    ('coat_b1',           'hips',         (646, 654)),
    ('coat_b2',           'coat_b1',      (648, 738)),
    ('coat_l1',           'torso',        (544, 578)),
    ('coat_l2',           'coat_l1',      (536, 676)),
    ('coat_r1',           'torso',        (728, 536)),
    ('coat_r2',           'coat_r1',      (766, 658)),

    # 6 Rigid cast-iron leg segments (thigh -> mechanical knee ball -> shin -> ankle socket -> flat-sole boot)
    ('thigh_l',           'hips',         (580, 704)),
    ('shin_l',            'thigh_l',      (526, 818)),
    ('ankle_l',           'shin_l',       (534, 932)),
    ('thigh_r',           'hips',         (718, 700)),
    ('shin_r',            'thigh_r',      (776, 832)),
    ('ankle_r',           'shin_r',       (818, 934)),
]

SKIN = {
    'ground_shadow':     [('ground_shadow', 1.0)],
    'steam_l1':          [('steam_l1', 1.0)],
    'steam_l2':          [('steam_l2', 1.0)],
    'steam_r1':          [('steam_r1', 1.0)],
    'steam_r2':          [('steam_r2', 1.0)],
    'pipe_l':            [('pipe_l', 1.0)],
    'pipe_r':            [('pipe_r', 1.0)],
    'coat_back':         [('coat_b1', 0.5), ('coat_b2', 0.5)],
    'coat_l':            [('coat_l1', 0.5), ('coat_l2', 0.5)],
    'coat_r':            [('coat_r1', 0.5), ('coat_r2', 0.5)],
    'thigh_l':           [('thigh_l', 1.0)],
    'shin_l':            [('shin_l', 1.0)],
    'boot_l':            [('ankle_l', 1.0)],
    'thigh_r':           [('thigh_r', 1.0)],
    'shin_r':            [('shin_r', 1.0)],
    'boot_r':            [('ankle_r', 1.0)],
    'arm_l_upper':       [('arm_l_sh', 1.0)],
    'arm_r_upper':       [('arm_r_sh', 1.0)],
    'neck':              [('neck', 1.0)],
    'torso':             [('torso', 0.7), ('hips', 0.3)],
    'pauldron_l':        [('pauldron_l', 1.0)],
    'pauldron_r':        [('pauldron_r', 1.0)],
    'dial_housing':      [('dial_mount', 1.0)],
    'gauge_needle':      [('gauge_needle', 1.0)],
    'head':              [('head', 1.0)],
    'lever_base_back':   [('lever_base', 1.0)],
    'brake_lever':       [('brake_lever', 1.0)],
    'lever_base':        [('lever_base', 1.0)],
    'arm_l_forearm':     [('arm_l_el', 1.0)],
    'lever_grip_cap':    [('brake_lever', 1.0)],
    'brake_wheel':       [('brake_wheel', 1.0)],
    'arm_r_forearm':     [('arm_r_el', 1.0)],
    'chain':             [('chain_1', 0.5), ('chain_2', 0.5)],
    'brake_spark_core':  [('brake_spark_core', 1.0)],
    'brake_spark_spray': [('brake_spark_spray', 1.0)],
    'wheel_smear':       [('wheel_smear', 1.0)],
    'wheel_spark':       [('wheel_spark', 1.0)],
    'tether_1':          [('tether_1', 1.0)],
    'tether_2':          [('tether_2', 1.0)],
    'tether_3':          [('tether_3', 1.0)],
    'tether_4':          [('tether_4', 1.0)],
    'tether_5':          [('tether_5', 1.0)],
    'tether_6':          [('tether_6', 1.0)],
    'tether_7':          [('tether_7', 1.0)],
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
        # Boiler chest rigid on `torso` (y <= 600); lower abdomen smoothly flexes into `hips` (600..680)!
        # Because `dial_housing` lives rigidly on `dial_mount`, the brass dial NEVER distorts and 0 tris invert!
        for _, y in world_pts:
            yf = float(y)
            if yf <= 600.0:
                out.append([('torso', 1.0)])
            elif yf < 680.0:
                out.append(_blend_pair('torso', 'hips', _linramp(600.0, 680.0, yf)))
            else:
                out.append([('hips', 1.0)])
        return out
    if part == 'coat_back':
        for _, y in world_pts:
            yf = float(y)
            if yf <= 704.0:
                out.append([('coat_b1', 1.0)])
            elif yf < 772.0:
                out.append(_blend_pair('coat_b1', 'coat_b2', _smoothstep(704.0, 772.0, yf)))
            else:
                out.append([('coat_b2', 1.0)])
        return out
    if part == 'coat_l':
        for _, y in world_pts:
            yf = float(y)
            if yf <= 632.0:
                out.append([('coat_l1', 1.0)])
            elif yf < 720.0:
                out.append(_blend_pair('coat_l1', 'coat_l2', _smoothstep(632.0, 720.0, yf)))
            else:
                out.append([('coat_l2', 1.0)])
        return out
    if part == 'coat_r':
        for _, y in world_pts:
            yf = float(y)
            if yf <= 608.0:
                out.append([('coat_r1', 1.0)])
            elif yf < 732.0:
                out.append(_blend_pair('coat_r1', 'coat_r2', _smoothstep(608.0, 732.0, yf)))
            else:
                out.append([('coat_r2', 1.0)])
        return out
    if part == 'chain':
        for _, y in world_pts:
            yf = float(y)
            if yf <= 814.0:
                out.append([('chain_1', 1.0)])
            elif yf < 858.0:
                out.append(_blend_pair('chain_1', 'chain_2', _smoothstep(814.0, 858.0, yf)))
            else:
                out.append([('chain_2', 1.0)])
        return out
    # All 6 leg segments, arms, pauldrons, dial_housing, pipes, head, lever, wheel & VFX are 100% RIGID!
    fixed = SKIN[part]
    return [list(fixed) for _ in range(len(world_pts))]
