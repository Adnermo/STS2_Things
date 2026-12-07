"""Sanguine Leech (V3) — rear-sucker-anchored inchworm mechanics, internal muscular neck waves,
zero cheap slide/stretch, and salted vampire-leech writhing death into gnarled S/C-coil."""
import math
from rigutil import Frame, TAU, clamp, key, hold, bump, ease, ease_out, ease_in, seg, kick

ANIMS = {
    'idle_loop': (4.0, True),
    'attack': (1.12, False),
    'cast': (1.45, False),
    'curl': (1.1, False),
    'feed': (0.85, False),
    'hurt': (0.6, False),
    'die': (1.5, False),
    'revive': (1.4, False),
    'summon': (1.2, False),
    'power_up': (1.3, False),
}

EVENTS = {
    'attack': [('bite_contact', 0.46)],
    'cast': [('parasite_release', 0.62)],
    'curl': [('curl_contact', 0.38)],
    'feed': [('blood_return', 0.30)],
    'die': [('collapse', 1.2)],
}


def cwave(t, phase=0.0, period=4.0):
    """Symmetric periodic wave centered around 0 with seamless loop closure."""
    return math.sin(TAU * t / period - phase)


def body_pose(f, x=0.0, y=0.0, r=0.0, sx=0.0, sy=0.0, anchor=True, anchor_str=1.0):
    """Place `body` strictly within subtle grounded range and world-lock rear `sucker` on y=0."""
    bsx = 1.0 + sx
    bsy = 1.0 + sy
    rad = math.radians(r)
    c, s = math.cos(rad), math.sin(rad)
    # Keep bottom under body/belly seated near y=0 (body pivot is y=171 above floor).
    tilt_lift = max(0.0, 145.0 * s) + max(0.0, -140.0 * s) * 0.35
    by = 171.0 * sy + tilt_lift + y
    f.P.add('body', r=r, x=x, y=by, sx=sx, sy=sy)
    if anchor and anchor_str > 0.0:
        # Local offset of sucker relative to body is (157, -133).
        # Counter-transform sucker pad so it stays firmly glued to its rest cave-floor patch.
        lx, ly = 157.0, -133.0
        wx = x + c * bsx * lx - s * bsy * ly - lx
        wy = by + s * bsx * lx + c * bsy * ly - ly
        inv_x = (c * (-wx) + s * (-wy)) / max(bsx, 0.5)
        inv_y = (-s * (-wx) + c * (-wy)) / max(bsy, 0.5)
        ssx = (clamp(1.0 / bsx, 0.92, 1.08) - 1.0) * anchor_str
        ssy = (clamp(1.0 / bsy, 0.92, 1.08) - 1.0) * anchor_str
        f.P.add(
            'sucker',
            r=-0.95 * r * anchor_str,
            x=0.94 * inv_x * anchor_str,
            y=0.92 * inv_y * anchor_str,
            sx=ssx,
            sy=ssy,
        )


def tail_wave(f, t, start, peak, end, strength, lag_step=0.042):
    """Cascading fleshy whip down tail_0..3 (respects tighter tail_1 inward ROM)."""
    gains = (0.42, 0.54, 1.00, 1.24) if strength > 0 else (0.45, 0.72, 1.02, 1.25)
    for i, g in enumerate(gains):
        lag = i * lag_step
        f.P.add(f'tail_{i}', r=strength * g * bump(t, start + lag, peak + lag, end + lag))


def _settle_curve(t, t0, t1, bounce_amp=0.0):
    """Accelerating fall 0->1 over [t0, t1] with optional soft fleshy micro-bounce at t1."""
    if t <= t0:
        return 0.0
    if t < t1:
        u = (t - t0) / (t1 - t0)
        # Heavy gravity feel: slow peel-off -> brisk drop -> soft cushion
        return u * u * (2.2 - 1.2 * u) if u < 1.0 else 1.0
    if bounce_amp <= 0.0:
        return 1.0
    dt = t - t1
    if dt > 0.22:
        return 1.0
    env = (1.0 - ease(dt / 0.22))
    return 1.0 - bounce_amp * math.sin(math.pi * min(dt / 0.14, 1.0)) * env


# ------------------------------------------------------------------ idle_loop (4.00s)
def idle(t):
    f = Frame()
    wb = cwave(t, 0.0, 4.0)
    wr = cwave(t, 0.28, 4.0)
    # Mid-cycle curious low-forward sniff & glance around
    sniff = bump(t, 1.38, 1.98, 2.72)
    sniff_bob = bump(t, 1.56, 1.88, 2.26) - 0.52 * bump(t, 2.02, 2.34, 2.68)
    look_up = bump(t, 2.86, 3.32, 3.84)

    body_pose(
        f,
        x=-5.0 * wr - 3.0 * sniff,
        r=1.8 * cwave(t, 0.20, 4.0) + 1.1 * sniff - 0.9 * look_up,
        sx=0.017 * wb - 0.008 * sniff,
        sy=-0.015 * wb + 0.008 * sniff,
    )

    # Rippling belly & segmented neck wave (rear -> front peristalsis)
    wbel = cwave(t, 0.55, 4.0)
    f.P.add(
        'belly',
        x=-5.0 * wbel,
        y=9.0 * wbel + 4.0 * look_up,
        sx=0.048 * wbel,
        sy=0.068 * wbel,
        r=-1.8 * wbel,
    )

    neck_amps = (4.6, 5.4, 4.4)
    for i, amp in enumerate(neck_amps):
        h = cwave(t, 0.72 + i * 0.68, 4.0)
        bulge = cwave(t, 0.42 + i * 0.72, 4.0)
        f.P.add(
            f'neck_{i}',
            r=amp * h + (3.2 - i * 0.7) * sniff - (2.8 - i * 0.5) * look_up,
            x=-4.0 * sniff * (1.0 + 0.25 * i),
            y=(3.8 + i * 1.4) * cwave(t, 0.95 + i * 0.55, 4.0) - (2.5 + i * 1.0) * sniff,
            sx=0.024 * bulge,
            sy=0.044 * bulge,
        )

    wh = cwave(t, 1.68, 4.0)
    f.P.add(
        'head',
        r=-6.8 * wh - 5.2 * sniff_bob - 4.2 * look_up,
        x=-8.0 * cwave(t, 1.25, 4.0) - 14.0 * sniff,
        y=11.0 * cwave(t, 1.38, 4.0) - 12.0 * sniff_bob + 8.0 * look_up,
        sx=0.020 * cwave(t, 1.92, 4.0),
        sy=0.026 * cwave(t, 1.92, 4.0),
    )

    # Hungry rubbery lip suction pulse (2.0s cycle + double taste flicker on sniff)
    wm = cwave(t, 0.30, 2.0)
    wl = cwave(t, 0.66, 2.0)
    taste = bump(t, 1.68, 1.88, 2.12) + 0.75 * bump(t, 2.10, 2.28, 2.52)
    f.P.add('mouth', sx=0.056 * wm + 0.055 * taste, sy=0.066 * wm + 0.062 * taste)
    f.P.add('lip_upper', y=8.0 * wl + 7.0 * taste)
    f.P.add('lip_lower', y=-9.5 * wl - 8.5 * taste)

    # Asynchronous fleshy S-curl tail sway + delicate tip flick
    tail_amps = (5.2, 6.8, 10.8, 13.5)
    for i, amp in enumerate(tail_amps):
        st = cwave(t, 0.35 + i * 0.68, 4.0)
        flick = (0.20 * i) * cwave(t, 0.85 + i * 0.55, 2.0)
        f.P.add(f'tail_{i}', r=amp * (st + flick))

    # Asymmetric double blink + curious alert widen at start of sniff
    b1_f = bump(t, 2.04, 2.15, 2.32)
    b1_n = bump(t, 2.08, 2.19, 2.36)
    b2_f = bump(t, 2.50, 2.59, 2.74)
    b2_n = bump(t, 2.54, 2.63, 2.78)
    alert = 0.09 * bump(t, 1.40, 1.72, 2.00)
    f.P.add('eye_far', sy=alert - 0.62 * b1_f - 0.56 * b2_f)
    f.P.add('eye_near', sy=alert - 0.64 * b1_n - 0.58 * b2_n)
    return f


