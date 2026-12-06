"""Expressive multi-segment Spine 4.2 animations for Scale-Peeler Wyrm (剥鳞虫 / 刮甲石蚓).

Burrow dirt stays strictly planted at (0, 0) and trunk_base stays anchored at y <= 0
so the worm's lower body rim never exposes a cut edge above burrow_front or pokes out
below the rubble mound.
"""
import math
from rigutil import Frame, TAU, key, hold, bump, ease, seg, kick

ANIMS = {
    'idle_loop': (4.0, True),
    'attack': (1.06, False),
    'slam': (1.28, False),
    'cast': (1.40, False),
    'flurry': (1.32, False),
    'hurt': (0.58, False),
    'die': (1.45, False),
    'revive': (1.10, False),
    'summon': (0.95, False),
    'power_up': (0.95, False),
}

EVENTS = {
    'attack': [('bite_contact', 0.46)],
    'slam': [('slam_contact', 0.58)],
    'cast': [('siphon_start', 0.30), ('siphon_peak', 0.72)],
    'flurry': [('flurry_hit_0', 0.36), ('flurry_hit_1', 0.72)],
    'die': [('collapse', 1.08)],
}

COLD_START = ('summon', 'revive')


def wave(t, phase=0.0, period=4.0):
    return math.sin(TAU * t / period - phase) - math.sin(-phase)


def blink(f, amt):
    # Scale resting upper-lid crescent down smoothly to cover eyeballs cleanly with zero invert
    f.P.add('eye_far_lid', sy=2.5 * amt, y=-5.5 * amt)
    f.P.add('eye_near_lid', sy=2.7 * amt, y=-7.5 * amt)


def feelers(f, bias_deg):
    """Drive spring antenna rest-angle bias for emotion (pin back on strike, droop on die)."""
    f.bias['feeler_far_0'] = bias_deg * 0.9
    f.bias['feeler_far_1'] = bias_deg * 0.6
    f.bias['feeler_near_0'] = bias_deg
    f.bias['feeler_near_1'] = bias_deg * 0.65


def sway_plates(f, val, sx=0.0, sy=0.0, stagger=None):
    for i, sgn in enumerate([1.0, 0.88, 0.76, 0.64]):
        extra = stagger[i] if stagger is not None else 0.0
        f.P.add(f'plate_{i}', r=(val + extra) * sgn, sx=sx, sy=sy)


def idle(t):
    """Undulating S-curve peristalsis, curious forward peek, snappy beak nibbles, crystal shimmer."""
    f = Frame()
    w = wave(t)
    # Keep trunk_base firmly planted at y=0 inside burrow_front rim!
    f.P.add('trunk_base', r=3.1 * w, sy=0.030 * w, sx=-0.018 * w)

    # Richer traveling S-curve peristaltic wave climbing seg_0..5 -> neck -> head
    chain = ['seg_0', 'seg_1', 'seg_2', 'seg_3', 'seg_4', 'seg_5', 'neck']
    amps = [4.0, 4.4, 3.8, -3.9, -4.4, -4.1, 3.8]
    for i, (b, amp) in enumerate(zip(chain, amps)):
        hw = wave(t, 0.48 * i)
        bulge = wave(t, 0.58 * i, 2.0)
        f.P.add(b, r=amp * hw, sx=0.023 * bulge, sy=-0.011 * bulge + 0.014 * hw)

    # Curious forward-peek bob mid-loop (zero at t=0 and t=4)
    peek = bump(t, 1.55, 2.28, 3.20)
    f.P.add('seg_1', r=2.6 * peek)
    f.P.add('seg_3', r=-1.6 * peek)
    f.P.add('neck', r=3.6 * peek, x=-7.5 * peek)
    f.P.add('head', r=6.2 * wave(t, 2.1) + 5.6 * peek, x=-16.0 * peek, y=7.5 * wave(t, 1.55) - 7.5 * peek)

    # Lively asymmetric double chisel-beak clicking/nibbles with alert pauses
    n_open = (
        1.00 * bump(t, 0.46, 0.58, 0.69)
        + 0.85 * bump(t, 0.84, 0.98, 1.12)
        + 0.90 * bump(t, 2.26, 2.38, 2.50)
        + 0.65 * bump(t, 2.55, 2.65, 2.76)
    )
    n_click = (
        0.90 * bump(t, 0.65, 0.72, 0.80)
        + 0.80 * bump(t, 1.07, 1.15, 1.25)
        + 0.92 * bump(t, 2.46, 2.53, 2.61)
        + 0.72 * bump(t, 2.72, 2.79, 2.90)
    )
    f.P.add('jaw_upper', r=-12.0 * n_open + 7.8 * n_click + 1.6 * wave(t, 0.4))
    f.P.add('jaw_lower', r=14.0 * n_open - 5.2 * n_click - 1.8 * wave(t, 0.4))
    f.P.add('mouth_core', sx=0.08 * n_open - 0.05 * n_click, sy=0.09 * n_open - 0.05 * n_click)

    # Shimmering sequential rocking wave down plate_0..3 crystal shards
    for i in range(4):
        pw = wave(t, 0.55 + 0.50 * i)
        glint = wave(t, 0.40 + 0.52 * i, 2.0)
        f.P.add(f'plate_{i}', r=8.2 * pw - 4.2 * peek, sx=0.030 * glint, sy=0.048 * glint)

    # Subtle curious antenna perk during peek
    feelers(f, 8.0 * peek - 4.5 * wave(t, 1.2))

    # Crisp single blink + snappy double flicker
    b1 = bump(t, 1.04, 1.14, 1.26)
    b2 = bump(t, 2.82, 2.91, 3.01) + 0.88 * bump(t, 3.04, 3.12, 3.23)
    blink(f, max(b1, b2))
    return f


