"""Leech Mother (V3) — flat-grounded brood matriarch (zero hinged-door tilting!),
internal brood-pouch waves, tidal-wave crush slam, distinct summon vs cast, and
hive-depressurization / sequential brood-churn + tail-unroll death."""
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


def body_pose(f, x=0.0, y=0.0, r=0.0, sx=0.0, sy=0.0, anchor=True, press_front=True):
    """Place `body` strictly flat-grounded on y=0 (NEVER tilts her flat base off the floor!)."""
    bsx = 1.0 + sx
    bsy = 1.0 + sy
    rad = math.radians(r)
    c, s = math.cos(rad), math.sin(rad)
    # Pivot is at (-130, 210). Keep vertical bottom under x=-300..+100 flush at y=0.
    # For negative r (tiny front lift), drop slightly instead of lifting so the left belly never hovers!
    tilt_comp = 105.0 * max(0.0, s) + 120.0 * min(0.0, s)
    by = 210.0 * sy + tilt_comp + y
    f.P.add('body', r=r, x=x, y=by, sx=sx, sy=sy)
    if press_front and r < 0.0:
        # Extra gravity pull on front/mid pouches whenever body rocks slightly back (-r)
        lift_px = -s * 420.0
        f.P.add('pouch_front', y=-0.90 * lift_px, r=-0.75 * r)
        f.P.add('pouch_mid', y=-0.45 * lift_px, r=-0.50 * r)
    if anchor:
        # Local offset of sucker relative to body is (202, -190).
        lx, ly = 202.0, -190.0
        wx = x + c * bsx * lx - s * bsy * ly - lx
        wy = by + s * bsx * lx + c * bsy * ly - ly
        inv_x = (c * (-wx) + s * (-wy)) / max(bsx, 0.5)
        inv_y = (-s * (-wx) + c * (-wy)) / max(bsy, 0.5)
        ssx = clamp(1.0 / bsx, 0.92, 1.08) - 1.0
        ssy = clamp(1.0 / bsy, 0.92, 1.08) - 1.0
        f.P.add('sucker', r=-0.92 * r, x=0.92 * inv_x, y=0.90 * inv_y, sx=ssx, sy=ssy)


def tail_wave(f, t, start, peak, end, strength, lag_step=0.036):
    """Heavy trailing whip across tail_0..4 (tapers tip on inward +r so tail_4 stays clear of back)."""
    gains = (0.38, 0.52, 0.62, 0.58, 0.40) if strength > 0 else (0.42, 0.60, 0.85, 1.05, 1.22)
    for i, g in enumerate(gains):
        lag = i * lag_step
        f.P.add(f'tail_{i}', r=strength * g * bump(t, start + lag, peak + lag, end + lag))


def _drop_curve(t, t0, t1, bounce_amp=0.0):
    """Weighty gravity slump 0->1 over [t0, t1] with soft wet micro-bounce right at t1."""
    if t <= t0:
        return 0.0
    if t < t1:
        u = (t - t0) / (t1 - t0)
        return u * u * (2.35 - 1.35 * u)
    if bounce_amp <= 0.0:
        return 1.0
    dt = t - t1
    if dt > 0.24:
        return 1.0
    return 1.0 - bounce_amp * math.sin(math.pi * min(dt / 0.15, 1.0)) * (1.0 - ease(dt / 0.24))


# ------------------------------------------------------------------ Shared sleeping base pose
def sleeping(f, h=1.0):
    """Flat-grounded slumped slumber pose (body |r|<=2.0 deg, keeping sleep_loop/wake_up/retreat grounded!)."""
    body_pose(f, x=2.0 * h, y=-4.0 * h, r=1.8 * h, sx=0.020 * h, sy=-0.022 * h)
    f.P.add('belly', sx=0.060 * h, sy=-0.058 * h, y=-10.0 * h)
    f.P.add('pouch_front', x=-10.0 * h, y=-8.0 * h, sx=0.062 * h, sy=-0.055 * h)
    f.P.add('pouch_mid', x=6.0 * h, y=-8.0 * h, sx=0.065 * h, sy=-0.058 * h)
    # Drive heavy sleeping droop through neck_0/neck_1/head keeping lip_lower well above fold seam
    f.P.add('neck_0', r=3.6 * h, x=4.0 * h, y=-12.0 * h)
    f.P.add('neck_1', r=3.8 * h, x=2.0 * h, y=-10.0 * h)
    f.P.add('head', r=-2.5 * h, x=2.0 * h, y=-10.0 * h)
    f.P.add('mouth', r=-1.5 * h, sx=0.032 * h, sy=-0.115 * h)
    f.P.add('lip_upper', y=-4.5 * h)
    f.P.add('lip_lower', y=6.5 * h)
    for i, ang in enumerate((-5.0, -5.5, -6.5, -8.5, -10.5)):
        f.P.add(f'tail_{i}', r=ang * h)


# ------------------------------------------------------------------ sleep_loop (4.80s)
def sleep(t):
    f = frame(1.0)
    sleeping(f, 1.0)
    w = cwave(t, 0.0, 4.8)
    w2 = cwave(t, 1.05, 2.4)
    snore = bump(t, 2.55, 3.18, 3.98)
    inhale = 0.5 * (w + 0.25 * w2)

    # Keeps total body |r| <= 3.1 deg, |s-1| <= 0.036, ds <= 0.032!
    f.P.add(
        'body',
        r=-1.1 * inhale + 1.0 * snore,
        y=4.0 * inhale - 3.0 * snore,
        sx=-0.010 * inhale + 0.010 * snore,
        sy=0.014 * inhale - 0.012 * snore,
    )
    wb = cwave(t, 0.38, 4.8)
    f.P.add(
        'belly',
        sx=0.065 * wb - 0.024 * snore,
        sy=0.088 * wb - 0.030 * snore,
        y=12.0 * wb - 5.0 * snore,
    )
    # Slow sleeping brood ripple inside mid & front pouches
    pm = cwave(t, 0.72, 4.8) + 0.30 * cwave(t, 0.4, 2.4)
    pf = cwave(t, 1.18, 4.8) + 0.30 * cwave(t, 1.6, 2.4)
    f.P.add('pouch_mid', x=4.0 * pm, y=4.0 * pm, sx=0.048 * pm, sy=0.058 * pm)
    f.P.add('pouch_front', x=-4.0 * pf, y=4.0 * pf, sx=0.044 * pf, sy=0.054 * pf)

    f.P.add('neck_0', r=-1.4 * cwave(t, 0.55, 4.8) + 1.4 * snore, y=7.0 * cwave(t, 0.55, 4.8) - 4.0 * snore)
    f.P.add('neck_1', r=-1.5 * cwave(t, 0.90, 4.8) + 1.6 * snore, y=6.0 * cwave(t, 0.90, 4.8) - 3.0 * snore)
    f.P.add('head', r=-2.8 * cwave(t, 1.15, 4.8) + 3.2 * snore, y=8.0 * cwave(t, 1.15, 4.8) - 6.0 * snore)

    # Wet exhaling snore puff on lips
    f.P.add('mouth', sx=0.025 * w + 0.085 * snore, sy=0.032 * w + 0.105 * snore)
    f.P.add('lip_upper', y=5.5 * snore)
    f.P.add('lip_lower', y=-3.0 * w - 10.0 * snore)

    for i in range(5):
        tw = cwave(t, 0.52 + i * 0.48, 4.8)
        f.P.add(f'tail_{i}', r=(2.4 + i * 1.1) * tw)
    return f


