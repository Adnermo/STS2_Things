"""V3 Master-Craft Silk Moth: tight anchored hover power, deep multi-joint wing whip,
and bespoke shot-wing asymmetric stall-drop + dead-insect leg curl death."""
import math
from rigutil import Frame, TAU, key, bump, hold, seg, ease, ease_in, ease_out, kick

ANIMS = {
    'idle_loop': (4.0, True),
    'attack': (1.20, False),
    'cast': (1.55, False),
    'flutter': (1.30, False),
    'hurt': (.58, False),
    'die': (1.55, False),
    'revive': (1.4, False),
    'summon': (1.4, False),
    'power_up': (1.2, False),
}
EVENTS = {
    'attack': [('swoop_contact', .48)],
    'cast': [('silk_release', .62)],
    'flutter': [('wing_hit', .42), ('wing_hit', .67)],
    'die': [('land', 1.15)],
}

ASH_TINT = (0.70, 0.72, 0.78, 1.0)


def _softpos(v, k=1.2):
    """Smooth C1 approximation of max(0, v) that equals 0 cleanly at v = 0."""
    return 0.5 * (v + math.sqrt(v * v + k * k) - k)


def _lerp_tint(w, target=ASH_TINT):
    return tuple(1.0 + (c - 1.0) * w for c in target)


def flap_cycle(t, period=0.8, delay=0.0):
    """True asymmetric cave-moth wingbeat: slow poised upstroke, brisk downstroke, brief glide.

    Positive = wings raised high overhead; negative = wings swept wide/downward.
    """
    q = ((t - delay) % period) / period
    return key(
        q,
        (0.00, -0.08),
        (0.24,  0.46),
        (0.46,  1.05),
        (0.52,  0.98),
        (0.69, -1.00),
        (0.78, -0.76),
        (0.90, -0.28),
        (1.00, -0.08),
    )


def lift_cycle(t, period=0.8, delay=0.0):
    """Body vertical lift phase-lagged behind the power downstroke (q=0.52..0.69)."""
    q = ((t - delay) % period) / period
    return key(
        q,
        (0.00,  0.16),
        (0.25, -0.52),
        (0.50, -1.00),
        (0.66,  0.14),
        (0.80,  1.00),
        (0.92,  0.56),
        (1.00,  0.16),
    )


def wing_tuck(f, rf, rn):
    """Micro-tuck wing roots behind the overlapping body silhouette along cut seams.

    MUST be called once with the exact total wing_far / wing_near root rotations (rf, rn).
    """
    # wing_far: rf < 0 raises overhead; rf > 0 drops down-left.
    f_up = _softpos(-rf)
    f_dn = _softpos(rf)
    f.P.add('wing_far', x=-0.95 * f_up - 0.22 * f_dn, y=-1.30 * f_up - 0.85 * f_dn)
    # wing_near: rn > 0 raises overhead; rn < 0 drops down-right.
    n_up = _softpos(rn)
    n_dn = _softpos(-rn)
    f.P.add('wing_near', x=-0.88 * n_up - 0.78 * n_dn, y=-0.30 * n_up + 0.18 * n_dn)


def wings(f, near_up, far_up=None, near_mid=None, near_tip=None,
          far_mid=None, far_tip=None, cup=0.0):
    """Flexible rag wings driven by multi-joint rotation & whip lag (|sy-1| <= 0.06, |sx-1| <= 0.07).

    up > 0 raises wings overhead; up < 0 drives wings down/wide.
    """
    far_up = near_up if far_up is None else far_up
    near_mid = near_up if near_mid is None else near_mid
    near_tip = near_mid if near_tip is None else near_tip
    far_mid = far_up if far_mid is None else far_mid
    far_tip = far_mid if far_mid is None else far_tip

    rf = -17.8 * far_up
    rn = 16.2 * near_up
    f.P.add('wing_far', r=rf, sx=-0.045 * far_up, sy=0.015 * far_up)
    f.P.add('wing_near', r=rn, sx=-0.050 * near_up, sy=0.018 * near_up)
    wing_tuck(f, rf, rn)

    f.P.add('wing_far_mid', r=-8.6 * far_mid, sy=-0.018 * cup)
    f.P.add('wing_far_tip', r=-12.8 * far_tip, sy=-0.022 * cup)
    f.P.add('wing_near_mid', r=8.2 * near_mid, sy=-0.018 * cup)
    f.P.add('wing_near_tip', r=12.4 * near_tip, sy=-0.022 * cup)


def idle_silk(f, t, amount=1.0, period=4.0):
    """Graceful trailing silk pendulums coupled to flap gusts and lateral drift."""
    for i, n in enumerate(('silk_a', 'silk_b', 'silk_c')):
        ph = 0.55 + i * 0.62
        sway = math.sin(TAU * t / period - ph)
        gust = lift_cycle(t, 0.8, 0.10 + i * 0.065)
        tip_sway = math.sin(TAU * t / period - (ph + 0.78))
        tip_gust = lift_cycle(t, 0.8, 0.23 + i * 0.065)
        f.P.add(n, r=amount * (5.2 * sway + 4.0 * gust))
        f.P.add(n + '_tip', r=amount * (7.5 * tip_sway + 5.8 * tip_gust))


