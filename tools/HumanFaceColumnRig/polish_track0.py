"""V3 Master-Craft Spine 4.2 upgrade for human_face_column Track 0 + bespoke `die` shatter.

Strictly preserves:
  - `skeleton`, `bones`, `slots`, `skins`, `events` (100% untouched)
  - `rotate_cw`, `rotate_ccw` (Track 1 baked 3D cylinder turns, byte-identical;
    neither touches `motion`, `stone`, `row_0`, `row_1`, `row_2`, or `chip_0..7`)
  - Exact clip durations and combat hit timestamps from ThingsHumanFaceColumn.cs:
      idle_loop     3.90s (C1-closed loop)
      attack        0.93s (contact 0.38s; compact motion peak -52 w/ staggered row_0..2 ring lag)
      cast          1.15s (trigger 0.50s)
      seal          1.10s (trigger 0.42s)
      rattle        1.12s (contacts 0.34s, 0.62s)
      hurt          0.37s (peak 0.075s)
      stunned_loop  1.10s (C1-closed loop)
      recover       0.38s (settle 0.35s; exact start parity with stunned_loop@0)
      fall          0.66s (1-level drop landing ~0.32s)
      summon        0.70s
      revive        0.66s
      power_up      0.80s (peak 0.35s)
      die           1.08s (seismic out-of-phase ring shear 0..0.19s -> stepped 1->0 fracture swap
                           -> exact parabolic gravity Bezier arcs + tumbling spin + floor bounces)
  - Stacking seam discipline (scene scale is (0.41, 1.04)):
      NO rotation on `motion`/`row_0..2`, NO positive `y` lift gaps (y <= 0 only on `motion`,
      y = 0 on `row_0..2` so stacked carved rings never open a vertical slit).
"""
from __future__ import annotations

import argparse
import json
import math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DEFAULT_TARGET = ROOT / "STS2_Things" / "animations" / "monsters" / "human_face_column" / "human_face_column.spjson"

PRESERVED_CLIPS = ("rotate_cw", "rotate_ccw")
RING_BONES = ("row_0", "row_1", "row_2")
CHIP_BONES = tuple(f"chip_{i}" for i in range(8))

# Presets for normalized cubic Bezier timing (fx1, fy1, fx2, fy2) in [0, 1]
EASE_IO = (0.42, 0.00, 0.58, 1.00)     # smooth symmetric ease-in-out
EASE_OUT = (0.16, 0.88, 0.38, 1.00)    # fast impulse decelerating to rest
EASE_SNAP = (0.10, 0.94, 0.28, 1.00)   # crisp stone hit/knockback impulse
EASE_IN = (0.58, 0.00, 0.88, 0.35)     # gathering weight accelerating into impact
EASE_WHIP = (0.68, 0.00, 0.22, 1.00)   # explosive launch from coil into slam
EASE_HOLD = (0.33, 0.33, 0.67, 0.67)   # steady near-flat hit-stop / brace
EASE_SOFT = (0.36, 0.06, 0.64, 0.94)   # gentle living stone drift
EASE_LIN = (0.3333, 0.3333, 0.6667, 0.6667)


def _r(v: float) -> float | int:
    rv = round(float(v), 4)
    if abs(rv) < 1e-6:
        return 0
    if abs(rv - round(rv)) < 1e-6:
        return int(round(rv))
    return rv


def bez_translate(samples: list[tuple[float, float, float, tuple[float, float, float, float] | None]]) -> list[dict]:
    """Build a Spine 4.2 dual-channel `translate` keyframe list with 8-float absolute Bezier curves."""
    keys: list[dict] = []
    n = len(samples)
    for i, (t0, x0, y0, preset) in enumerate(samples):
        k: dict = {}
        if i > 0 or abs(t0) > 1e-6:
            k["time"] = _r(t0)
        if abs(x0) > 1e-6:
            k["x"] = _r(x0)
        if abs(y0) > 1e-6:
            k["y"] = _r(y0)
        if i < n - 1:
            t1, x1, y1, _ = samples[i + 1]
            dt = t1 - t0
            assert dt > 0, f"Non-monotonic key times: {t0} -> {t1}"
            fx1, fy1, fx2, fy2 = preset if preset is not None else EASE_IO
            cx1 = t0 + fx1 * dt
            cx2 = t0 + fx2 * dt
            cy1x = x0 + fy1 * (x1 - x0)
            cy2x = x0 + fy2 * (x1 - x0)
            cy1y = y0 + fy1 * (y1 - y0)
            cy2y = y0 + fy2 * (y1 - y0)
            k["curve"] = [_r(cx1), _r(cy1x), _r(cx2), _r(cy2x), _r(cx1), _r(cy1y), _r(cx2), _r(cy2y)]
        keys.append(k)
    return keys


def bez_translate_x(samples: list[tuple[float, float, tuple[float, float, float, float] | None]]) -> list[dict]:
    """Shorthand for y=0 horizontal-only masonry ring `translate` track."""
    return bez_translate([(t, x, 0.0, preset) for t, x, preset in samples])


def hermite_loop_x(points: list[tuple[float, float, float]]) -> list[dict]:
    """Build a C1-continuous Spine 4.2 `translate` loop track with explicit dx/dt slopes (y=0)."""
    assert len(points) >= 2
    assert abs(points[0][1] - points[-1][1]) < 1e-6, "Loop end position mismatch"
    assert abs(points[0][2] - points[-1][2]) < 1e-6, "Loop end slope (C1) mismatch"
    keys: list[dict] = []
    n = len(points)
    for i, (t0, x0, m0) in enumerate(points):
        k: dict = {}
        if i > 0 or abs(t0) > 1e-6:
            k["time"] = _r(t0)
        if abs(x0) > 1e-6:
            k["x"] = _r(x0)
        if i < n - 1:
            t1, x1, m1 = points[i + 1]
            dt = t1 - t0
            assert dt > 0, f"Non-monotonic loop times: {t0} -> {t1}"
            cx1 = t0 + dt / 3.0
            cx2 = t1 - dt / 3.0
            cy1 = x0 + m0 * dt / 3.0
            cy2 = x1 - m1 * dt / 3.0
            k["curve"] = [_r(cx1), _r(cy1), _r(cx2), _r(cy2), _r(cx1), 0, _r(cx2), 0]
        keys.append(k)
    return keys