def attack(t):
    """Chisel Bite: deep taut cobra S-coil, blazing whip strike LEFT at 0.46s, hitstop & crystal rattle."""
    f = Frame()
    coil = hold(t, 0.0, 0.21, 0.29, 0.40)
    lunge = key(
        t,
        (0.0, 0.0),
        (0.24, -0.18),
        (0.35, 0.34),
        (0.46, 1.0),
        (0.52, 0.99),   # crisp 3-frame hitstop on bite_contact
        (0.60, 0.82),
        (0.80, -0.16),  # springy overshoot recoil
        (0.95, 0.04),
        (1.06, 0.0),
    )
    lp = max(0.0, lunge)
    hit_vib = math.sin(TAU * 24.0 * (t - 0.46)) * hold(t, 0.455, 0.47, 0.52, 0.58)

    # Planted trunk_base (y <= 0!) transferring deep coiled leverage into whip lunge
    f.P.add(
        'trunk_base',
        x=16.0 * coil - 20.0 * lunge,
        y=-14.0 * coil - 4.0 * lp,
        r=-8.5 * coil + 12.5 * lunge,
        sy=-0.03 * coil + 0.06 * lp,
        sx=0.025 * coil - 0.03 * lp,
    )
    # Taut cobra S-curve compression -> whipping extension (balanced bend to avoid inner pinching)
    for i, b in enumerate(['seg_0', 'seg_1', 'seg_2']):
        f.P.add(b, r=(-5.4 + 0.4 * i) * coil + (4.2 + 0.3 * i) * lunge)
    f.P.add('seg_3', r=-4.8 * coil + 2.8 * lunge)
    f.P.add('seg_4', r=-2.5 * coil + 1.8 * lunge)
    f.P.add('seg_5', r=-1.8 * coil + 1.6 * lunge)
    f.P.add('neck', r=-6.5 * coil + 5.8 * lunge, x=-13.0 * lp)
    f.P.add('head', r=-11.5 * coil + 11.5 * lunge + 2.0 * hit_vib, x=-34.0 * lp, y=-11.0 * lp + 3.0 * hit_vib)

    # Wide gaping scrapers on windup -> violent snap SHUT at bite_contact (0.46s)
    open_w = hold(t, 0.04, 0.24, 0.36, 0.435)
    snap = key(t, (0.0, 0.0), (0.38, 0.0), (0.46, 1.0), (0.55, 0.94), (0.76, 0.10), (1.06, 0.0))
    f.P.add('jaw_upper', r=-24.0 * open_w + 17.5 * snap + 1.8 * hit_vib)
    f.P.add('jaw_lower', r=28.0 * open_w - 8.5 * snap - 1.8 * hit_vib)
    f.P.add('mouth_core', sx=0.18 * open_w - 0.11 * snap, sy=0.16 * open_w - 0.10 * snap)

    # Ringing sequential damped rattle cascading down dorsal crystals after impact
    env = 1.0 - ease(seg(t, 0.80, 1.04))
    rattle = [10.5 * kick(t, 0.46 + 0.022 * i, 6.2, 5.4) * env for i in range(4)]
    sway_plates(f, 13.5 * coil - 13.0 * lunge, sx=0.08 * coil + 0.06 * lp, sy=0.10 * coil + 0.08 * lp, stagger=rattle)
    feelers(f, -20.0 * coil - 16.0 * lp)
    blink(f, 0.92 * bump(t, 0.41, 0.47, 0.65))
    return f


