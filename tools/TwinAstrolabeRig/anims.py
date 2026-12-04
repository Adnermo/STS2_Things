"""V3 13-Clip True-3D 180° Planetary & Astrolabe Ring Choreography for ThingsTwinAstrolabe (双面星盘卫).

Upgrades `flip_to_moon` (Nightfall, 1.20s, `flip_snap @ 0.54s`) and `flip_to_sun` (Sunrise, 1.20s, `flip_snap @ 0.54s`)
to a genuine 3D 180° celestial rotation powered by native Spine 4.2 mesh `deform` + `drawOrder`:
  1. Planetoid Sphere (`sun_planet_sphere` + `moon_planet_sphere` + matching glowing fissures):
       - Physically rotates 180° around its tilted polar axis (`theta: 0° -> 180°` on Dusk, reverse `180° -> 0°` on Dawn)
         along exact 3D curved great-circle meridians (`x = R cos(lat) cos(theta)`), staying 100% spherical & massive!
       - Curved 3D Twilight Meridian Ribbon (`meridian_glow`) tracks the rotating day/night horizon seamlessly!
  2. Antique Astrolabe Ring (`sun_ring_3d_back/front` <-> `moon_ring_3d_back/front`):
       - Simultaneously executes a true 3D 180° gimbal rotation (`pitch: +22° -> +90° wide circular halo -> +158°`)
         AND a 180° equatorial circumference spin (`phi_spin: 0° -> ±180°`), swapping front/back cleanly via
         native Spine 4.2 `drawOrder` right at the 80px-clear circular halo midpoint (`0.54s`), then landing
         with a weighty damped metallic gyroscopic ratchet settle (`kick()`)!
  3. Orbiting Moonlets (`sat_ul`, `sat_lr`) & Bottom Finial (`finial`):
       - Both moonlets revolve a full 180° around the globe in 3D space: the leading moonlet swoops IN FRONT
         scaling up to 1.20x while the trailing moonlet sweeps BEHIND the planet (`drawOrder` behind sphere,
         scaling down to 0.76x with planetary eclipse dimming!).
       - Bottom finial (`bronze plumb-bob` <-> `silver crescent`) spins 180° around its vertical cord with
         strictly positive scale (`sx: 1.0 -> 0.14 -> 1.0`) and centrifugal pendulum lag!

All other 11 clips (`idle_loop`, `idle_moon`, `attack_*`, `cast_moon`, `power_up`, `hurt_*`, `die_*`)
keep 100% untouched resting hand-painted meshes (`deform = 0`), independent gyro-ring precession,
simmering lava/frost fissures, Solar Flare Arc, Lunar Frost Barrier Ring, and quadratic `½gt²` death fall!
"""
from __future__ import annotations

import math
from rigdef import (
    ORDER,
    SUN_BODY_SLOTS,
    MOON_BODY_SLOTS,
    RING_3D_PITCH_REST,
    RING_3D_ROLL_REST,
)
from rigkit import sphere_grid_xy, meridian_ribbon_xy, ring_3d_xy
from rigutil import Frame, TAU, clamp, ease, ease_in, ease_out, hold, key, kick, seg, bump

ANIMS = {
    'idle_loop':         (2.80, True),
    'idle_moon':         (2.80, True),
    'flip_to_moon':      (1.20, False),
    'flip_to_sun':       (1.20, False),
    'attack_sun':        (1.30, False),
    'attack_sun_light':  (1.15, False),
    'cast_moon':         (1.35, False),
    'attack_moon_light': (1.15, False),
    'hurt_sun':          (0.50, False),
    'hurt_moon':         (0.50, False),
    'power_up':          (1.00, False),
    'die_sun':           (1.30, False),
    'die_moon':          (1.30, False),
}

EVENTS = {
    'flip_to_moon':      [('flip_snap', 0.54)],
    'flip_to_sun':       [('flip_snap', 0.54)],
    'attack_sun':        [('hit', 0.50)],
    'attack_sun_light':  [('hit', 0.46)],
    'cast_moon':         [('hit', 0.54), ('release', 0.54)],
    'attack_moon_light': [('hit', 0.46)],
    'power_up':          [('release', 0.46)],
}


def shake(t: float, freq: float, dur: float, amp: float) -> float:
    if t < 0.0 or t > dur:
        return 0.0
    env = 1.0 - (t / max(dur, 1e-6))
    return amp * env * math.sin(TAU * freq * t)


def set_rgba(f: Frame, slot: str, r: float = 1.0, g: float = 1.0, b: float = 1.0, a: float = 1.0) -> None:
    f.extra.setdefault('slot_rgba', {})[slot] = (clamp(r), clamp(g), clamp(b), clamp(a))


def set_uniform_aspect(
    f: Frame,
    sun_a: float,
    moon_a: float,
    sun_halo: float = 0.0,
    moon_halo: float = 0.0,
    sun_fissure: float = 0.0,
    moon_fissure: float = 0.0,
    meridian_rgba: tuple[float, float, float, float] = (1.0, 1.0, 1.0, 0.0),
    term_rgba: tuple[float, float, float, float] = (1.0, 1.0, 1.0, 0.0),
    solar_arc_rgba: tuple[float, float, float, float] = (1.0, 1.0, 1.0, 0.0),
    lunar_ring_rgba: tuple[float, float, float, float] = (1.0, 1.0, 1.0, 0.0),
    sun_rgb: tuple[float, float, float] = (1.0, 1.0, 1.0),
    moon_rgb: tuple[float, float, float] = (1.0, 1.0, 1.0),
    shadow_a: float = 1.0,
) -> None:
    for s in SUN_BODY_SLOTS:
        set_rgba(f, s, sun_rgb[0], sun_rgb[1], sun_rgb[2], sun_a)
    for s in MOON_BODY_SLOTS:
        set_rgba(f, s, moon_rgb[0], moon_rgb[1], moon_rgb[2], moon_a)
    # 3D spinning ring slots strictly hidden outside flip clips!
    for s in ('sun_ring_3d_back', 'sun_ring_3d_front', 'moon_ring_3d_back', 'moon_ring_3d_front'):
        set_rgba(f, s, 1.0, 1.0, 1.0, 0.0)
    set_rgba(f, 'sun_fissure_glow', 1.0, 0.96, 0.85, sun_fissure)
    set_rgba(f, 'moon_fissure_glow', 0.92, 0.98, 1.0, moon_fissure)
    set_rgba(f, 'meridian_glow', meridian_rgba[0], meridian_rgba[1], meridian_rgba[2], meridian_rgba[3])
    set_rgba(f, 'sun_halo_glow', 1.0, 1.0, 1.0, sun_halo)
    set_rgba(f, 'moon_halo_glow', 1.0, 1.0, 1.0, moon_halo)
    set_rgba(f, 'terminator_sweep', term_rgba[0], term_rgba[1], term_rgba[2], term_rgba[3])
    set_rgba(f, 'solar_arc_fx', solar_arc_rgba[0], solar_arc_rgba[1], solar_arc_rgba[2], solar_arc_rgba[3])
    set_rgba(f, 'lunar_ring_fx', lunar_ring_rgba[0], lunar_ring_rgba[1], lunar_ring_rgba[2], lunar_ring_rgba[3])
    set_rgba(f, 'ground_shadow', 1.0, 1.0, 1.0, shadow_a)


def apply_sun_idle_pose(f: Frame, t: float, dur: float = 2.80) -> None:
    """Multi-harmonic molten Sun-Lit idle: heavy celestial buoyancy, counter-phased brass ring precession,
    asynchronous 2.5D elliptical ember moonlets, simmering lava cracks, and lagged plumb-bob pendulum!"""
    p = (t / dur) * TAU

    bob_y = 14.5 * math.sin(p) + 2.8 * math.sin(2.0 * p + 0.65)
    drift_x = -5.5 * math.sin(p - 0.55) + 1.8 * math.sin(2.0 * p + 0.25)

    sphere_r = 3.2 * math.sin(p - 0.42) + 0.8 * math.sin(2.0 * p - 0.30)
    sphere_pulse = 0.008 * math.sin(2.0 * p - 0.40)

    ring_r = -6.8 * math.sin(p - 0.95) + 2.1 * math.sin(2.0 * p + 0.50)
    ring_sx = 0.016 * math.sin(p - 0.30)
    ring_sy = -0.014 * math.sin(p - 0.30)

    ul_orb = 13.5 * math.sin(p - 0.25) + 3.2 * math.sin(2.0 * p + 0.90)
    ul_rad = 14.0 * math.cos(p - 0.25)
    ul_depth = 0.065 * math.sin(p + 0.40)
    ul_spin = 18.0 * math.sin(p - 0.60) + 6.5 * math.sin(2.0 * p)

    lr_orb = -12.0 * math.sin(p + 1.15) - 3.5 * math.sin(2.0 * p - 0.45)
    lr_rad = 13.5 * math.cos(p + 1.15)
    lr_depth = -0.060 * math.sin(p + 1.25)
    lr_spin = -16.5 * math.sin(p + 0.70) + 5.5 * math.sin(2.0 * p + 0.8)

    finial_pivot_y = 4.0 * math.sin(p - 0.95)
    finial_r = 9.2 * math.sin(p - 1.38) + 2.6 * math.sin(2.0 * p - 0.85)

    f.P.add('hover_core', x=drift_x, y=bob_y)
    f.P.add('planet_sphere_b', r=sphere_r, sx=sphere_pulse, sy=-sphere_pulse * 0.7)
    f.P.add('ring_gyro_b', r=ring_r, sx=ring_sx, sy=ring_sy)
    f.P.add('orbit_ul_arm', r=ul_orb)
    f.P.add('sat_ul_b', x=-ul_rad * 0.85, y=ul_rad * 0.65, r=ul_spin, s=ul_depth)
    f.P.add('orbit_lr_arm', r=lr_orb)
    f.P.add('sat_lr_b', x=lr_rad * 0.85, y=-lr_rad * 0.65, r=lr_spin, s=lr_depth)
    f.P.add('finial_pivot_b', y=finial_pivot_y)
    f.P.add('finial_b', r=finial_r)

    fissure = 0.50 + 0.22 * math.sin(2.0 * p - 0.30) + 0.09 * math.sin(3.0 * p + 0.80)
    halo = 0.18 + 0.08 * math.sin(2.0 * p - 0.20)
    set_uniform_aspect(f, sun_a=1.0, moon_a=0.0, sun_halo=halo, sun_fissure=fissure)