def hermite_rotate(points: list[tuple[float, float, float]]) -> list[dict]:
    """Build a Spine 4.2 1D `rotate` track using exact 4-float cubic Bezier from (t, deg, deg/s)."""
    keys: list[dict] = []
    n = len(points)
    for i, (t0, r0, w0) in enumerate(points):
        k: dict = {}
        if i > 0 or abs(t0) > 1e-6:
            k["time"] = _r(t0)
        if abs(r0) > 1e-6:
            k["value"] = _r(r0)
        if i < n - 1:
            t1, r1, w1 = points[i + 1]
            dt = t1 - t0
            assert dt > 0, f"Non-monotonic rotate times: {t0} -> {t1}"
            cx1 = t0 + dt / 3.0
            cx2 = t1 - dt / 3.0
            cy1 = r0 + w0 * dt / 3.0
            cy2 = r1 - w1 * dt / 3.0
            k["curve"] = [_r(cx1), _r(cy1), _r(cx2), _r(cy2)]
        keys.append(k)
    return keys


def parabolic_chip_translate(
    t_launch: float,
    t_apex: float,
    t_land1: float,
    t_hop_apex: float,
    t_land2: float,
    t_end: float,
    x_land1: float,
    x_land2: float,
    x_end: float,
    y_apex: float,
    y_floor: float,
    hop_h: float,
) -> list[dict]:
    """Exact constant-gravity parabolic Bezier trajectory with crisp floor bounce + damped settle.

    Every quadratic arc y(t) = a*t^2 + b*t + c is represented *exactly* by a cubic Bezier
    whose control points sit at t0 + dt/3 and t1 - dt/3 with slopes y'(t0) and y'(t1).
    """
    # Exact horizontal position at flight apex (constant ballistic vx during primary flight)
    vx1 = x_land1 / (t_land1 - t_launch)
    x_apex = vx1 * (t_apex - t_launch)
    # Slightly damped horizontal velocity during bounce hop
    vx2 = (x_land2 - x_land1) / (t_land2 - t_land1)
    x_hop_apex = x_land1 + vx2 * (t_hop_apex - t_land1)

    # Tiny secondary micro-skip/skid from t_land2 to t_end if time remains
    dt_up1 = t_apex - t_launch
    dt_dn1 = t_land1 - t_apex
    dt_up2 = t_hop_apex - t_land1
    dt_dn2 = t_land2 - t_hop_apex
    dt_skid = t_end - t_land2

    # Vertical slopes (exact parabolic endpoints where apex slope = 0)
    vy_launch = 2.0 * (y_apex - 0.0) / dt_up1
    vy_impact1 = 2.0 * (y_floor - y_apex) / dt_dn1
    vy_hop_up = 2.0 * hop_h / dt_up2
    vy_impact2 = -2.0 * hop_h / dt_dn2

    y_hop = y_floor + hop_h

    def seg_curve(t0, t1, x0, x1, mx0, mx1, y0, y1, my0, my1):
        dt = t1 - t0
        cx1 = t0 + dt / 3.0
        cx2 = t1 - dt / 3.0
        return [
            _r(cx1), _r(x0 + mx0 * dt / 3.0), _r(cx2), _r(x1 - mx1 * dt / 3.0),
            _r(cx1), _r(y0 + my0 * dt / 3.0), _r(cx2), _r(y1 - my1 * dt / 3.0),
        ]

    # Segment list (starts held at 0,0 via stepped before t_launch so chips burst from exact rest grid)
    keys: list[dict] = [
        {"curve": "stepped"},
        {
            "time": _r(t_launch),
            "curve": seg_curve(t_launch, t_apex, 0.0, x_apex, vx1, vx1, 0.0, y_apex, vy_launch, 0.0),
        },
        {
            "time": _r(t_apex),
            "x": _r(x_apex),
            "y": _r(y_apex),
            "curve": seg_curve(t_apex, t_land1, x_apex, x_land1, vx1, vx1, y_apex, y_floor, 0.0, vy_impact1),
        },
        {
            "time": _r(t_land1),
            "x": _r(x_land1),
            "y": _r(y_floor),
            "curve": seg_curve(t_land1, t_hop_apex, x_land1, x_hop_apex, vx2, vx2, y_floor, y_hop, vy_hop_up, 0.0),
        },
        {
            "time": _r(t_hop_apex),
            "x": _r(x_hop_apex),
            "y": _r(y_hop),
            "curve": seg_curve(t_hop_apex, t_land2, x_hop_apex, x_land2, vx2, vx2 * 0.72, y_hop, y_floor, 0.0, vy_impact2),
        },
    ]

    if dt_skid > 0.11:
        # Subtle second pebble micro-hop before skidding to final rest @1.08s
        t_skip = t_land2 + dt_skid * 0.42
        skip_h = max(4.5, hop_h * 0.24)
        x_skip = x_land2 + (x_end - x_land2) * 0.62
        vx_s = (x_end - x_land2) / dt_skid
        vy_s_up = 2.0 * skip_h / (t_skip - t_land2)
        vy_s_dn = -2.0 * skip_h / (t_end - t_skip)
        keys.append({
            "time": _r(t_land2),
            "x": _r(x_land2),
            "y": _r(y_floor),
            "curve": seg_curve(t_land2, t_skip, x_land2, x_skip, vx_s * 1.45, vx_s * 0.85, y_floor, y_floor + skip_h, vy_s_up, 0.0),
        })
        keys.append({
            "time": _r(t_skip),
            "x": _r(x_skip),
            "y": _r(y_floor + skip_h),
            "curve": seg_curve(t_skip, t_end, x_skip, x_end, vx_s * 0.85, 0.0, y_floor + skip_h, y_floor, 0.0, vy_s_dn * 0.65),
        })
    else:
        vx_s = (x_end - x_land2) / dt_skid
        keys.append({
            "time": _r(t_land2),
            "x": _r(x_land2),
            "y": _r(y_floor),
            "curve": seg_curve(t_land2, t_end, x_land2, x_end, vx_s * 1.6, 0.0, y_floor, y_floor, 0.0, 0.0),
        })

    keys.append({"time": _r(t_end), "x": _r(x_end), "y": _r(y_floor)})
    return keys


