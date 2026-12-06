"""Majestic heavy-winged three-plane moth flight, dual-beat casting, and draped rest."""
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


def _lerp_tint(w, target=(0.74, 0.76, 0.82, 1.0)):
    return tuple(1.0 + (c - 1.0) * w for c in target)


def frame(t, clip):
    f = Frame()
    if clip == 'idle_loop':
        # Periodic warmup (warm=2 in rigkit) guarantees exact closed steady-state springs.
        f.extra['spring_mix'] = 1.0
    elif clip == 'die':
        f.extra['spring_mix'] = hold(t, 0.0, 0.05, 1.38, 1.66)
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
        (0.46,  1.04),
        (0.52,  0.98),
        (0.70, -0.98),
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
    """Three independently timed wing planes with rich traveling cloth bend."""
    far_up = near_up if far_up is None else far_up
    hind_up = near_up if hind_up is None else hind_up
    near_mid = near_up if near_mid is None else near_mid
    near_tip = near_mid if near_tip is None else near_tip
    far_mid = far_up if far_mid is None else far_mid
    far_tip = far_mid if far_tip is None else far_tip
    hind_mid = hind_up if hind_mid is None else hind_mid
    hind_tip = hind_mid if hind_tip is None else hind_tip

    f.P.add('wing_far', r=-17.0 * far_up, sx=-0.14 * far_up, sy=0.022 * far_up)
    f.P.add('wing_far_mid', r=-5.4 * far_mid, sy=-0.030 * cup)
    f.P.add('wing_far_tip', r=-8.2 * far_tip, sy=-0.038 * cup)

    f.P.add('wing_near', r=16.0 * near_up, sx=-0.16 * near_up, sy=0.028 * near_up)
    f.P.add('wing_near_mid', r=5.8 * near_mid, sy=-0.030 * cup)
    f.P.add('wing_near_tip', r=8.6 * near_tip, sy=-0.038 * cup)

    f.P.add('wing_hind', r=11.0 * hind_up, sx=-0.105 * hind_up, sy=0.014 * hind_up)
    f.P.add('wing_hind_mid', r=4.6 * hind_mid, sy=-0.018 * cup)
    f.P.add('wing_hind_tip', r=6.8 * hind_tip, sy=-0.024 * cup)


def feelers(f, drive, mid_lag=None, tip_lag=None, far_bias=0.0):
    """Positive drive sweeps antennae back (-r, CW) in forward flight slipstream."""
    mid_lag = drive if mid_lag is None else mid_lag
    tip_lag = mid_lag if tip_lag is None else tip_lag
    f.P.add('antenna_near', r=-4.8 * drive)
    f.P.add('antenna_near_mid', r=-2.6 * mid_lag)
    f.P.add('antenna_near_tip', r=-3.4 * tip_lag)
    f.P.add('antenna_far', r=-3.8 * drive + far_bias)
    f.P.add('antenna_far_mid', r=-2.2 * mid_lag)
    f.P.add('antenna_far_tip', r=-2.8 * tip_lag)


def abdomen(f, drive, mid_lag=None, tip_lag=None, breathing=0.0):
    """Positive drive arches abdomen up-right (+r, CCW); negative curls forward-taut."""
    mid_lag = drive if mid_lag is None else mid_lag
    tip_lag = mid_lag if tip_lag is None else tip_lag
    f.P.add('abdomen', r=6.2 * drive, sx=0.024 * breathing, sy=-0.018 * breathing)
    f.P.add('abdomen_mid', r=3.6 * mid_lag)
    f.P.add('abdomen_tip', r=2.6 * tip_lag)


def pendants(f, drive, mid_lag=None, tip_lag=None, near_offset=0.0):
    """Positive drive streams cocoons & tail rightward (+r, trailing behind left flight)."""
    mid_lag = drive if mid_lag is None else mid_lag
    tip_lag = mid_lag if tip_lag is None else tip_lag
    f.P.add('silk_a', r=11.0 * drive)
    f.P.add('silk_a_mid', r=4.8 * mid_lag)
    f.P.add('silk_a_tip', r=5.6 * tip_lag)
    f.P.add('silk_b', r=10.2 * (drive + near_offset))
    f.P.add('silk_b_mid', r=5.2 * (mid_lag + near_offset * 0.6))
    f.P.add('silk_b_tip', r=6.2 * (tip_lag + near_offset * 0.6))
    f.P.add('tail', r=8.2 * drive)
    f.P.add('tail_mid', r=5.4 * mid_lag)
    f.P.add('tail_tip', r=6.8 * tip_lag)


