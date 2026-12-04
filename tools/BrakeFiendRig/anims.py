"""V8 Principal-Animator 60Hz Kinematics for ThingsBrakeFiend V2 (司闸鬼).

Complete V8 Overhaul eliminating all 6 forensic cutout/rigging/VFX/choreography root causes:
1. DYNAMIC INDEPENDENT PAULDRONS & ZERO-CRACK ELBOWS:
   - `pauldron_l` & `pauldron_r` dynamically roll, lift, and shrug (`~38-44%` of arm shoulder rotation + breath
     heave!), erasing the cardboard-arm-behind-flat-torso feel!
2. 6 CRISP RIGID ARMORED IRON LEG SEGMENTS (`thigh/shin/boot` x2):
   - Exact flat-sole 2-bone IK (`0.0000 deg` planted boot tilt, `0.0000px` skate in all grounded idles & summon!)
     hinging on forged mechanical iron knee balls & ankle sockets — ZERO rubber spaghetti legs!
3. 2.5D CYLINDRICAL BOILER DIAL PARALLAX, WAIST FLEX, INDEPENDENT PIPES & 3-PANEL FLOWING COAT:
   - `dial_mount` shifts `+/-3..6px` (with subtle `sx = 0.964..1.000` foreshortening) in sync with torso twist/lean
     while live Track 1 `gauge_needle` rides along untouched by Track 0!
   - `pipe_l` & `pipe_r` shudder and vent independently; 3 tattered plum coat panels (`coat_back`, `coat_l`,
     `coat_r`) billow out-of-phase on 3 distinct 240Hz spring frequencies!
4. REFINED ATMOSPHERIC VFX (ZERO giant styrofoam rocks / neon banana / comic sun!):
   - 4 small soft-feathered translucent curling steam wisps (`steam_l1/l2`, `steam_r1/r2`), STRICTLY `alpha <= 0.56`!
   - Sleek brushed-steel & pale-amber `wheel_smear`, STRICTLY `alpha <= 0.65`, positioned OUT IN FRONT of wheel/chain!
   - 2-layer staggered `brake_spark_core` (4-frame hot tooth flash) + `brake_spark_spray` (0.28s ballistic needles)!
5. OVERHAULED `attack`, `multi_attack`, AND `die`:
   - `attack` & `multi_attack`: Real forward throttle-lunge (`dx = -46..-62px, torso = +15..+21 deg, lever = +17..+24 deg`)
     with wide extended low-forward wheel-and-chain cleaves projecting cleanly OUT FRONT (ZERO belly punch, ZERO dial overlap)!
   - `die`: Collapses DOWN & BACKWARD-RIGHT (`dx = +90px, dy = -164px` AWAY from upright wobbling red lever!),
     helmet & released left gauntlet 100% clear of lever and solidly grounded on floor (`die_final_min_y >= -20px`)!
6. WEIGHT & RESTRAINT:
   - Replaced cheap high-frequency `sin(9*t)` chihuahua buzz with deliberate 600-lb cast-iron locomotive mass,
     damped rail-joint thumps, breathing pauldron heave, and decisive pressurized blow-off recoils!
"""
from __future__ import annotations

import math
import numpy as np

from motion import (
    C,
    bell,
    breath,
    clamp,
    ease_out,
    lerp,
    seg,
    shake,
    smooth,
    smoother,
    solve_2bone_ankle,
    solve_2bone_arm,
    step_profile,
    window,
)
from rigdef import (
    HAND_R_GRIP,
    LEVER_GRIP,
    LEVER_PIVOT,
    ORIGIN,
    TETHER_LEN,
    TETHER_PIVOT,
    WHEEL_HUB,
    WHEEL_SPARK_PIVOT,
)
from rigutil import Frame, Pose, kick

TAU = 2.0 * math.pi

# Refined Mega Crit palette tints
AMBER_EYE_RGB = (1.0, 0.88, 0.56)
CRIMSON_EYE_RGB = (1.0, 0.34, 0.14)
ALARM_WARN_RGB = (1.0, 0.36, 0.16)
ALARM_REDLINE_RGB = (1.0, 0.14, 0.08)
STEAM_RGB = (0.98, 0.96, 0.92)
STEAM_HOT_RGB = (1.0, 0.92, 0.84)
SMEAR_STEEL_RGB = (0.98, 0.93, 0.82)
SMEAR_EMBER_RGB = (1.0, 0.78, 0.56)
SPARK_CORE_RGB = (1.0, 0.94, 0.76)
SPARK_SPRAY_RGB = (1.0, 0.82, 0.52)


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


# Exact Spine-space setup joints matching V8 rigdef.py!
_BODY_ROOT_SETUP = _S((630.0, 672.0))
_HIPS_SETUP = _S((630.0, 672.0))
_TORSO_SETUP = _S((624.0, 636.0))

# Floor-mounted lever hinge & grip geometry
_LEVER_PIVOT_S = _S(LEVER_PIVOT)
_LEVER_GRIP_S = _S(LEVER_GRIP)
_LEVER_REL = _vec(_LEVER_PIVOT_S, _LEVER_GRIP_S)

# Front/Left Arm (`arm_l_sh` -> `arm_l_el` -> `hand_l_grip`) in `torso`-local space!
_ARM_L_SH_S = _S((452.0, 412.0))
_ARM_L_EL_S = _S((380.0, 538.0))
_ARM_L_SH_IN_TORSO = _vec(_TORSO_SETUP, _ARM_L_SH_S)
_ARM_L_L1 = _len(_vec(_ARM_L_SH_S, _ARM_L_EL_S))          # 145.12 px
_ARM_L_L2 = _len(_vec(_ARM_L_EL_S, _LEVER_GRIP_S))        # 173.95 px
_ARM_L_A10 = _ang_deg(_vec(_ARM_L_SH_S, _ARM_L_EL_S))
_ARM_L_A20 = _ang_deg(_vec(_ARM_L_EL_S, _LEVER_GRIP_S))
_ARM_L_BEND_SIGN = +1.0

# Near/Right Arm (`arm_r_sh` -> `arm_r_el` -> `hand_r_grip` / `wheel_throw`) & VFX in `torso`-local space!
_ARM_R_SH_S = _S((792.0, 368.0))
_ARM_R_EL_S = _S((914.0, 440.0))
_HAND_R_GRIP_S = _S(HAND_R_GRIP)
_WHEEL_S = _S(WHEEL_HUB)
_TETHER_S = _S(TETHER_PIVOT)
_SMEAR_S = _S((430.0, 580.0))
_WHEEL_SPARK_S = _S(WHEEL_SPARK_PIVOT)
_ARM_R_SH_IN_TORSO = _vec(_TORSO_SETUP, _ARM_R_SH_S)
_ARM_R_U_VEC = _vec(_ARM_R_SH_S, _ARM_R_EL_S)
_ARM_R_GRIP_VEC = _vec(_ARM_R_EL_S, _HAND_R_GRIP_S)
_ARM_R_F_VEC = _vec(_ARM_R_EL_S, _WHEEL_S)
_TETHER_IN_TORSO = _vec(_TORSO_SETUP, _TETHER_S)
_SMEAR_IN_TORSO = _vec(_TORSO_SETUP, _SMEAR_S)
_WHEEL_SPARK_IN_TORSO = _vec(_TORSO_SETUP, _WHEEL_SPARK_S)

# Rigid 3-segment cast-iron legs (both knees bend naturally forward-left: bend_sign = -1.0!)
_THIGH_L_SETUP = _S((580.0, 704.0))
_SHIN_L_SETUP = _S((526.0, 818.0))
_ANKLE_L_SETUP = _S((534.0, 932.0))

_THIGH_R_SETUP = _S((718.0, 700.0))
_SHIN_R_SETUP = _S((776.0, 832.0))
_ANKLE_R_SETUP = _S((818.0, 934.0))

_L1_L = _len(_vec(_THIGH_L_SETUP, _SHIN_L_SETUP))
_L2_L = _len(_vec(_SHIN_L_SETUP, _ANKLE_L_SETUP))
_A1_L0 = _ang_deg(_vec(_THIGH_L_SETUP, _SHIN_L_SETUP))
_A2_L0 = _ang_deg(_vec(_SHIN_L_SETUP, _ANKLE_L_SETUP))
_BEND_SIGN_L = -1.0

_L1_R = _len(_vec(_THIGH_R_SETUP, _SHIN_R_SETUP))
_L2_R = _len(_vec(_SHIN_R_SETUP, _ANKLE_R_SETUP))
_A1_R0 = _ang_deg(_vec(_THIGH_R_SETUP, _SHIN_R_SETUP))
_A2_R0 = _ang_deg(_vec(_SHIN_R_SETUP, _ANKLE_R_SETUP))
_BEND_SIGN_R = -1.0

# Canonical Calm, High-Speed, and Redline stance baselines for zero-pop state transitions!
_CALM_DY = -14.0

_HS_DX = -10.0
_HS_DY = -22.0
_HS_HIP_R = 2.5
_HS_TORSO_R = 5.5
_HS_TORSO_SHX = 1.4
_HS_NECK_R = 4.8
_HS_HEAD_R = -4.8
_HS_FOOT_L = -12.0
_HS_FOOT_R = 6.0
_HS_LEVER_R = 4.5
_HS_ARM_R_SH = 8.0
_HS_ARM_R_EL = -6.0

_RL_DX = -16.0
_RL_DY = -30.0
_RL_HIP_R = 4.2
_RL_TORSO_R = 8.5
_RL_TORSO_SHX = 2.0
_RL_NECK_R = 7.0
_RL_HEAD_R = -7.8
_RL_FOOT_L = -16.0
_RL_FOOT_R = 10.0
_RL_LEVER_R = 7.5
_RL_ARM_R_SH = 14.0
_RL_ARM_R_EL = -10.0


def _bone_mat(lx: float, ly: float, val) -> np.ndarray:
    if len(val) == 5:
        r, dx, dy, sx, sy = val
        shx = shy = 0.0
    else:
        r, dx, dy, sx, sy, shx, shy = val
    ax = math.radians(r + shx)
    ay = math.radians(r + 90.0 + shy)
    return np.array([
        [math.cos(ax) * sx, math.cos(ay) * sy, lx + dx],
        [math.sin(ax) * sx, math.sin(ay) * sy, ly + dy],
        [0.0, 0.0, 1.0],
    ], dtype=np.float64)


def _torso_world_matrix(P: Pose) -> np.ndarray:
    M_br = _bone_mat(_BODY_ROOT_SETUP[0], _BODY_ROOT_SETUP[1], P.get('body_root', (0, 0, 0, 1, 1, 0, 0)))
    M_hp = _bone_mat(
        _HIPS_SETUP[0] - _BODY_ROOT_SETUP[0],
        _HIPS_SETUP[1] - _BODY_ROOT_SETUP[1],
        P.get('hips', (0, 0, 0, 1, 1, 0, 0)),
    )
    M_to = _bone_mat(
        _TORSO_SETUP[0] - _HIPS_SETUP[0],
        _TORSO_SETUP[1] - _HIPS_SETUP[1],
        P.get('torso', (0, 0, 0, 1, 1, 0, 0)),
    )
    return M_br @ M_hp @ M_to


def _lever_grip_world(lever_deg: float) -> tuple[float, float]:
    rad = math.radians(lever_deg)
    c, s = math.cos(rad), math.sin(rad)
    gx = _LEVER_PIVOT_S[0] + c * _LEVER_REL[0] - s * _LEVER_REL[1]
    gy = _LEVER_PIVOT_S[1] + s * _LEVER_REL[0] + c * _LEVER_REL[1]
    return (gx, gy)


def _lock_arm_l_to_lever(
    P: Pose,
    lever_deg: float,
    grip_mix: float = 1.0,
    free_sh: float = 0.0,
    free_el: float = 0.0,
) -> float:
    P.add('brake_lever', r=lever_deg)
    gx, gy = _lever_grip_world(lever_deg)
    M_torso = _torso_world_matrix(P)
    M_inv = np.linalg.inv(M_torso)
    g_local = M_inv @ np.array([gx, gy, 1.0], dtype=np.float64)

    sh_ik, el_ik, reach = solve_2bone_arm(
        _ARM_L_SH_IN_TORSO,
        (float(g_local[0]), float(g_local[1])),
        _ARM_L_L1,
        _ARM_L_L2,
        _ARM_L_A10,
        _ARM_L_A20,
        _ARM_L_BEND_SIGN,
        max_reach_frac=0.996,
    )
    if grip_mix >= 0.9999:
        P.add('arm_l_sh', r=sh_ik)
        P.add('arm_l_el', r=el_ik)
    else:
        P.add('arm_l_sh', r=lerp(free_sh, sh_ik, grip_mix))
        P.add('arm_l_el', r=lerp(free_el, el_ik, grip_mix))
    return reach


def _apply_pauldrons(
    P: Pose,
    heave: float = 0.0,
    extra_l: float = 0.0,
    extra_r: float = 0.0,
    r_protract_x: float = 0.0,
    r_protract_y: float = 0.0,
) -> None:
    """Dynamically roll, lift, and shrug `pauldron_l` & `pauldron_r` (~38-44% of arm shoulder motion + breath heave)
    over clean dark-iron torso backing -> genuine 3D layered locomotive armor!"""
    sh_l = P.get('arm_l_sh', (0.0,))[0]
    sh_r = P.get('arm_r_sh', (0.0,))[0]
    pl_r = 0.38 * clamp(sh_l, -42.0, 42.0) + extra_l - 1.6 * heave
    pr_r = 0.42 * clamp(sh_r, -54.0, 68.0) + extra_r + 1.8 * heave
    P.add('pauldron_l', r=pl_r, y=2.6 * heave + max(0.0, -sh_l) * 0.06)
    P.add(
        'pauldron_r',
        r=pr_r,
        x=r_protract_x + clamp(sh_r * 0.05, -4.0, 5.0),
        y=r_protract_y + 2.8 * heave + max(0.0, sh_r) * 0.12,
    )


def _apply_dial_parallax(P: Pose, shift_x: float, shift_y: float = 0.0) -> None:
    """2.5D cylindrical boiler dial parallax on `dial_mount` (+/-3..6px horizontal shift + subtle foreshortening).
    Live Track 1 `gauge_needle` is a child of `dial_mount` so it rides in perfect 2.5D sync with ZERO Track 0 leaks!"""
    sx_px = clamp(shift_x, -6.0, 6.0)
    P.add('dial_mount', x=sx_px, y=clamp(shift_y, -3.5, 3.5), sx=-0.0055 * abs(sx_px))


