"""Surgical Spine 4.2 cubic Bezier upgrade for human_face_column Track 0 (`motion`) clips.

Strictly preserves:
  - `skeleton`, `bones`, `slots`, `skins` (100% untouched)
  - `rotate_cw`, `rotate_ccw` (Track 1 baked 3D cylinder turns, byte-identical)
  - `die` (stone chip shatter animation, byte-identical)
  - Exact clip durations and combat hit timestamps from ThingsHumanFaceColumn.cs:
      attack   0.93s (contact 0.38s)
      cast     1.15s (trigger 0.50s)
      seal     1.10s (trigger 0.42s)
      rattle   1.12s (contacts 0.34s, 0.62s)
      recover  0.38s (settle 0.35s)
      fall     0.66s (1-level drop landing ~0.32s)
  - Stacking seam discipline (scene scale is (0.41, 1.04)):
      NO rotation on `motion` (avoids lifting edges of stacked 404px discs),
      NO positive `y` lift gaps (y=0 on idle_loop and ordinary clips; only tiny
      downward micro-settle y in [-2.2, 0] on fall/rattle/hurt impacts).
"""
from __future__ import annotations

import argparse
import json
import math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DEFAULT_TARGET = ROOT / "STS2_Things" / "animations" / "monsters" / "human_face_column" / "human_face_column.spjson"

PRESERVED_CLIPS = ("rotate_cw", "rotate_ccw", "die")

# Presets for normalized cubic Bezier timing (fx1, fy1, fx2, fy2) in [0, 1]
EASE_IO = (0.42, 0.00, 0.58, 1.00)     # smooth symmetric ease-in-out
EASE_OUT = (0.16, 0.88, 0.38, 1.00)    # fast impulse decelerating to rest
EASE_SNAP = (0.10, 0.94, 0.28, 1.00)   # crisp stone hit/knockback impulse
EASE_IN = (0.58, 0.00, 0.88, 0.35)     # gathering weight accelerating into impact
EASE_WHIP = (0.68, 0.00, 0.22, 1.00)   # explosive launch from coil into slam
EASE_HOLD = (0.33, 0.33, 0.67, 0.67)   # steady near-flat hit-stop / brace
EASE_SOFT = (0.36, 0.06, 0.64, 0.94)   # gentle living stone drift


def _r(v: float) -> float | int:
    rv = round(float(v), 4)
    if abs(rv) < 1e-6:
        return 0
    if abs(rv - round(rv)) < 1e-6:
        return int(round(rv))
    return rv


def bez_translate(samples: list[tuple[float, float, float, tuple[float, float, float, float] | None]]) -> list[dict]:
    """Build a Spine 4.2 dual-channel `translate` keyframe list with absolute Bezier curves.

    Each tuple is (time, x, y, preset_to_next) where preset_to_next is
    (fx1, fy1, fx2, fy2) in [0, 1] normalized segment coordinates (None on final key).
    Spine 4.2 `translate` requires 8 floats: [cx1x, cy1x, cx2x, cy2x, cx1y, cy1y, cx2y, cy2y].
    """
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


def hermite_loop_x(points: list[tuple[float, float, float]]) -> list[dict]:
    """Build a C1-continuous Spine 4.2 `translate` loop track with explicit dx/dt slopes (y=0)."""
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


