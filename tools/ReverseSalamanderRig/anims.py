"""Authored weight, traveling tail arcs and overlapping recovery, baked at 60 Hz.

Contact times match ThingsReverseSalamander.cs. Feet use world-space targets, so
body compression does not slide the toes; hind feet step into large lunges so the
haunch/leg_hind_near/tail overlap stays sealed. Torso controls preserve painted
volume (min_sy >= 0.85); tail crests and gill tips follow with delayed S-waves.
"""
import math
from rigutil import Frame, TAU, key, bump, hold, seg, ease, kick

ANIMS = {
    'idle_loop': (6.0, True), 'attack': (1.4, False), 'tide': (1.55, False),
    'roll': (1.65, False), 'gather': (1.55, False), 'recall': (1.4, False),
    'cast': (1.4, False), 'power_up': (1.5, False), 'hurt': (.65, False),
    'die': (2.0, False), 'revive': (1.8, False), 'summon': (1.6, False),
}
EVENTS = {
    'attack': [('tail_hit', .50)], 'tide': [('water_hit', .56)],
    'roll': [('water_hit', .46), ('water_hit', .74), ('water_hit', 1.02)],
    'gather': [('water_hit', .56), ('water_shield', 1.20)],
    'recall': [('card_returns', .54)], 'cast': [('card_returns', .54)],
    'power_up': [('current_grows', .48)], 'die': [('body_settles', 1.35)],
}

# Keep tail_0 gentle so tail's root edge never exposes behind leg_hind_near;
# carry the sweeping arc through tail_1..tail_6 and fin crests.
TAIL_WEIGHTS = (0.72, 1.85, 2.35, 2.75, 3.05, 3.30, 3.55)


def cwave(t, period=6.0, phase=0.0):
    """Zero-mean periodic sine wave for symmetric looping sweeps (closes exactly at t=0, period)."""
    return math.sin(TAU * t / period - phase)


def wave(t, period=6, phase=0):
    return math.sin(TAU * t / period - phase) - math.sin(-phase)


def finish(t, duration, length=.20):
    return 1 - ease(seg(t, duration - length, duration))


def body(f, compression=0, extension=0):
    """Local volume shifts preserving silhouette weight (never pancakes)."""
    f.P.add('chest', y=-6.2 * compression + 5.4 * extension,
            sx=.022 * compression + .012 * extension,
            sy=-.028 * compression + .026 * extension)
    f.P.add('back', y=-7.5 * compression + 6.2 * extension,
            r=-1.1 * compression + .8 * extension)
    f.P.add('belly', sx=.032 * compression + .014 * extension,
            sy=-.026 * compression + .034 * extension,
            y=-2.5 * compression + 1.8 * extension)
    f.P.add('haunch', sx=.018 * compression, sy=-.015 * compression,
            y=-3.2 * compression + 2.0 * extension)


def tail_wave(f, t, drive, duration, gain=1.0, delay=.030, fin_gain=1.0):
    """Root leads gently (seam-locked), then mid-curl and crests roll over in a lush S-wave."""
    envelope = finish(t, duration)
    for i, w in enumerate(TAIL_WEIGHTS):
        follow = drive(max(0.0, t - i * delay)) * gain * envelope
        f.P.add(f'tail_{i}', r=w * follow)
        if i == 0:
            # Tuck tail root gently behind leg_hind_near so rising/curling poses never expose a haunch slit
            f.P.add('tail_0', x=-5.0 * max(0.0, follow) - 2.2 * max(0.0, -follow),
                    y=-3.2 * max(0.0, follow) - 0.8 * max(0.0, -follow))
    for i, n in enumerate(('fin_a', 'fin_b', 'fin_c')):
        u = max(0.0, t - .15 - i * .024)
        sgn = -1 if i == 0 else 1
        d0 = drive(u) * gain * fin_gain * envelope
        d1 = drive(max(0.0, u - .055)) * gain * fin_gain * envelope
        f.P.add(n, r=sgn * (6.2 + i * 1.1) * d0)
        f.P.add(n + '_tip', r=-sgn * (8.4 + i * 1.3) * d1)


def gills(f, t, drive, duration, gain=1.0):
    env = finish(t, duration)
    for i in range(3):
        d0 = drive(max(0.0, t - i * .024)) * gain * env
        d1 = drive(max(0.0, t - .065 - i * .028)) * gain * env
        f.P.add(f'gill_{i}', r=(5.6 + i * .95) * d0)
        f.P.add(f'gill_{i}_tip', r=(8.2 + i * 1.25) * d1)


