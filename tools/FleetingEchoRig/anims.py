"""Expressive spectral choreography for Fleeting Echo (fleeting_echo).

Coordinate convention (Spine 4.2, y-up, +r CCW, facing LEFT toward player):
  - root at floor origin; torso at (2, 462), chest at (-20, 592), waist at (5, 313).
  - Semantic helpers normalize left/right signs and route tight asymmetric bends
    (notably upper_right_3, lower_left_3, upper_left_finger_0_1/3_1) across adjacent
    segments so silhouettes read boldly with zero weighted-mesh triangle inversion.
  - Lower arm grounding uses rigdef.post's FABRIK support solver with crouching torso
    dips and smooth aerial release/replant to avoid taut-elbow snapping.
"""
import math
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

# Safe per-bone rotation limits with margin inside mesh-fold boundaries.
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

        # Determine raw extension demand to choose gentle safe r1 (mid-humerus bow) & r3 (distal elbow)
        raw_dx = rest_w[0] - origin[0]
        raw_dy = rest_w[1] - origin[1]
        raw_d = math.hypot(raw_dx, raw_dy)
        rest_d = math.hypot(
            _SETUP[f'{name}_4'][0] - _SETUP[f'{name}_0'][0],
            _SETUP[f'{name}_4'][1] - _SETUP[f'{name}_0'][1],
        )
        stretch_ratio = clamp((raw_d - rest_d) / 48.0, -1.0, 1.0)

        if name == 'lower_left':
            # Safe r3 in [-28, +3]; relax slightly straighter (-r) when stretched, keep <= +2 crouched
            r1 = 10.0 * max(0.0, -stretch_ratio)
            r3 = clamp(-18.0 * max(0.0, stretch_ratio) + 2.0 * max(0.0, -stretch_ratio), -26.0, 2.5)
            bend_sgn = -1.0  # elbow bows UP-LEFT (CW relative to shoulder->wrist)
        else:
            # Safe r3 in [-26, +22]; avoid hyper-extension fold above +34!
            r1 = -10.0 * max(0.0, -stretch_ratio)
            r3 = clamp(19.0 * max(0.0, stretch_ratio) - 6.0 * max(0.0, -stretch_ratio), -24.0, 21.0)
            bend_sgn = 1.0   # elbow bows UP-RIGHT (CCW relative to shoulder->wrist)

        l2r = _rot2(l2, r1)
        v_up = (l1[0] + l2r[0], l1[1] + l2r[1])
        l4r = _rot2(l4, r3)
        v_lo = (l3[0] + l4r[0], l3[1] + l4r[1])
        L1 = math.hypot(v_up[0], v_up[1])
        L2 = math.hypot(v_lo[0], v_lo[1])
        max_r = L1 + L2 - 6.0
        min_r = abs(L1 - L2) + 38.0

        # Keep pinned wrist on floor y=rest_w[1]; only slide gently along x if torso exceeds safe reach.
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

        # Blend target smoothly between FK wrist and floor target using support strength
        bx = fk_wrist[0] * (1.0 - s) + tx * s
        by = fk_wrist[1] * (1.0 - s) + ty * s
        D = math.hypot(bx - origin[0], by - origin[1])
        if D > max_r:
            ux = (bx - origin[0]) / D; uy = (by - origin[1]) / D
            bx, by = origin[0] + ux * max_r, origin[1] + uy * max_r
            D = max_r
        elif D < min_r:
            ux = (bx - origin[0]) / max(D, 1e-6); uy = (by - origin[1]) / max(D, 1e-6)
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

        # Blend rotations softly with FK during low support (< 0.25) and keep exact IK at full stance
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
        world_r3 = (sock_ang
                    + f.P[f'{name}_0'][0] + f.P[f'{name}_1'][0]
                    + f.P[f'{name}_2'][0] + f.P[f'{name}_3'][0])
        w_cur = f.P.get(f'{name}_4', (0.0, 0.0, 0.0, 1.0, 1.0))[0]
        _set_rot(f'{name}_4', w_cur * (1.0 - s * 0.85) + (-_wrap(world_r3)) * (s * 0.85))

        # Pass solved target to rigdef.post once IK blend is full (FABRIK sees ~0px residual!)
        if s >= 0.35:
            _, _, solved_w = _solve_lower_chain_world(f.P, name)
            sup_out[name] = s
            off_out[name] = (solved_w[0] - rest_w[0], solved_w[1] - rest_w[1])

    f.extra['support'] = sup_out
    if off_out:
        f.extra['support_offsets'] = off_out


def sanitize(f):
    """Enforce fold-free joint bounds, body scale floors (>= 0.76), and safe hand grounding."""
    for bn, (r, x, y, sx, sy) in list(f.P.items()):
        lim = ROT_LIMITS.get(bn)
        if lim is not None:
            r = clamp(r, lim[0], lim[1])
        if bn in ('torso', 'chest', 'waist'):
            sx = clamp(sx, 0.80, 1.32)
            sy = clamp(sy, 0.80, 1.32)
        else:
            sx = clamp(sx, 0.76, 1.38)
            sy = clamp(sy, 0.76, 1.38)
        f.P[bn] = (r, x, y, sx, sy)
    pending_sup = f.extra.get('support')
    if pending_sup:
        ground_lower_arms(f, pending_sup)
    return f


def set_fingers(f, name, curl=0.0, spread=0.0, ripple=0.0, phase=0.0, stagger_curl=None):
    """Drive individual 3-joint digits with radial spread, palmar curl, and crawling ripple."""
    csgns = DIGIT_CURL_SGN[name]
    ssgns = DIGIT_SPREAD_SGN[name]
    for d in range(DIGITS[name]):
        dc = stagger_curl[d] if stagger_curl is not None else curl
        cs = csgns[d]
        ss = ssgns[d]
        for j, (cg, sg) in enumerate(((1.0, 1.0), (0.52, 0.32), (0.48, 0.14))):
            bn = f'{name}_finger_{d}_{j}'
            wave = ripple * math.sin(phase - d * 0.92 - j * 0.62) * (0.72 + 0.24 * j)
            ang = dc * cs * cg + spread * ss * sg + wave * (1.0 if cs >= 0 else -1.0)
            # Route blocked j1 curl cleanly to j0/j2 so fists still clench dramatically.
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
            socket_ratio=0.34, elbow_bias=0.0, stagger_curl=None):
    """Sign-normalized 5-bone arm driver + digits.

    lift       : + raises upward, - drops downward.
    open_elbow : + flares/straightens outward, - curls inward toward chest.
    wrist      : + tilts outward away from body, - hooks inward toward body.
    """
    us = UP_SGN[name]
    os_ = OPEN_SGN[name]

    # Split shoulder arc across painted socket + upper humerus so shoulders stay seamless.
    r_sock = us * lift * socket_ratio
    r_0 = us * lift * (1.0 - socket_ratio - 0.14)
    r_1 = us * lift * 0.14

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
        # Share deep inward curl evenly with slight assist from _1 so _2/_3 stay soft.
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
                phase=phase, stagger_curl=stagger_curl)