# ------------------------------------------------------------------ wake_up (1.50s, eyes_open@0.56)
def wake(t):
    h_sleep = 1.0 - key(t, (0.0, 0.0), (0.18, 0.08), (0.50, 0.56), (0.86, 1.0), (1.50, 1.0))
    # Heavy asymmetric eyelid flutter peeling wide open across eyes_open = 0.56s
    lf = key(t, (0.0, 1.0), (0.22, 1.0), (0.32, 0.70), (0.40, 0.88), (0.54, 0.16), (0.72, 0.0), (1.50, 0.0))
    ln = key(t, (0.0, 1.0), (0.25, 1.0), (0.35, 0.74), (0.44, 0.92), (0.58, 0.22), (0.76, 0.0), (1.50, 0.0))
    f = Frame()
    f.glow.update(lid_far=clamp(lf), lid_near=clamp(ln))
    sleeping(f, h_sleep)

    stir = math.sin(TAU * 7.5 * t) * bump(t, 0.04, 0.24, 0.48)
    yawn = key(t, (0.0, 0.0), (0.32, 0.0), (0.64, 0.82), (0.84, 1.0), (1.14, 0.30), (1.32, -0.05), (1.50, 0.0))

    # Grounded body: |r| <= 3.2 deg, ds <= 0.058!
    f.P.add('body', r=-2.6 * yawn + 0.45 * stir, x=10.0 * yawn, y=2.0 * yawn, sx=-0.022 * yawn, sy=0.032 * yawn)
    f.P.add('sucker', x=-9.0 * yawn, r=2.4 * yawn)
    # Heavy belly swells upward like a waking tide while pouches remain flush on y=0
    f.P.add('belly', y=20.0 * yawn + 5.0 * stir, sx=-0.035 * yawn + 0.03 * stir, sy=0.115 * yawn)
    f.P.add('pouch_front', y=-20.0 * yawn - 4.0 * stir, sx=0.04 * yawn, sy=0.05 * yawn)
    f.P.add('pouch_mid', y=-12.0 * yawn + 5.0 * stir, sx=0.045 * yawn, sy=0.055 * yawn)

    f.P.add('neck_0', r=-1.0 * yawn, x=6.0 * yawn, y=4.0 * yawn)
    f.P.add('neck_1', r=-0.8 * yawn, x=4.0 * yawn, y=3.0 * yawn)
    f.P.add('head', r=-2.8 * yawn + 0.9 * stir, x=4.0 * yawn, y=5.0 * yawn)

    yawn_maw = bump(t, 0.44, 0.80, 1.24)
    f.P.add('mouth', r=-3.0 * yawn_maw, sx=0.13 * yawn_maw, sy=0.14 * yawn_maw)
    f.P.add('lip_upper', y=4.5 * yawn_maw)
    f.P.add('lip_lower', y=-15.0 * yawn_maw)

    tail_wave(f, t, 0.36, 0.82, 1.44, 10.5, lag_step=0.038)
    return f


# ------------------------------------------------------------------ idle_loop (4.00s)
def idle(t):
    f = frame(0.0)
    wb = cwave(t, 0.0, 4.0)
    wr = cwave(t, 0.25, 4.0)
    loom = bump(t, 1.42, 2.02, 2.70)

    # Very quiet grounded matriarch base: dx <= 12px, |r| <= 1.8 deg, |s-1| <= 0.018!
    body_pose(
        f,
        x=-5.0 * wr - 4.0 * loom,
        r=1.3 * cwave(t, 0.16, 4.0) + 1.0 * loom,
        sx=0.016 * wb - 0.008 * loom,
        sy=-0.014 * wb + 0.008 * loom,
    )

    wbel = cwave(t, 0.50, 4.0)
    f.P.add('belly', x=-6.0 * wbel, y=12.0 * wbel, sx=0.056 * wbel, sy=0.078 * wbel, r=-1.8 * wbel)

    # Living brood-churn inside mid & front pouches (out-of-phase 4.0s breath + 2.0s larva squirms!)
    pm = cwave(t, 0.80, 4.0) + 0.48 * cwave(t, 0.25, 2.0)
    pf = cwave(t, 1.45, 4.0) + 0.48 * cwave(t, 1.40, 2.0)
    f.P.add('pouch_mid', x=6.0 * pm, y=5.0 * pm, sx=0.048 * pm, sy=0.058 * pm)
    f.P.add('pouch_front', x=-6.0 * pf, y=5.0 * pf, sx=0.046 * pf, sy=0.056 * pf)

    # Heavy swaying front neck & hooded head (biased safely downward during loom)
    wn0 = cwave(t, 0.65, 4.0)
    wn1 = cwave(t, 1.32, 4.0)
    f.P.add('neck_0', r=1.8 * wn0 + 2.2 * loom, x=-6.0 * loom, y=4.0 * wn0 - 6.0 * loom, sx=0.018 * wn0, sy=0.026 * wn0)
    f.P.add('neck_1', r=2.2 * wn1 + 2.4 * loom, x=-6.0 * loom, y=4.0 * wn1 - 5.0 * loom, sx=0.018 * wn1, sy=0.026 * wn1)

    wh = cwave(t, 1.52, 4.0)
    f.P.add('head', r=-4.8 * wh - 2.0 * loom, x=-10.0 * wh - 8.0 * loom, y=8.0 * cwave(t, 1.28, 4.0) - 6.0 * loom)

    # Wet rhythmic mouth & lip suction pulse (2.0s cycle)
    wm = cwave(t, 0.25, 2.0)
    wl = cwave(t, 0.60, 2.0)
    f.P.add('mouth', r=-2.5 * wm, sx=0.052 * wm + 0.045 * loom, sy=0.062 * wm + 0.052 * loom)
    f.P.add('lip_upper', y=5.5 * wl + 3.5 * loom)
    f.P.add('lip_lower', y=-8.5 * wl - 6.0 * loom)

    # Slow heavy trailing tail sway (tail_0..4)
    for i, amp in enumerate((4.2, 6.2, 8.2, 10.2, 11.5)):
        st = cwave(t, 0.35 + i * 0.56, 4.0)
        f.P.add(f'tail_{i}', r=amp * (st + 0.16 * i * cwave(t, 0.6 + i * 0.42, 2.0)))

    # Asymmetric heavy double blink
    b1_f = bump(t, 2.08, 2.22, 2.42)
    b1_n = bump(t, 2.13, 2.27, 2.47)
    b2_f = bump(t, 2.66, 2.76, 2.92)
    b2_n = bump(t, 2.70, 2.80, 2.96)
    f.glow['lid_far'] = clamp(0.95 * b1_f + 0.80 * b2_f)
    f.glow['lid_near'] = clamp(0.95 * b1_n + 0.80 * b2_n)
    return f