def idle(t):
    f = frame(t, 'idle_loop')
    # 5 stately heavy beats over 6.00s (period=1.20s, 1.5x slower & grander than Silk Moth).
    p = 1.2
    amp = 1.0 + 0.09 * math.sin(TAU * t / 6.0) + 0.045 * math.sin(TAU * t / 3.0 - 0.6)
    nu = flap_cycle(t, p, 0.000) * amp
    fu = flap_cycle(t, p, 0.050) * amp
    hu = flap_cycle(t, p, 0.118) * amp
    nm = flap_cycle(t, p, 0.078) * amp
    nt = flap_cycle(t, p, 0.144) * amp
    fm = flap_cycle(t, p, 0.126) * amp
    ft = flap_cycle(t, p, 0.192) * amp
    hm = flap_cycle(t, p, 0.190) * amp
    ht = flap_cycle(t, p, 0.256) * amp
    cup = 0.44 * max(0.0, nm - nu) - 0.16 * max(0.0, nu - nm)
    wings(f, nu, fu, hu, nm, nt, fm, ft, hm, ht, cup=cup)

    # Serene unmistakable vertical lift coupled to every power downstroke + slow sway.
    lift = lift_cycle(t, p, 0.0)
    slow_y = math.sin(TAU * t / 6.0 - 0.4)
    sway_x = 18.0 * math.sin(TAU * t / 6.0 - 0.7) + 4.8 * math.sin(TAU * t / 3.0 + 0.4)
    pitch = 2.1 * (nu - nm) + 1.5 * math.sin(TAU * t / 6.0 + 0.5)
    f.P.add('thorax', x=sway_x, y=22.0 * lift + 12.0 * slow_y, r=pitch)

    breath = math.sin(TAU * t / 3.0 - 0.6)
    f.P.add('neck', r=-0.35 * pitch, sx=0.012 * breath, sy=0.018 * breath)
    abdomen(f,
            0.40 * lift_cycle(t, p, 0.13) + 0.24 * math.sin(TAU * t / 3.0 - 0.8),
            0.46 * lift_cycle(t, p, 0.23) + 0.28 * math.sin(TAU * t / 3.0 - 1.2),
            0.50 * lift_cycle(t, p, 0.33) + 0.32 * math.sin(TAU * t / 3.0 - 1.6),
            breathing=breath)

    # Regal head tilt: tender gaze down inspecting cocoons around 2.5s, proud lift around 4.8s.
    inspect = bump(t, 1.85, 2.55, 3.30)
    proud = bump(t, 4.10, 4.80, 5.55)
    f.P.add('head', r=-0.45 * pitch + 3.6 * inspect - 2.4 * proud + 1.2 * math.sin(TAU * t / 6.0 - 0.3))

    feelers(f,
            0.50 * math.sin(TAU * t / 3.0 - 0.2) + 0.26 * lift - 0.22 * inspect,
            0.52 * math.sin(TAU * t / 3.0 - 0.65) + 0.28 * lift_cycle(t, p, 0.11),
            0.54 * math.sin(TAU * t / 3.0 - 1.10) + 0.30 * lift_cycle(t, p, 0.21),
            far_bias=1.4 * math.sin(TAU * t / 6.0 - 0.8))

    # Articulated legs softly cradling & inspecting dangling silk cocoons (keeping bridge_silk harmonious).
    inspect_far = bump(t, 2.08, 2.74, 3.45)
    leg_bob = lift_cycle(t, p, 0.12)
    f.P.add('leg_near', r=-4.4 * inspect + 1.8 * leg_bob)
    f.P.add('leg_near_mid', r=3.2 * inspect - 1.0 * leg_bob)
    f.P.add('leg_near_tip', r=5.4 * inspect)
    f.P.add('leg_far', r=-3.0 * inspect_far + 1.5 * leg_bob)
    f.P.add('leg_far_mid', r=2.2 * inspect_far - 0.8 * leg_bob)
    f.P.add('leg_far_tip', r=3.6 * inspect_far)

    # Lush traveling wave across silk_a, silk_b, and tail (layered with live CHAINS springs).
    p_base = 0.44 * math.sin(TAU * t / 6.0 - 0.3) + 0.32 * lift_cycle(t, p, 0.11)
    p_mid = 0.50 * math.sin(TAU * t / 6.0 - 0.9) + 0.38 * lift_cycle(t, p, 0.22)
    p_tip = 0.56 * math.sin(TAU * t / 6.0 - 1.5) + 0.44 * lift_cycle(t, p, 0.34)
    pendants(f, p_base, p_mid, p_tip, near_offset=0.14 * math.sin(TAU * t / 3.0 + 0.4))

    # Serene matriarch blink (far leads slightly).
    f.P.add('eye_far', sy=-0.42 * bump(t, 3.22, 3.35, 3.55))
    f.P.add('eye_near', sy=-0.46 * bump(t, 3.25, 3.38, 3.59))
    return f


