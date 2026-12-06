"""Sanguine Leech — fleshy peristaltic waves, anchored suction, crisp contact beats, and tubular slump death."""
import math
from rigutil import Frame, TAU, clamp, key, hold, bump, ease, ease_out, seg, kick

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


def body_pose(f, x=0.0, y=0.0, r=0.0, sx=0.0, sy=0.0, anchor=True):
    """Move `body` while keeping floor contact and optional planted rear `sucker`."""
    bsx = 1.0 + sx
    bsy = 1.0 + sy
    # Keep bottom under body/belly near y=0 when scaling vertically or rocking.
    rad = math.radians(r)
    c, s = math.cos(rad), math.sin(rad)
    tilt_lift = max(0.0, 175.0 * s) + max(0.0, -180.0 * s) * 0.55
    by = 171.0 * sy + tilt_lift + y
    f.P.add('body', r=r, x=x, y=by, sx=sx, sy=sy)
    if anchor:
        # Local offset of sucker relative to body is (157, -133).
        # Compute counter-transform so sucker pad stays near its rest ground position.
        lx, ly = 157.0, -133.0
        wx = x + c * bsx * lx - s * bsy * ly - lx
        wy = by + s * bsx * lx + c * bsy * ly - ly
        inv_x = (c * (-wx) + s * (-wy)) / max(bsx, 0.5)
        inv_y = (-s * (-wx) + c * (-wy)) / max(bsy, 0.5)
        ssx = clamp(1.0 / bsx, 0.88, 1.14) - 1.0
        ssy = clamp(1.0 / bsy, 0.88, 1.14) - 1.0
        f.P.add('sucker', r=-0.82 * r, x=0.85 * inv_x, y=0.82 * inv_y, sx=ssx, sy=ssy)


def tail_wave(f, t, start, peak, end, strength, lag_step=0.042):
    """Cascading fleshy whip down tail_0..3."""
    gains = (0.45, 0.72, 1.0, 1.22)
    for i, g in enumerate(gains):
        lag = i * lag_step
        f.P.add(f'tail_{i}', r=strength * g * bump(t, start + lag, peak + lag, end + lag))


def idle(t):
    f = Frame()
    # Traveling peristaltic breathing wave rolling rear -> belly -> neck_0..2 -> head
    wb = cwave(t, 0.0, 4.0)
    wr = cwave(t, 0.25, 4.0)
    # Curious mid-cycle forward-down sniff
    sniff = bump(t, 1.48, 2.02, 2.68)
    sniff_bob = bump(t, 1.65, 1.98, 2.38) - 0.45 * bump(t, 2.05, 2.32, 2.66)

    body_pose(
        f,
        x=-10.0 * wr - 8.0 * sniff,
        r=2.8 * cwave(t, 0.2, 4.0) + 2.2 * sniff,
        sx=0.032 * wb - 0.014 * sniff,
        sy=-0.026 * wb + 0.015 * sniff,
    )

    wbel = cwave(t, 0.55, 4.0)
    f.P.add('belly', x=-4.0 * wbel, y=7.0 * wbel, sx=0.052 * wbel, sy=0.068 * wbel, r=-1.4 * wbel)

    neck_amps = (3.4, 4.0, 3.6)
    for i, amp in enumerate(neck_amps):
        h = cwave(t, 0.65 + i * 0.62, 4.0)
        bulge = cwave(t, 0.45 + i * 0.68, 4.0)
        f.P.add(
            f'neck_{i}',
            r=amp * h + (1.4 - i * 0.4) * sniff,
            y=(3.0 + i * 1.2) * cwave(t, 0.9 + i * 0.5, 4.0),
            sx=0.020 * bulge,
            sy=0.034 * bulge,
        )

    wh = cwave(t, 1.55, 4.0)
    f.P.add(
        'head',
        r=-5.8 * wh - 4.5 * sniff_bob,
        x=-8.0 * cwave(t, 1.15, 4.0) - 9.0 * sniff,
        y=13.0 * cwave(t, 1.30, 4.0) - 10.0 * sniff_bob,
        sx=0.018 * cwave(t, 1.85, 4.0),
        sy=0.022 * cwave(t, 1.85, 4.0),
    )

    # Hungry rubbery sucker pulse (2.0s harmonic + sniff flare)
    wm = cwave(t, 0.35, 2.0)
    wl = cwave(t, 0.65, 2.0)
    f.P.add('mouth', sx=0.050 * wm + 0.048 * sniff, sy=0.058 * wm + 0.052 * sniff)
    f.P.add('lip_upper', y=6.5 * wl + 5.0 * sniff)
    f.P.add('lip_lower', y=-8.0 * wl - 6.0 * sniff)

    # Asynchronous fleshy S-curl tail sway + faint tip flick
    tail_amps = (4.8, 7.2, 9.6, 11.5)
    for i, amp in enumerate(tail_amps):
        st = cwave(t, 0.35 + i * 0.62, 4.0)
        flick = (0.18 * i) * cwave(t, 0.8 + i * 0.5, 2.0)
        f.P.add(f'tail_{i}', r=amp * (st + flick))

    # Asymmetric double blink + slight alert widen on sniff
    blink1_f = bump(t, 2.06, 2.17, 2.34)
    blink1_n = bump(t, 2.10, 2.21, 2.38)
    blink2_f = bump(t, 2.52, 2.61, 2.75)
    blink2_n = bump(t, 2.56, 2.65, 2.79)
    alert = 0.07 * bump(t, 1.50, 1.82, 2.06)
    f.P.add('eye_far', sy=alert - 0.60 * blink1_f - 0.54 * blink2_f)
    f.P.add('eye_near', sy=alert - 0.62 * blink1_n - 0.56 * blink2_n)
    return f


