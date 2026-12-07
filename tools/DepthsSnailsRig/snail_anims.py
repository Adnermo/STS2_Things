"""V3 Master-Craft gastropod animations: grounded pedal waves, tight root budgets,
organic articulation (no balloon scaling or sticker sliding), sealed rock shell visor,
and three completely distinct species-characteristic death & revive choreographies.
"""
import math
from functools import partial
from rigutil import Frame, TAU, clamp, key, bump, hold, kick, ease, ease_out, seg
from snail_rig import NAME, FOOT, RIBS

ROCK = NAME == 'rock_snail'
SLIME = NAME == 'slime_snail'
CRYSTAL = not ROCK and not SLIME

ANIMS = {
    'idle_loop': (5.6, True),
    'attack': (1.5, False),
    'cast': (1.5, False),
    'hurt': (0.7, False),
    'die': (1.8, False),
    'power_up': (1.5, False),
    'revive': (1.7, False),
    'summon': (1.7, False),
    'retreat': (1.5, False),
    'crawl': (1.6, False),
    'shell_break': (1.0, False),
}

EVENTS = {
    'attack': [('impact', 0.62 if ROCK else 0.48)],
    'cast': [('spit', 0.58)],
    'crawl': [('step', 0.62)],
    'retreat': [('tuck', 0.55)],
    'shell_break': [('crack', 0.12)],
}

# Measured zero-fold curve envelopes (keep sclera cap and inner crook triangles un-inverted,
# and cap shorten at 0.195 so stalk_*_socket scaleY >= 0.805 across every frame).
if CRYSTAL:
    CURVE_LIMITS = {
        'stalk_0': dict(sway=(-74, 24), bend=(-54, 40), pull=(-40, 76), curl=(-48, 70), wave=(-26, 60), shorten=(0.0, 0.195)),
        'stalk_1': dict(sway=(-34, 30), bend=(-8, 12), pull=(-18, 66), curl=(-22, 66), wave=(-38, 44), shorten=(0.0, 0.195)),
    }
elif ROCK:
    CURVE_LIMITS = {
        'stalk_0': dict(sway=(-70, 24), bend=(-48, 44), pull=(-36, 74), curl=(-42, 70), wave=(-22, 52), shorten=(0.0, 0.195)),
        'stalk_1': dict(sway=(-13, 24), bend=(-8, 11), pull=(-10, 64), curl=(-10, 64), wave=(-14, 18), shorten=(0.0, 0.195)),
    }
else:
    CURVE_LIMITS = {
        'stalk_0': dict(sway=(-76, 36), bend=(-62, 62), pull=(-40, 76), curl=(-54, 76), wave=(-56, 56), shorten=(0.0, 0.195)),
        'stalk_1': dict(sway=(2, 74), bend=(-30, 72), pull=(-26, 74), curl=(-36, 74), wave=(-44, 12), shorten=(0.0, 0.195)),
        'drool_0': dict(sway=(-105, 105), bend=(-85, 56), pull=(-88, 12), curl=(-82, 12), wave=(-90, 90)),
        'drool_1': dict(sway=(-105, 105), bend=(-85, 56), pull=(-88, 12), curl=(-82, 12), wave=(-90, 90)),
        'drool_2': dict(sway=(-105, 105), bend=(-85, 56), pull=(-88, 12), curl=(-82, 12), wave=(-90, 90)),
    }


def osc(t, period=5.6, phase=0.0):
    """Zero-mean seamless periodic sine wave (use periods dividing 5.6 for idle_loop)."""
    return math.sin(TAU * t / period - phase)


def wave(t, period=5.6, phase=0.0):
    """Zero-at-origin periodic sine wave."""
    return math.sin(TAU * t / period - phase) - math.sin(-phase)


def stroke(t, start, peak, release, end, hold_val=0.92):
    return key(t, (0, 0), (start, 0), (peak, 1.0), (release, hold_val), (end, 0))


def lunge(t, start, peak, hold_end, end, hold_val=0.94):
    """Snappy attack/spit impulse with crisp hitstop plateau and eased recovery."""
    if t <= start or t >= end:
        return 0.0
    if t < peak:
        u = (t - start) / (peak - start)
        return u * u * (2.2 - 1.2 * u) if u < 1.0 else 1.0
    if t <= hold_end:
        u = (t - peak) / max(hold_end - peak, 1e-6)
        return 1.0 + (hold_val - 1.0) * u
    return hold_val * (1.0 - ease((t - hold_end) / (end - hold_end)))


def tip(f, name, **values):
    row = f.extra.setdefault('curves', {}).setdefault(name, {})
    for k, v in values.items():
        if k == 'phase':
            row[k] = v
        else:
            row[k] = row.get(k, 0.0) + v


def seal_rock_shell(f, r=0.0, x=0.0, y=0.0):
    """Seat rock_snail's boulder visor flush against the orange back/neck on any -r tilt.

    Front visor sits ~350px left of shell pivot (6.1px vertical rise per deg of -r) with only
    6..23px rest overlap; compensating negative tilt downward keeps ZERO dark neck gap.
    """
    r_clamped = max(r, -3.2)
    extra_drop = 6.2 * max(0.0, -r_clamped)
    extra_x = -2.2 * max(0.0, -r_clamped)
    f.P.add('shell', r=r_clamped, x=x + extra_x, y=y - extra_drop)


def seal_crystal_shell(f, r=0.0, x=0.0, y=0.0):
    """Seat crystal_snail's front crystal rim snugly over the mantle crease on -r back-tilts."""
    extra_drop = 4.2 * max(0.0, -r)
    extra_x = -2.0 * max(0.0, -r)
    f.P.add('shell', r=r, x=x + extra_x, y=y - extra_drop)


def finish(f):
    """Soft-bound curve tips and stalk shorten (keeping stalk_*_socket sy >= 0.805 and zero folds)."""
    curves = f.extra.get('curves', {})
    for name, row in curves.items():
        lims = CURVE_LIMITS.get(name)
        if not lims:
            continue
        for k, (lo, hi) in lims.items():
            if k in row:
                row[k] = clamp(row[k], lo, hi)
    return f


def feelers(f, t, drive=0.0, tuck=0.0, spit=0.0, impact=None, amp=1.0, fade_t=(1.05, 1.48)):
    fade = 1.0 - ease(seg(t, fade_t[0], fade_t[1])) if fade_t is not None else 1.0
    for i in range(2):
        lag = 0.036 + i * 0.052
        recoil = (kick(t, impact + lag, 2.75 + i * 0.42, 4.4) * fade) if impact is not None else 0.0
        # Back eye-stalk has tighter sclera/crook geometry across all three species.
        back_gain = (0.48 if ROCK else (0.62 if SLIME else 0.72)) if i == 1 else 1.0
        base_sway = (26 if ROCK else 42) * amp * back_gain
        tip(
            f, f'stalk_{i}',
            sway=base_sway * drive + 20 * amp * tuck * back_gain
                 - (44 if not ROCK else 30) * amp * spit * back_gain
                 + (32 + i * 6) * amp * recoil * back_gain,
            bend=(-1 if i else 1) * (11 * drive + 6 * tuck) * amp * back_gain
                 + (11 if i == 0 else -5) * amp * recoil * back_gain,
            pull=(-9 if (ROCK and i == 1) else -17) * amp * tuck
                 + 22 * amp * spit - (6 if (ROCK and i == 1) else 10) * amp * drive
                 + (11 + i * 4) * recoil * back_gain,
            curl=(-8 if i else 11) * amp * recoil * back_gain - 6 * tuck * back_gain,
            shorten=0.145 * max(0.0, tuck),
        )
    if SLIME:
        for i in range(3):
            lag = 0.046 + i * 0.046
            freq = 2.40 - i * 0.24
            recoil = (kick(t, impact + lag, freq, 3.0) * fade) if impact is not None else 0.0
            scale_i = 0.92 + i * 0.14
            # Negative pull stretches hanging drool DOWNWARD like wet slime (never compressing upward).
            tip(
                f, f'drool_{i}',
                sway=(36 * drive - (56 + i * 12) * spit + (50 - i * 4) * recoil) * amp * scale_i,
                pull=(-(24 + i * 6) * spit - 14 * abs(drive) - 12 * abs(recoil)) * amp,
                bend=(14 * recoil - 14 * spit) * amp * scale_i,
                curl=(-14 * spit - 10 * abs(recoil)) * amp,
                wave=(16 * abs(recoil) + 14 * abs(spit)) * amp,
                phase=TAU * t * 2.4 - i * 0.85,
            )


def pedal(f, t, amount=1.0, period=1.6, sharp=False):
    """Direct monotaxic pedal wave traveling tail -> head with endpoints strictly planted on y=0."""
    if abs(amount) < 1e-5:
        return
    p0 = 0.18 if sharp else 0.14
    p1 = 0.54 if sharp else 0.60
    n_foot = len(FOOT)
    for i in range(n_foot):
        phase = (t / period + i * 0.092) % 1.0
        if p0 < phase < p1:
            u = (phase - p0) / (p1 - p0)
            lift = math.sin(math.pi * u) ** 2
            push = math.sin(TAU * u) * lift
        else:
            lift = 0.0
            push = 0.0
        # Endpoints (foot_0, foot_10) stay anchored at y=0; interior sole lifts cleanly.
        taper = math.sin(math.pi * i / (n_foot - 1)) ** 0.88
        f.P.add(
            f'foot_{i}',
            x=12.5 * amount * push * taper,
            y=19.5 * amount * lift * taper,
            sx=0.020 * amount * push * taper,
        )


def belly(f, t, amount=1.0, period=1.6, x_gain=1.0):
    """Volume-preserving peristaltic rib wave along the dorsal back (tail -> head)."""
    if abs(amount) < 1e-5:
        return
    for i in range(len(RIBS)):
        ph = TAU * t / period + i * 0.90
        s = math.sin(ph)
        c = math.cos(ph)
        f.P.add(
            f'rib_{i}',
            y=14.0 * amount * s,
            x=9.0 * amount * x_gain * c,
            sy=0.036 * amount * s,
            sx=-0.020 * amount * s,
        )


def set_lid(f, idx, closed):
    """Set eyelid closure (0=open, 0.94=tight shut) keeping strictest closure if layered."""
    if SLIME:
        return
    c = clamp(closed, 0.0, 0.94)
    if c <= 1e-4:
        return
    cur_sy = f.P.get(f'stalk_{idx}_lid', (0, 0, 0, 1, 1))[4]
    target_sy = max(0.06, 1.0 - c)
    if target_sy < cur_sy:
        f.P[f'stalk_{idx}_lid'] = (0, 0, 0, 1.0 + 0.03 * c, target_sy)


def blink(f, t, start, amount=1.0, asym=0.038, dur_scale=1.0):
    if SLIME:
        return
    for i in range(2):
        st = start + i * asym
        b = key(
            t,
            (0.0, 0.0),
            (st, 0.0),
            (st + 0.045 * dur_scale, 1.0),
            (st + 0.115 * dur_scale, 0.98),
            (st + 0.275 * dur_scale, 0.0),
        )
        if b > 1e-4:
            set_lid(f, i, 0.91 * b * amount)


def lerp_rgb(a, b, u):
    u = clamp(u)
    return (a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u, a[2] + (b[2] - a[2]) * u)


