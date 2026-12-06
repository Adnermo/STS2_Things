"""Weighty V3 Biomechanical 60 Hz Spine 4.2.43 animation suite for corsair_cutlass_bot (弯刀登船机, facing LEFT).

V3 Anti-Goofy Overhaul:
- ZERO cheerleader/surrendering off-hand: rear boarding hook arm (`arm_l`) counter-rotates LOW & BACK
  near hip/waist across every slash, cleave, slide, landing, hurt, and idle frame!
- Grounded menacing swashbuckler `idle_loop` (2.40s): deliberate iron-boot <-> peg-leg weight transfer
  with 0.0000 px IK floor lock, slow chest/shoulder breathing lag, steady poised cutlass with subtle
  menacing wrist micro-drift, smooth sea-breeze crimson sash.
- Upright-tucked `zipline_slide` (0.56s): hangs naturally beneath pinned `trolley_hook` (0.0000 px drift)
  with 4..9 deg drag sway, compact bent landing knees beneath torso, cutlass tucked low-forward at
  combat ready, hook-arm tucked low for balance, red sash streaming cleanly backward.
- Compact `zipline_land` (0.50s): <= 12.0 px internal drop, immediate heavy crouch absorption + twin dust
  puffs, smooth grounded rise into combat guard.
- Full-body kinetic `attack` (1.12s, hits @ 0.34s & 0.62s) & `cast` (1.00s, hit @ 0.36s):
  deep crouch anticipation (-16 px Spine), explosive forward lunge (-26 px Spine) driven hips -> chest ->
  shoulder -> elbow -> wrist whip lag, crisp 2-frame hitstop, hook-arm whipping low-back, and solid
  low-chest cross-guard brace in `cast`.
- Weighty mechanical shutdown `die` (1.14s): ZERO mid-air torpedo flip & ZERO Looney Tunes bouncing hat!
  Impact stagger -> iron knee buckles hard to carpet (Stage 1 + dust) -> torso twists & slumps heavily
  onto deck as cutlass clatters flat and tricorne tilts down over dead dark eye socket (Stage 2).

Spine Y-up CCW angle rules:
  - Downward limbs (arms, legs, sash tails, dangling hook): +r = RIGHT, -r = LEFT
  - Upward chain (torso, head, hat, trolley_rod): +r = LEAN LEFT (forward), -r = LEAN RIGHT (back)
  - Cutlass blade (rest pointing up-left ~135°): +r sweeps DOWN-LEFT, -r raises UP-RIGHT
  - body_root hanging below trolley_hook: +r swings feet RIGHTWARD (trailing backward in slipstream)
"""
from __future__ import annotations

import math
from rigdef import ANKLE_R_NATIVE, PEG_TIP_NATIVE, WORLD_SCALE as WS
from rigutil import Frame, TAU, blend_poses, bump, clamp, ease, ease_in, ease_out, hold, key, kick_win, lerp, pkey, seg

ANIMS = {
    'idle_loop':     (2.40, True),
    'zipline_slide': (0.56, True),
    'zipline_land':  (0.50, False),
    'attack':        (1.12, False),
    'cast':          (1.00, False),
    'hurt':          (0.42, False),
    'die':           (1.14, False),
    'power_up':      (0.80, False),
    'summon':        (0.74, False),
    'revive':        (0.86, False),
}

EVENTS = {
    'attack': [('hit', 0.34), ('hit', 0.62)],
    'cast':   [('hit', 0.36)],
}


def _s(px: float) -> float:
    return px * WS


def _hide_vfx(rgba: dict) -> None:
    for sn in ('slash_arc_a', 'slash_arc_b', 'guard_glint',
               'slide_spark_a', 'slide_spark_b', 'dust_puff_a', 'dust_puff_b'):
        rgba[sn] = (1.0, 1.0, 1.0, 0.0)


def _sash_wave(P, t: float, base_r: float = 0.0, amp: float = 1.0, freq: float = 1.0,
               period: float | None = None, spread: float = 0.0, snap: float = 0.0) -> None:
    """Traveling multi-bone crosswind wave on dual tattered crimson sash tails."""
    w = (TAU / period) if period else (TAU * freq)
    p0_l = math.sin(w * t + 0.15) + 0.25 * snap * math.sin(2.0 * w * t - 0.2)
    p1_l = math.sin(w * t - 0.78) + 0.28 * snap * math.sin(2.0 * w * t - 1.15)
    p2_l = math.sin(w * t - 1.66) + 0.32 * snap * math.sin(2.0 * w * t - 2.05)
    P.add('sash_l_0', r=base_r - spread * 0.4 + amp * 4.4 * p0_l)
    P.add('sash_l_1', r=base_r * 0.32 + amp * 7.2 * p1_l)
    P.add('sash_l_2', r=base_r * 0.20 + amp * 9.8 * p2_l)
    p0_r = math.sin(w * t - 0.38) + 0.26 * snap * math.sin(2.0 * w * t - 0.65)
    p1_r = math.sin(w * t - 1.30) + 0.30 * snap * math.sin(2.0 * w * t - 1.58)
    p2_r = math.sin(w * t - 2.20) + 0.34 * snap * math.sin(2.0 * w * t - 2.48)
    P.add('sash_r_0', r=base_r + spread + amp * 4.8 * p0_r)
    P.add('sash_r_1', r=base_r * 0.36 + amp * 7.8 * p1_r)
    P.add('sash_r_2', r=base_r * 0.24 + amp * 10.6 * p2_r)


def idle_loop(t: float) -> Frame:
    """Grounded, menacing swashbuckler combat stance (2.40s loop, 0.0000 px foot/peg-leg drift!).

    - Deliberate asymmetric weight shift between iron boot & wooden peg-leg (pelvis low & planted).
    - Slow heavy chest/shoulder breathing with smooth mechanical phase lag.
    - Cutlass poised steadily in low-forward combat guard with subtle menacing wrist micro-drift
      (NEVER waving upward like a traffic cop).
    - Rear boarding hook arm braced LOW & guarded beside rear hip/waist (NEVER lifting skyward).
    - Red crimson sash trailing smoothly rightward in sea breeze.
    """
    f = Frame()
    P = f.P
    dur = 2.40
    u = (t % dur) / dur
    ph = TAU * u

    # Subtle deliberate weight shift between iron boot (x=-15) and peg-leg (x=+12); knees bent & grounded!
    pel_x = pkey(
        u,
        (0.00, -4.0), (0.18, -14.5), (0.34, -15.5), (0.50, -2.0),
        (0.68, 12.0), (0.84, 10.0),
    )
    pel_y = pkey(
        u,
        (0.00, -26.0), (0.20, -31.5), (0.38, -28.0), (0.54, -33.0),
        (0.72, -25.5), (0.88, -24.5),
    )
    pel_r = pkey(
        u,
        (0.00, 1.0), (0.22, 2.8), (0.38, 2.4), (0.54, -0.4),
        (0.72, -2.6), (0.86, -1.8),
    )

    # Slow chest & shoulder breathing with clear phase lag
    breath = math.sin(ph)
    breath_lag = math.sin(ph - 0.55)
    breath_lag2 = math.sin(ph - 0.95)
    torso_r = 2.2 - 1.8 * math.sin(ph - 0.25) + 0.9 * breath
    twist_f = 0.55 * math.sin(ph - 0.35)

    P.add('pelvis', x=_s(pel_x), y=_s(pel_y), r=pel_r)
    P.add('torso_chest', y=_s(3.5 * breath), r=torso_r,
          shx=0.55 * twist_f, sx=0.005 * breath, sy=0.007 * breath)
    P.add('sash_waist', x=_s(2.4 * twist_f), y=_s(-1.2 * breath_lag), r=-0.8 * twist_f)

    # Predatory locked gaze forward-left; tricorne rides heavy & steady on crown (zero bobblehead!)
    head_scan = pkey(
        u,
        (0.00, -1.0), (0.25, 1.2), (0.48, 1.4), (0.72, -2.2), (0.88, -1.8),
    )
    P.add('head_cyl', x=_s(1.6 * twist_f), y=_s(2.4 * breath_lag),
          r=-0.58 * torso_r + head_scan)
    P.add('hat_tricorne', r=-1.4 * breath_lag2 - 0.20 * head_scan, y=_s(1.4 * breath_lag2))

    # Rear-top pulley stays steady with subtle mechanical settle
    P.add('trolley_rod', r=-1.1 * breath_lag)
    P.add('trolley_wheel', r=7.0 * breath_lag)
    P.add('trolley_hook_tip', r=6.5 * math.sin(ph - 0.85) + 2.5 * math.sin(2.0 * ph - 0.6))

    # Front cutlass arm: poised steadily forward-low in combat guard with subtle menacing wrist micro-drift!
    P.add('pauldron_r', x=_s(4.5 * twist_f), y=_s(3.6 * breath_lag),
          r=2.0 * breath_lag - 1.6 * twist_f, sx=-0.015 * twist_f)
    P.add('arm_r_upper', x=_s(3.5 * twist_f), r=-6.5 + 3.4 * breath_lag)
    P.add('arm_r_fore', r=-9.0 + 3.8 * breath_lag2)
    P.add('cutlass_hand', r=11.0 + 5.2 * math.sin(ph - 1.25) + 1.8 * math.sin(2.0 * ph - 0.4))

    # Rear boarding hook arm: braced LOW & guarded beside rear hip/waist with crisp negative space!
    P.add('arm_l_upper', x=_s(-3.5 * twist_f), r=-4.5 - 2.8 * breath_lag)
    P.add('arm_l_fore', r=-5.5 - 3.2 * breath_lag2)
    P.add('boarding_hook', r=3.0 + 3.8 * math.sin(ph - 1.35))

    # Smooth crimson sash trailing cleanly rightward in sea breeze
    gust = 0.5 + 0.5 * math.sin(ph - 0.9)
    _sash_wave(P, t, base_r=13.0 + 4.5 * gust, amp=1.15, period=dur / 2.0, spread=3.8, snap=0.45)

    # Ground shadow tracks subtle COM shift cleanly
    P.add('shadow_b', x=_s(pel_x * 0.40), sx=0.018 * (-pel_y / 33.0))

    # Menacing amber eye glow slow pulse
    eye_a = 0.30 + 0.16 * (0.5 + 0.5 * math.sin(ph + 0.4))
    rgba = {}
    _hide_vfx(rgba)
    rgba['eye_dot'] = (1.0, 0.99, 0.92, 1.0)
    rgba['eye_glow'] = (1.0, 0.93, 0.64, clamp(eye_a))
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, 0.88)
    f.extra['slot_rgba'] = rgba
    f.extra['pin_r'] = 1.0
    f.extra['pin_l'] = 1.0
    return f


