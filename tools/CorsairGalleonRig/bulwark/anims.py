"""V3 Anti-Goofy & Weighty Biomechanical Spine 4.2.43 animations for corsair_bulwark_bot (铁盾修舱机, facing LEFT).

V3 Overhaul:
- Player-matching scale (~268 x 287 px at Godot scale=(1,1), body ~260 px + top pulley ~24 px), exact 1024x1024 POT atlas.
- `idle_loop` (2.40s): Unmovable iron fortress — oak tower shield ROCK-SOLID grounded on deck (<= 1.5 px micro-brace,
  NEVER sliding or bobbing!), slow heavy steam-powered chest rise/fall, `pauldron_l` settling with 0.15s lag,
  heavy brass hammer hanging naturally with subtle forearm inertia, warm porthole lens gently pulsing, 0.0000 px boot lock.
- `zipline_slide` (0.60s): Vertically heavy under pinned `trolley_hook` (0.0000 px drift) — giant tower shield strictly
  vertical (<= 6 deg natural weight lag) clutched tightly in front of chest, boots tucked compactly downward-bent beneath
  torso (ZERO frog-kick split!), hammer arm tucked close against rear ribs/hip (ZERO airplane wing!), +360 deg/loop wheel.
- `zipline_land` (0.54s): Compact vertical drop (<= 12.0 px), shield slams squarely down onto deck with crisp dust puffs,
  heavy knee compression, smooth weighty rise to iron fortress guard.
- `attack` (1.02s, hit @ 0.44s): Heavy shoulder-first vertical tower-shield ram — lower COG (-14 px rear-boot brace) ->
  explosive heavy forward drive (-32 px Spine) behind vertical tower shield with rear leg extending forcefully off deck,
  hammer arm TUCKED TIGHT against rear hip/ribs throughout (ZERO airplane wing!), 2-frame hitstop + floor scuff dust.
- `cast` (1.12s, cast_hit @ 0.38s & 0.70s): Plant tower shield solidly down (+5 px thud + floor dust) -> realistic 2-joint
  overhead-to-cross forging arc delivering 2 deliberate heavy strikes against the shield's brass porthole boss (<= 5 px)
  with taut rigid metallic shield recoil (2.5-3.5 px damped ring, ZERO jelly wobble!) + crisp sparks & expanding ward aura.
- `die` (1.18s): Heavy iron tonnage collapse — knees buckle directly beneath torso (ZERO spider legs in the air!), tower
  shield tips forward slamming flat onto carpet with impact dust & muted rebound, armored torso slumps heavily resting onto
  the back of the fallen shield while hammer arm drops solidly grounded STILL gripping the mallet (ZERO floating limbs!).
"""
from __future__ import annotations

import math

import rigdef as R
from rigutil import (
    TAU, Frame, Pose, blend_poses, bump, clamp, ease, ease_in, ease_out, hold, key, kick_win, lerp, pkey, seg,
)

SC = R.SKEL_SCALE
ANKLE_R_REST = ((404.0 - R.ORIGIN[0]) * SC, (R.ORIGIN[1] - 822.0) * SC)
ANKLE_L_REST = ((740.0 - R.ORIGIN[0]) * SC, (R.ORIGIN[1] - 822.0) * SC)

ANIMS = {
    'idle_loop':     (2.40, True),
    'zipline_slide': (0.60, True),
    'zipline_land':  (0.54, False),
    'cast':          (1.12, False),
    'attack':        (1.02, False),
    'hurt':          (0.44, False),
    'die':           (1.18, False),
    'power_up':      (0.82, False),
    'summon':        (0.76, False),
    'revive':        (0.88, False),
}

EVENTS = {
    'attack':   [('hit', 0.44)],
    'cast':     [('cast_hit', 0.38), ('cast_hit', 0.70)],
    'power_up': [('cast_hit', 0.36)],
}


def _set_slot(f: Frame, name: str, r: float, g: float, b: float, a: float) -> None:
    f.extra.setdefault('slot_rgba', {})[name] = (clamp(r), clamp(g), clamp(b), clamp(a))


def _pin_both_boots(f: Frame, dr=(0.0, 0.0), dl=(0.0, 0.0), rr: float = 0.0, rl: float = 0.0, bl: float = 1.0) -> None:
    f.extra['ik_r'] = ((ANKLE_R_REST[0] + dr[0], ANKLE_R_REST[1] + dr[1]), rr, bl)
    f.extra['ik_l'] = ((ANKLE_L_REST[0] + dl[0], ANKLE_L_REST[1] + dl[1]), rl, bl)


def _steam_breath(u: float) -> float:
    """Heavy asymmetric steam-powered chest cycle: deliberate pressurized rise -> brief hold -> weighty settle."""
    return pkey(u, (0.00, 0.0), (0.28, 0.86), (0.44, 1.0), (0.60, 0.62), (0.82, -0.30), (0.94, -0.14))


def idle_loop(t: float) -> Frame:
    """Unmovable Iron Fortress (2.40s, loop): rock-solid grounded tower shield (<= 1.5 px micro-brace),
    slow heavy steam-powered chest rise/fall, pauldron settling with 0.15s lag, heavy brass mallet inertia,
    warm porthole lens gently pulsing, exact 0.0000 px boot lock!
    """
    f = Frame()
    dur = 2.40
    u = (t / dur) % 1.0

    # Heavy steam-powered chest rise/fall + exact 0.15s pauldron settling lag (0.15 / 2.40 = 0.0625)
    b_chest = _steam_breath(u)
    b_pauld = _steam_breath((u - 0.0625) % 1.0)  # Exact 0.15s lag behind chest!
    b_head  = _steam_breath((u - 0.045) % 1.0)
    b_arm_u = _steam_breath((u - 0.075) % 1.0)
    b_arm_f = _steam_breath((u - 0.115) % 1.0)
    b_mal   = _steam_breath((u - 0.160) % 1.0)

    # Planted iron pelvis: tiny micro-weight settle while staying 100% inside IK reach (0.0000 px boot drift!)
    pel_x = 1.2 * math.sin(TAU * u)
    pel_y = -2.4 - 0.9 * max(0.0, -b_chest) + 0.5 * b_chest
    f.P.add('pelvis', r=-0.45 * b_chest, x=pel_x, y=pel_y)

    # Heavy steam-powered chest rise/fall (rigid iron plates, zero squishy scale!)
    f.P.add('torso_prism', r=-1.15 * b_chest, x=-0.5 * b_chest, y=2.6 * b_chest)

    # Heavy shoulder pauldron rises & settles with crisp 0.15s lag!
    f.P.add('pauldron_l', r=-2.4 * b_pauld, y=1.8 * b_pauld)

    # OAK TOWER SHIELD ROCK-SOLID GROUNDED ON DECK: <= 1.2 px micro-brace total, NEVER bobbing up/down!
    sh_brace = math.sin(TAU * (u - 0.10))
    f.P.add('shield_pivot', r=0.10 * sh_brace, x=-0.55 * sh_brace, y=0.0)
    f.P.add('oak_shield', r=0.06 * math.sin(TAU * (u - 0.20)))

    # Authoritative diving-bell helmet sentinel poise
    scan = pkey(u, (0.00, 0.0), (0.24, 1.0), (0.48, 0.85), (0.74, -0.70), (0.90, -0.40))
    f.P.add('head_dome', r=2.1 * scan + 0.55 * b_head, x=-0.7 * scan, y=0.9 * b_head)
    f.P.add('trolley_bracket', r=-1.2 * scan - 0.4 * b_pauld)
    f.P.add('trolley_wheel', r=4.5 * scan)

    # Heavy brass mallet hangs naturally low at flank with subtle 3-joint forearm inertia (ZERO goofy fidget!)
    f.P.add('arm_l_upper', r=-3.0 + 1.8 * b_arm_u)
    f.P.add('arm_l_fore', r=-2.5 - 2.6 * b_arm_f)
    f.P.add('brass_mallet', r=2.0 + 3.4 * b_mal)

    # Rock-solid ground shadow
    f.P.add('ground_shadow', x=0.25 * pel_x, sx=0.006 * b_chest)
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, 0.88)

    # Warm porthole lens & diving-bell visor slits gently pulsing in furnace rhythm
    f.glow['visor_glow'] = 0.24 + 0.28 * (0.5 + 0.5 * math.sin(TAU * u))
    f.glow['porthole_glow'] = 0.20 + 0.34 * (0.5 + 0.5 * math.sin(TAU * (u - 0.18)))

    _pin_both_boots(f)
    return f


