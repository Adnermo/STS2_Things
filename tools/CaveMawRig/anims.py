"""Expressive, grounded Spine 4.2 animations for Cave Maw (洞穴巨口 / 礼貌之口).

The lower stone contour stays anchored firmly to root (y=0) while the arched upper
jaw, cheek folds, stone plates, brows/eyes, and 9-bone rolling fleshy tongue drive
bold, readable silhouettes with zero mesh inversions and healthy scale floors.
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

# Smooth arch profile across back_0..5 / front_0..5: tallest in the wide center,
# restrained at the narrow side hinges (0 and 5) so deep closures never invert corner tris.
_ARCH = [math.sin(math.pi * (i + 0.5) / 6.0) for i in range(6)]


def wave(t, period=6.0, phase=0.0):
    return math.sin(TAU * t / period - phase) - math.sin(-phase)


def tongue(f, **params):
    # Clamp fold so tongue_0..8 and edge controls always stay above sy >= 0.76
    if 'fold' in params:
        params['fold'] = clamp(params['fold'], 0.0, 0.42)
    f.extra['tongue'] = params


def jaw(f, opening=0.0, closing=0.0, lean=0.0, flare=0.0):
    """Arched rock-jaw articulation keeping the bottom pit contour planted at y=0."""
    c = closing
    bb_y = 62.0 * opening - 72.0 * c
    fb_y = -10.0 * opening + 31.0 * c
    f.P.add('back_base', x=-9.0 * lean, y=bb_y, r=1.8 * lean)
    f.P.add('front_base', x=-3.0 * lean, y=fb_y, r=0.4 * lean)

    # Counter-stretch throat slightly on deep closure (completely occluded behind rim!)
    # so cavity's sharp midline weight transition never inverts triangles even at ~210px close.
    th_sy = 0.08 * opening + 0.21 * max(0.0, c - 0.14)
    f.P.add('throat', sy=th_sy, y=8.0 * opening + 0.34 * (bb_y + fb_y) * (1.0 if c > 0 else 0.0))
    f.P.add('throat_up', y=14.0 * opening)
    f.P.add('throat_low', y=-4.0 * opening)

    cheek_out = 16.0 * opening - 6.0 * c + 9.0 * flare
    f.P.add('cheek_left', x=-cheek_out, y=6.0 * opening - 5.0 * c)
    f.P.add('cheek_right', x=cheek_out, y=6.0 * opening - 5.0 * c)
    f.P.add('cheek_left_fold', r=-3.6 * opening + 2.8 * c - 1.6 * flare)
    f.P.add('cheek_right_fold', r=3.2 * opening - 2.5 * c + 1.4 * flare)

    f.P.add('plate_back', y=6.0 * opening - 4.0 * c, r=0.8 * lean)
    f.P.add('plate_left', r=-2.4 * opening + 1.6 * c)
    f.P.add('plate_right', r=2.4 * opening - 1.6 * c)
    f.P.add('plate_front', y=-2.0 * opening + 3.5 * c)

    for i, a in enumerate(_ARCH):
        span = i - 2.5
        # Extra arched plunge in wide center back_1..4, gentle relief at narrow side hinges 0 & 5
        by = (24.0 * a) * opening + (-27.0 * a + 26.0 * (1.0 - a)) * c
        fy = (-4.0 * a) * opening + (13.0 * a - 10.0 * (1.0 - a)) * c
        f.P.add(f'back_{i}', y=by, r=span * (0.55 * opening - 0.25 * c))
        f.P.add(f'front_{i}', y=fy, r=-span * (0.22 * c))


def lip_wave(f, t, start, peak, end, amount=1.0, reverse=False):
    for i in range(6):
        lag = (5 - i if reverse else i) * 0.024
        v = bump(t, start + lag, peak + lag, end + lag) * amount
        a = _ARCH[i]
        f.P.add(f'back_{i}', y=-7.5 * (0.45 + 0.55 * a) * v)
        f.P.add(f'front_{i}', y=8.5 * (0.45 + 0.55 * a) * v)


def settle(f, t, start, end, gain=1.0, freq=3.8, damp=7.5):
    v = kick(t, start, freq, damp) * (1.0 - ease(seg(t, end - 0.16, end))) * gain
    f.P.add('cheek_left_fold', r=3.4 * v)
    f.P.add('cheek_right_fold', r=-3.0 * v)
    f.P.add('plate_front', r=-2.8 * v, y=2.5 * v)
    f.P.add('plate_right', r=2.6 * v)
    f.P.add('plate_left', r=-2.2 * v)
    f.P.add('plate_back', y=3.0 * v)
    for i, a in enumerate(_ARCH):
        f.P.add(f'back_{i}', y=3.5 * a * v)


def blink(f, t, start, amount=1.0, delay=0.028):
    for name, lag in [('eye_far', 0.0), ('eye_near', delay)]:
        close = key(
            t,
            (0.0, 0.0),
            (start + lag, 0.0),
            (start + 0.05 + lag, 1.0),
            (start + 0.105 + lag, 0.98),
            (start + 0.235 + lag, 0.0),
        )
        f.P.add(name + '_lid', sy=-0.95 * close * amount)


def eyes_look(f, amt, dx=-1.0, dy=0.0, wide=0.0):
    f.P.add('eye_near', x=8.5 * dx * amt, y=3.5 * dy * amt, sy=wide * amt)
    f.P.add('eye_far', x=6.5 * dx * amt, y=2.8 * dy * amt, sy=0.8 * wide * amt)


def idle(t):
    """Heavy cavernous breathing, lively rolling/licking tongue, darting mischievous eyes."""
    f = Frame()
    # Two-tempo organic cavernous breathing across 6.00s (strictly 0 at t=0 and t=6):
    # swells wide on inhale (~1.3-2.2s), settles mid-cycle (~3.0s), exhales low (~4.2-4.8s).
    deep = wave(t, 6.0)
    pulse = 0.5 * (1.0 - math.cos(TAU * t / 3.0))
    breath = 0.85 * deep + 0.45 * wave(t, 3.0, 0.55)
    f.P.add('back_base', y=20.0 * deep + 11.0 * wave(t, 3.0) + 6.0 * pulse, r=1.15 * wave(t, 6.0, 0.85))
    f.P.add('front_base', y=-4.5 * deep + 5.0 * wave(t, 3.0, 0.75))
    f.P.add('throat', sy=0.055 * breath, y=7.0 * deep)
    f.P.add('throat_up', y=9.0 * deep + 4.0 * wave(t, 3.0, 0.45))
    f.P.add('throat_low', y=-3.5 * deep)
    f.P.add('cheek_left', x=-10.5 * deep - 5.0 * wave(t, 3.0, 0.35))
    f.P.add('cheek_right', x=10.5 * deep + 5.0 * wave(t, 3.0, 0.35))
    f.P.add('cheek_left_fold', r=-2.6 * deep - 1.4 * wave(t, 3.0, 0.5))
    f.P.add('cheek_right_fold', r=2.3 * deep + 1.2 * wave(t, 3.0, 0.5))
    f.P.add('plate_back', y=5.5 * deep + 2.5 * wave(t, 3.0, 0.3))
    f.P.add('plate_left', r=-2.0 * wave(t, 6.0, 0.6))
    f.P.add('plate_right', r=2.0 * wave(t, 6.0, 1.2))
    f.P.add('plate_front', y=3.0 * wave(t, 6.0, 1.6))

    # Staggered breathing ripple across stone lips
    for i, a in enumerate(_ARCH):
        f.P.add(f'back_{i}', y=12.0 * a * wave(t, 6.0, i * 0.24) + 6.5 * a * wave(t, 3.0, i * 0.32))
        f.P.add(f'front_{i}', y=-3.5 * a * wave(t, 6.0, 0.4 + i * 0.22) + 4.0 * a * wave(t, 3.0, 0.7 + i * 0.28))

    # Lively panting & unmistakable curious tongue lick/roll (strictly 0 at t=0 and t=6)
    lick = bump(t, 0.65, 1.65, 2.85)
    tuck = bump(t, 3.30, 4.45, 5.65)
    pant = wave(t, 1.5, 0.55)
    tongue(
        f,
        reach=18.0 * deep + 46.0 * lick - 34.0 * tuck,
        lift=14.0 * deep + 32.0 * lick - 22.0 * tuck + 5.5 * pant,
        curl=18.0 * deep + 44.0 * lick - 18.0 * tuck + 7.0 * pant,
        ripple=11.0 + 9.0 * lick,
        phase=TAU * t / 1.5,
        bulk=0.7 * wave(t, 3.0, 0.4) + 0.9 * tuck,
    )

    # Mischievous glancing brows & darting eyes mid-loop
    perk = bump(t, 0.70, 1.55, 2.50)
    glance = bump(t, 2.75, 3.90, 5.45)
    f.P.add('brow_near', r=2.2 * perk - 5.6 * glance, y=6.5 * perk + 11.5 * glance)
    f.P.add('brow_far', r=-1.4 * perk + 3.4 * glance, y=3.5 * perk + 5.8 * glance)
    eyes_look(f, glance, dx=-1.15, dy=0.55, wide=0.07)
    eyes_look(f, perk, dx=0.45, dy=0.35, wide=0.05)

    # Crisp single blink + asymmetric double-blink
    blink(f, t, 1.46, 1.0, delay=0.030)
    blink(f, t, 4.20, 0.96, delay=0.044)
    blink(f, t, 4.58, 0.88, delay=0.030)
    return f


def attack(t):
    """Wide terrifying gaping anticipation -> explosive jaw-crushing snap at bite_hit (0.48s)."""
    f = Frame()
    wind = hold(t, 0.0, 0.21, 0.30, 0.43)
    hit = key(
        t,
        (0.0, 0.0),
        (0.32, 0.0),
        (0.41, 0.42),
        (0.48, 1.0),
        (0.54, 0.98),   # 3-4 frame crushing impact hold
        (0.76, -0.20),  # weighty jaw rebound parting
        (1.06, 0.08),   # subtle lip-smack settle
        (1.35, 0.0),
    )
    smack = bump(t, 0.78, 0.96, 1.24)
    jaw(
        f,
        opening=0.96 * wind + 0.18 * max(0.0, -hit),
        closing=1.18 * max(0.0, hit),
        lean=-1.05 * wind + 1.15 * max(0.0, hit),
        flare=0.55 * wind + 0.35 * bump(t, 0.46, 0.51, 0.62),
    )

    # 3-frame impact tremor vibrating stone rims & cheeks on contact
    tremor = math.sin(TAU * 22.0 * (t - 0.48)) * hold(t, 0.47, 0.485, 0.55, 0.64)
    f.P.add('back_base', y=5.5 * tremor, r=0.8 * tremor)
    f.P.add('back_0', x=-12.0 * max(0.0, hit), y=3.0 * tremor)
    f.P.add('front_0', x=-8.0 * max(0.0, hit))
    f.P.add('cheek_left_fold', r=4.2 * max(0.0, hit) + 3.2 * tremor)
    f.P.add('cheek_right_fold', r=-3.4 * max(0.0, hit) - 2.8 * tremor)
    f.P.add('plate_front', y=5.0 * max(0.0, hit) + 3.5 * tremor)
    f.P.add('plate_right', r=3.5 * tremor)

    # Fierce furrowed brows on windup, crunching tight on impact
    f.P.add('brow_near', r=-5.5 * wind + 4.2 * max(0.0, hit), y=-4.5 * wind - 8.5 * max(0.0, hit))
    f.P.add('brow_far', r=4.2 * wind - 3.2 * max(0.0, hit), y=-3.2 * wind - 6.5 * max(0.0, hit))
    eyes_look(f, wind, dx=-1.1, dy=-0.4, wide=0.08)

    # Tongue coils back exposing throat on anticipation, tucks deep on snap, cheekily rolls on settle
    tongue(
        f,
        reach=-68.0 * wind - 92.0 * max(0.0, hit) + 28.0 * smack,
        lift=-16.0 * wind - 68.0 * max(0.0, hit) + 18.0 * smack,
        curl=24.0 * wind - 26.0 * max(0.0, hit) + 22.0 * smack,
        ripple=11.0 * bump(t, 0.36, 0.58, 1.08),
        phase=(t - 0.36) * 18.0,
        bulk=1.2 * wind + 1.6 * max(0.0, hit),
        fold=0.22 * max(0.0, hit),
    )
    lip_wave(f, t, 0.35, 0.48, 0.72, 0.95)
    settle(f, t, 0.54, 1.35, 1.15, freq=4.4, damp=6.8)
    blink(f, t, 0.42, 0.90)
    return f


def cast(t):
    """Two unmistakable rhythmic hacking/offering cough-heaves at 0.54s and 0.74s."""
    f = Frame()
    wind = hold(t, 0.0, 0.22, 0.31, 0.44)
    first = bump(t, 0.34, 0.54, 0.67)
    dip = bump(t, 0.57, 0.63, 0.70)
    second = key(
        t,
        (0.0, 0.0),
        (0.61, 0.0),
        (0.74, 1.0),
        (0.83, 0.78),
        (1.06, -0.18),
        (1.28, 0.05),
        (1.60, 0.0),
    )
    sec_pos = max(0.0, second)
    offer = first + 0.88 * sec_pos
    clear_gulp = bump(t, 0.98, 1.12, 1.34)

    jaw(
        f,
        opening=0.92 * first + 0.82 * sec_pos,
        closing=0.58 * wind + 0.22 * dip + 0.34 * clear_gulp,
        lean=0.45 * wind - 0.95 * offer,
        flare=0.45 * offer,
    )
    tongue(
        f,
        reach=-58.0 * wind + 96.0 * first - 18.0 * dip + 84.0 * sec_pos - 28.0 * clear_gulp,
        lift=-24.0 * wind + 44.0 * first - 8.0 * dip + 36.0 * sec_pos - 18.0 * clear_gulp,
        curl=-10.0 * wind + 38.0 * first + 34.0 * sec_pos - 10.0 * clear_gulp,
        ripple=16.0 * bump(t, 0.34, 0.66, 1.18),
        phase=t * 17.0,
        bulk=1.6 * wind + 0.8 * clear_gulp,
    )
    # Eager raised brows & wide expectant eyes as debris is offered
    f.P.add('brow_near', y=-4.0 * wind + 13.5 * offer, r=2.5 * wind - 5.2 * offer)
    f.P.add('brow_far', y=-2.5 * wind + 9.0 * offer, r=-1.8 * wind + 3.6 * offer)
    eyes_look(f, offer, dx=-1.0, dy=0.6, wide=0.11)
    lip_wave(f, t, 0.42, 0.55, 0.78, 0.85, reverse=True)
    lip_wave(f, t, 0.66, 0.76, 1.02, 0.75, reverse=True)
    settle(f, t, 0.86, 1.60, 0.85)
    blink(f, t, 1.08, 0.75)
    return f


def devour(t):
    """Cavernous vacuum inhale (0.50s) -> two weighty gulping swallows (meal_settles@1.40s)."""
    f = Frame()
    prep = bump(t, 0.0, 0.14, 0.28)
    inhale = hold(t, 0.18, 0.38, 0.82, 1.08)
    suction_vib = math.sin(TAU * 9.5 * t) * hold(t, 0.32, 0.44, 0.80, 0.94)
    pull = hold(t, 0.36, 0.68, 1.38, 1.88)

    gulp1 = bump(t, 0.96, 1.12, 1.29)
    gulp2 = key(
        t,
        (0.0, 0.0),
        (1.20, 0.0),
        (1.34, 0.72),
        (1.40, 1.0),
        (1.50, 0.92),
        (1.78, -0.08),
        (2.10, 0.0),
    )
    g2 = max(0.0, gulp2)
    lick = bump(t, 1.62, 1.82, 2.04)

    jaw(
        f,
        opening=1.18 * inhale + 0.05 * suction_vib + 0.16 * lick,
        closing=0.30 * prep + 0.78 * gulp1 + 1.16 * g2,
        lean=-0.65 * inhale + 0.55 * gulp1 - 0.50 * g2,
        flare=0.75 * inhale + 0.22 * suction_vib,
    )

    # Rippling vacuum cheek flutter during inhale
    f.P.add('cheek_left', x=7.0 * suction_vib)
    f.P.add('cheek_right', x=-7.0 * suction_vib)
    f.P.add('cheek_left_fold', r=-3.0 * suction_vib)
    f.P.add('cheek_right_fold', r=3.0 * suction_vib)

    # Beckoning curling tongue whips deep into throat for the two heavy swallows
    beckon = bump(t, 0.26, 0.48, 0.72)
    tongue(
        f,
        reach=34.0 * beckon - 96.0 * pull - 18.0 * g2 + 38.0 * lick,
        lift=24.0 * beckon - 42.0 * pull - 36.0 * g2 + 22.0 * lick,
        curl=36.0 * beckon - 16.0 * gulp1 - 24.0 * g2 + 28.0 * lick,
        ripple=20.0 * bump(t, 0.28, 0.65, 1.68),
        phase=(t - 0.28) * 14.0,
        bulk=1.6 * gulp1 + 2.4 * g2,
        fold=0.22 * g2,
    )
    lip_wave(f, t, 0.40, 0.62, 0.92, 0.75, reverse=True)
    lip_wave(f, t, 0.96, 1.12, 1.32, 0.95, reverse=True)
    lip_wave(f, t, 1.24, 1.40, 1.72, 1.15)

    # Throat swelling down as the meal settles
    f.P.add('throat_low', y=12.0 * gulp1 - 16.0 * g2)
    f.P.add('plate_front', r=4.2 * bump(t, 1.34, 1.50, 1.92), y=6.0 * g2)
    f.P.add('brow_near', y=11.0 * inhale - 9.0 * g2, r=-4.5 * inhale + 3.0 * g2)
    f.P.add('brow_far', y=7.5 * inhale - 6.5 * g2, r=3.2 * inhale - 2.2 * g2)
    eyes_look(f, inhale, dx=-1.0, dy=0.4, wide=0.10)
    settle(f, t, 1.48, 2.10, 1.05, freq=3.5, damp=6.2)
    # Satisfied eyes-shut squint on the second swallow
    blink(f, t, 1.30, 0.92)
    blink(f, t, 1.78, 0.60, delay=0.04)
    return f


def press(t):
    """Brutal heavy double-crunch slam at 0.44s and heavier 0.80s with crisp reload pop."""
    f = Frame()
    wind = hold(t, 0.0, 0.20, 0.27, 0.39)
    a = key(t, (0.0, 0.0), (0.29, 0.0), (0.37, 0.46), (0.44, 1.0), (0.49, 0.92), (0.58, 0.0), (1.50, 0.0))
    reload_pop = bump(t, 0.49, 0.61, 0.71)
    b = key(
        t,
        (0.0, 0.0),
        (0.64, 0.0),
        (0.73, 0.50),
        (0.80, 1.0),
        (0.87, 0.96),   # heavy crushing hold
        (1.14, -0.18),
        (1.34, 0.04),
        (1.50, 0.0),
    )
    bp = max(0.0, b)
    trem_a = math.sin(TAU * 22.0 * (t - 0.44)) * hold(t, 0.43, 0.445, 0.49, 0.54)
    trem_b = math.sin(TAU * 20.0 * (t - 0.80)) * hold(t, 0.79, 0.805, 0.88, 0.98)

    jaw(
        f,
        opening=0.76 * wind + 0.62 * reload_pop + 0.16 * max(0.0, -b),
        closing=1.08 * a + 1.15 * bp,
        lean=-0.95 * wind + 0.95 * a - 0.92 * reload_pop - 0.72 * bp,
        flare=0.45 * wind + 0.40 * reload_pop + 0.20 * bp,
    )
    f.P.add('back_base', y=3.6 * trem_a + 4.2 * trem_b)
    f.P.add('cheek_left_fold', r=4.4 * a + 2.0 * trem_a - 1.8 * trem_b)
    f.P.add('cheek_right_fold', r=-3.8 * bp - 2.2 * trem_b)
    f.P.add('plate_left', r=3.0 * a + 2.2 * trem_a)
    f.P.add('plate_right', r=-3.0 * bp - 2.4 * trem_b)
    f.P.add('plate_front', y=4.2 * (a + bp) + 2.8 * trem_b, r=-2.4 * a + 2.6 * bp)
    f.P.add('brow_near', r=4.4 * a - 4.8 * bp, y=5.0 * reload_pop - 7.5 * (0.7 * a + bp))
    f.P.add('brow_far', r=-3.2 * a + 3.8 * bp, y=3.5 * reload_pop - 5.5 * (0.7 * a + bp))

    tongue(
        f,
        reach=-42.0 * wind - 72.0 * a - 96.0 * bp,
        lift=-12.0 * wind - 56.0 * a - 74.0 * bp,
        curl=16.0 * reload_pop - 20.0 * a - 28.0 * bp,
        ripple=13.0 * bump(t, 0.34, 0.78, 1.24),
        phase=t * 19.0,
        bulk=1.4 * (a + bp),
        fold=0.24 * max(a, bp),
    )
    lip_wave(f, t, 0.31, 0.44, 0.60, 0.65)
    lip_wave(f, t, 0.67, 0.80, 1.06, 0.58, reverse=True)
    settle(f, t, 0.87, 1.50, 1.25, freq=4.5, damp=6.4)
    blink(f, t, 0.39, 0.72)
    blink(f, t, 0.74, 0.92)
    return f


def empty(t):
    """Comical disappointed probe, dry gag/belch, and glum yawn when nothing is consumed."""
    f = Frame()
    probe = bump(t, 0.0, 0.24, 0.48)
    gag = bump(t, 0.36, 0.52, 0.70)
    sigh = bump(t, 0.58, 0.78, 1.08)

    jaw(
        f,
        opening=0.52 * probe + 0.44 * sigh,
        closing=0.56 * gag,
        lean=0.95 * probe - 0.80 * gag + 0.35 * sigh,
    )
    tongue(
        f,
        reach=62.0 * probe - 48.0 * gag + 26.0 * sigh,
        lift=22.0 * probe - 26.0 * gag - 14.0 * sigh,
        curl=28.0 * probe - 14.0 * gag - 22.0 * sigh,
        ripple=10.0 * bump(t, 0.12, 0.50, 0.92),
        phase=t * 13.0,
    )
    # Wildly skeptical cocked brow vs drooped far brow
    quiz = bump(t, 0.20, 0.54, 1.02)
    f.P.add('brow_near', y=14.5 * quiz, r=-7.8 * quiz)
    f.P.add('brow_far', y=-7.0 * quiz, r=5.6 * quiz)
    eyes_look(f, probe, dx=-1.1, dy=0.2, wide=0.08)
    eyes_look(f, sigh, dx=0.5, dy=-0.6, wide=-0.04)
    settle(f, t, 0.54, 1.15, 0.55)
    blink(f, t, 0.52, 0.96, delay=0.075)
    return f


def power_up(t):
    """Roaring wide-gape intimidation swell with booming jaw vibrato and plate puff."""
    f = Frame()
    coil = bump(t, 0.0, 0.16, 0.32)
    roar = hold(t, 0.20, 0.42, 0.74, 1.02)
    chomp = bump(t, 0.92, 1.06, 1.26)
    vib = math.sin(TAU * 11.5 * t) * hold(t, 0.34, 0.44, 0.72, 0.86)

    jaw(
        f,
        opening=1.08 * roar + 0.05 * vib,
        closing=0.52 * coil + 0.34 * chomp,
        lean=-0.55 * roar + 0.35 * chomp,
        flare=0.72 * roar + 0.18 * vib,
    )
    f.P.add('plate_back', y=11.0 * roar + 3.0 * vib)
    f.P.add('plate_left', r=-4.5 * roar)
    f.P.add('plate_right', r=4.5 * roar)
    f.P.add('plate_front', y=-3.0 * roar + 4.0 * chomp)

    tongue(
        f,
        reach=-36.0 * coil + 22.0 * roar - 24.0 * chomp,
        lift=-18.0 * coil + 30.0 * roar + 6.0 * vib - 18.0 * chomp,
        curl=28.0 * roar - 10.0 * chomp,
        ripple=16.0 * roar,
        phase=t * 18.0,
        bulk=1.2 * coil + 2.1 * roar,
    )
    lip_wave(f, t, 0.26, 0.48, 0.92, 0.95)
    f.P.add('brow_near', y=-5.0 * coil + 11.5 * roar, r=3.5 * coil - 6.0 * roar)
    f.P.add('brow_far', y=-3.5 * coil + 8.0 * roar, r=-2.5 * coil + 4.5 * roar)
    eyes_look(f, roar, dx=-0.9, dy=0.4, wide=0.09)
    settle(f, t, 0.80, 1.40, 0.95)
    blink(f, t, 0.98, 0.65)
    return f


def hurt(t):
    """Sharp asymmetric jaw-flinch, cheek shudder, and grumpy shake-off."""
    f = Frame()
    h = key(
        t,
        (0.0, 0.0),
        (0.065, 1.0),
        (0.14, 0.72),
        (0.28, -0.22),
        (0.43, 0.08),
        (0.60, 0.0),
    )
    hp = max(0.0, h)
    shudder = math.sin(TAU * 19.0 * t) * hold(t, 0.04, 0.07, 0.24, 0.40)

    jaw(
        f,
        opening=0.22 * max(0.0, -h),
        closing=0.58 * hp,
        lean=-1.55 * h,
    )
    f.P.add('back_0', x=11.0 * hp, y=-8.0 * hp + 3.0 * shudder)
    f.P.add('back_1', x=7.0 * hp, y=-6.0 * hp)
    f.P.add('front_0', x=8.0 * hp, y=5.0 * hp)
    f.P.add('front_1', y=6.0 * hp)
    f.P.add('cheek_left', x=10.0 * hp + 3.5 * shudder)
    f.P.add('cheek_left_fold', r=6.2 * hp + 2.8 * shudder)
    f.P.add('cheek_right_fold', r=-3.5 * hp - 2.5 * shudder)
    f.P.add('brow_near', r=6.8 * hp, y=-8.5 * hp)
    f.P.add('brow_far', r=-4.8 * hp, y=-6.0 * hp)

    tongue(
        f,
        reach=-56.0 * hp + 14.0 * max(0.0, -h),
        lift=-26.0 * hp + 8.0 * shudder,
        curl=-16.0 * hp,
        ripple=12.0 * bump(t, 0.02, 0.14, 0.42),
        phase=t * 22.0,
    )
    settle(f, t, 0.11, 0.60, 1.15, freq=5.2, damp=7.8)
    blink(f, t, 0.008, 0.98)
    return f


def collapse(f, h):
    """Definitive firmly slumped-shut rock mound (~206px seal, all non-lid bone sy >= 0.77)."""
    jaw(f, closing=1.42 * h)
    tongue(
        f,
        reach=-162.0 * h,
        lift=-104.0 * h,
        curl=-24.0 * h,
        fold=0.41 * h,
    )
    # Gentle center pinch to seal stone lips cleanly while keeping rim/cavity flip-free
    for i, a in enumerate(_ARCH):
        f.P.add(f'back_{i}', y=(-4.0 * a + 4.0 * (1.0 - a)) * h)
        f.P.add(f'front_{i}', y=(3.0 * a) * h)
    f.P.add('brow_far', y=-10.0 * h, r=4.8 * h)
    f.P.add('brow_near', y=-12.0 * h, r=-4.6 * h)
    for n in ('eye_far', 'eye_near'):
        f.P.add(n + '_lid', sy=-0.97 * h)
    f.tint = (1.0 - 0.24 * h, 1.0 - 0.25 * h, 1.0 - 0.22 * h, 1.0)


def die(t):
    """Dying wide gasp -> trembling exhaustion -> heavy slumped-shut seal at 1.30s."""
    f = Frame()
    gasp = bump(t, 0.0, 0.18, 0.44)
    u = key(
        t,
        (0.0, 0.0),
        (0.22, 0.0),
        (0.46, 0.24),
        (0.86, 0.56),
        (1.12, 0.78),
        (1.30, 1.0),
        (1.38, 0.96),   # heavy stone thud micro-bounce
        (1.52, 1.0),
        (1.90, 1.0),
    )
    collapse(f, u)
    # Add dying gasp opening & weak tongue lolling early before mouth seals shut
    if gasp > 1e-4:
        jaw(f, opening=0.78 * gasp, lean=-0.65 * gasp, flare=0.42 * gasp)
        f.P.add('brow_near', y=9.0 * gasp, r=-3.8 * gasp)
        f.P.add('brow_far', y=6.5 * gasp, r=2.8 * gasp)
        cur_t = f.extra.get('tongue', {})
        tongue(
            f,
            reach=cur_t.get('reach', 0.0) + 34.0 * gasp,
            lift=cur_t.get('lift', 0.0) + 24.0 * gasp,
            curl=cur_t.get('curl', 0.0) - 12.0 * gasp,
            ripple=10.0 * gasp,
            phase=t * 14.0,
            fold=cur_t.get('fold', 0.0),
        )
    # Trembling exhaustion during descent (0.35..1.25s)
    shiver = math.sin(TAU * 7.5 * t) * hold(t, 0.34, 0.52, 1.06, 1.28)
    f.P.add('back_base', y=4.5 * shiver, r=0.65 * shiver)
    f.P.add('cheek_left_fold', r=2.0 * shiver)
    f.P.add('cheek_right_fold', r=-1.8 * shiver)

    # Dust-thud rattle when lips seal shut at 1.30s (mouth_closes)
    thud = kick(t, 1.30, 4.2, 6.8) * (1.0 - ease(seg(t, 1.70, 1.88)))
    f.P.add('plate_front', r=-3.8 * thud, y=4.5 * thud)
    f.P.add('plate_right', r=3.5 * thud)
    f.P.add('plate_left', r=-3.2 * thud)
    f.P.add('cheek_left_fold', r=3.2 * thud)
    f.P.add('cheek_right_fold', r=-3.0 * thud)
    f.P.add('front_2', y=5.0 * bump(t, 1.24, 1.33, 1.62))
    f.P.add('front_3', y=4.5 * bump(t, 1.24, 1.33, 1.62))
    return f


def revive(t):
    """Exact mirror recovery from die's sealed rock pose with awakening tremor & yawn."""
    f = Frame()
    u = 1.0 - ease(seg(t, 0.16, 1.18))
    collapse(f, u)
    tremor = math.sin(TAU * 9.0 * t) * hold(t, 0.06, 0.22, 0.52, 0.72)
    f.P.add('back_base', y=3.8 * tremor, r=0.5 * tremor)
    yawn = bump(t, 0.82, 1.18, 1.66)
    if yawn > 1e-4:
        jaw(f, opening=0.46 * yawn, lean=-0.35 * yawn)
        cur_t = f.extra.get('tongue', {})
        tongue(
            f,
            reach=cur_t.get('reach', 0.0) + 28.0 * yawn,
            lift=cur_t.get('lift', 0.0) + 18.0 * yawn,
            curl=cur_t.get('curl', 0.0) + 22.0 * yawn,
            fold=cur_t.get('fold', 0.0),
        )
        f.P.add('brow_near', y=8.0 * yawn, r=-4.0 * yawn)
        f.P.add('brow_far', y=5.0 * yawn, r=2.5 * yawn)
    blink(f, t, 1.26, 0.72)
    return f


