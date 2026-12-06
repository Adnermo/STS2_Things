"""Weightless, mildly goofy deep-sea anglerfish whose danger comes from the hypnotic lantern.

All 20 effective bones (body, head, jaw, tail_0..2, fin_0..1, dorsal_0..2, lure_0..7, lamp)
articulate strictly inside the continuous weighted mesh's zero-fold rotation envelope:
  head: [-10, +24], jaw: [-6.5, +11.5], tail_0: [-30, +30], tail_1: [-32, +30], tail_2: [-13, +28],
  fin_0/1: [-34, +34], dorsal_0: [-14, +20], dorsal_1: [-2.8, +18], dorsal_2: [-4.0, +20],
  lure_0..7: stiffer at root (+r <= 3.5..5), whippier toward tip (+r <= 14..24), -r huge [-14..-26]!
Volume-preserving scale throughout (min_sy >= 0.85, min_area >= 0.88).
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

# Flexible fishing-rod taper for the 8-link lure stalk:
# Tight inner curve (+r, forward dip) stays gentler across lure_0..6 so the curved stalk
# mesh never pinches at lure_4; opening the arch (-r, back whip) has generous room!
LURE_FWD_GAIN = (1.5, 1.5, 1.6, 1.7, 1.7, 2.2, 3.0, 5.2)
LURE_BACK_GAIN = (4.8, 4.6, 4.2, 3.8, 3.4, 3.0, 2.8, 4.0)


def _base(glow=0.22):
    f = Frame()
    f.glow = {'lantern_glow': glow}
    return f


def _env_zero(t, t0, t1, fade_in=0.05, fade_out=0.16):
    return ease(seg(t, t0, t0 + fade_in)) * (1.0 - ease(seg(t, t1 - fade_out, t1)))


def _add_dorsal(f, d0, d1, d2):
    """Apply dorsal crest wave respecting both front & rear back-reattachment fold limits."""
    f.P.add('dorsal_0', r=clamp(d0, -13.0, 11.0))
    f.P.add('dorsal_1', r=clamp(d1, -1.8, 7.5))
    f.P.add('dorsal_2', r=clamp(d2, -2.5, 7.5))


def _add_lure(f, idx, r):
    """Apply lure_i rotation clamped strictly inside the cumulative chain zero-fold envelope."""
    lo = (-11.0, -11.0, -10.0, -10.0, -10.0, -10.0, -10.0, -12.0)[idx]
    hi = (2.4, 2.4, 2.8, 3.0, 3.2, 3.8, 4.8, 12.0)[idx]
    f.P.add(f'lure_{idx}', r=clamp(r, lo, hi))


def _swim_waves(f, t, amp=1.0, speed=1.0, tail_scale=1.0, fin_scale=1.0,
                dorsal_scale=1.0, lure_scale=1.0):
    """Layered hydrodynamic waves propagating down tail_0..2, fin_0..1, dorsal_0..2, and lure_0..7."""
    # Sweeping C/S-wave propulsion down tail_0..2 (tail_2 biased slightly > -12 deg)
    ts = amp * tail_scale
    if abs(ts) > 1e-5:
        f.P.add('tail_0', r=ts * 10.5 * math.sin(TAU * speed * t / 2.0))
        f.P.add('tail_1', r=ts * 13.5 * math.sin(TAU * speed * t / 2.0 - 0.68))
        f.P.add('tail_2', r=clamp(ts * 10.5 * math.sin(TAU * speed * t / 2.0 - 1.36) + 2.0 * ts, -11.5, 24.0))

    # Brisk pectoral fin sculling (volume-preserving sy >= 0.92)
    fs = amp * fin_scale
    if abs(fs) > 1e-5:
        fw = math.sin(TAU * speed * t / 1.0)
        f.P.add('fin_0', r=fs * 14.5 * fw, sx=0.032 * fs * fw, sy=-0.052 * fs * fw)
        f.P.add('fin_1', r=fs * 13.5 * math.sin(TAU * speed * t / 1.0 - 0.85))

    # Rolling dorsal crest wave across all 3 dorsal bones (biased positive to stay zero-fold!)
    ds = amp * dorsal_scale
    if abs(ds) > 1e-5:
        d0 = ds * 6.5 * math.sin(TAU * speed * t / 2.0 - 0.25)
        d1 = ds * (3.6 + 4.8 * math.sin(TAU * speed * t / 2.0 - 0.85))
        d2 = ds * (4.2 + 5.8 * math.sin(TAU * speed * t / 2.0 - 1.45))
        _add_dorsal(f, d0, d1, d2)

    # Continuous hypnotic pendulum ripple down ALL 8 lure stalk bones + dangling lamp!
    ls = amp * lure_scale
    if abs(ls) > 1e-5:
        for i in range(8):
            s = math.sin(TAU * speed * t / 4.0 - 0.45 * i)
            gain = (0.72 * LURE_FWD_GAIN[i]) if s >= 0.0 else (0.78 * LURE_BACK_GAIN[i])
            _add_lure(f, i, ls * gain * s)
        f.P.add('lamp', r=-ls * 15.0 * math.sin(TAU * speed * t / 4.0 - 3.30))


def idle(t):
    """Graceful figure-8 buoyant hover, sweeping tail C-wave, sculling fins, rolling dorsal,
    hypnotic 8-link lure pendulum ripple, mildly goofy breathing jaw, warm pulsing glow.
    """
    f = _base()
    w4 = math.sin(TAU * t / 4.0)
    c4 = math.cos(TAU * t / 4.0)
    w2 = math.sin(TAU * t / 2.0)

    # True figure-8 hover: nose pitches UP (r < 0) while rising (c4 > 0), DOWN while dipping
    f.P.add('body',
            x=-10.0 * w2,
            y=24.0 * w4,
            r=-4.6 * c4,
            sx=0.026 * w2,
            sy=-0.024 * w2)

    # Head gently counter-stabilizes eye line with slight lag
    f.P.add('head', r=2.8 * math.cos(TAU * t / 4.0 - 0.38))

    # Mildly goofy rhythmic gill/jaw breathing chatter
    jw = 2.8 * math.sin(TAU * t / 2.0 - 0.55) + 1.3 * math.sin(TAU * t / 1.0 - 0.25)
    f.P.add('jaw', r=clamp(jw + 1.5, -5.0, 9.5))

    _swim_waves(f, t, amp=1.0)

    lamp_p = 0.040 * math.sin(TAU * t / 2.0 - 0.30)
    f.P.add('lamp', s=lamp_p)
    f.glow['lantern_glow'] = 0.24 + 0.13 * math.sin(TAU * t / 2.0 - 0.30)
    return f


def attack(t):
    """bite_contact @ 0.48s (dur 1.25s): coiled S-bend backing up with wide-open underbite ->
    surging dart lunge LEFT with 3-frame snap-shut hitstop (0.48..0.53s) ->
    forward lure whip overshoot -> buoyant fin-braking drift-back.
    """
    f = _base()
    wind = hold(t, 0.0, 0.24, 0.30, 0.44)
    dart = bump(t, 0.29, 0.42, 0.50)
    # 3-frame hit-stop plateau at 0.48..0.53s
    lunge = key(t, (0.0, 0.0), (0.29, 0.0), (0.48, 1.0), (0.53, 1.0),
                (0.78, 0.32), (1.02, -0.06), (1.25, 0.0))
    brake = bump(t, 0.56, 0.80, 1.18)

    f.P.add('body',
            x=48.0 * wind - 168.0 * lunge,
            y=26.0 * wind - 14.0 * lunge + 12.0 * brake,
            r=-12.5 * wind + 10.5 * lunge - 4.0 * brake,
            sx=-0.058 * wind + 0.085 * dart + 0.032 * lunge,
            sy=0.062 * wind - 0.075 * dart - 0.028 * lunge)

    f.P.add('head', r=clamp(-7.5 * wind + 8.5 * lunge - 2.5 * brake, -9.5, 16.0))

    # Jaw swings WIDE OPEN inside fold-safe [+10.8] showing underbite teeth, snaps SHUT on 0.48..0.53s!
    jaw_r = key(t, (0.0, 0.0), (0.24, 10.2), (0.35, 10.8),
                (0.48, -6.2), (0.53, -6.2),
                (0.72, 4.2), (0.86, -2.0), (1.02, 1.2), (1.25, 0.0))
    f.P.add('jaw', r=jaw_r)

    # Tail coils DOWN-back during windup, whips UP-kick during dart lunge!
    for i, (w_deg, l_deg, lag) in enumerate((
        (-16.0, 20.0, 0.00),
        (-20.0, 24.0, 0.03),
        (-9.5, 22.0, 0.06),
    )):
        tw = hold(t - lag, 0.0, 0.24, 0.30, 0.44)
        tl = bump(t - lag, 0.28, 0.47, 0.78)
        tr = kick(t, 0.54 + lag, freq=2.6, damp=4.2) * _env_zero(t, 0.54, 1.25, 0.03, 0.16)
        ang = w_deg * tw + l_deg * tl + (8.0 if i < 2 else 5.5) * tr
        if i == 2:
            ang = clamp(ang, -11.0, 26.0)
        f.P.add(f'tail_{i}', r=ang)

    # Fins back-paddle on windup, streamline on dart, brisk double-flutter brake on drift-back
    flut = math.sin(TAU * 6.5 * t) * brake
    f.P.add('fin_0',
            r=-22.0 * wind + 24.0 * lunge + 15.0 * flut,
            sx=0.05 * lunge, sy=-0.08 * lunge)
    f.P.add('fin_1',
            r=-18.0 * wind + 20.0 * lunge + 14.0 * math.sin(TAU * 6.5 * t - 0.8) * brake)

    # Dorsal bristles back during coil (`dorsal_0` lifts -10), folds slick during lunge (`+12..+15`)
    _add_dorsal(f,
                -10.0 * wind + 12.0 * lunge,
                1.5 * wind + 13.5 * lunge,
                2.0 * wind + 15.0 * lunge)

    # Tapered 8-link lure whips way BACK on coil, then snaps & overshoots FORWARD over face!
    for i in range(8):
        lag = i * 0.018
        wb = bump(t - lag, 0.02, 0.27, 0.46)
        ov = bump(t - lag, 0.38, 0.56, 0.84)
        sw = kick(t, 0.56 + lag, freq=1.9, damp=3.2) * _env_zero(t, 0.56, 1.25, 0.04, 0.18)
        ang = -0.95 * LURE_BACK_GAIN[i] * wb + 1.05 * LURE_FWD_GAIN[i] * ov + 0.55 * LURE_FWD_GAIN[i] * sw
        _add_lure(f, i, ang)
    lamp_ov = bump(t, 0.44, 0.60, 0.88)
    lamp_sw = kick(t, 0.60, freq=2.1, damp=3.0) * _env_zero(t, 0.58, 1.25, 0.04, 0.18)
    f.P.add('lamp', r=clamp(18.0 * wind - 22.0 * lamp_ov - 14.0 * lamp_sw, -24.0, 22.0),
            s=0.09 * bump(t, 0.42, 0.50, 0.72))

    # Lantern flares brightly on chomp!
    f.glow['lantern_glow'] = clamp(0.24 + 0.18 * wind + 0.46 * bump(t, 0.40, 0.50, 0.78), 0.0, 1.0)
    return f


def tail_swipe(t):
    """tail_contact @ 0.36s (dur 0.95s): snappy coiled pivot -> explosive staggered tail whip-arc
    hitting 0.36s (crisp for consecutive multi-hits!) -> lure whip follow-through & clean recovery.
    """
    f = _base()
    wind = hold(t, 0.0, 0.15, 0.19, 0.28)
    whip = key(t, (0.0, 0.0), (0.19, 0.0), (0.36, 1.0), (0.40, 0.96),
               (0.62, -0.18), (0.80, 0.06), (0.95, 0.0))

    # Nose pitches DOWN-away on coil, snaps UP-left counter-phase on explosive tail crack!
    f.P.add('body',
            x=36.0 * wind - 82.0 * whip,
            y=18.0 * wind - 16.0 * whip,
            r=12.5 * wind - 14.0 * whip,
            sx=-0.048 * wind + 0.065 * whip,
            sy=0.052 * wind - 0.055 * whip)
    f.P.add('head', r=clamp(8.5 * wind - 8.0 * whip, -9.5, 16.0))
    f.P.add('jaw', r=clamp(-3.5 * wind + 9.8 * bump(t, 0.24, 0.38, 0.62), -6.0, 10.5))

    # Explosive sequential whip traveling down tail_0 -> tail_1 -> tail_2 peaking at 0.36s!
    # (`tail_0/1` carry huge -28/-30 deg whip; `tail_2` respects its -11.5 deg lower-lobe fold floor)
    for i, (w_deg, h_deg, lag) in enumerate((
        (20.0, -27.0, -0.025),
        (24.0, -30.0, 0.005),
        (24.0, -10.5, 0.035),
    )):
        tw = bump(t, 0.0, 0.17 + max(0.0, lag), 0.30 + max(0.0, lag))
        th = key(t, (0.0, 0.0), (0.20 + lag, 0.0), (0.35 + lag, 1.0),
                 (0.41 + lag, 0.88), (0.65 + lag, -0.22), (0.95, 0.0))
        ang = w_deg * tw + h_deg * th
        if i == 2:
            ang = clamp(ang, -11.0, 26.0)
        f.P.add(f'tail_{i}', r=ang)

    # Dorsal & pectoral flare dramatically on swipe (fold-safe dorsal_1/2!)
    _add_dorsal(f,
                11.0 * wind - 12.5 * whip,
                12.0 * wind + 4.0 * whip,
                13.5 * wind + 5.0 * whip)
    f.P.add('fin_0', r=-20.0 * wind + 28.0 * whip, sx=0.04 * whip, sy=-0.06 * whip)
    f.P.add('fin_1', r=-16.0 * wind + 24.0 * whip)

    # Lure trails forward on windup, cracks dramatically backward & rebounds with lag
    for i in range(8):
        lag = i * 0.015
        fw = bump(t - lag, 0.0, 0.18, 0.34)
        bk = bump(t - lag, 0.22, 0.42, 0.72)
        rb = kick(t, 0.42 + lag, freq=2.4, damp=4.2) * _env_zero(t, 0.42, 0.95, 0.03, 0.14)
        ang = 0.75 * LURE_FWD_GAIN[i] * fw - 1.15 * LURE_BACK_GAIN[i] * bk + 0.55 * LURE_FWD_GAIN[i] * rb
        _add_lure(f, i, ang)
    f.P.add('lamp', r=clamp(-16.0 * wind + 20.0 * bump(t, 0.28, 0.46, 0.76), -24.0, 22.0))
    f.glow['lantern_glow'] = clamp(0.24 + 0.24 * bump(t, 0.26, 0.37, 0.62), 0.0, 1.0)
    return f


def cast(t):
    """flash_release @ 0.72s (dur 1.80s): eerie hypnotic buoy-rise arching head up & dipping
    lure_0..7 FORWARD toward the player so the swinging lamp swells & flashes blinding bright
    at 0.72s with double shimmer flicker!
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
            x=26.0 * rise - 74.0 * present,
            y=68.0 * rise - 22.0 * present - 10.0 * flash_pop + 6.0 * sway,
            r=-11.5 * rise + 18.0 * present + 1.5 * sway,
            sx=0.036 * rise - 0.025 * flash_pop,
            sy=-0.026 * rise + 0.032 * flash_pop)

    f.P.add('head', r=clamp(-5.2 * rise + 10.2 * present + 1.6 * sway, -9.5, 18.0))
    # Hypnotic slack open mouth
    f.P.add('jaw', r=clamp(7.5 * rise + 2.5 * flash_pop + 0.8 * trem, -4.0, 10.2))

    # Slow eerie tail undulation while hovering high
    f.P.add('tail_0', r=9.5 * math.sin(TAU * t / 1.4) * rise)
    f.P.add('tail_1', r=12.0 * math.sin(TAU * t / 1.4 - 0.65) * rise)
    f.P.add('tail_2', r=clamp((9.5 * math.sin(TAU * t / 1.4 - 1.30) + 2.5) * rise, -10.5, 22.0))

    # Trembling mesmerized fins & fanned dorsal
    f.P.add('fin_0', r=-20.0 * rise + 7.0 * trem, sx=0.03 * rise, sy=-0.04 * rise)
    f.P.add('fin_1', r=-16.0 * rise + 8.0 * math.sin(TAU * 10.5 * t - 0.7) * trem_env)
    _add_dorsal(f,
                -11.0 * rise + 3.0 * trem,
                4.5 * rise + 3.0 * math.sin(TAU * 10.5 * t - 0.5) * trem_env,
                6.0 * rise + 3.5 * math.sin(TAU * 10.5 * t - 1.0) * trem_env)

    # Dip ALL 8 lure links gracefully FORWARD-LEFT toward the player (gentle cumulative arc, zero pinch!)
    # Combined with head +8.8 deg pitch & body forward surge, lamp extends prominently toward player!
    dip_profile = (1.4, 1.4, 1.5, 1.4, 1.3, 1.6, 1.6, 2.2)
    for i in range(8):
        lag = i * 0.022
        dip = hold(t - lag, 0.12, 0.56, 1.00, 1.54)
        pend = math.sin(TAU * 1.8 * t - 0.36 * i) * hold(t, 0.26, 0.60, 1.06, 1.44)
        _add_lure(f, i, dip_profile[i] * dip + (0.32 + 0.07 * i) * pend)

    # Swelling hypnotically swinging lamp bulb at 0.72s flash!
    lamp_swell = 0.14 * flash_pop + 0.10 * flash_2 + 0.05 * present
    f.P.add('lamp',
            r=clamp(-11.0 * math.sin(TAU * 1.8 * t - 2.6) * present + 3.5 * trem, -14.0, 14.0),
            s=lamp_swell)

    # Blinding double-shimmer lantern flash peaking at exact 0.72s!
    charge = 0.36 * hold(t, 0.18, 0.56, 1.04, 1.48)
    flicker = 0.80 * bump(t, 0.52, 0.72, 0.88) + 0.70 * bump(t, 0.80, 0.93, 1.18)
    shimmer = 0.08 * math.sin(TAU * 14.0 * t) * hold(t, 0.64, 0.70, 0.96, 1.08)
    f.glow['lantern_glow'] = clamp(0.24 + charge + max(0.0, flicker) + shimmer, 0.0, 1.0)
    return f


