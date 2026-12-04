"""Fluid Overlapping-Action Act 3 Choreography for ThingsArsonist V2.5 (纵火者).

Exact C# contract (`ThingsArsonist.cs` + `ThingsSpineMonster.cs` + `ArsonistActionRegression.cs`):
  1. `idle_loop`   (2.40s, loop=True)
  2. `cast`        (1.60s, loop=False, event `release` @ 0.64s) — 点燃手牌 (Ignite Hand: weight shift -> plant dip -> 2-click valve crank -> explosive blast recoil!)
  3. `attack`      (1.45s, loop=False, event `hit` @ 0.56s)     — 烈焰横扫 (Flame Sweep: weight shift -> low lunge coil -> whip-fast low-to-high sweep w/ flame drag!)
  4. `flame_burst` (1.55s, loop=False, events `hit_1` @ 0.46s, `hit_2` @ 0.94s) — 双连火舌 (Twin Flameburst: shot1 -> knee-dip barrel pump-cock -> heavier shot2!)
  5. `power_up`    (1.35s, loop=False, event `release` @ 0.66s) — 加压蓄燃 (Pressurize: 2 snappy elastic pump crunches + tank swell + bowed hose -> proud tall flare!)
  6. `hurt`        (0.55s, loop=False) — Instant 0.06s impact snap, front boot slide/lift, delayed head whiplash (+0.05s after chest) & hose whip!
  7. `die`         (1.30s, loop=False) — Gravity collapse w/ knee-impact bounce (0.48..0.56s), weapon thud bounce (0.88..0.98s), delayed limp hood/tank/hose settle!
  8. `summon`      (0.80s, loop=False, COLD_START) — Staggered crouched rise, tall overshoot & ignition settle into idle_loop(0)!
  9. `revive`      (0.80s, loop=False, COLD_START) — Staggered push-up from collapsed kneel & re-ignite smoothly into idle_loop(0)!

V2.5 Fluid Kinematics Upgrades:
  - True kinetic propagation lag across the hierarchy:
      pelvis/legs (0.000s) -> torso (0.045s) -> weapon (0.065s) -> neck/hood (0.095s)
      -> fuel_tank (0.110s) -> coat_hem (0.130s) -> coat_hem_back (0.145s) / fuel_hose (0.130s)
  - Subtle volume-preserving torso squash-and-stretch (±0.03..0.05 organic elasticity).
  - Shape-preserving Hermite `key()` splines + `kick()` damped springs for weight shifts,
    knee-catch dips, two-click valve twists, elastic pump crunches, and multi-impact bounces.
  - Upgraded `apply_flame_stream`: 0.08s cubic ignition snap (`0.14 -> 1.32`), strong roaring
    multi-harmonic fluid S-wave (`w0 ±8°`, `w1 ±17°`, `w2 ±25°`), width breathing, bright
    strobing `muzzle_flare`, and real angular-velocity tail drag (`sweep_lag_deg`).

Coordinate signs (Spine Y-up, Arsonist faces LEFT toward player):
  - `x < 0` : LEFT (forward toward player); `x > 0` : RIGHT (backward / recoil)
  - `y < 0` : DOWN (squat / knee bend);     `y > 0` : UP (rise / stand tall)
  - Vertical bones (`pelvis`, `torso`, `neck`, `fuel_tank`): `r > 0` CCW leans LEFT/FORWARD; `r < 0` CW leans RIGHT/BACK!
  - Hanging tails (`coat_hem`, `coat_hem_back`): `r > 0` CCW swings tails BACKWARD/RIGHT (flame backdraft flutter)!
  - Leftward `weapon`: rest barrel aims 12.3 deg BELOW horizontal; `r < 0` CW pitches nozzle UP (`-12.3` = dead horizontal!), `r > 0` CCW pitches nozzle DOWN!
"""
import math
from rigutil import Frame, TAU, clamp, bump, hold, kick, ease, ease_out, ease_in, seg, key

ANIMS = {
    'idle_loop':   (2.40, True),
    'cast':        (1.60, False),
    'attack':      (1.45, False),
    'flame_burst': (1.55, False),
    'power_up':    (1.35, False),
    'hurt':        (0.55, False),
    'die':         (1.30, False),
    'summon':      (0.80, False),
    'revive':      (0.80, False),
}

EVENTS = {
    'cast':        [('release', 0.64)],
    'attack':      [('hit', 0.56)],
    'flame_burst': [('hit_1', 0.46), ('hit_2', 0.94)],
    'power_up':    [('release', 0.66)],
}

COLD_START = ('summon', 'revive')

# World rotation for `weapon` that aims the tri-barrel DEAD HORIZONTAL left (cancels 12.3 deg downward rest pitch)
AIM_HORIZONTAL = -12.3

# Standard kinetic propagation lags (seconds) down the body chain
LAG_PELVIS = 0.000
LAG_TORSO  = 0.045
LAG_WEAPON = 0.065
LAG_NECK   = 0.095
LAG_TANK   = 0.110
LAG_CLOTH  = 0.130
LAG_BACK   = 0.145
LAG_HOSE   = 0.130


# ------------------------------------------------------------------
# Fluid Motion & Secondary-Action Helpers
# ------------------------------------------------------------------
def set_slot_rgba(f, slot, r=1.0, g=1.0, b=1.0, a=1.0):
    f.extra.setdefault('slot_rgba', {})[slot] = (r, g, b, clamp(a))


def squash_stretch(amt):
    """Volume-preserving torso elasticity: amt > 0 stretches tall/narrow; amt < 0 squashes wide/short.
    Clamped to ±0.052 for subtle organic weight (never cartoonish rubber)."""
    a = clamp(amt, -0.052, 0.052)
    return (1.0 / (1.0 + a) - 1.0, a)


def blast_env(t, t_start, t_snap, t_hold_end, t_end):
    """Explosive cubic snap-in (`t_start..t_snap`) -> sustained plateau -> crisp cutoff (`t_hold_end..t_end`)."""
    rise = ease_out(seg(t, t_start, t_snap))
    fall = 1.0 - ease(seg(t, t_hold_end, t_end))
    return rise * fall


def lag_w(fn, t, lag, D, fi=0.05, fo=0.14):
    """Evaluate curve `fn` at `t - lag`, smoothly windowed to strictly 0.0 at t=0 and t=D."""
    w = hold(t, 0.0, fi, D - fo, D)
    if w <= 0.0:
        return 0.0
    return fn(t - lag) * w


def lag_end(fn, t, lag, D, fo=0.12):
    """Evaluate curve `fn` at `t - lag` for COLD_START clips, smoothly windowed to 0.0 at t=D."""
    w = 1.0 - ease(seg(t, D - fo, D))
    if w <= 0.0:
        return 0.0
    return fn(t - lag) * w


def deriv(fn, t, eps=0.004):
    """Smooth central finite difference for angular-velocity drag calculations."""
    return (fn(t + eps) - fn(t - eps)) / (2.0 * eps)


def apply_flame_stream(
    f, t, intensity,
    length_mul=1.0, width_mul=1.0,
    whip_freq=22.0, whip_amp=1.0,
    flare_intensity=None,
    sweep_lag_deg=0.0,
):
    """Drive the 3-bone roaring lineless V2 `flame_jet` + strobing additive `muzzle_flare`.

    Features:
      - Explosive cubic fast-in ignition (`sx`: 0.14 -> 1.32 over 0.08s blast snap).
      - Multi-harmonic roaring S-wave traveling `flame_0 -> flame_1 -> flame_2`
        (`w0 ±8°`, `w1 ±17°`, `w2 ±25°`) + traveling width & length breathing!
      - Real angular-velocity drag (`sweep_lag_deg`) so the fire tail physically lags
        behind barrel sweeps like pressurized burning liquid!
    """
    if flare_intensity is None:
        flare_intensity = intensity

    if intensity <= 1e-4:
        set_slot_rgba(f, 'flame_jet', 1.0, 1.0, 1.0, 0.0)
        # Compact 0.14 rest length (consistent across ALL clips -> 0.00px boundary continuity!)
        f.P.add('flame_0', sx=-0.86, sy=-0.58)
    else:
        a_jet = clamp(intensity * 1.24)
        set_slot_rgba(f, 'flame_jet', 1.0, 1.0, 1.0, a_jet)

        # Explosive length launch: 0.14 -> 1.32 over 0.08s cubic snap (+ roaring pressure surge)
        len_curve = intensity
        surge_x = (
            0.092 * math.sin(t * 31.0)
            + 0.054 * math.sin(t * 53.0 + 0.8)
            + 0.028 * math.sin(t * 79.0 + 1.9)
        ) * intensity
        sx0 = max(0.14, (0.14 + 1.18 * len_curve) * length_mul + surge_x) - 1.0

        # Traveling width breathing along the burning jet
        wid_curve = intensity ** 0.88
        breath0 = (0.115 * math.sin(t * 34.0 + 0.5) + 0.052 * math.sin(t * 59.0 + 1.4)) * intensity
        sy0 = max(0.28, (0.42 + 0.68 * wid_curve) * width_mul + breath0) - 1.0

        # Stronger roaring fluid S-wave traveling downstream (flame_0 -> flame_1 -> flame_2)
        # During rapid barrel sweeps (`|sweep_lag_deg| > 6°`), aerodynamic tension gently calms
        # root wobble so the sweeping liquid-fire C-curve stays unmistakably legible!
        drag = clamp(sweep_lag_deg, -24.0, 26.0) * intensity
        drag_calm = 1.0 - 0.45 * clamp((abs(drag) - 6.0) / 14.0)
        wf = whip_freq
        w0 = (
            5.4 * math.sin(t * wf)
            + 2.3 * math.sin(t * wf * 1.63 + 1.1)
            + 0.9 * math.sin(t * wf * 2.47 + 2.3)
        ) * whip_amp * drag_calm * intensity
        w1 = (
            11.4 * math.sin(t * wf - 1.15)
            + 4.4 * math.sin(t * wf * 1.59 - 0.45)
            + 1.7 * math.sin(t * wf * 2.38 - 1.7)
        ) * whip_amp * (0.68 + 0.32 * drag_calm) * intensity
        w2 = (
            16.2 * math.sin(t * wf - 2.35)
            + 6.2 * math.sin(t * wf * 1.54 - 1.65)
            + 2.5 * math.sin(t * wf * 2.29 - 2.9)
        ) * whip_amp * intensity

        # Physical angular sweep drag: positive sweep_lag_deg bends leftward tail DOWN behind upward barrel sweep!
        r0 = clamp(w0 + 0.28 * drag, -18.0, 20.0)
        r1 = clamp(w1 + 0.50 * drag, -30.0, 34.0)
        r2 = clamp(w2 + 0.55 * drag, -34.0, 36.0)

        sx1 = (0.055 * math.sin(t * 29.0 - 0.85) + 0.025 * math.sin(t * 51.0 - 0.2)) * intensity
        sy1 = (0.130 * math.sin(t * 27.0 - 0.95) + 0.055 * math.sin(t * 47.0 - 0.3)) * intensity
        sx2 = (0.070 * math.sin(t * 25.0 - 1.80) + 0.030 * math.sin(t * 44.0 - 1.1)) * intensity
        sy2 = (0.155 * math.sin(t * 23.0 - 1.90) + 0.065 * math.sin(t * 41.0 - 1.2)) * intensity

        f.P.add('flame_0', r=r0, sx=sx0, sy=sy0)
        f.P.add('flame_1', r=r1, sx=sx1, sy=sy1)
        f.P.add('flame_2', r=r2, sx=sx2, sy=sy2)

    if flare_intensity <= 1e-4:
        set_slot_rgba(f, 'muzzle_flare', 1.0, 1.0, 1.0, 0.0)
        f.P.add('muzzle_flare_bone', sx=-0.42, sy=-0.42)
    else:
        # Bright high-frequency strobing muzzle flare!
        strobe = 0.86 + 0.14 * math.sin(t * 63.0 + 0.3) + 0.08 * math.sin(t * 97.0 + 1.7)
        a_fl = clamp(flare_intensity * 1.16 * strobe)
        set_slot_rgba(f, 'muzzle_flare', 1.0, 1.0, 1.0, a_fl)
        fl_pulse = 0.17 * math.sin(t * 47.0 + 0.4) + 0.09 * math.sin(t * 73.0 + 1.9)
        fl_s = max(0.32, 0.50 + 0.72 * flare_intensity + fl_pulse) - 1.0
        fl_r = (11.5 * math.sin(t * 37.0) + 4.8 * math.sin(t * 61.0 + 0.8)) * flare_intensity
        f.P.add('muzzle_flare_bone', r=fl_r, sx=fl_s, sy=fl_s * 0.93)


