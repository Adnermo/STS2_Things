"""V3 Water Sponge choreography: grounded planted feet, zero cheap whole-body
slide/rotate/balloon tricks, expressive internal soft-body shear, water-belly
slosh, independent 3-chimney articulation, and upright wrung-dry cough-to-wilt death.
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


def _wave(t, phase=0.0, period=4.0):
    """Periodic sine wave strictly matching at t=0 and t=period."""
    return math.sin(TAU * t / period - phase)


def _env_zero(t, t0, t1, fade_in=0.05, fade_out=0.14):
    """Smooth window strictly 0 outside (t0, t1)."""
    return ease(seg(t, t0, t0 + fade_in)) * (1.0 - ease(seg(t, t1 - fade_out, t1)))


def _crowns_kick(f, t, t0, amp, x_amp=0.0, freq=2.8, damp=4.0,
                 win_end=None, stagger=0.045, same_dir=True):
    """Staggered damped ripple traveling crown_l -> crown_mid -> crown_r."""
    for i, name in enumerate(('crown_l', 'crown_mid', 'crown_r')):
        ti = t0 + i * stagger
        if t < ti:
            continue
        w = 1.0 if win_end is None else (1.0 - ease(seg(t, win_end - 0.16, win_end)))
        s = (1.0 if same_dir else (1.0 if i % 2 == 0 else -1.0)) * (1.0 + 0.14 * (i == 1))
        kval = kick(t, ti, freq=freq, damp=damp) * w
        f.P.add(name,
                r=s * amp * kval,
                x=-s * x_amp * kval,
                sy=0.0032 * abs(s * amp * kval))


def idle(t):
    """Grounded porous breathing: feet anchored on y=0, subtle torso breath,
    heavy phase-lagged water-belly slosh, horizontal upper shear, lively alternating
    arm paddle, independent 3-chimney anemone sway, pulsing nozzle, cute double-blink.
    """
    f = Frame()
    w = _wave(t, 0.0, 4.0)
    w2 = _wave(t, 0.55, 2.0)
    sway = _wave(t, 0.70, 4.0)

    # Subtle grounded torso (dx_span ~ 7px, |r| <= 1.8 deg, ds <= 0.025)
    f.P.add('body',
            x=-3.6 * sway,
            y=-4.0 * w - 1.2 * w2,
            r=1.8 * sway,
            sx=0.021 * w + 0.004 * w2,
            sy=-0.020 * w - 0.004 * w2)

    # Heavy phase-lagged waterlogged belly slosh inside stationary sponge walls
    bw = _wave(t, 0.80, 4.0)
    bw2 = _wave(t, 1.15, 4.0)
    f.P.add('belly',
            x=18.5 * _wave(t, 1.20, 4.0),
            y=8.0 * _wave(t, 0.50, 2.0),
            r=3.4 * _wave(t, 1.25, 4.0),
            sx=0.072 * bw,
            sy=-0.056 * bw2)

    # Friendly head bob & soft horizontal shear trailing body breath
    f.P.add('head',
            x=-9.5 * _wave(t, 0.45, 4.0),
            y=12.0 * _wave(t, 0.85, 4.0),
            r=4.6 * _wave(t, 0.55, 4.0))

    # Cheerful alternating arm paddling
    ap_f = _wave(t, 0.40, 2.0)
    ap_n = _wave(t, 0.95, 2.0)
    f.P.add('arm_far', r=13.5 * ap_f, x=4.0 * ap_f, y=7.0 * _wave(t, 0.15, 2.0))
    f.P.add('arm_near', r=-14.5 * ap_n, x=-4.0 * ap_n, y=7.5 * _wave(t, 0.65, 2.0))

    # Independent staggered triple-crown anemone sway
    for name, amp, xamp, ph in (
        ('crown_l', 10.5, 8.5, 0.30),
        ('crown_mid', 12.2, 10.5, 1.18),
        ('crown_r', 11.0, 9.0, 2.12),
    ):
        cw = _wave(t, ph, 4.0) + 0.28 * _wave(t, ph * 1.4, 2.0)
        f.P.add(name, r=amp * cw, x=-xamp * cw, y=4.0 * _wave(t, ph + 0.6, 2.0),
                sx=-0.020 * cw, sy=0.032 * cw)

    # Pulsing puckered nozzle
    nw = _wave(t, 0.40, 2.0)
    f.P.add('nozzle', x=-7.5 * nw, sx=0.090 * nw, sy=-0.068 * nw)

    # Cute asymmetric double-blink
    bl_f = bump(t, 1.62, 1.71, 1.88) + 0.80 * bump(t, 1.98, 2.05, 2.20)
    bl_n = bump(t, 1.65, 1.74, 1.91) + 0.80 * bump(t, 2.01, 2.08, 2.23)
    f.P.add('eye_far', sy=-0.72 * bl_f, sx=0.08 * bl_f)
    f.P.add('eye_near', sy=-0.76 * bl_n, sx=0.08 * bl_n)
    return f


def attack(t):
    """slap_contact @ 0.48s (dur 1.15s): anchored porous shear windup -> explosive
    upper-body & double-arm wet slap with 3-frame hit-stop (0.48..0.53s) ->
    delayed heavy water-belly slosh & triple-crown whip ripple.
    Strict limits: body dx_span <= 52px (<=60), |r| <= 5.8 (<=7), ds <= 0.036 (<=0.045).
    """
    f = Frame()
    wind = hold(t, 0.0, 0.23, 0.29, 0.43)
    rush = bump(t, 0.27, 0.39, 0.48)
    hit = key(t, (0.0, 0.0), (0.29, 0.0), (0.48, 1.0), (0.53, 1.0),
              (0.75, -0.18), (0.94, 0.07), (1.15, 0.0))
    slosh_env = _env_zero(t, 0.48, 1.15, 0.03, 0.16)
    slosh = kick(t, 0.48, freq=2.7, damp=3.6) * slosh_env

    # Compact grounded body shift — power lives in internal shear & arm whip!
    bx = clamp(15.0 * wind - 33.0 * hit, -35.0, 17.0)
    by = -10.0 * wind + 8.0 * rush - 6.0 * hit
    br = clamp(-4.2 * wind + 5.6 * hit + 1.4 * slosh, -6.0, 6.2)
    bsx = clamp(0.030 * wind - 0.018 * rush + 0.032 * hit + 0.010 * slosh, -0.038, 0.038)
    bsy = clamp(-0.032 * wind + 0.022 * rush - 0.030 * hit - 0.010 * slosh, -0.038, 0.038)
    f.P.add('body', x=bx, y=by, r=br, sx=bsx, sy=bsy)

    # Tiny natural stance pivot only (feet feel genuinely anchored on y=0!)
    pivot_r = bump(t, 0.30, 0.49, 0.72)
    f.P.add('foot_l', x=-3.0 * hit, r=2.6 * hit)
    f.P.add('foot_r', x=-5.5 * pivot_r, y=4.5 * pivot_r, r=4.8 * pivot_r)

    # Strong horizontal upper-body shear drives the slap silhouette!
    f.P.add('head',
            x=26.0 * wind - 42.0 * hit + 6.0 * slosh,
            y=-14.0 * wind + 10.0 * rush - 10.0 * hit,
            r=-9.5 * wind + 13.5 * hit + 3.0 * slosh)

    # Heavy delayed water-belly momentum slam crashing forward 0.08s after slap
    b_surge = key(t, (0.0, 0.0), (0.27, -0.55), (0.47, 0.15), (0.57, 1.0),
                  (0.77, -0.48), (0.96, 0.19), (1.15, 0.0))
    f.P.add('belly',
            x=-36.0 * b_surge,
            y=-12.0 * wind + 14.0 * slosh,
            r=7.5 * b_surge,
            sx=0.055 * wind + 0.115 * b_surge,
            sy=-0.045 * wind - 0.075 * b_surge)

    # Sweeping double-arm wet slap (negative r sweeps UP/LEFT toward player)
    arm_f = key(t, (0.0, 0.0), (0.24, -0.62), (0.30, -0.64),
                (0.48, 1.0), (0.53, 1.0), (0.76, -0.24), (0.96, 0.08), (1.15, 0.0))
    arm_n = key(t, (0.0, 0.0), (0.26, -0.68), (0.32, -0.62),
                (0.49, 1.0), (0.54, 1.0), (0.79, -0.26), (0.98, 0.08), (1.15, 0.0))
    f.P.add('arm_far', r=-44.0 * arm_f, x=-34.0 * arm_f, y=28.0 * arm_f)
    f.P.add('arm_near', r=-46.0 * arm_n, x=-42.0 * arm_n, y=24.0 * arm_n)

    # Nozzle pinches back during windup, spits wide forward on impact
    f.P.add('nozzle',
            x=10.0 * wind - 22.0 * hit,
            y=-4.0 * hit,
            sx=-0.10 * wind + 0.16 * hit,
            sy=0.07 * wind + 0.06 * hit)
    squint = 0.46 * wind + 0.40 * bump(t, 0.43, 0.50, 0.68)
    f.P.add('eye_far', sy=-squint, sx=0.07 * squint)
    f.P.add('eye_near', sy=-1.06 * squint, sx=0.07 * squint)

    # Triple chimneys lag far back on windup, whip forward-left on slap & wobble
    for i, name in enumerate(('crown_l', 'crown_mid', 'crown_r')):
        lag = i * 0.044
        wb = bump(t, 0.02 + lag, 0.24 + lag, 0.44 + lag)
        wh = bump(t, 0.34 + lag, 0.54 + lag, 0.82 + lag)
        f.P.add(name,
                r=-17.0 * wb + 22.0 * wh,
                x=22.0 * wb - 28.0 * wh,
                y=-6.0 * wb + 8.0 * wh,
                sx=-0.03 * wh, sy=0.075 * wh)
    _crowns_kick(f, t, 0.52, 11.5, x_amp=10.0, freq=2.9, damp=4.0, win_end=1.15, stagger=0.042)
    return f


def soak(t):
    """water_absorbed @ 0.56s (dur 1.35s): planted feet; head dips drinking with rapid
    pulsing suction nozzle, arms squeeze inward then get pushed wide as belly swells plump,
    three chimneys pinch inward then puff & ripple happily!
    """
    f = Frame()
    crouch = hold(t, 0.0, 0.24, 0.36, 0.58)
    gulp = bump(t, 0.26, 0.56, 0.80)
    suck_pulse = math.sin(TAU * 7.0 * t) * bump(t, 0.22, 0.48, 0.64)
    swell = key(t, (0.0, 0.0), (0.38, 0.0), (0.64, 1.0), (0.82, 0.90),
                (1.04, -0.14), (1.20, 0.05), (1.35, 0.0))
    jiggle = kick(t, 0.56, freq=3.2, damp=3.8) * _env_zero(t, 0.56, 1.35, 0.04, 0.16)

    # Planted torso (foot_l/foot_r untouched at 0,0!)
    f.P.add('body',
            x=-6.0 * crouch + 4.0 * swell,
            y=-14.0 * crouch + 12.0 * swell,
            r=clamp(3.6 * crouch - 2.6 * swell + 1.1 * jiggle, -5.0, 5.0),
            sx=clamp(0.032 * crouch + 0.036 * swell + 0.008 * jiggle, -0.040, 0.040),
            sy=clamp(-0.036 * crouch + 0.036 * swell - 0.008 * jiggle, -0.040, 0.040))

    # Belly squeezes slightly during intake, then inflates plump & buoyant!
    f.P.add('belly',
            x=-6.0 * crouch + 4.0 * swell,
            y=-20.0 * crouch + 20.0 * swell + 11.0 * jiggle,
            sx=-0.055 * crouch + 0.195 * swell + 0.048 * jiggle,
            sy=0.040 * crouch + 0.155 * swell - 0.040 * jiggle)

    # Head dips down-forward drinking, lifts beaming as sponge fills
    f.P.add('head',
            x=-24.0 * crouch + 12.0 * swell,
            y=-30.0 * crouch + 24.0 * swell,
            r=10.5 * crouch - 8.5 * swell)

    # Expressive puckered suction nozzle (generous cheek triangle margin)
    f.P.add('nozzle',
            x=-20.0 * gulp + 6.0 * suck_pulse,
            y=-8.0 * crouch + 5.0 * swell,
            r=5.0 * crouch - 4.0 * swell,
            sx=0.16 * gulp + 0.05 * suck_pulse,
            sy=-0.12 * gulp - 0.04 * suck_pulse)

    # Happy squinting eyes during gulp & plump satisfaction
    sq = 0.64 * bump(t, 0.24, 0.58, 1.04)
    f.P.add('eye_far', sy=-sq, sx=0.09 * sq)
    f.P.add('eye_near', sy=-1.06 * sq, sx=0.09 * sq)

    # Arms hug inward during suction, pushed proudly wide by plump water-belly
    f.P.add('arm_far', r=26.0 * crouch - 30.0 * swell,
            x=20.0 * crouch - 18.0 * swell, y=-10.0 * crouch + 14.0 * swell)
    f.P.add('arm_near', r=-26.0 * crouch + 30.0 * swell,
            x=-20.0 * crouch + 18.0 * swell, y=-10.0 * crouch + 14.0 * swell)

    # Crowns pinch inward while drinking, then blossom outward & shudder happily
    for i, (name, base_dir) in enumerate((('crown_l', -1.0), ('crown_mid', 0.0), ('crown_r', 1.0))):
        lag = i * 0.044
        ch = bump(t, 0.04 + lag, 0.30 + lag, 0.56 + lag)
        sh = bump(t, 0.44 + lag, 0.72 + lag, 1.24 + lag)
        shudder = 6.2 * math.sin(TAU * 7.2 * (t - lag)) * bump(t, 0.52 + lag, 0.72 + lag, 1.08 + lag)
        f.P.add(name,
                r=base_dir * (14.0 * ch - 17.5 * sh) + shudder,
                x=base_dir * (-16.0 * ch + 20.0 * sh),
                y=-14.0 * ch + 24.0 * sh,
                sx=-0.04 * ch + 0.065 * sh,
                sy=-0.04 * ch + 0.125 * sh)
    return f


def cast(t):
    """spray_release @ 0.64s (dur 1.50s): feet anchored on y=0; internal pressure inhale ->
    tight arms-clamping abdominal squeeze shooting pressurized jet from flaring trumpet
    nozzle (synced with NSpongeWaterJet 0.50..1.23s) -> crisp recoil flutter -> recovery.
    Strict limits: body dx_span <= 26px (<=32), |r| <= 5.5 (<=7), ds <= 0.038 (<=0.045).
    """
    f = Frame()
    inhale = hold(t, 0.0, 0.35, 0.46, 0.60)
    squeeze = key(t, (0.0, 0.0), (0.46, 0.0), (0.64, 1.0), (0.90, 0.90),
                  (1.16, -0.14), (1.34, 0.05), (1.50, 0.0))
    recoil = hold(t, 0.58, 0.67, 0.91, 1.22)
    jet_env = hold(t, 0.54, 0.64, 0.92, 1.12)
    jitter = math.sin(TAU * 14.0 * t) * jet_env
    jitter2 = math.sin(TAU * 14.0 * t - 1.15) * jet_env
    tired = bump(t, 0.98, 1.18, 1.48)

    # Planted grounded torso (dx_span ~ 25px)
    bx = clamp(7.0 * inhale + 17.5 * recoil + 3.0 * jitter - 2.0 * tired, -4.0, 23.0)
    by = 10.0 * inhale - 12.0 * squeeze - 5.0 * tired
    br = clamp(-4.8 * inhale + 3.8 * bump(t, 0.46, 0.60, 0.72) - 4.4 * recoil + 1.0 * jitter + 2.5 * tired,
               -5.8, 5.2)
    bsx = clamp(0.034 * inhale + 0.030 * squeeze + 0.008 * jitter + 0.015 * tired, -0.038, 0.038)
    bsy = clamp(0.035 * inhale - 0.034 * squeeze - 0.008 * jitter - 0.018 * tired, -0.038, 0.038)
    f.P.add('body', x=bx, y=by, r=br, sx=bsx, sy=bsy)

    # Belly balloons on charge, then compresses violently narrow-tall squeezing water upward!
    f.P.add('belly',
            x=16.0 * inhale - 20.0 * squeeze + 6.5 * jitter2,
            y=14.0 * inhale + 14.0 * squeeze - 10.0 * tired,
            sx=0.175 * inhale - 0.145 * squeeze - 0.025 * jitter2,
            sy=0.140 * inhale + 0.115 * squeeze + 0.022 * jitter2)

    # Head tilts back charging, thrusts forward aiming nozzle during pressurized stream
    f.P.add('head',
            x=18.0 * inhale - 32.0 * squeeze + 6.5 * jitter - 6.0 * tired,
            y=20.0 * inhale - 12.0 * squeeze - 12.0 * tired,
            r=-9.5 * inhale + 7.5 * squeeze + 3.0 * jitter + 5.0 * tired)

    # Nozzle pinches shut tightly during charge, then flares huge firehose trumpet!
    f.P.add('nozzle',
            x=10.0 * inhale - 30.0 * squeeze + 7.0 * jitter,
            y=4.0 * inhale - 4.0 * squeeze - 6.0 * tired,
            r=-4.0 * inhale + 3.0 * squeeze,
            sx=-0.12 * inhale + 0.28 * squeeze + 0.06 * jitter,
            sy=0.07 * inhale + 0.24 * squeeze - 0.05 * jitter2)

    sq = 0.50 * inhale + 0.58 * recoil + 0.26 * tired
    f.P.add('eye_far', sy=-clamp(sq, 0.0, 0.74), sx=0.08 * sq)
    f.P.add('eye_near', sy=-clamp(sq * 1.06, 0.0, 0.78), sx=0.08 * sq)

    # Arms open wide on inhale, then CLAMP hard inward against ribs squeezing the sponge!
    f.P.add('arm_far', r=-26.0 * inhale + 28.0 * squeeze + 7.0 * jitter,
            x=-16.0 * inhale + 26.0 * squeeze, y=14.0 * inhale - 8.0 * squeeze)
    f.P.add('arm_near', r=26.0 * inhale - 28.0 * squeeze - 7.0 * jitter,
            x=16.0 * inhale - 26.0 * squeeze, y=14.0 * inhale - 8.0 * squeeze)

    # Crowns puff tall on inhale, then stream far back-right fluttering under jet recoil
    for i, name in enumerate(('crown_l', 'crown_mid', 'crown_r')):
        lag = i * 0.038
        flut = 8.5 * math.sin(TAU * 12.0 * (t - lag)) * jet_env
        f.P.add(name,
                r=-9.5 * inhale - 19.5 * recoil + flut + 8.0 * tired * (1 if i < 2 else -1),
                x=10.0 * inhale + 24.0 * recoil + 4.5 * math.sin(TAU * 12.0 * (t - lag)) * jet_env,
                y=14.0 * inhale - 6.0 * recoil - 12.0 * tired,
                sx=-0.04 * squeeze,
                sy=0.08 * inhale + 0.065 * squeeze)
    return f


def hurt(t):
    """dur 0.58s: feet planted on y=0; gelatinous internal shear jello recoil!
    Strict limits: body dx_span <= 24px (<=28), |r| <= 5.8 (<=7), ds <= 0.038 (<=0.045).
    """
    f = Frame()
    imp = key(t, (0.0, 0.0), (0.075, 1.0), (0.16, 0.56), (0.29, -0.26),
              (0.41, 0.11), (0.50, -0.04), (0.58, 0.0))
    jello = kick(t, 0.05, freq=4.4, damp=5.0) * _env_zero(t, 0.04, 0.58, 0.03, 0.12)

    f.P.add('body',
            x=clamp(17.5 * imp, -6.0, 18.0),
            y=-10.0 * max(0.0, imp) + 6.0 * jello,
            r=clamp(-5.2 * imp + 1.4 * jello, -6.0, 5.5),
            sx=clamp(-0.032 * imp + 0.015 * jello, -0.038, 0.038),
            sy=clamp(0.034 * imp - 0.015 * jello, -0.038, 0.038))

    # Big counter-phase internal water-belly shockwave
    bj = kick(t, 0.08, freq=4.2, damp=4.4) * _env_zero(t, 0.05, 0.58, 0.03, 0.12)
    f.P.add('belly',
            x=32.0 * imp - 26.0 * bj,
            y=10.0 * imp - 8.0 * bj,
            r=-6.5 * imp + 5.5 * bj,
            sx=-0.085 * imp + 0.095 * bj,
            sy=0.088 * imp - 0.082 * bj)

    # Head whips back-right inside soft sponge flesh
    f.P.add('head',
            x=34.0 * imp - 12.0 * bj,
            y=14.0 * imp,
            r=-14.5 * imp + 6.5 * jello)
    f.P.add('nozzle', x=10.0 * imp, r=-8.0 * imp, sx=-0.08 * imp, sy=0.18 * imp)

    wince = bump(t, 0.01, 0.09, 0.34)
    pop = bump(t, 0.28, 0.39, 0.56)
    f.P.add('eye_far', sy=-0.76 * wince + 0.14 * pop, sx=0.09 * wince)
    f.P.add('eye_near', sy=-0.80 * wince + 0.14 * pop, sx=0.09 * wince)

    f.P.add('arm_far', r=-34.0 * imp + 14.0 * bj, x=-14.0 * imp, y=22.0 * imp)
    f.P.add('arm_near', r=32.0 * imp - 14.0 * bj, x=16.0 * imp, y=22.0 * imp)

    _crowns_kick(f, t, 0.018, 21.0, x_amp=22.0, freq=3.9, damp=4.6,
                 win_end=0.58, stagger=0.030, same_dir=True)
    return f


def _wilted_pose(f, u, crown_u=None, eye_f_u=None, eye_n_u=None, tint_u=None):
    """Exact resting UPRIGHT wrung-dry wilted sponge shell (`u` in 0..1).
    Feet stay 100% anchored at (0,0)! ZERO -78 deg bowling-pin tip, ZERO pancake squash!
    Three chimneys droop asymmetrically in 3 different directions like empty limp rubber tubes,
    belly tucks low-inward (while NWaterSpongeVisuals shader drains blue water to 0),
    arms hang limp downward-inward hugging flanks, head/nozzle sag heavy-chinned,
    tint fades to sun-bleached dry ochre-grey (0.74, 0.71, 0.63, 1.0).
    """
    h = ease(u)
    # Upright torso settle: end x=+2, y=-22, r=+2.6 deg (|r|<=4!), sx=+0.024, sy=-0.038 (<=0.045!)
    f.P.add('body',
            x=2.0 * h,
            y=-22.0 * h,
            r=2.6 * h,
            sx=0.024 * h,
            sy=-0.038 * h)

    # Drained belly tucks softly low-inward (concave empty reservoir; shader drains blue to 0)
    f.P.add('belly',
            x=6.0 * h,
            y=-50.0 * h,
            r=-2.5 * h,
            sx=-0.092 * h,
            sy=-0.092 * h)

    # Heavy-chinned sagging head & slack wilted spout (zero cheek seam fold!)
    f.P.add('head',
            x=-7.0 * h,
            y=-28.0 * h,
            r=13.0 * h)
    f.P.add('nozzle',
            x=0.0,
            y=-4.0 * h,
            r=8.5 * h,
            sx=-0.060 * h,
            sy=-0.050 * h)

    # Staggered heavy closed eyelids
    ef = ease(u if eye_f_u is None else eye_f_u)
    en = ease(u if eye_n_u is None else eye_n_u)
    f.P.add('eye_far', y=-6.0 * ef, r=5.0 * ef, sy=-0.82 * ef, sx=0.08 * ef)
    f.P.add('eye_near', y=-7.0 * en, r=6.0 * en, sy=-0.84 * en, sx=0.08 * en)

    # Limp arms hanging downward-inward hugging drained flanks
    f.P.add('arm_far', r=30.0 * h, x=24.0 * h, y=-62.0 * h)
    f.P.add('arm_near', r=-32.0 * h, x=-26.0 * h, y=-68.0 * h)

    # Three chimneys droop asymmetrically in 3 DISTINCT directions (0.07s staggered lag in die!):
    #   crown_l   -> folds LEFT-DOWN (+r CCW, smooth rim without edge notch)
    #   crown_mid -> nods heavy FORWARD-LEFT-DOWN (+r CCW, deep limp sag)
    #   crown_r   -> droops RIGHT-DOWN (-r CW, outward heavy wilt)
    specs = (
        ('crown_l',   44.0, -34.0,  -76.0, 0.050, -0.105),
        ('crown_mid', 34.0, -32.0, -104.0, 0.060, -0.120),
        ('crown_r',  -44.0,  38.0,  -88.0, 0.050, -0.105),
    )
    for i, (name, dr, dx, dy, dsx, dsy) in enumerate(specs):
        cu = ease(crown_u[i]) if crown_u is not None else h
        f.P.add(name, r=dr * cu, x=dx * cu, y=dy * cu, sx=dsx * cu, sy=dsy * cu)

    # Sun-bleached dry ochre-grey sponge tint (0.74, 0.71, 0.63, 1.0)
    tu = ease(u if tint_u is None else tint_u)
    f.tint = (
        1.0 - 0.26 * tu,
        1.0 - 0.29 * tu,
        1.0 - 0.37 * tu,
        1.0,
    )


def die(t):
    """collapse @ 1.20s (dur 1.50s) — Upright wrung-dry water-cough & porous wilt!
      Beat 1 (0.00-0.42s): Shocked inhale -> pressurized water-cough #1 erupting crowns!
      Beat 2 (0.42-0.84s): Two weaker staggered sputter-coughs (#2 @ 0.52s, #3 @ 0.72s)
                           with counter-phase horizontal wring-shudder torsion!
      Beat 3 (0.84-1.28s): Drained porous upright wilt — crown_l/mid/r droop in 3 different
                           directions (0.07s lag), belly tucks low-inward (shader drains to 0),
                           arms hang hugging flanks, eyes close staggered (0.95s & 1.16s),
                           sun-bleached ochre-grey tint (0.74, 0.71, 0.63).
      Beat 4 (1.28-1.50s): One tiny dry wheeze-puff on nozzle & crown_mid around 1.34s!
    Strict limits: feet locked at y=0, body dx_span <= 14px (<=18), |r| <= 5.5 (<=7),
                   end |r| = 2.2 (<=4), ds <= 0.038 (<=0.045).
    """
    f = Frame()

    # Beat 1: shocked inhale + pressurized cough #1 (peak @ 0.22s)
    gasp = bump(t, 0.0, 0.095, 0.19)
    cough1 = bump(t, 0.12, 0.22, 0.40)

    # Beat 2: sputter-coughs #2 (@ 0.52s) and #3 (@ 0.72s) + horizontal wring torsion
    puck2 = bump(t, 0.39, 0.45, 0.51)
    cough2 = bump(t, 0.46, 0.52, 0.64)
    puck3 = bump(t, 0.61, 0.66, 0.71)
    cough3 = bump(t, 0.67, 0.72, 0.84)
    wring_env = hold(t, 0.40, 0.48, 0.76, 0.88)
    wring = math.sin(TAU * 6.8 * (t - 0.40)) * wring_env

    # Beat 3: smooth upright drained wilt (collapse @ 1.20s)
    u_wilt = seg(t, 0.82, 1.24)
    crown_u = (
        seg(t, 0.82, 1.18),   # crown_l folds left-down first
        seg(t, 0.89, 1.25),   # crown_mid nods heavy forward-down (+0.07s lag)
        seg(t, 0.96, 1.32),   # crown_r droops right-down (+0.14s lag)
    )
    # Staggered fluttering eye closure: eye_far shuts at 0.95s, eye_near flutters shut at 1.16s
    eye_f_u = seg(t, 0.82, 0.95)
    eye_n_u = key(t, (0.0, 0.0), (0.88, 0.0), (1.01, 0.68), (1.07, 0.36), (1.16, 1.0), (1.50, 1.0))
    # Gradual drying tint starting during the wring-out coughs
    tint_u = seg(t, 0.46, 1.26)

    # Beat 4: one tiny dry wheeze-puff @ 1.34s
    wheeze = bump(t, 1.28, 1.34, 1.45)

    # Apply base wilted end pose first so t=1.50 matches revive(0.00) identically!
    _wilted_pose(f, u_wilt, crown_u=crown_u, eye_f_u=eye_f_u, eye_n_u=eye_n_u, tint_u=tint_u)

    # Layer Beat 1 & Beat 2 dynamic cough/wring offsets (strictly 0 by t >= 0.90!)
    # Torso stays tightly grounded & upright (dx in [-8, +6], span <= 14px!)
    f.P.add('body',
            x=clamp(5.5 * gasp - 7.5 * cough1 - 4.5 * cough2 - 2.8 * cough3 + 2.5 * wring, -8.5, 6.0),
            y=8.0 * gasp - 12.0 * cough1 - 7.5 * cough2 - 4.5 * cough3 - 3.0 * wheeze,
            r=clamp(-3.4 * gasp + 3.8 * cough1 + 2.4 * cough2 + 1.6 * cough3 + 1.6 * wring, -4.5, 4.5),
            sx=clamp(0.022 * gasp - 0.028 * cough1 - 0.018 * cough2 - 0.010 * cough3, -0.032, 0.026),
            sy=clamp(0.026 * gasp + 0.018 * cough1 + 0.012 * cough2 + 0.006 * cough3, -0.024, 0.030))

    # Belly spasms INWARD squeezing water out, twisting counter-phase to head/crowns during wring!
    f.P.add('belly',
            x=10.0 * gasp - 18.0 * cough1 - 12.0 * cough2 - 7.0 * cough3 - 22.0 * wring,
            y=10.0 * gasp + 14.0 * cough1 + 9.0 * cough2 + 4.0 * cough3 + 3.0 * wheeze,
            r=-4.0 * gasp + 6.0 * cough1 - 7.5 * wring,
            sx=0.07 * gasp - 0.145 * cough1 - 0.105 * cough2 - 0.065 * cough3 - 0.032 * wheeze,
            sy=0.055 * gasp + 0.085 * cough1 + 0.055 * cough2 + 0.025 * cough3 + 0.018 * wheeze)

    # Head lurches forward coughing, twists counter-phase against belly during wring!
    f.P.add('head',
            x=12.0 * gasp - 32.0 * cough1 - 22.0 * cough2 - 14.0 * cough3 + 18.0 * wring - 4.0 * wheeze,
            y=14.0 * gasp - 20.0 * cough1 - 15.0 * cough2 - 10.0 * cough3 + 3.0 * wheeze,
            r=-7.0 * gasp + 14.5 * cough1 + 10.5 * cough2 + 7.5 * cough3 + 7.0 * wring + 2.5 * wheeze)

    # Nozzle flares huge spitting water on cough #1, puckers then spits weaker on #2 & #3, dry puff @ 1.34s
    f.P.add('nozzle',
            x=8.0 * gasp - 34.0 * cough1 + 10.0 * puck2 - 24.0 * cough2 + 8.0 * puck3 - 15.0 * cough3 - 5.0 * wheeze,
            y=4.0 * gasp - 8.0 * cough1 - 6.0 * cough2 - 5.0 * cough3 + 2.0 * wheeze,
            r=-6.0 * gasp + 5.0 * cough1 + 4.0 * cough2 + 6.0 * cough3 - 6.5 * wheeze,
            sx=-0.08 * gasp + 0.28 * cough1 - 0.13 * puck2 + 0.20 * cough2 - 0.10 * puck3 + 0.12 * cough3 + 0.15 * wheeze,
            sy=0.06 * gasp + 0.22 * cough1 + 0.08 * puck2 + 0.15 * cough2 + 0.05 * puck3 - 0.05 * cough3 + 0.11 * wheeze)

    # Eyes widen startled on gasp, squeeze tightly during coughs (fade cleanly before wilted closure)
    pre_eye = 1.0 - ease(seg(t, 0.78, 0.90))
    if pre_eye > 1e-5:
        sq = (0.68 * cough1 + 0.56 * cough2 + 0.52 * cough3 + 0.18 * wring_env) * pre_eye
        wide = 0.16 * gasp * pre_eye
        f.P.add('eye_far', sy=clamp(wide - sq, -0.78, 0.18), sx=0.08 * sq)
        f.P.add('eye_near', sy=clamp(wide - sq * 1.04, -0.80, 0.18), sx=0.08 * sq)

    # Startled tiny arms flinch UP on gasp, then clutch/clamp inward squeezing out water on coughs!
    f.P.add('arm_far',
            r=-34.0 * gasp + 26.0 * cough1 + 22.0 * cough2 + 16.0 * cough3 + 12.0 * wring,
            x=-16.0 * gasp + 24.0 * cough1 + 18.0 * cough2 + 14.0 * cough3 + 8.0 * wring,
            y=28.0 * gasp - 6.0 * cough1 - 10.0 * cough2 - 14.0 * cough3)
    f.P.add('arm_near',
            r=32.0 * gasp - 26.0 * cough1 - 22.0 * cough2 - 16.0 * cough3 + 12.0 * wring,
            x=16.0 * gasp - 24.0 * cough1 - 18.0 * cough2 - 14.0 * cough3 + 8.0 * wring,
            y=26.0 * gasp - 6.0 * cough1 - 10.0 * cough2 - 14.0 * cough3)

    # Three crowns erupt outward SEQUENTIALLY (0.04s lag!) on cough #1, weaker sputters on #2 & #3,
    # counter-phase wring-shudder during Beat 2, and tiny dry wheeze bounce on crown_mid @ 1.34s!
    for i, (name, burst_r, burst_x, burst_y) in enumerate((
        ('crown_l',   26.0, -28.0, 20.0),
        ('crown_mid', -6.0,  -4.0, 32.0),
        ('crown_r',  -28.0,  28.0, 20.0),
    )):
        lag = i * 0.040
        c1 = bump(t, 0.12 + lag, 0.23 + lag, 0.41 + lag)
        c2 = bump(t, 0.45 + lag, 0.53 + lag, 0.66 + lag)
        c3 = bump(t, 0.65 + lag, 0.72 + lag, 0.84 + lag)
        wh = 1.0 if i == 1 else 0.28
        f.P.add(name,
                r=burst_r * (c1 + 0.52 * c2 + 0.28 * c3) + 12.5 * wring - 6.5 * wheeze * wh,
                x=burst_x * (c1 + 0.48 * c2 + 0.25 * c3) + 16.0 * wring,
                y=burst_y * (c1 + 0.45 * c2 + 0.22 * c3) + 11.0 * wheeze * wh,
                sx=0.05 * c1 + 0.03 * c2,
                sy=0.115 * c1 + 0.065 * c2 + 0.035 * c3 + 0.03 * wheeze * wh)
    return f


def revive(t):
    """dur 1.40s: EXACT match to `die(1.50)` at t=0 -> dry shiver -> eyes flutter open ->
    deep thirsty gulp inhaling water back in -> 3 chimneys perk up one by one!
    """
    f = Frame()
    u = 1.0 - ease(seg(t, 0.30, 1.06))
    crown_u = (
        1.0 - ease(seg(t, 0.48, 1.02)),   # crown_l perks up first
        1.0 - ease(seg(t, 0.58, 1.12)),   # crown_mid perks up second
        1.0 - ease(seg(t, 0.68, 1.22)),   # crown_r perks up third
    )
    eye_n_u = 1.0 - ease(seg(t, 0.26, 0.48))
    eye_f_u = 1.0 - ease(seg(t, 0.34, 0.56))
    tint_u = 1.0 - ease(seg(t, 0.36, 1.10))

    _wilted_pose(f, u, crown_u=crown_u, eye_f_u=eye_f_u, eye_n_u=eye_n_u, tint_u=tint_u)

    # Dry awakening quiver -> thirsty inhale gulp (after head starts lifting) -> elastic perk overshoot
    quiver = math.sin(TAU * 8.0 * t) * bump(t, 0.08, 0.22, 0.38)
    gulp = bump(t, 0.44, 0.72, 0.98)
    perk = key(t, (0.0, 0.0), (0.76, 0.0), (1.02, 1.0), (1.22, -0.26), (1.40, 0.0))

    f.P.add('body',
            x=-5.0 * gulp + 3.0 * perk + 1.5 * quiver,
            y=8.0 * perk,
            r=2.2 * gulp - 2.5 * perk + 1.2 * quiver,
            sx=0.022 * perk,
            sy=0.028 * perk)
    f.P.add('belly',
            x=-8.0 * gulp,
            y=14.0 * perk,
            sx=0.11 * perk + 0.04 * gulp,
            sy=0.095 * perk)
    f.P.add('head',
            x=-9.0 * gulp + 6.0 * perk,
            y=-4.0 * gulp + 14.0 * perk,
            r=4.0 * gulp - 6.0 * perk + 3.0 * quiver)
    f.P.add('nozzle',
            x=-9.0 * gulp,
            sx=0.15 * gulp,
            sy=-0.10 * gulp)
    f.P.add('arm_far', r=-20.0 * perk + 6.0 * quiver, y=14.0 * perk)
    f.P.add('arm_near', r=20.0 * perk - 6.0 * quiver, y=14.0 * perk)

    # Staggered elastic pop as each chimney refills
    for i, (name, pop_r) in enumerate((('crown_l', -10.0), ('crown_mid', 0.0), ('crown_r', 10.0))):
        lag = i * 0.09
        pop = bump(t, 0.82 + lag, 1.02 + lag, 1.36)
        f.P.add(name, r=pop_r * pop + 4.0 * quiver, y=16.0 * pop, sy=0.08 * pop)
    return f


def summon(t):
    """dur 1.20s: soft plop entry from air; feet drop with body then lock strictly on y=0
    at t=0.26s while belly, head, arms, and all 3 crowns absorb the gelatinous bounce.
    """
    f = Frame()
    y_drop = key(t, (0.0, 118.0), (0.14, 72.0), (0.26, 0.0), (1.20, 0.0))
    sq = key(t, (0.0, 1.0), (0.20, 0.85), (0.31, -1.0),
             (0.50, 0.48), (0.72, -0.40), (0.92, 0.16), (1.08, -0.05), (1.20, 0.0))
    air = clamp(y_drop / 32.0)
    land_c = max(0.0, -sq)
    land_s = max(0.0, sq)

    # Keep body scale strictly <= 0.038!
    f.P.add('body',
            y=y_drop + (-16.0 * land_c + 10.0 * land_s * (1.0 - air)),
            sx=clamp(0.036 * land_c - 0.030 * land_s, -0.038, 0.038),
            sy=clamp(-0.038 * land_c + 0.034 * land_s, -0.038, 0.038))
    if y_drop > 1e-4:
        f.P.add('foot_l', y=y_drop, r=8.0 * air)
        f.P.add('foot_r', y=y_drop, r=-8.0 * air)

    f.P.add('belly',
            y=-26.0 * land_c + 14.0 * land_s,
            sx=0.135 * land_c - 0.055 * land_s,
            sy=-0.095 * land_c + 0.060 * land_s)
    f.P.add('head',
            y=-24.0 * land_c + 16.0 * land_s,
            r=5.5 * bump(t, 0.24, 0.34, 0.56))
    f.P.add('arm_far', r=-28.0 * air + 26.0 * land_c, y=18.0 * air - 12.0 * land_c)
    f.P.add('arm_near', r=28.0 * air - 26.0 * land_c, y=18.0 * air - 12.0 * land_c)
    f.P.add('nozzle', x=-12.0 * land_c, sx=0.14 * land_c, sy=-0.09 * land_c)
    bl = bump(t, 0.24, 0.32, 0.48)
    f.P.add('eye_far', sy=-0.62 * bl)
    f.P.add('eye_near', sy=-0.66 * bl)

    _crowns_kick(f, t, 0.25, 19.0, x_amp=16.0, freq=2.8, damp=3.3,
                 win_end=1.20, stagger=0.045, same_dir=False)
    return f


def power_up(t):
    """dur 1.20s: grounded triumphant double-pump & blooming porous crown flare
    (feet 100% anchored on y=0, body ds <= 0.038, |r| <= 4.0).
    """
    f = Frame()
    crouch = bump(t, 0.0, 0.19, 0.40)
    pump1 = bump(t, 0.26, 0.46, 0.66)
    pump2 = bump(t, 0.54, 0.74, 0.98)
    rise = key(t, (0.0, 0.0), (0.22, 0.0), (0.46, 1.0), (0.76, 0.94),
               (0.98, -0.14), (1.20, 0.0))
    vib = math.sin(TAU * 9.0 * t) * bump(t, 0.34, 0.58, 0.88)

    f.P.add('body',
            x=-4.0 * crouch + 3.0 * rise,
            y=-12.0 * crouch + 14.0 * rise + 4.0 * (pump1 + pump2),
            r=clamp(3.2 * crouch - 3.6 * rise + 0.8 * vib, -5.0, 5.0),
            sx=clamp(0.030 * crouch + 0.036 * rise + 0.005 * vib, -0.040, 0.040),
            sy=clamp(-0.032 * crouch + 0.036 * rise - 0.005 * vib, -0.040, 0.040))

    f.P.add('belly',
            y=-14.0 * crouch + 18.0 * rise + 8.0 * (pump1 + pump2),
            sx=0.145 * rise + 0.04 * (pump1 + pump2),
            sy=0.125 * rise + 0.03 * (pump1 + pump2))
    f.P.add('head',
            y=-18.0 * crouch + 24.0 * rise + 6.0 * (pump1 + pump2),
            r=6.5 * crouch - 8.5 * rise)
    f.P.add('nozzle', x=-12.0 * rise, sx=0.16 * rise, sy=0.10 * rise)

    # Cheerful triumphant double arm pump!
    arm_p = 0.72 * rise + 0.42 * (pump1 + pump2)
    f.P.add('arm_far', r=20.0 * crouch - 36.0 * arm_p - 5.0 * vib,
            x=-16.0 * arm_p, y=26.0 * arm_p)
    f.P.add('arm_near', r=-20.0 * crouch + 36.0 * arm_p + 5.0 * vib,
            x=16.0 * arm_p, y=26.0 * arm_p)
    f.P.add('eye_far', sy=-0.42 * rise)
    f.P.add('eye_near', sy=-0.46 * rise)

    for i, (name, fan, fx) in enumerate((
        ('crown_l', 16.0, -18.0),
        ('crown_mid', 0.0, 0.0),
        ('crown_r', -16.0, 18.0),
    )):
        lag = i * 0.038
        rh = bump(t, 0.24 + lag, 0.56 + lag, 1.12 + lag)
        f.P.add(name,
                r=fan * rh + 5.5 * vib * (1 if i % 2 == 0 else -1),
                x=fx * rh,
                y=-10.0 * crouch + 26.0 * rh + 8.0 * (pump1 + pump2),
                sx=0.05 * rh, sy=0.115 * rh)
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
