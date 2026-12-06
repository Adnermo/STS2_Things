"""Soft buoyant sponge mass: expressive squash-and-stretch, hit-stops, water slosh,
delayed triple-crown follow-through, and volume-preserving drunken soggy topple death.
"""
import math
from rigutil import Frame, TAU, clamp, key, hold, bump, ease, seg, kick

ANIMS = {
    'idle_loop': (4.0, True),
    'attack': (1.15, False),
    'cast': (1.5, False),
    'soak': (1.35, False),
    'hurt': (0.58, False),
    'die': (1.5, False),
    'revive': (1.4, False),
    'summon': (1.2, False),
    'power_up': (1.2, False),
}

EVENTS = {
    'attack': [('slap_contact', 0.48)],
    'cast': [('spray_release', 0.64)],
    'soak': [('water_absorbed', 0.56)],
    'die': [('collapse', 1.2)],
}

# Rest-pose Spine-space coordinates (matches rigdef.py ORIGIN=(640, 1172))
BODY_REST = (26.0, 350.0)
FOOT_L_REST = (-230.0, 34.0)
FOOT_R_REST = (278.0, 28.0)


def _wave(t, phase=0.0, period=4.0):
    """Periodic wave strictly matching at t=0 and t=period."""
    return math.sin(TAU * t / period - phase)


def _body_pivot(f, x=0.0, y=0.0, r=0.0, sx=0.0, sy=0.0,
                pivot=(26.0, 0.0), foot_l_follow=0.0, foot_r_follow=0.0,
                floor_rock=False, clamp_feet_floor=True):
    """Transform `body` around a world-space pivot and carry feet cleanly with `body`'s
    exact affine matrix so continuous ankle mesh weights never fold.
    When `floor_rock=True`, lifts slightly as `|sin(r)|` so the wide base rolls across
    the floor line `y=0` rather than dipping a bottom corner underground.
    """
    sx1 = 1.0 + sx
    sy1 = 1.0 + sy
    rad = math.radians(r)
    c, s = math.cos(rad), math.sin(rad)
    m00, m01 = c * sx1, -s * sy1
    m10, m11 = s * sx1, c * sy1

    rock_y = 250.0 * (math.sqrt(s * s + 1e-4) - 1e-2) if floor_rock else 0.0
    hx = pivot[0] - BODY_REST[0]
    hy = pivot[1] - BODY_REST[1]
    bdx = hx - (m00 * hx + m01 * hy) + x
    bdy = hy - (m10 * hx + m11 * hy) + y + rock_y
    f.P.add('body', r=r, x=bdx, y=bdy, sx=sx, sy=sy)

    for fname, frest, flw in (('foot_l', FOOT_L_REST, foot_l_follow),
                              ('foot_r', FOOT_R_REST, foot_r_follow)):
        if flw <= 1e-5:
            continue
        vx = frest[0] - BODY_REST[0]
        vy = frest[1] - BODY_REST[1]
        fdx = bdx + (m00 * vx + m01 * vy) - vx
        fdy = bdy + (m10 * vx + m11 * vy) - vy
        if clamp_feet_floor and fdy < -6.0:
            fdy = -6.0 + (fdy + 6.0) * 0.2
        f.P.add(fname, r=r * flw, x=fdx * flw, y=fdy * flw, sx=sx * flw, sy=sy * flw)


def _crowns_wave(f, t, start, peak, end, amount, dir_bias=0.0, sy_amt=0.055):
    """Staggered triple-crown secondary follow-through."""
    for i, name in enumerate(('crown_l', 'crown_mid', 'crown_r')):
        lag = i * 0.048
        h = bump(t, start + lag, peak + lag, end + lag)
        sign = 1.0 if i % 2 == 0 else -1.0
        f.P.add(name, r=(sign * amount + dir_bias) * h,
                sx=-0.45 * sy_amt * h, sy=sy_amt * h)


def _crowns_kick(f, t, t0, amp, freq=2.7, damp=4.2, win_end=None, stagger=0.045, same_dir=True):
    """Elastic damped wobble rippling across crown_l -> crown_mid -> crown_r."""
    for i, name in enumerate(('crown_l', 'crown_mid', 'crown_r')):
        ti = t0 + i * stagger
        if t < ti:
            continue
        w = 1.0 if win_end is None else (1.0 - ease(seg(t, win_end - 0.16, win_end)))
        s = (1.0 if same_dir else (1.0 if i % 2 == 0 else -1.0)) * (1.0 + 0.12 * (i == 1))
        val = s * amp * kick(t, ti, freq=freq, damp=damp) * w
        f.P.add(name, r=val, sy=0.004 * abs(val))