def zipline_slide(t: float) -> Frame:
    """Vertically heavy iron fortress hanging straight under pinned `trolley_hook` (0.60s, loop, 0.0000 px drift):
    - Giant tower shield STRICTLY VERTICAL (<= 6 deg natural weight lag) clutched tightly in front of chest!
    - Armored boots tucked COMPACTLY downward-bent beneath torso (ZERO frog-kick split!).
    - Heavy hammer arm tucked CLOSE against rear ribs/hip (ZERO airplane-wing back extension!).
    - Exact +360 deg/loop brass pulley spin + crisp friction sparks.
    """
    f = Frame()
    dur = 0.60
    u = clamp(t / dur, 0.0, 1.0)
    cyc = u % 1.0
    s1 = math.sin(TAU * cyc)
    s2 = math.sin(TAU * cyc * 2.0 + 0.4)
    c1 = math.cos(TAU * cyc)

    f.extra['pin_trolley_hook'] = True
    f.extra['trolley_bracket_world_rot'] = -1.2 + 0.6 * s2

    # Vertically heavy natural pendulum hang (2.4..5.2 deg drag lag — strictly <= 6 deg!)
    swing_deg = 3.8 + 1.3 * s1 + 0.25 * s2
    f.P.add('hang_pivot', r=swing_deg)
    f.P.add('pelvis', r=0.8 + 0.5 * math.sin(TAU * (cyc - 0.12)), y=-3.5)
    f.P.add('torso_prism', r=-1.0 + 0.5 * math.sin(TAU * (cyc - 0.06)))
    f.P.add('pauldron_l', r=-1.5 + 0.9 * math.sin(TAU * (cyc - 0.14)), y=0.8 * s1)
    f.P.add('head_dome', r=-3.0 - 0.8 * s1)

    # Exact +360 deg/loop CCW spinning brass pulley sheave!
    f.P.add('trolley_wheel', r=360.0 * u)

    # Giant oak tower shield STRICTLY VERTICAL (world tilt ~ 2.4..5.0 deg <= 6 deg!), clutched tight to chest!
    f.P.add('shield_pivot',
            r=-0.4 + 0.35 * math.sin(TAU * (cyc - 0.08)),
            x=6.5 - 0.8 * c1,
            y=4.5 + 1.0 * s2)
    f.P.add('oak_shield', r=-0.2 + 0.25 * s1)

    # Heavy hammer arm TUCKED CLOSE against rear ribs/hip (world upper arm ~ -66 deg, ZERO airplane wing!)
    f.P.add('arm_l_upper', r=-18.0 + 2.2 * math.sin(TAU * (cyc - 0.14)))
    f.P.add('arm_l_fore', r=-5.0 + 2.6 * math.sin(TAU * (cyc - 0.24)))
    f.P.add('brass_mallet', r=6.0 + 3.2 * math.sin(TAU * (cyc - 0.34)))

    # Armored boots tucked COMPACTLY downward-bent directly beneath torso (ZERO sideways frog-kick!)
    f.P.add('leg_r_thigh', r=-22.0 + 1.8 * math.sin(TAU * (cyc - 0.15)))
    f.P.add('leg_r_shin', r=46.0 + 2.4 * math.sin(TAU * (cyc - 0.26)))
    f.P.add('boot_r', r=-22.0 + 2.0 * math.sin(TAU * (cyc - 0.36)))

    f.P.add('leg_l_thigh', r=-46.0 + 1.8 * math.sin(TAU * (cyc + 0.35)))
    f.P.add('leg_l_shin', r=44.0 + 2.2 * math.sin(TAU * (cyc + 0.24)))
    f.P.add('boot_l', r=4.0 + 2.0 * math.sin(TAU * (cyc + 0.14)))

    # Faint ground shadow far below
    f.P.add('ground_shadow', x=8.0, sx=-0.26, sy=-0.36)
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, 0.24)

    # Crisp golden friction sparks streaming behind top brass pulley wheel
    pa = (cyc * 2.0) % 1.0
    pb = (cyc * 2.0 + 0.5) % 1.0
    sa_a = math.sin(math.pi * pa) ** 0.65
    sb_a = math.sin(math.pi * pb) ** 0.65
    f.P.add('slide_spark_a', r=-12.0 + 10.0 * pa, x=18.0 * pa, y=3.0 * math.sin(math.pi * pa) - 5.0 * pa, sx=-0.18 + 0.54 * pa, sy=-0.15 + 0.20 * sa_a)
    f.P.add('slide_spark_b', r=-16.0 - 8.0 * pb, x=22.0 * pb, y=-4.0 * pb + 2.4 * sb_a, sx=-0.15 + 0.50 * pb, sy=-0.20 + 0.24 * sb_a)
    _set_slot(f, 'slide_spark_a', 1.0, 0.96, 0.80, 0.95 * sa_a)
    _set_slot(f, 'slide_spark_b', 1.0, 0.88, 0.65, 0.90 * sb_a)

    f.glow['visor_glow'] = 0.58 + 0.10 * s2
    f.glow['porthole_glow'] = 0.38 + 0.08 * c1
    return f


