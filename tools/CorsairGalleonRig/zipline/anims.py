"""Weighty V3 anti-goofy mechanical & wrench-tear collapse animations for corsair_zipline
(滑索锚座 / Zipline Anchor — 166px).

V3 Improvements:
- ZERO blinking clipart star on the lamp: `signal_glow` is now a subtle warm atmospheric lantern
  halo hugging the glass dome; `spark_c` is fine tangential brass sparks flicking off the drum!
- ZERO floating symmetrical detached claw triangles in `die`: Asymmetric Heavy Wrench-Tear
  Collapse snaps `cable_ring` off first (0.08s) -> rear claws wrench free asynchronously while
  front claws stay hinged/crumpled under the heavy riveted iron turret pitching sideways &
  slamming onto the sill (0.38s) with rising steam puffs, while the sheared 6-spoke brass flywheel
  tumbles and bounces twice cleanly along the sill (y=0) before fading to alpha == 0.0000!
- Real heavy taut cable tension in `idle_loop` (2.40s ocean swell cadence): turret strains
  2.5..3.5 deg upward-toward-ship while all 4 claws stay 100% bolted (0.0000px drift), 2.5D
  6-spoke flywheel creaks in tiny ratcheting tension ticks.
- Heavy loaded `summon` (+4.5 deg cable-load strain, smooth fast flywheel spin with fine brass
  sparks & metallic glint, crisp brake recoil on rider dismount).
- Tactile heavy cast-iron jolt + ratchet lock + metallic shudder in `attack`/`power_up`/`hurt`.
"""
from __future__ import annotations

import math
import rigdef
from rigutil import (
    Frame, TAU, ballistic_bounce, blend_poses, bump, clamp, ease, ease_in, ease_out,
    hold, key, kick_win, lerp, pkey, seg,
)

ANIMS: dict[str, tuple[float, bool]] = {
    'idle_loop': (2.40, True),
    'summon':    (1.05, False),
    'hurt':      (0.44, False),
    'die':       (1.15, False),
    'attack':    (0.74, False),
    'cast':      (1.05, False),
    'power_up':  (0.78, False),
    'revive':    (0.80, False),
}

EVENTS: dict[str, list[tuple[str, float]]] = {
    'summon': [('summon_release', 0.48)],
    'cast':   [('summon_release', 0.48)],
    'attack': [('hit', 0.34)],
    'die':    [('snap', 0.08)],
}

_CLAW_TIPS = {
    'claw_back_l':  (53.0,  776.0),
    'claw_back_r':  (481.5, 755.0),
    'claw_front_l': (200.0, 855.0),
    'claw_front_r': (676.0, 822.0),
}


def _hide_vfx(sr: dict) -> None:
    for s in ('spark_a', 'spark_b', 'spark_c', 'smoke_a', 'smoke_b', 'bolt_shard_a', 'bolt_shard_b'):
        sr[s] = (1.0, 1.0, 1.0, 0.0)


def _S(pt: tuple[float, float]) -> tuple[float, float]:
    return (
        (pt[0] - rigdef.ORIGIN[0]) * rigdef.WORLD_SCALE,
        (rigdef.ORIGIN[1] - pt[1]) * rigdef.WORLD_SCALE,
    )


def _ped_world_pt(ped_r_deg: float, ped_dx: float, ped_dy: float, child_src: tuple[float, float]) -> tuple[float, float]:
    """Compute exact Spine world (x, y) of a child point rigid-mounted on `pedestal_body`."""
    px0, py0 = _S((356.0, 560.0))
    cx0, cy0 = _S(child_src)
    lx, ly = cx0 - px0, cy0 - py0
    th = math.radians(ped_r_deg)
    ct, st = math.cos(th), math.sin(th)
    wx = (px0 + ped_dx) + ct * lx - st * ly
    wy = (py0 + ped_dy) + st * lx + ct * ly
    return wx, wy


def _hinge_claw_to_socket(
    f: Frame,
    cname: str,
    ped_r: float,
    ped_dx: float,
    ped_dy: float,
    sock_src: tuple[float, float],
    world_rot: float,
    blend: float,
    extra_dx: float = 0.0,
    extra_dy: float = 0.0,
) -> None:
    """Smoothly hinge a claw bone so its upper socket tracks `pedestal_body` with zero detachment."""
    w = clamp(blend)
    if w <= 1e-4:
        return
    sx0, sy0 = _S(_CLAW_TIPS[cname])
    sock_x, sock_y = _S(sock_src)
    wsx, wsy = _ped_world_pt(ped_r, ped_dx, ped_dy, sock_src)
    wsx += extra_dx
    wsy += extra_dy
    th = math.radians(world_rot)
    ct, st = math.cos(th), math.sin(th)
    vx, vy = sx0 - sock_x, sy0 - sock_y
    nx = wsx + ct * vx - st * vy
    ny = wsy + st * vx + ct * vy
    f.P.add(cname, r=world_rot * w, x=(nx - sx0) * w, y=(ny - sy0) * w)