def slam(t):
    """Plated Slam: towering cobra rear-up -> heavy overhead smash-down at 0.58s + shockwave."""
    f = Frame()
    rear = key(t, (0.0, 0.0), (0.17, 0.72), (0.32, 1.0), (0.41, 0.94), (0.54, 0.0), (1.28, 0.0))
    smash = key(
        t,
        (0.0, 0.0),
        (0.39, 0.0),
        (0.50, 0.54),
        (0.58, 1.0),
        (0.67, 0.94),   # weighty ground-slam hold
        (0.95, -0.10),
        (1.15, 0.03),
        (1.28, 0.0),
    )
    sp = max(0.0, smash)
    env = 1.0 - ease(seg(t, 0.94, 1.24))

    # Rebounding shockwave traveling from head -> neck -> seg_5..0 -> trunk_base after 0.58s
    def shock(lag, amp=1.0):
        return amp * kick(t, 0.58 + lag, 5.8, 5.2) * env

    # Planted in burrow (y <= 0!): towering height comes from uncurling S-curve + sy stretch!
    f.P.add(
        'trunk_base',
        x=14.0 * rear - 20.0 * smash,
        y=-28.0 * sp,
        r=-11.5 * rear + 19.5 * smash + 2.0 * shock(0.08),
        sy=0.085 * rear - 0.05 * sp,
        sx=-0.04 * rear + 0.03 * sp,
    )
    f.P.add('seg_0', r=-7.4 * rear + 2.6 * smash + 1.4 * shock(0.065), sy=0.045 * rear)
    f.P.add('seg_1', r=-7.2 * rear + 2.4 * smash + 1.4 * shock(0.052), sy=0.040 * rear)
    f.P.add('seg_2', r=-6.4 * rear + 2.0 * smash + 1.2 * shock(0.040), sy=0.030 * rear)
    f.P.add('seg_3', r=-6.2 * rear + 1.3 * smash + 1.1 * shock(0.028))
    f.P.add('seg_4', r=-5.4 * rear + 0.7 * smash + 1.0 * shock(0.018))
    f.P.add('seg_5', r=-4.8 * rear + 0.8 * smash + 1.0 * shock(0.010))
    f.P.add('neck', r=-4.5 * rear + 3.6 * smash + 1.4 * shock(0.005))
    f.P.add('head', r=-11.0 * rear + 12.0 * smash + 2.8 * shock(0.0), x=-26.0 * sp, y=10.0 * rear - 18.0 * sp + 6.5 * shock(0.0))

    # Brief roar gape peaking while rearing -> jaws clench grimly tight during downward smash
    roar_open = bump(t, 0.08, 0.25, 0.42)
    clench = hold(t, 0.36, 0.48, 0.76, 1.08)
    f.P.add('jaw_upper', r=-12.0 * roar_open + 15.5 * clench)
    f.P.add('jaw_lower', r=15.0 * roar_open - 8.0 * clench)
    f.P.add('mouth_core', sx=0.08 * roar_open - 0.10 * clench, sy=0.08 * roar_open - 0.10 * clench)

    # Dorsal armor crystals bristle upright huge on rear, rattle violently on smash!
    rattle = [12.5 * shock(0.018 * i) for i in range(4)]
    sway_plates(
        f,
        -18.0 * rear + 16.0 * smash,
        sx=0.22 * rear + 0.14 * sp,
        sy=0.26 * rear + 0.14 * sp,
        stagger=rattle,
    )
    feelers(f, -22.0 * rear + 14.0 * sp)
    blink(f, 0.98 * bump(t, 0.51, 0.59, 0.84))
    return f