def idle(t):
    f = Frame()
    breath = osc(t, 2.8, 0.0)
    breath_lag = osc(t, 2.8, 0.55)
    slow = osc(t, 5.6, 0.0)

    if CRYSTAL:
        # Nervous, alert, shimmering crystalline scout: inquisitive sniff -> twitchy startle -> high scan.
        sniff = hold(t, 0.45, 1.02, 1.58, 2.18)
        sniff_bob = bump(t, 0.98, 1.18, 1.38) + 0.85 * bump(t, 1.40, 1.58, 1.80)
        startle = key(t, (0, 0), (2.18, 0), (2.34, 1.0), (2.52, 0.72), (3.12, 0))
        startle_ring = kick(t, 2.34, 4.4, 6.2) * (1.0 - ease(seg(t, 2.95, 3.45)))
        scan = hold(t, 3.30, 3.88, 4.32, 5.05)

        f.P.add('mantle', y=14.0 * breath + 6.5 * sniff - 9.5 * startle,
                sy=0.030 * breath - 0.022 * startle, sx=-0.016 * breath + 0.014 * startle)
        f.P.add('throat', sx=0.045 * breath + 0.052 * sniff_bob - 0.028 * startle,
                sy=0.030 * breath + 0.036 * sniff_bob)
        # Keep crystal head.r >= -2.6 deg to preserve clean mantle crease behind stalk_1_0.
        f.P.add('neck', x=-36.0 * sniff + 24.0 * startle - 22.0 * scan,
                y=21.0 * sniff - 11.0 * startle + 17.0 * scan + 5.0 * breath,
                r=-1.1 * sniff + 2.5 * startle - 0.9 * scan,
                sy=-0.024 * startle + 0.020 * sniff)
        f.P.add('head', x=-74.0 * sniff - 12.0 * sniff_bob + 52.0 * startle - 40.0 * scan,
                y=44.0 * sniff + 14.0 * sniff_bob - 26.0 * startle + 36.0 * scan + 7.0 * breath_lag,
                r=-2.0 * sniff - 0.6 * sniff_bob + 5.8 * startle - 1.6 * scan)
        f.P.add('shell',
                r=2.6 * osc(t, 5.6, 0.75) + 0.9 * breath_lag - 1.3 * sniff + 2.1 * startle + 0.95 * startle_ring,
                x=6.0 * sniff - 7.0 * startle,
                y=5.0 * breath_lag - 5.0 * startle)
        f.P.add('tail', r=5.4 * osc(t, 5.6, 1.55) + 2.5 * osc(t, 2.8, 1.05) + 3.8 * startle,
                y=10.5 * osc(t, 5.6, 1.2) + 5.0 * sniff)

        scan_sweep = osc(t, 5.6, 0.55)
        tip(
            f, 'stalk_0',
            sway=22.0 * osc(t, 5.6, 0.65) - 10.0 * osc(t, 2.8, 0.4)
                 - 46.0 * sniff + 18.0 * startle - 13.0 * startle_ring - 34.0 * scan,
            bend=-18.0 * sniff - 4.0 * scan_sweep + 8.0 * startle_ring,
            pull=24.0 * sniff + 10.0 * sniff_bob - 12.0 * startle + 10.0 * scan,
            curl=8.0 * sniff_bob - 6.0 * startle + 6.0 * osc(t, 2.8, 0.0),
            wave=6.0 * scan, phase=TAU * t / 1.4,
            shorten=0.095 * startle,
        )
        tip(
            f, 'stalk_1',
            sway=18.0 * osc(t, 5.6, 1.85) + 8.0 * osc(t, 2.8, 1.3)
                 - 22.0 * sniff + 26.0 * startle + 11.0 * startle_ring + 28.0 * scan,
            bend=11.0 * sniff + 5.0 * scan_sweep + 6.0 * startle_ring,
            pull=32.0 * sniff + 10.0 * sniff_bob - 12.0 * startle + 24.0 * scan,
            curl=10.0 * sniff_bob - 6.0 * startle + 6.0 * osc(t, 2.8, 1.2),
            shorten=0.095 * startle,
        )
        belly(f, t, 0.34, 2.8)
        pedal(f, t, 0.38, 2.8)
        blink(f, t, 2.22, 1.0, asym=0.025)
        blink(f, t, 4.52, 0.95, asym=0.045)
        blink(f, t, 4.90, 0.62, asym=0.03, dur_scale=0.82)

    elif SLIME:
        # Goofy, oozy, wet, drooling gastropod: lush belly wave, big throat gulp-sigh, sweeping search, wet drool.
        gulp_up = bump(t, 0.42, 1.00, 1.48)
        gulp_dn = bump(t, 1.12, 1.54, 2.20)
        search = hold(t, 2.35, 3.05, 3.68, 4.92)
        search_nod = osc(t, 2.8, 0.35) * search
        gulp_swing = kick(t, 1.18, 2.05, 2.55) * (1.0 - ease(seg(t, 2.4, 3.2)))

        f.P.add('mantle', y=17.5 * breath + 6.0 * gulp_up - 9.0 * gulp_dn,
                sy=0.040 * breath + 0.020 * gulp_up - 0.024 * gulp_dn,
                sx=-0.024 * breath + 0.018 * gulp_dn)
        f.P.add('throat',
                sx=0.058 * breath + 0.18 * gulp_up - 0.07 * gulp_dn,
                sy=0.036 * breath + 0.10 * gulp_up - 0.048 * gulp_dn)
        f.P.add('neck',
                x=18.0 * gulp_up - 16.0 * gulp_dn - 40.0 * search + 16.0 * slow,
                y=19.0 * gulp_up - 16.0 * gulp_dn + 25.0 * search + 11.0 * breath,
                r=-3.6 * gulp_up + 3.0 * gulp_dn + 4.0 * search - 2.2 * osc(t, 5.6, 0.8),
                sx=0.075 * gulp_up - 0.024 * gulp_dn,
                sy=0.028 * search - 0.026 * gulp_dn)
        f.P.add('head',
                x=24.0 * gulp_up - 30.0 * gulp_dn - 68.0 * search + 18.0 * osc(t, 5.6, 0.4),
                y=38.0 * gulp_up - 28.0 * gulp_dn + 40.0 * search + 15.0 * breath_lag + 12.0 * search_nod,
                r=-7.0 * gulp_up + 6.0 * gulp_dn - 7.6 * search + 3.2 * osc(t, 5.6, 0.7))
        f.P.add('tail',
                r=11.0 * osc(t, 5.6, 1.15) + 4.8 * osc(t, 2.8, 0.65) - 4.5 * gulp_up + 5.5 * gulp_dn,
                y=17.5 * osc(t, 2.8, 0.75) + 7.5 * search)

        belly(f, t, 0.88, 2.8)
        pedal(f, t, 0.42, 2.8)

        tip(
            f, 'stalk_0',
            sway=46.0 * osc(t, 5.6, 0.75) + 16.0 * osc(t, 2.8, 0.25) + 24.0 * gulp_up - 42.0 * search,
            bend=18.0 * osc(t, 2.8, 0.55) - 12.0 * search,
            pull=22.0 * osc(t, 5.6, 0.4) + 18.0 * gulp_up - 16.0 * gulp_dn + 18.0 * search,
            curl=14.0 * osc(t, 2.8, 1.1) + 10.0 * gulp_swing,
            wave=14.0,
            phase=TAU * t / 2.8,
        )
        tip(
            f, 'stalk_1',
            sway=24.0 + 16.0 * osc(t, 5.6, 1.45) + 6.0 * osc(t, 2.8, 1.0) + 18.0 * gulp_up - 6.0 * search,
            bend=10.0 * osc(t, 2.8, 1.4),
            pull=18.0 * osc(t, 5.6, 1.05) + 16.0 * gulp_up - 10.0 * gulp_dn + 12.0 * search,
            curl=14.0 * osc(t, 2.8, 0.85) - 8.0 * gulp_dn,
            wave=-4.0,
            phase=TAU * t / 2.8 - 1.2,
        )
        for i in range(3):
            ph = i * 0.92
            fan = -18.0 + i * 7.0
            mult = 0.92 + i * 0.16
            tip(
                f, f'drool_{i}',
                sway=fan + (34.0 * osc(t, 2.8, 0.35 + ph) + 16.0 * osc(t, 5.6, 0.9 + ph)
                            + 12.0 * gulp_up - 38.0 * gulp_dn + 30.0 * gulp_swing
                            + 22.0 * search_nod) * mult,
                pull=(-16.0 + 14.0 * osc(t, 5.6, 0.7 + ph) + 10.0 * osc(t, 2.8, 1.1 + ph)
                      - 28.0 * gulp_dn - 14.0 * search),
                bend=(14.0 * osc(t, 2.8, 1.2 + ph) + 14.0 * gulp_swing) * mult,
                curl=-10.0 + 10.0 * osc(t, 2.8, 0.5 + ph) - 16.0 * gulp_dn,
                wave=16.0 * mult,
                phase=TAU * t / 2.8 - i * 1.05,
            )

    else:
        # Rock Snail: heavy, grumpy, armored boulder ram — deep labored heave, stern glare, heavy settle.
        heave = hold(t, 0.78, 1.52, 2.15, 2.95)
        rumble = math.sin(TAU * t * 3.5) * bump(t, 1.30, 1.85, 2.35)
        glare = bump(t, 1.45, 2.05, 2.75)
        settle = hold(t, 3.05, 3.68, 4.12, 4.98)

        # Keep body scale strictly within |sy-1| <= 0.036 (no rubber squash).
        f.P.add('body', sy=-0.032 * heave + 0.014 * settle, sx=0.018 * heave, y=-4.0 * heave)
        f.P.add('mantle', y=11.0 * breath - 14.0 * heave + 7.0 * settle + 2.5 * rumble,
                sy=0.026 * breath - 0.018 * heave)
        f.P.add('throat', sx=0.046 * breath + 0.062 * heave, sy=0.024 * breath - 0.022 * heave)
        f.P.add('neck', x=-22.0 * heave + 14.0 * settle,
                y=-10.0 * heave + 14.0 * glare - 6.0 * settle + 3.5 * breath,
                r=1.8 * heave - 2.2 * glare, sy=-0.030 * heave)
        f.P.add('head', x=-46.0 * heave + 26.0 * settle + 3.0 * rumble,
                y=-18.0 * heave + 32.0 * glare - 20.0 * settle + 5.0 * breath_lag,
                r=5.0 * heave - 7.0 * glare + 3.4 * settle)
        # Heavy boulder shell rocking lag with visor strictly sealed on -r swing.
        sh_r = 2.0 * osc(t, 5.6, 0.95) + 0.65 * breath_lag - 1.4 * heave + 2.8 * settle + 0.6 * rumble
        seal_rock_shell(f, r=sh_r, x=6.0 * heave - 8.0 * settle,
                        y=-11.0 * heave + 4.0 * settle + 3.5 * breath_lag)
        f.P.add('tail', r=3.5 * osc(t, 5.6, 1.45) - 2.8 * heave + 2.0 * settle,
                y=7.0 * osc(t, 5.6, 1.2) - 4.0 * heave)

        tip(
            f, 'stalk_0',
            sway=26.0 * osc(t, 5.6, 1.05) - 26.0 * heave + 16.0 * settle + 5.0 * rumble,
            bend=-10.0 * osc(t, 5.6, 0.6) - 9.0 * heave,
            pull=-14.0 * heave + 20.0 * glare - 10.0 * settle,
            curl=-6.0 * heave + 8.0 * glare,
            shorten=0.06 * heave,
        )
        tip(
            f, 'stalk_1',
            sway=5.0 + 13.0 * osc(t, 5.6, 2.0) - 9.0 * heave + 10.0 * settle + 2.5 * rumble,
            bend=6.0 * osc(t, 5.6, 0.6) + 4.0 * heave,
            pull=6.0 - 9.0 * heave + 18.0 * glare - 6.0 * settle,
            curl=4.0 - 6.0 * heave + 8.0 * glare,
            shorten=0.05 * heave,
        )
        belly(f, t, 0.28, 2.8)
        pedal(f, t, 0.34, 2.8)
        blink(f, t, 2.62, 1.0, asym=0.05, dur_scale=1.35)
        blink(f, t, 4.62, 0.58, asym=0.04, dur_scale=1.2)

    return finish(f)


