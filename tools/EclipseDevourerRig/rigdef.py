"""50-Bone V5.5 Symmetric Dual-Wing 3D-Flap Radial Feather-Fan Rig for ThingsEclipseDevourer (衔日食影兽).

Calibrated pixel-exact to `eclipse_devourer_hero_rgba.png`, `eclipse_wing_near_down_rgba.png` (scaled 0.70,
anchored dead-on hero near shoulder `(462, 444)`), `eclipse_wing_far_down_rgba.png` (scaled 0.50,
atmospheric background depth shaded, anchored dead-on hero far shoulder `(316, 434)`), & `eclipse_devourer_fx_rgba.png`:
- 21 Non-wing bones (100% preserved from V4): `root`, `body_root`, `body_ribcage`, `eclipse_core`,
  `fx_corona_bone`, `neck_0..2`, `head_upper`, `beak_tip`, `jaw_lower`, `leg_far_*`, `leg_near_*`,
  `tail_0..1`, `fx_solar_bite_bone`, `fx_eclipse_slash_bone`.
- Raised Far Wing (5 bones): `wing_far_sh` -> `wing_far_wrist` -> 3 radial primary fan bones (`wing_far_p1..p3`)
  with smooth 2D radial-distance + polar-angle Gaussian weighting (`sigma ~ 32°`).
- Downstroke Far Wing (8 bones, ONE unified seamless mesh `wing_far_down`):
  `wing_far_down_sh` -> `wing_far_down_base` -> `wing_far_down_sec` (hanging inner secondaries) &
  `wing_far_down_wrist` -> 4 radial primary fan bones (`wing_far_down_p1..p4`, `sigma ~ 24-27°`),
  swapped seamlessly at edge-on turnovers behind torso!
- Raised Near Wing (8 bones): `wing_near_sh` -> `wing_near_elbow` -> `wing_near_sec` (trailing secondary curtain)
  & `wing_near_wrist` -> 4 radial primary fan bones (`wing_near_p1..p4`, `sigma ~ 26-28°`).
- Dorsal Downstroke Near Wing (8 bones, ONE unified seamless mesh `wing_near_down`):
  `wing_down_sh` -> `wing_down_base` -> `wing_down_sec` (hanging inner secondaries) & `wing_down_wrist` ->
  4 radial primary fan bones (`wing_down_p1..p4`, `sigma ~ 23-26°`), swapped seamlessly at edge-on turnovers!
"""
from __future__ import annotations

import numpy as np

NAME = 'eclipse_devourer'
ORIGIN = (495, 1089)
VIEW = dict(scale=0.33, W=720, H=480, ox=360, oy=430)

# Exact back-to-front slot draw order (19 slots: wing_far_down right after wing_far_upper, wing_near_down right after wing_near_upper!)
ORDER = [
    'wing_far_lower',
    'wing_far_upper',
    'wing_far_down',
    'tail_fan',
    'leg_far_lower',
    'leg_far_upper',
    'leg_near_lower',
    'leg_near_upper',
    'body_ribcage',
    'fx_corona_ring',
    'eclipse_core',
    'neck',
    'jaw_lower',
    'head_upper',
    'wing_near_lower',
    'wing_near_upper',
    'wing_near_down',
    'fx_solar_bite',
    'fx_eclipse_slash',
]

GLOW_OF: dict[str, str] = {}
GLOW_ALPHA = 0.90
GLOW_SCALE = 0.5

ADDITIVE_SLOTS: set[str] = set()

HIDDEN_AT_REST = (
    'fx_corona_ring',
    'fx_solar_bite',
    'fx_eclipse_slash',
)

NULL_ATTACHMENT_AT_SETUP = ('wing_near_down', 'wing_far_down')
ATTACHMENT_SWAPPED_SLOTS = (
    'wing_far_upper', 'wing_far_lower', 'wing_far_down',
    'wing_near_upper', 'wing_near_lower', 'wing_near_down',
)

FORCE_RGBA_SLOTS = (
    'fx_corona_ring',
    'fx_solar_bite',
    'fx_eclipse_slash',
    'eclipse_core',
)

