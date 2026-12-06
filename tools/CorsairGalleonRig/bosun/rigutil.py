"""Kinematics, interpolation & analytical 2-bone IK helpers for Spine 4.2 rigs."""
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


def wrap_rad(a: float) -> float:
    while a > math.pi:
        a -= TAU
    while a < -math.pi:
        a += TAU
    return a


def wrap_deg(a: float) -> float:
    while a > 180.0:
        a -= 360.0
    while a < -180.0:
        a += 360.0
    return a


def world_rot_deg(M) -> float:
    """Extract world X-axis rotation in degrees from a 3x3 Spine affine matrix."""
    return math.degrees(math.atan2(float(M[1, 0]), float(M[0, 0])))


def solve_2bone_ik(
    sk,
    P: 'Pose',
    hip_bone: str,
    knee_bone: str,
    ankle_bone: str,
    target_ankle_world: tuple[float, float],
    target_boot_world_rot: float = 0.0,
    blend: float = 1.0,
) -> None:
    """Exact analytical 2-bone IK in Spine Y-up world space preserving natural knee bend."""
    if blend <= 1e-6:
        return
    W = sk.world(P)
    parent_bone = sk.parent[hip_bone]
    Mp = W[parent_bone]
    parent_rot = world_rot_deg(Mp)

    # Current hip world position (respecting any local hip translate already on P)
    hx = float(W[hip_bone][0, 2])
    hy = float(W[hip_bone][1, 2])
    ax, ay = float(target_ankle_world[0]), float(target_ankle_world[1])

    # Rest vectors & segment lengths
    h0 = sk.setup[hip_bone]
    k0 = sk.setup[knee_bone]
    a0 = sk.setup[ankle_bone]
    v1x, v1y = k0[0] - h0[0], k0[1] - h0[1]
    v2x, v2y = a0[0] - k0[0], a0[1] - k0[1]
    L1 = math.hypot(v1x, v1y)
    L2 = math.hypot(v2x, v2y)
    th1_0 = math.atan2(v1y, v1x)
    th2_0 = math.atan2(v2y, v2x)
    cross_0 = v1x * v2y - v1y * v2x
    bend_sign = -1.0 if cross_0 >= 0.0 else 1.0

    # Account for uniform scale on parent chain if any
    pscale = math.hypot(float(Mp[0, 0]), float(Mp[1, 0]))
    L1s = L1 * pscale
    L2s = L2 * pscale

    dx, dy = ax - hx, ay - hy
    d_raw = math.hypot(dx, dy)
    d_min = abs(L1s - L2s) + 1e-3
    d_max = (L1s + L2s) - 1e-3
    d = clamp(d_raw, d_min, d_max)

    cos_a = clamp((L1s * L1s + d * d - L2s * L2s) / max(1e-9, 2.0 * L1s * d), -1.0, 1.0)
    alpha = math.acos(cos_a)
    base_ang = math.atan2(dy, dx)
    th1 = base_ang + bend_sign * alpha
    kx = hx + L1s * math.cos(th1)
    ky = hy + L1s * math.sin(th1)
    th2 = math.atan2(ay - ky, ax - kx)

    dr1 = math.degrees(wrap_rad(th1 - th1_0))
    dr2 = math.degrees(wrap_rad(th2 - th2_0))

    r_hip = wrap_deg(dr1 - parent_rot)
    r_knee = wrap_deg(dr2 - dr1)
    r_ankle = wrap_deg(target_boot_world_rot - dr2)

    for bname, r_sol in ((hip_bone, r_hip), (knee_bone, r_knee), (ankle_bone, r_ankle)):
        cur = P.get(bname, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
        r_new = lerp(cur[0], r_sol, blend)
        P[bname] = (r_new, cur[1], cur[2], cur[3], cur[4], cur[5], cur[6])


def solve_point_at(
    sk,
    P: 'Pose',
    bone: str,
    tip_setup_world: tuple[float, float],
    target_world: tuple[float, float],
    stretch_x: bool = False,
    max_stretch: float = 0.0,
) -> None:
    """Rotate a single bone (with optional bounded axial stretch) to point at target_world."""
    W = sk.world(P)
    parent_bone = sk.parent[bone]
    parent_rot = world_rot_deg(W[parent_bone])
    bx = float(W[bone][0, 2])
    by = float(W[bone][1, 2])
    b0 = sk.setup[bone]
    vx0, vy0 = tip_setup_world[0] - b0[0], tip_setup_world[1] - b0[1]
    ang0 = math.atan2(vy0, vx0)
    ang1 = math.atan2(target_world[1] - by, target_world[0] - bx)
    dr = math.degrees(wrap_rad(ang1 - ang0))
    r_loc = wrap_deg(dr - parent_rot)
    cur = P.get(bone, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
    sx = cur[3]
    if stretch_x and max_stretch > 0.0:
        L0 = max(1e-4, math.hypot(vx0, vy0))
        L1 = math.hypot(target_world[0] - bx, target_world[1] - by)
        sx = clamp(L1 / L0, 1.0 - max_stretch, 1.0 + max_stretch)
    P[bone] = (r_loc, cur[1], cur[2], sx, cur[4], cur[5], cur[6])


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
        self.glow: dict[str, float] = {}
        self.tint = (1.0, 1.0, 1.0, 1.0)
        self.extra: dict = {}
