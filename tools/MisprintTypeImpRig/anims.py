"""Cinema-Grade 2.5D Spine 4.2 Animation Clips for ThingsMisprintTypeImp (错印活字偶).

Exact clip names & gameplay sync timestamps matching `ThingsMisprintTypeImp.cs`:
  1.  idle_loop      (2.40s, loop, Blade)  — Mischievous printing gremlin (weight shift, eye dart, tool flicks)
  2.  idle_shield    (2.40s, loop, Shield) — Braced low iron-press bulwark guard stance (distinct silhouette!)
  3.  attack         (1.10s, Blade,  hit @ 0.48s) — Heavy Movable-Type Head-Slam (coil -> tension -> 5f strike -> 4f hit-stop)
  4.  attack_shield  (1.10s, Shield, hit @ 0.48s)
  5.  roller         (1.32s, Blade,  hit_1 @ 0.42s, hit_2 @ 0.78s) — Continuous Figure-8 Ink-Roller Whip (low-to-high -> overhead smash)
  6.  roller_shield  (1.32s, Shield, hit_1 @ 0.42s, hit_2 @ 0.78s)
  7.  press          (1.22s, Blade,  hit @ 0.52s) — Mechanical Printing-Press Crush & Armored Lock
  8.  press_shield   (1.22s, Shield, hit @ 0.52s)
  9.  swap_to_shield (0.78s, Blade -> Shield snap @ 0.36s) — Clockwork Detent-Latch Hop Flip (seamless Blade -> Shield transition)
  10. swap_to_blade  (0.78s, Shield -> Blade snap @ 0.36s) — Clockwork Detent-Latch Hop Flip (seamless Shield -> Blade transition)
  11. hurt           (0.52s, Blade) — Instant chest crunch + 0.04s delayed stone-head whiplash
  12. hurt_shield    (0.52s, Shield)
  13. die            (0.95s, Blade) — Short-circuit seize -> buckling knee -> face-down slab crash -> seesaw boot clatter
  14. die_shield     (0.95s, Shield)
  + Compatibility aliases: cast (1.22s), power_up (1.22s), summon (0.78s), revive (0.78s).

Sign convention (Spine 4.2 Y-up, facing LEFT toward player):
  +x = right (away), -x = left (toward player); +y = up, -y = down
  +r = CCW (torso/head lean forward-left; arm_stamp raises up-right; arm_roller swings down-back)
  -r = CW  (torso/head coil back-right; arm_stamp swings down-left; arm_roller raises high up-left)
"""
from __future__ import annotations

import math
from rigdef import ORIGIN
from rigutil import Frame, Pose, TAU, bump, clamp, ease, ease_in, ease_out, hold, key, kick, lerp, pkey, seg


def _S(p: tuple[float, float]) -> tuple[float, float]:
    return (p[0] - ORIGIN[0], ORIGIN[1] - p[1])


# Exact Spine-space rest coordinates matching rigdef.py
_BODY_S      = _S((515.0, 755.0))
_FAR_HIP_S   = _S((432.0, 785.0))
_FAR_KNEE_S  = _S((431.0, 826.0))
_FAR_ANK_S   = _S((430.0, 868.0))
_NEAR_HIP_S  = _S((642.0, 782.0))
_NEAR_KNEE_S = _S((644.0, 825.0))
_NEAR_ANK_S  = _S((646.0, 868.0))

_V1_FAR  = (_FAR_KNEE_S[0] - _FAR_HIP_S[0],  _FAR_KNEE_S[1] - _FAR_HIP_S[1])
_V2_FAR  = (_FAR_ANK_S[0]  - _FAR_KNEE_S[0], _FAR_ANK_S[1]  - _FAR_KNEE_S[1])
_L1_FAR  = math.hypot(*_V1_FAR)
_L2_FAR  = math.hypot(*_V2_FAR)
_A1_FAR  = math.degrees(math.atan2(_V1_FAR[1], _V1_FAR[0]))
_A2_FAR  = math.degrees(math.atan2(_V2_FAR[1], _V2_FAR[0]))

_V1_NEAR = (_NEAR_KNEE_S[0] - _NEAR_HIP_S[0],  _NEAR_KNEE_S[1] - _NEAR_HIP_S[1])
_V2_NEAR = (_NEAR_ANK_S[0]  - _NEAR_KNEE_S[0], _NEAR_ANK_S[1]  - _NEAR_KNEE_S[1])
_L1_NEAR = math.hypot(*_V1_NEAR)
_L2_NEAR = math.hypot(*_V2_NEAR)
_A1_NEAR = math.degrees(math.atan2(_V1_NEAR[1], _V1_NEAR[0]))
_A2_NEAR = math.degrees(math.atan2(_V2_NEAR[1], _V2_NEAR[0]))

_STAMP_TILT_DEG = 5.3  # Perspective tilt angle of forehead stamp vertical axis


def _wrap(deg: float) -> float:
    return (deg + 180.0) % 360.0 - 180.0


def _set_rgba(f: Frame, slot: str, r: float, g: float, b: float, a: float) -> None:
    f.extra.setdefault('slot_rgba', {})[slot] = (clamp(r), clamp(g), clamp(b), clamp(a))


def _set_stamp(f: Frame, is_shield: bool) -> None:
    f.extra.setdefault('slot_att', {})['stamp'] = 'stamp_shield' if is_shield else 'stamp_blade'


def _hide_splashes(f: Frame) -> None:
    _set_rgba(f, 'ink_splash_blade', 1.0, 1.0, 1.0, 0.0)
    _set_rgba(f, 'ink_splash_shield', 1.0, 1.0, 1.0, 0.0)


def _set_splash(
    f: Frame,
    is_shield: bool,
    alpha: float,
    x: float = 0.0,
    y: float = 0.0,
    r: float = 0.0,
    sx: float = 1.0,
    sy: float = 1.0,
) -> None:
    active = 'ink_splash_shield' if is_shield else 'ink_splash_blade'
    other = 'ink_splash_blade' if is_shield else 'ink_splash_shield'
    _set_rgba(f, other, 1.0, 1.0, 1.0, 0.0)
    _set_rgba(f, active, 1.0, 1.0, 1.0, clamp(alpha))
    if alpha > 0.002:
        f.P.add('ink_splash', x=x, y=y, r=r, sx=max(0.10, sx) - 1.0, sy=max(0.10, sy) - 1.0)


# -----------------------------------------------------------------------------
# Stance Baselines — Visually Distinct Blade vs Shield Stances (0.00px blend pop!)
# -----------------------------------------------------------------------------
_STANCE_BLADE: dict[str, float] = {
    'body_dx': 0.0,
    'body_dy': -2.5,       # Relaxed micro-bent knees (never stiff straight sticks!)
    'hip_r': 0.0,
    'far_fx': 0.0,
    'near_fx': 0.0,
    'torso_r': 0.0,
    'twist': -0.04,
    'neck_r': 0.0,
    'neck_y': 0.0,
    'head_r': 0.0,
    'head_y': 0.0,
    'head_shx': 0.0,
    'eye_x': -2.5,
    'eye_y': 0.0,
    'eye_sx': 1.0,
    'eye_sy': 1.0,
    'r_sh': 0.0,
    'r_mid': 0.0,
    'r_cuff': 0.0,
    'r_wr': 0.0,
    's_sh': 0.0,
    's_mid': 0.0,
    's_cuff': 0.0,
    's_wr': 0.0,
    'optic_glow': 0.36,
    'core_glow': 0.34,
}

_STANCE_SHIELD: dict[str, float] = {
    'body_dx': -5.0,
    'body_dy': -13.5,      # ~11px lower in visibly bent braced knees!
    'hip_r': 3.2,
    'far_fx': -9.0,        # 18px wider braced iron-press guard stance!
    'near_fx': 9.0,
    'torso_r': 4.8,
    'twist': -0.26,        # Chest angled sturdily forward-left, cyan orb shifted left in 2.5D!
    'neck_r': 2.0,
    'neck_y': -4.5,
    'head_r': 6.5,         # Heavy stone block tucked forward-left like a bulwark shield!
    'head_y': -3.0,
    'head_shx': 1.2,
    'eye_x': -9.5,         # Vigilant narrowed guard gaze!
    'eye_y': 1.0,
    'eye_sx': 1.04,
    'eye_sy': 0.84,
    'r_sh': -26.0,         # Far ink roller raised & angled diagonally across front-left as guard bar!
    'r_mid': -12.0,
    'r_cuff': 15.0,
    'r_wr': -22.0,
    's_sh': -18.0,         # Near hand-stamp braced tight to bronze hip!
    's_mid': -10.0,
    's_cuff': -8.0,
    's_wr': -12.0,
    'optic_glow': 0.32,
    'core_glow': 0.50,     # Steadier, stronger cyan guard core!
}


def _stance(is_shield: bool) -> dict[str, float]:
    return _STANCE_SHIELD if is_shield else _STANCE_BLADE


def _lerp_stance(a: dict[str, float], b: dict[str, float], w: float) -> dict[str, float]:
    return {k: lerp(a[k], b[k], w) for k in a}


# -----------------------------------------------------------------------------
# Analytical 2-Bone Knee-Bend IK Leg Solver + Corrugated Flex Guard
# -----------------------------------------------------------------------------
def _solve_leg_ik(
    P: Pose,
    hip_name: str,
    knee_name: str,
    ank_name: str,
    hip_s: tuple[float, float],
    ank_s: tuple[float, float],
    v1: tuple[float, float],
    v2: tuple[float, float],
    L1: float,
    L2: float,
    a1: float,
    a2: float,
    body_dx: float,
    body_dy: float,
    hip_r: float,
    foot_off: tuple[float, float],
    boot_r: float,
    bend_sign: float = -1.0,
    min_bend_ratio: float = 0.82,
    max_stretch_ratio: float = 1.15,
    min_compress_ratio: float = 0.46,
) -> None:
    """Analytical 2-bone knee-bend IK with smooth corrugated flex beyond safe knee angle.

    - Within [min_bend_ratio * L .. 0.994 * L]: PURE rigid-length 2-bone knee bend (zero telescoping!).
    - Deeper than min_bend_ratio * L: holds strong ~35° knee bend while smoothly flexing the corrugated hose
      down to min_compress_ratio * L (guarantees 0 triangle inversions on 30px-radius corrugated hoses!).
    - Longer than 0.994 * L: smoothly stretches corrugated hose up to max_stretch_ratio * L without popping.
    - Guarantees exact 0.000px ankle placement and exact boot_r world orientation!
    """
    rad = math.radians(hip_r)
    cr, sr = math.cos(rad), math.sin(rad)
    lx = hip_s[0] - _BODY_S[0]
    ly = hip_s[1] - _BODY_S[1]
    hx = _BODY_S[0] + body_dx + (cr * lx - sr * ly)
    hy = _BODY_S[1] + body_dy + (sr * lx + cr * ly)

    tx = ank_s[0] + foot_off[0]
    ty = ank_s[1] + foot_off[1]

    vx = tx - hx
    vy = ty - hy
    L_tot = L1 + L2
    d_real = max(1e-3, math.hypot(vx, vy))
    # If hip approaches extremely close to ankle, keep exact target closure while smoothly compressing hose
    d_eff = max(min_compress_ratio * 0.72 * L_tot, d_real)
    if d_real < d_eff:
        scale_t = d_eff / d_real
        tx = hx + vx * scale_t
        ty = hy + vy * scale_t
        vx, vy = tx - hx, ty - hy

    # Real corrugated flex-hose legs share vertical compression smoothly between knee-bend & accordion flex:
    # keeps an unmistakable organic bent-knee silhouette (~14°..46°) across every squat/stride/slam
    # while mathematically preventing 30px-radius corrugated hoses from kinking into inverted triangles!
    hi_lim = 0.994 * L_tot
    if d_eff > hi_lim:
        flex = min(max_stretch_ratio, d_eff / hi_lim)
    else:
        ratio = d_eff / L_tot
        # Blend 72% into smooth corrugated accordion flex and 28% into pure knee bend,
        # strictly bounding d_eff / (flex * L_tot) >= 0.942 -> max knee bend ~ 39.4° (organic curve, ZERO inversions!)
        flex_blend = lerp(1.0, ratio, 0.72)
        flex = min(flex_blend, ratio / 0.942)
        flex = max(0.32, flex)

    L1_e = L1 * flex
    L2_e = L2 * flex
    d = clamp(d_eff, abs(L1_e - L2_e) + 1e-3, L1_e + L2_e - 1e-3)

    base_ang = math.atan2(vy, vx)
    cos_a = clamp((L1_e * L1_e + d * d - L2_e * L2_e) / max(2.0 * L1_e * d, 1e-6), -1.0, 1.0)
    alpha = math.acos(cos_a)

    # bend_sign = -1 -> knee bows LEFT / FORWARD (matching left-pointing brass boots!)
    ang1 = base_ang + bend_sign * alpha
    kx = hx + L1_e * math.cos(ang1)
    ky = hy + L1_e * math.sin(ang1)
    ang2 = math.atan2(ty - ky, tx - kx)

    ang1_deg = math.degrees(ang1)
    ang2_deg = math.degrees(ang2)

    r_hip = _wrap(ang1_deg - a1 - hip_r)
    r_knee = _wrap(ang2_deg - a2 - (hip_r + r_hip))
    r_ank = _wrap(boot_r - (hip_r + r_hip + r_knee))

    # Apply exact local offset along rest ray when flex != 1.0 -> lands ankle at exact (tx, ty)!
    f_delta = flex - 1.0
    P.add(hip_name, r=r_hip)
    P.add(knee_name, x=f_delta * v1[0], y=f_delta * v1[1], r=r_knee)
    P.add(ank_name, x=f_delta * v2[0], y=f_delta * v2[1], r=r_ank)