def zipline_slide(t: float) -> Frame:
    """Natural upright-tucked zip-line hang directly beneath `trolley_hook` (0.56s loop, 0.0000 px drift).

    - Torso hangs upright with only 4..9 deg natural forward drag / pendulum sway (NOT flying sideways!).
    - Knees bent compactly beneath body ready to drop onto deck.
    - Cutlass tucked low-forward at combat ready (NOT thrust vertically to sky).
    - Hook-arm tucked LOW near rear waist/hip for balance (ZERO cheerleader arm!).
    - Crimson sash streaming cleanly backward in slipstream + spinning brass wheel & golden sparks.
    """
    f = Frame()
    P = f.P
    dur = 0.56
    u = t / dur
    ph = TAU * (u % 1.0)
    sw = math.sin(ph)
    vib = math.sin(2.0 * ph)

    # Upright heavy hang directly beneath pinned `trolley_hook`: 4.5..8.5 deg natural drag sway!
    pend = 6.5 + 1.8 * sw + 0.35 * math.sin(2.0 * ph - 0.4)
    P.add('body_root', r=pend)
    P.add('pelvis', r=1.5 + 0.8 * math.sin(ph - 0.3), y=_s(-10.0 + 2.2 * vib))
    P.add('torso_chest', r=-1.8 - 0.7 * sw)

    # Alert head peering cleanly forward-left down the cable; tricorne snug in wind
    P.add('head_cyl', r=-4.8 - 0.9 * sw)
    P.add('hat_tricorne', r=-4.0 + 1.8 * math.sin(ph - 0.8), y=_s(-1.0 + 1.4 * vib))

    # Pulley rod tracks cable cleanly; brass wheel spins crisp +360 deg/loop!
    P.add('trolley_rod', r=-4.2 - 0.6 * sw)
    P.add('trolley_wheel', r=360.0 * u)
    P.add('trolley_hook_tip', r=28.0 + 8.0 * math.sin(ph - 0.45) + 3.5 * vib)

    # Cutlass tucked LOW-FORWARD at combat ready (blade angled forward-left, compact silhouette!)
    P.add('pauldron_r', r=-2.0 + 1.0 * sw)
    P.add('arm_r_upper', r=-20.0 + 2.8 * sw)
    P.add('arm_r_fore', r=-16.0 + 2.6 * math.sin(ph - 0.55))
    P.add('cutlass_hand', r=30.0 + 3.4 * math.sin(ph - 1.0))

    # Hook-arm tucked LOW near rear waist/hip for balance (clear of sash tail, ZERO cheerleader arm!)
    P.add('arm_l_upper', r=-9.5 - 2.6 * sw)
    P.add('arm_l_fore', r=-10.0 + 2.8 * math.sin(ph - 0.45))
    P.add('boarding_hook', r=8.0 + 3.5 * vib)

    # Knees bent COMPACTLY beneath body ready to drop (NO sideways flying-superhero kick!)
    P.add('leg_r_thigh', r=-24.0 + 3.2 * math.sin(ph - 0.2))
    P.add('leg_r_shin', r=54.0 + 4.4 * math.sin(ph - 0.75))
    P.add('foot_r', r=-22.0 + 3.5 * math.sin(ph - 1.15))

    P.add('leg_l_thigh', r=-20.0 + 3.0 * math.sin(ph - 2.1))
    P.add('peg_leg', r=26.0 + 3.8 * math.sin(ph - 2.6))

    # Red crimson sash streaming cleanly backward in slipstream!
    _sash_wave(P, t, base_r=46.0, amp=1.35, period=dur, spread=7.0, snap=0.75)

    # Golden friction sparks streaming behind pulley wheel contact
    sp_a = 0.5 + 0.5 * math.sin(2.0 * ph)
    sp_b = 0.5 + 0.5 * math.sin(2.0 * ph + math.pi)
    P.add('vfx_spark_a', r=-14.0 + 16.0 * sp_a, x=_s(8.0 * sp_a), y=_s(4.0 * sp_a),
          sx=-0.18 + 0.48 * sp_a, sy=-0.18 + 0.42 * sp_a)
    P.add('vfx_spark_b', r=-6.0 - 14.0 * sp_b, x=_s(10.0 * sp_b), y=_s(2.0 * sp_b),
          sx=-0.16 + 0.46 * sp_b, sy=-0.16 + 0.40 * sp_b)

    rgba = {}
    _hide_vfx(rgba)
    rgba['slide_spark_a'] = (1.0, 0.94, 0.68, clamp(0.28 + 0.72 * sp_a))
    rgba['slide_spark_b'] = (1.0, 0.90, 0.56, clamp(0.24 + 0.76 * sp_b))
    rgba['eye_dot'] = (1.0, 0.98, 0.84, 1.0)
    rgba['eye_glow'] = (1.0, 0.92, 0.56, 0.56)
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, 0.0)
    f.extra['slot_rgba'] = rgba
    f.extra['pin_trolley'] = True
    return f


