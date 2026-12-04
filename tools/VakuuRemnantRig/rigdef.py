"""V5 54-Bone 2.5D Biomechanical Spine 4.2 Skeleton & Flexible Cardstock Mesh Skinning
for ThingsVakuuRemnant (「我（瓦库之余孽）」).

Major structural upgrades over V4 (eliminating rigid 2D rotation & translation):
1. Setup-aligned 3-bone flexible cardstock spines (card_* -> card_*_hi / card_*_lo) + matching
   hand-painted Vakuu card-back attachments (card_*_back) for genuine 3D card-flip illusions
   (scaleX -> 0.08 + shearY perspective + stepped attachment swap) AND real elastic card bowing!
2. True 3-phalanx articulated index & middle fingers (index_0/1/tip, mid_0/1/tip) matching all 3
   painted anatomical knuckles alongside 3-bone thumb & pinky chains (zero cross-finger pull).
3. Dynamic 2-bone hanging cord tails (deck_cord_tail_0 -> deck_cord_tail_1) on the bound deck
   plus shear-enabled stacked deck layers (deck_base -> deck_mid -> deck_top).
4. Exact 7-DOF polar-shear world-space free-card solver (zero parent-shear bleed onto free cards!).
"""
import math
import numpy as np

NAME = 'vakuu_remnant'
ORIGIN = (690, 1150)
VIEW = dict(scale=0.42, W=560, H=540, ox=285, oy=482)

ORDER = [
    'smoke_left',
    'smoke_right',
    'deck_back_pocket',
    'deck_fan_left',
    'deck_fan_right',
    'wrist_arm',
    'deck_front_body',
    'deck_front_card',
    'deck_cord_front',
    'eye_sclera',
    'eye_pupil',
    'eye_lid_upper',
    'eye_lid_lower',
    'finger_index_back',
    'finger_mid_back',
    'hand_palm',
    'finger_thumb_back',
    'finger_pinky_back',
    'card_red',
    'card_blue',
    'card_purple',
    'thumb_claw_front',
    'pinky_claw_front',
]

GLOW_OF = {
    'card_red_glow': 'card_red',
    'card_blue_glow': 'card_blue',
    'card_purple_glow': 'card_purple',
    'eye_glow': 'eye_sclera',
}

ALT_ATTACHMENTS = {
    'card_red':    ['card_red_back'],
    'card_blue':   ['card_blue_back'],
    'card_purple': ['card_purple_back'],
}

GLOW_ALPHA = 0.92
GLOW_SCALE = 0.5

SPACING = {
    'smoke_left': 14,
    'smoke_right': 14,
    'deck_back_pocket': 28,
    'deck_fan_left': 20,
    'deck_fan_right': 20,
    'wrist_arm': 16,
    'deck_front_body': 20,
    'deck_front_card': 22,
    'deck_cord_front': 14,
    'eye_sclera': 24,
    'eye_pupil': 12,
    'eye_lid_upper': 18,
    'eye_lid_lower': 18,
    'finger_index_back': 14,
    'finger_mid_back': 14,
    'hand_palm': 14,
    'finger_thumb_back': 14,
    'finger_pinky_back': 14,
    # Finer 16px grid on hero cards so 3-bone cardstock bending curves smoothly!
    'card_red': 16,
    'card_blue': 16,
    'card_purple': 16,
    'thumb_claw_front': 10,
    'pinky_claw_front': 10,
}

# Exact painted orientation angles (CCW in Spine Y-up) and centers of the 3 hero STS2 cards
CARD_AXES = {
    'card_red':    ((528.0, 332.0),  6.0),
    'card_blue':   ((426.0, 362.0), 34.1),
    'card_purple': ((352.0, 448.0), 53.6),
}