def attack(t):
    """Grounded muscular strikes: tight root travel driven by strong pedal surge,
    neck/head extension, dorsal rib waves, sweeping eye-stalks, and weighty shell inertia.
    """
    f = Frame()
    contact = 0.62 if ROCK else 0.48

    if ROCK:
        # Heavy rooted battering-ram slam hitting 0.62s (root dx ~ 70px <= 78px).
        wind = hold(t, 0.0, 0.33, 0.47, 0.56)
        rumble = math.sin(TAU * t * 10.0) * bump(t, 0.22, 0.39, 0.49)
        hit = lunge(t, 0.46, 0.62, 0.74, 1.44, hold_val=0.95)
        shell_hit = lunge(t, 0.51, 0.69, 0.81, 1.48, hold_val=0.92)
        spring = kick(t, 0.66, 2.9, 4.6) * (1.0 - ease(seg(t, 1.18, 1.50)))

        f.P.add('root', x=19.0 * wind - 49.0 * hit + 2.4 * rumble)
        f.P.add('body',
                sy=-0.036 * wind + 0.022 * hit - 0.010 * abs(spring),
                sx=0.025 * wind - 0.016 * hit,
                y=-5.0 * wind - 2.5 * shell_hit)
        f.P.add('mantle', x=22.0 * wind - 34.0 * hit,
                y=-10.0 * wind + 10.0 * hit - 9.0 * shell_hit + 3.0 * rumble)
        f.P.add('throat', sx=0.085 * wind - 0.055 * hit, sy=-0.045 * wind)
        f.P.add('neck', x=44.0 * wind - 64.0 * hit, y=14.0 * wind - 18.0 * hit,
                r=-2.8 * wind + 5.2 * hit, sy=-0.045 * wind)
        f.P.add('head', x=74.0 * wind - 118.0 * hit + 4.0 * rumble,
                y=34.0 * wind - 42.0 * hit,
                r=-6.8 * wind + 10.8 * hit)
        # Keep boulder lip seated flush during wind (-2.8 deg), then pitch HUGE forward-down (+12.4 deg)!
        sh_r = -2.8 * wind + 12.4 * shell_hit + 3.6 * spring + 0.7 * rumble
        seal_rock_shell(f, r=sh_r,
                        x=16.0 * wind + 26.0 * (hit - shell_hit) - 34.0 * shell_hit,
                        y=-8.0 * wind - 18.0 * shell_hit + 4.0 * spring)
        f.P.add('tail', x=20.0 * wind - 42.0 * shell_hit,
                y=10.0 * wind - 6.0 * hit, r=7.5 * wind - 11.0 * hit + 4.5 * spring)

        pedal(f, t, 1.12 * (0.75 * wind + hit), 1.25, sharp=True)
        belly(f, t, 0.72 * (0.4 * wind + hit), 1.3)
        feelers(f, t, drive=1.05 * shell_hit, tuck=0.88 * wind, spit=0.72 * hit, impact=contact, amp=1.20)
        blink(f, t, contact - 0.04, 0.94, dur_scale=1.15)

    elif CRYSTAL:
        # Coiled darting crystalline lance-jab hitting 0.48s (root dx ~ 60px <= 68px).
        wind = hold(t, 0.0, 0.25, 0.35, 0.43)
        hit = lunge(t, 0.34, 0.48, 0.57, 1.36, hold_val=0.93)
        shell_hit = lunge(t, 0.39, 0.54, 0.64, 1.44, hold_val=0.90)
        spring = kick(t, 0.53, 4.0, 4.9) * (1.0 - ease(seg(t, 1.14, 1.50)))

        f.P.add('root', x=16.0 * wind - 44.0 * hit)
        f.P.add('body',
                sy=-0.036 * wind + 0.028 * hit,
                sx=0.024 * wind - 0.018 * hit)
        f.P.add('mantle', x=22.0 * wind - 32.0 * hit,
                y=-12.0 * wind + 16.0 * hit - 7.0 * shell_hit)
        f.P.add('throat', sx=0.070 * wind - 0.060 * hit, sy=-0.055 * hit)
        f.P.add('neck', x=48.0 * wind - 68.0 * hit, y=-16.0 * wind + 24.0 * hit,
                r=3.4 * wind - 1.1 * hit, sy=-0.042 * wind + 0.028 * hit)
        # Keep hit head.r >= -2.4 deg while darting aggressively forward-up!
        f.P.add('head', x=88.0 * wind - 128.0 * hit, y=-34.0 * wind + 48.0 * hit,
                r=8.2 * wind - 2.1 * hit)
        seal_crystal_shell(f,
                           x=14.0 * wind + 24.0 * (hit - shell_hit) - 26.0 * shell_hit,
                           r=-4.6 * wind + 10.2 * shell_hit + 3.2 * spring,
                           y=-12.0 * wind - 10.0 * shell_hit + 3.0 * spring)
        f.P.add('tail', x=18.0 * wind - 38.0 * shell_hit,
                r=9.0 * wind - 12.5 * shell_hit + 6.0 * spring, y=10.0 * wind)

        pedal(f, t, 1.15 * (0.75 * wind + hit), 1.22, sharp=True)
        belly(f, t, 0.74 * (0.4 * wind + hit), 1.28)
        feelers(f, t, drive=1.12 * shell_hit, tuck=0.80 * wind, spit=0.92 * hit, impact=contact, amp=1.24)
        blink(f, t, contact - 0.02, 0.88)

    else:
        # Slime Snail: rooted towering rear -> juicy sloppy head-slap hitting 0.48s (root dx ~ 36px <= 42px).
        wind = hold(t, 0.0, 0.25, 0.35, 0.43)
        hit = lunge(t, 0.34, 0.48, 0.58, 1.38, hold_val=0.91)
        follow = lunge(t, 0.40, 0.56, 0.66, 1.45, hold_val=0.88)
        spring = kick(t, 0.54, 2.8, 4.0) * (1.0 - ease(seg(t, 1.15, 1.50)))

        f.P.add('root', x=10.0 * wind - 26.0 * hit)
        f.P.add('body',
                sy=-0.032 * wind + 0.024 * hit,
                sx=0.022 * wind - 0.016 * hit)
        f.P.add('mantle', x=18.0 * wind - 28.0 * hit,
                y=-8.0 * wind + 16.0 * hit + 6.0 * spring)
        f.P.add('throat', sx=0.22 * wind - 0.09 * hit, sy=0.11 * wind - 0.075 * hit)
        f.P.add('neck', x=54.0 * wind - 66.0 * hit, y=36.0 * wind - 32.0 * hit,
                r=-6.8 * wind + 9.4 * hit - 2.6 * spring,
                sx=0.085 * wind - 0.03 * hit, sy=0.04 * wind - 0.06 * hit)
        f.P.add('head', x=94.0 * wind - 138.0 * hit + 15.0 * spring,
                y=76.0 * wind - 72.0 * hit + 12.0 * spring,
                r=-11.6 * wind + 14.8 * hit - 4.0 * spring)
        f.P.add('tail', x=12.0 * wind - 24.0 * follow,
                r=-11.5 * wind + 18.0 * follow + 9.0 * spring,
                y=-8.0 * wind + 26.0 * follow + 8.0 * spring)

        pedal(f, t, 1.05 * (0.7 * wind + hit), 1.25)
        belly(f, t, 1.02 * (0.45 * wind + hit), 1.22)
        feelers(f, t, drive=1.05 * follow, tuck=0.52 * wind, spit=0.98 * hit, impact=contact, amp=1.22)
        for i in range(3):
            whip = lunge(t, 0.35 + i * 0.018, 0.52 + i * 0.032, 0.66 + i * 0.03, 1.28 + i * 0.04)
            pend = kick(t, 0.56 + i * 0.042, 2.35 - i * 0.22, 2.7) * (1.0 - ease(seg(t, 1.24, 1.50)))
            tip(
                f, f'drool_{i}',
                sway=(20 + i * 5) * wind - (78 + i * 14) * whip + (36 + i * 6) * pend,
                pull=-24.0 * wind - (42 + i * 8) * whip - 16.0 * abs(pend),
                bend=8.0 * wind - 28.0 * whip + 14.0 * pend,
                curl=-16.0 * wind - 26.0 * whip - 14.0 * abs(pend),
                wave=26.0 * whip + 16.0 * abs(pend),
                phase=TAU * t * 3.1 - i * 0.95,
            )

    return finish(f)


