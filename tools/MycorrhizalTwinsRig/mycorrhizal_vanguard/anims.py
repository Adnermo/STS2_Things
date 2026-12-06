"""Split-personality Spine 4.2 choreography for Mycorrhizal Twins (Bulwark & Vanguard).

Bulwark (TALL=False): squat, heavy, grumpy armored blue-green fortress shroom.
Vanguard (TALL=True): tall, rangy, sharp coiled orange-red whip-striker shroom.

Sign conventions (Spine +X right, +Y up, both twins face LEFT toward player):
- body / neck / cap: +r tilts LEFT (forward), -r tilts RIGHT (back).
- cap_l / cap_l_tip: -r lifts brim UP (flare/open), +r droops brim DOWN (wilt/close).
- cap_r / cap_r_tip: +r lifts brim UP (flare/open), -r droops brim DOWN (wilt/close).
- arm_far (left/front): -r reaches FORWARD-LEFT & UP, +r tucks INWARD-RIGHT.
- arm_near (right/rear): -r crosses FORWARD-LEFT across chest, +r flares BACK-RIGHT & UP.
- tail (right rear): +r lifts UP-RIGHT, -r tucks DOWN.
- toe_far / toe_near (pointing left): -r lifts toes UP, +r digs toes DOWN.

Rig seam note: `cap` sits cleanly on the `neck` top cutout, and `cap_l/r` blend from
the cap center (`2v(1-v)`) while `cap_l/r_tip` blend on the outer rim (`v^2`).
Keep big head tilts on `body`/`neck`, seat `cap` snug (`seat_cap`), and push dramatic
bloom/wilt curls generously into `cap_*_tip` so the forehead cutout never separates.
"""
from pathlib import Path
import math
from rigutil import Frame, TAU, key, bump, hold, seg, ease, ease_in, ease_out, kick, clamp

TALL = Path.cwd().name.endswith('vanguard')

ANIMS = {
    'idle_loop': (3.6, True),
    'attack': (1.28, False),
    'double_attack': (1.52, False),
    'cast': (1.5, False),
    'guard': (1.5, False),
    'exchange': (1.55, False),
    'enrage': (1.6, False),
    'hurt': (.62, False),
    'die': (1.9, False),
    'revive': (1.7, False),
    'summon': (1.4, False),
    'power_up': (1.35, False),
    'robust': (1., True),
    'withered': (1., True),
}

EVENTS = {
    'attack': [('root_contact', .48)],
    'double_attack': [('root_contact', .48), ('root_contact', .73)],
    'cast': [('spore_release', .60)],
    'guard': [('cap_set', .56)],
    'exchange': [('sap_transfer', .62)],
    'enrage': [('root_snap', .35), ('fury_bloom', .7)],
    'die': [('cap_land', 1.25)],
}

WILT_TINT = (0.70, 0.73, 0.68)


# ------------------------------------------------------------------ Helpers
def wave(t, p=3.6, phase=0.0):
    """Smooth periodic wave anchored at 0 at t=0 and t=k*p (C1 continuous across loop)."""
    return math.sin(TAU * t / p - phase) - math.sin(-phase)


def sw(t, p=3.6):
    """Symmetric zero-mean sine anchored at 0 at t=0 and t=k*p."""
    return math.sin(TAU * t / p)


def breath(t, p=1.8):
    """Smooth 0 -> 1 -> 0 breath bell with zero value and velocity at endpoints."""
    return 0.5 * (1.0 - math.cos(TAU * t / p))


def dkick(t, t0, dur, freq=4.0, damp=4.5, fade=0.18):
    """Damped oscillation cleanly tapered to exact 0 at dur."""
    if t < t0 or t >= dur:
        return 0.0
    env = 1.0 - ease(seg(t, max(t0, dur - fade), dur))
    return kick(t, t0, freq=freq, damp=damp) * env


def squash(f, bone, sy_delta, preserve=1.0):
    """Apply volume-preserving vertical squash/stretch (sy_delta > 0 stretches tall)."""
    sy_new = max(0.80, 1.0 + sy_delta)
    actual_dy = sy_new - 1.0
    sx_delta = (1.0 / sy_new - 1.0) * preserve
    f.P.add(bone, sx=sx_delta, sy=actual_dy)


def lerp_tint(f, rgb, amount):
    """Blend frame RGBA tint toward rgb while preserving full alpha=1."""
    u = clamp(amount)
    f.tint = (
        1.0 + (rgb[0] - 1.0) * u,
        1.0 + (rgb[1] - 1.0) * u,
        1.0 + (rgb[2] - 1.0) * u,
        1.0,
    )


def seat_cap(f, r=0.0, x=0.0, y=0.0, sx=0.0, sy=0.0):
    """Pose `cap` while tucking its seam slightly downward on tilts so no dark forehead slit opens."""
    sink = -(1.05 if not TALL else 0.55) * abs(r)
    y_clamped = min(y, 1.5 if not TALL else 3.0) + sink
    f.P.add('cap', r=r, x=x, y=y_clamped, sx=sx, sy=sy)


def cap_brim(f, flare_l, flare_r=None, tip_l=None, tip_r=None, sy_l=0.0, sy_r=0.0):
    """Flare (+) lifts umbrella brim UP; droop (-) folds umbrella brim DOWN."""
    if flare_r is None:
        flare_r = flare_l
    if tip_l is None:
        tip_l = flare_l * 1.15
    if tip_r is None:
        tip_r = flare_r * 1.15
    f.P.add('cap_l', r=-flare_l, sy=sy_l)
    f.P.add('cap_r', r=flare_r, sy=sy_r)
    f.P.add('cap_l_tip', r=-tip_l)
    f.P.add('cap_r_tip', r=tip_r)
    # Compensate inner cutout lift slightly when flaring upward on squat Bulwark
    up_pull = max(0.0, flare_l) + max(0.0, flare_r)
    if up_pull > 0.0:
        f.P.add('cap', y=-(0.42 if not TALL else 0.18) * up_pull)


def arm_far(f, sh, el=None, ha=None, splay=0.0):
    """Left/front arm: positive swings FORWARD-LEFT & UP toward player; negative tucks INWARD."""
    el = sh * 0.60 if el is None else el
    ha = sh * 0.42 if ha is None else ha
    f.P.add('arm_far', r=-sh)
    f.P.add('elbow_far', r=-el)
    f.P.add('hand_far', r=-ha)
    f.P.add('finger_far_a', r=-splay)
    f.P.add('finger_far_b', r=splay * 0.9)


def arm_near(f, sh, el=None, ha=None, splay=0.0):
    """Right/rear arm: positive whips FORWARD-LEFT across body; negative flares BACK-RIGHT & UP."""
    el = sh * 0.60 if el is None else el
    ha = sh * 0.42 if ha is None else ha
    f.P.add('arm_near', r=-sh)
    f.P.add('elbow_near', r=-el)
    f.P.add('hand_near', r=-ha)
    f.P.add('finger_near_a', r=-splay)
    f.P.add('finger_near_b', r=splay * 0.9)