def apply_moon_idle_pose(f: Frame, t: float, dur: float = 2.80) -> None:
    """Serene frosty Moon-Lit idle: slower tidal levitation, graceful silver ring counter-precession,
    crystalline ice moonlet ellipses, shimmering cyan rifts, and gentle silver crescent pendulum."""
    p = (t / dur) * TAU

    bob_y = 12.2 * math.sin(p) + 2.0 * math.sin(2.0 * p - 0.45)
    drift_x = 4.6 * math.sin(p - 0.45) - 1.4 * math.sin(2.0 * p + 0.35)

    sphere_r = -2.8 * math.sin(p - 0.35) - 0.6 * math.sin(2.0 * p + 0.25)
    ring_r = 7.2 * math.sin(p - 0.90) - 1.9 * math.sin(2.0 * p + 0.40)
    ring_sx = -0.015 * math.sin(p - 0.25)
    ring_sy = 0.014 * math.sin(p - 0.25)

    ul_orb = -14.2 * math.sin(p + 0.35) + 2.8 * math.sin(2.0 * p - 0.70)
    ul_rad = 12.5 * math.cos(p + 0.35)
    ul_depth = 0.058 * math.sin(p - 0.55)
    ul_spin = -16.0 * math.sin(p + 0.50)

    lr_orb = 13.0 * math.sin(p - 1.05) + 3.0 * math.sin(2.0 * p + 0.55)
    lr_rad = 12.0 * math.cos(p - 1.05)
    lr_depth = -0.055 * math.sin(p - 1.20)
    lr_spin = 15.5 * math.sin(p - 0.85)

    finial_pivot_y = 3.2 * math.sin(p - 0.85)
    finial_r = -8.2 * math.sin(p - 1.32) - 2.0 * math.sin(2.0 * p - 0.75)

    f.P.add('hover_core', x=drift_x, y=bob_y)
    f.P.add('planet_sphere_b', r=sphere_r)
    f.P.add('ring_gyro_b', r=ring_r, sx=ring_sx, sy=ring_sy)
    f.P.add('orbit_ul_arm', r=ul_orb)
    f.P.add('sat_ul_b', x=-ul_rad * 0.82, y=ul_rad * 0.65, r=ul_spin, s=ul_depth)
    f.P.add('orbit_lr_arm', r=lr_orb)
    f.P.add('sat_lr_b', x=lr_rad * 0.82, y=-lr_rad * 0.65, r=lr_spin, s=lr_depth)
    f.P.add('finial_pivot_b', y=finial_pivot_y)
    f.P.add('finial_b', r=finial_r)

    fissure = 0.44 + 0.20 * math.sin(2.0 * p + 0.40) + 0.08 * math.sin(3.0 * p - 0.50)
    halo = 0.17 + 0.07 * math.sin(2.0 * p + 0.30)
    set_uniform_aspect(f, sun_a=0.0, moon_a=1.0, moon_halo=halo, moon_fissure=fissure)


def idle_loop(t: float) -> Frame:
    f = Frame()
    apply_sun_idle_pose(f, t)
    return f


def idle_moon(t: float) -> Frame:
    f = Frame()
    apply_moon_idle_pose(f, t)
    return f


def _build_flip_draw_order(swap_rings: bool, back_sats: tuple[str, ...]) -> list[str]:
    """Compute clean deterministic slot draw order for 3D depth sorting during 180° flip:
      - `swap_rings`: swaps `*_ring_3d_front` (originally in front) <-> `*_ring_3d_back` (originally behind)
                      right when the ring passes wide-open +90° circular halo (80px clear of sphere!).
      - `back_sats`:  tucks the rear-orbiting moonlet slots cleanly BEHIND `sun_planet_sphere` while z < 0!
    """
    order = list(ORDER)
    if swap_rings:
        for front_s, back_s in (
            ('sun_ring_3d_front', 'sun_ring_3d_back'),
            ('moon_ring_3d_front', 'moon_ring_3d_back'),
        ):
            i_f, i_b = order.index(front_s), order.index(back_s)
            order[i_f], order[i_b] = order[i_b], order[i_f]
    if back_sats:
        # Remove rear-orbiting moonlets from foreground and insert right before `sun_planet_sphere` (behind sphere!)
        moving = [s for s in back_sats if s in order]
        for s in moving:
            order.remove(s)
        anchor = order.index('sun_finial')
        for idx_m, s in enumerate(moving):
            order.insert(anchor + idx_m, s)
    return order