def summon(t):
    """Stone-cracking rise-open from near-sealed pit into a cheeky hungry greeting."""
    f = Frame()
    u = 0.88 * (1.0 - ease(seg(t, 0.04, 1.05)))
    collapse(f, u)
    # Keep normal stone color quickly emerging on summon
    f.tint = (1.0 - 0.14 * u, 1.0 - 0.15 * u, 1.0 - 0.12 * u, 1.0)
    crack = math.sin(TAU * 10.5 * t) * hold(t, 0.02, 0.12, 0.45, 0.68)
    f.P.add('back_base', y=4.2 * crack, r=0.6 * crack)
    f.P.add('plate_left', r=-2.5 * crack)
    f.P.add('plate_right', r=2.5 * crack)

    greet = bump(t, 0.68, 1.04, 1.56)
    if greet > 1e-4:
        jaw(f, opening=0.48 * greet, lean=-0.45 * greet, flare=0.25 * greet)
        cur_t = f.extra.get('tongue', {})
        tongue(
            f,
            reach=cur_t.get('reach', 0.0) + 36.0 * greet,
            lift=cur_t.get('lift', 0.0) + 22.0 * greet,
            curl=cur_t.get('curl', 0.0) + 26.0 * greet,
            ripple=12.0 * greet,
            phase=t * 14.0,
            fold=cur_t.get('fold', 0.0),
        )
        f.P.add('brow_near', y=9.0 * greet, r=-4.2 * greet)
        f.P.add('brow_far', y=6.0 * greet, r=2.8 * greet)
    blink(f, t, 1.15, 0.78)
    return f


FUNCS = {n: globals()['idle' if n == 'idle_loop' else n] for n in ANIMS}