def attack(t):
    f = Frame()
    # S-coil rearing anticipation -> explosive snap lunge hitting 0.46s w/ 3-frame hitstop -> weighty recoil
    wind = key(t, (0.0, 0.0), (0.12, 0.55), (0.24, 1.0), (0.30, 0.96), (0.40, 0.0), (1.12, 0.0))
    lunge = key(
        t,
        (0.0, 0.0),
        (0.29, 0.0),
        (0.38, 0.52),
        (0.46, 1.0),   # exact bite_contact!
        (0.51, 1.0),   # 3-frame crisp hitstop
        (0.60, 0.72),
        (0.78, -0.24), # weighty pull-back recoil overshoot
        (0.95, 0.06),
        (1.12, 0.0),
    )
    impact_jiggle = kick(t, 0.46, freq=4.2, damp=7.5) * (1.0 - ease(seg(t, 0.85, 1.12)))

    body_pose(
        f,
        x=46.0 * wind - 72.0 * lunge,
        y=6.0 * wind - 4.0 * max(0.0, lunge),
        r=-8.0 * wind + 8.5 * lunge + 1.4 * impact_jiggle,
        sx=-0.070 * wind + 0.060 * lunge + 0.025 * impact_jiggle,
        sy=0.075 * wind - 0.052 * lunge - 0.022 * impact_jiggle,
    )

    f.P.add('belly', sx=-0.045 * wind - 0.035 * lunge + 0.045 * impact_jiggle,
            sy=0.068 * wind - 0.025 * lunge - 0.040 * impact_jiggle,
            y=10.0 * wind - 6.0 * lunge, r=-3.0 * wind + 2.5 * lunge)

    # S-coil neck on anticipation (rear neck up-back, front aims forward), straightens explosively on lunge
    f.P.add('neck_0', x=14.0 * wind - 18.0 * lunge, y=10.0 * wind - 4.0 * lunge,
            r=-6.8 * wind + 4.8 * lunge, sx=-0.02 * wind + 0.04 * lunge, sy=0.04 * wind - 0.02 * lunge)
    f.P.add('neck_1', x=10.0 * wind - 22.0 * lunge, y=6.0 * wind - 2.0 * lunge,
            r=-4.2 * wind + 3.6 * lunge, sx=-0.02 * wind + 0.04 * lunge, sy=0.03 * wind - 0.02 * lunge)
    f.P.add('neck_2', x=4.0 * wind - 24.0 * lunge,
            r=5.2 * wind + 2.4 * lunge, sx=0.03 * lunge, sy=-0.02 * lunge)

    head_lag = bump(t, 0.28, 0.37, 0.46)
    f.P.add('head',
            x=4.0 * wind - 34.0 * lunge,
            y=18.0 * wind - 12.0 * lunge,
            r=2.2 * wind - 4.5 * head_lag - 8.5 * lunge + 2.2 * impact_jiggle)

    # Wide toothy gape right before contact, violent clamp shut ON contact!
    gape = key(t, (0.0, 0.0), (0.14, 0.45), (0.28, 0.92), (0.40, 1.0), (0.455, 0.0), (1.12, 0.0))
    clamp_jaw = key(t, (0.0, 0.0), (0.43, 0.0), (0.46, 1.0), (0.55, 0.95), (0.76, 0.20), (0.94, 0.0), (1.12, 0.0))
    f.P.add('mouth',
            sx=0.14 * gape + 0.03 * clamp_jaw,
            sy=0.13 * gape - 0.12 * clamp_jaw)
    f.P.add('lip_upper', y=12.0 * gape - 9.0 * clamp_jaw)
    f.P.add('lip_lower', y=-14.0 * gape + 10.0 * clamp_jaw)

    # Fierce eye squint on lunge & recoil
    squint = hold(t, 0.22, 0.38, 0.56, 0.86)
    f.P.add('eye_far', sy=-0.42 * squint)
    f.P.add('eye_near', sy=-0.48 * squint)

    # Tail braces in windup, cracks behind in recoil
    tail_wave(f, t, 0.02, 0.24, 0.48, -7.5, lag_step=0.03)
    tail_wave(f, t, 0.32, 0.58, 1.04, 12.5, lag_step=0.038)
    return f


