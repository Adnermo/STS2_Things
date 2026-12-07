"""V3 Master-Craft Split-Personality Spine 4.2 Choreography for Mycorrhizal Twins.

Bulwark (TALL=False, 菌根壁垒): squat, rooted, heavy armored blue-green fortress shroom.
  - Combat: grounded neck-hinge headbutt rams, dome-visor tilt, bracing knuckle-arms, fleshy brim lag.
  - Die (「石盔闭盖 / 菌盾坐沉」): defiant shudder -> two-stage heavy upright buckle -> massive dome
    visor slams straight DOWN over face with symmetric closed weeping-bell brims & knotted bark arms.

Vanguard (TALL=True, 菌根先锋): tall, rooted, fragile orange-red whip-striker shroom.
  - Combat: coiled spinal S-curve counter-twist & cascading 4-joint whip arcs (arm->elbow->hand->fingers).
  - Die (「折茎枯萎 / 鞭根垂死」): whiplash snap-back clutching chest -> sharp mid-stem S-kink break
    (lower body leans RIGHT-back while neck folds LEFT-down) -> crooked broken parasol, dead-vertical
    dangling arms with splayed claws, and one eerie post-mortem nerve twitch in hand_near & fingers.

Sign conventions (Spine +X right, +Y up, both twins face LEFT toward player):
- body / neck / cap: +r tilts LEFT (forward), -r tilts RIGHT (back).
- cap_l / cap_l_tip: -r lifts brim UP (flare/open), +r droops brim DOWN (wilt/close).
- cap_r / cap_r_tip: +r lifts brim UP (flare/open), -r droops brim DOWN (wilt/close).
- arm_far (left/front): -r reaches FORWARD-LEFT & UP (+sh), +r tucks DOWN/INWARD-RIGHT (-sh).
- arm_near (right/rear): -r crosses FORWARD-LEFT/INWARD (+sh), +r flares BACK-RIGHT & UP (-sh).
- tail (right rear): +r lifts UP-RIGHT, -r tucks DOWN.
- toe_far / toe_near (pointing left): -r lifts toes UP, +r digs toes DOWN into soil.
- foot_far / foot_near: STRICTLY ANCHORED to cave soil (y=0, zero slide, zero tilt).

Track 1 separation: `robust` & `withered` key ONLY `cap_posture`; Track 0 clips NEVER touch it.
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

# Species-specific death tints
BULWARK_DIE_TINT = (0.66, 0.69, 0.63)   # Dry mossy-ash bark
VANGUARD_DIE_TINT = (0.70, 0.64, 0.60)  # Pale wilted-parchment autumn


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


def squash(f, bone, sy_delta, preserve=0.92, limit=0.040):
    """Subtle volume-preserving vertical squash/stretch capped against rubbery distortion."""
    sy_d = clamp(sy_delta, -limit, limit)
    sy_new = 1.0 + sy_d
    sx_d = clamp((1.0 / sy_new - 1.0) * preserve, -limit, limit)
    f.P.add(bone, sx=sx_d, sy=sy_d)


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
    """Pose `cap` while compensating `neck` + `cap` tilts so no forehead cutout slit ever opens."""
    neck_r = f.P.get('neck', (0.0, 0.0, 0.0, 1.0, 1.0))[0]
    if TALL:
        # Vanguard's upper body mesh sits mostly on `body` while `cap` is a child of `neck` (170px up).
        # Counter-shift cap along neck when neck tilts left (+r) to keep forehead notch & right strip sealed.
        sink = -0.82 * abs(r) - 1.08 * max(0.0, neck_r) - 0.55 * max(0.0, -neck_r)
        cx = x + 0.58 * max(0.0, neck_r) - 0.25 * max(0.0, -neck_r)
        y_clamped = min(y, 1.5) + sink
    else:
        # Bulwark's forehead cutout wants extra tuck on backward (-r) head cocks (attack wind-up / hurt).
        sink = -1.25 * abs(r) - 0.95 * max(0.0, -neck_r) - 0.35 * max(0.0, neck_r)
        cx = x - 0.32 * max(0.0, -neck_r)
        y_clamped = min(y, 1.0) + sink
    f.P.add('cap', r=r, x=cx, y=y_clamped, sx=sx, sy=sy)


def track_eyes_on_face(f):
    """Keep Vanguard's neck-parented eyes seated cleanly over its painted face sockets during big neck bends."""
    if not TALL:
        return
    neck_r = f.P.get('neck', (0.0, 0.0, 0.0, 1.0, 1.0))[0]
    if abs(neck_r) > 0.5:
        ex = 0.52 * neck_r
        ey = -0.18 * max(0.0, neck_r)
        f.P.add('eye_0', x=ex, y=ey)
        f.P.add('eye_1', x=ex * 0.85, y=ey)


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
    # Compensate inner cutout lift slightly when flaring upward so forehead seam never opens
    up_pull = max(0.0, flare_l) + max(0.0, flare_r)
    if up_pull > 0.0:
        f.P.add('cap', y=-(0.45 if not TALL else 0.24) * up_pull)


def arm_far(f, sh, el=None, ha=None, splay=0.0, fa=None, fb=None):
    """Left/front arm: +sh swings FORWARD-LEFT & UP; -sh tucks DOWN/INWARD-RIGHT."""
    el = sh * 0.60 if el is None else el
    ha = sh * 0.42 if ha is None else ha
    f.P.add('arm_far', r=-sh)
    f.P.add('elbow_far', r=-el)
    f.P.add('hand_far', r=-ha)
    f.P.add('finger_far_a', r=-splay if fa is None else fa)
    f.P.add('finger_far_b', r=splay * 0.9 if fb is None else fb)


def arm_near(f, sh, el=None, ha=None, splay=0.0, fa=None, fb=None):
    """Right/rear arm: +sh whips FORWARD-LEFT/INWARD across body; -sh flares BACK-RIGHT & UP."""
    el = sh * 0.60 if el is None else el
    ha = sh * 0.42 if ha is None else ha
    f.P.add('arm_near', r=-sh)
    f.P.add('elbow_near', r=-el)
    f.P.add('hand_near', r=-ha)
    f.P.add('finger_near_a', r=-splay if fa is None else fa)
    f.P.add('finger_near_b', r=splay * 0.9 if fb is None else fb)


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
        # Vanguard: rooted, alert, coiled predatory S-curve sway + glare locked on player
        w_lag1 = wave(t, 3.6, 0.44)
        w_lag2 = wave(t, 1.8, 0.56)
        w_lag3 = wave(t, 1.8, 1.08)

        f.P.add('body', x=-5.2 * s1, y=4.6 * s2 - 2.2 * br2, r=3.6 * s1 + 0.7 * s2)
        squash(f, 'body', 0.018 * s2 - 0.008 * br2, preserve=0.92, limit=0.032)

        # Predatory neck counter-twist creates graceful living S-curve while locking glare left
        f.P.add('neck', r=-4.8 * s1 + 3.0 * w_lag1 + 1.4 * s2, y=3.8 * s2)

        # Sloped orange-red cap bobs alertly with trailing asymmetric rim ripples
        seat_cap(f, r=2.4 * w_lag1 - 1.5 * s2, y=1.2 * w_lag2)
        cap_brim(
            f,
            flare_l=6.2 * wave(t, 1.8, 0.80) + 2.6 * s1,
            flare_r=7.2 * wave(t, 1.8, 1.12) - 2.6 * s1,
            tip_l=10.5 * wave(t, 1.8, 1.24),
            tip_r=11.5 * w_lag3,
        )

        # Asymmetric coiled whip-arms swaying out of phase + crisp 4-joint finger twitches
        tw_f = bump(t, 0.70, 0.82, 1.02) - 0.45 * bump(t, 0.84, 0.94, 1.10)
        tw_n = bump(t, 2.50, 2.62, 2.84)
        arm_far(
            f,
            sh=11.5 * s1 + 3.5 * s2 + 4.5 * tw_f,
            el=11.0 * wave(t, 3.6, 0.48) + 8.0 * tw_f,
            ha=10.5 * wave(t, 3.6, 0.92) + 10.5 * tw_f,
            splay=7.5 * s2 + 14.0 * tw_f,
        )
        arm_near(
            f,
            sh=-12.5 * s1 + 4.0 * wave(t, 1.8, 0.35) + 5.0 * tw_n,
            el=-11.5 * wave(t, 3.6, 0.54) + 8.0 * tw_n,
            ha=-10.5 * wave(t, 3.6, 0.96) + 11.5 * tw_n,
            splay=-7.0 * s1 + 15.0 * tw_n,
        )

        tail_flick = bump(t, 1.70, 1.84, 2.06)
        f.P.add('tail', r=12.0 * wave(t, 3.6, 0.65) + 14.0 * tail_flick)
        f.P.add('toe_far', r=1.5 * br2)
        f.P.add('toe_near', r=-1.4 * br2)

        blink_eyes(f, t, 2.26, close_dt=0.065, open_dt=0.16, depth=0.84, stereo=0.028)
        f.P.add('eye_1', sy=0.05 * s1)
    else:
        # Bulwark: heavy, immovable, rooted bunker breathing (deep stout breaths, subtle weight shift)
        w_b_lag = wave(t, 1.8, 0.54)
        w_s_lag = wave(t, 3.6, 0.50)

        f.P.add('body', x=-3.8 * s1, y=3.6 * s2 - 2.2 * br2, r=2.1 * s1 + 0.45 * s2)
        squash(f, 'body', 0.020 * s2 - 0.012 * br2, preserve=0.96, limit=0.034)

        f.P.add('neck', r=-1.6 * s1 + 2.8 * w_s_lag, y=3.8 * w_b_lag)

        # Heavy armored dome cap rides snug with slow fleshy undulating brim lag
        seat_cap(f, r=1.8 * w_s_lag - 1.0 * s2, y=0.6 * w_b_lag)
        cap_brim(
            f,
            flare_l=5.2 * wave(t, 1.8, 0.88) + 2.0 * s1,
            flare_r=5.6 * wave(t, 1.8, 1.08) - 2.0 * s1,
            tip_l=8.8 * wave(t, 1.8, 1.28),
            tip_r=9.2 * wave(t, 1.8, 1.44),
        )

        # Grumpy hanging knuckle-arms swinging gently with heavy rooted breath
        arm_far(
            f,
            sh=8.2 * s1 + 2.8 * br2,
            el=7.2 * wave(t, 3.6, 0.58),
            ha=6.2 * wave(t, 3.6, 1.00),
            splay=-5.5 * br2 + 4.0 * s1,
        )
        arm_near(
            f,
            sh=-8.8 * s1 + 3.2 * br2,
            el=-7.6 * wave(t, 3.6, 0.62),
            ha=-6.5 * wave(t, 3.6, 1.04),
            splay=-5.5 * br2 - 3.6 * s1,
        )

        tail_tw = bump(t, 2.38, 2.50, 2.66) + 0.55 * bump(t, 2.62, 2.74, 2.92)
        f.P.add('tail', r=7.8 * wave(t, 3.6, 0.72) + 8.5 * tail_tw)
        f.P.add('toe_far', r=2.0 * br2)
        f.P.add('toe_near', r=1.6 * br2)

        blink_eyes(f, t, 1.18, close_dt=0.11, open_dt=0.28, depth=0.82, stereo=0.045)
        f.P.add('eye_0', sy=-0.07 * br2)
        f.P.add('eye_1', sy=-0.09 * br2)
    return f