def blink_eyes(f, t, t0, close_dt=0.08, open_dt=0.22, depth=0.82, stereo=0.035):
    """Natural stereo-offset blink keeping eyelid seam visible (sy >= 0.14)."""
    for i in range(2):
        ts = t0 + i * stereo
        b = bump(t, ts, ts + close_dt, ts + close_dt + open_dt)
        f.P.add(f'eye_{i}', sy=-depth * b)


# ------------------------------------------------------------------ idle_loop (3.60s)
def idle(t):
    f = Frame()
    s1 = sw(t, 3.6)                 # 0 -> +1 (0.9s) -> 0 (1.8s) -> -1 (2.7s) -> 0 (3.6s)
    s2 = sw(t, 1.8)                 # 2-beat breath curve
    br2 = breath(t, 1.8)            # 0 -> 1 -> 0 twice per loop
    if TALL:
        # Vanguard: alert, predatory, springy coiled stalk sway + eye lock on player
        w_lag1 = wave(t, 3.6, 0.42)
        w_lag2 = wave(t, 1.8, 0.55)
        w_lag3 = wave(t, 1.8, 1.05)

        f.P.add('body', x=-13.0 * s1, y=10.5 * s2 - 4.5 * br2, r=4.6 * s1 + 1.0 * s2)
        squash(f, 'body', 0.034 * s2 - 0.015 * br2, preserve=1.0)

        # Predatory neck counter-balance keeps glare locked forward toward player
        f.P.add('neck', r=-3.0 * s1 + 2.2 * w_lag1 + 1.5 * s2, y=6.5 * s2)

        # Sloped orange-red cap bobs alertly with trailing asymmetric rim ripples
        seat_cap(f, r=2.0 * w_lag1 - 1.6 * s2, y=2.5 * w_lag2)
        squash(f, 'cap', 0.022 * w_lag2, preserve=0.95)
        cap_brim(
            f,
            flare_l=6.0 * wave(t, 1.8, 0.82) + 2.4 * s1,
            flare_r=7.0 * wave(t, 1.8, 1.12) - 2.4 * s1,
            tip_l=9.5 * wave(t, 1.8, 1.25),
            tip_r=10.5 * w_lag3,
        )

        # Asymmetric coiled whip-arms swaying out of phase + crisp predatory finger twitches
        twitch_f = bump(t, 0.72, 0.84, 1.04) - 0.5 * bump(t, 0.84, 0.95, 1.12)
        twitch_n = bump(t, 2.52, 2.64, 2.86)
        arm_far(
            f,
            sh=12.5 * s1 + 4.0 * s2 + 4.5 * twitch_f,
            el=10.5 * wave(t, 3.6, 0.48) + 7.0 * twitch_f,
            ha=9.5 * wave(t, 3.6, 0.90) + 8.5 * twitch_f,
            splay=8.0 * s2 + 12.0 * twitch_f,
        )
        arm_near(
            f,
            sh=-14.0 * s1 + 4.5 * wave(t, 1.8, 0.35) + 5.5 * twitch_n,
            el=-11.5 * wave(t, 3.6, 0.52) + 7.0 * twitch_n,
            ha=-10.0 * wave(t, 3.6, 0.92) + 9.5 * twitch_n,
            splay=-7.5 * s1 + 13.0 * twitch_n,
        )

        # Darting tail lash-curl
        tail_flick = bump(t, 1.72, 1.86, 2.08)
        f.P.add('tail', r=12.5 * wave(t, 3.6, 0.65) + 13.0 * tail_flick)
        f.P.add('toe_far', r=1.8 * br2)
        f.P.add('toe_near', r=-1.6 * br2)

        # Brisk alert blink
        blink_eyes(f, t, 2.26, close_dt=0.065, open_dt=0.16, depth=0.84, stereo=0.028)
        f.P.add('eye_1', sy=0.05 * s1)
    else:
        # Bulwark: slow, heavy, grounded bunker breathing (2 stout breaths + slow sway)
        w_b_lag = wave(t, 1.8, 0.52)
        w_s_lag = wave(t, 3.6, 0.48)

        f.P.add('body', x=-11.0 * s1, y=8.0 * s2 - 4.5 * br2, r=3.3 * s1 + 0.8 * s2)
        squash(f, 'body', 0.042 * s2 - 0.024 * br2, preserve=1.08)

        f.P.add('neck', r=-1.5 * s1 + 2.8 * w_s_lag, y=6.0 * w_b_lag)

        # Heavy dome cap rides snug on forehead with fleshy undulating outer brim lag
        seat_cap(f, r=1.8 * w_s_lag - 1.0 * s2, y=1.0 * w_b_lag)
        squash(f, 'cap', 0.024 * w_b_lag, preserve=1.02)
        cap_brim(
            f,
            flare_l=5.2 * wave(t, 1.8, 0.88) + 2.0 * s1,
            flare_r=5.8 * wave(t, 1.8, 1.08) - 2.0 * s1,
            tip_l=8.5 * wave(t, 1.8, 1.26),
            tip_r=9.0 * wave(t, 1.8, 1.42),
        )

        # Grumpy hanging knuckle-arms swinging gently with heavy weight shift
        arm_far(
            f,
            sh=9.2 * s1 + 2.6 * br2,
            el=7.0 * wave(t, 3.6, 0.55),
            ha=5.8 * wave(t, 3.6, 0.95),
            splay=-5.0 * br2 + 4.0 * s1,
        )
        arm_near(
            f,
            sh=-10.2 * s1 + 3.2 * br2,
            el=-7.5 * wave(t, 3.6, 0.60),
            ha=-6.2 * wave(t, 3.6, 1.02),
            splay=-5.0 * br2 - 3.6 * s1,
        )

        # Slow root-tail curl + subtle double twitch
        tail_tw = bump(t, 2.38, 2.50, 2.66) + 0.6 * bump(t, 2.62, 2.74, 2.92)
        f.P.add('tail', r=8.2 * wave(t, 3.6, 0.72) + 8.5 * tail_tw)
        f.P.add('toe_far', r=2.2 * br2)
        f.P.add('toe_near', r=1.8 * br2)

        # Slow brooding heavy-lidded blink + grumpy exhale squint
        blink_eyes(f, t, 1.18, close_dt=0.11, open_dt=0.28, depth=0.82, stereo=0.045)
        f.P.add('eye_0', sy=-0.07 * br2)
        f.P.add('eye_1', sy=-0.09 * br2)
    return f