def idle(t):
    f = Frame()
    # 5 agile asymmetric beats per 4.00s (period=0.80s, 1.5x brisker than Great Silk Moth).
    p = 0.8
    amp = 1.0 + 0.095 * math.sin(TAU * t / 4.0) + 0.05 * math.sin(TAU * t / 2.0 - 0.5)
    nu = flap_cycle(t, p, 0.000) * amp
    fu = flap_cycle(t, p, 0.042) * amp
    nm = flap_cycle(t, p, 0.074) * amp
    nt = flap_cycle(t, p, 0.132) * amp
    fm = flap_cycle(t, p, 0.116) * amp
    ft = flap_cycle(t, p, 0.174) * amp
    cup = 0.45 * max(0.0, nm - nu) - 0.18 * max(0.0, nu - nm)
    wings(f, nu, fu, nm, nt, fm, ft, cup=cup)

    # Poised buoyant hover (tight horizontal drift dx ~22px, zero thorax scale).
    lift = lift_cycle(t, p, 0.0)
    slow_y = math.sin(TAU * t / 4.0 - 0.35)
    fig_x = 9.0 * math.sin(TAU * t / 4.0) + 3.2 * math.sin(TAU * t / 2.0 + 0.6)
    pitch = 2.8 * (nu - nm) + 1.5 * math.sin(TAU * t / 4.0 + 0.45)
    f.P.add('thorax', x=fig_x, y=15.0 * lift + 8.0 * slow_y, r=pitch)

    breath = math.sin(TAU * t / 2.0 - 0.4)
    f.P.add('abdomen', r=5.2 * lift_cycle(t, p, 0.14) + 2.8 * breath,
            sx=0.018 * breath, sy=-0.014 * breath)

    # Curious mid-loop head tilt with crisp gaze stabilization.
    glance = bump(t, 1.48, 2.12, 2.86)
    f.P.add('head', r=-0.55 * pitch + 2.6 * math.sin(TAU * t / 4.0 - 0.6) + 4.8 * glance)

    # Expressive counter-sweeping antennae + alert perk during glance.
    perk = math.sin(TAU * t * 3.0) * glance
    f.P.add('antenna_far', r=6.8 * math.sin(TAU * t / 2.0 - 0.5) - 3.2 * lift + 2.6 * perk)
    f.P.add('antenna_near', r=-6.2 * math.sin(TAU * t / 2.0 - 0.95) - 3.6 * lift - 3.0 * perk)

    # Delicate dangling legs flexing on lift + nimble silk pluck around t=2.0s.
    pluck = bump(t, 1.72, 2.08, 2.52)
    f.P.add('leg_far', r=3.6 * lift_cycle(t, p, 0.10) - 4.2 * pluck)
    f.P.add('leg_near', r=4.2 * lift_cycle(t, p, 0.13) + 4.8 * pluck)

    # Asymmetric blink (far eye leads near eye slightly).
    f.P.add('eye_far', sy=-0.50 * bump(t, 2.44, 2.55, 2.74))
    f.P.add('eye_near', sy=-0.54 * bump(t, 2.47, 2.58, 2.78))

    idle_silk(f, t, amount=1.0, period=4.0)
    return f


def attack(t):
    f = Frame()
    # V3 anchored predatory lash (thorax dx ~88px <= 95px, down from 221px!).
    # High-coiled poise -> explosive asymmetric wing snap @ 0.48s -> hitstop tremor -> climbing brake.
    tx = key(t, (0.00, 0), (0.14, 17), (0.26, 26), (0.37, -20),
             (0.48, -60), (0.56, -57), (0.75, -24), (0.97, 8), (1.20, 0))
    ty = key(t, (0.00, 0), (0.15, 20), (0.26, 30), (0.39, -4),
             (0.48, -26), (0.55, -28), (0.76, 10), (0.94, 16), (1.20, 0))
    tr = key(t, (0.00, 0), (0.24, -11.8), (0.31, -9.6), (0.48, 14.5),
             (0.56, 13.4), (0.78, -6.2), (1.00, 1.8), (1.20, 0))
    shiver = 1.6 * kick(t, 0.48, 13.5, 15.0) * (1.0 - ease(seg(t, 0.56, 0.64)))
    f.P.add('thorax', x=tx + shiver, y=ty, r=tr)

    # Massive asymmetric wing sweep with deep multi-joint cloth whip into 0.48s!
    def w_near(tt):
        return key(tt, (0.00, 0.0), (0.24, 1.28), (0.31, 1.18), (0.48, -1.26),
                   (0.57, -1.08), (0.77, 0.90), (0.97, -0.48), (1.12, 0.08), (1.20, 0.0))

    def w_far(tt):
        return key(tt, (0.00, 0.0), (0.22, 1.16), (0.30, 1.24), (0.47, -1.12),
                   (0.57, -0.96), (0.78, 0.82), (0.98, -0.42), (1.12, 0.06), (1.20, 0.0))

    fade_u = 1.0 - ease(seg(t, 1.10, 1.20))
    fade_m = 1.0 - ease(seg(t, 1.08, 1.20))
    fade_t = 1.0 - ease(seg(t, 1.05, 1.20))
    nu = w_near(t)
    fu = w_far(max(0.0, t - 0.036)) * fade_u
    nm = w_near(max(0.0, t - 0.078)) * fade_m
    nt = w_near(max(0.0, t - 0.138)) * fade_t
    fm = w_far(max(0.0, t - 0.106)) * fade_m
    ft = w_far(max(0.0, t - 0.164)) * fade_t
    cup = 0.88 * bump(t, 0.29, 0.45, 0.64)
    wings(f, nu, fu, nm, nt, fm, ft, cup=cup)

    # Fierce spine counter-arch, darting head lead, forward-reaching raking legs!
    dive = key(t, (0.00, 0), (0.27, 0), (0.48, 1.0), (0.57, 0.92), (0.86, -0.16), (1.20, 0))
    wind = hold(t, 0.0, 0.22, 0.28, 0.44)
    rake = bump(t, 0.30, 0.47, 0.66)
    tuck_out = bump(t, 0.56, 0.74, 1.08)

    f.P.add('head', r=6.8 * wind + 4.2 * dive - 3.4 * bump(t, 0.66, 0.82, 1.10), x=-7 * dive)
    f.P.add('abdomen', r=-8.6 * wind + 11.8 * dive - 3.5 * bump(t, 0.70, 0.88, 1.18),
            sx=0.042 * wind - 0.030 * dive, sy=-0.025 * wind + 0.020 * dive)
    f.P.add('antenna_far', r=6.5 * wind - 14.2 * bump(t, 0.31, 0.51, 0.96))
    f.P.add('antenna_near', r=7.5 * wind - 16.5 * bump(t, 0.30, 0.49, 0.98))

    # Legs coil tucked on windup (+r), lash forward-left (-r) reaching for the strike, then trail back (+r)!
    f.P.add('leg_far', r=5.5 * wind - 10.5 * rake + 8.5 * tuck_out)
    f.P.add('leg_near', r=6.5 * wind - 12.0 * rake + 10.0 * tuck_out)
    f.P.add('eye_near', sy=-0.30 * bump(t, 0.28, 0.46, 0.64))
    f.P.add('eye_far', sy=-0.26 * bump(t, 0.28, 0.46, 0.64))

    # Silk ribbons lag forward on windup, then stream sharply right (+r) in whip slipstream!
    for i, n in enumerate(('silk_a', 'silk_b', 'silk_c')):
        dt = i * 0.030
        stream = key(t - dt, (0.00, 0), (0.25, -0.54), (0.34, 0.18),
                     (0.50, 1.24), (0.63, 1.04), (0.91, -0.42), (1.16, 0))
        tip_st = key(t - dt - 0.065, (0.00, 0), (0.24, -0.45),
                     (0.53, 1.32), (0.67, 1.12), (0.95, -0.48), (1.16, 0))
        fade = 1.0 - ease(seg(t, 1.08, 1.20))
        f.P.add(n, r=(20.5 + i * 2.5) * stream * fade)
        f.P.add(n + '_tip', r=(17.5 + i * 2.2) * tip_st * fade)
    return f


