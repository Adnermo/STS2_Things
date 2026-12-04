"""Studio-Grade V6 Fluid 12-Principle 60Hz Kinematics for ThingsDiningCarWaiter (餐车侍者).

V6 Pixar / Vanillaware / Mega-Crit Fluid Overhaul:
- True kinetic cascades & successive breaking of joints across ALL 14 clips (`0.04s-0.10s` phase lag:
  foot step -> hips/body_root -> torso -> shoulder -> elbow drag-then-whip -> wrist/platter/teapot ->
  neck/head -> head_cloche settle) — zero synchronized robot lockstep!
- Living moving-holds during anticipations & post-impact follow-throughs (zero frozen concrete holds!)
  plus subtle 3-5% elastic opposing overshoots on recovery.
- Dedicated flat-sole 2-bone+Ankle IK (`ankle_l`, `ankle_r`) via `solve_2bone_ankle`: planted shoes stay
  100% horizontal (`0.0000°` world tilt) with ZERO foot skating!
- Lively 240Hz second-order `CHAINS` physics (`linen_napkin` & `teapot_pendulum`) plus loop-safe
  coastal-train ocean breeze bias (`f.bias['napkin_1']`, `f.bias['napkin_2']`) so the linen cloth
  ripples gracefully even during quiet aristocratic moments!
- Dual-mood glow transitions (`AMBER_RGB` <-> `GOLD_RGB` <-> `CRIMSON_RGB`) across monocle+eye & waist dial!
"""
from __future__ import annotations

import math

from motion import (
    C,
    bell,
    breath,
    buzz,
    clamp,
    ease_out,
    lerp,
    seg,
    shake,
    smooth,
    smoother,
    solve_2bone_ankle,
    step_profile,
    walk_gait,
    window,
)
from rigdef import ORIGIN
from rigutil import Frame, Pose, kick

TAU = 2.0 * math.pi

AMBER_RGB = (1.0, 0.72, 0.24)
GOLD_RGB = (1.0, 0.90, 0.42)
CRIMSON_RGB = (1.0, 0.12, 0.06)
STEAM_GOLD_RGB = (1.0, 0.92, 0.72)
STEAM_HOT_RGB = (1.0, 0.72, 0.56)
SLASH_SILVER_RGB = (1.0, 0.94, 0.80)
SLASH_CRIMSON_RGB = (1.0, 0.58, 0.40)
TEA_SCALD_RGB = (1.0, 0.58, 0.28)


def _S(p: tuple[float, float]) -> tuple[float, float]:
    return (p[0] - ORIGIN[0], ORIGIN[1] - p[1])


def _vec(a: tuple[float, float], b: tuple[float, float]) -> tuple[float, float]:
    return (b[0] - a[0], b[1] - a[1])


def _len(v: tuple[float, float]) -> float:
    return math.hypot(v[0], v[1])


def _ang_deg(v: tuple[float, float]) -> float:
    return math.degrees(math.atan2(v[1], v[0]))


# Exact Spine-space rest joints matching rigdef.py
_BODY_ROOT_SETUP = _S((624.0, 594.0))
_THIGH_L_SETUP = _S((544.0, 608.0))
_SHIN_L_SETUP = _S((486.0, 738.0))
_ANKLE_L_SETUP = _S((536.0, 876.0))

_THIGH_R_SETUP = _S((708.0, 596.0))
_SHIN_R_SETUP = _S((744.0, 760.0))
_ANKLE_R_SETUP = _S((792.0, 892.0))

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

# Canonical Calm & Outraged baseline constants (seamless zero-jump transitions across all 14 clips!)
# Note: leg_r setup distance is 307.69 vs L1+L2=308.36 -> _CALM_DY = -10.0 gives generous 7.3px knee margin
# while allowing carriage rise up to -4.0px on rear-leg sway and deep rail absorption down to -20.0px!
_CALM_DY = -10.0

_OUT_DX = -14.0
_OUT_DY = -26.0
_OUT_HIP_R = 3.2
_OUT_FOOT_L = -24.0
_OUT_FOOT_R = 8.0
_OUT_TORSO_R = 6.5
_OUT_TORSO_SHX = 1.8
_OUT_NECK_R = 8.0
_OUT_HEAD_R = -10.0
_OUT_HCLOCHE_R = 4.0
_OUT_HCLOCHE_Y = 4.0
_OUT_ARM_L_SH = -12.0
_OUT_ARM_L_EL = -6.0
_OUT_PLATTER_TILT = 8.0


def _make_frame(P: Pose, tint=(1.0, 1.0, 1.0, 1.0), spring_mix: float = 1.0) -> Frame:
    f = Frame()
    f.P = P
    f.tint = tint
    f.extra['spring_mix'] = spring_mix
    return f


def _end_spring_mix(t: float, dur: float, fade: float = 0.20) -> float:
    return 1.0 - smooth(seg(t, dur - fade, dur))


def _apply_coastal_breeze(
    f: Frame,
    t: float,
    period: float | None = None,
    amp: float = 1.0,
) -> None:
    """Silky traveling coastal-train ocean breeze wave along the 3-bone linen napkin.
    Uses integer harmonics when `period` is set for exact 0.0000px loop closure!"""
    if period is not None:
        u = t % period
        ph1 = TAU * 2.0 * u / period
        ph2 = TAU * 5.0 * u / period
        f.bias['napkin_0'] = f.bias.get('napkin_0', 0.0) + amp * (1.8 * math.sin(ph1 + 0.35))
        f.bias['napkin_1'] = f.bias.get('napkin_1', 0.0) + amp * (
            5.6 * math.sin(ph1) + 2.4 * math.sin(ph2 + 0.8)
        )
        f.bias['napkin_2'] = f.bias.get('napkin_2', 0.0) + amp * (
            9.2 * math.sin(ph1 - 0.58) + 4.4 * math.sin(ph2 + 0.15)
        )
    else:
        ph1 = TAU * 0.72 * t
        ph2 = TAU * 1.85 * t
        f.bias['napkin_0'] = f.bias.get('napkin_0', 0.0) + amp * (1.5 * math.sin(ph1 + 0.35))
        f.bias['napkin_1'] = f.bias.get('napkin_1', 0.0) + amp * (
            4.8 * math.sin(ph1) + 2.0 * math.sin(ph2 + 0.8)
        )
        f.bias['napkin_2'] = f.bias.get('napkin_2', 0.0) + amp * (
            8.0 * math.sin(ph1 - 0.58) + 3.6 * math.sin(ph2 + 0.15)
        )


def _apply_mood_glows(
    f: Frame,
    eyes: float,
    dial: float,
    rgb: tuple[float, float, float] = AMBER_RGB,
    dial_rgb: tuple[float, float, float] | None = None,
) -> None:
    drgb = dial_rgb or rgb
    f.glow['eyes_glow'] = clamp(eyes)
    f.glow['dial_glow'] = clamp(dial)
    sr = f.extra.setdefault('slot_rgba', {})
    sr['eyes_glow'] = (rgb[0], rgb[1], rgb[2], 1.0)
    sr['dial_glow'] = (drgb[0], drgb[1], drgb[2], 1.0)


def _pose_platter_wrist(
    P: Pose,
    el_world_r: float,
    target_platter_world_r: float = 0.0,
    max_wrist_r: float = 36.0,
) -> None:
    """Counter-rotate `tray_wrist` to balance the silver platter smoothly to `target_platter_world_r`."""
    w_r = clamp(target_platter_world_r - el_world_r, -max_wrist_r, max_wrist_r)
    P.add('tray_wrist', r=w_r)


def _pose_rear_arm(
    P: Pose,
    torso_world_r: float,
    target_upper_world_delta: float = 0.0,
    el_local_r: float = 0.0,
    sh_x: float = 0.0,
    sh_y: float = 0.0,
    min_sh_local: float = -34.0,
    max_sh_local: float = 28.0,
    min_el_local: float = -72.0,
    max_el_local: float = 30.0,
) -> float:
    """Keep foreground pouring arm naturally seated inside the riveted brass shoulder drum; return forearm world delta."""
    sh_local = clamp(target_upper_world_delta - torso_world_r, min_sh_local, max_sh_local)
    el_clamped = clamp(el_local_r, min_el_local, max_el_local)
    P.add('arm_r_sh', r=sh_local, x=sh_x, y=sh_y)
    P.add('arm_r_el', r=el_clamped)
    return torso_world_r + sh_local + el_clamped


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
    max_knee_l: float = 42.0,
    max_knee_r: float = 46.0,
    max_ankle_l: float = 48.0,
    max_ankle_r: float = 40.0,
) -> None:
    """Exact 2-bone hip->knee->ankle IK + flat-sole counter-rotation for both mechanical shoes."""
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

    sdx = shadow_dx if shadow_dx is not None else (0.5 * (foot_l_off[0] + foot_r_off[0]) + 0.22 * body_dx)
    P.add('ground_shadow', x=sdx, sx=shadow_sx + max(0.0, -body_dy) * 0.0018)


# ----------------------------------------------------------------------------- 1. idle_loop (3.40s)
class IdleLoop:
    """Rich, unmistakably alive aristocratic maitre-d' carriage balance (3.40s loop):
    - Expressive figure-8 carriage sway (`sway_x` -16..+14px) & deep rhythmic rail-joint knee absorption (`dy` -20..-4px)
    - Staggered hip -> torso (`±5.5°`, `shx` ±2.2) -> neck/head monocle inspection sweeps -> head_cloche trail
    - Proud gentle platter float (`arm_l_sh` -10..+2°, `arm_l_el` -6..+6°) & silky dead-level wrist balance
    - Rhythmic rear-arm teapot sway (`±10°`) feeding live brass pendulum inertia
    - Theatrical steam-check `tray_cloche` peek (`+26px, -19°`) with double-settle click & golden steam wisps
    - Constant loop-safe coastal-train ocean breeze rippling the 3-bone linen napkin!"""

    def __init__(self) -> None:
        P = 3.40
        self.P = P
        # Continuous living carriage sway (-16..+14px): NO frozen flat stops!
        self.sway_x = C(
            (0.00, 0.0), (0.34, -10.5), (0.66, -16.0), (1.08, -12.8),
            (1.48, 2.0), (1.84, 11.5), (2.18, 14.0), (2.64, 10.5),
            (3.04, -2.2), period=P,
        )
        # Rhythmic coastal rail-joint knee absorption (-20..-4px); stays safely <= -13px whenever sway_x < -10px!
        self.body_dy = C(
            (0.00, _CALM_DY), (0.28, -15.5), (0.44, -12.0), (0.68, -20.0),
            (1.06, -14.5), (1.42, -10.5), (1.82, -5.0), (2.06, -4.0),
            (2.36, -13.5), (2.56, -8.5), (2.78, -16.5), (3.12, -11.5), period=P,
        )
        # Staggered kinetic chain: hips lead -> torso lags +0.06s -> neck +0.09s -> head +0.13s!
        self.hip_r = C(
            (0.00, 0.0), (0.62, 3.0), (1.10, 2.2), (1.58, -0.8),
            (2.14, -3.0), (2.64, -2.0), (3.06, 0.5), period=P,
        )
        self.torso_r = C(
            (0.00, 0.0), (0.40, 2.8), (0.70, 5.5), (1.16, 4.2),
            (1.66, -1.6), (2.22, -5.5), (2.70, -3.8), (3.12, 0.8), period=P,
        )
        # Expressive monocle inspection sweeps (living micro-tilts, never concrete-frozen!)
        self.neck = C(
            (0.00, 0.0), (0.36, -1.4), (0.62, 9.8), (0.94, 11.2), (1.22, 8.6),
            (1.56, 0.4), (1.92, -3.8), (2.18, -6.2), (2.52, -4.6), (2.86, -1.2), (3.16, 0.5), period=P,
        )
        self.head = C(
            (0.00, 0.0), (0.40, 1.6), (0.68, -8.2), (0.98, -9.8), (1.28, -6.8),
            (1.62, -0.4), (1.98, 4.2), (2.24, 7.6), (2.58, 5.4), (2.92, 1.4), (3.20, -0.4), period=P,
        )
        # Proud front platter float (-10..+2° sh, -6..+6° el) with 0.06s elbow drag/follow-through!
        self.arm_l_sh = C(
            (0.00, 0.0), (0.42, 1.8), (0.74, -5.8), (1.18, -3.4),
            (1.66, -1.2), (2.12, -10.0), (2.54, -8.2), (2.94, 1.8), period=P,
        )
        self.arm_l_el = C(
            (0.00, 0.0), (0.48, -3.6), (0.80, 5.6), (1.26, 3.2),
            (1.74, -1.4), (2.20, -6.0), (2.62, -3.8), (3.02, 2.4), period=P,
        )
        # Rhythmic rear-arm teapot sway (±10°) lagging torso; elbow lags +0.08s in SAME arc to pump brass teapot pendulum!
        self.arm_r_sh_w = C(
            (0.00, 0.0), (0.46, -6.5), (0.84, -10.5), (1.36, -2.2),
            (1.92, 7.5), (2.34, 10.5), (2.82, 3.2), (3.16, -1.2), period=P,
        )
        self.arm_r_el = C(
            (0.00, 0.0), (0.54, -4.5), (0.94, -7.2), (1.46, -1.0),
            (2.02, 5.2), (2.44, 7.5), (2.92, 2.0), (3.24, -0.8), period=P,
        )
        # Theatrical steam-check tray_cloche peek (+26px, -19°) with apex hover & double-settle click!
        self.cloche_peek = C(
            (0.00, 0.0), (1.92, 0.0, 'stop'), (2.16, 1.00), (2.32, 1.06),
            (2.44, 0.90), (2.56, 0.0, 'hit'), (2.63, 0.16), (2.70, 0.0, 'hit'),
            (3.26, 0.0), period=P,
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        u = t % self.P
        br = breath(t, self.P, cycles=2, peak=0.58)
        br_lag = breath(t - 0.16, self.P, cycles=2, peak=0.58)
        wrap_guard = 1.0 - smooth(seg(u, self.P - 0.14, self.P))
        cl_shk = (
            shake(u, 2.56, 1.0, freq=14.0, decay=14.0)
            + 0.45 * shake(u, 2.70, 1.0, freq=16.0, decay=16.0)
        ) * wrap_guard

        sway_x = self.sway_x(t)
        body_dy = self.body_dy(t) - 1.4 * br
        hip_r = self.hip_r(t)
        torso_r = self.torso_r(t) - 0.9 * br

        _ik_stance(P, body_dx=sway_x, body_dy=body_dy, hip_r=hip_r)

        shx = clamp(2.2 * (sway_x / -15.0), -2.2, 2.2)
        P.add('torso', r=torso_r, sx=-0.015 * br, sy=0.020 * br, shx=shx)
        P.add('neck', r=self.neck(t) - 0.6 * br)
        P.add('head', r=self.head(t) + 0.9 * br_lag)
        # Head cloche trails head motion by 0.08s + micro rail-joint settle!
        hc_r = 0.34 * self.head(t - 0.08) + 1.2 * math.sin(TAU * 2.0 * u / self.P - 0.65)
        hc_y = max(0.0, 1.4 * math.sin(TAU * 2.0 * u / self.P + 0.35))
        P.add('head_cloche', r=hc_r, y=hc_y)

        al_sh = self.arm_l_sh(t) - 0.9 * br
        al_el = self.arm_l_el(t) + 0.7 * br_lag
        P.add('arm_l_sh', r=al_sh, x=-0.26 * sway_x)
        P.add('arm_l_el', r=al_el)
        el_world = hip_r + torso_r + al_sh + al_el
        _pose_platter_wrist(
            P, el_world,
            target_platter_world_r=0.9 * math.sin(TAU * u / self.P - 0.4) + 1.1 * cl_shk,
            max_wrist_r=38.0,
        )

        peek = max(0.0, self.cloche_peek(t))
        P.add('tray_cloche', x=4.5 * peek, y=26.0 * peek, r=-19.0 * peek + 2.4 * cl_shk)
        steam_a = 0.62 * window(u, 2.00, 2.16, 2.46, 2.74)
        st_u = seg(u, 2.00, 2.74)
        P.add(
            'steam_puff',
            x=-5.0 * math.sin(st_u * math.pi),
            y=-4.0 + 22.0 * st_u,
            sx=-0.18 + 0.28 * peek,
            sy=-0.20 + 0.32 * st_u,
        )

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=self.arm_r_sh_w(t) - 1.2 * br_lag,
            el_local_r=self.arm_r_el(t) + 2.0 * br_lag,
            sh_x=-0.14 * sway_x,
            min_sh_local=-34.0,
            max_sh_local=28.0,
        )

        f = _make_frame(P)
        _apply_coastal_breeze(f, t, period=self.P, amp=1.0)
        # Subtle coastal-carriage inertia rock on hanging brass teapot!
        f.bias['teapot'] = 6.5 * math.sin(TAU * u / self.P - 0.85) + 2.8 * math.sin(TAU * 2.0 * u / self.P - 0.4)
        inspect = window(u, 0.46, 0.66, 1.16, 1.46)
        _apply_mood_glows(
            f,
            eyes=0.60 + 0.16 * br + 0.22 * inspect + 0.14 * peek,
            dial=0.56 + 0.22 * br + 0.16 * peek,
            rgb=AMBER_RGB,
        )
        f.extra.setdefault('slot_rgba', {})['steam_puff'] = (
            STEAM_GOLD_RGB[0], STEAM_GOLD_RGB[1], STEAM_GOLD_RGB[2], clamp(steam_a),
        )
        return f


