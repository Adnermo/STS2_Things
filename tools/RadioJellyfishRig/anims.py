"""Bell-driven swimming, sweeping ribbon tendrils and musical two-beat replay gestures.

Contact times match ThingsRadioJellyfish.cs. All non-eye bones stay well above
min_sy >= 0.82 (no flat pancake collapse), and die/revive drape all 6 tentacles
sideways to preserve curve arc length without mesh triangle inversion.
"""
import math
from functools import partial
from rigutil import Frame, TAU, key, hold, bump, seg, ease, kick

ANIMS = {
    'idle_loop': (6.0, True), 'attack': (1.2, False), 'cast': (1.35, False),
    'hurt': (.62, False), 'die': (2.0, False), 'power_up': (1.35, False),
    'revive': (1.8, False), 'summon': (1.65, False),
}
EVENTS = {
    'attack': [('echo_hit', .48)], 'cast': [('echo_shield', .5)],
    'die': [('bell_settles', 1.45)],
}
for a in range(4):
    for b in range(4):
        name = f'playback_{a}_{b}'
        ANIMS[name] = (2.3, False)
        EVENTS[name] = [
            ('first_beat', .50), ('second_beat', 1.00),
            ('final_pulse', 1.55), ('amplify', 1.82),
        ]


def cwave(t, period=6.0, phase=0.0):
    """Zero-mean periodic sine wave for symmetric looping motion."""
    return math.sin(TAU * t / period - phase)


def wave(t, period=6.0, phase=0.0):
    return math.sin(TAU * t / period - phase) - math.sin(-phase)


def blink(f, t, start, amount=1.0):
    for i in range(2):
        lag = i * .025
        v = key(t, (0, 0), (start + lag, 0), (start + .055 + lag, 1),
                (start + .11 + lag, .96), (start + .25 + lag, 0))
        f.P.add(f'eye_{i}_lid', sy=-.95 * v * amount)


def curves(f, t, swing=0, pull=0, energy=0, wave_amount=0, phase=0, bend=0, lift=0):
    out = f.extra.setdefault('curves', {})
    for i in range(6):
        side = (i - 2.5) / 2.5
        out[f'tentacle_{i}'] = dict(
            swing=swing * (.84 + .12 * math.cos(i)) - .18 * pull * side,
            pull=pull * (.84 + .14 * math.sin(i * .8)),
            curl=10 * energy * math.sin(i * .9),
            bend=bend * (.65 + .35 * side),
            lift=lift,
            wave=wave_amount,
            phase=phase - i * .55,
            reference_phase=-i * .55,
            bulk=.35 * energy,
        )
    out['antenna_left'] = dict(
        swing=-22 * energy + 11 * math.sin(t * 7.2) * energy,
        pull=8 * energy, bend=11 * energy,
        wave=wave_amount * .34, phase=phase * .75,
    )
    out['antenna_right'] = dict(
        swing=26 * energy - 10 * math.sin(t * 7.2 - .45) * energy,
        pull=-6 * energy, bend=-12 * energy,
        wave=wave_amount * .30, phase=phase * .75 - .55,
        reference_phase=-.55,
    )


def bell(f, inflate=0, compress=0, lean=0, mouth_open=0):
    # Preserve plump jelly volume: clamp mantle & mouth sy >= 0.82 at all times.
    sx_m = max(-.14, min(.14, .054 * inflate + .042 * compress))
    sy_m = max(-.16, min(.14, .062 * inflate - .072 * compress))
    f.P.add('mantle', sx=sx_m, sy=sy_m, r=lean)
    f.P.add('dome', y=20 * inflate - 14 * compress)
    f.P.add('flank_left', x=-14 * inflate - 6 * compress)
    f.P.add('flank_right', x=14 * inflate + 6 * compress)
    f.P.add('skirt_middle', y=-9 * inflate + 12 * compress)
    mo_sy = max(-.16, min(.26, .16 * inflate - .09 * compress + .24 * mouth_open))
    mo_sx = max(-.10, min(.18, .06 * inflate + .12 * mouth_open))
    f.P.add('mouth', sx=mo_sx, sy=mo_sy)
    for i in range(6):
        f.P.add(f'skirt_{i}', y=(6 + 1.8 * math.sin(i)) * inflate - 7 * compress)