def cast(t):
    f = Frame()
    # Deep dry-heave abdominal contraction rolling belly -> neck -> mouth, spitting parasite at 0.62s
    heave1 = bump(t, 0.04, 0.21, 0.40)
    crouch = key(t, (0.0, 0.0), (0.22, 0.55), (0.38, 1.0), (0.49, 0.95), (0.62, 0.0), (1.45, 0.0))
    spit = key(
        t,
        (0.0, 0.0),
        (0.49, 0.0),
        (0.62, 1.0),    # exact parasite_release!
        (0.68, 0.92),   # crisp expel hold
        (0.86, -0.32),  # strong kickback recoil
        (1.06, 0.10),
        (1.25, -0.04),
        (1.45, 0.0),
    )
    pant = bump(t, 0.96, 1.12, 1.38)

    body_pose(
        f,
        x=32.0 * crouch + 24.0 * heave1 - 16.0 * max(0.0, spit) + 34.0 * max(0.0, -spit),
        r=-6.2 * crouch - 2.5 * heave1 + 5.8 * spit,
        sx=-0.068 * crouch + 0.042 * spit + 0.024 * pant,
        sy=0.072 * crouch - 0.040 * spit - 0.020 * pant,
    )

    bel_bulge = bump(t, 0.06, 0.28, 0.56) + 0.4 * pant
    bel_squeeze = bump(t, 0.48, 0.62, 0.88)
    f.P.add('belly',
            sx=0.095 * bel_bulge - 0.045 * bel_squeeze,
            sy=0.125 * bel_bulge - 0.055 * bel_squeeze,
            y=12.0 * bel_bulge - 8.0 * bel_squeeze)

    # Traveling regurgitation lump surging up neck_0 -> neck_1 -> neck_2
    for i in range(3):
        t0 = 0.16 + i * 0.09
        tp = 0.36 + i * 0.09
        t1 = 0.64 + i * 0.08
        lump = bump(t, t0, tp, t1)
        alt = -1.0 if i % 2 == 0 else 1.0
        f.P.add(
            f'neck_{i}',
            r=alt * 4.8 * lump - (3.5 - i * 0.8) * crouch + (3.6 - i * 0.5) * spit,
            x=8.0 * crouch - (12.0 + i * 3.0) * spit,
            y=6.0 * crouch,
            sx=0.045 * lump,
            sy=0.082 * lump,
        )

    f.P.add(
        'head',
        x=12.0 * crouch - 30.0 * spit,
        y=22.0 * crouch + 8.0 * heave1 - 12.0 * spit - 6.0 * pant,
        r=-6.0 * crouch - 4.0 * heave1 + 7.2 * spit + 2.5 * pant,
        sx=0.03 * bump(t, 0.44, 0.58, 0.78),
        sy=0.04 * bump(t, 0.44, 0.58, 0.78),
    )

    # Tight gag before huge gaping cough!
    gag = bump(t, 0.14, 0.34, 0.52)
    flare = key(t, (0.0, 0.0), (0.50, 0.0), (0.62, 1.0), (0.72, 0.85), (0.94, 0.0), (1.45, 0.0))
    f.P.add('mouth',
            sx=0.02 * gag + 0.17 * flare + 0.05 * pant,
            sy=-0.09 * gag + 0.16 * flare + 0.05 * pant)
    f.P.add('lip_upper', y=-5.0 * gag + 12.0 * flare + 4.0 * pant)
    f.P.add('lip_lower', y=6.0 * gag - 16.0 * flare - 5.0 * pant)

    wince = hold(t, 0.12, 0.34, 0.68, 0.96)
    f.P.add('eye_far', sy=-0.50 * wince)
    f.P.add('eye_near', sy=-0.54 * wince)

    tail_wave(f, t, 0.06, 0.36, 0.64, 7.0, lag_step=0.038)
    tail_wave(f, t, 0.48, 0.72, 1.32, -12.0, lag_step=0.045)
    return f


