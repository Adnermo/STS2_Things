"""V2.5 Fluid Overlapping-Action Choreography for ThingsLanternSnuffer (巡夜熄灯吏).

Exact C# & Event Contract (`ThingsLanternSnuffer.cs` + `ThingsSpineMonster.cs`):
  1.  `idle_loop`  (2.40s, loop=True)
  2.  `cast`       (1.45s, loop=False, event `release` @ 0.62s) — 熄灭廊灯 (Snuff Lantern: crane gooseneck high -> snap bell down smothering flame + rising soot smoke + shear snip!)
  3.  `attack`     (1.35s, loop=False, event `hit` @ 0.54s)     — 剪芯重击 (Wick-Shear / Bell Strike: tripod recoil -> 0.11s explosive mantis lunge + scissor snap + leftward slash arc!)
  4.  `dark_swipe` (1.45s, loop=False, events `hit_1` @ 0.44s, `hit_2` @ 0.88s) — 漆黑狂掠 (Blackout Thrash 2-hit: skittering shear slash -> coil -> crushing overhead brass-bell slam!)
  5.  `stun`       (1.40s, loop=False, event `release` @ 0.48s) — 破晓眩晕 (SIGNATURE Sunrise Dazzle: golden dawn starburst in front of face, jerk back, eyes squeezed shut, gooseneck curls giant brass bell right over eyes like a VISOR SHIELD!)
  6.  `defend`     (1.20s, loop=False, event `release` @ 0.52s) — 昼光遮目 (Daylight Squint & Guard: low compact tripod crouch, bell + closed claw angled across soot-glass front, eyes narrowed!)
  7.  `hurt`       (0.55s, loop=False) — Crisp 0.06s mechanical recoil jolt, eyes flash wide, front tripod foot lifts/skids, bell & chains jangle!
  8.  `die`        (1.25s, loop=False) — Splayed tripod knee-drop & rebound -> heavy lantern cage crashes flat onto floor (y >= 0), eyes extinguish, bell & chains clatter flat!
  9.  `summon`     (0.80s, loop=False, COLD_START) — Unfolds spindly tripod legs out of low spider crouch as pale eyes wake open!
  10. `revive`     (0.80s, loop=False, COLD_START) — Pushes lantern cage back upright on iron tripod legs as pale eyes flicker open!

Coordinate & Rotation Signs (Spine Y-up, faces LEFT toward player):
  - `x < 0` LEFT (forward toward player); `x > 0` RIGHT (backward / recoil)
  - `y < 0` DOWN (tripod crouch/squat);   `y > 0` UP (rise — keep <= +2 when mid foot planted!)
  - `body_cage`:      r > 0 CCW leans LEFT/FORWARD; r < 0 CW leans RIGHT/BACKWARD
  - `gooseneck_*`:    r > 0 CCW curls DOWN/FORWARD (toward face visor!); r < 0 CW cranes HIGH UP/BACK!
  - `snuffer_bell`:   r > 0 CCW swings RIGHT (tucks over face!); r < 0 CW flares LEFT/OUTWARD!
  - `arm_shoulder`:   r < 0 CW raises UP-LEFT; r > 0 CCW pulls elbow DOWN-BACK!
  - `arm_elbow`:      r < 0 CW raises forearm HIGH; r > 0 CCW slashes DOWN-LEFT!
  - `claw_upper`:     r < 0 CW opens UP; r > 0 CCW snips DOWN SHUT!
  - `claw_lower`:     r > 0 CCW opens DOWN; r < 0 CW snips UP SHUT!
  - `lantern_*`:      r > 0 CCW swings RIGHT/BACK; r < 0 CW swings LEFT/FORWARD!
  - `banner_*`:       r > 0 CCW streams UP/OUT; r < 0 CW droops DOWN!
"""
from __future__ import annotations

import math
from rigutil import Frame, TAU, clamp, bump, hold, kick, ease, ease_out, ease_in, seg, key

ANIMS = {
    'idle_loop':  (2.40, True),
    'cast':       (1.45, False),
    'attack':     (1.35, False),
    'dark_swipe': (1.45, False),
    'stun':       (1.40, False),
    'defend':     (1.20, False),
    'hurt':       (0.55, False),
    'die':        (1.25, False),
    'summon':     (0.80, False),
    'revive':     (0.80, False),
}

EVENTS = {
    'cast':       [('release', 0.62)],
    'attack':     [('hit', 0.54)],
    'dark_swipe': [('hit_1', 0.44), ('hit_2', 0.88)],
    'stun':       [('release', 0.48)],
    'defend':     [('release', 0.52)],
}

COLD_START = ('summon', 'revive')

# Kinetic propagation lags down the mechanical hierarchy
LAG_BODY    = 0.000
LAG_CAGE    = 0.035
LAG_NECK    = 0.060
LAG_BELL    = 0.105
LAG_ARM     = 0.045
LAG_CLAW    = 0.075
LAG_LANT_IN = 0.085
LAG_LANT_OT = 0.130
LAG_BAN_0   = 0.095
LAG_BAN_1   = 0.155


# ------------------------------------------------------------------
# Shared Helpers
# ------------------------------------------------------------------
def set_slot_rgba(f: Frame, slot: str, r: float = 1.0, g: float = 1.0, b: float = 1.0, a: float = 1.0) -> None:
    f.extra.setdefault('slot_rgba', {})[slot] = (r, g, b, clamp(a))


def hide_all_vfx(f: Frame) -> None:
    set_slot_rgba(f, 'fx_smoke', 1.0, 1.0, 1.0, 0.0)
    set_slot_rgba(f, 'fx_slash', 1.0, 1.0, 1.0, 0.0)
    set_slot_rgba(f, 'fx_dawn_starburst', 1.0, 1.0, 1.0, 0.0)


def squash_stretch(amt: float) -> tuple[float, float]:
    """Subtle volume-preserving elasticity for the wrought-iron housing (±0.042 max)."""
    a = clamp(amt, -0.042, 0.042)
    return (1.0 / (1.0 + a) - 1.0, a)


def lag_w(fn, t: float, lag: float, D: float, fi: float = 0.05, fo: float = 0.12) -> float:
    w = hold(t, 0.0, fi, D - fo, D)
    if w <= 0.0:
        return 0.0
    return fn(t - lag) * w


def lag_end(fn, t: float, lag: float, D: float, fo: float = 0.12) -> float:
    w = 1.0 - ease(seg(t, D - fo, D))
    if w <= 0.0:
        return 0.0
    return fn(t - lag) * w


def set_eyes(f: Frame, dx: float = 0.0, dy: float = 0.0,
             sx: float = 1.0, sy: float = 1.0, alpha: float = 1.0,
             rgb: tuple[float, float, float] = (1.0, 1.0, 1.0)) -> None:
    """Drive both eerie pale-yellow eyes safely inside their dark soot-glass window panes."""
    dx_c = clamp(dx, -6.5, 6.5)
    dy_c = clamp(dy, -5.5, 5.5)
    sx_c = max(0.08, sx)
    sy_c = max(0.08, sy)
    if abs(dx_c) > 1e-4 or abs(dy_c) > 1e-4:
        f.P.add('eyes_group', x=dx_c, y=dy_c)
    f.P.add('eye_left', sx=sx_c - 1.0, sy=sy_c - 1.0)
    f.P.add('eye_right', sx=sx_c - 1.0, sy=sy_c - 1.0)
    set_slot_rgba(f, 'eye_left', rgb[0], rgb[1], rgb[2], alpha)
    set_slot_rgba(f, 'eye_right', rgb[0], rgb[1], rgb[2], alpha)


def set_claw_snip(f: Frame, open_deg: float) -> None:
    """open_deg > 0 opens both brass blades wide; open_deg < 0 (-15.5 max) snips them SHUT!"""
    d = clamp(open_deg, -15.5, 26.0)
    f.P.add('claw_upper', r=-d)
    f.P.add('claw_lower', r=+d)


def apply_fx_smoke(f: Frame, t: float, t_start: float, t_end: float,
                   from_bell: bool = True, scale_mul: float = 1.0,
                   rise_px: float = 115.0, drift_x: float = -34.0,
                   base_offset: tuple[float, float] = (0.0, 0.0), rot_base: float = 0.0) -> None:
    """Billowing charcoal soot/smoke plume with dying ember tail rising smoothly UPWARD!"""
    if t < t_start or t > t_end:
        set_slot_rgba(f, 'fx_smoke', 1.0, 1.0, 1.0, 0.0)
        return
    u = clamp((t - t_start) / max(t_end - t_start, 1e-4))
    a_in = ease_out(seg(u, 0.0, 0.14))
    a_out = 1.0 - ease(seg(u, 0.56, 1.0))
    alpha = clamp(a_in * a_out * 0.94)
    set_slot_rgba(f, 'fx_smoke', 1.0, 1.0, 1.0, alpha)

    sc = (0.36 + 0.86 * ease_out(u)) * scale_mul
    sx = sc * (1.0 + 0.08 * math.sin(u * 9.0)) - 1.0
    sy = sc * (1.0 + 0.06 * math.cos(u * 8.0)) - 1.0
    rot = rot_base + 11.0 * math.sin(u * 5.2) - 8.0 * u
    dx = base_offset[0] + drift_x * ease(u) + 8.0 * math.sin(u * 7.5)
    dy = base_offset[1] + rise_px * ease_out(u)
    if from_bell:
        f.extra['smoke_from_bell_mouth'] = (dx, dy)
        f.P.add('fx_smoke_bone', r=rot, sx=sx, sy=sy)
    else:
        f.P.add('fx_smoke_bone', x=dx, y=dy, r=rot, sx=sx, sy=sy)