def swim(t):
    # Lush two-beat jellyfish propulsion pulse: deep slow intake -> brisk jet -> long glide.
    return key(t % 3.0,
               (0.00, 0.00), (.38, -.36), (.72, -.56), (1.06, 1.00),
               (1.32, .74), (1.96, .12), (2.52, -.16), (3.00, 0.00))


def snap(t, contact):
    return key(t, (0, 0), (contact - .17, 0), (contact, 1),
               (contact + .065, .92), (contact + .24, -.24), (contact + .44, 0))


def idle(t):
    f = Frame()
    stroke = swim(t)
    intake = max(0.0, -stroke)
    jet = max(0.0, stroke)

    # Graceful figure-8 buoyancy drift + unmistakable vertical jet thrust
    fig_x = 24 * cwave(t, 6.0, .8) + 8 * cwave(t, 3.0, .2)
    drift_y = 26 * cwave(t, 6.0) + 46 * stroke
    lean = 6.8 * cwave(t, 6.0, .45) + 1.8 * cwave(t, 3.0, 1.1)
    f.P.add('root', x=fig_x, y=drift_y, r=1.4 * cwave(t, 6.0, .65))
    bell(f, inflate=.75 * intake + .28 * cwave(t, 3.0),
         compress=.95 * jet, lean=lean, mouth_open=.14 * intake)

    # Bold sweeping sinusoidal 6-tentacle trailing ribbons (flare out on intake, stream tight on jet)
    out = f.extra.setdefault('curves', {})
    for i in range(6):
        lag = .09 + i * .038
        trail = swim(t - lag)
        side = (i - 2.5) / 2.5
        t_in = max(0.0, -trail)
        t_jet = max(0.0, trail)
        f.P.add(f'skirt_{i}', y=8 * cwave(t, 3.0, .5 + i * .4) - 9 * trail)
        out[f'tentacle_{i}'] = dict(
            swing=42 * cwave(t, 6.0, .25 + i * .58) + side * (56 * t_in - 34 * t_jet),
            pull=-52 * t_jet + 28 * t_in + 10 * cwave(t, 3.0, .45 + i * .42),
            bend=24 * cwave(t, 3.0, .75 + i * .52) + side * 22 * t_in,
            lift=10 * t_in + 6 * cwave(t, 3.0, i * .4),
            curl=12 * cwave(t, 3.0, 1.2 + i * .5),
            wave=17,
            phase=TAU * t / 3.0 - i * .60,
            reference_phase=-i * .60,
        )

    # Expressive asynchronous bobbing & tuning radio antennae
    tune_l = bump(t, 1.15, 1.48, 1.88) * math.sin(TAU * (t - 1.15) * 4.5)
    tune_r = bump(t, 3.95, 4.28, 4.68) * math.sin(TAU * (t - 3.95) * 4.5)
    out['antenna_left'] = dict(
        swing=24 * cwave(t, 3.0, .45) - 18 * stroke + 14 * tune_l,
        pull=8 * cwave(t, 3.0, .8) + 6 * intake,
        bend=15 * cwave(t, 3.0, 1.15) + 8 * tune_l,
        wave=5, phase=TAU * t / 3.0,
    )
    out['antenna_right'] = dict(
        swing=-26 * cwave(t, 3.0, .85) + 20 * stroke - 14 * tune_r,
        pull=9 * cwave(t, 3.0, 1.15) + 6 * intake,
        bend=-14 * cwave(t, 3.0, 1.4) - 8 * tune_r,
        wave=5, phase=TAU * t / 3.0 - .6, reference_phase=-.6,
    )

    # Gentle channel indicator breathing + curious glances & natural blinks
    f.P.add('channel_0', s=.022 * cwave(t, 3.0, .2))
    f.P.add('channel_1', s=.022 * cwave(t, 3.0, 1.4))
    glance = bump(t, 1.40, 1.90, 2.65) - .82 * bump(t, 3.35, 3.85, 4.55)
    for i in range(2):
        f.P.add(f'eye_{i}', x=-7.5 * glance, y=3.6 * glance)
    blink(f, t, 2.18)
    blink(f, t, 4.72, .72)
    return f