def cast(t):
    f = Frame()
    # V3 hovering silk-weave (thorax dx ~36px <= 42px):
    # rise & coil taut -> alternating wing dust shimmer -> snap forward leg flick @ 0.62s!
    gather = key(t, (0.00, 0), (0.24, 0.86), (0.45, 1.02), (0.56, 0.34), (0.66, 0), (1.55, 0))
    release = key(t, (0.00, 0), (0.46, 0), (0.62, 1.0), (0.71, 0.82), (0.98, -0.18), (1.55, 0))
    recoil = bump(t, 0.66, 0.86, 1.30)
    shimmer = math.sin(TAU * t * 3.8) * hold(t, 0.12, 0.28, 0.44, 0.56)

    f.P.add('thorax',
            x=18 * gather - 17 * release + 14 * recoil,
            y=34 * gather - 10 * release + 14 * recoil,
            r=-9.5 * gather + 8.5 * release - 5.0 * recoil)
    f.P.add('head', r=5.2 * gather + 5.8 * release - 3.2 * recoil)
    f.P.add('abdomen', r=-10.2 * gather + 9.2 * release - 3.0 * recoil,
            sx=0.055 * gather - 0.032 * release,
            sy=-0.036 * gather + 0.026 * release)

    # Wings shimmer counter-phase overhead during weave, then snap wide down on 0.62s!
    def w_cast(tt, phase_sign=1.0):
        g = key(tt, (0.00, 0), (0.26, 0.96), (0.46, 1.14), (0.62, -1.06),
                (0.75, -0.74), (1.02, 0.48), (1.28, -0.16), (1.55, 0))
        return g + phase_sign * 0.18 * math.sin(TAU * tt * 3.8) * hold(tt, 0.12, 0.26, 0.43, 0.55)

    nu = w_cast(t, 1.0)
    fu = w_cast(max(0.0, t - 0.038), -1.0) * (1.0 - ease(seg(t, 1.42, 1.55)))
    nm = w_cast(max(0.0, t - 0.082), 1.0) * (1.0 - ease(seg(t, 1.40, 1.55)))
    nt = w_cast(max(0.0, t - 0.145), 1.0) * (1.0 - ease(seg(t, 1.38, 1.55)))
    fm = w_cast(max(0.0, t - 0.112), -1.0) * (1.0 - ease(seg(t, 1.40, 1.55)))
    ft = w_cast(max(0.0, t - 0.172), -1.0) * (1.0 - ease(seg(t, 1.38, 1.55)))
    wings(f, nu, fu, nm, nt, fm, ft, cup=0.68 * release)

    # Legs pull threads taut inward (+r), pluck asynchronously, then flick sharply forward (-r) at 0.62s!
    f.P.add('leg_far', r=7.5 * gather - 13.5 * release + 2.8 * shimmer)
    f.P.add('leg_near', r=9.5 * gather - 15.5 * release - 2.8 * shimmer)
    f.P.add('antenna_far', r=7.2 * gather - 12.2 * release + 3.2 * shimmer)
    f.P.add('antenna_near', r=8.5 * gather - 14.0 * release - 3.2 * shimmer)
    f.P.add('eye_near', sy=-0.30 * bump(t, 0.14, 0.34, 0.56))
    f.P.add('eye_far', sy=-0.26 * bump(t, 0.14, 0.34, 0.56))

    # Silk ribbons pull taut inward on gather, whip forward-out then ripple in 3 damped waves!
    for i, n in enumerate(('silk_a', 'silk_b', 'silk_c')):
        fan = (i - 1) * 6.8
        ripple = kick(t, 0.62 + i * 0.042, 2.5, 3.0) * (1.0 - ease(seg(t, 1.28, 1.55)))
        root_scale = 0.72 if i == 0 else 1.0
        f.P.add(n, r=((-11.5 - i * 2.0) * gather + fan * gather + 19.5 * release + 11.0 * ripple) * root_scale,
                sy=-0.045 * gather + 0.025 * release)
        f.P.add(n + '_tip', r=-11.0 * gather + 23.0 * bump(t, 0.53, 0.72, 1.08) + 16.5 * ripple)
    return f


