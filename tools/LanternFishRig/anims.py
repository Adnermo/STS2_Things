"""V3 Lantern Fish choreography: firm deep-sea ribcage (body scale |ds| <= 0.035),
tight grounded body travel (zero cheap slide or +40 deg torpedo nose-dive),
sinuous spinal tail propulsion (tail_0..3), crisp sculling fins (fin_0..2),
undulating dorsal crest (dorsal_0..3), expressive underbite jaw, 8-joint glowing
lure_0..7 + lamp, and falling-leaf hydrodynamic drag & filament-sputter death.

Zero-fold verified envelopes on continuous weighted mesh:
  head: [-11, +24], jaw: [-6.5, +10.8],
  tail_0: [-30, +30], tail_1: [-34, +32], tail_2: [-12, +28],
  fin_0/1: [-32, +34],
  dorsal_0: [-14, +18], dorsal_1: [-2.2, +18], dorsal_2: [-3.8, +20],
  lure_0..7: gentle cumulative +r forward bow, generous -r back/overhead whip.
  Sign check (+Y up, fish faces LEFT -X):
    +r lifts tail_0..3, fin_0..2, dorsal_0..3 UPWARD; -r flops them DOWNWARD.
"""
import math
from rigutil import Frame, TAU, clamp, key, bump, hold, ease, seg, kick

ANIMS = {
    'idle_loop': (4.0, True),
    'attack': (1.25, False),
    'tail_swipe': (0.95, False),
    'cast': (1.8, False),
    'guard': (1.25, False),
    'hurt': (0.65, False),
    'die': (1.8, False),
    'revive': (1.6, False),
    'summon': (1.3, False),
    'power_up': (1.6, False),
}

EVENTS = {
    'attack': [('bite_contact', 0.48)],
    'tail_swipe': [('tail_contact', 0.36)],
    'cast': [('flash_release', 0.72)],
    'guard': [('guard_release', 0.42)],
    'die': [('collapse', 1.35)],
}

# Flexible fishing-rod taper for the 8-link lure stalk
LURE_FWD_GAIN = (1.35, 1.45, 1.60, 1.75, 1.90, 2.35, 3.15, 5.80)
LURE_BACK_GAIN = (5.0, 4.8, 4.4, 4.0, 3.6, 3.2, 3.0, 4.2)

# Verified zero-fold resting forward-down drape across lure_0..7 (min_tri >= 0.14!)
DEAD_LURE_DRAPE = (1.45, 1.55, 1.75, 1.95, 2.15, 2.65, 3.55, 7.40)


def _base(glow=0.22):
    f = Frame()
    f.glow = {'lantern_glow': glow}
    return f


def _env_zero(t, t0, t1, fade_in=0.05, fade_out=0.16):
    return ease(seg(t, t0, t0 + fade_in)) * (1.0 - ease(seg(t, t1 - fade_out, t1)))


def _add_tail(f, t0, t1, t2, t3=None):
    f.P.add('tail_0', r=clamp(t0, -28.0, 18.5))
    f.P.add('tail_1', r=clamp(t1, -34.0, 32.0))
    f.P.add('tail_2', r=clamp(t2, -12.0, 28.0))
    f.P.add('tail_3', r=clamp(0.75 * t2 if t3 is None else t3, -18.0, 24.0))


def _add_fin(f, f0, f1, f2=None, sx0=0.0, sy0=0.0):
    f.P.add('fin_0', r=clamp(f0, -23.0, 23.0), sx=sx0, sy=sy0)
    f.P.add('fin_1', r=clamp(f1, -18.5, 19.5))
    f.P.add('fin_2', r=clamp(0.70 * f1 if f2 is None else f2, -24.0, 24.0))


def _add_dorsal(f, d0, d1, d2, d3=None):
    """Apply dorsal crest wave strictly inside front & rear back-reattachment zero-fold envelope."""
    f.P.add('dorsal_0', r=clamp(d0, -13.0, 11.0))
    f.P.add('dorsal_1', r=clamp(d1, -1.8, 6.8))
    f.P.add('dorsal_2', r=clamp(d2, -2.5, 6.2))
    f.P.add('dorsal_3', r=clamp(0.70 * d2 if d3 is None else d3, -12.0, 12.0))


def _add_lure(f, idx, r):
    """Apply lure_i rotation strictly inside cumulative chain zero-fold envelope."""
    lo = (-11.5, -11.5, -10.5, -10.5, -10.5, -10.5, -10.5, -12.5)[idx]
    hi = (2.1, 2.2, 2.5, 2.7, 2.9, 3.5, 4.4, 10.5)[idx]
    f.P.add(f'lure_{idx}', r=clamp(r, lo, hi))


def _swim_waves(f, t, amp=1.0, speed=1.0, tail_scale=1.0, fin_scale=1.0,
                dorsal_scale=1.0, lure_scale=1.0):
    """Layered hydrodynamic waves down tail_0..3, fin_0..2, dorsal_0..3, and lure_0..7."""
    ts = amp * tail_scale
    if abs(ts) > 1e-5:
        _add_tail(
            f,
            ts * 12.5 * math.sin(TAU * speed * t / 2.0),
            ts * 16.0 * math.sin(TAU * speed * t / 2.0 - 0.68),
            ts * 11.5 * math.sin(TAU * speed * t / 2.0 - 1.36) + 2.4 * ts,
            ts * 10.0 * math.sin(TAU * speed * t / 2.0 - 2.00),
        )

    fs = amp * fin_scale
    if abs(fs) > 1e-5:
        fw = math.sin(TAU * speed * t / 1.0)
        _add_fin(
            f,
            fs * 17.5 * fw,
            fs * 16.5 * math.sin(TAU * speed * t / 1.0 - 0.85),
            fs * 12.5 * math.sin(TAU * speed * t / 1.0 - 1.55),
            sx0=0.025 * fs * fw,
            sy0=-0.042 * fs * fw,
        )

    ds = amp * dorsal_scale
    if abs(ds) > 1e-5:
        _add_dorsal(
            f,
            ds * 8.0 * math.sin(TAU * speed * t / 2.0 - 0.25),
            ds * (4.2 + 5.6 * math.sin(TAU * speed * t / 2.0 - 0.85)),
            ds * (4.8 + 6.8 * math.sin(TAU * speed * t / 2.0 - 1.45)),
            ds * (3.6 + 5.5 * math.sin(TAU * speed * t / 2.0 - 2.05)),
        )

    ls = amp * lure_scale
    if abs(ls) > 1e-5:
        for i in range(8):
            s = math.sin(TAU * speed * t / 4.0 - 0.45 * i)
            gain = (0.76 * LURE_FWD_GAIN[i]) if s >= 0.0 else (0.82 * LURE_BACK_GAIN[i])
            _add_lure(f, i, ls * gain * s)
        f.P.add('lamp', r=-ls * 17.0 * math.sin(TAU * speed * t / 4.0 - 3.30))