def build_die_animation() -> dict:
    """Signature `die` (1.08s) — seismic masonry-ring fissure shear -> crisp stepped shatter swap
    -> true parabolic gravity Bezier arcs + fast varied tumbling spin + crisp floor bounces."""
    bones: dict[str, dict] = {}

    # Beat 1 (0.00-0.19s): Escalating seismic fissure grinding (row_0, row_1, row_2 OUT-OF-PHASE!)
    # Scene scaleX=0.41 -> ±14..32 Spine units = ±5.7..13.1px on-screen crack shear along masonry seams.
    bones["motion"] = {
        "translate": bez_translate([
            (0.000,  0.0,  0.0, EASE_SNAP),
            (0.035,  4.0,  0.0, EASE_SNAP),
            (0.068, -5.0, -0.5, EASE_SNAP),
            (0.100,  6.5,  0.0, EASE_SNAP),
            (0.132, -7.5, -0.8, EASE_SNAP),
            (0.162,  8.5, -1.1, EASE_SNAP),
            (0.190, -2.0, -1.4, EASE_OUT),
            (0.280,  0.0,  0.0, EASE_HOLD),
            (1.080,  0.0,  0.0, None),
        ])
    }

    # `stone` backing cylinder micro-tremor, then INSTANT stepped scale (1,1) -> (0,0) at 0.19s!
    stepped_vanish = [
        {"curve": "stepped"},
        {"time": 0.19, "x": 0, "y": 0, "curve": "stepped"},
        {"time": 1.08, "x": 0, "y": 0},
    ]
    bones["stone"] = {
        "translate": bez_translate_x([
            (0.000,  0.0, EASE_SNAP),
            (0.040, -5.0, EASE_SNAP),
            (0.080,  6.5, EASE_SNAP),
            (0.120, -8.0, EASE_SNAP),
            (0.160, 10.0, EASE_SNAP),
            (0.190,  0.0, EASE_HOLD),
            (1.080,  0.0, None),
        ]),
        "scale": [dict(k) for k in stepped_vanish],
    }

    # Three stacked masonry face bands shearing sharply out-of-phase before instant shatter @0.19s
    # (±10..23 Spine units: unmistakably shearing along horizontal seams while staying strictly within disc width!)
    shear_specs = {
        "row_0": [
            (0.000,   0.0, EASE_SNAP),
            (0.032,  10.5, EASE_SNAP),
            (0.064, -12.5, EASE_SNAP),
            (0.096,  14.5, EASE_SNAP),
            (0.128, -16.5, EASE_SNAP),
            (0.160,  18.5, EASE_SNAP),
            (0.188, -20.5, EASE_HOLD),
            (0.190, -20.5, EASE_HOLD),
            (1.080,   0.0, None),
        ],
        "row_1": [
            (0.000,   0.0, EASE_SNAP),
            (0.032, -12.0, EASE_SNAP),
            (0.064,  14.5, EASE_SNAP),
            (0.096, -17.0, EASE_SNAP),
            (0.128,  19.0, EASE_SNAP),
            (0.160, -21.0, EASE_SNAP),
            (0.188,  23.0, EASE_HOLD),
            (0.190,  23.0, EASE_HOLD),
            (1.080,   0.0, None),
        ],
        "row_2": [
            (0.000,   0.0, EASE_SNAP),
            (0.032,   9.5, EASE_SNAP),
            (0.064, -11.5, EASE_SNAP),
            (0.096,  13.5, EASE_SNAP),
            (0.128, -15.0, EASE_SNAP),
            (0.160,  16.8, EASE_SNAP),
            (0.188, -18.5, EASE_HOLD),
            (0.190, -18.5, EASE_HOLD),
            (1.080,   0.0, None),
        ],
    }
    for rb, samples in shear_specs.items():
        bones[rb] = {
            "translate": bez_translate_x(samples),
            "scale": [dict(k) for k in stepped_vanish],
        }

    # Beat 3 (0.19-1.08s): 8 stone shards with unique launch angles/velocities, true gravity Beziers,
    # crisp floor bounces around y = -170..-194 (0.56..0.72s landing -> damped hop +18..36 -> settle!)
    # and fast varied tumbling spin (±140..320 deg) that decelerates realistically after impact.
    # Includes subtle anisotropic aspect-compensation scale so rotating 220x139 chips under the
    # scene's non-uniform Vector2(0.41, 1.04) root scale stay chunky rigid stone blocks instead of
    # stretching into tall skinny needles when passing through ±90 deg!
    # Tuple: (t_apex, t_land1, t_hop_apex, t_land2, x_land1, x_land2, x_end, y_apex, y_floor, hop_h, spin_total)
    chip_specs = [
        # Top row shards (chip_0..3, rest y=193.5): burst outward-up high & arc wide
        (0.32, 0.58, 0.70, 0.82, -210.0, -278.0, -310.0,  82.0, -182.0, 26.0,  248.0),  # chip_0 far-left
        (0.36, 0.66, 0.79, 0.92, -128.0, -172.0, -194.0, 122.0, -193.0, 34.0, -296.0),  # chip_1 mid-left high
        (0.38, 0.70, 0.83, 0.96,  148.0,  196.0,  218.0, 130.0, -186.0, 36.0,  312.0),  # chip_2 mid-right highest
        (0.33, 0.60, 0.72, 0.84,  218.0,  286.0,  318.0,  88.0, -191.0, 28.0, -236.0),  # chip_3 far-right
        # Lower row shards (chip_4..7, rest y=73.5): punchy wide lateral blast, crisp earlier bounces
        (0.31, 0.56, 0.67, 0.79, -238.0, -306.0, -338.0,  60.0, -172.0, 20.0, -188.0),  # chip_4 lower far-left
        (0.35, 0.64, 0.76, 0.89, -104.0, -142.0, -160.0,  96.0, -178.0, 29.0,  268.0),  # chip_5 lower mid-left
        (0.34, 0.62, 0.74, 0.86,  112.0,  152.0,  170.0,  74.0, -171.0, 24.0, -158.0),  # chip_6 lower mid-right
        (0.37, 0.68, 0.81, 0.94,  232.0,  300.0,  332.0, 104.0, -184.0, 31.0,  218.0),  # chip_7 lower far-right
    ]

    def _eval_hermite_1d(pts: list[tuple[float, float, float]], t: float) -> float:
        if t <= pts[0][0]:
            return pts[0][1]
        for j in range(len(pts) - 1):
            t0, v0, m0 = pts[j]
            t1, v1, m1 = pts[j + 1]
            if t <= t1:
                dt = t1 - t0
                u = (t - t0) / dt
                h00 = 2 * u ** 3 - 3 * u ** 2 + 1
                h10 = u ** 3 - 2 * u ** 2 + u
                h01 = -2 * u ** 3 + 3 * u ** 2
                h11 = u ** 3 - u ** 2
                return h00 * v0 + h10 * dt * m0 + h01 * v1 + h11 * dt * m1
        return pts[-1][1]

    def _chip_aspect_scale(rot_pts: list[tuple[float, float, float]]) -> list[dict]:
        """Counteract Godot's (0.41, 1.04) anisotropic sprite scale so tumbling chips stay chunky!"""
        s_times = [round(0.19 + (1.08 - 0.19) * k / 12.0, 4) for k in range(13)]
        samples = []
        for idx, st in enumerate(s_times):
            th = math.radians(_eval_hermite_1d(rot_pts, st))
            cs, sn = math.cos(th), math.sin(th)
            lx = math.hypot(0.41 * cs, 1.04 * sn)
            ly = math.hypot(0.41 * sn, 1.04 * cs)
            sx_c = (0.41 / lx) ** 0.72
            sy_c = (1.04 / ly) ** 0.68
            samples.append((st, sx_c, sy_c, EASE_IO if idx < len(s_times) - 1 else None))
        ks: list[dict] = [{"curve": "stepped"}]
        for idx, (t0, x0, y0, preset) in enumerate(samples):
            k: dict = {"time": _r(t0), "x": _r(x0), "y": _r(y0)}
            if idx < len(samples) - 1:
                t1, x1, y1, _ = samples[idx + 1]
                dt = t1 - t0
                fx1, fy1, fx2, fy2 = preset
                cx1 = t0 + fx1 * dt
                cx2 = t0 + fx2 * dt
                k["curve"] = [
                    _r(cx1), _r(x0 + fy1 * (x1 - x0)), _r(cx2), _r(x1 - (1 - fy2) * (x1 - x0)),
                    _r(cx1), _r(y0 + fy1 * (y1 - y0)), _r(cx2), _r(y1 - (1 - fy2) * (y1 - y0)),
                ]
            ks.append(k)
        return ks

    t_launch = 0.19
    t_end = 1.08
    slots: dict[str, dict] = {}
    for i, sp in enumerate(chip_specs):
        t_apex, t_land1, t_hop_apex, t_land2, xl1, xl2, xend, yapex, yfloor, hoph, spin_tot = sp
        name = f"chip_{i}"
        tr = parabolic_chip_translate(
            t_launch, t_apex, t_land1, t_hop_apex, t_land2, t_end,
            xl1, xl2, xend, yapex, yfloor, hoph,
        )
        # Fast constant-ish ballistic spin in air -> loses ~52% angular velocity on first bounce -> settles flat
        r_land1 = spin_tot * 0.66
        r_land2 = spin_tot * 0.91
        w_air = r_land1 / (t_land1 - t_launch)
        w_hop = (r_land2 - r_land1) / (t_land2 - t_land1)
        rot_pts = [
            (t_launch, 0.0, w_air * 1.08),
            (t_land1, r_land1, w_air * 0.92),
            (t_land2, r_land2, w_hop * 0.58),
            (t_end, spin_tot, 0.0),
        ]
        rot = [{"curve": "stepped"}, *hermite_rotate(rot_pts)]
        bones[name] = {"translate": tr, "rotate": rot, "scale": _chip_aspect_scale(rot_pts)}

        # Crisp shard snap-in on exact shatter frame (0.17->0.19s), hold vivid through bounce,
        # then smooth alpha fade 0.74..1.08s harmonious with NHumanFaceColumnVisuals SmoothStep(0.55, 1.05).
        fade_start = round(0.73 + (i % 3) * 0.02, 3)
        slots[name] = {
            "rgba": [
                {"color": "ffffff00", "curve": "stepped"},
                {"time": 0.17, "color": "ffffff00"},
                {"time": 0.19, "color": "ffffffff"},
                {"time": fade_start, "color": "ffffffdc"},
                {"time": 1.08, "color": "ffffff00"},
            ]
        }

    return {"bones": bones, "slots": slots}


