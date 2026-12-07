"""V3 Master-Craft Great Silk Moth: regal anchored 3-plane wing flight, dual-beat casting,
and bespoke maternal cocoon-clutching falling-tapestry glide + sequential velvet-curtain fold death."""
import math
from rigutil import Frame, TAU, key, bump, hold, seg, ease, kick

ANIMS = {
    'idle_loop': (6.0, True),
    'attack': (1.35, False),
    'cast': (1.55, False),
    'flutter': (1.5, False),
    'hurt': (.68, False),
    'die': (1.75, False),
    'revive': (1.6, False),
    'summon': (1.5, False),
    'power_up': (1.35, False),
}
EVENTS = {
    'attack': [('swoop_contact', .48)],
    'cast': [('silk_release', .62), ('second_silk_release', .78)],
    'flutter': [('wing_hit', .42), ('wing_hit', .67)],
    'die': [('land', 1.32)],
}
COLD_START = tuple(name for name in ANIMS if name != 'idle_loop')

SHROUD_TINT = (0.70, 0.69, 0.76, 1.0)


def _lerp_tint(w, target=SHROUD_TINT):
    return tuple(1.0 + (c - 1.0) * w for c in target)


def frame(t, clip):
    f = Frame()
    if clip == 'idle_loop':
        # Periodic warmup (warm=2 in rigkit) guarantees exact closed steady-state springs.
        f.extra['spring_mix'] = 1.0
    elif clip == 'die':
        # Fades cleanly to 0 before 1.66s so die(1.75) == revive(0.0) identically!
        f.extra['spring_mix'] = hold(t, 0.0, 0.05, 1.36, 1.64)
    else:
        duration = ANIMS[clip][0]
        f.extra['spring_mix'] = hold(t, 0.0, 0.08, duration - 0.18, duration)
    return f


def flap_cycle(t, period=1.2, delay=0.0):
    """Heavy matriarch asymmetric beat: stately upstroke, powerful downstroke, long glide.

    Positive = wings raised tall overhead; negative = wings swept deep/wide.
    """
    q = ((t - delay) % period) / period
    return key(
        q,
        (0.00, -0.08),
        (0.24,  0.46),
        (0.46,  1.05),
        (0.52,  0.98),
        (0.70, -1.00),
        (0.79, -0.74),
        (0.91, -0.28),
        (1.00, -0.08),
    )


def lift_cycle(t, period=1.2, delay=0.0):
    """Serene vertical buoyancy rising right after each power downstroke."""
    q = ((t - delay) % period) / period
    return key(
        q,
        (0.00,  0.20),
        (0.25, -0.50),
        (0.50, -1.00),
        (0.67,  0.12),
        (0.81,  1.00),
        (0.93,  0.58),
        (1.00,  0.20),
    )


def wings(f, near_up, far_up=None, hind_up=None,
          near_mid=None, near_tip=None,
          far_mid=None, far_tip=None,
          hind_mid=None, hind_tip=None, cup=0.0):
    """Three independently timed wing planes driven by multi-joint rotation (|sy-1| <= 0.06, |sx-1| <= 0.075)."""
    far_up = near_up if far_up is None else far_up
    hind_up = near_up if hind_up is None else hind_up
    near_mid = near_up if near_mid is None else near_mid
    near_tip = near_mid if near_tip is None else near_tip
    far_mid = far_up if far_mid is None else far_mid
    far_tip = far_mid if far_mid is None else far_tip
    hind_mid = hind_up if hind_mid is None else hind_mid
    hind_tip = hind_mid if hind_mid is None else hind_tip

    f.P.add('wing_far', r=-19.8 * far_up, sx=-0.048 * far_up, sy=0.015 * far_up)
    f.P.add('wing_far_mid', r=-8.6 * far_mid, sy=-0.020 * cup)
    f.P.add('wing_far_tip', r=-12.8 * far_tip, sy=-0.025 * cup)

    f.P.add('wing_near', r=18.8 * near_up, sx=-0.052 * near_up, sy=0.018 * near_up)
    f.P.add('wing_near_mid', r=8.8 * near_mid, sy=-0.020 * cup)
    f.P.add('wing_near_tip', r=13.2 * near_tip, sy=-0.025 * cup)

    f.P.add('wing_hind', r=13.5 * hind_up, sx=-0.040 * hind_up, sy=0.012 * hind_up)
    f.P.add('wing_hind_mid', r=6.8 * hind_mid, sy=-0.014 * cup)
    f.P.add('wing_hind_tip', r=9.8 * hind_tip, sy=-0.018 * cup)


def feelers(f, drive, mid_lag=None, tip_lag=None, far_bias=0.0):
    """Positive drive sweeps antennae back (-r, CW) in forward flight slipstream."""
    mid_lag = drive if mid_lag is None else mid_lag
    tip_lag = mid_lag if tip_lag is None else tip_lag
    f.P.add('antenna_near', r=-5.4 * drive)
    f.P.add('antenna_near_mid', r=-3.0 * mid_lag)
    f.P.add('antenna_near_tip', r=-3.8 * tip_lag)
    f.P.add('antenna_far', r=-4.2 * drive + far_bias)
    f.P.add('antenna_far_mid', r=-2.5 * mid_lag)
    f.P.add('antenna_far_tip', r=-3.0 * tip_lag)


def abdomen(f, drive, mid_lag=None, tip_lag=None, breathing=0.0):
    """Positive drive arches abdomen up-right (+r, CCW); negative curls forward-taut."""
    mid_lag = drive if mid_lag is None else mid_lag
    tip_lag = mid_lag if tip_lag is None else tip_lag
    f.P.add('abdomen', r=7.2 * drive, sx=0.024 * breathing, sy=-0.018 * breathing)
    f.P.add('abdomen_mid', r=4.2 * mid_lag)
    f.P.add('abdomen_tip', r=3.2 * tip_lag)


def pendants(f, drive, mid_lag=None, tip_lag=None, near_offset=0.0):
    """Positive drive streams cocoons & tail rightward (+r, trailing behind left flight)."""
    mid_lag = drive if mid_lag is None else mid_lag
    tip_lag = mid_lag if tip_lag is None else tip_lag
    f.P.add('silk_a', r=12.0 * drive)
    f.P.add('silk_a_mid', r=5.4 * mid_lag)
    f.P.add('silk_a_tip', r=6.4 * tip_lag)
    f.P.add('silk_b', r=11.2 * (drive + near_offset))
    f.P.add('silk_b_mid', r=5.8 * (mid_lag + near_offset * 0.6))
    f.P.add('silk_b_tip', r=7.0 * (tip_lag + near_offset * 0.6))
    f.P.add('tail', r=9.5 * drive)
    f.P.add('tail_mid', r=6.2 * mid_lag)
    f.P.add('tail_tip', r=7.8 * tip_lag)