# ----------------------------------------------------------------------------- 2. outraged_idle_loop (1.85s)
class OutragedIdleLoop:
    """Steaming pressurized outraged combat bounce (1.85s loop):
    - Deep rhythmic knee pump (`body_dy` -36..-18px) & aggressive forward-back bob (`dx` -24..-4px)
    - Staggered hip -> torso -> glaring head -> visibly chattering `head_cloche` (+4..12px lift & vents!)
    - Poised front platter counter-bobbing & rear brass teapot visibly swinging in taut readiness!"""

    def __init__(self) -> None:
        P = 1.85
        self.P = P
        self.dx = C(
            (0.00, _OUT_DX), (0.34, -5.5), (0.56, -4.0), (0.84, -24.0, 'hit'),
            (1.00, -22.5), (1.34, -9.0), (1.58, -16.5), period=P,
        )
        self.dy = C(
            (0.00, _OUT_DY), (0.34, -19.5), (0.54, -18.0), (0.84, -36.0, 'hit'),
            (1.00, -34.0), (1.34, -21.5), (1.60, -29.5), period=P,
        )
        self.hip = C(
            (0.00, _OUT_HIP_R), (0.36, 1.2), (0.58, 1.6), (0.86, 6.2),
            (1.06, 5.2), (1.38, 2.0), (1.64, 4.2), period=P,
        )
        self.torso = C(
            (0.00, _OUT_TORSO_R), (0.40, 2.8), (0.62, 3.8), (0.89, 11.8),
            (1.10, 9.8), (1.42, 4.2), (1.68, 8.2), period=P,
        )
        self.neck = C(
            (0.00, _OUT_NECK_R), (0.42, 4.5), (0.66, 5.8), (0.91, 13.0),
            (1.14, 10.8), (1.46, 5.8), period=P,
        )
        self.head = C(
            (0.00, _OUT_HEAD_R), (0.45, -6.0), (0.69, -7.8), (0.94, -14.8),
            (1.18, -12.2), (1.50, -7.8), period=P,
        )
        self.arm_sh = C(
            (0.00, _OUT_ARM_L_SH), (0.42, -21.5), (0.64, -23.5), (0.88, -6.5),
            (1.06, -9.5), (1.44, -17.5), period=P,
        )
        self.arm_el = C(
            (0.00, _OUT_ARM_L_EL), (0.48, 3.5), (0.70, 5.0), (0.92, -13.5),
            (1.12, -10.0), (1.50, -1.0), period=P,
        )
        # Rear teapot arm swings dynamically in taut combat readiness (lagged same-direction pendulum arc!)
        self.arm_r_sh_w = C(
            (0.00, 4.0), (0.46, 14.5), (0.72, 11.5), (0.94, -6.5),
            (1.22, -2.5), (1.56, 9.5), period=P,
        )
        self.arm_r_el = C(
            (0.00, -10.0), (0.54, -2.0), (0.80, -4.5), (1.02, -18.5),
            (1.30, -14.5), (1.64, -5.5), period=P,
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        u = t % self.P
        br = breath(t, self.P, cycles=2, peak=0.52)
        vent = window(u, 0.56, 0.68, 0.84, 1.00)
        wrap_guard = 1.0 - smooth(seg(u, self.P - 0.14, self.P))
        sn_shk = shake(u, 0.84, 0.90, freq=13.5, decay=11.0) * wrap_guard
        # Loop-safe pressurized boiler chatter
        chatter = math.sin(TAU * 7.0 * u / self.P)
        chatter2 = math.sin(TAU * 4.0 * u / self.P + 0.5)

        body_dx = self.dx(t) + 1.4 * vent * chatter
        body_dy = self.dy(t)
        hip_r = self.hip(t)
        torso_r = self.torso(t) + 1.6 * sn_shk

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(_OUT_FOOT_L, 0.0),
            foot_r_off=(_OUT_FOOT_R, 0.0),
        )

        P.add(
            'torso',
            r=torso_r,
            sx=0.020 * br - 0.014 * vent,
            sy=-0.018 * br + 0.016 * vent,
            shx=_OUT_TORSO_SHX + 1.4 * bell(u, 0.88, 0.18) - 0.8 * bell(u, 0.48, 0.18),
        )
        P.add('neck', r=self.neck(t) + 1.2 * sn_shk)
        P.add('head', r=self.head(t) + 2.0 * sn_shk)

        # Visibly chattering head_cloche (+4..+12px lift with rhythmic steam vents!)
        hc_y = _OUT_HCLOCHE_Y + 2.6 * abs(chatter) * (0.45 + 0.55 * vent) + 5.6 * bell(u, 0.80, 0.16)
        hc_r = _OUT_HCLOCHE_R + 3.4 * chatter * (0.40 + 0.60 * vent) + 1.6 * chatter2 + 3.2 * sn_shk
        P.add('head_cloche', y=hc_y, r=hc_r)

        al_sh = self.arm_sh(t)
        al_el = self.arm_el(t)
        P.add('arm_l_sh', r=al_sh, x=5.0 * bell(u, 0.50, 0.18) - 6.0 * bell(u, 0.88, 0.16))
        P.add('arm_l_el', r=al_el)
        el_world = hip_r + torso_r + al_sh + al_el
        _pose_platter_wrist(
            P, el_world,
            target_platter_world_r=_OUT_PLATTER_TILT + 4.2 * bell(u, 0.90, 0.16) + 2.2 * sn_shk,
            max_wrist_r=38.0,
        )
        P.add(
            'tray_cloche',
            y=2.2 * abs(chatter) * (0.4 + 0.6 * vent) + 4.5 * bell(u, 0.82, 0.15),
            r=-3.5 * bell(u, 0.82, 0.15) + 2.0 * chatter * vent + 2.2 * sn_shk,
        )

        # Subtle hot steam hiss from rattling tray cloche during pressurized vent!
        st_a = 0.40 * window(u, 0.62, 0.76, 0.92, 1.14)
        st_u = seg(u, 0.62, 1.14)
        P.add('steam_puff', y=-2.0 + 18.0 * st_u, sx=-0.24 + 0.18 * vent, sy=-0.22 + 0.24 * st_u)

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=self.arm_r_sh_w(t),
            el_local_r=self.arm_r_el(t),
            sh_x=-2.0 + 2.0 * bell(u, 0.48, 0.18),
            min_sh_local=-34.0,
            max_sh_local=28.0,
        )

        f = _make_frame(P)
        _apply_coastal_breeze(f, t, period=self.P, amp=1.2)
        f.bias['teapot'] = 7.5 * math.sin(TAU * u / self.P - 0.95) + 3.2 * math.sin(TAU * 2.0 * u / self.P - 0.4)
        s1 = breath(t, self.P, cycles=2, peak=0.50)
        s2 = breath(t - 0.24, self.P, cycles=2, peak=0.50)
        _apply_mood_glows(
            f,
            eyes=0.88 + 0.12 * max(s1, vent),
            dial=0.84 + 0.16 * max(s2, vent),
            rgb=CRIMSON_RGB,
        )
        f.extra.setdefault('slot_rgba', {})['steam_puff'] = (
            STEAM_HOT_RGB[0], STEAM_HOT_RGB[1], STEAM_HOT_RGB[2], clamp(st_a),
        )
        return f