def _env_zero(t, t0, t1, fade_in=0.06, fade_out=0.14):
    """Smooth window strictly 0 outside (t0, t1)."""
    return ease(seg(t, t0, t0 + fade_in)) * (1.0 - ease(seg(t, t1 - fade_out, t1)))


def idle(t):
    """Lively squishy buoyant sponge breathing, phase-lagged water-belly slosh,
    rhythmic arm paddling (+-9..10.5 deg), independent triple-crown anemone wiggle,
    friendly head bob, pulsing nozzle, cute asymmetric double-blink.
    """
    f = Frame()
    w = _wave(t, 0.0, 4.0)
    w2 = _wave(t, 0.55, 2.0)
    sway = _wave(t, 0.70, 4.0)

    bsx = 0.045 * w + 0.009 * w2
    bsy = -0.042 * w - 0.008 * w2
    br = 2.8 * sway
    bx = -8.0 * sway
    _body_pivot(f, x=bx, r=br, sx=bsx, sy=bsy,
                foot_l_follow=0.55, foot_r_follow=0.55, floor_rock=True)

    # Phase-lagged waterlogged belly slosh
    bw = _wave(t, 0.75, 4.0)
    bw2 = _wave(t, 1.05, 4.0)
    f.P.add('belly',
            x=12.5 * _wave(t, 1.15, 4.0),
            y=6.5 * _wave(t, 0.50, 2.0),
            sx=0.068 * bw,
            sy=-0.052 * bw2)

    # Friendly head bob & tilt trailing body breath
    f.P.add('head',
            x=-5.0 * _wave(t, 0.45, 4.0),
            y=9.5 * _wave(t, 0.85, 4.0),
            r=3.5 * _wave(t, 0.55, 4.0))

    # Cheerful rhythmic arm paddling swing (+-9.5..10.8 deg)
    ap_f = _wave(t, 0.45, 2.0)
    ap_n = _wave(t, 0.90, 2.0)
    f.P.add('arm_far', r=9.5 * ap_f, y=5.0 * _wave(t, 0.20, 2.0))
    f.P.add('arm_near', r=-10.8 * ap_n, y=5.2 * _wave(t, 0.65, 2.0))

    # Independent staggered triple-crown anemone wiggle (+-6.5..8.0 deg)
    for name, amp, ph in (
        ('crown_l', 6.8, 0.35),
        ('crown_mid', 8.0, 1.15),
        ('crown_r', 7.2, 2.05),
    ):
        cw = _wave(t, ph, 4.0) + 0.28 * _wave(t, ph * 1.4, 2.0)
        f.P.add(name, r=amp * cw, sx=-0.015 * cw, sy=0.024 * cw)

    # Pulsing puckered nozzle
    nw = _wave(t, 0.40, 2.0)
    f.P.add('nozzle', x=-4.0 * nw, sx=0.075 * nw, sy=-0.055 * nw)

    # Cute asymmetric double-blink
    bl_f = bump(t, 1.62, 1.71, 1.88) + 0.78 * bump(t, 1.98, 2.05, 2.20)
    bl_n = bump(t, 1.65, 1.74, 1.91) + 0.78 * bump(t, 2.01, 2.08, 2.23)
    f.P.add('eye_far', sy=-0.68 * bl_f, sx=0.08 * bl_f)
    f.P.add('eye_near', sy=-0.72 * bl_n, sx=0.08 * bl_n)
    return f