def idle(t):
    f = frame(t, 'idle_loop')
    # 5 stately heavy beats over 6.00s (period=1.20s, 1.5x slower & grander than Silk Moth).
    p = 1.2
    amp = 1.0 + 0.09 * math.sin(TAU * t / 6.0) + 0.045 * math.sin(TAU * t / 3.0 - 0.6)
    nu = flap_cycle(t, p, 0.000) * amp
    fu = flap_cycle(t, p, 0.056) * amp
    hu = flap_cycle(t, p, 0.132) * amp
    nm = flap_cycle(t, p, 0.088) * amp
    nt = flap_cycle(t, p, 0.162) * amp
    fm = flap_cycle(t, p, 0.140) * amp
    ft = flap_cycle(t, p, 0.214) * amp
    hm = flap_cycle(t, p, 0.210) * amp
    ht = flap_cycle(t, p, 0.284) * amp
    cup = 0.50 * max(0.0, nm - nu) - 0.18 * max(0.0, nu - nm)
    wings(f, nu, fu, hu, nm, nt, fm, ft, hm, ht, cup=cup)

    # Poised regal buoyancy (tight horizontal sway dx ~25px, zero thorax scale).
    lift = lift_cycle(t, p, 0.0)
    slow_y = math.sin(TAU * t / 6.0 - 0.4)
    sway_x = 11.0 * math.sin(TAU * t / 6.0 - 0.7) + 3.4 * math.sin(TAU * t / 3.0 + 0.4)
    pitch = 2.6 * (nu - nm) + 1.5 * math.sin(TAU * t / 6.0 + 0.5)
    f.P.add('thorax', x=sway_x, y=18.5 * lift + 9.5 * slow_y, r=pitch)

    breath = math.sin(TAU * t / 3.0 - 0.6)
    f.P.add('neck', r=-0.38 * pitch, sx=0.012 * breath, sy=0.018 * breath)
    abdomen(f,
            0.44 * lift_cycle(t, p, 0.13) + 0.26 * math.sin(TAU * t / 3.0 - 0.8),
            0.50 * lift_cycle(t, p, 0.23) + 0.30 * math.sin(TAU * t / 3.0 - 1.2),
            0.55 * lift_cycle(t, p, 0.33) + 0.34 * math.sin(TAU * t / 3.0 - 1.6),
            breathing=breath)

    # Regal head tilt: tender gaze down inspecting cocoons around 2.5s, proud lift around 4.8s.
    inspect = bump(t, 1.85, 2.55, 3.30)
    proud = bump(t, 4.10, 4.80, 5.55)
    f.P.add('head', r=-0.48 * pitch + 4.4 * inspect - 2.8 * proud + 1.4 * math.sin(TAU * t / 6.0 - 0.3))

    feelers(f,
            0.54 * math.sin(TAU * t / 3.0 - 0.2) + 0.30 * lift - 0.26 * inspect,
            0.56 * math.sin(TAU * t / 3.0 - 0.65) + 0.32 * lift_cycle(t, p, 0.11),
            0.58 * math.sin(TAU * t / 3.0 - 1.10) + 0.34 * lift_cycle(t, p, 0.21),
            far_bias=1.6 * math.sin(TAU * t / 6.0 - 0.8))

    # Articulated legs softly cradling & inspecting dangling silk cocoons (keeping bridge_silk harmonious).
    inspect_far = bump(t, 2.08, 2.74, 3.45)
    leg_bob = lift_cycle(t, p, 0.12)
    f.P.add('leg_near', r=-4.8 * inspect + 2.0 * leg_bob)
    f.P.add('leg_near_mid', r=3.6 * inspect - 1.2 * leg_bob)
    f.P.add('leg_near_tip', r=5.8 * inspect)
    f.P.add('leg_far', r=-3.4 * inspect_far + 1.6 * leg_bob)
    f.P.add('leg_far_mid', r=2.6 * inspect_far - 1.0 * leg_bob)
    f.P.add('leg_far_tip', r=4.0 * inspect_far)

    # Lush traveling wave across silk_a, silk_b, and tail (layered with live CHAINS springs).
    p_base = 0.48 * math.sin(TAU * t / 6.0 - 0.3) + 0.35 * lift_cycle(t, p, 0.11)
    p_mid = 0.54 * math.sin(TAU * t / 6.0 - 0.9) + 0.42 * lift_cycle(t, p, 0.22)
    p_tip = 0.60 * math.sin(TAU * t / 6.0 - 1.5) + 0.48 * lift_cycle(t, p, 0.34)
    pendants(f, p_base, p_mid, p_tip, near_offset=0.14 * math.sin(TAU * t / 3.0 + 0.4))

    # Serene matriarch blink (far leads slightly).
    f.P.add('eye_far', sy=-0.44 * bump(t, 3.22, 3.35, 3.55))
    f.P.add('eye_near', sy=-0.48 * bump(t, 3.25, 3.38, 3.59))
    return f


def attack(t):
    f = frame(t, 'attack')
    # V3 commanding anchored matriarch strike (thorax dx ~100px <= 110px, down from 249px!).
    # Towering bank -> sweeping 3-plane velvet downstroke @ 0.48s -> weighted climb & brake.
    tx = key(t, (0.00, 0), (0.14, 19), (0.27, 29), (0.37, -24),
             (0.48, -69), (0.58, -64), (0.81, -26), (1.07, 10), (1.35, 0))
    ty = key(t, (0.00, 0), (0.15, 22), (0.27, 34), (0.39, -6),
             (0.48, -28), (0.57, -30), (0.84, 12), (1.04, 18), (1.35, 0))
    tr = key(t, (0.00, 0), (0.24, -11.4), (0.31, -9.2), (0.48, 13.4),
             (0.58, 12.2), (0.86, -5.8), (1.12, 1.6), (1.35, 0))
    settle = 1.8 * kick(t, 0.48, 10.8, 13.0) * (1.0 - ease(seg(t, 0.58, 0.68)))
    f.P.add('thorax', x=tx + settle, y=ty, r=tr)

    wind = hold(t, 0.0, 0.22, 0.28, 0.44)
    thrust = key(t, (0.00, 0), (0.27, 0), (0.48, 1.0), (0.58, 0.90), (0.88, -0.15), (1.35, 0))
    follow = bump(t, 0.32, 0.60, 1.18)

    def w_atk(tt):
        return key(tt, (0.00, 0.0), (0.24, 1.24), (0.31, 1.14), (0.48, -1.24),
                   (0.59, -1.04), (0.85, 0.86), (1.09, -0.44), (1.26, 0.06), (1.35, 0.0))

    fade = 1.0 - ease(seg(t, 1.22, 1.35))
    nu = w_atk(t)
    fu = w_atk(max(0.0, t - 0.046)) * fade
    hu = w_atk(max(0.0, t - 0.118)) * fade
    nm = w_atk(max(0.0, t - 0.084)) * fade
    nt = w_atk(max(0.0, t - 0.148)) * fade
    fm = w_atk(max(0.0, t - 0.122)) * fade
    ft = w_atk(max(0.0, t - 0.184)) * fade
    hm = w_atk(max(0.0, t - 0.182)) * fade
    ht = w_atk(max(0.0, t - 0.244)) * fade
    wings(f, nu, fu, hu, nm, nt, fm, ft, hm, ht, cup=0.92 * bump(t, 0.30, 0.46, 0.68))

    f.P.add('neck', r=2.8 * wind - 2.0 * thrust, sy=0.026 * wind - 0.032 * thrust)
    f.P.add('head', r=5.8 * wind + 4.4 * thrust - 2.8 * bump(t, 0.72, 0.92, 1.24), x=-7 * thrust)
    abdomen(f, -1.02 * wind + 1.32 * thrust, -0.78 * wind + 1.24 * follow,
            -0.58 * wind + 1.18 * bump(t, 0.38, 0.66, 1.24), breathing=0.75 * wind)
    feelers(f, -0.82 * wind + 1.44 * thrust, -0.64 * wind + 1.34 * follow,
            -0.48 * wind + 1.28 * bump(t, 0.38, 0.68, 1.22), far_bias=1.5 * wind)

    # Forward reach on bank, protective cocoon sweep-tuck through strike!
    f.P.add('leg_far', r=-6.2 * wind + 8.6 * thrust)
    f.P.add('leg_far_mid', r=4.0 * wind - 5.2 * thrust)
    f.P.add('leg_far_tip', r=5.0 * wind - 6.4 * thrust)
    f.P.add('leg_near', r=-6.8 * wind + 9.2 * thrust)
    f.P.add('leg_near_mid', r=4.4 * wind - 5.6 * thrust)
    f.P.add('leg_near_tip', r=5.4 * wind - 6.8 * thrust)

    # Cocoons & flowing tail stream massively rightward (+r) behind the strike!
    p_dr = key(t, (0.00, 0), (0.25, -0.66), (0.35, 0.18), (0.52, 1.48),
               (0.66, 1.18), (0.98, -0.44), (1.30, 0))
    p_md = key(max(0.0, t - 0.065), (0.00, 0), (0.24, -0.52), (0.54, 1.52),
               (0.70, 1.20), (1.02, -0.48), (1.30, 0)) * fade
    p_tp = key(max(0.0, t - 0.130), (0.00, 0), (0.22, -0.42), (0.56, 1.55),
               (0.73, 1.18), (1.06, -0.50), (1.30, 0)) * fade
    pendants(f, p_dr, p_md, p_tp, near_offset=0.10 * follow)

    f.P.add('eye_near', sy=-0.28 * bump(t, 0.26, 0.46, 0.64))
    f.P.add('eye_far', sy=-0.24 * bump(t, 0.26, 0.46, 0.64))
    return f


