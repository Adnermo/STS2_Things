"""Cinema-Grade 2.5D Spine 4.2 Animation Clips for ThingsUnframedPortrait (越框肖像画).

Deep overhaul featuring:
  - Exact analytical 2-bone IK (`_solve_arm_grip_ik`) in `frame_tilt` local space (accounting for full
    7-tuple `(r, x, y, sx, sy, shx, shy)` parent chains), keeping the gaunt left claw physically pinned
    onto the right wooden gilded molding whenever braced, and smoothly peeling/slamming on transitions!
  - Matte-gouache 3-bone concentric wet-oil-paint ripple veil (`veil_outer -> veil_mid -> veil_inner`)
    strictly behind `frame_rim_front` so the gilded wood frame naturally clips it.
  - Independent fluttering crimson jabot (`cravat_root -> cravat_tip`).
  - True 4-strand travelling liquid wave across wet `coat_drips` (`coat_L`, `coat_CL`, `coat_CR`, `coat_R`).
  - Staggered continuous gravity-driven falling oil droplets (`drip_left`, `drip_mid`, `drip_right_top`, `drip_right`).
  - Eerie `jaw` micro-articulation (breathe, clench on cleave, hiss/gasp on hurt/stagger/die).
  - Real stepped micro-saccades & blinks on both `eyes_emerged` and `eyes_flat`.
  - Sequential depth-ordered dissolution on `retreat` & hands-first breach on `emerge_attack`!
  - Full 7-tuple `(r, x, y, sx, sy, shx, shy)` 2.5D yaw/shear, crisp 4-frame hit-stops, and Newtonian
    two-corner frame crash on `die` (`min_y >= +2.0px`, zero floor clipping!).

Exact clip contract (10 core + 4 NThingsSpineCreatureVisuals compatibility aliases = 14 clips):
  1.  idle_loop      (2.40s, loop, Emerged)
  2.  idle_framed    (2.40s, loop, Framed / Intangible)
  3.  retreat        (0.72s, Emerged -> Framed, snap @ 0.36s)
  4.  emerge_attack  (1.18s, Framed -> Emerged, hit @ 0.50s)
  5.  emerge_stagger (0.68s, Framed -> Emerged, snap @ 0.34s)
  6.  attack         (1.10s, Emerged, hit @ 0.48s)
  7.  slash_double   (1.30s, Emerged, hit_1 @ 0.42s, hit_2 @ 0.78s)
  8.  hurt           (0.50s, Emerged)
  9.  hurt_framed    (0.50s, Framed)
  10. die            (1.00s, Emerged)
  Aliases: cast (1.10s), power_up (0.72s), summon (0.68s), revive (0.68s).

Sign convention (Spine 4.2 Y-up, facing LEFT toward player):
  +x = right (away / back into frame), -x = left (forward / toward player); +y = up, -y = down
  +r = CCW (torso/head/frame top lean forward-left; arm_knife swings DOWN-RIGHT across body; arm_grip lifts UP)
  -r = CW  (torso/head/frame top pitch back-right; arm_knife raises HIGH UP-LEFT overhead; arm_grip drops DOWN)
"""
from __future__ import annotations

import math
from rigdef import ORIGIN
from rigutil import Frame, Pose, TAU, bump, clamp, ease, ease_in, ease_out, hold, key, kick, lerp, pkey, seg


def _S(p: tuple[float, float]) -> tuple[float, float]:
    return (p[0] - ORIGIN[0], ORIGIN[1] - p[1])


def _wrap(deg: float) -> float:
    return (deg + 180.0) % 360.0 - 180.0


_DROP_SLOTS = (
    'drip_left',
    'drip_mid',
    'drip_right_top',
    'drip_right',
)

_EMERGED_SLOTS = (
    'torso_emerged',
    'cravat_ruff',
    'coat_drips',
    'arm_grip',
    'head_emerged',
    'eyes_emerged',
    'palette_knife',
    'arm_knife',
)

# Exact Spine-space local bone offsets along `frame_tilt -> emerge_anchor -> torso -> chest_upper -> arm_grip_*`
_FT_S      = _S((604.0, 484.0))
_EM_S      = _S((576.0, 468.0))
_TO_S      = _S((566.0, 512.0))
_CH_S      = _S((528.0, 398.0))
_GSH_S     = _S((636.0, 358.0))
_GEL_S     = _S((756.0, 376.0))
_GHD_S     = _S((796.0, 492.0))

_EM_LOC    = (_EM_S[0] - _FT_S[0], _EM_S[1] - _FT_S[1])
_TO_LOC    = (_TO_S[0] - _EM_S[0], _TO_S[1] - _EM_S[1])
_CH_LOC    = (_CH_S[0] - _TO_S[0], _CH_S[1] - _TO_S[1])
_GSH_LOC   = (_GSH_S[0] - _CH_S[0], _GSH_S[1] - _CH_S[1])

_GRIP_TARGET_FT = (_GHD_S[0] - _FT_S[0], _GHD_S[1] - _FT_S[1])  # (+192.0, -8.0) on gilded right molding!

_V1_GRIP   = (_GEL_S[0] - _GSH_S[0], _GEL_S[1] - _GSH_S[1])    # (+120.0, -18.0)
_V2_GRIP   = (_GHD_S[0] - _GEL_S[0], _GHD_S[1] - _GEL_S[1])    # (+40.0, -116.0)
_L1_GRIP   = math.hypot(*_V1_GRIP)                             # 121.342
_L2_GRIP   = math.hypot(*_V2_GRIP)                             # 122.703
_A1_GRIP   = math.degrees(math.atan2(_V1_GRIP[1], _V1_GRIP[0]))
_A2_GRIP   = math.degrees(math.atan2(_V2_GRIP[1], _V2_GRIP[0]))

# Exact 6 outer corners of `frame_canvas_bg` relative to `frame_tilt` (604, 484) in Spine Y-up units
_FRAME_PIVOT_Y = 1020.0 - 484.0  # +536.0
_FRAME_CORNERS_REL = (
    (377.0 - 604.0, 484.0 - 108.0),
    (894.0 - 604.0, 484.0 - 52.0),
    (924.0 - 604.0, 484.0 - 62.0),
    (864.0 - 604.0, 484.0 - 902.0),
    (843.0 - 604.0, 484.0 - 916.0),
    (335.0 - 604.0, 484.0 - 818.0),
)


def _bone_mat(loc: tuple[float, float], val: tuple[float, ...]) -> tuple[float, float, float, float, float, float]:
    """Return 2D affine matrix (a, b, tx, c, d, ty) matching Spine 4.2 / rigkit.Skel.world."""
    r, dx, dy, sx, sy, shx, shy = val
    ax = math.radians(r + shx)
    ay = math.radians(r + 90.0 + shy)
    return (
        math.cos(ax) * sx, math.cos(ay) * sy, loc[0] + dx,
        math.sin(ax) * sx, math.sin(ay) * sy, loc[1] + dy,
    )


def _mul_mat(
    m1: tuple[float, float, float, float, float, float],
    m2: tuple[float, float, float, float, float, float],
) -> tuple[float, float, float, float, float, float]:
    a1, b1, tx1, c1, d1, ty1 = m1
    a2, b2, tx2, c2, d2, ty2 = m2
    return (
        a1 * a2 + b1 * c2, a1 * b2 + b1 * d2, a1 * tx2 + b1 * ty2 + tx1,
        c1 * a2 + d1 * c2, c1 * b2 + d1 * d2, c1 * tx2 + d1 * ty2 + ty1,
    )


def _frame_min_y_at(
    r_deg: float,
    sx: float = 1.0,
    sy: float = 1.0,
    shx: float = 0.0,
    shy: float = 0.0,
) -> float:
    """Exact lowest Spine Y coordinate of the gilded frame (including 2.5D shear!) when frame_root y=0."""
    ax = math.radians(r_deg + shx)
    ay = math.radians(r_deg + 90.0 + shy)
    c = math.sin(ax) * sx
    d = math.sin(ay) * sy
    return _FRAME_PIVOT_Y + min(c * cx + d * cy for cx, cy in _FRAME_CORNERS_REL)


