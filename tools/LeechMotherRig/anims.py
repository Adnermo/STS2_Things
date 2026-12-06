"""Leech Mother — weighty brood-matriarch breathing, snoring sleep, distinct cast vs summon, body-slam crush, and non-flat heavy death."""
import math
from rigutil import Frame, TAU, clamp, key, hold, bump, ease, ease_out, seg, kick

ANIMS = {
    'sleep_loop': (4.8, True),
    'wake_up': (1.5, False),
    'idle_loop': (4.0, True),
    'attack': (1.4, False),
    'crush': (1.6, False),
    'summon': (1.8, False),
    'cast': (1.65, False),
    'curl': (1.4, False),
    'power_up': (1.5, False),
    'hurt': (0.65, False),
    'die': (1.75, False),
    'retreat': (1.35, False),
}

EVENTS = {
    'wake_up': [('eyes_open', 0.56)],
    'attack': [('bite_contact', 0.52)],
    'crush': [('crush_contact', 0.66)],
    'summon': [('brood_release', 0.76)],
    'cast': [('parasite_release', 0.76)],
    'curl': [('settle', 0.48)],
    'die': [('collapse', 1.2)],
}


def frame(lids=0.0):
    f = Frame()
    lv = clamp(lids)
    f.glow.update(lid_far=lv, lid_near=lv)
    return f


def cwave(t, phase=0.0, period=4.0):
    """Symmetric periodic wave centered around 0 for seamless loop closure."""
    return math.sin(TAU * t / period - phase)


def body_pose(f, x=0.0, y=0.0, r=0.0, sx=0.0, sy=0.0, anchor=True):
    """Transform `body` while maintaining floor contact at y=0 and soft-anchored rear `sucker`."""
    bsx = 1.0 + sx
    bsy = 1.0 + sy
    rad = math.radians(r)
    c, s = math.cos(rad), math.sin(rad)
    # Compensate pivot tilt so front pouches / rear pad don't sink deeply below y=0.
    tilt_lift = max(0.0, 260.0 * s) + max(0.0, -180.0 * s) * 0.45
    by = 210.0 * sy + tilt_lift + y
    f.P.add('body', r=r, x=x, y=by, sx=sx, sy=sy)
    if anchor:
        # Local offset of sucker relative to body is (202, -190).
        lx, ly = 202.0, -190.0
        wx = x + c * bsx * lx - s * bsy * ly - lx
        wy = by + s * bsx * lx + c * bsy * ly - ly
        inv_x = (c * (-wx) + s * (-wy)) / max(bsx, 0.5)
        inv_y = (-s * (-wx) + c * (-wy)) / max(bsy, 0.5)
        ssx = clamp(1.0 / bsx, 0.88, 1.14) - 1.0
        ssy = clamp(1.0 / bsy, 0.88, 1.14) - 1.0
        f.P.add('sucker', r=-0.78 * r, x=0.82 * inv_x, y=0.78 * inv_y, sx=ssx, sy=ssy)


def tail_wave(f, t, start, peak, end, strength, lag_step=0.036):
    """Heavy trailing whip across tail_0..4 (tapers tip on inward +r so tail_4 stays clear of body)."""
    gains = (0.38, 0.56, 0.72, 0.68, 0.42) if strength > 0 else (0.38, 0.58, 0.82, 1.02, 1.15)
    for i, g in enumerate(gains):
        lag = i * lag_step
        f.P.add(f'tail_{i}', r=strength * g * bump(t, start + lag, peak + lag, end + lag))


def sleeping(f, h=1.0):
    """Base slumped slumber pose (shared cleanly by sleep_loop, wake_up, and retreat)."""
    body_pose(f, x=4.0 * h, y=-10.0 * h, r=5.2 * h, sx=0.042 * h, sy=-0.055 * h)
    f.P.add('belly', sx=0.045 * h, sy=-0.038 * h, y=-6.0 * h)
    f.P.add('pouch_front', sx=0.042 * h, sy=-0.035 * h, y=-4.0 * h)
    f.P.add('pouch_mid', sx=0.048 * h, sy=-0.038 * h, y=-4.0 * h)
    # Drive slump through gentle distributed rotations so mouth<->pouch_front triangles never pinch
    f.P.add('neck_0', r=2.6 * h, x=6.0 * h, y=-10.0 * h)
    f.P.add('neck_1', r=2.2 * h, x=4.0 * h, y=-8.0 * h)
    f.P.add('head', r=-2.5 * h, x=4.0 * h, y=-8.0 * h)
    f.P.add('mouth', sx=0.025 * h, sy=-0.115 * h)  # sy=0.885, sx*sy=0.907
    f.P.add('lip_upper', y=-4.0 * h)
    f.P.add('lip_lower', y=5.0 * h)
    for i, ang in enumerate((-3.2, -3.5, -3.0, -4.5, -5.5)):
        f.P.add(f'tail_{i}', r=ang * h)