def _card_pt(card_name: str, along_up: float) -> tuple[float, float]:
    """Point offset along the card's painted vertical axis (+along_up = toward top edge)."""
    (cx, cy), ang_ccw = CARD_AXES[card_name]
    rad = math.radians(ang_ccw)
    # Spine Y-up unit 'up' vector rotated CCW by ang_ccw is (-sin, +cos); in image Y-down that's (-sin, -cos)
    return (round(cx - math.sin(rad) * along_up, 1), round(cy - math.cos(rad) * along_up, 1))


# 54 Clean 2.5D Anatomical Bones: (name, parent, (img_x, img_y)[, setup_world_rot_deg])
BONES = [
    ('root', None, ORIGIN),

    # Grounded player deck stack (shear-capable layers + dynamic hanging cord tails!)
    ('deck_base', 'root', (720, 1138)),
    ('deck_mid', 'deck_base', (722, 1005)),
    ('deck_top', 'deck_mid', (748, 912)),
    ('deck_front_card', 'deck_mid', (552, 1015), 8.0),
    ('deck_cord', 'deck_mid', (792, 1020)),
    ('deck_cord_tail_0', 'deck_cord', (840, 1044)),
    ('deck_cord_tail_1', 'deck_cord_tail_0', (904, 1086)),

    # Left & Right 2-bone splayed STS2 deck card fans
    ('deck_fan_l_0', 'deck_top', (674, 922)),
    ('deck_fan_l_1', 'deck_fan_l_0', (602, 838)),
    ('deck_fan_r_0', 'deck_top', (832, 918)),
    ('deck_fan_r_1', 'deck_fan_r_0', (898, 834)),

    # Left dark-violet Vakuu smoke tendril (5-bone traveling-wave chain)
    ('smoke_l_0', 'deck_mid', (530, 968)),
    ('smoke_l_1', 'smoke_l_0', (440, 976)),
    ('smoke_l_2', 'smoke_l_1', (318, 948)),
    ('smoke_l_3', 'smoke_l_2', (312, 862)),
    ('smoke_l_4', 'smoke_l_3', (425, 830)),

    # Right dark-violet Vakuu smoke tendril (5-bone traveling-wave chain)
    ('smoke_r_0', 'deck_mid', (922, 982)),
    ('smoke_r_1', 'smoke_r_0', (1035, 992)),
    ('smoke_r_2', 'smoke_r_1', (1076, 898)),
    ('smoke_r_3', 'smoke_r_2', (1040, 780)),
    ('smoke_r_4', 'smoke_r_3', (958, 712)),

    # Biomechanical forearm -> wrist -> palm (S-curve follow-through + 2.5D shear/pronation!)
    ('wrist_base', 'deck_top', (794, 892)),
    ('wrist_mid', 'wrist_base', (768, 774)),
    ('wrist_upper', 'wrist_mid', (736, 682)),
    ('hand_palm', 'wrist_upper', (696, 636)),

    # Living watching palm eye (clipped cleanly by hand_palm almond aperture!)
    ('eye_socket', 'hand_palm', (641, 563)),
    ('eye_pupil', 'eye_socket', (631, 562)),
    ('eye_lid_upper', 'eye_socket', (641, 540)),
    ('eye_lid_lower', 'eye_socket', (641, 586)),

    # 4 Independent 3-phalanx articulated fingers (matching every painted knuckle!)
    ('thumb_0', 'hand_palm', (542, 616)),
    ('thumb_1', 'thumb_0', (456, 606)),
    ('thumb_tip', 'thumb_1', (406, 566)),

    ('index_0', 'hand_palm', (536, 532)),
    ('index_1', 'index_0', (468, 438)),
    ('index_tip', 'index_1', (404, 344)),

    ('mid_0', 'hand_palm', (590, 504)),
    ('mid_1', 'mid_0', (526, 404)),
    ('mid_tip', 'mid_1', (462, 302)),

    ('pinky_0', 'hand_palm', (658, 466)),
    ('pinky_1', 'pinky_0', (650, 384)),
    ('pinky_tip', 'pinky_1', (614, 326)),

    # 3 Flexible 3-bone, setup-aligned, 3D-flippable STS2 hero cards
    ('cards_anchor', 'hand_palm', (468, 452)),

    ('card_red',    'cards_anchor', CARD_AXES['card_red'][0],    CARD_AXES['card_red'][1]),
    ('card_red_hi', 'card_red',     _card_pt('card_red', +68.0), CARD_AXES['card_red'][1]),
    ('card_red_lo', 'card_red',     _card_pt('card_red', -68.0), CARD_AXES['card_red'][1]),

    ('card_blue',    'cards_anchor', CARD_AXES['card_blue'][0],    CARD_AXES['card_blue'][1]),
    ('card_blue_hi', 'card_blue',    _card_pt('card_blue', +66.0), CARD_AXES['card_blue'][1]),
    ('card_blue_lo', 'card_blue',    _card_pt('card_blue', -66.0), CARD_AXES['card_blue'][1]),

    ('card_purple',    'cards_anchor', CARD_AXES['card_purple'][0],    CARD_AXES['card_purple'][1]),
    ('card_purple_hi', 'card_purple',  _card_pt('card_purple', +62.0), CARD_AXES['card_purple'][1]),
    ('card_purple_lo', 'card_purple',  _card_pt('card_purple', -62.0), CARD_AXES['card_purple'][1]),
]

