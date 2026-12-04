"""21 Spine 4.2 V2 Animations for ThingsCoalbellyFurnace (燃煤胃炉 / coalbelly_furnace, V6-B).

V2 Mechanical Craft Overhaul:
- Rigid 20-ton bolted cast-iron hull (strict shear/stretch caps: idle |shx|<=0.75d, peak |shx|<=2.4d,
  replacing rubbery jelly wobble with crisp 18-26 Hz damped metallic recoil & rivet shudder!).
- Unmistakable 2-stroke asymmetric causal locomotive cascade in `idle_loop` (bellows wave -> ignition ->
  pressure thump + latch double-clack + door seam flash + Bourdon aux dial kick -> gravity whistle hop
  & elastic chimney puff + sweeping train-wind soot!).
- 5-bone traveling-wave accordion bellows (`bellows_0..4`) with bold -26%..-32% right->left pleat crush.
- True 3D circular perspective door hinge swap (`furnace_door` <-> `furnace_door_open_inner` @ sx=0.15)
  with vanishing-ray `sy`/`shy` foreshortening and zero negative scales across `attack`, `whistle_cannon`,
  `blowout`, and `reclose`.
- Multi-layer matte-gouache VFX: 3-part rolling maw fire (`maw_jet_core` 2-bone whip + `maw_plume_a/b`),
  4-part steam cannon discharge (muzzle telegraph glow + expanding `nozzle_ring` + staggered `nozzle_jet_a/b`),
  4 independent ballistic parabolic carpet-bouncing volcanic slag chunks (`slag_a..d`), diagonal slipstream
  louver steam ribbons (`vent_steam_a/b`), needle-jet `pipe_steam_leak`, thermal copper `boiler_heat_seams`,
  and carpet impact `die_dust_puff`.
- Chunky mechanical torque-ratchet valve rotations with detent holds & hard stop-pin clicks.
- 2-stage hinge-snap `die` (top hinge snaps pivoting strictly around bottom-left pin `(172, 514)`, then
  bottom shears -> gravity drop -> flat carpet slam @ 0.58s + dust bloom + cast-iron double bounce +
  asymmetric blackbody thermal cooling orange -> crimson -> dark cherry -> cold soot!).
- Bourdon-tube micro-physics Track-1 `gauge_0..gauge_5` overlays (strictly isolated!).
"""
from __future__ import annotations

import math

from rigutil import (
    Frame, Pose, TAU, blend_poses, bump, clamp, ease, ease_in, ease_out,
    hold, key, kick_win, lerp, pkey, seg,
)

ANIMS: dict[str, tuple[float, bool]] = {
    # Track 0 — 15 clips (NEVER key gauge_needle or gauge_red_glow!)
    'idle_loop':      (2.40, True),
    'idle_open':      (2.40, True),
    'attack':         (1.12, False),
    'rake_double':    (1.32, False),
    'rake_triple':    (1.56, False),
    'whistle_cannon': (1.36, False),
    'blowout':        (0.84, False),
    'reclose':        (0.80, False),
    'hurt':           (0.48, False),
    'hurt_open':      (0.48, False),
    'die':            (1.10, False),
    'cast':           (1.12, False),
    'power_up':       (0.80, False),
    'summon':         (0.80, False),
    'revive':         (0.80, False),
    # Track 1 — 6 pressure gauge overlay clips (ONLY gauge_needle & gauge_red_glow!)
    'gauge_0':        (0.40, True),
    'gauge_1':        (0.40, True),
    'gauge_2':        (0.40, True),
    'gauge_3':        (0.40, True),
    'gauge_4':        (0.40, True),
    'gauge_5':        (0.40, True),
}

EVENTS: dict[str, list[tuple[str, float]]] = {
    'attack':         [('hit', 0.48)],
    'rake_double':    [('hit_1', 0.40), ('hit_2', 0.78)],
    'rake_triple':    [('hit_1', 0.36), ('hit_2', 0.68), ('hit_3', 1.00)],
    'whistle_cannon': [('hit', 0.62)],
    'blowout':        [('blowout_snap', 0.32)],
    'reclose':        [('reclose_snap', 0.42)],
}

# Whistle cap closed resting angle (~flat over pipe top mouth; setup r=0 is flipped ~45° up-left)
CAP_CLOSED = -114.0
CAP_OPEN_WIDE = 24.0

ALL_VFX_SLOTS = (
    'smoke_chimney_a', 'smoke_chimney_b', 'smoke_chimney_c', 'smoke_firebox_die',
    'whistle_steam_a', 'whistle_steam_b',
    'firebox_sparks_a', 'firebox_sparks_b',
    'boiler_heat_seams', 'door_seam_glow', 'nozzle_muzzle_glow',
    'nozzle_ring', 'nozzle_jet_a', 'nozzle_jet_b',
    'maw_jet_core', 'maw_plume_a', 'maw_plume_b',
    'slag_a', 'slag_b', 'slag_c', 'slag_d',
    'vent_steam_a', 'vent_steam_b', 'pipe_steam_leak', 'die_dust_puff',
)


def _rgba(f: Frame, slot: str, r: float, g: float, b: float, a: float) -> None:
    f.extra.setdefault('slot_rgba', {})[slot] = (clamp(r), clamp(g), clamp(b), clamp(a))


def _alpha(f: Frame, slot: str, a: float) -> None:
    _rgba(f, slot, 1.0, 1.0, 1.0, a)


def _att(f: Frame, slot: str, att_name: str) -> None:
    f.extra.setdefault('slot_att', {})[slot] = att_name


def _hide_all_vfx(f: Frame) -> None:
    for s in ALL_VFX_SLOTS:
        _alpha(f, s, 0.0)


def _set_hull(
    P: Pose,
    mid_shx: float = 0.0, mid_sx: float = 0.0, mid_sy: float = 0.0, mid_x: float = 0.0, mid_y: float = 0.0,
    crn_shx: float = 0.0, crn_sx: float = 0.0, crn_sy: float = 0.0, crn_x: float = 0.0, crn_y: float = 0.0,
    bel_shx: float = 0.0, bel_sx: float = 0.0, bel_sy: float = 0.0, bel_x: float = 0.0, bel_y: float = 0.0,
    idle_cap: bool = False,
) -> None:
    """Directly assign cast-iron hull bones under STRICT rigidity caps (zero rubber jelly wobble!)."""
    if idle_cap:
        m_shx = clamp(mid_shx, -0.72, 0.72)
        m_sx = clamp(mid_sx, -0.0055, 0.0055)
        m_sy = clamp(mid_sy, -0.013, 0.013)
        c_shx = clamp(crn_shx, -0.58, 0.58)
        c_sx = clamp(crn_sx, -0.008, 0.008)
        c_sy = clamp(crn_sy, -0.014, 0.014)
        b_shx = clamp(bel_shx, -0.50, 0.50)
        b_sx = clamp(bel_sx, -0.010, 0.010)
        b_sy = clamp(bel_sy, -0.010, 0.010)
    else:
        m_shx = clamp(mid_shx, -2.35, 2.35)
        m_sx = clamp(mid_sx, -0.026, 0.026)
        m_sy = clamp(mid_sy, -0.026, 0.026)
        c_shx = clamp(crn_shx, -1.75, 1.75)
        c_sx = clamp(crn_sx, -0.025, 0.025)
        c_sy = clamp(crn_sy, -0.026, 0.026)
        b_shx = clamp(bel_shx, -1.40, 1.40)
        b_sx = clamp(bel_sx, -0.026, 0.026)
        b_sy = clamp(bel_sy, -0.026, 0.026)

    P['hull_mid'] = (0.0, mid_x, mid_y, 1.0 + m_sx, 1.0 + m_sy, m_shx, 0.0)
    P['hull_crown'] = (0.0, crn_x, crn_y, 1.0 + c_sx, 1.0 + c_sy, c_shx, 0.0)
    P['hull_belly'] = (0.0, bel_x, bel_y, 1.0 + b_sx, 1.0 + b_sy, b_shx, 0.0)


