"""Studio-Grade V6 Fluid 12-Principle 60Hz Animations for ThingsTicketSeller (列车售票员).

V6 Pixar / Vanillaware / Mega-Crit Fluid Overhaul:
- True kinetic cascades & successive breaking of joints across ALL 13 clips (`0.04s-0.10s` phase lag:
  foot step -> hips/body_root -> torso -> shoulder -> elbow drag-then-whip -> hand_bell ->
  neck/head -> cap settle) — zero synchronized robot lockstep!
- Living moving-holds during anticipations & post-impact follow-throughs (zero concrete-frozen holds!)
  plus subtle elastic opposing overshoots on recovery.
- Flat-sole analytical 2-bone + independent ankle IK (`solve_2bone_ankle`) guaranteeing 0.000° boot tilt
  and 0.000px stance-foot skating across all grounded stances & bipedal walks (`walk_gait` / `step_profile`).
- Bolted 3/4 back ticket-paper reel housing (`reel` at (730, 186)) remains firmly bolted with mechanical
  feeding chug/recoil ONLY — ONLY the independent brass axle knob (`reel_knob`) ratchets/spins crisply!
- Upgraded lively 240Hz spring-pendulum & 4-bone wave physics (`coin_case_pendulum`: zeta=0.22, clamp=48°,
  `paper_ribbon`: freq=2.65, zeta=0.22, clamp=30°) plus loop-safe traveling coastal-train ocean breeze
  wave (`_apply_coastal_breeze`) so the 4-bone paper ribbon dances gracefully even during idle moments!
- 100% bespoke choreography for all 13 clips (`scan` joyful double golden chime vs `power_up` towering
  crimson-gold double alarm clangor; `cast` 2-pop belly-slot scrap-ticket print lunge vs `attack`
  counterweight overhead mallet smash with +18px impact cap hop!).
"""
from __future__ import annotations

import math
from rigutil import Frame, Pose, kick
from motion import (
    C,
    TAU,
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

# ----------------------------------------------------------------------------- Palette & Setup Geometry
AMBER_RGB = (1.0, 0.72, 0.24)
GOLD_RGB = (1.0, 0.90, 0.38)
CRIMSON_RGB = (1.0, 0.10, 0.06)
WAVE_GOLD_RGB = (1.0, 0.88, 0.44)
WAVE_ALARM_RGB = (1.0, 0.50, 0.24)
WAVE_CRIMSON_RGB = (1.0, 0.34, 0.18)

ORIGIN = (540.0, 932.0)


def S(p: tuple[float, float]) -> tuple[float, float]:
    return (p[0] - ORIGIN[0], ORIGIN[1] - p[1])


_BODY_ROOT_SETUP = S((516.0, 650.0))

_THIGH_L_SETUP = S((426.0, 650.0))
_SHIN_L_SETUP = S((400.0, 746.0))
_ANKLE_L_SETUP = S((426.0, 854.0))

_THIGH_R_SETUP = S((662.0, 646.0))
_SHIN_R_SETUP = S((650.0, 754.0))
_ANKLE_R_SETUP = S((680.0, 868.0))


def _vec(a: tuple[float, float], b: tuple[float, float]) -> tuple[float, float]:
    return (b[0] - a[0], b[1] - a[1])


def _len(v: tuple[float, float]) -> float:
    return math.hypot(v[0], v[1])


def _ang_deg(v: tuple[float, float]) -> float:
    return math.degrees(math.atan2(v[1], v[0]))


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

# Canonical Calm baseline (_CALM_DY=-8.0 gives generous knee bounce headroom -18..-3.5px with 0.000px foot drift!)
_CALM_DY = -8.0

# Shared Hostile Wide Guard Stance (exact rest continuity across all hostile clips!)
H_DX = -10.0
H_DY = -22.0
H_HIP_R = 3.2
H_FOOT_L = (-18.0, 0.0)
H_FOOT_R = (10.0, 0.0)
H_TORSO_R = 6.5
H_NECK_R = 7.5
H_HEAD_R = -9.5
H_CAP_R = 3.8
H_CAP_Y = 2.0
H_ARM_L_SH = -18.0
H_ARM_L_EL = 10.0   # +10° extends forearm cleanly forward-left CLEAR of cap brim!
H_HAND_BELL = -8.0
H_ARM_R_SH = 7.0
H_ARM_R_EL = -6.0


def _make_frame(
    P: Pose,
    t: float = 0.0,
    dur: float | None = None,
    fade_springs: float = 0.20,
    tint: tuple[float, float, float, float] = (1.0, 1.0, 1.0, 1.0),
) -> Frame:
    f = Frame()
    f.P = P
    f.tint = tint
    if dur is not None and fade_springs > 0.0:
        f.extra['spring_mix'] = 1.0 - smooth(seg(t, dur - fade_springs, dur))
    else:
        f.extra['spring_mix'] = 1.0
    return f


def _apply_glows(
    f: Frame,
    eyes: float,
    cap: float,
    win: float,
    rgb: tuple[float, float, float] = AMBER_RGB,
) -> None:
    f.glow['eyes_glow'] = clamp(eyes)
    f.glow['cap_glow'] = clamp(cap)
    f.glow['window_glow'] = clamp(win)
    sr = f.extra.setdefault('slot_rgba', {})
    sr['eyes_glow'] = (rgb[0], rgb[1], rgb[2], 1.0)
    sr['cap_glow'] = (rgb[0], rgb[1], rgb[2], 1.0)
    sr['window_glow'] = (rgb[0], rgb[1], rgb[2], 1.0)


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
    max_knee_delta: float = 54.0,
    max_ankle_delta: float = 50.0,
) -> None:
    """Flat-sole 2-bone + independent ankle IK: planted boots stay 100% horizontal (`world_rot == 0°`)."""
    P.add('body_root', x=body_dx, y=body_dy)
    P.add('hips', r=hip_r)

    rad = math.radians(hip_r)
    cr, sr = math.cos(rad), math.sin(rad)

    def _hw(sp: tuple[float, float]) -> tuple[float, float]:
        lx = sp[0] - _BODY_ROOT_SETUP[0]
        ly = sp[1] - _BODY_ROOT_SETUP[1]
        return (
            _BODY_ROOT_SETUP[0] + body_dx + cr * lx - sr * ly,
            _BODY_ROOT_SETUP[1] + body_dy + sr * lx + cr * ly,
        )

    tl, sl, al = solve_2bone_ankle(
        _hw(_THIGH_L_SETUP),
        (_ANKLE_L_SETUP[0] + foot_l_off[0], _ANKLE_L_SETUP[1] + foot_l_off[1]),
        _L1_L, _L2_L, _A1_L0, _A2_L0, _BEND_SIGN_L,
        hip_r, ankle_world_target_deg=ankle_l_deg,
        max_knee_delta=max_knee_delta, max_ankle_delta=max_ankle_delta,
    )
    tr, srr, ar = solve_2bone_ankle(
        _hw(_THIGH_R_SETUP),
        (_ANKLE_R_SETUP[0] + foot_r_off[0], _ANKLE_R_SETUP[1] + foot_r_off[1]),
        _L1_R, _L2_R, _A1_R0, _A2_R0, _BEND_SIGN_R,
        hip_r, ankle_world_target_deg=ankle_r_deg,
        max_knee_delta=max_knee_delta, max_ankle_delta=max_ankle_delta,
    )
    P.add('thigh_l', r=tl)
    P.add('shin_l', r=sl)
    P.add('ankle_l', r=al)
    P.add('thigh_r', r=tr)
    P.add('shin_r', r=srr)
    P.add('ankle_r', r=ar)

    sdx = shadow_dx if shadow_dx is not None else (0.5 * (foot_l_off[0] + foot_r_off[0]) + 0.25 * body_dx)
    P.add('ground_shadow', x=sdx, sx=shadow_sx + max(0.0, -body_dy) * 0.0020)


def _apply_coastal_breeze(
    f: Frame,
    t: float,
    period: float | None = None,
    amp: float = 1.0,
) -> None:
    """Loop-safe traveling coastal-train ocean breeze S-wave along the 4-bone paper ribbon (`ribbon_0..3`).
    Uses integer harmonics when `period` is provided for exact 0.0000px loop closure!"""
    if period is not None:
        u = t % period
        ph1 = TAU * 2.0 * u / period
        ph2 = TAU * 5.0 * u / period
    else:
        ph1 = TAU * 0.78 * t
        ph2 = TAU * 1.95 * t
    f.bias['ribbon_0'] = f.bias.get('ribbon_0', 0.0) + amp * (3.2 * math.sin(ph1 + 0.45))
    f.bias['ribbon_1'] = f.bias.get('ribbon_1', 0.0) + amp * (
        5.0 * math.sin(ph1 - 0.10) + 1.8 * math.sin(ph2 + 0.70)
    )
    f.bias['ribbon_2'] = f.bias.get('ribbon_2', 0.0) + amp * (
        7.8 * math.sin(ph1 - 0.68) + 2.8 * math.sin(ph2 + 0.10)
    )
    f.bias['ribbon_3'] = f.bias.get('ribbon_3', 0.0) + amp * (
        11.0 * math.sin(ph1 - 1.24) + 3.8 * math.sin(ph2 - 0.55)
    )


def _ribbon_breeze(f: Frame, base: float, mid: float = 0.0, tip: float = 0.0) -> None:
    """Additive equilibrium bias for 240Hz `paper_ribbon` physics chain (kept safely clear of collar fold limits!)."""
    f.bias['ribbon_0'] = f.bias.get('ribbon_0', 0.0) + base
    f.bias['ribbon_1'] = f.bias.get('ribbon_1', 0.0) + 0.36 * base + 0.55 * mid
    f.bias['ribbon_2'] = f.bias.get('ribbon_2', 0.0) + 0.30 * base + 0.48 * mid + 0.45 * tip
    f.bias['ribbon_3'] = f.bias.get('ribbon_3', 0.0) + 0.24 * base + 0.40 * mid + 0.65 * tip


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
    """Launch real painted `things_scrap_ticket.png` stub cleanly forward-left BELOW head/bell level."""
    u = clamp((t - t0) / dur_fly)
    if u <= 0.001 or u >= 0.999:
        slot_rgba[name] = (1.0, 1.0, 1.0, 0.0)
        return
    eu = ease_out(u)
    dx = -76.0 * clamp(u / 0.14) + end_x * eu
    dy = end_y * eu + math.sin(u * math.pi) * arc_h
    sc_delta = -0.58 + 0.78 * ease_out(clamp(u / 0.15))
    fade = clamp(u / 0.10) * clamp((1.0 - u) / 0.22)
    P.add(name, x=dx, y=dy, r=spin * u, s=sc_delta)
    slot_rgba[name] = (1.0, 1.0, 1.0, fade)


def _bell_wave_pulses(
    P: Pose,
    slot_rgba: dict,
    t: float,
    pulses: list[tuple[float, float]],
    rgb: tuple[float, float, float],
    max_alpha: float = 0.94,
    rot_wiggle: float = 0.0,
    scale_base: float = -0.22,
    scale_grow: float = 0.86,
) -> None:
    best_a = 0.0
    best_u = 0.0
    for t0, dur_p in pulses:
        if t0 <= t <= t0 + dur_p:
            u = (t - t0) / dur_p
            a = math.sin(u * math.pi)
            if a > best_a:
                best_a = a
                best_u = u
    if best_a > 0.005:
        P.add('bell_wave', s=scale_base + scale_grow * ease_out(best_u), r=rot_wiggle)
        slot_rgba['bell_wave'] = (rgb[0], rgb[1], rgb[2], clamp(best_a * max_alpha))
    else:
        slot_rgba['bell_wave'] = (rgb[0], rgb[1], rgb[2], 0.0)