def zipline_land(t: float) -> Frame:
    """Compact weighty touchdown (0.50s): <= 12 px vertical drop, heavy crouch absorption, dust puffs,
    smooth grounded rise to combat guard (ready for mid-vault C# handoff).
    """
    f = Frame()
    P = f.P
    f_idle0 = idle_loop(0.0)

    # Compact monotonic internal drop: 34 native px = 10.72 Spine world px (strictly <= 12.0 px!)
    drop_y = key(t, (0.00, 34.0), (0.06, 16.0), (0.12, 0.0), (0.50, 0.0))
    tilt = key(t, (0.00, 6.5), (0.08, 2.5), (0.12, 0.0), (0.50, 0.0))
    crouch = key(t, (0.00, -14.0), (0.11, -24.0), (0.19, -78.0), (0.29, -46.0), (0.40, -22.0), (0.50, -26.0))
    fwd_x = key(t, (0.00, 6.0), (0.12, -4.0), (0.20, -20.0), (0.35, -8.0), (0.50, -4.0))

    P.add('body_root', y=_s(drop_y), r=tilt)
    P.add('pelvis', x=_s(fwd_x), y=_s(crouch),
          r=key(t, (0.00, 1.5), (0.19, 7.5), (0.36, -1.0), (0.50, 1.0)))
    P.add('torso_chest',
          r=key(t, (0.00, -1.8), (0.12, 4.5), (0.20, 13.5), (0.36, -2.0), (0.50, 2.2)),
          shx=key(t, (0.00, -0.4), (0.20, 1.1), (0.38, -0.3), (0.50, 0.0)),
          sx=key(t, (0.00, -0.008), (0.19, 0.018), (0.36, -0.006), (0.50, 0.0)),
          sy=key(t, (0.00, 0.010), (0.19, -0.020), (0.36, 0.008), (0.50, 0.0)))

    P.add('head_cyl', r=key(t, (0.00, -4.8), (0.20, -10.5), (0.36, 2.5), (0.50, -2.3)))
    P.add('hat_tricorne',
          y=_s(key(t, (0.00, 3.0), (0.12, 6.0), (0.21, -8.0), (0.33, 6.0), (0.43, -2.0), (0.50, 0.0))),
          r=key(t, (0.00, -4.0), (0.21, 9.5), (0.33, -5.0), (0.50, 0.0)))

    P.add('trolley_wheel', r=key(t, (0.00, 0.0), (0.20, 74.0), (0.50, 88.0)))
    P.add('trolley_hook_tip', r=key(t, (0.00, 28.0), (0.14, 12.0), (0.24, -22.0), (0.36, 10.0), (0.50, 0.0)))

    # Cutlass braces compactly low-forward during landing compression, then rises smoothly to guard!
    P.add('pauldron_r', r=key(t, (0.00, -2.0), (0.20, -5.0), (0.50, 0.0)))
    P.add('arm_r_upper', r=key(t, (0.00, -20.0), (0.12, -16.0), (0.20, -26.0), (0.36, -4.0), (0.50, -6.5)))
    P.add('arm_r_fore', r=key(t, (0.00, -16.0), (0.20, -20.0), (0.36, -6.0), (0.50, -9.0)))
    P.add('cutlass_hand', r=key(t, (0.00, 30.0), (0.20, 18.0), (0.36, 8.0), (0.50, 11.0)))

    # Hook-arm braces LOW & BACK near rear hip (counter-rotates against torso_r=+13.5 -> NEVER lifts up!)
    P.add('arm_l_upper', r=key(t, (0.00, -9.5), (0.12, -12.0), (0.20, -18.0), (0.36, -8.0), (0.50, -4.5)))
    P.add('arm_l_fore', r=key(t, (0.00, -10.0), (0.20, -10.0), (0.36, -8.0), (0.50, -5.5)))
    P.add('boarding_hook', r=key(t, (0.00, 8.0), (0.20, 10.0), (0.50, 3.0)))

    # Compact bent knees drop straight onto IK floor lock at t=0.12s!
    P.add('leg_r_thigh', r=key(t, (0.00, -24.0), (0.12, 0.0), (0.50, 0.0)))
    P.add('leg_r_shin', r=key(t, (0.00, 54.0), (0.12, 0.0), (0.50, 0.0)))
    P.add('foot_r', r=key(t, (0.00, -22.0), (0.12, 0.0), (0.50, 0.0)))
    P.add('leg_l_thigh', r=key(t, (0.00, -20.0), (0.12, 0.0), (0.50, 0.0)))
    P.add('peg_leg', r=key(t, (0.00, 26.0), (0.12, 0.0), (0.50, 0.0)))

    # Sash whips from wind-streamed forward on braking impact, then settles smoothly into sea breeze
    s_base = key(t, (0.00, 46.0), (0.12, 26.0), (0.23, -14.0), (0.36, 19.0), (0.50, 14.0))
    P.add('sash_l_0', r=s_base - 2.0)
    P.add('sash_l_1', r=key(t, (0.00, 18.0), (0.16, 15.0), (0.26, -18.0), (0.39, 10.0), (0.50, 4.0)))
    P.add('sash_l_2', r=key(t, (0.00, 12.0), (0.20, 10.0), (0.30, -20.0), (0.42, 6.0), (0.50, -1.0)))
    P.add('sash_r_0', r=s_base + 4.0)
    P.add('sash_r_1', r=key(t, (0.00, 20.0), (0.17, 17.0), (0.27, -20.0), (0.40, 12.0), (0.50, 2.0)))
    P.add('sash_r_2', r=key(t, (0.00, 14.0), (0.21, 12.0), (0.31, -22.0), (0.43, 8.0), (0.50, -2.0)))

    # Crisp twin floor dust puffs on touchdown @ 0.12s!
    da = bump(t, 0.115, 0.19, 0.44)
    du = ease_out(seg(t, 0.115, 0.44))
    P.add('vfx_dust_a', x=_s(-70.0 * du), y=_s(20.0 * du), sx=-0.42 + 0.86 * du, sy=-0.48 + 0.64 * du)
    P.add('vfx_dust_b', x=_s(64.0 * du), y=_s(18.0 * du), sx=-0.45 + 0.82 * du, sy=-0.48 + 0.60 * du)

    sh_sc = key(t, (0.00, 0.78), (0.12, 1.04), (0.19, 1.22), (0.36, 0.99), (0.50, 1.0))
    P.add('shadow_b', sx=sh_sc - 1.0, sy=sh_sc - 1.0)

    w_end = ease(seg(t, 0.42, 0.50))
    if w_end > 0.0:
        f.P = blend_poses(P, f_idle0.P, w_end)

    rgba = {}
    _hide_vfx(rgba)
    rgba['dust_puff_a'] = (0.96, 0.93, 0.88, clamp(0.84 * da))
    rgba['dust_puff_b'] = (0.96, 0.93, 0.88, clamp(0.78 * da))
    rgba['eye_dot'] = (1.0, 0.99, 0.92, 1.0)
    rgba['eye_glow'] = (1.0, 0.94, 0.68, lerp(0.50, f_idle0.extra['slot_rgba']['eye_glow'][3], w_end))
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, lerp(0.36, 0.88, ease(seg(t, 0.0, 0.14))))
    f.extra['slot_rgba'] = rgba
    pin = ease(seg(t, 0.09, 0.12))
    f.extra['pin_r'] = pin
    f.extra['pin_l'] = pin
    return f


