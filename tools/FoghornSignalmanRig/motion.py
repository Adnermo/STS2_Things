"""High-craft 12-principle animation primitives, Curve ('stop'/'hit'/'hit3'/'go'),
and 2-bone crustacean IK helpers for ThingsTeapotHermitCrab (茶壶寄居蟹)."""
from __future__ import annotations

import math
from typing import Sequence

TAU = 2.0 * math.pi


def clamp(x: float, lo: float = 0.0, hi: float = 1.0) -> float:
    return lo if x < lo else hi if x > hi else x


def lerp(a: float, b: float, u: float) -> float:
    return a + (b - a) * u


def seg(t: float, a: float, b: float) -> float:
    return clamp((t - a) / (b - a)) if b > a else float(t >= a)


def smooth(x: float) -> float:
    x = clamp(x)
    return x * x * (3.0 - 2.0 * x)


def smoother(x: float) -> float:
    x = clamp(x)
    return x * x * x * (x * (6.0 * x - 15.0) + 10.0)


def ease_in(x: float) -> float:
    x = clamp(x)
    return x * x * x


def ease_out(x: float) -> float:
    x = clamp(x)
    return 1.0 - (1.0 - x) ** 3


def window(t: float, a: float, b: float, c: float, d: float) -> float:
    """0 before a, C2-smoothly rises over a..b, holds at 1 over b..c, falls over c..d."""
    return smoother(seg(t, a, b)) * (1.0 - smoother(seg(t, c, d)))


def bell(t: float, center: float, half_w: float) -> float:
    return smooth(seg(t, center - half_w, center)) * (1.0 - smooth(seg(t, center, center + half_w)))


def wrap_deg(a: float) -> float:
    return (a + 180.0) % 360.0 - 180.0


class Curve:
    """Cubic Hermite spline through ``(time, value[, mode])`` keys; values outside the keys are held."""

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


def shake(t: float, t0: float, amp: float, freq: float = 11.0, decay: float = 6.5, phase: float = 0.0) -> float:
    """Damped oscillation ring after an impact at t0 (starts smoothly from zero displacement)."""
    if t < t0:
        return 0.0
    u = t - t0
    return amp * math.exp(-decay * u) * math.sin(TAU * freq * u + phase) * smooth(u / 0.020)


def wave(t: float, period: float, cycles: int = 1, phase: float = 0.0) -> float:
    """Loop-safe periodic wave equal to 0 at t=0."""
    return math.sin(TAU * cycles * t / period + phase) - math.sin(phase)


def breath(t: float, period: float, cycles: int = 1, peak: float = 0.58) -> float:
    """Asymmetric organic breath in [0, 1], 0 at t=0: slow inhale to peak, brisker exhale."""
    phi = (cycles * t / period) % 1.0
    if phi < peak:
        return 0.5 - 0.5 * math.cos(math.pi * phi / peak)
    return 0.5 + 0.5 * math.cos(math.pi * (phi - peak) / (1.0 - peak))


def pulse_bell(u: float, center: float, half_w: float) -> float:
    """Periodic smooth bell on phase u in [0, 1) with clean wrap-around."""
    d = abs(((u - center + 0.5) % 1.0) - 0.5)
    if d >= half_w:
        return 0.0
    x = 1.0 - d / half_w
    return x * x * (3.0 - 2.0 * x)


def asym_pop(u: float, center: float, rise_w: float, fall_w: float) -> float:
    """Periodic asymmetric steam-whistle pop on phase u in [0, 1): fast upward pop, crisp gravity drop."""
    d = ((u - center + 0.5) % 1.0) - 0.5
    if d < 0.0:
        if -d >= rise_w:
            return 0.0
        x = 1.0 + d / rise_w
        return ease_out(x)
    if d >= fall_w:
        return 0.0
    x = 1.0 - d / fall_w
    return 1.0 - (1.0 - x) ** 2


def solve_2bone(
    hip_world: tuple[float, float],
    tip_target: tuple[float, float],
    L1: float,
    L2: float,
    a1_setup: float,
    a2_setup: float,
    bend_sign: float,
    parent_rot_deg: float,
    max_hip_delta: float = 78.0,
    max_knee_delta: float = 104.0,
) -> tuple[float, float]:
    """Analytical 2-bone IK for a crustacean walking leg (hip -> knee -> foot tip)."""
    dx = tip_target[0] - hip_world[0]
    dy = tip_target[1] - hip_world[1]
    d = math.hypot(dx, dy)
    min_d = abs(L1 - L2) + 12.0
    max_d = (L1 + L2) - 0.5
    d_clamped = max(min_d, min(max_d, d))

    base_ang = math.degrees(math.atan2(dy, dx))
    cos_a = clamp((L1 * L1 + d_clamped * d_clamped - L2 * L2) / max(2.0 * L1 * d_clamped, 1e-6), -1.0, 1.0)
    alpha = math.degrees(math.acos(cos_a))
    world_a1 = base_ang + bend_sign * alpha

    kx = hip_world[0] + L1 * math.cos(math.radians(world_a1))
    ky = hip_world[1] + L1 * math.sin(math.radians(world_a1))
    world_a2 = math.degrees(math.atan2(tip_target[1] - ky, tip_target[0] - kx))

    hip_delta = wrap_deg(world_a1 - a1_setup - parent_rot_deg)
    knee_delta = wrap_deg((world_a2 - a2_setup) - (world_a1 - a1_setup))
    hip_delta = max(-max_hip_delta, min(max_hip_delta, hip_delta))
    knee_delta = max(-max_knee_delta, min(max_knee_delta, knee_delta))
    return hip_delta, knee_delta