def build_track0_animations() -> dict[str, dict]:
    """Return the 12 polished Track 0 `motion` animations."""
    clips: dict[str, list[dict]] = {}

    # 1. idle_loop (3.90s, loop) — subtle heavy living stone micro-shift (±3.6 Spine = ±1.48px screen, y=0)
    clips["idle_loop"] = hermite_loop_x([
        (0.00,  0.0,  0.0),
        (0.98, -3.6,  0.0),
        (1.85,  0.6,  3.2),
        (2.85,  3.4,  0.0),
        (3.90,  0.0,  0.0),
    ])

    # 2. attack (0.93s, contact @0.38s) — heavy stone pull-back -> explosive slam -> 2-frame hitstop -> damped rebound
    clips["attack"] = bez_translate([
        (0.00,   0.0, 0.0, EASE_OUT),
        (0.18,  21.0, 0.0, EASE_IO),
        (0.24,  24.0, 0.0, EASE_WHIP),
        (0.38, -72.0, 0.0, EASE_HOLD),   # contact @0.38s (-29.5px on screen)
        (0.415,-71.0, 0.0, EASE_IN),     # ~2-frame hitstop bite
        (0.56, -22.0, 0.0, EASE_OUT),
        (0.70,   9.5, 0.0, EASE_IO),     # heavy stone rebound overshoot
        (0.82,  -2.6, 0.0, EASE_SOFT),   # settling micro-check
        (0.93,   0.0, 0.0, None),
    ])

    # 3. cast (1.15s, trigger @0.50s) — trembling build-up -> deliberate commanding rebuke thrust
    clips["cast"] = bez_translate([
        (0.00,   0.0, 0.0, EASE_IO),
        (0.18,  14.0, 0.0, EASE_IO),
        (0.25,  17.5, 0.0, EASE_IO),
        (0.30,  14.5, 0.0, EASE_IO),     # resonant dread tremor
        (0.35,  18.0, 0.0, EASE_WHIP),
        (0.50, -26.0, 0.0, EASE_HOLD),   # rebuke peak @0.50s
        (0.58, -24.0, 0.0, EASE_IO),
        (0.78,   6.5, 0.0, EASE_IO),
        (0.96,  -2.0, 0.0, EASE_SOFT),
        (1.15,   0.0, 0.0, None),
    ])

    # 4. seal (1.10s, trigger @0.42s) — distinct braced anchor-lock with crisp guard shudder
    clips["seal"] = bez_translate([
        (0.00,   0.0, 0.0, EASE_OUT),
        (0.16,  14.0, 0.0, EASE_IO),
        (0.24,  16.5, 0.0, EASE_WHIP),
        (0.42, -14.0, 0.0, EASE_OUT),    # lock-in peak @0.42s
        (0.47,  -9.5, 0.0, EASE_IO),     # grinding stone bolt shudder
        (0.52, -13.5, 0.0, EASE_IO),
        (0.60, -11.0, 0.0, EASE_IO),
        (0.78,   4.5, 0.0, EASE_IO),
        (0.95,  -1.4, 0.0, EASE_SOFT),
        (1.10,   0.0, 0.0, None),
    ])

    # 5. rattle (1.12s, twin hits @0.34s & @0.62s) — twin forward hammers + stone shudder between hits
    clips["rattle"] = bez_translate([
        (0.00,   0.0,  0.0, EASE_OUT),
        (0.15,  17.0,  0.0, EASE_IO),
        (0.20,  19.5,  0.0, EASE_WHIP),
        (0.34, -54.0, -1.2, EASE_HOLD),  # hit 1 @0.34s (tiny downward press, zero gap!)
        (0.365,-52.5, -1.0, EASE_OUT),
        (0.45,  22.0,  0.0, EASE_IO),    # snappy recoil + high-freq shudder
        (0.485, 16.5,  0.0, EASE_IO),
        (0.52,  24.0,  0.0, EASE_WHIP),
        (0.62, -50.0, -1.5, EASE_HOLD),  # hit 2 @0.62s
        (0.65, -48.5, -1.2, EASE_OUT),
        (0.77,  13.0,  0.0, EASE_IO),    # damped rattling ring-out
        (0.86,  -7.5,  0.0, EASE_IO),
        (0.95,   3.6,  0.0, EASE_IO),
        (1.03,  -1.3,  0.0, EASE_SOFT),
        (1.12,   0.0,  0.0, None),
    ])

    # 6. hurt (0.37s, peak @0.075s) — sharp knockback impulse + damped stone ring-out
    clips["hurt"] = bez_translate([
        (0.00,   0.0,  0.0, EASE_SNAP),
        (0.075, 28.0, -1.4, EASE_HOLD),
        (0.105, 25.0, -0.8, EASE_OUT),
        (0.17, -11.0,  0.0, EASE_IO),
        (0.235,  5.5,  0.0, EASE_IO),
        (0.30,  -2.0,  0.0, EASE_SOFT),
        (0.37,   0.0,  0.0, None),
    ])

    # 7. stunned_loop (1.10s, loop) — organic dizzy horizontal sway + subtle mid-swing hesitation
    clips["stunned_loop"] = hermite_loop_x([
        (0.00, -7.5,  0.0),
        (0.24, -1.2, 16.0),
        (0.38,  1.2, 22.0),
        (0.55,  7.8,  0.0),
        (0.78,  1.8,-17.0),
        (0.92, -1.4,-22.0),
        (1.10, -7.5,  0.0),
    ])

    # 8. recover (0.38s, settle @0.35s) — crisp snap upright out of stunned_loop (-7.5 -> 0)
    clips["recover"] = bez_translate([
        (0.00,  -7.5, 0.0, EASE_OUT),
        (0.09, -10.5, 0.0, EASE_WHIP),
        (0.21,   6.8, 0.0, EASE_IO),
        (0.30,  -1.9, 0.0, EASE_SOFT),
        (0.35,   0.3, 0.0, EASE_SOFT),
        (0.38,   0.0, 0.0, None),
    ])

    # 9. fall (0.66s, 1-level landing ~0.32s) — slam impact overshoot + heavy thud settling rattle
    clips["fall"] = bez_translate([
        (0.00,   0.0,  0.0, EASE_HOLD),
        (0.28,   0.0,  0.0, EASE_IN),
        (0.31,   2.5,  0.0, EASE_SNAP),
        (0.36, -16.5, -2.2, EASE_OUT),   # landing slam + downward micro-thud (zero lift gap!)
        (0.41, -18.0, -1.8, EASE_IO),
        (0.48,  11.0,  0.0, EASE_IO),
        (0.54,  -6.2, -0.7, EASE_IO),
        (0.60,   2.6,  0.0, EASE_SOFT),
        (0.66,   0.0,  0.0, None),
    ])

    # 10. summon (0.70s) — heavy stone entry slide & damped lock
    clips["summon"] = bez_translate([
        (0.00,   0.0, 0.0, EASE_OUT),
        (0.16,   7.5, 0.0, EASE_WHIP),
        (0.40, -13.0, 0.0, EASE_IO),
        (0.56,   3.8, 0.0, EASE_SOFT),
        (0.70,   0.0, 0.0, None),
    ])

    # 11. revive (0.66s) — grinding stone re-seating rumble
    clips["revive"] = bez_translate([
        (0.00,   0.0, 0.0, EASE_IO),
        (0.14,  -7.5, 0.0, EASE_IO),
        (0.30,  10.5, 0.0, EASE_IO),
        (0.43,  -4.6, 0.0, EASE_IO),
        (0.55,   2.0, 0.0, EASE_SOFT),
        (0.66,   0.0, 0.0, None),
    ])

    # 12. power_up (0.80s, peak @0.35s) — resonant charge tremor -> forward stone pulse
    clips["power_up"] = bez_translate([
        (0.00,   0.0, 0.0, EASE_OUT),
        (0.12,   9.0, 0.0, EASE_IO),
        (0.18,  13.0, 0.0, EASE_IO),
        (0.23,   9.8, 0.0, EASE_WHIP),
        (0.35, -18.5, 0.0, EASE_HOLD),
        (0.43, -16.5, 0.0, EASE_IO),
        (0.58,   5.5, 0.0, EASE_IO),
        (0.70,  -1.8, 0.0, EASE_SOFT),
        (0.80,   0.0, 0.0, None),
    ])

    return {name: {"bones": {"motion": {"translate": ks}}} for name, ks in clips.items()}