def attack(t: float) -> Frame:
    """Full-body Double Slash (1.12s, hits @ 0.34s & 0.62s) with 2-frame hitstop & low-back off-hand:

    - Anticipation (0.00-0.27s): Deep crouch (-16 px Spine = -51 native px below idle) & torso coil back
      onto peg-leg; shoulder -> elbow -> wrist whip lag cocks cutlass overhead-back.
    - Hit #1 (0.27-0.46s, impact @ 0.34s, 2-frame hitstop 0.34..0.375s): Explosive forward lunge (-26 px
      Spine total!) driven hips -> chest -> shoulder -> elbow -> wrist whip, crisp slash_arc_a, rear
      hook-arm whipping LOW AND BACK near rear waist/hip (ZERO skyward wave!).
    - Hit #2 (0.46-0.76s, impact @ 0.62s, 2-frame hitstop 0.62..0.655s): Low coil -> snappy upward-forward
      reverse backhand riposte (-28 px Spine commitment) with slash_arc_b, hook-arm low-back counterbalance.
    - Recovery (0.76-1.12s): Smooth grounded step-back recovery onto rest stance -> idle_loop(0).
    """
    f = Frame()
    P = f.P
    f_idle0 = idle_loop(0.0)

    # Whole-body forward lunge drive + pelvic weight shift:
    # Anticipation back (+32 native = +10px) -> Hit #1 (-84 native = -26.5px Spine!) -> Hit #2 (-90 native = -28.4px Spine!)
    # With crisp 2-frame impact hitstop holds at 0.34..0.375s & 0.62..0.655s!
    pel_x = key(
        t,
        (0.00, -4.0), (0.14, 24.0), (0.21, 34.0), (0.27, 32.0),
        (0.32, -62.0), (0.34, -84.0), (0.375, -84.0), (0.44, -68.0),
        (0.51, -50.0), (0.59, -76.0), (0.62, -90.0), (0.655, -90.0), (0.74, -56.0),
        (0.88, 6.0), (1.00, 0.0), (1.12, -4.0),
    )
    # Deep crouch anticipation: -26 -> -76 native px (-50 native = -15.8 px Spine below idle!)
    pel_y = key(
        t,
        (0.00, -26.0), (0.14, -68.0), (0.22, -76.0), (0.27, -74.0),
        (0.34, -52.0), (0.375, -52.0), (0.45, -58.0),
        (0.52, -68.0), (0.62, -40.0), (0.655, -40.0), (0.75, -52.0),
        (0.89, -42.0), (1.00, -22.0), (1.12, -26.0),
    )
    # Hips rotate FIRST ahead of chest!
    pel_r = key(
        t,
        (0.00, 1.0), (0.18, -7.0), (0.25, -8.0),
        (0.32, 9.5), (0.34, 11.0), (0.375, 11.0), (0.45, 7.0),
        (0.52, 6.0), (0.60, 10.5), (0.62, 11.5), (0.655, 11.5), (0.76, 1.5),
        (0.90, -3.5), (1.12, 1.0),
    )

    # Chest lags hips by ~0.025s for authentic whip energy!
    torso_r = key(
        t,
        (0.00, 2.2), (0.16, -13.0), (0.23, -18.5), (0.28, -18.0),
        (0.34, 19.5), (0.375, 19.5), (0.45, 15.0),
        (0.52, 17.5), (0.62, -10.5), (0.655, -10.5), (0.76, 7.5),
        (0.90, -3.0), (1.12, 2.2),
    )
    twist = key(
        t,
        (0.00, 0.0), (0.22, 1.1), (0.27, 1.15),
        (0.34, -1.05), (0.375, -1.05), (0.52, -0.70),
        (0.62, 1.05), (0.655, 1.05), (0.88, -0.25), (1.12, 0.0),
    )
    torso_shx = key(
        t,
        (0.00, 0.0), (0.24, -1.2), (0.34, 1.5), (0.375, 1.5),
        (0.62, -1.4), (0.655, -1.4), (0.88, 0.4), (1.12, 0.0),
    )

    P.add('pelvis', x=_s(pel_x), y=_s(pel_y), r=pel_r)
    P.add('torso_chest', r=torso_r, shx=torso_shx,
          sx=key(t, (0.00, 0.0), (0.24, -0.012), (0.34, 0.018), (0.375, 0.018), (0.62, 0.016), (0.655, 0.016), (1.12, 0.0)),
          sy=key(t, (0.00, 0.0), (0.24, 0.014), (0.34, -0.018), (0.375, -0.018), (0.62, -0.012), (0.655, -0.012), (1.12, 0.0)))
    P.add('sash_waist', x=_s(5.0 * twist), r=-1.4 * twist)

    # Predatory head eye-lock on target with weighty tricorne follow-through
    P.add('head_cyl', r=key(
        t,
        (0.00, -2.3), (0.23, 15.0), (0.28, 15.5),
        (0.34, -16.0), (0.375, -16.0), (0.52, -11.5),
        (0.62, 9.5), (0.655, 9.5), (0.80, -4.5), (1.12, -2.3),
    ))
    P.add('hat_tricorne',
          r=key(t, (0.00, 0.0), (0.24, -8.5), (0.29, -9.0), (0.36, 11.0), (0.40, 12.0),
                (0.54, 5.5), (0.64, -10.0), (0.68, -11.0), (0.84, 4.0), (1.12, 0.0)),
          y=_s(key(t, (0.00, 0.0), (0.24, 3.0), (0.37, 6.0), (0.50, -3.0),
                   (0.65, 7.0), (0.84, -2.0), (1.12, 0.0))))

    P.add('trolley_wheel', r=key(t, (0.00, 0.0), (0.24, -22.0), (0.37, 36.0), (0.65, -20.0), (1.12, 0.0)))
    P.add('trolley_hook_tip', r=key(
        t, (0.00, 0.0), (0.24, -22.0), (0.38, 38.0), (0.54, 14.0), (0.67, -30.0), (0.85, 14.0), (1.12, 0.0)
    ))

    # Cutlass Arm: Hips -> Chest -> Shoulder (0.31s) -> Elbow (0.325s) -> Wrist whip (0.34s) + 2-frame hitstop!
    P.add('pauldron_r', x=_s(9.0 * twist), r=key(t, (0.00, 0.0), (0.22, -6.5), (0.34, 4.0), (0.375, 4.0), (0.62, -4.5), (1.12, 0.0)))
    P.add('arm_r_upper', x=_s(7.5 * twist), r=key(
        t,
        (0.00, -6.5), (0.14, -84.0), (0.21, -120.0), (0.27, -122.0),
        (0.315, -36.0), (0.34, -4.0), (0.375, -4.0), (0.44, 8.0),
        (0.52, 14.0), (0.59, -44.0), (0.62, -92.0), (0.655, -92.0), (0.74, -76.0),
        (0.88, -14.0), (1.00, 2.0), (1.12, -6.5),
    ))
    P.add('arm_r_fore', r=key(
        t,
        (0.00, -9.0), (0.16, -28.0), (0.23, -32.0), (0.28, -28.0),
        (0.325, -14.0), (0.34, -4.0), (0.375, -4.0), (0.45, 4.0),
        (0.53, 8.0), (0.60, -16.0), (0.62, -26.0), (0.655, -26.0), (0.75, -14.0),
        (0.90, 2.0), (1.12, -9.0),
    ))
    # Wrist whip snaps cleanly at peak impact (0.34s & 0.62s) while clearing carpet y >= 0!
    P.add('cutlass_hand', r=key(
        t,
        (0.00, 11.0), (0.17, 36.0), (0.24, 58.0), (0.29, 64.0),
        (0.33, -18.0), (0.34, -10.0), (0.375, -10.0), (0.46, 0.0),
        (0.54, 4.0), (0.605, -6.0), (0.62, -22.0), (0.655, -22.0), (0.76, -6.0),
        (0.90, 14.0), (1.12, 11.0),
    ))

    # ANTI-GOOFY SWORDSMAN OFF-HAND (`arm_l`):
    # ALWAYS counter-rotates LOW AND BACK clearly behind rear hip/waist with readable silhouette!
    # Anticipation (pel+tor=-26deg): arm_l_upper=+6deg => world = -45.3 - 26 + 6 = -65.3deg (cleanly behind rear hip!)
    # Hit #1 (pel+tor=+30.5deg):     arm_l_upper=-20deg => world = -45.3 + 30.5 - 20 = -34.8deg (LOW & BACK counterbalance!)
    # Hit #2 (pel+tor=+1.0deg):      arm_l_upper=-2deg  => world = -45.3 + 1.0 - 2 = -46.3deg (LOW & BACK counterbalance!)
    P.add('arm_l_upper', x=_s(-5.0 * twist), r=key(
        t,
        (0.00, -4.5), (0.18, 4.0), (0.26, 6.0),
        (0.34, -20.0), (0.375, -20.0), (0.46, -14.0),
        (0.52, -18.0), (0.62, -2.0), (0.655, -2.0), (0.76, -10.0),
        (0.92, -4.0), (1.12, -4.5),
    ))
    P.add('arm_l_fore', r=key(
        t,
        (0.00, -5.5), (0.20, -8.0), (0.27, -10.0),
        (0.34, -12.0), (0.375, -12.0), (0.46, -12.0),
        (0.52, -14.0), (0.62, -6.0), (0.655, -6.0), (0.78, -10.0),
        (0.94, -8.0), (1.12, -5.5),
    ))
    P.add('boarding_hook', r=key(
        t,
        (0.00, 3.0), (0.22, -8.0), (0.34, 14.0), (0.375, 14.0),
        (0.52, 6.0), (0.62, 12.0), (0.655, 12.0), (0.82, 6.0), (1.12, 3.0),
    ))

    # Sash trails coil, explosive lunge & brake with crisp secondary follow-through
    s0 = key(t, (0.00, 14.0), (0.23, -18.0), (0.36, 48.0), (0.52, 22.0), (0.64, 52.0), (0.82, -12.0), (0.97, 18.0), (1.12, 14.0))
    s1 = key(t, (0.00, 4.0), (0.25, -22.0), (0.39, 32.0), (0.55, 14.0), (0.67, 36.0), (0.85, -16.0), (1.12, 4.0))
    s2 = key(t, (0.00, -1.0), (0.27, -24.0), (0.42, 24.0), (0.58, 10.0), (0.70, 28.0), (0.88, -18.0), (1.12, -1.0))
    P.add('sash_l_0', r=s0 - 3.5)
    P.add('sash_l_1', r=s1)
    P.add('sash_l_2', r=s2)
    P.add('sash_r_0', r=s0 + 4.5)
    P.add('sash_r_1', r=s1 * 1.06 + 2.5)
    P.add('sash_r_2', r=s2 * 1.10 + 3.0)

    # Crisp Slash Arc A (#1 diagonal cleave, peak @ hit 0.34s!)
    aa = bump(t, 0.295, 0.34, 0.46)
    au = seg(t, 0.295, 0.46)
    P.add('vfx_slash_a',
          x=_s(lerp(-58.0, -164.0, ease_out(au))),
          y=_s(lerp(52.0, -26.0, ease_out(au))),
          r=lerp(-22.0, 26.0, ease_out(au)),
          sx=lerp(-0.12, 0.28, ease_out(au)),
          sy=lerp(-0.10, 0.20, ease_out(au)))

    # Crisp Slash Arc B (#2 upward reverse backhand, peak @ hit 0.62s!)
    ab = bump(t, 0.565, 0.62, 0.74)
    bu = seg(t, 0.565, 0.74)
    P.add('vfx_slash_b',
          x=_s(lerp(-64.0, -170.0, ease_out(bu))),
          y=_s(lerp(-20.0, 56.0, ease_out(bu))),
          r=lerp(24.0, -24.0, ease_out(bu)),
          sx=lerp(-0.12, 0.30, ease_out(bu)),
          sy=lerp(-0.10, 0.22, ease_out(bu)))

    # Grounded lunge stomp & recovery brake dust puffs
    da = bump(t, 0.31, 0.38, 0.56)
    du = ease_out(seg(t, 0.31, 0.56))
    P.add('vfx_dust_a', x=_s(-64.0 - 42.0 * du), y=_s(14.0 * du), sx=-0.50 + 0.68 * du, sy=-0.54 + 0.50 * du)

    db = bump(t, 0.78, 0.87, 1.06)
    dbu = ease_out(seg(t, 0.78, 1.06))
    P.add('vfx_dust_b', x=_s(10.0 + 36.0 * dbu), y=_s(14.0 * dbu), sx=-0.54 + 0.60 * dbu, sy=-0.58 + 0.46 * dbu)

    P.add('shadow_b', x=_s(pel_x * 0.58), sx=0.08 * bump(t, 0.26, 0.48, 0.92))

    # Full-commitment fencer footwork: front boot lunges -78 native (-24.6px Spine),
    # rear peg-leg pushes & slides forward -46 native (-14.5px Spine) so BOTH stay inside 100% IK reach!
    step_r_x = key(t, (0.00, 0.0), (0.25, 6.0), (0.33, -72.0), (0.62, -80.0), (0.72, -74.0), (0.90, 0.0), (1.12, 0.0))
    step_r_h = 20.0 * bump(t, 0.25, 0.29, 0.33) + 18.0 * bump(t, 0.72, 0.81, 0.90)
    step_l_x = key(t, (0.00, 0.0), (0.27, 0.0), (0.35, -42.0), (0.62, -52.0), (0.74, -46.0), (0.94, 0.0), (1.12, 0.0))
    step_l_h = 12.0 * bump(t, 0.27, 0.31, 0.35) + 14.0 * bump(t, 0.76, 0.85, 0.94)

    f.extra['target_r_native'] = (ANKLE_R_NATIVE[0] + step_r_x, ANKLE_R_NATIVE[1] - step_r_h)
    f.extra['target_l_native'] = (PEG_TIP_NATIVE[0] + step_l_x, PEG_TIP_NATIVE[1] - step_l_h)
    f.extra['pin_r'] = 1.0
    f.extra['pin_l'] = 1.0

    w0 = 1.0 - ease(seg(t, 0.00, 0.06))
    we = ease(seg(t, 1.02, 1.12))
    if w0 > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, w0)
    if we > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, we)

    eye_boost = 0.58 * bump(t, 0.16, 0.34, 0.72)
    rgba = {}
    _hide_vfx(rgba)
    rgba['slash_arc_a'] = (1.0, 1.0, 1.0, clamp(aa * 0.96))
    rgba['slash_arc_b'] = (1.0, 0.98, 0.92, clamp(ab * 0.96))
    rgba['dust_puff_a'] = (0.95, 0.92, 0.87, clamp(da * 0.66))
    rgba['dust_puff_b'] = (0.95, 0.92, 0.87, clamp(db * 0.60))
    rgba['eye_dot'] = (1.0, 1.0, 0.88, 1.0)
    rgba['eye_glow'] = (1.0, 0.94, 0.58, clamp(f_idle0.extra['slot_rgba']['eye_glow'][3] + eye_boost))
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, 0.88)
    f.extra['slot_rgba'] = rgba
    return f


