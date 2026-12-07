"""V3 Master-Craft Spine 4.2 animations for Cave Maw (洞穴巨口 / 礼貌之口).

Breaks vertical piston symmetry across EVERY clip: independent left (`back_0..2`,
`cheek_left`) vs right (`back_3..5`, `cheek_right`) stone-shelf articulation driven by
`jaw_lr()`, diagonal rock-molar grinding crunches, crooked brow cocking, wet rolling
left-right tongue choreography, and signature two-stage asymmetric cave-in death
(choking tongue lash -> LEFT stone shelf collapses FIRST -> RIGHT shelf breaks & slams
shut at `mouth_closes@1.30s` -> cold ash-grey stone settle).

`root` stays 100% static/pinned at (0, 0). All non-lid bone scales stay >= 0.78.
"""
import math
from rigutil import Frame, TAU, key, hold, bump, seg, ease, kick, clamp

ANIMS = {
    'idle_loop': (6.0, True),
    'attack': (1.35, False),
    'cast': (1.6, False),
    'devour': (2.1, False),
    'press': (1.5, False),
    'empty': (1.15, False),
    'power_up': (1.4, False),
    'hurt': (0.6, False),
    'die': (1.9, False),
    'revive': (1.7, False),
    'summon': (1.6, False),
}

EVENTS = {
    'attack': [('bite_hit', 0.48)],
    'cast': [('offer_debris', 0.54), ('offer_debris', 0.74)],
    'devour': [('inhale', 0.50), ('meal_settles', 1.4)],
    'press': [('press_hit', 0.44), ('press_hit', 0.80)],
    'die': [('mouth_closes', 1.30)],
}

# Smooth arch envelope across back_0..5 / front_0..5 (highest across center, safe at side corners).
_ARCH = [math.sin(math.pi * (i + 0.5) / 6.0) for i in range(6)]
# Smooth left-to-right shelf blend weights (0=pure left, 1=pure right) across indices 0..5.
_SIDE_R = [0.0, 0.14, 0.36, 0.64, 0.86, 1.0]
_SIDE_L = [1.0 - w for w in _SIDE_R]


def wave(t, period=6.0, phase=0.0):
    return math.sin(TAU * t / period - phase) - math.sin(-phase)


def tongue(f, **params):
    """Set 9-bone tongue curve parameters, strictly preserving sy >= 0.78."""
    if 'fold' in params:
        # In rigdef.post(): volume = (1 + 0.025*bulk - 0.12*reach/734*u) * (1 - 0.55*fold).
        # Keeping fold <= 0.36 ensures sy >= 0.80 even under moderate extension.
        params['fold'] = clamp(params['fold'], 0.0, 0.36)
    f.extra['tongue'] = params


def add_tongue(f, **delta):
    cur = dict(f.extra.get('tongue', {}))
    for k, v in delta.items():
        if k == 'phase':
            cur[k] = v
        else:
            cur[k] = cur.get(k, 0.0) + v
    tongue(f, **cur)


def jaw_lr(
    f,
    open_l=0.0,
    open_r=0.0,
    close_l=0.0,
    close_r=0.0,
    lean=0.0,
    flare_l=0.0,
    flare_r=0.0,
    grind_x=0.0,
    tilt_extra=0.0,
):
    """Asymmetric rock-shelf jaw articulation keeping lower contour grounded on root (y=0).

    Positive `back_base` rotation is CCW in Spine -> lowers LEFT shelf (back_0..2) and
    lifts RIGHT shelf (back_3..5). Negative rotation curls LEFT fang corner HIGHER!
    """
    om = 0.5 * (open_l + open_r)
    cm = 0.5 * (close_l + close_r)
    # Positive asym => LEFT more closed / RIGHT more open => +r (CCW) tilts left down!
    asym = (close_l - close_r) + (open_r - open_l)

    bb_y = 58.0 * om - 70.0 * cm
    fb_y = -9.0 * om + 30.0 * cm
    bb_r = 4.2 * asym + 1.4 * lean + tilt_extra
    fb_r = -0.8 * asym + 0.35 * lean

    f.P.add('back_base', x=-10.0 * lean + grind_x, y=bb_y, r=bb_r)
    f.P.add('front_base', x=-3.0 * lean - 0.45 * grind_x, y=fb_y, r=fb_r)

    # Counter-stretch occluded interior throat on deep closure so cavity's sharp
    # midline weight transition never inverts triangles even under steep shelf tilt!
    c_peak = max(close_l, close_r)
    th_sy = 0.07 * om + 0.22 * max(0.0, cm - 0.10) + 0.10 * max(0.0, c_peak - cm)
    th_y = 8.0 * om + 0.34 * (bb_y + fb_y) * (1.0 if cm > 0.0 else 0.0)
    f.P.add('throat', sy=th_sy, y=th_y, r=1.8 * asym)
    f.P.add('throat_up', y=13.0 * om + 6.0 * max(0.0, c_peak - 0.8), x=0.35 * grind_x)
    f.P.add('throat_low', y=-4.0 * om)

    # Independent left / right cheeks & folds (restrain vertical drop near pinned floor corners)
    cl_out = 17.0 * open_l - 6.0 * close_l + 9.5 * flare_l
    cr_out = 17.0 * open_r - 6.0 * close_r + 9.5 * flare_r
    f.P.add('cheek_left', x=-cl_out + 0.18 * grind_x, y=8.5 * open_l - 5.5 * close_l)
    f.P.add('cheek_right', x=cr_out + 0.18 * grind_x, y=8.5 * open_r - 4.0 * close_r)
    f.P.add('cheek_left_fold', r=-4.2 * open_l + 3.2 * close_l - 1.8 * flare_l)
    f.P.add('cheek_right_fold', r=3.8 * open_r - 2.4 * close_r + 1.6 * flare_r)

    # Independent stone armor plates ride each shelf with distinct inertia (no downward pinch on outer right rim)
    f.P.add('plate_back', y=7.0 * open_l - 5.5 * close_l, r=2.0 * asym + 0.9 * lean)
    f.P.add('plate_left', r=-3.0 * open_l + 2.0 * close_l)
    f.P.add('plate_right', r=2.8 * open_r - 1.4 * close_r)
    f.P.add('plate_front', y=-2.0 * om + 3.8 * cm, r=-1.4 * asym)

    # Per-segment upper & lower lip offsets split cleanly across left vs right rock shelves
    for i, a in enumerate(_ARCH):
        wl = _SIDE_L[i]
        wr = _SIDE_R[i]
        oi = wl * open_l + wr * open_r
        ci = wl * close_l + wr * close_r
        span = i - 2.5
        # Extra differential drop/lift weighted by arch center `a` so narrow side hinges (0 & 5) never invert!
        shelf_y = (30.0 * a) * (oi - om) + (-38.0 * a) * (ci - cm)
        # Compensate downward swing of outer hinge i=5 when back_base tilts CW (bb_r < 0)
        hinge_relief = 58.0 * max(0.0, -bb_r / 7.0) if i == 5 else (16.0 * max(0.0, -bb_r / 7.0) if i == 4 else 0.0)
        by = (22.0 * a) * oi + (-25.0 * a + 26.0 * (1.0 - a)) * ci + shelf_y + hinge_relief
        fy = (-4.0 * a) * oi + (13.0 * a - 10.0 * (1.0 - a)) * ci
        f.P.add(f'back_{i}', y=by, r=span * (0.55 * oi - 0.22 * ci) + 0.7 * a * (ci - cm))
        f.P.add(f'front_{i}', y=fy, r=-span * (0.20 * ci))


