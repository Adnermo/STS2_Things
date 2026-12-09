"""Principal-Animator V5 Disney-12-Principle Kinematics for ThingsLagavulinHatchling (乐加维林幼体).

Engine upgrades over V4.5:
- 240Hz second-order spring-pendulum physics (`CHAINS` in rigdef.py) drives real inertial carapace follow-through
  on `shell_root` and whip-chain drag on `claw_l/r_upper -> jaw`, sculpted cleanly via `spring_mix`.
- Authored Hermite `Curve(..., 'go'/'go3'/'hit'/'hit3'/'stop')` timing & spacing on every combat action:
  slow coiled anticipation -> 3-5 frame explosive whip strike -> crisp 2-frame hit-stop -> heavy damped follow-through!
- Unlocked analytical 2-bone crustacean IK (`±78° / ±104°`) + C2-continuous tuck-to-IK blending = ZERO leg clamping,
  ZERO foot sub-floor penetration, ZERO IK transition snaps!
- True 2D curved claw arcs (vertical bear-trap clamp on T1 Siphon, curved upper-hook crab pounce + 2-step scuttle
  retreat on T2 Snip, huge overhead slam + crouched counter-coil + sweeping low-to-high uppercut on T4 Double!).
- True ground-leverage `wake_up` (front legs plant & lever heavy shell upward -> rear legs hoist -> threat rear-up
  -> heavy front-leg stomp + twin CLACK; ZERO balloon levitation!) and 4-beat staggered-collapse `die`.
"""
from __future__ import annotations

import math
from motion import (
    C,
    breath,
    clamp,
    ease_out,
    lerp,
    pulse_bell,
    seg,
    shake as _motion_shake,
    smooth,
    smoother,
    solve_2bone,
    wave,
)
from rigdef import (
    BODY_ROOT,
    LEG_FL_HIP,
    LEG_FL_KNEE,
    LEG_FL_TIP,
    LEG_ML_HIP,
    LEG_ML_KNEE,
    LEG_ML_TIP,
    LEG_MR_HIP,
    LEG_MR_KNEE,
    LEG_MR_TIP,
    LEG_RF_HIP,
    LEG_RF_KNEE,
    LEG_RF_TIP,
    LEG_RR_HIP,
    LEG_RR_KNEE,
    LEG_RR_TIP,
    ORIGIN,
)
from rigutil import Frame, Pose, bump as bell

TAU = 2.0 * math.pi

LIMB_SLOTS = (
    'claw_l_arm', 'claw_l_upper', 'claw_l_jaw',
    'claw_r_arm', 'claw_r_upper', 'claw_r_jaw',
    'leg_fl_u', 'leg_fl_tip',
    'leg_ml_u', 'leg_ml_tip',
    'leg_mr_u', 'leg_mr_tip',
    'leg_rr_u', 'leg_rr_tip',
    'leg_rf_u', 'leg_rf_tip',
)


def shake(t: float, t0: float, t1: float, amp: float, freq: float = 20.0) -> float:
    if t < t0 or t > t1:
        return 0.0
    env = 1.0 - smooth(seg(t, t0 + 0.35 * (t1 - t0), t1))
    return _motion_shake(t, t0, amp=amp, freq=freq, decay=4.5) * env


def _S(p: tuple[float, float]) -> tuple[float, float]:
    return (p[0] - ORIGIN[0], ORIGIN[1] - p[1])


def _vec(a: tuple[float, float], b: tuple[float, float]) -> tuple[float, float]:
    return (b[0] - a[0], b[1] - a[1])


def _len(v: tuple[float, float]) -> float:
    return math.hypot(v[0], v[1])


def _ang_deg(v: tuple[float, float]) -> float:
    return math.degrees(math.atan2(v[1], v[0]))


_BODY_S = _S(BODY_ROOT)


def _leg_geom(hip_p, knee_p, tip_p, bend_sign: float):
    hs, ks, ts = _S(hip_p), _S(knee_p), _S(tip_p)
    return dict(
        hip_in_body=_vec(_BODY_S, hs),
        tip_rest=ts,
        L1=_len(_vec(hs, ks)),
        L2=_len(_vec(ks, ts)),
        a10=_ang_deg(_vec(hs, ks)),
        a20=_ang_deg(_vec(ks, ts)),
        bend=bend_sign,
    )


_LEGS = {
    'fl': _leg_geom(LEG_FL_HIP, LEG_FL_KNEE, LEG_FL_TIP, -1.0),
    'ml': _leg_geom(LEG_ML_HIP, LEG_ML_KNEE, LEG_ML_TIP, -1.0),
    'mr': _leg_geom(LEG_MR_HIP, LEG_MR_KNEE, LEG_MR_TIP, +1.0),
    'rr': _leg_geom(LEG_RR_HIP, LEG_RR_KNEE, LEG_RR_TIP, +1.0),
    'rf': _leg_geom(LEG_RF_HIP, LEG_RF_KNEE, LEG_RF_TIP, +1.0),
}

_TUCK_LEG_CFG = {
    'fl': (48.0, 58.0, 88.0, -82.0, -0.44),
    'ml': (38.0, 18.0, 92.0, -76.0, -0.44),
    'mr': (-46.0, -24.0, 94.0, 82.0, -0.44),
    'rr': (-36.0, -64.0, 86.0, -68.0, -0.46),
    'rf': (-32.0, -96.0, 80.0, -68.0, -0.46),
}


def _body_world_matrix(P: Pose) -> tuple[float, float, float, float, float, float]:
    br = P.get('body_root', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
    r = math.radians(br[0])
    c, s = math.cos(r), math.sin(r)
    return (c * br[3], -s * br[4], _BODY_S[0] + br[1], s * br[3], c * br[4], _BODY_S[1] + br[2])


def _solve_leg_ik_angles(P: Pose, key: str, dx_foot: float = 0.0, dy_foot: float = 0.0) -> tuple[float, float]:
    g = _LEGS[key]
    m00, m01, tx, m10, m11, ty = _body_world_matrix(P)
    hx = m00 * g['hip_in_body'][0] + m01 * g['hip_in_body'][1] + tx
    hy = m10 * g['hip_in_body'][0] + m11 * g['hip_in_body'][1] + ty
    target = (g['tip_rest'][0] + dx_foot, g['tip_rest'][1] + dy_foot)
    body_r = P.get('body_root', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))[0]
    return solve_2bone(
        (hx, hy),
        target,
        g['L1'],
        g['L2'],
        g['a10'],
        g['a20'],
        g['bend'],
        body_r,
    )


def _apply_leg_ik(P: Pose, key: str, dx_foot: float = 0.0, dy_foot: float = 0.0) -> None:
    dr1, dr2 = _solve_leg_ik_angles(P, key, dx_foot, dy_foot)
    P.add(f'leg_{key}_u', r=dr1)
    P.add(f'leg_{key}_tip', r=dr2)


def _ground_all_legs(P: Pose, offsets: dict[str, tuple[float, float]] | None = None) -> None:
    offsets = offsets or {}
    for k in ('fl', 'ml', 'mr', 'rr', 'rf'):
        ox, oy = offsets.get(k, (0.0, 0.0))
        _apply_leg_ik(P, k, ox, oy)