def power_up(t):
    """DISTINCT from `cast` (dur 1.60s): deep inhaling dive-low -> proud chest-out upward surge,
    dorsal & pectoral fins fanned wide, goofy double jaw chomp, high upright beacon lure,
    steady warm lantern swell (NO forward hypnosis dip or blinding flicker).
    """
    f = _base()
    dive = hold(t, 0.0, 0.28, 0.36, 0.54)
    surge = key(t, (0.0, 0.0), (0.34, 0.0), (0.62, 1.0), (1.02, 0.94),
                (1.30, -0.10), (1.60, 0.0))
    chest = bump(t, 0.42, 0.78, 1.38)

    f.P.add('body',
            x=22.0 * dive - 14.0 * surge,
            y=-60.0 * dive + 72.0 * surge,
            r=10.0 * dive - 13.5 * surge,
            sx=0.055 * dive + 0.108 * chest,
            sy=0.045 * dive + 0.098 * chest)

    f.P.add('head', r=clamp(5.5 * dive - 7.5 * surge, -9.5, 16.0))

    # Proud goofy double jaw chomp at 0.65s & 0.90s!
    chomp = (key(t, (0.0, 0.0), (0.44, 0.0), (0.56, 10.6), (0.65, -5.2),
                 (0.79, 9.8), (0.90, -5.2), (1.06, 2.0), (1.28, 0.0), (1.60, 0.0))
             - 3.0 * dive)
    f.P.add('jaw', r=clamp(chomp, -6.0, 10.6))

    # Energetic rapid propulsion tail wave on upward surge
    t_env = _env_zero(t, 0.20, 1.50, 0.12, 0.22)
    f.P.add('tail_0', r=13.5 * math.sin(TAU * 2.2 * t) * t_env)
    f.P.add('tail_1', r=16.5 * math.sin(TAU * 2.2 * t - 0.65) * t_env)
    f.P.add('tail_2', r=clamp((11.0 * math.sin(TAU * 2.2 * t - 1.30) + 3.0) * t_env, -10.5, 24.0))

    # Fins tucked during dive, fanned proud & wide during upward hover
    f.P.add('fin_0', r=20.0 * dive - 26.0 * surge, sx=0.05 * chest, sy=0.06 * chest)
    f.P.add('fin_1', r=16.0 * dive - 22.0 * surge)
    _add_dorsal(f,
                10.0 * dive - 13.0 * surge + 3.0 * math.sin(TAU * 3.5 * t) * chest,
                11.0 * dive + 6.0 * surge + 4.0 * math.sin(TAU * 3.5 * t - 0.7) * chest,
                12.0 * dive + 8.0 * surge + 4.5 * math.sin(TAU * 3.5 * t - 1.4) * chest)

    # Lure arches HIGH & UPRIGHT like a proud beacon (negative r lifts overhead — opposite of cast!)
    beacon_profile = (-6.8, -6.5, -5.8, -4.6, -2.5, 1.5, 4.0, 8.0)
    for i in range(8):
        lag = i * 0.018
        up = hold(t - lag, 0.36, 0.66, 1.00, 1.46)
        dv = bump(t - lag, 0.02, 0.28, 0.50)
        _add_lure(f, i, -2.4 * dv + beacon_profile[i] * up)
    f.P.add('lamp', r=14.0 * surge, s=0.10 * chest)

    # Steady warm confident lantern surge
    f.glow['lantern_glow'] = clamp(0.22 + 0.54 * hold(t, 0.32, 0.68, 1.02, 1.48), 0.0, 1.0)
    return f