def foot(f, name, x=0, lift=0, pitch=0, curl=0):
    f.extra.setdefault('feet', {})[name] = (x, lift, pitch)
    f.P.add(name + '_toe', r=curl)


def step(f, t, name, distance, start, contact, return_start, end, lift=16):
    # Travel only while airborne. The target stays planted during contact.
    x = distance * hold(t, start, contact, return_start, end)
    outbound = bump(t, start, (start + contact) / 2, contact)
    inbound = bump(t, return_start, (return_start + end) / 2, end)
    foot(f, name, x, lift * (outbound + .72 * inbound),
         -5.5 * outbound + 4.0 * inbound, 7.5 * outbound - 4.5 * inbound)


def blink(f, t, start, strength=1.0):
    # Asymmetric closing and reopening; preserve visible socket thickness.
    near = key(t, (0, 0), (start, 0), (start + .055, 1), (start + .11, .96), (start + .23, 0))
    far = key(t, (0, 0), (start + .015, 0), (start + .070, 1), (start + .125, .96), (start + .25, 0))
    f.P.add('eye_near', sy=-.72 * near * strength, y=-2.8 * near * strength)
    f.P.add('eye_far', sy=-.68 * far * strength, y=-2.3 * far * strength)


def idle(t):
    f = Frame()
    breath = cwave(t, 3.0)
    breath_lag = cwave(t, 3.0, .28)
    sway = cwave(t, 6.0, .75)
    # Buoyant amphibious breathing + gentle lateral weight drift; all 4 feet planted cleanly within IK slack.
    look = bump(t, 2.75, 3.85, 5.25)
    sniff = bump(t, 3.50, 3.78, 4.05) + .78 * bump(t, 4.02, 4.26, 4.54)
    gulp = bump(t, 1.30, 1.62, 2.18)

    f.P.add('pelvis', y=5.5 * breath + 1.4 * cwave(t, 6.0, .35) - 3.0 * look, x=4.8 * sway)
    f.P.add('body', r=-.85 * breath_lag + .75 * cwave(t, 6.0, .45) + .6 * look, y=2.4 * breath_lag)
    f.P.add('chest', sx=.015 * cwave(t, 3.0, .18), sy=.028 * cwave(t, 3.0, .18), y=4.6 * cwave(t, 3.0, .18))
    f.P.add('belly', sx=.028 * breath, sy=.042 * breath, y=-2.2 * breath)
    f.P.add('back', y=4.4 * cwave(t, 3.0, .52), r=.85 * cwave(t, 3.0, .52))
    f.P.add('haunch', y=2.0 * cwave(t, 3.0, .65))

    # Mid-loop curious sniff-glance + throat gulp (angles stay smooth across throat mesh)
    f.P.add('neck', r=1.8 * cwave(t, 3.0, .42) + 1.2 * cwave(t, 6.0, .9) - 3.6 * look,
            y=2.0 * cwave(t, 3.0, .38) + 2.8 * look)
    f.P.add('head', r=-2.4 * cwave(t, 3.0, .82) + 2.2 * cwave(t, 6.0, 1.15) - 4.8 * look - 2.6 * sniff,
            y=1.8 * cwave(t, 6.0, .85))
    f.P.add('muzzle', x=-3.4 * sniff, y=2.8 * sniff)
    f.P.add('jaw', y=-3.4 * cwave(t, 3.0, .65) - 6.8 * gulp,
            r=1.6 * cwave(t, 3.0, .65) + 3.4 * gulp)
    f.P.add('eye_near', x=-4.5 * look, y=2.4 * look)
    f.P.add('eye_far', x=-2.8 * look, y=1.8 * look)

    # Zero-mean symmetric S-wave sweeping BOTH forward & back across all 7 tail bones + fluttering fin crests
    f.P.add('tail_0', r=1.6 * cwave(t, 6.0, .32) + .5 * cwave(t, 3.0, .20))
    for i in range(1, 7):
        f.P.add(f'tail_{i}', r=(3.8 + i * 1.05) * cwave(t, 6.0, .40 + i * .58)
                + (1.55 + i * .38) * cwave(t, 3.0, .18 + i * .72))
    for i, n in enumerate(('fin_a', 'fin_b', 'fin_c')):
        f.P.add(n, r=(7.5 + i * 1.5) * cwave(t, 3.0, 1.15 + i * .52)
                + 4.6 * cwave(t, 6.0, .75 + i * .40))
        f.P.add(n + '_tip', r=(11.0 + i * 2.0) * cwave(t, 3.0, 1.95 + i * .52)
                + 5.8 * cwave(t, 6.0, 1.45 + i * .40))

    # Lively golden gill frond ripples
    for i in range(3):
        f.P.add(f'gill_{i}', r=(6.6 + i * 1.2) * cwave(t, 3.0, .45 + i * .34)
                + 3.0 * cwave(t, 6.0, .18 + i * .48) + 6.5 * gulp)
        f.P.add(f'gill_{i}_tip', r=(10.2 + i * 1.5) * cwave(t, 3.0, 1.08 + i * .34)
                + 3.8 * cwave(t, 6.0, .82 + i * .48) + 8.5 * gulp)

    blink(f, t, 2.25)
    blink(f, t, 4.92, .72)
    return f