def _blend_tuck_to_ik_leg(P: Pose, key: str, u_out: float, dx_foot: float = 0.0, dy_foot: float = 0.0) -> None:
    """C2-continuous blend from fully tucked inside shell (`u_out=0`) to exact 2-bone IK planted (`u_out=1`) — ZERO pop!"""
    u = clamp(u_out)
    k = 1.0 - u
    dr1_ik, dr2_ik = _solve_leg_ik_angles(P, key, dx_foot, dy_foot)
    ru, dx, dy, rtip, ds = _TUCK_LEG_CFG[key]
    P.add(f'leg_{key}_u', r=lerp(ru, dr1_ik, u), x=dx * k, y=dy * k, s=ds * k)
    P.add(f'leg_{key}_tip', r=lerp(rtip, dr2_ik, u))


def _set_limb_alpha(f: Frame, limb_alpha: float) -> None:
    srgba = f.extra.setdefault('slot_rgba', {})
    a = clamp(limb_alpha)
    for s in LIMB_SLOTS:
        srgba[s] = (1.0, 1.0, 1.0, a)


def _tuck_single_claw(P: Pose, side: str, k: float) -> None:
    if k <= 1e-4:
        return
    if side == 'l':
        P.add('claw_l_arm', r=-12.0 * k, x=155.0 * k, y=28.0 * k, s=-0.42 * k)
        P.add('claw_l_upper', r=-22.0 * k)
        P.add('claw_l_jaw', r=-18.0 * k)
    else:
        P.add('claw_r_arm', r=-24.0 * k, x=108.0 * k, y=82.0 * k, s=-0.42 * k)
        P.add('claw_r_upper', r=-20.0 * k)
        P.add('claw_r_jaw', r=18.0 * k)


def _tuck_limbs_pose(P: Pose, k: float) -> None:
    if k <= 1e-4:
        return
    _tuck_single_claw(P, 'l', k)
    _tuck_single_claw(P, 'r', k)
    for key in ('fl', 'ml', 'mr', 'rr', 'rf'):
        ru, dx, dy, rtip, ds = _TUCK_LEG_CFG[key]
        P.add(f'leg_{key}_u', r=ru * k, x=dx * k, y=dy * k, s=ds * k)
        P.add(f'leg_{key}_tip', r=rtip * k)


def _set_amber_glow(f: Frame, alpha: float) -> None:
    f.extra.setdefault('slot_rgba', {})['shell_amber_glow'] = (1.0, 0.94, 0.72, clamp(alpha))


def _set_siphon_mist(f: Frame, alpha: float) -> None:
    f.extra.setdefault('slot_rgba', {})['siphon_mist'] = (0.92, 1.0, 0.98, clamp(alpha))


def _set_claw_smear(f: Frame, alpha: float, r: float = 0.0, x: float = 0.0, y: float = 0.0, sx: float = 0.0, sy: float = 0.0) -> None:
    f.extra.setdefault('slot_rgba', {})['claw_smear'] = (1.0, 0.96, 0.88, clamp(alpha))
    f.P.add('claw_smear', r=r, x=x, y=y, sx=sx, sy=sy)


# ================================================================== 1. sleep_loop (3.00s, loop=True)
def anim_sleep_loop(t: float) -> Frame:
    """Organic asymmetric dormant breathing: slow heavy inhale (60%), relaxed sighing settle onto y=0, ZERO limbs."""
    f = Frame()
    f.extra['spring_mix'] = 0.0
    b = breath(t, 3.00, 1, peak=0.60)
    b_lag = breath((t - 0.18) % 3.00, 3.00, 1, peak=0.60)
    sw = wave(t, 3.00, 1)

    f.P.add('body_root', x=1.4 * sw, y=-156.0 + 4.4 * b, r=0.45 * sw)
    f.P.add('shell_root', r=9.0 - 1.5 * b_lag, sx=0.017 * b, sy=-0.012 * b)
    f.P.add('ground_shadow', x=14.0, sx=-0.06 + 0.026 * b, sy=0.08)

    _tuck_limbs_pose(f.P, 1.0)
    _set_limb_alpha(f, 0.0)
    _set_amber_glow(f, 0.0)
    return f


# ================================================================== 2. hurt_sleeping (0.52s, loop=False)
_HS_X = C((0.00, 0.0, 'go3'), (0.07, 22.0, 'hit'), (0.18, 12.0), (0.34, -3.0), (0.52, 0.0, 'stop'))
_HS_Y = C((0.00, -156.0, 'go3'), (0.08, -140.0), (0.20, -156.0, 'hit'), (0.28, -151.0), (0.38, -156.0, 'hit'), (0.52, -156.0, 'stop'))
_HS_R = C((0.00, 9.0, 'go3'), (0.08, -3.5, 'hit'), (0.22, 13.0), (0.36, 7.5), (0.52, 9.0, 'stop'))


def anim_hurt_sleeping(t: float) -> Frame:
    f = Frame()
    f.extra['spring_mix'] = 0.0
    shk = shake(t, 0.00, 0.28, amp=8.5, freq=26.0)
    sq = -0.048 * bell(t, 0.00, 0.05, 0.14) + 0.028 * bell(t, 0.18, 0.23, 0.34)
    by = _HS_Y(t)
    bx = _HS_X(t)
    f.P.add('body_root', x=bx + shk * 0.50, y=by)
    f.P.add('shell_root', r=_HS_R(t), sx=-sq * 0.72, sy=sq)
    hop_n = clamp((by + 156.0) / 16.0)
    f.P.add('ground_shadow', x=14.0 + bx * 0.65, sx=-0.06 - 0.05 * hop_n, sy=0.08)

    _tuck_limbs_pose(f.P, 1.0)
    _set_limb_alpha(f, 0.0)
    _set_amber_glow(f, 0.0)
    return f


# ================================================================== 3. wake_up (1.45s, loop=False)
# True ground-leverage crab stand-up: ZERO balloon levitation!
# 0.00..0.28: heavy shell double-shudder on y=0
# 0.24..0.56: front legs plant FIRST and lever the front rim up (`y: -156 -> -46`, `r: +9 -> -12`)
# 0.44..0.78: rear legs unfold & hoist the rear brood-lobes into a proud threat rear-up (`y: +22`)
# 0.80..0.92: whip-fast heavy front-leg STOMP onto y=0 (`hit3` @ 0.88s) + twin pincer CLACK + spring settle!
_WU_Y = C(
    (0.00, -156.0, 'stop'),
    (0.10, -152.0),
    (0.18, -156.0, 'hit'),
    (0.28, -142.0, 'go'),
    (0.48, -46.0),
    (0.68, 22.0, 'stop'),
    (0.76, 26.0, 'go3'),
    (0.88, -24.0, 'hit3'),
    (1.06, 7.0),
    (1.24, -2.5),
    (1.45, 0.0, 'stop'),
)
_WU_X = C(
    (0.00, 0.0, 'stop'),
    (0.32, 6.0),
    (0.66, 14.0),
    (0.88, -16.0, 'hit'),
    (1.16, 4.0),
    (1.45, 0.0, 'stop'),
)
_WU_BODY_R = C(
    (0.00, 0.0, 'stop'),
    (0.30, -2.0),
    (0.56, -7.5),
    (0.76, -9.5, 'go3'),
    (0.88, 5.5, 'hit3'),
    (1.10, -1.5),
    (1.45, 0.0, 'stop'),
)
_WU_SHELL_R = C(
    (0.00, 9.0, 'stop'),
    (0.09, 3.0),
    (0.17, 10.5),
    (0.28, 1.5, 'go'),
    (0.50, -11.0),
    (0.74, -8.5),
    (0.90, 4.5, 'hit'),
    (1.14, -1.5),
    (1.45, 0.0, 'stop'),
)
_WU_FL_LIFT = C((0.00, 0.0, 'stop'), (0.56, 0.0, 'go'), (0.74, 24.0, 'stop'), (0.88, 0.0, 'hit3'), (1.45, 0.0, 'stop'))
_WU_ML_LIFT = C((0.00, 0.0, 'stop'), (0.60, 0.0, 'go'), (0.76, 14.0, 'stop'), (0.88, 0.0, 'hit3'), (1.45, 0.0, 'stop'))
_WU_CL_ARM_R = C((0.00, 0.0, 'stop'), (0.50, 0.0, 'go'), (0.74, -30.0, 'stop'), (0.86, 12.0, 'hit3'), (1.08, -4.0), (1.45, 0.0, 'stop'))
_WU_CL_JAW_R = C((0.00, 0.0, 'stop'), (0.50, 0.0, 'go'), (0.74, 42.0, 'stop'), (0.86, -18.0, 'hit3'), (1.06, 5.0), (1.45, 0.0, 'stop'))
_WU_CR_ARM_R = C((0.00, 0.0, 'stop'), (0.54, 0.0, 'go'), (0.76, -18.0, 'stop'), (0.88, 10.0, 'hit3'), (1.10, -3.0), (1.45, 0.0, 'stop'))
_WU_CR_JAW_R = C((0.00, 0.0, 'stop'), (0.54, 0.0, 'go'), (0.76, -38.0, 'stop'), (0.88, 16.0, 'hit3'), (1.08, -4.0), (1.45, 0.0, 'stop'))