CHAINS: dict = {}

SPACING = {
    'wing_far_lower':   24,
    'wing_far_upper':   24,
    'wing_far_down':    24,
    'tail_fan':         24,
    'leg_far_lower':    20,
    'leg_far_upper':    20,
    'leg_near_lower':   20,
    'leg_near_upper':   20,
    'body_ribcage':     26,
    'fx_corona_ring':   24,
    'eclipse_core':     20,
    'neck':             20,
    'jaw_lower':        18,
    'head_upper':       22,
    'wing_near_lower':  26,
    'wing_near_upper':  24,
    'wing_near_down':   24,
    'fx_solar_bite':    28,
    'fx_eclipse_slash': 28,
}

# 50 Bones (source pixel coords -> Spine Y-up via ORIGIN = (495, 1089))
BONES = [
    ('root',                 None,               ORIGIN),
    ('body_root',            'root',             (468, 590)),
    ('body_ribcage',         'body_root',        (462, 575)),

    # Floating hollow-chest solar eclipse orb + dead-concentric solar corona ring
    ('eclipse_core',         'body_ribcage',     (430, 607)),
    ('fx_corona_bone',       'eclipse_core',     (430, 607)),

    # 3-Bone Thick Armored Segmented Condor Neck + Compact Hooked Eagle Skull + Hinged Jaw
    ('neck_0',               'body_ribcage',     (368, 466)),
    ('neck_1',               'neck_0',           (274, 502)),
    ('neck_2',               'neck_1',           (242, 578)),
    ('head_upper',           'neck_2',           (218, 616)),
    ('beak_tip',             'head_upper',       (102, 678)),
    ('jaw_lower',            'head_upper',       (182, 650)),

    # Far/Left Raised Broad Condor Wing (5 bones: shoulder -> wrist -> 3 radial primary fan bones!)
    ('wing_far_sh',          'body_ribcage',     (316, 434)),
    ('wing_far_wrist',       'wing_far_sh',      (248, 376)),
    ('wing_far_p1',          'wing_far_wrist',   (142, 232)),
    ('wing_far_p2',          'wing_far_wrist',   (222, 198)),
    ('wing_far_p3',          'wing_far_wrist',   (294, 246)),

    # Far/Left Downstroke Broad Condor Wing (8 bones: shoulder -> base -> hanging secondaries + wrist -> 4 radial primaries!)
    ('wing_far_down_sh',     'body_ribcage',        (316, 434)),
    ('wing_far_down_base',   'wing_far_down_sh',    (225, 486)),
    ('wing_far_down_sec',    'wing_far_down_base',  (232, 594)),
    ('wing_far_down_wrist',  'wing_far_down_base',  (136, 451)),
    ('wing_far_down_p1',     'wing_far_down_wrist', (37, 597)),
    ('wing_far_down_p2',     'wing_far_down_wrist', (54, 610)),
    ('wing_far_down_p3',     'wing_far_down_wrist', (71, 614)),
    ('wing_far_down_p4',     'wing_far_down_wrist', (105, 606)),

    # Near/Right Raised Eagle Wing (8 bones: shoulder -> elbow -> trailing secondary curtain + wrist -> 4 radial primaries!)
    ('wing_near_sh',         'body_ribcage',     (462, 444)),
    ('wing_near_elbow',      'wing_near_sh',     (588, 376)),
    ('wing_near_sec',        'wing_near_elbow',  (665, 456)),
    ('wing_near_wrist',      'wing_near_elbow',  (602, 238)),
    ('wing_near_p1',         'wing_near_wrist',  (756, 152)),
    ('wing_near_p2',         'wing_near_wrist',  (798, 214)),
    ('wing_near_p3',         'wing_near_wrist',  (812, 286)),
    ('wing_near_p4',         'wing_near_wrist',  (768, 356)),

    # Near/Right Dorsal Downstroke Eagle Wing (8 bones: shoulder -> base -> hanging secondaries + wrist -> 4 radial primaries!)
    ('wing_down_sh',         'body_ribcage',     (462, 444)),
    ('wing_down_base',       'wing_down_sh',     (587, 513)),
    ('wing_down_sec',        'wing_down_base',   (535, 650)),
    ('wing_down_wrist',      'wing_down_base',   (711, 468)),
    ('wing_down_p1',         'wing_down_wrist',  (856, 668)),
    ('wing_down_p2',         'wing_down_wrist',  (834, 712)),
    ('wing_down_p3',         'wing_down_wrist',  (794, 738)),
    ('wing_down_p4',         'wing_down_wrist',  (730, 742)),

    # Far/Left Heavy Harpy Leg (hip -> knee -> ankle)
    ('leg_far_hip',          'body_ribcage',     (454, 738)),
    ('leg_far_knee',         'leg_far_hip',      (448, 804)),
    ('leg_far_ankle',        'leg_far_knee',     (376, 848)),

    # Near/Right Heavy Harpy Leg (hip -> knee -> ankle)
    ('leg_near_hip',         'body_ribcage',     (564, 708)),
    ('leg_near_knee',        'leg_near_hip',     (562, 812)),
    ('leg_near_ankle',       'leg_near_knee',    (536, 872)),

    # Broad Tail Fan + Serrated Stone-Bone Spine (2-Bone Rudder Flex!)
    ('tail_0',               'body_ribcage',     (612, 654)),
    ('tail_1',               'tail_0',           (724, 774)),

    # Two Free-Space Painterly VFX Bones
    ('fx_solar_bite_bone',   'root',             (106, 668)),
    ('fx_eclipse_slash_bone','root',             (110, 690)),
]