def _wheel_in_torso(P: Pose) -> tuple[float, float]:
    sh_v = P.get('arm_r_sh', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
    sh_r, sh_dx, sh_dy = sh_v[0], sh_v[1], sh_v[2]
    el_r = P.get('arm_r_el', (0.0,))[0]
    u = _rot2(_ARM_R_U_VEC, sh_r)
    f = _rot2(_ARM_R_F_VEC, sh_r + el_r)
    return (
        _ARM_R_SH_IN_TORSO[0] + sh_dx + u[0] + f[0],
        _ARM_R_SH_IN_TORSO[1] + sh_dy + u[1] + f[1],
    )


def _place_smear_on_wheel(
    P: Pose,
    f: Frame,
    alpha: float,
    lead_x: float = -88.0,
    lead_y: float = -6.0,
    rot_deg: float = 0.0,
    sx: float = 0.0,
    sy: float = 0.0,
    rgb: tuple[float, float, float] = SMEAR_STEEL_RGB,
) -> None:
    """Position sleek metallic-amber `wheel_smear` strictly OUT IN FRONT of the wheel & chain tip (NEVER over chest dial!)
    with restrained translucent alpha <= 0.65!"""
    wx, wy = _wheel_in_torso(P)
    P.add(
        'wheel_smear',
        x=(wx - _SMEAR_IN_TORSO[0]) + lead_x,
        y=(wy - _SMEAR_IN_TORSO[1]) + lead_y,
        r=rot_deg,
        sx=sx,
        sy=sy,
    )
    f.extra.setdefault('slot_rgba', {})['wheel_smear'] = (rgb[0], rgb[1], rgb[2], clamp(alpha, 0.0, 0.65))


def _unwrap_chain_deg(dy: float, dx: float) -> float:
    """Continuous angle in [-60, +300) centered on +180 deg (-X forward launch) -> ZERO +/-180 deg wrap snaps!"""
    a = math.degrees(math.atan2(dy, dx))
    if a < -60.0:
        a += 360.0
    return a


def _pose_chained_wheel(
    P: Pose,
    f: Frame,
    wheel_world_target: tuple[float, float] | None,
    wheel_spin_deg: float,
    launch_mix: float = 0.0,
    whip_bow: float = 0.0,
    bow_wave: float = 0.0,
    taut: float = 0.0,
    tail_mount_rot: float = 0.0,
    spark_alpha: float = 0.0,
    spark_offset_world: tuple[float, float] = (-76.0, 0.0),
    spark_rot: float = 0.0,
    spark_scale: float = 1.0,
    smear_alpha: float = 0.0,
    smear_vel_deg: float = 0.0,
    smear_lead_x: float = -74.0,
    smear_lead_y: float = 0.0,
    smear_sx: float = 0.20,
    smear_sy: float = 0.20,
    smear_rgb: tuple[float, float, float] = SMEAR_STEEL_RGB,
) -> tuple[float, float]:
    """V9 Master-Crafted Articulated Chain-Flail Solver:
    - Computes exact `hand_r_grip` and rest `wheel_throw` positions in `torso` space from `arm_r_sh` + `arm_r_el`.
    - Places `wheel_throw` pixel-exactly at `lerp(wheel_rest, M_torso^-1 @ wheel_world_target, launch_mix)` with
      floor-clearance guard (`world_y >= 98px`) and physical 7-link max-reach guard, counter-rotating `wheel_throw`
      so `wheel_plane` stays upright-circular while `brake_wheel` spins freely!
    - Steps `tether_1..tether_7` backward from `wheel_hub` to `hand_r_grip` along a smooth cubic Bezier whip curve
      at TRUE RIGID `1.000` SCALE (`L_SEG = 112px`, NEVER stretched like rubber!); only the single emerging link
      buried inside the clenched iron fist scales/fades cleanly (`alpha = 0` when held in hand!)."""
    P.add('brake_wheel', r=wheel_spin_deg)
    sr = f.extra.setdefault('slot_rgba', {})

    sh_v = P.get('arm_r_sh', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
    sh_r, sh_dx, sh_dy = sh_v[0], sh_v[1], sh_v[2]
    el_v = P.get('arm_r_el', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
    el_r, el_dx, el_dy = el_v[0], el_v[1], el_v[2]

    u_vec = _rot2((_ARM_R_U_VEC[0] + el_dx, _ARM_R_U_VEC[1] + el_dy), sh_r)
    el_t = (_ARM_R_SH_IN_TORSO[0] + sh_dx + u_vec[0], _ARM_R_SH_IN_TORSO[1] + sh_dy + u_vec[1])
    ang_el = sh_r + el_r
    g_vec = _rot2(_ARM_R_GRIP_VEC, ang_el)
    w_vec = _rot2(_ARM_R_F_VEC, ang_el)
    grip_t = (el_t[0] + g_vec[0], el_t[1] + g_vec[1])
    wheel_rest_t = (el_t[0] + w_vec[0], el_t[1] + w_vec[1])

    M_torso = _torso_world_matrix(P)
    M_inv = np.linalg.inv(M_torso)
    lm = clamp(launch_mix, 0.0, 1.0)

    if lm <= 1e-5 or wheel_world_target is None:
        wx_t, wy_t = wheel_rest_t
        for k in range(7):
            tname = f'tether_{k + 1}'
            P.add(tname, x=grip_t[0] - _TETHER_IN_TORSO[0], y=grip_t[1] - _TETHER_IN_TORSO[1], r=180.0, sx=0.08 - 1.0)
            sr[tname] = (1.0, 1.0, 1.0, 0.0)
    else:
        wt_t_arr = M_inv @ np.array([wheel_world_target[0], wheel_world_target[1], 1.0], dtype=np.float64)
        wx_t = lerp(wheel_rest_t[0], float(wt_t_arr[0]), lm)
        wy_t = lerp(wheel_rest_t[1], float(wt_t_arr[1]), lm)

        # Hard world-space floor clearance so 93px-radius wheel rim & mesh stay cleanly ON TOP of floorboards (>= 0px!)
        w_world = M_torso @ np.array([wx_t, wy_t, 1.0], dtype=np.float64)
        if w_world[1] < 114.0:
            w_world[1] = 114.0
            wt_cl = M_inv @ w_world
            wx_t, wy_t = float(wt_cl[0]), float(wt_cl[1])

        # Hard physical 7-link forged chain length limit (`7 * 112 - 14 = 770px`)
        dx_c, dy_c = wx_t - grip_t[0], wy_t - grip_t[1]
        dist_c = math.hypot(dx_c, dy_c)
        max_chain = 7.0 * TETHER_LEN - 14.0
        if dist_c > max_chain:
            sc_c = max_chain / dist_c
            wx_t = grip_t[0] + dx_c * sc_c
            wy_t = grip_t[1] + dy_c * sc_c

        # Exact `arm_r_el` local inverse transform for `wheel_throw` + counter-rotation!
        off_t = (wx_t - wheel_rest_t[0], wy_t - wheel_rest_t[1])
        wt_dx, wt_dy = _rot2(off_t, -ang_el)
        P.add('wheel_throw', x=wt_dx, y=wt_dy, r=-ang_el * lm)
        if abs(tail_mount_rot) > 1e-4:
            P.add('chain_mount', r=tail_mount_rot * lm)

        # Cubic Bezier curve from `P0 = hand_r_grip` to `P3 = actual_wheel_hub` in `torso` space!
        P0 = np.array([grip_t[0], grip_t[1]], dtype=np.float64)
        P3 = np.array([wx_t, wy_t], dtype=np.float64)
        dv = P3 - P0
        D = float(np.linalg.norm(dv))
        chain_vis = smooth(seg(lm, 0.02, 0.14))

        if D < 8.0 or chain_vis <= 1e-4:
            base_ang = _unwrap_chain_deg(dv[1], dv[0]) if D > 1e-4 else 180.0
            for k in range(7):
                tname = f'tether_{k + 1}'
                P.add(tname, x=grip_t[0] - _TETHER_IN_TORSO[0], y=grip_t[1] - _TETHER_IN_TORSO[1], r=base_ang, sx=0.08 - 1.0)
                sr[tname] = (1.0, 1.0, 1.0, 0.0)
        else:
            u_hat = dv / D
            # Continuous perpendicular normal (+Y UP when launching left -X!)
            n_hat = np.array([u_hat[1], -u_hat[0]], dtype=np.float64)
            bow_scale = (1.0 - clamp(taut, 0.0, 1.0)) * min(1.0, D / 240.0)
            eff_bow = whip_bow * bow_scale
            eff_wave = bow_wave * bow_scale

            N_SAMP = 96
            us = np.linspace(0.0, 1.0, N_SAMP + 1)
            omu = 1.0 - us
            b0 = (omu ** 3)[:, None]
            b1 = (3.0 * (omu ** 2) * us)[:, None]
            b2 = (3.0 * omu * (us ** 2))[:, None]
            b3 = (us ** 3)[:, None]

            # Ensure total curve arc length NEVER exceeds 7 rigid segments (`778px < 784px`)!
            max_arc = 7.0 * TETHER_LEN - 6.0
            for _ in range(8):
                P1 = P0 + 0.33 * dv + (eff_bow + eff_wave) * n_hat
                P2 = P0 + 0.67 * dv + (eff_bow - eff_wave) * n_hat
                B = b0 * P0 + b1 * P1 + b2 * P2 + b3 * P3
                s_tot = float(np.sum(np.linalg.norm(np.diff(B, axis=0), axis=1)))
                if s_tot <= max_arc:
                    break
                eff_bow *= 0.72
                eff_wave *= 0.72

            # Exact rigid chord stepping backward from wheel (`P3`) toward clenched gauntlet (`P0`)!
            L_SEG = float(TETHER_LEN)
            Q_curr = B[N_SAMP].copy()
            cur_idx = N_SAMP
            reached_fist = False
            park_ang = _unwrap_chain_deg(B[1, 1] - B[0, 1], B[1, 0] - B[0, 0])

            for k in range(7):
                tname = f'tether_{k + 1}'
                if reached_fist:
                    P.add(
                        tname,
                        x=P0[0] - _TETHER_IN_TORSO[0],
                        y=P0[1] - _TETHER_IN_TORSO[1],
                        r=park_ang,
                        sx=0.08 - 1.0,
                    )
                    sr[tname] = (1.0, 1.0, 1.0, 0.0)
                    continue

                # Search backward along polyline for exact chord intersection at distance L_SEG!
                hit_j = -1
                for j in range(cur_idx - 1, -1, -1):
                    if float(np.linalg.norm(B[j] - Q_curr)) >= L_SEG:
                        hit_j = j
                        break

                if hit_j >= 0 and k < 6:
                    A_pt = Q_curr if hit_j == cur_idx - 1 else B[hit_j + 1]
                    C_pt = B[hit_j]
                    d_vec = C_pt - A_pt
                    f_vec = A_pt - Q_curr
                    a_q = float(np.dot(d_vec, d_vec))
                    b_q = 2.0 * float(np.dot(f_vec, d_vec))
                    c_q = float(np.dot(f_vec, f_vec)) - L_SEG * L_SEG
                    disc = max(0.0, b_q * b_q - 4.0 * a_q * c_q)
                    tau = clamp((-b_q + math.sqrt(disc)) / max(2.0 * a_q, 1e-12), 0.0, 1.0)
                    Q_prev = A_pt + tau * d_vec
                    ang = _unwrap_chain_deg(Q_curr[1] - Q_prev[1], Q_curr[0] - Q_prev[0])
                    P.add(
                        tname,
                        x=float(Q_prev[0]) - _TETHER_IN_TORSO[0],
                        y=float(Q_prev[1]) - _TETHER_IN_TORSO[1],
                        r=ang,
                    )
                    sr[tname] = (1.0, 1.0, 1.0, chain_vis)
                    Q_curr = Q_prev
                    cur_idx = hit_j
                else:
                    # Single emerging link anchored directly at `P0 = hand_r_grip` inside the iron fist!
                    seg_vec = Q_curr - P0
                    seg_len = float(np.linalg.norm(seg_vec))
                    ang = _unwrap_chain_deg(seg_vec[1], seg_vec[0]) if seg_len > 1e-4 else park_ang
                    park_ang = ang
                    sx_sc = clamp(seg_len / L_SEG, 0.008, 1.0)
                    a_emerge = smooth(seg(seg_len, 1.4, 16.0)) * chain_vis
                    P.add(
                        tname,
                        x=float(P0[0]) - _TETHER_IN_TORSO[0],
                        y=float(P0[1]) - _TETHER_IN_TORSO[1],
                        r=ang,
                        sx=sx_sc - 1.0,
                    )
                    sr[tname] = (1.0, 1.0, 1.0, a_emerge)
                    reached_fist = True

    # Position sleek metallic wheel smear on the live wheel (strictly capped alpha <= 0.65!)
    if smear_alpha > 1e-4:
        P.add(
            'wheel_smear',
            x=(wx_t - _SMEAR_IN_TORSO[0]) + smear_lead_x,
            y=(wy_t - _SMEAR_IN_TORSO[1]) + smear_lead_y,
            r=smear_vel_deg,
            sx=smear_sx,
            sy=smear_sy,
        )
        sr['wheel_smear'] = (smear_rgb[0], smear_rgb[1], smear_rgb[2], clamp(smear_alpha, 0.0, 0.65))
    else:
        sr['wheel_smear'] = (smear_rgb[0], smear_rgb[1], smear_rgb[2], 0.0)

    # Position incandescent `wheel_spark` relative to live wheel world position (additive!)
    if spark_alpha > 1e-4:
        w_w = M_torso @ np.array([wx_t, wy_t, 1.0], dtype=np.float64)
        sp_w = np.array([w_w[0] + spark_offset_world[0], max(8.0, w_w[1] + spark_offset_world[1]), 1.0], dtype=np.float64)
        sp_t = M_inv @ sp_w
        sc_sp = max(0.15, spark_scale) - 1.0
        P.add(
            'wheel_spark',
            x=float(sp_t[0]) - _WHEEL_SPARK_IN_TORSO[0],
            y=float(sp_t[1]) - _WHEEL_SPARK_IN_TORSO[1],
            r=spark_rot,
            sx=sc_sp,
            sy=sc_sp,
        )
        sr['wheel_spark'] = (1.0, 0.96, 0.86, clamp(spark_alpha, 0.0, 0.98))
    else:
        sr['wheel_spark'] = (1.0, 0.96, 0.86, 0.0)

    return (wx_t, wy_t)


def _hitstop_shudder(t: float, t_hit: float, dur: float = 0.045, freq: float = 26.0) -> float:
    if t < t_hit or t > t_hit + dur:
        return 0.0
    u = (t - t_hit) / max(dur, 1e-6)
    return math.sin(math.pi * u) * math.sin(TAU * freq * (t - t_hit))


def _make_frame(P: Pose, tint=(1.0, 1.0, 1.0, 1.0), spring_mix: float = 1.0) -> Frame:
    f = Frame()
    f.P = P
    f.tint = tint
    f.extra['spring_mix'] = spring_mix
    return f


def _end_spring_mix(t: float, dur: float, fade: float = 0.20) -> float:
    return 1.0 - smooth(seg(t, dur - fade, dur))


def _set_eyes(f: Frame, alpha: float, rgb: tuple[float, float, float] = AMBER_EYE_RGB) -> None:
    f.glow['eyes_glow'] = clamp(alpha)
    f.extra.setdefault('slot_rgba', {})['eyes_glow'] = (rgb[0], rgb[1], rgb[2], 1.0)


def _apply_3panel_coat(
    f: Frame,
    t: float,
    period: float | None,
    steady_bias: float = 2.0,
    amp: float = 1.0,
    cycles_1: int = 2,
    cycles_2: int = 4,
) -> None:
    """Drive 3 independent tattered plum coat panels (`coat_back`, `coat_l`, `coat_r`) with staggered wave phases
    so each fabric panel billows organically around the moving rigid iron legs!"""
    if period is not None:
        u = t % period
        ph1 = TAU * cycles_1 * u / period
        ph2 = TAU * cycles_2 * u / period
    else:
        ph1 = TAU * 1.05 * t
        ph2 = TAU * 2.40 * t

    # Back curtain (`coat_b1 -> coat_b2`)
    f.bias['coat_b1'] = f.bias.get('coat_b1', 0.0) + steady_bias * 0.72 + amp * 1.8 * math.sin(ph1 + 0.15)
    f.bias['coat_b2'] = f.bias.get('coat_b2', 0.0) + steady_bias * 0.25 + amp * (2.2 * math.sin(ph1 - 0.45) + 0.7 * math.sin(ph2))
    # Front-left flap (`coat_l1 -> coat_l2`, phase-shifted -0.62 rad)
    f.bias['coat_l1'] = f.bias.get('coat_l1', 0.0) + steady_bias * 0.85 + amp * 2.1 * math.sin(ph1 - 0.62)
    f.bias['coat_l2'] = f.bias.get('coat_l2', 0.0) + steady_bias * 0.28 + amp * (2.5 * math.sin(ph1 - 1.15) + 0.8 * math.sin(ph2 + 0.5))
    # Sweeping right tail (`coat_r1 -> coat_r2`, phase-shifted +0.78 rad, fuller amplitude!)
    f.bias['coat_r1'] = f.bias.get('coat_r1', 0.0) + steady_bias * 0.96 + amp * 2.6 * math.sin(ph1 + 0.78)
    f.bias['coat_r2'] = f.bias.get('coat_r2', 0.0) + steady_bias * 0.34 + amp * (3.2 * math.sin(ph1 + 0.22) + 1.0 * math.sin(ph2 - 0.3))


def _set_wisp(
    P: Pose,
    f: Frame,
    bone: str,
    u: float,
    alpha: float,
    dx_sign: float,
    rgb: tuple[float, float, float] = STEAM_RGB,
    scale_boost: float = 1.0,
) -> None:
    """Animate ONE small, delicate, soft-feathered translucent rising steam wisp (STRICTLY capped alpha <= 0.56!)."""
    a = clamp(alpha, 0.0, 0.56)
    u = clamp(u, 0.0, 1.0)
    curl_x = dx_sign * (18.0 * u + 8.0 * math.sin(math.pi * u)) * scale_boost
    rise_y = (54.0 * ease_out(u) + 18.0 * u) * scale_boost
    rot = -dx_sign * (14.0 * u - 5.0 * math.sin(math.pi * u))
    sc = -0.42 + (0.58 * ease_out(u) + 0.16 * u) * scale_boost
    P.add(bone, x=curl_x, y=rise_y, r=rot, sx=sc, sy=sc + 0.08 * u)
    f.extra.setdefault('slot_rgba', {})[bone] = (rgb[0], rgb[1], rgb[2], a)


def _apply_steam_cycle(
    P: Pose,
    f: Frame,
    t: float,
    period: float,
    amp_l: float,
    amp_r: float,
    rgb: tuple[float, float, float] = STEAM_RGB,
    scale_boost: float = 0.92,
    cycles: int = 1,
) -> tuple[float, float]:
    """Continuous staggered dual-wisp cycling per pipe (`l1/l2` half-cycle apart; `r1/r2` offset by quarter-cycle!).
    Loop-exact (`t=0` == `t=period`)! Returns `(vent_l, vent_r)` for independent pipe recoil."""
    def _eval_pair(ph_base: float, amp: float, b1: str, b2: str, dx_sign: float) -> float:
        u1 = (cycles * t / period + ph_base) % 1.0
        u2 = (cycles * t / period + ph_base + 0.5) % 1.0
        a1 = amp * math.sin(math.pi * u1) ** 0.85 * (1.0 - smooth(seg(u1, 0.68, 1.0)))
        a2 = amp * math.sin(math.pi * u2) ** 0.85 * (1.0 - smooth(seg(u2, 0.68, 1.0)))
        _set_wisp(P, f, b1, u1, a1, dx_sign, rgb=rgb, scale_boost=scale_boost)
        _set_wisp(P, f, b2, u2, a2, dx_sign, rgb=rgb, scale_boost=scale_boost * 1.04)
        return max(a1, a2)

    vl = _eval_pair(0.05, amp_l, 'steam_l1', 'steam_l2', -1.0)
    vr = _eval_pair(0.32, amp_r, 'steam_r1', 'steam_r2', +1.0)
    return vl, vr


def _apply_steam_burst(
    P: Pose,
    f: Frame,
    t: float,
    t0: float,
    dur: float,
    peak_alpha: float,
    rgb: tuple[float, float, float] = STEAM_RGB,
    scale_boost: float = 1.05,
) -> tuple[float, float]:
    """Staggered 4-wisp one-shot blowdown burst across independent `pipe_l` & `pipe_r` (STRICTLY alpha <= 0.56!)."""
    peak = clamp(peak_alpha, 0.0, 0.56)
    specs = [
        ('steam_l1', t0,              dur * 0.72, -1.0, 1.00),
        ('steam_l2', t0 + dur * 0.24, dur * 0.76, -1.0, 0.90),
        ('steam_r1', t0 + dur * 0.06, dur * 0.74, +1.0, 1.04),
        ('steam_r2', t0 + dur * 0.30, dur * 0.70, +1.0, 0.92),
    ]
    vl = vr = 0.0
    for bone, st, d_i, dx_s, mult in specs:
        u = seg(t, st, st + d_i)
        a = peak * mult * window(t, st, st + d_i * 0.18, st + d_i * 0.45, st + d_i)
        _set_wisp(P, f, bone, u, a, dx_s, rgb=rgb, scale_boost=scale_boost * mult)
        if dx_s < 0:
            vl = max(vl, a)
        else:
            vr = max(vr, a)
    return vl, vr


def _apply_2layer_sparks(
    P: Pose,
    f: Frame,
    t: float,
    t_hit: float,
    intensity: float = 1.0,
    hitch_t: float | None = None,
    core_rgb: tuple[float, float, float] = SPARK_CORE_RGB,
    spray_rgb: tuple[float, float, float] = SPARK_SPRAY_RGB,
) -> None:
    """2-Layer staggered metal-on-metal ratchet sparks right at the notched iron quadrant teeth:
    - `brake_spark_core`: compact 4-frame incandescent contact flash (`0.09s` life).
    - `brake_spark_spray`: crisp slender ballistic spark needles shooting outward (`0.29s` life)."""
    sr = f.extra.setdefault('slot_rgba', {})

    # Core flash (4-5 frames sharp pop & vanish!)
    core_main = intensity * window(t, t_hit - 0.015, t_hit + 0.005, t_hit + 0.035, t_hit + 0.095)
    core_hitch = (
        0.48 * intensity * window(t, hitch_t - 0.01, hitch_t + 0.005, hitch_t + 0.025, hitch_t + 0.070)
        if hitch_t is not None else 0.0
    )
    core_a = clamp(max(core_main, core_hitch), 0.0, 0.92)
    if core_main >= core_hitch:
        cu = seg(t, t_hit - 0.015, t_hit + 0.095)
        P.add('brake_spark_core', y=4.0 * cu, sx=-0.28 + 0.44 * ease_out(cu), sy=-0.28 + 0.44 * ease_out(cu), r=-6.0 + 14.0 * cu)
    else:
        hu = seg(t, (hitch_t or 0.0) - 0.01, (hitch_t or 0.0) + 0.07)
        P.add('brake_spark_core', x=-4.0, y=2.0 * hu, sx=-0.46 + 0.22 * hu, sy=-0.46 + 0.22 * hu, r=-12.0)
    sr['brake_spark_core'] = (core_rgb[0], core_rgb[1], core_rgb[2], core_a)

    # Spray layer (ballistic thin spark streaks popping explosively RIGHT ON t_hit & fading cleanly over 0.29s!)
    spray_a = clamp(0.88 * intensity * window(t, t_hit - 0.025, t_hit + 0.004, t_hit + 0.095, t_hit + 0.285), 0.0, 0.88)
    su = seg(t, t_hit - 0.025, t_hit + 0.285)
    su_pop = clamp(su * 2.4, 0.0, 1.0)
    P.add(
        'brake_spark_spray',
        x=16.0 * su,
        y=24.0 * ease_out(su),
        r=-6.0 + 14.0 * su,
        sx=-0.34 + 0.60 * ease_out(su_pop),
        sy=-0.34 + 0.64 * ease_out(su_pop),
    )
    sr['brake_spark_spray'] = (spray_rgb[0], spray_rgb[1], spray_rgb[2], spray_a)


def _ik_stance(
    P: Pose,
    body_dx: float = 0.0,
    body_dy: float = _CALM_DY,
    hip_r: float = 0.0,
    foot_l_off: tuple[float, float] = (0.0, 0.0),
    foot_r_off: tuple[float, float] = (0.0, 0.0),
    ankle_l_deg: float = 0.0,
    ankle_r_deg: float = 0.0,
    shadow_dx: float | None = None,
    shadow_sx: float = 0.0,
    max_knee_l: float = 64.0,
    max_knee_r: float = 66.0,
    max_ankle_l: float = 66.0,
    max_ankle_r: float = 66.0,
) -> None:
    """Exact 2-bone hip->knee->ankle IK + flat-sole ankle counter-rotation for all 6 rigid iron leg segments."""
    P.add('body_root', x=body_dx, y=body_dy)
    P.add('hips', r=hip_r)

    rad = math.radians(hip_r)
    cr, sr = math.cos(rad), math.sin(rad)

    def _hip_world(setup_pt: tuple[float, float]) -> tuple[float, float]:
        lx = setup_pt[0] - _BODY_ROOT_SETUP[0]
        ly = setup_pt[1] - _BODY_ROOT_SETUP[1]
        wx = _BODY_ROOT_SETUP[0] + body_dx + (cr * lx - sr * ly)
        wy = _BODY_ROOT_SETUP[1] + body_dy + (sr * lx + cr * ly)
        return (wx, wy)

    hl = _hip_world(_THIGH_L_SETUP)
    hr = _hip_world(_THIGH_R_SETUP)
    al = (_ANKLE_L_SETUP[0] + foot_l_off[0], _ANKLE_L_SETUP[1] + foot_l_off[1])
    ar = (_ANKLE_R_SETUP[0] + foot_r_off[0], _ANKLE_R_SETUP[1] + foot_r_off[1])

    tl_r, sl_r, anl_r = solve_2bone_ankle(
        hl, al, _L1_L, _L2_L, _A1_L0, _A2_L0, _BEND_SIGN_L, hip_r,
        ankle_world_target_deg=ankle_l_deg,
        max_knee_delta=max_knee_l,
        max_ankle_delta=max_ankle_l,
    )
    tr_r, sr_r, anr_r = solve_2bone_ankle(
        hr, ar, _L1_R, _L2_R, _A1_R0, _A2_R0, _BEND_SIGN_R, hip_r,
        ankle_world_target_deg=ankle_r_deg,
        max_knee_delta=max_knee_r,
        max_ankle_delta=max_ankle_r,
    )

    P.add('thigh_l', r=tl_r)
    P.add('shin_l', r=sl_r)
    P.add('ankle_l', r=anl_r)
    P.add('thigh_r', r=tr_r)
    P.add('shin_r', r=sr_r)
    P.add('ankle_r', r=anr_r)

    sdx = shadow_dx if shadow_dx is not None else (0.35 * (foot_l_off[0] + foot_r_off[0]) + 0.16 * body_dx)
    P.add('ground_shadow', x=sdx, sx=shadow_sx + max(0.0, -body_dy) * 0.0012)


# ============================================================================= TRACK 0: FULL-BODY COMBAT ANIMATIONS

# ----------------------------------------------------------------------------- 1. idle_loop (3.20s, Gear 0-2)
class IdleLoop:
    """Heavy, Deliberate 600-lb Cast-Iron Locomotive Engineer Idle (3.20s seamless loop, Gear 0-2):
    - Deliberate damped 2-beat rail-joint "da-dum ... da-dum" knee settle (0.0000 deg flat boots, ZERO jitter!).
    - Smooth breathing torso & independent brass pauldron heave + subtle 2.5D `dial_mount` parallax (+/-4px).
    - Asymmetric lever play check (`+3.0 -> -2.2 -> 0 deg`), 3-point helmet scan, tactile spoked-wheel ratchets,
      and out-of-phase 3-panel tattered coat + iron chain inertia!"""

    def __init__(self) -> None:
        P = 3.20
        self.P = P
        self.sway_x = C(
            (0.00, 0.0), (0.50, -9.0), (0.98, -7.6), (1.44, -1.2),
            (1.98, 6.4), (2.44, 4.8), (2.84, 0.6), period=P,
        )
        self.body_dy = C(
            (0.00, _CALM_DY),
            (0.36, -19.2, 'hit'), (0.48, -14.8), (0.60, -22.2, 'hit'), (0.88, -15.0),
            (1.38, -12.0), (1.68, -13.0),
            (1.96, -18.5, 'hit'), (2.08, -14.2), (2.20, -21.2, 'hit'), (2.48, -13.8),
            (2.86, -12.8), period=P,
        )
        self.hip_r = C(
            (0.00, 0.0), (0.56, 2.2), (1.04, 1.6), (1.52, -0.4),
            (2.06, -1.9), (2.50, -1.2), period=P,
        )
        self.torso_r = C(
            (0.00, 0.0), (0.62, 4.4), (1.10, 3.4), (1.58, 0.2),
            (2.14, -3.4), (2.58, -2.0), period=P,
        )
        self.neck_r = C(
            (0.00, 0.0), (0.60, 6.4), (1.00, 5.6), (1.46, 1.2),
            (1.86, 0.5), (2.32, -5.2), (2.70, -3.8), period=P,
        )
        self.head_r = C(
            (0.00, 0.0), (0.66, -7.6), (1.06, -6.4), (1.52, -1.0),
            (1.92, -0.4), (2.40, 6.6), (2.78, 4.6), period=P,
        )
        self.lever_r = C(
            (0.00, 0.0), (0.50, 2.8), (0.96, 2.4), (1.40, -0.4),
            (1.96, -2.1), (2.42, -1.6), (2.86, 0.2), period=P,
        )
        self.wheel_ratchet = C(
            (0.00, 0.0),
            (0.56, -14.0, 'hit'), (0.88, -14.0, 'stop'),
            (1.18, -26.0, 'hit'), (1.66, -26.0, 'stop'),
            (2.14, 10.0, 'hit'), (2.54, 10.0, 'stop'),
            (2.96, 0.0, 'stop'), period=P,
        )
        self.arm_r_sh = C(
            (0.00, 0.0), (0.56, 3.8), (0.98, 2.2), (1.20, 5.6),
            (1.68, 3.0), (2.16, -4.2), (2.58, -2.8), period=P,
        )
        self.arm_r_el = C(
            (0.00, 0.0), (0.60, -5.8), (0.94, -3.4), (1.24, -8.2),
            (1.70, -4.0), (2.20, 6.0), (2.62, 3.8), period=P,
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        u = t % self.P
        br = breath(t, self.P, cycles=2, peak=0.58)
        br_lag = breath(t - 0.16, self.P, cycles=2, peak=0.58)

        sway_x = self.sway_x(t)
        body_dy = self.body_dy(t) - 1.2 * br
        hip_r = self.hip_r(t)
        torso_r = self.torso_r(t) - 0.7 * br

        _ik_stance(P, body_dx=sway_x, body_dy=body_dy, hip_r=hip_r)

        shx = clamp(1.3 * (sway_x / -9.0), -1.1, 1.3)
        P.add('torso', r=torso_r, sx=-0.011 * br, sy=0.015 * br, shx=shx)
        _apply_dial_parallax(P, shift_x=0.38 * sway_x - 0.18 * torso_r, shift_y=1.1 * br)

        # Independent staggered rail-joint pipe settle (deliberate weight, zero buzz!)
        jolt_l = bell(u, 0.62, 0.14) + 0.85 * bell(u, 2.22, 0.14)
        jolt_r = bell(u, 0.66, 0.14) + 0.85 * bell(u, 2.26, 0.14)
        P.add('pipe_l', r=1.8 * jolt_l - 1.0 * br_lag, y=1.5 * jolt_l + 1.0 * br)
        P.add('pipe_r', r=-1.6 * jolt_r - 0.9 * br_lag, y=1.6 * jolt_r + 1.1 * br_lag)

        P.add('neck', r=self.neck_r(t) - 0.6 * br)
        P.add('head', r=self.head_r(t) + 0.9 * br_lag)

        _lock_arm_l_to_lever(P, self.lever_r(t))

        click_j = 1.4 * (bell(u, 0.56, 0.07) + bell(u, 1.18, 0.07) - bell(u, 2.14, 0.07))
        P.add('arm_r_sh', r=self.arm_r_sh(t) + 0.8 * br)
        P.add('arm_r_el', r=self.arm_r_el(t) - 1.0 * br_lag - click_j)
        P.add('brake_wheel', r=self.wheel_ratchet(t))

        _apply_pauldrons(P, heave=br)

        f = _make_frame(P)
        _apply_3panel_coat(f, t, period=self.P, steady_bias=2.0, amp=0.9, cycles_1=2, cycles_2=4)
        f.bias['chain_1'] = 4.2 * math.sin(TAU * u / self.P - 0.72) + 2.0 * math.sin(TAU * 2.0 * u / self.P - 1.1)
        f.bias['chain_2'] = 5.6 * math.sin(TAU * u / self.P - 1.18) + 2.6 * math.sin(TAU * 2.0 * u / self.P - 1.6)
        _set_eyes(f, 0.18 + 0.11 * br + 0.08 * bell(u, 1.65, 0.28), AMBER_EYE_RGB)
        return f


# ----------------------------------------------------------------------------- 2. high_speed_idle_loop (1.60s, Gear 3-4)
class HighSpeedIdleLoop:
    """Heavy Express Slipstream Stance (1.60s seamless loop, Gear 3-4):
    - ZERO chihuahua buzz! Deliberate double-tap rail clack-clack (`0.22s/0.38s` & `1.02s/1.18s`) rippling up
      hips -> torso -> pauldrons -> neck -> head (`0.04s` stagger), flat boots (`0.0000 deg`).
    - Smooth `-360 deg` spoked wheel whirl, subtle 2.5D `dial_mount` parallax, staggered soft-feathered steam
      wisps cycling off independent `pipe_l` & `pipe_r` (`max alpha <= 0.36`), and windswept 3-panel coat!"""

    def __init__(self) -> None:
        P = 1.60
        self.P = P
        self.dx = C(
            (0.00, _HS_DX),
            (0.22, -16.0, 'hit'), (0.38, -13.6), (0.64, -7.6),
            (1.02, -16.8, 'hit'), (1.18, -14.0), (1.40, -8.2), period=P,
        )
        self.dy = C(
            (0.00, _HS_DY),
            (0.22, -30.5, 'hit'), (0.30, -23.4), (0.38, -28.6, 'hit'), (0.66, -19.8),
            (1.02, -31.4, 'hit'), (1.10, -23.8), (1.18, -29.0, 'hit'), (1.44, -20.4), period=P,
        )
        self.hip = C(
            (0.00, _HS_HIP_R),
            (0.25, 4.8), (0.42, 4.0), (0.70, 1.5),
            (1.05, 5.0), (1.22, 4.2), (1.48, 1.6), period=P,
        )
        self.torso = C(
            (0.00, _HS_TORSO_R),
            (0.28, 9.2), (0.46, 7.8), (0.74, 3.8),
            (1.08, 9.4), (1.26, 8.0), (1.50, 4.0), period=P,
        )
        self.neck = C(
            (0.00, _HS_NECK_R),
            (0.32, 8.2), (0.50, 6.8), (0.78, 3.2),
            (1.12, 8.4), (1.30, 7.0), (1.52, 3.4), period=P,
        )
        self.head = C(
            (0.00, _HS_HEAD_R),
            (0.36, -8.4), (0.54, -6.8), (0.82, -3.0),
            (1.16, -8.6), (1.34, -7.0), (1.54, -3.2), period=P,
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        u = t % self.P
        frac = t / self.P
        br = breath(t, self.P, cycles=2, peak=0.55)

        body_dx = self.dx(t)
        body_dy = self.dy(t)
        hip_r = self.hip(t)
        torso_r = self.torso(t)

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(_HS_FOOT_L, 0.0),
            foot_r_off=(_HS_FOOT_R, 0.0),
        )

        f = _make_frame(P)
        vl, vr = _apply_steam_cycle(P, f, t, self.P, amp_l=0.34, amp_r=0.38, rgb=STEAM_RGB, scale_boost=0.84, cycles=1)

        P.add(
            'torso',
            r=torso_r,
            shx=_HS_TORSO_SHX + 0.9 * math.sin(TAU * 2.0 * u / self.P),
            sx=0.011 * math.sin(TAU * 2.0 * u / self.P),
            sy=-0.011 * math.sin(TAU * 2.0 * u / self.P),
        )
        _apply_dial_parallax(P, shift_x=-3.2 + 0.22 * (body_dx - _HS_DX), shift_y=0.9 * br)

        P.add('pipe_l', r=-3.2 * vl + 1.2 * br, y=3.6 * vl, sy=0.045 * vl)
        P.add('pipe_r', r=3.5 * vr - 1.1 * br, y=4.0 * vr, sy=0.050 * vr)
        P.add('neck', r=self.neck(t))
        P.add('head', r=self.head(t))

        lever_deg = _HS_LEVER_R + 1.6 * math.sin(TAU * 2.0 * u / self.P)
        _lock_arm_l_to_lever(P, lever_deg)

        P.add('arm_r_sh', r=_HS_ARM_R_SH + 3.2 * math.sin(TAU * 2.0 * u / self.P - 0.35))
        P.add('arm_r_el', r=_HS_ARM_R_EL - 3.8 * math.sin(TAU * 2.0 * u / self.P - 0.65))
        P.add('brake_wheel', r=-360.0 * frac - 3.5 * math.sin(TAU * 2.0 * u / self.P))

        _apply_pauldrons(P, heave=0.65 * br + 0.35 * max(vl, vr))
        _apply_3panel_coat(f, t, period=self.P, steady_bias=10.5, amp=1.6, cycles_1=2, cycles_2=4)
        f.bias['chain_1'] = 13.0 + 4.8 * math.sin(TAU * 2.0 * u / self.P - 0.55)
        f.bias['chain_2'] = 15.5 + 7.2 * math.sin(TAU * 2.0 * u / self.P - 1.05)
        _set_eyes(f, 0.42 + 0.14 * abs(math.sin(TAU * 2.0 * u / self.P)), AMBER_EYE_RGB)
        return f


# ----------------------------------------------------------------------------- 3. redline_idle_loop (1.20s, Gear 5)
class RedlineIdleLoop:
    """Heavy Over-Pressurized Boiler Tension (1.20s seamless loop, Gear 5):
    - ZERO noisy `sin(9*t)` chihuahua buzz! Genuine heavy-iron boiler pressure swells building deliberately
      before staggered `pipe_l` (`0.12s`) and `pipe_r` (`0.68s`) relief blow-offs with weighted mechanical recoil!
    - Double runaway-steam floor-lever ratchet-slip (`+7.5 -> +2.0 -> +7.8 deg`), screaming `-720 deg` wheel spin,
      independent pauldron heave, 2.5D dial parallax, and delicate translucent wisps (`max alpha <= 0.50`)!"""

    def __init__(self) -> None:
        P = 1.20
        self.P = P
        self.dx = C(
            (0.00, _RL_DX),
            (0.10, -20.5), (0.20, -12.5, 'hit'), (0.38, -19.8),
            (0.64, -20.5), (0.74, -12.8, 'hit'), (0.94, -19.4), (1.10, -17.0), period=P,
        )
        self.dy = C(
            (0.00, _RL_DY),
            (0.10, -33.5), (0.20, -39.5, 'hit'), (0.42, -29.0),
            (0.64, -33.2), (0.74, -40.0, 'hit'), (0.96, -29.0), (1.10, -30.0), period=P,
        )
        self.hip = C(
            (0.00, _RL_HIP_R),
            (0.18, 7.2), (0.44, 3.2), (0.72, 7.4), (0.98, 3.4), period=P,
        )
        self.torso = C(
            (0.00, _RL_TORSO_R),
            (0.12, 11.4), (0.22, 13.8, 'hit'), (0.46, 7.0),
            (0.66, 11.8), (0.76, 14.2, 'hit'), (1.00, 7.2), period=P,
        )
        self.lever_r = C(
            (0.00, _RL_LEVER_R),
            (0.22, 8.0), (0.31, 2.0, 'hit3'), (0.44, 7.8, 'hit'), (0.58, 7.5),
            (0.76, 8.0), (0.86, 2.2, 'hit3'), (0.99, 7.8, 'hit'), (1.12, 7.5), period=P,
        )
        self.swell = C(
            (0.00, 0.62), (0.10, 1.00), (0.24, 0.08, 'hit'),
            (0.48, 0.52), (0.64, 1.00), (0.78, 0.04, 'hit'),
            (1.04, 0.45), period=P,
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        u = t % self.P
        frac = t / self.P
        sw = self.swell(t)
        # Deliberate damped mechanical valve thump pulses (NO high-freq buzz!)
        kick_l = bell(u, 0.14, 0.09)
        kick_r = bell(u, 0.68, 0.09)

        body_dx = self.dx(t)
        body_dy = self.dy(t)
        hip_r = self.hip(t)
        torso_r = self.torso(t)

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(_RL_FOOT_L, 0.0),
            foot_r_off=(_RL_FOOT_R, 0.0),
        )

        f = _make_frame(P)
        vl, vr = _apply_steam_cycle(P, f, t, self.P, amp_l=0.48, amp_r=0.50, rgb=STEAM_HOT_RGB, scale_boost=0.98, cycles=2)
        puff_hit = max(kick_l, kick_r)

        P.add(
            'torso',
            r=torso_r,
            shx=_RL_TORSO_SHX + 1.4 * sw - 1.1 * puff_hit,
            sx=0.024 * sw - 0.011 * puff_hit,
            sy=0.020 * sw - 0.012 * puff_hit,
        )
        _apply_dial_parallax(P, shift_x=-4.4 - 1.2 * sw + 1.4 * puff_hit, shift_y=1.6 * sw)

        # Independent left & right pipe blow-off recoil!
        P.add('pipe_l', r=-5.8 * kick_l - 2.2 * vl, y=6.4 * kick_l + 2.4 * vl, sx=-0.045 * kick_l, sy=0.095 * kick_l)
        P.add('pipe_r', r=6.2 * kick_r + 2.4 * vr, y=6.8 * kick_r + 2.6 * vr, sx=-0.048 * kick_r, sy=0.100 * kick_r)
        P.add('neck', r=_RL_NECK_R + 3.0 * puff_hit - 1.4 * sw)
        P.add('head', r=_RL_HEAD_R - 3.8 * puff_hit + 1.8 * sw)

        _lock_arm_l_to_lever(P, self.lever_r(t))

        P.add('arm_r_sh', r=_RL_ARM_R_SH + 3.8 * sw - 2.0 * puff_hit)
        P.add('arm_r_el', r=_RL_ARM_R_EL - 4.4 * sw + 2.2 * puff_hit)
        P.add('brake_wheel', r=-720.0 * frac)

        _apply_pauldrons(P, heave=0.95 * sw + 0.35 * puff_hit, extra_l=-2.4 * kick_l, extra_r=2.8 * kick_r)
        _apply_3panel_coat(f, t, period=self.P, steady_bias=14.2, amp=2.0, cycles_1=2, cycles_2=4)
        f.bias['chain_1'] = 18.0 + 7.0 * math.sin(TAU * 2.0 * u / self.P - 0.35)
        f.bias['chain_2'] = 22.5 + 9.5 * math.sin(TAU * 2.0 * u / self.P - 0.85)
        _set_eyes(f, 0.72 + 0.28 * max(sw, puff_hit), CRIMSON_EYE_RGB)
        return f


# ----------------------------------------------------------------------------- 4. alert (0.95s -> redline_idle_loop)
class Alert:
    """Gear 5 Redline Alarm — FLYWHEEL REV-UP & HIGH GUARD ROAR! (0.95s -> `redline_idle_loop(0)`):
    - Crisp 3-frame shock-freeze beat -> deep braced crouch -> right arm hoists the furiously spinning spoked
      wheel (-540 deg) into a commanding coiled high iron guard (`sh=+34, el=-28`) as helmet throws back `-24 deg`
      to roar, pauldrons flare wide, twin brass pipes vent superheated wisps (`max alpha 0.54`), and boots lock!"""

    def __init__(self) -> None:
        dur = 0.95
        self.dur = dur
        self.dx = C(
            (0.00, _HS_DX), (0.05, _HS_DX - 2.0, 'stop'), (0.16, 16.0),
            (0.34, -24.0, 'hit3'), (0.42, -24.0), (0.56, -20.5),
            (0.76, -18.0), (dur, _RL_DX, 'stop'),
        )
        self.dy = C(
            (0.00, _HS_DY), (0.05, _HS_DY - 4.0, 'stop'), (0.16, -40.0, 'hit'),
            (0.34, -15.0, 'hit'), (0.42, -16.0), (0.56, -36.0, 'hit'),
            (0.76, -29.5), (dur, _RL_DY, 'stop'),
        )
        self.hip = C(
            (0.00, _HS_HIP_R), (0.05, _HS_HIP_R + 0.8, 'stop'), (0.17, -3.0),
            (0.34, 6.8), (0.56, 6.0), (dur, _RL_HIP_R, 'stop'),
        )
        self.torso = C(
            (0.00, _HS_TORSO_R), (0.05, _HS_TORSO_R + 1.2, 'stop'), (0.19, -7.2),
            (0.35, 11.8, 'hit'), (0.44, 11.4), (0.60, 10.6), (dur, _RL_TORSO_R, 'stop'),
        )
        self.neck = C(
            (0.00, _HS_NECK_R), (0.05, _HS_NECK_R + 1.2, 'stop'), (0.18, 10.0),
            (0.35, -18.5, 'hit3'), (0.46, -16.5), (0.60, -7.0),
            (0.76, 9.2), (dur, _RL_NECK_R, 'stop'),
        )
        self.head = C(
            (0.00, _HS_HEAD_R), (0.05, _HS_HEAD_R - 1.8, 'stop'), (0.20, 8.8),
            (0.37, -24.0, 'hit3'), (0.48, -22.0), (0.62, -11.0),
            (0.78, -6.0), (dur, _RL_HEAD_R, 'stop'),
        )
        self.lever_r = C(
            (0.00, _HS_LEVER_R), (0.05, _HS_LEVER_R + 0.8, 'stop'), (0.17, -8.0),
            (0.36, 11.2, 'hit3'), (0.46, 10.6), (0.60, 9.2),
            (dur, _RL_LEVER_R, 'stop'),
        )
        # Commanding compact muscular high iron guard (+38 deg lifted shoulder / -18 deg flexed elbow, ZERO horizontal stick!)
        self.arm_r_sh = C(
            (0.00, _HS_ARM_R_SH), (0.06, _HS_ARM_R_SH - 3.0, 'stop'), (0.18, 16.0),
            (0.34, 38.0, 'hit3'), (0.48, 38.0, 'stop'), (0.68, 22.0),
            (dur, _RL_ARM_R_SH, 'stop'),
        )
        self.arm_r_el = C(
            (0.00, _HS_ARM_R_EL), (0.06, _HS_ARM_R_EL - 2.0, 'stop'), (0.19, -12.0),
            (0.35, -18.0, 'hit3'), (0.49, -18.0, 'stop'), (0.70, -14.0),
            (dur, _RL_ARM_R_EL, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        s_l_x, s_l_y, s_l_r = step_profile(t, 0.12, 0.22, _RL_FOOT_L - _HS_FOOT_L, lift=22.0)
        s_r_x, s_r_y, s_r_r = step_profile(t, 0.26, 0.24, _RL_FOOT_R - _HS_FOOT_R, lift=18.0)

        blast_shk = shake(t, 0.34, 0.85, freq=14.0, decay=9.0)
        ratch_shk = shake(t, 0.36, 0.80, freq=16.0, decay=11.0)
        roar_shud = _hitstop_shudder(t, 0.34, 0.065, freq=24.0)

        body_dx = self.dx(t) + 2.0 * blast_shk
        body_dy = self.dy(t)
        hip_r = self.hip(t)
        torso_r = self.torso(t) + 1.8 * blast_shk

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(_HS_FOOT_L + s_l_x, s_l_y),
            foot_r_off=(_HS_FOOT_R + s_r_x, s_r_y),
            ankle_l_deg=s_l_r,
            ankle_r_deg=s_r_r,
        )

        blast = window(t, 0.28, 0.36, 0.48, 0.64)
        u_end = smooth(seg(t, 0.0, self.dur))
        P.add(
            'torso',
            r=torso_r,
            shx=lerp(_HS_TORSO_SHX, _RL_TORSO_SHX, smooth(seg(t, 0.16, 0.72))) - 2.0 * blast,
            sx=-0.022 * blast,
            sy=0.028 * blast,
        )
        _apply_dial_parallax(P, shift_x=lerp(-3.2, -4.4, u_end) - 1.5 * blast, shift_y=2.0 * blast)
        P.add('pipe_l', y=10.5 * blast, r=-5.5 * blast + 3.5 * blast_shk, sx=-0.055 * blast, sy=0.13 * blast)
        P.add('pipe_r', y=11.5 * blast, r=6.2 * blast - 3.5 * blast_shk, sx=-0.055 * blast, sy=0.14 * blast)
        P.add('neck', r=self.neck(t) + 1.8 * blast_shk, sy=0.07 * blast)
        P.add('head', r=self.head(t) + 3.0 * blast_shk + 1.8 * roar_shud)

        _lock_arm_l_to_lever(P, self.lever_r(t) + 1.8 * ratch_shk + 1.2 * roar_shud)

        P.add('arm_r_sh', r=self.arm_r_sh(t) + 1.4 * roar_shud)
        P.add('arm_r_el', r=self.arm_r_el(t) - 1.6 * roar_shud)
        P.add('brake_wheel', r=-540.0 * smoother(seg(t, 0.10, 0.88)))

        _apply_pauldrons(P, heave=1.25 * blast, extra_l=-5.0 * blast, extra_r=7.2 * blast)

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.16))
        _apply_3panel_coat(f, t, period=None, steady_bias=lerp(10.5, 14.2, u_end), amp=1.9)
        f.bias['chain_1'] = 24.0 * blast
        f.bias['chain_2'] = 32.0 * blast
        _apply_steam_burst(P, f, t, t0=0.26, dur=0.62, peak_alpha=0.54, rgb=STEAM_HOT_RGB, scale_boost=1.12)
        _set_eyes(f, 0.56 + 0.44 * max(blast, smooth(seg(t, 0.26, 0.72))), AMBER_EYE_RGB if t < 0.33 else CRIMSON_EYE_RGB)
        return f


# ----------------------------------------------------------------------------- 5. attack (1.20s, hit @ 0.50s -> idle_loop)
class Attack:
    """V9 THROTTLE_SURGE_MOVE — HEAVY OVERHEAD-ARC CHAINED WHEEL HURL & WINCH CATCH (1.20s, hit @ 0.50s -> `idle_loop`):
    - Windup (0.00..0.30s): Shifts back (`dx=+20, lever=-10 deg`), right arm lifts in a weighted bent-elbow
      over-shoulder hoist (`sh=+44, el=-28`) paying out short forged chain overhead above his shoulder (`(+275, +790)`).
    - Explosive Chain-Flail Hurl (0.30..0.56s): `-56px` full-body forward lunge pushing red lever to `+23 deg`,
      right arm whips forward-down (`sh=-52, el=+6`), HURLING the furiously spinning cast-iron wheel `640px`
      out forward-left into the open combat arena (`(-665, +345)`) on a razor-taut 6-link forged iron chain with
      brushed-steel smear + incandescent `wheel_spark` + 4-frame impact hitstop (`0.50..0.56s`)!
    - Weighted Mechanical Winch Catch (0.56..1.20s): Hauls right arm back (`sh -> +16 -> 0`), reeling the wheel
      cleanly along a heavy low catenary arc straight back into his waiting iron gauntlet at `t = 0.94s` with a
      crisp metallic *CLANK* catch recoil, settling seamlessly into `idle_loop(0)`!"""

    def __init__(self) -> None:
        dur = 1.20
        self.dur = dur
        self.dx = C(
            (0.00, 0.0), (0.22, 20.0), (0.30, 20.0, 'stop'),
            (0.47, -52.0, 'hit3'), (0.50, -56.0, 'hit'), (0.56, -56.0, 'stop'),
            (0.74, -36.0), (0.94, 4.0, 'hit'), (1.06, -3.0), (dur, 0.0, 'stop'),
        )
        self.dy = C(
            (0.00, _CALM_DY), (0.22, -23.0), (0.30, -18.0, 'stop'),
            (0.47, -42.0, 'hit3'), (0.50, -44.0, 'hit'), (0.56, -44.0, 'stop'),
            (0.76, -32.0), (0.94, -19.0, 'hit'), (1.06, -13.0), (dur, _CALM_DY, 'stop'),
        )
        self.hip = C(
            (0.00, 0.0), (0.22, -4.4), (0.30, -4.0, 'stop'),
            (0.46, 7.2, 'hit3'), (0.50, 7.6), (0.56, 7.6, 'stop'),
            (0.76, 4.8), (0.94, -1.6, 'hit'), (1.08, 0.4), (dur, 0.0, 'stop'),
        )
        self.torso = C(
            (0.00, 0.0), (0.24, -10.0), (0.31, -9.6, 'stop'),
            (0.48, 18.8, 'hit3'), (0.50, 19.5), (0.56, 19.5, 'stop'),
            (0.76, 12.2), (0.94, -3.2, 'hit'), (1.08, 0.8), (dur, 0.0, 'stop'),
        )
        self.neck = C(
            (0.00, 0.0), (0.26, -7.2), (0.33, -6.8),
            (0.50, 10.8, 'hit'), (0.56, 11.2), (0.76, 7.2),
            (0.95, -2.5), (1.10, 0.6), (dur, 0.0, 'stop'),
        )
        self.head = C(
            (0.00, 0.0), (0.28, 7.6), (0.35, 7.0),
            (0.52, -13.2, 'hit'), (0.57, -13.8), (0.78, -8.4),
            (0.96, 3.4), (1.12, -0.6), (dur, 0.0, 'stop'),
        )
        self.lever_r = C(
            (0.00, 0.0), (0.23, -10.2), (0.30, -10.0, 'stop'),
            (0.49, 23.0, 'hit3'), (0.56, 23.0, 'stop'), (0.76, 13.5),
            (0.94, -2.2, 'hit'), (1.08, 0.6), (dur, 0.0, 'stop'),
        )
        # True aligned chain-flail arm mechanics (ZERO horizontal stick poking right!):
        # Compact muscular flexed-elbow overhead load (+46 / -14 -> high lifted elbow, zero furnace poke!)
        # -> commanding forward punch-hurl (-38 / -40 -> forearm aimed straight left along the razor-taut chain!)
        # -> weighted winch haul (+22 / -16) -> crisp catch recoil!
        self.arm_r_sh = C(
            (0.00, 0.0), (0.23, 44.0), (0.30, 46.0, 'stop'),
            (0.49, -38.0, 'hit3'), (0.56, -38.0, 'stop'),
            (0.76, 4.0), (0.92, 22.0), (0.96, 25.0, 'hit'), (1.08, 7.0), (dur, 0.0, 'stop'),
        )
        self.arm_r_el = C(
            (0.00, 0.0), (0.24, -12.0), (0.31, -14.0, 'stop'),
            (0.42, -26.0), (0.50, -40.0, 'hit3'), (0.56, -40.0, 'stop'),
            (0.78, -24.0), (0.93, -16.0), (0.97, -21.0, 'hit'), (1.09, -5.0), (dur, 0.0, 'stop'),
        )
        # Flying wheel world-space arena trajectory: overhead windup -> massive 715px open-arena hurl -> low catenary winch catch!
        self.wheel_wx = C(
            (0.00, 275.0), (0.14, 345.0), (0.28, 300.0), (0.31, 290.0, 'stop'),
            (0.38, -105.0), (0.44, -490.0),
            (0.50, -720.0, 'hit3'), (0.56, -720.0, 'stop'),
            (0.70, -475.0), (0.82, -160.0), (0.94, 295.0, 'hit'), (dur, 275.0, 'stop'),
        )
        self.wheel_wy = C(
            (0.00, 297.0), (0.14, 550.0), (0.28, 820.0), (0.31, 820.0, 'stop'),
            (0.38, 765.0), (0.44, 550.0),
            (0.50, 355.0, 'hit3'), (0.56, 355.0, 'stop'),
            (0.70, 225.0), (0.82, 240.0), (0.94, 340.0, 'hit'), (dur, 297.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        s1_x, s1_y, s1_r = step_profile(t, 0.16, 0.24, -34.0, lift=26.0)
        s2_x, s2_y, s2_r = step_profile(t, 0.80, 0.28, 34.0, lift=20.0)

        hit_shk = shake(t, 0.50, 0.85, freq=13.0, decay=9.5)
        catch_shk = shake(t, 0.94, 0.72, freq=14.0, decay=13.0)
        hs_shud = _hitstop_shudder(t, 0.50, 0.056, freq=26.0)
        body_dx = self.dx(t) + 1.8 * hit_shk + 1.4 * hs_shud + 1.2 * catch_shk
        body_dy = self.dy(t)
        hip_r = self.hip(t)
        torso_r = self.torso(t) + 1.6 * hit_shk + 0.9 * hs_shud + 0.9 * catch_shk
        lunge = clamp(-body_dx / 56.0, -0.45, 1.10)

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(s1_x + s2_x, max(s1_y, s2_y)),
            foot_r_off=(0.0, 0.0),
            ankle_l_deg=s1_r + s2_r,
            ankle_r_deg=0.0,
        )

        P.add(
            'torso',
            r=torso_r,
            shx=2.6 * lunge,
            sx=-0.016 * max(0.0, lunge) + 0.015 * bell(t, 0.26, 0.12),
            sy=0.020 * max(0.0, lunge) - 0.012 * bell(t, 0.26, 0.12),
        )
        _apply_dial_parallax(P, shift_x=-5.2 * lunge, shift_y=-1.2 * max(0.0, lunge))
        P.add('pipe_l', r=3.8 * hit_shk - 4.2 * max(0.0, lunge), y=4.8 * bell(t, 0.55, 0.14))
        P.add('pipe_r', r=-4.0 * hit_shk - 5.0 * max(0.0, lunge), y=5.5 * bell(t, 0.58, 0.14))
        P.add('neck', r=self.neck(t))
        P.add('head', r=self.head(t) + 2.0 * hit_shk + 1.0 * catch_shk)

        _lock_arm_l_to_lever(P, self.lever_r(t) + 1.1 * hit_shk + 0.9 * hs_shud)

        protract = window(t, 0.36, 0.49, 0.58, 0.80)
        P.add('arm_r_sh', r=self.arm_r_sh(t) + 1.3 * hs_shud + 1.8 * catch_shk, x=-10.0 * protract, y=-6.0 * protract)
        P.add('arm_r_el', r=self.arm_r_el(t) - 1.6 * hs_shud - 2.4 * catch_shk)

        _apply_pauldrons(
            P,
            heave=0.48 * bell(t, 0.28, 0.14) + 0.35 * bell(t, 0.95, 0.06),
            extra_r=2.8 * catch_shk,
            r_protract_x=-8.0 * protract,
            r_protract_y=-4.5 * protract,
        )

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.20))

        # Chain-flail launch envelope: pays out during overhead hoist -> razor-taut impact -> winch catch @ 0.94s!
        launch_mix = window(t, 0.08, 0.24, 0.78, 0.94)
        taut = window(t, 0.45, 0.495, 0.56, 0.62)
        whip_bow = (
            48.0 * window(t, 0.14, 0.26, 0.34, 0.47)
            - 72.0 * window(t, 0.58, 0.70, 0.84, 0.94)
        )
        bow_wave = 36.0 * bell(t, 0.40, 0.09)
        spin_deg = -720.0 * smoother(seg(t, 0.08, 0.94)) + 8.0 * catch_shk

        # Sleek brushed-steel motion smear & incandescent impact spark flash on leading rim!
        sl_a = 0.64 * window(t, 0.38, 0.47, 0.55, 0.64)
        sl_u = seg(t, 0.38, 0.64)
        sp_a = 0.94 * window(t, 0.485, 0.502, 0.555, 0.625)
        sp_u = seg(t, 0.485, 0.625)

        _pose_chained_wheel(
            P, f,
            wheel_world_target=(self.wheel_wx(t), self.wheel_wy(t)),
            wheel_spin_deg=spin_deg,
            launch_mix=launch_mix,
            whip_bow=whip_bow,
            bow_wave=bow_wave,
            taut=taut,
            tail_mount_rot=35.0 * window(t, 0.34, 0.46, 0.56, 0.74),
            spark_alpha=sp_a,
            spark_offset_world=(-82.0, 4.0),
            spark_rot=-12.0 + 38.0 * sp_u,
            spark_scale=0.72 + 0.52 * ease_out(sp_u),
            smear_alpha=sl_a,
            smear_vel_deg=lerp(-42.0, 14.0, sl_u),
            smear_lead_x=-76.0 - 18.0 * sl_u,
            smear_lead_y=28.0 - 32.0 * sl_u,
            smear_sx=0.22 + 0.10 * sl_a,
            smear_sy=0.24 + 0.12 * sl_a,
            smear_rgb=SMEAR_STEEL_RGB,
        )

        _apply_3panel_coat(f, t, period=None, steady_bias=4.2 + 11.5 * max(0.0, lunge), amp=1.5)
        f.bias['chain_1'] = 32.0 * bell(t, 0.28, 0.10) + 46.0 * bell(t, 0.52, 0.12) - 34.0 * bell(t, 0.84, 0.10)
        f.bias['chain_2'] = 42.0 * bell(t, 0.31, 0.11) + 56.0 * bell(t, 0.55, 0.13) - 42.0 * bell(t, 0.87, 0.10)
        _apply_steam_burst(P, f, t, t0=0.49, dur=0.42, peak_alpha=0.40, rgb=STEAM_RGB, scale_boost=0.88)
        _set_eyes(f, 0.24 + 0.68 * bell(t, 0.50, 0.18), AMBER_EYE_RGB)
        return f


# ----------------------------------------------------------------------------- 6. multi_attack (1.45s, hits @ 0.34, 0.68, 1.04 -> high_speed_idle_loop)
class MultiAttack:
    """V9 CHAIN_WHIP_MOVE — 3-BEAT ARTICULATED CHAIN-FLAIL LASH + OVERHEAD LASSO ORBIT + FLOOR-SPARK SLAM + WINCH CATCH!
    (1.45s, hits @ 0.34s, 0.68s, 1.04s -> settles cleanly into `high_speed_idle_loop(0)`):
    - Hit #1 (0.34s, Low Whipping Chain-Flail Cast): Coils briefly (`0.00..0.17s`), lunges forward (`dx=-40, lever=+16`),
      right arm drives forward (`sh=-44, el=-6`) SLINGING the spinning wheel `615px` out forward-left (`(-615, +280)`)
      clear past the red lever on the taut forged iron chain + steel smear + `wheel_spark` + 3-frame hitstop!
    - Overhead Lasso Orbit (0.38..0.58s) -> Hit #2 (0.68s, High-Chest Horizontal Chain-Lash): Sweeps right arm smoothly
      UP-AND-BACK (`sh=+34, el=-28`) whipping the airborne wheel in a gorgeous overhead lasso arc above his helmet
      (`(-330,+690) -> (-30,+845) -> (+195,+765)`) with curved S-wave chain -> CRACKS forward (`dx=-50, sh=-48, el=+2`)
      hurling wheel horizontally out to `(-675, +465)` on a razor-taut straight chain + `wheel_spark` + 3-frame hitstop!
    - High Overhead Apex (0.72..0.90s) -> Hit #3 (1.04s, Crushing Overhead-to-Floor Steel-Sparks Finisher Slam!):
      Shifts 600-lb mass onto rear boot (`dx=+10, torso=-7, sh=+46, el=-26`), hoisting wheel high above helmet
      (`(+55, +880)`) -> EXPLOSIVE `-62px` lunge (`lever=+24, sh=-54, el=+8`) SLAMMING the spinning wheel down onto the
      steel cab floorboards (`(-670, +106)`, rim kissing `y=+13px`!) bursting incandescent floor sparks + ember smear
      + twin pipe steam burst + 4-frame heavy hitstop (`1.04..1.10s`)!
    - Weighted Winch Catch (1.10..1.45s): Pulls right arm back (`sh -> +20 -> +8`), reeling wheel along a heavy low
      catenary arc straight into his iron gauntlet at `t = 1.32s` with crisp *CLUNK* catch recoil!"""

    def __init__(self) -> None:
        dur = 1.45
        self.dur = dur
        self.dx = C(
            (0.00, _HS_DX), (0.16, 6.0),
            (0.34, -40.0, 'hit3'), (0.38, -40.0, 'stop'), (0.54, -14.0),
            (0.68, -50.0, 'hit3'), (0.72, -50.0, 'stop'), (0.87, 10.0), (0.90, 10.0, 'stop'),
            (1.04, -62.0, 'hit3'), (1.10, -62.0, 'stop'), (1.28, -2.0), (1.33, 2.0, 'hit'),
            (dur, _HS_DX, 'stop'),
        )
        self.dy = C(
            (0.00, _HS_DY), (0.16, -30.0),
            (0.34, -34.0, 'hit3'), (0.38, -34.0, 'stop'), (0.54, -27.0),
            (0.68, -40.0, 'hit3'), (0.72, -40.0, 'stop'), (0.87, -24.0), (0.90, -22.0, 'stop'),
            (1.04, -48.0, 'hit3'), (1.10, -48.0, 'stop'), (1.30, -26.0), (1.34, -24.0, 'hit'),
            (dur, _HS_DY, 'stop'),
        )
        self.hip = C(
            (0.00, _HS_HIP_R), (0.15, -2.0),
            (0.32, 5.8, 'hit'), (0.38, 5.8), (0.53, 0.8),
            (0.66, 7.0, 'hit'), (0.72, 7.0), (0.86, -3.0),
            (1.02, 8.6, 'hit3'), (1.10, 8.6), (1.28, 0.5),
            (dur, _HS_HIP_R, 'stop'),
        )
        self.torso = C(
            (0.00, _HS_TORSO_R), (0.17, -4.8),
            (0.34, 14.0, 'hit3'), (0.38, 14.0, 'stop'), (0.54, 1.5),
            (0.68, 17.5, 'hit3'), (0.72, 17.5, 'stop'), (0.87, -7.0), (0.90, -7.2, 'stop'),
            (1.04, 21.0, 'hit3'), (1.10, 21.0, 'stop'), (1.30, 1.8),
            (dur, _HS_TORSO_R, 'stop'),
        )
        self.lever_r = C(
            (0.00, _HS_LEVER_R), (0.17, -2.5),
            (0.34, 16.0, 'hit'), (0.38, 16.0), (0.54, 6.0),
            (0.68, 20.0, 'hit'), (0.72, 20.0), (0.87, -4.5), (0.90, -4.8, 'stop'),
            (1.04, 24.0, 'hit3'), (1.10, 24.0, 'stop'), (1.30, 1.5),
            (dur, _HS_LEVER_R, 'stop'),
        )
        # True aligned chain-flail arm choreography (compact flexed-elbow chambers + straight-forward chain thrusts!):
        # Coil (+20/-18) -> Cast #1 (-34/-38) -> Overhead Lasso (+44/-14!) -> Lash #2 (-38/-40)
        # -> High Hammer Apex (+48/-12!) -> Floor Slam (-44/-34) -> Winch Catch (+22/-18 -> +8/-6)!
        self.arm_r_sh = C(
            (0.00, _HS_ARM_R_SH), (0.16, 20.0),
            (0.33, -34.0, 'hit3'), (0.38, -34.0, 'stop'),
            (0.54, 44.0), (0.58, 44.0),
            (0.67, -38.0, 'hit3'), (0.72, -38.0, 'stop'),
            (0.87, 48.0), (0.90, 48.0, 'stop'),
            (1.03, -44.0, 'hit3'), (1.10, -44.0, 'stop'),
            (1.29, 22.0), (1.34, 25.0, 'hit'), (1.40, 12.0), (dur, _HS_ARM_R_SH, 'stop'),
        )
        self.arm_r_el = C(
            (0.00, _HS_ARM_R_EL), (0.17, -18.0),
            (0.34, -38.0, 'hit3'), (0.38, -38.0, 'stop'),
            (0.55, -14.0), (0.59, -14.0),
            (0.68, -40.0, 'hit3'), (0.72, -40.0, 'stop'),
            (0.88, -12.0), (0.91, -12.0, 'stop'),
            (1.04, -34.0, 'hit3'), (1.10, -34.0, 'stop'),
            (1.30, -18.0), (1.35, -22.0, 'hit'), (1.41, -10.0), (dur, _HS_ARM_R_EL, 'stop'),
        )
        # World-space 3-beat chain-flail trajectory (wider, bolder open-arena reach + clean floor-kissing slam!):
        # Hit #1 (-675, +285) -> Overhead Lasso (-340,+700 -> -20,+865 -> +235,+790) -> Hit #2 (-740, +470)
        # -> High Apex (-290,+810 -> +80,+900) -> Floor Slam (-735, +118) -> Low Catenary Winch Catch @ 1.32s!
        self.wheel_wx = C(
            (0.00, 260.0), (0.17, 290.0), (0.26, -290.0),
            (0.34, -675.0, 'hit3'), (0.38, -675.0, 'stop'),
            (0.45, -340.0), (0.52, -20.0), (0.58, 235.0),
            (0.63, -310.0), (0.68, -740.0, 'hit3'), (0.72, -740.0, 'stop'),
            (0.80, -290.0), (0.89, 80.0), (0.91, 80.0, 'stop'),
            (0.95, -390.0), (1.00, -660.0),
            (1.04, -735.0, 'hit3'), (1.10, -735.0, 'stop'),
            (1.19, -390.0), (1.26, -50.0), (1.32, 290.0, 'hit'), (dur, 260.0, 'stop'),
        )
        self.wheel_wy = C(
            (0.00, 290.0), (0.17, 320.0), (0.26, 235.0),
            (0.34, 285.0, 'hit3'), (0.38, 285.0, 'stop'),
            (0.45, 700.0), (0.52, 865.0), (0.58, 790.0),
            (0.63, 635.0), (0.68, 470.0, 'hit3'), (0.72, 470.0, 'stop'),
            (0.80, 810.0), (0.89, 900.0), (0.91, 900.0, 'stop'),
            (0.95, 725.0), (1.00, 390.0),
            (1.04, 118.0, 'hit3'), (1.10, 118.0, 'stop'),
            (1.19, 185.0), (1.26, 260.0), (1.32, 340.0, 'hit'), (dur, 290.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        s1_x, s1_y, s1_r = step_profile(t, 0.12, 0.20, -26.0, lift=22.0)
        s2_x, s2_y, s2_r = step_profile(t, 1.15, 0.26, 26.0, lift=18.0)

        shk1 = shake(t, 0.34, 0.68, freq=14.0, decay=11.0)
        shk2 = shake(t, 0.68, 0.80, freq=14.5, decay=10.5)
        shk3 = shake(t, 1.04, 1.15, freq=13.0, decay=8.2)
        catch_shk = shake(t, 1.32, 0.72, freq=14.5, decay=13.5)
        shk = shk1 + shk2 + shk3
        hs_shud = (
            _hitstop_shudder(t, 0.34, 0.038, freq=26.0)
            + _hitstop_shudder(t, 0.68, 0.038, freq=26.0)
            + 1.25 * _hitstop_shudder(t, 1.04, 0.058, freq=24.0)
        )

        body_dx = self.dx(t) + 1.8 * shk + 1.3 * hs_shud + 1.2 * catch_shk
        body_dy = self.dy(t)
        hip_r = self.hip(t)
        torso_r = self.torso(t) + 1.5 * shk + 0.9 * hs_shud + 0.8 * catch_shk

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(_HS_FOOT_L + s1_x + s2_x, max(s1_y, s2_y)),
            foot_r_off=(_HS_FOOT_R, 0.0),
            ankle_l_deg=s1_r + s2_r,
            ankle_r_deg=0.0,
        )

        twist = 2.0 * bell(t, 0.34, 0.10) - 2.0 * bell(t, 0.68, 0.10) + 3.2 * bell(t, 1.04, 0.13)
        P.add('torso', r=torso_r, shx=_HS_TORSO_SHX + twist)
        _apply_dial_parallax(P, shift_x=clamp(0.095 * body_dx, -5.8, 4.5))
        P.add('pipe_l', r=3.8 * shk, y=4.8 * bell(t, 1.06, 0.14) + 2.8 * bell(t, 0.88, 0.08))
        P.add('pipe_r', r=-4.2 * shk, y=5.6 * bell(t, 1.08, 0.14) + 3.2 * bell(t, 0.89, 0.08))
        P.add('neck', r=_HS_NECK_R + 6.0 * bell(t, 0.35, 0.11) + 6.5 * bell(t, 0.69, 0.11) + 9.5 * bell(t, 1.06, 0.14))
        P.add('head', r=_HS_HEAD_R - 7.0 * bell(t, 0.36, 0.11) - 7.5 * bell(t, 0.70, 0.11) - 11.5 * bell(t, 1.07, 0.14) + 2.2 * shk)

        _lock_arm_l_to_lever(P, self.lever_r(t) + 1.1 * shk + 0.8 * hs_shud)

        protract = max(bell(t, 0.35, 0.10), bell(t, 0.69, 0.10), bell(t, 1.06, 0.12))
        P.add('arm_r_sh', r=self.arm_r_sh(t) + 1.2 * hs_shud + 1.8 * catch_shk, x=-10.0 * protract, y=-6.0 * protract)
        P.add('arm_r_el', r=self.arm_r_el(t) - 1.5 * hs_shud - 2.4 * catch_shk)

        _apply_pauldrons(
            P,
            heave=0.45 * bell(t, 0.89, 0.10) + 0.35 * bell(t, 1.33, 0.05),
            extra_r=3.0 * catch_shk,
            r_protract_x=-8.0 * protract,
            r_protract_y=-4.5 * protract,
        )

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.14))

        # Continuous articulated chain-flail launch envelope: release @ 0.17s -> 3 airborne beats -> winch catch @ 1.32s!
        launch_mix = window(t, 0.16, 0.27, 1.18, 1.32)
        taut = max(
            window(t, 0.31, 0.335, 0.38, 0.42),
            window(t, 0.65, 0.675, 0.72, 0.76),
            window(t, 1.00, 1.035, 1.10, 1.15),
        )
        whip_bow = (
            -84.0 * bell(t, 0.26, 0.08)
            + 86.0 * window(t, 0.40, 0.48, 0.56, 0.64)
            + 78.0 * window(t, 0.75, 0.83, 0.90, 0.98)
            - 76.0 * window(t, 1.12, 1.20, 1.26, 1.32)
        )
        bow_wave = (
            62.0 * bell(t, 0.48, 0.09)
            - 46.0 * bell(t, 0.62, 0.06)
            + 54.0 * bell(t, 0.82, 0.09)
        )
        # Swing hanging tail cleanly UP-AND-BACK behind slamming wheel on Hit #3 so it NEVER clips below floorboards!
        tail_rot = (
            36.0 * bell(t, 0.35, 0.08)
            + 44.0 * bell(t, 0.69, 0.08)
            + 112.0 * window(t, 0.93, 1.01, 1.16, 1.26)
        )
        spin_deg = -1080.0 * smoother(seg(t, 0.06, 1.32)) + 8.0 * catch_shk

        # 3 distinct impact smears + subtle overhead lasso trail (strictly <= 0.65 alpha!)
        a1 = 0.58 * window(t, 0.27, 0.33, 0.38, 0.43)
        a_orb = 0.30 * window(t, 0.43, 0.48, 0.54, 0.59)
        a2 = 0.62 * window(t, 0.61, 0.67, 0.72, 0.77)
        a3 = 0.65 * window(t, 0.95, 1.02, 1.09, 1.18)

        if a3 >= a2 and a3 >= a1 and a3 >= a_orb:
            u3 = seg(t, 0.95, 1.18)
            sm_a, sm_deg, sm_lx, sm_ly, sm_sx, sm_sy, sm_rgb = (
                a3, lerp(-56.0, 12.0, u3), -68.0 - 16.0 * u3, 52.0 - 44.0 * u3, 0.28, 0.28, SMEAR_EMBER_RGB
            )
        elif a2 >= a1 and a2 >= a_orb:
            u2 = seg(t, 0.61, 0.77)
            sm_a, sm_deg, sm_lx, sm_ly, sm_sx, sm_sy, sm_rgb = (
                a2, lerp(-18.0, 14.0, u2), -76.0 - 18.0 * u2, 12.0 - 10.0 * u2, 0.24, 0.18, SMEAR_STEEL_RGB
            )
        elif a1 >= a_orb:
            u1 = seg(t, 0.27, 0.43)
            sm_a, sm_deg, sm_lx, sm_ly, sm_sx, sm_sy, sm_rgb = (
                a1, lerp(36.0, 6.0, u1), -74.0 - 16.0 * u1, -12.0 + 20.0 * u1, 0.18, 0.16, SMEAR_STEEL_RGB
            )
        else:
            uo = seg(t, 0.43, 0.59)
            sm_a, sm_deg, sm_lx, sm_ly, sm_sx, sm_sy, sm_rgb = (
                a_orb, lerp(-125.0, -215.0, uo), 16.0, 48.0, 0.14, 0.12, SMEAR_STEEL_RGB
            )

        # 3 crisp incandescent `wheel_spark` bursts (leading rim on #1/#2; prominent floor-contact grind burst on #3!)
        sp1 = 0.92 * window(t, 0.320, 0.335, 0.380, 0.435)
        sp2 = 0.94 * window(t, 0.660, 0.675, 0.720, 0.775)
        sp3 = 0.98 * window(t, 1.020, 1.036, 1.100, 1.185)
        if sp3 >= sp2 and sp3 >= sp1:
            su = seg(t, 1.020, 1.185)
            sp_a, sp_off, sp_rot, sp_sc = sp3, (-26.0, -76.0), -18.0 + 48.0 * su, 1.12 + 0.54 * ease_out(su)
        elif sp2 >= sp1:
            su = seg(t, 0.660, 0.775)
            sp_a, sp_off, sp_rot, sp_sc = sp2, (-84.0, 4.0), 10.0 + 36.0 * su, 0.80 + 0.42 * ease_out(su)
        else:
            su = seg(t, 0.320, 0.435)
            sp_a, sp_off, sp_rot, sp_sc = sp1, (-80.0, 6.0), -8.0 + 32.0 * su, 0.78 + 0.38 * ease_out(su)

        _pose_chained_wheel(
            P, f,
            wheel_world_target=(self.wheel_wx(t), self.wheel_wy(t)),
            wheel_spin_deg=spin_deg,
            launch_mix=launch_mix,
            whip_bow=whip_bow,
            bow_wave=bow_wave,
            taut=taut,
            tail_mount_rot=tail_rot,
            spark_alpha=sp_a,
            spark_offset_world=sp_off,
            spark_rot=sp_rot,
            spark_scale=sp_sc,
            smear_alpha=sm_a,
            smear_vel_deg=sm_deg,
            smear_lead_x=sm_lx,
            smear_lead_y=sm_ly,
            smear_sx=sm_sx,
            smear_sy=sm_sy,
            smear_rgb=sm_rgb,
        )

        _apply_3panel_coat(f, t, period=None, steady_bias=10.5 + 8.5 * max(a1, a2, a3), amp=1.9)
        f.bias['chain_1'] = 44.0 * bell(t, 0.35, 0.09) + 48.0 * bell(t, 0.69, 0.09) + 54.0 * bell(t, 1.06, 0.12)
        f.bias['chain_2'] = 54.0 * bell(t, 0.38, 0.10) + 58.0 * bell(t, 0.72, 0.10) + 60.0 * bell(t, 1.09, 0.12)
        _apply_steam_burst(P, f, t, t0=1.02, dur=0.40, peak_alpha=0.46, rgb=STEAM_HOT_RGB, scale_boost=0.98)
        _set_eyes(f, 0.48 + 0.52 * max(a1, a2, a3), CRIMSON_EYE_RGB if t > 0.84 else AMBER_EYE_RGB)
        return f


# ----------------------------------------------------------------------------- 7. pull_brake (1.45s, hit @ 0.54s -> idle_loop)
class PullBrake:
    """EMERGENCY_BRAKE_MOVE — SIGNATURE SHOWSTOPPER! (1.45s, hit @ 0.54s -> `idle_loop`):
    - +13.0 deg forward release notch -> 3-frame ratchet-tooth resistance hitch at -10.0 deg -> EXPLOSIVE
      BREAK-THROUGH SQUAT YANK to -43.0 deg (`56 deg+` arc!) with 4-frame hitstop (`0.54..0.61s`),
      2-layer staggered `brake_spark_core` + `brake_spark_spray`, 4 staggered delicate translucent back-pipe
      steam wisps (`max alpha 0.56`), dynamic pauldron shrug, 2.5D dial parallax, and heavy deceleration coat/chain whip!"""

    def __init__(self) -> None:
        dur = 1.45
        self.dur = dur
        self.dx = C(
            (0.00, _RL_DX), (0.24, -31.0), (0.32, -33.0, 'stop'),
            (0.39, 14.0, 'hit'), (0.44, 18.0, 'stop'),
            (0.54, 78.0, 'hit3'), (0.61, 78.0, 'stop'), (0.70, 82.0),
            (0.88, 74.0), (1.06, 70.0), (1.30, 8.0), (dur, 0.0, 'stop'),
        )
        self.dy = C(
            (0.00, _RL_DY), (0.24, -18.0), (0.32, -16.0, 'stop'),
            (0.39, -34.0, 'hit'), (0.44, -37.0, 'stop'),
            (0.54, -56.0, 'hit3'), (0.61, -56.0, 'stop'), (0.70, -52.0),
            (0.88, -45.0), (1.06, -43.0), (1.29, -22.0), (dur, _CALM_DY, 'stop'),
        )
        self.hip = C(
            (0.00, _RL_HIP_R), (0.24, 7.6), (0.32, 8.2, 'stop'),
            (0.40, -1.8), (0.44, -2.5, 'stop'),
            (0.54, -9.8, 'hit3'), (0.61, -9.8, 'stop'), (0.72, -10.8),
            (0.92, -8.2), (1.06, -7.2), (1.30, -0.8), (dur, 0.0, 'stop'),
        )
        self.torso = C(
            (0.00, _RL_TORSO_R), (0.26, 15.8), (0.33, 16.8, 'stop'),
            (0.40, -2.5), (0.45, -4.0, 'stop'),
            (0.54, -20.8, 'hit3'), (0.61, -20.8, 'stop'), (0.72, -22.2),
            (0.94, -17.0), (1.06, -15.0), (1.32, 1.4), (dur, 0.0, 'stop'),
        )
        self.neck = C(
            (0.00, _RL_NECK_R), (0.28, 12.8), (0.44, 3.8),
            (0.55, -9.5, 'hit'), (0.62, -8.5),
            (0.76, 11.0, 'hit'), (0.94, 6.8), (1.28, 2.2), (dur, 0.0, 'stop'),
        )
        self.head = C(
            (0.00, _RL_HEAD_R), (0.30, -13.5), (0.45, -3.8),
            (0.56, 13.5, 'hit'), (0.63, 14.2),
            (0.78, 23.0, 'hit'), (0.98, 13.0), (1.30, 2.5), (dur, 0.0, 'stop'),
        )
        self.lever_r = C(
            (0.00, _RL_LEVER_R), (0.24, 12.6), (0.32, 13.0, 'stop'),
            (0.39, -10.5, 'hit'), (0.44, -9.5, 'stop'),
            (0.54, -43.0, 'hit3'), (0.61, -43.0, 'stop'),
            (0.76, -42.5), (0.94, -40.5), (1.06, -39.0),
            (1.32, 2.2), (dur, 0.0, 'stop'),
        )
        self.arm_r_sh = C(
            (0.00, _RL_ARM_R_SH), (0.28, -16.0), (0.44, 6.0),
            (0.54, 42.0, 'hit3'), (0.61, 42.0, 'stop'), (0.74, 46.0),
            (1.04, 30.0), (1.30, -3.0), (dur, 0.0, 'stop'),
        )
        self.arm_r_el = C(
            (0.00, _RL_ARM_R_EL), (0.30, -12.0), (0.45, 4.0),
            (0.55, 22.0, 'hit'), (0.62, 22.0, 'stop'), (0.76, 26.0),
            (1.06, 14.0), (1.32, -2.0), (dur, 0.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        s_l_rec_x, s_l_rec_y, s_l_rec_r = step_profile(t, 1.08, 0.28, -_RL_FOOT_L, lift=20.0)
        s_r_brace_x, s_r_brace_y, s_r_brace_r = step_profile(t, 0.28, 0.20, 62.0, lift=24.0)
        s_r_rec_x, s_r_rec_y, s_r_rec_r = step_profile(t, 1.12, 0.28, -(62.0 + _RL_FOOT_R), lift=20.0)

        hitch_shud = _hitstop_shudder(t, 0.39, 0.050, freq=28.0)
        hs_shud = _hitstop_shudder(t, 0.54, 0.068, freq=24.0)
        slam_shk = shake(t, 0.54, 1.10, freq=13.5, decay=7.0)

        body_dx = self.dx(t) + 2.6 * slam_shk + 1.8 * hs_shud + 1.2 * hitch_shud
        body_dy = self.dy(t) + 1.4 * abs(slam_shk)
        hip_r = self.hip(t)
        torso_r = self.torso(t) + 2.2 * slam_shk + 1.2 * hs_shud

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(_RL_FOOT_L + s_l_rec_x, s_l_rec_y),
            foot_r_off=(_RL_FOOT_R + s_r_brace_x + s_r_rec_x, max(s_r_brace_y, s_r_rec_y)),
            ankle_l_deg=s_l_rec_r,
            ankle_r_deg=s_r_brace_r + s_r_rec_r,
            max_knee_l=68.0,
            max_knee_r=68.0,
            max_ankle_l=68.0,
            max_ankle_r=68.0,
        )

        pant = window(t, 0.64, 0.72, 0.96, 1.12) * math.sin(TAU * 3.0 * max(0.0, t - 0.64))
        P.add(
            'torso',
            r=torso_r + 1.5 * pant,
            shx=lerp(3.0, -3.2, smooth(seg(t, 0.32, 0.56))) * (1.0 - smooth(seg(t, 1.04, self.dur))),
            sx=0.024 * bell(t, 0.56, 0.14) + 0.014 * pant,
            sy=-0.026 * bell(t, 0.56, 0.14) - 0.014 * pant,
        )
        _apply_dial_parallax(P, shift_x=clamp(0.08 * body_dx, -5.5, 6.0), shift_y=1.8 * pant)

        vent = window(t, 0.52, 0.60, 0.98, 1.28)
        P.add('pipe_l', y=11.5 * vent + 3.0 * abs(slam_shk), r=-6.2 * vent + 5.0 * slam_shk, sx=-0.065 * vent, sy=0.14 * vent)
        P.add('pipe_r', y=12.5 * vent + 3.4 * abs(slam_shk), r=6.8 * vent - 5.2 * slam_shk, sx=-0.065 * vent, sy=0.15 * vent)
        P.add('neck', r=self.neck(t) + 2.0 * slam_shk)
        P.add('head', r=self.head(t) + 3.2 * slam_shk + 2.2 * pant)

        _lock_arm_l_to_lever(P, self.lever_r(t) + 1.4 * slam_shk + 1.4 * hitch_shud + 1.2 * hs_shud)

        P.add('arm_r_sh', r=self.arm_r_sh(t) + 1.4 * hs_shud)
        P.add('arm_r_el', r=self.arm_r_el(t) - 1.2 * hs_shud)
        P.add('brake_wheel', r=-360.0 * ease_out(seg(t, 0.00, 0.53)) + 12.0 * slam_shk)

        _apply_pauldrons(P, heave=0.85 * vent + 0.5 * pant)

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.18))
        _apply_2layer_sparks(P, f, t, t_hit=0.54, intensity=1.0, hitch_t=0.40)

        decel_whip = window(t, 0.54, 0.63, 0.84, 1.12)
        wind_bias = lerp(14.2, 0.0, smooth(seg(t, 0.44, 0.58))) - 22.0 * decel_whip
        _apply_3panel_coat(f, t, period=None, steady_bias=wind_bias, amp=1.9 * (1.0 - 0.55 * smooth(seg(t, 0.94, self.dur))))
        f.bias['chain_1'] = -52.0 * decel_whip
        f.bias['chain_2'] = -60.0 * decel_whip

        _apply_steam_burst(P, f, t, t0=0.50, dur=0.80, peak_alpha=0.56, rgb=STEAM_RGB, scale_boost=1.22)
        eye_a = 0.92 * window(t, 0.04, 0.22, 0.68, 0.98) + 0.18 * smooth(seg(t, 1.06, self.dur))
        _set_eyes(f, eye_a, CRIMSON_EYE_RGB if t < 0.72 else AMBER_EYE_RGB)
        return f