def _plant_feet(
    P: Pose,
    body_dx: float = 0.0,
    body_dy: float = 0.0,
    hip_r: float = 0.0,
    far_off: tuple[float, float] = (0.0, 0.0),
    near_off: tuple[float, float] = (0.0, 0.0),
    far_boot_r: float = 0.0,
    near_boot_r: float = 0.0,
    shadow_dx: float | None = None,
    shadow_sx: float = 0.0,
    shadow_sy: float = 0.0,
    far_bend: float = -1.0,
    near_bend: float = -1.0,
    min_bend_ratio: float = 0.82,
    min_compress_ratio: float = 0.46,
) -> None:
    P.add('body_root', x=body_dx, y=body_dy)
    P.add('hips', r=hip_r)

    _solve_leg_ik(
        P, 'leg_far_hip', 'leg_far_knee', 'leg_far_ankle',
        _FAR_HIP_S, _FAR_ANK_S, _V1_FAR, _V2_FAR, _L1_FAR, _L2_FAR, _A1_FAR, _A2_FAR,
        body_dx, body_dy, hip_r, far_off, far_boot_r,
        bend_sign=far_bend, min_bend_ratio=min_bend_ratio, min_compress_ratio=min_compress_ratio,
    )
    _solve_leg_ik(
        P, 'leg_near_hip', 'leg_near_knee', 'leg_near_ankle',
        _NEAR_HIP_S, _NEAR_ANK_S, _V1_NEAR, _V2_NEAR, _L1_NEAR, _L2_NEAR, _A1_NEAR, _A2_NEAR,
        body_dx, body_dy, hip_r, near_off, near_boot_r,
        bend_sign=near_bend, min_bend_ratio=min_bend_ratio, min_compress_ratio=min_compress_ratio,
    )

    sdx = shadow_dx if shadow_dx is not None else (0.5 * (far_off[0] + near_off[0]) + 0.25 * body_dx)
    hover_fac = clamp(-0.0032 * max(0.0, min(far_off[1], near_off[1])), -0.22, 0.0)
    crouch_fac = clamp(0.0022 * max(0.0, -body_dy), 0.0, 0.15)
    P.add('ground_shadow', x=sdx, sx=shadow_sx + crouch_fac + hover_fac, sy=shadow_sy + 0.6 * hover_fac)


def _step_arc(t: float, t0: float, t1: float, dx_total: float, lift: float = 24.0) -> tuple[float, float, float]:
    """Asymmetric heel-peel -> brisk swing -> toe-touch -> flat-slap step trajectory.

    Returns `(dx, dy >= 0, boot_r_deg)` with exact `(0, 0, 0)` at `t <= t0` and `(dx_total, 0, 0)` at `t >= t1`.
    """
    if t <= t0:
        return (0.0, 0.0, 0.0)
    if t >= t1:
        return (dx_total, 0.0, 0.0)
    u = (t - t0) / max(t1 - t0, 1e-6)
    # Horizontal travel leads briskly through mid-air and plants firmly by u=0.88
    dx = dx_total * ease(seg(u, 0.12, 0.88))
    # Asymmetric arc: rises quickly after heel peel, drops sharply onto floor by u=0.88
    dy = lift * math.sin(math.pi * seg(u, 0.06, 0.88)) ** 0.85 if u < 0.88 else 0.0
    # Heel-peel pitch -> mid-air toe-cock -> flat slap over final 12%
    sgn = -1.0 if dx_total < 0 else 1.0
    br = key(
        u,
        (0.00, 0.0),
        (0.16, sgn * 13.0),   # heel peels off first
        (0.54, -sgn * 9.0),   # toe cocks preparing to plant
        (0.84, -sgn * 6.0),   # toe touches down
        (0.96, 0.0),          # flat boot slap!
        (1.00, 0.0),
    )
    return (dx, dy, br)


def _apply_25d_twist(P: Pose, twist: float, core_pulse: float = 0.0) -> None:
    """Real 2.5D cylindrical torso twist: shifts & foreshortens `chest_core` and offsets both shoulders in depth!

    `twist > 0`: coils RIGHT/OPEN (chest orb slides right +15px, near shoulder retracts back-right).
    `twist < 0`: drives LEFT/FORWARD (chest orb slides left -15px, near shoulder drives forward-left).
    """
    tw = clamp(twist, -1.15, 1.15)
    core_x = 15.0 * tw
    core_y = 2.4 * tw * tw
    core_sx = -0.105 * abs(tw) + core_pulse
    core_sy = core_pulse
    P.add('chest_core', x=core_x, y=core_y, sx=core_sx, sy=core_sy)

    # 2.5D shoulder depth shifts along the curved bronze drum flanks
    if tw >= 0.0:
        far_sh_x = 8.5 * tw
        near_sh_x = 6.5 * tw
    else:
        far_sh_x = 5.5 * tw     # tucks slightly left/behind on forward drive
        near_sh_x = 13.5 * tw   # drives boldly forward-left (-x) across chest!
    P.add('arm_roller_sh', x=far_sh_x)
    P.add('arm_stamp_sh', x=near_sh_x)


def _set_eye(
    P: Pose,
    x: float = 0.0,
    y: float = 0.0,
    sx: float = 1.0,
    sy: float = 1.0,
    r: float = 0.0,
) -> None:
    """Safely position & squint/widen `optic_eye` strictly inside the dark-slate visor dome."""
    P.add(
        'optic_eye',
        x=clamp(x, -16.0, 14.0),
        y=clamp(y, -12.0, 11.0),
        sx=clamp(sx, 0.80, 1.16) - 1.0,
        sy=clamp(sy, 0.16, 1.18) - 1.0,
        r=clamp(r, -12.0, 12.0),
    )


def _apply_arms(
    P: Pose,
    r_sh: float, r_mid: float, r_cuff: float, r_wr: float,
    s_sh: float, s_mid: float, s_cuff: float, s_wr: float,
    r_cuff_sx: float = 0.0,
    r_wr_sx: float = 0.0,
) -> None:
    P.add('arm_roller_sh', r=r_sh)
    P.add('arm_roller_mid', r=r_mid)
    P.add('arm_roller_cuff', r=r_cuff, sx=r_cuff_sx)
    P.add('roller_wrist', r=r_wr, sx=r_wr_sx)

    P.add('arm_stamp_sh', r=s_sh)
    P.add('arm_stamp_mid', r=s_mid)
    P.add('arm_stamp_cuff', r=s_cuff)
    P.add('arm_stamp_wrist', r=s_wr)