def lip_wave(f, t, start, peak, end, amount=1.0, reverse=False, lag_step=0.028):
    for i in range(6):
        lag = (5 - i if reverse else i) * lag_step
        v = bump(t, start + lag, peak + lag, end + lag) * amount
        a = _ARCH[i]
        f.P.add(f'back_{i}', y=-8.0 * (0.45 + 0.55 * a) * v)
        f.P.add(f'front_{i}', y=8.5 * (0.45 + 0.55 * a) * v)


def settle(f, t, start, end, gain=1.0, freq=3.8, damp=7.2, side_bias=0.0):
    env = 1.0 - ease(seg(t, end - 0.16, end))
    v_l = kick(t, start + max(0.0, side_bias), freq, damp) * env * gain
    v_r = kick(t, start + max(0.0, -side_bias), freq * 1.07, damp) * env * gain
    f.P.add('cheek_left_fold', r=3.6 * v_l)
    f.P.add('cheek_right_fold', r=-3.2 * v_r)
    f.P.add('plate_front', r=-2.6 * v_l + 2.4 * v_r, y=2.6 * 0.5 * (v_l + v_r))
    f.P.add('plate_right', r=2.9 * v_r)
    f.P.add('plate_left', r=-2.6 * v_l)
    f.P.add('plate_back', y=3.2 * v_l)
    for i, a in enumerate(_ARCH):
        vi = _SIDE_L[i] * v_l + _SIDE_R[i] * v_r
        f.P.add(f'back_{i}', y=3.8 * a * vi)


def blink(f, t, start, amount=1.0, delay=0.032):
    for name, lag in [('eye_far', 0.0), ('eye_near', delay)]:
        close = key(
            t,
            (0.0, 0.0),
            (start + lag, 0.0),
            (start + 0.048 + lag, 1.0),
            (start + 0.105 + lag, 0.98),
            (start + 0.235 + lag, 0.0),
        )
        f.P.add(name + '_lid', sy=-0.95 * close * amount)


def eyes_look(f, amt, dx_near=-1.0, dy_near=0.0, dx_far=None, dy_far=None, wide_near=0.0, wide_far=None):
    if dx_far is None:
        dx_far = dx_near
    if dy_far is None:
        dy_far = dy_near
    if wide_far is None:
        wide_far = 0.85 * wide_near
    f.P.add('eye_near', x=8.5 * dx_near * amt, y=3.8 * dy_near * amt, sy=wide_near * amt)
    f.P.add('eye_far', x=6.8 * dx_far * amt, y=3.0 * dy_far * amt, sy=wide_far * amt)


def idle(t):
    """6.00s sleepy asymmetric cavern breathing: out-of-phase L/R stone lips, cocked brows, darting eyes, rolling tongue."""
    f = Frame()
    # Left stone shelf (back_0..2) leads breath inhale; right shelf (back_3..5) lags by ~0.85s!
    br_l = 0.28 * wave(t, 6.0, 0.0) + 0.15 * wave(t, 3.0, 0.15)
    br_r = 0.25 * wave(t, 6.0, 0.88) + 0.13 * wave(t, 3.0, 1.05)
    smirk_l = 0.22 * bump(t, 0.70, 1.68, 2.85)   # left fang lip curls up curiously
    smirk_r = 0.18 * bump(t, 3.25, 4.30, 5.45)   # right eye-ridge rises lazily

    open_l = max(0.0, br_l) + smirk_l
    open_r = max(0.0, br_r) + smirk_r
    close_l = max(0.0, -br_l) * 0.70
    close_r = max(0.0, -br_r) * 0.70

    jaw_lr(
        f,
        open_l=open_l,
        open_r=open_r,
        close_l=close_l,
        close_r=close_r,
        lean=0.35 * wave(t, 6.0, 0.45) - 0.25 * smirk_l + 0.22 * smirk_r,
        flare_l=0.22 * smirk_l + 0.14 * max(0.0, br_l),
        flare_r=0.20 * smirk_r + 0.14 * max(0.0, br_r),
        grind_x=5.5 * wave(t, 6.0, 1.4),
        tilt_extra=-1.2 * smirk_l + 1.1 * smirk_r,
    )

    # Fine phase-staggered settling ripple along stone lips (zero at t=0 and t=6)
    for i, a in enumerate(_ARCH):
        f.P.add(f'back_{i}', y=6.5 * a * wave(t, 6.0, i * 0.42) + 3.5 * a * wave(t, 3.0, i * 0.48))
        f.P.add(f'front_{i}', y=-2.5 * a * wave(t, 6.0, 0.55 + i * 0.36) + 2.5 * a * wave(t, 3.0, 0.85 + i * 0.40))

    # Wet rolling panting tongue shifting left-out then right-tucked (strictly periodic 0 at t=0,6)
    lick_left = bump(t, 0.62, 1.62, 2.82)
    tuck_right = bump(t, 3.18, 4.38, 5.62)
    pant = wave(t, 1.5, 0.50)
    sway = wave(t, 6.0, 0.30)
    tongue(
        f,
        reach=16.0 * sway + 62.0 * lick_left - 44.0 * tuck_right + 9.0 * pant,
        lift=12.0 * sway + 34.0 * lick_left - 20.0 * tuck_right + 7.5 * pant,
        curl=16.0 * sway + 48.0 * lick_left - 22.0 * tuck_right + 9.0 * pant,
        ripple=12.0 + 11.0 * lick_left + 5.0 * tuck_right,
        phase=TAU * t / 1.5,
        bulk=0.75 * wave(t, 3.0, 0.35) + 0.95 * tuck_right,
    )

    # Mischievous rock-brow cocking + independently darting eyes
    cock_a = bump(t, 0.65, 1.50, 2.48)
    cock_b = bump(t, 2.72, 3.78, 5.18)
    dart = bump(t, 3.10, 3.65, 4.18)
    f.P.add('brow_near', r=4.6 * cock_a - 7.4 * cock_b, y=-3.2 * cock_a + 12.5 * cock_b)
    f.P.add('brow_far', r=-5.4 * cock_a + 5.2 * cock_b, y=9.5 * cock_a - 2.5 * cock_b)
    eyes_look(f, cock_a, dx_near=0.55, dy_near=0.25, dx_far=-0.25, dy_far=0.55, wide_near=0.04, wide_far=0.09)
    eyes_look(f, cock_b, dx_near=-1.15, dy_near=0.50, dx_far=-0.85, dy_far=0.20, wide_near=0.09, wide_far=0.04)
    eyes_look(f, dart, dx_near=-0.45, dy_near=-0.40, dx_far=0.55, dy_far=0.35)

    # Single sleepy blink + asymmetric double blink
    blink(f, t, 1.44, 1.0, delay=0.036)
    blink(f, t, 4.22, 0.98, delay=0.052)
    blink(f, t, 4.60, 0.90, delay=0.032)
    return f