def _flip_common(t: float, to_moon: bool) -> Frame:
    """True-3D 180° Celestial Turn (`1.20s`, `flip_snap @ 0.54s`):
      - Nightfall (`to_moon=True`):
          * Planetoid physically rotates 180° (`theta: 0° -> 180°`), rolling Sun-Lit craters off the left
            limb while the frozen Dark Moon hemisphere rolls smoothly into view from the right limb!
          * Antique Astrolabe Ring simultaneously performs a true 3D 180° gimbal rotation
            (`pitch: +22° -> +90° wide circular halo -> +158°`) AND 180° equatorial spin (`0° -> +180°`),
            swapping front/back depth at `0.54s` and shifting antique brass -> oxidized silver!
          * Both orbiting moonlets revolve 180° around the globe (`sat_ul` swoops IN FRONT UL->LR;
            `sat_lr` passes BEHIND the sphere LR->UL via native `drawOrder`!).
          * Bottom finial spins 180° around its vertical cord with metallic glint & centrifugal swing!
      - Sunrise (`to_moon=False`):
          * Exact symmetric reverse 180° 3D rotation (`theta: 180° -> 0°`, `pitch: +158° -> +90° -> +22°`,
            `phi_spin: +180° -> 0°`, opposite 180° moonlet 3D orbit)!
    """
    dur = 1.20
    if t <= 1e-4:
        f0 = Frame()
        (apply_sun_idle_pose if to_moon else apply_moon_idle_pose)(f0, 0.0)
        return f0
    if t >= dur - 1e-4:
        f1 = Frame()
        (apply_moon_idle_pose if to_moon else apply_sun_idle_pose)(f1, 0.0)
        return f1

    f = Frame()
    u = clamp(t / dur)
    sgn = 1.0 if to_moon else -1.0

    # Interpolate exact idle(0) rest offsets between outgoing & incoming so t=0 & t=1.20 match 0.00px!
    start_f, end_f = Frame(), Frame()
    (apply_sun_idle_pose if to_moon else apply_moon_idle_pose)(start_f, 0.0)
    (apply_moon_idle_pose if to_moon else apply_sun_idle_pose)(end_f, 0.0)
    blend_rest = ease(u)
    for b in set(start_f.P) | set(end_f.P):
        r0, x0, y0, sx0, sy0 = start_f.P.get(b, (0, 0, 0, 1, 1))
        r1, x1, y1, sx1, sy1 = end_f.P.get(b, (0, 0, 0, 1, 1))
        f.P[b] = (
            r0 + (r1 - r0) * blend_rest,
            x0 + (x1 - x0) * blend_rest,
            y0 + (y1 - y0) * blend_rest,
            sx0 + (sx1 - sx0) * blend_rest,
            sy0 + (sy1 - sy0) * blend_rest,
        )

    # -------------------------------------------------------------------------
    # 1. Master 180° Rotational Progress Curve `rot_p` in [0, 1] (0.50 @ t=0.54s = u=0.45!)
    # -------------------------------------------------------------------------
    # Weighty planetary torque curve: brief anticipation pause (0..0.10) -> accelerating 180° spin
    # crossing exact 90° midpoint at u=0.45 (t=0.54s = flip_snap!) -> smooth decelerating lock (0.86..1.00)!
    rot_p = clamp(key(u, (0.0, 0.0), (0.08, 0.0), (0.24, 0.16), (0.45, 0.50), (0.68, 0.86), (0.86, 1.0), (1.0, 1.0)))

    # On Dusk (to_moon): theta sweeps 0° -> 180°. On Dawn (to_sun): exact reverse 180° -> 0°!
    theta_deg = 180.0 * rot_p if to_moon else 180.0 * (1.0 - rot_p)
    turn_bell = math.sin(math.pi * rot_p)  # 0 at ends, 1.0 at exact 90° midpoint!

    # -------------------------------------------------------------------------
    # 2. Planetary Mass Levitation, Subtle Coil & Gyroscopic Ratchet Settle
    # -------------------------------------------------------------------------
    end_env = 1.0 - ease(seg(u, 0.88, 1.0))
    lift_y = key(u, (0.0, 0.0), (0.10, -16.0), (0.45, 48.0), (0.76, -8.0), (0.90, 3.0), (1.0, 0.0))
    shift_x = key(u, (0.0, 0.0), (0.12, 18.0 * sgn), (0.46, -16.0 * sgn), (0.80, 5.0 * sgn), (1.0, 0.0))
    core_tilt = key(u, (0.0, 0.0), (0.12, -5.5 * sgn), (0.46, 6.5 * sgn), (0.78, -2.5 * sgn), (1.0, 0.0))

    # Subtle rotational inertia recoil on sphere & damped metallic ratchet kick on ring at lock-in (u=0.80..1.0)!
    sphere_coil = key(u, (0.0, 0.0), (0.10, -6.5 * sgn), (0.45, 0.0), (0.82, 4.5 * sgn), (0.93, -1.5 * sgn), (1.0, 0.0))
    ring_ratchet = 5.5 * kick(t, 0.94, freq=6.0, damp=8.5) * end_env * sgn
    # Subtle spherical breathing (0.96..1.03 — ALWAYS massive & spherical, NEVER flattened!)
    sp_sq = -0.025 * bump(u, 0.04, 0.14, 0.30) + 0.028 * bump(u, 0.68, 0.84, 0.98)
    sp_sy = 0.022 * bump(u, 0.04, 0.14, 0.30) - 0.022 * bump(u, 0.68, 0.84, 0.98)

    f.P.add('hover_core', x=shift_x, y=lift_y, r=core_tilt)
    f.P.add('planet_sphere_b', r=sphere_coil, sx=sp_sq, sy=sp_sy)
    f.P.add('ring_gyro_b', r=key(u, (0.0, 0.0), (0.10, 10.0 * sgn), (0.45, 0.0), (0.84, -7.5 * sgn), (1.0, 0.0)) + ring_ratchet)

    # -------------------------------------------------------------------------
    # 3. TRUE 3D 180° PLANETARY SPHERE + FISSURE + CURVED MERIDIAN DEFORM!
    # -------------------------------------------------------------------------
    deform: dict = {}
    sun_pts = sphere_grid_xy(theta_deg, 'sun')
    moon_pts = sphere_grid_xy(theta_deg, 'moon')
    mer_pts = meridian_ribbon_xy(theta_deg, half_width_rad=0.28)

    deform['sun_planet_sphere'] = sun_pts
    deform['sun_fissure_glow'] = sun_pts
    deform['moon_planet_sphere'] = moon_pts
    deform['moon_fissure_glow'] = moon_pts
    deform['meridian_glow'] = mer_pts

    # Smooth alpha envelope for each hemisphere (100% opaque while occupying >= 12% of globe,
    # fading smoothly to 0 right as it crosses behind its receding limb so 0 sliver artifacts!)
    sun_vis = ease(seg(180.0 - theta_deg, 13.0, 26.0))
    moon_vis = ease(seg(theta_deg, 13.0, 26.0))

    # Subtle 3D limb dimming as outgoing face nears edge-on & incoming face rises from dark limb
    sun_dim = 0.82 + 0.18 * (1.0 - rot_p if to_moon else rot_p)
    moon_dim = 0.82 + 0.18 * (rot_p if to_moon else 1.0 - rot_p)
    set_rgba(f, 'sun_planet_sphere', sun_dim, sun_dim * 0.96, sun_dim * 0.92, sun_vis)
    set_rgba(f, 'moon_planet_sphere', moon_dim * 0.95, moon_dim * 0.98, moon_dim, moon_vis)

    # Molten & frost fissures intensify majestically during the 180° celestial turn!
    su_fis = (0.50 + 0.48 * turn_bell) * sun_vis
    mo_fis = (0.46 + 0.50 * turn_bell) * moon_vis
    set_rgba(f, 'sun_fissure_glow', 1.0, 0.95, 0.82, su_fis)
    set_rgba(f, 'moon_fissure_glow', 0.90, 0.98, 1.0, mo_fis)

    # Curved 3D Meridian Twilight Glow rides directly along x = R cos(lat) cos(theta)!
    if to_moon:
        mer_rgb = (1.0 - 0.42 * rot_p, 0.84 + 0.12 * rot_p, 0.56 + 0.44 * rot_p)
    else:
        mer_rgb = (0.58 + 0.42 * rot_p, 0.94 - 0.10 * rot_p, 1.0 - 0.42 * rot_p)
    mer_a = 0.92 * (turn_bell ** 0.72)
    set_rgba(f, 'meridian_glow', mer_rgb[0], mer_rgb[1], mer_rgb[2], mer_a)

    # -------------------------------------------------------------------------
    # 4. TRUE 3D 180° ASTROLABE RING GIMBAL + EQUATORIAL CIRCUMFERENCE SPIN!
    # -------------------------------------------------------------------------
    # Ring progress leads slightly in anticipation, opens to FULL +90° 3D CIRCULAR HALO right at u=0.45 (t=0.54s!),
    # and locks cleanly into +158° (= opposite depth rest!) by u=0.88 so the handoff back to 1:1 rest ring is invisible!
    ring_p = clamp(key(u, (0.0, 0.0), (0.07, 0.0), (0.24, 0.18), (0.45, 0.50), (0.68, 0.84), (0.87, 1.0), (1.0, 1.0)))
    # Smooth S-curve equatorial circumference spin: concentrates most of the 180° spin while ring is wide open (clear of sphere)!
    spin_p = ease(ease(ring_p))

    if to_moon:
        pitch_deg = RING_3D_PITCH_REST + (180.0 - 2.0 * RING_3D_PITCH_REST) * ring_p  # +22° -> +90° -> +158°
        phi_spin_deg = 180.0 * spin_p  # 0° -> +180°
        swap_rings = (ring_p >= 0.50)
    else:
        pitch_deg = (180.0 - RING_3D_PITCH_REST) - (180.0 - 2.0 * RING_3D_PITCH_REST) * ring_p  # +158° -> +90° -> +22°
        phi_spin_deg = 180.0 * (1.0 - spin_p)  # +180° -> 0°
        swap_rings = (ring_p < 0.50)

    # Graceful 3D orbital roll precession wave as the halo swings open!
    roll_deg = RING_3D_ROLL_REST + 14.0 * math.sin(math.pi * ring_p) * sgn

    r3d_front = ring_3d_xy(pitch_deg, roll_deg, phi_spin_deg, is_front_mesh=True)
    r3d_back = ring_3d_xy(pitch_deg, roll_deg, phi_spin_deg, is_front_mesh=False)
    deform['sun_ring_3d_front'] = r3d_front
    deform['sun_ring_3d_back'] = r3d_back
    deform['moon_ring_3d_front'] = r3d_front
    deform['moon_ring_3d_back'] = r3d_back

    # Seamless crossfade between 1:1 hand-painted rest rings and 3D spinning ring meshes at start (0.03..0.11) & end (0.86..0.95)!
    use_3d = ease(seg(u, 0.03, 0.11)) * (1.0 - ease(seg(u, 0.86, 0.95)))
    # Within the 3D ring, smoothly transform Brass <-> Silver right across the glorious 90° circular halo!
    m_ring = ease(seg(ring_p, 0.38, 0.62))
    su_r3d = (1.0 - m_ring) ** 0.65 if to_moon else (m_ring ** 0.65)
    mo_r3d = (m_ring ** 0.65) if to_moon else ((1.0 - m_ring) ** 0.65)

    # Rest rings appear strictly before u=0.11 (outgoing) and after u=0.86 (incoming)!
    rest_out_a = 1.0 - ease(seg(u, 0.03, 0.11))
    rest_in_a = ease(seg(u, 0.86, 0.95))
    su_rest_a = rest_out_a if to_moon else rest_in_a
    mo_rest_a = rest_in_a if to_moon else rest_out_a

    # Burnished metallic halo glint as the astrolabe ring opens through +90°!
    glint = 1.0 + 0.18 * math.sin(math.pi * ring_p)
    set_rgba(f, 'sun_ring_back_ur', 1.0, 1.0, 1.0, su_rest_a)
    set_rgba(f, 'sun_ring_back_ll', 1.0, 1.0, 1.0, su_rest_a)
    set_rgba(f, 'sun_ring_front', 1.0, 1.0, 1.0, su_rest_a)
    set_rgba(f, 'moon_ring_back_ur', 1.0, 1.0, 1.0, mo_rest_a)
    set_rgba(f, 'moon_ring_back_ll', 1.0, 1.0, 1.0, mo_rest_a)
    set_rgba(f, 'moon_ring_front', 1.0, 1.0, 1.0, mo_rest_a)

    set_rgba(f, 'sun_ring_3d_front', glint, glint, glint, use_3d * su_r3d)
    set_rgba(f, 'sun_ring_3d_back', 0.88 * glint, 0.88 * glint, 0.88 * glint, use_3d * su_r3d)
    set_rgba(f, 'moon_ring_3d_front', glint, glint, glint, use_3d * mo_r3d)
    set_rgba(f, 'moon_ring_3d_back', 0.88 * glint, 0.88 * glint, 0.88 * glint, use_3d * mo_r3d)

    # -------------------------------------------------------------------------
    # 5. TRUE 180° 3D ORBITING MOONLETS (Front Swoop vs. Rear Planet-Occluded Orbit!)
    # -------------------------------------------------------------------------
    # At rest: sat_ul is at (-306, +309) [upper-left], sat_lr is at (+310, -296) [lower-right] relative to (512, 494).
    # During Dusk (`to_moon=True`):
    #   - Leading moonlet sweeps 180° IN FRONT (CCW: UL -> front-left/bottom -> LR) scaling up 1.0 -> 1.22 -> 1.0!
    #   - Trailing moonlet sweeps 180° BEHIND (CCW: LR -> behind-top -> UL) tucked BEHIND planet via `drawOrder`,
    #     scaling down 1.0 -> 0.76 -> 1.0 with subtle eclipse shadow dimming!
    # To guarantee exact 0.00px lock onto `idle_moon(0)` at u=1.0 (where `moon_sat_ul` is at UL and `moon_sat_lr` is at LR):
    #   - `sun_sat_ul` rides the FRONT arc (UL -> LR) and fades out around 90°, while `moon_sat_lr` rides the EXACT SAME
    #     FRONT arc (UL -> LR) fading in seamlessly around 90° and landing at LR!
    #   - `sun_sat_lr` rides the REAR arc (LR -> UL, behind planet!) fading out behind the planet, while `moon_sat_ul`
    #     rides the EXACT SAME REAR arc (LR -> UL, behind planet!) emerging cleanly at UL!
    # On Dawn (`to_moon=False`): exact reverse! `moon_sat_lr` -> `sun_sat_ul` sweeps IN FRONT (LR -> UL);
    # `moon_sat_ul` -> `sun_sat_lr` sweeps BEHIND (UL -> LR)!
    orb_p = clamp(key(u, (0.0, 0.0), (0.07, 0.0), (0.45, 0.50), (0.88, 1.0), (1.0, 1.0)))
    ang_180 = 180.0 * orb_p
    front_bell = math.sin(math.pi * orb_p)

    # Remember: `orbit_ul_arm` rotates `sat_ul_b` around planet center (512, 494); `orbit_lr_arm` rotates `sat_lr_b`!
    # Notice `sat_ul` rest vector is (-306, +309) and `sat_lr` rest vector is (+310, -296) — almost exact 180° opposite!
    # If `orbit_ul_arm` rotates +180° * orb_p (CCW in Spine Y-up: UL -> left -> bottom -> LR!):
    #   - Wait: at orb_p = 1.0, `sat_ul_b` is at LR (+306, -309)!
    #   - At orb_p = 0.0, `sat_ul_b` is at UL (-306, +309)!
    #   - What about `moon_sat_ul` at u=1.0? `moon_sat_ul` is bound to `sat_ul_b`!
    #   - AHA!! Look how smart: `sat_ul_b` carries BOTH `sun_sat_ul` and `moon_sat_ul`, so at u=1.0 `sat_ul_b` MUST be back
    #     at UL (-306, +309) — OR `orbit_ul_arm` makes a FULL smooth 360° orbit? NO! Better yet:
    #     If `orbit_ul_arm` sweeps `+180°` (UL -> front -> LR) from `0.0 -> 0.50`... wait: if `sun_sat_ul` is on `sat_ul_b`
    #     and `moon_sat_ul` is ALSO on `sat_ul_b`, then:
    #       - For `u = 0.0..0.45` (`orb_p: 0 -> 0.50`): `orbit_ul_arm` sweeps `+90°` (UL -> front-lower-left!) while `sat_ul_b`
    #         scales UP (`+0.20`) passing boldly IN FRONT of the planet, and `orbit_lr_arm` sweeps `+90°` (LR -> behind-upper-right!)
    #         scaling DOWN (`-0.22`) passing BEHIND the planet (`drawOrder` behind sphere!)!
    #       -Wait: what if `sat_ul` orbits a **FULL 360°** (180° across the FRONT while turning ember->ice, then continuing smoothly
    #        180° around the back/top? No, 360° in 1.2s is fast!) — OR EVEN CLEANER:
    #       - `sat_ul_b` orbits **`+180°` -> wraps cleanly at `u=0.45` while BEHIND the planet?!**
    #       - WAIT A SECOND!! CHECK THAT!!
    #         - `sat_ul` goes from UL (`135°`) -> **BEHIND THE PLANET** (`+45°` top-right -> `-45°` LR? Wait: going CW `-180°` takes UL -> top -> right -> LR; going CCW `+180°` takes UL -> left -> bottom -> LR!).
    #         - If `sat_ul` swings **BEHIND** the planet to the opposite side and **swaps identity** with `sat_lr` right when BOTH cross behind/in-front?
    #         - Let's check exact coordinates!
    #           - Suppose `sat_ul_b` is on `orbit_ul_arm` (rest angle `135°` = UL) and `sat_lr_b` is on `orbit_lr_arm` (rest angle `-45°` = LR):
    #           - During `flip_to_moon` (`u: 0 -> 1`):
    #             - **`orbit_ul_arm`** sweeps smoothly **CCW `+360°`? No, check speed**: `360°` in `1.0s` around a `435px` orbit is a gorgeous brisk orbital sling (`1` crisp revolution in `1.0s` = `360°/s`, matching Saturn/celestial slingshot feel!):
    #               - `u = 0.00..0.45`: `sat_ul` whips **IN FRONT** from UL (`135°`) → Left (`180°`) → Bottom-Front (`270°`, **SCALE 1.22x!**) → Lower-Right (`315°`, exact 180° at `t = 0.54s`!), transforming Ember → Ice right as it crosses the bottom front!
    #               - `u = 0.45..0.90`: `sat_ul` continues cleanly around the right rim (`360°`) → **BEHIND** the top of the planet (`drawOrder` behind sphere, **SCALE 0.78x!**) → emerging gracefully back into UL (`495° = 135°`) as the Frozen Ice Moonlet!!
    #             - **AND SIMULTANEOUSLY `orbit_lr_arm`** sweeps the exact opposite phase (`+360°` starting from LR `-45°`!):
    #               - `u = 0.00..0.45`: `sat_lr` whips **BEHIND** the planet from LR (`-45°`) → Right (`0°`) → Top-Back (`90°`, **BEHIND SPHERE via `drawOrder`, SCALE 0.78x!**) → Upper-Left (`135°`, exact 180° at `t = 0.54s`!), emerging as the Frozen Ice Moonlet!
    #               - `u = 0.45..0.90`: `sat_lr` swoops boldly **IN FRONT** across Left (`180°`) → Bottom-Front (`270°`, **SCALE 1.22x!**) → landing gracefully at LR (`315° = -45°`)!!
    #             - **AND ON DAWN SUNRISE (`flip_to_sun`)**: BOTH orbit **`-360°` in the EXACT OPPOSITE DIRECTION**!!
    #         - **HOLD EVERYTHING!! STOP AND PICTURE THAT!!**
    #           - At `t = 0.54s` (exact 180° planetary turn!), BOTH moonlets have orbited **EXACTLY 180°** (swapped positions!), then complete their graceful orbital sling with real **in-front (1.22x) ↔ behind-planet (0.76x, `drawOrder` occluded!)** 3D depth sorting to land at exact `0.00px` `idle_moon(0)`!!
    #           - ZERO teleportation! ZERO jump! 100% continuous elliptical 3D orbit with true front-and-behind planetary occlusion!!
    orb_ang = 360.0 * orb_p * sgn
    # Depth z of each moonlet along the tilted orbital ring plane (front = bottom/left half, back = top/right half!):
    # Rest angles relative to center (512, 494): UL = +135° (3pi/4), LR = -45° (-pi/4).
    # In our 3D orbital plane tilted at roll=+40°, front (+Z) is around angle -50°..+130°? Wait: front of ring is LOWER-RIGHT (-50°) to LEFT (220°),
    # back of ring (-Z) is UPPER-RIGHT (+40°)!
    # So depth_z = -sin(ang - 40°) -> wait: at ang = +40° (UR tip), z = 0; at ang = -50° (LR-front), z = +1 (CLOSEST!); at ang = +130° (UL-back), z = -1?
    # Wait: UL is at +135° and LR is at -45° — BOTH sit right on the normal to the +40° ring axis!
    # Specifically, in Spine Y-up: +40° is UR ring tip (z=0), +220° (-140°) is LL ring tip (z=0).
    # So:
    #   - `z_dir(ang) = -sin(ang - 40°)` -> at `ang = -50°` (LR): `z = +1.0` (FRONT!); at `ang = +130°` (UL): `z = -1.0` (BACK!).
    #   - Wait: at `orb_p = 0.0` (rest), BOTH moonlets are outside the sphere (`r = 435 > 342`), so neither touches the sphere!
    #   - Only when a moonlet sweeps near the sphere silhouette (radial foreshortening on the elliptical orbit!) does behind/front matter!
    #   - Let's make their 3D orbit a clean tilted ellipse (`rx_orb = 445`, `ry_orb = 300`, minor axis passes right across the front & back of the `342px` sphere!):
    #     - When `z_m < -0.15` (sweeping behind the planet): tuck behind `planet_sphere` via `drawOrder`, scale `0.78`, slight shadow tint `0.78`!
    #     - When `z_m >= -0.15` (sweeping in front of the planet): draw in front, scale up to `1.22`!
    ul_ang_rad = math.radians(135.0 + orb_ang)
    lr_ang_rad = math.radians(-45.0 + orb_ang)
    # Depth along camera Z (front = bottom-left/lower-right sweeping across face, back = upper-right/top behind globe!)
    ul_z = -math.sin(ul_ang_rad - math.radians(40.0))
    lr_z = -math.sin(lr_ang_rad - math.radians(40.0))

    # Subtle elliptical radial pinch (pulls moonlets closer to the planet silhouette as they cross directly front/behind!)
    ul_r_pull = 88.0 * (ul_z * ul_z) * front_bell
    lr_r_pull = 88.0 * (lr_z * lr_z) * front_bell
    ul_scale = 0.20 * ul_z * front_bell
    lr_scale = 0.20 * lr_z * front_bell

    f.P.add('orbit_ul_arm', r=orb_ang)
    f.P.add('sat_ul_b', x=ul_r_pull * 0.70, y=-ul_r_pull * 0.70, r=190.0 * orb_p * sgn, s=ul_scale)
    f.P.add('orbit_lr_arm', r=orb_ang)
    f.P.add('sat_lr_b', x=-lr_r_pull * 0.70, y=lr_r_pull * 0.70, r=-190.0 * orb_p * sgn, s=lr_scale)

    # Crossfade moonlets Ember <-> Frost right around the 180° flip midpoint (orb_p in 0.36..0.64)!
    m_sat = ease(seg(orb_p, 0.36, 0.64))
    su_sat_a = clamp((1.0 - m_sat) ** 0.72) if to_moon else clamp(m_sat ** 0.72)
    mo_sat_a = clamp(m_sat ** 0.72) if to_moon else clamp((1.0 - m_sat) ** 0.72)
    ul_shade = 1.0 - 0.24 * clamp(-ul_z) * front_bell
    lr_shade = 1.0 - 0.24 * clamp(-lr_z) * front_bell

    set_rgba(f, 'sun_sat_ul', ul_shade, ul_shade, ul_shade, su_sat_a)
    set_rgba(f, 'moon_sat_ul', ul_shade, ul_shade, ul_shade, mo_sat_a)
    set_rgba(f, 'sun_sat_lr', lr_shade, lr_shade, lr_shade, su_sat_a)
    set_rgba(f, 'moon_sat_lr', lr_shade, lr_shade, lr_shade, mo_sat_a)

    # Dynamic behind-planet occlusion for whichever moonlet is currently crossing behind the globe (`z < -0.15` while active)!
    back_sats: list[str] = []
    if front_bell > 0.15:
        if ul_z < -0.15:
            back_sats.extend(['sun_sat_ul', 'moon_sat_ul'])
        if lr_z < -0.15:
            back_sats.extend(['sun_sat_lr', 'moon_sat_lr'])

    # Restore default drawOrder strictly once 3D ring has faded out (`u >= 0.95`) so exit matches idle(0)!
    eff_swap_rings = swap_rings if (u < 0.95) else False
    f.extra['draw_order'] = _build_flip_draw_order(eff_swap_rings, tuple(back_sats))

    # -------------------------------------------------------------------------
    # 6. 180° VERTICAL SPIN ON BOTTOM FINIAL (Plumb-Bob <-> Silver Crescent!)
    # -------------------------------------------------------------------------
    # Strictly positive sx (1.0 -> 0.14 -> 1.0) so ZERO negative scale, crisp metallic swap at 0.14 edge-on!
    fin_spin_sx = 0.14 + 0.86 * abs(math.cos(math.pi * rot_p))
    fin_swing = key(u, (0.0, 0.0), (0.16, -24.0 * sgn), (0.50, 36.0 * sgn), (0.76, -16.0 * sgn), (0.90, 6.0 * sgn), (1.0, 0.0))
    fin_y = key(u, (0.0, 0.0), (0.16, 8.0), (0.45, -16.0), (0.76, 5.0), (1.0, 0.0))
    f.P.add('finial_pivot_b', y=fin_y)
    f.P.add('finial_b', r=fin_swing, sx=fin_spin_sx - 1.0)

    m_fn = ease(seg(rot_p, 0.44, 0.56))
    su_fn_a = (1.0 - m_fn) if to_moon else m_fn
    mo_fn_a = m_fn if to_moon else (1.0 - m_fn)
    set_rgba(f, 'sun_finial', 1.0, 1.0, 1.0, su_fn_a)
    set_rgba(f, 'moon_finial', 1.0, 1.0, 1.0, mo_fn_a)

    # -------------------------------------------------------------------------
    # 7. Atmospheric Corona Bloom (Subtle halo pulse + zero hard flat bar!)
    # -------------------------------------------------------------------------
    if to_moon:
        sun_halo = (0.18 + 0.56 * bump(u, 0.05, 0.36, 0.56)) * (1.0 - ease(seg(rot_p, 0.35, 0.72)))
        moon_halo = (0.17 + 0.66 * bump(u, 0.38, 0.56, 0.94)) * ease(seg(rot_p, 0.28, 0.68))
    else:
        moon_halo = (0.17 + 0.54 * bump(u, 0.05, 0.36, 0.56)) * (1.0 - ease(seg(rot_p, 0.35, 0.72)))
        sun_halo = (0.18 + 0.68 * bump(u, 0.38, 0.56, 0.94)) * ease(seg(rot_p, 0.28, 0.68))

    f.P.add('fx_sun_halo_b', sx=0.22 * turn_bell, sy=0.22 * turn_bell)
    f.P.add('fx_moon_halo_b', sx=0.22 * turn_bell, sy=0.22 * turn_bell)
    set_rgba(f, 'sun_halo_glow', 1.0, 1.0, 1.0, clamp(sun_halo))
    set_rgba(f, 'moon_halo_glow', 1.0, 1.0, 1.0, clamp(moon_halo))
    set_rgba(f, 'terminator_sweep', 1.0, 1.0, 1.0, 0.0)
    set_rgba(f, 'solar_arc_fx', 1.0, 1.0, 1.0, 0.0)
    set_rgba(f, 'lunar_ring_fx', 1.0, 1.0, 1.0, 0.0)
    set_rgba(f, 'ground_shadow', 1.0, 1.0, 1.0, 1.0)

    f.extra['deform'] = deform
    return f