def anim_wake_up(t: float) -> Frame:
    f = Frame()
    # Turn 240Hz spring follow-through on smoothly once limbs emerge!
    f.extra['spring_mix'] = smoother(seg(t, 0.34, 0.62))
    trem = shake(t, 0.02, 0.28, amp=8.5, freq=24.0) * (1.0 - smoother(seg(t, 0.22, 0.34)))

    by = _WU_Y(t)
    bx = _WU_X(t) + trem
    f.P.add('body_root', x=bx, y=by, r=_WU_BODY_R(t))
    # Subtle heavy stomp carapace squash on landing @ 0.88s!
    stomp_sq = 0.028 * bell(t, 0.84, 0.90, 1.06)
    f.P.add('shell_root', r=_WU_SHELL_R(t) + trem * 0.35, sx=stomp_sq, sy=-stomp_sq * 0.78)

    # Crisp reveal while limbs are STILL hidden inside the lifted cavity -> ZERO translucent ghost legs!
    _set_limb_alpha(f, smooth(seg(t, 0.20, 0.28)))

    # C2-continuous ground-leverage leg emergence wave: front legs plant FIRST, rear legs hoist second!
    fl_lift = _WU_FL_LIFT(t)
    ml_lift = _WU_ML_LIFT(t)
    _blend_tuck_to_ik_leg(f.P, 'fl', smoother(seg(t, 0.24, 0.46)), -6.0 * (fl_lift / 24.0), fl_lift)
    _blend_tuck_to_ik_leg(f.P, 'ml', smoother(seg(t, 0.28, 0.50)), 0.0, ml_lift)
    _blend_tuck_to_ik_leg(f.P, 'mr', smoother(seg(t, 0.32, 0.54)), 0.0, 0.0)
    _blend_tuck_to_ik_leg(f.P, 'rr', smoother(seg(t, 0.40, 0.64)), 0.0, 0.0)
    _blend_tuck_to_ik_leg(f.P, 'rf', smoother(seg(t, 0.46, 0.70)), 0.0, 0.0)

    # Staggered 1-2 claw emergence out of black hollow -> wide threat display -> synchronized stomp CLACK!
    _tuck_single_claw(f.P, 'l', 1.0 - ease_out(seg(t, 0.28, 0.58)))
    _tuck_single_claw(f.P, 'r', 1.0 - ease_out(seg(t, 0.34, 0.64)))

    cl_arm = _WU_CL_ARM_R(t)
    cr_arm = _WU_CR_ARM_R(t)
    f.P.add('claw_l_arm', r=cl_arm, x=-22.0 * bell(t, 0.54, 0.74, 0.92), y=18.0 * bell(t, 0.54, 0.74, 0.90))
    f.P.add('claw_l_upper', r=cl_arm * 0.45)
    f.P.add('claw_l_jaw', r=_WU_CL_JAW_R(t))

    f.P.add('claw_r_arm', r=cr_arm, x=-18.0 * bell(t, 0.58, 0.76, 0.94), y=-8.0 * bell(t, 0.58, 0.76, 0.92))
    f.P.add('claw_r_upper', r=cr_arm * 0.40)
    f.P.add('claw_r_jaw', r=_WU_CR_JAW_R(t))

    sh_u = smoother(seg(t, 0.26, 0.74))
    f.P.add('ground_shadow', x=lerp(14.0, 0.0, sh_u) + bx * 0.5, sx=lerp(-0.06, 0.0, sh_u) + 0.04 * bell(t, 0.84, 0.90, 1.06), sy=lerp(0.08, 0.0, sh_u))
    _set_amber_glow(f, 0.0)
    return f


# ================================================================== 4. idle_loop (3.00s, loop=True)
def anim_idle_loop(t: float) -> Frame:
    """Organic crab breath (slow inhale 58%, brisk exhale 42%), 0-slide IK, alternating tarsus fidgets & pincer clicks."""
    f = Frame()
    f.extra['spring_mix'] = 0.75
    P_DUR = 3.00
    u = (t % P_DUR) / P_DUR
    b = breath(t, P_DUR, 2, peak=0.58)
    b_slow = breath(t, P_DUR, 1, peak=0.56)
    sway = wave(t, P_DUR, 1)
    lag = wave((t - 0.24) % P_DUR, P_DUR, 1)

    # Organic gentle side-to-side crab weight shift + asymmetric breath rise
    bx = 10.5 * sway
    by = -3.5 + 11.5 * b
    f.P.add('body_root', x=bx, y=by, r=2.2 * sway)
    f.P.add('shell_root', r=-1.8 * lag + 1.4 * (b_slow - 0.5), y=2.4 * (b - 0.5), sx=0.011 * (b - 0.5), sy=-0.010 * (b - 0.5))

    # Crisp organic crab-foot repositioning taps (fl @ u=0.40, rf @ u=0.84) while other 4 legs stay 100% locked!
    fl_t = pulse_bell(u, 0.40, 0.07)
    rf_t = pulse_bell(u, 0.84, 0.07)
    _ground_all_legs(f.P, {
        'fl': (-6.0 * fl_t, 12.0 * fl_t),
        'ml': (0.0, 0.0),
        'mr': (0.0, 0.0),
        'rr': (0.0, 0.0),
        'rf': (6.0 * rf_t, 11.0 * rf_t),
    })

    # Asymmetric out-of-phase pincer double-click (claw_l) & slow menacing threat pinch (claw_r)
    cl_c1 = pulse_bell(u, 0.18, 0.045)
    cl_c2 = pulse_bell(u, 0.27, 0.045)
    cr_c = pulse_bell(u, 0.65, 0.065)
    f.P.add('claw_l_arm', r=-5.5 * sway + 4.5 * (b - 0.5) - 7.0 * (cl_c1 + 0.8 * cl_c2), x=-5.0 * cl_c1, y=5.0 * cl_c1)
    f.P.add('claw_l_upper', r=-3.5 * lag - 4.0 * cl_c1)
    f.P.add('claw_l_jaw', r=20.0 * cl_c1 + 16.0 * cl_c2 - 9.0 * pulse_bell(u, 0.32, 0.04) + 3.0 * (b - 0.5))

    f.P.add('claw_r_arm', r=5.0 * sway - 4.0 * (b - 0.5) - 6.0 * cr_c, x=-5.0 * cr_c, y=-4.0 * cr_c)
    f.P.add('claw_r_upper', r=3.0 * lag - 3.5 * cr_c)
    f.P.add('claw_r_jaw', r=-19.0 * cr_c + 8.0 * pulse_bell(u, 0.72, 0.045) - 2.5 * (b - 0.5))

    f.P.add('ground_shadow', x=bx * 0.70, sx=-0.018 * (b - 0.5))
    _set_limb_alpha(f, 1.0)
    _set_amber_glow(f, 0.0)
    return f