def curl(t):
    f = Frame()
    # Quick preparatory lift -> unmistakable tight defensive arched hump -> elastic unfurl
    prep = bump(t, 0.0, 0.10, 0.22)
    h = key(
        t,
        (0.0, 0.0),
        (0.11, -0.08),
        (0.26, 0.72),
        (0.38, 1.0),   # exact curl_contact!
        (0.54, 1.03),  # tense guard clinch
        (0.70, 0.98),
        (0.92, -0.08), # slight open rebound
        (1.10, 0.0),
    )
    tremor = math.sin(TAU * 7.5 * t) * hold(t, 0.34, 0.42, 0.62, 0.72)

    body_pose(
        f,
        x=36.0 * h - 8.0 * prep,
        y=-4.0 * h,
        r=3.2 * h - 2.2 * prep + 0.6 * tremor,
        sx=-0.105 * h,
        sy=0.125 * h,
    )
    f.P.add('belly', sx=-0.075 * h, sy=0.145 * h, y=22.0 * h, x=14.0 * h)

    # Low, tight protective C-coil: thick hunched back dipping the chin/face LOW inward (distinct from tall attack/cast!)
    # (Distribute bend across neck_0..2 & keep neck_2->head relative compression clean so chin never folds.)
    f.P.add('neck_0', r=-1.5 * h, x=26.0 * h, y=14.0 * h, sx=-0.02 * h, sy=0.08 * h)
    f.P.add('neck_1', r=11.5 * h, x=22.0 * h, y=4.0 * h, sy=0.06 * h)
    f.P.add('neck_2', r=11.0 * h, x=12.0 * h, y=-10.0 * h, sy=0.03 * h)
    f.P.add('head', r=-4.5 * h + 0.8 * tremor, x=4.0 * h, y=-10.0 * h)

    # Tightly puckered defensive maw & squinted eyes
    f.P.add('mouth', sx=0.02 * h, sy=-0.11 * h)
    f.P.add('lip_upper', y=-7.0 * h)
    f.P.add('lip_lower', y=8.0 * h)
    f.P.add('eye_far', sy=-0.62 * max(0.0, h))
    f.P.add('eye_near', sy=-0.64 * max(0.0, h))

    # Tail curls tightly forward-up hugging the rear flank
    f.P.add('tail_0', r=7.5 * h)
    f.P.add('tail_1', r=12.0 * h)
    f.P.add('tail_2', r=15.5 * h + 1.2 * tremor)
    f.P.add('tail_3', r=15.0 * h + 1.5 * tremor)
    return f


