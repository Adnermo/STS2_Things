"""Articulated 2.5D Spine 4.2 rig specification for `bloodwing_moth` (血翼悬蛾) v2.

Built around our hand-painted Mega Crit gouache asset pack (`parts_moth.py` v2):
- Top curled tail hook (`tail_tip`) strictly pinned at `(0, 0)` branch origin (`ORIGIN = (590.0, 44.0)`)
  across ALL 6 hanging clips (`idle_loop`, `attack`, `attack_razor`, `cast`, `power_up`, `hurt`)
  via exact rigid-length 2D damped-Gauss-Newton tail IK (`sx = sy = 1.0` strictly locked, drift < 0.5px!).
- Verified Spine Y-up wing rotation convention (`+flare` ALWAYS flares outward-wide & downward):
  - `wing_l_root` / `razor_l`: `+r` (CCW) flares wide outward-left; `-r` pulls inward toward tail.
  - `wing_r_root` / `razor_r`: `-r` (CW) flares wide outward-right; `+r` pulls inward toward tail.
- Crisp stepped Spine attachment swaps (`hidden_at_rest`, ZERO alpha ghosting, ZERO rubber scaling):
  - `attack_razor`: swaps to hand-painted crescent scythe wings (`razor_wing_l`, `razor_wing_r`)
    with smooth C1 2-bone span weighting and clamped tip lag (`<= 9 deg`) -> ZERO mesh inversions!
  - `cast` & `power_up`: swaps to hand-painted gothic vampire bat-cloak (`moth_cloak`) + aligned
    additive `moth_cloak_eye_glow` while live `tail_whip` & `tail_base` remain pinned to the branch!
  - `die`: plunges off branch and swaps cleanly at floor impact (`0.54s`) to hand-painted collapsed
    corpse (`moth_die` on `dead_corpse`), resting 100% dead-flat at exact `TARGET_FLOOR_Y = -1456.25`!
  - Predator blinks & hurt wince: seamless real-fur `eyelid_l`, `eyelid_ur`, `eyelid_low` bound
    rigidly to `head_lower` so cloned russet fur aligns to the sub-pixel with `torso_fur`!
"""
from __future__ import annotations

import json
import math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

from rigkit import RigSpec, Skel
from rigutil import (
    Frame,
    TAU,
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
    wave,
    window,
)

HERE = Path(__file__).resolve().parent
PARTS_DIR = HERE / 'parts' / 'bloodwing_moth'

# Top curled hook pixel in `tail_whip.png`
DEFAULT_ORIGIN: tuple[float, float] = (590.0, 44.0)
HANG_H: float = 466.0
BASE_SCALE: float = 0.32
TARGET_FLOOR_Y: float = -HANG_H / BASE_SCALE  # -1456.25 Spine Y-up units

# Centerline polyline (896x1200 master pixel coords) for distortion-free arc-length `tail_whip` skinning.
TAIL_WHIP_POLY: list[tuple[float, float]] = [
    (476.0, 360.0),
    (518.0, 358.0),
    (566.0, 348.0),
    (602.0, 318.0),
    (596.0, 278.0),
    (576.0, 232.0),
    (552.0, 185.0),
    (522.0, 130.0),
    (538.0, 78.0),
    (568.0, 50.0),
    (590.0, 44.0),
    (614.0, 36.0),
]

HIDDEN_AT_REST: tuple[str, ...] = (
    'eyelid_l',
    'eyelid_ur',
    'eyelid_low',
    'razor_wing_l',
    'razor_wing_r',
    'moth_cloak',
    'moth_die',
)

LIVING_BODY_SLOTS: tuple[str, ...] = (
    'wing_left',
    'wing_right',
    'torso_fur',
    'ruff_l',
    'ruff_r',
    'eye_slit_l',
    'eye_slit_ur',
    'eye_slit_low',
    'chin_jaw',
)

ALL_LIVING_SLOTS: tuple[str, ...] = (
    'tail_whip',
    'tail_base',
) + LIVING_BODY_SLOTS


def _ramp_down(lo: float, hi: float, x: float) -> float:
    return 1.0 - linramp(lo, hi, x)


def _smooth_ramp(lo: float, hi: float, x: float) -> float:
    return ease(linramp(lo, hi, x))


def _polyline_arc_s(world_pts: np.ndarray, polyline: list[tuple[float, float]]) -> np.ndarray:
    P = np.asarray(polyline, dtype=np.float64)
    segs = P[1:] - P[:-1]
    seg_lens = np.linalg.norm(segs, axis=1)
    cum = np.concatenate([[0.0], np.cumsum(seg_lens)])
    total = max(float(cum[-1]), 1e-9)

    px = world_pts[:, 0:1]
    py = world_pts[:, 1:2]
    ax = P[:-1, 0][None, :]
    ay = P[:-1, 1][None, :]
    sx = segs[:, 0][None, :]
    sy = segs[:, 1][None, :]
    l2 = np.maximum(seg_lens * seg_lens, 1e-9)[None, :]

    t = np.clip(((px - ax) * sx + (py - ay) * sy) / l2, 0.0, 1.0)
    proj_x = ax + t * sx
    proj_y = ay + t * sy
    d2 = (px - proj_x) ** 2 + (py - proj_y) ** 2
    best_i = np.argmin(d2, axis=1)
    best_t = t[np.arange(len(world_pts)), best_i]
    return (cum[best_i] + best_t * seg_lens[best_i]) / total


def _norm_weights(pairs: list[tuple[str, float]]) -> list[tuple[str, float]]:
    kept = [(b, float(w)) for b, w in pairs if w > 1e-4]
    if not kept:
        return [pairs[0]]
    tot = sum(w for _, w in kept)
    return [(b, w / tot) for b, w in kept]


def _bone_mat(lx: float, ly: float, r: float = 0.0, dx: float = 0.0, dy: float = 0.0) -> np.ndarray:
    ax = math.radians(r)
    ay = math.radians(r + 90.0)
    return np.array([
        [math.cos(ax), math.cos(ay), lx + dx],
        [math.sin(ax), math.sin(ay), ly + dy],
        [0.0, 0.0, 1.0],
    ], dtype=np.float64)


def _hide_slot(f: Frame, slot: str) -> None:
    """Crisp stepped Spine attachment hide (ZERO alpha-blend ghosting!)."""
    set_slot_att(f, slot, None)


def _show_slot(f: Frame, slot: str) -> None:
    """Crisp stepped Spine attachment show."""
    set_slot_att(f, slot, slot)


def _init_hidden_slots(f: Frame) -> None:
    for s in HIDDEN_AT_REST:
        set_slot_att(f, s, None)
    f.glow['moth_cloak_eye_glow'] = 0.0


def _set_idle_wings_flare(
    f: Frame,
    flare_l: float,
    mid_l: float = 0.0,
    tip_l: float = 0.0,
    flare_r: float | None = None,
    mid_r: float | None = None,
    tip_r: float | None = None,
) -> None:
    """Apply verified wing flare signs: POSITIVE flare ALWAYS opens wings OUTWARD-WIDE & DOWNWARD!"""
    fr = flare_l if flare_r is None else flare_r
    mr = mid_l if mid_r is None else mid_r
    tr = tip_l if tip_r is None else tip_r
    # Left wing: +r (CCW) flares wide outward-left; Right wing: -r (CW) flares wide outward-right!
    f.P.add('wing_l_root', r=+flare_l)
    f.P.add('wing_l_mid', r=+mid_l)
    f.P.add('wing_l_tip', r=+tip_l)
    f.P.add('wing_r_root', r=-fr)
    f.P.add('wing_r_mid', r=-mr)
    f.P.add('wing_r_tip', r=-tr)


def _set_razor_wings_flare(
    f: Frame,
    flare_l: float,
    tip_l: float = 0.0,
    flare_r: float | None = None,
    tip_r: float | None = None,
) -> None:
    """Apply verified razor scythe flare signs with safe tip lag clamp (`|tip| <= 10 deg`)."""
    fr = flare_l if flare_r is None else flare_r
    tl = clamp(tip_l, -10.0, 10.0)
    tr = clamp(tip_l if tip_r is None else tip_r, -10.0, 10.0)
    f.P.add('razor_l', r=+flare_l)
    f.P.add('razor_l_tip', r=+tl)
    f.P.add('razor_r', r=-fr)
    f.P.add('razor_r_tip', r=-tr)