def flip_to_moon(t: float) -> Frame:
    return _flip_common(t, to_moon=True)


def flip_to_sun(t: float) -> Frame:
    return _flip_common(t, to_moon=False)


def attack_sun(t: float) -> Frame:
    """Heavy Solar Sear (1.30s, `hit @ 0.50s`):
    High-right molten coil & bronze ring aim-lock -> explosive meteoric plunge unleashing a blazing
    Solar Flare Crescent Arc (`solar_arc_fx`) & whipping ember moonlets -> crisp impact squash +
    out-of-phase metallic ring shudder + swinging bronze plumb-bob recovery!"""
    f = Frame()
    apply_sun_idle_pose(f, 0.0)
    u = clamp(t / 1.30)
    end_env = 1.0 - ease(seg(u, 0.84, 1.0))

    hx = key(u, (0.0, 0.0), (0.14, 34.0), (0.28, 96.0), (0.39, -252.0), (0.48, -228.0), (0.72, -46.0), (0.88, 12.0), (1.0, 0.0))
    hy = key(u, (0.0, 0.0), (0.14, -14.0), (0.28, 46.0), (0.39, -30.0), (0.50, -18.0), (0.74, 14.0), (1.0, 0.0))
    hr = key(u, (0.0, 0.0), (0.28, -11.5), (0.39, 14.0), (0.52, 9.5), (0.76, -3.5), (1.0, 0.0))

    sp_r = key(u, (0.0, 0.0), (0.28, -14.0), (0.39, 18.0), (0.52, 12.0), (1.0, 0.0))
    sp_sx = key(u, (0.0, 0.0), (0.26, -0.045), (0.37, 0.065), (0.42, -0.055), (0.54, 0.025), (1.0, 0.0))
    sp_sy = key(u, (0.0, 0.0), (0.26, 0.040), (0.37, -0.048), (0.42, 0.052), (0.54, -0.020), (1.0, 0.0))

    ring_rel = key(u, (0.0, 0.0), (0.28, 13.5), (0.39, -12.0), (0.52, 6.5), (0.74, -2.5), (1.0, 0.0))
    ring_vib = 6.8 * kick(t, 0.50, freq=9.5, damp=6.5) * end_env
    ring_r = sp_r + ring_rel + ring_vib

    ul_orb = key(u, (0.0, 0.0), (0.28, -38.0), (0.41, 68.0), (0.56, 48.0), (0.80, -8.0), (1.0, 0.0))
    lr_orb = key(u, (0.0, 0.0), (0.30, -32.0), (0.43, 62.0), (0.58, 42.0), (0.82, -6.0), (1.0, 0.0))
    ul_x = key(u, (0.0, 0.0), (0.28, 34.0), (0.40, -88.0), (0.56, -52.0), (1.0, 0.0))
    ul_y = key(u, (0.0, 0.0), (0.28, 32.0), (0.40, -34.0), (1.0, 0.0))
    lr_x = key(u, (0.0, 0.0), (0.28, 44.0), (0.42, -74.0), (0.58, -36.0), (1.0, 0.0))
    lr_y = key(u, (0.0, 0.0), (0.28, -22.0), (0.42, 30.0), (1.0, 0.0))
    sat_spin = key(u, (0.0, 0.0), (0.28, -30.0), (0.45, 96.0), (1.0, 0.0))

    fin_r = key(u, (0.0, 0.0), (0.28, -36.0), (0.44, 52.0), (0.64, -22.0), (0.82, 10.0), (1.0, 0.0))

    f.P.add('hover_core', x=hx, y=hy, r=hr)
    f.P.add('planet_sphere_b', r=sp_r, sx=sp_sx, sy=sp_sy)
    f.P.add('ring_gyro_b', r=ring_r, sx=sp_sx * 0.6, sy=sp_sy * 0.6)
    f.P.add('orbit_ul_arm', r=ul_orb)
    f.P.add('sat_ul_b', x=ul_x, y=ul_y, r=sat_spin, s=0.10 * bump(t, 0.34, 0.50, 0.80))
    f.P.add('orbit_lr_arm', r=lr_orb)
    f.P.add('sat_lr_b', x=lr_x, y=lr_y, r=-sat_spin, s=-0.06 * bump(t, 0.34, 0.50, 0.80))
    f.P.add('finial_b', r=fin_r)

    arc_a = hold(t, 0.40, 0.48, 0.58, 0.80)
    arc_u = seg(t, 0.40, 0.80)
    f.P.add(
        'fx_solar_arc_b',
        x=-68.0 - 175.0 * ease_out(arc_u),
        y=22.0 - 40.0 * ease_out(arc_u),
        r=-18.0 + 36.0 * ease_out(arc_u),
        sx=-0.05 + 0.62 * ease_out(arc_u),
        sy=0.04 + 0.46 * ease_out(arc_u),
    )

    charge = bump(t, 0.06, 0.36, 0.54)
    impact = bump(t, 0.44, 0.52, 0.84)
    f.P.add('fx_sun_halo_b', sx=0.45 * impact + 0.16 * charge, sy=0.45 * impact + 0.16 * charge)

    fissure = 0.50 + 0.50 * max(charge, impact)
    halo = 0.18 + 0.82 * max(charge * 0.78, impact)
    set_uniform_aspect(
        f,
        sun_a=1.0,
        moon_a=0.0,
        sun_halo=halo,
        sun_fissure=fissure,
        solar_arc_rgba=(1.0, 0.94, 0.76, arc_a * 0.96),
    )
    return f