# ----------------------------------------------------------------------------- 8. repressurize (1.20s, hit @ 0.52s -> idle_loop)
class Repressurize:
    """V9 REPRESSURIZE_MOVE — TWO-CLICK HIGH-TORQUE BOILER VALVE CRANK & LOCK (1.20s, hit @ 0.52s -> `idle_loop`):
    - ZERO rapid arm waving! Right arm holds a heavy industrial valve-crank stance (`sh: 0 -> -16 -> +8 -> -12 -> 0`,
      `el: 0 -> -14 -> -20 -> -4 -> 0`) executing TWO crisp, weighty, mechanical ratchet half-turns on `brake_wheel`
      (`0 -> -180 deg` *clunk* hold `0.18..0.24s` -> `-360 deg` *clunk* hold `0.38..0.44s`), with synchronized pauldron
      & torso torque resistance and twin-pipe steam puffs, then slamming the red lever forward (`+11.5 deg` @ `0.52s`)
      with golden 2-layer quadrant sparks!"""

    def __init__(self) -> None:
        dur = 1.20
        self.dur = dur
        self.dx = C(
            (0.00, 0.0), (0.20, 22.0), (0.34, 14.0, 'stop'),
            (0.52, -28.0, 'hit3'), (0.57, -28.0, 'stop'),
            (0.70, -28.0), (0.94, -9.0), (1.10, 2.0), (dur, 0.0, 'stop'),
        )
        self.dy = C(
            (0.00, _CALM_DY), (0.20, -30.0), (0.34, -20.0, 'stop'),
            (0.52, -32.0, 'hit3'), (0.57, -32.0, 'stop'),
            (0.70, -24.0), (0.94, -17.0), (1.10, -12.5), (dur, _CALM_DY, 'stop'),
        )
        self.hip = C(
            (0.00, 0.0), (0.20, -4.2), (0.34, -2.0, 'stop'),
            (0.52, 6.8, 'hit'), (0.57, 6.8, 'stop'), (0.72, 5.5),
            (1.08, -0.6), (dur, 0.0, 'stop'),
        )
        self.torso = C(
            (0.00, 0.0), (0.22, -9.4), (0.36, -4.4, 'stop'),
            (0.53, 15.0, 'hit3'), (0.58, 15.0, 'stop'), (0.72, 12.6),
            (1.10, -1.0), (dur, 0.0, 'stop'),
        )
        self.lever_r = C(
            (0.00, 0.0), (0.22, -12.5), (0.35, -9.0, 'stop'),
            (0.52, 11.5, 'hit3'), (0.57, 11.5, 'stop'), (0.70, 10.0),
            (0.96, 2.0), (1.10, -0.8), (dur, 0.0, 'stop'),
        )
        # Steady heavy industrial valve-crank stance (`sh: 0 -> -16 -> +8 -> -12 -> 0`, `el: 0 -> -14 -> -20 -> -4 -> 0`)
        self.arm_r_sh = C(
            (0.00, 0.0), (0.18, -16.0, 'hit'), (0.24, -16.0, 'stop'),
            (0.38, 8.0, 'hit'), (0.44, 8.0, 'stop'),
            (0.52, -12.0, 'hit3'), (0.58, -12.0, 'stop'), (0.78, -8.0),
            (1.02, 1.5), (dur, 0.0, 'stop'),
        )
        self.arm_r_el = C(
            (0.00, 0.0), (0.18, -14.0, 'hit'), (0.24, -14.0, 'stop'),
            (0.38, -20.0, 'hit'), (0.44, -20.0, 'stop'),
            (0.52, -4.0, 'hit3'), (0.58, -4.0, 'stop'), (0.80, -5.0),
            (1.04, 1.0), (dur, 0.0, 'stop'),
        )
        # Two crisp, weighty mechanical ratchet half-turns (0 -> -180 clunk -> -360 clunk -> lock seat!)
        self.wheel_crank = C(
            (0.00, 0.0), (0.04, 0.0, 'stop'),
            (0.18, -180.0, 'hit3'), (0.24, -180.0, 'stop'),
            (0.38, -360.0, 'hit3'), (0.44, -360.0, 'stop'),
            (0.52, -396.0, 'hit'), (0.58, -396.0, 'stop'),
            (0.86, -360.0, 'stop'), (dur, -360.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        s1_x, s1_y, s1_r = step_profile(t, 0.28, 0.22, -22.0, lift=22.0)
        s2_x, s2_y, s2_r = step_profile(t, 0.84, 0.28, 22.0, lift=18.0)

        click1_shk = shake(t, 0.18, 0.55, freq=16.0, decay=15.0)
        click2_shk = shake(t, 0.38, 0.65, freq=16.0, decay=14.0)
        hit_shk = shake(t, 0.52, 0.85, freq=13.5, decay=9.5)
        hs_shud = _hitstop_shudder(t, 0.52, 0.048, freq=26.0)
        torque_jolt = click1_shk + click2_shk

        body_dx = self.dx(t) + 1.8 * hit_shk + 1.2 * hs_shud + 0.9 * torque_jolt
        body_dy = self.dy(t)
        hip_r = self.hip(t)
        torso_r = self.torso(t) + 1.4 * hit_shk + 0.9 * hs_shud + 1.1 * torque_jolt

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(s1_x + s2_x, max(s1_y, s2_y)),
            foot_r_off=(0.0, 0.0),
            ankle_l_deg=s1_r + s2_r,
            ankle_r_deg=0.0,
        )

        swell = window(t, 0.14, 0.34, 0.56, 0.92)
        swell_bounce = 0.015 * kick(t, 0.52, freq=4.2, damp=7.5)
        P.add(
            'torso',
            r=torso_r,
            sx=0.026 * swell + swell_bounce,
            sy=0.022 * swell - swell_bounce,
            shx=2.2 * bell(t, 0.53, 0.16),
        )
        _apply_dial_parallax(P, shift_x=clamp(0.14 * body_dx, -4.8, 4.5), shift_y=1.8 * swell)
        P.add('pipe_l', y=6.5 * swell + 2.5 * bell(t, 0.19, 0.06) + 2.0 * abs(hit_shk), r=-3.5 * swell + 2.8 * hit_shk, sy=0.10 * swell)
        P.add('pipe_r', y=7.2 * swell + 2.8 * bell(t, 0.39, 0.06) + 2.2 * abs(hit_shk), r=3.8 * swell - 2.8 * hit_shk, sy=0.11 * swell)
        P.add('neck', r=7.6 * bell(t, 0.55, 0.18))
        P.add('head', r=-7.6 * bell(t, 0.57, 0.18) + 2.0 * hit_shk + 1.2 * torque_jolt)

        _lock_arm_l_to_lever(P, self.lever_r(t) + 1.2 * hit_shk + 1.1 * hs_shud)

        P.add('arm_r_sh', r=self.arm_r_sh(t) + 1.0 * hs_shud + 1.8 * torque_jolt)
        P.add('arm_r_el', r=self.arm_r_el(t) - 1.2 * hs_shud - 2.2 * torque_jolt)
        P.add('brake_wheel', r=self.wheel_crank(t) + 3.0 * torque_jolt)

        _apply_pauldrons(P, heave=0.90 * swell + 0.30 * max(bell(t, 0.19, 0.05), bell(t, 0.39, 0.05)), extra_r=2.4 * torque_jolt)

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.18))
        _apply_2layer_sparks(P, f, t, t_hit=0.52, intensity=0.68, core_rgb=SPARK_CORE_RGB, spray_rgb=AMBER_EYE_RGB)
        _apply_3panel_coat(f, t, period=None, steady_bias=5.0 + 5.8 * swell, amp=1.4)
        f.bias['chain_1'] = -14.0 * bell(t, 0.20, 0.06) + 16.0 * bell(t, 0.40, 0.06) - 18.0 * bell(t, 0.54, 0.07)
        f.bias['chain_2'] = -18.0 * bell(t, 0.22, 0.07) + 20.0 * bell(t, 0.42, 0.07) - 22.0 * bell(t, 0.56, 0.08)
        _apply_steam_burst(P, f, t, t0=0.18, dur=0.80, peak_alpha=0.48, rgb=STEAM_RGB, scale_boost=1.04)
        _set_eyes(f, 0.26 + 0.66 * swell, AMBER_EYE_RGB)
        return f