# ------------------------------------------------------------------ attack (1.40s, bite_contact@0.52)
def attack(t):
    f = frame(0.0)
    # Planted heavy coil-back -> thunderous internal neck/head snap lunge hitting 0.52s w/ 3-frame hitstop!
    wind = key(t, (0.0, 0.0), (0.14, 0.52), (0.28, 1.0), (0.34, 0.95), (0.45, 0.0), (1.40, 0.0))
    lunge = key(
        t,
        (0.0, 0.0),
        (0.32, 0.0),
        (0.43, 0.56),
        (0.52, 1.0),    # exact bite_contact!
        (0.57, 1.0),    # 3-frame crisp hitstop
        (0.68, 0.72),
        (0.90, -0.22),  # weighty pull-back recoil
        (1.14, 0.06),
        (1.40, 0.0),
    )
    slap = kick(t, 0.52, freq=3.8, damp=6.4) * (1.0 - ease(seg(t, 1.12, 1.40)))

    # Tight grounded base: body dx <= 35px (budget <= 42px), |r| <= 3.6 deg, ds <= 0.066!
    body_pose(
        f,
        x=13.0 * wind - 21.0 * lunge,
        y=-2.0 * max(0.0, lunge),
        r=-2.6 * wind + 3.0 * lunge + 0.55 * slap,
        sx=-0.028 * wind + 0.030 * lunge + 0.008 * slap,
        sy=0.028 * wind - 0.028 * lunge - 0.008 * slap,
    )

    # Heavy belly & brood pouches stay flat on y=0, then ripple horizontally backward after bite impact!
    f.P.add(
        'belly',
        x=14.0 * wind - 22.0 * lunge + 14.0 * slap,
        y=16.0 * wind - 8.0 * lunge,
        sx=-0.055 * wind + 0.065 * lunge + 0.065 * slap,
        sy=0.105 * wind - 0.055 * lunge - 0.055 * slap,
    )
    pf_slosh = kick(t, 0.54, freq=3.8, damp=5.8) * (1.0 - ease(seg(t, 1.16, 1.40)))
    pm_slosh = kick(t, 0.62, freq=3.5, damp=5.4) * (1.0 - ease(seg(t, 1.24, 1.40)))
    f.P.add(
        'pouch_front',
        x=10.0 * wind - 18.0 * lunge + 16.0 * pf_slosh,
        y=-10.0 * wind - 4.0 * lunge,
        sx=-0.03 * wind + 0.06 * pf_slosh,
        sy=0.05 * wind - 0.05 * pf_slosh,
    )
    f.P.add(
        'pouch_mid',
        x=8.0 * wind - 12.0 * lunge + 18.0 * pm_slosh,
        y=-4.0 * wind - 2.0 * lunge,
        sx=-0.025 * wind + 0.065 * pm_slosh,
        sy=0.045 * wind - 0.055 * pm_slosh,
    )

    # Drive muscular reach through neck_0 -> neck_1 -> head -> mouth keeping outer snout rim fold-free!
    f.P.add('neck_0', r=-1.1 * wind + 3.8 * lunge, x=18.0 * wind - 20.0 * lunge, y=4.0 * wind - 8.0 * lunge, sx=-0.02 * wind + 0.03 * lunge)
    f.P.add('neck_1', r=-0.9 * wind + 4.0 * lunge, x=14.0 * wind - 18.0 * lunge, y=3.0 * wind - 8.0 * lunge, sx=-0.02 * wind + 0.03 * lunge)
    f.P.add('head', r=-3.2 * wind - 4.2 * lunge + 1.8 * slap, x=10.0 * wind - 18.0 * lunge, y=4.0 * wind - 6.0 * lunge)

    # Wide predatory gape before impact -> heavy snap clamp ON bite_contact (0.52s)!
    gape = key(t, (0.0, 0.0), (0.14, 0.48), (0.32, 0.94), (0.46, 1.0), (0.515, 0.0), (1.40, 0.0))
    snap_shut = key(t, (0.0, 0.0), (0.49, 0.0), (0.52, 1.0), (0.64, 0.94), (0.90, 0.18), (1.12, 0.0), (1.40, 0.0))
    f.P.add(
        'mouth',
        r=-3.5 * gape + 3.0 * snap_shut,
        x=4.0 * gape - 4.0 * lunge,
        sx=0.13 * gape + 0.04 * snap_shut,
        sy=0.13 * gape - 0.13 * snap_shut,
    )
    f.P.add('lip_upper', y=4.5 * gape - 7.0 * snap_shut)
    f.P.add('lip_lower', y=-15.0 * gape + 10.5 * snap_shut)

    glare = hold(t, 0.22, 0.40, 0.66, 1.04)
    f.glow['lid_far'] = 0.52 * glare
    f.glow['lid_near'] = 0.58 * glare

    tail_wave(f, t, 0.02, 0.28, 0.52, -11.0, lag_step=0.032)
    tail_wave(f, t, 0.38, 0.66, 1.32, 13.0, lag_step=0.040)
    return f