# ----------------------------------------------------------------------------- 3. serve (1.35s, hit @ 0.54s)
class Serve:
    """Grand Theatrical Maitre-d' Presentation (迎宾上菜 / 续呈佳肴, 1.35s, hit @ 0.54s):
    Smooth rear-weight gather (+22px, upright chest -10°, platter tucked high) ->
    arched front-boot step (-38px flat plant, zero skate!) -> cascading hip->torso->shoulder->elbow->wrist
    presentation unfurl (elbow drags then sweeps out gracefully while platter stays silky-level!) ->
    sweeping hinged `tray_cloche` arc (+68px, -46° with apex hover + golden steam curls!) while rear arm
    sweeps proudly back-up (+22°) -> crisp double-click metallic close & trailing elastic recovery!"""

    def __init__(self) -> None:
        dur = 1.35
        self.dur = dur
        # 1. Hips / body_root lead the weight gather & forward lunge
        self.dx = C(
            (0.00, 0.0), (0.17, 22.0), (0.24, 18.0),
            (0.50, -44.0, 'hit'), (0.64, -49.0), (0.82, -43.0),
            (1.14, 3.2), (dur, 0.0, 'stop'),
        )
        self.dy = C(
            (0.00, _CALM_DY), (0.14, -7.5), (0.24, -15.0),
            (0.50, -28.0, 'hit'), (0.64, -31.0), (0.84, -22.0),
            (1.15, -8.5), (dur, _CALM_DY, 'stop'),
        )
        self.hip = C(
            (0.00, 0.0), (0.18, -4.2), (0.25, -3.4),
            (0.50, 6.8), (0.63, 7.6), (0.82, 5.6),
            (1.14, -0.8), (dur, 0.0, 'stop'),
        )
        # 2. Torso lags +0.04s behind hips
        self.torso = C(
            (0.00, 0.0), (0.21, -10.2), (0.28, -8.6),
            (0.54, 13.5), (0.67, 15.2), (0.86, 11.2),
            (1.18, -1.8), (dur, 0.0, 'stop'),
        )
        # 3. Front platter shoulder (+0.05s) -> elbow DRAGS inward then UNFURNS outward (+0.09s)!
        self.arm_sh = C(
            (0.00, 0.0), (0.22, 13.5), (0.31, 9.0),
            (0.53, -44.0), (0.66, -48.5), (0.86, -36.0),
            (1.20, 2.8), (dur, 0.0, 'stop'),
        )
        self.arm_el = C(
            (0.00, 0.0), (0.25, -13.0), (0.36, -10.5),
            (0.57, 18.0), (0.70, 23.0), (0.90, 14.0),
            (1.23, -1.8), (dur, 0.0, 'stop'),
        )
        # 4. Neck & head follow presentation (+0.06s / +0.09s) with proud welcoming nod
        self.neck = C(
            (0.00, 0.0), (0.23, -5.8), (0.56, 10.5), (0.70, 11.8),
            (0.90, 8.0), (1.21, -1.0), (dur, 0.0, 'stop'),
        )
        self.head = C(
            (0.00, 0.0), (0.26, 4.6), (0.60, -8.5), (0.74, -9.8),
            (0.94, -5.5), (1.24, 1.0), (dur, 0.0, 'stop'),
        )
        # 5. Rear teapot arm sweeps proudly back-and-up for aristocratic silhouette (clean natural elbow angle!)
        self.rear_sh_loc = C(
            (0.00, 0.0), (0.22, -9.0), (0.56, 13.0), (0.70, 15.5),
            (0.92, 9.0), (1.22, -1.8), (dur, 0.0, 'stop'),
        )
        self.rear_el = C(
            (0.00, 0.0), (0.26, -9.0), (0.60, -5.0), (0.74, -2.5),
            (0.96, -4.5), (1.25, 1.0), (dur, 0.0, 'stop'),
        )
        # 6. Sweeping hinged tray_cloche arc (+68px, -46°) -> living hover -> crisp double-click close!
        self.cloche_open = C(
            (0.00, 0.0), (0.24, 0.0, 'stop'), (0.44, 0.90), (0.56, 1.02),
            (0.72, 1.05), (0.82, 0.72), (0.92, 0.0, 'hit'),
            (0.98, 0.11), (1.04, 0.0, 'hit'), (dur, 0.0),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        s1_x, s1_y, s1_r = step_profile(t, 0.14, 0.24, -38.0, lift=30.0)
        s2_x, s2_y, s2_r = step_profile(t, 0.90, 0.28, 38.0, lift=22.0)

        hit_shk = shake(t, 0.54, 0.55, freq=12.0, decay=11.0)
        close_shk = (
            shake(t, 0.92, 0.90, freq=15.0, decay=13.0)
            + 0.45 * shake(t, 1.04, 0.90, freq=17.0, decay=15.0)
        )

        body_dx = self.dx(t) + 1.4 * hit_shk
        body_dy = self.dy(t)
        hip_r = self.hip(t)
        torso_r = self.torso(t) + 1.2 * hit_shk
        lean = clamp(-body_dx / 46.0, -0.5, 1.1)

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
            shx=3.0 * lean,
            sx=-0.016 * max(0.0, lean) + 0.014 * bell(t, 0.20, 0.12),
            sy=0.018 * max(0.0, lean) - 0.012 * bell(t, 0.20, 0.12),
        )
        P.add('neck', r=self.neck(t))
        P.add('head', r=self.head(t))
        P.add('head_cloche', r=0.28 * self.head(t - 0.06) + 3.4 * max(0.0, lean) + 1.6 * hit_shk)

        al_sh = self.arm_sh(t)
        al_el = self.arm_el(t)
        P.add('arm_l_sh', r=al_sh, x=-10.0 * max(0.0, lean) + 4.0 * max(0.0, -lean))
        P.add('arm_l_el', r=al_el)
        el_world = hip_r + torso_r + al_sh + al_el
        _pose_platter_wrist(
            P, el_world,
            target_platter_world_r=3.2 * bell(t, 0.56, 0.16) + 1.8 * close_shk,
            max_wrist_r=40.0,
        )

        op = max(0.0, self.cloche_open(t))
        P.add(
            'tray_cloche',
            x=16.0 * op,
            y=68.0 * op,
            r=-46.0 * op + 3.0 * close_shk,
        )

        # Warm golden curling steam rising right off the silver platter well!
        st_a = window(t, 0.30, 0.44, 0.74, 0.96) * 0.96
        st_u = seg(t, 0.30, 0.96)
        P.add(
            'steam_puff',
            x=-7.0 * math.sin(st_u * math.pi * 1.2),
            y=-8.0 + 30.0 * st_u,
            sx=-0.14 + 0.30 * op,
            sy=-0.16 + 0.38 * st_u,
        )

        # Graceful golden presentation shimmer at 0.54s hit
        sw_a = bell(t, 0.54, 0.09) * 0.66
        P.add('platter_slash', s=-0.16 + 0.24 * sw_a, r=lerp(-24.0, 22.0, seg(t, 0.45, 0.63)))

        # Rear arm sweeps proudly up-back for classic maitre-d' balance!
        torso_w = hip_r + torso_r
        _pose_rear_arm(
            P,
            torso_world_r=torso_w,
            target_upper_world_delta=torso_w + self.rear_sh_loc(t),
            el_local_r=self.rear_el(t),
            sh_x=-3.0 * max(0.0, lean),
            min_sh_local=-34.0,
            max_sh_local=28.0,
        )

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.20))
        _apply_coastal_breeze(f, t, period=None, amp=0.85)
        _apply_mood_glows(
            f,
            eyes=0.64 + 0.36 * max(op, bell(t, 0.54, 0.18)),
            dial=0.58 + 0.42 * max(op, bell(t, 0.54, 0.18)),
            rgb=GOLD_RGB,
        )
        sr = f.extra.setdefault('slot_rgba', {})
        sr['steam_puff'] = (STEAM_GOLD_RGB[0], STEAM_GOLD_RGB[1], STEAM_GOLD_RGB[2], clamp(st_a))
        sr['platter_slash'] = (GOLD_RGB[0], GOLD_RGB[1], GOLD_RGB[2], clamp(sw_a))
        return f


# ----------------------------------------------------------------------------- 4. bow (1.05s)
class Bow:
    """Delighted Multi-Stage Aristocratic Maitre-d' Bow (plays live when player tastes a dish!, 1.05s):
    - NO MORE HINGED WOODEN BOARD! True kinetic wave:
      1) Proud anticipatory chest lift & subtle rear weight gather (0.00..0.18s)
      2) Staggered deep graceful bow: knees sink (-28px) -> hips tilt (+10° @ 0.34s) -> torso folds (+26° @ 0.40s) ->
         front platter sweeps gracefully out-and-down DEAD-LEVEL horizontal while rear teapot sweeps grandly back-out (+24°+) ->
         head dips (0.44s) & head_cloche sweeps forward in a curved hat-tip arc (0.22..0.78s) with bounce settle!
      3) Flowing upward uncurl (0.62..1.05s): legs rise -> torso uncurls -> head & platter float to rest last!"""

    def __init__(self) -> None:
        dur = 1.05
        self.dur = dur
        # 1. Legs & hips lead both the sink AND the uncurl!
        self.dx = C(
            (0.00, 0.0), (0.14, 10.0), (0.34, -18.0), (0.54, -21.0),
            (0.84, 3.2), (dur, 0.0, 'stop'),
        )
        self.dy = C(
            (0.00, _CALM_DY), (0.14, -6.5), (0.35, -28.0), (0.55, -30.5),
            (0.86, -8.5), (dur, _CALM_DY, 'stop'),
        )
        self.hip = C(
            (0.00, 0.0), (0.15, -3.5), (0.34, 10.0), (0.53, 11.2),
            (0.86, -1.2), (dur, 0.0, 'stop'),
        )
        # 2. Torso folds richly +0.06s AFTER hips, and uncurls +0.05s later!
        self.torso = C(
            (0.00, 0.0), (0.17, -8.5), (0.40, 26.0), (0.58, 28.5),
            (0.91, -2.4), (dur, 0.0, 'stop'),
        )
        # 3. Front platter sweeps gracefully out-and-down (shoulder +0.07s, elbow drags then opens +0.10s!)
        self.arm_l_sh = C(
            (0.00, 0.0), (0.18, -10.5), (0.42, -24.0), (0.60, -27.0),
            (0.94, 2.2), (dur, 0.0, 'stop'),
        )
        self.arm_l_el = C(
            (0.00, 0.0), (0.21, -9.0), (0.46, 22.0), (0.63, 25.5),
            (0.96, -1.8), (dur, 0.0, 'stop'),
        )
        # 4. Rear teapot arm sweeps grandly back-and-out behind coattails (clean natural elbow poise!)
        self.rear_sh_loc = C(
            (0.00, 0.0), (0.19, -8.0), (0.43, 14.0), (0.60, 16.5),
            (0.93, -1.8), (dur, 0.0, 'stop'),
        )
        self.rear_el = C(
            (0.00, 0.0), (0.22, -8.5), (0.48, -6.0), (0.64, -3.5),
            (0.96, 1.2), (dur, 0.0, 'stop'),
        )
        # 5. Neck & head dip LAST (0.42s / 0.46s) and float up LAST (0.96s / 0.99s)!
        self.neck = C(
            (0.00, 0.0), (0.19, -5.5), (0.42, 14.0), (0.61, 16.0),
            (0.95, -1.6), (dur, 0.0, 'stop'),
        )
        self.head = C(
            (0.00, 0.0), (0.21, 5.2), (0.46, 9.5), (0.64, 11.8),
            (0.98, 1.4), (dur, 0.0, 'stop'),
        )
        # 6. Head cloche sweeps off brow in a curved hat-tip arc (0.22..0.78s) + tiny bounce settle!
        self.tip_x = C(
            (0.00, 0.0), (0.20, 0.0, 'stop'), (0.44, -17.0), (0.60, -20.0),
            (0.78, 0.0, 'hit'), (dur, 0.0),
        )
        self.tip_y = C(
            (0.00, 0.0), (0.20, 0.0, 'stop'), (0.36, 26.0), (0.56, 20.0),
            (0.78, 0.0, 'hit'), (0.85, 6.2), (0.91, 0.0, 'hit'), (dur, 0.0),
        )
        self.tip_r = C(
            (0.00, 0.0), (0.20, 0.0, 'stop'), (0.42, 23.0), (0.60, 27.0),
            (0.78, 0.0, 'hit'), (0.85, -4.5), (0.92, 0.0, 'hit'), (dur, 0.0),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        hat_settle = (
            shake(t, 0.78, 3.6, freq=12.0, decay=12.0)
            + 0.45 * shake(t, 0.91, 3.2, freq=14.0, decay=14.0)
        )

        body_dx = self.dx(t)
        body_dy = self.dy(t)
        hip_r = self.hip(t)
        torso_r = self.torso(t)
        bow_amt = clamp(torso_r / 28.0, -0.4, 1.1)

        _ik_stance(P, body_dx=body_dx, body_dy=body_dy, hip_r=hip_r)

        P.add(
            'torso',
            r=torso_r,
            shx=4.2 * max(0.0, bow_amt) - 1.6 * max(0.0, -bow_amt),
            sx=-0.018 * max(0.0, bow_amt) - 0.012 * max(0.0, -bow_amt),
            sy=0.020 * max(0.0, bow_amt) + 0.016 * max(0.0, -bow_amt),
        )
        P.add('neck', r=self.neck(t))
        P.add('head', r=self.head(t))
        P.add('head_cloche', x=self.tip_x(t), y=self.tip_y(t), r=self.tip_r(t) + hat_settle)

        al_sh = self.arm_l_sh(t)
        al_el = self.arm_l_el(t)
        P.add('arm_l_sh', r=al_sh, x=-10.0 * max(0.0, bow_amt))
        P.add('arm_l_el', r=al_el)
        el_world = hip_r + torso_r + al_sh + al_el
        # Keep gleaming silver platter DEAD-LEVEL horizontal throughout the entire deep bow!
        _pose_platter_wrist(P, el_world, target_platter_world_r=0.0, max_wrist_r=48.0)

        torso_w = hip_r + torso_r
        _pose_rear_arm(
            P,
            torso_world_r=torso_w,
            target_upper_world_delta=torso_w + self.rear_sh_loc(t),
            el_local_r=self.rear_el(t),
            sh_x=-3.0 * max(0.0, bow_amt),
            min_sh_local=-34.0,
            max_sh_local=28.0,
        )

        # Smooth mood redemption: crimson -> delighted golden glow -> warm courteous amber!
        calm_mix = ease_out(seg(t, 0.00, 0.26))
        gold_peak = bell(t, 0.50, 0.30)
        base_r = lerp(CRIMSON_RGB[0], AMBER_RGB[0], calm_mix)
        base_g = lerp(CRIMSON_RGB[1], AMBER_RGB[1], calm_mix)
        base_b = lerp(CRIMSON_RGB[2], AMBER_RGB[2], calm_mix)
        rgb = (
            lerp(base_r, GOLD_RGB[0], 0.74 * gold_peak),
            lerp(base_g, GOLD_RGB[1], 0.74 * gold_peak),
            lerp(base_b, GOLD_RGB[2], 0.74 * gold_peak),
        )

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.18))
        _apply_coastal_breeze(f, t, period=None, amp=1.0)
        _apply_mood_glows(
            f,
            eyes=0.72 + 0.28 * gold_peak,
            dial=0.68 + 0.32 * gold_peak,
            rgb=rgb,
        )
        return f