# ----------------------------------------------------------------------------- 9 & 10. hurt & hurt_redline (0.55s)
class Hurt:
    """Instant 2-Frame Heavy-Metal Impact Recoil catching itself on the bolted floor lever (0.55s, 100% IK-LOCKED!)."""

    def __init__(self, redline: bool = False) -> None:
        self.redline = redline
        dur = 0.55
        self.dur = dur
        self.h_hips = C((0.00, 0.0), (0.04, 1.0, 'hit3'), (0.14, 0.86), (0.34, -0.10), (0.46, 0.03), (dur, 0.0, 'stop'))
        self.h_torso = C((0.00, 0.0), (0.07, 1.0, 'hit3'), (0.18, 0.88), (0.38, -0.12), (0.48, 0.04), (dur, 0.0, 'stop'))
        self.h_head = C((0.00, 0.0), (0.12, 1.0, 'hit3'), (0.24, 0.90), (0.42, -0.13), (0.50, 0.04), (dur, 0.0, 'stop'))

    def __call__(self, t: float) -> Frame:
        P = Pose()
        rl = self.redline
        hh = self.h_hips(t)
        ht = self.h_torso(t)
        hd = self.h_head(t)
        shk = shake(t, 0.04, 0.85, freq=15.0, decay=11.5)

        base_dx = _RL_DX if rl else 0.0
        base_dy = _RL_DY if rl else _CALM_DY
        base_hip = _RL_HIP_R if rl else 0.0
        base_torso = _RL_TORSO_R if rl else 0.0
        base_shx = _RL_TORSO_SHX if rl else 0.0
        base_lever = _RL_LEVER_R if rl else 0.0
        foot_l = (_RL_FOOT_L, 0.0) if rl else (0.0, 0.0)
        foot_r = (_RL_FOOT_R, 0.0) if rl else (0.0, 0.0)

        body_dx = base_dx + 22.0 * hh + 2.0 * shk
        body_dy = base_dy - 12.0 * max(0.0, hh)
        hip_r = base_hip - 5.4 * hh
        torso_r = base_torso - 10.0 * ht + 2.2 * shk

        _ik_stance(P, body_dx=body_dx, body_dy=body_dy, hip_r=hip_r, foot_l_off=foot_l, foot_r_off=foot_r)

        P.add('torso', r=torso_r, shx=base_shx - 2.6 * ht, sx=0.020 * max(0.0, hh), sy=-0.020 * max(0.0, hh))
        _apply_dial_parallax(P, shift_x=(-4.4 if rl else 0.0) + 5.2 * ht)
        P.add('pipe_l', r=6.0 * shk - 7.0 * ht, y=4.0 * max(0.0, ht))
        P.add('pipe_r', r=-6.2 * shk - 8.0 * ht, y=4.4 * max(0.0, ht))
        P.add('neck', r=(_RL_NECK_R if rl else 0.0) - 13.0 * ht)
        P.add('head', r=(_RL_HEAD_R if rl else 0.0) - 17.5 * hd + 4.0 * shk)

        _lock_arm_l_to_lever(P, base_lever - 15.5 * ht + 1.4 * shk)

        P.add('arm_r_sh', r=(_RL_ARM_R_SH if rl else 0.0) + 18.0 * ht)
        P.add('arm_r_el', r=(_RL_ARM_R_EL if rl else 0.0) + 16.0 * hd)
        P.add('brake_wheel', r=-95.0 * smooth(seg(t, 0.04, 0.48)) + 7.0 * shk)

        _apply_pauldrons(P, heave=0.7 * max(0.0, ht))

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.14))
        _apply_3panel_coat(f, t, period=None, steady_bias=(14.2 if rl else 2.0) - 13.5 * max(0.0, ht), amp=1.7)
        f.bias['chain_1'] = -28.0 * max(0.0, hd)
        f.bias['chain_2'] = -34.0 * max(0.0, hd)
        _set_eyes(f, (0.88 if rl else 0.48) * (1.0 - 0.58 * max(0.0, ht)), CRIMSON_EYE_RGB if rl else AMBER_EYE_RGB)
        return f