def attack(t):
    """Snarling crooked anticipation (LEFT jaw corner curled high exposing fangs) -> brutal diagonal left->right crunch @0.48s."""
    f = Frame()
    # Crooked snarl windup: left corner curls much higher than right!
    wind_l = hold(t, 0.0, 0.19, 0.29, 0.40)
    wind_r = hold(t, 0.04, 0.24, 0.32, 0.44)

    # Diagonal crunch: LEFT slams closed slightly BEFORE RIGHT across bite_hit (0.48s)
    hit_l = key(
        t,
        (0.0, 0.0),
        (0.30, 0.0),
        (0.39, 0.56),
        (0.455, 1.0),
        (0.525, 0.99),   # 3-4 frame rock-molar hitstop
        (0.74, -0.24),   # crooked rebound parting
        (1.04, 0.09),
        (1.35, 0.0),
    )
    hit_r = key(
        t,
        (0.0, 0.0),
        (0.34, 0.0),
        (0.425, 0.48),
        (0.495, 1.0),
        (0.56, 0.97),
        (0.79, -0.18),
        (1.09, 0.06),
        (1.35, 0.0),
    )
    hl = max(0.0, hit_l)
    hr = max(0.0, hit_r)
    h_avg = 0.5 * (hl + hr)

    # Lateral rock-molar grinding sweep across impact hold (0.45..0.58s)
    grind = -14.0 * wind_l + 22.0 * bump(t, 0.41, 0.48, 0.57) - 12.0 * bump(t, 0.51, 0.58, 0.72)
    smack = bump(t, 0.78, 0.97, 1.25)

    jaw_lr(
        f,
        open_l=1.18 * wind_l + 0.22 * max(0.0, -hit_l),
        open_r=0.68 * wind_r + 0.14 * max(0.0, -hit_r),
        close_l=1.22 * hl,
        close_r=1.14 * hr,
        lean=-1.15 * wind_l + 1.20 * h_avg,
        flare_l=0.72 * wind_l + 0.42 * bump(t, 0.44, 0.49, 0.60),
        flare_r=0.36 * wind_r + 0.34 * bump(t, 0.48, 0.53, 0.64),
        grind_x=grind,
        tilt_extra=-2.6 * wind_l + 2.8 * (hl - hr),
    )

    # Seismic cheek & plate tremor right across the 3-frame hitstop
    trem = math.sin(TAU * 23.0 * (t - 0.47)) * hold(t, 0.455, 0.475, 0.555, 0.66)
    f.P.add('back_base', y=5.5 * trem, r=1.15 * trem)
    f.P.add('back_0', x=-12.0 * hl, y=14.0 * wind_l + 3.5 * trem)
    f.P.add('back_1', y=10.0 * wind_l - 2.5 * trem)
    f.P.add('front_0', x=-9.0 * hl)
    f.P.add('cheek_left_fold', r=4.8 * hl + 3.6 * trem)
    f.P.add('cheek_right_fold', r=-4.0 * hr - 3.2 * trem)
    f.P.add('plate_left', r=3.8 * hl + 3.0 * trem)
    f.P.add('plate_right', r=-3.4 * hr - 3.2 * trem)
    f.P.add('plate_front', y=5.5 * h_avg + 3.8 * trem, r=-2.8 * hl + 2.5 * hr)

    # Fierce snarling crooked brows
    f.P.add('brow_near', r=-6.5 * wind_r + 5.2 * hr, y=-6.0 * wind_r - 9.0 * hr)
    f.P.add('brow_far', r=5.8 * wind_l - 4.4 * hl, y=4.5 * wind_l - 7.2 * hl)
    eyes_look(f, wind_l, dx_near=-1.2, dy_near=-0.35, dx_far=-1.0, dy_far=0.1, wide_near=0.10, wide_far=0.06)

    tongue(
        f,
        reach=-68.0 * wind_l - 96.0 * h_avg + 34.0 * smack,
        lift=-14.0 * wind_l - 68.0 * h_avg + 20.0 * smack,
        curl=28.0 * wind_l - 26.0 * h_avg + 24.0 * smack,
        ripple=13.0 * bump(t, 0.34, 0.58, 1.08),
        phase=(t - 0.34) * 18.0,
        bulk=1.2 * wind_l + 1.5 * h_avg,
        fold=0.22 * h_avg,
    )
    lip_wave(f, t, 0.33, 0.46, 0.72, 1.0, lag_step=0.030)
    settle(f, t, 0.54, 1.35, 1.2, freq=4.5, damp=6.6, side_bias=-0.03)
    blink(f, t, 0.41, 0.94, delay=0.038)
    return f