def zipline_land(t: float) -> Frame:
    """Compact heavy landing (0.54s): vertical drop <= 12.0 px, shield slams solidly onto deck @ 0.13s with
    crisp twin dust puffs, deep knee compression absorption, smooth rise to fortress stance.
    """
    dur = 0.54
    f = Frame()
    f_idle0 = idle_loop(0.0)

    # Compact monotonic internal drop: 11.2 px (strictly <= 12.0 px!) accelerating cleanly onto deck @ 0.13s!
    drop_y = key(t, (0.00, 11.2), (0.07, 6.2), (0.13, 0.0), (0.54, 0.0))
    hang_r = key(t, (0.00, 3.8), (0.08, 1.5), (0.13, 0.0), (0.54, 0.0))
    crouch = key(t, (0.00, -3.5), (0.12, -4.0), (0.20, -21.0), (0.29, -16.5), (0.43, -2.0), (0.54, -2.4))

    sh_pel = kick_win(t, 0.13, 0.34, freq=10.0, damp=10.5)
    sh_tor = kick_win(t, 0.145, 0.38, freq=9.5, damp=9.5)
    sh_hd  = kick_win(t, 0.16, 0.42, freq=9.0, damp=8.8)

    f.P.add('hang_pivot', r=hang_r, y=drop_y)
    f.P.add('pelvis',
            r=key(t, (0.00, 0.8), (0.13, 1.5), (0.20, 4.2), (0.37, -0.5), (0.54, 0.0)) + 0.8 * sh_pel,
            x=key(t, (0.00, 2.0), (0.13, 0.0), (0.20, -4.0), (0.38, 0.8), (0.54, 0.0)),
            y=crouch)
    f.P.add('torso_prism',
            r=key(t, (0.00, -1.0), (0.13, 2.0), (0.21, 9.0), (0.38, -1.6), (0.54, 0.0)) + 1.6 * sh_tor)
    f.P.add('pauldron_l',
            r=key(t, (0.00, -1.5), (0.14, 1.5), (0.24, -5.5), (0.40, 1.5), (0.54, 0.0)),
            y=key(t, (0.00, 0.0), (0.13, 2.0), (0.23, -3.8), (0.40, 0.8), (0.54, 0.0)))
    f.P.add('head_dome',
            r=key(t, (0.00, -3.0), (0.13, 0.0), (0.23, 9.5), (0.40, -2.0), (0.54, 0.0)) - 2.0 * sh_hd,
            y=key(t, (0.00, 0.0), (0.13, 0.0), (0.21, -3.0), (0.39, 0.4), (0.54, 0.0)))
    f.P.add('trolley_bracket', r=-2.0 * sh_hd)
    f.P.add('trolley_wheel', r=key(t, (0.0, 0.0), (0.13, 108.0), (0.32, 152.0), (0.54, 152.0)) * (1.0 - ease(seg(t, 0.38, 0.54))))

    # Vertical tower shield slams bottom rim squarely onto floorboards simultaneously with both boots @ 0.13s!
    f.P.add('shield_pivot',
            r=key(t, (0.00, -0.4), (0.11, -0.2), (0.13, 0.0), (0.19, -1.8), (0.34, 0.4), (0.54, 0.0)) + 1.5 * sh_pel,
            x=key(t, (0.00, 6.5), (0.13, 0.0), (0.19, -2.0), (0.36, 0.3), (0.54, 0.0)),
            y=key(t, (0.00, 4.5), (0.13, 0.0), (0.54, 0.0)))
    f.P.add('oak_shield', y=key(t, (0.00, 0.0), (0.13, 0.0), (0.17, -1.4), (0.28, 0.3), (0.54, 0.0)))

    # Hammer arm stays TUCKED CLOSE & heavy (absorbs landing weight downward, NEVER flails backward!)
    f.P.add('arm_l_upper', r=key(t, (0.00, -18.0), (0.13, -16.0), (0.21, -24.0), (0.36, -6.0), (0.54, -3.0)))
    f.P.add('arm_l_fore', r=key(t, (0.00, -5.0), (0.13, -6.0), (0.23, -18.0), (0.38, 2.0), (0.54, -2.5)))
    f.P.add('brass_mallet', r=key(t, (0.00, 6.0), (0.13, 4.0), (0.25, -16.0), (0.40, 6.0), (0.54, 2.0)))

    # Compact bent legs drop cleanly into grounded 2-bone IK at touchdown t=0.13s!
    ik_bl = ease(seg(t, 0.08, 0.13))
    f.P.add('leg_r_thigh', r=-22.0 * (1.0 - ik_bl))
    f.P.add('leg_r_shin', r=46.0 * (1.0 - ik_bl))
    f.P.add('boot_r', r=-22.0 * (1.0 - ik_bl))
    f.P.add('leg_l_thigh', r=-46.0 * (1.0 - ik_bl))
    f.P.add('leg_l_shin', r=44.0 * (1.0 - ik_bl))
    f.P.add('boot_l', r=4.0 * (1.0 - ik_bl))
    if ik_bl > 1e-4:
        _pin_both_boots(f, bl=ik_bl)

    # Crisp twin deck dust puffs bursting outward on shield+boots slam @ 0.13s!
    du = seg(t, 0.125, 0.44)
    if 0.0 < du < 1.0:
        da = math.sin(math.pi * du) * (1.0 - 0.28 * du)
        de = ease_out(du)
        f.P.add('land_dust_l', x=-38.0 * de, y=3.2 * da, sx=-0.38 + 1.04 * de, sy=-0.38 + 0.78 * math.sin(math.pi * clamp(du * 1.15)))
        f.P.add('land_dust_r', x=36.0 * de, y=2.6 * da, sx=-0.38 + 0.96 * de, sy=-0.38 + 0.72 * math.sin(math.pi * clamp(du * 1.15)))
        _set_slot(f, 'land_dust_l', 1.0, 1.0, 1.0, 0.94 * da)
        _set_slot(f, 'land_dust_r', 1.0, 1.0, 1.0, 0.88 * da)

    sp_a = bump(t, 0.13, 0.17, 0.28)
    if sp_a > 0.005:
        f.P.add('clang_sparks_a', r=22.0 * seg(t, 0.13, 0.28), s=-0.52 + 0.50 * ease_out(seg(t, 0.13, 0.28)))
        _set_slot(f, 'clang_sparks_a', 1.0, 0.94, 0.76, 0.56 * sp_a)

    sh_s = key(t, (0.00, -0.14), (0.13, 0.0), (0.19, 0.12), (0.38, 0.0), (0.54, 0.0))
    f.P.add('ground_shadow', sx=sh_s, sy=sh_s)
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, lerp(0.54, 0.94, ease(seg(t, 0.0, 0.14))) if t < 0.28 else lerp(0.94, 0.88, seg(t, 0.28, 0.54)))

    f.glow['visor_glow'] = clamp(lerp(0.58, f_idle0.glow['visor_glow'], ease(seg(t, 0.18, dur))) + 0.26 * bump(t, 0.13, 0.18, 0.34))
    f.glow['porthole_glow'] = clamp(lerp(0.38, f_idle0.glow['porthole_glow'], ease(seg(t, 0.20, dur))) + 0.44 * bump(t, 0.13, 0.18, 0.36))

    tail = ease(seg(t, 0.42, dur))
    if tail > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, tail)
        _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, lerp(f.extra['slot_rgba']['ground_shadow'][3], f_idle0.extra['slot_rgba']['ground_shadow'][3], tail))
        f.glow['visor_glow'] = lerp(f.glow['visor_glow'], f_idle0.glow['visor_glow'], tail)
        f.glow['porthole_glow'] = lerp(f.glow['porthole_glow'], f_idle0.glow['porthole_glow'], tail)
    return f