# ------------------------------------------------------------------ crush (1.60s, crush_contact@0.66)
def crush(t):
    """Tidal-wave matriarch slam — flat base & pouches STAY PLANTED (ZERO hinged-door tilt!).

    Massive upper belly, neck & head swell/heave high like a rising wave while pouches remain
    heavy on y=0 -> thick front torso/neck/head SLAMS straight down onto floor @0.66s ->
    horizontal ripple splash surges backward: pouch_front -> belly -> pouch_mid -> tail_0..4!
    """
    f = frame(0.0)
    rise = key(t, (0.0, 0.0), (0.18, 0.52), (0.36, 0.96), (0.47, 1.0), (0.58, 0.0), (1.60, 0.0))
    slam = key(
        t,
        (0.0, 0.0),
        (0.47, 0.0),
        (0.58, 0.62),
        (0.66, 1.0),    # exact crush_contact!
        (0.78, 0.97),   # heavy ground-crushing hold
        (1.06, 0.46),   # slow weighty haul back upright
        (1.36, -0.05),
        (1.60, 0.0),
    )
    shock = kick(t, 0.66, freq=4.0, damp=5.6) * (1.0 - ease(seg(t, 1.24, 1.60)))

    # Strictly grounded flat base: dx <= 28px (budget <= 32px), |r| <= 4.0 deg, ds <= 0.076!
    body_pose(
        f,
        x=12.0 * rise - 15.0 * slam,
        y=3.0 * rise - 4.0 * slam,
        r=-3.4 * rise + 3.4 * slam + 0.55 * shock,
        sx=-0.032 * rise + 0.038 * slam + 0.006 * shock,
        sy=0.038 * rise - 0.034 * slam - 0.006 * shock,
    )

    # Sequential horizontal ripple splash rolling front -> back right after slam @0.66s!
    sp_pf = bump(t, 0.58, 0.68, 1.06) + 0.35 * kick(t, 0.66, freq=4.2, damp=5.6) * (1.0 - ease(seg(t, 1.20, 1.60)))
    sp_bel = bump(t, 0.62, 0.74, 1.16) + 0.35 * kick(t, 0.70, freq=3.8, damp=5.4) * (1.0 - ease(seg(t, 1.26, 1.60)))
    sp_pm = bump(t, 0.68, 0.82, 1.26) + 0.38 * kick(t, 0.76, freq=3.4, damp=5.0) * (1.0 - ease(seg(t, 1.32, 1.60)))

    # Rise: belly surges high like a tidal crest while pouches stay heavy & flat on floor!
    # Slam: belly compresses low & wide while pouches splash horizontally outward in sequence!
    f.P.add(
        'belly',
        x=10.0 * rise - 12.0 * slam,
        y=42.0 * rise - 20.0 * slam - 4.0 * sp_bel,
        sx=-0.072 * rise + 0.140 * slam + 0.052 * sp_bel,
        sy=0.185 * rise - 0.122 * slam - 0.040 * sp_bel,
    )
    f.P.add(
        'pouch_front',
        x=12.0 * rise - 25.0 * slam - 10.0 * sp_pf,
        y=-20.0 * rise - 12.0 * slam,
        sx=0.045 * rise + 0.135 * slam + 0.054 * sp_pf,
        sy=0.065 * rise - 0.118 * slam - 0.042 * sp_pf,
    )
    f.P.add(
        'pouch_mid',
        x=-6.0 * rise + 26.0 * slam + 14.0 * sp_pm,
        y=-14.0 * rise - 10.0 * slam,
        sx=0.045 * rise + 0.145 * slam + 0.056 * sp_pm,
        sy=0.060 * rise - 0.118 * slam - 0.044 * sp_pm,
    )

    # Thick front neck & hooded head heave up cleanly on rise, then SLAM deeply down @0.66s
    # while keeping body<->mouth upper & lower seams strictly fold-free!
    f.P.add('neck_0', r=-1.2 * rise + 5.6 * slam, x=10.0 * rise - 10.0 * slam, y=6.0 * rise - 22.0 * slam, sx=0.025 * slam, sy=0.04 * rise - 0.04 * slam)
    f.P.add('neck_1', r=-1.0 * rise + 5.4 * slam, x=6.0 * rise - 8.0 * slam, y=4.0 * rise - 16.0 * slam, sx=0.025 * slam, sy=0.03 * rise - 0.03 * slam)
    f.P.add('head', r=-3.0 * rise - 4.2 * slam + 1.8 * shock, x=4.0 * rise - 8.0 * slam, y=4.0 * rise - 12.0 * slam)

    snarl = bump(t, 0.08, 0.38, 0.60)
    grunt = bump(t, 0.58, 0.70, 1.12)
    f.P.add('mouth', r=-3.2 * snarl - 2.0 * slam, x=4.0 * snarl - 2.0 * slam, sx=0.12 * snarl + 0.10 * grunt, sy=0.12 * snarl - 0.12 * grunt)
    f.P.add('lip_upper', y=4.2 * snarl - 5.5 * grunt)
    f.P.add('lip_lower', y=-14.0 * snarl + 8.5 * grunt)

    f.glow['lid_far'] = clamp(0.38 * rise + 0.90 * bump(t, 0.58, 0.70, 1.08))
    f.glow['lid_near'] = clamp(0.42 * rise + 0.92 * bump(t, 0.58, 0.70, 1.08))

    # Tail braces low during rise, then ripples backward-up from the ground shockwave!
    tail_wave(f, t, 0.04, 0.40, 0.64, -12.0, lag_step=0.036)
    tail_wave(f, t, 0.64, 0.90, 1.52, 13.5, lag_step=0.048)
    return f


# ------------------------------------------------------------------ summon (1.80s, brood_release@0.76)
def summon(t):
    """Low rhythmic brood-birthing pouch wave: tail -> pouch_mid -> pouch_front -> belly -> wide low mouth.
    Stays LOW & hunched throughout (visibly opposite to high choking `cast`!)."""
    f = frame(0.0)
    pulse1 = bump(t, 0.05, 0.25, 0.50)
    pulse2 = bump(t, 0.30, 0.50, 0.76)
    expel = key(
        t,
        (0.0, 0.0),
        (0.48, 0.0),
        (0.76, 1.0),    # exact brood_release!
        (0.94, 0.90),   # sustained birthing hold
        (1.28, 0.22),
        (1.54, -0.04),
        (1.80, 0.0),
    )
    sigh = bump(t, 1.14, 1.42, 1.76)

    # Low grounded matriarch base: stays bowed slightly forward (+r), never rears!
    body_pose(
        f,
        x=8.0 * pulse1 - 12.0 * expel,
        y=-4.0 * expel - 3.0 * sigh,
        r=1.4 * pulse1 + 2.8 * expel + 1.0 * sigh,
        sx=-0.020 * (pulse1 + 0.5 * pulse2) + 0.032 * expel + 0.015 * sigh,
        sy=0.022 * (pulse1 + 0.5 * pulse2) - 0.028 * expel - 0.014 * sigh,
    )

    # Huge sequential rear-to-front brood contraction rolling pouch_mid -> pouch_front -> belly!
    pm_swell = bump(t, 0.06, 0.28, 0.58) + 0.75 * bump(t, 0.28, 0.48, 0.78)
    pf_swell = bump(t, 0.20, 0.42, 0.74) + 0.80 * bump(t, 0.42, 0.62, 0.94)
    empty = bump(t, 0.72, 1.00, 1.62)
    f.P.add(
        'pouch_mid',
        x=-14.0 * pm_swell + 8.0 * empty,
        y=14.0 * pm_swell - 10.0 * empty,
        sx=0.125 * pm_swell - 0.065 * empty,
        sy=0.140 * pm_swell - 0.080 * empty,
    )
    f.P.add(
        'pouch_front',
        x=-18.0 * pf_swell + 6.0 * empty,
        y=8.0 * pf_swell - 12.0 * empty,
        sx=0.130 * pf_swell - 0.065 * empty,
        sy=0.140 * pf_swell - 0.080 * empty,
    )

    bel_swell = bump(t, 0.30, 0.58, 0.96)
    f.P.add(
        'belly',
        x=-12.0 * bel_swell,
        y=14.0 * bel_swell - 14.0 * empty,
        sx=0.115 * bel_swell - 0.060 * empty,
        sy=0.135 * bel_swell - 0.075 * empty,
    )

    # Low bowed pushing extension through neck & head (clear of lower mouth/body seam!)
    n0_wave = bump(t, 0.40, 0.64, 1.02)
    n1_wave = bump(t, 0.48, 0.72, 1.08)
    f.P.add('neck_0', r=2.2 * expel + 1.2 * pulse2, x=-10.0 * expel, y=-6.0 * expel, sx=0.035 * n0_wave, sy=0.072 * n0_wave)
    f.P.add('neck_1', r=2.2 * expel, x=-10.0 * expel, y=-5.0 * expel, sx=0.035 * n1_wave, sy=0.075 * n1_wave)
    f.P.add('head', r=-2.8 * expel, x=-10.0 * expel, y=-4.0 * expel - 6.0 * sigh)

    # Massive round low birthing maw right at 0.76s
    f.P.add('mouth', r=-1.2 * expel, sx=0.16 * expel + 0.04 * pulse1, sy=0.15 * expel + 0.04 * pulse1)
    f.P.add('lip_upper', y=5.5 * expel)
    f.P.add('lip_lower', y=-10.5 * expel - 3.5 * sigh)

    strain = hold(t, 0.22, 0.50, 0.96, 1.42)
    f.glow['lid_far'] = 0.90 * strain
    f.glow['lid_near'] = 0.92 * strain

    # Tail drives rear brood push inward, then flops relaxed backward
    tail_wave(f, t, 0.04, 0.38, 0.76, 12.0, lag_step=0.046)
    tail_wave(f, t, 0.64, 0.98, 1.70, -12.5, lag_step=0.050)
    return f