def cast(t):
    """Armor Siphon: sinister vibrating intake stance (0.30s -> 0.72s peak) pulsing head -> burrow."""
    f = Frame()
    lean_in = hold(t, 0.08, 0.28, 0.78, 1.04)
    gulp = bump(t, 0.78, 0.94, 1.24)
    vib = math.sin(TAU * 11.5 * t) * hold(t, 0.26, 0.34, 0.72, 0.82)

    # Grounded at y <= 0 throughout
    f.P.add(
        'trunk_base',
        x=-10.0 * lean_in + 8.0 * gulp,
        y=-12.0 * lean_in,
        r=3.5 * lean_in - 3.0 * gulp,
        sy=-0.025 * lean_in + 0.045 * gulp,
    )

    # Two cascading intake peristaltic pulses running head -> neck -> seg_5..0 -> trunk_base!
    for i, b in enumerate(['seg_0', 'seg_1', 'seg_2', 'seg_3', 'seg_4', 'seg_5']):
        d = 5 - i
        w1 = bump(t, 0.24 + d * 0.052, 0.40 + d * 0.052, 0.64 + d * 0.052)
        w2 = bump(t, 0.46 + d * 0.050, 0.62 + d * 0.050, 0.86 + d * 0.050)
        swallow = bump(t, 0.76 + d * 0.048, 0.90 + d * 0.048, 1.16 + d * 0.048)
        f.P.add(
            b,
            r=-2.6 * lean_in + 2.8 * swallow + 0.55 * vib,
            sx=0.065 * w1 + 0.075 * w2 + 0.080 * swallow,
            sy=0.032 * (w1 + w2) - 0.02 * swallow,
        )

    f.P.add('neck', r=-4.8 * lean_in + 4.8 * gulp, x=-13.0 * lean_in)
    f.P.add('head', r=-9.5 * lean_in + 7.5 * gulp + 1.2 * vib, x=-20.0 * lean_in, y=10.0 * lean_in - 5.0 * gulp + 1.8 * vib)

    # Wide scraping suction gape at 0.30s -> smug gulping clamp shut after peak!
    open_v = hold(t, 0.12, 0.28, 0.74, 0.86)
    swallow_shut = bump(t, 0.81, 0.92, 1.18)
    f.P.add('jaw_upper', r=-24.0 * open_v + 15.5 * swallow_shut + 2.8 * vib)
    f.P.add('jaw_lower', r=28.0 * open_v - 8.5 * swallow_shut - 2.8 * vib)
    f.P.add('mouth_core', sx=0.30 * open_v - 0.10 * swallow_shut, sy=0.30 * open_v - 0.10 * swallow_shut)

    # Bright pulsing cyan siphon vortex glow peaking cleanly at siphon_peak (0.72s)
    f.glow['mouth_glow'] = hold(t, 0.20, 0.34, 0.74, 0.95) * (0.88 + 0.12 * math.sin(TAU * 8.0 * t))

    # 4 dorsal crystal shards surge & flare sequentially arriving right at siphon_peak (0.72s)!
    for i in range(4):
        pop = bump(t, 0.42 + i * 0.075, 0.68 + i * 0.075, 1.06 + i * 0.07)
        f.P.add(f'plate_{i}', sx=0.25 * pop, sy=0.30 * pop, r=-12.5 * pop + 2.5 * vib)

    feelers(f, 12.0 * lean_in - 14.0 * gulp + 6.0 * vib)
    blink(f, 0.78 * bump(t, 0.84, 0.96, 1.18))
    return f


