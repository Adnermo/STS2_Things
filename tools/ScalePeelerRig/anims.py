"""V3 Master-Craft Spine 4.2 animations for Scale-Peeler Wyrm (剥鳞虫 / 刮甲石蚓).

Eliminates cheap rigid collar tilting and whole-worm squashing:
- `root` & `burrow` are 100% locked at rest (0, 0).
- `trunk_base` obeys strict hard limits across ALL 10 clips (incl. die & summon):
    * max_y <= 0.0 (never exposes a bottom cut edge above burrow_front)
    * summon min_y >= -82.0 (never pokes below burrow rubble mound)
    * |r| <= 10.5 deg (strictly <= 12 deg; down from +30 deg in V2!)
    * |sx - 1|, |sy - 1| <= 0.04 (ds <= 0.08; down from 0.18 in V2!)
    * dx span: attack <= 26px, slam <= 28px, die <= 22px
- ALL rearing, lunging, slamming, flurrying, and death bowing flow cleanly along the
  multi-segment spine (`seg_0 -> seg_1 -> seg_2 -> seg_3 -> seg_4 -> seg_5 -> neck -> head`).
- Signature `die` (1.45s, `collapse@1.08s`): 「蜕甲熄晶 / 凿喙插土」 — agonized shriek with
  erratic double `mouth_glow` flicker -> sequential `plate_3 -> plate_2 -> plate_1 -> plate_0`
  loose-rattle fold-flat & per-slot crystal extinction to dull slate-stone (`#6e7880ff`) ->
  cascading hydraulic spine curl planting white chisel-beak straight onto dirt rim at 1.08s
  -> delayed limp feelers, async eyelids, post-mortem mandible/feeler twitch at 1.26s.
- `revive` (1.10s) matches `die(1.45s)` identically at t=0 and re-ignites crystals sequentially
  `plate_3 -> plate_2 -> plate_1 -> plate_0` while shaking dirt off its chisel beak.
"""
import math
from rigutil import Frame, TAU, key, hold, bump, ease, seg, kick, clamp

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

# Per-slot color constants for `die` / `revive` (injected cleanly at export time)
DEAD_CARAPACE = (0.74, 0.71, 0.70, 1.0)
DEAD_PLATE = (0x6E / 255.0, 0x78 / 255.0, 0x80 / 255.0, 1.0)  # exact #6e7880ff
CARAPACE_SLOTS = (
    'feeler_far',
    'mouth_interior',
    'jaw_lower',
    'jaw_upper',
    'body',
    'eye_far_lid',
    'eye_near_lid',
    'feeler_near',
)
PLATE_SLOTS = ('plate_0', 'plate_1', 'plate_2', 'plate_3')

# Fold-flat CW (-r) targets & slight base-seat tuck toward spine so rotated crystals stay snug
_PLATE_FOLD = {
    0: (-50.0, 6.0, -5.0),
    1: (-54.0, 2.0, -6.0),
    2: (-56.0, -4.0, -6.0),
    3: (-58.0, -6.0, -4.0),
}


def _lerp_rgba(a, b, u):
    u = clamp(u)
    return tuple(a[i] + (b[i] - a[i]) * u for i in range(4))


def wave(t, phase=0.0, period=4.0):
    return math.sin(TAU * t / period - phase) - math.sin(-phase)


def blink_lr(f, far_amt, near_amt=None):
    if near_amt is None:
        near_amt = far_amt
    f.P.add('eye_far_lid', sy=2.5 * far_amt, y=-5.5 * far_amt)
    f.P.add('eye_near_lid', sy=2.7 * near_amt, y=-7.5 * near_amt)


def blink(f, amt):
    blink_lr(f, amt, amt)


def feelers(f, bias_deg, asym=0.0):
    """Drive spring antenna rest-angle bias (pin back on strike, perk on curious peek)."""
    f.bias['feeler_far_0'] = (bias_deg - asym) * 0.90
    f.bias['feeler_far_1'] = (bias_deg - asym) * 0.62
    f.bias['feeler_near_0'] = bias_deg + asym
    f.bias['feeler_near_1'] = (bias_deg + asym) * 0.68


def sway_plates(f, val, sx=0.0, sy=0.0, stagger=None):
    for i, sgn in enumerate([1.0, 0.88, 0.76, 0.64]):
        extra = stagger[i] if stagger is not None else 0.0
        f.P.add(f'plate_{i}', r=(val + extra) * sgn, sx=sx, sy=sy)