# ============================================================================= 1. idle_loop (3.20s)
class IdleLoop:
    """Unmistakably alive stout railway-clerk cadence (3.20s loop, prime ratio vs Inspector's 3.60s!):
    - Expressive double rail-joint knee bounce (`body_dy` -18..-3.5px) & continuous carriage sway (`sway_x` -13..+12px)
    - Bouncy cash-register `torso` squash-stretch & counter-tilt (±4.8°) lagging hips +0.06s
    - Staggered curious `neck`/`head`/`cap` glance & double bob (ZERO frozen holds!)
    - Playful periodic `reel_knob` ratchet click advancing the 4-bone `ribbon` with lively paper flutter
      + constant loop-safe traveling coastal-breeze S-wave (±14°)
    - Gentle `hand_bell` readiness bob & visible brass `coin_case` pendulum sway (±14°+)!"""

    def __init__(self) -> None:
        P = 3.20
        self.P = P
        # Continuous living carriage sway (-13..+12px) — never flat-frozen!
        self.sway_x = C(
            (0.00, 0.0), (0.36, -9.5), (0.72, -13.0), (1.16, -9.2),
            (1.56, 2.5), (1.96, 10.2), (2.28, 12.0), (2.68, 7.6),
            (2.98, -1.8), period=P,
        )
        # Double rail-joint knee bounce (-18..-3.5px); stays <= -12px whenever sway_x < -8px (0.000px foot drift!)
        self.body_dy = C(
            (0.00, _CALM_DY), (0.28, -14.8), (0.48, -11.5), (0.74, -18.0),
            (1.10, -12.5), (1.44, -16.8), (1.76, -6.0), (2.06, -3.5),
            (2.36, -12.2), (2.58, -7.2), (2.82, -15.0), (3.04, -10.4), period=P,
        )
        # Staggered kinetic cascade: hips -> torso (+0.06s) -> neck (+0.09s) -> head (+0.13s) -> cap (+0.20s)!
        self.hip_r = C(
            (0.00, 0.0), (0.68, 2.8), (1.18, 1.8), (1.64, -1.2),
            (2.20, -2.8), (2.68, -1.5), (3.00, 0.6), period=P,
        )
        self.torso_r = C(
            (0.00, 0.0), (0.42, 2.6), (0.76, 4.8), (1.24, 3.2),
            (1.70, -2.2), (2.26, -4.8), (2.74, -2.8), (3.06, 0.9), period=P,
        )
        # Curious railway-clerk passenger scan & dignified bob (living micro-motion throughout!)
        self.neck = C(
            (0.00, 0.0), (0.38, -1.6), (0.66, 7.8), (0.98, 9.2), (1.28, 6.2),
            (1.62, -1.0), (1.98, -4.2), (2.26, -5.8), (2.60, -3.6), (2.92, -0.8), period=P,
        )
        self.head = C(
            (0.00, 0.0), (0.42, 1.8), (0.72, -6.8), (1.04, -8.2), (1.34, -5.0),
            (1.68, 1.2), (2.04, 4.4), (2.32, 6.8), (2.66, 4.2), (2.96, 0.9), period=P,
        )
        # Gentle hand_bell readiness bob + polite mid-loop chime-check tilt (staggered sh -> el -> wrist!)
        self.arm_l_sh = C(
            (0.00, 0.0), (0.44, 2.5), (0.82, -5.2), (1.30, -1.8),
            (1.80, -8.5), (2.14, -10.2), (2.52, -4.5), (2.92, 2.2), period=P,
        )
        self.arm_l_el = C(
            (0.00, 0.0), (0.50, -3.5), (0.88, 5.8), (1.38, 1.5),
            (1.88, 7.2), (2.22, 9.0), (2.60, 3.5), (2.98, -2.4), period=P,
        )
        self.bell_wrist = C(
            (0.00, 0.0), (0.56, 4.2), (0.94, -5.8), (1.68, -6.5),
            (1.94, 11.5, 'hit'), (2.14, -8.5, 'hit'), (2.36, 4.5), (2.78, -2.0), period=P,
        )
        # Rear coin-case arm visibly rocks to pump the 240Hz brass coin_case pendulum (±14°+)!
        self.arm_r_sh = C(
            (0.00, 0.0), (0.44, -7.2), (0.86, -10.2), (1.36, -1.8),
            (1.88, 7.6), (2.30, 10.6), (2.78, 3.0), (3.04, -1.4), period=P,
        )
        self.arm_r_el = C(
            (0.00, 0.0), (0.52, -5.2), (0.94, -7.8), (1.44, -1.2),
            (1.96, 5.4), (2.38, 8.0), (2.86, 2.2), (3.10, -1.0), period=P,
        )
        # Playful periodic escapement pawl ratchet click on `reel_knob` (returns cleanly to 0 for exact loop!)
        self.knob = C(
            (0.00, 0.0), (1.32, 0.0, 'stop'), (1.44, -52.0, 'hit'), (1.54, -42.0),
            (1.64, -56.0, 'hit'), (1.76, -46.0), (1.96, 3.0), (2.10, 0.0, 'stop'),
            period=P,
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        dur = self.P
        u = t % dur
        b = breath(t, dur, cycles=2, peak=0.58)
        b_lag = breath(t - 0.14, dur, cycles=2, peak=0.58)

        sway = self.sway_x(t)
        dip = self.body_dy(t) - 1.2 * b
        hip_r = self.hip_r(t) + 0.6 * (b - 0.5)

        _ik_stance(P, body_dx=sway, body_dy=dip, hip_r=hip_r)

        # Mechanical 2-click reel feed chug at t ≈ 1.44s & 1.64s (bolted housing only recoils slightly!)
        chug = bell(u, 1.44, 0.075) + 0.75 * bell(u, 1.64, 0.070)
        torso_r = self.torso_r(t) + 1.4 * (b_lag - 0.5) - 1.4 * chug
        P.add(
            'torso',
            r=torso_r,
            sx=-0.020 * (b - 0.5) + 0.016 * chug,
            sy=0.024 * (b - 0.5) - 0.018 * chug,
            shy=-0.24 * sway + 1.4 * (b - 0.5),
        )
        # Bolted 3/4 drum stays firmly bolted on torso — ONLY tiny feeding torque thump!
        P.add('reel', r=-3.0 * chug, y=-2.4 * chug, sy=-0.018 * chug)
        P.add('reel_knob', r=self.knob(t))

        P.add('neck', r=self.neck(t) + 1.0 * (b_lag - 0.5))
        P.add('head', r=self.head(t) - 0.9 * (b_lag - 0.5))
        # Cap trails head +0.08s + micro rail-joint bounce + chug hop!
        cap_r = 0.36 * self.head(t - 0.08) + 1.4 * math.sin(TAU * 2.0 * u / dur - 0.65)
        cap_y = max(0.0, 1.8 * math.sin(TAU * 2.0 * u / dur + 0.30)) + 2.8 * chug
        P.add('cap', r=cap_r, y=cap_y)

        P.add('arm_l_sh', r=self.arm_l_sh(t) + 1.4 * (b - 0.5), x=-0.18 * sway)
        P.add('arm_l_el', r=self.arm_l_el(t) - 1.6 * (b_lag - 0.5))
        P.add('hand_bell', r=self.bell_wrist(t) + 2.2 * (b_lag - 0.5))

        P.add('arm_r_sh', r=self.arm_r_sh(t) - 1.5 * (b - 0.5))
        P.add('arm_r_el', r=self.arm_r_el(t) + 1.8 * (b_lag - 0.5))

        f = _make_frame(P)
        # Constant loop-safe coastal-train ocean breeze S-wave + crisp paper-feed flutter kick!
        _apply_coastal_breeze(f, t, period=dur, amp=1.0)
        _ribbon_breeze(f, base=12.5 * chug, mid=6.0 * chug, tip=4.5 * chug)
        # Subtle coastal-carriage inertia rock helping heavy brass coin-case swing visibly (±14°+)!
        f.bias['coin_case'] = 7.5 * math.sin(TAU * u / dur - 0.85) + 3.2 * math.sin(TAU * 2.0 * u / dur - 0.35)
        _apply_glows(
            f,
            eyes=0.60 + 0.22 * b + 0.12 * chug,
            cap=0.50 + 0.24 * b_lag + 0.14 * chug,
            win=0.58 + 0.26 * b + 0.16 * chug,
            rgb=AMBER_RGB,
        )
        return f


# ============================================================================= 2. hostile_idle_loop (1.80s)
class HostileIdleLoop:
    """Steaming furious fare-enforcer bounce (1.80s loop):
    - Deep aggressive knee pump (`body_dy` -32..-15px) & prowling forward-back bob (`dx` -20..-2px)
    - Staggered hips -> torso -> glaring head -> aggressively rattling `cap` (+2..10px)
    - Raised tense brass bell ready to smash with impatient double wrist flicks
    - Furious fluttering 4-bone paper ribbon + actively swinging heavy brass `coin_case`!"""

    def __init__(self) -> None:
        P = 1.80
        self.P = P
        # Forward-back prowling bob (-20..-2px around H_DX=-10)
        self.dx = C(
            (0.00, H_DX), (0.34, -3.5), (0.54, -2.0), (0.82, -20.0, 'hit'),
            (0.98, -18.5), (1.30, -6.5), (1.54, -14.5), period=P,
        )
        # Deep aggressive knee pump (-32..-15px around H_DY=-22)
        self.dy = C(
            (0.00, H_DY), (0.34, -16.2), (0.54, -15.0), (0.82, -32.0, 'hit'),
            (0.98, -30.5), (1.32, -18.2), (1.56, -26.5), period=P,
        )
        # Staggered kinetic chain: hips -> torso (+0.04s) -> neck (+0.07s) -> head (+0.10s)
        self.hip = C(
            (0.00, H_HIP_R), (0.36, 1.0), (0.56, 1.4), (0.84, 5.2),
            (1.04, 4.4), (1.36, 2.0), (1.60, 4.0), period=P,
        )
        self.torso = C(
            (0.00, H_TORSO_R), (0.40, 2.5), (0.60, 3.4), (0.88, 12.2),
            (1.08, 10.2), (1.40, 4.2), (1.64, 8.2), period=P,
        )
        self.neck = C(
            (0.00, H_NECK_R), (0.42, 4.2), (0.64, 5.2), (0.90, 12.8),
            (1.12, 10.6), (1.44, 5.6), period=P,
        )
        self.head = C(
            (0.00, H_HEAD_R), (0.45, -5.5), (0.67, -6.8), (0.93, -14.8),
            (1.16, -12.4), (1.48, -7.8), period=P,
        )
        # Raised tense brass bell ready to smash (staggered shoulder -> elbow -> wrist double taps!)
        self.arm_l_sh = C(
            (0.00, H_ARM_L_SH), (0.38, -28.0), (0.60, -29.5), (0.86, -12.0),
            (1.06, -14.5), (1.42, -24.5), period=P,
        )
        self.arm_l_el = C(
            (0.00, H_ARM_L_EL), (0.44, 17.5), (0.66, 19.0), (0.91, 4.5),
            (1.12, 6.5), (1.48, 14.5), period=P,
        )
        self.tap = C(
            (0.00, H_HAND_BELL), (0.30, -14.0), (0.42, 6.5, 'hit'), (0.52, -16.0, 'hit'),
            (0.84, -4.0), (1.14, -15.0), (1.26, 7.5, 'hit'), (1.38, -14.5, 'hit'),
            (1.62, -6.5), period=P,
        )
        # Actively swinging heavy coin-case arm (lagged same-arc pendulum drive!)
        self.arm_r_sh = C(
            (0.00, H_ARM_R_SH), (0.42, 16.5), (0.66, 13.5), (0.90, -4.5),
            (1.18, -1.0), (1.52, 11.8), period=P,
        )
        self.arm_r_el = C(
            (0.00, H_ARM_R_EL), (0.50, 3.0), (0.74, 0.5), (0.98, -14.5),
            (1.26, -11.0), (1.60, -1.5), period=P,
        )
        # Impatient angry escapement tick on `reel_knob` (returns smoothly to 0 for exact loop!)
        self.knob = C(
            (0.00, 0.0), (0.74, 0.0, 'stop'), (0.86, -46.0, 'hit'),
            (0.98, -36.0), (1.16, 4.0), (1.30, 0.0, 'stop'), period=P,
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        dur = self.P
        u = t % dur
        b = breath(t, dur, cycles=2, peak=0.50)
        vent = window(u, 0.54, 0.66, 0.84, 1.00)
        wrap_guard = 1.0 - smooth(seg(u, dur - 0.14, dur))
        sn_shk = shake(u, 0.82, 0.90, freq=13.5, decay=11.0) * wrap_guard
        chatter = math.sin(TAU * 7.0 * u / dur)
        chatter2 = math.sin(TAU * 4.0 * u / dur + 0.5)

        body_dx = self.dx(t) + 1.4 * vent * chatter
        body_dy = self.dy(t)
        hip_r = self.hip(t)
        chug = bell(u, 0.86, 0.07)

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=H_FOOT_L,
            foot_r_off=H_FOOT_R,
        )

        torso_r = self.torso(t) + 1.5 * sn_shk - 1.2 * chug
        P.add(
            'torso',
            r=torso_r,
            sx=0.022 * (b - 0.5) - 0.014 * vent + 0.012 * chug,
            sy=-0.020 * (b - 0.5) + 0.016 * vent - 0.014 * chug,
            shy=2.4 + 1.6 * bell(u, 0.86, 0.18) - 1.0 * bell(u, 0.46, 0.18),
        )
        # Bolted drum shudders with boiler vent & feed tick
        P.add('reel', r=-3.0 * chug + 0.8 * vent * chatter, y=-2.4 * chug, sy=-0.018 * chug)
        P.add('reel_knob', r=self.knob(t))

        P.add('neck', r=self.neck(t) + 1.2 * sn_shk)
        P.add('head', r=self.head(t) + 2.0 * sn_shk)
        # Aggressively rattling clerk cap (+2..+10px steam-vent rattle!)
        cap_y = H_CAP_Y + 2.6 * abs(chatter) * (0.45 + 0.55 * vent) + 5.8 * bell(u, 0.82, 0.16)
        cap_r = H_CAP_R + 3.8 * chatter * (0.40 + 0.60 * vent) + 1.8 * chatter2 + 3.2 * sn_shk
        P.add('cap', r=cap_r, y=cap_y)

        P.add('arm_l_sh', r=self.arm_l_sh(t), x=4.5 * bell(u, 0.48, 0.18) - 5.5 * bell(u, 0.86, 0.16))
        P.add('arm_l_el', r=self.arm_l_el(t))
        P.add('hand_bell', r=self.tap(t) + 2.5 * sn_shk)

        P.add('arm_r_sh', r=self.arm_r_sh(t))
        P.add('arm_r_el', r=self.arm_r_el(t))

        f = _make_frame(P)
        _apply_coastal_breeze(f, t, period=dur, amp=1.35)
        _ribbon_breeze(f, base=5.5 + 11.0 * chug, mid=4.0 * vent * chatter, tip=5.0 * vent * chatter2)
        f.bias['coin_case'] = 8.5 * math.sin(TAU * u / dur - 0.90) + 3.6 * math.sin(TAU * 2.0 * u / dur - 0.4)
        s1 = 0.5 + 0.5 * math.sin(TAU * 2.0 * u / dur)
        s2 = 0.5 + 0.5 * math.sin(TAU * 2.0 * u / dur - 1.4)
        _apply_glows(
            f,
            eyes=0.88 + 0.12 * max(s1, vent),
            cap=0.84 + 0.16 * max(s2, vent),
            win=0.86 + 0.14 * max(b, vent),
            rgb=CRIMSON_RGB,
        )
        return f


# ============================================================================= 3. scan (1.20s — Turn 1 Joyful Double Chime!)
class Scan:
    """Turn 1 `备好票据` (1.20s — Joyful, unmistakably readable double brass station-bell chime `ding-ding!`):
    - Anticipatory deep knee dip (`dy` -8 -> -24px, torso back -5°, bell tucked low-back)
    - Bouncy upward torso swell (`dy` pops to -5.5px on Ding 1, dips -15px, pops -6px on Ding 2!)
    - TWO distinct staggered wrist-whip bell swings (`arm_l_sh` -> `arm_l_el` lags +0.04s -> `hand_bell`
      snaps wide open -36° -> +44° releasing TWO crisp, bright golden `bell_wave` rings!)
    - Heavy `coin_case` counter-swings visibly behind Seller, `reel_knob` ratchets -360° whipping the
      4-bone `ribbon` joyfully, and `cap` bobs cheerfully (+9px) on every chime!"""

    def __init__(self) -> None:
        dur = 1.20
        self.dur = dur
        # 1. Hips & legs lead the deep dip -> bouncy double-chime swell -> elastic settle
        self.dx = C(
            (0.00, 0.0), (0.18, 12.0), (0.34, 2.0), (0.50, 5.0),
            (0.64, 0.0), (0.82, -5.0), (1.06, 2.8), (dur, 0.0, 'stop'),
        )
        self.dy = C(
            (0.00, _CALM_DY), (0.18, -24.5), (0.35, -5.5), (0.51, -15.5),
            (0.66, -6.0), (0.86, -13.5), (1.07, -6.8), (dur, _CALM_DY, 'stop'),
        )
        self.hip = C(
            (0.00, 0.0), (0.18, -3.6), (0.35, -1.4), (0.51, 2.6),
            (0.66, -1.2), (0.86, 2.2), (1.08, -0.8), (dur, 0.0, 'stop'),
        )
        # 2. Torso lags +0.03s with proud cheerful swell on both chimes
        self.torso = C(
            (0.00, 0.0), (0.21, -6.2), (0.38, 6.8), (0.54, 1.5),
            (0.69, 8.2), (0.90, 3.8), (1.10, -1.6), (dur, 0.0, 'stop'),
        )
        # 3. Staggered bell-arm cascade: shoulder -> elbow (+0.04s) -> wrist whip (+0.07s) on BOTH dings!
        self.arm_sh = C(
            (0.00, 0.0), (0.17, 10.0), (0.32, -50.0), (0.48, -32.0),
            (0.62, -55.0), (0.84, -34.0), (1.08, 3.5), (dur, 0.0, 'stop'),
        )
        self.arm_el = C(
            (0.00, 0.0), (0.20, -12.0), (0.28, -4.0), (0.36, 26.0, 'hit'),
            (0.52, 10.0), (0.66, 30.0, 'hit'), (0.88, 14.0),
            (1.11, -2.5), (dur, 0.0, 'stop'),
        )
        self.wrist = C(
            (0.00, 0.0), (0.22, -26.0), (0.30, -38.0), (0.39, 46.0, 'hit3'),
            (0.55, -38.0), (0.69, 48.0, 'hit3'), (0.84, 18.0),
            (1.12, -3.5), (dur, 0.0, 'stop'),
        )
        # 4. Neck, head & cap bob joyfully lagging +0.05s behind each chime!
        self.neck = C(
            (0.00, 0.0), (0.22, -5.5), (0.41, 8.0), (0.56, -2.0),
            (0.71, 9.5), (0.93, 3.0), (1.12, -1.2), (dur, 0.0, 'stop'),
        )
        self.head = C(
            (0.00, 0.0), (0.24, 5.2), (0.43, -9.0, 'hit'), (0.58, 3.5),
            (0.73, -9.8, 'hit'), (0.96, -2.5), (1.14, 1.4), (dur, 0.0, 'stop'),
        )
        # 5. Heavy coin-case arm visibly counter-swings BACK-UP on each joyful chime!
        self.r_sh = C(
            (0.00, 0.0), (0.20, -8.0), (0.38, 14.0), (0.55, 4.0),
            (0.69, 16.0), (0.92, 6.0), (1.11, -2.0), (dur, 0.0, 'stop'),
        )
        self.r_el = C(
            (0.00, 0.0), (0.24, -6.0), (0.43, 8.0), (0.60, 2.0),
            (0.74, 10.0), (0.96, 4.0), (1.14, -1.4), (dur, 0.0, 'stop'),
        )
        # 6. Crisp joyful 2-step -360° ratchet on `reel_knob` (exact 0° mod 360° mix into idle!)
        self.knob = C(
            (0.00, 0.0), (0.28, 0.0, 'stop'), (0.41, -180.0, 'hit'),
            (0.56, -180.0, 'stop'), (0.71, -360.0, 'hit'), (dur, -360.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        ding1 = bell(t, 0.39, 0.075)
        ding2 = bell(t, 0.69, 0.075)
        ding_w = ding1 + ding2
        dip_ant = bell(t, 0.18, 0.11)
        shk = shake(t, 0.39, 1.0, 14.0, 11.0) + shake(t, 0.69, 1.05, 14.0, 10.5)

        body_dx = self.dx(t) + 1.0 * shk
        body_dy = self.dy(t)
        hip_r = self.hip(t)
        _ik_stance(P, body_dx=body_dx, body_dy=body_dy, hip_r=hip_r)

        tr = self.torso(t)
        P.add(
            'torso',
            r=tr + 1.4 * shk,
            sx=0.028 * dip_ant - 0.024 * ding_w,
            sy=-0.026 * dip_ant + 0.030 * ding_w,
            shy=0.30 * tr,
        )
        P.add('reel', r=-3.4 * ding_w, y=-2.6 * ding_w, sy=-0.018 * ding_w)
        P.add('reel_knob', r=self.knob(t))

        P.add('neck', r=self.neck(t))
        P.add('head', r=self.head(t) + 1.4 * shk)
        # Cap bobs joyfully on EVERY chime (+9px hop lagging +0.03s)!
        cap_hop = 9.0 * bell(t, 0.42, 0.09) + 10.0 * bell(t, 0.72, 0.09)
        P.add('cap', r=0.45 * self.head(t - 0.05) + 3.2 * shk, y=cap_hop)

        P.add('arm_l_sh', r=self.arm_sh(t), x=-9.0 * window(t, 0.24, 0.36, 0.74, 0.96))
        P.add('arm_l_el', r=self.arm_el(t))
        P.add('hand_bell', r=self.wrist(t) + 5.0 * shk)

        P.add('arm_r_sh', r=self.r_sh(t))
        P.add('arm_r_el', r=self.r_el(t))

        f = _make_frame(P, t, self.dur, fade_springs=0.20)
        _apply_coastal_breeze(f, t, period=None, amp=0.90)
        _ribbon_breeze(f, base=13.0 * ding_w, mid=5.0 * ding_w, tip=4.0 * shk)
        f.bias['coin_case'] = -14.0 * ding_w
        poise = window(t, 0.22, 0.36, 0.76, 1.04)
        _apply_glows(
            f,
            eyes=0.68 + 0.32 * max(poise, ding_w),
            cap=0.64 + 0.36 * max(poise, ding_w),
            win=0.72 + 0.28 * max(poise, ding_w),
            rgb=GOLD_RGB,
        )
        _bell_wave_pulses(
            P, f.extra.setdefault('slot_rgba', {}), t,
            pulses=[(0.36, 0.18), (0.66, 0.24)],
            rgb=WAVE_GOLD_RGB, max_alpha=0.96, rot_wiggle=7.0 * ding_w,
            scale_base=-0.10, scale_grow=0.92,
        )
        return f


# ============================================================================= 4. power_up (1.20s — HUGE Alarm Clangor!)
class PowerUp:
    """Hostile `加盖罚戳` / `摇铃催缴` (1.20s — HUGE, UNMISTAKABLE ALARM CLANGOR!):
    - Phase 1 (0.00..0.24s): Deep pressurized crouch (`dy` -22 -> -46px, squash `sx +0.05, sy -0.05`!)
    - Phase 2 (0.24..0.86s): Towering chest-swell bell hoist (`dy` rockets up -46 -> -12px!) ringing TWO
      booming crimson-gold shockwave rings (`bell_wave` @ 0.42s & 0.70s) with staggered shoulder -> elbow ->
      hand_bell whip (`arm_l_sh -58°/-60°`, `hand_bell -38° -> +48°`) while `reel_knob` ratchets rapidly
      (-720°), 4-bone `ribbon` whips furiously, `cap` hops +12px, and `coin_case` swings WIDE behind!
    - Phase 3 (0.86..1.20s): Crisp heavy stomp settle (`dy -34px`) -> elastic rebound into exact hostile stance!"""

    def __init__(self) -> None:
        dur = 1.20
        self.dur = dur
        # 1. Hips & knees plunge into deep pressurized crouch -> towering double-boom hoist -> stomp settle!
        self.dx = C(
            (0.00, H_DX), (0.20, 14.0), (0.37, 2.0), (0.53, 8.0),
            (0.65, 3.0), (0.94, H_DX - 8.0, 'hit'), (1.08, H_DX + 2.5), (dur, H_DX, 'stop'),
        )
        self.dy = C(
            (0.00, H_DY), (0.20, -46.0), (0.37, -12.0), (0.53, -27.0),
            (0.66, -13.0), (0.94, -34.0, 'hit'), (1.08, H_DY + 3.0), (dur, H_DY, 'stop'),
        )
        self.hip = C(
            (0.00, H_HIP_R), (0.20, 7.8), (0.37, -5.2), (0.53, 1.5),
            (0.66, -5.8), (0.94, 6.2, 'hit'), (1.09, H_HIP_R - 1.0), (dur, H_HIP_R, 'stop'),
        )
        # 2. Torso compresses forward in crouch then arches BACK tall (+0.03s lag) on each booming ring!
        self.torso = C(
            (0.00, H_TORSO_R), (0.22, 13.5), (0.40, -13.5), (0.56, -2.5),
            (0.69, -14.8), (0.97, 11.5, 'hit'), (1.11, H_TORSO_R - 1.8), (dur, H_TORSO_R, 'stop'),
        )
        # 3. Staggered towering bell hoist & double booming whip: shoulder -> elbow (+0.04s) -> bell (+0.06s)!
        self.arm_sh = C(
            (0.00, H_ARM_L_SH), (0.19, 8.0), (0.36, -58.0), (0.52, -38.0),
            (0.64, -60.0), (0.95, -12.0, 'hit'), (1.11, H_ARM_L_SH - 2.5), (dur, H_ARM_L_SH, 'stop'),
        )
        self.arm_el = C(
            (0.00, H_ARM_L_EL), (0.22, -14.0), (0.31, -2.0), (0.40, 34.0, 'hit'),
            (0.56, 12.0), (0.68, 36.0, 'hit'), (0.98, 6.0),
            (1.13, H_ARM_L_EL + 2.0), (dur, H_ARM_L_EL, 'stop'),
        )
        self.wrist = C(
            (0.00, H_HAND_BELL), (0.24, -26.0), (0.33, -38.0), (0.42, 46.0, 'hit3'),
            (0.58, -40.0), (0.70, 48.0, 'hit3'), (0.86, 12.0),
            (1.02, -14.0), (dur, H_HAND_BELL, 'stop'),
        )
        # 4. Neck & head lag torso (+0.05s / +0.07s)
        self.neck = C(
            (0.00, H_NECK_R), (0.24, 13.5), (0.43, -11.5), (0.58, -1.0),
            (0.72, -12.5), (0.99, 11.5), (1.13, H_NECK_R - 1.5), (dur, H_NECK_R, 'stop'),
        )
        self.head = C(
            (0.00, H_HEAD_R), (0.26, -15.5), (0.45, 11.5), (0.60, 0.5),
            (0.74, 13.0), (1.01, -13.5), (1.15, H_HEAD_R + 1.8), (dur, H_HEAD_R, 'stop'),
        )
        # 5. Heavy brass coin_case arm drops low on crouch then swings WIDE high-back (+28°) as booming counterweight!
        self.r_sh = C(
            (0.00, H_ARM_R_SH), (0.21, -14.0), (0.40, 26.0), (0.56, 12.0),
            (0.69, 28.0), (0.97, 2.0), (1.12, H_ARM_R_SH + 2.0), (dur, H_ARM_R_SH, 'stop'),
        )
        self.r_el = C(
            (0.00, H_ARM_R_EL), (0.25, 10.0), (0.44, 16.0), (0.60, 8.0),
            (0.73, 18.0), (1.00, -10.0), (1.14, H_ARM_R_EL + 1.5), (dur, H_ARM_R_EL, 'stop'),
        )
        # 6. Rapid double-360° (-720°) mechanical ratchet bursts on `reel_knob` (exact 0° mod 360° mix!)
        self.knob = C(
            (0.00, 0.0), (0.24, 0.0, 'stop'),
            (0.42, -360.0, 'hit'), (0.54, -360.0, 'stop'),
            (0.72, -720.0, 'hit'), (dur, -720.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        crouch = bell(t, 0.20, 0.13)
        hoist = window(t, 0.28, 0.38, 0.78, 0.92)
        boom1 = bell(t, 0.42, 0.075)
        boom2 = bell(t, 0.70, 0.075)
        boom = boom1 + boom2
        stomp = bell(t, 0.94, 0.07)

        shk = (
            shake(t, 0.42, 2.4, 13.5, 8.5)
            + shake(t, 0.70, 2.8, 13.0, 8.0)
            + shake(t, 0.94, 1.8, 14.0, 10.5)
        )
        tr_buzz = 1.6 * hoist * buzz(t, freq=19.0, seed=1.1)

        _ik_stance(
            P,
            body_dx=self.dx(t) + 0.9 * shk,
            body_dy=self.dy(t) - 1.2 * abs(shk),
            hip_r=self.hip(t),
            foot_l_off=H_FOOT_L,
            foot_r_off=H_FOOT_R,
        )

        # Deep pressurized crouch squash (`sx +0.05, sy -0.05`) -> towering chest-swell stretch (`sx -0.032, sy +0.042`)!
        P.add(
            'torso',
            r=self.torso(t) + 1.0 * shk + 0.7 * tr_buzz,
            sx=0.050 * crouch - 0.032 * hoist + 0.018 * stomp,
            sy=-0.050 * crouch + 0.042 * hoist - 0.020 * stomp,
            shx=2.6 * crouch - 3.2 * hoist,
            shy=3.6 * crouch - 5.2 * hoist,
        )
        # Bolted drum thumps hard on each booming ratchet burst (stays <= 4.2° bolted!)
        P.add('reel', r=-3.2 * boom + 0.5 * tr_buzz, y=-3.2 * boom, sy=-0.022 * boom)
        P.add('reel_knob', r=self.knob(t))

        P.add('neck', r=self.neck(t) + 0.8 * tr_buzz)
        P.add('head', r=self.head(t) + 1.4 * shk)
        # Clerk cap hops +12px on each booming alarm ring + clatter on stomp!
        cap_hop = 12.0 * bell(t, 0.45, 0.09) + 13.5 * bell(t, 0.73, 0.09) + 4.5 * bell(t, 0.97, 0.07)
        P.add('cap', r=H_CAP_R - 8.5 * hoist + 2.8 * shk, y=H_CAP_Y + cap_hop)

        P.add('arm_l_sh', r=self.arm_sh(t) - 2.5 * boom, x=-10.0 * hoist + 6.0 * crouch)
        P.add('arm_l_el', r=self.arm_el(t) + 4.0 * boom)
        P.add('hand_bell', r=self.wrist(t) + 4.0 * shk)

        P.add('arm_r_sh', r=self.r_sh(t))
        P.add('arm_r_el', r=self.r_el(t))

        f = _make_frame(P, t, self.dur, fade_springs=0.20)
        _apply_coastal_breeze(f, t, period=None, amp=0.65)
        _ribbon_breeze(f, base=12.0 * boom + 5.0 * hoist, mid=4.0 * boom + 2.5 * tr_buzz, tip=4.0 * shk)
        f.bias['coin_case'] = 18.0 * crouch - 24.0 * boom
        # Crimson-gold blazing alarm flare on each boom!
        g_mix = clamp(0.65 * boom)
        glow_rgb = (
            lerp(CRIMSON_RGB[0], GOLD_RGB[0], g_mix),
            lerp(CRIMSON_RGB[1], GOLD_RGB[1], g_mix),
            lerp(CRIMSON_RGB[2], GOLD_RGB[2], g_mix),
        )
        _apply_glows(f, eyes=0.94 + 0.06 * boom, cap=0.92 + 0.08 * boom, win=1.0, rgb=glow_rgb)
        _bell_wave_pulses(
            P, f.extra.setdefault('slot_rgba', {}), t,
            pulses=[(0.38, 0.17), (0.66, 0.24)],
            rgb=WAVE_ALARM_RGB, max_alpha=0.98, rot_wiggle=6.5 * shk,
            scale_base=-0.04, scale_grow=0.96,
        )
        return f


# ============================================================================= 5. cast (1.25s — Chunky Print Lunge, hit @ 0.58s!)
class Cast:
    """`狂印杂票` (1.25s, hit @ 0.58s — Dynamic Chunky Ticket-Printing Lunge!):
    - Phase 1 (0.00..0.40s): Living rear-weight coil (`dx +26px, dy -32px, torso -11°`) cranking back
      `reel_knob` rapidly (4-bone `ribbon` visibly feeding & rippling!) with TWO distinct chunky
      cash-register recoil pops (`chug1 @ 0.22s`, `chug2 @ 0.36s`) firing 2 painted Scrap Tickets
      (`ticket_1`, `ticket_2`) cleanly from the belly slot!
    - Phase 2 (0.40..0.76s): Forceful forward front-boot step (`step_profile` dx=-40px, lift=34px) +
      cascading belly-slot thrust & sweeping bell flourish (`hips 0.54s` -> `torso 0.57s` -> `arm_l_sh 0.57s`
      -> `arm_l_el` drags then whips open `0.59s` -> `hand_bell 0.60s`), wide swinging `coin_case` counterweight,
      and living follow-through (zero concrete freeze!).
    - Phase 3 (0.78..1.25s): Grounded return step + trailing elastic staggered recovery into exact hostile stance!"""

    def __init__(self) -> None:
        dur = 1.25
        self.dur = dur
        # 1. Hips & legs lead rear coil -> explosive belly-slot lunge (0.54s) -> living glide (0.68s) -> return!
        self.dx = C(
            (0.00, H_DX), (0.18, 18.0), (0.37, 26.0),
            (0.54, -52.0, 'hit3'), (0.68, -57.0), (0.82, -46.0),
            (1.11, H_DX + 4.0), (dur, H_DX, 'stop'),
        )
        self.dy = C(
            (0.00, H_DY), (0.20, -30.0), (0.36, -32.0), (0.44, -22.0),
            (0.55, -35.0, 'hit3'), (0.68, -37.5), (0.86, -26.0),
            (1.12, H_DY + 2.5), (dur, H_DY, 'stop'),
        )
        self.hip = C(
            (0.00, H_HIP_R), (0.22, -5.0), (0.39, -7.8),
            (0.55, 11.5, 'hit3'), (0.68, 12.8), (0.86, 7.5),
            (1.13, H_HIP_R - 1.0), (dur, H_HIP_R, 'stop'),
        )
        # 2. Torso lags +0.03s behind hips, compressing on BOTH print pops then surging forward!
        self.torso = C(
            (0.00, H_TORSO_R), (0.21, -7.5), (0.39, -11.2),
            (0.57, 15.0, 'hit3'), (0.70, 16.5), (0.88, 9.5),
            (1.15, H_TORSO_R - 1.8), (dur, H_TORSO_R, 'stop'),
        )
        # 3. Cascading bell flourish: shoulder (+0.03s) -> elbow DRAGS then WHIPS (+0.05s) -> bell (+0.06s),
        #    aimed cleanly forward-down ABOVE the carpet line!
        self.arm_sh = C(
            (0.00, H_ARM_L_SH), (0.22, -34.0), (0.41, -46.0),
            (0.57, -18.0, 'hit3'), (0.70, -16.0), (0.88, -24.0),
            (1.15, H_ARM_L_SH - 2.2), (dur, H_ARM_L_SH, 'stop'),
        )
        self.arm_el = C(
            (0.00, H_ARM_L_EL), (0.24, 16.0), (0.42, 14.0), (0.49, 10.0),
            (0.59, 40.0, 'hit3'), (0.71, 43.0), (0.90, 20.0),
            (1.17, H_ARM_L_EL - 2.0), (dur, H_ARM_L_EL, 'stop'),
        )
        self.wrist = C(
            (0.00, H_HAND_BELL), (0.24, -18.0), (0.43, -28.0), (0.50, -30.0),
            (0.60, 28.0, 'hit3'), (0.72, 31.0), (0.92, 6.0),
            (1.18, H_HAND_BELL - 2.5), (dur, H_HAND_BELL, 'stop'),
        )
        # 4. Neck & head lag torso (+0.05s / +0.07s)
        self.neck = C(
            (0.00, H_NECK_R), (0.24, -5.5), (0.42, -9.0),
            (0.60, 14.5, 'hit'), (0.73, 16.0), (0.92, 9.5),
            (1.17, H_NECK_R - 1.2), (dur, H_NECK_R, 'stop'),
        )
        self.head = C(
            (0.00, H_HEAD_R), (0.26, 4.0), (0.44, 6.5),
            (0.62, -16.5, 'hit'), (0.75, -18.0), (0.94, -11.5),
            (1.19, H_HEAD_R + 1.5), (dur, H_HEAD_R, 'stop'),
        )
        # 5. Heavy coin_case counterweight arm coils low during printing then swings diagonally back (NEVER horizontal!)
        self.r_sh = C(
            (0.00, H_ARM_R_SH), (0.24, -6.0), (0.42, -9.0),
            (0.59, 10.0, 'hit'), (0.74, 12.0), (0.96, 9.0),
            (1.16, H_ARM_R_SH + 2.0), (dur, H_ARM_R_SH, 'stop'),
        )
        self.r_el = C(
            (0.00, H_ARM_R_EL), (0.28, 4.0), (0.46, 6.0),
            (0.63, 4.0), (0.78, 6.0), (1.00, -2.0),
            (1.18, H_ARM_R_EL + 1.5), (dur, H_ARM_R_EL, 'stop'),
        )
        # 6. Rapid cranking ratchets on `reel_knob` (-720° total = exact 0° mod 360° mix!):
        #    chug 1 (0.22s -> -180°), chug 2 (0.36s -> -360°), thrust burst (0.58s -> -720°)!
        self.knob = C(
            (0.00, 0.0), (0.14, 0.0, 'stop'),
            (0.24, -180.0, 'hit'), (0.30, -180.0, 'stop'),
            (0.38, -360.0, 'hit'), (0.48, -360.0, 'stop'),
            (0.62, -720.0, 'hit'), (dur, -720.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        # Grounded zero-skate front-boot lunge step & return step!
        s1_x, s1_y, s1_r = step_profile(t, 0.40, 0.16, dx=-40.0, lift=34.0, push_toe=15.0, land_heel=-11.0)
        s2_x, s2_y, s2_r = step_profile(t, 0.82, 0.25, dx=40.0, lift=22.0)
        fl_x = H_FOOT_L[0] + s1_x + s2_x
        fl_y = max(s1_y, s2_y)
        fl_r = s1_r + s2_r

        # TWO distinct chunky cash-register printing recoil pops!
        chug1 = bell(t, 0.22, 0.055)
        chug2 = bell(t, 0.36, 0.055)
        chug = chug1 + chug2
        hit_imp = bell(t, 0.58, 0.075)
        sh = (
            shake(t, 0.22, 1.5, 16.0, 14.0)
            + shake(t, 0.36, 1.7, 16.0, 13.0)
            + shake(t, 0.58, 3.2, 12.0, 7.2)
        )

        _ik_stance(
            P,
            body_dx=self.dx(t) - 6.0 * chug + 0.9 * sh,
            body_dy=self.dy(t) - 5.5 * chug - 1.2 * abs(sh),
            hip_r=self.hip(t),
            foot_l_off=(fl_x, fl_y),
            foot_r_off=H_FOOT_R,
            ankle_l_deg=fl_r,
            ankle_r_deg=0.0,
        )

        tr = self.torso(t)
        # Distinct chunky cash-register squash-pops on BOTH ticket prints + forward belly-slot thrust!
        P.add(
            'torso',
            r=tr - 3.4 * chug + 0.9 * sh,
            sx=0.046 * chug + 0.028 * hit_imp,
            sy=-0.052 * chug - 0.030 * hit_imp,
            shx=-2.2 * chug + 3.4 * hit_imp,
            shy=0.28 * (tr - H_TORSO_R) + 2.2,
        )
        # Bolted 3/4 reel housing clunks crisply on each print pop (stays <= 4.0° bolted!)
        P.add('reel', r=-3.4 * chug + 1.2 * hit_imp, y=-4.2 * chug, sy=-0.026 * chug)
        P.add('reel_knob', r=self.knob(t))

        P.add('neck', r=self.neck(t) - 2.5 * chug)
        P.add('head', r=self.head(t) + 1.5 * sh)
        # Cap mini-pops on both print chugs & lunge slam!
        cap_hop = 7.5 * bell(t, 0.24, 0.06) + 8.5 * bell(t, 0.38, 0.06) + 8.0 * bell(t, 0.61, 0.09)
        P.add('cap', r=H_CAP_R + 0.38 * (tr - H_TORSO_R) + 2.8 * sh, y=H_CAP_Y + cap_hop)

        P.add('arm_l_sh', r=self.arm_sh(t), x=-12.0 * window(t, 0.50, 0.58, 0.72, 0.92))
        P.add('arm_l_el', r=self.arm_el(t))
        P.add('hand_bell', r=self.wrist(t) + 4.0 * sh)

        P.add('arm_r_sh', r=self.r_sh(t))
        P.add('arm_r_el', r=self.r_el(t))

        f = _make_frame(P, t, self.dur, fade_springs=0.20)
        _apply_coastal_breeze(f, t, period=None, amp=0.65)
        _ribbon_breeze(f, base=14.0 * chug + 10.0 * hit_imp, mid=5.5 * chug, tip=4.5 * sh)
        f.bias['coin_case'] = 14.0 * chug - 22.0 * hit_imp
        _apply_glows(
            f,
            eyes=0.90 + 0.10 * max(chug, hit_imp),
            cap=0.88 + 0.12 * max(chug, hit_imp),
            win=0.94 + 0.06 * max(chug, hit_imp),
            rgb=CRIMSON_RGB,
        )
        sr = f.extra.setdefault('slot_rgba', {})
        _bell_wave_pulses(
            P, sr, t,
            pulses=[(0.55, 0.30)],
            rgb=WAVE_CRIMSON_RGB, max_alpha=0.96, rot_wiggle=6.0 * sh,
            scale_base=-0.12, scale_grow=0.88,
        )
        # 2 real cropped `things_scrap_ticket.png` stubs fired from belly slot on the 2 chunky print pops!
        _ticket_flight(P, sr, 'ticket_1', t, 0.22, 0.68, -540.0, -18.0, 62.0, -310.0)
        _ticket_flight(P, sr, 'ticket_2', t, 0.36, 0.68, -610.0, -76.0, 44.0, 270.0)
        return f


# ============================================================================= 6. attack (1.15s — Heavy Counterweight Smash, hit @ 0.58s!)
class Attack:
    """Dedicated Heavy Brass Bell/Mallet Counterweight Smash (1.15s, hit @ 0.58s — 100% DISTINCT from `cast`!):
    - Phase 1 (0.00..0.38s): Living rising counterweight hoist — lifting `hand_bell` HIGH overhead (-56°)
      while heavy `coin_case` drops LOW (-14°) for real physical balance, with rising chest (-15°) & living buzz!
    - Phase 2 (0.38..0.68s): Heavy front-boot stomp (`step_profile` dx=-46px, lift=40px) -> cascading
      `hips (0.54s) -> torso (0.57s, impact squash sx +0.045, sy -0.045!) -> arm_l_sh (0.56s) ->
      arm_l_el DRAG (+12° @ 0.47s) THEN WHIP (+58° @ 0.585s!) -> hand_bell (+42° @ 0.59s)` thunderous
      downward smash with blazing `bell_wave` shockwave, furious 4-bone `ribbon` whip, AND **signature
      `cap` hopping `+18px` off his head from sheer impact shock (0.64s) and clanging back down `0.12s`
      later (`0.70s`, `hit3`) with crisp bounce!**
    - Phase 3 (0.68..1.15s): Weighty bottom-up uncurl (legs/hips -> torso -> arms -> head LAST) into exact hostile stance!"""

    def __init__(self) -> None:
        dur = 1.15
        self.dur = dur
        # 1. Hips & heavy stomp lead (0.54s) -> deep absorption (0.66s) -> weighty bottom-up recovery!
        self.dx = C(
            (0.00, H_DX), (0.17, 18.0), (0.36, 38.0),
            (0.54, -60.0, 'hit3'), (0.66, -65.0), (0.78, -50.0),
            (1.03, H_DX + 4.0), (dur, H_DX, 'stop'),
        )
        self.dy = C(
            (0.00, H_DY), (0.18, -14.0), (0.36, -10.0),
            (0.54, -36.0, 'hit3'), (0.66, -39.0), (0.80, -30.0),
            (1.04, H_DY + 2.5), (dur, H_DY, 'stop'),
        )
        self.hip = C(
            (0.00, H_HIP_R), (0.18, -5.5), (0.36, -10.5),
            (0.55, 13.0, 'hit3'), (0.66, 14.2), (0.82, 8.0),
            (1.05, H_HIP_R - 1.0), (dur, H_HIP_R, 'stop'),
        )
        # 2. Torso lags +0.03s behind hips
        self.torso = C(
            (0.00, H_TORSO_R), (0.20, -9.5), (0.38, -15.0),
            (0.57, 16.5, 'hit3'), (0.68, 18.2), (0.85, 10.5),
            (1.07, H_TORSO_R - 1.8), (dur, H_TORSO_R, 'stop'),
        )
        # 3. Cascading overhead smash whip: shoulder hoists -58° -> plunges -14°; elbow DRAGS (+10° @ 0.47s)
        #    then WHIPS hard forward-down (+46° @ 0.585s); hand_bell snaps through (+32° @ 0.59s) ABOVE carpet!
        self.arm_sh = C(
            (0.00, H_ARM_L_SH), (0.19, -42.0), (0.37, -58.0),
            (0.56, -14.0, 'hit3'), (0.67, -12.0), (0.86, -22.0),
            (1.08, H_ARM_L_SH - 2.5), (dur, H_ARM_L_SH, 'stop'),
        )
        self.arm_el = C(
            (0.00, H_ARM_L_EL), (0.21, 16.0), (0.38, 18.0), (0.47, 10.0),
            (0.585, 44.0, 'hit3'), (0.69, 47.0), (0.89, 18.0),
            (1.10, H_ARM_L_EL - 2.0), (dur, H_ARM_L_EL, 'stop'),
        )
        self.wrist = C(
            (0.00, H_HAND_BELL), (0.22, -22.0), (0.39, -34.0), (0.49, -36.0),
            (0.59, 32.0, 'hit3'), (0.70, 34.0), (0.91, 4.0),
            (1.11, H_HAND_BELL - 2.5), (dur, H_HAND_BELL, 'stop'),
        )
        # 4. Neck & head lag torso (+0.04s / +0.06s) — recover LAST during bottom-up uncurl!
        self.neck = C(
            (0.00, H_NECK_R), (0.22, -7.5), (0.40, -13.0),
            (0.59, 15.5, 'hit'), (0.71, 17.5), (0.90, 10.5),
            (1.09, H_NECK_R - 1.2), (dur, H_NECK_R, 'stop'),
        )
        self.head = C(
            (0.00, H_HEAD_R), (0.24, 5.0), (0.42, 9.0),
            (0.61, -17.5, 'hit'), (0.73, -19.5), (0.93, -12.5),
            (1.11, H_HEAD_R + 1.6), (dur, H_HEAD_R, 'stop'),
        )
        # 5. Signature `cap` hopping unmistakably off his head from sheer impact shock (+22px @ 0.64s)
        #    and clanging back down 0.12s later (0.70s, hit3) with crisp bounce!
        self.cap_x = C(
            (0.00, 0.0), (0.56, 0.0, 'stop'),
            (0.64, -6.0), (0.70, 0.0, 'hit3'), (dur, 0.0),
        )
        self.cap_y = C(
            (0.00, H_CAP_Y), (0.56, H_CAP_Y, 'stop'),
            (0.64, H_CAP_Y + 22.0), (0.70, H_CAP_Y, 'hit3'),
            (0.76, H_CAP_Y + 6.5), (0.82, H_CAP_Y, 'hit'), (dur, H_CAP_Y),
        )
        self.cap_r = C(
            (0.00, H_CAP_R), (0.38, -8.0), (0.56, 10.0),
            (0.64, -22.0), (0.70, 11.0, 'hit'), (0.78, -2.5),
            (1.08, H_CAP_R - 1.2), (dur, H_CAP_R, 'stop'),
        )
        # 6. Heavy `coin_case` drops LOW (cleanly above floor!) during overhead hoist (world ~-19.5°),
        #    then swings diagonally back (+11° local -> ~42° world, NEVER horizontal flagpole!) on smash!
        self.r_sh = C(
            (0.00, H_ARM_R_SH), (0.20, 4.0), (0.38, 6.0),
            (0.59, 10.0, 'hit3'), (0.73, 12.0), (0.94, 9.0),
            (1.09, H_ARM_R_SH + 2.0), (dur, H_ARM_R_SH, 'stop'),
        )
        self.r_el = C(
            (0.00, H_ARM_R_EL), (0.24, -4.0), (0.41, -4.0),
            (0.62, 4.0), (0.76, 6.0), (0.98, -2.0),
            (1.11, H_ARM_R_EL + 1.5), (dur, H_ARM_R_EL, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        # Thunderous front-boot stomp landing right on 0.55s + grounded return step!
        s1_x, s1_y, s1_r = step_profile(t, 0.37, 0.18, dx=-46.0, lift=40.0, push_toe=16.0, land_heel=-13.0)
        s2_x, s2_y, s2_r = step_profile(t, 0.76, 0.25, dx=46.0, lift=24.0)
        fl_x = H_FOOT_L[0] + s1_x + s2_x
        fl_y = max(s1_y, s2_y)
        fl_r = s1_r + s2_r

        coil_hold = window(t, 0.22, 0.30, 0.37, 0.42)
        tension = buzz(t, freq=19.0, seed=0.7) * coil_hold
        sh = shake(t, 0.58, 4.2, 11.5, 6.6)
        clang_sh = shake(t, 0.70, 1.8, 16.0, 13.0)
        hit_imp = bell(t, 0.58, 0.075)

        _ik_stance(
            P,
            body_dx=self.dx(t) + 1.5 * tension + 1.1 * sh,
            body_dy=self.dy(t) - 1.6 * abs(sh),
            hip_r=self.hip(t),
            foot_l_off=(fl_x, fl_y),
            foot_r_off=H_FOOT_R,
            ankle_l_deg=fl_r,
            ankle_r_deg=0.0,
        )

        tr = self.torso(t)
        # Rising counterweight stretch -> thunderous impact squash (`sx +0.045, sy -0.045`)!
        P.add(
            'torso',
            r=tr + 1.0 * tension + 1.1 * sh,
            sx=-0.028 * coil_hold + 0.045 * hit_imp,
            sy=0.032 * coil_hold - 0.045 * hit_imp,
            shx=-2.8 * coil_hold + 3.8 * hit_imp,
            shy=-5.0 * coil_hold + 5.8 * window(t, 0.50, 0.58, 0.68, 0.88),
        )
        # Bolted reel shudders subtly from stomp & heavy smash impact (stays <= 4.2° bolted!)
        P.add('reel', r=-2.6 * hit_imp + 0.35 * sh, y=-2.8 * hit_imp, sy=-0.020 * hit_imp)
        P.add('reel_knob', r=-90.0 * hit_imp)

        P.add('neck', r=self.neck(t) + 0.8 * tension + 1.0 * sh)
        P.add('head', r=self.head(t) + 1.8 * sh)
        P.add('cap', r=self.cap_r(t) + 3.2 * sh + 3.4 * clang_sh, x=self.cap_x(t), y=self.cap_y(t))

        P.add('arm_l_sh', r=self.arm_sh(t) + 0.9 * tension, x=-14.0 * window(t, 0.50, 0.58, 0.70, 0.88))
        P.add('arm_l_el', r=self.arm_el(t))
        P.add('hand_bell', r=self.wrist(t) + 4.8 * sh)

        P.add('arm_r_sh', r=self.r_sh(t))
        P.add('arm_r_el', r=self.r_el(t))

        f = _make_frame(P, t, self.dur, fade_springs=0.20)
        _apply_coastal_breeze(f, t, period=None, amp=0.55)
        _ribbon_breeze(f, base=-6.0 * coil_hold + 13.0 * hit_imp, mid=5.0 * hit_imp, tip=4.5 * sh)
        f.bias['coin_case'] = 16.0 * coil_hold - 26.0 * hit_imp
        _apply_glows(
            f,
            eyes=0.92 + 0.08 * max(coil_hold, hit_imp),
            cap=0.90 + 0.10 * hit_imp,
            win=0.94 + 0.06 * max(coil_hold, hit_imp),
            rgb=CRIMSON_RGB,
        )
        _bell_wave_pulses(
            P, f.extra.setdefault('slot_rgba', {}), t,
            pulses=[(0.55, 0.30)],
            rgb=WAVE_CRIMSON_RGB, max_alpha=0.98, rot_wiggle=-14.0 + 6.5 * sh,
            scale_base=-0.06, scale_grow=0.96,
        )
        return f


# ============================================================================= 7. alert (1.00s — Explosive Provocation Transform!)
class Alert:
    """Provocation alarm transform (1.00s, `idle_loop(0)` -> `hostile_idle_loop(0)`):
    - Explosive knee-squash shock recoil launching clerk `cap` `+42px` off his bronze head (-28°)
      with crisp metallic double clatter-bounce on the stomp!
    - `reel_knob` spins furiously (-720°) whipping the 4-bone `ribbon` wildly!
    - Heavy crimson-lit wide-stance stomp (`step_profile` zero-skate boots!) + staggered crimson bell raise
      & urgent warning double-ring settling into exact `hostile_idle_loop(0)`!"""

    def __init__(self) -> None:
        dur = 1.00
        self.dur = dur
        # 1. Hips recoil & stomp FIRST
        self.dx = C(
            (0.00, 0.0, 'go'), (0.13, 28.0, 'hit3'), (0.22, 31.0),
            (0.42, H_DX - 14.0, 'hit3'), (0.50, H_DX - 16.0), (0.76, H_DX + 3.0),
            (dur, H_DX, 'stop'),
        )
        self.dy = C(
            (0.00, _CALM_DY, 'go'), (0.14, -22.0, 'hit'), (0.24, -14.0),
            (0.42, -38.0, 'hit3'), (0.50, -40.5), (0.78, H_DY + 2.5),
            (dur, H_DY, 'stop'),
        )
        self.hip = C(
            (0.00, 0.0, 'go'), (0.13, -7.2, 'hit'), (0.22, -8.0),
            (0.43, H_HIP_R + 5.5, 'hit'), (0.52, H_HIP_R + 6.5), (0.78, H_HIP_R - 1.0),
            (dur, H_HIP_R, 'stop'),
        )
        # 2. Torso snaps +0.03s later
        self.torso = C(
            (0.00, 0.0, 'go'), (0.15, -14.0, 'hit3'), (0.25, -15.5),
            (0.45, H_TORSO_R + 8.5, 'hit3'), (0.55, H_TORSO_R + 9.5), (0.81, H_TORSO_R - 1.5),
            (dur, H_TORSO_R, 'stop'),
        )
        # 3. Neck & head lag +0.05s / +0.08s
        self.neck = C(
            (0.00, 0.0, 'go'), (0.17, -12.0, 'hit'), (0.27, -13.5),
            (0.47, H_NECK_R + 7.5, 'hit'), (0.58, H_NECK_R + 8.5), (0.83, H_NECK_R - 1.2),
            (dur, H_NECK_R, 'stop'),
        )
        self.head = C(
            (0.00, 0.0, 'go'), (0.19, 15.0, 'hit'), (0.29, 16.5),
            (0.49, H_HEAD_R - 8.0, 'hit'), (0.60, H_HEAD_R - 9.0), (0.85, H_HEAD_R + 1.5),
            (dur, H_HEAD_R, 'stop'),
        )
        # 4. Clerk `cap` launches +42px off head -> slams on stomp -> crisp double clatter-bounce!
        self.cap_y = C(
            (0.00, 0.0, 'go'), (0.16, 42.0), (0.28, 36.0),
            (0.43, H_CAP_Y, 'hit3'), (0.51, H_CAP_Y + 14.5), (0.58, H_CAP_Y, 'hit'),
            (0.64, H_CAP_Y + 6.5), (0.70, H_CAP_Y, 'hit'), (dur, H_CAP_Y),
        )
        self.cap_r = C(
            (0.00, 0.0, 'go'), (0.16, -28.0), (0.29, -20.0),
            (0.44, H_CAP_R + 10.0, 'hit'), (0.54, H_CAP_R - 4.0), (0.65, H_CAP_R + 5.0),
            (0.84, H_CAP_R - 1.0), (dur, H_CAP_R, 'stop'),
        )
        # 5. Staggered crimson bell raise & urgent double warning shake (CLEAR of cap!)
        self.arm_sh = C(
            (0.00, 0.0, 'go'), (0.15, 16.0, 'hit'), (0.38, -42.0),
            (0.56, -38.0), (0.76, -40.0), (0.90, H_ARM_L_SH + 2.5), (dur, H_ARM_L_SH, 'stop'),
        )
        self.arm_el = C(
            (0.00, 0.0, 'go'), (0.18, -12.0), (0.41, 26.0),
            (0.58, 22.0), (0.78, 26.0), (0.92, H_ARM_L_EL - 2.0), (dur, H_ARM_L_EL, 'stop'),
        )
        self.wrist = C(
            (0.00, 0.0, 'go'), (0.18, 20.0), (0.40, -28.0),
            (0.51, 34.0, 'hit3'), (0.61, -28.0, 'hit'), (0.71, 32.0, 'hit3'),
            (0.86, -14.0), (dur, H_HAND_BELL, 'stop'),
        )
        self.r_sh = C(
            (0.00, 0.0), (0.16, -14.0), (0.46, 20.0), (0.64, 16.0),
            (0.86, H_ARM_R_SH - 2.0), (dur, H_ARM_R_SH, 'stop'),
        )
        self.r_el = C(
            (0.00, 0.0), (0.20, 12.0), (0.50, 10.0), (0.70, 4.0),
            (0.88, H_ARM_R_EL + 1.5), (dur, H_ARM_R_EL, 'stop'),
        )
        # 6. `reel_knob` spins furiously (-720° = exact 0° mod 360° mix into hostile_idle_loop!)
        self.knob = C(
            (0.00, 0.0), (0.08, 0.0, 'stop'), (0.42, -360.0, 'hit'),
            (0.74, -720.0, 'hit'), (dur, -720.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        fl_x, fl_y, fl_r = step_profile(t, 0.22, 0.19, dx=H_FOOT_L[0], lift=34.0)
        fr_x, fr_y, fr_r = step_profile(t, 0.27, 0.16, dx=H_FOOT_R[0], lift=18.0)

        trem = window(t, 0.10, 0.16, 0.34, 0.42)
        stomp_sh = shake(t, 0.42, 3.4, 13.0, 8.2)
        hat_sh = shake(t, 0.58, 2.0, 15.5, 11.5)

        _ik_stance(
            P,
            body_dx=self.dx(t) + 1.8 * trem * buzz(t, 20.0, 0.3) + 0.9 * stomp_sh,
            body_dy=self.dy(t) - 1.3 * abs(stomp_sh),
            hip_r=self.hip(t),
            foot_l_off=(fl_x, fl_y),
            foot_r_off=(fr_x, fr_y),
            ankle_l_deg=fl_r,
            ankle_r_deg=fr_r,
        )

        tr = self.torso(t)
        P.add(
            'torso',
            r=tr + 1.0 * stomp_sh + 1.2 * trem * buzz(t, 18.0, 1.1),
            sx=-0.024 * bell(t, 0.15, 0.10) + 0.032 * bell(t, 0.43, 0.09),
            sy=0.028 * bell(t, 0.15, 0.10) - 0.030 * bell(t, 0.43, 0.09),
            shy=0.28 * tr,
        )
        # Bolted reel shudders subtly while `reel_knob` spins furiously (stays <= 4.0° bolted!)
        spin_on = window(t, 0.08, 0.16, 0.68, 0.80)
        P.add('reel', r=-2.6 * bell(t, 0.43, 0.08) + 0.9 * spin_on * buzz(t, 22.0, 0.6), y=-2.6 * bell(t, 0.43, 0.08))
        P.add('reel_knob', r=self.knob(t))

        P.add('neck', r=self.neck(t) + 0.8 * stomp_sh)
        P.add('head', r=self.head(t) + 1.6 * stomp_sh + 1.6 * trem * buzz(t, 21.0, 0.8))
        P.add('cap', r=self.cap_r(t) + 2.8 * stomp_sh + 2.6 * hat_sh + 3.5 * trem * buzz(t, 22.0, 1.8), y=self.cap_y(t))

        P.add('arm_l_sh', r=self.arm_sh(t))
        P.add('arm_l_el', r=self.arm_el(t))
        P.add('hand_bell', r=self.wrist(t) + 3.2 * stomp_sh)

        P.add('arm_r_sh', r=self.r_sh(t))
        P.add('arm_r_el', r=self.r_el(t))

        f = _make_frame(P, t, self.dur, fade_springs=0.20)
        _apply_coastal_breeze(f, t, period=None, amp=0.65)
        _ribbon_breeze(
            f,
            base=-9.0 * bell(t, 0.15, 0.10) + 12.0 * bell(t, 0.44, 0.14) + 7.5 * spin_on * buzz(t, 14.0, 0.4),
            mid=4.5 * spin_on * buzz(t, 16.0, 1.2),
            tip=4.5 * stomp_sh,
        )
        red_mix = ease_out(seg(t, 0.12, 0.34))
        rgb = (
            lerp(AMBER_RGB[0], CRIMSON_RGB[0], red_mix),
            lerp(AMBER_RGB[1], CRIMSON_RGB[1], red_mix),
            lerp(AMBER_RGB[2], CRIMSON_RGB[2], red_mix),
        )
        _apply_glows(f, eyes=0.65 + 0.35 * red_mix, cap=0.60 + 0.40 * red_mix, win=0.68 + 0.32 * red_mix, rgb=rgb)
        _bell_wave_pulses(
            P, f.extra.setdefault('slot_rgba', {}), t,
            pulses=[(0.48, 0.24), (0.68, 0.24)],
            rgb=WAVE_CRIMSON_RGB, max_alpha=0.96, rot_wiggle=5.0 * stomp_sh,
            scale_base=-0.12, scale_grow=0.88,
        )
        return f


# ============================================================================= 8. flee (1.65s — Juicy Farewell Bell + Zero-Skate Waddle Exit!)
class Flee:
    """Peaceful Turn 2 Farewell (1.65s):
    - Phase 1 (0.00..0.72s): Staggered courteous clerk bow (`hips -> torso -> head -> cap`) with sweeping
      cap tip (+26px, +28° forward tip, bounce settle!) + joyful golden double farewell bell-ring
      (CLEAR of tipping cap brim!) releasing TWO golden `bell_wave` rings!
    - Phase 2 (0.72..1.65s): Lively chunky 4-step waddle-stride zero-skate exit (`0.000px` foot drift,
      `0.000°` planted ankle rot!), lagged upper-body waddle (`g_lag` +0.05s), brisk opposing bell &
      coin-case swings, streaming 4-bone paper ribbon, fading cleanly off-right!"""

    # Non-overlapping step windows -> at every frame, the stance boot has LITERAL 0.000px drift & 0.000° rot!
    STEPS = (
        ('R', 0.72, 0.22, 108.0, 34.0),
        ('L', 0.94, 0.22, 216.0, 36.0),
        ('R', 1.16, 0.22, 216.0, 34.0),
        ('L', 1.38, 0.22, 216.0, 36.0),
    )

    def __init__(self) -> None:
        # Staggered courteous bow cascade (hips -> torso +0.04s -> head +0.08s -> cap tip!)
        self.bow_hip = C((0.0, 0.0), (0.11, -0.14), (0.31, 1.00), (0.50, 1.06), (0.70, 0.0, 'stop'))
        self.bow_torso = C((0.0, 0.0), (0.14, -0.16), (0.35, 1.00), (0.54, 1.08), (0.73, 0.0, 'stop'))
        self.bow_head = C((0.0, 0.0), (0.17, -0.15), (0.39, 1.00), (0.58, 1.08), (0.76, 0.0, 'stop'))
        # Sweeping cap-tip arc + bounce settle onto head right before waddle!
        self.cap_y = C(
            (0.00, 0.0), (0.15, 0.0, 'stop'), (0.36, 26.0), (0.54, 22.0),
            (0.71, 0.0, 'hit3'), (0.77, 6.0), (0.83, 0.0, 'hit'), (1.65, 0.0),
        )
        self.cap_x = C((0.0, 0.0), (0.15, 0.0, 'stop'), (0.38, -14.0), (0.55, -15.5), (0.71, 0.0, 'hit'), (1.65, 0.0))
        self.cap_r = C(
            (0.00, 0.0), (0.15, 0.0, 'stop'), (0.37, 26.0), (0.55, 29.0),
            (0.71, -3.5, 'hit'), (0.82, 0.0), (1.65, 0.0),
        )
        # Joyful double farewell bell ring (arm_l_sh -> arm_l_el -> hand_bell CLEAR of tipping cap!)
        self.bell_sh = C((0.0, 0.0), (0.12, 4.0), (0.26, -24.0), (0.44, -28.0), (0.68, 0.0, 'stop'))
        self.bell_el = C((0.0, 0.0), (0.14, -6.0), (0.29, 28.0), (0.47, 32.0), (0.70, 0.0, 'stop'))
        self.bell_w = C(
            (0.00, 0.0), (0.18, -22.0), (0.29, 34.0, 'hit3'),
            (0.39, -24.0, 'hit'), (0.49, 34.0, 'hit3'), (0.64, -6.0), (0.72, 0.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        bh = self.bow_hip(t)
        bt = self.bow_torso(t)
        bhd = self.bow_head(t)
        g = walk_gait(t, self.STEPS, vault_amp=7.5, dip_amp=5.0)
        g_lag = walk_gait(max(0.0, t - 0.05), self.STEPS, vault_amp=7.5, dip_amp=5.0)
        walk_on = smooth(seg(t, 0.68, 0.78))
        # Walk crouch base (-20px) keeps both legs strictly inside IK envelope during every lively stride!
        base_dy = lerp(_CALM_DY, -20.0, walk_on)
        body_dx = g['bx'] - 8.0 * max(0.0, bh) + 5.0 * max(0.0, -bh)
        body_dy = base_dy + g['by'] - 13.0 * max(0.0, bh)
        hip_r = 4.2 * bh + 1.15 * g['hip_r'] - 2.2 * walk_on

        _ik_stance(
            P,
            body_dx=body_dx,
            body_dy=body_dy,
            hip_r=hip_r,
            foot_l_off=(g['lx'], g['ly']),
            foot_r_off=(g['rx'], g['ry']),
            ankle_l_deg=g['lr'],
            ankle_r_deg=g['rr'],
            shadow_dx=g['bx'],
        )

        swing = g['arm_swing']
        swing_lag = g_lag['arm_swing']
        hat_settle = shake(t, 0.71, 3.6, 13.0, 12.0)

        P.add(
            'torso',
            r=12.5 * bt - 4.0 * walk_on + 3.4 * swing_lag,
            sx=-0.016 * max(0.0, bt),
            sy=0.018 * max(0.0, bt),
            shy=3.2 * bt - 2.6 * walk_on + 1.4 * swing_lag,
        )
        P.add('reel', r=-1.8 * walk_on + 1.6 * swing_lag)
        P.add('reel_knob', r=-90.0 * smooth(seg(t, 0.24, 0.52)))
        P.add('neck', r=11.0 * bt - 2.5 * walk_on - 1.5 * swing_lag)
        P.add('head', r=6.5 * bhd + 1.8 * walk_on + 2.2 * swing_lag)
        P.add(
            'cap',
            r=self.cap_r(t) + hat_settle + 2.4 * swing_lag,
            x=self.cap_x(t),
            y=self.cap_y(t) + 2.5 * walk_on * abs(swing),
        )

        # Bell arm opens forward-left CLEAR of tipping cap during farewell chime, then swings briskly on waddle exit!
        P.add('arm_l_sh', r=self.bell_sh(t) + 18.0 * swing_lag)
        P.add('arm_l_el', r=self.bell_el(t) + 13.0 * swing_lag)
        P.add('hand_bell', r=self.bell_w(t) + 11.0 * swing_lag)

        P.add('arm_r_sh', r=14.0 * bt - 17.0 * swing_lag)
        P.add('arm_r_el', r=10.0 * bt - 12.0 * swing_lag)

        fade = 1.0 - smoother(seg(t, 1.24, 1.62))
        f = _make_frame(P, tint=(1.0, 1.0, 1.0, fade))
        _apply_coastal_breeze(f, t, period=None, amp=0.65)
        # Ribbon streams gracefully leftward behind Seller as he waddles briskly right (0 collar folds!)
        _ribbon_breeze(f, base=-10.0 * walk_on + 3.5 * swing_lag, mid=-4.0 * walk_on, tip=-3.5 * walk_on)
        _apply_glows(
            f,
            eyes=0.72 + 0.28 * max(0.0, bt),
            cap=0.68 + 0.32 * max(0.0, bt),
            win=0.76 + 0.24 * max(0.0, bt),
            rgb=GOLD_RGB,
        )
        _bell_wave_pulses(
            P, f.extra.setdefault('slot_rgba', {}), t,
            pulses=[(0.26, 0.24), (0.46, 0.26)],
            rgb=WAVE_GOLD_RGB, max_alpha=0.94,
            scale_base=-0.12, scale_grow=0.88,
        )
        return f


# ============================================================================= 9 & 10. hurt / hurt_hostile (0.55s)
class Hurt:
    """Staggered Whip-Recoil Flinch onto 100% flat planted boots (0.55s):
    - Hips absorb blow FIRST (0.07s) -> torso snaps back (+0.03s) -> shoulder (+0.03s) ->
      neck/head & elbow whip back (+0.06s) -> bell wrist (+0.08s) -> staggered elastic overshoot!
    - Clerk `cap` pops high (+26px hostile / +20px calm) with crisp metallic clatter-bounce!
    - Upgraded 240Hz `coin_case` & 4-bone `ribbon` whip wildly backward on impact!"""

    def __init__(self, hostile: bool) -> None:
        dur = 0.55
        self.dur = dur
        self.hostile = hostile
        # Distinct phase-lagged recoil curves (NO lockstep single scalar!)
        self.hip_c = C(
            (0.00, 0.0, 'go3'), (0.07, 1.00, 'hit3'), (0.14, 1.06),
            (0.26, 0.42), (0.40, -0.10), (dur, 0.0, 'stop'),
        )
        self.torso_c = C(
            (0.00, 0.0, 'go3'), (0.10, 1.00, 'hit3'), (0.18, 1.08),
            (0.30, 0.44), (0.44, -0.11), (dur, 0.0, 'stop'),
        )
        self.head_c = C(
            (0.00, 0.0, 'go3'), (0.13, 1.00, 'hit3'), (0.21, 1.10),
            (0.34, 0.46), (0.47, -0.12), (dur, 0.0, 'stop'),
        )
        self.arm_sh_c = C(
            (0.00, 0.0, 'go3'), (0.10, 1.00, 'hit3'), (0.19, 1.08),
            (0.32, 0.44), (0.45, -0.10), (dur, 0.0, 'stop'),
        )
        self.arm_el_c = C(
            (0.00, 0.0, 'go3'), (0.13, 1.00, 'hit'), (0.22, 1.12),
            (0.36, 0.46), (0.48, -0.10), (dur, 0.0, 'stop'),
        )
        base_cy = H_CAP_Y if hostile else 0.0
        self.cap_y = C(
            (0.00, base_cy, 'go3'), (0.12, base_cy + (26.0 if hostile else 20.0)),
            (0.27, base_cy, 'hit3'), (0.34, base_cy + 7.0),
            (0.41, base_cy, 'hit'), (dur, base_cy),
        )
        self.cap_r = C(
            (0.00, 0.0, 'go3'), (0.13, -25.0 if hostile else -20.0),
            (0.28, 6.0, 'hit'), (0.39, -3.5), (dur, 0.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        hh = self.hip_c(t)
        ht = self.torso_c(t)
        hd = self.head_c(t)
        ha_sh = self.arm_sh_c(t)
        ha_el = self.arm_el_c(t)
        sh = shake(t, 0.06, 2.8, 15.0, 9.5)
        hat_sh = shake(t, 0.27, 2.2, 16.0, 12.5)
        hos = self.hostile

        base_dx = H_DX if hos else 0.0
        base_dy = H_DY if hos else _CALM_DY
        base_hr = H_HIP_R if hos else 0.0
        fl = H_FOOT_L if hos else (0.0, 0.0)
        fr = H_FOOT_R if hos else (0.0, 0.0)

        _ik_stance(
            P,
            body_dx=base_dx + 28.0 * hh + 0.9 * sh,
            body_dy=base_dy - 13.0 * max(0.0, hh),
            hip_r=base_hr - 8.5 * hh,
            foot_l_off=fl,
            foot_r_off=fr,
        )

        P.add(
            'torso',
            r=(H_TORSO_R if hos else 0.0) - 12.5 * ht + 1.1 * sh,
            sx=0.024 * max(0.0, hh),
            sy=-0.024 * max(0.0, hh),
            shy=(2.4 if hos else 0.0) - 4.4 * ht,
        )
        P.add('reel', r=2.4 * ht + 0.35 * sh, y=1.8 * ht)
        P.add('neck', r=(H_NECK_R if hos else 0.0) - 13.0 * ht)
        P.add('head', r=(H_HEAD_R if hos else 0.0) + 18.5 * hd + 1.6 * sh)
        P.add('cap', r=(H_CAP_R if hos else 0.0) + self.cap_r(t) + 2.6 * sh + hat_sh, y=self.cap_y(t))

        P.add('arm_l_sh', r=(H_ARM_L_SH if hos else 0.0) + 22.0 * ha_sh)
        P.add('arm_l_el', r=(H_ARM_L_EL if hos else 0.0) + 14.0 * ha_el)
        P.add('hand_bell', r=(H_HAND_BELL if hos else 0.0) + 28.0 * ha_el + 3.4 * sh)

        P.add('arm_r_sh', r=(H_ARM_R_SH if hos else 0.0) + 16.0 * ha_sh)
        P.add('arm_r_el', r=(H_ARM_R_EL if hos else 0.0) + 13.0 * ha_el)

        f = _make_frame(P, t, self.dur, fade_springs=0.18)
        _apply_coastal_breeze(f, t, period=None, amp=0.45)
        _ribbon_breeze(f, base=9.5 * ht, mid=3.0 * hd, tip=3.0 * sh)
        f.bias['coin_case'] = -18.0 * ha_el
        dim = max(0.0, ht)
        _apply_glows(
            f,
            eyes=0.92 - 0.54 * dim,
            cap=0.86 - 0.50 * dim,
            win=0.90 - 0.50 * dim,
            rgb=CRIMSON_RGB if hos else AMBER_RGB,
        )
        return f


# ============================================================================= 11 & 12. summon / revive (0.85s)
class Summon:
    """Grounded 3-step zero-skate `walk_gait` entrance onto carpet (`0.000px` stance drift, `0.000°` ankle rot!)
    with staggered upper-body stride lag, lively coastal breeze, and smooth settle into exact `idle_loop(0)`."""

    START_X = 200.0
    STEPS = (
        ('L', 0.06, 0.23, -100.0, 28.0),
        ('R', 0.29, 0.23, -200.0, 30.0),
        ('L', 0.52, 0.22, -100.0, 22.0),
    )

    def __init__(self, is_revive: bool = False) -> None:
        self.dur = 0.85
        self.is_revive = is_revive
        self.neck_turn = C((0.00, 4.0), (0.40, 3.2), (0.68, -2.2), (0.78, 0.8), (self.dur, 0.0, 'stop'))
        self.head_turn = C((0.00, -3.5), (0.42, -2.8), (0.70, 2.4), (0.80, -0.8), (self.dur, 0.0, 'stop'))

    def __call__(self, t: float) -> Frame:
        P = Pose()
        g = walk_gait(t, self.STEPS, vault_amp=6.0, dip_amp=4.2)
        g_lag = walk_gait(max(0.0, t - 0.05), self.STEPS, vault_amp=6.0, dip_amp=4.2)
        settle = smooth(seg(t, 0.66, self.dur))
        body_dy = lerp(-18.0, _CALM_DY, settle) + g['by']

        _ik_stance(
            P,
            body_dx=self.START_X + g['bx'],
            body_dy=body_dy,
            hip_r=g['hip_r'],
            foot_l_off=(self.START_X + g['lx'], g['ly']),
            foot_r_off=(self.START_X + g['rx'], g['ry']),
            ankle_l_deg=g['lr'],
            ankle_r_deg=g['rr'],
            shadow_dx=self.START_X + g['bx'],
        )

        swing_lag = g_lag['arm_swing']
        inv = 1.0 - settle
        P.add('torso', r=5.0 * inv + 2.8 * swing_lag, shy=2.2 * inv + 1.0 * swing_lag)
        P.add('reel', r=-1.4 * inv + 1.0 * swing_lag)
        P.add('neck', r=self.neck_turn(t))
        P.add('head', r=self.head_turn(t))
        P.add('cap', r=3.4 * kick(t, 0.72, 4.5, 8.5), y=2.0 * bell(t, 0.72, 0.08))

        # Revive includes a cheerful staggered brass ready-bell ring as the furnace reignites!
        bell_flare = bell(t, 0.68, 0.14) if self.is_revive else 0.0
        bell_flare_lag = bell(t, 0.71, 0.13) if self.is_revive else 0.0
        P.add('arm_l_sh', r=-14.0 * swing_lag - 18.0 * bell_flare)
        P.add('arm_l_el', r=-10.0 * swing_lag + 16.0 * bell_flare_lag)
        P.add('hand_bell', r=-8.0 * swing_lag + 24.0 * bell_flare_lag)
        if self.is_revive:
            P.add('reel_knob', r=-90.0 * bell_flare)

        P.add('arm_r_sh', r=13.0 * swing_lag + 6.0 * bell_flare)
        P.add('arm_r_el', r=9.5 * swing_lag)

        u = clamp(t / self.dur)
        f = _make_frame(P, t, self.dur, fade_springs=0.18, tint=(1.0, 1.0, 1.0, smooth(seg(t, 0.0, 0.20))))
        _apply_coastal_breeze(f, t, period=None, amp=0.95)
        _ribbon_breeze(f, base=12.0 * inv + 5.0 * swing_lag + 8.0 * bell_flare)
        glow_boost = 0.34 * bell_flare
        _apply_glows(
            f,
            eyes=0.60 * u + glow_boost,
            cap=0.50 * u + glow_boost,
            win=0.58 * u + glow_boost,
            rgb=GOLD_RGB if (self.is_revive and bell_flare > 0.2) else AMBER_RGB,
        )
        if self.is_revive:
            _bell_wave_pulses(
                P, f.extra.setdefault('slot_rgba', {}), t,
                pulses=[(0.62, 0.22)],
                rgb=WAVE_GOLD_RGB, max_alpha=0.80,
                scale_base=-0.24, scale_grow=0.64,
            )
        return f


# ============================================================================= 13. die (1.30s — Dramatic Two-Stage Collapse!)
class Die:
    """Dramatic Two-Stage Automaton Collapse (1.30s, 0 mesh inversions, grounded carpet clearance!):
    - Stage 0 (0.00..0.32s): Escalating short-circuit `buzz()` spasm, frantic `reel_knob` jitter & cap rattle!
    - Stage 1 (0.30..0.58s): **KNEE-BUCKLE DROP FIRST** (`dy` drops -22 -> -54px, front knee folding before
      rear knee while `torso` & `head` LAG upright!)
    - Stage 2 (0.56..0.94s): Heavy forward cash-register **TORSO-PITCH (0.88s) -> HEAD-SLUMP (0.92s)** lag
      slamming onto the carpet (`dy -86px` @ 0.86s, `hit3`) with genuine floor bounce (-74 -> -85 -> -82px),
      triple-bouncing tumbling clerk `cap`, heavy `coin_case` clattering onto carpet, 4-bone `ribbon` draping
      limp, and furnace lights flickering out!"""

    def __init__(self) -> None:
        dur = 1.30
        self.dur = dur
        # 1. Stage 1 knee-buckle FIRST -> Stage 2 heavy carpet slam @ 0.86s with juicy bounce (grounded clearance!)
        self.dx = C(
            (0.00, H_DX), (0.30, H_DX + 8.0), (0.56, H_DX - 14.0),
            (0.86, H_DX - 8.0, 'hit3'), (0.98, H_DX - 6.0), (dur, H_DX - 8.0, 'stop'),
        )
        self.dy = C(
            (0.00, H_DY), (0.30, -28.0), (0.56, -46.0),
            (0.86, -64.0, 'hit3'), (0.95, -54.0), (1.05, -63.0, 'hit'),
            (1.13, -60.0), (dur, -61.5, 'stop'),
        )
        self.hip = C(
            (0.00, H_HIP_R), (0.30, 4.5), (0.56, 10.5),
            (0.86, 16.5, 'hit3'), (0.96, 14.5), (dur, 16.0, 'stop'),
        )
        # 2. Torso LAGS upright during knee-buckle (only +8.5° @ 0.56s!) then pitches heavily forward (+0.03s)!
        self.torso = C(
            (0.00, H_TORSO_R), (0.30, 4.0), (0.56, 8.5),
            (0.89, 17.5, 'hit3'), (0.99, 15.0), (1.09, 16.8), (dur, 16.0, 'stop'),
        )
        # 3. Neck & head LAG further behind torso (+0.05s / +0.07s)
        self.neck = C(
            (0.00, H_NECK_R), (0.32, 4.0), (0.58, 9.0),
            (0.91, 21.0, 'hit3'), (1.02, 18.5), (dur, 20.0, 'stop'),
        )
        self.head = C(
            (0.00, H_HEAD_R), (0.32, -12.0), (0.58, -5.0),
            (0.93, 13.0, 'hit3'), (1.04, 10.0), (1.14, 12.0), (dur, 11.0, 'stop'),
        )
        # 4. Arms slump lagging behind torso so bell & coin-case rest cleanly ON the carpet (never underground!)
        self.arm_l_sh = C(
            (0.00, H_ARM_L_SH), (0.32, -14.0), (0.58, -16.0),
            (0.90, -14.0, 'hit3'), (1.02, -17.0), (dur, -15.5, 'stop'),
        )
        self.arm_l_el = C(
            (0.00, H_ARM_L_EL), (0.34, 8.0), (0.60, 12.0),
            (0.92, 16.0, 'hit'), (1.04, 13.0), (dur, 14.5, 'stop'),
        )
        self.wrist = C(
            (0.00, H_HAND_BELL), (0.36, -6.0), (0.62, 2.0),
            (0.93, 12.0, 'hit'), (1.06, 9.0), (dur, 10.5, 'stop'),
        )
        self.r_sh = C(
            (0.00, H_ARM_R_SH), (0.32, 4.0), (0.60, -2.0),
            (0.91, -10.0, 'hit'), (1.04, -8.0), (dur, -9.5, 'stop'),
        )
        self.r_el = C(
            (0.00, H_ARM_R_EL), (0.34, -4.0), (0.62, 2.0),
            (0.93, 6.0, 'hit'), (1.06, 4.0), (dur, 5.0, 'stop'),
        )
        # 5. Triple-bouncing tumbling clerk `cap` resting cleanly above carpet!
        self.cap_x = C(
            (0.00, 0.0), (0.34, 2.0), (0.60, -18.0), (0.90, -48.0, 'hit'),
            (1.06, -56.0), (1.18, -59.0), (dur, -60.0),
        )
        self.cap_y = C(
            (0.00, H_CAP_Y), (0.34, 12.0), (0.58, 22.0),
            (0.90, -4.0, 'hit3'), (1.00, 10.0), (1.09, -6.0, 'hit'),
            (1.16, 0.0), (1.23, -6.0, 'hit'), (dur, -6.0),
        )
        self.cap_r = C(
            (0.00, H_CAP_R), (0.34, -14.0), (0.62, 20.0),
            (0.90, 48.0, 'hit'), (1.08, 54.0), (dur, 56.0),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        short = window(t, 0.03, 0.10, 0.30, 0.40)
        bz = buzz(t, freq=22.0, seed=0.4) * short
        fall = smooth(seg(t, 0.32, 0.88))
        fb = smoother(seg(t, 0.30, 0.78))
        rb = smoother(seg(t, 0.44, 0.86))

        bounce = abs(kick(t, 0.86, freq=3.6, damp=6.4)) * (1.0 - smooth(seg(t, 1.18, self.dur)))
        sh = shake(t, 0.86, 3.4, 11.0, 6.5)

        # Splaying boots outward as knees collapse keeps leg meshes 100% inversion-free while dropping DEEP!
        fl_x = H_FOOT_L[0] - 36.0 * fb
        fr_x = H_FOOT_R[0] + 38.0 * rb
        _ik_stance(
            P,
            body_dx=self.dx(t) + 5.5 * bz + 1.0 * sh,
            body_dy=self.dy(t) + 6.0 * bounce,
            hip_r=self.hip(t) + 1.2 * bz,
            foot_l_off=(fl_x, 0.0),
            foot_r_off=(fr_x, 0.0),
            ankle_l_deg=-8.0 * fb,
            ankle_r_deg=8.0 * rb,
            shadow_sx=0.38 * fall,
            max_knee_delta=46.0,
            max_ankle_delta=44.0,
        )

        P.add(
            'torso',
            r=self.torso(t) + 2.6 * bz + 1.5 * sh - 0.35 * bounce,
            sx=0.030 * bell(t, 0.86, 0.075),
            sy=-0.034 * bell(t, 0.86, 0.075),
            shy=2.4 + 4.2 * fall,
        )
        P.add('reel', r=2.2 * fall + 0.35 * sh, y=-2.0 * bell(t, 0.86, 0.07))
        P.add('reel_knob', r=-55.0 * short * math.sin(t * 26.0))

        P.add('neck', r=self.neck(t) + 2.2 * bz)
        P.add('head', r=self.head(t) + 4.2 * bz + 1.9 * sh)
        P.add('cap', r=self.cap_r(t) + 2.8 * sh, x=self.cap_x(t), y=self.cap_y(t) + 3.5 * bounce)

        P.add('arm_l_sh', r=self.arm_l_sh(t) + 3.5 * bz - 0.5 * bounce)
        P.add('arm_l_el', r=self.arm_l_el(t) + 0.6 * bounce)
        P.add('hand_bell', r=self.wrist(t) + 3.2 * sh)

        P.add('arm_r_sh', r=self.r_sh(t))
        P.add('arm_r_el', r=self.r_el(t))

        dark = smooth(seg(t, 0.65, 1.25))
        f = _make_frame(
            P,
            tint=(1.0 - 0.22 * dark, 1.0 - 0.24 * dark, 1.0 - 0.18 * dark, 1.0),
        )
        f.bias['coin_case'] = -22.0 * fall
        _ribbon_breeze(f, base=12.0 * fall, mid=9.0 * fall, tip=7.0 * fall)
        f.extra['spring_mix'] = 1.0 - 0.15 * smooth(seg(t, 1.12, self.dur))

        flicker = (
            0.88 * window(t, 0.0, 0.04, 0.28, 0.38) * (0.55 + 0.45 * math.sin(t * 56.0))
            + 0.52 * bell(t, 0.46, 0.06)
            + 0.34 * bell(t, 0.78, 0.05)
        )
        _apply_glows(
            f,
            eyes=flicker,
            cap=0.88 * flicker,
            win=0.92 * flicker,
            rgb=CRIMSON_RGB,
        )
        return f


# ============================================================================= Registry (Exact Gameplay Contract!)
CLIPS = [
    ('idle_loop',         3.20, True),
    ('hostile_idle_loop', 1.80, True),
    ('scan',              1.20, False),
    ('flee',              1.65, False),
    ('alert',             1.00, False),
    ('cast',              1.25, False),
    ('attack',            1.15, False),
    ('power_up',          1.20, False),
    ('hurt',              0.55, False),
    ('hurt_hostile',      0.55, False),
    ('summon',            0.85, False),
    ('revive',            0.85, False),
    ('die',               1.30, False),
]

ANIMS = {name: (dur, loop) for name, dur, loop in CLIPS}

FUNCS = {
    'idle_loop':         IdleLoop(),
    'hostile_idle_loop': HostileIdleLoop(),
    'scan':              Scan(),
    'flee':              Flee(),
    'alert':             Alert(),
    'cast':              Cast(),
    'attack':            Attack(),
    'power_up':          PowerUp(),
    'hurt':              Hurt(hostile=False),
    'hurt_hostile':      Hurt(hostile=True),
    'summon':            Summon(is_revive=False),
    'revive':            Summon(is_revive=True),
    'die':               Die(),
}

EVENTS = {
    'cast':   [('hit', 0.58)],
    'attack': [('hit', 0.58)],
}
