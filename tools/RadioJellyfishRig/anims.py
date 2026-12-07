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
    # Strict volume discipline: |mantle sx-1|, |mantle sy-1| <= 0.056 (< 0.06), mouth sy >= 0.87.
    # Expressive bell breathing rides on dome, flanks, skirt_middle & skirt_0..5 instead of stretch.
    sx_m = max(-.056, min(.056, .034 * inflate + .026 * compress))
    sy_m = max(-.056, min(.056, .036 * inflate - .038 * compress))
    f.P.add('mantle', sx=sx_m, sy=sy_m, r=lean)
    f.P.add('dome', y=22 * inflate - 16 * compress)
    f.P.add('flank_left', x=-16 * inflate - 8 * compress)
    f.P.add('flank_right', x=16 * inflate + 8 * compress)
    f.P.add('skirt_middle', y=-10 * inflate + 13 * compress)
    mo_sy = max(-.12, min(.22, .14 * inflate - .065 * compress + .22 * mouth_open))
    mo_sx = max(-.09, min(.16, .05 * inflate + .11 * mouth_open))
    f.P.add('mouth', sx=mo_sx, sy=mo_sy)
    for i in range(6):
        f.P.add(f'skirt_{i}', y=(6.5 + 1.8 * math.sin(i)) * inflate - 7.5 * compress)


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
        swing=-16 * cwave(t, 3.0, .85) + 14 * stroke - 10 * tune_r,
        pull=7 * cwave(t, 3.0, 1.15) + 5 * intake,
        bend=-10 * cwave(t, 3.0, 1.4) - 6 * tune_r,
        wave=4, phase=TAU * t / 3.0 - .6, reference_phase=-.6,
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
         lean=-8.0 * wind + 11.5 * hit, mouth_open=1.0 * max(0.0, hit))
    f.P.add('root', x=17 * wind - 40 * hit, y=13 * wind - 16 * hit)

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
        scan_g = 22 if side < 0 else 15
        bend_g = 15 if side < 0 else 10
        out[name] = dict(
            swing=side * (scan_g * scan + 36 * lock + 28 * ping),
            pull=side * 10 * scan + 16 * lock,
            bend=side * (bend_g * scan + 14 * lock + 14 * ping),
            wave=7 * max(0.0, lock), phase=t * 16,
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


# V3 Upright parachute-sink & balanced seafloor drape specs (zero triangle flips!).
# Each entry: (sock_r, sock_x, sock_y, swing, pull, bend, lift, curl)
# Socket pivots tuck roots gently under the painted skirt so no square edge ever peeks out.
DRAG_SPEC = (
    # Beat 2 (0.42-1.38s): All 6 ribbons flare gracefully UPWARD & OUTWARD in abyssal water drag
    (-28.0,  16.0, 20.0, -60.0,  72.0,  -8.0, 16.0,  8.0),  # tentacle_0 (wide up-left)
    (-20.0,  10.0, 16.0, -56.0,  94.0,  -6.0, 14.0,  7.0),  # tentacle_1 (up-left)
    ( 10.0,  -4.0, 14.0,  54.0, 138.0,   6.0, 14.0,  6.0),  # tentacle_2 (glides smoothly right, never dips < 0!)
    ( 20.0,  -8.0, 16.0,  54.0,  88.0,   7.0, 14.0,  7.0),  # tentacle_3 (up-right)
    ( 24.0, -12.0, 18.0,  56.0,  66.0,   6.0, 14.0,  7.0),  # tentacle_4 (up-right)
    ( 28.0, -16.0, 20.0,  56.0,  74.0,   8.0, 16.0,  8.0),  # tentacle_5 (wide up-right)
)

DRAPE_SPEC = (
    # Beat 3 (1.45-2.00s): Balanced floor-drape curling gracefully outward in BOTH directions on y=0
    (-22.0,  12.0, 16.0, -54.0,  68.0,  -6.0, -10.0, 4.0),  # tentacle_0 -> drapes left (0 flips!)
    (-16.0,   8.0, 14.0, -54.0,  94.0,  -5.0, -10.0, 4.0),  # tentacle_1 -> drapes left (0 flips!)
    ( 17.0,  -8.0, 15.0,  92.0, 156.0,  10.0, -10.0, 6.0),  # tentacle_2 -> drapes center-right on y=0 (0 flips!)
    ( 16.0,  -7.0, 14.0,  52.0,  82.0,   6.0, -10.0, 4.0),  # tentacle_3 -> drapes right (0 flips!)
    ( 20.0, -10.0, 15.0,  58.0,  60.0,   6.0, -10.0, 4.0),  # tentacle_4 -> drapes right (0 flips!)
    ( 24.0, -13.0, 16.0,  54.0,  72.0,   6.0, -10.0, 4.0),  # tentacle_5 -> drapes far right (0 flips!)
)

# Asymmetric broken rabbit-ear aerial end states (left low crooked down-left, right kinked higher right!)
ANTENNA_LEFT_DEAD = (48.0, 12.0, -14.0, -70.0, -86.0, -18.0)    # sock_r, sx, sy, swing, pull, bend
ANTENNA_RIGHT_DEAD = (-4.0, -2.0, -4.0, 72.0, -52.0, 22.0)
DEAD_TINT = (0.66, 0.70, 0.76, 1.0)
DEAD_ROOT_X = 2.0
DEAD_ROOT_Y = -256.0
DEAD_ROOT_R = -1.2     # |root r| <= 4 deg -> UPRIGHT balanced seafloor rest!
DEAD_MANTLE_R = 1.6    # |mantle r| <= 4 deg -> ZERO tipped cardboard block!

# Per-slot RGBA flicker & staggered vacuum-tube blowout (applied to die & revive only!)
CHANNEL_RGBA_DIE = {
    'channel_0': [
        (0.00, 'ffffffff'),
        (0.05, 'fff6d6ff'),
        (0.08, '424a52ff'),
        (0.11, 'fff0c4ff'),
        (0.14, '343c44ff'),
        (0.18, 'dcd0b0ff'),
        (0.22, 'fff8dcff'),
        (0.25, '2e363eff'),
        (0.28, 'ffe8a8ff'),
        (0.31, '3c444cff'),
        (0.34, 'fffbe6ff'),  # final bright spark before filament snaps
        (0.38, '222a30ff'),  # channel_0 blown out dark @0.38s
        (2.00, '222a30ff'),
    ],
    'channel_1': [
        (0.00, 'ffffffff'),
        (0.04, '9c9482ff'),  # out-of-sync dip while channel_0 spikes
        (0.07, 'fff4c8ff'),
        (0.12, 'fff2ceff'),
        (0.16, '404850ff'),
        (0.20, 'ffe8b4ff'),
        (0.24, 'd2c29eff'),
        (0.27, '363e46ff'),
        (0.30, 'fff6d4ff'),
        (0.35, '4c545cff'),
        (0.40, 'e4d0a0ff'),  # still faintly alive after channel_0 dies!
        (0.49, '9a8e74ff'),  # dimming during upright parachute drop
        (0.56, '3a424aff'),
        (0.62, 'd8c090ff'),  # weak sputter #1
        (0.69, '303840ff'),
        (0.78, 'a29072ff'),  # weak sputter #2 (dimmer)
        (0.86, '222a30ff'),  # channel_1 blown out dark @0.86s
        (2.00, '222a30ff'),
    ],
}

CHANNEL_RGBA_REVIVE = {
    'channel_0': [
        (0.00, '222a30ff'),  # exact match to die(2.00s)
        (0.22, '222a30ff'),
        (0.30, '6a523aff'),  # filament glow ember
        (0.36, '3c3634ff'),  # brief warm-up flicker
        (0.44, 'd8b47cff'),
        (0.54, 'ffe6b4ff'),  # warm tube ignition
        (0.72, 'ffffffff'),
        (1.80, 'ffffffff'),
    ],
    'channel_1': [
        (0.00, '222a30ff'),  # exact match to die(2.00s)
        (0.46, '222a30ff'),
        (0.56, '664e38ff'),  # staggered tube #2 warm-up
        (0.62, '3a3432ff'),
        (0.72, 'd2ae78ff'),
        (0.84, 'ffe6b8ff'),
        (1.04, 'ffffffff'),
        (1.80, 'ffffffff'),
    ],
}


def _rgba_keys(pairs):
    out = []
    for t, col in pairs:
        k = {'color': col}
        if t > 0:
            k['time'] = round(t, 4)
        out.append(k)
    return out


def apply_slot_rgba(skel_data):
    """Inject reproducible per-slot indicator flicker/blowout timelines into die & revive only."""
    for clip_name, spec in (('die', CHANNEL_RGBA_DIE), ('revive', CHANNEL_RGBA_REVIVE)):
        ad = skel_data.get('animations', {}).get(clip_name)
        if not ad:
            continue
        slots = ad.setdefault('slots', {})
        for slot_name, pairs in spec.items():
            slots[slot_name] = {'rgba': _rgba_keys(pairs)}
    return skel_data


def _blend_curve(out, name, f, w_drag, w_drape, drag_row, drape_row, extra_sw=0.0, extra_pu=0.0,
                 extra_bd=0.0, extra_wave=0.0, phase=0.0, ref_phase=0.0):
    sr = w_drag * drag_row[0] + w_drape * drape_row[0]
    sx = w_drag * drag_row[1] + w_drape * drape_row[1]
    sy = w_drag * drag_row[2] + w_drape * drape_row[2]
    f.P.add(name + '_socket', r=sr, x=sx, y=sy)
    out[name] = dict(
        swing=w_drag * drag_row[3] + w_drape * drape_row[3] + extra_sw,
        pull=w_drag * drag_row[4] + w_drape * drape_row[4] + extra_pu,
        bend=w_drag * drag_row[5] + w_drape * drape_row[5] + extra_bd,
        lift=w_drag * drag_row[6] + w_drape * drape_row[6],
        curl=w_drag * drag_row[7] + w_drape * drape_row[7],
        wave=extra_wave,
        phase=phase,
        reference_phase=ref_phase,
    )


def collapsed(f, h):
    """Exact upright balanced seafloor-slump end state (die@2.00s == revive@0.00s)."""
    bell(f, compress=1.28 * h, lean=DEAD_MANTLE_R * h)
    f.P.add('root', x=DEAD_ROOT_X * h, y=DEAD_ROOT_Y * h, r=DEAD_ROOT_R * h)
    f.P.add('dome', y=-20 * h)
    f.P.add('flank_left', x=-12 * h)
    f.P.add('flank_right', x=12 * h)
    f.P.add('skirt_middle', y=9 * h)

    out = f.extra.setdefault('curves', {})
    for i, row in enumerate(DRAPE_SPEC):
        _blend_curve(out, f'tentacle_{i}', f, 0.0, h, DRAG_SPEC[i], row, ref_phase=-i * .55)

    for name, arow in (('antenna_left', ANTENNA_LEFT_DEAD), ('antenna_right', ANTENNA_RIGHT_DEAD)):
        f.P.add(name + '_socket', r=arow[0] * h, x=arow[1] * h, y=arow[2] * h)
        out[name] = dict(swing=arow[3] * h, pull=arow[4] * h, bend=arow[5] * h)

    for i in range(2):
        f.P.add(f'eye_{i}_lid', sy=-.95 * h)
    f.tint = (
        1.0 + (DEAD_TINT[0] - 1.0) * h,
        1.0 + (DEAD_TINT[1] - 1.0) * h,
        1.0 + (DEAD_TINT[2] - 1.0) * h,
        1.0,
    )


def die(t):
    """V3 signature death (2.00s, bell_settles@1.45s):
    Beat 1 (0.00-0.44s): Retro vacuum-tube radio short-circuit (22Hz static buzz @0.06s & @0.26s,
                         out-of-sync channel_0/1 flicker & blowout, speaker cough, broken rabbit ears).
    Beat 2 (0.42-1.38s): True upright parachute sink (root dx <= 38px, gentle ±14px sway, |r| <= 4.5 deg)
                         with all 6 tentacles & skirts sweeping gracefully UPWARD/OUTWARD in water drag.
    Beat 3 (1.34-1.76s): Soft balanced gelatinous touchdown on y=0 (mantle |ds| <= 0.056, end |r| <= 1.6 deg),
                         staggered floor drape in BOTH directions, async CRT eye closure (1.12s, 1.34s),
                         1 faint final right-antenna wire spring @1.62s.
    """
    f = Frame()
    # Beat 1: two crisp 22 Hz micro-glitch static bursts @0.06s & @0.26s
    burst1 = bump(t, 0.01, 0.075, 0.16)
    burst2 = bump(t, 0.19, 0.27, 0.39)
    glitch_env = burst1 + 1.15 * burst2
    buzz = math.sin(TAU * 22.0 * t) * glitch_env

    # Beat 2: smooth upright descent starting ~0.42s, settling softly at bell_settles @1.45s
    sink = ease(seg(t, 0.42, 1.44))
    descent = bump(t, 0.42, 0.92, 1.44)
    # Soft damped gelatinous touchdown ripple at 1.45s (strictly 0 by t=1.96s)
    touch_env = 1.0 - ease(seg(t, 1.80, 1.98))
    touch = bump(t, 1.34, 1.47, 1.72)
    jelly_wob = kick(t, 1.45, 2.6, 5.2) * touch_env

    # Root trajectory: stays compact & UPRIGHT (dx <= 34px, end r = -1.2 deg!)
    pendulum_x = 13.5 * math.sin(TAU * (t - 0.42) * 0.98) * descent
    root_x = DEAD_ROOT_X * sink + pendulum_x + 4.4 * buzz
    root_y = (DEAD_ROOT_Y * sink
              + 8.0 * bump(t, 0.02, 0.14, 0.36)
              - 9.0 * touch
              + 3.5 * jelly_wob)
    root_r = DEAD_ROOT_R * sink + 2.8 * math.sin(TAU * (t - 0.42) * 0.98 - 0.4) * descent + 1.4 * jelly_wob
    f.P.add('root', x=root_x, y=root_y, r=root_r)

    # Balanced soft bell slump (mantle |sx-1|, |sy-1| <= 0.056 clamped inside bell()!)
    mantle_r = (DEAD_MANTLE_R * sink
                + 2.4 * buzz
                - 3.4 * math.sin(TAU * (t - 0.42) * 0.98 - 0.7) * descent
                + 1.8 * jelly_wob)
    cough = 0.65 * burst1 + 0.80 * burst2
    comp_h = 1.28 * ease(seg(t, 1.24, 1.56)) + 0.35 * touch
    inf_h = 0.52 * descent + 0.25 * bump(t, 1.40, 1.52, 1.74)
    bell(f, inflate=inf_h, compress=comp_h, lean=mantle_r, mouth_open=cough)

    # Extra organic dome/flank gelatinous relaxation on touchdown (zero mantle stretch!)
    slump_end = ease(seg(t, 1.26, 1.62))
    f.P.add('dome', y=-20.0 * slump_end + 10.0 * descent - 8.0 * touch)
    f.P.add('flank_left', x=-12.0 * slump_end - 9.0 * touch - 5.0 * descent)
    f.P.add('flank_right', x=12.0 * slump_end + 9.0 * touch + 5.0 * descent)
    f.P.add('skirt_middle', y=9.0 * slump_end + 8.0 * descent - 6.0 * touch)

    # Channel lens micro-crackle twitches synced to blowout sparks (0.34s & 0.62/0.78s)
    ch0_pop = 0.036 * bump(t, 0.04, 0.075, 0.13) + 0.042 * bump(t, 0.30, 0.34, 0.39)
    ch1_pop = (0.032 * bump(t, 0.06, 0.10, 0.16)
               + 0.034 * bump(t, 0.26, 0.30, 0.36)
               + 0.024 * bump(t, 0.59, 0.625, 0.67)
               + 0.018 * bump(t, 0.75, 0.785, 0.84))
    f.P.add('channel_0', s=ch0_pop, x=1.8 * buzz)
    f.P.add('channel_1', s=ch1_pop, x=-1.8 * buzz)

    # 6 tentacles: static quiver -> upward/outward parachute water drag -> staggered seafloor drape
    out = f.extra.setdefault('curves', {})
    # Staggered settling order (outer & center ribbons land slightly offset for organic silk layering)
    stagger = (0.00, 0.045, 0.085, 0.060, 0.025, 0.070)
    for i in range(6):
        lag = stagger[i]
        # Upward water-drag peaks mid-descent (~0.92s) then smoothly turns into floor drape
        w_drag = bump(t, 0.38 + lag * 0.4, 0.94 + lag * 0.3, 1.48 + lag)
        w_drape = ease(seg(t, 1.18 + lag, 1.68 + lag))
        # Ensure clean normalization so curve never overshoots combined drag+drape limit
        tot_w = w_drag + w_drape
        if tot_w > 1.0:
            w_drag = 1.0 - w_drape
        sway_trail = -10.0 * math.sin(TAU * (t - 0.42) * 0.98 - 0.6 - i * 0.22) * descent
        side = -1.0 if i < 3 else 1.0
        ripple_settle = side * 10.0 * bump(t, 1.40 + lag, 1.54 + lag, 1.78 + lag)
        _blend_curve(
            out, f'tentacle_{i}', f, w_drag, w_drape, DRAG_SPEC[i], DRAPE_SPEC[i],
            extra_sw=sway_trail + 6.5 * buzz + ripple_settle,
            extra_wave=7.5 * (glitch_env + 0.55 * descent) * (1.0 - w_drape),
            phase=t * 9.0 - i * .55,
            ref_phase=-i * .55,
        )
        f.P.add(f'skirt_{i}', y=12.0 * w_drag + 4.5 * bump(t, 1.38 + lag, 1.50 + lag, 1.72 + lag))

    # Twin rabbit-ear antennae snap asymmetrically bent during short-circuit & droop on touchdown
    al_snap = ease(seg(t, 0.18, 0.46))
    al_droop = ease(seg(t, 0.46, 1.58))
    al_h = 0.56 * al_snap + 0.44 * al_droop
    al_twang = kick(t, 0.26, 6.2, 7.0) * (1.0 - ease(seg(t, 0.68, 0.96)))
    al = ANTENNA_LEFT_DEAD
    f.P.add('antenna_left_socket', r=al[0] * al_h + 7.5 * al_twang, x=al[1] * al_h, y=al[2] * al_h)
    out['antenna_left'] = dict(
        swing=al[3] * al_h - 10.0 * buzz + 6.0 * al_twang,
        pull=al[4] * al_h,
        bend=al[5] * al_h,
    )

    # Right antenna snaps later @0.30s at a higher crooked angle + 1 faint final wire-spring @1.62s!
    ar_snap = ease(seg(t, 0.26, 0.54))
    ar_droop = ease(seg(t, 0.54, 1.56))
    ar_h = 0.48 * ar_snap + 0.52 * ar_droop
    ar_twang = kick(t, 0.34, 5.8, 6.6) * (1.0 - ease(seg(t, 0.78, 1.05)))
    ar_final_spring = kick(t, 1.60, 4.5, 9.5) * (1.0 - ease(seg(t, 1.84, 1.98)))
    ar = ANTENNA_RIGHT_DEAD
    f.P.add('antenna_right_socket',
            r=ar[0] * ar_h - 6.5 * ar_twang + 4.2 * ar_final_spring,
            x=ar[1] * ar_h, y=ar[2] * ar_h)
    out['antenna_right'] = dict(
        swing=ar[3] * ar_h + 8.0 * buzz - 5.0 * ar_twang + 4.0 * ar_final_spring,
        pull=ar[4] * ar_h,
        bend=ar[5] * ar_h,
    )

    # Eyes shut asynchronously like dimming CRT tubes (eye_0 @1.12s, eye_1 @1.34s)
    shut_0 = ease(seg(t, 0.96, 1.16))
    shut_1 = ease(seg(t, 1.18, 1.38))
    flinch = 0.45 * burst1 + 0.35 * burst2
    f.P.add('eye_0_lid', sy=-0.95 * max(shut_0, flinch * (1.0 - shut_0)))
    f.P.add('eye_1_lid', sy=-0.95 * max(shut_1, flinch * 0.85 * (1.0 - shut_1)))

    # Powered-down dim radio-slate tint (channel_0 & channel_1 get dedicated RGBA curves via apply_slot_rgba)
    tint_h = ease(seg(t, 0.36, 1.50))
    f.tint = (
        1.0 + (DEAD_TINT[0] - 1.0) * tint_h,
        1.0 + (DEAD_TINT[1] - 1.0) * tint_h,
        1.0 + (DEAD_TINT[2] - 1.0) * tint_h,
        1.0,
    )
    return f


def revive(t):
    """Exact match to die(2.00s) at t=0, with warm staggered channel_0 -> channel_1 tube warm-up ignition."""
    f = Frame()
    h = 1.0 - ease(seg(t, 0.24, 1.60))
    collapsed(f, h)

    # Gentle electric warm-up hum + twin propulsion swim back upright
    wake = bump(t, 0.20, 0.44, 0.72) * math.sin(TAU * t * 7.5)
    jet = bump(t, 0.72, 1.24, 1.76)
    f.P.add('root', y=36 * jet, x=6 * wake)
    f.P.add('mantle', r=2.4 * wake - 2.6 * bump(t, 0.50, 0.92, 1.38))
    # Modulate dome/flanks/mouth cleanly (keep mantle |ds| <= 0.056!)
    inf_b = 0.55 * bump(t, 0.46, 0.76, 1.08)
    cmp_b = 0.42 * bump(t, 0.98, 1.26, 1.62)
    f.P.add('dome', y=14 * inf_b - 10 * cmp_b)
    f.P.add('flank_left', x=-10 * inf_b)
    f.P.add('flank_right', x=10 * inf_b)
    # Eyes reopen asynchronously after each channel tube lights up
    e0_reopen = ease(seg(t, 0.52, 0.84))
    e1_reopen = ease(seg(t, 0.76, 1.08))
    f.P['eye_0_lid'] = (0, 0, 0, 1, 1.0 - 0.95 * (1.0 - e0_reopen))
    f.P['eye_1_lid'] = (0, 0, 0, 1, 1.0 - 0.95 * (1.0 - e1_reopen))
    # Staggered indicator pulse matching CHANNEL_RGBA_REVIVE ignition
    f.P.add('channel_0', s=0.055 * bump(t, 0.38, 0.54, 0.82))
    f.P.add('channel_1', s=0.055 * bump(t, 0.66, 0.84, 1.12))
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