def attack(t):
    f = Frame()
    # Coiled anticipation -> explosive forward-arching whip-tail lash @0.50 with 3-frame hitstop
    wind = hold(t, 0, .22, .30, .44)
    hit = key(t, (0, 0), (.30, 0), (.50, 1), (.55, .985), (.80, -.18), (1.12, .05), (1.40, 0))
    arc_lift = bump(t, .28, .41, .53)
    f.P.add('pelvis', x=22 * wind - 46 * hit, y=-22 * wind + 12 * arc_lift - 10 * hit)
    f.P.add('body', r=-4.8 * wind + 5.8 * hit)
    body(f, 1.25 * wind + .45 * hit, 1.15 * hit)
    f.P.add('neck', r=-3.2 * wind + 3.6 * hit, y=-3 * wind + 3 * arc_lift)
    head_snap = key(t, (0, 0), (.34, 0), (.50, 1), (.56, .96), (.82, -.24), (1.18, .05), (1.40, 0))
    f.P.add('head', r=-4.6 * wind + 2.8 * head_snap)
    f.P.add('muzzle', x=-10.5 * hit, y=2.5 * bump(t, .35, .50, .75))
    hiss = bump(t, .32, .51, .84)
    f.P.add('jaw', r=7.8 * hiss, y=-11.5 * hiss)

    drive = lambda u: (-1.75 * hold(u, 0, .20, .27, .40)
                       + 2.65 * key(u, (0, 0), (.27, 0), (.45, 1), (.505, .98),
                                    (.75, -.38), (1.03, .10), (1.28, 0)))
    tail_wave(f, t, drive, 1.40, gain=1.08, delay=.026, fin_gain=1.28)
    gills(f, t, lambda u: (-1.25 * hold(u, 0, .21, .28, .42)
                           + 2.15 * bump(u, .38, .54, 1.08)
                           + .45 * kick(u, .54, 3.2, 6.5)), 1.40)

    # All four legs coordinate naturally so hind_near never stretches taut or opens haunch seam
    step(f, t, 'front_near', -36, .18, .46, .82, 1.22, 24)
    step(f, t, 'front_far', -24, .24, .49, .90, 1.30, 17)
    step(f, t, 'hind_near', -24, .24, .47, .85, 1.24, 14)
    step(f, t, 'hind_far', -18, .28, .50, .91, 1.31, 11)
    blink(f, t, .43, .30)
    return f