# ------------------------------------------------------------------ cast (1.65s, parasite_release@0.76)
def cast(t):
    """High choking double-gag throat cough spitting LEFT (distinct from low pouch `summon`!).
    Flat base stays firmly grounded on y=0 — zero hinged-door tilting!"""
    f = frame(0.0)
    rear = key(t, (0.0, 0.0), (0.20, 0.68), (0.36, 1.0), (0.58, 0.96), (0.71, 0.0), (1.65, 0.0))
    gag1 = bump(t, 0.14, 0.28, 0.43)
    gag2 = bump(t, 0.40, 0.54, 0.69)
    gag = clamp(gag1 + 1.15 * gag2, 0.0, 1.2)

    spit = key(
        t,
        (0.0, 0.0),
        (0.60, 0.0),
        (0.76, 1.0),    # exact parasite_release!
        (0.84, 0.92),   # sharp cough hold
        (1.05, -0.34),  # violent kickback recoil!
        (1.26, 0.10),
        (1.46, -0.03),
        (1.65, 0.0),
    )

    # Grounded base: dx <= 27px (budget <= 30px), |r| <= 3.6 deg, ds <= 0.068!
    body_pose(
        f,
        x=11.0 * rear + 3.0 * gag - 12.0 * max(0.0, spit) + 18.0 * max(0.0, -spit),
        r=-2.6 * rear - 0.6 * gag + 2.8 * spit,
        sx=-0.028 * rear + 0.028 * spit,
        sy=0.032 * rear - 0.026 * spit,
    )

    # Abdomen & pouches PINCH sharply INWARD on each choking gag (opposite of summon's plump swell!)
    f.P.add(
        'belly',
        x=16.0 * gag - 16.0 * spit,
        y=26.0 * rear + 14.0 * gag - 10.0 * spit,
        sx=-0.105 * gag + 0.075 * spit,
        sy=0.135 * gag - 0.070 * spit,
    )
    f.P.add('pouch_mid', x=14.0 * gag, y=-6.0 * rear, sx=-0.095 * gag + 0.07 * max(0.0, -spit), sy=0.090 * gag - 0.055 * spit)
    f.P.add('pouch_front', x=22.0 * gag - 14.0 * max(0.0, spit), y=-12.0 * rear, sx=-0.105 * gag + 0.075 * spit, sy=0.100 * gag - 0.060 * spit)

    # Sharp high throat cocking & whip snap forward-left (respects upper/left snout border seam!)
    f.P.add('neck_0', r=-1.1 * rear - 0.4 * gag + 4.0 * spit, x=14.0 * rear - 18.0 * spit, y=5.0 * rear - 8.0 * spit, sx=-0.035 * gag, sy=0.065 * gag2)
    f.P.add('neck_1', r=-0.9 * rear + 1.4 * gag + 3.6 * spit, x=10.0 * rear - 18.0 * spit, y=4.0 * rear - 6.0 * spit, sy=0.072 * bump(t, 0.52, 0.66, 0.88))
    f.P.add('head', r=-3.6 * rear - 1.8 * gag - 4.2 * spit, x=8.0 * rear - 18.0 * spit, y=5.0 * rear + 3.0 * gag - 5.0 * spit)

    # Tightly pinched choking gag during double-heave -> explosive spit flare @0.76s!
    flare = key(t, (0.0, 0.0), (0.62, 0.0), (0.76, 1.0), (0.86, 0.86), (1.12, 0.0), (1.65, 0.0))
    f.P.add(
        'mouth',
        r=-3.6 * rear + 2.0 * flare,
        x=4.0 * rear - 4.0 * flare,
        sx=-0.03 * gag + 0.14 * flare,
        sy=-0.12 * gag + 0.14 * flare,
    )
    f.P.add('lip_upper', y=-6.0 * gag + 5.0 * flare)
    f.P.add('lip_lower', y=8.5 * gag - 14.5 * flare)

    glare = hold(t, 0.14, 0.30, 0.88, 1.26)
    f.glow['lid_far'] = 0.60 * glare
    f.glow['lid_near'] = 0.66 * glare

    tail_wave(f, t, 0.12, 0.48, 0.74, -12.0, lag_step=0.032)
    tail_wave(f, t, 0.66, 0.90, 1.54, 13.0, lag_step=0.036)
    return f