def _clip_dict(motion_ks: list[dict], r0: list[dict], r1: list[dict], r2: list[dict]) -> dict:
    return {
        "bones": {
            "motion": {"translate": motion_ks},
            "row_0": {"translate": r0},
            "row_1": {"translate": r1},
            "row_2": {"translate": r2},
        }
    }


def build_track0_animations() -> dict[str, dict]:
    """Return the 12 polished Track 0 clips (with staggered masonry-ring lag) + bespoke `die`."""
    out: dict[str, dict] = {}

    # 1. idle_loop (3.90s, C1-closed loop) — subtle heavy living-stone drift + micro masonry breathing (y=0)
    out["idle_loop"] = _clip_dict(
        hermite_loop_x([
            (0.00,  0.0,  0.0),
            (0.98, -3.2,  0.0),
            (1.85,  0.5,  2.8),
            (2.85,  3.1,  0.0),
            (3.90,  0.0,  0.0),
        ]),
        hermite_loop_x([
            (0.00,  0.0,  1.2),
            (1.18, -2.0,  0.0),
            (2.98,  1.9,  0.0),
            (3.90,  0.0,  1.2),
        ]),
        hermite_loop_x([
            (0.00,  0.0, -1.4),
            (0.86,  1.8,  0.0),
            (2.68, -1.7,  0.0),
            (3.90,  0.0, -1.4),
        ]),
        hermite_loop_x([
            (0.00,  0.0,  0.8),
            (1.42, -1.4,  0.0),
            (3.16,  1.4,  0.0),
            (3.90,  0.0,  0.8),
        ]),
    )

    # 2. attack (0.93s, contact @0.38s) — compact motion peak (-52 vs V2 -72!)
    #    Middle face ring (row_1) drives slightly ahead while crown (row_0) & jaw (row_2) trail with stone inertia!
    out["attack"] = _clip_dict(
        bez_translate([
            (0.00,   0.0, 0.0, EASE_OUT),
            (0.18,  16.5, 0.0, EASE_IO),
            (0.24,  19.0, 0.0, EASE_WHIP),
            (0.38, -52.0, 0.0, EASE_HOLD),   # compact contact @0.38s (-21.3px on screen)
            (0.415,-51.2, 0.0, EASE_IN),     # ~2-frame hitstop bite
            (0.56, -16.0, 0.0, EASE_OUT),
            (0.70,   7.5, 0.0, EASE_IO),     # heavy stone rebound overshoot
            (0.82,  -2.2, 0.0, EASE_SOFT),
            (0.93,   0.0, 0.0, None),
        ]),
        # row_0 (top crown): drags back on launch, settles past slightly on impact check
        bez_translate_x([
            (0.00,   0.0, EASE_IO),
            (0.20,  -4.5, EASE_IO),
            (0.34,  10.5, EASE_OUT),
            (0.40,   7.5, EASE_IN),
            (0.49,  -4.5, EASE_IO),
            (0.68,  -3.2, EASE_IO),
            (0.81,   1.6, EASE_SOFT),
            (0.93,   0.0, None),
        ]),
        # row_1 (middle face band): punches forward FIRST into @0.38s contact!
        bez_translate_x([
            (0.00,   0.0, EASE_OUT),
            (0.22,   6.0, EASE_WHIP),
            (0.36, -11.0, EASE_HOLD),
            (0.415, -9.0, EASE_OUT),
            (0.57,   5.2, EASE_IO),
            (0.72,  -2.6, EASE_SOFT),
            (0.93,   0.0, None),
        ]),
        # row_2 (lower jaw band): anchored lag trailing slightly less than crown
        bez_translate_x([
            (0.00,   0.0, EASE_IO),
            (0.21,  -3.2, EASE_IO),
            (0.35,   8.0, EASE_OUT),
            (0.42,   5.5, EASE_IN),
            (0.52,  -3.6, EASE_IO),
            (0.71,  -2.2, EASE_SOFT),
            (0.93,   0.0, None),
        ]),
    )

    # 3. cast (1.15s, trigger @0.50s) — trembling opposing ring build-up -> commanding rebuke thrust
    out["cast"] = _clip_dict(
        bez_translate([
            (0.00,   0.0, 0.0, EASE_IO),
            (0.18,  12.0, 0.0, EASE_IO),
            (0.25,  15.0, 0.0, EASE_IO),
            (0.30,  12.5, 0.0, EASE_IO),
            (0.35,  15.5, 0.0, EASE_WHIP),
            (0.50, -23.0, 0.0, EASE_HOLD),   # rebuke peak @0.50s
            (0.58, -21.2, 0.0, EASE_IO),
            (0.78,   5.5, 0.0, EASE_IO),
            (0.96,  -1.8, 0.0, EASE_SOFT),
            (1.15,   0.0, 0.0, None),
        ]),
        bez_translate_x([
            (0.00,  0.0, EASE_IO), (0.20,  5.5, EASE_IO), (0.28, -5.0, EASE_IO),
            (0.36,  6.5, EASE_WHIP), (0.50,  6.0, EASE_HOLD), (0.60, -3.5, EASE_IO),
            (0.84,  1.8, EASE_SOFT), (1.15,  0.0, None),
        ]),
        bez_translate_x([
            (0.00,  0.0, EASE_IO), (0.20, -6.0, EASE_IO), (0.28,  5.8, EASE_IO),
            (0.36, -6.5, EASE_WHIP), (0.50, -8.5, EASE_HOLD), (0.62,  3.8, EASE_IO),
            (0.86, -1.8, EASE_SOFT), (1.15,  0.0, None),
        ]),
        bez_translate_x([
            (0.00,  0.0, EASE_IO), (0.20,  4.2, EASE_IO), (0.28, -3.8, EASE_IO),
            (0.36,  5.0, EASE_WHIP), (0.50,  4.8, EASE_HOLD), (0.62, -2.5, EASE_IO),
            (0.88,  1.2, EASE_SOFT), (1.15,  0.0, None),
        ]),
    )

    # 4. seal (1.10s, trigger @0.42s) — braced anchor-lock with crisp opposing masonry bolt shudder
    out["seal"] = _clip_dict(
        bez_translate([
            (0.00,   0.0, 0.0, EASE_OUT),
            (0.16,  12.0, 0.0, EASE_IO),
            (0.24,  14.5, 0.0, EASE_WHIP),
            (0.42, -13.0, 0.0, EASE_OUT),    # lock-in peak @0.42s
            (0.47,  -8.8, 0.0, EASE_IO),
            (0.52, -12.2, 0.0, EASE_IO),
            (0.60, -10.0, 0.0, EASE_IO),
            (0.78,   4.0, 0.0, EASE_IO),
            (0.95,  -1.2, 0.0, EASE_SOFT),
            (1.10,   0.0, 0.0, None),
        ]),
        bez_translate_x([
            (0.00,  0.0, EASE_IO), (0.24, -4.5, EASE_WHIP), (0.42,  7.5, EASE_SNAP),
            (0.48, -5.5, EASE_SNAP), (0.55,  4.2, EASE_IO), (0.68, -2.0, EASE_SOFT), (1.10, 0.0, None),
        ]),
        bez_translate_x([
            (0.00,  0.0, EASE_IO), (0.24,  5.0, EASE_WHIP), (0.42, -8.0, EASE_SNAP),
            (0.48,  6.2, EASE_SNAP), (0.55, -4.5, EASE_IO), (0.68,  2.2, EASE_SOFT), (1.10, 0.0, None),
        ]),
        bez_translate_x([
            (0.00,  0.0, EASE_IO), (0.24, -3.5, EASE_WHIP), (0.42,  6.0, EASE_SNAP),
            (0.48, -4.4, EASE_SNAP), (0.55,  3.2, EASE_IO), (0.68, -1.6, EASE_SOFT), (1.10, 0.0, None),
        ]),
    )

    # 5. rattle (1.12s, twin hits @0.34s & @0.62s) — twin compact hammers + fierce opposing stone-ring rattle
    out["rattle"] = _clip_dict(
        bez_translate([
            (0.00,   0.0,  0.0, EASE_OUT),
            (0.15,  14.5,  0.0, EASE_IO),
            (0.20,  16.5,  0.0, EASE_WHIP),
            (0.34, -44.0, -1.2, EASE_HOLD),  # hit 1 @0.34s
            (0.365,-42.8, -1.0, EASE_OUT),
            (0.45,  17.5,  0.0, EASE_IO),
            (0.485, 13.0,  0.0, EASE_IO),
            (0.52,  19.0,  0.0, EASE_WHIP),
            (0.62, -41.0, -1.5, EASE_HOLD),  # hit 2 @0.62s
            (0.65, -39.5, -1.2, EASE_OUT),
            (0.77,  11.0,  0.0, EASE_IO),
            (0.86,  -6.2,  0.0, EASE_IO),
            (0.95,   3.0,  0.0, EASE_IO),
            (1.03,  -1.1,  0.0, EASE_SOFT),
            (1.12,   0.0,  0.0, None),
        ]),
        bez_translate_x([
            (0.00,  0.0, EASE_IO), (0.20, -4.0, EASE_WHIP), (0.34,  9.5, EASE_OUT),
            (0.47, -8.5, EASE_WHIP), (0.62, 10.5, EASE_OUT), (0.76, -6.2, EASE_IO),
            (0.88,  3.8, EASE_IO), (0.99, -1.8, EASE_SOFT), (1.12,  0.0, None),
        ]),
        bez_translate_x([
            (0.00,  0.0, EASE_IO), (0.20,  4.8, EASE_WHIP), (0.34,-10.5, EASE_OUT),
            (0.47,  9.5, EASE_WHIP), (0.62,-11.5, EASE_OUT), (0.76,  7.0, EASE_IO),
            (0.88, -4.2, EASE_IO), (0.99,  2.0, EASE_SOFT), (1.12,  0.0, None),
        ]),
        bez_translate_x([
            (0.00,  0.0, EASE_IO), (0.20, -3.2, EASE_WHIP), (0.34,  7.5, EASE_OUT),
            (0.47, -6.5, EASE_WHIP), (0.62,  8.0, EASE_OUT), (0.76, -4.8, EASE_IO),
            (0.88,  2.8, EASE_IO), (0.99, -1.3, EASE_SOFT), (1.12,  0.0, None),
        ]),
    )

    # 6. hurt (0.37s, peak @0.075s) — sharp blow catches middle ring first while crown/jaw shear forward
    out["hurt"] = _clip_dict(
        bez_translate([
            (0.00,   0.0,  0.0, EASE_SNAP),
            (0.075, 25.0, -1.4, EASE_HOLD),
            (0.105, 22.5, -0.8, EASE_OUT),
            (0.17,  -9.5,  0.0, EASE_IO),
            (0.235,  4.8,  0.0, EASE_IO),
            (0.30,  -1.8,  0.0, EASE_SOFT),
            (0.37,   0.0,  0.0, None),
        ]),
        bez_translate_x([
            (0.00,  0.0, EASE_SNAP), (0.075, -8.5, EASE_OUT), (0.16,  5.5, EASE_IO),
            (0.25, -2.6, EASE_SOFT), (0.37,  0.0, None),
        ]),
        bez_translate_x([
            (0.00,  0.0, EASE_SNAP), (0.075, 11.0, EASE_OUT), (0.16, -6.8, EASE_IO),
            (0.25,  3.2, EASE_SOFT), (0.37,  0.0, None),
        ]),
        bez_translate_x([
            (0.00,  0.0, EASE_SNAP), (0.075, -6.5, EASE_OUT), (0.16,  4.0, EASE_IO),
            (0.25, -1.8, EASE_SOFT), (0.37,  0.0, None),
        ]),
    )

    # 7. stunned_loop (1.10s, C1-closed loop) — dizzy unaligned masonry sway
    out["stunned_loop"] = _clip_dict(
        hermite_loop_x([
            (0.00, -7.0,   0.0),
            (0.24, -1.1,  15.0),
            (0.38,  1.1,  20.5),
            (0.55,  7.2,   0.0),
            (0.78,  1.6, -16.0),
            (0.92, -1.3, -20.5),
            (1.10, -7.0,   0.0),
        ]),
        hermite_loop_x([
            (0.00,  4.8,   0.0),
            (0.55, -4.8,   0.0),
            (1.10,  4.8,   0.0),
        ]),
        hermite_loop_x([
            (0.00, -4.2,   0.0),
            (0.55,  4.2,   0.0),
            (1.10, -4.2,   0.0),
        ]),
        hermite_loop_x([
            (0.00,  2.8,   0.0),
            (0.55, -2.8,   0.0),
            (1.10,  2.8,   0.0),
        ]),
    )

    # 8. recover (0.38s, settle @0.35s) — crisp re-alignment snap from exact stunned_loop(0)
    out["recover"] = _clip_dict(
        bez_translate([
            (0.00,  -7.0, 0.0, EASE_OUT),
            (0.09,  -9.8, 0.0, EASE_WHIP),
            (0.21,   6.2, 0.0, EASE_IO),
            (0.30,  -1.8, 0.0, EASE_SOFT),
            (0.35,   0.3, 0.0, EASE_SOFT),
            (0.38,   0.0, 0.0, None),
        ]),
        bez_translate_x([(0.00,  4.8, EASE_WHIP), (0.19, -3.5, EASE_IO), (0.31,  1.1, EASE_SOFT), (0.38, 0.0, None)]),
        bez_translate_x([(0.00, -4.2, EASE_WHIP), (0.19,  3.2, EASE_IO), (0.31, -1.0, EASE_SOFT), (0.38, 0.0, None)]),
        bez_translate_x([(0.00,  2.8, EASE_WHIP), (0.19, -2.0, EASE_IO), (0.31,  0.7, EASE_SOFT), (0.38, 0.0, None)]),
    )

    # 9. fall (0.66s, 1-level landing ~0.32s) — slam impact + bottom-to-top masonry shear settle
    out["fall"] = _clip_dict(
        bez_translate([
            (0.00,   0.0,  0.0, EASE_HOLD),
            (0.28,   0.0,  0.0, EASE_IN),
            (0.31,   2.2,  0.0, EASE_SNAP),
            (0.36, -14.5, -2.2, EASE_OUT),   # landing slam + downward micro-thud (zero lift gap!)
            (0.41, -15.8, -1.8, EASE_IO),
            (0.48,   9.5,  0.0, EASE_IO),
            (0.54,  -5.4, -0.7, EASE_IO),
            (0.60,   2.2,  0.0, EASE_SOFT),
            (0.66,   0.0,  0.0, None),
        ]),
        bez_translate_x([
            (0.00, 0.0, EASE_HOLD), (0.30, 0.0, EASE_SNAP), (0.37, -10.5, EASE_OUT),
            (0.48, 7.2, EASE_IO), (0.57, -3.0, EASE_SOFT), (0.66, 0.0, None),
        ]),
        bez_translate_x([
            (0.00, 0.0, EASE_HOLD), (0.30, 0.0, EASE_SNAP), (0.36,   7.5, EASE_OUT),
            (0.47, -5.2, EASE_IO), (0.56,  2.2, EASE_SOFT), (0.66, 0.0, None),
        ]),
        bez_translate_x([
            (0.00, 0.0, EASE_HOLD), (0.30, 0.0, EASE_SNAP), (0.35,  -5.5, EASE_OUT),
            (0.46,  3.8, EASE_IO), (0.55, -1.6, EASE_SOFT), (0.66, 0.0, None),
        ]),
    )

    # 10. summon (0.70s) — heavy stone entry slide + locking rings
    out["summon"] = _clip_dict(
        bez_translate([
            (0.00,   0.0, 0.0, EASE_OUT),
            (0.16,   7.0, 0.0, EASE_WHIP),
            (0.40, -11.5, 0.0, EASE_IO),
            (0.56,   3.4, 0.0, EASE_SOFT),
            (0.70,   0.0, 0.0, None),
        ]),
        bez_translate_x([(0.00, 0.0, EASE_IO), (0.24,  5.5, EASE_IO), (0.44, -4.5, EASE_IO), (0.59,  1.8, EASE_SOFT), (0.70, 0.0, None)]),
        bez_translate_x([(0.00, 0.0, EASE_IO), (0.24, -6.0, EASE_IO), (0.42,  4.8, EASE_IO), (0.58, -1.9, EASE_SOFT), (0.70, 0.0, None)]),
        bez_translate_x([(0.00, 0.0, EASE_IO), (0.24,  4.0, EASE_IO), (0.45, -3.2, EASE_IO), (0.60,  1.2, EASE_SOFT), (0.70, 0.0, None)]),
    )

    # 11. revive (0.66s) — grinding stone re-seating rumble
    out["revive"] = _clip_dict(
        bez_translate([
            (0.00,  0.0, 0.0, EASE_IO),
            (0.14, -6.8, 0.0, EASE_IO),
            (0.30,  9.2, 0.0, EASE_IO),
            (0.43, -4.0, 0.0, EASE_IO),
            (0.55,  1.8, 0.0, EASE_SOFT),
            (0.66,  0.0, 0.0, None),
        ]),
        bez_translate_x([(0.00, 0.0, EASE_SNAP), (0.14,  8.5, EASE_IO), (0.29, -6.5, EASE_IO), (0.45,  3.2, EASE_SOFT), (0.66, 0.0, None)]),
        bez_translate_x([(0.00, 0.0, EASE_SNAP), (0.14, -9.5, EASE_IO), (0.29,  7.5, EASE_IO), (0.45, -3.6, EASE_SOFT), (0.66, 0.0, None)]),
        bez_translate_x([(0.00, 0.0, EASE_SNAP), (0.14,  6.5, EASE_IO), (0.29, -4.8, EASE_IO), (0.45,  2.4, EASE_SOFT), (0.66, 0.0, None)]),
    )

    # 12. power_up (0.80s, peak @0.35s) — resonant charge tremor -> forward stone pulse
    out["power_up"] = _clip_dict(
        bez_translate([
            (0.00,   0.0, 0.0, EASE_OUT),
            (0.12,   8.0, 0.0, EASE_IO),
            (0.18,  11.5, 0.0, EASE_IO),
            (0.23,   8.5, 0.0, EASE_WHIP),
            (0.35, -16.5, 0.0, EASE_HOLD),
            (0.43, -14.8, 0.0, EASE_IO),
            (0.58,   4.8, 0.0, EASE_IO),
            (0.70,  -1.6, 0.0, EASE_SOFT),
            (0.80,   0.0, 0.0, None),
        ]),
        bez_translate_x([
            (0.00, 0.0, EASE_IO), (0.14,  6.0, EASE_IO), (0.22, -5.5, EASE_WHIP),
            (0.35, 6.2, EASE_HOLD), (0.49, -3.5, EASE_IO), (0.66,  1.6, EASE_SOFT), (0.80, 0.0, None),
        ]),
        bez_translate_x([
            (0.00, 0.0, EASE_IO), (0.14, -6.5, EASE_IO), (0.22,  6.2, EASE_WHIP),
            (0.35,-8.0, EASE_HOLD), (0.49,  4.0, EASE_IO), (0.66, -1.8, EASE_SOFT), (0.80, 0.0, None),
        ]),
        bez_translate_x([
            (0.00, 0.0, EASE_IO), (0.14,  4.5, EASE_IO), (0.22, -4.2, EASE_WHIP),
            (0.35, 4.8, EASE_HOLD), (0.49, -2.6, EASE_IO), (0.66,  1.2, EASE_SOFT), (0.80, 0.0, None),
        ]),
    )

    # 13. die (1.08s) — bespoke seismic fissure grind + stepped shatter + bouncing parabolic chips!
    out["die"] = build_die_animation()
    return out