def cast(t: float) -> Frame:
    """Heavy Diagonal Guard Cleave + Low-Chest Cross-Guard Stance (1.00s, hit @ 0.36s):

    - Beat 1 (0.00-0.36s, hit @ 0.36s, 2-frame hitstop 0.36..0.395s): Deep crouch anticipation -> tight
      heavy diagonal guard cleave (-24 px Spine lunge) with rear hook-arm tucked LOW-BACK near hip!
    - Beat 2 (0.44-0.82s): Snaps into hunkered LOW-CHEST CROSS-GUARD STANCE — torso hunkered forward
      menacingly, cutlass angled diagonally across low-mid chest, boarding hook braced LOW across the
      waist right behind the cutlass forte (100% attached shoulder, ZERO upright arm waving!) with crisp
      `guard_glint` star flash.
    - Beat 3 (0.82-1.00s): Grounded step-back recovery to idle_loop(0).
    """
    f = Frame()
    P = f.P
    f_idle0 = idle_loop(0.0)

    pel_x = key(
        t,
        (0.00, -4.0), (0.21, 28.0), (0.26, 26.0),
        (0.36, -74.0), (0.395, -74.0),
        (0.50, -46.0), (0.80, -44.0), (1.00, -4.0),
    )
    pel_y = key(
        t,
        (0.00, -26.0), (0.21, -70.0), (0.26, -68.0),
        (0.36, -54.0), (0.395, -54.0),
        (0.50, -56.0), (0.80, -54.0), (1.00, -26.0),
    )
    pel_r = key(
        t,
        (0.00, 1.0), (0.22, -6.5),
        (0.36, 9.5), (0.395, 9.5),
        (0.50, 3.0), (0.80, 2.5), (1.00, 1.0),
    )
    torso_r = key(
        t,
        (0.00, 2.2), (0.22, -16.5),
        (0.36, 17.0), (0.395, 17.0),
        (0.50, 7.5), (0.80, 6.5), (1.00, 2.2),
    )
    twist = key(
        t,
        (0.00, 0.0), (0.22, 1.0), (0.36, -0.95), (0.395, -0.95),
        (0.50, -0.45), (0.80, -0.40), (1.00, 0.0),
    )

    P.add('pelvis', x=_s(pel_x), y=_s(pel_y), r=pel_r)
    P.add('torso_chest', r=torso_r,
          shx=key(t, (0.00, 0.0), (0.22, -1.1), (0.36, 1.4), (0.395, 1.4), (0.52, 0.5), (1.00, 0.0)))
    P.add('sash_waist', x=_s(4.5 * twist))

    # Head hunkers low glaring fiercely over the low-chest cross-guard!
    P.add('head_cyl', r=key(
        t,
        (0.00, -2.3), (0.22, 14.5), (0.36, -13.5), (0.395, -13.5),
        (0.50, -7.5), (0.80, -6.5), (1.00, -2.3),
    ), y=_s(key(t, (0.00, 0.0), (0.50, -5.0), (0.80, -5.0), (1.00, 0.0))))
    P.add('hat_tricorne',
          r=key(t, (0.00, 0.0), (0.24, -7.5), (0.38, 10.0), (0.52, 4.5), (0.80, 3.5), (1.00, 0.0)),
          y=_s(key(t, (0.00, 0.0), (0.38, 5.0), (0.52, -3.5), (0.80, -3.5), (1.00, 0.0))))
    P.add('trolley_hook_tip', r=key(t, (0.00, 0.0), (0.24, -18.0), (0.38, 36.0), (0.56, -12.0), (0.76, 8.0), (1.00, 0.0)))

    # Cutlass heavy diagonal guard cleave -> SOLID LOW-CHEST DIAGONAL CROSS-GUARD!
    P.add('pauldron_r', x=_s(8.0 * twist), r=key(t, (0.00, 0.0), (0.22, -5.0), (0.36, 3.0), (0.52, 2.0), (0.80, 1.5), (1.00, 0.0)))
    P.add('arm_r_upper', x=_s(7.0 * twist), r=key(
        t,
        (0.00, -6.5), (0.22, -112.0), (0.32, -34.0), (0.36, -8.0), (0.395, -8.0),
        (0.50, -18.0), (0.80, -16.0), (1.00, -6.5),
    ))
    P.add('arm_r_fore', r=key(
        t,
        (0.00, -9.0), (0.22, -26.0), (0.36, -6.0), (0.395, -6.0),
        (0.50, 46.0), (0.80, 44.0), (1.00, -9.0),
    ))
    P.add('cutlass_hand', r=key(
        t,
        (0.00, 11.0), (0.22, 54.0), (0.36, -12.0), (0.395, -12.0),
        (0.50, -58.0), (0.80, -56.0), (1.00, 11.0),
    ))

    # Rear boarding hook arm:
    # - During cleave (0.22..0.395s): cleanly LOW AND BACK behind rear hip!
    # - During Cross-Guard (0.50..0.80s): reaches LOW across lower chest so the curved iron boarding hook
    #   visibly braces right against the cutlass forte at low-chest height!
    arm_l_tuck = key(t, (0.00, 0.0), (0.395, 0.0), (0.50, -20.0), (0.80, -20.0), (0.94, 0.0), (1.00, 0.0))
    P.add('arm_l_upper', x=_s(-5.0 * twist + arm_l_tuck), r=key(
        t,
        (0.00, -4.5), (0.22, 4.0), (0.36, -20.0), (0.395, -20.0),
        (0.50, -114.0), (0.80, -112.0), (1.00, -4.5),
    ))
    P.add('arm_l_fore', r=key(
        t,
        (0.00, -5.5), (0.22, -8.0), (0.36, -12.0), (0.395, -12.0),
        (0.50, 20.0), (0.80, 18.0), (1.00, -5.5),
    ))
    P.add('boarding_hook', r=key(
        t,
        (0.00, 3.0), (0.22, -8.0), (0.36, 14.0), (0.395, 14.0),
        (0.50, -24.0), (0.80, -22.0), (1.00, 3.0),
    ))

    # Sash trails cleave then settles dramatically behind hunkered cross-guard
    s0 = key(t, (0.00, 14.0), (0.22, -14.0), (0.38, 46.0), (0.56, -8.0), (0.76, 16.0), (1.00, 14.0))
    P.add('sash_l_0', r=s0 - 3.0)
    P.add('sash_l_1', r=s0 * 0.54)
    P.add('sash_l_2', r=s0 * 0.40)
    P.add('sash_r_0', r=s0 + 4.0)
    P.add('sash_r_1', r=s0 * 0.60 + 2.0)
    P.add('sash_r_2', r=s0 * 0.46 + 2.0)

    # Cleave arc VFX at 0.31..0.46s
    aa = bump(t, 0.31, 0.36, 0.46)
    au = seg(t, 0.31, 0.46)
    P.add('vfx_slash_a',
          x=_s(lerp(-54.0, -160.0, ease_out(au))),
          y=_s(lerp(52.0, -28.0, ease_out(au))),
          r=lerp(-20.0, 28.0, ease_out(au)),
          sx=lerp(-0.10, 0.28, ease_out(au)),
          sy=lerp(-0.10, 0.22, ease_out(au)))

    # Crisp metallic cross-star `guard_glint` flashing right at the low-chest cutlass+hook crossing!
    ga = bump(t, 0.50, 0.64, 0.82)
    gu = seg(t, 0.50, 0.82)
    P.add('vfx_guard_glint',
          x=_s(lerp(30.0, -48.0, gu)),
          y=_s(lerp(-26.0, 48.0, gu)),
          r=lerp(-18.0, 62.0, gu),
          sx=-0.50 + 0.94 * ga,
          sy=-0.50 + 0.94 * ga)

    # Stepping lunge dust puff
    da = bump(t, 0.33, 0.40, 0.58)
    du = ease_out(seg(t, 0.33, 0.58))
    P.add('vfx_dust_a', x=_s(-60.0 - 44.0 * du), y=_s(14.0 * du), sx=-0.48 + 0.70 * du, sy=-0.52 + 0.54 * du)

    step_r_x = key(t, (0.00, 0.0), (0.22, 6.0), (0.35, -66.0), (0.80, -56.0), (0.94, 0.0), (1.00, 0.0))
    step_r_h = 22.0 * bump(t, 0.22, 0.29, 0.35) + 18.0 * bump(t, 0.80, 0.87, 0.94)
    step_l_x = key(t, (0.00, 0.0), (0.26, 0.0), (0.36, -36.0), (0.80, -28.0), (0.94, 0.0), (1.00, 0.0))
    step_l_h = 10.0 * bump(t, 0.26, 0.31, 0.36) + 12.0 * bump(t, 0.81, 0.88, 0.94)
    f.extra['target_r_native'] = (ANKLE_R_NATIVE[0] + step_r_x, ANKLE_R_NATIVE[1] - step_r_h)
    f.extra['target_l_native'] = (PEG_TIP_NATIVE[0] + step_l_x, PEG_TIP_NATIVE[1] - step_l_h)
    f.extra['pin_r'] = 1.0
    f.extra['pin_l'] = 1.0

    P.add('shadow_b', x=_s(pel_x * 0.54), sx=0.08 * hold(t, 0.28, 0.38, 0.78, 0.96))

    w0 = 1.0 - ease(seg(t, 0.00, 0.06))
    we = ease(seg(t, 0.91, 1.00))
    if w0 > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, w0)
    if we > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, we)

    rgba = {}
    _hide_vfx(rgba)
    rgba['slash_arc_a'] = (1.0, 0.99, 0.94, clamp(aa * 0.96))
    rgba['guard_glint'] = (1.0, 0.97, 0.80, clamp(ga * 0.98))
    rgba['dust_puff_a'] = (0.95, 0.92, 0.87, clamp(da * 0.72))
    rgba['eye_dot'] = (1.0, 1.0, 0.94, 1.0)
    rgba['eye_glow'] = (1.0, 0.95, 0.68, clamp(f_idle0.extra['slot_rgba']['eye_glow'][3] + 0.54 * ga + 0.36 * aa))
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, 0.88)
    f.extra['slot_rgba'] = rgba
    return f


