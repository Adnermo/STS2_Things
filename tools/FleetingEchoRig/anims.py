"""V3 Master-Craft spectral choreography for Fleeting Echo (fleeting_echo, 余影魔).

Coordinate convention (Spine 4.2, y-up, +r CCW, facing LEFT toward player):
  - root at floor origin; torso at (2, 462), chest at (-20, 592), waist at (5, 313).
  - Semantic helpers normalize left/right signs and route tight asymmetric bends
    (notably upper_right_3, lower_left_3, upper_left_finger_0_1/3_1) across adjacent
    segments so silhouettes read boldly with zero weighted-mesh triangle inversion.
  - Lower arm grounding uses an analytical elbow-safe 2-link pre-solve that feeds
    rigdef.post's FABRIK solver exact reachable floor targets (zero flips, zero slide).

V3 Craft Principles:
  - ZERO cheap whole-body scaling: torso, waist, and all arm/digit bones stay locked at
    1.00 x 1.00 across all 12 clips (including die, summon, revive). chest scale span is
    capped strictly <= 0.036 (0.982..1.018); all bones keep min_sy >= 0.88.
  - Tight torso translation (dx halved vs V2): menacing reach is driven by spine torsion
    (waist/torso/chest counter-twist), grounded lower-claw weight transfer, staggered
    5-joint shoulder->humerus->elbow->wrist whip-lag, and asynchronous 3-joint digits.
  - Signature staggered 22-slot per-slot `rgba` timelines:
      * die (1.90s, dissolve@1.10s): erratic core heartbeat destabilization -> staggered
        inward clutch gripping the failing star core -> asymmetric rib peeling -> sequential
        ghostly cyan dissolution (fingertips -> upper arms -> lower arms -> body/trails ->
        outer core needles -> haunting lone blue star `core` flickering twice before vanishing).
      * summon (1.50s): exact reverse condensation from igniting star core outward to claws.
      * revive (1.50s): double-spark core reignition -> inward-clutched coalescence -> gasping
        arched tear-open resurgence.

Reproducible deployment (patches ONLY `animations` onto a baseline .spjson):
  python anims.py --baseline <baseline.spjson> --out <target.spjson>
"""
import argparse
import importlib.util
import json
import math
import os
import sys
from pathlib import Path

_SHARED = str(Path(__file__).resolve().parent.parent / 'CaveMawRig')
if _SHARED not in sys.path:
    sys.path.insert(0, _SHARED)

from rigutil import Frame, TAU, clamp, key, bump, hold, kick, ease, ease_in, ease_out, seg

ANIMS = {
    'idle_loop': (6.0, True),
    'attack': (1.25, False),
    'sweep': (1.40, False),
    'grasp': (1.50, False),
    'pulse': (1.55, False),
    'scatter': (1.65, False),
    'hurt': (0.60, False),
    'cast': (1.40, False),
    'power_up': (1.20, False),
    'revive': (1.50, False),
    'summon': (1.50, False),
    'die': (1.90, False),
}

ARMS = ['upper_left', 'upper_right', 'lower_left', 'lower_right']
CORE = ['core_top', 'core', 'core_mid', 'core_low']
DIGITS = {name: (4 if name == 'upper_left' else 3) for name in ARMS}

# Exact 22 visible slots in baseline fleeting_echo.spjson (excluding ARROW_HIT_BACK / FRONT).
VISIBLE_SLOTS = [
    'upper_left',
    'upper_left_digit0', 'upper_left_digit1', 'upper_left_digit2', 'upper_left_digit3',
    'upper_right',
    'upper_right_digit0', 'upper_right_digit1', 'upper_right_digit2',
    'lower_right',
    'lower_right_digit0', 'lower_right_digit1', 'lower_right_digit2',
    'body',
    'lower_left',
    'lower_left_digit0', 'lower_left_digit1', 'lower_left_digit2',
    'core_top', 'core', 'core_mid', 'core_low',
]

# Semantic sign maps:
# UP_SGN   : +lift raises arm upward toward ceiling.
# OPEN_SGN : +open straightens/flares forearm outward away from body centerline.
UP_SGN = {
    'upper_left': -1.0,
    'upper_right': 1.0,
    'lower_left': -1.0,
    'lower_right': 1.0,
}
OPEN_SGN = {
    'upper_left': 1.0,
    'upper_right': -1.0,
    'lower_left': -1.0,
    'lower_right': 1.0,
}

# Anatomical per-digit curl (+r clenches into palm) & radial spread (+r fans outward).
DIGIT_CURL_SGN = {
    'upper_left': [-1.0, -1.0, -0.95, 1.0],
    'upper_right': [1.0, 1.0, -0.95],
    'lower_left': [1.0, 0.9, -1.0],
    'lower_right': [1.0, -0.9, -1.0],
}
DIGIT_SPREAD_SGN = {
    'upper_left': [1.0, 0.28, -0.52, -1.0],
    'upper_right': [-1.0, -0.22, 0.95],
    'lower_left': [-1.0, -0.05, 1.0],
    'lower_right': [-1.0, 0.05, 1.0],
}

# Safe per-bone rotation limits with margin inside weighted-mesh fold boundaries.
ROT_LIMITS = {
    'chest': (-34, 34),
    'waist': (-44, 40),
    # trail_left and trail_right share gaussian weight (~25% near tips) on body mesh;
    # keep individual bends fluid while avoiding extreme opposite tip splitting.
    'trail_left': (-26, 12),
    'trail_left_1': (-28, 15),
    'trail_left_2': (-26, 22),
    'trail_left_3': (-30, 26),
    'trail_right': (-14, 26),
    'trail_right_1': (-18, 28),
    'trail_right_2': (-24, 26),
    'trail_right_3': (-28, 30),
    'upper_left_1': (-65, 42),
    'upper_left_2': (-30, 65),
    'upper_left_3': (-26, 65),
    'upper_left_4': (-50, 65),
    'upper_right_1': (-46, 66),
    'upper_right_2': (-65, 16),
    'upper_right_3': (-58, 7),
    'upper_right_4': (-62, 48),
    'lower_left_1': (-60, 52),
    'lower_left_2': (-62, 62),
    'lower_left_3': (-38, 6),
    'lower_left_4': (-20, 50),
    'lower_right_1': (-60, 60),
    'lower_right_2': (-62, 52),
    'lower_right_3': (-56, 26),
    'lower_right_4': (-20, 60),
    # Tight asymmetric phalanges (j0 is safely +/-90 on all digits)
    'upper_left_finger_0_1': (-6, 55),
    'upper_left_finger_0_2': (-24, 58),
    'upper_left_finger_1_1': (-22, 58),
    'upper_left_finger_2_1': (-56, 56),
    # digit3 j1+j2 positive together pinches at >~5 deg total; route clench into j0!
    'upper_left_finger_3_1': (-55, 0.5),
    'upper_left_finger_3_2': (-55, 2.0),
    'upper_right_finger_0_1': (-55, 8),
    'upper_right_finger_0_2': (-36, 40),
    'upper_right_finger_1_1': (-40, 58),
    'upper_right_finger_2_1': (-56, 30),
    'lower_left_finger_0_1': (-56, 48),
    'lower_left_finger_1_1': (-56, 22),
    'lower_right_finger_0_1': (-56, 15),
    'lower_right_finger_1_1': (-36, 58),
}

# Rest coordinates in Spine space S(p) = (p.x - 768, 964 - p.y) matching rigdef.py
_ORIGIN = (768.0, 964.0)
_SETUP = {
    'root': (0.0, 0.0),
    'torso': (770.0 - _ORIGIN[0], _ORIGIN[1] - 502.0),
    'lower_left_socket': (644.0 - _ORIGIN[0], _ORIGIN[1] - 472.0),
    'lower_left_0': (644.0 - _ORIGIN[0], _ORIGIN[1] - 472.0),
    'lower_left_1': (533.0 - _ORIGIN[0], _ORIGIN[1] - 559.0),
    'lower_left_2': (346.0 - _ORIGIN[0], _ORIGIN[1] - 653.0),
    'lower_left_3': (268.0 - _ORIGIN[0], _ORIGIN[1] - 755.0),
    'lower_left_4': (320.0 - _ORIGIN[0], _ORIGIN[1] - 841.0),
    'lower_right_socket': (864.0 - _ORIGIN[0], _ORIGIN[1] - 487.0),
    'lower_right_0': (864.0 - _ORIGIN[0], _ORIGIN[1] - 487.0),
    'lower_right_1': (1007.0 - _ORIGIN[0], _ORIGIN[1] - 581.0),
    'lower_right_2': (1176.0 - _ORIGIN[0], _ORIGIN[1] - 692.0),
    'lower_right_3': (1263.0 - _ORIGIN[0], _ORIGIN[1] - 756.0),
    'lower_right_4': (1259.0 - _ORIGIN[0], _ORIGIN[1] - 842.0),
}
_LOCAL_VEC = {}
for _nm in ('lower_left', 'lower_right'):
    _LOCAL_VEC[_nm + '_socket'] = (
        _SETUP[_nm + '_socket'][0] - _SETUP['torso'][0],
        _SETUP[_nm + '_socket'][1] - _SETUP['torso'][1],
    )
    _LOCAL_VEC[_nm + '_0'] = (0.0, 0.0)
    for _i in range(1, 5):
        _p = _SETUP[f'{_nm}_{_i - 1}']
        _c = _SETUP[f'{_nm}_{_i}']
        _LOCAL_VEC[f'{_nm}_{_i}'] = (_c[0] - _p[0], _c[1] - _p[1])

_ARM_PREFIXES = ('upper_left', 'upper_right', 'lower_left', 'lower_right')


def _rot2(v, deg):
    rd = math.radians(deg)
    c, s = math.cos(rd), math.sin(rd)
    return (c * v[0] - s * v[1], s * v[0] + c * v[1])


def _wrap(deg):
    return (deg + 180.0) % 360.0 - 180.0


def _solve_lower_chain_world(P, name):
    """Forward kinematics for torso -> socket -> arm_0..4 returning world wrist & socket transform."""
    tr, tx, ty, tsx, tsy = P.get('torso', (0.0, 0.0, 0.0, 1.0, 1.0))
    px = _SETUP['torso'][0] + tx
    py = _SETUP['torso'][1] + ty
    ang_s = tr
    sr, sx, sy, ssx, ssy = P.get(name + '_socket', (0.0, 0.0, 0.0, 1.0, 1.0))
    lv = _LOCAL_VEC[name + '_socket']
    off = _rot2(((lv[0] + sx) * tsx, (lv[1] + sy) * tsy), tr)
    ox, oy = px + off[0], py + off[1]
    sock_ang = ang_s + sr
    wx, wy = ox, oy
    wang = sock_ang
    for i in range(4):
        br, bx, by, bsx, bsy = P.get(f'{name}_{i}', (0.0, 0.0, 0.0, 1.0, 1.0))
        wang += br
        cl = _LOCAL_VEC[f'{name}_{i + 1}']
        step = _rot2((cl[0] * bsx, cl[1] * bsy), wang)
        wx += step[0]
        wy += step[1]
    return (ox, oy), sock_ang, (wx, wy)