# ================================================================== 5. molting_idle_loop (1.60s, loop=True)
# Wide splayed stance so ALL 5 legs stay well inside unlocked IK envelope with ZERO clamping & ZERO sub-floor!
_MOLT_STANCE = {
    'fl': (-28.0, 0.0),
    'ml': (-14.0, 0.0),
    'mr': (10.0, 0.0),
    'rr': (22.0, 0.0),
    'rf': (28.0, 0.0),
}


def anim_molting_idle_loop(t: float) -> Frame:
    """T3 SHELL_RETREAT active telegraph: pressurized molt swell + tight orange claw barricade + glowing amber sutures!"""
    f = Frame()
    f.extra['spring_mix'] = 0.45
    u = (t % 1.60) / 1.60
    # Asymmetric swelling charge: slow pressurizing build (64%), quick vent settle (36%)!
    pulse = breath(t, 1.60, 1, peak=0.64)
    press = max(0.0, pulse - 0.52) / 0.48
    trem = 3.0 * math.sin(TAU * 8.0 * u) * (0.15 + 0.85 * press * press)

    f.P.add('body_root', x=trem, y=-58.0 + 10.5 * pulse, r=2.4 + 2.2 * (pulse - 0.5))
    f.P.add('shell_root', r=5.0 - 2.8 * pulse, sx=0.030 * pulse, sy=-0.018 * pulse)

    _ground_all_legs(f.P, _MOLT_STANCE)

    # Claws flex tightly across the pitch-black cavity in rhythm with the pressurized molten pulse!
    f.P.add('claw_l_arm', r=-6.0 - 5.5 * pulse, x=54.0 + 8.0 * pulse, y=16.0 + 4.0 * pulse)
    f.P.add('claw_l_upper', r=-14.0 - 4.0 * pulse)
    f.P.add('claw_l_jaw', r=-14.0 + 9.0 * pulse)

    f.P.add('claw_r_arm', r=-18.0 + 5.5 * pulse, x=32.0 + 8.0 * pulse, y=24.0 + 4.0 * pulse)
    f.P.add('claw_r_upper', r=-12.0 + 4.0 * pulse)
    f.P.add('claw_r_jaw', r=14.0 - 9.0 * pulse)

    f.P.add('ground_shadow', sx=0.08 + 0.03 * pulse, sy=0.06)
    _set_limb_alpha(f, 1.0)
    _set_amber_glow(f, 0.36 + 0.64 * pulse)
    return f


# ================================================================== 6. shell_tuck (1.08s, loop=False)
_ST_Y = C(
    (0.00, 0.0, 'stop'),
    (0.16, 28.0, 'go'),
    (0.28, 30.0, 'go3'),
    (0.46, -74.0, 'hit3'),
    (0.62, -48.0),
    (0.80, -61.0),
    (1.08, -58.0, 'stop'),
)
_ST_R = C((0.00, 0.0, 'stop'), (0.20, -7.5), (0.46, 5.5, 'hit3'), (0.68, 0.8), (1.08, 1.3, 'stop'))
_ST_SR = C((0.00, 0.0, 'stop'), (0.22, -5.0), (0.48, 9.5, 'hit'), (0.72, 3.8), (1.08, 5.0, 'stop'))
_ST_HOP_FL = C((0.00, 0.0, 'stop'), (0.18, 22.0), (0.38, 0.0, 'hit3'), (1.08, 0.0, 'stop'))
_ST_HOP_RR = C((0.00, 0.0, 'stop'), (0.20, 18.0), (0.40, 0.0, 'hit3'), (1.08, 0.0, 'stop'))


def anim_shell_tuck(t: float) -> Frame:
    f = Frame()
    f.extra['spring_mix'] = 0.85
    drop = smoother(seg(t, 0.24, 0.50))
    trem = shake(t, 0.45, 0.90, amp=7.0, freq=26.0)
    slam_sq = 0.044 * bell(t, 0.42, 0.48, 0.68)

    f.P.add('body_root', x=trem * 0.45, y=_ST_Y(t), r=_ST_R(t))
    f.P.add('shell_root', r=_ST_SR(t), sx=slam_sq, sy=-slam_sq * 0.72)

    splay = smoother(seg(t, 0.14, 0.44))
    fl_h = _ST_HOP_FL(t)
    rr_h = _ST_HOP_RR(t)
    _ground_all_legs(f.P, {
        'fl': (-28.0 * splay, fl_h),
        'ml': (-14.0 * splay, fl_h * 0.65),
        'mr': (10.0 * splay, rr_h * 0.55),
        'rr': (22.0 * splay, rr_h),
        'rf': (28.0 * splay, rr_h * 0.75),
    })

    # Claws flare briefly on startled hop, then slam tightly across the hollow mouth!
    flare = bell(t, 0.02, 0.18, 0.34)
    f.P.add('claw_l_arm', r=-18.0 * flare - 6.0 * drop, x=-14.0 * flare + 54.0 * drop, y=14.0 * flare + 16.0 * drop)
    f.P.add('claw_l_upper', r=-10.0 * flare - 14.0 * drop)
    f.P.add('claw_l_jaw', r=24.0 * flare - 14.0 * drop)

    f.P.add('claw_r_arm', r=-12.0 * flare - 18.0 * drop, x=-10.0 * flare + 32.0 * drop, y=24.0 * drop)
    f.P.add('claw_r_upper', r=-12.0 * drop)
    f.P.add('claw_r_jaw', r=-20.0 * flare + 14.0 * drop)

    f.P.add('ground_shadow', sx=0.08 * drop + 0.03 * slam_sq / 0.044, sy=0.06 * drop)
    _set_limb_alpha(f, 1.0)

    ignite = 1.00 * bell(t, 0.44, 0.56, 0.94)
    base_glow = 0.36 * smooth(seg(t, 0.52, 0.90))
    _set_amber_glow(f, max(ignite, base_glow))
    return f