# ------------------------------------------------------------------ attack (1.28s, root_contact@0.48)
def attack(t):
    f = Frame()
    if TALL:
        # Vanguard: rooted spinal counter-twist -> explosive 4-joint cascading whip lash @0.48
        wind = key(t, (0, 0), (.16, .74), (.29, 1.0), (.35, .82), (.45, 0), (1.28, 0))
        hit = key(t, (0, 0), (.31, 0), (.41, .60), (.48, 1.0), (.53, 1.0), (.67, .34), (.86, -.14), (1.06, .04), (1.28, 0))
        # True 4-joint whip delay: shoulder -> elbow -> hand -> finger claw-crack!
        w_sh = key(t, (0, 0), (.27, -.96), (.39, .58), (.45, 1.0), (.53, 1.0), (.69, .22), (.88, -.15), (1.28, 0))
        w_el = key(t, (0, 0), (.30, -1.00), (.42, .40), (.475, 1.0), (.55, 1.06), (.73, .28), (.92, -.17), (1.28, 0))
        w_ha = key(t, (0, 0), (.33, -1.02), (.45, .24), (.495, 1.02), (.58, 1.12), (.77, .34), (.96, -.19), (1.28, 0))
        w_fg = key(t, (0, 0), (.35, -.85), (.47, .30), (.51, 1.08), (.61, 1.02), (.80, .26), (.99, -.12), (1.28, 0))
        wob = dkick(t, 0.48, 1.28, freq=3.8, damp=4.3, fade=0.20)

        # Firmly rooted body: dx = 26.5px (<= 32), |r| <= 10.0° (<= 12), |s-1| <= 0.032!
        f.P.add('body', x=9.5 * wind - 17.0 * hit, y=4.5 * wind - 5.0 * hit, r=-8.2 * wind + 9.8 * hit)
        squash(f, 'body', 0.026 * wind - 0.028 * hit + 0.008 * wob, preserve=0.92, limit=0.036)

        # Coiled spinal S-curve counter-twist: neck aims forward during wind, then snaps sharply left on strike
        f.P.add('neck', x=2.0 * wind - 2.0 * hit, y=3.5 * wind - 5.0 * hit, r=6.0 * wind + 17.0 * hit)

        seat_cap(f, x=-2.0 * hit, y=-2.0 * wind - 8.0 * hit, r=-7.0 * wind + 8.5 * hit + 3.4 * wob)
        drag = bump(t, 0.34, 0.44, 0.56)
        slap = bump(t, 0.47, 0.59, 0.94)
        cap_brim(
            f,
            flare_l=-7 * wind + 10 * drag - 14 * slap + 6.5 * wob,
            flare_r=7 * wind + 9 * drag - 12 * slap - 6.0 * wob,
            tip_l=-12 * wind + 16 * drag - 22 * slap + 12 * wob,
            tip_r=11 * wind + 15 * drag - 19 * slap - 11 * wob,
        )

        # Far whip-arm slashes HIGH forward-left; near whip-arm whips LONG across clearing past left stem!
        f_sh = key(t, (0, 0), (.26, -.28), (.45, 1.0), (.53, .98), (.76, .14), (.93, -.10), (1.28, 0))
        f_el = key(t, (0, 0), (.29, -.36), (.48, 1.05), (.56, .95), (.79, .18), (.96, -.12), (1.28, 0))
        f_ha = key(t, (0, 0), (.32, -.42), (.50, 1.10), (.59, .92), (.82, .22), (.99, -.12), (1.28, 0))
        arm_far(f, sh=46 * f_sh, el=28 * f_el, ha=24 * f_ha, splay=-10 * wind + 24 * hit)
        arm_near(f, sh=62 * w_sh, el=24 * w_el, ha=22 * w_ha, splay=28 * w_fg)

        f.P.add('tail', r=22 * wind - 26 * hit + 9 * wob)
        f.P.add('toe_far', r=3.8 * hit)
        f.P.add('toe_near', r=-3.2 * hit)
        f.P.add('eye_0', sy=-0.28 * bump(t, 0.30, 0.48, 0.72))
        f.P.add('eye_1', sy=-0.36 * bump(t, 0.30, 0.48, 0.72))
        track_eyes_on_face(f)
    else:
        # Bulwark: deeply rooted heavy neck-hinge headbutt ram + dome-visor tilt @0.48 (3-frame hitstop)
        wind = key(t, (0, 0), (.20, .82), (.31, 1.0), (.36, .84), (.45, 0), (1.28, 0))
        hit = key(t, (0, 0), (.32, 0), (.42, .62), (.48, 1.0), (.54, 1.0), (.68, .44), (.88, -.16), (1.08, .04), (1.28, 0))
        wob = dkick(t, 0.49, 1.28, freq=3.1, damp=3.7, fade=0.22)

        # Firmly rooted boulder base: dx = 27.0px (<= 32), |r| <= 7.8° (<= 9), |s-1| <= 0.036!
        f.P.add('body', x=9.5 * wind - 17.5 * hit, y=-6.5 * wind - 3.0 * hit, r=-5.2 * wind + 7.8 * hit)
        squash(f, 'body', -0.034 * wind - 0.022 * hit + 0.008 * wob, preserve=0.96, limit=0.038)

        # Primary ram power lives in the heavy neck hinge (keep back-cock snug so forehead cutout stays sealed!)
        f.P.add('neck', x=2.0 * wind - 11.0 * hit, y=-5.0 * wind - 7.0 * hit, r=-10.5 * wind + 23.5 * hit)

        # Lowered armored dome tilts aggressively forward like a battering ram visor
        seat_cap(f, x=-4.0 * wind - 13.0 * hit, y=-15.0 * wind - 16.0 * hit,
                 r=-5.5 * wind + 12.5 * hit + 3.8 * wob,
                 sx=0.035 * hit, sy=-0.020 * hit)
        rush = bump(t, 0.34, 0.44, 0.56)
        recoil = bump(t, 0.47, 0.62, 0.98)
        cap_brim(
            f,
            flare_l=-8 * wind + 10 * rush - 15 * recoil + 8 * wob,
            flare_r=-5 * wind + 11 * rush - 13 * recoil + 8 * wob,
            tip_l=-13 * wind + 18 * rush - 23 * recoil + 16 * wob,
            tip_r=-9 * wind + 18 * rush - 21 * recoil + 15 * wob,
        )

        # Bracing knuckle-arms: far arm hooks cleanly above soil; near arm cranks hard back-right as counterweight
        arm_far(f, sh=12 * wind + 28 * hit + 10 * recoil, el=10 * wind + 20 * hit, ha=14 * hit + 10 * recoil,
                splay=-16 * wind + 16 * hit)
        arm_near(f, sh=-24 * wind - 42 * hit, el=-18 * wind - 28 * hit, ha=-14 * wind - 22 * hit,
                 splay=-16 * wind + 18 * hit)

        f.P.add('tail', r=16 * wind - 22 * hit + 7 * wob)
        f.P.add('toe_far', r=4.2 * hit)
        f.P.add('toe_near', r=3.5 * wind - 3.2 * hit)
        # Tuck eyes slightly down under slamming visor so they never float over green dome
        f.P.add('eye_0', y=-7.0 * hit, sy=-0.34 * bump(t, 0.16, 0.48, 0.78))
        f.P.add('eye_1', y=-7.0 * hit, sy=-0.40 * bump(t, 0.16, 0.48, 0.78))
    return f