# ------------------------------------------------------------------ attack (1.28s, root_contact@0.48)
def attack(t):
    f = Frame()
    if TALL:
        # Vanguard: coiled pullback -> explosive cascading root-arm whip lash @0.48 (3-frame hitstop)
        wind = key(t, (0, 0), (.18, .75), (.30, 1.0), (.35, .82), (.46, 0), (1.28, 0))
        hit = key(t, (0, 0), (.31, 0), (.41, .58), (.48, 1.0), (.53, 1.0), (.67, .36), (.86, -.15), (1.06, .04), (1.28, 0))
        # Cascading whip wave: shoulder leads, elbow snaps slightly straighter so claws clear past stem left!
        w_sh = key(t, (0, 0), (.29, -.92), (.40, .52), (.46, 1.0), (.53, 1.0), (.70, .24), (.88, -.14), (1.28, 0))
        w_el = key(t, (0, 0), (.31, -.95), (.43, .38), (.48, 1.0), (.55, 1.04), (.74, .28), (.92, -.16), (1.28, 0))
        w_ha = key(t, (0, 0), (.33, -.95), (.45, .25), (.49, 1.0), (.58, 1.10), (.78, .34), (.96, -.18), (1.28, 0))
        wob = dkick(t, 0.48, 1.28, freq=3.6, damp=4.4, fade=0.20)

        f.P.add('body', x=34 * wind - 62 * hit, y=13 * wind - 10 * hit, r=-11.5 * wind + 14.0 * hit)
        squash(f, 'body', 0.055 * wind - 0.048 * hit + 0.015 * wob)

        # Neck carries primary pitch while eyes stay locked forward during pullback
        f.P.add('neck', r=3.0 * wind + 13.5 * hit, y=6 * wind - 5 * hit)

        # Seated cap snap + lively outer brim whip lag
        seat_cap(f, r=-6.5 * wind + 8.0 * hit + 3.2 * wob, y=1 * wind - 3 * hit)
        squash(f, 'cap', 0.03 * wind - 0.035 * hit)
        drag = bump(t, 0.34, 0.44, 0.56)
        slap = bump(t, 0.47, 0.58, 0.92)
        cap_brim(
            f,
            flare_l=-6 * wind + 10 * drag - 12 * slap + 6 * wob,
            flare_r=7 * wind + 10 * drag - 10 * slap - 6 * wob,
            tip_l=-10 * wind + 16 * drag - 18 * slap + 12 * wob,
            tip_r=10 * wind + 15 * drag - 16 * slap - 11 * wob,
        )

        # Far arm strikes HIGH & FAR FORWARD-LEFT; near arm whips WIDE ACROSS clearing past stem!
        f_lash = key(t, (0, 0), (.28, .22), (.48, 1.0), (.54, .98), (.78, .12), (.94, -.10), (1.28, 0))
        arm_far(f, sh=42 * f_lash, el=24 * f_lash, ha=18 * f_lash, splay=22 * hit)
        arm_near(f, sh=46 * w_sh, el=20 * w_el, ha=14 * w_ha, splay=-14 * wind + 26 * hit)

        f.P.add('tail', r=18 * wind - 22 * hit + 8 * wob)
        f.P.add('toe_far', r=4.5 * hit)
        f.P.add('toe_near', r=-6.5 * hit)
        f.P.add('eye_0', sy=-0.28 * bump(t, 0.32, 0.48, 0.72))
        f.P.add('eye_1', sy=-0.36 * bump(t, 0.32, 0.48, 0.72))
    else:
        # Bulwark: deep rooted hunker wind-up -> thunderous headbutt / cap-ram barge @0.48 (3-frame hitstop)
        wind = key(t, (0, 0), (.20, .82), (.31, 1.0), (.36, .85), (.45, 0), (1.28, 0))
        hit = key(t, (0, 0), (.32, 0), (.42, .62), (.48, 1.0), (.54, 1.0), (.68, .44), (.88, -.18), (1.08, .05), (1.28, 0))
        wob = dkick(t, 0.49, 1.28, freq=3.1, damp=3.8, fade=0.22)

        f.P.add('body', x=34 * wind - 66 * hit, y=-13 * wind - 5 * hit, r=-11.0 * wind + 15.5 * hit)
        squash(f, 'body', -0.09 * wind - 0.045 * hit + 0.018 * wob, preserve=1.05)

        # Put bold dome-aim tilt on neck so forehead cutout stays 100% sealed!
        f.P.add('neck', r=-11.5 * wind + 18.0 * hit, y=-5 * wind - 4 * hit)

        seat_cap(f, x=6 * wind - 10 * hit, y=-4 * wind - 8 * hit,
                 r=-4.5 * wind + 7.5 * hit + 3.2 * wob)
        squash(f, 'cap', -0.04 * wind - 0.05 * hit, preserve=1.15)
        rush = bump(t, 0.34, 0.44, 0.56)
        recoil = bump(t, 0.47, 0.62, 0.98)
        cap_brim(
            f,
            flare_l=-7 * wind + 9 * rush - 12 * recoil + 7 * wob,
            flare_r=-4 * wind + 10 * rush - 11 * recoil + 7 * wob,
            tip_l=-11 * wind + 16 * rush - 19 * recoil + 14 * wob,
            tip_r=-8 * wind + 16 * rush - 18 * recoil + 13 * wob,
        )

        # Bracing arms: keep far arm lifted cleanly above floor while flaring near arm wide back!
        arm_far(f, sh=10 * wind + 20 * hit + 10 * recoil, el=12 * hit, ha=10 * recoil, splay=-12 * wind + 18 * hit)
        arm_near(f, sh=-20 * wind - 34 * hit, el=-14 * wind - 22 * hit, ha=-10 * wind - 16 * hit, splay=-12 * wind + 20 * hit)

        f.P.add('tail', r=14 * wind - 20 * hit + 6 * wob)
        f.P.add('toe_far', r=5.0 * hit)
        f.P.add('toe_near', r=-7.0 * hit)
        f.P.add('eye_0', sy=-0.32 * bump(t, 0.16, 0.48, 0.78))
        f.P.add('eye_1', sy=-0.38 * bump(t, 0.16, 0.48, 0.78))
    return f