def cast(t):
    """Two crooked hacking/offering cough-heaves at 0.54s (left-tilted) and 0.74s (wide flare)."""
    f = Frame()
    wind = hold(t, 0.0, 0.21, 0.30, 0.43)
    first = bump(t, 0.33, 0.54, 0.67)
    dip = bump(t, 0.56, 0.63, 0.70)
    second = key(
        t,
        (0.0, 0.0),
        (0.60, 0.0),
        (0.74, 1.0),
        (0.83, 0.80),
        (1.06, -0.18),
        (1.28, 0.05),
        (1.60, 0.0),
    )
    sec_pos = max(0.0, second)
    offer = first + 0.90 * sec_pos
    gulp = bump(t, 0.98, 1.13, 1.36)

    jaw_lr(
        f,
        open_l=1.08 * first + 0.78 * sec_pos,
        open_r=0.66 * first + 0.98 * sec_pos,
        close_l=0.46 * wind + 0.28 * dip + 0.38 * gulp,
        close_r=0.70 * wind + 0.16 * dip + 0.26 * gulp,
        lean=0.50 * wind - 1.02 * offer,
        flare_l=0.62 * first + 0.38 * sec_pos,
        flare_r=0.30 * first + 0.60 * sec_pos,
        grind_x=-10.0 * first + 9.0 * sec_pos,
        tilt_extra=-2.2 * first + 1.8 * sec_pos,
    )
    tongue(
        f,
        reach=-60.0 * wind + 112.0 * first - 18.0 * dip + 96.0 * sec_pos - 30.0 * gulp,
        lift=-24.0 * wind + 46.0 * first - 8.0 * dip + 38.0 * sec_pos - 18.0 * gulp,
        curl=-12.0 * wind + 44.0 * first + 30.0 * sec_pos - 10.0 * gulp,
        ripple=18.0 * bump(t, 0.32, 0.66, 1.20),
        phase=t * 17.5,
        bulk=1.6 * wind + 0.85 * gulp,
    )
    f.P.add('brow_near', y=-4.5 * wind + 14.5 * offer, r=3.0 * wind - 6.2 * first + 2.5 * sec_pos)
    f.P.add('brow_far', y=-2.0 * wind + 9.8 * offer, r=-2.4 * wind + 4.4 * first - 4.8 * sec_pos)
    eyes_look(f, offer, dx_near=-1.05, dy_near=0.65, dx_far=-0.75, dy_far=0.40, wide_near=0.11)
    lip_wave(f, t, 0.41, 0.54, 0.78, 0.90, reverse=True)
    lip_wave(f, t, 0.65, 0.75, 1.02, 0.80, reverse=False)
    settle(f, t, 0.86, 1.60, 0.88, side_bias=0.03)
    blink(f, t, 1.08, 0.78, delay=0.044)
    return f


def devour(t):
    """Skewed vacuum vortex inhale (0.50s) -> diagonal side-to-side gulping swallows (meal_settles@1.40s)."""
    f = Frame()
    prep = bump(t, 0.0, 0.14, 0.28)
    inhale_l = hold(t, 0.16, 0.36, 0.80, 1.06)
    inhale_r = hold(t, 0.22, 0.44, 0.86, 1.10)
    inhale = 0.5 * (inhale_l + inhale_r)
    vortex_roll = math.sin(TAU * 2.2 * (t - 0.20)) * hold(t, 0.26, 0.42, 0.78, 0.96)
    suction_vib = math.sin(TAU * 10.5 * t) * hold(t, 0.30, 0.44, 0.80, 0.95)
    pull = hold(t, 0.36, 0.68, 1.38, 1.88)

    # First gulp tilts LEFT down; second heavy swallow slams RIGHT->LEFT sealing meal at 1.40s
    gulp1_l = bump(t, 0.94, 1.10, 1.27)
    gulp1_r = bump(t, 0.99, 1.16, 1.32)
    gulp2_r = key(t, (0.0, 0.0), (1.18, 0.0), (1.32, 0.76), (1.385, 1.0), (1.49, 0.92), (1.76, -0.09), (2.10, 0.0))
    gulp2_l = key(t, (0.0, 0.0), (1.22, 0.0), (1.36, 0.72), (1.42, 1.0), (1.53, 0.91), (1.80, -0.08), (2.10, 0.0))
    g2r = max(0.0, gulp2_r)
    g2l = max(0.0, gulp2_l)
    g2 = 0.5 * (g2r + g2l)
    lick = bump(t, 1.62, 1.83, 2.05)

    jaw_lr(
        f,
        open_l=1.24 * inhale_l + 0.16 * vortex_roll + 0.05 * suction_vib + 0.22 * lick,
        open_r=1.04 * inhale_r - 0.16 * vortex_roll - 0.04 * suction_vib + 0.10 * lick,
        close_l=0.34 * prep + 0.88 * gulp1_l + 1.16 * g2l,
        close_r=0.22 * prep + 0.64 * gulp1_r + 1.18 * g2r,
        lean=-0.72 * inhale + 0.60 * gulp1_l - 0.55 * g2,
        flare_l=0.82 * inhale_l + 0.24 * suction_vib,
        flare_r=0.68 * inhale_r - 0.20 * suction_vib,
        grind_x=11.0 * vortex_roll - 12.0 * gulp1_l + 14.0 * g2,
        tilt_extra=-1.8 * inhale_l + 1.5 * vortex_roll,
    )

    f.P.add('cheek_left', x=8.0 * suction_vib)
    f.P.add('cheek_right', x=-7.0 * suction_vib)
    f.P.add('cheek_left_fold', r=-3.4 * suction_vib)
    f.P.add('cheek_right_fold', r=3.2 * suction_vib)

    beckon = bump(t, 0.25, 0.48, 0.72)
    tongue(
        f,
        reach=46.0 * beckon - 102.0 * pull - 18.0 * g2 + 44.0 * lick,
        lift=28.0 * beckon - 42.0 * pull - 36.0 * g2 + 24.0 * lick,
        curl=42.0 * beckon - 18.0 * gulp1_l - 24.0 * g2 + 32.0 * lick,
        ripple=22.0 * bump(t, 0.26, 0.65, 1.68),
        phase=(t - 0.26) * 14.5,
        bulk=1.6 * gulp1_l + 2.3 * g2,
        fold=0.22 * g2,
    )
    lip_wave(f, t, 0.39, 0.60, 0.92, 0.80, reverse=True)
    lip_wave(f, t, 0.95, 1.11, 1.31, 0.95, reverse=False)
    lip_wave(f, t, 1.24, 1.40, 1.72, 1.15, reverse=True)

    f.P.add('throat_low', y=12.0 * gulp1_l - 16.0 * g2)
    f.P.add('plate_front', r=4.8 * bump(t, 1.34, 1.50, 1.92), y=6.0 * g2)
    f.P.add('brow_near', y=12.0 * inhale_r - 9.5 * g2r, r=-5.2 * inhale_r + 3.6 * g2r)
    f.P.add('brow_far', y=8.5 * inhale_l - 7.0 * g2l, r=4.2 * inhale_l - 3.0 * g2l)
    eyes_look(f, inhale, dx_near=-1.05, dy_near=0.45, dx_far=-0.85, dy_far=0.25, wide_near=0.11)
    settle(f, t, 1.48, 2.10, 1.08, freq=3.5, damp=6.2, side_bias=0.04)
    blink(f, t, 1.29, 0.94, delay=0.048)
    blink(f, t, 1.78, 0.64, delay=0.045)
    return f