def cast(t: float) -> Frame:
    """Forge-Clang Fortify (1.12s, cast_hit @ 0.38s & 0.70s):
    - Beat 0 (0.00-0.16s): Plants tower shield solidly down onto deck (+5 px lift-thud + crisp floor dust!).
    - Beat 1 (0.12-0.46s, cast_hit @ 0.38s): Realistic 2-joint overhead-to-cross forging arc delivering
      heavy strike #1 squarely into shield's brass porthole boss (<= 5 px) with taut rigid metallic
      shield ring (2.5-3.5 px damped shudder, ZERO jelly wobble!) + crisp sparks.
    - Beat 2 (0.46-0.96s, cast_hit @ 0.70s): Deliberate high overhead windup #2 -> decisive second forging
      strike + twin golden forge spark spray + expanding octagonal ward aura!
    - Beat 3 (0.96-1.12s): Heavy grounded settle back into idle_loop(0).
    """
    dur = 1.12
    f = Frame()
    f_idle0 = idle_loop(0.0)

    # Plant tower shield solidly down onto deck (+5 px thud @ 0.14s) + taut rigid metallic recoil (2.5-3.5 px)!
    sh_in = hold(t, 0.04, 0.14, 0.86, 1.05)
    sh_plant_y = key(t, (0.00, 0.0), (0.07, 5.2), (0.14, 0.0), (1.12, 0.0))
    # Taut high-frequency damped metallic ring (zero slow jelly wobble!)
    k1 = kick_win(t, 0.38, 0.54, freq=14.0, damp=12.5)
    k2 = kick_win(t, 0.70, 0.92, freq=13.5, damp=10.5)
    f.P.add('shield_pivot',
            r=-0.8 * sh_in + 1.2 * k1 + 1.6 * k2,
            x=8.5 * sh_in - 2.6 * abs(k1) - 3.4 * abs(k2),
            y=sh_plant_y)
    f.P.add('oak_shield', x=-1.4 * k1 - 2.0 * k2, y=-0.6 * abs(k1) - 0.9 * abs(k2))

    # Plant-down floor dust puff at t=0.14s!
    dp = seg(t, 0.135, 0.36)
    if 0.0 < dp < 1.0:
        dpa = math.sin(math.pi * dp) * 0.68
        dpe = ease_out(dp)
        f.P.add('land_dust_l', x=-26.0 * dpe, y=1.8 * dpa, sx=-0.46 + 0.76 * dpe, sy=-0.50 + 0.58 * dpa)
        f.P.add('land_dust_r', x=14.0 * dpe, y=1.5 * dpa, sx=-0.48 + 0.68 * dpe, sy=-0.52 + 0.52 * dpa)
        _set_slot(f, 'land_dust_l', 1.0, 1.0, 1.0, dpa)
        _set_slot(f, 'land_dust_r', 1.0, 1.0, 1.0, 0.85 * dpa)

    # Heavy blacksmith body drive with 2-frame hitstop plateaus at 0.38..0.41s & 0.70..0.73s!
    pel_x = key(t,
                (0.00, 0.0), (0.14, 3.5), (0.25, 6.0),
                (0.34, -10.5), (0.38, -14.2), (0.41, -14.2),
                (0.49, -1.5), (0.57, 6.5),
                (0.66, -11.0), (0.70, -14.8), (0.73, -14.8),
                (0.84, -4.5), (0.98, 1.0), (1.12, 0.0))
    pel_y = key(t,
                (0.00, -2.4), (0.14, -7.5), (0.25, -8.5),
                (0.35, -6.5), (0.38, -7.5), (0.41, -7.5),
                (0.50, -4.5), (0.58, -9.0),
                (0.66, -5.5), (0.70, -6.8), (0.73, -6.8),
                (0.84, -6.0), (0.99, -2.0), (1.12, -2.4))
    tor_r = key(t,
                (0.00, 0.0), (0.14, -4.5), (0.25, -8.5),
                (0.34, 5.2), (0.38, 7.8), (0.41, 7.8),
                (0.49, 1.2), (0.58, -9.5),
                (0.66, 5.8), (0.70, 8.5), (0.73, 8.5),
                (0.84, 3.8), (0.98, -1.0), (1.12, 0.0)) - 1.1 * k1 - 1.5 * k2
    tor_x = key(t,
                (0.00, 0.0), (0.25, 2.5), (0.38, -3.8), (0.41, -3.8),
                (0.58, 3.0), (0.70, -4.0), (0.73, -4.0), (0.96, 0.0), (1.12, 0.0))

    f.P.add('pelvis', r=0.20 * tor_r, x=pel_x, y=pel_y)
    f.P.add('torso_prism', r=tor_r, x=tor_x)
    # Pauldron hugs shoulder armor cleanly during overhead swing and absorbs impact lag!
    f.P.add('pauldron_l',
            r=key(t, (0.00, 0.0), (0.25, 18.0), (0.38, -6.0), (0.58, 20.0), (0.70, -6.5), (0.96, 0.0), (1.12, 0.0)) - 2.0 * k1 - 2.5 * k2,
            x=key(t, (0.00, 0.0), (0.25, 2.0), (0.38, -1.0), (0.58, 2.5), (0.70, -1.0), (1.12, 0.0)),
            y=key(t, (0.00, 0.0), (0.25, 4.5), (0.38, -2.5), (0.58, 5.0), (0.70, -2.8), (0.96, 0.0), (1.12, 0.0)))
    f.P.add('head_dome',
            r=-0.45 * tor_r + key(t, (0.00, 0.0), (0.25, 3.0), (0.38, 2.0), (0.58, -2.5), (0.70, 2.8), (0.94, -0.8), (1.12, 0.0)) + 1.5 * k1 + 2.0 * k2,
            x=-0.20 * tor_x + 5.5 * sh_in,
            y=2.2 * sh_in - 0.8 * abs(k1) - 1.1 * abs(k2))
    f.P.add('trolley_bracket', r=-1.8 * k1 - 2.4 * k2)
    f.P.add('trolley_wheel', r=12.0 * k1 + 18.0 * k2)

    # Realistic 2-joint OVERHEAD-TO-CROSS forging arc:
    # Elbow bends upward early during raise so hammer curls OVER shoulder (never sticking straight back!)
    # Exact flat brass mallet contact <= 5.0 px on shield brass porthole rim at BOTH 0.38s and 0.70s!
    au_r = key(t,
               (0.00, -3.0),
               (0.14, 46.0), (0.25, 92.0), (0.28, 94.0),   # Deliberate high-overhead blacksmith windup #1!
               (0.34, -18.0), (0.38, -65.5), (0.41, -65.5),  # CLANG 1 @ 0.38s (+ 2-frame hitstop!)
               (0.46, -34.0),                                # Rigid metallic rebound
               (0.55, 86.0), (0.59, 100.0),                  # Higher overhead blacksmith windup #2!
               (0.66, -20.0), (0.70, -64.0), (0.73, -64.0),  # CLANG 2 @ 0.70s (+ 2-frame hitstop!)
               (0.80, -32.0), (0.92, -8.0), (1.12, -3.0))
    af_r = key(t,
               (0.00, -2.5),
               (0.14, 92.0), (0.26, 98.0), (0.29, 96.0),     # Elbow bends compactly overhead!
               (0.35, -4.0), (0.38, -21.5), (0.41, -21.5),
               (0.46, -6.0),
               (0.56, 94.0), (0.60, 102.0),
               (0.66, -6.0), (0.70, -21.0), (0.73, -21.0),
               (0.81, -6.0), (0.94, 2.0), (1.12, -2.5))
    ml_r = key(t,
               (0.00, 2.0),
               (0.16, -22.0), (0.27, -14.0), (0.30, -8.0),   # Heavy brass mallet wrist lag overhead!
               (0.35, 16.0), (0.38, 77.5), (0.41, 77.5),     # Flat brass face perpendicular to porthole rim!
               (0.46, 40.0),
               (0.57, -18.0), (0.61, -12.0),
               (0.66, 18.0), (0.70, 76.5), (0.73, 76.5),
               (0.82, 34.0), (0.95, 6.0), (1.12, 2.0))
    f.P.add('arm_l_upper', r=au_r)
    f.P.add('arm_l_fore', r=af_r)
    f.P.add('brass_mallet', r=ml_r)

    # Crisp golden forge sparks on strike 1 (0.38s) AND twin spray on strike 2 (0.70s)!
    if 0.375 < t < 0.56:
        u1 = seg(t, 0.375, 0.56)
        a1 = math.sin(math.pi * u1) ** 0.5 * (1.0 - 0.30 * u1)
        f.P.add('clang_sparks_a', r=16.0 + 42.0 * ease_out(u1), s=-0.52 + 0.90 * ease_out(u1))
        _set_slot(f, 'clang_sparks_a', 1.0, 0.96, 0.80, a1)
    elif 0.705 < t < 0.94:
        u1b = seg(t, 0.705, 0.94)
        a1b = math.sin(math.pi * u1b) ** 0.55 * (1.0 - 0.35 * u1b) * 0.88
        f.P.add('clang_sparks_a', r=54.0 + 38.0 * ease_out(u1b), x=8.0 * ease_out(u1b), y=6.0 * ease_out(u1b), s=-0.46 + 1.05 * ease_out(u1b))
        _set_slot(f, 'clang_sparks_a', 1.0, 0.92, 0.72, a1b)

    if 0.695 < t < 0.94:
        u2 = seg(t, 0.695, 0.94)
        a2 = math.sin(math.pi * u2) ** 0.48 * (1.0 - 0.28 * u2)
        f.P.add('clang_sparks_b', r=-14.0 - 48.0 * ease_out(u2), s=-0.44 + 1.16 * ease_out(u2))
        _set_slot(f, 'clang_sparks_b', 1.0, 0.98, 0.84, a2)

    # Expanding octagonal verdigris/gold ward_ring aura!
    if 0.375 <= t < 0.62:
        wu = seg(t, 0.375, 0.62)
        wa = math.sin(math.pi * wu) * 0.62 * (1.0 - 0.25 * wu)
        f.P.add('ward_ring', r=8.0 * wu, s=-0.64 + 0.74 * ease_out(wu))
        _set_slot(f, 'ward_ring', 1.0, 0.96, 0.84, wa)
    elif 0.695 <= t <= 1.08:
        wu = seg(t, 0.695, 1.08)
        wa = (ease(seg(wu, 0.0, 0.14)) * (1.0 - ease_in(seg(wu, 0.40, 1.0)))) * 0.98
        f.P.add('ward_ring', r=-12.0 * ease_out(wu), s=-0.56 + 1.18 * ease_out(wu))
        _set_slot(f, 'ward_ring', 1.0, 1.0, 0.96, wa)

    fl1 = bump(t, 0.37, 0.41, 0.58)
    fl2 = bump(t, 0.69, 0.74, 1.04)
    f.glow['porthole_glow'] = clamp(f_idle0.glow['porthole_glow'] + 0.68 * fl1 + 0.90 * fl2)
    f.glow['visor_glow'] = clamp(f_idle0.glow['visor_glow'] + 0.42 * fl1 + 0.62 * fl2)

    f.P.add('ground_shadow', x=0.35 * pel_x, sx=0.04 * (fl1 + fl2))
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, 0.88 + 0.07 * (fl1 + fl2 * 0.6))
    _pin_both_boots(f)

    env = ease(seg(t, 0.0, 0.06)) * (1.0 - ease(seg(t, 1.00, dur)))
    if env < 1.0:
        f.P = blend_poses(f_idle0.P, f.P, env)
        f.glow['visor_glow'] = lerp(f_idle0.glow['visor_glow'], f.glow['visor_glow'], env)
        f.glow['porthole_glow'] = lerp(f_idle0.glow['porthole_glow'], f.glow['porthole_glow'], env)
        _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, lerp(f_idle0.extra['slot_rgba']['ground_shadow'][3], f.extra['slot_rgba']['ground_shadow'][3], env))
    return f


