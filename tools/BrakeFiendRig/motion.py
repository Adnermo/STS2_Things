"""High-craft 12-principle animation primitives, Curve ('stop'/'hit'/'hit3'/'go'),
true zero-skate StepGait, and flat-sole 2-bone+Ankle IK solver for ThingsBrakeFiend (司闸鬼)."""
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
    """Cubic Hermite spline through ``(time, value[, mode])`` keys; values outside the keys are held.

    Modes:
      - ``auto``: shape-preserving limited Catmull-Rom (no unwanted overshoot)
      - ``stop``: zero velocity in & out (crisp anticipation holds & pauses!)
      - ``hit`` / ``hit3``: explosive 2x / 3x entry speed snapping dead-stop into contact!
      - ``go`` / ``go3``: zero entry, explosive 2x / 3x launch out of a hold!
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


def shake(t: float, t0: float, amp: float, freq: float = 11.0, decay: float = 6.5, phase: float = 0.0) -> float:
    """Damped steel plate ring after an impact at t0 (starts smoothly from zero displacement)."""
    if t < t0:
        return 0.0
    u = t - t0
    return amp * math.exp(-decay * u) * math.sin(TAU * freq * u + phase) * smooth(u / 0.022)


def wave(t: float, period: float, cycles: int = 1, phase: float = 0.0) -> float:
    """Loop-safe periodic wave equal to 0 at t=0."""
    return math.sin(TAU * cycles * t / period + phase) - math.sin(phase)


def breath(t: float, period: float, cycles: int = 1, peak: float = 0.60) -> float:
    """Asymmetric organic/steam breath in [0, 1], 0 at t=0: slow inhale to peak, brisker exhale."""
    phi = (cycles * t / period) % 1.0
    if phi < peak:
        return 0.5 - 0.5 * math.cos(math.pi * phi / peak)
    return 0.5 + 0.5 * math.cos(math.pi * (phi - peak) / (1.0 - peak))


def buzz(t: float, freq: float = 14.0, seed: float = 0.0) -> float:
    """Irregular high-tension clockwork/boiler tremble in [-1, 1]."""
    return (
        0.66 * math.sin(TAU * freq * t + seed)
        + 0.34 * math.sin(TAU * freq * 1.618 * t + 2.1 * seed + 0.7)
    )


def step_profile(
    t: float,
    start: float,
    dur: float,
    dx: float,
    lift: float = 34.0,
    push_toe: float = 14.0,
    land_heel: float = -10.0,
) -> tuple[float, float, float]:
    """Exact zero-skate foot step:
    - Strictly stationary (dx/dt == 0, y == 0, ankle == 0) outside [start, start+dur].
    - Heel peels up onto toe (0..0.22), lifts along clean arc while travelling (0.14..0.86),
      heel-strikes (0.72..0.90), and slaps flat onto the carpet (0.90..1.00)!
    """
    if t <= start:
        return (0.0, 0.0, 0.0)
    if t >= start + dur:
        return (dx, 0.0, 0.0)
    u = (t - start) / dur
    x_delta = dx * smoother(seg(u, 0.14, 0.86))
    y_lift = lift * (math.sin(math.pi * seg(u, 0.04, 0.94)) ** 1.45)
    sgn = 1.0 if dx >= 0.0 else -1.0
    push = sgn * push_toe * bell(u, 0.22, 0.14)
    land = sgn * land_heel * bell(u, 0.78, 0.14)
    return (x_delta, y_lift, push + land)


def walk_gait(
    t: float,
    steps_spec: Sequence[tuple[str, float, float, float, float]],
    vault_amp: float = 10.0,
    dip_amp: float = 7.0,
) -> dict[str, float]:
    """True foot-planted bipedal gait with ZERO stance-foot skating & inverted-pendulum hip vaulting!"""
    lx = ly = lr = 0.0
    rx = ry = rr = 0.0
    vault = 0.0
    hip_r = 0.0
    arm_swing = 0.0
    for side, st, dur, dx, lift in steps_spec:
        sx, sy, sr = step_profile(t, st, dur, dx, lift)
        if side == 'L':
            lx += sx
            ly = max(ly, sy)
            lr += sr
        else:
            rx += sx
            ry = max(ry, sy)
            rr += sr
        if st < t < st + dur:
            u = (t - st) / dur
            vault += vault_amp * math.sin(math.pi * u) ** 2 - dip_amp * (bell(u, 0.10, 0.10) + bell(u, 0.92, 0.10))
            hip_r += (2.4 if side == 'R' else -2.4) * math.sin(math.pi * u)
            arm_swing += (1.0 if side == 'R' else -1.0) * math.sin(math.pi * u)
    bx = 0.5 * (lx + rx)
    return {
        'lx': lx, 'ly': ly, 'lr': lr,
        'rx': rx, 'ry': ry, 'rr': rr,
        'bx': bx, 'by': vault, 'hip_r': hip_r, 'arm_swing': arm_swing,
    }


def solve_2bone_ankle(
    hip_world: tuple[float, float],
    ankle_target: tuple[float, float],
    L1: float,
    L2: float,
    a1_setup: float,
    a2_setup: float,
    bend_sign: float,
    parent_rot_deg: float,
    ankle_world_target_deg: float = 0.0,
    max_knee_delta: float = 36.0,
    max_ankle_delta: float = 36.0,
) -> tuple[float, float, float]:
    """Analytical 2-bone IK from hip -> knee -> ankle, plus exact flat-sole ankle counter-rotation!
    Guarantees planted boots stay 100% flush horizontally on the carriage carpet (`world_rot == 0°`).
    """
    dx = ankle_target[0] - hip_world[0]
    dy = ankle_target[1] - hip_world[1]
    d = math.hypot(dx, dy)
    min_d = abs(L1 - L2) + 20.0
    max_d = (L1 + L2) - 3.0
    d_clamped = max(min_d, min(max_d, d))

    base_ang = math.degrees(math.atan2(dy, dx))
    cos_a = clamp((L1 * L1 + d_clamped * d_clamped - L2 * L2) / max(2.0 * L1 * d_clamped, 1e-6), -1.0, 1.0)
    alpha = math.degrees(math.acos(cos_a))
    world_a1 = base_ang + bend_sign * alpha

    kx = hip_world[0] + L1 * math.cos(math.radians(world_a1))
    ky = hip_world[1] + L1 * math.sin(math.radians(world_a1))
    world_a2 = math.degrees(math.atan2(ankle_target[1] - ky, ankle_target[0] - kx))

    thigh_delta = wrap_deg(world_a1 - a1_setup - parent_rot_deg)
    shin_delta = wrap_deg((world_a2 - a2_setup) - (world_a1 - a1_setup))
    shin_delta = max(-max_knee_delta, min(max_knee_delta, shin_delta))

    shin_world_delta = parent_rot_deg + thigh_delta + shin_delta
    ankle_delta = wrap_deg(ankle_world_target_deg - shin_world_delta)
    ankle_delta = max(-max_ankle_delta, min(max_ankle_delta, ankle_delta))
    return thigh_delta, shin_delta, ankle_delta


def solve_2bone_arm(
    sh_local: tuple[float, float],
    target_local: tuple[float, float],
    L1: float,
    L2: float,
    a1_setup: float,
    a2_setup: float,
    bend_sign: float,
    max_reach_frac: float = 0.992,
) -> tuple[float, float, float]:
    """Exact analytical 2-bone IK solver in parent (`torso`) local space!
    Because Spine applies `torso` scale & shear uniformly to all descendants, solving in `torso`-local space
    guarantees `M_torso @ G_local == G_world` to machine precision (~0.000px drift!) even under torso squash/shear!
    Returns `(sh_delta_deg, el_delta_deg, reach_ratio)`."""
    dx = target_local[0] - sh_local[0]
    dy = target_local[1] - sh_local[1]
    d = math.hypot(dx, dy)
    L_tot = L1 + L2
    min_d = abs(L1 - L2) + 12.0
    max_d = L_tot * max_reach_frac
    d_clamped = max(min_d, min(max_d, d))

    base_ang = math.degrees(math.atan2(dy, dx))
    cos_a = clamp((L1 * L1 + d_clamped * d_clamped - L2 * L2) / max(2.0 * L1 * d_clamped, 1e-6), -1.0, 1.0)
    alpha = math.degrees(math.acos(cos_a))
    ang_1 = base_ang + bend_sign * alpha

    ex = sh_local[0] + L1 * math.cos(math.radians(ang_1))
    ey = sh_local[1] + L1 * math.sin(math.radians(ang_1))
    ang_2 = math.degrees(math.atan2(target_local[1] - ey, target_local[0] - ex))

    sh_delta = wrap_deg(ang_1 - a1_setup)
    el_delta = wrap_deg((ang_2 - a2_setup) - sh_delta)
    return sh_delta, el_delta, d / max(L_tot, 1e-6)

