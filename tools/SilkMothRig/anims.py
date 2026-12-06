"""Asymmetric biological moth flight, dive-swoop arcs, and natural draped rest."""
import math
from rigutil import Frame, TAU, key, bump, hold, seg, ease, kick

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


def _softpos(v, k=1.2):
    """Smooth C1 approximation of max(0, v) that equals 0 cleanly at v = 0."""
    return 0.5 * (v + math.sqrt(v * v + k * k) - k)


def _lerp_tint(w, target=(0.74, 0.76, 0.82, 1.0)):
    return tuple(1.0 + (c - 1.0) * w for c in target)


def flap_cycle(t, period=0.8, delay=0.0):
    """True asymmetric moth wingbeat: slow upstroke, brisk downstroke, brief glide.

    Positive = wings raised high overhead; negative = wings swept wide/downward.
    """
    q = ((t - delay) % period) / period
    return key(
        q,
        (0.00, -0.08),
        (0.24,  0.46),
        (0.46,  1.04),
        (0.52,  0.98),
        (0.69, -0.98),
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
    """Micro-tuck wing roots behind the overlapping body silhouette along cut seams."""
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
    """Flexible rag wings with sealed roots and delayed mid/tip cloth whip.

    up > 0 raises wings overhead; up < 0 drives wings down/wide.
    """
    far_up = near_up if far_up is None else far_up
    near_mid = near_up if near_mid is None else near_mid
    near_tip = near_mid if near_tip is None else near_tip
    far_mid = far_up if far_mid is None else far_mid
    far_tip = far_mid if far_tip is None else far_tip

    rf = -14.2 * far_up
    rn = 12.6 * near_up
    f.P.add('wing_far', r=rf, sx=-0.10 * far_up, sy=0.020 * far_up)
    f.P.add('wing_near', r=rn, sx=-0.12 * near_up, sy=0.024 * near_up)
    wing_tuck(f, rf, rn)

    f.P.add('wing_far_mid', r=-5.2 * far_mid, sy=-0.022 * cup)
    f.P.add('wing_far_tip', r=-8.0 * far_tip, sy=-0.028 * cup)
    f.P.add('wing_near_mid', r=5.0 * near_mid, sy=-0.022 * cup)
    f.P.add('wing_near_tip', r=7.6 * near_tip, sy=-0.028 * cup)


def idle_silk(f, t, amount=1.0, period=4.0):
    """Graceful trailing silk pendulums coupled to flap gusts and lateral drift."""
    for i, n in enumerate(('silk_a', 'silk_b', 'silk_c')):
        ph = 0.55 + i * 0.62
        sway = math.sin(TAU * t / period - ph)
        gust = lift_cycle(t, 0.8, 0.10 + i * 0.065)
        tip_sway = math.sin(TAU * t / period - (ph + 0.72))
        tip_gust = lift_cycle(t, 0.8, 0.22 + i * 0.065)
        f.P.add(n, r=amount * (4.6 * sway + 3.4 * gust))
        f.P.add(n + '_tip', r=amount * (6.2 * tip_sway + 4.8 * tip_gust))


def idle(t):
    f = Frame()
    # 5 agile asymmetric beats per 4.00s (period=0.80s, 1.5x brisker than Great Silk Moth).
    p = 0.8
    amp = 1.0 + 0.095 * math.sin(TAU * t / 4.0) + 0.05 * math.sin(TAU * t / 2.0 - 0.5)
    nu = flap_cycle(t, p, 0.000) * amp
    fu = flap_cycle(t, p, 0.038) * amp
    nm = flap_cycle(t, p, 0.066) * amp
    nt = flap_cycle(t, p, 0.116) * amp
    fm = flap_cycle(t, p, 0.104) * amp
    ft = flap_cycle(t, p, 0.154) * amp
    cup = 0.36 * max(0.0, nm - nu) - 0.15 * max(0.0, nu - nm)
    wings(f, nu, fu, nm, nt, fm, ft, cup=cup)

    # Phase-lagged buoyant lift + subtle figure-8 hover drift.
    lift = lift_cycle(t, p, 0.0)
    slow_y = math.sin(TAU * t / 4.0 - 0.35)
    fig_x = 14.5 * math.sin(TAU * t / 4.0) + 5.0 * math.sin(TAU * t / 2.0 + 0.6)
    pitch = 2.3 * (nu - nm) + 1.6 * math.sin(TAU * t / 4.0 + 0.45)
    f.P.add('thorax', x=fig_x, y=18.5 * lift + 11.5 * slow_y, r=pitch)

    breath = math.sin(TAU * t / 2.0 - 0.4)
    f.P.add('abdomen', r=4.0 * lift_cycle(t, p, 0.14) + 2.2 * breath,
            sx=0.018 * breath, sy=-0.014 * breath)

    # Curious mid-loop head tilt with gentle gaze stabilization.
    glance = bump(t, 1.48, 2.12, 2.86)
    f.P.add('head', r=-0.45 * pitch + 2.2 * math.sin(TAU * t / 4.0 - 0.6) + 3.8 * glance)

    # Expressive counter-sweeping antennae + slight perk during glance.
    perk = math.sin(TAU * t * 3.0) * glance
    f.P.add('antenna_far', r=5.4 * math.sin(TAU * t / 2.0 - 0.5) - 2.6 * lift + 2.0 * perk)
    f.P.add('antenna_near', r=-5.0 * math.sin(TAU * t / 2.0 - 0.95) - 3.0 * lift - 2.4 * perk)

    # Delicate dangling legs flexing on lift + tiny silk pluck at t=2.0s.
    pluck = bump(t, 1.72, 2.08, 2.52)
    f.P.add('leg_far', r=2.8 * lift_cycle(t, p, 0.10) - 2.6 * pluck)
    f.P.add('leg_near', r=3.2 * lift_cycle(t, p, 0.13) + 3.2 * pluck)

    # Asymmetric blink (far eye leads near eye slightly, safe body-mesh scale).
    f.P.add('eye_far', sy=-0.48 * bump(t, 2.44, 2.55, 2.74))
    f.P.add('eye_near', sy=-0.52 * bump(t, 2.47, 2.58, 2.78))

    idle_silk(f, t, amount=1.0, period=4.0)
    return f


def attack(t):
    f = Frame()
    # High-banked pull-back -> angled dive-swoop hitting 0.48s -> hitstop -> climbing brake.
    tx = key(t, (0.00, 0), (0.14, 34), (0.27, 54), (0.37, -45),
             (0.48, -168), (0.56, -163), (0.74, -76), (0.96, 12), (1.20, 0))
    ty = key(t, (0.00, 0), (0.15, 32), (0.27, 48), (0.39, -6),
             (0.48, -42), (0.55, -45), (0.76, 10), (0.94, 22), (1.20, 0))
    tr = key(t, (0.00, 0), (0.24, -10.5), (0.31, -8.5), (0.48, 13.5),
             (0.56, 12.8), (0.78, -5.5), (1.00, 1.4), (1.20, 0))
    shiver = 2.6 * kick(t, 0.48, 13.0, 14.0) * (1.0 - ease(seg(t, 0.56, 0.64)))
    f.P.add('thorax', x=tx + shiver, y=ty, r=tr)

    # Wings: high overhead poise -> explosive power downstroke into 0.48s -> braking beat.
    def w_curve(tt):
        return key(tt, (0.00, 0.0), (0.24, 1.22), (0.31, 1.15), (0.48, -1.18),
                   (0.57, -1.04), (0.77, 0.84), (0.97, -0.44), (1.12, 0.08), (1.20, 0.0))

    nu = w_curve(t)
    fu = w_curve(max(0.0, t - 0.032)) * (1.0 - ease(seg(t, 1.10, 1.20)))
    nm = w_curve(max(0.0, t - 0.068)) * (1.0 - ease(seg(t, 1.08, 1.20)))
    nt = w_curve(max(0.0, t - 0.115)) * (1.0 - ease(seg(t, 1.06, 1.20)))
    fm = w_curve(max(0.0, t - 0.095)) * (1.0 - ease(seg(t, 1.08, 1.20)))
    ft = w_curve(max(0.0, t - 0.140)) * (1.0 - ease(seg(t, 1.06, 1.20)))
    cup = 0.75 * bump(t, 0.30, 0.45, 0.62)
    wings(f, nu, fu, nm, nt, fm, ft, cup=cup)

    # Head locks onto target during pull-back, tucks fierce on dive.
    dive = key(t, (0.00, 0), (0.27, 0), (0.48, 1.0), (0.57, 0.92), (0.86, -0.15), (1.20, 0))
    wind = hold(t, 0.0, 0.22, 0.28, 0.44)
    f.P.add('head', r=5.2 * wind + 2.5 * dive - 2.2 * bump(t, 0.66, 0.82, 1.10), x=-6 * dive)
    f.P.add('abdomen', r=-5.5 * wind + 8.5 * dive - 2.5 * bump(t, 0.70, 0.88, 1.18),
            sx=0.035 * wind - 0.025 * dive)
    f.P.add('antenna_far', r=4.5 * wind - 10.5 * bump(t, 0.31, 0.52, 0.96))
    f.P.add('antenna_near', r=5.0 * wind - 12.0 * bump(t, 0.30, 0.50, 0.98))
    f.P.add('leg_far', r=-4.0 * wind + 7.0 * dive)
    f.P.add('leg_near', r=-4.5 * wind + 8.0 * dive)
    f.P.add('eye_near', sy=-0.26 * bump(t, 0.28, 0.46, 0.64))
    f.P.add('eye_far', sy=-0.22 * bump(t, 0.28, 0.46, 0.64))

    # Silk ribbons dangle slightly left on pullback, then stream sharply RIGHT (+r) in dive slipstream!
    for i, n in enumerate(('silk_a', 'silk_b', 'silk_c')):
        dt = i * 0.03
        stream = key(t - dt, (0.00, 0), (0.25, -0.48), (0.34, 0.15),
                     (0.51, 1.05), (0.63, 0.92), (0.91, -0.34), (1.16, 0))
        tip_st = key(t - dt - 0.06, (0.00, 0), (0.24, -0.38),
                     (0.53, 1.12), (0.67, 0.95), (0.95, -0.40), (1.16, 0))
        fade = 1.0 - ease(seg(t, 1.08, 1.20))
        f.P.add(n, r=(16.5 + i * 2.2) * stream * fade)
        f.P.add(n + '_tip', r=(13.5 + i * 1.8) * tip_st * fade)
    return f


def cast(t):
    f = Frame()
    # Regal hovering silk-weave: rise & coil taut -> snap silk release at 0.62s -> recoil & shimmer.
    gather = key(t, (0.00, 0), (0.24, 0.85), (0.45, 1.02), (0.56, 0.35), (0.66, 0), (1.55, 0))
    release = key(t, (0.00, 0), (0.46, 0), (0.62, 1.0), (0.71, 0.82), (0.98, -0.18), (1.55, 0))
    recoil = bump(t, 0.62, 0.80, 1.28)
    shimmer = math.sin(TAU * t * 3.5) * hold(t, 0.12, 0.28, 0.44, 0.56)

    f.P.add('thorax',
            x=26 * gather - 24 * release + 34 * recoil,
            y=42 * gather - 10 * release + 16 * recoil,
            r=-8.0 * gather + 6.5 * release - 4.0 * recoil)
    f.P.add('head', r=4.0 * gather + 4.5 * release - 2.5 * recoil)
    f.P.add('abdomen', r=-8.2 * gather + 7.0 * release - 2.2 * recoil,
            sx=0.058 * gather - 0.032 * release,
            sy=-0.038 * gather + 0.028 * release)

    # Wings flare high & wide with suspended weave shimmer, then snap down on release.
    def w_cast(tt):
        g = key(tt, (0.00, 0), (0.26, 0.92), (0.46, 1.08), (0.62, -0.96),
                (0.75, -0.68), (1.02, 0.42), (1.28, -0.14), (1.55, 0))
        return g + 0.14 * math.sin(TAU * tt * 3.5) * hold(tt, 0.12, 0.26, 0.43, 0.55)

    nu = w_cast(t)
    fu = w_cast(max(0.0, t - 0.035)) * (1.0 - ease(seg(t, 1.42, 1.55)))
    nm = w_cast(max(0.0, t - 0.075)) * (1.0 - ease(seg(t, 1.40, 1.55)))
    nt = w_cast(max(0.0, t - 0.130)) * (1.0 - ease(seg(t, 1.38, 1.55)))
    wings(f, nu, fu, nm, nt, nm, nt, cup=0.55 * release)

    # Legs pluck and gather threads taut, then flick outward on 0.62s.
    f.P.add('leg_far', r=-9.0 * gather + 10.5 * release + 1.8 * shimmer)
    f.P.add('leg_near', r=-10.5 * gather + 12.0 * release - 1.8 * shimmer)
    f.P.add('antenna_far', r=5.5 * gather - 9.0 * release + 2.2 * shimmer)
    f.P.add('antenna_near', r=6.5 * gather - 10.5 * release - 2.2 * shimmer)
    f.P.add('eye_near', sy=-0.28 * bump(t, 0.14, 0.34, 0.56))
    f.P.add('eye_far', sy=-0.24 * bump(t, 0.14, 0.34, 0.56))

    # Silk threads pull taut forward during weave, snap out on 0.62s, then ripple softly.
    for i, n in enumerate(('silk_a', 'silk_b', 'silk_c')):
        fan = (i - 1) * 4.0
        ripple = kick(t, 0.62 + i * 0.04, 2.4, 3.2) * (1.0 - ease(seg(t, 1.28, 1.55)))
        root_scale = 0.72 if i == 0 else 1.0
        f.P.add(n, r=((-9.5 - i * 1.8) * gather + fan * gather + 13.5 * release + 8.0 * ripple) * root_scale,
                sy=-0.045 * gather + 0.025 * release)
        f.P.add(n + '_tip', r=-8.0 * gather + 16.5 * bump(t, 0.54, 0.72, 1.08) + 13.5 * ripple)
    return f


def flutter(t):
    f = Frame()
    # Two unmistakably distinct buffeting gust downstrokes at 0.42s and 0.67s!
    tx = key(t, (0.00, 0), (0.24, 34), (0.42, -66), (0.55, -18),
             (0.67, -96), (0.78, -74), (1.02, 14), (1.30, 0))
    ty = key(t, (0.00, 0), (0.24, 34), (0.40, -10), (0.46, 14),
             (0.55, 28), (0.65, -14), (0.74, 20), (1.02, 12), (1.30, 0))
    tr = key(t, (0.00, 0), (0.24, -8.2), (0.42, 7.8), (0.55, -5.8),
             (0.67, 10.8), (0.80, 6.2), (1.04, -2.5), (1.30, 0))
    f.P.add('thorax', x=tx, y=ty, r=tr)

    def w_flut(tt):
        return key(tt, (0.00, 0.0), (0.25, 1.26), (0.42, -1.24),
                   (0.55, 1.18), (0.67, -1.32), (0.80, -0.78),
                   (0.98, 0.52), (1.16, -0.14), (1.30, 0.0))

    nu = w_flut(t)
    fu = w_flut(max(0.0, t - 0.028)) * (1.0 - ease(seg(t, 1.20, 1.30)))
    nm = w_flut(max(0.0, t - 0.062)) * (1.0 - ease(seg(t, 1.18, 1.30)))
    nt = w_flut(max(0.0, t - 0.105)) * (1.0 - ease(seg(t, 1.15, 1.30)))
    fm = w_flut(max(0.0, t - 0.088)) * (1.0 - ease(seg(t, 1.18, 1.30)))
    ft = w_flut(max(0.0, t - 0.130)) * (1.0 - ease(seg(t, 1.15, 1.30)))
    gust_a = bump(t, 0.28, 0.42, 0.55)
    gust_b = bump(t, 0.55, 0.67, 0.88)
    drive = gust_a + 1.18 * gust_b
    wings(f, nu, fu, nm, nt, fm, ft, cup=0.68 * min(1.2, drive))

    f.P.add('head', r=3.2 * gust_a + 4.4 * gust_b - 2.6 * bump(t, 0.45, 0.55, 0.65))
    f.P.add('abdomen', r=5.5 * gust_a + 7.8 * gust_b - 4.0 * bump(t, 0.0, 0.24, 0.36))
    f.P.add('antenna_far', r=-9.5 * gust_a - 11.5 * gust_b + 3.5 * bump(t, 0.0, 0.24, 0.36))
    f.P.add('antenna_near', r=-10.5 * gust_a - 12.8 * gust_b + 4.0 * bump(t, 0.0, 0.24, 0.36))
    f.P.add('leg_far', r=5.0 * gust_a + 6.5 * gust_b)
    f.P.add('leg_near', r=6.0 * gust_a + 7.5 * gust_b)
    f.P.add('eye_near', sy=-0.22 * bump(t, 0.34, 0.56, 0.78))

    for i, n in enumerate(('silk_a', 'silk_b', 'silk_c')):
        dt = i * 0.025
        wa = bump(t - dt, 0.30, 0.46, 0.62)
        wb = bump(t - dt, 0.56, 0.73, 1.02)
        tail_wave = kick(t, 0.72 + dt, 2.5, 4.2) * (1.0 - ease(seg(t, 1.10, 1.30)))
        fade = 1.0 - ease(seg(t, 1.20, 1.30))
        f.P.add(n, r=((15 + i * 2.0) * wa + (21 + i * 2.2) * wb + 6.5 * tail_wave) * fade)
        f.P.add(n + '_tip', r=((12 + i * 1.5) * bump(t - dt, 0.34, 0.51, 0.68)
                               + (17 + i * 1.8) * bump(t - dt, 0.60, 0.79, 1.12)
                               + 8.5 * tail_wave) * fade)
    return f


def hurt(t):
    f = Frame()
    # Startled mid-air knockback tumble + asymmetric wing stagger recovery beat.
    hit = key(t, (0.00, 0.0), (0.075, 1.0), (0.16, 0.74), (0.31, -0.26), (0.45, 0.08), (0.58, 0.0))
    dip = key(t, (0.00, 0.0), (0.07, 14.0), (0.19, -20.0), (0.37, 8.0), (0.58, 0.0))
    f.P.add('thorax', x=64 * hit, y=dip, r=-13.8 * hit)
    f.P.add('head', r=-8.2 * hit)
    f.P.add('abdomen', r=-7.5 * bump(t, 0.03, 0.14, 0.42) + 4.0 * bump(t, 0.25, 0.38, 0.56))

    # Asymmetric wing jolt: near wing knocked high, far wing staggered down, then recovery flap!
    nu = key(t, (0.00, 0.0), (0.08, 0.96), (0.24, -0.78), (0.41, 0.30), (0.58, 0.0))
    fu = key(t, (0.00, 0.0), (0.09, -0.58), (0.26, 0.62), (0.42, -0.24), (0.58, 0.0))
    nm = key(t, (0.00, 0.0), (0.12, 1.05), (0.29, -0.82), (0.45, 0.26), (0.58, 0.0))
    fm = key(t, (0.00, 0.0), (0.13, -0.62), (0.30, 0.58), (0.46, -0.22), (0.58, 0.0))
    wings(f, nu, fu, nm, nm * 1.15, fm, fm * 1.15)

    f.P.add('antenna_far', r=8.5 * hit)
    f.P.add('antenna_near', r=9.5 * hit)
    f.P.add('leg_far', r=-6.5 * hit)
    f.P.add('leg_near', r=-7.5 * hit)
    f.P.add('eye_near', sy=-0.50 * bump(t, 0.01, 0.09, 0.34))
    f.P.add('eye_far', sy=-0.46 * bump(t, 0.01, 0.09, 0.32))

    # Inertia swings silk trails LEFT (-r) when thorax is knocked RIGHT (+x).
    for i, n in enumerate(('silk_a', 'silk_b', 'silk_c')):
        sw = key(t - i * 0.015, (0.00, 0), (0.11, -1.0), (0.32, 0.62), (0.48, -0.18), (0.58, 0))
        f.P.add(n, r=(15.5 + i * 1.8) * sw)
        f.P.add(n + '_tip', r=(12.5 + i * 1.5) * key(t - i * 0.02, (0.00, 0), (0.15, -1.05), (0.36, 0.68), (0.56, 0)))
    return f


def fallen(f, h, extra_rf=0.0, extra_rn=0.0):
    """Natural resting moth pose on cave floor using rotational wing draping (no flat scale crush!)."""
    f.P.add('thorax', y=-205 * h, r=21.5 * h)
    f.P.add('abdomen', r=6.5 * h)
    f.P.add('head', r=2.0 * h)
    f.P.add('antenna_far', r=10.5 * h)
    f.P.add('antenna_near', r=12.0 * h)
    f.P.add('leg_far', r=6.5 * h)
    f.P.add('leg_near', r=9.0 * h)

    # Wings fold/drape downward naturally via rotation; sy >= 0.87 everywhere!
    rf = 25.0 * h + extra_rf
    rn = -28.5 * h + extra_rn
    f.P.add('wing_far', r=rf, sx=0.04 * h, sy=-0.11 * h)
    f.P.add('wing_near', r=rn, sx=0.04 * h, sy=-0.12 * h)
    wing_tuck(f, rf, rn)
    f.P.add('wing_far_mid', r=10.5 * h)
    f.P.add('wing_far_tip', r=12.5 * h)
    f.P.add('wing_near_mid', r=-11.0 * h)
    f.P.add('wing_near_tip', r=-13.5 * h)

    # Silk ribbons curl sideways along the floor rather than squashing vertically.
    for i, (n, br, tr) in enumerate((('silk_a', 17.5, 22.0), ('silk_b', 27.5, 18.5), ('silk_c', 31.5, 20.5))):
        f.P.add(n, r=br * h, sy=-0.10 * h)
        f.P.add(n + '_tip', r=tr * h)

    f.P.add('eye_near', sy=-0.50 * h)
    f.P.add('eye_far', sy=-0.48 * h)


def die(t):
    f = Frame()
    # 0..0.24s startled upward flutter spasm -> 0.24..1.15s leaf-rocking glide drop -> bounce at 1.15s!
    drop = key(t, (0.00, 0.0), (0.20, 0.0), (0.50, 0.34), (0.84, 0.72),
               (1.15, 1.03), (1.27, 0.94), (1.41, 1.00), (1.55, 1.00))
    spasm = bump(t, 0.0, 0.11, 0.32)
    sway_env = hold(t, 0.16, 0.36, 0.92, 1.16)
    rock = math.sin(TAU * (t - 0.16) / 0.64) * sway_env
    falter = bump(t, 0.44, 0.59, 0.80)
    bounce_settle = bump(t, 1.13, 1.24, 1.48)
    spasm_w = 0.82 * spasm + 0.52 * falter - 0.16 * bounce_settle

    fallen(f, drop, extra_rf=-10.0 * spasm_w, extra_rn=9.5 * spasm_w + 4.5 * rock)

    f.P.add('thorax',
            x=24 * spasm + 22 * rock,
            y=30 * spasm + 8 * falter,
            r=-11.5 * spasm - 9.0 * rock)
    f.P.add('head', r=-6.5 * spasm + 4.5 * bounce_settle)

    # Weak mid-fall falter tip bend + soft wing drape settle after landing.
    f.P.add('wing_far_mid', r=-5.5 * falter + 3.5 * bounce_settle)
    f.P.add('wing_far_tip', r=-7.5 * falter + 5.0 * bounce_settle)
    f.P.add('wing_near_mid', r=5.5 * falter - 3.5 * bounce_settle)
    f.P.add('wing_near_tip', r=7.5 * falter - 5.0 * bounce_settle)

    for i, n in enumerate(('silk_a', 'silk_b', 'silk_c')):
        sc = 0.75 if i == 0 else 1.0
        f.P.add(n, r=(-12.0 * spasm - 10.0 * rock + 4.5 * bounce_settle) * sc)
        f.P.add(n + '_tip', r=-10.0 * spasm - 12.5 * rock + 8.5 * bump(t, 1.17, 1.30, 1.52))

    f.tint = _lerp_tint(ease(seg(t, 0.62, 1.44)))
    return f


def revive(t):
    f = Frame()
    # Shudder awake -> spread & shake dust -> strong launching downstroke -> hover!
    h = 1.0 - key(t, (0.00, 0.0), (0.28, 0.0), (0.58, 0.28), (0.94, 0.92),
                  (1.12, 1.02), (1.30, 1.00), (1.40, 1.00))
    shudder = math.sin(TAU * t * 7.5) * bump(t, 0.06, 0.24, 0.46)
    gather = bump(t, 0.28, 0.56, 0.80)
    launch = bump(t, 0.66, 0.90, 1.24)
    shake = math.sin(TAU * t * 6.0) * bump(t, 0.40, 0.58, 0.78)
    up_w = 0.88 * gather - 0.96 * launch + 0.14 * shake

    fallen(f, h, extra_rf=-11.5 * up_w, extra_rn=10.5 * up_w)

    f.P.add('thorax',
            x=6 * shudder - 14 * launch,
            y=26 * launch + 8 * bump(t, 0.94, 1.12, 1.36),
            r=2.5 * shudder - 7.5 * gather + 5.5 * launch)
    f.P.add('head', r=-4.5 * gather + 3.0 * launch + 2.0 * shudder)

    mid_w = 0.82 * bump(t, 0.34, 0.62, 0.86) - 0.92 * bump(t, 0.72, 0.96, 1.30) + 0.22 * shake
    f.P.add('wing_far_mid', r=-4.5 * mid_w)
    f.P.add('wing_far_tip', r=-6.8 * mid_w)
    f.P.add('wing_near_mid', r=4.5 * mid_w)
    f.P.add('wing_near_tip', r=6.8 * mid_w)

    for i, n in enumerate(('silk_a', 'silk_b', 'silk_c')):
        sc = 0.75 if i == 0 else 1.0
        f.P.add(n, r=(-6.0 * gather + 10.5 * launch + 3.5 * shake) * sc)
        f.P.add(n + '_tip', r=10.5 * bump(t, 0.74, 1.00, 1.36) + 5.5 * shake)

    f.tint = _lerp_tint(1.0 - ease(seg(t, 0.22, 0.86)))
    return f


def summon(t):
    f = Frame()
    # Graceful gliding descent from upper-right -> pitching braking flare -> hover.
    arrive = 1.0 - ease(seg(t, 0.0, 1.08))
    flare = bump(t, 0.34, 0.62, 1.12)
    balance = bump(t, 0.78, 1.00, 1.34)
    f.P.add('thorax',
            x=112 * arrive - 14 * flare,
            y=118 * arrive + 14 * balance,
            r=7.0 * arrive - 8.5 * flare + 2.5 * balance)
    f.P.add('head', r=-4.0 * arrive + 4.5 * flare)
    f.P.add('abdomen', r=6.5 * arrive - 5.0 * flare)

    nu = 0.62 * arrive - 0.98 * flare + 0.56 * bump(t, 0.64, 0.82, 1.02) - 0.34 * balance
    fu = 0.54 * arrive - 0.90 * bump(t, 0.37, 0.65, 1.15) + 0.48 * bump(t, 0.67, 0.85, 1.06) - 0.28 * balance
    nm = 0.48 * arrive - 0.88 * bump(t, 0.41, 0.70, 1.20) - 0.36 * bump(t, 0.84, 1.06, 1.38)
    wings(f, nu, fu, nm, nm * 1.15, nm, nm * 1.15, cup=0.45 * flare)

    f.P.add('antenna_far', r=-6.5 * arrive + 4.5 * flare)
    f.P.add('antenna_near', r=-7.5 * arrive + 5.0 * flare)
    for i, n in enumerate(('silk_a', 'silk_b', 'silk_c')):
        dt = i * 0.035
        trail = (17.0 + i * 2.0) * arrive - 9.0 * bump(t - dt, 0.54, 0.82, 1.28)
        f.P.add(n, r=trail * (1.0 - ease(seg(t, 1.24, 1.40))))
        f.P.add(n + '_tip', r=(14.0 * arrive - 11.0 * bump(t - dt, 0.60, 0.88, 1.34))
                              * (1.0 - ease(seg(t, 1.24, 1.40))))
    f.tint = _lerp_tint(1.0 - ease(seg(t, 0.0, 0.52)), target=(0.84, 0.87, 0.94, 1.0))
    return f


def power_up(t):
    f = Frame()
    # Brief dip -> soaring display-moth wing crest & wide flare -> proud settle!
    dip = bump(t, 0.0, 0.16, 0.34)
    rise = key(t, (0.00, 0), (0.16, -0.22), (0.48, 1.02), (0.68, 0.92), (0.98, 0.12), (1.20, 0))
    display = bump(t, 0.36, 0.64, 1.08)
    trill = math.sin(TAU * t * 7.5) * bump(t, 0.28, 0.54, 0.92)

    f.P.add('thorax', y=50 * rise, r=4.2 * dip - 9.2 * rise + 2.5 * display)
    f.P.add('head', r=3.5 * rise - 2.0 * dip)
    f.P.add('abdomen', r=-5.5 * rise + 2.8 * display,
            sx=0.062 * bump(t, 0.22, 0.54, 1.00),
            sy=0.025 * display)

    # High overhead crown -> wide stripe-showing spread!
    nu = key(t, (0.00, 0), (0.16, -0.45), (0.44, 1.18), (0.68, -0.78), (0.94, 0.28), (1.20, 0))
    fu = key(t, (0.00, 0), (0.17, -0.40), (0.46, 1.14), (0.71, -0.74), (0.96, 0.24), (1.20, 0))
    nm = key(t, (0.00, 0), (0.20, -0.38), (0.50, 1.12), (0.75, -0.82), (1.00, 0.22), (1.20, 0))
    wings(f, nu, fu, nm, nm * 1.12, nm, nm * 1.12, cup=0.35 * display)

    f.P.add('antenna_far', r=-6.5 * rise + 4.2 * trill)
    f.P.add('antenna_near', r=-7.2 * rise - 4.6 * trill)
    f.P.add('leg_far', r=-5.5 * rise)
    f.P.add('leg_near', r=4.5 * rise)

    for i, n in enumerate(('silk_a', 'silk_b', 'silk_c')):
        fan = (i - 1) * 11.0 * display
        f.P.add(n, r=fan + 2.5 * trill, sy=0.045 * rise)
        f.P.add(n + '_tip', r=fan * 0.75 - 3.5 * trill)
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
