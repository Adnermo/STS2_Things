"""V3 Fluid Blacksmith Kinematics Spine 4.2 Animations for ThingsCorridorMason (残廊石匠 · 正握精修版).

Sign convention (Spine Y-up, facing LEFT):
  +rotation = CCW (torso leans forward-left; right/back mallet arm lifts UP & OVERHEAD toward left!)
  -rotation = CW  (torso coils back-right; front/left chisel arm raises UP!)

Upgraded to eliminate ALL stiffness:
  - `idle_loop` (2.40s, loop): Multi-phase staggered weight transfer between boots, natural craftsman
    mallet heft with wrist lag, curious amber-goggle head tilt, pendulum iron hook & drifting cloak tail!
  - `attack` (1.10s, event `hit` @ 0.46s): Deep crouch anticipation -> towering 140° overhead blacksmith
    mallet coil with heavy wrist lag -> explosive forward lunge & whipping downward-forward smash with
    blinding chisel sparks, heavy follow-through bounce & whipping iron chain pendulum!
  - `cast` (1.05s, event `cast_hit` @ 0.46s): Raises iron chisel high and delivers TWO weighty forward-grip
    mallet strikes (`clink-CLANG!`) with crisp wrist snap, twin spark flares, and proud head nod!
  - `build` (1.30s, event `build_lift` @ 0.58s): Deep straining hoist crouch -> brass crane bows & iron hook
    grapples low -> explosive full-body upward heave hoisting the fresh marble pillar + floor landing shock!
  - `hurt` (0.48s) & `die` (1.10s, grounded on floor y >= 0 with secondary bounce & chain clatter!).
"""
from __future__ import annotations

import math
from rigutil import Frame, TAU, clamp, ease, ease_in, ease_out, hold, key, kick, pkey, seg


def _set_rgba(f: Frame, slot: str, r: float, g: float, b: float, a: float) -> None:
    f.extra.setdefault('slot_rgba', {})[slot] = (r, g, b, clamp(a))


def idle_loop(t: float) -> Frame:
    f = Frame()
    u = (t / 2.40) % 1.0

    # Staggered multi-harmonic artisan breathing & subtle boot-to-boot weight shift (NOT robotic bobbing!)
    br0 = math.sin(TAU * u)
    br_ch = math.sin(TAU * u - 0.35)
    br_hd = math.sin(TAU * u - 0.72)
    br_cr = math.sin(TAU * u - 0.98)
    hook_sw = math.sin(TAU * u - 1.45) + 0.25 * math.sin(TAU * 2.0 * u - 0.6)

    # Weight shifts gently from back boot to front boot once per breath cycle
    shift_x = -6.5 * math.sin(TAU * u - 0.25)
    dip = -10.5 * (0.5 - 0.5 * math.cos(TAU * u))

    f.P.add('body_root', x=shift_x, y=dip)
    f.P.add('leg_far_hip', y=-dip * 0.86, r=3.2 * br0 - shift_x * 0.35)
    f.P.add('leg_far_ankle', r=-(3.2 * br0 - shift_x * 0.35))
    f.P.add('leg_near_hip', y=-dip * 0.86, r=-2.6 * br0 - shift_x * 0.30)
    f.P.add('leg_near_ankle', r=-(-2.6 * br0 - shift_x * 0.30))

    # Torso breath volume preservation + gentle artisan hunch shift
    f.P.add('hips', r=1.6 * br0)
    f.P.add('chest', r=2.8 * br_ch, sx=-0.015 * br_ch, sy=0.018 * br_ch)
    # Curious goblinoid inspection head tilt once per cycle (peering down through amber goggle!)
    glance = pkey(u, (0.0, 0.0), (0.32, 0.0), (0.52, 1.0), (0.70, 0.85), (0.90, 0.0), (1.0, 0.0))
    f.P.add('head', r=-3.0 * br_hd + 4.8 * glance, y=1.8 * br_ch)

    f.P.add('back_crane', r=-2.0 * br_cr, y=2.5 * br_cr)
    f.P.add('hanging_hook', r=8.5 * hook_sw + 2.0 * br_cr)
    f.P.add('cloak_tail', r=4.8 * math.sin(TAU * u - 1.15) + 1.5 * math.sin(TAU * 2.0 * u))

    # Front chisel hand gently poises & taps air subtly
    f.P.add('arm_front_sh', r=-5.5 * br_hd + 3.5 * glance)
    f.P.add('arm_front_elbow', r=4.5 * br_cr)
    f.P.add('arm_front_wrist', r=-4.0 * math.sin(TAU * u - 1.1))

    # Back forward-grip mallet arm: natural heavy craftsman heft (shoulder -> elbow -> wrist lag!)
    heft = pkey(u, (0.0, 0.0), (0.20, 0.95), (0.45, 0.25), (0.72, -0.35), (1.0, 0.0))
    heft_lag = pkey((u - 0.07) % 1.0, (0.0, 0.0), (0.20, 0.95), (0.45, 0.25), (0.72, -0.35), (1.0, 0.0))
    f.P.add('arm_back_sh', r=11.0 * heft + 3.5 * br_ch)
    f.P.add('arm_back_elbow', r=8.0 * heft_lag + 3.0 * br_hd)
    f.P.add('arm_back_wrist', r=-12.0 * heft + 9.0 * heft_lag)

    f.P.add('ground_shadow', x=shift_x * 0.7, sx=0.03 * (1.0 - abs(br0)))
    f.glow['goggle_glow'] = 0.56 + 0.20 * (0.5 + 0.5 * math.sin(TAU * u)) + 0.14 * glance
    _set_rgba(f, 'chisel_spark', 1.0, 1.0, 1.0, 0.0)
    return f