SKIN = {
    'wing_far_lower':   [
        ('wing_far_wrist', (248, 376), (222, 198)),
        ('wing_far_p1',    (142, 232), (82, 118)),
        ('wing_far_p2',    (222, 198), (195, 55)),
        ('wing_far_p3',    (294, 246), (326, 130)),
    ],
    'wing_far_upper':   [('wing_far_sh', (316, 434), (248, 376))],
    'wing_far_down':    [
        ('wing_far_down_sh',    (316, 434), (225, 486)),
        ('wing_far_down_base',  (225, 486), (136, 451)),
        ('wing_far_down_sec',   (232, 594), (242, 680)),
        ('wing_far_down_wrist', (136, 451), (54, 610)),
        ('wing_far_down_p1',    (37, 597),  (-70, 755)),
        ('wing_far_down_p2',    (54, 610),  (-35, 783)),
        ('wing_far_down_p3',    (71, 614),  (1, 791)),
        ('wing_far_down_p4',    (105, 606), (76, 762)),
    ],
    'tail_fan':         [
        ('tail_0', (612, 654), (724, 774)),
        ('tail_1', (724, 774), (890, 950)),
    ],
    'leg_far_upper':    [('leg_far_hip', (454, 738), (448, 804))],
    'leg_far_lower':    [
        ('leg_far_knee',  (448, 804), (376, 848)),
        ('leg_far_ankle', (376, 848), (320, 902)),
    ],
    'leg_near_upper':   [('leg_near_hip', (564, 708), (562, 812))],
    'leg_near_lower':   [
        ('leg_near_knee',  (562, 812), (536, 872)),
        ('leg_near_ankle', (536, 872), (520, 990)),
    ],
    'body_ribcage':     [('body_ribcage', (462, 575), (420, 460))],
    'fx_corona_ring':   [('fx_corona_bone', (430, 607), (430, 525))],
    'eclipse_core':     [('eclipse_core', (430, 607), (430, 563))],
    'neck':             [
        ('neck_0', (368, 466), (274, 502)),
        ('neck_1', (274, 502), (242, 578)),
        ('neck_2', (242, 578), (218, 616)),
    ],
    'jaw_lower':        [('jaw_lower', (182, 650), (116, 732))],
    'head_upper':       [('head_upper', (218, 616), (76, 682))],
    'wing_near_lower':  [
        ('wing_near_wrist', (602, 238), (798, 214)),
        ('wing_near_p1',    (756, 152), (998, 28)),
        ('wing_near_p2',    (798, 214), (996, 178)),
        ('wing_near_p3',    (812, 286), (955, 315)),
        ('wing_near_p4',    (768, 356), (866, 428)),
    ],
    'wing_near_upper':  [
        ('wing_near_sh',    (462, 444), (588, 376)),
        ('wing_near_elbow', (588, 376), (602, 238)),
        ('wing_near_sec',   (665, 456), (756, 540)),
    ],
    'wing_near_down':   [
        ('wing_down_sh',    (462, 444), (587, 513)),
        ('wing_down_base',  (587, 513), (711, 468)),
        ('wing_down_sec',   (535, 650), (505, 760)),
        ('wing_down_wrist', (711, 468), (834, 712)),
        ('wing_down_p1',    (856, 668), (1006, 867)),
        ('wing_down_p2',    (834, 712), (956, 914)),
        ('wing_down_p3',    (794, 738), (901, 923)),
        ('wing_down_p4',    (730, 742), (777, 874)),
    ],
    'fx_solar_bite':    [('fx_solar_bite_bone', (106, 668), (56, 535))],
    'fx_eclipse_slash': [('fx_eclipse_slash_bone', (110, 690), (35, 690))],
}