def _clip_dur(ad: dict) -> float:
    mx = 0.0
    for tracks in ad.get("bones", {}).values():
        for ks in tracks.values():
            if ks:
                mx = max(mx, float(ks[-1].get("time", 0.0)))
    for tracks in ad.get("slots", {}).values():
        for ks in tracks.values():
            if ks:
                mx = max(mx, float(ks[-1].get("time", 0.0)))
    return mx


def _check_track(clip: str, bone: str, kind: str, ks: list[dict], expected_len: int) -> None:
    prev_t = -1.0
    for i, k in enumerate(ks):
        t = float(k.get("time", 0.0))
        assert math.isfinite(t), f"{clip}/{bone}.{kind}[{i}]: non-finite time"
        assert t > prev_t, f"{clip}/{bone}.{kind}[{i}]: non-monotonic time {prev_t} -> {t}"
        for fld in ("x", "y", "value"):
            if fld in k:
                assert math.isfinite(float(k[fld])), f"{clip}/{bone}.{kind}[{i}].{fld}: non-finite"
        if i < len(ks) - 1:
            c = k.get("curve")
            if c is not None and c != "stepped":
                assert isinstance(c, list) and len(c) == expected_len, (
                    f"{clip}/{bone}.{kind}[{i}]: expected curve len {expected_len}, got {c}"
                )
                assert all(math.isfinite(float(v)) for v in c), f"{clip}/{bone}.{kind}[{i}]: non-finite curve"
                t_next = float(ks[i + 1].get("time", 0.0))
                for ci in range(0, expected_len, 2):
                    assert t - 1e-5 <= float(c[ci]) <= t_next + 1e-5, (
                        f"{clip}/{bone}.{kind}[{i}]: curve cx={c[ci]} outside [{t}, {t_next}]"
                    )
        prev_t = t


