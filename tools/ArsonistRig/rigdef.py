"""34-Bone V2 Grounded Humanoid + Dual-IK Arms + Grounded Leg IK + Two-End Bezier Hose + 3-Bone Flame Jet Rig.

Calibrated strictly to the NEW V2 Act 3 lineless matte-gouache ThingsArsonist (`arsonist_hero_rgba.png`):
- `root` sits on exact floor baseline `(560, 940)` so both boots plant squarely at `y = 0`.
- `pelvis -> torso -> neck / fuel_tank / weapon` + independent `coat_hem` & `coat_hem_back` frayed coat tails.
- `hip_l -> knee_l -> ankle_l` and `hip_r -> knee_r -> ankle_r`: 2-bone analytic IK in `post()`,
  keeping both feet planted cleanly at `y = 0` with full support for wide lunges, forward stepping (`foot_l`),
  recoil slide, and dramatic collapse (`die`).
- `back_shoulder -> back_elbow -> back_wrist` and `front_shoulder -> front_elbow -> front_wrist`:
  2-bone analytic IK locked onto `left_grip_target` and `right_grip_target` (with optional `front_hand_off`
  so the right mitten can briefly reach up to crank the breech valve knob during `cast` windup!).
- `hose_0..hose_3`: exact 2x2-fitted two-end-locked cubic Bezier curve between `hose_tank_anchor` (on `fuel_tank`)
  and `hose_gun_anchor` (on `weapon`), giving 0.00px rest match and fluid dynamic sag/whip/pressure-bow!
- `flame_0 -> flame_1 -> flame_2`: 3-bone undulating chain aligned along the exact 12.3 deg tri-barrel axis,
  plus additive `muzzle_flare_bone` and flickering `pilot_flame` parented to `nozzle_muzzle`.
"""
import math
import numpy as np

NAME = 'arsonist'
ORIGIN = (560, 940)
VIEW = dict(scale=0.35, W=680, H=420, ox=470, oy=376)

ORDER = [
    'fuel_tank',
    'back_leg',
    'front_leg',
    'back_arm',
    'coat_torso',
    'head_mask',
    'fuel_hose',
    'flamethrower',
    'back_hand_grip',
    'front_arm',
    'pilot_spark',
    'muzzle_flare',
    'flame_jet',
]

GLOW_OF = {
    'goggle_glow': 'head_mask',
}
GLOW_ALPHA = 0.92
GLOW_SCALE = 0.5

ADDITIVE_SLOTS = {
    'muzzle_flare',
}

HIDDEN_AT_REST = (
    'muzzle_flare',
    'flame_jet',
)

CHAINS = {}

SPACING = {
    'fuel_tank': 26,
    'back_leg': 20,
    'front_leg': 20,
    'back_arm': 18,
    'coat_torso': 26,
    'head_mask': 24,
    'fuel_hose': 16,
    'flamethrower': 28,
    'back_hand_grip': 22,
    'front_arm': 18,
    'pilot_spark': 16,
    'muzzle_flare': 24,
    'flame_jet': 34,
}

