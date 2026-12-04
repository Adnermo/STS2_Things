"""37-Bone V2.5 Non-Humanoid Mechanical Construct Rig for ThingsLanternSnuffer (巡夜熄灯吏).

Calibrated pixel-exact to `lantern_snuffer_hero_rgba.png` (1024x1024) & `lantern_snuffer_fx_rgba.png`:
- `root` sits on exact ground baseline `(570, 986)` so center-front `foot_mid` plants squarely at `y = 0`
  while `foot_front` & `foot_back` rest cleanly on their natural 3/4 tripod ground triangle (`y ≈ +71..+79`).
- `body_root -> body_cage` drives grounded squat/lunge/tilt/squash-stretch with all 3 tripod hips parented
  directly to `body_cage` (0.00px hip detachment!).
- `eyes_group -> eye_left, eye_right`: independent pale-yellow slit eyes inside clean dark soot-glass panes
  for slow eerie blinks, nervous darts, menacing glares, daylight squints, and squeezed-shut Sunrise stun!
- `gooseneck_base -> gooseneck_mid -> snuffer_bell -> bell_mouth`: 2-bone curved iron crane + heavy brass
  pendulum bell drawn IN FRONT OF eyes so it can crane high to snuff lanterns AND curl down right over the
  eyes like a giant brass visor shield during Sunrise `stun`!
- `arm_shoulder -> arm_elbow -> claw_hub -> claw_pivot -> claw_upper, claw_lower`: mantis iron arm +
  ACTUALLY SNIPPING two-blade brass candle-wick trimmer shears!
- `back_crossbar -> lantern_in_chain/body, lantern_out_chain/body`: TWO asynchronous pendulum mini-lanterns!
- `banner_up_0/1, banner_lo_0/1`: TWO lagged fluttering soot-cloth pennants!
- `hip/knee/foot_{front,mid,back}`: host-local 2-bone analytical IK (`_ik2_solve`) on ALL THREE tripod legs
  locking all 3 clawed feet firmly onto the stone floor with flat-planted toes!
"""
from __future__ import annotations

import math
import numpy as np

NAME = 'lantern_snuffer'
ORIGIN = (570, 986)
VIEW = dict(scale=0.36, W=680, H=430, ox=370, oy=388)

# Back-to-front slot draw order (snuffer_bell drawn in front of eyes so visor-shield occludes eyes cleanly!)
ORDER = [
    'back_crossbar',
    'lantern_outer',
    'lantern_inner',
    'banner_upper',
    'banner_lower',
    'leg_back_upper',
    'leg_back_lower',
    'leg_mid_upper',
    'leg_mid_lower',
    'leg_front_upper',
    'leg_front_lower',
    'arm_upper',
    'body_cage',
    'eye_left',
    'eye_right',
    'arm_forearm',
    'claw_lower',
    'claw_upper',
    'claw_hub',
    'gooseneck',
    'snuffer_bell',
    'fx_smoke',
    'fx_slash',
    'fx_dawn_starburst',
]

GLOW_OF: dict[str, str] = {}
GLOW_ALPHA = 0.90
GLOW_SCALE = 0.5

ADDITIVE_SLOTS: set[str] = set()

HIDDEN_AT_REST = (
    'fx_smoke',
    'fx_slash',
    'fx_dawn_starburst',
)

CHAINS: dict = {}

SPACING = {
    'back_crossbar':     26,
    'lantern_outer':     18,
    'lantern_inner':     18,
    'banner_upper':      18,
    'banner_lower':      18,
    'leg_back_upper':    24,
    'leg_back_lower':    18,
    'leg_mid_upper':     22,
    'leg_mid_lower':     18,
    'leg_front_upper':   24,
    'leg_front_lower':   18,
    'arm_upper':         20,
    'body_cage':         28,
    'eye_left':          16,
    'eye_right':         16,
    'arm_forearm':       20,
    'claw_lower':        20,
    'claw_upper':        20,
    'claw_hub':          18,
    'gooseneck':         18,
    'snuffer_bell':      26,
    'fx_smoke':          28,
    'fx_slash':          28,
    'fx_dawn_starburst': 28,
}