def idle(t):
    """Graceful figure-8 buoyant hover: firm fish torso (ds <= 0.018), sweeping spinal
    tail propulsion, crisp sculling fins, undulating dorsal crest, hypnotic 8-joint
    lure pendulum ripple, mildly goofy breathing jaw, warm pulsing lantern glow.
    """
    f = _base()
    w4 = math.sin(TAU * t / 4.0)
    c4 = math.cos(TAU * t / 4.0)
    w2 = math.sin(TAU * t / 2.0)

    f.P.add('body',
            x=-6.0 * w2,
            y=22.0 * w4,
            r=-4.2 * c4,
            sx=0.016 * w2,
            sy=-0.015 * w2)

    f.P.add('head', r=3.4 * math.cos(TAU * t / 4.0 - 0.38))

    jw = 3.2 * math.sin(TAU * t / 2.0 - 0.55) + 1.5 * math.sin(TAU * t / 1.0 - 0.25)
    f.P.add('jaw', r=clamp(jw + 1.8, -5.0, 9.8))

    _swim_waves(f, t, amp=1.0)

    lamp_p = 0.042 * math.sin(TAU * t / 2.0 - 0.30)
    f.P.add('lamp', s=lamp_p)
    f.glow['lantern_glow'] = 0.24 + 0.14 * math.sin(TAU * t / 2.0 - 0.30)
    return f


def attack(t):
    """bite_contact @ 0.48s (dur 1.25s): compact coiled S-curve tail kick -> darting bite
    lunge with wide-open underbite chomp & 3-frame snap-shut hitstop (0.48..0.53s) ->
    whipping 8-joint lure overshoot -> brisk pectoral fin-braking drift-back.
    Strict limits: body dx_span <= 74px (<=82), ds <= 0.030 (<=0.035).
    """
    f = _base()
    wind = hold(t, 0.0, 0.24, 0.30, 0.43)
    dart = bump(t, 0.28, 0.41, 0.49)
    lunge = key(t, (0.0, 0.0), (0.29, 0.0), (0.48, 1.0), (0.53, 1.0),
                (0.78, 0.28), (1.02, -0.05), (1.25, 0.0))
    brake = bump(t, 0.56, 0.80, 1.18)

    # Compact forward lunge: +20px wind -> -54px bite (dx_span = 74px <= 82px!)
    f.P.add('body',
            x=clamp(20.0 * wind - 54.0 * lunge, -55.0, 21.0),
            y=20.0 * wind - 12.0 * lunge + 10.0 * brake,
            r=-7.8 * wind + 7.5 * lunge - 2.8 * brake,
            sx=clamp(-0.024 * wind + 0.028 * dart + 0.014 * lunge, -0.030, 0.030),
            sy=clamp(0.026 * wind - 0.026 * dart - 0.012 * lunge, -0.030, 0.030))

    # Expressive head commitment carries the bite reach!
    f.P.add('head', r=clamp(-9.5 * wind + 14.0 * lunge - 3.5 * brake, -10.5, 18.0))

    # Huge underbite chomp: wide open [+10.8] -> crisp snap shut [-6.4] held 3 frames!
    jaw_r = key(t, (0.0, 0.0), (0.23, 10.4), (0.35, 10.8),
                (0.48, -6.4), (0.53, -6.4),
                (0.71, 4.8), (0.86, -2.2), (1.02, 1.4), (1.25, 0.0))
    f.P.add('jaw', r=jaw_r)

    # Explosive S-curve spinal tail propulsion!
    t_vals = []
    for i, (w_deg, l_deg, lag) in enumerate((
        (-22.0, 25.0, 0.00),
        (-26.0, 29.0, 0.028),
        (-11.0, 25.0, 0.056),
    )):
        tw = hold(t - lag, 0.0, 0.24, 0.30, 0.43)
        tl = bump(t - lag, 0.27, 0.46, 0.78)
        tr = kick(t, 0.53 + lag, freq=2.8, damp=4.0) * _env_zero(t, 0.53, 1.25, 0.03, 0.16)
        t_vals.append(w_deg * tw + l_deg * tl + (9.5 if i < 2 else 6.5) * tr)
    _add_tail(f, t_vals[0], t_vals[1], t_vals[2])

    # Crisp fin back-paddle -> streamline dart -> rapid double-flutter brake
    flut = math.sin(TAU * 7.2 * t) * brake
    _add_fin(
        f,
        -26.0 * wind + 28.0 * lunge + 17.0 * flut,
        -22.0 * wind + 24.0 * lunge + 16.0 * math.sin(TAU * 7.2 * t - 0.85) * brake,
        sx0=0.04 * lunge, sy0=-0.065 * lunge,
    )

    # Dorsal bristles back on coil, streams slick during surge
    _add_dorsal(f,
                -12.0 * wind + 14.0 * lunge,
                1.5 * wind + 14.5 * lunge,
                2.0 * wind + 16.5 * lunge)

    # Dynamic 8-joint lure lashes far back on coil, then whips forward slashing over snout!
    for i in range(8):
        lag = i * 0.017
        wb = bump(t - lag, 0.02, 0.26, 0.45)
        ov = bump(t - lag, 0.37, 0.55, 0.84)
        sw = kick(t, 0.55 + lag, freq=2.0, damp=3.1) * _env_zero(t, 0.55, 1.25, 0.04, 0.18)
        ang = -1.10 * LURE_BACK_GAIN[i] * wb + 1.05 * LURE_FWD_GAIN[i] * ov + 0.55 * LURE_FWD_GAIN[i] * sw
        _add_lure(f, i, ang)
    lamp_ov = bump(t, 0.43, 0.59, 0.88)
    lamp_sw = kick(t, 0.59, freq=2.2, damp=3.0) * _env_zero(t, 0.57, 1.25, 0.04, 0.18)
    f.P.add('lamp', r=clamp(20.0 * wind - 23.0 * lamp_ov - 15.0 * lamp_sw, -24.0, 22.0),
            s=0.10 * bump(t, 0.41, 0.50, 0.72))

    f.glow['lantern_glow'] = clamp(0.24 + 0.20 * wind + 0.50 * bump(t, 0.39, 0.50, 0.78), 0.0, 1.0)
    return f


