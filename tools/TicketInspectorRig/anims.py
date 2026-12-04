"""Studio-Grade V6 Fluid 12-Principle 60Hz Kinematics for ThingsTicketInspector (列车检票员 — V2-B Lineless).

V6 Pixar / Vanillaware / Mega-Crit Fluid Overhaul:
- True kinetic cascades & successive breaking of joints across ALL 14 clips (`0.04s-0.10s` phase lag:
  foot step -> hips/body_root -> torso -> shoulder -> elbow drag-then-whip -> pincer_wrist & snapping jaws /
  lantern -> neck/head -> cap tip/hop/settle) — zero synchronized robot lockstep!
- Living moving-holds during anticipations & post-impact follow-throughs (zero frozen concrete holds!)
  plus subtle 3-5% elastic opposing overshoots on recovery.
- Dedicated flat-sole 2-bone+Ankle IK (`ankle_l`, `ankle_r`) via `solve_2bone_ankle`: planted boots stay
  100% horizontal (`0.0000°` world tilt) with ZERO foot skating!
- Lively 240Hz second-order gravity-pendulum `CHAINS` physics (`lantern_pendulum`: freq=1.55, zeta=0.21,
  clamp=52, gain=0.024, rgain=0.016) plus loop-safe harmonic carriage sway bias so the glowing brass
  inspection lantern visibly trails, swings & catches carriage momentum!
- Rear arm (`arm_r_sh`, `arm_r_el`) strictly socket-locked and world-compensated inside natural rear-arm
  envelope so it NEVER pops out of the brass shoulder cuff like a clothes hanger!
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
GOLD_RGB = (1.0, 0.90, 0.36)
CRIMSON_RGB = (1.0, 0.10, 0.06)
ORANGE_RED_RGB = (1.0, 0.30, 0.10)
SLASH_WARM_RGB = (1.0, 0.86, 0.64)
SLASH_CRIMSON_RGB = (1.0, 0.56, 0.38)


def _S(p: tuple[float, float]) -> tuple[float, float]:
    return (p[0] - ORIGIN[0], ORIGIN[1] - p[1])


def _vec(a: tuple[float, float], b: tuple[float, float]) -> tuple[float, float]:
    return (b[0] - a[0], b[1] - a[1])


def _len(v: tuple[float, float]) -> float:
    return math.hypot(v[0], v[1])


def _ang_deg(v: tuple[float, float]) -> float:
    return math.degrees(math.atan2(v[1], v[0]))


# Exact Spine-space rest joints matching rigdef.py
_BODY_ROOT_SETUP = _S((640.0, 566.0))
_THIGH_L_SETUP = _S((576.0, 578.0))
_SHIN_L_SETUP = _S((484.0, 734.0))
_ANKLE_L_SETUP = _S((524.0, 862.0))

_THIGH_R_SETUP = _S((710.0, 578.0))
_SHIN_R_SETUP = _S((742.0, 738.0))
_ANKLE_R_SETUP = _S((784.0, 884.0))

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

# Canonical Calm & Hostile baseline constants (zero-jump transitions across all 14 clips!)
# Note: leg_r setup distance is 314.82 vs L1+L2=315.09 -> _CALM_DY = -10.0 gives generous 7.0px knee margin
# while allowing carriage rise up to -4.0px on rear-leg sway and deep rail absorption down to -20.0px!
_CALM_DY = -10.0

_HOSTILE_DX = -16.0
_HOSTILE_DY = -26.0
_HOSTILE_HIP_R = 3.5
_HOSTILE_FOOT_L = -24.0
_HOSTILE_FOOT_R = 8.0
_HOSTILE_TORSO_R = 7.0
_HOSTILE_TORSO_SHX = 2.0
_HOSTILE_NECK_R = 9.0
_HOSTILE_HEAD_R = -11.5
_HOSTILE_CAP_R = 4.5
_HOSTILE_ARM_L_SH = -16.0
_HOSTILE_ARM_L_EL = -10.0
_HOSTILE_WRIST = -6.0
_HOSTILE_JAW = 10.0
_HOSTILE_REAR_SH_W = 3.5
_HOSTILE_REAR_EL = -6.0


def _make_frame(P: Pose, tint=(1.0, 1.0, 1.0, 1.0), spring_mix: float = 1.0) -> Frame:
    f = Frame()
    f.P = P
    f.tint = tint
    f.extra['spring_mix'] = spring_mix
    return f


def _end_spring_mix(t: float, dur: float, fade: float = 0.20) -> float:
    return 1.0 - smooth(seg(t, dur - fade, dur))


def _apply_mood_glows(
    f: Frame,
    visor: float,
    meter: float,
    cap: float,
    lantern: float,
    rgb: tuple[float, float, float] = AMBER_RGB,
    lantern_rgb: tuple[float, float, float] | None = None,
) -> None:
    lrgb = lantern_rgb or rgb
    f.glow['visor_glow'] = clamp(visor)
    f.glow['meter_glow'] = clamp(meter)
    f.glow['cap_glow'] = clamp(cap)
    f.glow['lantern_glow'] = clamp(lantern)
    sr = f.extra.setdefault('slot_rgba', {})
    sr['visor_glow'] = (rgb[0], rgb[1], rgb[2], 1.0)
    sr['meter_glow'] = (rgb[0], rgb[1], rgb[2], 1.0)
    sr['cap_glow'] = (rgb[0], rgb[1], rgb[2], 1.0)
    sr['lantern_glow'] = (lrgb[0], lrgb[1], lrgb[2], 1.0)


def _set_jaws(P: Pose, open_deg: float) -> None:
    P.add('pincer_jaw_top', r=-open_deg)
    P.add('pincer_jaw_bot', r=open_deg)


def _pose_rear_arm(
    P: Pose,
    torso_world_r: float,
    target_upper_world_delta: float = 0.0,
    el_local_r: float = 0.0,
    sh_x: float = 0.0,
    sh_y: float = 0.0,
    min_sh_local: float = -24.0,
    max_sh_local: float = 14.0,
    min_el_local: float = -22.0,
    max_el_local: float = 24.0,
) -> None:
    """Keep rear arm naturally seated inside the brass shoulder cuff (NEVER sticking out horizontally!).
    Automatically counter-rotates `arm_r_sh` against torso lean so `arm_r_upper` stays angled
    naturally down-back like a weighty counterweight arm carrying the brass inspection lantern."""
    sh_local = clamp(target_upper_world_delta - torso_world_r, min_sh_local, max_sh_local)
    P.add('arm_r_sh', r=sh_local, x=sh_x, y=sh_y)
    P.add('arm_r_el', r=clamp(el_local_r, min_el_local, max_el_local))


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
    max_knee_l: float = 37.0,
    max_knee_r: float = 43.0,
    max_ankle_l: float = 46.0,
    max_ankle_r: float = 32.0,
) -> None:
    """Exact 2-bone hip->knee->ankle IK + flat-sole counter-rotation for both mechanical boots."""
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


def _ticket_flight(
    P: Pose,
    slot_rgba: dict,
    name: str,
    t: float,
    t0: float,
    dur_fly: float,
    end_x: float,
    end_y: float,
    arc_h: float,
    spin: float,
) -> None:
    """Launch real painted ticket stub cleanly forward-left from belly slot (606, 478) BELOW visor/face level."""
    u = clamp((t - t0) / dur_fly)
    if u <= 0.001 or u >= 0.999:
        slot_rgba[name] = (1.0, 1.0, 1.0, 0.0)
        return
    eu = ease_out(u)
    dx = -86.0 * clamp(u / 0.14) + end_x * eu
    dy = end_y * eu + math.sin(u * math.pi) * arc_h
    sc_delta = -0.56 + 0.76 * ease_out(clamp(u / 0.15))
    fade = clamp(u / 0.09) * clamp((1.0 - u) / 0.22)
    P.add(name, x=dx, y=dy, r=spin * u, s=sc_delta)
    slot_rgba[name] = (1.0, 1.0, 1.0, fade)


# ----------------------------------------------------------------------------- 1. idle_loop (3.60s)
class IdleLoop:
    """Rich, unmistakably alive tall-conductor carriage rhythm (3.60s loop):
    - Generous carriage sway (`sway_x` -16..+14px) & deep rhythmic rail-joint knee absorption (`dy` -20..-4px)
    - Staggered `hip_r` (±3.2°) -> `torso_r` (±5.8°, `shx` ±2.2) -> curious clockwork `neck`/`head` inspection tilts ->
      subtle proud `cap` lag
    - Breathing pincer arm with gentle crisp "clip-clip" readiness jaw test (zero frozen stops!)
    - Rhythmic rear-arm lantern carriage sway + harmonic `f.bias['lantern']` so the glowing brass lantern
      visibly swings ±14°+ with 240Hz pendulum inertia!"""

    def __init__(self) -> None:
        P = 3.60
        self.P = P
        # Continuous living carriage sway (-16..+14px): NO frozen flat stops!
        self.sway_x = C(
            (0.00, 0.0), (0.36, -10.5), (0.72, -16.0), (1.18, -12.6),
            (1.62, 2.4), (1.98, 11.5), (2.34, 14.0), (2.82, 10.4),
            (3.24, -2.2), period=P,
        )
        # Deep rhythmic rail-joint knee absorption (-20..-4px); stays safely <= -14px whenever sway_x < -10px!
        self.body_dy = C(
            (0.00, _CALM_DY), (0.30, -16.0), (0.48, -12.5), (0.72, -20.0),
            (1.14, -14.8), (1.54, -10.5), (1.94, -5.0), (2.20, -4.0),
            (2.50, -13.8), (2.70, -8.5), (2.94, -16.5), (3.28, -11.5), period=P,
        )
        # Staggered kinetic chain: hips lead -> torso lags +0.06s -> neck +0.09s -> head +0.13s!
        self.hip_r = C(
            (0.00, 0.0), (0.66, 3.2), (1.16, 2.3), (1.68, -0.9),
            (2.26, -3.2), (2.78, -2.1), (3.24, 0.6), period=P,
        )
        self.torso_r = C(
            (0.00, 0.0), (0.42, 3.0), (0.74, 5.8), (1.24, 4.4),
            (1.76, -1.8), (2.34, -5.8), (2.86, -4.0), (3.30, 0.9), period=P,
        )
        # Curious clockwork inspection tilts (living micro-glides, never concrete-frozen!)
        self.neck = C(
            (0.00, 0.0), (0.38, -1.5), (0.68, 9.6), (1.02, 11.0), (1.32, 8.2),
            (1.68, 0.2), (2.04, -3.8), (2.34, -6.2), (2.68, -4.5), (3.04, -1.2), (3.34, 0.5), period=P,
        )
        self.head = C(
            (0.00, 0.0), (0.42, 1.6), (0.74, -8.0), (1.08, -9.5), (1.38, -6.6),
            (1.74, -0.4), (2.10, 4.2), (2.40, 7.4), (2.74, 5.2), (3.10, 1.2), (3.38, -0.4), period=P,
        )
        # Breathing pincer arm with 0.07s shoulder -> elbow -> wrist stagger!
        self.arm_l_sh = C(
            (0.00, 0.0), (0.44, 1.8), (0.78, -8.5), (1.26, -5.6),
            (1.74, -1.0), (2.14, -7.8), (2.56, 5.2), (3.04, 3.0), period=P,
        )
        self.arm_l_el = C(
            (0.00, 0.0), (0.50, -3.5), (0.85, -7.2), (1.34, -4.2),
            (1.82, 1.8), (2.21, 7.2), (2.64, 5.4), (3.12, 2.2), period=P,
        )
        # Gentle crisp "clip-clip" readiness jaw test @ 2.20s & 2.46s (living anticipation, zero frozen stops!)
        self.wrist = C(
            (0.00, 0.0), (0.86, -5.0), (1.42, -2.5), (1.96, -5.5), (2.10, -8.5),
            (2.20, 5.5, 'hit'), (2.30, -5.2), (2.38, -7.2), (2.46, 5.0, 'hit'),
            (2.68, 2.0), (3.08, 0.6), period=P,
        )
        self.jaw = C(
            (0.00, 4.0), (0.82, 7.6), (1.44, 5.2), (1.96, 8.8), (2.11, 12.0),
            (2.20, -10.0, 'hit3'), (2.29, 7.5), (2.38, 10.5), (2.46, -9.2, 'hit3'),
            (2.68, 6.2), (3.10, 4.5), period=P,
        )
        # Rhythmic rear-arm lantern carriage sway (socket-safe world envelope, elbow lags +0.08s in SAME arc!)
        self.arm_r_sh_w = C(
            (0.00, 0.0), (0.48, -5.8), (0.88, -9.5), (1.42, -2.0),
            (2.00, 6.8), (2.44, 9.8), (2.96, 3.0), (3.34, -1.0), period=P,
        )
        self.arm_r_el = C(
            (0.00, 0.0), (0.56, -7.5), (0.96, -11.5), (1.50, -1.8),
            (2.08, 8.0), (2.52, 11.8), (3.04, 3.2), (3.40, -1.0), period=P,
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        u = t % self.P
        br = breath(t, self.P, cycles=2, peak=0.60)
        br_lag = breath(t - 0.16, self.P, cycles=2, peak=0.60)
        wrap_guard = 1.0 - smooth(seg(u, self.P - 0.14, self.P))
        click_shk = (
            shake(u, 2.20, 0.70, freq=14.0, decay=13.0)
            + 0.85 * shake(u, 2.46, 0.70, freq=15.0, decay=13.0)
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
        # Subtle proud conductor cap lag + gentle rail-joint micro-bob
        cap_r = 0.34 * self.head(t - 0.09) + 1.2 * math.sin(TAU * 2.0 * u / self.P - 0.65)
        cap_y = max(0.0, 1.3 * math.sin(TAU * 2.0 * u / self.P + 0.35))
        P.add('cap', r=cap_r, y=cap_y)

        P.add('arm_l_sh', r=self.arm_l_sh(t) - 0.9 * br, x=-0.26 * sway_x)
        P.add('arm_l_el', r=self.arm_l_el(t) + 0.7 * br_lag)
        P.add('pincer_wrist', r=self.wrist(t) + 2.0 * click_shk)
        _set_jaws(P, self.jaw(t) + 2.2 * click_shk)

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=self.arm_r_sh_w(t) - 1.0 * br_lag,
            el_local_r=self.arm_r_el(t) + 1.8 * br_lag,
            sh_x=-0.14 * sway_x,
        )

        f = _make_frame(P)
        # Gentle harmonic carriage sway bias so the glowing brass inspection lantern visibly swings ±14°+!
        f.bias['lantern'] = (
            12.0 * math.sin(TAU * u / self.P - 0.85)
            + 4.2 * math.sin(TAU * 2.0 * u / self.P - 0.35)
        )
        inspect = window(u, 0.48, 0.70, 1.22, 1.54)
        click_g = bell(u, 2.20, 0.09) + bell(u, 2.46, 0.09)
        _apply_mood_glows(
            f,
            visor=0.58 + 0.16 * br + 0.20 * inspect + 0.10 * click_g,
            meter=0.52 + 0.22 * br + 0.10 * click_g,
            cap=0.46 + 0.18 * breath(t - 0.34, self.P, 2, 0.60),
            lantern=0.74 + 0.22 * breath(t - 0.16, self.P, 2, 0.56),
            rgb=AMBER_RGB,
        )
        return f


# ----------------------------------------------------------------------------- 2. hostile_idle_loop (2.00s)
class HostileIdleLoop:
    """Menacing prowling crimson locomotive bounce (2.00s loop):
    - Deep knee pump (`body_dy` -36..-18px) & aggressive forward-back bob (`dx` -24..-4px)
    - Staggered hip -> torso -> glaring head -> rattling crimson-lit `cap`
    - Menacing opening/clenching pincer jaws with shoulder->elbow->wrist cascade
    - Taut visibly swinging glowing orange-red brass lantern!"""

    def __init__(self) -> None:
        P = 2.00
        self.P = P
        self.dx = C(
            (0.00, _HOSTILE_DX), (0.36, -6.0), (0.58, -4.0), (0.86, -24.0, 'hit'),
            (1.04, -22.2), (1.38, -8.5), (1.64, -18.5), period=P,
        )
        self.dy = C(
            (0.00, _HOSTILE_DY), (0.36, -19.5), (0.56, -18.0), (0.86, -36.0, 'hit'),
            (1.04, -33.5), (1.38, -21.0), (1.66, -30.5), period=P,
        )
        self.hip = C(
            (0.00, _HOSTILE_HIP_R), (0.38, 1.2), (0.60, 1.8), (0.88, 6.4),
            (1.08, 5.4), (1.42, 2.0), (1.68, 4.4), period=P,
        )
        self.torso = C(
            (0.00, _HOSTILE_TORSO_R), (0.42, 3.0), (0.64, 4.0), (0.91, 12.0),
            (1.12, 10.0), (1.46, 4.4), (1.72, 8.4), period=P,
        )
        self.neck = C(
            (0.00, _HOSTILE_NECK_R), (0.45, 4.8), (0.68, 6.2), (0.94, 13.8),
            (1.16, 11.2), (1.50, 6.2), period=P,
        )
        self.head = C(
            (0.00, _HOSTILE_HEAD_R), (0.48, -6.4), (0.72, -8.2), (0.97, -15.6),
            (1.20, -12.8), (1.54, -8.2), period=P,
        )
        # Staggered menacing pincer arm: shoulder -> elbow drag/whip -> wrist & jaw snap @ 0.86s & 1.56s!
        self.arm_sh = C(
            (0.00, _HOSTILE_ARM_L_SH), (0.42, -25.0), (0.66, -28.0), (0.84, -9.5, 'hit'),
            (1.02, -13.0), (1.38, -22.0), (1.54, -12.0, 'hit'), (1.74, -16.5), period=P,
        )
        self.arm_el = C(
            (0.00, _HOSTILE_ARM_L_EL), (0.46, 0.5), (0.70, 3.0), (0.86, -17.5, 'hit'),
            (1.06, -13.5), (1.42, -3.5), (1.56, -14.0, 'hit'), (1.78, -9.5), period=P,
        )
        self.wrist = C(
            (0.00, _HOSTILE_WRIST), (0.48, -15.0), (0.74, -18.0), (0.86, 11.5, 'hit3'),
            (1.06, -2.5), (1.42, -12.0), (1.56, 8.0, 'hit'), (1.78, -5.0), period=P,
        )
        self.jaw = C(
            (0.00, _HOSTILE_JAW), (0.48, 20.5), (0.76, 23.0), (0.86, -18.0, 'hit3'),
            (1.02, -8.0), (1.28, 12.5), (1.46, 17.0), (1.56, -12.0, 'hit3'), (1.80, 9.5), period=P,
        )
        # Rear lantern arm swings tautly in hostile combat rhythm (socket-safe!)
        self.arm_r_sh_w = C(
            (0.00, _HOSTILE_REAR_SH_W), (0.48, 10.5), (0.76, 8.5), (0.98, -5.5),
            (1.28, -2.0), (1.62, 7.5), period=P,
        )
        self.arm_r_el = C(
            (0.00, _HOSTILE_REAR_EL), (0.56, 4.0), (0.84, 1.5), (1.06, -15.5),
            (1.36, -11.5), (1.70, -1.5), period=P,
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        u = t % self.P
        br = breath(t, self.P, cycles=2, peak=0.52)
        tension = window(u, 0.54, 0.66, 0.80, 0.94)
        wrap_guard = 1.0 - smooth(seg(u, self.P - 0.14, self.P))
        sn_shk = (
            shake(u, 0.86, 1.0, freq=13.5, decay=11.0)
            + 0.60 * shake(u, 1.56, 0.9, freq=14.5, decay=12.5)
        ) * wrap_guard
        chatter = math.sin(TAU * 7.0 * u / self.P)
        chatter2 = math.sin(TAU * 4.0 * u / self.P + 0.5)

        body_dx = self.dx(t) + 1.4 * tension * chatter
        body_dy = self.dy(t)
        hip_r = self.hip(t)
        torso_r = self.torso(t) + 1.8 * sn_shk

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(_HOSTILE_FOOT_L, 0.0),
            foot_r_off=(_HOSTILE_FOOT_R, 0.0),
        )

        P.add(
            'torso',
            r=torso_r,
            sx=0.020 * br - 0.014 * tension,
            sy=-0.018 * br + 0.016 * tension,
            shx=_HOSTILE_TORSO_SHX + 1.5 * bell(u, 0.90, 0.18) - 0.8 * bell(u, 0.48, 0.18),
        )
        P.add('neck', r=self.neck(t) + 1.2 * sn_shk)
        P.add('head', r=self.head(t) + 2.0 * sn_shk)

        # Visibly rattling crimson-lit conductor cap!
        cap_y = 2.0 * abs(chatter) * (0.35 + 0.65 * tension) + 4.8 * bell(u, 0.84, 0.16)
        cap_r = _HOSTILE_CAP_R + 3.0 * chatter * (0.35 + 0.65 * tension) + 1.5 * chatter2 + 3.4 * sn_shk
        P.add('cap', y=cap_y, r=cap_r)

        P.add('arm_l_sh', r=self.arm_sh(t), x=5.5 * bell(u, 0.54, 0.18) - 6.5 * bell(u, 0.86, 0.16))
        P.add('arm_l_el', r=self.arm_el(t))
        P.add('pincer_wrist', r=self.wrist(t) + 2.6 * sn_shk)
        _set_jaws(P, self.jaw(t) + 2.8 * sn_shk)

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=self.arm_r_sh_w(t),
            el_local_r=self.arm_r_el(t),
            sh_x=-2.0 + 1.8 * bell(u, 0.50, 0.18),
        )

        f = _make_frame(P)
        f.bias['lantern'] = (
            12.5 * math.sin(TAU * u / self.P - 0.90)
            + 4.8 * math.sin(TAU * 2.0 * u / self.P - 0.40)
        )
        s1 = breath(t, self.P, cycles=2, peak=0.50)
        s2 = breath(t - 0.28, self.P, cycles=2, peak=0.50)
        snap_gl = bell(u, 0.86, 0.11) + 0.65 * bell(u, 1.56, 0.09)
        _apply_mood_glows(
            f,
            visor=0.86 + 0.14 * max(s1, snap_gl),
            meter=0.82 + 0.18 * max(s2, tension),
            cap=0.80 + 0.20 * max(s2, tension),
            lantern=0.84 + 0.16 * max(s1, snap_gl),
            rgb=CRIMSON_RGB,
            lantern_rgb=ORANGE_RED_RGB,
        )
        return f


# ----------------------------------------------------------------------------- 3. scan (1.45s)
class Scan:
    """Turn 1 peaceful ticket inspection (1.45s):
    - Graceful forward step (-22px flat plant, zero skate!) -> cascading hip->torso->neck/head inquisitive lean
    - Actively sweeping golden `scan_beam`: head tilts smoothly scanning down-then-up across the player
      while pincer jaws open-tap thoughtfully and brass lantern counter-swings smoothly!
    - Dignified staggered bottom-up recovery with subtle elastic overshoot!"""

    def __init__(self) -> None:
        dur = 1.45
        self.dur = dur
        # 1. Hips & weight transfer lead
        self.dx = C(
            (0.00, 0.0), (0.12, 10.5), (0.34, -26.0), (0.68, -30.0),
            (0.96, -24.5), (1.28, 3.6), (dur, 0.0, 'stop'),
        )
        self.dy = C(
            (0.00, _CALM_DY), (0.12, -8.0), (0.35, -24.0), (0.68, -26.5),
            (0.98, -21.0), (1.29, -8.8), (dur, _CALM_DY, 'stop'),
        )
        self.hip = C(
            (0.00, 0.0), (0.13, -2.2), (0.35, 4.4), (0.68, 5.2),
            (0.98, 4.0), (1.29, -0.8), (dur, 0.0, 'stop'),
        )
        # 2. Torso lags +0.04s behind hips
        self.torso = C(
            (0.00, 0.0), (0.16, -4.2), (0.39, 9.2), (0.72, 10.8),
            (1.02, 8.2), (1.32, -1.6), (dur, 0.0, 'stop'),
        )
        # 3. Neck cranes inquisitively (+0.07s), head sweeps smoothly down-then-up across player (+0.10s)!
        self.neck = C(
            (0.00, 0.0), (0.18, -3.6), (0.41, 12.2), (0.64, 16.0),
            (0.88, 10.5), (1.06, 11.8), (1.34, -1.2), (dur, 0.0, 'stop'),
        )
        self.head = C(
            (0.00, 0.0), (0.20, 2.8), (0.44, -9.8), (0.62, -11.5),
            (0.86, 8.2), (1.06, -5.2), (1.36, 1.2), (dur, 0.0, 'stop'),
        )
        # Actively sweeping golden searchlight beam complementing head sweep
        self.beam_r = C(
            (0.00, 0.0), (0.34, -10.5), (0.64, 13.5), (0.90, -11.5),
            (1.12, 2.0), (dur, 0.0),
        )
        # 4. Pincer arm poises courteously ABOVE carpet (+0.05s sh / +0.09s el) while jaws open-tap thoughtfully!
        self.arm_l_sh = C(
            (0.00, 0.0), (0.17, 5.0), (0.40, -15.0), (0.72, -19.0),
            (1.04, -12.0), (1.33, 2.2), (dur, 0.0, 'stop'),
        )
        self.arm_l_el = C(
            (0.00, 0.0), (0.20, 4.0), (0.44, -6.5), (0.76, -9.5),
            (1.08, -5.0), (1.36, 1.5), (dur, 0.0, 'stop'),
        )
        self.wrist = C(
            (0.00, 0.0), (0.22, 3.0), (0.46, -8.0), (0.62, -3.5),
            (0.76, -9.0), (0.88, -3.0), (1.08, -6.0), (1.36, 1.0), (dur, 0.0, 'stop'),
        )
        self.jaw = C(
            (0.00, 4.0), (0.22, 6.0), (0.46, 15.0), (0.60, 2.0),
            (0.74, 14.0), (0.86, 2.5), (1.06, 11.5), (1.32, 3.2), (dur, 4.0, 'stop'),
        )
        # 5. Rear arm smoothly raises & counter-swings brass lantern to illuminate passenger (socket-safe!)
        self.rear_sh_w = C(
            (0.00, 0.0), (0.18, -6.5), (0.44, 10.5), (0.74, 12.0),
            (1.04, 8.5), (1.33, -2.2), (dur, 0.0, 'stop'),
        )
        self.rear_el = C(
            (0.00, 0.0), (0.22, -5.0), (0.48, 12.5), (0.78, 15.5),
            (1.08, 10.0), (1.36, -2.5), (dur, 0.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        s1_x, s1_y, s1_r = step_profile(t, 0.08, 0.22, -22.0, lift=24.0)
        s2_x, s2_y, s2_r = step_profile(t, 1.04, 0.24, 22.0, lift=20.0)

        dx = self.dx(t)
        dy = self.dy(t)
        hip_r = self.hip(t)
        torso_r = self.torso(t)
        lean = clamp(-dx / 28.0, -0.4, 1.1)

        _ik_stance(
            P,
            body_dx=dx,
            body_dy=dy,
            hip_r=hip_r,
            foot_l_off=(s1_x + s2_x, max(s1_y, s2_y)),
            foot_r_off=(0.0, 0.0),
            ankle_l_deg=s1_r + s2_r,
            ankle_r_deg=0.0,
        )

        P.add(
            'torso',
            r=torso_r,
            shx=2.4 * lean,
            sx=-0.015 * max(0.0, lean) + 0.012 * bell(t, 0.14, 0.10),
            sy=0.018 * max(0.0, lean) - 0.010 * bell(t, 0.14, 0.10),
        )
        P.add('neck', r=self.neck(t))
        P.add('head', r=self.head(t))
        P.add('cap', r=0.32 * self.head(t - 0.06) + 2.0 * max(0.0, lean))

        P.add('arm_l_sh', r=self.arm_l_sh(t), x=-5.5 * max(0.0, lean))
        P.add('arm_l_el', r=self.arm_l_el(t))
        P.add('pincer_wrist', r=self.wrist(t))
        _set_jaws(P, self.jaw(t))

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=self.rear_sh_w(t),
            el_local_r=self.rear_el(t),
            sh_x=-2.5 * max(0.0, lean),
        )

        beam_a = window(t, 0.30, 0.42, 0.98, 1.16) * (0.86 + 0.08 * math.sin(t * 14.0))
        P.add('scan_beam', r=self.beam_r(t), sx=-0.08 + 0.22 * max(0.0, lean))

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.20))
        lift_g = clamp(self.rear_sh_w(t) / 11.0)
        _apply_mood_glows(
            f,
            visor=0.62 + 0.38 * max(max(0.0, lean), beam_a),
            meter=0.56 + 0.38 * max(0.0, lean),
            cap=0.50 + 0.36 * max(0.0, lean),
            lantern=0.76 + 0.24 * lift_g,
            rgb=GOLD_RGB,
        )
        f.extra.setdefault('slot_rgba', {})['scan_beam'] = (1.0, 0.88, 0.46, clamp(beam_a))
        return f


# ----------------------------------------------------------------------------- 4. flee (1.65s)
class Flee:
    """Turn 2 polite 150G fare collection (1.65s):
    - Heel-together attention step -> dignified staggered conductor bow + authentic hand-to-cap tip salute
      (living deepening nod + curved cap tip arc + crisp metallic settle!)
    - TRUE 4-step zero-skate `walk_gait` exit off right (0.0000px stance drift!), enriched with richer
      natural hip-bob, staggered torso sway, and lively front-pincer + rear-lantern stride counter-swing!"""

    # Exact grounded steps marching right (+x); matches validate_motion stance intervals with 0.0000px drift!
    WALK_STEPS = (
        ('R', 0.76, 0.22, 80.0, 30.0),
        ('L', 0.98, 0.22, 120.0, 34.0),
        ('R', 1.20, 0.22, 120.0, 34.0),
        ('L', 1.42, 0.22, 120.0, 30.0),
    )

    def __init__(self) -> None:
        dur = 1.65
        self.dur = dur
        # 1. Staggered courteous bow: proud lift (0.14s) -> hips (0.36s) -> torso (0.40s) -> neck/head (0.44s/0.47s)
        #    Living moving-hold (0.38..0.60s gently deepens the nod rather than freezing dead-still!)
        self.bow_hip = C(
            (0.00, 0.0), (0.14, -1.6), (0.36, 3.6), (0.56, 4.4),
            (0.75, -0.6), (0.86, 0.0), (dur, 0.0),
        )
        self.bow_torso = C(
            (0.00, 0.0), (0.17, -3.5), (0.40, 11.0), (0.60, 12.8),
            (0.78, -1.2), (0.89, 0.0), (dur, 0.0),
        )
        self.bow_neck = C(
            (0.00, 0.0), (0.19, -3.0), (0.43, 11.2), (0.62, 12.8),
            (0.80, -1.0), (0.91, 0.0), (dur, 0.0),
        )
        self.bow_head = C(
            (0.00, 0.0), (0.21, 2.6), (0.46, 5.2), (0.64, 6.8),
            (0.82, -0.8), (0.93, 0.0), (dur, 0.0),
        )
        # 2. Authentic front-arm hand-to-cap tip salute cascade: sh (0.39s) -> el (0.42s) -> wrist (0.44s)!
        self.arm_sh = C(
            (0.00, 0.0), (0.15, 9.5), (0.39, -58.0), (0.58, -60.5),
            (0.77, 4.0), (0.86, 0.0), (dur, 0.0),
        )
        self.arm_el = C(
            (0.00, 0.0), (0.18, 8.0), (0.42, -50.0), (0.60, -52.0),
            (0.79, 3.5), (0.88, 0.0), (dur, 0.0),
        )
        self.wrist = C(
            (0.00, 0.0), (0.20, 5.0), (0.44, -26.0), (0.61, -28.0),
            (0.80, 2.0), (0.89, 0.0), (dur, 0.0),
        )
        # 3. Curved cap-tip flourish arc + crisp metallic bounce-settle onto brow @ 0.74s!
        self.tip_x = C(
            (0.00, 0.0), (0.20, 0.0, 'stop'), (0.42, -10.5), (0.59, -12.0),
            (0.74, 0.0, 'hit'), (dur, 0.0),
        )
        self.tip_y = C(
            (0.00, 0.0), (0.20, 0.0, 'stop'), (0.38, 22.0), (0.58, 18.0),
            (0.74, 0.0, 'hit'), (0.80, 4.8), (0.86, 0.0, 'hit'), (dur, 0.0),
        )
        self.tip_r = C(
            (0.00, 0.0), (0.20, 0.0, 'stop'), (0.42, 22.0), (0.59, 25.5),
            (0.74, -2.5, 'hit'), (0.82, 2.0), (0.90, 0.0), (dur, 0.0),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        walk_on = smooth(seg(t, 0.70, 0.82))

        # Phase 1: crisp heel-together attention step (+20px right on front boot, finishes @ 0.22s!)
        att_x, att_y, att_r = step_profile(t, 0.04, 0.18, 20.0, lift=22.0)
        # Phase 3: true zero-skate bipedal march off right with richer hip-bob & +0.05s upper-body lag!
        g = walk_gait(t, self.WALK_STEPS, vault_amp=5.0, dip_amp=3.2)
        g_lag = walk_gait(max(0.0, t - 0.05), self.WALK_STEPS, vault_amp=5.0, dip_amp=3.2)
        g_lag2 = walk_gait(max(0.0, t - 0.09), self.WALK_STEPS, vault_amp=5.0, dip_amp=3.2)

        lx = att_x + g['lx']
        ly = max(att_y, g['ly'])
        lr = att_r + g['lr']
        rx = g['rx']
        ry = g['ry']
        rr = g['rr']

        bow_w = clamp(self.bow_torso(t) / 12.0, -0.35, 1.15)
        tip_w = clamp(self.tip_r(t) / 24.0)

        body_dx = 0.5 * att_x + g['bx'] - 9.0 * max(0.0, bow_w) + 3.5 * max(0.0, -bow_w)
        body_dy = lerp(_CALM_DY, -16.0, walk_on) + g['by'] - 6.5 * max(0.0, bow_w)
        hip_r = self.bow_hip(t) + 0.85 * g['hip_r'] - 1.6 * walk_on
        torso_r = self.bow_torso(t) - 3.8 * walk_on + 3.0 * g_lag['arm_swing']

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(lx, ly),
            foot_r_off=(rx, ry),
            ankle_l_deg=lr,
            ankle_r_deg=0.70 * rr,
            shadow_dx=0.5 * (lx + rx),
        )

        P.add(
            'torso',
            r=torso_r,
            shx=2.6 * max(0.0, bow_w) - 1.4 * walk_on + 1.2 * g_lag['arm_swing'],
            sx=-0.014 * max(0.0, bow_w),
            sy=0.016 * max(0.0, bow_w),
        )
        P.add('neck', r=self.bow_neck(t) - 3.2 * walk_on + 1.4 * g_lag['arm_swing'])
        P.add('head', r=self.bow_head(t) + 1.8 * walk_on - 1.2 * g_lag2['arm_swing'])

        cap_settle = (
            shake(t, 0.74, 4.2, freq=10.0, decay=11.0)
            + 0.45 * shake(t, 0.86, 3.6, freq=13.0, decay=14.0)
        )
        P.add(
            'cap',
            r=self.tip_r(t) + cap_settle + 1.8 * g_lag2['arm_swing'],
            x=self.tip_x(t),
            y=self.tip_y(t) + max(0.0, 0.25 * g_lag['by']) * walk_on,
        )

        # Front arm lifts cleanly to cap brim then counter-swings livelily ABOVE carpet with +0.04s elbow lag during march!
        P.add('arm_l_sh', r=self.arm_sh(t) - 12.0 * walk_on + 16.0 * g_lag['arm_swing'], x=-4.5 * tip_w)
        P.add('arm_l_el', r=self.arm_el(t) - 6.0 * walk_on + 12.0 * g_lag2['arm_swing'])
        P.add('pincer_wrist', r=self.wrist(t) + 7.0 * g_lag2['arm_swing'])
        _set_jaws(P, 4.0 - 14.0 * tip_w + 3.0 * abs(g_lag['arm_swing']))

        # Rear arm stays socket-locked during bow & drives lively lantern stride counter-swing during march!
        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=5.5 * max(0.0, bow_w) - 11.0 * g_lag['arm_swing'],
            el_local_r=-3.5 - 12.5 * g_lag2['arm_swing'],
        )

        fade = 1.0 - smooth(seg(t, 1.24, self.dur))
        f = _make_frame(P, tint=(1.0, 1.0, 1.0, fade), spring_mix=1.0)
        _apply_mood_glows(
            f,
            visor=0.70 + 0.30 * max(0.0, bow_w),
            meter=0.72 + 0.28 * bell(t, 0.48, 0.22),
            cap=0.66 + 0.34 * tip_w,
            lantern=0.84 + 0.16 * max(0.0, bow_w),
            rgb=GOLD_RGB,
        )
        return f


# ----------------------------------------------------------------------------- 5. alert (1.00s)
class Alert:
    """Provoked Alarm Transform (1.00s, idle_loop(0) -> hostile_idle_loop(0)):
    - Explosive shock recoil (`cap` launches +44px tilting back -26° with crisp double clatter-bounce!)
    - Wide aggressive lunge stomp into `hostile_idle_loop(0)` with crimson visor/cap/meter/lantern flare,
      staggered glaring head, and twin snapping crimson pincer clamps!"""

    def __init__(self) -> None:
        dur = 1.00
        self.dur = dur
        # 1. Hips / body_root recoil tall in shock & aggressive lunge stomp FIRST
        self.dx = C(
            (0.00, 0.0, 'go'), (0.12, 24.0, 'hit3'), (0.21, 26.5),
            (0.42, -28.0, 'hit3'), (0.50, -30.5), (0.76, _HOSTILE_DX + 3.0),
            (dur, _HOSTILE_DX, 'stop'),
        )
        self.dy = C(
            (0.00, _CALM_DY, 'go'), (0.13, -11.0, 'hit'), (0.22, -14.0),
            (0.42, -38.0, 'hit3'), (0.50, -41.0), (0.78, _HOSTILE_DY + 2.5),
            (dur, _HOSTILE_DY, 'stop'),
        )
        self.hip = C(
            (0.00, 0.0, 'go'), (0.12, -6.5, 'hit'), (0.21, -7.2),
            (0.42, 7.2, 'hit'), (0.51, 8.0), (0.78, _HOSTILE_HIP_R - 0.8),
            (dur, _HOSTILE_HIP_R, 'stop'),
        )
        # 2. Torso snaps +0.03s later
        self.torso = C(
            (0.00, 0.0, 'go'), (0.15, -14.5, 'hit3'), (0.24, -15.8),
            (0.45, 14.5, 'hit3'), (0.54, 16.0), (0.80, _HOSTILE_TORSO_R - 1.4),
            (dur, _HOSTILE_TORSO_R, 'stop'),
        )
        # 3. Neck & glaring head lag +0.05s / +0.08s
        self.neck = C(
            (0.00, 0.0, 'go'), (0.17, -13.5, 'hit'), (0.26, -14.8),
            (0.47, 15.0, 'hit'), (0.57, 16.5), (0.82, _HOSTILE_NECK_R - 1.2),
            (dur, _HOSTILE_NECK_R, 'stop'),
        )
        self.head = C(
            (0.00, 0.0, 'go'), (0.19, 15.0, 'hit'), (0.28, 16.5),
            (0.49, -16.8, 'hit'), (0.59, -18.5), (0.84, _HOSTILE_HEAD_R + 1.5),
            (dur, _HOSTILE_HEAD_R, 'stop'),
        )
        # 4. Signature +44px shock cap launch tilting -26° -> slam -> crisp double clatter-bounce!
        self.cap_y = C(
            (0.00, 0.0, 'go'), (0.16, 44.0), (0.28, 35.0),
            (0.44, 0.0, 'hit3'), (0.52, 14.0), (0.60, 0.0, 'hit'),
            (0.67, 6.5), (0.74, 0.0, 'hit'), (dur, 0.0),
        )
        self.cap_r = C(
            (0.00, 0.0, 'go'), (0.16, -26.0), (0.29, -18.0),
            (0.45, 11.5, 'hit'), (0.55, 0.5), (0.65, 8.0), (0.82, _HOSTILE_CAP_R - 0.8),
            (dur, _HOSTILE_CAP_R, 'stop'),
        )
        # 5. Cascading pincer arm recoil -> twin snapping crimson clamps @ 0.52s & 0.74s!
        self.arm_sh = C(
            (0.00, 0.0, 'go'), (0.14, 17.0, 'hit'), (0.24, 19.0),
            (0.40, -35.0), (0.50, -22.0, 'hit'), (0.63, -33.0),
            (0.72, -19.0, 'hit'), (0.88, _HOSTILE_ARM_L_SH + 2.0), (dur, _HOSTILE_ARM_L_SH, 'stop'),
        )
        self.arm_el = C(
            (0.00, 0.0, 'go'), (0.17, 16.0, 'hit'), (0.27, 19.0),
            (0.43, -16.0), (0.515, -5.0, 'hit'), (0.66, -16.0),
            (0.735, -5.0, 'hit'), (0.90, _HOSTILE_ARM_L_EL + 1.5), (dur, _HOSTILE_ARM_L_EL, 'stop'),
        )
        self.wrist = C(
            (0.00, 0.0), (0.18, 13.0), (0.43, -18.0), (0.52, 12.0, 'hit3'),
            (0.64, -15.0), (0.74, 11.5, 'hit3'), (0.90, _HOSTILE_WRIST - 1.5), (dur, _HOSTILE_WRIST, 'stop'),
        )
        self.jaw = C(
            (0.00, 4.0), (0.16, 24.0, 'hit'), (0.43, 26.0), (0.52, -22.0, 'hit3'),
            (0.64, 24.0), (0.74, -22.0, 'hit3'), (0.90, 11.5), (dur, _HOSTILE_JAW, 'stop'),
        )
        # 6. Rear lantern arm swings dynamically inside socket!
        self.rear_sh_w = C(
            (0.00, 0.0), (0.17, -10.5), (0.27, -12.0),
            (0.48, 10.5), (0.58, 12.0), (0.82, 2.0), (dur, _HOSTILE_REAR_SH_W, 'stop'),
        )
        self.rear_el = C(
            (0.00, 0.0), (0.20, 11.0), (0.30, 13.0),
            (0.51, -14.0), (0.61, -16.0), (0.84, -4.5), (dur, _HOSTILE_REAR_EL, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        fl_x, fl_y, fl_r = step_profile(t, 0.22, 0.20, _HOSTILE_FOOT_L, lift=36.0)
        fr_x, fr_y, fr_r = step_profile(t, 0.27, 0.16, _HOSTILE_FOOT_R, lift=16.0)

        trem = window(t, 0.11, 0.17, 0.34, 0.42)
        stomp_shk = shake(t, 0.42, 1.0, freq=12.5, decay=8.5)
        c1_shk = shake(t, 0.52, 0.80, freq=14.0, decay=11.0)
        c2_shk = shake(t, 0.74, 0.90, freq=14.0, decay=11.0)
        hat_shk = shake(t, 0.60, 0.65, freq=15.0, decay=12.0)
        shk = stomp_shk + c1_shk + c2_shk

        body_dx = self.dx(t) + 2.4 * stomp_shk + 1.8 * trem * buzz(t, 19.0, 0.3)
        body_dy = self.dy(t) - 2.8 * stomp_shk
        hip_r = self.hip(t)
        torso_r = self.torso(t) + 2.8 * shk + 1.4 * trem * buzz(t, 17.0, 1.1)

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

        shx = lerp(-3.6, _HOSTILE_TORSO_SHX, smooth(seg(t, 0.20, 0.48))) * smooth(seg(t, 0.0, 0.14))
        P.add(
            'torso',
            r=torso_r,
            shx=shx,
            sx=-0.022 * bell(t, 0.16, 0.12) + 0.028 * bell(t, 0.44, 0.09),
            sy=0.026 * bell(t, 0.16, 0.12) - 0.024 * bell(t, 0.44, 0.09),
        )
        P.add('neck', r=self.neck(t) + 1.8 * stomp_shk)
        P.add('head', r=self.head(t) + 2.4 * shk + 1.6 * trem * buzz(t, 20.0, 0.8))
        P.add(
            'cap',
            y=self.cap_y(t),
            r=self.cap_r(t) + 5.0 * stomp_shk + 3.2 * hat_shk + 2.2 * c2_shk + 3.8 * trem * buzz(t, 22.0, 1.8),
        )

        P.add('arm_l_sh', r=self.arm_sh(t), x=8.0 * bell(t, 0.15, 0.12) - 8.0 * bell(t, 0.52, 0.14))
        P.add('arm_l_el', r=self.arm_el(t))
        P.add('pincer_wrist', r=self.wrist(t) + 3.2 * (c1_shk + c2_shk))
        _set_jaws(P, self.jaw(t) + 3.2 * (c1_shk + c2_shk))

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=self.rear_sh_w(t),
            el_local_r=self.rear_el(t),
            sh_x=-2.4 * smooth(seg(t, 0.18, 0.48)),
        )

        c1 = bell(t, 0.52, 0.058)
        c2 = bell(t, 0.74, 0.058)
        sl_a = clamp(max(c1, c2) * 0.88)
        P.add('punch_spark', s=-0.36 + 0.34 * sl_a, r=-18.0 * c1 + 16.0 * c2)

        red_mix = ease_out(seg(t, 0.12, 0.34))
        rgb = (
            lerp(AMBER_RGB[0], CRIMSON_RGB[0], red_mix),
            lerp(AMBER_RGB[1], CRIMSON_RGB[1], red_mix),
            lerp(AMBER_RGB[2], CRIMSON_RGB[2], red_mix),
        )
        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.20))
        _apply_mood_glows(
            f,
            visor=0.62 + 0.38 * red_mix,
            meter=0.58 + 0.42 * red_mix,
            cap=0.54 + 0.46 * red_mix,
            lantern=0.80 + 0.20 * max(red_mix, max(c1, c2)),
            rgb=rgb,
            lantern_rgb=ORANGE_RED_RGB if red_mix > 0.42 else AMBER_RGB,
        )
        f.extra.setdefault('slot_rgba', {})['punch_spark'] = (
            SLASH_CRIMSON_RGB[0], SLASH_CRIMSON_RGB[1], SLASH_CRIMSON_RGB[2], sl_a,
        )
        return f


# ----------------------------------------------------------------------------- 6. cast (1.30s, hit @ 0.62s)
class Cast:
    """Signature FARE_EVASION move (1.30s, hit @ 0.62s):
    - Living deepening belly-coil (0.00..0.44s): continuously compressing knees & leaning back while
      spreading pincer jaws wide, punctuated by 3 crisp micro-recoil belly pulses launching 3 painted
      Scrap Tickets (`ticket_1`, `ticket_2`, `ticket_3`) cleanly forward-left below visor level!
    - Explosive front step & staggered hip->torso->shoulder->elbow-drag-then-whip->wrist/jaw flourish
      crushing shut at `0.62s` (`hit`) with blazing `punch_spark` + billowing lantern whip!
    - Organic living follow-through (zero frozen concrete hold!) & elastic two-stage recovery!"""

    def __init__(self) -> None:
        dur = 1.30
        self.dur = dur
        # 1. Hips & stomp: continuously deepen coil (0.00..0.44s), snap FIRST (0.58s), glide follow-through (0.72s)!
        self.dx = C(
            (0.00, _HOSTILE_DX), (0.19, 13.0), (0.44, 22.0),
            (0.58, -58.0, 'hit3'), (0.72, -66.0), (0.88, -54.0),
            (1.14, _HOSTILE_DX + 4.0), (dur, _HOSTILE_DX, 'stop'),
        )
        self.dy = C(
            (0.00, _HOSTILE_DY), (0.18, -17.0), (0.44, -22.0),
            (0.58, -40.0, 'hit3'), (0.72, -45.5), (0.88, -34.0),
            (1.15, _HOSTILE_DY + 2.5), (dur, _HOSTILE_DY, 'stop'),
        )
        self.hip = C(
            (0.00, _HOSTILE_HIP_R), (0.20, -4.5), (0.44, -7.8),
            (0.58, 7.6, 'hit3'), (0.72, 8.8), (0.90, 5.5),
            (1.15, _HOSTILE_HIP_R - 0.8), (dur, _HOSTILE_HIP_R, 'stop'),
        )
        # 2. Torso lags +0.03s behind hips, continuously coiling back then lashing forward!
        self.torso = C(
            (0.00, _HOSTILE_TORSO_R), (0.22, -7.8), (0.46, -11.4),
            (0.61, 17.5, 'hit3'), (0.74, 20.5), (0.92, 12.2),
            (1.17, _HOSTILE_TORSO_R - 1.6), (dur, _HOSTILE_TORSO_R, 'stop'),
        )
        self.shx = C(
            (0.00, _HOSTILE_TORSO_SHX), (0.22, -2.2), (0.46, -3.0),
            (0.61, 5.0, 'hit3'), (0.74, 5.8), (0.94, 3.0),
            (dur, _HOSTILE_TORSO_SHX, 'stop'),
        )
        # 3. Neck & head lag torso (+0.02s / +0.04s)
        self.neck = C(
            (0.00, _HOSTILE_NECK_R), (0.24, -6.5), (0.48, -11.5),
            (0.63, 16.0, 'hit'), (0.77, 18.2), (0.96, 11.2),
            (1.19, _HOSTILE_NECK_R - 1.2), (dur, _HOSTILE_NECK_R, 'stop'),
        )
        self.head = C(
            (0.00, _HOSTILE_HEAD_R), (0.26, 4.0), (0.50, 8.5),
            (0.65, -18.5, 'hit'), (0.79, -20.8), (0.98, -13.0),
            (1.21, _HOSTILE_HEAD_R + 1.5), (dur, _HOSTILE_HEAD_R, 'stop'),
        )
        # 4. Successive pincer whip: shoulder (-74° @ 0.45s -> -48° @ 0.60s) ->
        #    elbow DRAGS (+34° @ 0.48s -> +30° @ 0.53s) then WHIPS (-8° @ 0.615s -> -14° follow-through) ->
        #    wrist & jaws crush shut @ 0.62s!
        self.arm_sh = C(
            (0.00, _HOSTILE_ARM_L_SH), (0.22, -58.0), (0.45, -74.0),
            (0.60, -48.0, 'hit3'), (0.73, -42.0), (0.92, -38.0),
            (1.16, _HOSTILE_ARM_L_SH + 2.2), (dur, _HOSTILE_ARM_L_SH, 'stop'),
        )
        self.arm_sh_x = C(
            (0.00, 0.0), (0.22, 8.0), (0.45, 12.0),
            (0.60, -15.0, 'hit3'), (0.73, -17.0), (0.96, -5.0),
            (dur, 0.0, 'stop'),
        )
        self.arm_el = C(
            (0.00, _HOSTILE_ARM_L_EL), (0.25, 22.0), (0.48, 34.0), (0.53, 30.0),
            (0.615, -8.0, 'hit3'), (0.74, -14.0), (0.95, -12.0),
            (1.18, _HOSTILE_ARM_L_EL + 1.5), (dur, _HOSTILE_ARM_L_EL, 'stop'),
        )
        self.wrist = C(
            (0.00, _HOSTILE_WRIST), (0.28, -18.0), (0.51, -25.0),
            (0.62, 18.0, 'hit3'), (0.75, 21.0), (0.96, 4.0),
            (1.19, _HOSTILE_WRIST - 1.5), (dur, _HOSTILE_WRIST, 'stop'),
        )
        self.jaw = C(
            (0.00, _HOSTILE_JAW), (0.24, 24.0), (0.52, 30.0),
            (0.62, -26.0, 'hit3'), (0.74, -22.0), (0.94, -10.0),
            (1.15, _HOSTILE_JAW + 2.0), (dur, _HOSTILE_JAW, 'stop'),
        )
        # 5. Rear lantern arm counter-swings low during coil then whips up-back on lunge (socket-safe!)
        self.rear_sh_w = C(
            (0.00, _HOSTILE_REAR_SH_W), (0.24, -7.5), (0.47, -11.0),
            (0.64, 12.0), (0.78, 13.5), (1.00, 5.0),
            (1.18, _HOSTILE_REAR_SH_W - 1.5), (dur, _HOSTILE_REAR_SH_W, 'stop'),
        )
        self.rear_el = C(
            (0.00, _HOSTILE_REAR_EL), (0.28, 8.0), (0.50, 12.0),
            (0.68, 16.0), (0.82, 20.0), (1.04, 1.0),
            (1.20, _HOSTILE_REAR_EL - 1.5), (dur, _HOSTILE_REAR_EL, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        st1_x, st1_y, st1_r = step_profile(t, 0.44, 0.16, -44.0, lift=38.0)
        st2_x, st2_y, st2_r = step_profile(t, 0.88, 0.24, 44.0, lift=24.0)

        # 3 crisp micro-recoil belly pulses synchronized with ticket_1 (0.24s), ticket_2 (0.33s), ticket_3 (0.42s)!
        p1 = bell(t, 0.24, 0.040)
        p2 = bell(t, 0.33, 0.040)
        p3 = bell(t, 0.42, 0.040)
        chug = p1 + p2 + p3
        chug_shk = (
            shake(t, 0.24, 0.65, freq=17.0, decay=15.0)
            + shake(t, 0.33, 0.70, freq=17.0, decay=15.0)
            + shake(t, 0.42, 0.75, freq=17.0, decay=15.0)
        )
        hit_shk = shake(t, 0.62, 1.0, freq=12.5, decay=7.0)

        body_dx = self.dx(t) + 5.2 * chug + 3.0 * hit_shk
        body_dy = self.dy(t) - 3.2 * chug - 2.6 * hit_shk
        hip_r = self.hip(t) - 1.4 * chug
        torso_r = self.torso(t) - 3.6 * chug + 2.0 * chug_shk + 3.2 * hit_shk

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(_HOSTILE_FOOT_L + st1_x + st2_x, max(st1_y, st2_y)),
            foot_r_off=(_HOSTILE_FOOT_R, 0.0),
            ankle_l_deg=st1_r + st2_r,
            ankle_r_deg=0.0,
        )

        # Crisp belly dispenser squash-pop on each ticket eject + impact squash @ 0.62s!
        P.add(
            'torso',
            r=torso_r,
            sx=-0.030 * chug + 0.032 * bell(t, 0.62, 0.08),
            sy=0.034 * chug - 0.028 * bell(t, 0.62, 0.08),
            shx=self.shx(t) - 1.2 * chug,
        )
        P.add('neck', r=self.neck(t) - 1.6 * chug + 1.8 * hit_shk)
        P.add('head', r=self.head(t) + 2.2 * chug + 2.8 * hit_shk)
        P.add(
            'cap',
            y=4.2 * chug + 9.5 * bell(t, 0.66, 0.12),
            r=_HOSTILE_CAP_R - 8.5 * bell(t, 0.36, 0.18) + 8.5 * bell(t, 0.66, 0.14) + 5.8 * hit_shk,
        )

        P.add('arm_l_sh', r=self.arm_sh(t) - 2.2 * chug, x=self.arm_sh_x(t))
        P.add('arm_l_el', r=self.arm_el(t))
        P.add('pincer_wrist', r=self.wrist(t) + 4.0 * hit_shk)
        _set_jaws(P, self.jaw(t) + 4.0 * hit_shk)

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=self.rear_sh_w(t),
            el_local_r=self.rear_el(t),
            sh_x=-3.2 * bell(t, 0.38, 0.18) - 2.0,
        )

        sl_a = bell(t, 0.62, 0.092)
        sl_rot = lerp(-26.0, 28.0, seg(t, 0.53, 0.71))
        P.add('punch_spark', s=-0.06 + 0.34 * sl_a, r=sl_rot)

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.20))
        _apply_mood_glows(
            f,
            visor=0.90 + 0.10 * max(chug, sl_a),
            meter=0.88 + 0.12 * max(chug, sl_a),
            cap=0.88 + 0.12 * sl_a,
            lantern=0.88 + 0.12 * sl_a,
            rgb=CRIMSON_RGB,
            lantern_rgb=ORANGE_RED_RGB,
        )
        sr = f.extra.setdefault('slot_rgba', {})
        sr['punch_spark'] = (SLASH_WARM_RGB[0], SLASH_WARM_RGB[1], SLASH_WARM_RGB[2], clamp(sl_a))

        _ticket_flight(P, sr, 'ticket_1', t, 0.24, 0.68, -560.0, -25.0, 58.0, -320.0)
        _ticket_flight(P, sr, 'ticket_2', t, 0.33, 0.68, -630.0, -85.0, 42.0, 270.0)
        _ticket_flight(P, sr, 'ticket_3', t, 0.42, 0.68, -520.0, -140.0, 28.0, -240.0)
        return f


# ----------------------------------------------------------------------------- 7. attack (1.15s, hit @ 0.48s)
class Attack:
    """HEAVY_SLAM / Emergency Brake Heavy Pincer Crush (1.15s, hit @ 0.48s):
    - Towering living rising hoist (0.00..0.33s): continuously rising tall, coiling torso & hoisting
      giant pincer overhead while rear lantern arm drops low as heavy counterweight!
    - Thunderous front-boot stomp -> cascading hip (0.46s) -> torso (0.48s, impact squash sx+0.04/sy-0.04!) ->
      shoulder (0.46s) -> elbow drag-then-whip (0.475s) -> wrist/jaw crush (0.48s) with blazing `punch_spark`!
    - Conductor `cap` hops +18px off his head from impact shock and clangs back down 0.12s later (0.60s)
      with metallic micro-bounce!
    - Weighty effortful bottom-up uncurl (legs/hips -> torso -> arm -> head) with elastic overshoot!"""

    def __init__(self) -> None:
        dur = 1.15
        self.dur = dur
        # 1. Hips & stomp land FIRST (0.46s) -> deep weighty squat follow-through (0.60s) -> bottom-up uncurl!
        self.dx = C(
            (0.00, _HOSTILE_DX), (0.16, 17.0), (0.33, 33.0),
            (0.46, -62.0, 'hit3'), (0.60, -68.5), (0.76, -56.0),
            (1.01, _HOSTILE_DX + 4.0), (dur, _HOSTILE_DX, 'stop'),
        )
        self.dy = C(
            (0.00, _HOSTILE_DY), (0.17, -15.5), (0.33, -11.5),
            (0.46, -43.0, 'hit3'), (0.60, -48.0), (0.78, -36.0),
            (1.02, _HOSTILE_DY + 2.5), (dur, _HOSTILE_DY, 'stop'),
        )
        self.hip = C(
            (0.00, _HOSTILE_HIP_R), (0.17, -4.8), (0.32, -8.2),
            (0.46, 8.0, 'hit3'), (0.60, 9.2), (0.80, 5.8),
            (1.03, _HOSTILE_HIP_R - 0.8), (dur, _HOSTILE_HIP_R, 'stop'),
        )
        # 2. Torso lags +0.02s behind hips on strike, +0.04s on weighty uncurl
        self.torso = C(
            (0.00, _HOSTILE_TORSO_R), (0.19, -8.5), (0.34, -13.2),
            (0.48, 19.0, 'hit3'), (0.62, 22.0), (0.82, 13.0),
            (1.06, _HOSTILE_TORSO_R - 1.6), (dur, _HOSTILE_TORSO_R, 'stop'),
        )
        self.shx = C(
            (0.00, _HOSTILE_TORSO_SHX), (0.19, -2.2), (0.34, -3.2),
            (0.48, 5.2, 'hit3'), (0.62, 6.0), (0.84, 3.0),
            (dur, _HOSTILE_TORSO_SHX, 'stop'),
        )
        # 3. Neck & head lag torso (+0.02s / +0.04s)
        self.neck = C(
            (0.00, _HOSTILE_NECK_R), (0.21, -7.8), (0.36, -13.0),
            (0.50, 17.5, 'hit'), (0.64, 19.5), (0.86, 11.5),
            (1.08, _HOSTILE_NECK_R - 1.2), (dur, _HOSTILE_NECK_R, 'stop'),
        )
        self.head = C(
            (0.00, _HOSTILE_HEAD_R), (0.23, 4.8), (0.38, 8.8),
            (0.52, -19.5, 'hit'), (0.66, -21.5), (0.88, -13.0),
            (1.10, _HOSTILE_HEAD_R + 1.5), (dur, _HOSTILE_HEAD_R, 'stop'),
        )
        # 4. Towering rising hoist -> cascading shoulder (0.46s) -> elbow drag (+36° @ 0.40s) then whip (0.475s) ->
        #    wrist/jaw crush (0.48s) -> heavy dragging uncurl!
        self.arm_sh = C(
            (0.00, _HOSTILE_ARM_L_SH), (0.17, -56.0), (0.34, -86.0),
            (0.46, -48.0, 'hit3'), (0.60, -42.0), (0.84, -38.0),
            (1.06, _HOSTILE_ARM_L_SH + 2.4), (dur, _HOSTILE_ARM_L_SH, 'stop'),
        )
        self.arm_sh_x = C(
            (0.00, 0.0), (0.17, 7.0), (0.34, 12.0),
            (0.46, -17.0, 'hit3'), (0.60, -19.0), (0.86, -6.0),
            (dur, 0.0, 'stop'),
        )
        self.arm_el = C(
            (0.00, _HOSTILE_ARM_L_EL), (0.20, 22.0), (0.36, 38.0), (0.40, 35.0),
            (0.475, -6.0, 'hit3'), (0.61, -12.0), (0.88, -12.0),
            (1.08, _HOSTILE_ARM_L_EL + 1.8), (dur, _HOSTILE_ARM_L_EL, 'stop'),
        )
        self.wrist = C(
            (0.00, _HOSTILE_WRIST), (0.22, -18.0), (0.38, -26.0),
            (0.48, 20.0, 'hit3'), (0.62, 23.0), (0.88, 5.0),
            (1.09, _HOSTILE_WRIST - 1.6), (dur, _HOSTILE_WRIST, 'stop'),
        )
        self.jaw = C(
            (0.00, _HOSTILE_JAW), (0.20, 25.0), (0.38, 32.0),
            (0.48, -28.0, 'hit3'), (0.60, -24.0), (0.86, -10.0),
            (1.04, _HOSTILE_JAW + 2.0), (dur, _HOSTILE_JAW, 'stop'),
        )
        # 5. Signature impact-shock cap hop (+18px!) clanging back down 0.12s later (0.60s) + micro-bounce!
        self.cap_y = C(
            (0.00, 0.0), (0.47, 0.0, 'stop'), (0.54, 18.0),
            (0.60, 0.0, 'hit3'), (0.66, 4.8), (0.71, 0.0, 'hit'), (dur, 0.0),
        )
        self.cap_r = C(
            (0.00, _HOSTILE_CAP_R), (0.24, -7.5), (0.37, -11.5),
            (0.54, 14.5), (0.60, 2.5, 'hit'), (0.68, 7.5),
            (1.04, _HOSTILE_CAP_R - 1.0), (dur, _HOSTILE_CAP_R, 'stop'),
        )
        # 6. Rear lantern counterweight arm drops low on hoist, whips up-back on crush (socket-safe!)
        self.rear_sh_w = C(
            (0.00, _HOSTILE_REAR_SH_W), (0.18, -7.5), (0.35, -12.0),
            (0.52, 12.5), (0.66, 14.0), (0.90, 5.5),
            (1.08, _HOSTILE_REAR_SH_W - 1.5), (dur, _HOSTILE_REAR_SH_W, 'stop'),
        )
        self.rear_el = C(
            (0.00, _HOSTILE_REAR_EL), (0.21, 7.5), (0.38, 12.0),
            (0.55, 16.5), (0.69, 21.0), (0.93, 0.0),
            (1.10, _HOSTILE_REAR_EL - 1.5), (dur, _HOSTILE_REAR_EL, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        st1_x, st1_y, st1_r = step_profile(t, 0.31, 0.15, -50.0, lift=42.0)
        st2_x, st2_y, st2_r = step_profile(t, 0.76, 0.24, 50.0, lift=24.0)

        coil = window(t, 0.15, 0.24, 0.32, 0.37)
        hit_shk = shake(t, 0.48, 1.0, freq=12.5, decay=6.5)
        clang_shk = shake(t, 0.60, 0.78, freq=15.5, decay=12.5)

        body_dx = self.dx(t) + 1.6 * coil * buzz(t, 18.0, 0.4) + 3.6 * hit_shk
        body_dy = self.dy(t) + 1.2 * coil * buzz(t, 16.0, 1.7) - 3.2 * hit_shk
        hip_r = self.hip(t)
        torso_r = self.torso(t) + 1.2 * coil * buzz(t, 15.0, 2.3) + 3.6 * hit_shk

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(_HOSTILE_FOOT_L + st1_x + st2_x, max(st1_y, st2_y)),
            foot_r_off=(_HOSTILE_FOOT_R, 0.0),
            ankle_l_deg=st1_r + st2_r,
            ankle_r_deg=0.0,
        )

        # Heavy pincer crush impact squash (sx +0.04, sy -0.04) @ 0.48s!
        P.add(
            'torso',
            r=torso_r,
            sx=-0.026 * coil + 0.040 * bell(t, 0.48, 0.085),
            sy=0.032 * coil - 0.040 * bell(t, 0.48, 0.085),
            shx=self.shx(t),
        )
        P.add('neck', r=self.neck(t) + 2.0 * hit_shk)
        P.add('head', r=self.head(t) + 1.4 * coil * buzz(t, 17.0, 0.9) + 3.2 * hit_shk)
        P.add('cap', y=self.cap_y(t), r=self.cap_r(t) + 6.0 * hit_shk + 3.8 * clang_shk)

        P.add('arm_l_sh', r=self.arm_sh(t) + 1.4 * coil * buzz(t, 19.0, 1.2), x=self.arm_sh_x(t))
        P.add('arm_l_el', r=self.arm_el(t))
        P.add('pincer_wrist', r=self.wrist(t) + 4.5 * hit_shk)
        _set_jaws(P, self.jaw(t) + 4.5 * hit_shk)

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=self.rear_sh_w(t),
            el_local_r=self.rear_el(t),
            sh_x=-3.5 * coil - 2.0,
        )

        sl_a = bell(t, 0.48, 0.098)
        sl_rot = lerp(-34.0, 36.0, seg(t, 0.39, 0.57))
        P.add('punch_spark', s=0.06 + 0.36 * sl_a, r=sl_rot)

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.20))
        _apply_mood_glows(
            f,
            visor=0.92 + 0.08 * max(coil, sl_a),
            meter=0.90 + 0.10 * max(coil, sl_a),
            cap=0.88 + 0.12 * sl_a,
            lantern=0.88 + 0.12 * sl_a,
            rgb=CRIMSON_RGB,
            lantern_rgb=ORANGE_RED_RGB,
        )
        f.extra.setdefault('slot_rgba', {})['punch_spark'] = (
            SLASH_WARM_RGB[0], SLASH_WARM_RGB[1], SLASH_WARM_RGB[2], clamp(sl_a),
        )
        return f


# ----------------------------------------------------------------------------- 8. multi_attack (1.30s, hit @ 0.36s, 0.72s)
class MultiAttack:
    """DOUBLE_CLIP 2-hit Pincer Scissor-Dance Combo (1.30s, hits @ 0.36s, 0.72s):
    Continuous fluid 1-2 combo with ZERO dead pause between Hit 1 and Hit 2!
    - Hit 1 (0.36s): Snapping uppercut-horizontal pincer cleave (hips -> torso -> shoulder ->
      elbow drag-then-whip -> snapping jaws + upward `punch_spark`)!
    - Seamless dance pivot (0.41..0.58s): Hit 1 uppercut momentum flows directly UP-BACK into
      Hit 2 overhead hoist while stepping deeper!
    - Hit 2 (0.72s): Pivot-stomp overhead cross-cleave with deeper crush, reversed `punch_spark`,
      cap shock hop, billowing lantern counter-whip, and dramatic trailing elastic recovery!"""

    def __init__(self) -> None:
        dur = 1.30
        self.dur = dur
        # 1. Continuous rhythmic 1-2 footwork & hip drive (NO dead pause!)
        self.dx = C(
            (0.00, _HOSTILE_DX), (0.14, 12.0), (0.33, -46.0, 'hit3'), (0.42, -50.0),
            (0.54, 4.0), (0.69, -62.0, 'hit3'), (0.81, -67.5), (0.96, -54.0),
            (1.16, _HOSTILE_DX + 3.5), (dur, _HOSTILE_DX, 'stop'),
        )
        self.dy = C(
            (0.00, _HOSTILE_DY), (0.14, -19.5), (0.33, -33.0, 'hit3'), (0.42, -35.5),
            (0.54, -17.5), (0.69, -42.0, 'hit3'), (0.81, -46.5), (0.96, -34.0),
            (1.16, _HOSTILE_DY + 2.0), (dur, _HOSTILE_DY, 'stop'),
        )
        self.hip = C(
            (0.00, _HOSTILE_HIP_R), (0.14, -4.0), (0.33, 6.6, 'hit'), (0.42, 7.2),
            (0.54, -5.5), (0.69, 8.0, 'hit3'), (0.81, 9.0), (0.98, 5.5),
            (1.17, _HOSTILE_HIP_R - 0.8), (dur, _HOSTILE_HIP_R, 'stop'),
        )
        # 2. Torso torques cleanly +0.02s behind hips
        self.torso = C(
            (0.00, _HOSTILE_TORSO_R), (0.16, -7.8), (0.35, 13.5, 'hit3'), (0.44, 15.0),
            (0.56, -11.8), (0.71, 18.5, 'hit3'), (0.83, 21.0), (1.00, 12.2),
            (1.18, _HOSTILE_TORSO_R - 1.5), (dur, _HOSTILE_TORSO_R, 'stop'),
        )
        self.shx = C(
            (0.00, _HOSTILE_TORSO_SHX), (0.16, -2.8), (0.35, 4.2, 'hit'), (0.44, 4.6),
            (0.56, -3.6), (0.71, 5.2, 'hit3'), (0.83, 5.8), (1.02, 2.8),
            (dur, _HOSTILE_TORSO_SHX, 'stop'),
        )
        # 3. Neck & head lag torso
        self.neck = C(
            (0.00, _HOSTILE_NECK_R), (0.18, -5.5), (0.37, 13.5, 'hit'), (0.46, 14.8),
            (0.58, -8.5), (0.73, 17.0, 'hit'), (0.86, 18.8), (1.04, 11.2),
            (1.20, _HOSTILE_NECK_R - 1.0), (dur, _HOSTILE_NECK_R, 'stop'),
        )
        self.head = C(
            (0.00, _HOSTILE_HEAD_R), (0.19, 3.2), (0.39, -15.5, 'hit'), (0.48, -16.8),
            (0.60, 5.5), (0.75, -19.2, 'hit'), (0.88, -20.8), (1.06, -12.5),
            (1.22, _HOSTILE_HEAD_R + 1.5), (dur, _HOSTILE_HEAD_R, 'stop'),
        )
        # 4. Seamless 1-2 Scissor-Dance Pincer Cascade:
        #    Hit 1: uppercut-horizontal cleave (-44° -> -66° sh @ 0.34s -> -70° follow-through) with elbow whip!
        #    Pivot: flows smoothly UP into towering overhead hoist (-84° sh @ 0.54s, +34° el @ 0.57s)!
        #    Hit 2: heavy downward overhead cross-cleave (-42° sh @ 0.70s -> -36° follow-through) with elbow snap!
        self.arm_sh = C(
            (0.00, _HOSTILE_ARM_L_SH), (0.15, -44.0), (0.34, -66.0, 'hit3'), (0.41, -70.0),
            (0.54, -84.0), (0.70, -42.0, 'hit3'), (0.82, -36.0), (1.00, -34.0),
            (1.18, _HOSTILE_ARM_L_SH + 2.0), (dur, _HOSTILE_ARM_L_SH, 'stop'),
        )
        self.arm_sh_x = C(
            (0.00, 0.0), (0.15, 9.0), (0.34, -14.0, 'hit3'), (0.42, -15.5),
            (0.54, 11.0), (0.70, -17.0, 'hit3'), (0.82, -18.5), (1.04, -4.0),
            (dur, 0.0, 'stop'),
        )
        self.arm_el = C(
            (0.00, _HOSTILE_ARM_L_EL), (0.17, 24.0), (0.24, 22.0),
            (0.355, -22.0, 'hit3'), (0.43, -24.0), (0.57, 34.0), (0.63, 31.0),
            (0.715, -8.0, 'hit3'), (0.84, -14.0), (1.04, -12.0),
            (1.20, _HOSTILE_ARM_L_EL + 1.5), (dur, _HOSTILE_ARM_L_EL, 'stop'),
        )
        self.wrist = C(
            (0.00, _HOSTILE_WRIST), (0.18, -18.0), (0.36, 13.0, 'hit3'), (0.44, 15.0),
            (0.58, -24.0), (0.72, 20.0, 'hit3'), (0.84, 22.0), (1.04, 4.0),
            (1.21, _HOSTILE_WRIST - 1.5), (dur, _HOSTILE_WRIST, 'stop'),
        )
        self.jaw = C(
            (0.00, _HOSTILE_JAW), (0.18, 25.0), (0.36, -24.0, 'hit3'), (0.43, -16.0),
            (0.57, 30.0), (0.72, -28.0, 'hit3'), (0.83, -22.0), (1.02, -8.0),
            (1.18, _HOSTILE_JAW + 2.0), (dur, _HOSTILE_JAW, 'stop'),
        )
        # 5. Rear lantern arm counter-swings dynamically in 1-2 dance rhythm (socket-safe!)
        self.rear_sh_w = C(
            (0.00, _HOSTILE_REAR_SH_W), (0.18, -6.5), (0.38, 10.5),
            (0.56, -10.0), (0.74, 13.0), (0.86, 14.0), (1.06, 5.0),
            (1.20, _HOSTILE_REAR_SH_W - 1.5), (dur, _HOSTILE_REAR_SH_W, 'stop'),
        )
        self.rear_el = C(
            (0.00, _HOSTILE_REAR_EL), (0.22, 6.0), (0.42, 13.0),
            (0.60, 8.0), (0.78, 18.0), (0.90, 21.0), (1.10, -1.0),
            (1.22, _HOSTILE_REAR_EL - 1.5), (dur, _HOSTILE_REAR_EL, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        s1_x, s1_y, s1_r = step_profile(t, 0.16, 0.17, -28.0, lift=28.0)
        s2_x, s2_y, s2_r = step_profile(t, 0.54, 0.15, -24.0, lift=36.0)
        s3_x, s3_y, s3_r = step_profile(t, 0.94, 0.24, 52.0, lift=24.0)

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
            foot_l_off=(_HOSTILE_FOOT_L + s1_x + s2_x + s3_x, max(s1_y, s2_y, s3_y)),
            foot_r_off=(_HOSTILE_FOOT_R, 0.0),
            ankle_l_deg=s1_r + s2_r + s3_r,
            ankle_r_deg=0.0,
        )

        P.add(
            'torso',
            r=torso_r,
            shx=self.shx(t),
            sx=0.026 * bell(t, 0.36, 0.065) + 0.034 * bell(t, 0.72, 0.075),
            sy=-0.022 * bell(t, 0.36, 0.065) - 0.030 * bell(t, 0.72, 0.075),
        )
        P.add('neck', r=self.neck(t) + 1.6 * shk)
        P.add('head', r=self.head(t) + 2.8 * shk)
        P.add(
            'cap',
            y=5.5 * bell(t, 0.39, 0.09) + 11.5 * bell(t, 0.76, 0.12),
            r=_HOSTILE_CAP_R + 6.5 * bell(t, 0.39, 0.11) + 9.5 * bell(t, 0.75, 0.14) + 5.8 * shk2,
        )

        P.add('arm_l_sh', r=self.arm_sh(t), x=self.arm_sh_x(t))
        P.add('arm_l_el', r=self.arm_el(t))
        P.add('pincer_wrist', r=self.wrist(t) + 4.2 * shk)
        _set_jaws(P, self.jaw(t) + 4.2 * shk)

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=self.rear_sh_w(t),
            el_local_r=self.rear_el(t),
            sh_x=-2.5,
        )

        sp1 = bell(t, 0.36, 0.084)
        sp2 = bell(t, 0.72, 0.092)
        sl_a = clamp(max(sp1, sp2) * 1.06)
        sl_rot = lerp(-30.0, 26.0, seg(t, 0.27, 0.44)) if t < 0.54 else lerp(32.0, -34.0, seg(t, 0.63, 0.81))
        P.add('punch_spark', s=-0.04 + 0.34 * sl_a, r=sl_rot)

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.20))
        _apply_mood_glows(
            f,
            visor=0.92 + 0.08 * max(sp1, sp2),
            meter=0.90 + 0.10 * max(sp1, sp2),
            cap=0.88 + 0.12 * max(sp1, sp2),
            lantern=0.88 + 0.12 * max(sp1, sp2),
            rgb=CRIMSON_RGB,
            lantern_rgb=ORANGE_RED_RGB,
        )
        f.extra.setdefault('slot_rgba', {})['punch_spark'] = (
            SLASH_WARM_RGB[0], SLASH_WARM_RGB[1], SLASH_WARM_RGB[2], sl_a,
        )
        return f


# ----------------------------------------------------------------------------- 9. power_up (1.15s)
class PowerUp:
    """Staggered Enforcer Surge (1.15s):
    - Deep knee brace -> cascading hips (0.38s) -> proud chest swell (0.42s) -> neck/head proud lift ->
      pincer arm hoist (sh 0.44s -> el drag-then-snap 0.48s) & authoritative clamp @ 0.58s ->
      smooth socket-safe brass lantern hoist with blazing golden flare -> living surge & elastic settle!"""

    def __init__(self) -> None:
        dur = 1.15
        self.dur = dur
        # 1. Knees & hips brace deep then launch tall FIRST!
        self.dx = C(
            (0.00, _HOSTILE_DX), (0.18, -23.0), (0.38, -2.0), (0.66, 1.5),
            (0.98, _HOSTILE_DX - 2.5), (dur, _HOSTILE_DX, 'stop'),
        )
        self.dy = C(
            (0.00, _HOSTILE_DY), (0.18, -38.0), (0.38, -11.5), (0.66, -9.5),
            (0.98, _HOSTILE_DY - 2.5), (dur, _HOSTILE_DY, 'stop'),
        )
        self.hip = C(
            (0.00, _HOSTILE_HIP_R), (0.18, 6.5), (0.38, -2.0), (0.66, -2.8),
            (0.99, _HOSTILE_HIP_R + 0.9), (dur, _HOSTILE_HIP_R, 'stop'),
        )
        # 2. Torso swells proudly +0.04s later
        self.torso = C(
            (0.00, _HOSTILE_TORSO_R), (0.21, 13.5), (0.42, -7.5), (0.69, -9.5),
            (1.02, _HOSTILE_TORSO_R + 1.6), (dur, _HOSTILE_TORSO_R, 'stop'),
        )
        # 3. Neck & head lift proudly (+0.06s / +0.09s)
        self.neck = C(
            (0.00, _HOSTILE_NECK_R), (0.23, 14.0), (0.45, -3.0), (0.72, -4.5),
            (1.04, _HOSTILE_NECK_R + 1.2), (dur, _HOSTILE_NECK_R, 'stop'),
        )
        self.head = C(
            (0.00, _HOSTILE_HEAD_R), (0.25, -16.0), (0.48, 0.5), (0.75, 2.5),
            (1.06, _HOSTILE_HEAD_R - 1.5), (dur, _HOSTILE_HEAD_R, 'stop'),
        )
        # 4. Pincer arm hoist cascade + authoritative clamp @ 0.58s!
        self.arm_l_sh = C(
            (0.00, _HOSTILE_ARM_L_SH), (0.22, -4.0), (0.44, -46.0), (0.68, -49.5),
            (1.03, _HOSTILE_ARM_L_SH + 2.2), (dur, _HOSTILE_ARM_L_SH, 'stop'),
        )
        self.arm_l_el = C(
            (0.00, _HOSTILE_ARM_L_EL), (0.25, 4.0), (0.48, -23.0), (0.71, -26.0),
            (1.05, _HOSTILE_ARM_L_EL + 1.8), (dur, _HOSTILE_ARM_L_EL, 'stop'),
        )
        self.wrist = C(
            (0.00, _HOSTILE_WRIST), (0.22, 6.0), (0.46, -20.0), (0.58, 13.5, 'hit3'),
            (0.74, -4.0), (1.04, _HOSTILE_WRIST - 1.5), (dur, _HOSTILE_WRIST, 'stop'),
        )
        self.jaw = C(
            (0.00, _HOSTILE_JAW), (0.46, 26.0), (0.58, -24.0, 'hit3'),
            (0.76, 11.5), (dur, _HOSTILE_JAW, 'stop'),
        )
        # 5. Smooth proud brass lantern hoist strictly inside brass cuff!
        self.rear_sh_w = C(
            (0.00, _HOSTILE_REAR_SH_W), (0.22, -5.5), (0.46, 11.5), (0.70, 13.0),
            (1.04, _HOSTILE_REAR_SH_W - 1.5), (dur, _HOSTILE_REAR_SH_W, 'stop'),
        )
        self.rear_el = C(
            (0.00, _HOSTILE_REAR_EL), (0.25, -14.0), (0.50, 20.0), (0.73, 23.0),
            (1.06, _HOSTILE_REAR_EL - 1.5), (dur, _HOSTILE_REAR_EL, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        surge = window(t, 0.24, 0.44, 0.72, 0.98)
        brace = bell(t, 0.20, 0.13)
        thrum = buzz(t, 16.0, 0.5) * surge
        sn_shk = shake(t, 0.58, 0.90, freq=13.0, decay=9.0)

        body_dx = self.dx(t)
        body_dy = self.dy(t)
        hip_r = self.hip(t)
        torso_r = self.torso(t) + 1.2 * thrum + 2.0 * sn_shk

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(_HOSTILE_FOOT_L, 0.0),
            foot_r_off=(_HOSTILE_FOOT_R, 0.0),
        )

        P.add(
            'torso',
            r=torso_r,
            sx=0.022 * brace - 0.026 * surge,
            sy=-0.020 * brace + 0.034 * surge,
            shx=_HOSTILE_TORSO_SHX + 2.2 * brace - 3.6 * surge,
        )
        P.add('neck', r=self.neck(t))
        P.add('head', r=self.head(t) + 1.8 * sn_shk)
        P.add(
            'cap',
            r=_HOSTILE_CAP_R - 7.0 * surge + 4.2 * shake(t, 0.42, 1.0, 10.5, 8.5) + 2.8 * sn_shk,
            y=10.5 * bell(t, 0.46, 0.14),
        )

        P.add('arm_l_sh', r=self.arm_l_sh(t), x=-6.0 * surge + 4.0 * brace)
        P.add('arm_l_el', r=self.arm_l_el(t))
        P.add('pincer_wrist', r=self.wrist(t) + 3.2 * sn_shk)
        _set_jaws(P, self.jaw(t) + 3.2 * sn_shk)

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=self.rear_sh_w(t),
            el_local_r=self.rear_el(t),
            sh_x=-2.0 + 2.0 * surge,
        )

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.20))
        _apply_mood_glows(
            f,
            visor=0.92 + 0.08 * surge,
            meter=0.98,
            cap=0.96,
            lantern=1.0,
            rgb=CRIMSON_RGB,
            lantern_rgb=GOLD_RGB,
        )
        return f


# ----------------------------------------------------------------------------- 10 & 11. hurt / hurt_hostile (0.55s)
class Hurt:
    """Staggered Whip-Recoil Flinch onto 100% flat planted boots (0.55s):
    - Hips & knees absorb blow FIRST (0.07s) -> torso snaps back (+0.03s) -> neck/head whip back (+0.06s) ->
      conductor `cap` jumps & double-bounces -> pincer shoulder->elbow->wrist whip back ->
      rear lantern arm lags into juicy pendulum whip -> staggered elastic recovery overshoot!"""

    def __init__(self, hostile: bool) -> None:
        dur = 0.55
        self.dur = dur
        self.hostile = hostile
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
        self.cap_y = C(
            (0.00, 0.0, 'go'), (0.13, 26.0 if hostile else 21.0),
            (0.27, 0.0, 'hit3'), (0.34, 7.0), (0.41, 0.0, 'hit'), (dur, 0.0),
        )
        self.cap_r = C(
            (0.00, 0.0, 'go'), (0.14, -24.0 if hostile else -19.0),
            (0.28, 5.5, 'hit'), (0.38, -3.5), (dur, 0.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        hh = self.hip_c(t)
        ht = self.torso_c(t)
        hd = self.head_c(t)
        ha_sh = self.arm_sh_c(t)
        ha_el = self.arm_el_c(t)
        shk = shake(t, 0.05, 1.0, freq=15.0, decay=10.5)
        cap_shk = shake(t, 0.27, 0.65, freq=15.0, decay=13.0)
        hos = self.hostile

        base_dx = _HOSTILE_DX if hos else 0.0
        base_dy = _HOSTILE_DY if hos else _CALM_DY
        base_hip = _HOSTILE_HIP_R if hos else 0.0
        base_torso = _HOSTILE_TORSO_R if hos else 0.0
        base_shx = _HOSTILE_TORSO_SHX if hos else 0.0
        foot_l = (_HOSTILE_FOOT_L, 0.0) if hos else (0.0, 0.0)
        foot_r = (_HOSTILE_FOOT_R, 0.0) if hos else (0.0, 0.0)

        body_dx = base_dx + 23.0 * hh + 2.4 * shk
        body_dy = base_dy - 9.0 * max(0.0, hh)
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
        P.add('neck', r=(_HOSTILE_NECK_R if hos else 0.0) - 13.5 * ht)
        P.add('head', r=(_HOSTILE_HEAD_R if hos else 0.0) + 19.0 * hd + 4.0 * shk)
        P.add(
            'cap',
            r=(_HOSTILE_CAP_R if hos else 0.0) + self.cap_r(t) + 6.0 * shk + 3.4 * cap_shk,
            y=self.cap_y(t),
        )

        P.add('arm_l_sh', r=(_HOSTILE_ARM_L_SH if hos else 0.0) + 21.0 * ha_sh, x=7.0 * max(0.0, ha_sh))
        P.add('arm_l_el', r=(_HOSTILE_ARM_L_EL if hos else 0.0) + 18.0 * ha_el)
        P.add('pincer_wrist', r=(_HOSTILE_WRIST if hos else 0.0) + 16.0 * ha_el + 3.2 * shk)
        _set_jaws(P, (_HOSTILE_JAW if hos else 4.0) + 15.0 * max(0.0, ha_el))

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=(_HOSTILE_REAR_SH_W if hos else 0.0) - 10.0 * ha_sh,
            el_local_r=(_HOSTILE_REAR_EL if hos else 0.0) + 15.0 * ha_el,
        )

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.16))
        f.bias['lantern'] = -16.0 * ha_el
        rgb = CRIMSON_RGB if hos else AMBER_RGB
        _apply_mood_glows(
            f,
            visor=0.92 - 0.50 * max(0.0, ht),
            meter=0.86 - 0.46 * max(0.0, ht),
            cap=0.82 - 0.46 * max(0.0, ht),
            lantern=0.84 - 0.34 * max(0.0, ht),
            rgb=rgb,
            lantern_rgb=ORANGE_RED_RGB if hos else AMBER_RGB,
        )
        return f


# ----------------------------------------------------------------------------- 12 & 13. summon / revive (0.85s)
class Summon:
    """Grounded bipedal 4-step zero-skate `walk_gait` entrance onto the carriage carpet (0.0000px stance drift!),
    with staggered torso counter-rotation, proud conductor arrival sweep, lively pincer & brass lantern
    stride swing, and crisp cap settle into exact `idle_loop(0)`!"""

    ENTER_STEPS = (
        ('L', 0.04, 0.19, -60.0, 28.0),
        ('R', 0.23, 0.20, -120.0, 32.0),
        ('L', 0.43, 0.20, -120.0, 32.0),
        ('R', 0.63, 0.18, -60.0, 24.0),
    )

    def __init__(self) -> None:
        self.dur = 0.85
        self.neck_turn = C((0.00, -4.0), (0.36, -3.5), (0.65, 3.0), (0.77, -0.8), (self.dur, 0.0, 'stop'))
        self.head_turn = C((0.00, 3.5), (0.38, 4.0), (0.68, -2.8), (0.79, 1.0), (self.dur, 0.0, 'stop'))

    def __call__(self, t: float) -> Frame:
        P = Pose()
        u = clamp(t / self.dur)
        g = walk_gait(t, self.ENTER_STEPS, vault_amp=3.8, dip_amp=2.6)
        g_lag = walk_gait(max(0.0, t - 0.05), self.ENTER_STEPS, vault_amp=3.8, dip_amp=2.6)
        g_lag2 = walk_gait(max(0.0, t - 0.09), self.ENTER_STEPS, vault_amp=3.8, dip_amp=2.6)
        start_x = 180.0
        lx = start_x + g['lx']
        rx = start_x + g['rx']
        bx = start_x + g['bx']
        settle = smooth(seg(t, 0.72, self.dur))

        body_dx = bx
        body_dy = lerp(-18.0, _CALM_DY, settle) + g['by']
        hip_r = 0.75 * g['hip_r']
        torso_r = lerp(-5.0, 0.0, settle) + 2.8 * g_lag['arm_swing']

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
        P.add('cap', r=shake(t, 0.75, 4.5, freq=10.5, decay=11.5) + 1.5 * g_lag2['arm_swing'])

        P.add('arm_l_sh', r=15.0 * g_lag['arm_swing'])
        P.add('arm_l_el', r=11.0 * g_lag2['arm_swing'])
        P.add('pincer_wrist', r=6.0 * g_lag2['arm_swing'])
        _set_jaws(P, 4.0 + 3.0 * bell(t, 0.72, 0.08))

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=-10.5 * g_lag['arm_swing'],
            el_local_r=-10.0 * g_lag2['arm_swing'],
        )

        f = _make_frame(
            P,
            tint=(1.0, 1.0, 1.0, smooth(seg(t, 0.0, 0.18))),
            spring_mix=_end_spring_mix(t, self.dur, 0.18),
        )
        _apply_mood_glows(
            f,
            visor=0.58 * u,
            meter=0.52 * u,
            cap=0.46 * u,
            lantern=0.74 * u,
            rgb=AMBER_RGB,
        )
        return f


# ----------------------------------------------------------------------------- 14. die (1.30s)
class Die:
    """Two-Stage Dramatic Automaton Collapse (1.30s):
    - Stage 0 (0.00..0.28s): Escalating short-circuit spasm & rattling cap
    - Stage 1 (0.28..0.56s): KNEE-BUCKLE DROP FIRST (`dy` plummets -26 -> -54px while torso & head lag upright!)
    - Stage 2 (0.54..0.92s): Heavy forward TORSO-PITCH -> NECK/HEAD-SLUMP lag -> carpet slam (-74px -> -72px)
      with realistic floor bounce, 0 mesh inversions, grounded carpet clearance, and juicy triple-bouncing
      tumbling conductor cap while crimson lights flicker twice & die!"""

    def __init__(self) -> None:
        dur = 1.30
        self.dur = dur
        # 1. Stage 1 knee-buckle drop FIRST -> heavy slam @ 0.86s with juicy floor bounce!
        self.dx = C(
            (0.00, _HOSTILE_DX), (0.28, _HOSTILE_DX + 9.0), (0.54, -20.0),
            (0.86, 10.0, 'hit3'), (0.98, 13.0), (dur, 12.0, 'stop'),
        )
        self.dy = C(
            (0.00, _HOSTILE_DY), (0.28, -30.0), (0.54, -50.0),
            (0.86, -68.0, 'hit3'), (0.95, -58.0), (1.05, -67.0, 'hit'),
            (1.13, -64.5), (dur, -66.0, 'stop'),
        )
        self.hip = C(
            (0.00, _HOSTILE_HIP_R), (0.28, 4.5), (0.54, 11.5),
            (0.86, 17.5, 'hit3'), (0.96, 16.0), (dur, 17.0, 'stop'),
        )
        # 2. Torso LAGS upright during knee-buckle (+10° @ 0.54s!), then pitches heavily forward (+0.03s lag)!
        self.torso = C(
            (0.00, _HOSTILE_TORSO_R), (0.28, 3.8), (0.54, 10.0),
            (0.89, 24.5, 'hit3'), (0.99, 21.5), (1.09, 23.5), (dur, 23.0, 'stop'),
        )
        # 3. Neck & head LAG further behind torso before heavy slump!
        self.neck = C(
            (0.00, _HOSTILE_NECK_R), (0.30, 3.5), (0.56, 8.5),
            (0.91, 25.5, 'hit3'), (1.02, 23.0), (dur, 24.5, 'stop'),
        )
        self.head = C(
            (0.00, _HOSTILE_HEAD_R), (0.30, -10.5), (0.56, -2.0),
            (0.93, 21.0, 'hit3'), (1.04, 17.5), (1.14, 19.5), (dur, 19.0, 'stop'),
        )
        # 4. Arms slump lagging behind torso (pincer rests cleanly ON carpet!)
        self.arm_l_sh = C(
            (0.00, _HOSTILE_ARM_L_SH), (0.30, -12.0), (0.58, -32.0),
            (0.90, -64.0, 'hit3'), (1.01, -60.0), (dur, -62.0, 'stop'),
        )
        self.arm_l_el = C(
            (0.00, _HOSTILE_ARM_L_EL), (0.32, -8.0), (0.60, -10.0),
            (0.92, -18.0, 'hit'), (1.05, -15.0), (dur, -16.0, 'stop'),
        )
        self.wrist = C(
            (0.00, _HOSTILE_WRIST), (0.34, -6.0), (0.62, -10.0),
            (0.94, -18.0, 'hit'), (1.06, -15.0), (dur, -16.0, 'stop'),
        )
        self.rear_sh_w = C(
            (0.00, _HOSTILE_REAR_SH_W), (0.32, 0.0), (0.60, 6.0),
            (0.92, 12.0, 'hit'), (1.05, 10.5), (dur, 11.0, 'stop'),
        )
        self.rear_el = C(
            (0.00, _HOSTILE_REAR_EL), (0.34, -4.0), (0.62, 2.0),
            (0.94, 6.5, 'hit'), (1.08, 4.5), (dur, 5.0, 'stop'),
        )
        # 5. Juicy triple-bouncing tumbling conductor cap!
        self.cap_x = C(
            (0.00, 0.0), (0.32, 0.0), (0.58, -14.0), (0.86, -34.0, 'hit'),
            (1.06, -42.0), (1.18, -45.0), (dur, -46.0),
        )
        self.cap_y = C(
            (0.00, 0.0), (0.32, 10.0), (0.56, 18.0),
            (0.86, -12.0, 'hit3'), (0.96, 1.0), (1.06, -12.5, 'hit'),
            (1.13, -7.5), (1.20, -12.5, 'hit'), (dur, -12.5),
        )
        self.cap_r = C(
            (0.00, _HOSTILE_CAP_R), (0.32, -12.0), (0.58, 18.0),
            (0.86, 36.0, 'hit'), (1.06, 41.0), (dur, 43.0),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        spasm = window(t, 0.02, 0.08, 0.27, 0.35)
        fall = smooth(seg(t, 0.30, 0.88))
        slam_shk = shake(t, 0.86, 1.0, freq=10.5, decay=7.0)
        bounce = kick(t, 0.86, freq=3.5, damp=6.2)

        # Boots splay smoothly outward as knees buckle so BOTH legs stay grounded with 0 inversions!
        fl_x = _HOSTILE_FOOT_L - 30.0 * smoother(seg(t, 0.30, 0.80))
        fr_x = _HOSTILE_FOOT_R + 47.0 * smoother(seg(t, 0.42, 0.86))

        body_dx = self.dx(t) + 5.5 * spasm * buzz(t, 17.0, 0.2) + 2.4 * slam_shk
        body_dy = self.dy(t) + 3.0 * spasm * buzz(t, 15.0, 1.4) + 4.5 * abs(bounce)
        hip_r = self.hip(t) + 1.5 * spasm * buzz(t, 14.0, 2.0)
        torso_r = self.torso(t) + 3.2 * spasm * buzz(t, 16.0, 0.7) + 3.2 * slam_shk

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(fl_x, 0.0),
            foot_r_off=(fr_x, 0.0),
            shadow_sx=0.38 * fall,
        )

        P.add('torso', r=torso_r, shx=_HOSTILE_TORSO_SHX * (1.0 - fall) + 3.4 * fall)
        P.add('neck', r=self.neck(t) + 2.5 * spasm * buzz(t, 18.0, 1.1))
        P.add('head', r=self.head(t) + 4.5 * spasm * buzz(t, 19.0, 0.4) + 3.8 * slam_shk)
        P.add('cap', r=self.cap_r(t) + 5.5 * slam_shk, x=self.cap_x(t), y=self.cap_y(t) + 3.2 * abs(bounce))

        P.add('arm_l_sh', r=self.arm_l_sh(t) + 4.8 * spasm * buzz(t, 18.0, 2.2))
        P.add('arm_l_el', r=self.arm_l_el(t))
        P.add('pincer_wrist', r=self.wrist(t))
        _set_jaws(P, lerp(_HOSTILE_JAW, 12.0, fall) + 4.0 * spasm * buzz(t, 20.0, 0.6))

        _pose_rear_arm(
            P,
            torso_world_r=hip_r + torso_r,
            target_upper_world_delta=self.rear_sh_w(t),
            el_local_r=self.rear_el(t),
            min_sh_local=-28.0,
            max_sh_local=10.0,
        )

        # Two dying crimson short-circuit flickers then dark
        flicker = (
            0.85 * window(t, 0.0, 0.04, 0.26, 0.36) * (0.55 + 0.45 * math.sin(t * 54.0))
            + 0.55 * bell(t, 0.44, 0.06)
            + 0.35 * bell(t, 0.78, 0.05)
        )
        f = _make_frame(P, spring_mix=1.0)
        _apply_mood_glows(
            f,
            visor=flicker,
            meter=0.92 * flicker,
            cap=0.84 * flicker,
            lantern=0.80 * flicker,
            rgb=CRIMSON_RGB,
        )
        return f


CLIPS = [
    ('idle_loop',         3.60, True),
    ('hostile_idle_loop', 2.00, True),
    ('scan',              1.45, False),
    ('flee',              1.65, False),
    ('alert',             1.00, False),
    ('cast',              1.30, False),
    ('attack',            1.15, False),
    ('multi_attack',      1.30, False),
    ('power_up',          1.15, False),
    ('hurt',              0.55, False),
    ('hurt_hostile',      0.55, False),
    ('summon',            0.85, False),
    ('revive',            0.85, False),
    ('die',               1.30, False),
]

ANIMS = {name: (dur, loop) for name, dur, loop in CLIPS}

_SUMMON = Summon()
FUNCS = {
    'idle_loop':         IdleLoop(),
    'hostile_idle_loop': HostileIdleLoop(),
    'scan':              Scan(),
    'flee':              Flee(),
    'alert':             Alert(),
    'cast':              Cast(),
    'attack':            Attack(),
    'multi_attack':      MultiAttack(),
    'power_up':          PowerUp(),
    'hurt':              Hurt(hostile=False),
    'hurt_hostile':      Hurt(hostile=True),
    'summon':            _SUMMON,
    'revive':            _SUMMON,
    'die':               Die(),
}

EVENTS = {
    'cast':         [('hit', 0.62)],
    'attack':       [('hit', 0.48)],
    'multi_attack': [('hit', 0.36), ('hit', 0.72)],
}