def guard(t):
    """guard_release @ 0.42s (dur 1.25s): FULL-BODY 20-bone defensive abyssal shadow tuck!
    Drops low, hunkers volume-preserving, curls tail & fins forward hugging flanks,
    ducks all 8 lure links tight overhead, dims lantern_glow dark like hiding in deep shadow.
    """
    f = _base()
    tuck = key(t, (0.0, 0.0), (0.28, 0.78), (0.42, 1.04), (0.50, 1.0),
               (0.78, 0.98), (1.06, -0.06), (1.25, 0.0))
    shiver = math.sin(TAU * 9.0 * t) * hold(t, 0.42, 0.48, 0.76, 0.86)
    tk = max(0.0, tuck)

    # Drop low & hunker compactly (volume-preserving sx=-0.072, sy=+0.080 -> area=1.002!)
    f.P.add('body',
            x=38.0 * tuck + 2.5 * shiver,
            y=-76.0 * tuck,
            r=13.5 * tuck + 0.9 * shiver,
            sx=-0.072 * tuck,
            sy=0.080 * tuck)

    # Head tucks back inward, jaw clenches shut tight
    f.P.add('head', x=14.0 * tk, r=10.5 * tuck)
    f.P.add('jaw', r=clamp(-6.2 * tk, -6.5, 4.0))

    # Tail curls firmly downward-forward hugging the rear flank (tail_2 inside -10.5 deg floor!)
    f.P.add('tail_0', r=-18.0 * tuck + 1.5 * shiver)
    f.P.add('tail_1', r=-22.0 * tuck + 1.5 * shiver)
    f.P.add('tail_2', r=clamp(-9.5 * tuck + 1.2 * shiver, -10.8, 10.0))

    # Pectoral fin folds tightly across flank (volume-preserving sy >= 0.89!)
    f.P.add('fin_0', r=26.0 * tuck, sx=0.06 * tk, sy=-0.105 * tk)
    f.P.add('fin_1', r=22.0 * tuck)

    # Dorsal crest flattens down slick against back
    _add_dorsal(f, 14.0 * tuck, 15.0 * tuck, 16.5 * tuck)

    # ALL 8 lure bones duck low overhead curling the darkened lamp tight against crown
    duck_profile = (-7.5, -7.0, -5.8, -4.0, -1.5, 2.5, 4.0, 6.0)
    for i in range(8):
        lag = i * 0.012
        lt = hold(t - lag, 0.02, 0.40, 0.78, 1.18)
        _add_lure(f, i, duck_profile[i] * lt)
    f.P.add('lamp', r=-14.0 * tk, s=-0.06 * tk)

    # Dim lantern_glow nearly dark to vanish into abyssal shadow
    f.glow['lantern_glow'] = clamp(0.24 * (1.0 - 0.95 * hold(t, 0.06, 0.38, 0.82, 1.18)), 0.0, 1.0)
    return f