def flutter(t):
    f = Frame()
    # V3 anchored dual-gust hover bursts @ 0.42s & 0.67s (thorax dx ~50px <= 55px, down from 130px!).
    tx = key(t, (0.00, 0), (0.24, 16), (0.42, -26), (0.55, -4),
             (0.67, -34), (0.78, -23), (1.02, 8), (1.30, 0))
    ty = key(t, (0.00, 0), (0.24, 28), (0.40, -10), (0.47, 13),
             (0.55, 26), (0.65, -14), (0.75, 19), (1.02, 10), (1.30, 0))
    tr = key(t, (0.00, 0), (0.24, -9.6), (0.42, 9.2), (0.55, -7.4),
             (0.67, 12.6), (0.80, 7.2), (1.04, -3.2), (1.30, 0))
    f.P.add('thorax', x=tx, y=ty, r=tr)

    def w_flut(tt):
        return key(tt, (0.00, 0.0), (0.25, 1.30), (0.42, -1.26),
                   (0.55, 1.22), (0.67, -1.34), (0.80, -0.80),
                   (0.98, 0.56), (1.16, -0.15), (1.30, 0.0))

    nu = w_flut(t)
    fu = w_flut(max(0.0, t - 0.032)) * (1.0 - ease(seg(t, 1.20, 1.30)))
    nm = w_flut(max(0.0, t - 0.070)) * (1.0 - ease(seg(t, 1.18, 1.30)))
    nt = w_flut(max(0.0, t - 0.122)) * (1.0 - ease(seg(t, 1.15, 1.30)))
    fm = w_flut(max(0.0, t - 0.098)) * (1.0 - ease(seg(t, 1.18, 1.30)))
    ft = w_flut(max(0.0, t - 0.148)) * (1.0 - ease(seg(t, 1.15, 1.30)))
    gust_a = bump(t, 0.28, 0.42, 0.55)
    gust_b = bump(t, 0.55, 0.67, 0.88)
    drive = gust_a + 1.18 * gust_b
    wings(f, nu, fu, nm, nt, fm, ft, cup=0.78 * min(1.2, drive))

    f.P.add('head', r=4.2 * gust_a + 5.6 * gust_b - 3.4 * bump(t, 0.45, 0.55, 0.65))
    f.P.add('abdomen', r=7.2 * gust_a + 9.8 * gust_b - 5.5 * bump(t, 0.0, 0.24, 0.36))
    f.P.add('antenna_far', r=-11.8 * gust_a - 14.5 * gust_b + 4.8 * bump(t, 0.0, 0.24, 0.36))
    f.P.add('antenna_near', r=-13.2 * gust_a - 16.0 * gust_b + 5.2 * bump(t, 0.0, 0.24, 0.36))
    f.P.add('leg_far', r=-4.5 * gust_a - 6.0 * gust_b + 7.5 * bump(t, 0.42, 0.52, 0.64) + 8.0 * bump(t, 0.68, 0.82, 1.08))
    f.P.add('leg_near', r=-5.2 * gust_a - 6.8 * gust_b + 8.5 * bump(t, 0.42, 0.52, 0.64) + 9.0 * bump(t, 0.68, 0.82, 1.08))
    f.P.add('eye_near', sy=-0.26 * bump(t, 0.34, 0.56, 0.78))

    for i, n in enumerate(('silk_a', 'silk_b', 'silk_c')):
        dt = i * 0.025
        wa = bump(t - dt, 0.30, 0.46, 0.62)
        wb = bump(t - dt, 0.56, 0.73, 1.02)
        tail_wave = kick(t, 0.72 + dt, 2.6, 4.0) * (1.0 - ease(seg(t, 1.10, 1.30)))
        fade = 1.0 - ease(seg(t, 1.20, 1.30))
        f.P.add(n, r=((18.0 + i * 2.2) * wa + (25.0 + i * 2.4) * wb + 8.0 * tail_wave) * fade)
        f.P.add(n + '_tip', r=((15.0 + i * 1.8) * bump(t - dt, 0.34, 0.51, 0.68)
                               + (21.0 + i * 2.0) * bump(t - dt, 0.60, 0.79, 1.12)
                               + 10.5 * tail_wave) * fade)
    return f


def hurt(t):
    f = Frame()
    # V3 startled mid-air knockback + strong asymmetric wing stagger (thorax dx ~36px <= 40px!).
    hit = key(t, (0.00, 0.0), (0.075, 1.0), (0.16, 0.72), (0.31, -0.24), (0.45, 0.08), (0.58, 0.0))
    dip = key(t, (0.00, 0.0), (0.07, 13.0), (0.19, -18.0), (0.37, 8.0), (0.58, 0.0))
    f.P.add('thorax', x=29 * hit, y=dip, r=-13.8 * hit)
    f.P.add('head', r=-9.6 * hit)
    f.P.add('abdomen', r=-9.2 * bump(t, 0.03, 0.14, 0.42) + 5.2 * bump(t, 0.25, 0.38, 0.56))

    # Asymmetric wing jolt: near wing blown high overhead, far wing shoved low, crisp recovery beat!
    nu = key(t, (0.00, 0.0), (0.08, 1.08), (0.24, -0.86), (0.41, 0.34), (0.58, 0.0))
    fu = key(t, (0.00, 0.0), (0.09, -0.72), (0.26, 0.72), (0.42, -0.28), (0.58, 0.0))
    nm = key(t, (0.00, 0.0), (0.12, 1.18), (0.29, -0.92), (0.45, 0.30), (0.58, 0.0))
    fm = key(t, (0.00, 0.0), (0.13, -0.78), (0.30, 0.68), (0.46, -0.25), (0.58, 0.0))
    wings(f, nu, fu, nm, nm * 1.15, fm, fm * 1.15)

    f.P.add('antenna_far', r=11.0 * hit)
    f.P.add('antenna_near', r=12.8 * hit)
    f.P.add('leg_far', r=9.5 * hit)
    f.P.add('leg_near', r=11.0 * hit)
    f.P.add('eye_near', sy=-0.54 * bump(t, 0.01, 0.09, 0.34))
    f.P.add('eye_far', sy=-0.50 * bump(t, 0.01, 0.09, 0.32))

    # Inertia swings silk trails LEFT (-r) when knocked RIGHT (+x).
    for i, n in enumerate(('silk_a', 'silk_b', 'silk_c')):
        sw = key(t - i * 0.015, (0.00, 0), (0.11, -1.0), (0.32, 0.66), (0.48, -0.20), (0.58, 0))
        f.P.add(n, r=(17.5 + i * 2.0) * sw)
        f.P.add(n + '_tip', r=(15.0 + i * 1.8) * key(t - i * 0.02, (0.00, 0), (0.15, -1.10), (0.36, 0.72), (0.56, 0)))
    return f