def _smoothstep(x: np.ndarray, edge0: float, edge1: float) -> np.ndarray:
    u = np.clip((x - edge0) / max(edge1 - edge0, 1e-6), 0.0, 1.0)
    return u * u * (3.0 - 2.0 * u)


def _gauss_norm(values: np.ndarray, centers, sigmas) -> np.ndarray:
    v = np.asarray(values, float)[:, None]
    c = np.asarray(centers, float)[None, :]
    s = np.asarray(sigmas, float)[None, :]
    scaled = ((v - c) / s) ** 2
    scaled -= scaled.min(axis=1, keepdims=True)
    w = np.exp(-scaled)
    return w / np.maximum(w.sum(axis=1, keepdims=True), 1e-300)


def _gauss_ang_norm(ang_deg: np.ndarray, centers_deg, sigmas_deg) -> np.ndarray:
    a = np.asarray(ang_deg, float)[:, None]
    c = np.asarray(centers_deg, float)[None, :]
    s = np.asarray(sigmas_deg, float)[None, :]
    diff = (a - c + 180.0) % 360.0 - 180.0
    scaled = (diff / s) ** 2
    scaled -= scaled.min(axis=1, keepdims=True)
    w = np.exp(-scaled)
    return w / np.maximum(w.sum(axis=1, keepdims=True), 1e-300)


def _pack_weights(w_mat: np.ndarray, names: list[str], thresh: float = 0.005) -> list[list[tuple[str, float]]]:
    out = []
    for row in w_mat:
        acc: dict[str, float] = {}
        for i, val in enumerate(row):
            if val > thresh:
                acc[names[i]] = acc.get(names[i], 0.0) + float(val)
        if not acc:
            bi = int(np.argmax(row))
            acc[names[bi]] = 1.0
        tot = sum(acc.values())
        out.append([(k, val / tot) for k, val in acc.items()])
    return out


def _blend_1d(values: np.ndarray, centers, sigmas, names) -> list[list[tuple[str, float]]]:
    return _pack_weights(_gauss_norm(values, centers, sigmas), list(names))