def attack(t):
    f = frame(t, 'attack')
    # Grand rearing bank -> commanding sweeping dive hitting 0.48s -> weighted climb & brake.
    tx = key(t, (0.00, 0), (0.14, 38), (0.27, 60), (0.37, -56),
             (0.48, -190), (0.58, -182), (0.80, -82), (1.06, 14), (1.35, 0))
    ty = key(t, (0.00, 0), (0.15, 34), (0.27, 52), (0.39, -10),
             (0.48, -46), (0.57, -48), (0.84, 14), (1.04, 24), (1.35, 0))
    tr = key(t, (0.00, 0), (0.24, -10.2), (0.31, -8.2), (0.48, 12.2),
             (0.58, 11.4), (0.86, -5.2), (1.12, 1.4), (1.35, 0))
    settle = 2.8 * kick(t, 0.48, 10.5, 12.0) * (1.0 - ease(seg(t, 0.58, 0.68)))
    f.P.add('thorax', x=tx + settle, y=ty, r=tr)

    wind = hold(t, 0.0, 0.22, 0.28, 0.44)
    thrust = key(t, (0.00, 0), (0.27, 0), (0.48, 1.0), (0.58, 0.90), (0.88, -0.14), (1.35, 0))
    follow = bump(t, 0.32, 0.60, 1.18)

    def w_atk(tt):
        return key(tt, (0.00, 0.0), (0.24, 1.18), (0.31, 1.10), (0.48, -1.16),
                   (0.59, -0.98), (0.85, 0.80), (1.09, -0.40), (1.26, 0.06), (1.35, 0.0))

    fade = 1.0 - ease(seg(t, 1.22, 1.35))
    nu = w_atk(t)
    fu = w_atk(max(0.0, t - 0.042)) * fade
    hu = w_atk(max(0.0, t - 0.105)) * fade
    nm = w_atk(max(0.0, t - 0.075)) * fade
    nt = w_atk(max(0.0, t - 0.130)) * fade
    fm = w_atk(max(0.0, t - 0.110)) * fade
    ft = w_atk(max(0.0, t - 0.162)) * fade
    hm = w_atk(max(0.0, t - 0.165)) * fade
    ht = w_atk(max(0.0, t - 0.220)) * fade
    wings(f, nu, fu, hu, nm, nt, fm, ft, hm, ht, cup=0.82 * bump(t, 0.30, 0.46, 0.68))

    f.P.add('neck', r=2.2 * wind - 1.5 * thrust, sy=0.026 * wind - 0.032 * thrust)
    f.P.add('head', r=4.6 * wind + 3.2 * thrust - 2.2 * bump(t, 0.72, 0.92, 1.24), x=-6 * thrust)
    abdomen(f, -0.82 * wind + 1.15 * thrust, -0.60 * wind + 1.10 * follow,
            -0.45 * wind + 1.05 * bump(t, 0.38, 0.66, 1.24), breathing=0.65 * wind)
    feelers(f, -0.65 * wind + 1.28 * thrust, -0.50 * wind + 1.20 * follow,
            -0.38 * wind + 1.15 * bump(t, 0.38, 0.68, 1.22), far_bias=1.2 * wind)

    # Tuck legs & cocoons close on dive; slight forward reach on bank.
    f.P.add('leg_far', r=-4.8 * wind + 7.2 * thrust)
    f.P.add('leg_far_mid', r=3.2 * wind - 4.4 * thrust)
    f.P.add('leg_far_tip', r=4.2 * wind - 5.6 * thrust)
    f.P.add('leg_near', r=-5.4 * wind + 7.8 * thrust)
    f.P.add('leg_near_mid', r=3.6 * wind - 4.8 * thrust)
    f.P.add('leg_near_tip', r=4.6 * wind - 6.0 * thrust)

    # Cocoons & tail lag left on pullback, then stream sweeping rightward (+r) on dive!
    p_dr = key(t, (0.00, 0), (0.25, -0.58), (0.35, 0.15), (0.52, 1.32),
               (0.66, 1.05), (0.98, -0.38), (1.30, 0))
    p_md = key(max(0.0, t - 0.06), (0.00, 0), (0.24, -0.45), (0.54, 1.36),
               (0.70, 1.08), (1.02, -0.42), (1.30, 0)) * fade
    p_tp = key(max(0.0, t - 0.12), (0.00, 0), (0.22, -0.35), (0.56, 1.38),
               (0.73, 1.06), (1.06, -0.44), (1.30, 0)) * fade
    pendants(f, p_dr, p_md, p_tp, near_offset=0.10 * follow)

    f.P.add('eye_near', sy=-0.26 * bump(t, 0.26, 0.46, 0.64))
    f.P.add('eye_far', sy=-0.22 * bump(t, 0.26, 0.46, 0.64))
    return f