# Exact final resting parameters shared by die(1.55s) and revive(0.00s)
_REST = dict(
    ty=-224.0,
    tr=9.5,            # Natural low resting moth pitch on cave floor (|r| <= 12 deg!)
    abdomen_r=10.5,
    head_r=7.2,
    ant_far_r=-13.5,   # Out-of-sync broken/limp antennae: far curled weakly back
    ant_near_r=16.5,   # near slumped limply forward-down
    leg_far_r=11.5,    # Authentic dead-insect leg curl UPWARD/INWARD (+21 deg world; safe for body silk_a stub!)
    leg_near_r=22.5,   # (+32 deg world curled tightly beneath thorax!)
    # Unmistakable asymmetric draped resting wings (NOT symmetric V-shape!):
    # wing_far (shot wing) propped crookedly higher/back with mid/tip buckled limp forward!
    wf_r=-17.5, wf_mid_r=19.5, wf_tip_r=25.0, wf_sx=-0.04, wf_sy=-0.05,
    # wing_near (exhausted intact wing) slumps wide & lower forward across ground!
    wn_r=-36.5, wn_mid_r=-15.5, wn_tip_r=-19.5, wn_sx=0.03, wn_sy=-0.06,
    # Silk ribbons curled sideways along the cave floor
    silk=(('silk_a', 11.0, 32.0), ('silk_b', 17.5, 26.0), ('silk_c', 22.0, 30.0)),
    silk_sy=-0.05,
    eye_far_sy=-0.52,
    eye_near_sy=-0.56,
)


