"""Kinematics, easing, spline & 2-bone analytic IK helpers for Corsair Galleon Spine 4.2 rigs."""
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
    fade = 1.0 - ease(seg(t, lerp(t0, t1, 0.70), t1))
    x = t - t0
    return math.exp(-damp * x) * math.sin(TAU * freq * x) * fade


def wrap_deg(a: float) -> float:
    """Wrap angle in degrees to (-180, 180]."""
    return (a + 180.0) % 360.0 - 180.0


def solve_2bone_ik_delta(
    hip_w: tuple[float, float],
    target_w: tuple[float, float],
    rest_v1: tuple[float, float],
    rest_v2: tuple[float, float],
    parent_rot_deg: float,
    bend_sign: float,
) -> tuple[float, float]:
    """Exact analytic 2-bone IK returning local rotation deltas (dr_thigh, dr_shin) in degrees.

    All vectors are in Spine Y-up world coordinates (uniform scale assumed on chain parent).
    `rest_v1` = knee_setup - hip_setup, `rest_v2` = ankle_setup - knee_setup.
    `bend_sign` = +1 if cross(rest_v1, rest_v2) > 0 else -1 (preserves natural knee direction!).
    """
    L1 = math.hypot(rest_v1[0], rest_v1[1])
    L2 = math.hypot(rest_v2[0], rest_v2[1])
    a1_rest = math.atan2(rest_v1[1], rest_v1[0])
    a2_rest = math.atan2(rest_v2[1], rest_v2[0])

    dx = target_w[0] - hip_w[0]
    dy = target_w[1] - hip_w[1]
    d = math.hypot(dx, dy)
    d_min = abs(L1 - L2) + 1e-4
    d_max = L1 + L2 - 1e-4
    d_c = clamp(d, d_min, d_max)

    base_ang = math.atan2(dy, dx)
    cos_alpha = clamp((L1 * L1 + d_c * d_c - L2 * L2) / (2.0 * L1 * d_c), -1.0, 1.0)
    alpha = math.acos(cos_alpha)
    # bend_sign == +1 => knee turns right (v2 turns CCW from v1), so v1 angle = base - alpha
    theta1_w = base_ang - bend_sign * alpha

    kx = hip_w[0] + L1 * math.cos(theta1_w)
    ky = hip_w[1] + L1 * math.sin(theta1_w)
    theta2_w = math.atan2(target_w[1] - ky, target_w[0] - kx)

    # World rotation delta needed on bone1 and bone2 from rest orientation
    wrot1_deg = math.degrees(theta1_w - a1_rest)
    wrot2_deg = math.degrees(theta2_w - a2_rest)

    dr1 = wrap_deg(wrot1_deg - parent_rot_deg)
    dr2 = wrap_deg(wrot2_deg - (parent_rot_deg + dr1))
    return dr1, dr2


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

    def set_rot(self, b: str, r: float) -> None:
        _, xx, yy, scx, scy, sh_x, sh_y = self.get(b, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
        self[b] = (r, xx, yy, scx, scy, sh_x, sh_y)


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
        self.glow: dict[str, float] = {}
        self.tint = (1.0, 1.0, 1.0, 1.0)
        self.extra: dict = {}