def feed(t):
    f = Frame()
    # Visceral blood-gulping: latch/suck -> visible plump bolus traveling mouth -> head -> neck_2 -> neck_1 -> neck_0 -> belly!
    suck = bump(t, 0.0, 0.11, 0.27)
    gulp_head = bump(t, 0.05, 0.16, 0.34)
    b_n2 = bump(t, 0.08, 0.20, 0.42)
    b_n1 = bump(t, 0.13, 0.25, 0.49)
    b_n0 = bump(t, 0.18, 0.30, 0.57)   # exact blood_return @ 0.30!
    b_belly = key(t, (0.0, 0.0), (0.18, 0.0), (0.32, 0.92), (0.44, 1.0), (0.64, 0.48), (0.85, 0.0))

    body_pose(
        f,
        x=-14.0 * suck + 18.0 * b_belly,
        r=3.8 * suck - 4.6 * b_belly,
        sx=-0.028 * suck + 0.048 * b_belly,
        sy=-0.020 * suck + 0.058 * b_belly,
    )

    # Sequential plump bolus rings (+ slight pinch ahead/behind)
    f.P.add('mouth', sx=-0.03 * suck + 0.07 * gulp_head, sy=-0.10 * suck + 0.09 * gulp_head)
    f.P.add('lip_upper', y=-8.0 * suck + 5.0 * gulp_head)
    f.P.add('lip_lower', y=9.0 * suck - 6.0 * gulp_head)

    f.P.add('head',
            x=-16.0 * suck + 12.0 * b_belly,
            y=-10.0 * suck + 14.0 * b_n1,
            r=5.2 * suck - 6.8 * b_n1 - 3.0 * b_belly,
            sx=0.055 * gulp_head, sy=0.095 * gulp_head)

    for name, b_cur, b_prev, tilt in (
        ('neck_2', b_n2, gulp_head, 4.5),
        ('neck_1', b_n1, b_n2, -5.0),
        ('neck_0', b_n0, b_n1, 4.2),
    ):
        f.P.add(
            name,
            r=tilt * b_cur - 2.0 * b_prev,
            sx=0.052 * b_cur,
            sy=0.118 * b_cur - 0.022 * b_prev,
        )

    f.P.add('belly', sx=0.115 * b_belly, sy=0.155 * b_belly, y=14.0 * b_belly)

    # Satisfied blissful eye squint on swallow
    bliss = hold(t, 0.16, 0.30, 0.56, 0.80)
    f.P.add('eye_far', sy=-0.52 * bliss)
    f.P.add('eye_near', sy=-0.56 * bliss)

    # Happy double wag down tail_0..3!
    wag1 = bump(t, 0.18, 0.33, 0.52)
    wag2 = bump(t, 0.42, 0.58, 0.80)
    for i in range(4):
        lag = i * 0.028
        w = bump(t, 0.18 + lag, 0.33 + lag, 0.52 + lag) - 0.72 * bump(t, 0.42 + lag, 0.58 + lag, 0.80 + lag)
        f.P.add(f'tail_{i}', r=(5.0 + i * 2.5) * w)
    return f


def hurt(t):
    f = Frame()
    snap = key(t, (0.0, 0.0), (0.075, 1.0), (0.15, 0.72), (0.29, -0.24), (0.44, 0.09), (0.60, 0.0))
    jiggle = kick(t, 0.07, freq=5.2, damp=6.8) * (1.0 - ease(seg(t, 0.42, 0.60)))
    whip_lead = bump(t, 0.0, 0.045, 0.12)
    whip_back = bump(t, 0.05, 0.12, 0.34)

    body_pose(
        f,
        x=54.0 * snap,
        y=6.0 * max(0.0, snap),
        r=-8.2 * snap + 1.8 * jiggle,
        sx=-0.075 * snap + 0.032 * jiggle,
        sy=0.078 * snap - 0.028 * jiggle,
    )
    f.P.add('belly', sx=-0.045 * snap + 0.055 * jiggle, sy=0.070 * snap - 0.048 * jiggle, y=8.0 * snap)

    f.P.add('neck_0', r=-6.2 * snap, x=10.0 * snap)
    f.P.add('neck_1', r=-4.8 * snap + 2.5 * whip_lead, x=6.0 * snap)
    f.P.add('neck_2', r=3.5 * whip_lead - 6.5 * whip_back)
    f.P.add('head', r=2.2 * whip_lead - 10.5 * whip_back + 2.2 * jiggle, x=12.0 * snap, y=10.0 * whip_back)

    gag = bump(t, 0.0, 0.09, 0.38)
    f.P.add('mouth', sx=0.12 * gag, sy=0.14 * gag)
    f.P.add('lip_upper', y=10.0 * gag)
    f.P.add('lip_lower', y=-12.0 * gag)

    wince = hold(t, 0.0, 0.06, 0.22, 0.46)
    f.P.add('eye_far', sy=-0.56 * wince)
    f.P.add('eye_near', sy=-0.60 * wince)

    tail_wave(f, t, 0.02, 0.15, 0.50, 12.5, lag_step=0.028)
    tail_wave(f, t, 0.18, 0.34, 0.58, -6.5, lag_step=0.025)
    return f