def tide(t):
    f = Frame()
    # Deep wave-gathering crouch -> surging upward-forward tsunami crest heave @0.56
    wind = hold(t, 0, .26, .38, .52)
    release = key(t, (0, 0), (.36, 0), (.56, 1), (.64, .92), (.98, -.18), (1.36, .04), (1.55, 0))
    f.P.add('pelvis', x=16 * wind - 26 * release, y=-22 * wind + 10 * release)
    f.P.add('body', r=1.4 * wind - 6.0 * release)
    f.P.add('tail_0', x=-12 * max(0.0, release), y=-8 * max(0.0, release))
    body(f, 1.35 * wind, 1.35 * release)
    f.P.add('neck', r=3.5 * wind - 5.4 * release, y=-4 * wind + 7 * release)
    f.P.add('head', r=2.8 * wind - 5.8 * release, y=4 * release)
    f.P.add('muzzle', x=-7 * release, y=4 * release)
    roar = bump(t, .38, .58, 1.02)
    f.P.add('jaw', r=9.2 * roar, y=-13 * roar)

    drive = lambda u: (-1.95 * hold(u, 0, .25, .34, .48)
                       + 2.45 * key(u, (0, 0), (.33, 0), (.50, 1), (.61, .88),
                                    (.92, -.34), (1.28, .08), (1.48, 0)))
    tail_wave(f, t, drive, 1.55, gain=1.08, delay=.038, fin_gain=1.35)
    gills(f, t, lambda u: (-1.0 * hold(u, 0, .24, .34, .48)
                           + 2.35 * bump(u, .36, .60, 1.28)), 1.55)

    step(f, t, 'front_near', -20, .26, .52, .94, 1.36, 22)
    # Rearing crest lifts front_far paw naturally off the floor so IK never locks out
    rear_lift = max(0.0, release)
    foot(f, 'front_far', x=-18 * rear_lift, lift=42 * rear_lift, pitch=-10 * rear_lift, curl=8 * rear_lift)
    step(f, t, 'hind_near', -14, .32, .54, .98, 1.40, 11)
    foot(f, 'hind_far', pitch=2.5 * wind - 2.0 * release, curl=-3 * wind)
    blink(f, t, .48, .35)
    return f


def roll(t):
    f = Frame()
    wind = hold(t, 0, .21, .27, .40)
    # Three escalating surging wave-beats @0.46, @0.74, @1.02 (climax with hitstop)
    a = key(t, (0, 0), (.28, 0), (.46, 1), (.50, .86), (.61, -.12), (.68, 0))
    b = key(t, (0, 0), (.56, 0), (.74, 1), (.78, .88), (.89, -.12), (.96, 0))
    c = key(t, (0, 0), (.85, 0), (1.02, 1), (1.07, .97), (1.30, -.20), (1.50, .05), (1.65, 0))
    h = .60 * a + .82 * b + 1.12 * c
    brace = hold(t, 0, .24, 1.08, 1.52)

    f.P.add('pelvis', x=16 * wind - 38 * h, y=-14 * brace - 8 * a + 10 * b - 14 * c)
    f.P.add('body', r=-3.0 * wind + 4.4 * a - 3.6 * b + 6.0 * c)
    body(f, .85 * brace + .45 * c, .55 * a + .85 * b + .95 * c)
    f.P.add('neck', r=-2.5 * a - 4.2 * b + 3.2 * c)
    f.P.add('head', r=-2.2 * a - 3.8 * b + 2.2 * c + 2.2 * kick(t, 1.02, 3.6, 8.0) * finish(t, 1.65))
    f.P.add('muzzle', x=-7.5 * h)
    f.P.add('jaw', r=5.2 * a + 6.5 * b + 8.5 * c, y=-7 * a - 9 * b - 12 * c)

    drive = lambda u: (-1.45 * hold(u, 0, .19, .25, .37)
                       + 1.95 * bump(u, .26, .41, .56)
                       - 2.05 * bump(u, .53, .68, .83)
                       + 2.85 * key(u, (0, 0), (.81, 0), (.97, 1), (1.03, .95),
                                    (1.27, -.38), (1.54, 0)))
    tail_wave(f, t, drive, 1.65, gain=1.06, delay=.024, fin_gain=1.25)
    gills(f, t, lambda u: (1.25 * bump(u, .29, .48, .64)
                           + 1.65 * bump(u, .59, .77, .93)
                           + 2.40 * bump(u, .87, 1.08, 1.48)), 1.65)

    step(f, t, 'front_near', -28, .12, .34, 1.16, 1.54, 18)
    step(f, t, 'front_far', -18, .20, .42, 1.22, 1.58, 14)
    step(f, t, 'hind_near', -18, .24, .44, 1.18, 1.56, 12)
    step(f, t, 'hind_far', -12, .30, .48, 1.24, 1.60, 10)
    blink(f, t, .96, .35)
    return f