# Slot primary host bone metadata for rigkit.py
SKIN = {
    'smoke_left': [
        ('smoke_l_0', (560, 970), (440, 976)),
        ('smoke_l_1', (440, 976), (318, 948)),
        ('smoke_l_2', (318, 948), (312, 862)),
        ('smoke_l_3', (312, 862), (425, 830)),
        ('smoke_l_4', (425, 830), (474, 765)),
    ],
    'smoke_right': [
        ('smoke_r_0', (890, 982), (1035, 992)),
        ('smoke_r_1', (1035, 992), (1076, 898)),
        ('smoke_r_2', (1076, 898), (1040, 780)),
        ('smoke_r_3', (1040, 780), (958, 712)),
        ('smoke_r_4', (958, 712), (870, 670)),
    ],
    'deck_back_pocket': [('deck_top', (720, 910), (800, 820))],
    'deck_fan_left': [
        ('deck_fan_l_0', (696, 928), (620, 860)),
        ('deck_fan_l_1', (620, 860), (546, 760)),
    ],
    'deck_fan_right': [
        ('deck_fan_r_0', (814, 924), (880, 854)),
        ('deck_fan_r_1', (880, 854), (948, 764)),
    ],
    'wrist_arm': [
        ('wrist_base', (808, 985), (794, 892)),
        ('wrist_mid', (794, 892), (768, 774)),
        ('wrist_upper', (768, 774), (722, 664)),
        ('hand_palm', (696, 636), (656, 594)),
    ],
    'deck_front_body': [
        ('deck_base', (580, 1134), (925, 1126)),
        ('deck_mid', (580, 1005), (925, 1000)),
        ('deck_top', (620, 920), (880, 902)),
    ],
    'deck_front_card': [('deck_front_card', (552, 1015), (570, 926))],
    'deck_cord_front': [('deck_cord', (792, 1020), (940, 1120))],
    'eye_sclera': [('eye_socket', (641, 563), (641, 563))],
    'eye_pupil': [('eye_pupil', (631, 562), (631, 562))],
    'eye_lid_upper': [('eye_lid_upper', (641, 540), (641, 540))],
    'eye_lid_lower': [('eye_lid_lower', (641, 586), (641, 586))],
    'finger_index_back': [('index_0', (536, 532), (352, 262))],
    'finger_mid_back': [('mid_0', (590, 504), (402, 208))],
    'hand_palm': [('hand_palm', (696, 636), (556, 530))],
    'finger_thumb_back': [('thumb_0', (542, 616), (392, 506))],
    'finger_pinky_back': [('pinky_0', (658, 466), (584, 298))],
    'card_red': [('card_red', CARD_AXES['card_red'][0], _card_pt('card_red', +90.0))],
    'card_blue': [('card_blue', CARD_AXES['card_blue'][0], _card_pt('card_blue', +90.0))],
    'card_purple': [('card_purple', CARD_AXES['card_purple'][0], _card_pt('card_purple', +90.0))],
    'thumb_claw_front': [('thumb_tip', (406, 566), (392, 506))],
    'pinky_claw_front': [('pinky_tip', (614, 326), (584, 298))],
}