def tail_swipe(t):
    """tail_contact @ 0.36s (dur 0.95s): snappy anchored coil -> explosive staggered
    tail whip-snap peaking at 0.36s -> crisp lure rebound.
    Strict limits: body dx_span <= 30px (<=36), ds <= 0.028 (<=0.035).
    """
    f = _base()
    wind = hold(t, 0.0, 0.15, 0.19, 0.28)
    whip = key(t, (0.0, 0.0), (0.19, 0.0), (0.36, 1.0), (0.40, 0.96),
               (0.62, -0.18), (0.80, 0.06), (0.95, 0.0))

    # Anchored torso recoil: +11px coil -> -18px snap (dx_span = 29px <= 36px!)
    f.P.add('body',
            x=clamp(11.0 * wind - 18.0 * whip, -19.0, 12.0),
            y=14.0 * wind - 12.0 * whip,
            r=8.2 * wind - 8.8 * whip,
            sx=clamp(-0.024 * wind + 0.028 * whip, -0.030, 0.030),
            sy=clamp(0.026 * wind - 0.026 * whip, -0.030, 0.030))
    f.P.add('head', r=clamp(10.5 * wind - 9.5 * whip, -10.5, 16.0))
    f.P.add('jaw', r=clamp(-4.2 * wind + 10.2 * bump(t, 0.24, 0.38, 0.62), -6.2, 10.6))

    # Huge coiled sequential tail whip-crack traveling tail_0 -> tail_1 -> tail_2 -> tail_3!
    t_vals = []
    for i, (w_deg, h_deg, lag) in enumerate((
        (24.0, -29.0, -0.026),
        (28.0, -33.0, 0.004),
        (26.0, -11.5, 0.034),
    )):
        tw = bump(t, 0.0, 0.17 + max(0.0, lag), 0.30 + max(0.0, lag))
        th = key(t, (0.0, 0.0), (0.20 + lag, 0.0), (0.35 + lag, 1.0),
                 (0.41 + lag, 0.88), (0.65 + lag, -0.22), (0.95, 0.0))
        t_vals.append(w_deg * tw + h_deg * th)
    _add_tail(f, t_vals[0], t_vals[1], t_vals[2])

    _add_dorsal(f,
                12.5 * wind - 13.0 * whip,
                13.5 * wind + 4.5 * whip,
                15.0 * wind + 5.5 * whip)
    _add_fin(f, -24.0 * wind + 31.0 * whip, -20.0 * wind + 28.0 * whip,
             sx0=0.035 * whip, sy0=-0.055 * whip)

    for i in range(8):
        lag = i * 0.015
        fw = bump(t - lag, 0.0, 0.18, 0.34)
        bk = bump(t - lag, 0.22, 0.42, 0.72)
        rb = kick(t, 0.42 + lag, freq=2.5, damp=4.1) * _env_zero(t, 0.42, 0.95, 0.03, 0.14)
        ang = 0.78 * LURE_FWD_GAIN[i] * fw - 1.12 * LURE_BACK_GAIN[i] * bk + 0.55 * LURE_FWD_GAIN[i] * rb
        _add_lure(f, i, ang)
    f.P.add('lamp', r=clamp(-16.0 * wind + 19.0 * bump(t, 0.28, 0.46, 0.76), -22.0, 20.0))
    f.glow['lantern_glow'] = clamp(0.24 + 0.28 * bump(t, 0.25, 0.37, 0.62), 0.0, 1.0)
    return f