def attack(t: float) -> Frame:
    """Heavy Shoulder-First Vertical Tower-Shield Ram (1.02s, hit @ 0.44s):
    - Lower COG (-14 px rear-boot brace) -> DRIVE HEAVILY FORWARD (-32 px Spine) shoulder-first behind
      the vertical oak tower shield with rear leg extending forcefully off deck!
    - Hammer arm TUCKED TIGHT against rear hip/ribs throughout the ENTIRE ram (ZERO airplane wing!).
    - Crisp 2-frame impact hitstop (0.44..0.475s) + floor scuff dust + weighty grounded step-back recovery.
    """
    dur = 1.02
    f = Frame()
    f_idle0 = idle_loop(0.0)

    k_hit = kick_win(t, 0.47, 0.72, freq=12.0, damp=10.0)

    # Rear-boot brace (+12 px back, -14 px down) -> heavy forward drive (-32 px Spine) + 2-frame hitstop (0.44..0.475s)!
    pel_x = key(t,
                (0.00, 0.0), (0.14, 9.0), (0.25, 13.0), (0.29, 12.0),
                (0.37, -12.0), (0.44, -32.5), (0.475, -32.5), (0.55, -28.0),
                (0.68, -20.0), (0.86, -3.0), (0.95, 1.0), (1.02, 0.0)) + 2.2 * k_hit
    pel_y = key(t,
                (0.00, -2.4), (0.14, -10.5), (0.25, -16.5), (0.29, -15.5),
                (0.38, -6.0), (0.44, -5.0), (0.475, -5.0), (0.55, -10.5),
                (0.74, -10.0), (0.89, -1.6), (1.02, -2.4))
    tor_r = key(t,
                (0.00, 0.0), (0.25, -7.5), (0.37, 4.5),
                (0.44, 11.5), (0.475, 11.5), (0.56, 8.5), (0.76, 2.5), (1.02, 0.0)) - 1.6 * k_hit

    f.P.add('pelvis', r=0.24 * tor_r, x=pel_x, y=pel_y)
    f.P.add('torso_prism', r=tor_r, x=key(t, (0.00, 0.0), (0.25, 3.0), (0.44, -4.5), (0.475, -4.5), (0.76, 0.0), (1.02, 0.0)))
    f.P.add('pauldron_l',
            r=key(t, (0.00, 0.0), (0.25, -4.0), (0.44, -8.0), (0.475, -8.0), (0.76, 0.0), (1.02, 0.0)) - 1.5 * k_hit,
            y=key(t, (0.00, 0.0), (0.25, -2.0), (0.44, -3.0), (0.76, 0.0), (1.02, 0.0)))
    f.P.add('head_dome',
            r=key(t, (0.00, 0.0), (0.25, 5.5), (0.44, -6.5), (0.475, -6.5), (0.58, -2.5), (1.02, 0.0)) + 1.8 * k_hit,
            y=key(t, (0.00, 0.0), (0.25, -3.5), (0.44, -1.5), (1.02, 0.0)))
    f.P.add('trolley_bracket', r=-2.2 * k_hit)

    # Vertical oak tower shield drives HEAVILY forward (-38 px Spine) staying formidable & upright!
    sh_x = key(t,
               (0.00, 0.0), (0.25, 11.0), (0.29, 10.0),
               (0.37, -15.0), (0.44, -38.5), (0.475, -38.5), (0.55, -34.0),
               (0.68, -23.5), (0.86, -3.5), (1.02, 0.0)) + 2.6 * k_hit
    sh_y = key(t,
               (0.00, 0.0), (0.25, 0.5),
               (0.38, 4.5), (0.44, 2.5), (0.475, 2.5), (0.56, 0.0), (1.02, 0.0))
    sh_r = key(t,
               (0.00, 0.0), (0.25, -3.8),
               (0.38, 3.2), (0.44, 5.5), (0.475, 5.5), (0.56, 3.8),
               (0.76, 1.0), (1.02, 0.0)) - 2.0 * k_hit
    f.P.add('shield_pivot', r=sh_r, x=sh_x, y=sh_y)

    # ANTI-GOOFY HAMMER ARM: TUCKED TIGHT AGAINST REAR HIP/RIBS THROUGH THE ENTIRE RAM!
    # At hit (tor+pel = +14.3 deg): arm_l_upper = -28 deg => world = -51.7 + 14.3 - 28 = -65.4 deg (TIGHT TO RIBS!)
    f.P.add('arm_l_upper', r=key(t, (0.00, -3.0), (0.25, -18.0), (0.44, -28.0), (0.475, -28.0), (0.58, -22.0), (0.86, -6.0), (1.02, -3.0)))
    f.P.add('arm_l_fore', r=key(t, (0.00, -2.5), (0.26, -12.0), (0.44, -14.0), (0.475, -14.0), (0.60, -10.0), (0.88, -4.0), (1.02, -2.5)))
    f.P.add('brass_mallet', r=key(t, (0.00, 2.0), (0.27, 10.0), (0.44, 18.0), (0.475, 18.0), (0.62, 12.0), (0.90, 4.0), (1.02, 2.0)))

    # Dynamic armored drive footwork:
    # Front boot steps forward aggressively (-28 px) and stomps planted;
    # Rear leg extends forcefully driving off the deck (toe-off lift + heel angle) before planting back!
    fr_dx = key(t, (0.00, 0.0), (0.27, 0.0), (0.42, -28.0), (0.65, -28.0), (0.86, 0.0), (1.02, 0.0))
    fr_dy = 6.5 * bump(t, 0.27, 0.34, 0.42) + 5.5 * bump(t, 0.65, 0.75, 0.86)
    fr_rr = 8.0 * bump(t, 0.27, 0.34, 0.42) - 5.0 * bump(t, 0.65, 0.75, 0.86)

    rl_dx = key(t, (0.00, 0.0), (0.31, 0.0), (0.44, -14.0), (0.475, -14.0), (0.68, -14.0), (0.90, 0.0), (1.02, 0.0))
    rl_dy = 7.5 * bump(t, 0.32, 0.42, 0.54) + 4.5 * bump(t, 0.68, 0.79, 0.90)
    rl_rot = -22.0 * bump(t, 0.32, 0.43, 0.54)
    _pin_both_boots(f, dr=(fr_dx, fr_dy), dl=(rl_dx, rl_dy), rr=fr_rr, rl=rl_rot)

    # Bold angular cream-gold shield_bash_wave sweeping left across oak shield face!
    wu = seg(t, 0.415, 0.67)
    if 0.0 < wu < 1.0:
        wa = ease(seg(wu, 0.0, 0.14)) * (1.0 - ease_in(seg(wu, 0.36, 1.0)))
        we = ease_out(wu)
        f.P.add('shield_bash_wave', x=-38.0 * we, sx=-0.42 + 0.76 * we, sy=-0.22 + 0.42 * we)
        _set_slot(f, 'shield_bash_wave', 1.0, 1.0, 0.96, 0.98 * wa)

    # Floor scuff dust under front shield rim & driving rear boot!
    du = seg(t, 0.40, 0.70)
    if 0.0 < du < 1.0:
        da = math.sin(math.pi * du) * 0.86
        de = ease_out(du)
        f.P.add('land_dust_l', x=-44.0 - 28.0 * de, sx=-0.32 + 0.82 * de, sy=-0.40 + 0.62 * da)
        _set_slot(f, 'land_dust_l', 1.0, 1.0, 1.0, da)
    du_r = seg(t, 0.33, 0.60)
    if 0.0 < du_r < 1.0:
        dar = math.sin(math.pi * du_r) * 0.76
        der = ease_out(du_r)
        f.P.add('land_dust_r', x=46.0 + 26.0 * der, sx=-0.35 + 0.70 * der, sy=-0.42 + 0.54 * dar)
        _set_slot(f, 'land_dust_r', 1.0, 1.0, 1.0, dar)

    f.P.add('ground_shadow', x=0.70 * pel_x, sx=0.09 * bump(t, 0.32, 0.44, 0.68))
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, 0.90)

    flare = bump(t, 0.36, 0.44, 0.66)
    f.glow['visor_glow'] = clamp(f_idle0.glow['visor_glow'] + 0.76 * flare)
    f.glow['porthole_glow'] = clamp(f_idle0.glow['porthole_glow'] + 0.60 * flare)

    env = ease(seg(t, 0.0, 0.07)) * (1.0 - ease(seg(t, 0.93, dur)))
    if env < 1.0:
        f.P = blend_poses(f_idle0.P, f.P, env)
        f.glow['visor_glow'] = lerp(f_idle0.glow['visor_glow'], f.glow['visor_glow'], env)
        f.glow['porthole_glow'] = lerp(f_idle0.glow['porthole_glow'], f.glow['porthole_glow'], env)
        _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, lerp(f_idle0.extra['slot_rgba']['ground_shadow'][3], f.extra['slot_rgba']['ground_shadow'][3], env))
    return f