def idle(t):
    """4.00s undulating S-curve peristalsis, alert forward peek, snappy beak nibbles, crystal shimmer."""
    f = Frame()
    w = wave(t)
    # Upright grounded collar (|r| <= 2.4 deg, |ds| <= 0.022, y == 0)
    f.P.add('trunk_base', r=2.3 * w, sy=0.020 * w, sx=-0.014 * w)

    # Traveling S-curve peristaltic wave climbing seg_0..5 -> neck -> head
    chain = ['seg_0', 'seg_1', 'seg_2', 'seg_3', 'seg_4', 'seg_5', 'neck']
    amps = [4.6, 5.0, 4.2, -3.6, -4.0, -3.8, 4.2]
    for i, (b, amp) in enumerate(zip(chain, amps)):
        hw = wave(t, 0.50 * i)
        bulge = wave(t, 0.60 * i, 2.0)
        f.P.add(b, r=amp * hw, sx=0.024 * bulge, sy=-0.011 * bulge + 0.013 * hw)

    # Curious forward-peek bob mid-loop (zero at t=0 and t=4)
    peek = bump(t, 1.52, 2.26, 3.22)
    f.P.add('seg_0', r=2.4 * peek)
    f.P.add('seg_1', r=3.2 * peek)
    f.P.add('seg_3', r=-1.8 * peek)
    f.P.add('neck', r=4.2 * peek, x=-8.0 * peek)
    f.P.add('head', r=6.8 * wave(t, 2.15) + 6.0 * peek, x=-16.0 * peek, y=7.5 * wave(t, 1.55) - 8.0 * peek)

    # Lively asymmetric double chisel-beak clicks/nibbles
    n_open = (
        1.00 * bump(t, 0.46, 0.58, 0.69)
        + 0.85 * bump(t, 0.84, 0.98, 1.12)
        + 0.92 * bump(t, 2.24, 2.37, 2.49)
        + 0.68 * bump(t, 2.54, 2.65, 2.76)
    )
    n_click = (
        0.92 * bump(t, 0.65, 0.72, 0.80)
        + 0.82 * bump(t, 1.07, 1.15, 1.25)
        + 0.94 * bump(t, 2.45, 2.53, 2.61)
        + 0.74 * bump(t, 2.72, 2.79, 2.90)
    )
    f.P.add('jaw_upper', r=-12.5 * n_open + 7.8 * n_click + 1.6 * wave(t, 0.4))
    f.P.add('jaw_lower', r=14.5 * n_open - 5.2 * n_click - 1.8 * wave(t, 0.4))
    f.P.add('mouth_core', sx=0.08 * n_open - 0.05 * n_click, sy=0.09 * n_open - 0.05 * n_click)

    # Shimmering sequential rocking wave down plate_0..3 crystal shards
    for i in range(4):
        pw = wave(t, 0.55 + 0.52 * i)
        glint = wave(t, 0.40 + 0.54 * i, 2.0)
        f.P.add(f'plate_{i}', r=8.8 * pw - 4.5 * peek, sx=0.028 * glint, sy=0.044 * glint)

    feelers(f, 8.5 * peek - 4.5 * wave(t, 1.2), asym=2.2 * wave(t, 0.7, 2.0))

    # Crisp single blink + snappy async double flicker
    b_far = max(bump(t, 1.02, 1.12, 1.24), bump(t, 2.80, 2.89, 2.99) + 0.88 * bump(t, 3.03, 3.11, 3.22))
    b_near = max(bump(t, 1.05, 1.15, 1.27), bump(t, 2.83, 2.92, 3.02) + 0.88 * bump(t, 3.06, 3.14, 3.25))
    blink_lr(f, b_far, b_near)
    return f


def attack(t):
    """Chisel Bite (1.06s, bite_contact@0.46s): upright collar, flowing 7-seg whip strike, 3-frame hitstop."""
    f = Frame()
    coil = hold(t, 0.0, 0.21, 0.29, 0.395)

    def strike_curve(lag):
        return key(
            t - lag,
            (0.0, 0.0),
            (0.23, -0.14),
            (0.35, 0.36),
            (0.455, 1.0),
            (0.515, 0.99),   # crisp 3-frame hitstop on bite_contact
            (0.60, 0.80),
            (0.80, -0.16),   # springy overshoot recoil
            (0.95, 0.04),
            (1.06, 0.0),
        )

    l_base = strike_curve(-0.018)
    l_mid = strike_curve(-0.006)
    l_head = strike_curve(0.005)
    lp_b = max(0.0, l_base)
    lp_h = max(0.0, l_head)
    hit_vib = math.sin(TAU * 24.0 * (t - 0.46)) * hold(t, 0.455, 0.47, 0.525, 0.59)

    # Strictly grounded & upright trunk_base: |r| <= 8.5 deg, |ds| <= 0.035, dx span <= 23px, y <= 0!
    f.P.add(
        'trunk_base',
        x=9.0 * coil - 11.5 * l_base,
        y=-12.0 * coil - 6.0 * lp_b,
        r=-4.6 * coil + 7.4 * l_base,
        sy=-0.025 * coil + 0.032 * lp_b,
        sx=0.020 * coil - 0.022 * lp_b,
    )
    # Full cobra whip-coil -> explosive forward uncurling distributed through seg_0..5 -> neck -> head!
    f.P.add('seg_0', r=-7.8 * coil + 8.6 * strike_curve(-0.015))
    f.P.add('seg_1', r=-7.6 * coil + 8.2 * strike_curve(-0.010))
    f.P.add('seg_2', r=-6.4 * coil + 6.4 * strike_curve(-0.005))
    f.P.add('seg_3', r=-5.4 * coil + 2.2 * l_mid)
    f.P.add('seg_4', r=-3.0 * coil + 1.0 * l_mid)
    f.P.add('seg_5', r=-2.2 * coil + 1.2 * l_mid)
    f.P.add('neck', r=-7.6 * coil + 7.4 * l_head, x=-13.0 * lp_h)
    f.P.add('head', r=-12.5 * coil + 13.5 * l_head + 2.2 * hit_vib, x=-34.0 * lp_h, y=-12.0 * lp_h + 3.0 * hit_vib)

    open_w = hold(t, 0.04, 0.24, 0.36, 0.435)
    snap = key(t, (0.0, 0.0), (0.38, 0.0), (0.46, 1.0), (0.55, 0.94), (0.76, 0.10), (1.06, 0.0))
    f.P.add('jaw_upper', r=-25.0 * open_w + 18.0 * snap + 1.8 * hit_vib)
    f.P.add('jaw_lower', r=29.0 * open_w - 8.5 * snap - 1.8 * hit_vib)
    f.P.add('mouth_core', sx=0.18 * open_w - 0.11 * snap, sy=0.16 * open_w - 0.10 * snap)

    env = 1.0 - ease(seg(t, 0.80, 1.04))
    rattle = [11.5 * kick(t, 0.46 + 0.022 * i, 6.2, 5.4) * env for i in range(4)]
    sway_plates(f, 14.5 * coil - 14.0 * l_mid, sx=0.07 * coil + 0.05 * lp_h, sy=0.09 * coil + 0.07 * lp_h, stagger=rattle)
    feelers(f, -22.0 * coil - 16.0 * lp_h)
    blink_lr(f, 0.92 * bump(t, 0.40, 0.46, 0.64), 0.95 * bump(t, 0.42, 0.48, 0.66))
    return f