def cast(t):
    """flash_release @ 0.72s (dur 1.80s): eerie hypnotic hover-rise nodding head forward
    & dipping all 8 lure links toward the player so the swinging lamp swells & flashes
    blinding bright at 0.72s with double shimmer flicker!
    """
    f = _base()
    rise = hold(t, 0.04, 0.52, 1.06, 1.72)
    present = hold(t, 0.22, 0.66, 1.00, 1.56)
    flash_pop = bump(t, 0.62, 0.72, 0.94)
    flash_2 = bump(t, 0.84, 0.94, 1.14)
    sway = math.sin(TAU * 1.45 * t) * present
    trem_env = hold(t, 0.34, 0.64, 0.98, 1.28)
    trem = math.sin(TAU * 10.5 * t) * trem_env

    f.P.add('body',
            x=clamp(10.0 * rise - 26.0 * present, -20.0, 10.0),
            y=54.0 * rise - 18.0 * present - 8.0 * flash_pop + 6.0 * sway,
            r=-6.8 * rise + 11.5 * present + 1.4 * sway,
            sx=clamp(0.022 * rise - 0.018 * flash_pop, -0.028, 0.028),
            sy=clamp(-0.018 * rise + 0.022 * flash_pop, -0.028, 0.028))

    f.P.add('head', r=clamp(-6.0 * rise + 16.5 * present + 2.0 * sway, -10.0, 18.0))
    f.P.add('jaw', r=clamp(8.0 * rise + 2.5 * flash_pop + 0.9 * trem, -4.0, 10.4))

    _add_tail(
        f,
        11.0 * math.sin(TAU * t / 1.4) * rise,
        14.0 * math.sin(TAU * t / 1.4 - 0.65) * rise,
        (10.5 * math.sin(TAU * t / 1.4 - 1.30) + 2.8) * rise,
    )
    _add_fin(
        f,
        -22.0 * rise + 8.5 * trem,
        -18.0 * rise + 9.5 * math.sin(TAU * 10.5 * t - 0.7) * trem_env,
        sx0=0.028 * rise, sy0=-0.038 * rise,
    )
    _add_dorsal(f,
                -11.5 * rise + 3.2 * trem,
                5.5 * rise + 3.4 * math.sin(TAU * 10.5 * t - 0.5) * trem_env,
                7.0 * rise + 4.0 * math.sin(TAU * 10.5 * t - 1.0) * trem_env)

    # All 8 lure links bow forward-left presenting lamp hypnotically (zero pinch!)
    dip_profile = (1.30, 1.35, 1.45, 1.50, 1.55, 1.85, 2.25, 3.60)
    for i in range(8):
        lag = i * 0.022
        dip = hold(t - lag, 0.12, 0.56, 1.00, 1.54)
        pend = math.sin(TAU * 1.8 * t - 0.36 * i) * hold(t, 0.26, 0.60, 1.06, 1.44)
        _add_lure(f, i, dip_profile[i] * dip + (0.34 + 0.07 * i) * pend)

    lamp_swell = 0.14 * flash_pop + 0.10 * flash_2 + 0.05 * present
    f.P.add('lamp',
            r=clamp(-9.0 * math.sin(TAU * 1.8 * t - 2.6) * present + 2.4 * trem, -9.5, 9.5),
            s=lamp_swell)

    charge = 0.36 * hold(t, 0.18, 0.56, 1.04, 1.48)
    flicker = 0.80 * bump(t, 0.52, 0.72, 0.88) + 0.70 * bump(t, 0.80, 0.93, 1.18)
    shimmer = 0.08 * math.sin(TAU * 14.0 * t) * hold(t, 0.64, 0.70, 0.96, 1.08)
    f.glow['lantern_glow'] = clamp(0.24 + charge + max(0.0, flicker) + shimmer, 0.0, 1.0)
    return f


def power_up(t):
    """DISTINCT from `cast` (dur 1.60s): low inhaling dip -> proud upright surge,
    dorsal & pectoral fins fanned wide, goofy double jaw chomp (0.65s & 0.90s),
    lure arched HIGH OVERHEAD like a beacon (opposite of cast's forward dip!),
    steady warm lantern swell. Firm fish body scale |ds| <= 0.030!
    """
    f = _base()
    dive = hold(t, 0.0, 0.28, 0.36, 0.54)
    surge = key(t, (0.0, 0.0), (0.34, 0.0), (0.62, 1.0), (1.02, 0.94),
                (1.30, -0.10), (1.60, 0.0))
    chest = bump(t, 0.42, 0.78, 1.38)

    f.P.add('body',
            x=clamp(10.0 * dive - 8.0 * surge, -10.0, 12.0),
            y=-48.0 * dive + 58.0 * surge,
            r=7.0 * dive - 8.6 * surge,
            sx=clamp(0.018 * dive + 0.028 * chest, -0.030, 0.030),
            sy=clamp(0.016 * dive + 0.026 * chest, -0.030, 0.030))

    f.P.add('head', r=clamp(7.5 * dive - 9.5 * surge, -10.5, 16.0))

    chomp = (key(t, (0.0, 0.0), (0.44, 0.0), (0.56, 10.6), (0.65, -5.6),
                 (0.79, 10.0), (0.90, -5.6), (1.06, 2.2), (1.28, 0.0), (1.60, 0.0))
             - 3.2 * dive)
    f.P.add('jaw', r=clamp(chomp, -6.2, 10.6))

    t_env = _env_zero(t, 0.20, 1.50, 0.12, 0.22)
    _add_tail(
        f,
        15.5 * math.sin(TAU * 2.3 * t) * t_env,
        19.0 * math.sin(TAU * 2.3 * t - 0.65) * t_env,
        (12.5 * math.sin(TAU * 2.3 * t - 1.30) + 3.2) * t_env,
    )

    _add_fin(f, 24.0 * dive - 30.0 * surge, 20.0 * dive - 26.0 * surge,
             sx0=0.045 * chest, sy0=0.055 * chest)
    _add_dorsal(f,
                11.0 * dive - 13.0 * surge + 3.5 * math.sin(TAU * 3.6 * t) * chest,
                12.0 * dive + 8.0 * surge + 4.5 * math.sin(TAU * 3.6 * t - 0.7) * chest,
                13.0 * dive + 10.5 * surge + 5.0 * math.sin(TAU * 3.6 * t - 1.4) * chest)

    # High upright beacon arch (negative r raises stalk proudly overhead!)
    beacon_profile = (-6.8, -6.5, -5.8, -4.6, -2.5, 1.5, 4.0, 8.0)
    for i in range(8):
        lag = i * 0.018
        up = hold(t - lag, 0.36, 0.66, 1.00, 1.46)
        dv = bump(t - lag, 0.02, 0.28, 0.50)
        _add_lure(f, i, -2.4 * dv + beacon_profile[i] * up)
    f.P.add('lamp', r=14.0 * surge, s=0.10 * chest)

    f.glow['lantern_glow'] = clamp(0.22 + 0.56 * hold(t, 0.32, 0.68, 1.02, 1.48), 0.0, 1.0)
    return f