def attack(t: float) -> Frame:
    """High-tension 140° forward-grip blacksmith mallet & chisel lunge strike! Event `hit` @ t=0.46s."""
    f = Frame()
    u = clamp(t / 1.10)
    # 0.00..0.14: crouch anticipation & pull-back
    # 0.14..0.33: huge overhead coil (torso rears back, forward-grip mallet swings HIGH OVERHEAD with heavy wrist lag!)
    # 0.33..0.42 (t=0.46s = u=0.418): EXPLOSIVE LUNGE & WHIPPING MALLET SMASH!
    # 0.42..0.64: heavy impact follow-through dip & iron bounce
    # 0.64..1.00: weighty elastic recovery step back to idle(0)
    lunge_x = key(u, (0.0, 0.0), (0.14, 24.0), (0.31, 52.0), (0.42, -124.0), (0.54, -108.0), (0.78, -24.0), (1.0, 0.0))
    body_y = key(u, (0.0, 0.0), (0.13, -18.0), (0.30, 24.0), (0.42, -28.0), (0.54, -18.0), (0.76, 8.0), (1.0, 0.0))
    hips_r = key(u, (0.0, 0.0), (0.14, -5.0), (0.31, -12.0), (0.42, 12.0), (0.58, 8.0), (1.0, 0.0))
    chest_r = key(u, (0.0, 0.0), (0.14, 8.0), (0.31, -22.0), (0.42, 26.0), (0.56, 20.0), (1.0, 0.0))
    head_r = key(u, (0.0, 0.0), (0.31, 16.0), (0.42, -18.0), (0.58, -12.0), (1.0, 0.0))

    f.P.add('body_root', x=lunge_x, y=body_y)
    f.P.add('hips', r=hips_r)
    f.P.add('chest', r=chest_r, sx=key(u, (0.0, 0.0), (0.30, -0.04), (0.42, 0.05), (1.0, 0.0)),
            sy=key(u, (0.0, 0.0), (0.30, 0.04), (0.42, -0.05), (1.0, 0.0)))
    f.P.add('head', r=head_r)
    f.P.add('back_crane', r=-chest_r * 0.25 + key(u, (0.0, 0.0), (0.45, 11.0), (0.62, -6.0), (1.0, 0.0)))
    # Heavy pendulum iron chain hook whips backward on wind-up, explodes forward past impact, then oscillates twice!
    f.P.add('hanging_hook',
            r=key(u, (0.0, 0.0), (0.32, -34.0), (0.48, 48.0), (0.66, -24.0), (0.84, 11.0), (1.0, 0.0)))
    f.P.add('cloak_tail',
            r=key(u, (0.0, 0.0), (0.30, -18.0), (0.46, 30.0), (0.68, -8.0), (1.0, 0.0)))

    # Sturdy boots plant firmly during crouch/lunge without sinking below ground!
    f.P.add('leg_far_hip', y=-body_y * 0.78, r=key(u, (0.0, 0.0), (0.30, -16.0), (0.42, 22.0), (1.0, 0.0)))
    f.P.add('leg_far_ankle', r=key(u, (0.0, 0.0), (0.30, 16.0), (0.42, -22.0), (1.0, 0.0)))
    f.P.add('leg_near_hip', y=-body_y * 0.78, r=key(u, (0.0, 0.0), (0.30, 18.0), (0.42, -20.0), (1.0, 0.0)))
    f.P.add('leg_near_ankle', r=key(u, (0.0, 0.0), (0.30, -18.0), (0.42, 20.0), (1.0, 0.0)))

    # Front chisel arm draws in defensively on wind-up then jabs straight forward-left on impact!
    f.P.add('arm_front_sh', r=key(u, (0.0, 0.0), (0.15, 14.0), (0.31, -34.0), (0.42, 26.0), (0.56, 18.0), (1.0, 0.0)))
    f.P.add('arm_front_elbow', r=key(u, (0.0, 0.0), (0.31, -13.0), (0.42, 11.0), (1.0, 0.0)))
    f.P.add('arm_front_wrist', r=key(u, (0.0, 0.0), (0.31, 14.0), (0.42, -16.0), (1.0, 0.0)))

    # Back forward-grip mallet arm: HUGE 140° overhead blacksmith arc with heavy iron wrist whip!
    f.P.add('arm_back_sh',
            r=key(u, (0.0, 0.0), (0.12, -16.0), (0.31, 108.0), (0.42, -48.0), (0.52, -56.0), (0.68, -22.0), (1.0, 0.0)))
    f.P.add('arm_back_elbow',
            r=key(u, (0.0, 0.0), (0.12, -10.0), (0.32, 34.0), (0.42, -22.0), (0.54, -28.0), (1.0, 0.0)))
    # Rigid hand_mallet lags back (-30 deg) on overhead rise, then SNAPS forward (+38 deg) right through impact!
    f.P.add('arm_back_wrist',
            r=key(u, (0.0, 0.0), (0.16, -24.0), (0.33, -32.0), (0.42, 34.0), (0.52, 42.0), (0.68, 12.0), (1.0, 0.0)))

    f.P.add('ground_shadow', x=lunge_x * 0.85, sx=0.16 * seg(u, 0.30, 0.43) * (1.0 - ease(seg(u, 0.56, 0.96))))
    f.glow['goggle_glow'] = key(u, (0.0, 0.62), (0.31, 0.98), (0.42, 1.0), (0.60, 0.85), (1.0, 0.62))

    sp = hold(u, 0.39, 0.42, 0.50, 0.66)
    f.P.add('chisel_spark', x=-20.0, s=-0.15 + 0.72 * seg(u, 0.39, 0.55), r=38.0 * seg(u, 0.39, 0.66))
    _set_rgba(f, 'chisel_spark', 1.0, 0.94, 0.72, sp)
    return f