def gather(t):
    f = Frame()
    # Snappy aquatic strike @0.56 -> tight defensive coil-shield wrap @1.20
    wind = hold(t, 0, .25, .38, .51)
    hit = key(t, (0, 0), (.36, 0), (.56, 1), (.61, .90), (.84, 0))
    brace = hold(t, .68, .96, 1.22, 1.54)
    pulse = bump(t, 1.06, 1.20, 1.38)

    f.P.add('pelvis', x=14 * wind - 30 * hit + 10 * brace,
            y=-16 * wind + 8 * hit - 28 * brace - 3 * pulse)
    f.P.add('body', r=-2.5 * wind + 4.2 * hit + 1.8 * brace)
    body(f, 1.0 * wind + 1.40 * brace, .9 * hit)
    f.P.add('belly', sx=.052 * brace + .02 * pulse, sy=-.032 * brace)
    f.P.add('back', y=4.0 * pulse, sx=.025 * brace)
    f.P.add('neck', r=2.0 * hit + 4.8 * brace, y=-5.5 * brace)
    f.P.add('head', r=-2.5 * hit + 6.5 * brace, y=-3.5 * brace)
    f.P.add('jaw', r=5.5 * hit - 1.2 * brace, y=-8 * hit)

    # Strike whip then pull giant tail tightly FORWARD over back like a water shield dome
    drive = lambda u: (-1.35 * hold(u, 0, .24, .35, .48)
                       + 1.85 * bump(u, .37, .51, .76)
                       + 2.55 * hold(u, .68, .96, 1.18, 1.44)
                       + .45 * bump(u, 1.05, 1.18, 1.36))
    tail_wave(f, t, drive, 1.55, gain=1.05, delay=.028, fin_gain=1.18)
    gills(f, t, lambda u: (1.35 * bump(u, .38, .58, .82)
                           - 1.85 * hold(u, .68, .96, 1.20, 1.44)), 1.55)

    step(f, t, 'front_near', -18, .24, .48, .78, 1.04, 14)
    step(f, t, 'hind_near', -12, .28, .50, .80, 1.06, 10)
    foot(f, 'front_far', x=4 * brace, lift=10 * max(0.0, hit), pitch=-2.5 * brace, curl=4 * brace)
    foot(f, 'hind_far', x=6 * brace, pitch=3.2 * brace, curl=5 * brace)
    blink(f, t, 1.12, .55)
    return f


def recall(t):
    f = Frame()
    # INWARD / BACKWARD beckoning pull: reach snout gently forward, then rear UP & BACK pulling cards home @0.54
    reach = bump(t, 0, .17, .34)
    pull = key(t, (0, 0), (.18, -.15), (.54, 1), (.66, .92), (1.02, -.14), (1.40, 0))
    pos_pull = max(0.0, pull)
    f.P.add('pelvis', x=-12 * reach + 18 * pull, y=-8 * reach + 15 * pull)
    f.P.add('body', r=2.2 * reach - 5.2 * pull)
    body(f, .55 * reach, 1.10 * pull)
    f.P.add('neck', r=2.0 * reach - 5.2 * pull, y=5 * pull)
    f.P.add('head', r=1.8 * reach - 6.8 * pull, y=3.5 * pull)
    f.P.add('jaw', y=-5 * pull, r=2.8 * pull)
    f.P.add('eye_near', sy=.12 * bump(t, .25, .54, .96), x=3.0 * pull, y=2.5 * pull)
    f.P.add('eye_far', sy=.09 * bump(t, .28, .58, .98), x=2.0 * pull, y=2.0 * pull)

    # Tail sweeps BACKWARD (negative CW) drawing the upstream current inward
    drive = lambda u: (.85 * bump(u, 0, .16, .32)
                       - 2.25 * key(u, (0, 0), (.18, 0), (.46, 1), (.58, .92), (.92, -.22), (1.28, 0)))
    tail_wave(f, t, drive, 1.40, gain=1.06, delay=.036, fin_gain=1.30)
    gills(f, t, lambda u: (-1.75 * bump(u, .22, .56, 1.18) + .55 * kick(u, .58, 2.8, 5.5)), 1.40)

    step(f, t, 'front_near', 12, .22, .48, .88, 1.24, 12)
    foot(f, 'front_far', x=14 * pos_pull, lift=38 * pos_pull, pitch=-12 * pos_pull, curl=10 * pos_pull)
    foot(f, 'hind_near', pitch=2.5 * pull, curl=-3 * pull)
    return f