def sleep(t):
    f = frame(1.0)
    sleeping(f, 1.0)
    # Deep asymmetric snoring wave (4.8s period): slow heavy rise -> brief pause -> exhaling puff!
    w = cwave(t, 0.0, 4.8)
    w2 = cwave(t, 1.1, 2.4)
    snore = bump(t, 2.55, 3.18, 3.95)
    inhale = 0.5 * (w + 0.28 * w2)

    f.P.add('body', r=-2.6 * inhale + 1.8 * snore, y=10.0 * inhale - 6.0 * snore,
            sx=-0.018 * inhale + 0.016 * snore, sy=0.028 * inhale - 0.022 * snore)
    f.P.add('belly', sx=0.052 * cwave(t, 0.35, 4.8) - 0.018 * snore,
            sy=0.068 * cwave(t, 0.35, 4.8) - 0.024 * snore,
            y=10.0 * cwave(t, 0.35, 4.8))
    f.P.add('pouch_mid', sx=0.042 * cwave(t, 0.70, 4.8), sy=0.052 * cwave(t, 0.70, 4.8))
    f.P.add('pouch_front', sx=0.036 * cwave(t, 1.10, 4.8), sy=0.046 * cwave(t, 1.10, 4.8))

    f.P.add('neck_0', r=-1.8 * cwave(t, 0.55, 4.8) + 1.2 * snore, y=7.0 * cwave(t, 0.55, 4.8))
    f.P.add('neck_1', r=-1.6 * cwave(t, 0.90, 4.8) + 1.0 * snore, y=5.0 * cwave(t, 0.90, 4.8))
    f.P.add('head', r=-2.4 * cwave(t, 1.15, 4.8) + 2.2 * snore, y=10.0 * cwave(t, 1.15, 4.8) - 6.0 * snore)

    # Mouth puffs open slightly on each heavy exhaling snore
    f.P.add('mouth', sx=0.022 * w + 0.068 * snore, sy=0.028 * w + 0.088 * snore)
    f.P.add('lip_upper', y=3.5 * snore)
    f.P.add('lip_lower', y=-2.5 * w - 7.5 * snore)

    for i in range(5):
        tw = cwave(t, 0.5 + i * 0.45, 4.8)
        f.P.add(f'tail_{i}', r=(1.8 + i * 0.75) * tw)
    return f


def wake(t):
    # Starts from exact sleeping(f, 1) -> startled stir -> lids peel open @ 0.56 -> big yawning stretch -> alert settle
    h_sleep = 1.0 - key(t, (0.0, 0.0), (0.18, 0.08), (0.50, 0.55), (0.85, 1.0), (1.50, 1.0))
    # Subtle lid flutter before peeling wide open right across eyes_open = 0.56s
    lid_val = key(t, (0.0, 1.0), (0.24, 1.0), (0.34, 0.72), (0.42, 0.90), (0.56, 0.18), (0.74, 0.0), (1.50, 0.0))
    f = frame(lid_val)
    sleeping(f, h_sleep)

    stir = math.sin(TAU * 7.0 * t) * bump(t, 0.04, 0.24, 0.48)
    yawn = key(t, (0.0, 0.0), (0.32, 0.0), (0.64, 0.82), (0.84, 1.0), (1.14, 0.32), (1.32, -0.06), (1.50, 0.0))

    f.P.add('body', r=-7.4 * yawn + 0.9 * stir, x=18.0 * yawn, y=10.0 * yawn,
            sx=-0.032 * yawn, sy=0.072 * yawn)
    # Keep heavy belly & brood-pouches planted with gravity while front rears in a yawn
    f.P.add('belly', r=4.2 * yawn, y=-4.0 * yawn, sx=0.048 * yawn, sy=0.088 * yawn)
    f.P.add('pouch_front', y=-26.0 * yawn, sx=0.015 * yawn, sy=0.068 * yawn)
    f.P.add('pouch_mid', y=-12.0 * yawn, sx=0.018 * yawn, sy=0.065 * yawn)

    # Keep neck/head lift gentle relative to body (no mouth/body-border fold!)
    f.P.add('neck_0', r=-1.8 * yawn, y=6.0 * yawn)
    f.P.add('neck_1', r=-1.4 * yawn, y=5.0 * yawn)
    f.P.add('head', r=-1.8 * yawn + 0.8 * stir, y=6.0 * yawn)

    # Big groggy yawn peaking right after eyes_open
    yawn_maw = bump(t, 0.44, 0.80, 1.24)
    f.P.add('mouth', sx=0.12 * yawn_maw, sy=0.14 * yawn_maw)
    f.P.add('lip_upper', y=4.0 * yawn_maw)
    f.P.add('lip_lower', y=-14.0 * yawn_maw)

    tail_wave(f, t, 0.36, 0.82, 1.44, 7.5, lag_step=0.038)
    return f