def cast(t):
    f = frame(t, 'cast')
    # V3 unmistakable TWO-BEAT matriarch silk weave (thorax dx ~40px <= 46px!):
    # far cocoon strand @ 0.62s, wider near cocoon + hind train @ 0.78s!
    gather = key(t, (0.00, 0), (0.24, 0.86), (0.44, 1.02), (0.57, 0.46), (0.76, 0.0), (1.55, 0))
    rel_1 = bump(t, 0.47, 0.62, 0.86)   # Far cocoon release @ 0.62s
    rel_2 = bump(t, 0.64, 0.78, 1.12)   # Wider near cocoon release @ 0.78s
    recoil = bump(t, 0.84, 1.06, 1.44)
    follow = bump(t, 0.60, 0.90, 1.42)
    weave_pulse = math.sin(TAU * t * 3.2) * hold(t, 0.12, 0.26, 0.42, 0.54)

    f.P.add('thorax',
            x=18 * gather - 14 * rel_1 - 21 * rel_2 + 13 * recoil,
            y=36 * gather + 12 * rel_1 + 22 * rel_2 - 8 * recoil,
            r=-8.8 * gather + 5.2 * rel_1 + 8.4 * rel_2 - 4.2 * recoil)
    f.P.add('neck', r=2.6 * gather - 1.8 * rel_2, sx=0.020 * gather, sy=0.028 * gather)
    f.P.add('head', r=4.0 * gather + 4.2 * rel_1 + 3.2 * rel_2 - 2.4 * recoil)

    # Rhythmic alternating 3-plane wing flare: wing_far snaps @ 0.62s and rebounds while wing_near+hind sweep wide @ 0.78s!
    fu = (key(t, (0.00, 0), (0.28, 1.02), (0.45, 1.14), (0.62, -1.04),
              (0.76,  0.34), (0.94, -0.52), (1.16, 0.44), (1.38, -0.10), (1.55, 0))
          + 0.14 * weave_pulse)
    nu = (key(t, (0.00, 0), (0.28, 0.98), (0.46, 1.10), (0.60, 0.56),
              (0.67, 0.88), (0.78, -1.26), (0.94, -0.84), (1.18, 0.44), (1.40, -0.08), (1.55, 0))
          - 0.14 * weave_pulse)
    hu = key(t, (0.00, 0), (0.32, 0.84), (0.50, 0.94), (0.66, -0.44),
             (0.84, -1.14), (1.16, 0.40), (1.42, -0.06), (1.55, 0))
    fade = 1.0 - ease(seg(t, 1.42, 1.55))
    fm = key(max(0.0, t - 0.085), (0.00, 0), (0.28, 0.96), (0.45, 1.08), (0.62, -0.98),
             (0.76,  0.28), (0.94, -0.48), (1.16, 0.38), (1.55, 0)) * fade
    nm = key(max(0.0, t - 0.085), (0.00, 0), (0.28, 0.92), (0.46, 1.04), (0.67, 0.78),
             (0.78, -1.20), (1.18, 0.38), (1.55, 0)) * fade
    hm = key(max(0.0, t - 0.095), (0.00, 0), (0.32, 0.78), (0.66, -0.40),
             (0.84, -1.08), (1.16, 0.34), (1.55, 0)) * fade
    wings(f, nu, fu, hu, nm, nm * 1.14, fm, fm * 1.14, hm, hm * 1.14,
          cup=0.68 * (0.7 * rel_1 + rel_2))

    abdomen(f, -1.08 * gather + 0.65 * rel_1 + 1.02 * rel_2,
            -0.86 * gather + 0.98 * follow, -0.66 * gather + 1.04 * follow,
            breathing=1.20 * gather - 0.48 * rel_2)
    feelers(f, -0.90 * gather + 0.75 * rel_1 + 1.06 * rel_2,
            -0.66 * gather + 1.00 * follow, -0.48 * gather + 1.08 * follow,
            far_bias=-1.6 * gather + 2.2 * rel_1)

    # Cradle cocoons up-in, then flick leg_far @ 0.62s and leg_near @ 0.78s (keep bridge_silk smooth!).
    for name, rel, co in [('leg_far', rel_1, 0.36 * rel_2), ('leg_near', rel_2, 0.32 * rel_1)]:
        act = rel + co
        f.P.add(name, r=-7.8 * gather + 11.0 * act)
        f.P.add(name + '_mid', r=5.2 * gather - 6.8 * act)
        f.P.add(name + '_tip', r=8.6 * gather - 10.6 * act)

    r1_wave = kick(t, 0.62, 2.2, 3.2) * (1.0 - ease(seg(t, 1.30, 1.55)))
    r2_wave = kick(t, 0.78, 2.1, 3.0) * (1.0 - ease(seg(t, 1.32, 1.55)))
    for name, rel, wv in [('silk_a', rel_1, r1_wave), ('silk_b', rel_2, r2_wave)]:
        f.P.add(name, r=-10.0 * gather + 16.0 * rel + 9.0 * wv, sy=-0.045 * gather + 0.025 * rel)
        f.P.add(name + '_mid', r=-6.0 * gather + 8.8 * rel + 7.8 * wv)
        f.P.add(name + '_tip', r=-5.4 * gather + 10.5 * rel + 9.0 * wv)

    f.P.add('tail', r=-6.8 * gather + 9.8 * follow)
    f.P.add('tail_mid', r=-5.0 * gather + 8.0 * follow)
    f.P.add('tail_tip', r=-4.4 * gather + 9.5 * follow)

    f.P.add('eye_near', sy=-0.28 * bump(t, 0.12, 0.30, 0.50) - 0.18 * bump(t, 0.58, 0.74, 0.94))
    f.P.add('eye_far', sy=-0.24 * bump(t, 0.12, 0.30, 0.50) - 0.16 * bump(t, 0.58, 0.74, 0.94))
    return f