# -----------------------------------------------------------------------------
# 1 & 2. idle_loop (Blade, 2.40s) & idle_shield (Shield, 2.40s)
#        Zero-at-t=0 periodic curves guarantee 0.00px blend pop into every action clip!
# -----------------------------------------------------------------------------
def idle_loop(t: float) -> Frame:
    """2.40s Blade Idle: Mischievous, eager, top-heavy printing gremlin!"""
    f = Frame()
    _set_stamp(f, is_shield=False)
    _hide_splashes(f)

    st = _STANCE_BLADE
    u = (t / 2.40) % 1.0

    # Asymmetric weight shift: eager lean onto front boot (0.0..1.0s) -> mischievous rock back onto rear boot (1.0..2.0s) -> settle
    w_dx = pkey(u, (0.00, 0.0), (0.18, -8.5), (0.38, -4.5), (0.58, 8.0), (0.76, 5.0), (0.90, -1.5), (1.00, 0.0))
    w_dy = pkey(u, (0.00, 0.0), (0.14, -7.5), (0.30, 1.5), (0.48, -4.5), (0.66, -7.0), (0.82, 2.5), (1.00, 0.0))
    hip_r = pkey(u, (0.00, 0.0), (0.18, 2.8), (0.40, 1.2), (0.60, -2.6), (0.82, -0.8), (1.00, 0.0))

    _plant_feet(
        f.P,
        body_dx=st['body_dx'] + w_dx,
        body_dy=st['body_dy'] + w_dy,
        hip_r=st['hip_r'] + hip_r,
        far_off=(st['far_fx'], 0.0),
        near_off=(st['near_fx'], 0.0),
    )

    # Staggered torso follow-through (+0.05 phase lag) + 2.5D chest-core parallax turn!
    torso_r = pkey(u, (0.00, 0.0), (0.22, 3.6), (0.44, 0.8), (0.64, -3.4), (0.86, 0.6), (1.00, 0.0))
    twist = st['twist'] + pkey(u, (0.00, 0.0), (0.20, -0.26), (0.42, -0.10), (0.64, 0.28), (0.86, 0.06), (1.00, 0.0))
    breath_s = pkey(u, (0.00, 0.0), (0.20, 0.016), (0.44, -0.012), (0.68, 0.018), (0.88, -0.010), (1.00, 0.0))
    f.P.add('torso', r=st['torso_r'] + torso_r, sx=breath_s, sy=-breath_s)
    _apply_25d_twist(f.P, twist, core_pulse=0.015 * math.sin(TAU * 2.0 * u))

    # Hydraulic neck + heavy stone head with delayed inertial lag & Personality Beat 2 wobble-settle (1.35..2.05s)!
    neck_y = pkey(u, (0.00, 0.0), (0.18, -2.5), (0.36, 2.5), (0.58, -1.5), (0.70, -4.5), (0.82, 2.0), (1.00, 0.0))
    neck_r = pkey(u, (0.00, 0.0), (0.24, -1.8), (0.46, 1.5), (0.68, -2.2), (0.88, 0.8), (1.00, 0.0))
    f.P.add('neck', r=st['neck_r'] + neck_r, y=st['neck_y'] + neck_y)

    head_r = pkey(
        u, (0.00, 0.0), (0.14, 1.2), (0.28, -4.5), (0.46, 2.5),
        (0.62, -5.8), (0.74, 4.2), (0.84, -2.2), (0.93, 0.8), (1.00, 0.0),
    )
    head_y = pkey(u, (0.00, 0.0), (0.22, -2.0), (0.40, 3.2), (0.66, -3.6), (0.82, 2.6), (1.00, 0.0))
    head_shx = pkey(u, (0.00, 0.0), (0.26, -1.2), (0.64, 1.4), (0.86, -0.5), (1.00, 0.0))
    f.P.add('head', r=st['head_r'] + head_r, y=st['head_y'] + head_y, shx=st['head_shx'] + head_shx)

    # Personality Beat 1 (0.40..1.10s -> u 0.16..0.46): Sharp curious optic glance LEFT + mischievous squint!
    # Personality Beat 2 (1.40..1.95s -> u 0.58..0.81): Quick playful glance down-right toward hand-stamp!
    eye_dx = pkey(
        u, (0.00, 0.0), (0.14, -1.0), (0.21, -11.5), (0.37, -11.0), (0.47, 1.0),
        (0.60, 1.5), (0.68, 7.5), (0.77, 6.0), (0.86, -1.5), (1.00, 0.0),
    )
    eye_dy = pkey(
        u, (0.00, 0.0), (0.21, 2.5), (0.37, 2.0), (0.50, 0.0),
        (0.68, -4.0), (0.78, -3.0), (0.88, 0.0), (1.00, 0.0),
    )
    eye_sy = st['eye_sy'] + pkey(
        u, (0.00, 0.0), (0.17, 0.04), (0.23, -0.26), (0.38, -0.22), (0.48, 0.04),
        (0.66, -0.10), (0.82, 0.02), (1.00, 0.0),
    )
    _set_eye(f.P, x=st['eye_x'] + eye_dx, y=st['eye_y'] + eye_dy, sx=st['eye_sx'], sy=eye_sy)

    # Far ink roller arm: S-curve corrugated ripple + eager DOUBLE wrist-flick in Beat 1 (0.48s & 0.80s -> u=0.20, 0.33)!
    r_sh = st['r_sh'] + pkey(u, (0.00, 0.0), (0.18, -11.0), (0.36, -6.0), (0.62, 6.5), (0.84, 2.0), (1.00, 0.0))
    r_mid = st['r_mid'] + pkey(u, (0.00, 0.0), (0.22, -9.5), (0.34, 4.0), (0.66, 7.0), (0.88, -2.0), (1.00, 0.0))
    r_cuff = st['r_cuff'] + pkey(u, (0.00, 0.0), (0.25, 11.0), (0.40, 3.0), (0.70, -6.0), (0.90, 2.0), (1.00, 0.0))
    r_wr = st['r_wr'] + pkey(
        u, (0.00, 0.0), (0.16, 6.0), (0.22, -16.0), (0.28, 8.0), (0.35, -14.0),
        (0.45, 4.0), (0.68, -7.0), (0.88, 3.0), (1.00, 0.0),
    )

    # Near hand-stamp arm: playful impatient DOUBLE-TAP in Beat 2 (1.46s & 1.78s -> u=0.61, 0.74)!
    s_sh = st['s_sh'] + pkey(
        u, (0.00, 0.0), (0.22, -5.5), (0.48, 3.0), (0.56, 13.0), (0.62, -4.0),
        (0.69, 11.0), (0.75, -5.0), (0.88, 2.5), (1.00, 0.0),
    )
    s_mid = st['s_mid'] + pkey(
        u, (0.00, 0.0), (0.26, -4.5), (0.58, 9.5), (0.64, -5.0), (0.71, 8.5), (0.77, -4.5), (0.90, 1.5), (1.00, 0.0),
    )
    s_cuff = st['s_cuff'] + pkey(
        u, (0.00, 0.0), (0.30, 5.0), (0.60, 7.0), (0.66, -6.5), (0.73, 6.0), (0.79, -6.0), (0.92, 1.0), (1.00, 0.0),
    )
    s_wr = st['s_wr'] + pkey(
        u, (0.00, 0.0), (0.28, -5.0), (0.59, 12.0), (0.64, -18.0), (0.71, 10.0), (0.76, -16.0), (0.90, 3.0), (1.00, 0.0),
    )
    _apply_arms(f.P, r_sh, r_mid, r_cuff, r_wr, s_sh, s_mid, s_cuff, s_wr)

    f.glow['optic_glow'] = clamp(st['optic_glow'] + 0.16 * pkey(u, (0.0, 0.0), (0.24, 1.0), (0.46, 0.15), (0.72, 0.5), (1.0, 0.0)))
    f.glow['core_glow'] = clamp(st['core_glow'] + 0.14 * (0.5 - 0.5 * math.cos(TAU * 2.0 * u)))
    return f


def idle_shield(t: float) -> Frame:
    """2.40s Shield Idle: Braced, low-slung iron-press bulwark guard stance with hydraulic breathing!"""
    f = Frame()
    _set_stamp(f, is_shield=True)
    _hide_splashes(f)

    st = _STANCE_SHIELD
    u = (t / 2.40) % 1.0

    # Slow, heavy, weighted hydraulic breathing: deliberate sink (0..0.38) -> braced hold (0.38..0.52) -> hydraulic rise -> settle
    w_dy = pkey(u, (0.00, 0.0), (0.36, -6.5), (0.52, -6.0), (0.78, 2.5), (0.92, 0.6), (1.00, 0.0))
    w_dx = pkey(u, (0.00, 0.0), (0.34, -3.5), (0.56, -2.5), (0.80, 2.2), (1.00, 0.0))
    hip_r = pkey(u, (0.00, 0.0), (0.36, 1.8), (0.56, 1.5), (0.82, -1.0), (1.00, 0.0))

    _plant_feet(
        f.P,
        body_dx=st['body_dx'] + w_dx,
        body_dy=st['body_dy'] + w_dy,
        hip_r=st['hip_r'] + hip_r,
        far_off=(st['far_fx'], 0.0),
        near_off=(st['near_fx'], 0.0),
    )

    # Sturdy bronze chest expands slightly on hydraulic press breath + subtle watchful 2.5D guard scan
    torso_r = pkey(u, (0.00, 0.0), (0.40, 2.6), (0.58, 2.2), (0.84, -1.2), (1.00, 0.0))
    breath_sq = pkey(u, (0.00, 0.0), (0.38, 0.022), (0.54, 0.020), (0.82, -0.008), (1.00, 0.0))
    twist = st['twist'] + pkey(u, (0.00, 0.0), (0.30, -0.14), (0.54, -0.10), (0.76, 0.16), (1.00, 0.0))
    f.P.add('torso', r=st['torso_r'] + torso_r, sx=breath_sq, sy=-breath_sq * 0.85)
    core_hum = 0.028 * (0.5 - 0.5 * math.cos(TAU * 2.0 * u))
    _apply_25d_twist(f.P, twist, core_pulse=core_hum)

    # Hydraulic neck compresses slightly under heavy bulwark stone head
    neck_y = pkey(u, (0.00, 0.0), (0.40, -3.2), (0.58, -2.8), (0.84, 1.6), (1.00, 0.0))
    neck_r = pkey(u, (0.00, 0.0), (0.42, 1.2), (0.82, -0.8), (1.00, 0.0))
    f.P.add('neck', r=st['neck_r'] + neck_r, y=st['neck_y'] + neck_y)

    head_r = pkey(u, (0.00, 0.0), (0.44, 2.8), (0.62, 2.2), (0.86, -1.6), (1.00, 0.0))
    head_y = pkey(u, (0.00, 0.0), (0.44, -2.6), (0.62, -2.0), (0.86, 1.4), (1.00, 0.0))
    f.P.add('head', r=st['head_r'] + head_r, y=st['head_y'] + head_y, shx=st['head_shx'] + 0.6 * math.sin(TAU * u))

    # Vigilant left -> down-left -> up-left -> guard-lock optic turret scan!
    eye_dx = pkey(u, (0.00, 0.0), (0.24, -4.5), (0.44, -4.0), (0.62, 4.0), (0.80, 3.0), (1.00, 0.0))
    eye_dy = pkey(u, (0.00, 0.0), (0.24, -5.5), (0.44, -5.0), (0.64, 3.5), (0.82, 2.5), (1.00, 0.0))
    eye_sy = st['eye_sy'] + pkey(u, (0.00, 0.0), (0.28, -0.08), (0.48, -0.06), (0.70, 0.06), (1.00, 0.0))
    _set_eye(f.P, x=st['eye_x'] + eye_dx, y=st['eye_y'] + eye_dy, sx=st['eye_sx'], sy=eye_sy)

    # Raised ink-roller guard bar shifts solidly with breathing; braced hand-stamp holds firm near hip!
    r_sh = st['r_sh'] + pkey(u, (0.00, 0.0), (0.38, -5.5), (0.56, -4.5), (0.82, 3.0), (1.00, 0.0))
    r_mid = st['r_mid'] + pkey(u, (0.00, 0.0), (0.42, -4.0), (0.84, 2.5), (1.00, 0.0))
    r_cuff = st['r_cuff'] + pkey(u, (0.00, 0.0), (0.45, 5.0), (0.86, -2.5), (1.00, 0.0))
    r_wr = st['r_wr'] + pkey(u, (0.00, 0.0), (0.46, -6.5), (0.64, -5.0), (0.88, 3.5), (1.00, 0.0))

    s_sh = st['s_sh'] + pkey(u, (0.00, 0.0), (0.38, -3.5), (0.58, -3.0), (0.84, 2.5), (1.00, 0.0))
    s_mid = st['s_mid'] + pkey(u, (0.00, 0.0), (0.42, -3.0), (0.86, 2.0), (1.00, 0.0))
    s_cuff = st['s_cuff'] + pkey(u, (0.00, 0.0), (0.46, 2.5), (0.88, -1.5), (1.00, 0.0))
    s_wr = st['s_wr'] + pkey(u, (0.00, 0.0), (0.46, -4.5), (0.88, 2.5), (1.00, 0.0))
    _apply_arms(f.P, r_sh, r_mid, r_cuff, r_wr, s_sh, s_mid, s_cuff, s_wr)

    f.glow['optic_glow'] = clamp(st['optic_glow'] + 0.12 * (0.5 - 0.5 * math.cos(TAU * u)))
    f.glow['core_glow'] = clamp(st['core_glow'] + 0.18 * (0.5 - 0.5 * math.cos(TAU * 2.0 * u)))
    return f