def cast(t):
    """Species-distinct spit/cast with rooted feet (root dx <= 30px) and dynamic throat/head heave."""
    f = Frame()
    inhale = hold(t, 0.0, 0.30, 0.44, 0.57)
    jet = lunge(t, 0.44, 0.58, 0.68, 1.18, hold_val=0.92)
    settle = kick(t, 0.66, 3.8 if CRYSTAL else 2.6, 4.2) * (1.0 - ease(seg(t, 1.18, 1.50)))

    if SLIME:
        f.P.add('root', x=10.0 * inhale - 20.0 * jet)
        f.P.add('body', sy=-0.032 * inhale + 0.024 * jet, sx=0.022 * inhale - 0.014 * jet)
        f.P.add('mantle', x=12.0 * inhale - 18.0 * jet, y=-12.0 * inhale + 18.0 * jet + 6.0 * settle)
        f.P.add('throat', sx=0.25 * inhale - 0.10 * jet, sy=0.13 * inhale - 0.08 * jet)
        f.P.add('neck', x=44.0 * inhale - 58.0 * jet, y=30.0 * inhale - 22.0 * jet,
                r=-6.0 * inhale + 8.0 * jet, sx=0.095 * inhale - 0.03 * jet, sy=0.055 * inhale - 0.06 * jet)
        f.P.add('head', x=78.0 * inhale - 128.0 * jet + 14.0 * settle,
                y=68.0 * inhale - 54.0 * jet + 10.0 * settle,
                r=-10.8 * inhale + 12.8 * jet - 3.6 * settle)
        f.P.add('tail', r=-12.5 * inhale + 17.5 * jet + 8.5 * settle, y=14.0 * inhale + 14.0 * jet)
        belly(f, t, 0.96 * (inhale + jet), 1.30)
        feelers(f, t, drive=0.70 * settle, tuck=0.40 * inhale, spit=1.22 * jet, impact=0.58, amp=1.18)
        for i in range(3):
            sling = lunge(t, 0.43 + i * 0.018, 0.60 + i * 0.035, 0.74 + i * 0.03, 1.30 + i * 0.04)
            pend = kick(t, 0.64 + i * 0.042, 2.4 - i * 0.2, 2.6) * (1.0 - ease(seg(t, 1.24, 1.50)))
            tip(
                f, f'drool_{i}',
                sway=(18 + i * 5) * inhale - (80 + i * 14) * sling + (38 + i * 6) * pend,
                pull=-22.0 * inhale - (42 + i * 8) * sling - 14.0 * abs(pend),
                bend=8.0 * inhale - 28.0 * sling + 14.0 * pend,
                curl=-14.0 * inhale - 26.0 * sling - 14.0 * abs(pend),
                wave=28.0 * sling + 14.0 * abs(pend),
                phase=TAU * t * 3.4 - i * 0.95,
            )
    elif CRYSTAL:
        chime = math.sin(TAU * t * 14.0) * bump(t, 0.54, 0.62, 0.88)
        f.P.add('root', x=8.0 * inhale - 18.0 * jet)
        f.P.add('body', sy=-0.024 * inhale + 0.022 * jet, sx=0.016 * inhale - 0.014 * jet)
        f.P.add('mantle', x=10.0 * inhale - 16.0 * jet, y=-10.0 * inhale + 19.0 * jet)
        f.P.add('throat', sx=0.18 * inhale - 0.07 * jet, sy=0.095 * inhale - 0.06 * jet)
        f.P.add('neck', x=32.0 * inhale - 52.0 * jet, y=-6.0 * inhale + 28.0 * jet,
                r=2.8 * inhale - 1.2 * jet, sy=0.04 * inhale - 0.05 * jet)
        f.P.add('head', x=60.0 * inhale - 108.0 * jet + 10.0 * settle + 2.5 * chime,
                y=16.0 * inhale + 54.0 * jet,
                r=4.4 * inhale - 2.3 * jet + 1.8 * settle)
        f.P.add('shell', r=-5.0 * inhale + 7.2 * jet + 2.6 * settle + 0.9 * chime,
                x=8.0 * inhale - 14.0 * jet, y=-6.0 * inhale + 5.0 * jet)
        f.P.add('tail', r=-8.5 * inhale + 12.5 * jet + 5.2 * settle, y=9.0 * inhale)
        belly(f, t, 0.56 * (inhale + jet), 1.36)
        feelers(f, t, drive=0.65 * settle, tuck=0.48 * inhale, spit=1.12 * jet, impact=0.58, amp=1.18)
        blink(f, t, 0.56, 0.80)
    else:
        f.P.add('root', x=9.0 * inhale - 19.0 * jet)
        f.P.add('body', sy=-0.036 * inhale + 0.020 * jet, sx=0.022 * inhale - 0.012 * jet)
        f.P.add('mantle', x=12.0 * inhale - 16.0 * jet, y=-10.0 * inhale + 12.0 * jet)
        f.P.add('throat', sx=0.19 * inhale - 0.08 * jet, sy=0.095 * inhale - 0.06 * jet)
        f.P.add('neck', x=30.0 * inhale - 48.0 * jet, y=14.0 * inhale - 14.0 * jet,
                sy=0.04 * inhale - 0.055 * jet)
        f.P.add('head', x=56.0 * inhale - 96.0 * jet + 10.0 * settle,
                y=36.0 * inhale - 32.0 * jet,
                r=-6.2 * inhale + 8.8 * jet)
        seal_rock_shell(f, r=-2.6 * inhale + 7.8 * jet + 2.5 * settle,
                        x=8.0 * inhale - 16.0 * jet,
                        y=-6.0 * inhale - 12.0 * jet)
        f.P.add('tail', r=-7.0 * inhale + 10.5 * jet + 3.8 * settle, y=6.0 * inhale)
        belly(f, t, 0.54 * (inhale + jet), 1.42)
        feelers(f, t, drive=0.68 * settle, tuck=0.58 * inhale, spit=1.02 * jet, impact=0.58, amp=1.14)
        blink(f, t, 0.55, 0.88, dur_scale=1.15)

    pedal(f, t, 0.68 * (inhale + jet), 1.38)
    return finish(f)


def retreat(t):
    """Genuine turtle-style tuck deep into shell (or coiled slug mound); no rubber body squash."""
    f = Frame()
    eyes = hold(t, 0.0, 0.20, 0.82, 1.38)
    head_in = hold(t, 0.06, 0.42, 0.74, 1.40)
    torso = hold(t, 0.14, 0.50, 0.78, 1.46)
    peek = bump(t, 0.86, 1.09, 1.42)
    clunk = kick(t, 0.55, 2.9, 5.2) * (1.0 - ease(seg(t, 1.15, 1.50)))

    if SLIME:
        # Shell-less slug curls inward into a compact defensive mound via head/tail/rib articulation.
        f.P.add('body', sy=-0.038 * torso, sx=0.028 * torso, y=-5.0 * torso)
        f.P.add('mantle', x=-16.0 * torso, y=-14.0 * torso)
        f.P.add('throat', sx=0.10 * torso, sy=-0.09 * head_in)
        f.P.add('neck', x=84.0 * torso - 18.0 * peek, y=-54.0 * torso + 12.0 * peek,
                r=7.8 * torso, sy=-0.08 * torso, sx=0.05 * torso)
        f.P.add('head', x=158.0 * head_in - 34.0 * peek, y=-108.0 * head_in + 26.0 * peek,
                r=13.2 * head_in - 3.6 * peek, sx=-0.06 * head_in, sy=-0.09 * head_in)
        f.P.add('tail', x=-54.0 * torso, y=18.0 * torso, r=12.5 * torso)
        for i in range(len(RIBS)):
            arch = math.sin(math.pi * (i + 0.5) / len(RIBS))
            f.P.add(f'rib_{i}', y=12.0 * arch * torso, sy=0.03 * arch * torso)
        for i in range(3):
            tip(f, f'drool_{i}',
                sway=(34 + i * 7) * head_in - 18 * peek + 16 * clunk,
                pull=-10.0 * head_in, bend=10 * head_in, curl=-6 * abs(clunk))
    elif ROCK:
        f.P.add('root', x=14.0 * torso)
        f.P.add('body', sy=-0.036 * torso, sx=0.022 * torso, y=-5.0 * torso)
        f.P.add('mantle', x=-14.0 * torso, y=-12.0 * torso)
        f.P.add('throat', sx=0.07 * torso, sy=-0.095 * head_in)
        f.P.add('neck', x=58.0 * torso - 12.0 * peek, y=-20.0 * torso + 6.0 * peek, sy=-0.08 * torso)
        f.P.add('head', x=104.0 * head_in - 28.0 * peek, y=-42.0 * head_in + 18.0 * peek,
                r=8.2 * head_in - 2.6 * peek, sx=-0.07 * head_in, sy=-0.095 * head_in)
        # +r pitches armored rock brow hard FORWARD-DOWN shielding tucked face!
        seal_rock_shell(f, r=10.4 * torso + 2.6 * clunk,
                        x=-34.0 * torso, y=-20.0 * torso + 3.0 * clunk)
        f.P.add('tail', x=-40.0 * torso, y=8.0 * torso, r=7.0 * torso)
    else:
        f.P.add('root', x=14.0 * torso)
        f.P.add('body', sy=-0.036 * torso, sx=0.022 * torso, y=-5.0 * torso)
        f.P.add('mantle', x=-14.0 * torso, y=-12.0 * torso)
        f.P.add('throat', sx=0.07 * torso, sy=-0.095 * head_in)
        f.P.add('neck', x=68.0 * torso - 14.0 * peek, y=-22.0 * torso + 8.0 * peek, sy=-0.08 * torso)
        f.P.add('head', x=126.0 * head_in - 34.0 * peek, y=-46.0 * head_in + 20.0 * peek,
                r=8.6 * head_in - 2.2 * peek, sx=-0.07 * head_in, sy=-0.095 * head_in)
        f.P.add('shell', x=-30.0 * torso, r=8.8 * torso + 2.6 * clunk, y=-16.0 * torso + 3.0 * clunk)
        f.P.add('tail', x=-44.0 * torso, y=9.0 * torso, r=8.0 * torso)

    tip(f, 'stalk_0',
        sway=(24.0 if CRYSTAL else (18.0 if ROCK else 30.0)) * eyes - 22.0 * peek + 8.0 * clunk,
        pull=(-18.0 if not SLIME else -20.0) * eyes + 12.0 * peek,
        bend=-10.0 * eyes, curl=-12.0 * eyes, shorten=0.195 * eyes)
    tip(f, 'stalk_1',
        sway=(20.0 if ROCK else (26.0 if CRYSTAL else 32.0)) * eyes - (8.0 if ROCK else 14.0) * peek + 6.0 * clunk,
        pull=(-9.0 if ROCK else (-13.0 if CRYSTAL else -18.0)) * eyes + 10.0 * peek,
        bend=(6.0 if ROCK else 9.0) * eyes, curl=(-6.0 if ROCK else (-10.0 if CRYSTAL else -12.0)) * eyes,
        shorten=0.195 * eyes)
    if not SLIME:
        lid_shut = clamp(0.90 * eyes - 0.42 * peek, 0.0, 0.91)
        for i in range(2):
            set_lid(f, i, lid_shut)

    return finish(f)


def crawl(t):
    """4-beat gastropod stride: tail gather -> head reach -> tall rolling pedal wave -> heavy shell step@0.62."""
    f = Frame()
    gather = bump(t, 0.0, 0.30, 0.72)
    reach = hold(t, 0.06, 0.36, 0.62, 1.24)
    pull = stroke(t, 0.36, 0.66, 0.88, 1.56, hold_val=0.90)
    shell_step = stroke(t, 0.44, 0.74, 0.98, 1.58, hold_val=0.90)
    step_thud = kick(t, 0.62, 2.8 if ROCK else 3.3, 4.8) * (1.0 - ease(seg(t, 1.24, 1.60)))
    env = hold(t, 0.0, 0.18, 1.26, 1.60)

    # Tight forward root step synced with rolling pedal traction (root dx <= 28px).
    stride_x = -28.0 if ROCK else (-24.0 if CRYSTAL else -20.0)
    f.P.add('root', x=stride_x * stroke(t, 0.28, 0.68, 0.92, 1.56))
    f.P.add('body', sy=0.026 * gather - 0.026 * pull, sx=-0.016 * gather + 0.016 * pull)
    f.P.add('tail', x=-50.0 * gather - 30.0 * shell_step,
            y=15.0 * gather + 8.0 * shell_step,
            r=(10.5 if SLIME else 7.4) * gather + 3.8 * shell_step)
    f.P.add('mantle', x=20.0 * reach - 36.0 * shell_step,
            y=13.0 * gather - 10.0 * pull + 3.0 * step_thud)
    f.P.add('neck', x=-54.0 * reach + 20.0 * pull,
            y=(20.0 if SLIME else 14.0) * reach - 6.0 * pull,
            r=(3.0 if SLIME else -1.2) * reach + 1.8 * pull)
    f.P.add('head', x=(-92.0 if ROCK else -104.0) * reach + 24.0 * pull,
            y=(34.0 if SLIME else 26.0) * reach - 10.0 * pull,
            r=(-6.2 if SLIME else (-4.4 if ROCK else -2.0)) * reach + 2.4 * pull)
    f.P.add('throat', sx=0.065 * pull - 0.032 * reach, sy=-0.032 * reach + 0.042 * pull)

    if ROCK:
        seal_rock_shell(f,
                        r=-0.8 * reach + 8.6 * shell_step + 2.2 * step_thud,
                        x=-4.0 * reach - 34.0 * shell_step,
                        y=-16.0 * reach - 16.0 * shell_step + 3.0 * step_thud)
    elif CRYSTAL:
        seal_crystal_shell(f,
                           x=6.0 * reach - 34.0 * shell_step,
                           r=-2.6 * reach + 6.8 * shell_step + 2.2 * step_thud,
                           y=-14.0 * reach - 11.0 * shell_step + 3.0 * step_thud)

    pedal(f, t, (1.46 if ROCK else 1.56) * env, 1.28, sharp=True)
    belly(f, t, (1.02 if SLIME else 0.78) * env, 1.28)
    feelers(f, t, drive=0.66 * pull, spit=0.40 * reach, impact=0.62, amp=1.08, fade_t=(1.2, 1.6))
    tip(f, 'stalk_0', sway=-36.0 * reach + 14.0 * gather, pull=18.0 * reach)
    tip(f, 'stalk_1', sway=(-10.0 if ROCK else -16.0) * reach + 12.0 * gather, pull=16.0 * reach)
    if SLIME:
        for i in range(3):
            tip(f, f'drool_{i}',
                sway=28.0 * reach - 36.0 * pull + 26.0 * step_thud,
                pull=-12.0 * reach - 10.0 * pull,
                wave=16.0 * env, phase=TAU * t * 2.6 - i * 0.9)

    return finish(f)