# ================================================================== 7. attack_siphon (1.28s, hit @ 0.44s)
# T1 DROWSY_PINCH (8/9 dmg + -1 temp Str/Dex):
# Dramatic VERTICAL BEAR-TRAP CLAMP ARC (claw_l sweeps HIGH UP, claw_r sweeps LOW DOWN) ->
# explosive 5-frame clamp @ 0.44s + 2-frame hitstop -> rhythmic inhaling shell swell drawing teal/violet mist!
_SIPH_BX = C(
    (0.00, 0.0, 'stop'),
    (0.24, 48.0, 'stop'),
    (0.32, 50.0, 'go3'),
    (0.44, -92.0, 'hit3'),
    (0.50, -96.0, 'stop'),
    (0.76, 26.0),
    (1.06, 10.0),
    (1.28, 0.0, 'stop'),
)
_SIPH_BY = C(
    (0.00, 0.0, 'stop'),
    (0.26, -24.0, 'stop'),
    (0.34, -18.0, 'go3'),
    (0.44, 24.0, 'hit3'),
    (0.50, 22.0, 'stop'),
    (0.76, -14.0),
    (1.08, -4.0),
    (1.28, 0.0, 'stop'),
)
_SIPH_BR = C(
    (0.00, 0.0, 'stop'),
    (0.26, -11.0, 'stop'),
    (0.34, -9.0, 'go3'),
    (0.44, 13.0, 'hit3'),
    (0.50, 12.0, 'stop'),
    (0.78, -8.5),
    (1.28, 0.0, 'stop'),
)
# Bear-trap vertical opposing claw arcs: claw_l sweeps HIGH (-34 deg, y+26) -> slams DOWN-FORWARD to center!
_SIPH_CL_R = C((0.00, 0.0, 'stop'), (0.26, -32.0, 'stop'), (0.34, -34.0, 'go3'), (0.44, 8.0, 'hit3'), (0.52, 6.0, 'stop'), (0.80, -8.0), (1.28, 0.0, 'stop'))
_SIPH_CL_Y = C((0.00, 0.0, 'stop'), (0.28, 26.0, 'stop'), (0.44, -10.0, 'hit3'), (0.54, -8.0, 'stop'), (0.82, 6.0), (1.28, 0.0, 'stop'))
_SIPH_CL_X = C((0.00, 0.0, 'stop'), (0.28, 20.0, 'stop'), (0.44, -54.0, 'hit3'), (0.54, -50.0, 'stop'), (0.84, -16.0), (1.28, 0.0, 'stop'))
_SIPH_CL_J = C((0.00, 0.0, 'stop'), (0.26, 42.0, 'stop'), (0.35, 44.0, 'go3'), (0.44, -22.0, 'hit3'), (0.54, -20.0, 'stop'), (0.80, 16.0), (1.28, 0.0, 'stop'))

# claw_r sweeps LOW (+30 deg, y-26) -> slams UP-FORWARD into claw_l @ 0.44s!
_SIPH_CR_R = C((0.00, 0.0, 'stop'), (0.26, 28.0, 'stop'), (0.34, 30.0, 'go3'), (0.44, -24.0, 'hit3'), (0.52, -22.0, 'stop'), (0.80, -8.0), (1.28, 0.0, 'stop'))
_SIPH_CR_Y = C((0.00, 0.0, 'stop'), (0.28, -24.0, 'stop'), (0.44, 28.0, 'hit3'), (0.54, 24.0, 'stop'), (0.82, 6.0), (1.28, 0.0, 'stop'))
_SIPH_CR_X = C((0.00, 0.0, 'stop'), (0.28, 18.0, 'stop'), (0.44, -48.0, 'hit3'), (0.54, -44.0, 'stop'), (0.84, -12.0), (1.28, 0.0, 'stop'))
_SIPH_CR_J = C((0.00, 0.0, 'stop'), (0.26, -38.0, 'stop'), (0.35, -40.0, 'go3'), (0.44, 22.0, 'hit3'), (0.54, 20.0, 'stop'), (0.80, -14.0), (1.28, 0.0, 'stop'))


def anim_attack_siphon(t: float) -> Frame:
    f = Frame()
    f.extra['spring_mix'] = 0.90
    siphon_pull = bell(t, 0.48, 0.78, 1.16)
    hit_vib = shake(t, 0.43, 0.56, amp=5.5, freq=30.0)
    inhale_vib = 2.6 * math.sin(TAU * 10.0 * seg(t, 0.50, 1.08)) * siphon_pull

    bx = _SIPH_BX(t) + hit_vib * 0.4 + inhale_vib
    by = _SIPH_BY(t)
    f.P.add('body_root', x=bx, y=by, r=_SIPH_BR(t))
    f.P.add(
        'shell_root',
        r=-5.0 * bell(t, 0.00, 0.28, 0.40) + 6.0 * bell(t, 0.36, 0.46, 0.64) - 5.0 * siphon_pull,
        sx=0.028 * siphon_pull,
        sy=0.016 * siphon_pull,
    )

    step_x = -46.0 * bell(t, 0.28, 0.48, 0.96)
    fl_lift = 34.0 * bell(t, 0.28, 0.37, 0.45) + 16.0 * bell(t, 0.76, 0.88, 1.02)
    mr_lift = 24.0 * bell(t, 0.32, 0.41, 0.52)
    # Rear legs take a tiny balancing slide step so NO leg ever approaches IK stretch limit!
    rr_step = -26.0 * bell(t, 0.32, 0.50, 0.92)
    rf_step = -22.0 * bell(t, 0.36, 0.54, 0.94)
    _ground_all_legs(f.P, {
        'fl': (step_x, fl_lift),
        'ml': (step_x * 0.72, fl_lift * 0.45),
        'mr': (step_x * 0.62, mr_lift),
        'rr': (rr_step, 14.0 * bell(t, 0.34, 0.42, 0.52)),
        'rf': (rf_step, 12.0 * bell(t, 0.36, 0.45, 0.56)),
    })

    cl_r = _SIPH_CL_R(t)
    cr_r = _SIPH_CR_R(t)
    f.P.add('claw_l_arm', r=cl_r, x=_SIPH_CL_X(t), y=_SIPH_CL_Y(t))
    f.P.add('claw_l_upper', r=cl_r * 0.32)
    f.P.add('claw_l_jaw', r=_SIPH_CL_J(t))

    f.P.add('claw_r_arm', r=cr_r, x=_SIPH_CR_X(t), y=_SIPH_CR_Y(t))
    f.P.add('claw_r_upper', r=cr_r * 0.30)
    f.P.add('claw_r_jaw', r=_SIPH_CR_J(t))

    sm_a = bell(t, 0.39, 0.44, 0.54)
    _set_claw_smear(f, sm_a * 0.95, r=-18.0 + 42.0 * seg(t, 0.39, 0.54), x=-72.0, y=16.0, sx=0.18, sy=0.16)

    mist_a = bell(t, 0.40, 0.64, 1.14)
    mist_spin = 210.0 * seg(t, 0.40, 1.14)
    mist_pull_x = lerp(-165.0, 26.0, ease_out(seg(t, 0.40, 1.06)))
    mist_sc = lerp(0.42, -0.50, smooth(seg(t, 0.46, 1.12)))
    _set_siphon_mist(f, mist_a * 0.96)
    f.P.add('siphon_mist', r=mist_spin, x=mist_pull_x, y=14.0 * math.sin(TAU * seg(t, 0.40, 1.14)), s=mist_sc)

    f.P.add('ground_shadow', x=bx * 0.72, sx=0.06 * bell(t, 0.34, 0.46, 0.64))
    _set_limb_alpha(f, 1.0)
    _set_amber_glow(f, 0.0)
    return f