def cast(t):
    f = frame(t, 'cast')
    # Unmistakable TWO-BEAT matriarch silk weave: first strand @ 0.62s, wider second @ 0.78s!
    gather = key(t, (0.00, 0), (0.24, 0.86), (0.44, 1.02), (0.57, 0.46), (0.76, 0.0), (1.55, 0))
    rel_1 = bump(t, 0.47, 0.62, 0.86)   # Far cocoon release @ 0.62s
    rel_2 = bump(t, 0.64, 0.78, 1.12)   # Wider near cocoon release @ 0.78s
    recoil = bump(t, 0.82, 1.04, 1.44)
    follow = bump(t, 0.60, 0.90, 1.42)
    weave_pulse = math.sin(TAU * t * 3.0) * hold(t, 0.12, 0.26, 0.42, 0.54)

    f.P.add('thorax',
            x=28 * gather - 24 * rel_1 - 36 * rel_2 + 24 * recoil,
            y=44 * gather + 14 * rel_1 + 26 * rel_2 - 8 * recoil,
            r=-7.6 * gather + 4.4 * rel_1 + 7.2 * rel_2 - 3.6 * recoil)
    f.P.add('neck', r=2.0 * gather - 1.4 * rel_2, sx=0.020 * gather, sy=0.028 * gather)
    f.P.add('head', r=3.2 * gather + 3.4 * rel_1 + 2.6 * rel_2 - 2.0 * recoil)

    # Rhythmic alternating wing flare: far wing snaps on 0.62s, near+hind sweep wide on 0.78s!
    fu = (key(t, (0.00, 0), (0.28, 0.96), (0.45, 1.06), (0.62, -0.88),
              (0.70, -0.45), (0.80, -1.02), (1.12, 0.42), (1.36, -0.10), (1.55, 0))
          + 0.10 * weave_pulse)
    nu = (key(t, (0.00, 0), (0.28, 0.92), (0.46, 1.04), (0.60, 0.42),
              (0.67, 0.72), (0.78, -1.14), (0.94, -0.78), (1.18, 0.38), (1.40, -0.08), (1.55, 0))
          - 0.10 * weave_pulse)
    hu = key(t, (0.00, 0), (0.32, 0.78), (0.50, 0.88), (0.66, -0.42),
             (0.84, -0.98), (1.16, 0.34), (1.42, -0.06), (1.55, 0))
    fade = 1.0 - ease(seg(t, 1.42, 1.55))
    fm = key(max(0.0, t - 0.08), (0.00, 0), (0.28, 0.90), (0.45, 1.02), (0.62, -0.84),
             (0.80, -0.98), (1.12, 0.38), (1.55, 0)) * fade
    nm = key(max(0.0, t - 0.08), (0.00, 0), (0.28, 0.86), (0.46, 0.98), (0.67, 0.64),
             (0.78, -1.10), (1.18, 0.34), (1.55, 0)) * fade
    hm = key(max(0.0, t - 0.09), (0.00, 0), (0.32, 0.72), (0.66, -0.38),
             (0.84, -0.94), (1.16, 0.30), (1.55, 0)) * fade
    wings(f, nu, fu, hu, nm, nm * 1.15, fm, fm * 1.15, hm, hm * 1.15,
          cup=0.58 * (0.7 * rel_1 + rel_2))

    abdomen(f, -0.95 * gather + 0.55 * rel_1 + 0.88 * rel_2,
            -0.75 * gather + 0.85 * follow, -0.58 * gather + 0.90 * follow,
            breathing=1.15 * gather - 0.45 * rel_2)
    feelers(f, -0.78 * gather + 0.65 * rel_1 + 0.92 * rel_2,
            -0.55 * gather + 0.88 * follow, -0.40 * gather + 0.95 * follow,
            far_bias=-1.4 * gather + 1.8 * rel_1)

    # Cradle cocoons up-in, then flick leg_far @ 0.62s and leg_near @ 0.78s (keep bridge_silk smooth!).
    for name, rel, co in [('leg_far', rel_1, 0.35 * rel_2), ('leg_near', rel_2, 0.30 * rel_1)]:
        act = rel + co
        f.P.add(name, r=-6.8 * gather + 9.8 * act)
        f.P.add(name + '_mid', r=4.6 * gather - 6.0 * act)
        f.P.add(name + '_tip', r=7.8 * gather - 9.6 * act)

    r1_wave = kick(t, 0.62, 2.1, 3.4) * (1.0 - ease(seg(t, 1.30, 1.55)))
    r2_wave = kick(t, 0.78, 2.0, 3.2) * (1.0 - ease(seg(t, 1.32, 1.55)))
    for name, rel, wv in [('silk_a', rel_1, r1_wave), ('silk_b', rel_2, r2_wave)]:
        f.P.add(name, r=-8.5 * gather + 13.5 * rel + 7.5 * wv, sy=-0.045 * gather + 0.025 * rel)
        f.P.add(name + '_mid', r=-5.0 * gather + 7.2 * rel + 6.5 * wv)
        f.P.add(name + '_tip', r=-4.5 * gather + 8.8 * rel + 7.5 * wv)

    f.P.add('tail', r=-5.5 * gather + 8.0 * follow)
    f.P.add('tail_mid', r=-4.0 * gather + 6.5 * follow)
    f.P.add('tail_tip', r=-3.5 * gather + 7.8 * follow)

    f.P.add('eye_near', sy=-0.26 * bump(t, 0.12, 0.30, 0.50) - 0.16 * bump(t, 0.58, 0.74, 0.94))
    f.P.add('eye_far', sy=-0.22 * bump(t, 0.12, 0.30, 0.50) - 0.14 * bump(t, 0.58, 0.74, 0.94))
    return f