def cast(t):
    f = Frame()
    # DECOUPLED from recall! OUTWARD / FORWARD low pulsing channel with roaring gill-flare ripple @0.54
    tuck = hold(t, 0, .18, .24, .38)
    channel = key(t, (0, 0), (.24, 0), (.54, 1), (.66, .92), (1.00, -.12), (1.40, 0))
    ripple = bump(t, .36, .54, .98) * math.sin(TAU * (t - .36) * 4.2)

    f.P.add('pelvis', x=12 * tuck - 26 * channel, y=-10 * tuck - 18 * channel)
    f.P.add('body', r=-2.6 * tuck + 4.6 * channel)
    body(f, .95 * tuck + .65 * channel, .55 * channel + .25 * ripple)
    f.P.add('neck', r=-2.0 * tuck + 3.2 * channel, y=-3 * channel)
    f.P.add('head', r=2.0 * tuck - 3.6 * channel + 1.4 * ripple)
    f.P.add('muzzle', x=-10.5 * channel - 2.5 * ripple, y=1.8 * channel)
    f.P.add('jaw', r=6.8 * channel + 1.8 * ripple, y=-10.0 * channel)
    f.P.add('eye_near', x=-4.5 * channel, sy=.08 * channel)
    f.P.add('eye_far', x=-3.0 * channel, sy=.06 * channel)

    # Tail arches FORWARD (positive CCW) projecting energy outward
    drive = lambda u: (-1.05 * hold(u, 0, .17, .23, .36)
                       + 2.25 * key(u, (0, 0), (.22, 0), (.48, 1), (.62, .88), (.96, -.18), (1.28, 0)))
    tail_wave(f, t, drive, 1.40, gain=1.05, delay=.032, fin_gain=1.35)
    # Explosive twin outward gill-flare ripple
    gills(f, t, lambda u: (-0.8 * tuck
                           + 2.65 * bump(u, .24, .54, 1.18)
                           + 0.75 * kick(u, .48, 4.4, 5.8)), 1.40)

    step(f, t, 'front_near', -18, .22, .48, .88, 1.24, 12)
    step(f, t, 'hind_near', -12, .26, .51, .92, 1.28, 9)
    blink(f, t, .22, .25)
    return f


def power_up(t):
    f = Frame()
    # Proud towering throat-puff hiss + wide sweeping tail fan @0.48
    dip = hold(t, 0, .15, .20, .33)
    swell = key(t, (0, 0), (.18, -.16), (.48, 1), (.72, .94), (1.14, -.10), (1.50, 0))
    shimmer = bump(t, .40, .64, 1.18) * math.sin(TAU * (t - .40) * 3.8)

    f.P.add('pelvis', y=-16 * dip + 11 * swell, x=8 * dip)
    f.P.add('body', r=2.0 * dip - 6.5 * swell)
    f.P.add('tail_0', x=-12 * max(0.0, swell), y=-8 * max(0.0, swell))
    body(f, .95 * dip, 1.55 * swell)
    f.P.add('chest', sx=.042 * swell, sy=.048 * swell, y=6 * swell)
    f.P.add('belly', sx=.052 * swell, sy=.056 * swell)
    f.P.add('neck', r=2.4 * dip - 6.8 * swell, y=6 * swell)
    f.P.add('head', r=1.8 * dip - 5.4 * swell, y=4 * swell)
    f.P.add('jaw', r=8.2 * swell, y=-12 * swell)

    drive = lambda u: (-1.45 * bump(u, .02, .18, .36)
                       + 2.20 * bump(u, .24, .52, 1.26)
                       + .35 * kick(u, .48, 3.6, 5.2))
    tail_wave(f, t, drive, 1.50, gain=1.08, delay=.032, fin_gain=1.40)
    gills(f, t, lambda u: 2.75 * bump(u, .16, .49, 1.32) + .65 * shimmer, 1.50)

    pos_sw = max(0.0, swell)
    foot(f, 'front_near', x=4 * pos_sw, lift=8 * pos_sw, pitch=-4.5 * swell, curl=-3 * swell)
    foot(f, 'front_far', x=10 * pos_sw, lift=42 * pos_sw, pitch=-11 * swell, curl=9 * swell)
    blink(f, t, .58, .35)
    return f