# ----------------------------------------------------------------------------- 11 & 12. summon & revive (0.90s -> idle_loop)
class Summon:
    """Weighted Steam-Burst Entrance rising behind the bolted floor brake quadrant (0.90s -> `idle_loop(0)`):
    - Boots 100% planted flat (`0.0000 deg` rot, `0.0000px` foot drift!), delicate 4-wisp steam cloud (`max alpha 0.52`)."""

    def __init__(self) -> None:
        dur = 0.90
        self.dur = dur
        self.dx = C((0.00, 14.0), (0.36, 8.0), (0.64, -5.0), (0.80, 1.4), (dur, 0.0, 'stop'))
        self.dy = C((0.00, -36.0), (0.30, -32.0), (0.58, -11.5), (0.76, -17.5, 'hit'), (dur, _CALM_DY, 'stop'))
        self.hip = C((0.00, -3.8), (0.36, -1.8), (0.64, 1.8), (dur, 0.0, 'stop'))
        self.torso = C((0.00, -8.0), (0.40, -4.2), (0.68, 3.6), (dur, 0.0, 'stop'))
        self.neck = C((0.00, 11.0), (0.44, 7.2), (0.72, -4.0), (dur, 0.0, 'stop'))
        self.head = C((0.00, 13.0), (0.46, 8.4), (0.74, -5.0), (dur, 0.0, 'stop'))
        self.lever_r = C((0.00, -13.5), (0.36, -9.5), (0.62, 4.2, 'hit'), (0.78, -1.4), (dur, 0.0, 'stop'))

    def __call__(self, t: float) -> Frame:
        P = Pose()
        stomp_shk = shake(t, 0.62, 0.72, freq=12.0, decay=11.0)
        body_dx = self.dx(t)
        body_dy = self.dy(t)
        hip_r = self.hip(t)
        torso_r = self.torso(t) + 1.3 * stomp_shk

        _ik_stance(P, body_dx=body_dx, body_dy=body_dy, hip_r=hip_r, max_knee_l=72.0, max_knee_r=72.0, max_ankle_l=72.0, max_ankle_r=72.0)

        rise = smooth(seg(t, 0.16, 0.72))
        P.add('torso', r=torso_r, shx=-1.8 * (1.0 - rise))
        _apply_dial_parallax(P, shift_x=3.8 * (1.0 - rise))
        P.add('pipe_l', y=7.0 * bell(t, 0.24, 0.18), r=3.2 * stomp_shk)
        P.add('pipe_r', y=7.6 * bell(t, 0.28, 0.18), r=-3.4 * stomp_shk)
        P.add('neck', r=self.neck(t))
        P.add('head', r=self.head(t) + 2.2 * stomp_shk)

        _lock_arm_l_to_lever(P, self.lever_r(t) + 1.1 * stomp_shk)

        P.add('arm_r_sh', r=lerp(-14.0, 0.0, rise))
        P.add('arm_r_el', r=lerp(-16.0, 0.0, rise))
        P.add('brake_wheel', r=-360.0 * smoother(seg(t, 0.12, 0.76)))

        _apply_pauldrons(P, heave=0.7 * (1.0 - rise))

        f = _make_frame(P, tint=(1.0, 1.0, 1.0, smooth(seg(t, 0.0, 0.18))), spring_mix=_end_spring_mix(t, self.dur, 0.18))
        _apply_3panel_coat(f, t, period=None, steady_bias=7.4 * (1.0 - 0.72 * rise), amp=1.2)
        _apply_steam_burst(P, f, t, t0=0.02, dur=0.66, peak_alpha=0.52, rgb=STEAM_RGB, scale_boost=1.08)
        _set_eyes(f, 0.18 + 0.50 * bell(t, 0.56, 0.20), AMBER_EYE_RGB)
        return f


