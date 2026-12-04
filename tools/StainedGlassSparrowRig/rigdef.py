"""36-Bone V2 Symmetric Dual-Face 3D-Flap Radial Feather-Fan Rig for ThingsStainedGlassSparrow (彩窗残翼).

Matches the exact Owl Magistrate + Eclipse Devourer V5.5 3D dual-face wing-flapping architecture:
- `wing_near_up` (7 bones: shoulder -> elbow -> trailing secondaries & wrist -> 3 radial primary fan bones)
  <-> `wing_near_down` (7 bones: shoulder -> base -> hanging secondaries & wrist -> 3 radial primary fan bones),
  anchored dead-on `(580, 558)` and swapped seamlessly via Spine 4.2 stepped `slot.attachment` timelines at edge-on turnovers!
- `wing_far_up` (5 bones: shoulder -> wrist -> 3 radial primary fan bones)
  <-> `wing_far_down` (7 bones: shoulder -> base -> hanging secondaries & wrist -> 3 radial primary fan bones),
  anchored dead-on `(490, 580)` behind torso & head!
- 2-Bone gyroscopic raptor `neck -> head`, 2-bone asynchronous dangling talons (`leg_*_hip -> leg_*_ankle`),
  2-bone spreading tail rudder (`tail_0 -> tail_1`), volume-preserving `torso` breathing squash/stretch,
  hover-inverse `ground_shadow`, and world-space stained-glass shatter landing solver in `die`!
"""
from __future__ import annotations

import json
import math
from pathlib import Path
import numpy as np

HERE = Path(__file__).resolve().parent
_JOINTS_PATH = HERE / 'parts' / 'joints.json'
_J = json.loads(_JOINTS_PATH.read_text('utf-8')) if _JOINTS_PATH.exists() else None

NAME = 'stained_glass_sparrow'
ORIGIN = (520, 1130)
VIEW = dict(scale=0.30, W=640, H=440, ox=360, oy=380)

ORDER = [
    'ground_shadow',
    'refract_halo',
    'wing_far_up',
    'wing_far_down',
    'tail',
    'far_leg',
    'near_leg',
    'torso',
    'head',
    'wing_near_up',
    'wing_near_down',
    'prism_slash',
]

GLOW_OF = {
    'rose_glow': 'torso',
    'eye_glow': 'head',
}
GLOW_ALPHA = 0.90
GLOW_SCALE = 0.90

ADDITIVE_SLOTS = (
    'refract_halo',
    'rose_glow',
    'eye_glow',
    'prism_slash',
)

HIDDEN_AT_REST = (
    'refract_halo',
    'prism_slash',
)

NULL_ATTACHMENT_AT_SETUP = ('wing_near_down', 'wing_far_down')
ATTACHMENT_SWAPPED_SLOTS = (
    'wing_near_up', 'wing_near_down',
    'wing_far_up', 'wing_far_down',
)

SPACING = {
    'ground_shadow': 40,
    'refract_halo': 64,
    'wing_far_up': 26,
    'wing_far_down': 26,
    'tail': 24,
    'far_leg': 20,
    'near_leg': 20,
    'torso': 26,
    'head': 22,
    'wing_near_up': 26,
    'wing_near_down': 26,
    'prism_slash': 28,
}


def _pt(group: str, key: str) -> tuple[float, float]:
    assert _J is not None, f'Run extract_parts.py first so {_JOINTS_PATH} exists!'
    return (float(_J[group][key][0]), float(_J[group][key][1]))