# ----------------------------------------------------------------------------- 5. alert (0.95s)
class Alert:
    """Explosive Outrage Shock Transform (0.95s, idle_loop(0) -> outraged_idle_loop(0)):
    Shock recoil (+28px back, compressing knees, chest snapping upright -14.5°, `head_cloche` launching
    +44px off bronze dome tilting -26° with steam jitter!) -> crisp aggressive lunge stomp into
    `outraged_idle_loop(0)` with staggered head glare & metallic double hat clatter-bounce!"""

    def __init__(self) -> None:
        dur = 0.95
        self.dur = dur
        # 1. Hips / body_root recoil & lunge stomp FIRST
        self.dx = C(
            (0.00, 0.0, 'go'), (0.13, 28.0, 'hit3'), (0.22, 31.0),
            (0.42, -26.0, 'hit3'), (0.50, -29.0), (0.74, _OUT_DX + 3.0),
            (dur, _OUT_DX, 'stop'),
        )
        self.dy = C(
            (0.00, _CALM_DY, 'go'), (0.14, -18.0, 'hit'), (0.24, -22.0),
            (0.42, -38.0, 'hit3'), (0.50, -41.5), (0.76, _OUT_DY + 2.5),
            (dur, _OUT_DY, 'stop'),
        )
        self.hip = C(
            (0.00, 0.0, 'go'), (0.13, -6.5, 'hit'), (0.22, -7.2),
            (0.42, 7.2, 'hit'), (0.51, 8.0), (0.76, _OUT_HIP_R - 0.8),
            (dur, _OUT_HIP_R, 'stop'),
        )
        # 2. Torso snaps +0.03s later
        self.torso = C(
            (0.00, 0.0, 'go'), (0.15, -14.5, 'hit3'), (0.25, -16.0),
            (0.45, 14.5, 'hit3'), (0.54, 16.0), (0.79, _OUT_TORSO_R - 1.4),
            (dur, _OUT_TORSO_R, 'stop'),
        )
        # 3. Neck & glaring head lag +0.05s / +0.08s
        self.neck = C(
            (0.00, 0.0, 'go'), (0.17, -13.5, 'hit'), (0.27, -14.5),
            (0.47, 15.0, 'hit'), (0.57, 16.5), (0.81, _OUT_NECK_R - 1.2),
            (dur, _OUT_NECK_R, 'stop'),
        )
        self.head = C(
            (0.00, 0.0, 'go'), (0.19, 15.0, 'hit'), (0.29, 16.5),
            (0.49, -16.5, 'hit'), (0.59, -18.0), (0.83, _OUT_HEAD_R + 1.5),
            (dur, _OUT_HEAD_R, 'stop'),
        )
        # 4. Signature +44px shock pop of silver head_cloche -> slam -> metallic double clatter-bounce!
        self.hcloche_y = C(
            (0.00, 0.0, 'go'), (0.16, 44.0), (0.28, 36.0),
            (0.44, _OUT_HCLOCHE_Y, 'hit3'), (0.52, 16.0), (0.60, _OUT_HCLOCHE_Y, 'hit'),
            (0.67, 8.5), (0.74, _OUT_HCLOCHE_Y, 'hit'), (dur, _OUT_HCLOCHE_Y),
        )
        self.hcloche_r = C(
            (0.00, 0.0, 'go'), (0.16, -26.0), (0.29, -18.0),
            (0.45, 11.0, 'hit'), (0.56, 0.5), (0.66, 7.5), (0.82, _OUT_HCLOCHE_R - 0.8),
            (dur, _OUT_HCLOCHE_R, 'stop'),
        )
        # 5. Front platter shoulder -> elbow drag/whip -> platter tilt!
        self.arm_sh = C(
            (0.00, 0.0, 'go'), (0.16, 18.0, 'hit'), (0.26, 20.0),
            (0.46, -26.0, 'hit'), (0.56, -28.0), (0.80, _OUT_ARM_L_SH + 2.0),
            (dur, _OUT_ARM_L_SH, 'stop'),
        )
        self.arm_el = C(
            (0.00, 0.0, 'go'), (0.19, 16.0, 'hit'), (0.30, 19.0),
            (0.49, -14.0, 'hit'), (0.59, -16.5), (0.83, _OUT_ARM_L_EL + 1.5),
            (dur, _OUT_ARM_L_EL, 'stop'),
        )
        self.plat_tilt = C(
            (0.00, 0.0), (0.18, -11.0, 'hit'), (0.48, 16.0, 'hit3'),
            (0.58, 17.5), (0.82, _OUT_PLATTER_TILT - 1.5), (dur, _OUT_PLATTER_TILT, 'stop'),
        )
        self.rear_sh_w = C(
            (0.00, 0.0), (0.17, -12.0), (0.27, -14.0),
            (0.48, 11.0), (0.59, 13.0), (0.82, 2.5), (dur, 4.0, 'stop'),
        )
        self.rear_el = C(
            (0.00, 0.0), (0.20, 12.0), (0.31, 14.0),
            (0.51, -16.0), (0.62, -18.0), (0.84, -8.5), (dur, -10.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        fl_x, fl_y, fl_r = step_profile(t, 0.22, 0.20, _OUT_FOOT_L, lift=36.0)
        fr_x, fr_y, fr_r = step_profile(t, 0.26, 0.17, _OUT_FOOT_R, lift=16.0)

        trem = window(t, 0.11, 0.17, 0.34, 0.42)
        stomp_shk = shake(t, 0.42, 1.0, freq=13.0, decay=8.5)
        hat_shk = shake(t, 0.60, 0.70, freq=15.0, decay=11.0)

        body_dx = self.dx(t) + 2.4 * stomp_shk + 1.9 * trem * buzz(t, 19.0, 0.3)
        body_dy = self.dy(t) - 2.8 * stomp_shk
        hip_r = self.hip(t)
        torso_r = self.torso(t) + 2.8 * stomp_shk + 1.5 * trem * buzz(t, 17.0, 1.1)

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(fl_x, fl_y),
            foot_r_off=(fr_x, fr_y),
            ankle_l_deg=fl_r,
            ankle_r_deg=fr_r,
        )

        shx = lerp(-3.8, _OUT_TORSO_SHX, smooth(seg(t, 0.22, 0.50))) * smooth(seg(t, 0.0, 0.14))
        P.add(
            'torso',
            r=torso_r,
            shx=shx,
            sx=-0.022 * bell(t, 0.16, 0.12) + 0.028 * bell(t, 0.44, 0.09),
            sy=0.026 * bell(t, 0.16, 0.12) - 0.024 * bell(t, 0.44, 0.09),
        )
        P.add('neck', r=self.neck(t) + 1.8 * stomp_shk)
        P.add('head', r=self.head(t) + 2.4 * stomp_shk + 1.8 * trem * buzz(t, 20.0, 0.8))
        P.add(
            'head_cloche',
            y=self.hcloche_y(t),
            r=self.hcloche_r(t) + 4.8 * stomp_shk + 3.2 * hat_shk + 4.2 * trem * buzz(t, 22.0, 1.9),
        )

        al_sh = self.arm_sh(t)
        al_el = self.arm_el(t)
        P.add('arm_l_sh', r=al_sh, x=8.0 * bell(t, 0.16, 0.12) - 7.0 * bell(t, 0.46, 0.14))
        P.add('arm_l_el', r=al_el)
        el_world = hip_r + torso_r + al_sh + al_el
        _pose_platter_wrist(P, el_world, target_platter_world_r=self.plat_tilt(t) + 2.6 * stomp_shk, max_wrist_r=38.0)
        P.add('tray_cloche', y=18.0 * bell(t, 0.17, 0.13), r=-12.0 * bell(t, 0.17, 0.13) + 3.4 * stomp_shk)

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=self.rear_sh_w(t),
            el_local_r=self.rear_el(t),
            sh_x=-2.0 * smooth(seg(t, 0.20, 0.48)),
            min_sh_local=-34.0,
            max_sh_local=28.0,
        )

        red_mix = ease_out(seg(t, 0.12, 0.34))
        rgb = (
            lerp(AMBER_RGB[0], CRIMSON_RGB[0], red_mix),
            lerp(AMBER_RGB[1], CRIMSON_RGB[1], red_mix),
            lerp(AMBER_RGB[2], CRIMSON_RGB[2], red_mix),
        )
        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.18))
        _apply_mood_glows(
            f,
            eyes=0.64 + 0.36 * red_mix,
            dial=0.60 + 0.40 * red_mix,
            rgb=rgb,
        )
        return f