def apply_pilot(f, t, scale=1.0, alpha=0.96, freq=None, periodic_T=None):
    """Lively flickering pilot spark at the upper tri-barrel mouth.
    Uses integer harmonic multiples when `periodic_T` is set so `idle_loop` closes seamlessly."""
    set_slot_rgba(f, 'pilot_spark', 1.0, 1.0, 1.0, clamp(alpha))
    if alpha > 0.01:
        if periodic_T is not None:
            w1 = 5.0 * TAU * t / periodic_T
            w2 = 10.0 * TAU * t / periodic_T + 0.9
            w3 = 15.0 * TAU * t / periodic_T + 1.7
        else:
            fr = 24.0 if freq is None else freq
            w1 = t * fr
            w2 = t * fr * 2.0 + 0.9
            w3 = t * fr * 3.0 + 1.7
        f1 = math.sin(w1)
        f2 = math.sin(w2)
        f3 = math.sin(w3)
        sx = max(0.20, scale * (1.0 + 0.13 * f1 + 0.07 * f2 + 0.03 * f3)) - 1.0
        sy = max(0.20, scale * (1.0 + 0.17 * f2 - 0.05 * f1 + 0.04 * f3)) - 1.0
        f.P.add('pilot_flame', r=9.2 * f1 + 4.2 * f2 + 1.8 * f3, sx=sx, sy=sy)


# ------------------------------------------------------------------
# 1. idle_loop (2.40s, loop=True)
#    Asymmetric knee-flex breathing + staggered chain wave + crisp double-glance head twitch!
# ------------------------------------------------------------------
_IDLE_T = 2.40


def _idle_br(u):
    """Asymmetric organic breathing: dips slightly faster on exhale, rises buoyantly on inhale."""
    ph = TAU * (u % _IDLE_T) / _IDLE_T
    return (math.sin(ph) + 0.24 * math.sin(2.0 * ph - 0.35)) / 1.18


def _idle_sway(u):
    ph = TAU * (u % _IDLE_T) / _IDLE_T
    return math.sin(ph - 0.42)


def _idle_twitch(u):
    """Crisp quirky Act 3 double-glance head/goggle twitch (strictly 0 outside [1.14..1.84])."""
    return key(
        u,
        (1.14, 0.0), (1.22, 1.00), (1.33, 0.92),
        (1.42, -0.78), (1.53, -0.70), (1.65, 0.22), (1.82, 0.0),
    )


def idle_pose(f, t, strength=1.0, fx=True):
    """Quirky hunched Act 3 breathing idle (2.40s strictly periodic: f(0) == f(2.40))."""
    if strength <= 1e-6 and not fx:
        return
    # Staggered kinetic wave down the hierarchy!
    br_pel  = _idle_br(t - 0.000)
    sw_pel  = _idle_sway(t - 0.000)
    br_tor  = _idle_br(t - 0.060)
    sw_tor  = _idle_sway(t - 0.060)
    br_wep  = _idle_br(t - 0.095)
    sw_wep  = _idle_sway(t - 0.095)
    br_neck = _idle_br(t - 0.135)
    br_tank = _idle_br(t - 0.160)
    br_hem  = _idle_br(t - 0.195)
    sw_hem  = _idle_sway(t - 0.195)
    br_back = _idle_br(t - 0.235)
    sw_back = _idle_sway(t - 0.235)
    br_hose = _idle_br(t - 0.185)
    sw_hose = _idle_sway(t - 0.185)

    tw_head = _idle_twitch(t) * strength
    tw_hood = _idle_twitch(t - 0.055) * strength  # subtle delayed hood/shoulder sympathy drag!

    # Pelvis: smooth asymmetric knee-flex breathing (stays <= 0 so knees stay springy & grounded)
    f.P.add('pelvis',
            x=11.0 * sw_pel * strength,
            y=(-13.5 * (0.5 + 0.5 * br_pel)) * strength,
            r=2.0 * sw_pel * strength)

    # Torso: staggered pitch + subtle volume-preserving chest breathing elasticity
    dsx, dsy = squash_stretch(-0.017 * br_tor * strength)
    f.P.add('torso',
            r=(3.2 * br_tor + 1.4 * sw_tor + 1.4 * tw_hood) * strength,
            y=(4.8 * br_tor + 1.5 * abs(tw_hood)) * strength,
            sx=dsx, sy=dsy)

    # Frayed front & back coat hems sway out of phase behind pelvis/torso
    f.P.add('coat_hem',
            r=(4.2 * br_hem + 2.4 * sw_hem) * strength,
            sx=0.016 * br_hem * strength)
    f.P.add('coat_hem_back',
            r=(5.4 * br_back + 2.8 * sw_back) * strength)

    # Quirky furnace-masked head: staggered nod + crisp double-glance twitch!
    f.P.add('neck',
            r=(4.2 * br_neck + 10.5 * tw_head) * strength,
            y=(2.8 * br_neck + 2.8 * abs(tw_head)) * strength)

    # Backpack fuel tank bobs & hums out of phase
    f.P.add('fuel_tank',
            r=(-3.4 * br_tank - 1.2 * tw_hood) * strength,
            y=(4.6 * br_tank) * strength,
            s=0.008 * br_tank * strength)

    # Heavy tri-barrel flamethrower hefts smoothly with weighty inertia lag
    f.P.add('weapon',
            x=(-7.5 * sw_wep) * strength,
            y=(7.8 * br_wep) * strength,
            r=(3.2 * _idle_br(t - 0.125) - 2.0 * br_tor) * strength)

    # Hanging matte charcoal fuel hose sways smoothly behind breathing
    f.extra['hose_sag'] = f.extra.get('hose_sag', 0.0) + 9.5 * br_hose * strength
    f.extra['hose_sway'] = f.extra.get('hose_sway', 0.0) + 9.0 * sw_hose * strength

    # Warm ambient amber goggle glow + bright curious twitch glint
    ph_g = TAU * (t % _IDLE_T) / _IDLE_T
    f.glow['goggle_glow'] = clamp(
        (0.16 + 0.055 * (0.5 + 0.5 * math.sin(ph_g + 0.4)) + 0.18 * abs(tw_head)) * strength
        + 0.16 * (1.0 - strength)
    )

    if fx:
        apply_pilot(f, t, scale=1.0, alpha=0.96, periodic_T=_IDLE_T)
        apply_flame_stream(f, t, 0.0)


def anim_idle(t):
    f = Frame()
    idle_pose(f, t, 1.0, fx=True)
    return f


# ------------------------------------------------------------------
# 2. cast (1.60s, event release @ 0.64s) — 点燃手牌 Ignite Hand
#    Weight shift right (+12) -> front boot arcs -48px -> knee-catch dip (-58) + 2-click valve crank
#    -> 0.08s explosive ignition @ 0.56..0.64s w/ heavy staggered recoil & roaring jet thrust!
# ------------------------------------------------------------------
def _cast_pel_x(u):
    return key(
        u,
        (0.00, 0.0), (0.12, 12.5), (0.25, -14.0), (0.34, -20.0),
        (0.46, -15.0), (0.55, -16.0), (0.64, 36.0), (0.74, 30.0),
        (1.06, 28.0), (1.19, -11.0), (1.33, 9.0), (1.50, 0.0), (1.60, 0.0),
    )


def _cast_pel_y(u):
    return key(
        u,
        (0.00, 0.0), (0.12, -14.0), (0.24, -24.0), (0.33, -58.0),
        (0.43, -43.0), (0.55, -48.0), (0.64, -54.0), (0.76, -46.0),
        (1.06, -45.0), (1.19, -28.0), (1.34, -12.0), (1.50, 0.0), (1.60, 0.0),
    )


def _cast_pel_r(u):
    return key(
        u,
        (0.00, 0.0), (0.12, -2.6), (0.33, 6.8), (0.44, 5.2),
        (0.55, 5.6), (0.64, -8.5), (0.75, -6.8), (1.06, -6.5),
        (1.19, 3.8), (1.35, -1.2), (1.50, 0.0), (1.60, 0.0),
    )


def _cast_tor_r(u):
    return key(
        u,
        (0.00, 0.0), (0.12, -3.5), (0.33, 12.2), (0.44, 9.6),
        (0.54, 10.5), (0.63, -15.2), (0.73, -12.2), (1.05, -11.8),
        (1.18, 5.6), (1.35, -1.5), (1.46, 0.0), (1.60, 0.0),
    )


def _cast_tor_sq(u):
    return key(
        u,
        (0.00, 0.0), (0.12, -0.015), (0.33, -0.044), (0.43, 0.014),
        (0.54, -0.024), (0.63, -0.046), (0.74, -0.018), (1.05, -0.020),
        (1.18, 0.024), (1.36, 0.008), (1.46, 0.0), (1.60, 0.0),
    )


def _cast_neck_r(u):
    return key(
        u,
        (0.00, 0.0), (0.12, 3.5), (0.32, 13.0), (0.45, 11.0),
        (0.55, 8.0), (0.63, 17.5), (0.75, 14.5), (1.04, 13.5),
        (1.18, -7.5), (1.36, 2.0), (1.45, 0.0), (1.60, 0.0),
    )


def _cast_tank_r(u):
    return key(
        u,
        (0.00, 0.0), (0.12, -2.5), (0.33, 7.8), (0.54, 6.2),
        (0.64, -11.0), (0.76, -8.5), (1.05, -8.2), (1.18, 4.5),
        (1.42, 0.0), (1.60, 0.0),
    )


def _cast_hem_r(u):
    return key(
        u,
        (0.00, 0.0), (0.12, 5.0), (0.30, -8.5), (0.44, -4.0),
        (0.55, -5.0), (0.63, 25.0), (0.74, 21.0), (1.03, 20.0),
        (1.16, -9.0), (1.33, 3.5), (1.44, 0.0), (1.60, 0.0),
    )


