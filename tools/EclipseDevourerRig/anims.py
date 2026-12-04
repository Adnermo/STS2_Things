"""V5.5 Symmetric Dual-Wing 3D-Flap Bird Choreography for ThingsEclipseDevourer (衔日食影兽 — Act 3 Elite).

Exact C# & Event Contract (10 Spine Clips — MUST NOT BREAK):
  1.  `idle_loop`      (1.30s, loop=True)
  2.  `solar_bite`     (1.45s, loop=False, event `release` @ 0.58s)
  3.  `eclipse_ascend` (1.60s, loop=False, event `release` @ 0.68s)
  4.  `attack`         (1.35s, loop=False, event `hit` @ 0.52s)
  5.  `eclipse_rend`   (1.55s, loop=False, events `hit_1` @ 0.44s, `hit_2` @ 0.88s)
  6.  `solar_exhale`   (1.55s, loop=False, events `hit` @ 0.54s, `release` @ 0.96s)
  7.  `hurt`           (0.55s, loop=False)
  8.  `die`            (1.30s, loop=False)
  9.  `summon`         (0.80s, loop=False, COLD_START)
  10. `revive`         (0.80s, loop=False, COLD_START)

V5.5 True Symmetric Dual-Wing 3D Living Bird-Wing Flapping Architecture (50 Bones, 19 Slots):
  - Dual-Face Near Wing Edge-On Swap (`wing_near_upper`+`wing_near_lower` <-> `wing_near_down`, 8+8 bones)
  - Dual-Face Far/Background Wing Edge-On Swap (`wing_far_upper`+`wing_far_lower` <-> `wing_far_down`, 5+8 bones):
      * `far_down = False`: `wing_far_upper` + `wing_far_lower` (raised 11-o'clock towering condor wing)
      * `far_down = True`:  `wing_far_down` (atmospherically shaded downstroke wing sweeping deep down-left behind torso!)
      * At EVERY face swap (`u = 0.50` top turnover & `u = 0.96` bottom recovery in `idle_loop`, plus
        power-stroke swaps in action clips), BOTH wings compress razor-thin edge-on at matching angle,
        span, thickness, and shoulder anchor -> ZERO pop, true 3D inverted-V eagle downstroke dome!
  - Preserves ALL V5 signature near-wing, body/neck/swallow/talon/VFX choreography, gyroscopic 3-bone S-neck,
    +36px heavy aerodynamic heave, spreading tail rudder, and ±14px bounded inertial `eclipse_core`!
"""
from __future__ import annotations

import math
from rigutil import Frame, TAU, clamp, bump, hold, kick, ease, ease_out, ease_in, seg, key

ANIMS = {
    'idle_loop':      (1.30, True),
    'solar_bite':     (1.45, False),
    'eclipse_ascend': (1.60, False),
    'attack':         (1.35, False),
    'eclipse_rend':   (1.55, False),
    'solar_exhale':   (1.55, False),
    'hurt':           (0.55, False),
    'die':            (1.30, False),
    'summon':         (0.80, False),
    'revive':         (0.80, False),
}

EVENTS = {
    'solar_bite':     [('release', 0.58)],
    'eclipse_ascend': [('release', 0.68)],
    'attack':         [('hit', 0.52)],
    'eclipse_rend':   [('hit_1', 0.44), ('hit_2', 0.88)],
    'solar_exhale':   [('hit', 0.54), ('release', 0.96)],
}

COLD_START = ('summon', 'revive')

LAG_BODY = 0.000
LAG_RIB  = 0.032


# ------------------------------------------------------------------
# Shared Fluid-Kinematics & V5 Wing Helpers
# ------------------------------------------------------------------
def set_slot_rgba(f: Frame, slot: str, r: float = 1.0, g: float = 1.0, b: float = 1.0, a: float = 1.0) -> None:
    f.extra.setdefault('slot_rgba', {})[slot] = (r, g, b, clamp(a))


def set_wing_faces(f: Frame, near_down: bool, far_down: bool) -> None:
    """Explicitly select raised underside vs downstroke face for BOTH near and far wings on every frame."""
    sa = f.extra.setdefault('slot_att', {})
    if near_down:
        sa['wing_near_upper'] = None
        sa['wing_near_lower'] = None
        sa['wing_near_down']  = 'wing_near_down'
    else:
        sa['wing_near_upper'] = 'wing_near_upper'
        sa['wing_near_lower'] = 'wing_near_lower'
        sa['wing_near_down']  = None
    if far_down:
        sa['wing_far_upper'] = None
        sa['wing_far_lower'] = None
        sa['wing_far_down']  = 'wing_far_down'
    else:
        sa['wing_far_upper'] = 'wing_far_upper'
        sa['wing_far_lower'] = 'wing_far_lower'
        sa['wing_far_down']  = None


def hide_all_vfx(f: Frame) -> None:
    set_slot_rgba(f, 'fx_corona_ring', 1.0, 1.0, 1.0, 0.0)
    set_slot_rgba(f, 'fx_solar_bite', 1.0, 1.0, 1.0, 0.0)
    set_slot_rgba(f, 'fx_eclipse_slash', 1.0, 1.0, 1.0, 0.0)


def squash_stretch(amt: float) -> tuple[float, float]:
    """Volume-preserving ribcage breathing & impact elasticity (±0.038 max)."""
    a = clamp(amt, -0.038, 0.038)
    return (1.0 / (1.0 + a) - 1.0, a)


def pkey(u: float, *points) -> float:
    """C1-smooth periodic shape-preserving cubic Hermite spline on phase u in [0, 1)."""
    u = u % 1.0
    ext = (
        tuple((p[0] - 1.0, p[1]) for p in points)
        + tuple(points)
        + tuple((p[0] + 1.0, p[1]) for p in points)
    )
    return key(u, *ext)


def lag_w(fn, t: float, lag: float, D: float, fi: float = 0.05, fo: float = 0.11) -> float:
    w = hold(t, 0.0, fi, D - fo, D)
    if w <= 0.0:
        return 0.0
    return fn(t - lag) * w


def lag_end(fn, t: float, lag: float, D: float, fo: float = 0.11) -> float:
    w = 1.0 - ease(seg(t, D - fo, D))
    if w <= 0.0:
        return 0.0
    return fn(t - lag) * w


def core_inertia(fn_x, fn_y, t: float, env: float, gain_x: float = 0.24, gain_y: float = 0.24,
                 lag: float = 0.095, extra_x: float = 0.0, extra_y: float = 0.0) -> tuple[float, float]:
    """Physical inertial lag of detached `eclipse_core` inside the hollow ribcage, strictly bounded within ±14px."""
    if env <= 1e-6:
        return (0.0, 0.0)
    dx = (fn_x(t - lag) - fn_x(t)) * gain_x + extra_x
    dy = (fn_y(t - lag) - fn_y(t)) * gain_y + extra_y
    return (14.0 * math.tanh(dx / 14.0) * env, 14.0 * math.tanh(dy / 14.0) * env)


def apply_fx_corona(f: Frame, t: float, t_start: float, t_end: float,
                    alpha_peak: float = 0.98, scale_base: float = 1.20,
                    rot_deg: float = 0.0, pulse_amp: float = 0.09,
                    dx: float = 0.0, dy: float = 0.0,
                    rgb: tuple[float, float, float] = (1.0, 1.0, 1.0)) -> None:
    """Blazing molten-gold solar corona ring spinning dead-concentric around `eclipse_core` inside hollow chest."""
    if t < t_start or t > t_end:
        set_slot_rgba(f, 'fx_corona_ring', 1.0, 1.0, 1.0, 0.0)
        return
    a_in = ease_out(seg(t, t_start, min(t_start + 0.12, t_end)))
    a_out = 1.0 - ease(seg(t, max(t_start, t_end - 0.18), t_end))
    alpha = clamp(a_in * a_out * alpha_peak)
    set_slot_rgba(f, 'fx_corona_ring', rgb[0], rgb[1], rgb[2], alpha)
    sc = max(0.18, scale_base * (0.72 + 0.28 * a_in) * (1.0 + pulse_amp * math.sin(t * 20.0)))
    f.P.add('fx_corona_bone', x=dx, y=dy, r=rot_deg, sx=sc - 1.0, sy=sc - 1.0)


def apply_fx_solar_bite(f: Frame, t: float, t_start: float, t_peak: float, t_end: float,
                        from_beak: bool = True, offset: tuple[float, float] = (-24.0, +34.0),
                        drift: tuple[float, float] = (-40.0, +44.0),
                        rot0: float = -18.0, rot1: float = +10.0,
                        scale0: float = 0.44, scale1: float = 1.22) -> None:
    """Blazing golden-amber solar flame crest erupting right across the hooked eagle beak."""
    if t < t_start or t > t_end:
        set_slot_rgba(f, 'fx_solar_bite', 1.0, 1.0, 1.0, 0.0)
        return
    u = clamp((t - t_start) / max(t_end - t_start, 1e-4))
    a_in = ease_out(seg(t, t_start, t_peak))
    a_out = 1.0 - ease(seg(t, t_peak + 0.06, t_end))
    strobe = 0.92 + 0.08 * math.sin(t * 34.0)
    alpha = clamp(a_in * a_out * strobe)
    set_slot_rgba(f, 'fx_solar_bite', 1.0, 1.0, 1.0, alpha)
    sw = ease_out(u)
    sc = max(0.20, scale0 + (scale1 - scale0) * sw) * (1.0 - 0.16 * ease(seg(u, 0.72, 1.0)))
    rot = rot0 + (rot1 - rot0) * sw
    dx = offset[0] + drift[0] * sw
    dy = offset[1] + drift[1] * sw
    if from_beak:
        f.extra['bite_from_beak'] = (dx, dy)
        f.P.add('fx_solar_bite_bone', r=rot, sx=sc - 1.0, sy=sc - 1.0)
    else:
        f.P.add('fx_solar_bite_bone', x=dx, y=dy, r=rot, sx=sc - 1.0, sy=sc - 1.0)


def apply_fx_eclipse_slash(f: Frame, t: float, t_start: float, t_peak: float, t_end: float,
                           dx: float = -78.0, dy: float = -12.0,
                           rot0: float = -24.0, rot1: float = +30.0,
                           scale_x: float = 1.16, scale_y: float = 1.10) -> None:
    """Razor-sharp leftward C-curved obsidian & molten-gold dry-brush slash sweep."""
    if t < t_start or t > t_end:
        set_slot_rgba(f, 'fx_eclipse_slash', 1.0, 1.0, 1.0, 0.0)
        return
    u = clamp((t - t_start) / max(t_end - t_start, 1e-4))
    a_in = ease_out(seg(t, t_start, t_peak))
    a_out = 1.0 - ease(seg(t, t_peak + 0.04, t_end))
    alpha = clamp(a_in * a_out * 0.97)
    set_slot_rgba(f, 'fx_eclipse_slash', 1.0, 1.0, 1.0, alpha)
    sw = ease_out(u)
    rot = rot0 + (rot1 - rot0) * sw
    sx = max(0.20, scale_x * (0.56 + 0.62 * sw)) - 1.0
    sy = max(0.20, scale_y * (0.64 + 0.48 * math.sin(u * math.pi * 0.72))) - 1.0
    f.P.add('fx_eclipse_slash_bone', x=dx - 46.0 * sw, y=dy - 14.0 * sw, r=rot, sx=sx, sy=sy)


def apply_far_wing(f: Frame, env: float, sh_r: float = 0.0, sh_x: float = 0.0, sh_y: float = 0.0,
                   sh_sx: float = 1.0, sh_sy: float = 1.0, sh_shx: float = 0.0, sh_shy: float = 0.0,
                   wr_r: float = 0.0, wr_shx: float = 0.0,
                   p1: float = 0.0, p2: float = 0.0, p3: float = 0.0,
                   p_shx: float = 0.0) -> None:
    """Apply raised far/background condor wing (shoulder + wrist + 3 radial primary fan bones)."""
    f.P.add('wing_far_sh', r=sh_r * env, x=sh_x * env, y=sh_y * env,
            sx=(sh_sx - 1.0) * env, sy=(sh_sy - 1.0) * env,
            shx=sh_shx * env, shy=sh_shy * env)
    f.P.add('wing_far_wrist', r=wr_r * env, shx=wr_shx * env)
    f.P.add('wing_far_p1', r=p1 * env, shx=p_shx * env)
    f.P.add('wing_far_p2', r=p2 * env, shx=p_shx * 0.7 * env)
    f.P.add('wing_far_p3', r=p3 * env, shx=p_shx * 0.5 * env)


def apply_far_down(f: Frame, env: float, sh_r: float = 0.0, sh_x: float = 0.0, sh_y: float = 0.0,
                   sh_sx: float = 1.0, sh_sy: float = 1.0, sh_shx: float = 0.0, sh_shy: float = 0.0,
                   base_r: float = 0.0, sec_r: float = 0.0, sec_shx: float = 0.0,
                   wr_r: float = 0.0, wr_shx: float = 0.0,
                   p1: float = 0.0, p2: float = 0.0, p3: float = 0.0, p4: float = 0.0,
                   p_shx: float = 0.0) -> None:
    """Apply downstroke far/background condor wing (8 bones: arm + hanging secondaries + 4 radial primaries)."""
    f.P.add('wing_far_down_sh', r=sh_r * env, x=sh_x * env, y=sh_y * env,
            sx=(sh_sx - 1.0) * env, sy=(sh_sy - 1.0) * env,
            shx=sh_shx * env, shy=sh_shy * env)
    f.P.add('wing_far_down_base', r=base_r * env)
    f.P.add('wing_far_down_sec', r=sec_r * env, shx=sec_shx * env)
    f.P.add('wing_far_down_wrist', r=wr_r * env, shx=wr_shx * env)
    f.P.add('wing_far_down_p1', r=p1 * env, shx=p_shx * env)
    f.P.add('wing_far_down_p2', r=p2 * env, shx=p_shx * 0.85 * env)
    f.P.add('wing_far_down_p3', r=p3 * env, shx=p_shx * 0.70 * env)
    f.P.add('wing_far_down_p4', r=p4 * env, shx=p_shx * 0.55 * env)


def apply_near_up(f: Frame, env: float, sh_r: float = 0.0, sh_x: float = 0.0, sh_y: float = 0.0,
                  sh_sx: float = 1.0, sh_sy: float = 1.0, sh_shx: float = 0.0, sh_shy: float = 0.0,
                  el_r: float = 0.0, sec_r: float = 0.0, sec_shx: float = 0.0,
                  wr_r: float = 0.0, wr_shx: float = 0.0,
                  p1: float = 0.0, p2: float = 0.0, p3: float = 0.0, p4: float = 0.0,
                  p_shx: float = 0.0) -> None:
    """Apply raised underside near eagle wing (8 bones: arm + secondary curtain + 4 radial primaries)."""
    f.P.add('wing_near_sh', r=sh_r * env, x=sh_x * env, y=sh_y * env,
            sx=(sh_sx - 1.0) * env, sy=(sh_sy - 1.0) * env,
            shx=sh_shx * env, shy=sh_shy * env)
    f.P.add('wing_near_elbow', r=el_r * env)
    f.P.add('wing_near_sec', r=sec_r * env, shx=sec_shx * env)
    f.P.add('wing_near_wrist', r=wr_r * env, shx=wr_shx * env)
    f.P.add('wing_near_p1', r=p1 * env, shx=p_shx * env)
    f.P.add('wing_near_p2', r=p2 * env, shx=p_shx * 0.85 * env)
    f.P.add('wing_near_p3', r=p3 * env, shx=p_shx * 0.70 * env)
    f.P.add('wing_near_p4', r=p4 * env, shx=p_shx * 0.55 * env)


def apply_near_down(f: Frame, env: float, sh_r: float = 0.0, sh_x: float = 0.0, sh_y: float = 0.0,
                    sh_sx: float = 1.0, sh_sy: float = 1.0, sh_shx: float = 0.0, sh_shy: float = 0.0,
                    base_r: float = 0.0, sec_r: float = 0.0, sec_shx: float = 0.0,
                    wr_r: float = 0.0, wr_shx: float = 0.0,
                    p1: float = 0.0, p2: float = 0.0, p3: float = 0.0, p4: float = 0.0,
                    p_shx: float = 0.0) -> None:
    """Apply dorsal downstroke near eagle wing (8 bones: arm + hanging secondaries + 4 radial primaries)."""
    f.P.add('wing_down_sh', r=sh_r * env, x=sh_x * env, y=sh_y * env,
            sx=(sh_sx - 1.0) * env, sy=(sh_sy - 1.0) * env,
            shx=sh_shx * env, shy=sh_shy * env)
    f.P.add('wing_down_base', r=base_r * env)
    f.P.add('wing_down_sec', r=sec_r * env, shx=sec_shx * env)
    f.P.add('wing_down_wrist', r=wr_r * env, shx=wr_shx * env)
    f.P.add('wing_down_p1', r=p1 * env, shx=p_shx * env)
    f.P.add('wing_down_p2', r=p2 * env, shx=p_shx * 0.85 * env)
    f.P.add('wing_down_p3', r=p3 * env, shx=p_shx * 0.70 * env)
    f.P.add('wing_down_p4', r=p4 * env, shx=p_shx * 0.55 * env)


# ------------------------------------------------------------------
# 1. idle_loop (1.30s, loop=True) — V5 TRUE LIVING 3D-FLAP GIANT EAGLE WINGBEAT!
#    - u in [0.00, 0.50) [UP face]:
#        * 0.00..0.34: Rises cleanly out of bottom edge-on flip (sy 0.34 -> 1.05, r -12° -> +14°),
#          elbow leads upward while p1..p4 tuck narrow & droop trailing air and sec trails below!
#        * 0.34..0.42: TOP APEX full towering colossal wingspan (sy 1.05, p1..p4 fanned wide!).
#        * 0.42..0.50: Top turnover pronation -> leading edge pitches forward-down into camera plane,
#          compressing razor-thin edge-on (sy -> 0.24, r -> -10°, shx -> +13°, axis ~ +11°)!
#    - u in [0.50, 0.96) [DOWN face — EXACT EDGE-ON MATCH AT u=0.50!]:
#        * 0.50: Takes over in IDENTICAL thin edge-on blade (sy=0.24, r=+20°, shx=+2°, axis ~ +11°)!
#        * 0.50..0.82: MASSIVE DORSAL POWER DOWNSTROKE! Unfolds sy 0.24 -> 1.06 sweeping deep
#          forward-and-down across ribcage (r +20° -> -15°, x -14, y -10), while p1..p4 FAN WIDE
#          APART & BOW UPWARD in a 0.04s staggered wave against air load, and sec billows up!
#        * 0.82..0.96: Bottom recovery supination -> shoulder/elbow pull up-back first, compressing
#          razor-thin edge-on (sy -> 0.24, r -> +12°, shx -> -14°, axis ~ -9.5°)!
#    - u in [0.96, 1.00) [UP face — EXACT EDGE-ON MATCH AT u=0.96!]:
#        * Resumes at matching edge-on blade (sy=0.24, r=-16°, shx=-2°, axis ~ -9.5°) -> meets u=0.00!
#    - Simultaneous 3D far wing plunge behind torso (x=-22, y=-72, sx=0.40, sy=0.68, shx=+36°)!
#    - Heavy +36px aerodynamic heave (-10 -> +26), -4.8°..+3.6° ribcage pitch, spreading rudder tail!
# ------------------------------------------------------------------
_IDLE_T = 1.30