def _seg_sq_dist(pts, a, b):
    a = np.asarray(a, float)
    b = np.asarray(b, float)
    ab = b - a
    denom = max(float(ab @ ab), 1e-6)
    u = np.clip(((pts - a) @ ab) / denom, 0.0, 1.0)
    diff = pts - (a + u[:, None] * ab)
    return np.sum(diff * diff, axis=1)


def _blend_segs(pts, segs, sigmas):
    d2 = np.stack([_seg_sq_dist(pts, a, b) for _, a, b in segs], axis=1)
    sig = np.asarray(sigmas, float)[None, :]
    scaled = d2 / (sig * sig)
    scaled -= scaled.min(axis=1, keepdims=True)
    w = np.exp(-scaled)
    w /= np.maximum(w.sum(axis=1, keepdims=True), 1e-300)
    out = []
    for row in w:
        acc = {}
        for i, val in enumerate(row):
            if val > 0.008:
                bname = segs[i][0]
                acc[bname] = acc.get(bname, 0.0) + float(val)
        s = sum(acc.values())
        out.append([(k, v / s) for k, v in acc.items()])
    return out


def _card_3bone_weights(card_name: str, pts: np.ndarray):
    """Smooth 3-bone vertical-axis cardstock weighting (card_lo / card_center / card_hi).
    Guarantees 100% uniform width integrity (no sideways shear pinch) while allowing rich
    upper & lower elastic cardstock bowing!
    """
    (cx, cy), ang_ccw = CARD_AXES[card_name]
    rad = math.radians(ang_ccw)
    up_x, up_y = -math.sin(rad), -math.cos(rad)  # image Y-down upward unit vector
    # Signed coordinate along card vertical centerline (-115..+115 px)
    proj = (pts[:, 0] - cx) * up_x + (pts[:, 1] - cy) * up_y
    out = []
    # Smooth C1 partition of unity across [-105, 0, +105]
    for u in proj:
        if u >= 0.0:
            t = min(1.0, max(0.0, u / 112.0))
            w_hi = t * t * (3.0 - 2.0 * t)
            w_c = 1.0 - w_hi
            wl = []
            if w_c > 0.005:
                wl.append((card_name, w_c))
            if w_hi > 0.005:
                wl.append((f'{card_name}_hi', w_hi))
        else:
            t = min(1.0, max(0.0, (-u) / 112.0))
            w_lo = t * t * (3.0 - 2.0 * t)
            w_c = 1.0 - w_lo
            wl = []
            if w_c > 0.005:
                wl.append((card_name, w_c))
            if w_lo > 0.005:
                wl.append((f'{card_name}_lo', w_lo))
        s = sum(w for _, w in wl)
        out.append([(k, w / s) for k, w in wl])
    return out


_DECK_FRONT_SEGS = [
    ('deck_base', (540, 1134), (925, 1126)),
    ('deck_mid', (515, 1005), (780, 1018)),
    ('deck_cord', (780, 1020), (855, 1012)),
    ('deck_top', (620, 916), (890, 902)),
]
_DECK_FRONT_SIGMAS = [78.0, 72.0, 68.0, 68.0]

_WRIST_PALM_SEGS = [
    ('wrist_base', (812, 990), (794, 892)),
    ('wrist_mid', (794, 892), (766, 770)),
    ('wrist_upper', (766, 770), (726, 666)),
    ('hand_palm', (696, 636), (560, 540)),
    ('hand_palm', (696, 636), (640, 480)),
]
_WRIST_PALM_SIGMAS = [46.0, 44.0, 38.0, 62.0, 62.0]