# ------------------------------------------------------------------ double_attack (1.52s, @0.48 & @0.73)
def double_attack(t):
    f = Frame()
    wind = key(t, (0, 0), (.18, .82), (.29, 1.0), (.42, 0), (1.52, 0))
    # Clear 2-beat separation with crisp reload dip at 0.59s
    h1 = key(t, (0, 0), (.30, 0), (.48, 1.0), (.52, .96), (.60, .06), (.68, 0), (1.52, 0))
    reload = bump(t, 0.51, 0.60, 0.69)
    h2 = key(t, (0, 0), (.59, 0), (.73, 1.0), (.79, 1.0), (.95, .34), (1.14, -.16), (1.34, .04), (1.52, 0))
    wob1 = dkick(t, 0.48, 0.72, freq=4.5, damp=5.0, fade=0.08)
    wob2 = dkick(t, 0.74, 1.52, freq=3.5, damp=4.0, fade=0.22)

    if TALL:
        # Vanguard: razor twin-whip combo! Hit 1 = FAR-ARM high slash, Hit 2 = NEAR-ARM heavy cross-whip
        f.P.add('body',
                x=32 * wind - 52 * h1 + 10 * reload - 66 * h2,
                y=10 * wind - 8 * h1 + 12 * reload - 12 * h2,
                r=-10.5 * wind + 12.0 * h1 - 6.0 * reload + 15.0 * h2)
        squash(f, 'body', 0.045 * wind - 0.04 * h1 + 0.045 * reload - 0.055 * h2)
        f.P.add('neck', r=2.0 * wind + 11.0 * h1 - 5.0 * reload + 14.5 * h2)

        seat_cap(f, r=-5.5 * wind + 6.5 * h1 - 5.0 * reload + 9.0 * h2 + 2.5 * wob1 + 3.5 * wob2)
        cap_brim(
            f,
            flare_l=-6 * wind - 10 * h1 + 9 * reload - 13 * h2 + 7 * wob2,
            flare_r=6 * wind + 9 * h1 - 8 * reload - 11 * h2 - 6 * wob2,
            tip_l=-10 * wind - 16 * h1 + 14 * reload - 20 * h2 + 12 * wob2,
            tip_r=9 * wind + 14 * h1 - 12 * reload - 18 * h2 - 11 * wob2,
        )

        # Far arm strikes FIRST (@0.48) high forward-left, swings low-back during reload & Hit 2
        far_el = key(t, (0, 0), (.28, -.60), (.49, 1.05), (.56, .80), (.68, -.32), (.78, -.40), (1.06, .08), (1.52, 0))
        arm_far(
            f,
            sh=-18 * wind + 44 * h1 - 12 * h2,
            el=24 * far_el,
            ha=18 * far_el,
            splay=24 * h1 - 10 * reload + 8 * h2,
        )
        # Near arm coils WAY BACK-RIGHT during Hit 1 & reload, then whips LONG across past stem on Hit 2 (@0.73)!
        near_el = key(t, (0, 0), (.48, -.92), (.60, -1.02), (.74, 1.08), (.82, 1.04), (1.06, .18), (1.22, -.12), (1.52, 0))
        arm_near(
            f,
            sh=-18 * wind - 36 * h1 - 40 * reload + 48 * h2,
            el=22 * near_el,
            ha=16 * near_el,
            splay=-14 * reload + 26 * h2,
        )

        f.P.add('tail', r=16 * wind - 14 * h1 + 18 * reload - 25 * h2 + 8 * wob2)
    else:
        # Bulwark: heavy left-ram + far-arm club (@0.48) -> snort dip -> huge right-shoulder cross-bash (@0.73)
        f.P.add('body',
                x=30 * wind - 54 * h1 + 6 * reload - 68 * h2,
                y=-12 * wind - 5 * h1 - 13 * reload - 7 * h2,
                r=-9.5 * wind + 12.5 * h1 - 4.5 * reload + 16.0 * h2)
        squash(f, 'body', -0.078 * wind - 0.04 * h1 - 0.08 * reload - 0.055 * h2, preserve=1.05)
        f.P.add('neck', r=-9.5 * wind + 14.0 * h1 - 7.0 * reload + 19.0 * h2, y=-5 * reload)

        seat_cap(f, x=-8 * h1 - 12 * h2, y=-5 * h1 - 8 * h2,
                 r=-4.0 * wind + 6.0 * h1 - 3.5 * reload + 8.0 * h2 + 2.5 * wob1 + 3.5 * wob2)
        cap_brim(
            f,
            flare_l=-6 * wind - 10 * h1 + 8 * reload - 13 * h2 + 7 * wob2,
            flare_r=-4 * wind - 8 * h1 + 7 * reload - 11 * h2 + 7 * wob2,
            tip_l=-10 * wind - 15 * h1 + 13 * reload - 19 * h2 + 13 * wob2,
            tip_r=-8 * wind - 13 * h1 + 12 * reload - 17 * h2 + 12 * wob2,
        )

        # Keep far arm off floor on both beats
        arm_far(f, sh=8 * wind + 36 * h1 + 6 * h2, el=22 * h1 + 6 * h2, splay=18 * h1)
        arm_near(f, sh=-18 * wind - 28 * h1 - 30 * reload + 36 * h2, el=-14 * wind - 18 * h1 + 20 * h2, splay=22 * h2)
        f.P.add('tail', r=12 * wind - 14 * h1 + 14 * reload - 22 * h2 + 7 * wob2)

    f.P.add('toe_far', r=4.0 * (h1 + h2))
    f.P.add('toe_near', r=-5.5 * h1 - 7.0 * h2)
    squint = bump(t, 0.32, 0.48, 0.62) + bump(t, 0.61, 0.74, 0.96)
    f.P.add('eye_0', sy=-0.28 * clamp(squint))
    f.P.add('eye_1', sy=-0.36 * clamp(squint))
    return f


# ------------------------------------------------------------------ cast (1.50s, spore_release@0.60)
def cast(t):
    f = Frame()
    # Deep squeezing inhale -> sneeze-tremor -> explosive upward symmetric spore-puff bloom @0.60
    inhale = key(t, (0, 0), (.24, .82), (.41, 1.0), (.48, .88), (.57, 0), (1.50, 0))
    pre_shiver = math.sin(TAU * 13.0 * t) * bump(t, 0.28, 0.42, 0.54)
    puff = key(t, (0, 0), (.46, 0), (.55, .70), (.60, 1.0), (.69, .95), (.86, .48), (1.08, -.14), (1.28, .04), (1.50, 0))
    shimmer = dkick(t, 0.60, 1.50, freq=5.2, damp=3.7, fade=0.22)

    lift = 34.0 if TALL else 26.0
    drop = -22.0 if TALL else -16.0
    f.P.add('body',
            x=5 * pre_shiver - 6 * puff,
            y=drop * inhale + lift * puff,
            r=(6.5 if TALL else 4.5) * inhale - (4.0 if TALL else 2.5) * puff + 1.6 * pre_shiver)
    squash(f, 'body', -0.11 * inhale + 0.092 * puff + 0.015 * shimmer, preserve=1.02)

    # Lift carried smoothly in neck mesh (zero cap cutout separation!)
    f.P.add('neck', y=-10 * inhale + (22 if TALL else 18) * puff, r=5.5 * inhale - 3.5 * puff)

    # Cap folds tight shut on inhale -> puffs WIDE & symmetric releasing spores with curling outer rim!
    seat_cap(f,
             y=-8 * inhale - 2 * puff,
             r=4.0 * inhale - 2.0 * puff + 2.2 * shimmer,
             sx=-0.05 * inhale + 0.14 * puff,
             sy=-0.03 * inhale + 0.05 * puff)
    brim_lag = bump(t, 0.56, 0.70, 1.15)
    fl_base_l = 12.0 if TALL else 9.0
    fl_base_r = 14.5 if TALL else 11.5
    cap_brim(
        f,
        flare_l=-14 * inhale + fl_base_l * puff + 4.5 * shimmer + 2.5 * brim_lag,
        flare_r=-13 * inhale + fl_base_r * puff + 5.0 * shimmer + 3.0 * brim_lag,
        tip_l=-17 * inhale + 23.0 * puff + 10.5 * shimmer,
        tip_r=-16 * inhale + 26.0 * puff + 11.0 * shimmer,
    )

    # Arms hug belly tight on inhale (far arm kept above floor), then fling wide shaking spores loose
    arm_far(f, sh=(-10 if not TALL else -18) * inhale + (34 if TALL else 28) * puff + 5 * shimmer,
            splay=-16 * inhale + 22 * puff)
    arm_near(f, sh=20 * inhale - (36 if TALL else 30) * puff - 5 * shimmer,
             splay=-16 * inhale + 22 * puff)

    f.P.add('tail', r=-14 * inhale + 24 * puff + 8 * shimmer)
    f.P.add('toe_far', r=4 * inhale - 3 * puff)
    f.P.add('toe_near', r=4 * inhale - 3 * puff)

    eye_s = -0.74 * inhale + 0.28 * puff
    f.P.add('eye_0', sy=eye_s)
    f.P.add('eye_1', sy=eye_s + 0.04 * puff)
    return f


