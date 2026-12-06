"""Weighty V3 anti-goofy biomechanical & lineless-gouache explosion animations for
corsair_powderkeg_bot (火药桶工兵机 / Powderkeg Bot — 220px, facing LEFT).

V3 Improvements:
- ZERO horizontal white rabbit-ear steam blobs: translucent smoky-cream vapor wisps curl cleanly
  UPWARD from the actual top lid seams (`crack_steam_a/b`)!
- ZERO cartoon rubber pancake squash: `zipline_land` absorbs impact in <= 3.5% tight oak/iron
  compression (`sdev = 0.0000` on all rigid iron bones, compact <= 10.5px drop).
- ZERO bright yellow clipart starburst: `attack` & `die` feature a dramatic 0.18s inward
  vacuum-cinch anticipation (staves cinch inward, cracks flare white-amber, fuse burns down to
  collar) erupting into multi-layer lineless charcoal/vermilion/amber gouache blast billows +
  4 tumbling oak staves + bouncing 9-tooth bronze cogwheel + rising pirate skull smoke!
- Authentic `idle_loop` internal clockwork escapement ticks (+15 deg every 0.45s with crisp
  spring backlash & subtle off-center torque shift, rock-solid 0.0000px skids).
- Menacing asymmetric `idle_lit` overpressure-tremor cycles (slow bulge & orange->white-hot
  seams -> sudden sharp metallic shudder & upward lid steam vent -> brief tense recoil).
- Natural heavy `zipline_slide` pendulum inertia (<= 6.8 deg, NOT stiff 22 deg!).
"""
from __future__ import annotations

import math
import rigdef
from rigutil import (
    Frame, TAU, ballistic_bounce, blend_poses, bump, clamp, ease, ease_in, ease_out,
    hold, key, kick_win, lerp, pkey, seg,
)

ANIMS: dict[str, tuple[float, bool]] = {
    'idle_loop':     (1.80, True),
    'idle_lit':      (1.20, True),
    'zipline_slide': (0.60, True),
    'zipline_land':  (0.52, False),
    'cast':          (0.88, False),
    'attack':        (0.98, False),
    'hurt':          (0.42, False),
    'die':           (1.12, False),
    'power_up':      (0.76, False),
    'summon':        (0.56, False),
    'revive':        (0.78, False),
}

EVENTS: dict[str, list[tuple[str, float]]] = {
    'cast':   [('ignite', 0.34)],
    'attack': [('hit', 0.44)],
    'die':    [('explode', 0.18)],
}

# Unit normal perpendicular to barrel's tilted axis in Spine Y-up:
# Outward-right = (+0.986, +0.165), Outward-left = (-0.986, -0.165)
_NX, _NY = 0.986, 0.165


def _S(pt: tuple[float, float]) -> tuple[float, float]:
    return (
        (pt[0] - rigdef.ORIGIN[0]) * rigdef.WORLD_SCALE,
        (rigdef.ORIGIN[1] - pt[1]) * rigdef.WORLD_SCALE,
    )


def _default_sr() -> dict:
    sr = {s: (1.0, 1.0, 1.0, 1.0) for s in rigdef.BODY_SLOTS}
    for s in rigdef.HIDDEN_AT_REST:
        sr[s] = (1.0, 1.0, 1.0, 0.0)
    sr['ground_shadow'] = (1.0, 1.0, 1.0, 0.88)
    return sr


def _hide_body_keep_cog(sr: dict) -> None:
    """Hide blown-up barrel body while keeping `cogwheel` visible for ballistic explosion flight!"""
    for s in rigdef.BODY_SLOTS:
        if s != 'cogwheel':
            sr[s] = (1.0, 1.0, 1.0, 0.0)
    sr['crack_glow'] = (1.0, 1.0, 1.0, 0.0)
    sr['eye_glow'] = (1.0, 1.0, 1.0, 0.0)
    sr['crack_steam_a'] = (1.0, 1.0, 1.0, 0.0)
    sr['crack_steam_b'] = (1.0, 1.0, 1.0, 0.0)


def _apply_stave_pressure(
    f: Frame,
    bulge_px: float,
    hoop_rattle: float = 0.0,
    top_drop: float = 0.0,
    hoop_top_lead: float = 1.0,
) -> None:
    """Deform ONLY the middle oak belly staves radially (`>0` outward bulge, `<0` inward vacuum-cinch!)
    strictly between the two unyielding rigid iron hoops (`hoop_top`, `hoop_bot`, sdev == 0.0000!).
    """
    bl = float(bulge_px)
    f.P.add(
        'stave_bulge_l',
        r=0.20 * bl,
        x=-_NX * bl,
        y=-_NY * bl,
    )
    f.P.add(
        'stave_bulge_r',
        r=-0.20 * bl,
        x=_NX * bl * 1.02,
        y=_NY * bl * 1.02,
    )
    # Rigid iron hoops strain & rattle crisply in opposition without ever scaling!
    f.P.add(
        'hoop_top',
        r=1.15 * hoop_rattle * hoop_top_lead,
        x=0.28 * hoop_rattle * hoop_top_lead,
        y=top_drop + 0.12 * max(0.0, bl) - 0.16 * min(0.0, bl) + 0.35 * abs(hoop_rattle),
    )
    f.P.add(
        'hoop_bot',
        r=-0.85 * hoop_rattle,
        x=-0.22 * hoop_rattle,
        y=-0.05 * max(0.0, bl),
    )


def _apply_lid_steam(
    f: Frame, sr: dict, p_a: float, p_b: float, intensity: float = 0.85,
) -> None:
    """Delicate upward-curling translucent smoky-cream vapor wisps venting cleanly UPWARD
    from the top lid seams (ZERO horizontal rabbit-ear blobs!).
    """
    if 0.004 < p_a < 0.996:
        q = clamp(p_a)
        env = ease_out(min(1.0, q * 4.5)) * (1.0 - ease(clamp((q - 0.38) / 0.62)))
        sx = 0.72 + 0.36 * ease_out(q)
        sy = 0.56 + 0.62 * ease_out(q)
        f.P.add(
            'vfx_crack_steam_a',
            r=-3.5 + 8.5 * math.sin(math.pi * q),
            x=2.5 * ease_out(q),
            y=16.0 * ease_out(q),
            sx=sx - 1.0,
            sy=sy - 1.0,
        )
        sr['crack_steam_a'] = (0.98, 0.96, 0.92, clamp(env * intensity))
    else:
        sr['crack_steam_a'] = (1.0, 1.0, 1.0, 0.0)

    if 0.004 < p_b < 0.996:
        q = clamp(p_b)
        env = ease_out(min(1.0, q * 4.5)) * (1.0 - ease(clamp((q - 0.38) / 0.62)))
        sx = 0.70 + 0.34 * ease_out(q)
        sy = 0.54 + 0.58 * ease_out(q)
        f.P.add(
            'vfx_crack_steam_b',
            r=4.0 - 8.0 * math.sin(math.pi * q),
            x=-2.2 * ease_out(q),
            y=15.0 * ease_out(q),
            sx=sx - 1.0,
            sy=sy - 1.0,
        )
        sr['crack_steam_b'] = (0.98, 0.96, 0.92, clamp(env * intensity * 0.92))
    else:
        sr['crack_steam_b'] = (1.0, 1.0, 1.0, 0.0)