def idle_pose(f: Frame, t: float, strength: float = 1.0, fx: bool = True) -> None:
    if strength <= 1e-6 and not fx:
        return

    u = (t % _IDLE_T) / _IDLE_T
    is_down = (0.50 <= u < 0.96)

    # Heavy aerodynamic body lift (-10px upstroke -> +26px right behind power downstroke = +36px peak-to-peak!)
    ry = pkey(u, (0.00, +6.0), (0.20, -4.0), (0.42, -10.0), (0.56, -4.0), (0.72, +16.0), (0.84, +26.0), (0.94, +15.0))
    rx = pkey(u, (0.00, +4.0), (0.24, +9.0), (0.46, +6.0),  (0.68, -9.0), (0.84, -4.0),  (0.95, +1.5))
    f.P.add('body_root', x=rx * strength, y=ry * strength)

    # Ribcage pitch (-4.8° proud nose-up lift -> +3.6° nose-down glide) + breathing elasticity
    body_pitch = pkey(u, (0.00, -1.6), (0.26, +3.6), (0.46, +2.8), (0.68, -3.2), (0.82, -4.8), (0.94, -3.0))
    breath = pkey(u, (0.00, +0.20), (0.24, -0.80), (0.46, -1.00), (0.74, +1.00), (0.88, +0.65))
    dsx, dsy = squash_stretch(0.024 * breath * strength)
    f.P.add('body_ribcage', r=body_pitch * strength, sx=dsx, sy=dsy)

    # ---- RAISED UNDERSIDE NEAR WING (`near_up`: visible u in [0.00..0.50) & [0.96..1.00)) ----
    # Matches `near_down` pixel-exact at BOTH u=0.50 (r=-13°, sy=0.22, shx=+14°, x=+2, y=+6)
    # and u=0.96 (r=-18°, sy=0.21, shx=-4°, x=+4, y=+4)!
    nu_sh_r   = pkey(u, (0.00, -13.0), (0.14, +2.0),  (0.28, +11.0), (0.38, +14.0), (0.44, +4.0),
                        (0.50, -13.0), (0.74, -16.0), (0.96, -18.0))
    nu_sh_x   = pkey(u, (0.00, +5.0),  (0.24, +9.0),  (0.38, +6.0),  (0.50, +2.0),  (0.74, +3.0), (0.96, +4.0))
    nu_sh_y   = pkey(u, (0.00, +6.0),  (0.24, +14.0), (0.38, +12.0), (0.50, +6.0),  (0.74, +5.0), (0.96, +4.0))
    nu_sh_sx  = pkey(u, (0.00, 0.99),  (0.22, 0.97),  (0.38, 1.03),  (0.50, 0.99),  (0.74, 0.99), (0.96, 1.00))
    nu_sh_sy  = pkey(u, (0.00, 0.33),  (0.14, 0.68),  (0.26, 0.94),  (0.38, 1.05),  (0.45, 0.58),
                        (0.50, 0.22),  (0.74, 0.22),  (0.96, 0.21))
    nu_sh_shx = pkey(u, (0.00, +3.0),  (0.16, +12.0), (0.30, +4.0),  (0.38,  0.0),  (0.45, +9.0),
                        (0.50, +14.0), (0.74, +5.0),  (0.96, -4.0))
    nu_el_r   = pkey(u, (0.00, -4.0),  (0.18, +8.0),  (0.38, +6.0),  (0.50, -2.0),  (0.74, -4.0), (0.96, -5.0))
    nu_sec_r  = pkey(u, (0.00, -10.0), (0.18, -16.0), (0.34, +4.0),  (0.42, +8.0),  (0.50, +4.0), (0.96, -10.0))
    nu_sec_sh = pkey(u, (0.00, -6.0),  (0.18, -10.0), (0.38, +4.0),  (0.50, +6.0),  (0.96, -8.0))
    nu_wr_r   = pkey(u, (0.00, -8.0),  (0.16, -12.0), (0.30, -2.0),  (0.40, +3.0),  (0.50, -4.0), (0.96, -11.0))
    nu_wr_sh  = pkey(u, (0.00, -5.0),  (0.18, -10.0), (0.38, +2.0),  (0.50, +8.0),  (0.96, -8.0))

    # Radial primaries: tucked narrow & drooping on early upstroke (0.04..0.26) -> FANNED WIDE at top apex (0.34..0.44)!
    nu_p1 = pkey(u, (0.00, -11.0), (0.16, -15.0), (0.30, +4.0),  (0.39, +11.0), (0.50, +5.0),  (0.96, -13.0))
    nu_p2 = pkey(u, (0.00, -10.0), (0.19, -12.0), (0.33, +1.0),  (0.41, +4.0),  (0.50, +7.0),  (0.96, -12.0))
    nu_p3 = pkey(u, (0.00, -9.0),  (0.21, -8.0),  (0.35, -3.0),  (0.43, -4.0),  (0.50, +8.0),  (0.96, -11.0))
    nu_p4 = pkey(u, (0.00, -8.0),  (0.23, -5.0),  (0.37, -7.0),  (0.44, -11.0), (0.50, +9.0),  (0.96, -10.0))
    nu_psh = pkey(u, (0.00, -5.0), (0.18, -8.0),  (0.38, +2.0),  (0.50, +6.0),  (0.96, -7.0))

    apply_near_up(
        f, strength,
        sh_r=nu_sh_r, sh_x=nu_sh_x, sh_y=nu_sh_y, sh_sx=nu_sh_sx, sh_sy=nu_sh_sy, sh_shx=nu_sh_shx,
        el_r=nu_el_r, sec_r=nu_sec_r, sec_shx=nu_sec_sh,
        wr_r=nu_wr_r, wr_shx=nu_wr_sh,
        p1=nu_p1, p2=nu_p2, p3=nu_p3, p4=nu_p4, p_shx=nu_psh,
    )

    # ---- DORSAL DOWNSTROKE NEAR WING (`near_down`: visible u in [0.50..0.96)) ----
    # Pixel-exact top swap match at u=0.50 (r=+23°, sy=0.22, shx=+2°, x=+2, y=+6, base_r=+9°) ->
    # MASSIVE power downstroke sweep with shoulder condyle bolted cleanly to socket (x=-6, y=-4, r=-6.5°,
    # 25° eagle-finger primary splay bowing high against air load!) ->
    # Pixel-exact bottom swap match at u=0.96 (r=+15°, sy=0.21, shx=-10°, x=+4, y=+4, wr_r=-4°)!
    nd_sh_r   = pkey(u, (0.00, +17.0), (0.24, +20.0), (0.50, +23.0), (0.58, +10.0),
                        (0.68, -2.5),  (0.78, -6.5),  (0.86, -0.5),  (0.91, +8.0),  (0.96, +15.0))
    nd_sh_x   = pkey(u, (0.00, +3.0),  (0.24, +2.0),  (0.50, +2.0),  (0.64, -4.0),
                        (0.76, -6.0),  (0.86, -2.0),  (0.96, +4.0))
    nd_sh_y   = pkey(u, (0.00, +4.0),  (0.24, +5.0),  (0.50, +6.0),  (0.62,  0.0),
                        (0.76, -4.0),  (0.86,  0.0),  (0.96, +4.0))
    nd_sh_sx  = pkey(u, (0.00, 0.99),  (0.24, 0.99),  (0.50, 0.99),  (0.66, 1.03),
                        (0.78, 1.04),  (0.90, 0.99),  (0.96, 0.99))
    nd_sh_sy  = pkey(u, (0.00, 0.22),  (0.24, 0.22),  (0.50, 0.22),  (0.57, 0.64),
                        (0.66, 0.96),  (0.76, 1.02),  (0.84, 0.92),  (0.90, 0.52),  (0.96, 0.21))
    nd_sh_shx = pkey(u, (0.00, -7.0),  (0.24, -2.0),  (0.50, +2.0),  (0.60, +10.0),
                        (0.72, +4.0),  (0.84, -3.0),  (0.91, -7.0),  (0.96, -10.0))
    nd_base_r = pkey(u, (0.00, +5.0),  (0.24, +7.0),  (0.50, +9.0),  (0.66, +1.0),
                        (0.78, -2.0),  (0.88, +2.0),  (0.96, +5.0))
    nd_sec_r  = pkey(u, (0.00, -4.0),  (0.24, +4.0),  (0.50, +10.0), (0.64, +15.0),
                        (0.78, +12.0), (0.88, -2.0),  (0.96, -6.0))
    nd_sec_sh = pkey(u, (0.00, -4.0),  (0.24, +2.0),  (0.50, +6.0),  (0.66, +12.0),
                        (0.80, +6.0),  (0.92, -5.0),  (0.96, -7.0))
    nd_wr_r   = pkey(u, (0.00, -2.0),  (0.24, +1.0),  (0.50, +4.0),  (0.60, +12.0),
                        (0.74, +6.0),  (0.84, -2.0),  (0.96, -4.0))
    nd_wr_sh  = pkey(u, (0.00, -2.0),  (0.24, +1.0),  (0.50, +4.0),  (0.62, +10.0),
                        (0.78,  0.0),  (0.92, -4.0),  (0.96, -6.0))

    # Staggered 0.04s radial wave: 25° eagle-finger splay & upward bow under heavy air pressure!
    nd_p1 = pkey(u, (0.00, -4.0), (0.24, +3.0), (0.50, +8.0),  (0.61, +21.0), (0.74, +20.0), (0.85, +3.0),  (0.96, -5.0))
    nd_p2 = pkey(u, (0.00, -4.0), (0.24, +3.0), (0.50, +8.0),  (0.64, +15.0), (0.77, +13.0), (0.88,  0.0),  (0.96, -5.0))
    nd_p3 = pkey(u, (0.00, -5.0), (0.24, +2.0), (0.50, +7.0),  (0.67, +8.0),  (0.80, +5.0),  (0.90, -3.0),  (0.96, -6.0))
    nd_p4 = pkey(u, (0.00, -5.0), (0.24, +1.0), (0.50, +6.0),  (0.70, +1.0),  (0.82, -4.0),  (0.92, -6.0),  (0.96, -6.0))
    nd_psh = pkey(u, (0.00, -3.0), (0.24, +1.0), (0.50, +4.0), (0.64, +9.0),  (0.80,  0.0),  (0.96, -5.0))

    apply_near_down(
        f, strength,
        sh_r=nd_sh_r, sh_x=nd_sh_x, sh_y=nd_sh_y, sh_sx=nd_sh_sx, sh_sy=nd_sh_sy, sh_shx=nd_sh_shx,
        base_r=nd_base_r, sec_r=nd_sec_r, sec_shx=nd_sec_sh,
        wr_r=nd_wr_r, wr_shx=nd_wr_sh,
        p1=nd_p1, p2=nd_p2, p3=nd_p3, p4=nd_p4, p_shx=nd_psh,
    )

    # ---- RAISED FAR WING (`wing_far_up`: visible u in [0.00..0.50) & [0.96..1.00)) ----
    # Mirrors near wing 100%: rises out of bottom edge-on flip (u=0.96 @ ~171° -> 0.00) -> towering 11-o'clock
    # V-apex with fanned primaries (u=0.38) -> razor-thin horizontal-left blade @ u=0.50 (PCA ~163.6°)!
    wf_sh_r   = pkey(u, (0.00, +70.0), (0.14, +36.0), (0.26, +4.0),  (0.38, -14.0), (0.44, +24.0),
                        (0.48, +54.0), (0.50, +68.0), (0.74, +74.0), (0.96, +79.0))
    wf_sh_x   = pkey(u, (0.00, -2.0),  (0.14,  0.0),  (0.26, +2.0),  (0.38, +4.0),  (0.44, +2.0),
                        (0.50,  0.0),  (0.74, -1.0),  (0.96, -2.0))
    wf_sh_y   = pkey(u, (0.00, +3.0),  (0.14, +6.0),  (0.26, +10.0), (0.38, +12.0), (0.44, +8.0),
                        (0.50, +4.0),  (0.74, +3.0),  (0.96, +2.0))
    wf_sh_sx  = pkey(u, (0.00, 0.28),  (0.14, 0.64),  (0.26, 0.92),  (0.38, 1.05),  (0.44, 0.64),
                        (0.48, 0.34),  (0.50, 0.21),  (0.74, 0.21),  (0.96, 0.20))
    wf_sh_sy  = pkey(u, (0.00, 0.97),  (0.14, 0.99),  (0.26, 1.02),  (0.38, 1.04),  (0.44, 1.00),
                        (0.50, 0.98),  (0.74, 0.97),  (0.96, 0.96))
    wf_wr_r   = pkey(u, (0.00, +2.0),  (0.14, +10.0), (0.26, +2.0),  (0.38, -4.0),  (0.44, -5.0),
                        (0.50, -6.0),  (0.74, -4.0),  (0.96, -2.0))
    wf_wr_sh  = pkey(u, (0.00, +3.0),  (0.16, +8.0),  (0.38,  0.0),  (0.50, -4.0),  (0.96, +2.0))
    # Far radial primaries: tucked trailing on early lift -> fanned wide at 11-o'clock apex (0.38) -> aligned at swaps!
    wf_p1 = pkey(u, (0.00, +7.0), (0.14, +11.0), (0.26, +6.0), (0.38, +12.0), (0.44, +2.0), (0.50, -6.0), (0.74, 0.0), (0.96, +4.0))
    wf_p2 = pkey(u, (0.00, +7.0), (0.16, +9.0),  (0.28, +2.0), (0.39,  0.0),  (0.45, -2.0), (0.50, -6.0), (0.74, 0.0), (0.96, +5.0))
    wf_p3 = pkey(u, (0.00, +8.0), (0.18, +7.0),  (0.30, -3.0), (0.40, -11.0), (0.45, -6.0), (0.50, -6.0), (0.74, 0.0), (0.96, +6.0))
    wf_psh = pkey(u, (0.00, +3.0), (0.16, +6.0), (0.38, 0.0), (0.50, -4.0), (0.96, +2.0))

    apply_far_wing(
        f, strength,
        sh_r=wf_sh_r, sh_x=wf_sh_x, sh_y=wf_sh_y, sh_sx=wf_sh_sx, sh_sy=wf_sh_sy,
        wr_r=wf_wr_r, wr_shx=wf_wr_sh, p1=wf_p1, p2=wf_p2, p3=wf_p3, p_shx=wf_psh,
    )

    # ---- DOWNSTROKE FAR WING (`wing_far_down`: visible u in [0.50..0.96)) ----
    # Pixel-exact top handoff at u=0.50 (r=-20°, sy=0.22, shx=-4°, y=+10, PCA ~163.6°, 0.0° delta!) ->
    # MASSIVE SYMMETRIC FAR-WING POWER DOWNSTROKE sweeping deep down-left behind neck & chest (u=0.72..0.80) ->
    # Pixel-exact bottom recovery handoff at u=0.96 (r=-18°, sy=0.21, shx=+3°, y=+9, PCA ~171°)!
    fd_sh_r   = pkey(u, (0.00, -18.5), (0.24, -19.5), (0.50, -20.0), (0.58, -8.0),
                        (0.66, +3.0),  (0.76, +10.0), (0.84, +4.0),  (0.90, -8.0),  (0.96, -18.0))
    fd_sh_x   = pkey(u, (0.00, -1.0),  (0.24,  0.0),  (0.50,  0.0),  (0.58, -2.0),
                        (0.66, -4.0),  (0.76, -5.0),  (0.84, -3.0),  (0.96, -2.0))
    fd_sh_y   = pkey(u, (0.00, +9.0),  (0.24, +9.5),  (0.50, +10.0), (0.58, +4.0),
                        (0.66, -2.0),  (0.76, -5.0),  (0.84, -2.0),  (0.90, +4.0),  (0.96, +9.0))
    fd_sh_sx  = pkey(u, (0.00, 0.96),  (0.24, 0.96),  (0.50, 0.96),  (0.66, 1.03),
                        (0.76, 1.04),  (0.86, 1.00),  (0.96, 0.96))
    fd_sh_sy  = pkey(u, (0.00, 0.22),  (0.24, 0.22),  (0.50, 0.22),  (0.58, 0.66),
                        (0.66, 0.96),  (0.76, 1.04),  (0.84, 0.92),  (0.90, 0.50),  (0.96, 0.21))
    fd_sh_shx = pkey(u, (0.00, +2.0),  (0.24, -1.0),  (0.50, -4.0),  (0.58, -8.0),
                        (0.68, -4.0),  (0.78,  0.0),  (0.86, +3.0),  (0.96, +3.0))
    fd_base_r = pkey(u, (0.00, -2.0),  (0.24, -1.0),  (0.50,  0.0),  (0.60, -2.0),
                        (0.76, +2.0),  (0.88, -1.0),  (0.96, -2.0))
    fd_sec_r  = pkey(u, (0.00, +2.0),  (0.24, -2.0),  (0.50, -6.0),  (0.64, -15.0),
                        (0.76, -12.0), (0.86, -2.0),  (0.96, +3.0))
    fd_sec_sh = pkey(u, (0.00, +2.0),  (0.24, -1.0),  (0.50, -4.0),  (0.66, -10.0),
                        (0.78, -6.0),  (0.90, +2.0),  (0.96, +3.0))
    fd_wr_r   = pkey(u, (0.00, +1.0),  (0.24, -1.0),  (0.50, -4.0),  (0.60, -11.0),
                        (0.74, -6.0),  (0.84,  0.0),  (0.96, +1.0))
    fd_wr_sh  = pkey(u, (0.00, +1.0),  (0.24, -1.0),  (0.50, -4.0),  (0.62, -9.0),
                        (0.78,  0.0),  (0.92, +2.0),  (0.96, +2.0))

    # Staggered 0.04s radial wave: mirror of near wing — primaries fan wide & bow UPWARD-LEFT against air load!
    fd_p1 = pkey(u, (0.00, +2.0), (0.24, -3.0), (0.50, -8.0), (0.61, -21.0), (0.74, -20.0), (0.85, -4.0), (0.96, +2.0))
    fd_p2 = pkey(u, (0.00, +2.0), (0.24, -3.0), (0.50, -8.0), (0.64, -15.0), (0.77, -13.0), (0.88, -1.0), (0.96, +2.0))
    fd_p3 = pkey(u, (0.00, +3.0), (0.24, -2.0), (0.50, -7.0), (0.67, -8.0),  (0.80, -5.0),  (0.90, +1.0), (0.96, +3.0))
    fd_p4 = pkey(u, (0.00, +3.0), (0.24, -1.0), (0.50, -6.0), (0.70, -1.0),  (0.82, +3.0),  (0.92, +3.0), (0.96, +3.0))
    fd_psh = pkey(u, (0.00, +2.0), (0.24, -1.0), (0.50, -4.0), (0.64, -9.0), (0.80, 0.0), (0.96, +2.0))

    apply_far_down(
        f, strength,
        sh_r=fd_sh_r, sh_x=fd_sh_x, sh_y=fd_sh_y, sh_sx=fd_sh_sx, sh_sy=fd_sh_sy, sh_shx=fd_sh_shx,
        base_r=fd_base_r, sec_r=fd_sec_r, sec_shx=fd_sec_sh,
        wr_r=fd_wr_r, wr_shx=fd_wr_sh,
        p1=fd_p1, p2=fd_p2, p3=fd_p3, p4=fd_p4, p_shx=fd_psh,
    )

    # ---- LIVING GYROSCOPIC RAPTOR HEAD + S-NECK (counter-stabilizes +36px body heave!) ----
    lift_n = (ry - 8.0) / 18.0
    nk_wave = math.sin(TAU * (u - 0.14))
    nk0 = -body_pitch * 0.40 + 7.2 * lift_n + 2.2 * nk_wave
    nk1 = -body_pitch * 0.25 - 6.0 * lift_n - 2.8 * nk_wave
    nk2 = -body_pitch * 0.18 - 2.0 * lift_n + 1.0 * math.sin(TAU * (u - 0.28))
    hd  = -body_pitch * 0.22 + 0.8 * lift_n + 1.0 * math.sin(TAU * (u - 0.34))
    jaw = pkey(u, (0.00, +1.5), (0.26, -3.0), (0.48, -2.0), (0.74, +8.5), (0.86, +9.0))
    f.P.add('neck_0',     r=nk0 * strength)
    f.P.add('neck_1',     r=nk1 * strength)
    f.P.add('neck_2',     r=nk2 * strength)
    f.P.add('head_upper', r=hd * strength)
    f.P.add('jaw_lower',  r=jaw * strength)

    # ---- WEIGHTY ASYNCHRONOUS HARPY TALON PENDULUMS ----
    ln_h = pkey(u,               (0.00, +4.0), (0.26, -9.5), (0.46, -11.5), (0.74, +9.0), (0.86, +11.5))
    ln_k = pkey((u - 0.06) % 1., (0.00, +3.5), (0.26, -8.5), (0.46, -10.5), (0.74, +8.0), (0.86, +10.5))
    ln_a = pkey((u - 0.12) % 1., (0.00, +2.5), (0.26, -6.5), (0.46, -8.0),  (0.74, +6.5), (0.86, +8.0))

    uf_leg = (u - 0.085) % 1.0
    lf_h = pkey(uf_leg,               (0.00, +3.5), (0.26, -9.0), (0.46, -10.5), (0.74, +8.5), (0.86, +10.5))
    lf_k = pkey((uf_leg - 0.06) % 1., (0.00, +3.0), (0.26, -8.0), (0.46, -9.5),  (0.74, +7.5), (0.86, +9.5))
    lf_a = pkey((uf_leg - 0.12) % 1., (0.00, +2.0), (0.26, -6.0), (0.46, -7.5),  (0.74, +5.5), (0.86, +7.5))

    f.P.add('leg_near_hip',   r=(ln_h - 0.42 * body_pitch) * strength)
    f.P.add('leg_near_knee',  r=ln_k * strength)
    f.P.add('leg_near_ankle', r=ln_a * strength)
    f.P.add('leg_far_hip',    r=(lf_h - 0.42 * body_pitch) * strength)
    f.P.add('leg_far_knee',   r=lf_k * strength)
    f.P.add('leg_far_ankle',  r=lf_a * strength)

    # ---- 2.5D SPREADING TAIL RUDDER (sy -> 1.16 on lift, 0.88 on glide!) ----
    tl0   = pkey(u,               (0.00, +15.0), (0.26, +23.0), (0.48, +20.0), (0.74, +11.0), (0.86, +9.0))
    tl1   = pkey((u - 0.07) % 1., (0.00, +10.0), (0.26, +17.0), (0.48, +14.0), (0.74, +6.0),  (0.86, +4.0))
    tl_sy = pkey(u, (0.00, 1.00), (0.26, 0.88), (0.48, 0.90), (0.74, 1.13), (0.86, 1.16))
    tl_sx = pkey(u, (0.00, 1.00), (0.26, 0.94), (0.48, 0.95), (0.74, 1.04), (0.86, 1.06))
    f.P.add('tail_0', r=(tl0 - 0.35 * body_pitch) * strength, sx=(tl_sx - 1.0) * strength, sy=(tl_sy - 1.0) * strength)
    f.P.add('tail_1', r=tl1 * strength)

    # ---- INERTIAL FLOATING ECLIPSE_CORE (<= 14px, opposing the +36px body heave!) ----
    orb_y = pkey(u, (0.00, +3.0), (0.22, +8.5), (0.44, +10.5), (0.62, +4.0), (0.76, -9.5), (0.86, -11.0))
    orb_x = 4.2 * math.sin(TAU * (u - 0.16))
    orb_s = 0.052 * math.sin(2.0 * TAU * u - 0.45)
    f.P.add('eclipse_core', x=orb_x * strength, y=orb_y * strength, s=orb_s * strength)

    if fx:
        set_wing_faces(f, is_down, is_down)
        set_slot_rgba(f, 'eclipse_core', 1.0, 1.0, 1.0, 1.0)
        hide_all_vfx(f)