def ground_lower_arms(f, supports):
    """Analytical elbow-safe 2-link grounding that seeds rigdef.post's FABRIK exactly.

    Pre-solves lower_left / lower_right across (_0, _1, _2) with anatomical outward elbow
    curvature while pinning _3 inside its fold-free angle budget, then passes the exact
    reachable floor target to f.extra['support'] so rigdef.post leaves _3 un-popped and
    never flips a crouched wrist 170 degrees backward.
    """
    sup_out = {}
    off_out = {}
    for name, strength in supports.items():
        s = clamp(strength)
        if s <= 1e-4:
            continue
        origin, sock_ang, fk_wrist = _solve_lower_chain_world(f.P, name)
        rest_w = _SETUP[f'{name}_4']
        l1 = _LOCAL_VEC[f'{name}_1']
        l2 = _LOCAL_VEC[f'{name}_2']
        l3 = _LOCAL_VEC[f'{name}_3']
        l4 = _LOCAL_VEC[f'{name}_4']

        raw_dx = rest_w[0] - origin[0]
        raw_dy = rest_w[1] - origin[1]
        raw_d = math.hypot(raw_dx, raw_dy)
        rest_d = math.hypot(
            _SETUP[f'{name}_4'][0] - _SETUP[f'{name}_0'][0],
            _SETUP[f'{name}_4'][1] - _SETUP[f'{name}_0'][1],
        )
        stretch_ratio = clamp((raw_d - rest_d) / 48.0, -1.0, 1.0)

        if name == 'lower_left':
            r1 = 10.0 * max(0.0, -stretch_ratio)
            r3 = clamp(-18.0 * max(0.0, stretch_ratio) + 2.0 * max(0.0, -stretch_ratio), -26.0, 2.5)
            bend_sgn = -1.0  # elbow bows UP-LEFT
        else:
            r1 = -10.0 * max(0.0, -stretch_ratio)
            r3 = clamp(19.0 * max(0.0, stretch_ratio) - 6.0 * max(0.0, -stretch_ratio), -24.0, 21.0)
            bend_sgn = 1.0   # elbow bows UP-RIGHT

        l2r = _rot2(l2, r1)
        v_up = (l1[0] + l2r[0], l1[1] + l2r[1])
        l4r = _rot2(l4, r3)
        v_lo = (l3[0] + l4r[0], l3[1] + l4r[1])
        L1 = math.hypot(v_up[0], v_up[1])
        L2 = math.hypot(v_lo[0], v_lo[1])
        max_r = L1 + L2 - 6.0
        min_r = abs(L1 - L2) + 38.0

        tx, ty = rest_w[0], rest_w[1]
        d_floor = math.hypot(tx - origin[0], ty - origin[1])
        if d_floor > max_r:
            dy = ty - origin[1]
            if abs(dy) < max_r - 2.0:
                hx = math.sqrt(max(0.0, max_r * max_r - dy * dy))
                tx = origin[0] + (hx if tx >= origin[0] else -hx)
            else:
                ux = (tx - origin[0]) / max(d_floor, 1e-6)
                uy = (ty - origin[1]) / max(d_floor, 1e-6)
                tx, ty = origin[0] + ux * max_r, origin[1] + uy * max_r
        elif d_floor < min_r:
            dy = ty - origin[1]
            if abs(dy) < min_r - 2.0:
                hx = math.sqrt(max(0.0, min_r * min_r - dy * dy))
                tx = origin[0] + (hx if tx >= origin[0] else -hx)

        bx = fk_wrist[0] * (1.0 - s) + tx * s
        by = fk_wrist[1] * (1.0 - s) + ty * s
        D = math.hypot(bx - origin[0], by - origin[1])
        if D > max_r:
            ux = (bx - origin[0]) / D
            uy = (by - origin[1]) / D
            bx, by = origin[0] + ux * max_r, origin[1] + uy * max_r
            D = max_r
        elif D < min_r:
            ux = (bx - origin[0]) / max(D, 1e-6)
            uy = (by - origin[1]) / max(D, 1e-6)
            bx, by = origin[0] + ux * min_r, origin[1] + uy * min_r
            D = min_r

        cos_a = clamp((L1 * L1 + D * D - L2 * L2) / max(2.0 * L1 * D, 1e-6), -1.0, 1.0)
        alpha = math.acos(cos_a)
        base_th = math.atan2(by - origin[1], bx - origin[0])
        th1 = base_th + bend_sgn * alpha
        ex = origin[0] + L1 * math.cos(th1)
        ey = origin[1] + L1 * math.sin(th1)
        th2 = math.atan2(by - ey, bx - ex)

        v_up_ang = math.degrees(math.atan2(v_up[1], v_up[0]))
        v_lo_ang = math.degrees(math.atan2(v_lo[1], v_lo[0]))
        ik_r0 = _wrap(math.degrees(th1) - sock_ang - v_up_ang)
        ik_r2 = _wrap(math.degrees(th2) - (sock_ang + ik_r0 + r1) - v_lo_ang)

        def _set_rot(bn, val):
            _, x, y, sx_, sy_ = f.P.get(bn, (0.0, 0.0, 0.0, 1.0, 1.0))
            lim = ROT_LIMITS.get(bn)
            if lim is not None:
                val = clamp(val, lim[0], lim[1])
            f.P[bn] = (val, x, y, sx_, sy_)

        blend = ease(seg(s, 0.0, 0.35))
        for bn, ikv in ((f'{name}_0', ik_r0), (f'{name}_1', r1), (f'{name}_2', ik_r2), (f'{name}_3', r3)):
            fkv = f.P.get(bn, (0.0, 0.0, 0.0, 1.0, 1.0))[0]
            _set_rot(bn, fkv * (1.0 - blend) + ikv * blend)

        # Counter-rotate wrist gently so planted claws rest flush on the ground
        world_r3 = (
            sock_ang
            + f.P[f'{name}_0'][0] + f.P[f'{name}_1'][0]
            + f.P[f'{name}_2'][0] + f.P[f'{name}_3'][0]
        )
        w_cur = f.P.get(f'{name}_4', (0.0, 0.0, 0.0, 1.0, 1.0))[0]
        _set_rot(f'{name}_4', w_cur * (1.0 - s * 0.85) + (-_wrap(world_r3)) * (s * 0.85))

        if s >= 0.35:
            _, _, solved_w = _solve_lower_chain_world(f.P, name)
            sup_out[name] = s
            off_out[name] = (solved_w[0] - rest_w[0], solved_w[1] - rest_w[1])

    f.extra['support'] = sup_out
    if off_out:
        f.extra['support_offsets'] = off_out


def sanitize(f):
    """Enforce fold-free joint bounds, strict zero whole-body scaling, and exact grounding."""
    for bn, (r, x, y, sx, sy) in list(f.P.items()):
        lim = ROT_LIMITS.get(bn)
        if lim is not None:
            r = clamp(r, lim[0], lim[1])
        if bn in ('torso', 'waist', 'root') or bn.startswith(_ARM_PREFIXES):
            sx, sy = 1.0, 1.0
        elif bn == 'chest':
            # Hard ceiling: total scale span ds <= 0.036 (< 0.04) across every clip.
            sx = clamp(sx, 0.982, 1.018)
            sy = clamp(sy, 0.982, 1.018)
        else:
            # Ribs, trails, and star core stack keep min_sy >= 0.88 on all clips.
            sx = clamp(sx, 0.88, 1.38)
            sy = clamp(sy, 0.88, 1.38)
        f.P[bn] = (r, x, y, sx, sy)
    pending_sup = f.extra.get('support')
    if pending_sup:
        ground_lower_arms(f, pending_sup)
    return f


def set_fingers(f, name, curl=0.0, spread=0.0, ripple=0.0, phase=0.0,
                stagger_curl=None, stagger_spread=None):
    """Drive individual 3-joint digits with radial spread, palmar curl, and crawling ripple."""
    csgns = DIGIT_CURL_SGN[name]
    ssgns = DIGIT_SPREAD_SGN[name]
    for d in range(DIGITS[name]):
        dc = stagger_curl[d] if stagger_curl is not None else curl
        ds = stagger_spread[d] if stagger_spread is not None else spread
        cs = csgns[d]
        ss = ssgns[d]
        for j, (cg, sg) in enumerate(((1.0, 1.0), (0.54, 0.34), (0.50, 0.16))):
            bn = f'{name}_finger_{d}_{j}'
            wave = ripple * math.sin(phase - d * 1.05 - j * 0.68) * (0.72 + 0.26 * j)
            ang = dc * cs * cg + ds * ss * sg + wave * (1.0 if cs >= 0 else -1.0)
            # Route blocked j1 curl cleanly to j0 so fists still clench dramatically.
            lim = ROT_LIMITS.get(bn)
            if j == 1 and lim is not None:
                lo, hi = lim
                if ang < lo:
                    overflow = ang - lo
                    ang = lo
                    f.P.add(f'{name}_finger_{d}_0', r=overflow * 0.65)
                elif ang > hi:
                    overflow = ang - hi
                    ang = hi
                    f.P.add(f'{name}_finger_{d}_0', r=overflow * 0.65)
            f.P.add(bn, r=ang)


def set_arm(f, name, lift=0.0, open_elbow=0.0, wrist=0.0,
            curl=0.0, spread=0.0, ripple=0.0, phase=0.0,
            socket_ratio=0.34, elbow_bias=0.0, stagger_curl=None,
            stagger_spread=None, lift_hum=None):
    """Sign-normalized 5-bone arm driver + digits with optional humerus whip-lag.

    lift       : + raises upward, - drops downward (drives socket; also humerus unless lift_hum set).
    lift_hum   : optional delayed lift for _0/_1 to create crisp shoulder->humerus whip-lag.
    open_elbow : + flares/straightens outward, - curls inward toward chest.
    wrist      : + tilts outward away from body, - hooks inward toward body.
    """
    us = UP_SGN[name]
    os_ = OPEN_SGN[name]
    lh = lift if lift_hum is None else lift_hum

    # Split shoulder arc across painted socket + upper humerus so shoulders stay seamless.
    r_sock = us * lift * socket_ratio
    r_0 = us * lh * (1.0 - socket_ratio - 0.14)
    r_1 = us * lh * 0.14

    # Route forearm curl around tight asymmetric joint limits.
    eb = os_ * open_elbow
    if name == 'upper_right' and eb > 0:
        # upper_right_3 folds above +12 and _2 above +24; shift inward curl up into _1!
        r_3 = min(eb * 0.14, 7.0)
        r_2 = min(eb * 0.34, 16.0)
        r_1 += (eb - r_2 - r_3)
    elif name == 'lower_left' and eb > 0:
        # lower_left_3 folds above +12; shift inward tuck into _2!
        r_3 = min(eb * 0.14, 7.0)
        r_2 = eb - r_3
    elif name == 'upper_left' and eb < 0:
        # Share deep inward curl evenly with assist from _1 so _2/_3 stay fold-free.
        r_2 = max(eb * 0.44, -28.0)
        r_3 = max(eb * 0.36, -24.0)
        r_1 += (eb - r_2 - r_3)
    else:
        w2 = 0.56 + elbow_bias
        r_2 = eb * w2
        r_3 = eb * (1.0 - w2)

    r_4 = os_ * wrist

    f.P.add(name + '_socket', r=r_sock)
    f.P.add(name + '_0', r=r_0)
    f.P.add(name + '_1', r=r_1)
    f.P.add(name + '_2', r=r_2)
    f.P.add(name + '_3', r=r_3)
    f.P.add(name + '_4', r=r_4)
    set_fingers(f, name, curl=curl, spread=spread, ripple=ripple,
                phase=phase, stagger_curl=stagger_curl, stagger_spread=stagger_spread)


def set_ribs(f, expand=0.0, asym=0.0, drop=0.0, breath_s=0.0, lo_expand=None):
    """Articulate all 4 rib plates with outward fanning and optional upper/lower stagger."""
    ex_lo = expand if lo_expand is None else lo_expand
    for rib, side, is_upper in (
        ('rib_upper_left', -1.0, True),
        ('rib_upper_right', 1.0, True),
        ('rib_lower_left', -1.0, False),
        ('rib_lower_right', 1.0, False),
    ):
        g = 1.0 if is_upper else 0.78
        base_e = expand if is_upper else ex_lo
        e = base_e * g + asym * side * g
        f.P.add(
            rib,
            x=side * e * 0.88,
            y=-drop * (0.65 if is_upper else 1.0) + asym * 0.24 * side,
            r=side * e * 0.72,
            sx=breath_s * g,
            sy=-breath_s * 0.42 * g,
        )


def set_trails(f, sway_l=0.0, sway_r=0.0, wave_amp=0.0, phase_l=0.0, phase_r=0.0, spread=0.0):
    """Flowing 4-segment S-curve ghost wisps for trail_left and trail_right."""
    gains = (0.68, 0.96, 1.24, 1.48)
    sp_cap = clamp(spread, -3.0, 7.5)
    # Keep average base sway cohesive so tips never shear opposite directions across body mesh
    avg_sway = 0.5 * (sway_l + sway_r)
    sl = avg_sway + clamp(sway_l - avg_sway, -8.0, 8.0)
    sr = avg_sway + clamp(sway_r - avg_sway, -8.0, 8.0)
    for side, base_sway, ph, s_dir in (
        ('left', sl, phase_l, -1.0),
        ('right', sr, phase_r, 1.0),
    ):
        for i, g in enumerate(gains):
            bn = 'trail_' + side + ('' if i == 0 else f'_{i}')
            w = clamp(wave_amp, 0.0, 18.0) * g * math.sin(ph - i * 0.72)
            sp = s_dir * sp_cap * (0.65 - 0.08 * i)
            f.P.add(bn, r=base_sway * (0.58 + 0.14 * i) + w + sp)


def set_core(f, scale=0.0, stretch=0.0, wave=0.0, phase=0.0, y_shift=0.0):
    """Staggered pulsing dark-star core stack (bounded safely >= 0.88)."""
    weights = (0.85, 1.15, 0.92, 0.78)
    for i, (bn, wt) in enumerate(zip(CORE, weights)):
        p = wave * wt * math.sin(phase - i * 0.55)
        f.P.add(
            bn,
            y=y_shift * (1.1 - 0.2 * i) + p * 16.0,
            sx=scale * wt - stretch * 0.45 + p,
            sy=scale * wt + stretch + p * 0.80,
        )


def _lerp_rgb(c0, c1, u):
    u = clamp(u)
    return (
        c0[0] + (c1[0] - c0[0]) * u,
        c0[1] + (c1[1] - c0[1]) * u,
        c0[2] + (c1[2] - c0[2]) * u,
    )