def cast(t: float) -> Frame:
    """Tactile double chisel-and-mallet reinforcement strike (`clink-CLANG!`) with twin golden sparks!"""
    f = Frame()
    u = clamp(t / 1.05)
    # Tap 1 @ u=0.33 (aligning tap), Strike 2 @ u=0.61 (heavy ringing bolster blow!)
    dip = key(u, (0.0, 0.0), (0.19, 10.0), (0.33, -16.0), (0.47, 16.0), (0.61, -22.0), (0.76, -8.0), (1.0, 0.0))
    f.P.add('body_root', y=dip, x=key(u, (0.0, 0.0), (0.33, -14.0), (0.47, 10.0), (0.61, -24.0), (1.0, 0.0)))
    f.P.add('leg_far_hip', y=-dip * 0.82)
    f.P.add('leg_near_hip', y=-dip * 0.82)
    f.P.add('chest', r=key(u, (0.0, 0.0), (0.19, -9.0), (0.33, 13.0), (0.47, -14.0), (0.61, 18.0), (1.0, 0.0)))
    f.P.add('head', r=key(u, (0.0, 0.0), (0.33, -10.0), (0.47, 6.0), (0.61, -14.0), (1.0, 0.0)))
    f.P.add('hanging_hook', r=key(u, (0.0, 0.0), (0.33, 24.0), (0.48, -20.0), (0.64, 32.0), (0.84, -12.0), (1.0, 0.0)))
    f.P.add('cloak_tail', r=key(u, (0.0, 0.0), (0.33, 14.0), (0.61, 20.0), (1.0, 0.0)))

    # Front chisel lifts proudly into hammering position
    f.P.add('arm_front_sh', r=key(u, (0.0, 0.0), (0.16, -34.0), (0.33, -24.0), (0.48, -38.0), (0.61, -20.0), (1.0, 0.0)))
    f.P.add('arm_front_elbow', r=key(u, (0.0, 0.0), (0.18, -14.0), (0.61, -12.0), (1.0, 0.0)))
    f.P.add('arm_front_wrist', r=key(u, (0.0, 0.0), (0.20, -18.0), (0.61, -16.0), (1.0, 0.0)))

    # Back forward-grip mallet swings HIGH twice with crisp blacksmith wrist snap!
    f.P.add('arm_back_sh', r=key(u, (0.0, 0.0), (0.19, 74.0), (0.33, -14.0), (0.47, 96.0), (0.61, -28.0), (1.0, 0.0)))
    f.P.add('arm_back_elbow', r=key(u, (0.0, 0.0), (0.19, 24.0), (0.33, -10.0), (0.47, 32.0), (0.61, -16.0), (1.0, 0.0)))
    f.P.add('arm_back_wrist', r=key(u, (0.0, 0.0), (0.19, -20.0), (0.33, 24.0), (0.47, -28.0), (0.61, 34.0), (1.0, 0.0)))

    f.glow['goggle_glow'] = 0.62 + 0.38 * max(hold(u, 0.27, 0.33, 0.38, 0.48), hold(u, 0.55, 0.61, 0.68, 0.86))
    sp1 = hold(u, 0.30, 0.33, 0.38, 0.46)
    sp2 = hold(u, 0.58, 0.61, 0.68, 0.82)
    sp = max(sp1, sp2)
    f.P.add('chisel_spark', s=-0.20 + 0.65 * sp, r=28.0 * sp1 - 40.0 * sp2)
    _set_rgba(f, 'chisel_spark', 1.0, 0.92, 0.60, sp)
    return f


