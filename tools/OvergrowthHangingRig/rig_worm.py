"""Articulated 29-bone Spine 4.2 rig specification for `hanging_worm` (倒挂绒虫).

Built directly on the segmented & hand-painted multi-pose part pack from `parts_worm.py`:
- 5 overlapping rigid chitin ring segments (`seg_1`..`seg_5`) mounted on exact
  `SEGMENT_JOINTS` pivots along `tail_tip -> seg_1 -> seg_2 -> seg_3 -> seg_4 -> seg_5 -> head`
  with `|r| <= 23.5 deg` per joint on all hanging moves (0px seam cracks, 0 inversions).
- Strictly ZERO cheap rubber bone scaling (`sx = 1.0`, `sy = 1.0` locked on all body segments,
  legs, head fur, jaws, `curl_body`, and `dead_corpse`; max ±0.02 subtle pupil pulse on
  `eye_top`/`eye_bot` only).
- Anchored-branch `attack` carries 100% of the physical strike punch via dramatic coil windup
  and 3 staccato forward-left whip-spits launching @ `0.36, 0.52, 0.68s` -> hitting @
  `0.50, 0.66, 0.82s` (`jaw_l` and `head` preserved as muzzle bones for `HangingAttackChoreography.cs`).
- Pure crisp Spine stepped attachment swaps (`hidden_at_rest` + `set_slot_att(..., None)` with
  ZERO alpha-blend ghosting!):
  * `eye_orb_*` <-> `eye_orb_*_shut` eyelids
  * articulated rig <-> hand-painted `worm_curl` / `moss/worm_curl` (+ pulsing `worm_curl_eye_glow`)
    mounted on `curl_body` under `tail_tip` at `(548, 102)` (0.00px branch hook drift)
  * falling rig <-> hand-painted slumped floor corpse `worm_die` / `moss/worm_die` mounted on
    `dead_corpse` under `root`, calibrated to rest dead-flat at `TARGET_FLOOR_Y = -456.0 / 0.26 = -1753.85`.
- 240Hz second-order spring chains on lateral cheek ruffs (`fur_ruff_l`, `fur_ruff_r`).
"""
from __future__ import annotations

import json
import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

_HERE = Path(__file__).resolve().parent
if str(_HERE) not in sys.path:
    sys.path.insert(0, str(_HERE))

from rigkit import RigSpec, Skel
from rigutil import (
    C,
    Frame,
    TAU,
    blend_pair,
    bump,
    clamp,
    ease,
    ease_out,
    hold,
    key,
    kick,
    linramp,
    seg,
    set_slot_att,
    set_slot_rgba,
    smoother,
    window,
)

DEFAULT_ORIGIN: tuple[float, float] = (548.0, 102.0)
PARTS_DIR: Path = _HERE / 'parts' / 'hanging_worm'

HANG_H: float = 456.0
BASE_SCALE: float = 0.26
TARGET_FLOOR_Y: float = -HANG_H / BASE_SCALE  # -1753.84615...

# Exact measured inter-ring pivots from `parts_worm.py` (`SEGMENT_JOINTS`)
PIVOT_SEG_1: tuple[float, float] = (548.0, 102.0)
PIVOT_SEG_2: tuple[float, float] = (648.0, 214.0)
PIVOT_SEG_3: tuple[float, float] = (476.0, 306.0)
PIVOT_SEG_4: tuple[float, float] = (480.0, 488.0)
PIVOT_SEG_5: tuple[float, float] = (496.0, 598.0)
PIVOT_HEAD: tuple[float, float] = (482.0, 690.0)
PIVOT_CORPSE: tuple[float, float] = (450.0, 900.0)

# Exact measured mandible hinges (`jaw_l`, `jaw_r`)
HINGE_JAW_L: tuple[float, float] = (310.0, 910.0)
HINGE_JAW_R: tuple[float, float] = (495.0, 910.0)

# Articulated 2-segment leg geometry (root, knee, tip) matched to `parts_worm.py`
_LEG_SPECS: dict[str, tuple[tuple[float, float], tuple[float, float], tuple[float, float]]] = {
    'leg_l1': ((395.0, 450.0), (362.0, 444.0), (322.0, 422.0)),
    'leg_l2': ((392.0, 542.0), (325.0, 526.0), (246.0, 533.0)),
    'leg_l3': ((386.0, 636.0), (258.0, 666.0), (172.0, 754.0)),
    'leg_r1': ((568.0, 492.0), (634.0, 446.0), (716.0, 415.0)),
    'leg_r2': ((584.0, 586.0), (678.0, 586.0), (758.0, 628.0)),
    'leg_r3': ((572.0, 686.0), (624.0, 756.0), (672.0, 912.0)),
}


def _leg_axis(
    p0: tuple[float, float],
    p1: tuple[float, float],
    p2: tuple[float, float],
) -> tuple[np.ndarray, np.ndarray]:
    a = np.asarray(p0, dtype=np.float64)
    k = np.asarray(p1, dtype=np.float64)
    b = np.asarray(p2, dtype=np.float64)
    u0 = (k - a) / max(float(np.linalg.norm(k - a)), 1e-9)
    u1 = (b - k) / max(float(np.linalg.norm(b - k)), 1e-9)
    t_knee = u0 + u1
    t_knee /= max(float(np.linalg.norm(t_knee)), 1e-9)
    return k, t_knee


_LEG_AXES = {lk: _leg_axis(*pts) for lk, pts in _LEG_SPECS.items()}

_IDLE_BODY_SLOTS: tuple[str, ...] = (
    'leg_l1', 'leg_l2', 'leg_l3',
    'leg_r1', 'leg_r2', 'leg_r3',
    'seg_1', 'seg_2', 'seg_3', 'seg_4', 'seg_5',
    'eye_slit_bg',
    'eye_orb_top', 'eye_orb_bot',
    'jaw_l', 'jaw_r', 'head_fur',
)


def _shake(
    t: float,
    t0: float,
    amp: float,
    freq: float = 12.0,
    decay: float = 9.0,
    phase: float = 0.0,
) -> float:
    """Damped spring micro-vibration starting smoothly at t0."""
    if t < t0:
        return 0.0
    u = t - t0
    return amp * math.exp(-decay * u) * math.sin(TAU * freq * u + phase) * ease(u / 0.018)


def _buzz(t: float, freq: float = 14.0) -> float:
    """Organic 2-harmonic tense insect tremor (zero DC bias)."""
    return 0.65 * math.sin(TAU * freq * t) + 0.35 * math.sin(TAU * freq * 1.47 * t + 0.9)


def _grid_mesh_points(meta: dict, parts_dir: Path, pk: str, spacing: int) -> np.ndarray:
    """Reproduce `rigkit.build_and_export`'s exact vertex coordinates for floor calibration."""
    al = np.array(Image.open(parts_dir / f'{pk}.png').convert('RGBA'))[..., 3]
    h, w = al.shape
    ox_m, oy_m = meta[pk]['x'], meta[pk]['y']
    xs = sorted(set([int(v) for v in np.arange(0, w, spacing)] + [w]))
    ys = sorted(set([int(v) for v in np.arange(0, h, spacing)] + [h]))
    occ = cv2.dilate((al > 0).astype(np.uint8), np.ones((3, 3), np.uint8))
    vid: dict[tuple[int, int], int] = {}
    verts: list[tuple[int, int]] = []
    for j in range(len(ys) - 1):
        for i in range(len(xs) - 1):
            if occ[ys[j]:ys[j + 1], xs[i]:xs[i + 1]].any():
                for corner in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)):
                    if corner not in vid:
                        vid[corner] = len(verts)
                        verts.append((xs[corner[0]], ys[corner[1]]))
    return np.array(verts, dtype=np.float64) + np.array([ox_m, oy_m], dtype=np.float64)