def hurt(t, broken=False):
    """Crisp internal shock recoil & eye-stalk whip (root dx <= 34px, body |sy-1| <= 0.038)."""
    f = Frame()
    dur = 1.0 if broken else 0.7
    if broken:
        shock = key(t, (0, 0), (0.05, 0.55), (0.12, 1.0), (0.24, 0.78), (0.56, -0.14), (1.0, 0))
        shiver = math.sin(TAU * t * 15.0) * bump(t, 0.12, 0.30, 0.68)
        look = bump(t, 0.42, 0.68, 0.98)
        wobble = kick(t, 0.12, 4.2, 5.4) * (1.0 - ease(seg(t, 0.72, 1.0)))

        # root x range ~ [-4, +30] -> dx ~ 34px <= 38px.
        f.P.add('root', x=(22.0 if ROCK else 26.0) * shock + 3.0 * shiver)
        f.P.add('body', sy=-0.038 * max(0.0, shock) + 0.022 * look, sx=0.026 * max(0.0, shock))
        f.P.add('mantle', x=16.0 * shock, y=-18.0 * max(0.0, shock) + 4.0 * shiver)
        f.P.add('throat', sx=0.095 * shock, sy=-0.08 * max(0.0, shock))
        f.P.add('neck', x=36.0 * shock - 16.0 * look, y=-12.0 * shock + 18.0 * look,
                r=(4.2 if not CRYSTAL else 3.6) * shock - (1.0 if CRYSTAL else 3.8) * look,
                sy=-0.06 * max(0.0, shock))
        f.P.add('head', x=(68.0 if ROCK else 76.0) * shock - 28.0 * look + 6.0 * shiver,
                y=-26.0 * shock + 42.0 * look + 4.0 * shiver,
                r=(5.4 if CRYSTAL else -7.5) * shock - (2.0 if CRYSTAL else 7.2) * look)
        if ROCK:
            seal_rock_shell(f, r=-2.8 * shock + 2.8 * wobble, x=-10.0 * shock, y=-4.0 * shock)
        elif CRYSTAL:
            f.P.add('shell', r=-7.2 * shock + 3.2 * wobble, x=-16.0 * shock, y=8.0 * shock)
        f.P.add('tail', r=12.0 * shock + 5.5 * wobble, y=12.0 * max(0.0, shock))
        belly(f, t, 0.65 * max(0.0, shock), 0.7)
        pedal(f, t, 0.42 * max(0.0, shock), 0.75)

        tip(f, 'stalk_0',
            sway=-56.0 * max(0.0, shock) - 18.0 * shiver - 24.0 * look,
            pull=28.0 * max(0.0, shock) + 26.0 * look,
            bend=-20.0 * shock, curl=-14.0 * shock + 12.0 * look,
            wave=15.0 * abs(shiver), phase=TAU * t * 6.0,
            shorten=0.08 * max(0.0, shock))
        tip(f, 'stalk_1',
            sway=(24.0 if ROCK else 46.0) * max(0.0, shock) + (8.0 if ROCK else 14.0) * shiver + 22.0 * look,
            pull=28.0 * max(0.0, shock) + 28.0 * look,
            bend=(9.0 if ROCK else 14.0) * shock, curl=8.0 * look,
            shorten=0.08 * max(0.0, shock))
        if SLIME:
            for i in range(3):
                tip(f, f'drool_{i}', sway=-66.0 * shock + 34.0 * wobble, pull=-20.0 * max(0.0, shock),
                    wave=22.0 * max(0.0, shock), phase=TAU * t * 5.0 - i)
        blink(f, t, 0.04, 0.96, asym=0.02, dur_scale=0.85)
        blink(f, t, 0.50, 0.90, asym=0.03, dur_scale=0.78)
    else:
        shock = key(t, (0, 0), (0.085, 1.0), (0.18, 0.72), (0.42, -0.16), (dur, 0))
        trail = stroke(t, 0.03, 0.14, 0.22, dur)
        wobble = kick(t, 0.11, 3.8, 5.6) * (1.0 - ease(seg(t, 0.48, dur)))

        # root x range ~ [-4.5, +28] -> dx ~ 32.5px <= 38px.
        f.P.add('root', x=(23.0 if ROCK else 28.0) * shock)
        f.P.add('body', sy=-0.038 * max(0.0, shock), sx=0.025 * max(0.0, shock))
        f.P.add('mantle', x=14.0 * shock, y=-13.0 * trail)
        f.P.add('throat', sx=0.085 * shock, sy=-0.075 * max(0.0, shock))
        f.P.add('neck', x=30.0 * shock, y=-10.0 * shock, sy=-0.055 * max(0.0, shock))
        f.P.add('head', x=(60.0 if ROCK else 74.0) * shock,
                y=(-24.0 if not SLIME else -38.0) * shock,
                r=(7.2 if not SLIME else 9.6) * shock)
        if ROCK:
            seal_rock_shell(f, r=-2.2 * trail + 2.6 * wobble, x=-12.0 * shock, y=-14.0 * trail)
        elif CRYSTAL:
            seal_crystal_shell(f, r=-4.8 * trail + 2.8 * wobble, x=-16.0 * shock, y=-6.0 * trail)
        f.P.add('tail', r=8.8 * trail + 4.4 * wobble)
        belly(f, t, (0.64 if SLIME else 0.38) * trail, 0.65)
        feelers(f, t, drive=1.10 * trail, tuck=0.72 * max(0.0, shock), impact=0.085, amp=1.08, fade_t=(0.48, dur))
        if not SLIME:
            wince = clamp(0.90 * max(0.0, shock), 0.0, 0.92)
            for i in range(2):
                set_lid(f, i, wince)

    return finish(f)