# ------------------------------------------------------------------ curl (1.40s, settle@0.48)
def curl(t):
    f = frame(0.0)
    prep = bump(t, 0.0, 0.14, 0.28)
    h = key(
        t,
        (0.0, 0.0),
        (0.14, -0.05),
        (0.32, 0.74),
        (0.48, 1.0),    # exact settle!
        (0.72, 1.03),
        (0.94, 0.96),
        (1.22, -0.04),
        (1.40, 0.0),
    )
    pulse = math.sin(TAU * 3.0 * (t - 0.48)) * hold(t, 0.42, 0.54, 0.84, 0.98)

    body_pose(
        f,
        x=16.0 * h,
        y=-4.0 * h,
        r=2.6 * h - 1.2 * prep + 0.4 * pulse,
        sx=-0.032 * h + 0.008 * pulse,
        sy=0.034 * h + 0.008 * pulse,
    )
    f.P.add('belly', x=16.0 * h, y=18.0 * h, sx=-0.080 * h + 0.030 * pulse, sy=0.120 * h + 0.035 * pulse)
    f.P.add('pouch_front', x=22.0 * h, y=9.0 * h, sx=-0.075 * h + 0.026 * pulse, sy=0.100 * h + 0.030 * pulse)
    f.P.add('pouch_mid', x=14.0 * h, y=12.0 * h, sx=-0.075 * h + 0.026 * pulse, sy=0.105 * h + 0.030 * pulse)

    f.P.add('neck_0', r=4.0 * h, x=15.0 * h, y=-8.0 * h)
    f.P.add('neck_1', r=4.0 * h, x=11.0 * h, y=-7.0 * h)
    f.P.add('head', r=-3.2 * h, x=9.0 * h, y=-8.0 * h)

    f.P.add('mouth', sx=0.02 * h, sy=-0.13 * h)
    f.P.add('lip_upper', y=-7.0 * h)
    f.P.add('lip_lower', y=8.5 * h)

    for i, ang in enumerate((3.8, 5.2, 5.8, 4.4, 2.2)):
        f.P.add(f'tail_{i}', r=ang * h + 0.6 * pulse)

    f.glow['lid_far'] = clamp(0.92 * h)
    f.glow['lid_near'] = clamp(0.94 * h)
    return f


# ------------------------------------------------------------------ power_up (1.50s)
def power_up(t):
    f = frame(0.0)
    gather = key(t, (0.0, 0.0), (0.28, 1.0), (0.38, 0.86), (0.56, 0.0), (1.50, 0.0))
    swell = key(t, (0.0, 0.0), (0.30, 0.0), (0.58, 0.96), (0.78, 1.0), (1.02, 0.68), (1.28, -0.06), (1.50, 0.0))
    tremor = math.sin(TAU * 9.5 * t) * hold(t, 0.52, 0.64, 0.88, 1.04)

    body_pose(
        f,
        x=12.0 * gather - 8.0 * swell,
        y=-4.0 * gather + 2.0 * swell,
        r=2.4 * gather - 2.8 * swell + 0.45 * tremor,
        sx=-0.026 * gather + 0.028 * swell,
        sy=-0.022 * gather + 0.034 * swell,
    )
    # Massive staggered brood-swell while base stays flat on y=0
    f.P.add('belly', sx=-0.055 * gather + 0.130 * swell, sy=-0.045 * gather + 0.165 * swell, y=-10.0 * gather + 24.0 * swell)
    pm = bump(t, 0.30, 0.64, 1.24)
    pf = bump(t, 0.42, 0.76, 1.34)
    f.P.add('pouch_mid', x=8.0 * pm, y=-8.0 * swell + 6.0 * pm, sx=0.125 * pm, sy=0.135 * pm)
    f.P.add('pouch_front', x=-12.0 * pf, y=-14.0 * swell + 6.0 * pf, sx=0.125 * pf, sy=0.135 * pf)

    f.P.add('neck_0', r=3.8 * gather - 1.0 * swell + 0.35 * tremor, y=-10.0 * gather + 4.0 * swell, sy=0.035 * swell)
    f.P.add('neck_1', r=3.6 * gather - 0.8 * swell + 0.35 * tremor, y=-8.0 * gather + 3.0 * swell, sy=0.035 * swell)
    f.P.add('head', r=-2.5 * gather - 2.8 * swell + 0.8 * tremor, y=-8.0 * gather + 4.0 * swell)

    f.P.add('mouth', r=-3.0 * swell, sx=0.02 * gather + 0.13 * swell, sy=-0.10 * gather + 0.13 * swell)
    f.P.add('lip_upper', y=-5.0 * gather + 4.2 * swell)
    f.P.add('lip_lower', y=6.5 * gather - 15.0 * swell)

    rush = bump(t, 0.38, 0.72, 1.18)
    f.tint = (1.0, 1.0 - 0.08 * rush, 1.0 - 0.09 * rush, 1.0)

    fierce = hold(t, 0.42, 0.60, 0.94, 1.24)
    f.glow['lid_far'] = 0.48 * fierce
    f.glow['lid_near'] = 0.52 * fierce

    tail_wave(f, t, 0.06, 0.30, 0.62, -10.0, lag_step=0.035)
    tail_wave(f, t, 0.38, 0.76, 1.42, 12.5, lag_step=0.042)
    return f


# ------------------------------------------------------------------ hurt (0.65s)
def hurt(t):
    f = frame(0.0)
    snap = key(t, (0.0, 0.0), (0.08, 1.0), (0.17, 0.72), (0.33, -0.20), (0.49, 0.07), (0.65, 0.0))
    jiggle = kick(t, 0.08, freq=4.8, damp=6.4) * (1.0 - ease(seg(t, 0.46, 0.65)))
    j_pf = kick(t, 0.11, freq=4.4, damp=6.0) * (1.0 - ease(seg(t, 0.48, 0.65)))
    j_pm = kick(t, 0.16, freq=4.0, damp=5.6) * (1.0 - ease(seg(t, 0.50, 0.65)))
    lag_f = bump(t, 0.0, 0.05, 0.12)
    lag_b = bump(t, 0.05, 0.13, 0.36)

    # Strictly grounded: body dx <= 22px (budget <= 26px), |r| <= 3.5 deg, ds <= 0.052!
    body_pose(
        f,
        x=18.0 * snap,
        r=-2.6 * snap + 0.65 * jiggle,
        sx=-0.024 * snap + 0.012 * jiggle,
        sy=0.026 * snap - 0.011 * jiggle,
    )
    f.P.add('belly', x=16.0 * snap - 14.0 * jiggle, y=10.0 * snap, sx=-0.06 * snap + 0.07 * jiggle, sy=0.085 * snap - 0.06 * jiggle)
    f.P.add('pouch_front', x=20.0 * snap - 18.0 * j_pf, sx=0.075 * j_pf, sy=-0.065 * j_pf)
    f.P.add('pouch_mid', x=14.0 * snap - 18.0 * j_pm, sx=0.075 * j_pm, sy=-0.068 * j_pm)

    f.P.add('neck_0', r=-1.0 * snap, x=14.0 * snap, y=4.0 * snap)
    f.P.add('neck_1', r=-0.8 * snap + 2.2 * lag_f, x=10.0 * snap, y=3.0 * snap)
    f.P.add('head', r=3.0 * lag_f - 3.6 * lag_b + 1.6 * jiggle, x=10.0 * lag_b, y=4.0 * lag_b)

    gag = bump(t, 0.0, 0.10, 0.40)
    f.P.add('mouth', r=-2.8 * gag, sx=0.12 * gag, sy=0.12 * gag)
    f.P.add('lip_upper', y=4.0 * gag)
    f.P.add('lip_lower', y=-13.5 * gag)

    f.glow['lid_far'] = 0.88 * hold(t, 0.0, 0.05, 0.24, 0.48)
    f.glow['lid_near'] = 0.92 * hold(t, 0.02, 0.08, 0.27, 0.52)

    tail_wave(f, t, 0.02, 0.16, 0.54, 12.5, lag_step=0.028)
    tail_wave(f, t, 0.20, 0.38, 0.62, -7.0, lag_step=0.026)
    return f