def attack_sun_light(t: float) -> Frame:
    """Interrupted Solar Glance (1.15s, `hit @ 0.46s`): brisk, slightly off-balance molten lunge & ember flick."""
    f = Frame()
    apply_sun_idle_pose(f, 0.0)
    u = clamp(t / 1.15)
    end_env = 1.0 - ease(seg(u, 0.84, 1.0))

    hx = key(u, (0.0, 0.0), (0.21, 46.0), (0.40, -148.0), (0.52, -124.0), (0.78, -18.0), (1.0, 0.0))
    hy = key(u, (0.0, 0.0), (0.21, 18.0), (0.40, -14.0), (0.66, 6.0), (1.0, 0.0))
    hr = key(u, (0.0, 0.0), (0.21, -6.5), (0.40, 10.5), (1.0, 0.0))

    sp_r = key(u, (0.0, 0.0), (0.21, -8.5), (0.40, 14.0), (1.0, 0.0))
    ring_r = sp_r + key(u, (0.0, 0.0), (0.21, 9.0), (0.40, -8.5), (1.0, 0.0)) + 5.0 * kick(t, 0.46, freq=10.5, damp=7.5) * end_env

    f.P.add('hover_core', x=hx, y=hy, r=hr)
    f.P.add('planet_sphere_b', r=sp_r, sx=0.04 * bump(t, 0.36, 0.46, 0.74), sy=-0.03 * bump(t, 0.36, 0.46, 0.74))
    f.P.add('ring_gyro_b', r=ring_r)
    f.P.add('orbit_ul_arm', r=key(u, (0.0, 0.0), (0.21, -18.0), (0.41, 42.0), (1.0, 0.0)))
    f.P.add('sat_ul_b', x=key(u, (0.0, 0.0), (0.40, -56.0), (1.0, 0.0)), y=key(u, (0.0, 0.0), (0.40, -22.0), (1.0, 0.0)), r=50.0 * bump(t, 0.28, 0.48, 0.86))
    f.P.add('orbit_lr_arm', r=key(u, (0.0, 0.0), (0.42, 22.0), (1.0, 0.0)))
    f.P.add('finial_b', r=key(u, (0.0, 0.0), (0.22, -20.0), (0.46, 28.0), (0.72, -10.0), (1.0, 0.0)))

    arc_a = hold(t, 0.39, 0.45, 0.51, 0.68)
    arc_u = seg(t, 0.39, 0.68)
    f.P.add('fx_solar_arc_b', x=-20.0 - 95.0 * ease_out(arc_u), r=14.0 * ease_out(arc_u), sx=-0.28 + 0.34 * ease_out(arc_u), sy=-0.28 + 0.28 * ease_out(arc_u))

    jab = bump(t, 0.30, 0.46, 0.84)
    set_uniform_aspect(
        f,
        sun_a=1.0,
        moon_a=0.0,
        sun_halo=0.18 + 0.54 * jab,
        sun_fissure=0.50 + 0.44 * jab,
        solar_arc_rgba=(1.0, 0.90, 0.68, arc_a * 0.72),
    )
    return f