def guard(t):
    """guard_release @ 0.42s (dur 1.25s): ALL bones active defensive abyssal shadow tuck!
    Drops low, clamps jaw shut, curls tail & fins tight around flanks, flattens dorsal,
    ducks all 8 lure links tight overhead, dims lantern_glow nearly dark.
    """
    f = _base()
    tuck = key(t, (0.0, 0.0), (0.28, 0.78), (0.42, 1.04), (0.50, 1.0),
               (0.78, 0.98), (1.06, -0.06), (1.25, 0.0))
    shiver = math.sin(TAU * 9.0 * t) * hold(t, 0.42, 0.48, 0.76, 0.86)
    tk = max(0.0, tuck)

    f.P.add('body',
            x=clamp(20.0 * tuck + 2.0 * shiver, -4.0, 22.0),
            y=-58.0 * tuck,
            r=8.5 * tuck + 0.8 * shiver,
            sx=clamp(-0.028 * tuck, -0.030, 0.030),
            sy=clamp(0.028 * tuck, -0.030, 0.030))

    f.P.add('head', x=12.0 * tk, r=12.5 * tuck)
    f.P.add('jaw', r=clamp(-6.3 * tk, -6.5, 4.0))

    _add_tail(f,
              -22.0 * tuck + 1.8 * shiver,
              -26.0 * tuck + 1.8 * shiver,
              -10.5 * tuck + 1.4 * shiver)
    _add_fin(f, -28.0 * tuck, -24.0 * tuck, sx0=0.045 * tk, sy0=-0.08 * tk)
    _add_dorsal(f, -12.5 * tuck, -1.8 * tuck, -3.2 * tuck)

    duck_profile = (-7.5, -7.0, -5.8, -4.0, -1.5, 2.5, 4.0, 6.0)
    for i in range(8):
        lag = i * 0.012
        lt = hold(t - lag, 0.02, 0.40, 0.78, 1.18)
        _add_lure(f, i, duck_profile[i] * lt)
    f.P.add('lamp', r=-14.0 * tk, s=-0.06 * tk)

    f.glow['lantern_glow'] = clamp(0.24 * (1.0 - 0.94 * hold(t, 0.06, 0.38, 0.82, 1.18)), 0.0, 1.0)
    return f


def hurt(t):
    """dur 0.65s: ALL bones active surprised knockback recoil, wide-open flopping jaw,
    frantic flapping fins, delayed 8-link lure whip, erratic lantern flicker!
    Strict limits: body dx_span <= 34px (<=40), ds <= 0.030 (<=0.035).
    """
    f = _base()
    imp = key(t, (0.0, 0.0), (0.095, 1.0), (0.20, 0.62), (0.37, -0.24),
              (0.51, 0.09), (0.65, 0.0))
    flap_env = _env_zero(t, 0.02, 0.62, 0.03, 0.14)
    flap = math.sin(TAU * 8.0 * t) * flap_env

    # Compact knockback: +27px -> -6.5px (dx_span = 33.5px <= 40px!)
    f.P.add('body',
            x=clamp(27.0 * imp, -7.0, 28.0),
            y=-22.0 * imp,
            r=-9.5 * imp,
            sx=clamp(-0.028 * imp, -0.030, 0.030),
            sy=clamp(0.030 * imp, -0.030, 0.030))

    f.P.add('head', r=clamp(-10.2 * imp, -10.5, 10.0))
    jw = 10.6 * bump(t, 0.0, 0.12, 0.48) - 4.2 * bump(t, 0.42, 0.52, 0.65)
    f.P.add('jaw', r=jw)

    t_env = _env_zero(t, 0.0, 0.65, 0.02, 0.12)
    _add_tail(
        f,
        22.0 * kick(t, 0.02, freq=3.6, damp=4.3) * t_env,
        26.0 * kick(t, 0.045, freq=3.6, damp=4.3) * t_env,
        16.0 * kick(t, 0.07, freq=3.6, damp=4.3) * t_env,
    )
    _add_fin(
        f,
        -12.0 * imp + 18.0 * flap,
        -10.0 * imp + 16.0 * math.sin(TAU * 8.0 * t - 0.85) * flap_env,
        sx0=0.025 * abs(imp), sy0=-0.045 * abs(imp),
    )
    _add_dorsal(f, -12.5 * imp, 6.5 * max(0.0, imp), 8.0 * max(0.0, imp))

    l_env = _env_zero(t, 0.0, 0.65, 0.02, 0.13)
    for i in range(8):
        wh = kick(t, 0.015 + 0.022 * i, freq=2.8, damp=3.7) * l_env
        gain = LURE_FWD_GAIN[i] if wh >= 0.0 else LURE_BACK_GAIN[i]
        _add_lure(f, i, 1.12 * gain * wh)
    lamp_w = kick(t, 0.11, freq=3.0, damp=3.1) * _env_zero(t, 0.06, 0.65, 0.03, 0.13)
    f.P.add('lamp', r=clamp(-23.0 * lamp_w, -24.0, 22.0))

    flick = (0.34 * bump(t, 0.0, 0.08, 0.17)
             - 0.21 * bump(t, 0.15, 0.24, 0.34)
             + 0.26 * bump(t, 0.32, 0.41, 0.54))
    f.glow['lantern_glow'] = clamp(0.24 + flick, 0.02, 0.92)
    return f


def _dead_rest_pose(f, u_body, u_head=None, u_append=None, lure_u=None,
                    u_lamp=None, u_jaw=None, u_tint=None, glow_val=0.0):
    """Peaceful horizontal deep-sea floor rest pose (`u` in 0..1).
    Belly rests softly RIGHT on cave floor y=0 (body y=-296, r=+8.5 deg <= 12 deg —
    ZERO +40 deg plastic torpedo nose-dive!), body scale |ds| <= 0.024 (<= 0.035),
    jaw hanging lax open (+10 deg), tail/fins/dorsal flopped heavy downward,
    8-joint lure stalk draped gracefully forward-down with dark lamp near open snout,
    cool deep-abyss desaturated tint (0.66, 0.70, 0.74, 1.0).
    """
    hb = ease(u_body)
    hh = ease(u_body if u_head is None else u_head)
    ha = ease(u_body if u_append is None else u_append)
    hj = ease(u_body if u_jaw is None else u_jaw)
    ht = ease(u_body if u_tint is None else u_tint)
    hl_tip = ease(u_body if u_lamp is None else u_lamp)

    f.P.add('body',
            x=0.0,
            y=-296.0 * hb,
            r=8.5 * hb,
            sx=0.020 * hb,
            sy=-0.022 * hb)

    f.P.add('head', r=19.0 * hh)
    f.P.add('jaw', r=10.0 * hj)

    # Flopped heavy downward resting appendages (-r drops down toward floor!)
    _add_tail(f, -13.5 * ha, -15.5 * ha, -9.5 * ha, -8.5 * ha)
    _add_fin(f, -21.0 * ha, -17.0 * ha, -13.0 * ha, sx0=0.032 * ha, sy0=-0.050 * ha)
    _add_dorsal(f, -11.5 * ha, -1.7 * ha, -2.4 * ha, -6.0 * ha)

    for i, ang in enumerate(DEAD_LURE_DRAPE):
        lu = ease(lure_u[i]) if lure_u is not None else hb
        _add_lure(f, i, ang * lu)
    f.P.add('lamp', r=-13.0 * hl_tip)

    f.glow['lantern_glow'] = clamp(glow_val, 0.0, 1.0)
    # Cool deep-abyss desaturated tint (0.66, 0.70, 0.74, 1.0)
    f.tint = (
        1.0 - 0.34 * ht,
        1.0 - 0.30 * ht,
        1.0 - 0.26 * ht,
        1.0,
    )