def die(t):
    """Three completely distinct, species-characteristic 1.80s death animations.
    Late alpha fade 1.35..1.80s stays synced with NDepthsSnailVisuals.cs painted shell fade.
    """
    f = Frame()
    alpha = 1.0 - ease(seg(t, 1.35, 1.80))

    if CRYSTAL:
        # 「脆晶共鸣缩壳 / Shimmering Crystal Retreat」
        # Beat 1 (0.00-0.32s): 18 Hz brittle crystalline resonant tremor + double ice-cyan white shimmer ring!
        tremor = math.sin(TAU * 18.0 * t) * math.exp(-4.6 * t) * (1.0 - ease(seg(t, 0.28, 0.44)))
        jolt = bump(t, 0.0, 0.08, 0.28)
        ring_splay = bump(t, 0.0, 0.07, 0.22)

        # Beat 2 (0.22-0.76s): Startled staggered spiral eye-stalk snap-retraction (stalk_0 -> stalk_1)!
        snap0 = ease_out(seg(t, 0.20, 0.36))
        snap1 = ease_out(seg(t, 0.34, 0.52))
        panic1 = bump(t, 0.18, 0.29, 0.38)  # stalk_1 stays startled open for ~0.14s after stalk_0 snaps!
        coil0 = ease(seg(t, 0.22, 0.70))
        coil1 = ease(seg(t, 0.36, 0.76))

        # Beat 3 (0.38-1.28s): Nervous purple body pulls DEEP backward under pitched crystal visor (+11.2 deg),
        # tail tucking IN forward like sealing inside a cracked geode -> frost-pale stillness!
        # Start visor slightly ahead of neck tuck so the front crystal rim stays 100% sealed (no sliver notch).
        tuck = ease(seg(t, 0.42, 1.16))
        visor = ease(seg(t, 0.36, 1.14))
        clink = kick(t, 1.14, 4.4, 8.5) * (1.0 - ease(seg(t, 1.26, 1.38)))

        f.P.add('root', x=9.0 * tuck + 4.5 * tremor)
        f.P.add('body', sy=-0.036 * tuck, sx=0.022 * tuck, y=-4.0 * tuck)
        f.P.add('mantle', x=-18.0 * tuck + 2.5 * tremor, y=-14.0 * tuck)
        f.P.add('throat', sx=0.06 * tuck, sy=-0.10 * tuck)
        f.P.add('neck',
                x=86.0 * tuck + 14.0 * jolt + 4.0 * tremor,
                y=-24.0 * tuck + 2.0 * tremor,
                r=3.6 * tuck,
                sy=-0.085 * tuck)
        f.P.add('head',
                x=162.0 * tuck + 24.0 * jolt + 7.5 * tremor,
                y=-48.0 * tuck + 5.0 * jolt + 3.5 * tremor,
                r=10.2 * tuck - 1.2 * ring_splay,
                sx=-0.075 * tuck,
                sy=-0.105 * tuck)
        seal_crystal_shell(f,
                           r=11.2 * visor + 2.1 * tremor + 1.0 * clink,
                           x=-36.0 * visor + 6.0 * tremor,
                           y=-19.0 * visor - 6.0 * bump(t, 0.24, 0.42, 0.62) + 3.5 * tremor)
        # Tail curls tightly FORWARD (-x) under rear crystal rim -> sealed geode silhouette!
        f.P.add('tail', x=-64.0 * tuck, y=11.0 * tuck, r=11.0 * tuck + 1.4 * tremor)

        # Sole draws compactly inward toward shell base (all tips planted on y=0).
        n_foot = len(FOOT)
        for i in range(n_foot):
            u = (i - (n_foot - 1) * 0.5) / ((n_foot - 1) * 0.5)  # -1 front .. +1 rear
            f.P.add(f'foot_{i}', x=-18.0 * u * tuck + 1.5 * tremor * (1.0 - abs(u)))
        for i in range(len(RIBS)):
            f.P.add(f'rib_{i}', y=-5.5 * tuck + 1.5 * tremor, sx=-0.015 * tuck)

        # Staggered spiral eye-stalk snap retraction (shorten capped at 0.195 -> min_sy >= 0.805,
        # curl/pull tuned inside sclera-cap safe zone so eyeball rims never invert).
        tip(f, 'stalk_0',
            sway=24.0 * coil0 - 28.0 * ring_splay + 16.0 * tremor,
            pull=-18.0 * coil0 + 22.0 * ring_splay,
            bend=-9.5 * coil0 - 8.0 * ring_splay,
            curl=-11.5 * coil0,
            shorten=0.195 * snap0)
        tip(f, 'stalk_1',
            sway=27.0 * coil1 - 14.0 * ring_splay - 12.0 * panic1 + 14.0 * tremor,
            pull=-13.0 * coil1 + 20.0 * ring_splay + 16.0 * panic1,
            bend=9.0 * coil1,
            curl=-11.0 * coil1 + 8.0 * panic1,
            shorten=0.195 * snap1)

        # Crisp staggered eyelid slam-shut: stalk_0 @ 0.26s, stalk_1 @ 0.40s!
        set_lid(f, 0, 0.94 * ease_out(seg(t, 0.20, 0.26)))
        set_lid(f, 1, 0.94 * ease_out(seg(t, 0.34, 0.40)))

        # Double sharp ice-crystal white-cyan shimmer ring -> frost-pale stillness (0.76, 0.85, 0.94)!
        ring1 = bump(t, 0.00, 0.06, 0.14)
        ring2 = bump(t, 0.14, 0.22, 0.32)
        chill = ease(seg(t, 0.34, 1.18))
        base_col = lerp_rgb((1.0, 1.0, 1.0), (0.76, 0.85, 0.94), chill)
        rgb = lerp_rgb(base_col, (0.76, 0.96, 1.0), ring1)
        rgb = lerp_rgb(rgb, (0.82, 0.97, 1.0), ring2)
        f.tint = (rgb[0], rgb[1], rgb[2], alpha)

    elif ROCK:
        # 「巨岩双震坠压 / 老龟异拍闭目」
        # Beat 1 (0.00-0.36s): Exhausted heavy trembling strain — boulder rocks slightly back-up
        # (visor strictly sealed!), thick orange head gasping upward weakly.
        strain = hold(t, 0.0, 0.18, 0.28, 0.42)
        strain_vib = math.sin(TAU * 7.5 * t) * bump(t, 0.04, 0.20, 0.38)

        # Beat 2 (0.36-0.92s): TWO HEAVY SEISMIC SHELL THUD CRASHES (0.58s & 0.80s)!
        crash_r = key(
            t,
            (0.00, 0.0),
            (0.22, -2.5),
            (0.36, -1.8),
            (0.48, 3.2),
            (0.58, 11.4),   # THUD #1!
            (0.68, 6.2),    # heavy stone bounce
            (0.80, 12.6),   # THUD #2!
            (0.88, 10.6),   # micro settle rebound
            (0.96, 12.0),   # dead heavy boulder rest
            (1.80, 12.0),
        )
        crash_y = key(
            t,
            (0.00, 0.0),
            (0.22, -2.0),
            (0.36, -2.0),
            (0.58, -28.0),  # THUD #1!
            (0.68, -14.0),  # heavy bounce
            (0.80, -32.0),  # THUD #2!
            (0.88, -26.0),
            (0.96, -30.0),
            (1.80, -30.0),
        )
        crash_x = key(
            t,
            (0.00, 0.0),
            (0.24, 6.0),
            (0.58, -22.0),
            (0.68, -17.0),
            (0.80, -28.0),
            (0.96, -27.0),
            (1.80, -27.0),
        )
        quake1 = kick(t, 0.58, 13.0, 10.5) * (1.0 - ease(seg(t, 0.74, 0.82)))
        quake2 = kick(t, 0.80, 12.0, 9.5) * (1.0 - ease(seg(t, 1.02, 1.16)))
        quake = 1.0 * quake1 + 0.72 * quake2
        thud_jolt = bump(t, 0.57, 0.61, 0.70) + 0.65 * bump(t, 0.79, 0.83, 0.93)

        # Beat 3 (0.64-1.28s): Stubborn old orange head & neck slump slowly OUTWARD (-x) & FLAT along y=0!
        slump_out = ease(seg(t, 0.48, 1.24))
        stalk_sag = ease(seg(t, 0.56, 1.28))

        # Tight seismic micro-rumble only (root dx <= 16px).
        f.P.add('root', x=-4.0 * slump_out + 6.5 * quake + 1.8 * strain_vib)
        f.P.add('body',
                sy=-0.038 * slump_out - 0.006 * thud_jolt,
                sx=0.026 * slump_out + 0.004 * thud_jolt,
                y=-5.0 * slump_out - 3.5 * thud_jolt)
        f.P.add('mantle',
                x=-10.0 * slump_out + 4.0 * quake,
                y=10.0 * strain - 16.0 * slump_out - 5.0 * thud_jolt + 2.0 * strain_vib)
        f.P.add('throat', sx=0.065 * slump_out + 0.04 * strain, sy=-0.075 * slump_out)
        # Neck lifts slightly in Beat 1 strain (keeping boulder lip 100% sealed!) then slumps forward-low!
        f.P.add('neck',
                x=10.0 * strain - 36.0 * slump_out + 4.0 * quake,
                y=15.0 * strain - 30.0 * slump_out + 5.0 * thud_jolt,
                r=-2.2 * strain + 6.4 * slump_out,
                sy=-0.04 * slump_out, sx=0.03 * slump_out)
        # Thick orange head gasps up slightly, then drops OUTWARD & FLAT along ground ahead of boulder!
        f.P.add('head',
                x=14.0 * strain - 70.0 * slump_out + 5.5 * quake + 2.5 * strain_vib,
                y=28.0 * strain - 62.0 * slump_out + 9.0 * thud_jolt + 2.5 * strain_vib,
                r=-5.8 * strain + 14.5 * slump_out - 1.8 * thud_jolt,
                sy=-0.04 * slump_out)
        seal_rock_shell(f,
                        r=crash_r + 0.65 * strain_vib + 0.8 * quake,
                        x=crash_x + 3.5 * quake,
                        y=crash_y + 1.8 * strain_vib)
        # Tail droops slack & flat backward behind boulder!
        f.P.add('tail', x=20.0 * slump_out + 4.0 * quake,
                y=-11.0 * slump_out + 4.0 * thud_jolt,
                r=-9.8 * slump_out + 2.5 * quake)

        # Front foot sole relaxes outward beneath the heavy orange chin while vibrating on both thuds (y=0!).
        n_foot = len(FOOT)
        for i in range(n_foot):
            taper = math.sin(math.pi * i / (n_foot - 1)) ** 0.7
            u = (i - (n_foot - 1) * 0.5) / ((n_foot - 1) * 0.5)
            chin_glide = -48.0 * ((1.0 - i / (n_foot - 1)) ** 2.2)
            f.P.add(f'foot_{i}',
                    x=(chin_glide + 14.0 * max(0.0, u)) * slump_out + (4.5 - 2.0 * abs(u)) * quake,
                    y=3.5 * thud_jolt * taper)
        for i in range(len(RIBS)):
            # Front ribs lift softly during strain to guarantee rock visor overlap, then compress flat under boulder.
            front_lift = (10.0 - i * 2.0) * strain
            depress = ease(seg(t, 0.50 + i * 0.04, 0.92 + i * 0.04))
            f.P.add(f'rib_{i}', y=front_lift - 10.5 * depress - 3.0 * thud_jolt, sx=0.025 * depress)

        # Eye-stalks sag forward horizontal AHEAD of the boulder (extended & weary, NOT tucked!).
        tip(f, 'stalk_0',
            sway=-64.0 * stalk_sag + 10.0 * strain + 11.0 * quake,
            pull=-34.0 * stalk_sag + 16.0 * strain + 6.0 * thud_jolt,
            bend=-24.0 * stalk_sag,
            curl=-30.0 * stalk_sag,
            shorten=0.06 * stalk_sag)
        tip(f, 'stalk_1',
            sway=-12.0 * stalk_sag + 6.0 * strain + 5.0 * quake,
            pull=-9.5 * stalk_sag + 14.0 * strain + 4.0 * thud_jolt,
            bend=-6.0 * stalk_sag,
            curl=-9.5 * stalk_sag,
            shorten=0.05 * stalk_sag)

        # Asynchronous weary turtle eye-closure:
        # stalk_0_lid droops heavily shut at 0.72s; stalk_1_lid struggles half-open peering weakly, shuts at 1.08s!
        lid0 = key(
            t,
            (0.00, 0.0),
            (0.18, 0.28),
            (0.42, 0.16),
            (0.58, 0.82),   # wince on THUD #1
            (0.64, 0.72),
            (0.72, 0.94),   # front eye shuts heavy!
            (1.80, 0.94),
        )
        lid1 = key(
            t,
            (0.00, 0.0),
            (0.20, 0.22),
            (0.42, 0.12),
            (0.58, 0.76),   # wince on THUD #1
            (0.68, 0.44),   # struggles half-open!
            (0.80, 0.68),   # winces slightly on THUD #2
            (0.89, 0.40),   # peers weakly one last time...
            (1.08, 0.94),   # finally shuts weary eye!
            (1.80, 0.94),
        )
        set_lid(f, 0, lid0)
        set_lid(f, 1, lid1)

        # Beat 4: Dark weathered granite tint (0.62, 0.60, 0.59) -> solemn fade 1.35..1.80s!
        stone = ease(seg(t, 0.44, 1.28))
        rgb = lerp_rgb((1.0, 1.0, 1.0), (0.62, 0.60, 0.59), stone)
        f.tint = (rgb[0], rgb[1], rgb[2], alpha)

    else:
        # SLIME SNAIL: 「黏液双喷嚏瘫融 / 歪倒眼柄」
        # Beat 1 (0.00-0.62s): Two hilarious wet convulsive gelatinous sneezes/gulps (0.18s & 0.48s)!
        in1 = bump(t, 0.00, 0.10, 0.18)
        sn1 = bump(t, 0.12, 0.18, 0.34)
        in2 = bump(t, 0.30, 0.40, 0.47)
        sn2 = bump(t, 0.41, 0.48, 0.64)

        # Beat 2 (0.55-1.18s): Rolling head-to-tail peristaltic melt-wave & soft floor spread!
        melt = ease(seg(t, 0.52, 1.18))
        spread = ease(seg(t, 0.56, 1.24))
        wobble = kick(t, 0.84, 2.2, 4.8) * (1.0 - ease(seg(t, 1.24, 1.48)))

        # Beat 3 (0.72-1.30s): Goofy opposite-direction eyestalk flop!
        flop0 = ease(seg(t, 0.66, 1.18))
        flop1 = ease(seg(t, 0.74, 1.28))
        sog0 = kick(t, 1.04, 2.6, 5.6) * (1.0 - ease(seg(t, 1.28, 1.46)))
        sog1 = kick(t, 1.12, 2.3, 5.2) * (1.0 - ease(seg(t, 1.30, 1.48)))

        f.P.add('root', x=8.0 * in1 - 10.0 * sn1 + 5.0 * in2 - 7.0 * sn2 - 4.0 * melt)
        # Strict anti-flatness: body sy >= 0.960 (>= 0.95)!
        f.P.add('body',
                sy=0.018 * in1 - 0.022 * sn1 + 0.012 * in2 - 0.016 * sn2 - 0.038 * melt,
                sx=-0.012 * in1 + 0.016 * sn1 + 0.032 * melt,
                y=-6.0 * melt)
        f.P.add('mantle',
                x=10.0 * in1 - 12.0 * sn1 - 6.0 * melt,
                y=12.0 * in1 - 14.0 * sn1 + 7.0 * in2 - 9.0 * sn2 - 20.0 * melt + 5.0 * wobble)
        f.P.add('throat',
                sx=0.26 * in1 - 0.12 * sn1 + 0.18 * in2 - 0.09 * sn2 + 0.09 * melt,
                sy=0.14 * in1 - 0.09 * sn1 + 0.09 * in2 - 0.07 * sn2 - 0.08 * melt)

        f.P.add('neck',
                x=32.0 * in1 - 36.0 * sn1 + 20.0 * in2 - 26.0 * sn2 - 28.0 * melt,
                y=28.0 * in1 - 44.0 * sn1 + 16.0 * in2 - 34.0 * sn2 - 70.0 * melt + 9.0 * wobble,
                r=-5.8 * in1 + 8.0 * sn1 - 3.6 * in2 + 5.8 * sn2 + 10.5 * melt,
                sx=0.09 * in1 + 0.05 * in2 + 0.045 * melt,
                sy=-0.06 * melt)
        f.P.add('head',
                x=58.0 * in1 - 72.0 * sn1 + 36.0 * in2 - 52.0 * sn2 - 58.0 * melt,
                y=54.0 * in1 - 88.0 * sn1 + 30.0 * in2 - 66.0 * sn2 - 150.0 * melt + 14.0 * wobble,
                r=-11.0 * in1 + 14.5 * sn1 - 7.0 * in2 + 11.0 * sn2 + 18.0 * melt - 3.2 * wobble,
                sy=-0.05 * melt)
        # Tail kicks on sneezes, then uncurls flat & slack behind!
        f.P.add('tail',
                x=30.0 * melt,
                y=-6.0 * in1 + 16.0 * sn1 + 10.0 * sn2 - 26.0 * melt + 5.0 * wobble,
                r=-9.0 * in1 + 14.0 * sn1 + 9.0 * sn2 - 17.5 * melt + 4.0 * wobble)

        # Rolling head-to-tail peristaltic melt-wave across rib_0..4 (0.08s lag each)!
        for i in range(len(RIBS)):
            t0 = 0.52 + i * 0.08
            crest = bump(t, t0 - 0.06, t0 + 0.06, t0 + 0.18)
            sub = ease(seg(t, t0, t0 + 0.36))
            sn_ripple = 9.0 * bump(t, 0.14 + i * 0.03, 0.22 + i * 0.03, 0.34 + i * 0.03)
            f.P.add(f'rib_{i}',
                    y=8.0 * crest + sn_ripple - 20.0 * sub,
                    sx=0.042 * sub,
                    sy=0.025 * crest - 0.052 * sub)

        # Foot sole spreads softly outward along cave floor y=0 (endpoints grounded!).
        n_foot = len(FOOT)
        for i in range(n_foot):
            u = (i - (n_foot - 1) * 0.5) / ((n_foot - 1) * 0.5)  # -1 front .. +1 rear
            taper = math.sin(math.pi * i / (n_foot - 1)) ** 0.9
            front_ooze = -12.0 * ((1.0 - i / (n_foot - 1)) ** 2.0)
            f.P.add(f'foot_{i}',
                    x=(24.0 * u + front_ooze) * spread,
                    y=5.0 * (sn1 + 0.6 * sn2) * taper,
                    sx=0.024 * spread)

        # Goofy asymmetric dead-slug eye-stalk flop:
        # stalk_0 (front wand) flops FAR forward-left (sway < 0),
        # stalk_1 (shepherd's crook) flops lazily FAR backward-right (sway > 0)!
        tip(f, 'stalk_0',
            sway=28.0 * in1 - 48.0 * sn1 + 18.0 * in2 - 34.0 * sn2 - 72.0 * flop0 + 14.0 * sog0,
            pull=22.0 * in1 - 24.0 * sn1 + 14.0 * in2 - 18.0 * sn2 - 38.0 * flop0 + 8.0 * sog0,
            bend=14.0 * in1 - 22.0 * sn1 - 46.0 * flop0 + 10.0 * sog0,
            curl=-18.0 * sn1 - 50.0 * flop0,
            wave=14.0 * (sn1 + 0.7 * sn2), phase=TAU * t * 4.5,
            shorten=0.05 * flop0)
        tip(f, 'stalk_1',
            sway=14.0 + 26.0 * in1 + 14.0 * sn1 + 16.0 * in2 + 56.0 * flop1 - 12.0 * sog1,
            pull=20.0 * in1 - 14.0 * sn1 + 12.0 * in2 - 12.0 * sn2 - 24.0 * flop1 + 6.0 * sog1,
            bend=14.0 * in1 + 52.0 * flop1 - 8.0 * sog1,
            curl=-12.0 * sn1 - 34.0 * flop1,
            wave=-10.0 * (sn1 + 0.7 * sn2), phase=TAU * t * 4.0 - 1.0,
            shorten=0.05 * flop1)

        # All 3 cyan drool strands violently slung forward-down onto y=0 on sneezes #1 & #2,
        # then stretched heavy & pooling softly along the ground!
        for i in range(3):
            sling1 = bump(t, 0.13 + i * 0.014, 0.21 + i * 0.020, 0.36 + i * 0.020)
            sling2 = bump(t, 0.42 + i * 0.014, 0.50 + i * 0.020, 0.68 + i * 0.022)
            pool = ease(seg(t, 0.52 + i * 0.03, 1.14 + i * 0.04))
            pend = kick(t, 0.56 + i * 0.035, 2.2 - i * 0.18, 3.6) * (1.0 - ease(seg(t, 1.15, 1.38)))
            tip(f, f'drool_{i}',
                sway=(22 + i * 5) * in1 - (78 + i * 11) * sling1
                     + (14 + i * 4) * in2 - (64 + i * 10) * sling2
                     + (-44.0 + i * 18.0) * pool + (22.0 + i * 4.0) * pend,
                pull=-18.0 * in1 - (68 + i * 9) * sling1 - (62 + i * 9) * sling2
                     - (78.0 + i * 5.0) * pool,
                bend=-28.0 * sling1 - 24.0 * sling2 + (-22.0 + i * 8.0) * pool + 10.0 * pend,
                curl=-48.0 * sling1 - 44.0 * sling2 - (66.0 + i * 6.0) * pool,
                wave=26.0 * (sling1 + 0.75 * sling2), phase=TAU * t * 3.8 - i * 0.9)

        # Beat 4: Murky pale-olive dim tint (0.68, 0.72, 0.60) -> wet fade 1.35..1.80s!
        murk = ease(seg(t, 0.56, 1.30))
        rgb = lerp_rgb((1.0, 1.0, 1.0), (0.68, 0.72, 0.60), murk)
        f.tint = (rgb[0], rgb[1], rgb[2], alpha)

    return finish(f)