# ------------------------------------------------------------------ guard (1.50s, cap_set@0.56)
def guard(t):
    f = Frame()
    prep = bump(t, 0.0, 0.17, 0.34)
    lock = key(t, (0, 0), (.24, 0), (.42, .46), (.56, 1.0), (.92, 1.0), (1.18, -.08), (1.36, .03), (1.50, 0))
    thud = dkick(t, 0.56, 1.05, freq=6.0, damp=7.5, fade=0.14)

    if TALL:
        # Vanguard: spring-loaded crouch tucked under angled orange cap rim (sy >= 0.87!)
        f.P.add('body', x=14 * lock, y=10 * prep - 25 * lock - 4 * thud, r=-3 * prep + 10.5 * lock)
        squash(f, 'body', 0.04 * prep - 0.115 * lock - 0.015 * thud, preserve=1.02)
        f.P.add('neck', y=-24 * lock, r=14.0 * lock)

        seat_cap(f, x=-6 * lock, y=2 * prep - 18 * lock - 4 * thud, r=-3 * prep + 11.5 * lock + 2.5 * thud,
                 sx=0.12 * lock, sy=-0.04 * lock)
        cap_brim(
            f,
            flare_l=5 * prep - 14 * lock - 4 * thud,
            flare_r=5 * prep - 8 * lock - 3 * thud,
            tip_l=-16 * lock - 7 * thud,
            tip_r=-10 * lock - 6 * thud,
        )
        arm_far(f, sh=24 * lock, el=24 * lock, ha=14 * lock, splay=-14 * lock)
        arm_near(f, sh=-20 * lock, el=18 * lock, ha=12 * lock, splay=-16 * lock)
        f.P.add('tail', r=16 * lock)
    else:
        # Bulwark: unmistakable riot-shield dome fortress brace (sy >= 0.86!)
        f.P.add('body', x=8 * lock, y=8 * prep - 18 * lock - 4 * thud, r=-2.5 * prep + 7.5 * lock)
        squash(f, 'body', 0.03 * prep - 0.115 * lock - 0.014 * thud, preserve=1.08)
        f.P.add('neck', y=-22 * lock, r=12.5 * lock)

        seat_cap(f, x=-10 * lock, y=1 * prep - 22 * lock - 5 * thud, r=-2.5 * prep + 9.5 * lock + 2.5 * thud,
                 sx=0.16 * lock, sy=-0.04 * lock)
        cap_brim(
            f,
            flare_l=4 * prep - 12 * lock - 4 * thud,
            flare_r=4 * prep - 10 * lock - 3 * thud,
            tip_l=-14 * lock - 6 * thud,
            tip_r=-12 * lock - 5 * thud,
        )
        # Heavy planted arms drawn rigid across chest & flank (keeping fingertips on/above floor!)
        arm_far(f, sh=-6 * lock, el=16 * lock, ha=12 * lock, splay=-18 * lock)
        arm_near(f, sh=28 * lock, el=18 * lock, ha=12 * lock, splay=-18 * lock)
        f.P.add('tail', r=12 * lock)

    f.P.add('toe_far', r=5.0 * lock)
    f.P.add('toe_near', r=4.5 * lock)
    f.P.add('eye_0', sy=-0.34 * lock)
    f.P.add('eye_1', sy=-0.40 * lock)
    return f


# ------------------------------------------------------------------ exchange (1.55s, sap_transfer@0.62)
def exchange(t):
    """Symbiotic sap wave rippling floor -> body -> neck -> cap -> partner-facing limbs.
    Encounter layout: Vanguard (TALL) is LEFT slot -> reaches RIGHT (+X) toward Bulwark;
    Bulwark (not TALL) is RIGHT slot -> reaches LEFT (-X) toward Vanguard.
    """
    f = Frame()
    draw = key(t, (0, 0), (.18, .78), (.32, 1.0), (.50, .18), (.66, 0), (1.55, 0))
    w_body = key(t, (0, 0), (.26, 0), (.50, 1.0), (.78, .72), (1.12, -.08), (1.55, 0))
    w_neck = key(t, (0, 0), (.32, 0), (.56, 1.0), (.82, .76), (1.16, -.08), (1.55, 0))
    w_cap = key(t, (0, 0), (.38, 0), (.62, 1.0), (.88, .78), (1.20, -.09), (1.55, 0))
    w_tip = key(t, (0, 0), (.44, 0), (.70, 1.0), (.95, .70), (1.26, -.08), (1.55, 0))
    harmonic = math.sin(TAU * 2.5 * (t - 0.50)) * bump(t, 0.48, 0.72, 1.18)

    dir_x = 1.0 if TALL else -1.0

    f.P.add('body',
            x=dir_x * 26.0 * w_body,
            y=(-19.0 if TALL else -15.0) * draw + (22.0 if TALL else 16.0) * w_body + 3.0 * harmonic,
            r=-dir_x * (8.5 if TALL else 7.0) * w_body + 3.0 * draw)
    squash(f, 'body', -0.09 * draw + 0.072 * w_body + 0.018 * harmonic, preserve=1.0)

    f.P.add('neck',
            y=-8.0 * draw + 16.0 * w_neck,
            r=-dir_x * 8.5 * w_neck + 2.5 * draw)
    squash(f, 'neck', 0.045 * w_neck, preserve=0.95)

    seat_cap(f,
             y=-6.0 * draw + 1.0 * w_cap,
             r=-dir_x * 3.5 * w_cap + 2.0 * harmonic,
             sx=0.085 * w_cap,
             sy=0.035 * w_cap)
    cap_brim(
        f,
        flare_l=-9.0 * draw + (8.0 if TALL else 12.0) * w_cap + 3.5 * harmonic,
        flare_r=-9.0 * draw + (14.0 if TALL else 9.0) * w_cap + 3.5 * harmonic,
        tip_l=-12.0 * draw + 18.0 * w_tip,
        tip_r=-12.0 * draw + 19.0 * w_tip,
    )

    if TALL:
        arm_near(f, sh=12 * draw - 36 * w_cap, el=8 * draw - 24 * w_tip, ha=-18 * w_tip, splay=-10 * draw + 22 * w_cap)
        arm_far(f, sh=-10 * draw + 12 * w_body, splay=8 * w_body)
        f.P.add('tail', r=-8 * draw + 30 * w_cap + 6 * harmonic)
    else:
        arm_far(f, sh=-4 * draw + 36 * w_cap, el=24 * w_tip, ha=18 * w_tip, splay=-10 * draw + 22 * w_cap)
        arm_near(f, sh=10 * draw - 14 * w_body, splay=8 * w_body)
        f.P.add('tail', r=-6 * draw + 20 * w_cap + 5 * harmonic)

    f.P.add('toe_far', r=3.5 * draw)
    f.P.add('toe_near', r=3.5 * draw)
    f.P.add('eye_0', sy=-0.46 * draw + 0.16 * w_cap)
    f.P.add('eye_1', sy=-0.46 * draw + 0.16 * w_cap)
    return f