def build(t: float) -> Frame:
    """Full-body crane-hoist heave (`立柱重修`)! Straining grapple -> explosive heave -> pillar landing shock!"""
    f = Frame()
    u = clamp(t / 1.30)

    # 0.00..0.38: deep hunkered grapple strain; 0.38..0.60: EXPLOSIVE UPWARD HEAVE;
    # 0.60..0.76: column slams down onto corridor floor sending a crisp landing shockwave through mason's knees!
    land_shock = kick(t, 0.72, freq=5.5, damp=8.0) * (1.0 - ease(seg(u, 0.78, 1.0)))
    dip = key(u, (0.0, 0.0), (0.18, -28.0), (0.38, -34.0), (0.58, 24.0), (0.72, -16.0), (0.86, 4.0), (1.0, 0.0)) + 8.0 * land_shock
    shift_x = key(u, (0.0, 0.0), (0.32, -24.0), (0.58, 24.0), (0.74, 6.0), (1.0, 0.0))
    strain = math.sin(TAU * 8.0 * u) * hold(u, 0.12, 0.22, 0.40, 0.50)

    f.P.add('body_root', x=shift_x, y=dip)
    f.P.add('leg_far_hip', y=-dip * 0.84, r=key(u, (0.0, 0.0), (0.35, 14.0), (0.58, -12.0), (1.0, 0.0)))
    f.P.add('leg_far_ankle', r=key(u, (0.0, 0.0), (0.35, -14.0), (0.58, 12.0), (1.0, 0.0)))
    f.P.add('leg_near_hip', y=-dip * 0.84, r=key(u, (0.0, 0.0), (0.35, -14.0), (0.58, 12.0), (1.0, 0.0)))
    f.P.add('leg_near_ankle', r=key(u, (0.0, 0.0), (0.35, 14.0), (0.58, -12.0), (1.0, 0.0)))

    f.P.add('chest', r=key(u, (0.0, 0.0), (0.32, 24.0), (0.58, -18.0), (0.74, 8.0), (1.0, 0.0)) + 2.2 * strain)
    f.P.add('head', r=key(u, (0.0, 0.0), (0.34, -18.0), (0.58, 14.0), (1.0, 0.0)))

    # Brass crane bows hard under massive marble load, then snaps upward while the iron hook whips taut!
    f.P.add('back_crane',
            r=key(u, (0.0, 0.0), (0.36, 22.0), (0.58, -18.0), (0.74, 6.0), (1.0, 0.0)) + 3.4 * strain,
            y=key(u, (0.0, 0.0), (0.36, -14.0), (0.58, 22.0), (1.0, 0.0)))
    f.P.add('hanging_hook',
            r=key(u, (0.0, 0.0), (0.32, -32.0), (0.48, -40.0), (0.66, 40.0), (0.82, -18.0), (1.0, 0.0)) + 14.0 * land_shock,
            y=key(u, (0.0, 0.0), (0.36, -28.0), (0.58, 26.0), (1.0, 0.0)))
    f.P.add('cloak_tail', r=key(u, (0.0, 0.0), (0.36, 20.0), (0.60, -18.0), (1.0, 0.0)))

    # Both arms haul downward during crouch then heave triumphantly upward as the giant marble pillar lands!
    f.P.add('arm_front_sh', r=key(u, (0.0, 0.0), (0.34, 22.0), (0.58, -46.0), (1.0, 0.0)))
    f.P.add('arm_back_sh', r=key(u, (0.0, 0.0), (0.34, -22.0), (0.58, 74.0), (1.0, 0.0)))
    f.P.add('arm_back_elbow', r=key(u, (0.0, 0.0), (0.58, 26.0), (1.0, 0.0)))
    f.P.add('arm_back_wrist', r=key(u, (0.0, 0.0), (0.34, 18.0), (0.58, -16.0), (1.0, 0.0)))

    f.glow['goggle_glow'] = key(u, (0.0, 0.62), (0.36, 1.0), (0.62, 0.96), (1.0, 0.62))
    _set_rgba(f, 'chisel_spark', 1.0, 1.0, 1.0, 0.0)
    return f