# 37 Bones (source pixel coords -> Spine Y-up via ORIGIN = (570, 986))
BONES = [
    ('root',              None,                ORIGIN),
    ('body_root',         'root',              (604, 616)),
    ('body_cage',         'body_root',         (594, 595)),

    # Expressive eerie eyes inside dark soot-glass window panes
    ('eyes_group',        'body_cage',         (550, 448)),
    ('eye_left',          'eyes_group',        (518, 456)),
    ('eye_right',         'eyes_group',        (583, 441)),

    # Curved iron gooseneck crane + giant pendulum brass snuffer bell
    ('gooseneck_base',    'body_cage',         (516, 206)),
    ('gooseneck_mid',     'gooseneck_base',    (406,  78)),
    ('snuffer_bell',      'gooseneck_mid',     (295, 168)),
    ('bell_mouth',        'snuffer_bell',      (216, 332)),

    # Spindly mantis iron arm + snipping two-blade brass candle-wick trimmer shears
    ('arm_shoulder',      'body_cage',         (494, 520)),
    ('arm_elbow',         'arm_shoulder',      (424, 606)),
    ('claw_hub',          'arm_elbow',         (268, 496)),
    ('claw_pivot',        'claw_hub',          (218, 522)),
    ('claw_upper',        'claw_pivot',        (218, 522)),
    ('claw_lower',        'claw_pivot',        (218, 522)),

    # Rear rusted iron crossbar + TWO asynchronous swinging mini brass lanterns (2-bone chains)
    ('back_crossbar',     'body_cage',         (686, 360)),
    ('lantern_in_chain',  'back_crossbar',     (797, 240)),
    ('lantern_in_body',   'lantern_in_chain',  (798, 336)),
    ('lantern_out_chain', 'back_crossbar',     (895, 254)),
    ('lantern_out_body',  'lantern_out_chain', (895, 388)),

    # TWO tattered ash-slate soot-cloth banners (2-bone wave chains)
    ('banner_up_0',       'body_cage',         (696, 444)),
    ('banner_up_1',       'banner_up_0',       (792, 502)),
    ('banner_lo_0',       'body_cage',         (696, 470)),
    ('banner_lo_1',       'banner_lo_0',       (756, 540)),

    # THREE Grounded Tripod Spider Legs (host-local 2-bone analytical IK in post()!)
    ('hip_front',         'body_cage',         (582, 644)),
    ('knee_front',        'hip_front',         (424, 676)),
    ('foot_front',        'knee_front',        (316, 892)),

    ('hip_mid',           'body_cage',         (626, 636)),
    ('knee_mid',          'hip_mid',           (664, 704)),
    ('foot_mid',          'knee_mid',          (686, 956)),

    ('hip_back',          'body_cage',         (686, 626)),
    ('knee_back',         'hip_back',          (828, 690)),
    ('foot_back',         'knee_back',         (910, 892)),

    # Three Painterly VFX Bones
    ('fx_smoke_bone',     'root',              (220, 325)),
    ('fx_slash_bone',     'root',              (165, 485)),
    ('fx_dawn_bone',      'root',              (350, 395)),
]

SKIN = {
    'back_crossbar':     [('back_crossbar', (686, 360), (880, 224))],
    'lantern_outer':     [
        ('lantern_out_chain', (895, 254), (895, 384)),
        ('lantern_out_body',  (895, 392), (895, 512)),
    ],
    'lantern_inner':     [
        ('lantern_in_chain',  (797, 240), (798, 332)),
        ('lantern_in_body',   (798, 340), (798, 456)),
    ],
    'banner_upper':      [
        ('banner_up_0', (696, 444), (788, 498)),
        ('banner_up_1', (792, 502), (882, 558)),
    ],
    'banner_lower':      [
        ('banner_lo_0', (696, 470), (752, 536)),
        ('banner_lo_1', (756, 540), (822, 598)),
    ],
    'leg_back_upper':    [('hip_back', (686, 626), (828, 690))],
    'leg_back_lower':    [
        ('knee_back', (828, 690), (898, 868)),
        ('foot_back', (910, 892), (960, 902)),
    ],
    'leg_mid_upper':     [('hip_mid', (626, 636), (664, 704))],
    'leg_mid_lower':     [
        ('knee_mid', (664, 704), (682, 926)),
        ('foot_mid', (686, 956), (688, 986)),
    ],
    'leg_front_upper':   [('hip_front', (582, 644), (424, 676))],
    'leg_front_lower':   [
        ('knee_front', (424, 676), (332, 866)),
        ('foot_front', (316, 892), (254, 904)),
    ],
    'arm_upper':         [('arm_shoulder', (494, 520), (424, 606))],
    'body_cage':         [('body_cage', (594, 595), (566, 220))],
    'eye_left':          [('eye_left', (518, 456), (518, 434))],
    'eye_right':         [('eye_right', (583, 441), (583, 418))],
    'arm_forearm':       [('arm_elbow', (424, 606), (268, 496))],
    'claw_lower':        [('claw_lower', (218, 522), (116, 614))],
    'claw_upper':        [('claw_upper', (218, 522), (88, 538))],
    'claw_hub':          [('claw_hub', (268, 496), (218, 522))],
    'gooseneck':         [
        ('gooseneck_base', (516, 214), (422, 82)),
        ('gooseneck_mid',  (386,  76), (295, 168)),
    ],
    'snuffer_bell':      [('snuffer_bell', (295, 168), (210, 355))],
    'fx_smoke':          [('fx_smoke_bone', (220, 325), (200,  80))],
    'fx_slash':          [('fx_slash_bone', (165, 485), ( 90, 485))],
    'fx_dawn_starburst': [('fx_dawn_bone', (350, 395), (350, 260))],
}