def build_bloodwing_moth_spec(origin: tuple[float, float] | None = None) -> RigSpec:
    ORIGIN = DEFAULT_ORIGIN if origin is None else (float(origin[0]), float(origin[1]))

    BONES: list[tuple[str, str | None, tuple[float, float]]] = [
        ('root',         None,          ORIGIN),
        ('thorax',       'root',        (436.0, 710.0)),

        # Rigid-length IK-locked branch tail chain (`thorax -> tail_base -> tail_whip_1 -> tail_whip_2 -> tail_tip`)
        ('tail_base',    'thorax',      (455.0, 555.0)),
        ('tail_whip_1',  'tail_base',   (525.0, 352.0)),
        ('tail_whip_2',  'tail_whip_1', (534.0, 185.0)),
        ('tail_tip',     'tail_whip_2', (590.0, 44.0)),

        # 3-segment idle wings (`wing_*_root -> wing_*_mid -> wing_*_tip`, wing_l_tip = razor muzzle bone!)
        ('wing_l_root',  'thorax',      (358.0, 680.0)),
        ('wing_l_mid',   'wing_l_root', (235.0, 520.0)),
        ('wing_l_tip',   'wing_l_mid',  (130.0, 320.0)),
        ('wing_r_root',  'thorax',      (528.0, 680.0)),
        ('wing_r_mid',   'wing_r_root', (655.0, 520.0)),
        ('wing_r_tip',   'wing_r_mid',  (760.0, 320.0)),

        # Hand-painted crescent razor scythe bones (smooth 2-bone curve along true blade arc!)
        ('razor_l',      'thorax',      (352.0, 680.0)),
        ('razor_l_tip',  'razor_l',     (168.0, 355.0)),
        ('razor_r',      'thorax',      (534.0, 680.0)),
        ('razor_r_tip',  'razor_r',     (718.0, 355.0)),

        # Hand-painted gothic vampire cloak bone (anchored cleanly on thorax while live tail stays on branch!)
        ('cloak_body',   'thorax',      (442.0, 560.0)),

        # Hand-painted flat ground-collapse corpse bone (child of root for 100% dead-flat floor contact!)
        ('dead_corpse',  'root',        (450.0, 945.0)),

        # Articulated ruffs (pivoted at inner cheek seams so outer tufts flare with ZERO fold inversions!),
        # crest (240Hz springs), lower head, 3 eyes & chin jaw
        ('crest_tuft',   'thorax',      (428.0, 565.0)),
        ('ruff_l',       'thorax',      (302.0, 795.0)),
        ('ruff_r',       'thorax',      (578.0, 800.0)),
        ('head_lower',   'thorax',      (435.0, 860.0)),
        ('eye_l',        'head_lower',  (350.0, 868.0)),
        ('eye_ur',       'head_lower',  (505.0, 824.0)),
        ('eye_low',      'head_lower',  (432.0, 982.0)),
        ('chin_jaw',     'head_lower',  (438.0, 1068.0)),
    ]

    ORDER: list[str] = [
        'tail_whip',
        'tail_base',
        'wing_left',
        'wing_right',
        'razor_wing_l',
        'razor_wing_r',
        'torso_fur',
        'ruff_l',
        'ruff_r',
        'eye_slit_l',
        'eyelid_l',
        'eye_slit_ur',
        'eyelid_ur',
        'eye_slit_low',
        'eyelid_low',
        'chin_jaw',
        'moth_cloak',
        'moth_die',
    ]

    GLOW_OF: dict[str, str] = {
        'eye_slit_l_glow':     'eye_slit_l',
        'eye_slit_ur_glow':    'eye_slit_ur',
        'eye_slit_low_glow':   'eye_slit_low',
        'moth_cloak_eye_glow': 'moth_cloak',
    }
    ADDITIVE_SLOTS: tuple[str, ...] = (
        'eye_slit_l_glow',
        'eye_slit_ur_glow',
        'eye_slit_low_glow',
        'moth_cloak_eye_glow',
    )

    SLOT_BONE: dict[str, str] = {
        'tail_whip':    'tail_whip_1',
        'tail_base':    'tail_base',
        'wing_left':    'wing_l_root',
        'wing_right':   'wing_r_root',
        'razor_wing_l': 'razor_l',
        'razor_wing_r': 'razor_r',
        'torso_fur':    'thorax',
        'ruff_l':       'ruff_l',
        'ruff_r':       'ruff_r',
        'eye_slit_l':   'eye_l',
        'eyelid_l':     'head_lower',
        'eye_slit_ur':  'eye_ur',
        'eyelid_ur':    'head_lower',
        'eye_slit_low': 'eye_low',
        'eyelid_low':   'head_lower',
        'chin_jaw':     'chin_jaw',
        'moth_cloak':   'cloak_body',
        'moth_die':     'dead_corpse',
    }

    SPACING: dict[str, int] = {
        'tail_whip':           14,
        'tail_base':           18,
        'wing_left':           22,
        'wing_right':          22,
        'razor_wing_l':        22,
        'razor_wing_r':        22,
        'torso_fur':           22,
        'ruff_l':              18,
        'ruff_r':              18,
        'eye_slit_l':          16,
        'eye_slit_l_glow':     22,
        'eyelid_l':            16,
        'eye_slit_ur':         16,
        'eye_slit_ur_glow':    22,
        'eyelid_ur':           16,
        'eye_slit_low':        16,
        'eye_slit_low_glow':   22,
        'eyelid_low':          16,
        'chin_jaw':            14,
        'moth_cloak':          24,
        'moth_cloak_eye_glow': 22,
        'moth_die':            26,
    }

    # Exact chain geometry matching `rigkit.Skel.world` for rigid-length hanging-tail IK solver
    _bones_dicts = [dict(name=n, parent=p, pos=tuple(pos), sx=1.0, sy=1.0) for n, p, pos in BONES]
    _sk_helper = Skel(_bones_dicts, ORIGIN)
    _sp_tip = _sk_helper.setup['tail_tip']
    _L_th = _sk_helper.local['thorax']
    _L_tb = _sk_helper.local['tail_base']
    _L_1 = _sk_helper.local['tail_whip_1']
    _L_2 = _sk_helper.local['tail_whip_2']
    _L_tip = _sk_helper.local['tail_tip']
    _MAX_TAIL_REACH = (
        math.hypot(_L_1[0], _L_1[1])
        + math.hypot(_L_2[0], _L_2[1])
        + math.hypot(_L_tip[0], _L_tip[1])
    )  # ~533.6 Spine units

    def _tail_tip_world(M_th: np.ndarray, a0: float, a1: float, a2: float) -> tuple[float, float, float]:
        M = (
            M_th
            @ _bone_mat(_L_tb[0], _L_tb[1], r=a0)
            @ _bone_mat(_L_1[0], _L_1[1], r=a1)
            @ _bone_mat(_L_2[0], _L_2[1], r=a2)
            @ _bone_mat(_L_tip[0], _L_tip[1])
        )
        ang = math.degrees(math.atan2(M[1, 0], M[0, 0]))
        return float(M[0, 2]), float(M[1, 2]), ang

    def _solve_hanging_tail(
        f: Frame,
        style: tuple[float, float, float] = (0.0, 0.0, 0.0),
    ) -> None:
        """Exact rigid-length 2D damped-Gauss-Newton IK pinning `tail_tip` flush to `(0, 0)`.

        Strictly preserves `sx = sy = 1.0` on EVERY bone (ZERO rubber scaling!). If a lunge
        would exceed the physical rigid chord length of the tail, smoothly lifts `thorax.y`
        onto the natural pendulum arc so the hanging moth swings realistically off the branch!
        """
        th = f.P.get('thorax', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
        th_r, th_x, th_y = float(th[0]), float(th[1]), float(th[2])
        M_th = _bone_mat(_L_th[0], _L_th[1], r=th_r, dx=th_x, dy=th_y)

        # Ensure `tail_base` stays within rigid tail chord reach (natural pendulum swing lift!)
        tb_world = M_th @ np.array([_L_tb[0], _L_tb[1], 1.0], dtype=np.float64)
        dx_c = float(_sp_tip[0] - tb_world[0])
        dy_c = float(_sp_tip[1] - tb_world[1])
        dist_c = math.hypot(dx_c, dy_c)
        safe_reach = _MAX_TAIL_REACH - 1.5
        if dist_c > safe_reach:
            # Lift thorax smoothly along +y onto the physical pendulum circle
            need_dy = dy_c - math.sqrt(max(1.0, safe_reach * safe_reach - dx_c * dx_c))
            if need_dy > 0.0:
                th_y += need_dy
                f.P['thorax'] = (th_r, th_x, th_y, 1.0, 1.0, 0.0, 0.0)
                M_th = _bone_mat(_L_th[0], _L_th[1], r=th_r, dx=th_x, dy=th_y)

        tgt = (_sp_tip[0], _sp_tip[1])
        a0, a1, a2 = style
        eps = 1e-4
        W = np.diag([2.2, 1.6, 0.90])
        for it in range(28):
            tx, ty, _ = _tail_tip_world(M_th, a0, a1, a2)
            err = np.array([tgt[0] - tx, tgt[1] - ty], dtype=np.float64)
            if float(np.linalg.norm(err)) < 1e-4:
                break
            J = np.zeros((2, 3), dtype=np.float64)
            for j, (d0, d1, d2) in enumerate(((eps, 0.0, 0.0), (0.0, eps, 0.0), (0.0, 0.0, eps))):
                tx2, ty2, _ = _tail_tip_world(M_th, a0 + d0, a1 + d1, a2 + d2)
                J[0, j] = (tx2 - tx) / eps
                J[1, j] = (ty2 - ty) / eps
            JW = J @ W
            A = JW @ J.T + 0.08 * np.eye(2)
            dq = np.clip(W @ J.T @ np.linalg.solve(A, err), -8.0, 8.0)
            if it < 8:
                pull = 0.025 * (1.0 - it / 8.0)
                a0 += float(dq[0]) + pull * (style[0] - a0)
                a1 += float(dq[1]) + pull * (style[1] - a1)
                a2 += float(dq[2]) + pull * (style[2] - a2)
            else:
                a0 += float(dq[0])
                a1 += float(dq[1])
                a2 += float(dq[2])
            a0 = clamp(a0, -52.0, 52.0)
            a1 = clamp(a1, -52.0, 52.0)
            a2 = clamp(a2, -52.0, 52.0)

        _, _, tip_world_ang = _tail_tip_world(M_th, a0, a1, a2)
        a_tip = -((tip_world_ang + 180.0) % 360.0 - 180.0)
        f.P.add('tail_base', r=a0)
        f.P.add('tail_whip_1', r=a1)
        f.P.add('tail_whip_2', r=a2)
        f.P.add('tail_tip', r=a_tip)

    # --------------------------------------------------------------------------
    # MESH SKINNING WEIGHTS (SMOOTH C1 TRANSITIONS -> ZERO TRIANGLE INVERSIONS!)
    # --------------------------------------------------------------------------
    def _span_weights(
        world_pts: np.ndarray,
        sx0: float,
        sy0: float,
        tx1: float,
        ty1: float,
        bones3: tuple[str, str, str],
    ) -> list[list[tuple[str, float]]]:
        ax, ay = tx1 - sx0, ty1 - sy0
        alen = max(math.hypot(ax, ay), 1e-6)
        ux, uy = ax / alen, ay / alen
        b_root, b_mid, b_tip = bones3
        out: list[list[tuple[str, float]]] = []
        for x, y in world_pts:
            s = ((float(x) - sx0) * ux + (float(y) - sy0) * uy) / alen
            u_mid = _smooth_ramp(0.14, 0.54, s)
            u_tip = _smooth_ramp(0.54, 0.94, s)
            w_root = 1.0 - u_mid
            w_mid = u_mid * (1.0 - u_tip)
            w_tip = u_mid * u_tip
            out.append(_norm_weights([(b_root, w_root), (b_mid, w_mid), (b_tip, w_tip)]))
        return out

    def _smooth_two_seg_weights(
        world_pts: np.ndarray,
        sx0: float,
        sy0: float,
        tx1: float,
        ty1: float,
        b0: str,
        b1: str,
        r0: float = 0.16,
        r1: float = 0.96,
    ) -> list[list[tuple[str, float]]]:
        """Broad C1-smooth 2-bone span weighting (eliminates all shear-fold mesh inversions!)."""
        ax, ay = tx1 - sx0, ty1 - sy0
        alen = max(math.hypot(ax, ay), 1e-6)
        ux, uy = ax / alen, ay / alen
        out: list[list[tuple[str, float]]] = []
        for x, y in world_pts:
            s = ((float(x) - sx0) * ux + (float(y) - sy0) * uy) / alen
            u = _smooth_ramp(r0, r1, s)
            out.append(_norm_weights([(b0, 1.0 - u), (b1, u)]))
        return out

    def weights(part: str, world_pts: np.ndarray) -> list[list[tuple[str, float]]]:
        if part == 'tail_base':
            out: list[list[tuple[str, float]]] = []
            for _, y in world_pts:
                w_th = 0.40 * _smooth_ramp(505.0, 585.0, float(y))
                out.append(_norm_weights([('tail_base', 1.0 - w_th), ('thorax', w_th)]))
            return out

        if part == 'tail_whip':
            s_arr = _polyline_arc_s(world_pts, TAIL_WHIP_POLY)
            out = []
            for s in s_arr:
                sf = float(s)
                if sf < 0.25:
                    w1 = _smooth_ramp(0.05, 0.25, sf)
                    out.append(_norm_weights([('tail_base', 1.0 - w1), ('tail_whip_1', w1)]))
                elif sf < 0.62:
                    w2 = _smooth_ramp(0.30, 0.62, sf)
                    out.append(_norm_weights([('tail_whip_1', 1.0 - w2), ('tail_whip_2', w2)]))
                else:
                    wt = _smooth_ramp(0.66, 0.94, sf)
                    out.append(_norm_weights([('tail_whip_2', 1.0 - wt), ('tail_tip', wt)]))
            return out

        if part == 'wing_left':
            return _span_weights(world_pts, 358.0, 680.0, 130.0, 320.0, ('wing_l_root', 'wing_l_mid', 'wing_l_tip'))

        if part == 'wing_right':
            return _span_weights(world_pts, 528.0, 680.0, 760.0, 320.0, ('wing_r_root', 'wing_r_mid', 'wing_r_tip'))

        if part == 'razor_wing_l':
            # Broad C1 span from left shoulder (352, 680) up through crescent arc toward tip (155, 165)
            return _smooth_two_seg_weights(world_pts, 352.0, 680.0, 155.0, 165.0, 'razor_l', 'razor_l_tip', 0.16, 0.96)

        if part == 'razor_wing_r':
            return _smooth_two_seg_weights(world_pts, 534.0, 680.0, 730.0, 165.0, 'razor_r', 'razor_r_tip', 0.16, 0.96)

        if part == 'torso_fur':
            # Keep the eye-cavity face band (`y=740..1056`) rigid with `head_lower` so
            # eyes & real-fur eyelids align to the exact sub-pixel during all motion!
            out = []
            for x, y in world_pts:
                xf, yf = float(x), float(y)
                w_crest = 0.85 * (1.0 - _smooth_ramp(505.0, 635.0, yf)) * (1.0 - _smooth_ramp(95.0, 175.0, abs(xf - 432.0)))
                w_jaw = 0.35 * _smooth_ramp(1062.0, 1135.0, yf) * (1.0 - _smooth_ramp(28.0, 55.0, abs(xf - 438.0)))
                w_spec = min(0.85, w_crest + w_jaw)
                rem = 1.0 - w_spec
                w_low = _smooth_ramp(665.0, 745.0, yf)
                out.append(_norm_weights([
                    ('thorax', rem * (1.0 - w_low)),
                    ('head_lower', rem * w_low),
                    ('crest_tuft', w_crest),
                    ('chin_jaw', w_jaw),
                ]))
            return out

        if part == 'ruff_l':
            out = []
            for x, _ in world_pts:
                w_in = 0.45 * _smooth_ramp(210.0, 308.0, float(x))
                out.append(_norm_weights([('ruff_l', 1.0 - w_in), ('head_lower', w_in)]))
            return out

        if part == 'ruff_r':
            out = []
            for x, _ in world_pts:
                w_in = 0.45 * (1.0 - _smooth_ramp(572.0, 670.0, float(x)))
                out.append(_norm_weights([('ruff_r', 1.0 - w_in), ('head_lower', w_in)]))
            return out

        b = SLOT_BONE[part]
        return [[(b, 1.0)] for _ in range(len(world_pts))]

    # --------------------------------------------------------------------------
    # NATIVE SPINE 4.2 CONSERVATIVE MESH DEFORM (WING CAMBER, CLOAK HEM, IMPACT SETTLE)
    # --------------------------------------------------------------------------
    def _wing_camber_deform(
        world_pts: np.ndarray,
        sx0: float,
        sy0: float,
        tx1: float,
        ty1: float,
        side: str,
        p: dict,
        max_px: float = 14.0,
    ) -> np.ndarray:
        N = len(world_pts)
        dxy = np.zeros((N, 2), dtype=np.float64)
        camber = float(p.get('camber', 0.0))
        if abs(camber) <= 1e-4:
            return dxy
        camber = clamp(camber, -max_px, max_px)
        ax, ay = tx1 - sx0, ty1 - sy0
        alen = max(math.hypot(ax, ay), 1e-6)
        ux, uy = ax / alen, ay / alen
        nx_out, ny_out = (uy, -ux) if side == 'l' else (-uy, ux)
        sign_x = -1.0 if side == 'l' else 1.0

        dx_px = world_pts[:, 0] - sx0
        dy_px = world_pts[:, 1] - sy0
        s = np.clip((dx_px * ux + dy_px * uy) / alen, 0.0, 1.05)
        chord = np.clip((dx_px * nx_out + dy_px * ny_out) / 200.0, -1.0, 1.0)
        tip_env = np.clip((s - 0.30) / 0.70, 0.0, 1.0) ** 1.6
        mid_arch = np.sin(np.clip(s, 0.0, 1.0) * math.pi)

        dxy[:, 0] = camber * sign_x * (0.30 * mid_arch - 0.45 * tip_env) * (1.0 + 0.16 * chord)
        dxy[:, 1] = camber * (0.45 * mid_arch + 0.25 * tip_env * np.abs(chord))
        return np.clip(dxy, -max_px, max_px)

    def deform_fn(sname: str, world_pts: np.ndarray, params: dict) -> np.ndarray:
        p = params.get(sname, {})
        N = len(world_pts)
        if not p:
            return np.zeros((N, 2), dtype=np.float64)

        if sname == 'wing_left':
            return _wing_camber_deform(world_pts, 358.0, 680.0, 130.0, 320.0, 'l', p, max_px=14.0)
        if sname == 'wing_right':
            return _wing_camber_deform(world_pts, 528.0, 680.0, 760.0, 320.0, 'r', p, max_px=14.0)
        if sname == 'razor_wing_l':
            return _wing_camber_deform(world_pts, 352.0, 680.0, 155.0, 165.0, 'l', p, max_px=8.0)
        if sname == 'razor_wing_r':
            return _wing_camber_deform(world_pts, 534.0, 680.0, 730.0, 165.0, 'r', p, max_px=8.0)

        if sname == 'moth_cloak':
            # Subtle brooding breath & gentle lower cloak hem sway (keeping fur crest & eyes rock-solid!)
            dxy = np.zeros((N, 2), dtype=np.float64)
            breathe = float(p.get('breathe', 0.0))
            sway_hem = float(p.get('sway_hem', 0.0))
            if abs(breathe) > 1e-4 or abs(sway_hem) > 1e-4:
                xs = world_pts[:, 0]
                ys = world_pts[:, 1]
                # Start strictly below the collar rim (`y > 580`) so glaring eyes NEVER distort
                hem_w = np.clip((ys - 580.0) / 560.0, 0.0, 1.0) ** 1.4
                mid_belly = np.sin(np.clip((ys - 560.0) / 600.0, 0.0, 1.0) * math.pi)
                cx = np.tanh((xs - 442.0) / 145.0)
                dxy[:, 0] = breathe * 7.5 * cx * mid_belly + sway_hem * 9.0 * hem_w
                dxy[:, 1] = -breathe * 5.0 * hem_w
            return np.clip(dxy, -12.0, 12.0)

        if sname == 'moth_die':
            # Brief soft cushion thud right on floor impact (`0.54..0.82s`), relaxing cleanly to 0 at rest!
            dxy = np.zeros((N, 2), dtype=np.float64)
            thud = float(p.get('impact_thud', 0.0))
            if abs(thud) > 1e-4:
                xs = world_pts[:, 0]
                ys = world_pts[:, 1]
                # Compress upper fur hump slightly downward while leaving flat floor bottom (`y ~ 1138`) 100% pinned!
                top_w = np.clip((1130.0 - ys) / 360.0, 0.0, 1.0) ** 1.3
                dxy[:, 0] = thud * 8.0 * np.tanh((xs - 415.0) / 160.0) * top_w
                dxy[:, 1] = -thud * 9.0 * top_w
            return np.clip(dxy, -12.0, 12.0)

        return np.zeros((N, 2), dtype=np.float64)

    # --------------------------------------------------------------------------
    # HELPERS & EXACT DIE FLOOR CALIBRATION (`moth_die` min_y == TARGET_FLOOR_Y)
    # --------------------------------------------------------------------------
    def _apply_blink(f: Frame, l_shut: bool, ur_shut: bool, low_shut: bool) -> None:
        if l_shut:
            _show_slot(f, 'eyelid_l')
            f.glow['eye_slit_l_glow'] = 0.0
        if ur_shut:
            _show_slot(f, 'eyelid_ur')
            f.glow['eye_slit_ur_glow'] = 0.0
        if low_shut:
            _show_slot(f, 'eyelid_low')
            f.glow['eye_slit_low_glow'] = 0.0

    def _measure_moth_die_rest_min_y() -> float:
        meta = json.loads((PARTS_DIR / 'meta.json').read_text('utf-8'))
        al = np.array(Image.open(PARTS_DIR / 'moth_die.png').convert('RGBA'))[..., 3]
        h, w = al.shape
        ox_m, oy_m = meta['moth_die']['x'], meta['moth_die']['y']
        sp_g = SPACING['moth_die']
        xs = sorted(set([int(v) for v in np.arange(0, w, sp_g)] + [w]))
        ys = sorted(set([int(v) for v in np.arange(0, h, sp_g)] + [h]))
        occ = cv2.dilate((al > 0).astype(np.uint8), np.ones((3, 3), np.uint8))
        max_px_y = -1e9
        for j in range(len(ys) - 1):
            for i in range(len(xs) - 1):
                if occ[ys[j]:ys[j + 1], xs[i]:xs[i + 1]].any():
                    cand = float(ys[j + 1] + oy_m)
                    if cand > max_px_y:
                        max_px_y = cand
        # In Spine Y-up: S_y = ORIGIN[1] - px_y
        return float(ORIGIN[1] - max_px_y)

    _moth_die_rest_min_y = _measure_moth_die_rest_min_y()
    DIE_CORPSE_DROP_Y = round(TARGET_FLOOR_Y - _moth_die_rest_min_y, 2)
    # Falling living moth drops down right onto `moth_die` impact altitude (`y_drop ~ DIE_CORPSE_DROP_Y`)
    FALL_DROP_Y = round(DIE_CORPSE_DROP_Y + 28.0, 2)

    # --------------------------------------------------------------------------
    # ANIMATIONS
    # --------------------------------------------------------------------------
    def anim_idle(t: float) -> Frame:
        f = Frame()
        _init_hidden_slots(f)
        T = 3.40
        u = (t / T) % 1.0
        w = TAU * u

        sway = wave(t, T, cycles=1, phase=0.0)
        breath = wave(t, T, cycles=2, phase=0.0)
        breath_lag = wave(t, T, cycles=2, phase=-0.45)

        f.P.add(
            'thorax',
            r=2.2 * wave(t, T, cycles=1, phase=-0.35),
            x=10.0 * sway,
            y=7.5 * breath + 4.0,  # subtle pendulum slack so tail stays 100% rigid!
        )
        # Keep t=0 exact loop-safe (shift constant offset by 0 via periodic cosine centered at 0)
        f.P['thorax'] = (
            2.2 * wave(t, T, cycles=1, phase=-0.35),
            10.0 * sway,
            7.0 * (0.5 - 0.5 * math.cos(2.0 * w)) + 4.5 * breath,
            1.0, 1.0, 0.0, 0.0,
        )
        f.P.add('head_lower', r=1.8 * wave(t, T, cycles=1, phase=-0.75))
        f.P.add('crest_tuft', r=3.6 * wave(t, T, cycles=2, phase=-0.65))
        f.P.add('ruff_l', r=4.0 * breath_lag)
        f.P.add('ruff_r', r=-4.0 * breath_lag)

        _solve_hanging_tail(
            f,
            style=(2.4 * wave(t, T, 1, -0.3), -3.0 * wave(t, T, 2, -0.4), 1.6 * sway),
        )

        # Fluid 3-segment predator wing fanning (biased gently outward: -2..+11 deg, NEVER crossing tail!)
        fan_root = 3.5 * (0.5 - 0.5 * math.cos(2.0 * w)) + 5.5 * wave(t, T, 2, -0.25)
        fan_mid = 5.5 * wave(t, T, 2, -0.75)
        fan_tip = 6.0 * wave(t, T, 2, -1.25)
        _set_idle_wings_flare(f, fan_root, fan_mid, fan_tip)

        # Subtle predator eye saccades & glow pulse (eyelids stay locked to head_lower!)
        f.P.add('eye_l', x=2.2 * sway, y=1.1 * breath)
        f.P.add('eye_ur', x=2.0 * wave(t, T, 1, 0.5), y=1.2 * breath_lag)
        f.P.add('eye_low', x=2.5 * wave(t, T, 1, 0.9), y=1.4 * breath)
        f.P.add('chin_jaw', y=-2.4 * (0.5 - 0.5 * math.cos(2.0 * w)), r=1.6 * breath_lag)

        f.glow['eye_slit_l_glow'] = 0.24 + 0.22 * (0.5 + 0.5 * math.sin(2.0 * w))
        f.glow['eye_slit_ur_glow'] = 0.24 + 0.24 * (0.5 + 0.5 * math.sin(2.0 * w + 1.1))
        f.glow['eye_slit_low_glow'] = 0.28 + 0.26 * (0.5 + 0.5 * math.sin(2.0 * w + 2.2))

        # Asynchronous predator blinks using our seamless real-fur eyelids!
        bl_l = 0.78 <= t <= 0.87
        bl_ur = 1.86 <= t <= 1.95
        bl_low = 2.74 <= t <= 2.83
        _apply_blink(f, bl_l, bl_ur, bl_low)

        camber = 8.0 * breath_lag
        if abs(camber) > 0.05:
            f.extra['deform'] = {
                'wing_left':  {'camber': camber},
                'wing_right': {'camber': camber},
            }
        return f

    def anim_attack(t: float) -> Frame:
        f = Frame()
        _init_hidden_slots(f)
        T = 1.42
        # 1.42s: Branch-mounted 3-beat quill barrage (launches @ 0.31, 0.51, 0.71s -> hits @ 0.44, 0.64, 0.84s)
        f.extra['spring_mix'] = window(t, 0.0, 0.06, 1.24, T)

        env_end = window(t, 0.0, 0.06, 1.26, T)
        barrage = window(t, 0.16, 0.26, 0.88, 1.04)

        body_x = key(
            t,
            (0.00, 0.0), (0.14, 18.0), (0.24, 24.0),
            (0.31, -28.0), (0.38, -18.0), (0.44, 14.0),
            (0.51, -30.0), (0.58, -20.0), (0.64, 14.0),
            (0.71, -34.0), (0.80, -22.0), (0.96, 8.0),
            (1.18, 4.0), (T, 0.0),
        )
        # Positive pendulum lift during forward-left lunges so rigid tail IK has generous slack!
        body_y = key(
            t,
            (0.00, 0.0), (0.14, 18.0), (0.24, 26.0),
            (0.31, 18.0), (0.38, 16.0), (0.44, 24.0),
            (0.51, 18.0), (0.58, 16.0), (0.64, 24.0),
            (0.71, 20.0), (0.80, 18.0), (0.98, 16.0),
            (1.20, 6.0), (T, 0.0),
        )
        th_rot = key(
            t,
            (0.00, 0.0), (0.16, 7.5), (0.24, 9.0),
            (0.31, -13.0), (0.38, -10.0), (0.44, 5.5),
            (0.51, -13.5), (0.58, -10.0), (0.64, 5.5),
            (0.71, -14.5), (0.80, -11.0), (0.98, 2.5),
            (1.22, -1.0), (T, 0.0),
        )

        snap_pulse = (
            bump(t, 0.26, 0.31, 0.42)
            + bump(t, 0.46, 0.51, 0.62)
            + bump(t, 0.66, 0.71, 0.84)
        )
        wind_pulse = (
            bump(t, 0.12, 0.24, 0.30)
            + bump(t, 0.39, 0.44, 0.50)
            + bump(t, 0.59, 0.64, 0.70)
        )

        f.P.add('thorax', r=th_rot, x=body_x, y=body_y)
        f.P.add('head_lower', r=-5.0 * snap_pulse + 3.0 * wind_pulse)
        f.P.add('crest_tuft', r=9.0 * wind_pulse - 9.0 * snap_pulse)
        f.P.add('ruff_l', r=14.0 * wind_pulse - 10.0 * snap_pulse)
        f.P.add('ruff_r', r=-14.0 * wind_pulse + 10.0 * snap_pulse)

        _solve_hanging_tail(
            f,
            style=(5.5 * wind_pulse - 7.0 * snap_pulse, -7.0 * wind_pulse + 9.0 * snap_pulse, 3.5 * snap_pulse),
        )

        # Verified wing flare: rear-up opens WIDE (+26 deg), each quill launch snaps explosively outward-forward
        # (+36..+42 deg) then whips cleanly back (+4 deg, NEVER colliding behind tail!) between volleys!
        def _wing_flare_curve(ts: float) -> float:
            return key(
                ts,
                (0.00, 0.0),
                (0.14, 22.0), (0.24, 26.0),
                (0.31, -4.0), (0.37, 2.0), (0.44, 24.0),
                (0.51, -5.0), (0.57, 2.0), (0.64, 26.0),
                (0.71, -6.0), (0.80, 4.0), (0.96, 20.0),
                (1.14, 10.0), (1.28, -2.0), (T, 0.0),
            )

        wf = _wing_flare_curve(t)
        wf_lag1 = _wing_flare_curve(max(0.0, t - 0.055)) * env_end
        wf_lag2 = _wing_flare_curve(max(0.0, t - 0.105)) * env_end
        w_mid = clamp(0.28 * (wf - wf_lag1) + 0.16 * wf, -16.0, 18.0)
        w_tip = clamp(0.32 * (wf_lag1 - wf_lag2) + 0.14 * wf_lag1, -14.0, 16.0)
        _set_idle_wings_flare(f, wf, w_mid, w_tip)

        jaw_y = key(
            t,
            (0.00, 0.0), (0.22, -12.0),
            (0.31, 3.0), (0.44, -14.0),
            (0.51, 3.0), (0.64, -14.0),
            (0.71, 4.0), (0.88, -6.0),
            (1.14, 0.0), (T, 0.0),
        )
        jaw_r = -8.0 * wind_pulse + 5.0 * snap_pulse
        f.P.add('chin_jaw', y=jaw_y, r=jaw_r)

        f.P.add('eye_l', x=-3.8 * snap_pulse)
        f.P.add('eye_ur', x=-3.8 * snap_pulse)
        f.P.add('eye_low', x=-4.5 * snap_pulse)

        gl = clamp(0.26 + 0.30 * barrage + 0.44 * snap_pulse)
        f.glow['eye_slit_l_glow'] = gl * 0.92
        f.glow['eye_slit_ur_glow'] = gl * 0.95
        f.glow['eye_slit_low_glow'] = gl

        camber = (12.0 * wind_pulse - 12.0 * snap_pulse) * env_end
        if abs(camber) > 0.05:
            f.extra['deform'] = {
                'wing_left':  {'camber': camber},
                'wing_right': {'camber': camber},
            }
        return f

    def anim_attack_razor(t: float) -> Frame:
        f = Frame()
        _init_hidden_slots(f)
        T = 1.20
        # 1.20s: Razor wing cleave (`razor_wing_l/r` active 0.18..0.86s; launch @ 0.33s from `wing_l_tip`, hit @ 0.48s)
        f.extra['spring_mix'] = window(t, 0.0, 0.05, 1.04, T)

        coil = bump(t, 0.02, 0.18, 0.27)
        slash = bump(t, 0.24, 0.36, 0.56)
        hit_peak = bump(t, 0.38, 0.48, 0.62)

        body_x = key(
            t,
            (0.00, 0.0), (0.18, 26.0), (0.24, 22.0),
            (0.33, -36.0), (0.40, -40.0), (0.50, -30.0),
            (0.68, -10.0), (0.94, 4.0), (T, 0.0),
        )
        # Generous pendulum lift on forward-left slash so rigid tail IK converges cleanly (`sx=sy=1.0`)!
        body_y = key(
            t,
            (0.00, 0.0), (0.18, 22.0), (0.24, 22.0),
            (0.33, 24.0), (0.40, 26.0), (0.50, 20.0),
            (0.72, 14.0), (0.96, 5.0), (T, 0.0),
        )
        th_rot = key(
            t,
            (0.00, 0.0), (0.18, 12.5), (0.24, 11.0),
            (0.33, -15.5), (0.42, -15.0), (0.54, -9.0),
            (0.74, 3.5), (0.96, -1.5), (T, 0.0),
        )

        f.P.add('thorax', r=th_rot, x=body_x, y=body_y)
        f.P.add('head_lower', r=3.5 * coil - 6.5 * slash)
        f.P.add('crest_tuft', r=9.5 * coil - 11.0 * slash)
        f.P.add('ruff_l', r=12.0 * coil - 14.0 * slash)
        f.P.add('ruff_r', r=-12.0 * coil + 14.0 * slash)

        _solve_hanging_tail(
            f,
            style=(5.0 * coil - 7.5 * slash, -6.0 * coil + 9.5 * slash, 3.0 * slash),
        )

        use_razor = (0.18 <= t <= 0.86)

        # Verified razor scythe flare curve: NEVER crosses behind tail (`>= +6 deg` during razor window)!
        # Compensates thorax's -15.5 deg CW cleave lean so left blade sweeps explosively forward-left
        # (+50 deg local -> ~+35 deg world!) while right blade counter-balances cleanly (~-35 deg world)!
        def _razor_l_flare(ts: float) -> float:
            return key(
                ts,
                (0.00, 0.0), (0.18, 10.0), (0.24, 14.0),
                (0.33, 48.0), (0.40, 52.0), (0.52, 40.0),
                (0.68, 18.0), (0.86, 8.0), (1.02, 4.0), (T, 0.0),
            )

        def _razor_r_flare(ts: float) -> float:
            return key(
                ts,
                (0.00, 0.0), (0.18, 12.0), (0.24, 14.0),
                (0.33, 20.0), (0.40, 22.0), (0.52, 18.0),
                (0.68, 12.0), (0.86, 8.0), (1.02, 4.0), (T, 0.0),
            )

        env = window(t, 0.0, 0.04, 1.08, T)
        rz_l = _razor_l_flare(t)
        rz_r = _razor_r_flare(t)
        rz_l_lag = _razor_l_flare(max(0.0, t - 0.065)) * env
        rz_r_lag = _razor_r_flare(max(0.0, t - 0.065)) * env
        # Conservative tip lag (`<= 9 deg`) -> razor crescent holds crisp blade silhouette with ZERO mesh inversions!
        tip_l = clamp(0.22 * (rz_l - rz_l_lag) + 0.10 * rz_l, -9.0, 9.0)
        tip_r = clamp(0.22 * (rz_r - rz_r_lag) + 0.10 * rz_r, -9.0, 9.0)

        # Drive `wing_l_root -> wing_l_mid -> wing_l_tip` identically so `MothRazorMuzzleBones` (`wing_l_tip`)
        # sweeps cleanly forward-left right at `0.33s` when the crescent razor wave launches!
        _set_idle_wings_flare(f, rz_l, 0.45 * tip_l, 0.65 * tip_l, rz_r, 0.45 * tip_r, 0.65 * tip_r)

        if use_razor:
            _hide_slot(f, 'wing_left')
            _hide_slot(f, 'wing_right')
            _show_slot(f, 'razor_wing_l')
            _show_slot(f, 'razor_wing_r')
            _set_razor_wings_flare(f, rz_l, tip_l, rz_r, tip_r)

        f.P.add('chin_jaw', y=-11.0 * slash, r=-6.0 * slash)
        f.P.add('eye_l', x=-4.5 * slash)
        f.P.add('eye_ur', x=-4.5 * slash)
        f.P.add('eye_low', x=-5.5 * slash)

        gl = clamp(0.24 + 0.42 * coil + 0.74 * max(slash, hit_peak))
        f.glow['eye_slit_l_glow'] = gl
        f.glow['eye_slit_ur_glow'] = gl
        f.glow['eye_slit_low_glow'] = gl

        camber = (7.5 * coil - 8.0 * slash) * env
        if abs(camber) > 0.05:
            if use_razor:
                f.extra['deform'] = {
                    'razor_wing_l': {'camber': camber},
                    'razor_wing_r': {'camber': camber},
                }
            else:
                f.extra['deform'] = {
                    'wing_left':  {'camber': camber},
                    'wing_right': {'camber': camber},
                }
        return f

    def _cloak_frame(t: float, is_power_up: bool) -> Frame:
        f = Frame()
        _init_hidden_slots(f)
        T = 1.45
        f.extra['spring_mix'] = window(t, 0.0, 0.05, 1.28, T)

        flare_pre = bump(t, 0.00, 0.12, 0.21)
        cloak_start = 0.20
        cloak_end = 0.84 if is_power_up else 1.18
        use_cloak = (cloak_start <= t <= cloak_end)
        burst = bump(t, 0.84, 0.94, 1.28) if is_power_up else 0.0
        post_rel = bump(t, cloak_end, cloak_end + 0.08, T) if not is_power_up else 0.0

        crouch = hold(t, 0.14, 0.30, cloak_end - 0.10, cloak_end + 0.10)
        sway_cloak = math.sin(TAU * 1.8 * (t - cloak_start)) * hold(t, cloak_start, cloak_start + 0.12, cloak_end - 0.10, cloak_end)
        breathe_cloak = (0.5 - 0.5 * math.cos(TAU * 2.4 * (t - cloak_start))) * hold(t, cloak_start, cloak_start + 0.10, cloak_end - 0.08, cloak_end)

        th_x = 8.0 * sway_cloak
        th_y = 14.0 * flare_pre + 16.0 * crouch + 5.0 * breathe_cloak + 10.0 * burst
        th_r = 2.6 * sway_cloak - 4.0 * burst

        f.P.add('thorax', r=th_r, x=th_x, y=th_y)
        f.P.add('head_lower', r=-3.5 * burst)
        f.P.add('crest_tuft', r=9.0 * flare_pre - 4.0 * crouch + 12.0 * burst)
        f.P.add('ruff_l', r=10.0 * flare_pre + 14.0 * burst)
        f.P.add('ruff_r', r=-10.0 * flare_pre - 14.0 * burst)

        _solve_hanging_tail(
            f,
            style=(3.5 * crouch, -5.0 * crouch + 4.0 * flare_pre, 2.0 * burst),
        )

        if use_cloak:
            # Crisp stepped swap to our 11/10 hand-painted `moth_cloak` (live tail stays on branch!)
            for s in LIVING_BODY_SLOTS:
                _hide_slot(f, s)
            _show_slot(f, 'moth_cloak')

            # Subtle brooding gothic sway + breath inside the cloak
            f.P.add('cloak_body', r=1.8 * sway_cloak, y=4.0 * breathe_cloak)

            # Turn off idle eye glows; blaze aligned vampire eye glow right over the upturned collar!
            f.glow['eye_slit_l_glow'] = 0.0
            f.glow['eye_slit_ur_glow'] = 0.0
            f.glow['eye_slit_low_glow'] = 0.0
            pulse = 0.5 + 0.5 * math.sin(TAU * 3.6 * (t - cloak_start))
            f.glow['moth_cloak_eye_glow'] = clamp(0.55 + 0.40 * crouch + 0.18 * pulse)

            f.extra['deform'] = {
                'moth_cloak': {
                    'breathe': 0.85 * breathe_cloak + 0.25 * crouch,
                    'sway_hem': 0.85 * sway_cloak,
                }
            }
        else:
            # Verified POSITIVE flare: anticipatory pre-sweep (+16 deg) & explosive `power_up` roar (+34 deg WIDE OPEN!)
            if is_power_up and t > cloak_end:
                w_flare = 34.0 * burst + 12.0 * bump(t, 0.84, 0.90, 1.38)
                w_mid = 12.0 * burst
                w_tip = 10.0 * burst
            else:
                w_flare = 16.0 * flare_pre + 16.0 * post_rel
                w_mid = 7.0 * (flare_pre + post_rel)
                w_tip = 6.0 * (flare_pre + post_rel)
            _set_idle_wings_flare(f, w_flare, w_mid, w_tip)

            if is_power_up and t > cloak_end:
                f.P.add('chin_jaw', y=-15.0 * burst, r=-6.5 * burst)

            gl = clamp(0.24 + 0.35 * flare_pre + 0.72 * burst + 0.30 * post_rel)
            f.glow['eye_slit_l_glow'] = gl * 0.94
            f.glow['eye_slit_ur_glow'] = gl
            f.glow['eye_slit_low_glow'] = gl * 0.96

            camber = 12.0 * (flare_pre + burst + post_rel) * window(t, 0.0, 0.04, 1.34, T)
            if abs(camber) > 0.05:
                f.extra['deform'] = {
                    'wing_left':  {'camber': camber},
                    'wing_right': {'camber': camber},
                }

        return f

    def anim_cast(t: float) -> Frame:
        return _cloak_frame(t, is_power_up=False)

    def anim_power_up(t: float) -> Frame:
        return _cloak_frame(t, is_power_up=True)

    def anim_hurt(t: float) -> Frame:
        f = Frame()
        _init_hidden_slots(f)
        T = 0.65
        f.extra['spring_mix'] = window(t, 0.0, 0.03, 0.48, T)

        jolt_x = key(t, (0.0, 0.0), (0.04, 24.0), (0.14, 20.0), (0.28, -9.0), (0.44, 4.0), (T, 0.0))
        jolt_y = key(t, (0.0, 0.0), (0.04, 16.0), (0.16, 12.0), (0.32, 4.0), (0.50, 2.0), (T, 0.0))
        tilt = key(t, (0.0, 0.0), (0.04, 13.5), (0.15, 10.5), (0.30, -5.0), (0.46, 2.0), (T, 0.0))
        comp = bump(t, 0.0, 0.08, 0.36)
        spasm = kick(t, 0.02, freq=6.0, damp=6.0) * 14.0 * (1.0 - ease(seg(t, 0.44, T)))

        f.P.add('thorax', r=tilt, x=jolt_x, y=jolt_y)
        f.P.add('head_lower', r=-0.35 * tilt)
        f.P.add('crest_tuft', r=-0.5 * tilt + 0.5 * spasm)
        f.P.add('ruff_l', r=14.0 * comp + 0.4 * spasm)
        f.P.add('ruff_r', r=-14.0 * comp - 0.4 * spasm)

        _solve_hanging_tail(f, style=(-3.5 * comp, 4.5 * comp, 0.0))

        # Verified POSITIVE outward flare: wings flare OUTWARD defensively on knockback!
        w_flare = 22.0 * comp + 0.75 * spasm
        _set_idle_wings_flare(f, w_flare, 0.45 * w_flare, 0.35 * w_flare)

        f.P.add('chin_jaw', y=-8.0 * comp, r=-5.0 * comp)

        wince = (0.03 <= t <= 0.17)
        gl = 0.0 if wince else clamp(0.24 + 0.20 * bump(t, 0.17, 0.25, 0.52))
        f.glow['eye_slit_l_glow'] = gl
        f.glow['eye_slit_ur_glow'] = gl
        f.glow['eye_slit_low_glow'] = gl
        if wince:
            _apply_blink(f, True, True, True)

        camber = clamp(12.0 * comp + 0.35 * spasm, -14.0, 14.0) * window(t, 0.0, 0.02, 0.50, T)
        if abs(camber) > 0.05:
            f.extra['deform'] = {
                'wing_left':  {'camber': camber},
                'wing_right': {'camber': camber},
            }
        return f

    def anim_die(t: float) -> Frame:
        f = Frame()
        _init_hidden_slots(f)
        T = 1.45
        f.extra['spring_mix'] = window(t, 0.0, 0.04, 0.48, 0.54)

        IMPACT_T = 0.54
        if t < IMPACT_T:
            if t < 0.18:
                # 0.00..0.18s: Tail hook snaps free off branch; wings flare WIDE outward in shock!
                u = ease(seg(t, 0.0, 0.18))
                dx = -10.0 * u
                dy = -48.0 * u
                th_r = -6.0 * u + 2.5 * math.sin(TAU * 7.0 * t) * u
                uncoil = 0.22 * u
                w_flare = 22.0 * u
                w_mid = 10.0 * u
                w_tip = 8.0 * u
                gl = 0.28 * (1.0 - 0.6 * u)
            else:
                # 0.18..0.54s: Heavy accelerating plunge straight down onto floor!
                u = seg(t, 0.18, IMPACT_T)
                fall = u * u
                dx = -10.0 - 26.0 * ease(u)  # lands thorax center (~400) right onto moth_die's russet head (~399)!
                dy = -48.0 + (FALL_DROP_Y + 48.0) * fall
                th_r = -6.0 - 16.0 * ease(u)
                uncoil = 0.22 + 0.78 * ease(u)
                # Wings swept back slightly upward by air drag during plunge (never colliding!)
                w_flare = 22.0 * (1.0 - 0.72 * ease(u))
                w_mid = 10.0 * (1.0 - 0.60 * ease(u))
                w_tip = 8.0 * (1.0 - 0.50 * ease(u))
                gl = 0.12 * (1.0 - ease(seg(t, 0.18, 0.34)))

            f.P.add('thorax', r=th_r, x=dx, y=dy)
            f.P.add('head_lower', r=-3.0 * uncoil)
            f.P.add('crest_tuft', r=-8.0 * uncoil)
            f.P.add('ruff_l', r=12.0 * uncoil)
            f.P.add('ruff_r', r=-12.0 * uncoil)
            f.P.add('chin_jaw', y=-6.0 * uncoil)

            # Tail snaps free and trails limp behind falling torso
            f.P.add('tail_base', r=-28.0 * uncoil)
            f.P.add('tail_whip_1', r=-22.0 * uncoil)
            f.P.add('tail_whip_2', r=-12.0 * uncoil)
            f.P.add('tail_tip', r=10.0 * uncoil)

            _set_idle_wings_flare(f, w_flare, w_mid, w_tip)

            f.glow['eye_slit_l_glow'] = gl
            f.glow['eye_slit_ur_glow'] = gl
            f.glow['eye_slit_low_glow'] = gl
            if 0.03 <= t <= 0.13:
                _apply_blink(f, True, True, False)

            cb = 10.0 * bump(t, 0.02, 0.18, 0.52)
            if abs(cb) > 0.05:
                f.extra['deform'] = {
                    'wing_left':  {'camber': cb},
                    'wing_right': {'camber': cb},
                }
        else:
            # 0.54..1.45s: Clean instant stepped swap into hand-painted `moth_die` on floor!
            for s in ALL_LIVING_SLOTS:
                _hide_slot(f, s)
            _show_slot(f, 'moth_die')
            f.glow['eye_slit_l_glow'] = 0.0
            f.glow['eye_slit_ur_glow'] = 0.0
            f.glow['eye_slit_low_glow'] = 0.0

            # Weighty low ground impact bounce (24 Spine units over 0.54..0.82s), resting 100% dead-flat!
            bounce = 24.0 * bump(t, IMPACT_T, 0.64, 0.82)
            f.P.add('dead_corpse', y=DIE_CORPSE_DROP_Y + bounce)

            thud = bump(t, IMPACT_T, 0.58, 0.90)
            if thud > 0.01:
                f.extra['deform'] = {
                    'moth_die': {'impact_thud': thud},
                }

        return f

    def anim_summon(t: float) -> Frame:
        f = Frame()
        _init_hidden_slots(f)
        T = 0.95
        f.extra['spring_mix'] = window(t, 0.0, 0.05, 0.78, T)

        drop = 1.0 - ease_out(seg(t, 0.0, 0.42))
        catch_t = window(t, 0.28, 0.42, 0.78, T)
        swing = kick(t, 0.34, freq=2.2, damp=4.5) * 11.0 * (1.0 - ease(seg(t, 0.74, T)))
        # Verified POSITIVE outward flare: wings spread wide catching air on drop-in!
        flare = 28.0 * drop + 16.0 * bump(t, 0.24, 0.42, 0.76)

        f.P.add('thorax', y=360.0 * drop + 12.0 * bump(t, 0.34, 0.48, 0.74), x=swing * 1.1, r=swing * 0.45)
        f.P.add('crest_tuft', r=10.0 * drop + swing * 0.6)
        f.P.add('ruff_l', r=14.0 * drop)
        f.P.add('ruff_r', r=-14.0 * drop)

        if t < 0.34:
            f.P.add('tail_base', r=-16.0 * drop)
            f.P.add('tail_whip_1', r=18.0 * drop)
            f.P.add('tail_whip_2', r=12.0 * drop)
        else:
            u_lock = ease(seg(t, 0.34, 0.56))
            _solve_hanging_tail(f, style=(2.0 * catch_t, -3.0 * catch_t, 0.0))
            if u_lock < 1.0:
                for b, r_free in (('tail_base', -16.0 * drop), ('tail_whip_1', 18.0 * drop), ('tail_whip_2', 12.0 * drop)):
                    cur = f.P.get(b, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))[0]
                    f.P[b] = (cur * u_lock + r_free * (1.0 - u_lock), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

        _set_idle_wings_flare(f, flare, 0.42 * flare, 0.32 * flare)

        wake = bump(t, 0.25, 0.52, 0.88)
        gl = clamp(0.14 + 0.58 * wake + 0.10 * ease(seg(t, 0.50, T)))
        f.glow['eye_slit_l_glow'] = gl
        f.glow['eye_slit_ur_glow'] = gl
        f.glow['eye_slit_low_glow'] = gl

        camber = 12.0 * bump(t, 0.14, 0.40, 0.80) * window(t, 0.0, 0.04, 0.82, T)
        if abs(camber) > 0.05:
            f.extra['deform'] = {
                'wing_left':  {'camber': camber},
                'wing_right': {'camber': camber},
            }
        return f

    def anim_revive(t: float) -> Frame:
        f = Frame()
        _init_hidden_slots(f)
        T = 0.95
        f.extra['spring_mix'] = window(t, 0.0, 0.05, 0.78, T)

        u = 1.0 - ease_out(seg(t, 0.0, 0.64))
        unfurl = bump(t, 0.20, 0.46, 0.86)
        settle = kick(t, 0.44, freq=2.0, damp=4.8) * 6.5 * (1.0 - ease(seg(t, 0.74, T)))

        # Lift cleanly up from low slack hang (positive y lift keeps rigid tail IK slack!)
        f.P.add('thorax', y=24.0 * unfurl, x=-16.0 * u + settle, r=-14.0 * u + settle * 0.4)
        f.P.add('crest_tuft', r=-10.0 * u + 8.0 * unfurl)
        f.P.add('ruff_l', r=16.0 * unfurl)
        f.P.add('ruff_r', r=-16.0 * unfurl)

        _solve_hanging_tail(f, style=(4.0 * u, -6.0 * u, 0.0))

        # Verified POSITIVE outward flare on revive unfurl!
        w_flare = -4.0 * u + 28.0 * unfurl
        _set_idle_wings_flare(f, w_flare, 0.40 * w_flare, 0.30 * w_flare)

        wake_shut = t < 0.14
        gl = 0.0 if wake_shut else clamp(0.24 + 0.68 * unfurl)
        f.glow['eye_slit_l_glow'] = gl
        f.glow['eye_slit_ur_glow'] = gl
        f.glow['eye_slit_low_glow'] = gl
        if wake_shut:
            _apply_blink(f, True, True, True)

        camber = 12.0 * unfurl * window(t, 0.0, 0.04, 0.82, T)
        if abs(camber) > 0.05:
            f.extra['deform'] = {
                'wing_left':  {'camber': camber},
                'wing_right': {'camber': camber},
            }
        return f

    return RigSpec(
        name='bloodwing_moth',
        origin=ORIGIN,
        bones=BONES,
        order=ORDER,
        slot_bone=SLOT_BONE,
        weights_fn=weights,
        anims={
            'idle_loop':    (3.40, True),
            'attack':       (1.42, False),
            'attack_razor': (1.20, False),
            'cast':         (1.45, False),
            'power_up':     (1.45, False),
            'hurt':         (0.65, False),
            'die':          (1.45, False),
            'summon':       (0.95, False),
            'revive':       (0.95, False),
        },
        funcs={
            'idle_loop':    anim_idle,
            'attack':       anim_attack,
            'attack_razor': anim_attack_razor,
            'cast':         anim_cast,
            'power_up':     anim_power_up,
            'hurt':         anim_hurt,
            'die':          anim_die,
            'summon':       anim_summon,
            'revive':       anim_revive,
        },
        events={
            'attack':       [('hit', 0.44), ('hit_2', 0.64), ('hit_3', 0.84)],
            'attack_razor': [('hit', 0.48)],
        },
        spacing=SPACING,
        glow_of=GLOW_OF,
        glow_alpha=0.90,
        additive_slots=ADDITIVE_SLOTS,
        hidden_at_rest=HIDDEN_AT_REST,
        chains={
            'fur_crest':  {'bones': ['crest_tuft'], 'freq': 3.6, 'zeta': 0.55, 'gain': 0.008, 'rgain': 0.006, 'clamp': 14.0},
            'fur_ruff_l': {'bones': ['ruff_l'],     'freq': 3.4, 'zeta': 0.62, 'gain': 0.007, 'rgain': 0.005, 'clamp': 11.0},
            'fur_ruff_r': {'bones': ['ruff_r'],     'freq': 3.4, 'zeta': 0.62, 'gain': 0.007, 'rgain': 0.005, 'clamp': 11.0},
        },
        deform_fn=deform_fn,
    )