def _apply_spark_burst(
    f: Frame, sr: dict, t: float, t0: float, dur: float, bone: str, slot: str,
    vx: float, vy: float, rot0: float, spin: float, sc0: float = 0.72,
    x_start: float = 0.0, y_start: float = 0.0,
) -> None:
    if t < t0 or t > t0 + dur:
        sr[slot] = (1.0, 1.0, 1.0, 0.0)
        return
    p = (t - t0) / dur
    env = ease_out(min(1.0, p * 5.0)) * (1.0 - ease_in(clamp((p - 0.22) / 0.78)))
    x = x_start + vx * ease_out(p)
    y = y_start + vy * p - 24.0 * p * p
    s = sc0 * (0.52 + 0.62 * math.sin(math.pi * clamp(p)))
    f.P.add(bone, r=rot0 + spin * p, x=x, y=y, sx=s - 1.0, sy=s * 0.85 - 1.0)
    sr[slot] = (1.0, 0.95, 0.74, clamp(env * 0.96))


def idle_loop(t: float) -> Frame:
    """Heavy taut cable tension synced with 2.40s ocean swell cadence!
    - Riveted iron winch turret strains subtly 2.5..3.5 deg upward-toward-ship as ocean tension
      ebbs and flows while all 4 dark iron claws stay 100% bolted (0.0000px drift) into the sill.
    - 2.5D elliptical 6-spoke brass flywheel creaks forward/back in tiny ratcheting tension ticks.
    - Subtle warm atmospheric lamp glow (NO giant blinking clipart star!).
    """
    f = Frame()
    u = (t / 2.40) % 1.0
    sr: dict = {}
    _hide_vfx(sr)

    # Asymmetric 2.40s ocean-swell tension cadence (moderate crest -> deep heavy ship-roll pull -> settle)
    tug = pkey(
        u,
        (0.00, 0.06),
        (0.16, 0.62),   # first cable swell
        (0.26, 0.44),   # pawl catch
        (0.42, 0.02),   # brief trough
        (0.56, 0.14),
        (0.72, 1.00),   # heavy main ocean swell peak -> 3.3 deg turret strain!
        (0.82, 0.68),   # ratchet hold
        (0.93, 0.00),   # firm cast-iron settle
    )
    # Phase-advanced cable tension leading `eye_ring` slightly ahead of the heavy iron turret
    ring_lead = pkey(
        (u + 0.065) % 1.0,
        (0.00, 0.06),
        (0.16, 0.68),
        (0.26, 0.38),
        (0.42, -0.04),
        (0.56, 0.16),
        (0.72, 1.04),
        (0.82, 0.60),
        (0.93, -0.06),
    )

    # Heavy riveted iron turret strains 2.5..3.5 deg upward-toward-ship (right/up in Spine Y-up!)
    # Strictly rigid metal (sx=1.0, sy=1.0, sdev == 0.0000!)
    f.P.add(
        'pedestal_body',
        r=-3.3 * tug,
        x=1.25 * tug,
        y=1.35 * tug,
    )
    f.P.add(
        'eye_ring',
        r=-7.8 * ring_lead,
        x=0.60 * ring_lead,
        y=0.95 * max(0.0, ring_lead),
    )

    # Tiny crisp ratcheting tension ticks on 2.5D elliptical 6-spoke brass flywheel
    wheel_r = pkey(
        u,
        (0.00,  0.0),
        (0.14,  7.2),   # tiny ratchet creep tick 1
        (0.21,  5.0),   # pawl click-back
        (0.38,  4.8),   # taut hold
        (0.48,  1.8),   # subtle slack click
        (0.68, 12.6),   # main swell creep (+10.8 deg)
        (0.76,  9.2),   # crisp pawl click-back
        (0.86,  3.2),   # tension release step
        (0.94, -0.8),   # detent settle
    )
    f.P.add('pulley_spokes', r=wheel_r)

    rope_shift = clamp((wheel_r - 5.0) / 8.5, -1.0, 1.0) * 1.35
    f.P.add('spool_rope_bands', x=rope_shift)
    sr['spool_rope_bands'] = (1.0, 1.0, 1.0, 0.36 + 0.18 * clamp(wheel_r / 12.6))

    # Subtle warm atmospheric lamp glow (ZERO spiky yellow star!)
    fil_breath = 0.5 + 0.5 * math.sin(TAU * u - 0.70)
    glow_a = 0.18 + 0.18 * fil_breath + 0.04 * tug
    f.P.add('signal_glow_b', s=-0.08 + 0.10 * fil_breath)
    sr['signal_glow'] = (1.0, 0.94, 0.78, clamp(glow_a))
    sr['signal_bulb'] = (1.0, 0.94 + 0.06 * fil_breath, 0.84 + 0.12 * fil_breath, 1.0)
    sr['ground_shadow'] = (1.0, 1.0, 1.0, 0.88 - 0.04 * tug)

    f.extra['slot_rgba'] = sr
    return f