# ----------------------------------------------------------------------------- 6. cast (1.30s, hit @ 0.58s)
class Cast:
    """SCALDING OUTRAGE (差评掀桌, 1.30s, hit @ 0.58s):
    - Living building coil (0.00..0.38s): continuously sinking knees & coiling torso (-10° -> -18°)
      while rear teapot arm lifts higher & cocks back (+22° -> +36°) and head_cloche visibly rattles!
    - True successive whip (0.38..0.76s): foot stomp/hips land FIRST (0.52s) -> torso lashes (0.56s) ->
      arm_r_sh whips across waist (-50° @ 0.56s) -> arm_r_el DRAGS (+24° @ 0.48s) then SNAPS (-24° @ 0.59s) ->
      teapot blasts horizontal `tea_splash` CLEAR below his face & clear of his coat ->
      living follow-through arc (0.59..0.76s, zero concrete freeze!) -> fluid two-stage step-back recovery!"""

    def __init__(self) -> None:
        dur = 1.30
        self.dur = dur
        # 1. Hips & stomp land FIRST (0.52s) then glide into living follow-through (0.68s)!
        self.dx = C(
            (0.00, _OUT_DX), (0.18, 18.0), (0.37, 30.0),
            (0.52, -58.0, 'hit3'), (0.68, -66.0), (0.86, -54.0),
            (1.14, _OUT_DX + 4.0), (dur, _OUT_DX, 'stop'),
        )
        self.dy = C(
            (0.00, _OUT_DY), (0.16, -21.0), (0.37, -30.0),
            (0.52, -41.0, 'hit3'), (0.66, -46.5), (0.86, -34.0),
            (1.15, _OUT_DY + 2.5), (dur, _OUT_DY, 'stop'),
        )
        self.hip = C(
            (0.00, _OUT_HIP_R), (0.18, -5.5), (0.36, -9.5),
            (0.52, 7.5, 'hit3'), (0.66, 8.8), (0.88, 5.5),
            (1.15, _OUT_HIP_R - 0.8), (dur, _OUT_HIP_R, 'stop'),
        )
        # 2. Torso coils continuously (-9° -> -14.8° local, -24.3° world!) then lashes forward (+0.04s after hips)!
        self.torso = C(
            (0.00, _OUT_TORSO_R), (0.20, -9.0), (0.38, -14.8),
            (0.56, 17.5, 'hit3'), (0.70, 21.0), (0.90, 12.5),
            (1.17, _OUT_TORSO_R - 1.6), (dur, _OUT_TORSO_R, 'stop'),
        )
        self.shx = C(
            (0.00, _OUT_TORSO_SHX), (0.20, -2.2), (0.38, -3.4),
            (0.56, 4.8, 'hit3'), (0.70, 5.6), (0.92, 3.2),
            (dur, _OUT_TORSO_SHX, 'stop'),
        )
        # 3. Neck & head lag torso (+0.03s / +0.05s)
        self.neck = C(
            (0.00, _OUT_NECK_R), (0.22, -7.0), (0.40, -13.0),
            (0.59, 16.5, 'hit'), (0.73, 18.5), (0.94, 11.5),
            (1.19, _OUT_NECK_R - 1.2), (dur, _OUT_NECK_R, 'stop'),
        )
        self.head = C(
            (0.00, _OUT_HEAD_R), (0.24, 4.5), (0.42, 9.0),
            (0.61, -18.0, 'hit'), (0.75, -20.5), (0.96, -13.0),
            (1.21, _OUT_HEAD_R + 1.5), (dur, _OUT_HEAD_R, 'stop'),
        )
        # 4. Front platter pulls into agile guard out of the way of foreground teapot whip!
        self.arm_l_sh = C(
            (0.00, _OUT_ARM_L_SH), (0.20, 12.0), (0.39, 19.0),
            (0.57, -23.0, 'hit3'), (0.72, -26.5), (0.92, -17.0),
            (1.18, _OUT_ARM_L_SH + 2.0), (dur, _OUT_ARM_L_SH, 'stop'),
        )
        self.arm_l_el = C(
            (0.00, _OUT_ARM_L_EL), (0.23, 12.0), (0.42, 20.0),
            (0.60, 4.0, 'hit'), (0.75, 1.0), (0.95, -4.0),
            (1.20, _OUT_ARM_L_EL + 1.5), (dur, _OUT_ARM_L_EL, 'stop'),
        )
        # 5. Foreground teapot whip-chain:
        #    Shoulder continuously cocks high (+22° -> +35° @ 0.37s), whips across waist (-50° @ 0.55s -> -54° follow-through)!
        #    Elbow DRAGS behind (+20° @ 0.46s) then SNAPS forward (-24° @ 0.575s -> -28° follow-through) CLEAR below face!
        self.arm_r_sh_w = C(
            (0.00, 4.0), (0.20, 22.0), (0.37, 35.0),
            (0.55, -50.0, 'hit3'), (0.69, -54.0), (0.94, -18.0),
            (1.18, 6.5), (dur, 4.0, 'stop'),
        )
        self.arm_r_el = C(
            (0.00, -10.0), (0.22, 14.0), (0.39, 22.0), (0.46, 20.0),
            (0.575, -24.0, 'hit3'), (0.70, -28.0), (0.96, -15.0),
            (1.20, -8.5), (dur, -10.0, 'stop'),
        )
        # Active wrist-grip pour snap: counters whip inertia at 0.56..0.61s so spout aims razor-horizontal (+6..+14°),
        # then tapers gracefully as gravity-pendulum catches up!
        self.pour = C(
            (0.00, 0.0), (0.43, 0.0, 'stop'), (0.55, 1.05), (0.58, 1.12),
            (0.64, 0.72), (0.73, 0.30), (0.96, 0.0), (dur, 0.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        s1_x, s1_y, s1_r = step_profile(t, 0.36, 0.16, -46.0, lift=38.0)
        s2_x, s2_y, s2_r = step_profile(t, 0.86, 0.24, 46.0, lift=24.0)

        coil = window(t, 0.14, 0.24, 0.36, 0.42)
        hit_shk = shake(t, 0.58, 1.0, freq=12.5, decay=7.0)

        body_dx = self.dx(t) + 2.0 * coil * buzz(t, 19.0, 0.5) + 3.2 * hit_shk
        body_dy = self.dy(t) + 1.5 * coil * buzz(t, 17.0, 1.6) - 2.8 * hit_shk
        hip_r = self.hip(t)
        torso_r = self.torso(t) + 1.5 * coil * buzz(t, 16.0, 2.2) + 3.2 * hit_shk

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(_OUT_FOOT_L + s1_x + s2_x, max(s1_y, s2_y)),
            foot_r_off=(_OUT_FOOT_R, 0.0),
            ankle_l_deg=s1_r + s2_r,
            ankle_r_deg=0.0,
        )

        P.add(
            'torso',
            r=torso_r,
            sx=-0.026 * coil + 0.034 * bell(t, 0.58, 0.09),
            sy=0.030 * coil - 0.030 * bell(t, 0.58, 0.09),
            shx=self.shx(t),
        )
        P.add('neck', r=self.neck(t) + 2.0 * hit_shk)
        P.add('head', r=self.head(t) + 1.8 * coil * buzz(t, 18.0, 0.9) + 3.0 * hit_shk)
        # Head cloche visibly rattles during building steam coil & pops on whip slam!
        P.add(
            'head_cloche',
            y=_OUT_HCLOCHE_Y + 12.0 * coil * (0.50 + 0.50 * abs(buzz(t, 22.0, 0.3))) + 16.0 * bell(t, 0.62, 0.14),
            r=_OUT_HCLOCHE_R - 10.0 * coil + 5.2 * coil * buzz(t, 21.0, 1.5) + 6.4 * hit_shk,
        )

        al_sh = self.arm_l_sh(t) + 1.6 * coil * buzz(t, 18.0, 1.2)
        al_el = self.arm_l_el(t)
        P.add('arm_l_sh', r=al_sh, x=8.0 * coil - 14.0 * bell(t, 0.60, 0.18))
        P.add('arm_l_el', r=al_el)
        el_world = hip_r + torso_r + al_sh + al_el
        _pose_platter_wrist(
            P, el_world,
            target_platter_world_r=_OUT_PLATTER_TILT + 16.0 * bell(t, 0.60, 0.17) + 4.0 * hit_shk,
            max_wrist_r=38.0,
        )
        fl_open = bell(t, 0.60, 0.19)
        P.add(
            'tray_cloche',
            x=11.0 * fl_open,
            y=40.0 * fl_open + 3.5 * coil * abs(buzz(t, 20.0, 0.7)),
            r=-30.0 * fl_open + 4.5 * hit_shk,
        )

        forearm_w = _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=self.arm_r_sh_w(t),
            el_local_r=self.arm_r_el(t),
            sh_x=-3.0 * coil - 5.0 * bell(t, 0.58, 0.18),
            min_sh_local=-106.0,
            max_sh_local=68.0,
            min_el_local=-48.0,
            max_el_local=32.0,
        )
        pour = max(0.0, self.pour(t))
        P.add('teapot', r=(-forearm_w + 34.0) * pour)

        # Scorching horizontal tea_splash erupting forward-left CLEAR below his face & clear of his coat!
        tea_a = window(t, 0.52, 0.565, 0.69, 0.80)
        tea_u = seg(t, 0.52, 0.80)
        P.add(
            'tea_splash',
            x=-52.0 * tea_u,
            y=6.0 * math.sin(tea_u * math.pi),
            r=lerp(-4.0, 10.0, tea_u),
            sx=-0.04 + 0.74 * ease_out(seg(t, 0.52, 0.61)),
            sy=-0.08 + 0.42 * bell(t, 0.60, 0.12),
        )
        st_a = bell(t, 0.60, 0.17) * 0.74
        P.add('steam_puff', y=20.0 * seg(t, 0.45, 0.77), s=-0.12 + 0.26 * st_a)

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.20))
        _apply_coastal_breeze(f, t, period=None, amp=0.55)
        _apply_mood_glows(
            f,
            eyes=0.92 + 0.08 * max(coil, tea_a),
            dial=0.92 + 0.08 * max(coil, tea_a),
            rgb=CRIMSON_RGB,
        )
        sr = f.extra.setdefault('slot_rgba', {})
        sr['tea_splash'] = (TEA_SCALD_RGB[0], TEA_SCALD_RGB[1], TEA_SCALD_RGB[2], clamp(tea_a))
        sr['steam_puff'] = (STEAM_HOT_RGB[0], STEAM_HOT_RGB[1], STEAM_HOT_RGB[2], clamp(st_a))
        return f


# ----------------------------------------------------------------------------- 7. attack (1.20s, hit @ 0.52s)
class Attack:
    """PRESENT THE BILL / HEAVY PLATTER CLEAVE (呈上账单, 1.20s, hit @ 0.52s):
    - Living rising overhead hoist (0.00..0.34s): platter soaring continuously to -60° overhead,
      rear teapot dropping as heavy counterweight!
    - Heavy front-boot stomp -> cascading hips (0.49s) -> torso (0.52s, squash sx+0.04/sy-0.04!) ->
      shoulder (0.51s) -> elbow drag-then-snap cleave (0.53s) with bright silver crescent `platter_slash` ->
      `tray_cloche` hopping +18px off platter from impact inertia & clanging back down @ 0.66s ->
      weighty effortful staggered uncurl back to stance!"""

    def __init__(self) -> None:
        dur = 1.20
        self.dur = dur
        # 1. Hips & stomp land FIRST (0.49s) -> deep living squat absorption (0.62s) -> weighty uncurl!
        self.dx = C(
            (0.00, _OUT_DX), (0.17, 18.0), (0.33, 32.0),
            (0.49, -62.0, 'hit3'), (0.62, -68.0), (0.78, -54.0),
            (1.06, _OUT_DX + 4.0), (dur, _OUT_DX, 'stop'),
        )
        self.dy = C(
            (0.00, _OUT_DY), (0.17, -15.5), (0.33, -12.0),
            (0.49, -43.0, 'hit3'), (0.62, -48.5), (0.80, -35.0),
            (1.06, _OUT_DY + 2.5), (dur, _OUT_DY, 'stop'),
        )
        self.hip = C(
            (0.00, _OUT_HIP_R), (0.18, -4.5), (0.32, -7.4),
            (0.50, 8.0, 'hit3'), (0.62, 9.2), (0.82, 5.5),
            (1.07, _OUT_HIP_R - 0.8), (dur, _OUT_HIP_R, 'stop'),
        )
        # 2. Torso lags +0.03s behind hips
        self.torso = C(
            (0.00, _OUT_TORSO_R), (0.19, -9.0), (0.34, -15.8),
            (0.52, 19.0, 'hit3'), (0.65, 22.0), (0.84, 12.5),
            (1.09, _OUT_TORSO_R - 1.6), (dur, _OUT_TORSO_R, 'stop'),
        )
        self.shx = C(
            (0.00, _OUT_TORSO_SHX), (0.19, -2.4), (0.34, -4.2),
            (0.52, 5.2, 'hit3'), (0.65, 6.0), (0.86, 3.0),
            (dur, _OUT_TORSO_SHX, 'stop'),
        )
        # 3. Neck & head lag torso (+0.03s / +0.05s)
        self.neck = C(
            (0.00, _OUT_NECK_R), (0.21, -7.5), (0.36, -13.0),
            (0.54, 17.5, 'hit'), (0.67, 19.5), (0.88, 11.0),
            (1.11, _OUT_NECK_R - 1.2), (dur, _OUT_NECK_R, 'stop'),
        )
        self.head = C(
            (0.00, _OUT_HEAD_R), (0.23, 4.5), (0.38, 8.5),
            (0.56, -19.0, 'hit'), (0.69, -21.5), (0.90, -13.0),
            (1.13, _OUT_HEAD_R + 1.5), (dur, _OUT_HEAD_R, 'stop'),
        )
        # 4. Overhead platter cleave cascade: shoulder soars continuously to -60° -> cleaves down!
        #    Elbow drags high (+32° @ 0.43s) then snaps hard down through contact (0.53s -> 0.64s)!
        self.arm_sh = C(
            (0.00, _OUT_ARM_L_SH), (0.18, -42.0), (0.35, -60.0),
            (0.51, -16.0, 'hit3'), (0.63, -11.0), (0.84, -20.0),
            (1.10, _OUT_ARM_L_SH - 2.2), (dur, _OUT_ARM_L_SH, 'stop'),
        )
        self.arm_sh_x = C(
            (0.00, 0.0), (0.18, -4.0), (0.35, -7.0),
            (0.51, -17.0, 'hit3'), (0.63, -19.0), (0.88, -6.0),
            (dur, 0.0, 'stop'),
        )
        self.arm_el = C(
            (0.00, _OUT_ARM_L_EL), (0.20, 18.0), (0.37, 32.0), (0.43, 30.0),
            (0.53, 16.0, 'hit3'), (0.65, 9.0), (0.88, -2.0),
            (1.12, _OUT_ARM_L_EL - 1.8), (dur, _OUT_ARM_L_EL, 'stop'),
        )
        self.plat_world = C(
            (0.00, _OUT_PLATTER_TILT), (0.21, -13.0), (0.38, -21.0),
            (0.52, 26.0, 'hit3'), (0.63, 30.0), (0.86, 13.0),
            (1.12, _OUT_PLATTER_TILT - 1.5), (dur, _OUT_PLATTER_TILT, 'stop'),
        )
        # 5. Tray cloche hops +18px off platter from cleave impact inertia & clangs back down @ 0.66s!
        self.tcloche_y = C(
            (0.00, 0.0), (0.50, 0.0, 'stop'), (0.58, 18.0),
            (0.66, 0.0, 'hit3'), (0.72, 4.5), (0.77, 0.0, 'hit'), (dur, 0.0),
        )
        self.tcloche_r = C(
            (0.00, 0.0), (0.50, 0.0, 'stop'), (0.58, -16.0),
            (0.66, 3.0, 'hit'), (0.73, -3.5), (0.80, 0.0), (dur, 0.0),
        )
        # 6. Rear teapot drops low as heavy counterweight during hoist, swings UP-BACK on cleave!
        self.rear_sh_w = C(
            (0.00, 4.0), (0.19, -8.0), (0.36, -14.0),
            (0.55, 22.0), (0.68, 25.0), (0.92, 9.0),
            (1.12, 2.5), (dur, 4.0, 'stop'),
        )
        self.rear_el = C(
            (0.00, -10.0), (0.22, 8.0), (0.39, 15.0),
            (0.58, 12.0), (0.71, 16.0), (0.95, -4.0),
            (1.14, -11.5), (dur, -10.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        s1_x, s1_y, s1_r = step_profile(t, 0.32, 0.16, -50.0, lift=42.0)
        s2_x, s2_y, s2_r = step_profile(t, 0.78, 0.25, 50.0, lift=24.0)

        coil = window(t, 0.15, 0.24, 0.33, 0.38)
        hit_shk = shake(t, 0.52, 1.0, freq=12.5, decay=6.6)
        clang_shk = shake(t, 0.66, 0.75, freq=16.0, decay=13.0)

        body_dx = self.dx(t) + 1.5 * coil * buzz(t, 18.0, 0.4) + 3.6 * hit_shk
        body_dy = self.dy(t) + 1.2 * coil * buzz(t, 16.0, 1.5) - 3.2 * hit_shk
        hip_r = self.hip(t)
        torso_r = self.torso(t) + 1.1 * coil * buzz(t, 15.0, 2.0) + 3.6 * hit_shk

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(_OUT_FOOT_L + s1_x + s2_x, max(s1_y, s2_y)),
            foot_r_off=(_OUT_FOOT_R, 0.0),
            ankle_l_deg=s1_r + s2_r,
            ankle_r_deg=0.0,
        )

        # Heavy cleave squash compression (sx +0.04, sy -0.04) at 0.52s!
        P.add(
            'torso',
            r=torso_r,
            sx=-0.026 * coil + 0.040 * bell(t, 0.52, 0.085),
            sy=0.032 * coil - 0.040 * bell(t, 0.52, 0.085),
            shx=self.shx(t),
        )
        P.add('neck', r=self.neck(t) + 2.0 * hit_shk)
        P.add('head', r=self.head(t) + 1.4 * coil * buzz(t, 17.0, 0.9) + 3.2 * hit_shk)
        P.add(
            'head_cloche',
            y=_OUT_HCLOCHE_Y + 11.0 * bell(t, 0.57, 0.13),
            r=_OUT_HCLOCHE_R - 11.0 * coil + 9.5 * bell(t, 0.56, 0.14) + 6.5 * hit_shk,
        )

        al_sh = self.arm_sh(t) + 1.4 * coil * buzz(t, 19.0, 1.2)
        al_el = self.arm_el(t)
        P.add('arm_l_sh', r=al_sh, x=self.arm_sh_x(t))
        P.add('arm_l_el', r=al_el)
        el_world = hip_r + torso_r + al_sh + al_el
        _pose_platter_wrist(
            P, el_world,
            target_platter_world_r=self.plat_world(t) + 4.5 * hit_shk + 1.8 * clang_shk,
            max_wrist_r=40.0,
        )
        P.add('tray_cloche', y=self.tcloche_y(t), r=self.tcloche_r(t) + 4.5 * hit_shk + 3.8 * clang_shk)

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=self.rear_sh_w(t),
            el_local_r=self.rear_el(t),
            sh_x=-3.5 * coil - 2.0,
            min_sh_local=-36.0,
            max_sh_local=28.0,
        )

        # Bright silver-gold Mega Crit crescent slash arc cleaving down at 0.52s!
        sl_a = bell(t, 0.52, 0.095)
        sl_rot = lerp(-38.0, 38.0, seg(t, 0.43, 0.61))
        P.add('platter_slash', s=0.08 + 0.36 * sl_a, r=sl_rot)

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.20))
        _apply_coastal_breeze(f, t, period=None, amp=0.55)
        _apply_mood_glows(
            f,
            eyes=0.92 + 0.08 * max(coil, sl_a),
            dial=0.90 + 0.10 * max(coil, sl_a),
            rgb=CRIMSON_RGB,
        )
        f.extra.setdefault('slot_rgba', {})['platter_slash'] = (
            SLASH_SILVER_RGB[0], SLASH_SILVER_RGB[1], SLASH_SILVER_RGB[2], clamp(sl_a),
        )
        return f