def weights(name, points):
    pts = np.asarray(points, float)

    # 1. Flexible 3-bone STS2 hero cards (and their matching additive glows & card-backs!)
    if name in ('card_red', 'card_blue', 'card_purple'):
        return _card_3bone_weights(name, pts)

    # 2. Rigid eye & deck pocket/front-card pieces
    rigid_map = {
        'deck_front_card': 'deck_front_card',
        'deck_back_pocket': 'deck_top',
        'eye_sclera': 'eye_socket',
        'eye_pupil': 'eye_pupil',
        'eye_lid_upper': 'eye_lid_upper',
        'eye_lid_lower': 'eye_lid_lower',
    }
    if name in rigid_map:
        b = rigid_map[name]
        return [[(b, 1.0)] for _ in range(len(pts))]

    # 3. Flowing serpentine smoke chains
    if name == 'smoke_left':
        return _blend_segs(pts, SKIN['smoke_left'], [48.0, 48.0, 46.0, 44.0, 44.0])
    if name == 'smoke_right':
        return _blend_segs(pts, SKIN['smoke_right'], [50.0, 48.0, 48.0, 46.0, 44.0])

    # 4. Splayed STS2 deck card fans
    if name == 'deck_fan_left':
        return _blend_segs(pts, [
            ('deck_top', (700, 938), (664, 922)),
            ('deck_fan_l_0', (674, 922), (602, 838)),
            ('deck_fan_l_1', (602, 838), (540, 752)),
        ], [48.0, 56.0, 62.0])
    if name == 'deck_fan_right':
        return _blend_segs(pts, [
            ('deck_top', (804, 934), (836, 918)),
            ('deck_fan_r_0', (832, 918), (898, 834)),
            ('deck_fan_r_1', (898, 834), (952, 756)),
        ], [48.0, 56.0, 62.0])

    # 5. Bound deck body & dynamic whipping cord tails!
    if name == 'deck_front_body':
        return _blend_segs(pts, _DECK_FRONT_SEGS, _DECK_FRONT_SIGMAS)
    if name == 'deck_cord_front':
        # Wrapped strap (x <= 815) stays glued to deck_front_body; free ribbon tails on right whip dynamically!
        base_w = _blend_segs(pts, _DECK_FRONT_SEGS, _DECK_FRONT_SIGMAS)
        tail_w = _blend_segs(pts, [
            ('deck_cord', (792, 1020), (836, 1040)),
            ('deck_cord_tail_0', (840, 1044), (904, 1086)),
            ('deck_cord_tail_1', (904, 1086), (964, 1148)),
        ], [52.0, 62.0, 72.0])
        out = []
        for i, p in enumerate(pts):
            # Smoothly blend into free-tail weights only for the hanging ribbon tails (x > 835)
            ux = np.clip((p[0] - 835.0) / 68.0, 0.0, 1.0)
            uy = np.clip((p[1] - 1025.0) / 48.0, 0.0, 1.0)
            m_tail = float(ux * (0.25 + 0.75 * uy))
            m_tail = m_tail * m_tail * (3.0 - 2.0 * m_tail)
            if m_tail < 0.01:
                out.append(base_w[i])
            elif m_tail > 0.99:
                out.append(tail_w[i])
            else:
                acc = {}
                for k, v in base_w[i]:
                    acc[k] = acc.get(k, 0.0) + v * (1.0 - m_tail)
                for k, v in tail_w[i]:
                    acc[k] = acc.get(k, 0.0) + v * m_tail
                kept = [(k, v) for k, v in acc.items() if v > 0.005]
                s = sum(v for _, v in kept)
                out.append([(k, v / s) for k, v in kept])
        return out

    # 6. Forearm + central palm (hand_palm eye cutout stays 100% rigid on hand_palm!)
    if name == 'wrist_arm':
        return _blend_segs(pts, _WRIST_PALM_SEGS, _WRIST_PALM_SIGMAS)
    if name == 'hand_palm':
        return _blend_segs(pts, [
            ('wrist_upper', (768, 760), (734, 676)),
            ('hand_palm', (696, 626), (556, 540)),
            ('hand_palm', (696, 626), (656, 482)),
        ], [26.0, 72.0, 72.0])

    # 7. 4 True 3-phalanx independent articulated fingers (ZERO cross-finger weights!)
    if name in ('finger_thumb_back', 'thumb_claw_front'):
        return _blend_segs(pts, [
            ('hand_palm', (566, 616), (546, 616)),
            ('thumb_0', (542, 616), (458, 606)),
            ('thumb_1', (456, 606), (408, 568)),
            ('thumb_tip', (406, 566), (390, 504)),
        ], [24.0, 32.0, 26.0, 24.0])

    if name in ('finger_pinky_back', 'pinky_claw_front'):
        return _blend_segs(pts, [
            ('hand_palm', (668, 492), (660, 472)),
            ('pinky_0', (658, 466), (650, 386)),
            ('pinky_1', (650, 384), (616, 328)),
            ('pinky_tip', (614, 326), (582, 296)),
        ], [24.0, 30.0, 26.0, 24.0])

    if name == 'finger_index_back':
        return _blend_segs(pts, [
            ('hand_palm', (564, 548), (540, 534)),
            ('index_0', (536, 532), (470, 440)),
            ('index_1', (468, 438), (406, 346)),
            ('index_tip', (404, 344), (352, 260)),
        ], [24.0, 36.0, 34.0, 36.0])

    if name == 'finger_mid_back':
        return _blend_segs(pts, [
            ('hand_palm', (610, 518), (592, 506)),
            ('mid_0', (590, 504), (528, 406)),
            ('mid_1', (526, 404), (464, 304)),
            ('mid_tip', (462, 302), (402, 206)),
        ], [24.0, 38.0, 36.0, 38.0])

    raise KeyError(f'Unknown part {name}')