def flutter(t):
    f = frame(t, 'flutter')
    # V3 thunderous anchored dual-gust 3-plane beats @ 0.42s & 0.67s (thorax dx ~54px <= 60px, down from 154px!).
    tx = key(t, (0.00, 0), (0.24, 17), (0.42, -28), (0.55, -5),
             (0.67, -36), (0.80, -24), (1.08, 10), (1.34, -2), (1.50, 0))
    ty = key(t, (0.00, 0), (0.24, 30), (0.40, -10), (0.47, 14),
             (0.55, 28), (0.65, -16), (0.75, 22), (1.08, 10), (1.50, 0))
    tr = key(t, (0.00, 0), (0.24, -9.2), (0.42, 8.2), (0.55, -7.2),
             (0.67, 11.4), (0.82, 6.4), (1.10, -3.8), (1.50, 0))
    f.P.add('thorax', x=tx, y=ty, r=tr)

    hit_a = bump(t, 0.28, 0.42, 0.56)
    hit_b = bump(t, 0.55, 0.67, 0.92)
    fol_a = bump(t, 0.35, 0.50, 0.74)
    fol_b = bump(t, 0.62, 0.82, 1.28)
    drive = hit_a + 1.16 * hit_b
    follow = 0.68 * fol_a + 0.94 * fol_b

    def w_flut(tt):
        return key(tt, (0.00, 0.0), (0.25, 1.26), (0.42, -1.22),
                   (0.55, 1.18), (0.67, -1.30), (0.82, -0.78),
                   (1.06, 0.54), (1.30, -0.15), (1.50, 0.0))

    fade = 1.0 - ease(seg(t, 1.36, 1.50))
    nu = w_flut(t)
    fu = w_flut(max(0.0, t - 0.040)) * fade
    hu = w_flut(max(0.0, t - 0.105)) * fade
    nm = w_flut(max(0.0, t - 0.078)) * fade
    nt = w_flut(max(0.0, t - 0.138)) * fade
    fm = w_flut(max(0.0, t - 0.114)) * fade
    ft = w_flut(max(0.0, t - 0.174)) * fade
    hm = w_flut(max(0.0, t - 0.170)) * fade
    ht = w_flut(max(0.0, t - 0.230)) * fade
    wings(f, nu, fu, hu, nm, nt, fm, ft, hm, ht, cup=0.82 * min(1.2, drive))

    f.P.add('neck', sy=0.022 * bump(t, 0, 0.24, 0.38) - 0.028 * min(1.2, drive))
    f.P.add('head', r=3.6 * hit_a + 4.8 * hit_b - 3.0 * bump(t, 0.45, 0.55, 0.64))
    abdomen(f, -0.68 * bump(t, 0, 0.24, 0.38) + 0.98 * drive, 1.05 * follow, 1.18 * follow)
    feelers(f, -0.62 * bump(t, 0, 0.24, 0.38) + 1.08 * drive, 1.15 * follow, 1.25 * follow)

    f.P.add('leg_far', r=6.2 * hit_a + 7.6 * hit_b)
    f.P.add('leg_far_mid', r=-3.6 * hit_a - 4.4 * hit_b)
    f.P.add('leg_near', r=5.8 * hit_a + 8.4 * hit_b)
    f.P.add('leg_near_mid', r=-3.4 * hit_a - 4.8 * hit_b)

    recoil_sw = -0.40 * bump(t, 0.92, 1.14, 1.44)
    pendants(f, 1.08 * drive + recoil_sw, 1.22 * follow + recoil_sw, 1.32 * follow + recoil_sw,
             near_offset=0.12 * hit_b)
    f.P.add('eye_near', sy=-0.24 * bump(t, 0.34, 0.56, 0.78))
    return f


def hurt(t):
    f = frame(t, 'hurt')
    # V3 weightful knockback stagger + asymmetric 3-plane wing jolt (thorax dx ~39px <= 44px!).
    recoil = key(t, (0.00, 0), (0.08, 1.0), (0.17, 0.72), (0.34, -0.22), (0.50, 0.06), (0.68, 0))
    follow = bump(t, 0.05, 0.21, 0.62)
    f.P.add('thorax', x=32 * recoil, y=-14 * recoil + 9 * bump(t, 0.28, 0.44, 0.64), r=-11.6 * recoil)
    f.P.add('neck', r=-3.0 * recoil, sy=-0.022 * follow)
    f.P.add('head', r=-7.4 * recoil)

    nu = key(t, (0.00, 0), (0.09, 0.96), (0.28, -0.74), (0.48, 0.28), (0.68, 0))
    fu = key(t, (0.00, 0), (0.10, -0.60), (0.30, 0.62), (0.49, -0.24), (0.68, 0))
    hu = key(t, (0.00, 0), (0.14, 0.82), (0.34, -0.62), (0.53, 0.22), (0.68, 0))
    wings(f, nu, fu, hu, nu * 1.12, nu * 1.22, fu * 1.12, fu * 1.22, hu * 1.12, hu * 1.22)

    abdomen(f, -0.92 * recoil, -0.96 * follow, -1.02 * follow)
    feelers(f, -1.24 * recoil, -1.08 * follow, -1.14 * follow)
    # Protective micro-clutch inward on impact
    f.P.add('leg_far', r=5.8 * follow)
    f.P.add('leg_far_mid', r=4.2 * follow)
    f.P.add('leg_near', r=4.6 * follow)
    f.P.add('leg_near_mid', r=-3.5 * follow)
    pendants(f, -1.18 * recoil, -1.08 * follow, -1.14 * follow)

    blink = bump(t, 0.01, 0.095, 0.38)
    f.P.add('eye_near', sy=-0.48 * blink)
    f.P.add('eye_far', sy=-0.44 * blink)
    return f


# Exact final resting parameters shared by die(1.75s) and revive(0.00s)
_REST = dict(
    ty=-178.0,
    tr=8.2,           # Dignified settled matriarch bow on floor (|r| <= 12 deg!)
    neck_r=1.8, neck_sy=-0.025,
    head_r=3.4,
    # Protective cocoon-clutching legs curled gently inward around silk_a & silk_b!
    leg_far=(11.0, 9.0, 7.0),       # root (+r right/inward), mid (+r curls under), tip (+r hugs cocoon)
    leg_near=(8.5, -7.0, -8.5),     # root (+r under thorax), mid/tip (-r cup inward toward center!)
    abdomen=(7.5, 4.8, 3.6),
    # Feathery antennae laid softly forward-down (respecting body Gaussian blend to thorax!)
    ant_far=(4.6, 2.6, 2.0),
    ant_near=(3.6, 1.8, 1.3),
    # 3 layered wing planes folded like heavy velvet stage curtains (|sy-1| <= 0.06!)
    wf=(30.0, 13.5, 16.5), wf_sx=0.02, wf_sy=-0.055,
    wh=(-21.5, -11.0, -13.5), wh_sx=0.01, wh_sy=-0.050,
    wn=(-34.5, -15.0, -18.5), wn_sx=0.02, wn_sy=-0.060,
    # Cradled cocoons resting softly on y=0 (compensated for inherited leg_far +27 / leg_near -7!)
    silk_a=(4.0, 11.5, 10.0), silk_a_sy=-0.05,
    silk_b=(24.0, 12.5, 10.5), silk_b_sy=-0.05,
    tail=(-7.0, -5.5, -5.0), tail_sy=-0.04,
    eye_far_sy=-0.48,
    eye_near_sy=-0.52,
)