def flurry(t):
    """Burrow Scrape: two distinct angled frenzy-snaps (high diagonal @0.36s -> low sweep @0.72s)."""
    f = Frame()
    wind1 = bump(t, 0.0, 0.16, 0.30)
    hi_hit = key(t, (0.0, 0.0), (0.21, 0.0), (0.30, 0.56), (0.36, 1.0), (0.41, 0.90), (0.52, 0.0), (1.32, 0.0))
    reload_coil = bump(t, 0.42, 0.54, 0.64)
    lo_hit = key(
        t,
        (0.0, 0.0),
        (0.58, 0.0),
        (0.66, 0.55),
        (0.72, 1.0),
        (0.78, 0.96),   # crisp hitstop on second heavier bite
        (1.04, -0.14),
        (1.20, 0.03),
        (1.32, 0.0),
    )
    lp = max(0.0, lo_hit)

    # Distinct elevation/angle contrast: Hit #1 strikes HIGH-LEFT, Hit #2 sweeps LOW-LEFT!
    f.P.add(
        'trunk_base',
        x=12.0 * wind1 - 15.0 * hi_hit + 16.0 * reload_coil - 22.0 * lo_hit,
        y=-12.0 * wind1 - 3.0 * hi_hit - 16.0 * reload_coil - 24.0 * lp,
        r=-6.0 * wind1 + 4.5 * hi_hit - 8.0 * reload_coil + 16.5 * lo_hit,
        sy=0.05 * hi_hit - 0.04 * reload_coil - 0.03 * lp,
    )
    for b in ['seg_0', 'seg_1', 'seg_2']:
        f.P.add(b, r=-3.8 * wind1 - 1.2 * hi_hit - 4.4 * reload_coil + 3.4 * lo_hit)
    f.P.add('seg_3', r=-3.2 * wind1 - 2.2 * hi_hit - 3.8 * reload_coil + 2.6 * lo_hit)
    f.P.add('seg_4', r=-2.5 * wind1 - 2.8 * hi_hit - 3.0 * reload_coil + 1.8 * lo_hit)
    f.P.add('seg_5', r=-2.0 * wind1 - 2.4 * hi_hit - 2.4 * reload_coil + 1.8 * lo_hit)
    f.P.add('neck', r=-3.5 * wind1 + 2.5 * hi_hit - 4.8 * reload_coil + 5.8 * lo_hit, x=-10.0 * hi_hit - 12.0 * lp)
    f.P.add(
        'head',
        r=-6.0 * wind1 - 7.5 * hi_hit - 9.0 * reload_coil + 14.5 * lo_hit,
        x=-28.0 * hi_hit - 36.0 * lp,
        y=18.0 * hi_hit - 20.0 * lp,
    )

    # Crisp twin open -> snap shut cycles aligned exactly to 0.36s & 0.72s
    open1 = bump(t, 0.06, 0.21, 0.34)
    snap1 = bump(t, 0.29, 0.36, 0.46)
    open2 = bump(t, 0.44, 0.56, 0.69)
    snap2 = key(t, (0.0, 0.0), (0.64, 0.0), (0.72, 1.0), (0.80, 0.90), (0.98, 0.0), (1.32, 0.0))
    f.P.add('jaw_upper', r=-21.0 * open1 - 23.0 * open2 + 16.0 * snap1 + 18.0 * snap2)
    f.P.add('jaw_lower', r=25.0 * open1 + 27.0 * open2 - 8.0 * snap1 - 9.0 * snap2)
    f.P.add('mouth_core', sx=0.14 * (open1 + open2) - 0.10 * (snap1 + snap2), sy=0.12 * (open1 + open2) - 0.08 * (snap1 + snap2))

    # Frantic staggered plate clatter across both hits
    env = 1.0 - ease(seg(t, 0.98, 1.28))
    clatter = [
        7.5 * kick(t, 0.36 + 0.015 * i, 7.0, 8.0) * (1.0 - ease(seg(t, 0.54, 0.66)))
        + 10.5 * kick(t, 0.72 + 0.018 * i, 6.8, 5.5) * env
        for i in range(4)
    ]
    sway_plates(f, 9.0 * (wind1 + reload_coil) - 10.5 * hi_hit - 12.5 * lo_hit, sx=0.06 * (hi_hit + lp), sy=0.08 * (hi_hit + lp), stagger=clatter)
    feelers(f, -18.0 * (wind1 + reload_coil) - 10.0 * hi_hit + 12.0 * lp)
    blink(f, max(0.75 * bump(t, 0.31, 0.37, 0.48), 0.92 * bump(t, 0.67, 0.73, 0.90)))
    return f