def _cast_wep_x(u):
    return key(
        u,
        (0.00, 0.0), (0.12, 14.0), (0.32, 16.0), (0.48, -22.0),
        (0.56, -20.0), (0.63, 18.0), (0.74, -8.0), (1.04, -10.0),
        (1.17, 14.0), (1.36, 4.0), (1.46, 0.0), (1.60, 0.0),
    )


def _cast_wep_y(u):
    return key(
        u,
        (0.00, 0.0), (0.12, 6.0), (0.32, -4.0), (0.50, 14.0),
        (0.63, 18.0), (0.75, 13.0), (1.04, 13.0), (1.17, 8.0),
        (1.42, 0.0), (1.60, 0.0),
    )


def _cast_aim_world(u):
    sweep_wave = 3.6 * math.sin((u - 0.56) * 7.6) * hold(u, 0.56, 0.64, 1.04, 1.16)
    base = key(
        u,
        (0.00, 0.0), (0.14, 2.5), (0.31, 6.0), (0.46, 5.0),
        (0.56, AIM_HORIZONTAL), (0.64, AIM_HORIZONTAL),
        (1.06, AIM_HORIZONTAL), (1.20, 4.5), (1.42, 0.0), (1.60, 0.0),
    )
    return base + sweep_wave


def anim_cast(t):
    f = Frame()
    D = 1.60
    env = hold(t, 0.0, 0.08, 1.44, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    # Explosive 0.08s cubic ignition snap (0.56 -> 0.64s), heavy sustained blast through 1.08s!
    jet_raw = blast_env(t, 0.56, 0.64, 1.08, 1.20)
    peak = bump(t, 0.56, 0.66, 1.04)
    rumble = jet_raw * (0.62 * math.sin(t * 56.0) + 0.38 * math.sin(t * 37.0))
    recoil_k = kick(t, 0.59, freq=6.0, damp=10.5) * hold(t, 0.56, 0.60, 1.05, 1.24)

    # Footwork: weight shifts RIGHT first (0.00..0.14), THEN left boot lifts & arcs -48px (0.10..0.28),
    # plants hard for knee-catch dip @ 0.28..0.36, steps cleanly back (1.24..1.48)!
    foot_l_x = key(
        t,
        (0.00, 0.0), (0.10, 0.0), (0.28, -48.0),
        (1.24, -48.0), (1.48, 0.0), (1.60, 0.0),
    )
    foot_l_lift = bump(t, 0.10, 0.19, 0.28) + 0.82 * bump(t, 1.24, 1.36, 1.48)
    f.extra['foot_l'] = (foot_l_x, 30.0 * foot_l_lift)
    f.extra['foot_l_rot'] = -13.0 * bump(t, 0.10, 0.19, 0.28) - 10.0 * bump(t, 1.24, 1.36, 1.48)
    # Rear boot digs in slightly during heavy blast recoil
    f.extra['foot_r'] = (+8.0 * jet_raw, 0.0)

    # Pelvis (LAG = 0.000): drives weight shift, crisp -58px knee-catch bounce, & recoil kickback!
    pel_r = lag_w(_cast_pel_r, t, LAG_PELVIS, D, 0.05, 0.10) - 1.4 * recoil_k
    f.P.add('pelvis',
            x=lag_w(_cast_pel_x, t, LAG_PELVIS, D, 0.05, 0.10) + 6.5 * recoil_k + 4.2 * rumble,
            y=lag_w(_cast_pel_y, t, LAG_PELVIS, D, 0.05, 0.10) - 3.0 * recoil_k,
            r=pel_r)

    # Torso (LAG = 0.045): overlaps pelvis + volume-preserving squash-and-stretch!
    tor_r = lag_w(_cast_tor_r, t, LAG_TORSO, D, 0.06, 0.12) - 2.4 * kick(t, 0.63, 5.5, 9.5) * env - 1.8 * rumble
    dsx, dsy = squash_stretch(lag_w(_cast_tor_sq, t, LAG_TORSO, D, 0.06, 0.12) - 0.008 * rumble)
    f.P.add('torso',
            r=tor_r,
            x=0.45 * lag_w(_cast_pel_x, t, LAG_TORSO, D, 0.06, 0.12) + 2.8 * rumble,
            y=0.14 * lag_w(_cast_pel_y, t, LAG_TORSO, D, 0.06, 0.12),
            sx=dsx, sy=dsy)

    # Two-click brass breech valve crank by right mitten (0.16..0.53s): crisp 2-detent mechanical twist!
    valve_reach = hold(t, 0.16, 0.26, 0.45, 0.54)
    click1 = bump(t, 0.26, 0.31, 0.36)
    click2 = bump(t, 0.36, 0.42, 0.48)
    clicks = click1 + 1.25 * click2
    f.extra['front_hand_off'] = (
        -48.0 * valve_reach - 5.0 * clicks,
        +54.0 * valve_reach + 6.0 * clicks,
    )
    f.extra['front_wrist_rot'] = 12.0 * valve_reach + 18.0 * click1 + 24.0 * click2

    # Weapon (LAG = 0.065 for recoil kickback; world aim synchronized cleanly to horizontal @ 0.64s!)
    aim_w = _cast_aim_world(t) + 1.8 * click1 + 2.4 * click2
    wep_r = (aim_w - (pel_r + tor_r)) * env + 2.6 * rumble + 2.0 * recoil_k
    f.P.add('weapon',
            x=lag_w(_cast_wep_x, t, LAG_WEAPON, D, 0.06, 0.12) + 8.5 * recoil_k + 6.5 * rumble,
            y=lag_w(_cast_wep_y, t, LAG_WEAPON, D, 0.06, 0.12) + 3.2 * rumble - 3.5 * clicks,
            r=wep_r)

    # Neck / hood (LAG = 0.095 -> ducks sharply into hood ~0.08s AFTER ignition!)
    neck_r = lag_w(_cast_neck_r, t, LAG_NECK, D, 0.06, 0.13) + 2.4 * rumble
    f.P.add('neck',
            r=neck_r,
            x=-7.5 * lag_w(lambda u: blast_env(u, 0.56, 0.64, 1.08, 1.20), t, LAG_NECK, D, 0.06, 0.13),
            y=-5.5 * lag_w(lambda u: hold(u, 0.22, 0.34, 1.06, 1.22), t, LAG_NECK, D, 0.06, 0.13))

    # Backpack fuel tank (LAG = 0.110): pulses on each valve click, jolts back & shudders during blast!
    tank_s = (
        0.045 * click1 + 0.085 * click2
        + 0.060 * lag_w(lambda u: blast_env(u, 0.56, 0.64, 1.08, 1.20), t, LAG_TANK, D, 0.06, 0.13)
        + 0.012 * rumble
    )
    f.P.add('fuel_tank',
            r=lag_w(_cast_tank_r, t, LAG_TANK, D, 0.06, 0.13) - 3.0 * rumble,
            sx=tank_s, sy=tank_s * 0.88)

    # Frayed coat tails (LAG = 0.130 / 0.145): whip wildly backward in the roaring backdraft!
    jet_cloth = lag_w(lambda u: blast_env(u, 0.56, 0.64, 1.08, 1.20), t, LAG_CLOTH, D, 0.06, 0.13)
    flutter_f = jet_cloth * (6.2 * math.sin(t * 36.0) + 3.0 * math.sin(t * 57.0 + 1.1))
    flutter_b = jet_cloth * (8.0 * math.sin(t * 33.0 - 0.8) + 3.8 * math.sin(t * 53.0 + 0.3))
    f.P.add('coat_hem',
            r=lag_w(_cast_hem_r, t, LAG_CLOTH, D, 0.06, 0.13) + flutter_f,
            sx=0.062 * jet_cloth)
    f.P.add('coat_hem_back',
            r=1.24 * lag_w(_cast_hem_r, t, LAG_BACK, D, 0.06, 0.13) + flutter_b,
            sx=0.068 * jet_cloth)

    # Fuel hose (LAG = 0.130): swells on valve clicks, surges & whips with sustained blast!
    hose_jet = lag_w(lambda u: blast_env(u, 0.56, 0.64, 1.08, 1.20), t, LAG_HOSE, D, 0.06, 0.13)
    f.extra['hose_bow'] = f.extra.get('hose_bow', 0.0) + 0.08 * click1 + 0.15 * click2 + 0.19 * hose_jet + 0.05 * rumble
    f.extra['hose_sag'] = f.extra.get('hose_sag', 0.0) - 12.0 * valve_reach + 22.0 * hose_jet + 8.0 * rumble
    f.extra['hose_sway'] = f.extra.get('hose_sway', 0.0) - 10.0 * valve_reach + 30.0 * hose_jet + 14.0 * rumble
    f.extra['hose_whip'] = 18.0 * hose_jet * math.sin(t * 28.0 - 0.7) + 12.0 * kick(t, 0.66, 5.2, 8.5) * env

    # Goggles blaze bright amber + pre-ignition pilot surge on click #2 -> explosive roaring flame torrent!
    f.glow['goggle_glow'] = clamp(0.16 + 0.28 * click1 + 0.48 * click2 + 0.86 * jet_raw + 0.15 * peak)
    apply_pilot(
        f, t * env,
        scale=1.0 + 0.60 * click1 + 1.25 * click2 + 0.35 * jet_raw,
        alpha=0.96 * (1.0 - 0.48 * jet_raw),
        freq=26.0,
    )
    sweep_vel = deriv(_cast_aim_world, t - 0.04)
    apply_flame_stream(
        f, t,
        intensity=clamp(jet_raw * (0.94 + 0.24 * peak)),
        length_mul=1.10 + 0.14 * peak,
        width_mul=1.14 + 0.14 * peak,
        whip_freq=23.0,
        whip_amp=1.22,
        flare_intensity=clamp(jet_raw * 1.18 + 0.52 * bump(t, 0.42, 0.52, 0.62)),
        sweep_lag_deg=clamp(-sweep_vel * 0.14, -8.0, 8.0),
    )
    return f


# ------------------------------------------------------------------
# 3. attack (1.45s, event hit @ 0.56s) — 烈焰横扫 Flame Sweep
#    Weight shift right -> aggressive -52px lunge + low coiled crouch hold (0.22..0.36s)
#    -> whip-fast low-to-high sweep (exact -12.3° @ 0.56s!) w/ +16°..+22° fluid flame tail drag!
# ------------------------------------------------------------------
def _atk_pel_x(u):
    return key(
        u,
        (0.00, 0.0), (0.10, 12.0), (0.24, -26.0), (0.36, -24.0),
        (0.56, -6.0), (0.76, 12.0), (0.87, 16.0), (0.98, 12.0),
        (1.08, 10.0), (1.32, 0.0), (1.45, 0.0),
    )


def _atk_pel_y(u):
    return key(
        u,
        (0.00, 0.0), (0.10, -14.0), (0.26, -60.0), (0.36, -54.0),
        (0.56, -34.0), (0.78, -24.0), (0.88, -22.0), (1.02, -26.0),
        (1.18, -10.0), (1.34, 0.0), (1.45, 0.0),
    )


def _atk_pel_r(u):
    return key(
        u,
        (0.00, 0.0), (0.10, -2.5), (0.26, 7.2), (0.36, 6.6),
        (0.56, 0.5), (0.78, -7.2), (0.88, -8.8), (1.02, -3.5),
        (1.22, 1.5), (1.34, 0.0), (1.45, 0.0),
    )


def _atk_tor_r(u):
    return key(
        u,
        (0.00, 0.0), (0.10, -3.5), (0.26, 15.0), (0.36, 13.8),
        (0.55, 1.5), (0.77, -13.5), (0.87, -15.8), (1.02, -6.5),
        (1.20, 2.5), (1.32, 0.0), (1.45, 0.0),
    )


def _atk_tor_sq(u):
    return key(
        u,
        (0.00, 0.0), (0.10, -0.016), (0.26, -0.046), (0.36, -0.038),
        (0.55, 0.008), (0.78, 0.042), (0.88, 0.046), (1.04, -0.022),
        (1.22, 0.008), (1.33, 0.0), (1.45, 0.0),
    )


def _atk_neck_r(u):
    return key(
        u,
        (0.00, 0.0), (0.10, 4.0), (0.26, -7.5), (0.37, 9.0),
        (0.56, 3.0), (0.78, -11.5), (0.88, -14.0), (1.04, 5.5),
        (1.24, 0.0), (1.45, 0.0),
    )


def _atk_tank_r(u):
    return key(
        u,
        (0.00, 0.0), (0.10, -2.5), (0.26, 8.5), (0.36, 7.8),
        (0.56, 0.0), (0.78, -10.5), (0.88, -12.5), (1.04, -3.5),
        (1.26, 0.0), (1.45, 0.0),
    )


def _atk_hem_r(u):
    return key(
        u,
        (0.00, 0.0), (0.10, 5.0), (0.26, 12.0), (0.37, 15.0),
        (0.56, 22.0), (0.78, 28.0), (0.88, 31.0), (1.03, -8.0),
        (1.22, 2.5), (1.32, 0.0), (1.45, 0.0),
    )


def _atk_wep_x(u):
    return key(
        u,
        (0.00, 0.0), (0.10, 16.0), (0.26, 20.0), (0.36, 14.0),
        (0.52, -22.0), (0.72, -14.0), (0.86, 8.0), (0.98, 16.0),
        (1.22, 4.0), (1.34, 0.0), (1.45, 0.0),
    )


def _atk_wep_y(u):
    return key(
        u,
        (0.00, 0.0), (0.10, 6.0), (0.26, -6.0), (0.36, -8.0),
        (0.55, 4.0), (0.78, 26.0), (0.88, 32.0), (1.02, 14.0),
        (1.24, 0.0), (1.45, 0.0),
    )


def _atk_aim_world(u):
    """Exact sweeping low-to-high barrel arc:
    low coiled (+5.5°) -> hits EXACT DEAD HORIZONTAL (-12.3°) @ t=0.56s! -> high arc (-40.5° @ 0.84s) w/ overshoot!"""
    return key(
        u,
        (0.00, 0.0), (0.14, 4.5), (0.26, 6.5), (0.36, 5.5),
        (0.43, 1.2), (0.56, AIM_HORIZONTAL), (0.70, -29.8),
        (0.84, -40.5), (0.90, -43.0), (1.04, -20.0),
        (1.20, 4.0), (1.35, 0.0), (1.45, 0.0),
    )


def anim_attack(t):
    f = Frame()
    D = 1.45
    env = hold(t, 0.0, 0.08, 1.28, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    # Explosive 0.08s cubic ignition snap (0.36 -> 0.44s), sweeping hard through 0.86s!
    jet_raw = blast_env(t, 0.36, 0.44, 0.85, 0.96)
    hit_boost = bump(t, 0.44, 0.56, 0.78)
    rumble = jet_raw * (0.65 * math.sin(t * 52.0) + 0.35 * math.sin(t * 34.0))
    over_k = kick(t, 0.86, freq=5.2, damp=9.0) * hold(t, 0.84, 0.87, 1.18, 1.34)

    # Weight shifts right (0.00..0.10), then aggressive forward lunge step (-52px!) planted hard @ 0.24s!
    foot_l_x = key(
        t,
        (0.00, 0.0), (0.09, 0.0), (0.24, -52.0),
        (1.04, -52.0), (1.33, 0.0), (1.45, 0.0),
    )
    foot_l_lift = bump(t, 0.09, 0.165, 0.24) + 0.85 * bump(t, 1.04, 1.185, 1.33)
    f.extra['foot_l'] = (foot_l_x, 28.0 * foot_l_lift)
    f.extra['foot_l_rot'] = -12.0 * bump(t, 0.09, 0.165, 0.24) - 10.0 * bump(t, 1.04, 1.185, 1.33)
    f.extra['foot_r'] = (+6.0 * jet_raw, 0.0)

    # Pelvis (LAG = 0.000)
    pel_r = lag_w(_atk_pel_r, t, LAG_PELVIS, D, 0.05, 0.10) - 1.5 * over_k
    f.P.add('pelvis',
            x=lag_w(_atk_pel_x, t, LAG_PELVIS, D, 0.05, 0.10) + 3.8 * rumble + 4.0 * over_k,
            y=lag_w(_atk_pel_y, t, LAG_PELVIS, D, 0.05, 0.10),
            r=pel_r)

    # Torso (LAG = 0.045): deep forward coil -> dramatic uncoil stretch + overshoot!
    tor_r = lag_w(_atk_tor_r, t, LAG_TORSO, D, 0.06, 0.11) - 2.2 * over_k - 1.6 * rumble
    dsx, dsy = squash_stretch(lag_w(_atk_tor_sq, t, LAG_TORSO, D, 0.06, 0.11))
    f.P.add('torso',
            r=tor_r,
            x=0.42 * lag_w(_atk_pel_x, t, LAG_TORSO, D, 0.06, 0.11),
            y=0.14 * lag_w(_atk_pel_y, t, LAG_TORSO, D, 0.06, 0.11),
            sx=dsx, sy=dsy)

    # Weapon (LAG = 0.065 for heft/position; exact world aim hits -12.3° dead horizontal @ t=0.56s!)
    aim_w = _atk_aim_world(t)
    wep_r = (aim_w - (pel_r + tor_r)) * env + 1.6 * rumble + 2.2 * over_k
    f.P.add('weapon',
            x=lag_w(_atk_wep_x, t, LAG_WEAPON, D, 0.06, 0.11) + 5.2 * rumble,
            y=lag_w(_atk_wep_y, t, LAG_WEAPON, D, 0.06, 0.11) + 2.5 * rumble,
            r=wep_r)

    # Neck / hood (LAG = 0.095)
    f.P.add('neck',
            r=lag_w(_atk_neck_r, t, LAG_NECK, D, 0.06, 0.12) + 1.8 * rumble)

    # Fuel tank (LAG = 0.110)
    tank_s = 0.055 * bump(t, 0.12, 0.30, 0.46) + 0.045 * jet_raw
    f.P.add('fuel_tank',
            r=lag_w(_atk_tank_r, t, LAG_TANK, D, 0.06, 0.12) - 2.6 * rumble,
            sx=tank_s, sy=tank_s * 0.90)

    # Frayed coat tails (LAG = 0.130 / 0.145): flutter & trail behind the sweeping lunge!
    jet_cloth = lag_w(lambda u: blast_env(u, 0.36, 0.44, 0.85, 0.96), t, LAG_CLOTH, D, 0.06, 0.12)
    flutter_f = jet_cloth * (6.0 * math.sin(t * 38.0) + 2.8 * math.sin(t * 61.0 + 0.7))
    flutter_b = jet_cloth * (7.8 * math.sin(t * 35.0 - 0.9) + 3.5 * math.sin(t * 55.0 + 0.2))
    f.P.add('coat_hem',
            r=lag_w(_atk_hem_r, t, LAG_CLOTH, D, 0.06, 0.12) + flutter_f,
            sx=0.058 * jet_cloth)
    f.P.add('coat_hem_back',
            r=1.22 * lag_w(_atk_hem_r, t, LAG_BACK, D, 0.06, 0.12) + flutter_b)

    # Fuel hose (LAG = 0.130): sweeps & whips cleanly behind the rising gun!
    hose_jet = lag_w(lambda u: blast_env(u, 0.36, 0.44, 0.85, 0.96), t, LAG_HOSE, D, 0.06, 0.12)
    sweep_prog = ease(seg(t - LAG_HOSE, 0.36, 0.86))
    f.extra['hose_bow'] = f.extra.get('hose_bow', 0.0) + 0.09 * bump(t, 0.10, 0.28, 0.44) + 0.16 * hose_jet
    f.extra['hose_sag'] = f.extra.get('hose_sag', 0.0) - 8.0 * bump(t, 0.10, 0.28, 0.44) + (20.0 - 28.0 * sweep_prog) * hose_jet + 6.0 * rumble
    f.extra['hose_sway'] = f.extra.get('hose_sway', 0.0) - 12.0 * bump(t, 0.10, 0.28, 0.44) + (18.0 + 14.0 * sweep_prog) * hose_jet + 10.0 * rumble
    f.extra['hose_whip'] = 16.0 * hose_jet * math.sin(t * 30.0 - 0.5)

    # Real physical flame-jet angular sweep drag!
    # Barrel sweeps UP (`d(aim)/dt < 0`), so `-d(aim)/dt > 0` bends leftward flame tail DOWNWARD (+16°..+22°)!
    omega_lag = deriv(_atk_aim_world, t - 0.045)
    sweep_lag = clamp(-omega_lag * 0.185, -14.0, 22.5)

    f.glow['goggle_glow'] = clamp(0.16 + 0.34 * bump(t, 0.10, 0.28, 0.42) + 0.86 * jet_raw)
    apply_pilot(
        f, t * env,
        scale=1.0 + 0.75 * bump(t, 0.10, 0.28, 0.42),
        alpha=0.96 * (1.0 - 0.48 * jet_raw),
        freq=24.0,
    )
    apply_flame_stream(
        f, t,
        intensity=clamp(jet_raw * (0.94 + 0.22 * hit_boost)),
        length_mul=1.06 + 0.08 * hit_boost,
        width_mul=1.08,
        whip_freq=25.0,
        whip_amp=1.24,
        flare_intensity=clamp(jet_raw * 1.15 + 0.35 * bump(t, 0.30, 0.36, 0.44)),
        sweep_lag_deg=sweep_lag,
    )
    return f


# ------------------------------------------------------------------
# 4. flame_burst (1.55s, events hit_1 @ 0.46s, hit_2 @ 0.94s) — 双连火舌 Twin Flameburst
#    Crisp 2-beat punch: Shot #1 @ 0.46s -> snappy knee-dip & aggressive barrel pump-cock (0.60..0.80s)
#    -> bigger, longer high-pressure Shot #2 @ 0.94s w/ heavier full-body stagger recoil!
# ------------------------------------------------------------------
def _fb_pel_x(u):
    return key(
        u,
        (0.00, 0.0), (0.09, 10.5), (0.24, -18.0), (0.37, -14.0),
        (0.46, 23.0), (0.56, 15.0), (0.70, -16.0), (0.83, -18.0),
        (0.94, 38.0), (1.08, 30.0), (1.20, -8.0), (1.32, 8.0),
        (1.48, 0.0), (1.55, 0.0),
    )


def _fb_pel_y(u):
    return key(
        u,
        (0.00, 0.0), (0.09, -12.0), (0.24, -38.0), (0.36, -32.0),
        (0.46, -40.0), (0.57, -34.0), (0.70, -58.0), (0.83, -44.0),
        (0.94, -52.0), (1.10, -42.0), (1.23, -24.0), (1.36, -10.0),
        (1.48, 0.0), (1.55, 0.0),
    )


def _fb_pel_r(u):
    return key(
        u,
        (0.00, 0.0), (0.09, -2.0), (0.24, 5.2), (0.37, 4.0),
        (0.46, -6.5), (0.57, -3.5), (0.70, 7.5), (0.83, 4.8),
        (0.94, -9.2), (1.10, -6.8), (1.22, 3.2), (1.46, 0.0), (1.55, 0.0),
    )


def _fb_tor_r(u):
    return key(
        u,
        (0.00, 0.0), (0.09, -2.8), (0.24, 9.5), (0.37, 7.2),
        (0.46, -11.5), (0.57, -6.0), (0.70, 13.5), (0.83, 7.5),
        (0.94, -15.8), (1.09, -11.5), (1.22, 5.5), (1.42, 0.0), (1.55, 0.0),
    )


def _fb_tor_sq(u):
    return key(
        u,
        (0.00, 0.0), (0.09, -0.012), (0.24, -0.032), (0.36, 0.012),
        (0.46, -0.040), (0.58, 0.016), (0.70, -0.046), (0.83, 0.022),
        (0.94, -0.048), (1.10, -0.016), (1.24, 0.024), (1.42, 0.0), (1.55, 0.0),
    )


def _fb_neck_r(u):
    return key(
        u,
        (0.00, 0.0), (0.24, -5.0), (0.37, -3.0), (0.46, 13.5),
        (0.58, 4.0), (0.70, -8.5), (0.83, -4.0), (0.94, 17.5),
        (1.10, 11.0), (1.24, -6.5), (1.42, 0.0), (1.55, 0.0),
    )


def _fb_tank_r(u):
    return key(
        u,
        (0.00, 0.0), (0.24, 6.0), (0.46, -8.5), (0.58, -3.5),
        (0.70, 10.5), (0.83, 4.5), (0.94, -12.5), (1.10, -8.0),
        (1.24, 4.0), (1.40, 0.0), (1.55, 0.0),
    )


def _fb_hem_r(u):
    return key(
        u,
        (0.00, 0.0), (0.24, -5.0), (0.45, 19.0), (0.57, 6.0),
        (0.70, -11.0), (0.82, -5.0), (0.93, 27.0), (1.09, 19.0),
        (1.22, -9.0), (1.38, 0.0), (1.55, 0.0),
    )


def _fb_wep_x(u):
    """Snappy barrel recoil on Shot #1 -> AGGRESSIVE pump-cock yank back (+42) @ 0.70s
    -> slam forward (-20) @ 0.84s -> heavy recoil on Shot #2!"""
    return key(
        u,
        (0.00, 0.0), (0.10, 10.0), (0.24, -6.0), (0.36, -14.0), (0.46, 22.0),
        (0.57, 12.0), (0.70, 42.0), (0.84, -20.0), (0.94, 30.0),
        (1.10, 18.0), (1.25, 8.0), (1.42, 0.0), (1.55, 0.0),
    )


def _fb_wep_y(u):
    return key(
        u,
        (0.00, 0.0), (0.10, 6.0), (0.24, 2.0), (0.36, 2.0), (0.46, 12.0),
        (0.57, 6.0), (0.70, 22.0), (0.84, 6.0), (0.94, 16.0),
        (1.10, 10.0), (1.26, 4.0), (1.42, 0.0), (1.55, 0.0),
    )


def _fb_aim_world(u):
    return key(
        u,
        (0.00, 0.0), (0.22, 4.5), (0.38, -9.0), (0.46, -10.0),
        (0.56, -7.5), (0.70, 7.5), (0.84, -14.0), (0.94, -15.5),
        (1.10, -14.0), (1.26, 3.5), (1.44, 0.0), (1.55, 0.0),
    )


def anim_flame_burst(t):
    f = Frame()
    D = 1.55
    env = hold(t, 0.0, 0.08, 1.38, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    # Crisp 2-beat explosive bursts with clean flame-OFF pump gap (0.59..0.84s)!
    blast1 = blast_env(t, 0.38, 0.46, 0.52, 0.59)   # Explosive punchy Shot #1 @ 0.46s!
    pump = bump(t, 0.59, 0.70, 0.81)                # Snappy mid-cycle knee-dip & barrel pump-cock!
    blast2 = blast_env(t, 0.86, 0.94, 1.06, 1.17)   # Bigger, longer high-pressure Shot #2 @ 0.94s!
    bl_any = clamp(blast1 + blast2)

    rumble = bl_any * (0.65 * math.sin(t * 58.0) + 0.35 * math.sin(t * 39.0))
    k1 = kick(t, 0.42, freq=6.8, damp=12.0) * hold(t, 0.38, 0.42, 0.58, 0.68)
    k2 = kick(t, 0.90, freq=5.8, damp=9.5) * hold(t, 0.86, 0.90, 1.24, 1.40)

    # Footwork: quick step forward (-36px) -> digs extra -10px (-46px total) during pump -> damped step back!
    foot_l_x = key(
        t,
        (0.00, 0.0), (0.08, 0.0), (0.24, -36.0), (0.64, -36.0),
        (0.76, -46.0), (1.24, -46.0), (1.46, 0.0), (1.55, 0.0),
    )
    foot_l_lift = bump(t, 0.08, 0.16, 0.24) + 0.35 * bump(t, 0.64, 0.70, 0.76) + 0.85 * bump(t, 1.24, 1.35, 1.46)
    f.extra['foot_l'] = (foot_l_x, 24.0 * foot_l_lift)
    f.extra['foot_l_rot'] = -10.0 * bump(t, 0.08, 0.16, 0.24) - 9.0 * bump(t, 1.24, 1.35, 1.46)
    f.extra['foot_r'] = (+9.0 * blast2 + 4.0 * blast1, 0.0)

    # Pelvis (LAG = 0.000)
    pel_r = lag_w(_fb_pel_r, t, LAG_PELVIS, D, 0.05, 0.10) - 1.2 * k1 - 1.8 * k2
    f.P.add('pelvis',
            x=lag_w(_fb_pel_x, t, LAG_PELVIS, D, 0.05, 0.10) + 5.5 * k1 + 8.5 * k2 + 4.2 * rumble,
            y=lag_w(_fb_pel_y, t, LAG_PELVIS, D, 0.05, 0.10) - 2.5 * k1 - 4.0 * k2,
            r=pel_r)

    # Torso (LAG = 0.045) + volume-preserving impact/pump squash-stretch!
    tor_r = lag_w(_fb_tor_r, t, LAG_TORSO, D, 0.06, 0.11) - 2.0 * k1 - 3.0 * k2 - 1.6 * rumble
    dsx, dsy = squash_stretch(lag_w(_fb_tor_sq, t, LAG_TORSO, D, 0.06, 0.11) - 0.007 * rumble)
    f.P.add('torso',
            r=tor_r,
            x=0.45 * lag_w(_fb_pel_x, t, LAG_TORSO, D, 0.06, 0.11) + 2.5 * rumble,
            y=0.14 * lag_w(_fb_pel_y, t, LAG_TORSO, D, 0.06, 0.11),
            sx=dsx, sy=dsy)

    # Subtle pump-cock hand tug on right mitten during 0.60..0.80s!
    f.extra['front_hand_off'] = (+14.0 * pump, +10.0 * pump)
    f.extra['front_wrist_rot'] = +14.0 * pump

    # Weapon (LAG = 0.065 for forceful recoil & pump snap; exact shot aim synced to hit_1 & hit_2!)
    aim_w = _fb_aim_world(t)
    wep_r = (aim_w - (pel_r + tor_r)) * env + 2.4 * rumble + 2.2 * k1 + 2.8 * k2
    f.P.add('weapon',
            x=lag_w(_fb_wep_x, t, LAG_WEAPON, D, 0.06, 0.11) + 7.0 * k1 + 10.0 * k2 + 6.5 * rumble,
            y=lag_w(_fb_wep_y, t, LAG_WEAPON, D, 0.06, 0.11) + 3.0 * rumble,
            r=wep_r)

    # Neck / hood (LAG = 0.095 — delayed head snap on BOTH shots!)
    f.P.add('neck',
            r=lag_w(_fb_neck_r, t, LAG_NECK, D, 0.06, 0.12) + 2.2 * rumble)

    # Fuel tank (LAG = 0.110 — surges on mid-cycle pump!)
    tank_s = 0.045 * bump(t, 0.10, 0.24, 0.38) + 0.105 * pump + 0.065 * blast2 + 0.012 * rumble
    f.P.add('fuel_tank',
            r=lag_w(_fb_tank_r, t, LAG_TANK, D, 0.06, 0.12) - 2.8 * rumble,
            sx=tank_s, sy=tank_s * 0.88)

    # Coat tails (LAG = 0.130 / 0.145)
    bl_cloth = lag_w(lambda u: clamp(blast_env(u, 0.38, 0.46, 0.52, 0.59) + blast_env(u, 0.86, 0.94, 1.06, 1.17)),
                     t, LAG_CLOTH, D, 0.06, 0.12)
    flutter_f = bl_cloth * (6.2 * math.sin(t * 39.0) + 2.8 * math.sin(t * 63.0 + 0.9))
    flutter_b = bl_cloth * (8.0 * math.sin(t * 35.0 - 0.7) + 3.6 * math.sin(t * 57.0 + 0.1))
    f.P.add('coat_hem',
            r=lag_w(_fb_hem_r, t, LAG_CLOTH, D, 0.06, 0.12) + flutter_f,
            sx=0.056 * bl_cloth)
    f.P.add('coat_hem_back',
            r=1.24 * lag_w(_fb_hem_r, t, LAG_BACK, D, 0.06, 0.12) + flutter_b)

    # Fuel hose (LAG = 0.130 — delayed snap on Shot #1, pressurized bow on pump, violent whip on Shot #2!)
    b1_h = lag_w(lambda u: blast_env(u, 0.38, 0.46, 0.52, 0.59), t, LAG_HOSE, D, 0.06, 0.12)
    b2_h = lag_w(lambda u: blast_env(u, 0.86, 0.94, 1.06, 1.17), t, LAG_HOSE, D, 0.06, 0.12)
    pm_h = lag_w(lambda u: bump(u, 0.59, 0.70, 0.81), t, LAG_HOSE, D, 0.06, 0.12)
    f.extra['hose_bow'] = f.extra.get('hose_bow', 0.0) + 0.14 * b1_h + 0.21 * pm_h + 0.24 * b2_h
    f.extra['hose_sag'] = f.extra.get('hose_sag', 0.0) + 16.0 * b1_h - 20.0 * pm_h + 26.0 * b2_h
    f.extra['hose_sway'] = f.extra.get('hose_sway', 0.0) + 28.0 * b1_h - 18.0 * pm_h + 36.0 * b2_h + 12.0 * rumble
    f.extra['hose_whip'] = 18.0 * (b1_h + 1.3 * b2_h) * math.sin(t * 32.0 - 0.6)

    # Ember glow on pump gap + blazing goggles on both shots!
    ember = pump * (0.20 + 0.10 * math.sin(t * 46.0))
    f.glow['goggle_glow'] = clamp(0.16 + 0.28 * bump(t, 0.08, 0.22, 0.36) + 0.76 * blast1 + 0.48 * pump + 0.92 * blast2)
    apply_pilot(
        f, t * env,
        scale=1.0 + 1.05 * pump,
        alpha=0.96 * (1.0 - 0.52 * bl_any),
        freq=28.0,
    )

    is_shot2 = t >= 0.72
    jet_int = clamp(0.95 * blast1 + 1.16 * blast2)
    sweep_vel = deriv(_fb_aim_world, t - 0.035)
    apply_flame_stream(
        f, t,
        intensity=jet_int,
        length_mul=0.90 if not is_shot2 else 1.24,
        width_mul=1.02 if not is_shot2 else 1.20,
        whip_freq=27.0,
        whip_amp=1.18 if not is_shot2 else 1.40,
        flare_intensity=clamp(1.12 * blast1 + 1.28 * blast2 + ember),
        sweep_lag_deg=clamp(-sweep_vel * 0.12, -10.0, 10.0),
    )
    return f


# ------------------------------------------------------------------
# 5. power_up (1.35s, event release @ 0.66s) — 加压蓄燃 Pressurize
#    Two snappy elastic pump crunches (0.18..0.34 & 0.38..0.56) using sharp key() curves,
#    fuel_tank pulsing +0.07 -> +0.13 + shudder, hose bowing wide -> proud tall stretch @ 0.66s!
# ------------------------------------------------------------------
def _pu_pel_x(u):
    return key(
        u,
        (0.00, 0.0), (0.14, 6.0), (0.23, 14.0), (0.33, 4.0),
        (0.46, 17.0), (0.55, 6.0), (0.66, -10.0), (0.82, -8.0),
        (1.04, 4.0), (1.22, 0.0), (1.35, 0.0),
    )


def _pu_pel_y(u):
    return key(
        u,
        (0.00, 0.0), (0.14, -22.0), (0.23, -48.0), (0.33, -24.0),
        (0.46, -60.0), (0.55, -36.0), (0.66, 0.0), (0.82, -2.0),
        (1.04, -14.0), (1.18, 0.0), (1.28, 0.0), (1.35, 0.0),
    )


def _pu_pel_r(u):
    return key(
        u,
        (0.00, 0.0), (0.14, 3.5), (0.23, 8.0), (0.33, 3.2),
        (0.46, 9.8), (0.55, 5.0), (0.66, -6.5), (0.82, -5.2),
        (1.04, 2.5), (1.24, 0.0), (1.35, 0.0),
    )


def _pu_tor_r(u):
    return key(
        u,
        (0.00, 0.0), (0.14, 6.5), (0.23, 14.5), (0.33, 5.5),
        (0.46, 18.2), (0.55, 9.0), (0.66, -13.5), (0.82, -10.5),
        (1.04, 4.2), (1.22, 0.0), (1.35, 0.0),
    )


def _pu_tor_sq(u):
    """Snappy elastic squash on both pump crunches -> proud tall stretch (+0.046) @ 0.66s -> buoyant settle!"""
    return key(
        u,
        (0.00, 0.0), (0.14, -0.018), (0.23, -0.044), (0.33, 0.016),
        (0.46, -0.050), (0.55, 0.008), (0.66, 0.046), (0.82, 0.032),
        (1.04, -0.020), (1.18, 0.010), (1.25, 0.0), (1.35, 0.0),
    )


def _pu_neck_r(u):
    return key(
        u,
        (0.00, 0.0), (0.23, 10.5), (0.33, 4.0), (0.46, 13.5),
        (0.55, 6.0), (0.66, -16.0), (0.83, -12.0), (1.05, 5.0),
        (1.22, 0.0), (1.35, 0.0),
    )


def _pu_tank_swell(u):
    """Fuel tank visibly pulses bigger on each pump (+0.075 -> +0.130) & surges +0.145 @ 0.66s!"""
    return key(
        u,
        (0.00, 0.0), (0.14, 0.025), (0.24, 0.075), (0.34, 0.048),
        (0.47, 0.130), (0.56, 0.108), (0.66, 0.145), (0.84, 0.115),
        (1.06, 0.035), (1.22, 0.0), (1.35, 0.0),
    )


def _pu_tank_r(u):
    return key(
        u,
        (0.00, 0.0), (0.23, 6.5), (0.33, 2.0), (0.46, 9.0),
        (0.66, -9.5), (0.84, -7.0), (1.06, 3.0), (1.22, 0.0), (1.35, 0.0),
    )


def _pu_hem_r(u):
    return key(
        u,
        (0.00, 0.0), (0.23, -10.0), (0.33, -3.5), (0.46, -13.0),
        (0.65, 14.5), (0.83, 10.5), (1.04, -5.0), (1.20, 0.0), (1.35, 0.0),
    )


def _pu_wep_x(u):
    return key(
        u,
        (0.00, 0.0), (0.23, 24.0), (0.33, 6.0), (0.46, 30.0),
        (0.55, 12.0), (0.66, -18.0), (0.84, -14.0), (1.06, 6.0),
        (1.22, 0.0), (1.35, 0.0),
    )


def _pu_wep_y(u):
    return key(
        u,
        (0.00, 0.0), (0.23, -16.0), (0.33, -4.0), (0.46, -22.0),
        (0.55, -6.0), (0.66, 26.0), (0.84, 20.0), (1.06, -6.0),
        (1.22, 0.0), (1.35, 0.0),
    )


def _pu_aim_world(u):
    return key(
        u,
        (0.00, 0.0), (0.23, 11.5), (0.33, 4.5), (0.46, 14.5),
        (0.55, 6.0), (0.66, -27.5), (0.84, -22.0), (1.06, 4.0),
        (1.24, 0.0), (1.35, 0.0),
    )


def anim_power_up(t):
    f = Frame()
    D = 1.35
    env = hold(t, 0.0, 0.08, 1.19, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    pump1 = bump(t, 0.16, 0.23, 0.34)
    pump2 = bump(t, 0.36, 0.46, 0.56)
    pumps = pump1 + 1.30 * pump2
    rev = hold(t, 0.56, 0.65, 0.84, 1.06)
    peak = bump(t, 0.56, 0.66, 0.94)
    shudder = (rev + 0.55 * pump2) * (0.65 * math.sin(t * 62.0) + 0.35 * math.sin(t * 41.0))
    pop_k = kick(t, 0.64, freq=5.2, damp=9.5) * hold(t, 0.62, 0.65, 1.02, 1.22)

    # Footwork: hops subtly wider (-14px) for grounded stability, steps smoothly back!
    brace_w = hold(t, 0.04, 0.18, 1.04, 1.24)
    step_lift = bump(t, 0.04, 0.11, 0.18) + bump(t, 1.04, 1.14, 1.24)
    f.extra['foot_l'] = (-14.0 * brace_w, 14.0 * step_lift)
    f.extra['foot_l_rot'] = -6.0 * step_lift

    # Pelvis (LAG = 0.000)
    pel_r = lag_w(_pu_pel_r, t, LAG_PELVIS, D, 0.05, 0.10) - 1.2 * pop_k
    f.P.add('pelvis',
            x=lag_w(_pu_pel_x, t, LAG_PELVIS, D, 0.05, 0.10),
            y=lag_w(_pu_pel_y, t, LAG_PELVIS, D, 0.05, 0.10) + 2.0 * pop_k,
            r=pel_r)

    # Torso (LAG = 0.045) + snappy elastic pump squash -> proud tall stretch @ 0.66s!
    tor_r = lag_w(_pu_tor_r, t, LAG_TORSO, D, 0.06, 0.11) - 1.8 * shudder - 1.8 * pop_k
    dsx, dsy = squash_stretch(lag_w(_pu_tor_sq, t, LAG_TORSO, D, 0.06, 0.11) + 0.006 * shudder)
    f.P.add('torso',
            r=tor_r,
            y=0.22 * lag_w(_pu_pel_y, t, LAG_TORSO, D, 0.06, 0.11) + 15.0 * peak,
            sx=dsx, sy=dsy)

    # Right hand visibly cranks the pressure pump on both beats!
    f.extra['front_hand_off'] = (-26.0 * pumps, +24.0 * pumps)
    f.extra['front_wrist_rot'] = +18.0 * pumps

    # Weapon (LAG = 0.065 for pump inertia; skyward aim synchronized cleanly to release @ 0.66s!)
    aim_w = _pu_aim_world(t)
    wep_r = (aim_w - (pel_r + tor_r)) * env + 2.4 * shudder + 2.0 * pop_k
    f.P.add('weapon',
            x=lag_w(_pu_wep_x, t, LAG_WEAPON, D, 0.06, 0.11) + 4.5 * shudder,
            y=lag_w(_pu_wep_y, t, LAG_WEAPON, D, 0.06, 0.11) + 3.2 * shudder,
            r=wep_r)

    # Neck / hood (LAG = 0.095)
    f.P.add('neck',
            r=lag_w(_pu_neck_r, t, LAG_NECK, D, 0.06, 0.12) + 2.2 * shudder,
            y=7.5 * lag_w(lambda u: bump(u, 0.54, 0.66, 0.98), t, LAG_NECK, D, 0.06, 0.12))

    # Backpack fuel tank: visibly swells +0.075 -> +0.130 -> +0.145 + high-pressure shudder!
    swell = lag_w(_pu_tank_swell, t, 0.055, D, 0.06, 0.12) + 0.018 * shudder
    f.P.add('fuel_tank',
            r=lag_w(_pu_tank_r, t, LAG_TANK, D, 0.06, 0.12) - 3.0 * shudder,
            sx=swell, sy=swell * 0.90)

    # Frayed coat hems (LAG = 0.130 / 0.145)
    f.P.add('coat_hem',
            r=lag_w(_pu_hem_r, t, LAG_CLOTH, D, 0.06, 0.12) + 3.5 * shudder,
            sx=0.055 * hold(t, 0.10, 0.24, 0.56, 0.72))
    f.P.add('coat_hem_back',
            r=1.25 * lag_w(_pu_hem_r, t, LAG_BACK, D, 0.06, 0.12) + 4.8 * shudder)

    # Fuel hose (LAG = 0.110): visibly bows progressively wider under mounting internal pressure!
    bow_p = lag_w(_pu_tank_swell, t, 0.095, D, 0.06, 0.12)
    f.extra['hose_bow'] = f.extra.get('hose_bow', 0.0) + 2.25 * bow_p + 0.045 * shudder
    f.extra['hose_sag'] = f.extra.get('hose_sag', 0.0) + 14.0 * pumps - 22.0 * rev
    f.extra['hose_sway'] = f.extra.get('hose_sway', 0.0) + 16.0 * pumps - 12.0 * rev + 10.0 * shudder
    f.extra['hose_whip'] = 12.0 * shudder

    # Blazing amber goggles, huge 2.6x pilot flame, and roaring strobing additive muzzle_flare @ 0.66s!
    f.glow['goggle_glow'] = clamp(0.16 + 0.34 * pump1 + 0.58 * pump2 + 0.95 * peak + 0.65 * rev)
    apply_pilot(
        f, t * env,
        scale=1.0 + 0.60 * pump1 + 1.05 * pump2 + 1.75 * peak + 0.80 * rev,
        alpha=0.96,
        freq=32.0,
    )
    apply_flame_stream(
        f, t,
        intensity=0.0,
        flare_intensity=clamp(0.32 * pump2 + 1.24 * peak + 0.65 * rev),
    )
    return f


# ------------------------------------------------------------------
# 6. hurt (0.55s) — Instant 0.06s Impact Snap, Boot Slide/Lift, Delayed Head Whiplash & Hose Whip!
# ------------------------------------------------------------------
def _hurt_imp(u):
    return key(u, (0.00, 0.0), (0.06, 1.00), (0.14, 0.86), (0.28, 0.32), (0.43, 0.0), (0.55, 0.0))


def anim_hurt(t):
    f = Frame()
    D = 0.55
    env = hold(t, 0.0, 0.03, 0.44, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    imp_pel  = lag_w(_hurt_imp, t, 0.000, D, 0.02, 0.09)
    imp_tor  = lag_w(_hurt_imp, t, 0.030, D, 0.02, 0.10)
    imp_wep  = lag_w(_hurt_imp, t, 0.045, D, 0.02, 0.10)
    imp_tank = lag_w(_hurt_imp, t, 0.085, D, 0.02, 0.11)
    imp_clth = lag_w(_hurt_imp, t, 0.095, D, 0.02, 0.11)
    imp_back = lag_w(_hurt_imp, t, 0.110, D, 0.02, 0.11)
    imp_hose = lag_w(_hurt_imp, t, 0.100, D, 0.02, 0.11)

    osc_pel  = kick(t, 0.06, freq=6.0, damp=7.8) * hold(t, 0.0, 0.03, 0.41, D)
    osc_tor  = kick(t, 0.09, freq=5.8, damp=7.5) * hold(t, 0.0, 0.03, 0.41, D)
    osc_neck = kick(t, 0.13, freq=5.4, damp=7.0) * hold(t, 0.0, 0.03, 0.42, D)
    osc_clth = kick(t, 0.12, freq=5.6, damp=6.8) * hold(t, 0.0, 0.03, 0.42, D)

    # Front boot genuinely lifts off floor & skids backward under instant 0.06s hit!
    foot_l_x = key(t, (0.00, 0.0), (0.08, 32.0), (0.20, 26.0), (0.34, 8.0), (0.47, 0.0), (0.55, 0.0))
    foot_l_y = key(t, (0.00, 0.0), (0.08, 30.0), (0.17, 18.0), (0.28, 0.0), (0.55, 0.0))
    f.extra['foot_l'] = (foot_l_x, foot_l_y)
    f.extra['foot_l_rot'] = -19.0 * key(t, (0.00, 0.0), (0.08, 1.0), (0.26, 0.2), (0.42, 0.0), (0.55, 0.0))

    # Pelvis (0.000s) & Torso (+0.030s) whip violently backward!
    pel_r = -10.8 * imp_pel - 2.6 * osc_pel
    tor_r = -18.5 * imp_tor - 4.2 * osc_tor
    dsx, dsy = squash_stretch(-0.044 * imp_tor + 0.018 * osc_tor)
    f.P.add('pelvis',
            x=+50.0 * imp_pel + 8.5 * osc_pel,
            y=-22.0 * imp_pel,
            r=pel_r)
    f.P.add('torso', r=tor_r, x=+13.5 * imp_tor, sx=dsx, sy=dsy)

    # Head/hood lags +0.05s AFTER chest! First snaps forward from inertia (+16° @ 0.06s),
    # THEN whips violently backward (-22° @ 0.15s) with damped whiplash!
    neck_whip = key(
        t,
        (0.00, 0.0), (0.06, 16.5), (0.15, -22.5),
        (0.28, -9.0), (0.39, 3.0), (0.49, 0.0), (0.55, 0.0),
    )
    f.P.add('neck', r=neck_whip + 5.2 * osc_neck, y=-8.0 * imp_tor)

    # Heavy tank & coat tails snap backward with damped oscillation!
    f.P.add('fuel_tank', r=-15.5 * imp_tank + 5.5 * osc_clth, y=+14.0 * imp_tank)
    f.P.add('coat_hem', r=-17.0 * imp_clth + 7.5 * osc_clth)
    f.P.add('coat_hem_back', r=-22.0 * imp_back + 9.5 * osc_clth)

    # Barrel flies awkwardly skyward on hit!
    f.P.add('weapon',
            x=+22.0 * imp_wep + 5.0 * osc_tor,
            y=+26.0 * imp_wep,
            r=-13.5 * imp_wep + 5.0 * osc_tor)

    # Hose snaps wildly backward with damped whip wave!
    f.extra['hose_bow'] = f.extra.get('hose_bow', 0.0) - 0.07 * imp_hose
    f.extra['hose_sag'] = f.extra.get('hose_sag', 0.0) - 26.0 * imp_hose + 13.0 * osc_clth
    f.extra['hose_sway'] = f.extra.get('hose_sway', 0.0) + 42.0 * imp_hose + 19.0 * osc_clth
    f.extra['hose_whip'] = 24.0 * osc_clth

    fl = bump(t, 0.0, 0.06, 0.22)
    f.tint = (1.0, 1.0 - 0.25 * fl, 1.0 - 0.25 * fl, 1.0)
    f.glow['goggle_glow'] = clamp(0.16 * (1.0 - 0.82 * imp_pel))
    apply_pilot(f, t * env, scale=1.0 - 0.38 * imp_wep, alpha=0.96, freq=30.0)
    apply_flame_stream(f, t, 0.0)
    return f


# ------------------------------------------------------------------
# 7. die (1.30s) — Gravity & Multi-Impact Collapse:
#    0.00..0.24s shock -> 0.24..0.52s knee buckle + knee-impact bounce (0.48..0.56s)
#    -> 0.56..0.92s heavy slump onto floor y=0 + weapon thud micro-bounce (0.88..0.98s)
#    -> 0.98..1.30s delayed limp hood nod, tank roll settle, hose drop above y=0, flickering goggles!
# ------------------------------------------------------------------
def _die_pel_x(u):
    return key(
        u,
        (0.00, 0.0), (0.11, 24.0), (0.24, 12.0), (0.48, -14.0),
        (0.56, -15.0), (0.88, -22.0), (0.94, -20.0), (1.06, -22.0), (1.30, -22.0),
    )


def _die_pel_y(u):
    """Gravity drop w/ distinct knee-impact bounce (0.48..0.56s) + heavy floor slump & thud bounce (0.88..0.98s)!"""
    return key(
        u,
        (0.00, 0.0), (0.11, -14.0), (0.24, -18.0), (0.48, -60.0),
        (0.52, -46.0), (0.57, -56.0), (0.88, -82.0), (0.92, -73.0),
        (0.98, -80.0), (1.30, -80.0),
    )


def _die_pel_r(u):
    return key(
        u,
        (0.00, 0.0), (0.11, -7.5), (0.24, -3.5), (0.48, 7.5),
        (0.53, 5.5), (0.58, 7.8), (0.88, 12.0), (0.93, 10.2),
        (1.02, 11.5), (1.30, 11.5),
    )


def _die_tor_r(u):
    return key(
        u,
        (0.00, 0.0), (0.11, -12.5), (0.24, -5.0), (0.48, 13.5),
        (0.53, 10.0), (0.59, 13.0), (0.88, 21.0), (0.93, 18.0),
        (1.04, 20.0), (1.30, 20.0),
    )


def _die_tor_sq(u):
    return key(
        u,
        (0.00, 0.0), (0.11, -0.028), (0.24, 0.014), (0.48, -0.046),
        (0.53, 0.015), (0.62, -0.010), (0.88, -0.036), (0.94, 0.008),
        (1.05, -0.012), (1.30, -0.012),
    )


def _die_neck_r(u):
    """Delayed limp hood nod AFTER body & weapon settle (0.98..1.24s)!"""
    return key(
        u,
        (0.00, 0.0), (0.10, -16.0), (0.26, -6.0), (0.48, 28.0),
        (0.55, 22.0), (0.86, 46.0), (0.96, 56.0), (1.06, 49.0),
        (1.16, 53.0), (1.30, 53.0),
    )


def _die_tank_r(u):
    """Heavy backpack tank rolls slightly farther forward (1.02s) then settles back!"""
    return key(
        u,
        (0.00, 0.0), (0.11, -10.0), (0.25, -4.0), (0.48, 19.0),
        (0.54, 15.0), (0.88, 33.0), (0.98, 36.5), (1.12, 32.0), (1.30, 32.0),
    )


def _die_wep_x(u):
    return key(
        u,
        (0.00, 0.0), (0.11, 14.0), (0.24, 8.0), (0.48, 8.0),
        (0.55, 10.0), (0.88, 14.0), (0.94, 16.0), (1.02, 14.0), (1.30, 14.0),
    )


def _die_wep_y(u):
    """Weapon slams onto floor y=0 @ 0.88s -> crisp rigid brass micro-bounce (+12px @ 0.92s) -> flat @ 0.98s!
    Kept within torso-local arm-IK envelope so BOTH mittens stay 0.00px locked onto gun!"""
    return key(
        u,
        (0.00, 0.0), (0.11, 14.0), (0.24, 8.0), (0.48, 10.0),
        (0.53, 18.0), (0.58, 12.0), (0.88, 18.0), (0.92, 30.0),
        (0.98, 20.0), (1.30, 20.0),
    )


def _die_wep_aim(u):
    return key(
        u,
        (0.00, 0.0), (0.11, -11.0), (0.26, -6.0), (0.48, -11.5),
        (0.54, -8.5), (0.88, -11.5), (0.92, -6.5), (0.98, -10.5), (1.30, -10.5),
    )


def anim_die(t):
    f = Frame()
    start_idle = 1.0 - ease(seg(t, 0.0, 0.10))
    idle_pose(f, 0.0, start_idle, fx=False)

    # Feet slide naturally BACKWARD as knees buckle forward; subtle rear-boot toe lift keeps sole cleanly >= y=0!
    foot_prog = key(t, (0.00, 0.0), (0.18, 0.0), (0.48, 0.60), (0.56, 0.62), (0.88, 1.0), (1.30, 1.0))
    f.extra['foot_l'] = (+40.0 * foot_prog, +2.0 * foot_prog)
    f.extra['foot_r'] = (+22.0 * foot_prog, +14.0 * foot_prog)
    f.extra['foot_l_rot'] = -14.0 * foot_prog
    f.extra['foot_r_rot'] = -16.0 * foot_prog

    # Pelvis (LAG = 0.000): shock -> gravity knee slam & bounce (0.48..0.56) -> floor slump & thud!
    pel_r = _die_pel_r(t)
    f.P.add('pelvis', x=_die_pel_x(t), y=_die_pel_y(t), r=pel_r)

    # Torso (LAG = 0.045): drops low with pelvis & pitches forward w/ knee-bounce & floor-slump squash!
    tor_r = _die_tor_r(t - LAG_TORSO)
    dsx, dsy = squash_stretch(_die_tor_sq(t - LAG_TORSO))
    f.P.add('torso',
            r=tor_r,
            x=-16.0 * ease(seg(t - LAG_TORSO, 0.22, 0.88)),
            y=-36.0 * ease(seg(t - LAG_TORSO, 0.22, 0.88)),
            sx=dsx, sy=dsy)

    # Coat hems tuck cleanly above y=0 as body collapses
    slump_c = ease(seg(t - LAG_CLOTH, 0.36, 0.92))
    f.P.add('coat_hem', r=-10.0 * slump_c, y=+18.0 * slump_c)
    f.P.add('coat_hem_back', r=-12.0 * ease(seg(t - LAG_BACK, 0.36, 0.94)), y=+20.0 * slump_c)

    # Neck / hood (LAG = 0.095): delayed limp hood nod after weapon thud!
    f.P.add('neck', r=_die_neck_r(t - LAG_NECK))

    # Heavy backpack tank (LAG = 0.110): rolls forward over slumped shoulders & settles!
    f.P.add('fuel_tank',
            r=_die_tank_r(t - LAG_TANK),
            y=-14.0 * ease(seg(t - LAG_TANK, 0.22, 0.92)))

    # Flamethrower: drops flat onto floor y=0 w/ crisp brass thud micro-bounce (0.88..0.98s)!
    # Both hands stay 100% locked onto barrel & stock, underslung canister stays cleanly >= y=0!
    aim_w = _die_wep_aim(t - 0.035)
    aim_blend = 1.0 - start_idle
    wep_r = (aim_w - (pel_r + tor_r)) * aim_blend
    f.P.add('weapon', x=_die_wep_x(t - 0.035), y=_die_wep_y(t - 0.035), r=wep_r)

    # Fuel hose (LAG = 0.130): drops softly & coils cleanly ABOVE y=0 (never clipping below floor)!
    hose_d = ease(seg(t - LAG_HOSE, 0.16, 1.04))
    hose_b = kick(t, 0.95, freq=2.8, damp=7.5) * seg(t, 0.95, 1.00)
    f.extra['hose_bow'] = f.extra.get('hose_bow', 0.0) - 0.08 * hose_d
    f.extra['hose_sag'] = f.extra.get('hose_sag', 0.0) - 64.0 * hose_d + 10.0 * hose_b
    f.extra['hose_sway'] = f.extra.get('hose_sway', 0.0) + 36.0 * hose_d + 12.0 * hose_b

    # Goggles flicker out across knee-slam & weapon-thud before fading dark by 1.18s!
    g_base = 1.0 - ease(seg(t, 0.18, 1.16))
    g_flicker = (
        1.0
        - 0.55 * bump(t, 0.22, 0.28, 0.35)
        - 0.65 * bump(t, 0.46, 0.53, 0.62)
        - 0.70 * bump(t, 0.80, 0.88, 0.98)
    )
    f.glow['goggle_glow'] = clamp(0.16 * g_base * max(0.0, g_flicker))

    # Pilot spark sputters out on knee impact (~0.48s)
    snuff = 1.0 - ease(seg(t, 0.08, 0.48))
    sputter = 1.0 - 0.50 * bump(t, 0.22, 0.28, 0.34)
    apply_pilot(
        f, t * (1.0 - start_idle),
        scale=0.35 + 0.65 * snuff * sputter,
        alpha=0.96 * snuff * sputter,
        freq=22.0,
    )
    apply_flame_stream(f, t, 0.0)
    return f


# ------------------------------------------------------------------
# 8. summon (0.80s, COLD_START) — Staggered Crouched Rise, Tall Overshoot & Ignition into idle_loop(0)!
# ------------------------------------------------------------------
def _sum_rise(u):
    return key(u, (-0.20, 1.0), (0.00, 1.0), (0.28, 0.44), (0.46, -0.08), (0.60, 0.05), (0.72, 0.0), (0.80, 0.0))


def anim_summon(t):
    f = Frame()
    D = 0.80
    end_idle = ease(seg(t, 0.62, D))
    idle_pose(f, 0.0, end_idle, fx=False)

    r_pel  = lag_end(_sum_rise, t, LAG_PELVIS, D, 0.10)
    r_tor  = lag_end(_sum_rise, t, LAG_TORSO, D, 0.12)
    r_wep  = lag_end(_sum_rise, t, LAG_WEAPON, D, 0.12)
    r_neck = lag_end(_sum_rise, t, LAG_NECK, D, 0.13)
    r_tank = lag_end(_sum_rise, t, LAG_TANK, D, 0.13)
    r_clth = lag_end(_sum_rise, t, LAG_CLOTH, D, 0.13)
    r_back = lag_end(_sum_rise, t, LAG_BACK, D, 0.13)
    r_hose = lag_end(_sum_rise, t, LAG_HOSE, D, 0.13)

    ign = bump(t, 0.28, 0.42, 0.62)

    # Front boot steps smoothly out of narrow spawn crouch into wide idle stance
    f.extra['foot_l'] = (+22.0 * max(0.0, r_pel), 12.0 * bump(t, 0.12, 0.26, 0.42))
    f.extra['foot_l_rot'] = -6.0 * bump(t, 0.12, 0.26, 0.42)

    f.P.add('pelvis', x=+36.0 * r_pel, y=-64.0 * r_pel, r=+9.5 * r_pel)
    dsx, dsy = squash_stretch(-0.036 * r_tor + 0.028 * bump(t, 0.36, 0.48, 0.64))
    f.P.add('torso', r=+19.0 * r_tor - 5.5 * ign, y=-12.0 * r_tor, sx=dsx, sy=dsy)
    f.P.add('coat_hem', r=-9.0 * r_clth + 5.0 * ign)
    f.P.add('coat_hem_back', r=-11.5 * r_back + 6.5 * ign)
    f.P.add('neck', r=+12.0 * r_neck - 8.0 * ign)
    f.P.add('fuel_tank', r=+7.0 * r_tank)
    f.P.add('weapon',
            x=+24.0 * r_wep - 14.0 * ign,
            y=+6.0 * r_wep + 12.0 * ign,
            r=+2.0 * r_wep - 9.0 * ign)
    f.extra['hose_sag'] = f.extra.get('hose_sag', 0.0) + 15.0 * r_hose
    f.extra['hose_sway'] = f.extra.get('hose_sway', 0.0) + 18.0 * r_hose

    fade_in = ease(seg(t, 0.0, 0.22))
    f.tint = (1.0, 1.0, 1.0, fade_in)
    pilot_on = ease(seg(t, 0.26, 0.38))
    f.glow['goggle_glow'] = clamp(0.16 * fade_in + 0.64 * ign)
    apply_pilot(
        f, t * (1.0 - end_idle),
        scale=0.60 + 0.40 * pilot_on + 0.85 * ign,
        alpha=0.96 * pilot_on,
        freq=26.0,
    )
    apply_flame_stream(f, t, intensity=0.0, flare_intensity=0.72 * ign)
    return f


# ------------------------------------------------------------------
# 9. revive (0.80s, COLD_START) — Staggered Push-Up from Collapsed Kneel & Re-Ignite into idle_loop(0)!
# ------------------------------------------------------------------
def _rev_low(u):
    return key(u, (-0.20, 1.0), (0.00, 1.0), (0.28, 0.46), (0.48, -0.07), (0.61, 0.04), (0.72, 0.0), (0.80, 0.0))


def anim_revive(t):
    f = Frame()
    D = 0.80
    end_idle = ease(seg(t, 0.62, D))
    idle_pose(f, 0.0, end_idle, fx=False)

    l_pel  = lag_end(_rev_low, t, LAG_PELVIS, D, 0.10)
    l_tor  = lag_end(_rev_low, t, LAG_TORSO, D, 0.12)
    l_wep  = lag_end(_rev_low, t, LAG_WEAPON, D, 0.12)
    l_neck = lag_end(_rev_low, t, LAG_NECK, D, 0.13)
    l_tank = lag_end(_rev_low, t, LAG_TANK, D, 0.13)
    l_clth = lag_end(_rev_low, t, LAG_CLOTH, D, 0.13)
    l_back = lag_end(_rev_low, t, LAG_BACK, D, 0.13)
    l_hose = lag_end(_rev_low, t, LAG_HOSE, D, 0.13)

    ign = bump(t, 0.32, 0.46, 0.65)
    clamped_pel = max(0.0, l_pel)

    f.extra['foot_l'] = (+38.0 * clamped_pel, +2.0 * clamped_pel + 14.0 * bump(t, 0.22, 0.36, 0.50))
    f.extra['foot_r'] = (+22.0 * clamped_pel, +12.0 * clamped_pel)
    f.extra['foot_l_rot'] = -14.0 * clamped_pel
    f.extra['foot_r_rot'] = -14.0 * clamped_pel

    pel_r = +11.5 * l_pel
    tor_r = +20.0 * l_tor - 5.5 * ign
    dsx, dsy = squash_stretch(-0.034 * l_tor + 0.032 * bump(t, 0.38, 0.50, 0.65))
    f.P.add('pelvis', x=-20.0 * l_pel, y=-86.0 * l_pel, r=pel_r)
    f.P.add('torso', r=tor_r, x=-14.0 * l_tor, y=-28.0 * l_tor, sx=dsx, sy=dsy)
    f.P.add('coat_hem', r=-10.0 * l_clth + 5.0 * ign, y=+18.0 * clamped_pel)
    f.P.add('coat_hem_back', r=-12.0 * l_back + 6.5 * ign, y=+20.0 * clamped_pel)
    f.P.add('neck', r=+44.0 * l_neck - 9.0 * ign)
    f.P.add('fuel_tank', r=+24.0 * l_tank)
    f.P.add('weapon',
            x=+14.0 * l_wep,
            y=+20.0 * l_wep + 14.0 * ign,
            r=(-10.5 - (pel_r + tor_r)) * clamp(l_wep, 0.0, 1.0) - 7.5 * ign)
    f.extra['hose_sag'] = f.extra.get('hose_sag', 0.0) - 48.0 * l_hose
    f.extra['hose_sway'] = f.extra.get('hose_sway', 0.0) + 24.0 * l_hose

    pilot_on = ease(seg(t, 0.30, 0.42))
    f.glow['goggle_glow'] = clamp(0.16 * pilot_on + 0.68 * ign)
    apply_pilot(
        f, t * (1.0 - end_idle),
        scale=0.60 + 0.40 * pilot_on + 0.80 * ign,
        alpha=0.96 * pilot_on,
        freq=26.0,
    )
    apply_flame_stream(f, t, intensity=0.0, flare_intensity=0.70 * ign)
    return f


FUNCS = {
    'idle_loop':   anim_idle,
    'cast':        anim_cast,
    'attack':      anim_attack,
    'flame_burst': anim_flame_burst,
    'power_up':    anim_power_up,
    'hurt':        anim_hurt,
    'die':         anim_die,
    'summon':      anim_summon,
    'revive':      anim_revive,
}
