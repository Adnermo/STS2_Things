"""Standalone 7-DOF Spine 4.2 animation utility library for ThingsGreedyTome V2.

Supports full 7-DOF bone transforms:
  (rotation, translate_x, translate_y, scale_x, scale_y, shear_x, shear_y)
plus spring/impulse envelopes, smooth easing, and exact periodic loop helpers.
"""
from __future__ import annotations

import math

TAU = 2.0 * math.pi


def clamp(v: float, lo: float = 0.0, hi: float = 1.0) -> float:
    return lo if v < lo else (hi if v > hi else v)


def lerp(a: float, b: float, u: float) -> float:
    return a + (b - a) * u


def seg(t: float, a: float, b: float) -> float:
    return clamp((t - a) / max(b - a, 1e-9))


def ease(u: float) -> float:
    u = clamp(u)
    return u * u * (3.0 - 2.0 * u)


def smootherstep(u: float) -> float:
    u = clamp(u)
    return u * u * u * (u * (u * 6.0 - 15.0) + 10.0)


def ease_out(u: float) -> float:
    u = clamp(u)
    return 1.0 - (1.0 - u) * (1.0 - u)


def ease_out_cubic(u: float) -> float:
    u = clamp(u)
    inv = 1.0 - u
    return 1.0 - inv * inv * inv


def ease_in(u: float) -> float:
    u = clamp(u)
    return u * u


def ease_in_cubic(u: float) -> float:
    u = clamp(u)
    return u * u * u


def ease_out_back(u: float, overshoot: float = 1.70158) -> float:
    u = clamp(u)
    t = u - 1.0
    return 1.0 + (overshoot + 1.0) * t * t * t + overshoot * t * t


def bump(t: float, a: float, peak: float, b: float) -> float:
    if t <= a or t >= b:
        return 0.0
    return ease((t - a) / max(peak - a, 1e-9)) if t < peak else ease((b - t) / max(b - peak, 1e-9))


def hold(t: float, a: float, b: float, c: float, d: float) -> float:
    if t <= a or t >= d:
        return 0.0
    if t < b:
        return ease((t - a) / max(b - a, 1e-9))
    if t <= c:
        return 1.0
    return ease((d - t) / max(d - c, 1e-9))


def kick(t: float, t0: float, freq: float = 4.0, damp: float = 7.0) -> float:
    dt = t - t0
    if dt <= 0.0:
        return 0.0
    return math.exp(-damp * dt) * math.sin(TAU * freq * dt)


def key(t: float, *pts: tuple[float, float]) -> float:
    if t <= pts[0][0]:
        return pts[0][1]
    if t >= pts[-1][0]:
        return pts[-1][1]
    for i in range(len(pts) - 1):
        t0, v0 = pts[i]
        t1, v1 = pts[i + 1]
        if t0 <= t <= t1:
            return v0 + (v1 - v0) * ease((t - t0) / max(t1 - t0, 1e-9))
    return pts[-1][1]


def key_linear(t: float, *pts: tuple[float, float]) -> float:
    if t <= pts[0][0]:
        return pts[0][1]
    if t >= pts[-1][0]:
        return pts[-1][1]
    for i in range(len(pts) - 1):
        t0, v0 = pts[i]
        t1, v1 = pts[i + 1]
        if t0 <= t <= t1:
            return v0 + (v1 - v0) * clamp((t - t0) / max(t1 - t0, 1e-9))
    return pts[-1][1]


class Pose(dict):
    """7-DOF bone pose accumulator: (r, x, y, sx, sy, shx, shy)."""
    ZERO = (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    def add(
        self,
        bone: str,
        r: float = 0.0,
        x: float = 0.0,
        y: float = 0.0,
        sx: float = 0.0,
        sy: float = 0.0,
        s: float = 0.0,
        shx: float = 0.0,
        shy: float = 0.0,
    ) -> None:
        pr, px, py, psx, psy, pshx, pshy = self.get(bone, Pose.ZERO)
        self[bone] = (
            pr + r,
            px + x,
            py + y,
            psx + sx + s,
            psy + sy + s,
            pshx + shx,
            pshy + shy,
        )

    def set(
        self,
        bone: str,
        r: float = 0.0,
        x: float = 0.0,
        y: float = 0.0,
        sx: float = 1.0,
        sy: float = 1.0,
        shx: float = 0.0,
        shy: float = 0.0,
    ) -> None:
        self[bone] = (r, x, y, sx, sy, shx, shy)


class Frame:
    def __init__(self) -> None:
        self.P = Pose()
        self.glow: dict[str, float] = {}
        self.tint: tuple[float, ...] = (1.0, 1.0, 1.0, 1.0)
        self.extra: dict = {}