def set_ribs(f, expand=0.0, asym=0.0, drop=0.0, breath_s=0.0):
    """Articulate all 4 rib plates with outward fanning and asymmetric occult sway."""
    for rib, side, is_upper in (
        ('rib_upper_left', -1.0, True),
        ('rib_upper_right', 1.0, True),
        ('rib_lower_left', -1.0, False),
        ('rib_lower_right', 1.0, False),
    ):
        g = 1.0 if is_upper else 0.72
        e = expand * g + asym * side * g
        # side=-1 is viewer left; outward x is -e for left, +e for right.
        # outward rot fans upper ribs away from centerline: left CW (-), right CCW (+).
        f.P.add(
            rib,
            x=side * e * 0.85,
            y=-drop * (0.65 if is_upper else 1.0) + asym * 0.22 * side,
            r=side * e * 0.68,
            sx=breath_s * g,
            sy=-breath_s * 0.45 * g,
        )


def set_trails(f, sway_l=0.0, sway_r=0.0, wave_amp=0.0, phase_l=0.0, phase_r=0.0, spread=0.0):
    """Flowing 4-segment S-curve ghost wisps for trail_left and trail_right.

    Both trails share gaussian blend weight on the body mesh near their tips, so spread is
    capped gently while cohesive traveling S-waves sweep freely across all 4 segments.
    """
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
    """Staggered pulsing dark-star core stack."""
    weights = (0.85, 1.15, 0.92, 0.78)
    for i, (bn, wt) in enumerate(zip(CORE, weights)):
        p = wave * wt * math.sin(phase - i * 0.55)
        f.P.add(
            bn,
            y=y_shift * (1.1 - 0.2 * i) + p * 18.0,
            sx=scale * wt - stretch * 0.55 + p,
            sy=scale * wt + stretch + p * 0.85,
        )


def living(f, t, strength=1.0):
    """Seamless 6.00s hypnotic hovering phantom idle layer (integer harmonics of w)."""
    w = TAU * t / 6.0
    breath = math.sin(w)
    hb = 0.5 * math.sin(2.0 * w - 0.5)

    # Eerie asymmetric figure-8 hover with counter-twisting spine
    f.P.add(
        'torso',
        x=(24.0 * math.sin(w) + 6.0 * math.sin(2.0 * w + 0.4)) * strength,
        y=(22.0 * math.sin(2.0 * w - 0.35) + 11.0 * math.cos(w)) * strength,
        r=(4.8 * math.sin(w + 0.25) + 1.2 * math.sin(2.0 * w - 0.7)) * strength,
    )
    f.P.add(
        'waist',
        x=7.0 * math.sin(w - 0.45) * strength,
        r=(-7.5 * math.sin(w - 0.55) - 1.8 * math.sin(2.0 * w - 1.1)) * strength,
    )
    f.P.add(
        'chest',
        y=7.5 * breath * strength,
        r=(4.2 * math.sin(w - 0.32) - 1.0 * math.sin(2.0 * w + 0.3)) * strength,
        sx=(0.055 * breath + 0.014 * hb) * strength,
        sy=(-0.030 * breath + 0.012 * hb) * strength,
    )

    # Breathing & fanning rib cage (staggered subtle asymmetry)
    set_ribs(
        f,
        expand=(13.5 * breath + 3.2 * hb) * strength,
        asym=5.0 * math.sin(w + 0.85) * strength,
        drop=-3.0 * breath * strength,
        breath_s=0.030 * breath * strength,
    )

    # Asynchronous upper spectral arms drifting wide & menacing with crawling digits
    set_arm(
        f, 'upper_left',
        lift=(18.5 * math.sin(w + 0.15) + 4.8 * math.sin(2.0 * w - 0.5)) * strength,
        open_elbow=(21.0 * math.sin(w - 0.55) + 4.5 * math.sin(2.0 * w - 1.1)) * strength,
        wrist=(23.5 * math.sin(w - 1.18) + 5.5 * math.sin(2.0 * w - 1.7)) * strength,
        curl=(18.0 * math.sin(w - 1.45) + 6.0 * math.sin(2.0 * w - 0.2)) * strength,
        spread=(14.5 * math.sin(w - 0.85)) * strength,
        ripple=12.5 * strength,
        phase=2.0 * w + 0.3,
    )
    set_arm(
        f, 'upper_right',
        lift=(19.5 * math.sin(w + 2.30) + 4.5 * math.sin(2.0 * w + 0.85)) * strength,
        open_elbow=(20.5 * math.sin(w + 1.65) - 4.0 * math.sin(2.0 * w + 0.15)) * strength,
        wrist=(23.0 * math.sin(w + 1.02) + 5.5 * math.sin(2.0 * w - 0.45)) * strength,
        curl=(17.5 * math.sin(w + 0.68) + 5.5 * math.sin(2.0 * w + 1.4)) * strength,
        spread=(13.5 * math.sin(w + 1.25)) * strength,
        ripple=12.5 * strength,
        phase=2.0 * w + 2.1,
    )

    # Lower supporting arms gently flexing elbows & shifting finger tension while grounded
    set_arm(
        f, 'lower_left',
        lift=4.5 * math.sin(w + 0.9) * strength,
        open_elbow=5.5 * math.sin(w + 0.3) * strength,
        wrist=-5.0 * math.sin(w + 0.2) * strength,
        curl=4.5 * math.sin(2.0 * w + 0.4) * strength,
        spread=4.0 * math.sin(w - 0.3) * strength,
        ripple=3.5 * strength,
        phase=2.0 * w + 3.2,
    )
    set_arm(
        f, 'lower_right',
        lift=4.5 * math.sin(w + 3.6) * strength,
        open_elbow=5.0 * math.sin(w + 3.0) * strength,
        wrist=5.0 * math.sin(w + 0.2) * strength,
        curl=4.5 * math.sin(2.0 * w + 2.4) * strength,
        spread=4.0 * math.sin(w + 2.7) * strength,
        ripple=3.5 * strength,
        phase=2.0 * w + 4.8,
    )

    # Traveling S-curve ghost wisps
    set_trails(
        f,
        sway_l=-4.5 * math.sin(w - 0.4) * strength,
        sway_r=4.5 * math.sin(w + 1.1) * strength,
        wave_amp=13.5 * strength,
        phase_l=w - 0.2,
        phase_r=w + 1.45,
        spread=(4.5 + 3.5 * breath) * strength,
    )
    # Extra harmonic curl at tips for smoky fluidity
    for side, ph in (('left', 0.4), ('right', 2.2)):
        for i, amp in ((2, 7.5), (3, 11.5)):
            f.P.add(f'trail_{side}_{i}', r=amp * math.sin(2.0 * w - i * 0.8 + ph) * strength)

    # Pulsing dark-star heart
    set_core(
        f,
        scale=(0.075 * breath + 0.032 * hb) * strength,
        stretch=0.025 * math.cos(w) * strength,
        wave=0.042 * strength,
        phase=2.0 * w,
        y_shift=3.5 * breath * strength,
    )


def action_living(f, t, dur, floor=0.22):
    """Blend seamlessly from idle_loop(0) at t=0 and t=dur into subtle live sway mid-clip."""
    env = hold(t, 0.0, 0.16, dur - 0.22, dur)
    # At t=0 and t=dur, evaluate living at t=0 with weight 1.0 for clean clip-to-idle join.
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


