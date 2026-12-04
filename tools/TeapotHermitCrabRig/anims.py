"""Principal-Animator V2 Master Pass — 60Hz Kinematics for ThingsTeapotHermitCrab (茶壶寄居蟹).

All 10 required Spine 4.2 clips (`default_mix = 0.16`, 60Hz export, Barricade + Attack/Defend overhaul):
  1. `idle_loop`         (2.60s, loop=True)  — Weighted porcelain sway, 0-slide 2-bone IK foot-planted stance shift,
                                               deliberate crusher claw guard-heft + snapping anticipation twitch,
                                               independent right pincer fidget, staggered curious eyestalk glances &
                                               micro-blinks, refined translucent ambient spout steam curl.
  2. `boiling_idle_loop` (1.30s, loop=True)  — Unmistakable high-pressure simmering kettle guard (Barricade stance)!
                                               Rhythmic +27..+31px asymmetric tilting brass-lid whistle pops with crisp
                                               metallic clank-settle rebounds, pressurized ceramic swell & micro-tremble,
                                               continuous multi-layered painterly translucent steam from BOTH spout and
                                               popping lid rim (emergent above dome, soft alpha <= 0.56), braced claws &
                                               tense squinted eyestalks, 0-slide wide IK stance.
  3. `attack`            (1.15s, loop=False, hit @ 0.40s) — CLAW_PINCH_MOVE (Attack+Defend): rear rock (-13°), high
                                               crusher hoist with jaw snapping WIDE OPEN (+47°) & crisp anticipation
                                               hang -> explosive tripod-gait scuttling lunge -> CRUSHING PINCER SLAM
                                               SHUT (-16.5°) + `claw_smear` + 3-frame hitstop + +23px lid shockwave ->
                                               brief fortified shell-hunch guard pulse before recovering!
  4. `multi_attack`      (1.35s, loop=False, hit @ 0.36s, hit @ 0.72s) — SCALDING_POUR_MOVE (Attack+Defend): dramatic
                                               hind-leg heave pitching teapot sharply forward-left (+24..+28°), firing
                                               TWO rhythmic pressurized boiling-tea `scalding_jet` surges with recoil
                                               kickback, wild rattling lid & billowing inter-blast steam -> fortified
                                               barricade stance settle!
  5. `cast`              (1.35s, loop=False, hit @ 0.36s, hit @ 0.72s) — Maps cleanly to `multi_attack`!
  6. `power_up`          (1.20s, loop=False, hit @ 0.42s) — BREW_SHELL_MOVE (Attack+Defend): rear-up & coil back on
                                               hind legs -> explosive scuttling forward shell-bash dash (`hit @ 0.42s`,
                                               `claw_smear` + 3-frame hitstop) -> heavy defensive barricade floor slam
                                               (crab, eyes, legs & claws tuck tightly under slammed pot as brass lid
                                               pops wildly with hot steam!) -> smooth settle into `boiling_idle_loop`!
  7. `hurt`              (0.50s, loop=False) — Sharp ceramic shock recoil; brass lid hops +25.5px and double-clatters
                                               back onto rim; startled eyestalk duck & defensive claw flinch!
  8. `die`               (1.25s, loop=False) — Theatrical pressurized blowout spasm -> brass lid launches sky-high and
                                               spins with real gravity bounce settling flat on carpet to the right;
                                               heavy porcelain pot tumbles forward-left onto floorboards cleanly grounded!
  9. `summon`            (0.85s, loop=False) — Heavy porcelain pot starts crouched flat on floor, rumbles awake, then
                                               crab legs heave it up with a defiant pincer clack, lid hop & spout puff!
 10. `revive`            (0.85s, loop=False) — Maps cleanly to `summon`!
"""
from __future__ import annotations

import math
from motion import (
    C,
    asym_pop,
    bell,
    breath,
    clamp,
    ease_out,
    lerp,
    pulse_bell,
    seg,
    shake,
    smooth,
    smoother,
    solve_2bone,
    wave,
    window,
)
from rigdef import (
    BODY_ROOT,
    CRAB_BODY_PIVOT,
    LEG_FL_HIP,
    LEG_FL_KNEE,
    LEG_FL_TIP,
    LEG_FR_HIP,
    LEG_FR_KNEE,
    LEG_FR_TIP,
    LEG_ML_HIP,
    LEG_ML_KNEE,
    LEG_ML_TIP,
    LEG_MR_HIP,
    LEG_MR_KNEE,
    LEG_MR_TIP,
    LID_PIVOT,
    ORIGIN,
    SHELL_ROOT,
)
from rigutil import Frame, Pose

TAU = 2.0 * math.pi

# Refined translucent Mega Crit gouache VFX palette tints
STEAM_RGB = (0.99, 0.97, 0.93)
STEAM_HOT_RGB = (1.00, 0.95, 0.87)
JET_RGB = (1.00, 0.93, 0.82)
SMEAR_RGB = (1.00, 0.92, 0.78)


def _S(p: tuple[float, float]) -> tuple[float, float]:
    return (p[0] - ORIGIN[0], ORIGIN[1] - p[1])


def _vec(a: tuple[float, float], b: tuple[float, float]) -> tuple[float, float]:
    return (b[0] - a[0], b[1] - a[1])


def _len(v: tuple[float, float]) -> float:
    return math.hypot(v[0], v[1])


def _ang_deg(v: tuple[float, float]) -> float:
    return math.degrees(math.atan2(v[1], v[0]))


def _rot2(v: tuple[float, float], deg: float) -> tuple[float, float]:
    rad = math.radians(deg)
    c, s = math.cos(rad), math.sin(rad)
    return (c * v[0] - s * v[1], s * v[0] + c * v[1])


# Setup Spine-space coordinates for 2-bone walking leg IK
_BODY_S = _S(BODY_ROOT)
_SHELL_S = _S(SHELL_ROOT)
_LID_S = _S(LID_PIVOT)
_CRAB_S = _S(CRAB_BODY_PIVOT)

_SHELL_IN_BODY = _vec(_BODY_S, _SHELL_S)
_LID_IN_SHELL = _vec(_SHELL_S, _LID_S)
_CRAB_IN_BODY = _vec(_BODY_S, _CRAB_S)


def _leg_geom(hip_p, knee_p, tip_p, bend_sign: float):
    hs, ks, ts = _S(hip_p), _S(knee_p), _S(tip_p)
    return dict(
        hip_in_crab=_vec(_CRAB_S, hs),
        tip_rest=ts,
        L1=_len(_vec(hs, ks)),
        L2=_len(_vec(ks, ts)),
        a10=_ang_deg(_vec(hs, ks)),
        a20=_ang_deg(_vec(ks, ts)),
        bend=bend_sign,
    )


# Bend signs matched to each leg's anatomical rest knee curvature!
# FL & ML knees bulge LEFT (-X) -> bend_sign = -1.0; MR & FR knees arch UP-RIGHT (+X,+Y) -> bend_sign = +1.0!
_LEGS = {
    'fl': _leg_geom(LEG_FL_HIP, LEG_FL_KNEE, LEG_FL_TIP, -1.0),
    'ml': _leg_geom(LEG_ML_HIP, LEG_ML_KNEE, LEG_ML_TIP, -1.0),
    'mr': _leg_geom(LEG_MR_HIP, LEG_MR_KNEE, LEG_MR_TIP, +1.0),
    'fr': _leg_geom(LEG_FR_HIP, LEG_FR_KNEE, LEG_FR_TIP, +1.0),
}


def _crab_world_matrix(P: Pose) -> tuple[float, float, float, float, float, float]:
    """Exact 2x3 affine world matrix `(m00, m01, tx, m10, m11, ty)` of `crab_body` (matching Spine's `W_body @ M_crab`)."""
    br = P.get('body_root', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
    cb = P.get('crab_body', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))

    b_r = math.radians(br[0])
    bc, bs = math.cos(b_r), math.sin(b_r)
    b00, b01 = bc * br[3], -bs * br[4]
    b10, b11 = bs * br[3], bc * br[4]
    btx, bty = _BODY_S[0] + br[1], _BODY_S[1] + br[2]

    c_r = math.radians(cb[0])
    cc, cs = math.cos(c_r), math.sin(c_r)
    c00, c01 = cc * cb[3], -cs * cb[4]
    c10, c11 = cs * cb[3], cc * cb[4]
    ctx, cty = _CRAB_IN_BODY[0] + cb[1], _CRAB_IN_BODY[1] + cb[2]

    m00 = b00 * c00 + b01 * c10
    m01 = b00 * c01 + b01 * c11
    m10 = b10 * c00 + b11 * c10
    m11 = b10 * c01 + b11 * c11
    tx = b00 * ctx + b01 * cty + btx
    ty = b10 * ctx + b11 * cty + bty
    return (m00, m01, tx, m10, m11, ty)