def flutter(t):
    f = frame(t, 'flutter')
    # Thunderous dual-gust matriarch wingbeats at 0.42s and 0.67s with clear slipstream recoil!
    tx = key(t, (0.00, 0), (0.24, 44), (0.42, -78), (0.55, -18),
             (0.67, -110), (0.80, -76), (1.08, 22), (1.34, -4), (1.50, 0))
    ty = key(t, (0.00, 0), (0.24, 38), (0.40, -12), (0.47, 16),
             (0.55, 32), (0.65, -18), (0.75, 24), (1.08, 12), (1.50, 0))
    tr = key(t, (0.00, 0), (0.24, -7.8), (0.42, 6.8), (0.55, -5.8),
             (0.67, 9.8), (0.82, 5.4), (1.10, -3.2), (1.50, 0))
    f.P.add('thorax', x=tx, y=ty, r=tr)

    hit_a = bump(t, 0.28, 0.42, 0.56)
    hit_b = bump(t, 0.55, 0.67, 0.92)
    fol_a = bump(t, 0.35, 0.50, 0.74)
    fol_b = bump(t, 0.62, 0.82, 1.28)
    drive = hit_a + 1.15 * hit_b
    follow = 0.65 * fol_a + 0.88 * fol_b

    def w_flut(tt):
        return key(tt, (0.00, 0.0), (0.25, 1.20), (0.42, -1.16),
                   (0.55, 1.12), (0.67, -1.25), (0.82, -0.76),
                   (1.06, 0.50), (1.30, -0.14), (1.50, 0.0))

    fade = 1.0 - ease(seg(t, 1.36, 1.50))
    nu = w_flut(t)
    fu = w_flut(max(0.0, t - 0.036)) * fade
    hu = w_flut(max(0.0, t - 0.095)) * fade
    nm = w_flut(max(0.0, t - 0.072)) * fade
    nt = w_flut(max(0.0, t - 0.125)) * fade
    fm = w_flut(max(0.0, t - 0.105)) * fade
    ft = w_flut(max(0.0, t - 0.158)) * fade
    hm = w_flut(max(0.0, t - 0.155)) * fade
    ht = w_flut(max(0.0, t - 0.210)) * fade
    wings(f, nu, fu, hu, nm, nt, fm, ft, hm, ht, cup=0.72 * min(1.2, drive))

    f.P.add('neck', sy=0.022 * bump(t, 0, 0.24, 0.38) - 0.028 * min(1.2, drive))
    f.P.add('head', r=2.8 * hit_a + 3.8 * hit_b - 2.4 * bump(t, 0.45, 0.55, 0.64))
    abdomen(f, -0.55 * bump(t, 0, 0.24, 0.38) + 0.82 * drive, follow, 1.1 * follow)
    feelers(f, -0.50 * bump(t, 0, 0.24, 0.38) + 0.92 * drive, 1.05 * follow, 1.15 * follow)

    f.P.add('leg_far', r=5.2 * hit_a + 6.4 * hit_b)
    f.P.add('leg_far_mid', r=-3.0 * hit_a - 3.8 * hit_b)
    f.P.add('leg_near', r=4.8 * hit_a + 7.2 * hit_b)
    f.P.add('leg_near_mid', r=-2.8 * hit_a - 4.2 * hit_b)

    recoil_sw = -0.35 * bump(t, 0.92, 1.14, 1.44)
    pendants(f, 0.92 * drive + recoil_sw, 1.08 * follow + recoil_sw, 1.18 * follow + recoil_sw,
             near_offset=0.12 * hit_b)
    f.P.add('eye_near', sy=-0.22 * bump(t, 0.34, 0.56, 0.78))
    return f