def press(t):
    """Opposite-corner grinding slams: LEFT rock corner slams @0.44s -> RIGHT rock corner slams @0.80s!"""
    f = Frame()
    wind = hold(t, 0.0, 0.19, 0.27, 0.38)
    # Hit A @0.44s: brutal LEFT-shelf smash while right stays higher
    a = key(t, (0.0, 0.0), (0.29, 0.0), (0.37, 0.50), (0.44, 1.0), (0.495, 0.94), (0.58, 0.0), (1.50, 0.0))
    # Reload pop tilts RIGHT corner sky-high for counter-slam
    reload_pop = bump(t, 0.49, 0.61, 0.71)
    # Hit B @0.80s: brutal RIGHT-shelf smash crushing diagonally left
    b = key(
        t,
        (0.0, 0.0),
        (0.64, 0.0),
        (0.73, 0.52),
        (0.80, 1.0),
        (0.875, 0.96),
        (1.14, -0.19),
        (1.34, 0.05),
        (1.50, 0.0),
    )
    bp = max(0.0, b)
    trem_a = math.sin(TAU * 22.0 * (t - 0.44)) * hold(t, 0.43, 0.445, 0.495, 0.55)
    trem_b = math.sin(TAU * 20.0 * (t - 0.80)) * hold(t, 0.79, 0.805, 0.885, 0.99)

    jaw_lr(
        f,
        open_l=1.02 * wind + 0.34 * reload_pop + 0.14 * max(0.0, -b),
        open_r=0.46 * wind + 0.96 * reload_pop + 0.20 * max(0.0, -b),
        close_l=1.22 * a + 0.78 * bp,
        close_r=0.68 * a + 1.18 * bp,
        lean=-1.05 * wind + 1.15 * a - 0.85 * reload_pop - 0.65 * bp,
        flare_l=0.62 * wind + 0.22 * reload_pop + 0.28 * a,
        flare_r=0.25 * wind + 0.56 * reload_pop + 0.10 * bp,
        grind_x=-16.0 * a + 13.0 * bp,
        tilt_extra=-2.2 * wind + 3.2 * a + 2.4 * reload_pop - 2.0 * bp,
    )
    # Deepen center-right molar crunch cleanly on back_3..4 without pinching far-right corner back_5
    f.P.add('back_3', y=-18.0 * bp)
    f.P.add('back_4', y=-16.0 * bp)
    f.P.add('back_base', y=3.8 * trem_a + 4.4 * trem_b, r=1.0 * trem_a - 1.1 * trem_b)
    f.P.add('cheek_left_fold', r=4.8 * a + 2.4 * trem_a - 1.4 * trem_b)
    f.P.add('cheek_right_fold', r=-3.2 * bp - 2.0 * trem_b)
    f.P.add('plate_left', r=3.0 * a + 2.2 * trem_a)
    f.P.add('plate_right', r=-1.0 * bp - 1.5 * trem_b)
    f.P.add('plate_front', y=4.6 * (a + bp) + 3.0 * trem_b, r=-3.4 * a + 3.4 * bp)
    f.P.add('brow_near', r=5.6 * a - 6.8 * bp, y=8.0 * reload_pop - 6.0 * a - 10.5 * bp)
    f.P.add('brow_far', r=-4.8 * a + 5.2 * bp, y=2.5 * reload_pop - 9.0 * a - 5.5 * bp)

    tongue(
        f,
        reach=-44.0 * wind - 76.0 * a - 98.0 * bp,
        lift=-12.0 * wind - 56.0 * a - 74.0 * bp,
        curl=18.0 * reload_pop - 22.0 * a - 28.0 * bp,
        ripple=14.0 * bump(t, 0.32, 0.78, 1.24),
        phase=t * 19.0,
        bulk=1.35 * (a + bp),
        fold=0.24 * max(a, bp),
    )
    lip_wave(f, t, 0.31, 0.44, 0.60, 0.72, reverse=False)
    lip_wave(f, t, 0.67, 0.80, 1.06, 0.68, reverse=True)
    settle(f, t, 0.87, 1.50, 1.25, freq=4.5, damp=6.4, side_bias=0.04)
    blink(f, t, 0.39, 0.76, delay=0.025)
    blink(f, t, 0.74, 0.94, delay=0.042)
    return f


def empty(t):
    """Comical skeptical side-smirk probe, crooked dry gag, and glum lopsided yawn."""
    f = Frame()
    probe = bump(t, 0.0, 0.24, 0.48)
    gag = bump(t, 0.36, 0.52, 0.70)
    sigh = bump(t, 0.58, 0.79, 1.09)

    jaw_lr(
        f,
        open_l=0.68 * probe + 0.30 * sigh,
        open_r=0.30 * probe + 0.62 * sigh,
        close_l=0.40 * gag,
        close_r=0.72 * gag,
        lean=1.05 * probe - 0.90 * gag + 0.40 * sigh,
        grind_x=-10.0 * probe + 12.0 * gag - 6.0 * sigh,
        tilt_extra=-2.2 * probe + 1.8 * sigh,
    )
    tongue(
        f,
        reach=72.0 * probe - 52.0 * gag + 30.0 * sigh,
        lift=24.0 * probe - 26.0 * gag - 16.0 * sigh,
        curl=32.0 * probe - 14.0 * gag - 24.0 * sigh,
        ripple=12.0 * bump(t, 0.10, 0.50, 0.92),
        phase=t * 13.5,
    )
    quiz = bump(t, 0.18, 0.54, 1.02)
    f.P.add('brow_near', y=15.5 * quiz, r=-8.6 * quiz)
    f.P.add('brow_far', y=-8.0 * quiz, r=6.4 * quiz)
    eyes_look(f, probe, dx_near=-1.15, dy_near=0.25, dx_far=-0.75, dy_far=0.55, wide_near=0.09)
    eyes_look(f, sigh, dx_near=0.55, dy_near=-0.65, dx_far=0.30, dy_far=-0.45, wide_near=-0.04)
    settle(f, t, 0.54, 1.15, 0.58, side_bias=-0.03)
    blink(f, t, 0.52, 0.96, delay=0.082)
    return f