def weights(name: str, points) -> list[list[tuple[str, float]]]:
    pts = np.asarray(points, float)
    px, py = pts[:, 0], pts[:, 1]

    rigid_map = {
        'wing_far_upper':   'wing_far_sh',
        'leg_far_upper':    'leg_far_hip',
        'leg_near_upper':   'leg_near_hip',
        'jaw_lower':        'jaw_lower',
        'head_upper':       'head_upper',
        'body_ribcage':     'body_ribcage',
        'fx_corona_ring':   'fx_corona_bone',
        'eclipse_core':     'eclipse_core',
        'fx_solar_bite':    'fx_solar_bite_bone',
        'fx_eclipse_slash': 'fx_eclipse_slash_bone',
    }
    if name in rigid_map:
        b = rigid_map[name]
        return [[(b, 1.0)] for _ in range(len(pts))]

    # 3-Bone Thick Armored Segmented Condor Neck (monotonic diagonal arc from collar (368,466) -> occiput (218,616))
    if name == 'neck':
        s = (368.0 - px) * 0.72 + (py - 466.0) * 0.69
        return _blend_1d(s, centers=[24.0, 108.0, 186.0], sigmas=[68.0, 70.0, 70.0], names=['neck_0', 'neck_1', 'neck_2'])

    # Far Outer Wing: 2D Radial-Distance + Polar-Angle Gaussian Fan (`wing_far_wrist` -> `wing_far_p1/p2/p3`)!
    # Wrist at (248, 376): p1=126.4°, p2=98.3°, p3=70.5°. Generous 32° angular sigma prevents all inversions!
    if name == 'wing_far_lower':
        dx = px - 248.0
        dy = 376.0 - py  # Spine Y-up
        dist = np.hypot(dx, dy)
        ang = np.degrees(np.arctan2(dy, dx))
        t_fan = 0.94 * _smoothstep(dist, 52.0, 182.0) * _smoothstep(ang, 48.0, 68.0)
        w_ang = _gauss_ang_norm(ang, centers_deg=[126.4, 98.3, 70.5], sigmas_deg=[33.0, 31.0, 33.0])
        w_mat = np.column_stack([1.0 - t_fan, t_fan[:, None] * w_ang])
        return _pack_weights(w_mat, ['wing_far_wrist', 'wing_far_p1', 'wing_far_p2', 'wing_far_p3'])

    # Downstroke Far Wing (`wing_far_down`, ONE unified seamless mesh, 8 bones — mirror of `wing_near_down`!):
    # Shoulder (316,434) -> Elbow (225,486) -> Wrist (136,451); inner hanging secondaries -> `wing_far_down_sec` (232,594);
    # 5 downward-left sweeping outer primaries -> `wing_far_down_p1..p4` (-124.1°, -117.3°, -111.7°, -101.3°) with generous sigmas!
    # Monotonic arm progression along `-px` + branch-cut-free unwrap around -110° -> 0 inversions at all angles!
    if name == 'wing_far_down':
        dx_w = px - 136.0
        dy_w = 451.0 - py  # Spine Y-up
        dist_w = np.hypot(dx_w, dy_w)
        ang_w = np.degrees(np.arctan2(dy_w, dx_w))

        # Leading-edge limestone arm curve height y_arm(x): (316,434) -> (225,486) -> (136,451)
        y_arm_in = 434.0 + 0.571 * np.maximum(0.0, 316.0 - px)
        y_arm_out = 486.0 - 0.393 * (225.0 - px)
        y_arm = np.where(px >= 225.0, y_arm_in, y_arm_out)
        d_below = py - y_arm

        # Unwrap polar angle cleanly around primary center (-110°) -> zero branch-cut discontinuity!
        ang_w_u = ((ang_w + 110.0 + 180.0) % 360.0 - 180.0) - 110.0

        # Strictly monotonic smooth arm backbone weights from shoulder (316) -> elbow (225) -> wrist (136)
        w_arm = _gauss_norm(px, centers=[326.0, 225.0, 136.0], sigmas=[84.0, 86.0, 90.0])

        # Complementary angular gate between inner secondary curtain (ang_w_u > -80°) and outer primary fan (ang_w_u < -80°)
        gate_prim = _smoothstep(-ang_w_u, 64.0, 96.0) * _smoothstep(-px, -225.0, -148.0)
        t_sec = 0.82 * _smoothstep(d_below, 48.0, 145.0) * (1.0 - gate_prim)
        t_prim = 0.94 * _smoothstep(dist_w, 56.0, 160.0) * gate_prim

        tot_sp = t_sec + t_prim
        scale_sp = np.where(tot_sp > 0.94, 0.94 / np.maximum(tot_sp, 1e-6), 1.0)
        t_sec *= scale_sp
        t_prim *= scale_sp
        rem = 1.0 - (t_sec + t_prim)

        w_ang = _gauss_ang_norm(ang_w, centers_deg=[-124.1, -117.3, -111.7, -101.3], sigmas_deg=[26.0, 24.0, 24.0, 27.0])

        w_mat = np.column_stack([
            rem * w_arm[:, 0],
            rem * w_arm[:, 1],
            t_sec,
            rem * w_arm[:, 2],
            t_prim[:, None] * w_ang,
        ])
        return _pack_weights(
            w_mat,
            [
                'wing_far_down_sh', 'wing_far_down_base', 'wing_far_down_sec', 'wing_far_down_wrist',
                'wing_far_down_p1', 'wing_far_down_p2', 'wing_far_down_p3', 'wing_far_down_p4',
            ],
        )

    # Near Raised Upper Wing: Limestone arm (`wing_near_sh -> wing_near_elbow`) + trailing feathered curtain (`wing_near_sec`)!
    if name == 'wing_near_upper':
        s_arm = (px - 462.0) * 0.562 + (444.0 - py) * 0.827
        d_trail = (px - 462.0) * 0.827 + (py - 444.0) * 0.562
        w_arm = _gauss_norm(s_arm, centers=[58.0, 198.0], sigmas=[118.0, 120.0])
        w_sec = 0.84 * _smoothstep(d_trail, 102.0, 260.0) * _smoothstep(s_arm, -10.0, 115.0)
        w_mat = np.column_stack([w_arm[:, 0] * (1.0 - w_sec), w_arm[:, 1] * (1.0 - w_sec), w_sec])
        return _pack_weights(w_mat, ['wing_near_sh', 'wing_near_elbow', 'wing_near_sec'])

    # Near Raised Outer Wing: 2D Radial-Distance + Polar-Angle Gaussian Fan (`wing_near_wrist` -> `wing_near_p1..p4`)!
    # Wrist at (602, 238): p1=+29.2°, p2=+7.0°, p3=-12.9°, p4=-35.4°. Wrist spur & cut-seam stay rock-solid on wrist!
    if name == 'wing_near_lower':
        dx = px - 602.0
        dy = 238.0 - py  # Spine Y-up
        dist = np.hypot(dx, dy)
        ang = np.degrees(np.arctan2(dy, dx))
        t_fan = 0.94 * _smoothstep(dist, 68.0, 215.0)
        w_ang = _gauss_ang_norm(ang, centers_deg=[29.2, 7.0, -12.9, -35.4], sigmas_deg=[28.0, 26.0, 26.0, 28.0])
        w_mat = np.column_stack([1.0 - t_fan, t_fan[:, None] * w_ang])
        return _pack_weights(
            w_mat,
            ['wing_near_wrist', 'wing_near_p1', 'wing_near_p2', 'wing_near_p3', 'wing_near_p4'],
        )

    # Dorsal Downstroke Near Wing (`wing_near_down`, ONE unified seamless mesh, 8 bones!):
    # Shoulder (462,444) -> Elbow (587,513) -> Wrist (711,468); inner hanging secondaries -> `wing_down_sec` (535,650);
    # 5 downward-sweeping outer primaries -> `wing_down_p1..p4` (-54.1°, -63.2°, -72.9°, -86.0°) with generous sigmas!
    # Purely monotonic arm progression (ZERO circular pinch ring around shoulder!) -> 0 inversions at all angles!
    if name == 'wing_near_down':
        dx_w = px - 711.0
        dy_w = 468.0 - py  # Spine Y-up
        dist_w = np.hypot(dx_w, dy_w)
        ang_w = np.degrees(np.arctan2(dy_w, dx_w))

        # Leading-edge limestone arm curve height y_arm(x): (462,444) -> (587,513) -> (711,468)
        y_arm_in = 444.0 + 0.552 * np.maximum(0.0, px - 462.0)
        y_arm_out = 513.0 - 0.363 * (px - 587.0)
        y_arm = np.where(px <= 587.0, y_arm_in, y_arm_out)
        d_below = py - y_arm

        # Unwrap polar angle around primary center (-70°) so left-of-wrist points (+178°/-176°) stay smoothly at ~-180°!
        ang_w_u = ((ang_w + 70.0 + 180.0) % 360.0 - 180.0) - 70.0

        # Strictly monotonic smooth arm backbone weights across shoulder -> elbow -> wrist
        w_arm = _gauss_norm(px, centers=[448.0, 587.0, 711.0], sigmas=[114.0, 116.0, 122.0])

        # Complementary angular gate between inner secondary curtain (ang_w_u < -100°) and outer primary fan (ang_w_u > -100°)
        gate_prim = _smoothstep(ang_w_u, -116.0, -84.0) * _smoothstep(px, 590.0, 695.0)
        t_sec = 0.82 * _smoothstep(d_below, 68.0, 198.0) * (1.0 - gate_prim)
        t_prim = 0.94 * _smoothstep(dist_w, 76.0, 218.0) * gate_prim

        tot_sp = t_sec + t_prim
        scale_sp = np.where(tot_sp > 0.94, 0.94 / np.maximum(tot_sp, 1e-6), 1.0)
        t_sec *= scale_sp
        t_prim *= scale_sp
        rem = 1.0 - (t_sec + t_prim)

        w_ang = _gauss_ang_norm(ang_w, centers_deg=[-54.1, -63.2, -72.9, -86.0], sigmas_deg=[25.0, 23.0, 23.0, 26.0])

        w_mat = np.column_stack([
            rem * w_arm[:, 0],
            rem * w_arm[:, 1],
            t_sec,
            rem * w_arm[:, 2],
            t_prim[:, None] * w_ang,
        ])
        return _pack_weights(
            w_mat,
            [
                'wing_down_sh', 'wing_down_base', 'wing_down_sec', 'wing_down_wrist',
                'wing_down_p1', 'wing_down_p2', 'wing_down_p3', 'wing_down_p4',
            ],
        )

    # Heavy Raptor Lower Legs: limestone shin (knee) blending smoothly into massive obsidian talon cluster (ankle)
    if name == 'leg_far_lower':
        proj = (448.0 - px) * 0.805 + (py - 804.0) * 0.594
        return _blend_1d(proj, centers=[26.0, 112.0], sigmas=[50.0, 54.0], names=['leg_far_knee', 'leg_far_ankle'])

    if name == 'leg_near_lower':
        return _blend_1d(py, centers=[830.0, 916.0], sigmas=[48.0, 56.0], names=['leg_near_knee', 'leg_near_ankle'])

    # Broad Tail Fan + Serrated Spine: 2-BONE RUDDER FLEX (`tail_0 -> tail_1`)!
    if name == 'tail_fan':
        proj = (px - 612.0) * 0.684 + (py - 654.0) * 0.730
        return _blend_1d(proj, centers=[68.0, 274.0], sigmas=[118.0, 126.0], names=['tail_0', 'tail_1'])

    raise KeyError(f'Unknown EclipseDevourer V5 part {name}')


def post(P, W, f, sk):
    """Hovering aerial post-solver:
    Tracks `fx_solar_bite_bone` onto the live world position of `beak_tip` so golden solar flares
    burst straight across the moving eagle beak during `solar_bite`, `eclipse_ascend`, `eclipse_rend`, `solar_exhale`!"""
    extra = f.extra
    bite_off = extra.get('bite_from_beak')
    if bite_off is not None:
        bx, by = float(W['beak_tip'][0, 2]), float(W['beak_tip'][1, 2])
        sx0, sy0 = sk.setup['fx_solar_bite_bone']
        dx, dy = bite_off
        cur = P.get('fx_solar_bite_bone', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
        if len(cur) == 5:
            P['fx_solar_bite_bone'] = (cur[0], (bx - sx0) + dx, (by - sy0) + dy, cur[3], cur[4], 0.0, 0.0)
        else:
            P['fx_solar_bite_bone'] = (cur[0], (bx - sx0) + dx, (by - sy0) + dy, cur[3], cur[4], cur[5], cur[6])