def die(t):
    """Bespoke V3 death (1.75s, land@1.32s): 华幔缓坠 + 护茧蜷翼
    Distinct from silk_moth's frantic shot-wing stall: heavy, solemn, maternal matriarch!
    Beat 1 (0.00-0.36s): Heavy stunned shudder; legs curl inward protectively clutching cocoons;
                         neck/head bows briefly then lifts in one final proud beat.
    Beat 2 (0.36-1.28s): Solemn two-stage falling-tapestry glide — 3 wing planes spread wide like a
                         velvet parachute, rocking in two slow wide arcs (0.64s weak stately counter-glide!)
                         as abdomen/tail & cocoons trail gracefully upward behind the descent.
    Beat 3 (1.24-1.55s): Heavy dignified touchdown @1.32s cradling cocoons onto y=0; SEQUENTIAL velvet
                         stage-curtain fold: wing_far @1.22s -> wing_hind @1.34s -> wing_near @1.46s
                         with delayed _mid/_tip ripple; eyes close asynchronously; antennae lay down.
    Beat 4 (1.55-1.75s): Faint last sigh in abdomen & wing_near_tip @1.60s; pale-lavender shroud tint.
    """
    f = Frame()
    R = _REST

    # Beat 1 stunned shudder + Beat 2 two-stage falling-tapestry glide (0.64s counter-glide!)
    # + Beat 3 dignified heavy touchdown @1.32s!
    shudder = math.sin(TAU * t * 7.2) * bump(t, 0.02, 0.12, 0.28)
    tx = key(t,
             (0.00,   0.0),
             (0.14,  18.0),   # Stunned recoil
             (0.32,  14.0),
             (0.56, -24.0),   # Arc 1: slow glide drifting left
             (0.72, -18.0),   # Stately counter-glide turn
             (0.98,  22.0),   # Arc 2: wide velvet rock back right
             (1.18,   7.0),
             (1.32,  -2.0),   # Heavy settled touchdown
             (1.45,   0.5),
             (1.56,   0.0),
             (1.75,   0.0)) + 2.5 * shudder
    ty = key(t,
             (0.00,    0.0),
             (0.14,   15.0),   # Heavy stunned lift
             (0.34,    6.0),
             (0.57,  -70.0),   # Stage 1 solemn tapestry descent
             (0.71,  -66.0),   # Weak stately counter-glide buoys fall around 0.64-0.71s!
             (0.86,  -88.0),
             (1.11, -140.0),   # Stage 2 graceful sink
             (1.32, -184.0),   # Heavy dignified touchdown @1.32s cradling cocoons!
             (1.43, -172.0),   # Slow weighted cushion
             (1.55, R['ty']),
             (1.75, R['ty']))
    tr = key(t,
             (0.00,   0.0),
             (0.13,  -6.2),   # Stunned tilt
             (0.29,  -7.8),   # Final proud chest lift
             (0.53,   7.0),   # Gentle arc-1 rock forward
             (0.69,  -6.6),   # Counter-glide regal nose-up float!
             (0.96,  -2.8),   # Arc-2 sway
             (1.18,   6.8),
             (1.32,  10.6),   # Soft landing bow
             (1.44,   6.6),
             (1.56, R['tr']),
             (1.75, R['tr']))
    f.P.add('thorax', x=tx, y=ty, r=tr)

    # Beat 4 faint last sigh @ 1.60s (returns cleanly to 0 before 1.71s!)
    sigh = bump(t, 1.54, 1.605, 1.71)

    # Neck & head: bows briefly on shock (0.14s) -> lifts in ONE FINAL PROUD BEAT (0.30s) -> bows softly over cocoons!
    # Keep neck+head local delta modest so body-mesh antenna_far/near Gaussian blend stays fold-free;
    # thorax pitch (-7.4 -> +8.2 deg) amplifies the world-space proud lift & solemn bow!
    neck_r = key(t,
                 (0.00,  0.0),
                 (0.14,  1.8),
                 (0.30, -1.6),   # Final proud lift (paired with thorax -7.4 deg!)
                 (0.66, -1.0),
                 (1.12,  1.2),
                 (1.34,  2.6),
                 (1.48, R['neck_r']),
                 (1.75, R['neck_r'])) - 0.9 * sigh
    head_r = key(t,
                 (0.00,  0.0),
                 (0.13,  4.4),   # Brief stunned bow
                 (0.30, -3.2),   # One final proud matriarch lift!
                 (0.64, -1.8),   # Serene gaze during counter-glide
                 (1.06,  1.8),
                 (1.34,  4.8),   # Soft bow toward cradled cocoons
                 (1.48,  3.0),
                 (1.58, R['head_r']),
                 (1.75, R['head_r'])) - 1.1 * sigh
    f.P.add('neck', r=neck_r, sy=R['neck_sy'] * ease(seg(t, 1.05, 1.54)) + 0.010 * sigh)
    f.P.add('head', r=head_r)

    # Protective maternal cocoon clutch: legs curl inward EARLY (0.08-0.36s) and HOLD cocoons safely all the way down!
    clutch = key(t,
                 (0.00, 0.0),
                 (0.14, 0.52),
                 (0.34, 0.94),   # Clutched protectively around cocoons right in Beat 1!
                 (0.68, 0.86),   # Gentle cradle during counter-glide
                 (1.18, 0.96),
                 (1.34, 1.08),   # Cushioning hug on touchdown!
                 (1.48, 1.00),
                 (1.75, 1.00))
    for base, vals in (('leg_far', R['leg_far']), ('leg_near', R['leg_near'])):
        f.P.add(base, r=vals[0] * clutch)
        f.P.add(base + '_mid', r=vals[1] * clutch)
        f.P.add(base + '_tip', r=vals[2] * clutch)

    # THREE LAYERED WING PLANES:
    # Beat 1-2: Spread wide catching air like a heavy silk parachute, stately counter-glide sweep @0.64s!
    # Beat 3: SEQUENTIAL VELVET STAGE-CURTAIN FOLD:
    #   1) wing_far drapes FIRST  (center @ 1.22s: 1.02 -> 1.32s)
    #   2) wing_hind tucks SECOND (center @ 1.34s: 1.16 -> 1.46s)
    #   3) wing_near sweeps LAST  (center @ 1.46s: 1.28 -> 1.58s, lush mid/tip ripple!)
    def glide_spread(tt):
        return key(tt,
                   (0.00,  0.00),
                   (0.18,  0.76),   # Swells wide opening parachute
                   (0.38,  0.96),   # High broad tapestry spread
                   (0.55,  0.72),   # Stage 1 parachute air-catch
                   (0.68, -0.58),   # Clear stately counter-glide downstroke @0.64-0.72s!
                   (0.76, -0.44),
                   (0.92,  0.84),   # Re-spreads catching air for stage 2 glide
                   (1.08,  0.64),
                   (1.26,  0.22),
                   (1.42,  0.00),
                   (1.75,  0.00))

    # 1) wing_far — back velvet curtain drapes FIRST around 1.22s!
    f_wf_r = ease(seg(t, 1.02, 1.32))
    f_wf_m = ease(seg(t, 1.07, 1.38))
    f_wf_t = ease(seg(t, 1.12, 1.44))
    gf_r = glide_spread(t)
    gf_m = glide_spread(max(0.0, t - 0.07))
    gf_t = glide_spread(max(0.0, t - 0.14))
    billow_wf = bump(t, 0.34, 0.88, 1.22)  # Upward air resistance bowing mid/tip during descent
    f.P.add('wing_far',
            r=-16.5 * gf_r * (1.0 - f_wf_r) + R['wf'][0] * f_wf_r,
            sx=-0.032 * gf_r * (1.0 - f_wf_r) + R['wf_sx'] * f_wf_r,
            sy=R['wf_sy'] * f_wf_r)
    f.P.add('wing_far_mid', r=(-7.5 * gf_m - 6.0 * billow_wf) * (1.0 - f_wf_m) + R['wf'][1] * f_wf_m)
    f.P.add('wing_far_tip', r=(-11.0 * gf_t - 9.0 * billow_wf) * (1.0 - f_wf_t) + R['wf'][2] * f_wf_t)

    # 2) wing_hind — lower robe wing tucks SECOND around 1.34s!
    f_wh_r = ease(seg(t, 1.16, 1.45))
    f_wh_m = ease(seg(t, 1.21, 1.50))
    f_wh_t = ease(seg(t, 1.26, 1.55))
    gh_r = glide_spread(max(0.0, t - 0.08))
    gh_m = glide_spread(max(0.0, t - 0.14))
    gh_t = glide_spread(max(0.0, t - 0.20))
    billow_wh = bump(t, 0.36, 0.94, 1.32)
    f.P.add('wing_hind',
            r=12.5 * gh_r * (1.0 - f_wh_r) + R['wh'][0] * f_wh_r,
            sx=-0.025 * gh_r * (1.0 - f_wh_r) + R['wh_sx'] * f_wh_r,
            sy=R['wh_sy'] * f_wh_r)
    f.P.add('wing_hind_mid', r=(6.2 * gh_m + 5.0 * billow_wh) * (1.0 - f_wh_m) + R['wh'][1] * f_wh_m)
    f.P.add('wing_hind_tip', r=(9.0 * gh_t + 7.5 * billow_wh) * (1.0 - f_wh_t) + R['wh'][2] * f_wh_t)

    # 3) wing_near — grand velvet cloak sweeps heavily OVER LAST around 1.46s!
    # Stays dramatically open/billowing past touchdown @1.32s, then closes slowly over her body!
    f_wn_r = ease(seg(t, 1.26, 1.52))
    f_wn_m = ease(seg(t, 1.31, 1.57))
    f_wn_t = ease(seg(t, 1.36, 1.62))
    gn_r = key(t,
               (0.00,  0.00),
               (0.18,  0.80),
               (0.38,  1.00),
               (0.55,  0.76),
               (0.67, -0.60),   # Clear stately counter-glide wide-flat sweep!
               (0.76, -0.46),
               (0.92,  0.90),
               (1.08,  0.78),
               (1.25,  0.58),   # Still held gracefully wide as wing_far closes!
               (1.35,  0.18),   # Soft touch, begins closing heavy velvet curtain
               (1.50,  0.00),
               (1.75,  0.00))
    billow_wn = bump(t, 0.36, 1.02, 1.38)
    curtain_lag_m = 8.5 * bump(t, 1.24, 1.40, 1.56)   # Trailing velvet ripple as near wing closes!
    curtain_lag_t = 12.5 * bump(t, 1.28, 1.45, 1.62)
    f.P.add('wing_near',
            r=17.5 * gn_r * (1.0 - f_wn_r) + R['wn'][0] * f_wn_r + 1.0 * sigh,
            sx=-0.036 * gn_r * (1.0 - f_wn_r) + R['wn_sx'] * f_wn_r,
            sy=R['wn_sy'] * f_wn_r)
    f.P.add('wing_near_mid',
            r=(8.0 * gn_r + 6.5 * billow_wn) * (1.0 - f_wn_m) + R['wn'][1] * f_wn_m + curtain_lag_m + 2.2 * sigh)
    f.P.add('wing_near_tip',
            r=(11.8 * gn_r + 9.5 * billow_wn) * (1.0 - f_wn_t) + R['wn'][2] * f_wn_t + curtain_lag_t + 5.4 * sigh)

    # Abdomen floats gently UP-RIGHT (+r) trailing the descent, then sighs softly @1.60s!
    abd_float = bump(t, 0.30, 0.88, 1.36) - 0.35 * bump(t, 0.0, 0.14, 0.30)
    abd_w = ease(seg(t, 1.08, 1.50))
    f.P.add('abdomen',
            r=5.2 * abd_float * (1.0 - abd_w) + R['abdomen'][0] * abd_w - 2.6 * sigh,
            sx=0.020 * sigh, sy=-0.016 * sigh)
    f.P.add('abdomen_mid', r=3.8 * abd_float * (1.0 - abd_w) + R['abdomen'][1] * abd_w - 1.8 * sigh)
    f.P.add('abdomen_tip', r=3.2 * abd_float * (1.0 - abd_w) + R['abdomen'][2] * abd_w - 1.4 * sigh)

    # Tail trails gracefully UPWARD (+r) during the slow tapestry descent, then drapes down @1.34-1.56s!
    tail_air = key(t,
                   (0.00,  0.0),
                   (0.14, -5.0),
                   (0.48, 13.0),
                   (0.68,  4.0),
                   (0.98, 15.0),
                   (1.26, 12.0),
                   (1.42,  0.0),
                   (1.75,  0.0))
    tw_r = ease(seg(t, 1.24, 1.52))
    tw_m = ease(seg(t, 1.29, 1.57))
    tw_t = ease(seg(t, 1.34, 1.62))
    f.P.add('tail', r=tail_air * (1.0 - tw_r) + R['tail'][0] * tw_r, sy=R['tail_sy'] * tw_r)
    f.P.add('tail_mid', r=tail_air * 0.90 * (1.0 - tw_m) + R['tail'][1] * tw_m)
    f.P.add('tail_tip', r=tail_air * 1.05 * (1.0 - tw_t) + R['tail'][2] * tw_t)

    # Cocoons: sway gently with the two-stage glide (and counteract inherited clutch leg angles nicely!)
    rock_silk = key(t,
                    (0.00,  0.0),
                    (0.16, -7.5),
                    (0.54,  8.5),   # Trails right as she glides left
                    (0.96, -8.0),   # Trails left as she rocks right
                    (1.26,  4.5),
                    (1.48,  0.0),
                    (1.75,  0.0))
    sw = ease(seg(t, 1.12, 1.50))
    sw_t = ease(seg(t, 1.18, 1.56))
    # Compensate leg_far (+28.5*clutch) during mid-air so cocoon hangs gracefully down-back instead of stiff!
    comp_a = -18.0 * clutch * (1.0 - sw)
    f.P.add('silk_a', r=(comp_a + rock_silk) * (1.0 - sw) + R['silk_a'][0] * sw, sy=R['silk_a_sy'] * sw)
    f.P.add('silk_a_mid', r=(rock_silk * 0.8 + 4.5 * abd_float) * (1.0 - sw) + R['silk_a'][1] * sw)
    f.P.add('silk_a_tip', r=(rock_silk * 0.9 + 6.0 * abd_float) * (1.0 - sw_t) + R['silk_a'][2] * sw_t)

    f.P.add('silk_b', r=(rock_silk * 0.9 + 6.0 * abd_float) * (1.0 - sw) + R['silk_b'][0] * sw, sy=R['silk_b_sy'] * sw)
    f.P.add('silk_b_mid', r=(rock_silk * 0.8 + 5.5 * abd_float) * (1.0 - sw) + R['silk_b'][1] * sw)
    f.P.add('silk_b_tip', r=(rock_silk * 0.9 + 6.8 * abd_float) * (1.0 - sw_t) + R['silk_b'][2] * sw_t)

    # Feathery antennae float gently back in air, then lay softly forward-down after landing (asynchronous).
    ant_air = -1.6 * bump(t, 0.36, 0.86, 1.24) + 1.8 * bump(t, 0.18, 0.30, 0.48)
    af_w = ease(seg(t, 1.18, 1.48))
    an_w = ease(seg(t, 1.26, 1.55))
    f.P.add('antenna_far', r=ant_air * (1.0 - af_w) + R['ant_far'][0] * af_w)
    f.P.add('antenna_far_mid', r=ant_air * 0.6 * (1.0 - af_w) + R['ant_far'][1] * af_w)
    f.P.add('antenna_far_tip', r=ant_air * 0.5 * (1.0 - af_w) + R['ant_far'][2] * af_w)
    f.P.add('antenna_near', r=ant_air * (1.0 - an_w) + R['ant_near'][0] * an_w)
    f.P.add('antenna_near_mid', r=ant_air * 0.6 * (1.0 - an_w) + R['ant_near'][1] * an_w)
    f.P.add('antenna_near_tip', r=ant_air * 0.5 * (1.0 - an_w) + R['ant_near'][2] * an_w)

    # Eyes close asynchronously: far closes softly first, near lingers then closes!
    ef = key(t, (0.00, 0.0), (0.14, 0.55), (0.32, 0.18), (0.72, 0.35), (1.12, 0.60), (1.36, 1.0), (1.75, 1.0))
    en = key(t, (0.00, 0.0), (0.17, 0.48), (0.34, 0.12), (0.76, 0.28), (1.26, 0.55), (1.50, 1.0), (1.75, 1.0))
    f.P.add('eye_far', sy=R['eye_far_sy'] * ef)
    f.P.add('eye_near', sy=R['eye_near_sy'] * en)

    # Dim pale-lavender shroud tint (reaches exact 1.0 by 1.62s).
    f.tint = _lerp_tint(ease(seg(t, 0.60, 1.62)), SHROUD_TINT)
    return f