# ------------------------------------------------------------------ power_up (1.35s, distinct growth surge)
def power_up(t):
    """Proud mushroom growth surge: tight squat -> shoots straight tall puffing gills wide + vigorous head shake."""
    f = Frame()
    squat = key(t, (0, 0), (.18, .85), (.30, 1.0), (.42, 0), (1.35, 0))
    tall = key(t, (0, 0), (.31, 0), (.48, .86), (.58, 1.0), (.88, .92), (1.06, -.12), (1.20, .05), (1.35, 0))
    shake = math.sin(TAU * 4.8 * (t - 0.50)) * bump(t, 0.48, 0.68, 1.00)
    shake_lag = math.sin(TAU * 4.8 * (t - 0.56)) * bump(t, 0.52, 0.72, 1.06)

    f.P.add('body',
            y=(-24 if TALL else -17) * squat + (36 if TALL else 28) * tall,
            r=4.0 * squat + 3.0 * shake)
    squash(f, 'body', -0.12 * squat + 0.105 * tall, preserve=1.0)

    f.P.add('neck', y=-12 * squat + (22 if TALL else 20) * tall, r=4.0 * squat - 1.5 * tall + 6.5 * shake)

    # Crown stays level & beams wide open, shaking vigorously without tipping over sideways!
    seat_cap(f,
             y=-9 * squat - 2 * tall,
             r=3.0 * squat + 5.0 * shake,
             sx=-0.04 * squat + 0.16 * tall,
             sy=-0.03 * squat + 0.06 * tall)
    cap_brim(
        f,
        flare_l=-12 * squat + (12.0 if TALL else 8.8) * tall + 6.5 * shake_lag,
        flare_r=-11 * squat + (14.8 if TALL else 11.2) * tall - 6.5 * shake_lag,
        tip_l=-15 * squat + 22.0 * tall + 13.0 * shake_lag,
        tip_r=-14 * squat + 25.5 * tall - 13.0 * shake_lag,
    )

    arm_far(f, sh=(-8 if not TALL else -18) * squat + 36 * tall + 6 * shake,
            el=(-4 if not TALL else -12) * squat + 24 * tall, splay=-15 * squat + 24 * tall)
    arm_near(f, sh=18 * squat - 38 * tall + 6 * shake,
             el=12 * squat - 24 * tall, splay=-15 * squat + 24 * tall)
    f.P.add('tail', r=-12 * squat + 24 * tall + 9 * shake_lag)

    f.P.add('eye_0', sy=-0.38 * squat + 0.24 * tall)
    f.P.add('eye_1', sy=-0.38 * squat + 0.24 * tall)
    return f


# ------------------------------------------------------------------ enrage (1.60s, root_snap@0.35, fury_bloom@0.70)
def enrage(t):
    """Two-stage grief->fury eruption when twin dies: violent root-snap shudder @0.35 -> towering bloom roar @0.70."""
    f = Frame()
    fold = key(t, (0, 0), (.18, .80), (.30, 1.0), (.46, .92), (.58, 0), (1.60, 0))
    snap_jolt = bump(t, 0.32, 0.36, 0.48)
    snap_trem = math.sin(TAU * 15.0 * (t - 0.34)) * bump(t, 0.33, 0.38, 0.58)
    burst = key(t, (0, 0), (.48, 0), (.62, .72), (.70, 1.0), (.98, .92), (1.20, .28), (1.36, -.14), (1.60, 0))
    roar_trem = dkick(t, 0.70, 1.48, freq=9.5, damp=3.2, fade=0.22)
    brim_wob = dkick(t, 0.70, 1.60, freq=4.6, damp=3.2, fade=0.22)

    dir_twin = 1.0 if TALL else -1.0
    f.P.add('body',
            x=dir_twin * 14 * snap_jolt + 10 * snap_trem - 8 * burst + 4 * roar_trem,
            y=(-22 if TALL else -16) * fold + (42 if TALL else 32) * burst,
            r=(9.0 if TALL else 6.5) * fold + 4.0 * snap_trem - (4.5 if TALL else 3.2) * burst + 2.0 * roar_trem)
    # Inflated furious volume during roar (sx*sy > 1.0, never flat!)
    f.P.add('body',
            sx=0.14 * fold + 0.075 * burst,
            sy=-0.12 * fold + (0.115 if TALL else 0.10) * burst)

    f.P.add('neck',
            y=-10 * fold + (24 if TALL else 22) * burst,
            r=8.0 * fold - dir_twin * 5 * snap_jolt - 4.0 * burst + 2.8 * roar_trem)

    # Balanced majestic roaring mushroom crown — flared WIDE & HIGH without tipping over vertically or opening a gap!
    seat_cap(f,
             y=-9 * fold - 3 * burst,
             r=4.5 * fold + 3.0 * snap_trem - 2.5 * burst + 3.2 * roar_trem,
             sx=-0.04 * fold + 0.19 * burst,
             sy=-0.03 * fold + 0.07 * burst)
    cap_brim(
        f,
        flare_l=-13 * fold + (13.0 if TALL else 9.8) * burst + 5.5 * brim_wob + 3.5 * snap_trem,
        flare_r=-12 * fold + (17.0 if TALL else 13.2) * burst + 6.0 * brim_wob - 3.5 * snap_trem,
        tip_l=-16 * fold + 25.0 * burst + 12.0 * brim_wob,
        tip_r=-15 * fold + 29.0 * burst + 13.0 * brim_wob,
    )

    # Clutch inward on root_snap -> wildly arched roaring monster claws on fury_bloom!
    arm_far(
        f,
        sh=(-8 if not TALL else -20) * fold + (44 if TALL else 36) * burst + 7 * roar_trem,
        el=(-4 if not TALL else -14) * fold + 28 * burst - 6 * roar_trem,
        ha=20 * burst,
        splay=-18 * fold + 28 * burst,
    )
    arm_near(
        f,
        sh=20 * fold - (46 if TALL else 38) * burst - 7 * roar_trem,
        el=14 * fold - 28 * burst + 6 * roar_trem,
        ha=-20 * burst,
        splay=-18 * fold + 28 * burst,
    )

    f.P.add('tail', r=-16 * fold + 28 * burst + 9 * brim_wob)
    f.P.add('toe_far', r=5 * fold - 4 * burst)
    f.P.add('toe_near', r=5 * fold - 4 * burst)

    # Anguished squeeze on root_snap -> wide blazing glare on fury_bloom!
    eye_val = -0.70 * fold + 0.34 * burst + 0.06 * roar_trem
    f.P.add('eye_0', sy=eye_val)
    f.P.add('eye_1', sy=eye_val)
    # Note: NMycorrhizalVisuals.cs already applies a warm fury SelfModulate, so keep slot tint subtle
    return f