def _shell_world_xform(P: Pose) -> tuple[tuple[float, float], float, float, float]:
    """Compute world position, rotation, and scales of `shell_root`."""
    br = P.get('body_root', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
    sh = P.get('shell_root', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
    bx = _BODY_S[0] + br[1]
    by = _BODY_S[1] + br[2]
    br_r = br[0]
    sx_loc = (_SHELL_IN_BODY[0] + sh[1]) * br[3]
    sy_loc = (_SHELL_IN_BODY[1] + sh[2]) * br[4]
    off = _rot2((sx_loc, sy_loc), br_r)
    return (bx + off[0], by + off[1]), br_r + sh[0], br[3] * sh[3], br[4] * sh[4]


def _apply_legs_ik(
    P: Pose,
    targets: dict[str, tuple[float, float]],
    max_hip: float = 52.0,
    max_knee: float = 52.0,
) -> None:
    """Affine-exact 2-bone IK in `crab_body` unscaled local space -> SUB-PIXEL ZERO FOOT SLIDING!"""
    m00, m01, tx, m10, m11, ty = _crab_world_matrix(P)
    det = m00 * m11 - m01 * m10
    if abs(det) < 1e-8:
        det = 1e-8
    inv_det = 1.0 / det

    for k, g in _LEGS.items():
        dx, dy = targets.get(k, (0.0, 0.0))
        wx = g['tip_rest'][0] + dx - tx
        wy = g['tip_rest'][1] + dy - ty
        # Invert `W_crab` exactly so non-uniform squash/stretch on `crab_body` causes 0.00px foot drift!
        tip_local = (
            (m11 * wx - m01 * wy) * inv_det,
            (-m10 * wx + m00 * wy) * inv_det,
        )
        hr, kr = solve_2bone(
            g['hip_in_crab'],
            tip_local,
            g['L1'],
            g['L2'],
            g['a10'],
            g['a20'],
            g['bend'],
            0.0,
            max_hip_delta=max_hip,
            max_knee_delta=max_knee,
        )
        P.add(f'leg_{k}_u', r=hr)
        P.add(f'leg_{k}_tip', r=kr)


def _set_vfx(f: Frame, name: str, rgb: tuple[float, float, float], alpha: float) -> None:
    f.extra.setdefault('slot_rgba', {})[name] = (rgb[0], rgb[1], rgb[2], clamp(alpha))


def _place_lid_world(P: Pose, wx: float, wy: float, wrot: float) -> None:
    """Compute exact `teapot_lid` local transform (child of `shell_root`) to land at exact world `(wx, wy, wrot)`."""
    (sx, sy), srot, ssx, ssy = _shell_world_xform(P)
    dx_w, dy_w = wx - sx, wy - sy
    loc = _rot2((dx_w, dy_w), -srot)
    lx = loc[0] / max(ssx, 1e-4) - _LID_IN_SHELL[0]
    ly = loc[1] / max(ssy, 1e-4) - _LID_IN_SHELL[1]
    P.add('teapot_lid', r=wrot - srot, x=lx, y=ly)


def _steam_wisp_cycle(
    f: Frame,
    P: Pose,
    slot: str,
    phase: float,
    peak_alpha: float,
    shell_rot: float,
    rise_y: float = 105.0,
    drift_x: float = -52.0,
    rgb: tuple[float, float, float] = STEAM_RGB,
    s0: float = 0.60,
    s1: float = 1.32,
    start_x: float = 0.0,
    start_y: float = 0.0,
    swirl_amp: float = 12.0,
) -> None:
    """Smooth rising & dissolving painterly translucent steam wisp on phase in [0, 1)."""
    u = phase % 1.0
    env = smoother(seg(u, 0.0, 0.18)) * (1.0 - smoother(seg(u, 0.50, 0.96)))
    a = peak_alpha * env
    _set_vfx(f, slot, rgb, a)
    sc = lerp(s0, s1, ease_out(u))
    # Drift in world-up direction converted cleanly back into `shell_root` local frame
    wx = start_x + drift_x * (u ** 0.84) + swirl_amp * math.sin(TAU * u)
    wy = start_y + rise_y * (u ** 0.86)
    loc = _rot2((wx, wy), -shell_rot)
    P.add(slot, r=-shell_rot + 9.0 * math.sin(TAU * u), x=loc[0], y=loc[1], sx=sc - 1.0, sy=sc - 1.0)


def _scuttle_step(t: float, t0: float, dur: float, dx_step: float, lift: float) -> tuple[float, float]:
    """Smooth crustacean leg scuttle step from 0 -> dx_step with clean lift arc."""
    if t <= t0:
        return (0.0, 0.0)
    if t >= t0 + dur:
        return (dx_step, 0.0)
    u = (t - t0) / dur
    return (dx_step * smoother(u), lift * (math.sin(math.pi * u) ** 1.30))


# ==============================================================================
# 1. `idle_loop` (2.60s, loop=True)
# ==============================================================================
def idle_loop(t: float) -> Frame:
    T = 2.60
    u = (t % T) / T
    f = Frame()
    P = f.P

    # Grounded heavy porcelain breathing & subtle 0-slide weight transfer
    # Kept strictly in [-11.5 .. -1.0] so front-left / mid-left legs NEVER stretch off the floor!
    br = breath(t, T, cycles=1, peak=0.56)
    sway = math.sin(TAU * u)
    sway_lag = math.sin(TAU * (u - 0.11))

    body_y = -11.5 + 10.5 * br
    body_x = -1.5 + 8.0 * sway
    P.add('body_root', x=body_x, y=body_y)
    P.add('crab_body', r=1.6 * sway, sx=0.015 * (1.0 - br), sy=-0.013 * (1.0 - br))

    # Weighted porcelain teapot tilts with ceramic lag over the carapace
    sh_r = 3.8 * sway_lag
    sh_y = -1.5 + 3.2 * br
    P.add('shell_root', r=sh_r, y=sh_y, sx=-0.010 * br, sy=0.012 * br)

    # Gentle 2-beat brass lid simmering sigh (`u=0.29` & `u=0.75`) with tiny clank-settle rebounds
    pop1 = asym_pop(u, 0.29, 0.032, 0.056)
    pop1_b = asym_pop(u, 0.375, 0.018, 0.032) * 0.38
    pop2 = asym_pop(u, 0.75, 0.030, 0.052)
    pop2_b = asym_pop(u, 0.83, 0.017, 0.030) * 0.34
    lid_y = 9.5 * pop1 + 9.5 * pop1_b + 6.8 * pop2 + 6.8 * pop2_b
    lid_r = -5.8 * pop1 + 2.6 * pop1_b + 4.4 * pop2 - 1.9 * pop2_b - 1.0 * sway_lag
    P.add('teapot_lid', r=lid_r, y=lid_y)

    # Refined translucent ambient steam curl puffing gently from brass spout (`alpha <= 0.36`)
    sp_u = (u - 0.22) % 1.0
    if sp_u < 0.50:
        _steam_wisp_cycle(
            f, P, 'spout_steam_1', sp_u / 0.50, 0.36, sh_r,
            rise_y=98.0, drift_x=-54.0, rgb=STEAM_RGB, s0=0.54, s1=1.14, swirl_amp=10.0,
        )
    else:
        _set_vfx(f, 'spout_steam_1', STEAM_RGB, 0.0)
    _set_vfx(f, 'spout_steam_2', STEAM_RGB, 0.0)

    # Delicate lid sigh wisp rising just above the rim on rattle #1 (`alpha <= 0.28`)
    ls_u = (u - 0.27) % 1.0
    if ls_u < 0.30:
        _steam_wisp_cycle(
            f, P, 'lid_steam', ls_u / 0.30, 0.28, sh_r,
            rise_y=115.0, drift_x=42.0, rgb=STEAM_RGB, s0=0.56, s1=1.06, start_x=24.0, start_y=28.0,
        )
    else:
        _set_vfx(f, 'lid_steam', STEAM_RGB, 0.0)

    # Staggered curious eyestalk glances (`eye_l` leads `eye_r` by ~0.045 cycle!) + staggered micro-blinks & squint
    glance_l = pulse_bell(u, 0.22, 0.14) - 0.72 * pulse_bell(u, 0.64, 0.12)
    glance_r = pulse_bell(u, 0.265, 0.14) - 0.78 * pulse_bell(u, 0.685, 0.12)
    squint = pulse_bell(u, 0.66, 0.11)
    blink_l = pulse_bell(u, 0.855, 0.036)
    blink_r = pulse_bell(u, 0.892, 0.036)
    P.add('eye_l', r=8.8 * glance_l + 2.4 * sway, y=-2.2 * blink_l - 1.8 * squint, sy=-0.28 * blink_l - 0.12 * squint)
    P.add('eye_r', r=7.6 * glance_r - 2.6 * sway, y=-2.4 * blink_r - 1.8 * squint, sy=-0.30 * blink_r - 0.12 * squint)

    # Deliberate giant crusher claw guard-heft + crisp snapping anticipation twitch (`u=0.49..0.71`)!
    heft = math.sin(TAU * (u - 0.06))
    snap_open = pulse_bell(u, 0.545, 0.068)
    snap_shut = asym_pop(u, 0.625, 0.022, 0.055)
    snap_tw = pulse_bell(u, 0.695, 0.032) * 0.40
    P.add(
        'claw_l_arm',
        r=-5.8 * br - 10.5 * snap_open + 4.8 * snap_shut + 2.2 * heft,
        x=4.0 * br - 5.0 * snap_open + 3.0 * snap_shut,
        y=6.0 * br + 10.0 * snap_open,
    )
    P.add('claw_l_upper', r=-3.5 * br - 7.5 * snap_open + 5.8 * snap_shut - 2.2 * snap_tw)
    P.add('claw_l_jaw', r=21.0 * snap_open - 10.5 * snap_shut + 7.5 * snap_tw + 2.5 * br)

    # Smaller right pincer independent crustacean fidget (offset phases at `u=0.17` & `u=0.83`), buoyed cleanly above floor
    fid1 = pulse_bell(u, 0.17, 0.065)
    fid1_c = pulse_bell(u, 0.23, 0.036)
    fid2 = pulse_bell(u, 0.83, 0.060)
    P.add('claw_r_arm', r=8.0 * (1.0 - br) + 4.0 * br - 2.4 * sway + 5.0 * fid1 + 5.0 * fid2, y=14.0 * (1.0 - br) + 6.0 * br + 10.0 * fid1 + 10.0 * fid2)
    P.add('claw_r', r=-6.0 * (1.0 - br) - 4.0 * br - 6.0 * fid1 + 4.0 * fid1_c - 4.5 * fid2)
    P.add('claw_r_jaw', r=12.5 * fid1 - 6.0 * fid1_c + 9.5 * fid2 + 2.0 * br)

    # Exact 0-slide 4-leg crustacean IK
    _apply_legs_ik(P, {'fl': (0.0, 0.0), 'ml': (0.0, 0.0), 'mr': (0.0, 0.0), 'fr': (0.0, 0.0)})
    P.add('ground_shadow', x=body_x * 0.58, sx=0.030 * (1.0 - br), sy=0.024 * (1.0 - br))

    _set_vfx(f, 'scalding_jet', JET_RGB, 0.0)
    _set_vfx(f, 'claw_smear', SMEAR_RGB, 0.0)
    return f


# ==============================================================================
# 2. `boiling_idle_loop` (1.30s, loop=True) — HIGH-PRESSURE BARRICADE BOIL!
# ==============================================================================
def boiling_idle_loop(t: float) -> Frame:
    T = 1.30
    u = (t % T) / T
    f = Frame()
    P = f.P

    # 2x tempo pressurized simmering bunker guard (Barricade stance: hunkered low, visibly steaming & rattling!)
    simmer = math.sin(TAU * 2.0 * u)
    throb = 0.5 - 0.5 * math.cos(TAU * 2.0 * u)
    tremble = math.sin(TAU * 7.0 * u)
    shiver = math.sin(TAU * 5.0 * u)

    # Warm simmering ceramic glow pulsing rhythmically with steam pressure
    f.tint = (1.0, 1.0 - 0.015 - 0.050 * throb, 1.0 - 0.030 - 0.110 * throb, 1.0)

    body_y = -18.5 + 5.8 * throb + 1.1 * tremble
    body_x = 3.6 * math.sin(TAU * u) + 0.9 * shiver
    P.add('body_root', x=body_x, y=body_y)
    P.add('crab_body', r=1.8 * simmer + 0.6 * tremble, sx=0.028 * throb, sy=-0.024 * throb)

    # Pressurized porcelain shell swells & micro-trembles warmly
    sh_r = 4.2 * math.sin(TAU * u) + 1.5 * tremble
    sh_y = -14.0 + 4.8 * throb
    P.add('shell_root', r=sh_r, y=sh_y, sx=0.044 * throb - 0.015, sy=-0.036 * throb + 0.016)

    # 2 Dramatic asymmetric brass-lid steam-whistle pops (`+31px / -19.5°` & `+27px / +17.5°`) + metallic clank-rebounds!
    p1 = asym_pop(u, 0.15, 0.052, 0.105)
    p1_b = asym_pop(u, 0.305, 0.030, 0.056)
    p1_c = pulse_bell(u, 0.405, 0.030)
    p2 = asym_pop(u, 0.65, 0.052, 0.105)
    p2_b = asym_pop(u, 0.805, 0.030, 0.056)
    p2_c = pulse_bell(u, 0.905, 0.030)

    lid_y = 30.5 * p1 + 10.5 * p1_b + 3.2 * p1_c + 26.5 * p2 + 9.0 * p2_b + 2.8 * p2_c + 1.8 * throb
    lid_r = -19.5 * p1 + 7.5 * p1_b - 2.6 * p1_c + 17.5 * p2 - 6.5 * p2_b + 2.2 * p2_c + 2.6 * tremble
    lid_x = -6.0 * p1 + 5.5 * p2
    P.add('teapot_lid', r=lid_r, x=lid_x, y=lid_y)

    # Continuous twin staggered painterly steam plumes venting briskly from brass spout (`alpha <= 0.55`)!
    _steam_wisp_cycle(
        f, P, 'spout_steam_1', u, 0.54, sh_r,
        rise_y=142.0, drift_x=-82.0, rgb=STEAM_HOT_RGB, s0=0.68, s1=1.42, swirl_amp=14.0,
    )
    _steam_wisp_cycle(
        f, P, 'spout_steam_2', (u + 0.50) % 1.0, 0.50, sh_r,
        rise_y=156.0, drift_x=-94.0, rgb=STEAM_RGB, s0=0.64, s1=1.48, swirl_amp=16.0,
    )

    # Billowing lid-rim steam syncing to BOTH whistle pops & emerging boldly ABOVE the brass lid dome (`alpha <= 0.56`)!
    ls_phase = (2.0 * (u - 0.04)) % 1.0
    lid_side = math.sin(TAU * (u + 0.14))
    _steam_wisp_cycle(
        f, P, 'lid_steam', ls_phase, 0.56, sh_r,
        rise_y=186.0, drift_x=66.0 * lid_side, rgb=STEAM_HOT_RGB,
        s0=0.90, s1=1.60, start_x=42.0 * lid_side, start_y=56.0, swirl_amp=14.0,
    )

    # Tense squinted eyestalks tucked fiercely beneath the steaming porcelain brow
    P.add('eye_l', r=-9.5 + 3.4 * simmer + 1.4 * tremble, y=-15.0 + 1.8 * throb, sy=-0.24)
    P.add('eye_r', r=9.0 - 3.4 * simmer - 1.4 * tremble, y=-15.0 + 1.8 * throb, sy=-0.24)

    # Defensive braced armored claws tucked cleanly ABOVE floor line (`y >= 0`)
    P.add('claw_l_arm', r=-11.0 - 3.5 * throb, x=26.0, y=18.0)
    P.add('claw_l_upper', r=20.0 + 4.5 * simmer)
    P.add('claw_l_jaw', r=4.0 + 9.0 * throb)

    P.add('claw_r_arm', r=18.0 + 3.5 * throb, x=-12.0, y=22.0)
    P.add('claw_r', r=-20.0 - 3.5 * simmer)
    P.add('claw_r_jaw', r=4.0 + 7.5 * throb)

    # Braced wide grounded 0-slide 4-leg IK
    _apply_legs_ik(P, {'fl': (-7.0, 0.0), 'ml': (-3.0, 0.0), 'mr': (7.0, 0.0), 'fr': (9.0, 0.0)})
    P.add('ground_shadow', x=body_x * 0.50, sx=0.09, sy=0.07)

    _set_vfx(f, 'scalding_jet', JET_RGB, 0.0)
    _set_vfx(f, 'claw_smear', SMEAR_RGB, 0.0)
    return f


# ==============================================================================
# 3. `attack` (1.15s, loop=False, event `hit @ 0.40s`) — CLAW_PINCH_MOVE (Attack+Defend!)
# ==============================================================================
_ATK_BX = C(
    (0.00, 0.0, 'stop'), (0.24, 40.0, 'stop'), (0.29, 42.0, 'go'),
    (0.40, -84.0, 'hit3'), (0.45, -84.0, 'stop'),
    (0.64, -36.0), (0.86, 4.0), (1.15, 0.0, 'stop'),
)
_ATK_BY = C(
    (0.00, 0.0, 'stop'), (0.25, 14.0, 'stop'),
    (0.40, -11.0, 'hit3'), (0.45, -11.0, 'stop'),
    (0.64, -4.0), (0.84, -22.0, 'hit'), (0.94, -20.0, 'stop'), (1.15, 0.0, 'stop'),
)
_ATK_SH_R = C(
    (0.00, 0.0, 'stop'), (0.25, -13.0, 'stop'),
    (0.40, 16.0, 'hit3'), (0.45, 16.0, 'stop'),
    (0.66, 7.0), (0.86, -3.5), (1.15, 0.0, 'stop'),
)
_ATK_ARM_R = C(
    (0.00, 0.0, 'stop'), (0.22, -46.0, 'stop'), (0.30, -48.0, 'go'),
    (0.40, -6.0, 'hit3'), (0.45, -6.0, 'stop'),
    (0.66, -8.0), (0.86, -12.0), (1.15, 0.0, 'stop'),
)
_ATK_WRIST_R = C(
    (0.00, 0.0, 'stop'), (0.24, -22.0, 'stop'), (0.30, -23.0, 'go'),
    (0.40, 10.0, 'hit3'), (0.45, 10.0, 'stop'),
    (0.66, 12.0), (0.86, 20.0), (1.15, 0.0, 'stop'),
)
_ATK_JAW_R = C(
    (0.00, 0.0, 'stop'), (0.21, 46.5, 'stop'), (0.30, 47.0, 'go3'),
    (0.40, -16.5, 'hit3'), (0.47, -16.5, 'stop'),
    (0.72, 4.0), (0.88, -6.0), (1.15, 0.0, 'stop'),
)
_ATK_LID_Y = C(
    (0.00, 0.0, 'stop'), (0.24, 6.0), (0.40, 2.0),
    (0.48, 23.0), (0.61, 0.0, 'hit'), (0.69, 8.5), (0.77, 0.0, 'hit'),
    (0.89, 14.0), (1.01, 0.0, 'hit'), (1.15, 0.0, 'stop'),
)
_ATK_LID_R = C(
    (0.00, 0.0, 'stop'), (0.24, -6.0), (0.40, 4.0),
    (0.48, 17.5), (0.61, -4.0), (0.69, 6.0), (0.78, 0.0),
    (0.89, -11.0), (1.02, 2.0), (1.15, 0.0, 'stop'),
)


def attack(t: float) -> Frame:
    f = Frame()
    P = f.P

    bx = _ATK_BX(t)
    by = _ATK_BY(t)
    sh_r = _ATK_SH_R(t)
    # Crisp 3-frame hitstop vibration right on the pincer slam (`0.40..0.46s`)
    hit_vib = shake(t, 0.40, 3.6, freq=26.0, decay=18.0)
    # Brief fortified shell-hunch guard pulse (`0.72..1.12s`) for Attack+Defend readability!
    guard = window(t, 0.72, 0.83, 0.94, 1.12)
    guard_thud = bell(t, 0.84, 0.08)

    f.tint = (1.0, 1.0 - 0.03 * guard, 1.0 - 0.07 * guard, 1.0)

    P.add('body_root', x=bx + hit_vib * 0.6, y=by)
    P.add(
        'crab_body',
        r=0.30 * sh_r,
        sx=0.045 * bell(t, 0.41, 0.08) + 0.035 * guard_thud,
        sy=-0.045 * bell(t, 0.41, 0.08) - 0.040 * guard_thud,
    )
    P.add(
        'shell_root',
        r=sh_r + hit_vib * 0.45,
        y=5.0 * bell(t, 0.24, 0.13) - 6.0 * bell(t, 0.42, 0.09) - 18.0 * guard,
        sx=0.055 * guard_thud + 0.020 * guard,
        sy=-0.048 * guard_thud - 0.016 * guard,
    )

    # Brass lid shockwave hop (+23px) & guard-hunch steam pop
    P.add('teapot_lid', r=_ATK_LID_R(t), y=_ATK_LID_Y(t))

    # Giant left crusher claw: HOIST HIGH + JAW +47° WIDE OPEN -> EXPLOSIVE SLAM SHUT (-16.5°) -> GUARD TUCK!
    arm_r = _ATK_ARM_R(t)
    wrist_r = _ATK_WRIST_R(t)
    jaw_r = _ATK_JAW_R(t)
    lunge_reach = -38.0 * bell(t, 0.42, 0.13)
    follow_buoy = window(t, 0.34, 0.41, 0.62, 0.78)
    P.add(
        'claw_l_arm',
        r=arm_r,
        x=lunge_reach * 0.55 + 28.0 * guard,
        y=18.0 * bell(t, 0.25, 0.14) + 26.0 * follow_buoy + 22.0 * guard,
    )
    P.add('claw_l_upper', r=wrist_r + hit_vib * 0.9, sx=0.06 * bell(t, 0.40, 0.07), sy=-0.035 * bell(t, 0.40, 0.07))
    P.add('claw_l_jaw', r=jaw_r)

    # Crisp ADDITIVE `claw_smear` right across the crushing pincer arc (`alpha <= 0.60`)
    sm_a = 0.60 * window(t, 0.33, 0.38, 0.42, 0.50)
    _set_vfx(f, 'claw_smear', SMEAR_RGB, sm_a)
    sm_u = seg(t, 0.33, 0.50)
    P.add('claw_smear', r=lerp(-24.0, 18.0, sm_u), x=-44.0 - 26.0 * sm_u, y=62.0 - 34.0 * sm_u, sx=0.16, sy=0.20)

    # Companion right pincer counter-balance + fortified guard tuck (strictly above floor!)
    P.add(
        'claw_r_arm',
        r=20.0 * bell(t, 0.25, 0.15) + 14.0 * bell(t, 0.42, 0.15) + 18.0 * guard,
        x=-10.0 * guard,
        y=28.0 * bell(t, 0.25, 0.15) + 22.0 * bell(t, 0.42, 0.15) + 24.0 * guard,
    )
    P.add('claw_r', r=-14.0 * bell(t, 0.25, 0.15) - 10.0 * bell(t, 0.42, 0.15) - 18.0 * guard)
    P.add('claw_r_jaw', r=16.0 * bell(t, 0.24, 0.14) - 12.0 * bell(t, 0.41, 0.09) - 6.0 * guard)

    # Eyestalks widen on anticipation hang, squint fiercely on slam & tuck under guard rim!
    wind_e = bell(t, 0.24, 0.15)
    slam_e = bell(t, 0.43, 0.13)
    P.add('eye_l', r=-12.0 * wind_e + 12.0 * slam_e - 8.0 * guard, y=-15.0 * guard, sy=0.14 * wind_e - 0.18 * slam_e - 0.20 * guard)
    P.add('eye_r', r=-10.0 * wind_e + 10.0 * slam_e + 8.0 * guard, y=-15.0 * guard, sy=0.14 * wind_e - 0.18 * slam_e - 0.20 * guard)

    # Impact recoil steam + fortified guard-hunch puff (emerging cleanly above lid dome!)
    if 0.42 <= t <= 0.84:
        _steam_wisp_cycle(
            f, P, 'lid_steam', seg(t, 0.42, 0.84), 0.42, sh_r,
            rise_y=132.0, drift_x=38.0, rgb=STEAM_HOT_RGB, s0=0.64, s1=1.24, start_x=20.0, start_y=32.0,
        )
    elif 0.85 <= t <= 1.14:
        _steam_wisp_cycle(
            f, P, 'lid_steam', seg(t, 0.85, 1.14), 0.36, sh_r,
            rise_y=110.0, drift_x=-26.0, rgb=STEAM_HOT_RGB, s0=0.58, s1=1.12, start_x=-16.0, start_y=28.0,
        )
    else:
        _set_vfx(f, 'lid_steam', STEAM_RGB, 0.0)

    if 0.44 <= t <= 1.06:
        _steam_wisp_cycle(
            f, P, 'spout_steam_1', seg(t, 0.44, 1.06), 0.38, sh_r,
            rise_y=104.0, drift_x=-62.0, rgb=STEAM_HOT_RGB, s0=0.54, s1=1.16,
        )
    else:
        _set_vfx(f, 'spout_steam_1', STEAM_RGB, 0.0)
    _set_vfx(f, 'spout_steam_2', STEAM_RGB, 0.0)
    _set_vfx(f, 'scalding_jet', JET_RGB, 0.0)

    # Explosive alternating tripod-gait scuttling lunge (`fl+mr` lead, `ml+fr` drive!) & clean recovery
    fl_s1 = _scuttle_step(t, 0.21, 0.18, -74.0, 28.0)
    fl_s2 = _scuttle_step(t, 0.62, 0.26, +74.0, 22.0)
    mr_s1 = _scuttle_step(t, 0.22, 0.18, -62.0, 24.0)
    mr_s2 = _scuttle_step(t, 0.60, 0.26, +62.0, 20.0)

    ml_s1 = _scuttle_step(t, 0.26, 0.16, -60.0, 22.0)
    ml_s2 = _scuttle_step(t, 0.68, 0.26, +60.0, 18.0)
    fr_s1 = _scuttle_step(t, 0.27, 0.16, -54.0, 22.0)
    fr_s2 = _scuttle_step(t, 0.67, 0.28, +54.0, 18.0)

    _apply_legs_ik(P, {
        'fl': (fl_s1[0] + fl_s2[0] - 6.0 * guard, max(fl_s1[1], fl_s2[1])),
        'ml': (ml_s1[0] + ml_s2[0] - 3.0 * guard, max(ml_s1[1], ml_s2[1])),
        'mr': (mr_s1[0] + mr_s2[0] + 6.0 * guard, max(mr_s1[1], mr_s2[1])),
        'fr': (fr_s1[0] + fr_s2[0] + 8.0 * guard, max(fr_s1[1], fr_s2[1])),
    })
    P.add('ground_shadow', x=bx * 0.75, sx=0.06 * bell(t, 0.41, 0.11) + 0.09 * guard, sy=0.06 * guard)
    return f


# ==============================================================================
# 4 & 5. `multi_attack` & `cast` (1.35s, loop=False, events `hit @ 0.36s, hit @ 0.72s`) — SCALDING_POUR_MOVE
# ==============================================================================
_MA_BX = C(
    (0.00, 0.0, 'stop'), (0.20, 26.0, 'stop'),
    (0.36, -40.0, 'hit'), (0.45, -22.0), (0.57, -10.0, 'stop'),
    (0.72, -52.0, 'hit'), (0.83, -30.0), (1.08, 4.0), (1.35, 0.0, 'stop'),
)
_MA_BY = C(
    (0.00, 0.0, 'stop'), (0.18, -10.0, 'stop'),
    (0.35, 16.0), (0.56, -8.0), (0.71, 20.0), (0.93, -4.0),
    (1.08, -18.0, 'hit'), (1.18, -16.0, 'stop'), (1.35, 0.0, 'stop'),
)
_MA_SH_R = C(
    (0.00, 0.0, 'stop'), (0.19, -12.0, 'stop'),
    (0.35, 24.5, 'hit'), (0.46, 18.5), (0.57, 11.5, 'stop'),
    (0.71, 28.0, 'hit'), (0.85, 22.5), (1.08, -3.5), (1.35, 0.0, 'stop'),
)
_MA_LID_Y = C(
    (0.00, 0.0, 'stop'), (0.18, 11.0), (0.27, 2.0, 'hit'),
    (0.39, 26.5), (0.54, 2.0, 'hit'), (0.61, 13.0),
    (0.75, 32.0), (0.92, 0.0, 'hit'), (1.02, 11.5), (1.13, 0.0, 'hit'), (1.35, 0.0, 'stop'),
)
_MA_LID_R = C(
    (0.00, 0.0, 'stop'), (0.18, -9.0), (0.39, -20.0), (0.54, 6.0),
    (0.61, -9.0), (0.75, 21.0), (0.92, -6.0), (1.02, 8.0), (1.15, 0.0), (1.35, 0.0, 'stop'),
)


def multi_attack(t: float) -> Frame:
    f = Frame()
    P = f.P

    bx = _MA_BX(t)
    by = _MA_BY(t)
    sh_r = _MA_SH_R(t)

    # Pressurized boiling recoil kickback shudders on Burst #1 (0.36s) & stronger Burst #2 (0.72s)
    rec1 = shake(t, 0.36, 4.2, freq=18.0, decay=11.0)
    rec2 = shake(t, 0.72, 5.0, freq=19.5, decay=10.0)
    rec = rec1 + rec2

    swell_pre = bell(t, 0.19, 0.12) + 0.90 * bell(t, 0.58, 0.08)
    blast1 = window(t, 0.30, 0.35, 0.44, 0.52)
    blast2 = window(t, 0.65, 0.71, 0.82, 0.94)
    blasting = max(blast1, blast2)
    guard = window(t, 0.96, 1.07, 1.18, 1.33)
    guard_thud = bell(t, 1.08, 0.08)

    # Warm pressurized ceramic tint during scalding blasts & fortified settle
    f.tint = (1.0, 1.0 - 0.05 * blasting - 0.03 * guard, 1.0 - 0.11 * blasting - 0.07 * guard, 1.0)

    P.add('body_root', x=bx + rec * 0.95, y=by)
    # Keep `crab_body` tilt grounded (`0.18 * sh_r`) so the giant claws NEVER dip into the floorboards!
    P.add(
        'crab_body',
        r=0.18 * sh_r,
        sx=0.028 * swell_pre + 0.03 * guard_thud,
        sy=-0.024 * swell_pre - 0.035 * guard_thud,
    )
    P.add(
        'shell_root',
        r=sh_r - 0.65 * rec,
        x=-8.0 * blasting,
        y=-4.0 * blasting - 4.0 * swell_pre - 16.0 * guard,
        sx=0.052 * swell_pre - 0.034 * blasting + 0.05 * guard_thud,
        sy=-0.044 * swell_pre + 0.036 * blasting - 0.045 * guard_thud,
    )
    P.add('teapot_lid', r=_MA_LID_R(t) + 0.95 * rec, y=_MA_LID_Y(t))

    # TWO unmistakable, rhythmic pressurized boiling-tea surges (`0.36s` & stronger `0.72s`, alpha <= 0.56)!
    if blast1 >= blast2 and blast1 > 0.005:
        u1 = seg(t, 0.30, 0.52)
        _set_vfx(f, 'scalding_jet', JET_RGB, 0.53 * blast1)
        P.add(
            'scalding_jet',
            r=2.8 * math.sin(TAU * 4.0 * u1),
            sx=lerp(0.58, 2.15, ease_out(seg(u1, 0.0, 0.38))) - 1.0,
            sy=lerp(0.86, 1.28, math.sin(math.pi * u1)) - 1.0,
        )
    elif blast2 > 0.005:
        u2 = seg(t, 0.65, 0.94)
        _set_vfx(f, 'scalding_jet', JET_RGB, 0.56 * blast2)
        P.add(
            'scalding_jet',
            r=-3.2 * math.sin(TAU * 4.5 * u2),
            sx=lerp(0.64, 2.40, ease_out(seg(u2, 0.0, 0.36))) - 1.0,
            sy=lerp(0.94, 1.42, math.sin(math.pi * u2)) - 1.0,
        )
    else:
        _set_vfx(f, 'scalding_jet', JET_RGB, 0.0)

    # Billowing translucent steam wisps between blasts & from wildly rattling lid (`alpha <= 0.52`)!
    if 0.38 <= t <= 0.78:
        _steam_wisp_cycle(
            f, P, 'spout_steam_1', seg(t, 0.38, 0.78), 0.46, sh_r,
            rise_y=124.0, drift_x=-82.0, rgb=STEAM_HOT_RGB, s0=0.64, s1=1.34,
        )
    else:
        _set_vfx(f, 'spout_steam_1', STEAM_RGB, 0.0)

    if 0.72 <= t <= 1.28:
        _steam_wisp_cycle(
            f, P, 'spout_steam_2', seg(t, 0.72, 1.28), 0.50, sh_r,
            rise_y=138.0, drift_x=-92.0, rgb=STEAM_HOT_RGB, s0=0.66, s1=1.40,
        )
    else:
        _set_vfx(f, 'spout_steam_2', STEAM_RGB, 0.0)

    if 0.33 <= t <= 0.64:
        _steam_wisp_cycle(
            f, P, 'lid_steam', seg(t, 0.33, 0.64), 0.50, sh_r,
            rise_y=164.0, drift_x=56.0, rgb=STEAM_HOT_RGB, s0=0.80, s1=1.46, start_x=32.0, start_y=52.0,
        )
    elif 0.66 <= t <= 1.18:
        _steam_wisp_cycle(
            f, P, 'lid_steam', seg(t, 0.66, 1.18), 0.54, sh_r,
            rise_y=184.0, drift_x=-58.0, rgb=STEAM_HOT_RGB, s0=0.86, s1=1.56, start_x=-30.0, start_y=54.0,
        )
    else:
        _set_vfx(f, 'lid_steam', STEAM_RGB, 0.0)

    # Claws brace HIGH & TUCKED cleanly ABOVE floor line (`global min_y >= -12px`!) to stabilize the pouring pot
    P.add(
        'claw_l_arm',
        r=-14.0 * blasting - 10.0 * swell_pre - 10.0 * guard,
        x=24.0 * blasting + 24.0 * guard,
        y=30.0 * blasting + 12.0 * swell_pre + 22.0 * guard,
    )
    P.add('claw_l_upper', r=22.0 * blasting + 18.0 * guard)
    P.add('claw_l_jaw', r=-10.0 * blasting + 14.0 * swell_pre - 6.0 * guard)

    P.add(
        'claw_r_arm',
        r=16.0 * blasting + 14.0 * swell_pre + 18.0 * guard,
        x=-8.0 * guard,
        y=32.0 * blasting + 28.0 * swell_pre + 24.0 * guard,
    )
    P.add('claw_r', r=-16.0 * blasting - 10.0 * swell_pre - 18.0 * guard)
    P.add('claw_r_jaw', r=-8.0 * blasting + 10.0 * swell_pre - 6.0 * guard)

    # Eyestalks squint sharply against the scalding steam & settle under guard brow
    P.add('eye_l', r=8.0 * blasting - 6.0 * swell_pre - 8.0 * guard, y=-10.0 * blasting - 14.0 * guard, sy=-0.18 * blasting - 0.20 * guard)
    P.add('eye_r', r=6.0 * blasting - 5.0 * swell_pre + 8.0 * guard, y=-10.0 * blasting - 14.0 * guard, sy=-0.18 * blasting - 0.20 * guard)

    # Braced walking legs shift with hind-leg heave & fortified settle
    fl_1 = _scuttle_step(t, 0.22, 0.16, -34.0, 18.0)
    fl_2 = _scuttle_step(t, 0.94, 0.24, +34.0, 16.0)
    mr_1 = _scuttle_step(t, 0.24, 0.16, -26.0, 16.0)
    mr_2 = _scuttle_step(t, 0.96, 0.24, +26.0, 15.0)
    _apply_legs_ik(P, {
        'fl': (fl_1[0] + fl_2[0] - 6.0 * guard, max(fl_1[1], fl_2[1])),
        'ml': ((fl_1[0] + fl_2[0]) * 0.6 - 3.0 * guard, 0.0),
        'mr': (mr_1[0] + mr_2[0] + 6.0 * guard, max(mr_1[1], mr_2[1])),
        'fr': ((mr_1[0] + mr_2[0]) * 0.5 + 8.0 * guard, 0.0),
    })
    P.add('ground_shadow', x=bx * 0.72, sx=0.06 * blasting + 0.09 * guard, sy=0.06 * guard)
    _set_vfx(f, 'claw_smear', SMEAR_RGB, 0.0)
    return f


def cast(t: float) -> Frame:
    return multi_attack(t)


# ==============================================================================
# 6. `power_up` (1.20s, loop=False, event `hit @ 0.42s`) — BREW_SHELL_MOVE (Attack+Defend!)
#    Phase 1 (0.00–0.28s): Rear up & coil back on hind legs!
#    Phase 2 (0.28–0.47s): Explosive scuttling forward shell-bash dash (`hit @ 0.42s`, `claw_smear` + 3-frame hitstop)!
#    Phase 3 (0.48–0.92s): Heavy defensive barricade floor slam + wild boiling brass lid pops & hot steam!
#    Phase 4 (0.92–1.20s): Smooth settle directly into `boiling_idle_loop` posture!
# ==============================================================================
_PU_BX = C(
    (0.00, 0.0, 'stop'), (0.26, 44.0, 'stop'),
    (0.42, -88.0, 'hit3'), (0.47, -88.0, 'stop'),
    (0.62, -16.0, 'hit'), (0.86, -4.0), (1.20, 0.0, 'stop'),
)
_PU_BY = C(
    (0.00, 0.0, 'stop'), (0.25, 16.0, 'stop'),
    (0.42, -10.0, 'hit3'), (0.47, -10.0, 'stop'),
    (0.62, -40.0, 'hit3'), (0.86, -38.0, 'stop'),
    (1.06, -15.0), (1.20, -18.5, 'stop'),
)
_PU_SH_R = C(
    (0.00, 0.0, 'stop'), (0.26, -15.0, 'stop'),
    (0.42, 18.0, 'hit3'), (0.47, 18.0, 'stop'),
    (0.62, -2.5, 'hit'), (0.88, 0.0), (1.20, 0.0, 'stop'),
)
_PU_SH_Y = C(
    (0.00, 0.0, 'stop'), (0.25, 10.0, 'stop'),
    (0.42, -4.0, 'hit3'), (0.47, -4.0, 'stop'),
    (0.62, -46.0, 'hit3'), (0.86, -44.0, 'stop'),
    (1.06, -11.0), (1.20, -14.0, 'stop'),
)
_PU_LID_Y = C(
    (0.00, 0.0, 'stop'), (0.25, 6.0), (0.42, 3.0), (0.49, 17.0), (0.59, 0.0, 'hit'),
    (0.70, 31.0), (0.80, 0.0, 'hit'), (0.89, 24.0), (0.99, 0.0, 'hit'),
    (1.07, 8.0), (1.15, 0.0, 'hit'), (1.20, 0.0, 'stop'),
)
_PU_LID_R = C(
    (0.00, 0.0, 'stop'), (0.25, -6.0), (0.49, 13.0), (0.59, -3.0),
    (0.70, -20.0), (0.80, 5.0), (0.89, 16.5), (0.99, -4.0),
    (1.07, -6.0), (1.20, 0.0, 'stop'),
)


def power_up(t: float) -> Frame:
    f = Frame()
    P = f.P

    bx = _PU_BX(t)
    by = _PU_BY(t)
    sh_r = _PU_SH_R(t)
    sh_y = _PU_SH_Y(t)

    # 3-frame hitstop vibration right on the forward shell-bash (`0.42..0.47s`)
    bash_vib = shake(t, 0.42, 3.8, freq=26.0, decay=18.0)
    rear = bell(t, 0.25, 0.16)
    bash = window(t, 0.34, 0.41, 0.46, 0.54)
    slam_thud = bell(t, 0.63, 0.09)
    bunker = window(t, 0.54, 0.62, 0.86, 1.04)
    settle = smoother(seg(t, 0.88, 1.20))
    brew_heat = window(t, 0.58, 0.68, 0.94, 1.18)
    boil_shudder = brew_heat * math.sin(TAU * 11.0 * t)

    # Warm pressurized ceramic glow building from barricade slam into `boiling_idle_loop`
    f.tint = (
        1.0,
        1.0 - 0.045 * brew_heat - 0.015 * settle,
        1.0 - 0.105 * brew_heat - 0.030 * settle,
        1.0,
    )

    P.add('body_root', x=bx + bash_vib * 0.65 + 1.8 * boil_shudder, y=by)
    P.add(
        'crab_body',
        r=0.28 * sh_r,
        sx=0.045 * bash + 0.055 * slam_thud - 0.035 * bunker,
        sy=-0.045 * bash - 0.060 * slam_thud - 0.070 * bunker,
    )
    P.add(
        'shell_root',
        r=sh_r + bash_vib * 0.45 + 2.2 * boil_shudder,
        y=sh_y,
        sx=-0.025 * rear + 0.080 * slam_thud + 0.036 * brew_heat - 0.015 * settle,
        sy=0.030 * rear - 0.072 * slam_thud - 0.028 * brew_heat + 0.016 * settle,
    )
    P.add('teapot_lid', r=_PU_LID_R(t) + 2.2 * boil_shudder, y=_PU_LID_Y(t))

    # Eyestalks widen fiercely on rear-up & bash, tuck snugly beneath slammed barricade rim, settle into boiling squint!
    eye_drop = min(0.0, sh_y) * 0.86 * (1.0 - settle) - 15.0 * settle
    P.add(
        'eye_l',
        r=-10.0 * rear + 10.0 * bash - 10.0 * bunker - 9.5 * settle,
        x=6.0 * bunker,
        y=eye_drop,
        sy=0.14 * rear - 0.14 * bash - 0.24 * bunker - 0.24 * settle,
    )
    P.add(
        'eye_r',
        r=-8.0 * rear + 8.0 * bash + 10.0 * bunker + 9.0 * settle,
        x=-6.0 * bunker,
        y=eye_drop,
        sy=0.14 * rear - 0.14 * bash - 0.24 * bunker - 0.24 * settle,
    )

    # Giant left crusher claw: HOIST SHIELD-RAM -> FORWARD BASH SLAM -> OPERCULUM BARRICADE DOOR -> BOILING GUARD!
    P.add(
        'claw_l_arm',
        r=-30.0 * rear - 6.0 * bash - 14.0 * bunker - 11.0 * settle,
        x=-26.0 * bash + 50.0 * bunker + 26.0 * settle,
        y=18.0 * rear + 26.0 * bash + 34.0 * bunker + 18.0 * settle,
    )
    P.add('claw_l_upper', r=-14.0 * rear + 12.0 * bash + 26.0 * bunker + 20.0 * settle + bash_vib * 0.8)
    P.add('claw_l_jaw', r=28.0 * rear - 13.0 * bash - 12.0 * bunker + 4.0 * settle)

    # Crisp ADDITIVE `claw_smear` on the forward shell+claw bash (`0.35..0.50s`, `alpha <= 0.58`)
    sm_a = 0.58 * window(t, 0.35, 0.40, 0.44, 0.51)
    _set_vfx(f, 'claw_smear', SMEAR_RGB, sm_a)
    sm_u = seg(t, 0.35, 0.51)
    P.add('claw_smear', r=lerp(-18.0, 14.0, sm_u), x=-46.0 - 24.0 * sm_u, y=54.0 - 26.0 * sm_u, sx=0.18, sy=0.16)

    # Right smaller pincer counter-balances rear-up/bash, tucks tightly on barricade slam, settles to boiling guard!
    P.add(
        'claw_r_arm',
        r=18.0 * rear + 14.0 * bash + 26.0 * bunker + 18.0 * settle,
        x=-18.0 * bunker - 12.0 * settle,
        y=28.0 * rear + 22.0 * bash + 44.0 * bunker + 22.0 * settle,
    )
    P.add('claw_r', r=-12.0 * rear - 12.0 * bash - 26.0 * bunker - 20.0 * settle)
    P.add('claw_r_jaw', r=16.0 * rear - 10.0 * bash - 12.0 * bunker + 4.0 * settle)

    # Real alternating 2-bone IK scuttling dash forward -> return into fortified barricade tuck -> braced boiling stance!
    fl_f = _scuttle_step(t, 0.24, 0.17, -80.0, 30.0)
    fl_b = _scuttle_step(t, 0.48, 0.15, +73.0, 22.0)
    mr_f = _scuttle_step(t, 0.26, 0.17, -68.0, 26.0)
    mr_b = _scuttle_step(t, 0.49, 0.15, +75.0, 20.0)

    ml_f = _scuttle_step(t, 0.28, 0.16, -66.0, 24.0)
    ml_b = _scuttle_step(t, 0.51, 0.15, +63.0, 18.0)
    fr_f = _scuttle_step(t, 0.29, 0.16, -58.0, 24.0)
    fr_b = _scuttle_step(t, 0.52, 0.15, +67.0, 18.0)

    # Front legs lift slightly on rear-up coil (`0.12..0.28s`)!
    rear_lift = bell(t, 0.22, 0.10)
    _apply_legs_ik(P, {
        'fl': (fl_f[0] + fl_b[0] + 24.0 * bunker, max(fl_f[1], fl_b[1], 14.0 * rear_lift) + 8.0 * bunker),
        'ml': (ml_f[0] + ml_b[0] + 14.0 * bunker, max(ml_f[1], ml_b[1], 8.0 * rear_lift) + 6.0 * bunker),
        'mr': (mr_f[0] + mr_b[0] - 26.0 * bunker, max(mr_f[1], mr_b[1]) + 8.0 * bunker),
        'fr': (fr_f[0] + fr_b[0] - 32.0 * bunker, max(fr_f[1], fr_b[1]) + 10.0 * bunker),
    }, max_hip=56.0, max_knee=56.0)

    # Hot billowing steam erupts from BOTH wildly popping lid (above dome!) & spout during barricade slam & boil-up!
    if 0.58 <= t <= 0.88:
        _steam_wisp_cycle(
            f, P, 'lid_steam', seg(t, 0.58, 0.88), 0.56, sh_r,
            rise_y=184.0, drift_x=64.0, rgb=STEAM_HOT_RGB, s0=0.88, s1=1.58, start_x=38.0, start_y=54.0,
        )
    elif 0.82 <= t <= 1.18:
        _steam_wisp_cycle(
            f, P, 'lid_steam', seg(t, 0.82, 1.18), 0.54, sh_r,
            rise_y=170.0, drift_x=-58.0, rgb=STEAM_HOT_RGB, s0=0.84, s1=1.52, start_x=-34.0, start_y=52.0,
        )
    else:
        _set_vfx(f, 'lid_steam', STEAM_RGB, 0.0)

    if 0.44 <= t <= 1.04:
        _steam_wisp_cycle(
            f, P, 'spout_steam_1', seg(t, 0.44, 1.04), 0.52, sh_r,
            rise_y=138.0, drift_x=-80.0, rgb=STEAM_HOT_RGB, s0=0.66, s1=1.38,
        )
    else:
        _set_vfx(f, 'spout_steam_1', STEAM_RGB, 0.0)

    if 0.66 <= t <= 1.20:
        _steam_wisp_cycle(
            f, P, 'spout_steam_2', seg(t, 0.66, 1.20), 0.48, sh_r,
            rise_y=146.0, drift_x=-86.0, rgb=STEAM_RGB, s0=0.62, s1=1.36,
        )
    else:
        _set_vfx(f, 'spout_steam_2', STEAM_RGB, 0.0)

    P.add(
        'ground_shadow',
        x=bx * 0.72,
        sx=0.06 * bash + 0.14 * bunker + 0.05 * slam_thud + 0.09 * settle,
        sy=0.12 * bunker + 0.07 * settle,
    )
    _set_vfx(f, 'scalding_jet', JET_RGB, 0.0)
    return f


# ==============================================================================
# 7. `hurt` (0.50s, loop=False)
# ==============================================================================
_HRT_BX = C((0.00, 0.0, 'stop'), (0.085, 48.0, 'hit'), (0.23, 20.0), (0.50, 0.0, 'stop'))
_HRT_BY = C((0.00, 0.0, 'stop'), (0.085, -14.0, 'hit'), (0.24, 6.0), (0.50, 0.0, 'stop'))
_HRT_SH_R = C((0.00, 0.0, 'stop'), (0.085, -18.0, 'hit'), (0.24, 6.0), (0.38, -2.5), (0.50, 0.0, 'stop'))
_HRT_LID_Y = C((0.00, 0.0, 'stop'), (0.06, 5.0), (0.16, 25.5), (0.29, 0.0, 'hit'), (0.36, 9.5), (0.43, 0.0, 'hit'), (0.50, 0.0, 'stop'))
_HRT_LID_R = C((0.00, 0.0, 'stop'), (0.16, 19.0), (0.29, -5.5), (0.36, 7.0), (0.44, 0.0), (0.50, 0.0, 'stop'))


def hurt(t: float) -> Frame:
    f = Frame()
    P = f.P

    bx = _HRT_BX(t)
    by = _HRT_BY(t)
    sh_r = _HRT_SH_R(t)
    jolt = bell(t, 0.095, 0.095)

    P.add('body_root', x=bx, y=by)
    P.add('crab_body', r=-7.0 * jolt, sx=-0.055 * jolt, sy=0.065 * jolt)
    P.add('shell_root', r=sh_r, y=-5.0 * jolt, sx=-0.045 * jolt, sy=0.055 * jolt)

    # Brass lid hops +25.5px into the air and double-clatters back onto the porcelain rim!
    P.add('teapot_lid', r=_HRT_LID_R(t), y=_HRT_LID_Y(t))

    # Startled eyestalk duck right under the ceramic brow
    duck = bell(t, 0.14, 0.14)
    P.add('eye_l', r=-16.0 * duck, y=-18.0 * duck, sy=-0.28 * duck)
    P.add('eye_r', r=14.0 * duck, y=-18.0 * duck, sy=-0.28 * duck)

    # Claws flinch defensively inward & UP strictly clear of floorboards!
    P.add('claw_l_arm', r=-20.0 * jolt, x=18.0 * jolt, y=18.0 * jolt)
    P.add('claw_l_upper', r=16.0 * jolt)
    P.add('claw_l_jaw', r=18.0 * jolt)

    P.add('claw_r_arm', r=24.0 * jolt, x=-10.0 * jolt, y=40.0 * jolt)
    P.add('claw_r', r=-18.0 * jolt)
    P.add('claw_r_jaw', r=10.0 * jolt)

    # Brief startled spout + lid steam puffs
    if 0.07 <= t <= 0.48:
        _steam_wisp_cycle(
            f, P, 'spout_steam_1', seg(t, 0.07, 0.48), 0.38, sh_r,
            rise_y=78.0, drift_x=-48.0, s0=0.50, s1=1.02,
        )
    else:
        _set_vfx(f, 'spout_steam_1', STEAM_RGB, 0.0)

    if 0.10 <= t <= 0.44:
        _steam_wisp_cycle(
            f, P, 'lid_steam', seg(t, 0.10, 0.44), 0.36, sh_r,
            rise_y=110.0, drift_x=34.0, s0=0.58, s1=1.10, start_x=18.0, start_y=32.0,
        )
    else:
        _set_vfx(f, 'lid_steam', STEAM_RGB, 0.0)

    _set_vfx(f, 'spout_steam_2', STEAM_RGB, 0.0)
    _set_vfx(f, 'scalding_jet', JET_RGB, 0.0)
    _set_vfx(f, 'claw_smear', SMEAR_RGB, 0.0)

    _apply_legs_ik(P, {'fl': (12.0 * jolt, 14.0 * jolt), 'ml': (7.0 * jolt, 6.0 * jolt), 'mr': (0.0, 0.0), 'fr': (0.0, 0.0)})
    P.add('ground_shadow', x=bx * 0.72)
    return f


# ==============================================================================
# 8. `die` (1.25s, loop=False)
# ==============================================================================
_DIE_BX = C((0.00, 0.0, 'stop'), (0.26, 16.0), (0.70, -48.0, 'hit'), (0.84, -52.0), (1.25, -52.0, 'stop'))
_DIE_BY = C((0.00, 0.0, 'stop'), (0.24, 16.0, 'stop'), (0.68, -54.0, 'hit3'), (0.79, -46.0), (0.91, -54.0, 'hit'), (1.25, -54.0, 'stop'))
_DIE_SH_R = C((0.00, 0.0, 'stop'), (0.24, -12.0), (0.68, 27.0, 'hit'), (0.80, 22.5), (0.92, 27.0, 'stop'), (1.25, 27.0, 'stop'))
_DIE_SH_Y = C((0.00, 0.0, 'stop'), (0.26, 8.0), (0.68, -68.0, 'hit'), (0.80, -61.0), (0.92, -68.0, 'stop'), (1.25, -68.0, 'stop'))

# Real gravity parabola & floor bounce for `teapot_lid` settling flat on carpet to the right (`min_y ~ +2px`)!
_DIE_LID_WX = C((0.26, -29.0, 'go'), (0.48, 162.0), (0.78, 342.0), (0.96, 376.0), (1.12, 386.0, 'stop'), (1.25, 386.0, 'stop'))
_DIE_LID_WY = C(
    (0.26, 659.0, 'go'), (0.48, 846.0, 'stop'),
    (0.78, 177.0, 'hit3'), (0.90, 232.0, 'stop'),
    (1.01, 177.0, 'hit'), (1.09, 193.0, 'stop'), (1.16, 177.0, 'hit'), (1.25, 177.0, 'stop'),
)
_DIE_LID_WR = C((0.26, 0.0, 'go'), (0.48, -90.0), (0.78, -176.0), (0.90, -158.0), (1.02, -166.0, 'stop'), (1.25, -166.0, 'stop'))


def die(t: float) -> Frame:
    f = Frame()
    P = f.P

    # Fade eyestalk spring smoothly to 0 so final collapsed pose is rock-steady!
    f.extra['spring_mix'] = 1.0 - smoother(seg(t, 0.52, 0.94))

    spasm = bell(t, 0.14, 0.14)
    spasm_buzz = spasm * math.sin(TAU * 19.0 * t)
    collapse = smoother(seg(t, 0.26, 0.70))

    bx = _DIE_BX(t) + 4.0 * spasm_buzz
    by = _DIE_BY(t)
    sh_r = _DIE_SH_R(t) + 3.0 * spasm_buzz
    sh_y = _DIE_SH_Y(t)

    P.add('body_root', x=bx, y=by)
    P.add('crab_body', r=5.0 * collapse, sx=0.06 * spasm, sy=-0.05 * spasm)
    P.add(
        'shell_root',
        r=sh_r,
        y=sh_y,
        sx=0.095 * spasm - 0.01 * collapse,
        sy=-0.075 * spasm + 0.01 * collapse,
    )

    # Brass lid: violent pressurized rattle during spasm (`0..0.26s`), then LAUNCHES SKY-HIGH & BOUNCES TO REST!
    if t < 0.26:
        P.add('teapot_lid', r=-14.0 * spasm + 7.5 * spasm_buzz, y=16.0 * spasm)
    else:
        _place_lid_world(P, _DIE_LID_WX(t), _DIE_LID_WY(t), _DIE_LID_WR(t))

    # Eyestalks pop wide during blowout spasm, then droop lifelessly right under the fallen porcelain rim!
    P.add('eye_l', r=-14.0 * spasm + 34.0 * collapse, y=-56.0 * collapse, sy=0.22 * spasm - 0.30 * collapse)
    P.add('eye_r', r=14.0 * spasm - 36.0 * collapse, y=-52.0 * collapse, sy=0.22 * spasm - 0.30 * collapse)

    # Giant crusher claw & right pincer slump solidly ON THE CARPET (`min_y` cleanly near `0`)!
    P.add('claw_l_arm', r=-22.0 * spasm - 14.0 * collapse, x=-4.0 * collapse, y=34.0 * collapse)
    P.add('claw_l_upper', r=-14.0 * spasm + 10.0 * collapse)
    P.add('claw_l_jaw', r=28.0 * spasm + 14.0 * collapse)

    P.add('claw_r_arm', r=16.0 * spasm + 28.0 * collapse, x=-18.0 * collapse, y=54.0 * collapse)
    P.add('claw_r', r=-12.0 * spasm - 18.0 * collapse)
    P.add('claw_r_jaw', r=20.0 * spasm + 10.0 * collapse)

    # 4 Walking legs curl inward/upward cleanly clear of both underground clip & tumbled brass lid!
    curl = smoother(seg(t, 0.28, 0.74))
    P.add('leg_fl_u', r=-48.0 * curl, x=14.0 * curl, y=38.0 * curl)
    P.add('leg_fl_tip', r=-38.0 * curl)
    P.add('leg_ml_u', r=-46.0 * curl, x=10.0 * curl, y=32.0 * curl)
    P.add('leg_ml_tip', r=-36.0 * curl)
    P.add('leg_mr_u', r=54.0 * curl, x=-28.0 * curl, y=42.0 * curl)
    P.add('leg_mr_tip', r=52.0 * curl)
    P.add('leg_fr_u', r=58.0 * curl, x=-38.0 * curl, y=36.0 * curl)
    P.add('leg_fr_tip', r=54.0 * curl)

    # Theatrical blowout steam plume erupts with the lid & dissipates wistfully before end
    if 0.18 <= t <= 0.94:
        _steam_wisp_cycle(
            f, P, 'lid_steam', seg(t, 0.18, 0.94), 0.54, sh_r,
            rise_y=172.0, drift_x=52.0, rgb=STEAM_HOT_RGB, s0=0.76, s1=1.52, start_x=16.0, start_y=36.0,
        )
    else:
        _set_vfx(f, 'lid_steam', STEAM_RGB, 0.0)
    if 0.22 <= t <= 1.14:
        _steam_wisp_cycle(
            f, P, 'spout_steam_1', seg(t, 0.22, 1.14), 0.44, sh_r,
            rise_y=118.0, drift_x=-68.0, rgb=STEAM_RGB, s0=0.60, s1=1.30,
        )
    else:
        _set_vfx(f, 'spout_steam_1', STEAM_RGB, 0.0)
    _set_vfx(f, 'spout_steam_2', STEAM_RGB, 0.0)
    _set_vfx(f, 'scalding_jet', JET_RGB, 0.0)
    _set_vfx(f, 'claw_smear', SMEAR_RGB, 0.0)

    # Cooling ceramic desaturation & wide grounded shadow spanning fallen pot + tumbled lid
    f.tint = (1.0 - 0.15 * collapse, 1.0 - 0.19 * collapse, 1.0 - 0.19 * collapse, 1.0)
    P.add('ground_shadow', x=52.0 * collapse, sx=0.32 * collapse, sy=0.14 * collapse)
    return f


# ==============================================================================
# 9 & 10. `summon` & `revive` (0.85s, loop=False)
# ==============================================================================
_SUM_BY = C((0.00, -44.0, 'stop'), (0.17, -44.0, 'go'), (0.50, 10.0, 'auto'), (0.68, -5.0), (0.85, 0.0, 'stop'))
_SUM_SH_Y = C((0.00, -48.0, 'stop'), (0.17, -48.0, 'go'), (0.48, 8.0), (0.68, -3.0), (0.85, 0.0, 'stop'))
_SUM_TUCK = C((0.00, 1.0, 'stop'), (0.17, 1.0, 'go'), (0.48, 0.0, 'stop'), (0.85, 0.0, 'stop'))
_SUM_LID_Y = C((0.00, 0.0, 'stop'), (0.12, 3.0), (0.34, 2.0), (0.49, 19.0), (0.63, 0.0, 'hit'), (0.71, 6.5), (0.79, 0.0, 'hit'), (0.85, 0.0, 'stop'))
_SUM_LID_R = C((0.00, 0.0, 'stop'), (0.49, -13.0), (0.63, 4.0), (0.71, -4.0), (0.85, 0.0, 'stop'))


def summon(t: float) -> Frame:
    f = Frame()
    P = f.P

    by = _SUM_BY(t)
    sh_y = _SUM_SH_Y(t)
    tuck = _SUM_TUCK(t)
    wake_rumble = bell(t, 0.14, 0.07) * math.sin(TAU * 16.0 * t)
    rise_pop = bell(t, 0.48, 0.16)

    P.add('body_root', x=2.0 * wake_rumble, y=by)
    P.add('crab_body', sx=-0.03 * tuck, sy=-0.06 * tuck + 0.035 * rise_pop)
    sh_r = -5.5 * bell(t, 0.40, 0.17) + 3.2 * bell(t, 0.62, 0.14) + 1.8 * wake_rumble
    P.add('shell_root', r=sh_r, y=sh_y, sx=0.045 * tuck - 0.028 * rise_pop, sy=-0.045 * tuck + 0.034 * rise_pop)
    P.add('teapot_lid', r=_SUM_LID_R(t) + 2.2 * wake_rumble, y=_SUM_LID_Y(t))

    # Eyestalks peek cautiously under the grounded chipped rim, then pop indignantly upright!
    eye_drop = min(0.0, sh_y) * 0.88
    P.add('eye_l', r=-10.0 * tuck + 7.5 * rise_pop, x=6.0 * tuck, y=eye_drop, sy=-0.26 * tuck + 0.13 * rise_pop)
    P.add('eye_r', r=10.0 * tuck - 7.5 * rise_pop, x=-6.0 * tuck, y=eye_drop, sy=-0.26 * tuck + 0.13 * rise_pop)

    # Giant crusher claw unfurls & fires a defiant warning pincer clack (`0.56s`) cleanly above the floorboards!
    clack_open = bell(t, 0.43, 0.10)
    clack_snap = bell(t, 0.56, 0.085)
    P.add('claw_l_arm', r=-14.0 * tuck - 20.0 * clack_open - 4.0 * clack_snap, x=52.0 * tuck, y=32.0 * tuck + 14.0 * clack_open + 14.0 * clack_snap)
    P.add('claw_l_upper', r=26.0 * tuck - 12.0 * clack_open + 6.0 * clack_snap)
    P.add('claw_l_jaw', r=-12.0 * tuck + 32.0 * clack_open - 14.0 * clack_snap)

    P.add('claw_r_arm', r=26.0 * tuck + 12.0 * clack_open, x=-18.0 * tuck, y=44.0 * tuck + 8.0 * clack_open)
    P.add('claw_r', r=-26.0 * tuck - 10.0 * clack_open + 4.0 * clack_snap)
    P.add('claw_r_jaw', r=-12.0 * tuck + 18.0 * clack_open - 10.0 * clack_snap)

    # 4 Walking legs heave heavy porcelain pot smoothly up from grounded crouch!
    _apply_legs_ik(P, {
        'fl': (24.0 * tuck, 8.0 * tuck),
        'ml': (14.0 * tuck, 6.0 * tuck),
        'mr': (-26.0 * tuck, 8.0 * tuck),
        'fr': (-34.0 * tuck, 10.0 * tuck),
    }, max_hip=56.0, max_knee=56.0)

    # Defiant spout steam puff + quick lid pop wisp on stand-up!
    if 0.32 <= t <= 0.82:
        _steam_wisp_cycle(
            f, P, 'spout_steam_1', seg(t, 0.32, 0.82), 0.44, sh_r,
            rise_y=102.0, drift_x=-58.0, rgb=STEAM_RGB, s0=0.54, s1=1.18,
        )
    else:
        _set_vfx(f, 'spout_steam_1', STEAM_RGB, 0.0)
    if 0.45 <= t <= 0.80:
        _steam_wisp_cycle(
            f, P, 'lid_steam', seg(t, 0.45, 0.80), 0.36, sh_r,
            rise_y=115.0, drift_x=32.0, rgb=STEAM_RGB, s0=0.58, s1=1.10, start_x=18.0, start_y=30.0,
        )
    else:
        _set_vfx(f, 'lid_steam', STEAM_RGB, 0.0)

    _set_vfx(f, 'spout_steam_2', STEAM_RGB, 0.0)
    _set_vfx(f, 'scalding_jet', JET_RGB, 0.0)
    _set_vfx(f, 'claw_smear', SMEAR_RGB, 0.0)

    P.add('ground_shadow', sx=0.14 * tuck, sy=0.12 * tuck)
    return f


def revive(t: float) -> Frame:
    return summon(t)


# ==============================================================================
# Clip Manifest & Event Table (ALL 10 Required Clips & Exact Event Timings!)
# ==============================================================================
CLIPS = [
    ('idle_loop',         2.60, True),
    ('boiling_idle_loop', 1.30, True),
    ('attack',            1.15, False),
    ('multi_attack',      1.35, False),
    ('cast',              1.35, False),
    ('power_up',          1.20, False),
    ('hurt',              0.50, False),
    ('die',               1.25, False),
    ('summon',            0.85, False),
    ('revive',            0.85, False),
]

ANIMS = {name: (dur, loop) for name, dur, loop in CLIPS}

FUNCS = {
    'idle_loop':         idle_loop,
    'boiling_idle_loop': boiling_idle_loop,
    'attack':            attack,
    'multi_attack':      multi_attack,
    'cast':              cast,
    'power_up':          power_up,
    'hurt':              hurt,
    'die':               die,
    'summon':            summon,
    'revive':            revive,
}

EVENTS = {
    'attack':       [('hit', 0.40)],
    'multi_attack': [('hit', 0.36), ('hit', 0.72)],
    'cast':         [('hit', 0.36), ('hit', 0.72)],
    'power_up':     [('hit', 0.42)],
}