def revive(t):
    """Exact match to die(1.75s) at t=0: reverse velvet-curtain unfold -> un-clutch cocoons -> regal launch."""
    f = Frame()
    R = _REST

    h_body = 1.0 - key(t, (0.00, 0.0), (0.30, 0.0), (0.64, 0.26), (1.06, 0.90),
                       (1.26, 1.025), (1.46, 1.00), (1.60, 1.00))
    # Reverse curtain unfold: wing_near opens first -> wing_hind -> wing_far!
    h_wn = 1.0 - ease(seg(t, 0.14, 0.74))
    h_wh = 1.0 - ease(seg(t, 0.22, 0.82))
    h_wf = 1.0 - ease(seg(t, 0.28, 0.88))
    h_leg = 1.0 - ease(seg(t, 0.34, 0.96))
    h_silk = 1.0 - ease(seg(t, 0.38, 1.06))
    h_ant = 1.0 - ease(seg(t, 0.16, 0.76))

    shudder = math.sin(TAU * t * 6.5) * bump(t, 0.05, 0.24, 0.48)
    gather = bump(t, 0.30, 0.66, 0.96)
    lift = bump(t, 0.76, 1.06, 1.44)
    shake = math.sin(TAU * t * 5.2) * bump(t, 0.44, 0.66, 0.90)

    f.P.add('thorax',
            x=5.0 * shudder - 14.0 * lift,
            y=R['ty'] * h_body + 26.0 * lift + 8.0 * bump(t, 1.08, 1.28, 1.54),
            r=R['tr'] * h_body + 2.0 * shudder - 7.4 * gather + 5.2 * lift)
    f.P.add('neck', r=R['neck_r'] * h_body - 1.5 * gather + 1.2 * lift, sy=R['neck_sy'] * h_body)
    f.P.add('head', r=R['head_r'] * h_body - 4.8 * gather + 3.2 * lift + 1.8 * shudder)

    for base, vals in (('leg_far', R['leg_far']), ('leg_near', R['leg_near'])):
        f.P.add(base, r=vals[0] * h_leg)
        f.P.add(base + '_mid', r=vals[1] * h_leg)
        f.P.add(base + '_tip', r=vals[2] * h_leg)

    f.P.add('abdomen', r=R['abdomen'][0] * h_body - 5.2 * gather + 6.4 * lift)
    f.P.add('abdomen_mid', r=R['abdomen'][1] * h_body - 3.0 * gather + 3.8 * lift)
    f.P.add('abdomen_tip', r=R['abdomen'][2] * h_body - 2.2 * gather + 2.8 * lift)

    up_w = 0.92 * gather - 1.00 * lift + 0.14 * shake
    mid_w = 0.85 * bump(t, 0.38, 0.72, 1.02) - 0.96 * bump(t, 0.82, 1.12, 1.48) + 0.22 * shake
    f.P.add('wing_far', r=R['wf'][0] * h_wf - 15.0 * up_w, sx=R['wf_sx'] * h_wf, sy=R['wf_sy'] * h_wf)
    f.P.add('wing_far_mid', r=R['wf'][1] * h_wf - 6.8 * mid_w)
    f.P.add('wing_far_tip', r=R['wf'][2] * h_wf - 9.8 * mid_w)

    f.P.add('wing_hind', r=R['wh'][0] * h_wh + 10.2 * mid_w, sx=R['wh_sx'] * h_wh, sy=R['wh_sy'] * h_wh)
    f.P.add('wing_hind_mid', r=R['wh'][1] * h_wh + 5.2 * mid_w)
    f.P.add('wing_hind_tip', r=R['wh'][2] * h_wh + 7.4 * mid_w)

    f.P.add('wing_near', r=R['wn'][0] * h_wn + 14.5 * up_w, sx=R['wn_sx'] * h_wn, sy=R['wn_sy'] * h_wn)
    f.P.add('wing_near_mid', r=R['wn'][1] * h_wn + 6.8 * mid_w)
    f.P.add('wing_near_tip', r=R['wn'][2] * h_wn + 9.8 * mid_w)

    f.P.add('antenna_far', r=R['ant_far'][0] * h_ant)
    f.P.add('antenna_far_mid', r=R['ant_far'][1] * h_ant)
    f.P.add('antenna_far_tip', r=R['ant_far'][2] * h_ant)
    f.P.add('antenna_near', r=R['ant_near'][0] * h_ant)
    f.P.add('antenna_near_mid', r=R['ant_near'][1] * h_ant)
    f.P.add('antenna_near_tip', r=R['ant_near'][2] * h_ant)
    feelers(f, -0.45 * gather + 0.55 * lift, 0.46 * lift, 0.52 * lift)

    f.P.add('silk_a', r=R['silk_a'][0] * h_silk, sy=R['silk_a_sy'] * h_silk)
    f.P.add('silk_a_mid', r=R['silk_a'][1] * h_silk)
    f.P.add('silk_a_tip', r=R['silk_a'][2] * h_silk)
    f.P.add('silk_b', r=R['silk_b'][0] * h_silk, sy=R['silk_b_sy'] * h_silk)
    f.P.add('silk_b_mid', r=R['silk_b'][1] * h_silk)
    f.P.add('silk_b_tip', r=R['silk_b'][2] * h_silk)
    f.P.add('tail', r=R['tail'][0] * h_silk, sy=R['tail_sy'] * h_silk)
    f.P.add('tail_mid', r=R['tail'][1] * h_silk)
    f.P.add('tail_tip', r=R['tail'][2] * h_silk)
    pendants(f, -0.35 * gather + 0.65 * lift,
             0.60 * bump(t, 0.84, 1.14, 1.52),
             0.68 * bump(t, 0.88, 1.18, 1.56))

    ef = 1.0 - ease(seg(t, 0.16, 0.52))
    en = 1.0 - ease(seg(t, 0.24, 0.62))
    f.P.add('eye_far', sy=R['eye_far_sy'] * ef)
    f.P.add('eye_near', sy=R['eye_near_sy'] * en)

    f.tint = _lerp_tint(1.0 - ease(seg(t, 0.24, 0.98)), SHROUD_TINT)
    return f