# ================================================================== 8. attack_snip (0.98s, hit @ 0.34s)
# T2 TIMID_SNIP (5/6 pure dmg):
# Nervous crouch-twitch -> snappy curved upper-hook crab pounce @ 0.34s -> 2-step skittish alternating crab scuttle back!
_SNIP_BX = C(
    (0.00, 0.0, 'stop'),
    (0.16, 22.0, 'stop'),
    (0.22, 24.0, 'go3'),
    (0.34, -76.0, 'hit3'),
    (0.40, -78.0, 'stop'),
    (0.66, 36.0, 'hit'),
    (0.84, 14.0),
    (0.98, 0.0, 'stop'),
)
_SNIP_BY = C(
    (0.00, 0.0, 'stop'),
    (0.18, -20.0, 'stop'),
    (0.28, 22.0),
    (0.34, 6.0, 'hit3'),
    (0.42, 4.0, 'stop'),
    (0.62, -16.0),
    (0.80, 6.0),
    (0.98, 0.0, 'stop'),
)
_SNIP_BR = C((0.00, 0.0, 'stop'), (0.18, -6.5, 'stop'), (0.34, 11.0, 'hit3'), (0.42, 9.0, 'stop'), (0.68, -7.5), (0.98, 0.0, 'stop'))
# Curved upper-hook arc on claw_l: lifts cleanly inside hollow (+26px, -32 deg) then whips down-left onto hit @ 0.34s!
_SNIP_CL_R = C((0.00, 0.0, 'stop'), (0.18, -30.0, 'stop'), (0.24, -32.0, 'go3'), (0.34, 8.0, 'hit3'), (0.42, 6.0, 'stop'), (0.68, 18.0), (0.98, 0.0, 'stop'))
_SNIP_CL_Y = C((0.00, 0.0, 'stop'), (0.20, 26.0, 'stop'), (0.34, -10.0, 'hit3'), (0.44, -6.0, 'stop'), (0.70, 10.0), (0.98, 0.0, 'stop'))
_SNIP_CL_X = C((0.00, 0.0, 'stop'), (0.20, 16.0, 'stop'), (0.34, -58.0, 'hit3'), (0.44, -50.0, 'stop'), (0.70, 26.0), (0.98, 0.0, 'stop'))
_SNIP_CL_J = C((0.00, 0.0, 'stop'), (0.18, 40.0, 'stop'), (0.24, 42.0, 'go3'), (0.34, -24.0, 'hit3'), (0.44, -18.0, 'stop'), (0.70, 6.0), (0.98, 0.0, 'stop'))


def anim_attack_snip(t: float) -> Frame:
    f = Frame()
    f.extra['spring_mix'] = 0.90
    bx = _SNIP_BX(t)
    f.P.add('body_root', x=bx, y=_SNIP_BY(t), r=_SNIP_BR(t))
    f.P.add('shell_root', r=-4.0 * bell(t, 0.00, 0.18, 0.28) + 6.0 * bell(t, 0.26, 0.35, 0.48) - 5.0 * bell(t, 0.52, 0.68, 0.94))

    # Snappy forward pounce step -> 2-beat alternating skittish crab scuttle retreat!
    dart_step = -44.0 * bell(t, 0.22, 0.36, 0.56) + 20.0 * bell(t, 0.54, 0.70, 0.96)
    fl_lift = 32.0 * bell(t, 0.20, 0.28, 0.36) + 22.0 * bell(t, 0.46, 0.56, 0.66)
    ml_lift = 24.0 * bell(t, 0.24, 0.31, 0.38) + 20.0 * bell(t, 0.56, 0.66, 0.76)
    mr_lift = 18.0 * bell(t, 0.26, 0.34, 0.42) + 18.0 * bell(t, 0.50, 0.60, 0.70)
    rr_lift = 14.0 * bell(t, 0.58, 0.68, 0.78)
    _ground_all_legs(f.P, {
        'fl': (dart_step, fl_lift),
        'ml': (dart_step * 0.74, ml_lift),
        'mr': (dart_step * 0.55, mr_lift),
        'rr': (-16.0 * bell(t, 0.24, 0.38, 0.58) + 12.0 * bell(t, 0.58, 0.72, 0.94), rr_lift),
        'rf': (-14.0 * bell(t, 0.26, 0.40, 0.58), 10.0 * bell(t, 0.64, 0.74, 0.84)),
    })

    cl_r = _SNIP_CL_R(t)
    f.P.add('claw_l_arm', r=cl_r, x=_SNIP_CL_X(t), y=_SNIP_CL_Y(t))
    f.P.add('claw_l_upper', r=cl_r * 0.35)
    f.P.add('claw_l_jaw', r=_SNIP_CL_J(t))

    # Lower guard claw stays tightly tucked defensively in front of the hollow opening!
    ret = bell(t, 0.44, 0.68, 0.96)
    guard = bell(t, 0.14, 0.34, 0.60)
    f.P.add('claw_r_arm', r=-14.0 * guard - 18.0 * ret, x=18.0 * guard + 26.0 * ret, y=14.0 * guard + 10.0 * ret)
    f.P.add('claw_r_jaw', r=10.0 * ret)

    sm_a = bell(t, 0.29, 0.34, 0.44)
    _set_claw_smear(f, sm_a * 0.88, r=-16.0 + 44.0 * seg(t, 0.29, 0.44), x=-68.0, y=16.0, sx=-0.02, sy=-0.02)

    f.P.add('ground_shadow', x=bx * 0.72)
    _set_limb_alpha(f, 1.0)
    _set_amber_glow(f, 0.0)
    return f


# ================================================================== 9. attack_double (1.36s, hit @ 0.36s, 0.68s)
# T4 FRANTIC_CLAW (4x2 / 5x2):
# Huge high-to-low `claw_l` overhead slam @ 0.36s -> crouched twisting counter-coil ->
# sweeping low-to-high `claw_r` uppercut cross-slash @ 0.68s (135px vertical arc!) -> breathless recovery!
_DBL_BX = C(
    (0.00, 0.0, 'stop'),
    (0.20, 38.0, 'stop'),
    (0.26, 40.0, 'go3'),
    (0.36, -78.0, 'hit3'),
    (0.42, -80.0, 'stop'),
    (0.54, 18.0, 'go3'),
    (0.68, -94.0, 'hit3'),
    (0.75, -96.0, 'stop'),
    (1.06, 28.0),
    (1.36, 0.0, 'stop'),
)
_DBL_BY = C(
    (0.00, 0.0, 'stop'),
    (0.20, 14.0, 'stop'),
    (0.36, -6.0, 'hit3'),
    (0.54, -20.0, 'go3'),
    (0.68, 14.0, 'hit3'),
    (0.76, 12.0, 'stop'),
    (1.04, -10.0),
    (1.36, 0.0, 'stop'),
)
_DBL_BR = C(
    (0.00, 0.0, 'stop'),
    (0.20, -8.5, 'stop'),
    (0.36, 9.5, 'hit3'),
    (0.54, 6.5, 'go3'),
    (0.68, -5.5, 'hit3'),
    (0.78, -4.5, 'stop'),
    (1.08, 3.0),
    (1.36, 0.0, 'stop'),
)
# Hit 1: clean high-to-low overhead claw_l chop (inside-hollow root, ZERO floor poke!)
_DBL_CL_R = C((0.00, 0.0, 'stop'), (0.20, -36.0, 'stop'), (0.26, -38.0, 'go3'), (0.36, 12.0, 'hit3'), (0.44, 10.0, 'stop'), (0.68, 14.0), (1.02, -6.0), (1.36, 0.0, 'stop'))
_DBL_CL_Y = C((0.00, 0.0, 'stop'), (0.22, 28.0, 'stop'), (0.36, -10.0, 'hit3'), (0.46, -8.0, 'stop'), (0.70, 10.0), (1.36, 0.0, 'stop'))
_DBL_CL_X = C((0.00, 0.0, 'stop'), (0.22, 16.0, 'stop'), (0.36, -56.0, 'hit3'), (0.46, -50.0, 'stop'), (0.70, 30.0), (1.36, 0.0, 'stop'))
_DBL_CL_J = C((0.00, 0.0, 'stop'), (0.22, 42.0, 'stop'), (0.36, -24.0, 'hit3'), (0.56, 14.0), (1.36, 0.0, 'stop'))