# ------------------------------------------------------------------ hurt (0.62s)
def hurt(t):
    f = Frame()
    h = key(t, (0, 0), (.07, 1.0), (.15, .74), (.31, -.22), (.45, .08), (.54, -.02), (.62, 0))
    lag = key(t, (0, 0), (.05, -.25), (.14, 1.0), (.26, .42), (.40, -.26), (.52, .08), (.62, 0))
    tip_lag = key(t, (0, 0), (.08, -.32), (.19, 1.05), (.34, .28), (.47, -.22), (.62, 0))

    f.P.add('body',
            x=(44 if TALL else 36) * h,
            y=-10 * bump(t, 0.0, 0.09, 0.28),
            r=(-12.5 if TALL else -10.0) * h)
    squash(f, 'body', -0.075 * bump(t, 0.0, 0.09, 0.28) + 0.03 * bump(t, 0.22, 0.34, 0.56))

    f.P.add('neck', r=(-15.0 if TALL else -12.5) * lag)
    seat_cap(f, r=(-6.0 if TALL else -4.5) * lag, y=1.5 * bump(t, 0.02, 0.12, 0.34))
    cap_brim(
        f,
        flare_l=11.5 * lag,
        flare_r=-11.0 * lag,
        tip_l=19.0 * tip_lag,
        tip_r=-17.0 * tip_lag,
    )

    arm_far(f, sh=26 * h, el=20 * lag, ha=14 * tip_lag, splay=20 * clamp(h))
    arm_near(f, sh=-26 * h, el=-20 * lag, ha=-14 * tip_lag, splay=20 * clamp(h))
    f.P.add('tail', r=-16 * lag)
    f.P.add('toe_far', r=-6 * clamp(h))
    f.P.add('toe_near', r=4 * clamp(h))

    f.P.add('eye_0', sy=-0.76 * bump(t, 0.0, 0.08, 0.38))
    f.P.add('eye_1', sy=-0.80 * bump(t, 0.01, 0.09, 0.42))
    return f


# ------------------------------------------------------------------ die (1.90s, cap_land@1.25) & revive (1.70s)
def _apply_slump(f, hb, hn, hc, hl, hr, ha, he, tint_u):
    """Anti-pancake weighty timber-wilt & side-slump pose (body/cap sy >= 0.90 everywhere!).

    All parameters in [0, 1]; at all=1.0 produces exact resting dead pose shared by die(1.9) and revive(0.0).
    Tuned so the left cap rim kisses right onto the floor line (y >= 0) with plump bent stem & limp gravity arms.
    """
    if TALL:
        # Tall Vanguard bends smoothly into a dramatic drooping sideways-left stalk arc (safe ankle triangle margin!)
        f.P.add('body', x=-18.0 * hb, y=-10.0 * hb, r=20.0 * hb, sx=0.07 * hb, sy=-0.092 * hb)
        f.P.add('neck', x=-10.0 * hn, y=-12.0 * hn, r=29.0 * hn, sx=0.05 * hn, sy=-0.072 * hn)
        seat_cap(f, x=-6.0 * hc, y=-6.0 * hc, r=14.0 * hc, sx=0.04 * hc, sy=-0.062 * hc)
        # Floppy wilted umbrella brims folding down heavily around the slumped cap
        cap_brim(
            f,
            flare_l=-13.0 * hl,
            flare_r=-21.0 * hr,
            tip_l=-12.0 * hl,
            tip_r=-22.0 * hr,
        )
        # Slack limp splayed root-arms dangling downward under gravity
        arm_far(f, sh=-10.0 * ha, el=-14.0 * ha, ha=-12.0 * ha, splay=-8.0 * ha)
        arm_near(f, sh=22.0 * ha, el=18.0 * ha, ha=14.0 * ha, splay=10.0 * ha)
        f.P.add('tail', r=-18.0 * hb)
        f.P.add('foot_far', r=5.0 * hb)
        f.P.add('toe_far', r=-5.0 * hb)
        f.P.add('toe_near', r=4.0 * hb)
    else:
        # Squat Bulwark tilts heavily sideways-left so its thick spotted dome rests RIGHT on the floor (y >= 0)!
        f.P.add('body', x=-18.0 * hb, y=-10.0 * hb, r=14.0 * hb, sx=0.08 * hb, sy=-0.092 * hb)
        f.P.add('neck', x=-6.0 * hn, y=-8.0 * hn, r=18.0 * hn, sx=0.055 * hn, sy=-0.068 * hn)
        seat_cap(f, x=-4.0 * hc, y=-5.0 * hc, r=8.0 * hc, sx=0.045 * hc, sy=-0.058 * hc)
        # Left brim cushions flat against ground edge; heavy right brim drapes sadly down!
        cap_brim(
            f,
            flare_l=-4.5 * hl,
            flare_r=-17.5 * hr,
            tip_l=-2.5 * hl,
            tip_r=-20.0 * hr,
        )
        # Both heavy knuckle-arms droop DOWN toward the ground under gravity (positive near `sh` = CW down!)
        arm_far(f, sh=8.0 * ha, el=-8.0 * ha, ha=-10.0 * ha, splay=10.0 * ha)
        arm_near(f, sh=16.0 * ha, el=14.0 * ha, ha=12.0 * ha, splay=12.0 * ha)
        f.P.add('tail', r=-16.0 * hb)
        f.P.add('foot_far', r=3.0 * hb)
        f.P.add('toe_far', r=-3.0 * hb)
        f.P.add('toe_near', r=3.5 * hb)

    # Heavy-lidded closed eyes (crisp closed-eyelid seam sy=0.14)
    f.P.add('eye_0', sy=-0.86 * he)
    f.P.add('eye_1', sy=-0.86 * he)
    lerp_tint(f, WILT_TINT, tint_u)


