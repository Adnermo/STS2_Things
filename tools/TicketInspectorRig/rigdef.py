"""Articulated 27-Bone Spine 4.2 Skeleton + 240Hz Gravity-Pendulum Physics for V2-B ThingsTicketInspector (列车检票员)."""
from __future__ import annotations

import numpy as np

NAME = 'ticket_inspector'
ORIGIN = (635, 956)
VIEW = dict(scale=0.35, W=760, H=520, ox=400, oy=440)

ORDER = [
    'ground_shadow',
    'arm_l_upper',
    'arm_l_forearm',
    'pincer_jaw_top',
    'pincer_jaw_bot',
    'leg_l',
    'leg_r',
    'neck',
    'torso',
    'head',
    'cap',
    'arm_r_upper',
    'lantern',
    'arm_r_forearm',
    'scan_beam',
    'punch_spark',
    'ticket_1',
    'ticket_2',
    'ticket_3',
]

GLOW_OF = {
    'visor_glow': 'head',
    'cap_glow': 'cap',
    'meter_glow': 'torso',
    'lantern_glow': 'lantern',
}
GLOW_ALPHA = 0.95
GLOW_SCALE = 1.0

ADDITIVE_SLOTS = (
    'visor_glow',
    'cap_glow',
    'meter_glow',
    'lantern_glow',
    'scan_beam',
    'punch_spark',
)

HIDDEN_AT_REST = (
    'scan_beam',
    'punch_spark',
    'ticket_1',
    'ticket_2',
    'ticket_3',
)

SPACING = {
    'ground_shadow': 54,
    'arm_l_upper': 22,
    'arm_l_forearm': 18,
    'pincer_jaw_top': 22,
    'pincer_jaw_bot': 22,
    'leg_l': 18,
    'leg_r': 18,
    'neck': 20,
    'torso': 28,
    'head': 24,
    'cap': 24,
    'arm_r_upper': 22,
    'lantern': 24,
    'arm_r_forearm': 22,
    'visor_glow': 24,
    'cap_glow': 24,
    'meter_glow': 26,
    'lantern_glow': 26,
    'scan_beam': 36,
    'punch_spark': 28,
    'ticket_1': 26,
    'ticket_2': 26,
    'ticket_3': 26,
}

# True 240Hz second-order gravity-pendulum physics for hanging brass inspection lantern
CHAINS = {
    'lantern_pendulum': dict(
        bones=['lantern'],
        mode='pendulum',
        freq=1.55,
        zeta=0.21,
        gravity_mix=0.92,
        clamp=52.0,
        gain=0.024,
        rgain=0.016,
    ),
}

# Articulated Bones in 1024x1024 canvas coordinates (measured joints from ticket_inspector_v2b_rgba.png)
BONES = [
    ('root',           None,            ORIGIN),
    ('ground_shadow',  'root',          (635, 956)),
    ('body_root',      'root',          (640, 566)),
    ('hips',           'body_root',     (640, 566)),
    ('torso',          'hips',          (618, 466)),

    # Articulated ribbed neck -> bronze visor head -> removable peaked conductor cap
    ('neck',           'torso',         (552, 260)),
    ('head',           'neck',          (454, 212)),
    ('cap',            'head',          (424, 152)),
    ('scan_beam',      'head',          (342, 212)),

    # Front/Left ticket-puncher pincer arm (shoulder -> elbow -> pincer_wrist -> split top/bot jaws + crescent slash)
    ('arm_l_sh',       'torso',         (452, 376)),
    ('arm_l_el',       'arm_l_sh',      (424, 526)),
    ('pincer_wrist',   'arm_l_el',      (262, 694)),
    ('pincer_jaw_top', 'pincer_wrist',  (236, 720)),
    ('pincer_jaw_bot', 'pincer_wrist',  (236, 720)),
    ('punch_spark',    'pincer_wrist',  (138, 768)),

    # Rear/Right slender iron arm & physics-driven brass inspection lantern pendulum
    ('arm_r_sh',       'torso',         (706, 272)),
    ('arm_r_el',       'arm_r_sh',      (860, 358)),
    ('lantern',        'arm_r_el',      (886, 566)),

    # Tapered mechanical legs with dedicated boot-cuff ankles (hip -> knee -> ankle!)
    ('thigh_l',        'hips',          (576, 578)),
    ('shin_l',         'thigh_l',       (484, 734)),
    ('ankle_l',        'shin_l',        (524, 862)),
    ('thigh_r',        'hips',          (710, 578)),
    ('shin_r',         'thigh_r',       (742, 738)),
    ('ankle_r',        'shin_r',        (784, 884)),

    # 3 flying Scrap Tickets launched from belly dispenser slot (606, 478)
    ('ticket_1',       'root',          (606, 478)),
    ('ticket_2',       'root',          (606, 478)),
    ('ticket_3',       'root',          (606, 478)),
]

