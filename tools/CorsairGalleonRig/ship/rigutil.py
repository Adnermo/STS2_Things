"""Kinematics & interpolation helpers for corsair_galleon (铁帆海盗船) Spine 4.2 rig."""
from __future__ import annotations

import math
from functools import lru_cache

TAU = 2.0 * math.pi


def clamp(x: float, a: float = 0.0, b: float = 1.0) -> float:
    return max(a, min(b, x))


def lerp(a: float, b: float, t: float) -> float:
    return a + (b - a) * t


def ease(x: float) -> float:
    x = clamp(x)
    return x * x * (3.0 - 2.0 * x)


def ease_smoother(x: float) -> float:
    x = clamp(x)
    return x * x * x * (x * (x * 6.0 - 15.0) + 10.0)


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
    """0 -> 1 over t0..t1, plateau over t1..t2, 1 -> 0 over t2..t3."""
    return ease(seg(t, t0, t1)) * (1.0 - ease(seg(t, t2, t3)))


def kick(t: float, t0: float, freq: float = 4.0, damp: float = 6.5) -> float:
    """Damped oscillation spring starting cleanly at t=t0."""
    if t < t0:
        return 0.0
    x = t - t0
    return math.exp(-damp * x) * math.sin(TAU * freq * x)


def kick_win(t: float, t0: float, t1: float, freq: float = 5.0, damp: float = 6.0) -> float:
    """Damped oscillation guaranteed to fade smoothly to exact 0.0 at t=t1."""
    if t <= t0 or t >= t1:
        return 0.0
    fade = 1.0 - ease(seg(t, lerp(t0, t1, 0.68), t1))
    x = t - t0
    return math.exp(-damp * x) * math.sin(TAU * freq * x) * fade


def pulse_sharp(t: float, t0: float, t_peak: float, t_end: float) -> float:
    """Fast punch-in (ease_out) to 1.0 at t_peak, smooth decay (1 - ease) to 0.0 at t_end."""
    if t <= t0 or t >= t_end:
        return 0.0
    if t <= t_peak:
        return ease_out(seg(t, t0, t_peak))
    return (1.0 - ease(seg(t, t_peak, t_end)))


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


def blend_poses(pa: Pose, pb: Pose, w: float) -> Pose:
    """Smooth component-wise linear blend between two Pose dicts."""
    out = Pose()
    keys = set(pa.keys()) | set(pb.keys())
    ident = (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    for b in keys:
        va = pa.get(b, ident)
        vb = pb.get(b, ident)
        out[b] = tuple(lerp(va[i], vb[i], w) for i in range(7))
    return out


class Frame:
    def __init__(self) -> None:
        self.P = Pose()
        self.tint = (1.0, 1.0, 1.0, 1.0)
        self.slot_rgba: dict[str, tuple[float, float, float, float]] = {}

    def rgba(self, slot: str, r: float, g: float, b: float, a: float) -> None:
        self.slot_rgba[slot] = (clamp(r), clamp(g), clamp(b), clamp(a))

    def alpha(self, slot: str, a: float) -> None:
        cur = self.slot_rgba.get(slot, (1.0, 1.0, 1.0, 1.0))
        self.slot_rgba[slot] = (cur[0], cur[1], cur[2], clamp(a))


def blend_frames(fa: Frame, fb: Frame, w: float, hidden_slots: set[str]) -> Frame:
    """Smoothly blend bone poses, tint, and slot RGBA between two Frames."""
    out = Frame()
    out.P = blend_poses(fa.P, fb.P, w)
    out.tint = tuple(lerp(fa.tint[i], fb.tint[i], w) for i in range(4))
    all_s = set(fa.slot_rgba.keys()) | set(fb.slot_rgba.keys())
    for s in all_s:
        da = 0.0 if s in hidden_slots else 1.0
        ca = fa.slot_rgba.get(s, (1.0, 1.0, 1.0, da))
        cb = fb.slot_rgba.get(s, (1.0, 1.0, 1.0, da))
        out.slot_rgba[s] = tuple(lerp(ca[i], cb[i], w) for i in range(4))
    return out