def idle(t):
    f = frame(0.0)
    wb = cwave(t, 0.0, 4.0)
    wr = cwave(t, 0.22, 4.0)
    # Slow menacing low-tide shift mid-cycle so every frame reads clearly
    loom = bump(t, 1.45, 2.02, 2.65)

    body_pose(
        f,
        x=-10.0 * wr - 8.0 * loom,
        r=2.8 * cwave(t, 0.15, 4.0) + 1.8 * loom,
        sx=0.030 * wb - 0.012 * loom,
        sy=-0.024 * wb + 0.014 * loom,
    )

    wbel = cwave(t, 0.52, 4.0)
    f.P.add('belly', x=-5.0 * wbel, y=9.0 * wbel, sx=0.050 * wbel, sy=0.064 * wbel, r=-1.2 * wbel)

    # Traveling brood-ripple inside pouches (4.0s breath + staggered 2.0s larva squirm!)
    pm = cwave(t, 0.82, 4.0) + 0.42 * cwave(t, 0.30, 2.0)
    pf = cwave(t, 1.38, 4.0) + 0.42 * cwave(t, 1.25, 2.0)
    f.P.add('pouch_mid', sx=0.038 * pm, sy=0.048 * pm, y=4.0 * pm)
    f.P.add('pouch_front', sx=0.036 * pf, sy=0.045 * pf, y=4.0 * pf)

    # Heavy swaying front neck & hooded head
    for i, amp in enumerate((2.8, 3.4)):
        wn = cwave(t, 0.65 + i * 0.72, 4.0)
        f.P.add(f'neck_{i}', r=amp * wn + 0.8 * loom, y=(5.5 + i * 2.0) * wn, sx=0.015 * wn, sy=0.024 * wn)

    wh = cwave(t, 1.45, 4.0)
    f.P.add('head', r=-4.2 * wh + 1.6 * loom, x=-6.0 * wh, y=10.0 * cwave(t, 1.25, 4.0) - 5.0 * loom)

    # Wet rhythmic mouth & lip suction pulse (2.0s cycle)
    wm = cwave(t, 0.25, 2.0)
    wl = cwave(t, 0.58, 2.0)
    f.P.add('mouth', sx=0.045 * wm + 0.035 * loom, sy=0.055 * wm + 0.042 * loom)
    f.P.add('lip_upper', y=3.8 * wl + 2.5 * loom)
    f.P.add('lip_lower', y=-6.8 * wl - 4.5 * loom)

    # Slow heavy trailing tail sway (tail_0..4)
    tail_amps = (3.4, 5.0, 6.8, 8.4, 9.2)
    for i, amp in enumerate(tail_amps):
        st = cwave(t, 0.35 + i * 0.52, 4.0)
        f.P.add(f'tail_{i}', r=amp * (st + 0.14 * i * cwave(t, 0.6 + i * 0.4, 2.0)))

    # Asymmetric heavy double blink
    b1_f = bump(t, 2.08, 2.22, 2.42)
    b1_n = bump(t, 2.13, 2.27, 2.47)
    b2_f = bump(t, 2.66, 2.76, 2.92)
    b2_n = bump(t, 2.70, 2.80, 2.96)
    f.glow['lid_far'] = clamp(0.95 * b1_f + 0.80 * b2_f)
    f.glow['lid_near'] = clamp(0.95 * b1_n + 0.80 * b2_n)
    return f


def attack(t):
    f = frame(0.0)
    # Heavy coiled rear-up -> thunderous forward lunge hitting 0.52s w/ 3-frame hitstop -> cascading follow-through
    wind = key(t, (0.0, 0.0), (0.14, 0.52), (0.28, 1.0), (0.34, 0.95), (0.45, 0.0), (1.40, 0.0))
    lunge = key(
        t,
        (0.0, 0.0),
        (0.32, 0.0),
        (0.43, 0.54),
        (0.52, 1.0),    # exact bite_contact!
        (0.57, 1.0),    # 3-frame hitstop
        (0.68, 0.72),
        (0.90, -0.22),  # heavy pull-back recoil
        (1.14, 0.06),
        (1.40, 0.0),
    )
    slap = kick(t, 0.52, freq=3.6, damp=6.2) * (1.0 - ease(seg(t, 1.12, 1.40)))

    # Drive big sweeping silhouette through `body` to keep mouth-border mesh distortion clean!
    body_pose(
        f,
        x=46.0 * wind - 78.0 * lunge,
        y=6.0 * wind - 4.0 * max(0.0, lunge),
        r=-8.0 * wind + 7.6 * lunge + 1.4 * slap,
        sx=-0.058 * wind + 0.056 * lunge + 0.025 * slap,
        sy=0.068 * wind - 0.050 * lunge - 0.022 * slap,
    )

    # Heavy belly & brood pouches stay grounded on windup, then slap forward on lunge!
    f.P.add('belly', r=4.8 * wind - 2.5 * lunge, x=-12.0 * lunge + 10.0 * slap, y=-6.0 * wind + 4.0 * lunge,
            sx=-0.032 * wind + 0.040 * lunge + 0.050 * slap,
            sy=0.065 * wind - 0.035 * lunge - 0.042 * slap)
    f.P.add('pouch_front', x=-10.0 * lunge + 8.0 * slap, y=-28.0 * wind + 14.0 * lunge,
            sx=0.015 * wind + 0.045 * slap, sy=0.045 * wind - 0.040 * slap)
    f.P.add('pouch_mid', x=-6.0 * lunge + 8.0 * slap, y=-12.0 * wind + 6.0 * lunge,
            sx=0.015 * wind + 0.048 * slap, sy=0.045 * wind - 0.042 * slap)

    f.P.add('neck_0', r=-1.4 * wind + 2.6 * lunge, x=6.0 * wind - 14.0 * lunge, y=4.0 * wind)
    f.P.add('neck_1', r=-1.2 * wind + 1.8 * lunge, x=4.0 * wind - 12.0 * lunge, y=3.0 * wind)
    f.P.add('head', r=1.2 * wind - 3.6 * lunge + 1.5 * slap, x=-10.0 * lunge, y=4.0 * wind - 4.0 * lunge)

    # Wide predatory gape before impact, heavy jaw clamp ON bite_contact (0.52s)
    gape = key(t, (0.0, 0.0), (0.16, 0.45), (0.34, 0.94), (0.46, 1.0), (0.515, 0.0), (1.40, 0.0))
    snap_shut = key(t, (0.0, 0.0), (0.49, 0.0), (0.52, 1.0), (0.64, 0.92), (0.90, 0.16), (1.12, 0.0), (1.40, 0.0))
    f.P.add('mouth', sx=0.12 * gape + 0.04 * snap_shut, sy=0.11 * gape - 0.11 * snap_shut)
    f.P.add('lip_upper', y=4.0 * gape - 5.5 * snap_shut)
    f.P.add('lip_lower', y=-13.0 * gape + 8.5 * snap_shut)

    glare = hold(t, 0.24, 0.42, 0.66, 1.04)
    f.glow['lid_far'] = 0.48 * glare
    f.glow['lid_near'] = 0.54 * glare

    tail_wave(f, t, 0.02, 0.28, 0.54, -6.5, lag_step=0.032)
    tail_wave(f, t, 0.38, 0.68, 1.32, 10.5, lag_step=0.040)
    return f