def attack(t):
    """slap_contact @ 0.48s: rubbery crouch lean-back -> forward-left lunge & double slap
    with 3-frame hit-stop (0.48..0.53s) -> juicy elastic belly slosh & crown wobble.
    """
    f = Frame()
    wind = hold(t, 0.0, 0.24, 0.30, 0.44)
    rush = bump(t, 0.28, 0.40, 0.49)
    # 3-frame hit-stop plateau at 0.48..0.53s
    hit = key(t, (0.0, 0.0), (0.30, 0.0), (0.48, 1.0), (0.53, 1.0),
              (0.75, -0.18), (0.94, 0.07), (1.15, 0.0))
    slosh_env = _env_zero(t, 0.48, 1.15, 0.03, 0.16)
    slosh = kick(t, 0.48, freq=2.6, damp=3.6) * slosh_env

    bx = 46.0 * wind - 142.0 * hit
    by = 18.0 * rush
    br = -10.0 * wind + 13.5 * hit + 3.0 * slosh
    bsx = 0.082 * wind - 0.045 * rush + 0.078 * hit + 0.024 * slosh
    bsy = -0.090 * wind + 0.055 * rush - 0.068 * hit - 0.022 * slosh
    # High affine foot follow during lunge keeps continuous ankle mesh 100% fold-free!
    _body_pivot(f, x=bx, y=by, r=br, sx=bsx, sy=bsy,
                pivot=(26.0, 0.0), foot_l_follow=0.92, foot_r_follow=0.92,
                floor_rock=True, clamp_feet_floor=False)

    # Extra crisp stride lift on trailing foot_r during the forward-left surge
    stride_r = bump(t, 0.28, 0.47, 0.72)
    f.P.add('foot_l', x=-8.0 * hit)
    f.P.add('foot_r', x=10.0 * hit, y=22.0 * stride_r, r=10.0 * stride_r)

    # Head commits into slap
    f.P.add('head',
            x=12.0 * wind - 26.0 * hit,
            y=-10.0 * wind + 8.0 * rush - 4.0 * hit,
            r=-6.5 * wind + 9.0 * hit)

    # Delayed elastic water-belly slosh
    b_surge = key(t, (0.0, 0.0), (0.28, 0.25), (0.48, -0.20), (0.58, 1.0),
                  (0.78, -0.45), (0.96, 0.18), (1.15, 0.0))
    f.P.add('belly',
            x=18.0 * wind - 26.0 * b_surge,
            y=-8.0 * wind + 10.0 * slosh,
            sx=0.055 * wind + 0.095 * b_surge,
            sy=-0.045 * wind - 0.065 * b_surge)

    # Sweeping double-slap arms (negative r sweeps UP/LEFT toward player)
    arm_f = key(t, (0.0, 0.0), (0.25, -0.58), (0.31, -0.60),
                (0.48, 1.0), (0.53, 1.0), (0.76, -0.22), (0.96, 0.08), (1.15, 0.0))
    arm_n = key(t, (0.0, 0.0), (0.27, -0.62), (0.33, -0.56),
                (0.49, 1.0), (0.54, 1.0), (0.79, -0.25), (0.98, 0.08), (1.15, 0.0))
    f.P.add('arm_far', r=-34.0 * arm_f, x=-30.0 * arm_f, y=22.0 * arm_f)
    f.P.add('arm_near', r=-34.0 * arm_n, x=-32.0 * arm_n, y=18.0 * arm_n)

    # Puckered nozzle during windup, burst flare on slap
    f.P.add('nozzle',
            x=6.0 * wind - 12.0 * hit,
            sx=-0.08 * wind + 0.12 * hit,
            sy=0.06 * wind - 0.05 * hit)
    squint = 0.42 * wind + 0.36 * bump(t, 0.44, 0.50, 0.68)
    f.P.add('eye_far', sy=-squint, sx=0.06 * squint)
    f.P.add('eye_near', sy=-1.08 * squint, sx=0.06 * squint)

    # Crowns trail back on windup then whip forward & wobble after impact
    _crowns_wave(f, t, 0.04, 0.25, 0.46, 3.0, dir_bias=-9.0, sy_amt=0.03)
    _crowns_wave(f, t, 0.36, 0.56, 0.84, 3.5, dir_bias=12.5, sy_amt=0.065)
    _crowns_kick(f, t, 0.52, 8.5, freq=2.8, damp=4.2, win_end=1.15, stagger=0.04)
    return f