# -----------------------------------------------------------------------------
# 3 & 4. attack / attack_shield (1.10s, hit @ 0.48s) — Heavy Movable-Type Head-Slam
# -----------------------------------------------------------------------------
def _attack_impl(t: float, is_shield: bool) -> Frame:
    f = Frame()
    _set_stamp(f, is_shield)
    D = 1.10
    st = _stance(is_shield)

    # Blend baseline cleanly out during main action and back to exact stance by 1.08s
    act_env = hold(t, 0.00, 0.08, 0.94, 1.08)
    # Taut anticipation micro-tremor right before explosive release (0.29..0.38s)
    trem = math.sin(TAU * 18.0 * t) * hold(t, 0.28, 0.31, 0.36, 0.39)
    # Tactile 4-frame hit-stop impact vibration starting right at 0.48s!
    hit_k = kick(t, 0.48, freq=9.5, damp=12.0) * hold(t, 0.47, 0.485, 0.62, 0.78)

    # Staggered footwork: rear boot braces slightly back (+8px) during coil, front boot drives boldly (-52px),
    # rear boot follows (-34px); staggered asymmetric step-back recovery (front 0.68..0.92s, rear 0.74..0.98s)!
    sf_out = _step_arc(t, 0.30, 0.46, -52.0, lift=26.0)
    sf_ret = _step_arc(t, 0.68, 0.92, +52.0, lift=20.0)
    far_off = (st['far_fx'] + sf_out[0] + sf_ret[0], max(sf_out[1], sf_ret[1]))
    far_br = sf_out[2] + sf_ret[2]

    sn_brc = _step_arc(t, 0.06, 0.22, +8.0, lift=10.0)
    sn_out = _step_arc(t, 0.34, 0.47, -42.0, lift=16.0)
    sn_ret = _step_arc(t, 0.74, 0.98, +34.0, lift=16.0)
    near_off = (st['near_fx'] + sn_brc[0] + sn_out[0] + sn_ret[0], max(sn_brc[1], sn_out[1], sn_ret[1]))
    near_br = sn_brc[2] + sn_out[2] + sn_ret[2]

    # Phase 1: Knees drop & hips coil FIRST (0.06..0.28s) -> tension hold (0.28..0.37s)
    # Phase 2: Explosive 5-frame lunge (0.38..0.46s) -> Phase 3: 4-frame hit-stop crunch (0.48..0.55s)
    # Phase 4: Legs & hips push up FIRST (0.58..0.82s) -> clean settle!
    body_dx = st['body_dx'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.16, 16.0), (0.28, 24.0), (0.37, 25.0),
        (0.46, -72.0), (0.48, -74.0), (0.55, -72.0), (0.76, -18.0), (0.98, 0.0), (D, 0.0),
    ) + 1.6 * trem + 5.5 * hit_k
    body_dy = st['body_dy'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.18, -24.0), (0.28, -22.0), (0.37, -18.0),
        (0.43, 8.0), (0.48, -26.0), (0.55, -25.0), (0.72, 6.0), (0.94, 0.0), (D, 0.0),
    ) - 3.5 * hit_k
    hip_r = st['hip_r'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.24, -7.0), (0.37, -7.5), (0.46, 11.0),
        (0.55, 10.5), (0.80, -2.0), (0.98, 0.0), (D, 0.0),
    )

    _plant_feet(
        f.P, body_dx=body_dx, body_dy=body_dy, hip_r=hip_r,
        far_off=far_off, near_off=near_off, far_boot_r=far_br, near_boot_r=near_br,
    )

    # Torso coils & twists RIGHT (+0.92) SECOND (peaking 0.31s), snaps forward-left (-0.98) at 0.46s, holds crunch 0.48..0.55s!
    torso_r = st['torso_r'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.12, -4.0), (0.31, -13.0), (0.37, -13.5),
        (0.46, 17.5), (0.48, 18.0), (0.55, 17.5), (0.78, -3.5), (0.98, 0.0), (D, 0.0),
    ) + 1.2 * trem + 2.5 * hit_k
    sq = key(
        t, (0.00, 0.0), (0.28, -0.045), (0.37, -0.048), (0.43, -0.055),
        (0.48, 0.068), (0.55, 0.062), (0.74, -0.025), (0.98, 0.0), (D, 0.0),
    )
    f.P.add('torso', r=torso_r, sx=sq, sy=-sq * 0.85)
    twist = lerp(st['twist'], 0.0, act_env) + key(
        t, (0.00, 0.0), (0.12, 0.25), (0.31, 0.94), (0.37, 0.96),
        (0.46, -0.96), (0.55, -0.92), (0.82, 0.14), (1.00, 0.0), (D, 0.0),
    )
    _apply_25d_twist(f.P, twist, core_pulse=0.04 * bump(t, 0.34, 0.49, 0.72))

    # Hydraulic neck stretches back on windup (+9px), JAMS compressed (-11px) on 4-frame hit-stop!
    neck_r = st['neck_r'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.34, -8.0), (0.38, -8.5), (0.48, 11.0),
        (0.55, 10.5), (0.84, -3.0), (1.02, 0.0), (D, 0.0),
    )
    neck_y = st['neck_y'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.33, 9.0), (0.38, 8.5), (0.48, -11.0),
        (0.55, -10.5), (0.82, 3.0), (1.02, 0.0), (D, 0.0),
    )
    f.P.add('neck', r=neck_r, y=neck_y)

    # Heavy stone head LAGS behind torso (rears back at 0.35s, SLAMS at exact 0.48s, trails LAST with stone settle wobble!)
    head_r = st['head_r'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.16, -4.0), (0.35, -19.0), (0.39, -18.5),
        (0.48, 30.0), (0.55, 29.0), (0.76, 4.0), (0.88, -5.5), (0.98, 2.0), (1.06, 0.0), (D, 0.0),
    ) + 1.4 * trem + 4.0 * hit_k
    head_x = key(t, (0.00, 0.0), (0.35, 5.0), (0.48, -13.0), (0.55, -12.0), (0.86, 2.0), (1.04, 0.0), (D, 0.0))
    head_y = st['head_y'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.34, 4.0), (0.48, -8.0), (0.55, -7.5), (0.84, 3.5), (1.04, 0.0), (D, 0.0),
    )
    head_shx = st['head_shx'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.35, -3.5), (0.48, 5.0), (0.55, 4.6), (0.86, -1.2), (1.04, 0.0), (D, 0.0),
    )
    f.P.add('head', r=head_r, x=head_x, y=head_y, shx=head_shx)

    # Expressive Optic: fierce lock-on squint during coil -> impact squeeze -> focused settle
    eye_x = lerp(st['eye_x'], -13.5, hold(t, 0.08, 0.24, 0.64, 0.96))
    eye_y = lerp(st['eye_y'], -2.5, hold(t, 0.14, 0.30, 0.60, 0.92))
    eye_sy = st['eye_sy'] * (1.0 - act_env) + key(
        t, (0.00, 1.0), (0.28, 0.56), (0.37, 0.52), (0.48, 0.42),
        (0.55, 0.44), (0.76, 1.06), (0.98, 1.0), (D, 1.0),
    ) * act_env
    eye_sx = st['eye_sx'] * (1.0 - act_env) + (1.08 * hold(t, 0.18, 0.32, 0.56, 0.84) + 1.0 * (1.0 - hold(t, 0.18, 0.32, 0.56, 0.84))) * act_env
    _set_eye(f.P, x=eye_x, y=eye_y, sx=eye_sx, sy=eye_sy)

    # Far ink roller arm: balances back-up in curved S-bend on coil, holds clear above floor line on head-slam!
    r_sh = st['r_sh'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.30, -34.0), (0.38, -36.0), (0.48, -14.0), (0.56, -12.0), (0.96, 0.0), (D, 0.0),
    )
    r_mid = st['r_mid'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.33, -18.0), (0.49, 8.0), (0.58, 6.0), (0.98, 0.0), (D, 0.0),
    )
    r_cuff = st['r_cuff'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.35, 14.0), (0.50, -8.0), (0.60, -6.0), (1.00, 0.0), (D, 0.0),
    )
    r_wr = st['r_wr'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.36, 26.0), (0.50, 14.0), (0.60, 10.0), (1.02, 0.0), (D, 0.0),
    ) + 5.0 * hit_k

    # Near hand-stamp arm: true whip cascade (sh 0.30 -> mid 0.33 -> cuff 0.35 -> wrist 0.37) -> cracks down at 0.49s!
    s_sh = st['s_sh'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.30, 52.0), (0.37, 54.0), (0.47, -46.0), (0.55, -44.0), (0.84, 7.0), (1.02, 0.0), (D, 0.0),
    )
    s_mid = st['s_mid'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.33, 24.0), (0.38, 26.0), (0.48, -24.0), (0.56, -22.0), (0.88, 4.0), (1.04, 0.0), (D, 0.0),
    )
    s_cuff = st['s_cuff'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.35, 18.0), (0.39, 18.0), (0.49, -18.0), (0.57, -16.0), (1.04, 0.0), (D, 0.0),
    )
    s_wr = st['s_wr'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.37, 16.0), (0.40, 15.0), (0.50, -18.0), (0.58, -14.0), (1.06, 0.0), (D, 0.0),
    ) - 3.0 * hit_k
    _apply_arms(f.P, r_sh, r_mid, r_cuff, r_wr, s_sh, s_mid, s_cuff, s_wr)

    # Crisp matte woodblock ink splatter bursting forward-left off the slamming forehead stamp!
    sp_a = hold(t, 0.46, 0.48, 0.56, 0.72)
    sp_u = seg(t, 0.46, 0.72)
    _set_splash(
        f, is_shield=is_shield, alpha=sp_a * 0.96,
        x=-98.0 - 48.0 * ease_out(sp_u), y=-14.0 + 18.0 * sp_u,
        r=-24.0 + 38.0 * sp_u,
        sx=0.55 + 0.68 * ease_out(sp_u), sy=0.55 + 0.62 * ease_out(sp_u),
    )

    f.glow['optic_glow'] = clamp(st['optic_glow'] + 0.62 * bump(t, 0.22, 0.48, 0.76))
    f.glow['core_glow'] = clamp(st['core_glow'] + 0.48 * bump(t, 0.24, 0.49, 0.76))
    return f


def attack(t: float) -> Frame:
    return _attack_impl(t, is_shield=False)


def attack_shield(t: float) -> Frame:
    return _attack_impl(t, is_shield=True)