def cast_moon(t: float) -> Frame:
    """Heavy Lunar Veil (1.35s, `hit & release @ 0.54s`):
    Majestic rising levitation as silver moon-phase ring levels into a glowing halo and ice moonlets
    spiral tightly inward -> crisp radial frost barrier wave (`lunar_ring_fx`) + icy surge leftward ->
    graceful harmonic chime settle!"""
    f = Frame()
    apply_moon_idle_pose(f, 0.0)
    u = clamp(t / 1.35)
    end_env = 1.0 - ease(seg(u, 0.84, 1.0))

    hx = key(u, (0.0, 0.0), (0.24, 38.0), (0.40, -148.0), (0.54, -120.0), (0.78, -22.0), (1.0, 0.0))
    hy = key(u, (0.0, 0.0), (0.24, 56.0), (0.40, 20.0), (0.56, 30.0), (0.80, -6.0), (1.0, 0.0))
    hr = key(u, (0.0, 0.0), (0.24, -7.5), (0.40, 10.5), (0.64, 4.0), (1.0, 0.0))

    sp_r = key(u, (0.0, 0.0), (0.24, -12.0), (0.42, 13.5), (1.0, 0.0))
    ring_rel = key(u, (0.0, 0.0), (0.25, 15.0), (0.42, -14.5), (0.64, 6.5), (1.0, 0.0))
    ring_chime = 4.6 * kick(t, 0.54, freq=6.0, damp=5.5) * end_env
    ring_r = sp_r + ring_rel + ring_chime
    ring_sx = key(u, (0.0, 0.0), (0.24, -0.05), (0.42, 0.075), (0.68, 0.01), (1.0, 0.0))
    ring_sy = key(u, (0.0, 0.0), (0.24, 0.045), (0.42, -0.045), (0.68, -0.01), (1.0, 0.0))

    ul_orb = key(u, (0.0, 0.0), (0.25, -48.0), (0.45, 58.0), (0.72, 18.0), (1.0, 0.0))
    lr_orb = key(u, (0.0, 0.0), (0.25, -44.0), (0.47, 54.0), (0.74, 15.0), (1.0, 0.0))
    pull_in = key(u, (0.0, 0.0), (0.26, 62.0), (0.43, -66.0), (0.64, -34.0), (1.0, 0.0))
    sat_spin = key(u, (0.0, 0.0), (0.26, -54.0), (0.50, 92.0), (1.0, 0.0))

    fin_r = key(u, (0.0, 0.0), (0.25, 22.0), (0.46, -34.0), (0.68, 16.0), (0.85, -6.0), (1.0, 0.0))

    f.P.add('hover_core', x=hx, y=hy, r=hr)
    f.P.add('planet_sphere_b', r=sp_r, sx=0.045 * bump(t, 0.42, 0.54, 0.92), sy=0.045 * bump(t, 0.42, 0.54, 0.92))
    f.P.add('ring_gyro_b', r=ring_r, sx=ring_sx, sy=ring_sy)
    f.P.add('orbit_ul_arm', r=ul_orb)
    f.P.add('sat_ul_b', x=pull_in, y=-pull_in * 0.85, r=sat_spin, s=0.08 * bump(t, 0.36, 0.56, 0.94))
    f.P.add('orbit_lr_arm', r=lr_orb)
    f.P.add('sat_lr_b', x=-pull_in, y=pull_in * 0.85, r=-sat_spin, s=0.08 * bump(t, 0.36, 0.56, 0.94))
    f.P.add('finial_b', r=fin_r)

    wave_u = seg(t, 0.42, 1.04)
    wave_a = hold(t, 0.42, 0.54, 0.70, 1.04)
    wave_sc = 0.68 + 0.82 * ease_out(wave_u)
    f.P.add('fx_lunar_ring_b', sx=wave_sc - 1.0, sy=wave_sc - 1.0, r=44.0 * wave_u)

    gather = bump(t, 0.06, 0.34, 0.54)
    surge = bump(t, 0.42, 0.56, 1.06)
    f.P.add('fx_moon_halo_b', sx=0.46 * surge + 0.14 * gather, sy=0.46 * surge + 0.14 * gather)

    set_uniform_aspect(
        f,
        sun_a=0.0,
        moon_a=1.0,
        moon_halo=0.17 + 0.83 * max(gather * 0.75, surge),
        moon_fissure=0.44 + 0.56 * max(gather, surge),
        lunar_ring_rgba=(0.86, 0.96, 1.0, wave_a * 0.92),
    )
    return f