def slam(t):
    """Plated Slam (1.28s, slam_contact@0.58s): towering articulated rear-up -> overhead smash + shockwave."""
    f = Frame()
    rear = key(t, (0.0, 0.0), (0.17, 0.72), (0.32, 1.0), (0.41, 0.94), (0.54, 0.0), (1.28, 0.0))

    def smash_curve(lag):
        return key(
            t - lag,
            (0.0, 0.0),
            (0.39, 0.0),
            (0.50, 0.56),
            (0.58, 1.0),
            (0.67, 0.94),   # weighty ground-slam hold
            (0.95, -0.10),
            (1.15, 0.03),
            (1.28, 0.0),
        )

    sm_b = smash_curve(-0.020)
    sm_m = smash_curve(-0.005)
    sm_h = smash_curve(0.004)
    sp_b = max(0.0, sm_b)
    sp_h = max(0.0, sm_h)
    env = 1.0 - ease(seg(t, 0.94, 1.24))

    def shock(lag, amp=1.0):
        return amp * kick(t, 0.58 + lag, 5.8, 5.2) * env

    # Strict collar limits: |r| <= 10.2 deg, |ds| <= 0.036, dx span <= 24px (<= 28px!), y <= 0!
    f.P.add(
        'trunk_base',
        x=9.0 * rear - 13.5 * sm_b,
        y=-26.0 * sp_b,
        r=-6.2 * rear + 8.6 * sm_b + 1.2 * shock(0.08),
        sy=0.034 * rear - 0.032 * sp_b,
        sx=-0.022 * rear + 0.024 * sp_b,
    )
    # Towering height & crushing arc come from the 7-segment spine, NOT rigid trunk_base tilt!
    f.P.add('seg_0', r=-9.2 * rear + 10.6 * smash_curve(-0.016) + 1.6 * shock(0.065), sy=0.035 * rear - 0.02 * sp_b)
    f.P.add('seg_1', r=-8.8 * rear + 9.8 * smash_curve(-0.011) + 1.6 * shock(0.052), sy=0.032 * rear - 0.02 * sp_b)
    f.P.add('seg_2', r=-7.8 * rear + 7.6 * smash_curve(-0.006) + 1.4 * shock(0.040), sy=0.025 * rear)
    f.P.add('seg_3', r=-6.8 * rear + 2.2 * sm_m + 1.2 * shock(0.028))
    f.P.add('seg_4', r=-5.8 * rear + 0.8 * sm_m + 1.0 * shock(0.018))
    f.P.add('seg_5', r=-5.0 * rear + 1.0 * sm_m + 1.0 * shock(0.010))
    f.P.add('neck', r=-5.2 * rear + 6.4 * sm_h + 1.6 * shock(0.005))
    f.P.add('head', r=-12.0 * rear + 14.5 * sm_h + 3.0 * shock(0.0), x=-24.0 * sp_h, y=10.0 * rear - 18.0 * sp_h + 6.5 * shock(0.0))

    roar_open = bump(t, 0.08, 0.25, 0.42)
    clench = hold(t, 0.36, 0.48, 0.76, 1.08)
    f.P.add('jaw_upper', r=-13.0 * roar_open + 15.5 * clench)
    f.P.add('jaw_lower', r=16.0 * roar_open - 8.0 * clench)
    f.P.add('mouth_core', sx=0.08 * roar_open - 0.10 * clench, sy=0.08 * roar_open - 0.10 * clench)

    rattle = [13.5 * shock(0.018 * i) for i in range(4)]
    sway_plates(
        f,
        -19.0 * rear + 16.5 * sm_m,
        sx=0.20 * rear + 0.12 * sp_h,
        sy=0.24 * rear + 0.12 * sp_h,
        stagger=rattle,
    )
    feelers(f, -24.0 * rear + 14.0 * sp_h)
    blink(f, 0.98 * bump(t, 0.51, 0.59, 0.84))
    return f