# ------------------------------------------------------------------ die (1.75s, collapse@1.20)
def die(t):
    """Hive Depressurization / Brood Turmoil + Sequential Exhale Collapse (母巢失压 / 育儿囊翻涌 + 逐节吐息瘫伏):
    Beat 1 (0.00-0.44s): Sharp out-of-phase internal brood turmoil in pouch_mid & pouch_front; slight gagging rear & fluttering lids.
    Beat 2 (0.44-0.88s): Long hollow dying exhale; sequential pouch sag (pouch_front @0.50 -> pouch_mid @0.64 -> belly @0.76).
    Beat 3 (0.84-1.34s, collapse@1.20s): Front-to-back muscular collapse — head drops w/ wet bounce @1.20s, neck_1 bows, neck_0 arches,
                         tail_0..4 unrolls backward ONE VERTEBRA AT A TIME (0.065s lag each!). lid_far shuts @1.00s, lid_near flutters & seals @1.24s.
    Beat 4 (1.34-1.75s): Subtle chilling final internal brood stir inside pouch_mid @1.48s; bruised pale-plum drained tint (0.64,0.59,0.65,1.0).
    """
    f = Frame()

    # Beat 1 (0.00-0.44s): frantic startled brood writhing sharply OUT-OF-PHASE inside her pouches!
    # Phased so around t=0.25s pouch_mid crests HIGH while pouch_front troughs LOW (unmistakable asymmetry!).
    turmoil_env = bump(t, 0.02, 0.24, 0.48)
    churn_m = turmoil_env * (math.cos(TAU * 4.0 * (t - 0.25)) + 0.25 * math.sin(TAU * 7.6 * t))
    churn_f = turmoil_env * (-math.cos(TAU * 4.4 * (t - 0.25)) + 0.25 * math.sin(TAU * 8.1 * t + 1.2))
    rear_gag = bump(t, 0.0, 0.21, 0.46)
    shudder = math.sin(TAU * 11.0 * t) * bump(t, 0.04, 0.24, 0.56)

    # Beat 2 (0.44-0.88s): long hollow exhale + SEQUENTIAL internal pouch depressurization!
    exhale = bump(t, 0.38, 0.66, 0.98)
    sag_pf = ease(seg(t, 0.38, 0.72))   # pouch_front drops/shifts down-forward FIRST (~0.50s)
    sag_pm = ease(seg(t, 0.56, 0.92))   # pouch_mid lags & shifts heavy outward (~0.64-0.75s)
    sag_bel = ease(seg(t, 0.68, 1.08))  # belly settles deeply into y=0 (~0.76-0.95s)

    # Beat 3 (0.84-1.34s, collapse@1.20s): front-to-back sequential muscular collapse!
    c_body = ease(seg(t, 0.64, 1.18))
    c_hd = _drop_curve(t, 0.78, 1.20, bounce_amp=0.09)   # head hits floor w/ soft wet bounce at 1.20s!
    c_n1 = _drop_curve(t, 0.83, 1.24, bounce_amp=0.05)   # neck_1 bows limp behind it
    c_n0 = _drop_curve(t, 0.88, 1.28, bounce_amp=0.03)   # neck_0 arches forward
    head_bounce = bump(t, 1.15, 1.21, 1.33)              # micro wet squash pulse on impact

    # tail_0 -> tail_1 -> tail_2 -> tail_3 -> tail_4 unrolls backward with EXACT 0.065s lag per vertebra!
    c_tl = [_drop_curve(t, 0.84 + i * 0.065, 1.16 + i * 0.065, bounce_amp=0.04) for i in range(5)]

    # Beat 4 (1.34-1.75s): one subtle chilling final internal brood stir inside pouch_mid around 1.48s!
    final_stir = bump(t, 1.35, 1.49, 1.67) - 0.28 * bump(t, 1.56, 1.62, 1.71)
    final_symp = bump(t, 1.39, 1.52, 1.69)

    # Keep `body` strictly upright & grounded the ENTIRE clip:
    # dx <= 17px (budget <= 22px), |r| <= 3.3 deg (budget <= 4.5 deg), sy >= 0.962 (budget >= 0.96!), ds <= 0.064!
    body_pose(
        f,
        x=8.0 * rear_gag - 8.0 * c_body,
        y=-2.0 * c_body,
        r=-2.1 * rear_gag + 3.1 * c_body + 0.35 * shudder,
        sx=-0.018 * rear_gag + 0.034 * c_body,
        sy=0.022 * rear_gag - 0.036 * c_body,   # settled sy = 0.964!
    )

    # Sequential internal pouch turmoil -> heavy flat depressurization -> final eerie stir!
    f.P.add(
        'pouch_front',
        x=-34.0 * sag_pf + 20.0 * churn_f - 5.0 * final_symp,
        y=-8.0 * sag_pf + 16.0 * churn_f - 3.0 * head_bounce,
        r=4.2 * churn_f,
        sx=0.148 * sag_pf + 0.130 * churn_f + 0.025 * head_bounce + 0.026 * final_symp,
        sy=-0.138 * sag_pf + 0.135 * churn_f - 0.020 * head_bounce + 0.024 * final_symp,  # min_sy >= 0.84!
    )
    f.P.add(
        'pouch_mid',
        x=28.0 * sag_pm + 22.0 * churn_m - 16.0 * final_stir,
        y=-6.0 * sag_pm + 20.0 * churn_m + 18.0 * final_stir,
        r=-4.8 * churn_m + 3.5 * final_stir,
        sx=0.150 * sag_pm + 0.135 * churn_m + 0.092 * final_stir,
        sy=-0.138 * sag_pm + 0.145 * churn_m + 0.105 * final_stir,  # unmistakable creeping brood stir @1.49s!
    )
    f.P.add(
        'belly',
        x=-10.0 * sag_bel + 12.0 * (churn_m - churn_f) * 0.5 - 5.0 * final_symp,
        y=-18.0 * sag_bel + 16.0 * rear_gag + 10.0 * (churn_m + churn_f) * 0.5 + 7.0 * final_symp,
        sx=0.125 * sag_bel - 0.045 * rear_gag + 0.05 * churn_m + 0.030 * final_symp,
        sy=-0.125 * sag_bel + 0.095 * rear_gag + 0.06 * churn_f + 0.040 * final_symp,
    )

    # Front spine: Beat 1 slight gagging rear -> Beat 2 heavy breath slump -> Beat 3 sequential drop onto floor!
    # (Balanced across neck_0/neck_1/head to stay strictly fold-free at body<->mouth border seams!)
    f.P.add(
        'neck_0',
        r=-1.0 * rear_gag + 1.6 * exhale + 5.6 * c_n0 + 0.35 * shudder,
        x=8.0 * rear_gag - 8.0 * c_n0,
        y=3.5 * rear_gag - 6.0 * exhale - 20.0 * c_n0,
        sx=0.025 * c_n0,
        sy=0.03 * rear_gag - 0.045 * c_n0,
    )
    f.P.add(
        'neck_1',
        r=-0.8 * rear_gag + 1.8 * exhale + 5.8 * c_n1 - 0.35 * shudder,
        x=6.0 * rear_gag - 6.0 * c_n1,
        y=2.5 * rear_gag - 5.0 * exhale - 16.0 * c_n1,
        sx=0.022 * c_n1,
        sy=0.025 * rear_gag - 0.045 * c_n1,
    )
    f.P.add(
        'head',
        r=-3.2 * rear_gag + 1.8 * exhale - 3.6 * c_hd + 1.1 * shudder + 2.2 * head_bounce,
        x=4.0 * rear_gag - 8.0 * c_hd,
        y=4.0 * rear_gag - 5.0 * exhale - 12.0 * c_hd - 4.0 * head_bounce,
    )

    # Mouth: shuddering gag in Beat 1 -> long hollow yawning exhale in Beat 2 -> slack half-open rest!
    mouth_open = clamp(0.80 * rear_gag + 0.95 * exhale, 0.0, 1.05)
    f.P.add(
        'mouth',
        r=-3.2 * rear_gag - 2.5 * c_hd,
        sx=0.125 * mouth_open + 0.062 * c_hd + 0.025 * head_bounce,
        sy=0.125 * mouth_open - 0.095 * c_hd - 0.020 * head_bounce,
    )
    f.P.add('lip_upper', y=4.5 * mouth_open + 1.5 * c_hd + 1.2 * shudder)
    f.P.add('lip_lower', y=-14.0 * mouth_open + 3.0 * c_hd - 1.6 * shudder - 2.5 * head_bounce)

    # tail_0 -> tail_1 -> tail_2 -> tail_3 -> tail_4 unrolls backward flat right ON y=0 (0.065s vertebra lag!)
    tail_unroll = (-16.0, -15.5, -20.0, -24.5, -29.0)
    tail_turmoil = (5.0, 6.5, 8.0, 7.5, 6.0)
    for i in range(5):
        ci = c_tl[i]
        ty = (-2.0 if i == 0 else (10.0 if i == 1 else (4.0 if i == 2 else 0.0))) * ci
        tx = (14.0 if i == 0 else 0.0) * ci
        f.P.add(
            f'tail_{i}',
            r=tail_unroll[i] * ci + tail_turmoil[i] * churn_m,
            x=tx,
            y=ty,
        )

    # Asynchronous eyelids: flutter half-shut in Beat 1; lid_far seals @1.00s; lid_near flutters once then seals @1.24s!
    # (Patcher multiplies lid_far & lid_near RGB by f.tint so closed eyelids seamlessly match dead skin!)
    lid_far = key(
        t,
        (0.00, 0.00),
        (0.12, 0.58),
        (0.24, 0.34),
        (0.38, 0.62),
        (0.58, 0.48),
        (0.82, 0.82),
        (1.00, 1.00),
        (1.75, 1.00),
    )
    lid_near = key(
        t,
        (0.00, 0.00),
        (0.15, 0.54),
        (0.28, 0.30),
        (0.42, 0.58),
        (0.64, 0.46),
        (0.92, 0.86),
        (1.04, 0.94),
        (1.11, 0.58),   # poignant final flutter!
        (1.24, 1.00),   # seals shut right after head collapse bounce!
        (1.75, 1.00),
    )
    f.glow['lid_far'] = clamp(lid_far)
    f.glow['lid_near'] = clamp(lid_near)

    # Bruised pale-plum drained tint -> (0.64, 0.59, 0.65, 1.0)
    th = ease(seg(t, 0.28, 1.32))
    f.tint = (
        1.0 + (0.64 - 1.0) * th,
        1.0 + (0.59 - 1.0) * th,
        1.0 + (0.65 - 1.0) * th,
        1.0,
    )
    return f