def hurt(t: float) -> Frame:
    f = Frame()
    u = clamp(t / 0.48)
    j = kick(t, 0.0, freq=3.8, damp=6.6)
    env = 1.0 - ease(seg(u, 0.62, 1.0))
    rx = 48.0 * math.sin(math.pi * seg(u, 0.0, 0.56)) * env
    f.P.add('body_root', x=rx, y=-15.0 * math.sin(math.pi * seg(u, 0.0, 0.46)) * env)
    f.P.add('chest', r=-22.0 * math.sin(math.pi * seg(u, 0.0, 0.56)) * env + 4.5 * j)
    f.P.add('head', r=-18.0 * math.sin(math.pi * seg(u, 0.05, 0.68)) * env)
    f.P.add('back_crane', r=-12.0 * j * env)
    f.P.add('hanging_hook', r=32.0 * j * env)
    f.P.add('cloak_tail', r=-22.0 * math.sin(math.pi * seg(u, 0.0, 0.62)) * env)
    f.P.add('arm_front_sh', r=-28.0 * math.sin(math.pi * seg(u, 0.0, 0.60)) * env)
    f.P.add('arm_back_sh', r=26.0 * math.sin(math.pi * seg(u, 0.0, 0.60)) * env)
    f.P.add('arm_back_wrist', r=-22.0 * math.sin(math.pi * seg(u, 0.04, 0.64)) * env)
    f.glow['goggle_glow'] = 0.22 + 0.40 * ease(seg(u, 0.42, 1.0))
    _set_rgba(f, 'chisel_spark', 1.0, 1.0, 1.0, 0.0)
    return f