def _apply_fuse_wave(
    f: Frame, phase: float, amp0: float, amp1: float, amp2: float,
    bias0: float = 0.0, bias1: float = 0.0, bias2: float = 0.0,
    irregular: float = 0.0,
) -> None:
    """Smooth 3-bone delayed phase-lag wave along curved fuse_0 -> fuse_1 -> fuse_2."""
    h2_0 = irregular * math.sin(TAU * (phase * 1.5 + 0.31))
    h2_1 = irregular * 1.30 * math.sin(TAU * (phase * 1.5 - 0.14))
    h2_2 = irregular * 1.60 * math.sin(TAU * (phase * 1.5 - 0.42))
    f.P.add('fuse_0', r=bias0 + amp0 * math.sin(TAU * phase) + h2_0)
    f.P.add('fuse_1', r=bias1 + amp1 * math.sin(TAU * (phase - 0.18)) + h2_1)
    f.P.add('fuse_2', r=bias2 + amp2 * math.sin(TAU * (phase - 0.36)) + h2_2)


def _apply_fuse_burn_to_collar(f: Frame, burn: float) -> None:
    """During the 0.18s vacuum-cinch anticipation, burn/retract the 3-bone curved fuse smoothly
    into the iron lid grommet collar via uniform root-grommet contraction (ZERO mesh inversions!).
    """
    b = clamp(burn)
    if b <= 1e-4:
        return
    # Contracting `fuse_0` pulls the entire curved fuse & spark smoothly straight toward the lid collar!
    sc_fuse = 1.0 - 0.46 * b
    f.P.add('fuse_0', r=-8.0 * b, s=sc_fuse - 1.0)
    f.P.add('fuse_1', r=10.0 * b)
    f.P.add('fuse_2', r=-8.0 * b)
    # Compensate parent scale on the spark tip so it flares blazing white-hot right at the collar!
    comp = (1.0 / sc_fuse) - 1.0
    f.P.add('fuse_spark_rays_b', x=5.5 * b, s=comp)
    f.P.add('fuse_spark_core_b', x=5.5 * b, s=comp)


def _apply_spark(
    f: Frame, sr: dict, t: float, base_s: float = 0.96, freq: float = 5.0, hot: float = 0.0,
) -> None:
    """Warm organic smoldering spark jitter (replaces oversized cartoon star pulsing)."""
    f1 = 0.5 + 0.5 * math.sin(TAU * freq * t)
    f2 = 0.5 + 0.5 * math.sin(TAU * (freq * 2.0) * t + 1.35)
    f3 = 0.5 + 0.5 * math.sin(TAU * (freq * 3.0) * t + 0.60)
    jitter = 0.50 * f1 + 0.32 * f2 + 0.18 * f3
    sr_s = base_s * (0.86 + 0.22 * jitter + 0.12 * hot * f2)
    sc_s = base_s * (0.88 + 0.20 * (1.0 - f1) + 0.14 * hot)
    f.P.add('fuse_spark_rays_b', r=11.0 * math.sin(TAU * freq * 0.5 * t) + 5.0 * math.sin(TAU * freq * t + 0.8), s=sr_s - 1.0)
    f.P.add('fuse_spark_core_b', r=-15.0 * math.sin(TAU * freq * 0.5 * t + 0.6), s=sc_s - 1.0)
    sr['fuse_spark_rays'] = (1.0, lerp(0.92, 1.0, hot), lerp(0.76, 0.96, hot), 0.88 + 0.12 * jitter)
    sr['fuse_spark_core'] = (1.0, 1.0, lerp(0.90, 0.99, hot), 1.0)