def _wrap_deg(a: float) -> float:
    return (a + 180.0) % 360.0 - 180.0


def post(P, W, f, sk):
    """Exact 7-DOF Polar-Shear World-Space Free-Card Solver (zero distortion from parent shear!).

    f.extra['free_cards'] maps bone_name ('card_red', 'card_blue', 'card_purple') -> dict(
        blend=0..1,          # 0 = locked to hand/parent pose, 1 = pure world-space pose
        wx=float, wy=float,  # target card center in Spine world coordinates (relative to ORIGIN)
        wr=float,            # target card orientation DELTA relative to setup card angle (0 = rest tilt!)
                             # OR exact world angle if abs_angle=True
        abs_angle=bool,      # if True, wr is absolute Spine CCW angle of card up-axis (0 = upright!)
        wsx=float, wsy=float,# world local-axis scale (wsx narrows cleanly around card vertical centerline!)
        wshx=float, wshy=float, # world local-axis shear (wshy creates 3D perspective card-flip edge tilt!)
        multi_spin=bool,     # preserve multi-revolution rotation without wrapping
    )
    """
    free_cards = f.extra.get('free_cards')
    if not free_cards:
        return

    for bname, spec in free_cards.items():
        blend = float(spec.get('blend', 0.0))
        if blend <= 1e-6:
            continue

        parent = sk.parent[bname]
        Mp = W[parent]
        Mc = W[bname]
        lx, ly = sk.local[bname]
        lr_setup = sk.local_rot[bname]
        setup_wrot = sk.setup_rot[bname]

        # Extract current parent-driven world transform (exact polar-shear decomposition!)
        cx, cy = float(Mc[0, 2]), float(Mc[1, 2])
        c_ax = float(np.degrees(np.arctan2(Mc[1, 0], Mc[0, 0])))
        c_ay = float(np.degrees(np.arctan2(Mc[1, 1], Mc[0, 1])))
        csx = float(np.hypot(Mc[0, 0], Mc[1, 0]))
        csy = float(np.hypot(Mc[0, 1], Mc[1, 1]))
        c_shy = _wrap_deg(c_ay - (c_ax + 90.0))

        wx = float(spec.get('wx', cx))
        wy = float(spec.get('wy', cy))
        if spec.get('abs_angle', False):
            target_r = float(spec.get('wr', setup_wrot))
        else:
            target_r = setup_wrot + float(spec.get('wr', 0.0))
        wsx = max(0.06, float(spec.get('wsx', 1.0)))
        wsy = max(0.10, float(spec.get('wsy', 1.0)))
        wshx = float(spec.get('wshx', 0.0))
        wshy = float(spec.get('wshy', 0.0))

        tx = cx + (wx - cx) * blend
        ty = cy + (wy - cy) * blend
        if spec.get('multi_spin', False):
            tr = c_ax + (target_r - c_ax) * blend
        else:
            tr = c_ax + _wrap_deg(target_r - c_ax) * blend
        tsx = max(0.06, csx + (wsx - csx) * blend)
        tsy = max(0.10, csy + (wsy - csy) * blend)
        tshx = wshx * blend
        tshy = c_shy + (wshy - c_shy) * blend

        ax = math.radians(tr + tshx)
        ay = math.radians(tr + 90.0 + tshy)
        M_target = np.array([
            [math.cos(ax) * tsx, math.cos(ay) * tsy, tx],
            [math.sin(ax) * tsx, math.sin(ay) * tsy, ty],
            [0.0, 0.0, 1.0],
        ], dtype=float)

        # Exact closed-form 2x2 Spine polar-shear decomposition of M_local = inv(Mp) @ M_target
        M_local = np.linalg.inv(Mp) @ M_target
        sx_loc = max(0.05, float(np.hypot(M_local[0, 0], M_local[1, 0])))
        sy_loc = max(0.08, float(np.hypot(M_local[0, 1], M_local[1, 1])))
        ang_x = float(np.degrees(np.arctan2(M_local[1, 0], M_local[0, 0])))
        ang_y = float(np.degrees(np.arctan2(M_local[1, 1], M_local[0, 1])))
        shy_loc = _wrap_deg(ang_y - (ang_x + 90.0))

        if spec.get('multi_spin', False):
            p_ax = float(np.degrees(np.arctan2(Mp[1, 0], Mp[0, 0])))
            desired_r_tot = (tr + tshx) - p_ax
            # Align ang_x to nearest 360-deg sheet of desired_r_tot
            k360 = round((desired_r_tot - ang_x) / 360.0)
            r_tot = ang_x + 360.0 * k360
        else:
            r_tot = ang_x

        r_anim = r_tot - lr_setup
        if not spec.get('multi_spin', False):
            r_anim = _wrap_deg(r_anim)
        dx = float(M_local[0, 2]) - lx
        dy = float(M_local[1, 2]) - ly

        P[bname] = (r_anim, dx, dy, sx_loc, sy_loc, 0.0, shy_loc)
        W[bname] = M_target
        # Recompute child bones (card_*_hi, card_*_lo) world matrices downstream cleanly!
        for suffix in ('_hi', '_lo'):
            ch = bname + suffix
            if ch in sk.idx:
                cv = P.get(ch, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
                if len(cv) == 5:
                    cr, cdx, cdy, csx2, csy2 = cv
                    cshx = cshy = 0.0
                else:
                    cr, cdx, cdy, csx2, csy2, cshx, cshy = cv
                clx, cly = sk.local[ch]
                cr_tot = sk.local_rot[ch] + cr
                cax = math.radians(cr_tot + cshx)
                cay = math.radians(cr_tot + 90.0 + cshy)
                Mc_loc = np.array([
                    [math.cos(cax) * csx2, math.cos(cay) * csy2, clx + cdx],
                    [math.sin(cax) * csx2, math.sin(cay) * csy2, cly + cdy],
                    [0.0, 0.0, 1.0],
                ], dtype=float)
                W[ch] = M_target @ Mc_loc