def gesture(t, beats, end, final_contact=None, amplify_contact=None):
    """Musical DJ/radio-bell beats; alternating ribbons carry each stroke to their tips."""
    f = Frame()
    h = sum(snap(t, c) for mask, c in beats if mask & 1)
    guard = sum(hold(t, c - .23, c - .035, c + .08, c + .37) for mask, c in beats if mask & 2)
    idle_bob = sum(bump(t, c - .18, c, c + .22) for mask, c in beats if mask == 0)
    both = sum(bump(t, c - .15, c, c + .24) for mask, c in beats if mask == 3)
    wind = sum(bump(t, c - .32, c - .17, c - .01) for mask, c in beats if mask & 1)
    finale = snap(t, final_contact) if final_contact is not None else 0
    charge = bump(t, final_contact - .32, final_contact - .13, final_contact) if final_contact else 0
    amp = snap(t, amplify_contact) if amplify_contact is not None else 0
    settle = 1 - ease(seg(t, end - .28, end))

    # Crisp bell inflation/compression + dramatic tilt on bass-drops & shield flares
    lean = (9.6 * h - 6.2 * wind - 5.2 * guard + 3.2 * both
            + 9.5 * finale - 5.5 * charge - 3.8 * amp
            + 3.6 * sum((1 if idx % 2 == 0 else -1) * bump(t, c - .18, c, c + .22)
                        for idx, (mask, c) in enumerate(beats) if mask == 0))
    bell(f,
         inflate=1.25 * guard + .75 * wind + .80 * charge + .32 * idle_bob + .55 * amp,
         compress=1.05 * h + 1.25 * finale + .28 * both,
         lean=lean,
         mouth_open=.75 * max(0.0, h) + .95 * max(0.0, finale) + .45 * max(0.0, amp))

    f.P.add('root',
            x=-50 * h + 22 * wind - 44 * finale + 16 * charge - 10 * amp,
            y=28 * guard - 18 * h + 22 * finale - 18 * charge + 26 * amp + 14 * idle_bob)

    energy_tot = .95 * h + 1.0 * guard + 1.2 * finale + .65 * amp + .35 * idle_bob
    curves(f, t, energy=energy_tot,
           wave_amount=14 * (abs(h) + guard + abs(finale) + .6 * abs(amp) + .3 * idle_bob),
           phase=t * 11.5)

    for i in range(6):
        side = (i - 2.5) / 2.5
        reach = (.88, .82, 1.0, .70, .85, 1.0)[i]
        whip = 0.0; coil = 0.0; flutter = 0.0; tap = 0.0
        for beat, (mask, c) in enumerate(beats):
            lag = .015 * (i // 2) + (.050 if i % 2 != beat % 2 else 0)
            if mask & 1:
                whip += snap(t - lag, c)
                flutter += kick(t, c + .04 + lag, 3.6, 8.2) * settle
            if mask & 2:
                coil += hold(t - lag, c - .23, c - .035, c + .08, c + .37)
            if mask == 0:
                tap += (1 if beat % 2 == 0 else -1) * bump(t - lag, c - .18, c, c + .22)
        ring = snap(t - .018 * i, final_contact) if final_contact else 0
        amp_i = snap(t - .015 * i, amplify_contact) if amplify_contact else 0
        params = f.extra['curves'][f'tentacle_{i}']
        params.update(
            swing=reach * (155 * whip - 42 * wind + 125 * ring - 28 * charge + 32 * tap) + side * (72 * coil + 44 * amp_i),
            pull=reach * (52 * coil + 28 * wind - 26 * whip + 32 * charge - 28 * ring + 22 * amp_i),
            bend=reach * (36 * whip + side * 38 * coil + 22 * flutter + 28 * ring),
            lift=22 * coil + 12 * amp_i,
            curl=18 * flutter + 12 * ring,
            wave=14 * (abs(whip) + coil + abs(ring) + .6 * abs(amp_i) + .35 * abs(tap)),
        )
        f.P.add(f'skirt_{i}', y=9 * coil - 8 * whip + 5 * flutter - 7 * ring + 6 * amp_i)

    # Channel indicator pulses per beat + amplify burst
    for index, (mask, c) in enumerate(beats):
        flash = bump(t, c - .13, c, c + .24) * (1.2 if mask == 3 else (1.0 if mask else .45))
        f.P.add(f'channel_{index % 2}', s=.055 * flash)
    if amplify_contact is not None:
        af = bump(t, amplify_contact - .11, amplify_contact, amplify_contact + .26)
        f.P.add('channel_0', s=.065 * af)
        f.P.add('channel_1', s=.065 * af)

    # Twin radio antennae converge during charge, whip & vibrate on hit/pulse/amplify
    for name, side, lag in [('antenna_left', -1, .04), ('antenna_right', 1, .075)]:
        spring = sum((1.10 if mask else .45) * kick(t, c + lag, 3.8, 6.2) for mask, c in beats)
        if final_contact:
            spring += 1.25 * kick(t, final_contact + lag, 4.2, 6.0)
        if amplify_contact:
            spring += 1.15 * kick(t, amplify_contact + lag * .5, 5.4, 5.8)
        pinch = -side * (16 * wind + 18 * charge)
        fan = side * (32 * guard + 28 * max(0.0, amp))
        f.extra['curves'][name]['swing'] += side * 22 * spring * settle + pinch + fan
        f.extra['curves'][name]['bend'] += side * 10 * spring * settle + .35 * fan
    return f


def playback(t, first, second):
    f = gesture(t, ((first, .50), (second, 1.00)), 2.3, final_contact=1.55, amplify_contact=1.82)
    # Eyes glance energetically into the finale & wink/blink on recovery
    focus = bump(t, 1.32, 1.55, 1.88)
    for i in range(2):
        f.P.add(f'eye_{i}', x=-5.5 * focus, y=2.5 * bump(t, 1.68, 1.82, 2.08))
    if second:
        blink(f, t, 1.92, .72)
    else:
        blink(f, t, 1.96, .42)
    return f


def attack(t):
    # Big leaning-back bell charge -> snappy forward sonic pulse lunge @0.48
    f = Frame()
    wind = hold(t, 0, .20, .28, .41)
    hit = key(t, (0, 0), (.28, 0), (.48, 1), (.53, .97), (.76, -.24), (1.02, .06), (1.20, 0))
    settle = 1 - ease(seg(t, .94, 1.20))

    bell(f, inflate=1.10 * wind, compress=1.25 * max(0.0, hit) - .3 * max(0.0, -hit),
         lean=-8.5 * wind + 12.8 * hit, mouth_open=1.0 * max(0.0, hit))
    f.P.add('root', x=28 * wind - 66 * hit, y=14 * wind - 18 * hit)

    curves(f, t, energy=1.15 * hit - .4 * wind, wave_amount=16 * (abs(hit) + .5 * wind), phase=t * 13)
    for i in range(6):
        side = (i - 2.5) / 2.5
        reach = (.90, .84, 1.0, .74, .88, 1.0)[i]
        lag = .018 * i
        whip = key(t - lag, (0, 0), (.27, 0), (.46, 1), (.52, .94), (.76, -.28), (1.06, 0))
        flut = kick(t, .50 + lag, 4.0, 7.2) * settle
        f.extra['curves'][f'tentacle_{i}'].update(
            swing=reach * (-48 * wind + 158 * whip + 26 * flut) - side * 22 * wind,
            pull=reach * (36 * wind - 34 * whip),
            bend=reach * (-22 * wind + 36 * whip + 18 * flut),
            lift=14 * wind,
            curl=15 * flut,
            wave=14 * (abs(whip) + .45 * wind),
        )
        f.P.add(f'skirt_{i}', y=8 * wind - 10 * whip)

    # Antennae draw gently together on charge, then vibrate outward with sonic kick!
    for name, side, lag in [('antenna_left', -1, .02), ('antenna_right', 1, .05)]:
        vib = kick(t, .48 + lag, 6.2, 6.4) * settle
        f.extra['curves'][name].update(
            swing=-side * 22 * wind + side * (36 * hit + 24 * vib),
            pull=12 * wind - 10 * hit,
            bend=-side * 11 * wind + side * (15 * hit + 11 * vib),
            wave=6 * max(0.0, hit), phase=t * 15,
        )
    flash = bump(t, .36, .48, .74)
    f.P.add('channel_0', s=.065 * flash)
    f.P.add('channel_1', s=.065 * flash)
    for i in range(2):
        f.P.add(f'eye_{i}', x=-6 * max(0.0, hit))
    blink(f, t, .42, .38)
    return f


def cast(t):
    # Rising domed broadcast stance expanding skirt & all 6 tentacles into an umbrella shield @0.50
    f = Frame()
    dip = bump(t, 0, .16, .34)
    dome_up = hold(t, .16, .46, .66, 1.18)
    pulse = bump(t, .38, .50, .74)
    settle = 1 - ease(seg(t, 1.08, 1.35))

    bell(f, inflate=1.45 * dome_up + .35 * pulse, compress=.65 * dip,
         lean=-2.5 * dome_up + 1.8 * math.sin(t * 9) * pulse, mouth_open=.35 * pulse)
    f.P.add('root', y=-16 * dip + 48 * dome_up + 10 * pulse)

    out = f.extra.setdefault('curves', {})
    for i in range(6):
        side = (i - 2.5) / 2.5
        lag = .018 * abs(i - 2.5)
        open_u = hold(t - lag, .18, .48, .66, 1.20)
        vib = kick(t, .50 + lag, 3.6, 6.8) * settle
        out[f'tentacle_{i}'] = dict(
            swing=side * (108 * open_u + 24 * pulse + 18 * vib),
            pull=48 * open_u - 16 * dip + 12 * pulse,
            bend=side * (48 * open_u + 14 * vib),
            lift=28 * open_u,
            curl=14 * open_u,
            wave=12 * (open_u + .4 * dip),
            phase=t * 9.5 - i * .55, reference_phase=-i * .55,
            bulk=.55 * open_u,
        )
        f.P.add(f'skirt_{i}', y=12 * open_u - 5 * dip)

    for name, side in [('antenna_left', -1), ('antenna_right', 1)]:
        vib = kick(t, .50, 4.8, 6.2) * settle
        out[name] = dict(
            swing=side * (44 * dome_up + 26 * vib),
            pull=18 * dome_up,
            bend=side * (20 * dome_up + 10 * vib),
            wave=6 * dome_up, phase=t * 12,
        )
    for i in range(2):
        f.P.add(f'eye_{i}', sy=.08 * dome_up, y=3 * dome_up)
        f.P.add(f'channel_{i}', s=.06 * (dome_up + .4 * pulse))
    return f


def power_up(t):
    # DECOUPLED from cast! Energetic radio tuning-in oscillation peaking with twin antenna ping @0.50
    f = Frame()
    scan = bump(t, 0, .24, .48) * math.sin(TAU * t * 6.5)
    lock = key(t, (0, 0), (.34, -.12), (.50, 1), (.62, .94), (.96, -.12), (1.35, 0))
    settle = 1 - ease(seg(t, 1.05, 1.35))

    bell(f, inflate=.95 * max(0.0, lock) + .35 * bump(t, 0, .26, .48),
         compress=.45 * bump(t, .30, .38, .48),
         lean=7.5 * scan - 3.2 * lock, mouth_open=.55 * bump(t, .44, .54, .82))
    f.P.add('root', x=16 * scan, y=-12 * bump(t, .24, .37, .48) + 56 * lock)

    out = f.extra.setdefault('curves', {})
    for i in range(6):
        side = (i - 2.5) / 2.5
        alt = 1 if i % 2 == 0 else -1
        ping = kick(t, .50 + i * .018, 4.2, 5.8) * settle
        out[f'tentacle_{i}'] = dict(
            swing=-38 * scan + side * (62 * lock) + alt * 28 * ping,
            pull=-36 * max(0.0, lock) + 24 * bump(t, .22, .38, .50),
            bend=-26 * scan + side * 28 * lock + 18 * ping,
            lift=16 * max(0.0, lock),
            curl=16 * ping,
            wave=18 * (bump(t, .05, .50, 1.18)),
            phase=t * 14 - i * .6, reference_phase=-i * .6,
            bulk=.45 * max(0.0, lock),
        )
        f.P.add(f'skirt_{i}', y=8 * lock + 4 * alt * scan)

    # Alternating tuning dips -> sharp synchronized twin antenna ping @0.50!
    for name, side in [('antenna_left', -1), ('antenna_right', 1)]:
        ping = kick(t, .50, 6.8, 5.2) * settle
        out[name] = dict(
            swing=side * (26 * scan + 42 * lock + 36 * ping),
            pull=side * 16 * scan + 22 * lock,
            bend=side * (18 * scan + 16 * lock + 18 * ping),
            wave=9 * max(0.0, lock), phase=t * 16,
        )
    f.P.add('channel_0', s=.085 * bump(t, .36, .50, .86))
    f.P.add('channel_1', s=.085 * bump(t, .46, .62, .98))
    blink(f, t, .46, .32)
    return f


def hurt(t):
    # Squishy floating jelly knockback tilt (lean -14.5 deg), flailing tangled whip-lag, squinted blink
    f = Frame()
    h = key(t, (0, 0), (.068, 1), (.14, .78), (.31, -.22), (.48, .06), (.62, 0))
    settle = 1 - ease(seg(t, .46, .62))
    bell(f, compress=1.35 * max(0.0, h), inflate=.55 * max(0.0, -h),
         lean=-14.5 * h, mouth_open=.45 * max(0.0, h))
    f.P.add('root', x=62 * h, y=16 * h)

    curves(f, t, swing=110 * h, pull=-28 * h, energy=-1.15 * h,
           wave_amount=16 * abs(h), phase=t * 16, bend=-32 * h)
    for i in range(6):
        lag = .016 * i
        recoil = key(t, (0, 0), (.085 + lag, 1), (.20 + lag, .48), (.38 + lag, -.26), (.62, 0))
        tangle = (1 if i % 2 == 0 else -1) * 22 * kick(t, .08 + lag, 5.2, 6.8) * settle
        f.extra['curves'][f'tentacle_{i}'].update(
            swing=-96 * recoil + tangle,
            pull=-22 * recoil + 14 * abs(recoil),
            bend=-28 * recoil + .45 * tangle,
            curl=14 * recoil,
            wave=14 * abs(recoil),
        )
    for name, side in [('antenna_left', -1), ('antenna_right', 1)]:
        quiv = kick(t, .05, 6.5, 6.5) * settle
        f.extra['curves'][name].update(
            swing=side * (16 * h + 12 * quiv),
            pull=-14 * h,
            bend=side * (7 * h + 6 * quiv),
        )
    blink(f, t, .01, .95)
    return f


# Verified zero-fold floor-drape offsets aligned with each tentacle's natural curvature.
# Combined with root tilt r=+19 deg and mantle lean=+8.5 deg (total ~27.5 deg crooked side-slump!),
# the jellyfish drifts down and settles low across y=0 with silk-like pooled ribbons & 0 folds!
DRAPE_SPEC = (
    # (swing, pull, bend, lift, curl)
    (-54,  82, -7, -10, 4),   # tentacle_0 (natural left curve fans outward-left)
    (-52, 108, -6, -10, 4),   # tentacle_1
    ( 92, 166, 11, -10, 6),   # tentacle_2 (longest center pools gracefully right)
    ( 52,  82,  6, -10, 4),   # tentacle_3
    ( 66,  62,  7, -10, 4),   # tentacle_4
    ( 54,  82,  6, -10, 4),   # tentacle_5 (natural right curve sweeps outward-right)
)


def collapsed(f, h):
    # Plump deflated crooked bell (mantle sy >= 0.85, mouth sy >= 0.84 -> NO pancake!)
    bell(f, compress=1.85 * h, lean=8.5 * h)
    # Compensate root x for +19 deg CCW pivot rotation around (0,0) so slumped bell centers near origin
    f.P.add('root', y=-215 * h, x=195 * h, r=19.0 * h)
    f.P.add('dome', y=-18 * h)
    f.P.add('skirt_middle', y=10 * h)

    out = f.extra.setdefault('curves', {})
    for i, (sw, pu, bd, lf, cu) in enumerate(DRAPE_SPEC):
        out[f'tentacle_{i}'] = dict(
            swing=sw * h, pull=pu * h, bend=bd * h,
            lift=lf * h, curl=cu * h, wave=0,
        )
    # Twin radio antennae droop heavily downward along their natural stems (0 folds!)
    out['antenna_left'] = dict(swing=-76 * h, pull=-96 * h, bend=-18 * h)
    out['antenna_right'] = dict(swing=76 * h, pull=-96 * h, bend=18 * h)
    for i in range(2):
        f.P.add(f'eye_{i}_lid', sy=-.95 * h)
    # Powered-down dim desaturated cool tint
    f.tint = (1.0 - .32 * h, 1.0 - .28 * h, 1.0 - .22 * h, 1.0)


def die(t):
    f = Frame()
    # Static-shock fizzle spasm (0..0.34s) -> lazy tilted drift settling onto floor @1.45s
    fizzle = bump(t, 0, .14, .38)
    zap = math.sin(TAU * t * 11.0) * fizzle
    h = ease(seg(t, .22, 1.45))
    collapsed(f, h)

    # Lazy underwater S-sway during descent + soft jelly landing wobble after 1.45s
    descent = bump(t, .24, .84, 1.45)
    land = kick(t, 1.45, 2.8, 5.4) * (1 - ease(seg(t, 1.78, 2.0)))
    f.P.add('root', x=26 * math.sin(TAU * t * 1.1) * descent + 10 * zap,
            y=18 * bump(t, 0, .12, .28) - 10 * bump(t, 1.32, 1.47, 1.72),
            r=2.8 * land)
    f.P.add('mantle', r=-7.5 * fizzle + 4.2 * zap + 3.2 * land)
    f.P.add('skirt_middle', y=-10 * bump(t, 1.28, 1.48, 1.88))

    # Antenna fizzle buzz during initial shock (gentle amplitude -> zero folds)
    f.extra['curves']['antenna_left']['swing'] += -18 * zap
    f.extra['curves']['antenna_right']['swing'] += 18 * zap
    # Lagged ribbon pooling as tentacles drape down right after bell settles
    for i, (sw, pu, bd, lf, cu) in enumerate(DRAPE_SPEC):
        t_lag = ease(seg(t, .30 + i * .035, 1.56 + i * .045))
        p = f.extra['curves'][f'tentacle_{i}']
        p['swing'] += sw * (t_lag - h) * .45 + 12 * zap
        p['wave'] = 10 * (fizzle + .45 * descent)
        p['phase'] = t * 10 - i * .55
        p['reference_phase'] = -i * .55
    return f


def revive(t):
    f = Frame()
    # Power back on cleanly from exact collapsed(f, 1.0) pose with twin propulsion rise
    h = 1 - ease(seg(t, .18, 1.58))
    collapsed(f, h)
    wake = bump(t, .08, .26, .52) * math.sin(TAU * t * 7.5)
    jet = bump(t, .68, 1.22, 1.76)
    f.P.add('root', y=42 * jet, x=8 * wake)
    f.P.add('mantle', r=3.5 * wake - 4.0 * bump(t, .45, .88, 1.35))
    bell(f, inflate=.55 * bump(t, .42, .72, 1.05), compress=.55 * bump(t, .92, 1.22, 1.62))
    for i in range(2):
        f.P.add(f'channel_{i}', s=.05 * bump(t, .20, .55, 1.05))
    return f


def summon(t):
    f = Frame()
    # Graceful descent from above -> braking umbrella puff overshoot -> buoyant settle
    h = 1 - ease(seg(t, 0, 1.18))
    brake = bump(t, .52, .86, 1.42)
    settle = kick(t, .66, 2.0, 3.8) * (1 - ease(seg(t, 1.32, 1.65)))
    bell(f, compress=1.05 * h, inflate=.95 * brake + .35 * max(0.0, settle),
         lean=5.5 * h - 3.5 * settle)
    f.P.add('root', y=118 * h - 22 * brake + 18 * settle, x=14 * h)
    out = f.extra.setdefault('curves', {})
    for i in range(6):
        side = (i - 2.5) / 2.5
        out[f'tentacle_{i}'] = dict(
            swing=-28 * h + side * 68 * brake + 24 * settle,
            pull=42 * h + 26 * brake,
            bend=side * 34 * brake + 16 * settle,
            lift=18 * brake,
            wave=14 * bump(t, .35, .85, 1.48),
            phase=t * 9.5 - i * .55, reference_phase=-i * .55,
        )
    out['antenna_left'] = dict(swing=-24 * h - 24 * brake, pull=10 * h + 8 * brake, bend=-12 * brake)
    out['antenna_right'] = dict(swing=24 * h + 24 * brake, pull=10 * h + 8 * brake, bend=12 * brake)
    blink(f, t, 1.08, .55)
    return f


FUNCS = {n: globals()['idle' if n == 'idle_loop' else n] for n in list(ANIMS)[:8]}
for a in range(4):
    for b in range(4):
        FUNCS[f'playback_{a}_{b}'] = partial(playback, first=a, second=b)