def _apply_explosion(
    f: Frame, sr: dict, t: float, t_boom: float, dur: float,
    dx_origin: float = 0.0, dy_origin: float = 0.0, spread: float = 1.0,
) -> None:
    """V3 Layered Lineless Mega Crit Matte-Gouache Explosion (ZERO yellow clipart star!):
    - Multi-puff expanding charcoal-soot / crimson / orange-amber / incandescent cream angular
      gouache blast clouds (`boom_fire_a`, `boom_fire_b`, redesigned `boom_flash` puff core)
    - 4 tumbling oak/iron stave splinters (`stave_shard_a..d`) on true gravity arcs bouncing on y=0
    - Spinning 9-tooth bronze `cogwheel` launching & bouncing cleanly on deck y=0
    - Angular pirate skull smoke (`boom_smoke_skull`) rising & dissipating smoothly to alpha=0.0000
    """
    dt = t - t_boom
    if dt < 0.0:
        return
    p = clamp(dt / dur)
    fw: dict[str, tuple[float, float, float]] = {}

    # 1. Outer chunky charcoal-soot & deep crimson-vermilion angular gouache blast cloud (`boom_fire_a`)
    if dt <= 0.48:
        pa = dt / 0.48
        s_a = (1.02 + 0.92 * ease_out(pa)) * spread
        a_a = ease_out(min(1.0, pa * 14.0)) * (1.0 - ease(clamp((pa - 0.44) / 0.56)))
        f.P.add('vfx_boom_fire_a', r=14.0 * pa, x=dx_origin - 5.0 * pa, y=dy_origin + 16.0 * ease_out(pa), s=s_a - 1.0)
        sr['boom_fire_a'] = (1.0, lerp(1.0, 0.72, pa), lerp(1.0, 0.56, pa), clamp(a_a))

    # 2. Mid swirling fiery orange-amber gouache billows (`boom_fire_b`)
    if dt <= 0.36:
        pb = dt / 0.36
        s_b = (0.94 + 0.86 * ease_out(pb)) * spread
        a_b = ease_out(min(1.0, pb * 14.0)) * (1.0 - ease(clamp((pb - 0.36) / 0.64)))
        f.P.add('vfx_boom_fire_b', r=-22.0 * pb, x=dx_origin + 4.0 * pb, y=dy_origin + 18.0 * ease_out(pb), s=s_b - 1.0)
        sr['boom_fire_b'] = (1.0, 0.97, 0.86, clamp(a_b))

    # 3. Inner incandescent cream-amber angular gouache blast core puff (`boom_flash` — NO star!)
    if dt <= 0.22:
        pf = dt / 0.22
        fs = (0.92 + 0.68 * ease_out(min(1.0, pf * 2.2))) * spread
        fa = 1.0 - ease_in(clamp((pf - 0.28) / 0.72))
        f.P.add('vfx_boom_flash', r=-10.0 + 20.0 * pf, x=dx_origin, y=dy_origin + 6.0 * pf, s=fs - 1.0)
        sr['boom_flash'] = (1.0, 0.98, 0.92, clamp(fa))

    # 4. Rising angular pirate SKULL SMOKE drifting gently left in sea breeze, fading strictly to 0!
    if dt >= 0.08:
        ps = clamp((dt - 0.08) / max(0.26, dur - 0.10))
        s_sm = (0.64 + 0.86 * ease_out(ps)) * (0.96 + 0.08 * spread)
        a_sm = ease_out(clamp(ps / 0.18)) * (1.0 - ease(clamp((ps - 0.50) / 0.50)))
        breeze_x = -22.0 * ease_out(ps) + 3.0 * math.sin(math.pi * ps)
        f.P.add(
            'vfx_boom_smoke',
            r=-5.0 + 10.0 * ps,
            x=dx_origin + breeze_x,
            y=dy_origin + 10.0 + 62.0 * ease_out(ps),
            s=s_sm - 1.0,
        )
        sr['boom_smoke_skull'] = (0.96, 0.95, 0.94, clamp(a_sm * 0.95))

    # 5. Four tumbling oak/iron stave splinters on true gravity arcs bouncing cleanly on y = 0!
    shard_specs = [
        ('vfx_shard_a', 'stave_shard_a', (340.0, 390.0), -225.0 * spread, 285.0 * spread,  640.0, 16.0, 0.46, 0.00, min(0.84, dur - 0.04)),
        ('vfx_shard_b', 'stave_shard_b', (570.0, 390.0),  215.0 * spread, 260.0 * spread, -680.0, 16.0, 0.48, 0.00, min(0.86, dur - 0.04)),
        ('vfx_shard_c', 'stave_shard_c', (450.0, 310.0),  -88.0 * spread, 330.0 * spread,  740.0, 12.0, 0.45, 0.00, min(0.82, dur - 0.04)),
        ('vfx_shard_d', 'stave_shard_d', (460.0, 520.0),  148.0 * spread, 210.0 * spread, -590.0, 14.0, 0.46, 0.01, min(0.78, dur - 0.05)),
    ]
    for bone, slot, src_p, vx, vy, spin0, floor_y, rest, delay, sdur in shard_specs:
        ds = dt - delay
        if 0.0 <= ds <= sdur:
            sx0, sy0 = _S(src_p)
            wx, wy, wrot, _ = ballistic_bounce(
                ds, sx0 + dx_origin, sy0 + dy_origin,
                vx=vx, vy=vy, g=2050.0, floor_y=floor_y,
                rest=rest, drag_x=0.70, spin0=spin0, spin_damp=0.58, max_bounces=2,
            )
            q = ds / sdur
            sa = 1.0 - ease(clamp((q - 0.66) / 0.34))
            f.P.add(bone, r=wrot, x=wx - sx0, y=wy - sy0)
            sr[slot] = (1.0, 0.96, 0.92, clamp(sa))

    # 6. Spinning 9-tooth bronze cogwheel launching & bouncing cleanly on wooden deck y = 0!
    cog_dur = min(0.90, dur - 0.03)
    if dt <= cog_dur:
        cx0, cy0 = _S(rigdef.COG_C)
        cwx, cwy, cspin, _ = ballistic_bounce(
            dt, cx0 + dx_origin, cy0 + dy_origin + 10.0,
            vx=205.0 * spread, vy=365.0 * spread, g=2250.0, floor_y=29.5,
            rest=0.48, drag_x=0.74, spin0=-800.0, spin_damp=0.66, max_bounces=3,
        )
        fw['cogwheel_plane'] = (cwx, cwy, 0.0)
        f.P.add('cogwheel', r=cspin)
        qc = dt / cog_dur
        ca = 1.0 - ease(clamp((qc - 0.68) / 0.32))
        sr['cogwheel'] = (lerp(1.0, 0.74, qc), lerp(1.0, 0.72, qc), lerp(1.0, 0.70, qc), clamp(ca))
    else:
        sr['cogwheel'] = (1.0, 1.0, 1.0, 0.0)

    f.P.add('shadow_b', sx=0.34 * ease_out(min(1.0, p * 2.5)))
    sr['ground_shadow'] = (1.0, 1.0, 1.0, 0.88 * (1.0 - ease(clamp(p / 0.56))))
    f.extra['free_world'] = fw


def idle_loop(t: float) -> Frame:
    """Solid heavy riveted oak powderkeg with internal clockwork escapement ticks! (1.80s = 4 x 0.45s).
    - Bottom 9-tooth bronze cogwheel advances in crisp mechanical escapement steps (+15 deg every 0.45s
      with tiny spring backlash: +17 -> +15, +32 -> +30, +47 -> +45, then crisp escapement pawl release
      back to 0 deg!) causing a subtle off-center torque micro-shift in the heavy oak barrel housing.
    - Iron skids stay rock-solid (0.0000px drift).
    - Fuse tip smolders warmly with organic irregular spark jitter.
    """
    f = Frame()
    u = (t / 1.80) % 1.0
    sr = _default_sr()

    # Exact 0.45s (= 0.25 phase) escapement steps: +15 deg x 3 ticks with crisp -1.8 deg spring backlash,
    # followed by crisp spring-loaded escapement anchor reset on beat 4 (0.75..1.00) -> 0.0000 loop!
    cog_r = pkey(
        u,
        (0.000,  0.0),
        (0.028,  0.0),
        (0.072, 16.8),   # Tick 1 (+15 deg + spring backlash overshoot!)
        (0.105, 15.0),   # detent 1 lock
        (0.260, 15.0),
        (0.322, 31.8),   # Tick 2 (+30 deg + spring backlash!)
        (0.355, 30.0),   # detent 2 lock
        (0.510, 30.0),
        (0.572, 46.8),   # Tick 3 (+45 deg + spring backlash!)
        (0.605, 45.0),   # detent 3 lock
        (0.760, 45.0),
        (0.835, -2.0),   # Beat 4 escapement pawl release & spring-return click!
        (0.880,  0.0),
        (0.975,  0.0),
    )
    torque_frac = cog_r / 45.0
    # Crisp micro-impulse right on each escapement tick!
    tick_jolt = (
        bump(u, 0.035, 0.075, 0.135)
        + bump(u, 0.285, 0.325, 0.385)
        + bump(u, 0.535, 0.575, 0.635)
        - 1.15 * bump(u, 0.770, 0.835, 0.905)
    )

    # Subtle off-center torque micro-shift in the heavy barrel housing (rock-solid skids!)
    f.P.add(
        'barrel_body',
        r=1.8 * torque_frac + 0.75 * tick_jolt,
        x=-1.6 * torque_frac - 0.55 * tick_jolt,
        y=-0.65 * abs(tick_jolt),
    )
    f.P.add('cogwheel', r=cog_r)
    f.P.add('cogwheel_plane', y=0.55 * abs(tick_jolt))

    # Very subtle internal mechanical tension creak between rigid iron hoops
    _apply_stave_pressure(f, bulge_px=1.6 * torque_frac + 0.6 * max(0.0, tick_jolt), hoop_rattle=0.22 * tick_jolt)

    f.P.add('trolley_hook_tip', r=1.8 * math.sin(TAU * u) + 1.6 * tick_jolt)
    f.P.add('trolley_wheel', r=5.0 * torque_frac)

    # Subtle weighty fuse inertia following each escapement tick
    _apply_fuse_wave(
        f, u * 2.0, amp0=2.8, amp1=5.2, amp2=7.8,
        bias0=2.2 * tick_jolt, bias1=3.2 * tick_jolt, bias2=4.0 * tick_jolt,
        irregular=1.8,
    )
    _apply_spark(f, sr, u, base_s=0.94, freq=5.0, hot=0.06 * torque_frac)

    gl = clamp(0.35 + 0.65 * torque_frac)
    sr['crack_glow'] = (1.0, 0.84, 0.58, 0.08 + 0.14 * gl)
    sr['eye_glow'] = (1.0, 0.90, 0.66, 0.14 + 0.14 * gl)
    sr['ground_shadow'] = (1.0, 1.0, 1.0, 0.88 + 0.02 * abs(tick_jolt))

    f.extra['slot_rgba'] = sr
    return f