def _seg_sq_dist(pts: np.ndarray, a, b) -> np.ndarray:
    a = np.asarray(a, float)
    b = np.asarray(b, float)
    ab = b - a
    denom = max(float(ab @ ab), 1e-6)
    u = np.clip(((pts - a) @ ab) / denom, 0.0, 1.0)
    diff = pts - (a + u[:, None] * ab)
    return np.sum(diff * diff, axis=1)


def _blend_segs(pts: np.ndarray, segs, sigmas) -> list[list[tuple[str, float]]]:
    d2 = np.stack([_seg_sq_dist(pts, a, b) for _, a, b in segs], axis=1)
    sig = np.asarray(sigmas, float)[None, :]
    scaled = d2 / (sig * sig)
    scaled -= scaled.min(axis=1, keepdims=True)
    w = np.exp(-scaled)
    w /= np.maximum(w.sum(axis=1, keepdims=True), 1e-300)
    out = []
    for row in w:
        acc: dict[str, float] = {}
        for i, val in enumerate(row):
            if val > 0.006:
                bname = segs[i][0]
                acc[bname] = acc.get(bname, 0.0) + float(val)
        s = sum(acc.values())
        out.append([(k, v / s) for k, v in acc.items()])
    return out


def _blend_1d(values: np.ndarray, centers, sigmas, names) -> list[list[tuple[str, float]]]:
    v = np.asarray(values, float)[:, None]
    c = np.asarray(centers, float)[None, :]
    s = np.asarray(sigmas, float)[None, :]
    scaled = ((v - c) / s) ** 2
    scaled -= scaled.min(axis=1, keepdims=True)
    w = np.exp(-scaled)
    w /= np.maximum(w.sum(axis=1, keepdims=True), 1e-300)
    out = []
    for row in w:
        acc: dict[str, float] = {}
        for i, val in enumerate(row):
            if val > 0.006:
                acc[names[i]] = acc.get(names[i], 0.0) + float(val)
        tot = sum(acc.values())
        out.append([(k, val / tot) for k, val in acc.items()])
    return out


def weights(name: str, points) -> list[list[tuple[str, float]]]:
    pts = np.asarray(points, float)

    rigid_map = {
        'back_crossbar':     'back_crossbar',
        'leg_back_upper':    'hip_back',
        'leg_mid_upper':     'hip_mid',
        'leg_front_upper':   'hip_front',
        'arm_upper':         'arm_shoulder',
        'body_cage':         'body_cage',
        'eye_left':          'eye_left',
        'eye_right':         'eye_right',
        'arm_forearm':       'arm_elbow',
        'claw_lower':        'claw_lower',
        'claw_upper':        'claw_upper',
        'claw_hub':          'claw_hub',
        'snuffer_bell':      'snuffer_bell',
        'fx_smoke':          'fx_smoke_bone',
        'fx_slash':          'fx_slash_bone',
        'fx_dawn_starburst': 'fx_dawn_bone',
    }
    if name in rigid_map:
        b = rigid_map[name]
        return [[(b, 1.0)] for _ in range(len(pts))]

    # Smooth 2-bone curved wrought-iron gooseneck pipe (zero fold inversion even at +38° stun curl!)
    if name == 'gooseneck':
        # Project monotonically along horizontal span from roof collar x=516 -> bell tip x=295
        return _blend_1d(
            pts[:, 0],
            centers=[470.0, 336.0],
            sigmas=[92.0, 92.0],
            names=['gooseneck_base', 'gooseneck_mid'],
        )

    # Hanging mini brass lanterns: chain segment bends gently into rigid lower brass lantern!
    if name == 'lantern_inner':
        return _blend_1d(
            pts[:, 1],
            centers=[286.0, 404.0],
            sigmas=[52.0, 58.0],
            names=['lantern_in_chain', 'lantern_in_body'],
        )
    if name == 'lantern_outer':
        return _blend_1d(
            pts[:, 1],
            centers=[316.0, 456.0],
            sigmas=[62.0, 66.0],
            names=['lantern_out_chain', 'lantern_out_body'],
        )

    # Tattered soot-cloth banners: smooth lagged 2-bone wave propagation along pennant length!
    if name == 'banner_upper':
        return _blend_segs(pts, SKIN['banner_upper'], [66.0, 68.0])
    if name == 'banner_lower':
        return _blend_segs(pts, SKIN['banner_lower'], [60.0, 64.0])

    # Lower tripod spider legs: shin on knee_* smoothly blending to flat-planted clawed foot on foot_*!
    if name == 'leg_front_lower':
        return _blend_1d(
            pts[:, 1],
            centers=[776.0, 902.0],
            sigmas=[82.0, 44.0],
            names=['knee_front', 'foot_front'],
        )
    if name == 'leg_mid_lower':
        return _blend_1d(
            pts[:, 1],
            centers=[824.0, 964.0],
            sigmas=[92.0, 42.0],
            names=['knee_mid', 'foot_mid'],
        )
    if name == 'leg_back_lower':
        return _blend_1d(
            pts[:, 1],
            centers=[786.0, 898.0],
            sigmas=[78.0, 44.0],
            names=['knee_back', 'foot_back'],
        )

    raise KeyError(f'Unknown LanternSnuffer part {name}')