def hurt(t: float) -> Frame:
    """Compact grounded stagger back onto peg-leg (0.42s), hook-arm tucks low, tricorne settles snug."""
    f = Frame()
    P = f.P
    f_idle0 = idle_loop(0.0)

    k = kick_win(t, 0.04, 0.38, freq=6.5, damp=8.0)
    recoil = key(t, (0.00, 0.0), (0.07, 1.0), (0.16, 0.76), (0.30, 0.14), (0.42, 0.0))

    P.add('pelvis', x=_s(-4.0 + 34.0 * recoil + 6.0 * k), y=_s(-26.0 - 18.0 * recoil), r=1.0 - 7.5 * recoil)
    P.add('torso_chest', r=2.2 - 13.0 * recoil - 2.6 * k, shx=-1.2 * recoil)
    P.add('head_cyl', r=-2.3 - 12.0 * recoil + 3.5 * k)
    # Tricorne tilts slightly back on skull without cartoonishly popping off!
    P.add('hat_tricorne',
          y=_s(key(t, (0.00, 0.0), (0.09, 9.0), (0.22, -3.0), (0.42, 0.0))),
          r=key(t, (0.00, 0.0), (0.10, -11.0), (0.24, 4.0), (0.42, 0.0)))
    P.add('trolley_hook_tip', r=-26.0 * recoil + 12.0 * k)

    # Cutlass recoils protectively inward; hook-arm stays tucked LOW near rear waist!
    P.add('arm_r_upper', r=-6.5 + 22.0 * recoil)
    P.add('arm_r_fore', r=-9.0 + 18.0 * recoil)
    P.add('cutlass_hand', r=11.0 + 16.0 * recoil)
    P.add('arm_l_upper', r=-4.5 - 6.0 * recoil)
    P.add('arm_l_fore', r=-5.5 - 8.0 * recoil)
    P.add('boarding_hook', r=3.0 + 6.0 * recoil)

    P.add('sash_l_0', r=14.0 - 28.0 * recoil + 8.0 * k)
    P.add('sash_l_1', r=4.0 - 18.0 * recoil)
    P.add('sash_r_0', r=18.0 - 24.0 * recoil + 9.0 * k)
    P.add('sash_r_1', r=2.0 - 16.0 * recoil)

    f.extra['target_r_native'] = (ANKLE_R_NATIVE[0] + 14.0 * recoil, ANKLE_R_NATIVE[1] - 20.0 * bump(t, 0.02, 0.09, 0.24))
    f.extra['target_l_native'] = PEG_TIP_NATIVE
    f.extra['foot_r_rot'] = -14.0 * bump(t, 0.02, 0.09, 0.24)
    f.extra['pin_r'] = 1.0
    f.extra['pin_l'] = 1.0

    P.add('shadow_b', x=_s(16.0 * recoil))

    w0 = 1.0 - ease(seg(t, 0.00, 0.04))
    we = ease(seg(t, 0.34, 0.42))
    if w0 > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, w0)
    if we > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, we)

    dim = 1.0 - 0.70 * bump(t, 0.02, 0.09, 0.28)
    rgba = {}
    _hide_vfx(rgba)
    rgba['eye_dot'] = (dim, dim * 0.94, dim * 0.78, 1.0)
    rgba['eye_glow'] = (1.0, 0.85, 0.55, f_idle0.extra['slot_rgba']['eye_glow'][3] * dim * 0.4)
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, 0.88)
    f.extra['slot_rgba'] = rgba
    return f