def idle_loop(t):
    f = Frame()
    living(f, t, 1.0)
    f.extra['support'] = {'lower_left': 0.88, 'lower_right': 0.88}
    return sanitize(f)


def attack(t):
    """REACH_MOVE (1.25s, contact@0.52): coiled stalking crouch -> whipping lower_left slash."""
    dur, ct = 1.25, 0.52
    f = Frame()
    action_living(f, t, dur, 0.18)

    a, h = strike_env(t, ct, dur, ant_peak=0.29, hit_stop=0.050)
    _, h_chest = strike_env(t, ct, dur, ant_peak=0.29, hit_stop=0.050, delay=0.022)
    _, h_elb = strike_env(t, ct, dur, ant_peak=0.29, hit_stop=0.050, delay=0.026)
    _, h_wri = strike_env(t, ct, dur, ant_peak=0.29, hit_stop=0.050, delay=0.052)
    # High arcing swing through the strike plane so claws whip wide rather than sliding flat
    arc_up = bump(t, ct - 0.22, ct - 0.05, ct + 0.14)
    whip = kick(t, ct + 0.055, freq=3.1, damp=5.8)

    # Dip torso y on leftward lunge so planted lower_right elbow flexes instead of locking taut!
    f.P.add('torso', x=42.0 * a - 74.0 * h, y=16.0 * a - 50.0 * h, r=-9.5 * a + 12.0 * h)
    f.P.add('waist', x=10.0 * a + 12.0 * h, r=7.5 * a - 10.5 * h_chest)
    f.P.add('chest', r=-10.0 * a + 12.5 * h_chest,
            sx=-0.065 * a + 0.055 * h, sy=0.055 * a - 0.042 * h)

    set_ribs(f, expand=-11.0 * a + 16.0 * h_chest, asym=-7.0 * a + 9.0 * h, breath_s=0.03 * h)
    set_core(f, scale=-0.10 * a + 0.16 * h, stretch=0.05 * a - 0.04 * h,
             wave=0.03 * max(a, abs(h)), phase=t * TAU * 4.5)

    # Primary slashing weapon: lower_left lifts off floor, coils tight, then whips far left!
    fin_curl = [
        -22.0 * a + 36.0 * strike_env(t, ct, dur, delay=0.04 + d * 0.016)[1] + 9.0 * whip
        for d in range(DIGITS['lower_left'])
    ]
    set_arm(
        f, 'lower_left',
        lift=40.0 * a + 24.0 * h + 18.0 * arc_up,
        open_elbow=-40.0 * a + 50.0 * h_elb + 8.0 * whip,
        wrist=-26.0 * a + 34.0 * h_wri + 13.0 * whip,
        spread=24.0 * a + 10.0 * arc_up - 8.0 * h,
        stagger_curl=fin_curl,
    )

    # Secondary threat: upper_left counter-reaches HIGH overhead during slash (distinct from sweep!)
    set_arm(
        f, 'upper_left',
        lift=12.0 * a + 30.0 * h,
        open_elbow=-22.0 * a + 24.0 * h_elb,
        wrist=-16.0 * a - 14.0 * h_wri + 9.0 * whip,
        curl=-12.0 * a + 24.0 * h_wri,
        spread=16.0 * a + 18.0 * h,
    )

    # Counterbalance: upper_right drags back & low-wide behind body for crisp silhouette contrast
    set_arm(
        f, 'upper_right',
        lift=-4.0 * a - 10.0 * h_chest,
        open_elbow=-14.0 * a + 36.0 * h_elb,
        wrist=-10.0 * a + 24.0 * h_wri - 8.0 * whip,
        curl=16.0 * a - 16.0 * h_wri,
        spread=-6.0 * a + 20.0 * h,
    )

    # Inertial trailing wisps whip right during leftward lunge
    set_trails(
        f,
        sway_l=-16.0 * a + 20.0 * h_wri + 14.0 * whip,
        sway_r=-14.0 * a + 24.0 * h_wri + 16.0 * whip,
        wave_amp=14.0 * max(a, abs(h)) + 10.0 * abs(whip),
        phase_l=t * TAU * 2.2,
        phase_r=t * TAU * 2.2 + 0.9,
        spread=8.0 * h,
    )

    # Smooth lift and replant of lower_left; keep lower_right comfortably planted
    lift_ll = hold(t, 0.04, 0.18, 0.84, 1.14)
    f.extra['support'] = {
        'lower_right': 0.88,
        'lower_left': 0.88 * (1.0 - lift_ll),
    }
    return sanitize(f)


def sweep(t):
    """SWEEP_MOVE (1.40s, contact@0.58): wide dual-left-arm X-scything cross-cleave."""
    dur, ct = 1.40, 0.58
    f = Frame()
    action_living(f, t, dur, 0.16)

    a, h = strike_env(t, ct, dur, ant_peak=0.33, hit_stop=0.055)
    _, h_c = strike_env(t, ct, dur, ant_peak=0.33, hit_stop=0.055, delay=0.025)
    _, h_e = strike_env(t, ct, dur, ant_peak=0.33, hit_stop=0.055, delay=0.032)
    _, h_w = strike_env(t, ct, dur, ant_peak=0.33, hit_stop=0.055, delay=0.058)
    a_lo, h_lo = strike_env(t, ct, dur, ant_peak=0.35, hit_stop=0.055, delay=0.028)
    whip = kick(t, ct + 0.06, freq=2.8, damp=5.2)

    # Deep right coil -> ripping low-left crouch-twist
    f.P.add('torso', x=50.0 * a - 80.0 * h, y=22.0 * a - 58.0 * h, r=-12.5 * a + 15.0 * h)
    f.P.add('waist', x=12.0 * a + 14.0 * h, r=10.5 * a - 13.0 * h_c)
    f.P.add('chest', r=-13.5 * a + 14.5 * h_c,
            sx=-0.075 * a + 0.068 * h, sy=0.065 * a - 0.045 * h)

    set_ribs(f, expand=-12.0 * a + 20.0 * h_c, asym=-10.0 * a + 13.0 * h, breath_s=0.035 * h)
    set_core(f, scale=-0.12 * a + 0.18 * h, stretch=0.06 * a - 0.05 * h,
             wave=0.035 * max(a, abs(h)), phase=t * TAU * 4.0)

    # upper_left: winds diagonally HIGH overhead -> scythes LOW DOWN-LEFT (compensate parent CW twist)
    set_arm(
        f, 'upper_left',
        lift=26.0 * a - 40.0 * h,
        open_elbow=-26.0 * a + 50.0 * h_e + 10.0 * whip,
        wrist=-22.0 * a + 34.0 * h_w + 14.0 * whip,
        curl=-20.0 * a + 34.0 * h_w,
        spread=26.0 * a - 10.0 * h,
    )

    # lower_left: drops LOW & tucked under chest -> cross-rakes HIGH-UP-LEFT (X-scissor!)
    set_arm(
        f, 'lower_left',
        lift=-20.0 * a_lo + 60.0 * h_lo,
        open_elbow=-38.0 * a_lo + 52.0 * h_e - 8.0 * whip,
        wrist=-18.0 * a_lo - 26.0 * h_w + 12.0 * whip,
        curl=-16.0 * a_lo + 36.0 * h_w,
        spread=22.0 * a_lo + 10.0 * h_lo,
    )

    # upper_right: counter-twists tight-low then flings high-wide right
    set_arm(
        f, 'upper_right',
        lift=-8.0 * a + 28.0 * h_c,
        open_elbow=-24.0 * a + 44.0 * h_e,
        wrist=-16.0 * a + 28.0 * h_w - 10.0 * whip,
        curl=20.0 * a - 20.0 * h_w,
        spread=-10.0 * a + 24.0 * h,
    )

    set_trails(
        f,
        sway_l=-20.0 * a + 24.0 * h_w + 16.0 * whip,
        sway_r=-18.0 * a + 30.0 * h_w + 18.0 * whip,
        wave_amp=16.0 * max(a, abs(h)) + 12.0 * abs(whip),
        phase_l=t * TAU * 2.4,
        phase_r=t * TAU * 2.4 + 0.85,
        spread=12.0 * h,
    )

    lift_ll = hold(t, 0.05, 0.20, 0.94, 1.28)
    # Soften lower_right slightly at deep peak so shoulder/elbow flow cleanly without locking
    f.extra['support'] = {
        'lower_right': 0.88 - 0.14 * max(0.0, h),
        'lower_left': 0.88 * (1.0 - lift_ll),
    }
    return sanitize(f)