def die(t):
    """Bespoke V3 death (1.55s, land@1.15s): 折翼失速螺旋坠落 + 昆虫蜷足
    Beat 1 (0.00-0.28s): Shot-wing aerodynamic shock! wing_far IMMEDIATELY stalls & snaps crooked up-back
                         while wing_near whips desperately down (instant asymmetric silhouette!).
    Beat 2 (0.28-0.92s): Faltering asymmetric stall-drop! Rapid drop -> 1.5 desperate ragged half-beats
                         on wing_near giving a pathetic hover-catch & roll around 0.58s -> stall plunge.
    Beat 3 (1.08-1.34s): Soft crash touchdown @1.15s + cushioned micro-bounce + dead-insect leg curl
                         + out-of-sync antennae + asymmetric draped wings + delayed silk settle (+0.16s).
    Beat 4 (1.34-1.55s): One tiny poignant post-mortem twitch in wing_near_tip & antenna_near @1.40s.
    """
    f = Frame()
    R = _REST

    # Thorax trajectory: sharp shock hop -> rapid stall drop -> pathetic hover-catch @0.58s
    # -> final plunge -> touchdown @1.15s with soft micro-bounce -> dead still.
    tx = key(t,
             (0.00,  0.0),
             (0.11, 22.0),   # Shock recoil right
             (0.28, 14.0),
             (0.46, -12.0),  # First stall slip left
             (0.59, -22.0),  # wing_near desperate half-beat pushes briefly left
             (0.78,  10.0),  # Stalls out & rolls back right
             (0.98,  16.0),
             (1.15,  -2.0),  # Touchdown skitter
             (1.25,   2.0),
             (1.36,   0.0),
             (1.55,   0.0))
    ty = key(t,
             (0.00,    0.0),
             (0.11,   28.0),   # Shot-wing upward recoil hop
             (0.26,   16.0),
             (0.48, -124.0),   # Rapid stall drop (0.28-0.50s)
             (0.59,  -96.0),   # Brief pathetic hover-catch from wing_near desperate beat!
             (0.70, -108.0),
             (0.94, -176.0),   # Final stall plunge
             (1.15, -231.0),   # Touchdown impact @1.15s
             (1.24, -204.0),   # Soft cushioned micro-bounce
             (1.34, -225.5),
             (1.42, R['ty']),
             (1.55, R['ty']))
    tr = key(t,
             (0.00,   0.0),
             (0.11, -15.0),   # Sharp recoil pitch back
             (0.26,  -9.5),
             (0.46,  16.0),   # Nose pitches down in stall
             (0.59,  -9.5),   # Rocking roll upright during 0.58s hover-catch!
             (0.76,  13.5),   # Loses lift again
             (0.98,  18.0),   # Nose-down stall plunge
             (1.15,  14.8),   # Touchdown nod
             (1.25,   6.5),   # Cushioned rebound
             (1.36, R['tr']),
             (1.55, R['tr']))
    f.P.add('thorax', x=tx, y=ty, r=tr)

    # Post-mortem twitch @ 1.40s (ends cleanly before 1.50s so die(1.55) == revive(0.0))
    twitch = bump(t, 1.35, 1.405, 1.49)

    # WING_FAR (SHOT/BROKEN WING): IMMEDIATELY stalls & locks crooked upward-back (-r),
    # while mid & tip buckle forward-limp (+r) fluttering helplessly in upward rushing air!
    wf_r = key(t,
               (0.00,   0.0),
               (0.13, -27.5),  # Instant broken stall snap high-back!
               (0.28, -23.0),
               (0.49, -25.5),  # Jammed high during rapid fall
               (0.60, -18.5),  # Slight sag on hover-catch
               (0.78, -22.5),  # Pushed back up by falling air
               (1.06, -17.0),
               (1.15, -10.0),  # Impact jolt
               (1.24, -15.5),  # Micro-bounce judder
               (1.36, R['wf_r']),
               (1.55, R['wf_r']))
    wf_mid = key(t,
                 (0.00,  0.0),
                 (0.15, 11.5),  # Mid joint kinks broken forward right away!
                 (0.32, 16.5),
                 (0.52,  9.5),
                 (0.64, 17.5),
                 (0.88, 12.0),
                 (1.15, 18.5),
                 (1.25, 11.5),
                 (1.37, R['wf_mid_r']),
                 (1.55, R['wf_mid_r']))
    wf_tip = key(t,
                 (0.00,  0.0),
                 (0.17, 15.0),
                 (0.35, 22.0),
                 (0.54, 12.0),
                 (0.67, 23.0),
                 (0.92, 16.0),
                 (1.18, 23.5),
                 (1.27, 15.0),
                 (1.39, R['wf_tip_r']),
                 (1.55, R['wf_tip_r']))

    # WING_NEAR (INTACT DESPERATE WING):
    # Beat 1: whips down (-24) @0.17s while wing_far snaps UP -> stark asymmetry!
    # Beat 2: 1.5 ragged desperate half-beats:
    #   haul up (+23) @0.37s -> slam down (-29) @0.54s (powers 0.58s hover-catch!)
    #   weak final half-lift (+7) @0.73s -> gives out & drags limp into slump @1.15s!
    wn_r = key(t,
               (0.00,   0.0),
               (0.17, -23.5),  # Desperate shock whip DOWN!
               (0.37,  22.5),  # Desperate haul UP (beat 1)
               (0.54, -29.0),  # Ragged slap DOWN -> brief hover-catch!
               (0.73,   7.5),  # Weak pathetic 0.5 half-lift
               (0.90, -14.5),  # Stall failure, falls open
               (1.06, -18.0),  # Air buoys wing lightly during plunge
               (1.16, -30.5),  # Crash drape
               (1.24, -24.5),  # Cushion micro-bounce
               (1.35, R['wn_r']),
               (1.55, R['wn_r']))
    wn_mid = key(t,
                 (0.00,   0.0),
                 (0.22, -13.0),
                 (0.42,  14.5),
                 (0.59, -17.5),
                 (0.78,   5.0),
                 (0.96,  -6.5),
                 (1.18, -11.5),
                 (1.27,  -8.5),
                 (1.38, R['wn_mid_r']),
                 (1.55, R['wn_mid_r'])) + 3.2 * twitch
    wn_tip = key(t,
                 (0.00,   0.0),
                 (0.26, -17.5),
                 (0.46,  19.0),
                 (0.63, -21.5),
                 (0.82,   7.0),
                 (1.00,  -4.0),
                 (1.21, -13.5),
                 (1.30,  -9.5),
                 (1.40, R['wn_tip_r']),
                 (1.55, R['wn_tip_r'])) + 9.5 * twitch

    w_rest = ease(seg(t, 0.88, 1.36))
    f.P.add('wing_far', r=wf_r, sx=R['wf_sx'] * w_rest, sy=R['wf_sy'] * w_rest)
    f.P.add('wing_near', r=wn_r, sx=R['wn_sx'] * w_rest, sy=R['wn_sy'] * w_rest)
    wing_tuck(f, wf_r, wn_r)
    f.P.add('wing_far_mid', r=wf_mid)
    f.P.add('wing_far_tip', r=wf_tip)
    f.P.add('wing_near_mid', r=wn_mid)
    f.P.add('wing_near_tip', r=wn_tip)

    # Abdomen: recoils taut on shock, lifts in falling air, settles softly on crash.
    abd_r = key(t,
                (0.00,  0.0),
                (0.13, -10.5),
                (0.48,  12.0),
                (0.60,   3.0),
                (0.96,  14.0),
                (1.16,  13.5),
                (1.26,   7.5),
                (1.37, R['abdomen_r']),
                (1.55, R['abdomen_r']))
    f.P.add('abdomen', r=abd_r)

    # Head: jolts back on shot shock, strains up on 0.58s catch, bows limp onto ground.
    head_r = key(t,
                 (0.00,  0.0),
                 (0.11, -9.5),
                 (0.46,  5.5),
                 (0.60, -4.5),
                 (0.98,  8.5),
                 (1.16, 11.2),
                 (1.26,  4.5),
                 (1.38, R['head_r']),
                 (1.55, R['head_r']))
    f.P.add('head', r=head_r)

    # Authentic dead-insect leg curl (+r pulls legs UPWARD/INWARD tightly beneath thorax!).
    # Keep leg_far <= 12.6 deg to preserve clean positive triangle area around silk_a root stub in body mesh.
    leg_f = key(t,
                (0.00,  0.0),
                (0.13,  7.5),   # Startled spasm tuck
                (0.48, -3.5),   # Dangling slack in fall
                (0.60,  4.0),
                (0.92,  6.2),
                (1.14, 10.6),   # Curling inward on touchdown
                (1.24, 12.6),   # Tight insect death-curl overshoot (min_tri > 0.08)!
                (1.36, R['leg_far_r']),
                (1.55, R['leg_far_r']))
    leg_n = key(t,
                (0.00,  0.0),
                (0.15, 11.5),
                (0.50, -2.5),
                (0.62,  6.8),
                (0.95, 10.5),
                (1.16, 20.0),
                (1.26, 25.0),   # Tight insect curl slightly lagging far leg
                (1.38, R['leg_near_r']),
                (1.55, R['leg_near_r'])) - 2.6 * twitch
    f.P.add('leg_far', r=leg_f)
    f.P.add('leg_near', r=leg_n)

    # Out-of-sync curling antennae (far settles back first, near droops forward + twitches @1.40s).
    ant_f = key(t,
                (0.00,   0.0),
                (0.13, -12.0),
                (0.48, -16.5),
                (0.62,  -6.5),
                (0.96, -18.0),
                (1.18, -11.0),
                (1.29, R['ant_far_r']),
                (1.55, R['ant_far_r']))
    ant_n = key(t,
                (0.00,   0.0),
                (0.15,  10.5),
                (0.49, -11.0),
                (0.64,   4.0),
                (0.98,  -8.0),
                (1.18,  12.5),
                (1.27,  19.8),
                (1.36, R['ant_near_r']),
                (1.55, R['ant_near_r'])) - 6.4 * twitch
    f.P.add('antenna_far', r=ant_f)
    f.P.add('antenna_near', r=ant_n)

    # Silk ribbons billow UPWARD in falling slipstream, then settle lazily ~0.16s AFTER touchdown!
    silk_sy_w = ease(seg(t, 1.15, 1.40))
    for i, (n, br, tr_end) in enumerate(R['silk']):
        dt = i * 0.028
        # silk_a root stub sits inside body's Gaussian weight field (keep <= ~13 deg when leg_far ~12.6 deg)
        sc = 0.42 if i == 0 else 1.08
        sr = key(t - dt,
                 (0.00,   0.0),
                 (0.14, -15.0 * sc),  # Shock inertia swings left
                 (0.38,  23.0 * sc),  # Billows up-right in rapid fall slipstream!
                 (0.51,  32.0 * sc),
                 (0.63,  -6.0 * sc),  # Brief dip during 0.58s hover-catch
                 (0.88,  30.0 * sc),  # Streams upward again in final plunge
                 (1.12,  32.0 * sc),  # Still buoyed high right at touchdown!
                 (1.24,  24.0 * sc),  # Delayed float settle (+0.16s after 1.15s)
                 (1.36,  br),
                 (1.55,  br))
        st = key(t - dt - 0.04,
                 (0.00,   0.0),
                 (0.16, -16.0),
                 (0.42,  32.0),
                 (0.54,  44.0),       # Tips billow wildly aloft in drop!
                 (0.66, -10.0),
                 (0.92,  38.0),
                 (1.16,  44.0),       # Still aloft right at 1.15s touchdown
                 (1.29,  38.0),       # Drapes onto ground last (~1.31-1.42s)
                 (1.42,  tr_end),
                 (1.55,  tr_end))
        f.P.add(n, r=sr, sy=R['silk_sy'] * silk_sy_w)
        f.P.add(n + '_tip', r=st)

    # Asynchronous eyes: far winces shut first, near shuts weakly on plunge/landing.
    ef = key(t, (0.00, 0.0), (0.09, 0.85), (0.45, 0.45), (0.60, 0.30), (1.05, 0.90), (1.22, 1.0), (1.55, 1.0))
    en = key(t, (0.00, 0.0), (0.14, 0.78), (0.48, 0.35), (0.62, 0.22), (1.14, 0.85), (1.31, 1.0), (1.55, 1.0))
    f.P.add('eye_far', sy=R['eye_far_sy'] * ef)
    f.P.add('eye_near', sy=R['eye_near_sy'] * en)

    # Cool dusty moth-ash dim tint (reaches exact 1.0 by 1.46s).
    f.tint = _lerp_tint(ease(seg(t, 0.50, 1.46)), ASH_TINT)
    return f


