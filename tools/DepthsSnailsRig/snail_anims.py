"""Species-distinct gastropod animations with grounded pedal waves, shell lag, and wet follow-through."""
import math
from functools import partial
from rigutil import Frame, TAU, clamp, key, bump, hold, kick, ease, seg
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

# Measured zero-fold curve envelopes (keep sclera cap and inner crook triangles un-inverted).
if CRYSTAL:
    CURVE_LIMITS = {
        'stalk_0': dict(sway=(-74, 24), bend=(-54, 40), pull=(-40, 76), curl=(-48, 70), wave=(-26, 60), shorten=(0.0, 0.20)),
        'stalk_1': dict(sway=(-34, 30), bend=(-8, 12), pull=(-18, 66), curl=(-22, 66), wave=(-38, 44), shorten=(0.0, 0.20)),
    }
elif ROCK:
    CURVE_LIMITS = {
        'stalk_0': dict(sway=(-70, 24), bend=(-48, 44), pull=(-36, 74), curl=(-42, 70), wave=(-22, 52), shorten=(0.0, 0.20)),
        'stalk_1': dict(sway=(-13, 24), bend=(-8, 11), pull=(-10, 64), curl=(-10, 64), wave=(-14, 18), shorten=(0.0, 0.20)),
    }
else:
    CURVE_LIMITS = {
        'stalk_0': dict(sway=(-76, 36), bend=(-62, 62), pull=(-40, 76), curl=(-54, 76), wave=(-56, 56), shorten=(0.0, 0.20)),
        'stalk_1': dict(sway=(2, 74), bend=(-30, 72), pull=(-26, 74), curl=(-36, 74), wave=(-44, 12), shorten=(0.0, 0.20)),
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


def finish(f):
    """Soft-bound curve tips and stalk shorten (keeping stalk_*_socket sy >= 0.80 and zero folds)."""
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
        lag = 0.038 + i * 0.052
        recoil = (kick(t, impact + lag, 2.75 + i * 0.42, 4.4) * fade) if impact is not None else 0.0
        # Back eye-stalk has tighter sclera/crook geometry across all three species.
        back_gain = (0.48 if ROCK else (0.62 if SLIME else 0.72)) if i == 1 else 1.0
        base_sway = (24 if ROCK else 40) * amp * back_gain
        tip(
            f, f'stalk_{i}',
            sway=base_sway * drive + 18 * amp * tuck * back_gain
                 - (42 if not ROCK else 28) * amp * spit * back_gain
                 + (30 + i * 6) * amp * recoil * back_gain,
            bend=(-1 if i else 1) * (10 * drive + 5 * tuck) * amp * back_gain
                 + (10 if i == 0 else -5) * amp * recoil * back_gain,
            pull=(-10 if (ROCK and i == 1) else -16) * amp * tuck
                 + 20 * amp * spit - (6 if (ROCK and i == 1) else 10) * amp * drive
                 + (10 + i * 4) * recoil * back_gain,
            curl=(-8 if i else 10) * amp * recoil * back_gain - 5 * tuck * back_gain,
            shorten=0.14 * max(0.0, tuck),
        )
    if SLIME:
        for i in range(3):
            lag = 0.048 + i * 0.046
            freq = 2.40 - i * 0.24
            recoil = (kick(t, impact + lag, freq, 3.0) * fade) if impact is not None else 0.0
            scale_i = 0.92 + i * 0.14
            # Negative pull stretches hanging drool DOWNWARD like wet slime (never compressing upward!).
            tip(
                f, f'drool_{i}',
                sway=(34 * drive - (54 + i * 12) * spit + (48 - i * 4) * recoil) * amp * scale_i,
                pull=(-(24 + i * 6) * spit - 14 * abs(drive) - 12 * abs(recoil)) * amp,
                bend=(14 * recoil - 14 * spit) * amp * scale_i,
                curl=(-14 * spit - 10 * abs(recoil)) * amp,
                wave=(16 * abs(recoil) + 14 * abs(spit)) * amp,
                phase=TAU * t * 2.4 - i * 0.85,
            )


def pedal(f, t, amount=1.0, period=1.6, sharp=False):
    """Direct monotaxic pedal wave traveling tail -> head with anchored front/rear tips."""
    if abs(amount) < 1e-5:
        return
    p0 = 0.19 if sharp else 0.15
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
        # Keep endpoints near y=0 so the snail sole always reads firmly planted on ground.
        taper = 0.14 + 0.86 * (math.sin(math.pi * i / (n_foot - 1)) ** 0.78)
        f.P.add(
            f'foot_{i}',
            x=11.5 * amount * push * taper,
            y=18.5 * amount * lift * taper,
            sx=0.018 * amount * push * taper,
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
            y=13.5 * amount * s,
            x=8.5 * amount * x_gain * c,
            sy=0.038 * amount * s,
            sx=-0.020 * amount * s,
        )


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
            cur_sy = f.P.get(f'stalk_{i}_lid', (0, 0, 0, 1, 1))[4]
            target_sy = max(0.07, 1.0 - 0.91 * b * amount)
            if target_sy < cur_sy:
                f.P[f'stalk_{i}_lid'] = (0, 0, 0, 1.0 + 0.03 * b * amount, target_sy)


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
        startle_ring = kick(t, 2.34, 4.1, 6.2) * (1.0 - ease(seg(t, 2.95, 3.45)))
        scan = hold(t, 3.30, 3.88, 4.32, 5.05)

        f.P.add('mantle', y=14.0 * breath + 6.0 * sniff - 9.0 * startle,
                sy=0.032 * breath - 0.024 * startle, sx=-0.017 * breath + 0.015 * startle)
        f.P.add('throat', sx=0.045 * breath + 0.050 * sniff_bob - 0.028 * startle,
                sy=0.030 * breath + 0.035 * sniff_bob)
        # Keep crystal head.r >= -2.6 deg to preserve clean mantle crease behind stalk_1_0;
        # express inquisitive lift generously through head+neck translation & bold stalk sweeps!
        f.P.add('neck', x=-34.0 * sniff + 22.0 * startle - 20.0 * scan,
                y=20.0 * sniff - 10.0 * startle + 16.0 * scan + 5.0 * breath,
                r=-1.1 * sniff + 2.4 * startle - 0.9 * scan,
                sy=-0.024 * startle + 0.020 * sniff)
        f.P.add('head', x=-70.0 * sniff - 12.0 * sniff_bob + 48.0 * startle - 38.0 * scan,
                y=42.0 * sniff + 14.0 * sniff_bob - 24.0 * startle + 34.0 * scan + 7.0 * breath_lag,
                r=-2.0 * sniff - 0.6 * sniff_bob + 5.6 * startle - 1.6 * scan)
        # Jewel shell rocks with crisp phase lag behind mantle (+ shimmer after startle).
        f.P.add('shell',
                r=2.5 * osc(t, 5.6, 0.75) + 0.9 * breath_lag - 1.3 * sniff + 1.9 * startle + 0.85 * startle_ring,
                x=6.0 * sniff - 7.0 * startle,
                y=5.0 * breath_lag - 5.0 * startle)
        f.P.add('tail', r=5.2 * osc(t, 5.6, 1.55) + 2.4 * osc(t, 2.8, 1.05) + 3.6 * startle,
                y=10.0 * osc(t, 5.6, 1.2) + 5.0 * sniff)

        # Nimble sweeping asynchronous eye-stalks scanning around!
        scan_sweep = osc(t, 5.6, 0.55)
        tip(
            f, 'stalk_0',
            sway=20.0 * osc(t, 5.6, 0.65) - 10.0 * osc(t, 2.8, 0.4)
                 - 44.0 * sniff + 18.0 * startle - 12.0 * startle_ring - 32.0 * scan,
            bend=-18.0 * sniff - 4.0 * scan_sweep + 8.0 * startle_ring,
            pull=24.0 * sniff + 10.0 * sniff_bob - 12.0 * startle + 10.0 * scan,
            curl=8.0 * sniff_bob - 6.0 * startle + 6.0 * osc(t, 2.8, 0.0),
            wave=6.0 * scan, phase=TAU * t / 1.4,
            shorten=0.09 * startle,
        )
        tip(
            f, 'stalk_1',
            sway=18.0 * osc(t, 5.6, 1.85) + 8.0 * osc(t, 2.8, 1.3)
                 - 22.0 * sniff + 26.0 * startle + 10.0 * startle_ring + 28.0 * scan,
            bend=11.0 * sniff + 5.0 * scan_sweep + 6.0 * startle_ring,
            pull=32.0 * sniff + 10.0 * sniff_bob - 12.0 * startle + 24.0 * scan,
            curl=10.0 * sniff_bob - 6.0 * startle + 6.0 * osc(t, 2.8, 1.2),
            shorten=0.09 * startle,
        )
        belly(f, t, 0.30, 2.8)
        pedal(f, t, 0.34, 2.8)
        blink(f, t, 2.22, 1.0, asym=0.025)
        blink(f, t, 4.52, 0.95, asym=0.045)
        blink(f, t, 4.90, 0.62, asym=0.03, dur_scale=0.82)

    elif SLIME:
        # Goofy, oozy, wet, drooling gastropod: lush belly wave, big throat gulp-sigh, sweeping search, wet drool!
        gulp_up = bump(t, 0.42, 1.00, 1.48)
        gulp_dn = bump(t, 1.12, 1.54, 2.20)
        search = hold(t, 2.35, 3.05, 3.68, 4.92)
        search_nod = osc(t, 2.8, 0.35) * search
        gulp_swing = kick(t, 1.18, 2.05, 2.55) * (1.0 - ease(seg(t, 2.4, 3.2)))

        f.P.add('mantle', y=17.5 * breath + 6.0 * gulp_up - 9.0 * gulp_dn,
                sy=0.042 * breath + 0.022 * gulp_up - 0.026 * gulp_dn,
                sx=-0.025 * breath + 0.019 * gulp_dn)
        f.P.add('throat',
                sx=0.058 * breath + 0.18 * gulp_up - 0.07 * gulp_dn,
                sy=0.036 * breath + 0.10 * gulp_up - 0.048 * gulp_dn)
        # Positive rotation (+r) leans upright neck FORWARD/LEFT; negative (-r) rears BACK/UP.
        f.P.add('neck',
                x=18.0 * gulp_up - 16.0 * gulp_dn - 38.0 * search + 16.0 * slow,
                y=18.0 * gulp_up - 16.0 * gulp_dn + 24.0 * search + 11.0 * breath,
                r=-3.4 * gulp_up + 2.8 * gulp_dn + 3.8 * search - 2.2 * osc(t, 5.6, 0.8),
                sx=0.08 * gulp_up - 0.025 * gulp_dn,
                sy=0.028 * search - 0.026 * gulp_dn)
        f.P.add('head',
                x=22.0 * gulp_up - 28.0 * gulp_dn - 64.0 * search + 18.0 * osc(t, 5.6, 0.4),
                y=36.0 * gulp_up - 28.0 * gulp_dn + 38.0 * search + 15.0 * breath_lag + 12.0 * search_nod,
                r=-6.8 * gulp_up + 5.8 * gulp_dn - 7.4 * search + 3.2 * osc(t, 5.6, 0.7))
        f.P.add('tail',
                r=10.5 * osc(t, 5.6, 1.15) + 4.5 * osc(t, 2.8, 0.65) - 4.5 * gulp_up + 5.5 * gulp_dn,
                y=17.0 * osc(t, 2.8, 0.75) + 7.0 * search)

        belly(f, t, 0.86, 2.8)
        pedal(f, t, 0.38, 2.8)

        # Expressive wiggly antennae (stalk_0 tall front wand, stalk_1 looping back crook swaying outward!).
        tip(
            f, 'stalk_0',
            sway=46.0 * osc(t, 5.6, 0.75) + 16.0 * osc(t, 2.8, 0.25) + 24.0 * gulp_up - 42.0 * search,
            bend=18.0 * osc(t, 2.8, 0.55) - 12.0 * search,
            pull=22.0 * osc(t, 5.6, 0.4) + 18.0 * gulp_up - 16.0 * gulp_dn + 18.0 * search,
            curl=14.0 * osc(t, 2.8, 1.1) + 10.0 * gulp_swing,
            wave=14.0,
            phase=TAU * t / 2.8,
        )
        # Keep stalk_1 sway biased slightly outward (+24) so inner crook stays wide & smooth!
        tip(
            f, 'stalk_1',
            sway=24.0 + 16.0 * osc(t, 5.6, 1.45) + 6.0 * osc(t, 2.8, 1.0) + 18.0 * gulp_up - 6.0 * search,
            bend=10.0 * osc(t, 2.8, 1.4),
            pull=18.0 * osc(t, 5.6, 1.05) + 16.0 * gulp_up - 10.0 * gulp_dn + 12.0 * search,
            curl=14.0 * osc(t, 2.8, 0.85) - 8.0 * gulp_dn,
            wave=-4.0,
            phase=TAU * t / 2.8 - 1.2,
        )
        # Wet, independently swinging drool strands biased slightly forward (-x) so all 3 stay visible in front of body!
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
        # Rock Snail: heavy, grumpy, armored boulder ram — deep labored heave, stern glare, heavy settle!
        heave = hold(t, 0.78, 1.52, 2.15, 2.95)
        rumble = math.sin(TAU * t * 3.5) * bump(t, 1.30, 1.85, 2.35)
        glare = bump(t, 1.45, 2.05, 2.75)
        settle = hold(t, 3.05, 3.68, 4.12, 4.98)

        f.P.add('body', sy=-0.048 * heave + 0.016 * settle, sx=0.025 * heave, y=-5.5 * heave)
        f.P.add('mantle', y=11.0 * breath - 15.0 * heave + 7.5 * settle + 2.5 * rumble,
                sy=0.028 * breath - 0.020 * heave)
        f.P.add('throat', sx=0.044 * breath + 0.060 * heave, sy=0.024 * breath - 0.022 * heave)
        f.P.add('neck', x=-20.0 * heave + 12.0 * settle,
                y=-12.0 * heave + 13.0 * glare - 7.0 * settle + 3.5 * breath,
                r=1.8 * heave - 2.2 * glare, sy=-0.034 * heave)
        f.P.add('head', x=-42.0 * heave + 24.0 * settle + 3.0 * rumble,
                y=-20.0 * heave + 30.0 * glare - 20.0 * settle + 5.0 * breath_lag,
                r=4.8 * heave - 6.8 * glare + 3.2 * settle)
        # Unmistakable heavy boulder shell rocking lag (~±3.2 deg!).
        f.P.add('shell',
                r=2.5 * osc(t, 5.6, 0.95) + 0.85 * breath_lag - 1.8 * heave + 2.4 * settle + 0.6 * rumble,
                x=8.0 * heave - 8.0 * settle,
                y=-11.0 * heave + 5.5 * settle + 4.0 * breath_lag)
        f.P.add('tail', r=3.2 * osc(t, 5.6, 1.45) - 2.6 * heave + 1.8 * settle,
                y=6.5 * osc(t, 5.6, 1.2) - 4.0 * heave)

        tip(
            f, 'stalk_0',
            sway=26.0 * osc(t, 5.6, 1.05) - 26.0 * heave + 16.0 * settle + 5.0 * rumble,
            bend=-10.0 * osc(t, 5.6, 0.6) - 9.0 * heave,
            pull=-14.0 * heave + 20.0 * glare - 10.0 * settle,
            curl=-6.0 * heave + 8.0 * glare,
            shorten=0.06 * heave,
        )
        # Back stalk_1 has compact sclera margin: sway cleanly inside [-12, +26], pull >= -10!
        tip(
            f, 'stalk_1',
            sway=5.0 + 13.0 * osc(t, 5.6, 2.0) - 9.0 * heave + 10.0 * settle + 2.5 * rumble,
            bend=6.0 * osc(t, 5.6, 0.6) + 4.0 * heave,
            pull=6.0 - 9.0 * heave + 18.0 * glare - 6.0 * settle,
            curl=4.0 - 6.0 * heave + 8.0 * glare,
            shorten=0.05 * heave,
        )
        belly(f, t, 0.24, 2.8)
        pedal(f, t, 0.28, 2.8)
        blink(f, t, 2.62, 1.0, asym=0.05, dur_scale=1.35)
        blink(f, t, 4.62, 0.58, asym=0.04, dur_scale=1.2)

    return finish(f)


def attack(t):
    f = Frame()
    contact = 0.62 if ROCK else 0.48

    if ROCK:
        # Heavy locomotive wind-up -> thunderous battering-ram slam hitting 0.62s!
        wind = hold(t, 0.0, 0.34, 0.47, 0.56)
        rumble = math.sin(TAU * t * 9.0) * bump(t, 0.24, 0.39, 0.49)
        hit = lunge(t, 0.46, 0.62, 0.74, 1.44, hold_val=0.95)
        shell_hit = lunge(t, 0.51, 0.69, 0.81, 1.48, hold_val=0.92)
        spring = kick(t, 0.66, 2.9, 4.6) * (1.0 - ease(seg(t, 1.18, 1.50)))

        f.P.add('root', x=60.0 * wind - 192.0 * hit + 4.0 * rumble)
        f.P.add('body', sy=-0.095 * wind + 0.032 * hit - 0.018 * abs(spring),
                sx=0.052 * wind - 0.020 * hit, y=-8.0 * wind)
        f.P.add('mantle', y=-14.0 * wind + 8.0 * hit - 8.0 * shell_hit + 3.0 * rumble)
        f.P.add('throat', sx=0.075 * wind - 0.04 * hit, sy=-0.04 * wind)
        f.P.add('neck', x=32.0 * wind - 42.0 * hit, y=12.0 * wind - 16.0 * hit,
                r=-3.4 * wind + 4.5 * hit, sy=-0.055 * wind)
        f.P.add('head', x=56.0 * wind - 84.0 * hit + 4.0 * rumble,
                y=36.0 * wind - 38.0 * hit,
                r=-7.2 * wind + 9.0 * hit)
        # Wind cocks boulder back snugly (seated low so visor rim never gaps off neck); slam pitches hard forward (+r)!
        f.P.add('shell',
                x=6.0 * wind + 24.0 * (hit - shell_hit) - 12.0 * shell_hit,
                r=-4.8 * wind + 11.4 * shell_hit + 3.4 * spring + 0.7 * rumble,
                y=-10.0 * wind - 18.0 * shell_hit + 4.0 * spring)
        f.P.add('tail', x=16.0 * wind - 28.0 * shell_hit,
                y=8.0 * wind - 6.0 * hit, r=6.0 * wind - 9.5 * hit + 4.0 * spring)

        pedal(f, t, 0.55 * (wind + hit), 1.5, sharp=True)
        belly(f, t, 0.42 * hit, 1.5)
        feelers(f, t, drive=0.95 * shell_hit, tuck=0.80 * wind, spit=0.55 * hit, impact=contact, amp=1.15)
        blink(f, t, contact - 0.04, 0.92, dur_scale=1.15)

    elif CRYSTAL:
        # Coiled low crystalline draw-back -> snappy darting headbutt/shell-jab hitting 0.48s!
        wind = hold(t, 0.0, 0.25, 0.35, 0.43)
        hit = lunge(t, 0.34, 0.48, 0.57, 1.36, hold_val=0.93)
        shell_hit = lunge(t, 0.39, 0.54, 0.64, 1.44, hold_val=0.90)
        spring = kick(t, 0.53, 3.8, 4.9) * (1.0 - ease(seg(t, 1.14, 1.50)))

        f.P.add('root', x=48.0 * wind - 158.0 * hit)
        f.P.add('body', sy=-0.075 * wind + 0.044 * hit, sx=0.042 * wind - 0.024 * hit)
        f.P.add('mantle', y=-10.0 * wind + 14.0 * hit - 6.0 * shell_hit)
        f.P.add('throat', sx=0.060 * wind - 0.052 * hit, sy=-0.052 * hit)
        f.P.add('neck', x=34.0 * wind - 52.0 * hit, y=-15.0 * wind + 20.0 * hit,
                r=3.4 * wind - 1.2 * hit, sy=-0.045 * wind + 0.030 * hit)
        # Keep hit head.r at -2.2 deg (safe >= -4 deg!) while darting HUGE forward-up (-108, +42)!
        f.P.add('head', x=68.0 * wind - 108.0 * hit, y=-32.0 * wind + 42.0 * hit,
                r=7.8 * wind - 2.2 * hit)
        f.P.add('shell',
                x=14.0 * wind + 26.0 * (hit - shell_hit) - 10.0 * shell_hit,
                r=-6.0 * wind + 8.4 * shell_hit + 3.0 * spring,
                y=-10.0 * wind - 8.0 * shell_hit + 3.0 * spring)
        f.P.add('tail', x=14.0 * wind - 28.0 * shell_hit,
                r=8.0 * wind - 11.0 * shell_hit + 5.5 * spring, y=8.0 * wind)

        pedal(f, t, 0.58 * (wind + hit), 1.5, sharp=True)
        belly(f, t, 0.45 * hit, 1.5)
        feelers(f, t, drive=1.05 * shell_hit, tuck=0.72 * wind, spit=0.80 * hit, impact=contact, amp=1.2)
        blink(f, t, contact - 0.02, 0.85)

    else:
        # Slime Snail: bloated throat-gather rearing HIGH-BACK -> juicy sloppy head-slap hitting 0.48s!
        wind = hold(t, 0.0, 0.25, 0.35, 0.43)
        hit = lunge(t, 0.34, 0.48, 0.58, 1.38, hold_val=0.91)
        follow = lunge(t, 0.40, 0.56, 0.66, 1.45, hold_val=0.88)
        spring = kick(t, 0.54, 2.8, 4.0) * (1.0 - ease(seg(t, 1.15, 1.50)))

        f.P.add('root', x=38.0 * wind - 112.0 * hit)
        f.P.add('body', sy=-0.052 * wind + 0.032 * hit, sx=0.030 * wind - 0.022 * hit)
        f.P.add('mantle', y=-8.0 * wind + 14.0 * hit + 6.0 * spring)
        f.P.add('throat', sx=0.21 * wind - 0.08 * hit, sy=0.11 * wind - 0.07 * hit)
        # Aligned right-handed sign: -r rears upright neck back/up, +r whips neck forward/down!
        f.P.add('neck', x=44.0 * wind - 54.0 * hit, y=32.0 * wind - 28.0 * hit,
                r=-6.2 * wind + 8.5 * hit - 2.5 * spring,
                sx=0.085 * wind - 0.03 * hit, sy=0.04 * wind - 0.065 * hit)
        f.P.add('head', x=78.0 * wind - 122.0 * hit + 14.0 * spring,
                y=68.0 * wind - 64.0 * hit + 12.0 * spring,
                r=-10.5 * wind + 13.5 * hit - 3.8 * spring)
        f.P.add('tail', r=-10.0 * wind + 16.0 * follow + 8.5 * spring,
                y=-6.0 * wind + 24.0 * follow + 8.0 * spring)

        pedal(f, t, 0.58 * (wind + hit), 1.5)
        belly(f, t, 0.76 * (0.4 * wind + hit), 1.35)
        feelers(f, t, drive=0.95 * follow, tuck=0.45 * wind, spit=0.88 * hit, impact=contact, amp=1.18)
        # Wet dripping whip: slight visible lag on wind (stays clear of neck!), then slung FAR forward on slap!
        for i in range(3):
            whip = lunge(t, 0.35 + i * 0.018, 0.52 + i * 0.032, 0.66 + i * 0.03, 1.28 + i * 0.04)
            pend = kick(t, 0.56 + i * 0.042, 2.35 - i * 0.22, 2.7) * (1.0 - ease(seg(t, 1.24, 1.50)))
            tip(
                f, f'drool_{i}',
                sway=(18 + i * 5) * wind - (72 + i * 14) * whip + (32 + i * 6) * pend,
                pull=-22.0 * wind - (36 + i * 8) * whip - 16.0 * abs(pend),
                bend=8.0 * wind - 26.0 * whip + 14.0 * pend,
                curl=-14.0 * wind - 22.0 * whip - 14.0 * abs(pend),
                wave=24.0 * whip + 14.0 * abs(pend),
                phase=TAU * t * 3.1 - i * 0.95,
            )

    return finish(f)


def cast(t):
    f = Frame()
    inhale = hold(t, 0.0, 0.30, 0.44, 0.57)
    jet = lunge(t, 0.44, 0.58, 0.68, 1.18, hold_val=0.92)
    settle = kick(t, 0.66, 3.6 if CRYSTAL else 2.6, 4.2) * (1.0 - ease(seg(t, 1.18, 1.50)))

    if SLIME:
        # Huge juicy throat inflation -> wild forward goop heave slinging drool strands!
        f.P.add('root', x=26.0 * inhale - 48.0 * jet)
        f.P.add('body', sy=-0.048 * inhale + 0.032 * jet, sx=0.032 * inhale)
        f.P.add('mantle', y=-12.0 * inhale + 18.0 * jet + 6.0 * settle)
        f.P.add('throat', sx=0.25 * inhale - 0.10 * jet, sy=0.13 * inhale - 0.08 * jet)
        f.P.add('neck', x=38.0 * inhale - 52.0 * jet, y=28.0 * inhale - 20.0 * jet,
                r=-5.5 * inhale + 7.5 * jet, sx=0.095 * inhale - 0.03 * jet, sy=0.055 * inhale - 0.065 * jet)
        f.P.add('head', x=68.0 * inhale - 118.0 * jet + 14.0 * settle,
                y=64.0 * inhale - 50.0 * jet + 10.0 * settle,
                r=-10.0 * inhale + 12.0 * jet - 3.5 * settle)
        f.P.add('tail', r=-11.5 * inhale + 16.0 * jet + 8.0 * settle, y=14.0 * inhale + 12.0 * jet)
        belly(f, t, 0.84 * (inhale + jet), 1.35)
        feelers(f, t, drive=0.65 * settle, tuck=0.38 * inhale, spit=1.18 * jet, impact=0.58, amp=1.15)
        for i in range(3):
            sling = lunge(t, 0.43 + i * 0.018, 0.60 + i * 0.035, 0.74 + i * 0.03, 1.30 + i * 0.04)
            pend = kick(t, 0.64 + i * 0.042, 2.4 - i * 0.2, 2.6) * (1.0 - ease(seg(t, 1.24, 1.50)))
            tip(
                f, f'drool_{i}',
                sway=(16 + i * 5) * inhale - (78 + i * 14) * sling + (36 + i * 6) * pend,
                pull=-20.0 * inhale - (38 + i * 8) * sling - 14.0 * abs(pend),
                bend=8.0 * inhale - 26.0 * sling + 14.0 * pend,
                curl=-12.0 * inhale - 24.0 * sling - 14.0 * abs(pend),
                wave=28.0 * sling + 14.0 * abs(pend),
                phase=TAU * t * 3.4 - i * 0.95,
            )
    elif CRYSTAL:
        # Sharp upward crystalline glint projection with high-frequency sparkle spring.
        f.P.add('root', x=20.0 * inhale - 40.0 * jet)
        f.P.add('mantle', y=-10.0 * inhale + 18.0 * jet)
        f.P.add('throat', sx=0.18 * inhale - 0.07 * jet, sy=0.095 * inhale - 0.06 * jet)
        f.P.add('neck', x=26.0 * inhale - 44.0 * jet, y=-6.0 * inhale + 26.0 * jet,
                r=2.8 * inhale - 1.2 * jet, sy=0.04 * inhale - 0.05 * jet)
        # Keep crystal head.r >= -2.4 deg while raising head boldly (+50 px)!
        f.P.add('head', x=52.0 * inhale - 94.0 * jet + 10.0 * settle,
                y=16.0 * inhale + 50.0 * jet,
                r=4.2 * inhale - 2.3 * jet + 1.8 * settle)
        f.P.add('shell', r=-5.0 * inhale + 6.4 * jet + 2.5 * settle, y=-6.0 * inhale + 6.0 * jet)
        f.P.add('tail', r=-8.0 * inhale + 11.5 * jet + 5.0 * settle, y=8.0 * inhale)
        belly(f, t, 0.45 * (inhale + jet), 1.4)
        feelers(f, t, drive=0.6 * settle, tuck=0.45 * inhale, spit=1.05 * jet, impact=0.58, amp=1.15)
        blink(f, t, 0.56, 0.78)
    else:
        # Rock Snail: heavy gravelly belch heave with deep boulder recoil.
        f.P.add('root', x=22.0 * inhale - 42.0 * jet)
        f.P.add('body', sy=-0.065 * inhale + 0.025 * jet, sx=0.035 * inhale)
        f.P.add('mantle', y=-12.0 * inhale + 10.0 * jet)
        f.P.add('throat', sx=0.18 * inhale - 0.08 * jet, sy=0.09 * inhale - 0.06 * jet)
        f.P.add('neck', x=24.0 * inhale - 40.0 * jet, y=10.0 * inhale - 12.0 * jet, sy=0.04 * inhale - 0.06 * jet)
        f.P.add('head', x=48.0 * inhale - 82.0 * jet + 10.0 * settle,
                y=34.0 * inhale - 28.0 * jet,
                r=-6.2 * inhale + 8.2 * jet)
        f.P.add('shell', r=-4.8 * inhale + 6.8 * jet + 2.4 * settle, y=-6.0 * inhale - 10.0 * jet)
        f.P.add('tail', r=-6.5 * inhale + 9.5 * jet + 3.5 * settle, y=6.0 * inhale)
        belly(f, t, 0.42 * (inhale + jet), 1.5)
        feelers(f, t, drive=0.65 * settle, tuck=0.55 * inhale, spit=0.95 * jet, impact=0.58, amp=1.1)
        blink(f, t, 0.55, 0.85, dur_scale=1.15)

    pedal(f, t, 0.35 * (inhale + jet), 1.5)
    return finish(f)


def retreat(t):
    """Genuine turtle-style tuck deep toward shell; shell pitches FORWARD-DOWN (+r) as shield!"""
    f = Frame()
    eyes = hold(t, 0.0, 0.20, 0.82, 1.38)
    head_in = hold(t, 0.06, 0.42, 0.74, 1.40)
    torso = hold(t, 0.14, 0.50, 0.78, 1.46)
    peek = bump(t, 0.86, 1.09, 1.42)
    clunk = kick(t, 0.55, 2.9, 5.2) * (1.0 - ease(seg(t, 1.15, 1.50)))

    if SLIME:
        # Shell-less slug curls into a compact, thick defensive gelatinous mound.
        f.P.add('body', sy=-0.095 * torso, sx=0.06 * torso, y=-8.0 * torso)
        f.P.add('mantle', x=-14.0 * torso, y=-16.0 * torso)
        f.P.add('throat', sx=0.10 * torso, sy=-0.10 * head_in)
        f.P.add('neck', x=78.0 * torso - 16.0 * peek, y=-52.0 * torso + 12.0 * peek,
                r=7.0 * torso, sy=-0.09 * torso, sx=0.05 * torso)
        f.P.add('head', x=152.0 * head_in - 32.0 * peek, y=-104.0 * head_in + 24.0 * peek,
                r=12.5 * head_in - 3.5 * peek, sx=-0.06 * head_in, sy=-0.10 * head_in)
        f.P.add('tail', x=-44.0 * torso, y=14.0 * torso, r=10.5 * torso)
        for i in range(3):
            tip(f, f'drool_{i}',
                sway=(34 + i * 7) * head_in - 18 * peek + 16 * clunk,
                pull=-8.0 * head_in, bend=10 * head_in, curl=-6 * abs(clunk))
    elif ROCK:
        f.P.add('root', x=18.0 * torso)
        f.P.add('body', sy=-0.065 * torso, sx=0.035 * torso, y=-6.0 * torso)
        f.P.add('mantle', x=-12.0 * torso, y=-12.0 * torso)
        f.P.add('throat', sx=0.065 * torso, sy=-0.10 * head_in)
        f.P.add('neck', x=52.0 * torso - 10.0 * peek, y=-18.0 * torso + 6.0 * peek, sy=-0.08 * torso)
        f.P.add('head', x=92.0 * head_in - 26.0 * peek, y=-38.0 * head_in + 16.0 * peek,
                r=7.5 * head_in - 2.5 * peek, sx=-0.07 * head_in, sy=-0.10 * head_in)
        # +r pitches armored rock brow FORWARD-DOWN shielding tucked head!
        f.P.add('shell', x=-30.0 * torso, r=9.2 * torso + 2.4 * clunk, y=-18.0 * torso + 3.0 * clunk)
        f.P.add('tail', x=-34.0 * torso, y=6.0 * torso, r=6.2 * torso)
    else:
        f.P.add('root', x=18.0 * torso)
        f.P.add('body', sy=-0.065 * torso, sx=0.035 * torso, y=-6.0 * torso)
        f.P.add('mantle', x=-12.0 * torso, y=-12.0 * torso)
        f.P.add('throat', sx=0.065 * torso, sy=-0.10 * head_in)
        f.P.add('neck', x=64.0 * torso - 12.0 * peek, y=-20.0 * torso + 8.0 * peek, sy=-0.08 * torso)
        f.P.add('head', x=118.0 * head_in - 32.0 * peek, y=-42.0 * head_in + 18.0 * peek,
                r=8.0 * head_in - 2.0 * peek, sx=-0.07 * head_in, sy=-0.10 * head_in)
        # +r pitches crystal shell FORWARD-DOWN over the tucked face!
        f.P.add('shell', x=-28.0 * torso, r=7.4 * torso + 2.5 * clunk, y=-14.0 * torso + 3.0 * clunk)
        f.P.add('tail', x=-38.0 * torso, y=8.0 * torso, r=7.0 * torso)

    tip(f, 'stalk_0',
        sway=(26.0 if CRYSTAL else (18.0 if ROCK else 30.0)) * eyes - 22.0 * peek + 8.0 * clunk,
        pull=(-16.0 if not SLIME else -20.0) * eyes + 12.0 * peek,
        bend=-8.0 * eyes, curl=-9.0 * eyes, shorten=0.20 * eyes)
    tip(f, 'stalk_1',
        sway=(20.0 if ROCK else (24.0 if CRYSTAL else 32.0)) * eyes - (8.0 if ROCK else 14.0) * peek + 6.0 * clunk,
        pull=(-8.0 if ROCK else (-12.0 if CRYSTAL else -18.0)) * eyes + 10.0 * peek,
        bend=(6.0 if ROCK else 9.0) * eyes, curl=(-6.0 if ROCK else (-9.0 if CRYSTAL else -12.0)) * eyes,
        shorten=0.20 * eyes)
    if not SLIME:
        lid_shut = clamp(0.89 * eyes - 0.40 * peek, 0.0, 0.90)
        for i in range(2):
            f.P.add(f'stalk_{i}_lid', sy=-lid_shut, sx=0.03 * lid_shut)

    return finish(f)


def crawl(t):
    """4-beat gastropod stride: tail gather -> head reach -> tall rolling pedal wave -> heavy shell step@0.62!"""
    f = Frame()
    gather = bump(t, 0.0, 0.30, 0.72)
    reach = hold(t, 0.06, 0.36, 0.62, 1.24)
    pull = stroke(t, 0.36, 0.66, 0.88, 1.56, hold_val=0.90)
    shell_step = stroke(t, 0.44, 0.74, 0.98, 1.58, hold_val=0.90)
    step_thud = kick(t, 0.62, 2.8 if ROCK else 3.3, 4.8) * (1.0 - ease(seg(t, 1.24, 1.60)))
    env = hold(t, 0.0, 0.20, 1.24, 1.60)

    # Subtle forward shift synced with stride, returning cleanly to 0 at end of clip.
    stride_x = -36.0 if ROCK else (-30.0 if CRYSTAL else -26.0)
    f.P.add('root', x=stride_x * stroke(t, 0.28, 0.68, 0.92, 1.56))
    f.P.add('body', sy=0.035 * gather - 0.035 * pull, sx=-0.02 * gather + 0.02 * pull)
    f.P.add('tail', x=-44.0 * gather - 28.0 * shell_step,
            y=14.0 * gather + 8.0 * shell_step,
            r=(9.5 if SLIME else 6.8) * gather + 3.5 * shell_step)
    f.P.add('mantle', x=18.0 * reach - 34.0 * shell_step,
            y=12.0 * gather - 10.0 * pull + 3.0 * step_thud)
    f.P.add('neck', x=-48.0 * reach + 18.0 * pull,
            y=(18.0 if SLIME else 12.0) * reach - 6.0 * pull,
            r=(2.8 if SLIME else -1.2) * reach + 1.8 * pull)
    f.P.add('head', x=(-82.0 if ROCK else -94.0) * reach + 22.0 * pull,
            y=(30.0 if SLIME else 24.0) * reach - 10.0 * pull,
            r=(-5.8 if SLIME else (-4.2 if ROCK else -2.0)) * reach + 2.4 * pull)
    f.P.add('throat', sx=0.06 * pull - 0.03 * reach, sy=-0.03 * reach + 0.04 * pull)

    if not SLIME:
        s_rot = 8.0 if ROCK else 6.2
        f.P.add('shell',
                x=(10.0 if ROCK else 22.0) * reach - 32.0 * shell_step,
                r=(-2.4 if ROCK else -4.2) * reach + s_rot * shell_step + 2.0 * step_thud,
                y=(-6.0 if ROCK else 5.0) * reach - (15.0 if ROCK else 10.0) * shell_step + 3.0 * step_thud)

    pedal(f, t, (1.35 if ROCK else 1.48) * env, 1.32, sharp=True)
    belly(f, t, (0.94 if SLIME else 0.70) * env, 1.32)
    feelers(f, t, drive=0.62 * pull, spit=0.35 * reach, impact=0.62, amp=1.05, fade_t=(1.2, 1.6))
    tip(f, 'stalk_0', sway=-34.0 * reach + 14.0 * gather, pull=18.0 * reach)
    tip(f, 'stalk_1', sway=(-10.0 if ROCK else -16.0) * reach + 12.0 * gather, pull=16.0 * reach)
    if SLIME:
        for i in range(3):
            tip(f, f'drool_{i}',
                sway=26.0 * reach - 34.0 * pull + 24.0 * step_thud,
                pull=-10.0 * reach - 8.0 * pull,
                wave=14.0 * env, phase=TAU * t * 2.6 - i * 0.9)

    return finish(f)


def hurt(t, broken=False):
    f = Frame()
    dur = 1.0 if broken else 0.7
    if broken:
        # Violent startled shockwave flinch peaking right on crack@0.12s, trembling bare & looking back!
        shock = key(t, (0, 0), (0.05, 0.55), (0.12, 1.0), (0.24, 0.78), (0.56, -0.14), (1.0, 0))
        shiver = math.sin(TAU * t * 14.0) * bump(t, 0.12, 0.30, 0.68)
        look = bump(t, 0.42, 0.68, 0.98)
        wobble = kick(t, 0.12, 4.2, 5.4) * (1.0 - ease(seg(t, 0.72, 1.0)))

        f.P.add('root', x=(48.0 if ROCK else 60.0) * shock + 5.0 * shiver)
        f.P.add('body', sy=-0.095 * max(0.0, shock) + 0.03 * look, sx=0.055 * max(0.0, shock))
        f.P.add('mantle', y=-18.0 * max(0.0, shock) + 4.0 * shiver)
        f.P.add('throat', sx=0.09 * shock, sy=-0.08 * max(0.0, shock))
        f.P.add('neck', x=28.0 * shock - 14.0 * look, y=-12.0 * shock + 16.0 * look,
                r=(4.0 if not CRYSTAL else 3.5) * shock - (1.0 if CRYSTAL else 3.5) * look,
                sy=-0.065 * max(0.0, shock))
        f.P.add('head', x=(56.0 if ROCK else 64.0) * shock - 26.0 * look + 6.0 * shiver,
                y=-26.0 * shock + 38.0 * look + 4.0 * shiver,
                r=(5.2 if CRYSTAL else -7.5) * shock - (2.0 if CRYSTAL else 7.0) * look)
        f.P.add('shell', r=-8.0 * shock + 3.2 * wobble, x=-18.0 * shock, y=10.0 * shock)
        f.P.add('tail', r=11.0 * shock + 5.0 * wobble, y=10.0 * max(0.0, shock))
        belly(f, t, 0.55 * max(0.0, shock), 0.7)

        # Eye-stalks whip wildly outward in panic, then peek up-back toward the vanished shell!
        tip(f, 'stalk_0',
            sway=-54.0 * max(0.0, shock) - 18.0 * shiver - 22.0 * look,
            pull=26.0 * max(0.0, shock) + 24.0 * look,
            bend=-18.0 * shock, curl=-12.0 * shock + 12.0 * look,
            wave=14.0 * abs(shiver), phase=TAU * t * 6.0,
            shorten=0.08 * max(0.0, shock))
        tip(f, 'stalk_1',
            sway=(24.0 if ROCK else 46.0) * max(0.0, shock) + (8.0 if ROCK else 14.0) * shiver + 22.0 * look,
            pull=26.0 * max(0.0, shock) + 28.0 * look,
            bend=(9.0 if ROCK else 14.0) * shock, curl=8.0 * look,
            shorten=0.08 * max(0.0, shock))
        if SLIME:
            for i in range(3):
                tip(f, f'drool_{i}', sway=-62.0 * shock + 32.0 * wobble, pull=-18.0 * max(0.0, shock),
                    wave=20.0 * max(0.0, shock), phase=TAU * t * 5.0 - i)
        # Frantic double-blink!
        blink(f, t, 0.04, 0.96, asym=0.02, dur_scale=0.85)
        blink(f, t, 0.50, 0.90, asym=0.03, dur_scale=0.78)
    else:
        shock = key(t, (0, 0), (0.085, 1.0), (0.18, 0.72), (0.42, -0.16), (dur, 0))
        trail = stroke(t, 0.03, 0.14, 0.22, dur)
        wobble = kick(t, 0.11, 3.8, 5.6) * (1.0 - ease(seg(t, 0.48, dur)))

        f.P.add('root', x=(36.0 if ROCK else 48.0) * shock)
        f.P.add('body', sy=-0.08 * max(0.0, shock), sx=0.045 * max(0.0, shock))
        f.P.add('mantle', y=-12.0 * trail)
        f.P.add('throat', sx=0.08 * shock, sy=-0.075 * max(0.0, shock))
        f.P.add('neck', x=22.0 * shock, y=-10.0 * shock, sy=-0.055 * max(0.0, shock))
        f.P.add('head', x=(48.0 if ROCK else 62.0) * shock,
                y=(-22.0 if not SLIME else -36.0) * shock,
                r=(6.5 if not SLIME else 8.8) * shock)
        f.P.add('shell', r=-6.2 * trail + 2.8 * wobble, x=-14.0 * shock, y=6.0 * shock)
        f.P.add('tail', r=8.0 * trail + 4.0 * wobble)
        belly(f, t, (0.58 if SLIME else 0.30) * trail, 0.65)
        feelers(f, t, drive=1.05 * trail, tuck=0.68 * max(0.0, shock), impact=0.085, amp=1.05, fade_t=(0.48, dur))
        if not SLIME:
            wince = clamp(0.88 * max(0.0, shock), 0.0, 0.90)
            for i in range(2):
                f.P.add(f'stalk_{i}_lid', sy=-wince, sx=0.03 * wince)

    return finish(f)


def die(t):
    """Expressive organic collapse: brief spasm -> limp forward-down drape -> soft bounce -> native fade-out.
    Keeps fleshy roundness (no vertical pancake crushing; every non-lid bone sy >= 0.80!).
    """
    f = Frame()
    spasm = bump(t, 0.0, 0.13, 0.32)
    slump = ease(seg(t, 0.16, 0.82))
    body_c = ease(seg(t, 0.25, 1.18))
    shell_c = ease(seg(t, 0.36, 1.24))
    flop = kick(t, 0.78, 2.05, 5.2) * (1.0 - ease(seg(t, 1.28, 1.72)))

    f.P.add('root', x=22.0 * spasm + 8.0 * body_c)
    # Keep body sy >= 0.90 so fleshy snail volume never pancakes!
    f.P.add('body', sy=-0.10 * body_c, sx=0.055 * body_c, y=-8.0 * body_c)
    f.P.add('mantle', y=10.0 * spasm - 14.0 * body_c + 4.0 * flop)
    f.P.add('throat', sx=0.06 * body_c, sy=-0.08 * body_c)

    if SLIME:
        # Tall neck loses tone and drapes heavily forward-down (+r CCW!) toward the floor.
        f.P.add('neck', x=26.0 * spasm - 24.0 * slump, y=18.0 * spasm - 58.0 * slump + 8.0 * flop,
                r=-4.5 * spasm + 7.5 * slump, sy=-0.06 * body_c, sx=0.04 * body_c)
        f.P.add('head', x=42.0 * spasm - 50.0 * slump, y=32.0 * spasm - 122.0 * slump + 12.0 * flop,
                r=-8.0 * spasm + 13.5 * slump - 3.0 * flop, sy=-0.05 * body_c)
        f.P.add('tail', r=-11.5 * body_c + 4.0 * flop, y=-12.0 * body_c)
        tip(f, 'stalk_0', sway=-40.0 * slump + 24.0 * spasm + 14.0 * flop,
            pull=-34.0 * slump + 16.0 * spasm, bend=-14.0 * slump, curl=-22.0 * slump, shorten=0.18 * slump)
        tip(f, 'stalk_1', sway=34.0 * slump + 18.0 * spasm - 10.0 * flop,
            pull=-22.0 * slump + 14.0 * spasm, bend=10.0 * slump, curl=-14.0 * slump, shorten=0.18 * slump)
        for i in range(3):
            tip(f, f'drool_{i}',
                sway=28.0 * spasm - (18 + i * 6) * slump + 18.0 * flop,
                pull=-26.0 * slump, bend=8.0 * flop, curl=-16.0 * slump)
    else:
        f.P.add('neck', x=16.0 * spasm - 8.0 * slump, y=8.0 * spasm - 26.0 * slump + 4.0 * flop,
                r=(-1.0 if CRYSTAL else -2.5) * spasm + 5.5 * slump, sy=-0.05 * body_c, sx=0.03 * body_c)
        f.P.add('head', x=34.0 * spasm - 20.0 * slump, y=22.0 * spasm - 68.0 * slump + 8.0 * flop,
                r=(-2.0 if CRYSTAL else -6.5) * spasm + 14.5 * slump - 2.5 * flop, sy=-0.05 * body_c)
        f.P.add('shell',
                r=(-3.6 if ROCK else -8.5) * shell_c + 2.4 * flop - (1.8 if ROCK else 2.5) * spasm,
                y=(-24.0 if ROCK else -14.0) * shell_c + 3.0 * flop,
                x=(-18.0 if ROCK else -10.0) * shell_c)
        f.P.add('tail', r=-6.8 * body_c + 2.5 * flop, y=-6.0 * body_c)
        # Eye-stalks fly wide on spasm, then droop limply sideways/downward riding the +14.5 deg head slump!
        tip(f, 'stalk_0',
            sway=-28.0 * spasm - 42.0 * slump + 12.0 * flop,
            pull=18.0 * spasm - 32.0 * slump + 6.0 * flop,
            bend=-12.0 * slump, curl=-20.0 * slump, shorten=0.18 * slump)
        tip(f, 'stalk_1',
            sway=(20.0 if ROCK else 24.0) * spasm + (20.0 if ROCK else 24.0) * slump + 6.0 * flop,
            pull=16.0 * spasm - (9.0 if ROCK else 13.0) * slump + 4.0 * flop,
            bend=(7.0 if ROCK else 9.0) * slump, curl=(-8.0 if ROCK else -11.0) * slump,
            shorten=0.18 * slump)
        lid = clamp(0.92 * spasm + 0.94 * slump, 0.0, 0.94)
        for i in range(2):
            f.P.add(f'stalk_{i}_lid', sy=-lid, sx=0.03 * lid)

    for i in range(len(RIBS)):
        col = ease(seg(t, 0.28 + i * 0.06, 0.84 + i * 0.08))
        f.P.add(f'rib_{i}', y=-7.5 * col, sx=0.02 * col)

    # Exact tint & fade-out curve synced with NDepthsSnailVisuals.cs (shell dull 0.25..1.18, fade 1.35..1.80)!
    f.tint = (1.0 - 0.15 * body_c, 1.0 - 0.13 * body_c, 1.0 - 0.11 * body_c, 1.0 - ease(seg(t, 1.35, 1.80)))
    return finish(f)


def power_up(t):
    """Bold proud rearing battle swell: coiled gather crouch -> tall shimmering pride swell."""
    f = Frame()
    crouch = bump(t, 0.0, 0.23, 0.44)
    swell = hold(t, 0.26, 0.56, 0.96, 1.44)
    pulse = math.sin(TAU * t * (6.5 if CRYSTAL else 4.5)) * bump(t, 0.46, 0.76, 1.10)
    ring = kick(t, 0.58, 3.6, 5.0) * (1.0 - ease(seg(t, 1.15, 1.50)))

    f.P.add('body', sy=-0.065 * crouch + 0.068 * swell, sx=0.038 * crouch - 0.030 * swell)
    f.P.add('mantle', y=-12.0 * crouch + 25.0 * swell + 2.5 * pulse)
    f.P.add('throat', sx=0.06 * crouch + 0.17 * swell + 0.02 * pulse, sy=-0.04 * crouch + 0.10 * swell)
    f.P.add('neck', x=22.0 * crouch - 28.0 * swell,
            y=-12.0 * crouch + (30.0 if SLIME else 26.0) * swell,
            r=3.0 * crouch - (1.0 if CRYSTAL else 5.0) * swell)
    f.P.add('head', x=42.0 * crouch - 44.0 * swell,
            y=-24.0 * crouch + (66.0 if SLIME else (56.0 if CRYSTAL else 48.0)) * swell + 3.0 * pulse,
            r=5.2 * crouch - (0.6 if CRYSTAL else (11.5 if SLIME else 8.5)) * swell)
    if not SLIME:
        # Keep relative shell y modest since shell_mount rides the raised mantle!
        f.P.add('shell',
                r=3.2 * crouch - (5.8 if CRYSTAL else 5.0) * swell + 1.4 * ring + 0.5 * pulse,
                y=-6.0 * crouch + 5.0 * swell)
    f.P.add('tail', r=-5.0 * crouch + (13.5 if SLIME else 9.5) * swell + 3.0 * ring,
            y=13.0 * swell)

    tip(f, 'stalk_0',
        sway=22.0 * crouch - 28.0 * swell - 9.0 * pulse,
        pull=-16.0 * crouch + 34.0 * swell, bend=-14.0 * swell, curl=12.0 * swell,
        shorten=0.08 * crouch)
    tip(f, 'stalk_1',
        sway=(16.0 if ROCK else 22.0) * crouch + (20.0 if ROCK else 28.0) * swell + 6.0 * pulse,
        pull=(-8.0 if ROCK else -14.0) * crouch + 34.0 * swell,
        bend=(8.0 if ROCK else 12.0) * swell, curl=12.0 * swell,
        shorten=0.08 * crouch)
    if SLIME:
        for i in range(3):
            tip(f, f'drool_{i}',
                sway=20.0 * crouch - 18.0 * swell + 18.0 * pulse,
                pull=-14.0 * swell, wave=14.0 * swell, phase=TAU * t * 3.2 - i)
    belly(f, t, 0.52 * swell, 0.95)
    pedal(f, t, 0.30 * (crouch + swell), 1.4)
    blink(f, t, 0.20, 0.72)
    return finish(f)


def summon(t):
    """Smooth slither-in from right with active rolling pedal/belly wave and alert arrival."""
    f = Frame()
    glide = 1.0 - ease(seg(t, 0.0, 1.24))
    unfurl = 1.0 - ease(seg(t, 0.14, 1.08))
    probe = bump(t, 0.55, 0.92, 1.38)
    settle = kick(t, 0.96, 2.8, 4.8) * (1.0 - ease(seg(t, 1.34, 1.70)))
    wave_env = 1.0 - ease(seg(t, 0.85, 1.45))

    f.P.add('root', x=(88.0 if ROCK else 108.0) * glide)
    f.P.add('body', sy=-0.04 * unfurl, sx=0.025 * unfurl)
    f.P.add('mantle', y=-8.0 * unfurl + 6.0 * probe)
    f.P.add('neck', x=24.0 * unfurl - 22.0 * probe, y=-8.0 * unfurl + 10.0 * probe)
    f.P.add('head', x=(44.0 if ROCK else 52.0) * unfurl - 40.0 * probe,
            y=-20.0 * unfurl + 22.0 * probe + 7.0 * settle,
            r=4.2 * unfurl - (2.0 if CRYSTAL else 4.2) * probe)
    if not SLIME:
        f.P.add('shell', r=-4.5 * unfurl + 2.4 * settle, y=-6.0 * unfurl)
    f.P.add('tail', x=-20.0 * unfurl, r=6.5 * unfurl + 3.0 * settle)

    pedal(f, t, 1.15 * wave_env, 1.05, sharp=True)
    belly(f, t, (0.78 if SLIME else 0.45) * wave_env, 1.05)
    tip(f, 'stalk_0', sway=28.0 * unfurl - 28.0 * probe + 14.0 * settle,
        pull=-20.0 * unfurl + 18.0 * probe, shorten=0.14 * unfurl)
    tip(f, 'stalk_1', sway=(18.0 if ROCK else 26.0) * unfurl - (9.0 if ROCK else 18.0) * probe + 8.0 * settle,
        pull=(-8.0 if ROCK else -16.0) * unfurl + 16.0 * probe, shorten=0.14 * unfurl)
    if SLIME:
        for i in range(3):
            tip(f, f'drool_{i}',
                sway=32.0 * wave_env - 22.0 * probe + 22.0 * settle,
                pull=-10.0 * wave_env,
                wave=14.0 * wave_env, phase=TAU * t * 2.8 - i)
    blink(f, t, 1.05, 0.85)
    # Sync with NDepthsSnailVisuals.cs summon fade-in (0..0.38s)!
    f.tint = (1.0, 1.0, 1.0, ease(seg(t, 0.0, 0.38)))
    return finish(f)


def revive(t):
    """Groggy push-up recovery matching die's slumped posture -> head shake -> perk up."""
    f = Frame()
    slump = 1.0 - ease(seg(t, 0.16, 1.08))
    body_r = 1.0 - ease(seg(t, 0.10, 1.02))
    shell_r = 1.0 - ease(seg(t, 0.20, 1.16))
    shake = kick(t, 0.92, 3.6, 5.2) * (1.0 - ease(seg(t, 1.36, 1.70)))

    f.P.add('body', sy=-0.10 * body_r, sx=0.055 * body_r, y=-8.0 * body_r)
    f.P.add('mantle', y=-14.0 * body_r + 5.0 * shake)
    f.P.add('throat', sx=0.06 * body_r, sy=-0.08 * body_r)
    if SLIME:
        f.P.add('neck', x=-24.0 * slump, y=-58.0 * slump + 8.0 * shake, r=7.5 * slump, sy=-0.06 * body_r)
        f.P.add('head', x=-50.0 * slump + 18.0 * shake, y=-122.0 * slump + 12.0 * shake,
                r=13.5 * slump - 4.5 * shake, sy=-0.05 * body_r)
        f.P.add('tail', r=-11.5 * body_r + 6.0 * shake, y=-12.0 * body_r)
        tip(f, 'stalk_0', sway=-40.0 * slump + 24.0 * shake, pull=-34.0 * slump,
            bend=-14.0 * slump, curl=-22.0 * slump, shorten=0.18 * slump)
        tip(f, 'stalk_1', sway=34.0 * slump - 14.0 * shake, pull=-22.0 * slump,
            bend=10.0 * slump, curl=-14.0 * slump, shorten=0.18 * slump)
        for i in range(3):
            tip(f, f'drool_{i}', sway=-(18 + i * 6) * slump + 34.0 * shake,
                pull=-26.0 * slump, curl=-16.0 * slump)
    else:
        f.P.add('neck', x=-8.0 * slump, y=-26.0 * slump + 4.0 * shake, r=5.5 * slump, sy=-0.05 * body_r)
        f.P.add('head', x=-20.0 * slump + 14.0 * shake, y=-68.0 * slump + 8.0 * shake,
                r=14.5 * slump - (2.0 if CRYSTAL else 4.0) * shake, sy=-0.05 * body_r)
        f.P.add('shell',
                r=(-3.6 if ROCK else -8.5) * shell_r + 2.2 * shake,
                y=(-24.0 if ROCK else -14.0) * shell_r,
                x=(-18.0 if ROCK else -10.0) * shell_r)
        f.P.add('tail', r=-6.8 * body_r + 4.0 * shake, y=-6.0 * body_r)
        tip(f, 'stalk_0', sway=-42.0 * slump + 22.0 * shake, pull=-32.0 * slump,
            bend=-12.0 * slump, curl=-20.0 * slump, shorten=0.18 * slump)
        tip(f, 'stalk_1', sway=(20.0 if ROCK else 24.0) * slump + (8.0 if ROCK else 12.0) * shake,
            pull=-(9.0 if ROCK else 13.0) * slump,
            bend=(7.0 if ROCK else 9.0) * slump, curl=(-8.0 if ROCK else -11.0) * slump,
            shorten=0.18 * slump)
        for i in range(2):
            lid = clamp(0.92 * slump, 0.0, 0.92)
            if lid > 1e-3:
                f.P.add(f'stalk_{i}_lid', sy=-lid, sx=0.03 * lid)
        blink(f, t, 1.18, 0.82)

    # Sync with NDepthsSnailVisuals.cs revive fade-in (0..0.38s)!
    f.tint = (1.0, 1.0, 1.0, ease(seg(t, 0.0, 0.38)))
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
