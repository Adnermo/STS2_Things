"""V5 7-DOF Biomechanical Animation Helpers for VakuuRemnantRig (standalone, zero external rig deps)."""
from __future__ import annotations

import math
from functools import lru_cache

TAU = 2.0 * math.pi


def clamp(x: float, a: float = 0.0, b: float = 1.0) -> float:
    return max(a, min(b, x))


def lerp(a: float, b: float, u: float) -> float:
    return a + (b - a) * u


def ease(x: float) -> float:
    x = clamp(x)
    return x * x * (3.0 - 2.0 * x)


def smootherstep(x: float) -> float:
    x = clamp(x)
    return x * x * x * (x * (x * 6.0 - 15.0) + 10.0)


def ease_out(x: float) -> float:
    x = clamp(x)
    return 1.0 - (1.0 - x) ** 3


def ease_in(x: float) -> float:
    x = clamp(x)
    return x ** 3


def ease_out_back(x: float, c1: float = 1.35) -> float:
    x = clamp(x)
    c3 = c1 + 1.0
    return 1.0 + c3 * ((x - 1.0) ** 3) + c1 * ((x - 1.0) ** 2)


def seg(t: float, t0: float, t1: float) -> float:
    return clamp((t - t0) / (t1 - t0)) if t1 > t0 else float(t >= t0)


def bump(t: float, t0: float, t1: float, t2: float) -> float:
    return ease(seg(t, t0, t1)) * (1.0 - ease(seg(t, t1, t2)))


def hold(t: float, t0: float, t1: float, t2: float, t3: float) -> float:
    return ease(seg(t, t0, t1)) * (1.0 - ease(seg(t, t2, t3)))


def kick(t: float, t0: float, freq: float = 3.0, damp: float = 5.0) -> float:
    if t < t0:
        return 0.0
    x = t - t0
    return math.exp(-damp * x) * math.sin(TAU * freq * x)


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


class Pose(dict):
    """7-DOF Spine 4.2 bone delta accumulator: (r, dx, dy, sx, sy, shx, shy)."""
    def add(self, b: str, r: float = 0.0, x: float = 0.0, y: float = 0.0,
            sx: float = 0.0, sy: float = 0.0, s: float = 0.0,
            shx: float = 0.0, shy: float = 0.0) -> None:
        v = self.get(b, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
        if len(v) == 5:
            rr, xx, yy, scx, scy = v
            sh_x = sh_y = 0.0
        else:
            rr, xx, yy, scx, scy, sh_x, sh_y = v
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
        self.extra: dict = {}