def summon(t: float) -> Frame:
    """Heavy Loaded Winch Under Rider! (1.05s, `summon_release` at 0.48s).
    - Winch head pulls distinctly taut (+4.5 deg upward-toward-ship strain under rider cable load!)
    - 6-spoke 2.5D brass flywheel spins smoothly fast (+1080 deg) with subtle metallic glint +
      small fine brass sparks flicking tangentially off the drum/rim (NO giant clipart starburst on lamp!)
    - Snaps crisply back with heavy cast-iron brake recoil as the rider dismounts!
    - All 4 anchor claws stay 100% bolted (0.0000px drift)!
    """
    f0 = idle_loop(0.0)
    f = Frame()
    sr: dict = {}
    _hide_vfx(sr)

    # 1. Smooth fast 6-spoke brass flywheel acceleration (+1080 deg) -> crisp damped brake recoil!
    if t < 0.08:
        wheel_r = -8.0 * bump(t, 0.0, 0.045, 0.08)
    elif t < 0.73:
        u_sp = ease(seg(t, 0.075, 0.73))
        wheel_r = 1096.0 * (u_sp ** 1.14)
    else:
        u_br = seg(t, 0.73, 1.02)
        wheel_r = 1080.0 + 16.0 * math.exp(-7.2 * u_br) * math.cos(TAU * 1.25 * u_br) * (1.0 - ease(seg(t, 0.92, 1.02)))
    f.P.add('pulley_spokes', r=wheel_r)

    # Subtle clean metallic glint cycling softly across spinning brass spokes (no flat cartoon flash!)
    spin_env = hold(t, 0.10, 0.20, 0.66, 0.78)
    glint = (0.5 + 0.5 * math.sin(TAU * 7.0 * t)) * spin_env
    sr['pulley_spokes'] = (1.0, lerp(0.98, 1.0, glint), lerp(0.94, 1.0, glint), 1.0)

    # 2. Tight hemp rope wraps feeding smoothly across drum
    reel_phase = (t * 10.5) % 1.0
    f.P.add('spool_rope_bands', x=lerp(-2.0, 2.0, reel_phase) * spin_env)
    sr['spool_rope_bands'] = (
        1.0, 1.0, 1.0,
        lerp(0.36, 0.78 * math.sin(math.pi * reel_phase), spin_env),
    )

    # 3. Winch turret pulls distinctly taut (+4.5 deg strain under rider cable load!), then snaps back on brake!
    load = hold(t, 0.05, 0.16, 0.66, 0.75)
    hum = math.sin(TAU * 22.0 * t) * load
    brake = bump(t, 0.71, 0.78, 0.96)
    brake_ring = kick_win(t, 0.74, 1.01, freq=12.0, damp=9.5)

    ped_r = -4.6 * load + 0.35 * hum + 2.4 * brake + 0.85 * brake_ring
    ped_x = 1.65 * load + 0.22 * hum - 0.65 * brake + 0.25 * brake_ring
    ped_y = 1.85 * load + 0.20 * math.sin(TAU * 26.0 * t) * load - 1.6 * brake
    f.P.add('pedestal_body', r=ped_r, x=ped_x, y=ped_y)

    f.P.add(
        'eye_ring',
        r=-11.8 * load + 1.5 * hum + 6.8 * brake - 2.6 * brake_ring,
        x=0.85 * load - 0.45 * brake,
        y=1.35 * load - 0.65 * brake,
    )
    f.P.add('pulley_unit', y=0.35 * math.sin(TAU * 28.0 * t) * load - 0.65 * brake)

    # 4. Warm restrained operational lantern glow (ZERO giant blinking clipart star!)
    base_glow = f0.extra['slot_rgba']['signal_glow'][3]
    warm_pulse = (0.5 + 0.5 * math.sin(TAU * 3.0 * t)) * hold(t, 0.04, 0.14, 0.82, 1.00)
    ga = lerp(base_glow, 0.44 + 0.18 * warm_pulse + 0.10 * brake, hold(t, 0.0, 0.08, 0.84, 1.03))
    f.P.add('signal_glow_b', s=lerp(-0.04, 0.08 + 0.08 * warm_pulse + 0.05 * brake, hold(t, 0.0, 0.08, 0.86, 1.03)))
    sr['signal_glow'] = (1.0, 0.95, 0.78, clamp(ga))
    sr['signal_bulb'] = (1.0, 0.98, 0.90, 1.0)
    sr['ground_shadow'] = (1.0, 1.0, 1.0, 0.88 - 0.06 * load + 0.06 * brake)

    # 5. Small fine brass sparks flicking cleanly off cable ring AND tangentially off the drum/flywheel rim!
    if 0.14 <= t <= 0.36:
        _apply_spark_burst(f, sr, t, 0.14, 0.22, 'vfx_spark_a', 'spark_a', -18.0, 11.0, 148.0, -35.0, 0.78)
    elif 0.42 <= t <= 0.66:
        _apply_spark_burst(f, sr, t, 0.42, 0.24, 'vfx_spark_a', 'spark_a', -22.0, 9.0, 156.0, -42.0, 0.84)

    if 0.22 <= t <= 0.46:
        _apply_spark_burst(f, sr, t, 0.22, 0.24, 'vfx_spark_b', 'spark_b', -14.0, -6.0, 198.0, 48.0, 0.74)
    elif 0.52 <= t <= 0.76:
        _apply_spark_burst(f, sr, t, 0.52, 0.24, 'vfx_spark_b', 'spark_b', -19.0, -4.0, 188.0, 44.0, 0.80)

    # Fine tangential brass sparks flicking off the UPPER-RIGHT edge of the spinning drum/wheel (NOT hub center!)
    if 0.16 <= t <= 0.40:
        _apply_spark_burst(f, sr, t, 0.16, 0.24, 'vfx_spark_c', 'spark_c', 18.0, 15.0, -24.0, -32.0, 0.86, x_start=10.0, y_start=12.0)
    elif 0.42 <= t <= 0.67:
        _apply_spark_burst(f, sr, t, 0.42, 0.25, 'vfx_spark_c', 'spark_c', 20.0, 12.0, -18.0, -28.0, 0.92, x_start=11.0, y_start=11.0)
    elif 0.72 <= t <= 0.93:
        _apply_spark_burst(f, sr, t, 0.72, 0.21, 'vfx_spark_c', 'spark_c', 16.0, 16.0, -30.0, -36.0, 0.86, x_start=8.0, y_start=13.0)

    w_in = ease(seg(t, 0.0, 0.04))
    w_out = 1.0 - ease(seg(t, 0.98, 1.05))
    wb = min(w_in, w_out)
    if wb < 1.0:
        w_save = f.P.get('pulley_spokes')
        f.P = blend_poses(f0.P, f.P, wb)
        if w_save is not None:
            f.P['pulley_spokes'] = w_save
        if t >= 1.049:
            f.P['pulley_spokes'] = (1080.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
        for sn in ('signal_glow', 'signal_bulb', 'spool_rope_bands', 'ground_shadow'):
            c0 = f0.extra['slot_rgba'][sn]
            c1 = sr[sn]
            sr[sn] = tuple(lerp(c0[i], c1[i], wb) for i in range(4))

    f.extra['slot_rgba'] = sr
    return f


def hurt(t: float) -> Frame:
    """Tactile heavy cast-iron jolt + ratchet lock + crisp metallic shudder! (0.0000px claw drift)"""
    f0 = idle_loop(0.0)
    f = Frame()
    sr: dict = {}
    _hide_vfx(sr)

    env = bump(t, 0.0, 0.055, 0.40)
    ring = kick_win(t, 0.015, 0.42, freq=16.0, damp=9.8)

    # Heavy cast-iron recoil jolt & tight metallic ringing shudder (ZERO rubber sx/sy!)
    f.P.add(
        'pedestal_body',
        r=5.2 * env + 2.2 * ring,
        x=3.0 * env + 1.1 * ring,
        y=-1.9 * env + 0.45 * abs(ring),
    )
    f.P.add('eye_ring', r=14.5 * env - 8.5 * ring, y=-0.7 * env + 0.4 * abs(ring))
    f.P.add('signal_bulb', r=-5.5 * ring)
    # Ratchet lock snap-back on flywheel
    f.P.add('pulley_spokes', r=-32.0 * env + 12.0 * ring)
    f.P.add('pulley_unit', x=0.95 * ring, y=-0.55 * env)

    _apply_spark_burst(f, sr, t, 0.02, 0.22, 'vfx_spark_a', 'spark_a', -18.0, 14.0, 136.0, -55.0, 0.72)
    _apply_spark_burst(f, sr, t, 0.04, 0.20, 'vfx_spark_c', 'spark_c', 15.0, 12.0, -20.0, -35.0, 0.66, x_start=8.0, y_start=11.0)

    # Restrained electrical filament dip & warm recover (NO huge clipart star!)
    dim_drop = bump(t, 0.04, 0.11, 0.22)
    c_glow0 = f0.extra['slot_rgba']['signal_glow']
    sr['signal_glow'] = (1.0, 0.88, 0.62, clamp(c_glow0[3] * (1.0 - 0.78 * dim_drop) + 0.22 * bump(t, 0.18, 0.24, 0.36)))
    sr['signal_bulb'] = (1.0 - 0.24 * dim_drop, 1.0 - 0.28 * dim_drop, 0.90 - 0.30 * dim_drop, 1.0)
    sr['spool_rope_bands'] = f0.extra['slot_rgba']['spool_rope_bands']
    sr['ground_shadow'] = (1.0, 1.0, 1.0, 0.88 + 0.06 * env)

    wb = min(ease(seg(t, 0.0, 0.02)), 1.0 - ease(seg(t, 0.37, 0.44)))
    if wb < 1.0:
        f.P = blend_poses(f0.P, f.P, wb)
        for sn in ('signal_glow', 'signal_bulb', 'ground_shadow'):
            c0 = f0.extra['slot_rgba'][sn]
            c1 = sr[sn]
            sr[sn] = tuple(lerp(c0[i], c1[i], wb) for i in range(4))

    f.extra['slot_rgba'] = sr
    return f


def _die_pedestal(t: float) -> tuple[float, float, float]:
    """Heavy cast-iron turret: violent cable-snap yank -> asymmetric sideways pitch -> SOLID sill slam at 0.38s!"""
    yank = bump(t, 0.00, 0.075, 0.12)
    pitch = ease_in(seg(t, 0.09, 0.38))
    slam1 = bump(t, 0.38, 0.44, 0.54)
    slam2 = bump(t, 0.52, 0.57, 0.65)
    shud = kick_win(t, 0.38, 0.58, freq=18.0, damp=14.0)

    # Pitches heavily LEFT (+64 deg CCW) and slams SOLIDLY onto the sill at t=0.38s!
    ped_r = -4.5 * yank + 64.0 * pitch - 3.6 * slam1 - 1.1 * slam2 + 1.2 * shud
    ped_x = 2.0 * yank - 18.0 * ease_out(seg(t, 0.09, 0.44))
    # Pedestal pivot y=57.9 -> -23.5px lands turret cleanly ON TOP of crumpled left claws flush at y=0!
    ped_y = 3.8 * yank - 23.5 * pitch + 3.4 * slam1 + 1.0 * slam2
    return ped_r, ped_x, ped_y


def die(t: float) -> Frame:
    """V3 ASYMMETRIC HEAVY WRENCH-TEAR COLLAPSE (`snap` event at 0.08s):
    1. Impact snaps top `cable_ring` / `eye_ring` cleanly off FIRST (0.08s) with crisp shear sparks;
    2. Rear claws wrench free asynchronously (`claw_back_r` rips free upward with the overturning
       hull at 0.10s; `claw_back_l` wrenches & folds flat onto the sill at 0.15s) while BOTH front
       claws (`claw_front_l`, `claw_front_r`) stay HINGED & CRUMPLED under/against the fallen
       housing — ZERO mid-air floating detached triangles!
    3. Heavy riveted iron turret pitches heavily sideways & SLAMS solidly onto the sill at 0.38s
       with rising matte-gouache steam/smoke puffs;
    4. Sheared 6-spoke brass flywheel pops off its axle (0.16s), tumbles & BOUNCES TWICE cleanly
       along the sill (`y = 0` @ ~0.53s & ~0.76s) before settling and fading cleanly to alpha=0.0000!
    """
    f = Frame()
    sr: dict = {}
    _hide_vfx(sr)
    fw: dict[str, tuple[float, float, float]] = {}

    # 1. Heavy riveted iron turret sideways wrench-pitch & solid sill slam at 0.38s
    ped_r, ped_x, ped_y = _die_pedestal(t)
    f.P.add('pedestal_body', r=ped_r, x=ped_x, y=ped_y)

    # 2. Top `eye_ring` / `cable_ring` snaps cleanly off FIRST at t = 0.08s!
    T_SNAP = 0.08
    if t < T_SNAP:
        u_s = ease_in(t / T_SNAP)
        f.P.add('eye_ring', r=-14.5 * u_s, y=2.8 * u_s)
        er_a = 1.0
    else:
        r0, x0, y0 = _die_pedestal(T_SNAP)
        ex0, ey0 = _ped_world_pt(r0, x0, y0 + 2.8, (372.0, 148.0))
        dt_e = t - T_SNAP
        ex = ex0 - 78.0 * dt_e
        ey = ey0 + 295.0 * dt_e - 620.0 * dt_e * dt_e
        er = (r0 - 14.5) + 820.0 * dt_e
        fw['eye_ring'] = (ex, ey, er)
        er_a = 1.0 - ease(seg(t, 0.24, 0.40))

    # 3. ASYMMETRIC WRENCH-TEAR CLAWS (ALL 4 stay physically hinged/grounded — ZERO floating triangles!)
    # 3a. `claw_back_r` (rear-right, tension side): wrenches free off sill FIRST (0.10s), staying bolted
    #     to overturning turret underside so its claw tip rips up off the mahogany sill cleanly!
    w_br = ease(seg(t, 0.09, 0.22))
    br_shud = kick_win(t, 0.38, 0.56, freq=16.0, damp=12.0)
    br_rot = ped_r * 0.80 - 6.0 * ease_out(seg(t, 0.38, 0.52)) + 3.5 * br_shud
    _hinge_claw_to_socket(f, 'claw_back_r', ped_r, ped_x, ped_y, (475.0, 565.0), br_rot, w_br)

    # 3b. `claw_back_l` (rear-left, fall side): wrenches asynchronously SECOND (0.15s) & crumples flat
    #     flush ABOVE/ON the mahogany sill directly underneath the fallen turret's left flank!
    w_bl = ease(seg(t, 0.14, 0.32))
    bl_fold = -68.0 * ease_out(seg(t, 0.15, 0.38)) - 2.0 * bump(t, 0.38, 0.44, 0.54)
    _hinge_claw_to_socket(f, 'claw_back_l', ped_r, ped_x, ped_y, (185.0, 510.0), bl_fold, w_bl, extra_dy=4.0 * w_bl)

    # 3c. `claw_front_l` (front-left, fall side): stays HINGED & CRUMPLED flat flush on sill under turret!
    w_fl = ease(seg(t, 0.12, 0.30))
    fl_fold = -74.0 * ease_out(seg(t, 0.13, 0.38)) - 2.0 * bump(t, 0.38, 0.44, 0.54)
    _hinge_claw_to_socket(f, 'claw_front_l', ped_r, ped_x, ped_y, (272.0, 540.0), fl_fold, w_fl, extra_dy=4.5 * w_fl)

    # 3d. `claw_front_r` (front-right, opposite side): stays HINGED to overturning turret & grounded on sill!
    w_fr = ease(seg(t, 0.16, 0.34))
    fr_fold = 1.5 * ease_out(seg(t, 0.17, 0.38)) + 2.5 * ease_out(seg(t, 0.38, 0.52)) + 2.0 * br_shud
    _hinge_claw_to_socket(f, 'claw_front_r', ped_r, ped_x, ped_y, (500.0, 535.0), fr_fold, w_fr)

    # 4. Sheared 6-spoke brass flywheel pops off axle (0.16s), tumbles & BOUNCES TWICE cleanly on sill y=0!
    T_POP = 0.16
    if t < T_POP:
        u_p = ease_in(t / T_POP)
        f.P.add('pulley_spokes', r=68.0 * u_p)
        f.P.add('pulley_unit', x=1.2 * u_p, y=0.9 * math.sin(TAU * 26.0 * t) * u_p)
    else:
        rp0, xp0, yp0 = _die_pedestal(T_POP)
        px0, py0 = _ped_world_pt(rp0, xp0, yp0, rigdef.PULLEY_C)
        dt_w = t - T_POP
        # Wheel radius = 20.01px -> floor_y = 20.2px touches sill y = 0 EXACTLY!
        # Bounce 1 @ ~0.53s, Bounce 2 @ ~0.76s, settle roll @ ~0.86s!
        wx, wy, w_spin, _ = ballistic_bounce(
            dt_w, px0 + 1.2, py0,
            vx=102.0, vy=235.0, g=2350.0, floor_y=20.2,
            rest=0.42, drag_x=0.72, spin0=-740.0, spin_damp=0.64, max_bounces=3,
        )
        rim_tilt = rp0 - 14.0 * ease_out(seg(dt_w, 0.0, 0.34)) + 5.0 * bump(t, 0.52, 0.57, 0.67)
        fw['pulley_unit'] = (wx, wy, rim_tilt)
        f.P.add('pulley_spokes', r=68.0 + w_spin)

    # 5. Small sheared iron/brass rivet bolts popping from wrenching claw brackets (0.15s & 0.19s)
    if 0.15 <= t <= 0.74:
        dt_a = t - 0.15
        bx, by, brot, _ = ballistic_bounce(
            dt_a, 0.0, 0.0, vx=-86.0, vy=195.0, g=1520.0, floor_y=-58.0,
            rest=0.44, drag_x=0.66, spin0=580.0, spin_damp=0.60, max_bounces=2,
        )
        f.P.add('vfx_bolt_a', r=brot, x=bx, y=by)
        sr['bolt_shard_a'] = (1.0, 1.0, 1.0, 1.0 - ease(seg(t, 0.52, 0.74)))
    if 0.19 <= t <= 0.80:
        dt_b = t - 0.19
        bx, by, brot, _ = ballistic_bounce(
            dt_b, 0.0, 0.0, vx=92.0, vy=185.0, g=1520.0, floor_y=-58.0,
            rest=0.44, drag_x=0.66, spin0=-620.0, spin_damp=0.60, max_bounces=2,
        )
        f.P.add('vfx_bolt_b', r=brot, x=bx, y=by)
        sr['bolt_shard_b'] = (1.0, 1.0, 1.0, 1.0 - ease(seg(t, 0.58, 0.80)))

    # 6. Crisp fine shear sparks at cable snap (0.08s), axle shear (0.16s), and wheel Bounce 1 (0.53s)
    _apply_spark_burst(f, sr, t, 0.075, 0.22, 'vfx_spark_a', 'spark_a', -24.0, 18.0, 132.0, -75.0, 0.96)
    _apply_spark_burst(f, sr, t, 0.085, 0.22, 'vfx_spark_b', 'spark_b', 22.0, 16.0, 34.0, 72.0, 0.90)
    if 0.155 <= t <= 0.37:
        _apply_spark_burst(f, sr, t, 0.155, 0.215, 'vfx_spark_c', 'spark_c', 16.0, 18.0, -18.0, -42.0, 0.86, x_start=6.0, y_start=8.0)
    elif 0.52 <= t <= 0.72:
        _apply_spark_burst(f, sr, t, 0.52, 0.20, 'vfx_spark_c', 'spark_c', 14.0, 14.0, -25.0, -35.0, 0.76, x_start=4.0, y_start=-8.0)

    # 7. Subtle lantern filament sparks & dies dark cleanly
    if t < 0.08:
        flick = 0.44
    elif t < 0.18:
        flick = 0.52 * bump(t, 0.08, 0.11, 0.17)
    elif t < 0.27:
        flick = 0.28 * bump(t, 0.19, 0.22, 0.26)
    else:
        flick = 0.0
    sr['signal_glow'] = (1.0, 0.86, 0.56, flick)
    cool = ease(seg(t, 0.16, 0.42))

    # 8. Rising matte-gouache steam/smoke puffs erupting right from the 0.38s solid sill slam!
    if 0.34 <= t <= 1.08:
        ps = (t - 0.34) / 0.74
        f.P.add(
            'vfx_smoke_a',
            r=-18.0 * ps,
            x=-26.0 - 10.0 * ps + 2.5 * math.sin(TAU * ps),
            y=-76.0 + 62.0 * ease_out(ps),
            s=-0.52 + 1.06 * ease_out(ps),
        )
        sa = ease_out(seg(t, 0.34, 0.46)) * (1.0 - ease(seg(t, 0.72, 1.08)))
        sr['smoke_a'] = (0.94, 0.95, 0.96, 0.84 * sa)
    if 0.40 <= t <= 1.12:
        ps2 = (t - 0.40) / 0.72
        f.P.add(
            'vfx_smoke_b',
            r=20.0 * ps2,
            x=-12.0 + 10.0 * ps2,
            y=-72.0 + 54.0 * ease_out(ps2),
            s=-0.56 + 1.00 * ease_out(ps2),
        )
        sb = ease_out(seg(t, 0.40, 0.52)) * (1.0 - ease(seg(t, 0.76, 1.12)))
        sr['smoke_b'] = (0.90, 0.92, 0.94, 0.78 * sb)

    # 9. Minion death darkening + strict fade to alpha == 0.0000 at t=1.15s!
    dark = lerp(1.0, 0.56, ease(seg(t, 0.26, 0.72)))
    fade_all = 1.0 - ease(seg(t, 0.90, 1.14))
    for sn in ('pedestal_body', 'spool_drum', 'pulley_spokes', 'pulley_rim_outer',
               'claw_back_l', 'claw_back_r', 'claw_front_l', 'claw_front_r'):
        sr[sn] = (dark, dark * 1.01, dark * 1.04, fade_all)
    sr['eye_ring'] = (dark, dark, dark * 1.02, er_a * fade_all)
    sr['spool_rope_bands'] = (dark, dark, dark, 0.36 * fade_all)
    bulb_c = lerp(1.0, 0.36, cool)
    sr['signal_bulb'] = (bulb_c, bulb_c * 0.98, bulb_c * 1.04, fade_all)
    sr['ground_shadow'] = (1.0, 1.0, 1.0, 0.88 * (1.0 - ease(seg(t, 0.84, 1.12))))
    f.P.add('shadow_b', x=-12.0 * ease_out(seg(t, 0.14, 0.42)), sx=0.26 * ease_out(seg(t, 0.14, 0.42)))

    f.extra['free_world'] = fw
    f.extra['slot_rgba'] = sr
    return f


def attack(t: float) -> Frame:
    """Heavy cast-iron cable-lash jolt + ratchet lock + crisp metallic shudder (`hit` at 0.34s). Claws 0.0000px!"""
    f0 = idle_loop(0.0)
    f = Frame()
    sr: dict = {}
    _hide_vfx(sr)

    wind = bump(t, 0.00, 0.22, 0.31)
    snap = bump(t, 0.28, 0.35, 0.64)
    vib = kick_win(t, 0.33, 0.71, freq=15.5, damp=10.0)

    f.P.add(
        'pedestal_body',
        r=3.4 * wind - 5.2 * snap + 1.5 * vib,
        x=-0.8 * wind + 1.9 * snap + 0.5 * vib,
        y=-1.2 * wind + 1.6 * snap,
    )
    f.P.add('eye_ring', r=8.5 * wind - 14.5 * snap + 4.8 * vib, y=1.3 * snap)
    f.P.add('pulley_spokes', r=-42.0 * wind + 360.0 * ease_out(seg(t, 0.26, 0.66)))
    f.P.add('spool_rope_bands', x=-1.6 * wind + 1.9 * snap)

    _apply_spark_burst(f, sr, t, 0.32, 0.22, 'vfx_spark_a', 'spark_a', -20.0, 13.0, 145.0, -55.0, 0.78)
    _apply_spark_burst(f, sr, t, 0.34, 0.20, 'vfx_spark_c', 'spark_c', 16.0, 13.0, -20.0, -35.0, 0.72, x_start=8.0, y_start=11.0)

    gl0 = f0.extra['slot_rgba']['signal_glow'][3]
    sr['signal_glow'] = (1.0, 0.94, 0.76, clamp(gl0 + 0.28 * snap))
    sr['signal_bulb'] = (1.0, 0.98, 0.92, 1.0)
    sr['spool_rope_bands'] = (1.0, 1.0, 1.0, 0.36 + 0.38 * snap)
    sr['ground_shadow'] = (1.0, 1.0, 1.0, 0.88)

    wb = min(ease(seg(t, 0.0, 0.04)), 1.0 - ease(seg(t, 0.66, 0.74)))
    if wb < 1.0:
        ws = f.P.get('pulley_spokes')
        f.P = blend_poses(f0.P, f.P, wb)
        if ws is not None:
            f.P['pulley_spokes'] = ws
        if t >= 0.739:
            f.P['pulley_spokes'] = (360.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    f.extra['slot_rgba'] = sr
    return f


def cast(t: float) -> Frame:
    return summon(t)


def power_up(t: float) -> Frame:
    """Three crisp heavy cast-iron ratchet cranks (+120 deg x 3 = +360 deg) + metallic lock shudder! (0.0000px claw drift)"""
    f0 = idle_loop(0.0)
    f = Frame()
    sr: dict = {}
    _hide_vfx(sr)

    wheel_r = key(
        t,
        (0.00,   0.0),
        (0.06,   0.0),
        (0.20, 126.0),
        (0.25, 120.0),
        (0.42, 246.0),
        (0.47, 240.0),
        (0.66, 366.0),
        (0.73, 360.0),
        (0.78, 360.0),
    )
    kick1 = bump(t, 0.06, 0.19, 0.26)
    kick2 = bump(t, 0.25, 0.41, 0.48)
    kick3 = bump(t, 0.47, 0.65, 0.74)
    surge = clamp(0.45 * kick1 + 0.72 * kick2 + 1.0 * kick3)
    shud = (
        kick_win(t, 0.20, 0.30, freq=18.0, damp=14.0) * 0.7
        + kick_win(t, 0.42, 0.52, freq=18.0, damp=14.0) * 0.85
        + kick_win(t, 0.66, 0.77, freq=18.0, damp=12.0) * 1.0
    )

    f.P.add('pedestal_body', r=-3.4 * surge + 0.9 * shud, x=1.4 * surge + 0.3 * shud, y=-1.2 * surge)
    f.P.add('eye_ring', r=-8.8 * surge + 2.5 * shud, y=1.0 * surge)
    f.P.add('pulley_spokes', r=wheel_r)
    f.P.add('spool_rope_bands', x=1.8 * math.sin(math.radians(wheel_r * 3.0)))
    f.P.add('signal_glow_b', s=0.14 * surge)
    _apply_spark_burst(f, sr, t, 0.44, 0.22, 'vfx_spark_c', 'spark_c', 15.0, 14.0, -22.0, -32.0, 0.72, x_start=8.0, y_start=11.0)

    gl0 = f0.extra['slot_rgba']['signal_glow'][3]
    sr['signal_glow'] = (1.0, 0.96, 0.80, clamp(gl0 + 0.32 * surge))
    sr['signal_bulb'] = (1.0, 0.99, 0.93, 1.0)
    sr['spool_rope_bands'] = (1.0, 1.0, 1.0, 0.36 + 0.34 * surge)
    sr['ground_shadow'] = (1.0, 1.0, 1.0, 0.88 + 0.05 * surge)
    if t >= 0.779:
        f.P['pulley_spokes'] = (360.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    f.extra['slot_rgba'] = sr
    return f


def revive(t: float) -> Frame:
    """Heavy cast-iron drop & sequential 4-claw re-bolt onto mahogany sill, settling cleanly to idle_loop(0)."""
    f0 = idle_loop(0.0)
    f = Frame()
    sr: dict = {}
    _hide_vfx(sr)

    u = ease_out(seg(t, 0.0, 0.56))
    slam = bump(t, 0.44, 0.55, 0.75)
    f.P.add('pedestal_body', y=20.0 * (1.0 - u) - 2.6 * slam, r=-6.0 * (1.0 - u))
    f.P.add('eye_ring', r=10.0 * (1.0 - u) - 4.0 * slam)

    for cname, t0_c, rx, rr in (
        ('claw_back_l',  0.00, -12.0,  18.0),
        ('claw_back_r',  0.06,  12.0, -18.0),
        ('claw_front_l', 0.12, -10.0,  22.0),
        ('claw_front_r', 0.18,  12.0, -22.0),
    ):
        uc = ease_out(seg(t, t0_c, t0_c + 0.44))
        f.P.add(cname, x=rx * (1.0 - uc), r=rr * (1.0 - uc))

    a = ease(seg(t, 0.0, 0.36))
    for sn in ('pedestal_body', 'eye_ring', 'spool_drum', 'pulley_spokes', 'pulley_rim_outer',
               'claw_back_l', 'claw_back_r', 'claw_front_l', 'claw_front_r'):
        sr[sn] = (1.0, 1.0, 1.0, a)
    c_glow0 = f0.extra['slot_rgba']['signal_glow']
    c_bulb0 = f0.extra['slot_rgba']['signal_bulb']
    sr['signal_glow'] = (c_glow0[0], c_glow0[1], c_glow0[2], clamp(c_glow0[3] * a + 0.24 * slam))
    sr['signal_bulb'] = (c_bulb0[0], c_bulb0[1], c_bulb0[2], a)
    sr['spool_rope_bands'] = (1.0, 1.0, 1.0, f0.extra['slot_rgba']['spool_rope_bands'][3] * a)
    sr['ground_shadow'] = (1.0, 1.0, 1.0, f0.extra['slot_rgba']['ground_shadow'][3] * a)
    if t >= 0.72:
        w = ease(seg(t, 0.72, 0.80))
        f.P = blend_poses(f.P, f0.P, w)
    f.extra['slot_rgba'] = sr
    return f


FUNCS = {
    'idle_loop': idle_loop,
    'summon':    summon,
    'hurt':      hurt,
    'die':       die,
    'attack':    attack,
    'cast':      cast,
    'power_up':  power_up,
    'revive':    revive,
}