# 34 Bones (source pixel coords -> Spine Y-up space via ORIGIN = (560, 940))
BONES = [
    ('root', None, ORIGIN),
    ('pelvis', 'root', (540, 628)),
    ('torso', 'pelvis', (536, 470)),
    ('coat_hem', 'pelvis', (505, 695)),
    ('coat_hem_back', 'pelvis', (700, 682)),
    ('neck', 'torso', (452, 345)),
    ('fuel_tank', 'torso', (665, 290)),
    ('hose_tank_anchor', 'fuel_tank', (768, 278)),

    # Weapon & Lineless Painterly Fire FX (aligned along 12.3 deg tri-barrel axis!)
    ('weapon', 'torso', (452, 520)),
    ('nozzle_muzzle', 'weapon', (96, 598)),
    ('pilot_flame', 'nozzle_muzzle', (90, 584)),
    ('muzzle_flare_bone', 'nozzle_muzzle', (96, 598)),
    ('flame_0', 'nozzle_muzzle', (96, 598)),
    ('flame_1', 'flame_0', (-230, 669)),
    ('flame_2', 'flame_1', (-556, 740)),
    ('left_grip_target', 'weapon', (298, 578)),
    ('right_grip_target', 'weapon', (596, 514)),
    ('hose_gun_anchor', 'weapon', (636, 565)),

    # Back arm (viewer-left supporting arm, 2-bone IK -> left_grip_target)
    ('back_shoulder', 'torso', (392, 416)),
    ('back_elbow', 'back_shoulder', (324, 488)),
    ('back_wrist', 'back_elbow', (298, 578)),

    # Front arm (viewer-right trigger arm, 2-bone IK -> right_grip_target + optional valve crank offset!)
    ('front_shoulder', 'torso', (644, 346)),
    ('front_elbow', 'front_shoulder', (716, 446)),
    ('front_wrist', 'front_elbow', (596, 514)),

    # 4-Bone flexible rubber fuel hose (solved analytically via 2x2-fitted cubic Bezier in post()!)
    ('hose_0', 'root', (768, 278)),
    ('hose_1', 'root', (924, 428)),
    ('hose_2', 'root', (838, 622)),
    ('hose_3', 'root', (636, 565)),

    # Grounded legs (2-bone IK -> planted boots on y=0 with generous standing & deep-squat headroom!)
    ('hip_l', 'pelvis', (434, 644)),
    ('knee_l', 'hip_l', (386, 744)),
    ('ankle_l', 'knee_l', (416, 854)),

    ('hip_r', 'pelvis', (722, 648)),
    ('knee_r', 'hip_r', (746, 758)),
    ('ankle_r', 'knee_r', (846, 856)),
]