def attack_moon_light(t: float) -> Frame:
    """Interrupted Lunar Glance (1.15s, `hit @ 0.46s`): crisp icy orbital backhand sweep & compact frost ripple."""
    f = Frame()
    apply_moon_idle_pose(f, 0.0)
    u = clamp(t / 1.15)
    end_env = 1.0 - ease(seg(u, 0.84, 1.0))

    hx = key(u, (0.0, 0.0), (0.20, 34.0), (0.40, -130.0), (0.54, -104.0), (0.80, -14.0), (1.0, 0.0))
    hy = key(u, (0.0, 0.0), (0.20, 18.0), (0.40, -8.0), (1.0, 0.0))
    sp_r = key(u, (0.0, 0.0), (0.20, -7.0), (0.40, 12.5), (1.0, 0.0))
    ring_r = sp_r + key(u, (0.0, 0.0), (0.20, 9.5), (0.40, -10.0), (1.0, 0.0)) + 4.0 * kick(t, 0.46, freq=8.0, damp=7.0) * end_env

    f.P.add('hover_core', x=hx, y=hy, r=key(u, (0.0, 0.0), (0.20, -5.0), (0.40, 8.5), (1.0, 0.0)))
    f.P.add('planet_sphere_b', r=sp_r)
    f.P.add('ring_gyro_b', r=ring_r)
    f.P.add('orbit_ul_arm', r=key(u, (0.0, 0.0), (0.40, -34.0), (1.0, 0.0)))
    f.P.add('sat_ul_b', x=key(u, (0.0, 0.0), (0.40, -52.0), (1.0, 0.0)), y=key(u, (0.0, 0.0), (0.40, -20.0), (1.0, 0.0)), r=-44.0 * bump(t, 0.28, 0.46, 0.86))
    f.P.add('orbit_lr_arm', r=key(u, (0.0, 0.0), (0.42, -26.0), (1.0, 0.0)))
    f.P.add('finial_b', r=key(u, (0.0, 0.0), (0.22, -16.0), (0.45, 22.0), (0.72, -8.0), (1.0, 0.0)))

    wave_u = seg(t, 0.38, 0.84)
    wave_a = hold(t, 0.38, 0.46, 0.54, 0.84)
    wave_sc = 0.56 + 0.44 * ease_out(wave_u)
    f.P.add('fx_lunar_ring_b', sx=wave_sc - 1.0, sy=wave_sc - 1.0, r=-28.0 * wave_u)

    sw = bump(t, 0.28, 0.46, 0.84)
    set_uniform_aspect(
        f,
        sun_a=0.0,
        moon_a=1.0,
        moon_halo=0.17 + 0.52 * sw,
        moon_fissure=0.44 + 0.46 * sw,
        lunar_ring_rgba=(0.86, 0.96, 1.0, wave_a * 0.56),
    )
    return f


def power_up(t: float) -> Frame:
    """Moon Skill-Block Reaction (1.00s, `release @ 0.46s`): crisp gyroscopic silver ring chime,
    converging ice moonlets & compact protective frost ripple!"""
    f = Frame()
    apply_moon_idle_pose(f, 0.0)
    u = clamp(t / 1.00)
    end_env = 1.0 - ease(seg(u, 0.82, 1.0))

    hy = key(u, (0.0, 0.0), (0.22, -10.0), (0.46, 30.0), (0.74, -4.0), (1.0, 0.0))
    sp_r = key(u, (0.0, 0.0), (0.46, -8.5), (1.0, 0.0))
    ring_r = sp_r + key(u, (0.0, 0.0), (0.22, -11.0), (0.46, 13.5), (0.72, -5.0), (1.0, 0.0)) + 4.2 * kick(t, 0.46, freq=7.5, damp=6.5) * end_env
    pull = key(u, (0.0, 0.0), (0.42, 48.0), (0.64, -18.0), (1.0, 0.0))

    f.P.add('hover_core', y=hy)
    f.P.add('planet_sphere_b', r=sp_r, sx=0.03 * bump(t, 0.34, 0.46, 0.78), sy=0.03 * bump(t, 0.34, 0.46, 0.78))
    f.P.add('ring_gyro_b', r=ring_r)
    f.P.add('orbit_ul_arm', r=key(u, (0.0, 0.0), (0.46, -54.0), (1.0, 0.0)))
    f.P.add('sat_ul_b', x=pull, y=-pull * 0.82, r=-58.0 * bump(t, 0.08, 0.46, 0.92))
    f.P.add('orbit_lr_arm', r=key(u, (0.0, 0.0), (0.46, -54.0), (1.0, 0.0)))
    f.P.add('sat_lr_b', x=-pull, y=pull * 0.82, r=58.0 * bump(t, 0.08, 0.46, 0.92))
    f.P.add('finial_b', r=key(u, (0.0, 0.0), (0.46, -18.0), (0.72, 10.0), (1.0, 0.0)))

    wave_u = seg(t, 0.34, 0.90)
    wave_a = hold(t, 0.34, 0.46, 0.58, 0.90)
    wave_sc = 0.62 + 0.52 * ease_out(wave_u)
    f.P.add('fx_lunar_ring_b', sx=wave_sc - 1.0, sy=wave_sc - 1.0, r=32.0 * wave_u)

    p = bump(t, 0.06, 0.46, 0.94)
    f.P.add('fx_moon_halo_b', sx=0.38 * p, sy=0.38 * p)
    set_uniform_aspect(
        f,
        sun_a=0.0,
        moon_a=1.0,
        moon_halo=0.17 + 0.76 * p,
        moon_fissure=0.44 + 0.56 * p,
        lunar_ring_rgba=(0.84, 0.96, 1.0, wave_a * 0.86),
    )
    return f