def hurt(t):
    f = Frame()
    # Crisp startled recoil + wildly flapping gills & trailing tail snap
    recoil = key(t, (0, 0), (.068, 1), (.14, .78), (.31, -.20), (.48, .055), (.65, 0))
    f.P.add('pelvis', x=30 * recoil, y=-15 * recoil)
    f.P.add('body', r=-5.4 * recoil)
    body(f, 1.15 * max(0.0, recoil), .35 * max(0.0, -recoil))
    f.P.add('neck', r=-8.2 * recoil, y=-4 * recoil)
    f.P.add('head', r=-6.4 * key(t, (0, 0), (.09, 1), (.18, .60), (.36, -.20), (.65, 0)))
    gasp = bump(t, 0, .09, .38)
    f.P.add('jaw', r=6.8 * gasp, y=-10 * gasp)

    drive = lambda u: -2.15 * key(u, (0, 0), (.08, 1), (.17, .58), (.34, -.34), (.52, .08), (.65, 0))
    tail_wave(f, t, drive, .65, gain=1.02, delay=.014, fin_gain=1.25)
    gills(f, t, lambda u: (-2.4 * bump(u, 0, .08, .36) + 1.3 * kick(u, .09, 5.2, 7.5)), .65)

    step(f, t, 'front_near', 14, 0, .14, .34, .60, 10)
    step(f, t, 'front_far', 10, .01, .16, .38, .62, 8)
    step(f, t, 'hind_near', 12, .01, .16, .36, .60, 7)
    blink(f, t, .01, .92)
    return f


# Per-bone heavy CW unfurl angles for fallen defeat pose (tail_0 kept modest to lock haunch seam)
FALLEN_TAIL = (-4.0, -14.5, -18.0, -18.5, -17.5, -16.0, -13.5)


def fallen(f, h):
    # Belly rests flush on floor y=0, head/jaw slumped onto floor, legs buckled, ZERO mesh fold & NO pancake!
    f.P.add('pelvis', y=-36 * h, x=6 * h)
    f.P.add('body', r=1.0 * h)
    body(f, 1.12 * h)
    f.P.add('belly', sy=-.08 * h, sx=.045 * h, y=-22 * h)
    f.P.add('chest', y=-10 * h)
    f.P.add('neck', r=3.6 * h, y=-4 * h)
    f.P.add('head', r=6.8 * h, y=-5 * h)
    f.P.add('muzzle', y=-11 * h)
    f.P.add('jaw', r=4.6 * h, y=-10 * h)
    f.P.add('eye_near', sy=-.78 * h, y=-3.2 * h)
    f.P.add('eye_far', sy=-.74 * h, y=-2.8 * h)

    # Golden gill fronds droop flat & lifeless against neck
    for i in range(3):
        f.P.add(f'gill_{i}', r=-(21.5 + i * 2.5) * h)
        f.P.add(f'gill_{i}_tip', r=-(18.5 + i * 2.0) * h)

    # Giant curled tail unfurls heavily backward/downward with slack drooping crests
    f.P.add('tail_0', x=-14 * h, y=-6 * h)
    for i, deg in enumerate(FALLEN_TAIL):
        f.P.add(f'tail_{i}', r=deg * h)
    for i, n in enumerate(('fin_a', 'fin_b', 'fin_c')):
        f.P.add(n, r=-(17.0 + i * 2.5) * h)
        f.P.add(n + '_tip', r=-(22.0 + i * 3.0) * h)

    # Natural buckled leg splay staying cleanly inside IK mesh-fold margin
    foot(f, 'front_far', x=20 * h, lift=0, pitch=4 * h, curl=5 * h)
    foot(f, 'front_near', x=8 * h, lift=0, pitch=4 * h, curl=6 * h)
    foot(f, 'hind_far', x=12 * h, lift=0, pitch=-4 * h, curl=-3 * h)
    foot(f, 'hind_near', x=18 * h, lift=0, pitch=-6 * h, curl=-4 * h)

    # Subtle desaturated dim tint as life fades
    f.tint = (1.0 - .26 * h, 1.0 - .23 * h, 1.0 - .19 * h, 1.0)