def soak(t):
    """water_absorbed @ 0.56s: deep thirsty squat puckering nozzle & hugging arms ->
    gulping suction wave at 0.56s -> plump bouncy inflated belly/body swell!
    """
    f = Frame()
    crouch = hold(t, 0.0, 0.24, 0.36, 0.58)
    gulp = bump(t, 0.28, 0.56, 0.80)
    suck_pulse = math.sin(TAU * 6.5 * t) * bump(t, 0.24, 0.48, 0.64)
    swell = key(t, (0.0, 0.0), (0.38, 0.0), (0.64, 1.0), (0.82, 0.90),
                (1.04, -0.14), (1.20, 0.05), (1.35, 0.0))
    jiggle = kick(t, 0.56, freq=3.2, damp=3.9) * _env_zero(t, 0.56, 1.35, 0.04, 0.16)

    br = 6.2 * crouch - 4.2 * swell + 2.2 * jiggle
    bsx = 0.092 * crouch + 0.098 * swell + 0.025 * jiggle
    bsy = -0.115 * crouch + 0.100 * swell - 0.022 * jiggle
    _body_pivot(f, x=-10.0 * crouch + 6.0 * swell, r=br, sx=bsx, sy=bsy,
                pivot=(26.0, 0.0), foot_l_follow=0.72, foot_r_follow=0.72,
                floor_rock=True)

    # Plump inflated water belly with buoyant slosh
    f.P.add('belly',
            y=-14.0 * crouch + 14.0 * swell + 8.0 * jiggle,
            sx=-0.04 * crouch + 0.165 * swell + 0.042 * jiggle,
            sy=0.03 * crouch + 0.132 * swell - 0.036 * jiggle)

    # Head dips to drink, lifts happily as sponge fills
    f.P.add('head',
            x=-12.0 * crouch + 6.0 * swell,
            y=-18.0 * crouch + 18.0 * swell,
            r=5.8 * crouch - 4.8 * swell)

    # Volume-preserving puckered suction nozzle (min_area safely >= 0.90)
    f.P.add('nozzle',
            x=-16.0 * gulp + 5.0 * suck_pulse,
            y=-6.0 * crouch + 4.0 * swell,
            sx=0.14 * gulp + 0.05 * suck_pulse,
            sy=-0.12 * gulp - 0.04 * suck_pulse)

    # Happy squinting eyes during gulp & plump satisfaction
    sq = 0.60 * bump(t, 0.26, 0.58, 1.02)
    f.P.add('eye_far', sy=-sq, sx=0.09 * sq)
    f.P.add('eye_near', sy=-1.06 * sq, sx=0.09 * sq)

    # Arms hug inward during squat, then pushed proudly outward by plump belly
    f.P.add('arm_far', r=20.0 * crouch - 22.0 * swell, x=16.0 * crouch - 12.0 * swell)
    f.P.add('arm_near', r=-20.0 * crouch + 22.0 * swell, x=-16.0 * crouch + 14.0 * swell)

    # Crowns pinch slightly inward while drinking, then puff up & shudder happily
    for i, (name, base_dir) in enumerate((('crown_l', -1.0), ('crown_mid', 0.0), ('crown_r', 1.0))):
        lag = i * 0.042
        ch = bump(t, 0.04 + lag, 0.30 + lag, 0.56 + lag)
        sh = bump(t, 0.44 + lag, 0.72 + lag, 1.24 + lag)
        shudder = 4.5 * math.sin(TAU * 7.0 * (t - lag)) * bump(t, 0.52 + lag, 0.72 + lag, 1.06 + lag)
        f.P.add(name,
                r=base_dir * (8.0 * ch - 10.5 * sh) + shudder,
                sx=-0.03 * ch + 0.055 * sh,
                sy=-0.03 * ch + 0.105 * sh)
    return f