def crush(t):
    f = frame(0.0)
    # Massive towering rise (0.0-0.46s) -> gravity-heavy body-slam peaking @ 0.66s -> horizontal pouch splash -> slow haul up
    rise = key(t, (0.0, 0.0), (0.18, 0.48), (0.36, 0.96), (0.46, 1.0), (0.58, 0.0), (1.60, 0.0))
    slam = key(
        t,
        (0.0, 0.0),
        (0.47, 0.0),
        (0.58, 0.58),
        (0.66, 1.0),    # exact crush_contact!
        (0.76, 0.96),   # heavy ground squash hold
        (1.04, 0.48),   # slow laborious haul back up
        (1.34, -0.06),
        (1.60, 0.0),
    )
    shock = kick(t, 0.66, freq=3.8, damp=5.4) * (1.0 - ease(seg(t, 1.24, 1.60)))

    # Massive vertical lift on rise (front rears up off the ground before body-slam!), splash spread on slam!
    body_pose(
        f,
        x=34.0 * rise - 48.0 * slam,
        y=28.0 * rise + 6.0 * slam,
        r=-13.8 * rise + 9.6 * slam + 1.8 * shock,
        sx=-0.052 * rise + 0.098 * slam + 0.032 * shock,
        sy=0.086 * rise - 0.115 * slam - 0.028 * shock,  # min_sy ~ 0.87, area ~ 0.97!
    )

    # Pendulous gravity sag during the high rise, then big horizontal splash spread on slam impact!
    f.P.add('belly',
            r=5.2 * rise - 3.0 * slam,
            y=-8.0 * rise + 6.0 * slam,
            sx=-0.032 * rise + 0.128 * slam + 0.055 * shock,
            sy=0.075 * rise - 0.090 * slam - 0.048 * shock)
    f.P.add('pouch_front',
            x=-10.0 * slam, y=-34.0 * rise + 18.0 * slam,
            sx=-0.022 * rise + 0.118 * slam + 0.055 * shock,
            sy=0.082 * rise - 0.094 * slam - 0.048 * shock)
    f.P.add('pouch_mid',
            x=6.0 * slam, y=-18.0 * rise + 10.0 * slam,
            sx=-0.020 * rise + 0.112 * slam + 0.058 * shock,
            sy=0.075 * rise - 0.092 * slam - 0.050 * shock)

    # Keep neck/head aligned with body (gentle relative tilt -> zero mouth/body-border fold!)
    f.P.add('neck_0', r=-1.4 * rise + 2.6 * slam, y=5.0 * rise - 6.0 * slam)
    f.P.add('neck_1', r=-1.2 * rise + 2.0 * slam, y=4.0 * rise - 5.0 * slam)
    f.P.add('head', r=-1.2 * rise - 1.6 * slam + 1.6 * shock, x=-8.0 * slam, y=4.0 * rise - 6.0 * slam)

    snarl = bump(t, 0.10, 0.38, 0.62)
    grunt = bump(t, 0.58, 0.70, 1.12)
    f.P.add('mouth', sx=0.11 * snarl + 0.08 * grunt, sy=0.10 * snarl - 0.09 * grunt)
    f.P.add('lip_upper', y=3.5 * snarl - 4.0 * grunt)
    f.P.add('lip_lower', y=-12.0 * snarl + 6.0 * grunt)

    f.glow['lid_far'] = clamp(0.35 * rise + 0.88 * bump(t, 0.58, 0.70, 1.08))
    f.glow['lid_near'] = clamp(0.40 * rise + 0.90 * bump(t, 0.58, 0.70, 1.08))

    tail_wave(f, t, 0.04, 0.38, 0.66, -8.5, lag_step=0.036)
    tail_wave(f, t, 0.56, 0.82, 1.50, 10.5, lag_step=0.042)
    return f


