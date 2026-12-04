"""7-Channel Spine 4.2 Solid Monolith Kinematics & Continuous 3D Polyhedral Extrusion Toolkit (V3).

Provides:
  - 7-tuple Pose (r, x, y, sx, sy, shx, shy) with full Spine 4.2 shear support
  - Heavy monolithic stone curves (slam / hit4 / drag / hit / go / shock / shake)
  - True 3D projection for SOLID 4-faced Tetra & SOLID 6-faced Hexa (zero hollow shell flapping!)
  - Continuous Solid Topological Morph (`hexa_solid_morph_deltas`): smoothly extrudes a solid
    pinched-apex pyramid-frustum out into a crisp 90-degree solid 6-faced stone cube!
  - Ballistic multi-bounce gravity drops & tumbling solid boulder/chip parabolas
"""
from __future__ import annotations

import math
from typing import Sequence
import numpy as np

TAU = 2.0 * math.pi


def clamp(x: float, a: float = 0.0, b: float = 1.0) -> float:
    return a if x < a else b if x > b else x


def ease(x: float) -> float:
    x = clamp(x)
    return x * x * (3.0 - 2.0 * x)


def smoother(x: float) -> float:
    x = clamp(x)
    return x * x * x * (x * (6.0 * x - 15.0) + 10.0)


def ease_out(x: float) -> float:
    x = clamp(x)
    return 1.0 - (1.0 - x) ** 3


def ease_in(x: float) -> float:
    x = clamp(x)
    return x ** 3


def seg(t: float, t0: float, t1: float) -> float:
    return clamp((t - t0) / (t1 - t0)) if t1 > t0 else float(t >= t0)


def bump(t: float, t0: float, t1: float, t2: float) -> float:
    return ease(seg(t, t0, t1)) * (1.0 - ease(seg(t, t1, t2)))


def hold(t: float, t0: float, t1: float, t2: float, t3: float) -> float:
    return ease(seg(t, t0, t1)) * (1.0 - ease(seg(t, t2, t3)))


def shock(t: float, t0: float, amp: float, rise: float = 0.024, decay: float = 7.5) -> float:
    """Unidirectional heavy stone compression pulse peaking 1-2 frames after impact."""
    if t < t0:
        return 0.0
    u = t - t0
    return amp * ease(u / rise) * math.exp(-decay * max(0.0, u - 0.6 * rise))


def shake(t: float, t0: float, amp: float, freq: float = 11.5, decay: float = 7.5, phase: float = 0.0) -> float:
    """High-mass damped stone shockwave resonance (crisp rock shudder, zero rubber bounce)."""
    if t < t0:
        return 0.0
    u = t - t0
    return amp * math.exp(-decay * u) * math.sin(TAU * freq * u + phase) * ease(u / 0.014)


def ballistic_drop(t: float, t_start: float, t_hit: float, h0: float,
                   bounces: Sequence[tuple[float, float]] = ((0.14, 0.14), (0.08, 0.03))) -> float:
    """Real gravity fall from height h0 -> 0 at t_hit, followed by sharp-cusp heavy stone bounces."""
    if t <= t_start:
        return h0
    if t < t_hit:
        u = (t - t_start) / max(t_hit - t_start, 1e-6)
        return h0 * (1.0 - u * u)
    cur = t_hit
    for dur, ratio in bounces:
        if t < cur + dur:
            u = (t - cur) / max(dur, 1e-6)
            return h0 * ratio * 4.0 * u * (1.0 - u)
        cur += dur
    return 0.0