def die(t):
    """collapse @ 1.35s (dur 1.80s) — Deep-sea dying lamp & falling-leaf sink!
      Beat 1 (0.00-0.40s): Shocked suffocating gill/jaw DOUBLE-GASP, frantic weak
                           double-burst pectoral paddling fighting buoyancy loss,
                           lantern_glow SOS flare spike (0.95) -> collapse dim (0.22)!
      Beat 2 (0.40-1.30s): Weightless falling-leaf S-curve sink to y=0 (body r rocking
                           -7 -> +11 -> -4 -> +9 deg, x soft pendulum +-11px, span <= 24px!)
                           with TRUE hydrodynamic water drag: dorsal_0..3, fin_0..2, and
                           tail_0..3 billow UPWARD (+r) while descending!
      Beat 3 (0.52-1.42s): Cascading 8-joint lure stalk drape (0.045s lag per bone!) laying
                           dark lamp gently in front of open snout + 3 dying filament blinks
                           (0.58s -> 0.55, 0.94s -> 0.32, 1.26s -> 0.14 -> 0.00 pitch dark!).
      Beat 4 (1.32-1.80s): Soft sandy belly-touchdown @ 1.35s -> tail/fins/dorsal flop DOWN
                           0.16s AFTER body stops (heavy delayed follow-through settle!),
                           lax open jaw, cool abyssal tint (0.66, 0.70, 0.74).
    Strict limits: body dx_span <= 24px (<=28), end r = +8.5 deg (<=12), ds <= 0.030 (<=0.035).
    """
    f = _base(0.0)

    # Vertical weightless sink (Beat 1 hover bob -> Beat 2 smooth drift -> 1.35s touchdown)
    u_sink = seg(t, 0.38, 1.35)
    # Smooth ease with gentle slowing right before touching the sandy floor
    h_sink = ease(u_sink)

    # Touchdown cushion right at 1.35s (soft belly kiss, strictly 0 at 1.80s!)
    touch = bump(t, 1.30, 1.38, 1.56)

    # Head nods forward during sink & settles right on 1.36s
    u_head = seg(t, 0.54, 1.36)
    # Appendages DO NOT flop down until 0.16s AFTER body stops (1.32 -> 1.58s)!
    u_append = seg(t, 1.32, 1.58)
    # Cascading 8-joint lure stalk drape starting 0.52s with EXACT 0.045s lag per bone!
    lure_u = [seg(t, 0.52 + 0.045 * i, 1.04 + 0.045 * i) for i in range(8)]
    u_lamp = seg(t, 0.88, 1.42)
    u_jaw = seg(t, 0.44, 1.26)
    u_tint = seg(t, 0.36, 1.42)

    # Lantern glow: SOS flare (0.95 @ 0.10s) -> dim 0.22 @ 0.36s -> 3 dying filament blinks -> 0.00!
    if t >= 1.35:
        glow = 0.0
    else:
        sos = 0.73 * bump(t, 0.0, 0.10, 0.34)
        base_g = 0.22 * (1.0 - ease(seg(t, 0.36, 1.22)))
        blink1 = 0.40 * bump(t, 0.51, 0.58, 0.66)   # peaks ~0.55
        blink2 = 0.26 * bump(t, 0.88, 0.94, 1.01)   # peaks ~0.32
        blink3 = 0.14 * bump(t, 1.20, 1.26, 1.34)   # peaks ~0.14
        glow = clamp(base_g + sos + blink1 + blink2 + blink3, 0.0, 0.96)

    _dead_rest_pose(
        f, u_sink, u_head=u_head, u_append=u_append,
        lure_u=lure_u, u_lamp=u_lamp, u_jaw=u_jaw, u_tint=u_tint, glow_val=glow,
    )

    # Override body r & x directly for EXACT falling-leaf buoyancy rock (-7 -> +11 -> -4 -> +9 -> +8.5)!
    leaf_r_target = key(
        t,
        (0.00, 0.0),
        (0.11, -6.2),   # Beat 1 gasp #1
        (0.21, 2.2),
        (0.31, -4.4),   # Beat 1 gasp #2
        (0.48, -7.0),   # Beat 2 falling-leaf rock left-up
        (0.76, 11.0),   # falling-leaf rock nose-down
        (1.02, -4.0),   # falling-leaf rock back-up
        (1.26, 9.5),    # final rock toward floor
        (1.35, 8.5),    # belly touchdown
        (1.44, 10.0),   # gentle sandy roll cushion
        (1.62, 8.2),
        (1.80, 8.5),    # exact match to _dead_rest_pose(1.0) = +8.5 deg!
    )
    # Soft pendulum x drift synchronized with leaf rock ([-12, +11], dx_span = 23px <= 28px!)
    leaf_x = key(
        t,
        (0.00, 0.0),
        (0.12, 5.5),
        (0.36, -4.0),
        (0.60, 11.0),
        (0.88, -11.5),
        (1.16, 7.5),
        (1.35, 0.0),
        (1.80, 0.0),
    )
    # Beat 1 startled hover bob + Beat 4 soft floor kiss
    bob_y = 18.0 * bump(t, 0.0, 0.11, 0.23) + 10.0 * bump(t, 0.22, 0.32, 0.42) - 6.0 * touch
    base_br = 8.5 * h_sink
    f.P.add('body',
            x=leaf_x,
            y=bob_y,
            r=leaf_r_target - base_br,
            sx=0.010 * touch - 0.016 * bump(t, 0.0, 0.11, 0.28),
            sy=-0.010 * touch + 0.018 * bump(t, 0.0, 0.11, 0.28))

    # Beat 1: Shocked suffocating DOUBLE-GASP (jaw wide open twice!) + head tilt back
    gasp1 = bump(t, 0.0, 0.11, 0.21)
    gasp2 = bump(t, 0.21, 0.31, 0.43)
    close_mid = bump(t, 0.16, 0.20, 0.25)
    f.P.add('head', r=-8.5 * gasp1 - 5.5 * gasp2 + 2.2 * touch)
    # Only add gasp jaw deltas while u_jaw is still 0 (strictly inside +10.8 zero-fold!)
    cur_jaw = f.P.get('jaw', (0, 0, 0, 1, 1))[0]
    add_jaw = 10.6 * gasp1 - 4.0 * close_mid + 10.2 * gasp2 + 0.6 * touch
    f.P.add('jaw', r=clamp(cur_jaw + add_jaw, -6.2, 10.8) - cur_jaw)

    # Beat 1: Frantic weak double-burst fin paddling & tail flutters fighting buoyancy loss
    burst1 = bump(t, 0.02, 0.11, 0.22)
    burst2 = bump(t, 0.22, 0.31, 0.42)
    panic = burst1 + 0.68 * burst2
    pf = math.sin(TAU * 11.5 * t) * panic
    pf2 = math.sin(TAU * 11.5 * t - 0.85) * panic

    # Beat 2: HYDRODYNAMIC WATER DRAG while sinking DOWN (0.38..1.35s)!
    # Tail, fins, and dorsal BILLOW/TRAIL UPWARD (+r) through dense water resistance,
    # then release abruptly after 1.35s so _dead_rest_pose flops them heavy DOWNWARD!
    drag = hold(t, 0.38, 0.60, 1.24, 1.44)
    ripple = math.sin(TAU * 2.1 * (t - 0.38)) * drag
    ripple1 = math.sin(TAU * 2.1 * (t - 0.38) - 0.7) * drag
    ripple2 = math.sin(TAU * 2.1 * (t - 0.38) - 1.4) * drag
    # Delayed flop bounce at 1.56..1.74s (after the 0.16s post-touchdown flop!)
    flop_reb = bump(t, 1.54, 1.63, 1.78)

    # Set combined tail, fin, dorsal cleanly (respecting exact zero-fold bounds!)
    bt0 = f.P.get('tail_0', (0,0,0,1,1))[0]
    bt1 = f.P.get('tail_1', (0,0,0,1,1))[0]
    bt2 = f.P.get('tail_2', (0,0,0,1,1))[0]
    bt3 = f.P.get('tail_3', (0,0,0,1,1))[0]
    _add_tail(
        f,
        (19.0 * drag + 6.5 * ripple + 14.0 * pf + 4.2 * flop_reb) - (bt0 - clamp(bt0, -30, 30)),
        (23.0 * drag + 8.0 * ripple1 + 17.0 * pf2 + 5.0 * flop_reb) - (bt1 - clamp(bt1, -34, 32)),
        (21.0 * drag + 6.0 * ripple2 + 12.0 * pf2 + 3.5 * flop_reb) - (bt2 - clamp(bt2, -12, 28)),
        (16.0 * drag + 5.0 * ripple2 + 9.0 * pf2 + 2.8 * flop_reb) - (bt3 - clamp(bt3, -18, 24)),
    )
    # Clamp final cumulative values safely
    for bn, lo, hi in (('tail_0', -28.0, 18.0), ('tail_1', -34.0, 32.0), ('tail_2', -12.0, 28.0)):
        r0, x0, y0, sx0, sy0 = f.P[bn]
        f.P[bn] = (clamp(r0, lo, hi), x0, y0, sx0, sy0)

    _add_fin(
        f,
        22.0 * drag + 4.0 * ripple + 17.0 * pf + 4.5 * flop_reb,
        18.0 * drag + 4.5 * ripple1 + 15.0 * pf2 + 4.0 * flop_reb,
        16.0 * drag + 4.0 * ripple2 + 13.0 * pf2 + 3.0 * flop_reb,
    )
    for bn, lo, hi in (('fin_0', -23.0, 23.0), ('fin_1', -18.5, 19.5)):
        r0, x0, y0, sx0, sy0 = f.P[bn]
        f.P[bn] = (clamp(r0, lo, hi), x0, y0, sx0, sy0)

    _add_dorsal(
        f,
        10.5 * drag + 2.5 * ripple - 8.0 * gasp1 + 2.2 * flop_reb,
        7.0 * drag + 2.0 * ripple1 + 4.0 * panic + 1.2 * flop_reb,
        7.0 * drag + 2.0 * ripple2 + 4.5 * panic + 1.4 * flop_reb,
        9.0 * drag + 2.5 * ripple2 + 4.0 * panic + 1.2 * flop_reb,
    )
    for bn, lo, hi in (('dorsal_0', -13.0, 11.0), ('dorsal_1', -1.8, 6.8), ('dorsal_2', -2.5, 6.0)):
        r0, x0, y0, sx0, sy0 = f.P[bn]
        f.P[bn] = (clamp(r0, lo, hi), x0, y0, sx0, sy0)

    # Early upward buoyancy trail on lure_0..7 before each link cascades forward-down!
    for i in range(8):
        t_start = 0.52 + 0.045 * i
        float_up = bump(t, 0.04, 0.24 + 0.025 * i, t_start + 0.22)
        if float_up > 1e-5:
            cur_l = f.P.get(f'lure_{i}', (0, 0, 0, 1, 1))[0]
            delta_l = -0.62 * LURE_BACK_GAIN[i] * float_up
            f.P.add(f'lure_{i}', r=delta_l)
            lo = (-11.5, -11.5, -10.5, -10.5, -10.5, -10.5, -10.5, -12.5)[i]
            hi = (2.1, 2.2, 2.5, 2.7, 2.9, 3.5, 4.4, 10.5)[i]
            r0, x0, y0, sx0, sy0 = f.P[f'lure_{i}']
            f.P[f'lure_{i}'] = (clamp(r0, lo, hi), x0, y0, sx0, sy0)

    # Tiny dying bulb scale pulse synced with SOS flare & blinks #1/#2 + soft settle rock @ 1.42s
    lamp_pulse = 0.08 * bump(t, 0.0, 0.10, 0.28) + 0.045 * bump(t, 0.51, 0.58, 0.66) + 0.025 * bump(t, 0.88, 0.94, 1.01)
    lamp_rock = 6.5 * bump(t, 1.38, 1.48, 1.66) + 12.0 * bump(t, 0.06, 0.30, 0.86)
    f.P.add('lamp', r=lamp_rock, s=lamp_pulse)
    r0, x0, y0, sx0, sy0 = f.P['lamp']
    f.P['lamp'] = (clamp(r0, -24.0, 22.0), x0, y0, sx0, sy0)
    return f