def idle_lit(t: float) -> Frame:
    """TERRIFYING UNSTABLE OVERPRESSURE! (1.20s loop, skids rock-solid 0.0000px drift).
    Replaces goofy back-and-forth tilting with taut, menacing, asymmetric pressure-tremor cycles:
    1. Slow ominous pressure build (u=0.00..0.52): oak staves bulge firmly outward against unyielding
       rigid iron hoops while glowing seams intensify bright orange -> blinding white-hot!
    2. Sudden sharp high-pressure metallic shudder (u=0.52..0.74): tight iron hoop tremor + crisp
       upward-curling translucent steam wisps venting cleanly UPWARD from the top lid seams!
    3. Brief tense recoil (u=0.74..1.00): barrel catches its breath before pressure climbs again!
    """
    f = Frame()
    u = (t / 1.20) % 1.0
    sr = _default_sr()

    # Asymmetric slow ominous build -> sharp overpressure spike -> crisp vent drop -> brief tense recoil!
    pressure = pkey(
        u,
        (0.00, 0.14),
        (0.18, 0.34),
        (0.38, 0.72),
        (0.51, 1.00),   # peak overpressure right before lid seam vent!
        (0.57, 1.06),   # sudden high-pressure snap surge!
        (0.69, 0.24),   # crisp steam vent relief drop
        (0.82, 0.02),   # brief tense inward recoil
        (0.92, 0.08),
    )
    # Sharp high-frequency metallic shudder burst strictly during peak pressure & vent (u=0.44..0.72)
    shud_env = bump(u, 0.42, 0.55, 0.74)
    shud = math.sin(TAU * 18.0 * u) * shud_env
    micro_trem = math.sin(TAU * 12.0 * u) * clamp(pressure * 0.65)
    vent_recoil = bump(u, 0.54, 0.62, 0.80)

    # TAUT grounded barrel housing — ZERO goofy side-to-side seesawing!
    f.P.add(
        'barrel_body',
        r=0.95 * pressure + 0.95 * shud - 0.85 * vent_recoil,
        x=0.85 * shud + 0.25 * micro_trem,
        y=1.45 * pressure - 1.35 * vent_recoil,
    )
    # 4-bone weighted oak stave-bulge straining menacingly against rigid iron hoops!
    _apply_stave_pressure(
        f,
        bulge_px=8.8 * pressure,
        hoop_rattle=1.95 * shud + 0.35 * micro_trem,
        top_drop=-0.9 * vent_recoil,
    )

    # Crisp UPWARD-CURLING translucent steam wisps venting cleanly from top lid seams on vent surge!
    steam_a_p = seg(u, 0.51, 0.93) if 0.51 <= u <= 0.93 else 0.0
    steam_b_p = seg(u, 0.56, 0.97) if 0.56 <= u <= 0.97 else 0.0
    _apply_lid_steam(f, sr, steam_a_p, steam_b_p, intensity=0.88)

    # Bottom cogwheel strains slowly under internal torque then chatters sharply against pawl on vent!
    f.P.add('cogwheel', r=14.0 * pressure + 9.0 * shud)
    f.P.add('cogwheel_plane', y=0.75 * shud_env)
    f.P.add('trolley_hook_tip', r=2.5 * pressure + 5.5 * shud)
    f.P.add('trolley_wheel', r=8.0 * pressure + 6.0 * shud)

    # Tight sizzling 3-bone fuse whip + hot compact organic spark jitter (NOT huge cartoon star!)
    _apply_fuse_wave(
        f, u * 2.0, amp0=4.2, amp1=7.8, amp2=11.5,
        bias0=-3.0 * pressure + 4.5 * vent_recoil,
        bias1=3.5 * shud,
        bias2=6.0 * shud,
        irregular=2.6,
    )
    _apply_spark(f, sr, u, base_s=1.08 + 0.14 * shud_env, freq=8.0, hot=clamp(0.55 + 0.45 * pressure))

    # Glowing seams intensify dramatically: deep bright orange -> white-hot incandescent at peak!
    heat = clamp(0.42 + 0.58 * pressure + 0.12 * shud_env)
    white_hot = ease_in(clamp((pressure - 0.55) / 0.50))
    sr['crack_glow'] = (1.0, lerp(0.74, 1.0, heat), lerp(0.32, 0.96, white_hot), heat)
    sr['eye_glow'] = (1.0, lerp(0.84, 0.99, white_hot), lerp(0.46, 0.90, white_hot), clamp(0.46 + 0.54 * pressure))
    sr['eye_lens'] = (1.0, lerp(0.94, 1.0, white_hot), lerp(0.76, 0.96, white_hot), 1.0)
    sr['barrel_body'] = (1.0, lerp(1.0, 0.90, heat * 0.55), lerp(1.0, 0.80, heat * 0.55), 1.0)
    sr['ground_shadow'] = (1.0, 1.0, 1.0, 0.88 + 0.04 * pressure)

    f.extra['slot_rgba'] = sr
    return f