# ------------------------------------------------------------------ attack (1.12s, bite_contact@0.46)
def attack(t):
    f = Frame()
    # Viper S-coil retraction over anchored sucker -> explosive spinal neck unfurl & bite clamp @0.46s
    wind = key(t, (0.0, 0.0), (0.11, 0.56), (0.24, 1.0), (0.31, 0.96), (0.40, 0.0), (1.12, 0.0))
    lunge = key(
        t,
        (0.0, 0.0),
        (0.29, 0.0),
        (0.38, 0.55),
        (0.46, 1.0),    # exact bite_contact!
        (0.51, 1.0),    # crisp 3-frame hitstop
        (0.61, 0.72),
        (0.79, -0.22),  # muscular pull-back overshoot
        (0.96, 0.06),
        (1.12, 0.0),
    )
    impact = kick(t, 0.46, freq=4.5, damp=7.8) * (1.0 - ease(seg(t, 0.84, 1.12)))

    # Tight grounded body: dx <= 40px (budget <= 48px), |r| <= 5.2 deg, ds <= 0.062!
    body_pose(
        f,
        x=16.0 * wind - 23.0 * lunge,
        y=3.0 * wind - 2.0 * max(0.0, lunge),
        r=-4.0 * wind + 4.4 * lunge + 0.7 * impact,
        sx=-0.028 * wind + 0.029 * lunge + 0.007 * impact,
        sy=0.028 * wind - 0.027 * lunge - 0.007 * impact,
    )

    # Belly braces tightly upward during S-coil, then ripples on bite impact
    f.P.add(
        'belly',
        x=12.0 * wind - 10.0 * lunge + 8.0 * impact,
        y=18.0 * wind - 6.0 * lunge,
        r=-4.5 * wind + 3.5 * lunge,
        sx=-0.065 * wind + 0.020 * lunge + 0.055 * impact,
        sy=0.105 * wind - 0.035 * lunge - 0.048 * impact,
    )

    # Massive muscular reach driven purely through spinal S-coil -> snap unfurl!
    # Windup: rear neck lifts back (-r), front neck_2/head counter-aims forward (+r) like a striking viper!
    # Lunge: entire neck chain whips down-forward left (~230px head reach with sucker planted!).
    recoil_n2 = bump(t, 0.56, 0.74, 0.98)
    recoil_n1 = bump(t, 0.60, 0.78, 1.02)
    recoil_n0 = bump(t, 0.64, 0.82, 1.06)

    f.P.add(
        'neck_0',
        x=24.0 * wind - 24.0 * lunge + 8.0 * recoil_n0,
        y=18.0 * wind + 14.0 * lunge,
        r=-14.0 * wind + 11.2 * lunge - 4.0 * recoil_n0,
        sx=-0.035 * wind + 0.055 * lunge,
        sy=0.065 * wind - 0.040 * lunge + 0.045 * recoil_n0,
    )
    f.P.add(
        'neck_1',
        x=18.0 * wind - 28.0 * lunge + 6.0 * recoil_n1,
        y=12.0 * wind - 14.0 * lunge,
        r=-10.5 * wind + 10.2 * lunge - 3.5 * recoil_n1,
        sx=-0.030 * wind + 0.055 * lunge,
        sy=0.055 * wind - 0.038 * lunge + 0.040 * recoil_n1,
    )
    f.P.add(
        'neck_2',
        x=8.0 * wind - 28.0 * lunge,
        y=2.0 * wind - 10.0 * lunge,
        r=5.8 * wind + 5.8 * lunge + 2.8 * recoil_n2,
        sx=0.045 * lunge,
        sy=-0.032 * lunge + 0.032 * recoil_n2,
    )

    head_lag = bump(t, 0.28, 0.37, 0.455)
    f.P.add(
        'head',
        x=4.0 * wind - 34.0 * lunge,
        y=10.0 * wind - 10.0 * lunge,
        r=3.0 * wind - 8.5 * head_lag - 17.5 * lunge + 3.0 * impact,
    )

    # Wide toothy gape right before contact -> violent snap-clamp ON bite_contact (0.46s)!
    gape = key(t, (0.0, 0.0), (0.12, 0.48), (0.26, 0.94), (0.40, 1.0), (0.455, 0.0), (1.12, 0.0))
    jaw_clamp = key(t, (0.0, 0.0), (0.435, 0.0), (0.46, 1.0), (0.56, 0.96), (0.76, 0.22), (0.94, 0.0), (1.12, 0.0))
    f.P.add(
        'mouth',
        r=4.0 * gape - 5.0 * jaw_clamp,
        sx=0.16 * gape + 0.04 * jaw_clamp,
        sy=0.15 * gape - 0.14 * jaw_clamp,  # min_sy = 0.86 >= 0.80
    )
    f.P.add('lip_upper', y=15.0 * gape - 11.0 * jaw_clamp)
    f.P.add('lip_lower', y=-18.0 * gape + 12.5 * jaw_clamp)

    # Fierce eye squint on windup -> tight clamp on contact
    squint = hold(t, 0.20, 0.38, 0.56, 0.86)
    f.P.add('eye_far', sy=-0.46 * squint)
    f.P.add('eye_near', sy=-0.52 * squint)

    # Tail braces tight during S-coil, cracks hard upward-back as counter-weight on lunge!
    tail_wave(f, t, 0.02, 0.25, 0.46, -11.0, lag_step=0.030)
    tail_wave(f, t, 0.34, 0.56, 1.04, 17.0, lag_step=0.038)
    return f