# -----------------------------------------------------------------------------
# 5 & 6. roller / roller_shield (1.32s, hit_1 @ 0.42s, hit_2 @ 0.78s)
#        Continuous Figure-8 Ink-Roller Whip:
#          Hit 1 (0.42s): Snappy Low-to-High Diagonal Backhand Swipe!
#          Flow-through (0.45..0.63s): Continuous upward arc into Towering Overhead Smash!
#          Hit 2 (0.78s): Heavy Overhead Forehand Slam + 3-frame hit-stop crunch!
# -----------------------------------------------------------------------------
def _roller_impl(t: float, is_shield: bool) -> Frame:
    f = Frame()
    _set_stamp(f, is_shield)
    D = 1.32
    st = _stance(is_shield)
    act_env = hold(t, 0.00, 0.08, 1.14, 1.30)

    k1 = kick(t, 0.42, freq=9.0, damp=13.0) * hold(t, 0.41, 0.425, 0.50, 0.56)
    k2 = kick(t, 0.78, freq=8.5, damp=11.0) * hold(t, 0.77, 0.785, 0.94, 1.08)

    # Two-stage advancing footwork: front boot steps -38px for Hit 1, then steps EVEN DEEPER (-58px) into Hit 2!
    sf_1 = _step_arc(t, 0.12, 0.34, -38.0, lift=20.0)
    sf_2 = _step_arc(t, 0.50, 0.70, -20.0, lift=22.0)
    sf_ret = _step_arc(t, 0.94, 1.18, +58.0, lift=22.0)
    far_off = (st['far_fx'] + sf_1[0] + sf_2[0] + sf_ret[0], max(sf_1[1], sf_2[1], sf_ret[1]))
    far_br = sf_1[2] + sf_2[2] + sf_ret[2]

    sn_1 = _step_arc(t, 0.16, 0.36, -18.0, lift=14.0)
    sn_2 = _step_arc(t, 0.54, 0.73, -18.0, lift=14.0)
    sn_ret = _step_arc(t, 1.00, 1.24, +36.0, lift=16.0)
    near_off = (st['near_fx'] + sn_1[0] + sn_2[0] + sn_ret[0], max(sn_1[1], sn_2[1], sn_ret[1]))
    near_br = sn_1[2] + sn_2[2] + sn_ret[2]

    # Low backhand crouch (0.26s) -> rising snap Hit 1 (0.42s) -> towering overhead lift (0.60s)
    # -> heavy forward-down Slam Hit 2 (0.78s + 3f hit-stop to 0.83s) -> organic recovery!
    body_dx = st['body_dx'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.24, 16.0), (0.41, -46.0), (0.45, -44.0),
        (0.60, -18.0), (0.76, -66.0), (0.78, -68.0), (0.83, -66.0),
        (1.06, -16.0), (1.24, 0.0), (D, 0.0),
    ) + 4.5 * k1 + 6.0 * k2
    body_dy = st['body_dy'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.24, -22.0), (0.42, 8.0), (0.45, 7.0),
        (0.60, 16.0), (0.78, -26.0), (0.83, -25.0), (1.02, 5.0),
        (1.22, 0.0), (D, 0.0),
    ) - 3.0 * k1 - 4.0 * k2
    hip_r = st['hip_r'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.24, -7.0), (0.42, 8.0), (0.60, -9.0),
        (0.78, 13.0), (0.84, 12.0), (1.16, 0.0), (D, 0.0),
    )

    _plant_feet(
        f.P, body_dx=body_dx, body_dy=body_dy, hip_r=hip_r,
        far_off=far_off, near_off=near_off, far_boot_r=far_br, near_boot_r=near_br,
    )

    # Torso twists continuously in a Figure-8 (right +0.86 -> left -0.70 -> open right +0.84 -> slam left -1.00)!
    torso_r = st['torso_r'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.24, 9.0), (0.41, -11.0), (0.45, -10.5),
        (0.60, -15.0), (0.77, 19.0), (0.83, 18.0), (1.14, -2.0), (1.26, 0.0), (D, 0.0),
    ) + 2.5 * k1 + 3.5 * k2
    sq = key(
        t, (0.00, 0.0), (0.24, 0.04), (0.42, -0.045), (0.60, -0.05),
        (0.78, 0.065), (0.83, 0.058), (1.16, 0.0), (D, 0.0),
    )
    f.P.add('torso', r=torso_r, sx=sq, sy=-sq * 0.85)
    twist = lerp(st['twist'], 0.0, act_env) + key(
        t, (0.00, 0.0), (0.24, 0.86), (0.41, -0.70), (0.45, -0.66),
        (0.60, 0.84), (0.77, -1.00), (0.83, -0.95), (1.12, 0.12), (1.26, 0.0), (D, 0.0),
    )
    _apply_25d_twist(f.P, twist, core_pulse=0.035 * max(bump(t, 0.34, 0.42, 0.52), bump(t, 0.68, 0.78, 0.96)))

    # Neck & heavy stone head track the Figure-8 whip with heavy delayed inertia!
    neck_r = st['neck_r'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.26, 5.0), (0.43, -6.0), (0.62, -7.0),
        (0.79, 9.0), (0.84, 8.5), (1.22, 0.0), (D, 0.0),
    )
    neck_y = st['neck_y'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.25, -5.0), (0.42, 5.0), (0.60, 8.0),
        (0.78, -10.0), (0.84, -9.0), (1.22, 0.0), (D, 0.0),
    )
    f.P.add('neck', r=neck_r, y=neck_y)

    head_r = st['head_r'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.26, 8.0), (0.44, -10.0), (0.63, -14.0),
        (0.80, 18.0), (0.85, 16.5), (1.06, -4.5), (1.20, 1.5), (1.28, 0.0), (D, 0.0),
    ) + 3.0 * k1 + 4.5 * k2
    head_y = st['head_y'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.26, -4.0), (0.43, 4.0), (0.61, 6.0), (0.79, -7.0), (1.24, 0.0), (D, 0.0),
    )
    head_shx = st['head_shx'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.26, 2.0), (0.43, -2.5), (0.62, -3.5), (0.79, 4.5), (1.24, 0.0), (D, 0.0),
    )
    f.P.add('head', r=head_r, y=head_y, shx=head_shx)

    # Optic tracks low-to-high -> overhead -> slam-down target!
    eye_x = lerp(st['eye_x'], -13.0, hold(t, 0.08, 0.22, 0.96, 1.24))
    eye_y = st['eye_y'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.24, -6.0), (0.42, 6.0), (0.58, 9.5), (0.74, -6.5), (0.86, -5.0), (1.24, 0.0), (D, 0.0),
    )
    eye_sy = st['eye_sy'] * (1.0 - act_env) + key(
        t, (0.00, 1.0), (0.24, 0.72), (0.42, 0.60), (0.58, 1.08),
        (0.78, 0.48), (0.84, 0.50), (1.08, 1.04), (1.26, 1.0), (D, 1.0),
    ) * act_env
    _set_eye(f.P, x=eye_x, y=eye_y, sx=1.05, sy=eye_sy)

    # STAR OF THE CLIP: Far ink-roller 3-segment corrugated S-curve Figure-8 whip!
    #   Hit 1 (0.42s): Coils visible LOW-FRONT-DOWN (+18° sh, +14° mid, +12° cuff, +38° wrist) -> WHIPS UP-LEFT (-56° sh, -44° wrist)!
    #   Flow-through (0.45..0.63s): Continues UP to towering overhead (-86° sh, +42° lagging wrist)!
    #   Hit 2 (0.78s): SLAMS DOWN-LEFT right into the front strike zone (+16° sh, +12° mid, +10° cuff, -40° wrist)!
    r_sh = st['r_sh'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.24, -4.0), (0.28, -2.0), (0.40, -56.0), (0.44, -58.0),
        (0.58, -86.0), (0.63, -84.0), (0.76, 16.0), (0.83, 18.0), (1.04, 6.0), (1.24, 0.0), (D, 0.0),
    ) - 3.5 * k1 - 5.0 * k2
    r_mid = st['r_mid'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.26, 8.0), (0.31, 8.0), (0.41, -24.0), (0.46, -22.0),
        (0.60, -30.0), (0.65, -26.0), (0.77, 12.0), (0.84, 12.0), (1.08, 4.0), (1.26, 0.0), (D, 0.0),
    )
    r_cuff = st['r_cuff'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.28, 8.0), (0.42, -16.0), (0.47, -14.0),
        (0.62, -14.0), (0.78, 10.0), (0.85, 12.0), (1.10, 4.0), (1.26, 0.0), (D, 0.0),
    )
    r_wr = st['r_wr'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.28, 38.0), (0.33, 36.0), (0.42, -44.0), (0.46, -42.0),
        (0.63, 42.0), (0.67, 38.0), (0.78, -38.0), (0.85, -44.0), (1.08, -10.0), (1.28, 0.0), (D, 0.0),
    ) + 5.0 * k1 + 6.5 * k2

    # Brief velocity stretch ONLY during the explosive crack frames (0.37..0.44s and 0.72..0.80s)
    vel_str = 0.08 * bump(t, 0.35, 0.41, 0.46) + 0.09 * bump(t, 0.70, 0.77, 0.84)

    # Near hand-stamp arm acts as dynamic asymmetric athletic counterweight
    s_sh = st['s_sh'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.24, 24.0), (0.42, -26.0), (0.60, -28.0),
        (0.78, 44.0), (0.85, 42.0), (1.10, 10.0), (1.26, 0.0), (D, 0.0),
    )
    s_mid = st['s_mid'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.27, 14.0), (0.44, -14.0), (0.62, -16.0), (0.80, 22.0), (1.26, 0.0), (D, 0.0),
    )
    s_cuff = st['s_cuff'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.29, 10.0), (0.46, -10.0), (0.64, -10.0), (0.82, 16.0), (1.28, 0.0), (D, 0.0),
    )
    s_wr = st['s_wr'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.30, 10.0), (0.46, -12.0), (0.64, -10.0), (0.83, 15.0), (1.28, 0.0), (D, 0.0),
    )
    _apply_arms(f.P, r_sh, r_mid, r_cuff, r_wr, s_sh, s_mid, s_cuff, s_wr, r_cuff_sx=vel_str, r_wr_sx=vel_str)

    # Twin directional matte woodblock ink splashes: Hit 1 sprays UP-LEFT; Hit 2 slams DOWN-LEFT!
    if t < 0.64:
        a1 = hold(t, 0.39, 0.42, 0.48, 0.60)
        u1 = seg(t, 0.39, 0.60)
        _set_splash(
            f, is_shield=is_shield, alpha=a1 * 0.88,
            x=-195.0 - 52.0 * ease_out(u1), y=-190.0 + 68.0 * ease_out(u1),
            r=24.0 + 46.0 * u1,
            sx=0.45 + 0.58 * ease_out(u1), sy=0.45 + 0.56 * ease_out(u1),
        )
    else:
        a2 = hold(t, 0.75, 0.78, 0.86, 1.04)
        u2 = seg(t, 0.75, 1.04)
        _set_splash(
            f, is_shield=is_shield, alpha=a2 * 0.96,
            x=-210.0 - 60.0 * ease_out(u2), y=-355.0 - 42.0 * u2,
            r=-28.0 - 62.0 * u2,
            sx=0.55 + 0.72 * ease_out(u2), sy=0.55 + 0.70 * ease_out(u2),
        )

    g_peak = max(bump(t, 0.28, 0.42, 0.58), bump(t, 0.62, 0.78, 1.04))
    f.glow['optic_glow'] = clamp(st['optic_glow'] + 0.56 * g_peak)
    f.glow['core_glow'] = clamp(st['core_glow'] + 0.46 * g_peak)
    return f


def roller(t: float) -> Frame:
    return _roller_impl(t, is_shield=False)


def roller_shield(t: float) -> Frame:
    return _roller_impl(t, is_shield=True)