def revive(t):
    """dur 1.60s: EXACT match to `die(1.80)` at t=0 -> TWO warm ignition sparks relighting
    the lamp (0.14s & 0.36s) -> groggy jaw snap -> buoyant tail/fin lift upright!
    """
    f = _base(0.0)
    u = 1.0 - ease(seg(t, 0.42, 1.30))
    lure_u = [1.0 - ease(seg(t, 0.48 + 0.025 * i, 1.24 + 0.025 * i)) for i in range(8)]

    spark1 = 0.38 * bump(t, 0.08, 0.15, 0.26)
    spark2 = 0.62 * bump(t, 0.27, 0.37, 0.52)
    glow = clamp(0.24 * ease(seg(t, 0.42, 1.24)) + spark1 + spark2, 0.0, 0.92)

    _dead_rest_pose(f, u, lure_u=lure_u, u_lamp=lure_u[-1], glow_val=glow)

    swim_env = bump(t, 0.40, 0.90, 1.56)
    _swim_waves(f, t, amp=0.85 * swim_env, speed=1.55, dorsal_scale=0.55, lure_scale=0.45)

    # Keep body angles & scale strictly inside V3 limits + gentle hover overshoot
    over = key(t, (0.0, 0.0), (1.06, 0.0), (1.29, 1.0), (1.46, -0.24), (1.60, 0.0))
    f.P.add('body',
            x=-9.0 * math.sin(TAU * (t - 0.40) / 1.1) * swim_env,
            y=20.0 * over,
            r=-4.5 * over)
    f.P.add('jaw', r=-5.5 * bump(t, 0.48, 0.60, 0.78))
    f.P.add('lamp', s=0.06 * spark1 + 0.09 * spark2)

    # Re-clamp cumulative additive angles safely against triangle folds
    for bn, lo, hi in (
        ('jaw', -6.5, 10.8),
        ('tail_0', -30.0, 30.0), ('tail_1', -34.0, 32.0), ('tail_2', -12.0, 28.0),
        ('fin_0', -23.0, 23.0), ('fin_1', -18.5, 19.5),
        ('dorsal_0', -13.0, 11.0), ('dorsal_1', -1.8, 7.5), ('dorsal_2', -2.5, 7.5),
    ):
        if bn in f.P:
            r0, x0, y0, sx0, sy0 = f.P[bn]
            f.P[bn] = (clamp(r0, lo, hi), x0, y0, sx0, sy0)
    for i in range(8):
        bn = f'lure_{i}'
        if bn in f.P:
            lo = (-11.5, -11.5, -10.5, -10.5, -10.5, -10.5, -10.5, -12.5)[i]
            hi = (2.1, 2.2, 2.5, 2.7, 2.9, 3.5, 4.4, 10.5)[i]
            r0, x0, y0, sx0, sy0 = f.P[bn]
            f.P[bn] = (clamp(r0, lo, hi), x0, y0, sx0, sy0)
    return f