# ------------------------------------------------------------------ cast (1.45s, parasite_release@0.62)
def cast(t):
    f = Frame()
    # Undulating abdominal dry-heave wave belly -> neck_0 -> neck_1 -> neck_2 -> mouth spitting parasite @0.62s
    heave1 = bump(t, 0.04, 0.20, 0.38)
    crouch = key(t, (0.0, 0.0), (0.22, 0.58), (0.38, 1.0), (0.49, 0.94), (0.61, 0.0), (1.45, 0.0))
    spit = key(
        t,
        (0.0, 0.0),
        (0.49, 0.0),
        (0.62, 1.0),    # exact parasite_release!
        (0.68, 0.94),   # expel hold
        (0.86, -0.34),  # sharp gag kickback recoil
        (1.06, 0.10),
        (1.26, -0.03),
        (1.45, 0.0),
    )
    pant = bump(t, 0.96, 1.14, 1.40)

    body_pose(
        f,
        x=14.0 * crouch + 6.0 * heave1 - 12.0 * max(0.0, spit) + 18.0 * max(0.0, -spit),
        r=-3.6 * crouch - 1.2 * heave1 + 3.8 * spit,
        sx=-0.030 * crouch + 0.028 * spit + 0.012 * pant,
        sy=0.032 * crouch - 0.026 * spit - 0.012 * pant,
    )

    bel_bulge = bump(t, 0.05, 0.24, 0.52) + 0.42 * pant
    bel_squeeze = bump(t, 0.44, 0.62, 0.88)
    f.P.add(
        'belly',
        x=10.0 * bel_bulge - 8.0 * bel_squeeze,
        y=20.0 * bel_bulge - 12.0 * bel_squeeze,
        sx=0.115 * bel_bulge - 0.075 * bel_squeeze,
        sy=0.155 * bel_bulge - 0.085 * bel_squeeze,
    )

    # Unmistakable undulating regurgitation bolus surging neck_0 -> neck_1 -> neck_2!
    for i in range(3):
        t0 = 0.14 + i * 0.095
        tp = 0.34 + i * 0.095
        t1 = 0.62 + i * 0.085
        lump = bump(t, t0, tp, t1)
        pinch = bump(t, t0 - 0.08, t0 + 0.06, tp + 0.04) if i > 0 else 0.0
        alt = -1.0 if i % 2 == 0 else 1.0
        f.P.add(
            f'neck_{i}',
            r=alt * 7.2 * lump - (8.5 - i * 3.8) * crouch + (8.2 - i * 1.6) * spit,
            x=(16.0 - i * 4.0) * crouch - (18.0 + i * 4.0) * spit,
            y=(10.0 - i * 2.0) * crouch - 4.0 * max(0.0, spit),
            sx=0.068 * lump - 0.022 * pinch,
            sy=0.135 * lump - 0.035 * pinch,
        )

    head_bulge = bump(t, 0.42, 0.56, 0.76)
    f.P.add(
        'head',
        x=12.0 * crouch - 34.0 * spit,
        y=16.0 * crouch + 8.0 * heave1 - 14.0 * spit - 7.0 * pant,
        r=-10.0 * crouch - 4.5 * heave1 - 8.0 * spit + 4.0 * pant,
        sx=0.045 * head_bulge,
        sy=0.065 * head_bulge,
    )

    # Tight retching gag before explosive wide-open spit cough!
    gag = bump(t, 0.10, 0.28, 0.48) + 0.65 * bump(t, 0.34, 0.46, 0.56)
    gag = clamp(gag, 0.0, 1.1)
    flare = key(t, (0.0, 0.0), (0.50, 0.0), (0.62, 1.0), (0.72, 0.88), (0.94, 0.0), (1.45, 0.0))
    f.P.add(
        'mouth',
        sx=0.02 * gag + 0.18 * flare + 0.05 * pant,
        sy=-0.12 * gag + 0.18 * flare + 0.05 * pant,
    )
    f.P.add('lip_upper', y=-7.5 * gag + 16.0 * flare + 4.5 * pant)
    f.P.add('lip_lower', y=8.5 * gag - 20.0 * flare - 5.5 * pant)

    wince = hold(t, 0.10, 0.30, 0.70, 0.98)
    f.P.add('eye_far', sy=-0.56 * wince)
    f.P.add('eye_near', sy=-0.60 * wince)

    tail_wave(f, t, 0.04, 0.34, 0.62, 12.0, lag_step=0.038)
    tail_wave(f, t, 0.48, 0.72, 1.32, -14.0, lag_step=0.045)
    return f