def _apply_dead_pose(f, h, tremor=0.0):
    """Believable, thick tubular slumped death pose (NEVER a flat pancake!).

    At h=1: body keeps scaleY = 0.85 (sx*sy = 0.918!). The entire front spine
    topples forward-down so neck & lax head rest flush along the y=0 floor,
    while tail_0..3 uncurls & lies limp flat along the ground.
    """
    f.P.add(
        'body',
        r=9.5 * h + 0.8 * tremor,
        x=-8.0 * h,
        y=6.0 * h,
        sx=0.080 * h,
        sy=-0.150 * h,   # scaleY = 0.850, volume ratio = 1.080 * 0.850 = 0.918!
    )
    # Keep rear pad flush on the cave floor as body tilts forward
    f.P.add('sucker', r=-9.5 * h, x=-6.0 * h, y=-54.0 * h, sx=-0.04 * h, sy=0.08 * h)
    # Soft plump belly settle outward flush on y=0
    f.P.add('belly', r=0.5 * h, x=-10.0 * h, y=26.0 * h, sx=0.085 * h, sy=-0.065 * h)

    # Gradual smooth downward droop along front chain resting neck & slack head right on y=0
    f.P.add('neck_0', r=8.0 * h, x=-10.0 * h, y=22.0 * h, sx=0.03 * h, sy=-0.03 * h)
    f.P.add('neck_1', r=8.5 * h, x=-8.0 * h, y=8.0 * h, sx=0.025 * h, sy=-0.025 * h)
    f.P.add('neck_2', r=7.5 * h, x=-6.0 * h, y=0.0 * h, sx=0.02 * h, sy=-0.02 * h)
    # Counter-tilt on head levels the slack half-open mouth right along the floor
    f.P.add('head', r=-11.0 * h - 1.2 * tremor, x=-8.0 * h, y=4.0 * h)

    # Slack half-open round mouth resting limp (keeps min_sy >= 0.94, thick tubular rim!)
    f.P.add('mouth', sx=0.045 * h, sy=-0.055 * h)
    f.P.add('lip_upper', y=-2.5 * h)
    f.P.add('lip_lower', y=3.0 * h)

    # Drooping closed eyes
    f.P.add('eye_far', sy=-0.62 * h)
    f.P.add('eye_near', sy=-0.64 * h)

    # Rear curled tail uncurls & relaxes limp flat right along y=0
    f.P.add('tail_0', r=-8.0 * h, y=-34.0 * h)
    f.P.add('tail_1', r=-7.5 * h, y=-8.0 * h)
    f.P.add('tail_2', r=-10.5 * h)
    f.P.add('tail_3', r=-14.5 * h)

    # Subtle desaturated dim tint
    f.tint = (1.0 - 0.24 * h, 1.0 - 0.26 * h, 1.0 - 0.22 * h, 1.0)