def zipline_slide(t: float) -> Frame:
    """Heavy weighted descent hanging naturally beneath `trolley_hook`! (0.60s loop).
    - Gentle pendulum inertia strictly <= 6.8 deg (NOT a stiff 22 deg tilted statue!).
    - Continuous +360 deg/loop spin on `trolley_wheel` and `cogwheel`.
    - Compact low-flutter skids tucked neatly beneath the heavy oak barrel.
    - Fine golden pulley friction sparks streaming cleanly backward.
    """
    f = Frame()
    u = clamp(t / 0.60, 0.0, 1.0)
    sr = _default_sr()

    # Heavy weighted pendulum inertia strictly in +3.4 .. +6.6 deg (<= 7.0 deg!)
    swing = pkey(
        u,
        (0.00, 4.2),
        (0.28, 6.4),
        (0.56, 3.6),
        (0.82, 5.8),
    )
    hum = math.sin(TAU * 4.0 * u)
    f.P.add('hang_pivot', r=swing + 0.25 * hum, y=0.9 * math.sin(TAU * 2.0 * u))

    f.P.add('trolley_wheel', r=360.0 * u)
    f.P.add('cogwheel', r=360.0 * u)
    f.P.add('trolley_hook_tip', r=-5.0 + 3.0 * math.sin(TAU * 2.0 * u))

    _apply_stave_pressure(f, bulge_px=1.2 * (0.5 + 0.5 * math.sin(TAU * 2.0 * u)), hoop_rattle=0.2 * hum)

    # Skids hang naturally heavy beneath barrel with minimal slipstream trail (NO splayed legs!)
    f.extra['air_skids'] = {
        'kick_front': 3.6 + 1.4 * math.sin(TAU * (u - 0.14)),
        'kick_back':  3.0 + 1.2 * math.sin(TAU * (u - 0.24)),
    }

    # Fuse streams naturally back into the slipstream
    _apply_fuse_wave(f, u * 2.0, amp0=4.5, amp1=8.0, amp2=12.0, bias0=-11.0, bias1=-9.0, bias2=-7.0)
    _apply_spark(f, sr, u, base_s=1.08, freq=6.0, hot=0.58)

    # Fine golden pulley friction slivers streaming cleanly backward from `trolley_hook`
    pa = (u + 0.00) % 1.0
    ea = math.sin(math.pi * pa)
    f.P.add('vfx_slide_spark_a', r=16.0 + 28.0 * pa, x=5.0 + 32.0 * pa, y=3.0 + 10.0 * pa - 13.0 * pa * pa, s=-0.32 + 0.36 * ea)
    sr['slide_spark_a'] = (1.0, 0.95, 0.74, clamp(ea * 1.0))

    pb = (u + 0.50) % 1.0
    eb = math.sin(math.pi * pb)
    f.P.add('vfx_slide_spark_b', r=-12.0 - 32.0 * pb, x=4.0 + 26.0 * pb, y=1.5 - 6.0 * pb - 9.0 * pb * pb, s=-0.36 + 0.34 * eb)
    sr['slide_spark_b'] = (1.0, 0.90, 0.66, clamp(eb * 0.95))

    sr['crack_glow'] = (1.0, 0.86, 0.60, 0.30 + 0.14 * (0.5 + 0.5 * math.sin(TAU * 2.0 * u)))
    sr['eye_glow'] = (1.0, 0.90, 0.68, 0.40)
    sr['ground_shadow'] = (1.0, 1.0, 1.0, 0.0)

    f.extra['slot_rgba'] = sr
    return f


def zipline_land(t: float) -> Frame:
    """WEIGHTY IRON-SKID TOUCHDOWN! (0.52s).
    - Compact initial drop <= 10.5px (<= 12px!), matching `zipline_slide` +5 deg inertia!
    - Heavy iron-skid crunch + tight oak/iron structural absorption (<= 3.5% compression,
      bulge_px <= 3.2px, top_drop <= -1.6px, sdev == 0.0000 — ZERO rubber pancake squash!).
    - Sharp lateral matte-gouache dust burst spraying fast outward along deck y=0!
    """
    f0 = idle_loop(0.0)
    f = Frame()
    sr = _default_sr()
    T_TOUCH = 0.085

    if t < T_TOUCH:
        # Compact drop (10.0px <= 12.0px!) entering from natural +5.0 deg slide inertia!
        p = t / T_TOUCH
        drop_y = 10.0 * (1.0 - p * p)
        tilt = lerp(5.0, 0.8, ease_out(p))
        f.P.add('barrel_body', r=tilt, y=drop_y)
        f.P.add('trolley_wheel', r=78.0 * p)
        f.P.add('cogwheel', r=54.0 * p)
        f.extra['air_skids'] = {'kick_front': 3.5 * (1.0 - p), 'kick_back': 3.0 * (1.0 - p)}
        _apply_fuse_wave(f, p, amp0=4.0, amp1=7.0, amp2=10.5, bias0=-9.0 * (1.0 - p), bias1=-7.0 * (1.0 - p))
        sr['ground_shadow'] = (1.0, 1.0, 1.0, 0.88 * (0.52 + 0.48 * p * p))
        f.P.add('shadow_b', sx=-0.10 * (1.0 - p))
    else:
        # Heavy iron-skid crunch & tight wood/iron absorption (skids rock-solid at y=0!)
        crunch = bump(t, 0.080, 0.155, 0.300)
        reb = bump(t, 0.250, 0.345, 0.485)
        iron_vib = kick_win(t, 0.085, 0.320, freq=18.0, damp=13.5)

        f.P.add(
            'barrel_body',
            r=2.8 * crunch - 0.9 * reb + 0.65 * iron_vib,
            x=-1.8 * crunch + 0.5 * reb,
            y=-3.2 * crunch + 0.8 * reb,
        )
        # Realistic tight oak/iron compression (~3% max flex — ZERO rubber bouncy-ball pancake!)
        _apply_stave_pressure(
            f,
            bulge_px=3.2 * crunch - 0.8 * reb,
            hoop_rattle=1.25 * iron_vib,
            top_drop=-1.6 * crunch + 0.5 * reb,
        )
        # Solid iron brake lock on cogwheel flush against deck
        f.P.add('cogwheel_plane', y=2.6 * crunch)
        f.P.add('cogwheel', r=54.0 * (1.0 - ease_out(seg(t, 0.085, 0.30))) - 10.0 * crunch + 4.5 * iron_vib)
        f.P.add('trolley_wheel', r=78.0 + 18.0 * ease_out(seg(t, 0.085, 0.24)) - 96.0 * ease(seg(t, 0.24, 0.49)))
        f.P.add('trolley_hook_tip', r=7.5 * crunch - 2.5 * reb)

        # Weighty forward fuse dip & crisp elastic follow-through
        whip_fwd = bump(t, 0.085, 0.18, 0.33)
        snap_bk = bump(t, 0.27, 0.37, 0.50)
        f.P.add('fuse_0', r=13.0 * whip_fwd - 5.5 * snap_bk)
        f.P.add('fuse_1', r=18.0 * whip_fwd - 8.5 * snap_bk)
        f.P.add('fuse_2', r=21.0 * whip_fwd - 10.5 * snap_bk)

        # Sharp lateral dust burst spraying fast outward along deck y = 0!
        if 0.085 <= t <= 0.40:
            pd = (t - 0.085) / 0.315
            da = ease_out(min(1.0, pd * 6.5)) * (1.0 - ease(clamp((pd - 0.30) / 0.70)))
            ds_x = 0.66 + 0.96 * ease_out(pd)
            ds_y = 0.42 + 0.54 * math.sin(math.pi * clamp(pd * 0.85))
            f.P.add('vfx_land_dust_l', x=-34.0 * ease_out(pd), y=2.0 * ease_out(pd), sx=ds_x - 1.0, sy=ds_y - 1.0)
            f.P.add('vfx_land_dust_r', x=34.0 * ease_out(pd), y=2.0 * ease_out(pd), sx=ds_x - 1.0, sy=ds_y - 1.0)
            sr['land_dust_l'] = (0.96, 0.94, 0.90, clamp(da * 0.92))
            sr['land_dust_r'] = (0.96, 0.94, 0.90, clamp(da * 0.92))

        f.P.add('shadow_b', sx=0.10 * crunch)
        sr['ground_shadow'] = (1.0, 1.0, 1.0, 0.88 + 0.06 * crunch)

    _apply_spark(f, sr, t * 1.8, base_s=1.06 - 0.12 * seg(t, 0.16, 0.52), freq=5.5, hot=0.35 * (1.0 - seg(t, 0.12, 0.46)))
    impact_glow = bump(t, 0.085, 0.16, 0.38)
    sr['crack_glow'] = (1.0, 0.86, 0.60, lerp(f0.extra['slot_rgba']['crack_glow'][3], 0.52, impact_glow))
    sr['eye_glow'] = (1.0, 0.90, 0.66, lerp(f0.extra['slot_rgba']['eye_glow'][3], 0.50, impact_glow))

    if t >= 0.44:
        wb = ease(seg(t, 0.44, 0.52))
        f.P = blend_poses(f.P, f0.P, wb)
        for sn in ('crack_glow', 'eye_glow', 'ground_shadow', 'fuse_spark_rays', 'fuse_spark_core'):
            c0, c1 = sr[sn], f0.extra['slot_rgba'][sn]
            sr[sn] = tuple(lerp(c0[i], c1[i], wb) for i in range(4))

    f.extra['slot_rgba'] = sr
    return f