# ------------------------------------------------------------------ curl (1.10s, curl_contact@0.38)
def curl(t):
    f = Frame()
    # Quick preparatory lift -> tight anchored defensive hump tucking chin to belly & spiralling tail inward
    prep = bump(t, 0.0, 0.10, 0.22)
    h = key(
        t,
        (0.0, 0.0),
        (0.10, -0.07),
        (0.25, 0.74),
        (0.38, 1.0),    # exact curl_contact!
        (0.54, 1.03),   # tense guard clinch
        (0.70, 0.98),
        (0.92, -0.07),  # elastic open rebound
        (1.10, 0.0),
    )
    tremor = math.sin(TAU * 8.0 * t) * hold(t, 0.34, 0.42, 0.62, 0.72)

    # Zero balloon scaling on body! |s-1| <= 0.038, ds <= 0.042, dx <= 22px!
    body_pose(
        f,
        x=18.0 * h - 4.0 * prep,
        y=-2.0 * h,
        r=2.4 * h - 1.5 * prep + 0.5 * tremor,
        sx=-0.035 * h,
        sy=0.036 * h,
    )

    # Internal muscular bunching into a thick hunched protective C-coil (clean inner throat!)
    f.P.add('belly', x=16.0 * h, y=26.0 * h, r=2.0 * h, sx=-0.075 * h, sy=0.155 * h)
    f.P.add('neck_0', r=-4.5 * h, x=28.0 * h, y=20.0 * h, sx=-0.028 * h, sy=0.095 * h)
    f.P.add('neck_1', r=11.0 * h, x=22.0 * h, y=6.0 * h, sy=0.075 * h)
    f.P.add('neck_2', r=8.2 * h, x=10.0 * h, y=-10.0 * h, sy=0.040 * h)
    f.P.add('head', r=-3.5 * h + 1.0 * tremor, x=4.0 * h, y=-14.0 * h)

    # Tightly puckered defensive mouth & shut eyes
    f.P.add('mouth', r=4.0 * h, sx=0.02 * h, sy=-0.13 * h)
    f.P.add('lip_upper', y=-9.0 * h)
    f.P.add('lip_lower', y=10.5 * h)
    f.P.add('eye_far', sy=-0.64 * max(0.0, h))
    f.P.add('eye_near', sy=-0.66 * max(0.0, h))

    # Tail spirals sharply inward-up hugging the rear flank (keep tail_1 clean of crease!)
    f.P.add('tail_0', r=10.5 * h)
    f.P.add('tail_1', r=12.0 * h)
    f.P.add('tail_2', r=22.0 * h + 1.4 * tremor)
    f.P.add('tail_3', r=26.0 * h + 1.8 * tremor)
    return f


# ------------------------------------------------------------------ feed (0.85s, blood_return@0.30)
def feed(t):
    f = Frame()
    # Unmistakable plump traveling blood bolus: mouth -> head -> neck_2 -> neck_1 -> neck_0 -> belly!
    suck = bump(t, 0.0, 0.10, 0.24)
    b_mouth = bump(t, 0.04, 0.13, 0.27)
    b_head = bump(t, 0.08, 0.18, 0.34)
    b_n2 = bump(t, 0.12, 0.22, 0.41)
    b_n1 = bump(t, 0.16, 0.26, 0.49)
    b_n0 = bump(t, 0.20, 0.30, 0.58)   # exact blood_return @ 0.30!
    b_belly = key(t, (0.0, 0.0), (0.20, 0.0), (0.34, 0.90), (0.46, 1.0), (0.66, 0.45), (0.85, 0.0))

    body_pose(
        f,
        x=-8.0 * suck + 10.0 * b_belly,
        r=2.2 * suck - 2.6 * b_belly,
        sx=-0.018 * suck + 0.026 * b_belly,
        sy=-0.014 * suck + 0.028 * b_belly,
    )

    f.P.add(
        'mouth',
        sx=-0.05 * suck + 0.11 * b_mouth,
        sy=-0.12 * suck + 0.12 * b_mouth,
    )
    f.P.add('lip_upper', y=-10.0 * suck + 8.0 * b_mouth)
    f.P.add('lip_lower', y=11.0 * suck - 9.0 * b_mouth)

    f.P.add(
        'head',
        x=-20.0 * suck + 10.0 * b_belly,
        y=-12.0 * suck + 14.0 * b_n1,
        r=6.0 * suck - 8.5 * b_n1 - 3.5 * b_belly,
        sx=0.075 * b_head - 0.02 * b_n2,
        sy=0.130 * b_head - 0.03 * b_n2,
    )

    for name, b_cur, b_prev, b_next, tilt in (
        ('neck_2', b_n2, b_head, b_n1, 6.2),
        ('neck_1', b_n1, b_n2, b_n0, -7.8),
        ('neck_0', b_n0, b_n1, b_belly, 5.8),
    ):
        f.P.add(
            name,
            r=tilt * b_cur - 2.6 * b_prev,
            y=8.0 * b_cur,
            sx=0.095 * b_cur - 0.025 * b_next,
            sy=0.205 * b_cur - 0.042 * b_prev - 0.035 * b_next,
        )

    f.P.add(
        'belly',
        x=6.0 * b_belly,
        y=22.0 * b_belly,
        sx=0.155 * b_belly,
        sy=0.220 * b_belly,
    )

    # Subtle crimson-warm flush as fresh blood warms the belly
    flush = bump(t, 0.18, 0.42, 0.80)
    f.tint = (1.0, 1.0 - 0.11 * flush, 1.0 - 0.12 * flush, 1.0)

    # Satisfied blissful eye squint on swallow
    bliss = hold(t, 0.16, 0.30, 0.56, 0.80)
    f.P.add('eye_far', sy=-0.56 * bliss)
    f.P.add('eye_near', sy=-0.60 * bliss)

    # Happy double wag cascading down tail_0..3!
    for i in range(4):
        lag = i * 0.028
        w = bump(t, 0.18 + lag, 0.33 + lag, 0.52 + lag) - 0.78 * bump(t, 0.42 + lag, 0.58 + lag, 0.80 + lag)
        f.P.add(f'tail_{i}', r=(6.0 + i * 3.2) * w)
    return f