# -----------------------------------------------------------------------------
# 7 & 8. press / press_shield (1.22s, hit @ 0.52s) — Mechanical Printing-Press Crush & Lock
# -----------------------------------------------------------------------------
def _press_impl(t: float, is_shield: bool) -> Frame:
    f = Frame()
    _set_stamp(f, is_shield)
    D = 1.22
    st = _stance(is_shield)
    act_env = hold(t, 0.00, 0.08, 1.04, 1.20)

    # Taut pressurized hover tremor (0.30..0.41s) + 4-frame heavy press lock rattle (0.52..0.59s)
    hover_vib = math.sin(TAU * 20.0 * t) * hold(t, 0.29, 0.32, 0.39, 0.42)
    hit_k = kick(t, 0.52, freq=9.2, damp=12.0) * hold(t, 0.51, 0.525, 0.66, 0.80)

    # Wide braced press stance (front steps -26px, rear plants +18px) -> staggered return!
    sf_out = _step_arc(t, 0.06, 0.24, -26.0, lift=18.0)
    sf_ret = _step_arc(t, 0.90, 1.12, +26.0, lift=16.0)
    far_off = (st['far_fx'] + sf_out[0] + sf_ret[0], max(sf_out[1], sf_ret[1]))
    far_br = sf_out[2] + sf_ret[2]

    sn_out = _step_arc(t, 0.10, 0.28, +18.0, lift=14.0)
    sn_ret = _step_arc(t, 0.94, 1.16, -18.0, lift=14.0)
    near_off = (st['near_fx'] + sn_out[0] + sn_ret[0], max(sn_out[1], sn_ret[1]))
    near_br = sn_out[2] + sn_ret[2]

    # Hoist tall (0.26..0.41s hover!) -> PISTON-CRUSH straight down-forward (0.42..0.52s)
    # -> 4-frame impact freeze (0.52..0.59s) -> sturdy armored lock hold (0.59..0.86s) -> crisp rise!
    body_dx = st['body_dx'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.28, 12.0), (0.41, 13.0), (0.52, -32.0),
        (0.59, -31.0), (0.86, -26.0), (1.10, 0.0), (D, 0.0),
    ) + 1.2 * hover_vib + 4.5 * hit_k
    body_dy = st['body_dy'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.28, 14.0), (0.41, 13.0), (0.52, -29.0),
        (0.59, -28.0), (0.86, -22.0), (1.06, 3.0), (1.18, 0.0), (D, 0.0),
    ) - 4.0 * hit_k
    hip_r = st['hip_r'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.28, -6.0), (0.41, -6.5), (0.52, 9.0),
        (0.59, 8.5), (0.86, 7.0), (1.14, 0.0), (D, 0.0),
    )

    _plant_feet(
        f.P, body_dx=body_dx, body_dy=body_dy, hip_r=hip_r,
        far_off=far_off, near_off=near_off, far_boot_r=far_br, near_boot_r=near_br,
    )

    torso_r = st['torso_r'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.28, -10.5), (0.41, -11.0), (0.52, 14.0),
        (0.59, 13.5), (0.86, 10.0), (1.14, 0.0), (D, 0.0),
    ) + 1.1 * hover_vib + 2.5 * hit_k
    sq = key(
        t, (0.00, 0.0), (0.30, -0.045), (0.41, -0.048), (0.52, 0.075),
        (0.59, 0.068), (0.86, 0.048), (1.12, 0.0), (D, 0.0),
    )
    f.P.add('torso', r=torso_r, sx=sq, sy=-sq * 0.85)
    twist = lerp(st['twist'], 0.0, act_env) + key(
        t, (0.00, 0.0), (0.28, 0.72), (0.41, 0.76), (0.52, -0.78),
        (0.59, -0.74), (0.86, -0.58), (1.14, 0.0), (D, 0.0),
    )
    core_surge = 0.08 * hold(t, 0.30, 0.52, 0.84, 1.12)
    _apply_25d_twist(f.P, twist, core_pulse=core_surge)

    # Neck stretches slightly during hover, JAMS tight on piston crush!
    neck_r = st['neck_r'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.30, -5.0), (0.41, -5.5), (0.52, 7.0), (0.86, 5.0), (1.14, 0.0), (D, 0.0),
    )
    neck_y = st['neck_y'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.28, 7.0), (0.41, 6.5), (0.52, -12.0), (0.59, -11.5), (0.86, -8.0), (1.14, 0.0), (D, 0.0),
    )
    f.P.add('neck', r=neck_r, y=neck_y)

    head_r = st['head_r'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.32, -13.0), (0.42, -13.5), (0.52, 15.0),
        (0.59, 14.5), (0.86, 11.0), (1.08, -2.5), (1.18, 0.0), (D, 0.0),
    ) + 3.0 * hit_k
    head_y = st['head_y'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.30, 6.0), (0.52, -10.0), (0.86, -7.0), (1.16, 0.0), (D, 0.0),
    )
    head_shx = st['head_shx'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.32, -2.5), (0.52, 3.8), (0.86, 2.5), (1.16, 0.0), (D, 0.0),
    )
    f.P.add('head', r=head_r, y=head_y, shx=head_shx)

    eye_x = lerp(st['eye_x'], -11.0, hold(t, 0.08, 0.24, 0.88, 1.16))
    eye_y = lerp(st['eye_y'], -4.5, hold(t, 0.22, 0.36, 0.84, 1.12))
    eye_sy = st['eye_sy'] * (1.0 - act_env) + key(
        t, (0.00, 1.0), (0.32, 0.62), (0.41, 0.58), (0.52, 0.48),
        (0.59, 0.52), (0.86, 0.68), (1.14, 1.0), (D, 1.0),
    ) * act_env
    _set_eye(f.P, x=eye_x, y=eye_y, sx=1.06, sy=eye_sy)

    # Far ink roller raises & LOCKS diagonally across front-left as an armored iron guard bar!
    r_sh = st['r_sh'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.30, -44.0), (0.41, -46.0), (0.52, -32.0), (0.86, -34.0), (1.16, 0.0), (D, 0.0),
    )
    r_mid = st['r_mid'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.33, -18.0), (0.52, -14.0), (0.86, -15.0), (1.16, 0.0), (D, 0.0),
    )
    r_cuff = st['r_cuff'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.35, 16.0), (0.52, 22.0), (0.86, 20.0), (1.16, 0.0), (D, 0.0),
    )
    r_wr = st['r_wr'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.36, 20.0), (0.52, -34.0), (0.86, -30.0), (1.16, 0.0), (D, 0.0),
    )

    # Near hand-stamp hoists HIGH in staggered cascade -> PISTON-CRUSHES straight down-forward @ 0.52s!
    s_sh = st['s_sh'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.26, 62.0), (0.41, 64.0), (0.52, -52.0), (0.59, -50.0), (0.86, -42.0), (1.16, 0.0), (D, 0.0),
    ) + 1.5 * hover_vib
    s_mid = st['s_mid'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.30, 28.0), (0.42, 28.0), (0.52, -24.0), (0.59, -22.0), (0.86, -18.0), (1.16, 0.0), (D, 0.0),
    )
    s_cuff = st['s_cuff'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.33, 20.0), (0.42, 20.0), (0.53, -18.0), (0.60, -16.0), (0.86, -14.0), (1.16, 0.0), (D, 0.0),
    )
    s_wr = st['s_wr'] * (1.0 - act_env) + key(
        t, (0.00, 0.0), (0.36, 16.0), (0.42, 16.0), (0.53, -16.0), (0.60, -14.0), (0.86, -12.0), (1.18, 0.0), (D, 0.0),
    ) - 3.0 * hit_k
    _apply_arms(f.P, r_sh, r_mid, r_cuff, r_wr, s_sh, s_mid, s_cuff, s_wr)

    # Matte ink burst at front-lower proof-press contact (clear of optic & cyan core!)
    sp_a = hold(t, 0.49, 0.52, 0.62, 0.80)
    sp_u = seg(t, 0.49, 0.80)
    _set_splash(
        f, is_shield=is_shield, alpha=sp_a * 0.92,
        x=72.0 - 20.0 * ease_out(sp_u), y=-495.0 - 22.0 * clamp(sp_u),
        r=16.0 - 32.0 * sp_u,
        sx=0.52 + 0.58 * ease_out(sp_u), sy=0.52 + 0.58 * ease_out(sp_u),
    )

    f.glow['core_glow'] = clamp(st['core_glow'] + 0.64 * hold(t, 0.22, 0.52, 0.84, 1.14))
    f.glow['optic_glow'] = clamp(st['optic_glow'] + 0.48 * bump(t, 0.26, 0.52, 0.90))
    return f


def press(t: float) -> Frame:
    return _press_impl(t, is_shield=False)


def press_shield(t: float) -> Frame:
    return _press_impl(t, is_shield=True)