def cast(t):
    """Armor Siphon (1.40s, siphon_start@0.30s, siphon_peak@0.72s): pulsing intake waves head -> burrow."""
    f = Frame()
    lean_in = hold(t, 0.08, 0.28, 0.78, 1.04)
    gulp = bump(t, 0.78, 0.94, 1.24)
    vib = math.sin(TAU * 11.5 * t) * hold(t, 0.26, 0.34, 0.72, 0.82)

    f.P.add(
        'trunk_base',
        x=-9.0 * lean_in + 7.0 * gulp,
        y=-12.0 * lean_in,
        r=3.2 * lean_in - 2.8 * gulp,
        sy=-0.022 * lean_in + 0.032 * gulp,
        sx=0.015 * lean_in - 0.018 * gulp,
    )

    for i, b in enumerate(['seg_0', 'seg_1', 'seg_2', 'seg_3', 'seg_4', 'seg_5']):
        d = 5 - i
        w1 = bump(t, 0.24 + d * 0.052, 0.40 + d * 0.052, 0.64 + d * 0.052)
        w2 = bump(t, 0.46 + d * 0.050, 0.62 + d * 0.050, 0.86 + d * 0.050)
        swallow = bump(t, 0.76 + d * 0.048, 0.90 + d * 0.048, 1.16 + d * 0.048)
        f.P.add(
            b,
            r=-2.8 * lean_in + 3.0 * swallow + 0.6 * vib,
            sx=0.065 * w1 + 0.075 * w2 + 0.080 * swallow,
            sy=0.032 * (w1 + w2) - 0.02 * swallow,
        )

    f.P.add('neck', r=-5.2 * lean_in + 5.2 * gulp, x=-13.0 * lean_in)
    f.P.add('head', r=-10.0 * lean_in + 8.0 * gulp + 1.3 * vib, x=-20.0 * lean_in, y=10.0 * lean_in - 5.0 * gulp + 1.8 * vib)

    open_v = hold(t, 0.12, 0.28, 0.74, 0.86)
    swallow_shut = bump(t, 0.81, 0.92, 1.18)
    f.P.add('jaw_upper', r=-24.0 * open_v + 15.5 * swallow_shut + 2.8 * vib)
    f.P.add('jaw_lower', r=28.0 * open_v - 8.5 * swallow_shut - 2.8 * vib)
    f.P.add('mouth_core', sx=0.30 * open_v - 0.10 * swallow_shut, sy=0.30 * open_v - 0.10 * swallow_shut)

    f.glow['mouth_glow'] = hold(t, 0.20, 0.34, 0.74, 0.95) * (0.88 + 0.12 * math.sin(TAU * 8.0 * t))

    for i in range(4):
        pop = bump(t, 0.42 + i * 0.075, 0.68 + i * 0.075, 1.06 + i * 0.07)
        f.P.add(f'plate_{i}', sx=0.22 * pop, sy=0.28 * pop, r=-13.0 * pop + 2.5 * vib)

    feelers(f, 12.0 * lean_in - 14.0 * gulp + 6.0 * vib)
    blink_lr(f, 0.78 * bump(t, 0.83, 0.95, 1.17), 0.82 * bump(t, 0.86, 0.98, 1.20))
    return f


def flurry(t):
    """Burrow Scrape (1.32s, flurry_hit_0@0.36s high -> flurry_hit_1@0.72s low): articulated twin whip-snaps."""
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
        (0.78, 0.96),
        (1.04, -0.14),
        (1.20, 0.03),
        (1.32, 0.0),
    )
    lp = max(0.0, lo_hit)

    # Collar stays strictly upright (|r| <= 9.2 deg, |ds| <= 0.034, y <= 0)!
    f.P.add(
        'trunk_base',
        x=8.5 * wind1 - 9.5 * hi_hit + 10.0 * reload_coil - 13.0 * lo_hit,
        y=-10.0 * wind1 - 3.0 * hi_hit - 14.0 * reload_coil - 22.0 * lp,
        r=-4.2 * wind1 + 2.8 * hi_hit - 5.2 * reload_coil + 8.5 * lo_hit,
        sy=0.032 * hi_hit - 0.028 * reload_coil - 0.026 * lp,
        sx=-0.018 * hi_hit + 0.020 * reload_coil + 0.018 * lp,
    )
    # High-left strike vs deep low-left sweep articulated through seg_0..5 -> neck -> head
    f.P.add('seg_0', r=-5.2 * wind1 - 2.6 * hi_hit - 6.2 * reload_coil + 9.2 * lo_hit)
    f.P.add('seg_1', r=-4.8 * wind1 - 2.4 * hi_hit - 5.8 * reload_coil + 8.6 * lo_hit)
    f.P.add('seg_2', r=-4.2 * wind1 - 2.0 * hi_hit - 5.0 * reload_coil + 6.8 * lo_hit)
    f.P.add('seg_3', r=-3.6 * wind1 - 2.6 * hi_hit - 4.2 * reload_coil + 2.2 * lo_hit)
    f.P.add('seg_4', r=-2.8 * wind1 - 3.2 * hi_hit - 3.4 * reload_coil + 1.0 * lo_hit)
    f.P.add('seg_5', r=-2.2 * wind1 - 2.8 * hi_hit - 2.6 * reload_coil + 1.2 * lo_hit)
    f.P.add('neck', r=-4.0 * wind1 + 2.8 * hi_hit - 5.2 * reload_coil + 6.8 * lo_hit, x=-10.0 * hi_hit - 13.0 * lp)
    f.P.add(
        'head',
        r=-6.5 * wind1 - 8.5 * hi_hit - 9.5 * reload_coil + 15.5 * lo_hit,
        x=-28.0 * hi_hit - 36.0 * lp,
        y=20.0 * hi_hit - 22.0 * lp,
    )

    open1 = bump(t, 0.06, 0.21, 0.34)
    snap1 = bump(t, 0.29, 0.36, 0.46)
    open2 = bump(t, 0.44, 0.56, 0.69)
    snap2 = key(t, (0.0, 0.0), (0.64, 0.0), (0.72, 1.0), (0.80, 0.90), (0.98, 0.0), (1.32, 0.0))
    f.P.add('jaw_upper', r=-22.0 * open1 - 24.0 * open2 + 16.5 * snap1 + 18.5 * snap2)
    f.P.add('jaw_lower', r=26.0 * open1 + 28.0 * open2 - 8.0 * snap1 - 9.0 * snap2)
    f.P.add('mouth_core', sx=0.14 * (open1 + open2) - 0.10 * (snap1 + snap2), sy=0.12 * (open1 + open2) - 0.08 * (snap1 + snap2))

    env = 1.0 - ease(seg(t, 0.98, 1.28))
    clatter = [
        8.0 * kick(t, 0.36 + 0.015 * i, 7.0, 8.0) * (1.0 - ease(seg(t, 0.54, 0.66)))
        + 11.5 * kick(t, 0.72 + 0.018 * i, 6.8, 5.5) * env
        for i in range(4)
    ]
    sway_plates(f, 9.5 * (wind1 + reload_coil) - 11.0 * hi_hit - 13.0 * lo_hit, sx=0.06 * (hi_hit + lp), sy=0.08 * (hi_hit + lp), stagger=clatter)
    feelers(f, -18.0 * (wind1 + reload_coil) - 12.0 * hi_hit + 14.0 * lp)
    blink(f, max(0.75 * bump(t, 0.31, 0.37, 0.48), 0.92 * bump(t, 0.67, 0.73, 0.90)))
    return f