def die(t):
    f = Frame()
    # Beat 1 (0.00-0.28s): sharp death-spasm recoil & gasping open maw
    spasm = bump(t, 0.0, 0.13, 0.34)
    # Beat 2 (0.26-0.54s): neck arches slightly losing muscular tension + faint shudder
    hang = bump(t, 0.24, 0.40, 0.62)
    # Beat 3 (0.44-1.20s): accelerating heavy topple/slump onto floor, micro-thud at collapse=1.20s
    slump = key(
        t,
        (0.0, 0.0),
        (0.28, 0.0),
        (0.46, 0.08),
        (0.68, 0.42),
        (0.88, 0.86),
        (0.98, 1.03),   # first soft fleshy thud
        (1.09, 0.96),   # slight meaty bounce
        (1.20, 1.0),    # exact collapse event!
        (1.50, 1.0),
    )
    thud_squash = bump(t, 0.91, 1.00, 1.22)
    shudder = math.sin(TAU * 9.0 * t) * bump(t, 0.10, 0.34, 0.60)
    # Delayed limp death-twitch on rear tail (~1.05s)
    twitch = bump(t, 0.98, 1.06, 1.21) - 0.45 * bump(t, 1.12, 1.19, 1.30)

    _apply_dead_pose(f, slump, tremor=shudder)

    # Layer Beat 1 spasm & Beat 2 arch on top
    f.P.add('body', x=32.0 * spasm + 10.0 * hang, r=-7.8 * spasm - 3.5 * hang,
            sx=-0.055 * spasm + 0.025 * thud_squash, sy=0.062 * spasm - 0.022 * thud_squash)
    f.P.add('belly', sx=-0.03 * spasm + 0.045 * hang + 0.045 * thud_squash,
            sy=0.05 * spasm + 0.04 * hang - 0.035 * thud_squash)
    f.P.add('neck_0', r=-6.2 * spasm - 3.8 * hang)
    f.P.add('neck_1', r=-4.5 * spasm + 2.8 * hang)
    f.P.add('neck_2', r=-3.0 * spasm + 5.0 * hang)
    f.P.add('head', r=-8.0 * spasm + 6.0 * hang + 3.0 * thud_squash,
            y=16.0 * spasm + 8.0 * hang - 6.0 * thud_squash)

    # Gasp open during spasm, sighing slack settle on thud
    gasp = bump(t, 0.02, 0.16, 0.56)
    f.P.add('mouth', sx=0.13 * gasp + 0.03 * thud_squash, sy=0.14 * gasp - 0.02 * thud_squash)
    f.P.add('lip_upper', y=11.0 * gasp)
    f.P.add('lip_lower', y=-13.0 * gasp - 4.0 * thud_squash)

    # Eyes briefly pop wide in shock then droop shut as slump progresses
    shock = bump(t, 0.0, 0.08, 0.24)
    f.P.add('eye_far', sy=0.14 * shock)
    f.P.add('eye_near', sy=0.14 * shock)

    # Tail tenses on spasm, flops delayed, then gives 1 limp twitch around 1.05s
    tail_lag = bump(t, 0.56, 0.80, 1.04)
    f.P.add('tail_0', r=6.5 * spasm + 4.0 * tail_lag)
    f.P.add('tail_1', r=9.5 * spasm + 6.5 * tail_lag + 3.0 * twitch)
    f.P.add('tail_2', r=11.5 * spasm + 8.5 * tail_lag + 8.5 * twitch)
    f.P.add('tail_3', r=10.0 * spasm + 10.0 * tail_lag + 12.0 * twitch)
    return f


def revive(t):
    f = Frame()
    # Starts from exact new `die` settled pose (h=1 at t=0) and rises sequentially base-to-tip!
    stir = math.sin(TAU * 6.5 * t) * bump(t, 0.04, 0.22, 0.42)
    h = 1.0 - key(t, (0.0, 0.0), (0.16, 0.04), (0.48, 0.42), (0.86, 0.96), (1.06, 1.04), (1.24, 0.99), (1.40, 1.0))
    _apply_dead_pose(f, clamp(h, 0.0, 1.0), tremor=stir)

    # Sequential haul-up wave & triumphant re-inflating inhale at 0.88-1.15s
    inhale = bump(t, 0.34, 0.72, 1.14)
    rear = bump(t, 0.68, 0.98, 1.36)
    head_drag = bump(t, 0.30, 0.62, 0.96)
    f.P.add('body', r=-4.5 * rear, sx=-0.03 * inhale + 0.025 * rear, sy=0.055 * inhale + 0.035 * rear)
    f.P.add('belly', sx=0.07 * inhale, sy=0.095 * inhale, y=10.0 * inhale)
    f.P.add('neck_0', r=-4.0 * rear)
    f.P.add('neck_1', r=3.5 * head_drag - 3.0 * rear)
    f.P.add('neck_2', r=5.0 * head_drag - 2.0 * rear)
    f.P.add('head', r=6.0 * head_drag - 5.5 * rear, y=14.0 * rear)
    f.P.add('mouth', sx=0.09 * rear, sy=0.10 * rear)
    f.P.add('lip_upper', y=8.0 * rear)
    f.P.add('lip_lower', y=-9.0 * rear)
    tail_wave(f, t, 0.56, 0.92, 1.34, 9.5, lag_step=0.038)
    return f