def grasp(t):
    """GRASP_MOVE (1.50s, contact@0.62): terrifying wide spider spread -> twin-claw bear-trap clamp."""
    dur, ct = 1.50, 0.62
    f = Frame()
    action_living(f, t, dur, 0.14)

    # Custom lingering crush curve so the clenched grab really holds tension before eerie release
    a = key(t, (0.0, 0.0), (0.20, 0.72), (0.38, 1.0), (0.49, 0.96), (0.58, 0.0), (dur, 0.0))
    h = key(t, (0.0, 0.0), (0.48, 0.0), (0.58, 0.88), (ct, 1.0), (0.76, 0.96),
            (0.98, 0.52), (1.22, -0.07), (1.38, 0.015), (dur, 0.0))
    h_r = key(t - 0.032, (0.0, 0.0), (0.48, 0.0), (0.58, 0.88), (ct, 1.0), (0.76, 0.96),
              (0.98, 0.54), (1.22, -0.07), (1.38, 0.015), (dur, 0.0))
    crush_tremor = hold(t, ct, ct + 0.02, 0.76, 0.90) * math.sin(TAU * 15.0 * t)
    release_creep = bump(t, 0.78, 1.06, 1.40)

    # Draw back/tall expanding chest, hollowing core -> lunge forward-low hunching tight!
    f.P.add('torso', x=36.0 * a - 58.0 * h, y=24.0 * a - 46.0 * h, r=-3.0 * a + 8.5 * h)
    f.P.add('waist', x=8.0 * a + 10.0 * h, r=3.5 * a - 7.5 * h)
    f.P.add('chest', r=-3.5 * a + 8.5 * h,
            sx=0.072 * a - 0.078 * h, sy=0.055 * a - 0.035 * h)

    # Ribs open wide on inhale-spread, snap tightly inward clamping during grab!
    set_ribs(f, expand=15.0 * a - 18.0 * h + 2.5 * crush_tremor,
             asym=3.5 * math.sin(TAU * t / dur), breath_s=0.03 * (a - h))
    set_core(f, scale=-0.14 * a + 0.20 * h + 0.025 * crush_tremor,
             stretch=0.06 * a - 0.06 * h, wave=0.028 * h, phase=t * TAU * 6.0)

    # Twin upper arms: BALANCED V-wide spider-jaw open -> violent inward clamp into clenched fists!
    for name, hv, off, l_ant, l_hit in (
        ('upper_left', h, 0.0, 22.0, -24.0),
        ('upper_right', h_r, 0.032, 34.0, -28.0),
    ):
        stagger = []
        for d in range(DIGITS[name]):
            hd = key(t - off - d * 0.018, (0.0, 0.0), (0.49, 0.0), (0.58, 0.84),
                     (ct, 1.0), (0.78, 0.98), (1.04, 0.58), (1.28, -0.05), (dur, 0.0))
            stagger.append(-28.0 * a + 48.0 * hd + 3.5 * crush_tremor)
        set_arm(
            f, name,
            lift=l_ant * a + l_hit * hv + 1.8 * crush_tremor,
            open_elbow=46.0 * a - 52.0 * hv - 2.2 * crush_tremor,
            wrist=34.0 * a - 38.0 * hv,
            spread=34.0 * a - 20.0 * hv,
            ripple=12.0 * release_creep,
            phase=t * TAU * 3.5 + off * 18.0,
            stagger_curl=stagger,
        )

    set_trails(
        f,
        sway_l=-10.0 * a + 16.0 * h,
        sway_r=-8.0 * a + 20.0 * h,
        wave_amp=12.0 * max(a, h) + 5.0 * abs(crush_tremor),
        phase_l=t * TAU * 2.0,
        phase_r=t * TAU * 2.0 + 1.2,
        spread=14.0 * a - 10.0 * h,
    )

    f.extra['support'] = {'lower_left': 0.88, 'lower_right': 0.88}
    return sanitize(f)