# ------------------------------------------------------------------ hurt (0.60s)
def hurt(t):
    f = Frame()
    snap = key(t, (0.0, 0.0), (0.075, 1.0), (0.15, 0.72), (0.29, -0.22), (0.44, 0.08), (0.60, 0.0))
    jiggle = kick(t, 0.07, freq=5.4, damp=7.0) * (1.0 - ease(seg(t, 0.42, 0.60)))
    whip_lead = bump(t, 0.0, 0.045, 0.11)
    whip_back = bump(t, 0.045, 0.12, 0.34)

    # Strictly grounded: body dx <= 24px (budget <= 30px), |r| <= 4.5 deg, ds <= 0.056!
    body_pose(
        f,
        x=19.0 * snap,
        y=3.0 * max(0.0, snap),
        r=-4.0 * snap + 0.9 * jiggle,
        sx=-0.026 * snap + 0.012 * jiggle,
        sy=0.028 * snap - 0.011 * jiggle,
    )
    f.P.add(
        'belly',
        x=14.0 * snap - 8.0 * jiggle,
        y=12.0 * snap,
        sx=-0.065 * snap + 0.065 * jiggle,
        sy=0.095 * snap - 0.058 * jiggle,
    )

    # Sharp whiplash cascading back through neck_0..2 -> head
    f.P.add('neck_0', r=-11.0 * snap, x=18.0 * snap, y=8.0 * snap)
    f.P.add('neck_1', r=-9.5 * snap + 4.5 * whip_lead, x=14.0 * snap, y=6.0 * snap)
    f.P.add('neck_2', r=5.5 * whip_lead - 11.0 * whip_back, x=8.0 * whip_back)
    f.P.add('head', r=5.0 * whip_lead - 16.5 * whip_back + 3.2 * jiggle, x=14.0 * whip_back, y=14.0 * whip_back)

    gag = bump(t, 0.0, 0.09, 0.38)
    f.P.add('mouth', sx=0.14 * gag, sy=0.16 * gag)
    f.P.add('lip_upper', y=13.0 * gag)
    f.P.add('lip_lower', y=-15.0 * gag)

    f.P.add('eye_far', sy=-0.62 * hold(t, 0.0, 0.05, 0.22, 0.44))
    f.P.add('eye_near', sy=-0.66 * hold(t, 0.02, 0.08, 0.25, 0.48))

    tail_wave(f, t, 0.02, 0.15, 0.50, 15.0, lag_step=0.026)
    tail_wave(f, t, 0.18, 0.34, 0.58, -8.5, lag_step=0.024)
    return f


# ------------------------------------------------------------------ Salted-leech dead coil pose
DEAD_TINT = (0.66, 0.60, 0.67, 1.0)


def _apply_dead_coil(f, h_body, h_bel, h_n0, h_n1, h_n2, h_hd, h_tl, h_eyef, h_eyen, tint_h):
    """Gnarled, segmented salted-leech dead S/C-coil resting on y=0.

    Thick tubular volume 100% preserved (body sx=1.022, sy=0.962, r=+2.2 deg!).
    Head/mouth cascade low near y=0 slack-jawed; tail_0..3 curls stiffly upward-inward
    into a tense dead-worm hook!
    """
    body_pose(
        f,
        x=-6.0 * h_body,
        y=4.0 * h_body,
        r=2.2 * h_body,
        sx=0.022 * h_body,
        sy=-0.038 * h_body,   # sy = 0.962, ZERO pancake squash!
    )
    # Slightly knotted, slumped belly hugging right ON top of y=0 (never dips under floor!)
    f.P.add(
        'belly',
        r=2.5 * h_bel,
        x=-8.0 * h_bel,
        y=22.0 * h_bel,
        sx=0.068 * h_bel,
        sy=-0.068 * h_bel,
    )
    # Segmented spinal droop: neck_0 +y keeps ventral belly knuckle flush ON y=0 while neck_1/2/head rest slack low!
    f.P.add('neck_0', r=14.0 * h_n0, x=-4.0 * h_n0, y=20.0 * h_n0, sx=0.025 * h_n0, sy=-0.035 * h_n0)
    f.P.add('neck_1', r=14.8 * h_n1, x=-6.0 * h_n1, y=-18.0 * h_n1, sx=0.025 * h_n1, sy=-0.035 * h_n1)
    f.P.add('neck_2', r=9.8 * h_n2, x=-4.0 * h_n2, y=-16.0 * h_n2, sx=0.020 * h_n2, sy=-0.030 * h_n2)
    f.P.add('head', r=-21.5 * h_hd, x=-10.0 * h_hd, y=-10.0 * h_hd, sx=0.015 * h_hd, sy=-0.025 * h_hd)

    # Slack-jawed round sucker mouth lying low near y=0
    f.P.add('mouth', r=-6.0 * h_hd, sx=0.060 * h_hd, sy=-0.045 * h_hd)
    f.P.add('lip_upper', y=5.0 * h_hd)
    f.P.add('lip_lower', y=-9.5 * h_hd)

    # Eyes asynchronously sealed shut
    f.P.add('eye_far', sy=-0.68 * h_eyef)
    f.P.add('eye_near', sy=-0.70 * h_eyen)

    # Stiff upward-inward dead-worm hook curl on tail_0..3 (respecting tail_1 inner ROM!)
    tail_dead = (10.0, 11.5, 24.0, 29.0)
    for i, ang in enumerate(tail_dead):
        hi = h_tl[i]
        f.P.add(f'tail_{i}', r=ang * hi, y=(-4.0 if i == 0 else 0.0) * hi)

    f.tint = (
        1.0 + (DEAD_TINT[0] - 1.0) * tint_h,
        1.0 + (DEAD_TINT[1] - 1.0) * tint_h,
        1.0 + (DEAD_TINT[2] - 1.0) * tint_h,
        1.0,
    )