def summon(t):
    f = frame(0.0)
    # Two-stage peristaltic brood-birthing heave: tail -> pouch_mid -> pouch_front -> belly -> wide gaping maw @ 0.76s
    pulse1 = bump(t, 0.06, 0.26, 0.50)
    gather = key(t, (0.0, 0.0), (0.28, 0.70), (0.48, 1.0), (0.62, 0.65), (0.80, 0.0), (1.80, 0.0))
    expel = key(
        t,
        (0.0, 0.0),
        (0.50, 0.0),
        (0.76, 1.0),    # exact brood_release!
        (0.92, 0.88),   # sustained birthing hold
        (1.26, 0.24),
        (1.52, -0.05),
        (1.80, 0.0),
    )
    sigh = bump(t, 1.15, 1.42, 1.76)

    body_pose(
        f,
        x=18.0 * gather - 18.0 * expel,
        r=3.2 * pulse1 - 3.6 * gather + 5.8 * expel + 1.8 * sigh,
        sx=-0.042 * gather + 0.048 * expel + 0.025 * sigh,
        sy=0.048 * gather - 0.042 * expel - 0.024 * sigh,
    )

    # Sequential rear-to-front brood pouch wave!
    pm_swell = bump(t, 0.08, 0.34, 0.68) + 0.45 * bump(t, 0.34, 0.54, 0.86)
    pf_swell = bump(t, 0.22, 0.48, 0.82) + 0.45 * bump(t, 0.46, 0.66, 0.98)
    empty = bump(t, 0.68, 0.92, 1.56)
    f.P.add('pouch_mid', sx=0.105 * pm_swell - 0.045 * empty, sy=0.115 * pm_swell - 0.055 * empty, y=10.0 * pm_swell)
    f.P.add('pouch_front', sx=0.105 * pf_swell - 0.045 * empty, sy=0.115 * pf_swell - 0.055 * empty, y=10.0 * pf_swell)

    bel_swell = bump(t, 0.30, 0.58, 0.96)
    f.P.add('belly', sx=0.100 * bel_swell - 0.048 * empty, sy=0.115 * bel_swell - 0.055 * empty, y=12.0 * bel_swell - 8.0 * sigh)

    # Low pushing forward extension through neck & head as brood emerge
    f.P.add('neck_0', r=-2.0 * gather + 3.2 * expel, x=-10.0 * expel, sy=0.055 * bump(t, 0.42, 0.66, 1.02))
    f.P.add('neck_1', r=2.4 * expel, x=-10.0 * expel, sy=0.058 * bump(t, 0.50, 0.72, 1.08))
    f.P.add('head', r=-2.5 * gather - 2.0 * expel, x=-12.0 * expel, y=8.0 * gather - 6.0 * expel - 6.0 * sigh)

    # Huge wide open birthing maw peaking right at 0.76s (keep lip_upper modest so eye_far never folds!)
    f.P.add('mouth', sx=0.17 * expel + 0.04 * pulse1, sy=0.17 * expel + 0.04 * pulse1)
    f.P.add('lip_upper', y=6.5 * expel)
    f.P.add('lip_lower', y=-15.5 * expel - 4.0 * sigh)

    strain = hold(t, 0.24, 0.52, 0.94, 1.38)
    f.glow['lid_far'] = 0.85 * strain
    f.glow['lid_near'] = 0.88 * strain

    # Tail drives the initial rear push, then relaxes downward
    tail_wave(f, t, 0.04, 0.38, 0.78, 8.5, lag_step=0.046)
    tail_wave(f, t, 0.62, 0.96, 1.68, -7.5, lag_step=0.048)
    return f


def cast(t):
    """DISTINCT venomous parasite-spit cough (NOT a copy of summon!).

    Rears high up-right, tightens throat with a sharp gagging double-heave,
    then whips forward-left spitting parasite at 0.76s with sharp recoil & tail whip.
    """
    f = frame(0.0)
    rear = key(t, (0.0, 0.0), (0.20, 0.65), (0.38, 1.0), (0.58, 0.96), (0.72, 0.0), (1.65, 0.0))
    gag1 = bump(t, 0.16, 0.30, 0.44)
    gag2 = bump(t, 0.42, 0.56, 0.70)
    gag = gag1 + 1.15 * gag2

    spit = key(
        t,
        (0.0, 0.0),
        (0.60, 0.0),
        (0.76, 1.0),    # exact parasite_release!
        (0.83, 0.90),   # sharp cough hold
        (1.04, -0.34),  # violent kickback recoil!
        (1.26, 0.10),
        (1.46, -0.03),
        (1.65, 0.0),
    )

    body_pose(
        f,
        x=42.0 * rear + 14.0 * gag - 44.0 * max(0.0, spit) + 46.0 * max(0.0, -spit),
        y=8.0 * rear,
        r=-8.8 * rear - 2.0 * gag + 7.6 * spit,
        sx=-0.066 * rear + 0.052 * spit,
        sy=0.078 * rear - 0.048 * spit,
    )

    # Heavy pouches stay planted while abdomen squeezes sharply on cough (opposite of summon's gentle swell)
    f.P.add('belly', r=5.2 * rear, sx=-0.055 * gag + 0.04 * spit, sy=0.078 * gag - 0.048 * spit, y=-8.0 * rear + 6.0 * gag)
    f.P.add('pouch_mid', y=-14.0 * rear, sx=-0.04 * gag + 0.05 * max(0.0, -spit), sy=0.05 * gag - 0.04 * spit)
    f.P.add('pouch_front', y=-32.0 * rear + 12.0 * max(0.0, spit), sx=-0.05 * gag + 0.05 * spit, sy=0.06 * gag - 0.05 * spit)

    # High throat cocking & whip snap forward-left (gentle relative tilt -> zero border fold!)
    f.P.add('neck_0', r=-1.8 * rear - 0.9 * gag + 3.2 * spit, y=6.0 * rear, sx=-0.03 * gag, sy=0.06 * gag2)
    f.P.add('neck_1', r=-1.3 * rear + 1.4 * gag + 2.4 * spit, x=-10.0 * spit, sy=0.065 * bump(t, 0.54, 0.68, 0.88))
    f.P.add('head', r=-1.8 * rear + 1.8 * gag - 4.0 * spit, x=6.0 * rear - 14.0 * spit, y=6.0 * rear - 5.0 * spit)

    # Tightly pinched gag during double-heave -> explosive spit flare right at 0.76s!
    flare = key(t, (0.0, 0.0), (0.62, 0.0), (0.76, 1.0), (0.86, 0.85), (1.12, 0.0), (1.65, 0.0))
    f.P.add('mouth', sx=0.02 * gag + 0.15 * flare, sy=-0.095 * clamp(gag) + 0.14 * flare)
    f.P.add('lip_upper', y=-4.5 * clamp(gag) + 4.5 * flare)
    f.P.add('lip_lower', y=6.0 * clamp(gag) - 14.5 * flare)

    glare = hold(t, 0.16, 0.34, 0.86, 1.24)
    f.glow['lid_far'] = 0.56 * glare
    f.glow['lid_near'] = 0.62 * glare

    # Whipping counter-tail crack on spit & recoil
    tail_wave(f, t, 0.14, 0.50, 0.76, -8.0, lag_step=0.032)
    tail_wave(f, t, 0.66, 0.90, 1.54, 9.5, lag_step=0.036)
    return f