def revive(t):
    """Exact match to die(1.55s) at t=0: twitch awake -> uncurl insect legs -> un-kink shot wing -> burst into hover."""
    f = Frame()
    R = _REST

    # h = 1.0 at t=0 (exact die end), smoothly returns to 0.0 at t=1.40.
    h_body = 1.0 - key(t, (0.00, 0.0), (0.30, 0.0), (0.60, 0.28), (0.95, 0.92),
                       (1.13, 1.03), (1.30, 1.00), (1.40, 1.00))
    h_leg = 1.0 - ease(seg(t, 0.18, 0.72))     # Uncurl dead-insect legs early before takeoff!
    h_wf = 1.0 - ease(seg(t, 0.24, 0.78))      # Un-kink broken wing_far
    h_wn = 1.0 - ease(seg(t, 0.20, 0.76))
    h_ant_n = 1.0 - ease(seg(t, 0.08, 0.62))
    h_ant_f = 1.0 - ease(seg(t, 0.14, 0.68))

    shudder = math.sin(TAU * t * 8.0) * bump(t, 0.05, 0.22, 0.44)
    gather = bump(t, 0.30, 0.58, 0.82)
    launch = bump(t, 0.66, 0.92, 1.24)
    shake = math.sin(TAU * t * 6.5) * bump(t, 0.38, 0.56, 0.76)

    f.P.add('thorax',
            x=5.0 * shudder - 12.0 * launch,
            y=R['ty'] * h_body + 24.0 * launch + 7.0 * bump(t, 0.96, 1.14, 1.36),
            r=R['tr'] * h_body + 2.4 * shudder - 8.2 * gather + 6.0 * launch)
    f.P.add('abdomen', r=R['abdomen_r'] * h_body - 6.0 * gather + 7.2 * launch)
    f.P.add('head', r=R['head_r'] * h_body - 5.2 * gather + 3.4 * launch + 2.2 * shudder)

    f.P.add('leg_far', r=R['leg_far_r'] * h_leg - 5.5 * gather + 4.5 * launch)
    f.P.add('leg_near', r=R['leg_near_r'] * h_leg - 6.5 * gather + 5.0 * launch + 2.0 * shudder)
    f.P.add('antenna_far', r=R['ant_far_r'] * h_ant_f + 4.0 * gather - 7.5 * launch + 2.5 * shudder)
    f.P.add('antenna_near', r=R['ant_near_r'] * h_ant_n + 4.5 * gather - 8.5 * launch - 3.0 * shudder)

    up_w = 0.96 * gather - 1.05 * launch + 0.16 * shake
    mid_w = 0.90 * bump(t, 0.35, 0.63, 0.87) - 0.98 * bump(t, 0.72, 0.97, 1.30) + 0.24 * shake
    rf = R['wf_r'] * h_wf - 14.5 * up_w
    rn = R['wn_r'] * h_wn + 14.0 * up_w
    f.P.add('wing_far', r=rf, sx=R['wf_sx'] * h_wf, sy=R['wf_sy'] * h_wf)
    f.P.add('wing_near', r=rn, sx=R['wn_sx'] * h_wn, sy=R['wn_sy'] * h_wn)
    wing_tuck(f, rf, rn)
    f.P.add('wing_far_mid', r=R['wf_mid_r'] * h_wf - 6.8 * mid_w)
    f.P.add('wing_far_tip', r=R['wf_tip_r'] * h_wf - 9.8 * mid_w)
    f.P.add('wing_near_mid', r=R['wn_mid_r'] * h_wn + 6.8 * mid_w)
    f.P.add('wing_near_tip', r=R['wn_tip_r'] * h_wn + 9.8 * mid_w)

    h_silk = 1.0 - ease(seg(t, 0.36, 1.02))
    for i, (n, br, tr_end) in enumerate(R['silk']):
        sc = 0.80 if i == 0 else 1.0
        f.P.add(n, r=br * h_silk + (-6.5 * gather + 12.5 * launch + 4.0 * shake) * sc,
                sy=R['silk_sy'] * h_silk)
        f.P.add(n + '_tip', r=tr_end * h_silk + 12.5 * bump(t, 0.74, 1.00, 1.36) + 6.5 * shake)

    ef = 1.0 - ease(seg(t, 0.14, 0.48))
    en = 1.0 - ease(seg(t, 0.20, 0.56))
    f.P.add('eye_far', sy=R['eye_far_sy'] * ef)
    f.P.add('eye_near', sy=R['eye_near_sy'] * en)

    f.tint = _lerp_tint(1.0 - ease(seg(t, 0.20, 0.88)), ASH_TINT)
    return f


