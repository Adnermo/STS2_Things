"""Fluid kinematics & 12-principle animation primitives for OvergrowthHangingRig (7-DOF + deform + drawOrder)."""
from __future__ import annotations

import math
from functools import lru_cache
from typing import Sequence

TAU = 2.0 * math.pi


def clamp(x: float, a: float = 0.0, b: float = 1.0) -> float:
    return max(a, min(b, x))


def lerp(a: float, b: float, u: float) -> float:
    return a + (b - a) * u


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


def bell(t: float, center: float, half_w: float) -> float:
    return ease(seg(t, center - half_w, center)) * (1.0 - ease(seg(t, center, center + half_w)))


def kick(t: float, t0: float, freq: float = 3.0, damp: float = 4.0) -> float:
    """Damped oscillation spring starting cleanly at t=t0."""
    if t < t0:
        return 0.0
    x = t - t0
    return math.exp(-damp * x) * math.sin(TAU * freq * x)


def shake(t: float, t0: float, amp: float, freq: float = 11.0, decay: float = 6.5, phase: float = 0.0) -> float:
    """Damped spring recoil after an impact at t0 (starts smoothly from zero displacement)."""
    if t < t0:
        return 0.0
    u = t - t0
    return amp * math.exp(-decay * u) * math.sin(TAU * freq * u + phase) * ease(u / 0.022)


def hold(t: float, t0: float, t1: float, t2: float, t3: float) -> float:
    """0 -> 1 over t0..t1, plateau over t1..t2, 1 -> 0 over t2..t3."""
    return ease(seg(t, t0, t1)) * (1.0 - ease(seg(t, t2, t3)))


def window(t: float, a: float, b: float, c: float, d: float) -> float:
    """0 before a, C2-smoothly rises over a..b, holds at 1 over b..c, falls over c..d."""
    return smoother(seg(t, a, b)) * (1.0 - smoother(seg(t, c, d)))


def wave(t: float, period: float, cycles: int = 1, phase: float = 0.0) -> float:
    """Loop-safe periodic wave equal to 0 at t=0."""
    return math.sin(TAU * cycles * t / period + phase) - math.sin(phase)


def wrap_deg(a: float) -> float:
    return (a + 180.0) % 360.0 - 180.0


class Curve:
    """Cubic Hermite spline through ``(time, value[, mode])`` keys.

    Modes:
      - ``auto``: shape-preserving limited Catmull-Rom
      - ``stop``: zero velocity in & out (anticipation holds & pauses)
      - ``hit`` / ``hit3``: explosive 2x / 3x entry speed snapping dead-stop into contact
      - ``go`` / ``go3``: zero entry, explosive 2x / 3x launch out of a hold
      - ``lin``: linear chord velocity
    """

    def __init__(self, keys: Sequence, period: float | None = None):
        rows = sorted(keys, key=lambda k: k[0])
        self.period = period
        if period:
            rows = (
                [(k[0] - period,) + tuple(k[1:]) for k in rows[-2:]]
                + rows
                + [(k[0] + period,) + tuple(k[1:]) for k in rows[:2]]
            )
        self.t = [float(k[0]) for k in rows]
        self.p = [float(k[1]) for k in rows]
        modes = [k[2] if len(k) > 2 else 'auto' for k in rows]
        n = len(rows)
        self.vin, self.vout = [], []
        for i in range(n):
            left = (self.p[i] - self.p[i - 1]) / (self.t[i] - self.t[i - 1]) if i > 0 else None
            right = (self.p[i + 1] - self.p[i]) / (self.t[i + 1] - self.t[i]) if i < n - 1 else None
            mode = modes[i]
            if mode == 'stop' or (mode == 'auto' and (left is None or right is None)):
                vin = vout = 0.0
            elif mode in ('hit', 'hit3'):
                vin = (3.0 if mode == 'hit3' else 2.0) * (left or 0.0)
                vout = 0.0
            elif mode in ('go', 'go3'):
                vin = 0.0
                vout = (3.0 if mode == 'go3' else 2.0) * (right or 0.0)
            elif mode == 'lin':
                lo, hi = max(i - 1, 0), min(i + 1, n - 1)
                vin = vout = (self.p[hi] - self.p[lo]) / max(self.t[hi] - self.t[lo], 1e-9)
            else:
                if left is None or right is None or left * right <= 0.0:
                    vin = vout = 0.0
                else:
                    hl = self.t[i] - self.t[i - 1]
                    hr = self.t[i + 1] - self.t[i]
                    m = (left * hr + right * hl) / (hl + hr)
                    vin = vout = math.copysign(min(abs(m), 3.0 * min(abs(left), abs(right))), m)
            self.vin.append(vin)
            self.vout.append(vout)

    def __call__(self, t: float) -> float:
        if self.period:
            t %= self.period
        ts = self.t
        if t <= ts[0]:
            return self.p[0]
        if t >= ts[-1]:
            return self.p[-1]
        lo, hi = 0, len(ts) - 1
        while hi - lo > 1:
            mid = (lo + hi) // 2
            if ts[mid] <= t:
                lo = mid
            else:
                hi = mid
        h = ts[hi] - ts[lo]
        s = (t - ts[lo]) / h
        s2, s3 = s * s, s * s * s
        return (
            (2.0 * s3 - 3.0 * s2 + 1.0) * self.p[lo]
            + (s3 - 2.0 * s2 + s) * h * self.vout[lo]
            + (-2.0 * s3 + 3.0 * s2) * self.p[hi]
            + (s3 - s2) * h * self.vin[hi]
        )