def _set_bellows_wave(f: Frame, v0: float, v1: float, v2: float, v3: float, sag_y: float = 0.0) -> None:
    """Drive 5-bone traveling-wave accordion bellows (`bellows_0..4`) strictly via chained translations.

    Keeping sx=sy=1.0 on all 5 bones guarantees BOTH vertical brass mounting brackets (`x<=622`, `x>=768`)
    stay 100% rigid & undeformed while every leather pleat compresses smoothly up to -31.7% (`-48.8px` / `154px`).
    Inhale (`v > 0`) stops strictly clear of the right vertical brass arch rib (`x=796`, max total `+8.4px`!).
    """
    P = f.P
    vals = [clamp(v, -1.0, 1.0) for v in (v0, v1, v2, v3)]
    P['bellows_0'] = (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    for idx, vi in enumerate(vals):
        # Asymmetric displacement: gentle inhale clearing brass rib vs BOLD inward piston crush!
        dx = vi * 2.1 if vi > 0.0 else vi * 12.2
        dy_seg = sag_y * (0.28 if idx in (1, 2) else 0.22)
        P[f'bellows_{idx + 1}'] = (0.0, dx, dy_seg, 1.0, 1.0, 0.0, 0.0)
    # Pleat crevice shadow darkening during deep leather compression (0.84 .. 1.00)
    crush = clamp(-sum(vals) / 4.0)
    shade = lerp(1.0, 0.84, crush ** 0.85)
    _rgba(f, 'bellows_side', shade, shade * 0.985, shade * 0.97, 1.0)


def _whistle_hop(p: float, peak_deg: float) -> float:
    """Authentic kick-up -> chatter hover -> t^2 gravity drop -> clink-clink double bounce on brass rim!"""
    if p <= 0.0 or p >= 1.0:
        return 0.0
    if p < 0.14:
        return peak_deg * ease_out(p / 0.14)
    if p < 0.42:
        q = (p - 0.14) / 0.28
        return peak_deg * (1.0 - 0.10 * q + 0.08 * math.sin(q * TAU * 3.5))
    if p < 0.62:
        # True t^2 gravity acceleration downward!
        q = (p - 0.42) / 0.20
        return peak_deg * 0.90 * (1.0 - q * q)
    if p < 0.81:
        # Clink bounce #1 (parabolic rebound to 29% height)
        q = (p - 0.62) / 0.19
        return peak_deg * 0.29 * (4.0 * q * (1.0 - q))
    if p < 0.94:
        # Clink bounce #2 (parabolic micro-rebound to 10% height)
        q = (p - 0.81) / 0.13
        return peak_deg * 0.10 * (4.0 * q * (1.0 - q))
    return 0.0


def _ratchet(t: float, init_deg: float, steps: list[tuple[float, float, float, float]]) -> float:
    """Chunky mechanical torque-ratchet wheel motion with detent holds & crisp stop-pin overshoot!

    Each step: (t_start, t_end, target_deg, overshoot_deg). Between steps the wheel holds rock-solid flat!
    """
    val = init_deg
    for t0, t1, target, over in steps:
        if t <= t0:
            return val
        if t >= t1:
            val = target
            continue
        p = (t - t0) / max(1e-6, t1 - t0)
        if p < 0.68:
            # Fast mechanical torque snap slightly past target into stop pin
            q = ease_out(p / 0.68)
            return lerp(val, target + over, q)
        # Crisp damped click back onto exact detent lock
        q = ease((p - 0.68) / 0.32)
        return lerp(target + over, target, q)
    return val


def _pose_door_swing(
    f: Frame,
    angle_01: float,
    extra_r: float = 0.0,
    latch_r: float = 0.0,
    fire_lit: float = 0.0,
) -> None:
    """True 3D circular perspective door hinge with edge-on swap at angle_01=0.48 (sx ALWAYS >= 0.15!).

    Adds subtle vertical perspective growth (`sy -> 1.065`) and vanishing-ray skew (`shy -> ±6°`) as the
    free right edge swings closest to the camera! Never emits negative scales.
    """
    P = f.P
    SWAP_A = 0.48
    if angle_01 < SWAP_A:
        _att(f, 'furnace_door', 'furnace_door')
        p = clamp(angle_01 / SWAP_A, 0.0, 1.0)
        sx = max(0.15, math.cos(p * 1.4202))  # cos(0)=1.0, cos(1.4202)=0.150
        persp = math.sin(p * math.pi * 0.5)
        sy = 1.0 + 0.065 * persp
        shy = 6.0 * persp
        P['door_hinge'] = (extra_r + 2.2 * persp, 0.0, 0.0, sx, sy, 0.0, shy)
        P['door_latch'] = (latch_r, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
        _alpha(f, 'door_latch', 1.0 - ease(seg(p, 0.72, 1.0)))
        # Faint warm glow on door bevel when cracked open
        _rgba(f, 'furnace_door', 1.0, lerp(1.0, 0.97, p * fire_lit), lerp(1.0, 0.93, p * fire_lit), 1.0)
    else:
        _att(f, 'furnace_door', 'furnace_door_open_inner')
        q = clamp((angle_01 - SWAP_A) / (1.0 - SWAP_A), 0.0, 1.22)
        q_c = min(q, 1.0)
        sx = max(0.15, 0.15 + 0.85 * math.sin(q_c * math.pi * 0.5) + max(0.0, q - 1.0) * 0.38)
        persp = math.cos(q_c * math.pi * 0.5)
        sy = 1.0 + 0.060 * persp
        shy = -5.5 * persp
        P['door_hinge'] = (extra_r + 1.8 * persp, 0.0, 0.0, sx, sy, 0.0, shy)
        P['door_latch'] = (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
        _alpha(f, 'door_latch', 0.0)
        # Live warm orange firelight rim flicker on the open charred inner iron face!
        fl = clamp(fire_lit)
        _rgba(f, 'furnace_door', 1.0, lerp(0.91, 1.00, fl), lerp(0.83, 0.96, fl), 1.0)


def _blackbody_rgb(cool: float) -> tuple[float, float, float]:
    """Asymmetric blackbody thermal cooling ramp: orange -> deep crimson -> dark cherry -> cold soot."""
    c = clamp(cool)
    if c < 0.35:
        u = c / 0.35
        return (1.0, lerp(0.96, 0.56, u), lerp(0.86, 0.24, u))
    if c < 0.68:
        u = (c - 0.35) / 0.33
        return (lerp(1.0, 0.72, u), lerp(0.56, 0.18, u), lerp(0.24, 0.10, u))
    u = (c - 0.68) / 0.32
    return (lerp(0.72, 0.14, u), lerp(0.18, 0.06, u), lerp(0.10, 0.07, u))


def _set_fire_sparks_cycle(f: Frame, u: float, slot: str, bone: str, rise: float, sway: float, max_a: float) -> None:
    """Periodic rising incandescent diamond ember sparks inside vaulted firebox (behind boiler_hull!)."""
    if u <= 0.03 or u >= 0.92 or max_a <= 1e-4:
        _alpha(f, slot, 0.0)
        return
    p = (u - 0.03) / 0.89
    a = max_a * ease_out(seg(p, 0.0, 0.18)) * (1.0 - ease(seg(p, 0.60, 1.0)))
    sc = 0.72 + 0.34 * math.sin(p * math.pi)
    f.P[bone] = (
        math.sin(p * TAU) * 6.0,
        math.sin(p * TAU * 1.5) * sway,
        -18.0 + rise * p,
        sc, sc, 0.0, 0.0,
    )
    _rgba(f, slot, 1.0, 0.88 + 0.12 * (1.0 - p), 0.52 + 0.28 * (1.0 - p), a)


def _set_fire_live(
    f: Frame,
    phase: float,
    intensity: float = 1.0,
    flare: float = 0.0,
    floor_a: float = 0.44,
    core_a: float = 0.24,
    heat_seam_a: float = 0.0,
    open_boost: float = 0.0,
    vacuum: float = 0.0,
    spark_a: float = 0.62,
    whip_shx: float = 0.0,
) -> None:
    """Animate ALL THREE 2-bone curling S-curve flames, rising sparks, coals, vents, copper seams & carpet spill."""
    P = f.P
    s_l1 = math.sin(phase * TAU * 2.0 + 0.3)
    s_l2 = math.sin(phase * TAU * 4.0 + 1.4)
    s_c1 = math.sin(phase * TAU * 2.0 + 1.1)
    s_c2 = math.sin(phase * TAU * 4.0 + 2.5)
    s_r1 = math.sin(phase * TAU * 2.0 + 2.4)
    s_r2 = math.sin(phase * TAU * 4.0 + 0.7)

    vac = clamp(vacuum)
    amp = (1.0 + 0.34 * open_boost + 0.52 * flare) * (1.0 - 0.55 * vac)
    base_sy = lerp(0.84 + 0.18 * open_boost + 0.28 * flare, 0.56, vac)
    base_sx = lerp(1.0 + 0.06 * flare, 0.76, vac)

    # All 3 flames use true counter-phase base -> tip S-curve curling!
    P['flame_l_base'] = (
        s_l1 * 5.2 * amp, 4.0 * vac, flare * 6.0 - 8.0 * vac,
        max(0.45, base_sx + s_c1 * 0.05), max(0.35, base_sy + s_l1 * 0.14 * amp),
        s_l1 * 7.5 * amp + whip_shx, 0.0,
    )
    P['flame_l_tip'] = (
        -s_l2 * 13.0 * amp - whip_shx * 0.5, 0.0, 0.0,
        1.0, max(0.45, 1.0 + s_l2 * 0.12 * amp),
        -s_l1 * 6.0 * amp + s_l2 * 14.0 * amp - whip_shx * 0.35, 0.0,
    )

    P['flame_c_base'] = (
        s_c1 * 4.2 * amp, 0.0, flare * 9.0 - 10.0 * vac,
        max(0.45, base_sx - s_c1 * 0.05 + flare * 0.06), max(0.35, base_sy * 1.08 + s_c2 * 0.14 * amp),
        s_c1 * 6.5 * amp + whip_shx * 0.9, 0.0,
    )
    P['flame_c_tip'] = (
        -s_c2 * 14.5 * amp - whip_shx * 0.65, 0.0, 0.0,
        1.0, max(0.45, 1.0 + s_c1 * 0.12 * amp),
        -s_c1 * 7.0 * amp + s_c2 * 16.0 * amp - whip_shx * 0.45, 0.0,
    )

    P['flame_r_base'] = (
        s_r1 * 5.0 * amp, -4.0 * vac, flare * 5.5 - 8.0 * vac,
        max(0.45, base_sx + s_r1 * 0.05), max(0.35, base_sy + s_r1 * 0.13 * amp),
        s_r1 * 7.0 * amp + whip_shx * 0.8, 0.0,
    )
    P['flame_r_tip'] = (
        -s_r2 * 12.5 * amp - whip_shx * 0.45, 0.0, 0.0,
        1.0, max(0.45, 1.0 + s_r2 * 0.11 * amp),
        -s_r1 * 5.5 * amp + s_r2 * 13.5 * amp - whip_shx * 0.35, 0.0,
    )

    # White-gold tightening during backdraft vacuum inhale!
    hot_g = clamp(0.85 + 0.14 * flare + 0.14 * open_boost + 0.15 * vac)
    hot_b = clamp(0.75 + 0.22 * flare + 0.16 * open_boost + 0.25 * vac)
    _rgba(f, 'coal_bed_back', 1.0, hot_g, hot_b, clamp(0.95 + 0.05 * intensity))
    _rgba(f, 'coal_bed_front', 1.0, clamp(hot_g + 0.04), hot_b, clamp(0.92 + 0.08 * intensity))
    _rgba(f, 'fire_tongue_l', 1.0, clamp(0.90 + 0.10 * max(flare, vac)), clamp(0.80 + 0.20 * max(flare, vac)), clamp(0.86 + 0.14 * flare))
    _rgba(f, 'fire_tongue_c', 1.0, clamp(0.94 + 0.06 * max(flare, vac)), clamp(0.86 + 0.14 * max(flare, vac)), clamp(0.94 + 0.06 * flare))
    _rgba(f, 'fire_tongue_r', 1.0, clamp(0.90 + 0.10 * max(flare, vac)), clamp(0.80 + 0.20 * max(flare, vac)), clamp(0.86 + 0.14 * flare))

    # Side vent & ash pan glow wave slightly lagged with firebox heat
    sv_a = clamp((0.84 + 0.16 * clamp(flare) + 0.06 * math.sin(phase * TAU * 2.0 - 0.5)) * intensity)
    ap_a = clamp((0.86 + 0.14 * clamp(flare) + 0.05 * math.sin(phase * TAU * 2.0 + 0.2)) * intensity)
    _rgba(f, 'side_vent_glow', 1.0, clamp(0.86 + 0.14 * flare), clamp(0.76 + 0.22 * flare), sv_a)
    _rgba(f, 'ash_pan_glow', 1.0, clamp(0.87 + 0.13 * flare), clamp(0.78 + 0.20 * flare), ap_a)

    # Additive core & sinuous copper conduit boiler_heat_seams
    _rgba(f, 'fire_core_glow', 1.0, clamp(0.78 + 0.16 * max(flare, vac)), clamp(0.42 + 0.28 * max(flare, vac)),
          clamp(core_a + 0.34 * flare + 0.26 * open_boost + 0.24 * vac))
    _rgba(f, 'boiler_heat_seams', 1.0, clamp(0.62 + 0.34 * clamp(heat_seam_a)), clamp(0.28 + 0.32 * clamp(heat_seam_a)),
          clamp(heat_seam_a))

    # Dynamic burgundy carpet fire spill
    fl_sc = 1.0 + 0.14 * flare + 0.20 * open_boost - 0.12 * vac
    P['fire_floor_glow_b'] = (0.0, -8.0 * open_boost, 0.0, fl_sc, 1.0 + (fl_sc - 1.0) * 0.72, 0.0, 0.0)
    _rgba(f, 'fire_floor_glow', 1.0, clamp(0.68 + 0.18 * flare), clamp(0.30 + 0.18 * flare),
          clamp((floor_a + 0.28 * flare + 0.28 * open_boost) * (1.0 - 0.35 * vac)))

    # Rising internal incandescent ember sparks behind toothed grate bars
    sa_eff = spark_a * (1.0 + 0.35 * open_boost + 0.30 * flare) * (1.0 - 0.7 * vac)
    _set_fire_sparks_cycle(f, (phase * 2.0) % 1.0, 'firebox_sparks_a', 'vfx_sparks_a', rise=86.0, sway=7.0, max_a=clamp(sa_eff, 0.0, 0.92))
    _set_fire_sparks_cycle(f, (phase * 2.0 + 0.48) % 1.0, 'firebox_sparks_b', 'vfx_sparks_b', rise=80.0, sway=-6.5, max_a=clamp(sa_eff * 0.88, 0.0, 0.88))


def _pose_chimney_puff(f: Frame, p: float, slot: str, bone: str, rise: float, drift_x: float, max_a: float, s0: float, s1: float, rot_dir: float = 1.0) -> None:
    """Wind-swept UP-RIGHT chimney smoke billow for p in (0, 1)."""
    if p <= 0.0 or p >= 1.0 or max_a <= 1e-4:
        _alpha(f, slot, 0.0)
        return
    a = max_a * ease_out(seg(p, 0.0, 0.16)) * (1.0 - ease(seg(p, 0.42, 1.0)))
    sc = lerp(s0, s1, ease_out(p))
    # Accelerates rightward smoothly in speeding train slipstream!
    f.P[bone] = (
        rot_dir * (16.0 * p + 6.0 * math.sin(p * math.pi)),
        drift_x * (p ** 1.32) + math.sin(p * TAU) * 4.0,
        rise * ease_out(p),
        sc * (1.0 + 0.24 * p),
        sc * (0.88 + 0.12 * (1.0 - p)),
        0.0, 0.0,
    )
    _alpha(f, slot, a)


def _pose_chimney_cycle(f: Frame, u: float, slot: str, bone: str, rise: float, drift_x: float, max_a: float, s0: float, s1: float, rot_dir: float = 1.0) -> None:
    """Periodic chimney smoke puff active strictly inside u in (0.04, 0.92) -> exact 0 at u=0 & u=1!"""
    if u <= 0.04 or u >= 0.92:
        _alpha(f, slot, 0.0)
        return
    _pose_chimney_puff(f, (u - 0.04) / 0.88, slot, bone, rise, drift_x, max_a, s0, s1, rot_dir)


def _pose_vent_ribbon(f: Frame, p: float, slot: str, bone: str, max_a: float, reach_x: float = 68.0, rise_y: float = 42.0, s_base: float = 0.85) -> None:
    """Sleek slanted train-slipstream steam ribbon exiting upper right louver slots & whipping back over the barrel."""
    if p <= 0.0 or p >= 1.0 or max_a <= 1e-4:
        _alpha(f, slot, 0.0)
        return
    a = max_a * ease_out(seg(p, 0.0, 0.16)) * (1.0 - ease(seg(p, 0.34, 1.0)))
    f.P[bone] = (
        -2.0 + 5.0 * p,
        8.0 + reach_x * ease_out(p),
        18.0 + rise_y * ease_out(p),
        s_base * (0.50 + 0.82 * ease_out(p)),
        s_base * (0.48 + 0.36 * p) * (1.0 - 0.20 * p),
        0.0, 0.0,
    )
    _rgba(f, slot, 1.0, 0.97, 0.92, a)


def _pose_pipe_leak(f: Frame, p: float, max_a: float, scale: float = 1.0) -> None:
    """Crisp narrow high-pressure needle-jet steam hiss shooting diagonally UP-LEFT from micro-valve elbow (165, 298)."""
    if p <= 0.0 or p >= 1.0 or max_a <= 1e-4:
        _alpha(f, 'pipe_steam_leak', 0.0)
        return
    a = max_a * ease_out(seg(p, 0.0, 0.14)) * (1.0 - ease(seg(p, 0.44, 1.0)))
    jit = math.sin(p * TAU * 6.0) * 2.5
    sc = scale * (0.42 + 0.78 * ease_out(p))
    f.P['vfx_pipe_leak'] = (
        jit, -4.0 * p, 3.0 * p,
        sc, sc * (0.76 + 0.34 * p), 0.0, 0.0,
    )
    _rgba(f, 'pipe_steam_leak', 1.0, 0.98, 0.94, a)


def _pose_maw_fire(f: Frame, t: float, t0: float, dur_s: float, power: float = 1.0) -> None:
    """3-layer rolling matte-gouache firebox discharge: 2-bone whipping `maw_jet_core` + staggered rolling `maw_plume_a/b`!"""
    p = seg(t, t0, t0 + dur_s)
    if p <= 0.0 or p >= 1.0:
        _alpha(f, 'maw_jet_core', 0.0)
        _alpha(f, 'maw_plume_a', 0.0)
        _alpha(f, 'maw_plume_b', 0.0)
        return

    P = f.P
    # 1. 2-bone whipping incandescent cream-gold inner plasma core jet (sealed right inside open firebox!)
    pc = seg(p, 0.0, 0.86)
    if 0.0 < pc < 1.0:
        ac = ease_out(seg(pc, 0.0, 0.10)) * (1.0 - ease(seg(pc, 0.46, 1.0)))
        whip1 = math.sin(pc * TAU * 2.5) * 9.0
        whip2 = math.sin(pc * TAU * 2.5 - 1.35) * 16.0
        scx = (0.66 + 0.82 * ease_out(seg(pc, 0.0, 0.52))) * (0.90 + 0.18 * power)
        scy = (0.68 + 0.48 * ease_out(seg(pc, 0.0, 0.28))) * (1.0 - 0.34 * ease_in(seg(pc, 0.45, 1.0))) * (0.92 + 0.14 * power)
        P['maw_core_root'] = (14.0 + whip1 * 0.45, 16.0 - 18.0 * (pc ** 1.25), -2.0 - 4.0 * pc, max(0.25, scx), max(0.25, scy), 0.0, 0.0)
        P['maw_core_tip'] = (whip2, 0.0, 0.0, 1.0, 1.0 + 0.18 * math.cos(pc * TAU * 3.0), 0.0, whip2 * 0.65)
        _rgba(f, 'maw_jet_core', 1.0, lerp(1.0, 0.86, pc), lerp(0.98, 0.58, pc), ac)
    else:
        _alpha(f, 'maw_jet_core', 0.0)

    # 2. Primary rolling flame billow `maw_plume_a` (emerges thick inside maw, accelerates & rolls left, curls upward!)
    pa = seg(p, 0.0, 0.90)
    if 0.0 < pa < 1.0:
        aa = ease_out(seg(pa, 0.0, 0.10)) * (1.0 - ease(seg(pa, 0.44, 1.0)))
        ax = 18.0 - 122.0 * (pa ** 1.15) * (0.90 + 0.16 * power)
        ay = -18.0 * ease_out(pa) + 28.0 * (pa ** 1.55)
        asx = (0.64 + 0.92 * ease_out(pa)) * (0.92 + 0.16 * power)
        asy = (0.68 + 0.72 * ease_out(seg(pa, 0.0, 0.55))) * (1.0 - 0.14 * pa) * (0.92 + 0.14 * power)
        P['vfx_maw_plume_a'] = (16.0 - 24.0 * pa, ax, ay, asx, asy, -10.0 * pa, 0.0)
        _rgba(f, 'maw_plume_a', lerp(1.0, 0.90, pa ** 1.4), lerp(1.0, 0.68, pa ** 1.2), lerp(0.96, 0.44, pa), aa)
    else:
        _alpha(f, 'maw_plume_a', 0.0)

    # 3. Staggered trailing buoyancy billow `maw_plume_b` (+9% phase delay, curls higher & breaks apart forward!)
    pb = seg(p, 0.08, 1.00)
    if 0.0 < pb < 1.0:
        ab = ease_out(seg(pb, 0.0, 0.14)) * (1.0 - ease(seg(pb, 0.42, 1.0))) * 0.96
        bx = 16.0 - 166.0 * (pb ** 1.08) * (0.90 + 0.18 * power)
        by = -8.0 * pb + 46.0 * (pb ** 1.38)
        bsx = (0.56 + 1.06 * ease_out(pb)) * (0.90 + 0.16 * power)
        bsy = (0.58 + 0.80 * ease_out(pb)) * (0.90 + 0.14 * power)
        P['vfx_maw_plume_b'] = (10.0 + 22.0 * pb, bx, by, bsx, bsy, 9.0 * pb, 0.0)
        _rgba(f, 'maw_plume_b', lerp(1.0, 0.88, pb ** 1.3), lerp(0.98, 0.62, pb ** 1.2), lerp(0.90, 0.38, pb), ab)
    else:
        _alpha(f, 'maw_plume_b', 0.0)


def _pose_nozzle_discharge(f: Frame, t: float, hits: list[tuple[float, float]]) -> None:
    """4-part pressurized brass steam cannon discharge: muzzle telegraph glow + shock-ring + staggered billowing jets!"""
    P = f.P
    best_glow = 0.0
    best_ring = (0.0, 0.0, 1.0)
    best_ja = (0.0, 0.0, 1.0)
    best_jb = (0.0, 0.0, 1.0)

    for ht, pwr in hits:
        # 1. Warm amber-cream muzzle flash telegraphs 0.06s BEFORE each shot!
        tg = bump(t, ht - 0.065, ht - 0.01, ht + 0.09) * clamp(0.75 + 0.25 * pwr)
        best_glow = max(best_glow, tg)

        # 2. Foreshortened elliptical expanding shock-ring snapping off muzzle rim
        pr = seg(t, ht - 0.005, ht + 0.21)
        if 0.0 < pr < 1.0:
            ar = ease_out(seg(pr, 0.0, 0.10)) * (1.0 - ease(seg(pr, 0.34, 1.0))) * 0.96
            if ar > best_ring[0]:
                best_ring = (ar, pr, pwr)

        # 3. Leading billowing steam jet plume A
        pa = seg(t, ht - 0.005, ht + 0.24)
        if 0.0 < pa < 1.0:
            aa = ease_out(seg(pa, 0.0, 0.12)) * (1.0 - ease(seg(pa, 0.40, 1.0))) * 0.95
            if aa > best_ja[0]:
                best_ja = (aa, pa, pwr)

        # 4. Staggered trailing billowing steam jet plume B (curling gently up-right at dissipation in train wind!)
        pb = seg(t, ht + 0.030, ht + 0.29)
        if 0.0 < pb < 1.0:
            ab = ease_out(seg(pb, 0.0, 0.16)) * (1.0 - ease(seg(pb, 0.36, 1.0))) * 0.86
            if ab > best_jb[0]:
                best_jb = (ab, pb, pwr)

    _rgba(f, 'nozzle_muzzle_glow', 1.0, 0.86, 0.56, clamp(best_glow))

    ar, pr, pwr = best_ring
    if ar > 0.004:
        sc_rad = (0.44 + 1.08 * ease_out(pr)) * (0.88 + 0.16 * pwr)
        P['vfx_nozzle_ring'] = (
            0.0, -2.0 - 186.0 * ease_out(pr) * (0.90 + 0.14 * pwr), 10.0 * (pr ** 1.6),
            0.52 + 0.58 * pr, sc_rad, 0.0, 0.0,
        )
        _rgba(f, 'nozzle_ring', 1.0, 0.98, 0.93, ar)
    else:
        _alpha(f, 'nozzle_ring', 0.0)

    aa, pa, pwr = best_ja
    if aa > 0.004:
        # Sealed flush into the recoiled brass muzzle at pa=0..0.35, then detaches & curls gently up in train wind!
        P['vfx_nozzle_jet_a'] = (
            -2.0 + 7.5 * (pa ** 1.5),
            14.0 - 94.0 * (pa ** 1.28) * (0.90 + 0.16 * pwr),
            16.0 * (pa ** 1.7),
            (0.56 + 0.88 * ease_out(pa)) * (0.90 + 0.18 * pwr),
            (0.54 + 0.62 * ease_out(pa)) * (0.90 + 0.14 * pwr),
            0.0, 0.0,
        )
        _rgba(f, 'nozzle_jet_a', 1.0, 0.98, 0.94, aa)
    else:
        _alpha(f, 'nozzle_jet_a', 0.0)

    ab, pb, pwr = best_jb
    if ab > 0.004:
        P['vfx_nozzle_jet_b'] = (
            -7.0 + 15.0 * pb,
            4.0 - 134.0 * (pb ** 1.12) * (0.90 + 0.18 * pwr) + 28.0 * (pb ** 2.2),
            6.0 + 38.0 * (pb ** 1.45),
            (0.50 + 0.96 * ease_out(pb)) * (0.90 + 0.18 * pwr),
            (0.50 + 0.74 * ease_out(pb)) * (0.90 + 0.16 * pwr),
            0.0, 0.0,
        )
        _rgba(f, 'nozzle_jet_b', 0.96, 0.95, 0.92, ab)
    else:
        _alpha(f, 'nozzle_jet_b', 0.0)


def _pose_slag_ballistic(
    f: Frame,
    slot: str,
    bone: str,
    rest_y_canvas: float,
    t: float,
    t0: float,
    dur_s: float,
    x0_off: float,
    y0_off: float,
    vx: float,
    vy: float,
    g: float,
    floor_canvas_y: float,
    spin_deg_s: float,
    scale: float,
    bounce_e: float = 0.46,
    max_a: float = 1.0,
) -> None:
    """True analytic parabolic gravity trajectory (`root`-parented) with TWO physical burgundy-carpet bounces!"""
    s = t - t0
    if s <= 0.0 or s >= dur_s or max_a <= 1e-4:
        _alpha(f, slot, 0.0)
        return

    # Spine Y-up offset of target burgundy carpet plane relative to bone rest canvas Y
    floor_dy = rest_y_canvas - floor_canvas_y  # negative when floor is below bone!
    # Solve y0_off + vy*th - 0.5*g*th^2 = floor_dy for th > 0
    disc = vy * vy + 2.0 * g * max(0.0, y0_off - floor_dy)
    t_hit1 = (vy + math.sqrt(max(0.0, disc))) / g if g > 1e-4 else dur_s

    if s <= t_hit1:
        dx = x0_off + vx * s
        dy = y0_off + vy * s - 0.5 * g * s * s
        rot = spin_deg_s * s
        sq_x, sq_y = 1.0, 1.0
    else:
        x1 = x0_off + vx * t_hit1
        v_imp1 = abs(vy - g * t_hit1)
        vy1 = v_imp1 * bounce_e
        vx1 = vx * 0.56
        s1 = s - t_hit1
        t_hop1 = (2.0 * vy1 / g) if g > 1e-4 else dur_s
        rot1 = spin_deg_s * t_hit1
        # Tiny 2-frame impact contact squash right on carpet strike!
        imp_sq = bump(s1, 0.0, 0.015, 0.045)
        sq_x = 1.0 + 0.16 * imp_sq
        sq_y = 1.0 - 0.14 * imp_sq
        if s1 <= t_hop1:
            dx = x1 + vx1 * s1
            dy = floor_dy + vy1 * s1 - 0.5 * g * s1 * s1
            rot = rot1 + spin_deg_s * 0.62 * s1
        else:
            x2 = x1 + vx1 * t_hop1
            vy2 = vy1 * 0.42
            vx2 = vx1 * 0.48
            s2 = s1 - t_hop1
            t_hop2 = (2.0 * vy2 / g) if g > 1e-4 else dur_s
            rot2 = rot1 + spin_deg_s * 0.62 * t_hop1
            if s2 <= t_hop2:
                dx = x2 + vx2 * s2
                dy = floor_dy + vy2 * s2 - 0.5 * g * s2 * s2
                rot = rot2 + spin_deg_s * 0.30 * s2
            else:
                s3 = s2 - t_hop2
                dx = x2 + vx2 * t_hop2 + vx2 * 0.25 * min(s3, 0.14)
                dy = floor_dy
                rot = rot2 + spin_deg_s * 0.30 * t_hop2

    p = s / dur_s
    a = max_a * ease_out(seg(p, 0.0, 0.08)) * (1.0 - ease(seg(p, 0.72, 1.0)))
    sc = scale * (0.65 + 0.35 * ease_out(seg(p, 0.0, 0.12)))
    f.P[bone] = (rot, dx, dy, sc * sq_x, sc * sq_y, 0.0, 0.0)
    # Subtle ember cooling tint after carpet bounce
    cool = ease(seg(p, 0.55, 1.0)) * 0.48
    cr, cg, cb = _blackbody_rgb(cool)
    _rgba(f, slot, cr, cg, cb, a)


def _fire_4_slag_volley(f: Frame, t: float, t0: float, spread: float = 1.0, max_a: float = 1.0) -> None:
    """Launch all 4 independent volcanic charcoal-slag chunks onto varied burgundy carpet bounce arcs!"""
    # rest canvas Y: slag_a=484, slag_b=496, slag_c=470, slag_d=506
    _pose_slag_ballistic(
        f, 'slag_a', 'vfx_slag_a', 484.0, t, t0, 0.54,
        -10.0, 8.0, vx=-510.0 * spread, vy=215.0, g=2050.0,
        floor_canvas_y=646.0, spin_deg_s=520.0, scale=0.86, bounce_e=0.48, max_a=max_a,
    )
    _pose_slag_ballistic(
        f, 'slag_b', 'vfx_slag_b', 496.0, t, t0 + 0.022, 0.56,
        -8.0, -4.0, vx=-390.0 * spread, vy=140.0, g=2150.0,
        floor_canvas_y=696.0, spin_deg_s=-640.0, scale=0.78, bounce_e=0.44, max_a=max_a,
    )
    _pose_slag_ballistic(
        f, 'slag_c', 'vfx_slag_c', 470.0, t, t0 + 0.012, 0.58,
        -6.0, 14.0, vx=-620.0 * spread, vy=290.0, g=1980.0,
        floor_canvas_y=616.0, spin_deg_s=410.0, scale=0.92, bounce_e=0.50, max_a=max_a,
    )
    _pose_slag_ballistic(
        f, 'slag_d', 'vfx_slag_d', 506.0, t, t0 + 0.036, 0.48,
        -14.0, 4.0, vx=-295.0 * spread, vy=245.0, g=2220.0,
        floor_canvas_y=726.0, spin_deg_s=-780.0, scale=0.74, bounce_e=0.52, max_a=max_a,
    )


def _blend_frame(fa: Frame, fb: Frame, w: float) -> Frame:
    """Exact component-wise blend of Pose & RGBA channels (preserves attachment from side with larger weight)."""
    out = Frame()
    out.P = blend_poses(fa.P, fb.P, w)
    sa = fa.extra.get('slot_rgba', {})
    sb = fb.extra.get('slot_rgba', {})
    sr = {}
    for k in set(sa.keys()) | set(sb.keys()):
        ca = sa.get(k, (1.0, 1.0, 1.0, 1.0))
        cb = sb.get(k, (1.0, 1.0, 1.0, 1.0))
        sr[k] = tuple(lerp(ca[i], cb[i], w) for i in range(4))
    out.extra['slot_rgba'] = sr
    out.extra['slot_att'] = dict(fa.extra.get('slot_att', {}) if w < 0.5 else fb.extra.get('slot_att', {}))
    return out


# ── IDLE CAUSAL WAVE SHAPE (periodic on u in [0, 1), 2 asymmetric locomotive strokes per 2.40s!) ──

def _idle_bellows_drive(u: float) -> float:
    """Asymmetric 2-stroke locomotive bellows wave: Breath #1 bold (-0.91 -> -27.5% crush!), Breath #2 medium (-0.68)!"""
    return pkey(
        u,
        (0.00,  0.18),
        (0.08,  0.46),   # Stroke 1 smooth inhale rightward (stops safely clear of x=796 rib!)
        (0.14,  0.40),
        (0.21, -0.91),   # Stroke 1 SHARP exhale piston crunch leftward (-27.5% total width!)
        (0.28, -0.74),
        (0.39, -0.06),
        (0.50,  0.14),
        (0.59,  0.38),   # Stroke 2 slightly gentler organic inhale
        (0.65,  0.32),
        (0.72, -0.68),   # Stroke 2 exhale piston crunch
        (0.80, -0.52),
        (0.91, -0.02),
    )


def _periodic_win(u: float, u0: float, span: float) -> float:
    """Wrapped phase progress in [0, 1) inside circular window [u0, u0+span), else 0.0."""
    d = (u - u0) % 1.0
    return (d / span) if d < span else 0.0


# ── TRACK 0: 15 CLIPS ────────────────────────────────────────────────────────────────────────

def idle_loop(t: float) -> Frame:
    """2.40s looping 2-stroke asymmetric causal pressure cascade (hull_base 0.0000px drift!).

    Causal mechanical chain on EACH stroke (Stroke #1 strong @ u~0.08..0.46, Stroke #2 organic @ u~0.59..0.95):
      1. 5-bone traveling-wave bellows inhales right -> crunches sharply left (right pleats -> left pleats!)
      2. (+0.18s / +0.075u) Ignition surge: coals glow gold, 3x 2-bone flames leap S-curving high, sparks rise,
         copper `boiler_heat_seams` & ash-pan & side-vent brighten, carpet fire spill expands!
      3. (+0.26s / +0.108u) Pressure thump: crisp hydraulic crown lift (`+4.2px`), `door_latch` physically
         double-clacks UP (`+11°`), `door_seam_glow` flashes crisp amber slit, `aux_gauge_needle` ticks up
         in stepped Bourdon kicks, `micro_valve` twitches regulating, `valve_wheel` shudders taut under torque!
      4. (+0.34s / +0.142u) Exhaust release: `whistle_cap` kicks up (`+34°`), hovers chattering, drops under t^2
         gravity with *clink-clink* double bounce + compact slanted `whistle_steam_a` puff! Simultaneously
         `chimney_stack` snaps elastically puffing staggered wind-swept `smoke_chimney_a/b/c` up-right!
    """
    f = Frame()
    P = f.P
    _hide_all_vfx(f)
    _att(f, 'furnace_door', 'furnace_door')
    _alpha(f, 'door_latch', 1.0)
    _rgba(f, 'furnace_door', 1.0, 1.0, 1.0, 1.0)

    u = (t % 2.40) / 2.40

    # 1. TRUE right -> left traveling-wave accordion bellows (lag = 0.018u = 0.043s per pleat bay!)
    lag = 0.018
    v3 = _idle_bellows_drive(u)
    v2 = _idle_bellows_drive(u - lag)
    v1 = _idle_bellows_drive(u - 2.0 * lag)
    v0 = _idle_bellows_drive(u - 3.0 * lag)
    _set_bellows_wave(f, v0, v1, v2, v3, sag_y=0.0)

    # 2. Lagged ignition surge driven directly by bellows exhale (+0.04..0.09u after crunch!)
    ign1 = bump((u - 0.16) % 1.0, 0.0, 0.085, 0.24) * 1.00
    ign2 = bump((u - 0.67) % 1.0, 0.0, 0.085, 0.23) * 0.72
    ign = clamp(ign1 + ign2)
    dip = clamp(0.45 * max(0.0, v3))  # flames dip softly inward on bellows inhale!

    # 3. Crisp hydraulic pressure thump (+0.03u after ignition!)
    thump1 = pkey(u, (0.00, 0.0), (0.18, -0.22), (0.24, 0.05), (0.29, 1.00), (0.34, 0.22), (0.38, 0.36), (0.45, 0.0), (0.69, -0.16), (0.80, 0.72), (0.86, 0.14), (0.90, 0.24), (0.96, 0.0))
    # Rigid cast-iron hull stays razor-true to 1-point perspective (ZERO jelly shear!)
    _set_hull(
        P,
        mid_shx=0.58 * thump1,
        mid_sx=0.0045 * thump1,
        mid_sy=0.0115 * thump1,
        crn_shx=0.44 * thump1,
        crn_sx=0.0065 * thump1,
        crn_sy=0.0125 * thump1,
        crn_y=4.35 * thump1,
        bel_sx=0.009 * ign,
        bel_sy=0.008 * ign,
        bel_x=-1.1 * ign,
        idle_cap=True,
    )

    # Door strains microscopically against bolted frame + latch physically DOUBLE-CLACKS upward (+11°)!
    lc1 = _periodic_win(u, 0.25, 0.15)
    lc2 = _periodic_win(u, 0.76, 0.14)
    latch_clack = (
        (11.4 * bump(lc1, 0.0, 0.18, 0.42) + 5.8 * bump(lc1, 0.42, 0.58, 0.85))
        + (7.6 * bump(lc2, 0.0, 0.20, 0.44) + 3.6 * bump(lc2, 0.44, 0.60, 0.86))
    )
    door_strain = 0.018 * clamp(bump(lc1, 0.0, 0.16, 0.44) + 0.65 * bump(lc2, 0.0, 0.18, 0.46))
    P['door_hinge'] = (0.45 * door_strain * 40.0, 0.0, 0.0, 1.0 - door_strain, 1.0 + door_strain * 0.2, 0.0, door_strain * 35.0)
    P['door_latch'] = (latch_clack, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    # Crisp molten-amber door crack flash right when closed door kicks against its latch!
    seam_flash = clamp(0.64 * bump(lc1, 0.0, 0.16, 0.56) + 0.40 * bump(lc2, 0.0, 0.18, 0.52) + 0.10 * ign)
    _rgba(f, 'door_seam_glow', 1.0, 0.84, 0.42, seam_flash)

    # 4. Exhaust release (+0.06u after thump): gravity-bouncing brass whistle_cap + slanted cream puff!
    wh1 = _periodic_win(u, 0.28, 0.24)
    wh2 = _periodic_win(u, 0.79, 0.20)
    cap_lift = _whistle_hop(wh1, 35.0) + _whistle_hop(wh2, 22.0)
    P['whistle_pipe'] = (0.0, 0.0, 1.4 * max(bump(wh1, 0.0, 0.12, 0.36), 0.7 * bump(wh2, 0.0, 0.12, 0.36)),
                         1.0 - 0.015 * clamp(cap_lift / 35.0), 1.0 + 0.032 * clamp(cap_lift / 35.0), 0.0, 0.0)
    P['whistle_cap'] = (CAP_CLOSED + cap_lift, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    # Compact slanted cream whistle steam puff on each whistle_cap kick!
    ws1 = _periodic_win(u, 0.29, 0.16)
    ws2 = _periodic_win(u, 0.80, 0.13)
    if 0.0 < ws1 < 1.0:
        wa = 0.58 * ease_out(seg(ws1, 0.0, 0.16)) * (1.0 - ease(seg(ws1, 0.36, 1.0)))
        P['vfx_whistle_a'] = (-6.0 - 10.0 * ws1, 14.0 * ws1, 16.0 * ease_out(ws1), 0.30 + 0.24 * ws1, 0.24 + 0.34 * ease_out(ws1), 0.0, 0.0)
        _rgba(f, 'whistle_steam_a', 1.0, 0.99, 0.95, wa)
    elif 0.0 < ws2 < 1.0:
        wa = 0.40 * ease_out(seg(ws2, 0.0, 0.18)) * (1.0 - ease(seg(ws2, 0.36, 1.0)))
        P['vfx_whistle_a'] = (-5.0 - 8.0 * ws2, 11.0 * ws2, 12.0 * ease_out(ws2), 0.24 + 0.20 * ws2, 0.20 + 0.26 * ease_out(ws2), 0.0, 0.0)
        _rgba(f, 'whistle_steam_a', 1.0, 0.99, 0.95, wa)

    # Elastic chugging smokestack snapping right as chimney soot puff exits!
    ch_pop = clamp(bump(wh1, 0.0, 0.14, 0.42) + 0.72 * bump(wh2, 0.0, 0.14, 0.42))
    P['chimney_base'] = (-0.6 * ch_pop, 0.0, 0.0, 1.0 - 0.038 * ch_pop, 1.0 + 0.058 * ch_pop, 0.0, 0.0)
    P['chimney_lip'] = (0.0, 0.0, 5.2 * ch_pop, 1.0 + 0.085 * ch_pop, 1.0 - 0.038 * ch_pop, 0.0, 0.0)

    # 3 staggered wind-swept warm-charcoal chimney smoke puffs! (all strictly 0 at u=0 and u=1!)
    _pose_chimney_cycle(f, (u + 0.72) % 1.0, 'smoke_chimney_a', 'vfx_smoke_a', rise=92.0, drift_x=72.0, max_a=0.54, s0=0.32, s1=0.94, rot_dir=1.0)
    _pose_chimney_cycle(f, (u + 0.22) % 1.0, 'smoke_chimney_b', 'vfx_smoke_b', rise=84.0, drift_x=66.0, max_a=0.44, s0=0.30, s1=0.86, rot_dir=-0.9)
    _pose_chimney_cycle(f, (u + 0.48) % 1.0, 'smoke_chimney_c', 'vfx_smoke_c', rise=76.0, drift_x=82.0, max_a=0.34, s0=0.28, s1=0.78, rot_dir=0.8)

    # Brief delicate needle-jet steam whisper from micro-valve elbow on the stronger Stroke #1!
    lk1 = _periodic_win(u, 0.27, 0.16)
    if 0.0 < lk1 < 1.0:
        _pose_pipe_leak(f, lk1, max_a=0.46, scale=0.68)

    # Subtle diagonal louver steam shimmer on peak exhale of Stroke #1
    vs1 = _periodic_win(u, 0.30, 0.22)
    if 0.0 < vs1 < 1.0:
        _pose_vent_ribbon(f, vs1, 'vent_steam_a', 'vfx_vent_steam_a', max_a=0.28, reach_x=52.0, rise_y=32.0, s_base=0.70)

    # Left exhaust nozzle subtle thermal piston breathe
    P['nozzle_base'] = (0.75 * thump1, -2.4 * thump1, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['nozzle_tip'] = (0.0, -1.8 * ch_pop, 0.0, 1.0, 1.0 + 0.028 * ch_pop, 0.0, 0.0)

    # Taut bolt-torque shudder on main brass handwheel + quick regulating twitch on crimson micro-valve!
    tw1 = bump(lc1, 0.0, 0.15, 0.45) * math.sin(u * TAU * 20.0)
    P['valve_wheel'] = (2.8 * tw1 + 1.4 * thump1, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    mv_r = pkey(u, (0.00, 0.0), (0.24, 0.0), (0.28, -16.0), (0.34, -14.0), (0.40, 2.0), (0.46, 0.0),
                (0.75, 0.0), (0.79, -10.0), (0.86, 0.0))
    P['micro_valve'] = (mv_r, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    # Stepped Bourdon-tube pressure kicks on Track-0 aux mini dial!
    aux_r = pkey(
        u,
        (0.00, -16.0), (0.14, -12.0), (0.22, -26.0), (0.28, -48.0), (0.33, -40.0), (0.38, -44.0),
        (0.47, -20.0), (0.64, -14.0), (0.74, -24.0), (0.80, -39.0), (0.86, -32.0), (0.94, -18.0),
    )
    P['aux_gauge_needle'] = (aux_r, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    # All 3 curling 2-bone flames + rising internal firebox sparks + glowing copper heat veins + floor spill!
    _set_fire_live(
        f, u,
        intensity=0.94 + 0.24 * ign - 0.08 * dip,
        flare=clamp(0.14 + 0.44 * ign - 0.10 * dip),
        floor_a=0.40 + 0.18 * ign,
        core_a=0.20 + 0.18 * ign,
        heat_seam_a=0.10 + 0.28 * ign,
        open_boost=0.0,
        vacuum=0.22 * dip,
        spark_a=0.58 + 0.26 * ign,
    )
    return f


def idle_open(t: float) -> Frame:
    """2.40s looping blown-open exhausted vulnerable stance (door swung WIDE outward-left, roaring exposed fire!)."""
    f = Frame()
    P = f.P
    _hide_all_vfx(f)

    u = (t % 2.40) / 2.40
    # Heavy slow 1-beat forge pant (asymmetric sigh: quicker gasp up, heavy weary sag down!)
    pant = pkey(u, (0.00, -0.35), (0.24, 0.88), (0.38, 0.96), (0.62, -0.58), (0.82, -0.78), (0.94, -0.52))
    pant2 = math.sin(u * TAU * 2.0 + 0.4)
    flicker = 0.5 + 0.35 * math.sin(u * TAU * 3.0 + 0.6) + 0.15 * math.sin(u * TAU * 5.0)

    # Rigid cast-iron hull sags minimally (heavy bolted locomotive!) while panting subtly
    _set_hull(
        P,
        mid_shx=-0.85 + 0.72 * pant,
        mid_sx=0.005 - 0.004 * pant,
        mid_sy=-0.016 + 0.012 * pant,
        crn_shx=-0.55 + 0.52 * pant,
        crn_sy=-0.014 + 0.012 * pant,
        crn_y=-4.2 + 3.8 * pant,
        bel_sx=0.008 * pant,
        bel_sy=-0.006 + 0.010 * pant,
        bel_x=0.8 - 1.2 * pant,
    )

    # Open charred toothed inner door swaying asynchronously on hot convection updrafts + live firelight rim flicker!
    sway_a = 0.97 + 0.055 * math.sin(u * TAU + 0.85) + 0.018 * math.sin(u * TAU * 3.0 + 1.9)
    _pose_door_swing(
        f,
        angle_01=sway_a,
        extra_r=-2.2 + 3.0 * math.sin(u * TAU + 0.55) + 1.1 * pant2,
        fire_lit=0.48 + 0.52 * flicker,
    )

    # 5-bone bellows slow sluggish wheeze, partially deflated with gentle bottom sag!
    def _open_bel(ph: float) -> float:
        return -0.52 + 0.28 * math.sin(ph * TAU - 0.3)

    _set_bellows_wave(f, _open_bel(u - 0.075), _open_bel(u - 0.050), _open_bel(u - 0.025), _open_bel(u), sag_y=-3.2)

    # Whistle cap hanging loose dribbling twin staggered lazy wind-swept steam wisps!
    P['whistle_pipe'] = (-1.0, 0.0, 0.0, 1.0, 1.0 - 0.012 + 0.010 * pant, 0.0, 0.0)
    P['whistle_cap'] = (CAP_OPEN_WIDE - 6.0 + 8.5 * math.sin(u * TAU * 2.0 + 0.35), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    for w_off, w_slot, w_bone, w_max in ((0.0, 'whistle_steam_a', 'vfx_whistle_a', 0.36), (0.50, 'whistle_steam_b', 'vfx_whistle_b', 0.28)):
        wu = (u + w_off) % 1.0
        if 0.04 < wu < 0.92:
            wp = (wu - 0.04) / 0.88
            wa = w_max * ease_out(seg(wp, 0.0, 0.22)) * (1.0 - ease(seg(wp, 0.45, 1.0)))
            P[w_bone] = (-8.0 - 12.0 * wp, 22.0 * wp, 26.0 * wp, 0.34 + 0.26 * wp, 0.32 + 0.32 * wp, 0.0, 0.0)
            _rgba(f, w_slot, 0.98, 0.96, 0.92, wa)

    # Exhaust nozzle drooping slightly weary
    P['nozzle_base'] = (-1.8 + 0.9 * pant, 1.8 - 1.2 * pant, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['nozzle_tip'] = (0.0, 1.2 - 0.9 * pant, 0.0, 1.0, 1.0, 0.0, 0.0)

    # Thin dark smoke streaming back-right from chimney in train slipstream
    P['chimney_base'] = (-1.5 + 0.9 * pant, 0.0, 0.0, 1.0, 1.0 - 0.018 + 0.015 * pant, 0.0, 0.0)
    P['chimney_lip'] = (0.0, 0.0, 1.8 * pant, 1.0 + 0.02 * pant, 1.0, 0.0, 0.0)
    _pose_chimney_cycle(f, u, 'smoke_chimney_a', 'vfx_smoke_a', rise=98.0, drift_x=96.0, max_a=0.52, s0=0.34, s1=0.92, rot_dir=1.0)
    _pose_chimney_cycle(f, (u + 0.48) % 1.0, 'smoke_chimney_c', 'vfx_smoke_c', rise=86.0, drift_x=108.0, max_a=0.38, s0=0.30, s1=0.84, rot_dir=-0.8)

    # Subtle lazy vent ribbon curling backward
    vr = _periodic_win(u, 0.16, 0.56)
    if 0.0 < vr < 1.0:
        _pose_vent_ribbon(f, vr, 'vent_steam_b', 'vfx_vent_steam_b', max_a=0.22, reach_x=58.0, rise_y=36.0, s_base=0.72)

    # Valves hanging slightly loose; aux dial dropped low trembling tiredly!
    P['valve_wheel'] = (-42.0 + 3.2 * pant, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['micro_valve'] = (-22.0 + 4.5 * pant2, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['aux_gauge_needle'] = (94.0 + 6.0 * pant + 3.2 * math.sin(u * TAU * 6.0), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    # Blazing exposed vaulted coals + soaring 2-bone curling flames + rising sparks + bright wide carpet spill!
    _set_fire_live(
        f, u,
        intensity=1.18,
        flare=0.36 + 0.22 * max(0.0, pant),
        floor_a=0.66,
        core_a=0.44,
        heat_seam_a=0.14 + 0.12 * max(0.0, pant),
        open_boost=1.0,
        spark_a=0.78,
    )
    return f


def _closed_rest() -> Frame:
    return idle_loop(0.0)


def _open_rest() -> Frame:
    return idle_open(0.0)


def attack(t: float) -> Frame:
    """1.12s Slag Belch & Guillotine Block Slam (event 'hit' @ 0.48s) — EXACT idle_loop(0) at both ends!

    True outward 3D perspective door swing (`swap @ 0.42s`, back `@ 0.71s`, GUILLOTINE SLAM `@ 0.76s`!),
    backdraft vacuum inhale (`0.34..0.44s`), 3-layer rolling fire + 4 ballistic carpet-bouncing slag chunks,
    and 2-click mechanical brass handwheel lock-ratchet selling `+18/+22` Block!
    """
    dur = 1.12
    t = clamp(t, 0.0, dur)
    base = _closed_rest()
    if t <= 1e-6 or t >= dur - 1e-6:
        return base

    f = Frame()
    f.P = Pose(base.P)
    f.extra['slot_rgba'] = dict(base.extra['slot_rgba'])
    f.extra['slot_att'] = dict(base.extra['slot_att'])
    _hide_all_vfx(f)
    P = f.P

    wind = key(t, (0.0, 0.0), (0.14, 0.44), (0.34, 1.0), (0.43, 0.88), (0.48, 0.0), (1.12, 0.0))
    vac = bump(t, 0.33, 0.40, 0.46)
    # 2-3 frame crisp impact punch hold right on hit @ 0.48..0.52s!
    lunge = key(t, (0.0, 0.0), (0.43, 0.0), (0.475, 1.0), (0.52, 0.96), (0.62, 0.56), (0.72, 0.10), (0.84, 0.0), (1.12, 0.0))
    slam = bump(t, 0.72, 0.76, 0.92)
    hit_ring = kick_win(t, 0.48, 0.72, freq=20.0, damp=12.5)
    slam_ring = kick_win(t, 0.76, 1.04, freq=22.0, damp=11.0)

    # Crisp 20-ton cast-iron chassis recoil & high-frequency metallic rivet shudder (NO jelly shear!)
    _set_hull(
        P,
        mid_shx=-1.45 * wind + 2.15 * lunge - 1.10 * slam + 0.52 * hit_ring + 0.58 * slam_ring,
        mid_sx=0.012 * wind - 0.010 * lunge + 0.010 * slam,
        mid_sy=-0.018 * wind + 0.018 * lunge - 0.014 * slam,
        mid_x=2.2 * wind - 3.6 * lunge + 2.8 * slam + 1.8 * slam_ring,
        crn_shx=-0.95 * wind + 1.55 * lunge - 0.75 * slam + 0.36 * hit_ring + 0.42 * slam_ring,
        crn_sx=0.010 * wind + 0.008 * lunge,
        crn_sy=-0.016 * wind + 0.020 * lunge - 0.012 * slam,
        crn_y=-5.0 * wind + 8.5 * lunge - 3.8 * slam + 2.2 * hit_ring + 2.6 * slam_ring,
        bel_sx=-0.012 * vac + 0.024 * lunge + 0.010 * slam,
        bel_sy=-0.010 * vac + 0.020 * lunge,
        bel_x=2.4 * vac - 4.8 * lunge + 2.2 * slam,
    )

    # 5-bone traveling-wave bellows: deep right inhale -> violent left piston slam pushing fire out!
    def _atk_bel(tt: float) -> float:
        return key(tt, (-0.2, 0.18), (0.0, 0.18), (0.12, 0.62), (0.34, 0.96), (0.43, 0.78),
                   (0.48, -0.98), (0.58, -0.92), (0.76, -0.25), (0.86, 0.26), (1.02, 0.18), (1.2, 0.18))

    lag = 0.026
    _set_bellows_wave(f, _atk_bel(t - 3 * lag), _atk_bel(t - 2 * lag), _atk_bel(t - lag), _atk_bel(t))

    # TRUE 3D outward door swing: swap open @ 0.42s -> flies WIDE open on hit @ 0.48s -> swap back @ 0.71s -> GUILLOTINE SLAM @ 0.76s!
    door_a = key(
        t,
        (0.00, 0.00), (0.28, 0.00), (0.35, 0.12), (0.42, 0.48), (0.48, 1.06), (0.56, 1.00),
        (0.65, 0.88), (0.71, 0.48), (0.76, 0.00),
        (0.80, 0.16), (0.84, 0.00), (0.88, 0.07), (0.93, 0.00), (1.12, 0.00),
    )
    latch_r = key(
        t,
        (0.00, 0.0), (0.14, 0.0), (0.22, 54.0), (0.28, 48.0), (0.70, 48.0),
        (0.76, 36.0), (0.82, -13.0), (0.88, 5.0), (0.95, 0.0), (1.12, 0.0),
    )
    _pose_door_swing(f, door_a, extra_r=-6.5 * lunge + 2.0 * hit_ring, latch_r=latch_r, fire_lit=clamp(0.45 + 0.55 * lunge))

    # Razor-sharp molten-amber door seam flash during vacuum inhale AND on guillotine slam spark!
    seam_a = clamp(0.95 * bump(t, 0.30, 0.39, 0.43) + 0.92 * bump(t, 0.745, 0.765, 0.84))
    _rgba(f, 'door_seam_glow', 1.0, 0.92, 0.62, seam_a if door_a < 0.42 else 0.0)

    # Chunky mechanical torque-ratchet brass handwheel (2 detent open clicks -> 2 LOCK-SHUT clicks selling +Block!)
    wheel_r = _ratchet(t, 0.0, [
        (0.08, 0.21,  44.0,  7.0),   # detent click 1 open
        (0.24, 0.36,  82.0,  6.0),   # detent click 2 open
        (0.74, 0.85,  38.0, -9.0),   # hard lock-down crank #1 right on guillotine slam!
        (0.88, 1.02,   0.0, -7.5),   # hard lock-pin crank #2 + crisp stop recoil!
    ])
    P['valve_wheel'] = (wheel_r, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    micro_r = _ratchet(t, 0.0, [
        (0.06, 0.24, -72.0, -10.0),
        (0.46, 0.62,  48.0,  11.0),
        (0.76, 0.96,   0.0,  -8.0),
    ])
    P['micro_valve'] = (micro_r, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    # Chimney pops thick soot burst on belch; whistle cap kicks & gravity-bounces!
    P['chimney_base'] = (-1.6 * lunge + 0.9 * slam_ring, 0.0, 0.0, 1.0 + 0.04 * wind - 0.07 * lunge, 1.0 - 0.06 * wind + 0.13 * lunge - 0.04 * slam, 0.0, 0.0)
    P['chimney_lip'] = (0.0, 0.0, -4.0 * wind + 11.0 * lunge + 3.0 * slam, 1.0 + 0.15 * lunge + 0.07 * slam, 1.0 - 0.05 * lunge, 0.0, 0.0)
    w_hop = _whistle_hop(seg(t, 0.47, 0.96), 88.0) + _whistle_hop(seg(t, 0.76, 1.04), 28.0)
    P['whistle_pipe'] = (0.8 * hit_ring, 0.0, 1.8 * lunge, 1.0, 1.0 - 0.03 * wind + 0.08 * lunge, 0.0, 0.0)
    P['whistle_cap'] = (CAP_CLOSED + clamp(w_hop, 0.0, 136.0), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['nozzle_base'] = (-1.4 * wind + 2.2 * lunge, 3.0 * wind - 4.2 * lunge, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['nozzle_tip'] = (0.0, -2.5 * lunge, 0.0, 1.0, 1.0 + 0.05 * lunge, 0.0, 0.0)
    P['aux_gauge_needle'] = (-16.0 + 22.0 * wind - 52.0 * lunge + 14.0 * slam_ring, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    # Blazing internal firebox with backdraft vacuum inhale -> huge heat-seam surge!
    _set_fire_live(
        f, t / dur,
        intensity=1.0 + 0.42 * lunge,
        flare=clamp(0.18 + 0.30 * wind + 0.88 * lunge + 0.16 * slam),
        floor_a=0.44 + 0.42 * lunge,
        core_a=0.22 + 0.56 * lunge,
        heat_seam_a=0.14 + 0.52 * wind + 0.44 * lunge,
        open_boost=0.85 * clamp((door_a - 0.35) / 0.65),
        vacuum=0.92 * vac,
        spark_a=0.72 + 0.25 * lunge,
    )

    # VFX: 3-layer rolling fire erupting out the WIDE-OPEN toothed maw @ 0.48s!
    _pose_maw_fire(f, t, t0=0.455, dur_s=0.29, power=1.05)

    # 4 INDEPENDENT ballistic tumbling & burgundy-carpet-bouncing slag stones!
    _fire_4_slag_volley(f, t, t0=0.47, spread=0.96, max_a=1.0)

    # Thick wind-swept double chimney soot burst + subtle whistle puff
    _pose_chimney_puff(f, seg(t, 0.47, 1.02), 'smoke_chimney_a', 'vfx_smoke_a', rise=128.0, drift_x=96.0, max_a=0.84, s0=0.38, s1=1.24, rot_dir=1.0)
    _pose_chimney_puff(f, seg(t, 0.54, 1.06), 'smoke_chimney_b', 'vfx_smoke_b', rise=108.0, drift_x=110.0, max_a=0.62, s0=0.34, s1=1.08, rot_dir=-0.9)
    ws = seg(t, 0.48, 0.72)
    if 0.0 < ws < 1.0:
        P['vfx_whistle_a'] = (-8.0 - 12.0 * ws, 20.0 * ws, 22.0 * ease_out(ws), 0.36 + 0.34 * ws, 0.32 + 0.44 * ease_out(ws), 0.0, 0.0)
        _rgba(f, 'whistle_steam_a', 1.0, 0.99, 0.95, 0.64 * ease_out(seg(ws, 0.0, 0.16)) * (1.0 - ease(seg(ws, 0.38, 1.0))))

    # Sleek slanted slipstream steam ribbons hissing back across right louvers on guillotine slam!
    _pose_vent_ribbon(f, seg(t, 0.75, 1.06), 'vent_steam_a', 'vfx_vent_steam_a', max_a=0.58, reach_x=76.0, rise_y=46.0, s_base=0.88)
    _pose_vent_ribbon(f, seg(t, 0.79, 1.08), 'vent_steam_b', 'vfx_vent_steam_b', max_a=0.44, reach_x=66.0, rise_y=38.0, s_base=0.78)
    _pose_pipe_leak(f, seg(t, 0.28, 0.46), max_a=0.52, scale=0.78)

    if t < 0.045:
        return _blend_frame(base, f, ease(t / 0.045))
    if t > dur - 0.055:
        return _blend_frame(f, base, ease((t - (dur - 0.055)) / 0.055))
    return f


def _volley_clip(t: float, dur: float, hits: list[tuple[float, float]], overdrive: bool) -> Frame:
    """Shared V2 multi-shot Exhaust Cannon & Cinder Volley (rake_double & rake_triple)."""
    t = clamp(t, 0.0, dur)
    base = _closed_rest()
    if t <= 1e-6 or t >= dur - 1e-6:
        return base

    f = Frame()
    f.P = Pose(base.P)
    f.extra['slot_rgba'] = dict(base.extra['slot_rgba'])
    f.extra['slot_att'] = dict(base.extra['slot_att'])
    _hide_all_vfx(f)
    P = f.P

    first_h = hits[0][0]
    last_h = hits[-1][0]
    prep = bump(t, 0.02, first_h - 0.09, first_h + 0.01)
    active = hold(t, 0.06, first_h - 0.04, last_h + 0.14, dur - 0.08)

    # Chunky torque-ratchet valve open steps -> steady locked hold -> 2-3 cutoff lock-shut clicks (NO rewound drift!)
    if overdrive:
        wheel_r = _ratchet(t, 0.0, [
            (0.05, 0.15, -95.0,  -12.0),
            (0.18, 0.29, -205.0, -14.0),
            (0.90, 0.99, -285.0, -16.0),  # overdrive extra pressure notch before hit_3!
            (1.14, 1.25, -180.0,  14.0),  # cutoff click 1
            (1.28, 1.38,  -85.0,  12.0),  # cutoff click 2
            (1.41, 1.50,    0.0,  10.0),  # hard stop pin!
        ])
        micro_r = _ratchet(t, 0.0, [
            (0.04, 0.20, 140.0,  18.0),
            (0.88, 0.98, 250.0,  22.0),
            (1.16, 1.30, 110.0, -14.0),
            (1.34, 1.48,   0.0, -12.0),
        ])
    else:
        wheel_r = _ratchet(t, 0.0, [
            (0.06, 0.19, -95.0,  -12.0),
            (0.22, 0.34, -190.0, -14.0),
            (0.92, 1.05,  -92.0,  13.0),  # cutoff click 1
            (1.09, 1.24,    0.0,  11.0),  # hard stop pin!
        ])
        micro_r = _ratchet(t, 0.0, [
            (0.05, 0.24, 155.0,  18.0),
            (0.94, 1.18,   0.0, -14.0),
        ])
    P['valve_wheel'] = (wheel_r, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['micro_valve'] = (micro_r, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    # Accumulate crisp cannon piston recoil impulses per hit!
    ext_tot = 0.0
    rec_tot = 0.0
    lip_tot = 0.0
    door_bark = 0.0
    flare_add = 0.0
    ring_tot = 0.0
    cap_tot = 0.0

    for hi, (ht, pwr) in enumerate(hits):
        # Forward muzzle load & bellows cock 0.06s before each shot
        ext_tot += bump(t, ht - 0.13, ht - 0.045, ht + 0.005) * pwr
        # Sharp piston recoil right at exact `ht` with damped spring return!
        rec = key(t, (ht - 0.015, 0.0), (ht, 1.0), (ht + 0.055, 0.84), (ht + 0.14, 0.18), (ht + 0.23, 0.0)) * pwr
        rec_tot += rec
        lip_tot += key(t, (ht - 0.01, 0.0), (ht + 0.01, 1.0), (ht + 0.08, 0.52), (ht + 0.20, 0.0)) * pwr
        door_bark = max(door_bark, bump(t, ht - 0.02, ht + 0.025, ht + 0.16) * pwr)
        flare_add = max(flare_add, rec * 0.72)
        ring_tot += kick_win(t, ht, min(dur - 0.04, ht + 0.26), freq=22.0, damp=12.0) * pwr
        hop_peak = 42.0 * pwr + (52.0 if (overdrive and hi == len(hits) - 1) else 0.0)
        cap_tot = max(cap_tot, _whistle_hop(seg(t, ht, min(dur - 0.02, ht + 0.36)), hop_peak))

    # Crisp rigid cast-iron recoil + rivet shudder (strictly inside |shx| <= 2.35°!)
    _set_hull(
        P,
        mid_shx=1.05 * prep - 1.65 * clamp(rec_tot, 0.0, 1.4) + 0.52 * ring_tot,
        mid_sx=0.014 * clamp(rec_tot),
        mid_sy=-0.014 * prep - 0.012 * clamp(rec_tot),
        mid_x=-2.2 * ext_tot + 5.2 * clamp(rec_tot, 0.0, 1.4) + 1.8 * ring_tot,
        crn_shx=0.75 * prep - 1.25 * clamp(rec_tot, 0.0, 1.4) + 0.40 * ring_tot,
        crn_sy=0.014 * clamp(rec_tot),
        crn_x=-1.6 * ext_tot + 3.4 * clamp(rec_tot, 0.0, 1.4),
        crn_y=-3.5 * prep + 4.8 * clamp(rec_tot) + 2.0 * ring_tot,
        bel_sx=0.018 * clamp(door_bark),
        bel_sy=0.016 * clamp(door_bark),
        bel_x=-2.4 * clamp(door_bark),
    )

    # Telescopic left brass exhaust cannon: extends -6px pre-shot -> KICKS HARD right into riveted socket!
    P['nozzle_base'] = (-2.6 * clamp(rec_tot, 0.0, 1.35) + 1.5 * ring_tot,
                        -6.2 * clamp(ext_tot) + 19.5 * clamp(rec_tot, 0.0, 1.35), 0.0,
                        max(0.84, 1.0 - 0.08 * clamp(rec_tot, 0.0, 1.35)), 1.0, 0.0, 0.0)
    P['nozzle_tip'] = (0.0, -4.5 * clamp(ext_tot) + 13.0 * clamp(rec_tot, 0.0, 1.35), 0.0,
                       max(0.78, 1.0 - 0.14 * clamp(rec_tot, 0.0, 1.35)), 1.0 + 0.26 * clamp(lip_tot, 0.0, 1.35), 0.0, 0.0)

    # 5-bone traveling-wave bellows cocking right before each shot & slamming left on exact `ht`!
    def _vol_bel(tt: float) -> float:
        val = 0.18
        for ht, pwr in hits:
            val += 0.68 * pwr * bump(tt, ht - 0.18, ht - 0.06, ht + 0.01)
            val -= 0.92 * pwr * bump(tt, ht - 0.02, ht + 0.03, ht + 0.22)
        return clamp(val, -1.0, 1.0)

    lag = 0.022
    _set_bellows_wave(f, _vol_bel(t - 3 * lag), _vol_bel(t - 2 * lag), _vol_bel(t - lag), _vol_bel(t))

    # Toothed door cracks open slightly barking amber seam flash & clattering latch on every shot!
    d_crack = clamp(0.24 * door_bark + (0.14 * bump(t, last_h - 0.02, last_h + 0.03, last_h + 0.20) if overdrive else 0.0), 0.0, 0.42)
    _pose_door_swing(f, d_crack, extra_r=1.2 * door_bark, latch_r=28.0 * door_bark + 12.0 * abs(ring_tot), fire_lit=clamp(door_bark))
    _rgba(f, 'door_seam_glow', 1.0, 0.88, 0.48, clamp(0.82 * door_bark))

    # Chimney + whistle bark
    P['chimney_base'] = (-1.4 * clamp(rec_tot), 0.0, 0.0, 1.0 - 0.06 * clamp(rec_tot), 1.0 + 0.11 * clamp(rec_tot), 0.0, 0.0)
    P['chimney_lip'] = (0.0, 0.0, 9.0 * clamp(rec_tot), 1.0 + 0.14 * clamp(rec_tot), 1.0 - 0.04 * clamp(rec_tot), 0.0, 0.0)
    P['whistle_pipe'] = (0.9 * ring_tot, 0.0, 1.6 * clamp(rec_tot), 1.0, 1.0 + 0.08 * clamp(rec_tot), 0.0, 0.0)
    P['whistle_cap'] = (CAP_CLOSED + clamp(cap_tot, 0.0, 144.0), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['aux_gauge_needle'] = (-16.0 - 44.0 * active - 20.0 * clamp(rec_tot) + 10.0 * ring_tot, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    heat_s = 0.14 + 0.34 * active + 0.34 * clamp(rec_tot) + (0.28 * bump(t, last_h - 0.12, last_h + 0.04, last_h + 0.30) if overdrive else 0.0)
    _set_fire_live(
        f, t / dur,
        intensity=1.0 + 0.40 * clamp(rec_tot),
        flare=clamp(0.18 + flare_add),
        floor_a=0.44 + 0.32 * clamp(door_bark),
        core_a=0.24 + 0.44 * clamp(flare_add),
        heat_seam_a=clamp(heat_s),
        spark_a=0.72,
    )

    # 4-part pressurized steam cannon discharge (telegraph glow + shock-ring + staggered billowing jets!)
    _pose_nozzle_discharge(f, t, hits)

    # Slanted train-wind steam streaming backward across right louvers on every shot
    _pose_vent_ribbon(f, seg(t, hits[0][0], hits[0][0] + 0.34), 'vent_steam_a', 'vfx_vent_steam_a', max_a=0.46, reach_x=72.0, rise_y=40.0, s_base=0.82)
    _pose_vent_ribbon(f, seg(t, last_h, min(dur - 0.04, last_h + 0.38)), 'vent_steam_b', 'vfx_vent_steam_b', max_a=0.58 if overdrive else 0.48, reach_x=84.0, rise_y=48.0, s_base=0.92)
    _pose_pipe_leak(f, seg(t, first_h - 0.08, last_h + 0.12), max_a=0.44 + (0.24 if overdrive else 0.0), scale=0.75)

    # Parabolic bouncing ember sparks on final shot!
    if overdrive:
        # Overdrive climax @ hit_3 = 1.00s: whistle bark + brief maw_jet_core tooth-flash + double chimney soot + 4 bouncing slag!
        p3 = seg(t, last_h - 0.01, last_h + 0.38)
        if 0.0 < p3 < 1.0:
            a3 = ease_out(seg(p3, 0.0, 0.12)) * (1.0 - ease(seg(p3, 0.38, 1.0)))
            P['vfx_whistle_a'] = (-6.0 - 12.0 * p3, 24.0 * p3, 28.0 * ease_out(p3), 0.48 + 0.48 * p3, 0.42 + 0.68 * ease_out(p3), 0.0, 0.0)
            _rgba(f, 'whistle_steam_a', 1.0, 0.99, 0.95, a3 * 0.90)
        # Brief licking maw_jet_core tooth-flash shooting through cracked jaws!
        mc = seg(t, last_h - 0.005, last_h + 0.19)
        if 0.0 < mc < 1.0:
            amc = ease_out(seg(mc, 0.0, 0.15)) * (1.0 - ease(seg(mc, 0.42, 1.0))) * 0.88
            P['maw_core_root'] = (14.0, -4.0 - 14.0 * mc, -4.0, 0.42 + 0.46 * ease_out(mc), 0.38 + 0.24 * math.sin(mc * math.pi), 0.0, 0.0)
            P['maw_core_tip'] = (math.sin(mc * TAU * 2.0) * 14.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
            _rgba(f, 'maw_jet_core', 1.0, 0.94, 0.72, amc)
        _fire_4_slag_volley(f, t, t0=last_h, spread=0.92, max_a=0.96)
        _pose_chimney_puff(f, seg(t, last_h, dur - 0.05), 'smoke_chimney_b', 'vfx_smoke_b', rise=134.0, drift_x=112.0, max_a=0.80, s0=0.40, s1=1.22, rot_dir=-1.0)
        _pose_chimney_puff(f, seg(t, last_h + 0.07, dur - 0.04), 'smoke_chimney_c', 'vfx_smoke_c', rise=114.0, drift_x=126.0, max_a=0.62, s0=0.34, s1=1.06, rot_dir=0.9)
    else:
        # 2 bouncing cinder chunks tumbling out on final hit_2 of rake_double!
        _pose_slag_ballistic(f, 'slag_a', 'vfx_slag_a', 484.0, t, last_h, 0.48, -12.0, 6.0, -420.0, 180.0, 2100.0, 656.0, 480.0, 0.74, 0.46, 0.90)
        _pose_slag_ballistic(f, 'slag_b', 'vfx_slag_b', 496.0, t, last_h + 0.025, 0.46, -10.0, -2.0, -310.0, 130.0, 2180.0, 704.0, -560.0, 0.66, 0.44, 0.84)

    _pose_chimney_puff(f, seg(t, first_h, min(dur - 0.06, first_h + 0.62)), 'smoke_chimney_a', 'vfx_smoke_a', rise=126.0, drift_x=98.0, max_a=0.74, s0=0.38, s1=1.18, rot_dir=1.0)

    if t < 0.045:
        return _blend_frame(base, f, ease(t / 0.045))
    if t > dur - 0.055:
        return _blend_frame(f, base, ease((t - (dur - 0.055)) / 0.055))
    return f


def rake_double(t: float) -> Frame:
    """1.32s 2-shot Exhaust Cannon & Cinder Volley (hit_1@0.40, hit_2@0.78)."""
    return _volley_clip(t, 1.32, [(0.40, 0.96), (0.78, 1.12)], overdrive=False)


def rake_triple(t: float) -> Frame:
    """1.56s High-Pressure 3-shot Overdrive Volley (hit_1@0.36, hit_2@0.68, hit_3@1.00)."""
    return _volley_clip(t, 1.56, [(0.36, 0.92), (0.68, 1.12), (1.00, 1.34)], overdrive=True)


def whistle_cannon(t: float) -> Frame:
    """1.36s Signature Boss Ultimate! (event 'hit' @ 0.62s) — EXACT idle_loop(0) at both ends!

    Act 1 (0.00..0.30s): rapid ratchet valve crank-open, bellows pump #1, whistle pops open, pipe leak starts.
    Act 2 (0.30..0.56s): bellows pump #2 MASSIVE inhale, incandescent cherry-orange `boiler_heat_seams` surge,
        molten white-gold `door_seam_glow`, double-layer screaming `whistle_steam_a/b`, muzzle glow telegraph!
    Beat  (0.56..0.60s): 0.04s vacuum breath-hold, door snaps free crossing edge-on swap @ 0.57s!
    Act 3 (0.62..0.90s): COLOSSAL TRIPLE DETONATION (whistle_steam_a/b + nozzle_ring + nozzle_jet_a/b +
        3-layer whipping `maw_jet_core` & rolling `maw_plume_a/b` + 4 bouncing `slag_a..d` + triple chimney soot!).
    Act 4 (0.90..1.36s): heavy door slams shut (`swap @ 0.96s`, slam `@ 1.02s`), long side louver decompress
        hiss (`vent_steam_a/b`), ratchet valve lock-down, gravity double-bounce on `whistle_cap`!
    """
    dur = 1.36
    t = clamp(t, 0.0, dur)
    base = _closed_rest()
    if t <= 1e-6 or t >= dur - 1e-6:
        return base

    f = Frame()
    f.P = Pose(base.P)
    f.extra['slot_rgba'] = dict(base.extra['slot_rgba'])
    f.extra['slot_att'] = dict(base.extra['slot_att'])
    _hide_all_vfx(f)
    P = f.P

    charge = key(t, (0.0, 0.0), (0.18, 0.42), (0.28, 0.34), (0.50, 1.00), (0.56, 1.04), (0.62, 0.0), (1.36, 0.0))
    vac_hold = bump(t, 0.54, 0.575, 0.615)
    # Crisp 3-frame hitstop plateau right on hit @ 0.62..0.66s!
    blast = key(t, (0.0, 0.0), (0.59, 0.0), (0.62, 1.0), (0.665, 0.98), (0.78, 0.68), (0.94, 0.16), (1.12, 0.0), (1.36, 0.0))
    slam = bump(t, 0.98, 1.02, 1.16)
    shudder = math.sin(t * TAU * 23.0) * (0.48 * charge + 0.72 * blast)
    ring = kick_win(t, 0.62, 1.12, freq=19.5, damp=9.5) + 0.55 * kick_win(t, 1.02, 1.28, freq=22.0, damp=12.0)

    # STRICT 20-ton bolted cast-iron chassis cap (|hull_mid.shx| <= 2.35°, |hull_crown.shx| <= 1.75°!)
    _set_hull(
        P,
        mid_shx=1.20 * charge - 2.10 * blast - 0.85 * slam + 0.42 * ring + 0.28 * shudder,
        mid_sx=0.018 * charge + 0.018 * blast,
        mid_sy=0.024 * charge - 0.022 * blast - 0.010 * slam,
        mid_x=-2.5 * charge + 6.4 * blast + 2.2 * shudder,
        crn_shx=0.88 * charge - 1.52 * blast - 0.60 * slam + 0.32 * ring + 0.22 * shudder,
        crn_sx=0.018 * charge + 0.012 * blast,
        crn_sy=0.024 * charge - 0.016 * blast,
        crn_x=-1.8 * charge + 4.0 * blast + 1.5 * shudder,
        crn_y=9.5 * charge - 6.8 * blast - 3.2 * slam + 2.4 * ring + 1.6 * shudder,
        bel_sx=0.022 * charge - 0.018 * vac_hold + 0.024 * blast,
        bel_sy=0.020 * charge - 0.016 * vac_hold + 0.022 * blast,
        bel_x=-3.2 * charge + 2.8 * vac_hold - 4.5 * blast,
    )

    # 5-bone double-pump traveling-wave bellows: pump #1 -> MASSIVE pump #2 -> colossal slam inward!
    def _wc_bel(tt: float) -> float:
        return clamp(
            0.18
            + 0.70 * bump(tt, 0.04, 0.18, 0.29)
            - 0.45 * bump(tt, 0.22, 0.29, 0.36)
            + 0.92 * bump(tt, 0.30, 0.48, 0.59)
            - 1.18 * bump(tt, 0.58, 0.64, 0.98),
            -1.0, 1.0,
        )

    lag = 0.024
    _set_bellows_wave(f, _wc_bel(t - 3 * lag), _wc_bel(t - 2 * lag), _wc_bel(t - lag), _wc_bel(t))

    # Rapid 3-click torque-ratchet valve open -> steady locked roar -> 3-click lock-shut!
    P['valve_wheel'] = (_ratchet(t, 0.0, [
        (0.04, 0.14,  95.0,  12.0),
        (0.17, 0.28, 200.0,  14.0),
        (0.32, 0.46, 305.0,  16.0),
        (0.96, 1.06, 200.0, -14.0),
        (1.09, 1.19,  95.0, -12.0),
        (1.22, 1.31,   0.0, -10.0),
    ]), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['micro_valve'] = (_ratchet(t, 0.0, [
        (0.05, 0.20, -140.0, -18.0),
        (0.28, 0.46, -280.0, -22.0),
        (0.98, 1.14, -120.0,  16.0),
        (1.16, 1.30,    0.0,  14.0),
    ]), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    # Top brass whistle screaming skyward -> chattering hover -> gravity double-bounce settle!
    if t < 0.90:
        siren = hold(t, 0.12, 0.24, 0.86, 0.96)
        cap_r = CAP_CLOSED + (CAP_OPEN_WIDE - CAP_CLOSED + 14.0) * siren + 11.0 * math.sin(t * TAU * 24.0) * siren
    else:
        # Gravity drop + clink-clink double bounce from wide open back onto brass rim!
        dp = seg(t, 0.90, 1.28)
        open_span = CAP_OPEN_WIDE - CAP_CLOSED + 14.0
        if dp < 0.42:
            q = dp / 0.42
            cap_r = CAP_CLOSED + open_span * (1.0 - q * q)
        elif dp < 0.72:
            q = (dp - 0.42) / 0.30
            cap_r = CAP_CLOSED + open_span * 0.26 * (4.0 * q * (1.0 - q))
        elif dp < 0.92:
            q = (dp - 0.72) / 0.20
            cap_r = CAP_CLOSED + open_span * 0.09 * (4.0 * q * (1.0 - q))
        else:
            cap_r = CAP_CLOSED
    siren_pipe = hold(t, 0.12, 0.26, 0.86, 1.04)
    P['whistle_pipe'] = (1.6 * shudder, 0.0, 2.8 * siren_pipe, 1.0 - 0.05 * siren_pipe, 1.0 + 0.15 * siren_pipe + 0.06 * blast, 0.0, 0.0)
    P['whistle_cap'] = (cap_r, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    # TRUE 3D outward door swing! Trembles taut -> snaps open swapping edge-on @ 0.57s -> blown WIDE -> slams shut @ 1.02s!
    door_a = key(
        t,
        (0.00, 0.00), (0.30, 0.03), (0.48, 0.10), (0.54, 0.18),
        (0.57, 0.48), (0.62, 1.10), (0.72, 1.02), (0.86, 0.96),
        (0.96, 0.48), (1.02, 0.00),
        (1.07, 0.16), (1.12, 0.00), (1.17, 0.07), (1.23, 0.00), (1.36, 0.00),
    )
    latch_r = key(
        t,
        (0.00, 0.0), (0.18, 12.0), (0.36, 38.0), (0.52, 62.0), (0.94, 54.0),
        (1.02, 34.0), (1.09, -14.0), (1.16, 6.0), (1.24, 0.0), (1.36, 0.0),
    ) + 9.0 * shudder * (1.0 if door_a < 0.45 else 0.0)
    _pose_door_swing(f, door_a, extra_r=-7.5 * blast + 1.4 * shudder, latch_r=latch_r, fire_lit=clamp(0.55 + 0.45 * blast))

    # Molten white-gold door seam glow during Act 2 overcharge + crisp slam spark @ 1.02s!
    ds_a = clamp(0.98 * hold(t, 0.24, 0.44, 0.54, 0.57) + 0.92 * bump(t, 1.00, 1.025, 1.10))
    _rgba(f, 'door_seam_glow', 1.0, clamp(0.86 + 0.14 * charge), clamp(0.45 + 0.45 * charge), ds_a if door_a < 0.44 else 0.0)

    # Left exhaust cannon loads forward then kicks hard back-right on colossal hit!
    P['nozzle_base'] = (1.6 * charge - 3.2 * blast + 1.2 * ring, -7.2 * charge + 20.5 * blast, 0.0,
                        max(0.84, 1.0 - 0.09 * blast), 1.0, 0.0, 0.0)
    P['nozzle_tip'] = (0.0, -5.5 * charge + 14.5 * blast, 0.0,
                       max(0.78, 1.0 - 0.15 * blast), 1.0 + 0.28 * blast, 0.0, 0.0)

    # Chimney swells & explodes triple wind-swept soot clouds
    P['chimney_base'] = (-1.8 * blast + 0.9 * ring, 0.0, 0.0, 1.0 - 0.05 * charge - 0.08 * blast, 1.0 + 0.10 * charge + 0.16 * blast, 0.0, 0.0)
    P['chimney_lip'] = (0.0, 0.0, 8.0 * charge + 13.5 * blast, 1.0 + 0.09 * charge + 0.18 * blast, 1.0 - 0.05 * blast, 0.0, 0.0)
    # Aux dial slams pegged right during charge & blast!
    P['aux_gauge_needle'] = (-16.0 - 66.0 * hold(t, 0.08, 0.42, 0.86, 1.24) + 10.0 * shudder, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    # Incandescent cherry-orange copper `boiler_heat_seams` peaking right before & during triple detonation!
    seam_heat = clamp(0.14 + 0.86 * hold(t, 0.18, 0.48, 0.78, 1.18))
    _set_fire_live(
        f, t / dur,
        intensity=1.0 + 0.50 * max(charge, blast),
        flare=clamp(0.22 + 0.56 * charge + 0.96 * blast),
        floor_a=0.44 + 0.22 * charge + 0.48 * blast,
        core_a=0.24 + 0.34 * charge + 0.62 * blast,
        heat_seam_a=seam_heat,
        open_boost=0.95 * clamp((door_a - 0.35) / 0.65),
        vacuum=0.95 * vac_hold,
        spark_a=0.88,
    )

    # VFX 1: Screaming DOUBLE-LAYER wind-bent `whistle_steam_a/b` swept gracefully up-right inside 93px top headroom!
    if 0.16 < t < 1.06:
        ws_env = hold(t, 0.16, 0.28, 0.82, 1.06)
        pw = 0.5 + 0.5 * math.sin(t * TAU * 11.0)
        P['vfx_whistle_a'] = (-16.0 - 8.0 * blast + 2.2 * shudder, 6.0 * charge + 10.0 * blast, 2.0 * charge + 6.0 * blast,
                              0.58 + 0.42 * charge + 0.62 * blast + 0.06 * pw, 0.48 + 0.42 * charge + 0.56 * blast, 0.0, 0.0)
        _rgba(f, 'whistle_steam_a', 1.0, 0.99, 0.95, clamp(ws_env * (0.80 + 0.20 * blast)))
        ws2_env = hold(t, 0.30, 0.44, 0.84, 1.04)
        P['vfx_whistle_b'] = (-26.0 - 8.0 * blast - 2.0 * shudder, 24.0 * ws2_env + 18.0 * blast, 12.0 * ws2_env + 14.0 * blast,
                              0.50 + 0.44 * charge + 0.60 * blast, 0.42 + 0.38 * charge + 0.52 * blast + 0.08 * (1.0 - pw), 0.0, 0.0)
        _rgba(f, 'whistle_steam_b', 0.96, 0.94, 0.89, clamp(ws2_env * 0.80))

    # VFX 2: Pipe leak hissing intensely throughout Act 1 & Act 2 overcharge!
    _pose_pipe_leak(f, seg(t, 0.16, 0.68), max_a=0.86, scale=1.08)

    # VFX 3: Simultaneous 4-part steam cannon discharge + 3-layer rolling maw fire + 4 ballistic bouncing slag!
    _pose_nozzle_discharge(f, t, [(0.62, 1.32)])
    _pose_maw_fire(f, t, t0=0.60, dur_s=0.35, power=1.28)
    _fire_4_slag_volley(f, t, t0=0.615, spread=1.12, max_a=1.0)

    # VFX 4: Triple wind-swept chimney soot eruption + long pressurized decompress hiss across right louvers!
    _pose_chimney_puff(f, seg(t, 0.60, 1.24), 'smoke_chimney_a', 'vfx_smoke_a', rise=152.0, drift_x=118.0, max_a=0.88, s0=0.44, s1=1.34, rot_dir=1.0)
    _pose_chimney_puff(f, seg(t, 0.66, 1.28), 'smoke_chimney_b', 'vfx_smoke_b', rise=134.0, drift_x=136.0, max_a=0.76, s0=0.38, s1=1.20, rot_dir=-0.9)
    _pose_chimney_puff(f, seg(t, 0.73, 1.30), 'smoke_chimney_c', 'vfx_smoke_c', rise=114.0, drift_x=148.0, max_a=0.60, s0=0.34, s1=1.06, rot_dir=0.8)

    _pose_vent_ribbon(f, seg(t, 0.88, 1.30), 'vent_steam_a', 'vfx_vent_steam_a', max_a=0.72, reach_x=96.0, rise_y=56.0, s_base=1.02)
    _pose_vent_ribbon(f, seg(t, 0.94, 1.32), 'vent_steam_b', 'vfx_vent_steam_b', max_a=0.58, reach_x=86.0, rise_y=48.0, s_base=0.94)

    if t < 0.045:
        return _blend_frame(base, f, ease(t / 0.045))
    if t > dur - 0.055:
        return _blend_frame(f, base, ease((t - (dur - 0.055)) / 0.055))
    return f


def blowout(t: float) -> Frame:
    """0.84s Overpressure Blowout (event 'blowout_snap' @ 0.32s) — EXACT idle_loop(0) -> idle_open(0)!

    True 3D perspective edge-on door swap at t = 0.26s (`sx = 0.15 >= 0.15`, ZERO negative scales!).
    """
    dur = 0.84
    t = clamp(t, 0.0, dur)
    f0 = _closed_rest()
    f1 = _open_rest()
    if t <= 1e-6:
        return f0
    if t >= dur - 1e-6:
        return f1

    st_w = ease(seg(t, 0.30, 0.78))
    f = _blend_frame(f0, f1, st_w)
    P = f.P

    bulge = key(t, (0.0, 0.0), (0.14, 0.84), (0.22, 1.0), (0.28, 0.22), (0.36, 0.0), (0.84, 0.0))
    boom = key(t, (0.0, 0.0), (0.22, 0.0), (0.30, 1.0), (0.36, 0.90), (0.58, 0.0), (0.84, 0.0))
    vib = math.sin(t * TAU * 25.0) * (0.95 * bulge + 0.78 * boom)
    ring = kick_win(t, 0.32, 0.78, freq=20.0, damp=9.8)

    # Crisp bolted cast-iron rivet-shudder (strictly inside rigidity cap!)
    base_m = lerp(f0.P['hull_mid'][5], f1.P['hull_mid'][5], st_w)
    base_msy = lerp(f0.P['hull_mid'][4] - 1.0, f1.P['hull_mid'][4] - 1.0, st_w)
    base_cy = lerp(f0.P['hull_crown'][2], f1.P['hull_crown'][2], st_w)
    _set_hull(
        P,
        mid_shx=base_m - 1.95 * boom + 0.45 * ring + 0.38 * vib,
        mid_sx=0.020 * bulge + 0.016 * boom,
        mid_sy=base_msy + 0.022 * bulge - 0.018 * boom,
        mid_x=5.6 * boom + 2.8 * vib,
        crn_shx=-1.35 * boom + 0.35 * ring + 0.28 * vib,
        crn_sx=0.018 * bulge + 0.010 * boom,
        crn_sy=0.022 * bulge - 0.016 * boom,
        crn_x=3.5 * boom + 2.0 * vib,
        crn_y=base_cy + 8.8 * bulge - 7.2 * boom + 2.4 * ring + 2.2 * vib,
        bel_sx=0.024 * bulge + 0.022 * boom,
        bel_sy=0.022 * bulge + 0.020 * boom,
        bel_x=-4.2 * bulge - 3.6 * boom,
    )

    def _bo_bel(tt: float) -> float:
        base_b = lerp(0.18, -0.52, ease(seg(tt, 0.30, 0.78)))
        return clamp(base_b + 0.82 * bump(tt, 0.02, 0.17, 0.27) - 0.65 * bump(tt, 0.24, 0.33, 0.64), -1.0, 1.0)

    lag = 0.020
    _set_bellows_wave(f, _bo_bel(t - 3 * lag), _bo_bel(t - 2 * lag), _bo_bel(t - lag), _bo_bel(t), sag_y=-3.2 * st_w)

    P['valve_wheel'] = (lerp(0.0, f1.P['valve_wheel'][0], st_w) + 38.0 * bulge - 115.0 * boom, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['micro_valve'] = (lerp(0.0, f1.P['micro_valve'][0], st_w) + 145.0 * bulge - 110.0 * boom, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['chimney_base'] = (lerp(0.0, f1.P['chimney_base'][0], st_w) - 2.0 * boom, 0.0, 0.0, 1.0 - 0.08 * boom, 1.0 + 0.12 * bulge + 0.14 * boom, 0.0, 0.0)
    P['chimney_lip'] = (0.0, 0.0, 8.0 * bulge + 13.0 * boom, 1.0 + 0.18 * boom, 1.0 - 0.05 * boom, 0.0, 0.0)
    P['whistle_pipe'] = (1.8 * vib, 0.0, 2.5 * boom, 1.0, 1.0 + 0.12 * bulge + 0.14 * boom, 0.0, 0.0)
    P['whistle_cap'] = (lerp(f0.P['whistle_cap'][0], f1.P['whistle_cap'][0], st_w) + 52.0 * bulge + 44.0 * boom + 12.0 * vib, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['nozzle_base'] = (-2.2 * boom + 1.0 * ring, -4.5 * bulge + 16.5 * boom, 0.0, 1.0 - 0.06 * boom, 1.0, 0.0, 0.0)
    P['nozzle_tip'] = (0.0, 11.0 * boom, 0.0, 1.0 - 0.12 * boom, 1.0 + 0.22 * boom, 0.0, 0.0)

    # Exact edge-on 3D perspective door blowout swap at t = 0.26s + heavy hinge pendulum settle into idle_open(0)!
    # Note: idle_open(0) has sway_a = 0.97 + 0.055*sin(0.85) + 0.018*sin(1.9) = 1.0283 -> use exact target!
    end_a = 0.97 + 0.055 * math.sin(0.85) + 0.018 * math.sin(1.9)
    end_r = f1.P['door_hinge'][0]
    door_a = key(
        t,
        (0.00, 0.00), (0.10, 0.05), (0.18, 0.13), (0.22, 0.24),
        (0.26, 0.48),  # EXACT edge-on swap!
        (0.31, 0.90), (0.36, 1.18), (0.45, 0.84), (0.56, 1.09), (0.66, 0.96), (0.76, end_a), (0.84, end_a),
    )
    door_r = key(t, (0.0, 0.0), (0.22, 2.5), (0.36, -12.0), (0.46, 7.0), (0.58, -5.0), (0.76, end_r), (0.84, end_r)) + 1.4 * vib
    latch_r = key(t, (0.0, 0.0), (0.09, 26.0), (0.15, 14.0), (0.21, 68.0), (0.26, 78.0)) + 10.0 * vib
    _pose_door_swing(f, door_a, extra_r=door_r, latch_r=latch_r, fire_lit=clamp(0.55 + 0.45 * boom))

    # Critical white-cherry thermal veins + blinding door seam slit prior to blowout snap!
    _rgba(f, 'boiler_heat_seams', 1.0, clamp(0.72 + 0.28 * bulge), clamp(0.42 + 0.44 * bulge),
          clamp(lerp(0.10, 0.14, st_w) + 0.92 * bulge + 0.55 * boom))
    _rgba(f, 'door_seam_glow', 1.0, 0.96, 0.78, clamp(0.98 * bump(t, 0.04, 0.20, 0.265)) if door_a < 0.46 else 0.0)
    if 0.04 < t < 0.78:
        flash = boom * 0.96 + bulge * 0.45
        _rgba(f, 'fire_core_glow', 1.0, 0.88, 0.62, clamp(0.24 + 0.22 * st_w + 0.66 * flash))
        _rgba(f, 'fire_floor_glow', 1.0, 0.78, 0.44, clamp(0.44 + 0.22 * st_w + 0.46 * flash))

    # Screaming micro-valve pipe leak before & during blowout!
    _pose_pipe_leak(f, seg(t, 0.04, 0.52), max_a=0.92, scale=1.12)

    # Explosive 3-layer maw fire + 4-part nozzle burst + 4 parabolic carpet-bouncing slag chunks!
    _pose_maw_fire(f, t, t0=0.245, dur_s=0.38, power=1.22)
    _pose_nozzle_discharge(f, t, [(0.28, 1.06)])
    _fire_4_slag_volley(f, t, t0=0.26, spread=1.08, max_a=1.0)

    # Sleek backward-swept vent steam ribbons + chimney soot burst + towering whistle steam
    _pose_vent_ribbon(f, seg(t, 0.25, 0.68), 'vent_steam_a', 'vfx_vent_steam_a', max_a=0.74, reach_x=92.0, rise_y=52.0, s_base=0.98)
    _pose_vent_ribbon(f, seg(t, 0.31, 0.74), 'vent_steam_b', 'vfx_vent_steam_b', max_a=0.58, reach_x=82.0, rise_y=46.0, s_base=0.88)
    _pose_chimney_puff(f, seg(t, 0.26, 0.78), 'smoke_chimney_b', 'vfx_smoke_b', rise=138.0, drift_x=114.0, max_a=0.84, s0=0.40, s1=1.26, rot_dir=-1.0)
    _pose_chimney_puff(f, seg(t, 0.34, 0.79), 'smoke_chimney_c', 'vfx_smoke_c', rise=118.0, drift_x=130.0, max_a=0.62, s0=0.34, s1=1.08, rot_dir=0.9)

    ws_b = bump(t, 0.16, 0.32, 0.72)
    if ws_b > 0.004:
        P['vfx_whistle_a'] = (-8.0 - 8.0 * ws_b, 20.0 * ws_b, 24.0 * ws_b, 0.56 + 0.56 * ws_b, 0.52 + 0.68 * ws_b, 0.0, 0.0)
        _rgba(f, 'whistle_steam_a', 1.0, 0.99, 0.95, clamp(0.92 * ws_b))
        P['vfx_whistle_b'] = (-15.0 - 6.0 * ws_b, 32.0 * ws_b, 30.0 * ws_b, 0.44 + 0.48 * ws_b, 0.42 + 0.58 * ws_b, 0.0, 0.0)
        _rgba(f, 'whistle_steam_b', 0.96, 0.94, 0.90, clamp(0.74 * ws_b))

    if t < 0.04:
        return _blend_frame(f0, f, ease(t / 0.04))
    if t > dur - 0.05:
        return _blend_frame(f, f1, ease((t - (dur - 0.05)) / 0.05))
    return f


def reclose(t: float) -> Frame:
    """0.80s Heavy Reclose Slam (event 'reclose_snap' @ 0.42s) — EXACT idle_open(0) -> idle_loop(0)!

    True 3D perspective edge-on door swap at t = 0.35s (`sx = 0.15 >= 0.15`, ZERO negative scales!).
    """
    dur = 0.80
    t = clamp(t, 0.0, dur)
    f0 = _open_rest()
    f1 = _closed_rest()
    if t <= 1e-6:
        return f0
    if t >= dur - 1e-6:
        return f1

    st_w = ease(seg(t, 0.10, 0.68))
    f = _blend_frame(f0, f1, st_w)
    P = f.P

    rally = bump(t, 0.04, 0.22, 0.39)
    slam = bump(t, 0.39, 0.425, 0.60)
    ring = kick_win(t, 0.42, 0.74, freq=22.0, damp=11.0)

    base_m = lerp(f0.P['hull_mid'][5], f1.P['hull_mid'][5], st_w)
    base_msy = lerp(f0.P['hull_mid'][4] - 1.0, f1.P['hull_mid'][4] - 1.0, st_w)
    base_cy = lerp(f0.P['hull_crown'][2], f1.P['hull_crown'][2], st_w)
    _set_hull(
        P,
        mid_shx=base_m - 1.15 * rally + 2.05 * slam + 0.58 * ring,
        mid_sx=-0.010 * rally + 0.014 * slam,
        mid_sy=base_msy + 0.018 * rally - 0.016 * slam,
        mid_x=2.4 * rally - 4.4 * slam + 2.0 * ring,
        crn_shx=-0.85 * rally + 1.40 * slam + 0.42 * ring,
        crn_sy=0.018 * rally - 0.014 * slam,
        crn_y=base_cy + 6.8 * rally - 5.2 * slam + 2.6 * ring,
        bel_sx=0.018 * slam,
        bel_sy=-0.012 * slam,
        bel_x=-3.2 * slam,
    )

    def _rc_bel(tt: float) -> float:
        base_b = lerp(-0.52, 0.18, ease(seg(tt, 0.10, 0.68)))
        return clamp(base_b - 0.42 * bump(tt, 0.05, 0.22, 0.40) + 0.48 * bump(tt, 0.38, 0.48, 0.70), -1.0, 1.0)

    lag = 0.022
    _set_bellows_wave(f, _rc_bel(t - 3 * lag), _rc_bel(t - 2 * lag), _rc_bel(t - lag), _rc_bel(t), sag_y=-3.2 * (1.0 - st_w))

    # Chunky 2-click brass handwheel lock-crank right after door slams!
    P['valve_wheel'] = (_ratchet(t, f0.P['valve_wheel'][0], [
        (0.43, 0.57, -18.0,  14.0),   # lock click 1
        (0.60, 0.74,   0.0,  11.0),   # hard stop pin into exact idle_loop(0)!
    ]), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['micro_valve'] = (_ratchet(t, f0.P['micro_valve'][0], [
        (0.44, 0.68, 0.0, 14.0),
    ]), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    P['chimney_base'] = (lerp(f0.P['chimney_base'][0], 0.0, st_w) + 0.8 * ring, 0.0, 0.0, 1.0 - 0.03 * slam, 1.0 + 0.06 * rally - 0.06 * slam, 0.0, 0.0)
    P['chimney_lip'] = (0.0, 0.0, 6.0 * slam, 1.0 + 0.12 * slam, 1.0 - 0.04 * slam, 0.0, 0.0)
    w_bounce = _whistle_hop(seg(t, 0.42, 0.74), 32.0)
    P['whistle_cap'] = (lerp(f0.P['whistle_cap'][0], CAP_CLOSED, ease(seg(t, 0.16, 0.44))) + w_bounce, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    # Anticipation kick-back outward -> fast 3D perspective edge-on swap @ 0.35s -> SLAM SHUT @ 0.42s + double-bounce!
    start_a = 0.97 + 0.055 * math.sin(0.85) + 0.018 * math.sin(1.9)
    start_r = f0.P['door_hinge'][0]
    door_a = key(
        t,
        (0.00, start_a), (0.14, 1.14), (0.24, 0.96), (0.31, 0.70),
        (0.35, 0.48),  # EXACT edge-on swap!
        (0.40, 0.14), (0.42, 0.00),
        (0.47, 0.16), (0.52, 0.00), (0.57, 0.07), (0.63, 0.00), (0.80, 0.00),
    )
    door_r = key(t, (0.0, start_r), (0.14, -7.5), (0.35, 3.0), (0.42, 0.0), (0.47, 1.6), (0.54, 0.0), (0.80, 0.0))
    latch_r = key(t, (0.35, 48.0), (0.43, 36.0), (0.50, -14.0), (0.58, 5.0), (0.67, 0.0), (0.80, 0.0))
    _pose_door_swing(f, door_a, extra_r=door_r, latch_r=latch_r, fire_lit=clamp(0.65 * (1.0 - st_w)))

    # Molten amber spark pop along door crack right on slam @ 0.42s!
    _rgba(f, 'door_seam_glow', 1.0, 0.94, 0.68, clamp(0.95 * bump(t, 0.405, 0.425, 0.52)) if door_a < 0.40 else 0.0)

    # Sweeping louver relief steam hiss on rally + chimney soot burp on door slam!
    _pose_vent_ribbon(f, seg(t, 0.06, 0.44), 'vent_steam_a', 'vfx_vent_steam_a', max_a=0.62, reach_x=84.0, rise_y=48.0, s_base=0.92)
    _pose_vent_ribbon(f, seg(t, 0.12, 0.48), 'vent_steam_b', 'vfx_vent_steam_b', max_a=0.46, reach_x=72.0, rise_y=40.0, s_base=0.80)
    _pose_chimney_puff(f, seg(t, 0.42, 0.76), 'smoke_chimney_b', 'vfx_smoke_b', rise=92.0, drift_x=78.0, max_a=0.66, s0=0.36, s1=0.96, rot_dir=1.0)

    if t < 0.04:
        return _blend_frame(f0, f, ease(t / 0.04))
    if t > dur - 0.05:
        return _blend_frame(f, f1, ease((t - (dur - 0.05)) / 0.05))
    return f


def hurt(t: float) -> Frame:
    """0.48s Crisp metallic iron clang recoil (closed stance, NO jelly stretch, exact idle_loop(0) ends!)."""
    dur = 0.48
    t = clamp(t, 0.0, dur)
    base = _closed_rest()
    if t <= 1e-6 or t >= dur - 1e-6:
        return base

    f = Frame()
    f.P = Pose(base.P)
    f.extra['slot_rgba'] = dict(base.extra['slot_rgba'])
    f.extra['slot_att'] = dict(base.extra['slot_att'])
    _hide_all_vfx(f)
    P = f.P

    hit = key(t, (0.0, 0.0), (0.045, 1.0), (0.14, 0.62), (0.30, 0.08), (0.48, 0.0))
    ring = kick_win(t, 0.035, 0.44, freq=24.0, damp=10.5)

    # Sharp rigid cast-iron metallic clang + high-frequency rivet ring (strictly <= 2.30° shear!)
    _set_hull(
        P,
        mid_shx=-2.10 * hit + 0.52 * ring,
        mid_sx=0.012 * hit,
        mid_sy=-0.016 * hit,
        mid_x=6.8 * hit + 2.6 * ring,
        crn_shx=-1.45 * hit + 0.38 * ring,
        crn_sy=-0.014 * hit,
        crn_x=4.2 * hit + 1.8 * ring,
        crn_y=-4.8 * hit + 2.4 * ring,
        bel_sx=-0.014 * hit,
        bel_sy=0.012 * hit,
        bel_x=4.5 * hit + 1.4 * ring,
    )

    def _h_bel(tt: float) -> float:
        return clamp(0.18 - 0.64 * bump(tt, 0.02, 0.08, 0.36) + 0.22 * kick_win(tt, 0.06, 0.42, freq=14.0, damp=8.5), -1.0, 1.0)

    _set_bellows_wave(f, _h_bel(t - 0.036), _h_bel(t - 0.024), _h_bel(t - 0.012), _h_bel(t))

    d_ck = clamp(0.14 * hit * (0.65 + 0.35 * abs(ring)))
    _pose_door_swing(f, d_ck, extra_r=1.8 * ring, latch_r=26.0 * hit + 14.0 * ring, fire_lit=hit)
    _rgba(f, 'door_seam_glow', 1.0, 0.88, 0.50, clamp(0.68 * hit))

    P['whistle_pipe'] = (-4.2 * hit + 2.6 * ring, 0.0, 0.0, 1.0, 1.0 + 0.05 * hit, 0.0, 0.0)
    P['whistle_cap'] = (CAP_CLOSED + _whistle_hop(seg(t, 0.04, 0.44), 72.0), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['chimney_base'] = (-4.0 * hit + 2.2 * ring, 0.0, 0.0, 1.0 + 0.04 * hit, 1.0 - 0.06 * hit, 0.0, 0.0)
    P['chimney_lip'] = (0.0, 0.0, 4.5 * hit, 1.0 + 0.11 * hit, 1.0, 0.0, 0.0)
    P['nozzle_base'] = (-3.8 * hit + 2.0 * ring, 9.5 * hit, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['valve_wheel'] = (-16.0 * hit + 12.0 * ring, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['micro_valve'] = (46.0 * ring, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['aux_gauge_needle'] = (-16.0 + 42.0 * ring, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    # Sharp needle-jet pipe leak spurt + chimney soot cough + brief slanted louver steam
    _pose_pipe_leak(f, seg(t, 0.04, 0.36), max_a=0.84, scale=0.96)
    _pose_chimney_puff(f, seg(t, 0.05, 0.43), 'smoke_chimney_a', 'vfx_smoke_a', rise=76.0, drift_x=58.0, max_a=0.60, s0=0.34, s1=0.88, rot_dir=1.0)
    _pose_vent_ribbon(f, seg(t, 0.06, 0.40), 'vent_steam_a', 'vfx_vent_steam_a', max_a=0.46, reach_x=64.0, rise_y=36.0, s_base=0.76)

    if t < 0.03:
        return _blend_frame(base, f, ease(t / 0.03))
    if t > dur - 0.04:
        return _blend_frame(f, base, ease((t - (dur - 0.04)) / 0.04))
    return f


def hurt_open(t: float) -> Frame:
    """0.48s Visceral vulnerable hurt into exposed roaring coals — realistic INWARD hinge pendulum flap (NO flat sx=1.18 stretch!)."""
    dur = 0.48
    t = clamp(t, 0.0, dur)
    base = _open_rest()
    if t <= 1e-6 or t >= dur - 1e-6:
        return base

    f = Frame()
    f.P = Pose(base.P)
    f.extra['slot_rgba'] = dict(base.extra['slot_rgba'])
    f.extra['slot_att'] = dict(base.extra['slot_att'])
    _hide_all_vfx(f)
    P = f.P

    hit = key(t, (0.0, 0.0), (0.045, 1.0), (0.16, 0.68), (0.34, 0.10), (0.48, 0.0))
    ring = kick_win(t, 0.035, 0.44, freq=22.0, damp=9.5)

    # Crisp bolted cast-iron recoil (strictly inside rigidity cap!)
    _set_hull(
        P,
        mid_shx=base.P['hull_mid'][5] - 1.55 * hit + 0.50 * ring,
        mid_sx=0.012 * hit,
        mid_sy=(base.P['hull_mid'][4] - 1.0) - 0.010 * hit,
        mid_x=6.4 * hit + 2.4 * ring,
        crn_shx=base.P['hull_crown'][5] - 1.15 * hit + 0.36 * ring,
        crn_sy=(base.P['hull_crown'][4] - 1.0) - 0.010 * hit,
        crn_x=4.0 * hit + 1.6 * ring,
        crn_y=base.P['hull_crown'][2] - 4.5 * hit + 2.2 * ring,
        bel_sx=-0.016 * hit,
        bel_sy=0.014 * hit,
        bel_x=4.2 * hit,
    )

    def _ho_bel(tt: float) -> float:
        return clamp(-0.52 - 0.46 * bump(tt, 0.02, 0.09, 0.36) + 0.24 * kick_win(tt, 0.06, 0.42, freq=14.0, damp=8.5), -1.0, 1.0)

    _set_bellows_wave(f, _ho_bel(t - 0.036), _ho_bel(t - 0.024), _ho_bel(t - 0.012), _ho_bel(t), sag_y=-3.2)

    # Authentic INWARD hinge pendulum flap (sx: 1.0 -> 0.68 -> 1.04 -> 0.92 -> 1.00 — NO flat stretch!)
    start_a = 0.97 + 0.055 * math.sin(0.85) + 0.018 * math.sin(1.9)
    flap_a = key(
        t,
        (0.00, start_a),
        (0.08, 0.69),    # slammed sharply INWARD toward firebox hinge by blow!
        (0.19, 1.06),    # swings rebounding outward past rest
        (0.30, 0.89),    # second smaller inward pendulum return
        (0.39, 1.03),
        (0.48, start_a),
    )
    _pose_door_swing(f, flap_a, extra_r=base.P['door_hinge'][0] + 9.5 * hit + 7.5 * ring, fire_lit=clamp(0.6 + 0.4 * hit))

    # Whip ALL 3 two-bone flames violently sideways inside the exposed vault!
    _set_fire_live(
        f, t / dur,
        intensity=1.28,
        flare=0.45 + 0.50 * hit,
        floor_a=0.66 + 0.26 * hit,
        core_a=0.52 + 0.42 * hit,
        heat_seam_a=0.18 + 0.36 * hit,
        open_boost=1.0,
        spark_a=0.92,
        whip_shx=-24.0 * hit + 14.0 * ring,
    )

    P['whistle_cap'] = (base.P['whistle_cap'][0] + 24.0 * ring, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['chimney_base'] = (base.P['chimney_base'][0] - 4.8 * hit + 2.6 * ring, 0.0, 0.0, 1.0, 1.0 - 0.06 * hit, 0.0, 0.0)
    P['nozzle_base'] = (base.P['nozzle_base'][0] - 4.8 * hit, base.P['nozzle_base'][1] + 9.8 * hit, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['valve_wheel'] = (base.P['valve_wheel'][0] - 24.0 * hit + 14.0 * ring, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['aux_gauge_needle'] = (base.P['aux_gauge_needle'][0] + 44.0 * ring, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    # Scatter 2 parabolic bouncing glowing embers onto burgundy carpet + hiss louver steam + pipe leak!
    _pose_slag_ballistic(f, 'slag_a', 'vfx_slag_a', 484.0, t, 0.04, 0.42, -8.0, 12.0, -340.0, 210.0, 2250.0, 668.0, 560.0, 0.78, 0.46, 0.94)
    _pose_slag_ballistic(f, 'slag_b', 'vfx_slag_b', 496.0, t, 0.06, 0.39, -4.0, 0.0, -245.0, 150.0, 2320.0, 712.0, -640.0, 0.70, 0.44, 0.88)
    _pose_vent_ribbon(f, seg(t, 0.05, 0.42), 'vent_steam_a', 'vfx_vent_steam_a', max_a=0.52, reach_x=74.0, rise_y=40.0, s_base=0.82)
    _pose_pipe_leak(f, seg(t, 0.04, 0.34), max_a=0.72, scale=0.88)

    if t < 0.03:
        return _blend_frame(base, f, ease(t / 0.03))
    if t > dur - 0.04:
        return _blend_frame(f, base, ease((t - (dur - 0.04)) / 0.04))
    return f


def die(t: float) -> Frame:
    """1.10s Catastrophic Boiler Death — 2-STAGE HINGE-SNAP + CARPET DUST BLOOM + BLACKBODY COOLING!

    - 0.00..0.24s: violent steam-choke stutter, pipe leak & louver steam sputtering, loose wheel spin.
    - 0.24..0.38s: STAGE 1 — TOP HINGE SNAPS FIRST! Arched toothed door tilts crookedly downward-right-and-outward
                   pivoting STRICTLY around its BOTTOM-LEFT hinge pin `(172, 514)` (exact offset relative to
                   `door_hinge (172, 456)` -> `py = -58.0`!). Tiny ember `slag_a` pops free from top pin `(172, 408)`!
    - 0.38..0.58s: STAGE 2 — BOTTOM HINGE SHEARS OFF! True gravity acceleration (`u^2`) drops door outward-left
                   onto burgundy carpet, SLAMMING FLAT in 1-point perspective @ `0.58s`!
    - 0.57..0.94s: `die_dust_puff` blooms outward along burgundy carpet + heavy cast-iron double-clatter bounce!
    - 0.16..0.84s: Asymmetric blackbody cooling (`orange -> crimson -> dark cherry -> cold soot`, `0.0000` glow at end!).
    - 0.50..1.10s: Lazy cold dark soot drifting UP-RIGHT in train slipstream, holding softly at `t = 1.10s`.
    """
    dur = 1.10
    t = clamp(t, 0.0, dur)
    base = _closed_rest()
    if t <= 1e-6:
        return base

    f = Frame()
    f.P = Pose(base.P)
    f.extra['slot_rgba'] = dict(base.extra['slot_rgba'])
    f.extra['slot_att'] = dict(base.extra['slot_att'])
    _hide_all_vfx(f)
    _att(f, 'furnace_door', 'furnace_door')
    _rgba(f, 'furnace_door', 1.0, 1.0, 1.0, 1.0)
    P = f.P

    choke = bump(t, 0.0, 0.12, 0.28)
    vib = math.sin(t * TAU * 25.0) * choke
    sag = ease(seg(t, 0.24, 0.88))
    slam_ring = kick_win(t, 0.58, 0.84, freq=18.0, damp=12.0)

    # Heavy bolted 20-ton iron hull barely squishes (stays inside strict rigidity cap!), mechanical limbs collapse!
    _set_hull(
        P,
        mid_shx=-1.40 * sag + 1.15 * vib + 0.30 * slam_ring,
        mid_sx=0.014 * sag + 0.008 * choke,
        mid_sy=-0.025 * sag + 0.012 * choke,
        mid_x=2.6 * vib,
        crn_shx=-1.05 * sag + 0.85 * vib,
        crn_sy=-0.022 * sag + 0.010 * choke,
        crn_y=-7.8 * sag + 2.8 * vib + 1.4 * slam_ring,
        bel_sx=0.014 * choke - 0.010 * sag,
        bel_sy=-0.014 * sag,
    )

    # Bellows coughs violently then slumps completely deflated & sagging!
    def _die_bel(tt: float) -> float:
        return clamp(0.18 + 0.42 * bump(tt, 0.02, 0.11, 0.22) - 1.02 * ease(seg(tt, 0.20, 0.78)), -1.0, 1.0)

    _set_bellows_wave(f, _die_bel(t - 0.06), _die_bel(t - 0.04), _die_bel(t - 0.02), _die_bel(t), sag_y=-6.5 * sag)

    # Whistle cap rattles then drops limp; chimney & nozzle droop heavy; wheels spin loose downward; aux dial dead!
    P['whistle_pipe'] = (-10.5 * sag + 4.2 * vib, 0.0, 0.0, 1.0, 1.0 - 0.05 * sag, 0.0, 0.0)
    P['whistle_cap'] = (CAP_CLOSED + (CAP_OPEN_WIDE - CAP_CLOSED + 24.0) * ease(seg(t, 0.10, 0.54)) + 14.0 * vib, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['chimney_base'] = (-6.2 * sag + 2.8 * vib, 0.0, 0.0, 1.0, 1.0 - 0.07 * sag, 0.0, 0.0)
    P['chimney_lip'] = (-3.2 * sag, 0.0, 0.0, 1.0 + 0.04 * sag, 1.0, 0.0, 0.0)
    P['nozzle_base'] = (-12.5 * sag + 3.0 * vib, 4.2 * sag, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['nozzle_tip'] = (-4.8 * sag, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['valve_wheel'] = (-118.0 * ease_out(seg(t, 0.06, 0.68)), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['micro_valve'] = (132.0 * ease_out(seg(t, 0.04, 0.56)), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['aux_gauge_needle'] = (-16.0 + 162.0 * sag + 24.0 * vib, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    # ── 2-STAGE HINGE-SNAP DOOR DROP ──────────────────────────────────────────────────────────
    # Exact bottom-left hinge pin `(172, 514)` local offset relative to `door_hinge (172, 456)` -> (0, -58) in Spine Y-up!
    PIN_Y = -58.0

    def _pin_offset(r_deg: float, sy_v: float, shy_deg: float) -> tuple[float, float]:
        ay = math.radians(r_deg + 90.0 + shy_deg)
        return (-math.cos(ay) * sy_v * PIN_Y, PIN_Y * (1.0 - math.sin(ay) * sy_v))

    # Stage 1 end target @ t = 0.38s (top hinge snapped free, tilted crookedly downward-right & sagging outward!)
    s1_r, s1_sx, s1_sy, s1_shx, s1_shy = -19.5, 0.98, 0.94, -5.0, -9.5
    s1_dx, s1_dy = _pin_offset(s1_r, s1_sy, s1_shy)
    # Final flat 1-point-perspective carpet pose (grounded cleanly inside y=[600..765], screen y=[650..815]!)
    end_dx, end_dy = -62.0, -191.0
    end_r, end_sx, end_sy, end_shx, end_shy = -14.0, 0.96, 0.45, -20.0, -42.0

    if t < 0.24:
        # Shuddering against strained bolts
        dr = 2.8 * vib
        d_dx, d_dy = _pin_offset(dr, 1.0, 0.0)
        P['door_hinge'] = (dr, d_dx, d_dy, 1.0, 1.0, 0.0, 0.0)
    elif t < 0.38:
        # STAGE 1: TOP HINGE SNAPS! Pivots strictly around pinned bottom-left hinge `(172, 514)` (with tiny hang creak!)
        q = (t - 0.24) / 0.14
        # Snap sharply outward-right then hesitate briefly hanging on bottom bolt before it shears!
        w1 = key(q, (0.0, 0.0), (0.36, 0.78), (0.62, 0.94), (0.78, 0.89), (1.0, 1.0))
        dr = lerp(0.0, s1_r, w1)
        dsx = lerp(1.0, s1_sx, w1)
        dsy = lerp(1.0, s1_sy, w1)
        dshx = lerp(0.0, s1_shx, w1)
        dshy = lerp(0.0, s1_shy, w1)
        d_dx, d_dy = _pin_offset(dr, dsy, dshy)
        P['door_hinge'] = (dr, d_dx, d_dy, dsx, dsy, dshx, dshy)
    elif t < 0.58:
        # STAGE 2: BOTTOM HINGE SHEARS OFF! True u^2 gravity fall outward-left onto burgundy carpet!
        q = (t - 0.38) / 0.20
        grav = q * q
        d_dx = lerp(s1_dx, end_dx, ease_out(q) * 0.65 + q * 0.35)
        d_dy = lerp(s1_dy, end_dy, grav)
        dr = lerp(s1_r, end_r, q) - 4.5 * math.sin(q * math.pi)
        dsx = lerp(s1_sx, end_sx, q)
        dsy = lerp(s1_sy, end_sy, grav * 0.85 + q * 0.15)
        dshx = lerp(s1_shx, end_shx, q)
        dshy = lerp(s1_shy, end_shy, grav * 0.80 + q * 0.20)
        P['door_hinge'] = (dr, d_dx, d_dy, dsx, dsy, dshx, dshy)
    else:
        # Heavy cast-iron DOUBLE-CLATTER BOUNCE on burgundy carpet @ 0.58 -> 0.66 -> 0.74 -> 0.79 -> 0.84s!
        b1 = 4.0 * seg(t, 0.58, 0.74) * (1.0 - seg(t, 0.58, 0.74)) if t < 0.74 else 0.0
        b2 = 4.0 * seg(t, 0.74, 0.84) * (1.0 - seg(t, 0.74, 0.84)) if (0.74 <= t < 0.84) else 0.0
        lift = 24.0 * b1 + 8.0 * b2
        d_dx = end_dx - 3.0 * ease_out(seg(t, 0.58, 0.78))
        d_dy = end_dy + lift
        dr = end_r + 5.5 * b1 + 2.2 * b2
        dsy = end_sy + 0.085 * b1 + 0.028 * b2
        dshy = end_shy + 7.0 * b1 + 2.5 * b2
        P['door_hinge'] = (dr, d_dx, d_dy, end_sx, dsy, end_shx, dshy)

    # Darken fallen door slightly as warm firelight dies out
    cool_door = ease(seg(t, 0.40, 0.88))
    _rgba(f, 'furnace_door', lerp(1.0, 0.86, cool_door), lerp(1.0, 0.84, cool_door), lerp(1.0, 0.88, cool_door), 1.0)
    P['door_latch'] = (key(t, (0.0, 0.0), (0.14, 48.0), (0.26, 78.0), (0.58, 102.0), (0.68, 84.0), (0.82, 92.0), (1.10, 92.0)), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    _alpha(f, 'door_latch', 1.0)

    # Tiny dying ember `slag_a` popping free from the snapped upper hinge pin `(172, 408)` @ t = 0.24s!
    # Relative to vfx_slag_a rest (240, 484): x0_off = -68, y0_off = +76
    _pose_slag_ballistic(
        f, 'slag_a', 'vfx_slag_a', 484.0, t, t0=0.24, dur_s=0.40,
        x0_off=-68.0, y0_off=76.0, vx=-115.0, vy=95.0, g=1750.0,
        floor_canvas_y=624.0, spin_deg_s=-420.0, scale=0.44, bounce_e=0.38, max_a=0.92,
    )

    # Bold 1-point-perspective carpet impact ash & dust ring blooming outward RIGHT at door slam t = 0.57..0.94s!
    dp = seg(t, 0.565, 0.94)
    if 0.0 < dp < 1.0:
        da = 0.90 * ease_out(seg(dp, 0.0, 0.10)) * (1.0 - ease(seg(dp, 0.34, 1.0)))
        P['vfx_die_dust'] = (-24.0, -18.0 - 20.0 * dp, -6.0 + 18.0 * ease_out(dp),
                             0.76 + 0.88 * ease_out(dp), 0.56 + 0.68 * ease_out(dp), -14.0, 0.0)
        _rgba(f, 'die_dust_puff', 1.0, 0.96, 0.93, da)

    # ── ASYMMETRIC BLACKBODY THERMAL COOLING (orange -> crimson -> dark cherry -> cold soot 0.0000!) ──
    def _cool_slot(slot: str, t_start: float, t_end: float, sput: float = 0.0, base_a: float = 1.0) -> float:
        if t >= t_end:
            _rgba(f, slot, 0.12, 0.08, 0.09, 0.0)
            return 0.0
        c = clamp(ease(seg(t, t_start, t_end)) - sput)
        cr, cg, cb = _blackbody_rgb(c)
        al = base_a * clamp(1.0 - (c ** 1.35))
        _rgba(f, slot, cr, cg, cb, al)
        return al

    # 1. Ash pan cools first (0.16..0.52s)
    _cool_slot('ash_pan_glow', 0.16, 0.52, base_a=0.88)
    # 2. Left & right flames snuff out staggered (0.18..0.56s & 0.22..0.62s)
    al_l = _cool_slot('fire_tongue_l', 0.18, 0.56, sput=0.14 * bump(t, 0.24, 0.30, 0.38), base_a=0.88)
    al_r = _cool_slot('fire_tongue_r', 0.22, 0.62, sput=0.14 * bump(t, 0.30, 0.36, 0.44), base_a=0.88)
    # 3. Center flame gives ONE feeble dying sputter around t = 0.50s then snuffs out @ 0.72s!
    sput_c = 0.36 * bump(t, 0.43, 0.50, 0.58)
    al_c = _cool_slot('fire_tongue_c', 0.22, 0.72, sput=sput_c, base_a=0.94)
    # Shrink dying 2-bone flames downward as they cool
    P['flame_l_base'] = (4.0 * vib, 0.0, -14.0 * (1.0 - al_l), 0.7 + 0.3 * al_l, max(0.22, 0.25 + 0.70 * al_l), 8.0 * vib, 0.0)
    P['flame_l_tip'] = (-10.0 * vib, 0.0, 0.0, 1.0, 0.8, 0.0, 0.0)
    P['flame_c_base'] = (-3.0 * vib, 0.0, -16.0 * (1.0 - al_c) + 12.0 * sput_c, 0.65 + 0.35 * al_c, max(0.22, 0.25 + 0.78 * al_c), -6.0 * vib, 0.0)
    P['flame_c_tip'] = (14.0 * sput_c, 0.0, 0.0, 1.0, 0.85 + 0.25 * sput_c, 0.0, 0.0)
    P['flame_r_base'] = (3.0 * vib, 0.0, -14.0 * (1.0 - al_r), 0.7 + 0.3 * al_r, max(0.22, 0.25 + 0.70 * al_r), 6.0 * vib, 0.0)
    P['flame_r_tip'] = (-8.0 * vib, 0.0, 0.0, 1.0, 0.8, 0.0, 0.0)
    # 4. Coal bed back & front cool deeply crimson -> dark cherry -> cold soot (0.20..0.78s)
    _cool_slot('coal_bed_front', 0.20, 0.74, sput=0.14 * sput_c, base_a=0.95)
    _cool_slot('coal_bed_back',  0.22, 0.78, sput=0.16 * sput_c, base_a=0.96)
    # 5. Side louver heat vent retains residual brick heat and cools LAST (0.28..0.84s)!
    _cool_slot('side_vent_glow', 0.28, 0.84, base_a=0.88)
    # 6. Additive core, floor spill & copper heat seams cool strictly to 0.0000!
    _cool_slot('fire_core_glow', 0.18, 0.70, sput=0.22 * sput_c, base_a=0.34)
    _cool_slot('fire_floor_glow', 0.18, 0.74, sput=0.18 * sput_c, base_a=0.44)
    _cool_slot('boiler_heat_seams', 0.16, 0.62, base_a=0.38 * choke + 0.12)
    _alpha(f, 'door_seam_glow', 0.55 * choke if t < 0.24 else 0.0)
    _alpha(f, 'firebox_sparks_a', 0.0)
    _alpha(f, 'firebox_sparks_b', 0.0)

    # Final sputtering grey-cream steam choke from pipe elbow, whistle & right louvers (0.04..0.48s)
    sput_mod = 0.55 + 0.45 * abs(math.sin(t * TAU * 9.0))
    _pose_pipe_leak(f, seg(t, 0.04, 0.44), max_a=0.78 * sput_mod, scale=0.92)
    _pose_vent_ribbon(f, seg(t, 0.08, 0.50), 'vent_steam_a', 'vfx_vent_steam_a', max_a=0.58 * sput_mod, reach_x=72.0, rise_y=40.0, s_base=0.86)
    hw = seg(t, 0.08, 0.46)
    if 0.0 < hw < 1.0:
        ha = 0.62 * sput_mod * ease_out(seg(hw, 0.0, 0.16)) * (1.0 - ease(seg(hw, 0.40, 1.0)))
        P['vfx_whistle_a'] = (-10.0 - 12.0 * hw, 24.0 * hw, 26.0 * hw, 0.34 + 0.44 * hw, 0.30 + 0.52 * hw, 0.0, 0.0)
        _rgba(f, 'whistle_steam_a', 0.86, 0.84, 0.82, ha)

    # Lazy cold dark soot ribbon & chimney wisp drifting gently UP-RIGHT in train slipstream (holds softly at t=1.10s!)
    ds = ease(seg(t, 0.50, 0.98))
    if ds > 0.001:
        # `smoke_firebox_die` rides on `vfx_maw_plume_b` (`maw_plume_b` is strictly alpha=0!)
        P['vfx_maw_plume_b'] = (-8.0 * ds, 18.0 * ds + 3.0 * math.sin(t * 4.5), 54.0 * ds, 0.72 + 0.36 * ds, 0.66 + 0.48 * ds, 0.0, 0.0)
        _rgba(f, 'smoke_firebox_die', 0.88, 0.86, 0.90, 0.64 * ds)
        P['vfx_smoke_a'] = (14.0 * ds, 58.0 * ds, 78.0 * ds, 0.48 + 0.42 * ds, 0.44 + 0.36 * ds, 0.0, 0.0)
        _rgba(f, 'smoke_chimney_a', 0.86, 0.85, 0.88, 0.42 * ds)

    if t < 0.03:
        return _blend_frame(base, f, ease(t / 0.03))
    return f


# ── MANDATORY COMPATIBILITY ALIASES (exact Track-0 safe) ─────────────────────────────────────

def cast(t: float) -> Frame:
    """1.12s dramatic pressure-charge whistle siren alias (time-scaled from whistle_cannon)."""
    return whistle_cannon(clamp(t, 0.0, 1.12) * (1.36 / 1.12))


def power_up(t: float) -> Frame:
    """0.80s stoke-up 5-bone bellows double-pump + ratchet valve crank + heat seam flare + chimney soot!"""
    dur = 0.80
    t = clamp(t, 0.0, dur)
    base = _closed_rest()
    if t <= 1e-6 or t >= dur - 1e-6:
        return base

    f = Frame()
    f.P = Pose(base.P)
    f.extra['slot_rgba'] = dict(base.extra['slot_rgba'])
    f.extra['slot_att'] = dict(base.extra['slot_att'])
    _hide_all_vfx(f)
    P = f.P

    pump = bump(t, 0.06, 0.24, 0.40) + 1.15 * bump(t, 0.36, 0.52, 0.72)
    swell = bump(t, 0.14, 0.48, 0.76)
    _set_hull(
        P,
        mid_shx=1.45 * swell,
        mid_sx=0.015 * swell,
        mid_sy=0.022 * swell,
        crn_shx=1.05 * swell,
        crn_sy=0.022 * swell,
        crn_y=7.5 * swell,
        bel_sx=0.020 * swell,
        bel_sy=0.018 * swell,
    )

    def _pu_bel(tt: float) -> float:
        return clamp(0.18 + 0.82 * math.sin(seg(tt, 0.04, 0.72) * TAU * 2.0), -1.0, 1.0)

    _set_bellows_wave(f, _pu_bel(t - 0.06), _pu_bel(t - 0.04), _pu_bel(t - 0.02), _pu_bel(t))
    P['valve_wheel'] = (_ratchet(t, 0.0, [(0.06, 0.24, 90.0, 12.0), (0.28, 0.44, 175.0, 14.0), (0.54, 0.74, 0.0, -11.0)]), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['micro_valve'] = (_ratchet(t, 0.0, [(0.06, 0.32, -165.0, -16.0), (0.52, 0.74, 0.0, 14.0)]), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['whistle_cap'] = (CAP_CLOSED + _whistle_hop(seg(t, 0.28, 0.76), 66.0), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    P['chimney_base'] = (0.0, 0.0, 0.0, 1.0 - 0.06 * swell, 1.0 + 0.12 * swell, 0.0, 0.0)
    P['chimney_lip'] = (0.0, 0.0, 8.5 * swell, 1.0 + 0.14 * swell, 1.0, 0.0, 0.0)
    P['aux_gauge_needle'] = (-16.0 - 48.0 * swell, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    _rgba(f, 'door_seam_glow', 1.0, 0.88, 0.48, clamp(0.72 * swell))
    _set_fire_live(
        f, t / dur,
        intensity=1.0 + 0.38 * swell,
        flare=clamp(0.20 + 0.65 * pump),
        floor_a=0.44 + 0.30 * swell,
        core_a=0.22 + 0.42 * swell,
        heat_seam_a=0.14 + 0.72 * swell,
        spark_a=0.84,
    )
    _pose_chimney_puff(f, seg(t, 0.32, 0.76), 'smoke_chimney_a', 'vfx_smoke_a', rise=112.0, drift_x=88.0, max_a=0.76, s0=0.38, s1=1.14, rot_dir=1.0)
    _pose_pipe_leak(f, seg(t, 0.26, 0.62), max_a=0.58, scale=0.82)

    if t < 0.04:
        return _blend_frame(base, f, ease(t / 0.04))
    if t > dur - 0.05:
        return _blend_frame(f, base, ease((t - (dur - 0.05)) / 0.05))
    return f


def summon(t: float) -> Frame:
    """0.80s quick toothed-door swing & ballistic slag coal ejection alias."""
    dur = 0.80
    t = clamp(t, 0.0, dur)
    base = _closed_rest()
    if t <= 1e-6 or t >= dur - 1e-6:
        return base

    f = Frame()
    f.P = Pose(base.P)
    f.extra['slot_rgba'] = dict(base.extra['slot_rgba'])
    f.extra['slot_att'] = dict(base.extra['slot_att'])
    _hide_all_vfx(f)
    P = f.P

    eject = bump(t, 0.16, 0.34, 0.60)
    _set_hull(
        P,
        mid_shx=1.85 * eject,
        mid_sy=0.018 * eject,
        mid_x=-3.2 * eject,
        crn_shx=1.25 * eject,
        crn_y=5.5 * eject,
        bel_sx=0.022 * eject,
        bel_x=-3.6 * eject,
    )
    door_a = key(t, (0.0, 0.0), (0.14, 0.08), (0.28, 0.42), (0.36, 0.45), (0.54, 0.0), (0.62, 0.10), (0.70, 0.0), (0.80, 0.0))
    _pose_door_swing(f, door_a, latch_r=46.0 * eject, fire_lit=eject)
    _rgba(f, 'door_seam_glow', 1.0, 0.90, 0.56, clamp(0.84 * eject))
    _set_bellows_wave(f, 0.18 - 0.72 * eject, 0.18 - 0.80 * eject, 0.18 - 0.84 * eject, 0.18 - 0.78 * eject)
    _set_fire_live(
        f, t / dur,
        intensity=1.0 + 0.35 * eject,
        flare=clamp(0.20 + 0.65 * eject),
        floor_a=0.44 + 0.30 * eject,
        core_a=0.22 + 0.42 * eject,
        heat_seam_a=0.14 + 0.46 * eject,
        spark_a=0.80,
    )
    _fire_4_slag_volley(f, t, t0=0.26, spread=0.84, max_a=0.96)
    _pose_vent_ribbon(f, seg(t, 0.50, 0.76), 'vent_steam_a', 'vfx_vent_steam_a', max_a=0.44, reach_x=64.0, rise_y=36.0, s_base=0.78)

    if t < 0.04:
        return _blend_frame(base, f, ease(t / 0.04))
    if t > dur - 0.05:
        return _blend_frame(f, base, ease((t - (dur - 0.05)) / 0.05))
    return f


def revive(t: float) -> Frame:
    """0.80s re-hinge fallen door & re-ignite firebox from dead husk back into exact idle_loop(0)!"""
    dur = 0.80
    t = clamp(t, 0.0, dur)
    f_dead = die(1.10)
    f_live = _closed_rest()
    if t <= 1e-6:
        return f_dead
    if t >= dur - 1e-6:
        return f_live
    w = ease(t / dur)
    f = _blend_frame(f_dead, f_live, w)
    ign = bump(t, 0.34, 0.54, 0.76)
    cy = f.P['hull_crown'][2]
    f.P['hull_crown'] = (0.0, 0.0, cy + 5.2 * ign, 1.0, clamp(f.P['hull_crown'][4] + 0.018 * ign, 0.974, 1.026), f.P['hull_crown'][5], 0.0)
    _rgba(f, 'fire_core_glow', 1.0, 0.84, 0.52, clamp(0.20 * w + 0.58 * ign))
    _rgba(f, 'fire_floor_glow', 1.0, 0.74, 0.36, clamp(0.40 * w + 0.40 * ign))
    _rgba(f, 'boiler_heat_seams', 1.0, 0.78, 0.38, clamp(0.10 * w + 0.56 * ign))
    _rgba(f, 'smoke_firebox_die', 0.88, 0.86, 0.90, 0.64 * (1.0 - ease(seg(t, 0.0, 0.38))))
    return f


# ── TRACK 1: 6 PRESSURE GAUGE OVERLAY CLIPS (0.40s loop, Bourdon-tube micro-physics!) ────────
# STRICTLY ONLY `gauge_needle` & `gauge_red_glow`! Exact periodic via `pkey(u, ...)` (`t=0 == t=0.40`).
# Calibrated from V6-B crimson redline wedge (-29.9° top .. -81.6° bottom in gauge_needle space):
#   0° = 12:00 straight up, +90° = 9:00 left, -90° = 3:00 right!

def _bourdon_clip(t: float, r_pts: tuple[tuple[float, float], ...], glow_pts: tuple[tuple[float, float], ...] | None) -> Frame:
    f = Frame()
    u = (t % 0.40) / 0.40
    r_deg = pkey(u, *r_pts)
    f.P['gauge_needle'] = (r_deg, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    if glow_pts is None:
        _rgba(f, 'gauge_red_glow', 1.0, 0.28, 0.14, 0.0)
    else:
        ga = clamp(pkey(u, *glow_pts))
        _rgba(f, 'gauge_red_glow', 1.0, 0.24 + 0.20 * ga, 0.10 + 0.10 * ga, ga)
    return f


def gauge_0(t: float) -> Frame:
    """Resting low-left (~+134°), gentle damped mechanical settle (±0.6°), glow=0."""
    return _bourdon_clip(
        t,
        ((0.00, 134.0), (0.28, 134.55), (0.56, 133.9), (0.80, 133.45)),
        None,
    )


def gauge_1(t: float) -> Frame:
    """Low steam (~+82°), soft stepped Bourdon steam heartbeat kick (+80.5°..+84.0°), glow=0."""
    return _bourdon_clip(
        t,
        ((0.00, 82.8), (0.14, 80.5), (0.26, 81.4), (0.42, 83.2), (0.68, 84.0), (0.86, 83.4)),
        None,
    )


def gauge_2(t: float) -> Frame:
    """Medium pressure (~+32°), crisp asymmetric double-pulse kick (+29.5°..+35.0°), glow=0."""
    return _bourdon_clip(
        t,
        ((0.00, 33.4), (0.11, 29.5), (0.22, 32.6), (0.34, 30.8), (0.48, 34.2), (0.72, 35.0), (0.88, 34.0)),
        None,
    )


def gauge_3(t: float) -> Frame:
    """Elevated caution (~-14°, just left of red wedge), nervous uneven ratchet ticks (-18.0°..-10.5°), glow=0.14..0.34."""
    return _bourdon_clip(
        t,
        ((0.00, -12.6), (0.09, -16.8), (0.19, -15.4), (0.30, -18.0), (0.42, -13.2),
         (0.55, -14.8), (0.68, -10.5), (0.82, -11.4), (0.92, -14.0)),
        ((0.00, 0.16), (0.12, 0.28), (0.30, 0.34), (0.52, 0.19), (0.70, 0.14), (0.88, 0.22)),
    )


def gauge_4(t: float) -> Frame:
    """Inside crimson redline (~-48°), spiky overpressure surges + recoil dip (-53.5°..-43.0°), glow=0.48..0.88."""
    return _bourdon_clip(
        t,
        ((0.00, -47.0), (0.08, -53.2), (0.16, -46.2), (0.25, -51.8), (0.35, -44.0),
         (0.46, -53.5), (0.56, -47.8), (0.68, -43.0), (0.79, -50.8), (0.90, -45.5)),
        ((0.00, 0.56), (0.09, 0.86), (0.24, 0.62), (0.46, 0.88), (0.68, 0.48), (0.82, 0.78)),
    )


def gauge_5(t: float) -> Frame:
    """Pinned deep in redline (~-76°), HARD asymmetric stop-pin buzz rattling against max peg (-82.5°..-69.5°), glow=0.76..1.00!"""
    return _bourdon_clip(
        t,
        ((0.00, -82.0), (0.06, -72.0), (0.12, -82.5), (0.19, -76.2), (0.25, -82.4),
         (0.33, -69.5), (0.40, -82.2), (0.47, -73.8), (0.53, -82.5), (0.61, -70.8),
         (0.68, -82.1), (0.76, -75.0), (0.82, -82.5), (0.90, -71.5), (0.96, -82.2)),
        ((0.00, 0.98), (0.12, 0.78), (0.25, 1.00), (0.38, 0.76), (0.53, 1.00),
         (0.66, 0.80), (0.80, 0.99), (0.92, 0.77)),
    )


FUNCS = {
    'idle_loop':      idle_loop,
    'idle_open':      idle_open,
    'attack':         attack,
    'rake_double':    rake_double,
    'rake_triple':    rake_triple,
    'whistle_cannon': whistle_cannon,
    'blowout':        blowout,
    'reclose':        reclose,
    'hurt':           hurt,
    'hurt_open':      hurt_open,
    'die':            die,
    'cast':           cast,
    'power_up':       power_up,
    'summon':         summon,
    'revive':         revive,
    'gauge_0':        gauge_0,
    'gauge_1':        gauge_1,
    'gauge_2':        gauge_2,
    'gauge_3':        gauge_3,
    'gauge_4':        gauge_4,
    'gauge_5':        gauge_5,
}