def power_up(t):
    """Proud rearing battle swell (body dsy <= 0.070, zero root slide, sealed rock visor)."""
    f = Frame()
    crouch = bump(t, 0.0, 0.23, 0.44)
    swell = hold(t, 0.26, 0.56, 0.96, 1.44)
    pulse = math.sin(TAU * t * (6.8 if CRYSTAL else 4.5)) * bump(t, 0.46, 0.76, 1.10)
    ring = kick(t, 0.58, 3.6, 5.0) * (1.0 - ease(seg(t, 1.15, 1.50)))

    f.P.add('body',
            sy=-0.034 * crouch + 0.036 * swell,
            sx=0.024 * crouch - 0.022 * swell)
    f.P.add('mantle', y=-14.0 * crouch + 28.0 * swell + 2.8 * pulse)
    f.P.add('throat', sx=0.065 * crouch + 0.18 * swell + 0.022 * pulse, sy=-0.04 * crouch + 0.11 * swell)
    f.P.add('neck', x=26.0 * crouch - 32.0 * swell,
            y=-14.0 * crouch + (36.0 if SLIME else 30.0) * swell,
            r=3.2 * crouch - (1.0 if CRYSTAL else 5.2) * swell)
    f.P.add('head', x=48.0 * crouch - 50.0 * swell,
            y=-26.0 * crouch + (74.0 if SLIME else (62.0 if CRYSTAL else 56.0)) * swell + 3.5 * pulse,
            r=5.6 * crouch - (0.6 if CRYSTAL else (12.2 if SLIME else 9.0)) * swell)
    if ROCK:
        seal_rock_shell(f,
                        r=3.4 * crouch - 2.6 * swell + 1.4 * ring + 0.5 * pulse,
                        x=-4.0 * crouch + 4.0 * swell,
                        y=-8.0 * crouch + 2.0 * swell)
    elif CRYSTAL:
        seal_crystal_shell(f,
                           r=3.4 * crouch - 4.8 * swell + 1.6 * ring + 0.6 * pulse,
                           y=-8.0 * crouch + 1.0 * swell)
    f.P.add('tail', r=-5.5 * crouch + (15.0 if SLIME else 10.5) * swell + 3.2 * ring,
            y=15.0 * swell)

    tip(f, 'stalk_0',
        sway=24.0 * crouch - 32.0 * swell - 10.0 * pulse,
        pull=-18.0 * crouch + 38.0 * swell, bend=-16.0 * swell, curl=14.0 * swell,
        shorten=0.09 * crouch)
    tip(f, 'stalk_1',
        sway=(16.0 if ROCK else 22.0) * crouch + (20.0 if ROCK else 28.0) * swell + 6.0 * pulse,
        pull=(-8.0 if ROCK else -14.0) * crouch + 38.0 * swell,
        bend=(8.0 if ROCK else 12.0) * swell, curl=12.0 * swell,
        shorten=0.09 * crouch)
    if SLIME:
        for i in range(3):
            tip(f, f'drool_{i}',
                sway=22.0 * crouch - 20.0 * swell + 20.0 * pulse,
                pull=-16.0 * swell, wave=16.0 * swell, phase=TAU * t * 3.2 - i)
    belly(f, t, 0.62 * swell, 0.92)
    pedal(f, t, 0.44 * (crouch + swell), 1.35)
    blink(f, t, 0.20, 0.72)
    return finish(f)


def summon(t):
    """Organic crawl-in arrival driven by brisk rolling pedal wave & unfurl (root dx <= 36px)."""
    f = Frame()
    glide = 1.0 - ease(seg(t, 0.0, 1.24))
    unfurl = 1.0 - ease(seg(t, 0.14, 1.08))
    probe = bump(t, 0.55, 0.92, 1.38)
    settle = kick(t, 0.96, 2.8, 4.8) * (1.0 - ease(seg(t, 1.34, 1.70)))
    wave_env = 1.0 - ease(seg(t, 0.85, 1.48))

    f.P.add('root', x=(30.0 if ROCK else 36.0) * glide)
    f.P.add('body', sy=-0.032 * unfurl, sx=0.020 * unfurl)
    f.P.add('mantle', x=14.0 * unfurl, y=-10.0 * unfurl + 7.0 * probe)
    f.P.add('neck', x=42.0 * unfurl - 26.0 * probe, y=-12.0 * unfurl + 12.0 * probe)
    f.P.add('head', x=(72.0 if ROCK else 82.0) * unfurl - 46.0 * probe,
            y=-28.0 * unfurl + 26.0 * probe + 7.0 * settle,
            r=5.8 * unfurl - (2.0 if CRYSTAL else 4.6) * probe)
    if ROCK:
        seal_rock_shell(f, r=4.2 * unfurl + 2.4 * settle, x=-12.0 * unfurl, y=-10.0 * unfurl)
    elif CRYSTAL:
        f.P.add('shell', r=4.5 * unfurl + 2.6 * settle, x=-10.0 * unfurl, y=-8.0 * unfurl)
    f.P.add('tail', x=-30.0 * unfurl, r=8.0 * unfurl + 3.2 * settle)

    pedal(f, t, 1.38 * wave_env, 1.02, sharp=True)
    belly(f, t, (0.90 if SLIME else 0.58) * wave_env, 1.02)
    tip(f, 'stalk_0', sway=24.0 * unfurl - 30.0 * probe + 14.0 * settle,
        pull=-22.0 * unfurl + 20.0 * probe, shorten=0.16 * unfurl)
    tip(f, 'stalk_1', sway=(18.0 if ROCK else 26.0) * unfurl - (9.0 if ROCK else 18.0) * probe + 8.0 * settle,
        pull=(-8.0 if ROCK else -16.0) * unfurl + 18.0 * probe, shorten=0.16 * unfurl)
    if SLIME:
        for i in range(3):
            tip(f, f'drool_{i}',
                sway=34.0 * wave_env - 24.0 * probe + 22.0 * settle,
                pull=-12.0 * wave_env,
                wave=16.0 * wave_env, phase=TAU * t * 2.8 - i)
    blink(f, t, 1.05, 0.85)
    f.tint = (1.0, 1.0, 1.0, ease(seg(t, 0.0, 0.38)))
    return finish(f)