def die(t: float) -> Frame:
    """Weighty 2-stage mechanical shutdown (1.14s) — ZERO torpedo flip, ZERO floating bouncing hat!

    - Stage 0 (0.00-0.18s): Impact stagger & short-circuit shudder; eye flickers & dies dark.
    - Stage 1 (0.18-0.48s, knee hit @ 0.38s): Iron knee buckles hard straight onto the carpet with
      crisp dust puff while torso hunches heavily forward and limbs lose hydraulic pressure.
    - Stage 2 (0.48-0.90s, slump @ 0.76s): Upper torso twists & slumps heavily forward onto the deck
      as cutlass clatters flat onto carpet and tricorne tilts down over the dead dark eye lens
      (stays solidly ON the head — ZERO detached cartoon bounces!).
    """
    f = Frame()
    P = f.P
    f_idle0 = idle_loop(0.0)

    shud = math.sin(TAU * 16.0 * t) * bump(t, 0.01, 0.11, 0.24)
    slump = ease(seg(t, 0.46, 0.78))
    clatter = kick_win(t, 0.74, 1.02, freq=6.0, damp=8.5)

    # Strictly grounded downward collapse (EVERY part stays ON TOP OF carpet y >= 0!):
    # Stage 1 drops iron knee cleanly onto carpet (root_y = -88 native),
    # Stage 2 slumps upper torso heavily forward-left onto folded knee/deck (ZERO underground clip!).
    root_x = key(
        t,
        (0.00, 0.0), (0.14, 14.0), (0.38, -8.0), (0.46, -10.0),
        (0.76, -18.0), (1.14, -18.0),
    ) + 5.0 * shud
    root_y = key(
        t,
        (0.00, 0.0), (0.16, -6.0), (0.34, -82.0), (0.38, -88.0), (0.46, -86.0),
        (0.68, -84.0), (0.76, -88.0), (0.83, -85.0), (0.92, -88.0), (1.14, -88.0),
    )
    root_r = key(
        t,
        (0.00, 0.0), (0.14, -3.0), (0.38, 4.0), (0.46, 5.0),
        (0.76, 8.0), (0.84, 7.0), (0.94, 8.0), (1.14, 8.0),
    ) + 2.2 * shud

    P.add('body_root', x=_s(root_x), y=_s(root_y), r=root_r)
    P.add('pelvis',
          x=_s(key(t, (0.00, -4.0), (0.38, -4.0), (0.76, -4.0), (1.14, -4.0))),
          y=_s(key(t, (0.00, -26.0), (0.38, -22.0), (0.76, -18.0), (1.14, -18.0))),
          r=key(t, (0.00, 1.0), (0.38, 8.0), (0.46, 9.0), (0.76, 14.0), (1.14, 14.0)))
    P.add('torso_chest',
          r=key(t, (0.00, 2.2), (0.15, -6.0), (0.38, 22.0), (0.46, 24.0),
                (0.76, 54.0), (0.84, 51.0), (0.94, 54.0), (1.14, 54.0)) + 2.2 * shud)

    # Head sags heavily forward & rests cleanly above carpet; tricorne stays ON crown, tilting over dead eye!
    P.add('head_cyl',
          r=key(t, (0.00, -2.3), (0.15, -6.5), (0.38, 14.0), (0.46, 15.0),
                (0.76, 16.0), (0.86, 13.5), (0.96, 16.0), (1.14, 16.0)) - 3.5 * shud,
          y=_s(key(t, (0.00, 0.0), (0.38, -3.0), (0.76, -6.0), (1.14, -6.0))))
    P.add('hat_tricorne',
          x=_s(key(t, (0.00, 0.0), (0.38, -3.0), (0.76, -6.0), (1.14, -6.0))),
          y=_s(key(t, (0.00, 0.0), (0.38, -3.5), (0.76, -10.0), (0.85, -7.5), (0.95, -10.0), (1.14, -10.0))),
          r=key(t, (0.00, 0.0), (0.16, -5.0), (0.38, 12.0), (0.76, 26.0), (0.86, 22.0), (0.96, 26.0), (1.14, 26.0)))

    # Iron knee buckles cleanly onto carpet (Stage 1) -> folded flat ON TOP OF carpet (Stage 2)!
    P.add('leg_r_thigh', r=key(t, (0.00, 0.0), (0.20, -18.0), (0.38, -38.0), (0.46, -38.0), (0.76, -46.0), (1.14, -46.0)))
    P.add('leg_r_shin',  r=key(t, (0.00, 0.0), (0.20, 36.0),  (0.38, 96.0),  (0.46, 96.0),  (0.76, 104.0), (1.14, 104.0)))
    P.add('foot_r',      r=key(t, (0.00, 0.0), (0.38, -56.0), (0.46, -56.0), (0.76, -70.0), (1.14, -70.0)))

    # Peg-leg braces backward-right resting cleanly ON the carpet (NO flying leg in the air!)
    P.add('leg_l_thigh', r=key(t, (0.00, 0.0), (0.22, 10.0),  (0.38, 18.0),  (0.46, 18.0),  (0.76, 20.0),  (1.14, 20.0)))
    P.add('peg_leg',     r=key(t, (0.00, 0.0), (0.24, -8.0),  (0.38, -12.0), (0.46, -12.0), (0.76, -12.0), (1.14, -12.0)))

    P.add('trolley_wheel', r=key(t, (0.00, 0.0), (0.38, 22.0), (0.76, 58.0), (0.96, 50.0), (1.14, 50.0)))
    P.add('trolley_hook_tip', r=lerp(0.0, -44.0, slump) + 10.0 * clatter)

    # Cutlass arm slides smoothly forward-down along floor so blade clatters FLAT ON TOP of carpet!
    P.add('pauldron_r', r=lerp(0.0, 4.0, slump))
    P.add('arm_r_upper', r=key(t, (0.00, -6.5), (0.38, -36.0), (0.60, -108.0), (0.76, -148.0), (0.85, -144.0), (1.14, -146.0)))
    P.add('arm_r_fore',  r=key(t, (0.00, -9.0), (0.38, -8.0),  (0.76, 14.0),   (0.85, 11.0),   (1.14, 12.0)))
    P.add('cutlass_hand', r=key(t, (0.00, 11.0), (0.38, 32.0), (0.76, 86.0),   (0.84, 79.0),   (0.94, 84.0),   (1.14, 84.0)) + 3.5 * clatter)

    # Hook arm drops limp onto the slumped waist/carpet (NEVER sticking up in air, NEVER underground!)
    P.add('arm_l_upper', r=key(t, (0.00, -4.5), (0.38, -28.0), (0.46, -30.0), (0.76, -66.0), (0.86, -63.0), (1.14, -65.0)))
    P.add('arm_l_fore',  r=key(t, (0.00, -5.5), (0.38, -14.0), (0.76, -18.0), (1.14, -18.0)))
    P.add('boarding_hook', r=key(t, (0.00, 3.0), (0.38, 8.0), (0.76, 10.0), (1.14, 10.0)))

    # Crimson sash tails drape heavily downward onto carpet
    P.add('sash_l_0', r=key(t, (0.00, 14.0), (0.38, -16.0), (0.76, -60.0), (1.14, -60.0)))
    P.add('sash_l_1', r=key(t, (0.00, 4.0),  (0.38, -8.0),  (0.76, -16.0), (1.14, -16.0)))
    P.add('sash_l_2', r=key(t, (0.00, -1.0), (0.38, -4.0),  (0.76, -8.0),  (1.14, -8.0)))
    P.add('sash_r_0', r=key(t, (0.00, 18.0), (0.38, -12.0), (0.76, -56.0), (1.14, -56.0)))
    P.add('sash_r_1', r=key(t, (0.00, 2.0),  (0.38, -8.0),  (0.76, -14.0), (1.14, -14.0)))
    P.add('sash_r_2', r=key(t, (0.00, -2.0), (0.38, -4.0),  (0.76, -8.0),  (1.14, -8.0)))

    # Stage 1 knee-impact dust puff (0.35..0.60s) + Stage 2 torso/cutlass slump dust (0.73..1.08s)!
    if t < 0.66:
        da = bump(t, 0.35, 0.42, 0.62)
        du = ease_out(seg(t, 0.35, 0.62))
        P.add('vfx_dust_a', x=_s(-30.0 - 40.0 * du), y=_s(18.0 * du), sx=-0.44 + 0.66 * du, sy=-0.48 + 0.52 * du)
    else:
        da = bump(t, 0.73, 0.82, 1.09)
        du = ease_out(seg(t, 0.73, 1.09))
        P.add('vfx_dust_a', x=_s(-120.0 - 44.0 * du), y=_s(32.0 * du), sx=-0.24 + 0.84 * du, sy=-0.32 + 0.68 * du)

    db = bump(t, 0.73, 0.84, 1.10)
    dbu = ease_out(seg(t, 0.73, 1.10))
    P.add('vfx_dust_b', x=_s(-48.0 + 44.0 * dbu), y=_s(28.0 * dbu), sx=-0.26 + 0.80 * dbu, sy=-0.34 + 0.64 * dbu)

    P.add('shadow_b', x=_s(lerp(-1.6, -54.0, slump)), sx=lerp(0.0, 0.38, slump), sy=lerp(0.0, -0.02, slump))

    # Eye sputters briefly and shuts off completely dark!
    if t < 0.06:
        eye_on = 1.0
    elif t < 0.30:
        eye_on = 1.0 if (math.sin(TAU * 15.0 * t) > 0.05) else 0.10
    else:
        eye_on = max(0.0, 1.0 - seg(t, 0.30, 0.40))

    w0 = 1.0 - ease(seg(t, 0.00, 0.05))
    if w0 > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, w0)

    rgba = {}
    _hide_vfx(rgba)
    rgba['dust_puff_a'] = (0.94, 0.91, 0.86, clamp(da * 0.80))
    rgba['dust_puff_b'] = (0.94, 0.91, 0.86, clamp(db * 0.72))
    rgba['eye_dot'] = (1.0, 0.92, 0.68, clamp(eye_on))
    rgba['eye_glow'] = (1.0, 0.88, 0.52, clamp(eye_on * f_idle0.extra['slot_rgba']['eye_glow'][3] * (1.2 if t < 0.30 else 1.0)))
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, lerp(0.88, 0.78, slump))
    f.extra['slot_rgba'] = rgba
    f.extra['pin_r'] = 1.0 - ease(seg(t, 0.14, 0.22))
    f.extra['pin_l'] = 1.0 - ease(seg(t, 0.12, 0.20))
    return f