def summon(t):
    f = frame(t, 'summon')
    # Majestic gliding descent from upper-right (tighter horizontal slide, grand 3-plane braking flare).
    arrive = 1.0 - ease(seg(t, 0.0, 1.16))
    flare = bump(t, 0.36, 0.68, 1.20)
    balance = bump(t, 0.86, 1.10, 1.44)
    f.P.add('thorax',
            x=82 * arrive - 12 * flare,
            y=94 * arrive + 14 * balance,
            r=6.4 * arrive - 8.6 * flare + 2.4 * balance)
    f.P.add('head', r=-3.8 * arrive + 4.8 * flare)

    nu = 0.64 * arrive - 1.04 * flare + 0.54 * bump(t, 0.72, 0.92, 1.14) - 0.32 * balance
    fu = 0.56 * arrive - 0.96 * bump(t, 0.40, 0.72, 1.24) + 0.48 * bump(t, 0.76, 0.96, 1.18) - 0.28 * balance
    hu = 0.48 * arrive - 0.96 * bump(t, 0.46, 0.78, 1.30) - 0.28 * bump(t, 0.92, 1.16, 1.46)
    nm = 0.50 * arrive - 0.92 * bump(t, 0.45, 0.76, 1.28) - 0.34 * bump(t, 0.92, 1.16, 1.46)
    wings(f, nu, fu, hu, nm, nm * 1.15, nm, nm * 1.15, hu, hu * 1.12, cup=0.60 * flare)

    abdomen(f, 0.76 * arrive - 0.62 * flare, 0.66 * arrive - 0.50 * flare, 0.58 * arrive - 0.42 * flare)
    feelers(f, 0.70 * arrive - 0.48 * flare, 0.64 * arrive - 0.44 * flare, 0.58 * arrive - 0.38 * flare)
    fade = 1.0 - ease(seg(t, 1.32, 1.50))
    pendants(f, (1.05 * arrive - 0.54 * bump(t, 0.58, 0.88, 1.36)) * fade,
             (0.98 * arrive - 0.62 * bump(t, 0.64, 0.94, 1.40)) * fade,
             (0.92 * arrive - 0.68 * bump(t, 0.70, 1.00, 1.44)) * fade)

    f.tint = _lerp_tint(1.0 - ease(seg(t, 0.0, 0.56)), target=(0.84, 0.87, 0.94, 1.0))
    return f