def C(*keys, period: float | None = None) -> Curve:
    return Curve(keys, period=period)


@lru_cache(maxsize=None)
def _curve(points):
    slopes = [0.0] * len(points)
    for i in range(1, len(points) - 1):
        h0 = points[i][0] - points[i - 1][0]
        h1 = points[i + 1][0] - points[i][0]
        if h0 <= 0.0 or h1 <= 0.0:
            continue
        a = (points[i][1] - points[i - 1][1]) / h0
        b = (points[i + 1][1] - points[i][1]) / h1
        if a * b > 0.0:
            w0 = 2.0 * h1 + h0
            w1 = h1 + 2.0 * h0
            slopes[i] = (w0 + w1) / (w0 / a + w1 / b)
    return slopes


def key(t: float, *points) -> float:
    """Shape-preserving cubic Hermite spline with continuous passing-pose velocity."""
    if t <= points[0][0]:
        return points[0][1]
    slopes = _curve(points)
    for i in range(len(points) - 1):
        if t <= points[i + 1][0]:
            h = points[i + 1][0] - points[i][0]
            if h <= 1e-12:
                return points[i + 1][1]
            u = (t - points[i][0]) / h
            return (
                (2.0 * u ** 3 - 3.0 * u * u + 1.0) * points[i][1]
                + (u ** 3 - 2.0 * u * u + u) * h * slopes[i]
                + (-2.0 * u ** 3 + 3.0 * u * u) * points[i + 1][1]
                + (u ** 3 - u * u) * h * slopes[i + 1]
            )
    return points[-1][1]


def pkey(u: float, *points) -> float:
    """C1-smooth periodic shape-preserving cubic Hermite spline on phase u in [0, 1)."""
    u = u % 1.0
    ext = (
        tuple((p[0] - 1.0, p[1]) for p in points)
        + tuple(points)
        + tuple((p[0] + 1.0, p[1]) for p in points)
    )
    return key(u, *ext)


def linramp(a: float, b: float, x: float) -> float:
    return max(0.0, min(1.0, (x - a) / max(b - a, 1e-6)))


def blend_pair(b0: str, b1: str, w1: float) -> list[tuple[str, float]]:
    if w1 <= 1e-4:
        return [(b0, 1.0)]
    if w1 >= 1.0 - 1e-4:
        return [(b1, 1.0)]
    return [(b0, 1.0 - w1), (b1, w1)]


def set_slot_rgba(f: 'Frame', slot: str, r: float = 1.0, g: float = 1.0, b: float = 1.0, a: float = 1.0) -> None:
    f.extra.setdefault('slot_rgba', {})[slot] = (r, g, b, clamp(a))


def set_slot_att(f: 'Frame', slot: str, att_name: str | None) -> None:
    f.extra.setdefault('slot_att', {})[slot] = att_name


class Pose(dict):
    def add(
        self,
        b: str,
        r: float = 0.0,
        x: float = 0.0,
        y: float = 0.0,
        sx: float = 0.0,
        sy: float = 0.0,
        s: float = 0.0,
        shx: float = 0.0,
        shy: float = 0.0,
    ) -> None:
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