def pulse(t):
    """PULSE_MOVE (1.55s, contact@0.64): deep implosion cocoon -> explosive levitating shockwave."""
    dur, ct = 1.55, 0.64
    f = Frame()
    action_living(f, t, dur, 0.14)

    a = key(t, (0.0, 0.0), (0.22, 0.72), (0.42, 1.0), (0.52, 0.96), (0.60, 0.0), (dur, 0.0))
    h = key(t, (0.0, 0.0), (0.52, 0.0), (0.60, 0.90), (ct, 1.0), (0.76, 0.97),
            (1.00, 0.44), (1.26, -0.09), (1.42, 0.02), (dur, 0.0))
    h_lag = key(t - 0.038, (0.0, 0.0), (0.52, 0.0), (0.60, 0.90), (ct, 1.0), (0.76, 0.97),
                (1.02, 0.44), (1.28, -0.08), (dur, 0.0))
    blast_vib = hold(t, ct, ct + 0.02, 0.78, 0.98) * math.sin(TAU * 17.0 * t)
    charge_vib = hold(t, 0.28, 0.36, 0.50, 0.58) * math.sin(TAU * 14.0 * t)

    # Implode low-hunched -> explode HIGH arched open (balanced chest lean so burst is symmetrical!)
    f.P.add('torso',
            x=16.0 * a - 24.0 * h,
            y=-52.0 * a + 48.0 * h + 2.5 * blast_vib,
            r=5.5 * a - 3.0 * h)
    f.P.add('waist', r=-6.5 * a + 4.5 * h_lag)
    f.P.add('chest', r=6.5 * a - 4.5 * h,
            sx=-0.092 * a + 0.105 * h + 0.015 * charge_vib,
            sy=-0.068 * a + 0.085 * h)

    # Ribs clamp cocoon-tight -> explode flung wide outward!
    set_ribs(f, expand=-20.0 * a + 25.0 * h + 3.0 * blast_vib,
             drop=7.0 * a - 6.0 * h, breath_s=-0.04 * a + 0.055 * h)

    # Staggered core implosion -> shockwave bloom
    for i, (bn, wt) in enumerate(zip(CORE, (0.95, 1.25, 1.0, 0.85))):
        hc = key(t - i * 0.028, (0.0, 0.0), (0.52, 0.0), (ct, 1.0), (0.78, 0.95),
                 (1.08, 0.32), (dur, 0.0))
        sc = -0.17 * wt * a + 0.24 * wt * hc + 0.03 * blast_vib
        f.P.add(bn, sx=sc, sy=sc + 0.04 * (hc - a))

    # Upper arms: tightly wrapped inward over chest -> balanced starburst overhead/outward!
    for name, l_ant, l_hit in (('upper_left', -30.0, 26.0), ('upper_right', -34.0, 40.0)):
        set_arm(
            f, name,
            lift=l_ant * a + l_hit * h + 2.5 * blast_vib,
            open_elbow=-56.0 * a + 52.0 * h_lag - 2.5 * blast_vib,
            wrist=-36.0 * a + 36.0 * h_lag + 4.0 * blast_vib,
            curl=44.0 * a - 28.0 * h_lag,
            spread=-18.0 * a + 36.0 * h,
        )

    # Lower arms: hunch tight inward during implosion -> flare wide off floor during blast!
    for name in ('lower_left', 'lower_right'):
        set_arm(
            f, name,
            lift=-18.0 * a + 26.0 * h,
            open_elbow=-30.0 * a + 36.0 * h_lag,
            wrist=-14.0 * a + 22.0 * h_lag,
            curl=24.0 * a - 18.0 * h_lag,
            spread=-12.0 * a + 26.0 * h,
        )

    # Trails compress tight inward -> billow dramatically outward in shockwave!
    set_trails(
        f,
        sway_l=6.0 * a - 14.0 * h_lag,
        sway_r=-6.0 * a + 16.0 * h_lag,
        wave_amp=5.0 * a + 22.0 * h_lag,
        phase_l=t * TAU * 3.0,
        phase_r=t * TAU * 3.0 + 0.4,
        spread=-14.0 * a + 28.0 * h_lag,
    )

    # Planted during crouch-implosion, smoothly releases off floor during high shockwave peak!
    air = hold(t, 0.50, 0.60, 0.84, 1.18)
    sup = 0.88 * (1.0 - 0.88 * air)
    f.extra['support'] = {'lower_left': sup, 'lower_right': sup}
    return sanitize(f)


def scatter(t):
    """SCATTER_MOVE (1.65s, contact@0.70): climactic aerial 4-arm liberation strike."""
    dur, ct = 1.65, 0.70
    f = Frame()
    action_living(f, t, dur, 0.12)

    a, h = strike_env(t, ct, dur, ant_peak=0.40, hit_stop=0.062)
    _, h_c = strike_env(t, ct, dur, ant_peak=0.40, hit_stop=0.062, delay=0.025)
    _, h_e = strike_env(t, ct, dur, ant_peak=0.40, hit_stop=0.062, delay=0.036)
    _, h_w = strike_env(t, ct, dur, ant_peak=0.40, hit_stop=0.062, delay=0.064)
    whip = kick(t, ct + 0.068, freq=2.7, damp=4.4)
    float_env = hold(t, 0.04, 0.30, 0.96, 1.48)

    # High coiled aerial float -> violent diagonal forward-left plunge-slash!
    f.P.add(
        'torso',
        x=52.0 * a - 92.0 * h,
        y=82.0 * a + 28.0 * float_env - 14.0 * h,
        r=-15.0 * a + 17.0 * h,
    )
    f.P.add('waist', x=14.0 * a + 16.0 * h, r=16.0 * a - 15.0 * h_c)
    f.P.add('chest', r=-16.0 * a + 15.5 * h_c,
            sx=-0.088 * a + 0.11 * h, sy=0.075 * a + 0.08 * h)

    set_ribs(f, expand=-18.0 * a + 26.0 * h_c, asym=-11.0 * a + 12.0 * h,
             breath_s=-0.035 * a + 0.055 * h)
    set_core(f, scale=-0.16 * a + 0.26 * h, stretch=0.08 * a - 0.06 * h,
             wave=0.045 * float_env, phase=t * TAU * 4.5)

    # All 4 arms coil tight asynchronously -> explode into grand 4-way ripping X-slash!
    set_arm(
        f, 'upper_left',
        lift=24.0 * a - 30.0 * h,
        open_elbow=-42.0 * a + 54.0 * h_e + 12.0 * whip,
        wrist=-32.0 * a + 38.0 * h_w + 15.0 * whip,
        curl=36.0 * a - 22.0 * h_w,
        spread=-14.0 * a + 34.0 * h,
    )
    set_arm(
        f, 'upper_right',
        lift=-12.0 * a + 36.0 * h_c,
        open_elbow=-42.0 * a + 54.0 * h_e - 10.0 * whip,
        wrist=-30.0 * a + 36.0 * h_w - 14.0 * whip,
        curl=34.0 * a - 24.0 * h_w,
        spread=-14.0 * a + 34.0 * h,
    )
    _, h_ll = strike_env(t, ct, dur, ant_peak=0.40, hit_stop=0.062, delay=0.032)
    set_arm(
        f, 'lower_left',
        lift=28.0 * a + 56.0 * h_ll,
        open_elbow=-48.0 * a + 52.0 * h_e + 10.0 * whip,
        wrist=-22.0 * a + 34.0 * h_w + 14.0 * whip,
        curl=36.0 * a + 34.0 * h_w,
        spread=-10.0 * a + 28.0 * h,
    )
    _, h_lr = strike_env(t, ct, dur, ant_peak=0.40, hit_stop=0.062, delay=0.046)
    set_arm(
        f, 'lower_right',
        lift=-30.0 * a + 40.0 * h_lr,
        open_elbow=-40.0 * a + 44.0 * h_e - 10.0 * whip,
        wrist=-20.0 * a + 30.0 * h_w - 12.0 * whip,
        curl=32.0 * a - 20.0 * h_w,
        spread=-12.0 * a + 30.0 * h,
    )

    set_trails(
        f,
        sway_l=-24.0 * a + 28.0 * h_w + 18.0 * whip,
        sway_r=-20.0 * a + 34.0 * h_w + 20.0 * whip,
        wave_amp=12.0 * a + 26.0 * max(0.0, h_w) + 12.0 * abs(whip),
        phase_l=t * TAU * 2.8,
        phase_r=t * TAU * 2.8 + 0.7,
        spread=-10.0 * a + 26.0 * h_w,
    )

    # Fully airborne across strike, then gracefully glides back onto planted lower hands
    air = hold(t, 0.03, 0.22, 1.12, 1.54)
    sup = 0.88 * (1.0 - air)
    f.extra['support'] = {'lower_left': sup, 'lower_right': sup}
    return sanitize(f)