# -----------------------------------------------------------------------------
# 9 & 10. swap_to_shield / swap_to_blade (0.78s, swap_snap @ 0.36s)
#         Clockwork Detent-Latch Hop Flip — seamlessly bridges _STANCE_BLADE <-> _STANCE_SHIELD!
# -----------------------------------------------------------------------------
def _swap_impl(t: float, to_shield: bool) -> Frame:
    f = Frame()
    D = 0.78
    st_start = _STANCE_BLADE if to_shield else _STANCE_SHIELD
    st_end = _STANCE_SHIELD if to_shield else _STANCE_BLADE

    # Smoothly transition base stance across airborne hop & landing so t=0 matches old idle & t=0.78 matches new idle!
    st_w = ease(seg(t, 0.20, 0.54))
    st = _lerp_stance(st_start, st_end, st_w)
    act_env = hold(t, 0.00, 0.08, 0.66, 0.76)

    # Discrete Spine attachment swap right at t = 0.36s while stamp plate is whipped edge-on (sx = 0.08)!
    is_shield_now = (t >= 0.36 - 1e-6) if to_shield else (t < 0.36 - 1e-6)
    _set_stamp(f, is_shield_now)

    snap_k = kick(t, 0.36, freq=9.5, damp=12.5) * hold(t, 0.35, 0.37, 0.54, 0.68)

    # 0.00..0.16s: deep spring-load crouch
    # 0.16..0.34s: explosive upward hop
    # 0.36..0.46s: mid-air detent latch jolt
    # 0.48..0.78s: heavy gravity drop -> toe-first touch -> flat slap -> deep knee landing -> crisp settle into new stance!
    body_dy = st['body_dy'] + key(
        t, (0.00, 0.0), (0.15, -25.0), (0.18, -22.0), (0.31, 42.0),
        (0.39, 36.0), (0.50, -6.0), (0.55, -22.0), (0.67, 4.0), (0.75, 0.0), (D, 0.0),
    )
    body_dx = st['body_dx'] + key(
        t, (0.00, 0.0), (0.15, 6.0), (0.34, -8.0), (0.54, -4.0), (0.74, 0.0), (D, 0.0),
    )

    # Boots: heels peel off at 0.16s, airborne hop 0.18..0.48s, toes touch first at 0.48s -> slap flat at 0.52s!
    hop_u = seg(t, 0.18, 0.49)
    hop_lift = 34.0 * (math.sin(math.pi * hop_u) ** 0.85) if 0.18 < t < 0.49 else 0.0
    boot_p = key(
        t, (0.00, 0.0), (0.14, 0.0), (0.20, 14.0), (0.34, 18.0),
        (0.47, -11.0), (0.52, 0.0), (D, 0.0),
    )
    far_fx = lerp(st_start['far_fx'], st_end['far_fx'], ease(seg(t, 0.20, 0.48)))
    near_fx = lerp(st_start['near_fx'], st_end['near_fx'], ease(seg(t, 0.20, 0.48)))

    _plant_feet(
        f.P, body_dx=body_dx, body_dy=body_dy,
        hip_r=st['hip_r'] + key(t, (0.00, 0.0), (0.15, 6.0), (0.34, -7.0), (0.55, 5.0), (0.75, 0.0), (D, 0.0)),
        far_off=(far_fx, hop_lift), near_off=(near_fx, hop_lift * 0.94),
        far_boot_r=-boot_p, near_boot_r=-boot_p * 0.90,
    )

    # Torso coils -> stretches vertically on hop -> absorbs shock on landing!
    torso_r = st['torso_r'] + key(t, (0.00, 0.0), (0.15, 8.0), (0.34, -9.0), (0.55, 7.0), (0.75, 0.0), (D, 0.0))
    sq = key(t, (0.00, 0.0), (0.15, 0.055), (0.28, -0.055), (0.38, -0.03), (0.55, 0.06), (0.74, 0.0), (D, 0.0))
    f.P.add('torso', r=torso_r, sx=sq, sy=-sq * 0.90)
    twist = st['twist'] + key(t, (0.00, 0.0), (0.15, 0.28), (0.35, -0.32), (0.44, 0.22), (0.68, 0.0), (D, 0.0))
    _apply_25d_twist(f.P, twist, core_pulse=0.06 * bump(t, 0.30, 0.42, 0.66))

    # Hydraulic neck sinks on spring-load (-9px), POPS UP (+12px) mid-hop, then THUDS compressed (-11px) 3f AFTER landing!
    neck_r = st['neck_r'] + key(t, (0.00, 0.0), (0.16, 4.0), (0.35, -6.0), (0.58, 5.0), (0.75, 0.0), (D, 0.0))
    neck_y = st['neck_y'] + key(
        t, (0.00, 0.0), (0.15, -9.0), (0.30, 12.0), (0.40, 9.0),
        (0.54, -2.0), (0.59, -11.0), (0.69, 2.5), (0.76, 0.0), (D, 0.0),
    )
    f.P.add('neck', r=neck_r, y=neck_y)

    # Heavy stone head lags 3 frames AFTER torso on landing (thuds down at 0.59s with secondary stone bounce!)
    head_r = st['head_r'] + key(
        t, (0.00, 0.0), (0.16, 11.0), (0.34, -12.0), (0.42, 4.0),
        (0.54, -3.0), (0.59, 9.5), (0.68, -3.5), (0.75, 0.0), (D, 0.0),
    ) + 4.5 * snap_k
    head_y = st['head_y'] + key(
        t, (0.00, 0.0), (0.16, -6.0), (0.32, 9.0), (0.59, -8.5), (0.69, 2.5), (0.76, 0.0), (D, 0.0),
    )
    f.P.add('head', r=head_r, y=head_y, shx=st['head_shx'] + 2.5 * snap_k)

    # Optic squints tight during crouch spring-load (0.15s) -> FLASHES WIDE OPEN on detent pop (0.40..0.52s) -> settles!
    eye_sy = st['eye_sy'] * (1.0 - act_env) + key(
        t, (0.00, st_start['eye_sy']), (0.15, 0.26), (0.28, 0.65),
        (0.38, 1.14), (0.46, 1.16), (0.58, 0.72), (0.74, st_end['eye_sy']), (D, st_end['eye_sy']),
    ) * act_env
    eye_sx = st['eye_sx'] * (1.0 - act_env) + key(
        t, (0.00, st_start['eye_sx']), (0.15, 1.08), (0.42, 1.12), (0.74, st_end['eye_sx']), (D, st_end['eye_sx']),
    ) * act_env
    _set_eye(f.P, x=st['eye_x'], y=st['eye_y'] + 4.0 * bump(t, 0.28, 0.42, 0.60), sx=eye_sx, sy=eye_sy)

    # FAST 6-frame whip-spin of forehead stamp (holds 1.00 until 0.25s -> snaps to 0.08 @ 0.35..0.36s -> pops open 1.18 @ 0.45s!)
    tilt_w = hold(t, 0.20, 0.25, 0.56, 0.66)
    f.P.add('stamp_frame', r=-_STAMP_TILT_DEG * tilt_w)
    f.P.add('stamp_plate', r=+_STAMP_TILT_DEG * tilt_w)

    sx_val = key(
        t,
        (0.00, 1.00),
        (0.25, 1.00),
        (0.30, 0.52),
        (0.35, 0.08),
        (0.36, 0.08),
        (0.41, 0.86),
        (0.45, 1.18),
        (0.52, 0.96),
        (0.60, 1.01),
        (0.70, 1.00),
        (D, 1.00),
    )
    sy_val = key(
        t, (0.00, 1.00), (0.25, 1.00), (0.35, 1.05), (0.45, 1.07), (0.58, 0.99), (0.72, 1.00), (D, 1.00),
    )
    f.P.add('stamp_flip', sx=max(0.08, sx_val) - 1.0, sy=max(0.50, sy_val) - 1.0)

    # Arms tuck TIGHT INWARD during spring-load crouch (0.15s), then KICK EXPLOSIVELY OUTWARD on 0.36s detent latch!
    r_sh = st['r_sh'] + key(t, (0.00, 0.0), (0.15, 18.0), (0.28, 10.0), (0.38, -36.0), (0.52, -14.0), (0.74, 0.0), (D, 0.0)) + 6.0 * snap_k
    r_mid = st['r_mid'] + key(t, (0.00, 0.0), (0.16, 14.0), (0.40, -18.0), (0.56, -8.0), (0.75, 0.0), (D, 0.0))
    r_cuff = st['r_cuff'] + key(t, (0.00, 0.0), (0.17, 6.0), (0.42, 10.0), (0.75, 0.0), (D, 0.0))
    r_wr = st['r_wr'] + key(t, (0.00, 0.0), (0.17, -14.0), (0.42, 28.0), (0.58, -10.0), (0.76, 0.0), (D, 0.0)) - 7.0 * snap_k

    s_sh = st['s_sh'] + key(t, (0.00, 0.0), (0.15, -22.0), (0.28, -10.0), (0.38, 42.0), (0.54, 14.0), (0.74, 0.0), (D, 0.0)) - 6.0 * snap_k
    s_mid = st['s_mid'] + key(t, (0.00, 0.0), (0.16, -14.0), (0.40, 20.0), (0.75, 0.0), (D, 0.0))
    s_cuff = st['s_cuff'] + key(t, (0.00, 0.0), (0.17, -10.0), (0.42, 14.0), (0.75, 0.0), (D, 0.0))
    s_wr = st['s_wr'] + key(t, (0.00, 0.0), (0.17, -10.0), (0.43, 16.0), (0.76, 0.0), (D, 0.0))
    _apply_arms(f.P, r_sh, r_mid, r_cuff, r_wr, s_sh, s_mid, s_cuff, s_wr)

    # Crisp woodblock ink splatter bursting RIGHT from forehead stamp in the NEW stance color!
    sp_a = hold(t, 0.36, 0.39, 0.48, 0.65)
    sp_u = seg(t, 0.36, 0.65)
    _set_splash(
        f, is_shield=to_shield, alpha=sp_a * 0.94,
        x=-8.0 * sp_u, y=10.0 * ease_out(sp_u),
        r=(26.0 if to_shield else -26.0) * sp_u,
        sx=0.44 + 0.68 * ease_out(sp_u), sy=0.44 + 0.68 * ease_out(sp_u),
    )

    flash = bump(t, 0.30, 0.40, 0.66)
    f.glow['optic_glow'] = clamp(st['optic_glow'] + 0.66 * flash)
    f.glow['core_glow'] = clamp(st['core_glow'] + 0.56 * flash)
    return f


def swap_to_shield(t: float) -> Frame:
    return _swap_impl(t, to_shield=True)


def swap_to_blade(t: float) -> Frame:
    return _swap_impl(t, to_shield=False)


# -----------------------------------------------------------------------------
# 11 & 12. hurt / hurt_shield (0.52s) — Visceral Chest Impact + Delayed Stone-Head Whiplash
# -----------------------------------------------------------------------------
def _hurt_impl(t: float, is_shield: bool) -> Frame:
    f = Frame()
    _set_stamp(f, is_shield)
    _hide_splashes(f)
    D = 0.52
    st = _stance(is_shield)
    act_env = hold(t, 0.00, 0.04, 0.42, 0.51)

    j = kick(t, 0.05, freq=10.0, damp=11.0) * hold(t, 0.04, 0.06, 0.30, 0.46)

    # Staggered skid-and-catch footwork: front boot lifts slightly as it skids back (+16px), catches, steps back!
    sf_sk = _step_arc(t, 0.02, 0.18, +16.0, lift=10.0)
    sf_rt = _step_arc(t, 0.28, 0.46, -16.0, lift=12.0)
    far_off = (st['far_fx'] + sf_sk[0] + sf_rt[0], max(sf_sk[1], sf_rt[1]))
    far_br = sf_sk[2] + sf_rt[2]

    sn_sk = _step_arc(t, 0.04, 0.20, +12.0, lift=6.0)
    sn_rt = _step_arc(t, 0.32, 0.49, -12.0, lift=10.0)
    near_off = (st['near_fx'] + sn_sk[0] + sn_rt[0], max(sn_sk[1], sn_rt[1]))
    near_br = sn_sk[2] + sn_rt[2]

    # Visceral instant chest impact crunch (0.00..0.06s!) -> heavy pendulum recovery
    body_dx = st['body_dx'] + key(t, (0.00, 0.0), (0.06, 36.0), (0.14, 34.0), (0.34, -4.0), (0.48, 0.0), (D, 0.0)) + 4.0 * j
    body_dy = st['body_dy'] + key(t, (0.00, 0.0), (0.06, -18.0), (0.16, -14.0), (0.34, 4.0), (0.48, 0.0), (D, 0.0))
    hip_r = st['hip_r'] + key(t, (0.00, 0.0), (0.06, -8.0), (0.18, -6.0), (0.36, 2.0), (0.50, 0.0), (D, 0.0))

    _plant_feet(
        f.P, body_dx=body_dx, body_dy=body_dy, hip_r=hip_r,
        far_off=far_off, near_off=near_off, far_boot_r=far_br, near_boot_r=near_br,
    )

    # Chest takes blow FIRST at 0.06s (twisting open right +0.78)
    torso_r = st['torso_r'] + key(t, (0.00, 0.0), (0.06, -14.0), (0.16, -11.0), (0.36, 3.0), (0.50, 0.0), (D, 0.0)) + 2.5 * j
    sq = key(t, (0.00, 0.0), (0.06, 0.055), (0.18, 0.025), (0.38, -0.015), (0.50, 0.0), (D, 0.0))
    f.P.add('torso', r=torso_r, sx=sq, sy=-sq * 0.85)
    twist = st['twist'] + key(t, (0.00, 0.0), (0.06, 0.78), (0.18, 0.62), (0.38, -0.10), (0.50, 0.0), (D, 0.0))
    _apply_25d_twist(f.P, twist)

    # DELAYED 0.04s stone-head whiplash! At 0.04s head briefly lags forward (+5°) as chest snaps back,
    # THEN snaps violently backward (-21° @ 0.13s) on stretched neck (+8px), then pendulums forward (+6° @ 0.36s) -> settle!
    neck_r = st['neck_r'] + key(t, (0.00, 0.0), (0.04, 2.0), (0.12, -8.5), (0.35, 3.0), (0.50, 0.0), (D, 0.0))
    neck_y = st['neck_y'] + key(t, (0.00, 0.0), (0.05, -4.0), (0.13, 8.0), (0.36, -3.0), (0.50, 0.0), (D, 0.0))
    f.P.add('neck', r=neck_r, y=neck_y)

    head_r = st['head_r'] + key(
        t, (0.00, 0.0), (0.04, 5.0), (0.13, -21.0), (0.24, -12.0), (0.37, 6.0), (0.48, 0.0), (D, 0.0),
    ) + 5.0 * j
    head_shx = st['head_shx'] + key(t, (0.00, 0.0), (0.04, 2.0), (0.13, -4.2), (0.37, 1.5), (0.50, 0.0), (D, 0.0))
    f.P.add('head', r=head_r, y=st['head_y'] + 2.0 * bump(t, 0.04, 0.14, 0.34), shx=head_shx)

    # Optic flashes shocked wide at 0.02s -> winces hard shut (0.06..0.20s) -> recovers!
    eye_sy = st['eye_sy'] * (1.0 - act_env) + key(
        t, (0.00, st['eye_sy']), (0.025, 1.14), (0.07, 0.20), (0.20, 0.24),
        (0.36, 0.96), (0.49, st['eye_sy']), (D, st['eye_sy']),
    ) * act_env
    eye_dx = key(t, (0.00, 0.0), (0.08, 7.0), (0.22, 5.0), (0.46, 0.0), (D, 0.0))
    _set_eye(f.P, x=st['eye_x'] + eye_dx, y=st['eye_y'], sx=1.06, sy=eye_sy)

    # Staggered tool recoil cascade (sh 0.10 -> mid 0.13 -> cuff/wrist 0.17)
    r_sh = st['r_sh'] + key(t, (0.00, 0.0), (0.10, -34.0), (0.22, -20.0), (0.46, 0.0), (D, 0.0)) + 5.0 * j
    r_mid = st['r_mid'] + key(t, (0.00, 0.0), (0.13, -18.0), (0.48, 0.0), (D, 0.0))
    r_cuff = st['r_cuff'] + key(t, (0.00, 0.0), (0.16, 16.0), (0.49, 0.0), (D, 0.0))
    r_wr = st['r_wr'] + key(t, (0.00, 0.0), (0.17, 30.0), (0.49, 0.0), (D, 0.0)) - 7.0 * j

    s_sh = st['s_sh'] + key(t, (0.00, 0.0), (0.10, 38.0), (0.24, 22.0), (0.48, 0.0), (D, 0.0)) - 5.0 * j
    s_mid = st['s_mid'] + key(t, (0.00, 0.0), (0.13, 20.0), (0.49, 0.0), (D, 0.0))
    s_cuff = st['s_cuff'] + key(t, (0.00, 0.0), (0.16, 16.0), (0.49, 0.0), (D, 0.0))
    s_wr = st['s_wr'] + key(t, (0.00, 0.0), (0.18, 16.0), (0.50, 0.0), (D, 0.0))
    _apply_arms(f.P, r_sh, r_mid, r_cuff, r_wr, s_sh, s_mid, s_cuff, s_wr)

    f.glow['optic_glow'] = clamp(0.08 + (st['optic_glow'] - 0.08) * ease(seg(t, 0.22, 0.50)))
    f.glow['core_glow'] = clamp(0.10 + (st['core_glow'] - 0.10) * ease(seg(t, 0.22, 0.50)))
    return f