# Hit 2: low crouch counter-coil (+30 deg, y-22 @ 0.54s) -> sweeping UP-LEFT uppercut (-34 deg, y+36 @ 0.68s!)
_DBL_CR_R = C((0.00, 0.0, 'stop'), (0.36, 14.0), (0.54, 30.0, 'go3'), (0.68, -34.0, 'hit3'), (0.76, -30.0, 'stop'), (1.06, 6.0), (1.36, 0.0, 'stop'))
_DBL_CR_Y = C((0.00, 0.0, 'stop'), (0.36, -10.0), (0.54, -22.0, 'go3'), (0.68, 36.0, 'hit3'), (0.76, 32.0, 'stop'), (1.08, -6.0), (1.36, 0.0, 'stop'))
_DBL_CR_X = C((0.00, 0.0, 'stop'), (0.36, 20.0), (0.54, 22.0, 'go3'), (0.68, -58.0, 'hit3'), (0.76, -54.0, 'stop'), (1.08, 14.0), (1.36, 0.0, 'stop'))
_DBL_CR_J = C((0.00, 0.0, 'stop'), (0.54, -38.0, 'go3'), (0.68, 22.0, 'hit3'), (0.78, 16.0, 'stop'), (1.36, 0.0, 'stop'))


def anim_attack_double(t: float) -> Frame:
    f = Frame()
    f.extra['spring_mix'] = 0.92
    bx = _DBL_BX(t)
    f.P.add('body_root', x=bx, y=_DBL_BY(t), r=_DBL_BR(t))
    f.P.add('shell_root', r=-5.5 * bell(t, 0.00, 0.20, 0.30) + 7.0 * bell(t, 0.28, 0.37, 0.50) - 6.5 * bell(t, 0.56, 0.70, 0.92))

    # Coordinated crab footwork so rear legs shift forward cleanly during Hit 2 (ZERO IK stretch pop!)
    step_f = -44.0 * bell(t, 0.22, 0.42, 1.02)
    step_r = -32.0 * bell(t, 0.32, 0.64, 1.08)
    fl_lift = 30.0 * bell(t, 0.20, 0.29, 0.37) + 24.0 * bell(t, 0.56, 0.64, 0.74)
    mr_lift = 24.0 * bell(t, 0.48, 0.58, 0.68)
    rr_lift = 18.0 * bell(t, 0.34, 0.44, 0.54) + 14.0 * bell(t, 0.84, 0.96, 1.10)
    rf_lift = 16.0 * bell(t, 0.42, 0.52, 0.62) + 14.0 * bell(t, 0.90, 1.02, 1.16)
    _ground_all_legs(f.P, {
        'fl': (step_f, fl_lift),
        'ml': (step_f * 0.72, fl_lift * 0.45),
        'mr': (step_f * 0.58, mr_lift),
        'rr': (step_r, rr_lift),
        'rf': (step_r * 0.88, rf_lift),
    })

    cl_r = _DBL_CL_R(t)
    cr_r = _DBL_CR_R(t)
    f.P.add('claw_l_arm', r=cl_r, x=_DBL_CL_X(t), y=_DBL_CL_Y(t))
    f.P.add('claw_l_upper', r=cl_r * 0.30)
    f.P.add('claw_l_jaw', r=_DBL_CL_J(t))

    f.P.add('claw_r_arm', r=cr_r, x=_DBL_CR_X(t), y=_DBL_CR_Y(t))
    f.P.add('claw_r_upper', r=cr_r * 0.30)
    f.P.add('claw_r_jaw', r=_DBL_CR_J(t))

    sm1 = bell(t, 0.31, 0.36, 0.46)
    sm2 = bell(t, 0.63, 0.68, 0.80)
    if sm1 >= sm2:
        _set_claw_smear(f, sm1 * 0.94, r=-30.0 + 58.0 * seg(t, 0.31, 0.46), x=-68.0, y=28.0, sx=0.10, sy=0.10)
    else:
        _set_claw_smear(f, sm2 * 0.96, r=38.0 - 68.0 * seg(t, 0.63, 0.80), x=-74.0, y=14.0, sx=0.16, sy=-0.06)

    f.P.add('ground_shadow', x=bx * 0.72, sx=0.06 * max(sm1, sm2))
    _set_limb_alpha(f, 1.0)
    _set_amber_glow(f, 0.0)
    return f


# ================================================================== 10. hurt (0.50s, loop=False)
_HURT_BX = C((0.00, 0.0, 'go3'), (0.08, 42.0, 'hit'), (0.20, 26.0), (0.36, -5.0), (0.50, 0.0, 'stop'))
_HURT_BY = C((0.00, 0.0, 'go3'), (0.07, 16.0), (0.22, -18.0, 'hit'), (0.36, 4.0), (0.50, 0.0, 'stop'))
_HURT_BR = C((0.00, 0.0, 'go3'), (0.08, -13.0, 'hit'), (0.26, 4.0), (0.50, 0.0, 'stop'))


def anim_hurt(t: float) -> Frame:
    f = Frame()
    f.extra['spring_mix'] = 0.95
    rec = bell(t, 0.00, 0.09, 0.34)
    shk = shake(t, 0.00, 0.26, amp=9.0, freq=28.0)
    bx = _HURT_BX(t)

    f.P.add('body_root', x=bx + shk * 0.50, y=_HURT_BY(t), r=_HURT_BR(t))
    f.P.add('shell_root', r=-6.5 * rec + 3.5 * bell(t, 0.22, 0.34, 0.48))

    _ground_all_legs(f.P, {
        'fl': (14.0 * rec, 22.0 * bell(t, 0.00, 0.08, 0.22)),
        'ml': (8.0 * rec, 8.0 * bell(t, 0.00, 0.09, 0.20)),
        'mr': (4.0 * rec, 0.0),
        'rr': (0.0, 0.0),
        'rf': (0.0, 0.0),
    })

    f.P.add('claw_l_arm', r=18.0 * rec, x=30.0 * rec, y=10.0 * rec)
    f.P.add('claw_l_jaw', r=26.0 * rec)
    f.P.add('claw_r_arm', r=-20.0 * rec, x=24.0 * rec, y=12.0 * rec)
    f.P.add('claw_r_jaw', r=-22.0 * rec)

    f.P.add('ground_shadow', x=bx * 0.65)
    _set_limb_alpha(f, 1.0)
    _set_amber_glow(f, 0.0)
    return f