def hurt(t):
    f = frame(t, 'hurt')
    # Weightful knockback stagger + asymmetric 3-plane wing jolt + crisp recovery beat.
    recoil = key(t, (0.00, 0), (0.08, 1.0), (0.17, 0.74), (0.34, -0.22), (0.50, 0.06), (0.68, 0))
    follow = bump(t, 0.05, 0.21, 0.62)
    f.P.add('thorax', x=64 * recoil, y=-15 * recoil + 10 * bump(t, 0.28, 0.44, 0.64), r=-10.8 * recoil)
    f.P.add('neck', r=-2.4 * recoil, sy=-0.022 * follow)
    f.P.add('head', r=-6.2 * recoil)

    nu = key(t, (0.00, 0), (0.09, 0.84), (0.28, -0.66), (0.48, 0.24), (0.68, 0))
    fu = key(t, (0.00, 0), (0.10, -0.48), (0.30, 0.52), (0.49, -0.20), (0.68, 0))
    hu = key(t, (0.00, 0), (0.14, 0.72), (0.34, -0.54), (0.53, 0.18), (0.68, 0))
    wings(f, nu, fu, hu, nu * 1.1, nu * 1.2, fu * 1.1, fu * 1.2, hu * 1.1, hu * 1.2)

    abdomen(f, -0.78 * recoil, -0.82 * follow, -0.88 * follow)
    feelers(f, -1.05 * recoil, -0.92 * follow, -0.98 * follow)
    f.P.add('leg_far', r=-4.8 * follow)
    f.P.add('leg_near', r=-5.4 * follow)
    pendants(f, -1.12 * recoil, -1.02 * follow, -1.08 * follow)

    blink = bump(t, 0.01, 0.095, 0.38)
    f.P.add('eye_near', sy=-0.46 * blink)
    f.P.add('eye_far', sy=-0.42 * blink)
    return f


def fallen(f, weight):
    """Graceful draped matriarch rest pose via natural wing rotation (min_sy >= 0.86!)."""
    f.P.add('thorax', y=-192 * weight, r=18.0 * weight)
    f.P.add('neck', r=1.5 * weight, sy=-0.030 * weight)
    f.P.add('head', r=1.8 * weight)
    f.P.add('leg_far', r=5.2 * weight)
    f.P.add('leg_far_mid', r=-2.6 * weight)
    f.P.add('leg_near', r=6.0 * weight)
    f.P.add('leg_near_mid', r=-3.0 * weight)

    f.P.add('abdomen', r=6.2 * weight)
    f.P.add('abdomen_mid', r=3.2 * weight)
    f.P.add('abdomen_tip', r=2.0 * weight)

    # Feathery antennae droop softly forward-down (respecting body-mesh Gaussian blend near tip).
    f.P.add('antenna_far', r=4.6 * weight)
    f.P.add('antenna_far_mid', r=2.5 * weight)
    f.P.add('antenna_far_tip', r=2.0 * weight)
    f.P.add('antenna_near', r=3.6 * weight)
    f.P.add('antenna_near_mid', r=1.8 * weight)
    f.P.add('antenna_near_tip', r=1.2 * weight)

    # All three wing planes drape gracefully downward via rotation (no flat scale crush!).
    f.P.add('wing_far', r=25.0 * weight, sx=0.04 * weight, sy=-0.11 * weight)
    f.P.add('wing_far_mid', r=10.2 * weight)
    f.P.add('wing_far_tip', r=12.5 * weight)

    f.P.add('wing_near', r=-25.5 * weight, sx=0.04 * weight, sy=-0.12 * weight)
    f.P.add('wing_near_mid', r=-10.5 * weight)
    f.P.add('wing_near_tip', r=-13.2 * weight)

    f.P.add('wing_hind', r=-16.0 * weight, sx=0.03 * weight, sy=-0.10 * weight)
    f.P.add('wing_hind_mid', r=-7.5 * weight)
    f.P.add('wing_hind_tip', r=-9.5 * weight)

    # Cocoons & tail silk drape softly sideways along the ground.
    for name, base_r in (('silk_a', 18.0), ('silk_b', 20.0)):
        f.P.add(name, r=base_r * weight, sy=-0.09 * weight)
        f.P.add(name + '_mid', r=10.5 * weight)
        f.P.add(name + '_tip', r=8.5 * weight)
    f.P.add('tail', r=-7.5 * weight, sy=-0.08 * weight)
    f.P.add('tail_mid', r=-5.5 * weight)
    f.P.add('tail_tip', r=-5.0 * weight)

    f.P.add('eye_near', sy=-0.46 * weight)
    f.P.add('eye_far', sy=-0.42 * weight)