def apply_fx_slash(f: Frame, t: float, t_start: float, t_peak: float, t_end: float,
                   dx: float = -55.0, dy: float = -10.0,
                   rot0: float = -22.0, rot1: float = +28.0,
                   scale_x: float = 1.08, scale_y: float = 1.04) -> None:
    """Snappy leftward C-curved soot/silver dry-brush slash sweep!"""
    if t < t_start or t > t_end:
        set_slot_rgba(f, 'fx_slash', 1.0, 1.0, 1.0, 0.0)
        return
    u = clamp((t - t_start) / max(t_end - t_start, 1e-4))
    a_in = ease_out(seg(t, t_start, t_peak))
    a_out = 1.0 - ease(seg(t, t_peak + 0.04, t_end))
    alpha = clamp(a_in * a_out * 0.96)
    set_slot_rgba(f, 'fx_slash', 1.0, 1.0, 1.0, alpha)
    sw = ease_out(u)
    rot = rot0 + (rot1 - rot0) * sw
    sx = max(0.20, scale_x * (0.55 + 0.62 * sw)) - 1.0
    sy = max(0.20, scale_y * (0.62 + 0.50 * math.sin(u * math.pi * 0.72))) - 1.0
    f.P.add('fx_slash_bone', x=dx - 42.0 * sw, y=dy - 14.0 * sw, r=rot, sx=sx, sy=sy)


def apply_fx_dawn(f: Frame, t: float, t_start: float = 0.14, t_end: float = 1.00) -> None:
    """Blinding golden-cream 8-ray Sunrise dazzle starburst directly in front-left of lantern eyes!"""
    if t < t_start or t > t_end:
        set_slot_rgba(f, 'fx_dawn_starburst', 1.0, 1.0, 1.0, 0.0)
        return
    u = clamp((t - t_start) / max(t_end - t_start, 1e-4))
    a_in = ease_out(seg(t, t_start, t_start + 0.09))
    a_out = 1.0 - ease(seg(t, t_end - 0.24, t_end))
    strobe = 0.88 + 0.12 * math.sin(t * 42.0)
    alpha = clamp(a_in * a_out * strobe)
    set_slot_rgba(f, 'fx_dawn_starburst', 1.0, 1.0, 1.0, alpha)
    sc = (0.28 + 0.92 * ease_out(seg(t, t_start, t_start + 0.14))) * (0.94 + 0.10 * math.sin(t * 24.0))
    sc *= (1.0 - 0.30 * ease(seg(t, t_end - 0.24, t_end)))
    rot = -14.0 + 62.0 * u + 5.0 * math.sin(t * 18.0)
    f.P.add('fx_dawn_bone', x=-18.0 - 10.0 * u, y=+26.0 + 10.0 * math.sin(u * math.pi), r=rot, sx=sc - 1.0, sy=sc - 1.0)


# ------------------------------------------------------------------
# 1. idle_loop (2.40s, loop=True)
#    Creepy slow tripod squat-breathe, out-of-phase gooseneck & heavy brass bell pendulum,
#    one eerie idle wick-shear snip, asynchronous back lanterns, fluttering banners, eye dart & blink!
# ------------------------------------------------------------------
_IDLE_T = 2.40


def _idle_wave(u: float, harm: float = 1.0, phase: float = 0.0) -> float:
    ph = harm * TAU * (u % _IDLE_T) / _IDLE_T + phase
    return math.sin(ph)


def _idle_br(u: float) -> float:
    ph = TAU * (u % _IDLE_T) / _IDLE_T
    return (math.sin(ph) + 0.22 * math.sin(2.0 * ph - 0.40)) / 1.16


def _idle_blink(u: float) -> float:
    """Eerie slow blink around t=1.45s (strictly 1.0 outside [1.34..1.60])."""
    return key(
        u,
        (0.00, 1.00), (1.34, 1.00), (1.42, 0.09), (1.47, 0.08),
        (1.56, 1.00), (2.40, 1.00),
    )


def _idle_eye_dart_x(u: float) -> float:
    """Nervous glancing dart inside glass panes (strictly 0 at 0.00 & 2.40)."""
    return key(
        u,
        (0.00, 0.0), (0.36, 0.0), (0.44, -4.5), (0.68, -4.2),
        (0.76, 3.8), (0.98, 3.5), (1.10, 0.0), (2.40, 0.0),
    )


def _idle_eye_dart_y(u: float) -> float:
    return key(
        u,
        (0.00, 0.0), (0.36, 0.0), (0.44, 1.8), (0.76, -1.6),
        (1.06, 0.0), (2.40, 0.0),
    )


def _idle_snip(u: float) -> float:
    """Subtle sinister idle wick-shear *snip* at t=0.68..1.08s (0 outside)."""
    return key(
        u,
        (0.00, 0.0), (0.64, 0.0), (0.76, 7.5), (0.85, -13.5),
        (0.92, -12.0), (1.06, 1.5), (1.16, 0.0), (2.40, 0.0),
    )


def idle_pose(f: Frame, t: float, strength: float = 1.0, fx: bool = True) -> None:
    if strength <= 1e-6 and not fx:
        return
    br_root = _idle_br(t - 0.000)
    sw_root = _idle_wave(t, 1.0, -0.45)
    br_cage = _idle_br(t - 0.065)
    br_neck = _idle_br(t - 0.130)
    br_bell = _idle_br(t - 0.220)
    sw_bell = _idle_wave(t - 0.220, 1.0, 0.25)

    # Asynchronous integer-harmonic pendulums for the TWO back mini-lanterns!
    # Inner (shorter chain): faster 2-cycle rhythm + gentle primary sway
    lant_in_1 = 0.65 * _idle_wave(t - 0.14, 1.0, 0.30) + 0.45 * _idle_wave(t - 0.14, 2.0, -0.50)
    lant_in_2 = 0.65 * _idle_wave(t - 0.23, 1.0, 0.30) + 0.45 * _idle_wave(t - 0.23, 2.0, -0.50)
    # Outer (longer chain): slower deep 1-cycle swing completely out of phase with inner!
    lant_out_1 = 0.92 * _idle_wave(t - 0.28, 1.0, 1.95) + 0.18 * _idle_wave(t - 0.28, 2.0, 0.80)
    lant_out_2 = 0.92 * _idle_wave(t - 0.39, 1.0, 1.95) + 0.18 * _idle_wave(t - 0.39, 2.0, 0.80)

    # Tattered banners drifting softly out of phase
    ban_u0 = _idle_wave(t - 0.18, 1.0, 0.40) + 0.30 * _idle_wave(t - 0.18, 2.0, 1.10)
    ban_u1 = _idle_wave(t - 0.32, 1.0, 0.40) + 0.35 * _idle_wave(t - 0.32, 2.0, 1.10)
    ban_l0 = _idle_wave(t - 0.26, 1.0, 1.35) + 0.25 * _idle_wave(t - 0.26, 2.0, -0.40)
    ban_l1 = _idle_wave(t - 0.40, 1.0, 1.35) + 0.30 * _idle_wave(t - 0.40, 2.0, -0.40)

    # Tripod body_root squats strictly <= 0 so mid foot stays 0.00px locked on ground!
    f.P.add('body_root',
            x=9.5 * sw_root * strength,
            y=(-15.0 * (0.5 + 0.5 * br_root)) * strength)

    dsx, dsy = squash_stretch(-0.015 * br_cage * strength)
    f.P.add('body_cage',
            r=(2.6 * br_cage + 1.8 * sw_root) * strength,
            sx=dsx, sy=dsy)

    # Curved gooseneck & heavy brass bell bob out of phase like a creepy anglerfish lure!
    f.P.add('gooseneck_base', r=(-3.8 * br_neck + 2.0 * sw_root) * strength)
    f.P.add('gooseneck_mid',  r=(-4.5 * _idle_br(t - 0.175)) * strength)
    f.P.add('snuffer_bell',   r=(9.2 * br_bell + 5.8 * sw_bell) * strength)

    # Mantis arm & brass wick-shears: creepy slow sway + one sinister idle snip!
    snip = _idle_snip(t) * strength
    f.P.add('arm_shoulder', r=(3.4 * _idle_br(t - 0.09) - 2.2 * abs(snip) / 14.0) * strength)
    f.P.add('arm_elbow',    r=(-4.2 * _idle_br(t - 0.14) + 3.0 * (snip / 14.0)) * strength)
    f.P.add('claw_hub',     r=(3.6 * _idle_br(t - 0.18)) * strength)
    set_claw_snip(f, snip)

    # Rear crossbar subtle spring + TWO asynchronous mini-lantern pendulums!
    f.P.add('back_crossbar',     r=(1.8 * br_cage) * strength)
    f.P.add('lantern_in_chain',  r=(9.8 * lant_in_1) * strength)
    f.P.add('lantern_in_body',   r=(6.4 * lant_in_2) * strength)
    f.P.add('lantern_out_chain', r=(12.2 * lant_out_1) * strength)
    f.P.add('lantern_out_body',  r=(8.2 * lant_out_2) * strength)

    # Tattered soot-cloth banners
    f.P.add('banner_up_0', r=(5.2 * ban_u0) * strength)
    f.P.add('banner_up_1', r=(8.5 * ban_u1) * strength)
    f.P.add('banner_lo_0', r=(5.8 * ban_l0) * strength)
    f.P.add('banner_lo_1', r=(9.2 * ban_l1) * strength)

    # Eerie nervous eyes: darting + slow blink!
    if fx:
        blink_sy = 1.0 + (_idle_blink(t) - 1.0) * strength
        set_eyes(
            f,
            dx=_idle_eye_dart_x(t) * strength,
            dy=_idle_eye_dart_y(t) * strength,
            sx=1.0,
            sy=blink_sy,
            alpha=1.0,
        )
        hide_all_vfx(f)