# ------------------------------------------------------------------ double_attack (1.52s, @0.48 & @0.73)
def double_attack(t):
    f = Frame()
    wind = key(t, (0, 0), (.18, .82), (.29, 1.0), (.42, 0), (1.52, 0))
    h1 = key(t, (0, 0), (.30, 0), (.48, 1.0), (.52, .96), (.60, .06), (.68, 0), (1.52, 0))
    reload = bump(t, 0.51, 0.60, 0.69)
    h2 = key(t, (0, 0), (.59, 0), (.73, 1.0), (.79, 1.0), (.95, .34), (1.14, -.15), (1.34, .04), (1.52, 0))
    wob1 = dkick(t, 0.48, 0.72, freq=4.5, damp=5.0, fade=0.08)
    wob2 = dkick(t, 0.74, 1.52, freq=3.6, damp=4.0, fade=0.22)

    if TALL:
        # Vanguard: twin cascading 4-joint whip flurry! Hit 1 = FAR-ARM high arc, Hit 2 = NEAR-ARM razor cross-whip
        f.P.add('body',
                x=10.0 * wind - 15.0 * h1 + 5.0 * reload - 19.5 * h2,
                y=4.5 * wind - 4.0 * h1 + 5.0 * reload - 6.0 * h2,
                r=-7.8 * wind + 8.5 * h1 - 5.2 * reload + 10.2 * h2)
        squash(f, 'body', 0.025 * wind - 0.024 * h1 + 0.026 * reload - 0.032 * h2, preserve=0.92, limit=0.036)
        f.P.add('neck', x=-2.0 * h1 - 3.0 * h2, y=-3.0 * h1 - 5.0 * h2,
                r=5.0 * wind + 13.5 * h1 - 6.5 * reload + 16.5 * h2)

        # Keep cap angled crisply with clean forehead clearance on both beats
        seat_cap(f, x=-1.5 * h1 - 2.5 * h2, y=-6.0 * h1 - 9.0 * h2,
                 r=-5.8 * wind + 6.5 * h1 - 6.0 * reload + 8.0 * h2 + 2.5 * wob1 + 3.4 * wob2)
        cap_brim(
            f,
            flare_l=-7 * wind - 11 * h1 + 9 * reload - 14 * h2 + 7.0 * wob2,
            flare_r=6 * wind + 6 * h1 - 8 * reload - 12 * h2 - 6.0 * wob2,
            tip_l=-12 * wind - 18 * h1 + 15 * reload - 22 * h2 + 12 * wob2,
            tip_r=10 * wind + 14 * h1 - 13 * reload - 19 * h2 - 11 * wob2,
        )

        # Cascading 4-joint FAR whip @0.48
        f_sh = key(t, (0, 0), (.26, -.45), (.45, 1.0), (.52, .94), (.65, -.28), (.76, -.34), (1.06, .08), (1.52, 0))
        f_el = key(t, (0, 0), (.29, -.65), (.48, 1.08), (.55, .86), (.68, -.36), (.79, -.42), (1.09, .10), (1.52, 0))
        f_ha = key(t, (0, 0), (.32, -.75), (.50, 1.15), (.58, .80), (.71, -.40), (.82, -.44), (1.12, .12), (1.52, 0))
        arm_far(f, sh=48 * f_sh, el=30 * f_el, ha=26 * f_ha, splay=-12 * wind + 26 * h1 - 10 * reload + 8 * h2)

        # Cascading 4-joint NEAR cross-whip @0.73 (winds deep back-right during Hit 1 & reload!)
        n_sh = key(t, (0, 0), (.46, -.78), (.59, -.94), (.71, 1.0), (.79, .98), (1.02, .18), (1.20, -.12), (1.52, 0))
        n_el = key(t, (0, 0), (.49, -.92), (.62, -1.04), (.735, 1.08), (.82, 1.04), (1.06, .24), (1.24, -.14), (1.52, 0))
        n_ha = key(t, (0, 0), (.52, -.98), (.65, -1.08), (.755, 1.14), (.85, 1.08), (1.10, .28), (1.28, -.16), (1.52, 0))
        arm_near(f, sh=62 * n_sh, el=25 * n_el, ha=22 * n_ha, splay=-16 * reload + 30 * h2)

        f.P.add('tail', r=18 * wind - 16 * h1 + 20 * reload - 26 * h2 + 9 * wob2)
        track_eyes_on_face(f)
    else:
        # Bulwark: heavy rooted far-arm club + visor jab (@0.48) -> dip -> thunderous dome-ram + cross-bash (@0.73)
        f.P.add('body',
                x=9.5 * wind - 14.0 * h1 + 4.0 * reload - 20.0 * h2,
                y=-5.5 * wind - 2.5 * h1 - 7.0 * reload - 4.0 * h2,
                r=-4.8 * wind + 6.2 * h1 - 3.6 * reload + 8.0 * h2)
        squash(f, 'body', -0.030 * wind - 0.020 * h1 - 0.035 * reload - 0.028 * h2, preserve=0.96, limit=0.038)
        f.P.add('neck', x=-6.0 * h1 - 11.0 * h2, y=-4.0 * reload - 6.0 * h2,
                r=-9.5 * wind + 18.0 * h1 - 8.5 * reload + 24.5 * h2)

        seat_cap(f, x=-3.0 * wind - 8.0 * h1 - 14.0 * h2, y=-12.0 * wind - 10.0 * h1 - 16.0 * h2,
                 r=-4.5 * wind + 9.0 * h1 - 4.0 * reload + 12.5 * h2 + 2.6 * wob1 + 3.8 * wob2)
        cap_brim(
            f,
            flare_l=-7 * wind - 12 * h1 + 9 * reload - 15 * h2 + 8 * wob2,
            flare_r=-5 * wind - 10 * h1 + 8 * reload - 13 * h2 + 8 * wob2,
            tip_l=-12 * wind - 18 * h1 + 15 * reload - 22 * h2 + 15 * wob2,
            tip_r=-9 * wind - 16 * h1 + 14 * reload - 20 * h2 + 14 * wob2,
        )

        arm_far(f, sh=10 * wind + 40 * h1 + 8 * h2, el=28 * h1 + 8 * h2, ha=20 * h1, splay=20 * h1)
        arm_near(f, sh=-20 * wind - 34 * h1 - 36 * reload + 42 * h2,
                 el=-14 * wind - 22 * h1 - 24 * reload + 28 * h2,
                 ha=-12 * reload + 22 * h2, splay=24 * h2)
        f.P.add('tail', r=14 * wind - 16 * h1 + 16 * reload - 24 * h2 + 7 * wob2)
        f.P.add('eye_0', y=-5.0 * h1 - 7.5 * h2)
        f.P.add('eye_1', y=-5.0 * h1 - 7.5 * h2)

    f.P.add('toe_far', r=3.8 * clamp(h1 + h2))
    f.P.add('toe_near', r=-2.8 * h1 - 3.5 * h2)
    squint = bump(t, 0.32, 0.48, 0.62) + bump(t, 0.61, 0.74, 0.96)
    f.P.add('eye_0', sy=-0.28 * clamp(squint))
    f.P.add('eye_1', sy=-0.36 * clamp(squint))
    return f