def power_up(t):
    """Roaring crooked intimidation swell rolling left->right across rock plates + booming vibrato."""
    f = Frame()
    coil = bump(t, 0.0, 0.16, 0.32)
    roar_l = hold(t, 0.18, 0.39, 0.72, 1.00)
    roar_r = hold(t, 0.24, 0.46, 0.78, 1.04)
    roar = 0.5 * (roar_l + roar_r)
    chomp = bump(t, 0.92, 1.06, 1.26)
    vib = math.sin(TAU * 12.0 * t) * hold(t, 0.32, 0.44, 0.72, 0.87)
    sway = math.sin(TAU * 2.4 * (t - 0.25)) * hold(t, 0.28, 0.42, 0.72, 0.92)

    jaw_lr(
        f,
        open_l=1.16 * roar_l + 0.14 * sway + 0.05 * vib,
        open_r=0.96 * roar_r - 0.14 * sway - 0.04 * vib,
        close_l=0.60 * coil + 0.40 * chomp,
        close_r=0.42 * coil + 0.26 * chomp,
        lean=-0.60 * roar + 0.40 * chomp,
        flare_l=0.80 * roar_l + 0.20 * vib,
        flare_r=0.66 * roar_r - 0.18 * vib,
        grind_x=10.0 * sway,
        tilt_extra=-1.8 * roar_l + 1.6 * sway,
    )
    f.P.add('plate_back', y=12.0 * roar_l + 3.2 * vib, r=-2.5 * sway)
    f.P.add('plate_left', r=-5.2 * roar_l - 2.2 * vib)
    f.P.add('plate_right', r=5.2 * roar_r + 2.2 * vib)
    f.P.add('plate_front', y=-3.2 * roar + 4.4 * chomp, r=2.6 * sway)

    tongue(
        f,
        reach=-38.0 * coil + 28.0 * roar - 26.0 * chomp,
        lift=-18.0 * coil + 32.0 * roar + 7.0 * vib - 18.0 * chomp,
        curl=32.0 * roar - 10.0 * chomp,
        ripple=18.0 * roar,
        phase=t * 18.5,
        bulk=1.2 * coil + 2.1 * roar,
    )
    lip_wave(f, t, 0.25, 0.48, 0.92, 0.98)
    f.P.add('brow_near', y=-5.5 * coil + 12.5 * roar_r, r=3.8 * coil - 6.8 * roar_r)
    f.P.add('brow_far', y=-3.2 * coil + 9.0 * roar_l, r=-2.8 * coil + 5.2 * roar_l)
    eyes_look(f, roar, dx_near=-0.95, dy_near=0.45, dx_far=-0.75, dy_far=0.25, wide_near=0.10)
    settle(f, t, 0.80, 1.40, 0.98, side_bias=-0.03)
    blink(f, t, 0.98, 0.68, delay=0.04)
    return f


def hurt(t):
    """Sharp one-sided jaw-wobble slap flinch: LEFT corner knocked back/down while RIGHT bucks up."""
    f = Frame()
    h = key(
        t,
        (0.0, 0.0),
        (0.06, 1.0),
        (0.135, 0.74),
        (0.27, -0.28),
        (0.42, 0.11),
        (0.60, 0.0),
    )
    hp = max(0.0, h)
    hn = max(0.0, -h)
    wobble = math.sin(TAU * 18.0 * t) * hold(t, 0.035, 0.065, 0.25, 0.44)

    jaw_lr(
        f,
        open_l=0.24 * hn,
        open_r=0.38 * hp + 0.14 * hn,
        close_l=0.92 * hp,
        close_r=0.20 * hp + 0.28 * hn,
        lean=-1.65 * h,
        flare_l=-0.25 * hp,
        flare_r=0.48 * hp,
        grind_x=24.0 * h + 5.0 * wobble,
        tilt_extra=4.2 * h + 1.4 * wobble,
    )
    f.P.add('back_0', x=14.0 * hp, y=-12.0 * hp + 3.5 * wobble)
    f.P.add('back_1', x=9.0 * hp, y=-9.0 * hp)
    f.P.add('back_4', y=8.0 * hp - 3.0 * wobble)
    f.P.add('front_0', x=9.0 * hp, y=7.0 * hp)
    f.P.add('front_1', y=7.0 * hp)
    f.P.add('cheek_left', x=13.0 * hp + 4.0 * wobble, y=-6.0 * hp)
    f.P.add('cheek_left_fold', r=7.2 * hp + 3.2 * wobble)
    f.P.add('cheek_right_fold', r=-4.5 * hp - 2.8 * wobble)
    f.P.add('plate_left', r=5.0 * hp + 3.0 * wobble)
    f.P.add('brow_near', r=8.2 * hp, y=-9.5 * hp)
    f.P.add('brow_far', r=-6.4 * hp, y=4.0 * hp)

    tongue(
        f,
        reach=-62.0 * hp + 20.0 * hn,
        lift=-28.0 * hp + 10.0 * wobble,
        curl=-18.0 * hp + 14.0 * hn,
        ripple=15.0 * bump(t, 0.02, 0.14, 0.44),
        phase=t * 23.0,
    )
    settle(f, t, 0.11, 0.60, 1.18, freq=5.4, damp=7.6, side_bias=0.04)
    blink(f, t, 0.008, 0.98, delay=0.046)
    return f


def _dead_seal(f, cl, cr, lid_far, lid_near, t_ret, t_fold, tint_u):
    """Unified two-shelf rock cave-in state so die(1.90) == revive(0.0) bit-for-bit."""
    c_avg = 0.5 * (cl + cr)
    asym = cl - cr  # +1 when LEFT collapsed & RIGHT still open!

    jaw_lr(
        f,
        close_l=1.38 * cl,
        close_r=1.38 * cr,
        lean=0.42 * asym,
        flare_l=-0.12 * cl,
        flare_r=0.22 * max(0.0, asym),
        grind_x=10.0 * asym,
        tilt_extra=4.2 * asym,
    )
    # Extra unmistakable rock-shelf step when one side has caved in and the other is still propped
    for i, a in enumerate(_ARCH):
        ci = _SIDE_L[i] * cl + _SIDE_R[i] * cr
        f.P.add(f'back_{i}', y=(-5.0 * a + 4.5 * (1.0 - a)) * ci)
        f.P.add(f'front_{i}', y=(3.5 * a) * ci)

    tongue(
        f,
        reach=-180.0 * t_ret,
        lift=-118.0 * t_ret,
        curl=-30.0 * t_ret,
        fold=0.36 * t_fold,
    )
    f.P.add('brow_far', y=-10.5 * cl - 1.0 * cr, r=5.4 * cl)
    f.P.add('brow_near', y=-12.5 * cr, r=-5.2 * cr)
    f.P.add('eye_far_lid', sy=-0.97 * lid_far)
    f.P.add('eye_near_lid', sy=-0.97 * lid_near)
    # Cold dead ash-grey stone tint (0.68, 0.70, 0.72, 1.0) at tint_u == 1.0
    f.tint = (
        1.0 - 0.32 * tint_u,
        1.0 - 0.30 * tint_u,
        1.0 - 0.28 * tint_u,
        1.0,
    )