SKIN = {
    'ground_shadow':  [('ground_shadow', 1.0)],
    'arm_l_upper':    [('arm_l_sh', 1.0)],
    'arm_l_forearm':  [('arm_l_el', 0.8), ('pincer_wrist', 0.2)],
    'pincer_jaw_top': [('pincer_jaw_top', 1.0)],
    'pincer_jaw_bot': [('pincer_jaw_bot', 1.0)],
    'leg_l':          [('thigh_l', 0.4), ('shin_l', 0.3), ('ankle_l', 0.3)],
    'leg_r':          [('thigh_r', 0.4), ('shin_r', 0.3), ('ankle_r', 0.3)],
    'neck':           [('neck', 1.0)],
    'torso':          [('hips', 0.35), ('torso', 0.65)],
    'head':           [('head', 1.0)],
    'cap':            [('cap', 1.0)],
    'arm_r_upper':    [('arm_r_sh', 1.0)],
    'lantern':        [('lantern', 1.0)],
    'arm_r_forearm':  [('arm_r_el', 1.0)],
    'scan_beam':      [('scan_beam', 1.0)],
    'punch_spark':    [('punch_spark', 1.0)],
    'ticket_1':       [('ticket_1', 1.0)],
    'ticket_2':       [('ticket_2', 1.0)],
    'ticket_3':       [('ticket_3', 1.0)],
}

# Unit axis along arm_l_forearm from elbow (424, 526) to wrist collar (262, 694)
_FOREARM_L_UX = -0.69420296
_FOREARM_L_UY = 0.71977931


def _smoothstep(a: float, b: float, x: float) -> float:
    t = max(0.0, min(1.0, (x - a) / max(b - a, 1e-6)))
    return t * t * (3.0 - 2.0 * t)


def _prune(wl: list[tuple[str, float]]) -> list[tuple[str, float]]:
    kept = [(b, w) for b, w in wl if w > 1e-4]
    s = sum(w for _, w in kept)
    return [(b, w / s) for b, w in kept]


def weights(part: str, world_pts: np.ndarray):
    out = []
    if part == 'torso':
        for _, y in world_pts:
            w_t = 1.0 - _smoothstep(498.0, 566.0, float(y))
            out.append(_prune([('torso', w_t), ('hips', 1.0 - w_t)]))
        return out
    if part == 'arm_l_forearm':
        for x, y in world_pts:
            s = (float(x) - 262.0) * _FOREARM_L_UX + (float(y) - 694.0) * _FOREARM_L_UY
            w_w = _smoothstep(-14.0, 10.0, s)
            out.append(_prune([('arm_l_el', 1.0 - w_w), ('pincer_wrist', w_w)]))
        return out
    if part == 'leg_l':
        for _, y in world_pts:
            yf = float(y)
            if yf <= 710.0:
                out.append([('thigh_l', 1.0)])
            elif yf < 758.0:
                w_s = _smoothstep(710.0, 758.0, yf)
                out.append(_prune([('thigh_l', 1.0 - w_s), ('shin_l', w_s)]))
            elif yf <= 842.0:
                out.append([('shin_l', 1.0)])
            elif yf < 874.0:
                w_a = _smoothstep(842.0, 874.0, yf)
                out.append(_prune([('shin_l', 1.0 - w_a), ('ankle_l', w_a)]))
            else:
                out.append([('ankle_l', 1.0)])
        return out
    if part == 'leg_r':
        for _, y in world_pts:
            yf = float(y)
            if yf <= 714.0:
                out.append([('thigh_r', 1.0)])
            elif yf < 762.0:
                w_s = _smoothstep(714.0, 762.0, yf)
                out.append(_prune([('thigh_r', 1.0 - w_s), ('shin_r', w_s)]))
            elif yf <= 864.0:
                out.append([('shin_r', 1.0)])
            elif yf < 896.0:
                w_a = _smoothstep(864.0, 896.0, yf)
                out.append(_prune([('shin_r', 1.0 - w_a), ('ankle_r', w_a)]))
            else:
                out.append([('ankle_r', 1.0)])
        return out
    fixed = SKIN[part]
    return [list(fixed) for _ in range(len(world_pts))]