def hurt(t):
    """Sharp snake-whiplash knockback recoil traveling head -> body with spring recovery."""
    f = Frame()
    def whip(lag):
        return key(
            t - lag,
            (0.0, 0.0),
            (0.075, 1.0),
            (0.16, 0.64),
            (0.30, -0.22),
            (0.44, 0.07),
            (0.56, 0.0),
        )
    h_head = whip(0.0)
    h_mid = whip(0.025)
    h_base = whip(0.045)
    f.P.add(
        'trunk_base',
        x=26.0 * h_base,
        y=-14.0 * max(0.0, h_base),
        r=-7.5 * h_base,
        sy=-0.04 * max(0.0, h_base),
        sx=0.035 * max(0.0, h_base),
    )
    for i, b in enumerate(['seg_0', 'seg_1', 'seg_2', 'seg_3', 'seg_4', 'seg_5']):
        hw = whip(0.040 - 0.006 * i)
        f.P.add(b, r=-4.4 * hw)
    f.P.add('neck', r=-6.8 * h_mid)
    f.P.add('head', r=-12.5 * h_head, x=14.0 * h_head, y=6.0 * max(0.0, h_head))
    f.P.add('jaw_upper', r=-16.0 * max(0.0, h_head))
    f.P.add('jaw_lower', r=19.0 * max(0.0, h_head))
    f.P.add('mouth_core', sx=0.12 * max(0.0, h_head), sy=0.12 * max(0.0, h_head))

    rattle = [8.5 * kick(t, 0.07 + 0.015 * i, 7.0, 6.5) * (1.0 - ease(seg(t, 0.42, 0.57))) for i in range(4)]
    sway_plates(f, 13.0 * h_mid, stagger=rattle)
    feelers(f, -24.0 * max(0.0, h_head))
    blink(f, 1.05 * bump(t, 0.0, 0.06, 0.34))
    return f


def _death_pose(u):
    """Heavy limp arched slump resting chin near burrow rim (all body sy >= 0.82)."""
    f = Frame()
    h = ease(u)
    f.P.add('trunk_base', x=-26.0 * h, y=-46.0 * h, r=30.0 * h, sx=0.05 * h, sy=-0.18 * h)
    f.P.add('seg_0', r=4.6 * h, sy=-0.06 * h)
    f.P.add('seg_1', r=4.4 * h, sy=-0.05 * h)
    f.P.add('seg_2', r=3.2 * h)
    f.P.add('seg_3', r=1.0 * h)
    f.P.add('seg_4', r=0.5 * h)
    f.P.add('seg_5', r=1.2 * h)
    f.P.add('neck', r=5.2 * h)
    f.P.add('head', r=10.5 * h, y=-6.0 * h)
    f.P.add('jaw_upper', r=13.5 * h)
    f.P.add('jaw_lower', r=-7.5 * h)
    sway_plates(f, 11.0 * h, sx=-0.06 * h, sy=-0.08 * h)
    feelers(f, 24.0 * h)
    blink(f, 1.05 * h)
    f.tint = (1.0 - 0.25 * h, 1.0 - 0.26 * h, 1.0 - 0.21 * h, 1.0)
    return f


def die(t):
    """Dramatic coiled death-spasm -> heavy limp collapse at 1.08s with thud bounce."""
    u = key(
        t,
        (0.0, 0.0),
        (0.18, 0.0),
        (0.45, 0.24),
        (0.84, 0.62),
        (1.08, 1.0),
        (1.18, 0.93),   # weighty limp thud bounce on collapse
        (1.32, 1.0),
        (1.45, 1.0),
    )
    f = _death_pose(u)
    spasm = bump(t, 0.0, 0.12, 0.32)
    f.P.add('trunk_base', x=20.0 * spasm, r=-9.5 * spasm)
    for b in ['seg_0', 'seg_1', 'seg_2', 'seg_3']:
        f.P.add(b, r=-3.8 * spasm)
    f.P.add('head', r=-13.0 * spasm, y=8.0 * spasm)
    f.P.add('jaw_upper', r=-18.0 * spasm)
    f.P.add('jaw_lower', r=22.0 * spasm)
    sway_plates(f, -12.0 * spasm)

    # Exhausted shiver before final drop + plate settle rattle on collapse (1.08s)
    shiver = math.sin(TAU * 9.5 * t) * hold(t, 0.30, 0.44, 0.88, 1.05)
    f.P.add('neck', r=2.4 * shiver)
    f.P.add('head', r=3.2 * shiver)
    thud = kick(t, 1.08, 4.8, 6.8) * (1.0 - ease(seg(t, 1.32, 1.44)))
    sway_plates(f, 7.5 * thud)
    f.P.add('head', r=3.5 * thud)
    return f