# ------------------------------------------------------------------ Per-slot rgba choreography
_WHITE = (1.0, 1.0, 1.0)
_CYAN_TIP = (0.64, 0.86, 1.0)
_CYAN_ARM = (0.68, 0.86, 1.0)
_MIST_BODY = (0.64, 0.80, 0.98)
_CORE_ICE = (0.84, 0.94, 1.0)


def _die_slot_tints(t):
    """Staggered 22-slot phantom dissolution for `die` (1.90s, dissolve@1.10s).

    Order of unraveling:
      1. 0.00-0.40s : erratic jagged heartbeat strobe on `core*` (pale star-scar flash-through!)
      2. 0.60-1.08s : 13 fingertip slots (`*_digit0..3`) shift ghostly cyan & vanish FIRST
      3. 0.82-1.32s : upper arms (`upper_right` then `upper_left`) unravel into cyan mist
      4. 1.04-1.50s : lower arms (`lower_right` then `lower_left`) lose hold & fade
      5. 1.20-1.60s : `body` (ribcage + billowing trails) dissolves into blue-grey mist
      6. 1.26-1.56s : outer core shards (`core_low`, `core_mid`, `core_top`) recede into star core
      7. 1.45-1.88s : ONLY central blue star `core` lingers, flickering twice (1.60s, 1.76s)
                      before blinking cleanly out to alpha=0 at 1.87s!
    """
    out = {}

    # 1) Fingertips: 13 digit slots dissolve first, staggered per limb & per digit
    digit_windows = {
        'upper_right_digit0': (0.60, 0.90),
        'upper_right_digit1': (0.65, 0.95),
        'upper_right_digit2': (0.70, 0.99),
        'upper_left_digit0':  (0.65, 0.95),
        'upper_left_digit1':  (0.70, 0.99),
        'upper_left_digit2':  (0.74, 1.03),
        'upper_left_digit3':  (0.78, 1.07),
        'lower_right_digit2': (0.68, 0.98),
        'lower_right_digit1': (0.73, 1.02),
        'lower_right_digit0': (0.77, 1.06),
        'lower_left_digit0':  (0.72, 1.01),
        'lower_left_digit1':  (0.76, 1.05),
        'lower_left_digit2':  (0.80, 1.09),
    }
    for sn, (t0, t1) in digit_windows.items():
        cool = ease(seg(t, t0 - 0.12, t1 - 0.04))
        a = 1.0 - ease(seg(t, t0, t1))
        r, g, b = _lerp_rgb(_WHITE, _CYAN_TIP, cool)
        out[sn] = (r, g, b, a)

    # 2) Upper arms unravel next (upper_right leads upper_left by 0.10s)
    for sn, t0, t1 in (
        ('upper_right', 0.82, 1.22),
        ('upper_left',  0.92, 1.32),
    ):
        cool = ease(seg(t, t0 - 0.12, t1 - 0.04))
        a = 1.0 - ease(seg(t, t0, t1))
        r, g, b = _lerp_rgb(_WHITE, _CYAN_ARM, cool)
        out[sn] = (r, g, b, a)

    # 3) Lower supporting arms peel away as stance gives way
    for sn, t0, t1 in (
        ('lower_right', 1.04, 1.42),
        ('lower_left',  1.10, 1.50),
    ):
        cool = ease(seg(t, t0 - 0.12, t1 - 0.04))
        a = 1.0 - ease(seg(t, t0, t1))
        r, g, b = _lerp_rgb(_WHITE, _CYAN_ARM, cool)
        out[sn] = (r, g, b, a)

    # 4) Main body (ribcage + billowing trails) dissolves into pale blue-grey mist
    # Reaches alpha ~0.50 around t=1.36s, fading completely cleanly by t=1.60s so
    # the central star core floats completely alone around t=1.60-1.86s.
    body_cool = ease(seg(t, 1.06, 1.54))
    body_a = 1.0 - ease(seg(t, 1.20, 1.60))
    br, bg, bb = _lerp_rgb(_WHITE, _MIST_BODY, body_cool)
    # Subtle pale-ice shock tint during Beat 1 destabilization pulses
    pulse_tint = (
        bump(t, 0.08, 0.12, 0.16) * 0.22
        + bump(t, 0.22, 0.26, 0.30) * 0.26
        + bump(t, 0.31, 0.34, 0.38) * 0.20
    )
    out['body'] = (
        clamp(br - 0.10 * pulse_tint),
        clamp(bg - 0.02 * pulse_tint),
        clamp(bb),
        body_a,
    )

    # 5) Beat 1 core heartbeat destabilization strobe (dipping alpha reveals bright pale scar!)
    core_strobe = key(
        t,
        (0.00, 1.00),
        (0.07, 1.00),
        (0.11, 0.14),   # sharp pale ice-scar flash #1
        (0.15, 1.00),   # dark indigo spike #1
        (0.20, 0.90),
        (0.24, 0.10),   # deep pale flash #2
        (0.27, 1.00),   # double-spike peak A
        (0.30, 0.22),   # crisp dip between double-spike
        (0.34, 1.00),   # double-spike peak B
        (0.40, 0.88),
        (0.48, 1.00),
        (1.90, 1.00),
    )
    # Secondary restless tremor flicker during inward clutch (0.48-1.40s)
    mid_jit = 1.0 - 0.16 * hold(t, 0.50, 0.58, 1.26, 1.38) * (0.5 + 0.5 * math.sin(TAU * 9.5 * t))

    # Outer star core needles recede inward bottom -> top before final lone star linger
    for sn, t0, t1, ph in (
        ('core_low', 1.26, 1.42, 0.4),
        ('core_mid', 1.34, 1.52, 1.3),
        ('core_top', 1.38, 1.56, 2.2),
    ):
        if t < 0.44:
            ca = core_strobe
        elif t < t0:
            ca = clamp(mid_jit + 0.06 * math.sin(TAU * 7.0 * t + ph))
        else:
            ca = (1.0 - ease(seg(t, t0, t1))) * (0.85 + 0.15 * math.sin(TAU * 12.0 * t + ph))
        cr, cg, cb = _lerp_rgb(_WHITE, _CORE_ICE, ease(seg(t, 1.05, t1)))
        out[sn] = (cr, cg, cb, clamp(ca))

    # 6) Central 4-point dark-blue star `core` — lingers suspended alone, flickers TWICE, exits at 1.87s!
    if t < 0.44:
        ca = core_strobe
        cr, cg, cb = _WHITE
    elif t < 1.44:
        ca = clamp(mid_jit)
        cr, cg, cb = _lerp_rgb(_WHITE, _CORE_ICE, 0.25 * ease(seg(t, 0.90, 1.40)))
    else:
        ca = key(
            t,
            (1.44, 0.94),
            (1.50, 0.28),   # brief breath-hold stutter as body vanishes
            (1.57, 1.00),   # haunting bright flare #1 (full crisp indigo + pale rim!)
            (1.64, 1.00),
            (1.70, 0.16),   # dark drop
            (1.76, 0.80),   # tiny dying spark #2
            (1.81, 0.26),
            (1.87, 0.00),   # clean extinguish!
            (1.90, 0.00),
        )
        # Keep RGB crisp 1.0 on flares so indigo star stands vividly off dark backgrounds
        flare = clamp(ca)
        cr, cg, cb = _lerp_rgb((0.76, 0.88, 1.0), _WHITE, flare)
    out['core'] = (cr, cg, cb, clamp(ca))
    return out


def _summon_slot_tints(t):
    """Reverse condensation for `summon` (1.50s): star core -> body -> lower -> upper -> fingertips."""
    out = {}

    # 1) Central blue star core ignites FIRST (0.00-0.28s)
    c_a = key(
        t,
        (0.00, 0.00),
        (0.08, 0.55),
        (0.14, 0.28),   # quick ignition flutter
        (0.24, 1.00),
        (1.50, 1.00),
    )
    out['core'] = (*_lerp_rgb(_CORE_ICE, _WHITE, ease(seg(t, 0.16, 0.42))), clamp(c_a))
    for sn, t0, t1 in (
        ('core_top', 0.08, 0.28),
        ('core_mid', 0.11, 0.32),
        ('core_low', 0.15, 0.36),
    ):
        a = ease(seg(t, t0, t1))
        out[sn] = (*_lerp_rgb(_CORE_ICE, _WHITE, ease(seg(t, t0, t1 + 0.12))), a)

    # 2) Body & ribcage coalesce around the ignited star core (0.18-0.64s)
    ba = ease(seg(t, 0.18, 0.64))
    bw = ease(seg(t, 0.34, 0.82))
    out['body'] = (*_lerp_rgb(_MIST_BODY, _WHITE, bw), ba)

    # 3) Lower supporting arms materialize first, then upper arms reach outward (0.38-0.94s)
    for sn, t0, t1 in (
        ('lower_left',  0.38, 0.78),
        ('lower_right', 0.44, 0.84),
        ('upper_left',  0.50, 0.88),
        ('upper_right', 0.56, 0.94),
    ):
        a = ease(seg(t, t0, t1))
        w = ease(seg(t, t0 + 0.12, t1 + 0.16))
        out[sn] = (*_lerp_rgb(_CYAN_ARM, _WHITE, w), a)

    # 4) Fingertips sharpen LAST (0.68-1.14s), staggered per limb & digit
    digit_windows = {
        'lower_left_digit2':  (0.66, 0.98),
        'lower_left_digit1':  (0.70, 1.02),
        'lower_left_digit0':  (0.74, 1.06),
        'lower_right_digit0': (0.69, 1.01),
        'lower_right_digit1': (0.73, 1.05),
        'lower_right_digit2': (0.77, 1.09),
        'upper_left_digit3':  (0.72, 1.04),
        'upper_left_digit2':  (0.75, 1.07),
        'upper_left_digit1':  (0.79, 1.11),
        'upper_left_digit0':  (0.82, 1.14),
        'upper_right_digit2': (0.76, 1.07),
        'upper_right_digit1': (0.80, 1.11),
        'upper_right_digit0': (0.84, 1.15),
    }
    for sn, (t0, t1) in digit_windows.items():
        a = ease(seg(t, t0, t1))
        w = ease(seg(t, t0 + 0.10, min(1.42, t1 + 0.16)))
        out[sn] = (*_lerp_rgb(_CYAN_TIP, _WHITE, w), a)

    return out


def _revive_slot_tints(t):
    """Sharp erratic double-spark resurgence for `revive` (1.50s)."""
    out = {}

    # 1) Core violently double-sparks back to life before body reforms
    c_a = key(
        t,
        (0.00, 0.00),
        (0.06, 0.86),
        (0.10, 0.20),
        (0.16, 1.00),
        (0.21, 0.62),
        (0.26, 1.00),
        (1.50, 1.00),
    )
    out['core'] = (*_lerp_rgb(_CORE_ICE, _WHITE, ease(seg(t, 0.18, 0.45))), clamp(c_a))
    for sn, t0, t1 in (
        ('core_top', 0.07, 0.24),
        ('core_mid', 0.09, 0.27),
        ('core_low', 0.12, 0.30),
    ):
        a = ease(seg(t, t0, t1))
        out[sn] = (*_lerp_rgb(_CORE_ICE, _WHITE, ease(seg(t, t0 + 0.06, t1 + 0.16))), a)

    # 2) Body snaps back quickly around the core while bowed (0.14-0.52s)
    ba = ease(seg(t, 0.14, 0.52))
    bw = ease(seg(t, 0.36, 0.86))
    out['body'] = (*_lerp_rgb(_MIST_BODY, _WHITE, bw), ba)

    # 3) Arms snap back as upper limbs clutch core & lower limbs catch floor (0.26-0.70s)
    for sn, t0, t1 in (
        ('lower_left',  0.26, 0.62),
        ('lower_right', 0.30, 0.66),
        ('upper_right', 0.28, 0.66),
        ('upper_left',  0.34, 0.72),
    ):
        a = ease(seg(t, t0, t1))
        w = ease(seg(t, t0 + 0.16, t1 + 0.22))
        out[sn] = (*_lerp_rgb(_CYAN_ARM, _WHITE, w), a)

    # 4) Fingertips flash sharp during the arched gasping fling-open (0.48-0.94s)
    digit_windows = {
        'lower_left_digit2':  (0.46, 0.78),
        'lower_left_digit1':  (0.50, 0.82),
        'lower_left_digit0':  (0.54, 0.86),
        'lower_right_digit0': (0.48, 0.80),
        'lower_right_digit1': (0.52, 0.84),
        'lower_right_digit2': (0.56, 0.88),
        'upper_right_digit2': (0.52, 0.84),
        'upper_right_digit1': (0.56, 0.88),
        'upper_right_digit0': (0.60, 0.92),
        'upper_left_digit3':  (0.54, 0.86),
        'upper_left_digit2':  (0.58, 0.90),
        'upper_left_digit1':  (0.61, 0.93),
        'upper_left_digit0':  (0.64, 0.96),
    }
    for sn, (t0, t1) in digit_windows.items():
        a = ease(seg(t, t0, t1))
        w = ease(seg(t, t0 + 0.12, min(1.36, t1 + 0.22)))
        out[sn] = (*_lerp_rgb(_CYAN_TIP, _WHITE, w), a)

    return out