# ------------------------------------------------------------------ retreat (1.35s)
def retreat(t):
    """Sluggish heavy sleeping withdrawal to the right via two peristaltic backward inchworm pulses,
    fading skin & tinted eyelids smoothly to 0."""
    # Stepped peristaltic withdrawal instead of rigid linear slide
    p1 = ease(seg(t, 0.06, 0.64))
    p2 = ease(seg(t, 0.62, 1.32))
    h = 0.46 * p1 + 0.54 * p2
    fade = 1.0 - ease(seg(t, 0.22, 1.35))
    f = frame(fade)
    sleeping(f, 1.0)

    inch = math.sin(TAU * 1.5 * t) * (1.0 - ease(seg(t, 1.08, 1.35)))
    f.P.add('root', x=195.0 * h, y=-6.0 * h, sx=-0.045 * h, sy=-0.045 * h)
    # Keep total body |r| <= 3.1 deg, |s-1| <= 0.036, ds <= 0.038!
    f.P.add('body', x=7.0 * inch, r=-1.2 * inch, sx=-0.014 * inch, sy=0.014 * inch)
    f.P.add('belly', x=10.0 * inch, sx=0.055 * inch, sy=0.065 * inch, y=8.0 * inch)
    pm_w = math.sin(TAU * 1.5 * t - 0.65) * (1.0 - ease(seg(t, 1.08, 1.35)))
    pf_w = math.sin(TAU * 1.5 * t - 1.30) * (1.0 - ease(seg(t, 1.08, 1.35)))
    f.P.add('pouch_mid', x=10.0 * pm_w, sx=0.055 * pm_w, sy=0.055 * pm_w)
    f.P.add('pouch_front', x=10.0 * pf_w, sx=0.055 * pf_w, sy=0.055 * pf_w)
    f.P.add('neck_0', r=2.0 * inch, x=-8.0 * inch)
    f.P.add('head', r=2.8 * inch, x=-10.0 * inch)
    for i in range(5):
        tw = math.sin(TAU * 1.5 * t - i * 0.45) * (1.0 - ease(seg(t, 1.08, 1.35)))
        f.P.add(f'tail_{i}', r=(-3.0 - i * 1.2) * h + (3.5 + i * 1.0) * tw)

    f.tint = (1.0 - 0.14 * h, 1.0 - 0.14 * h, 1.0 - 0.10 * h, fade)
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