# -----------------------------------------------------------------------------
# Exact Analytical 2-Bone IK Solver for `arm_grip` in `frame_tilt` Space
# -----------------------------------------------------------------------------
def _solve_arm_grip_ik(
    P: Pose,
    ik_blend: float = 1.0,
    grip_off: tuple[float, float] = (0.0, 0.0),
    hand_ft_deg: float = 0.0,
    sh_x: float = 0.0,
    sh_y: float = 0.0,
    fk_sh: float = 0.0,
    fk_el: float = 0.0,
    fk_hd: float = 0.0,
    max_stretch: float = 1.24,
) -> None:
    """Lock the aristocrat's left skeletal claw (`arm_grip_hand`) onto the right gilded wooden rail.

    Computes the exact inverse of `M(emerge_anchor) @ M(torso) @ M(chest_upper)` (full 7-tuple
    rotate/translate/scale/shear!) so the grip palm hits `_GRIP_TARGET_FT + grip_off` with
    < 0.01px error in `frame_tilt` space whenever `ik_blend == 1.0`!
    Smoothly blends to FK `(fk_sh, fk_el, fk_hd)` when peeling off (`retreat`, `die`) or
    slamming onto (`emerge_attack`, `emerge_stagger`) the wooden frame molding.
    """
    b = clamp(ik_blend)
    if b <= 1e-5:
        P.add('arm_grip_sh', r=fk_sh, x=sh_x, y=sh_y)
        P.add('arm_grip_el', r=fk_el)
        P.add('arm_grip_hand', r=fk_hd)
        return

    ident = (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
    m_em = _bone_mat(_EM_LOC, P.get('emerge_anchor', ident))
    m_to = _bone_mat(_TO_LOC, P.get('torso', ident))
    m_ch = _bone_mat(_CH_LOC, P.get('chest_upper', ident))
    M = _mul_mat(_mul_mat(m_em, m_to), m_ch)
    a, bm, tx, c, d, ty = M
    det = a * d - bm * c
    if abs(det) < 1e-6:
        det = 1e-6
    inv_det = 1.0 / det

    # Target grip socket transformed cleanly from `frame_tilt` space into `chest_upper` local space
    gx = _GRIP_TARGET_FT[0] + grip_off[0] - tx
    gy = _GRIP_TARGET_FT[1] + grip_off[1] - ty
    t_ch_x = (d * gx - bm * gy) * inv_det
    t_ch_y = (-c * gx + a * gy) * inv_det

    hx = _GSH_LOC[0] + sh_x
    hy = _GSH_LOC[1] + sh_y
    vx = t_ch_x - hx
    vy = t_ch_y - hy
    L_tot = _L1_GRIP + _L2_GRIP
    d_real = max(1e-3, math.hypot(vx, vy))

    # Pure rigid 2-bone elbow bend in [0.76*L_tot .. 0.992*L_tot] (rest = 0.855*L_tot!).
    # Beyond 0.992*L_tot: smooth taut tension stretch (never pops straight!).
    # Below 0.76*L_tot: organic 2.5D elbow foreshortening (prevents inner-sleeve triangle pinching!).
    hi_lim = 0.992 * L_tot
    lo_ratio = 0.760
    if d_real > hi_lim:
        flex = min(max_stretch, d_real / hi_lim)
    elif d_real < lo_ratio * L_tot:
        ratio = d_real / L_tot
        flex = max(0.42, min(lerp(1.0, ratio, 0.65), ratio / lo_ratio))
    else:
        flex = 1.0

    L1_e = _L1_GRIP * flex
    L2_e = _L2_GRIP * flex
    dist = clamp(d_real, abs(L1_e - L2_e) + 1e-3, L1_e + L2_e - 1e-3)

    base_ang = math.atan2(vy, vx)
    cos_a = clamp((L1_e * L1_e + dist * dist - L2_e * L2_e) / max(2.0 * L1_e * dist, 1e-6), -1.0, 1.0)
    alpha = math.acos(cos_a)

    # bend_sign = +1.0 -> elbow bows UP-RIGHT matching hero anatomy!
    ang1 = base_ang + alpha
    kx = hx + L1_e * math.cos(ang1)
    ky = hy + L1_e * math.sin(ang1)
    ang2 = math.atan2(t_ch_y - ky, t_ch_x - kx)

    ik_sh = _wrap(math.degrees(ang1) - _A1_GRIP)
    ik_el = _wrap(math.degrees(ang2) - _A2_GRIP - ik_sh)

    # Counter-rotate claw palm so skeletal fingers stay parallel to the gilded right frame rail!
    hr = math.radians(hand_ft_deg)
    hx_dir, hy_dir = math.cos(hr), math.sin(hr)
    ux = (d * hx_dir - bm * hy_dir) * inv_det
    uy = (-c * hx_dir + a * hy_dir) * inv_det
    phi_deg = math.degrees(math.atan2(uy, ux))
    ik_hd = _wrap(phi_deg - ik_sh - ik_el)

    f_delta = (flex - 1.0) * b
    # Shortest-angle interpolation between FK and IK when blending on/off the wooden rail
    r_sh = fk_sh + _wrap(ik_sh - fk_sh) * b
    r_el = fk_el + _wrap(ik_el - fk_el) * b
    r_hd = fk_hd + _wrap(ik_hd - fk_hd) * b

    P.add('arm_grip_sh', r=r_sh, x=sh_x, y=sh_y)
    P.add('arm_grip_el', x=f_delta * _V1_GRIP[0], y=f_delta * _V1_GRIP[1], r=r_el)
    P.add('arm_grip_hand', x=f_delta * _V2_GRIP[0], y=f_delta * _V2_GRIP[1], r=r_hd)


# -----------------------------------------------------------------------------
# Slot & Secondary-Part Helpers
# -----------------------------------------------------------------------------
def _set_rgba(f: Frame, slot: str, r: float, g: float, b: float, a: float) -> None:
    f.extra.setdefault('slot_rgba', {})[slot] = (clamp(r), clamp(g), clamp(b), clamp(a))


def _set_drops_alpha(
    f: Frame,
    a: float | tuple[float, float, float, float],
    rgb: tuple[float, float, float] = (1.0, 1.0, 1.0),
) -> None:
    if isinstance(a, tuple):
        vals = a
    else:
        vals = (a, a, a, a)
    tr, tg, tb = rgb
    for s, aa in zip(_DROP_SLOTS, vals):
        _set_rgba(f, s, tr, tg, tb, clamp(aa))


def _set_emerged_alpha(
    f: Frame,
    a: float,
    tint_rgb: tuple[float, float, float] = (1.0, 1.0, 1.0),
    eye_rgb: tuple[float, float, float] | None = None,
    eye_a: float | None = None,
    drips_a: float | tuple[float, float, float, float] | None = None,
    overrides: dict[str, float] | None = None,
) -> None:
    aa = clamp(a)
    tr, tg, tb = tint_rgb
    ov = overrides or {}
    for s in _EMERGED_SLOTS:
        sa = clamp(ov[s]) if s in ov else aa
        if s == 'eyes_emerged':
            er, eg, eb = eye_rgb if eye_rgb is not None else tint_rgb
            ea = sa if eye_a is None else clamp(eye_a)
            _set_rgba(f, s, er, eg, eb, ea)
        else:
            _set_rgba(f, s, tr, tg, tb, sa)
    _set_drops_alpha(f, aa if drips_a is None else drips_a, rgb=tint_rgb)


def _set_framed_alpha(
    f: Frame,
    a: float,
    tint_rgb: tuple[float, float, float] = (1.0, 1.0, 1.0),
    eye_rgb: tuple[float, float, float] | None = None,
    eye_a: float | None = None,
) -> None:
    aa = clamp(a)
    tr, tg, tb = tint_rgb
    _set_rgba(f, 'canvas_painted_flat', tr, tg, tb, aa)
    er, eg, eb = eye_rgb if eye_rgb is not None else (1.0, 1.0, 1.0)
    _set_rgba(f, 'eyes_flat', er, eg, eb, aa if eye_a is None else clamp(eye_a))


def _set_veil(
    f: Frame,
    alpha: float,
    rgb: tuple[float, float, float] = (1.0, 1.0, 1.0),
    mid_r: float = 0.0,
    mid_s: float = 1.0,
    mid_shx: float = 0.0,
    in_r: float = 0.0,
    in_s: float = 1.0,
    in_x: float = 0.0,
    in_y: float = 0.0,
) -> None:
    """Animate 3-bone concentric impasto oil-ripple mesh strictly inside `frame_rim_front`."""
    _set_rgba(f, 'paint_ripple_veil', rgb[0], rgb[1], rgb[2], clamp(alpha))
    if alpha > 0.002:
        # `veil_outer` stays locked inside `frame_rim_front` lip -> ZERO leakage outside wood molding!
        f.P.add('veil_mid', r=clamp(mid_r, -16.0, 16.0), s=clamp(mid_s, 0.84, 1.14) - 1.0, shx=clamp(mid_shx, -5.0, 5.0))
        f.P.add(
            'veil_inner',
            x=clamp(in_x, -16.0, 16.0),
            y=clamp(in_y, -20.0, 20.0),
            r=clamp(in_r, -20.0, 20.0),
            s=clamp(in_s, 0.78, 1.20) - 1.0,
        )


def _set_slash(
    f: Frame,
    alpha: float,
    x: float = 0.0,
    y: float = 0.0,
    r: float = 0.0,
    sx: float = 1.0,
    sy: float = 1.0,
    shx: float = 0.0,
    rgb: tuple[float, float, float] = (1.0, 1.0, 1.0),
) -> None:
    _set_rgba(f, 'paint_slash_vfx', rgb[0], rgb[1], rgb[2], clamp(alpha))
    if alpha > 0.002:
        f.P.add(
            'paint_slash',
            x=x, y=y, r=r,
            sx=max(0.15, sx) - 1.0,
            sy=max(0.15, sy) - 1.0,
            shx=shx,
        )


def _set_eyes_emerged(P: Pose, x: float = 0.0, y: float = 0.0, sx: float = 1.0, sy: float = 1.0) -> None:
    """Keep glowing amber pinprick irises seated strictly inside deep-umber orbital sockets."""
    P.add(
        'eyes_emerged',
        x=clamp(x, -4.4, 4.4),
        y=clamp(y, -3.2, 3.0),
        sx=clamp(sx, 0.78, 1.24) - 1.0,
        sy=clamp(sy, 0.20, 1.26) - 1.0,
    )


def _set_eyes_flat(P: Pose, x: float = 0.0, y: float = 0.0, sx: float = 1.0, sy: float = 1.0) -> None:
    """Keep flat oil-painted portrait eyes eerily darting strictly inside painted dark orbital sockets."""
    P.add(
        'eyes_flat',
        x=clamp(x, -5.0, 5.2),
        y=clamp(y, -3.4, 3.2),
        sx=clamp(sx, 0.80, 1.24) - 1.0,
        sy=clamp(sy, 0.20, 1.26) - 1.0,
    )


def _set_jaw(P: Pose, open_amt: float = 0.0, clench: float = 0.0) -> None:
    """Subtle eerie jaw/chin micro-articulation (open_amt > 0 drops/opens chin; clench > 0 tightens)."""
    oa = clamp(open_amt, 0.0, 1.0)
    cl = clamp(clench, 0.0, 1.0)
    r = 6.2 * oa - 2.0 * cl
    y = -3.8 * oa + 1.3 * cl
    sy = 0.065 * oa - 0.032 * cl
    if abs(r) > 1e-4 or abs(y) > 1e-4 or abs(sy) > 1e-4:
        P.add('jaw', r=r, y=y, sy=sy)


def _set_cravat(P: Pose, r1: float = 0.0, r2: float = 0.0, sx: float = 0.0, sy: float = 0.0, shx: float = 0.0) -> None:
    """Independent fluttering crimson jabot / neck ruffle."""
    P.add('cravat_root', r=clamp(r1, -22.0, 22.0), shx=clamp(shx, -8.0, 8.0), sy=clamp(sy * 0.5, -0.10, 0.14))
    P.add('cravat_tip', r=clamp(r2, -28.0, 28.0), sx=clamp(sx, -0.10, 0.12), sy=clamp(sy * 0.6, -0.10, 0.16))


def _set_coat_4(
    P: Pose,
    r_l: tuple[float, float] = (0.0, 0.0),
    r_cl: tuple[float, float] = (0.0, 0.0),
    r_cr: tuple[float, float] = (0.0, 0.0),
    r_r: tuple[float, float] = (0.0, 0.0),
    sy_vals: tuple[float, float, float, float] = (0.0, 0.0, 0.0, 0.0),
    shx: float = 0.0,
) -> None:
    """Drive 4 independent wet-oil coat-hem ribbons with safe per-strand differential caps."""
    for (b1, b2), (a1, a2), syv in zip(
        (('coat_L1', 'coat_L2'), ('coat_CL1', 'coat_CL2'), ('coat_CR1', 'coat_CR2'), ('coat_R1', 'coat_R2')),
        (r_l, r_cl, r_cr, r_r),
        sy_vals,
    ):
        P.add(b1, r=clamp(a1, -20.0, 20.0), sy=clamp(syv * 0.45, -0.14, 0.22), shx=clamp(shx * 0.5, -6.0, 6.0))
        P.add(b2, r=clamp(a2, -26.0, 26.0), sy=clamp(syv * 0.65, -0.16, 0.28), shx=clamp(shx * 0.6, -7.0, 7.0))


def _drip_fall_cycle(u: float, u0: float, u1: float, fall_dist: float) -> tuple[float, float, float, float, float]:
    """Continuous seamless gravity-driven oil droplet cycle inside [u0, u1] subset of [0, 1).

    Returns `(dy, sx, sy, alpha, neck_stretch)` — EXACT `(0.0, 1.0, 1.0, 1.0, 0.0)` outside [u0, u1]!
    Phases:
      0.00..0.34: viscous stretch & neck-thin right beneath coat tendril tip
      0.34..0.68: detach & quadratic gravity fall (`g * t^2`), fading cleanly over 0.52..0.68
      0.68..0.75: invisible reset back up under the coat tip (`alpha = 0`)
      0.75..1.00: reform & swell gently back into exact rest teardrop (`alpha 0 -> 1`)
    """
    if u <= u0 or u >= u1:
        return (0.0, 1.0, 1.0, 1.0, 0.0)
    s = (u - u0) / (u1 - u0)
    if s < 0.34:
        p = ease(s / 0.34)
        dy = -8.5 * p
        sx = lerp(1.0, 0.74, p)
        sy = lerp(1.0, 1.34, p)
        return (dy, sx, sy, 1.0, p)
    if s < 0.68:
        p = (s - 0.34) / 0.34
        dy = -8.5 - (fall_dist - 8.5) * (p * p)
        snap = ease_out(min(1.0, p * 3.0))
        sx = lerp(0.74, 0.86, snap)
        sy = lerp(1.34, 1.16, snap)
        al = 1.0 - ease(seg(s, 0.50, 0.68))
        return (dy, sx, sy, al, 1.0 - snap)
    if s < 0.75:
        return (16.0, 0.38, 0.38, 0.0, 0.0)
    p = (s - 0.75) / 0.25
    ep = ease_out(p)
    ov = math.sin(math.pi * p) * 0.08
    dy = lerp(16.0, 0.0, ep)
    sx = lerp(0.38, 1.0, ep) + ov
    sy = lerp(0.38, 1.0, ep) - ov * 0.7
    al = ease(seg(s, 0.75, 0.89))
    return (dy, sx, sy, al, 0.0)


def _apply_drops_whip(
    P: Pose,
    dx: float = 0.0,
    dy: float = 0.0,
    r: float = 0.0,
    sy: float = 0.0,
) -> None:
    """Apply reactive liquid sway/stretch to the 4 detached oil drops during action clips."""
    P.add('drip_left', x=dx * 0.90, y=dy * 0.85, r=r * 0.70, sy=clamp(sy * 0.8, -0.18, 0.32))
    P.add('drip_mid_top', x=dx * 1.10, y=dy * 1.00, r=r * 0.60, sy=clamp(sy * 0.5, -0.15, 0.25))
    P.add('drip_mid_drop', y=dy * 0.22, r=r * 0.75, sy=clamp(sy * 0.9, -0.15, 0.36))
    P.add('drip_right_top', x=dx * 0.60, y=dy * 0.55, r=r * 0.45, sy=clamp(sy * 0.5, -0.14, 0.22))
    P.add('drip_right', x=dx * 0.80, y=dy * 0.80, r=r * 0.65, sy=clamp(sy * 0.75, -0.16, 0.28))


def _apply_shadow(f: Frame, frame_dx: float, frame_dy: float, sx_add: float = 0.0, sy_add: float = 0.0, alpha: float = 1.0) -> None:
    hover_s = clamp(-0.0014 * frame_dy, -0.18, 0.24)
    f.P.add('ground_shadow', x=frame_dx * 0.65, sx=hover_s + sx_add, sy=hover_s * 0.6 + sy_add)
    _set_rgba(f, 'ground_shadow', 1.0, 1.0, 1.0, clamp(alpha * (1.0 - clamp(frame_dy * 0.0018, -0.25, 0.35))))


def _apply_knife_arm(
    P: Pose,
    sh: float,
    el: float,
    wr: float,
    kn: float,
    sh_x: float = 0.0,
    sh_y: float = 0.0,
    kn_sx: float = 0.0,
    kn_sy: float = 0.0,
    wr_shx: float = 0.0,
) -> None:
    P.add('arm_knife_sh', r=sh, x=sh_x, y=sh_y)
    P.add('arm_knife_el', r=el)
    P.add('arm_knife_wr', r=wr, shx=wr_shx)
    P.add('palette_knife', r=kn, sx=kn_sx, sy=kn_sy)


# -----------------------------------------------------------------------------
# Exact Stance Constants — Guarantee 0.0000px Transition Continuity!
# -----------------------------------------------------------------------------
_EM_FRAME_Y = 0.0
_EM_FRAME_R = 0.0

# Framed (Intangible inside painting) baseline at t = 0 of `idle_framed`:
_FR_FRAME_X = 6.0
_FR_FRAME_Y = 28.0
_FR_FRAME_R = -1.6
_FR_EMERGE_X = 32.0
_FR_EMERGE_Y = 4.0
_FR_EMERGE_SX = 0.58   # Strictly positive foreshortened 2.5D depth inside tilted canvas plane!
_FR_EMERGE_SY = 0.88
_FR_EMERGE_SHY = -5.5
_FR_VEIL_BASE_A = 0.13  # Crisp Rembrandt face visibility (pulses 0.08..0.18 in idle_framed!)


def _apply_framed_hidden_pose(P: Pose) -> None:
    """Keep invisible emerged bones at exact positive-scale retracted state for 0.0000px continuity."""
    P.add(
        'emerge_anchor',
        x=_FR_EMERGE_X,
        y=_FR_EMERGE_Y,
        sx=_FR_EMERGE_SX - 1.0,
        sy=_FR_EMERGE_SY - 1.0,
        shy=_FR_EMERGE_SHY,
    )
    P.add('torso', r=-6.0)
    P.add('chest_upper', r=-4.0)
    P.add('head_emerged', r=-6.0)
    _apply_knife_arm(P, sh=42.0, el=26.0, wr=16.0, kn=20.0, sh_x=18.0)
    _solve_arm_grip_ik(P, ik_blend=0.0, sh_x=-14.0, fk_sh=-18.0, fk_el=-22.0, fk_hd=-14.0)


# -----------------------------------------------------------------------------
# 1. idle_loop (2.40s, loop, Emerged)
#    Predatory aristocrat lazily levering himself out of a haunted floating frame!
#    - Left claw stays 100% IK-LOCKED to the right gilded molding (0.00px slip!)
#    - Real stepped amber eye micro-saccades + eerie blink
#    - Subtle 1-beat palette-knife wrist glint twitch @ u = 0.58..0.74
#    - Independent fluttering crimson cravat + 4-strand travelling wet-paint coat wave
#    - Continuous staggered gravity-driven falling oil drops!
# -----------------------------------------------------------------------------
def idle_loop(t: float) -> Frame:
    f = Frame()
    u = (t / 2.40) % 1.0

    _set_framed_alpha(f, 0.0)
    _set_veil(f, 0.0)
    _set_slash(f, 0.0)

    # Heavy gallery-wire figure-8 inertia with subtle 2.5D yaw (`sx` 0.985..1.015, `shy` ±2.2°)
    fx = pkey(u, (0.00, 0.0), (0.23, -10.5), (0.50, 1.5), (0.76, 10.5), (1.00, 0.0))
    fy = pkey(u, (0.00, 0.0), (0.16, 13.5), (0.41, -8.5), (0.67, 14.5), (0.90, -7.5), (1.00, 0.0))
    fr = pkey(u, (0.00, 0.0), (0.24, 1.9), (0.52, -0.5), (0.78, -2.0), (1.00, 0.0))
    fsx = pkey(u, (0.00, 0.0), (0.27, -0.014), (0.56, 0.004), (0.80, 0.014), (1.00, 0.0))
    fshx = pkey(u, (0.00, 0.0), (0.30, 1.0), (0.74, -1.1), (1.00, 0.0))
    fshy = pkey(u, (0.00, 0.0), (0.26, 2.1), (0.54, -0.4), (0.78, -2.2), (1.00, 0.0))
    f.P.add('frame_root', x=fx, y=_EM_FRAME_Y + fy)
    f.P.add('frame_tilt', r=_EM_FRAME_R + fr, sx=fsx, shx=fshx, shy=fshy)
    _apply_shadow(f, fx, fy)

    # Aristocrat leans lazily forward-left OUT OF PHASE (~+0.35s lag) opposing frame yaw,
    # visibly pushing & pulling against his IK-locked left arm!
    em_x = pkey(u, (0.00, 0.0), (0.18, 6.0), (0.40, -11.5), (0.66, 9.5), (0.88, -4.0), (1.00, 0.0))
    em_y = pkey(u, (0.00, 0.0), (0.24, 6.5), (0.50, -6.0), (0.75, 7.0), (0.93, -2.5), (1.00, 0.0))
    em_sx = pkey(u, (0.00, 0.0), (0.40, 0.018), (0.68, -0.016), (1.00, 0.0))
    f.P.add('emerge_anchor', x=em_x, y=em_y, sx=em_sx, sy=em_sx * 0.5)

    # Torso & upper chest: asymmetric slow inhale (u=0.0..0.38) -> lingering exhale (0.38..0.82) + 2.5D yaw
    br = pkey(u, (0.00, 0.0), (0.34, 0.018), (0.52, 0.010), (0.78, -0.015), (1.00, 0.0))
    to_r = pkey(u, (0.00, 0.0), (0.18, -1.8), (0.42, 3.6), (0.68, -2.8), (0.90, 1.0), (1.00, 0.0))
    to_shy = pkey(u, (0.00, 0.0), (0.40, 2.2), (0.68, -2.0), (1.00, 0.0))
    f.P.add('torso', r=to_r, sx=br, sy=-br * 0.65, shy=to_shy)

    ch_r = pkey(u, (0.00, 0.0), (0.22, -1.6), (0.46, 2.8), (0.72, -2.4), (0.92, 0.8), (1.00, 0.0))
    ch_y = pkey(u, (0.00, 0.0), (0.36, 3.8), (0.80, -2.6), (1.00, 0.0))
    f.P.add('chest_upper', r=ch_r, y=ch_y, shy=-to_shy * 0.4)

    # EXACT 2-bone IK: left claw stays 100% locked onto right gilded molding as elbow flexes & extends!
    knuckle_roll = pkey(u, (0.00, 0.0), (0.58, 0.0), (0.66, 2.2), (0.72, -1.8), (0.80, 1.4), (0.90, 0.0), (1.00, 0.0))
    _solve_arm_grip_ik(
        f.P,
        ik_blend=1.0,
        grip_off=(0.0, 0.0),
        hand_ft_deg=knuckle_roll,
        sh_x=-em_x * 0.14,
    )

    # Crimson jabot / cravat ruffle: soft trailing flutter lagging chest breath (+0.10 phase!)
    cr1 = pkey(u, (0.00, 0.0), (0.28, 3.4), (0.54, -4.2), (0.80, 3.0), (1.00, 0.0))
    cr2 = pkey(u, (0.00, 0.0), (0.36, 5.8), (0.62, -6.5), (0.88, 4.6), (1.00, 0.0))
    cr_sy = pkey(u, (0.00, 0.0), (0.32, 0.028), (0.74, -0.022), (1.00, 0.0))
    _set_cravat(f.P, r1=cr1, r2=cr2, sy=cr_sy, shx=-to_r * 0.45)

    # Long pale neck cranes vulture-like & inquisitively; chalky skull tilts with creepy aristocratic poise!
    nk_r = pkey(u, (0.00, 0.0), (0.18, 1.4), (0.36, -3.2), (0.62, 2.4), (0.84, -1.6), (1.00, 0.0))
    nk_x = pkey(u, (0.00, 0.0), (0.38, -4.5), (0.72, 2.8), (1.00, 0.0))
    f.P.add('neck', r=nk_r, x=nk_x)

    hd_r = pkey(
        u, (0.00, 0.0), (0.14, 1.0), (0.26, -6.8), (0.42, -5.8),
        (0.56, 3.2), (0.66, 4.6), (0.78, -2.2), (0.90, 1.2), (1.00, 0.0),
    )
    hd_shx = pkey(u, (0.00, 0.0), (0.28, -1.8), (0.64, 1.6), (1.00, 0.0))
    hd_shy = pkey(u, (0.00, 0.0), (0.30, 1.4), (0.66, -1.4), (1.00, 0.0))
    f.P.add('head_emerged', r=hd_r, shx=hd_shx, shy=hd_shy)

    # Eerie subtle breathing jaw micro-motion
    jaw_breath = max(0.0, pkey(u, (0.00, 0.0), (0.30, 0.28), (0.50, 0.14), (0.72, 0.22), (0.92, 0.0), (1.00, 0.0)))
    _set_jaw(f.P, open_amt=jaw_breath)

    # REAL stepped amber eye micro-saccades (hold -> sharp dart left -> squint-blink -> knife glance -> sweep!)
    ex = pkey(
        u,
        (0.00, 0.0), (0.11, 0.0),
        (0.14, -4.1), (0.36, -4.1),   # sharp saccade LOCK LEFT on player!
        (0.39, -3.6), (0.52, 0.8),    # slow eerie scan right
        (0.56, -2.9), (0.73, -2.9),   # dart down-left toward blade glint!
        (0.76, -4.0), (0.87, -3.8),   # quick warning snap back at player!
        (0.94, 0.0),  (1.00, 0.0),
    )
    ey = pkey(
        u,
        (0.00, 0.0), (0.11, 0.0),
        (0.14, 0.6),  (0.36, 0.6),
        (0.52, 0.2),
        (0.56, -2.7), (0.73, -2.7),   # eyeing the vermilion-wet palette knife
        (0.76, 0.4),  (0.92, 0.0), (1.00, 0.0),
    )
    esy = 1.0 + pkey(
        u,
        (0.00, 0.0), (0.14, -0.10), (0.35, -0.10),
        (0.41, -0.02), (0.445, -0.76), (0.485, 0.06),  # eerie crisp blink!
        (0.58, -0.22), (0.72, -0.20),
        (0.86, 0.0), (1.00, 0.0),
    )
    _set_eyes_emerged(f.P, x=ex, y=ey, sy=esy)

    # Knife arm: relaxed sinister poise + crisp 1-beat wrist-roll / blade-glint twitch @ u = 0.58..0.74!
    k_sh = pkey(u, (0.00, 0.0), (0.24, -6.5), (0.46, 3.2), (0.60, -8.5), (0.72, -10.0), (0.88, 2.0), (1.00, 0.0))
    k_el = pkey(u, (0.00, 0.0), (0.28, -5.5), (0.50, 4.2), (0.62, -9.0), (0.74, -4.5), (0.90, 1.5), (1.00, 0.0))
    k_wr = pkey(
        u, (0.00, 0.0), (0.30, -4.5), (0.54, 3.0),
        (0.59, -11.5), (0.65, 11.0), (0.70, -13.5), (0.77, 4.0), (0.92, -1.0), (1.00, 0.0),
    )
    kn_r = pkey(
        u, (0.00, 0.0), (0.32, -8.0), (0.54, 4.5),
        (0.60, -24.0), (0.66, 16.0), (0.71, -26.0), (0.79, 8.0), (0.93, -2.0), (1.00, 0.0),
    )
    kn_glint = bump(u, 0.61, 0.665, 0.72) * 0.06
    _apply_knife_arm(
        f.P, k_sh, k_el, k_wr, kn_r,
        sh_x=em_x * 0.22,
        kn_sx=kn_glint,
        kn_sy=-kn_glint * 0.45,
        wr_shx=pkey(u, (0.00, 0.0), (0.65, 3.2), (0.72, -2.8), (0.85, 0.0), (1.00, 0.0)),
    )

    # TRUE 4-strand travelling phase-offset viscous liquid wave across `coat_drips`!
    # Upper joined skirt (*1) flows coherently with gentle phase lag (zero pinch/inversion!),
    # while lower separated wet-oil tendrils (*2) whip freely left -> right (`L @ 0.22 -> CL @ 0.34 -> CR @ 0.46 -> R @ 0.58`)!
    c_l1  = pkey(u, (0.00, 0.0), (0.20,  4.4), (0.50, -1.2), (0.70, -4.6), (0.90, 1.4), (1.00, 0.0))
    c_l2  = pkey(u, (0.00, 0.0), (0.26,  9.8), (0.56, -2.8), (0.76, -9.8), (0.92, 2.8), (1.00, 0.0))
    c_cl1 = pkey(u, (0.00, 0.0), (0.16, -0.8), (0.31,  4.2), (0.60, -1.6), (0.79, -4.4), (1.00, 0.0))
    c_cl2 = pkey(u, (0.00, 0.0), (0.20, -2.6), (0.38,  8.6), (0.68, -3.2), (0.85, -8.6), (1.00, 0.0))
    c_cr1 = pkey(u, (0.00, 0.0), (0.18, -2.0), (0.42,  4.6), (0.70, -1.2), (0.86, -4.0), (1.00, 0.0))
    c_cr2 = pkey(u, (0.00, 0.0), (0.24, -5.8), (0.49, 10.6), (0.77, -2.8), (0.91, -9.2), (1.00, 0.0))
    c_r1  = pkey(u, (0.00, 0.0), (0.22, -2.6), (0.52,  4.4), (0.78,  0.8), (0.90, -3.2), (1.00, 0.0))
    c_r2  = pkey(u, (0.00, 0.0), (0.30, -7.8), (0.60,  9.8), (0.84,  1.8), (0.94, -6.8), (1.00, 0.0))
    sy_l  = pkey(u, (0.00, 0.0), (0.24, 0.045), (0.58, -0.024), (0.76, 0.042), (1.00, 0.0))
    sy_cl = pkey(u, (0.00, 0.0), (0.34, 0.038), (0.68, -0.022), (0.86, 0.035), (1.00, 0.0))
    sy_cr = pkey(u, (0.00, 0.0), (0.38, 0.056), (0.72, -0.026), (0.90, 0.040), (1.00, 0.0))
    sy_r  = pkey(u, (0.00, 0.0), (0.18, 0.048), (0.52, -0.024), (0.80, 0.036), (1.00, 0.0))
    _set_coat_4(
        f.P,
        r_l=(c_l1, c_l2), r_cl=(c_cl1, c_cl2), r_cr=(c_cr1, c_cr2), r_r=(c_r1, c_r2),
        sy_vals=(sy_l, sy_cl, sy_cr, sy_r),
        shx=pkey(u, (0.00, 0.0), (0.32, 1.8), (0.72, -1.8), (1.00, 0.0)),
    )

    # Staggered continuous gravity-driven falling oil drops (stretch -> detach -> fall -> fade -> reform!)
    dl_dy, dl_sx, dl_sy, dl_a, _ = _drip_fall_cycle(u, 0.56, 0.97, fall_dist=50.0)
    dm_dy, dm_sx, dm_sy, dm_a, dm_nk = _drip_fall_cycle(u, 0.26, 0.82, fall_dist=31.0)
    dr_dy, dr_sx, dr_sy, dr_a, _ = _drip_fall_cycle(u, 0.05, 0.52, fall_dist=42.0)

    f.P.add('drip_left', x=c_l2 * 0.25, y=dl_dy, sx=dl_sx - 1.0, sy=dl_sy - 1.0)
    f.P.add('drip_mid_top', x=c_cr2 * 0.25, y=dm_dy, sx=(dm_sx - 0.14 * dm_nk) - 1.0, sy=(dm_sy + 0.12 * dm_nk) - 1.0)
    f.P.add('drip_mid_drop', y=-7.5 * dm_nk, sx=0.14 * dm_nk, sy=-0.06 * dm_nk)
    # Upper hanging right glob swells right before `drip_right` detaches @ u ≈ 0.21, then snaps back!
    rt_sw = pkey(u, (0.00, 0.0), (0.19, 0.14), (0.25, -0.10), (0.38, 0.04), (0.68, 0.0), (1.00, 0.0))
    f.P.add('drip_right_top', x=c_r2 * 0.20, y=-3.5 * max(0.0, rt_sw), sx=-rt_sw * 0.45, sy=rt_sw)
    f.P.add('drip_right', x=c_r2 * 0.22, y=dr_dy, sx=dr_sx - 1.0, sy=dr_sy - 1.0)

    _set_emerged_alpha(f, 1.0, drips_a=(dl_a, dm_a, 1.0, dr_a))
    return f


# -----------------------------------------------------------------------------
# 2. idle_framed (2.40s, loop, Hidden INSIDE Painting — Intangible!)
#    Classic haunted-mansion living oil portrait:
#    - Recessed shadowbox inverse 2.5D parallax on `canvas_painted_flat`
#    - Unmistakable instant 2-frame eye darts + creepy half-lid blink on `eyes_flat`
#    - Faint wet-oil varnish ripple sheen (`0.08..0.18`) strictly behind `frame_rim_front`!
# -----------------------------------------------------------------------------
def idle_framed(t: float) -> Frame:
    f = Frame()
    u = (t / 2.40) % 1.0

    _set_emerged_alpha(f, 0.0, drips_a=0.0)
    _set_framed_alpha(f, 1.0)
    _set_slash(f, 0.0)
    _apply_framed_hidden_pose(f.P)

    # Eerily hushed taller hover with subtle ghostly 2.5D gallery yaw
    dfx = pkey(u, (0.00, 0.0), (0.28, -5.8), (0.54, 0.6), (0.80, 5.8), (1.00, 0.0))
    dfy = pkey(u, (0.00, 0.0), (0.25, 10.5), (0.52, -0.5), (0.78, -9.2), (1.00, 0.0))
    dfr = pkey(u, (0.00, 0.0), (0.31, 1.15), (0.75, -1.20), (1.00, 0.0))
    fsx = pkey(u, (0.00, 0.0), (0.28, -0.013), (0.78, 0.013), (1.00, 0.0))
    fshx = pkey(u, (0.00, 0.0), (0.34, 0.85), (0.78, -0.85), (1.00, 0.0))
    fshy = pkey(u, (0.00, 0.0), (0.28, 1.75), (0.78, -1.75), (1.00, 0.0))
    fx = _FR_FRAME_X + dfx
    fy = _FR_FRAME_Y + dfy
    f.P.add('frame_root', x=fx, y=fy)
    f.P.add('frame_tilt', r=_FR_FRAME_R + dfr, sx=fsx, shx=fshx, shy=fshy)
    _apply_shadow(f, fx, fy, sx_add=-0.08, alpha=0.84)

    # True recessed shadowbox inverse 2.5D parallax shift inside the wooden frame opening!
    f.P.add(
        'canvas_flat',
        x=-0.52 * dfx - 1.8 * fshy,
        y=-0.24 * dfy,
        sx=-fsx * 0.45,
        shy=-fshy * 0.25,
    )

    # SIGNATURE HAUNTED-PORTRAIT EYE-DARTS:
    # Long eerie stillness -> INSTANT 2-frame dart LEFT -> hold -> INSTANT dart UP-RIGHT ->
    # slow sinister half-lid blink -> snap back forward!
    ef_x = pkey(
        u,
        (0.00, 0.0),  (0.22, 0.0),     # creepy motionless stare
        (0.248, -4.8), (0.49, -4.8),   # instant 2-frame dart sideways LEFT!
        (0.518, 4.4),  (0.67, 4.4),    # instant 2-frame dart UP-RIGHT!
        (0.79, 4.2),
        (0.818, -4.3), (0.93, -4.2),   # snap back locking on player!
        (0.96, 0.0),   (1.00, 0.0),
    )
    ef_y = pkey(
        u,
        (0.00, 0.0),  (0.22, 0.0),
        (0.248, -0.4), (0.49, -0.4),
        (0.518, 2.5),  (0.67, 2.4),    # glancing eerily up-right
        (0.79, 1.6),
        (0.818, 0.2),  (0.93, 0.2),
        (0.96, 0.0),   (1.00, 0.0),
    )
    # Slow sinister half-lid blink @ u = 0.68..0.79
    ef_sy = 1.0 + pkey(
        u,
        (0.00, 0.0), (0.24, 0.0), (0.28, -0.14), (0.48, -0.14),
        (0.67, 0.0), (0.725, -0.78), (0.785, 0.04),
        (0.83, -0.16), (0.93, -0.14), (0.97, 0.0), (1.00, 0.0),
    )
    _set_eyes_flat(f.P, x=ef_x, y=ef_y, sy=ef_sy)

    # Faint slow breathing matte-gouache wet-varnish ripple pulse (0.08..0.18, crisp Rembrandt face!)
    veil_a = _FR_VEIL_BASE_A + 0.042 * math.sin(TAU * 2.0 * u) + 0.008 * math.sin(TAU * u)
    _set_veil(
        f,
        alpha=veil_a,
        rgb=(0.94, 0.98, 1.0),
        mid_r=3.2 * math.sin(TAU * u),
        mid_s=1.0 + 0.022 * math.sin(TAU * u),
        in_r=-5.4 * math.sin(TAU * u),
        in_s=1.0 - 0.028 * math.sin(TAU * u),
    )
    return f


# -----------------------------------------------------------------------------
# 3. retreat (0.72s, idle_loop(0) -> idle_framed(0), snap @ 0.36s)
#    Sequential viscous suck-in through wet oil varnish (NEVER uniform fade!):
#      0.00..0.14s: Startle & recoil (frame wood-rack, wide eyes, blade tucks tight across chest)
#      0.14..0.42s: Sequential depth pull-in:
#                   coat_drips/drops -> torso/cravat -> arm_knife/knife -> head (eyes linger!)
#                   -> left claw (`arm_grip`) peels desperately OFF gilded wood rim LAST!
#      0.34..0.72s: Oil vortex ripples damp down revealing crisp flat portrait!
# -----------------------------------------------------------------------------
def retreat(t: float) -> Frame:
    f = Frame()
    D = 0.72
    _set_slash(f, 0.0)

    # Startle jerk -> inward suction wobble -> smooth settle into exact idle_framed(0)
    suck_k = kick(t, 0.36, freq=6.8, damp=9.5) * hold(t, 0.35, 0.37, 0.52, 0.69)
    fx = key(t, (0.00, 0.0), (0.11, -13.0), (0.36, 26.0), (0.54, 11.0), (0.68, _FR_FRAME_X), (D, _FR_FRAME_X)) + 4.0 * suck_k
    fy = key(t, (0.00, 0.0), (0.11, -9.0), (0.36, 18.0), (0.54, 37.0), (0.68, _FR_FRAME_Y), (D, _FR_FRAME_Y))
    fr = key(t, (0.00, 0.0), (0.11, 4.8), (0.35, -7.8), (0.54, 1.6), (0.68, _FR_FRAME_R), (D, _FR_FRAME_R)) + 1.8 * suck_k
    fshx = key(t, (0.00, 0.0), (0.08, 4.2), (0.20, -2.2), (0.36, -5.8), (0.56, 1.4), (0.70, 0.0), (D, 0.0))
    fshy = key(t, (0.00, 0.0), (0.12, 3.0), (0.36, -5.5), (0.56, 1.5), (0.70, 0.0), (D, 0.0))
    fsx = 1.0 + key(t, (0.00, 0.0), (0.12, -0.025), (0.36, 0.042), (0.56, -0.018), (0.70, 0.0), (D, 0.0))
    f.P.add('frame_root', x=fx, y=fy)
    f.P.add('frame_tilt', r=fr, sx=fsx - 1.0, shx=fshx, shy=fshy)
    _apply_shadow(
        f, fx, fy,
        sx_add=lerp(0.0, -0.08, ease(seg(t, 0.28, 0.68))),
        alpha=lerp(1.0, 0.84, ease(seg(t, 0.28, 0.68))),
    )

    # Flattens asymmetrically along the tilted canvas plane (strictly positive scales!)
    pull = ease_in(seg(t, 0.14, 0.44))
    em_x = key(t, (0.00, 0.0), (0.10, -10.0), (0.22, 8.0), (0.42, _FR_EMERGE_X), (D, _FR_EMERGE_X))
    em_y = key(t, (0.00, 0.0), (0.10, -4.0), (0.26, 14.0), (0.44, _FR_EMERGE_Y), (D, _FR_EMERGE_Y))
    em_sx = lerp(1.0, _FR_EMERGE_SX, ease(seg(t, 0.15, 0.44)))
    em_sy = lerp(1.0, _FR_EMERGE_SY, ease(seg(t, 0.18, 0.46)))
    em_shy = lerp(0.0, _FR_EMERGE_SHY, ease(seg(t, 0.14, 0.44)))
    f.P.add('emerge_anchor', x=em_x, y=em_y, sx=em_sx - 1.0, sy=em_sy - 1.0, shy=em_shy)

    # Startle hunch into shoulders -> vampire-like pull back into the oil varnish
    f.P.add('torso', r=key(t, (0.00, 0.0), (0.11, 5.5), (0.34, -13.0), (0.50, -6.0), (D, -6.0)),
            shx=key(t, (0.00, 0.0), (0.11, 2.0), (0.34, -4.5), (0.52, 0.0), (D, 0.0)))
    f.P.add('chest_upper', r=key(t, (0.00, 0.0), (0.12, 4.5), (0.36, -10.5), (0.50, -4.0), (D, -4.0)))
    f.P.add('neck', r=key(t, (0.00, 0.0), (0.10, -5.0), (0.34, 7.0), (0.50, 0.0), (D, 0.0)),
            y=key(t, (0.00, 0.0), (0.11, -5.0), (0.34, -2.0), (0.50, 0.0), (D, 0.0)))
    f.P.add('head_emerged', r=key(t, (0.00, 0.0), (0.10, 8.0), (0.35, -14.0), (0.50, -6.0), (D, -6.0)))
    _set_jaw(f.P, open_amt=0.45 * bump(t, 0.02, 0.11, 0.28), clench=0.5 * hold(t, 0.26, 0.34, 0.42, 0.50))
    _set_eyes_emerged(
        f.P,
        x=-3.8 * hold(t, 0.03, 0.10, 0.40, 0.52),
        sx=1.0 + 0.20 * bump(t, 0.02, 0.10, 0.24),
        sy=key(t, (0.00, 1.0), (0.09, 1.24), (0.28, 0.62), (0.38, 0.48), (0.52, 1.0), (D, 1.0)),
    )

    # Cravat streams forward-left lagging the abrupt backward suck-in!
    cr_drag = bump(t, 0.12, 0.28, 0.44)
    _set_cravat(f.P, r1=-14.0 * cr_drag, r2=-20.0 * cr_drag, sy=0.08 * cr_drag, shx=-5.0 * cr_drag)

    # Knife arm snaps blade tightly across chest like drawing a cape shut (tip retracts last!)
    k_sh = key(t, (0.00, 0.0), (0.09, -14.0), (0.28, 48.0), (0.44, 42.0), (D, 42.0))
    k_el = key(t, (0.00, 0.0), (0.11, -8.0), (0.30, 32.0), (0.44, 26.0), (D, 26.0))
    k_wr = key(t, (0.00, 0.0), (0.13, -10.0), (0.33, 24.0), (0.46, 16.0), (D, 16.0))
    kn_r = key(t, (0.00, 0.0), (0.14, -18.0), (0.35, 30.0), (0.48, 20.0), (D, 20.0))
    _apply_knife_arm(f.P, k_sh, k_el, k_wr, kn_r, sh_x=18.0 * ease(seg(t, 0.14, 0.44)))

    # SIGNATURE DETAIL: Left claw stays IK-LOCKED clutching the right wooden molding while the body
    # pulls in (0.00..0.25s), then PEELS DESPERATELY OFF the wood and whips inward LAST (0.25..0.41s)!
    ik_w = 1.0 - ease_in(seg(t, 0.24, 0.37))
    trem_grip = math.sin(TAU * 24.0 * t) * hold(t, 0.18, 0.22, 0.30, 0.35)
    fk_g_sh = key(t, (0.00, 0.0), (0.24, 10.0), (0.38, -24.0), (0.50, -18.0), (D, -18.0))
    fk_g_el = key(t, (0.00, 0.0), (0.24, -14.0), (0.38, -26.0), (0.50, -22.0), (D, -22.0))
    fk_g_hd = key(t, (0.00, 0.0), (0.24, 14.0), (0.39, -22.0), (0.50, -14.0), (D, -14.0))
    _solve_arm_grip_ik(
        f.P,
        ik_blend=ik_w,
        grip_off=(0.0, 2.0 * trem_grip),
        hand_ft_deg=6.0 * ease(seg(t, 0.16, 0.28)) + 3.0 * trem_grip,
        sh_x=-14.0 * ease(seg(t, 0.18, 0.46)),
        fk_sh=fk_g_sh, fk_el=fk_g_el, fk_hd=fk_g_hd,
    )

    # 4-strand coat ribbons stream left & upward sequentially as they dissolve FIRST!
    tl = bump(t, 0.12, 0.26, 0.40)
    tr_r = bump(t, 0.10, 0.23, 0.38)
    _set_coat_4(
        f.P,
        r_l=(-14.0 * tl, -22.0 * tl),
        r_cl=(-11.0 * tl, -17.0 * tl),
        r_cr=(-13.0 * tr_r, -19.0 * tr_r),
        r_r=(-10.0 * tr_r, -16.0 * tr_r),
        sy_vals=(-0.10 * tl, -0.09 * tl, -0.12 * tr_r, -0.10 * tr_r),
        shx=-4.5 * tl,
    )
    # Reset invisible detached drop bones smoothly back to 0 once faded -> 0.0000px stance continuity!
    drop_env = ease(seg(t, 0.10, 0.28)) * (1.0 - ease(seg(t, 0.34, 0.52)))
    _apply_drops_whip(f.P, dx=-16.0 * drop_env, dy=22.0 * drop_env, r=-14.0 * drop_env, sy=-0.12 * drop_env)

    # SEQUENTIAL STAGGERED DISAPPEARANCE (viscous oil immersion!)
    a_drops  = 1.0 - ease(seg(t, 0.14, 0.27))
    a_coat   = 1.0 - ease(seg(t, 0.16, 0.30))
    a_torso  = 1.0 - ease(seg(t, 0.20, 0.35))
    a_cravat = 1.0 - ease(seg(t, 0.21, 0.36))
    a_arm_k  = 1.0 - ease(seg(t, 0.22, 0.36))
    a_knife  = 1.0 - ease(seg(t, 0.25, 0.37))
    a_head   = 1.0 - ease(seg(t, 0.24, 0.38))
    a_eyes   = 1.0 - ease(seg(t, 0.31, 0.42))   # glowing amber eyes linger staring at you!
    a_grip   = 1.0 - ease(seg(t, 0.30, 0.43))   # gripping left claw vanishes LAST!

    oil_w = ease(seg(t, 0.16, 0.40))
    em_rgb = (lerp(1.0, 0.56, oil_w), lerp(1.0, 0.72, oil_w), lerp(1.0, 0.86, oil_w))
    _set_emerged_alpha(
        f, 1.0, tint_rgb=em_rgb,
        eye_rgb=(1.0, 0.88, 0.52), eye_a=a_eyes,
        drips_a=a_drops,
        overrides={
            'coat_drips': a_coat,
            'torso_emerged': a_torso,
            'cravat_ruff': a_cravat,
            'arm_knife': a_arm_k,
            'palette_knife': a_knife,
            'head_emerged': a_head,
            'arm_grip': a_grip,
        },
    )

    # Flat portrait materializes smoothly as the oil surface settles (`0.34..0.56s`)
    # Envelope starts cleanly at 0.0 at t=0 so `eyes_flat` has exact 0.0000px stance continuity!
    fr_a = ease(seg(t, 0.33, 0.56))
    _set_framed_alpha(f, fr_a)
    f.P.add('canvas_flat', s=-0.04 * bump(t, 0.24, 0.34, 0.58))
    _set_eyes_flat(
        f.P,
        x=-3.8 * hold(t, 0.28, 0.36, 0.48, 0.68),
        sy=1.0 - 0.62 * hold(t, 0.28, 0.36, 0.42, 0.66),
    )

    # Matte-gouache concentric wet-oil vortex crests right at `0.36s` (strictly behind frame_rim_front!)
    veil_a = key(
        t, (0.00, 0.0), (0.14, 0.26), (0.28, 0.72), (0.36, 0.88),
        (0.50, 0.42), (0.66, _FR_VEIL_BASE_A), (D, _FR_VEIL_BASE_A),
    )
    swirl = key(t, (0.00, 0.0), (0.16, 0.35), (0.36, 1.0), (0.54, -0.22), (0.70, 0.0), (D, 0.0))
    _set_veil(
        f, alpha=veil_a, rgb=(0.94, 0.98, 1.0),
        mid_r=-13.5 * swirl,
        mid_s=1.0 - 0.075 * bump(t, 0.14, 0.34, 0.52) + 0.045 * bump(t, 0.34, 0.46, 0.68),
        mid_shx=-3.2 * swirl,
        in_r=-18.0 * swirl,
        in_s=1.0 - 0.15 * bump(t, 0.14, 0.34, 0.50) + 0.06 * bump(t, 0.34, 0.48, 0.68),
        in_x=4.0 * pull * (1.0 - ease(seg(t, 0.44, 0.68))),
    )
    return f


# -----------------------------------------------------------------------------
# 4. emerge_attack (1.18s, idle_framed(0) -> idle_loop(0), event `hit` @ 0.50s)
#    Terrifying Claw-Grab Frame Breach & Whip Cleave!
#      0.00..0.20s: Canvas awakening (eyes_flat flare bright amber, canvas & oil veil BULGE outward!)
#      0.20..0.36s: HANDS BREAK THROUGH FIRST! `arm_grip` SLAMS onto right wooden molding (IK locks
#                   @ 0.30s kicking frame back!), `palette_knife` + `arm_knife` tear out overhead,
#                   followed by skull -> torso/cravat -> dripping coat hem!
#      0.36..0.50s: Full-body fulcrum heave levering OFF the IK-locked left hand -> EXACT HIT @ 0.50s
#                   with 2-frame blade elongation smear!
#      0.50..0.56s: Crisp 4-frame HIT-STOP!
#      0.56..1.18s: Heavy hanging-frame pendulum rebound into exact idle_loop(0)!
# -----------------------------------------------------------------------------
def emerge_attack(t: float) -> Frame:
    f = Frame()
    D = 1.18

    # Taut anticipation shudder while bulging inside canvas (0.05..0.22s)
    bulge_shk = hold(t, 0.04, 0.11, 0.21, 0.27)
    shk_x = math.sin(TAU * 23.0 * t) * 5.8 * bulge_shk
    shk_y = math.cos(TAU * 19.0 * t) * 3.6 * bulge_shk
    shk_r = math.sin(TAU * 21.0 * t + 0.5) * 2.6 * bulge_shk

    # Physical claw-slam recoil when `arm_grip` grabs the right wooden rail @ 0.30s!
    grab_k = kick(t, 0.295, freq=12.0, damp=16.0) * hold(t, 0.29, 0.30, 0.36, 0.42)

    # Crisp 4-frame HIT-STOP micro-tremor (0.50..0.56s) + heavy impact ring-out!
    hs_env = hold(t, 0.495, 0.502, 0.558, 0.575)
    hs_x = math.sin(TAU * 42.0 * t) * 3.2 * hs_env
    hs_y = math.cos(TAU * 37.0 * t) * 2.2 * hs_env
    hit_k = kick(t, 0.56, freq=7.5, damp=9.0) * hold(t, 0.55, 0.57, 0.80, 1.06)

    # Heavy baroque frame hanging on an unseen wire:
    # tilts back on claw-slam (0.30s) -> rockets forward on breach cleave (0.50s) -> pendulum rebound!
    fx = key(
        t,
        (0.00, _FR_FRAME_X), (0.20, 26.0), (0.31, 40.0), (0.38, 16.0),
        (0.49, -68.0), (0.50, -72.0), (0.56, -71.0),
        (0.76, 18.0), (0.94, -8.5), (1.08, 2.5), (1.15, 0.0), (D, 0.0),
    ) + shk_x + 9.0 * grab_k + hs_x + 5.0 * hit_k
    fy = key(
        t,
        (0.00, _FR_FRAME_Y), (0.20, 38.0), (0.32, 32.0),
        (0.49, -18.0), (0.56, -17.0),
        (0.76, 15.0), (0.95, -5.0), (1.12, 0.0), (D, 0.0),
    ) + shk_y - 4.5 * grab_k + hs_y
    fr = key(
        t,
        (0.00, _FR_FRAME_R), (0.20, -6.5), (0.31, -10.5),
        (0.49, 11.2), (0.56, 10.8),
        (0.78, -5.2), (0.96, 2.4), (1.12, 0.0), (D, 0.0),
    ) + shk_r - 3.6 * grab_k + 1.8 * hit_k
    fshx = key(
        t, (0.00, 0.0), (0.20, -3.4), (0.31, -5.8),
        (0.49, 5.8), (0.56, 5.5), (0.80, -2.6), (1.00, 0.9), (1.14, 0.0), (D, 0.0),
    ) - 2.4 * grab_k
    fshy = key(
        t, (0.00, 0.0), (0.22, -3.5), (0.49, 5.2), (0.56, 4.9), (0.82, -2.0), (1.12, 0.0), (D, 0.0),
    )
    fsx = 1.0 + key(t, (0.00, 0.0), (0.22, 0.03), (0.49, -0.025), (0.56, -0.02), (0.88, 0.01), (1.12, 0.0), (D, 0.0))
    f.P.add('frame_root', x=fx, y=fy)
    f.P.add('frame_tilt', r=fr, sx=fsx - 1.0, shx=fshx, shy=fshy)
    _apply_shadow(
        f, fx, fy,
        sx_add=lerp(-0.08, 0.18, hold(t, 0.24, 0.50, 0.62, 1.06)),
        alpha=lerp(0.84, 1.0, ease(seg(t, 0.22, 0.44))),
    )

    # Flat portrait: amber eyes flare fierce & lock forward as membrane BULGES outward (1.0 -> 1.09!)
    fr_a = 1.0 - ease(seg(t, 0.24, 0.37))
    eye_hot = ease(seg(t, 0.02, 0.18))
    _set_framed_alpha(f, fr_a, eye_rgb=(1.0, lerp(1.0, 0.96, eye_hot), lerp(1.0, 0.38, eye_hot)))
    fr_reset = 1.0 - ease(seg(t, 0.42, 0.60))
    bulge_s = 0.095 * ease_in(seg(t, 0.03, 0.26)) * fr_reset
    f.P.add('canvas_flat', x=-6.0 * bulge_s * 10.0, s=bulge_s)
    _set_eyes_flat(
        f.P,
        x=-4.8 * ease_out(seg(t, 0.02, 0.11)) * fr_reset,
        sy=key(t, (0.00, 1.0), (0.10, 1.24), (0.22, 0.42), (0.30, 1.20), (0.42, 1.0), (D, 1.0)),
        sx=1.0 + 0.22 * hold(t, 0.04, 0.12, 0.24, 0.38),
    )

    # Full-body fulcrum heave: vaults boldly PAST frame toward camera (`em_s -> 1.12`)
    # while keeping shoulder within taut natural IK reach of the right gilded molding!
    em_x = key(
        t,
        (0.00, _FR_EMERGE_X), (0.20, _FR_EMERGE_X), (0.31, 4.0), (0.38, -18.0),
        (0.49, -46.0), (0.50, -49.0), (0.56, -48.0),
        (0.80, 14.0), (0.98, -5.0), (1.13, 0.0), (D, 0.0),
    ) + hs_x * 0.7
    em_y = key(
        t,
        (0.00, _FR_EMERGE_Y), (0.20, _FR_EMERGE_Y), (0.34, 18.0),
        (0.49, -20.0), (0.56, -19.0),
        (0.82, 10.0), (1.02, -3.0), (1.14, 0.0), (D, 0.0),
    ) + hs_y * 0.6
    em_sx = key(
        t,
        (0.00, _FR_EMERGE_SX), (0.20, _FR_EMERGE_SX), (0.32, 0.94),
        (0.49, 1.13), (0.56, 1.12), (0.82, 0.97), (1.08, 1.00), (D, 1.00),
    )
    em_sy = key(
        t,
        (0.00, _FR_EMERGE_SY), (0.20, _FR_EMERGE_SY), (0.32, 0.98),
        (0.49, 1.11), (0.56, 1.10), (0.82, 0.98), (1.08, 1.00), (D, 1.00),
    )
    em_shy = key(
        t, (0.00, _FR_EMERGE_SHY), (0.22, _FR_EMERGE_SHY), (0.38, -4.0),
        (0.49, 6.2), (0.56, 5.8), (0.84, -2.0), (1.12, 0.0), (D, 0.0),
    )
    f.P.add('emerge_anchor', x=em_x, y=em_y, sx=em_sx - 1.0, sy=em_sy - 1.0, shy=em_shy)

    # Torso & chest bold 2.5D forward twist leveraging off the locked left hand!
    sq = key(t, (0.00, 0.0), (0.36, -0.055), (0.49, 0.068), (0.56, 0.064), (0.88, -0.016), (1.12, 0.0), (D, 0.0))
    f.P.add(
        'torso',
        r=key(
            t, (0.00, -6.0), (0.24, -14.0), (0.37, -10.0), (0.49, 19.5),
            (0.56, 19.0), (0.82, -5.5), (1.00, 2.0), (1.14, 0.0), (D, 0.0),
        ) + 2.2 * hit_k,
        sx=sq, sy=-sq * 0.72,
        shx=key(t, (0.00, 0.0), (0.36, -3.5), (0.49, 5.5), (0.56, 5.2), (0.94, 0.0), (D, 0.0)),
    )
    f.P.add(
        'chest_upper',
        r=key(t, (0.00, -4.0), (0.26, -10.0), (0.39, -6.0), (0.49, 13.5), (0.56, 13.0), (0.84, -4.0), (1.14, 0.0), (D, 0.0)),
        shy=key(t, (0.00, 0.0), (0.37, -5.0), (0.49, 6.5), (0.56, 6.0), (0.96, 0.0), (D, 0.0)),
    )

    # HANDS BREAK THROUGH FIRST: left claw bursts out (0.19s) & SLAMS ONTO right gilded rail (`ik_blend -> 1.0` @ 0.30s!),
    # then stays 100% locked as the physical fulcrum for the vaulting cleave!
    ik_w = ease_out(seg(t, 0.21, 0.30))
    fk_g_sh = key(t, (0.00, -18.0), (0.20, -14.0), (0.27, 26.0), (0.34, 8.0), (D, 0.0))
    fk_g_el = key(t, (0.00, -22.0), (0.20, -20.0), (0.27, -28.0), (0.34, -8.0), (D, 0.0))
    fk_g_hd = key(t, (0.00, -14.0), (0.20, -12.0), (0.28, 18.0), (0.34, 0.0), (D, 0.0))
    g_sh_x = key(t, (0.00, -14.0), (0.22, -10.0), (0.31, 4.0), (0.49, 22.0), (0.56, 21.0), (0.88, -2.0), (1.12, 0.0), (D, 0.0))
    _solve_arm_grip_ik(
        f.P,
        ik_blend=ik_w,
        grip_off=(0.0, 0.0),
        hand_ft_deg=key(t, (0.00, 0.0), (0.30, 5.0), (0.50, -3.5), (0.56, -3.0), (0.92, 0.0), (D, 0.0)),
        sh_x=g_sh_x,
        fk_sh=fk_g_sh, fk_el=fk_g_el, fk_hd=fk_g_hd,
    )

    # Cravat whips violently right behind him on breach cleave, then swings forward & damps!
    cr_w = key(t, (0.00, 0.0), (0.28, 0.0), (0.52, 1.0), (0.60, 0.85), (0.84, -0.52), (1.02, 0.20), (1.15, 0.0), (D, 0.0))
    _set_cravat(f.P, r1=18.0 * cr_w, r2=26.0 * cr_w, sy=0.10 * max(0.0, cr_w), shx=6.0 * cr_w)

    # Neck, skull, jaw & glowing amber eyes lunging fiercely after the hands!
    f.P.add('neck', r=key(t, (0.00, 0.0), (0.32, -8.0), (0.51, 9.0), (0.57, 8.5), (0.88, -3.0), (1.14, 0.0), (D, 0.0)),
            x=key(t, (0.00, 0.0), (0.36, 4.0), (0.50, -9.0), (0.56, -8.5), (1.06, 0.0), (D, 0.0)))
    f.P.add(
        'head_emerged',
        r=key(
            t, (0.00, -6.0), (0.28, -18.0), (0.40, -14.0), (0.50, 21.0),
            (0.57, 20.0), (0.84, -7.5), (1.02, 2.5), (1.15, 0.0), (D, 0.0),
        ) + 3.2 * hit_k,
        shx=key(t, (0.00, 0.0), (0.38, -3.8), (0.50, 5.2), (0.57, 4.8), (1.02, 0.0), (D, 0.0)),
    )
    _set_jaw(
        f.P,
        open_amt=0.65 * bump(t, 0.26, 0.37, 0.46),     # fierce breach snarl!
        clench=0.90 * hold(t, 0.45, 0.49, 0.58, 0.78),  # jaw snaps clamped on impact!
    )
    _set_eyes_emerged(
        f.P,
        x=-4.3 * hold(t, 0.22, 0.28, 0.78, 1.10),
        sy=key(t, (0.00, 1.0), (0.32, 1.24), (0.48, 0.46), (0.57, 0.48), (0.86, 1.08), (1.12, 1.0), (D, 1.0)),
        sx=1.0 + 0.20 * bump(t, 0.26, 0.44, 0.76),
    )

    # 4-bone palette-knife whip: tears out overhead (`0.22..0.39s`) -> fast S-curve diagonal arc
    # hitting EXACTLY @ `0.50s` extending forward-left right inside the slash arc with 2-frame smear!
    k_sh = key(
        t,
        (0.00, 42.0), (0.20, 42.0), (0.32, -72.0), (0.39, -94.0), (0.42, -90.0),
        (0.49, -12.0), (0.50, -8.0), (0.56, -5.0), (0.65, 22.0),
        (0.86, -10.0), (1.02, 3.0), (1.14, 0.0), (D, 0.0),
    ) - 3.0 * hit_k
    k_el = key(
        t,
        (0.00, 26.0), (0.20, 26.0), (0.34, -36.0), (0.41, -34.0),
        (0.49, -4.0), (0.50, 0.0), (0.56, 3.0), (0.66, 18.0),
        (0.90, -6.5), (1.14, 0.0), (D, 0.0),
    )
    k_wr = key(
        t,
        (0.00, 16.0), (0.20, 16.0), (0.36, -34.0), (0.43, -30.0),
        (0.495, 8.0), (0.50, 12.0), (0.56, 14.0), (0.67, 28.0),
        (0.92, -8.0), (1.15, 0.0), (D, 0.0),
    )
    kn_r = key(
        t,
        (0.00, 20.0), (0.20, 20.0), (0.37, -48.0), (0.44, -44.0),
        (0.50, 18.0), (0.56, 20.0), (0.68, 42.0),
        (0.93, -12.0), (1.16, 0.0), (D, 0.0),
    ) + 6.0 * hit_k
    k_sh_x = key(t, (0.00, 18.0), (0.20, 18.0), (0.37, 8.0), (0.49, -22.0), (0.56, -20.0), (1.06, 0.0), (D, 0.0))
    # Crisp 2-frame blade elongation smear right through impact @ 0.50s!
    smear = bump(t, 0.455, 0.498, 0.545)
    _apply_knife_arm(
        f.P, k_sh, k_el, k_wr, kn_r,
        sh_x=k_sh_x,
        kn_sx=0.25 * smear + 0.06 * bump(t, 0.42, 0.52, 0.64),
        kn_sy=-0.08 * smear,
        wr_shx=8.5 * smear,
    )

    # 4-strand coat ribbons whip sharply RIGHT with staggered liquid follow-through!
    w_l  = key(t, (0.00, 0.0), (0.32, 0.0), (0.52, 1.0), (0.62, 0.85), (0.86, -0.45), (1.04, 0.16), (1.15, 0.0), (D, 0.0))
    w_cl = key(t, (0.00, 0.0), (0.34, 0.0), (0.55, 0.9), (0.66, 0.76), (0.89, -0.38), (1.06, 0.14), (1.16, 0.0), (D, 0.0))
    w_cr = key(t, (0.00, 0.0), (0.35, 0.0), (0.57, 1.05), (0.68, 0.82), (0.91, -0.42), (1.07, 0.14), (1.16, 0.0), (D, 0.0))
    w_r  = key(t, (0.00, 0.0), (0.36, 0.0), (0.59, 0.85), (0.70, 0.68), (0.93, -0.34), (1.08, 0.12), (1.17, 0.0), (D, 0.0))
    _set_coat_4(
        f.P,
        r_l=(16.0 * w_l, 24.0 * w_l),
        r_cl=(14.0 * w_cl, 20.0 * w_cl),
        r_cr=(16.0 * w_cr, 25.0 * w_cr),
        r_r=(13.0 * w_r, 19.0 * w_r),
        sy_vals=(0.14 * max(0.0, w_l), 0.11 * max(0.0, w_cl), 0.16 * max(0.0, w_cr), 0.12 * max(0.0, w_r)),
        shx=5.0 * w_l,
    )
    _apply_drops_whip(f.P, dx=22.0 * w_cr, dy=-14.0 * abs(w_cr), r=18.0 * w_cr, sy=0.22 * max(0.0, w_cr))

    # SEQUENTIAL HANDS-FIRST BREACH ALPHA!
    a_grip   = ease(seg(t, 0.17, 0.25))   # Left claw bursts out FIRST & pops clearly grabbing wood!
    a_knife  = ease(seg(t, 0.19, 0.28))   # Blood-tipped blade tears through!
    a_arm_k  = ease(seg(t, 0.21, 0.31))
    a_eyes   = ease(seg(t, 0.23, 0.31))
    a_head   = ease(seg(t, 0.25, 0.34))
    a_torso  = ease(seg(t, 0.27, 0.37))
    a_cravat = ease(seg(t, 0.28, 0.38))
    a_coat   = ease(seg(t, 0.31, 0.41))
    a_drops  = ease(seg(t, 0.36, 0.48))

    oil_fade = 1.0 - ease(seg(t, 0.26, 0.49))
    em_rgb = (lerp(1.0, 0.72, oil_fade), lerp(1.0, 0.86, oil_fade), lerp(1.0, 0.96, oil_fade))
    eye_flare = (1.0, lerp(1.0, 0.96, oil_fade), lerp(1.0, 0.42, oil_fade))
    _set_emerged_alpha(
        f, 1.0, tint_rgb=em_rgb, eye_rgb=eye_flare, eye_a=a_eyes, drips_a=a_drops,
        overrides={
            'arm_grip': a_grip,
            'palette_knife': a_knife,
            'arm_knife': a_arm_k,
            'head_emerged': a_head,
            'torso_emerged': a_torso,
            'cravat_ruff': a_cravat,
            'coat_drips': a_coat,
        },
    )

    # Gouache wet-oil ripple membrane bulges & erupts strictly behind `frame_rim_front`!
    veil_a = key(
        t, (0.00, _FR_VEIL_BASE_A), (0.14, 0.56), (0.26, 0.92),
        (0.38, 0.68), (0.56, 0.16), (0.68, 0.0), (D, 0.0),
    )
    erupt = bump(t, 0.04, 0.28, 0.64)
    _set_veil(
        f, alpha=veil_a, rgb=(0.96, 0.99, 1.0),
        mid_r=14.0 * erupt,
        mid_s=1.0 + 0.11 * erupt,
        mid_shx=3.5 * erupt,
        in_r=18.5 * erupt,
        in_s=1.0 + 0.18 * erupt,
        in_x=-10.0 * bump(t, 0.12, 0.32, 0.56),
    )

    # HUGE matte vermilion & ochre gouache cleave arc hugging the palette-knife tip @ 0.50s!
    sp_a = hold(t, 0.47, 0.50, 0.57, 0.76)
    sp_u = seg(t, 0.47, 0.76)
    _set_slash(
        f, alpha=sp_a * 0.98,
        x=-10.0 - 44.0 * ease_out(sp_u),
        y=34.0 - 48.0 * ease_out(sp_u),
        r=142.0 + 34.0 * ease_out(sp_u),
        sx=1.14 + 0.54 * ease_out(sp_u),
        sy=1.14 + 0.50 * ease_out(sp_u),
        shx=6.0 * (1.0 - sp_u),
    )
    return f


# -----------------------------------------------------------------------------
# 5. emerge_stagger (0.68s, idle_framed(0) -> idle_loop(0), snap @ 0.34s)
#    Violently yanked/spilled out when Still-Life shatters!
#    - Hard `shx` parallelogram wood-rack shockwave (0.00..0.16s)
#    - Spills head-first like a wet puppet, jaw agape, arms flailing (0.16..0.38s)
#    - Left claw frantically CATCHES the right gilded wooden rail (`ik_blend -> 1.0` @ 0.42s!)
#    - Pulls himself drunkenly upright with panting overshoot into exact idle_loop(0)!
# -----------------------------------------------------------------------------
def emerge_stagger(t: float) -> Frame:
    f = Frame()
    D = 0.68
    _set_slash(f, 0.0)

    j = kick(t, 0.08, freq=10.0, damp=10.5) * hold(t, 0.06, 0.10, 0.34, 0.54)
    # Secondary catch jerk when left claw grabs the right rail @ 0.42s!
    catch_k = kick(t, 0.41, freq=11.0, damp=15.0) * hold(t, 0.40, 0.42, 0.52, 0.64)

    fx = key(t, (0.00, _FR_FRAME_X), (0.11, -40.0), (0.26, -26.0), (0.44, 18.0), (0.58, -4.0), (0.65, 0.0), (D, 0.0)) + 7.5 * j - 6.0 * catch_k
    fy = key(t, (0.00, _FR_FRAME_Y), (0.13, -30.0), (0.30, -34.0), (0.48, 14.0), (0.64, 0.0), (D, 0.0)) - 4.5 * j
    fr = key(t, (0.00, _FR_FRAME_R), (0.12, 17.5), (0.28, 12.5), (0.46, -7.2), (0.60, 2.0), (0.66, 0.0), (D, 0.0)) + 4.2 * j
    # Hard parallelogram wood-rack shockwave!
    fshx = key(t, (0.00, 0.0), (0.09, 7.8), (0.19, -4.2), (0.32, 3.8), (0.48, -2.6), (0.64, 0.0), (D, 0.0))
    fshy = key(t, (0.00, 0.0), (0.11, 5.2), (0.28, -3.0), (0.48, 2.0), (0.64, 0.0), (D, 0.0))
    f.P.add('frame_root', x=fx, y=fy)
    f.P.add('frame_tilt', r=fr, shx=fshx, shy=fshy)
    _apply_shadow(
        f, fx, fy,
        sx_add=lerp(-0.08, 0.0, ease(seg(t, 0.10, 0.48))),
        alpha=lerp(0.84, 1.0, ease(seg(t, 0.10, 0.42))),
    )

    # Flat portrait ruptures out in shock
    fr_a = 1.0 - ease(seg(t, 0.10, 0.24))
    _set_framed_alpha(f, fr_a)
    fr_rst = 1.0 - ease(seg(t, 0.28, 0.44))
    _set_eyes_flat(f.P, sx=1.0 + 0.24 * fr_rst, sy=1.0 + 0.26 * fr_rst)

    # Spills head-first like a wet puppet -> caught by left hand -> heaves back upright!
    em_x = key(t, (0.00, _FR_EMERGE_X), (0.12, 14.0), (0.28, -56.0), (0.40, -34.0), (0.56, 10.0), (0.65, 0.0), (D, 0.0))
    em_y = key(t, (0.00, _FR_EMERGE_Y), (0.12, -10.0), (0.28, -52.0), (0.42, -26.0), (0.57, 10.0), (0.65, 0.0), (D, 0.0))
    em_sx = key(t, (0.00, _FR_EMERGE_SX), (0.14, 0.80), (0.29, 1.06), (0.48, 0.97), (0.64, 1.00), (D, 1.00))
    em_sy = key(t, (0.00, _FR_EMERGE_SY), (0.14, 0.94), (0.29, 1.04), (0.48, 0.98), (0.64, 1.00), (D, 1.00))
    em_shy = key(t, (0.00, _FR_EMERGE_SHY), (0.28, 6.0), (0.48, -2.5), (0.64, 0.0), (D, 0.0))
    f.P.add('emerge_anchor', x=em_x, y=em_y, sx=em_sx - 1.0, sy=em_sy - 1.0, shy=em_shy)

    pant = bump(t, 0.44, 0.55, 0.67)
    f.P.add('torso', r=key(t, (0.00, -6.0), (0.26, 25.0), (0.39, 16.0), (0.54, -7.0), (0.65, 0.0), (D, 0.0)) + 3.5 * j,
            sx=0.03 * pant, sy=-0.025 * pant)
    f.P.add('chest_upper', r=key(t, (0.00, -4.0), (0.28, 14.0), (0.44, -8.0), (0.65, 0.0), (D, 0.0)))

    # Left hand flails free in mid-air while spilling out (0.00..0.34s), then FRANTICALLY CATCHES
    # the right wooden molding (`ik_blend -> 1.0` locked @ 0.42s!)
    ik_w = ease_out(seg(t, 0.33, 0.42))
    fk_g_sh = key(t, (0.00, -18.0), (0.22, 34.0), (0.34, 24.0), (0.46, 0.0), (D, 0.0))
    fk_g_el = key(t, (0.00, -22.0), (0.24, 28.0), (0.35, -18.0), (0.46, 0.0), (D, 0.0))
    fk_g_hd = key(t, (0.00, -14.0), (0.25, -24.0), (0.36, 16.0), (0.46, 0.0), (D, 0.0))
    _solve_arm_grip_ik(
        f.P,
        ik_blend=ik_w,
        grip_off=(0.0, 0.0),
        hand_ft_deg=4.0 * catch_k,
        sh_x=lerp(-14.0, 0.0, ease(seg(t, 0.14, 0.40))) + 10.0 * bump(t, 0.32, 0.42, 0.60),
        fk_sh=fk_g_sh, fk_el=fk_g_el, fk_hd=fk_g_hd,
    )

    # Cravat flops outward head-first then snaps back!
    cf = key(t, (0.00, 0.0), (0.29, 1.0), (0.48, -0.55), (0.65, 0.0), (D, 0.0))
    _set_cravat(f.P, r1=18.0 * cf, r2=26.0 * cf, shx=6.0 * cf)

    # Head flops forward-then-up in wide-eyed shock, JAW AGAPE!
    f.P.add('neck', r=key(t, (0.00, 0.0), (0.22, -12.0), (0.36, 14.0), (0.54, -4.0), (0.65, 0.0), (D, 0.0)))
    f.P.add('head_emerged', r=key(t, (0.00, -6.0), (0.21, -24.0), (0.34, 21.0), (0.52, -8.0), (0.65, 0.0), (D, 0.0)) + 5.5 * j,
            shx=key(t, (0.00, 0.0), (0.24, 5.2), (0.44, -3.0), (0.64, 0.0), (D, 0.0)))
    _set_jaw(f.P, open_amt=0.95 * hold(t, 0.12, 0.22, 0.42, 0.62))
    _set_eyes_emerged(
        f.P,
        x=3.8 * math.sin(TAU * 8.5 * t) * hold(t, 0.14, 0.19, 0.44, 0.62),
        y=2.2 * bump(t, 0.14, 0.30, 0.56),
        sx=1.0 + 0.24 * hold(t, 0.12, 0.18, 0.44, 0.63),
        sy=1.0 + 0.26 * hold(t, 0.12, 0.18, 0.44, 0.63),
    )

    # Knife arm flails wildly for balance!
    k_sh = key(t, (0.00, 42.0), (0.18, -50.0), (0.30, -68.0), (0.48, 18.0), (0.64, 0.0), (D, 0.0)) - 6.5 * j
    k_el = key(t, (0.00, 26.0), (0.21, -30.0), (0.36, 22.0), (0.64, 0.0), (D, 0.0))
    k_wr = key(t, (0.00, 16.0), (0.24, -30.0), (0.40, 24.0), (0.66, 0.0), (D, 0.0))
    kn_r = key(t, (0.00, 20.0), (0.26, -40.0), (0.42, 32.0), (0.66, 0.0), (D, 0.0)) + 9.0 * j
    _apply_knife_arm(f.P, k_sh, k_el, k_wr, kn_r, sh_x=lerp(18.0, 0.0, ease(seg(t, 0.12, 0.40))))

    # 4-strand coat splashes out irregularly!
    fl = bump(t, 0.14, 0.31, 0.63)
    fl2 = bump(t, 0.18, 0.35, 0.65)
    _set_coat_4(
        f.P,
        r_l=(18.0 * fl, 25.0 * fl),
        r_cl=(12.0 * fl2, 18.0 * fl2),
        r_cr=(19.0 * fl, 26.0 * fl2),
        r_r=(14.0 * fl2, 21.0 * fl2),
        sy_vals=(0.12 * fl, 0.08 * fl2, 0.15 * fl, 0.10 * fl2),
    )
    _apply_drops_whip(f.P, dx=22.0 * fl, dy=-12.0 * fl, r=18.0 * fl, sy=0.18 * fl)

    # Head-first awkward spill alpha
    _set_emerged_alpha(
        f, 1.0,
        eye_a=ease(seg(t, 0.11, 0.22)),
        drips_a=ease(seg(t, 0.24, 0.38)),
        overrides={
            'head_emerged': ease(seg(t, 0.11, 0.23)),
            'arm_knife': ease(seg(t, 0.14, 0.26)),
            'palette_knife': ease(seg(t, 0.14, 0.26)),
            'cravat_ruff': ease(seg(t, 0.15, 0.28)),
            'torso_emerged': ease(seg(t, 0.16, 0.29)),
            'arm_grip': ease(seg(t, 0.17, 0.30)),
            'coat_drips': ease(seg(t, 0.20, 0.34)),
        },
    )

    veil_a = key(t, (0.00, _FR_VEIL_BASE_A), (0.12, 0.88), (0.30, 0.46), (0.50, 0.0), (D, 0.0))
    burst = bump(t, 0.04, 0.16, 0.48)
    _set_veil(f, alpha=veil_a, mid_r=15.0 * burst, mid_s=1.0 + 0.12 * burst, in_r=-16.0 * burst, in_s=1.0 + 0.16 * burst)
    return f


# -----------------------------------------------------------------------------
# 6. attack (1.10s, Emerged, event `hit` @ 0.48s) — Heavy Aristocratic Brace-Lunge Cleave
#    Distinct silhouette from `emerge_attack`:
#      - Reels back TIGHT inside frame shadow (left elbow bends deeply on IK-locked rail!)
#      - Coiled anticipation tremor (0.22..0.34s)
#      - Pushes explosively OFF the wooden molding (left arm snaps straight!), 2.5D torso twist!
#      - Ferocious low-to-high-to-down forehand cleave @ 0.48s + 4-frame hit-stop (0.48..0.54s)
#      - Signature regal blade-shake drip flick (0.72..0.88s) -> smooth recovery!
# -----------------------------------------------------------------------------
def attack(t: float) -> Frame:
    f = Frame()
    D = 1.10

    _set_emerged_alpha(f, 1.0)
    _set_framed_alpha(f, 0.0)
    _set_veil(f, 0.0)

    # Taut coiled anticipation tremor (0.22..0.34s)
    trem = math.sin(TAU * 21.0 * t) * hold(t, 0.21, 0.24, 0.33, 0.36)
    # Crisp 4-frame HIT-STOP micro-vibration (0.48..0.54s)
    hs_env = hold(t, 0.475, 0.482, 0.538, 0.555)
    hs_x = math.sin(TAU * 42.0 * t) * 2.8 * hs_env
    hs_y = math.cos(TAU * 37.0 * t) * 2.0 * hs_env
    hit_k = kick(t, 0.54, freq=8.0, damp=10.5) * hold(t, 0.53, 0.55, 0.74, 0.96)

    # Frame reels right-up on coil, drives boldly forward-left as nobleman pushes off!
    fx = key(
        t, (0.00, 0.0), (0.22, 28.0), (0.34, 32.0),
        (0.47, -48.0), (0.48, -52.0), (0.54, -51.0),
        (0.76, 12.0), (0.94, -3.5), (1.05, 0.0), (D, 0.0),
    ) + 2.2 * trem + hs_x + 4.5 * hit_k
    fy = key(
        t, (0.00, 0.0), (0.24, -12.0), (0.34, -10.0),
        (0.42, 16.0), (0.48, -18.0), (0.54, -17.0),
        (0.78, 10.0), (1.04, 0.0), (D, 0.0),
    ) + hs_y
    fr = key(
        t, (0.00, 0.0), (0.24, -6.5), (0.34, -7.8),
        (0.48, 9.6), (0.54, 9.2), (0.80, -3.0), (1.04, 0.0), (D, 0.0),
    ) + 1.2 * trem + 1.6 * hit_k
    fshx = key(t, (0.00, 0.0), (0.26, -3.8), (0.34, -4.4), (0.48, 5.2), (0.54, 4.9), (0.84, -1.5), (1.05, 0.0), (D, 0.0))
    fshy = key(t, (0.00, 0.0), (0.28, -4.2), (0.48, 4.8), (0.54, 4.5), (0.86, -1.2), (1.05, 0.0), (D, 0.0))
    f.P.add('frame_root', x=fx, y=fy)
    f.P.add('frame_tilt', r=fr, shx=fshx, shy=fshy)
    _apply_shadow(f, fx, fy, sx_add=0.13 * bump(t, 0.35, 0.50, 0.84))

    # Reels deep back-right into the frame shadow (+28px -> deeply bent left elbow!),
    # then explodes forward-left (-42px -> taut straightened left brace arm!)
    em_x = key(
        t, (0.00, 0.0), (0.22, 26.0), (0.34, 30.0),
        (0.47, -40.0), (0.48, -43.0), (0.54, -42.0),
        (0.78, 9.0), (1.04, 0.0), (D, 0.0),
    ) + 1.6 * trem + hs_x * 0.6
    em_y = key(
        t, (0.00, 0.0), (0.24, -14.0), (0.34, -12.0),
        (0.41, 14.0), (0.48, -16.0), (0.54, -15.0),
        (0.80, 8.0), (1.04, 0.0), (D, 0.0),
    )
    # 2.5D depth foreshortening: tucked back (sx 0.90) -> lunging out (sx 1.09)
    em_sx = 1.0 + key(t, (0.00, 0.0), (0.26, -0.09), (0.34, -0.10), (0.48, 0.09), (0.54, 0.085), (0.90, 0.0), (D, 0.0))
    em_sy = 1.0 + key(t, (0.00, 0.0), (0.26, -0.04), (0.48, 0.06), (0.54, 0.055), (0.90, 0.0), (D, 0.0))
    em_shy = key(t, (0.00, 0.0), (0.28, -5.8), (0.48, 6.2), (0.54, 5.8), (0.92, 0.0), (D, 0.0))
    f.P.add('emerge_anchor', x=em_x, y=em_y, sx=em_sx - 1.0, sy=em_sy - 1.0, shy=em_shy)

    # Coiled 2.5D aristocratic torso & upper chest twist (more regal upright lunge than wild emerge_attack!)
    sq = key(t, (0.00, 0.0), (0.28, -0.048), (0.48, 0.056), (0.54, 0.052), (0.90, 0.0), (D, 0.0))
    f.P.add(
        'torso',
        r=key(t, (0.00, 0.0), (0.24, -14.5), (0.34, -16.0), (0.48, 12.5), (0.54, 12.0), (0.82, -4.0), (1.04, 0.0), (D, 0.0)) + 1.4 * trem,
        sx=sq, sy=-sq * 0.78,
        shx=key(t, (0.00, 0.0), (0.28, -4.4), (0.48, 4.4), (0.54, 4.0), (0.92, 0.0), (D, 0.0)),
    )
    f.P.add(
        'chest_upper',
        r=key(t, (0.00, 0.0), (0.28, -11.5), (0.35, -12.5), (0.48, 9.0), (0.55, 8.5), (0.84, -3.0), (1.05, 0.0), (D, 0.0)),
        shy=key(t, (0.00, 0.0), (0.30, -6.2), (0.48, 6.2), (0.54, 5.8), (0.94, 0.0), (D, 0.0)),
    )

    # EXACT 2-bone IK: deeply bent elbow inside frame shadow @ 0.30s -> snaps straight pushing off wood @ 0.48s!
    _solve_arm_grip_ik(
        f.P,
        ik_blend=1.0,
        grip_off=(0.0, 0.0),
        hand_ft_deg=key(t, (0.00, 0.0), (0.28, 4.5), (0.48, -3.5), (0.54, -3.2), (0.92, 0.0), (D, 0.0)),
        sh_x=key(t, (0.00, 0.0), (0.28, -10.0), (0.48, 18.0), (0.54, 17.0), (1.02, 0.0), (D, 0.0)),
    )

    # Cravat snaps opposite torso velocity (and gives a delicate flutter during the blade-shake flick!)
    cr_w = key(t, (0.00, 0.0), (0.28, -0.75), (0.51, 1.0), (0.59, 0.80), (0.82, -0.35), (1.05, 0.0), (D, 0.0))
    _set_cravat(f.P, r1=15.0 * cr_w, r2=23.0 * cr_w, sy=0.08 * abs(cr_w), shx=5.0 * cr_w)

    # Neck, skull & jaw: lowers predatorily on coil -> snaps down-left on cleave -> regal disdain on flick!
    f.P.add('neck', r=key(t, (0.00, 0.0), (0.30, -8.0), (0.49, 8.5), (0.55, 8.0), (0.82, -2.5), (1.06, 0.0), (D, 0.0)))
    f.P.add(
        'head_emerged',
        r=key(
            t, (0.00, 0.0), (0.26, -12.0), (0.35, -14.0), (0.49, 17.0),
            (0.55, 16.5), (0.76, -8.0), (0.88, -5.0), (1.06, 0.0), (D, 0.0),
        ) + 1.5 * trem + 2.6 * hit_k,
        shx=key(t, (0.00, 0.0), (0.32, -3.4), (0.49, 4.6), (0.55, 4.2), (0.96, 0.0), (D, 0.0)),
    )
    _set_jaw(f.P, clench=0.92 * hold(t, 0.18, 0.28, 0.56, 0.72))
    _set_eyes_emerged(
        f.P,
        x=-4.2 * hold(t, 0.06, 0.18, 0.70, 0.98),
        y=key(t, (0.00, 0.0), (0.26, -1.8), (0.48, 0.6), (0.78, -2.4), (0.98, 0.0), (D, 0.0)),
        sy=key(t, (0.00, 1.0), (0.24, 0.44), (0.34, 0.42), (0.48, 0.38), (0.54, 0.40), (0.78, 0.78), (1.02, 1.0), (D, 1.0)),
        sx=1.0 + 0.16 * hold(t, 0.14, 0.26, 0.56, 0.82),
    )

    # Low-to-high-to-down forehand cleave (distinct from emerge_attack's straight overhead breach!)
    # PLUS signature regal double-wrist blade-shake drip flick at `0.72..0.88s`!
    flick_wr = pkey(seg(t, 0.72, 0.88), (0.00, 0.0), (0.24, -14.0), (0.50, 12.0), (0.76, -10.0), (1.00, 0.0)) if 0.72 < t < 0.88 else 0.0
    flick_kn = pkey(seg(t, 0.72, 0.89), (0.00, 0.0), (0.28, -28.0), (0.54, 22.0), (0.78, -18.0), (1.00, 0.0)) if 0.72 < t < 0.89 else 0.0

    k_sh = key(
        t, (0.00, 0.0), (0.14, 24.0), (0.25, -48.0), (0.34, -56.0),
        (0.41, -78.0), (0.47, -14.0), (0.48, -10.0), (0.54, -7.0),
        (0.64, 24.0), (0.74, -6.0), (0.88, -4.0), (1.04, 0.0), (D, 0.0),
    ) + 2.4 * trem - 3.0 * hit_k
    k_el = key(
        t, (0.00, 0.0), (0.16, 20.0), (0.28, -44.0), (0.35, -48.0),
        (0.47, -4.0), (0.54, 0.0), (0.65, 20.0), (0.82, -8.0), (1.05, 0.0), (D, 0.0),
    )
    k_wr = key(
        t, (0.00, 0.0), (0.18, 16.0), (0.31, -34.0), (0.37, -38.0),
        (0.48, 8.0), (0.54, 11.0), (0.66, 26.0), (0.74, 2.0), (1.05, 0.0), (D, 0.0),
    ) + flick_wr
    kn_r = key(
        t, (0.00, 0.0), (0.20, 24.0), (0.33, -46.0), (0.39, -50.0),
        (0.48, 16.0), (0.54, 20.0), (0.66, 40.0), (0.73, 4.0), (1.06, 0.0), (D, 0.0),
    ) + flick_kn + 5.0 * hit_k
    smear = bump(t, 0.435, 0.478, 0.525)
    _apply_knife_arm(
        f.P, k_sh, k_el, k_wr, kn_r,
        sh_x=key(t, (0.00, 0.0), (0.30, 18.0), (0.48, -22.0), (0.54, -20.0), (1.00, 0.0), (D, 0.0)),
        kn_sx=0.22 * smear,
        kn_sy=-0.07 * smear,
        wr_shx=7.5 * smear,
    )

    # 4-strand coat ribbons lag LEFT on coil, whip RIGHT sequentially on cleave!
    d1 = key(t, (0.00, 0.0), (0.30, -0.72), (0.50, 1.00), (0.59, 0.78), (0.84, -0.34), (1.05, 0.0), (D, 0.0))
    d2 = key(t, (0.00, 0.0), (0.33, -0.62), (0.53, 0.92), (0.63, 0.70), (0.87, -0.28), (1.06, 0.0), (D, 0.0))
    d3 = key(t, (0.00, 0.0), (0.35, -0.56), (0.55, 1.02), (0.65, 0.76), (0.89, -0.30), (1.07, 0.0), (D, 0.0))
    d4 = key(t, (0.00, 0.0), (0.37, -0.48), (0.57, 0.82), (0.67, 0.62), (0.91, -0.24), (1.07, 0.0), (D, 0.0))
    _set_coat_4(
        f.P,
        r_l=(14.0 * d1, 22.0 * d1),
        r_cl=(12.0 * d2, 18.0 * d2),
        r_cr=(14.0 * d3, 22.0 * d3),
        r_r=(11.0 * d4, 17.0 * d4),
        sy_vals=(0.11 * abs(d1), 0.09 * abs(d2), 0.13 * abs(d3), 0.10 * abs(d4)),
        shx=4.2 * d1,
    )
    _apply_drops_whip(f.P, dx=19.0 * d3, dy=-12.0 * abs(d3), r=15.0 * d3, sy=0.18 * abs(d3))

    # Crisp impasto vermilion-ochre fencer's cleave arc hugging blade tip @ `0.48s`!
    sp_a = hold(t, 0.45, 0.48, 0.55, 0.73)
    sp_u = seg(t, 0.45, 0.73)
    _set_slash(
        f, alpha=sp_a * 0.96,
        x=-6.0 - 42.0 * ease_out(sp_u),
        y=34.0 - 44.0 * ease_out(sp_u),
        r=140.0 + 34.0 * ease_out(sp_u),
        sx=1.04 + 0.52 * ease_out(sp_u),
        sy=1.06 + 0.48 * ease_out(sp_u),
        shx=5.0 * (1.0 - sp_u),
    )
    return f


# -----------------------------------------------------------------------------
# 7. slash_double (1.30s, Emerged, events `hit_1` @ 0.42s, `hit_2` @ 0.78s)
#    Fluid Figure-8 Painter's Double Whip (NEVER two copied single attacks!):
#      - Hit 1 (`0.42s`): Crisp rising BACKHAND diagonal slice (low-right -> high-left, 2f micro hit-stop)
#      - Flow (`0.46..0.66s`): Continuous overhead wrist-loop flourish above skull + opposite 2.5D yaw!
#      - Hit 2 (`0.78s`): Crushing overhead FOREHAND cleave down-left (stronger 4f hit-stop `0.78..0.84s`!)
#      - Left hand stays IK-LOCKED onto the right wooden molding throughout!
# -----------------------------------------------------------------------------
def slash_double(t: float) -> Frame:
    f = Frame()
    D = 1.30

    _set_emerged_alpha(f, 1.0)
    _set_framed_alpha(f, 0.0)
    _set_veil(f, 0.0)

    # 2-frame micro hit-stop @ 0.42s; stronger 4-frame hit-stop @ 0.78s!
    hs1 = hold(t, 0.415, 0.422, 0.448, 0.462)
    hs2 = hold(t, 0.775, 0.782, 0.838, 0.855)
    hx = math.sin(TAU * 42.0 * t) * (2.0 * hs1 + 3.4 * hs2)
    hy = math.cos(TAU * 37.0 * t) * (1.5 * hs1 + 2.4 * hs2)
    k2 = kick(t, 0.84, freq=7.8, damp=9.8) * hold(t, 0.83, 0.85, 1.05, 1.24)

    # Counter-rolling frame surging in continuous S-curve!
    fx = key(
        t, (0.00, 0.0), (0.24, 24.0), (0.41, -36.0), (0.45, -35.0),
        (0.61, 14.0), (0.77, -60.0), (0.84, -59.0),
        (1.06, 14.0), (1.22, 0.0), (D, 0.0),
    ) + hx + 5.0 * k2
    fy = key(
        t, (0.00, 0.0), (0.24, -20.0), (0.42, 18.0), (0.46, 19.0),
        (0.62, 32.0), (0.78, -24.0), (0.84, -23.0),
        (1.06, 12.0), (1.24, 0.0), (D, 0.0),
    ) + hy
    fr = key(
        t, (0.00, 0.0), (0.24, 6.2), (0.42, -6.8), (0.46, -7.2),
        (0.62, -10.2), (0.78, 11.8), (0.84, 11.4),
        (1.08, -3.5), (1.25, 0.0), (D, 0.0),
    ) + 2.0 * k2
    fshx = key(t, (0.00, 0.0), (0.24, 3.2), (0.42, -3.6), (0.62, -5.2), (0.78, 6.0), (0.84, 5.6), (1.10, -1.8), (1.25, 0.0), (D, 0.0))
    fshy = key(t, (0.00, 0.0), (0.24, 3.8), (0.42, -4.8), (0.62, -5.6), (0.78, 6.2), (0.84, 5.8), (1.10, -1.6), (1.25, 0.0), (D, 0.0))
    f.P.add('frame_root', x=fx, y=fy)
    f.P.add('frame_tilt', r=fr, shx=fshx, shy=fshy)
    _apply_shadow(f, fx, fy, sx_add=0.16 * max(bump(t, 0.34, 0.44, 0.56), bump(t, 0.68, 0.80, 1.08)))

    em_x = key(
        t, (0.00, 0.0), (0.24, 18.0), (0.41, -30.0), (0.45, -29.0),
        (0.61, 10.0), (0.77, -46.0), (0.84, -45.0),
        (1.08, 10.0), (1.25, 0.0), (D, 0.0),
    ) + hx * 0.6
    em_y = key(
        t, (0.00, 0.0), (0.24, -14.0), (0.42, 16.0),
        (0.62, 24.0), (0.78, -20.0), (0.84, -19.0),
        (1.08, 9.0), (1.25, 0.0), (D, 0.0),
    )
    em_sx = 1.0 + key(t, (0.00, 0.0), (0.24, -0.05), (0.42, 0.055), (0.62, -0.045), (0.78, 0.11), (0.84, 0.10), (1.20, 0.0), (D, 0.0))
    em_sy = 1.0 + key(t, (0.00, 0.0), (0.24, -0.03), (0.42, 0.05), (0.62, 0.02), (0.78, 0.08), (0.84, 0.075), (1.20, 0.0), (D, 0.0))
    # Opposite 2.5D yaw between Hit 1 rising backhand (`-5.5°`) and Hit 2 crushing forehand (`+6.5°`)!
    em_shy = key(t, (0.00, 0.0), (0.24, 4.5), (0.42, -5.5), (0.62, -6.2), (0.78, 6.6), (0.84, 6.2), (1.22, 0.0), (D, 0.0))
    f.P.add('emerge_anchor', x=em_x, y=em_y, sx=em_sx - 1.0, sy=em_sy - 1.0, shy=em_shy)

    sq = key(t, (0.00, 0.0), (0.24, 0.04), (0.42, -0.045), (0.62, -0.055), (0.78, 0.072), (0.84, 0.066), (1.20, 0.0), (D, 0.0))
    f.P.add(
        'torso',
        r=key(
            t, (0.00, 0.0), (0.24, 12.0), (0.42, -13.0), (0.46, -13.0),
            (0.62, -16.5), (0.78, 20.5), (0.84, 19.8), (1.10, -4.0), (1.26, 0.0), (D, 0.0),
        ) + 2.4 * k2,
        sx=sq, sy=-sq * 0.78,
        shx=key(t, (0.00, 0.0), (0.24, 3.2), (0.42, -3.8), (0.62, -4.6), (0.78, 5.5), (0.84, 5.0), (1.22, 0.0), (D, 0.0)),
    )
    f.P.add(
        'chest_upper',
        r=key(t, (0.00, 0.0), (0.26, 9.0), (0.43, -10.5), (0.63, -12.5), (0.78, 14.5), (0.84, 13.8), (1.12, -3.0), (1.26, 0.0), (D, 0.0)),
        shy=key(t, (0.00, 0.0), (0.42, -5.0), (0.62, -6.0), (0.78, 6.8), (0.84, 6.2), (1.22, 0.0), (D, 0.0)),
    )

    # Left hand stays IK-LOCKED on the right gilded rail acting as a fencer's pivot anchor!
    _solve_arm_grip_ik(
        f.P,
        ik_blend=1.0,
        grip_off=(0.0, 0.0),
        hand_ft_deg=key(t, (0.00, 0.0), (0.24, 4.0), (0.42, -3.0), (0.62, 4.0), (0.78, -4.5), (0.84, -4.0), (1.20, 0.0), (D, 0.0)),
        sh_x=key(t, (0.00, 0.0), (0.24, -6.0), (0.42, 12.0), (0.62, -4.0), (0.78, 22.0), (0.84, 21.0), (1.20, 0.0), (D, 0.0)),
    )

    cr_w = key(t, (0.00, 0.0), (0.27, -0.7), (0.45, 0.85), (0.64, -0.75), (0.81, 1.15), (1.06, -0.45), (1.26, 0.0), (D, 0.0))
    _set_cravat(f.P, r1=16.0 * cr_w, r2=25.0 * cr_w, sy=0.09 * abs(cr_w), shx=5.5 * cr_w)

    f.P.add('neck', r=key(t, (0.00, 0.0), (0.27, 5.0), (0.44, -6.5), (0.64, -8.5), (0.79, 9.5), (0.85, 9.0), (1.22, 0.0), (D, 0.0)))
    f.P.add(
        'head_emerged',
        r=key(
            t, (0.00, 0.0), (0.26, 10.5), (0.43, -13.5), (0.63, -17.5),
            (0.79, 21.0), (0.85, 20.0), (1.08, -6.5), (1.26, 0.0), (D, 0.0),
        ) + 3.2 * k2,
        shx=key(t, (0.00, 0.0), (0.26, 2.5), (0.43, -3.2), (0.63, -4.2), (0.79, 5.2), (1.24, 0.0), (D, 0.0)),
    )
    _set_jaw(
        f.P,
        open_amt=0.45 * bump(t, 0.50, 0.62, 0.72),
        clench=0.85 * max(hold(t, 0.36, 0.41, 0.46, 0.52), hold(t, 0.72, 0.77, 0.86, 1.02)),
    )
    _set_eyes_emerged(
        f.P,
        x=-4.3 * hold(t, 0.06, 0.18, 0.98, 1.24),
        y=key(t, (0.00, 0.0), (0.24, -2.8), (0.42, 2.6), (0.62, 3.0), (0.78, -2.5), (0.85, -2.2), (1.22, 0.0), (D, 0.0)),
        sy=key(t, (0.00, 1.0), (0.24, 0.62), (0.42, 0.46), (0.61, 1.16), (0.78, 0.40), (0.84, 0.42), (1.12, 1.0), (D, 1.0)),
    )

    # FIGURE-8 PAINTER'S DOUBLE WHIP:
    # Low-right coil (+50° sh @ 0.24s) -> rising backhand slice (-58° @ 0.42s, 2f stop)
    # -> effortless overhead wrist-loop flourish above skull (-96° sh, looping wrist @ 0.54..0.65s!)
    # -> crushing overhead forehand cleave (+12° @ 0.78s, 4f stop -> +32° follow-through)!
    k_sh = key(
        t,
        (0.00, 0.0), (0.23, 50.0), (0.28, 48.0),
        (0.41, -56.0), (0.42, -59.0), (0.45, -60.0),
        (0.55, -82.0), (0.63, -98.0), (0.67, -94.0),
        (0.77, -10.0), (0.78, -6.0), (0.84, -3.0), (0.94, 28.0),
        (1.12, -8.0), (1.25, 0.0), (D, 0.0),
    ) - 3.6 * k2
    k_el = key(
        t,
        (0.00, 0.0), (0.26, 28.0),
        (0.42, -28.0), (0.45, -28.0),
        (0.56, -42.0), (0.65, -34.0),
        (0.78, 2.0), (0.84, 5.0), (0.95, 22.0),
        (1.14, -5.0), (1.26, 0.0), (D, 0.0),
    )
    # Continuous looping wrist flourish between 0.46s and 0.66s (sweeps -32° -> +18° -> -34°!)
    k_wr = key(
        t,
        (0.00, 0.0), (0.28, 28.0),
        (0.42, -30.0), (0.45, -30.0),
        (0.54, 18.0), (0.65, -34.0),
        (0.78, 12.0), (0.84, 14.0), (0.95, 32.0),
        (1.15, -6.0), (1.26, 0.0), (D, 0.0),
    )
    kn_r = key(
        t,
        (0.00, 0.0), (0.30, 44.0),
        (0.42, -46.0), (0.46, -44.0),
        (0.56, 36.0), (0.66, -48.0),
        (0.78, 20.0), (0.84, 24.0), (0.96, 46.0),
        (1.16, -10.0), (1.28, 0.0), (D, 0.0),
    ) + 6.5 * k2
    sm1 = bump(t, 0.37, 0.418, 0.46)
    sm2 = bump(t, 0.73, 0.778, 0.83)
    _apply_knife_arm(
        f.P, k_sh, k_el, k_wr, kn_r,
        sh_x=key(t, (0.00, 0.0), (0.24, 16.0), (0.42, -16.0), (0.62, 10.0), (0.78, -22.0), (0.84, -20.0), (1.22, 0.0), (D, 0.0)),
        kn_sx=0.18 * sm1 + 0.27 * sm2,
        kn_sy=-0.06 * sm1 - 0.09 * sm2,
        wr_shx=-6.5 * sm1 + 9.0 * sm2,
    )

    # Staggered 4-strand coat ribbons whipping through the figure-8!
    w1 = key(t, (0.00, 0.0), (0.26, -0.75), (0.44, 0.90), (0.64, -0.68), (0.80, 1.18), (1.06, -0.40), (1.26, 0.0), (D, 0.0))
    w2 = key(t, (0.00, 0.0), (0.29, -0.65), (0.47, 0.82), (0.67, -0.58), (0.83, 1.08), (1.09, -0.34), (1.27, 0.0), (D, 0.0))
    w3 = key(t, (0.00, 0.0), (0.31, -0.58), (0.49, 0.94), (0.69, -0.52), (0.85, 1.16), (1.11, -0.36), (1.28, 0.0), (D, 0.0))
    w4 = key(t, (0.00, 0.0), (0.33, -0.48), (0.51, 0.76), (0.71, -0.44), (0.87, 0.92), (1.13, -0.28), (1.28, 0.0), (D, 0.0))
    _set_coat_4(
        f.P,
        r_l=(14.0 * w1, 22.0 * w1),
        r_cl=(12.0 * w2, 18.0 * w2),
        r_cr=(15.0 * w3, 23.0 * w3),
        r_r=(11.0 * w4, 17.0 * w4),
        sy_vals=(0.12 * abs(w1), 0.10 * abs(w2), 0.14 * abs(w3), 0.11 * abs(w4)),
        shx=4.8 * w1,
    )
    _apply_drops_whip(f.P, dx=21.0 * w3, dy=-14.0 * abs(w3), r=17.0 * w3, sy=0.20 * abs(w3))

    # Dual contrasting impasto slashes: Hit 1 crisp RISING backhand -> Hit 2 MASSIVE overhead cleave!
    if t < 0.64:
        a1 = hold(t, 0.39, 0.42, 0.47, 0.59)
        u1 = seg(t, 0.39, 0.59)
        _set_slash(
            f, alpha=a1 * 0.92,
            x=-36.0 - 44.0 * ease_out(u1),
            y=98.0 + 78.0 * ease_out(u1),
            r=102.0 - 40.0 * ease_out(u1),
            sx=0.86 + 0.48 * ease_out(u1),
            sy=0.90 + 0.46 * ease_out(u1),
            shx=-6.0 * (1.0 - u1),
        )
    else:
        a2 = hold(t, 0.75, 0.78, 0.86, 1.04)
        u2 = seg(t, 0.75, 1.04)
        _set_slash(
            f, alpha=a2 * 0.98,
            x=-10.0 - 48.0 * ease_out(u2),
            y=36.0 - 50.0 * ease_out(u2),
            r=144.0 + 36.0 * ease_out(u2),
            sx=1.18 + 0.62 * ease_out(u2),
            sy=1.20 + 0.58 * ease_out(u2),
            shx=7.0 * (1.0 - u2),
        )
    return f


# -----------------------------------------------------------------------------
# 8. hurt (0.50s, Emerged) — Parallelogram Frame Wood-Rack + IK-Clamped Whiplash & Hiss
# -----------------------------------------------------------------------------
def hurt(t: float) -> Frame:
    f = Frame()
    D = 0.50

    _set_emerged_alpha(f, 1.0)
    _set_framed_alpha(f, 0.0)
    _set_slash(f, 0.0)

    j = kick(t, 0.04, freq=12.0, damp=12.0) * hold(t, 0.03, 0.05, 0.28, 0.45)

    fx = key(t, (0.00, 0.0), (0.055, 38.0), (0.15, 32.0), (0.33, -10.0), (0.47, 0.0), (D, 0.0)) + 5.0 * j
    fy = key(t, (0.00, 0.0), (0.055, 14.0), (0.18, -11.0), (0.35, 5.5), (0.47, 0.0), (D, 0.0))
    fr = key(t, (0.00, 0.0), (0.055, -12.0), (0.17, -8.5), (0.35, 4.2), (0.48, 0.0), (D, 0.0)) + 3.0 * j
    # Punchy parallelogram wood-rack shear distortion!
    fshx = key(t, (0.00, 0.0), (0.05, -7.8), (0.14, 3.8), (0.24, -2.6), (0.36, 1.4), (0.48, 0.0), (D, 0.0))
    fshy = key(t, (0.00, 0.0), (0.055, -4.8), (0.17, 2.2), (0.36, -1.0), (0.48, 0.0), (D, 0.0))
    f.P.add('frame_root', x=fx, y=fy)
    f.P.add('frame_tilt', r=fr, shx=fshx, shy=fshy)
    _apply_shadow(f, fx, fy)

    # Brief oil-surface shiver behind his back as he slams against the canvas membrane!
    shv = bump(t, 0.02, 0.09, 0.36)
    _set_veil(f, alpha=0.34 * shv, mid_r=-7.0 * shv, mid_s=1.0 + 0.06 * shv, in_r=9.0 * shv, in_s=1.0 - 0.07 * shv)

    # Torso snaps hard back against canvas membrane while IK-clamped left hand keeps him from flying off!
    f.P.add(
        'emerge_anchor',
        x=key(t, (0.00, 0.0), (0.055, 28.0), (0.17, 22.0), (0.35, -7.0), (0.48, 0.0), (D, 0.0)),
        sx=key(t, (0.00, 0.0), (0.055, -0.07), (0.34, 0.02), (0.48, 0.0), (D, 0.0)),
        shy=key(t, (0.00, 0.0), (0.055, -5.0), (0.34, 1.8), (0.48, 0.0), (D, 0.0)),
    )
    f.P.add(
        'torso',
        r=key(t, (0.00, 0.0), (0.055, -16.5), (0.16, -12.0), (0.35, 4.8), (0.48, 0.0), (D, 0.0)) + 2.5 * j,
        sx=key(t, (0.00, 0.0), (0.055, 0.055), (0.35, -0.018), (0.48, 0.0), (D, 0.0)),
        sy=key(t, (0.00, 0.0), (0.055, -0.045), (0.35, 0.014), (0.48, 0.0), (D, 0.0)),
    )
    f.P.add('chest_upper', r=key(t, (0.00, 0.0), (0.05, -11.0), (0.17, -7.5), (0.36, 3.2), (0.48, 0.0), (D, 0.0)))

    # Left claw CLAMPED TIGHT on the right gilded rail preventing knock-off!
    _solve_arm_grip_ik(
        f.P,
        ik_blend=1.0,
        grip_off=(0.0, 0.0),
        hand_ft_deg=key(t, (0.00, 0.0), (0.06, 5.5), (0.34, -2.0), (0.48, 0.0), (D, 0.0)),
        sh_x=key(t, (0.00, 0.0), (0.06, -8.0), (0.46, 0.0), (D, 0.0)),
    )

    cr_w = key(t, (0.00, 0.0), (0.09, -1.0), (0.24, 0.65), (0.46, 0.0), (D, 0.0))
    _set_cravat(f.P, r1=16.0 * cr_w, r2=24.0 * cr_w, shx=5.0 * cr_w)

    # +0.04s delayed chalky-skull whiplash + HISSING JAW!
    f.P.add('neck', r=key(t, (0.00, 0.0), (0.04, 4.0), (0.12, -12.0), (0.34, 4.8), (0.48, 0.0), (D, 0.0)))
    f.P.add(
        'head_emerged',
        r=key(t, (0.00, 0.0), (0.04, 7.5), (0.13, -24.0), (0.24, -12.0), (0.36, 8.0), (0.48, 0.0), (D, 0.0)) + 4.8 * j,
        shx=key(t, (0.00, 0.0), (0.04, 2.8), (0.13, -5.2), (0.36, 2.0), (0.48, 0.0), (D, 0.0)),
    )
    _set_jaw(f.P, open_amt=0.88 * hold(t, 0.02, 0.07, 0.22, 0.42))
    _set_eyes_emerged(
        f.P,
        x=key(t, (0.00, 0.0), (0.07, 3.6), (0.22, 2.4), (0.44, 0.0), (D, 0.0)),
        sy=key(t, (0.00, 1.0), (0.022, 1.24), (0.065, 0.20), (0.21, 0.24), (0.36, 0.96), (0.48, 1.0), (D, 1.0)),
    )

    # Staggered arm & knife recoil
    _apply_knife_arm(
        f.P,
        sh=key(t, (0.00, 0.0), (0.09, -34.0), (0.22, -18.0), (0.46, 0.0), (D, 0.0)) + 4.5 * j,
        el=key(t, (0.00, 0.0), (0.12, -20.0), (0.47, 0.0), (D, 0.0)),
        wr=key(t, (0.00, 0.0), (0.15, 20.0), (0.48, 0.0), (D, 0.0)),
        kn=key(t, (0.00, 0.0), (0.18, 34.0), (0.48, 0.0), (D, 0.0)) - 7.5 * j,
    )

    # 4-strand coat drips splash sideways out of phase & rebound!
    s1 = key(t, (0.00, 0.0), (0.09, -1.05), (0.23, 0.62), (0.45, 0.0), (D, 0.0))
    s2 = key(t, (0.00, 0.0), (0.11, -0.92), (0.26, 0.54), (0.46, 0.0), (D, 0.0))
    s3 = key(t, (0.00, 0.0), (0.13, -1.00), (0.28, 0.58), (0.47, 0.0), (D, 0.0))
    s4 = key(t, (0.00, 0.0), (0.15, -0.82), (0.30, 0.46), (0.48, 0.0), (D, 0.0))
    _set_coat_4(
        f.P,
        r_l=(14.0 * s1, 22.0 * s1), r_cl=(12.0 * s2, 18.0 * s2),
        r_cr=(14.0 * s3, 21.0 * s3), r_r=(11.0 * s4, 16.0 * s4),
        shx=4.5 * s1,
    )
    _apply_drops_whip(f.P, dx=20.0 * s2, dy=-8.0 * abs(s2), r=16.0 * s2, sy=0.14 * abs(s2))
    return f


# -----------------------------------------------------------------------------
# 9. hurt_framed (0.50s, Hidden INSIDE Painting — Intangible deflection!)
#    Classic gallery-wall nail rattle + staggered surface-tension oil wave ripple
#    across `canvas_painted_flat` & `paint_ripple_veil` + angry glaring amber eyes!
# -----------------------------------------------------------------------------
def hurt_framed(t: float) -> Frame:
    f = Frame()
    D = 0.50

    _set_emerged_alpha(f, 0.0, drips_a=0.0)
    _set_framed_alpha(f, 1.0)
    _set_slash(f, 0.0)
    _apply_framed_hidden_pose(f.P)

    # Sharp nail-rattle pendulum swing pivoting slightly higher on unseen wire!
    swing = kick(t, 0.015, freq=9.2, damp=8.4) * hold(t, 0.00, 0.025, 0.34, 0.49)
    fx = _FR_FRAME_X + key(t, (0.00, 0.0), (0.055, 22.0), (0.16, -12.0), (0.28, 7.0), (0.39, -3.0), (0.48, 0.0), (D, 0.0)) + 4.5 * swing
    fy = _FR_FRAME_Y + key(t, (0.00, 0.0), (0.055, 9.0), (0.18, -7.0), (0.34, 3.5), (0.47, 0.0), (D, 0.0))
    fr = _FR_FRAME_R + key(t, (0.00, 0.0), (0.06, -14.5), (0.17, 10.5), (0.28, -6.2), (0.38, 3.0), (0.48, 0.0), (D, 0.0)) + 2.2 * swing
    fshx = key(t, (0.00, 0.0), (0.05, -5.5), (0.14, 3.0), (0.26, -1.8), (0.46, 0.0), (D, 0.0))
    f.P.add('frame_root', x=fx, y=fy)
    f.P.add('frame_tilt', r=fr, shx=fshx, shy=-2.2 * swing)
    _apply_shadow(f, fx, fy, sx_add=-0.08, alpha=0.84)

    # Surface-tension oil wave running across the painted bust (harmless clang off wet varnished oil!)
    rip_in = kick(t, 0.01, freq=10.5, damp=7.8) * hold(t, 0.0, 0.02, 0.34, 0.48)
    rip_mid = kick(t, 0.055, freq=9.5, damp=8.2) * hold(t, 0.04, 0.06, 0.36, 0.49)
    f.P.add(
        'canvas_flat',
        x=4.5 * rip_in,
        sx=0.045 * rip_in,
        sy=-0.038 * rip_in,
        shx=3.5 * rip_mid,
    )

    # Flat portrait amber eyes flinch-blink shut then snap back GLARING ANGRILY at attacker!
    ef_sy = key(t, (0.00, 1.0), (0.035, 0.20), (0.13, 0.22), (0.22, 0.48), (0.34, 0.52), (0.47, 1.0), (D, 1.0))
    ef_x = key(t, (0.00, 0.0), (0.07, 3.4), (0.21, -4.6), (0.36, -4.4), (0.48, 0.0), (D, 0.0))
    _set_eyes_flat(f.P, x=ef_x, sy=ef_sy, sx=1.0 + 0.14 * hold(t, 0.18, 0.24, 0.36, 0.47))

    # Travelling concentric matte-gouache oil-ripple ward flash (inner ring -> outer ring wave!)
    flash = bump(t, 0.00, 0.07, 0.44)
    veil_a = _FR_VEIL_BASE_A + 0.62 * flash
    _set_veil(
        f, alpha=veil_a, rgb=(0.94, 0.99, 1.0),
        mid_r=10.0 * rip_mid,
        mid_s=1.0 + 0.095 * rip_mid,
        mid_shx=3.2 * rip_mid,
        in_r=-14.0 * rip_in,
        in_s=1.0 + 0.14 * rip_in,
    )
    return f


# -----------------------------------------------------------------------------
# 10. die (1.00s, Emerged)
#     Desperate Frame-Clutch Erasure + Heavy Multi-Bounce Newtonian Floor Crash!
#       0.00..0.42s: Nobleman convulses & gets dragged backward into smeared dark oil;
#                    LEFT CLAW CLINGS DESPERATELY trembling to the right gilded rim
#                    (`ik_blend = 1.0` until 0.33s) before snapping off & vanishing LAST!
#       0.42..1.00s: Suddenly empty & lifeless, heavy gilded frame plummets off its hook,
#                    tilting CCW so BOTTOM-LEFT corner slams `y=0` FIRST (`crash 1 @ 0.66s`
#                    with wood-rack `shx` jolt!), rebounding & toppling CW under gravity to
#                    slap its RIGHT side down (`clatter bounce 2 @ 0.82s`), settling heavily
#                    skewed on the corridor floor (`min_y >= +2.0px`, zero clipping!) with a
#                    faint ghostly portrait smudge remaining on the empty canvas!
# -----------------------------------------------------------------------------
def die(t: float) -> Frame:
    f = Frame()
    D = 1.00
    _set_slash(f, 0.0)

    # Phase 1 (0.00..0.34s): Desperate convulsion & claw-tremor as magic breaks
    shud_env = hold(t, 0.01, 0.04, 0.28, 0.38)
    sz1 = math.sin(TAU * 18.0 * t) * shud_env
    sz2 = math.sin(TAU * 23.0 * t + 0.9) * shud_env

    # Phase 2 (0.10..0.42s): Dragged helplessly backward into smeared dark oil — LEFT CLAW LAST!
    melt = ease_in(seg(t, 0.08, 0.42))
    eye_flick = (0.55 + 0.45 * math.sin(t * 68.0)) * (1.0 - ease(seg(t, 0.06, 0.28)))
    dim_w = ease(seg(t, 0.08, 0.38))
    em_rgb = (lerp(1.0, 0.30, dim_w), lerp(1.0, 0.32, dim_w), lerp(1.0, 0.38, dim_w))
    eye_rgb = (
        lerp(1.0, 0.16, 1.0 - eye_flick),
        lerp(0.86, 0.14, 1.0 - eye_flick),
        lerp(0.48, 0.14, 1.0 - eye_flick),
    )

    a_drops  = 1.0 - ease(seg(t, 0.14, 0.30))
    a_coat   = 1.0 - ease(seg(t, 0.14, 0.31))
    a_torso  = 1.0 - ease(seg(t, 0.18, 0.34))
    a_cravat = 1.0 - ease(seg(t, 0.19, 0.35))
    a_arm_k  = 1.0 - ease(seg(t, 0.20, 0.36))
    a_knife  = 1.0 - ease(seg(t, 0.22, 0.37))
    a_head   = 1.0 - ease(seg(t, 0.22, 0.38))
    a_eyes   = 1.0 - ease(seg(t, 0.18, 0.33))
    a_grip   = 1.0 - ease(seg(t, 0.32, 0.42))   # Desperate trembling claw snaps off & vanishes LAST!
    _set_emerged_alpha(
        f, 1.0, tint_rgb=em_rgb, eye_rgb=eye_rgb, eye_a=a_eyes, drips_a=a_drops,
        overrides={
            'coat_drips': a_coat,
            'torso_emerged': a_torso,
            'cravat_ruff': a_cravat,
            'arm_knife': a_arm_k,
            'palette_knife': a_knife,
            'head_emerged': a_head,
            'arm_grip': a_grip,
        },
    )

    # Faint eerie extinguished ghost smudge remaining on the empty fallen canvas (zero eye glow!)
    rem_a = 0.28 * ease(seg(t, 0.34, 0.56)) * (1.0 - 0.32 * ease(seg(t, 0.68, 1.00)))
    _set_framed_alpha(f, rem_a, tint_rgb=(0.46, 0.48, 0.54), eye_a=0.0)
    f.P.add('canvas_flat', sy=-0.04 * ease(seg(t, 0.36, 0.72)), shx=4.5 * ease(seg(t, 0.36, 0.82)))

    # Dark swirling matte-gouache oil smear as he gets dragged back in (strictly behind frame_rim_front!)
    veil_a = 0.78 * bump(t, 0.10, 0.32, 0.52)
    sw = bump(t, 0.08, 0.34, 0.54)
    _set_veil(
        f, alpha=veil_a, rgb=(0.48, 0.56, 0.66),
        mid_r=-15.0 * sw, mid_s=1.0 - 0.09 * sw,
        in_r=-19.0 * sw, in_s=1.0 - 0.16 * sw,
    )

    # Emerged body slumps & gets yanked back-right into dark smeared oil (strictly positive scales!)
    f.P.add(
        'emerge_anchor',
        x=36.0 * melt + 4.5 * sz1,
        y=-52.0 * melt - 6.0 * shud_env,
        sx=max(0.46, 1.0 - 0.42 * melt) - 1.0,
        sy=max(0.52, 1.0 - 0.36 * melt) - 1.0,
        shy=-7.5 * melt,
    )
    f.P.add('torso', r=-15.0 * melt + 5.0 * sz1)
    f.P.add('chest_upper', r=11.0 * melt + 4.0 * sz2)
    _set_cravat(f.P, r1=-14.0 * melt + 6.0 * sz1, r2=-20.0 * melt + 9.0 * sz2)
    f.P.add('neck', r=-6.0 * melt)
    f.P.add('head_emerged', r=24.0 * melt + 8.5 * sz2, shx=-4.5 * melt)
    _set_jaw(f.P, open_amt=0.98 * hold(t, 0.03, 0.10, 0.34, 0.44))
    _set_eyes_emerged(f.P, sy=lerp(1.0, 0.22, ease(seg(t, 0.06, 0.28))))
    _apply_knife_arm(
        f.P,
        sh=40.0 * melt + 9.0 * sz1,
        el=26.0 * melt,
        wr=28.0 * melt,
        kn=42.0 * melt,
    )

    # LEFT CLAW CLINGS DESPERATELY TO RIGHT WOODEN MOLDING trembling until `0.33s`, then snaps inside!
    grip_ik = 1.0 - ease_in(seg(t, 0.32, 0.40))
    _solve_arm_grip_ik(
        f.P,
        ik_blend=grip_ik,
        grip_off=(0.0, 3.2 * sz2),
        hand_ft_deg=5.0 * sz1 + 8.0 * ease(seg(t, 0.16, 0.32)),
        sh_x=-8.0 * melt,
        fk_sh=-26.0, fk_el=-28.0, fk_hd=-22.0,
    )

    # Coherent phase-lagged upper-skirt shudder + energetic independent tendril tips (ZERO inversions!)
    sza = math.sin(TAU * 18.0 * t - 0.25) * shud_env
    szb = math.sin(TAU * 18.0 * t - 0.50) * shud_env
    szc = math.sin(TAU * 18.0 * t - 0.75) * shud_env
    _set_coat_4(
        f.P,
        r_l=(8.0 * sz1, 16.0 * sz1), r_cl=(7.5 * sza, 15.0 * sza),
        r_cr=(8.0 * szb, 16.0 * szb), r_r=(7.0 * szc, 14.0 * szc),
        sy_vals=(0.20 * melt, 0.16 * melt, 0.24 * melt, 0.18 * melt),
    )
    _apply_drops_whip(f.P, dy=-28.0 * melt, sy=0.26 * melt)

    # Phase 3 (0.42..1.00s): Heavy Gilded Frame Plummets -> Crash 1 (BL corner @ 0.66s) ->
    # Rebound & Newtonian CW Topple -> Crash 2 (Right side slaps floor @ 0.82s) -> Clatter Settle!
    fall_u = seg(t, 0.42, 0.66)
    fall_g = fall_u * fall_u

    # Wood-rack shear jolt on BOTH heavy floor impacts (0.66s & 0.82s!)
    jolt1 = kick(t, 0.66, freq=14.0, damp=18.0) * hold(t, 0.655, 0.662, 0.72, 0.78)
    jolt2 = kick(t, 0.82, freq=15.0, damp=19.0) * hold(t, 0.815, 0.822, 0.90, 0.97)
    fshx = -7.8 * jolt1 + 6.2 * jolt2 + 4.8 * ease(seg(t, 0.72, 0.92))
    fshy = 2.8 * jolt1 - 2.4 * jolt2

    # Rotation:
    #   0.42s: +6° tipping loose off invisible wire
    #   0.66s: +28° BOTTOM-LEFT corner slams corridor floor FIRST!
    #   0.73s: -14° rebounds & torques CW as heavy foreground right rail wins gravity!
    #   0.82s: -82° RIGHT side slaps hard down onto stone floor!
    #   0.87s: -75.5° clatter bounce 2!
    #   0.92s: -82.5° second slap -> micro settle at -81.5° heavily skewed & dead!
    fr = key(
        t,
        (0.00, 0.0),
        (0.22, -5.5),
        (0.35, -1.5),
        (0.42, 6.0),
        (0.56, 21.0),
        (0.66, 28.0),
        (0.73, -16.0),
        (0.82, -82.0),
        (0.87, -75.5),
        (0.92, -82.5),
        (0.96, -80.8),
        (D, -81.5),
    ) + 3.2 * sz1

    fsx = lerp(1.0, 0.96, ease(seg(t, 0.66, 0.84)))
    fsy = lerp(1.0, 0.88, ease(seg(t, 0.66, 0.84)))  # grounded 2.5D floor foreshortening

    bnc1 = math.sin(math.pi * seg(t, 0.66, 0.82)) * 28.0 if 0.66 < t < 0.82 else 0.0
    bnc2 = math.sin(math.pi * seg(t, 0.82, 0.92)) * 12.0 if 0.82 < t < 0.92 else 0.0
    bnc3 = math.sin(math.pi * seg(t, 0.92, 0.98)) * 3.2 if 0.92 < t < 0.98 else 0.0
    bnc = bnc1 + bnc2 + bnc3

    # Exact algebraic floor lock accounting for FULL shear + scale + rotation -> opaque min_y ≈ +3.2px!
    min_y_zero = _frame_min_y_at(fr, sx=fsx, sy=fsy, shx=fshx, shy=fshy)
    dy_grounded = 0.2 - min_y_zero
    hover_dy = 7.0 * shud_env + 10.0 * bump(t, 0.30, 0.38, 0.46)
    fy = lerp(hover_dy, dy_grounded, fall_g) + bnc if t < 0.66 else (dy_grounded + bnc)
    fx = key(
        t, (0.00, 0.0), (0.24, 10.0), (0.42, 4.0),
        (0.66, -26.0), (0.82, 24.0), (0.94, 30.0), (D, 30.0),
    ) + 4.0 * sz2

    f.P.add('frame_root', x=fx, y=fy)
    f.P.add('frame_tilt', r=fr, sx=fsx - 1.0, sy=fsy - 1.0, shx=fshx, shy=fshy)

    # Wide grounded floor shadow tracking squarely beneath the fallen frame!
    sdx = key(t, (0.00, 0.0), (0.42, 4.0), (0.66, -14.0), (0.84, 58.0), (D, 58.0))
    ssx = lerp(0.0, 0.72, ease(seg(t, 0.48, 0.84)))
    ssy = lerp(0.0, 0.18, ease(seg(t, 0.56, 0.84)))
    f.P.add('ground_shadow', x=sdx, sx=ssx, sy=ssy)
    _set_rgba(f, 'ground_shadow', 1.0, 1.0, 1.0, 1.0)
    return f


# -----------------------------------------------------------------------------
# Registry — 10 Core Clips + 4 Compatibility Aliases = 14 Total Clips
# -----------------------------------------------------------------------------
CLIPS = [
    ('idle_loop',      2.40, True),
    ('idle_framed',    2.40, True),
    ('retreat',        0.72, False),
    ('emerge_attack',  1.18, False),
    ('emerge_stagger', 0.68, False),
    ('attack',         1.10, False),
    ('slash_double',   1.30, False),
    ('hurt',           0.50, False),
    ('hurt_framed',    0.50, False),
    ('die',            1.00, False),
    # Standard NThingsSpineCreatureVisuals compatibility aliases (zero warnings!)
    ('cast',           1.10, False),
    ('power_up',       0.72, False),
    ('summon',         0.68, False),
    ('revive',         0.68, False),
]

ANIMS = {name: (dur, loop) for name, dur, loop in CLIPS}

FUNCS = {
    'idle_loop':      idle_loop,
    'idle_framed':    idle_framed,
    'retreat':        retreat,
    'emerge_attack':  emerge_attack,
    'emerge_stagger': emerge_stagger,
    'attack':         attack,
    'slash_double':   slash_double,
    'hurt':           hurt,
    'hurt_framed':    hurt_framed,
    'die':            die,
    'cast':           attack,
    'power_up':       retreat,
    'summon':         emerge_stagger,
    'revive':         emerge_stagger,
}

EVENTS = {
    'attack':        [('hit', 0.48)],
    'cast':          [('hit', 0.48)],
    'emerge_attack': [('hit', 0.50)],
    'slash_double':  [('hit_1', 0.42), ('hit_2', 0.78)],
}