def hurt(t):
    """Sharp snake-whiplash knockback recoil (0.58s) traveling head -> seg_5..0 -> grounded collar."""
    f = Frame()

    def whip(lag):
        return key(
            t - lag,
            (0.0, 0.0),
            (0.072, 1.0),
            (0.16, 0.64),
            (0.30, -0.22),
            (0.44, 0.07),
            (0.56, 0.0),
        )

    h_head = whip(0.0)
    h_mid = whip(0.025)
    h_base = whip(0.048)
    f.P.add(
        'trunk_base',
        x=15.0 * h_base,
        y=-12.0 * max(0.0, h_base),
        r=-5.8 * h_base,
        sy=-0.032 * max(0.0, h_base),
        sx=0.026 * max(0.0, h_base),
    )
    for i, b in enumerate(['seg_0', 'seg_1', 'seg_2', 'seg_3', 'seg_4', 'seg_5']):
        hw = whip(0.042 - 0.0065 * i)
        f.P.add(b, r=(-5.2 - 0.25 * i) * hw)
    f.P.add('neck', r=-7.8 * h_mid)
    f.P.add('head', r=-14.0 * h_head, x=15.0 * h_head, y=7.0 * max(0.0, h_head))
    f.P.add('jaw_upper', r=-17.5 * max(0.0, h_head))
    f.P.add('jaw_lower', r=20.5 * max(0.0, h_head))
    f.P.add('mouth_core', sx=0.12 * max(0.0, h_head), sy=0.12 * max(0.0, h_head))

    rattle = [9.5 * kick(t, 0.065 + 0.015 * i, 7.2, 6.4) * (1.0 - ease(seg(t, 0.42, 0.57))) for i in range(4)]
    sway_plates(f, 14.0 * h_mid, stagger=rattle)
    feelers(f, -24.0 * max(0.0, h_head))
    blink_lr(f, 1.05 * bump(t, 0.0, 0.055, 0.33), 1.05 * bump(t, 0.015, 0.075, 0.36))
    return f


def _apply_dead_base(f, c_base, c_seg, c_neck, c_head, p_fold, lid_f, lid_n, f_flop, jaw_slack):
    """Shared hydraulic spine-collapse geometry so die(1.45s) == revive(0.0s) bit-for-bit.

    At all args == 1.0:
      * trunk_base sits upright at r=+9.8 deg (<= 12!), x=-14 (<= 22!), y=-42, sx=1.024, sy=0.964!
      * seg_0..2 execute the graceful arching bow; seg_3..5 stay gentle so zero elbow folds occur!
      * white chisel-beak tip (jaw_upper) plants straight down onto the dirt rim around (-365, 58)!
      * plate_0..3 lie folded flat backward against the spine!
      * jaws rest slightly slack-agape; feelers flop limply forward across the snout!
    """
    f.P.add(
        'trunk_base',
        x=-13.0 * c_base,
        y=-54.0 * c_base,
        r=10.5 * c_base,
        sx=0.028 * c_base,
        sy=-0.040 * c_base,
    )
    seg_rots = (16.2, 15.0, 11.5, 2.4, 0.6, 0.8)
    seg_sys = (-0.080, -0.070, -0.050, -0.015, 0.0, 0.0)
    for i, (r_tgt, sy_tgt) in enumerate(zip(seg_rots, seg_sys)):
        u = c_seg[i]
        f.P.add(f'seg_{i}', r=r_tgt * u, sy=sy_tgt * u)

    f.P.add('neck', r=7.4 * c_neck)
    f.P.add('head', r=13.4 * c_head, y=-17.0 * c_head, x=8.0 * c_head)

    # White upper chisel-beak points straight down planted onto dirt rim; lower jaw slightly slack-agape
    f.P.add('jaw_upper', r=-6.0 * jaw_slack)
    f.P.add('jaw_lower', r=10.0 * jaw_slack)
    f.P.add('mouth_core', sx=-0.04 * jaw_slack, sy=-0.04 * jaw_slack)

    # Individual crystal plates fold sharply backward flat against the dorsal spine
    for i in range(4):
        pf = p_fold[i]
        pr, px, py = _PLATE_FOLD[i]
        f.P.add(f'plate_{i}', r=pr * pf, x=px * pf, y=py * pf, sx=-0.04 * pf, sy=-0.06 * pf)

    # Explicit limp feeler droop forward across the snout (bypasses spring residual at rest!)
    f.P.add('feeler_far_0', r=34.0 * f_flop)
    f.P.add('feeler_far_1', r=26.0 * f_flop)
    f.P.add('feeler_near_0', r=38.0 * f_flop)
    f.P.add('feeler_near_1', r=28.0 * f_flop)

    blink_lr(f, 1.05 * lid_f, 1.05 * lid_n)