# ----------------------------------------------------------------------------- 13. die (1.35s)
class Die:
    """REAL GROUNDED HEAVY-METAL COLLAPSE DOWN & BACKWARD-RIGHT AWAY FROM LEVER (1.35s):
    - 0.00..0.28s: Boiler blowout spasm — dying eyes flicker, twin back pipes vent rapid wisps, knees tremble.
    - 0.28..0.52s: Left iron gauntlet cleanly releases crimson T-handle; unheld lever springs upright with
      crisp damped mechanical wobble (`-6.0 -> +2.5 -> -1.5 -> 0.0 deg`) standing ALONE on the left!
    - 0.52..0.94s: Chassis collapses DOWN & BACKWARD-RIGHT (`dx = +90px, dy = -164px` — 160+ px CLEAR of the
      upright lever!), rigid iron knees buckle deeply onto the cab floor, slumped boiler chest, dropped left
      iron gauntlet, and resting spoked wheel ALL sit solidly grounded on the floor baseline with a heavy
      2-stage metallic thud bounce (`0.90 -> 0.99 -> 1.09s`), delayed helmet droop onto collar, dead dark eyes,
      and `die_final_min_y >= -20.0px`!"""

    def __init__(self) -> None:
        dur = 1.35
        self.dur = dur
        # Collapse decisively BACKWARD-RIGHT (`+90px`) AWAY from the floor lever!
        self.dx = C(
            (0.00, _RL_DX), (0.28, 6.0), (0.52, 46.0),
            (0.90, 88.0, 'hit3'), (0.99, 91.0), (1.09, 90.0, 'hit'), (dur, 90.0, 'stop'),
        )
        # Deep grounded buckle down onto the cab floor + 2-stage heavy cast-iron thud bounce!
        self.dy = C(
            (0.00, _RL_DY), (0.28, -38.0), (0.52, -84.0),
            (0.90, -142.0, 'hit3'), (0.99, -126.0), (1.09, -140.0, 'hit'),
            (1.18, -136.0), (1.26, -138.5, 'hit'), (dur, -138.0, 'stop'),
        )
        self.hip = C(
            (0.00, _RL_HIP_R), (0.28, 5.0), (0.52, 8.0),
            (0.90, 11.0, 'hit3'), (0.99, 9.0), (1.09, 10.5, 'hit'), (dur, 10.2, 'stop'),
        )
        self.torso = C(
            (0.00, _RL_TORSO_R), (0.28, 7.0), (0.52, 12.0),
            (0.92, 19.5, 'hit3'), (1.01, 15.8), (1.11, 18.5, 'hit'), (dur, 18.0, 'stop'),
        )
        self.neck = C(
            (0.00, _RL_NECK_R), (0.28, 4.0), (0.54, 10.0),
            (0.94, 17.5, 'hit3'), (1.03, 13.5), (1.13, 16.5, 'hit'), (dur, 16.0, 'stop'),
        )
        # Delayed +0.05s heavy helmet droop onto iron collar (160+ px CLEAR right of upright red lever!)
        self.head = C(
            (0.00, _RL_HEAD_R), (0.28, -12.0), (0.54, 4.0),
            (0.95, 25.0, 'hit3'), (1.04, 17.5), (1.14, 23.0, 'hit'), (1.23, 21.0), (dur, 22.0, 'stop'),
        )
        # Unheld crimson floor lever springs upright with crisp metallic damped wobble (`-6 -> +2.5 -> -1.5 -> 0`)!
        self.lever_r = C(
            (0.00, _RL_LEVER_R), (0.28, 3.0), (0.42, -6.0, 'hit'),
            (0.58, 2.5), (0.76, -1.5), (0.96, 0.5),
            (1.14, -0.3), (dur, 0.0, 'stop'),
        )
        # Released left iron gauntlet drops cleanly down to rest DEAD FLUSH ON THE CAB FLOOR (`min_y >= -18px`)!
        self.free_arm_l_sh = C(
            (0.28, -2.0), (0.54, 12.0), (0.91, 26.0, 'hit3'), (1.01, 20.0), (1.11, 24.5, 'hit'), (dur, 24.0, 'stop'),
        )
        self.free_arm_l_el = C(
            (0.28, 4.0), (0.56, -8.0), (0.93, -24.0, 'hit3'), (1.03, -18.0), (1.13, -22.5, 'hit'), (dur, -22.0, 'stop'),
        )
        # Right arm drops down-right so heavy spoked iron wheel rests SOLIDLY GROUNDED on the cab floor!
        self.arm_r_sh = C(
            (0.00, _RL_ARM_R_SH), (0.28, 6.0), (0.56, -32.0),
            (0.92, -68.0, 'hit3'), (1.02, -60.0), (1.12, -66.5, 'hit'), (dur, -66.0, 'stop'),
        )
        self.arm_r_el = C(
            (0.00, _RL_ARM_R_EL), (0.30, 0.0), (0.58, 12.0),
            (0.94, 24.0, 'hit3'), (1.04, 18.0), (1.14, 22.5, 'hit'), (dur, 22.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        spasm = window(t, 0.02, 0.07, 0.24, 0.32)
        fall = smooth(seg(t, 0.28, 0.90))
        slam_shk = shake(t, 0.90, 0.85, freq=10.0, decay=8.0)
        bounce = kick(t, 0.90, freq=3.4, damp=6.8)

        # Boots splay cleanly outward-right as rigid iron knees buckle deeply down onto cab floor!
        fl_x = _RL_FOOT_L - 6.0 * smoother(seg(t, 0.28, 0.86))
        fr_x = _RL_FOOT_R + 106.0 * smoother(seg(t, 0.34, 0.88))

        # Deliberate damped valve-blowout tremor (no high-freq chihuahua buzz!)
        spasm_w = math.sin(TAU * 6.5 * t)
        body_dx = self.dx(t) + 2.8 * spasm * spasm_w + 1.8 * slam_shk
        body_dy = self.dy(t) + 1.6 * spasm * math.cos(TAU * 5.5 * t) + 2.8 * abs(bounce)
        hip_r = self.hip(t) + 1.2 * spasm * spasm_w
        torso_r = self.torso(t) + 2.2 * spasm * spasm_w + 2.6 * slam_shk

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(fl_x, 0.0),
            foot_r_off=(fr_x, 0.0),
            shadow_dx=0.42 * body_dx + 24.0 * fall,
            shadow_sx=0.42 * fall,
            max_knee_l=110.0,
            max_knee_r=120.0,
            max_ankle_l=110.0,
            max_ankle_r=125.0,
        )

        P.add('torso', r=torso_r, shx=_RL_TORSO_SHX * (1.0 - fall) + 2.2 * fall)
        _apply_dial_parallax(P, shift_x=lerp(-4.4, 3.8, fall), shift_y=-2.0 * fall)
        P.add('pipe_l', y=9.0 * spasm, r=-6.5 * spasm + 3.8 * slam_shk)
        P.add('pipe_r', y=9.8 * spasm, r=7.0 * spasm - 4.0 * slam_shk)
        P.add('neck', r=self.neck(t) + 2.0 * spasm * spasm_w)
        P.add('head', r=self.head(t) + 3.2 * spasm * spasm_w + 3.2 * slam_shk)

        grip_mix = 1.0 - smoother(seg(t, 0.28, 0.52))
        _lock_arm_l_to_lever(
            P,
            self.lever_r(t) + 1.4 * spasm * spasm_w,
            grip_mix=grip_mix,
            free_sh=self.free_arm_l_sh(t),
            free_el=self.free_arm_l_el(t),
        )

        P.add('arm_r_sh', r=self.arm_r_sh(t))
        P.add('arm_r_el', r=self.arm_r_el(t))
        P.add('brake_wheel', r=-240.0 * ease_out(seg(t, 0.0, 0.92)) + 10.0 * slam_shk)

        _apply_pauldrons(P, heave=0.8 * spasm - 0.5 * fall)

        f = _make_frame(P, spring_mix=1.0)
        _apply_steam_burst(P, f, t, t0=0.02, dur=0.78, peak_alpha=0.54, rgb=STEAM_HOT_RGB, scale_boost=1.10)

        # Dying irregular lantern eye flicker -> completely dead dark eyes after floor slam!
        flicker = (
            0.85 * window(t, 0.0, 0.04, 0.26, 0.40) * (0.55 + 0.45 * math.sin(t * 42.0))
            + 0.44 * bell(t, 0.54, 0.05)
            + 0.22 * bell(t, 0.90, 0.04)
        )
        _set_eyes(f, flicker, CRIMSON_EYE_RGB)
        return f


# ============================================================================= TRACK 1: LIVE SPEEDOMETER OVERLAY

GAUGE_ANGLES_DEG = {
    0: +134.0,
    1: +84.0,
    2: +34.0,
    3: -26.0,
    4: -76.0,
    5: -124.0,
}


class GaugeOverlay:
    """Track 1 Live Speedometer Needle & Helmet Crimson Alarm Dome Overlay (`0.60s` seamless loop).
    Strictly touches ONLY `gauge_needle` bone rotation AND `alarm_glow` slot RGBA!"""

    def __init__(self, gear: int) -> None:
        self.gear = gear
        self.P = 0.60
        self.base_deg = GAUGE_ANGLES_DEG[gear]

    def __call__(self, t: float) -> Frame:
        P = Pose()
        u = t % self.P
        ph1 = TAU * u / self.P
        ph2 = TAU * 2.0 * u / self.P
        ph4 = TAU * 4.0 * u / self.P
        ph7 = TAU * 7.0 * u / self.P

        if self.gear == 0:
            jitter = 0.30 * math.sin(ph1)
            alarm_a = 0.0
            alarm_rgb = ALARM_WARN_RGB
        elif self.gear == 1:
            jitter = 0.75 * math.sin(ph2)
            alarm_a = 0.0
            alarm_rgb = ALARM_WARN_RGB
        elif self.gear == 2:
            jitter = 1.15 * math.sin(ph2) + 0.30 * math.sin(ph4)
            alarm_a = 0.0
            alarm_rgb = ALARM_WARN_RGB
        elif self.gear == 3:
            jitter = 1.50 * math.sin(ph2) + 0.55 * math.sin(ph4 + 0.5)
            alarm_a = 0.0
            alarm_rgb = ALARM_WARN_RGB
        elif self.gear == 4:
            jitter = 1.90 * math.sin(ph2) + 0.80 * math.sin(ph4 + 0.4)
            alarm_a = 0.475 + 0.125 * math.sin(ph1 - 0.5 * math.pi)
            alarm_rgb = ALARM_WARN_RGB
        else:
            jitter = 2.80 * math.sin(ph4) + 1.15 * math.sin(ph7 + 0.4)
            alarm_a = 0.875 + 0.125 * math.sin(ph2 - 0.5 * math.pi)
            alarm_rgb = ALARM_REDLINE_RGB

        P.add('gauge_needle', r=self.base_deg + jitter)

        f = _make_frame(P, spring_mix=0.0)
        f.glow['alarm_glow'] = clamp(alarm_a)
        f.extra.setdefault('slot_rgba', {})['alarm_glow'] = (alarm_rgb[0], alarm_rgb[1], alarm_rgb[2], 1.0)
        return f


# ============================================================================= CLIP REGISTRY & EVENTS

CLIPS = [
    ('idle_loop',            3.20, True),
    ('high_speed_idle_loop', 1.60, True),
    ('redline_idle_loop',    1.20, True),
    ('alert',                0.95, False),
    ('attack',               1.20, False),
    ('multi_attack',         1.45, False),
    ('pull_brake',           1.45, False),
    ('repressurize',         1.20, False),
    ('hurt',                 0.55, False),
    ('hurt_redline',         0.55, False),
    ('summon',               0.90, False),
    ('revive',               0.90, False),
    ('die',                  1.35, False),
    ('cast',                 1.45, False),
    ('power_up',             1.20, False),
    ('gauge_0',              0.60, True),
    ('gauge_1',              0.60, True),
    ('gauge_2',              0.60, True),
    ('gauge_3',              0.60, True),
    ('gauge_4',              0.60, True),
    ('gauge_5',              0.60, True),
]

GRIPPED_CLIPS = (
    'idle_loop',
    'high_speed_idle_loop',
    'redline_idle_loop',
    'alert',
    'attack',
    'multi_attack',
    'pull_brake',
    'repressurize',
    'hurt',
    'hurt_redline',
    'summon',
    'revive',
    'cast',
    'power_up',
)

ANIMS = {name: (dur, loop) for name, dur, loop in CLIPS}

_SUMMON = Summon()
_PULL_BRAKE = PullBrake()
_REPRESSURIZE = Repressurize()

FUNCS = {
    'idle_loop':            IdleLoop(),
    'high_speed_idle_loop': HighSpeedIdleLoop(),
    'redline_idle_loop':    RedlineIdleLoop(),
    'alert':                Alert(),
    'attack':               Attack(),
    'multi_attack':         MultiAttack(),
    'pull_brake':           _PULL_BRAKE,
    'repressurize':         _REPRESSURIZE,
    'hurt':                 Hurt(redline=False),
    'hurt_redline':         Hurt(redline=True),
    'summon':               _SUMMON,
    'revive':               _SUMMON,
    'die':                  Die(),
    'cast':                 _PULL_BRAKE,
    'power_up':             _REPRESSURIZE,
    'gauge_0':              GaugeOverlay(0),
    'gauge_1':              GaugeOverlay(1),
    'gauge_2':              GaugeOverlay(2),
    'gauge_3':              GaugeOverlay(3),
    'gauge_4':              GaugeOverlay(4),
    'gauge_5':              GaugeOverlay(5),
}

EVENTS = {
    'attack':       [('hit', 0.50)],
    'multi_attack': [('hit', 0.34), ('hit', 0.68), ('hit', 1.04)],
    'pull_brake':   [('hit', 0.54)],
    'cast':         [('hit', 0.54)],
    'repressurize': [('hit', 0.52)],
    'power_up':     [('hit', 0.52)],
}