def cast(t):
    """spray_release @ 0.64s: deep inflating inhale tilting back -> tight violent abdominal
    squeeze shooting pressurized water jet at 0.64s -> sustained kickback jitter -> recovery.
    """
    f = Frame()
    inhale = hold(t, 0.0, 0.36, 0.47, 0.62)
    squeeze = key(t, (0.0, 0.0), (0.48, 0.0), (0.64, 1.0), (0.90, 0.88),
                  (1.14, -0.16), (1.32, 0.06), (1.50, 0.0))
    recoil = hold(t, 0.60, 0.68, 0.90, 1.22)
    jet_env = hold(t, 0.62, 0.67, 0.89, 1.02)
    jitter = math.sin(TAU * 13.5 * t) * jet_env
    jitter2 = math.sin(TAU * 13.5 * t - 1.1) * jet_env
    tired = bump(t, 0.96, 1.16, 1.48)

    bx = 26.0 * inhale + 58.0 * recoil + 6.5 * jitter
    br = -10.5 * inhale + 8.5 * bump(t, 0.48, 0.61, 0.72) - 9.0 * recoil + 1.8 * jitter + 4.2 * tired
    bsx = 0.085 * inhale + 0.090 * squeeze + 0.018 * jitter + 0.032 * tired
    bsy = 0.098 * inhale - 0.118 * squeeze - 0.016 * jitter - 0.038 * tired
    _body_pivot(f, x=bx, r=br, sx=bsx, sy=bsy,
                pivot=(26.0, 0.0), foot_l_follow=0.80, foot_r_follow=0.80,
                floor_rock=True)

    # Belly balloons on inhale, then squeezes narrow-tall violently during spray (min_area >= 0.92!)
    f.P.add('belly',
            x=12.0 * inhale - 16.0 * squeeze + 5.0 * jitter2,
            y=10.0 * inhale + 8.0 * squeeze,
            sx=0.148 * inhale - 0.128 * squeeze - 0.022 * jitter2,
            sy=0.118 * inhale + 0.068 * squeeze + 0.020 * jitter2)

    # Head tilts back inhaling, pushes forward into pressurized nozzle spray
    f.P.add('head',
            x=10.0 * inhale - 28.0 * squeeze + 5.0 * jitter,
            y=16.0 * inhale - 6.0 * squeeze,
            r=-7.0 * inhale + 5.5 * squeeze + 2.5 * jitter)

    # Nozzle pinches shut tightly during charge, then flares huge like a firehose trumpet!
    f.P.add('nozzle',
            x=8.0 * inhale - 24.0 * squeeze + 5.5 * jitter,
            sx=-0.09 * inhale + 0.28 * squeeze + 0.055 * jitter,
            sy=0.05 * inhale + 0.22 * squeeze - 0.045 * jitter2)

    sq = 0.48 * inhale + 0.56 * recoil + 0.22 * tired
    f.P.add('eye_far', sy=-clamp(sq, 0.0, 0.72), sx=0.07 * sq)
    f.P.add('eye_near', sy=-clamp(sq * 1.06, 0.0, 0.75), sx=0.07 * sq)

    # Arms raise wide on inhale, clamp/brace tight against sides during pressurized recoil
    f.P.add('arm_far', r=-20.0 * inhale + 18.0 * squeeze + 5.5 * jitter,
            x=-10.0 * inhale + 14.0 * squeeze)
    f.P.add('arm_near', r=20.0 * inhale - 18.0 * squeeze - 5.5 * jitter,
            x=10.0 * inhale - 14.0 * squeeze)

    # Crowns stream backward under jet recoil with lively flutter
    for i, name in enumerate(('crown_l', 'crown_mid', 'crown_r')):
        lag = i * 0.04
        flut = 6.8 * math.sin(TAU * 11.0 * (t - lag)) * jet_env
        f.P.add(name,
                r=-6.5 * inhale - 13.0 * recoil + flut + 5.5 * tired * (1 if i == 0 else -1),
                sx=-0.03 * squeeze,
                sy=0.06 * inhale + 0.055 * squeeze)
    return f


def hurt(t):
    """Full-body gelatinous jello spring recoil."""
    f = Frame()
    imp = key(t, (0.0, 0.0), (0.075, 1.0), (0.16, 0.55), (0.29, -0.28),
              (0.41, 0.12), (0.50, -0.04), (0.58, 0.0))
    jello = kick(t, 0.05, freq=4.2, damp=5.0) * _env_zero(t, 0.04, 0.58, 0.03, 0.12)

    _body_pivot(f,
                x=64.0 * imp,
                r=-12.0 * imp + 3.5 * jello,
                sx=-0.088 * imp + 0.042 * jello,
                sy=0.092 * imp - 0.040 * jello,
                pivot=(26.0, 0.0), foot_l_follow=0.80, foot_r_follow=0.80,
                floor_rock=True)

    bj = kick(t, 0.085, freq=4.0, damp=4.5) * _env_zero(t, 0.06, 0.58, 0.03, 0.12)
    f.P.add('belly', x=22.0 * imp - 18.0 * bj, sx=-0.06 * imp + 0.075 * bj, sy=0.065 * imp - 0.065 * bj)
    f.P.add('head', x=16.0 * imp, y=8.0 * imp, r=-10.0 * imp + 5.0 * jello)
    f.P.add('nozzle', sx=-0.05 * imp, sy=0.14 * imp)

    wince = bump(t, 0.01, 0.09, 0.34)
    pop = bump(t, 0.28, 0.39, 0.56)
    f.P.add('eye_far', sy=-0.68 * wince + 0.10 * pop, sx=0.08 * wince)
    f.P.add('eye_near', sy=-0.72 * wince + 0.10 * pop, sx=0.08 * wince)

    f.P.add('arm_far', r=-24.0 * imp + 10.0 * bj, y=14.0 * imp)
    f.P.add('arm_near', r=22.0 * imp - 10.0 * bj, y=14.0 * imp)

    _crowns_kick(f, t, 0.02, 13.5, freq=3.8, damp=4.8, win_end=0.58, stagger=0.032, same_dir=True)
    return f