def cast(t: float) -> Frame:
    """Ignite Fuse! (0.88s, `ignite` event at 0.34s).
    - Heavy taut rock forward onto front runner tips (skids rock-solid 0.0000px drift!)
    - Ignition spark flashes sequentially down the 3-bone curved fuse coil (`fuse_2 -> fuse_1 -> fuse_0`)
    - Rigid iron hoops rattle crisply (`hoop_top` ahead of `hoop_bot`)
    - Glowing cracks light up top-to-bottom + upward-curling translucent lid steam wisp -> settles hot into `idle_lit(0)`!
    """
    f_start = idle_loop(0.0)
    f_end = idle_lit(0.0)
    f = Frame()
    sr = _default_sr()

    # Taut forward rock onto runner tips -> ignition snap lock -> hot settle
    rock_fwd = bump(t, 0.04, 0.28, 0.52)
    ign_snap = bump(t, 0.30, 0.38, 0.68)
    rattle_top = kick_win(t, 0.32, 0.78, freq=16.5, damp=6.8)
    rattle_bot = kick_win(t, 0.38, 0.82, freq=14.5, damp=7.5)

    # Heavy oak barrel rocks tautly forward onto runner tips (ZERO bouncy squash!)
    f.P.add(
        'barrel_body',
        r=4.6 * rock_fwd - 1.4 * ign_snap + 0.85 * rattle_top,
        x=-2.6 * rock_fwd + 0.8 * ign_snap + 0.45 * rattle_top,
        y=-1.8 * rock_fwd + 1.6 * ign_snap,
    )
    # Top-to-bottom ignition wave: hoop_top rattles first, staves swell firmly into pressurized state!
    _apply_stave_pressure(
        f,
        bulge_px=1.6 * rock_fwd + 7.4 * ign_snap + 1.2 * ease(seg(t, 0.42, 0.84)),
        hoop_rattle=1.65 * rattle_top + 0.75 * rattle_bot,
        top_drop=-1.2 * rock_fwd + 0.8 * ign_snap,
        hoop_top_lead=1.22,
    )

    # Cogwheel winds taut then locks forward +360 deg on ignition!
    f.P.add('cogwheel_plane', y=1.8 * rock_fwd)
    f.P.add('cogwheel', r=-22.0 * bump(t, 0.02, 0.22, 0.33) + 360.0 * ease_out(seg(t, 0.28, 0.74)))
    f.P.add('trolley_hook_tip', r=7.0 * rock_fwd + 5.0 * rattle_top)
    f.P.add('trolley_wheel', r=32.0 * ign_snap)

    # Traveling ignition impulse flashing down 3-bone curved fuse coil (fuse_2 -> fuse_1 -> fuse_0!)
    w2 = bump(t, 0.16, 0.24, 0.36)
    w1 = bump(t, 0.22, 0.30, 0.42)
    w0 = bump(t, 0.28, 0.36, 0.50)
    _apply_fuse_wave(
        f, t * 2.8, amp0=4.5, amp1=8.5, amp2=12.5,
        bias0=-10.0 * w0 + 4.5 * rock_fwd,
        bias1=14.0 * w1 - 6.0 * w0,
        bias2=-16.0 * w2 + 8.0 * w1,
    )
    ign_flare = bump(t, 0.28, 0.36, 0.62)
    _apply_spark(
        f, sr, t * 1.4,
        base_s=0.96 + 0.16 * ease(seg(t, 0.30, 0.74)) + 0.26 * ign_flare,
        freq=8.5, hot=ease(seg(t, 0.22, 0.40)),
    )

    # Fine golden ignition sparks popping near fuse collar right at `ignite` (0.34s)
    if 0.33 <= t <= 0.56:
        ps = (t - 0.33) / 0.23
        es = math.sin(math.pi * ps)
        f.P.add('vfx_slide_spark_a', r=150.0 - 45.0 * ps, x=-36.0 - 22.0 * ps, y=-8.0 + 18.0 * ps - 24.0 * ps * ps, s=-0.18 + 0.28 * es)
        sr['slide_spark_a'] = (1.0, 0.96, 0.78, clamp(es * 1.0))
        f.P.add('vfx_slide_spark_b', r=190.0 + 42.0 * ps, x=-32.0 - 18.0 * ps, y=-12.0 + 12.0 * ps - 20.0 * ps * ps, s=-0.24 + 0.24 * es)
        sr['slide_spark_b'] = (1.0, 0.88, 0.60, clamp(es * 0.92))

    # Upward-curling translucent lid-seam steam wisps vent cleanly right after ignition!
    sa_p = seg(t, 0.36, 0.78) if 0.36 <= t <= 0.78 else 0.0
    sb_p = seg(t, 0.42, 0.84) if 0.42 <= t <= 0.84 else 0.0
    _apply_lid_steam(f, sr, sa_p, sb_p, intensity=0.84)

    # Top-to-bottom glowing crack ignition: eye & top lid flare first (0.32s), cracks surge through barrel (0.36..0.72s)!
    top_lit = clamp(0.18 + 0.78 * bump(t, 0.28, 0.38, 0.76) + 0.36 * ease(seg(t, 0.34, 0.84)))
    crack_lit = clamp(lerp(0.14, 0.56, ease(seg(t, 0.34, 0.82))) + 0.46 * bump(t, 0.34, 0.46, 0.76))
    sr['eye_glow'] = (1.0, 0.92, 0.64, top_lit)
    sr['crack_glow'] = (1.0, lerp(0.80, 1.0, crack_lit), lerp(0.42, 0.84, crack_lit), crack_lit)
    sr['barrel_body'] = (1.0, 1.0 - 0.08 * crack_lit, 1.0 - 0.14 * crack_lit, 1.0)

    if t < 0.05:
        f.P = blend_poses(f_start.P, f.P, ease(t / 0.05))
    elif t > 0.78:
        wb = ease(seg(t, 0.78, 0.88))
        cs = f.P.get('cogwheel')
        f.P = blend_poses(f.P, f_end.P, wb)
        if cs is not None:
            f.P['cogwheel'] = (lerp(cs[0], 360.0, wb), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
        for sn in ('crack_glow', 'eye_glow', 'barrel_body', 'ground_shadow', 'crack_steam_a', 'crack_steam_b'):
            c0, c1 = sr[sn], f_end.extra['slot_rgba'][sn]
            sr[sn] = tuple(lerp(c0[i], c1[i], wb) for i in range(4))

    f.extra['slot_rgba'] = sr
    return f


def attack(t: float) -> Frame:
    """Implosion-to-Gouache Blast Detonation! (0.98s, `hit` event at 0.44s).
    - 0.00..0.26s: Heavy braced lurch forward on deck (compact weighty hop, no goofy leaping).
    - 0.26..0.44s (EXACT 0.18s inward vacuum-cinch anticipation!): staves cinch tight INWARD,
      rigid iron hoops tremble fiercely, glowing cracks flare blinding white-amber, and the 3-bone
      curved fuse burns right down to the iron lid collar!
    - 0.44..0.98s: Layered lineless charcoal/crimson/amber gouache blast clouds (NO clipart yellow
      star!) + 4 tumbling oak staves + bouncing bronze cogwheel + rising pirate skull smoke!
    """
    f = Frame()
    sr = _default_sr()
    T_CINCH = 0.26
    T_BOOM = 0.44

    if t < T_BOOM:
        brace = bump(t, 0.00, 0.10, 0.19)
        lurch = ease_out(seg(t, 0.11, 0.28))
        hop_y = math.sin(math.pi * clamp((t - 0.11) / 0.19)) if 0.11 <= t <= 0.30 else 0.0
        # Dramatic 0.18s inward vacuum-cinch anticipation (0.26..0.44s)!
        cinch = ease_in(seg(t, T_CINCH, T_BOOM))
        trem = math.sin(TAU * 28.0 * t) * cinch

        dx = 3.0 * brace - 18.0 * lurch + 1.1 * trem
        dy = -2.8 * brace + 8.5 * hop_y + 1.4 * cinch
        rot = -3.8 * brace + 6.8 * lurch - 2.2 * cinch + 1.4 * trem
        f.P.add('barrel_body', r=rot, x=dx, y=dy)

        # Staves bulge slightly on brace, then CINCH TIGHT INWARD during 0.18s vacuum anticipation!
        _apply_stave_pressure(
            f,
            bulge_px=3.0 * brace - 6.8 * cinch,
            hoop_rattle=2.5 * trem,
            top_drop=-1.4 * brace + 1.8 * cinch,
        )
        # Brief intense upward lid steam puff right as vacuum cinch initiates
        if 0.18 <= t < T_BOOM:
            _apply_lid_steam(f, sr, seg(t, 0.18, 0.42), seg(t, 0.21, 0.44), intensity=0.78 * (1.0 - 0.65 * cinch))

        if 0.12 <= t <= 0.29:
            f.extra['air_skids'] = {'kick_front': 5.5 * hop_y, 'kick_back': 6.5 * hop_y}
        elif t > 0.29:
            # Skids planted firmly under the barrel at its new forward lurch position (-18px)!
            f.P.add('skid_front', x=-18.0 * lurch)
            f.P.add('skid_back', x=-18.0 * lurch)

        f.P.add('cogwheel', r=-28.0 * brace + 220.0 * lurch + 24.0 * trem)
        f.P.add('trolley_hook_tip', r=9.0 * lurch - 6.0 * cinch)

        # Fuse whips on lurch then BURNS DOWN TO THE COLLAR during 0.18s vacuum cinch!
        _apply_fuse_wave(f, t * 4.0, amp0=6.0 * (1.0 - 0.7 * cinch), amp1=10.5 * (1.0 - 0.7 * cinch), amp2=14.0 * (1.0 - 0.7 * cinch), bias0=-6.0 * lurch)
        _apply_fuse_burn_to_collar(f, cinch)
        _apply_spark(f, sr, t * 2.4, base_s=1.08 + 0.26 * cinch, freq=12.0, hot=1.0)

        # Glowing cracks flare blinding white-amber as vacuum cinch peaks!
        heat = clamp(0.50 + 0.50 * cinch)
        sr['crack_glow'] = (1.0, lerp(0.84, 1.0, cinch), lerp(0.46, 0.98, cinch), heat)
        sr['eye_glow'] = (1.0, lerp(0.90, 1.0, cinch), lerp(0.62, 0.96, cinch), clamp(0.55 + 0.45 * cinch))
        sr['barrel_body'] = (1.0, lerp(1.0, 0.84, cinch), lerp(1.0, 0.66, cinch), 1.0)
        sr['ground_shadow'] = (1.0, 1.0, 1.0, 0.88 * (1.0 - 0.25 * hop_y))
        f.P.add('shadow_b', x=-18.0 * lurch, sx=-0.08 * cinch)
    else:
        _hide_body_keep_cog(sr)
        _apply_explosion(f, sr, t, T_BOOM, dur=0.54, dx_origin=-18.0, dy_origin=4.0, spread=1.08)

    f.extra['slot_rgba'] = sr
    return f


def hurt(t: float) -> Frame:
    """Heavy oak-and-iron impact jolt + tight stave flex + crisp upward lid steam wisp! (0.0000px skid drift)"""
    f0 = idle_loop(0.0)
    f = Frame()
    sr = _default_sr()

    env = bump(t, 0.00, 0.055, 0.39)
    wob = kick_win(t, 0.02, 0.41, freq=13.5, damp=9.0)

    f.P.add(
        'barrel_body',
        r=-6.2 * env + 2.8 * wob,
        x=4.4 * env + 1.4 * wob,
        y=-2.4 * env + 0.7 * abs(wob),
    )
    # Realistic tight structural shock flex (NO rubber ballooning!)
    _apply_stave_pressure(f, bulge_px=4.8 * env - 1.2 * wob, hoop_rattle=2.1 * wob, top_drop=-1.6 * env)
    f.P.add('cogwheel_plane', y=2.0 * env)
    f.P.add('cogwheel', r=-26.0 * env + 12.0 * wob)
    f.P.add('trolley_hook_tip', r=-11.0 * env + 8.0 * wob)
    f.P.add('fuse_0', r=-10.0 * env + 8.5 * wob)
    f.P.add('fuse_1', r=-14.0 * env - 10.0 * wob)
    f.P.add('fuse_2', r=-17.0 * env + 12.0 * wob)

    flare = bump(t, 0.00, 0.055, 0.26)
    _apply_spark(f, sr, t * 2.2, base_s=0.96 + 0.24 * flare, freq=8.5, hot=flare)
    # Subtle upward translucent lid-seam steam wisp on heavy hit (NO horizontal blob!)
    if 0.02 <= t <= 0.30:
        _apply_lid_steam(f, sr, (t - 0.02) / 0.28, 0.0, intensity=0.66)
    sr['crack_glow'] = (1.0, 0.84, 0.48, clamp(0.14 + 0.72 * flare))
    sr['eye_glow'] = (1.0, 0.84, 0.48, clamp(0.18 + 0.68 * flare))
    sr['barrel_body'] = (1.0, 1.0 - 0.12 * flare, 1.0 - 0.18 * flare, 1.0)
    sr['ground_shadow'] = (1.0, 1.0, 1.0, 0.88 + 0.05 * env)

    wb = min(ease(seg(t, 0.0, 0.02)), 1.0 - ease(seg(t, 0.35, 0.42)))
    if wb < 1.0:
        f.P = blend_poses(f0.P, f.P, wb)
        for sn in ('crack_glow', 'eye_glow', 'barrel_body', 'ground_shadow'):
            c0, c1 = f0.extra['slot_rgba'][sn], sr[sn]
            sr[sn] = tuple(lerp(c0[i], c1[i], wb) for i in range(4))

    f.extra['slot_rgba'] = sr
    return f


def die(t: float) -> Frame:
    """Volatile Back-Blast Implosion-to-Gouache Detonation! (1.12s, `explode` event at 0.18s).
    - 0.00..0.18s (EXACT 0.18s inward vacuum-cinch anticipation!): staves cinch tight INWARD,
      rigid iron hoops tremble, glowing cracks flare blinding white-amber, fuse burns right to collar!
    - 0.18..1.12s: Layered charcoal/crimson/amber lineless gouache explosion (NO clipart yellow star!)
      + 4 tumbling oak staves + bouncing 9-tooth bronze cogwheel + rising pirate skull smoke
      dissipating cleanly to strict alpha == 0.0000 at t=1.12s!
    """
    f = Frame()
    sr = _default_sr()
    T_EXP = 0.18

    if t < T_EXP:
        p = t / T_EXP
        cinch = ease_in(p)
        trem = math.sin(TAU * 30.0 * t)
        f.P.add(
            'barrel_body',
            r=-3.6 * p + 2.4 * trem * p,
            x=1.6 * trem * p,
            y=-1.4 * p + 2.0 * cinch,
        )
        # Dramatic inward vacuum-cinch anticipation before detonation!
        _apply_stave_pressure(f, bulge_px=-7.2 * cinch, hoop_rattle=2.8 * trem * (0.35 + 0.65 * p), top_drop=1.8 * cinch)
        _apply_lid_steam(f, sr, p * 0.55, p * 0.62, intensity=0.72 * (1.0 - 0.5 * cinch))
        f.P.add('cogwheel', r=32.0 * trem * p)
        _apply_fuse_burn_to_collar(f, cinch)
        _apply_spark(f, sr, t * 3.5, base_s=1.08 + 0.28 * cinch, freq=13.0, hot=1.0)
        sr['crack_glow'] = (1.0, lerp(0.88, 1.0, cinch), lerp(0.52, 0.98, cinch), clamp(0.62 + 0.38 * cinch))
        sr['eye_glow'] = (1.0, 0.97, 0.88, 1.0)
        sr['barrel_body'] = (1.0, lerp(1.0, 0.82, cinch), lerp(1.0, 0.62, cinch), 1.0)
        f.P.add('shadow_b', sx=-0.08 * cinch)
    else:
        _hide_body_keep_cog(sr)
        _apply_explosion(f, sr, t, T_EXP, dur=0.92, dx_origin=0.0, dy_origin=4.0, spread=1.12)

    f.extra['slot_rgba'] = sr
    return f


def power_up(t: float) -> Frame:
    """Pressurized stave surge + cogwheel +360 deg ratchet rev + upward lid steam! (0.0000px skid drift)"""
    f0 = idle_loop(0.0)
    f = Frame()
    sr = _default_sr()

    surge = bump(t, 0.06, 0.36, 0.72)
    f.P.add('barrel_body', r=2.6 * surge, y=-1.8 * bump(t, 0.04, 0.20, 0.36) + 2.2 * bump(t, 0.26, 0.40, 0.68))
    _apply_stave_pressure(f, bulge_px=7.8 * surge, hoop_rattle=1.1 * math.sin(TAU * 14.0 * t) * surge)
    if 0.24 <= t <= 0.68:
        ps = (t - 0.24) / 0.44
        _apply_lid_steam(f, sr, ps, clamp(ps * 1.12 - 0.10), intensity=0.80)
    f.P.add('cogwheel', r=360.0 * ease(seg(t, 0.08, 0.68)))
    _apply_fuse_wave(f, t * 2.6, amp0=5.5, amp1=9.5, amp2=13.5)
    _apply_spark(f, sr, t * 1.8, base_s=0.96 + 0.22 * surge, freq=8.0, hot=surge)
    sr['crack_glow'] = (1.0, 0.90, 0.62, clamp(0.14 + 0.78 * surge))
    sr['eye_glow'] = (1.0, 0.92, 0.68, clamp(0.18 + 0.68 * surge))
    if t >= 0.759:
        f.P['cogwheel'] = (360.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    if t < 0.05:
        f.P = blend_poses(f0.P, f.P, ease(t / 0.05))
    f.extra['slot_rgba'] = sr
    return f


def summon(t: float) -> Frame:
    """Crisp drop-in compatibility clip."""
    return zipline_land(min(0.52, t * (0.52 / 0.56)))


def revive(t: float) -> Frame:
    """Clean fade-in & weighty settle restore to idle_loop(0) (zero rubber squash)."""
    f0 = idle_loop(0.0)
    f = Frame()
    sr = _default_sr()

    u = ease_out(seg(t, 0.0, 0.58))
    a = ease(seg(t, 0.0, 0.36))
    sq = bump(t, 0.44, 0.55, 0.74)
    f.P.add('barrel_body', y=16.0 * (1.0 - u) - 2.6 * sq)
    _apply_stave_pressure(f, bulge_px=3.0 * sq, top_drop=-1.4 * sq)
    f.P.add('cogwheel', r=180.0 * (1.0 - u))
    for sn in rigdef.BODY_SLOTS:
        sr[sn] = (1.0, 1.0, 1.0, a)
    sr['crack_glow'] = (1.0, 0.88, 0.66, clamp(f0.extra['slot_rgba']['crack_glow'][3] * a + 0.32 * sq))
    sr['eye_glow'] = (1.0, 0.92, 0.70, f0.extra['slot_rgba']['eye_glow'][3] * a)
    sr['ground_shadow'] = (1.0, 1.0, 1.0, f0.extra['slot_rgba']['ground_shadow'][3] * a)
    if t >= 0.68:
        f.P = blend_poses(f.P, f0.P, ease(seg(t, 0.68, 0.78)))
    f.extra['slot_rgba'] = sr
    return f


FUNCS = {
    'idle_loop':     idle_loop,
    'idle_lit':      idle_lit,
    'zipline_slide': zipline_slide,
    'zipline_land':  zipline_land,
    'cast':          cast,
    'attack':        attack,
    'hurt':          hurt,
    'die':           die,
    'power_up':      power_up,
    'summon':        summon,
    'revive':        revive,
}