def ballistic_crumb(t: float, t0: float, x0: float, y0: float, vx: float, vy: float,
                    g: float = 1850.0, e: float = 0.34, floor_y: float = 8.0,
                    life: float = 0.88, stay: bool = False) -> tuple[float, float, float, float]:
    """Simulate a solid stone chip or boulder bursting from (x0, y0) with velocity (vx, vy), bouncing on floor_y.
    If stay=True (for die rubble), remains resting solidly on the corridor stone without vanishing!
    """
    if t < t0:
        return x0, y0, 0.0, 0.0
    dt_tot = t - t0
    if not stay and dt_tot > life:
        return x0, floor_y, 0.0, 0.0
    x, y = x0, y0
    cvx, cvy = vx, vy
    rot = 0.0
    ang_v = math.copysign(420.0 + abs(vx) * 0.8, vx if abs(vx) > 1.0 else 1.0)
    step = 1.0 / 120.0
    rem = min(dt_tot, 1.35)
    while rem > 1e-6:
        h = min(step, rem)
        cvy -= g * h
        x += cvx * h
        y += cvy * h
        rot += ang_v * h
        if y < floor_y:
            y = floor_y
            if abs(cvy) > 48.0:
                cvy = -cvy * e
                cvx *= 0.58
                ang_v *= 0.50
            else:
                cvy = 0.0
                cvx *= 0.72
                ang_v *= 0.35
        rem -= h
    if stay:
        fade = ease(seg(dt_tot, 0.0, 0.03))
    else:
        fade = ease(seg(dt_tot, 0.0, 0.03)) * (1.0 - ease(seg(dt_tot, life * 0.60, life)))
    return x, y, rot, fade


def _vec(value) -> tuple[float, ...]:
    return tuple(float(v) for v in value) if isinstance(value, (tuple, list)) else (float(value),)


class Curve:
    """Monolithic stone spline supporting auto, stop, hit, hit3, slam, hit4, drag, go, lin modes."""

    def __init__(self, keys: Sequence):
        rows = sorted(keys, key=lambda k: k[0])
        self.t = [float(k[0]) for k in rows]
        self.p = [_vec(k[1]) for k in rows]
        self.scalar = not isinstance(rows[0][1], (tuple, list))
        n, dim = len(rows), len(self.p[0])
        self.modes = [k[2] if len(k) > 2 else 'auto' for k in rows]
        self.vin: list[tuple[float, ...]] = []
        self.vout: list[tuple[float, ...]] = []
        zero = (0.0,) * dim
        for i in range(n):
            left = [(self.p[i][d] - self.p[i - 1][d]) / (self.t[i] - self.t[i - 1]) for d in range(dim)] if i > 0 else None
            right = [(self.p[i + 1][d] - self.p[i][d]) / (self.t[i + 1] - self.t[i]) for d in range(dim)] if i < n - 1 else None
            mode = self.modes[i]
            if isinstance(mode, tuple):
                vin = _vec(mode[0]) if mode[0] is not None else zero
                vout = _vec(mode[1]) if mode[1] is not None else zero
            elif mode == 'stop' or (mode == 'auto' and (left is None or right is None)):
                vin = vout = zero
            elif mode in ('hit', 'hit3'):
                k = 3.0 if mode == 'hit3' else 2.0
                vin = tuple(k * v for v in left) if left else zero
                vout = zero
            elif mode in ('slam', 'hit4'):
                k = 3.8 if mode == 'hit4' else 3.7
                vin = tuple(k * v for v in left) if left else zero
                vout = zero
            elif mode == 'drag':
                vin = zero
                vout = tuple(0.45 * v for v in right) if right else zero
            elif mode in ('go', 'go3'):
                k = 3.0 if mode == 'go3' else 2.0
                vin = zero
                vout = tuple(k * v for v in right) if right else zero
            elif mode == 'lin':
                span = self.t[min(i + 1, n - 1)] - self.t[max(i - 1, 0)]
                v = tuple((self.p[min(i + 1, n - 1)][d] - self.p[max(i - 1, 0)][d]) / span for d in range(dim))
                vin = vout = v
            else:
                hl, hr = self.t[i] - self.t[i - 1], self.t[i + 1] - self.t[i]
                v = []
                for d in range(dim):
                    a, b = left[d], right[d]
                    if a * b <= 0.0:
                        v.append(0.0)
                        continue
                    m = (a * hr + b * hl) / (hl + hr)
                    limit = 3.0 * min(abs(a), abs(b))
                    v.append(math.copysign(min(abs(m), limit), m))
                vin = vout = tuple(v)
            self.vin.append(vin)
            self.vout.append(vout)

    def __call__(self, t: float):
        ts = self.t
        if t <= ts[0]:
            out = self.p[0]
        elif t >= ts[-1]:
            out = self.p[-1]
        else:
            lo, hi = 0, len(ts) - 1
            while hi - lo > 1:
                mid = (lo + hi) // 2
                if ts[mid] <= t:
                    lo = mid
                else:
                    hi = mid
            h = ts[hi] - ts[lo]
            s = (t - ts[lo]) / h
            p0, p1, m0, m1 = self.p[lo], self.p[hi], self.vout[lo], self.vin[hi]
            target_mode = self.modes[hi]
            if target_mode in ('slam', 'hit4'):
                s2 = s * s
                s4 = s2 * s2
                q = (0.10 * s2 + 0.90 * s4) if target_mode == 'hit4' else (0.15 * s2 + 0.85 * s4)
                carry = s * ((1.0 - s) ** 3) * h
                out = tuple(p0[d] + (p1[d] - p0[d]) * q + m0[d] * carry for d in range(len(p0)))
            else:
                s2, s3 = s * s, s * s * s
                h00 = 2 * s3 - 3 * s2 + 1
                h10 = s3 - 2 * s2 + s
                h01 = -2 * s3 + 3 * s2
                h11 = s3 - s2
                out = tuple(h00 * p0[d] + h10 * h * m0[d] + h01 * p1[d] + h11 * h * m1[d] for d in range(len(p0)))
        return out[0] if self.scalar else out