def _slump_pose(f, u, pre_r=0.0, pre_x=0.0, pre_sx=0.0, pre_sy=0.0,
                wobble=0.0, thud_sq=0.0, stagger_u=None):
    """Unified affine body+feet slump pose (`u` in 0..1) so ankles are 100% locked
    throughout the entire lean -> topple -> settle transition (ZERO triangle folds!).

    STRICT ANTI-PANCAKE: body & feet stay at sx <= 1.11, sy >= 0.82 (min_sy >= 0.76,
    sx*sy >= 0.91 >= 0.85), round porous silhouette 100% preserved!
    Keels back-right (-72 deg) centered near x=0 resting softly on the floor line y~0,
    with shut-eyed face & nozzle clearly readable facing upward and `foot_l` tipped limp in air.
    """
    h = ease(u)
    r = -78.0 * h + wobble + pre_r
    sx = 0.085 * h + 0.030 * thud_sq + pre_sx
    sy = -0.145 * h - 0.035 * thud_sq + pre_sy

    # Exact smooth roll-onto-side centering trajectory around right sole corner
    # Keeps fallen sponge dead-centered over x=0 and resting solidly on floor line y~0!
    rad = math.radians(r)
    s_abs = math.sqrt(math.sin(rad) ** 2 + 1e-4) - 1e-2
    bx = -595.0 * h + pre_x
    by = 158.0 * h + 210.0 * s_abs * (1.0 - h) - 10.0 * thud_sq
    px = 26.0 + (FOOT_R_REST[0] - 26.0) * h
    py = FOOT_R_REST[1] * h

    _body_pivot(f, x=bx, y=by, r=r, sx=sx, sy=sy,
                pivot=(px, py),
                foot_l_follow=1.0, foot_r_follow=1.0,
                clamp_feet_floor=False)

    # Gentle soggy belly sag (world body*belly sy = 0.855*0.935 = 0.799 >= 0.76!)
    f.P.add('belly',
            x=18.0 * h, y=-10.0 * h,
            sx=0.08 * h + 0.04 * thud_sq,
            sy=-0.065 * h - 0.03 * thud_sq)

    # Drooping head, slack nozzle, eyes shut tight
    f.P.add('head', x=8.0 * h, y=-10.0 * h, r=-13.0 * h + 0.45 * wobble)
    f.P.add('nozzle', sx=-0.04 * h, sy=0.06 * h, r=-6.0 * h)
    f.P.add('eye_far', sy=-0.78 * h, sx=0.09 * h)
    f.P.add('eye_near', sy=-0.80 * h, sx=0.09 * h)

    # Arms splay limp sideways
    f.P.add('arm_far', r=18.0 * h - 0.55 * wobble, x=8.0 * h, y=-10.0 * h)
    f.P.add('arm_near', r=20.0 * h + 0.45 * wobble, x=10.0 * h, y=-12.0 * h)

    # Triple crowns flop limp sideways with staggered lag
    for i, (name, flop_r) in enumerate((
        ('crown_l', -15.0),
        ('crown_mid', -18.0),
        ('crown_r', -14.0),
    )):
        cu = ease(stagger_u[i]) if stagger_u is not None else h
        f.P.add(name, r=flop_r * cu + 0.7 * wobble * (1.0 + 0.1 * i),
                sx=0.03 * cu, sy=-0.045 * cu)

    # Dim soggy wet tint
    f.tint = (1.0 - 0.24 * h, 1.0 - 0.21 * h, 1.0 - 0.16 * h, 1.0)