# ------------------------------------------------------------------ cast (1.50s, spore_release@0.60)
def cast(t):
    f = Frame()
    # Tight rooted tension inhale -> sneeze-tremor -> explosive symmetric spore-puff bloom @0.60
    inhale = key(t, (0, 0), (.24, .82), (.41, 1.0), (.48, .88), (.57, 0), (1.50, 0))
    pre_shiver = math.sin(TAU * 13.0 * t) * bump(t, 0.28, 0.42, 0.54)
    puff = key(t, (0, 0), (.46, 0), (.55, .72), (.60, 1.0), (.69, .95), (.86, .48), (1.08, -.14), (1.28, .04), (1.50, 0))
    shimmer = dkick(t, 0.60, 1.50, freq=5.4, damp=3.6, fade=0.22)

    f.P.add('body',
            x=3.5 * pre_shiver - 3.5 * puff,
            y=(-8.5 if TALL else -7.0) * inhale + (10.5 if TALL else 8.5) * puff,
            r=(5.5 if TALL else 4.0) * inhale - (3.5 if TALL else 2.2) * puff + 1.4 * pre_shiver)
    squash(f, 'body', -0.032 * inhale + 0.032 * puff + 0.006 * shimmer, preserve=0.92, limit=0.036)

    # Neck carries expressive recoil-then-bloom rise
    f.P.add('neck', y=(-12 if TALL else -10) * inhale + (14 if TALL else 12) * puff,
            r=8.5 * inhale - 6.0 * puff + 1.8 * pre_shiver)

    # Cap tucks tight shut like a loaded spore-sac -> snaps wide open puffing brims vigorously
    seat_cap(f,
             y=(-16 if not TALL else -14) * inhale - 2.0 * puff,
             r=5.5 * inhale - 3.0 * puff + 2.8 * shimmer,
             sx=-0.035 * inhale + 0.075 * puff,
             sy=-0.025 * inhale + 0.035 * puff)
    brim_lag = bump(t, 0.56, 0.70, 1.15)
    fl_base_l = 10.5 if TALL else 8.2
    fl_base_r = 12.2 if TALL else 9.8
    cap_brim(
        f,
        flare_l=-19 * inhale + fl_base_l * puff + 4.5 * shimmer + 2.5 * brim_lag,
        flare_r=-17 * inhale + fl_base_r * puff + 4.8 * shimmer + 2.5 * brim_lag,
        tip_l=-23 * inhale + 19.5 * puff + 9.5 * shimmer,
        tip_r=-21 * inhale + 21.0 * puff + 10.0 * shimmer,
    )

    arm_far(f, sh=(-12 if not TALL else -22) * inhale + (38 if TALL else 32) * puff + 6 * shimmer,
            el=(-16 if not TALL else -20) * inhale + 24 * puff,
            ha=(-12 if not TALL else -14) * inhale + 18 * puff,
            splay=-18 * inhale + 24 * puff)
    arm_near(f, sh=24 * inhale - (40 if TALL else 34) * puff - 6 * shimmer,
             el=20 * inhale - 24 * puff,
             ha=16 * inhale - 18 * puff,
             splay=-18 * inhale + 24 * puff)

    f.P.add('tail', r=-16 * inhale + 26 * puff + 9 * shimmer)
    f.P.add('toe_far', r=3.5 * inhale - 2.2 * puff)
    f.P.add('toe_near', r=3.5 * inhale - 2.2 * puff)

    eye_s = -0.76 * inhale + 0.28 * puff
    f.P.add('eye_0', y=(-6.0 if not TALL else -3.0) * inhale, sy=eye_s)
    f.P.add('eye_1', y=(-6.0 if not TALL else -3.0) * inhale, sy=eye_s + 0.04 * puff)
    return f


# ------------------------------------------------------------------ guard (1.50s, cap_set@0.56)
def guard(t):
    f = Frame()
    prep = bump(t, 0.0, 0.17, 0.34)
    lock = key(t, (0, 0), (.24, 0), (.42, .46), (.56, 1.0), (.92, 1.0), (1.18, -.08), (1.36, .03), (1.50, 0))
    thud = dkick(t, 0.56, 1.05, freq=6.0, damp=7.5, fade=0.14)

    if TALL:
        # Vanguard: coiled defensive parry tucked tightly under angled orange cap rim
        f.P.add('body', x=7.0 * lock, y=4.0 * prep - 10.0 * lock - 2.0 * thud, r=-2.5 * prep + 6.8 * lock)
        squash(f, 'body', 0.018 * prep - 0.034 * lock - 0.005 * thud, preserve=0.92, limit=0.038)
        f.P.add('neck', x=-5.0 * lock, y=-20.0 * lock, r=18.5 * lock)

        seat_cap(f, x=-8.0 * lock, y=1.5 * prep - 28.0 * lock - 4.0 * thud,
                 r=-3.0 * prep + 13.5 * lock + 2.8 * thud,
                 sx=0.06 * lock, sy=-0.02 * lock)
        cap_brim(
            f,
            flare_l=6 * prep - 18 * lock - 4.5 * thud,
            flare_r=6 * prep - 11 * lock - 3.5 * thud,
            tip_l=-22 * lock - 8 * thud,
            tip_r=-14 * lock - 6 * thud,
        )
        # Raised whip-arm guard across front, near arm coiled low for counter-strike
        arm_far(f, sh=30 * lock, el=30 * lock, ha=18 * lock, splay=-16 * lock)
        arm_near(f, sh=-24 * lock, el=24 * lock, ha=18 * lock, splay=-18 * lock)
        f.P.add('tail', r=18 * lock)
        f.P.add('eye_0', y=-6.0 * lock, sy=-0.34 * lock)
        f.P.add('eye_1', y=-6.0 * lock, sy=-0.40 * lock)
        track_eyes_on_face(f)
    else:
        # Bulwark: unmistakable stone riot-shield dome brace (heavy visor slammed low, arms locked!)
        f.P.add('body', x=5.0 * lock, y=3.5 * prep - 9.0 * lock - 2.0 * thud, r=-2.0 * prep + 4.8 * lock)
        squash(f, 'body', 0.015 * prep - 0.036 * lock - 0.004 * thud, preserve=0.96, limit=0.039)
        f.P.add('neck', x=-4.0 * lock, y=-18.0 * lock, r=12.5 * lock)

        seat_cap(f, x=-8.0 * lock, y=1.0 * prep - 38.0 * lock - 5.0 * thud,
                 r=-2.5 * prep + 11.0 * lock + 2.8 * thud,
                 sx=0.075 * lock, sy=-0.02 * lock)
        cap_brim(
            f,
            flare_l=5 * prep - 17 * lock - 4.5 * thud,
            flare_r=5 * prep - 14 * lock - 3.5 * thud,
            tip_l=-20 * lock - 7 * thud,
            tip_r=-17 * lock - 6 * thud,
        )
        # Rigid knotted knuckle-arms locked cross-chest & flank (cleanly above soil!)
        arm_far(f, sh=-10 * lock, el=-18 * lock, ha=-14 * lock, splay=-20 * lock)
        arm_near(f, sh=32 * lock, el=24 * lock, ha=18 * lock, splay=-20 * lock)
        f.P.add('tail', r=14 * lock)
        # Keep fierce squinting eyes tucked cleanly right beneath lowered stone visor rim
        f.P.add('eye_0', y=-15.0 * lock, sy=-0.38 * lock)
        f.P.add('eye_1', y=-16.0 * lock, sy=-0.44 * lock)

    f.P.add('toe_far', r=4.2 * lock)
    f.P.add('toe_near', r=3.8 * lock)
    return f