def curl(t):
    f = frame(0.0)
    # Full-body protective huddle peaking at settle=0.48s (Rest: Block + Heal!)
    prep = bump(t, 0.0, 0.14, 0.30)
    h = key(
        t,
        (0.0, 0.0),
        (0.14, -0.06),
        (0.32, 0.72),
        (0.48, 1.0),    # exact settle event!
        (0.72, 1.03),
        (0.94, 0.96),
        (1.22, -0.05),
        (1.40, 0.0),
    )
    pulse = math.sin(TAU * 3.0 * (t - 0.48)) * hold(t, 0.42, 0.54, 0.84, 0.98)

    body_pose(
        f,
        x=26.0 * h,
        y=-6.0 * h,
        r=5.2 * h - 2.0 * prep + 0.8 * pulse,
        sx=-0.075 * h + 0.014 * pulse,
        sy=0.082 * h + 0.016 * pulse,
    )
    f.P.add('belly', x=10.0 * h, y=14.0 * h, sx=-0.055 * h + 0.025 * pulse, sy=0.085 * h + 0.030 * pulse)
    f.P.add('pouch_front', x=14.0 * h, y=10.0 * h, sx=-0.05 * h + 0.02 * pulse, sy=0.075 * h + 0.025 * pulse)
    f.P.add('pouch_mid', x=8.0 * h, y=10.0 * h, sx=-0.045 * h + 0.02 * pulse, sy=0.078 * h + 0.025 * pulse)

    f.P.add('neck_0', r=3.8 * h, x=12.0 * h, y=-6.0 * h)
    f.P.add('neck_1', r=3.4 * h, x=8.0 * h, y=-6.0 * h)
    f.P.add('head', r=-3.0 * h, x=8.0 * h, y=-8.0 * h)

    f.P.add('mouth', sx=0.025 * h, sy=-0.115 * h)
    f.P.add('lip_upper', y=-4.5 * h)
    f.P.add('lip_lower', y=6.0 * h)

    for i, ang in enumerate((3.5, 4.8, 5.5, 4.2, 2.0)):
        f.P.add(f'tail_{i}', r=ang * h + 0.6 * pulse)

    f.glow['lid_far'] = clamp(0.90 * h)
    f.glow['lid_near'] = clamp(0.92 * h)
    return f


def power_up(t):
    f = frame(0.0)
    # Full-body matriarch bellow & brood-swell (upgrades old 4-bone stub!)
    gather = key(t, (0.0, 0.0), (0.28, 1.0), (0.38, 0.85), (0.58, 0.0), (1.50, 0.0))
    swell = key(t, (0.0, 0.0), (0.30, 0.0), (0.58, 0.96), (0.78, 1.0), (1.02, 0.68), (1.28, -0.07), (1.50, 0.0))
    tremor = math.sin(TAU * 9.0 * t) * hold(t, 0.52, 0.64, 0.88, 1.04)

    body_pose(
        f,
        x=26.0 * gather - 12.0 * swell,
        y=-6.0 * gather + 10.0 * swell,
        r=4.2 * gather - 8.4 * swell + 0.8 * tremor,
        sx=-0.052 * gather + 0.055 * swell,
        sy=-0.042 * gather + 0.088 * swell,
    )
    # Keep massive brood-pouches anchored & pulsing heavily on the cave floor as she bellows tall
    f.P.add('belly', r=4.8 * swell, sx=-0.04 * gather + 0.110 * swell, sy=-0.03 * gather + 0.130 * swell, y=-4.0 * swell)
    pm = bump(t, 0.30, 0.64, 1.24)
    pf = bump(t, 0.42, 0.76, 1.34)
    f.P.add('pouch_mid', sx=0.100 * pm, sy=0.115 * pm, y=-12.0 * swell + 4.0 * pm)
    f.P.add('pouch_front', sx=0.100 * pf, sy=0.115 * pf, y=-30.0 * swell + 4.0 * pf)

    f.P.add('neck_0', r=2.4 * gather - 1.1 * swell + 0.4 * tremor, y=4.0 * swell, sy=0.03 * swell)
    f.P.add('neck_1', r=2.0 * gather - 0.9 * swell + 0.4 * tremor, y=3.0 * swell, sy=0.03 * swell)
    f.P.add('head', r=-2.0 * gather - 1.1 * swell + 0.6 * tremor, y=-5.0 * gather + 4.0 * swell)

    f.P.add('mouth', sx=0.02 * gather + 0.13 * swell, sy=-0.09 * gather + 0.13 * swell)
    f.P.add('lip_upper', y=-4.0 * gather + 3.5 * swell)
    f.P.add('lip_lower', y=5.0 * gather - 14.0 * swell)

    fierce = hold(t, 0.42, 0.60, 0.94, 1.24)
    f.glow['lid_far'] = 0.44 * fierce
    f.glow['lid_near'] = 0.48 * fierce

    tail_wave(f, t, 0.06, 0.30, 0.62, -6.5, lag_step=0.035)
    tail_wave(f, t, 0.38, 0.76, 1.42, 8.5, lag_step=0.042)
    return f