def hurt(t: float) -> Frame:
    """Rock-solid armored brace recoil (0.44s): absorbs blow behind oak shield, mallet stays tucked heavy."""
    dur = 0.44
    f = Frame()
    f_idle0 = idle_loop(0.0)
    imp = bump(t, 0.0, 0.075, 0.38)
    rat = kick_win(t, 0.04, 0.40, freq=14.0, damp=8.0)

    f.P.add('shield_pivot', r=-4.8 * imp + 2.0 * rat, x=10.5 * imp + 1.8 * rat)
    f.P.add('pelvis', r=-2.2 * imp, x=7.5 * imp, y=-2.4 - 8.2 * imp)
    f.P.add('torso_prism', r=-5.8 * imp - 1.6 * rat)
    f.P.add('pauldron_l', r=-3.5 * imp + 2.5 * rat, y=-1.8 * imp)
    f.P.add('head_dome', r=-5.0 * imp + 2.8 * rat, y=-2.2 * imp)
    f.P.add('trolley_wheel', r=18.0 * rat)
    # Hammer arm braces heavy & low (NEVER flails backward like an airplane wing!)
    f.P.add('arm_l_upper', r=-3.0 - 8.0 * imp + 3.0 * rat)
    f.P.add('arm_l_fore', r=-2.5 - 6.0 * imp - 4.0 * rat)
    f.P.add('brass_mallet', r=2.0 + 10.0 * imp + 6.0 * rat)

    flicker = 0.5 + 0.5 * math.sin(TAU * 18.0 * t)
    f.glow['visor_glow'] = clamp(lerp(f_idle0.glow['visor_glow'], 0.06 + 0.74 * flicker, imp))
    f.glow['porthole_glow'] = clamp(f_idle0.glow['porthole_glow'] * (1.0 - 0.5 * imp) + 0.38 * abs(rat))
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, 0.88 + 0.06 * imp)
    _pin_both_boots(f)

    hf = bump(t, 0.0, 0.04, 0.14)
    f.tint = (1.0, 1.0 - 0.08 * hf, 1.0 - 0.12 * hf, 1.0)

    env = ease(seg(t, 0.0, 0.03)) * (1.0 - ease(seg(t, 0.36, dur)))
    if env < 1.0:
        f.P = blend_poses(f_idle0.P, f.P, env)
        f.glow['visor_glow'] = lerp(f_idle0.glow['visor_glow'], f.glow['visor_glow'], env)
        f.glow['porthole_glow'] = lerp(f_idle0.glow['porthole_glow'], f.glow['porthole_glow'], env)
        _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, lerp(f_idle0.extra['slot_rgba']['ground_shadow'][3], f.extra['slot_rgba']['ground_shadow'][3], env))
    return f