def die(t):
    """collapse @ 1.20s (dur 1.50s): startled gasp & lean back (0..0.24s) ->
    unsteady waterlogged sway left (0.24..0.58s) -> heavy limp drunken keel-over right ->
    floor thud & soggy settle wobble (1.16..1.50s). Zero pancake flattening!
    """
    f = Frame()
    gasp = bump(t, 0.0, 0.13, 0.30)
    sway_l = bump(t, 0.18, 0.42, 0.68)
    fall_raw = seg(t, 0.54, 1.20)
    u_fall = clamp(fall_raw * fall_raw * (1.75 - 0.75 * fall_raw))
    thud_wobble = 6.5 * kick(t, 1.18, freq=3.3, damp=5.5) * (1.0 - ease(seg(t, 1.38, 1.50)))
    thud_sq = bump(t, 1.14, 1.22, 1.38)

    stag = (
        clamp(seg(t, 0.56, 1.24)),
        clamp(seg(t, 0.61, 1.28)),
        clamp(seg(t, 0.65, 1.32)),
    )

    pre_fade = 1.0 - ease(seg(t, 0.52, 0.72))
    pre_r = (-10.0 * gasp + 14.5 * sway_l) * pre_fade
    pre_x = (24.0 * gasp - 38.0 * sway_l) * pre_fade
    pre_sx = (-0.045 * gasp + 0.045 * sway_l) * pre_fade
    pre_sy = (0.055 * gasp - 0.045 * sway_l) * pre_fade

    _slump_pose(f, u_fall, pre_r=pre_r, pre_x=pre_x, pre_sx=pre_sx, pre_sy=pre_sy,
                wobble=thud_wobble, thud_sq=thud_sq, stagger_u=stag)

    if pre_fade > 1e-5:
        f.P.add('head', r=(-7.0 * gasp + 8.0 * sway_l) * pre_fade, y=10.0 * gasp * pre_fade)
        f.P.add('belly', x=(10.0 * gasp - 18.0 * sway_l) * pre_fade)
        f.P.add('nozzle', sy=0.14 * gasp * pre_fade, sx=-0.06 * gasp * pre_fade)
        f.P.add('arm_far', r=(-22.0 * gasp - 12.0 * sway_l) * pre_fade, y=14.0 * gasp * pre_fade)
        f.P.add('arm_near', r=(20.0 * gasp - 14.0 * sway_l) * pre_fade, y=12.0 * gasp * pre_fade)
        f.P.add('eye_far', sy=(0.14 * gasp - 0.36 * sway_l) * pre_fade)
        f.P.add('eye_near', sy=(0.14 * gasp - 0.40 * sway_l) * pre_fade)
        for i, name in enumerate(('crown_l', 'crown_mid', 'crown_r')):
            f.P.add(name, r=(-9.0 * gasp + 11.0 * sway_l) * pre_fade * (1.0 + 0.1 * i))
    return f


def revive(t):
    """Exact match to `die(1.50)` at t=0 -> groggy quiver -> heave upright with elastic overshoot."""
    f = Frame()
    u = 1.0 - ease(seg(t, 0.22, 1.04))
    quiver = 3.2 * math.sin(TAU * 7.5 * t) * bump(t, 0.08, 0.22, 0.38)
    over = key(t, (0.0, 0.0), (0.86, 0.0), (1.06, 1.0), (1.23, -0.32), (1.40, 0.0))

    _slump_pose(f, u,
                pre_r=7.5 * over, pre_x=-14.0 * over,
                pre_sx=-0.035 * over, pre_sy=0.042 * over,
                wobble=quiver)

    if abs(over) > 1e-5:
        f.P.add('belly', x=-12.0 * over, sx=0.04 * over, sy=-0.03 * over)
        f.P.add('arm_far', r=-14.0 * over)
        f.P.add('arm_near', r=12.0 * over)
        for i, name in enumerate(('crown_l', 'crown_mid', 'crown_r')):
            f.P.add(name, r=9.0 * over * (1.0 + 0.1 * i))
    return f