def hurt(t):
    """dur 0.65s: FULL-BODY 20-bone surprised knockback tumble, flopping jaw, frantic flapping fins,
    delayed 8-link lure whip + swaying lamp, erratic bubbly lantern flicker, springy re-righting.
    """
    f = _base()
    imp = key(t, (0.0, 0.0), (0.095, 1.0), (0.20, 0.62), (0.37, -0.24),
              (0.51, 0.09), (0.65, 0.0))
    flap_env = _env_zero(t, 0.02, 0.62, 0.03, 0.14)
    flap = math.sin(TAU * 7.5 * t) * flap_env

    f.P.add('body',
            x=78.0 * imp,
            y=-30.0 * imp,
            r=-15.5 * imp,
            sx=-0.068 * imp,
            sy=0.078 * imp)

    f.P.add('head', r=clamp(-9.0 * imp, -9.5, 10.0))
    # Jaw flops startled wide open (fold-safe +10.2 deg) then snaps shut
    jw = 10.2 * bump(t, 0.0, 0.12, 0.48) - 4.0 * bump(t, 0.42, 0.52, 0.65)
    f.P.add('jaw', r=jw)

    # Panicked tail whip & counter-whip
    t_env = _env_zero(t, 0.0, 0.65, 0.02, 0.12)
    f.P.add('tail_0', r=18.0 * kick(t, 0.02, freq=3.4, damp=4.5) * t_env)
    f.P.add('tail_1', r=22.0 * kick(t, 0.045, freq=3.4, damp=4.5) * t_env)
    f.P.add('tail_2', r=clamp(14.0 * kick(t, 0.07, freq=3.4, damp=4.5) * t_env, -10.5, 22.0))

    # Frantic flapping pectoral fins & flared dorsal (kept cleanly inside combined fin_0+fin_1 fold envelope)
    f.P.add('fin_0', r=-12.0 * imp + 14.0 * flap, sx=0.03 * abs(imp), sy=-0.05 * abs(imp))
    f.P.add('fin_1', r=-8.0 * imp + 12.0 * math.sin(TAU * 7.5 * t - 0.85) * flap_env)
    _add_dorsal(f, -12.0 * imp, 5.0 * max(0.0, imp), 6.5 * max(0.0, imp))

    # Big delayed whip propagating down ALL 8 lure bones + violently swinging lamp!
    l_env = _env_zero(t, 0.0, 0.65, 0.02, 0.13)
    for i in range(8):
        wh = kick(t, 0.015 + 0.022 * i, freq=2.7, damp=3.8) * l_env
        gain = LURE_FWD_GAIN[i] if wh >= 0.0 else LURE_BACK_GAIN[i]
        _add_lure(f, i, 1.05 * gain * wh)
    lamp_w = kick(t, 0.11, freq=2.9, damp=3.2) * _env_zero(t, 0.06, 0.65, 0.03, 0.13)
    f.P.add('lamp', r=clamp(-22.0 * lamp_w, -24.0, 22.0))

    # Bubbly erratic lantern flicker on shock
    flick = (0.30 * bump(t, 0.0, 0.08, 0.17)
             - 0.20 * bump(t, 0.15, 0.24, 0.34)
             + 0.22 * bump(t, 0.32, 0.41, 0.54))
    f.glow['lantern_glow'] = clamp(0.24 + flick, 0.02, 0.90)
    return f