def validate_track0(base: dict, updated: dict) -> None:
    for sec in ("skeleton", "bones", "slots", "skins"):
        assert base.get(sec) == updated.get(sec), f"Section '{sec}' altered!"
    assert base.get("events") == updated.get("events"), "Top-level events altered!"
    assert set(base["animations"]) == set(updated["animations"]), "Animation set mismatch!"

    for clip in PRESERVED_CLIPS:
        b_raw = json.dumps(base["animations"][clip], separators=(",", ":"), sort_keys=True)
        u_raw = json.dumps(updated["animations"][clip], separators=(",", ":"), sort_keys=True)
        assert b_raw == u_raw, f"Preserved clip '{clip}' byte-parity broken!"

    for name, ad in updated["animations"].items():
        if name in PRESERVED_CLIPS:
            continue
        b_ks = base["animations"][name]["bones"]["motion"]["translate"]
        u_ks = ad["bones"]["motion"]["translate"]
        b_dur = float(b_ks[-1].get("time", 0.0))
        u_dur = float(u_ks[-1].get("time", 0.0))
        assert abs(b_dur - u_dur) < 1e-6, f"{name}: duration mismatch {u_dur} != {b_dur}"
        assert set(ad["bones"].keys()) == {"motion"}, f"{name}: unexpected bone tracks"
        assert set(ad["bones"]["motion"].keys()) == {"translate"}, f"{name}: unexpected motion channels"

        prev_t = -1.0
        for i, k in enumerate(u_ks):
            t = float(k.get("time", 0.0))
            x = float(k.get("x", 0.0))
            y = float(k.get("y", 0.0))
            assert math.isfinite(t) and math.isfinite(x) and math.isfinite(y), f"{name}[{i}]: non-finite"
            assert t > prev_t, f"{name}[{i}]: non-monotonic time {prev_t} -> {t}"
            assert y <= 1e-6 and y >= -2.5, f"{name}[{i}]: y={y} violates downward-only [-2.5, 0] seam rule!"
            if name in ("idle_loop", "stunned_loop"):
                assert abs(y) < 1e-6, f"{name}: loop must keep y=0!"
            if i < len(u_ks) - 1:
                c = k.get("curve")
                assert isinstance(c, list) and len(c) == 8, f"{name}[{i}]: expected 8-float Bezier curve"
                assert all(math.isfinite(float(v)) for v in c), f"{name}[{i}]: non-finite curve"
                t_next = float(u_ks[i + 1].get("time", 0.0))
                assert t - 1e-6 <= c[0] <= t_next + 1e-6 and t - 1e-6 <= c[2] <= t_next + 1e-6
                assert t - 1e-6 <= c[4] <= t_next + 1e-6 and t - 1e-6 <= c[6] <= t_next + 1e-6
            prev_t = t

        if name.endswith("_loop"):
            x0, y0 = float(u_ks[0].get("x", 0.0)), float(u_ks[0].get("y", 0.0))
            x1, y1 = float(u_ks[-1].get("x", 0.0)), float(u_ks[-1].get("y", 0.0))
            assert abs(x0 - x1) < 1e-5 and abs(y0 - y1) < 1e-5, f"{name}: unclosed loop ({x0},{y0}) != ({x1},{y1})"


def main() -> None:
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--baseline", type=Path, default=DEFAULT_TARGET)
    p.add_argument("--out", type=Path, default=DEFAULT_TARGET)
    args = p.parse_args()

    base = json.loads(args.baseline.read_text(encoding="utf-8"))
    updated = json.loads(json.dumps(base))
    track0 = build_track0_animations()
    for name, clip in track0.items():
        updated["animations"][name] = clip

    validate_track0(base, updated)
    raw = json.dumps(updated, separators=(",", ":"))
    args.out.write_text(raw, encoding="utf-8")
    total_keys = sum(len(v["bones"]["motion"]["translate"]) for v in track0.values())
    print(f"OK human_face_column -> {args.out} ({len(raw):,} bytes, 12 Track 0 clips, {total_keys} Bezier keys)")
    print(f"   Preserved byte-identical: {', '.join(PRESERVED_CLIPS)}")


if __name__ == "__main__":
    main()