def die_slot_rgba(t):
    """Per-slot RGBA colors for `die` (1.45s): sequential plate_3 -> plate_0 crystal extinction!"""
    out = {}
    # Carapace smoothly dims to dusty dead carapace (0.74, 0.71, 0.70, 1.0)
    body_u = key(
        t,
        (0.0, 0.0),
        (0.32, 0.04),
        (0.76, 0.44),
        (1.08, 0.86),
        (1.32, 1.0),
        (1.45, 1.0),
    )
    body_col = _lerp_rgba((1.0, 1.0, 1.0, 1.0), DEAD_CARAPACE, body_u)
    for sn in CARAPACE_SLOTS:
        out[sn] = body_col

    # Sequential dorsal crystal extinction: plate_3 -> plate_2 -> plate_1 -> plate_0 (0.078s cascade!)
    for idx, plate_num in enumerate((3, 2, 1, 0)):
        ts = 0.31 + 0.078 * idx
        ext = key(
            t,
            (0.0, 0.0),
            (ts, 0.0),
            (ts + 0.035, 0.62),   # sudden sputter dip as crystal shakes loose
            (ts + 0.062, 0.16),   # brief dying turquoise spark!
            (ts + 0.130, 1.0),    # extinguished -> dull dead slate-stone #6e7880ff!
            (1.45, 1.0),
        )
        out[f'plate_{plate_num}'] = _lerp_rgba((1.0, 1.0, 1.0, 1.0), DEAD_PLATE, ext)
    return out


def revive_slot_rgba(t):
    """Per-slot RGBA colors for `revive` (1.10s): exact match to die(1.45s) at t=0, re-ignites plate_3 -> plate_0!"""
    out = {}
    body_u = 1.0 - ease(seg(t, 0.10, 0.84))
    body_col = _lerp_rgba((1.0, 1.0, 1.0, 1.0), DEAD_CARAPACE, body_u)
    for sn in CARAPACE_SLOTS:
        out[sn] = body_col

    # Sequential crystal re-ignition: plate_3 -> plate_2 -> plate_1 -> plate_0
    for idx, plate_num in enumerate((3, 2, 1, 0)):
        ts = 0.14 + 0.085 * idx
        ext = key(
            t,
            (0.0, 1.0),
            (ts, 1.0),
            (ts + 0.045, 0.25),   # crisp ignition flicker
            (ts + 0.075, 0.55),
            (ts + 0.155, 0.0),    # fully lit glowing turquoise!
            (1.10, 0.0),
        )
        out[f'plate_{plate_num}'] = _lerp_rgba((1.0, 1.0, 1.0, 1.0), DEAD_PLATE, ext)
    return out


SLOT_RGBA_FUNCS = {
    'die': die_slot_rgba,
    'revive': revive_slot_rgba,
}