# ------------------------------------------------------------------ die (1.50s, collapse@1.20)
def die(t):
    """Salted Vampire Leech Writhe (撒盐抽搐 + 呕血蜷僵):
    Beat 1 (0.00-0.30s): Violent lethal shock recoil, tearing mouth wide in blood-gag, neck whipping back into taut hook.
    Beat 2 (0.30-0.76s): Two opposing rapid traveling peristaltic convulsions (hunch-coil @0.42s -> low vomit dry-heave @0.60s).
    Beat 3 (0.76-1.24s, collapse@1.20s): Sequential 0.05s-lag lockout into gnarled dead S/C-coil resting on floor.
    Beat 4 (1.24-1.50s): Faint post-mortem nerve twitch in tail_2/3 & lip_lower @1.34s; drained bloodless tint.
    """
    f = Frame()

    # Beat 3 sequential cascade factors (0.05s lag per front segment, landing at collapse=1.20s!)
    # Starts seamlessly right out of Beat 2B vomit heave (no awkward mid-air pop-up at t=0.86s!).
    h_body = _settle_curve(t, 0.68, 1.06, bounce_amp=0.0)
    h_bel = _settle_curve(t, 0.70, 1.10, bounce_amp=0.04)
    h_n0 = _settle_curve(t, 0.68, 1.05, bounce_amp=0.03)
    h_n1 = _settle_curve(t, 0.73, 1.10, bounce_amp=0.04)
    h_n2 = _settle_curve(t, 0.78, 1.15, bounce_amp=0.05)
    h_hd = _settle_curve(t, 0.83, 1.20, bounce_amp=0.08)   # hits floor right at collapse@1.20s!
    h_tl = [_settle_curve(t, 0.76 + i * 0.045, 1.12 + i * 0.032, bounce_amp=0.03) for i in range(4)]

    # Asynchronous eyes wincing shut during Beat 1 shock and remaining sealed
    h_eyef = clamp(ease(seg(t, 0.04, 0.16)) * 0.82 + 0.18 * ease(seg(t, 0.65, 1.05)))
    h_eyen = clamp(ease(seg(t, 0.09, 0.22)) * 0.82 + 0.18 * ease(seg(t, 0.70, 1.10)))
    # Pale drained bloodless tint setting in across writhe & collapse
    tint_h = ease(seg(t, 0.18, 1.24))

    _apply_dead_coil(f, h_body, h_bel, h_n0, h_n1, h_n2, h_hd, h_tl, h_eyef, h_eyen, tint_h)

    # Beat 1 (0.00-0.30s): violent shock recoil — body stays anchored, neck hooks sharply back, mouth tears open!
    shock = bump(t, 0.0, 0.14, 0.32)

    # Beat 2 (0.30-0.76s): TWO opposing traveling peristaltic convulsions (head -> neck -> belly -> tail!)
    # Convulsion A (~0.42s): unmistakable salted inward C-hunch! (belly high, chin tucked down, tail snapped tight UP!)
    sA_hd = bump(t, 0.24, 0.37, 0.52)
    sA_n2 = bump(t, 0.26, 0.39, 0.54)
    sA_n1 = bump(t, 0.28, 0.41, 0.56)
    sA_n0 = bump(t, 0.30, 0.43, 0.58)
    sA_bel = bump(t, 0.31, 0.43, 0.59)
    sA_tl = [bump(t, 0.31 + i * 0.022, 0.43 + i * 0.022, 0.59 + i * 0.022) for i in range(4)]

    # Convulsion B (~0.62s): opposite dry-heave blood-cough throwing head LOW-FORWARD gaping wide!
    sB_hd = bump(t, 0.48, 0.62, 0.82)
    sB_n2 = bump(t, 0.50, 0.64, 0.83)
    sB_n1 = bump(t, 0.52, 0.65, 0.84)
    sB_n0 = bump(t, 0.54, 0.66, 0.84)
    sB_bel = bump(t, 0.54, 0.66, 0.86)
    sB_tl = [bump(t, 0.54 + i * 0.020, 0.66 + i * 0.020, 0.86 + i * 0.020) for i in range(4)]

    # Dying recoil lift on tail/mid-spine around 0.84s before muscular lockout hits ground
    lock_arch = bump(t, 0.72, 0.86, 1.06)

    shudder = math.sin(TAU * 13.0 * t) * bump(t, 0.06, 0.44, 0.86)

    # Beat 4 (1.24-1.50s): eerie faint post-mortem nerve twitch around 1.34s!
    twitch = bump(t, 1.26, 1.33, 1.41) - 0.38 * bump(t, 1.37, 1.42, 1.48)

    # Keep body tightly anchored across ALL beats (dx <= 20px, |r| <= 4.2 deg, |s-1| <= 0.038, ds <= 0.066!)
    bx_add = 9.0 * shock + 8.0 * sA_bel - 6.0 * sB_bel
    br_add = -1.6 * shock - 2.4 * sA_bel + 1.8 * sB_bel + 0.45 * shudder
    bsx_add = -0.018 * shock - 0.024 * sA_bel + 0.018 * sB_bel
    bsy_add = 0.020 * shock + 0.024 * sA_bel - 0.016 * sB_bel
    f.P.add('body', x=bx_add, r=br_add, sx=bsx_add, sy=bsy_add)
    f.P.add('sucker', x=-0.9 * bx_add, r=-0.9 * br_add)

    # Belly churns dramatically between high salted hunch (A) and hollow dry-heave squeeze (B)
    f.P.add(
        'belly',
        x=12.0 * shock + 20.0 * sA_bel - 12.0 * sB_bel,
        y=12.0 * shock + 32.0 * sA_bel + 4.0 * sB_bel + 10.0 * lock_arch,
        r=-3.5 * shock + 4.0 * sA_bel - 3.0 * sB_bel,
        sx=-0.05 * shock - 0.088 * sA_bel + 0.090 * sB_bel,
        sy=0.07 * shock + 0.165 * sA_bel - 0.090 * sB_bel,
    )

    # Front spine: Beat 1 taut backward hook -> Beat 2A tight salted hunch -> Beat 2B low vomit cough!
    f.P.add(
        'neck_0',
        x=17.0 * shock + 28.0 * sA_n0 - 18.0 * sB_n0,
        y=14.0 * shock + 24.0 * sA_n0 + 14.0 * sB_n0 + 10.0 * lock_arch,
        r=-12.5 * shock - 8.5 * sA_n0 + 10.5 * sB_n0 - 3.5 * lock_arch + 1.0 * shudder,
        sx=-0.03 * sA_n0 + 0.048 * sB_n0,
        sy=0.05 * shock + 0.11 * sA_n0 - 0.048 * sB_n0,
    )
    f.P.add(
        'neck_1',
        x=11.0 * shock + 16.0 * sA_n1 - 22.0 * sB_n1,
        y=9.0 * shock + 8.0 * sA_n1 - 14.0 * sB_n1,
        r=-11.8 * shock + 10.2 * sA_n1 + 9.5 * sB_n1 - 1.2 * shudder,
        sx=-0.02 * sA_n1 + 0.048 * sB_n1,
        sy=0.04 * shock + 0.095 * sA_n1 - 0.048 * sB_n1,
    )
    f.P.add(
        'neck_2',
        x=5.0 * shock + 8.0 * sA_n2 - 20.0 * sB_n2,
        y=4.0 * shock - 9.0 * sA_n2 - 10.0 * sB_n2,
        r=-5.5 * shock + 6.8 * sA_n2 + 5.8 * sB_n2 + 1.4 * shudder,
        sy=0.07 * sA_n2 - 0.04 * sB_n2,
    )
    f.P.add(
        'head',
        x=7.0 * shock + 4.0 * sA_hd - 28.0 * sB_hd,
        y=12.0 * shock - 12.0 * sA_hd - 14.0 * sB_hd,
        r=-12.8 * shock - 6.0 * sA_hd - 14.5 * sB_hd + 2.0 * shudder + 1.4 * twitch,
    )

    # Mouth: rips wide on Beat 1 blood-gag -> clamps tight on Beat 2A pinch -> throws WIDE on Beat 2B vomit heave!
    gag_open = clamp(shock * 1.05 + sB_hd * 1.05, 0.0, 1.06)
    pinch_A = sA_hd
    f.P.add(
        'mouth',
        sx=0.145 * gag_open - 0.02 * pinch_A,
        sy=0.155 * gag_open - 0.125 * pinch_A,
    )
    f.P.add('lip_upper', y=15.0 * gag_open - 9.0 * pinch_A)
    f.P.add('lip_lower', y=-17.5 * gag_open + 10.5 * pinch_A + 7.0 * twitch)

    # Tail opposes head across both spasms, plus eerie post-mortem nerve twitch in tail_2/tail_3 @1.34s!
    t_shock = (-7.0, -10.0, -14.0, -18.0)
    t_spA = (11.0, 11.5, 25.0, 30.0)
    t_spB = (-9.0, -12.0, -18.0, -22.0)
    for i in range(4):
        tw_add = (0.0, 1.5, 6.2, 9.8)[i] * twitch
        f.P.add(
            f'tail_{i}',
            r=t_shock[i] * shock + t_spA[i] * sA_tl[i] + t_spB[i] * sB_tl[i] + tw_add,
        )
    return f