# ------------------------------------------------------------------
# Post-pose kinematic solver: Host-local 2-bone Analytical IK on ALL THREE Tripod Legs!
# ------------------------------------------------------------------
def _wrap(deg: float) -> float:
    return (deg + 180.0) % 360.0 - 180.0


def _ang_deg(v) -> float:
    return math.degrees(math.atan2(float(v[1]), float(v[0])))


def _ik2_solve(sk, W, pose, b_hip: str, b_knee: str, b_end: str, target_world, bend: float = -1.0):
    """Two-bone analytic IK solved in host-local space so all 3 tripod feet stay 0.00px locked
    even when body_cage tilts or uses subtle volume-preserving squash-and-stretch."""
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


def post(P, W, f, sk):
    """Solve host-local 2-bone analytical IK for all 3 spider tripod legs + flat-planted clawed feet!
    Also optionally tracks `fx_smoke_bone` onto live world position of `bell_mouth` when requested!"""
    extra = f.extra

    # 1. Grounded 3-Leg Tripod IK (all 3 feet locked to their 3/4 ground triangle unless offset!)
    if not extra.get('disable_leg_ik', False):
        leg_specs = [
            ('hip_front', 'knee_front', 'foot_front', 'foot_front', 'foot_front_rot', -1.0),
            ('hip_mid',   'knee_mid',   'foot_mid',   'foot_mid',   'foot_mid_rot',   +1.0),
            ('hip_back',  'knee_back',  'foot_back',  'foot_back',  'foot_back_rot',  +1.0),
        ]
        for b_hip, b_knee, b_foot, key_off, key_rot, bend in leg_specs:
            off = extra.get(key_off, (0.0, 0.0))
            tgt = np.array(sk.setup[b_foot], float) + np.array(off, float)
            _ik2_solve(sk, W, P, b_hip, b_knee, b_foot, tgt, bend=bend)

        W2 = sk.world(P)
        for _, b_knee, b_foot, _, key_rot, _ in leg_specs:
            f_rot = extra.get(key_rot, 0.0)
            ang_k = _ang_deg(W2[b_knee][:2, 0])
            # Clamp local ankle counter-rotation to [-28°, +28°] so thin shin->claw mesh NEVER folds!
            rel = max(-28.0, min(28.0, _wrap(f_rot - ang_k)))
            P[b_foot] = (rel, 0.0, 0.0, 1.0, 1.0)
        W = sk.world(P)

    # 2. Optional live bell-mouth anchor for rising `fx_smoke` (smoke starts right inside the moving bell mouth,
    #    then billows straight UP in world space regardless of how the brass bell tilts!)
    smoke_anchor = extra.get('smoke_from_bell_mouth')
    if smoke_anchor is not None:
        bx, by = float(W['bell_mouth'][0, 2]), float(W['bell_mouth'][1, 2])
        sx0, sy0 = sk.setup['fx_smoke_bone']
        dx, dy = smoke_anchor
        cur = P.get('fx_smoke_bone', (0.0, 0.0, 0.0, 1.0, 1.0))
        P['fx_smoke_bone'] = (cur[0], (bx - sx0) + dx, (by - sy0) + dy, cur[3], cur[4])