def die(t):
    f = Frame()
    # Stunned stagger (0..0.34s) -> heavy collapse landing at body_settles @1.35s
    stagger = bump(t, 0, .14, .40)
    h = ease(seg(t, .22, 1.35))
    thud = bump(t, 1.18, 1.35, 1.62)
    fallen(f, h)

    f.P.add('pelvis', x=16 * stagger, y=4 * bump(t, 0, .12, .26))
    f.P.add('body', r=-3.8 * stagger)
    f.P.add('belly', y=-6.0 * thud)
    f.P.add('chest', y=-3.5 * thud)
    f.P.add('neck', r=-6.0 * stagger + .4 * thud)
    f.P.add('head', r=-5.5 * stagger + 1.4 * bump(t, .95, 1.32, 1.72),
            y=-2.5 * bump(t, 1.05, 1.36, 1.75))
    f.P.add('muzzle', y=-5.5 * bump(t, 1.05, 1.36, 1.75))
    f.P.add('jaw', r=5.0 * stagger + 2.8 * bump(t, .85, 1.35, 1.85), y=-6 * stagger)
    # Keep front_far comfortably inside IK reach during initial stagger rear-up
    ff_x, ff_l, ff_p = f.extra['feet']['front_far']
    f.extra['feet']['front_far'] = (ff_x + 12 * stagger, ff_l + 30 * stagger, ff_p - 6 * stagger)

    # Cascading delayed tail unfurl: body hits at 1.35s, heavy crest finishes flopping at ~1.82s
    for i, deg in enumerate(FALLEN_TAIL):
        lag = ease(seg(t, .32 + i * .06, 1.30 + i * .075))
        bounce = -2.2 * bump(t, 1.18 + i * .05, 1.38 + i * .05, 1.68 + i * .04)
        f.P.add(f'tail_{i}', r=deg * (lag - h) + (0 if i == 0 else bounce))
    for i, n in enumerate(('fin_a', 'fin_b', 'fin_c')):
        flap = ease(seg(t, .55 + i * .06, 1.65 + i * .06))
        f.P.add(n, r=-(14.0 + i * 2.0) * (flap - h))
        f.P.add(n + '_tip', r=-(18.0 + i * 2.5) * (flap - h))
    # Dazed gill quiver before going flat
    for i in range(3):
        quiv = 8.0 * kick(t, .08 + i * .03, 4.0, 3.8) * (1 - ease(seg(t, 1.15, 1.65)))
        f.P.add(f'gill_{i}', r=quiv)
    return f


def revive(t):
    f = Frame()
    # Rise smoothly from exact fallen(f, 1.0) pose with head-first shake & re-coiling tail
    h = 1 - ease(seg(t, .16, 1.62))
    fallen(f, h)
    push = bump(t, .35, .82, 1.48)
    overshoot = bump(t, 1.05, 1.42, 1.78)
    f.P.add('pelvis', y=10 * overshoot)
    f.P.add('chest', y=6 * push, sy=.025 * push)
    f.P.add('neck', r=-6.0 * bump(t, .45, .95, 1.62), y=5 * push)
    f.P.add('head', y=9 * bump(t, .62, 1.08, 1.72), r=-6.5 * bump(t, .50, .94, 1.65))
    # Tail re-coils sequentially slightly behind the body
    for i, deg in enumerate(FALLEN_TAIL):
        lag_h = 1 - ease(seg(t, .24 + i * .05, 1.42 + i * .055))
        f.P.add(f'tail_{i}', r=deg * (lag_h - h))
    gills(f, t, lambda u: 1.85 * bump(u, .70, 1.15, 1.68), 1.80)
    return f


def summon(t):
    f = Frame()
    # Surges up from crouched ripple -> buoyant overshoot -> poised rest
    h = 1 - ease(seg(t, 0, 1.18))
    surge = bump(t, .58, .96, 1.48)
    f.P.add('pelvis', y=-32 * h + 13 * surge, x=8 * h - 6 * surge)
    f.P.add('body', r=1.6 * h - 4.2 * surge)
    body(f, 1.15 * h, .95 * surge)
    f.P.add('neck', r=4.2 * h - 4.5 * surge, y=-6 * h + 5 * surge)
    f.P.add('head', r=5.2 * h - 5.2 * surge)
    f.P.add('jaw', r=4.5 * surge, y=-6 * surge)
    for i in range(7):
        w = TAIL_WEIGHTS[i]
        tail_h = 1 - ease(seg(t, .04 * i, 1.00 + .065 * i))
        f.P.add(f'tail_{i}', r=-w * 2.2 * tail_h + w * .9 * bump(t, .52 + i * .03, .92 + i * .03, 1.48))
    for i, n in enumerate(('fin_a', 'fin_b', 'fin_c')):
        fh = 1 - ease(seg(t, .18 + i * .04, 1.24 + i * .05))
        f.P.add(n, r=-12 * fh)
        f.P.add(n + '_tip', r=-16 * fh)
    gills(f, t, lambda u: -1.4 * h + 2.15 * bump(u, .48, .90, 1.46), 1.60)
    foot(f, 'front_far', x=6 * h, lift=30 * surge, pitch=-8 * surge)
    foot(f, 'hind_near', x=12 * h)
    blink(f, t, 1.04, .55)
    return f


FUNCS = {n: globals()['idle' if n == 'idle_loop' else n] for n in ANIMS}