def slot_tints(anim_name, t):
    """Return deterministic per-slot RGBA dict for dissolution/condensation clips, else None."""
    if anim_name == 'die':
        return _die_slot_tints(t)
    if anim_name == 'summon':
        return _summon_slot_tints(t)
    if anim_name == 'revive':
        return _revive_slot_tints(t)
    return None


# ------------------------------------------------------------------ Shared motion layers
def living(f, t, strength=1.0):
    """Seamless 6.00s hypnotic hovering phantom idle layer (exact integer harmonics of w).

    Tight torso translation (dx ~24px) keeps lower claws rock-solid while spine torsion,
    staggered bottom-to-top rib breathing, distinct asynchronous arm cadences, and crawling
    individual digits carry eerie phantom life.
    """
    w = TAU * t / 6.0
    breath = math.sin(w)
    breath_lo = math.sin(w + 0.55)  # lower ribs lead upper ribs upward
    hb = 0.5 * math.sin(2.0 * w - 0.5)

    # Tight figure-8 drift + pronounced counter-twisting spine S-curve
    f.P.add(
        'torso',
        x=(10.5 * math.sin(w) + 2.6 * math.sin(2.0 * w + 0.4)) * strength,
        y=(11.0 * math.sin(2.0 * w - 0.35) + 6.5 * math.cos(w)) * strength,
        r=(5.6 * math.sin(w + 0.22) + 1.5 * math.sin(2.0 * w - 0.7)) * strength,
    )
    f.P.add(
        'waist',
        x=4.5 * math.sin(w - 0.48) * strength,
        r=(-9.8 * math.sin(w - 0.58) - 2.4 * math.sin(2.0 * w - 1.15)) * strength,
    )
    f.P.add(
        'chest',
        y=4.2 * breath * strength,
        r=(5.8 * math.sin(w - 0.36) - 1.5 * math.sin(2.0 * w + 0.28)) * strength,
        sx=(0.013 * breath + 0.004 * hb) * strength,
        sy=(-0.011 * breath + 0.003 * hb) * strength,
    )

    # Staggered bottom->top ribcage breathing (ribs carry the swell, not chest scale!)
    set_ribs(
        f,
        expand=(15.0 * breath + 3.4 * hb) * strength,
        lo_expand=(14.5 * breath_lo + 3.0 * hb) * strength,
        asym=6.2 * math.sin(w + 0.85) * strength,
        drop=-3.2 * breath * strength,
        breath_s=0.028 * breath * strength,
    )

    # upper_left (4 digits): inquisitive stalking lead claw with probing double-harmonic flex
    ul_sc = [
        (17.5 * math.sin(w - 1.35 - d * 0.42)
         + 7.5 * math.sin(2.0 * w - 0.15 - d * 0.85)
         + (4.5 * math.sin(3.0 * w + 0.4) if d < 2 else 0.0)) * strength
        for d in range(DIGITS['upper_left'])
    ]
    set_arm(
        f, 'upper_left',
        lift=(19.5 * math.sin(w + 0.14) + 5.8 * math.sin(2.0 * w - 0.45)) * strength,
        lift_hum=(19.5 * math.sin(w - 0.06) + 5.8 * math.sin(2.0 * w - 0.72)) * strength,
        open_elbow=(23.0 * math.sin(w - 0.62) + 5.5 * math.sin(2.0 * w - 1.18)) * strength,
        wrist=(26.0 * math.sin(w - 1.28) + 6.8 * math.sin(2.0 * w - 1.78)) * strength,
        spread=(16.5 * math.sin(w - 0.85) + 4.0 * math.sin(2.0 * w + 0.3)) * strength,
        ripple=14.5 * strength,
        phase=2.0 * w + 0.3,
        stagger_curl=ul_sc,
    )

    # upper_right (3 digits): heavier sinister brooding counterbalance (out-of-phase cadence!)
    ur_sc = [
        (18.5 * math.sin(w + 0.88 - d * 0.62)
         + 6.0 * math.sin(2.0 * w + 1.95 + d * 0.55)) * strength
        for d in range(DIGITS['upper_right'])
    ]
    set_arm(
        f, 'upper_right',
        lift=(18.0 * math.sin(w + 2.58) + 4.2 * math.sin(2.0 * w + 1.10)) * strength,
        lift_hum=(18.0 * math.sin(w + 2.34) + 4.2 * math.sin(2.0 * w + 0.82)) * strength,
        open_elbow=(21.5 * math.sin(w + 1.82) - 4.8 * math.sin(2.0 * w + 0.25)) * strength,
        wrist=(24.5 * math.sin(w + 1.12) + 5.2 * math.sin(2.0 * w - 0.42)) * strength,
        spread=(14.0 * math.sin(w + 1.48)) * strength,
        ripple=11.5 * strength,
        phase=w + 2.4,
        stagger_curl=ur_sc,
    )

    # Lower supporting claws: grounded subtle weight shifts + independent eerie digit grip
    set_arm(
        f, 'lower_left',
        lift=4.0 * math.sin(w + 0.9) * strength,
        open_elbow=5.0 * math.sin(w + 0.3) * strength,
        wrist=-4.5 * math.sin(w + 0.2) * strength,
        curl=6.5 * math.sin(2.0 * w + 0.35) * strength,
        spread=4.8 * math.sin(w - 0.25) * strength,
        ripple=5.0 * strength,
        phase=2.0 * w + 3.1,
    )
    set_arm(
        f, 'lower_right',
        lift=3.8 * math.sin(w + 3.85) * strength,
        open_elbow=4.5 * math.sin(w + 3.2) * strength,
        wrist=4.5 * math.sin(w + 0.35) * strength,
        curl=4.2 * math.sin(w + 2.1) * strength,
        spread=3.6 * math.sin(w + 2.8) * strength,
        ripple=3.2 * strength,
        phase=w + 4.9,
    )

    # Traveling S-curve ghost wisps
    set_trails(
        f,
        sway_l=-5.0 * math.sin(w - 0.42) * strength,
        sway_r=5.2 * math.sin(w + 1.18) * strength,
        wave_amp=14.5 * strength,
        phase_l=w - 0.2,
        phase_r=w + 1.55,
        spread=(4.8 + 3.6 * breath) * strength,
    )
    for side, ph in (('left', 0.4), ('right', 2.35)):
        for i, amp in ((2, 8.0), (3, 12.0)):
            f.P.add(f'trail_{side}_{i}', r=amp * math.sin(2.0 * w - i * 0.82 + ph) * strength)

    # Pulsing dark-star heart (keeps min_sy >= 0.90)
    set_core(
        f,
        scale=(0.068 * breath + 0.028 * hb + 0.022) * strength,
        stretch=0.022 * math.cos(w) * strength,
        wave=0.036 * strength,
        phase=2.0 * w,
        y_shift=3.5 * breath * strength,
    )


def action_living(f, t, dur, floor=0.20):
    """Blend seamlessly from idle_loop(0) at t=0 and t=dur into subtle live sway mid-clip."""
    env = hold(t, 0.0, 0.16, dur - 0.22, dur)
    w_idle = 1.0 - env
    if w_idle > 1e-4:
        living(f, 0.0, w_idle)
    w_mid = env * floor
    if w_mid > 1e-4:
        living(f, t, w_mid)


def strike_env(t, contact, dur, ant_peak=None, hit_stop=0.052, delay=0.0):
    """Anticipation, crisp impact with 3-frame hit-stop, and elastic recoil curves."""
    td = t - delay
    if ant_peak is None:
        ant_peak = contact * 0.56
    ant = key(
        td,
        (0.0, 0.0),
        (ant_peak * 0.55, 0.62),
        (ant_peak, 1.0),
        (contact - 0.14, 0.94),
        (contact - 0.045, 0.0),
        (dur, 0.0),
    )
    hit = key(
        td,
        (0.0, 0.0),
        (contact - 0.135, 0.0),
        (contact - 0.035, 0.86),
        (contact, 1.0),
        (contact + hit_stop, 0.99),
        (contact + hit_stop + 0.16, 0.42),
        (contact + hit_stop + 0.34, -0.11),
        (dur - 0.14, 0.025),
        (dur, 0.0),
    )
    return ant, hit


# ------------------------------------------------------------------ 12 Animations
def idle_loop(t):
    f = Frame()
    living(f, t, 1.0)
    f.extra['support'] = {'lower_left': 0.92, 'lower_right': 0.92}
    return sanitize(f)


def attack(t):
    """REACH_MOVE (1.25s, contact@0.52): grounded spine-twist coil -> whipping lower_left slash."""
    dur, ct = 1.25, 0.52
    f = Frame()
    action_living(f, t, dur, 0.16)

    a, h = strike_env(t, ct, dur, ant_peak=0.29, hit_stop=0.052)
    a_hum, h_hum = strike_env(t, ct, dur, ant_peak=0.29, hit_stop=0.052, delay=0.018)
    _, h_chest = strike_env(t, ct, dur, ant_peak=0.29, hit_stop=0.052, delay=0.024)
    _, h_elb = strike_env(t, ct, dur, ant_peak=0.29, hit_stop=0.052, delay=0.040)
    _, h_wri = strike_env(t, ct, dur, ant_peak=0.29, hit_stop=0.052, delay=0.068)
    a_ul, h_ul = strike_env(t, ct, dur, ant_peak=0.27, hit_stop=0.052, delay=-0.022)
    a_ur, h_ur = strike_env(t, ct, dur, ant_peak=0.31, hit_stop=0.052, delay=0.048)
    arc_up = bump(t, ct - 0.22, ct - 0.05, ct + 0.15)
    whip = kick(t, ct + 0.060, freq=3.2, damp=5.6)

    # Tight torso translation (dx ~52px <= 58px); drive reach through bold spine S-torsion!
    f.P.add('torso', x=18.5 * a - 32.5 * h, y=12.0 * a - 36.0 * h, r=-11.5 * a + 15.0 * h)
    f.P.add('waist', x=5.5 * a + 7.5 * h, r=11.0 * a - 14.5 * h_chest)
    f.P.add('chest', r=-13.5 * a + 16.5 * h_chest,
            sx=-0.015 * a + 0.015 * h, sy=0.013 * a - 0.013 * h)

    set_ribs(f, expand=-13.5 * a + 19.0 * h_chest, asym=-9.5 * a + 12.0 * h, breath_s=0.032 * h)
    set_core(f, scale=-0.06 * a + 0.19 * h, stretch=0.04 * a - 0.03 * h,
             wave=0.032 * max(a, abs(h)), phase=t * TAU * 4.5)

    # Primary weapon: lower_left whips through a high diagonal arc with 5-joint whip-lag!
    fin_curl = [
        -26.0 * a_hum + 42.0 * strike_env(t, ct, dur, delay=0.062 + d * 0.020)[1] + 11.0 * whip
        for d in range(DIGITS['lower_left'])
    ]
    set_arm(
        f, 'lower_left',
        lift=44.0 * a + 28.0 * h + 20.0 * arc_up,
        lift_hum=44.0 * a_hum + 28.0 * h_hum + 18.0 * arc_up,
        open_elbow=-46.0 * a_hum + 56.0 * h_elb + 10.0 * whip,
        wrist=-30.0 * a_hum + 40.0 * h_wri + 15.0 * whip,
        spread=28.0 * a + 12.0 * arc_up - 10.0 * h,
        stagger_curl=fin_curl,
    )

    # Secondary stalking threat: upper_left hooks HIGH overhead slightly ahead of slash
    ul_curl = [
        -16.0 * a_ul + 28.0 * strike_env(t, ct, dur, delay=0.018 + d * 0.018)[1]
        for d in range(DIGITS['upper_left'])
    ]
    set_arm(
        f, 'upper_left',
        lift=14.0 * a_ul + 34.0 * h_ul,
        lift_hum=14.0 * a_ul + 34.0 * h_hum,
        open_elbow=-26.0 * a_ul + 28.0 * h_elb,
        wrist=-18.0 * a_ul - 18.0 * h_wri + 10.0 * whip,
        spread=18.0 * a_ul + 22.0 * h_ul,
        stagger_curl=ul_curl,
    )

    # Counterbalance: upper_right drags back & low-wide trailing 0.048s behind
    set_arm(
        f, 'upper_right',
        lift=-6.0 * a_ur - 12.0 * h_ur,
        open_elbow=-18.0 * a_ur + 42.0 * h_elb,
        wrist=-14.0 * a_ur + 28.0 * h_wri - 10.0 * whip,
        curl=20.0 * a_ur - 18.0 * h_wri,
        spread=-8.0 * a_ur + 24.0 * h_ur,
    )

    set_trails(
        f,
        sway_l=-16.0 * a + 22.0 * h_wri + 14.0 * whip,
        sway_r=-14.0 * a + 26.0 * h_wri + 16.0 * whip,
        wave_amp=15.0 * max(a, abs(h)) + 10.0 * abs(whip),
        phase_l=t * TAU * 2.2,
        phase_r=t * TAU * 2.2 + 0.95,
        spread=7.5 * h,
    )

    lift_ll = hold(t, 0.04, 0.18, 0.84, 1.14)
    f.extra['support'] = {
        'lower_right': 0.92,
        'lower_left': 0.92 * (1.0 - lift_ll),
    }
    return sanitize(f)