SKIN = {
    'fuel_tank': [('fuel_tank', (665, 290), (610, 145))],
    'back_leg': [
        ('hip_l', (434, 644), (386, 744)),
        ('knee_l', (386, 744), (416, 854)),
        ('ankle_l', (416, 854), (322, 916)),
    ],
    'front_leg': [
        ('hip_r', (722, 648), (746, 758)),
        ('knee_r', (746, 758), (846, 856)),
        ('ankle_r', (846, 856), (866, 922)),
    ],
    'back_arm': [
        ('back_shoulder', (392, 416), (324, 488)),
        ('back_elbow', (324, 488), (298, 578)),
        ('back_wrist', (298, 578), (298, 598)),
    ],
    'coat_torso': [
        ('torso', (536, 260), (536, 505)),
        ('pelvis', (536, 505), (536, 650)),
        ('coat_hem', (490, 660), (490, 820)),
        ('coat_hem_back', (690, 655), (775, 760)),
    ],
    'head_mask': [('neck', (452, 345), (416, 115))],
    'fuel_hose': [
        ('hose_0', (756, 278), (885, 325)),
        ('hose_1', (885, 325), (930, 515)),
        ('hose_2', (930, 515), (760, 622)),
        ('hose_3', (760, 622), (622, 558)),
    ],
    'flamethrower': [('weapon', (636, 565), (96, 598))],
    'back_hand_grip': [('weapon', (340, 602), (234, 602))],
    'front_arm': [
        ('torso', (616, 304), (644, 326)),
        ('front_shoulder', (644, 346), (716, 446)),
        ('front_elbow', (716, 446), (624, 498)),
        ('front_wrist', (624, 498), (544, 540)),
    ],
    'pilot_spark': [('pilot_flame', (90, 584), (44, 542))],
    'muzzle_flare': [('muzzle_flare_bone', (96, 598), (-115, 644))],
    'flame_jet': [
        ('flame_0', (110, 595), (-230, 669)),
        ('flame_1', (-230, 669), (-556, 740)),
        ('flame_2', (-556, 740), (-745, 781)),
    ],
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
            if val > 0.006:
                bname = segs[i][0]
                acc[bname] = acc.get(bname, 0.0) + float(val)
        s = sum(acc.values())
        out.append([(k, v / s) for k, v in acc.items()])
    return out


def _blend_1d(values, centers, sigmas, names):
    v = np.asarray(values, float)[:, None]
    c = np.asarray(centers, float)[None, :]
    s = np.asarray(sigmas, float)[None, :]
    scaled = ((v - c) / s) ** 2
    scaled -= scaled.min(axis=1, keepdims=True)
    w = np.exp(-scaled)
    w /= np.maximum(w.sum(axis=1, keepdims=True), 1e-300)
    out = []
    for row in w:
        acc = {}
        for i, val in enumerate(row):
            if val > 0.006:
                acc[names[i]] = acc.get(names[i], 0.0) + float(val)
        tot = sum(acc.values())
        out.append([(k, val / tot) for k, val in acc.items()])
    return out


def weights(name, points):
    pts = np.asarray(points, float)

    rigid_map = {
        'fuel_tank': 'fuel_tank',
        'head_mask': 'neck',
        'flamethrower': 'weapon',
        'back_hand_grip': 'weapon',
        'pilot_spark': 'pilot_flame',
        'muzzle_flare': 'muzzle_flare_bone',
    }
    if name in rigid_map:
        b = rigid_map[name]
        return [[(b, 1.0)] for _ in range(len(pts))]

    # Coat torso: upper chest on torso, mid waist on pelvis, front/rear frayed hems flutter independently!
    if name == 'coat_torso':
        return _blend_segs(pts, SKIN['coat_torso'], [138.0, 118.0, 125.0, 128.0])

    # Flame jet: smooth wave propagation projected along the 12.3 deg barrel axis!
    if name == 'flame_jet':
        rad = math.radians(BARREL_PITCH_DEG)
        # Unit axis pointing along barrel from nozzle toward flame tip: (-cos, +sin) in image Y-down
        ax_x, ax_y = -math.cos(rad), math.sin(rad)
        proj = (pts[:, 0] - 96.0) * ax_x + (pts[:, 1] - 598.0) * ax_y
        return _blend_1d(
            proj,
            centers=[120.0, 440.0, 740.0],
            sigmas=[225.0, 235.0, 225.0],
            names=['flame_0', 'flame_1', 'flame_2'],
        )

    # Flexible matte charcoal hose: smooth 4-bone Bezier weighting
    if name == 'fuel_hose':
        return _blend_segs(pts, SKIN['fuel_hose'], [76.0, 86.0, 88.0, 80.0])

    # Grounded legs & dual-IK arms: generous smooth Gaussian segment blends (0 joint fold inversions!)
    if name == 'back_leg':
        return _blend_segs(pts, SKIN['back_leg'], [68.0, 74.0, 84.0])
    if name == 'front_leg':
        return _blend_segs(pts, SKIN['front_leg'], [68.0, 74.0, 84.0])
    if name == 'back_arm':
        return _blend_segs(pts, SKIN['back_arm'], [74.0, 78.0, 82.0])
    if name == 'front_arm':
        # Top shoulder sleeve blends gently into `torso` so the ragged shoulder cap NEVER detaches from mantle!
        return _blend_segs(pts, SKIN['front_arm'], [54.0, 70.0, 68.0, 76.0])

    raise KeyError(f'Unknown part {name}')


# ------------------------------------------------------------------
# Post-pose kinematic solver: Grounded Leg IK + Dual-Arm IK + Exact Cubic Bezier Hose
# ------------------------------------------------------------------
BARREL_PITCH_DEG = 12.3


def _wrap(deg: float) -> float:
    return (deg + 180.0) % 360.0 - 180.0


def _ang_deg(v) -> float:
    return math.degrees(math.atan2(float(v[1]), float(v[0])))


def _ik2_solve(sk, W, pose, b_hip, b_knee, b_end, target_world, bend=-1.0):
    """Two-bone analytic IK solved in host-local space so hands/feet stay 0.00px locked
    even when torso/pelvis uses subtle volume-preserving squash-and-stretch."""
    host = sk.parent[b_hip]
    Mh = W[host]
    T_loc = np.linalg.solve(Mh[:2, :2], np.asarray(target_world, float) - Mh[:2, 2])
    H_loc = np.array(sk.local[b_hip], float)
    L1 = math.hypot(*sk.local[b_knee])
    L2 = math.hypot(*sk.local[b_end])
    vec = T_loc - H_loc
    D = float(np.linalg.norm(vec))
    D = min(max(D, abs(L1 - L2) + 1e-3), L1 + L2 - 1e-3)
    cos_a = max(-1.0, min(1.0, (L1 * L1 + D * D - L2 * L2) / max(2.0 * L1 * D, 1e-6)))
    a = math.acos(cos_a)
    th1 = math.atan2(vec[1], vec[0]) + bend * a
    K_loc = H_loc + L1 * np.array([math.cos(th1), math.sin(th1)])
    th2 = math.atan2(T_loc[1] - K_loc[1], T_loc[0] - K_loc[0])

    b1 = sk.local[b_knee]
    r1 = _wrap(math.degrees(th1 - math.atan2(b1[1], b1[0])))
    c1, s1 = math.cos(math.radians(r1)), math.sin(math.radians(r1))
    b2x = c1 * sk.local[b_end][0] - s1 * sk.local[b_end][1]
    b2y = s1 * sk.local[b_end][0] + c1 * sk.local[b_end][1]
    r2 = _wrap(math.degrees(th2 - math.atan2(b2y, b2x)))

    pose[b_hip] = (r1, 0.0, 0.0, 1.0, 1.0)
    pose[b_knee] = (r2, 0.0, 0.0, 1.0, 1.0)
    return r1, r2


def _eval_cubic_bezier(p0, p1, p2, p3, u):
    om = 1.0 - u
    pt = (om ** 3) * p0 + 3 * (om ** 2) * u * p1 + 3 * om * (u ** 2) * p2 + (u ** 3) * p3
    tan = 3 * (om ** 2) * (p1 - p0) + 6 * om * u * (p2 - p1) + 3 * (u ** 2) * (p3 - p2)
    return pt, tan


def _sp(pt):
    return np.array([pt[0] - ORIGIN[0], ORIGIN[1] - pt[1]], dtype=float)


# Solve exact rest cubic Bezier handles passing through all 4 painted V2 hose bones to 0.00px!
_REST_P0 = _sp((768, 278))   # hose_0 (tank port)
_REST_Q1 = _sp((924, 428))   # hose_1 (upper-right outer arc)
_REST_Q2 = _sp((838, 622))   # hose_2 (lower-right arc)
_REST_P3 = _sp((636, 565))   # hose_3 (gun rear brass ferrule)
_HOSE_US = (0.0, 0.35, 0.70, 1.0)


def _solve_bezier_handles(p0, q1, q2, p3, u1, u2):
    a1 = 3.0 * ((1.0 - u1) ** 2) * u1
    b1 = 3.0 * (1.0 - u1) * (u1 ** 2)
    a2 = 3.0 * ((1.0 - u2) ** 2) * u2
    b2 = 3.0 * (1.0 - u2) * (u2 ** 2)
    rhs1 = q1 - ((1.0 - u1) ** 3) * p0 - (u1 ** 3) * p3
    rhs2 = q2 - ((1.0 - u2) ** 3) * p0 - (u2 ** 3) * p3
    det = a1 * b2 - a2 * b1
    c1 = (b2 * rhs1 - b1 * rhs2) / det
    c2 = (-a2 * rhs1 + a1 * rhs2) / det
    return c1 - p0, c2 - p3


_REST_H1_LOCAL, _REST_H2_LOCAL = _solve_bezier_handles(
    _REST_P0, _REST_Q1, _REST_Q2, _REST_P3, _HOSE_US[1], _HOSE_US[2]
)
_REST_HOSE_PTS = []
_REST_HOSE_ANGS = []
for _u in _HOSE_US:
    _pt, _tan = _eval_cubic_bezier(_REST_P0, _REST_P0 + _REST_H1_LOCAL, _REST_P3 + _REST_H2_LOCAL, _REST_P3, _u)
    _REST_HOSE_PTS.append(_pt)
    _REST_HOSE_ANGS.append(_ang_deg(_tan))


def _rot2(vec, deg):
    r = math.radians(deg)
    c, s = math.cos(r), math.sin(r)
    return np.array([c * vec[0] - s * vec[1], s * vec[0] + c * vec[1]], dtype=float)


def post(P, W, f, sk):
    """Solve grounded leg IK, dual hands-on-weapon IK (+ optional valve crank), and two-end Bezier hose."""
    extra = f.extra

    # 1. Grounded Leg IK: keep both boots firmly planted at y=0 (with full lunge stepping & lift support!)
    if not extra.get('disable_leg_ik', False):
        foot_l_off = extra.get('foot_l', (0.0, 0.0))
        foot_r_off = extra.get('foot_r', (0.0, 0.0))
        foot_l_rot = extra.get('foot_l_rot', 0.0)
        foot_r_rot = extra.get('foot_r_rot', 0.0)

        tgt_l = np.array(sk.setup['ankle_l'], float) + np.array(foot_l_off, float)
        tgt_r = np.array(sk.setup['ankle_r'], float) + np.array(foot_r_off, float)
        _ik2_solve(sk, W, P, 'hip_l', 'knee_l', 'ankle_l', tgt_l, bend=-1.0)
        _ik2_solve(sk, W, P, 'hip_r', 'knee_r', 'ankle_r', tgt_r, bend=-1.0)

        W2 = sk.world(P)
        ang_kl = _ang_deg(W2['knee_l'][:2, 0])
        ang_kr = _ang_deg(W2['knee_r'][:2, 0])
        P['ankle_l'] = (_wrap(foot_l_rot - ang_kl), 0.0, 0.0, 1.0, 1.0)
        P['ankle_r'] = (_wrap(foot_r_rot - ang_kr), 0.0, 0.0, 1.0, 1.0)
        W = sk.world(P)

    # 2. Dual-Arm IK: lock left supporting wrist & right trigger wrist cleanly onto flamethrower!
    #    Supports optional `front_hand_off` (in weapon local space!) for cranking the breech valve!
    if not extra.get('disable_arm_ik', False):
        tgt_left = W['left_grip_target'][:2, 2]
        fh_off = extra.get('front_hand_off', (0.0, 0.0))
        if fh_off != (0.0, 0.0):
            Mw = W['weapon']
            tgt_right = W['right_grip_target'][:2, 2] + Mw[:2, :2] @ np.array(fh_off, float)
        else:
            tgt_right = W['right_grip_target'][:2, 2]

        _ik2_solve(sk, W, P, 'back_shoulder', 'back_elbow', 'back_wrist', tgt_left, bend=-1.0)
        _ik2_solve(sk, W, P, 'front_shoulder', 'front_elbow', 'front_wrist', tgt_right, bend=+1.0)

        W3 = sk.world(P)
        wep_ang = _ang_deg(W3['weapon'][:2, 0])
        be_ang = _ang_deg(W3['back_elbow'][:2, 0])
        fe_ang = _ang_deg(W3['front_elbow'][:2, 0])
        bw_rel = max(-18.0, min(18.0, _wrap(wep_ang - be_ang) * 0.42))
        fw_extra = extra.get('front_wrist_rot', 0.0)
        fw_rel = max(-36.0, min(36.0, _wrap(wep_ang + fw_extra - fe_ang)))
        P['back_wrist'] = (bw_rel, 0.0, 0.0, 1.0, 1.0)
        P['front_wrist'] = (fw_rel, 0.0, 0.0, 1.0, 1.0)
        W = sk.world(P)

    # 3. Two-end-locked flexible matte charcoal fuel hose between `hose_tank_anchor` & `hose_gun_anchor`!
    p0 = W['hose_tank_anchor'][:2, 2]
    p3 = W['hose_gun_anchor'][:2, 2]
    tank_ang = _ang_deg(W['fuel_tank'][:2, 0])
    wep_ang = _ang_deg(W['weapon'][:2, 0])
    hose_sag = extra.get('hose_sag', 0.0)
    hose_sway = extra.get('hose_sway', 0.0)
    hose_bow = extra.get('hose_bow', 0.0)    # outward radial pressure swell during power_up & blast!
    hose_whip = extra.get('hose_whip', 0.0)  # asymmetric traveling S-whip wave between tank & gun!

    bow_scale = 1.0 + hose_bow
    c1 = (p0 + _rot2(_REST_H1_LOCAL * bow_scale, tank_ang * 0.65)
          + np.array([hose_sway + hose_whip, -hose_sag * 0.55 + hose_whip * 0.45], float))
    c2 = (p3 + _rot2(_REST_H2_LOCAL * bow_scale, wep_ang * 0.55)
          + np.array([hose_sway * 0.75 - hose_whip * 0.80, -hose_sag - hose_whip * 0.45], float))

    for i, bname in enumerate(('hose_0', 'hose_1', 'hose_2', 'hose_3')):
        pt, tan = _eval_cubic_bezier(p0, c1, c2, p3, _HOSE_US[i])
        dpt = pt - _REST_HOSE_PTS[i]
        dang = _wrap(_ang_deg(tan) - _REST_HOSE_ANGS[i])
        dang = max(-40.0, min(40.0, dang))
        P[bname] = (dang, float(dpt[0]), float(dpt[1]), 1.0, 1.0)
