"""Kinematics & interpolation helpers for corsair_zipline Spine 4.2 rig."""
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


def ballistic_bounce(
    t: float,
    x0: float,
    y0: float,
    vx: float,
    vy: float,
    g: float,
    floor_y: float,
    rest: float = 0.50,
    drag_x: float = 0.74,
    spin0: float = 0.0,
    spin_damp: float = 0.62,
    max_bounces: int = 3,
) -> tuple[float, float, float, int]:
    """Exact piecewise gravity-arc trajectory with true floor bounces at y == floor_y.

    Returns (x, y, rot_deg, bounce_count) for elapsed time t >= 0.
    """
    if t <= 0.0:
        return x0, y0, 0.0, 0
    x, y = float(x0), float(y0)
    cvx, cvy = float(vx), float(vy)
    rot = 0.0
    spin = float(spin0)
    rem = float(t)
    bounces = 0
    for _ in range(max_bounces + 1):
        # Solve y + cvy*dt - 0.5*g*dt^2 = floor_y
        dy0 = max(0.0, y - floor_y)
        disc = cvy * cvy + 2.0 * g * dy0
        dt_hit = (cvy + math.sqrt(max(0.0, disc))) / g if g > 1e-6 else 1e9
        if rem <= dt_hit or bounces >= max_bounces:
            if bounces >= max_bounces and rem > dt_hit:
                # Settle smoothly rolling along floor_y with friction deceleration
                x += cvx * dt_hit
                rot += spin * dt_hit
                t_roll = rem - dt_hit
                roll_k = 4.5
                dist_f = (1.0 - math.exp(-roll_k * t_roll)) / roll_k
                x += cvx * drag_x * dist_f
                rot += spin * spin_damp * dist_f
                return x, floor_y, rot, bounces + 1
            x += cvx * rem
            y = max(floor_y, y + cvy * rem - 0.5 * g * rem * rem)
            rot += spin * rem
            return x, y, rot, bounces
        # Advance to exact floor impact
        x += cvx * dt_hit
        rot += spin * dt_hit
        v_imp = abs(cvy - g * dt_hit)
        y = floor_y
        rem -= dt_hit
        bounces += 1
        cvy = v_imp * rest
        cvx *= drag_x
        spin *= spin_damp
    return x, floor_y, rot, bounces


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