def anim_idle(t: float) -> Frame:
    f = Frame()
    idle_pose(f, t, 1.0, fx=True)
    return f


# ------------------------------------------------------------------
# 2. cast (1.45s, event release @ 0.62s) — 熄灭廊灯 Snuff Lantern
#    Weight shift forward onto front-mid legs (0.00..0.46) -> crane gooseneck HIGH & FORWARD-LEFT
#    opening giant brass snuffer bell & wick-shears wide -> SNAP bell sharply down (0.48..0.62s)
#    smothering corridor flame! `fx_smoke` erupts billowing UPWARD straight out of bell mouth!
# ------------------------------------------------------------------
def _cast_root_x(u: float) -> float:
    return key(
        u,
        (0.00, 0.0), (0.14, 14.0), (0.34, -22.0), (0.47, -28.0),
        (0.62, -46.0), (0.74, -36.0), (0.98, -16.0), (1.22, 6.0), (1.36, 0.0), (1.45, 0.0),
    )


def _cast_root_y(u: float) -> float:
    return key(
        u,
        (0.00, 0.0), (0.14, -18.0), (0.36, -6.0), (0.47, -4.0),
        (0.62, -52.0), (0.72, -38.0), (0.96, -24.0), (1.22, -6.0), (1.36, 0.0), (1.45, 0.0),
    )


def _cast_cage_r(u: float) -> float:
    return key(
        u,
        (0.00, 0.0), (0.16, -6.0), (0.42, -11.5), (0.49, -6.0),
        (0.62, +17.5), (0.74, +14.0), (1.00, +6.5), (1.24, -2.5), (1.36, 0.0), (1.45, 0.0),
    )


def _cast_neck0(u: float) -> float:
    return key(
        u,
        (0.00, 0.0), (0.16, -12.0), (0.42, -26.0), (0.50, -14.0),
        (0.62, +34.0), (0.74, +27.0), (0.94, +18.0), (1.20, -4.0), (1.36, 0.0), (1.45, 0.0),
    )


def _cast_neck1(u: float) -> float:
    return key(
        u,
        (0.00, 0.0), (0.20, -10.0), (0.44, -20.0), (0.52, -8.0),
        (0.62, +22.0), (0.74, +16.0), (0.98, +10.0), (1.24, -3.0), (1.36, 0.0), (1.45, 0.0),
    )


def _cast_bell(u: float) -> float:
    return key(
        u,
        (0.00, 0.0), (0.18, -14.0), (0.44, -32.0), (0.52, -20.0),
        (0.62, +16.0), (0.76, -10.0), (0.94, +8.0), (1.14, -4.0), (1.34, 0.0), (1.45, 0.0),
    )