# ----------------------------------------------------------------------------- 8. multi_attack (1.30s, hit @ 0.36s, 0.72s)
class MultiAttack:
    """TEA REFILL / CARTLESS TEA WHIP (添茶蓄势, 1.30s, hits @ 0.36s, 0.72s):
    Continuous, rhythmic 1-2 fluid dance combo with ZERO dead pause between hits!
    - Hit 1 (0.36s): snappy forward step + sweeping shoulder->elbow->wrist horizontal platter jab (`platter_slash`)
      while rear teapot arm SIMULTANEOUSLY counter-swings UP-BACK (+34°+) loading Hit 2!
    - Seamless dance pivot -> Hit 2 (0.72s): deeper stomp + foreground teapot whip-chain blasting horizontal
      `tea_splash` CLEAR below his face & coat while platter sweeps smoothly back to hip guard -> flowing recovery!"""

    def __init__(self) -> None:
        dur = 1.30
        self.dur = dur
        # 1. Continuous rhythmic 1-2 footwork & hip drive (NO dead pause!)
        self.dx = C(
            (0.00, _OUT_DX), (0.16, 12.0), (0.33, -44.0, 'hit3'), (0.42, -48.0),
            (0.54, -2.0), (0.69, -60.0, 'hit3'), (0.81, -66.0), (0.96, -54.0),
            (1.16, _OUT_DX + 3.5), (dur, _OUT_DX, 'stop'),
        )
        self.dy = C(
            (0.00, _OUT_DY), (0.16, -20.0), (0.33, -33.0, 'hit3'), (0.42, -35.5),
            (0.54, -20.0), (0.69, -41.0, 'hit3'), (0.81, -46.5), (0.96, -34.0),
            (1.16, _OUT_DY + 2.0), (dur, _OUT_DY, 'stop'),
        )
        self.hip = C(
            (0.00, _OUT_HIP_R), (0.16, -4.0), (0.33, 6.6, 'hit'), (0.42, 7.2),
            (0.54, -5.5), (0.69, 8.0, 'hit3'), (0.81, 9.0), (0.98, 5.5),
            (1.17, _OUT_HIP_R - 0.8), (dur, _OUT_HIP_R, 'stop'),
        )
        # 2. Torso torques cleanly +0.03s behind hips
        self.torso = C(
            (0.00, _OUT_TORSO_R), (0.18, -8.0), (0.35, 13.5, 'hit3'), (0.44, 15.0),
            (0.56, -11.5), (0.71, 18.5, 'hit3'), (0.83, 21.0), (1.00, 12.0),
            (1.18, _OUT_TORSO_R - 1.5), (dur, _OUT_TORSO_R, 'stop'),
        )
        self.shx = C(
            (0.00, _OUT_TORSO_SHX), (0.18, -2.8), (0.35, 4.2, 'hit'), (0.44, 4.6),
            (0.56, -3.6), (0.71, 5.0, 'hit3'), (0.83, 5.8), (1.02, 2.8),
            (dur, _OUT_TORSO_SHX, 'stop'),
        )
        # 3. Neck & head lag torso
        self.neck = C(
            (0.00, _OUT_NECK_R), (0.20, -5.5), (0.37, 13.5, 'hit'), (0.46, 14.5),
            (0.58, -8.5), (0.73, 17.0, 'hit'), (0.86, 18.5), (1.04, 11.0),
            (1.20, _OUT_NECK_R - 1.0), (dur, _OUT_NECK_R, 'stop'),
        )
        self.head = C(
            (0.00, _OUT_HEAD_R), (0.21, 3.5), (0.39, -15.5, 'hit'), (0.48, -16.5),
            (0.60, 5.5), (0.75, -19.0, 'hit'), (0.88, -20.5), (1.06, -12.5),
            (1.22, _OUT_HEAD_R + 1.5), (dur, _OUT_HEAD_R, 'stop'),
        )
        # 4. Hit 1: cascading platter jab (shoulder 0.35s, elbow drags inward then whips straight out 0.37s!)
        #    -> flows seamlessly back to agile hip guard during Hit 2!
        self.arm_l_sh = C(
            (0.00, _OUT_ARM_L_SH), (0.17, 16.0), (0.35, -48.0, 'hit3'), (0.43, -51.5),
            (0.57, 14.0), (0.72, -19.0), (0.85, -22.5), (1.04, -14.0),
            (1.19, _OUT_ARM_L_SH + 1.8), (dur, _OUT_ARM_L_SH, 'stop'),
        )
        self.arm_l_el = C(
            (0.00, _OUT_ARM_L_EL), (0.19, 14.0), (0.26, 12.0),
            (0.37, 18.0, 'hit3'), (0.45, 22.0), (0.59, 10.0),
            (0.75, 2.5), (0.89, -1.5), (1.21, _OUT_ARM_L_EL + 1.5), (dur, _OUT_ARM_L_EL, 'stop'),
        )
        # 5. Hit 2: rear teapot arm SIMULTANEOUSLY counter-swings UP-BACK during Hit 1 (+24° @ 0.36s -> +35° @ 0.53s!)
        #    -> whips cleanly across waist (-50° @ 0.69s -> -54° follow-through) with elbow drag-then-snap @ 0.715s!
        self.arm_r_sh_w = C(
            (0.00, 4.0), (0.20, 12.0), (0.36, 24.0), (0.53, 35.0),
            (0.69, -50.0, 'hit3'), (0.82, -54.0), (1.06, -14.0),
            (1.20, 6.2), (dur, 4.0, 'stop'),
        )
        self.arm_r_el = C(
            (0.00, -10.0), (0.24, 2.0), (0.40, 14.0), (0.55, 22.0), (0.61, 20.0),
            (0.715, -24.0, 'hit3'), (0.84, -28.0), (1.08, -14.0),
            (1.22, -8.5), (dur, -10.0, 'stop'),
        )
        self.pour = C(
            (0.00, 0.0), (0.57, 0.0, 'stop'), (0.69, 1.05), (0.72, 1.12),
            (0.78, 0.72), (0.87, 0.30), (1.08, 0.0), (dur, 0.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        s1_x, s1_y, s1_r = step_profile(t, 0.16, 0.17, -28.0, lift=28.0)
        s2_x, s2_y, s2_r = step_profile(t, 0.54, 0.15, -24.0, lift=36.0)
        s3_x, s3_y, s3_r = step_profile(t, 0.92, 0.24, 52.0, lift=24.0)

        shk1 = shake(t, 0.36, 0.78, freq=14.0, decay=9.5)
        shk2 = shake(t, 0.72, 1.05, freq=12.5, decay=7.0)
        shk = shk1 + shk2

        body_dx = self.dx(t) + 2.8 * shk
        body_dy = self.dy(t) - 2.6 * shk
        hip_r = self.hip(t)
        torso_r = self.torso(t) + 3.0 * shk

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(_OUT_FOOT_L + s1_x + s2_x + s3_x, max(s1_y, s2_y, s3_y)),
            foot_r_off=(_OUT_FOOT_R, 0.0),
            ankle_l_deg=s1_r + s2_r + s3_r,
            ankle_r_deg=0.0,
        )

        P.add(
            'torso',
            r=torso_r,
            shx=self.shx(t),
            sx=0.026 * bell(t, 0.36, 0.065) + 0.032 * bell(t, 0.72, 0.075),
            sy=-0.022 * bell(t, 0.36, 0.065) - 0.028 * bell(t, 0.72, 0.075),
        )
        P.add('neck', r=self.neck(t) + 1.6 * shk)
        P.add('head', r=self.head(t) + 2.8 * shk)
        P.add(
            'head_cloche',
            r=_OUT_HCLOCHE_R + 6.5 * bell(t, 0.39, 0.11) + 9.5 * bell(t, 0.75, 0.14) + 5.8 * shk2,
            y=_OUT_HCLOCHE_Y + 7.0 * bell(t, 0.55, 0.10) + 12.0 * bell(t, 0.75, 0.13),
        )

        al_sh = self.arm_l_sh(t)
        al_el = self.arm_l_el(t)
        P.add('arm_l_sh', r=al_sh, x=-14.0 * bell(t, 0.37, 0.12) + 8.0 * bell(t, 0.56, 0.11))
        P.add('arm_l_el', r=al_el)
        el_world = hip_r + torso_r + al_sh + al_el
        _pose_platter_wrist(
            P, el_world,
            target_platter_world_r=_OUT_PLATTER_TILT + 13.0 * bell(t, 0.37, 0.11) + 3.5 * shk,
            max_wrist_r=38.0,
        )
        P.add('tray_cloche', y=8.0 * bell(t, 0.38, 0.09), r=-7.5 * bell(t, 0.38, 0.09) + 3.8 * shk1)

        forearm_w = _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=self.arm_r_sh_w(t),
            el_local_r=self.arm_r_el(t),
            sh_x=-3.0 * bell(t, 0.54, 0.12) - 5.0 * bell(t, 0.72, 0.16),
            min_sh_local=-106.0,
            max_sh_local=68.0,
            min_el_local=-48.0,
            max_el_local=32.0,
        )
        pour = max(0.0, self.pour(t))
        P.add('teapot', r=(-forearm_w + 34.0) * pour)

        # Hit 1 VFX: crisp horizontal platter_slash @ 0.36s
        sl_a = bell(t, 0.36, 0.085)
        P.add('platter_slash', s=-0.02 + 0.32 * sl_a, r=lerp(-26.0, 28.0, seg(t, 0.27, 0.45)))

        # Hit 2 VFX: scalding tea_splash erupting horizontally forward-left CLEAR below face & coat @ 0.72s!
        tea_a = window(t, 0.66, 0.705, 0.83, 0.94)
        tea_u = seg(t, 0.66, 0.94)
        P.add(
            'tea_splash',
            x=-52.0 * tea_u,
            y=6.0 * math.sin(tea_u * math.pi),
            r=lerp(-4.0, 10.0, tea_u),
            sx=-0.04 + 0.74 * ease_out(seg(t, 0.66, 0.75)),
            sy=-0.08 + 0.42 * bell(t, 0.74, 0.12),
        )

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.20))
        _apply_coastal_breeze(f, t, period=None, amp=0.55)
        _apply_mood_glows(
            f,
            eyes=0.92 + 0.08 * max(sl_a, tea_a),
            dial=0.90 + 0.10 * max(sl_a, tea_a),
            rgb=CRIMSON_RGB,
        )
        sr = f.extra.setdefault('slot_rgba', {})
        sr['platter_slash'] = (SLASH_SILVER_RGB[0], SLASH_SILVER_RGB[1], SLASH_SILVER_RGB[2], clamp(sl_a))
        sr['tea_splash'] = (TEA_SCALD_RGB[0], TEA_SCALD_RGB[1], TEA_SCALD_RGB[2], clamp(tea_a))
        return f