def _dead_pose(f, u, sway=0.0, thud=0.0, lure_u=None, glow_override=None):
    """Target collapsed deep-sea floor pose (`u` in 0..1).
    Tilts heavily nose-down / tail-up (+40 deg) drifting onto the cave floor (`y >= +4`),
    jaw hanging lax open, all 8 lure links drooping so darkened lamp rests softly on floor,
    ZERO pancake scale crushing (min_sy >= 0.88 across every bone!).
    """
    h = ease(u)
    f.P.add('body',
            x=28.0 * h + 14.0 * sway,
            y=-144.0 * h - 12.0 * thud,
            r=40.0 * h + 4.5 * sway - 3.5 * thud,
            sx=0.048 * h + 0.046 * thud,
            sy=-0.056 * h - 0.056 * thud)

    f.P.add('head', r=6.5 * h + 1.8 * sway - 2.0 * thud)
    # Lax open jaw (strictly inside +10.6 zero-fold limit)
    f.P.add('jaw', r=clamp(9.8 * h + 0.8 * thud, -4.0, 10.6))

    # Tail hangs limp downward against the +40 deg raised rear body
    f.P.add('tail_0', r=-16.0 * h - 3.2 * sway + 4.5 * thud)
    f.P.add('tail_1', r=-20.0 * h - 3.6 * sway + 5.0 * thud)
    f.P.add('tail_2', r=clamp(-9.5 * h - 2.0 * sway + 3.5 * thud, -11.0, 12.0))

    # Limp drooping pectoral fins (volume-preserving: sy = 0.90 >= 0.78!)
    f.P.add('fin_0', r=24.0 * h + 4.0 * thud, sx=0.055 * h, sy=-0.10 * h)
    f.P.add('fin_1', r=18.0 * h + 3.0 * thud)

    # Flattened slumped dorsal crest
    _add_dorsal(f, 12.0 * h, 14.0 * h, 15.0 * h)

    # All 8 lure links droop & counter-drape so lamp rests softly ON the floor (y >= 4, zero neck pinch!)
    lure_angles = (-5.5, -5.0, -4.4, -3.2, -1.6, -0.5, 0.8, -1.8)
    for i, ang in enumerate(lure_angles):
        lu = ease(lure_u[i]) if lure_u is not None else h
        _add_lure(f, i, ang * lu - 1.2 * sway + 1.1 * thud * (1 if i >= 5 else -1))
    lu_tip = ease(lure_u[-1]) if lure_u is not None else h
    f.P.add('lamp', r=clamp(-7.5 * lu_tip + 5.0 * sway + 3.5 * thud, -14.0, 14.0))

    f.glow['lantern_glow'] = clamp(0.24 * (1.0 - h) if glow_override is None else glow_override, 0.0, 1.0)
    f.tint = (1.0 - 0.28 * h, 1.0 - 0.25 * h, 1.0 - 0.20 * h, 1.0)