def power_up(t):
    f = frame(t, 'power_up')
    # Stately dip -> soaring grand 3-plane matriarch display -> poised descent!
    dip = bump(t, 0.0, 0.20, 0.40)
    rise = key(t, (0.00, 0), (0.20, -0.22), (0.54, 1.04), (0.78, 0.94), (1.10, 0.12), (1.35, 0))
    display = bump(t, 0.40, 0.72, 1.20)
    trill = math.sin(TAU * t * 6.2) * bump(t, 0.32, 0.60, 1.02)

    f.P.add('thorax', y=42 * rise, r=4.2 * dip - 9.2 * rise + 2.8 * display)
    f.P.add('neck', sx=0.022 * display, sy=0.032 * rise)
    f.P.add('head', r=3.4 * rise - 2.2 * dip)
    abdomen(f, -0.80 * rise + 0.46 * display, -0.62 * rise + 0.50 * display,
            -0.48 * rise + 0.54 * display, breathing=1.20 * bump(t, 0.24, 0.58, 1.10))

    nu = key(t, (0.00, 0), (0.20, -0.46), (0.48, 1.24), (0.76, -0.84), (1.06, 0.30), (1.35, 0))
    fu = key(t, (0.00, 0), (0.21, -0.40), (0.51, 1.18), (0.79, -0.78), (1.09, 0.26), (1.35, 0))
    hu = key(t, (0.00, 0), (0.24, -0.34), (0.56, 1.04), (0.84, -0.84), (1.13, 0.22), (1.35, 0))
    nm = key(t, (0.00, 0), (0.25, -0.38), (0.55, 1.16), (0.83, -0.90), (1.12, 0.24), (1.35, 0))
    wings(f, nu, fu, hu, nm, nm * 1.12, nm, nm * 1.12, hu, hu * 1.10, cup=0.50 * display)

    feelers(f, 0.82 * rise - 0.26 * trill, 0.74 * rise + 0.32 * trill, 0.68 * rise - 0.36 * trill)
    # Present both silk cocoons gracefully outward (compatible span for bridge_silk).
    f.P.add('leg_far', r=-6.4 * rise + 2.6 * display)
    f.P.add('leg_far_mid', r=3.6 * rise)
    f.P.add('leg_near', r=-2.8 * rise + 5.8 * display)
    f.P.add('leg_near_mid', r=-2.8 * display)

    f.P.add('silk_a', r=-8.8 * display + 2.6 * trill, sy=0.04 * rise)
    f.P.add('silk_a_tip', r=-6.6 * display - 3.2 * trill)
    f.P.add('silk_b', r=8.8 * display - 2.6 * trill, sy=0.04 * rise)
    f.P.add('silk_b_tip', r=6.6 * display + 3.2 * trill)
    f.P.add('tail', r=7.8 * display, sy=0.03 * rise)
    f.P.add('tail_tip', r=9.6 * display + 2.8 * trill)
    return f


FUNCS = {name: globals()[name] for name in ANIMS if name != 'idle_loop'}
FUNCS['idle_loop'] = idle