def anim_cast(t: float) -> Frame:
    f = Frame()
    D = 1.45
    env = hold(t, 0.0, 0.08, 1.29, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    snap_k = kick(t, 0.62, freq=4.6, damp=7.5) * hold(t, 0.60, 0.63, 1.12, 1.36)
    bell_k = kick(t, 0.65, freq=3.4, damp=5.5) * hold(t, 0.62, 0.66, 1.18, 1.40)
    lant_in_k = kick(t, 0.64, freq=2.6, damp=3.8) * hold(t, 0.60, 0.65, 1.18, 1.41)
    lant_ot_k = kick(t, 0.69, freq=1.8, damp=3.2) * hold(t, 0.64, 0.70, 1.20, 1.42)

    # Front spider foot steps cleanly forward -28px to brace the heavy downward snuff clamp!
    ff_x = key(t, (0.00, 0.0), (0.12, 0.0), (0.34, -28.0), (1.06, -28.0), (1.32, 0.0), (1.45, 0.0))
    ff_lift = bump(t, 0.12, 0.23, 0.34) + 0.85 * bump(t, 1.06, 1.19, 1.32)
    f.extra['foot_front'] = (ff_x, 22.0 * ff_lift)
    f.extra['foot_front_rot'] = -10.0 * ff_lift

    f.P.add('body_root',
            x=lag_w(_cast_root_x, t, LAG_BODY, D, 0.05, 0.10) + 5.0 * snap_k,
            y=lag_w(_cast_root_y, t, LAG_BODY, D, 0.05, 0.10) - 4.0 * snap_k)

    sq = key(t, (0.00, 0.0), (0.42, +0.036), (0.62, -0.042), (0.76, +0.015), (1.18, 0.0), (1.45, 0.0))
    dsx, dsy = squash_stretch(sq * env)
    f.P.add('body_cage',
            r=lag_w(_cast_cage_r, t, LAG_CAGE, D, 0.05, 0.11) + 2.5 * snap_k,
            sx=dsx, sy=dsy)

    # Curved gooseneck cranes HIGH & snaps sharply downward to snuff the corridor lantern!
    f.P.add('gooseneck_base', r=lag_w(_cast_neck0, t, LAG_NECK, D, 0.05, 0.11) + 4.0 * snap_k)
    f.P.add('gooseneck_mid',  r=lag_w(_cast_neck1, t, LAG_NECK + 0.02, D, 0.05, 0.11) + 3.0 * snap_k)
    f.P.add('snuffer_bell',   r=lag_w(_cast_bell, t, LAG_BELL, D, 0.05, 0.12) + 18.0 * bell_k)

    # Mantis arm opens wick-shears wide during crane -> SNIPS SHUT right at release@0.62s!
    arm_sh = key(t, (0.00, 0.0), (0.42, -16.0), (0.62, +14.0), (0.86, +8.0), (1.26, 0.0), (1.45, 0.0))
    arm_el = key(t, (0.00, 0.0), (0.42, -14.0), (0.62, +16.0), (0.88, +10.0), (1.28, 0.0), (1.45, 0.0))
    snip = key(t, (0.00, 0.0), (0.18, +10.0), (0.46, +18.0), (0.62, -15.5), (0.84, -14.0), (1.16, 0.0), (1.45, 0.0))
    f.P.add('arm_shoulder', r=arm_sh * env)
    f.P.add('arm_elbow',    r=arm_el * env + 3.0 * snap_k)
    f.P.add('claw_hub',     r=(-8.0 * bump(t, 0.12, 0.44, 0.60) + 10.0 * bump(t, 0.56, 0.64, 1.05)) * env)
    set_claw_snip(f, snip * env)

    # Rear crossbar & asynchronous rattling mini-lanterns
    f.P.add('back_crossbar',     r=(4.5 * bump(t, 0.52, 0.64, 1.10) + 3.0 * snap_k) * env)
    f.P.add('lantern_in_chain',  r=(-14.0 * bump(t, 0.12, 0.42, 0.58) + 28.0 * bump(t, 0.54, 0.66, 0.96) + 20.0 * lant_in_k) * env)
    f.P.add('lantern_in_body',   r=(-9.0 * bump(t, 0.18, 0.46, 0.62) + 18.0 * bump(t, 0.60, 0.72, 1.02) + 14.0 * lant_in_k) * env)
    f.P.add('lantern_out_chain', r=(-18.0 * bump(t, 0.16, 0.46, 0.62) + 34.0 * bump(t, 0.58, 0.72, 1.04) + 25.0 * lant_ot_k) * env)
    f.P.add('lantern_out_body',  r=(-12.0 * bump(t, 0.22, 0.50, 0.68) + 22.0 * bump(t, 0.64, 0.78, 1.10) + 16.0 * lant_ot_k) * env)

    # Banners stream upward on the sharp downward snuff plunge
    f.P.add('banner_up_0', r=(18.0 * bump(t, 0.50, 0.68, 1.16) + 8.0 * lant_in_k) * env)
    f.P.add('banner_up_1', r=(26.0 * bump(t, 0.56, 0.74, 1.24) + 11.0 * lant_ot_k) * env)
    f.P.add('banner_lo_0', r=(16.0 * bump(t, 0.52, 0.70, 1.18) + 7.0 * lant_in_k) * env)
    f.P.add('banner_lo_1', r=(24.0 * bump(t, 0.58, 0.76, 1.26) + 10.0 * lant_ot_k) * env)

    # Eyes focus down-left toward the snuffed flame, narrowing intently on snap!
    eye_dx = key(t, (0.00, 0.0), (0.36, -5.0), (0.62, -6.0), (1.05, -2.0), (1.30, 0.0), (1.45, 0.0))
    eye_dy = key(t, (0.00, 0.0), (0.40, +3.5), (0.62, -3.5), (1.05, -1.0), (1.30, 0.0), (1.45, 0.0))
    eye_sy = key(t, (0.00, 1.0), (0.40, 1.12), (0.62, 0.64), (0.86, 0.76), (1.24, 1.0), (1.45, 1.0))
    set_eyes(f, dx=eye_dx * env, dy=eye_dy * env, sx=1.0, sy=1.0 + (eye_sy - 1.0) * env)

    # Billowing charcoal soot smoke + ember tail erupts UPWARD straight out of hollow bell mouth!
    set_slot_rgba(f, 'fx_slash', 1.0, 1.0, 1.0, 0.0)
    set_slot_rgba(f, 'fx_dawn_starburst', 1.0, 1.0, 1.0, 0.0)
    apply_fx_smoke(f, t, 0.58, 1.36, from_bell=True, scale_mul=1.22, rise_px=152.0, drift_x=-42.0, base_offset=(-18.0, -28.0))
    return f


# ------------------------------------------------------------------
# 3. attack (1.35s, event hit @ 0.54s) — 剪芯重击 Wick-Shear / Bell Strike
#    Coils cage back-right on tripod springs (0.00..0.42s) opening scissor blades wide ->
#    explosive 0.11s forward-left mantis lunge (0.43..0.54s, hit @ 0.54s) slashing with snapping
#    brass shears + whipping heavy bell down! `fx_slash` sweeps leftward across strike arc!
# ------------------------------------------------------------------
def _atk_root_x(u: float) -> float:
    return key(
        u,
        (0.00, 0.0), (0.16, 22.0), (0.36, 38.0), (0.43, 30.0),
        (0.54, -56.0), (0.65, -48.0), (0.86, -24.0), (1.14, 6.0), (1.26, 0.0), (1.35, 0.0),
    )


def _atk_root_y(u: float) -> float:
    return key(
        u,
        (0.00, 0.0), (0.16, -26.0), (0.38, -42.0), (0.44, -34.0),
        (0.54, -18.0), (0.66, -34.0), (0.94, -18.0), (1.18, -4.0), (1.27, 0.0), (1.35, 0.0),
    )


def _atk_cage_r(u: float) -> float:
    return key(
        u,
        (0.00, 0.0), (0.16, -9.0), (0.38, -16.5), (0.43, -13.0),
        (0.54, +21.0), (0.66, +16.0), (0.92, +6.0), (1.16, -2.5), (1.27, 0.0), (1.35, 0.0),
    )


def anim_attack(t: float) -> Frame:
    f = Frame()
    D = 1.35
    env = hold(t, 0.0, 0.07, 1.21, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    hit_k = kick(t, 0.54, freq=5.2, damp=8.5) * hold(t, 0.52, 0.55, 1.02, 1.26)
    bell_k = kick(t, 0.57, freq=3.6, damp=5.8) * hold(t, 0.54, 0.58, 1.08, 1.30)
    lant_in_k = kick(t, 0.56, freq=2.8, damp=3.8) * hold(t, 0.52, 0.57, 1.12, 1.31)
    lant_ot_k = kick(t, 0.61, freq=1.9, damp=3.1) * hold(t, 0.56, 0.62, 1.14, 1.32)

    # Aggressive front spider leg lunge step (-42px) planting hard right at impact, stepping cleanly back!
    ff_x = key(t, (0.00, 0.0), (0.36, 0.0), (0.52, -42.0), (0.94, -42.0), (1.22, 0.0), (1.35, 0.0))
    ff_lift = bump(t, 0.36, 0.44, 0.52) + 0.85 * bump(t, 0.94, 1.08, 1.22)
    f.extra['foot_front'] = (ff_x, 28.0 * ff_lift)
    f.extra['foot_front_rot'] = -14.0 * ff_lift

    f.P.add('body_root',
            x=lag_w(_atk_root_x, t, LAG_BODY, D, 0.05, 0.09) + 6.0 * hit_k,
            y=lag_w(_atk_root_y, t, LAG_BODY, D, 0.05, 0.09) - 3.5 * hit_k)

    sq = key(t, (0.00, 0.0), (0.38, -0.042), (0.54, +0.038), (0.68, -0.022), (1.12, 0.0), (1.35, 0.0))
    dsx, dsy = squash_stretch(sq * env)
    f.P.add('body_cage',
            r=lag_w(_atk_cage_r, t, LAG_CAGE, D, 0.05, 0.10) + 3.0 * hit_k,
            sx=dsx, sy=dsy)

    # Mantis arm coils high-back with wide open brass jaws -> explosive downward-left slash & SNAP!
    arm_sh = key(t, (0.00, 0.0), (0.38, +24.0), (0.44, +16.0), (0.54, -44.0), (0.66, -34.0), (0.96, -12.0), (1.22, 0.0), (1.35, 0.0))
    arm_el = key(t, (0.00, 0.0), (0.38, -32.0), (0.44, -22.0), (0.54, +34.0), (0.66, +26.0), (0.96, +10.0), (1.22, 0.0), (1.35, 0.0))
    claw_h = key(t, (0.00, 0.0), (0.38, -18.0), (0.54, +18.0), (0.70, +12.0), (1.16, 0.0), (1.35, 0.0))
    snip   = key(t, (0.00, 0.0), (0.20, +16.0), (0.43, +24.0), (0.54, -15.5), (0.74, -13.5), (1.06, 0.0), (1.35, 0.0))
    f.P.add('arm_shoulder', r=arm_sh * env)
    f.P.add('arm_elbow',    r=arm_el * env + 4.5 * hit_k)
    f.P.add('claw_hub',     r=claw_h * env)
    set_claw_snip(f, snip * env)

    # Gooseneck & heavy brass bell whip downward behind the slashing claw!
    gn0 = key(t, (0.00, 0.0), (0.38, -18.0), (0.54, +24.0), (0.68, +20.0), (1.00, +6.0), (1.24, 0.0), (1.35, 0.0))
    gn1 = key(t, (0.00, 0.0), (0.40, -14.0), (0.56, +18.0), (0.72, +12.0), (1.02, +4.0), (1.25, 0.0), (1.35, 0.0))
    bel = key(t, (0.00, 0.0), (0.40, -24.0), (0.54, -12.0), (0.64, +26.0), (0.82, -14.0), (1.02, +8.0), (1.26, 0.0), (1.35, 0.0))
    f.P.add('gooseneck_base', r=gn0 * env + 3.5 * hit_k)
    f.P.add('gooseneck_mid',  r=gn1 * env + 3.0 * hit_k)
    f.P.add('snuffer_bell',   r=bel * env + 18.0 * bell_k)

    # Rear chains & banners whip strongly backward on forward lunge!
    f.P.add('back_crossbar',     r=(5.5 * bump(t, 0.44, 0.56, 1.00) + 3.0 * hit_k) * env)
    f.P.add('lantern_in_chain',  r=(-22.0 * bump(t, 0.08, 0.38, 0.50) + 34.0 * bump(t, 0.48, 0.60, 0.94) + 22.0 * lant_in_k) * env)
    f.P.add('lantern_in_body',   r=(-14.0 * bump(t, 0.14, 0.42, 0.54) + 22.0 * bump(t, 0.54, 0.66, 1.00) + 14.0 * lant_in_k) * env)
    f.P.add('lantern_out_chain', r=(-26.0 * bump(t, 0.12, 0.42, 0.54) + 40.0 * bump(t, 0.52, 0.66, 1.02) + 26.0 * lant_ot_k) * env)
    f.P.add('lantern_out_body',  r=(-16.0 * bump(t, 0.18, 0.46, 0.58) + 26.0 * bump(t, 0.58, 0.72, 1.08) + 17.0 * lant_ot_k) * env)

    f.P.add('banner_up_0', r=(-14.0 * bump(t, 0.08, 0.38, 0.50) + 22.0 * bump(t, 0.48, 0.64, 1.06) + 9.0 * lant_in_k) * env)
    f.P.add('banner_up_1', r=(-18.0 * bump(t, 0.14, 0.42, 0.54) + 30.0 * bump(t, 0.54, 0.70, 1.14) + 12.0 * lant_ot_k) * env)
    f.P.add('banner_lo_0', r=(-12.0 * bump(t, 0.10, 0.40, 0.52) + 20.0 * bump(t, 0.50, 0.66, 1.08) + 8.0 * lant_in_k) * env)
    f.P.add('banner_lo_1', r=(-16.0 * bump(t, 0.16, 0.44, 0.56) + 28.0 * bump(t, 0.56, 0.72, 1.16) + 11.0 * lant_ot_k) * env)

    # Eyes glare fiercely forward-left!
    glare = bump(t, 0.40, 0.54, 0.84)
    set_eyes(f, dx=-6.0 * bump(t, 0.18, 0.54, 1.04) * env, dy=-1.5 * glare,
             sx=1.0 + 0.14 * glare, sy=1.0 + 0.10 * glare)

    # Soot/silver dry-brush leftward slash arc right at hit@0.54s!
    set_slot_rgba(f, 'fx_smoke', 1.0, 1.0, 1.0, 0.0)
    set_slot_rgba(f, 'fx_dawn_starburst', 1.0, 1.0, 1.0, 0.0)
    apply_fx_slash(f, t, 0.48, 0.55, 0.84, dx=-72.0, dy=-8.0, rot0=-26.0, rot1=+28.0, scale_x=1.14, scale_y=1.08)
    return f


# ------------------------------------------------------------------
# 4. dark_swipe (1.45s, events hit_1 @ 0.44s, hit_2 @ 0.88s) — 漆黑狂掠 Blackout Thrash (2-hit)
#    Ferocious skittering spider-lunge!
#    Hit 1 (0.44s): rapid forward-left mantis shear swipe (`fx_slash` burst 1 + dark soot streak), eyes blazing wide!
#    Coil  (0.56..0.76s): deep springy spider-tripod coil + gooseneck rearing high overhead!
#    Hit 2 (0.88s): crushing overhead gooseneck brass-bell slam + snapping shears (`fx_slash` burst 2 larger + heavy smoke)!
# ------------------------------------------------------------------
def _ds_root_x(u: float) -> float:
    return key(
        u,
        (0.00, 0.0), (0.14, 24.0), (0.30, 32.0), (0.44, -52.0),
        (0.54, -40.0), (0.72, 18.0), (0.88, -68.0), (1.02, -52.0),
        (1.26, 4.0), (1.37, 0.0), (1.45, 0.0),
    )


def _ds_root_y(u: float) -> float:
    return key(
        u,
        (0.00, 0.0), (0.16, -24.0), (0.31, -38.0), (0.44, -18.0),
        (0.56, -34.0), (0.73, -52.0), (0.88, -32.0), (1.02, -46.0),
        (1.26, -8.0), (1.37, 0.0), (1.45, 0.0),
    )


def _ds_cage_r(u: float) -> float:
    return key(
        u,
        (0.00, 0.0), (0.28, -14.0), (0.44, +19.0), (0.56, +10.0),
        (0.73, -18.0), (0.88, +26.0), (1.04, +18.0), (1.28, -3.0), (1.37, 0.0), (1.45, 0.0),
    )


def anim_dark_swipe(t: float) -> Frame:
    f = Frame()
    D = 1.45
    env = hold(t, 0.0, 0.07, 1.31, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    k1 = kick(t, 0.44, freq=5.8, damp=9.5) * hold(t, 0.42, 0.45, 0.64, 0.76)
    k2 = kick(t, 0.88, freq=5.0, damp=7.5) * hold(t, 0.86, 0.89, 1.24, 1.39)
    bell_k2 = kick(t, 0.90, freq=3.5, damp=5.2) * hold(t, 0.86, 0.91, 1.26, 1.41)
    lant_in_k = (kick(t, 0.46, 3.0, 4.5) + 1.35 * kick(t, 0.90, 2.7, 3.6)) * hold(t, 0.42, 0.47, 1.26, 1.42)
    lant_ot_k = (kick(t, 0.50, 2.1, 3.8) + 1.40 * kick(t, 0.95, 1.9, 3.0)) * hold(t, 0.46, 0.51, 1.28, 1.43)

    # Skittering spider footwork: front leg lunges -36px on Hit 1, digs deeper -58px on Hit 2!
    # Mid foot also does a crisp spider skitter hop -26px between Hit 1 and Hit 2!
    ff_x = key(t, (0.00, 0.0), (0.28, 0.0), (0.43, -36.0), (0.68, -34.0), (0.85, -58.0), (1.12, -56.0), (1.34, 0.0), (1.45, 0.0))
    ff_lift = bump(t, 0.28, 0.36, 0.43) + 0.85 * bump(t, 0.68, 0.77, 0.85) + 0.90 * bump(t, 1.12, 1.23, 1.34)
    f.extra['foot_front'] = (ff_x, 28.0 * ff_lift)
    f.extra['foot_front_rot'] = -14.0 * ff_lift

    fm_x = key(t, (0.00, 0.0), (0.54, 0.0), (0.72, -26.0), (1.14, -26.0), (1.34, 0.0), (1.45, 0.0))
    fm_lift = bump(t, 0.54, 0.63, 0.72) + 0.85 * bump(t, 1.14, 1.24, 1.34)
    f.extra['foot_mid'] = (fm_x, 20.0 * fm_lift)

    f.P.add('body_root',
            x=lag_w(_ds_root_x, t, LAG_BODY, D, 0.05, 0.09) + 6.0 * k1 + 8.5 * k2,
            y=lag_w(_ds_root_y, t, LAG_BODY, D, 0.05, 0.09) - 3.5 * k1 - 5.0 * k2)

    sq = key(t, (0.00, 0.0), (0.30, -0.040), (0.44, +0.036), (0.73, -0.042), (0.88, +0.040), (1.02, -0.028), (1.28, 0.0), (1.45, 0.0))
    dsx, dsy = squash_stretch(sq * env)
    f.P.add('body_cage',
            r=lag_w(_ds_cage_r, t, LAG_CAGE, D, 0.05, 0.10) + 3.0 * k1 + 4.0 * k2,
            sx=dsx, sy=dsy)

    # Hit 1 = slashing mantis shear swipe; Hit 2 = crushing overhead bell slam + snapping shears!
    arm_sh = key(t, (0.00, 0.0), (0.30, +24.0), (0.44, -46.0), (0.58, -24.0), (0.74, +28.0), (0.88, -50.0), (1.06, -34.0), (1.30, 0.0), (1.45, 0.0))
    arm_el = key(t, (0.00, 0.0), (0.30, -34.0), (0.44, +36.0), (0.58, +18.0), (0.74, -30.0), (0.88, +38.0), (1.06, +22.0), (1.30, 0.0), (1.45, 0.0))
    snip   = key(t, (0.00, 0.0), (0.30, +24.0), (0.44, -15.5), (0.58, -10.0), (0.74, +26.0), (0.88, -15.5), (1.08, -14.0), (1.28, 0.0), (1.45, 0.0))
    f.P.add('arm_shoulder', r=arm_sh * env)
    f.P.add('arm_elbow',    r=arm_el * env + 4.0 * k1 + 5.0 * k2)
    f.P.add('claw_hub',     r=(-16.0 * bump(t, 0.16, 0.30, 0.42) + 18.0 * bump(t, 0.40, 0.46, 0.62) + 22.0 * bump(t, 0.84, 0.90, 1.12)) * env)
    set_claw_snip(f, snip * env)

    # Gooseneck rears WAY UP at coil (0.73s) -> CRUSHING outward-left overhead brass-bell slam @ hit_2 (0.88s)!
    gn0 = key(t, (0.00, 0.0), (0.30, -14.0), (0.44, +14.0), (0.73, -34.0), (0.88, +26.0), (1.04, +20.0), (1.30, 0.0), (1.45, 0.0))
    gn1 = key(t, (0.00, 0.0), (0.32, -10.0), (0.46, +8.0),  (0.74, -22.0), (0.88, +10.0), (1.05, +8.0),  (1.30, 0.0), (1.45, 0.0))
    bel = key(t, (0.00, 0.0), (0.30, -20.0), (0.46, +12.0), (0.74, -36.0), (0.88, -22.0), (1.04, +14.0), (1.24, -6.0), (1.35, 0.0), (1.45, 0.0))
    f.P.add('gooseneck_base', r=gn0 * env + 4.5 * k2)
    f.P.add('gooseneck_mid',  r=gn1 * env + 3.5 * k2)
    f.P.add('snuffer_bell',   r=bel * env + 22.0 * bell_k2)

    # Wild rattling rear mini-lanterns & banners
    f.P.add('back_crossbar',     r=(6.0 * bump(t, 0.38, 0.88, 1.18) + 4.0 * k2) * env)
    f.P.add('lantern_in_chain',  r=(28.0 * bump(t, 0.38, 0.48, 0.66) - 24.0 * bump(t, 0.62, 0.74, 0.84) + 38.0 * bump(t, 0.82, 0.94, 1.20) + 22.0 * lant_in_k) * env)
    f.P.add('lantern_in_body',   r=(18.0 * bump(t, 0.42, 0.52, 0.70) + 26.0 * bump(t, 0.86, 0.98, 1.24) + 15.0 * lant_in_k) * env)
    f.P.add('lantern_out_chain', r=(34.0 * bump(t, 0.42, 0.52, 0.70) - 28.0 * bump(t, 0.66, 0.78, 0.88) + 44.0 * bump(t, 0.86, 0.98, 1.26) + 26.0 * lant_ot_k) * env)
    f.P.add('lantern_out_body',  r=(22.0 * bump(t, 0.46, 0.56, 0.74) + 30.0 * bump(t, 0.90, 1.02, 1.30) + 18.0 * lant_ot_k) * env)

    f.P.add('banner_up_0', r=(22.0 * bump(t, 0.38, 0.50, 0.72) + 30.0 * bump(t, 0.82, 0.96, 1.26) + 10.0 * lant_in_k) * env)
    f.P.add('banner_up_1', r=(30.0 * bump(t, 0.44, 0.56, 0.78) + 38.0 * bump(t, 0.86, 1.02, 1.32) + 14.0 * lant_ot_k) * env)
    f.P.add('banner_lo_0', r=(20.0 * bump(t, 0.40, 0.52, 0.74) + 28.0 * bump(t, 0.84, 0.98, 1.28) + 9.0 * lant_in_k) * env)
    f.P.add('banner_lo_1', r=(28.0 * bump(t, 0.46, 0.58, 0.80) + 36.0 * bump(t, 0.88, 1.04, 1.34) + 13.0 * lant_ot_k) * env)

    # Eyes BLAZE wide menacingly throughout Blackout Thrash!
    blaze = hold(t, 0.14, 0.30, 1.02, 1.28)
    set_eyes(f, dx=-6.5 * blaze, dy=1.5 * math.sin(t * 24.0) * blaze,
             sx=1.0 + 0.18 * blaze, sy=1.0 + 0.20 * blaze,
             rgb=(1.0, 1.0, 1.0 - 0.12 * blaze))

    # VFX: TWO distinct slash arcs (Hit 1 crisp shear arc, Hit 2 HUGE overhead slam arc!) + billowing dark smoke!
    set_slot_rgba(f, 'fx_dawn_starburst', 1.0, 1.0, 1.0, 0.0)
    if t < 0.72:
        apply_fx_slash(f, t, 0.39, 0.45, 0.68, dx=-68.0, dy=-12.0, rot0=-28.0, rot1=+22.0, scale_x=1.02, scale_y=0.96)
        apply_fx_smoke(f, t, 0.41, 0.72, from_bell=True, scale_mul=0.72, rise_px=75.0, drift_x=-46.0)
    else:
        apply_fx_slash(f, t, 0.82, 0.89, 1.18, dx=-92.0, dy=+10.0, rot0=-40.0, rot1=+38.0, scale_x=1.32, scale_y=1.24)
        apply_fx_smoke(f, t, 0.84, 1.38, from_bell=True, scale_mul=1.12, rise_px=120.0, drift_x=-50.0)
    return f


# ------------------------------------------------------------------
# 5. stun (1.40s, event release @ 0.48s) — 破晓眩晕 Sunrise Dazzle Stun (SIGNATURE!)
#    `fx_dawn_starburst` explodes bright golden-cream directly in front-left of its glass face!
#    Construct jerks sharply back on spindly tripod legs, SQUEEZES BOTH EYES TIGHTLY SHUT (`scaleY -> 0.08`),
#    CURLS GOOSENECK DOWN SO GIANT BRASS SNUFFER BELL CLAMPS RIGHT IN FRONT OF ITS OWN EYES LIKE A VISOR SHIELD,
#    raises closed mantis claw defensively, and shudders weakly while rear chains clatter!!
# ------------------------------------------------------------------
def _stun_visor(u: float) -> float:
    """Fast panicked slam of the brass bell over face (0.20..0.38s), sustained visor hold covering
    BOTH release@0.48s & C# StunBeat@0.60s through 1.02s, then cautious lift-off (1.02..1.34s)!"""
    return key(
        u,
        (0.00, 0.0), (0.14, 0.08), (0.22, 0.42), (0.36, 1.00),
        (0.48, 1.00), (0.62, 0.98), (0.98, 0.94), (1.16, 0.42),
        (1.32, 0.0), (1.40, 0.0),
    )


def anim_stun(t: float) -> Frame:
    f = Frame()
    D = 1.40
    env = hold(t, 0.0, 0.06, 1.28, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    jolt = key(t, (0.00, 0.0), (0.16, 0.30), (0.24, 1.00), (0.42, 0.82), (0.98, 0.68), (1.28, 0.0), (1.40, 0.0))
    visor = _stun_visor(t)
    shudder_env = hold(t, 0.34, 0.42, 0.98, 1.14)
    shudder = shudder_env * (0.65 * math.sin(t * 54.0) + 0.35 * math.sin(t * 37.0 + 0.8))
    clatter_in = kick(t, 0.22, freq=3.4, damp=3.2) * hold(t, 0.18, 0.24, 1.14, 1.36)
    clatter_ot = kick(t, 0.27, freq=2.3, damp=2.6) * hold(t, 0.22, 0.28, 1.16, 1.37)

    # Panicked backward skid on front tripod leg!
    ff_x = key(t, (0.00, 0.0), (0.14, 0.0), (0.26, +32.0), (0.98, +28.0), (1.28, 0.0), (1.40, 0.0))
    ff_y = 24.0 * bump(t, 0.14, 0.21, 0.30) + 14.0 * bump(t, 1.04, 1.16, 1.28)
    f.extra['foot_front'] = (ff_x, ff_y)
    f.extra['foot_front_rot'] = -16.0 * bump(t, 0.14, 0.21, 0.34)

    # Body jerks sharply backward-right & crouches down from blinding dawn light!
    f.P.add('body_root',
            x=(+46.0 * jolt + 4.5 * shudder) * env,
            y=(-38.0 * jolt - 10.0 * visor + 2.5 * shudder) * env)

    dsx, dsy = squash_stretch((-0.036 * jolt - 0.012 * abs(shudder)) * env)
    f.P.add('body_cage',
            r=(-15.5 * jolt + 2.8 * shudder) * env,
            sx=dsx, sy=dsy)

    # SIGNATURE VISOR SHIELD:
    # gooseneck_base (+50° CCW) + gooseneck_mid (+30° CCW) curls bell hinge down to front-top of eyes,
    # and snuffer_bell (+42° world = -38° local relative to +80° neck, wait: let's keep bell local -32°
    # -> total world = -15.5 + 50 + 30 - 24 = +40.5° CCW, clamping giant brass bell RIGHT OVER THE EYES!!)!
    f.P.add('gooseneck_base', r=(+50.0 * visor + 2.5 * shudder) * env)
    f.P.add('gooseneck_mid',  r=(+30.0 * visor + 2.0 * shudder) * env)
    f.P.add('snuffer_bell',   r=(-26.0 * visor + 6.5 * shudder - 14.0 * bump(t, 0.14, 0.22, 0.34)) * env)

    # Closed mantis scissor-claw raises defensively right below the brass bell visor (clear of starburst!)
    f.P.add('arm_shoulder', r=(-12.0 * visor + 3.0 * shudder) * env)
    f.P.add('arm_elbow',    r=(-16.0 * visor + 3.5 * shudder) * env)
    f.P.add('claw_hub',     r=(-10.0 * visor) * env)
    set_claw_snip(f, (-14.5 * visor) * env)

    # Rear chains & banners clatter wildly in panicked recoil!
    f.P.add('back_crossbar',     r=(-7.0 * jolt + 2.5 * shudder) * env)
    f.P.add('lantern_in_chain',  r=(-28.0 * bump(t, 0.16, 0.26, 0.56) + 26.0 * clatter_in + 8.0 * shudder) * env)
    f.P.add('lantern_in_body',   r=(-18.0 * bump(t, 0.20, 0.32, 0.62) + 18.0 * clatter_in) * env)
    f.P.add('lantern_out_chain', r=(-34.0 * bump(t, 0.20, 0.32, 0.64) + 32.0 * clatter_ot + 10.0 * shudder) * env)
    f.P.add('lantern_out_body',  r=(-22.0 * bump(t, 0.24, 0.36, 0.70) + 22.0 * clatter_ot) * env)

    f.P.add('banner_up_0', r=(-18.0 * jolt + 12.0 * clatter_in) * env)
    f.P.add('banner_up_1', r=(-24.0 * jolt + 16.0 * clatter_ot) * env)
    f.P.add('banner_lo_0', r=(-16.0 * jolt + 11.0 * clatter_in) * env)
    f.P.add('banner_lo_1', r=(-22.0 * jolt + 15.0 * clatter_ot) * env)

    # BOTH EYES SQUEEZE TIGHTLY SHUT (`scaleY -> 0.08`) against the blinding sunrise!
    eye_sy = key(
        t,
        (0.00, 1.00), (0.14, 1.15), (0.22, 0.08), (1.06, 0.08),
        (1.22, 0.65), (1.34, 1.00), (1.40, 1.00),
    )
    set_eyes(f, dx=+3.0 * jolt * env, dy=0.0, sx=1.0 + 0.10 * visor, sy=eye_sy)

    # Golden warm tint flash when dawn breaks + blinding 8-ray golden-cream `fx_dawn_starburst`!
    flash = bump(t, 0.14, 0.24, 0.55)
    f.tint = (1.0, 1.0, 1.0 - 0.06 * flash, 1.0)
    set_slot_rgba(f, 'fx_smoke', 1.0, 1.0, 1.0, 0.0)
    set_slot_rgba(f, 'fx_slash', 1.0, 1.0, 1.0, 0.0)
    apply_fx_dawn(f, t, t_start=0.14, t_end=1.00)
    return f


# ------------------------------------------------------------------
# 6. defend (1.20s, event release @ 0.52s) — 昼光遮目 Daylight Squint & Guard
#    Crouches low & compact on iron tripod legs, angles giant brass snuffer bell & closed
#    scissor-arm across its soot-glass front as a shield (`0.36..0.86s`), eyes narrowed (`scaleY -> 0.48`)!
# ------------------------------------------------------------------
def anim_defend(t: float) -> Frame:
    f = Frame()
    D = 1.20
    env = hold(t, 0.0, 0.08, 1.06, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    guard = key(
        t,
        (0.00, 0.0), (0.16, 0.32), (0.34, 1.00), (0.52, 1.00),
        (0.84, 0.96), (1.06, 0.20), (1.16, 0.0), (1.20, 0.0),
    )
    brace_k = kick(t, 0.34, freq=4.5, damp=8.5) * hold(t, 0.30, 0.35, 0.84, 1.06)

    # Front leg plants slightly wider for fortified stance
    f.extra['foot_front'] = (-12.0 * guard, 10.0 * (bump(t, 0.06, 0.16, 0.26) + bump(t, 0.92, 1.04, 1.14)))

    # Low compact tripod crouch
    f.P.add('body_root',
            x=(+16.0 * guard) * env,
            y=(-52.0 * guard - 3.5 * brace_k) * env)
    dsx, dsy = squash_stretch(-0.034 * guard * env)
    f.P.add('body_cage',
            r=(+8.5 * guard + 1.5 * brace_k) * env,
            sx=dsx, sy=dsy)

    # Giant brass snuffer bell lowers partway as a slanted heavy shield hood (still lets narrowed squinting eyes peek!)
    f.P.add('gooseneck_base', r=(+26.0 * guard + 2.0 * brace_k) * env)
    f.P.add('gooseneck_mid',  r=(+14.0 * guard) * env)
    f.P.add('snuffer_bell',   r=(-10.0 * guard + 5.0 * brace_k) * env)

    # Closed scissor-arm crosses defensively right in front of lower glass panes!
    f.P.add('arm_shoulder', r=(-32.0 * guard) * env)
    f.P.add('arm_elbow',    r=(-44.0 * guard + 3.0 * brace_k) * env)
    f.P.add('claw_hub',     r=(-22.0 * guard) * env)
    set_claw_snip(f, -15.0 * guard * env)

    # Lanterns & banners settle compactly
    f.P.add('back_crossbar',     r=(+4.0 * guard) * env)
    f.P.add('lantern_in_chain',  r=(+12.0 * guard + 10.0 * brace_k) * env)
    f.P.add('lantern_in_body',   r=(+7.0 * guard + 6.0 * brace_k) * env)
    f.P.add('lantern_out_chain', r=(+15.0 * guard + 13.0 * brace_k) * env)
    f.P.add('lantern_out_body',  r=(+9.0 * guard + 8.0 * brace_k) * env)

    f.P.add('banner_up_0', r=(+10.0 * guard) * env)
    f.P.add('banner_up_1', r=(+14.0 * guard) * env)
    f.P.add('banner_lo_0', r=(+8.0 * guard) * env)
    f.P.add('banner_lo_1', r=(+12.0 * guard) * env)

    # Narrowed suspicious daylight squint (`scaleY -> 0.48`)!
    set_eyes(f, dx=-3.0 * guard * env, dy=0.0, sx=1.0 + 0.04 * guard, sy=1.0 - 0.52 * guard)
    hide_all_vfx(f)
    return f


# ------------------------------------------------------------------
# 7. hurt (0.55s) — Crisp Immediate 0.06s Mechanical Recoil Jolt & Chain Jangle
# ------------------------------------------------------------------
def _hurt_imp(u: float) -> float:
    return key(u, (0.00, 0.0), (0.06, 1.00), (0.14, 0.84), (0.28, 0.30), (0.44, 0.0), (0.55, 0.0))


def anim_hurt(t: float) -> Frame:
    f = Frame()
    D = 0.55
    env = hold(t, 0.0, 0.03, 0.45, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    imp = lag_w(_hurt_imp, t, 0.000, D, 0.02, 0.08)
    imp_c = lag_w(_hurt_imp, t, 0.025, D, 0.02, 0.09)
    imp_n = lag_w(_hurt_imp, t, 0.055, D, 0.02, 0.10)
    osc = kick(t, 0.06, freq=6.2, damp=7.5) * hold(t, 0.0, 0.03, 0.42, D)
    bell_o = kick(t, 0.08, freq=4.5, damp=5.8) * hold(t, 0.0, 0.04, 0.44, D)

    # Front spider foot lifts & skids back under crisp impact
    f.extra['foot_front'] = (
        key(t, (0.00, 0.0), (0.08, +28.0), (0.22, +22.0), (0.46, 0.0), (0.55, 0.0)),
        key(t, (0.00, 0.0), (0.08, +24.0), (0.24, 0.0), (0.55, 0.0)),
    )
    f.extra['foot_front_rot'] = -18.0 * bump(t, 0.0, 0.08, 0.30)

    f.P.add('body_root',
            x=+44.0 * imp + 7.5 * osc,
            y=-26.0 * imp)
    dsx, dsy = squash_stretch(-0.040 * imp_c + 0.014 * osc)
    f.P.add('body_cage', r=-16.5 * imp_c - 3.5 * osc, sx=dsx, sy=dsy)

    # Gooseneck & heavy brass bell whip backward-then-forward!
    f.P.add('gooseneck_base', r=-14.0 * imp_n + 8.5 * bell_o)
    f.P.add('gooseneck_mid',  r=-12.0 * imp_n + 6.5 * bell_o)
    f.P.add('snuffer_bell',   r=+26.0 * imp_n + 26.0 * bell_o)

    # Arm flies open awkwardly
    f.P.add('arm_shoulder', r=-18.0 * imp_c + 5.0 * osc)
    f.P.add('arm_elbow',    r=-22.0 * imp_n + 6.0 * osc)
    set_claw_snip(f, +16.0 * imp_c)

    # Back lanterns & banners jangle wildly!
    f.P.add('back_crossbar',     r=-6.0 * imp_c + 3.0 * osc)
    f.P.add('lantern_in_chain',  r=-26.0 * imp_n + 28.0 * bell_o)
    f.P.add('lantern_in_body',   r=-16.0 * imp_n + 20.0 * bell_o)
    f.P.add('lantern_out_chain', r=-32.0 * imp_n + 34.0 * bell_o)
    f.P.add('lantern_out_body',  r=-22.0 * imp_n + 24.0 * bell_o)
    f.P.add('banner_up_0',       r=-18.0 * imp_n + 12.0 * bell_o)
    f.P.add('banner_up_1',       r=-24.0 * imp_n + 16.0 * bell_o)
    f.P.add('banner_lo_0',       r=-16.0 * imp_n + 11.0 * bell_o)
    f.P.add('banner_lo_1',       r=-22.0 * imp_n + 15.0 * bell_o)

    # Eyes flash wide in startled shock + subtle warm-red impact tint!
    fl = bump(t, 0.0, 0.06, 0.22)
    f.tint = (1.0, 1.0 - 0.22 * fl, 1.0 - 0.22 * fl, 1.0)
    set_eyes(f, dx=-3.0 * imp, dy=+2.5 * imp, sx=1.0 + 0.20 * imp, sy=1.0 + 0.22 * imp)
    hide_all_vfx(f)
    return f


# ------------------------------------------------------------------
# 8. die (1.25s) — Tripod Splay & Collapse Flat onto Stone Floor (y >= 0, 0.00px end jitter!)
#    0.00..0.22s jolt -> 0.22..0.46s tripod knees buckle + metallic rebound (0.45..0.54s) ->
#    0.54..0.94s heavy lantern cage crashes flat forward onto stone floor (y >= 0) ->
#    0.94..1.25s eyes extinguish (alpha -> 0), brass bell & both mini-lanterns settle flat on floor!
# ------------------------------------------------------------------
def anim_die(t: float) -> Frame:
    f = Frame()
    start_idle = 1.0 - ease(seg(t, 0.0, 0.08))
    idle_pose(f, 0.0, start_idle, fx=False)

    # Tripod legs splay outward along the floor cleanly as the body buckles down!
    splay = key(t, (0.00, 0.0), (0.16, 0.05), (0.45, 0.62), (0.53, 0.64), (0.94, 1.00), (1.25, 1.00))
    f.extra['foot_front'] = (-52.0 * splay, 0.0)
    f.extra['foot_mid']   = (+36.0 * splay, +12.0 * splay)
    f.extra['foot_back']  = (+42.0 * splay, 0.0)
    f.extra['foot_front_rot'] = +10.0 * splay
    f.extra['foot_back_rot']  = -10.0 * splay

    # Body root: shock jolt -> 0.45s knee-drop impact + slight metallic rebound -> 0.94s floor crash (all y >= 0!)
    rx = key(t, (0.00, 0.0), (0.11, +26.0), (0.24, +10.0), (0.45, -12.0), (0.53, -10.0), (0.94, -22.0), (1.00, -20.0), (1.06, -22.0), (1.25, -22.0))
    ry = key(t, (0.00, 0.0), (0.11, -14.0), (0.22, -22.0), (0.45, -122.0), (0.51, -104.0), (0.58, -118.0), (0.94, -195.0), (0.99, -184.0), (1.06, -192.0), (1.25, -192.0))
    cr = key(t, (0.00, 0.0), (0.11, -12.0), (0.24, -4.0), (0.45, +24.0), (0.52, +19.0), (0.94, +52.0), (0.99, +47.0), (1.06, +50.0), (1.25, +50.0))

    f.P.add('body_root', x=rx, y=ry)
    f.P.add('body_cage', r=cr)

    # Gooseneck & giant brass snuffer bell clatter down onto the floor cleanly (staying >= y=0!)
    gn0 = key(t, (0.00, 0.0), (0.12, -10.0), (0.45, +8.0), (0.94, -14.0), (1.00, -8.0), (1.06, -12.0), (1.25, -12.0))
    gn1 = key(t, (0.00, 0.0), (0.45, +6.0), (0.94, -10.0), (1.06, -8.0), (1.25, -8.0))
    bel = key(t, (0.00, 0.0), (0.14, +18.0), (0.45, -22.0), (0.94, -36.0), (1.00, -24.0), (1.06, -30.0), (1.25, -30.0))
    f.P.add('gooseneck_base', r=gn0)
    f.P.add('gooseneck_mid',  r=gn1)
    f.P.add('snuffer_bell',   r=bel)

    # Mantis arm goes limp & drops flat on stone floor (kept neatly above y=0!)
    arm_sh = key(t, (0.00, 0.0), (0.14, -16.0), (0.45, -28.0), (0.94, -52.0), (1.06, -50.0), (1.25, -50.0))
    arm_el = key(t, (0.00, 0.0), (0.45, +12.0), (0.94, +10.0), (1.06, +8.0), (1.25, +8.0))
    snip   = key(t, (0.00, 0.0), (0.16, +12.0), (0.48, -12.0), (0.94, -14.0), (1.25, -14.0))
    f.P.add('arm_shoulder', r=arm_sh)
    f.P.add('arm_elbow',    r=arm_el)
    set_claw_snip(f, snip)

    # Rear crossbar & BOTH dangling mini-lanterns counter-rotate cleanly with gravity so they rest above y=0!
    cb_r = key(t, (0.00, 0.0), (0.45, +8.0), (0.94, +18.0), (1.06, +18.0), (1.25, +18.0))
    # Cage +50° + crossbar +18° = +68° -> counter-rotate chains -66°/-68° CW so chains drape down cleanly above floor!
    li1 = key(t, (0.00, 0.0), (0.14, -18.0), (0.45, -32.0), (0.94, -70.0), (1.00, -60.0), (1.06, -64.0), (1.25, -64.0))
    li2 = key(t, (0.00, 0.0), (0.45, -8.0),  (0.94, -12.0), (1.01, -6.0),  (1.06, -8.0),  (1.25, -8.0))
    lo1 = key(t, (0.00, 0.0), (0.16, -22.0), (0.45, -34.0), (0.94, -74.0), (1.01, -64.0), (1.06, -68.0), (1.25, -68.0))
    lo2 = key(t, (0.00, 0.0), (0.45, -10.0), (0.94, -14.0), (1.01, -6.0),  (1.06, -8.0),  (1.25, -8.0))
    f.P.add('back_crossbar',     r=cb_r)
    f.P.add('lantern_in_chain',  r=li1)
    f.P.add('lantern_in_body',   r=li2)
    f.P.add('lantern_out_chain', r=lo1)
    f.P.add('lantern_out_body',  r=lo2)

    # Tattered soot-cloth banners drape limp over the fallen housing
    bd = key(t, (0.00, 0.0), (0.45, -18.0), (0.94, -34.0), (1.06, -32.0), (1.25, -32.0))
    f.P.add('banner_up_0', r=bd)
    f.P.add('banner_up_1', r=bd * 0.65)
    f.P.add('banner_lo_0', r=bd * 0.85)
    f.P.add('banner_lo_1', r=bd * 0.55)

    # Eyes flicker & extinguish completely (`alpha -> 0.0`) by 0.96s!
    e_base = 1.0 - ease(seg(t, 0.14, 0.96))
    e_flk = 1.0 - 0.55 * bump(t, 0.24, 0.30, 0.36) - 0.65 * bump(t, 0.44, 0.50, 0.58)
    e_sy = key(t, (0.00, 1.0), (0.12, 1.15), (0.46, 0.50), (0.88, 0.10), (1.25, 0.10))
    set_eyes(f, dx=0.0, dy=0.0, sx=1.0, sy=e_sy, alpha=clamp(e_base * max(0.0, e_flk)))
    hide_all_vfx(f)
    return f


# ------------------------------------------------------------------
# 9. summon (0.80s, COLD_START) — Unfolds Spindly Tripod Legs Out of Low Spider Crouch!
# ------------------------------------------------------------------
def _sum_low(u: float) -> float:
    return key(u, (-0.20, 1.0), (0.00, 1.0), (0.28, 0.44), (0.48, -0.05), (0.62, 0.04), (0.72, 0.0), (0.80, 0.0))


def anim_summon(t: float) -> Frame:
    f = Frame()
    D = 0.80
    end_idle = ease(seg(t, 0.62, D))
    idle_pose(f, 0.0, end_idle, fx=False)

    r_b = lag_end(_sum_low, t, 0.000, D, 0.10)
    r_c = lag_end(_sum_low, t, 0.035, D, 0.11)
    r_n = lag_end(_sum_low, t, 0.070, D, 0.12)
    r_l = lag_end(_sum_low, t, 0.110, D, 0.13)

    # Unfold front & back tripod feet cleanly out of narrow crouch into wide stance
    cl_b = max(0.0, r_b)
    f.extra['foot_front'] = (+28.0 * cl_b, 14.0 * bump(t, 0.14, 0.28, 0.44))
    f.extra['foot_back']  = (-20.0 * cl_b, 10.0 * bump(t, 0.18, 0.32, 0.48))

    f.P.add('body_root', x=+18.0 * r_b, y=-115.0 * cl_b)
    f.P.add('body_cage', r=+18.0 * r_c)
    f.P.add('gooseneck_base', r=+24.0 * r_n)
    f.P.add('gooseneck_mid',  r=+16.0 * r_n)
    f.P.add('snuffer_bell',   r=-22.0 * r_l + 12.0 * kick(t, 0.38, 3.2, 5.5) * (1.0 - end_idle))
    f.P.add('arm_shoulder',   r=-18.0 * r_c)
    f.P.add('arm_elbow',      r=-20.0 * r_n)
    set_claw_snip(f, -12.0 * cl_b + 8.0 * bump(t, 0.38, 0.50, 0.64))

    f.P.add('lantern_in_chain',  r=-24.0 * r_l + 14.0 * kick(t, 0.36, 2.8, 4.5) * (1.0 - end_idle))
    f.P.add('lantern_in_body',   r=-14.0 * r_l)
    f.P.add('lantern_out_chain', r=-30.0 * r_l + 18.0 * kick(t, 0.40, 2.0, 4.0) * (1.0 - end_idle))
    f.P.add('lantern_out_body',  r=-18.0 * r_l)
    f.P.add('banner_up_0', r=-14.0 * r_l)
    f.P.add('banner_up_1', r=-20.0 * r_l)
    f.P.add('banner_lo_0', r=-12.0 * r_l)
    f.P.add('banner_lo_1', r=-18.0 * r_l)

    fade_in = ease(seg(t, 0.0, 0.22))
    f.tint = (1.0, 1.0, 1.0, fade_in)
    wake_sy = key(t, (0.00, 0.08), (0.24, 0.10), (0.46, 1.12), (0.64, 1.00), (0.80, 1.00))
    set_eyes(f, dx=0.0, dy=0.0, sx=1.0, sy=wake_sy, alpha=ease(seg(t, 0.18, 0.38)))
    hide_all_vfx(f)
    return f


# ------------------------------------------------------------------
# 10. revive (0.80s, COLD_START) — Pushes Upright Off Collapsed Floor Stance as Eyes Flicker Open!
# ------------------------------------------------------------------
def anim_revive(t: float) -> Frame:
    f = Frame()
    D = 0.80
    end_idle = ease(seg(t, 0.62, D))
    idle_pose(f, 0.0, end_idle, fx=False)

    r_b = lag_end(_sum_low, t, 0.000, D, 0.10)
    r_c = lag_end(_sum_low, t, 0.040, D, 0.11)
    r_n = lag_end(_sum_low, t, 0.080, D, 0.12)
    r_l = lag_end(_sum_low, t, 0.120, D, 0.13)
    cl_b = max(0.0, r_b)

    f.extra['foot_front'] = (-42.0 * cl_b, 14.0 * bump(t, 0.22, 0.36, 0.52))
    f.extra['foot_mid']   = (+28.0 * cl_b, +10.0 * cl_b)
    f.extra['foot_back']  = (+34.0 * cl_b, 10.0 * bump(t, 0.26, 0.40, 0.56))

    f.P.add('body_root', x=-18.0 * cl_b, y=-168.0 * cl_b)
    f.P.add('body_cage', r=+44.0 * r_c)
    f.P.add('gooseneck_base', r=-10.0 * r_n)
    f.P.add('gooseneck_mid',  r=-6.0 * r_n)
    f.P.add('snuffer_bell',   r=-26.0 * r_l + 14.0 * kick(t, 0.40, 3.2, 5.2) * (1.0 - end_idle))
    f.P.add('arm_shoulder',   r=-44.0 * r_c)
    f.P.add('arm_elbow',      r=+8.0 * r_n)
    set_claw_snip(f, -12.0 * cl_b)

    f.P.add('back_crossbar',     r=+6.0 * cl_b)
    f.P.add('lantern_in_chain',  r=-46.0 * r_l + 16.0 * kick(t, 0.38, 2.8, 4.4) * (1.0 - end_idle))
    f.P.add('lantern_in_body',   r=-8.0 * r_l)
    f.P.add('lantern_out_chain', r=-48.0 * r_l + 20.0 * kick(t, 0.42, 2.0, 3.8) * (1.0 - end_idle))
    f.P.add('lantern_out_body',  r=-10.0 * r_l)
    f.P.add('banner_up_0', r=-26.0 * r_l)
    f.P.add('banner_up_1', r=-18.0 * r_l)
    f.P.add('banner_lo_0', r=-22.0 * r_l)
    f.P.add('banner_lo_1', r=-16.0 * r_l)

    # Pale yellow eyes flicker back open!
    flk = 1.0 - 0.50 * bump(t, 0.30, 0.35, 0.41)
    wake_a = clamp(ease(seg(t, 0.22, 0.48)) * flk)
    wake_sy = key(t, (0.00, 0.10), (0.24, 0.14), (0.48, 1.12), (0.64, 1.00), (0.80, 1.00))
    set_eyes(f, dx=0.0, dy=0.0, sx=1.0, sy=wake_sy, alpha=wake_a)
    hide_all_vfx(f)
    return f


FUNCS = {
    'idle_loop':  anim_idle,
    'cast':       anim_cast,
    'attack':     anim_attack,
    'dark_swipe': anim_dark_swipe,
    'stun':       anim_stun,
    'defend':     anim_defend,
    'hurt':       anim_hurt,
    'die':        anim_die,
    'summon':     anim_summon,
    'revive':     anim_revive,
}