# ----------------------------------------------------------------------------- 9. power_up (1.15s)
class PowerUp:
    """Proud Staggered Maitre-d' Flourish (1.15s):
    Deep knee brace -> cascading hips -> grand chest swell -> front platter hoist (elbow drags then lifts) ->
    grand theatrical `tray_cloche` lift (+76px, -46°) with billowing golden steam & blazing oven dial ->
    crisp double-click metallic cloche close & elastic staggered settle!"""

    def __init__(self) -> None:
        dur = 1.15
        self.dur = dur
        # 1. Hips & knees brace deep then launch tall FIRST!
        self.dx = C(
            (0.00, _OUT_DX), (0.19, -22.0), (0.39, -1.0), (0.64, 2.0),
            (0.98, _OUT_DX - 2.5), (dur, _OUT_DX, 'stop'),
        )
        self.dy = C(
            (0.00, _OUT_DY), (0.19, -38.5), (0.39, -10.5), (0.64, -8.5),
            (0.98, _OUT_DY - 2.5), (dur, _OUT_DY, 'stop'),
        )
        self.hip = C(
            (0.00, _OUT_HIP_R), (0.19, 6.5), (0.39, -2.5), (0.64, -3.2),
            (0.99, _OUT_HIP_R + 0.9), (dur, _OUT_HIP_R, 'stop'),
        )
        # 2. Torso swells proudly +0.04s later
        self.torso = C(
            (0.00, _OUT_TORSO_R), (0.22, 13.5), (0.43, -8.5), (0.67, -10.5),
            (1.02, _OUT_TORSO_R + 1.6), (dur, _OUT_TORSO_R, 'stop'),
        )
        # 3. Neck & head lift proudly (+0.06s / +0.09s)
        self.neck = C(
            (0.00, _OUT_NECK_R), (0.24, 13.5), (0.46, -4.5), (0.70, -6.0),
            (1.04, _OUT_NECK_R + 1.2), (dur, _OUT_NECK_R, 'stop'),
        )
        self.head = C(
            (0.00, _OUT_HEAD_R), (0.26, -15.5), (0.49, 2.5), (0.73, 4.5),
            (1.06, _OUT_HEAD_R - 1.5), (dur, _OUT_HEAD_R, 'stop'),
        )
        # 4. Platter hoist cascade: shoulder (+0.06s), elbow drags low then opens high (+0.10s)!
        self.arm_l_sh = C(
            (0.00, _OUT_ARM_L_SH), (0.23, 5.0), (0.45, -48.0), (0.68, -51.5),
            (1.03, _OUT_ARM_L_SH + 2.2), (dur, _OUT_ARM_L_SH, 'stop'),
        )
        self.arm_l_el = C(
            (0.00, _OUT_ARM_L_EL), (0.26, -14.0), (0.49, 18.0), (0.71, 22.0),
            (1.05, _OUT_ARM_L_EL - 1.8), (dur, _OUT_ARM_L_EL, 'stop'),
        )
        # 5. Grand theatrical tray_cloche lift (+76px, -46°) -> living float -> crisp double-click close!
        self.cloche = C(
            (0.00, 0.0), (0.22, 0.0, 'stop'), (0.46, 0.96), (0.68, 1.04),
            (0.84, 0.72), (0.94, 0.0, 'hit'), (1.00, 0.11), (1.06, 0.0, 'hit'), (dur, 0.0),
        )
        # 6. Rear teapot arm sweeps proudly high lagging torso
        self.rear_sh_w = C(
            (0.00, 4.0), (0.23, -6.0), (0.47, 14.0), (0.70, 17.0),
            (1.04, 2.5), (dur, 4.0, 'stop'),
        )
        self.rear_el = C(
            (0.00, -10.0), (0.26, 4.0), (0.51, -28.0), (0.73, -32.0),
            (1.06, -8.0), (dur, -10.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        surge = window(t, 0.24, 0.44, 0.72, 0.98)
        cl = max(0.0, self.cloche(t))
        thrum = buzz(t, 15.0, 0.5) * surge
        close_shk = (
            shake(t, 0.94, 0.85, freq=14.5, decay=12.5)
            + 0.45 * shake(t, 1.06, 0.85, freq=16.5, decay=15.0)
        )

        body_dx = self.dx(t)
        body_dy = self.dy(t)
        hip_r = self.hip(t)
        torso_r = self.torso(t) + 1.1 * thrum + 1.4 * close_shk

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(_OUT_FOOT_L, 0.0),
            foot_r_off=(_OUT_FOOT_R, 0.0),
        )

        brace = bell(t, 0.21, 0.14)
        P.add(
            'torso',
            r=torso_r,
            sx=0.022 * brace - 0.026 * surge,
            sy=-0.020 * brace + 0.036 * surge,
            shx=_OUT_TORSO_SHX + 2.2 * brace - 3.6 * surge,
        )
        P.add('neck', r=self.neck(t))
        P.add('head', r=self.head(t))
        P.add(
            'head_cloche',
            r=_OUT_HCLOCHE_R - 7.5 * surge + 4.2 * shake(t, 0.44, 1.0, 10.5, 8.5),
            y=_OUT_HCLOCHE_Y + 12.0 * bell(t, 0.48, 0.14),
        )

        al_sh = self.arm_l_sh(t)
        al_el = self.arm_l_el(t)
        P.add('arm_l_sh', r=al_sh, x=-9.0 * surge + 4.0 * brace)
        P.add('arm_l_el', r=al_el)
        el_world = hip_r + torso_r + al_sh + al_el
        _pose_platter_wrist(
            P, el_world,
            target_platter_world_r=lerp(_OUT_PLATTER_TILT, -2.0, surge) + 2.2 * close_shk,
            max_wrist_r=40.0,
        )

        P.add('tray_cloche', x=17.0 * cl, y=76.0 * cl, r=-46.0 * cl + 3.4 * close_shk)
        st_a = window(t, 0.26, 0.42, 0.78, 0.98)
        st_u = seg(t, 0.26, 0.98)
        P.add(
            'steam_puff',
            x=-7.0 * math.sin(st_u * math.pi * 1.5),
            y=-6.0 + 32.0 * st_u,
            sx=-0.12 + 0.36 * cl,
            sy=-0.14 + 0.44 * st_u,
        )

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=self.rear_sh_w(t),
            el_local_r=self.rear_el(t),
            sh_x=-2.0 + 2.5 * surge,
            min_sh_local=-34.0,
            max_sh_local=28.0,
        )

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.20))
        _apply_coastal_breeze(f, t, period=None, amp=0.70)
        _apply_mood_glows(
            f,
            eyes=0.92 + 0.08 * surge,
            dial=1.0,
            rgb=CRIMSON_RGB,
            dial_rgb=GOLD_RGB,
        )
        f.extra.setdefault('slot_rgba', {})['steam_puff'] = (
            STEAM_GOLD_RGB[0], STEAM_GOLD_RGB[1], STEAM_GOLD_RGB[2], clamp(st_a),
        )
        return f


# ----------------------------------------------------------------------------- 10 & 11. hurt / hurt_outraged (0.55s)
class Hurt:
    """Staggered Whip-Recoil Flinch onto 100% flat planted shoes (0.55s):
    - Hips & knees absorb blow FIRST (0.07s) -> torso snaps back (+0.03s) -> neck/head whip back (+0.06s) ->
      `head_cloche` pops off & double-bounces back -> front arm lags desperately keeping silver platter level
      (calm) or whipping teapot (outraged) -> staggered elastic recovery overshoot!"""

    def __init__(self, outraged: bool) -> None:
        dur = 0.55
        self.dur = dur
        self.outraged = outraged
        # Staggered kinetic recoil curves (NO single lockstep scalar!)
        self.hip_c = C(
            (0.00, 0.0, 'go'), (0.07, 1.00, 'hit3'), (0.14, 1.06),
            (0.26, 0.42), (0.40, -0.10), (dur, 0.0, 'stop'),
        )
        self.torso_c = C(
            (0.00, 0.0, 'go'), (0.10, 1.00, 'hit3'), (0.18, 1.08),
            (0.30, 0.44), (0.44, -0.11), (dur, 0.0, 'stop'),
        )
        self.head_c = C(
            (0.00, 0.0, 'go'), (0.13, 1.00, 'hit3'), (0.21, 1.10),
            (0.34, 0.46), (0.47, -0.12), (dur, 0.0, 'stop'),
        )
        self.arm_sh_c = C(
            (0.00, 0.0, 'go'), (0.10, 1.00, 'hit3'), (0.19, 1.08),
            (0.32, 0.44), (0.45, -0.10), (dur, 0.0, 'stop'),
        )
        self.arm_el_c = C(
            (0.00, 0.0, 'go'), (0.13, 1.00, 'hit'), (0.22, 1.12),
            (0.36, 0.46), (0.48, -0.10), (dur, 0.0, 'stop'),
        )
        base_hy = _OUT_HCLOCHE_Y if outraged else 0.0
        self.hat_y = C(
            (0.00, base_hy, 'go'), (0.13, base_hy + (26.0 if outraged else 20.0)),
            (0.27, base_hy, 'hit3'), (0.34, base_hy + 7.0),
            (0.41, base_hy, 'hit'), (dur, base_hy),
        )
        self.hat_r = C(
            (0.00, 0.0, 'go'), (0.14, -24.0 if outraged else -19.0),
            (0.28, 5.0, 'hit'), (0.38, -3.5), (dur, 0.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        hh = self.hip_c(t)
        ht = self.torso_c(t)
        hd = self.head_c(t)
        ha_sh = self.arm_sh_c(t)
        ha_el = self.arm_el_c(t)
        shk = shake(t, 0.05, 1.0, freq=15.0, decay=10.5)
        hat_shk = shake(t, 0.27, 0.65, freq=15.0, decay=13.0)
        out = self.outraged

        base_dx = _OUT_DX if out else 0.0
        base_dy = _OUT_DY if out else _CALM_DY
        base_hip = _OUT_HIP_R if out else 0.0
        base_torso = _OUT_TORSO_R if out else 0.0
        base_shx = _OUT_TORSO_SHX if out else 0.0
        foot_l = (_OUT_FOOT_L, 0.0) if out else (0.0, 0.0)
        foot_r = (_OUT_FOOT_R, 0.0) if out else (0.0, 0.0)

        body_dx = base_dx + 28.0 * hh + 2.4 * shk
        body_dy = base_dy - 14.0 * max(0.0, hh)
        hip_r = base_hip - 7.5 * hh
        torso_r = base_torso - 12.5 * ht + 3.2 * shk

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=foot_l,
            foot_r_off=foot_r,
        )

        P.add(
            'torso',
            r=torso_r,
            shx=base_shx - 3.6 * ht,
            sx=0.024 * max(0.0, hh),
            sy=-0.024 * max(0.0, hh),
        )
        P.add('neck', r=(_OUT_NECK_R if out else 0.0) - 13.5 * ht)
        P.add('head', r=(_OUT_HEAD_R if out else 0.0) + 19.0 * hd + 4.0 * shk)
        hat_rattle = 4.8 * max(0.0, hd) * buzz(t, 22.0, 0.6) if out else 0.0
        P.add(
            'head_cloche',
            r=(_OUT_HCLOCHE_R if out else 0.0) + self.hat_r(t) + 5.8 * shk + 3.2 * hat_shk + hat_rattle,
            y=self.hat_y(t),
        )

        al_sh = (_OUT_ARM_L_SH if out else 0.0) + (19.0 if out else 13.5) * ha_sh
        al_el = (_OUT_ARM_L_EL if out else 0.0) + (16.0 if out else 10.0) * ha_el
        P.add('arm_l_sh', r=al_sh, x=7.0 * max(0.0, ha_sh))
        P.add('arm_l_el', r=al_el)
        el_world = hip_r + torso_r + al_sh + al_el
        target_plat = (_OUT_PLATTER_TILT + 11.0 * ha_el + 3.2 * shk) if out else (2.4 * shk)
        _pose_platter_wrist(P, el_world, target_platter_world_r=target_plat, max_wrist_r=40.0)
        P.add(
            'tray_cloche',
            y=(14.0 if out else 9.0) * bell(t, 0.13, 0.10),
            r=(-11.0 if out else -6.0) * bell(t, 0.13, 0.10) + 3.0 * shk,
        )

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=(4.0 if out else 0.0) - (13.0 if out else 8.0) * ha_sh,
            el_local_r=(-10.0 if out else 0.0) + (20.0 if out else 13.0) * ha_el,
            min_sh_local=-34.0,
            max_sh_local=28.0,
        )

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.16))
        if out:
            f.bias['teapot'] = -20.0 * ha_el
        else:
            _apply_coastal_breeze(f, t, period=None, amp=0.7)
        rgb = CRIMSON_RGB if out else AMBER_RGB
        _apply_mood_glows(
            f,
            eyes=0.92 - 0.50 * max(0.0, ht),
            dial=0.88 - 0.46 * max(0.0, ht),
            rgb=rgb,
        )
        return f