def die(t):
    f = frame(t, 'die')
    # Startled spasm -> heavy velvet leaf-glide descent -> cushioned bounce at land=1.32s!
    drop = key(t, (0.00, 0.0), (0.24, 0.0), (0.58, 0.34), (0.96, 0.72),
               (1.32, 1.035), (1.46, 0.945), (1.62, 1.00), (1.75, 1.00))
    fallen(f, drop)

    flinch = bump(t, 0.0, 0.12, 0.36)
    sway_env = hold(t, 0.20, 0.42, 1.04, 1.32)
    rock = math.sin(TAU * (t - 0.20) / 0.76) * sway_env
    falter = bump(t, 0.50, 0.68, 0.94)
    settle = bump(t, 1.30, 1.43, 1.68)

    f.P.add('thorax',
            x=26 * flinch + 24 * rock,
            y=28 * flinch + 10 * falter,
            r=-9.5 * flinch - 7.8 * rock)
    f.P.add('head', r=-5.2 * flinch + 3.8 * settle)

    w_spasm = 0.62 * flinch + 0.46 * falter - 0.14 * settle
    f.P.add('wing_far', r=-11.0 * w_spasm)
    f.P.add('wing_near', r=10.5 * w_spasm + 4.0 * rock)
    f.P.add('wing_hind', r=8.0 * w_spasm + 3.0 * bump(t, 1.28, 1.44, 1.70))
    f.P.add('wing_far_mid', r=-5.2 * falter + 3.4 * settle)
    f.P.add('wing_far_tip', r=-7.2 * falter + 4.8 * settle)
    f.P.add('wing_near_mid', r=5.2 * falter - 3.4 * settle)
    f.P.add('wing_near_tip', r=7.2 * falter - 4.8 * settle)

    feelers(f, -0.68 * flinch - 0.32 * rock, -0.52 * flinch, -0.45 * flinch)
    pendants(f, -0.65 * flinch - 0.58 * rock + 0.24 * settle,
             -0.48 * flinch - 0.66 * rock + 0.32 * settle,
             -0.38 * flinch - 0.72 * rock + 0.36 * settle)

    f.tint = _lerp_tint(ease(seg(t, 0.72, 1.60)))
    return f


def revive(t):
    f = frame(t, 'revive')
    # Wake shudder -> unfold velvet wings tall -> powerful launching downstroke -> hover!
    h = 1.0 - key(t, (0.00, 0.0), (0.30, 0.0), (0.64, 0.26), (1.06, 0.90),
                  (1.26, 1.025), (1.46, 1.00), (1.60, 1.00))
    fallen(f, h)

    shudder = math.sin(TAU * t * 6.5) * bump(t, 0.06, 0.26, 0.50)
    gather = bump(t, 0.30, 0.66, 0.96)
    lift = bump(t, 0.76, 1.06, 1.44)
    shake = math.sin(TAU * t * 5.2) * bump(t, 0.44, 0.66, 0.90)

    f.P.add('thorax',
            x=6 * shudder - 16 * lift,
            y=28 * lift + 8 * bump(t, 1.08, 1.28, 1.54),
            r=2.2 * shudder - 7.0 * gather + 4.8 * lift)
    f.P.add('head', r=-4.0 * gather + 2.8 * lift + 1.8 * shudder)

    up_w = 0.85 * gather - 0.94 * lift + 0.12 * shake
    mid_w = 0.78 * bump(t, 0.38, 0.72, 1.02) - 0.90 * bump(t, 0.82, 1.12, 1.48) + 0.20 * shake
    f.P.add('wing_far', r=-13.0 * up_w)
    f.P.add('wing_near', r=12.5 * up_w)
    f.P.add('wing_hind', r=8.5 * mid_w)
    f.P.add('wing_far_mid', r=-4.8 * mid_w)
    f.P.add('wing_far_tip', r=-7.0 * mid_w)
    f.P.add('wing_near_mid', r=4.8 * mid_w)
    f.P.add('wing_near_tip', r=7.0 * mid_w)

    feelers(f, -0.45 * gather + 0.50 * lift, 0.42 * lift, 0.48 * lift)
    pendants(f, -0.35 * gather + 0.62 * lift, 0.58 * bump(t, 0.84, 1.14, 1.52),
             0.64 * bump(t, 0.88, 1.18, 1.56))

    f.tint = _lerp_tint(1.0 - ease(seg(t, 0.26, 0.98)))
    return f