def power_up(t: float) -> Frame:
    """Grounded swashbuckler blade-draw salute + sharp glint (0.80s, hook-arm low & braced!)."""
    f = Frame()
    P = f.P
    f_idle0 = idle_loop(0.0)
    up = hold(t, 0.08, 0.28, 0.56, 0.76)

    P.add('pelvis', x=_s(-4.0 + 12.0 * up),
          y=_s(-26.0 - 18.0 * bump(t, 0.00, 0.12, 0.24) + 6.0 * up),
          r=1.0 - 3.5 * up)
    P.add('torso_chest', r=2.2 - 6.0 * up, sy=0.010 * up)
    P.add('head_cyl', r=-2.3 + 5.0 * up)
    P.add('hat_tricorne', r=-5.5 * up, y=_s(4.0 * bump(t, 0.18, 0.28, 0.44)))
    P.add('pauldron_r', x=_s(6.0 * up), r=-3.5 * up)
    P.add('arm_r_upper', x=_s(5.0 * up), r=-6.5 - 32.0 * up)
    P.add('arm_r_fore', r=-9.0 + 34.0 * up)
    P.add('cutlass_hand', r=11.0 - 36.0 * up)
    # Hook-arm braces LOW & BACK near hip (NEVER waving upward!)
    P.add('arm_l_upper', x=_s(-3.5 * up), r=-4.5 - 8.0 * up)
    P.add('arm_l_fore', r=-5.5 - 10.0 * up)
    P.add('boarding_hook', r=3.0 + 8.0 * up)
    P.add('trolley_hook_tip', r=-14.0 * up)
    _sash_wave(P, t, base_r=14.0 + 14.0 * up, amp=1.25, freq=1.8, spread=4.5, snap=0.65)

    ga = bump(t, 0.24, 0.41, 0.60)
    gu = seg(t, 0.24, 0.60)
    P.add('vfx_guard_glint', x=_s(lerp(36.0, -50.0, gu)), y=_s(lerp(-28.0, 48.0, gu)),
          r=lerp(-15.0, 58.0, gu), sx=-0.48 + 0.92 * ga, sy=-0.48 + 0.92 * ga)

    w0 = 1.0 - ease(seg(t, 0.00, 0.06))
    we = ease(seg(t, 0.72, 0.80))
    if w0 > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, w0)
    if we > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, we)

    rgba = {}
    _hide_vfx(rgba)
    rgba['guard_glint'] = (1.0, 0.97, 0.80, clamp(ga * 0.96))
    rgba['eye_dot'] = (1.0, 1.0, 0.94, 1.0)
    rgba['eye_glow'] = (1.0, 0.95, 0.66, clamp(f_idle0.extra['slot_rgba']['eye_glow'][3] + 0.56 * up))
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, 0.88)
    f.extra['slot_rgba'] = rgba
    f.extra['pin_r'] = 1.0
    f.extra['pin_l'] = 1.0
    return f


def summon(t: float) -> Frame:
    """Weighted combat ready crouch + blade flick & glint (0.74s, hook-arm low & braced!)."""
    f = Frame()
    P = f.P
    f_idle0 = idle_loop(0.0)
    c = bump(t, 0.04, 0.22, 0.56)

    P.add('pelvis', x=_s(-4.0 - 14.0 * bump(t, 0.02, 0.18, 0.42) + 10.0 * bump(t, 0.36, 0.50, 0.68)),
          y=_s(-26.0 - 32.0 * bump(t, 0.00, 0.18, 0.40) + 10.0 * bump(t, 0.34, 0.48, 0.66)),
          r=1.0 + 4.0 * bump(t, 0.02, 0.18, 0.40) - 3.0 * bump(t, 0.36, 0.50, 0.68))
    P.add('torso_chest', r=2.2 + 10.0 * bump(t, 0.02, 0.18, 0.38) - 6.0 * bump(t, 0.36, 0.50, 0.68))
    P.add('head_cyl', r=-2.3 - 6.0 * c)
    P.add('hat_tricorne', y=_s(6.0 * bump(t, 0.28, 0.42, 0.58)), r=-6.0 * c)
    P.add('arm_r_upper', r=-6.5 - 30.0 * c)
    P.add('arm_r_fore', r=-9.0 - 16.0 * c)
    P.add('cutlass_hand', r=11.0 + 34.0 * bump(t, 0.06, 0.20, 0.36) - 30.0 * bump(t, 0.30, 0.45, 0.64))
    # Hook-arm stays LOW & guarded near rear waist!
    P.add('arm_l_upper', r=-4.5 - 10.0 * c)
    P.add('arm_l_fore', r=-5.5 - 8.0 * c)
    P.add('boarding_hook', r=3.0 + 10.0 * c)
    P.add('trolley_hook_tip', r=18.0 * c)
    _sash_wave(P, t, base_r=14.0 + 16.0 * c, amp=1.30, freq=2.0, spread=4.5, snap=0.70)
    ga = bump(t, 0.36, 0.49, 0.66)
    P.add('vfx_guard_glint', r=48.0 * seg(t, 0.36, 0.66), sx=-0.48 + 0.88 * ga, sy=-0.48 + 0.88 * ga)

    w0 = 1.0 - ease(seg(t, 0.00, 0.06))
    we = ease(seg(t, 0.66, 0.74))
    if w0 > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, w0)
    if we > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, we)

    rgba = {}
    _hide_vfx(rgba)
    rgba['guard_glint'] = (1.0, 0.96, 0.78, clamp(ga * 0.92))
    rgba['eye_dot'] = (1.0, 0.99, 0.92, 1.0)
    rgba['eye_glow'] = (1.0, 0.95, 0.72, clamp(f_idle0.extra['slot_rgba']['eye_glow'][3] + 0.44 * ga))
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, 0.88)
    f.extra['slot_rgba'] = rgba
    f.extra['pin_r'] = 1.0
    f.extra['pin_l'] = 1.0
    return f


def revive(t: float) -> Frame:
    """Heaves up cleanly from grounded 2-stage mechanical shutdown back into idle_loop(0) (0.86s)."""
    dur = 0.86
    f_dead = die(ANIMS['die'][0])
    f_idle0 = idle_loop(0.0)
    w = ease(seg(t, 0.0, dur))
    f = Frame()
    f.P = blend_poses(f_dead.P, f_idle0.P, w)
    f.P.add('pelvis', y=_s(16.0 * bump(t, 0.18, 0.48, 0.78)))
    rgba = {}
    _hide_vfx(rgba)
    eye_w = ease(seg(t, 0.26, 0.66))
    rgba['eye_dot'] = (1.0, 0.99, 0.92, eye_w)
    rgba['eye_glow'] = (1.0, 0.93, 0.64, eye_w * f_idle0.extra['slot_rgba']['eye_glow'][3])
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, lerp(0.78, 0.88, w))
    f.extra['slot_rgba'] = rgba
    pin = ease(seg(t, 0.56, dur))
    f.extra['pin_r'] = pin
    f.extra['pin_l'] = pin
    return f


FUNCS = {
    'idle_loop':     idle_loop,
    'zipline_slide': zipline_slide,
    'zipline_land':  zipline_land,
    'attack':        attack,
    'cast':          cast,
    'hurt':          hurt,
    'die':           die,
    'power_up':      power_up,
    'summon':        summon,
    'revive':        revive,
}