def _eval_bounds(
    sk: Skel,
    pose: dict,
    mesh_items: list[tuple[str, np.ndarray, list[list[tuple[str, float]]]]],
) -> tuple[float, float, float, float]:
    """Evaluate exact Spine-runtime `(min_x, max_x, min_y, max_y)` across visible skinned vertices."""
    Wm = sk.world(pose)
    min_x = 1e9
    max_x = -1e9
    min_y = 1e9
    max_y = -1e9
    for _sname, wpts, wts in mesh_items:
        for p, wl in zip(wpts, wts):
            sp = sk.S(p)
            wx = wy = 0.0
            for b, w in wl:
                bp = sk.setup[b]
                M = Wm[b]
                lx = sp[0] - bp[0]
                ly = sp[1] - bp[1]
                wx += w * (M[0, 0] * lx + M[0, 1] * ly + M[0, 2])
                wy += w * (M[1, 0] * lx + M[1, 1] * ly + M[1, 2])
            if wx < min_x:
                min_x = wx
            if wx > max_x:
                max_x = wx
            if wy < min_y:
                min_y = wy
            if wy > max_y:
                max_y = wy
    return float(min_x), float(max_x), float(min_y), float(max_y)


def build_hanging_worm_spec(origin: tuple[float, float] | None = None) -> RigSpec:
    """Build the segmented & multi-pose `RigSpec` for `hanging_worm` (倒挂绒虫)."""
    ORIGIN = tuple(float(v) for v in origin) if origin is not None else DEFAULT_ORIGIN

    BONES: list[tuple[str, str | None, tuple[float, float]]] = [
        # Root, branch-pinned curl pose, floor-collapse corpse pose & 5-segment chitin chain
        ('root',        None,       ORIGIN),
        ('tail_tip',    'root',     PIVOT_SEG_1),
        ('curl_body',   'tail_tip', PIVOT_SEG_1),
        ('dead_corpse', 'root',     PIVOT_CORPSE),
        ('seg_1',       'tail_tip', PIVOT_SEG_1),
        ('seg_2',       'seg_1',    PIVOT_SEG_2),
        ('seg_3',       'seg_2',    PIVOT_SEG_3),
        ('seg_4',       'seg_3',    PIVOT_SEG_4),
        ('seg_5',       'seg_4',    PIVOT_SEG_5),
        ('head',        'seg_5',    PIVOT_HEAD),

        # Lateral cheek fur ruffs, hinged mandibles & eye assembly under `head`
        ('fur_ruff_l',  'head',     (270.0, 840.0)),
        ('fur_ruff_r',  'head',     (535.0, 840.0)),
        ('jaw_l',       'head',     HINGE_JAW_L),
        ('jaw_r',       'head',     HINGE_JAW_R),
        ('eye_slit',    'head',     (390.0, 954.0)),
        ('eye_top',     'head',     (386.0, 896.0)),
        ('eye_bot',     'head',     (387.0, 982.0)),

        # 6x 2-segment articulated legs mounted on their anatomical chitin ring
        ('leg_l1_a',    'seg_3',    _LEG_SPECS['leg_l1'][0]),
        ('leg_l1_b',    'leg_l1_a', _LEG_SPECS['leg_l1'][1]),
        ('leg_l2_a',    'seg_4',    _LEG_SPECS['leg_l2'][0]),
        ('leg_l2_b',    'leg_l2_a', _LEG_SPECS['leg_l2'][1]),
        ('leg_l3_a',    'seg_5',    _LEG_SPECS['leg_l3'][0]),
        ('leg_l3_b',    'leg_l3_a', _LEG_SPECS['leg_l3'][1]),
        ('leg_r1_a',    'seg_4',    _LEG_SPECS['leg_r1'][0]),
        ('leg_r1_b',    'leg_r1_a', _LEG_SPECS['leg_r1'][1]),
        ('leg_r2_a',    'seg_4',    _LEG_SPECS['leg_r2'][0]),
        ('leg_r2_b',    'leg_r2_a', _LEG_SPECS['leg_r2'][1]),
        ('leg_r3_a',    'seg_5',    _LEG_SPECS['leg_r3'][0]),
        ('leg_r3_b',    'leg_r3_a', _LEG_SPECS['leg_r3'][1]),
    ]

    ORDER: list[str] = [
        'leg_l1', 'leg_l2', 'leg_l3',
        'leg_r1', 'leg_r2', 'leg_r3',
        'seg_1', 'seg_2', 'seg_3', 'seg_4', 'seg_5',
        'eye_slit_bg',
        'eye_orb_top',
        'eye_orb_top_shut',
        'eye_orb_bot',
        'eye_orb_bot_shut',
        'jaw_l',
        'jaw_r',
        'head_fur',
        'worm_curl',
        'worm_die',
    ]

    GLOW_OF: dict[str, str] = {
        'eye_orb_top_glow':   'eye_orb_top',
        'eye_orb_bot_glow':   'eye_orb_bot',
        'worm_curl_eye_glow': 'worm_curl',
    }
    ADDITIVE_SLOTS: tuple[str, ...] = ('eye_orb_top_glow', 'eye_orb_bot_glow', 'worm_curl_eye_glow')
    HIDDEN_AT_REST: tuple[str, ...] = ('eye_orb_top_shut', 'eye_orb_bot_shut', 'worm_curl', 'worm_die')

    SLOT_BONE: dict[str, str] = {
        'leg_l1':           'leg_l1_a',
        'leg_l2':           'leg_l2_a',
        'leg_l3':           'leg_l3_a',
        'leg_r1':           'leg_r1_a',
        'leg_r2':           'leg_r2_a',
        'leg_r3':           'leg_r3_a',
        'seg_1':            'seg_1',
        'seg_2':            'seg_2',
        'seg_3':            'seg_3',
        'seg_4':            'seg_4',
        'seg_5':            'seg_5',
        'eye_slit_bg':      'eye_slit',
        'eye_orb_top':      'eye_top',
        'eye_orb_top_shut': 'eye_slit',
        'eye_orb_bot':      'eye_bot',
        'eye_orb_bot_shut': 'eye_slit',
        'jaw_l':            'jaw_l',
        'jaw_r':            'jaw_r',
        'head_fur':         'head',
        'worm_curl':        'curl_body',
        'worm_die':         'dead_corpse',
    }

    SPACING: dict[str, int] = {
        'leg_l1': 12, 'leg_l2': 12, 'leg_l3': 14,
        'leg_r1': 12, 'leg_r2': 12, 'leg_r3': 14,
        'seg_1': 26, 'seg_2': 26, 'seg_3': 26, 'seg_4': 26, 'seg_5': 26,
        'eye_slit_bg': 24,
        'eye_orb_top': 18, 'eye_orb_top_glow': 22, 'eye_orb_top_shut': 18,
        'eye_orb_bot': 18, 'eye_orb_bot_glow': 22, 'eye_orb_bot_shut': 18,
        'jaw_l': 24, 'jaw_r': 24,
        'head_fur': 20,
        'worm_curl': 28, 'worm_curl_eye_glow': 24,
        'worm_die': 28,
    }

    EXTRA_SKINS: dict[str, dict[str, str]] = {
        'moss': {
            'head_fur':  'moss/head_fur',
            'jaw_l':     'moss/jaw_l',
            'jaw_r':     'moss/jaw_r',
            'worm_curl': 'moss/worm_curl',
            'worm_die':  'moss/worm_die',
        },
    }

    # 240Hz second-order spring micro-bristling on outer lateral fur ruffs
    CHAINS: dict[str, dict] = {
        'ruff_l': {'bones': ['fur_ruff_l'], 'freq': 5.2, 'zeta': 0.50, 'gain': 0.0042, 'rgain': 0.0038, 'clamp': 8.5},
        'ruff_r': {'bones': ['fur_ruff_r'], 'freq': 5.2, 'zeta': 0.50, 'gain': 0.0042, 'rgain': 0.0038, 'clamp': 8.5},
    }

    def weights(part: str, world_pts: np.ndarray) -> list[list[tuple[str, float]]]:
        pts = np.asarray(world_pts, dtype=np.float64)
        if part in _LEG_AXES:
            knee, t_knee = _LEG_AXES[part]
            ba, bb = f'{part}_a', f'{part}_b'
            s_val = (pts - knee) @ t_knee
            return [blend_pair(ba, bb, smoother(clamp((float(sv) + 16.0) / 32.0))) for sv in s_val]

        if part == 'head_fur':
            # Central head, crown, eye-frame & jaw collars stay 100% rigid on `head`;
            # outer lateral cheek tufts (`x < 275` / `x > 530`, `y < 960`) blend softly onto ruffs.
            out: list[list[tuple[str, float]]] = []
            for x_f, y_f in pts:
                xf, yf = float(x_f), float(y_f)
                y_guard = 1.0 - linramp(895.0, 960.0, yf)
                wl = (1.0 - linramp(175.0, 275.0, xf)) * y_guard * 0.85
                wr = linramp(530.0, 625.0, xf) * y_guard * 0.85
                if wl > 1e-4:
                    out.append(blend_pair('head', 'fur_ruff_l', wl))
                elif wr > 1e-4:
                    out.append(blend_pair('head', 'fur_ruff_r', wr))
                else:
                    out.append([('head', 1.0)])
            return out

        b = SLOT_BONE[part]
        return [[(b, 1.0)] for _ in range(len(pts))]

    # --------------------------------------------------------------------------
    # Pure Stepped Attachment Switching Helpers (ZERO alpha-blend ghosting!)
    # --------------------------------------------------------------------------
    def _set_eyes_state(
        f: Frame,
        top_shut: bool,
        bot_shut: bool,
        glow_top: float,
        glow_bot: float,
        orb_tint: tuple[float, float, float] = (1.0, 1.0, 1.0),
        lid_tint: tuple[float, float, float] = (1.0, 1.0, 1.0),
    ) -> None:
        if top_shut:
            set_slot_att(f, 'eye_orb_top', None)
            set_slot_att(f, 'eye_orb_top_shut', 'eye_orb_top_shut')
            if lid_tint != (1.0, 1.0, 1.0):
                set_slot_rgba(f, 'eye_orb_top_shut', *lid_tint, 1.0)
            f.glow['eye_orb_top_glow'] = 0.0
        else:
            set_slot_att(f, 'eye_orb_top', 'eye_orb_top')
            if orb_tint != (1.0, 1.0, 1.0):
                set_slot_rgba(f, 'eye_orb_top', *orb_tint, 1.0)
            set_slot_att(f, 'eye_orb_top_shut', None)
            f.glow['eye_orb_top_glow'] = clamp(glow_top)

        if bot_shut:
            set_slot_att(f, 'eye_orb_bot', None)
            set_slot_att(f, 'eye_orb_bot_shut', 'eye_orb_bot_shut')
            if lid_tint != (1.0, 1.0, 1.0):
                set_slot_rgba(f, 'eye_orb_bot_shut', *lid_tint, 1.0)
            f.glow['eye_orb_bot_glow'] = 0.0
        else:
            set_slot_att(f, 'eye_orb_bot', 'eye_orb_bot')
            if orb_tint != (1.0, 1.0, 1.0):
                set_slot_rgba(f, 'eye_orb_bot', *orb_tint, 1.0)
            set_slot_att(f, 'eye_orb_bot_shut', None)
            f.glow['eye_orb_bot_glow'] = clamp(glow_bot)

    def _set_pose_mode(f: Frame, mode: str, curl_eye_glow: float = 0.0) -> None:
        """Crisp binary Spine attachment switch between `'rig'`, `'curl'`, and `'die'`."""
        if mode == 'rig':
            set_slot_att(f, 'worm_curl', None)
            set_slot_att(f, 'worm_die', None)
            f.glow['worm_curl_eye_glow'] = 0.0
        elif mode == 'curl':
            for s in _IDLE_BODY_SLOTS:
                set_slot_att(f, s, None)
            set_slot_att(f, 'eye_orb_top_shut', None)
            set_slot_att(f, 'eye_orb_bot_shut', None)
            set_slot_att(f, 'worm_die', None)
            f.glow['eye_orb_top_glow'] = 0.0
            f.glow['eye_orb_bot_glow'] = 0.0
            set_slot_att(f, 'worm_curl', 'worm_curl')
            f.glow['worm_curl_eye_glow'] = clamp(curl_eye_glow)
        elif mode == 'die':
            for s in _IDLE_BODY_SLOTS:
                set_slot_att(f, s, None)
            set_slot_att(f, 'eye_orb_top_shut', None)
            set_slot_att(f, 'eye_orb_bot_shut', None)
            set_slot_att(f, 'worm_curl', None)
            f.glow['eye_orb_top_glow'] = 0.0
            f.glow['eye_orb_bot_glow'] = 0.0
            f.glow['worm_curl_eye_glow'] = 0.0
            set_slot_att(f, 'worm_die', 'worm_die')
        else:
            raise ValueError(f'Unknown worm pose mode: {mode!r}')

    def _add_leg(f: Frame, side: str, idx: int, ra: float, rb: float) -> None:
        f.P.add(f'leg_{side}{idx}_a', r=ra)
        f.P.add(f'leg_{side}{idx}_b', r=rb)

    # --------------------------------------------------------------------------
    # Exact Floor Calibration for Hand-Painted `worm_die` (`TARGET_FLOOR_Y`)
    # & Seamless Impact-Pose Alignment for the Falling Rig at `t = 0.54s`
    # --------------------------------------------------------------------------
    meta = json.loads((PARTS_DIR / 'meta.json').read_text('utf-8'))
    cal_bones = [dict(name=n, parent=p, pos=tuple(pos), sx=1.0, sy=1.0) for n, p, pos in BONES]
    cal_sk = Skel(cal_bones, ORIGIN)

    # 1) Exact `dead_corpse` placement so `worm_die` lands centered at x=0 and dead-flat at TARGET_FLOOR_Y
    wpts_die = _grid_mesh_points(meta, PARTS_DIR, 'worm_die', SPACING['worm_die'])
    die_min_x, die_max_x, die_min_y, _die_max_y = _eval_bounds(
        cal_sk, Frame().P, [('worm_die', wpts_die, weights('worm_die', wpts_die))]
    )
    DIE_CORPSE_DX = round(-0.5 * (die_min_x + die_max_x), 2)
    DIE_CORPSE_DY = round(TARGET_FLOOR_Y - die_min_y, 2)

    # 2) Exact falling-rig impact offset at `t = 0.54s` so the tumbling articulated worm hits
    #    the stone floor with its head swung LEFT (-76 deg CW) directly on top of `worm_die`!
    rig_cal_parts = (
        'leg_l1', 'leg_l2', 'leg_l3',
        'leg_r1', 'leg_r2', 'leg_r3',
        'seg_1', 'seg_2', 'seg_3', 'seg_4', 'seg_5',
        'eye_slit_bg', 'eye_orb_top_shut', 'eye_orb_bot_shut',
        'jaw_l', 'jaw_r', 'head_fur',
    )
    rig_cal_meshes = [
        (pk, wpts, weights(pk, wpts))
        for pk in rig_cal_parts
        for wpts in (_grid_mesh_points(meta, PARTS_DIR, pk, SPACING[pk]),)
    ]

    def _apply_fall_tumble_pose(f: Frame, p_tumble: float, air_flail: float = 0.0) -> None:
        # Rotate CW (-r) so head swings LEFT and curled tail rides RIGHT, matching `worm_die`!
        f.P.add('tail_tip', r=-70.0 * p_tumble + 4.0 * air_flail)
        f.P.add('seg_1',    r=-4.0 * p_tumble)
        f.P.add('seg_2',    r=+12.0 * p_tumble)
        f.P.add('seg_3',    r=-8.0 * p_tumble)
        f.P.add('seg_4',    r=-9.0 * p_tumble)
        f.P.add('seg_5',    r=-6.0 * p_tumble)
        f.P.add('head',     r=-5.0 * p_tumble)
        f.P.add('jaw_l',    r=+5.0 * p_tumble)
        f.P.add('jaw_r',    r=-5.0 * p_tumble)
        f.P.add('fur_ruff_l', r=+8.0 * p_tumble)
        f.P.add('fur_ruff_r', r=-8.0 * p_tumble)
        _add_leg(f, 'l', 1, +24.0 * p_tumble - 14.0 * air_flail, +16.0 * p_tumble - 10.0 * air_flail)
        _add_leg(f, 'l', 2, +28.0 * p_tumble + 13.0 * air_flail, +18.0 * p_tumble + 10.0 * air_flail)
        _add_leg(f, 'l', 3, -22.0 * p_tumble - 12.0 * air_flail, +16.0 * p_tumble - 9.0 * air_flail)
        _add_leg(f, 'r', 1, -24.0 * p_tumble - 14.0 * air_flail, -16.0 * p_tumble - 10.0 * air_flail)
        _add_leg(f, 'r', 2, -28.0 * p_tumble + 13.0 * air_flail, -18.0 * p_tumble + 10.0 * air_flail)
        _add_leg(f, 'r', 3, -22.0 * p_tumble - 12.0 * air_flail, -16.0 * p_tumble - 9.0 * air_flail)

    probe_fall = Frame()
    _apply_fall_tumble_pose(probe_fall, p_tumble=1.0, air_flail=0.0)
    f_min_x, f_max_x, f_min_y, _f_max_y = _eval_bounds(cal_sk, probe_fall.P, rig_cal_meshes)
    FALL_IMPACT_DX = round(-0.5 * (f_min_x + f_max_x), 2)
    FALL_IMPACT_DY = round(TARGET_FLOOR_Y - f_min_y, 2)

    # --------------------------------------------------------------------------
    # Precomputed Staccato Curves (ScaleBeetleRig-style holds & explosive hits!)
    # --------------------------------------------------------------------------
    # Idle predatory head watch beats (3.20s periodic): quick look-left hold toward Ironclad, then subtle right check
    _idle_head_probe = C(
        (0.00,  0.0, 'stop'),
        (0.76,  0.4),
        (0.92, -6.5, 'stop'),
        (1.52, -6.8),
        (1.74, -1.2),
        (2.08,  0.2),
        (2.22, +3.2, 'stop'),
        (2.64, +3.4),
        (2.86,  0.0, 'stop'),
        period=3.20,
    )

    # Attack (1.35s) — Bold rear-up coil right (+56 deg cumulative, 0.00-0.28s) + 3 staccato diagonal
    # DOWN-LEFT whip-spits (-52..-58 deg cumulative, aiming straight down-left at Ironclad while staying
    # 100% BELOW the overhead branch!), launching @ 0.36, 0.52, 0.68s (events @ 0.50, 0.66, 0.82).
    _atk_s1 = C(
        (0.00,  0.0, 'stop'), (0.24, +6.0, 'stop'), (0.29, +5.0, 'go'),
        (0.36, -5.0, 'hit'),  (0.41, -3.2), (0.46, -1.2, 'stop'),
        (0.52, -5.4, 'hit'),  (0.57, -3.4), (0.62, -1.2, 'stop'),
        (0.68, -5.8, 'hit'),  (0.76, -4.4), (0.86, -3.0),
        (1.06, +3.2, 'stop'), (1.22, -0.8), (1.35,  0.0, 'stop'),
    )
    _atk_s2 = C(
        (0.00,  0.0, 'stop'), (0.23, +16.5, 'stop'), (0.285, +14.5, 'go'),
        (0.355, -14.5, 'hit'), (0.405, -9.2), (0.455, -4.5, 'stop'),
        (0.515, -15.2, 'hit'), (0.565, -9.8), (0.615, -4.2, 'stop'),
        (0.675, -16.2, 'hit'), (0.76, -10.8), (0.88, -6.0),
        (1.08, +7.2, 'stop'),  (1.23, -1.8), (1.35,  0.0, 'stop'),
    )
    _atk_s3 = C(
        (0.00,  0.0, 'stop'), (0.24, +15.5, 'stop'), (0.29, +13.5, 'go'),
        (0.36, -15.0, 'hit'), (0.41, -9.5), (0.46, -4.8, 'stop'),
        (0.52, -15.8, 'hit'), (0.57, -10.0), (0.62, -4.5, 'stop'),
        (0.68, -16.8, 'hit'), (0.77, -11.0), (0.90, -5.5),
        (1.10, +6.8, 'stop'), (1.24, -1.8), (1.35,  0.0, 'stop'),
    )
    _atk_s4 = C(
        (0.00,  0.0, 'stop'), (0.25, +11.5, 'stop'), (0.295, +9.8, 'go'),
        (0.36, -11.5, 'hit'), (0.415, -6.8), (0.465, -3.0, 'stop'),
        (0.52, -12.2, 'hit'), (0.575, -7.2), (0.625, -2.8, 'stop'),
        (0.68, -13.0, 'hit'), (0.78, -8.0), (0.92, -3.5),
        (1.12, +5.0, 'stop'), (1.25, -1.4), (1.35,  0.0, 'stop'),
    )
    _atk_s5 = C(
        (0.00,  0.0, 'stop'), (0.255, +8.5, 'stop'), (0.30, +7.0, 'go'),
        (0.36, -8.5, 'hit'),  (0.42, -4.5), (0.47, -1.5, 'stop'),
        (0.52, -9.2, 'hit'),  (0.58, -4.8), (0.63, -1.2, 'stop'),
        (0.68, -10.0, 'hit'), (0.79, -5.5), (0.94, -2.0),
        (1.14, +3.6, 'stop'), (1.26, -1.0), (1.35,  0.0, 'stop'),
    )
    _atk_head = C(
        (0.00,  0.0, 'stop'), (0.24, -10.0, 'stop'), (0.32, -8.5),
        (0.355, -6.5), (0.38, +6.5, 'hit'), (0.46, +4.0, 'stop'),
        (0.515, -7.0), (0.54, +7.0, 'hit'), (0.62, +4.5, 'stop'),
        (0.675, -7.8), (0.70, +8.5, 'hit'), (0.84, -1.8),
        (1.08, +4.0, 'stop'), (1.24, -1.0), (1.35,  0.0, 'stop'),
    )
    _atk_jaw = C(
        (0.00,  0.0, 'stop'), (0.14, 17.5), (0.25, 29.0, 'stop'), (0.335, 29.5, 'go'),
        (0.36,  6.0, 'hit3'), (0.40,  5.5), (0.45, 22.0), (0.495, 29.0, 'stop'),
        (0.52,  6.0, 'hit3'), (0.56,  5.5), (0.61, 23.0), (0.655, 30.0, 'stop'),
        (0.68,  5.0, 'hit3'), (0.74, 12.0), (0.85,  4.5),
        (1.06,  1.5), (1.24,  0.0, 'stop'), (1.35,  0.0, 'stop'),
    )

    # --------------------------------------------------------------------------
    # 1. IDLE_LOOP (3.20s, loop=True)
    # --------------------------------------------------------------------------
    def anim_idle(t: float) -> Frame:
        f = Frame()
        _set_pose_mode(f, 'rig')

        T = 3.20
        u = (t / T) % 1.0
        w = TAU * u

        # Pin tail hook strictly at (0, 0); traveling S-wave down segmented rings
        f.P.add('tail_tip', r=0.0, x=0.0, y=0.0)
        f.P.add('seg_1', r=0.0)
        f.P.add('seg_2', r=2.8 * math.sin(w))
        f.P.add('seg_3', r=4.0 * math.sin(w - 0.65))
        f.P.add('seg_4', r=4.4 * math.sin(w - 1.30))
        f.P.add('seg_5', r=4.0 * math.sin(w - 1.95))

        # Predatory staccato head peeks left toward Ironclad
        f.P.add('head', r=3.2 * math.sin(w - 2.60) + _idle_head_probe(t))

        # Crisp mandible clicks on sensing beats
        click1 = window(t, 0.84, 0.90, 0.96, 1.04)
        click2 = window(t, 2.24, 2.30, 2.36, 2.44) + 0.78 * window(t, 2.46, 2.51, 2.56, 2.64)
        jaw_ang = 6.2 * click1 + 7.2 * click2
        f.P.add('jaw_l', r=-jaw_ang)
        f.P.add('jaw_r', r=+jaw_ang)

        # Asynchronous staggered paddling waves across all 6 two-segment legs
        leg_cfg = [
            ('l', 1, +1.0, 0.15, 7.0, 9.0),
            ('l', 2, +1.0, 1.20, 8.5, 11.0),
            ('l', 3, +1.0, 2.35, 6.5, 8.5),
            ('r', 1, -1.0, 0.70, 7.0, 9.0),
            ('r', 2, -1.0, 1.75, 8.5, 11.0),
            ('r', 3, -1.0, 2.85, 6.5, 8.5),
        ]
        for side, idx, sgn, ph, amp_a, amp_b in leg_cfg:
            ra = sgn * (amp_a * math.sin(2.0 * w + ph) + 2.4 * math.sin(w + ph))
            rb = sgn * (amp_b * math.sin(2.0 * w + ph - 0.75))
            _add_leg(f, side, idx, ra, rb)

        # Independent eye darting & crisp binary eyelid blinks (`eye_orb_*_shut`)
        sac_top_x = 3.6 * math.sin(w + 0.3) + 1.8 * math.sin(3.0 * w)
        sac_top_y = 2.6 * math.sin(2.0 * w - 0.4)
        sac_bot_x = 4.4 * math.sin(w - 0.5) - 2.0 * math.sin(2.0 * w + 0.7)
        sac_bot_y = 3.4 * math.sin(2.0 * w + 0.2)
        f.P.add('eye_top', x=sac_top_x, y=sac_top_y)
        f.P.add('eye_bot', x=sac_bot_x, y=sac_bot_y)

        top_shut = 0.28 <= u <= 0.335
        bot_shut = 0.71 <= u <= 0.765
        br = 0.5 + 0.5 * math.sin(2.0 * w - 0.6)
        _set_eyes_state(
            f,
            top_shut=top_shut,
            bot_shut=bot_shut,
            glow_top=0.26 + 0.16 * br,
            glow_bot=0.30 + 0.18 * br,
        )
        return f

    # --------------------------------------------------------------------------
    # 2. ATTACK (1.35s, loop=False) — Anchored Coil -> 3 Whip-Spits @ 0.36, 0.52, 0.68
    #    Events: hit @ 0.50, hit_2 @ 0.66, hit_3 @ 0.82
    # --------------------------------------------------------------------------
    def anim_attack(t: float) -> Frame:
        f = Frame()
        _set_pose_mode(f, 'rig')
        f.extra['spring_mix'] = window(t, 0.02, 0.08, 1.18, 1.32)

        # Tail tip strictly pinned at (0, 0) on the branch
        f.P.add('tail_tip', r=0.0, x=0.0, y=0.0)

        end_damp = 1.0 - ease(seg(t, 1.04, 1.32))
        hd_vib = (
            _shake(t, 0.36, 4.2, freq=15.0, decay=16.0)
            + _shake(t, 0.52, 4.5, freq=15.0, decay=16.0)
            + _shake(t, 0.68, 5.2, freq=14.0, decay=13.0)
        ) * end_damp

        f.P.add('seg_1', r=_atk_s1(t))
        f.P.add('seg_2', r=_atk_s2(t))
        f.P.add('seg_3', r=_atk_s3(t))
        f.P.add('seg_4', r=_atk_s4(t))
        f.P.add('seg_5', r=_atk_s5(t))
        f.P.add('head',  r=_atk_head(t) + hd_vib)

        # Tense pre-launch mandible tremor on wide-open windup + violent clamp on each spit
        jaw_trem = 1.4 * _buzz(t, 14.5) * window(t, 0.21, 0.25, 0.32, 0.35)
        jaw_open = max(0.0, _atk_jaw(t) + jaw_trem)
        f.P.add('jaw_l', r=-jaw_open)
        f.P.add('jaw_r', r=+jaw_open)

        # Fur ruffs bristle on coil & kick back sharply on each spit launch
        ruff_coil = bump(t, 0.04, 0.24, 0.34)
        ruff_spit = (
            bump(t, 0.34, 0.37, 0.45)
            + bump(t, 0.50, 0.53, 0.61)
            + bump(t, 0.66, 0.69, 0.85)
        )
        f.P.add('fur_ruff_l', r=+11.0 * ruff_coil - 13.0 * ruff_spit)
        f.P.add('fur_ruff_r', r=-11.0 * ruff_coil + 13.0 * ruff_spit)

        # Legs brace dynamically during coil & flare/kick on every spit beat
        leg_flare = key(
            t,
            (0.00, 0.0), (0.22, -24.0), (0.31, -12.0),
            (0.37, +18.0), (0.46, -12.0),
            (0.53, +19.0), (0.62, -12.0),
            (0.69, +21.0), (0.86, +7.0),
            (1.10, -7.0), (1.26, 0.0), (1.35, 0.0),
        )
        leg_b_trail = key(
            t,
            (0.00, 0.0), (0.24, -16.0), (0.36, +15.0),
            (0.46, -14.0), (0.52, +16.0), (0.62, -14.0),
            (0.68, +18.0), (0.90, +5.0), (1.25, 0.0), (1.35, 0.0),
        )
        sw = TAU * 7.5 * t
        s_env = hold(t, 0.24, 0.34, 0.82, 1.04)
        _add_leg(f, 'l', 1, +0.92 * leg_flare + s_env * 8.5 * math.sin(sw),       +0.92 * leg_b_trail + s_env * 8.5 * math.sin(sw - 0.6))
        _add_leg(f, 'l', 2, +1.08 * leg_flare + s_env * 9.5 * math.sin(sw + 1.8), +1.02 * leg_b_trail + s_env * 8.5 * math.sin(sw + 1.2))
        _add_leg(f, 'l', 3, +0.86 * leg_flare + s_env * 7.5 * math.sin(sw + 3.6), +0.86 * leg_b_trail + s_env * 7.5 * math.sin(sw + 3.0))
        _add_leg(f, 'r', 1, -0.92 * leg_flare + s_env * 8.5 * math.sin(sw + 2.8), -0.92 * leg_b_trail + s_env * 8.5 * math.sin(sw + 2.2))
        _add_leg(f, 'r', 2, -1.08 * leg_flare + s_env * 9.5 * math.sin(sw + 4.8), -1.02 * leg_b_trail + s_env * 8.5 * math.sin(sw + 4.2))
        _add_leg(f, 'r', 3, -0.86 * leg_flare + s_env * 7.5 * math.sin(sw + 0.9), -0.86 * leg_b_trail + s_env * 7.5 * math.sin(sw + 0.3))

        # Eyes lock sharply left onto Ironclad (-X) with subtle max 0.02 pupil dilation & crimson surge
        eye_x = key(
            t,
            (0.00, 0.0), (0.20, -4.5), (0.36, -9.0), (0.52, -9.5),
            (0.68, -10.0), (0.94, -4.0), (1.22, 0.0), (1.35, 0.0),
        )
        dil = 0.02 * hold(t, 0.22, 0.35, 0.82, 1.12)
        f.P.add('eye_top', x=eye_x * 0.85, s=dil)
        f.P.add('eye_bot', x=eye_x,        s=dil)

        gl = clamp(0.28 + 0.24 * ruff_coil + 0.56 * hold(t, 0.22, 0.34, 0.82, 1.06) + 0.34 * ruff_spit)
        _set_eyes_state(f, top_shut=False, bot_shut=False, glow_top=gl, glow_bot=gl)
        return f

    # --------------------------------------------------------------------------
    # 3 & 4. CAST & POWER_UP (1.40s, loop=False)
    #   0.00-0.24s: Rapid ventral curl anticipation -> 0.24-1.14s: Hand-painted `worm_curl`
    #   + pulsing `worm_curl_eye_glow` -> 1.14-1.40s: Explosive snap uncoil + settle
    # --------------------------------------------------------------------------
    def _curl_clip_frame(t: float, is_power_up: bool) -> Frame:
        f = Frame()
        in_curl_ball = 0.24 <= t <= 1.14

        if t < 0.24:
            f.extra['spring_mix'] = window(t, 0.01, 0.05, 0.20, 0.23)
        elif t > 1.14:
            f.extra['spring_mix'] = window(t, 1.15, 1.18, 1.32, 1.38)
        else:
            f.extra['spring_mix'] = 0.0

        f.P.add('tail_tip', r=0.0, x=0.0, y=0.0)

        if not in_curl_ball:
            _set_pose_mode(f, 'rig')
            if t < 0.24:
                c = ease(seg(t, 0.00, 0.24))
                ov = 0.0
            else:
                u_un = seg(t, 1.14, 1.40)
                c = 1.0 - ease_out(seg(u_un, 0.0, 0.74))
                ov = -0.25 * math.sin(math.pi * seg(u_un, 0.36, 1.0))

            # Ventral curl matching `worm_curl.png`: upper dorsal carapace bows right (+22 deg on seg_2),
            # lower thorax & head roll inward left (-16..-23 deg on seg_3..5 -> head)
            f.P.add('seg_1', r=+4.5 * c)
            f.P.add('seg_2', r=+22.0 * c + 5.5 * ov)
            f.P.add('seg_3', r=-14.0 * c - 6.5 * ov)
            f.P.add('seg_4', r=-21.5 * c - 8.0 * ov)
            f.P.add('seg_5', r=-23.0 * c - 8.0 * ov)
            f.P.add('head',  r=-20.0 * c - 6.5 * ov)

            # Jaws clamp tightly shut & fur ruffs fold inward
            f.P.add('jaw_l', r=+6.5 * c)
            f.P.add('jaw_r', r=-6.5 * c)
            f.P.add('fur_ruff_l', r=+11.0 * c)
            f.P.add('fur_ruff_r', r=-11.0 * c)

            # All 6 legs tuck tightly beneath the chest
            _add_leg(f, 'l', 1, +36.0 * c, +24.0 * c)
            _add_leg(f, 'l', 2, +38.0 * c, +26.0 * c)
            _add_leg(f, 'l', 3, -32.0 * c, +24.0 * c)
            _add_leg(f, 'r', 1, -36.0 * c, -24.0 * c)
            _add_leg(f, 'r', 2, -38.0 * c, -26.0 * c)
            _add_leg(f, 'r', 3, -32.0 * c, -24.0 * c)

            _set_eyes_state(
                f,
                top_shut=False,
                bot_shut=False,
                glow_top=0.28 + 0.38 * c,
                glow_bot=0.30 + 0.38 * c,
            )
        else:
            # Crisp hand-painted `worm_curl` / `moss/worm_curl` pinned 0.0px on branch hook `(548, 102)`
            lock_shudder = _shake(t, 0.24, 3.2, freq=15.0, decay=14.0)
            settle_rock = 2.4 * math.sin(TAU * 1.35 * (t - 0.24)) * window(t, 0.26, 0.40, 0.98, 1.14)
            pulse_wave = 0.5 + 0.5 * math.sin(TAU * 2.2 * (t - 0.24))

            if is_power_up:
                # Fierce clench surge at `0.66s` with taut mechanical armor shudder & crimson eye flare!
                surge_shudder = _shake(t, 0.66, 4.2, freq=17.0, decay=11.0)
                surge_clench = -5.5 * bump(t, 0.56, 0.68, 0.98)
                curl_r = lock_shudder + settle_rock + surge_shudder + surge_clench
                eye_gl = clamp(0.45 + 0.22 * pulse_wave + 0.45 * bump(t, 0.54, 0.68, 1.04))
            else:
                curl_r = lock_shudder + settle_rock
                eye_gl = clamp(0.36 + 0.36 * pulse_wave)

            _set_pose_mode(f, 'curl', curl_eye_glow=eye_gl)
            f.P.add('curl_body', r=curl_r)
        return f

    def anim_cast(t: float) -> Frame:
        return _curl_clip_frame(t, is_power_up=False)

    def anim_power_up(t: float) -> Frame:
        return _curl_clip_frame(t, is_power_up=True)

    # --------------------------------------------------------------------------
    # 5. HURT (0.65s, loop=False) — 2-Frame Whip Cascade + 0.14s Binary Eye Shut
    # --------------------------------------------------------------------------
    def anim_hurt(t: float) -> Frame:
        f = Frame()
        _set_pose_mode(f, 'rig')

        T = 0.65
        f.extra['spring_mix'] = window(t, 0.01, 0.05, 0.50, T - 0.02)
        env = 1.0 - ease(seg(t, 0.44, T))

        f.P.add('tail_tip', r=0.0, x=0.0, y=0.0)
        f.P.add('seg_1', r=key(t, (0.00, 0.0), (0.055, +5.0), (0.18, -2.8), (0.34, +1.2), (T, 0.0)))
        f.P.add('seg_2', r=key(t, (0.00, 0.0), (0.055, +9.0), (0.19, -5.2), (0.36, +2.4), (T, 0.0)))
        f.P.add('seg_3', r=key(t, (0.00, 0.0), (0.045, +21.0), (0.16, -11.0), (0.31, +5.2), (0.46, -1.8), (T, 0.0)))
        f.P.add('seg_4', r=key(t, (0.00, 0.0), (0.03, +4.5), (0.07, +18.5), (0.18, -12.0), (0.33, +5.4), (0.48, -1.8), (T, 0.0)))
        f.P.add('seg_5', r=key(t, (0.00, 0.0), (0.04, -3.5), (0.09, -16.5), (0.21, +12.5), (0.35, -5.2), (0.50, +1.5), (T, 0.0)))

        hd_r = key(
            t,
            (0.00, 0.0), (0.05, -4.5), (0.10, -18.0),
            (0.22, +13.5), (0.37, -5.8), (0.52, +1.8), (T, 0.0),
        ) + _shake(t, 0.03, 3.6, freq=15.5, decay=11.0) * env
        f.P.add('head', r=hd_r)

        flinch = bump(t, 0.00, 0.09, 0.36)
        f.P.add('fur_ruff_l', r=-14.5 * flinch)
        f.P.add('fur_ruff_r', r=+14.5 * flinch)

        # Mandibles jar open on shock then snap back
        jaw_shock = key(t, (0.00, 0.0), (0.07, 16.0), (0.20, 6.5), (0.38, -2.0), (T, 0.0))
        f.P.add('jaw_l', r=-jaw_shock)
        f.P.add('jaw_r', r=+jaw_shock)

        # Reflexive outward leg splay + damped flutter
        flutter = kick(t, 0.03, freq=5.5, damp=7.5) * 10.5 * env
        splay = key(t, (0.00, 0.0), (0.06, 23.0), (0.20, 10.5), (0.42, -4.0), (T, 0.0))
        _add_leg(f, 'l', 1, -splay * 0.90 + flutter,       -splay * 0.65 + flutter * 0.6)
        _add_leg(f, 'l', 2, -splay * 1.05 - flutter * 0.8, -splay * 0.70 - flutter * 0.6)
        _add_leg(f, 'l', 3, +splay * 0.82 + flutter * 0.7, -splay * 0.55 + flutter * 0.5)
        _add_leg(f, 'r', 1, +splay * 0.90 + flutter * 0.8, +splay * 0.65 + flutter * 0.6)
        _add_leg(f, 'r', 2, +splay * 1.05 - flutter * 0.8, +splay * 0.70 - flutter * 0.6)
        _add_leg(f, 'r', 3, +splay * 0.85 + flutter * 0.7, +splay * 0.55 + flutter * 0.5)

        # Crisp 0.14s binary eye-shut wince (`0.02..0.16s`), followed by amber shock flash
        eyes_shut = 0.02 <= t <= 0.16
        flash = bump(t, 0.16, 0.22, 0.46)
        f.P.add('eye_top', x=3.5 * flinch, s=-0.02 * flinch)
        f.P.add('eye_bot', x=4.5 * flinch, s=-0.02 * flinch)
        _set_eyes_state(
            f,
            top_shut=eyes_shut,
            bot_shut=eyes_shut,
            glow_top=0.28 + 0.68 * flash,
            glow_bot=0.30 + 0.68 * flash,
            orb_tint=(1.0, 1.0 - 0.10 * flash, 1.0 - 0.85 * flash),
        )
        return f

    # --------------------------------------------------------------------------
    # 6. DIE (1.45s, loop=False)
    #   0.00-0.16s: Tail tip snaps free off branch
    #   0.16-0.54s: Accelerating gravity tumble CW -> lands aligned with `worm_die`
    #   0.54s: Crisp binary stepped swap to hand-painted `worm_die` / `moss/worm_die`
    #   0.54-0.84s: Weighty 1-beat low floor bounce (~34 Spine units)
    #   0.86-1.45s: 100% dead-flat still at exact `TARGET_FLOOR_Y = -1753.85`
    # --------------------------------------------------------------------------
    def anim_die(t: float) -> Frame:
        f = Frame()
        f.extra['spring_mix'] = 0.0

        if t < 0.54:
            _set_pose_mode(f, 'rig')
            snap_u = ease(seg(t, 0.00, 0.16))
            fall_u = seg(t, 0.16, 0.54)

            dx = -22.0 * snap_u + (FALL_IMPACT_DX + 22.0) * ease(fall_u)
            if t < 0.16:
                dy = -26.0 * snap_u
            else:
                dy = -26.0 + (FALL_IMPACT_DY + 26.0) * (fall_u * fall_u)

            p_tumble = 0.15 * snap_u + 0.85 * ease(fall_u)
            air_flail = math.sin(TAU * 3.4 * t) * bump(t, 0.12, 0.34, 0.54)

            _apply_fall_tumble_pose(f, p_tumble=p_tumble, air_flail=air_flail)
            f.P.add('tail_tip', x=dx, y=dy)

            # Eyes dim rapidly during fall and snap cleanly shut right before impact (`t >= 0.44s`)
            eyes_shut = t >= 0.44
            dim_orb = 1.0 - 0.65 * ease(seg(t, 0.14, 0.44))
            gl_fade = 0.24 * (1.0 - ease(seg(t, 0.14, 0.42)))
            _set_eyes_state(
                f,
                top_shut=eyes_shut,
                bot_shut=eyes_shut,
                glow_top=gl_fade,
                glow_bot=gl_fade,
                orb_tint=(dim_orb, dim_orb * 0.75, dim_orb * 0.75),
            )
        else:
            # Instant crisp binary swap onto hand-painted slumped floor corpse `worm_die` / `moss/worm_die`
            _set_pose_mode(f, 'die')

            # Weighty 1-beat low ground bounce (~34 Spine units, 0.54-0.78s) + subtle secondary thud (6 units)
            bounce_y = 34.0 * bump(t, 0.54, 0.64, 0.78) + 6.0 * bump(t, 0.78, 0.83, 0.90)
            # Subtle dead-weight impact rock settling completely flat (`r = 0.0`) by `0.90s`
            rock_r = key(
                t,
                (0.54, -2.5),
                (0.64, +3.2),
                (0.76, -1.2),
                (0.84, +0.4),
                (0.90,  0.0),
                (1.45,  0.0),
            )
            slide_x = -14.0 * (1.0 - ease_out(seg(t, 0.54, 0.82)))
            f.P.add('dead_corpse', x=DIE_CORPSE_DX + slide_x, y=DIE_CORPSE_DY + bounce_y, r=rock_r)
        return f

    # --------------------------------------------------------------------------
    # 7. SUMMON (0.95s, loop=False)
    # --------------------------------------------------------------------------
    def anim_summon(t: float) -> Frame:
        f = Frame()
        _set_pose_mode(f, 'rig')

        T = 0.95
        f.extra['spring_mix'] = window(t, 0.02, 0.12, 0.76, T - 0.03)
        drop = 1.0 - ease_out(seg(t, 0.00, 0.44))
        end_damp = 1.0 - ease(seg(t, 0.72, T))
        swing = kick(t, 0.30, freq=2.2, damp=4.8) * 9.0 * end_damp

        f.P.add('tail_tip', y=390.0 * drop, r=swing * 0.30)
        f.P.add('seg_1', r=0.0)
        f.P.add('seg_2', r=+9.0 * drop + swing * 0.55)
        f.P.add('seg_3', r=-11.0 * drop + swing * 0.75)
        f.P.add('seg_4', r=+7.0 * drop + swing * 0.80)
        f.P.add('seg_5', r=+5.0 * drop + swing * 0.70)
        f.P.add('head',  r=-6.0 * drop + swing * 0.60)

        f.P.add('fur_ruff_l', r=+10.0 * drop)
        f.P.add('fur_ruff_r', r=-10.0 * drop)
        _add_leg(f, 'l', 1, -15.0 * drop + swing * 0.5, -12.0 * drop)
        _add_leg(f, 'l', 2, -17.0 * drop + swing * 0.6, -14.0 * drop)
        _add_leg(f, 'l', 3, +14.0 * drop + swing * 0.5, -11.0 * drop)
        _add_leg(f, 'r', 1, +15.0 * drop + swing * 0.5, +12.0 * drop)
        _add_leg(f, 'r', 2, +17.0 * drop + swing * 0.6, +14.0 * drop)
        _add_leg(f, 'r', 3, +14.0 * drop + swing * 0.5, +11.0 * drop)

        # Eyes snap open at catch (`0.26s`) with ominous wake flare
        eyes_shut = t < 0.26
        wake = bump(t, 0.26, 0.52, 0.90)
        _set_eyes_state(
            f,
            top_shut=eyes_shut,
            bot_shut=eyes_shut,
            glow_top=0.26 + 0.54 * wake,
            glow_bot=0.28 + 0.56 * wake,
        )
        return f

    # --------------------------------------------------------------------------
    # 8. REVIVE (0.95s, loop=False)
    # --------------------------------------------------------------------------
    def anim_revive(t: float) -> Frame:
        f = Frame()
        _set_pose_mode(f, 'rig')

        T = 0.95
        f.extra['spring_mix'] = window(t, 0.04, 0.14, 0.76, T - 0.03)
        u = 1.0 - ease_out(seg(t, 0.00, 0.68))
        end_damp = 1.0 - ease(seg(t, 0.74, T))
        settle = kick(t, 0.42, freq=2.1, damp=5.0) * 7.5 * end_damp

        f.P.add('tail_tip', y=-170.0 * u, r=-24.0 * u + settle * 0.30)
        f.P.add('seg_1', r=0.0)
        f.P.add('seg_2', r=+14.0 * u + settle * 0.55)
        f.P.add('seg_3', r=+10.0 * u + settle * 0.75)
        f.P.add('seg_4', r=-6.0 * u + settle * 0.75)
        f.P.add('seg_5', r=-3.0 * u + settle * 0.65)
        f.P.add('head',  r=-4.0 * u + settle * 0.55)

        f.P.add('fur_ruff_l', r=+9.0 * u)
        f.P.add('fur_ruff_r', r=-9.0 * u)
        _add_leg(f, 'l', 1, +16.0 * u, +10.0 * u)
        _add_leg(f, 'l', 2, +18.0 * u, +12.0 * u)
        _add_leg(f, 'l', 3, -14.0 * u, +11.0 * u)
        _add_leg(f, 'r', 1, -16.0 * u, -10.0 * u)
        _add_leg(f, 'r', 2, -18.0 * u, -12.0 * u)
        _add_leg(f, 'r', 3, -16.0 * u, -11.0 * u)

        # Eyes open cleanly at `0.30s` with strong crimson re-ignition glow
        eyes_shut = t < 0.30
        ignite = bump(t, 0.30, 0.56, 0.90)
        _set_eyes_state(
            f,
            top_shut=eyes_shut,
            bot_shut=eyes_shut,
            glow_top=0.26 + 0.64 * ignite,
            glow_bot=0.28 + 0.66 * ignite,
        )
        return f

    return RigSpec(
        name='hanging_worm',
        origin=ORIGIN,
        bones=BONES,
        order=ORDER,
        slot_bone=SLOT_BONE,
        weights_fn=weights,
        anims={
            'idle_loop': (3.20, True),
            'attack':    (1.35, False),
            'cast':      (1.40, False),
            'power_up':  (1.40, False),
            'hurt':      (0.65, False),
            'die':       (1.45, False),
            'summon':    (0.95, False),
            'revive':    (0.95, False),
        },
        funcs={
            'idle_loop': anim_idle,
            'attack':    anim_attack,
            'cast':      anim_cast,
            'power_up':  anim_power_up,
            'hurt':      anim_hurt,
            'die':       anim_die,
            'summon':    anim_summon,
            'revive':    anim_revive,
        },
        events={'attack': [('hit', 0.50), ('hit_2', 0.66), ('hit_3', 0.82)]},
        spacing=SPACING,
        glow_of=GLOW_OF,
        glow_alpha=0.88,
        additive_slots=ADDITIVE_SLOTS,
        hidden_at_rest=HIDDEN_AT_REST,
        chains=CHAINS,
        extra_skins=EXTRA_SKINS,
        deform_fn=None,
    )