def revive(t):
    """Smooth recovery starting identically from _death_pose(1.0) with defiant wake-up snap."""
    u = 1.0 - ease(seg(t, 0.08, 0.94))
    f = _death_pose(u)
    shudder = math.sin(TAU * 10.0 * t) * hold(t, 0.04, 0.14, 0.38, 0.56)
    f.P.add('head', r=3.0 * shudder)
    snap = bump(t, 0.64, 0.82, 1.06)
    f.P.add('head', r=-6.0 * snap)
    f.P.add('jaw_upper', r=-11.0 * bump(t, 0.56, 0.70, 0.82) + 8.0 * bump(t, 0.78, 0.86, 0.98))
    f.P.add('jaw_lower', r=13.0 * bump(t, 0.56, 0.70, 0.82) - 5.0 * bump(t, 0.78, 0.86, 0.98))
    sway_plates(f, -8.5 * snap, sx=0.08 * snap, sy=0.10 * snap)
    return f


def summon(t):
    """Explosive burrow emergence safely tucked inside burrow_front (no bottom poke-out!)."""
    f = Frame()
    arrive = 1.0 - ease(seg(t, 0.0, 0.62))
    pop = bump(t, 0.34, 0.58, 0.94)
    # y=-82 stays cleanly above burrow_front bottom (y=951 vs body bottom 845 -> 927 < 951!)
    f.P.add('trunk_base', y=-82.0 * arrive, sx=-0.06 * arrive, sy=-0.18 * arrive + 0.06 * pop, r=8.0 * arrive - 5.0 * pop)
    for b in ['seg_0', 'seg_1', 'seg_2', 'seg_3']:
        f.P.add(b, r=5.5 * arrive - 3.6 * pop)
    f.P.add('neck', r=6.0 * arrive - 3.0 * pop)
    f.P.add('head', r=10.0 * arrive - 7.5 * pop)
    f.P.add('jaw_upper', r=12.0 * arrive - 17.0 * pop)
    f.P.add('jaw_lower', r=-9.0 * arrive + 20.0 * pop)
    sway_plates(f, 8.0 * arrive - 13.0 * pop, sx=0.14 * pop, sy=0.16 * pop)
    feelers(f, 18.0 * arrive - 16.0 * pop)
    return f


def power_up(t):
    """Fierce proud towering flaring hiss with vibrating beak and cyan crystal surge."""
    f = Frame()
    gather = bump(t, 0.0, 0.22, 0.44)
    swell = hold(t, 0.20, 0.42, 0.64, 0.94)
    hiss_vib = math.sin(TAU * 12.5 * t) * hold(t, 0.34, 0.42, 0.64, 0.76)

    # Planted trunk_base at y <= 0; tall proud flare from uncurling + sy!
    f.P.add(
        'trunk_base',
        x=10.0 * gather - 4.0 * swell,
        y=-18.0 * gather,
        r=-5.5 * gather - 6.5 * swell,
        sy=-0.04 * gather + 0.075 * swell,
        sx=0.03 * gather - 0.02 * swell,
    )
    for i, b in enumerate(['seg_0', 'seg_1', 'seg_2', 'seg_3', 'seg_4']):
        f.P.add(b, r=2.5 * gather - 4.2 * swell, sx=0.065 * swell, sy=0.025 * swell)
    f.P.add('neck', r=-4.0 * swell)
    f.P.add('head', r=5.0 * gather - 10.5 * swell + 1.5 * hiss_vib, y=10.0 * swell + 2.0 * hiss_vib)
    f.P.add('jaw_upper', r=9.0 * gather - 20.0 * swell + 2.6 * hiss_vib)
    f.P.add('jaw_lower', r=-6.0 * gather + 24.0 * swell - 2.6 * hiss_vib)
    f.P.add('mouth_core', sx=0.20 * swell, sy=0.20 * swell)
    f.glow['mouth_glow'] = 0.72 * swell * (0.90 + 0.10 * math.sin(TAU * 10.0 * t))

    for i in range(4):
        pop = hold(t, 0.22 + i * 0.045, 0.42 + i * 0.045, 0.62 + i * 0.03, 0.90 + i * 0.015)
        f.P.add(f'plate_{i}', r=-16.0 * pop + 3.2 * hiss_vib, sx=0.24 * pop, sy=0.28 * pop)
    feelers(f, -20.0 * swell + 5.0 * hiss_vib)
    return f


FUNCS = {
    'idle_loop': idle,
    'attack': attack,
    'slam': slam,
    'cast': cast,
    'flurry': flurry,
    'hurt': hurt,
    'die': die,
    'revive': revive,
    'summon': summon,
    'power_up': power_up,
}