def die(t: float) -> Frame:
    """Heavy Iron Tonnage Collapse (1.18s) — Solid Grounded Mechanical Wreck, ZERO spider legs, ZERO floating limbs!
    - Stage 1 (0.00-0.38s): Visor & porthole sputter dark (0.0000 by 0.44s); BOTH knees buckle directly
      beneath the torso dropping straight down onto the carpet @ 0.34s with crisp dust puff!
    - Stage 2 (0.38-0.72s): Tall oak tower shield tips forward slamming flat onto carpet @ 0.62s with
      real impact dust & muted heavy rebound (84 -> 79.5 -> 83.5 deg).
    - Stage 3 (0.60-1.18s): Armored torso slumps heavily forward resting solidly ONTO THE BACK OF THE
      FALLEN SHIELD, both legs folded compactly ON the carpet (no leg sticking in air!), and hammer arm
      drops solidly onto the fallen shield/carpet STILL gripping the brass mallet!
    """
    f = Frame()
    f_idle0 = idle_loop(0.0)

    # Visor & porthole sputter and die cleanly to EXACT 0.0000 by t=0.44s!
    sputter = (0.5 + 0.5 * math.sin(TAU * 16.0 * t)) * bump(t, 0.04, 0.14, 0.30)
    fade_glow = 1.0 - ease(seg(t, 0.10, 0.42))
    f.glow['visor_glow'] = clamp(f_idle0.glow['visor_glow'] * fade_glow + 0.36 * sputter) if t < 0.44 else 0.0
    f.glow['porthole_glow'] = clamp(f_idle0.glow['porthole_glow'] * fade_glow + 0.26 * sputter) if t < 0.44 else 0.0

    # Oak tower shield tips forward slamming flat onto carpet @ 0.62s w/ heavy muted rebound!
    sh_tip = key(t,
                 (0.00, 0.0), (0.14, -3.5), (0.34, -1.0), (0.42, 6.0),
                 (0.54, 48.0), (0.62, 84.5),
                 (0.69, 79.5), (0.78, 84.0), (0.86, 82.8), (0.94, 83.5), (1.18, 83.5))
    sh_dx = key(t, (0.00, 0.0), (0.34, -2.0), (0.62, -10.0), (1.18, -10.0))
    sh_dy = key(t, (0.00, 0.0), (0.62, 5.0), (1.18, 5.0))
    f.P.add('shield_pivot', r=sh_tip, x=sh_dx, y=sh_dy)

    # Stage 1 (0.34s): knees buckle directly beneath pelvis ->
    # Stage 2/3 (0.62..0.90s): torso & helmet slump heavily forward resting solidly ONTO BACK OF FALLEN SHIELD!
    pel_y = key(t,
                (0.00, -2.4), (0.12, -8.0), (0.34, -33.0), (0.44, -33.0),
                (0.64, -40.5), (0.78, -43.0), (0.86, -41.5), (0.95, -42.8), (1.18, -42.8))
    pel_x = key(t, (0.00, 0.0), (0.14, 5.0), (0.34, -4.0), (0.46, -6.0), (0.78, -22.0), (1.18, -22.0))
    pel_r = key(t, (0.00, 0.0), (0.14, -3.0), (0.34, 8.0), (0.46, 9.5), (0.80, 20.0), (1.18, 20.0))
    tor_r = key(t,
                (0.00, 0.0), (0.14, -6.0), (0.34, 14.0), (0.45, 13.0),
                (0.68, 32.0), (0.80, 42.0), (0.89, 39.0), (0.98, 41.0), (1.18, 41.0))
    hd_r = key(t,
               (0.00, 0.0), (0.14, -7.0), (0.36, 15.0), (0.47, 14.0),
               (0.82, 18.0), (0.92, 15.0), (1.02, 17.0), (1.18, 17.0))

    f.P.add('pelvis', r=pel_r, x=pel_x, y=pel_y)
    f.P.add('torso_prism', r=tor_r)
    f.P.add('pauldron_l', r=key(t, (0.0, 0.0), (0.34, -5.0), (0.80, -10.0), (1.18, -10.0)),
            y=key(t, (0.0, 0.0), (0.34, -2.0), (0.80, -4.0), (1.18, -4.0)))
    f.P.add('head_dome', r=hd_r, y=key(t, (0.0, 0.0), (0.34, -2.0), (0.80, -3.0), (1.18, -3.0)))
    f.P.add('trolley_wheel', r=key(t, (0.0, 0.0), (0.34, 20.0), (0.76, 58.0), (0.98, 48.0), (1.18, 48.0)))

    # Supporting shield arm folds down neatly behind slumped chest onto shield back
    f.extra['track_shield_arm'] = False
    f.P.add('arm_r_shield', r=key(t, (0.0, 0.0), (0.34, -8.0), (0.64, -16.0), (0.84, -22.0), (1.18, -22.0)))

    # BOTH knees buckle DIRECTLY beneath torso & fold compactly ON the carpet (ZERO spider legs in air!)
    ik_bl = 1.0 - ease(seg(t, 0.30, 0.56))
    f.P.add('leg_r_thigh', r=key(t, (0.0, 0.0), (0.34, -36.0), (0.78, -55.0), (1.18, -55.0)))
    f.P.add('leg_r_shin',  r=key(t, (0.0, 0.0), (0.34, 72.0),  (0.78, 114.0), (1.18, 114.0)))
    f.P.add('boot_r',      r=key(t, (0.0, 0.0), (0.34, -42.0), (0.78, -62.0), (1.18, -62.0)))
    f.P.add('leg_l_thigh', r=key(t, (0.0, 0.0), (0.34, -28.0), (0.78, -46.0), (1.18, -46.0)))
    f.P.add('leg_l_shin',  r=key(t, (0.0, 0.0), (0.34, 62.0),  (0.78, 108.0), (1.18, 108.0)))
    f.P.add('boot_l',      r=key(t, (0.0, 0.0), (0.34, -38.0), (0.78, -78.0), (1.18, -78.0)))
    if ik_bl > 1e-4:
        _pin_both_boots(f, bl=ik_bl)

    # Hammer arm slumps heavily downward onto the fallen shield edge / carpet STILL solidly gripping mallet!
    f.P.add('arm_l_upper', r=key(t, (0.00, -3.0), (0.14, -8.0), (0.34, -28.0), (0.62, -52.0), (0.80, -72.0), (0.90, -69.0), (1.18, -71.0)))
    f.P.add('arm_l_fore',  r=key(t, (0.00, -2.5), (0.14, -6.0), (0.36, -12.0), (0.62, -16.0), (0.80, -18.0), (1.18, -18.0)))
    f.P.add('brass_mallet', r=key(t, (0.00, 2.0), (0.36, 10.0), (0.80, 14.0), (0.90, 10.0), (1.00, 13.0), (1.18, 13.0)))

    # Knee-buckle dust puff @ 0.34s + BIG oak tower shield slam dust burst @ 0.62s!
    if 0.33 < t < 0.54:
        du1 = seg(t, 0.33, 0.54)
        da1 = math.sin(math.pi * du1) * 0.56
        de1 = ease_out(du1)
        f.P.add('land_dust_r', x=18.0 + 22.0 * de1, sx=-0.45 + 0.65 * de1, sy=-0.48 + 0.50 * da1)
        _set_slot(f, 'land_dust_r', 1.0, 1.0, 1.0, da1)
    if 0.60 < t < 1.00:
        du2 = seg(t, 0.60, 1.00)
        da2 = math.sin(math.pi * du2) * (1.0 - 0.28 * du2)
        de2 = ease_out(du2)
        f.P.add('land_dust_l', x=-128.0 - 50.0 * de2, sx=-0.15 + 1.12 * de2, sy=-0.28 + 0.84 * da2)
        f.P.add('land_dust_r', x=-26.0 + 36.0 * de2, sx=-0.20 + 0.96 * de2, sy=-0.32 + 0.70 * da2)
        _set_slot(f, 'land_dust_l', 1.0, 1.0, 1.0, 0.92 * da2)
        _set_slot(f, 'land_dust_r', 1.0, 1.0, 1.0, 0.84 * da2)

    sh_sp = ease(seg(t, 0.38, 0.78))
    f.P.add('ground_shadow', x=-54.0 * sh_sp, sx=0.32 * sh_sp, sy=0.04 * sh_sp)
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, lerp(0.88, 0.93, sh_sp))

    dim = ease(seg(t, 0.26, 0.96))
    f.tint = (lerp(1.0, 0.68, dim), lerp(1.0, 0.70, dim), lerp(1.0, 0.73, dim), 1.0)

    s_env = ease(seg(t, 0.0, 0.05))
    if s_env < 1.0:
        f.P = blend_poses(f_idle0.P, f.P, s_env)
        f.glow['visor_glow'] = lerp(f_idle0.glow['visor_glow'], f.glow['visor_glow'], s_env)
        f.glow['porthole_glow'] = lerp(f_idle0.glow['porthole_glow'], f.glow['porthole_glow'], s_env)
        _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, lerp(f_idle0.extra['slot_rgba']['ground_shadow'][3], f.extra['slot_rgba']['ground_shadow'][3], s_env))
    return f