def sweep(t):
    """SWEEP_MOVE (1.40s, contact@0.58): wide dual-left-arm X-scything cross-cleave."""
    dur, ct = 1.40, 0.58
    f = Frame()
    action_living(f, t, dur, 0.14)

    a, h = strike_env(t, ct, dur, ant_peak=0.33, hit_stop=0.056)
    a_hum, h_hum = strike_env(t, ct, dur, ant_peak=0.33, hit_stop=0.056, delay=0.020)
    _, h_c = strike_env(t, ct, dur, ant_peak=0.33, hit_stop=0.056, delay=0.026)
    _, h_e = strike_env(t, ct, dur, ant_peak=0.33, hit_stop=0.056, delay=0.044)
    _, h_w = strike_env(t, ct, dur, ant_peak=0.33, hit_stop=0.056, delay=0.072)
    # lower_left trails upper_left by 0.042s so the two blades visibly scissor-cross!
    a_lo, h_lo = strike_env(t, ct, dur, ant_peak=0.36, hit_stop=0.056, delay=0.042)
    _, h_lo_e = strike_env(t, ct, dur, ant_peak=0.36, hit_stop=0.056, delay=0.068)
    _, h_lo_w = strike_env(t, ct, dur, ant_peak=0.36, hit_stop=0.056, delay=0.094)
    a_ur, h_ur = strike_env(t, ct, dur, ant_peak=0.34, hit_stop=0.056, delay=0.055)
    whip = kick(t, ct + 0.064, freq=2.9, damp=5.1)

    # Tight torso translation (dx ~57px <= 64px); massive ribcage twist drives the cleave!
    f.P.add('torso', x=21.5 * a - 34.5 * h, y=16.0 * a - 44.0 * h, r=-14.5 * a + 17.5 * h)
    f.P.add('waist', x=7.5 * a + 9.0 * h, r=14.0 * a - 17.0 * h_c)
    f.P.add('chest', r=-16.5 * a + 18.0 * h_c,
            sx=-0.015 * a + 0.016 * h, sy=0.014 * a - 0.013 * h)

    set_ribs(f, expand=-14.0 * a + 22.0 * h_c, asym=-12.0 * a + 15.0 * h, breath_s=0.036 * h)
    set_core(f, scale=-0.06 * a + 0.21 * h, stretch=0.04 * a - 0.03 * h,
             wave=0.036 * max(a, abs(h)), phase=t * TAU * 4.0)

    # upper_left: winds diagonally HIGH overhead -> scythes violently LOW DOWN-LEFT
    ul_curl = [
        -24.0 * a + 38.0 * strike_env(t, ct, dur, delay=0.058 + d * 0.016)[1]
        for d in range(DIGITS['upper_left'])
    ]
    set_arm(
        f, 'upper_left',
        lift=28.0 * a - 44.0 * h,
        lift_hum=28.0 * a_hum - 44.0 * h_hum,
        open_elbow=-30.0 * a + 56.0 * h_e + 11.0 * whip,
        wrist=-26.0 * a + 38.0 * h_w + 15.0 * whip,
        spread=28.0 * a - 12.0 * h,
        stagger_curl=ul_curl,
    )

    # lower_left: drops tucked under ribs -> cross-rakes HIGH-UP-LEFT (X-scissor!)
    ll_curl = [
        -18.0 * a_lo + 40.0 * strike_env(t, ct, dur, delay=0.082 + d * 0.018)[1]
        for d in range(DIGITS['lower_left'])
    ]
    set_arm(
        f, 'lower_left',
        lift=-22.0 * a_lo + 64.0 * h_lo,
        open_elbow=-42.0 * a_lo + 56.0 * h_lo_e - 9.0 * whip,
        wrist=-20.0 * a_lo - 28.0 * h_lo_w + 13.0 * whip,
        spread=24.0 * a_lo + 12.0 * h_lo,
        stagger_curl=ll_curl,
    )

    # upper_right: counter-twists tight-low then flings high-wide right trailing smoke
    set_arm(
        f, 'upper_right',
        lift=-10.0 * a_ur + 32.0 * h_ur,
        open_elbow=-28.0 * a_ur + 48.0 * h_e,
        wrist=-18.0 * a_ur + 32.0 * h_w - 11.0 * whip,
        curl=22.0 * a_ur - 22.0 * h_w,
        spread=-12.0 * a_ur + 28.0 * h_ur,
    )

    set_trails(
        f,
        sway_l=-20.0 * a + 24.0 * h_w + 16.0 * whip,
        sway_r=-18.0 * a + 30.0 * h_w + 18.0 * whip,
        wave_amp=16.5 * max(a, abs(h)) + 12.0 * abs(whip),
        phase_l=t * TAU * 2.4,
        phase_r=t * TAU * 2.4 + 0.9,
        spread=7.5 * h,
    )

    lift_ll = hold(t, 0.05, 0.20, 0.94, 1.28)
    f.extra['support'] = {
        'lower_right': 0.92 - 0.08 * max(0.0, h),
        'lower_left': 0.92 * (1.0 - lift_ll),
    }
    return sanitize(f)


def grasp(t):
    """GRASP_MOVE (1.50s, contact@0.62): wide spider-jaw spread -> staggered twin-claw clamp."""
    dur, ct = 1.50, 0.62
    f = Frame()
    action_living(f, t, dur, 0.13)

    a = key(t, (0.0, 0.0), (0.20, 0.72), (0.38, 1.0), (0.49, 0.96), (0.58, 0.0), (dur, 0.0))
    a_r = key(t - 0.036, (0.0, 0.0), (0.20, 0.72), (0.38, 1.0), (0.49, 0.96), (0.58, 0.0), (dur, 0.0))
    h = key(t, (0.0, 0.0), (0.48, 0.0), (0.57, 0.88), (ct, 1.0), (0.77, 0.96),
            (0.99, 0.50), (1.23, -0.07), (1.38, 0.015), (dur, 0.0))
    # Stagger upper_right by 0.058s so jaws clamp asynchronously like an eerie predator!
    h_r = key(t - 0.058, (0.0, 0.0), (0.48, 0.0), (0.57, 0.88), (ct, 1.0), (0.77, 0.96),
              (0.99, 0.54), (1.23, -0.07), (1.38, 0.015), (dur, 0.0))
    crush_tremor = hold(t, ct, ct + 0.02, 0.78, 0.92) * math.sin(TAU * 16.0 * t)
    release_creep = bump(t, 0.80, 1.10, 1.42)

    # Tight torso translation (dx ~41px <= 48px) with hunched-over thoracic clamp!
    f.P.add('torso', x=14.5 * a - 25.5 * h, y=18.0 * a - 38.0 * h, r=-5.5 * a + 11.5 * h)
    f.P.add('waist', x=4.5 * a + 6.0 * h, r=6.5 * a - 11.5 * h)
    f.P.add('chest', r=-6.5 * a + 12.5 * h,
            sx=0.016 * a - 0.016 * h, sy=0.014 * a - 0.012 * h)

    set_ribs(f, expand=19.0 * a - 22.0 * h + 2.8 * crush_tremor,
             asym=5.0 * (h - h_r) * 4.0 + 3.5 * math.sin(TAU * t / dur),
             breath_s=0.032 * (a - h))
    set_core(f, scale=-0.06 * a + 0.22 * h + 0.026 * crush_tremor,
             stretch=0.04 * a - 0.04 * h, wave=0.028 * h, phase=t * TAU * 6.0)

    # Asymmetric twin upper claws + slow one-finger-at-a-time opening crawl during recovery!
    for name, av, hv, off, l_ant, l_hit, o_ant, o_hit in (
        ('upper_left',  a,   h,   0.000, 17.0, -26.0, 50.0, -64.0),
        ('upper_right', a_r, h_r, 0.058, 41.0, -34.0, 46.0, -58.0),
    ):
        stagger = []
        for d in range(DIGITS[name]):
            hd = key(t - off - d * 0.024, (0.0, 0.0), (0.49, 0.0), (0.58, 0.84),
                     (ct, 1.0), (0.78 + d * 0.035, 0.98), (1.06 + d * 0.04, 0.56),
                     (1.30, -0.05), (dur, 0.0))
            stagger.append(-30.0 * av + 50.0 * hd + 3.8 * crush_tremor)
        set_arm(
            f, name,
            lift=l_ant * av + l_hit * hv + 1.8 * crush_tremor,
            open_elbow=o_ant * av + o_hit * hv - 2.4 * crush_tremor,
            wrist=36.0 * av - 42.0 * hv,
            spread=36.0 * av - 22.0 * hv,
            ripple=16.0 * release_creep,
            phase=t * TAU * 3.6 + off * 22.0,
            stagger_curl=stagger,
        )

    set_trails(
        f,
        sway_l=-11.0 * a + 16.0 * h,
        sway_r=-8.0 * a + 20.0 * h,
        wave_amp=13.0 * max(a, h) + 5.0 * abs(crush_tremor),
        phase_l=t * TAU * 2.0,
        phase_r=t * TAU * 2.0 + 1.25,
        spread=7.5 * a - 3.0 * h,
    )

    f.extra['support'] = {'lower_left': 0.92, 'lower_right': 0.92}
    return sanitize(f)


def pulse(t):
    """PULSE_MOVE (1.55s, contact@0.64): asymmetric implosion cocoon -> starburst shockwave."""
    dur, ct = 1.55, 0.64
    f = Frame()
    action_living(f, t, dur, 0.13)

    a = key(t, (0.0, 0.0), (0.22, 0.72), (0.42, 1.0), (0.52, 0.96), (0.60, 0.0), (dur, 0.0))
    h = key(t, (0.0, 0.0), (0.52, 0.0), (0.60, 0.90), (ct, 1.0), (0.76, 0.97),
            (1.00, 0.44), (1.26, -0.09), (1.42, 0.02), (dur, 0.0))
    h_lag = key(t - 0.042, (0.0, 0.0), (0.52, 0.0), (0.60, 0.90), (ct, 1.0), (0.76, 0.97),
                (1.02, 0.44), (1.28, -0.08), (dur, 0.0))
    blast_vib = hold(t, ct, ct + 0.02, 0.78, 0.98) * math.sin(TAU * 17.5 * t)
    charge_vib = hold(t, 0.28, 0.36, 0.50, 0.58) * math.sin(TAU * 15.0 * t)

    # Tight dx (~24px <= 38px); vertical crouch->burst + deep ribcage expansion!
    f.P.add('torso',
            x=9.0 * a - 14.5 * h,
            y=-40.0 * a + 36.0 * h + 2.2 * blast_vib,
            r=7.5 * a - 5.5 * h)
    f.P.add('waist', r=-9.5 * a + 7.2 * h_lag)
    f.P.add('chest', r=9.8 * a - 7.8 * h,
            sx=-0.016 * a + 0.016 * h + 0.002 * charge_vib,
            sy=-0.014 * a + 0.015 * h)

    set_ribs(f, expand=-22.0 * a + 27.0 * h + 3.2 * blast_vib,
             asym=4.5 * a - 3.5 * h,
             drop=7.5 * a - 6.5 * h, breath_s=-0.032 * a + 0.055 * h)

    # Staggered core implosion (stays >= 0.88!) -> shockwave bloom (up to 1.34x!)
    for i, (bn, wt) in enumerate(zip(CORE, (0.95, 1.22, 1.0, 0.88))):
        hc = key(t - i * 0.030, (0.0, 0.0), (0.52, 0.0), (ct, 1.0), (0.78, 0.95),
                 (1.08, 0.32), (dur, 0.0))
        sc = -0.085 * wt * a + 0.26 * wt * hc + 0.025 * blast_vib
        f.P.add(bn, sx=sc, sy=sc + 0.03 * hc)

    # Upper arms: asymmetrically wrapped over chest (0.044s stagger) -> starburst open!
    for name, off, l_ant, l_hit in (
        ('upper_left',  0.000, -32.0, 28.0),
        ('upper_right', 0.044, -38.0, 42.0),
    ):
        ai = key(t - off * 0.7, (0.0, 0.0), (0.22, 0.72), (0.42, 1.0), (0.52, 0.96), (0.60, 0.0), (dur, 0.0))
        hi = key(t - off, (0.0, 0.0), (0.52, 0.0), (0.60, 0.90), (ct, 1.0), (0.76, 0.97),
                 (1.00, 0.44), (1.26, -0.09), (1.42, 0.02), (dur, 0.0))
        he = key(t - off - 0.036, (0.0, 0.0), (0.52, 0.0), (0.60, 0.90), (ct, 1.0), (0.76, 0.97),
                 (1.02, 0.44), (1.28, -0.08), (dur, 0.0))
        set_arm(
            f, name,
            lift=l_ant * ai + l_hit * hi + 2.5 * blast_vib,
            open_elbow=-66.0 * ai + 56.0 * he - 2.5 * blast_vib,
            wrist=-40.0 * ai + 38.0 * he + 4.0 * blast_vib,
            curl=46.0 * ai - 30.0 * he,
            spread=-20.0 * ai + 38.0 * hi,
        )

    # Lower arms: staggered shockwave flare off floor
    for name, off in (('lower_left', 0.018), ('lower_right', 0.052)):
        hl = key(t - off, (0.0, 0.0), (0.52, 0.0), (0.60, 0.90), (ct, 1.0), (0.76, 0.97),
                 (1.00, 0.44), (1.26, -0.09), (1.42, 0.02), (dur, 0.0))
        set_arm(
            f, name,
            lift=-18.0 * a + 28.0 * hl,
            open_elbow=-30.0 * a + 40.0 * h_lag,
            wrist=-14.0 * a + 24.0 * h_lag,
            curl=24.0 * a - 20.0 * h_lag,
            spread=-12.0 * a + 28.0 * hl,
        )

    set_trails(
        f,
        sway_l=6.0 * a - 14.0 * h_lag,
        sway_r=-6.0 * a + 16.0 * h_lag,
        wave_amp=5.0 * a + 18.0 * h_lag,
        phase_l=t * TAU * 3.0,
        phase_r=t * TAU * 3.0 + 0.5,
        spread=-3.0 * a + 7.5 * h_lag,
    )

    air = hold(t, 0.50, 0.60, 0.84, 1.18)
    sup = 0.92 * (1.0 - 0.88 * air)
    f.extra['support'] = {'lower_left': sup, 'lower_right': sup}
    return sanitize(f)