# ================================================================== 11. die (1.50s, loop=False)
# 4-beat species-authentic heavy-shell crab death:
# Beat 1 (0.00..0.28): sharp shock spasm, front legs kick, claws fling wide
# Beat 2 (0.26..0.78): STAGGERED leg give-way (front legs buckle FIRST so heavy shell pitches nose-down ->
#                      rear legs collapse 120ms later, ALL 5 legs curling INWARD under shell!)
# Beat 3 (0.78..1.18): accelerating `hit3` calcified shell SLAM onto y=0 + damped single bounce & nose-rock!
# Beat 4 (1.18..1.50): exhausted final jaw-part twitch into heavy solemn motionless husk!
_DIE_BX = C(
    (0.00, 0.0, 'go3'),
    (0.11, 32.0, 'hit'),
    (0.28, 22.0),
    (0.78, -10.0, 'hit'),
    (1.06, -12.0),
    (1.50, -12.0, 'stop'),
)
_DIE_BY = C(
    (0.00, 0.0, 'go3'),
    (0.12, 30.0, 'stop'),
    (0.26, 24.0, 'go'),
    (0.56, -42.0),
    (0.78, -144.0, 'hit3'),
    (0.92, -130.0),
    (1.06, -144.0, 'hit'),
    (1.16, -140.0),
    (1.26, -143.0, 'stop'),
    (1.50, -143.0, 'stop'),
)
_DIE_BR = C(
    (0.00, 0.0, 'go3'),
    (0.12, -14.5, 'hit'),
    (0.32, -8.0),
    (0.62, 4.5),
    (0.78, 12.0, 'hit3'),
    (0.94, 4.5),
    (1.12, 9.0),
    (1.30, 7.5, 'stop'),
    (1.50, 7.5, 'stop'),
)
_DIE_SR = C(
    (0.00, 0.0, 'go3'),
    (0.14, -7.5),
    (0.78, 6.5, 'hit'),
    (0.96, 1.5),
    (1.14, 4.8),
    (1.34, 4.0, 'stop'),
    (1.50, 4.0, 'stop'),
)


def anim_die(t: float) -> Frame:
    f = Frame()
    # Keep 240Hz spring active through impact & bounce, smoothly zero out before motionless rest!
    f.extra['spring_mix'] = 0.80 * (1.0 - smoother(seg(t, 1.05, 1.36)))
    shk = shake(t, 0.00, 0.24, amp=9.0, freq=26.0)
    kick = bell(t, 0.02, 0.14, 0.30)

    # Staggered front-first, rear-second inward crab-leg curl!
    curl_front = smoother(seg(t, 0.24, 0.72))
    curl_mid = smoother(seg(t, 0.30, 0.78))
    curl_rear = smoother(seg(t, 0.36, 0.84))
    # Tiny exhausted rear-leg final settle twitch @ 1.18..1.38s!
    final_tw = 0.04 * smoother(seg(t, 1.16, 1.38))

    bx = _DIE_BX(t) + shk * 0.45
    by = _DIE_BY(t)
    f.P.add('body_root', x=bx, y=by, r=_DIE_BR(t))
    f.P.add('shell_root', r=_DIE_SR(t))

    # Front/middle legs curl tightly INWARD beneath shell belly above y=0
    f.P.add('leg_fl_u', r=-26.0 * kick + 56.0 * curl_front, x=26.0 * curl_front, y=72.0 * curl_front)
    f.P.add('leg_fl_tip', r=22.0 * kick - 96.0 * curl_front)

    f.P.add('leg_ml_u', r=-20.0 * kick + 48.0 * curl_front, x=14.0 * curl_front, y=76.0 * curl_front)
    f.P.add('leg_ml_tip', r=18.0 * kick - 88.0 * curl_front)

    f.P.add('leg_mr_u', r=22.0 * kick - 56.0 * curl_mid, x=-18.0 * curl_mid, y=84.0 * curl_mid)
    f.P.add('leg_mr_tip', r=-18.0 * kick + 106.0 * curl_mid)

    # Rear arched crab legs curl CLOCKWISE INWARD (-r on hip AND -r on tibia!) neatly under the rear lobes!
    cr_r = curl_rear + final_tw
    f.P.add('leg_rr_u', r=22.0 * kick - 22.0 * cr_r, x=-34.0 * cr_r, y=68.0 * cr_r)
    f.P.add('leg_rr_tip', r=-18.0 * kick - 62.0 * cr_r)

    f.P.add('leg_rf_u', r=26.0 * kick - 28.0 * cr_r, x=-56.0 * cr_r, y=66.0 * cr_r)
    f.P.add('leg_rf_tip', r=-20.0 * kick - 66.0 * cr_r)

    # Claws fling open on spasm, pull halfway back, jolt on 0.78s impact, then jaw parts gently in final lifeless rest!
    cl_curl = smoother(seg(t, 0.28, 0.86))
    jolt = bell(t, 0.76, 0.84, 0.98)
    slack_jaw = smoother(seg(t, 1.12, 1.38))
    f.P.add('claw_l_arm', r=-26.0 * kick - 18.0 * cl_curl - 5.0 * jolt, x=72.0 * cl_curl, y=50.0 * cl_curl + 6.0 * jolt)
    f.P.add('claw_l_upper', r=-16.0 * cl_curl)
    f.P.add('claw_l_jaw', r=28.0 * kick + 16.0 * cl_curl + 7.0 * slack_jaw)

    f.P.add('claw_r_arm', r=20.0 * kick - 24.0 * cl_curl + 4.0 * jolt, x=48.0 * cl_curl, y=68.0 * cl_curl + 5.0 * jolt)
    f.P.add('claw_r_upper', r=-18.0 * cl_curl)
    f.P.add('claw_r_jaw', r=-24.0 * kick - 14.0 * cl_curl - 6.0 * slack_jaw)

    dim = 1.0 - 0.17 * smooth(seg(t, 0.64, 1.38))
    f.tint = (dim, dim * 0.99, dim * 0.98, 1.0)
    col_u = smoother(seg(t, 0.26, 0.84))
    f.P.add('ground_shadow', x=bx * 0.55, sx=-0.03 * col_u + 0.03 * jolt, sy=0.08 * col_u)
    _set_limb_alpha(f, 1.0)
    _set_amber_glow(f, 0.0)
    return f


# ================================================================== Animation Registry & Events
ANIMS: dict[str, tuple[float, bool]] = {
    'sleep_loop':        (3.00, True),
    'hurt_sleeping':     (0.52, False),
    'wake_up':           (1.45, False),
    'idle_loop':         (3.00, True),
    'molting_idle_loop': (1.60, True),
    'attack_siphon':     (1.28, False),
    'attack_snip':       (0.98, False),
    'shell_tuck':        (1.08, False),
    'attack_double':     (1.36, False),
    'hurt':              (0.50, False),
    'die':               (1.50, False),
    'attack':            (0.98, False),
    'cast':              (1.08, False),
    'power_up':          (1.08, False),
    'summon':            (1.45, False),
    'revive':            (1.45, False),
}

FUNCS = {
    'sleep_loop':        anim_sleep_loop,
    'hurt_sleeping':     anim_hurt_sleeping,
    'wake_up':           anim_wake_up,
    'idle_loop':         anim_idle_loop,
    'molting_idle_loop': anim_molting_idle_loop,
    'attack_siphon':     anim_attack_siphon,
    'attack_snip':       anim_attack_snip,
    'shell_tuck':        anim_shell_tuck,
    'attack_double':     anim_attack_double,
    'hurt':              anim_hurt,
    'die':               anim_die,
    'attack':            anim_attack_snip,
    'cast':              anim_shell_tuck,
    'power_up':          anim_shell_tuck,
    'summon':            anim_wake_up,
    'revive':            anim_wake_up,
}

EVENTS: dict[str, list[tuple[str, float]]] = {
    'attack_siphon': [('hit', 0.44)],
    'attack_snip':   [('hit', 0.34)],
    'attack':        [('hit', 0.34)],
    'attack_double': [('hit', 0.36), ('hit', 0.68)],
}