def validate_all(base: dict, updated: dict) -> None:
    for sec in ("skeleton", "bones", "slots", "skins", "events"):
        assert base.get(sec) == updated.get(sec), f"Section '{sec}' altered!"
    assert set(base["animations"]) == set(updated["animations"]), "Animation set mismatch!"

    for clip in PRESERVED_CLIPS:
        b_raw = json.dumps(base["animations"][clip], separators=(",", ":"), sort_keys=True)
        u_raw = json.dumps(updated["animations"][clip], separators=(",", ":"), sort_keys=True)
        assert b_raw == u_raw, f"Preserved clip '{clip}' byte-parity broken!"
        # Confirm zero bone overlap between Track 1 and our Track 0 bones
        r_bones = set(updated["animations"][clip].get("bones", {}).keys())
        overlap = r_bones & {"motion", "stone", *RING_BONES, *CHIP_BONES}
        assert not overlap, f"Track 1 '{clip}' overlaps Track 0 bones: {overlap}"

    for name, ad in updated["animations"].items():
        if name in PRESERVED_CLIPS:
            continue
        b_dur = _clip_dur(base["animations"][name])
        u_dur = _clip_dur(ad)
        assert abs(b_dur - u_dur) < 1e-5, f"{name}: duration mismatch {u_dur} != {b_dur}"
        assert ad.get("events") == base["animations"][name].get("events"), f"{name}: events altered!"

        if name == "die":
            expected_bones = {"motion", "stone", *RING_BONES, *CHIP_BONES}
            assert set(ad["bones"].keys()) == expected_bones, f"die: unexpected bones {set(ad['bones'])}"
            for bn in ("stone", *RING_BONES):
                sk = ad["bones"][bn]["scale"]
                assert sk[0].get("curve") == "stepped", f"die/{bn}: expected stepped scale swap!"
                assert float(sk[1]["time"]) == 0.19 and sk[1]["x"] == 0 and sk[1]["y"] == 0, f"die/{bn}: bad swap key"
                _check_track("die", bn, "scale", sk, 8)
                _check_track("die", bn, "translate", ad["bones"][bn]["translate"], 8)
            _check_track("die", "motion", "translate", ad["bones"]["motion"]["translate"], 8)
            for cb in CHIP_BONES:
                _check_track("die", cb, "translate", ad["bones"][cb]["translate"], 8)
                _check_track("die", cb, "rotate", ad["bones"][cb]["rotate"], 4)
                if "scale" in ad["bones"][cb]:
                    _check_track("die", cb, "scale", ad["bones"][cb]["scale"], 8)
                rk = ad["slots"][cb]["rgba"]
                assert rk[0]["color"] == "ffffff00" and rk[2]["time"] == 0.19 and rk[2]["color"] == "ffffffff"
            continue

        assert set(ad["bones"].keys()) == {"motion", *RING_BONES}, f"{name}: unexpected bone tracks"
        for bn, tracks in ad["bones"].items():
            assert set(tracks.keys()) == {"translate"}, f"{name}/{bn}: unexpected channels"
            ks = tracks["translate"]
            _check_track(name, bn, "translate", ks, 8)
            for i, k in enumerate(ks):
                y = float(k.get("y", 0.0))
                if bn == "motion":
                    assert -2.5 <= y <= 1e-6, f"{name}/motion[{i}]: y={y} violates [-2.5, 0] seam rule!"
                    if name in ("idle_loop", "stunned_loop"):
                        assert abs(y) < 1e-6, f"{name}: loop must keep y=0!"
                else:
                    assert abs(y) < 1e-6, f"{name}/{bn}[{i}]: ring must keep y=0 (zero vertical gap)!"
                if i < len(ks) - 1:
                    c = k.get("curve")
                    assert isinstance(c, list) and len(c) == 8, f"{name}/{bn}[{i}]: expected 8-float Bezier"
            if name.endswith("_loop"):
                x0, x1 = float(ks[0].get("x", 0.0)), float(ks[-1].get("x", 0.0))
                assert abs(x0 - x1) < 1e-5, f"{name}/{bn}: unclosed loop {x0} != {x1}"
                # Verify C1 slope parity across seam: (cy1 - x0)/(cx1 - t0) == (x1 - cy2_last)/(t1 - cx2_last)
                c0 = ks[0]["curve"]
                c_last = ks[-2]["curve"]
                t0 = float(ks[0].get("time", 0.0))
                t_end = float(ks[-1].get("time", 0.0))
                m_start = (c0[1] - x0) / (c0[0] - t0)
                m_end = (x1 - c_last[3]) / (t_end - c_last[2])
                assert abs(m_start - m_end) < 1e-2, f"{name}/{bn}: C1 slope mismatch {m_start:.3f} vs {m_end:.3f}"


def main() -> None:
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--baseline", type=Path, default=DEFAULT_TARGET)
    p.add_argument("--out", type=Path, default=DEFAULT_TARGET)
    args = p.parse_args()

    base = json.loads(args.baseline.read_text(encoding="utf-8"))
    updated = json.loads(json.dumps(base))
    anims = build_track0_animations()
    for name, clip in anims.items():
        updated["animations"][name] = clip

    validate_all(base, updated)
    raw = json.dumps(updated, separators=(",", ":"))
    args.out.write_text(raw, encoding="utf-8")
    t0_keys = sum(
        len(v["bones"][b]["translate"])
        for k, v in anims.items() if k != "die"
        for b in ("motion", *RING_BONES)
    )
    print(f"OK human_face_column -> {args.out} ({len(raw):,} bytes, 12 Track 0 clips [{t0_keys} Bezier keys] + bespoke die)")
    print(f"   Preserved byte-identical: {', '.join(PRESERVED_CLIPS)}")


if __name__ == "__main__":
    main()