def scatter(t):
    """SCATTER_MOVE (1.65s, contact@0.70): climactic aerial 4-arm staggered X-rend."""
    dur, ct = 1.65, 0.70
    f = Frame()
    action_living(f, t, dur, 0.12)

    a, h = strike_env(t, ct, dur, ant_peak=0.40, hit_stop=0.062)
    _, h_c = strike_env(t, ct, dur, ant_peak=0.40, hit_stop=0.062, delay=0.026)
    _, h_e = strike_env(t, ct, dur, ant_peak=0.40, hit_stop=0.062, delay=0.042)
    _, h_w = strike_env(t, ct, dur, ant_peak=0.40, hit_stop=0.062, delay=0.072)
    whip = kick(t, ct + 0.070, freq=2.8, damp=4.5)
    float_env = hold(t, 0.04, 0.30, 0.96, 1.48)

    # Tight dx (~66px <= 76px, cut in HALF from V2's 143px!); grand aerial torsion & 4-arm rend!
    f.P.add(
        'torso',
        x=24.0 * a - 41.0 * h,
        y=56.0 * a + 20.0 * float_env - 16.0 * h,
        r=-16.5 * a + 19.0 * h,
    )
    f.P.add('waist', x=8.5 * a + 10.0 * h, r=18.5 * a - 17.5 * h_c)
    f.P.add('chest', r=-19.0 * a + 18.5 * h_c,
            sx=-0.016 * a + 0.016 * h, sy=0.015 * a + 0.012 * h)

    set_ribs(f, expand=-20.0 * a + 28.0 * h_c, asym=-13.0 * a + 14.0 * h,
             breath_s=-0.030 * a + 0.055 * h)
    set_core(f, scale=-0.075 * a + 0.28 * h, stretch=0.04 * a - 0.04 * h,
             wave=0.042 * float_env, phase=t * TAU * 4.5)

    # All 4 arms coil in an eerie staggered spiral -> rip outward across 0.00..0.075s cascade!
    a_ul, h_ul = strike_env(t, ct, dur, ant_peak=0.39, hit_stop=0.062, delay=0.000)
    a_ur, h_ur = strike_env(t, ct, dur, ant_peak=0.41, hit_stop=0.062, delay=0.028)
    a_ll, h_ll = strike_env(t, ct, dur, ant_peak=0.40, hit_stop=0.062, delay=0.048)
    a_lr, h_lr = strike_env(t, ct, dur, ant_peak=0.42, hit_stop=0.062, delay=0.072)

    set_arm(
        f, 'upper_left',
        lift=26.0 * a_ul - 34.0 * h_ul,
        lift_hum=26.0 * a_ul - 34.0 * h_c,
        open_elbow=-48.0 * a_ul + 58.0 * h_e + 12.0 * whip,
        wrist=-34.0 * a_ul + 42.0 * h_w + 15.0 * whip,
        curl=38.0 * a_ul - 24.0 * h_w,
        spread=-16.0 * a_ul + 36.0 * h_ul,
    )
    set_arm(
        f, 'upper_right',
        lift=-14.0 * a_ur + 40.0 * h_ur,
        open_elbow=-46.0 * a_ur + 56.0 * h_e - 10.0 * whip,
        wrist=-32.0 * a_ur + 38.0 * h_w - 14.0 * whip,
        curl=36.0 * a_ur - 26.0 * h_w,
        spread=-16.0 * a_ur + 36.0 * h_ur,
    )
    set_arm(
        f, 'lower_left',
        lift=30.0 * a_ll + 60.0 * h_ll,
        open_elbow=-50.0 * a_ll + 56.0 * h_e + 10.0 * whip,
        wrist=-24.0 * a_ll + 36.0 * h_w + 14.0 * whip,
        curl=38.0 * a_ll + 36.0 * h_w,
        spread=-12.0 * a_ll + 30.0 * h_ll,
    )
    set_arm(
        f, 'lower_right',
        lift=-32.0 * a_lr + 44.0 * h_lr,
        open_elbow=-42.0 * a_lr + 48.0 * h_e - 10.0 * whip,
        wrist=-22.0 * a_lr + 32.0 * h_w - 12.0 * whip,
        curl=34.0 * a_lr - 22.0 * h_w,
        spread=-14.0 * a_lr + 32.0 * h_lr,
    )

    set_trails(
        f,
        sway_l=-24.0 * a + 28.0 * h_w + 18.0 * whip,
        sway_r=-20.0 * a + 34.0 * h_w + 20.0 * whip,
        wave_amp=12.0 * a + 18.0 * max(0.0, h_w) + 10.0 * abs(whip),
        phase_l=t * TAU * 2.8,
        phase_r=t * TAU * 2.8 + 0.75,
        spread=-3.0 * a + 7.5 * h_w,
    )

    air = hold(t, 0.03, 0.22, 1.12, 1.54)
    sup = 0.92 * (1.0 - air)
    f.extra['support'] = {'lower_left': sup, 'lower_right': sup}
    return sanitize(f)


def cast(t):
    """CAST (1.40s): eerie asymmetric occult weaving (high thread-pull + low core-pass)."""
    dur = 1.40
    f = Frame()
    action_living(f, t, dur, 0.14)

    env = hold(t, 0.0, 0.24, 1.06, dur)
    u = t / dur
    sway = math.sin(TAU * u)
    sway2 = math.sin(TAU * u - 0.85)
    flourish = bump(t, 0.16, 0.66, 1.28)
    crest = bump(t, 0.42, 0.82, 1.32)

    # Sinuous spine torsion weave with tight torso dx (~29px, halved from V2!)
    f.P.add('torso', x=-14.0 * sway * env, y=14.0 * flourish - 8.5 * math.cos(TAU * u) * env,
            r=11.5 * sway * env)
    f.P.add('waist', x=-5.5 * sway2 * env, r=-14.0 * sway2 * env)
    f.P.add('chest', r=13.5 * sway2 * env, sx=0.015 * crest, sy=0.014 * flourish)

    set_ribs(f, expand=13.0 * flourish, asym=16.0 * sway * env, breath_s=0.032 * crest)

    # Rising occult chime pulse traveling bottom -> top through core stack
    for i, bn in enumerate(reversed(CORE)):
        ch = bump(t, 0.14 + i * 0.11, 0.56 + i * 0.10, 1.18 + i * 0.05)
        f.P.add(bn, s=0.20 * ch, y=6.5 * ch)

    # upper_left: high hypnotic beckoning arc with spiraling wrist & cascading 4-digit wave
    set_arm(
        f, 'upper_left',
        lift=32.0 * flourish + 14.0 * math.sin(TAU * 1.5 * u) * env,
        lift_hum=32.0 * flourish + 14.0 * math.sin(TAU * 1.5 * u - 0.35) * env,
        open_elbow=(36.0 * math.cos(TAU * u) - 14.0) * env,
        wrist=42.0 * math.sin(TAU * 1.5 * u - 0.45) * env,
        curl=(20.0 * math.sin(TAU * 2.0 * u - 0.6) + 8.0) * env,
        spread=26.0 * crest,
        ripple=26.0 * env,
        phase=TAU * 3.0 * u,
    )

    # upper_right: sweeps boldly LOW across the pulsing core in counter-phase
    set_arm(
        f, 'upper_right',
        lift=(-44.0 * bump(t, 0.06, 0.48, 0.98) + 30.0 * bump(t, 0.68, 1.00, 1.35)),
        open_elbow=(-58.0 * bump(t, 0.08, 0.54, 1.06) + 34.0 * bump(t, 0.72, 1.04, 1.36)),
        wrist=-40.0 * math.sin(TAU * 1.5 * u + 0.55) * env,
        curl=(-20.0 * math.cos(TAU * 1.5 * u)) * env,
        spread=26.0 * flourish,
        ripple=22.0 * env,
        phase=TAU * 3.0 * u + 1.95,
    )

    set_trails(
        f,
        sway_l=20.0 * sway2 * env,
        sway_r=22.0 * sway2 * env,
        wave_amp=18.0 * env,
        phase_l=TAU * 2.0 * u,
        phase_r=TAU * 2.0 * u + 1.4,
        spread=7.5 * crest,
    )

    f.extra['support'] = {'lower_left': 0.90, 'lower_right': 0.90}
    return sanitize(f)


def power_up(t):
    """POWER_UP (1.20s): brief dread crouch -> towering asymmetric crooked levitation swell."""
    dur = 1.20
    f = Frame()
    action_living(f, t, dur, 0.14)

    dip = bump(t, 0.0, 0.19, 0.40)
    swell = key(t, (0.0, 0.0), (0.22, 0.0), (0.48, 0.95), (0.58, 1.0),
                (0.76, 0.92), (1.02, 0.22), (dur, 0.0))
    tremor = hold(t, 0.44, 0.52, 0.74, 0.92) * math.sin(TAU * 16.5 * t)

    f.P.add('torso', x=-5.5 * dip + 4.5 * swell,
            y=-22.0 * dip + 34.0 * swell + 1.8 * tremor,
            r=6.0 * dip - 8.0 * swell)
    f.P.add('waist', r=-7.5 * dip + 9.5 * swell)
    f.P.add('chest', r=7.0 * dip - 10.5 * swell,
            sx=-0.015 * dip + 0.016 * swell,
            sy=-0.012 * dip + 0.016 * swell)

    set_ribs(f, expand=-12.0 * dip + 24.0 * swell + 2.8 * tremor,
             asym=6.0 * swell,
             drop=5.0 * dip - 6.0 * swell, breath_s=0.045 * swell)
    set_core(f, scale=-0.06 * dip + 0.25 * swell + 0.025 * tremor,
             stretch=0.05 * swell, wave=0.036 * swell, phase=t * TAU * 5.0)

    # Distinct asymmetric crooked mantis hoist (0.068s stagger, differing elbow pitch!)
    for name, off, l_sw, e_sw, w_sw in (
        ('upper_left',  0.000, 48.0, -28.0, -32.0),
        ('upper_right', 0.068, 38.0,  14.0, -20.0),
    ):
        sw = key(t - off, (0.0, 0.0), (0.22, 0.0), (0.50, 0.96), (0.60, 1.0),
                 (0.78, 0.90), (1.04, 0.20), (dur, 0.0))
        set_arm(
            f, name,
            lift=-18.0 * dip + l_sw * sw + 2.2 * tremor,
            open_elbow=-28.0 * dip + e_sw * sw + 20.0 * bump(t - off, 0.48, 0.68, 1.02),
            wrist=14.0 * dip + w_sw * sw + 4.5 * tremor,
            curl=22.0 * dip - 24.0 * sw,
            spread=-10.0 * dip + 32.0 * sw,
            ripple=9.5 * sw,
            phase=t * TAU * 4.0 + off * 18.0,
        )

    for name in ('lower_left', 'lower_right'):
        set_arm(f, name, lift=-10.0 * dip + 10.0 * swell,
                open_elbow=-12.0 * dip + 14.0 * swell, spread=12.0 * swell)

    set_trails(
        f,
        wave_amp=16.0 * swell + 5.0 * abs(tremor),
        phase_l=t * TAU * 3.2,
        phase_r=t * TAU * 3.2 + 1.15,
        spread=-3.0 * dip + 7.5 * swell,
    )

    sup = 0.92 * (1.0 - 0.56 * swell)
    f.extra['support'] = {'lower_left': sup, 'lower_right': sup}
    return sanitize(f)