def cast(t):
    """CAST (1.40s) — DISTINCT eerie occult weaving (high beckon + low core-pass)."""
    dur = 1.40
    f = Frame()
    action_living(f, t, dur, 0.16)

    env = hold(t, 0.0, 0.24, 1.06, dur)
    u = t / dur
    sway = math.sin(TAU * u)
    sway2 = math.sin(TAU * u - 0.85)
    flourish = bump(t, 0.16, 0.66, 1.28)
    crest = bump(t, 0.42, 0.82, 1.32)

    # Sinuous figure-S torso weave
    f.P.add('torso', x=-30.0 * sway * env, y=18.0 * flourish - 12.0 * math.cos(TAU * u) * env,
            r=9.5 * sway * env)
    f.P.add('waist', x=-8.0 * sway2 * env, r=-11.5 * sway2 * env)
    f.P.add('chest', r=10.5 * sway2 * env, sx=0.055 * crest, sy=0.045 * flourish)

    # Asymmetric swaying ribs (left opens while right closes, then trades)
    set_ribs(f, expand=11.0 * flourish, asym=14.0 * sway * env, breath_s=0.03 * crest)

    # Rising occult chime pulse traveling bottom -> top through core stack
    for i, bn in enumerate(reversed(CORE)):
        ch = bump(t, 0.14 + i * 0.11, 0.56 + i * 0.10, 1.18 + i * 0.05)
        f.P.add(bn, s=0.17 * ch, y=6.0 * ch)

    # upper_left: high hypnotic beckoning arc with spiraling wrist & cascading finger wave
    set_arm(
        f, 'upper_left',
        lift=30.0 * flourish + 12.0 * math.sin(TAU * 1.5 * u) * env,
        open_elbow=(32.0 * math.cos(TAU * u) - 12.0) * env,
        wrist=38.0 * math.sin(TAU * 1.5 * u - 0.4) * env,
        curl=(18.0 * math.sin(TAU * 2.0 * u - 0.6) + 8.0) * env,
        spread=24.0 * crest,
        ripple=24.0 * env,
        phase=TAU * 3.0 * u,
    )

    # upper_right: sweeps boldly LOW across the pulsing core in counter-phase, twisting palm upward
    set_arm(
        f, 'upper_right',
        lift=(-40.0 * bump(t, 0.06, 0.48, 0.98) + 28.0 * bump(t, 0.68, 1.00, 1.35)),
        open_elbow=(-52.0 * bump(t, 0.08, 0.54, 1.06) + 32.0 * bump(t, 0.72, 1.04, 1.36)),
        wrist=-38.0 * math.sin(TAU * 1.5 * u + 0.5) * env,
        curl=(-18.0 * math.cos(TAU * 1.5 * u)) * env,
        spread=24.0 * flourish,
        ripple=21.0 * env,
        phase=TAU * 3.0 * u + 1.8,
    )

    set_trails(
        f,
        sway_l=20.0 * sway2 * env,
        sway_r=22.0 * sway2 * env,
        wave_amp=18.0 * env,
        phase_l=TAU * 2.0 * u,
        phase_r=TAU * 2.0 * u + 1.35,
        spread=12.0 * crest,
    )

    f.extra['support'] = {'lower_left': 0.85, 'lower_right': 0.85}
    return sanitize(f)


def power_up(t):
    """POWER_UP (1.20s): brief dread crouch -> levitating swell with tall crooked arms & tremor."""
    dur = 1.20
    f = Frame()
    action_living(f, t, dur, 0.15)

    dip = bump(t, 0.0, 0.19, 0.40)
    swell = key(t, (0.0, 0.0), (0.22, 0.0), (0.48, 0.95), (0.58, 1.0),
                (0.76, 0.92), (1.02, 0.22), (dur, 0.0))
    tremor = hold(t, 0.44, 0.52, 0.74, 0.92) * math.sin(TAU * 16.5 * t)

    f.P.add('torso', y=-28.0 * dip + 46.0 * swell + 2.0 * tremor,
            r=4.5 * dip - 6.0 * swell)
    f.P.add('waist', r=-5.5 * dip + 7.5 * swell)
    f.P.add('chest', r=5.0 * dip - 8.5 * swell,
            sx=-0.055 * dip + 0.095 * swell,
            sy=-0.035 * dip + 0.105 * swell)

    set_ribs(f, expand=-10.0 * dip + 22.0 * swell + 2.5 * tremor,
             drop=5.0 * dip - 6.0 * swell, breath_s=0.045 * swell)
    set_core(f, scale=-0.10 * dip + 0.23 * swell + 0.025 * tremor,
             stretch=0.06 * swell, wave=0.035 * swell, phase=t * TAU * 5.0)

    # Hoist upper arms tall & crooked with flaring claws & dread shimmer
    for name, off in (('upper_left', 0.0), ('upper_right', 0.04)):
        sw = key(t - off, (0.0, 0.0), (0.22, 0.0), (0.50, 0.96), (0.60, 1.0),
                 (0.78, 0.90), (1.04, 0.20), (dur, 0.0))
        set_arm(
            f, name,
            lift=-18.0 * dip + 44.0 * sw + 2.2 * tremor,
            open_elbow=-28.0 * dip - 20.0 * sw + 22.0 * bump(t, 0.48, 0.68, 1.02),
            wrist=14.0 * dip - 28.0 * sw + 4.5 * tremor,
            curl=20.0 * dip - 22.0 * sw,
            spread=-10.0 * dip + 30.0 * sw,
            ripple=8.0 * sw,
            phase=t * TAU * 4.0 + off * 14.0,
        )

    # Slight bracing release off floor during high levitation peak so elbows stay fluid
    for name in ('lower_left', 'lower_right'):
        set_arm(f, name, lift=-10.0 * dip + 10.0 * swell,
                open_elbow=-12.0 * dip + 14.0 * swell, spread=12.0 * swell)

    set_trails(
        f,
        wave_amp=16.0 * swell + 5.0 * abs(tremor),
        phase_l=t * TAU * 3.2,
        phase_r=t * TAU * 3.2 + 1.1,
        spread=-8.0 * dip + 18.0 * swell,
    )

    sup = 0.88 * (1.0 - 0.62 * swell)
    f.extra['support'] = {'lower_left': sup, 'lower_right': sup}
    return sanitize(f)