def die(t):
    """1.90s Signature Death — 「岩窟非对称塌方 / 噎舌闭颌」 (mouth_closes@1.30s).

    Beat 1 (0.00-0.38s): Violent gagging choke — brows wrench opposite ways, eyes snap
      wide open in shock, wet fleshy tongue lashes crookedly forward-out in a choking spasm,
      rock lips tremble with 16Hz fissure shiver.
    Beat 2 (0.38-0.92s): Stage 1 Cave-In — LEFT stone shelf (`back_0..2`, `cheek_left`,
      `plate_back`, `plate_left`) cracks and drops sharply FIRST while RIGHT jaw
      (`back_3..5`, `cheek_right`) trembles precariously still propped half-open!
      Tongue retracts crookedly rightward trying to escape.
    Beat 3 (0.92-1.40s, mouth_closes@1.30s): Stage 2 Cave-In — RIGHT stone shelf breaks
      and slams shut at 1.30s with heavy damped tremor sealing the limp tongue inside;
      `eye_far_lid` droops shut early (1.04s), `eye_near_lid` lingers then rolls shut (1.36s).
    Beat 4 (1.40-1.90s): Tiny settling pebble-tremor in `back_4`/`plate_right` (1.56s),
      cold dead ash-grey stone tint (0.68, 0.70, 0.72, 1.0). Exact zero residual at t=1.90s.
    """
    f = Frame()

    # Beat 2: LEFT stone shelf breaks & plunges early (0.42 -> 0.84s), tiny stone bounce @0.89s
    cl = key(
        t,
        (0.0, 0.0),
        (0.36, 0.0),
        (0.48, 0.16),
        (0.62, 0.62),
        (0.78, 0.98),
        (0.86, 0.92),   # Stage-1 left rock-slab bounce
        (0.95, 0.99),
        (1.30, 1.0),
        (1.90, 1.0),
    )
    # Beat 3: RIGHT stone shelf holds trembling half-propped open through 0.94s, THEN breaks & slams @1.30s!
    cr = key(
        t,
        (0.0, 0.0),
        (0.54, 0.0),
        (0.76, 0.12),
        (0.94, 0.18),   # precariously propped RIGHT rock overhang!
        (1.08, 0.36),   # hairline fracture yield
        (1.20, 0.72),
        (1.30, 1.0),    # mouth_closes@1.30s heavy slam!
        (1.38, 0.94),   # rock-on-rock clunk bounce
        (1.50, 1.0),
        (1.90, 1.0),
    )

    # Asynchronous heavy eyelid closure: eye_far shuts early (~1.04s), eye_near lingers until ~1.36s
    lid_far = key(
        t,
        (0.0, 0.0),
        (0.62, 0.0),
        (0.84, 0.42),
        (1.04, 1.0),
        (1.90, 1.0),
    )
    lid_near = key(
        t,
        (0.0, 0.0),
        (0.82, 0.0),
        (1.06, 0.48),   # lingers half-open staring in panic as right shelf cracks
        (1.22, 0.62),
        (1.36, 1.0),
        (1.90, 1.0),
    )

    # Tongue base retraction into right-rear throat after choking lash
    t_ret = key(
        t,
        (0.0, 0.0),
        (0.42, 0.0),
        (0.70, 0.42),
        (0.98, 0.76),
        (1.24, 0.98),
        (1.32, 1.0),
        (1.90, 1.0),
    )
    t_fold = ease(seg(t, 0.88, 1.30))

    # Stone drains to cold dead ash-grey tint across the two cave-in stages
    tint_u = key(
        t,
        (0.0, 0.0),
        (0.32, 0.06),
        (0.82, 0.46),
        (1.30, 0.88),
        (1.62, 1.0),
        (1.90, 1.0),
    )

    _dead_seal(f, cl, cr, lid_far, lid_near, t_ret, t_fold, tint_u)

    # --- Beat 1 (0.00-0.38s): Violent gagging choke & wet tongue lash-out ---
    choke = bump(t, 0.0, 0.19, 0.44)
    choke_spasm = math.sin(TAU * 16.0 * t) * hold(t, 0.04, 0.10, 0.32, 0.44)
    if choke > 1e-4 or abs(choke_spasm) > 1e-4:
        jaw_lr(
            f,
            open_l=0.92 * choke + 0.05 * choke_spasm,
            open_r=0.58 * choke - 0.04 * choke_spasm,
            lean=-0.75 * choke,
            flare_l=0.65 * choke,
            flare_r=0.45 * choke,
            grind_x=-14.0 * choke + 4.5 * choke_spasm,
            tilt_extra=-3.2 * choke + 0.9 * choke_spasm,
        )
        # Brows wrench fiercely OPPOSITE ways, eyes snap WIDE open in shock!
        f.P.add('brow_near', y=14.0 * choke, r=-9.5 * choke + 1.8 * choke_spasm)
        f.P.add('brow_far', y=-9.0 * choke, r=8.8 * choke - 1.8 * choke_spasm)
        eyes_look(
            f,
            choke,
            dx_near=-1.1,
            dy_near=0.65,
            dx_far=0.85,
            dy_far=-0.35,
            wide_near=0.18,
            wide_far=0.16,
        )

    # Wet fleshy tongue lashes crookedly forward-out during choke, then squirms rightwards in Stage 1
    lash = key(t, (0.0, 0.0), (0.08, 0.35), (0.20, 1.0), (0.31, 0.94), (0.48, 0.15), (0.64, 0.0), (1.90, 0.0))
    squirm = bump(t, 0.46, 0.72, 1.08)
    if lash > 1e-4 or squirm > 1e-4:
        add_tongue(
            f,
            reach=142.0 * lash - 24.0 * squirm,
            lift=46.0 * lash + 34.0 * squirm,
            curl=32.0 * lash - 42.0 * bump(t, 0.16, 0.28, 0.44) + 38.0 * squirm,
            ripple=24.0 * lash + 16.0 * squirm,
            phase=t * 21.0,
            bulk=-0.6 * lash + 1.2 * squirm,
        )

    # --- Beat 2 (0.38-0.96s): Propped RIGHT shelf extra high + 15Hz fracture shiver ---
    prop_r = bump(t, 0.46, 0.76, 1.06)
    fissure_r = math.sin(TAU * 15.5 * t) * hold(t, 0.42, 0.56, 1.06, 1.24)
    f.P.add('back_3', y=14.0 * prop_r + 3.2 * fissure_r)
    f.P.add('back_4', y=22.0 * prop_r + 4.2 * fissure_r, r=-1.4 * prop_r)
    f.P.add('back_5', y=16.0 * prop_r + 2.8 * fissure_r)
    f.P.add('cheek_right', y=10.0 * prop_r + 2.5 * fissure_r, x=7.0 * prop_r)
    f.P.add('plate_right', r=3.5 * prop_r + 2.8 * fissure_r)
    # Eye near glances frantically down-left at the collapsed left shelf!
    eyes_look(f, prop_r, dx_near=-0.95, dy_near=-0.45, dx_far=-0.4, dy_far=-0.6, wide_near=0.10, wide_far=0.0)

    # Stage 1 left cave-in micro-thud around 0.78s
    thud_l = kick(t, 0.78, 5.2, 8.5) * (1.0 - ease(seg(t, 1.05, 1.20)))
    f.P.add('plate_left', r=-4.8 * thud_l, y=4.0 * thud_l)
    f.P.add('plate_back', y=5.2 * thud_l, r=2.2 * thud_l)
    f.P.add('cheek_left_fold', r=4.4 * thud_l)
    f.P.add('front_0', y=4.5 * bump(t, 0.74, 0.80, 0.98))
    f.P.add('front_1', y=5.5 * bump(t, 0.74, 0.80, 0.98))

    # --- Beat 3 (1.30s mouth_closes): Heavy rock-on-rock slam tremor across right & front ---
    thud_r = kick(t, 1.30, 4.4, 7.2) * (1.0 - ease(seg(t, 1.66, 1.82)))
    f.P.add('plate_front', r=4.4 * thud_r, y=5.2 * thud_r)
    f.P.add('plate_right', r=5.4 * thud_r, y=3.8 * thud_r)
    f.P.add('plate_left', r=-2.6 * thud_r)
    f.P.add('cheek_right_fold', r=-4.8 * thud_r)
    f.P.add('cheek_left_fold', r=2.6 * thud_r)
    for i, w in enumerate((0.25, 0.45, 0.75, 1.0, 0.90, 0.55)):
        f.P.add(f'front_{i}', y=5.6 * w * bump(t, 1.25, 1.33, 1.58))

    # --- Beat 4 (1.56s): One tiny settling pebble-tremor in back_4 & plate_right (zero by 1.82s) ---
    pebble = kick(t, 1.56, 8.5, 13.0) * (1.0 - ease(seg(t, 1.72, 1.84)))
    f.P.add('back_4', y=3.6 * pebble, r=0.8 * pebble)
    f.P.add('back_3', y=1.8 * pebble)
    f.P.add('plate_right', r=3.2 * pebble, y=2.0 * pebble)
    return f