# ------------------------------------------------------------------ revive (1.40s)
def revive(t):
    f = Frame()
    # Exact match to die(1.50s) at t=0.0! Unfurls segment-by-segment REAR -> FRONT with returning crimson pulse.
    h_tl = [1.0 - ease(seg(t, 0.16 + (3 - i) * 0.05, 0.72 + (3 - i) * 0.05)) for i in range(4)]
    h_body = 1.0 - ease(seg(t, 0.24, 0.86))
    h_bel = 1.0 - ease(seg(t, 0.22, 0.82))
    h_n0 = 1.0 - ease(seg(t, 0.30, 0.90))
    h_n1 = 1.0 - ease(seg(t, 0.38, 0.98))
    h_n2 = 1.0 - ease(seg(t, 0.46, 1.06))
    h_hd = 1.0 - ease(seg(t, 0.54, 1.14))
    h_eyef = 1.0 - ease(seg(t, 0.64, 1.04))
    h_eyen = 1.0 - ease(seg(t, 0.70, 1.10))
    tint_h = 1.0 - ease(seg(t, 0.18, 0.94))

    _apply_dead_coil(f, h_body, h_bel, h_n0, h_n1, h_n2, h_hd, h_tl, h_eyef, h_eyen, tint_h)

    # Trembling pulse of returning crimson blood!
    stir = math.sin(TAU * 9.0 * t) * bump(t, 0.04, 0.20, 0.40)
    crimson_pulse = bump(t, 0.20, 0.46, 0.78) + 0.65 * bump(t, 0.56, 0.78, 1.06)
    tr, tg, tb, ta = f.tint
    f.tint = (
        clamp(tr + 0.14 * crimson_pulse),
        clamp(tg - 0.04 * crimson_pulse),
        clamp(tb - 0.05 * crimson_pulse),
        ta,
    )

    # Sequential haul-up wave & hungry waking hiss around 1.00s
    pump = bump(t, 0.26, 0.58, 0.96)
    hiss = bump(t, 0.76, 1.02, 1.36)
    f.P.add('body', r=-3.0 * hiss + 0.4 * stir, sx=-0.022 * pump + 0.018 * hiss, sy=0.028 * pump + 0.024 * hiss)
    f.P.add('belly', sx=0.085 * pump + 0.04 * hiss, sy=0.125 * pump + 0.05 * hiss, y=14.0 * pump)
    f.P.add('neck_0', r=-8.0 * hiss, y=10.0 * pump + 6.0 * hiss)
    f.P.add('neck_1', r=-6.5 * hiss, y=6.0 * hiss)
    f.P.add('neck_2', r=4.0 * bump(t, 0.40, 0.68, 0.94) - 2.0 * hiss)
    f.P.add('head', r=-7.5 * hiss + 1.2 * stir, y=12.0 * hiss)
    f.P.add('mouth', sx=0.12 * hiss, sy=0.13 * hiss)
    f.P.add('lip_upper', y=11.0 * hiss)
    f.P.add('lip_lower', y=-13.0 * hiss + 4.0 * stir)
    f.P.add('tail_2', r=4.5 * stir)
    f.P.add('tail_3', r=7.0 * stir)
    tail_wave(f, t, 0.68, 0.98, 1.36, 11.0, lag_step=0.036)
    return f