def die(t):
    f = Frame()
    # Stage 1 (0.00-0.28s): shocked recoil & high-freq tremor
    shock = bump(t, 0.0, 0.09, 0.30)
    trem = math.sin(TAU * 16.0 * t) * bump(t, 0.02, 0.12, 0.34)
    # Stage 2-3 (0.22-1.25s): turgor drains -> accelerating timber-wilt slump landing at cap_land@1.25
    hb = ease_in(seg(t, 0.22, 1.16)) * 0.65 + ease(seg(t, 0.22, 1.16)) * 0.35
    hn = ease_in(seg(t, 0.30, 1.22)) * 0.70 + ease(seg(t, 0.30, 1.22)) * 0.30
    hc = ease_in(seg(t, 0.36, 1.25)) * 0.76 + ease(seg(t, 0.36, 1.25)) * 0.24
    hl = ease(seg(t, 0.56, 1.28))
    hr = ease(seg(t, 0.62, 1.38))
    ha = ease(seg(t, 0.34, 1.32))
    he = clamp(0.45 * bump(t, 0.0, 0.09, 0.26) + ease(seg(t, 0.26, 1.05)))
    tint_u = ease(seg(t, 0.36, 1.52))

    _apply_slump(f, hb, hn, hc, hl, hr, ha, he, tint_u)

    if shock > 0.0 or abs(trem) > 0.0:
        f.P.add('body', x=22 * shock + 5 * trem, r=-6.5 * shock + 2.0 * trem)
        f.P.add('neck', r=-7.5 * shock + 2.5 * trem)
        seat_cap(f, r=-3.0 * shock + 1.8 * trem)
        cap_brim(f, flare_l=8 * shock + 3 * trem, flare_r=-7 * shock - 3 * trem,
                 tip_l=12 * shock, tip_r=-11 * shock)
        arm_far(f, sh=18 * shock, splay=14 * shock)
        arm_near(f, sh=-18 * shock, splay=14 * shock)

    # Aerodynamic upward brim drag while falling (0.64-1.26s)
    air_drag = bump(t, 0.64, 1.04, 1.26)
    if air_drag > 0.0:
        cap_brim(f, flare_l=10.0 * air_drag, flare_r=9.0 * air_drag,
                 tip_l=15.0 * air_drag, tip_r=14.0 * air_drag)

    # Stage 4 (1.25-1.76s): cushioned heavy thump & tiny damped bounce at cap_land!
    bounce = dkick(t, 1.25, 1.76, freq=2.8, damp=5.2, fade=0.16)
    thump_sq = bump(t, 1.21, 1.27, 1.44)
    if abs(bounce) > 0.0 or thump_sq > 0.0:
        # Lift gently back right (-r) on rebound, cushioned micro-squash (strictly sy >= 0.85!)
        f.P.add('body', r=-2.8 * max(0.0, bounce), y=5.0 * max(0.0, bounce))
        f.P.add('neck', r=-3.6 * bounce)
        f.P.add('cap', r=-3.0 * bounce, y=-3.0 * thump_sq + 3.0 * max(0.0, bounce),
                sx=0.035 * thump_sq, sy=-0.025 * thump_sq)
        cap_brim(
            f,
            flare_l=11.0 * thump_sq - 4.0 * bounce,
            flare_r=-6.5 * thump_sq + 7.0 * bounce,
            tip_l=14.0 * thump_sq - 5.0 * bounce,
            tip_r=-10.0 * thump_sq + 10.0 * bounce,
        )
        arm_far(f, sh=5.5 * bounce, ha=7.0 * bounce)
        arm_near(f, sh=-6.0 * bounce, ha=-7.0 * bounce)
    return f


def revive(t):
    """Bottom-up turgor re-inflation rise from EXACT die(1.90) slumped pose back to setup at 1.70s."""
    f = Frame()
    hb = 1.0 - ease(seg(t, 0.20, 1.08))
    hn = 1.0 - ease(seg(t, 0.34, 1.20))
    hc = 1.0 - ease(seg(t, 0.46, 1.30))
    hl = 1.0 - ease(seg(t, 0.56, 1.38))
    hr = 1.0 - ease(seg(t, 0.58, 1.40))
    ha = 1.0 - ease(seg(t, 0.36, 1.32))
    he = 1.0 - ease(seg(t, 0.55, 1.18))
    tint_u = 1.0 - ease(seg(t, 0.16, 1.24))

    _apply_slump(f, hb, hn, hc, hl, hr, ha, he, tint_u)

    # Awakening quiver biased upright (never pushes ankle past dead rest angle or cap below floor!)
    q_env = bump(t, 0.04, 0.20, 0.40)
    quiver = 0.5 * (1.0 - math.cos(TAU * 9.0 * t)) * q_env
    if quiver > 0.0:
        f.P.add('body', r=-2.2 * quiver)
        f.P.add('neck', r=-2.8 * quiver)
        cap_brim(f, flare_l=4.5 * quiver, flare_r=3.5 * quiver, tip_l=7.0 * quiver, tip_r=6.0 * quiver)

    # Proud recovery pop & dust-shake overshoot (1.02-1.70s)
    pop = bump(t, 1.02, 1.30, 1.66)
    settle = dkick(t, 1.26, 1.70, freq=3.8, damp=5.0, fade=0.14)
    if pop > 0.0 or abs(settle) > 0.0:
        f.P.add('body', y=(16 if TALL else 13) * pop, r=-2.4 * pop + 1.6 * settle)
        squash(f, 'body', 0.055 * pop)
        f.P.add('neck', y=8 * pop, r=-2.0 * pop + 2.2 * settle)
        seat_cap(f, r=-1.8 * pop + 2.2 * settle)
        cap_brim(f, flare_l=10 * pop + 5 * settle, flare_r=12 * pop - 5 * settle,
                 tip_l=17 * pop + 8 * settle, tip_r=19 * pop - 8 * settle)
        arm_far(f, sh=18 * pop, splay=14 * pop)
        arm_near(f, sh=-18 * pop, splay=14 * pop)
        f.P.add('tail', r=15 * pop)
        f.P.add('eye_0', sy=0.16 * pop)
        f.P.add('eye_1', sy=0.16 * pop)
    return f


# ------------------------------------------------------------------ summon (1.40s)
def summon(t):
    """Earthy sprout-pop emergence from compact mushroom bud (volume-preserving, sy >= 0.83!)."""
    f = Frame()
    bud = 1.0 - ease(seg(t, 0.16, 0.72))
    wiggle = math.sin(TAU * 7.5 * t) * bump(t, 0.06, 0.28, 0.56)
    pop = key(t, (0, 0), (.46, 0), (.74, 1.0), (.86, .82), (1.06, -.12), (1.24, .04), (1.40, 0))
    wob = dkick(t, 0.72, 1.40, freq=4.0, damp=4.2, fade=0.18)

    f.P.add('body',
            y=(-28 if TALL else -19) * bud + (20 if TALL else 16) * pop,
            r=6.0 * bud + 3.8 * wiggle - 2.2 * pop)
    squash(f, 'body', -0.155 * bud + 0.075 * pop, preserve=0.94)

    f.P.add('neck', y=-18 * bud + 14 * pop, r=6.5 * bud - 2.5 * pop)
    seat_cap(f, y=-14 * bud - 1 * pop, r=5.0 * bud - 2.0 * pop + 2.5 * wob,
             sx=0.06 * bud + 0.10 * pop, sy=-0.08 * bud + 0.04 * pop)
    cap_brim(
        f,
        flare_l=-16 * bud + 11.5 * pop + 6 * wob,
        flare_r=-15 * bud + 14.0 * pop + 6 * wob,
        tip_l=-20 * bud + 19.0 * pop + 11 * wob,
        tip_r=-19 * bud + 21.0 * pop + 11 * wob,
    )

    arm_far(f, sh=(-6 if not TALL else -18) * bud + 26 * pop, el=8 * bud + 18 * pop, splay=-14 * bud + 18 * pop)
    arm_near(f, sh=18 * bud - 26 * pop, splay=-14 * bud + 18 * pop)
    f.P.add('tail', r=-14 * bud + 20 * pop + 6 * wob)

    f.P.add('eye_0', sy=-0.78 * bud + 0.14 * pop)
    f.P.add('eye_1', sy=-0.78 * bud + 0.14 * pop)
    blink_eyes(f, t, 0.96, close_dt=0.065, open_dt=0.15, depth=0.78, stereo=0.03)
    return f


# ------------------------------------------------------------------ Track 1 posture layers (cap_posture ONLY!)
def robust(t):
    f = Frame()
    f.P.add('cap_posture', sx=0.065, sy=0.03, r=2.0, y=5.0)
    return f


def withered(t):
    f = Frame()
    f.P.add('cap_posture', sx=-0.055, sy=-0.055, r=-5.0, y=-9.0)
    return f


FUNCS = {n: globals()['idle' if n == 'idle_loop' else n] for n in ANIMS}
