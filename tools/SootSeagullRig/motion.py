"""High-craft 12-principle animation primitives & avian figure-8 wingbeat curves for ThingsSootSeagull (煤烟海鸥)."""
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
    """Damped spring recoil after an impact at t0 (starts smoothly from zero displacement)."""
    if t < t0:
        return 0.0
    u = t - t0
    return amp * math.exp(-decay * u) * math.sin(TAU * freq * u + phase) * smooth(u / 0.022)


def wave(t: float, period: float, cycles: int = 1, phase: float = 0.0) -> float:
    """Loop-safe periodic wave equal to 0 at t=0."""
    return math.sin(TAU * cycles * t / period + phase) - math.sin(phase)


# =============================================================================
# True Avian Hovering Figure-8 Wingbeat Curves (Hand-Crafted C1-Periodic Splines)
# =============================================================================
# Phase `phi in [0, 1)`:
#   - `0.00`: Mid-upstroke rising (neutral launch-ready hover transition pose)
#   - `0.16`: Peak upstroke velocity — crisp carpal wrist fold (`wr_near = -45.0°`, zero crack!)
#   - `0.30`: Tall wing apex crest (`sh_near = +25.0°`, `sh_far = -24.0°`) — primaries uncoiling
#   - `0.44`: Early power downstroke — decisive primary whip-open (`wr_near = +14.5°`, `wr_far = +21.0°`)!
#   - `0.58`: Bottom of power stroke (`sh_near = -54.0°`, `sh_far = +28.0°`) — full air bite!
#   - `0.74`: Buoyant lift crest (`body_lift = +1.00`) — wrist folding cleanly for drag-free recovery!
_FLAP_SH_NEAR = C(
    (0.00,  -6.0),
    (0.16, +14.0),
    (0.30, +25.0),
    (0.44, -18.0),
    (0.58, -54.0),
    (0.76, -34.0),
    period=1.0,
)
_FLAP_WR_NEAR = C(
    (0.00, -34.0),
    (0.16, -45.0),   # Crisp carpal wrist tuck on fast upstroke (zero-crack limit: -46 deg!)
    (0.28, -28.0),
    (0.43, +14.5),   # Decisive primary snap-open for maximum air bite (zero-crack limit: +15 deg!)
    (0.57, +13.5),
    (0.72, -20.0),
    (0.86, -40.0),
    period=1.0,
)
# Far wing leads slightly (~0.03 cycle) for authentic 3/4 coastal seabird breadth!
# Geometric rule: keep `sh_far + wr_far <= +20 deg` on downstroke so far primaries drop cleanly
# in 3/4 perspective behind the torso rather than pointing straight up above the forehead!
_FLAP_SH_FAR = C(
    (0.00,  +2.0),
    (0.15, -16.0),
    (0.29, -24.0),
    (0.43,  +6.0),
    (0.57, +16.0),
    (0.75, +10.0),
    period=1.0,
)
_FLAP_WR_FAR = C(
    (0.00, -24.0),
    (0.15, -36.5),   # Clean far-wrist fold on upstroke (zero-crack limit: -38 deg!)
    (0.27,  +6.0),   # Fans wide at high crest (`sh_far=-24, wr_far=+18` -> tall graceful spread!)
    (0.35, +18.0),
    (0.46,  +4.0),   # Sweeps smoothly back-down during power stroke (no forehead Mohawk!)
    (0.58, -12.0),
    (0.75, -26.0),
    period=1.0,
)
# Aerodynamic lift bob lags max downstroke velocity by ~0.16 cycle: dips right before power bite,
# surges skyward right as the downstroke pushes air down!
_FLAP_LIFT = C(
    (0.00, -0.10),
    (0.16, -0.82),
    (0.30, -1.00),
    (0.45, -0.12),
    (0.60, +0.86),
    (0.75, +1.00),
    (0.88, +0.46),
    period=1.0,
)


def avian_flap(phi: float) -> tuple[float, float, float, float, float]:
    """Authentic avian hovering figure-8 wingbeat wave at normalized phase `phi in [0, 1)`.

    Returns `(sh_near, wr_near, sh_far, wr_far, body_lift)`:
      - `sh_near`: near shoulder angle delta in degrees (`+` raises UP, `-` drives DOWN!)
      - `wr_near`: near wrist angle delta in degrees (`-` folds cleanly up to `-45°` on upstroke,
                   `+` snaps open up to `+14.5°` on downstroke!)
      - `sh_far`: far shoulder angle delta in degrees (`-` raises UP-BACK, `+` drives FORWARD-DOWN!)
      - `wr_far`: far wrist angle delta in degrees (`-` folds on upstroke, `+` fans open on downstroke!)
      - `body_lift`: normalized lift bob in `[-1, +1]` peaking right after downstroke!
    """
    u = phi % 1.0
    return (
        _FLAP_SH_NEAR(u),
        _FLAP_WR_NEAR(u),
        _FLAP_SH_FAR(u),
        _FLAP_WR_FAR(u),
        _FLAP_LIFT(u),
    )


def wing_foreshorten(wr_deg: float) -> float:
    """Subtle positive scale delta for 2.5D wing foreshortening on wrist tuck / primary snap-open.
    Strictly bounded in `[-0.045, +0.025]` so scale is always >= 0.955 (never negative)."""
    if wr_deg < -10.0:
        return -0.042 * clamp((-wr_deg - 10.0) / 36.0)
    if wr_deg > 4.0:
        return +0.024 * clamp((wr_deg - 4.0) / 14.0)
    return 0.0