def die(t: float) -> Frame:
    """Dramatic stagger -> grounded backward collapse ON TOP of corridor floor (y >= 0) with secondary bounce!"""
    f = Frame()
    u = clamp(t / 1.10)
    stagger = ease(seg(u, 0.0, 0.28))
    fall = (seg(u, 0.24, 0.68)) ** 2.1
    bnc = math.sin(math.pi * seg(u, 0.68, 0.84)) * 16.0
    bnc2 = math.sin(math.pi * seg(u, 0.84, 0.96)) * 5.0

    f.P.add('body_root', x=30.0 * stagger + 56.0 * fall, y=-22.0 * fall + bnc + bnc2)
    f.P.add('hips', r=-16.0 * stagger - 64.0 * fall + bnc * 0.25)
    f.P.add('chest', r=-7.0 * stagger - 9.0 * fall)
    f.P.add('head', r=-12.0 * fall + bnc * 0.4)
    f.P.add('back_crane', r=16.0 * fall)
    f.P.add('hanging_hook', r=66.0 * fall + 18.0 * math.sin(math.pi * seg(u, 0.68, 0.90)))
    f.P.add('cloak_tail', r=24.0 * fall)
    f.P.add('arm_front_sh', r=-32.0 * fall)
    f.P.add('arm_back_sh', r=28.0 * fall)
    f.P.add('arm_back_elbow', r=14.0 * fall)
    f.P.add('arm_back_wrist', r=22.0 * fall)
    f.P.add('leg_far_hip', r=24.0 * fall)
    f.P.add('leg_near_hip', r=18.0 * fall)
    f.P.add('ground_shadow', x=74.0 * fall, sx=0.48 * fall, sy=-0.16 * fall)

    f.glow['goggle_glow'] = 0.58 * (1.0 - ease(seg(u, 0.14, 0.56)))
    _set_rgba(f, 'chisel_spark', 1.0, 1.0, 1.0, 0.0)
    return f


def power_up(t: float) -> Frame:
    return cast(t * (1.05 / 0.85))


def summon(t: float) -> Frame:
    return build(t)


def revive(t: float) -> Frame:
    return build(t * (1.30 / 0.75))


ANIMS = {
    'idle_loop': (2.40, True),
    'attack':    (1.10, False),
    'cast':      (1.05, False),
    'build':     (1.30, False),
    'summon':    (1.30, False),
    'power_up':  (0.85, False),
    'hurt':      (0.48, False),
    'revive':    (0.75, False),
    'die':       (1.10, False),
}

CLIPS = [(k, d, l) for k, (d, l) in ANIMS.items()]

FUNCS = {
    'idle_loop': idle_loop,
    'attack': attack,
    'cast': cast,
    'build': build,
    'summon': summon,
    'power_up': power_up,
    'hurt': hurt,
    'revive': revive,
    'die': die,
}

EVENTS = {
    'attack': [('hit', 0.46)],
    'cast': [('cast_hit', 0.46)],
    'build': [('build_lift', 0.58)],
    'summon': [('build_lift', 0.58)],
}