def summon(t):
    f = Frame()
    # Energetic inchworm slither-surge in from the right, rearing into a hungry hiss
    arrive = 1.0 - ease_out(seg(t, 0.0, 0.74))
    hump = bump(t, 0.14, 0.42, 0.72)
    rear = bump(t, 0.56, 0.80, 1.16)
    settle = kick(t, 0.68, freq=3.2, damp=5.8) * (1.0 - ease(seg(t, 0.96, 1.20)))

    f.P.add(
        'body',
        x=124.0 * arrive - 14.0 * hump + 8.0 * settle,
        y=22.0 * arrive + 12.0 * hump,
        r=6.5 * arrive - 6.5 * rear + 1.5 * settle,
        sx=-0.08 * arrive - 0.055 * hump + 0.035 * rear,
        sy=-0.04 * arrive + 0.085 * hump + 0.04 * rear,
    )
    f.P.add('sucker', r=-6.0 * arrive, y=-24.0 * arrive, sx=0.04 * arrive, sy=0.02 * arrive)
    f.P.add('belly', sx=-0.04 * hump + 0.06 * rear, sy=0.09 * hump + 0.07 * rear, y=14.0 * hump)

    f.P.add('neck_0', r=6.0 * arrive - 6.5 * hump - 4.5 * rear, y=10.0 * hump)
    f.P.add('neck_1', r=5.0 * arrive + 5.5 * hump - 3.5 * rear)
    f.P.add('neck_2', r=-3.0 * arrive + 6.0 * hump + 2.5 * rear)
    f.P.add('head', r=-6.0 * arrive + 4.0 * hump - 5.5 * rear, x=-14.0 * rear, y=-18.0 * arrive + 18.0 * rear)

    hiss = bump(t, 0.54, 0.78, 1.08)
    f.P.add('mouth', sx=0.11 * hiss, sy=0.12 * hiss)
    f.P.add('lip_upper', y=9.0 * hiss)
    f.P.add('lip_lower', y=-11.0 * hiss)
    f.P.add('eye_far', sy=-0.30 * arrive + 0.08 * hiss)
    f.P.add('eye_near', sy=-0.32 * arrive + 0.08 * hiss)

    for i in range(4):
        lag = i * 0.05
        f.P.add(f'tail_{i}', r=(-9.0 - i * 1.5) * arrive + (6.0 + i * 2.2) * bump(t, 0.36 + lag, 0.68 + lag, 1.12 + lag))
    return f


def power_up(t):
    f = Frame()
    # Coiled gather -> rearing triumphant hiss & puffed peristaltic swell -> heavy proud settle
    gather = key(t, (0.0, 0.0), (0.24, 1.0), (0.34, 0.85), (0.52, 0.0), (1.30, 0.0))
    swell = key(t, (0.0, 0.0), (0.26, 0.0), (0.50, 0.96), (0.66, 1.0), (0.86, 0.72), (1.08, -0.08), (1.30, 0.0))
    tremor = math.sin(TAU * 10.0 * t) * hold(t, 0.44, 0.54, 0.74, 0.88)

    body_pose(
        f,
        x=26.0 * gather - 12.0 * swell,
        y=-6.0 * gather + 14.0 * swell,
        r=5.2 * gather - 8.2 * swell + 0.8 * tremor,
        sx=-0.060 * gather + 0.045 * swell,
        sy=0.050 * gather + 0.072 * swell,
    )

    f.P.add('belly', sx=-0.04 * gather + 0.115 * swell, sy=0.05 * gather + 0.140 * swell, y=14.0 * swell)

    for i in range(3):
        ring = bump(t, 0.24 + i * 0.08, 0.52 + i * 0.08, 1.02 + i * 0.08)
        f.P.add(
            f'neck_{i}',
            r=(3.8 - i * 0.6) * gather - (4.8 - i * 0.6) * swell + 0.7 * tremor,
            y=-4.0 * gather + (6.0 + i * 2.0) * swell,
            sx=0.038 * ring,
            sy=0.072 * ring,
        )

    f.P.add('head',
            x=6.0 * gather - 10.0 * swell,
            y=-12.0 * gather + 24.0 * swell,
            r=2.0 * gather - 7.5 * swell + 1.2 * tremor)

    f.P.add('mouth', sx=0.01 * gather + 0.14 * swell, sy=-0.09 * gather + 0.15 * swell)
    f.P.add('lip_upper', y=-6.0 * gather + 11.0 * swell)
    f.P.add('lip_lower', y=7.0 * gather - 13.0 * swell)

    fierce = hold(t, 0.34, 0.52, 0.78, 1.06)
    f.P.add('eye_far', sy=-0.38 * fierce)
    f.P.add('eye_near', sy=-0.42 * fierce)

    tail_wave(f, t, 0.04, 0.26, 0.54, -7.0, lag_step=0.032)
    tail_wave(f, t, 0.30, 0.64, 1.22, 12.0, lag_step=0.042)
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