def power_up(t: float) -> Frame:
    """Single deliberate overhead-to-cross forge-clang + beacon ward ring (0.82s, cast_hit @ 0.36s)."""
    dur = 0.82
    f = Frame()
    f_idle0 = idle_loop(0.0)
    sh_in = hold(t, 0.05, 0.16, 0.58, 0.76)
    kh = kick_win(t, 0.36, 0.64, freq=13.5, damp=10.5)

    f.P.add('shield_pivot', r=-1.0 * sh_in + 1.5 * kh, x=8.5 * sh_in - 3.0 * abs(kh))
    f.P.add('oak_shield', x=-1.8 * kh, y=-0.8 * abs(kh))
    tor_r = key(t, (0.00, 0.0), (0.21, -8.5), (0.32, 5.5), (0.36, 8.2), (0.39, 8.2), (0.54, 3.0), (0.82, 0.0)) - 1.4 * kh
    pel_x = key(t, (0.00, 0.0), (0.21, 5.5), (0.36, -14.2), (0.39, -14.2), (0.60, -3.0), (0.82, 0.0))
    f.P.add('pelvis', r=0.20 * tor_r, x=pel_x, y=key(t, (0.00, -2.4), (0.21, -8.5), (0.36, -7.2), (0.62, -2.0), (0.82, -2.4)))
    f.P.add('torso_prism', r=tor_r, x=key(t, (0.0, 0.0), (0.21, 2.5), (0.36, -3.8), (0.82, 0.0)))
    f.P.add('pauldron_l', r=key(t, (0.0, 0.0), (0.21, 10.0), (0.36, -6.0), (0.72, 0.0), (0.82, 0.0)),
            y=key(t, (0.0, 0.0), (0.21, 4.5), (0.36, -2.5), (0.82, 0.0)))
    f.P.add('head_dome', r=-0.42 * tor_r + 1.8 * kh)
    f.P.add('trolley_wheel', r=16.0 * kh)

    f.P.add('arm_l_upper', r=key(t, (0.00, -3.0), (0.12, 46.0), (0.22, 92.0), (0.32, -18.0), (0.36, -65.0), (0.39, -65.0), (0.50, -28.0), (0.70, -6.0), (0.82, -3.0)))
    f.P.add('arm_l_fore', r=key(t, (0.00, -2.5), (0.12, 92.0), (0.23, 98.0), (0.33, -4.0), (0.36, -21.5), (0.39, -21.5), (0.50, -6.0), (0.82, -2.5)))
    f.P.add('brass_mallet', r=key(t, (0.00, 2.0), (0.14, -20.0), (0.24, -12.0), (0.33, 16.0), (0.36, 77.0), (0.39, 77.0), (0.52, 30.0), (0.82, 2.0)))

    u1 = seg(t, 0.355, 0.60)
    if 0.0 < u1 < 1.0:
        a1 = math.sin(math.pi * u1) ** 0.5
        f.P.add('clang_sparks_a', r=38.0 * ease_out(u1), s=-0.48 + 1.02 * ease_out(u1))
        _set_slot(f, 'clang_sparks_a', 1.0, 0.98, 0.82, a1)

    wu = seg(t, 0.355, 0.76)
    if 0.0 < wu < 1.0:
        wa = ease(seg(wu, 0.0, 0.14)) * (1.0 - ease_in(seg(wu, 0.38, 1.0))) * 0.95
        f.P.add('ward_ring', r=-10.0 * ease_out(wu), s=-0.56 + 1.12 * ease_out(wu))
        _set_slot(f, 'ward_ring', 1.0, 1.0, 0.96, wa)

    fl = bump(t, 0.34, 0.40, 0.74)
    f.glow['porthole_glow'] = clamp(f_idle0.glow['porthole_glow'] + 0.86 * fl)
    f.glow['visor_glow'] = clamp(f_idle0.glow['visor_glow'] + 0.66 * fl)
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, 0.88 + 0.06 * fl)
    _pin_both_boots(f)

    env = ease(seg(t, 0.0, 0.06)) * (1.0 - ease(seg(t, 0.74, dur)))
    if env < 1.0:
        f.P = blend_poses(f_idle0.P, f.P, env)
        f.glow['visor_glow'] = lerp(f_idle0.glow['visor_glow'], f.glow['visor_glow'], env)
        f.glow['porthole_glow'] = lerp(f_idle0.glow['porthole_glow'], f.glow['porthole_glow'], env)
        _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, lerp(f_idle0.extra['slot_rgba']['ground_shadow'][3], f.extra['slot_rgba']['ground_shadow'][3], env))
    return f


def summon(t: float) -> Frame:
    """Heavy shield stomp & visor ignition arrival (0.76s, hammer tucked close)."""
    dur = 0.76
    f = Frame()
    f_idle0 = idle_loop(0.0)
    stomp = key(t, (0.00, 11.5), (0.15, 0.0), (0.76, 0.0))
    crouch = key(t, (0.00, -4.0), (0.15, -3.0), (0.24, -18.5), (0.44, -1.8), (0.76, -2.4))
    kj = kick_win(t, 0.15, 0.48, freq=10.5, damp=9.0)

    f.P.add('hang_pivot', y=stomp)
    f.P.add('pelvis', y=crouch)
    f.P.add('torso_prism', r=key(t, (0.0, -3.0), (0.24, 7.5), (0.48, -1.5), (0.76, 0.0)) + 1.4 * kj)
    f.P.add('pauldron_l', r=key(t, (0.0, -2.0), (0.26, -5.0), (0.50, 1.2), (0.76, 0.0)), y=key(t, (0.0, 2.0), (0.25, -3.5), (0.76, 0.0)))
    f.P.add('head_dome', r=key(t, (0.0, 5.0), (0.25, 9.0), (0.50, -2.2), (0.76, 0.0)) - 1.6 * kj)
    f.P.add('shield_pivot', r=1.5 * kj, y=key(t, (0.0, 4.0), (0.15, 0.0), (0.76, 0.0)))
    f.P.add('arm_l_upper', r=key(t, (0.0, -16.0), (0.26, -22.0), (0.50, -6.0), (0.76, -3.0)))
    f.P.add('arm_l_fore', r=key(t, (0.0, -6.0), (0.28, -14.0), (0.52, -4.0), (0.76, -2.5)))
    f.P.add('brass_mallet', r=key(t, (0.0, 6.0), (0.30, -10.0), (0.54, 4.0), (0.76, 2.0)))

    if t >= 0.13:
        _pin_both_boots(f, bl=ease(seg(t, 0.13, 0.16)))

    du = seg(t, 0.145, 0.50)
    if 0.0 < du < 1.0:
        da = math.sin(math.pi * du) * 0.88
        de = ease_out(du)
        f.P.add('land_dust_l', x=-36.0 * de, sx=-0.38 + 0.94 * de, sy=-0.38 + 0.72 * da)
        f.P.add('land_dust_r', x=36.0 * de, sx=-0.38 + 0.88 * de, sy=-0.38 + 0.66 * da)
        _set_slot(f, 'land_dust_l', 1.0, 1.0, 1.0, da)
        _set_slot(f, 'land_dust_r', 1.0, 1.0, 1.0, da)

    ign = bump(t, 0.18, 0.34, 0.68)
    f.glow['visor_glow'] = clamp(lerp(0.0, f_idle0.glow['visor_glow'], ease(seg(t, 0.0, 0.32))) + 0.65 * ign)
    f.glow['porthole_glow'] = clamp(lerp(0.0, f_idle0.glow['porthole_glow'], ease(seg(t, 0.0, 0.34))) + 0.58 * ign)
    fade_in = ease(seg(t, 0.0, 0.16))
    f.tint = (1.0, 1.0, 1.0, fade_in)
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, lerp(0.38, 0.88, ease(seg(t, 0.0, 0.24))))

    tail = ease(seg(t, 0.62, dur))
    if tail > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, tail)
        f.glow['visor_glow'] = lerp(f.glow['visor_glow'], f_idle0.glow['visor_glow'], tail)
        f.glow['porthole_glow'] = lerp(f.glow['porthole_glow'], f_idle0.glow['porthole_glow'], tail)
        _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, lerp(f.extra['slot_rgba']['ground_shadow'][3], f_idle0.extra['slot_rgba']['ground_shadow'][3], tail))
    return f


def revive(t: float) -> Frame:
    """Exact die(end) -> re-ignite visor, hoist tower shield & brass mallet -> idle_loop(0) (0.88s)."""
    dur = 0.88
    f_dead = die(ANIMS['die'][0])
    f_idle0 = idle_loop(0.0)
    w = ease(seg(t, 0.0, dur))
    f = Frame()
    f.P = blend_poses(f_dead.P, f_idle0.P, w)
    heave = bump(t, 0.20, 0.54, 0.82)
    f.P.add('torso_prism', r=-5.0 * heave)
    f.P.add('head_dome', r=5.5 * heave)
    f.extra['track_shield_arm'] = (t > 0.54)
    if t > 0.50:
        _pin_both_boots(f, bl=ease(seg(t, 0.50, 0.70)))
    ign = bump(t, 0.14, 0.38, 0.80)
    f.glow['visor_glow'] = clamp(lerp(0.0, f_idle0.glow['visor_glow'], w) + 0.58 * ign)
    f.glow['porthole_glow'] = clamp(lerp(0.0, f_idle0.glow['porthole_glow'], w) + 0.52 * ign)
    f.tint = tuple(lerp(f_dead.tint[i], 1.0, w) for i in range(4))
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, lerp(0.93, f_idle0.extra['slot_rgba']['ground_shadow'][3], w))
    return f


FUNCS = {
    'idle_loop': idle_loop,
    'zipline_slide': zipline_slide,
    'zipline_land': zipline_land,
    'cast': cast,
    'attack': attack,
    'hurt': hurt,
    'die': die,
    'power_up': power_up,
    'summon': summon,
    'revive': revive,
}