def revive(t):
    """Species-matched recovery waking directly from each snail's characteristic V3 die pose."""
    f = Frame()
    alpha = ease(seg(t, 0.0, 0.38))

    if CRYSTAL:
        # Cautious un-tuck from sealed crystal geode -> staggered stalk peek -> bright crystalline shiver!
        tuck = 1.0 - ease(seg(t, 0.18, 1.10))
        visor = 1.0 - ease(seg(t, 0.24, 1.14))
        peek1 = 1.0 - ease(seg(t, 0.36, 0.96))   # back stalk peeks out cautiously first
        peek0 = 1.0 - ease(seg(t, 0.54, 1.16))   # front stalk pops out next
        shiver = math.sin(TAU * 15.0 * t) * bump(t, 1.04, 1.18, 1.42)
        shake = kick(t, 1.06, 4.0, 5.8) * (1.0 - ease(seg(t, 1.38, 1.70)))

        f.P.add('root', x=9.0 * tuck + 2.5 * shiver)
        f.P.add('body', sy=-0.036 * tuck, sx=0.022 * tuck, y=-4.0 * tuck)
        f.P.add('mantle', x=-18.0 * tuck, y=-14.0 * tuck + 4.0 * shake)
        f.P.add('throat', sx=0.06 * tuck, sy=-0.10 * tuck)
        f.P.add('neck', x=86.0 * tuck, y=-24.0 * tuck, r=3.6 * tuck, sy=-0.085 * tuck)
        f.P.add('head', x=162.0 * tuck + 10.0 * shake + 3.0 * shiver,
                y=-48.0 * tuck + 6.0 * shake,
                r=10.2 * tuck - 1.6 * shake,
                sx=-0.075 * tuck, sy=-0.105 * tuck)
        seal_crystal_shell(f, r=11.2 * visor + 2.0 * shake + 1.0 * shiver,
                           x=-36.0 * visor,
                           y=-19.0 * visor - 6.0 * bump(t, 0.72, 0.96, 1.24))
        f.P.add('tail', x=-64.0 * tuck, y=11.0 * tuck, r=11.0 * tuck + 4.0 * shake)
        n_foot = len(FOOT)
        for i in range(n_foot):
            u = (i - (n_foot - 1) * 0.5) / ((n_foot - 1) * 0.5)
            f.P.add(f'foot_{i}', x=-18.0 * u * tuck)
        for i in range(len(RIBS)):
            f.P.add(f'rib_{i}', y=-5.5 * tuck, sx=-0.015 * tuck)

        tip(f, 'stalk_0',
            sway=24.0 * peek0 + 18.0 * shake - 10.0 * shiver,
            pull=-18.0 * peek0, bend=-9.5 * peek0, curl=-11.5 * peek0,
            shorten=0.195 * peek0)
        tip(f, 'stalk_1',
            sway=27.0 * peek1 + 10.0 * shake + 8.0 * shiver,
            pull=-13.0 * peek1, bend=9.0 * peek1, curl=-11.0 * peek1,
            shorten=0.195 * peek1)
        set_lid(f, 1, 0.94 * (1.0 - ease(seg(t, 0.44, 0.72))))
        set_lid(f, 0, 0.94 * (1.0 - ease(seg(t, 0.62, 0.90))))
        blink(f, t, 1.24, 0.85, asym=0.03)
        warm = ease(seg(t, 0.30, 1.15))
        rgb = lerp_rgb((0.76, 0.85, 0.94), (1.0, 1.0, 1.0), warm)
        f.tint = (rgb[0], rgb[1], rgb[2], alpha)

    elif ROCK:
        # Heavy weary boulder push-up from flat outward sprawl -> asynchronous turtle eyes blink open!
        slump = 1.0 - ease(seg(t, 0.24, 1.24))
        shell_up = 1.0 - ease(seg(t, 0.16, 1.14))
        heave_vib = math.sin(TAU * 7.0 * t) * bump(t, 0.26, 0.62, 0.96)
        settle = kick(t, 1.12, 2.8, 5.2) * (1.0 - ease(seg(t, 1.42, 1.70)))

        f.P.add('root', x=-4.0 * slump + 2.0 * heave_vib)
        f.P.add('body', sy=-0.038 * slump, sx=0.026 * slump, y=-5.0 * slump)
        f.P.add('mantle', x=-10.0 * slump, y=-16.0 * slump + 4.0 * settle)
        f.P.add('throat', sx=0.065 * slump, sy=-0.075 * slump)
        f.P.add('neck', x=-36.0 * slump, y=-30.0 * slump + 5.0 * settle,
                r=6.4 * slump, sy=-0.04 * slump, sx=0.03 * slump)
        f.P.add('head', x=-70.0 * slump + 10.0 * settle,
                y=-62.0 * slump + 8.0 * settle,
                r=14.5 * slump - 3.0 * settle, sy=-0.04 * slump)
        seal_rock_shell(f, r=12.0 * shell_up + 2.0 * settle + 0.55 * heave_vib,
                        x=-27.0 * shell_up, y=-30.0 * shell_up)
        f.P.add('tail', x=20.0 * slump, y=-11.0 * slump, r=-9.8 * slump + 3.0 * settle)
        n_foot = len(FOOT)
        for i in range(n_foot):
            u = (i - (n_foot - 1) * 0.5) / ((n_foot - 1) * 0.5)
            chin_glide = -48.0 * ((1.0 - i / (n_foot - 1)) ** 2.2)
            f.P.add(f'foot_{i}', x=(chin_glide + 14.0 * max(0.0, u)) * slump)
        for i in range(len(RIBS)):
            f.P.add(f'rib_{i}', y=-10.5 * slump, sx=0.025 * slump)

        tip(f, 'stalk_0', sway=-64.0 * slump + 16.0 * settle, pull=-34.0 * slump,
            bend=-24.0 * slump, curl=-30.0 * slump, shorten=0.06 * slump)
        tip(f, 'stalk_1', sway=-12.0 * slump + 6.0 * settle, pull=-9.5 * slump,
            bend=-6.0 * slump, curl=-9.5 * slump, shorten=0.05 * slump)
        # Asynchronous wake-up: back eye peeks open first, front eye follows groggily!
        set_lid(f, 1, 0.94 * (1.0 - ease(seg(t, 0.42, 0.84))))
        set_lid(f, 0, 0.94 * (1.0 - ease(seg(t, 0.68, 1.06))))
        blink(f, t, 1.28, 0.78, asym=0.05, dur_scale=1.25)
        warm = ease(seg(t, 0.28, 1.18))
        rgb = lerp_rgb((0.62, 0.60, 0.59), (1.0, 1.0, 1.0), warm)
        f.tint = (rgb[0], rgb[1], rgb[2], alpha)

    else:
        # Reverse tail-to-head peristaltic pump-up from melted puddle -> juicy wet head-shake!
        melt = 1.0 - ease(seg(t, 0.18, 1.14))
        spread = 1.0 - ease(seg(t, 0.12, 1.04))
        flop0 = 1.0 - ease(seg(t, 0.28, 1.18))
        flop1 = 1.0 - ease(seg(t, 0.22, 1.12))
        gulp = bump(t, 0.86, 1.04, 1.28)
        shake = kick(t, 0.98, 3.2, 4.8) * (1.0 - ease(seg(t, 1.38, 1.70)))

        f.P.add('root', x=-4.0 * melt)
        f.P.add('body', sy=-0.038 * melt, sx=0.032 * melt, y=-6.0 * melt)
        f.P.add('mantle', x=-6.0 * melt, y=-20.0 * melt + 6.0 * shake)
        f.P.add('throat', sx=0.09 * melt + 0.16 * gulp, sy=-0.08 * melt + 0.08 * gulp)
        f.P.add('neck', x=-28.0 * melt, y=-70.0 * melt + 10.0 * shake + 12.0 * gulp,
                r=10.5 * melt - 2.6 * gulp, sx=0.045 * melt, sy=-0.06 * melt)
        f.P.add('head', x=-58.0 * melt + 18.0 * shake, y=-150.0 * melt + 14.0 * shake + 20.0 * gulp,
                r=18.0 * melt - 4.8 * shake - 4.2 * gulp, sy=-0.05 * melt)
        f.P.add('tail', x=30.0 * melt, y=-26.0 * melt + 8.0 * shake, r=-17.5 * melt + 7.0 * shake)
        # Tail -> head reverse inflation wave!
        n_ribs = len(RIBS)
        for i in range(n_ribs):
            rev_i = n_ribs - 1 - i
            sub = 1.0 - ease(seg(t, 0.14 + rev_i * 0.07, 0.72 + rev_i * 0.07))
            f.P.add(f'rib_{i}', y=-20.0 * sub, sx=0.042 * sub, sy=-0.052 * sub)
        n_foot = len(FOOT)
        for i in range(n_foot):
            u = (i - (n_foot - 1) * 0.5) / ((n_foot - 1) * 0.5)
            front_ooze = -12.0 * ((1.0 - i / (n_foot - 1)) ** 2.0)
            f.P.add(f'foot_{i}', x=(24.0 * u + front_ooze) * spread, sx=0.024 * spread)

        tip(f, 'stalk_0', sway=-72.0 * flop0 + 28.0 * shake, pull=-38.0 * flop0 + 12.0 * gulp,
            bend=-46.0 * flop0, curl=-50.0 * flop0, shorten=0.05 * flop0)
        tip(f, 'stalk_1', sway=14.0 * flop1 + 56.0 * flop1 - 16.0 * shake, pull=-24.0 * flop1 + 10.0 * gulp,
            bend=52.0 * flop1, curl=-34.0 * flop1, shorten=0.05 * flop1)
        for i in range(3):
            tip(f, f'drool_{i}',
                sway=(-44.0 + i * 18.0) * melt + (38.0 + i * 6.0) * shake,
                pull=-(78.0 + i * 5.0) * melt - 14.0 * abs(shake),
                bend=(-22.0 + i * 8.0) * melt + 12.0 * shake,
                curl=-(66.0 + i * 6.0) * melt)
        warm = ease(seg(t, 0.28, 1.18))
        rgb = lerp_rgb((0.68, 0.72, 0.60), (1.0, 1.0, 1.0), warm)
        f.tint = (rgb[0], rgb[1], rgb[2], alpha)

    return finish(f)


FUNCS = {
    'idle_loop': idle,
    'attack': attack,
    'cast': cast,
    'hurt': hurt,
    'die': die,
    'power_up': power_up,
    'revive': revive,
    'summon': summon,
    'retreat': retreat,
    'crawl': crawl,
    'shell_break': partial(hurt, broken=True),
}