def summon(t):
    """dur 1.30s: graceful buoyant S-curve emerge from lower-right shadow with brisk
    spinal tail beats, trailing lure whip, and blooming warm lantern (ds <= 0.028).
    """
    f = _base()
    h = 1.0 - ease(seg(t, 0.0, 0.92))
    over = key(t, (0.0, 0.0), (0.72, 0.0), (0.94, 1.0), (1.14, -0.22), (1.30, 0.0))

    f.P.add('body',
            x=64.0 * h - 10.0 * over,
            y=-92.0 * h + 16.0 * over + 14.0 * math.sin(math.pi * h),
            r=-8.8 * h + 4.2 * over,
            sx=clamp(0.024 * h - 0.015 * over, -0.028, 0.028),
            sy=clamp(-0.022 * h + 0.015 * over, -0.028, 0.028))
    f.P.add('head', r=-6.0 * h + 4.0 * over)
    f.P.add('jaw', r=5.5 * h + 3.2 * bump(t, 0.64, 0.84, 1.14))

    _swim_waves(f, t, amp=1.0 * ease(1.0 - seg(t, 0.65, 1.30)), speed=1.55,
                dorsal_scale=0.65, lure_scale=0.45)
    for i in range(8):
        _add_lure(f, i, -0.60 * LURE_BACK_GAIN[i] * h + 0.65 * LURE_FWD_GAIN[i] * over)
    f.P.add('lamp', r=16.0 * h - 14.0 * over, s=0.08 * bump(t, 0.62, 0.82, 1.12))

    f.glow['lantern_glow'] = clamp(0.04 + 0.20 * ease(seg(t, 0.10, 0.78))
                                   + 0.30 * bump(t, 0.56, 0.80, 1.14), 0.0, 1.0)
    return f


FUNCS = {
    'idle_loop': idle,
    'attack': attack,
    'tail_swipe': tail_swipe,
    'cast': cast,
    'guard': guard,
    'hurt': hurt,
    'die': die,
    'revive': revive,
    'summon': summon,
    'power_up': power_up,
}