# 36 Bones in 1200x1200 V4 Glory hero canvas coordinates
BONES = [
    ('root',               None,               ORIGIN),
    ('ground_shadow',      'root',             (520, 1130)),
    ('body_root',          'root',             (485, 675)),
    ('torso',              'body_root',        (485, 675)),
    ('refract_halo',       'torso',            (475, 655)),

    # 2-Bone Steady Avian Neck + Bronze-Crested Head
    ('neck',               'torso',            (412, 572)),
    ('head',               'neck',             (348, 528)),

    # 2-Bone Spreading Forked Stained-Glass Swallow Tail
    ('tail_0',             'torso',            (648, 772)),
    ('tail_1',             'tail_0',           (785, 865)),

    # 2-Bone Tucked Little Songbird Feet (far & near)
    ('leg_far_hip',        'torso',            (508, 796)),
    ('leg_far_ankle',      'leg_far_hip',      (474, 855)),
    ('leg_near_hip',       'torso',            (572, 794)),
    ('leg_near_ankle',     'leg_near_hip',     (540, 862)),

    # Raised Near Wing (`wing_near_up`, 7 bones: shoulder -> elbow -> sec & wrist -> p1..p3!)
    ('wing_near_sh',       'torso',            _pt('wing_near_up', 'sh')),
    ('wing_near_elbow',    'wing_near_sh',     _pt('wing_near_up', 'elbow')),
    ('wing_near_sec',      'wing_near_elbow',  _pt('wing_near_up', 'sec')),
    ('wing_near_wrist',    'wing_near_elbow',  _pt('wing_near_up', 'wrist')),
    ('wing_near_p1',       'wing_near_wrist',  _pt('wing_near_up', 'p1')),
    ('wing_near_p2',       'wing_near_wrist',  _pt('wing_near_up', 'p2')),
    ('wing_near_p3',       'wing_near_wrist',  _pt('wing_near_up', 'p3')),

    # Dorsal Downstroke Near Wing (`wing_near_down`, 7 bones: shoulder -> base -> sec & wrist -> p1..p3!)
    ('wing_down_sh',       'torso',            _pt('wing_near_down', 'sh')),
    ('wing_down_base',     'wing_down_sh',     _pt('wing_near_down', 'base')),
    ('wing_down_sec',      'wing_down_base',   _pt('wing_near_down', 'sec')),
    ('wing_down_wrist',    'wing_down_base',   _pt('wing_near_down', 'wrist')),
    ('wing_down_p1',       'wing_down_wrist',  _pt('wing_near_down', 'p1')),
    ('wing_down_p2',       'wing_down_wrist',  _pt('wing_near_down', 'p2')),
    ('wing_down_p3',       'wing_down_wrist',  _pt('wing_near_down', 'p3')),

    # Raised Far Wing (`wing_far_up`, 5 bones: shoulder -> wrist -> p1..p3!)
    ('wing_far_sh',        'torso',            _pt('wing_far_up', 'sh')),
    ('wing_far_wrist',     'wing_far_sh',      _pt('wing_far_up', 'wrist')),
    ('wing_far_p1',        'wing_far_wrist',   _pt('wing_far_up', 'p1')),
    ('wing_far_p2',        'wing_far_wrist',   _pt('wing_far_up', 'p2')),
    ('wing_far_p3',        'wing_far_wrist',   _pt('wing_far_up', 'p3')),

    # Dorsal Downstroke Far Wing (`wing_far_down`, 7 bones: shoulder -> base -> sec & wrist -> p1..p3!)
    ('wing_far_down_sh',   'torso',              _pt('wing_far_down', 'sh')),
    ('wing_far_down_base', 'wing_far_down_sh',   _pt('wing_far_down', 'base')),
    ('wing_far_down_sec',  'wing_far_down_base', _pt('wing_far_down', 'sec')),
    ('wing_far_down_wrist','wing_far_down_base', _pt('wing_far_down', 'wrist')),
    ('wing_far_down_p1',   'wing_far_down_wrist',_pt('wing_far_down', 'p1')),
    ('wing_far_down_p2',   'wing_far_down_wrist',_pt('wing_far_down', 'p2')),
    ('wing_far_down_p3',   'wing_far_down_wrist',_pt('wing_far_down', 'p3')),

    # Prismatic Wing-Slash Crescent FX
    ('prism_slash',        'body_root',        (315, 565)),
]