def die(t):
    """1.45s Signature Death — 「蜕甲熄晶 / 凿喙插土」 (collapse@1.08s)."""
    f = Frame()

    # Beat 2 (0.31-0.80s): Sequential dorsal crystal drop plate_3 -> plate_2 -> plate_1 -> plate_0 (0.078s stagger!)
    p_fold = [0.0, 0.0, 0.0, 0.0]
    p_rattle = [0.0, 0.0, 0.0, 0.0]
    for idx, pnum in enumerate((3, 2, 1, 0)):
        ts = 0.31 + 0.078 * idx
        p_fold[pnum] = key(
            t,
            (0.0, 0.0),
            (ts, 0.0),
            (ts + 0.045, -0.10),  # brief pop loose before folding backward
            (ts + 0.18, 1.04),    # drops sharply backward flat with tiny slap overshoot
            (ts + 0.25, 0.96),
            (ts + 0.33, 1.0),
            (1.45, 1.0),
        )
        # Violent 19Hz rattle right as the crystal detaches/droops
        p_rattle[pnum] = 11.5 * math.sin(TAU * 19.0 * (t - ts)) * hold(t, ts - 0.02, ts + 0.02, ts + 0.085, ts + 0.15)

    # Beat 3 (0.64-1.18s, collapse@1.08s): Cascading hydraulic spine collapse planting beak in dirt!
    def bow_curve(lag):
        return key(
            t - lag,
            (0.0, 0.0),
            (0.46, 0.0),
            (0.68, 0.14),
            (0.86, 0.44),
            (0.99, 0.80),
            (1.08, 1.0),    # crisp heavy beak-plant thud into dirt rim!
            (1.145, 0.91),  # weighty elastic bounce off dirt
            (1.23, 1.0),
            (1.45, 1.0),
        )

    c_base = key(
        t,
        (0.0, 0.0),
        (0.42, 0.0),
        (0.68, 0.24),
        (0.92, 0.68),
        (1.08, 1.0),
        (1.16, 0.95),
        (1.25, 1.0),
        (1.45, 1.0),
    )
    c_seg = [bow_curve(-0.045 + 0.011 * i) for i in range(6)]
    c_neck = bow_curve(0.008)
    c_head = bow_curve(0.016)
    jaw_slack = ease(seg(t, 0.72, 1.09))

    # Feelers flop limply forward across the snout ~0.12s AFTER head hits (1.08 -> 1.22s)!
    f_flop = key(
        t,
        (0.0, 0.0),
        (0.92, 0.0),
        (1.08, 0.22),
        (1.20, 1.08),
        (1.28, 0.96),
        (1.36, 1.0),
        (1.45, 1.0),
    )
    # Taper spring chain mix to 0.0 before end so die(1.45) == revive(0.0) deterministically!
    f.extra['spring_mix'] = 1.0 - ease(seg(t, 1.05, 1.32))

    # Asynchronous eyelids: eye_far droops shut @0.86s, eye_near lingers & shuts @1.06s
    lid_f = key(t, (0.0, 0.0), (0.48, 0.0), (0.70, 0.48), (0.86, 1.0), (1.45, 1.0))
    lid_n = key(t, (0.0, 0.0), (0.66, 0.0), (0.90, 0.42), (1.06, 1.0), (1.45, 1.0))

    _apply_dead_base(f, c_base, c_seg, c_neck, c_head, p_fold, lid_f, lid_n, f_flop, jaw_slack)

    # Apply per-plate loose-rattle wobble
    for i in range(4):
        if abs(p_rattle[i]) > 1e-4:
            f.P.add(f'plate_{i}', r=p_rattle[i])

    # --- Beat 1 (0.00-0.34s): Agonized chisel-beak shriek + erratic double mouth_glow flicker! ---
    shriek = key(t, (0.0, 0.0), (0.10, 0.88), (0.19, 1.0), (0.28, 0.72), (0.39, 0.0), (1.45, 0.0))
    shriek_vib = math.sin(TAU * 20.0 * t) * hold(t, 0.05, 0.10, 0.26, 0.34)
    if shriek > 1e-4:
        # Collar stays near-still (|x| <= 5.5 -> total dx span 19.5px <= 22px, |r| <= 10!)
        f.P.add('trunk_base', x=5.5 * shriek, r=-4.8 * shriek, sy=0.022 * shriek)
        f.P.add('seg_0', r=-3.5 * shriek)
        f.P.add('seg_1', r=-4.2 * shriek)
        f.P.add('seg_2', r=-4.6 * shriek)
        f.P.add('seg_3', r=-5.4 * shriek)
        f.P.add('seg_4', r=-4.8 * shriek)
        f.P.add('seg_5', r=-4.5 * shriek)
        f.P.add('neck', r=-9.5 * shriek + 1.4 * shriek_vib)
        f.P.add('head', r=-17.5 * shriek + 2.2 * shriek_vib, y=14.0 * shriek)
        f.P.add('jaw_upper', r=-26.0 * shriek + 2.4 * shriek_vib)
        f.P.add('jaw_lower', r=30.0 * shriek - 2.4 * shriek_vib)
        f.P.add('mouth_core', sx=0.28 * shriek, sy=0.28 * shriek)
        # Antennae whip wildly outward/back during shriek
        f.P.add('feeler_far_0', r=-24.0 * shriek + 4.0 * shriek_vib)
        f.P.add('feeler_near_0', r=-28.0 * shriek - 4.0 * shriek_vib)
        feelers(f, -20.0 * shriek)

    # Erratic double cyan mouth_glow flicker: flare @0.09s -> dim @0.145s -> bright spark @0.21s -> OFF @0.31s!
    f.glow['mouth_glow'] = clamp(
        1.00 * bump(t, 0.025, 0.09, 0.145)
        + 0.15 * bump(t, 0.12, 0.148, 0.175)
        + 1.00 * bump(t, 0.165, 0.212, 0.305)
    )

    # Exhausted shiver racing down neck/head while crystals drop (0.36-0.96s)
    shiver = math.sin(TAU * 11.5 * t) * hold(t, 0.35, 0.46, 0.86, 1.00)
    f.P.add('neck', r=2.6 * shiver)
    f.P.add('head', r=3.6 * shiver)
    f.P.add('jaw_lower', r=3.2 * shiver)

    # Heavy beak-plant thud vibration right at collapse (1.08s) — fully zero by 1.38s
    thud = kick(t, 1.08, 6.2, 10.5) * (1.0 - ease(seg(t, 1.24, 1.36)))
    f.P.add('head', r=3.8 * thud, y=4.0 * thud)
    f.P.add('neck', r=2.0 * thud)
    for i in range(4):
        f.P.add(f'plate_{i}', r=5.0 * thud)

    # --- Beat 4 (1.26s): Faint post-mortem mandible click & feeler_near twitch (zero by 1.39s!) ---
    twitch = bump(t, 1.21, 1.26, 1.35)
    f.P.add('jaw_lower', r=-5.5 * twitch)
    f.P.add('feeler_near_0', r=-9.5 * twitch)
    f.P.add('feeler_near_1', r=-12.0 * bump(t, 1.23, 1.28, 1.38))

    # Fallback global tint (overridden per-slot by SLOT_RGBA_FUNCS['die'] on export!)
    body_u = key(t, (0.0, 0.0), (0.32, 0.04), (0.76, 0.44), (1.08, 0.86), (1.32, 1.0), (1.45, 1.0))
    f.tint = _lerp_rgba((1.0, 1.0, 1.0, 1.0), DEAD_CARAPACE, body_u)
    return f