def die(t):
    """collapse @ 1.35s (dur 1.80s): stunned upward-back twitch (0..0.30s) -> loses buoyancy and
    drifts swaying nose-down to cave floor -> soft bottom bounce at 1.35s -> lamp sputters twice
    then dies dark.
    """
    f = _base(0.0)
    twitch = bump(t, 0.0, 0.13, 0.34)
    sink_raw = seg(t, 0.26, 1.35)
    u_sink = clamp(sink_raw * sink_raw * (2.2 - 1.2 * sink_raw))
    sway = math.sin(TAU * 1.45 * (t - 0.26)) * bump(t, 0.24, 0.78, 1.36)
    thud = (bump(t, 1.26, 1.36, 1.54)
            - 0.28 * bump(t, 1.48, 1.58, 1.70)
            + 0.10 * bump(t, 1.65, 1.72, 1.80))

    lure_u = [clamp(seg(t, 0.28 + 0.018 * i, 1.38 + 0.022 * i)) for i in range(8)]

    base_glow = 0.24 * (1.0 - ease(seg(t, 0.18, 1.30)))
    sputter = (0.36 * twitch
               + 0.28 * bump(t, 0.62, 0.70, 0.80)
               + 0.18 * bump(t, 1.04, 1.12, 1.24))
    glow = base_glow + sputter if t < 1.36 else 0.0

    _dead_pose(f, u_sink, sway=sway, thud=thud, lure_u=lure_u, glow_override=glow)

    if twitch > 1e-5:
        f.P.add('body', x=38.0 * twitch, y=34.0 * twitch, r=-14.5 * twitch,
                sx=-0.045 * twitch, sy=0.052 * twitch)
        f.P.add('head', r=-8.0 * twitch)
        f.P.add('jaw', r=9.8 * twitch)
        f.P.add('fin_0', r=-22.0 * twitch)
        f.P.add('fin_1', r=-18.0 * twitch)
        _add_dorsal(f, -11.0 * twitch, 3.0 * twitch, 4.0 * twitch)
        f.P.add('tail_0', r=14.0 * twitch)
        f.P.add('tail_1', r=17.0 * twitch)
        f.P.add('tail_2', r=16.0 * twitch)
        for i in range(8):
            _add_lure(f, i, -0.75 * LURE_BACK_GAIN[i] * twitch)
    return f