def summon(t):
    f = Frame()
    # Graceful gliding arrival from upper-right (tighter horizontal slide, strong braking wing flare).
    arrive = 1.0 - ease(seg(t, 0.0, 1.08))
    flare = bump(t, 0.34, 0.62, 1.12)
    balance = bump(t, 0.78, 1.00, 1.34)
    f.P.add('thorax',
            x=76 * arrive - 10 * flare,
            y=96 * arrive + 12 * balance,
            r=7.2 * arrive - 9.2 * flare + 2.6 * balance)
    f.P.add('head', r=-4.5 * arrive + 5.2 * flare)
    f.P.add('abdomen', r=7.5 * arrive - 6.2 * flare)

    nu = 0.68 * arrive - 1.05 * flare + 0.60 * bump(t, 0.64, 0.82, 1.02) - 0.36 * balance
    fu = 0.58 * arrive - 0.96 * bump(t, 0.37, 0.65, 1.15) + 0.52 * bump(t, 0.67, 0.85, 1.06) - 0.30 * balance
    nm = 0.52 * arrive - 0.94 * bump(t, 0.41, 0.70, 1.20) - 0.38 * bump(t, 0.84, 1.06, 1.38)
    wings(f, nu, fu, nm, nm * 1.15, nm, nm * 1.15, cup=0.52 * flare)

    f.P.add('antenna_far', r=-7.8 * arrive + 5.2 * flare)
    f.P.add('antenna_near', r=-9.0 * arrive + 5.8 * flare)
    f.P.add('leg_far', r=5.0 * arrive - 6.5 * flare)
    f.P.add('leg_near', r=6.0 * arrive - 7.5 * flare)
    for i, n in enumerate(('silk_a', 'silk_b', 'silk_c')):
        dt = i * 0.035
        trail = (19.0 + i * 2.2) * arrive - 10.5 * bump(t - dt, 0.54, 0.82, 1.28)
        fade = 1.0 - ease(seg(t, 1.24, 1.40))
        f.P.add(n, r=trail * fade)
        f.P.add(n + '_tip', r=(16.5 * arrive - 13.0 * bump(t - dt, 0.60, 0.88, 1.34)) * fade)
    f.tint = _lerp_tint(1.0 - ease(seg(t, 0.0, 0.52)), target=(0.84, 0.87, 0.94, 1.0))
    return f


def power_up(t):
    f = Frame()
    # Brief dip -> soaring display-moth wing crest & wide stripe flare -> proud settle!
    dip = bump(t, 0.0, 0.16, 0.34)
    rise = key(t, (0.00, 0), (0.16, -0.22), (0.48, 1.02), (0.68, 0.92), (0.98, 0.12), (1.20, 0))
    display = bump(t, 0.36, 0.64, 1.08)
    trill = math.sin(TAU * t * 7.5) * bump(t, 0.28, 0.54, 0.92)

    f.P.add('thorax', y=42 * rise, r=4.6 * dip - 10.2 * rise + 2.8 * display)
    f.P.add('head', r=4.2 * rise - 2.4 * dip)
    f.P.add('abdomen', r=-7.0 * rise + 3.6 * display,
            sx=0.055 * bump(t, 0.22, 0.54, 1.00),
            sy=0.024 * display)

    # High overhead crown -> wide stripe-showing spread!
    nu = key(t, (0.00, 0), (0.16, -0.48), (0.44, 1.26), (0.68, -0.88), (0.94, 0.32), (1.20, 0))
    fu = key(t, (0.00, 0), (0.17, -0.42), (0.46, 1.20), (0.71, -0.82), (0.96, 0.28), (1.20, 0))
    nm = key(t, (0.00, 0), (0.20, -0.40), (0.50, 1.18), (0.75, -0.92), (1.00, 0.25), (1.20, 0))
    wings(f, nu, fu, nm, nm * 1.12, nm, nm * 1.12, cup=0.45 * display)

    f.P.add('antenna_far', r=-8.0 * rise + 4.8 * trill)
    f.P.add('antenna_near', r=-9.0 * rise - 5.2 * trill)
    f.P.add('leg_far', r=-7.0 * rise)
    f.P.add('leg_near', r=6.0 * rise)

    for i, n in enumerate(('silk_a', 'silk_b', 'silk_c')):
        fan = (i - 1) * 12.5 * display
        f.P.add(n, r=fan + 3.0 * trill, sy=0.042 * rise)
        f.P.add(n + '_tip', r=fan * 0.82 - 4.2 * trill)
    return f


FUNCS = {
    'idle_loop': idle,
    'attack': attack,
    'cast': cast,
    'flutter': flutter,
    'hurt': hurt,
    'die': die,
    'revive': revive,
    'summon': summon,
    'power_up': power_up,
}