# ------------------------------------------------------------------ summon (1.20s)
def summon(t):
    f = Frame()
    # Genuine TWO-STEP inchworm crawl-in from right (alternating front reach & rear hump pull-up!), ending in hiss
    step1_adv = ease(seg(t, 0.08, 0.40))
    step2_adv = ease(seg(t, 0.44, 0.78))
    root_x = 96.0 * (1.0 - 0.52 * step1_adv - 0.48 * step2_adv)
    f.P.add('root', x=root_x)

    # Two distinct inchworm arch-hump cycles (pull rear up -> reach front left!)
    hump1 = bump(t, 0.00, 0.19, 0.38)
    reach1 = bump(t, 0.22, 0.37, 0.52)
    hump2 = bump(t, 0.38, 0.56, 0.74)
    reach2 = bump(t, 0.58, 0.72, 0.88)
    hump = hump1 + 0.88 * hump2
    reach = reach1 + 0.85 * reach2
    rear = bump(t, 0.72, 0.92, 1.18)

    # Body shifts subtly within budget (dx <= 30px, |r| <= 4.5 deg, |s-1| <= 0.036, ds <= 0.070!)
    body_pose(
        f,
        x=14.0 * hump - 12.0 * reach,
        y=8.0 * hump,
        r=2.8 * reach - 3.6 * rear,
        sx=-0.032 * hump + 0.030 * reach,
        sy=0.034 * hump - 0.026 * reach + 0.018 * rear,
        anchor=True,
        anchor_str=0.35 + 0.65 * clamp(reach + rear),
    )

    # Sucker visibly peels & scoots forward during each hump, plants solid on each reach!
    scoot = hump1 + 0.85 * hump2
    f.P.add('sucker', x=-18.0 * scoot, y=14.0 * scoot, r=5.0 * scoot)

    # Big readable arched belly + spine inchworm loops!
    f.P.add(
        'belly',
        x=16.0 * hump - 10.0 * reach,
        y=36.0 * hump - 4.0 * reach + 10.0 * rear,
        sx=-0.088 * hump + 0.068 * reach + 0.06 * rear,
        sy=0.175 * hump - 0.055 * reach + 0.08 * rear,
    )
    f.P.add('neck_0', r=-9.5 * hump + 9.0 * reach - 12.0 * rear, x=28.0 * hump - 20.0 * reach, y=26.0 * hump + 10.0 * reach + 12.0 * rear)
    f.P.add('neck_1', r=13.0 * hump + 7.5 * reach - 9.0 * rear, x=22.0 * hump - 22.0 * reach, y=6.0 * hump - 10.0 * reach + 8.0 * rear)
    f.P.add('neck_2', r=8.2 * hump + 4.5 * reach + 4.0 * rear, x=10.0 * hump - 20.0 * reach, y=-14.0 * hump - 6.0 * reach)
    f.P.add('head', r=-5.5 * hump - 14.0 * reach - 4.0 * rear, x=6.0 * hump - 24.0 * reach, y=-18.0 * hump - 6.0 * reach + 14.0 * rear)

    hiss = bump(t, 0.72, 0.92, 1.15)
    f.P.add('mouth', sx=0.14 * hiss - 0.04 * hump, sy=0.15 * hiss - 0.08 * hump)
    f.P.add('lip_upper', y=13.0 * hiss - 5.0 * hump)
    f.P.add('lip_lower', y=-15.0 * hiss + 6.0 * hump)
    f.P.add('eye_far', sy=-0.25 * hump + 0.08 * hiss)
    f.P.add('eye_near', sy=-0.28 * hump + 0.08 * hiss)

    for i, amp in enumerate((9.0, 10.5, 18.0, 22.0)):
        f.P.add(f'tail_{i}', r=amp * hump - 0.45 * amp * reach + (6.0 + i * 2.5) * bump(t, 0.68 + i * 0.03, 0.92 + i * 0.03, 1.18))
    return f


# ------------------------------------------------------------------ power_up (1.30s)
def power_up(t):
    f = Frame()
    # Anchored coiled gather -> tall rearing muscular hiss w/ traveling peristaltic ring swell -> crisp settle
    gather = key(t, (0.0, 0.0), (0.24, 1.0), (0.34, 0.86), (0.50, 0.0), (1.30, 0.0))
    swell = key(t, (0.0, 0.0), (0.28, 0.0), (0.50, 0.96), (0.68, 1.0), (0.88, 0.70), (1.10, -0.07), (1.30, 0.0))
    tremor = math.sin(TAU * 11.0 * t) * hold(t, 0.46, 0.56, 0.76, 0.88)

    body_pose(
        f,
        x=14.0 * gather - 8.0 * swell,
        y=-2.0 * gather + 4.0 * swell,
        r=3.2 * gather - 4.8 * swell + 0.6 * tremor,
        sx=-0.030 * gather + 0.026 * swell,
        sy=-0.020 * gather + 0.036 * swell,
    )

    f.P.add(
        'belly',
        x=12.0 * gather - 4.0 * swell,
        y=10.0 * gather + 22.0 * swell,
        sx=-0.055 * gather + 0.125 * swell,
        sy=0.070 * gather + 0.165 * swell,
    )

    for i in range(3):
        ring = bump(t, 0.24 + i * 0.085, 0.54 + i * 0.085, 1.04 + i * 0.075)
        f.P.add(
            f'neck_{i}',
            r=(8.5 - i * 2.0) * gather - (13.5 - i * 4.5) * swell + 0.9 * tremor,
            x=(12.0 - i * 2.0) * gather + (6.0 - i * 4.0) * swell,
            y=-6.0 * gather + (14.0 - i * 2.0) * swell,
            sx=0.055 * ring,
            sy=0.115 * ring,
        )

    f.P.add(
        'head',
        x=8.0 * gather - 6.0 * swell,
        y=-14.0 * gather + 18.0 * swell,
        r=-4.0 * gather + 4.5 * swell + 1.5 * tremor,
    )

    f.P.add('mouth', sx=0.01 * gather + 0.17 * swell, sy=-0.11 * gather + 0.18 * swell)
    f.P.add('lip_upper', y=-7.0 * gather + 15.0 * swell)
    f.P.add('lip_lower', y=8.5 * gather - 18.0 * swell)

    # Fierce crimson-warm blood-rush tint on peak hiss
    rush = bump(t, 0.34, 0.64, 1.06)
    f.tint = (1.0, 1.0 - 0.09 * rush, 1.0 - 0.10 * rush, 1.0)

    fierce = hold(t, 0.34, 0.52, 0.78, 1.06)
    f.P.add('eye_far', sy=-0.42 * fierce)
    f.P.add('eye_near', sy=-0.48 * fierce)

    tail_wave(f, t, 0.04, 0.26, 0.52, -9.5, lag_step=0.032)
    tail_wave(f, t, 0.32, 0.64, 1.22, 16.0, lag_step=0.040)
    return f


FUNCS = {
    'idle_loop': idle,
    'attack': attack,
    'cast': cast,
    'curl': curl,
    'feed': feed,
    'hurt': hurt,
    'die': die,
    'revive': revive,
    'summon': summon,
    'power_up': power_up,
}