def anim_idle(t: float) -> Frame:
    f = Frame()
    idle_pose(f, t, 1.0, fx=True)
    return f


# ------------------------------------------------------------------
# 2. solar_bite (1.45s, event release @ 0.58s) — Dorsal Power Vault + Serpentine S-Coil & Throat Gulp Wave!
# ------------------------------------------------------------------
def _sb_rx(u: float) -> float:
    return key(u, (0.00, 0.0), (0.14, +24.0), (0.34, +6.0), (0.44, -24.0),
               (0.58, -76.0), (0.72, -32.0), (0.98, +8.0), (1.28, 0.0), (1.45, 0.0))


def _sb_ry(u: float) -> float:
    return key(u, (0.00, 0.0), (0.14, -16.0), (0.34, +48.0), (0.44, +72.0),
               (0.58, +60.0), (0.82, +48.0), (1.08, +20.0), (1.30, 0.0), (1.45, 0.0))


def _sb_rib_r(u: float) -> float:
    return key(u, (0.00, 0.0), (0.16, +8.0), (0.44, -16.0), (0.58, +8.0),
               (0.84, -14.0), (1.14, -3.0), (1.32, 0.0), (1.45, 0.0))


def anim_solar_bite(t: float) -> Frame:
    f = Frame()
    D = 1.45
    env = hold(t, 0.0, 0.07, 1.32, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    is_down = (0.22 <= t < 0.46)
    set_wing_faces(f, is_down, is_down)

    chomp_k = kick(t, 0.58, freq=5.5, damp=8.0) * hold(t, 0.55, 0.59, 1.08, 1.36)

    f.P.add('body_root',
            x=lag_w(_sb_rx, t, LAG_BODY, D, 0.05, 0.10) + 6.0 * chomp_k,
            y=lag_w(_sb_ry, t, LAG_BODY, D, 0.05, 0.10) - 4.5 * chomp_k)

    sq = key(t, (0.00, 0.0), (0.16, -0.030), (0.44, +0.034), (0.58, -0.034), (0.88, +0.026), (1.28, 0.0), (1.45, 0.0))
    dsx, dsy = squash_stretch(sq * env)
    f.P.add('body_ribcage', r=lag_w(_sb_rib_r, t, LAG_RIB, D, 0.05, 0.11) + 2.8 * chomp_k, sx=dsx, sy=dsy)

    # Raised near wing: quick upstroke -> edge-on swap @ 0.22 -> edge-on return @ 0.46 -> wide glide flare during swallow!
    nu_sh_r = key(t, (0.00, -13.0), (0.14, +14.0), (0.22, -13.0), (0.46, -18.0), (0.58, -10.0),
                     (0.84, +16.0), (1.12, +4.0),  (1.32, -13.0), (1.45, -13.0))
    nu_sy   = key(t, (0.00, 0.33),  (0.14, 1.04),  (0.22, 0.22),  (0.46, 0.21),  (0.58, 0.84),
                     (0.84, 1.06),  (1.14, 0.86),  (1.32, 0.33),  (1.45, 0.33))
    nu_shx  = key(t, (0.00, +3.0),  (0.14,  0.0),  (0.22, +14.0), (0.46, -4.0),  (0.58, +6.0),
                     (0.84,  0.0),  (1.14, +8.0),  (1.32, +3.0),  (1.45, +3.0))
    nu_el   = key(t, (0.00, -4.0),  (0.14, +6.0),  (0.22, -2.0),  (0.46, -4.0),  (0.60, -4.0),
                     (0.86, +7.0),  (1.16, -2.0),  (1.34, -4.0),  (1.45, -4.0))
    nu_wr   = key(t, (0.00, -7.0),  (0.14, +2.0),  (0.22, -4.0),  (0.46, -8.0),  (0.58, -8.0),
                     (0.86, +2.0),  (1.16, -6.0),  (1.34, -7.0),  (1.45, -7.0))
    nu_sec  = key(t, (0.00, -10.0), (0.14, +6.0),  (0.22, +4.0),  (0.46, -8.0),  (0.62, -10.0),
                     (0.88, +8.0),  (1.18, -6.0),  (1.34, -10.0), (1.45, -10.0))
    nu_fan  = key(t, (0.00, 0.0),   (0.14, 1.0),   (0.22, 0.0),   (0.46, 0.0),   (0.60, 0.2),
                     (0.86, 1.1),   (1.18, 0.3),   (1.34, 0.0),   (1.45, 0.0))
    apply_near_up(
        f, env,
        sh_r=nu_sh_r, sh_x=key(t, (0.0, 5.0), (0.14, 8.0), (0.22, 0.0), (0.46, 4.0), (0.84, 8.0), (1.32, 5.0), (1.45, 5.0)),
        sh_y=key(t, (0.0, 6.0), (0.14, 12.0), (0.22, 6.0), (0.46, 4.0), (0.84, 12.0), (1.32, 6.0), (1.45, 6.0)),
        sh_sy=nu_sy, sh_shx=nu_shx,
        el_r=nu_el, sec_r=nu_sec + 4.0 * chomp_k,
        wr_r=nu_wr - 3.5 * chomp_k,
        p1=-8.0 + 19.0 * nu_fan + 5.5 * chomp_k,
        p2=-7.0 + 11.0 * nu_fan + 4.5 * chomp_k,
        p3=-6.0 + 2.0 * nu_fan + 4.0 * chomp_k,
        p4=-5.0 - 7.0 * nu_fan + 3.5 * chomp_k,
    )

    # Dorsal downstroke vault (0.22..0.46s): powerful downward sweep hoisting bird +72px aloft (shoulder bolted on socket!)
    nd_sh_r = key(t, (0.00, 0.0),  (0.22, +23.0), (0.34, -14.0), (0.41, -2.0), (0.46, +15.0), (0.60, 0.0), (1.45, 0.0))
    nd_sy   = key(t, (0.00, 0.22), (0.22, 0.22),  (0.32, 1.04),  (0.39, 0.90), (0.46, 0.21),  (0.60, 0.22), (1.45, 0.22))
    nd_shx  = key(t, (0.00, 0.0),  (0.22, +2.0),  (0.30, +10.0), (0.38, -2.0), (0.46, -10.0), (0.60, 0.0), (1.45, 0.0))
    nd_x    = key(t, (0.00, 0.0),  (0.22, +2.0),  (0.34, -8.0),  (0.46, +4.0), (0.60, 0.0),   (1.45, 0.0))
    nd_y    = key(t, (0.00, 0.0),  (0.22, +6.0),  (0.34, -8.0),  (0.46, +4.0), (0.60, 0.0),   (1.45, 0.0))
    nd_bow  = bump(t, 0.22, 0.34, 0.46)
    apply_near_down(
        f, env,
        sh_r=nd_sh_r, sh_x=nd_x, sh_y=nd_y, sh_sy=nd_sy, sh_shx=nd_shx,
        base_r=key(t, (0.0, 0.0), (0.22, +6.0), (0.34, -8.0), (0.46, +4.0), (0.60, 0.0), (1.45, 0.0)),
        sec_r=key(t, (0.0, 0.0), (0.22, +10.0), (0.34, +16.0), (0.46, -10.0), (0.60, 0.0), (1.45, 0.0)),
        wr_r=key(t, (0.0, 0.0), (0.22, +4.0), (0.32, +12.0), (0.46, -10.0), (0.60, 0.0), (1.45, 0.0)),
        p1=-8.0 + 26.0 * nd_bow, p2=-9.0 + 20.0 * nd_bow, p3=-9.0 + 13.0 * nd_bow, p4=-10.0 + 6.0 * nd_bow,
        p_shx=10.0 * nd_bow,
    )

    # Far wing mirrors dual-wing vault: quick UP lift -> edge-on @ 0.22 -> DOWN power vault (0.22..0.46) -> towering UP swallow flare!
    wf_fan = bump(t, 0.06, 0.14, 0.22) + 1.1 * bump(t, 0.52, 0.84, 1.24)
    apply_far_wing(
        f, env,
        sh_r=key(t, (0.00, +70.0), (0.14, -14.0), (0.22, +68.0), (0.46, +79.0), (0.58, +18.0),
                    (0.84, -16.0), (1.14, +18.0), (1.32, +70.0), (1.45, +70.0)),
        sh_x=key(t, (0.00, -2.0),  (0.14, +4.0),  (0.22,  0.0),  (0.46, -2.0),  (0.84, +4.0),  (1.32, -2.0), (1.45, -2.0)),
        sh_y=key(t, (0.00, +3.0),  (0.14, +12.0), (0.22, +4.0),  (0.46, +2.0),  (0.84, +14.0), (1.32, +3.0), (1.45, +3.0)),
        sh_sx=key(t, (0.00, 0.28), (0.14, 1.04),  (0.22, 0.21),  (0.46, 0.20),  (0.58, 0.82),
                     (0.84, 1.06), (1.14, 0.82),  (1.32, 0.28),  (1.45, 0.28)),
        sh_sy=key(t, (0.00, 0.97), (0.14, 1.04),  (0.22, 0.98),  (0.46, 0.96),  (0.84, 1.05),  (1.32, 0.97), (1.45, 0.97)),
        wr_r=key(t, (0.00, +4.0),  (0.14, -4.0),  (0.22, -6.0),  (0.46, -4.0),  (0.84, -5.0),  (1.32, +4.0), (1.45, +4.0)) + 3.5 * chomp_k,
        p1=+6.0 + 10.0 * wf_fan - 12.0 * bump(t, 0.18, 0.22, 0.30) - 5.0 * chomp_k,
        p2=+6.0 - 6.0 * wf_fan - 12.0 * bump(t, 0.18, 0.22, 0.30) - 5.0 * chomp_k,
        p3=+6.0 - 16.0 * wf_fan - 12.0 * bump(t, 0.18, 0.22, 0.30) - 4.0 * chomp_k,
    )
    apply_far_down(
        f, env,
        sh_r=key(t, (0.00, -18.5), (0.22, -20.0), (0.34, +14.0), (0.41, +4.0),  (0.46, -18.0), (0.60, -18.5), (1.45, -18.5)),
        sh_x=key(t, (0.00, -1.0),  (0.22,  0.0),  (0.34, -6.0),  (0.46, -2.0),  (0.60, -1.0),  (1.45, -1.0)),
        sh_y=key(t, (0.00, +9.0),  (0.22, +10.0), (0.34, -6.0),  (0.46, +9.0),  (0.60, +9.0),  (1.45, +9.0)),
        sh_sx=key(t, (0.00, 0.96), (0.22, 0.96),  (0.34, 1.04),  (0.46, 0.96),  (0.60, 0.96),  (1.45, 0.96)),
        sh_sy=key(t, (0.00, 0.22), (0.22, 0.22),  (0.32, 1.04),  (0.39, 0.90),  (0.46, 0.21),  (0.60, 0.22),  (1.45, 0.22)),
        sh_shx=key(t, (0.00, +2.0), (0.22, -4.0), (0.30, -9.0),  (0.38,  0.0),  (0.46, +3.0),  (0.60, +2.0),  (1.45, +2.0)),
        base_r=key(t, (0.00, -3.0), (0.22, 0.0),  (0.34, +6.0),  (0.46, -4.0),  (0.60, -3.0),  (1.45, -3.0)),
        sec_r=key(t, (0.00, +4.0),  (0.22, -6.0), (0.34, -16.0), (0.46, +6.0),  (0.60, +4.0),  (1.45, +4.0)),
        wr_r=key(t, (0.00, +2.0),   (0.22, -4.0), (0.32, -12.0), (0.46, +4.0),  (0.60, +2.0),  (1.45, +2.0)),
        p1=+4.0 - 25.0 * nd_bow - 12.0 * bump(t, 0.16, 0.22, 0.28),
        p2=+4.0 - 19.0 * nd_bow - 12.0 * bump(t, 0.16, 0.22, 0.28),
        p3=+5.0 - 12.0 * nd_bow - 12.0 * bump(t, 0.16, 0.22, 0.28),
        p4=+5.0 - 5.0 * nd_bow - 11.0 * bump(t, 0.16, 0.22, 0.28),
        p_shx=-9.0 * nd_bow,
    )

    # SERPENTINE 3-BONE S-COIL (0.44s) -> 0.10s VIPER WHIP-STRIKE (0.58s) -> TRAVELLING THROAT SWALLOW WAVE (0.64..1.20s)!
    gulp_2 = bump(t, 0.62, 0.73, 0.88)
    gulp_1 = bump(t, 0.72, 0.85, 1.02)
    gulp_0 = bump(t, 0.84, 0.97, 1.15)

    nk0 = key(t, (0.00, 0.0), (0.20, -10.0), (0.44, -22.0), (0.51, +2.0),  (0.58, +8.0),  (0.78, -20.0), (0.97, -12.0), (1.28, 0.0), (1.45, 0.0))
    nk1 = key(t, (0.00, 0.0), (0.22, +10.0), (0.44, +20.0), (0.54, -4.0),  (0.58, -12.0), (0.78, +16.0), (0.86, +20.0), (1.02, +10.0), (1.28, 0.0), (1.45, 0.0))
    nk2 = key(t, (0.00, 0.0), (0.24, +6.0),  (0.44, +12.0), (0.55, +4.0),  (0.58, -4.0),  (0.73, +14.0), (0.92, -6.0),  (1.28, 0.0), (1.45, 0.0))
    hd  = key(t, (0.00, 0.0), (0.22, -8.0),  (0.44, -18.0), (0.53, -10.0), (0.58, +10.0), (0.80, -26.0), (1.04, -16.0), (1.28, 0.0), (1.45, 0.0))
    jaw = key(t, (0.00, 0.0), (0.20, +16.0), (0.44, +34.0), (0.52, +34.0), (0.58, -24.0), (0.80, -20.0), (1.04, -10.0), (1.28, 0.0), (1.45, 0.0))

    f.P.add('neck_0',     r=(nk0 + 8.0 * gulp_0) * env, s=0.145 * gulp_0 * env)
    f.P.add('neck_1',     r=(nk1 - 8.5 * gulp_1) * env, s=0.160 * gulp_1 * env)
    f.P.add('neck_2',     r=(nk2 + 9.0 * gulp_2) * env, s=0.145 * gulp_2 * env)
    f.P.add('head_upper', r=hd * env + 4.0 * chomp_k)
    f.P.add('jaw_lower',  r=jaw * env - 3.5 * chomp_k)

    leg_n = key(t, (0.00, 0.0), (0.36, +18.0), (0.58, -14.0), (0.88, +10.0), (1.30, 0.0), (1.45, 0.0))
    leg_f = key(t, (0.00, 0.0), (0.32, +16.0), (0.55, -12.0), (0.84, +8.0),  (1.28, 0.0), (1.45, 0.0))
    f.P.add('leg_near_hip',   r=leg_n * env)
    f.P.add('leg_near_knee',  r=leg_n * 1.10 * env)
    f.P.add('leg_near_ankle', r=-leg_n * 0.55 * env)
    f.P.add('leg_far_hip',    r=leg_f * env)
    f.P.add('leg_far_knee',   r=leg_f * 1.05 * env)
    f.P.add('leg_far_ankle',  r=-leg_f * 0.50 * env)

    tl    = key(t, (0.00, 0.0), (0.36, +2.0), (0.58, +22.0), (0.88, +6.0), (1.32, 0.0), (1.45, 0.0))
    tl_sy = key(t, (0.00, 1.0), (0.36, 1.12), (0.58, 0.88),  (0.88, 1.12), (1.32, 1.0), (1.45, 1.0))
    f.P.add('tail_0', r=(tl + 4.5 * chomp_k) * env, sx=(tl_sy - 1.0) * 0.4 * env, sy=(tl_sy - 1.0) * env)
    f.P.add('tail_1', r=(tl * 0.85 + 8.0 * chomp_k) * env)

    core_sw = key(t, (0.00, 0.0), (0.44, -0.10), (0.64, +0.06), (0.86, +0.16), (1.02, +0.32), (1.28, 0.0), (1.45, 0.0))
    cx, cy = core_inertia(_sb_rx, _sb_ry, t, env, gain_x=0.22, gain_y=0.22,
                          extra_y=+6.0 * gulp_0 - 4.0 * bump(t, 0.94, 1.04, 1.26))
    f.P.add('eclipse_core', x=cx, y=cy, s=core_sw * env)
    set_slot_rgba(f, 'eclipse_core', 1.0, 1.0, 1.0, 1.0)

    set_slot_rgba(f, 'fx_eclipse_slash', 1.0, 1.0, 1.0, 0.0)
    apply_fx_solar_bite(f, t, 0.50, 0.59, 0.84, from_beak=True, offset=(-22.0, +34.0), drift=(-30.0, +24.0),
                        rot0=-22.0, rot1=+10.0, scale0=0.48, scale1=1.22)
    apply_fx_corona(f, t, 0.78, 1.34, alpha_peak=0.88, scale_base=1.28,
                    rot_deg=200.0 * seg(t, 0.78, 1.34), pulse_amp=0.09)
    return f


# ------------------------------------------------------------------
# 3. eclipse_ascend (1.60s, event release @ 0.68s) — Dorsal Eagle Mantling Cloak -> Imperial Full-Span Explosion!
# ------------------------------------------------------------------
def _ea_rx(u: float) -> float:
    return key(u, (0.00, 0.0), (0.34, +24.0), (0.52, +28.0), (0.68, -22.0), (1.16, -14.0), (1.46, 0.0), (1.60, 0.0))


def _ea_ry(u: float) -> float:
    return key(u, (0.00, 0.0), (0.34, -30.0), (0.52, -34.0), (0.68, +74.0), (1.16, +58.0), (1.46, 0.0), (1.60, 0.0))


def _ea_rib_r(u: float) -> float:
    return key(u, (0.00, 0.0), (0.36, +12.0), (0.52, +14.0), (0.68, -14.0), (1.18, -10.0), (1.46, 0.0), (1.60, 0.0))


def anim_eclipse_ascend(t: float) -> Frame:
    f = Frame()
    D = 1.60
    env = hold(t, 0.0, 0.07, 1.46, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    # Twin-winged dark cloak mantle (0.18..0.56s) -> clean edge-on explosion @ 0.56s into towering imperial span!
    is_down = (0.18 <= t < 0.56)
    set_wing_faces(f, is_down, is_down)

    burst_k = kick(t, 0.68, freq=5.2, damp=6.8) * hold(t, 0.65, 0.69, 1.30, 1.54)
    tremor  = hold(t, 0.68, 0.78, 1.24, 1.44) * math.sin(t * 46.0)

    f.P.add('body_root',
            x=lag_w(_ea_rx, t, LAG_BODY, D, 0.05, 0.10) + 4.5 * burst_k,
            y=lag_w(_ea_ry, t, LAG_BODY, D, 0.05, 0.10) + 4.5 * burst_k)

    sq = key(t, (0.00, 0.0), (0.50, -0.036), (0.68, +0.038), (1.18, +0.022), (1.46, 0.0), (1.60, 0.0))
    dsx, dsy = squash_stretch(sq * env)
    f.P.add('body_ribcage', r=lag_w(_ea_rib_r, t, LAG_RIB, D, 0.05, 0.10) + 2.8 * burst_k + 1.3 * tremor, sx=dsx, sy=dsy)

    # Raised near wing: pre-mantle edge-on @ 0.18 -> EXPLODES @ 0.56 -> 0.68 towering imperial full-span with splayed fingers!
    nu_sh_r = key(t, (0.00, -13.0), (0.10, +4.0),  (0.18, -13.0), (0.56, -18.0), (0.66, +22.0),
                     (0.84, +18.0), (1.18, +14.0), (1.46, -13.0), (1.60, -13.0))
    nu_sy   = key(t, (0.00, 0.33),  (0.10, 0.72),  (0.18, 0.22),  (0.56, 0.21),  (0.68, 1.08),
                     (1.18, 1.05),  (1.46, 0.33),  (1.60, 0.33))
    nu_sx   = key(t, (0.00, 0.99),  (0.18, 0.99),  (0.56, 1.00),  (0.68, 1.05),  (1.18, 1.04),
                     (1.46, 0.99),  (1.60, 0.99))
    nu_shx  = key(t, (0.00, +3.0),  (0.18, +14.0), (0.56, -4.0),  (0.68,  0.0),  (1.18,  0.0),
                     (1.46, +3.0),  (1.60, +3.0))
    nu_el   = key(t, (0.00, -4.0),  (0.18, -2.0),  (0.56, -4.0),  (0.68, +8.0),  (1.18, +6.0),
                     (1.46, -4.0),  (1.60, -4.0))
    nu_wr   = key(t, (0.00, -7.0),  (0.18, -4.0),  (0.56, -8.0),  (0.70, +4.0),  (1.20, +2.0),
                     (1.46, -7.0),  (1.60, -7.0))
    nu_sec  = key(t, (0.00, -10.0), (0.18, +4.0),  (0.56, -8.0),  (0.70, +10.0), (1.20, +8.0),
                     (1.46, -10.0), (1.60, -10.0))
    fan_imp = hold(t, 0.60, 0.70, 1.18, 1.44)
    apply_near_up(
        f, env,
        sh_r=nu_sh_r + 3.5 * burst_k,
        sh_x=key(t, (0.0, 5.0), (0.18, 0.0), (0.56, 4.0), (0.68, +10.0), (1.18, +8.0), (1.46, 5.0), (1.60, 5.0)),
        sh_y=key(t, (0.0, 6.0), (0.18, 6.0), (0.56, 4.0), (0.68, +16.0), (1.18, +12.0), (1.46, 6.0), (1.60, 6.0)),
        sh_sx=nu_sx, sh_sy=nu_sy, sh_shx=nu_shx,
        el_r=nu_el, sec_r=nu_sec + 4.0 * burst_k, wr_r=nu_wr + 4.0 * burst_k,
        p1=-8.0 + 22.0 * fan_imp + 7.5 * burst_k,
        p2=-7.0 + 11.0 * fan_imp + 5.5 * burst_k,
        p3=-6.0 - 1.0 * fan_imp + 4.5 * burst_k,
        p4=-5.0 - 11.0 * fan_imp + 3.5 * burst_k,
    )

    # Dorsal dark eagle-mantling cloak (0.18..0.56s): wraps torso with shoulder bolted to socket -> edge-on burst @ 0.56s!
    nd_sh_r = key(t, (0.00, 0.0),  (0.18, +23.0), (0.34, -14.0), (0.48, -20.0), (0.56, +15.0), (0.68, 0.0), (1.60, 0.0))
    nd_sy   = key(t, (0.00, 0.22), (0.18, 0.22),  (0.32, 0.96),  (0.46, 0.92),  (0.56, 0.21),  (0.68, 0.22), (1.60, 0.22))
    nd_sx   = key(t, (0.00, 1.00), (0.18, 0.99),  (0.42, 0.90),  (0.56, 0.99),  (0.68, 1.00),  (1.60, 1.00))
    nd_shx  = key(t, (0.00, 0.0),  (0.18, +2.0),  (0.38, -12.0), (0.48, -14.0), (0.56, -10.0), (0.68, 0.0), (1.60, 0.0))
    nd_x    = key(t, (0.00, 0.0),  (0.18, +2.0),  (0.42, -9.0),  (0.56, +4.0),  (0.68, 0.0),   (1.60, 0.0))
    nd_y    = key(t, (0.00, 0.0),  (0.18, +6.0),  (0.42, -5.0),  (0.56, +4.0),  (0.68, 0.0),   (1.60, 0.0))
    cloak = hold(t, 0.20, 0.34, 0.48, 0.56)
    apply_near_down(
        f, env,
        sh_r=nd_sh_r, sh_x=nd_x, sh_y=nd_y, sh_sx=nd_sx, sh_sy=nd_sy, sh_shx=nd_shx,
        base_r=key(t, (0.0, 0.0), (0.18, +6.0), (0.44, -10.0), (0.56, +4.0), (0.68, 0.0), (1.60, 0.0)),
        sec_r=-12.0 * cloak + 8.0 * bump(t, 0.14, 0.18, 0.26),
        wr_r=-14.0 * cloak - 10.0 * bump(t, 0.48, 0.56, 0.64),
        p1=-10.0 * cloak, p2=-12.0 * cloak, p3=-14.0 * cloak, p4=-15.0 * cloak,
    )

    # Far wing mirrors twin-winged obsidian mantle cloak (0.18..0.56s) -> explodes open into towering imperial full-span!
    wf_imp = hold(t, 0.60, 0.70, 1.18, 1.44)
    apply_far_wing(
        f, env,
        sh_r=key(t, (0.00, +70.0), (0.10, +24.0), (0.18, +68.0), (0.56, +79.0), (0.68, -22.0),
                    (0.84, -18.0), (1.18, -14.0), (1.46, +70.0), (1.60, +70.0)) - 3.5 * burst_k,
        sh_x=key(t, (0.00, -2.0),  (0.18,  0.0),  (0.56, -2.0),  (0.68, +6.0),  (1.18, +5.0),  (1.46, -2.0), (1.60, -2.0)),
        sh_y=key(t, (0.00, +3.0),  (0.18, +4.0),  (0.56, +2.0),  (0.68, +18.0), (1.18, +14.0), (1.46, +3.0), (1.60, +3.0)),
        sh_sx=key(t, (0.00, 0.28), (0.10, 0.68),  (0.18, 0.21),  (0.56, 0.20),  (0.68, 1.08),
                     (1.18, 1.06), (1.46, 0.28),  (1.60, 0.28)),
        sh_sy=key(t, (0.00, 0.97), (0.18, 0.98),  (0.56, 0.96),  (0.68, 1.07),  (1.18, 1.05),  (1.46, 0.97), (1.60, 0.97)),
        wr_r=key(t, (0.00, +4.0),  (0.18, -6.0),  (0.56, -4.0),  (0.70, -6.0),  (1.20, -4.0),  (1.46, +4.0), (1.60, +4.0)) - 4.0 * burst_k,
        p1=+6.0 + 8.0 * wf_imp - 12.0 * bump(t, 0.14, 0.18, 0.24) - 5.0 * burst_k,
        p2=+6.0 - 6.0 * wf_imp - 12.0 * bump(t, 0.14, 0.18, 0.24) - 4.5 * burst_k,
        p3=+6.0 - 17.0 * wf_imp - 12.0 * bump(t, 0.14, 0.18, 0.24) - 4.0 * burst_k,
    )
    apply_far_down(
        f, env,
        sh_r=key(t, (0.00, -18.5), (0.18, -20.0), (0.34, +11.0), (0.46, +14.0), (0.56, -18.0), (0.68, -18.5), (1.60, -18.5)),
        sh_x=key(t, (0.00, -1.0),  (0.18,  0.0),  (0.42, -12.0), (0.56, -2.0),  (0.68, -1.0),  (1.60, -1.0)),
        sh_y=key(t, (0.00, +9.0),  (0.18, +10.0), (0.42, -4.0),  (0.56, +9.0),  (0.68, +9.0),  (1.60, +9.0)),
        sh_sx=key(t, (0.00, 0.96), (0.18, 0.96),  (0.42, 0.97),  (0.56, 0.96),  (0.68, 0.96),  (1.60, 0.96)),
        sh_sy=key(t, (0.00, 0.22), (0.18, 0.22),  (0.32, 0.98),  (0.46, 0.96),  (0.56, 0.21),  (0.68, 0.22),  (1.60, 0.22)),
        sh_shx=key(t, (0.00, +2.0), (0.18, -4.0), (0.38, +6.0),  (0.48, +8.0),  (0.56, +3.0),  (0.68, +2.0),  (1.60, +2.0)),
        base_r=key(t, (0.00, -2.0), (0.18, 0.0),  (0.44, +6.0),  (0.56, -2.0),  (0.68, -2.0),  (1.60, -2.0)),
        sec_r=+8.0 * cloak - 6.0 * bump(t, 0.14, 0.18, 0.26) + 3.0 * bump(t, 0.50, 0.56, 0.64),
        wr_r=+9.0 * cloak - 4.0 * bump(t, 0.14, 0.18, 0.26) + 1.0 * bump(t, 0.50, 0.56, 0.64),
        p1=+8.0 * cloak - 8.0 * bump(t, 0.14, 0.18, 0.26) + 2.0 * bump(t, 0.50, 0.56, 0.64),
        p2=+9.0 * cloak - 8.0 * bump(t, 0.14, 0.18, 0.26) + 2.0 * bump(t, 0.50, 0.56, 0.64),
        p3=+10.0 * cloak - 7.0 * bump(t, 0.14, 0.18, 0.26) + 3.0 * bump(t, 0.50, 0.56, 0.64),
        p4=+11.0 * cloak - 6.0 * bump(t, 0.14, 0.18, 0.26) + 3.0 * bump(t, 0.50, 0.56, 0.64),
    )

    # Real Avian S-Tuck (0.48s) -> Majestic Curved Crane Skyward Arch (0.68s, ZERO broomstick!)
    nk0 = key(t, (0.00, 0.0), (0.48, +16.0), (0.68, -22.0), (1.18, -16.0), (1.46, 0.0), (1.60, 0.0))
    nk1 = key(t, (0.00, 0.0), (0.50, -12.0), (0.69, +9.0),  (1.20, +7.0),  (1.47, 0.0), (1.60, 0.0))
    nk2 = key(t, (0.00, 0.0), (0.51, +10.0), (0.70, -6.0),  (1.20, -4.0),  (1.47, 0.0), (1.60, 0.0))
    hd  = key(t, (0.00, 0.0), (0.50, +8.0),  (0.68, -18.0), (1.18, -14.0), (1.47, 0.0), (1.60, 0.0))
    jaw = key(t, (0.00, 0.0), (0.48, -20.0), (0.68, +34.0), (1.18, +28.0), (1.46, 0.0), (1.60, 0.0))
    f.P.add('neck_0',     r=nk0 * env)
    f.P.add('neck_1',     r=nk1 * env)
    f.P.add('neck_2',     r=nk2 * env)
    f.P.add('head_upper', r=hd * env - 3.0 * burst_k + 1.6 * tremor)
    f.P.add('jaw_lower',  r=jaw * env + 3.5 * burst_k + 2.0 * tremor)

    lg = key(t, (0.00, 0.0), (0.50, -24.0), (0.68, +22.0), (1.18, +16.0), (1.46, 0.0), (1.60, 0.0))
    f.P.add('leg_near_hip',   r=lg * env)
    f.P.add('leg_near_knee',  r=lg * 1.05 * env)
    f.P.add('leg_near_ankle', r=-lg * 0.55 * env)
    f.P.add('leg_far_hip',    r=lg * 0.88 * env)
    f.P.add('leg_far_knee',   r=lg * 0.96 * env)
    f.P.add('leg_far_ankle',  r=-lg * 0.48 * env)

    tl    = key(t, (0.00, 0.0), (0.50, +2.0), (0.68, +20.0), (1.20, +16.0), (1.48, 0.0), (1.60, 0.0))
    tl_sy = key(t, (0.00, 1.0), (0.50, 0.86), (0.68, 1.15),  (1.20, 1.12),  (1.48, 1.0), (1.60, 1.0))
    f.P.add('tail_0', r=(tl + 5.5 * burst_k) * env, sx=(tl_sy - 1.0) * 0.4 * env, sy=(tl_sy - 1.0) * env)
    f.P.add('tail_1', r=(tl * 0.85 + 9.0 * burst_k) * env)

    core_s = key(t, (0.00, 0.0), (0.48, -0.26), (0.68, +0.36), (1.18, +0.30), (1.46, 0.0), (1.60, 0.0))
    cx, cy = core_inertia(_ea_rx, _ea_ry, t, env, gain_x=0.24, gain_y=0.22)
    f.P.add('eclipse_core', x=cx, y=cy, s=core_s * env + 0.04 * abs(tremor))
    set_slot_rgba(f, 'eclipse_core', 1.0, 1.0, 1.0, 1.0)

    set_slot_rgba(f, 'fx_eclipse_slash', 1.0, 1.0, 1.0, 0.0)
    cor_sc = key(t, (0.58, 0.72), (0.68, 1.50), (1.22, 1.42), (1.55, 0.90))
    apply_fx_corona(f, t, 0.60, 1.55, alpha_peak=1.00, scale_base=cor_sc,
                    rot_deg=360.0 * seg(t, 0.60, 1.55), pulse_amp=0.09)
    apply_fx_solar_bite(f, t, 0.62, 0.72, 1.24, from_beak=True, offset=(-20.0, +12.0), drift=(-32.0, +30.0),
                        rot0=-38.0, rot1=-8.0, scale0=0.52, scale1=1.24)
    return f


# ------------------------------------------------------------------
# 4. attack (1.35s, event hit @ 0.52s) — High Flare -> Falcon Stoop -> Heavy Dorsal Braking Power Stroke!
# ------------------------------------------------------------------
def _atk_rx(u: float) -> float:
    return key(u, (0.00, 0.0), (0.16, +42.0), (0.38, +64.0), (0.42, +48.0),
               (0.52, -106.0), (0.66, -78.0), (0.94, -22.0), (1.16, +8.0), (1.28, 0.0), (1.35, 0.0))


def _atk_ry(u: float) -> float:
    return key(u, (0.00, 0.0), (0.18, +30.0), (0.38, +46.0), (0.43, +26.0),
               (0.52, -32.0), (0.68, -16.0), (0.96, +24.0), (1.18, +4.0), (1.28, 0.0), (1.35, 0.0))


def _atk_rib_r(u: float) -> float:
    return key(u, (0.00, 0.0), (0.38, -14.0), (0.42, -7.0), (0.52, +13.0),
               (0.70, +6.0), (0.96, -10.0), (1.20, 0.0), (1.35, 0.0))


def anim_attack(t: float) -> Frame:
    f = Frame()
    D = 1.35
    env = hold(t, 0.0, 0.07, 1.22, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    # Dual-wing falcon stoop + heavy braking power beat (0.40..0.76s)!
    is_down = (0.40 <= t < 0.76)
    set_wing_faces(f, is_down, is_down)

    hit_k = kick(t, 0.52, freq=5.2, damp=8.0) * hold(t, 0.49, 0.53, 1.04, 1.28)

    f.P.add('body_root',
            x=lag_w(_atk_rx, t, LAG_BODY, D, 0.05, 0.09) + 7.5 * hit_k,
            y=lag_w(_atk_ry, t, LAG_BODY, D, 0.05, 0.09) - 3.5 * hit_k)

    sq = key(t, (0.00, 0.0), (0.38, -0.036), (0.52, +0.036), (0.68, -0.022), (1.14, 0.0), (1.35, 0.0))
    dsx, dsy = squash_stretch(sq * env)
    f.P.add('body_ribcage', r=lag_w(_atk_rib_r, t, LAG_RIB, D, 0.05, 0.10) + 2.6 * hit_k, sx=dsx, sy=dsy)

    # Raised near wing: high-right flare coil (0.30s) -> edge-on @ 0.40 -> return @ 0.76 -> wide braking flare (0.96s)!
    nu_sh_r = key(t, (0.00, -13.0), (0.28, +18.0), (0.40, -13.0), (0.76, -18.0), (0.96, +18.0), (1.22, -13.0), (1.35, -13.0))
    nu_sy   = key(t, (0.00, 0.33),  (0.28, 1.05),  (0.40, 0.22),  (0.76, 0.21),  (0.96, 1.07),  (1.22, 0.33),  (1.35, 0.33))
    nu_shx  = key(t, (0.00, +3.0),  (0.28,  0.0),  (0.40, +14.0), (0.76, -4.0),  (0.96,  0.0),  (1.22, +3.0),  (1.35, +3.0))
    nu_fan  = bump(t, 0.14, 0.28, 0.39) + 1.1 * bump(t, 0.80, 0.96, 1.20)
    apply_near_up(
        f, env,
        sh_r=nu_sh_r, sh_x=key(t, (0.0, 5.0), (0.28, 10.0), (0.40, 0.0), (0.76, 4.0), (0.96, 8.0), (1.22, 5.0), (1.35, 5.0)),
        sh_y=key(t, (0.0, 6.0), (0.28, 14.0), (0.40, 6.0), (0.76, 4.0), (0.96, 14.0), (1.22, 6.0), (1.35, 6.0)),
        sh_sy=nu_sy, sh_shx=nu_shx,
        el_r=key(t, (0.0, -4.0), (0.28, +8.0), (0.40, -2.0), (0.76, -4.0), (0.96, +8.0), (1.22, -4.0), (1.35, -4.0)),
        sec_r=-8.0 + 16.0 * nu_fan,
        wr_r=-6.0 + 9.0 * nu_fan - 3.0 * hit_k,
        p1=-8.0 + 19.0 * nu_fan, p2=-7.0 + 11.0 * nu_fan, p3=-6.0 + 2.0 * nu_fan, p4=-5.0 - 7.0 * nu_fan,
    )

    # Dorsal falcon stoop (0.40..0.56s sleek swept) -> heavy braking dorsal power stroke (0.64s) -> edge-on @ 0.76s!
    nd_sh_r = key(t, (0.00, 0.0),  (0.40, +23.0), (0.52, +6.0),  (0.64, -16.0), (0.76, +15.0), (0.90, 0.0), (1.35, 0.0))
    nd_sy   = key(t, (0.00, 0.22), (0.40, 0.22),  (0.52, 0.76),  (0.64, 1.04),  (0.76, 0.21),  (0.90, 0.22), (1.35, 0.22))
    nd_shx  = key(t, (0.00, 0.0),  (0.40, +2.0),  (0.52, +16.0), (0.64, +4.0),  (0.76, -10.0), (0.90, 0.0), (1.35, 0.0))
    nd_x    = key(t, (0.00, 0.0),  (0.40, +2.0),  (0.52, -4.0),  (0.64, -9.0),  (0.76, +4.0),  (0.90, 0.0), (1.35, 0.0))
    nd_y    = key(t, (0.00, 0.0),  (0.40, +6.0),  (0.52, -2.0),  (0.64, -7.0),  (0.76, +4.0),  (0.90, 0.0), (1.35, 0.0))
    brk = bump(t, 0.50, 0.64, 0.76)
    apply_near_down(
        f, env,
        sh_r=nd_sh_r - 3.5 * hit_k, sh_x=nd_x, sh_y=nd_y, sh_sy=nd_sy, sh_shx=nd_shx,
        base_r=key(t, (0.0, 0.0), (0.40, +6.0), (0.64, -8.0), (0.76, +4.0), (0.90, 0.0), (1.35, 0.0)),
        sec_r=+8.0 * bump(t, 0.36, 0.40, 0.50) + 14.0 * brk - 10.0 * bump(t, 0.68, 0.76, 0.84),
        wr_r=+10.0 * brk - 6.0 * hit_k - 10.0 * bump(t, 0.68, 0.76, 0.84),
        p1=-8.0 + 24.0 * brk + 8.0 * hit_k, p2=-9.0 + 18.0 * brk + 7.0 * hit_k,
        p3=-9.0 + 11.0 * brk + 6.0 * hit_k, p4=-10.0 + 4.0 * brk + 5.0 * hit_k,
        p_shx=10.0 * brk,
    )

    # Far wing mirrors attack: high UP flare coil (0.28s) -> edge-on @ 0.40 -> DOWN stoop/brake (0.40..0.76) -> wide UP flare (0.96s)!
    wf_f = bump(t, 0.14, 0.28, 0.39) + 1.1 * bump(t, 0.80, 0.96, 1.20)
    apply_far_wing(
        f, env,
        sh_r=key(t, (0.00, +70.0), (0.28, -18.0), (0.40, +68.0), (0.76, +79.0), (0.96, -18.0), (1.22, +70.0), (1.35, +70.0)),
        sh_x=key(t, (0.00, -2.0),  (0.28, +4.0),  (0.40,  0.0),  (0.76, -2.0),  (0.96, +4.0),  (1.22, -2.0),  (1.35, -2.0)),
        sh_y=key(t, (0.00, +3.0),  (0.28, +14.0), (0.40, +4.0),  (0.76, +2.0),  (0.96, +14.0), (1.22, +3.0),  (1.35, +3.0)),
        sh_sx=key(t, (0.00, 0.28), (0.28, 1.05),  (0.40, 0.21),  (0.76, 0.20),  (0.96, 1.07),  (1.22, 0.28),  (1.35, 0.28)),
        sh_sy=key(t, (0.00, 0.97), (0.28, 1.05),  (0.40, 0.98),  (0.76, 0.96),  (0.96, 1.05),  (1.22, 0.97),  (1.35, 0.97)),
        wr_r=key(t, (0.00, +4.0),  (0.28, -6.0),  (0.40, -6.0),  (0.76, -4.0),  (0.96, -6.0),  (1.22, +4.0),  (1.35, +4.0)) + 3.0 * hit_k,
        p1=+6.0 + 12.0 * wf_f - 12.0 * bump(t, 0.35, 0.40, 0.46) - 5.0 * hit_k,
        p2=+6.0 - 6.0 * wf_f - 12.0 * bump(t, 0.35, 0.40, 0.46) - 4.5 * hit_k,
        p3=+6.0 - 16.0 * wf_f - 12.0 * bump(t, 0.35, 0.40, 0.46) - 4.0 * hit_k,
    )
    apply_far_down(
        f, env,
        sh_r=key(t, (0.00, -18.5), (0.40, -20.0), (0.52, -4.0),  (0.64, +14.0), (0.76, -18.0), (0.90, -18.5), (1.35, -18.5)) + 3.5 * hit_k,
        sh_x=key(t, (0.00, -1.0),  (0.40,  0.0),  (0.52, -3.0),  (0.64, -7.0),  (0.76, -2.0),  (0.90, -1.0),  (1.35, -1.0)),
        sh_y=key(t, (0.00, +9.0),  (0.40, +10.0), (0.52, +2.0),  (0.64, -6.0),  (0.76, +9.0),  (0.90, +9.0),  (1.35, +9.0)),
        sh_sx=key(t, (0.00, 0.96), (0.40, 0.96),  (0.64, 1.04),  (0.76, 0.96),  (0.90, 0.96),  (1.35, 0.96)),
        sh_sy=key(t, (0.00, 0.22), (0.40, 0.22),  (0.52, 0.76),  (0.64, 1.04),  (0.76, 0.21),  (0.90, 0.22),  (1.35, 0.22)),
        sh_shx=key(t, (0.00, +2.0), (0.40, -4.0), (0.52, -14.0), (0.64, -4.0),  (0.76, +3.0),  (0.90, +2.0),  (1.35, +2.0)),
        base_r=key(t, (0.00, -3.0), (0.40, 0.0),  (0.64, +6.0),  (0.76, -4.0),  (0.90, -3.0),  (1.35, -3.0)),
        sec_r=-6.0 * bump(t, 0.36, 0.40, 0.50) - 14.0 * brk + 6.0 * bump(t, 0.68, 0.76, 0.84),
        wr_r=-10.0 * brk + 6.0 * hit_k + 4.0 * bump(t, 0.68, 0.76, 0.84) - 4.0 * bump(t, 0.36, 0.40, 0.48),
        p1=+5.0 - 23.0 * brk - 8.0 * hit_k - 13.0 * bump(t, 0.35, 0.40, 0.46),
        p2=+5.0 - 17.0 * brk - 7.0 * hit_k - 13.0 * bump(t, 0.35, 0.40, 0.46),
        p3=+6.0 - 10.0 * brk - 6.0 * hit_k - 13.0 * bump(t, 0.35, 0.40, 0.46),
        p4=+6.0 - 4.0 * brk - 5.0 * hit_k - 12.0 * bump(t, 0.35, 0.40, 0.46),
        p_shx=-9.0 * brk,
    )

    nk0 = key(t, (0.00, 0.0), (0.38, -18.0), (0.52, +6.0),  (0.72, +2.0),  (1.16, 0.0), (1.35, 0.0))
    nk1 = key(t, (0.00, 0.0), (0.38, +16.0), (0.52, -10.0), (0.72, -5.0),  (1.18, 0.0), (1.35, 0.0))
    nk2 = key(t, (0.00, 0.0), (0.39, +8.0),  (0.52, +4.0),  (0.72, +2.0),  (1.18, 0.0), (1.35, 0.0))
    hd  = key(t, (0.00, 0.0), (0.38, -14.0), (0.52, +6.0),  (0.72, +3.0),  (1.18, 0.0), (1.35, 0.0))
    jaw = key(t, (0.00, 0.0), (0.38, +28.0), (0.52, -22.0), (0.72, -16.0), (1.12, 0.0), (1.35, 0.0))
    f.P.add('neck_0',     r=nk0 * env)
    f.P.add('neck_1',     r=nk1 * env)
    f.P.add('neck_2',     r=nk2 * env)
    f.P.add('head_upper', r=hd * env + 3.5 * hit_k)
    f.P.add('jaw_lower',  r=jaw * env - 3.5 * hit_k)

    lh_n = key(t, (0.00, 0.0), (0.38, +28.0), (0.48, -46.0), (0.52, -48.0), (0.68, -26.0), (1.14, 0.0), (1.35, 0.0))
    lk_n = key(t, (0.00, 0.0), (0.38, +18.0), (0.48, -28.0), (0.52, -26.0), (0.70, -14.0), (1.16, 0.0), (1.35, 0.0))
    la_n = key(t, (0.00, 0.0), (0.38, +16.0), (0.46, -26.0), (0.52, +10.0), (0.68, +6.0),  (1.16, 0.0), (1.35, 0.0))
    f.P.add('leg_near_hip',   r=lh_n * env)
    f.P.add('leg_near_knee',  r=lk_n * env - 4.0 * hit_k)
    f.P.add('leg_near_ankle', r=la_n * env)
    f.P.add('leg_far_hip',    r=lh_n * 0.88 * env)
    f.P.add('leg_far_knee',   r=lk_n * 0.88 * env - 3.5 * hit_k)
    f.P.add('leg_far_ankle',  r=la_n * 0.88 * env)

    tl    = key(t, (0.00, 0.0), (0.38, +4.0), (0.54, +28.0), (0.94, +6.0), (1.18, 0.0), (1.35, 0.0))
    tl_sy = key(t, (0.00, 1.0), (0.38, 1.10), (0.52, 0.84),  (0.94, 1.16), (1.22, 1.0), (1.35, 1.0))
    f.P.add('tail_0', r=(tl + 5.5 * hit_k) * env, sx=(tl_sy - 1.0) * 0.4 * env, sy=(tl_sy - 1.0) * env)
    f.P.add('tail_1', r=(tl * 0.85 + 9.0 * hit_k) * env)

    cx, cy = core_inertia(_atk_rx, _atk_ry, t, env, gain_x=0.22, gain_y=0.22, extra_x=-5.0 * hit_k)
    f.P.add('eclipse_core', x=cx, y=cy, s=(0.12 * bump(t, 0.44, 0.54, 0.86)) * env)
    set_slot_rgba(f, 'eclipse_core', 1.0, 1.0, 1.0, 1.0)

    set_slot_rgba(f, 'fx_corona_ring', 1.0, 1.0, 1.0, 0.0)
    set_slot_rgba(f, 'fx_solar_bite', 1.0, 1.0, 1.0, 0.0)
    apply_fx_eclipse_slash(f, t, 0.48, 0.53, 0.84, dx=-100.0, dy=-18.0, rot0=-22.0, rot1=+32.0, scale_x=1.22, scale_y=1.16)
    return f


# ------------------------------------------------------------------
# 5. eclipse_rend (1.55s, events hit_1 @ 0.44s, hit_2 @ 0.88s) —
#    Hit 1 (0.44s): Sleek Low Peregrine Talon Swoop (`near_up` swept back) ->
#    Vault Thrust (`near_down` 0.50..0.64s) -> High S-Coil Apex (`near_up` 0.72s) ->
#    Hit 2 (0.88s): MASSIVE `wing_near_down` OVERHEAD DORSAL WING-BUFFET CLEAVE + Beak Slam!
# ------------------------------------------------------------------
def _er_rx(u: float) -> float:
    return key(u, (0.00, 0.0), (0.14, +38.0), (0.28, +46.0), (0.44, -114.0),
               (0.56, -50.0), (0.72, +40.0), (0.88, -126.0), (1.04, -84.0),
               (1.26, -12.0), (1.42, 0.0), (1.55, 0.0))


def _er_ry(u: float) -> float:
    return key(u, (0.00, 0.0), (0.14, +24.0), (0.28, +34.0), (0.44, -46.0),
               (0.58, +26.0), (0.72, +86.0), (0.88, -16.0), (1.06, +12.0),
               (1.26, +26.0), (1.44, 0.0), (1.55, 0.0))


def _er_rib_r(u: float) -> float:
    return key(u, (0.00, 0.0), (0.28, -12.0), (0.44, +15.0), (0.58, -4.0),
               (0.72, -18.0), (0.88, +6.0), (1.08, -10.0), (1.32, -4.0), (1.46, 0.0), (1.55, 0.0))


def anim_eclipse_rend(t: float) -> Frame:
    f = Frame()
    D = 1.55
    env = hold(t, 0.0, 0.07, 1.42, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    # Dual-wing vault thrust (0.50..0.64s) + ASYMMETRIC Hit 2 overhead dorsal wing-buffet cleave (near DOWN, far HIGH UP)!
    near_down = (0.50 <= t < 0.64) or (0.78 <= t < 1.04)
    far_down  = (0.50 <= t < 0.64)
    set_wing_faces(f, near_down, far_down)

    k1 = kick(t, 0.44, freq=5.5, damp=8.6) * hold(t, 0.41, 0.45, 0.62, 0.74)
    k2 = kick(t, 0.88, freq=4.8, damp=7.0) * hold(t, 0.85, 0.89, 1.30, 1.48)

    f.P.add('body_root',
            x=lag_w(_er_rx, t, LAG_BODY, D, 0.05, 0.09) + 7.0 * k1 + 9.0 * k2,
            y=lag_w(_er_ry, t, LAG_BODY, D, 0.05, 0.09) - 3.5 * k1 - 5.0 * k2)

    sq = key(t, (0.00, 0.0), (0.28, -0.032), (0.44, +0.034), (0.72, -0.036), (0.88, +0.038), (1.08, -0.024), (1.38, 0.0), (1.55, 0.0))
    dsx, dsy = squash_stretch(sq * env)
    f.P.add('body_ribcage', r=lag_w(_er_rib_r, t, LAG_RIB, D, 0.05, 0.10) + 2.4 * k1 + 3.4 * k2, sx=dsx, sy=dsy)

    # Raised near wing: Hit 1 sleek peregrine sweep (0.44s) -> high S-coil apex (0.72s) -> wide recovery flare (1.18s)!
    nu_sh_r = key(t, (0.00, -13.0), (0.24, +14.0), (0.44, -20.0), (0.50, -13.0), (0.64, -18.0),
                     (0.72, +22.0), (0.78, -13.0), (1.04, -18.0), (1.18, +18.0), (1.42, -13.0), (1.55, -13.0))
    nu_sy   = key(t, (0.00, 0.33),  (0.24, 1.00),  (0.44, 0.68),  (0.50, 0.22),  (0.64, 0.21),
                     (0.72, 1.07),  (0.78, 0.22),  (1.04, 0.21),  (1.18, 1.07),  (1.42, 0.33),  (1.55, 0.33))
    nu_shx  = key(t, (0.00, +3.0),  (0.24,  0.0),  (0.44, -12.0), (0.50, +14.0), (0.64, -4.0),
                     (0.72,  0.0),  (0.78, +14.0), (1.04, -4.0),  (1.18,  0.0),  (1.42, +3.0),  (1.55, +3.0))
    nu_fan  = 0.8 * bump(t, 0.12, 0.24, 0.38) + 1.15 * bump(t, 0.65, 0.72, 0.78) + 1.1 * bump(t, 1.06, 1.18, 1.40)
    apply_near_up(
        f, env,
        sh_r=nu_sh_r, sh_x=key(t, (0.0, 5.0), (0.24, 8.0), (0.44, 10.0), (0.50, 0.0), (0.64, 4.0),
                               (0.72, 8.0), (0.78, 0.0), (1.04, 4.0), (1.18, 8.0), (1.42, 5.0), (1.55, 5.0)),
        sh_y=key(t, (0.0, 6.0), (0.24, 12.0), (0.44, 4.0), (0.50, 6.0), (0.64, 4.0),
                 (0.72, 16.0), (0.78, 6.0), (1.04, 4.0), (1.18, 14.0), (1.42, 6.0), (1.55, 6.0)),
        sh_sy=nu_sy, sh_shx=nu_shx,
        el_r=-4.0 + 11.0 * nu_fan, sec_r=-10.0 + 18.0 * nu_fan,
        wr_r=-8.0 + 11.0 * nu_fan - 4.0 * k1,
        p1=-10.0 + 21.0 * nu_fan + 5.5 * k1, p2=-8.0 + 12.0 * nu_fan + 4.5 * k1,
        p3=-6.0 + 2.0 * nu_fan + 4.0 * k1,   p4=-5.0 - 7.0 * nu_fan + 3.5 * k1,
    )

    # Dorsal near wing: Vault thrust (0.50..0.64s) + HIT 2 MASSIVE OVERHEAD WING-BUFFET CLEAVE (0.78..1.04s, shoulder bolted!)
    nd_sh_r = key(t, (0.00, 0.0),  (0.50, +23.0), (0.57, -12.0), (0.64, +15.0), (0.71, +19.0),
                     (0.78, +23.0), (0.88, -20.0), (0.96, -10.0), (1.04, +15.0), (1.16, 0.0), (1.55, 0.0))
    nd_sy   = key(t, (0.00, 0.22), (0.50, 0.22),  (0.57, 1.00),  (0.64, 0.21),  (0.71, 0.22),
                     (0.78, 0.22),  (0.88, 1.06),  (0.95, 0.94),  (1.04, 0.21),  (1.16, 0.22), (1.55, 0.22))
    nd_sx   = key(t, (0.00, 1.00), (0.50, 0.99),  (0.57, 1.02),  (0.64, 0.99),
                     (0.78, 0.99),  (0.88, 1.05),  (1.04, 0.99),  (1.16, 1.00),  (1.55, 1.00))
    nd_shx  = key(t, (0.00, 0.0),  (0.50, +2.0),  (0.57, +6.0),  (0.64, -10.0),
                     (0.78, +2.0),  (0.85, +12.0), (0.91, -4.0),  (1.04, -10.0), (1.16, 0.0), (1.55, 0.0))
    nd_x    = key(t, (0.00, 0.0),  (0.50, +2.0),  (0.57, -7.0),  (0.64, +4.0),
                     (0.78, +2.0),  (0.88, -9.0),  (1.04, +4.0),  (1.16, 0.0),   (1.55, 0.0))
    nd_y    = key(t, (0.00, 0.0),  (0.50, +6.0),  (0.57, -6.0),  (0.64, +4.0),
                     (0.78, +6.0),  (0.88, -8.0),  (1.04, +4.0),  (1.16, 0.0),   (1.55, 0.0))
    vlt = bump(t, 0.50, 0.57, 0.64)
    clv = bump(t, 0.78, 0.88, 1.04)
    apply_near_down(
        f, env,
        sh_r=nd_sh_r - 4.5 * k2, sh_x=nd_x, sh_y=nd_y, sh_sx=nd_sx, sh_sy=nd_sy, sh_shx=nd_shx,
        base_r=+5.0 * (1.0 - vlt - clv) - 8.0 * vlt - 10.0 * clv,
        sec_r=+14.0 * vlt + 18.0 * clv - 8.0 * bump(t, 0.96, 1.04, 1.12),
        wr_r=+10.0 * vlt + 8.0 * clv - 7.0 * k2 - 10.0 * bump(t, 0.96, 1.04, 1.12),
        p1=-6.0 + 22.0 * vlt + 26.0 * clv + 10.0 * k2,
        p2=-7.0 + 16.0 * vlt + 19.0 * clv + 8.5 * k2,
        p3=-8.0 + 10.0 * vlt + 12.0 * clv + 7.0 * k2,
        p4=-9.0 + 4.0 * vlt + 4.0 * clv + 5.5 * k2,
        p_shx=8.0 * vlt + 12.0 * clv,
    )

    # Far wing: sleek low Hit 1 (UP) -> dual-wing DOWN power vault (0.50..0.64s) -> BRACES TOWERING WIDE HIGH UP on Hit 2 cleave!
    wf_hi = hold(t, 0.66, 0.74, 0.96, 1.06) + bump(t, 1.06, 1.18, 1.42)
    apply_far_wing(
        f, env,
        sh_r=key(t, (0.00, +70.0), (0.24, -14.0), (0.44, +24.0), (0.50, +68.0), (0.64, +79.0),
                    (0.74, -22.0), (0.88, -24.0), (1.00, -18.0), (1.18, -18.0), (1.42, +70.0), (1.55, +70.0)) - 3.5 * k2,
        sh_x=key(t, (0.00, -2.0),  (0.24, +4.0),  (0.44, -4.0),  (0.50,  0.0),  (0.64, -2.0),
                    (0.74, +6.0),  (0.88, +6.0),  (1.18, +4.0),  (1.42, -2.0),  (1.55, -2.0)),
        sh_y=key(t, (0.00, +3.0),  (0.24, +12.0), (0.44,  0.0),  (0.50, +4.0),  (0.64, +2.0),
                    (0.74, +16.0), (0.88, +16.0), (1.18, +14.0), (1.42, +3.0),  (1.55, +3.0)),
        sh_sx=key(t, (0.00, 0.28), (0.24, 1.00),  (0.44, 0.72),  (0.50, 0.21),  (0.64, 0.20),
                     (0.74, 1.06), (0.88, 1.07),  (1.18, 1.06),  (1.42, 0.28),  (1.55, 0.28)),
        sh_sy=key(t, (0.00, 0.97), (0.24, 1.02),  (0.44, 0.94),  (0.50, 0.98),  (0.64, 0.96),
                     (0.74, 1.06), (0.88, 1.06),  (1.18, 1.05),  (1.42, 0.97),  (1.55, 0.97)),
        wr_r=key(t, (0.00, +4.0),  (0.24, -4.0),  (0.50, -6.0),  (0.64, -4.0),  (0.74, -6.0),
                    (0.88, -6.0),  (1.18, -5.0),  (1.42, +4.0),  (1.55, +4.0)) + 4.0 * k1 - 5.0 * k2,
        p1=+6.0 + 13.0 * wf_hi - 12.0 * bump(t, 0.45, 0.50, 0.56) - 5.0 * k1 - 7.0 * k2,
        p2=+6.0 - 6.0 * wf_hi - 12.0 * bump(t, 0.45, 0.50, 0.56) - 4.0 * k1 - 6.0 * k2,
        p3=+6.0 - 17.0 * wf_hi - 12.0 * bump(t, 0.45, 0.50, 0.56) - 3.0 * k1 - 5.0 * k2,
    )
    apply_far_down(
        f, env,
        sh_r=key(t, (0.00, -18.5), (0.50, -20.0), (0.57, +12.0), (0.64, -18.0), (0.76, -18.5), (1.55, -18.5)),
        sh_x=key(t, (0.00, -1.0),  (0.50,  0.0),  (0.57, -6.0),  (0.64, -2.0),  (0.76, -1.0),  (1.55, -1.0)),
        sh_y=key(t, (0.00, +9.0),  (0.50, +10.0), (0.57, -5.0),  (0.64, +9.0),  (0.76, +9.0),  (1.55, +9.0)),
        sh_sx=key(t, (0.00, 0.96), (0.50, 0.96),  (0.57, 1.03),  (0.64, 0.96),  (0.76, 0.96),  (1.55, 0.96)),
        sh_sy=key(t, (0.00, 0.22), (0.50, 0.22),  (0.57, 1.02),  (0.64, 0.21),  (0.76, 0.22),  (1.55, 0.22)),
        sh_shx=key(t, (0.00, +2.0), (0.50, -4.0), (0.57, -6.0),  (0.64, +3.0),  (0.76, +2.0),  (1.55, +2.0)),
        base_r=key(t, (0.00, -3.0), (0.50, 0.0),  (0.57, +6.0),  (0.64, -4.0),  (0.76, -3.0),  (1.55, -3.0)),
        sec_r=-14.0 * vlt - 6.0 * bump(t, 0.46, 0.50, 0.55) + 6.0 * bump(t, 0.60, 0.64, 0.70),
        wr_r=-10.0 * vlt - 4.0 * bump(t, 0.46, 0.50, 0.55) + 4.0 * bump(t, 0.60, 0.64, 0.70),
        p1=+5.0 - 22.0 * vlt - 13.0 * bump(t, 0.46, 0.50, 0.55),
        p2=+5.0 - 16.0 * vlt - 13.0 * bump(t, 0.46, 0.50, 0.55),
        p3=+6.0 - 10.0 * vlt - 13.0 * bump(t, 0.46, 0.50, 0.55),
        p4=+6.0 - 4.0 * vlt - 12.0 * bump(t, 0.46, 0.50, 0.55),
        p_shx=-8.0 * vlt,
    )

    # S-NECK: sleek swoop (0.44s) -> DEEP CURVED S-COIL VAULT (0.72s) -> CRUSHING BEAK SLAM (0.88s)!
    nk0 = key(t, (0.00, 0.0), (0.28, -14.0), (0.44, +8.0),  (0.72, -22.0), (0.88, +10.0), (1.12, -8.0), (1.42, 0.0), (1.55, 0.0))
    nk1 = key(t, (0.00, 0.0), (0.29, +12.0), (0.44, -12.0), (0.72, +22.0), (0.88, -14.0), (1.14, +8.0), (1.42, 0.0), (1.55, 0.0))
    nk2 = key(t, (0.00, 0.0), (0.30, +6.0),  (0.44, +6.0),  (0.73, +12.0), (0.88, +6.0),  (1.14, +2.0), (1.42, 0.0), (1.55, 0.0))
    hd  = key(t, (0.00, 0.0), (0.28, -12.0), (0.44, +4.0),  (0.72, -20.0), (0.88, +16.0), (1.14, -4.0), (1.42, 0.0), (1.55, 0.0))
    jaw = key(t, (0.00, 0.0), (0.28, +22.0), (0.44, -18.0), (0.58, +12.0), (0.72, +34.0), (0.88, -24.0), (1.10, -16.0), (1.38, 0.0), (1.55, 0.0))
    f.P.add('neck_0',     r=nk0 * env)
    f.P.add('neck_1',     r=nk1 * env)
    f.P.add('neck_2',     r=nk2 * env)
    f.P.add('head_upper', r=hd * env + 3.5 * k1 + 5.0 * k2)
    f.P.add('jaw_lower',  r=jaw * env - 3.0 * k1 - 4.5 * k2)

    lh_n = key(t, (0.00, 0.0), (0.28, +24.0), (0.40, -50.0), (0.44, -52.0), (0.72, +22.0), (0.88, +14.0), (1.14, -18.0), (1.42, 0.0), (1.55, 0.0))
    lk_n = key(t, (0.00, 0.0), (0.28, +16.0), (0.40, -28.0), (0.44, -26.0), (0.72, +18.0), (0.88, +14.0), (1.16, -12.0), (1.42, 0.0), (1.55, 0.0))
    la_n = key(t, (0.00, 0.0), (0.28, +14.0), (0.38, -26.0), (0.44, +12.0), (0.72, -10.0), (0.88, +16.0), (1.16, -8.0),  (1.42, 0.0), (1.55, 0.0))
    f.P.add('leg_near_hip',   r=lh_n * env)
    f.P.add('leg_near_knee',  r=lk_n * env - 3.5 * k1 - 4.0 * k2)
    f.P.add('leg_near_ankle', r=la_n * env)
    f.P.add('leg_far_hip',    r=lh_n * 0.85 * env)
    f.P.add('leg_far_knee',   r=lk_n * 0.85 * env - 3.0 * k1 - 3.5 * k2)
    f.P.add('leg_far_ankle',  r=la_n * 0.85 * env)

    tl    = key(t, (0.00, 0.0), (0.28, +4.0), (0.44, +28.0), (0.72, +4.0), (0.88, +24.0), (1.14, +6.0), (1.42, 0.0), (1.55, 0.0))
    tl_sy = key(t, (0.00, 1.0), (0.28, 1.06), (0.44, 0.82),  (0.72, 1.12), (0.88, 0.94),  (1.14, 1.16), (1.44, 1.0), (1.55, 1.0))
    f.P.add('tail_0', r=(tl + 5.5 * k1 + 7.5 * k2) * env, sx=(tl_sy - 1.0) * 0.4 * env, sy=(tl_sy - 1.0) * env)
    f.P.add('tail_1', r=(tl * 0.85 + 8.5 * k1 + 11.5 * k2) * env)

    core_sw = 0.24 * hold(t, 0.02, 0.14, 1.32, 1.48)
    cx, cy = core_inertia(_er_rx, _er_ry, t, env, gain_x=0.20, gain_y=0.20, extra_x=-5.0 * k1 - 6.0 * k2)
    f.P.add('eclipse_core', x=cx, y=cy, s=core_sw + 0.05 * bump(t, 0.84, 0.90, 1.12))
    set_slot_rgba(f, 'eclipse_core', 1.0, 1.0, 1.0, 1.0)
    apply_fx_corona(f, t, 0.04, 1.50, alpha_peak=1.00, scale_base=1.36,
                    rot_deg=540.0 * seg(t, 0.04, 1.50), pulse_amp=0.10)

    if t < 0.72:
        apply_fx_eclipse_slash(f, t, 0.39, 0.45, 0.68, dx=-96.0, dy=-26.0, rot0=-12.0, rot1=+34.0, scale_x=1.12, scale_y=1.08)
        set_slot_rgba(f, 'fx_solar_bite', 1.0, 1.0, 1.0, 0.0)
    else:
        apply_fx_eclipse_slash(f, t, 0.83, 0.89, 1.20, dx=-116.0, dy=+14.0, rot0=-46.0, rot1=+42.0, scale_x=1.38, scale_y=1.34)
        apply_fx_solar_bite(f, t, 0.84, 0.90, 1.20, from_beak=True, offset=(-22.0, +24.0), drift=(-42.0, +16.0),
                            rot0=-28.0, rot1=+18.0, scale0=0.50, scale1=1.26)
    return f


# ------------------------------------------------------------------
# 6. solar_exhale (1.55s, events hit @ 0.54s, release @ 0.96s) —
#    Sleek Talon Swoop -> Dorsal Power Vault -> Towering Full-Span Sunfire Jet & Recoil!
# ------------------------------------------------------------------
def _se_rx(u: float) -> float:
    return key(u, (0.00, 0.0), (0.16, +40.0), (0.36, +52.0), (0.54, -94.0),
               (0.70, -34.0), (0.90, +18.0), (0.96, +26.0), (1.16, +62.0),
               (1.36, +18.0), (1.47, 0.0), (1.55, 0.0))


def _se_ry(u: float) -> float:
    return key(u, (0.00, 0.0), (0.18, +24.0), (0.36, +36.0), (0.54, -24.0),
               (0.72, +28.0), (0.92, +76.0), (1.14, +56.0), (1.36, +14.0), (1.47, 0.0), (1.55, 0.0))


def _se_rib_r(u: float) -> float:
    return key(u, (0.00, 0.0), (0.36, -12.0), (0.54, +12.0), (0.72, -4.0),
               (0.92, -18.0), (1.12, -22.0), (1.36, -4.0), (1.47, 0.0), (1.55, 0.0))


def anim_solar_exhale(t: float) -> Frame:
    f = Frame()
    D = 1.55
    env = hold(t, 0.0, 0.07, 1.42, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    # Dual-wing vault power beat (0.60..0.82s) hoisting bird +76px tall before full-span sunfire exhale!
    is_down = (0.60 <= t < 0.82)
    set_wing_faces(f, is_down, is_down)

    k_hit = kick(t, 0.54, freq=5.0, damp=8.2) * hold(t, 0.51, 0.55, 0.74, 0.84)
    k_rel = kick(t, 0.96, freq=4.6, damp=6.6) * hold(t, 0.93, 0.97, 1.34, 1.49)

    f.P.add('body_root',
            x=lag_w(_se_rx, t, LAG_BODY, D, 0.05, 0.09) + 6.5 * k_hit + 7.5 * k_rel,
            y=lag_w(_se_ry, t, LAG_BODY, D, 0.05, 0.09) - 3.5 * k_hit - 3.5 * k_rel)

    sq = key(t, (0.00, 0.0), (0.36, -0.032), (0.54, +0.034), (0.86, -0.034), (0.96, +0.038), (1.28, 0.0), (1.55, 0.0))
    dsx, dsy = squash_stretch(sq * env)
    f.P.add('body_ribcage', r=lag_w(_se_rib_r, t, LAG_RIB, D, 0.05, 0.10) + 2.6 * k_hit - 3.0 * k_rel, sx=dsx, sy=dsy)

    # Raised near wing: high coil -> sleek swoop @ 0.54 -> edge-on @ 0.60 -> return @ 0.82 -> FULL-SPAN EXHALE FLARE @ 0.96!
    nu_sh_r = key(t, (0.00, -13.0), (0.32, +16.0), (0.54, -18.0), (0.60, -13.0), (0.82, -18.0),
                     (0.96, +22.0), (1.18, +14.0), (1.42, -13.0), (1.55, -13.0))
    nu_sy   = key(t, (0.00, 0.33),  (0.32, 1.02),  (0.54, 0.72),  (0.60, 0.22),  (0.82, 0.21),
                     (0.96, 1.08),  (1.20, 1.02),  (1.42, 0.33),  (1.55, 0.33))
    nu_shx  = key(t, (0.00, +3.0),  (0.32,  0.0),  (0.54, -10.0), (0.60, +14.0), (0.82, -4.0),
                     (0.96, +4.0),  (1.20, -4.0),  (1.42, +3.0),  (1.55, +3.0))
    nu_fan  = 0.85 * bump(t, 0.16, 0.32, 0.46) + 1.2 * hold(t, 0.86, 0.96, 1.18, 1.40)
    apply_near_up(
        f, env,
        sh_r=nu_sh_r, sh_x=key(t, (0.0, 5.0), (0.32, 8.0), (0.60, 0.0), (0.82, 4.0), (0.96, +10.0), (1.42, 5.0), (1.55, 5.0)),
        sh_y=key(t, (0.0, 6.0), (0.32, 12.0), (0.60, 6.0), (0.82, 4.0), (0.96, +16.0), (1.42, 6.0), (1.55, 6.0)),
        sh_sy=nu_sy, sh_shx=nu_shx,
        el_r=-4.0 + 12.0 * nu_fan, sec_r=-10.0 + 18.0 * nu_fan,
        wr_r=-8.0 + 11.0 * nu_fan - 4.0 * k_hit + 5.0 * k_rel,
        p1=-8.0 + 21.0 * nu_fan + 5.0 * k_hit + 8.5 * k_rel,
        p2=-7.0 + 11.0 * nu_fan + 4.5 * k_hit + 7.5 * k_rel,
        p3=-6.0 + 1.0 * nu_fan + 4.0 * k_hit + 6.5 * k_rel,
        p4=-5.0 - 9.0 * nu_fan + 3.5 * k_hit + 5.5 * k_rel,
    )

    # Dorsal vault power downstroke (0.60..0.82s)
    nd_v = bump(t, 0.60, 0.71, 0.82)
    apply_near_down(
        f, env,
        sh_r=key(t, (0.0, 0.0), (0.60, +23.0), (0.71, -14.0), (0.82, +15.0), (0.94, 0.0), (1.55, 0.0)),
        sh_x=key(t, (0.0, 0.0), (0.60, +2.0),  (0.71, -8.0),  (0.82, +4.0),  (0.94, 0.0), (1.55, 0.0)),
        sh_y=key(t, (0.0, 0.0), (0.60, +6.0),  (0.71, -7.0),  (0.82, +4.0),  (0.94, 0.0), (1.55, 0.0)),
        sh_sy=key(t, (0.0, 0.22), (0.60, 0.22), (0.71, 1.02), (0.82, 0.21), (0.94, 0.22), (1.55, 0.22)),
        sh_shx=key(t, (0.0, 0.0), (0.60, +2.0), (0.70, +10.0), (0.82, -10.0), (0.94, 0.0), (1.55, 0.0)),
        base_r=+6.0 * (1.0 - nd_v) - 8.0 * nd_v,
        sec_r=+16.0 * nd_v - 8.0 * bump(t, 0.76, 0.82, 0.90),
        wr_r=+12.0 * nd_v - 10.0 * bump(t, 0.76, 0.82, 0.90),
        p1=-8.0 + 25.0 * nd_v, p2=-9.0 + 19.0 * nd_v, p3=-9.0 + 12.0 * nd_v, p4=-10.0 + 5.0 * nd_v,
        p_shx=10.0 * nd_v,
    )

    # Far wing mirrors solar_exhale: sleek UP swoop -> dual-wing DOWN power vault (0.60..0.82s) -> towering UP sunfire flare!
    wf_f = bump(t, 0.16, 0.34, 0.48) + hold(t, 0.86, 0.96, 1.20, 1.42)
    apply_far_wing(
        f, env,
        sh_r=key(t, (0.00, +70.0), (0.32, -16.0), (0.54, +20.0), (0.60, +68.0), (0.82, +79.0),
                    (0.96, -22.0), (1.18, -14.0), (1.42, +70.0), (1.55, +70.0)),
        sh_x=key(t, (0.00, -2.0),  (0.32, +4.0),  (0.60,  0.0),  (0.82, -2.0),  (0.96, +6.0),  (1.42, -2.0), (1.55, -2.0)),
        sh_y=key(t, (0.00, +3.0),  (0.32, +12.0), (0.60, +4.0),  (0.82, +2.0),  (0.96, +16.0), (1.42, +3.0), (1.55, +3.0)),
        sh_sx=key(t, (0.00, 0.28), (0.32, 1.02),  (0.54, 0.72),  (0.60, 0.21),  (0.82, 0.20),
                     (0.96, 1.08), (1.20, 1.02),  (1.42, 0.28),  (1.55, 0.28)),
        sh_sy=key(t, (0.00, 0.97), (0.32, 1.02),  (0.60, 0.98),  (0.82, 0.96),  (0.96, 1.06),  (1.42, 0.97), (1.55, 0.97)),
        wr_r=key(t, (0.00, +4.0),  (0.32, -4.0),  (0.60, -6.0),  (0.82, -4.0),  (0.96, -6.0),  (1.42, +4.0), (1.55, +4.0)) + 4.0 * k_hit - 5.0 * k_rel,
        p1=+6.0 + 13.0 * wf_f - 12.0 * bump(t, 0.55, 0.60, 0.66) - 6.0 * k_rel,
        p2=+6.0 - 6.0 * wf_f - 12.0 * bump(t, 0.55, 0.60, 0.66) - 5.0 * k_rel,
        p3=+6.0 - 17.0 * wf_f - 12.0 * bump(t, 0.55, 0.60, 0.66) - 4.0 * k_rel,
    )
    apply_far_down(
        f, env,
        sh_r=key(t, (0.00, -18.5), (0.60, -20.0), (0.71, +14.0), (0.82, -18.0), (0.94, -18.5), (1.55, -18.5)),
        sh_x=key(t, (0.00, -1.0),  (0.60,  0.0),  (0.71, -6.0),  (0.82, -2.0),  (0.94, -1.0),  (1.55, -1.0)),
        sh_y=key(t, (0.00, +9.0),  (0.60, +10.0), (0.71, -6.0),  (0.82, +9.0),  (0.94, +9.0),  (1.55, +9.0)),
        sh_sx=key(t, (0.00, 0.96), (0.60, 0.96),  (0.71, 1.04),  (0.82, 0.96),  (0.94, 0.96),  (1.55, 0.96)),
        sh_sy=key(t, (0.00, 0.22), (0.60, 0.22),  (0.71, 1.02),  (0.82, 0.21),  (0.94, 0.22),  (1.55, 0.22)),
        sh_shx=key(t, (0.00, +2.0), (0.60, -4.0), (0.70, -9.0),  (0.82, +3.0),  (0.94, +2.0),  (1.55, +2.0)),
        base_r=key(t, (0.00, -3.0), (0.60, 0.0),  (0.71, +6.0),  (0.82, -4.0),  (0.94, -3.0),  (1.55, -3.0)),
        sec_r=-15.0 * nd_v - 6.0 * bump(t, 0.56, 0.60, 0.66) + 6.0 * bump(t, 0.76, 0.82, 0.90),
        wr_r=-11.0 * nd_v - 4.0 * bump(t, 0.56, 0.60, 0.66) + 4.0 * bump(t, 0.76, 0.82, 0.90),
        p1=+5.0 - 24.0 * nd_v - 13.0 * bump(t, 0.56, 0.60, 0.66),
        p2=+5.0 - 18.0 * nd_v - 13.0 * bump(t, 0.56, 0.60, 0.66),
        p3=+6.0 - 11.0 * nd_v - 13.0 * bump(t, 0.56, 0.60, 0.66),
        p4=+6.0 - 4.0 * nd_v - 12.0 * bump(t, 0.56, 0.60, 0.66),
        p_shx=-9.0 * nd_v,
    )

    nk0 = key(t, (0.00, 0.0), (0.36, -14.0), (0.54, +6.0),  (0.88, -18.0), (0.98, -22.0), (1.22, -14.0), (1.44, 0.0), (1.55, 0.0))
    nk1 = key(t, (0.00, 0.0), (0.38, +12.0), (0.54, -10.0), (0.89, +10.0), (0.98, +12.0), (1.24, +8.0),  (1.45, 0.0), (1.55, 0.0))
    nk2 = key(t, (0.00, 0.0), (0.39, +6.0),  (0.54, +4.0),  (0.90, -5.0),  (0.98, -7.0),  (1.24, -4.0),  (1.45, 0.0), (1.55, 0.0))
    hd  = key(t, (0.00, 0.0), (0.38, -12.0), (0.54, +5.0),  (0.88, -16.0), (0.98, -20.0), (1.24, -12.0), (1.45, 0.0), (1.55, 0.0))
    jaw = key(t, (0.00, 0.0), (0.38, +22.0), (0.54, -20.0), (0.78, +14.0), (0.93, +32.0), (0.99, +34.0), (1.22, +14.0), (1.44, 0.0), (1.55, 0.0))
    f.P.add('neck_0',     r=nk0 * env)
    f.P.add('neck_1',     r=nk1 * env)
    f.P.add('neck_2',     r=nk2 * env)
    f.P.add('head_upper', r=hd * env + 3.5 * k_hit - 3.5 * k_rel)
    f.P.add('jaw_lower',  r=jaw * env - 3.0 * k_hit + 4.0 * k_rel)

    lh = key(t, (0.00, 0.0), (0.36, +22.0), (0.50, -44.0), (0.54, -44.0), (0.88, +14.0), (1.06, +26.0), (1.40, 0.0), (1.55, 0.0))
    lk = key(t, (0.00, 0.0), (0.36, +16.0), (0.50, -26.0), (0.54, -24.0), (0.90, +14.0), (1.08, +22.0), (1.42, 0.0), (1.55, 0.0))
    la = key(t, (0.00, 0.0), (0.36, +14.0), (0.48, -24.0), (0.54, +10.0), (0.92, -10.0), (1.10, -14.0), (1.42, 0.0), (1.55, 0.0))
    f.P.add('leg_near_hip',   r=lh * env)
    f.P.add('leg_near_knee',  r=lk * env)
    f.P.add('leg_near_ankle', r=la * env)
    f.P.add('leg_far_hip',    r=lh * 0.88 * env)
    f.P.add('leg_far_knee',   r=lk * 0.88 * env)
    f.P.add('leg_far_ankle',  r=la * 0.88 * env)

    tl    = key(t, (0.00, 0.0), (0.36, +4.0), (0.56, +26.0), (0.96, +6.0), (1.18, +4.0), (1.44, 0.0), (1.55, 0.0))
    tl_sy = key(t, (0.00, 1.0), (0.36, 1.06), (0.54, 0.84),  (0.96, 1.18), (1.22, 1.14), (1.44, 1.0), (1.55, 1.0))
    f.P.add('tail_0', r=(tl + 5.5 * k_rel) * env, sx=(tl_sy - 1.0) * 0.45 * env, sy=(tl_sy - 1.0) * env)
    f.P.add('tail_1', r=(tl * 0.85 + 9.0 * k_rel) * env)

    core_sw = key(t, (0.00, 0.0), (0.14, +0.26), (0.86, +0.30), (0.96, +0.08), (1.12, -0.08), (1.38, 0.0), (1.55, 0.0))
    cx, cy = core_inertia(_se_rx, _se_ry, t, env, gain_x=0.22, gain_y=0.22, extra_x=-6.0 * k_rel)
    f.P.add('eclipse_core', x=cx, y=cy, s=core_sw * env)
    set_slot_rgba(f, 'eclipse_core', 1.0, 1.0, 1.0, 1.0)

    apply_fx_eclipse_slash(f, t, 0.49, 0.55, 0.80, dx=-98.0, dy=-18.0, rot0=-22.0, rot1=+30.0, scale_x=1.22, scale_y=1.14)

    if t <= 1.40:
        ex_u = ease_out(seg(t, 0.94, 1.38))
        cor_dx = -40.0 * ex_u
        cor_dy = +34.0 * ex_u
        cor_sc = 1.34 + 0.96 * ex_u
        apply_fx_corona(f, t, 0.06, 1.40, alpha_peak=1.00, scale_base=cor_sc,
                        rot_deg=480.0 * seg(t, 0.06, 1.40), pulse_amp=0.08, dx=cor_dx, dy=cor_dy)
    else:
        set_slot_rgba(f, 'fx_corona_ring', 1.0, 1.0, 1.0, 0.0)

    apply_fx_solar_bite(f, t, 0.90, 0.99, 1.42, from_beak=True, offset=(-24.0, +8.0), drift=(-86.0, +60.0),
                        rot0=-48.0, rot1=-22.0, scale0=0.58, scale1=1.50)
    return f


# ------------------------------------------------------------------
# 7. hurt (0.55s) — Crisp Heavy Mid-Air Flinch + Radial Feather Recoil Whip!
# ------------------------------------------------------------------
def _hurt_imp(u: float) -> float:
    return key(u, (0.00, 0.0), (0.06, 1.00), (0.15, 0.82), (0.30, 0.28), (0.45, 0.0), (0.55, 0.0))


def _hurt_rx(u: float) -> float:
    return +60.0 * _hurt_imp(u)


def _hurt_ry(u: float) -> float:
    return +22.0 * _hurt_imp(u)


def anim_hurt(t: float) -> Frame:
    f = Frame()
    D = 0.55
    env = hold(t, 0.0, 0.03, 0.45, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)
    set_wing_faces(f, False, False)

    imp   = lag_w(_hurt_imp, t, 0.000, D, 0.02, 0.08)
    imp_r = lag_w(_hurt_imp, t, 0.025, D, 0.02, 0.09)
    imp_w = lag_w(_hurt_imp, t, 0.052, D, 0.02, 0.10)
    imp_t = lag_w(_hurt_imp, t, 0.088, D, 0.02, 0.10)
    osc   = kick(t, 0.06, freq=5.8, damp=7.5) * hold(t, 0.0, 0.03, 0.42, D)

    f.P.add('body_root', x=+60.0 * imp + 7.5 * osc, y=+22.0 * imp - 3.5 * osc)
    dsx, dsy = squash_stretch(-0.036 * imp_r + 0.014 * osc)
    f.P.add('body_ribcage', r=-16.0 * imp_r - 3.2 * osc, sx=dsx, sy=dsy)

    # Staggered radial feather recoil whip + flutter catch!
    flut_sy = key(t, (0.00, 0.34), (0.08, 0.96), (0.22, 1.06), (0.44, 0.34), (0.55, 0.34))
    apply_near_up(
        f, env,
        sh_r=-12.0 + 18.0 * imp_w + 5.0 * osc,
        sh_x=5.0 + 10.0 * imp_w, sh_y=6.0 + 10.0 * imp_w,
        sh_sy=flut_sy, sh_shx=4.0 - 12.0 * imp_w + 6.0 * osc,
        el_r=-4.0 - 8.0 * imp_w, sec_r=-10.0 - 14.0 * imp_t + 6.0 * osc,
        wr_r=-7.0 + 14.0 * imp_w + 6.0 * osc,
        p1=-8.0 + 22.0 * imp_t + 9.0 * osc, p2=-7.0 + 16.0 * imp_t + 7.5 * osc,
        p3=-6.0 + 10.0 * imp_t + 6.5 * osc, p4=-5.0 + 4.0 * imp_t + 5.5 * osc,
    )
    apply_far_wing(
        f, env,
        sh_r=+70.0 - 86.0 * imp_w - 5.0 * osc,
        sh_x=-2.0 + 6.0 * imp_w, sh_y=+3.0 + 10.0 * imp_w,
        sh_sx=0.28 + 0.74 * imp_w, sh_sy=0.97 + 0.07 * imp_w,
        wr_r=+2.0 - 16.0 * imp_w - 6.0 * osc,
        p1=+7.0 + 10.0 * imp_t - 7.0 * osc, p2=+7.0 + 2.0 * imp_t - 6.0 * osc, p3=+8.0 - 12.0 * imp_t - 5.0 * osc,
    )

    f.P.add('neck_0',     r=-14.0 * imp_r)
    f.P.add('neck_1',     r=+10.0 * imp_w)
    f.P.add('neck_2',     r=-8.0 * imp_w)
    f.P.add('head_upper', r=-16.0 * imp_w + 4.5 * osc)
    f.P.add('jaw_lower',  r=+28.0 * imp_r + 5.5 * osc)

    f.P.add('leg_far_hip',    r=-22.0 * imp_r + 5.5 * osc)
    f.P.add('leg_far_knee',   r=-22.0 * imp_w)
    f.P.add('leg_far_ankle',  r=+15.0 * imp_t)
    f.P.add('leg_near_hip',   r=-26.0 * imp_r + 6.5 * osc)
    f.P.add('leg_near_knee',  r=-26.0 * imp_w)
    f.P.add('leg_near_ankle', r=+16.0 * imp_t)

    f.P.add('tail_0', r=-16.0 * imp_w + 6.0 * osc, sy=0.10 * imp_w)
    f.P.add('tail_1', r=-24.0 * imp_t + 10.0 * osc)

    cx, cy = core_inertia(_hurt_rx, _hurt_ry, t, env, gain_x=0.22, gain_y=0.22,
                          extra_x=+9.0 * imp_r - 4.5 * osc, extra_y=-4.5 * imp_r)
    f.P.add('eclipse_core', x=cx, y=cy, s=-0.14 * imp_r + 0.08 * osc)
    fl = bump(t, 0.0, 0.06, 0.24)
    f.tint = (1.0, 1.0 - 0.22 * fl, 1.0 - 0.22 * fl, 1.0)
    set_slot_rgba(f, 'eclipse_core', 1.0, 1.0, 1.0, 1.0)
    hide_all_vfx(f)
    return f


# ------------------------------------------------------------------
# 8. die (1.30s) — Uneven Stall -> Floor Crash @ 0.56s -> Sequential Wingtip/Tail Slap Flat (y >= 0.0)!
# ------------------------------------------------------------------
def _die_rx(u: float) -> float:
    return key(u, (0.00, 0.0), (0.12, +30.0), (0.40, +22.0), (0.56, -14.0),
               (0.72, -20.0), (0.88, -24.0), (1.02, -24.0), (1.16, -24.0), (1.30, -24.0))


def _die_ry(u: float) -> float:
    return key(u, (0.00, 0.0), (0.12, +16.0), (0.36, -38.0), (0.44, -124.0),
               (0.56, -296.0), (0.72, -254.0), (0.86, -298.0), (0.96, -291.0), (1.02, -293.0), (1.16, -293.0), (1.30, -293.0))


def anim_die(t: float) -> Frame:
    f = Frame()
    start_idle = 1.0 - ease(seg(t, 0.0, 0.08))
    idle_pose(f, 0.0, start_idle, fx=False)
    set_wing_faces(f, False, False)

    env_d = 1.0 - start_idle
    rx = _die_rx(t)
    ry = _die_ry(t)
    rr = key(t, (0.00, 0.0), (0.14, -14.0), (0.40, +12.0), (0.56, +34.0),
             (0.72, +26.0), (0.88, +38.0), (1.02, +38.0), (1.16, +38.0), (1.30, +38.0))
    f.P.add('body_root', x=rx, y=ry)
    sq_d = -0.036 * bump(t, 0.50, 0.56, 0.68) - 0.020 * bump(t, 0.80, 0.86, 0.98)
    dsx, dsy = squash_stretch(sq_d)
    f.P.add('body_ribcage', r=rr, sx=dsx, sy=dsy)

    # Uneven stall -> sequential radial feather slap flat onto y >= 0, completely frozen by 1.12s!
    wf_sh = key(t, (0.00, 0.0), (0.14, -16.0), (0.38, +26.0), (0.56, +12.0), (0.72, +18.0), (0.92, +24.0), (1.04, +24.0), (1.16, +24.0), (1.30, +24.0))
    wf_wr = key(t, (0.00, 0.0), (0.16, -12.0), (0.40, +28.0), (0.60, +16.0), (0.76, +12.0), (0.96, +20.0), (1.06, +20.0), (1.16, +20.0), (1.30, +20.0))
    wf_f  = key(t, (0.00, 0.0), (0.20, +14.0), (0.42, +18.0), (0.64, +6.0),  (0.80, +8.0),  (1.00, +12.0), (1.08, +12.0), (1.16, +12.0), (1.30, +12.0))
    apply_far_wing(
        f, env_d,
        sh_r=wf_sh, sh_sx=key(t, (0.0, 0.64), (0.18, 0.88), (0.56, 0.96), (0.96, 1.0), (1.30, 1.0)),
        wr_r=wf_wr, p1=wf_f * 1.1, p2=wf_f * 0.8, p3=wf_f * 0.5,
    )

    wn_sh  = key(t, (0.00, 0.0), (0.16, +22.0), (0.44, -26.0), (0.58, -68.0), (0.74, -52.0), (0.90, -72.0), (1.04, -72.0), (1.16, -72.0), (1.30, -72.0))
    wn_el  = key(t, (0.00, 0.0), (0.44, -8.0),  (0.60, -12.0), (0.94, -14.0), (1.04, -14.0), (1.16, -14.0), (1.30, -14.0))
    wn_sec = key(t, (0.00, 0.0), (0.46, -10.0), (0.64, +10.0), (0.98, +4.0),  (1.08, +4.0),  (1.16, +4.0),  (1.30, +4.0))
    wn_wr  = key(t, (0.00, 0.0), (0.20, +14.0), (0.46, -20.0), (0.62, -14.0), (0.78, -16.0), (0.96, -22.0), (1.06, -22.0), (1.16, -22.0), (1.30, -22.0))
    wn_f1  = key(t, (0.00, 0.0), (0.22, -14.0), (0.48, -12.0), (0.66, +12.0), (0.84, +6.0),  (1.00, -4.0),  (1.06, -4.0),  (1.16, -4.0),  (1.30, -4.0))
    wn_f2  = key(t, (0.00, 0.0), (0.24, -12.0), (0.50, -10.0), (0.68, +10.0), (0.86, +5.0),  (1.02, -3.0),  (1.06, -3.0),  (1.16, -3.0),  (1.30, -3.0))
    wn_sy  = key(t, (0.00, 0.34), (0.18, 0.90), (0.42, 0.96),  (0.62, 0.92),  (0.98, 1.00),  (1.06, 1.00),  (1.16, 1.00),  (1.30, 1.00))
    apply_near_up(
        f, env_d,
        sh_r=wn_sh, sh_sy=wn_sy, el_r=wn_el, sec_r=wn_sec, wr_r=wn_wr,
        p1=wn_f1, p2=wn_f2, p3=wn_f2 * 0.7, p4=wn_f2 * 0.4,
    )

    nk0 = key(t, (0.00, 0.0), (0.14, -12.0), (0.42, +6.0),  (0.56, -24.0), (0.72, -16.0), (0.90, -28.0), (1.04, -28.0), (1.16, -28.0), (1.30, -28.0))
    nk1 = key(t, (0.00, 0.0), (0.42, +5.0),  (0.56, -16.0), (0.72, -12.0), (0.92, -20.0), (1.04, -20.0), (1.16, -20.0), (1.30, -20.0))
    nk2 = key(t, (0.00, 0.0), (0.42, +4.0),  (0.56, -12.0), (0.74, -8.0),  (0.94, -14.0), (1.06, -14.0), (1.16, -14.0), (1.30, -14.0))
    hd  = key(t, (0.00, 0.0), (0.14, -14.0), (0.42, +6.0),  (0.56, -14.0), (0.74, -8.0),  (0.94, -14.0), (1.06, -14.0), (1.16, -14.0), (1.30, -14.0))
    jaw = key(t, (0.00, 0.0), (0.14, +24.0), (0.42, +14.0), (0.56, -10.0), (0.74, +6.0),  (0.96, -10.0), (1.06, -10.0), (1.16, -10.0), (1.30, -10.0))
    f.P.add('neck_0',     r=nk0)
    f.P.add('neck_1',     r=nk1)
    f.P.add('neck_2',     r=nk2)
    f.P.add('head_upper', r=hd)
    f.P.add('jaw_lower',  r=jaw)

    lh_f = key(t, (0.00, 0.0), (0.42, +22.0), (0.56, +68.0), (0.72, +58.0), (0.90, +76.0), (1.04, +76.0), (1.16, +76.0), (1.30, +76.0))
    lk_f = key(t, (0.00, 0.0), (0.42, -6.0),  (0.56, -4.0),  (0.92, +4.0),  (1.04, +4.0),  (1.16, +4.0),  (1.30, +4.0))
    la_f = key(t, (0.00, 0.0), (0.42, +10.0), (0.56, +14.0), (0.94, +18.0), (1.06, +18.0), (1.16, +18.0), (1.30, +18.0))

    lh_n = key(t, (0.00, 0.0), (0.42, +16.0), (0.56, +34.0), (0.72, +26.0), (0.90, +38.0), (1.04, +38.0), (1.16, +38.0), (1.30, +38.0))
    lk_n = key(t, (0.00, 0.0), (0.42, -10.0), (0.56, -16.0), (0.92, -14.0), (1.04, -14.0), (1.16, -14.0), (1.30, -14.0))
    la_n = key(t, (0.00, 0.0), (0.42, +12.0), (0.56, +18.0), (0.94, +20.0), (1.06, +20.0), (1.16, +20.0), (1.30, +20.0))

    f.P.add('leg_far_hip',    r=lh_f)
    f.P.add('leg_far_knee',   r=lk_f)
    f.P.add('leg_far_ankle',  r=la_f)
    f.P.add('leg_near_hip',   r=lh_n)
    f.P.add('leg_near_knee',  r=lk_n)
    f.P.add('leg_near_ankle', r=la_n)

    f.P.add('tail_0', r=key(t, (0.00, 0.0), (0.42, -8.0), (0.58, -12.0), (0.74, -2.0), (0.96, -12.0), (1.06, -12.0), (1.16, -12.0), (1.30, -12.0)))
    f.P.add('tail_1', r=key(t, (0.00, 0.0), (0.44, -6.0), (0.62, -2.0),  (0.78, +10.0), (1.02, +8.0), (1.08, +8.0),  (1.16, +8.0),  (1.30, +8.0)))

    core_sc = key(t, (0.00, 1.00), (0.14, 1.18), (0.44, 0.72), (0.62, 0.44), (0.88, 0.05), (1.04, 0.05), (1.16, 0.05), (1.30, 0.05))
    core_a  = 1.0 - ease(seg(t, 0.36, 0.92))
    core_env = hold(t, 0.04, 0.10, 0.96, 1.08)
    cx, cy = core_inertia(_die_rx, _die_ry, t, core_env, gain_x=0.16, gain_y=0.12)
    f.P.add('eclipse_core', x=cx, y=cy, s=core_sc - 1.0)
    set_slot_rgba(f, 'eclipse_core', 1.0, 1.0, 1.0, core_a)
    hide_all_vfx(f)
    return f


# ------------------------------------------------------------------
# 9. summon (0.80s, COLD_START) — Dorsal Braking Power Beat Entry -> Towering Flare!
# ------------------------------------------------------------------
def _sum_hi(u: float) -> float:
    return key(u, (-0.20, 1.0), (0.00, 1.0), (0.30, 0.36), (0.50, -0.07), (0.64, 0.03), (0.74, 0.0), (0.80, 0.0))


def _sum_rx(u: float) -> float:
    return +116.0 * _sum_hi(u)


def _sum_ry(u: float) -> float:
    return +192.0 * _sum_hi(u)


def anim_summon(t: float) -> Frame:
    f = Frame()
    D = 0.80
    end_idle = ease(seg(t, 0.64, D))
    idle_pose(f, 0.0, end_idle, fx=False)

    # Dual-wing braking downstroke entry (0.00..0.38s) -> clean edge-on swap @ 0.38s -> flare to idle_loop(0.0)!
    is_down = (t < 0.38)
    set_wing_faces(f, is_down, is_down)

    env_s = 1.0 - end_idle
    r_b = lag_end(_sum_hi, t, 0.000, D, 0.10)
    r_r = lag_end(_sum_hi, t, 0.035, D, 0.11)
    r_w = lag_end(_sum_hi, t, 0.070, D, 0.12)
    r_t = lag_end(_sum_hi, t, 0.115, D, 0.13)
    brake = bump(t, 0.22, 0.44, 0.72) * env_s

    f.P.add('body_root', x=+116.0 * r_b, y=+192.0 * r_b)
    f.P.add('body_ribcage', r=+18.0 * r_r - 13.0 * brake)

    nd_b = bump(t, 0.04, 0.24, 0.38)
    apply_near_down(
        f, env_s,
        sh_r=key(t, (0.0, +18.0), (0.24, -14.0), (0.38, +15.0), (0.56, 0.0), (0.80, 0.0)),
        sh_x=key(t, (0.0, -2.0),  (0.24, -8.0),  (0.38, +4.0),  (0.56, 0.0), (0.80, 0.0)),
        sh_y=key(t, (0.0, +2.0),  (0.24, -7.0),  (0.38, +4.0),  (0.56, 0.0), (0.80, 0.0)),
        sh_sy=key(t, (0.0, 0.62), (0.24, 1.02),  (0.38, 0.21),  (0.56, 0.22), (0.80, 0.22)),
        sh_shx=key(t, (0.0, +12.0), (0.24, +6.0), (0.38, -10.0), (0.56, 0.0), (0.80, 0.0)),
        base_r=-8.0 * nd_b + 4.0 * (1.0 - nd_b),
        sec_r=+16.0 * nd_b - 10.0 * bump(t, 0.30, 0.38, 0.46),
        wr_r=+12.0 * nd_b - 10.0 * bump(t, 0.30, 0.38, 0.46),
        p1=-8.0 + 24.0 * nd_b, p2=-9.0 + 18.0 * nd_b, p3=-9.0 + 11.0 * nd_b, p4=-10.0 + 4.0 * nd_b,
    )

    nu_fl = bump(t, 0.38, 0.54, 0.72)
    apply_near_up(
        f, env_s,
        sh_r=key(t, (0.0, -18.0), (0.38, -18.0), (0.54, +16.0), (0.72, -13.0), (0.80, -13.0)),
        sh_x=key(t, (0.0, 4.0),   (0.38, +4.0),  (0.54, +8.0),  (0.72, +5.0),  (0.80, +5.0)),
        sh_y=key(t, (0.0, 4.0),   (0.38, +4.0),  (0.54, +14.0), (0.72, +6.0),  (0.80, +6.0)),
        sh_sy=key(t, (0.0, 0.21), (0.38, 0.21),  (0.54, 1.05),  (0.72, 0.33),  (0.80, 0.33)),
        sh_shx=key(t, (0.0, -4.0), (0.38, -4.0), (0.54,  0.0),  (0.72, +3.0),  (0.80, +3.0)),
        el_r=-4.0 + 10.0 * nu_fl, sec_r=-8.0 + 16.0 * nu_fl, wr_r=-8.0 + 10.0 * nu_fl,
        p1=-8.0 + 19.0 * nu_fl, p2=-7.0 + 11.0 * nu_fl, p3=-6.0 + 2.0 * nu_fl, p4=-5.0 - 7.0 * nu_fl,
    )

    apply_far_down(
        f, env_s,
        sh_r=key(t, (0.00, -16.0), (0.24, +14.0), (0.38, -18.0), (0.56, -18.5), (0.80, -18.5)),
        sh_x=key(t, (0.00, -1.0),  (0.24, -6.0),  (0.38, -2.0),  (0.56, -1.0),  (0.80, -1.0)),
        sh_y=key(t, (0.00, +4.0),  (0.24, -6.0),  (0.38, +9.0),  (0.56, +9.0),  (0.80, +9.0)),
        sh_sx=key(t, (0.00, 0.96), (0.24, 1.03),  (0.38, 0.96),  (0.56, 0.96),  (0.80, 0.96)),
        sh_sy=key(t, (0.00, 0.62), (0.24, 1.02),  (0.38, 0.21),  (0.56, 0.22),  (0.80, 0.22)),
        sh_shx=key(t, (0.00, -10.0), (0.24, -5.0), (0.38, +3.0), (0.56, +2.0),  (0.80, +2.0)),
        base_r=+6.0 * nd_b - 2.0 * (1.0 - nd_b),
        sec_r=-15.0 * nd_b + 3.0 * bump(t, 0.30, 0.38, 0.46),
        wr_r=-11.0 * nd_b + 1.0 * bump(t, 0.30, 0.38, 0.46),
        p1=+2.0 - 20.0 * nd_b, p2=+2.0 - 15.0 * nd_b, p3=+3.0 - 8.0 * nd_b, p4=+3.0 - 2.0 * nd_b,
    )
    apply_far_wing(
        f, env_s,
        sh_r=key(t, (0.00, +79.0), (0.38, +79.0), (0.54, -16.0), (0.72, +70.0), (0.80, +70.0)),
        sh_x=key(t, (0.00, -2.0),  (0.38, -2.0),  (0.54, +4.0),  (0.72, -2.0),  (0.80, -2.0)),
        sh_y=key(t, (0.00, +2.0),  (0.38, +2.0),  (0.54, +14.0), (0.72, +3.0),  (0.80, +3.0)),
        sh_sx=key(t, (0.00, 0.20), (0.38, 0.20),  (0.54, 1.04),  (0.72, 0.28),  (0.80, 0.28)),
        sh_sy=key(t, (0.00, 0.96), (0.38, 0.96),  (0.54, 1.04),  (0.72, 0.97),  (0.80, 0.97)),
        wr_r=-2.0 - 4.0 * nu_fl + 4.0 * ease(seg(t, 0.62, 0.76)),
        p1=+4.0 + 10.0 * nu_fl, p2=+5.0 - 4.0 * nu_fl, p3=+6.0 - 16.0 * nu_fl,
    )

    f.P.add('neck_0',     r=-14.0 * r_r)
    f.P.add('neck_1',     r=+10.0 * r_w)
    f.P.add('neck_2',     r=-6.0 * r_w)
    f.P.add('head_upper', r=-12.0 * r_w)
    f.P.add('jaw_lower',  r=+20.0 * brake)

    f.P.add('leg_far_hip',    r=+22.0 * r_r - 18.0 * brake)
    f.P.add('leg_far_knee',   r=+18.0 * r_w)
    f.P.add('leg_near_hip',   r=+24.0 * r_r - 20.0 * brake)
    f.P.add('leg_near_knee',  r=+20.0 * r_w)

    tl_sy = 1.0 + 0.16 * brake - 0.12 * r_w
    f.P.add('tail_0', r=+16.0 * r_w - 12.0 * brake, sx=(tl_sy - 1.0) * 0.4, sy=tl_sy - 1.0)
    f.P.add('tail_1', r=+24.0 * r_t - 14.0 * brake)

    fade_in = ease(seg(t, 0.0, 0.20))
    f.tint = (1.0, 1.0, 1.0, fade_in)
    core_sc = key(t, (0.00, 0.25), (0.34, 1.14), (0.60, 1.00), (0.80, 1.00))
    cx, cy = core_inertia(_sum_rx, _sum_ry, t, env_s, gain_x=0.14, gain_y=0.12)
    f.P.add('eclipse_core', x=cx, y=cy, s=core_sc - 1.0)
    set_slot_rgba(f, 'eclipse_core', 1.0, 1.0, 1.0, ease(seg(t, 0.08, 0.32)))
    hide_all_vfx(f)
    return f


# ------------------------------------------------------------------
# 10. revive (0.80s, COLD_START) — Powerful Dorsal Takeoff Power Beat Off Floor!
# ------------------------------------------------------------------
def _rev_rx(u: float) -> float:
    return -24.0 * max(0.0, _sum_hi(u))


def _rev_ry(u: float) -> float:
    return -293.0 * max(0.0, _sum_hi(u))


def anim_revive(t: float) -> Frame:
    f = Frame()
    D = 0.80
    end_idle = ease(seg(t, 0.64, D))
    idle_pose(f, 0.0, end_idle, fx=False)

    # Rises off floor -> edge-on @ 0.24s -> DUAL-WING POWERFUL TAKEOFF BEAT (0.24..0.54s) -> edge-on @ 0.54s -> idle!
    is_down = (0.24 <= t < 0.54)
    set_wing_faces(f, is_down, is_down)

    env_r = 1.0 - end_idle
    r_b = lag_end(_sum_hi, t, 0.000, D, 0.10)
    r_r = lag_end(_sum_hi, t, 0.040, D, 0.11)
    r_w = lag_end(_sum_hi, t, 0.080, D, 0.12)
    r_t = lag_end(_sum_hi, t, 0.120, D, 0.13)
    flap = bump(t, 0.16, 0.42, 0.72) * env_r

    f.P.add('body_root', x=-24.0 * max(0.0, r_b), y=-293.0 * max(0.0, r_b))
    f.P.add('body_ribcage', r=+38.0 * r_r - 14.0 * flap)

    apply_near_up(
        f, env_r,
        sh_r=key(t, (0.0, -72.0), (0.16, -24.0), (0.24, -13.0), (0.54, -18.0), (0.70, -13.0), (0.80, -13.0)),
        sh_x=key(t, (0.0, 0.0),   (0.24, +2.0),  (0.54, +4.0),  (0.72, +5.0),  (0.80, +5.0)),
        sh_y=key(t, (0.0, 0.0),   (0.24, +6.0),  (0.54, +4.0),  (0.72, +6.0),  (0.80, +6.0)),
        sh_sy=key(t, (0.0, 1.00), (0.24, 0.22),  (0.54, 0.21),  (0.72, 0.33),  (0.80, 0.33)),
        sh_shx=key(t, (0.0, 0.0), (0.24, +14.0), (0.54, -4.0),  (0.72, +3.0),  (0.80, +3.0)),
        el_r=-12.0 * r_w, sec_r=-6.0 * r_w, wr_r=-20.0 * r_w,
        p1=-8.0 * r_t, p2=-6.0 * r_t, p3=-5.0 * r_t, p4=-4.0 * r_t,
    )

    nd_t = bump(t, 0.24, 0.40, 0.54)
    apply_near_down(
        f, env_r,
        sh_r=key(t, (0.0, 0.0), (0.24, +23.0), (0.40, -14.0), (0.54, +15.0), (0.70, 0.0), (0.80, 0.0)),
        sh_x=key(t, (0.0, 0.0), (0.24, +2.0),  (0.40, -8.0),  (0.54, +4.0),  (0.70, 0.0), (0.80, 0.0)),
        sh_y=key(t, (0.0, 0.0), (0.24, +6.0),  (0.40, -7.0),  (0.54, +4.0),  (0.70, 0.0), (0.80, 0.0)),
        sh_sy=key(t, (0.0, 0.22), (0.24, 0.22), (0.40, 1.04), (0.54, 0.21), (0.70, 0.22), (0.80, 0.22)),
        sh_shx=key(t, (0.0, 0.0), (0.24, +2.0), (0.38, +10.0), (0.54, -10.0), (0.70, 0.0), (0.80, 0.0)),
        base_r=+6.0 * (1.0 - nd_t) - 8.0 * nd_t,
        sec_r=+16.0 * nd_t - 10.0 * bump(t, 0.48, 0.54, 0.62),
        wr_r=+12.0 * nd_t - 10.0 * bump(t, 0.48, 0.54, 0.62),
        p1=-8.0 + 25.0 * nd_t, p2=-9.0 + 19.0 * nd_t, p3=-9.0 + 12.0 * nd_t, p4=-10.0 + 5.0 * nd_t,
    )

    apply_far_wing(
        f, env_r,
        sh_r=key(t, (0.00, +24.0), (0.16, +46.0), (0.24, +68.0), (0.54, +79.0), (0.72, +70.0), (0.80, +70.0)),
        sh_x=key(t, (0.00,  0.0),  (0.24,  0.0),  (0.54, -2.0),  (0.72, -2.0),  (0.80, -2.0)),
        sh_y=key(t, (0.00,  0.0),  (0.24, +4.0),  (0.54, +2.0),  (0.72, +3.0),  (0.80, +3.0)),
        sh_sx=key(t, (0.00, 1.00), (0.24, 0.21),  (0.54, 0.20),  (0.72, 0.28),  (0.80, 0.28)),
        sh_sy=key(t, (0.00, 1.00), (0.24, 0.98),  (0.54, 0.96),  (0.72, 0.97),  (0.80, 0.97)),
        wr_r=+18.0 * r_w - 6.0 * bump(t, 0.18, 0.24, 0.32),
        p1=+10.0 * r_t, p2=+8.0 * r_t, p3=+6.0 * r_t,
    )
    apply_far_down(
        f, env_r,
        sh_r=key(t, (0.00, -18.5), (0.24, -20.0), (0.40, +14.0), (0.54, -18.0), (0.70, -18.5), (0.80, -18.5)),
        sh_x=key(t, (0.00, -1.0),  (0.24,  0.0),  (0.40, -6.0),  (0.54, -2.0),  (0.70, -1.0),  (0.80, -1.0)),
        sh_y=key(t, (0.00, +9.0),  (0.24, +10.0), (0.40, -6.0),  (0.54, +9.0),  (0.70, +9.0),  (0.80, +9.0)),
        sh_sx=key(t, (0.00, 0.96), (0.24, 0.96),  (0.40, 1.04),  (0.54, 0.96),  (0.70, 0.96),  (0.80, 0.96)),
        sh_sy=key(t, (0.00, 0.22), (0.24, 0.22),  (0.40, 1.04),  (0.54, 0.21),  (0.70, 0.22),  (0.80, 0.22)),
        sh_shx=key(t, (0.00, +2.0), (0.24, -4.0), (0.38, -9.0),  (0.54, +3.0),  (0.70, +2.0),  (0.80, +2.0)),
        base_r=+6.0 * nd_t - 2.0 * (1.0 - nd_t),
        sec_r=-15.0 * nd_t - 6.0 * bump(t, 0.18, 0.24, 0.30) + 3.0 * bump(t, 0.48, 0.54, 0.62),
        wr_r=-11.0 * nd_t - 4.0 * bump(t, 0.18, 0.24, 0.30) + 1.0 * bump(t, 0.48, 0.54, 0.62),
        p1=+2.0 - 21.0 * nd_t - 10.0 * bump(t, 0.18, 0.24, 0.30),
        p2=+2.0 - 15.0 * nd_t - 10.0 * bump(t, 0.18, 0.24, 0.30),
        p3=+3.0 - 8.0 * nd_t - 10.0 * bump(t, 0.18, 0.24, 0.30),
        p4=+3.0 - 2.0 * nd_t - 9.0 * bump(t, 0.18, 0.24, 0.30),
    )

    f.P.add('neck_0',     r=-26.0 * r_r)
    f.P.add('neck_1',     r=-18.0 * r_w + 14.0 * flap)
    f.P.add('neck_2',     r=-12.0 * r_w)
    f.P.add('head_upper', r=-12.0 * r_w)
    f.P.add('jaw_lower',  r=-10.0 * r_r + 24.0 * flap)

    f.P.add('leg_far_hip',    r=+72.0 * r_r)
    f.P.add('leg_far_knee',   r=+4.0 * r_w)
    f.P.add('leg_far_ankle',  r=+16.0 * r_w)
    f.P.add('leg_near_hip',   r=+36.0 * r_r)
    f.P.add('leg_near_knee',  r=-14.0 * r_w)
    f.P.add('leg_near_ankle', r=+18.0 * r_w)

    f.P.add('tail_0', r=-12.0 * r_w - 8.0 * flap, sy=0.14 * flap)
    f.P.add('tail_1', r=+8.0 * r_t - 10.0 * flap)

    core_sc = key(t, (0.00, 0.08), (0.20, 0.24), (0.46, 1.18), (0.68, 1.00), (0.80, 1.00))
    cx, cy = core_inertia(_rev_rx, _rev_ry, t, env_r, gain_x=0.14, gain_y=0.10)
    f.P.add('eclipse_core', x=cx, y=cy, s=core_sc - 1.0)
    set_slot_rgba(f, 'eclipse_core', 1.0, 1.0, 1.0, ease(seg(t, 0.14, 0.42)))
    set_slot_rgba(f, 'fx_solar_bite', 1.0, 1.0, 1.0, 0.0)
    set_slot_rgba(f, 'fx_eclipse_slash', 1.0, 1.0, 1.0, 0.0)
    apply_fx_corona(f, t, 0.24, 0.72, alpha_peak=0.84, scale_base=1.22,
                    rot_deg=180.0 * seg(t, 0.24, 0.72), pulse_amp=0.06)
    return f


FUNCS = {
    'idle_loop':      anim_idle,
    'solar_bite':     anim_solar_bite,
    'eclipse_ascend': anim_eclipse_ascend,
    'attack':         anim_attack,
    'eclipse_rend':   anim_eclipse_rend,
    'solar_exhale':   anim_solar_exhale,
    'hurt':           anim_hurt,
    'die':            anim_die,
    'summon':         anim_summon,
    'revive':         anim_revive,
}