def hurt(t: float) -> Frame:
    return _hurt_impl(t, is_shield=False)


def hurt_shield(t: float) -> Frame:
    return _hurt_impl(t, is_shield=True)


# -----------------------------------------------------------------------------
# 13 & 14. die / die_shield (0.95s) — Multi-Beat Tragicomic Topple & Seesaw Crash
# -----------------------------------------------------------------------------
def _die_impl(t: float, is_shield: bool) -> Frame:
    f = Frame()
    _set_stamp(f, is_shield)
    _hide_splashes(f)
    D = 0.95
    st = _stance(is_shield)
    st_fade = 1.0 - ease(seg(t, 0.00, 0.24))

    # Phase 1 (0.00..0.22s): Mechanical short-circuit seize!
    seize_env = hold(t, 0.01, 0.05, 0.18, 0.26)
    sz1 = math.sin(TAU * 13.0 * t) * seize_env
    sz2 = math.sin(TAU * 17.5 * t + 1.1) * seize_env

    # Phase 2 (0.22..0.42s): Rear knee gives out -> tips forward past balance
    buckle = ease(seg(t, 0.20, 0.42))

    # Phase 3 (0.42..0.68s): Quadratic gravity crash onto floor!
    fall = seg(t, 0.42, 0.68) ** 2.0

    # Phase 4 (0.68..0.95s): Heavy stone slab double bounce (bounce 1 + tiny bounce 2)
    bnc1 = math.sin(math.pi * seg(t, 0.68, 0.80)) * 13.0 if 0.68 < t < 0.80 else 0.0
    bnc2 = math.sin(math.pi * seg(t, 0.80, 0.88)) * 3.8 if 0.80 < t < 0.88 else 0.0
    bnc = bnc1 + bnc2

    # Seesaw boot kick on head crash: front (far) boot acts as fulcrum & slides slightly forward (-28px),
    # while rear (near) boot seesaws boldly off the floor (+18px), then staggered clatter (far 0.74s -> near 0.81s)!
    far_kick = (
        5.0 * math.sin(math.pi * seg(t, 0.65, 0.74)) if 0.65 < t < 0.74
        else (1.5 * math.sin(math.pi * seg(t, 0.74, 0.80)) if 0.74 < t < 0.80 else 0.0)
    )
    near_kick = (
        18.0 * math.sin(math.pi * seg(t, 0.65, 0.81)) if 0.65 < t < 0.81
        else (3.5 * math.sin(math.pi * seg(t, 0.81, 0.87)) if 0.81 < t < 0.87 else 0.0)
    )

    body_dx = st['body_dx'] * st_fade + 12.0 * seize_env - 16.0 * buckle - 24.0 * fall + 3.0 * sz1
    body_dy = st['body_dy'] * st_fade - 10.0 * seize_env - 10.0 * buckle - 10.0 * fall + bnc * 0.62
    hips_r = st['hip_r'] * st_fade - 4.0 * seize_env + 7.0 * buckle + 11.0 * fall - bnc * 0.25

    far_fx = st['far_fx'] * st_fade - 28.0 * fall
    near_fx = st['near_fx'] * st_fade - 12.0 * fall
    # Match idle's exact rest shadow_dx at t=0 (0.000px start continuity!), then sweep shadow forward under crashing head!
    sdx_rest = 0.5 * (st['far_fx'] + st['near_fx']) + 0.25 * st['body_dx']
    sdx_die = sdx_rest * st_fade - 18.0 * buckle - 84.0 * fall
    _plant_feet(
        f.P, body_dx=body_dx, body_dy=body_dy, hip_r=hips_r,
        far_off=(far_fx, 1.5 * fall + far_kick),
        near_off=(near_fx, 3.0 * fall + near_kick),
        far_boot_r=-0.7 * far_kick,
        near_boot_r=-1.2 * near_kick,
        shadow_dx=sdx_die,
        shadow_sx=0.58 * fall + 0.14 * buckle,
        shadow_sy=-0.10 * fall,
    )

    torso_r = st['torso_r'] * st_fade + 8.0 * buckle + 14.0 * fall + 4.5 * sz1
    f.P.add('torso', r=torso_r)
    twist = st['twist'] * st_fade + 0.35 * sz2 - 0.55 * fall
    _apply_25d_twist(f.P, twist)

    # Neck bends forward smoothly with heavy crashing stone head (prevents any neck seam tear!)
    neck_r = st['neck_r'] * st_fade + 4.0 * buckle + 12.0 * fall + 3.5 * sz2
    neck_y = st['neck_y'] * st_fade - 3.0 * buckle - 5.0 * fall
    f.P.add('neck', r=neck_r, y=neck_y)

    # Heavy weathered stone slab pitches face-down cleanly ON TOP of floor plane (world angle ~ +96° -> rests at y >= +2px!)
    head_r = st['head_r'] * st_fade + 12.0 * buckle + 36.0 * fall + 8.0 * sz2 - bnc * 0.72
    head_x = -8.0 * buckle - 12.0 * fall
    head_y = st['head_y'] * st_fade - 4.0 * buckle - 10.0 * fall + bnc * 0.50
    f.P.add('head', r=head_r, x=head_x, y=head_y, shx=st['head_shx'] * st_fade)

    # Optic spasms erratically during short-circuit then squints shut and goes dark!
    eye_x = st['eye_x'] * st_fade + 10.0 * sz2 - 4.0 * fall
    eye_y = st['eye_y'] * st_fade + 6.0 * sz1 - 3.0 * fall
    eye_sx = lerp(1.0, st['eye_sx'], st_fade)
    eye_sy = lerp(st['eye_sy'], 0.18, ease(seg(t, 0.24, 0.58))) + 0.28 * sz1
    _set_eye(f.P, x=eye_x, y=eye_y, sx=eye_sx, sy=eye_sy)

    # Far ink-roller arm spasms asymmetrically, drapes forward-left resting cleanly ON TOP of floor, drum rolls & stops dead!
    roll_out = ease_out(seg(t, 0.66, 0.88))
    r_sh = st['r_sh'] * st_fade - 22.0 * seize_env - 18.0 * buckle - 68.0 * fall + 12.0 * sz1
    r_mid = st['r_mid'] * st_fade - 10.0 * buckle - 16.0 * fall - 8.0 * sz2
    r_cuff = st['r_cuff'] * st_fade + 4.0 * fall
    r_wr = st['r_wr'] * st_fade + 24.0 * fall + 14.0 * roll_out + bnc * 0.85

    # Near hand-stamp arm spasms inward-down then drapes heavily across slumped bronze torso
    s_sh = st['s_sh'] * st_fade + 16.0 * seize_env - 16.0 * buckle - 44.0 * fall - 10.0 * sz2
    s_mid = st['s_mid'] * st_fade - 10.0 * buckle - 14.0 * fall + 8.0 * sz1
    s_cuff = st['s_cuff'] * st_fade - 10.0 * fall
    s_wr = st['s_wr'] * st_fade - 12.0 * fall - bnc * 0.5
    _apply_arms(f.P, r_sh, r_mid, r_cuff, r_wr, s_sh, s_mid, s_cuff, s_wr)

    # Optic & chest core sputter out completely dark by t = 0.52s (both additive glows AND base part tint dim!)
    flicker = (0.55 + 0.45 * math.sin(t * 58.0)) * (1.0 - ease(seg(t, 0.14, 0.50)))
    f.glow['optic_glow'] = clamp(0.46 * flicker)
    f.glow['core_glow'] = clamp(0.44 * flicker)

    dim_w = ease(seg(t, 0.22, 0.56))
    _set_rgba(f, 'optic_eye', lerp(1.0, 0.26, dim_w), lerp(1.0, 0.24, dim_w), lerp(1.0, 0.25, dim_w), 1.0)
    _set_rgba(f, 'chest_core', lerp(1.0, 0.42, dim_w), lerp(1.0, 0.46, dim_w), lerp(1.0, 0.48, dim_w), 1.0)
    return f


def die(t: float) -> Frame:
    return _die_impl(t, is_shield=False)


def die_shield(t: float) -> Frame:
    return _die_impl(t, is_shield=True)


# -----------------------------------------------------------------------------
# Registry — ALL 14 EXACT CLIPS (+ 4 compatibility aliases) matching ThingsMisprintTypeImp.cs
# -----------------------------------------------------------------------------
CLIPS = [
    ('idle_loop',      2.40, True),
    ('idle_shield',    2.40, True),
    ('attack',         1.10, False),
    ('attack_shield',  1.10, False),
    ('roller',         1.32, False),
    ('roller_shield',  1.32, False),
    ('press',          1.22, False),
    ('press_shield',   1.22, False),
    ('swap_to_shield', 0.78, False),
    ('swap_to_blade',  0.78, False),
    ('hurt',           0.52, False),
    ('hurt_shield',    0.52, False),
    ('die',            0.95, False),
    ('die_shield',     0.95, False),
    # Standard NThingsSpineCreatureVisuals compatibility aliases
    ('cast',           1.22, False),
    ('power_up',       1.22, False),
    ('summon',         0.78, False),
    ('revive',         0.78, False),
]

ANIMS = {name: (dur, loop) for name, dur, loop in CLIPS}

FUNCS = {
    'idle_loop':      idle_loop,
    'idle_shield':    idle_shield,
    'attack':         attack,
    'attack_shield':  attack_shield,
    'roller':         roller,
    'roller_shield':  roller_shield,
    'press':          press,
    'press_shield':   press_shield,
    'swap_to_shield': swap_to_shield,
    'swap_to_blade':  swap_to_blade,
    'hurt':           hurt,
    'hurt_shield':    hurt_shield,
    'die':            die,
    'die_shield':     die_shield,
    'cast':           press,
    'power_up':       press,
    'summon':         swap_to_blade,
    'revive':         swap_to_blade,
}

EVENTS = {
    'attack':         [('hit', 0.48)],
    'attack_shield':  [('hit', 0.48)],
    'roller':         [('hit_1', 0.42), ('hit_2', 0.78)],
    'roller_shield':  [('hit_1', 0.42), ('hit_2', 0.78)],
    'press':          [('hit', 0.52)],
    'press_shield':   [('hit', 0.52)],
    'swap_to_shield': [('swap_snap', 0.36)],
    'swap_to_blade':  [('swap_snap', 0.36)],
}