def revive(t):
    """Exact match to `die(1.80)` at t=0 -> double lamp spark flicker -> drowsy wake & jaw snap ->
    buoyantly re-rights and floats up to hover height with gentle overshoot.
    """
    f = _base(0.0)
    u = 1.0 - ease(seg(t, 0.34, 1.28))
    spark = 0.24 * bump(t, 0.12, 0.20, 0.30) + 0.36 * bump(t, 0.30, 0.40, 0.54)
    glow = 0.24 * ease(seg(t, 0.40, 1.25)) + spark
    _dead_pose(f, u, glow_override=glow)

    swim_env = bump(t, 0.36, 0.86, 1.56)
    _swim_waves(f, t, amp=0.80 * swim_env, speed=1.45, dorsal_scale=0.5, lure_scale=0.5)
    over = key(t, (0.0, 0.0), (1.02, 0.0), (1.26, 1.0), (1.45, -0.25), (1.60, 0.0))
    f.P.add('body', y=22.0 * over, r=-4.5 * over)
    f.P.add('jaw', r=-5.0 * bump(t, 0.46, 0.58, 0.76))
    return f


def summon(t):
    """Buoyant S-curve swim-in from lower-right shadow with brisk tail beats & blooming lamp."""
    f = _base()
    h = 1.0 - ease(seg(t, 0.0, 0.92))
    over = key(t, (0.0, 0.0), (0.72, 0.0), (0.94, 1.0), (1.14, -0.22), (1.30, 0.0))

    f.P.add('body',
            x=152.0 * h - 22.0 * over,
            y=-132.0 * h + 18.0 * over + 16.0 * math.sin(math.pi * h),
            r=-15.5 * h + 5.5 * over,
            sx=0.05 * h - 0.025 * over,
            sy=-0.045 * h + 0.025 * over)
    f.P.add('head', r=-5.0 * h + 3.5 * over)
    f.P.add('jaw', r=5.0 * h + 3.0 * bump(t, 0.65, 0.85, 1.15))

    _swim_waves(f, t, amp=1.0 * ease(1.0 - seg(t, 0.65, 1.30)), speed=1.50,
                dorsal_scale=0.65, lure_scale=0.45)
    for i in range(8):
        _add_lure(f, i, -0.55 * LURE_BACK_GAIN[i] * h + 0.65 * LURE_FWD_GAIN[i] * over)
    f.P.add('lamp', r=14.0 * h - 14.0 * over, s=0.08 * bump(t, 0.62, 0.82, 1.12))

    f.glow['lantern_glow'] = clamp(0.04 + 0.20 * ease(seg(t, 0.10, 0.78))
                                   + 0.28 * bump(t, 0.56, 0.80, 1.14), 0.0, 1.0)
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