def hurt(t):
    """HURT (0.60s): sharp hollow cave-in, snap-back twist & floppy arm/finger whiplash."""
    dur = 0.60
    f = Frame()
    action_living(f, t, dur, 0.12)

    v = key(t, (0.0, 0.0), (0.072, 1.0), (0.15, 0.68), (0.28, -0.18),
            (0.42, 0.06), (0.52, -0.015), (dur, 0.0))
    lag_e = kick(t, 0.055, freq=3.6, damp=7.5)
    lag_w = kick(t, 0.090, freq=3.8, damp=7.0)
    lag_f = kick(t, 0.115, freq=4.2, damp=6.8)

    f.P.add('torso', x=46.0 * v, y=-22.0 * v, r=-11.5 * v)
    f.P.add('waist', x=-8.0 * v, r=10.5 * v)
    f.P.add('chest', x=18.0 * v, r=-13.0 * v, sx=-0.105 * v, sy=0.082 * v)

    # Impact rattles left ribs inward and knocks right ribs outward
    f.P.add('rib_upper_left', x=16.0 * v, r=13.0 * v + 5.0 * lag_e, sx=-0.06 * v)
    f.P.add('rib_lower_left', x=12.0 * v, r=11.0 * v + 4.0 * lag_e)
    f.P.add('rib_upper_right', x=14.0 * v, r=-11.0 * v - 5.0 * lag_e)
    f.P.add('rib_lower_right', x=10.0 * v, r=-8.0 * v - 4.0 * lag_e)

    set_core(f, scale=-0.09 * v, stretch=0.09 * v, wave=0.045 * abs(lag_e), phase=t * TAU * 9.0)

    # Arms thrown off-balance with staggered floppy distal whiplash (compensate CW recoil)
    set_arm(
        f, 'upper_left',
        lift=8.0 * v,
        open_elbow=30.0 * v + 18.0 * lag_e,
        wrist=-26.0 * v + 28.0 * lag_w,
        curl=-18.0 * v + 24.0 * lag_f,
        spread=24.0 * v,
    )
    set_arm(
        f, 'upper_right',
        lift=34.0 * v,
        open_elbow=28.0 * v - 18.0 * lag_e,
        wrist=22.0 * v - 26.0 * lag_w,
        curl=-16.0 * v + 22.0 * lag_f,
        spread=24.0 * v,
    )

    set_trails(
        f,
        sway_l=-22.0 * v + 18.0 * lag_w,
        sway_r=-18.0 * v + 20.0 * lag_w,
        wave_amp=14.0 * abs(lag_w),
        phase_l=t * TAU * 5.0,
        phase_r=t * TAU * 5.0 + 0.6,
        spread=12.0 * v,
    )

    # Relax front support briefly as body jolts backward right
    f.extra['support'] = {
        'lower_left': 0.88 - 0.36 * max(0.0, v),
        'lower_right': 0.88 - 0.12 * max(0.0, v),
    }
    return sanitize(f)


def die(t):
    """DIE (1.90s, dissolve@1.10): full-scale spectral unraveling — ZERO mini shrink-toy!

    0.00-0.32s : sharp agony stagger back-right.
    0.32-0.78s : arched silent shriek upward as core spasms wildly.
    0.62-1.45s : limbs lose tension one by one in staggered cascade; torso slumps low & heavy
                 while keeping sx, sy >= 0.80 (subtle wisp elongation, NEVER miniature clone!).
    0.76-1.86s : smooth ink/smoke alpha dissolve with trails streaming outward.
    """
    f = Frame()

    stagger = key(t, (0.0, 0.0), (0.11, 1.0), (0.28, 0.72), (0.48, 0.0), (1.90, 0.0))
    arch = key(t, (0.0, 0.0), (0.24, 0.0), (0.48, 0.94), (0.58, 1.0), (0.82, 0.25), (1.08, 0.0), (1.90, 0.0))
    slump = ease(seg(t, 0.64, 1.62))
    drift = ease_out(seg(t, 0.92, 1.88))
    spasm = hold(t, 0.28, 0.36, 0.70, 0.88) * math.sin(TAU * 15.0 * t)
    dying_sway = math.sin(t * TAU * 0.95) * ease(seg(t, 0.70, 1.20))

    # Full-scale torso/chest unraveling (sx >= 0.82, sy >= 0.88 at all times!)
    f.P.add(
        'torso',
        x=32.0 * stagger - 14.0 * arch + 38.0 * slump + 16.0 * drift,
        y=-20.0 * stagger + 38.0 * arch - 108.0 * slump + 14.0 * dying_sway,
        r=-10.0 * stagger + 8.0 * arch - 18.0 * slump - 4.0 * drift,
        sx=-0.05 * stagger + 0.04 * arch - 0.14 * slump,
        sy=0.04 * stagger + 0.08 * arch - 0.06 * slump + 0.05 * drift,
    )
    f.P.add(
        'waist',
        r=9.0 * stagger - 9.0 * arch + 15.0 * slump + 5.0 * dying_sway,
        sx=-0.10 * slump,
        sy=0.04 * drift,
    )
    f.P.add(
        'chest',
        r=-10.0 * stagger + 10.0 * arch - 15.0 * slump,
        sx=-0.08 * stagger + 0.07 * arch - 0.12 * slump,
        sy=0.06 * stagger + 0.07 * arch - 0.05 * slump,
    )

    # Ribs crack open on shriek, then sag loosely apart as form unravels
    set_ribs(
        f,
        expand=-8.0 * stagger + 22.0 * arch + 18.0 * slump,
        asym=8.0 * stagger - 11.0 * arch + 9.0 * dying_sway,
        drop=-5.0 * arch + 18.0 * slump,
        breath_s=0.04 * arch - 0.05 * slump,
    )

    # Sputtering dark-star heart (strictly >= 0.78 — no flat collapse!)
    for i, bn in enumerate(('core_low', 'core_mid', 'core_top', 'core')):
        flick = math.sin(TAU * (5.5 + i * 0.9) * t) * hold(t, 0.15, 0.30, 0.95, 1.55)
        fade_sc = ease(seg(t, 0.95 + i * 0.08, 1.78))
        sc = 0.14 * arch + 0.11 * flick - 0.16 * fade_sc
        f.P.add(bn, y=8.0 * arch - 10.0 * fade_sc, sx=sc, sy=sc + 0.06 * fade_sc)

    # Staggered limb power-loss cascade: loose wide drooping tendrils (never bunched!)
    drop_order = [
        ('upper_right', 0.56, -42.0, -10.0, -28.0, 34.0),
        ('upper_left',  0.68, -46.0, -14.0, -26.0, 36.0),
        ('lower_right', 0.80, -20.0, -18.0, -18.0, 28.0),
        ('lower_left',  0.90, -22.0, -20.0, -18.0, 30.0),
    ]
    for idx, (name, t0, lim_lift, lim_open, lim_wri, lim_curl) in enumerate(drop_order):
        is_up = idx < 2
        sh_drop = ease(seg(t, t0, t0 + 0.62))
        el_drop = ease(seg(t, t0 + 0.08, t0 + 0.68))
        wr_drop = ease(seg(t, t0 + 0.15, t0 + 0.74))
        dg_curl = ease(seg(t, t0 - 0.06, t0 + 0.56))
        limp_sway = math.sin(t * TAU * 1.15 + idx * 1.1) * sh_drop

        set_arm(
            f, name,
            lift=(22.0 if is_up else 6.0) * stagger
                 + (36.0 if is_up else 14.0) * arch
                 + lim_lift * sh_drop
                 + 5.0 * limp_sway
                 + (3.0 * spasm if is_up else 0.0),
            open_elbow=(24.0 if is_up else 10.0) * stagger
                       + (30.0 if is_up else 16.0) * arch
                       + lim_open * el_drop
                       - 6.0 * limp_sway,
            wrist=(-18.0 if is_up else -8.0) * stagger
                  + (24.0 if is_up else 10.0) * arch
                  + lim_wri * wr_drop
                  + 8.0 * limp_sway,
            curl=(-16.0 if is_up else -6.0) * stagger
                 + (-18.0 if is_up else 8.0) * arch
                 + lim_curl * dg_curl,
            spread=(24.0 * stagger + 28.0 * arch) * (1.0 - dg_curl) - 14.0 * dg_curl,
            ripple=7.0 * (1.0 - 0.5 * sh_drop) * ease(seg(t, 0.25, 0.55)),
            phase=t * TAU * 2.8 + idx * 1.4,
        )
        # Gentle wisp-thinning along distal joints only (stays >= 0.80)
        wisp = ease(seg(t, 0.96 + idx * 0.05, 1.82))
        for j in range(1, 5):
            f.P.add(f'{name}_{j}', sx=-0.14 * wisp, sy=-0.10 * wisp)

    # Trails billow outward & drift wide like dissolving ink wisps
    wisp_out = ease(seg(t, 0.52, 1.75))
    set_trails(
        f,
        sway_l=-14.0 * stagger - 20.0 * wisp_out,
        sway_r=-12.0 * stagger + 24.0 * wisp_out,
        wave_amp=10.0 * arch + 26.0 * wisp_out,
        phase_l=t * TAU * 1.45,
        phase_r=t * TAU * 1.45 + 0.9,
        spread=12.0 * arch + 26.0 * wisp_out,
    )

    # Release floor support smoothly as shriek lifts and lower limbs buckle
    rel = ease(seg(t, 0.30, 0.62))
    f.extra['support'] = {'lower_left': 0.88 * (1.0 - rel), 'lower_right': 0.88 * (1.0 - rel)}

    # Keep ghostly full-size silhouette legible across dissolve@1.10s (alpha ~0.38 at 1.42s),
    # fully dissolved by 1.86-1.90s.
    alpha = 1.0 - ease(seg(t, 0.78, 1.86))
    # Subtle pale-cyan spectral tint shift as it turns into mist
    cool = ease(seg(t, 0.88, 1.80))
    f.tint = (1.0 - 0.14 * cool, 1.0 - 0.06 * cool, 1.0, alpha)
    return sanitize(f)