def hurt(t):
    f = frame(0.0)
    # Full-body heavy recoil flinch with gelatinous pouch jiggle (upgrades old 4-bone stub!)
    snap = key(t, (0.0, 0.0), (0.08, 1.0), (0.17, 0.72), (0.33, -0.20), (0.49, 0.07), (0.65, 0.0))
    jiggle = kick(t, 0.08, freq=4.6, damp=6.4) * (1.0 - ease(seg(t, 0.46, 0.65)))
    lag_f = bump(t, 0.0, 0.05, 0.13)
    lag_b = bump(t, 0.05, 0.13, 0.36)

    body_pose(
        f,
        x=48.0 * snap,
        y=8.0 * max(0.0, snap),
        r=-6.8 * snap + 1.5 * jiggle,
        sx=-0.055 * snap + 0.028 * jiggle,
        sy=0.058 * snap - 0.025 * jiggle,
    )
    f.P.add('belly', x=10.0 * snap - 8.0 * jiggle, sx=-0.04 * snap + 0.052 * jiggle, sy=0.055 * snap - 0.045 * jiggle)
    f.P.add('pouch_front', x=12.0 * snap - 10.0 * jiggle, sx=0.050 * jiggle, sy=-0.045 * jiggle)
    f.P.add('pouch_mid', x=8.0 * snap - 10.0 * jiggle, sx=0.052 * jiggle, sy=-0.048 * jiggle)

    f.P.add('neck_0', r=-1.4 * snap, x=6.0 * snap)
    f.P.add('neck_1', r=-1.0 * snap + 1.5 * lag_f, x=4.0 * snap)
    f.P.add('head', r=2.0 * lag_f - 2.6 * lag_b + 1.4 * jiggle, x=6.0 * snap, y=4.0 * lag_b)

    gag = bump(t, 0.0, 0.10, 0.40)
    f.P.add('mouth', sx=0.10 * gag, sy=0.10 * gag)
    f.P.add('lip_upper', y=3.5 * gag)
    f.P.add('lip_lower', y=-10.5 * gag)

    wince = hold(t, 0.0, 0.06, 0.24, 0.50)
    f.glow['lid_far'] = 0.86 * wince
    f.glow['lid_near'] = 0.90 * wince

    tail_wave(f, t, 0.02, 0.16, 0.54, 10.0, lag_step=0.028)
    tail_wave(f, t, 0.20, 0.38, 0.62, -5.0, lag_step=0.026)
    return f