class Pose(dict):
    """7-channel Spine 4.2 bone pose: (rotate, tx, ty, sx, sy, shearX, shearY)."""

    def add(self, b: str, r: float = 0.0, x: float = 0.0, y: float = 0.0,
            sx: float = 0.0, sy: float = 0.0, s: float = 0.0,
            shx: float = 0.0, shy: float = 0.0) -> None:
        rr, xx, yy, scx, scy, sh_x, sh_y = self.get(b, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
        self[b] = (
            rr + r,
            xx + x,
            yy + y,
            scx * (1.0 + sx + s),
            scy * (1.0 + sy + s),
            sh_x + shx,
            sh_y + shy,
        )


class Frame:
    def __init__(self) -> None:
        self.P = Pose()
        self.glow: dict[str, float] = {}
        self.tint = (1.0, 1.0, 1.0, 1.0)
        self.bias: dict[str, float] = {}
        self.extra: dict = {}


# =====================================================================
# TRUE 3D SOLID POLYHEDRON PROJECTION & CONTINUOUS EXTRUSION MORPH
# =====================================================================
def _rot3(yaw_deg: float, pitch_deg: float, roll_deg: float) -> np.ndarray:
    """3D rotation matrix in Spine camera space:
      +x = right, +y = up, +z = toward viewer (out of screen).
      yaw_deg > 0   : turns front ridge LEFT (toward player).
      pitch_deg > 0 : pitches top BACK (nose up); pitch_deg < 0 : pitches top FORWARD/DOWN (nose slam).
      roll_deg > 0  : tilts CCW (top leans LEFT toward player).
    """
    ay = math.radians(-yaw_deg)
    ap = math.radians(-pitch_deg)
    ar = math.radians(roll_deg)

    cy, sy = math.cos(ay), math.sin(ay)
    cp, sp = math.cos(ap), math.sin(ap)
    cr, sr = math.cos(ar), math.sin(ar)

    Ry = np.array([[cy, 0.0, sy], [0.0, 1.0, 0.0], [-sy, 0.0, cy]])
    Rx = np.array([[1.0, 0.0, 0.0], [0.0, cp, -sp], [0.0, sp, cp]])
    Rz = np.array([[cr, -sr, 0.0], [sr, cr, 0.0], [0.0, 0.0, 1.0]])
    return Rz @ Rx @ Ry


# Calibrated 3D rest coordinates relative to body center (512, 560) -> Spine Y-up
_TETRA_3D = {
    'A':  np.array([-18.0,  490.0,    0.0]),
    'L':  np.array([-410.0, -122.0,  -40.0]),
    'F':  np.array([-146.0, -224.0,  310.0]),
    'R':  np.array([ 420.0, -130.0,  -20.0]),
}


def tetra_3d_deltas(yaw: float = 0.0, pitch: float = 0.0, roll: float = 0.0,
                    sx: float = 1.0, sy: float = 1.0, sz: float = 1.0,
                    apex_drop: float = 0.0,
                    persp: float = 0.00032) -> dict[str, tuple[float, float]]:
    """Compute exact 2D Spine (dx, dy) displacements of SOLID Tetra's 3D vertices from rest."""
    R = _rot3(yaw, pitch, roll)
    S = np.array([sx, sy, sz])
    out = {}
    for k, p0 in _TETRA_3D.items():
        pm = p0.copy()
        if k == 'A' and abs(apex_drop) > 1e-5:
            pm[1] -= apex_drop
        p = R @ (pm * S)
        f0 = 1.0 / (1.0 - persp * p0[2])
        f1 = 1.0 / (1.0 - persp * p[2])
        out[k] = (float(p[0] * f1 - p0[0] * f0), float(p[1] * f1 - p0[1] * f0))
    return out


# Hexa 7 visible corners in Spine Y-up relative to cube center (500, 480)
_HEXA_3D = {
    'TL': np.array([-378.0,  314.0,  -45.0]),
    'TB': np.array([  62.0,  385.0, -345.0]),
    'TR': np.array([ 382.0,  282.0,  -55.0]),
    'TF': np.array([-100.0,  190.0,  295.0]),
    'BL': np.array([-378.0, -244.0,  -45.0]),
    'BF': np.array([-100.0, -350.0,  295.0]),
    'BR': np.array([ 384.0, -268.0,  -55.0]),
}

_HEXA_TOP_CENTER = (_HEXA_3D['TL'] + _HEXA_3D['TB'] + _HEXA_3D['TR'] + _HEXA_3D['TF']) * 0.25
# Exact Tetra apex & base footprint in Hexa's local 3D frame (pixel-matched to Tetra @ pre_drop=24!)
_HEXA_APEX_TGT = np.array([-8.0, 386.0, 0.0])
_HEXA_BASE_TETRA_TGT = {
    'BL': np.array([-398.0, -202.0,  -40.0]),
    'BF': np.array([-134.0, -304.0,  310.0]),
    'BR': np.array([ 432.0, -210.0,  -20.0]),
}


def hexa_solid_morph_deltas(pinch: float = 0.0,
                            yaw: float = 0.0, pitch: float = 0.0, roll: float = 0.0,
                            sx: float = 1.0, sy: float = 1.0, sz: float = 1.0,
                            persp: float = 0.00028) -> dict[str, tuple[float, float]]:
    """Compute exact 2D Spine (dx, dy) displacements of SOLID Hexa's 7 corners with continuous 3D morph!

    - pinch == 0.0: 100% exact rest solid 6-faced cube.
    - pinch == 1.0: All 4 upper cube corners contract cleanly into a sharp, non-degenerate solid
                    pyramid frustum tip (`18%` plateau centered dead-on Tetra's apex) while the
                    3 bottom corners match Tetra's exact base footprint!
    - pinch < 0.0 (e.g. -0.04): tiny solid snap-overshoot flare right on 1.12s cube lock!
    ALL 3 visible faces ALWAYS share IDENTICAL corner coordinates -> 100% airtight SOLID masonry!
    """
    R = _rot3(yaw, pitch, roll)
    S = np.array([sx, sy, sz])
    out = {}
    for k, p0 in _HEXA_3D.items():
        if abs(pinch) > 1e-5:
            if k in ('TL', 'TB', 'TR', 'TF'):
                p_pinched = _HEXA_APEX_TGT + 0.18 * (p0 - _HEXA_TOP_CENTER)
                pm = p0 + (p_pinched - p0) * pinch
            else:
                pm = p0 + (_HEXA_BASE_TETRA_TGT[k] - p0) * max(0.0, pinch)
        else:
            pm = p0
        p = R @ (pm * S)
        f0 = 1.0 / (1.0 - persp * p0[2])
        f1 = 1.0 / (1.0 - persp * p[2])
        out[k] = (float(p[0] * f1 - p0[0] * f0), float(p[1] * f1 - p0[1] * f0))
    return out