SKIN = {
    'ground_shadow':  [('ground_shadow', (360, 1130), (680, 1130))],
    'refract_halo':   [('refract_halo', (475, 920), (475, 390))],
    'torso':          [('torso', (365, 585), (650, 790))],
    'head':           [('neck', (412, 572), (348, 528)), ('head', (348, 528), (205, 548))],
    'tail':           [('tail_0', (648, 772), (785, 865)), ('tail_1', (785, 865), (960, 925))],
    'far_leg':        [('leg_far_hip', (508, 796), (474, 855)), ('leg_far_ankle', (474, 855), (452, 882))],
    'near_leg':       [('leg_near_hip', (572, 794), (540, 862)), ('leg_near_ankle', (540, 862), (518, 888))],
    'wing_near_up':   [('wing_near_sh', _pt('wing_near_up', 'sh'), _pt('wing_near_up', 'wrist'))],
    'wing_near_down': [('wing_down_sh', _pt('wing_near_down', 'sh'), _pt('wing_near_down', 'wrist'))],
    'wing_far_up':    [('wing_far_sh', _pt('wing_far_up', 'sh'), _pt('wing_far_up', 'wrist'))],
    'wing_far_down':  [('wing_far_down_sh', _pt('wing_far_down', 'sh'), _pt('wing_far_down', 'wrist'))],
    'prism_slash':    [('prism_slash', (195, 390), (195, 745))],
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


def _pack_weights(w_mat: np.ndarray, names: list[str], thresh: float = 0.006) -> list[list[tuple[str, float]]]:
    out = []
    for row in w_mat:
        acc: dict[str, float] = {}
        for i, val in enumerate(row):
            if val > thresh:
                acc[names[i]] = acc.get(names[i], 0.0) + float(val)
        if not acc:
            acc[names[int(np.argmax(row))]] = 1.0
        tot = sum(acc.values())
        out.append([(k, val / tot) for k, val in acc.items()])
    return out


def _blend_axis(points, p0, p1, names, centers, sigmas):
    pts = np.asarray(points, float)
    a = np.asarray(p0, float)
    b = np.asarray(p1, float)
    d = b - a
    L = max(float(np.hypot(d[0], d[1])), 1e-6)
    u = ((pts - a) @ d) / (L * L)
    return _pack_weights(_gauss_norm(u, centers, sigmas), list(names))


def _deg_from(origin_pt, target_pt) -> float:
    return math.degrees(math.atan2(origin_pt[1] - target_pt[1], target_pt[0] - origin_pt[0]))


def weights(name: str, points) -> list[list[tuple[str, float]]]:
    pts = np.asarray(points, float)
    px, py = pts[:, 0], pts[:, 1]

    rigid = {
        'ground_shadow': 'ground_shadow',
        'refract_halo':  'refract_halo',
        'torso':         'torso',
        'prism_slash':   'prism_slash',
    }
    if name in rigid:
        b = rigid[name]
        return [[(b, 1.0)] for _ in range(len(pts))]

    # 2-Bone Steady Avian Neck -> Head
    if name == 'head':
        return _blend_axis(pts, (424.0, 584.0), (285.0, 520.0), ['neck', 'head'], [0.12, 0.72], [0.42, 0.44])

    # 2-Bone Spreading Forked Swallow Tail
    if name == 'tail':
        return _blend_axis(pts, (648.0, 772.0), (960.0, 925.0), ['tail_0', 'tail_1'], [0.20, 0.78], [0.38, 0.38])

    # 2-Bone Tucked Songbird Feet (hip -> ankle/toes)
    if name == 'far_leg':
        return _blend_axis(pts, (508.0, 796.0), (452.0, 882.0), ['leg_far_hip', 'leg_far_ankle'], [0.18, 0.78], [0.36, 0.38])
    if name == 'near_leg':
        return _blend_axis(pts, (572.0, 794.0), (518.0, 888.0), ['leg_near_hip', 'leg_near_ankle'], [0.18, 0.78], [0.36, 0.38])

    # 1. Raised Near Wing (`wing_near_up`, 7 bones: sh -> elbow -> sec & wrist -> radial p1/p2/p3!)
    if name == 'wing_near_up':
        sh = _pt('wing_near_up', 'sh')
        el = _pt('wing_near_up', 'elbow')
        wr = _pt('wing_near_up', 'wrist')
        p1, p2, p3 = _pt('wing_near_up', 'p1'), _pt('wing_near_up', 'p2'), _pt('wing_near_up', 'p3')

        # Monotonic arm progression from sh -> wr
        ax_d = np.array([wr[0] - sh[0], wr[1] - sh[1]], float)
        L_arm = max(float(np.hypot(ax_d[0], ax_d[1])), 1e-6)
        u_dir = ax_d / L_arm
        # Perpendicular trailing direction (down-right from leading spar)
        t_dir = np.array([-u_dir[1], u_dir[0]], float)
        if t_dir[1] < 0:
            t_dir = -t_dir
        rel = pts - np.array(sh, float)
        s_arm = rel @ u_dir
        d_trail = rel @ t_dir

        w_arm = _gauss_norm(s_arm, centers=[20.0, L_arm * 0.50, L_arm], sigmas=[95.0, 100.0, 115.0])

        dx_w = px - wr[0]
        dy_w = wr[1] - py  # Spine Y-up
        dist_w = np.hypot(dx_w, dy_w)
        ang_w = np.degrees(np.arctan2(dy_w, dx_w))
        a1, a2, a3 = _deg_from(wr, p1), _deg_from(wr, p2), _deg_from(wr, p3)

        # Complementary gates: outer primary fan vs inner trailing secondary feathers!
        gate_prim = _smoothstep(s_arm, L_arm * 0.52, L_arm * 1.05)
        t_prim = 0.92 * _smoothstep(dist_w, 65.0, 200.0) * gate_prim
        t_sec = 0.80 * _smoothstep(d_trail, 62.0, 185.0) * (1.0 - gate_prim)
        tot = t_sec + t_prim
        sc = np.where(tot > 0.92, 0.92 / np.maximum(tot, 1e-6), 1.0)
        t_sec *= sc
        t_prim *= sc
        rem = 1.0 - (t_sec + t_prim)

        w_ang = _gauss_ang_norm(ang_w, centers_deg=[a1, a2, a3], sigmas_deg=[30.0, 28.0, 32.0])
        w_mat = np.column_stack([
            rem * w_arm[:, 0],
            rem * w_arm[:, 1],
            t_sec,
            rem * w_arm[:, 2],
            t_prim[:, None] * w_ang,
        ])
        return _pack_weights(
            w_mat,
            ['wing_near_sh', 'wing_near_elbow', 'wing_near_sec', 'wing_near_wrist',
             'wing_near_p1', 'wing_near_p2', 'wing_near_p3'],
        )

    # 2. Dorsal Downstroke Near Wing (`wing_near_down`, 7 bones — exact EclipseDevourer monotonic arm + radial primaries!)
    if name == 'wing_near_down':
        sh = _pt('wing_near_down', 'sh')
        bs = _pt('wing_near_down', 'base')
        wr = _pt('wing_near_down', 'wrist')
        p1, p2, p3 = _pt('wing_near_down', 'p1'), _pt('wing_near_down', 'p2'), _pt('wing_near_down', 'p3')

        dx_w = px - wr[0]
        dy_w = wr[1] - py
        dist_w = np.hypot(dx_w, dy_w)
        ang_w = np.degrees(np.arctan2(dy_w, dx_w))
        ang_w_u = ((ang_w + 68.0 + 180.0) % 360.0 - 180.0) - 68.0

        y_in = sh[1] + (bs[1] - sh[1]) / max(bs[0] - sh[0], 1.0) * np.maximum(0.0, px - sh[0])
        y_out = bs[1] + (wr[1] - bs[1]) / max(wr[0] - bs[0], 1.0) * (px - bs[0])
        d_below = py - np.where(px <= bs[0], y_in, y_out)

        w_arm = _gauss_norm(px, centers=[sh[0] - 10.0, bs[0], wr[0]], sigmas=[110.0, 115.0, 120.0])
        gate_prim = _smoothstep(ang_w_u, -112.0, -78.0) * _smoothstep(px, bs[0] + 10.0, wr[0] - 10.0)
        t_sec = 0.82 * _smoothstep(d_below, 58.0, 180.0) * (1.0 - gate_prim)
        t_prim = 0.92 * _smoothstep(dist_w, 62.0, 195.0) * gate_prim
        tot = t_sec + t_prim
        sc = np.where(tot > 0.92, 0.92 / np.maximum(tot, 1e-6), 1.0)
        t_sec *= sc
        t_prim *= sc
        rem = 1.0 - (t_sec + t_prim)

        a1, a2, a3 = _deg_from(wr, p1), _deg_from(wr, p2), _deg_from(wr, p3)
        w_ang = _gauss_ang_norm(ang_w, centers_deg=[a1, a2, a3], sigmas_deg=[27.0, 25.0, 28.0])
        w_mat = np.column_stack([
            rem * w_arm[:, 0],
            rem * w_arm[:, 1],
            t_sec,
            rem * w_arm[:, 2],
            t_prim[:, None] * w_ang,
        ])
        return _pack_weights(
            w_mat,
            ['wing_down_sh', 'wing_down_base', 'wing_down_sec', 'wing_down_wrist',
             'wing_down_p1', 'wing_down_p2', 'wing_down_p3'],
        )

    # 3. Raised Far Wing (`wing_far_up`, 5 bones: sh -> wrist -> radial p1/p2/p3!)
    if name == 'wing_far_up':
        sh = _pt('wing_far_up', 'sh')
        wr = _pt('wing_far_up', 'wrist')
        p1, p2, p3 = _pt('wing_far_up', 'p1'), _pt('wing_far_up', 'p2'), _pt('wing_far_up', 'p3')

        ax_d = np.array([wr[0] - sh[0], wr[1] - sh[1]], float)
        L_arm = max(float(np.hypot(ax_d[0], ax_d[1])), 1e-6)
        s_arm = ((pts - np.array(sh, float)) @ ax_d) / L_arm
        w_arm = _gauss_norm(s_arm, centers=[15.0, L_arm], sigmas=[95.0, 105.0])

        dx_w = px - wr[0]
        dy_w = wr[1] - py
        dist_w = np.hypot(dx_w, dy_w)
        ang_w = np.degrees(np.arctan2(dy_w, dx_w))
        a1, a2, a3 = _deg_from(wr, p1), _deg_from(wr, p2), _deg_from(wr, p3)

        t_prim = 0.92 * _smoothstep(dist_w, 55.0, 175.0) * _smoothstep(s_arm, L_arm * 0.45, L_arm * 0.95)
        rem = 1.0 - t_prim
        w_ang = _gauss_ang_norm(ang_w, centers_deg=[a1, a2, a3], sigmas_deg=[32.0, 30.0, 32.0])
        w_mat = np.column_stack([
            rem * w_arm[:, 0],
            rem * w_arm[:, 1],
            t_prim[:, None] * w_ang,
        ])
        return _pack_weights(
            w_mat,
            ['wing_far_sh', 'wing_far_wrist', 'wing_far_p1', 'wing_far_p2', 'wing_far_p3'],
        )

    # 4. Dorsal Downstroke Far Wing (`wing_far_down`, 7 bones — exact mirror of `wing_near_down`!)
    if name == 'wing_far_down':
        sh = _pt('wing_far_down', 'sh')
        bs = _pt('wing_far_down', 'base')
        wr = _pt('wing_far_down', 'wrist')
        p1, p2, p3 = _pt('wing_far_down', 'p1'), _pt('wing_far_down', 'p2'), _pt('wing_far_down', 'p3')

        dx_w = px - wr[0]
        dy_w = wr[1] - py
        dist_w = np.hypot(dx_w, dy_w)
        ang_w = np.degrees(np.arctan2(dy_w, dx_w))
        ang_w_u = ((ang_w + 112.0 + 180.0) % 360.0 - 180.0) - 112.0

        y_in = sh[1] + (bs[1] - sh[1]) / max(sh[0] - bs[0], 1.0) * np.maximum(0.0, sh[0] - px)
        y_out = bs[1] + (wr[1] - bs[1]) / max(bs[0] - wr[0], 1.0) * (bs[0] - px)
        d_below = py - np.where(px >= bs[0], y_in, y_out)

        w_arm = _gauss_norm(px, centers=[sh[0] + 10.0, bs[0], wr[0]], sigmas=[92.0, 96.0, 100.0])
        gate_prim = _smoothstep(-ang_w_u, 68.0, 102.0) * _smoothstep(-px, -(bs[0] - 10.0), -(wr[0] + 10.0))
        t_sec = 0.82 * _smoothstep(d_below, 48.0, 150.0) * (1.0 - gate_prim)
        t_prim = 0.92 * _smoothstep(dist_w, 52.0, 165.0) * gate_prim
        tot = t_sec + t_prim
        sc = np.where(tot > 0.92, 0.92 / np.maximum(tot, 1e-6), 1.0)
        t_sec *= sc
        t_prim *= sc
        rem = 1.0 - (t_sec + t_prim)

        a1, a2, a3 = _deg_from(wr, p1), _deg_from(wr, p2), _deg_from(wr, p3)
        w_ang = _gauss_ang_norm(ang_w, centers_deg=[a1, a2, a3], sigmas_deg=[27.0, 25.0, 28.0])
        w_mat = np.column_stack([
            rem * w_arm[:, 0],
            rem * w_arm[:, 1],
            t_sec,
            rem * w_arm[:, 2],
            t_prim[:, None] * w_ang,
        ])
        return _pack_weights(
            w_mat,
            ['wing_far_down_sh', 'wing_far_down_base', 'wing_far_down_sec', 'wing_far_down_wrist',
             'wing_far_down_p1', 'wing_far_down_p2', 'wing_far_down_p3'],
        )

    raise KeyError(f'Unknown part {name}')


def _wrap(deg: float) -> float:
    return (deg + 180.0) % 360.0 - 180.0


def post(P, W, f, sk):
    """Hover-inverse ground shadow + optional world-space detached glass-shard landing solver for `die`."""
    extra = f.extra

    if not extra.get('custom_shadow', False):
        bw = W['torso'][:2, 2]
        brest = np.array(sk.setup['torso'], float)
        dx_m = float(bw[0] - brest[0])
        dy_m = float(bw[1] - brest[1])
        sh_sx = max(0.55, min(1.45, 1.0 - 0.0022 * dy_m))
        sh_sy = max(0.58, min(1.35, 1.0 - 0.0018 * dy_m))
        cur = P.get('ground_shadow', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
        if len(cur) == 5:
            P['ground_shadow'] = (cur[0], cur[1] + dx_m * 0.72, cur[2], cur[3] * sh_sx, cur[4] * sh_sy, 0.0, 0.0)
        else:
            P['ground_shadow'] = (cur[0], cur[1] + dx_m * 0.72, cur[2], cur[3] * sh_sx, cur[4] * sh_sy, cur[5], cur[6])

    world_parts = extra.get('world_parts')
    if world_parts:
        for bname in sk.idx:
            if bname not in world_parts:
                continue
            wx, wy, wr, blend = world_parts[bname]
            if blend <= 1e-6:
                continue
            W_cur = sk.world(P)
            parent_name = sk.parent[bname]
            Mp = W_cur[parent_name]
            Mp_inv = np.linalg.inv(Mp)
            p_ang = math.degrees(math.atan2(float(Mp[1, 0]), float(Mp[0, 0])))
            cur = P.get(bname, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
            r0, dx0, dy0, sx0, sy0 = cur[0], cur[1], cur[2], cur[3], cur[4]
            shx0, shy0 = (cur[5], cur[6]) if len(cur) == 7 else (0.0, 0.0)
            loc_tgt = (Mp_inv @ np.array([wx, wy, 1.0], float))[:2]
            setup_loc = np.array(sk.local[bname], float)
            tdx = float(loc_tgt[0] - setup_loc[0])
            tdy = float(loc_tgt[1] - setup_loc[1])
            tr = _wrap(wr - p_ang)
            P[bname] = (
                r0 + _wrap(tr - r0) * blend,
                dx0 + (tdx - dx0) * blend,
                dy0 + (tdy - dy0) * blend,
                sx0,
                sy0,
                shx0 * (1.0 - blend),
                shy0 * (1.0 - blend),
            )