def summon(t):
    f = frame(t, 'summon')
    # Majestic gliding descent from upper-right -> pitching braking flare -> poised hover.
    arrive = 1.0 - ease(seg(t, 0.0, 1.16))
    flare = bump(t, 0.36, 0.68, 1.20)
    balance = bump(t, 0.86, 1.10, 1.44)
    f.P.add('thorax',
            x=122 * arrive - 16 * flare,
            y=112 * arrive + 16 * balance,
            r=6.0 * arrive - 7.8 * flare + 2.2 * balance)
    f.P.add('head', r=-3.4 * arrive + 4.0 * flare)

    nu = 0.58 * arrive - 0.96 * flare + 0.50 * bump(t, 0.72, 0.92, 1.14) - 0.30 * balance
    fu = 0.52 * arrive - 0.88 * bump(t, 0.40, 0.72, 1.24) + 0.44 * bump(t, 0.76, 0.96, 1.18) - 0.25 * balance
    hu = 0.45 * arrive - 0.90 * bump(t, 0.46, 0.78, 1.30) - 0.26 * bump(t, 0.92, 1.16, 1.46)
    nm = 0.46 * arrive - 0.86 * bump(t, 0.45, 0.76, 1.28) - 0.32 * bump(t, 0.92, 1.16, 1.46)
    wings(f, nu, fu, hu, nm, nm * 1.15, nm, nm * 1.15, hu, hu * 1.12, cup=0.52 * flare)

    abdomen(f, 0.68 * arrive - 0.52 * flare, 0.58 * arrive - 0.42 * flare, 0.50 * arrive - 0.36 * flare)
    feelers(f, 0.62 * arrive - 0.42 * flare, 0.56 * arrive - 0.38 * flare, 0.50 * arrive - 0.34 * flare)
    fade = 1.0 - ease(seg(t, 1.32, 1.50))
    pendants(f, (0.95 * arrive - 0.48 * bump(t, 0.58, 0.88, 1.36)) * fade,
             (0.88 * arrive - 0.56 * bump(t, 0.64, 0.94, 1.40)) * fade,
             (0.82 * arrive - 0.62 * bump(t, 0.70, 1.00, 1.44)) * fade)

    f.tint = _lerp_tint(1.0 - ease(seg(t, 0.0, 0.56)), target=(0.84, 0.87, 0.94, 1.0))
    return f


def power_up(t):
    f = frame(t, 'power_up')
    # Stately dip -> soaring grand wings-spread matriarch display -> poised descent!
    dip = bump(t, 0.0, 0.20, 0.40)
    rise = key(t, (0.00, 0), (0.20, -0.22), (0.54, 1.04), (0.78, 0.94), (1.10, 0.12), (1.35, 0))
    display = bump(t, 0.40, 0.72, 1.20)
    trill = math.sin(TAU * t * 6.2) * bump(t, 0.32, 0.60, 1.02)

    f.P.add('thorax', y=48 * rise, r=3.8 * dip - 8.2 * rise + 2.4 * display)
    f.P.add('neck', sx=0.022 * display, sy=0.032 * rise)
    f.P.add('head', r=2.8 * rise - 1.8 * dip)
    abdomen(f, -0.68 * rise + 0.38 * display, -0.52 * rise + 0.42 * display,
            -0.40 * rise + 0.46 * display, breathing=1.15 * bump(t, 0.24, 0.58, 1.10))

    nu = key(t, (0.00, 0), (0.20, -0.44), (0.48, 1.16), (0.76, -0.76), (1.06, 0.28), (1.35, 0))
    fu = key(t, (0.00, 0), (0.21, -0.38), (0.51, 1.12), (0.79, -0.72), (1.09, 0.24), (1.35, 0))
    hu = key(t, (0.00, 0), (0.24, -0.32), (0.56, 0.96), (0.84, -0.78), (1.13, 0.20), (1.35, 0))
    nm = key(t, (0.00, 0), (0.25, -0.36), (0.55, 1.10), (0.83, -0.82), (1.12, 0.22), (1.35, 0))
    wings(f, nu, fu, hu, nm, nm * 1.12, nm, nm * 1.12, hu, hu * 1.10, cup=0.42 * display)

    feelers(f, 0.72 * rise - 0.22 * trill, 0.65 * rise + 0.28 * trill, 0.60 * rise - 0.32 * trill)
    # Present both silk cocoons gracefully outward (compatible span for bridge_silk).
    f.P.add('leg_far', r=-5.8 * rise + 2.4 * display)
    f.P.add('leg_far_mid', r=3.2 * rise)
    f.P.add('leg_near', r=-2.5 * rise + 5.2 * display)
    f.P.add('leg_near_mid', r=-2.4 * display)

    f.P.add('silk_a', r=-7.5 * display + 2.2 * trill, sy=0.04 * rise)
    f.P.add('silk_a_tip', r=-5.5 * display - 2.6 * trill)
    f.P.add('silk_b', r=7.5 * display - 2.2 * trill, sy=0.04 * rise)
    f.P.add('silk_b_tip', r=5.5 * display + 2.6 * trill)
    f.P.add('tail', r=6.5 * display, sy=0.03 * rise)
    f.P.add('tail_tip', r=8.0 * display + 2.4 * trill)
    return f


FUNCS = {name: globals()[name] for name in ANIMS if name != 'idle_loop'}
FUNCS['idle_loop'] = idle