def summon(t):
    """Plopping elastic drop & multi-bounce entry."""
    f = Frame()
    y_drop = key(t, (0.0, 138.0), (0.14, 92.0), (0.26, 0.0),
                 (0.38, 34.0), (0.49, 48.0), (0.61, 22.0), (0.71, 0.0),
                 (0.84, 8.0), (0.96, 0.0), (1.20, 0.0))
    sq = key(t, (0.0, 1.0), (0.20, 0.90), (0.29, -1.0),
             (0.49, 0.45), (0.73, -0.45), (0.93, 0.18), (1.08, -0.06), (1.20, 0.0))
    air = clamp(y_drop / 40.0)

    bsx = -0.085 * sq if sq > 0 else -0.125 * sq
    bsy = 0.095 * sq if sq > 0 else 0.138 * sq
    _body_pivot(f, y=y_drop, sx=bsx, sy=bsy,
                pivot=(26.0, 0.0),
                foot_l_follow=0.80 + 0.20 * air,
                foot_r_follow=0.80 + 0.20 * air,
                clamp_feet_floor=(air < 0.05))

    f.P.add('belly', y=-10.0 * max(0.0, -sq),
            sx=0.095 * max(0.0, -sq) - 0.04 * max(0.0, sq),
            sy=-0.065 * max(0.0, -sq) + 0.045 * max(0.0, sq))
    f.P.add('head', y=8.0 * sq, r=3.0 * bump(t, 0.24, 0.34, 0.55))
    f.P.add('arm_far', r=-18.0 * air + 16.0 * max(0.0, -sq))
    f.P.add('arm_near', r=18.0 * air - 16.0 * max(0.0, -sq))
    f.P.add('nozzle', sx=0.10 * max(0.0, -sq), sy=-0.07 * max(0.0, -sq))
    bl = bump(t, 0.24, 0.31, 0.46)
    f.P.add('eye_far', sy=-0.55 * bl)
    f.P.add('eye_near', sy=-0.58 * bl)

    _crowns_kick(f, t, 0.25, 11.5, freq=2.8, damp=3.4, win_end=1.20, stagger=0.045, same_dir=False)
    return f


def power_up(t):
    """Bouncy triumphant chest-out sponge inflation & cheerful double-pump."""
    f = Frame()
    crouch = bump(t, 0.0, 0.20, 0.42)
    hop = bump(t, 0.26, 0.48, 0.72)
    rise = key(t, (0.0, 0.0), (0.24, 0.0), (0.48, 1.0), (0.72, 0.88),
               (0.95, -0.14), (1.20, 0.0))
    vib = math.sin(TAU * 8.5 * t) * bump(t, 0.36, 0.58, 0.88)

    _body_pivot(f,
                y=28.0 * hop,
                r=5.0 * crouch - 6.0 * rise + 1.5 * vib,
                sx=0.075 * crouch + 0.095 * rise + 0.014 * vib,
                sy=-0.088 * crouch + 0.105 * rise - 0.012 * vib,
                pivot=(26.0, 0.0),
                foot_l_follow=0.78 + 0.22 * hop,
                foot_r_follow=0.78 + 0.22 * hop,
                floor_rock=True,
                clamp_feet_floor=(hop < 0.05))

    f.P.add('belly', sx=0.135 * rise + 0.02 * vib, sy=0.11 * rise, y=10.0 * rise)
    f.P.add('head', y=-10.0 * crouch + 16.0 * rise, r=4.0 * crouch - 5.5 * rise)
    f.P.add('nozzle', x=-8.0 * rise, sx=0.14 * rise, sy=0.08 * rise)
    f.P.add('arm_far', r=16.0 * crouch - 26.0 * rise - 4.5 * vib, y=14.0 * rise)
    f.P.add('arm_near', r=-16.0 * crouch + 26.0 * rise + 4.5 * vib, y=14.0 * rise)
    f.P.add('eye_far', sy=-0.38 * rise)
    f.P.add('eye_near', sy=-0.42 * rise)

    for i, (name, fan) in enumerate((('crown_l', 9.0), ('crown_mid', 0.0), ('crown_r', -9.0))):
        lag = i * 0.035
        rh = bump(t, 0.26 + lag, 0.56 + lag, 1.12 + lag)
        f.P.add(name, r=fan * rh + 4.0 * vib * (1 if i % 2 == 0 else -1),
                sx=0.04 * rh, sy=0.095 * rh)
    return f


FUNCS = {
    'idle_loop': idle,
    'attack': attack,
    'cast': cast,
    'soak': soak,
    'hurt': hurt,
    'die': die,
    'revive': revive,
    'summon': summon,
    'power_up': power_up,
}