# ------------------------------------------------------------------ exchange (1.55s, sap_transfer@0.62)
def exchange(t):
    """Symbiotic sap wave rippling root -> body -> neck -> cap -> partner-facing limbs.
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
            x=dir_x * 12.0 * w_body,
            y=(-8.5 if TALL else -7.0) * draw + (9.5 if TALL else 7.5) * w_body + 2.0 * harmonic,
            r=-dir_x * (6.8 if TALL else 5.5) * w_body + 2.5 * draw)
    squash(f, 'body', -0.031 * draw + 0.029 * w_body + 0.007 * harmonic, preserve=0.92, limit=0.036)

    f.P.add('neck',
            x=dir_x * 7.0 * w_neck,
            y=-8.0 * draw + 12.0 * w_neck,
            r=-dir_x * 11.5 * w_neck + 3.5 * draw)

    seat_cap(f,
             y=-10.0 * draw + 1.0 * w_cap,
             r=-dir_x * 5.0 * w_cap + 2.4 * harmonic,
             sx=0.055 * w_cap,
             sy=0.025 * w_cap)
    cap_brim(
        f,
        flare_l=-11.0 * draw + (9.0 if TALL else 13.5) * w_cap + 4.0 * harmonic,
        flare_r=-11.0 * draw + (15.5 if TALL else 10.0) * w_cap + 4.0 * harmonic,
        tip_l=-15.0 * draw + 20.0 * w_tip,
        tip_r=-15.0 * draw + 21.0 * w_tip,
    )

    if TALL:
        arm_near(f, sh=16 * draw - 42 * w_cap, el=12 * draw - 30 * w_tip, ha=-24 * w_tip, splay=-12 * draw + 26 * w_cap)
        arm_far(f, sh=-12 * draw + 14 * w_body, splay=10 * w_body)
        f.P.add('tail', r=-10 * draw + 32 * w_cap + 7 * harmonic)
    else:
        arm_far(f, sh=-6 * draw + 40 * w_cap, el=28 * w_tip, ha=22 * w_tip, splay=-12 * draw + 26 * w_cap)
        arm_near(f, sh=12 * draw - 16 * w_body, splay=10 * w_body)
        f.P.add('tail', r=-8 * draw + 22 * w_cap + 6 * harmonic)

    f.P.add('toe_far', r=3.2 * draw)
    f.P.add('toe_near', r=3.2 * draw)
    f.P.add('eye_0', sy=-0.46 * draw + 0.16 * w_cap)
    f.P.add('eye_1', sy=-0.46 * draw + 0.16 * w_cap)
    return f


# ------------------------------------------------------------------ power_up (1.35s)
def power_up(t):
    """Proud rooted mushroom growth surge: tight brace -> crown rise, wide flaring gills & vigorous head shake."""
    f = Frame()
    squat = key(t, (0, 0), (.18, .85), (.30, 1.0), (.42, 0), (1.35, 0))
    tall = key(t, (0, 0), (.31, 0), (.48, .86), (.58, 1.0), (.88, .92), (1.06, -.12), (1.20, .05), (1.35, 0))
    shake = math.sin(TAU * 4.8 * (t - 0.50)) * bump(t, 0.48, 0.68, 1.00)
    shake_lag = math.sin(TAU * 4.8 * (t - 0.56)) * bump(t, 0.52, 0.72, 1.06)

    f.P.add('body',
            y=(-8.5 if TALL else -7.0) * squat + (11.0 if TALL else 9.0) * tall,
            r=3.2 * squat + 2.4 * shake)
    squash(f, 'body', -0.032 * squat + 0.032 * tall, preserve=0.92, limit=0.035)

    f.P.add('neck', y=-12.0 * squat + (14.0 if TALL else 12.0) * tall, r=6.0 * squat - 2.5 * tall + 8.0 * shake)

    seat_cap(f,
             y=-14.0 * squat - 2.0 * tall,
             r=4.0 * squat + 6.5 * shake,
             sx=-0.03 * squat + 0.08 * tall,
             sy=-0.02 * squat + 0.035 * tall)
    cap_brim(
        f,
        flare_l=-16 * squat + (10.0 if TALL else 8.0) * tall + 6.5 * shake_lag,
        flare_r=-15 * squat + (11.8 if TALL else 9.6) * tall - 6.5 * shake_lag,
        tip_l=-20 * squat + 18.5 * tall + 13.0 * shake_lag,
        tip_r=-19 * squat + 20.0 * tall - 13.0 * shake_lag,
    )

    arm_far(f, sh=(-10 if not TALL else -20) * squat + 40 * tall + 7 * shake,
            el=(-10 if not TALL else -16) * squat + 28 * tall,
            ha=20 * tall + 8 * shake_lag, splay=-16 * squat + 26 * tall)
    arm_near(f, sh=20 * squat - 42 * tall + 7 * shake,
             el=14 * squat - 28 * tall,
             ha=-20 * tall + 8 * shake_lag, splay=-16 * squat + 26 * tall)
    f.P.add('tail', r=-14 * squat + 26 * tall + 11 * shake_lag)

    f.P.add('eye_0', y=(-5.0 if not TALL else -2.0) * squat, sy=-0.38 * squat + 0.24 * tall)
    f.P.add('eye_1', y=(-5.0 if not TALL else -2.0) * squat, sy=-0.38 * squat + 0.24 * tall)
    return f


# ------------------------------------------------------------------ enrage (1.60s, root_snap@0.35, fury_bloom@0.70)
def enrage(t):
    """Two-stage grief->fury eruption when twin dies: rooted root-snap shudder @0.35 -> furious bloom roar @0.70."""
    f = Frame()
    fold = key(t, (0, 0), (.18, .80), (.30, 1.0), (.46, .92), (.58, 0), (1.60, 0))
    snap_jolt = bump(t, 0.32, 0.36, 0.48)
    snap_trem = math.sin(TAU * 15.0 * (t - 0.34)) * bump(t, 0.33, 0.38, 0.58)
    burst = key(t, (0, 0), (.48, 0), (.62, .72), (.70, 1.0), (.98, .92), (1.20, .28), (1.36, -.14), (1.60, 0))
    roar_trem = dkick(t, 0.70, 1.48, freq=9.5, damp=3.2, fade=0.22)
    brim_wob = dkick(t, 0.70, 1.60, freq=4.6, damp=3.2, fade=0.22)

    dir_twin = 1.0 if TALL else -1.0
    f.P.add('body',
            x=dir_twin * 5.5 * snap_jolt + 4.5 * snap_trem - 4.0 * burst + 2.2 * roar_trem,
            y=(-9.5 if TALL else -8.0) * fold + (12.0 if TALL else 9.5) * burst,
            r=(6.5 if TALL else 4.8) * fold + 2.4 * snap_trem - (4.0 if TALL else 2.8) * burst + 1.4 * roar_trem)
    # Subtle rooted tension — zero rubbery ballooning (|s-1| <= 0.038, ds <= 0.072!)
    squash(f, 'body', -0.035 * fold + 0.034 * burst, preserve=0.92, limit=0.038)

    f.P.add('neck',
            y=(-14 if TALL else -12) * fold + (15 if TALL else 13) * burst,
            r=12.5 * fold - dir_twin * 6.0 * snap_jolt - (11.5 if TALL else 9.5) * burst + 3.2 * roar_trem)

    # Fiercely roaring mushroom crown — lush curved dome flare without pinching top center triangles!
    seat_cap(f,
             y=(-18 if not TALL else -16) * fold - 4.0 * burst,
             r=7.0 * fold + 3.5 * snap_trem - 4.0 * burst + 3.4 * roar_trem,
             sx=-0.03 * fold + 0.085 * burst,
             sy=-0.02 * fold + 0.035 * burst)
    cap_brim(
        f,
        flare_l=-18 * fold + (9.5 if TALL else 7.8) * burst + 5.0 * brim_wob + 3.5 * snap_trem,
        flare_r=-16 * fold + (11.8 if TALL else 9.8) * burst + 5.2 * brim_wob - 3.5 * snap_trem,
        tip_l=-22 * fold + 19.0 * burst + 11.0 * brim_wob,
        tip_r=-20 * fold + 21.5 * burst + 11.5 * brim_wob,
    )

    # Clutch hard inward on root_snap -> wildly arched roaring monster claws on fury_bloom!
    arm_far(
        f,
        sh=(-12 if not TALL else -24) * fold + (48 if TALL else 38) * burst + 8 * roar_trem,
        el=(-14 if not TALL else -20) * fold + 32 * burst - 7 * roar_trem,
        ha=(-10 if not TALL else -14) * fold + 26 * burst,
        splay=-20 * fold + 30 * burst,
    )
    arm_near(
        f,
        sh=24 * fold - (50 if TALL else 40) * burst - 8 * roar_trem,
        el=20 * fold - 32 * burst + 7 * roar_trem,
        ha=16 * fold - 26 * burst,
        splay=-20 * fold + 30 * burst,
    )

    f.P.add('tail', r=-18 * fold + 30 * burst + 10 * brim_wob)
    f.P.add('toe_far', r=4.2 * fold - 2.8 * burst)
    f.P.add('toe_near', r=4.2 * fold - 2.8 * burst)

    eye_val = -0.74 * fold + 0.34 * burst + 0.06 * roar_trem
    f.P.add('eye_0', y=(-7.0 if not TALL else -3.0) * fold, sy=eye_val)
    f.P.add('eye_1', y=(-7.0 if not TALL else -3.0) * fold, sy=eye_val)
    track_eyes_on_face(f)
    return f


# ------------------------------------------------------------------ hurt (0.62s)
def hurt(t):
    f = Frame()
    h = key(t, (0, 0), (.07, 1.0), (.15, .74), (.31, -.22), (.45, .08), (.54, -.02), (.62, 0))
    lag = key(t, (0, 0), (.05, -.25), (.14, 1.0), (.26, .42), (.40, -.26), (.52, .08), (.62, 0))
    tip_lag = key(t, (0, 0), (.08, -.32), (.19, 1.05), (.34, .28), (.47, -.22), (.62, 0))

    # Rooted hit recoil: Vanguard dx ~ 19.5px, Bulwark dx ~ 17.1px (strictly <= 24px!)
    f.P.add('body',
            x=(16.0 if TALL else 14.0) * h,
            y=-5.5 * bump(t, 0.0, 0.09, 0.28),
            r=(-9.2 if TALL else -7.2) * h)
    squash(f, 'body', -0.032 * bump(t, 0.0, 0.09, 0.28) + 0.018 * bump(t, 0.22, 0.34, 0.56),
           preserve=0.92, limit=0.036)

    # Sharp whiplash snap-back concentrates in neck, cap & brims!
    f.P.add('neck', x=(8.0 if TALL else 6.0) * lag, r=(-20.0 if TALL else -16.0) * lag)
    seat_cap(f, r=(-9.5 if TALL else -7.0) * lag, y=1.0 * bump(t, 0.02, 0.12, 0.34))
    cap_brim(
        f,
        flare_l=14.0 * lag,
        flare_r=-13.0 * lag,
        tip_l=22.0 * tip_lag,
        tip_r=-20.0 * tip_lag,
    )

    arm_far(f, sh=30 * h, el=26 * lag, ha=20 * tip_lag, splay=22 * clamp(h))
    arm_near(f, sh=-30 * h, el=-26 * lag, ha=-20 * tip_lag, splay=22 * clamp(h))
    f.P.add('tail', r=-18 * lag)
    f.P.add('toe_far', r=-3.5 * clamp(h))
    f.P.add('toe_near', r=3.2 * clamp(h))

    f.P.add('eye_0', sy=-0.78 * bump(t, 0.0, 0.08, 0.38))
    f.P.add('eye_1', sy=-0.82 * bump(t, 0.01, 0.09, 0.42))
    track_eyes_on_face(f)
    return f


# ------------------------------------------------------------------ die (1.90s, cap_land@1.25) & revive (1.70s)
def _apply_dead_bulwark(f, hb, hn, hc, hl, hr, ha, he0, he1, htoe, tint_u):
    """Bulwark rest dead pose — 「石盔闭盖 / 菌盾坐沉」 (upright closed burial-stone helmet!).

    All params in [0, 1]; all=1.0 defines EXACT resting pose shared by die(1.90) and revive(0.00).
    Feet stay 100% anchored on floor y=0; body stays upright (r=+1.5°, |r|<=4°, |s-1|<=0.038).
    """
    f.P.add('body', x=0.0, y=-13.0 * hb, r=1.5 * hb, sx=0.036 * hb, sy=-0.036 * hb)
    f.P.add('neck', x=0.0, y=-24.0 * hn, r=1.5 * hn, sx=0.035 * hn, sy=-0.045 * hn)

    # Massive blue-green armored dome slams straight DOWN over face like a closed medieval visor!
    # Slight +5.5° tilt balances rest pose's higher-left brim into a symmetrical weeping bell / stone dome.
    seat_cap(f, x=5.0 * hc, y=-78.0 * hc, r=5.5 * hc, sx=0.048 * hc, sy=0.025 * hc)

    # Outer brims drape symmetrically down around BOTH sides forming a closed weeping bell/tombstone!
    cap_brim(
        f,
        flare_l=-29.0 * hl,
        flare_r=-23.0 * hr,
        tip_l=-30.0 * hl,
        tip_r=-26.0 * hr,
    )

    # Root-arms fold INWARD & DOWN stiffly like knotted dry bark tucked neatly under the closed dome rim
    arm_far(f, sh=-18.0 * ha, el=-28.0 * ha, ha=-22.0 * ha, splay=-22.0 * ha)
    arm_near(f, sh=28.0 * ha, el=28.0 * ha, ha=22.0 * ha, splay=-22.0 * ha)
    f.P.add('arm_near', x=-3.0 * ha, y=-18.0 * hc)

    f.P.add('tail', r=-14.0 * hb)
    # Feet stay strictly anchored (zero translate, zero rotate); tiny root-toes grip deeper into soil
    f.P.add('toe_far', r=4.2 * htoe)
    f.P.add('toe_near', r=3.8 * htoe)

    # Eyes close asynchronously AND tuck neatly beneath the lowered dark visor lip (avoiding floating on dome)
    f.P.add('eye_0', y=-34.0 * hc, sy=-0.91 * he0)
    f.P.add('eye_1', y=-37.0 * hc, sy=-0.91 * he1)
    lerp_tint(f, BULWARK_DIE_TINT, tint_u)


def _apply_dead_vanguard(f, hb, hn, hc, hl, hr, haf, han, he, tint_u):
    """Vanguard rest dead pose — 「折茎枯萎 / 鞭根垂死」 (snapped mid-stem S-kink broken parasol!).

    All params in [0, 1]; all=1.0 defines EXACT resting pose shared by die(1.90) and revive(0.00).
    Lower body leans RIGHT-back (-8.5°) while upper neck snaps sharply LEFT-down (+34.0°)!
    """
    f.P.add('body', x=4.5 * hb, y=-6.0 * hb, r=-8.5 * hb, sx=0.024 * hb, sy=-0.032 * hb)
    f.P.add('neck', x=-2.0 * hn, y=-18.0 * hn, r=34.0 * hn, sx=0.020 * hn, sy=-0.035 * hn)

    # Orange-red cap drops crookedly LEFT-down like a snapped broken parasol; seat_cap seals forehead notch!
    seat_cap(f, x=4.0 * hc, y=-10.0 * hc, r=21.0 * hc, sx=-0.015 * hc, sy=-0.025 * hc)

    # Broken parasol brims: left brim folds deep toward floor; inner right stays low covering stem shadow
    # while outer right tip hooks slack upward-right like a warped broken umbrella rib!
    cap_brim(
        f,
        flare_l=-21.0 * hl,
        flare_r=-2.0 * hr,
        tip_l=-25.0 * hl,
        tip_r=19.0 * hr,
    )

    # BOTH long root-arms hang slack & dead-vertical dangling toward floor with loose splayed claw fingers!
    arm_far(f, sh=-34.0 * haf, el=-2.0 * haf, ha=4.0 * haf, splay=16.0 * haf)
    arm_near(f, sh=24.0 * han, el=10.0 * han, ha=6.0 * han, splay=18.0 * han)

    f.P.add('tail', r=-18.0 * hb)
    # Feet stay strictly anchored to cave soil (y=0)
    f.P.add('toe_far', r=-2.0 * hb)
    f.P.add('toe_near', r=2.5 * hb)

    f.P.add('eye_0', y=-5.0 * hc, sy=-0.89 * he)
    f.P.add('eye_1', y=-5.0 * hc, sy=-0.89 * he)
    lerp_tint(f, VANGUARD_DIE_TINT, tint_u)


def die(t):
    f = Frame()
    if TALL:
        # ---- VANGUARD DIE (1.90s, cap_land@1.25s): 「折茎枯萎 / 鞭根垂死」 ----
        # Beat 1 (0.00-0.32s): sharp whiplash snap-back RIGHT, clutching near whip-arm to chest
        whip = hold(t, 0.0, 0.08, 0.21, 0.34)
        clutch = hold(t, 0.02, 0.11, 0.24, 0.38)
        # Beat 2 (0.30-1.02s): unmistakable mid-stem S-kink break (body leans right-back, neck snaps left-down!)
        hb = key(t, (0, 0), (.28, 0), (.48, .54), (.74, .88), (.96, 1.0), (1.90, 1.0))
        hn = key(t, (0, 0), (.31, 0), (.46, .36), (.60, .74), (.82, .94), (1.02, 1.0), (1.90, 1.0))
        crack_vib = math.sin(TAU * 15.0 * t) * bump(t, 0.38, 0.46, 0.56)
        # Beat 3 (0.88-1.42s, cap_land@1.25s): broken parasol drops crookedly, arms hang dead-vertical
        hc = key(t, (0, 0), (.36, 0), (.68, .28), (.92, .60), (1.14, .88), (1.25, 1.0), (1.90, 1.0))
        hl = key(t, (0, 0), (.54, 0), (.92, .40), (1.25, .92), (1.38, 1.0), (1.90, 1.0))
        hr = key(t, (0, 0), (.58, 0), (.96, .44), (1.26, .92), (1.40, 1.0), (1.90, 1.0))
        haf = ease(seg(t, 0.34, 1.12))
        han = ease(seg(t, 0.40, 1.18))
        # Eyes widen briefly in shock @0.07s, then wince shut @0.24s and stay shut
        eye_wide = bump(t, 0.0, 0.065, 0.15)
        he = clamp(ease(seg(t, 0.14, 0.32)) * 0.88 + ease(seg(t, 0.32, 0.85)) * 0.12)
        tint_u = ease(seg(t, 0.38, 1.56))

        _apply_dead_vanguard(f, hb, hn, hc, hl, hr, haf, han, he, tint_u)

        # Beat 1 whiplash overlay (keeping body dx well <= 16px: max x <= 10px!)
        if whip > 0.0:
            f.P.add('body', x=5.5 * whip, r=-3.0 * whip)
            f.P.add('neck', r=-16.0 * whip)
            f.P.add('cap', r=-8.5 * whip, y=-10.0 * whip)
            cap_brim(f, flare_l=10.0 * whip, flare_r=-8.5 * whip, tip_l=15.0 * whip, tip_r=-12.0 * whip)
            arm_far(f, sh=20.0 * whip, el=16.0 * whip, splay=18.0 * whip)
        if clutch > 0.0:
            # Near whip-arm clutches sharply inward toward chest in shock before dropping slack
            arm_near(f, sh=40.0 * clutch, el=40.0 * clutch, ha=26.0 * clutch, splay=-24.0 * clutch)
        if eye_wide > 0.0:
            f.P.add('eye_0', sy=0.28 * eye_wide)
            f.P.add('eye_1', sy=0.28 * eye_wide)

        # Mid-stem fibrous crack shiver during snap
        if abs(crack_vib) > 0.0:
            f.P.add('neck', r=2.6 * crack_vib)
            f.P.add('cap', r=2.2 * crack_vib)

        # Upward air drag on left parasol rim as cap falls toward cap_land@1.25s
        air = bump(t, 0.82, 1.08, 1.25)
        if air > 0.0:
            cap_brim(f, flare_l=10.5 * air, flare_r=4.0 * air, tip_l=15.0 * air, tip_r=7.0 * air)

        # Beat 3b (1.25-1.62s): heavy cushioned double-sway pendulum settle after cap_land!
        sway = dkick(t, 1.25, 1.62, freq=2.6, damp=4.2, fade=0.14)
        sway_arm = dkick(t, 1.27, 1.68, freq=2.3, damp=3.8, fade=0.15)
        cushion = bump(t, 1.21, 1.27, 1.42)
        if abs(sway) > 0.0 or cushion > 0.0:
            f.P.add('body', r=1.8 * sway)
            f.P.add('neck', r=-4.8 * sway)
            f.P.add('cap', r=-5.5 * sway, y=-3.5 * cushion)
            cap_brim(
                f,
                flare_l=10.0 * cushion - 5.5 * sway,
                flare_r=-4.0 * cushion + 5.5 * sway,
                tip_l=14.0 * cushion - 8.5 * sway,
                tip_r=-6.5 * cushion + 9.0 * sway,
            )
        if abs(sway_arm) > 0.0:
            arm_far(f, sh=5.5 * sway_arm, el=7.0 * sway_arm, ha=9.0 * sway_arm)
            arm_near(f, sh=-5.5 * sway_arm, el=-7.0 * sway_arm, ha=-9.0 * sway_arm)

        # Beat 4 (1.42-1.90s): ONE eerie post-mortem nerve twitch in hand_near & finger_near_a/b @1.58s!
        tw_env = bump(t, 1.50, 1.58, 1.76)
        if tw_env > 0.0:
            tw_wave = math.sin(TAU * 7.5 * (t - 1.51)) * tw_env
            tw_curl = bump(t, 1.52, 1.58, 1.67) - 0.45 * bump(t, 1.61, 1.66, 1.74)
            f.P.add('elbow_near', r=5.0 * tw_curl)
            f.P.add('hand_near', r=21.0 * tw_curl + 6.5 * tw_wave)
            f.P.add('finger_near_a', r=26.0 * tw_curl - 10.0 * tw_wave)
            f.P.add('finger_near_b', r=-23.0 * tw_curl + 9.0 * tw_wave)

        track_eyes_on_face(f)
    else:
        # ---- BULWARK DIE (1.90s, cap_land@1.25s): 「石盔闭盖 / 菌盾坐沉」 ----
        # Beat 1 (0.00-0.34s): heavy defiant impact shock — violent ±4px 16Hz stalk shudder & outward brace
        shudder_env = hold(t, 0.01, 0.08, 0.22, 0.34)
        shudder = math.sin(TAU * 16.0 * t) * shudder_env
        brace = hold(t, 0.0, 0.10, 0.23, 0.36)
        eye_shock = hold(t, 0.0, 0.08, 0.20, 0.32)

        # Beat 2 (0.32-0.86s): TWO-STAGE heavy buckling crunch (stubborn hitch @0.48-0.58s -> solid settle!)
        hb = key(t, (0, 0), (.30, 0), (.45, .44), (.57, .46), (.74, .88), (.88, .96), (1.25, 1.0), (1.90, 1.0))
        hn = key(t, (0, 0), (.32, 0), (.47, .42), (.59, .45), (.78, .88), (.92, .96), (1.25, 1.0), (1.90, 1.0))
        hitch_vib = math.sin(TAU * 14.0 * t) * bump(t, 0.45, 0.52, 0.60)
        # Root-arms lose strength and fold inward/down stiffly like knotted dry bark
        ha = key(t, (0, 0), (.34, 0), (.50, .34), (.60, .38), (.88, .92), (1.06, 1.0), (1.90, 1.0))

        # Beat 3 (0.78-1.38s, cap_land@1.25s): massive dome visor slams straight DOWN over face!
        hc = key(t, (0, 0), (.34, 0), (.56, .10), (.78, .18), (1.02, .52), (1.17, .88), (1.25, 1.0), (1.90, 1.0))
        hl = key(t, (0, 0), (.76, 0), (1.05, .40), (1.25, .92), (1.38, 1.0), (1.90, 1.0))
        hr = key(t, (0, 0), (.78, 0), (1.07, .42), (1.26, .92), (1.39, 1.0), (1.90, 1.0))

        # Asynchronous eye close behind lowered visor rim: eye_0 @0.95s, eye_1 @1.14s!
        he0 = clamp(0.72 * eye_shock + ease(seg(t, 0.62, 0.95)))
        he1 = clamp(0.72 * eye_shock + ease(seg(t, 0.80, 1.14)))
        htoe = clamp(0.80 * brace + ease(seg(t, 0.24, 0.82)))
        tint_u = ease(seg(t, 0.42, 1.60))

        _apply_dead_bulwark(f, hb, hn, hc, hl, hr, ha, he0, he1, htoe, tint_u)

        # Beat 1 defiant shudder & outward arm brace (body dx = ±4px -> peak-to-peak <= 8px!)
        if abs(shudder) > 0.0:
            f.P.add('body', x=4.0 * shudder, r=1.8 * shudder)
            f.P.add('neck', r=2.0 * shudder)
            f.P.add('cap', r=1.8 * shudder)
            cap_brim(f, flare_l=3.2 * shudder, flare_r=-3.2 * shudder, tip_l=5.0 * shudder, tip_r=-5.0 * shudder)
        if brace > 0.0:
            # Defiant outward brace for one heartbeat before buckling!
            arm_far(f, sh=22.0 * brace, el=12.0 * brace, ha=8.0 * brace, splay=16.0 * brace)
            arm_near(f, sh=-24.0 * brace, el=-14.0 * brace, ha=-8.0 * brace, splay=16.0 * brace)
            f.P.add('tail', r=10.0 * brace)

        # Stubborn hitch shudder at 0.50s
        if abs(hitch_vib) > 0.0:
            f.P.add('body', x=2.0 * hitch_vib, r=0.9 * hitch_vib)
            f.P.add('cap', r=1.4 * hitch_vib)

        # Slight upward aerodynamic lift of bell brims as the stone helmet drops fast (0.86-1.24s)
        fall_drag = bump(t, 0.86, 1.10, 1.24)
        if fall_drag > 0.0:
            cap_brim(f, flare_l=9.0 * fall_drag, flare_r=8.5 * fall_drag,
                     tip_l=14.0 * fall_drag, tip_r=13.0 * fall_drag)

        # Heavy damped stone-visor wobble-clunk @1.25s (cap_land)!
        clunk = dkick(t, 1.25, 1.54, freq=4.2, damp=7.0, fade=0.10)
        slam_sq = bump(t, 1.22, 1.26, 1.38)
        if abs(clunk) > 0.0 or slam_sq > 0.0:
            f.P.add('body', y=-2.0 * slam_sq + 1.5 * max(0.0, clunk), r=1.2 * clunk)
            f.P.add('cap', y=-4.5 * slam_sq + 5.5 * max(0.0, clunk), r=2.8 * clunk,
                    sx=0.028 * slam_sq, sy=-0.018 * slam_sq)
            cap_brim(
                f,
                flare_l=8.0 * slam_sq + 4.5 * clunk,
                flare_r=7.5 * slam_sq - 4.5 * clunk,
                tip_l=12.0 * slam_sq + 7.5 * clunk,
                tip_r=11.0 * slam_sq - 7.5 * clunk,
            )
            arm_far(f, sh=3.0 * clunk, ha=4.0 * clunk)
            arm_near(f, sh=-3.0 * clunk, ha=-4.0 * clunk)

        # Beat 4 (1.38-1.90s): quiet heavy tombstone stillness + ONE tiny dying tail-root tremor @1.55s!
        tail_trem = math.sin(TAU * 11.0 * (t - 1.48)) * bump(t, 1.47, 1.55, 1.68)
        if abs(tail_trem) > 0.0:
            f.P.add('tail', r=7.5 * tail_trem)
    return f


def revive(t):
    """Species-matched resurrection starting from EXACT die(1.90) pose & tint (reviveError == 0.0000)."""
    f = Frame()
    if TALL:
        # Vanguard: finger twitch -> lower stem re-centers -> snapped neck un-kinks -> parasol pops open!
        hb = 1.0 - ease(seg(t, 0.22, 1.04))
        hn = 1.0 - ease(seg(t, 0.34, 1.18))
        hc = 1.0 - ease(seg(t, 0.48, 1.30))
        hl = 1.0 - ease(seg(t, 0.56, 1.38))
        hr = 1.0 - ease(seg(t, 0.58, 1.40))
        haf = 1.0 - ease(seg(t, 0.36, 1.28))
        han = 1.0 - ease(seg(t, 0.32, 1.24))
        he = 1.0 - ease(seg(t, 0.54, 1.16))
        tint_u = 1.0 - ease(seg(t, 0.16, 1.24))

        _apply_dead_vanguard(f, hb, hn, hc, hl, hr, haf, han, he, tint_u)

        # Awakening vine-finger quiver biased upright (strictly 0 at t=0!)
        q_env = bump(t, 0.04, 0.18, 0.36)
        if q_env > 0.0:
            qv = 0.5 * (1.0 - math.cos(TAU * 9.0 * t)) * q_env
            f.P.add('neck', r=-3.0 * qv)
            f.P.add('hand_near', r=12.0 * qv)
            f.P.add('hand_far', r=-10.0 * qv)
            cap_brim(f, flare_l=4.5 * qv, flare_r=-2.5 * qv, tip_l=7.0 * qv, tip_r=4.0 * qv)

        pop = bump(t, 1.04, 1.30, 1.66)
        settle = dkick(t, 1.26, 1.70, freq=3.8, damp=5.0, fade=0.14)
        if pop > 0.0 or abs(settle) > 0.0:
            f.P.add('body', y=8.5 * pop, r=-2.2 * pop + 1.5 * settle)
            squash(f, 'body', 0.026 * pop, preserve=0.92, limit=0.032)
            f.P.add('neck', y=7.0 * pop, r=-3.5 * pop + 2.4 * settle)
            seat_cap(f, r=-2.5 * pop + 2.5 * settle)
            cap_brim(f, flare_l=11 * pop + 5 * settle, flare_r=13 * pop - 5 * settle,
                     tip_l=19 * pop + 9 * settle, tip_r=21 * pop - 9 * settle)
            arm_far(f, sh=22 * pop, el=16 * pop, splay=16 * pop)
            arm_near(f, sh=-22 * pop, el=-16 * pop, splay=16 * pop)
            f.P.add('tail', r=18 * pop)
            f.P.add('eye_0', sy=0.18 * pop)
            f.P.add('eye_1', sy=0.18 * pop)
        track_eyes_on_face(f)
    else:
        # Bulwark: heavy stone lid trembles -> pries visor up -> blinks awake asynchronously -> locks upright!
        hc = 1.0 - ease(seg(t, 0.24, 1.12))
        hl = 1.0 - ease(seg(t, 0.36, 1.26))
        hr = 1.0 - ease(seg(t, 0.38, 1.28))
        hb = 1.0 - ease(seg(t, 0.34, 1.16))
        hn = 1.0 - ease(seg(t, 0.40, 1.22))
        ha = 1.0 - ease(seg(t, 0.30, 1.24))
        he0 = 1.0 - ease(seg(t, 0.56, 1.02))
        he1 = 1.0 - ease(seg(t, 0.68, 1.16))
        htoe = 1.0 - ease(seg(t, 0.45, 1.26))
        tint_u = 1.0 - ease(seg(t, 0.18, 1.26))

        _apply_dead_bulwark(f, hb, hn, hc, hl, hr, ha, he0, he1, htoe, tint_u)

        # Heavy stone helmet quiver trying to heave itself back open (strictly 0 at t=0!)
        q_env = bump(t, 0.05, 0.20, 0.38)
        if q_env > 0.0:
            qv = 0.5 * (1.0 - math.cos(TAU * 8.5 * t)) * q_env
            f.P.add('cap', y=7.0 * qv, r=2.0 * math.sin(TAU * 8.5 * t) * q_env)
            cap_brim(f, flare_l=5.0 * qv, flare_r=5.0 * qv, tip_l=7.5 * qv, tip_r=7.5 * qv)

        pop = bump(t, 1.04, 1.30, 1.66)
        settle = dkick(t, 1.26, 1.70, freq=3.4, damp=4.8, fade=0.14)
        if pop > 0.0 or abs(settle) > 0.0:
            f.P.add('body', y=7.0 * pop, r=-1.6 * pop + 1.2 * settle)
            squash(f, 'body', 0.025 * pop, preserve=0.96, limit=0.032)
            f.P.add('neck', y=6.5 * pop, r=-2.0 * pop + 1.8 * settle)
            seat_cap(f, r=-1.8 * pop + 2.2 * settle)
            cap_brim(f, flare_l=9.5 * pop + 5 * settle, flare_r=11 * pop - 5 * settle,
                     tip_l=16 * pop + 8 * settle, tip_r=18 * pop - 8 * settle)
            arm_far(f, sh=18 * pop, splay=14 * pop)
            arm_near(f, sh=-18 * pop, splay=14 * pop)
            f.P.add('tail', r=14 * pop)
            f.P.add('eye_0', sy=0.14 * pop)
            f.P.add('eye_1', sy=0.14 * pop)
    return f


# ------------------------------------------------------------------ summon (1.40s)
def summon(t):
    """Earthy mushroom-bud unfurl -> proud sprout pop (formed via lowered dome & folded brims, NOT squash!)."""
    f = Frame()
    bud = 1.0 - ease(seg(t, 0.16, 0.72))
    wiggle = math.sin(TAU * 7.5 * t) * bump(t, 0.06, 0.28, 0.56)
    pop = key(t, (0, 0), (.46, 0), (.74, 1.0), (.86, .82), (1.06, -.12), (1.24, .04), (1.40, 0))
    wob = dkick(t, 0.72, 1.40, freq=4.0, damp=4.2, fade=0.18)

    f.P.add('body',
            y=(-11.0 if TALL else -9.5) * bud + (9.5 if TALL else 7.5) * pop,
            r=4.2 * bud + 2.4 * wiggle - 1.8 * pop)
    squash(f, 'body', -0.036 * bud + 0.028 * pop, preserve=0.92, limit=0.038)

    f.P.add('neck', y=(-20.0 if TALL else -18.0) * bud + 11.0 * pop, r=6.5 * bud + 2.2 * wiggle - 2.5 * pop)
    seat_cap(f,
             y=(-46.0 if TALL else -52.0) * bud - 1.5 * pop,
             r=4.5 * bud - 2.0 * pop + 2.8 * wob,
             sx=-0.02 * bud + 0.065 * pop, sy=-0.02 * bud + 0.03 * pop)
    cap_brim(
        f,
        flare_l=-23 * bud + 12.5 * pop + 6.5 * wob,
        flare_r=-20 * bud + 15.0 * pop + 6.5 * wob,
        tip_l=-26 * bud + 21.0 * pop + 12.0 * wob,
        tip_r=-23 * bud + 23.0 * pop + 12.0 * wob,
    )

    arm_far(f, sh=(-14 if not TALL else -24) * bud + 28 * pop,
            el=(-18 if not TALL else -14) * bud + 20 * pop,
            ha=-14 * bud + 14 * pop, splay=-18 * bud + 20 * pop)
    arm_near(f, sh=24 * bud - 28 * pop,
             el=20 * bud - 20 * pop,
             ha=14 * bud - 14 * pop, splay=-18 * bud + 20 * pop)
    if not TALL:
        f.P.add('arm_near', y=-10.0 * bud)
    f.P.add('tail', r=-14 * bud + 22 * pop + 7 * wob)

    f.P.add('eye_0', y=(-20.0 if not TALL else -12.0) * bud, sy=-0.84 * bud + 0.14 * pop)
    f.P.add('eye_1', y=(-22.0 if not TALL else -12.0) * bud, sy=-0.84 * bud + 0.14 * pop)
    blink_eyes(f, t, 0.96, close_dt=0.065, open_dt=0.15, depth=0.78, stereo=0.03)
    track_eyes_on_face(f)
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