def die(t):
    """Heavy majestic collapse onto the cave floor — NEVER squashed flat!

    At settled dead pose: body keeps scaleY = 0.835 (sx*sy = 0.906!).
    Front neck/head slump heavily forward onto y=0, brood pouches sigh outward,
    and tail_0..4 flop backward flat along the floor.
    """
    f = frame(0.0)
    # Beat 1 (0.00-0.36s): shuddering spasm & brood-pouch heave
    spasm = bump(t, 0.0, 0.16, 0.40)
    hang = bump(t, 0.30, 0.48, 0.72)
    # Beat 2 (0.42-1.20s): accelerating heavy majestic collapse, ground thud at collapse=1.20s
    slump = key(
        t,
        (0.0, 0.0),
        (0.32, 0.0),
        (0.52, 0.10),
        (0.76, 0.48),
        (0.98, 0.92),
        (1.08, 1.03),   # first massive impact thud
        (1.20, 1.0),    # exact collapse event!
        (1.75, 1.0),
    )
    thud = bump(t, 0.98, 1.10, 1.38)
    sigh = bump(t, 1.18, 1.34, 1.56)
    shudder = math.sin(TAU * 8.0 * t) * bump(t, 0.10, 0.36, 0.66)
    tail_twitch = bump(t, 1.14, 1.24, 1.42) - 0.4 * bump(t, 1.30, 1.38, 1.52)

    # Thick intact matriarch body (scaleY >= 0.82 at EVERY frame, sx*sy >= 0.90!)
    f.P.add(
        'body',
        r=15.0 * slump - 8.2 * spasm - 3.0 * hang + 0.8 * shudder,
        x=-16.0 * slump + 28.0 * spasm + 8.0 * hang,
        y=56.0 * slump + 10.0 * spasm - 4.0 * thud,
        sx=0.090 * slump - 0.042 * spasm + 0.022 * thud,
        sy=-0.162 * slump + 0.056 * spasm - 0.018 * thud,  # scaleY ~ 0.820..0.838, area ~ 0.91!
    )
    # Seat rear sucker pad cleanly flush on floor as massive front rotates forward-down
    f.P.add('sucker', r=-13.8 * slump, x=-10.0 * slump, y=-106.0 * slump, sx=-0.04 * slump, sy=0.08 * slump)

    # Belly & brood pouches stay heavy on floor during spasm, then sigh outward & sag flat on collapse
    f.P.add('belly',
            r=-2.2 * slump + 4.5 * spasm, x=-8.0 * slump, y=20.0 * slump - 4.0 * spasm - 4.0 * thud,
            sx=0.112 * slump - 0.04 * spasm + 0.048 * thud + 0.025 * sigh,
            sy=-0.090 * slump + 0.065 * spasm - 0.036 * thud - 0.020 * sigh)
    f.P.add('pouch_front',
            x=-10.0 * slump, y=18.0 * slump - 24.0 * spasm - 4.0 * thud,
            sx=0.112 * slump + 0.048 * thud + 0.025 * sigh,
            sy=-0.094 * slump + 0.06 * spasm - 0.036 * thud - 0.022 * sigh)
    f.P.add('pouch_mid',
            x=6.0 * slump, y=16.0 * slump - 12.0 * spasm - 4.0 * thud,
            sx=0.112 * slump + 0.050 * thud + 0.028 * sigh,
            sy=-0.094 * slump + 0.065 * spasm - 0.036 * thud - 0.022 * sigh)

    # Heavy front neck & massive hooded head slump down resting directly on cave floor
    # (Body r drives primary collapse; gentle relative tilt keeps mouth<->pouch_front gap fold-free!)
    f.P.add('neck_0', r=3.4 * slump - 1.2 * spasm - 0.8 * hang, x=-6.0 * slump, y=2.0 * slump + 4.0 * spasm)
    f.P.add('neck_1', r=2.8 * slump - 1.0 * spasm + 1.2 * hang, x=-4.0 * slump, y=0.0 * slump + 3.0 * spasm)
    f.P.add('head', r=-4.0 * slump - 1.2 * spasm + 2.0 * hang - 0.8 * shudder,
            x=-6.0 * slump, y=2.0 * slump + 4.0 * spasm - 4.0 * thud)

    # Dying gasp -> heavy slack resting round mouth (min_sy >= 0.88, area >= 0.93!)
    gasp = bump(t, 0.02, 0.20, 0.62)
    f.P.add('mouth',
            sx=0.055 * slump + 0.12 * gasp + 0.035 * sigh,
            sy=-0.085 * slump + 0.12 * gasp + 0.035 * sigh)
    f.P.add('lip_upper', y=-3.0 * slump + 3.5 * gasp)
    f.P.add('lip_lower', y=4.0 * slump - 12.5 * gasp - 3.0 * sigh)

    # Heavy tail_0..4 flop backward & relax flat along the cave floor + faint delayed tremor
    tail_lag = bump(t, 0.64, 0.90, 1.18)
    for i, base_ang in enumerate((-10.0, -9.5, -10.5, -13.0, -15.0)):
        f.P.add(
            f'tail_{i}',
            r=base_ang * slump + (2.5 + i * 0.7) * spasm + (2.0 + i * 1.1) * tail_lag + (i * 1.6) * tail_twitch,
            y=(-60.0 if i == 0 else (-18.0 if i == 1 else 0.0)) * slump,
        )

    # Heavy eyelids flutter during spasm, then droop fully shut
    lid_close = key(t, (0.0, 0.0), (0.14, 0.52), (0.28, 0.24), (0.62, 0.72), (0.94, 1.0), (1.75, 1.0))
    f.glow['lid_far'] = clamp(lid_close)
    f.glow['lid_near'] = clamp(lid_close + 0.05 * bump(t, 0.3, 0.6, 0.9))

    # Dim desaturated tint
    f.tint = (1.0 - 0.21 * slump, 1.0 - 0.23 * slump, 1.0 - 0.19 * slump, 1.0)
    return f


def retreat(t):
    """Sluggish heavy sleeping withdrawal to the right, fading lids smoothly with skin."""
    h = ease(seg(t, 0.0, 1.35))
    fade = 1.0 - ease(seg(t, 0.18, 1.35))
    f = frame(fade)
    sleeping(f, 1.0)

    # Two sluggish backward inchworm waves as she drags away into the dark
    inch = math.sin(TAU * 1.5 * t) * (1.0 - ease(seg(t, 1.05, 1.35)))
    f.P.add('root', x=210.0 * h, y=-12.0 * h, sx=-0.065 * h, sy=-0.072 * h)  # min_sy=0.928, area=0.868!
    f.P.add('body', r=-2.5 * inch, sx=-0.032 * inch, sy=0.030 * inch)
    f.P.add('belly', sx=0.045 * inch, sy=0.050 * inch)
    f.P.add('pouch_mid', sx=0.04 * math.sin(TAU * 1.5 * t - 0.6), sy=0.04 * math.sin(TAU * 1.5 * t - 0.6))
    f.P.add('pouch_front', sx=0.04 * math.sin(TAU * 1.5 * t - 1.2), sy=0.04 * math.sin(TAU * 1.5 * t - 1.2))
    f.P.add('neck_0', r=2.0 * inch)
    f.P.add('head', r=2.5 * inch, x=-8.0 * inch)
    for i in range(5):
        f.P.add(f'tail_{i}', r=(-2.2 - i * 0.9) * h + (2.5 + i * 0.8) * math.sin(TAU * 1.5 * t - i * 0.4))

    f.tint = (1.0 - 0.12 * h, 1.0 - 0.12 * h, 1.0 - 0.10 * h, fade)
    return f


FUNCS = {
    'sleep_loop': sleep,
    'wake_up': wake,
    'idle_loop': idle,
    'attack': attack,
    'crush': crush,
    'summon': summon,
    'cast': cast,
    'curl': curl,
    'power_up': power_up,
    'hurt': hurt,
    'die': die,
    'retreat': retreat,
}