def revive(t):
    """1.70s Exact match to die(1.90s) at t=0: RIGHT shelf pries open FIRST, then LEFT groans up with yawn."""
    f = Frame()
    # At t=0: cr=1, cl=1, lid_far=1, lid_near=1, t_ret=1, t_fold=1, tint_u=1 (exact match to die(1.90)!)
    cr = 1.0 - ease(seg(t, 0.14, 0.88))
    cl = 1.0 - ease(seg(t, 0.42, 1.24))
    lid_near = 1.0 - ease(seg(t, 0.24, 0.78))
    lid_far = 1.0 - ease(seg(t, 0.50, 1.02))
    t_ret = 1.0 - ease(seg(t, 0.34, 1.18))
    t_fold = 1.0 - ease(seg(t, 0.28, 0.96))
    tint_u = 1.0 - ease(seg(t, 0.12, 1.12))

    _dead_seal(f, cl, cr, lid_far, lid_near, t_ret, t_fold, tint_u)

    # Groaning pry-open stone tremor (strictly 0 at t=0.0!)
    trem_r = math.sin(TAU * 10.5 * t) * hold(t, 0.05, 0.18, 0.46, 0.64)
    trem_l = math.sin(TAU * 9.5 * t) * hold(t, 0.34, 0.48, 0.78, 0.96)
    f.P.add('back_4', y=4.0 * trem_r)
    f.P.add('plate_right', r=3.2 * trem_r)
    f.P.add('back_1', y=4.2 * trem_l)
    f.P.add('plate_left', r=-3.0 * trem_l)

    # Sleepy crooked awakening yawn (right rises then left stretches wide)
    yawn_r = bump(t, 0.72, 1.06, 1.54)
    yawn_l = bump(t, 0.84, 1.18, 1.66)
    if yawn_r > 1e-4 or yawn_l > 1e-4:
        jaw_lr(
            f,
            open_l=0.58 * yawn_l,
            open_r=0.44 * yawn_r,
            lean=-0.38 * yawn_l + 0.25 * yawn_r,
            flare_l=0.28 * yawn_l,
            flare_r=0.22 * yawn_r,
        )
        add_tongue(
            f,
            reach=34.0 * yawn_l,
            lift=20.0 * yawn_l,
            curl=26.0 * yawn_l,
            ripple=8.0 * yawn_l,
            phase=t * 12.0,
        )
        f.P.add('brow_near', y=9.0 * yawn_r, r=-4.8 * yawn_r)
        f.P.add('brow_far', y=6.5 * yawn_l, r=3.4 * yawn_l)
    blink(f, t, 1.24, 0.78, delay=0.045)
    return f


def summon(t):
    """1.60s Asymmetric rock-crack emergence: left jaw pries up first, right follows into cheeky greeting."""
    f = Frame()
    cl = 0.88 * (1.0 - ease(seg(t, 0.04, 0.82)))
    cr = 0.88 * (1.0 - ease(seg(t, 0.18, 1.06)))
    c_avg = 0.5 * (cl + cr)
    _dead_seal(f, cl, cr, c_avg, cr, c_avg, 0.75 * c_avg, 0.45 * c_avg)

    crack = math.sin(TAU * 11.5 * t) * hold(t, 0.02, 0.12, 0.48, 0.72)
    f.P.add('back_base', y=3.8 * crack, r=0.8 * crack)
    f.P.add('plate_left', r=-3.2 * crack)
    f.P.add('plate_right', r=2.8 * crack)

    greet = bump(t, 0.66, 1.02, 1.56)
    if greet > 1e-4:
        jaw_lr(
            f,
            open_l=0.62 * greet,
            open_r=0.38 * greet,
            lean=-0.52 * greet,
            flare_l=0.36 * greet,
            flare_r=0.20 * greet,
            tilt_extra=-1.6 * greet,
        )
        add_tongue(
            f,
            reach=44.0 * greet,
            lift=24.0 * greet,
            curl=30.0 * greet,
            ripple=14.0 * greet,
            phase=t * 14.5,
        )
        f.P.add('brow_near', y=10.5 * greet, r=-5.4 * greet)
        f.P.add('brow_far', y=5.5 * greet, r=3.6 * greet)
    blink(f, t, 1.14, 0.82, delay=0.042)
    return f


FUNCS = {n: globals()['idle' if n == 'idle_loop' else n] for n in ANIMS}