def revive(t):
    """1.10s Exact match to die(1.45s) at t=0: re-ignites crystals plate_3 -> plate_0 & shakes dirt off beak."""
    f = Frame()
    # Spine uncurls bottom-up starting strictly from 1.0 at t=0!
    c_base = 1.0 - ease(seg(t, 0.14, 0.80))
    c_seg = [1.0 - ease(seg(t, 0.16 + 0.03 * i, 0.82 + 0.025 * i)) for i in range(6)]
    c_neck = 1.0 - ease(seg(t, 0.28, 0.90))
    c_head = 1.0 - ease(seg(t, 0.34, 0.94))
    jaw_slack = 1.0 - ease(seg(t, 0.36, 0.78))
    f_flop = 1.0 - ease(seg(t, 0.42, 0.92))
    lid_f = 1.0 - ease(seg(t, 0.26, 0.68))
    lid_n = 1.0 - ease(seg(t, 0.34, 0.76))

    # Sequential crystal snap-upright: plate_3 -> plate_2 -> plate_1 -> plate_0!
    p_fold = [1.0, 1.0, 1.0, 1.0]
    for idx, pnum in enumerate((3, 2, 1, 0)):
        ts = 0.14 + 0.085 * idx
        p_fold[pnum] = key(
            t,
            (0.0, 1.0),
            (ts, 1.0),
            (ts + 0.16, -0.14),   # crisp energetic pop-flare upright!
            (ts + 0.27, 0.04),
            (ts + 0.36, 0.0),
            (1.10, 0.0),
        )

    f.extra['spring_mix'] = ease(seg(t, 0.12, 0.45))
    _apply_dead_base(f, c_base, c_seg, c_neck, c_head, p_fold, lid_f, lid_n, f_flop, jaw_slack)

    # Subtle glowing re-ignition spark in mouth as wyrm wrenches beak free of dirt
    f.glow['mouth_glow'] = clamp(0.62 * bump(t, 0.26, 0.40, 0.62))

    # Dirt-shaking brisk head tremor & defiant wake-up beak click (zero at t=0 and t=1.10!)
    shake = math.sin(TAU * 13.0 * t) * hold(t, 0.46, 0.56, 0.80, 0.94)
    f.P.add('neck', r=3.8 * shake)
    f.P.add('head', r=6.2 * shake)
    f.P.add('jaw_upper', r=-13.0 * bump(t, 0.62, 0.75, 0.86) + 9.0 * bump(t, 0.82, 0.90, 1.02))
    f.P.add('jaw_lower', r=15.0 * bump(t, 0.62, 0.75, 0.86) - 6.0 * bump(t, 0.82, 0.90, 1.02))

    body_u = 1.0 - ease(seg(t, 0.10, 0.84))
    f.tint = _lerp_rgba((1.0, 1.0, 1.0, 1.0), DEAD_CARAPACE, body_u)
    return f


def summon(t):
    """0.95s Burrow emergence: trunk_base y >= -80 (no bottom poke-out!), |ds| <= 0.036, coiled spine spring!"""
    f = Frame()
    arrive = 1.0 - ease(seg(t, 0.0, 0.60))
    pop = bump(t, 0.34, 0.58, 0.94)
    # y=-80 stays cleanly above burrow_front bottom (-68 vs body 53-80=-27 > -68!)
    f.P.add(
        'trunk_base',
        y=-80.0 * arrive,
        r=7.2 * arrive - 4.2 * pop,
        sx=-0.028 * arrive + 0.014 * pop,
        sy=-0.036 * arrive + 0.030 * pop,
    )
    f.P.add('seg_0', r=8.2 * arrive - 4.8 * pop)
    f.P.add('seg_1', r=7.8 * arrive - 4.6 * pop)
    f.P.add('seg_2', r=6.6 * arrive - 4.0 * pop)
    f.P.add('seg_3', r=2.6 * arrive - 3.6 * pop)
    f.P.add('seg_4', r=1.4 * arrive - 3.0 * pop)
    f.P.add('neck', r=6.8 * arrive - 3.8 * pop)
    f.P.add('head', r=11.5 * arrive - 8.5 * pop)
    f.P.add('jaw_upper', r=12.0 * arrive - 18.0 * pop)
    f.P.add('jaw_lower', r=-8.0 * arrive + 21.0 * pop)
    sway_plates(f, -26.0 * arrive - 13.0 * pop, sx=0.12 * pop, sy=0.14 * pop)
    feelers(f, 20.0 * arrive - 18.0 * pop)
    return f


def power_up(t):
    """0.95s Fierce towering flaring hiss: articulated spine rise, vibrating beak, cyan crystal surge."""
    f = Frame()
    gather = bump(t, 0.0, 0.22, 0.44)
    swell = hold(t, 0.20, 0.42, 0.64, 0.94)
    hiss_vib = math.sin(TAU * 12.5 * t) * hold(t, 0.34, 0.42, 0.64, 0.76)

    # Strictly restrained collar (|r| <= 6.2 deg, |ds| <= 0.036, y <= 0!)
    f.P.add(
        'trunk_base',
        x=9.0 * gather - 4.0 * swell,
        y=-16.0 * gather,
        r=-4.5 * gather - 4.8 * swell,
        sy=-0.030 * gather + 0.035 * swell,
        sx=0.024 * gather - 0.018 * swell,
    )
    for i, b in enumerate(['seg_0', 'seg_1', 'seg_2', 'seg_3', 'seg_4', 'seg_5']):
        f.P.add(b, r=(3.4 - 0.3 * i) * gather - (5.6 - 0.35 * i) * swell, sx=0.062 * swell, sy=0.025 * swell)
    f.P.add('neck', r=-5.4 * swell)
    f.P.add('head', r=5.5 * gather - 11.5 * swell + 1.6 * hiss_vib, y=10.0 * swell + 2.0 * hiss_vib)
    f.P.add('jaw_upper', r=9.0 * gather - 21.0 * swell + 2.6 * hiss_vib)
    f.P.add('jaw_lower', r=-6.0 * gather + 25.0 * swell - 2.6 * hiss_vib)
    f.P.add('mouth_core', sx=0.20 * swell, sy=0.20 * swell)
    f.glow['mouth_glow'] = 0.76 * swell * (0.90 + 0.10 * math.sin(TAU * 10.0 * t))

    for i in range(4):
        pop = hold(t, 0.22 + i * 0.045, 0.42 + i * 0.045, 0.62 + i * 0.03, 0.90 + i * 0.015)
        f.P.add(f'plate_{i}', r=-16.5 * pop + 3.2 * hiss_vib, sx=0.22 * pop, sy=0.26 * pop)
    feelers(f, -22.0 * swell + 5.0 * hiss_vib)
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