# ----------------------------------------------------------------------------- 12 & 13. summon / revive (0.85s)
class Summon:
    """True 4-step zero-skate `walk_gait` entrance onto carriage carpet (0.0000px stance drift!),
    with staggered torso follow-through, proud monocle arrival sweep, silky dead-level silver platter,
    lively teapot gait swing, coastal-train breeze, and crisp cloche settle into exact `idle_loop(0)`!"""

    ENTER_STEPS = (
        ('L', 0.04, 0.19, -60.0, 26.0),
        ('R', 0.23, 0.20, -120.0, 30.0),
        ('L', 0.43, 0.20, -120.0, 30.0),
        ('R', 0.63, 0.18, -60.0, 22.0),
    )

    def __init__(self) -> None:
        self.dur = 0.85
        self.head_turn = C((0.00, 3.5), (0.38, 4.0), (0.68, -2.5), (0.79, 1.0), (self.dur, 0.0, 'stop'))
        self.neck_turn = C((0.00, -4.0), (0.36, -3.5), (0.65, 2.8), (0.77, -0.8), (self.dur, 0.0, 'stop'))

    def __call__(self, t: float) -> Frame:
        P = Pose()
        u = clamp(t / self.dur)
        g = walk_gait(t, self.ENTER_STEPS, vault_amp=3.2, dip_amp=2.4)
        g_lag = walk_gait(max(0.0, t - 0.05), self.ENTER_STEPS, vault_amp=3.2, dip_amp=2.4)
        start_x = 180.0
        lx = start_x + g['lx']
        rx = start_x + g['rx']
        bx = start_x + g['bx']
        settle = smooth(seg(t, 0.72, self.dur))

        body_dx = bx
        body_dy = lerp(-20.0, _CALM_DY, settle) + g['by']
        hip_r = 0.72 * g['hip_r']
        # Torso counter-rotates lagging +0.05s behind stride!
        torso_r = lerp(-5.0, 0.0, settle) + 2.6 * g_lag['arm_swing']

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(lx, g['ly']),
            foot_r_off=(rx, g['ry']),
            ankle_l_deg=g['lr'],
            ankle_r_deg=0.68 * g['rr'],
            shadow_dx=bx,
        )

        P.add('torso', r=torso_r, shx=1.4 * g_lag['arm_swing'])
        P.add('neck', r=self.neck_turn(t))
        P.add('head', r=self.head_turn(t))
        P.add('head_cloche', r=shake(t, 0.75, 4.2, freq=11.0, decay=12.0))

        # Dignified platter float with staggered elbow lag!
        al_sh = 7.0 * g_lag['arm_swing']
        al_el = -5.5 * g_lag['arm_swing']
        P.add('arm_l_sh', r=al_sh)
        P.add('arm_l_el', r=al_el)
        el_world = hip_r + torso_r + al_sh + al_el
        _pose_platter_wrist(P, el_world, target_platter_world_r=0.0, max_wrist_r=38.0)
        P.add('tray_cloche', y=2.5 * bell(t, 0.78, 0.06), r=shake(t, 0.79, 2.2, freq=14.0, decay=14.0))

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=-11.5 * g_lag['arm_swing'],
            el_local_r=-9.0 * g_lag['arm_swing'],
            min_sh_local=-34.0,
            max_sh_local=28.0,
        )

        f = _make_frame(
            P,
            tint=(1.0, 1.0, 1.0, smooth(seg(t, 0.0, 0.18))),
            spring_mix=_end_spring_mix(t, self.dur, 0.18),
        )
        _apply_coastal_breeze(f, t, period=None, amp=0.9)
        _apply_mood_glows(
            f,
            eyes=0.60 * u,
            dial=0.56 * u,
            rgb=AMBER_RGB,
        )
        return f


# ----------------------------------------------------------------------------- 14. die (1.30s)
class Die:
    """Two-Stage Automaton Collapse (1.30s):
    - Stage 0 (0.00..0.30s): Escalating short-circuit spasm & cloche rattle
    - Stage 1 (0.28..0.58s): KNEE-BUCKLE DROP FIRST (`dy` plummets -26 -> -66px while torso & head lag upright!)
    - Stage 2 (0.54..0.92s): Heavy forward TORSO-PITCH -> HEAD-SLUMP lag -> carpet slam (-98px -> -95px)
      with realistic floor bounce, 0 mesh inversions, and juicier triple-bouncing tumbling cloches!"""

    def __init__(self) -> None:
        dur = 1.30
        self.dur = dur
        # 1. Stage 1 knee-buckle FIRST -> heavy slam @ 0.86s with juicy bounce!
        self.dx = C(
            (0.00, _OUT_DX), (0.28, _OUT_DX + 10.0), (0.54, -22.0),
            (0.86, 12.0, 'hit3'), (0.98, 15.0), (dur, 14.0, 'stop'),
        )
        self.dy = C(
            (0.00, _OUT_DY), (0.28, -32.0), (0.54, -66.0),
            (0.86, -98.0, 'hit3'), (0.95, -84.0), (1.05, -96.5, 'hit'),
            (1.13, -92.5), (dur, -95.0, 'stop'),
        )
        self.hip = C(
            (0.00, _OUT_HIP_R), (0.28, 4.5), (0.54, 13.0),
            (0.86, 22.0, 'hit3'), (0.96, 20.0), (dur, 22.0, 'stop'),
        )
        # 2. Torso LAGS upright during knee-buckle (only +12° @ 0.54s!), then pitches heavily forward (+0.03s lag)!
        self.torso = C(
            (0.00, _OUT_TORSO_R), (0.28, 3.5), (0.54, 12.0),
            (0.89, 36.0, 'hit3'), (0.99, 32.5), (1.09, 35.0), (dur, 34.0, 'stop'),
        )
        # 3. Neck & head LAG further behind torso (whipping slightly back during knee drop before heavy slump!)
        self.neck = C(
            (0.00, _OUT_NECK_R), (0.30, 3.0), (0.56, 8.5),
            (0.91, 27.5, 'hit3'), (1.02, 24.5), (dur, 26.0, 'stop'),
        )
        self.head = C(
            (0.00, _OUT_HEAD_R), (0.30, -12.0), (0.56, -4.0),
            (0.93, 24.5, 'hit3'), (1.04, 20.5), (1.14, 23.0), (dur, 22.0, 'stop'),
        )
        # 4. Arms slump lagging behind torso
        self.arm_l_sh = C(
            (0.00, _OUT_ARM_L_SH), (0.30, -8.0), (0.58, -22.0),
            (0.90, -47.0, 'hit3'), (1.01, -43.0), (dur, -46.0, 'stop'),
        )
        self.arm_l_el = C(
            (0.00, _OUT_ARM_L_EL), (0.32, -4.0), (0.60, 4.0),
            (0.92, 18.0, 'hit'), (1.05, 15.0), (dur, 16.0, 'stop'),
        )
        self.rear_sh_w = C(
            (0.00, 4.0), (0.32, 0.0), (0.60, 8.0),
            (0.92, 20.0, 'hit'), (1.05, 17.0), (dur, 18.0, 'stop'),
        )
        self.rear_el = C(
            (0.00, -10.0), (0.34, -8.0), (0.62, 4.0),
            (0.94, 18.0, 'hit'), (1.08, 15.0), (dur, 16.0, 'stop'),
        )
        # 5. Juicier multi-bounce tumbling silver head_cloche!
        self.hc_x = C(
            (0.00, 0.0), (0.32, 0.0), (0.58, -18.0), (0.86, -52.0, 'hit'),
            (1.06, -64.0), (1.18, -68.0), (dur, -69.0),
        )
        self.hc_y = C(
            (0.00, _OUT_HCLOCHE_Y), (0.32, 14.0), (0.56, 22.0),
            (0.86, -28.0, 'hit3'), (0.96, -9.0), (1.06, -30.0, 'hit'),
            (1.13, -23.0), (1.20, -30.0, 'hit'), (dur, -30.0),
        )
        self.hc_r = C(
            (0.00, _OUT_HCLOCHE_R), (0.32, -16.0), (0.58, 18.0),
            (0.86, 46.0, 'hit'), (1.06, 53.0), (dur, 55.0),
        )
        # 6. Juicier multi-bounce tumbling silver tray_cloche!
        self.tc_x = C(
            (0.00, 0.0), (0.34, 0.0), (0.60, -28.0), (0.88, -74.0, 'hit'),
            (1.09, -89.0), (1.20, -92.0), (dur, -93.0),
        )
        self.tc_y = C(
            (0.00, 0.0), (0.34, 16.0), (0.58, 24.0),
            (0.88, -22.0, 'hit3'), (0.98, -3.5), (1.09, -24.0, 'hit'),
            (1.16, -18.0), (1.23, -24.0, 'hit'), (dur, -24.0),
        )
        self.tc_r = C(
            (0.00, 0.0), (0.34, -10.0), (0.60, -24.0),
            (0.88, -50.0, 'hit'), (1.09, -56.0), (dur, -58.0),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        spasm = window(t, 0.02, 0.08, 0.27, 0.35)
        fall = smooth(seg(t, 0.30, 0.88))
        slam_shk = shake(t, 0.86, 1.0, freq=10.5, decay=7.0)
        bounce = kick(t, 0.86, freq=3.5, damp=6.2)

        # Shoes splay outward smoothly as knees buckle deeply (0 mesh inversions!)
        fl_x = _OUT_FOOT_L - 38.0 * smoother(seg(t, 0.30, 0.80))
        fr_x = _OUT_FOOT_R + 58.0 * smoother(seg(t, 0.42, 0.86))

        body_dx = self.dx(t) + 5.5 * spasm * buzz(t, 17.0, 0.2) + 2.4 * slam_shk
        body_dy = self.dy(t) + 3.0 * spasm * buzz(t, 15.0, 1.4) + 5.5 * abs(bounce)
        hip_r = self.hip(t) + 1.5 * spasm * buzz(t, 14.0, 2.0)
        torso_r = self.torso(t) + 3.2 * spasm * buzz(t, 16.0, 0.7) + 3.2 * slam_shk

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(fl_x, 0.0),
            foot_r_off=(fr_x, 0.0),
            shadow_sx=0.44 * fall,
            max_knee_l=48.0,
            max_knee_r=62.0,
            max_ankle_l=56.0,
            max_ankle_r=56.0,
        )

        P.add('torso', r=torso_r, shx=_OUT_TORSO_SHX * (1.0 - fall) + 3.8 * fall)
        P.add('neck', r=self.neck(t) + 2.5 * spasm * buzz(t, 18.0, 1.1))
        P.add('head', r=self.head(t) + 4.4 * spasm * buzz(t, 19.0, 0.4) + 3.6 * slam_shk)
        P.add('head_cloche', x=self.hc_x(t), y=self.hc_y(t) + 4.0 * abs(bounce), r=self.hc_r(t) + 5.5 * slam_shk)

        al_sh = self.arm_l_sh(t) + 4.5 * spasm * buzz(t, 18.0, 2.2)
        al_el = self.arm_l_el(t)
        P.add('arm_l_sh', r=al_sh)
        P.add('arm_l_el', r=al_el)
        el_world = hip_r + torso_r + al_sh + al_el
        _pose_platter_wrist(
            P, el_world,
            target_platter_world_r=lerp(_OUT_PLATTER_TILT, 20.0, smooth(seg(t, 0.42, 0.90))) + 4.0 * slam_shk,
            max_wrist_r=48.0,
        )
        P.add('tray_cloche', x=self.tc_x(t), y=self.tc_y(t) + 3.5 * abs(bounce), r=self.tc_r(t) + 5.0 * slam_shk)

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=self.rear_sh_w(t),
            el_local_r=self.rear_el(t),
            min_sh_local=-54.0,
            max_sh_local=28.0,
        )

        flicker = (
            0.85 * window(t, 0.0, 0.04, 0.26, 0.36) * (0.55 + 0.45 * math.sin(t * 54.0))
            + 0.55 * bell(t, 0.44, 0.06)
            + 0.35 * bell(t, 0.78, 0.05)
        )
        f = _make_frame(P, spring_mix=1.0)
        _apply_mood_glows(
            f,
            eyes=flicker,
            dial=0.92 * flicker,
            rgb=CRIMSON_RGB,
        )
        return f


CLIPS = [
    ('idle_loop',          3.40, True),
    ('outraged_idle_loop', 1.85, True),
    ('serve',              1.35, False),
    ('bow',                1.05, False),
    ('alert',              0.95, False),
    ('cast',               1.30, False),
    ('attack',             1.20, False),
    ('multi_attack',       1.30, False),
    ('power_up',           1.15, False),
    ('hurt',               0.55, False),
    ('hurt_outraged',      0.55, False),
    ('summon',             0.85, False),
    ('revive',             0.85, False),
    ('die',                1.30, False),
]

ANIMS = {name: (dur, loop) for name, dur, loop in CLIPS}

_SUMMON = Summon()
FUNCS = {
    'idle_loop':          IdleLoop(),
    'outraged_idle_loop': OutragedIdleLoop(),
    'serve':              Serve(),
    'bow':                Bow(),
    'alert':              Alert(),
    'cast':               Cast(),
    'attack':             Attack(),
    'multi_attack':       MultiAttack(),
    'power_up':           PowerUp(),
    'hurt':               Hurt(outraged=False),
    'hurt_outraged':      Hurt(outraged=True),
    'summon':             _SUMMON,
    'revive':             _SUMMON,
    'die':                Die(),
}

EVENTS = {
    'serve':        [('hit', 0.54)],
    'cast':         [('hit', 0.58)],
    'attack':       [('hit', 0.52)],
    'multi_attack': [('hit', 0.36), ('hit', 0.72)],
}