def hurt(t):
    """HURT (0.60s): sharp hollow flinch, rib rattle & asymmetric floppy arm/finger whiplash."""
    dur = 0.60
    f = Frame()
    action_living(f, t, dur, 0.12)

    v = key(t, (0.0, 0.0), (0.072, 1.0), (0.15, 0.68), (0.28, -0.16),
            (0.42, 0.05), (0.52, -0.012), (dur, 0.0))
    v_r = key(t - 0.026, (0.0, 0.0), (0.072, 1.0), (0.15, 0.68), (0.28, -0.16),
              (0.42, 0.05), (0.52, -0.012), (dur, 0.0))
    lag_e = kick(t, 0.055, freq=3.6, damp=7.5)
    lag_w = kick(t, 0.090, freq=3.8, damp=7.0)
    lag_f = kick(t, 0.115, freq=4.2, damp=6.8)

    # Tight torso dx (~31px <= 34px); violent hollow spine recoil!
    f.P.add('torso', x=26.5 * v, y=-16.0 * v, r=-12.5 * v)
    f.P.add('waist', x=-4.5 * v, r=12.5 * v)
    f.P.add('chest', x=5.0 * v, r=-15.5 * v, sx=-0.016 * v, sy=0.014 * v)

    # Impact caves left ribs inward and rattles right ribs outward
    f.P.add('rib_upper_left', x=17.0 * v, r=14.0 * v + 5.5 * lag_e, sx=-0.05 * v)
    f.P.add('rib_lower_left', x=13.0 * v, r=12.0 * v + 4.5 * lag_e)
    f.P.add('rib_upper_right', x=15.0 * v, r=-12.0 * v - 5.5 * lag_e)
    f.P.add('rib_lower_right', x=11.0 * v, r=-9.0 * v - 4.5 * lag_e)

    set_core(f, scale=-0.06 * v, stretch=0.07 * v, wave=0.042 * abs(lag_e), phase=t * TAU * 9.0)

    set_arm(
        f, 'upper_left',
        lift=1.5 * v,
        open_elbow=32.0 * v + 20.0 * lag_e,
        wrist=-28.0 * v + 30.0 * lag_w,
        curl=-20.0 * v + 26.0 * lag_f,
        spread=26.0 * v,
    )
    set_arm(
        f, 'upper_right',
        lift=42.0 * v_r,
        open_elbow=30.0 * v_r - 20.0 * lag_e,
        wrist=24.0 * v_r - 28.0 * lag_w,
        curl=-18.0 * v_r + 24.0 * lag_f,
        spread=26.0 * v_r,
    )

    set_trails(
        f,
        sway_l=-22.0 * v + 18.0 * lag_w,
        sway_r=-18.0 * v + 20.0 * lag_w,
        wave_amp=14.0 * abs(lag_w),
        phase_l=t * TAU * 5.0,
        phase_r=t * TAU * 5.0 + 0.65,
        spread=7.5 * v,
    )

    f.extra['support'] = {
        'lower_left': 0.92 - 0.30 * max(0.0, v),
        'lower_right': 0.92 - 0.08 * max(0.0, v),
    }
    return sanitize(f)


def die(t):
    """DIE (1.90s, dissolve@1.10s) — 「残影逐肢剥离 + 星核失稳熄灭」.

    ZERO whole-body shrinking (torso sx == sy == 1.00, chest ds <= 0.032, arms 1.00!).
    Beat 1 (0.00-0.40s): Core destabilization — stiff arched shock, ±3px spectral tremor,
                         erratic heartbeat flash strobe on star core, all 4 hands splay taut.
    Beat 2 (0.40-1.05s): Desperate inward clutch — upper_right & upper_left fold INWARD
                         (staggered 0.10s) gripping around the failing chest core, fingers
                         curling painfully then trembling weakly open; ribs peel outward
                         asymmetrically like burnt paper; lower limbs smoothly yield bowing
                         torso downward; trails billow gently outward like rising smoke.
    Beat 3 (0.60-1.88s): Staggered 22-slot cyan dissolution via `_die_slot_tints(t)` —
                         fingertips -> upper arms -> lower arms -> body/trails -> outer core
                         shards -> ONLY the central blue star `core` lingering alone,
                         flickering twice (1.60s bright flare, 1.76s dying spark) before
                         blinking cleanly out at 1.87s!
    """
    f = Frame()

    # Smooth join out of idle_loop(0) at t=0
    w_start = 1.0 - ease(seg(t, 0.0, 0.12))
    if w_start > 1e-4:
        living(f, 0.0, w_start)

    # Beat 1: stiff electric destabilization lock-up (0.00-0.44s)
    stiff = key(t, (0.0, 0.0), (0.08, 0.80), (0.20, 1.0), (0.34, 0.94), (0.46, 0.0), (1.90, 0.0))
    trem_x = hold(t, 0.04, 0.09, 0.36, 0.48) * 3.0 * math.sin(TAU * 23.0 * t)
    trem_y = hold(t, 0.04, 0.09, 0.36, 0.48) * 2.6 * math.cos(TAU * 19.0 * t)

    # Beat 2: staggered desperate inward clutch around chest star core (0.36-1.15s)
    clutch_r = key(t, (0.0, 0.0), (0.32, 0.0), (0.56, 0.86), (0.72, 1.0), (1.02, 0.94), (1.36, 0.72), (1.90, 0.65))
    clutch_l = key(t, (0.0, 0.0), (0.42, 0.0), (0.66, 0.86), (0.82, 1.0), (1.10, 0.94), (1.42, 0.74), (1.90, 0.66))
    clutch_trem = hold(t, 0.56, 0.66, 0.98, 1.18) * math.sin(TAU * 13.5 * t)

    # Smooth bowed kneel on lower limbs — NO massive 160px drop & ZERO scale shrink!
    bow = ease(seg(t, 0.38, 1.24))
    drift_up = ease_out(seg(t, 1.18, 1.88))
    sway = math.sin(t * TAU * 0.78) * ease(seg(t, 0.58, 1.15))

    # Torso stays locked at sx=1.00, sy=1.00; dx ~30px, dy ~62px!
    # Keep Beat 1 y lift modest (+4px) so lower_left stays flush on the floor during shock lock-up.
    f.P.add(
        'torso',
        x=13.0 * stiff - 9.0 * bow + 7.0 * sway + trem_x,
        y=4.0 * stiff - 56.0 * bow + 12.0 * drift_up + trem_y,
        r=-8.0 * stiff + 11.5 * bow - 3.5 * drift_up + 0.8 * clutch_trem,
    )
    f.P.add(
        'waist',
        x=-3.0 * stiff + 4.0 * bow,
        r=8.0 * stiff - 11.0 * bow + 4.5 * sway,
    )
    f.P.add(
        'chest',
        r=-9.5 * stiff + 14.5 * bow - 4.0 * drift_up,
        sx=0.015 * stiff - 0.014 * bow,
        sy=0.014 * stiff - 0.011 * bow,
    )

    # Asymmetric burnt-paper rib peeling (each of the 4 rib plates peels on its own cadence!)
    p_ul = ease(seg(t, 0.44, 1.38))
    p_ur = ease(seg(t, 0.54, 1.46))
    p_ll = ease(seg(t, 0.62, 1.50))
    p_lr = ease(seg(t, 0.49, 1.42))
    f.P.add('rib_upper_left',
            x=-11.0 * stiff - 24.0 * p_ul, y=3.0 * stiff + 7.0 * p_ul,
            r=-9.0 * stiff - 19.0 * p_ul + 1.8 * clutch_trem, sx=0.03 * p_ul)
    f.P.add('rib_upper_right',
            x=10.0 * stiff + 22.0 * p_ur, y=2.0 * stiff - 4.0 * p_ur,
            r=8.0 * stiff + 21.0 * p_ur - 1.6 * clutch_trem, sx=0.025 * p_ur)
    f.P.add('rib_lower_left',
            x=-7.0 * stiff - 18.0 * p_ll, y=-10.0 * p_ll,
            r=-6.0 * stiff - 14.0 * p_ll + 1.4 * clutch_trem)
    f.P.add('rib_lower_right',
            x=8.0 * stiff + 20.0 * p_lr, y=-6.0 * p_lr,
            r=7.0 * stiff + 16.0 * p_lr - 1.5 * clutch_trem)

    # Star core kinematics: jagged erratic heartbeat pulses -> final suspended lingering flares!
    hb_pulse = key(
        t,
        (0.00, 0.00),
        (0.07, 0.04),
        (0.11, -0.09),  # sudden pinch on flash #1
        (0.15, 0.24),   # spike #1
        (0.20, 0.06),
        (0.24, -0.10),  # pinch on flash #2
        (0.27, 0.28),   # double-spike peak A
        (0.30, -0.06),
        (0.34, 0.30),   # double-spike peak B
        (0.42, 0.12),
        (0.64, 0.18),
        (0.95, 0.10),
        (1.26, 0.16),
        (1.44, 0.20),
        (1.50, -0.04),  # stutter dip as body disappears
        (1.57, 0.38),   # BIG haunting lingering flare #1 (clearly legible lone star!)
        (1.64, 0.38),
        (1.70, -0.06),  # dark drop
        (1.76, 0.22),   # tiny dying spark #2
        (1.82, -0.08),
        (1.90, -0.10),
    )
    lone_float = ease_out(seg(t, 1.24, 1.88))
    f.P.add('core', y=6.0 * stiff + 22.0 * lone_float, sx=hb_pulse, sy=hb_pulse + 0.03 * lone_float)
    for i, bn in enumerate(('core_top', 'core_mid', 'core_low')):
        s_off = (0.04 - 0.02 * i) * math.sin(TAU * (8.0 + i * 1.4) * t) * hold(t, 0.08, 0.20, 1.15, 1.50)
        recede = ease(seg(t, 1.18 + i * 0.06, 1.54))
        pull_y = (-14.0 if bn == 'core_top' else (14.0 if bn == 'core_mid' else 24.0)) * recede
        f.P.add(bn, y=pull_y, sx=hb_pulse * 0.55 + s_off - 0.08 * recede,
                sy=hb_pulse * 0.55 + s_off - 0.08 * recede)

    # Upper arms:
    #   Beat 1: jolt rigid & wide with taut splayed claws
    #   Beat 2: upper_right leads inward (lower-right chest grip), upper_left crosses inward
    #           0.10s later (upper-left chest grip) — claws stay framing the star core so the
    #           cyan fingertip dissolution reads with razor clarity!
    for name, cl, l_stiff, l_cl, o_cl, w_cl, rel_t0 in (
        ('upper_right', clutch_r, 32.0, -50.0, -110.0, -45.0, 0.72),
        ('upper_left',  clutch_l,  3.5, -36.0, -114.0, -47.0, 0.80),
    ):
        # Clench painfully inward (0.48-0.74s), then weakly tremble open as tips turn to mist!
        weak_open = ease(seg(t, rel_t0, rel_t0 + 0.36))
        d_curls = []
        for d in range(DIGITS[name]):
            d_cl = clamp(cl * 1.08 - d * 0.06)
            d_open = ease(seg(t, rel_t0 + d * 0.035, rel_t0 + 0.34 + d * 0.035))
            d_curls.append(
                -26.0 * stiff
                + 48.0 * d_cl * (1.0 - 0.72 * d_open)
                - 14.0 * d_open
                + 4.2 * clutch_trem * math.cos(d * 1.1)
            )
        loosen = ease(seg(t, 0.92, 1.38))
        set_arm(
            f, name,
            lift=l_stiff * stiff + l_cl * cl - 14.0 * loosen + 2.2 * clutch_trem,
            open_elbow=22.0 * stiff + o_cl * cl + 22.0 * loosen - 2.0 * clutch_trem,
            wrist=16.0 * stiff + w_cl * cl + 16.0 * loosen + 3.5 * clutch_trem,
            spread=32.0 * stiff - 18.0 * cl * (1.0 - weak_open) + 18.0 * weak_open,
            ripple=9.0 * hold(t, 0.62, 0.78, 1.04, 1.24),
            phase=t * TAU * 3.8 + (1.4 if name == 'upper_right' else 0.0),
            stagger_curl=d_curls,
        )

    # Lower arms: brace stiffly on Beat 1, bow smoothly carrying torso weight in Beat 2,
    # then unmoor gently as lower_right (1.04s) & lower_left (1.10s) dissolve!
    for name, off in (('lower_right', 0.00), ('lower_left', 0.07)):
        unmoor = ease(seg(t, 0.98 + off, 1.50 + off))
        set_arm(
            f, name,
            lift=4.0 * stiff - 10.0 * unmoor,
            open_elbow=8.0 * stiff - 18.0 * unmoor,
            wrist=-6.0 * stiff - 14.0 * unmoor,
            curl=-18.0 * stiff + 16.0 * bow * (1.0 - unmoor) - 8.0 * unmoor,
            spread=24.0 * stiff - 8.0 * bow + 14.0 * unmoor,
        )

    # Smoke trails billow gently outward & upward like rising incense/ash wisps
    smoke = ease(seg(t, 0.48, 1.62))
    set_trails(
        f,
        sway_l=-10.0 * stiff - 14.0 * smoke,
        sway_r=-6.0 * stiff + 16.0 * smoke,
        wave_amp=8.0 * stiff + 17.5 * smoke,
        phase_l=t * TAU * 1.45,
        phase_r=t * TAU * 1.45 + 1.05,
        spread=4.0 * stiff + 7.5 * smoke,
    )

    # Hold lower-limb floor grounding during Beat 1 & Beat 2 bow, then release cleanly on unravel
    rel_r = ease(seg(t, 0.96, 1.28))
    rel_l = ease(seg(t, 1.04, 1.36))
    f.extra['support'] = {
        'lower_right': 0.90 * (1.0 - rel_r),
        'lower_left': 0.90 * (1.0 - rel_l),
    }

    tints = _die_slot_tints(t)
    f.extra['slot_tints'] = tints
    # Keep aggregate f.tint reflecting max visible slot alpha for rigkit compatibility
    f.tint = (1.0, 1.0, 1.0, max(c[3] for c in tints.values()))
    return sanitize(f)