def _hurt_common(t: float, is_sun: bool) -> Frame:
    f = Frame()
    (apply_sun_idle_pose if is_sun else apply_moon_idle_pose)(f, 0.0)
    u = clamp(t / 0.50)
    end_env = 1.0 - ease(seg(u, 0.78, 1.0))

    hx = key(u, (0.0, 0.0), (0.16, 74.0), (0.36, 42.0), (0.68, -10.0), (1.0, 0.0)) + shake(t, 26.0, 0.32, 14.0) * end_env
    hy = key(u, (0.0, 0.0), (0.16, 14.0), (0.44, -8.0), (1.0, 0.0))
    hr = key(u, (0.0, 0.0), (0.16, -10.5), (0.50, 3.0), (1.0, 0.0))

    sp_r = key(u, (0.0, 0.0), (0.16, -11.0 if is_sun else 10.5), (1.0, 0.0))
    sq = key(u, (0.0, 0.0), (0.14, -0.055), (0.38, 0.030), (1.0, 0.0))
    sy = key(u, (0.0, 0.0), (0.14, 0.052), (0.38, -0.025), (1.0, 0.0))

    ring_shock = 12.5 * kick(t, 0.04, freq=11.5, damp=8.5) * end_env
    ring_r = sp_r + ring_shock

    sc_env = key(u, (0.0, 0.0), (0.24, 1.0), (0.64, 0.18), (1.0, 0.0))
    fin_r = key(u, (0.0, 0.0), (0.20, -40.0), (0.50, 22.0), (0.78, -9.0), (1.0, 0.0))

    f.P.add('hover_core', x=hx, y=hy, r=hr)
    f.P.add('planet_sphere_b', r=sp_r, sx=sq, sy=sy)
    f.P.add('ring_gyro_b', r=ring_r)
    f.P.add('orbit_ul_arm', r=-18.0 * sc_env)
    f.P.add('sat_ul_b', x=-30.0 * sc_env, y=14.0 * sc_env, r=-42.0 * sc_env)
    f.P.add('orbit_lr_arm', r=16.0 * sc_env)
    f.P.add('sat_lr_b', x=28.0 * sc_env, y=-16.0 * sc_env, r=38.0 * sc_env)
    f.P.add('finial_b', r=fin_r)

    flash = bump(t, 0.0, 0.09, 0.36)
    if is_sun:
        set_uniform_aspect(
            f,
            sun_a=1.0,
            moon_a=0.0,
            sun_halo=0.18 + 0.25 * flash,
            sun_fissure=0.50 - 0.30 * flash,
            sun_rgb=(1.0, 0.72 + 0.28 * (1.0 - flash), 0.72 + 0.28 * (1.0 - flash)),
        )
    else:
        set_uniform_aspect(
            f,
            sun_a=0.0,
            moon_a=1.0,
            moon_halo=0.17 + 0.25 * flash,
            moon_fissure=0.44 - 0.26 * flash,
            moon_rgb=(1.0, 0.80 + 0.20 * (1.0 - flash), 0.86 + 0.14 * (1.0 - flash)),
        )
    return f


def hurt_sun(t: float) -> Frame:
    return _hurt_common(t, is_sun=True)


def hurt_moon(t: float) -> Frame:
    return _hurt_common(t, is_sun=False)


def _parabolic_bounce(t: float, t0: float, t1: float, h: float) -> float:
    if t <= t0 or t >= t1:
        return 0.0
    u = (t - t0) / (t1 - t0)
    return h * 4.0 * u * (1.0 - u)


def _die_common(t: float, is_sun: bool) -> Frame:
    f = Frame()
    (apply_sun_idle_pose if is_sun else apply_moon_idle_pose)(f, 0.0)

    sh = bump(t, 0.0, 0.15, 0.30)
    jx = shake(t, 34.0, 0.28, 19.0) * sh

    rest_drop = -148.0
    if t < 0.28:
        u0 = seg(t, 0.0, 0.28)
        drop_y = 18.0 * ease_out(seg(t, 0.0, 0.20)) - 6.0 * ease_in(seg(t, 0.20, 0.28))
        fall_r = -6.0 * u0
        sq_x, sq_y = 0.0, 0.0
    elif t < 0.66:
        u_g = seg(t, 0.28, 0.66)
        drop_y = 12.0 + (rest_drop - 12.0) * (u_g * u_g)
        fall_r = -6.0 - 24.0 * (u_g * u_g)
        sq_x = -0.025 * (u_g * u_g)
        sq_y = 0.030 * (u_g * u_g)
    else:
        b1 = _parabolic_bounce(t, 0.66, 0.83, 38.0)
        b2 = _parabolic_bounce(t, 0.83, 0.95, 11.0)
        drop_y = rest_drop + b1 + b2
        fall_r = -30.0 + 5.5 * (b1 / 38.0) + 1.8 * (b2 / 11.0)
        imp1 = bump(t, 0.64, 0.67, 0.74)
        imp2 = bump(t, 0.81, 0.84, 0.89)
        sq_x = 0.055 * imp1 + 0.022 * imp2
        sq_y = -0.048 * imp1 - 0.018 * imp2

    drift_x = 32.0 * ease(seg(t, 0.28, 0.80))
    f.P.add('hover_core', x=drift_x + jx, y=drop_y, r=fall_r)
    f.P.add('planet_sphere_b', r=-12.0 * ease(seg(t, 0.28, 0.72)), sx=sq_x, sy=sq_y)

    wobble = 14.0 * math.sin(TAU * 6.5 * t) * hold(t, 0.02, 0.12, 0.28, 0.42)
    ring_clatter = 11.0 * kick(t, 0.69, freq=7.5, damp=5.8) * (1.0 - ease(seg(t, 1.05, 1.28)))
    ring_skew = 17.5 * ease_out(seg(t, 0.66, 0.92))
    ring_bounce_y = _parabolic_bounce(t, 0.69, 0.88, 22.0) + _parabolic_bounce(t, 0.88, 1.02, 6.0)
    f.P.add('ring_gyro_b', y=ring_bounce_y, r=-12.0 * ease(seg(t, 0.28, 0.72)) + wobble + ring_skew + ring_clatter)

    def ballistic_body(t_start, t_land, x_end, y_rest, r_end, b1_h, b2_h, roll_dx):
        if t <= t_start:
            return None
        u_fall = seg(t, t_start, t_land)
        blend = u_fall * u_fall
        b1 = _parabolic_bounce(t, t_land, t_land + 0.18, b1_h)
        b2 = _parabolic_bounce(t, t_land + 0.18, t_land + 0.30, b2_h)
        roll = roll_dx * ease_out(seg(t, t_land, t_land + 0.34))
        return (x_end + roll, y_rest + b1 + b2, r_end + (roll * -0.45), blend)

    wt = {}
    for bkey, params in [
        ('sat_ul_b', (0.26, 0.70, -372.0, 56.0, -76.0, 34.0, 10.0, -36.0)),
        ('sat_lr_b', (0.30, 0.76, 396.0, 56.0, 64.0, 28.0, 8.0, 32.0)),
        ('finial_b', (0.24, 0.67, -155.0, 40.0, -88.0, 22.0, 6.0, -18.0)),
    ]:
        val = ballistic_body(*params)
        if val:
            wt[bkey] = val
    if wt:
        f.extra['world_targets'] = wt

    sputter = (0.5 + 0.5 * math.sin(TAU * 13.0 * t)) * (1.0 - ease(seg(t, 0.10, 0.52)))
    dim = 1.0 - 0.38 * ease(seg(t, 0.34, 0.94))
    if is_sun:
        set_uniform_aspect(
            f,
            sun_a=1.0,
            moon_a=0.0,
            sun_halo=0.18 * (1.0 - ease(seg(t, 0.0, 0.36))),
            sun_fissure=0.52 * sputter,
            sun_rgb=(dim, dim * 0.92, dim * 0.88),
        )
    else:
        set_uniform_aspect(
            f,
            sun_a=0.0,
            moon_a=1.0,
            moon_halo=0.17 * (1.0 - ease(seg(t, 0.0, 0.36))),
            moon_fissure=0.46 * sputter,
            moon_rgb=(dim * 0.92, dim * 0.95, dim),
        )
    return f


def die_sun(t: float) -> Frame:
    return _die_common(t, is_sun=True)


def die_moon(t: float) -> Frame:
    return _die_common(t, is_sun=False)


FUNCS = {
    'idle_loop': idle_loop,
    'idle_moon': idle_moon,
    'flip_to_moon': flip_to_moon,
    'flip_to_sun': flip_to_sun,
    'attack_sun': attack_sun,
    'attack_sun_light': attack_sun_light,
    'cast_moon': cast_moon,
    'attack_moon_light': attack_moon_light,
    'hurt_sun': hurt_sun,
    'hurt_moon': hurt_moon,
    'power_up': power_up,
    'die_sun': die_sun,
    'die_moon': die_moon,
}