def summon(t):
    """SUMMON (1.50s): eerie materialization unfurling from draped limp curl into poise."""
    dur = 1.50
    f = Frame()
    curl_in = 1.0 - ease(seg(t, 0.06, 1.24))
    appear = ease(seg(t, 0.0, 0.78))
    crest = bump(t, 0.66, 1.02, dur)

    living(f, 0.0, ease(seg(t, 0.92, dur)))

    f.P.add(
        'torso',
        x=18.0 * curl_in,
        y=-68.0 * curl_in + 16.0 * crest,
        r=-13.0 * curl_in + 3.0 * crest,
        sx=-0.14 * curl_in + 0.03 * crest,
        sy=-0.10 * curl_in + 0.04 * crest,
    )
    f.P.add('waist', r=12.0 * curl_in)
    f.P.add('chest', r=-12.0 * curl_in + 4.0 * crest,
            sx=-0.10 * curl_in + 0.04 * crest, sy=-0.06 * curl_in)

    set_ribs(f, expand=-16.0 * curl_in + 12.0 * crest, drop=10.0 * curl_in)
    set_core(f, scale=-0.16 * curl_in + 0.18 * bump(t, 0.28, 0.72, 1.28))

    # Lower arms unfurl & plant first, upper arms drift wide & menace second
    seq = [('lower_left', 0.04), ('lower_right', 0.10), ('upper_left', 0.18), ('upper_right', 0.25)]
    for name, dly in seq:
        a = 1.0 - ease(seg(t, dly, dly + 1.02))
        is_up = name.startswith('upper')
        set_arm(
            f, name,
            lift=(-36.0 if is_up else -18.0) * a + (14.0 if is_up else 0.0) * crest,
            open_elbow=(-24.0 if is_up else -18.0) * a + (12.0 if is_up else 0.0) * crest,
            wrist=-22.0 * a,
            curl=34.0 * a - (10.0 if is_up else 0.0) * crest,
            spread=-12.0 * a + (16.0 if is_up else 0.0) * crest,
            ripple=12.0 * bump(t, dly + 0.35, dly + 0.78, dur),
            phase=t * TAU * 2.5 + dly * 9.0,
        )

    set_trails(
        f,
        wave_amp=12.0 * curl_in + 10.0 * crest,
        phase_l=t * TAU * 1.8,
        phase_r=t * TAU * 1.8 + 0.55,
        spread=-2.0 * curl_in + 6.0 * crest,
    )

    sup = 0.88 * ease(seg(t, 0.52, 1.22))
    f.extra['support'] = {'lower_left': sup, 'lower_right': sup}
    f.tint = (1.0, 1.0, 1.0, appear)
    return sanitize(f)


def revive(t):
    """REVIVE (1.50s): distinct gasping arched reformation & weary settle into poise."""
    dur = 1.50
    f = Frame()
    slump = 1.0 - ease(seg(t, 0.04, 1.06))
    gasp = bump(t, 0.42, 0.78, 1.32)
    appear = ease(seg(t, 0.0, 0.66))
    shiver = bump(t, 0.64, 0.84, 1.18) * math.sin(TAU * 13.0 * t)

    living(f, 0.0, ease(seg(t, 0.96, dur)))

    f.P.add(
        'torso',
        x=32.0 * slump - 12.0 * gasp,
        y=-86.0 * slump + 28.0 * gasp,
        r=-18.0 * slump + 8.0 * gasp,
        sx=-0.12 * slump + 0.05 * gasp,
        sy=-0.08 * slump + 0.06 * gasp,
    )
    f.P.add('waist', r=16.0 * slump - 8.0 * gasp)
    f.P.add('chest', r=-15.0 * slump + 11.0 * gasp,
            sx=-0.09 * slump + 0.07 * gasp, sy=-0.05 * slump + 0.05 * gasp)

    set_ribs(f, expand=-14.0 * slump + 22.0 * gasp + 2.0 * shiver, drop=12.0 * slump - 5.0 * gasp)
    set_core(f, scale=-0.15 * slump + 0.24 * gasp + 0.025 * shiver)

    for i, name in enumerate(ARMS):
        is_up = i < 2
        a = 1.0 - ease(seg(t, 0.08 + i * 0.055, 1.08 + i * 0.055))
        set_arm(
            f, name,
            lift=(-40.0 if is_up else -22.0) * a + (28.0 if is_up else 10.0) * gasp + 2.0 * shiver,
            open_elbow=(-24.0 if is_up else -20.0) * a + (28.0 if is_up else 12.0) * gasp,
            wrist=-24.0 * a + (18.0 if is_up else 0.0) * gasp,
            curl=36.0 * a - (18.0 if is_up else 0.0) * gasp,
            spread=-12.0 * a + (24.0 if is_up else 10.0) * gasp,
        )

    set_trails(
        f,
        sway_l=-16.0 * slump + 10.0 * gasp,
        sway_r=18.0 * slump + 12.0 * gasp,
        wave_amp=20.0 * slump + 16.0 * gasp,
        phase_l=t * TAU * 2.0,
        phase_r=t * TAU * 2.0 + 1.0,
        spread=16.0 * gasp,
    )

    sup = 0.88 * ease(seg(t, 0.68, 1.30))
    f.extra['support'] = {'lower_left': sup, 'lower_right': sup}
    cool = 1.0 - ease(seg(t, 0.20, 0.85))
    f.tint = (1.0 - 0.12 * cool, 1.0 - 0.05 * cool, 1.0, appear)
    return sanitize(f)


FUNCS = {name: globals()[name] for name in ANIMS}