def summon(t):
    """SUMMON (1.50s): reverse condensation — blue star core ignites first, claws sharpen last.

    ZERO torso scale-pop (torso sx == sy == 1.00, chest ds <= 0.032!).
    """
    dur = 1.50
    f = Frame()
    curl_in = 1.0 - ease(seg(t, 0.08, 1.24))
    crest = bump(t, 0.64, 1.00, dur)

    living(f, 0.0, ease(seg(t, 0.94, dur)))

    # Tight vertical rise only (dy ~48px, dx ~14px), locked 1.00x scale!
    f.P.add(
        'torso',
        x=12.0 * curl_in,
        y=-40.0 * curl_in + 12.0 * crest,
        r=-10.5 * curl_in + 3.2 * crest,
    )
    f.P.add('waist', r=11.0 * curl_in - 3.0 * crest)
    f.P.add('chest', r=-11.5 * curl_in + 4.5 * crest,
            sx=-0.014 * curl_in + 0.015 * crest, sy=-0.012 * curl_in + 0.012 * crest)

    set_ribs(f, expand=-18.0 * curl_in + 14.0 * crest,
             asym=5.0 * bump(t, 0.30, 0.72, 1.26), drop=8.0 * curl_in)

    # Core flares bright on ignition (0.08-0.38s) then eases smoothly into living poise
    ignite_bloom = bump(t, 0.02, 0.24, 0.68) * 0.28 + bump(t, 0.56, 0.88, 1.34) * 0.14
    set_core(f, scale=-0.05 * curl_in + ignite_bloom, y_shift=6.0 * ignite_bloom)

    # Lower arms unfurl & plant first; upper arms materialize reaching outward asynchronously
    seq = [
        ('lower_left',  0.04, -18.0, -22.0,  0.0,  0.0),
        ('lower_right', 0.12, -18.0, -20.0,  0.0,  0.0),
        ('upper_left',  0.22, -34.0, -68.0, 18.0, 18.0),
        ('upper_right', 0.31, -40.0, -62.0, 14.0, 16.0),
    ]
    for name, dly, l_in, o_in, l_cr, o_cr in seq:
        a = 1.0 - ease(seg(t, dly, dly + 0.96))
        is_up = name.startswith('upper')
        set_arm(
            f, name,
            lift=l_in * a + l_cr * crest,
            open_elbow=o_in * a + o_cr * crest,
            wrist=-28.0 * a + (12.0 if is_up else 0.0) * crest,
            curl=38.0 * a - (14.0 if is_up else 0.0) * crest,
            spread=-16.0 * a + (20.0 if is_up else 0.0) * crest,
            ripple=14.0 * bump(t, dly + 0.36, dly + 0.78, dur),
            phase=t * TAU * 2.8 + dly * 11.0,
        )

    set_trails(
        f,
        wave_amp=14.0 * curl_in + 10.0 * crest,
        phase_l=t * TAU * 1.9,
        phase_r=t * TAU * 1.9 + 0.7,
        spread=-2.0 * curl_in + 6.5 * crest,
    )

    sup = 0.92 * ease(seg(t, 0.44, 1.16))
    f.extra['support'] = {'lower_left': sup, 'lower_right': sup}

    tints = _summon_slot_tints(t)
    f.extra['slot_tints'] = tints
    f.tint = (1.0, 1.0, 1.0, max(c[3] for c in tints.values()))
    return sanitize(f)


def revive(t):
    """REVIVE (1.50s): distinct gasping arched resurgence tearing open from clutching core.

    ZERO torso scale-pop (torso sx == sy == 1.00, chest ds <= 0.032!).
    """
    dur = 1.50
    f = Frame()
    bow = 1.0 - ease(seg(t, 0.06, 0.92))
    gasp = bump(t, 0.42, 0.78, 1.34)
    shiver = bump(t, 0.62, 0.84, 1.20) * math.sin(TAU * 14.0 * t)

    living(f, 0.0, ease(seg(t, 0.96, dur)))

    # Bowed forward clutching core -> sharp arched inhale gasp -> weary settle
    f.P.add(
        'torso',
        x=-10.0 * bow + 12.0 * gasp,
        y=-46.0 * bow + 10.0 * gasp,
        r=12.5 * bow - 10.0 * gasp,
    )
    f.P.add('waist', r=-12.0 * bow + 11.0 * gasp)
    f.P.add('chest', r=14.5 * bow - 14.0 * gasp,
            sx=-0.015 * bow + 0.016 * gasp, sy=-0.012 * bow + 0.015 * gasp)

    set_ribs(f, expand=-18.0 * bow + 25.0 * gasp + 2.4 * shiver,
             asym=-6.0 * bow + 7.0 * gasp,
             drop=10.0 * bow - 6.0 * gasp, breath_s=0.042 * gasp)

    spark_sc = key(
        t,
        (0.00, -0.06), (0.06, 0.28), (0.10, -0.06), (0.16, 0.32),
        (0.32, 0.08), (0.78, 0.26), (1.30, 0.02), (1.50, 0.00),
    )
    set_core(f, scale=spark_sc + 0.024 * shiver, y_shift=5.0 * gasp)

    # Upper arms start CLUTCHED INWARD over core (reversing die!), then fling wide on gasp!
    for name, off, l_in, o_in, l_gp, o_gp in (
        ('upper_right', 0.00, -46.0, -96.0, 44.0, 38.0),
        ('upper_left',  0.07, -30.0, -102.0, 14.0, 42.0),
    ):
        a = 1.0 - ease(seg(t, 0.08 + off, 0.88 + off))
        gp = bump(t - off * 0.6, 0.42, 0.78, 1.34)
        set_arm(
            f, name,
            lift=l_in * a + l_gp * gp + 2.2 * shiver,
            open_elbow=o_in * a + o_gp * gp,
            wrist=-40.0 * a + 24.0 * gp + 3.0 * shiver,
            curl=44.0 * a - 24.0 * gp,
            spread=-18.0 * a + 30.0 * gp,
            ripple=10.0 * bump(t, 0.68, 0.96, 1.36),
            phase=t * TAU * 3.4 + off * 15.0,
        )

    for name, off in (('lower_left', 0.00), ('lower_right', 0.06)):
        a = 1.0 - ease(seg(t, 0.06 + off, 0.86 + off))
        set_arm(
            f, name,
            lift=-14.0 * a + 8.0 * gasp,
            open_elbow=-18.0 * a + 10.0 * gasp,
            wrist=-16.0 * a,
            curl=24.0 * a - 8.0 * gasp,
            spread=-10.0 * a + 12.0 * gasp,
        )

    set_trails(
        f,
        sway_l=-14.0 * bow + 12.0 * gasp,
        sway_r=16.0 * bow + 14.0 * gasp,
        wave_amp=16.0 * bow + 15.0 * gasp,
        phase_l=t * TAU * 2.1,
        phase_r=t * TAU * 2.1 + 1.05,
        spread=7.5 * gasp,
    )

    sup = 0.92 * ease(seg(t, 0.46, 1.12))
    f.extra['support'] = {'lower_left': sup, 'lower_right': sup}

    tints = _revive_slot_tints(t)
    f.extra['slot_tints'] = tints
    f.tint = (1.0, 1.0, 1.0, max(c[3] for c in tints.values()))
    return sanitize(f)


FUNCS = {name: globals()[name] for name in ANIMS}


# ------------------------------------------------------------------ Reproducible per-slot export
def _build_slot_tracks(anim_name, times, reduce_keys, hexcol):
    """Build Spine 4.2 per-slot `rgba` timelines for die/summon/revive."""
    if slot_tints(anim_name, 0.0) is None:
        return {}
    samples = [slot_tints(anim_name, t) for t in times]
    tracks = {}
    for sn in VISIBLE_SLOTS:
        vals = [tuple(s[sn]) for s in samples]
        ks = reduce_keys(times, vals, (0.004, 0.004, 0.004, 0.004))
        arr = [{'time': round(times[k], 4), 'color': hexcol(*vals[k])} for k in ks]
        if arr and arr[0].get('time') == 0:
            del arr[0]['time']
        tracks[sn] = {'rgba': arr}
    return tracks


def export_spjson(baseline_path: Path, out_path: Path):
    """Run shared rigkit export, inject per-slot rgba tracks, and patch ONLY `animations`."""
    here = Path(__file__).resolve().parent
    shared = here.parent / 'CaveMawRig'
    prev_cwd = os.getcwd()
    os.chdir(here)
    try:
        for p in (str(here), str(shared)):
            if p not in sys.path:
                sys.path.insert(0, p)
        spec = importlib.util.spec_from_file_location('cavemaw_rigkit', shared / 'rigkit.py')
        rk = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(rk)

        # Ensure rigkit.export() uses this module's latest definitions
        sys.modules['anims'] = sys.modules[__name__]
        rk.export()

        raw = json.loads((here / 'out' / 'fleeting_echo.json').read_text(encoding='utf-8'))
        base = json.loads(baseline_path.read_text(encoding='utf-8'))

        # Verify exact clip set parity before patching
        assert set(raw['animations'].keys()) == set(base['animations'].keys()), (
            f"Clip mismatch: {set(raw['animations']) ^ set(base['animations'])}"
        )

        # Inject staggered per-slot rgba tracks & preserve baseline per-clip events verbatim
        patched_anims = {}
        for clip_name, base_clip in base['animations'].items():
            dur, _ = ANIMS[clip_name]
            n = int(math.ceil(dur * rk.FPS - 1e-9))
            times = [round(min(k / rk.FPS, dur), 5) for k in range(n + 1)]
            cur_clip = dict(raw['animations'][clip_name])
            st = _build_slot_tracks(clip_name, times, rk.reduce_keys, rk.hexcol)
            cur_clip['slots'] = st
            if 'events' in base_clip:
                cur_clip['events'] = base_clip['events']
            patched_anims[clip_name] = cur_clip

        # Mirror patched per-slot rgba into local out/fleeting_echo.json too
        raw['animations'] = patched_anims
        (here / 'out' / 'fleeting_echo.json').write_text(
            json.dumps(raw, separators=(',', ':')), encoding='utf-8'
        )

        # Patch ONLY `animations` onto the exact untouched baseline skeleton
        deployed = dict(base)
        deployed['animations'] = patched_anims
        out_path.write_text(json.dumps(deployed, separators=(',', ':')), encoding='utf-8')
        print(f'DEPLOYED {out_path} ({out_path.stat().st_size} bytes, {len(patched_anims)} clips)')
    finally:
        os.chdir(prev_cwd)


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description='Export V3 fleeting_echo animations with per-slot rgba.')
    ap.add_argument('--baseline', required=True, type=Path, help='Baseline fleeting_echo.spjson')
    ap.add_argument(
        '--out',
        type=Path,
        default=Path(__file__).resolve().parents[2]
        / 'STS2_Things/animations/monsters/fleeting_echo/fleeting_echo.spjson',
        help='Deployed fleeting_echo.spjson path',
    )
    ns = ap.parse_args()
    export_spjson(ns.baseline, ns.out)
