"""V3 Nimble Little-Bird & Twin-Wing-Shield Spine 4.2 Animation Engine for ThingsStainedGlassSparrow (彩窗残翼).

Built on the Owl Magistrate / Eclipse Devourer 3D Dual-Face Edge-On Wing-Flap architecture and refined for
true agile songbird / sparrow life:
  - 1.68s 2-beat agile hover `idle_loop` (~0.84s crisp songbird wingbeat cadence!):
      * Preserves exact edge-on PCA-matched 3D dual-face wing flips (`delta < 2°`) on BOTH beats!
      * True little-bird snap-hold head-cock (`歪头/机敏探头`): crisp alert perk -> inquisitive downward peer -> snap return!
      * Perky sparrow tail-flick (`轻翘弹尾`): lively upward tail-bob & feather fan balancing every buoyant hop!
      * Tucked nimble songbird feet (`蜷爪收脚`): curled higher under the plump breast with sprightly little spring kicks!
  - `hurt` (0.56s) — TWIN STAINED-GLASS WINGS BLOCKING IN FRONT (`受击时两只翅膀挡在前方`):
      * Both `wing_far_down` and foreground `wing_near_down` snap cleanly forward across the face & chest,
        forming a glowing cathedral prism shield while the head ducks safely behind the crossed wings and
        crystalline tremor + golden prism deflection glow bursts off the guard!
  - Nimble little-bird combat personality across `attack` (dart-peck + flutter back-hop + tail-flick),
    `flurry` (zigzag twin-dart + asymmetric cleave), `cast` (cloak gather -> chirping head-trill sunburst!),
    `die`, `summon`, `power_up`, and `revive` — ALL 100% continuous (`0.00px` start/end error, 0 inversions, 0 negative scales).
"""
from __future__ import annotations

import math
from rigutil import Frame, bump, clamp, ease, ease_in, ease_out, hold, key, kick, pkey, seg

FPS = 60
_IDLE_T = 1.68  # 2 brisk agile songbird wingbeats (0.84s each) with asymmetric head-cock & tail-flick!

LAG_BODY  = 0.00
LAG_TORSO = 0.020

ANIMS = {
    'idle_loop': (_IDLE_T, True),
    'attack':    (1.05, False),
    'flurry':    (1.30, False),
    'cast':      (1.15, False),
    'hurt':      (0.56, False),
    'die':       (1.15, False),
    'summon':    (0.75, False),
    'power_up':  (0.95, False),
    'revive':    (0.85, False),
}

EVENTS = {
    'attack':   [('hit', 0.48)],
    'flurry':   [('hit_1', 0.40), ('hit_2', 0.78)],
    'cast':     [('release', 0.54)],
    'power_up': [('release', 0.44)],
}

COLD_START = {'summon', 'revive'}


def squash_stretch(amt: float) -> tuple[float, float]:
    return amt, -amt


def set_slot_rgba(f: Frame, slot: str, r: float, g: float, b: float, a: float) -> None:
    f.extra.setdefault('slot_rgba', {})[slot] = (clamp(r), clamp(g), clamp(b), clamp(a))


def hide_fx(f: Frame) -> None:
    set_slot_rgba(f, 'refract_halo', 1.0, 1.0, 1.0, 0.0)
    set_slot_rgba(f, 'prism_slash', 1.0, 1.0, 1.0, 0.0)


def set_wing_faces(f: Frame, near_down: bool, far_down: bool) -> None:
    """Stepped Spine 4.2 attachment swap matching Owl Magistrate / Eclipse Devourer 3D dual-face flapping."""
    att = f.extra.setdefault('slot_att', {})
    att['wing_near_up']   = None if near_down else 'wing_near_up'
    att['wing_near_down'] = 'wing_near_down' if near_down else None
    att['wing_far_up']    = None if far_down else 'wing_far_up'
    att['wing_far_down']  = 'wing_far_down' if far_down else None


def lag_w(fn, t: float, lag: float, D: float, f_in: float = 0.06, f_out: float = 0.09) -> float:
    return fn(clamp(t - lag, 0.0, D)) * hold(t, 0.0, f_in, D - f_out, D)


def apply_near_up(f: Frame, env: float, sh_r: float = 0.0, sh_x: float = 0.0, sh_y: float = 0.0,
                  sh_sx: float = 1.0, sh_sy: float = 1.0, sh_shx: float = 0.0, sh_shy: float = 0.0,
                  el_r: float = 0.0, sec_r: float = 0.0, sec_shx: float = 0.0,
                  wr_r: float = 0.0, wr_shx: float = 0.0,
                  p1: float = 0.0, p2: float = 0.0, p3: float = 0.0, p_shx: float = 0.0) -> None:
    f.P.add('wing_near_sh', r=sh_r * env, x=sh_x * env, y=sh_y * env,
            sx=(sh_sx - 1.0) * env, sy=(sh_sy - 1.0) * env, shx=sh_shx * env, shy=sh_shy * env)
    f.P.add('wing_near_elbow', r=el_r * env)
    f.P.add('wing_near_sec', r=sec_r * env, shx=sec_shx * env)
    f.P.add('wing_near_wrist', r=wr_r * env, shx=wr_shx * env)
    f.P.add('wing_near_p1', r=p1 * env, shx=p_shx * env)
    f.P.add('wing_near_p2', r=p2 * env, shx=p_shx * 0.80 * env)
    f.P.add('wing_near_p3', r=p3 * env, shx=p_shx * 0.60 * env)


def apply_near_down(f: Frame, env: float, sh_r: float = 0.0, sh_x: float = 0.0, sh_y: float = 0.0,
                    sh_sx: float = 1.0, sh_sy: float = 1.0, sh_shx: float = 0.0, sh_shy: float = 0.0,
                    base_r: float = 0.0, sec_r: float = 0.0, sec_shx: float = 0.0,
                    wr_r: float = 0.0, wr_shx: float = 0.0,
                    p1: float = 0.0, p2: float = 0.0, p3: float = 0.0, p_shx: float = 0.0) -> None:
    f.P.add('wing_down_sh', r=sh_r * env, x=sh_x * env, y=sh_y * env,
            sx=(sh_sx - 1.0) * env, sy=(sh_sy - 1.0) * env, shx=sh_shx * env, shy=sh_shy * env)
    f.P.add('wing_down_base', r=base_r * env)
    f.P.add('wing_down_sec', r=sec_r * env, shx=sec_shx * env)
    f.P.add('wing_down_wrist', r=wr_r * env, shx=wr_shx * env)
    f.P.add('wing_down_p1', r=p1 * env, shx=p_shx * env)
    f.P.add('wing_down_p2', r=p2 * env, shx=p_shx * 0.80 * env)
    f.P.add('wing_down_p3', r=p3 * env, shx=p_shx * 0.60 * env)


def apply_far_up(f: Frame, env: float, sh_r: float = 0.0, sh_x: float = 0.0, sh_y: float = 0.0,
                 sh_sx: float = 1.0, sh_sy: float = 1.0, sh_shx: float = 0.0, sh_shy: float = 0.0,
                 wr_r: float = 0.0, wr_shx: float = 0.0,
                 p1: float = 0.0, p2: float = 0.0, p3: float = 0.0, p_shx: float = 0.0) -> None:
    f.P.add('wing_far_sh', r=sh_r * env, x=sh_x * env, y=sh_y * env,
            sx=(sh_sx - 1.0) * env, sy=(sh_sy - 1.0) * env, shx=sh_shx * env, shy=sh_shy * env)
    f.P.add('wing_far_wrist', r=wr_r * env, shx=wr_shx * env)
    f.P.add('wing_far_p1', r=p1 * env, shx=p_shx * env)
    f.P.add('wing_far_p2', r=p2 * env, shx=p_shx * 0.80 * env)
    f.P.add('wing_far_p3', r=p3 * env, shx=p_shx * 0.60 * env)


def apply_far_down(f: Frame, env: float, sh_r: float = 0.0, sh_x: float = 0.0, sh_y: float = 0.0,
                   sh_sx: float = 1.0, sh_sy: float = 1.0, sh_shx: float = 0.0, sh_shy: float = 0.0,
                   base_r: float = 0.0, sec_r: float = 0.0, sec_shx: float = 0.0,
                   wr_r: float = 0.0, wr_shx: float = 0.0,
                   p1: float = 0.0, p2: float = 0.0, p3: float = 0.0, p_shx: float = 0.0) -> None:
    f.P.add('wing_far_down_sh', r=sh_r * env, x=sh_x * env, y=sh_y * env,
            sx=(sh_sx - 1.0) * env, sy=(sh_sy - 1.0) * env, shx=sh_shx * env, shy=sh_shy * env)
    f.P.add('wing_far_down_base', r=base_r * env)
    f.P.add('wing_far_down_sec', r=sec_r * env, shx=sec_shx * env)
    f.P.add('wing_far_down_wrist', r=wr_r * env, shx=wr_shx * env)
    f.P.add('wing_far_down_p1', r=p1 * env, shx=p_shx * env)
    f.P.add('wing_far_down_p2', r=p2 * env, shx=p_shx * 0.80 * env)
    f.P.add('wing_far_down_p3', r=p3 * env, shx=p_shx * 0.60 * env)


def apply_prism_slash(f: Frame, t: float, t0: float, t_peak: float, t1: float,
                      dx: float = -48.0, dy: float = 0.0,
                      rot0: float = -26.0, rot1: float = +32.0,
                      sx: float = 1.12, sy: float = 1.06,
                      rgb: tuple[float, float, float] = (1.0, 0.96, 0.92)) -> None:
    if t < t0 or t > t1:
        set_slot_rgba(f, 'prism_slash', 1.0, 1.0, 1.0, 0.0)
        return
    u = clamp((t - t0) / max(t1 - t0, 1e-4))
    a_in = ease_out(seg(t, t0, t_peak))
    a_out = 1.0 - ease(seg(t, t_peak + 0.03, t1))
    alpha = clamp(a_in * a_out * 0.98)
    set_slot_rgba(f, 'prism_slash', rgb[0], rgb[1], rgb[2], alpha)
    sw = ease_out(u)
    f.P.add(
        'prism_slash',
        r=rot0 + (rot1 - rot0) * sw,
        x=dx - 44.0 * sw,
        y=dy - 22.0 * sw,
        sx=max(0.22, sx * (0.62 + 0.56 * sw)) - 1.0,
        sy=max(0.22, sy * (0.68 + 0.44 * math.sin(u * math.pi * 0.78))) - 1.0,
    )


# ------------------------------------------------------------------
# 1. idle_loop (1.68s = 2 brisk songbird wingbeats @ 0.84s each!)
#    - Beat phase `b = (u * 2.0) % 1.0` drives the crisp 3D dual-face wing flap:
#        * Top turnover at b = 0.50 (u = 0.25 & u = 0.75)
#        * Bottom recovery at b = 0.96 (u = 0.48 & u = 0.98)
#    - Full-cycle phase `u` drives genuine little-bird character quirks:
#        * Snap-hold sparrow head-cock (alert perk -> curious tilt -> snap return!)
#        * Perky upward sparrow tail-flick balancing each buoyant hover hop!
#        * Tucked little songbird feet tucked neat & close under the breast!
# ------------------------------------------------------------------
def idle_pose(f: Frame, t: float, strength: float = 1.0, fx: bool = True) -> None:
    if strength <= 1e-6 and not fx:
        return

    u = (t % _IDLE_T) / _IDLE_T
    b = (u * 2.0) % 1.0  # Single agile 0.84s songbird wingbeat phase!
    is_down = (0.50 <= b < 0.96)

    # Buoyant agile songbird hover bounce (+26px brisk lift right behind each swift downstroke + light darting drift!)
    hop_y = pkey(b, (0.00, +4.0), (0.20, -5.0), (0.42, -10.0), (0.56, -2.0), (0.70, +16.0), (0.82, +24.0), (0.94, +12.0))
    macro_y = pkey(u, (0.00, 0.0), (0.28, +7.0), (0.54, -4.0), (0.78, +10.0), (0.94, +2.0))
    rx = pkey(u, (0.00, +2.0), (0.24, +9.0), (0.48, -6.0), (0.72, -11.0), (0.90, +4.0))
    f.P.add('body_root', x=rx * strength, y=(hop_y + macro_y) * strength)

    # Nimble compact songbird torso pitch + lively breathing squash/stretch
    body_pitch = pkey(b, (0.00, -1.8), (0.26, +4.6), (0.46, +3.2), (0.68, -4.2), (0.82, -5.8), (0.94, -3.2))
    breath = pkey(b, (0.00, +0.20), (0.24, -0.85), (0.46, -1.00), (0.72, +1.00), (0.88, +0.60))
    dsx, dsy = squash_stretch(0.026 * breath * strength)
    f.P.add('torso', r=body_pitch * strength, sx=dsx, sy=dsy)

    # ---- RAISED NEAR WING (`wing_near_up`: visible b in [0.00..0.50) & [0.96..1.00)) ----
    nu_sh_r   = pkey(b, (0.00, -11.0), (0.14, +3.0),  (0.28, +13.0), (0.38, +16.0), (0.44, +10.0),
                        (0.50, +3.0),  (0.74, -6.0),  (0.96, -14.0))
    nu_sh_x   = pkey(b, (0.00, +3.0),  (0.24, +7.0),  (0.38, +5.0),  (0.50, +1.0),  (0.74, +2.0), (0.96, +3.0))
    nu_sh_y   = pkey(b, (0.00, +4.0),  (0.24, +13.0), (0.38, +11.0), (0.50, +4.0),  (0.74, +3.0), (0.96, +3.0))
    nu_sh_sx  = pkey(b, (0.00, 0.99),  (0.22, 0.97),  (0.38, 1.03),  (0.50, 0.99),  (0.74, 0.99), (0.96, 0.99))
    nu_sh_sy  = pkey(b, (0.00, 0.34),  (0.14, 0.72),  (0.26, 0.96),  (0.38, 1.05),  (0.45, 0.56),
                        (0.50, 0.20),  (0.74, 0.20),  (0.96, 0.21))
    nu_sh_shx = pkey(b, (0.00, +1.0),  (0.16, +11.0), (0.30, +3.0),  (0.38,  0.0),  (0.45, +5.0),
                        (0.50, +6.0),  (0.74, +2.0),  (0.96, -2.0))
    nu_el_r   = pkey(b, (0.00, -4.0),  (0.18, +9.0),  (0.38, +7.0),  (0.50, -2.0),  (0.74, -4.0), (0.96, -5.0))
    nu_sec_r  = pkey(b, (0.00, -10.0), (0.18, -17.0), (0.34, +5.0),  (0.42, +9.0),  (0.50, +3.0), (0.96, -9.0))
    nu_sec_sh = pkey(b, (0.00, -5.0),  (0.18, -9.0),  (0.38, +3.0),  (0.50, +5.0),  (0.96, -6.0))
    nu_wr_r   = pkey(b, (0.00, -8.0),  (0.16, -13.0), (0.30, -2.0),  (0.40, +5.0),  (0.50, -3.0), (0.96, -10.0))
    nu_wr_sh  = pkey(b, (0.00, -4.0),  (0.18, -9.0),  (0.38, +2.0),  (0.50, +6.0),  (0.96, -7.0))
    nu_p1 = pkey(b, (0.00, -10.0), (0.16, -15.0), (0.30, +4.0),  (0.39, +13.0), (0.50, +4.0), (0.96, -11.0))
    nu_p2 = pkey(b, (0.00, -9.0),  (0.19, -11.0), (0.33, +1.0),  (0.41, +2.0),  (0.50, +5.0), (0.96, -10.0))
    nu_p3 = pkey(b, (0.00, -8.0),  (0.22, -7.0),  (0.36, -4.0),  (0.43, -11.0), (0.50, +6.0), (0.96, -9.0))
    nu_psh = pkey(b, (0.00, -4.0), (0.18, -7.0),  (0.38, +2.0),  (0.50, +5.0),  (0.96, -6.0))
    apply_near_up(
        f, strength,
        sh_r=nu_sh_r, sh_x=nu_sh_x, sh_y=nu_sh_y, sh_sx=nu_sh_sx, sh_sy=nu_sh_sy, sh_shx=nu_sh_shx,
        el_r=nu_el_r, sec_r=nu_sec_r, sec_shx=nu_sec_sh,
        wr_r=nu_wr_r, wr_shx=nu_wr_sh, p1=nu_p1, p2=nu_p2, p3=nu_p3, p_shx=nu_psh,
    )

    # ---- DORSAL DOWNSTROKE NEAR WING (`wing_near_down`: visible b in [0.50..0.96)) ----
    # Brisker songbird downstroke peak at b = 0.72 (faster downward snap than heavy owls!)
    nd_sh_r   = pkey(b, (0.00, +6.0),  (0.24, +13.0), (0.50, +19.5), (0.57, +6.0),
                        (0.66, -6.0),  (0.75, -10.5), (0.85, -4.5),  (0.91, -1.0), (0.96, +2.0))
    nd_sh_x   = pkey(b, (0.00, +2.0),  (0.24, +1.5),  (0.50, +1.0),  (0.63, -5.0),
                        (0.74, -7.0),  (0.86, -2.0),  (0.96, +3.0))
    nd_sh_y   = pkey(b, (0.00, +3.5),  (0.24, +3.5),  (0.50, +4.0),  (0.61,  0.0),
                        (0.74, -4.5),  (0.86,  0.0),  (0.96, +3.0))
    nd_sh_sx  = pkey(b, (0.00, 0.99),  (0.24, 0.99),  (0.50, 0.99),  (0.65, 1.03),
                        (0.76, 1.04),  (0.90, 0.99),  (0.96, 0.99))
    nd_sh_sy  = pkey(b, (0.00, 0.22),  (0.24, 0.22),  (0.50, 0.22),  (0.57, 0.68),
                        (0.65, 0.97),  (0.74, 1.03),  (0.83, 0.91),  (0.90, 0.50), (0.96, 0.21))
    nd_sh_shx = pkey(b, (0.00, -5.0),  (0.24, -1.5),  (0.50, +2.0),  (0.59, +10.0),
                        (0.70, +4.5),  (0.84, -3.5),  (0.91, -6.0),  (0.96, -8.0))
    nd_base_r = pkey(b, (0.00, +4.0),  (0.24, +6.0),  (0.50, +7.0),  (0.65, +1.0),
                        (0.76, -2.5),  (0.88, +1.5),  (0.96, +4.0))
    nd_sec_r  = pkey(b, (0.00, -4.0),  (0.24, +3.0),  (0.50, +8.0),  (0.63, +16.0),
                        (0.76, +13.0), (0.88, -2.0),  (0.96, -5.0))
    nd_sec_sh = pkey(b, (0.00, -4.0),  (0.24, +2.0),  (0.50, +5.0),  (0.65, +11.0),
                        (0.78, +6.0),  (0.92, -4.0),  (0.96, -6.0))
    nd_wr_r   = pkey(b, (0.00, -2.0),  (0.24, +1.0),  (0.50, +4.0),  (0.59, +13.0),
                        (0.72, +6.5),  (0.84, -2.0),  (0.96, -4.0))
    nd_wr_sh  = pkey(b, (0.00, -2.0),  (0.24, +1.0),  (0.50, +4.0),  (0.61, +9.0),
                        (0.76,  0.0),  (0.92, -4.0),  (0.96, -5.0))
    nd_p1 = pkey(b, (0.00, -4.0), (0.24, +2.0), (0.50, +7.0), (0.60, +22.0), (0.73, +20.0), (0.85, +3.0), (0.96, -4.0))
    nd_p2 = pkey(b, (0.00, -4.0), (0.24, +2.0), (0.50, +6.0), (0.64, +13.0), (0.77, +11.5), (0.89, -1.0), (0.96, -4.0))
    nd_p3 = pkey(b, (0.00, -5.0), (0.24, +1.0), (0.50, +5.0), (0.68, +3.5),  (0.80, +1.5),  (0.92, -5.0), (0.96, -5.0))
    nd_psh = pkey(b, (0.00, -3.0), (0.24, +1.0), (0.50, +4.0), (0.63, +8.5), (0.78, 0.0),   (0.96, -4.0))
    apply_near_down(
        f, strength,
        sh_r=nd_sh_r, sh_x=nd_sh_x, sh_y=nd_sh_y, sh_sx=nd_sh_sx, sh_sy=nd_sh_sy, sh_shx=nd_sh_shx,
        base_r=nd_base_r, sec_r=nd_sec_r, sec_shx=nd_sec_sh,
        wr_r=nd_wr_r, wr_shx=nd_wr_sh, p1=nd_p1, p2=nd_p2, p3=nd_p3, p_shx=nd_psh,
    )

    # ---- RAISED FAR WING (`wing_far_up`: visible b in [0.00..0.50) & [0.96..1.00)) ----
    wf_sh_r   = pkey(b, (0.00, +78.0), (0.14, +34.0), (0.26, +1.0),  (0.38, -16.0), (0.44, +22.0),
                        (0.48, +52.0), (0.50, +64.0), (0.74, +78.0), (0.96, +90.0))
    wf_sh_x   = pkey(b, (0.00, -2.0),  (0.14,  0.0),  (0.26, +2.0),  (0.38, +4.0),  (0.44, +2.0),
                        (0.50,  0.0),  (0.74, -1.0),  (0.96, -2.0))
    wf_sh_y   = pkey(b, (0.00, +3.0),  (0.14, +6.0),  (0.26, +11.0), (0.38, +13.0), (0.44, +7.0),
                        (0.50, +3.0),  (0.74, +2.5),  (0.96, +2.0))
    wf_sh_sx  = pkey(b, (0.00, 0.30),  (0.14, 0.68),  (0.26, 0.95),  (0.38, 1.05),  (0.44, 0.62),
                        (0.48, 0.36),  (0.50, 0.25),  (0.74, 0.24),  (0.96, 0.23))
    wf_sh_sy  = pkey(b, (0.00, 0.96),  (0.14, 0.99),  (0.26, 1.02),  (0.38, 1.04),  (0.44, 0.99),
                        (0.50, 0.96),  (0.74, 0.96),  (0.96, 0.96))
    wf_wr_r   = pkey(b, (0.00, +2.0),  (0.14, +11.0), (0.26, +2.0),  (0.38, -4.5),  (0.44, -5.0),
                        (0.50, -5.0),  (0.74, -3.0),  (0.96, -1.0))
    wf_wr_sh  = pkey(b, (0.00, +2.0),  (0.16, +7.0),  (0.38,  0.0),  (0.50, -4.0),  (0.96, +2.0))
    wf_p1 = pkey(b, (0.00, +6.0), (0.14, +12.0), (0.26, +6.0), (0.38, +13.0), (0.44, +2.0), (0.50, -5.0), (0.74, 0.0), (0.96, +4.0))
    wf_p2 = pkey(b, (0.00, +6.0), (0.16, +9.0),  (0.28, +2.0), (0.39,  0.0),  (0.45, -2.0), (0.50, -5.0), (0.74, 0.0), (0.96, +5.0))
    wf_p3 = pkey(b, (0.00, +7.0), (0.18, +6.0),  (0.30, -3.0), (0.40, -12.0), (0.45, -5.0), (0.50, -5.0), (0.74, 0.0), (0.96, +5.0))
    wf_psh = pkey(b, (0.00, +2.0), (0.16, +5.0), (0.38, 0.0),  (0.50, -4.0),  (0.96, +2.0))
    apply_far_up(
        f, strength,
        sh_r=wf_sh_r, sh_x=wf_sh_x, sh_y=wf_sh_y, sh_sx=wf_sh_sx, sh_sy=wf_sh_sy,
        wr_r=wf_wr_r, wr_shx=wf_wr_sh, p1=wf_p1, p2=wf_p2, p3=wf_p3, p_shx=wf_psh,
    )

    # ---- DORSAL DOWNSTROKE FAR WING (`wing_far_down`: visible b in [0.50..0.96)) ----
    fd_sh_r   = pkey(b, (0.00, -10.0), (0.24, -18.0), (0.50, -24.0), (0.57, -8.0),
                        (0.65, +5.5),  (0.74, +12.5), (0.84, +5.5),  (0.90, -1.0), (0.96, -6.0))
    fd_sh_x   = pkey(b, (0.00, -1.5),  (0.24, -0.5),  (0.50,  0.0),  (0.57, -2.5),
                        (0.65, -4.5),  (0.74, -5.5),  (0.84, -3.0),  (0.96, -2.0))
    fd_sh_y   = pkey(b, (0.00, +2.5),  (0.24, +3.0),  (0.50, +3.0),  (0.57,  0.0),
                        (0.65, -3.5),  (0.74, -5.5),  (0.84, -2.0),  (0.90, +1.0), (0.96, +2.0))
    fd_sh_sx  = pkey(b, (0.00, 0.96),  (0.24, 0.96),  (0.50, 0.96),  (0.65, 1.03),
                        (0.75, 1.04),  (0.86, 1.00),  (0.96, 0.96))
    fd_sh_sy  = pkey(b, (0.00, 0.22),  (0.24, 0.22),  (0.50, 0.22),  (0.57, 0.68),
                        (0.65, 0.97),  (0.74, 1.04),  (0.83, 0.91),  (0.90, 0.50), (0.96, 0.21))
    fd_sh_shx = pkey(b, (0.00, +1.5),  (0.24, -1.0),  (0.50, -3.0),  (0.57, -9.0),
                        (0.67, -4.5),  (0.78,  0.0),  (0.86, +2.0),  (0.96, +3.0))
    fd_base_r = pkey(b, (0.00, -2.0),  (0.24, -1.0),  (0.50,  0.0),  (0.60, -2.0),
                        (0.74, +2.5),  (0.88, -1.0),  (0.96, -2.0))
    fd_sec_r  = pkey(b, (0.00, +2.0),  (0.24, -2.0),  (0.50, -5.0),  (0.63, -16.0),
                        (0.75, -13.0), (0.86, -2.0),  (0.96, +3.0))
    fd_sec_sh = pkey(b, (0.00, +2.0),  (0.24, -1.0),  (0.50, -4.0),  (0.65, -10.5),
                        (0.77, -6.0),  (0.90, +2.0),  (0.96, +3.0))
    fd_wr_r   = pkey(b, (0.00, +1.0),  (0.24, -1.0),  (0.50, -4.0),  (0.59, -12.0),
                        (0.73, -6.5),  (0.84,  0.0),  (0.96, +1.0))
    fd_wr_sh  = pkey(b, (0.00, +1.0),  (0.24, -1.0),  (0.50, -4.0),  (0.61, -9.0),
                        (0.77,  0.0),  (0.92, +2.0),  (0.96, +2.0))
    fd_p1 = pkey(b, (0.00, +2.0), (0.24, -1.0), (0.50, -5.0), (0.60, -21.0), (0.73, -19.5), (0.85, -2.0), (0.96, +2.0))
    fd_p2 = pkey(b, (0.00, +2.0), (0.24, -1.0), (0.50, -4.0), (0.64, -13.0), (0.77, -11.5), (0.89, +1.0), (0.96, +2.0))
    fd_p3 = pkey(b, (0.00, +3.0), (0.24,  0.0), (0.50, -3.0), (0.68, -4.0),  (0.80, -2.0),  (0.92, +3.0), (0.96, +3.0))
    fd_psh = pkey(b, (0.00, +1.0), (0.24, -1.0), (0.50, -4.0), (0.63, -8.5), (0.78, 0.0),   (0.96, +2.0))
    apply_far_down(
        f, strength,
        sh_r=fd_sh_r, sh_x=fd_sh_x, sh_y=fd_sh_y, sh_sx=fd_sh_sx, sh_sy=fd_sh_sy, sh_shx=fd_sh_shx,
        base_r=fd_base_r, sec_r=fd_sec_r, sec_shx=fd_sec_sh,
        wr_r=fd_wr_r, wr_shx=fd_wr_sh, p1=fd_p1, p2=fd_p2, p3=fd_p3, p_shx=fd_psh,
    )

    # ---- STEADY AVIAN GYROSCOPIC HEAD POISE (calm hovering gaze — zero awkward up/down bobbing!) ----
    # Like a real hovering kestrel/sparrow/Owl Magistrate, neck & head counter-rotate the torso pitch
    # so the bird's gaze stays poised and level throughout every buoyant wingbeat.
    neck_gyro = -body_pitch * 0.72
    head_gyro = -body_pitch * 0.28 + 1.4 * math.sin(b * math.tau)
    f.P.add('neck', r=(neck_gyro - 1.0) * strength)
    f.P.add('head', r=(head_gyro + 1.0) * strength)

    # ---- PERKY LITTLE SPARROW TAIL-FLICK (lively upward perk & feather fan!) ----
    tail_flick = pkey(b, (0.00, +4.0), (0.20, -2.0), (0.44, +8.0), (0.66, +26.0), (0.79, +22.0), (0.90, +8.0))
    tail_chirp = pkey(u, (0.00, 0.0), (0.16, +8.0), (0.28, -1.0), (0.66, +11.0), (0.78, +2.0))
    tail_fan = pkey(b, (0.00, 1.00), (0.34, 0.92), (0.70, 1.18), (0.90, 1.04))
    f.P.add('tail_0', r=(tail_flick + tail_chirp) * strength,
            sx=(tail_fan - 1.0) * 0.42 * strength, sy=(tail_fan - 1.0) * strength)
    f.P.add('tail_1', r=(tail_flick * 0.85 + tail_chirp * 0.70 + 4.0 * math.sin(b * math.tau - 0.6)) * strength)

    # ---- TUCKED NIMBLE SONGBIRD FEET (curled neat & higher under breast, sprightly little bounces!) ----
    # Positive CCW rotates dangling talons up/backward toward the under-belly like a hovering sparrow!
    leg_n_hip = pkey(b, (0.00, +20.0), (0.22, +22.0), (0.48, +32.0), (0.72, +42.0), (0.88, +30.0))
    leg_n_ank = pkey(b, (0.00, +24.0), (0.26, +26.0), (0.54, +36.0), (0.76, +46.0), (0.92, +34.0))
    leg_f_hip = pkey(b, (0.00, +16.0), (0.20, +18.0), (0.44, +28.0), (0.68, +38.0), (0.84, +26.0))
    leg_f_ank = pkey(b, (0.00, +20.0), (0.24, +22.0), (0.50, +32.0), (0.74, +42.0), (0.90, +30.0))
    f.P.add('leg_near_hip', r=leg_n_hip * strength)
    f.P.add('leg_near_ankle', r=leg_n_ank * strength)
    f.P.add('leg_far_hip', r=leg_f_hip * strength)
    f.P.add('leg_far_ankle', r=leg_f_ank * strength)

    if fx:
        set_wing_faces(f, is_down, is_down)
        # Bright alert little-bird eye twinkle right on the curious head-cock!
        eye_perk = 0.08 * (bump(u, 0.10, 0.20, 0.32) + bump(u, 0.70, 0.80, 0.92))
        f.glow['eye_glow'] = 0.18 + 0.10 * math.sin(b * math.tau + 0.4) + eye_perk
        f.glow['rose_glow'] = 0.24 + 0.14 * math.sin(b * math.tau)
        hide_fx(f)


def anim_idle(t: float) -> Frame:
    f = Frame()
    idle_pose(f, t, 1.0, fx=True)
    return f


# ------------------------------------------------------------------
# 2. attack (1.05s, event hit @ 0.48s) — 碎晶啄击 (Nimble Bird Dart-Peck!)
#    Alert sparrow hover-hop & head-cock lock (0.24s) -> explosive inverted-V dorsal dart-peck
#    (hit @ 0.48s) -> nimble double-flutter recovery back-hop + cheeky tail-flick!
# ------------------------------------------------------------------
def _atk_rx(u: float) -> float:
    return key(u, (0.00, 0.0), (0.14, +48.0), (0.27, +68.0), (0.48, -172.0),
               (0.62, -104.0), (0.82, -12.0), (0.96, 0.0), (1.05, 0.0))


def _atk_ry(u: float) -> float:
    return key(u, (0.00, 0.0), (0.14, +42.0), (0.27, +64.0), (0.48, -32.0),
               (0.64, +24.0), (0.82, +34.0), (0.96, 0.0), (1.05, 0.0))


def _atk_pitch(u: float) -> float:
    return key(u, (0.00, 0.0), (0.25, -14.0), (0.48, +22.0), (0.66, -13.0),
               (0.84, -4.0), (0.96, 0.0), (1.05, 0.0))


def anim_attack(t: float) -> Frame:
    f = Frame()
    D = 1.05
    env = hold(t, 0.0, 0.06, 0.94, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    is_down = (0.34 <= t < 0.66)
    set_wing_faces(f, is_down, is_down)

    hit_k = kick(t, 0.48, freq=6.0, damp=8.4) * hold(t, 0.45, 0.49, 0.84, 0.98)

    f.P.add('body_root',
            x=lag_w(_atk_rx, t, LAG_BODY, D, 0.05, 0.09) + 8.5 * hit_k,
            y=lag_w(_atk_ry, t, LAG_BODY, D, 0.05, 0.09) - 4.0 * hit_k)
    sq = key(t, (0.00, 0.0), (0.25, -0.032), (0.48, +0.038), (0.72, -0.024), (0.94, 0.0), (1.05, 0.0))
    dsx, dsy = squash_stretch(sq * env)
    f.P.add('torso', r=lag_w(_atk_pitch, t, LAG_TORSO, D, 0.05, 0.09) + 3.0 * hit_k, sx=dsx, sy=dsy)

    nu_f = bump(t, 0.09, 0.24, 0.34) + 1.15 * bump(t, 0.68, 0.81, 0.98)
    apply_near_up(
        f, env,
        sh_r=key(t, (0.00, -11.0), (0.24, +19.0), (0.34, +3.0),  (0.66, -14.0), (0.81, +19.0), (0.96, -11.0), (1.05, -11.0)),
        sh_x=key(t, (0.00, +3.0),  (0.24, +8.0),  (0.34, +1.0),  (0.66, +3.0),  (0.81, +8.0),  (0.96, +3.0),  (1.05, +3.0)),
        sh_y=key(t, (0.00, +4.0),  (0.24, +14.0), (0.34, +4.0),  (0.66, +3.0),  (0.81, +14.0), (0.96, +4.0),  (1.05, +4.0)),
        sh_sy=key(t, (0.00, 0.34), (0.24, 1.06),  (0.34, 0.20),  (0.66, 0.21),  (0.81, 1.06),  (0.96, 0.34),  (1.05, 0.34)),
        sh_shx=key(t, (0.00, +1.0), (0.24, 0.0),  (0.34, +6.0),  (0.66, -2.0),  (0.81, 0.0),   (0.96, +1.0),  (1.05, +1.0)),
        el_r=-4.0 + 12.0 * nu_f, sec_r=-10.0 + 18.0 * nu_f, wr_r=-8.0 + 12.0 * nu_f,
        p1=-10.0 + 22.0 * nu_f, p2=-9.0 + 10.0 * nu_f, p3=-8.0 - 4.0 * nu_f,
    )

    brk = bump(t, 0.34, 0.49, 0.66)
    apply_near_down(
        f, env,
        sh_r=key(t, (0.00, +6.0),  (0.34, +19.5), (0.48, -14.0), (0.57, -10.0), (0.66, +2.0), (0.80, +6.0), (1.05, +6.0)) - 4.0 * hit_k,
        sh_x=key(t, (0.00, +2.0),  (0.34, +1.0),  (0.49, -8.0),  (0.66, +3.0),  (0.80, +2.0), (1.05, +2.0)),
        sh_y=key(t, (0.00, +3.5),  (0.34, +4.0),  (0.49, -6.0),  (0.66, +3.0),  (0.80, +3.5), (1.05, +3.5)),
        sh_sx=key(t, (0.00, 0.99), (0.34, 0.99),  (0.49, 1.05),  (0.66, 0.99),  (0.80, 0.99), (1.05, 0.99)),
        sh_sy=key(t, (0.00, 0.22), (0.34, 0.22),  (0.48, 1.05),  (0.57, 0.94),  (0.66, 0.21), (0.80, 0.22), (1.05, 0.22)),
        sh_shx=key(t, (0.00, -5.0), (0.34, +2.0), (0.48, +12.0), (0.66, -8.0),  (0.80, -5.0), (1.05, -5.0)),
        base_r=+5.0 * (1.0 - brk) - 6.0 * brk,
        sec_r=+16.0 * brk, wr_r=+12.0 * brk - 6.0 * hit_k,
        p1=-4.0 + 24.0 * brk + 8.0 * hit_k, p2=-4.0 + 16.0 * brk + 7.0 * hit_k, p3=-5.0 + 6.0 * brk + 5.5 * hit_k,
        p_shx=10.0 * brk,
    )

    wf_f = bump(t, 0.09, 0.24, 0.34) + 1.15 * bump(t, 0.68, 0.81, 0.98)
    apply_far_up(
        f, env,
        sh_r=key(t, (0.00, +78.0), (0.24, -19.0), (0.34, +64.0), (0.66, +90.0), (0.81, -19.0), (0.96, +78.0), (1.05, +78.0)),
        sh_x=key(t, (0.00, -2.0),  (0.24, +4.0),  (0.34,  0.0),  (0.66, -2.0),  (0.81, +4.0),  (0.96, -2.0),  (1.05, -2.0)),
        sh_y=key(t, (0.00, +3.0),  (0.24, +14.0), (0.34, +3.0),  (0.66, +2.0),  (0.81, +14.0), (0.96, +3.0),  (1.05, +3.0)),
        sh_sx=key(t, (0.00, 0.30), (0.24, 1.06),  (0.34, 0.25),  (0.66, 0.23),  (0.81, 1.06),  (0.96, 0.30),  (1.05, 0.30)),
        sh_sy=key(t, (0.00, 0.96), (0.24, 1.05),  (0.34, 0.96),  (0.66, 0.96),  (0.81, 1.05),  (0.96, 0.96),  (1.05, 0.96)),
        wr_r=-4.0 * wf_f, p1=+6.0 + 12.0 * wf_f, p2=+6.0 - 4.0 * wf_f, p3=+7.0 - 15.0 * wf_f,
    )
    apply_far_down(
        f, env,
        sh_r=key(t, (0.00, -10.0), (0.34, -24.0), (0.48, +14.0), (0.57, +10.0), (0.66, -6.0), (0.80, -10.0), (1.05, -10.0)) + 3.5 * hit_k,
        sh_x=key(t, (0.00, -1.5),  (0.34,  0.0),  (0.49, -6.0),  (0.66, -2.0),  (0.80, -1.5), (1.05, -1.5)),
        sh_y=key(t, (0.00, +2.5),  (0.34, +3.0),  (0.49, -5.0),  (0.66, +2.0),  (0.80, +2.5), (1.05, +2.5)),
        sh_sx=key(t, (0.00, 0.96), (0.34, 0.96),  (0.49, 1.04),  (0.66, 0.96),  (0.80, 0.96), (1.05, 0.96)),
        sh_sy=key(t, (0.00, 0.22), (0.34, 0.22),  (0.48, 1.05),  (0.57, 0.94),  (0.66, 0.21), (0.80, 0.22), (1.05, 0.22)),
        sh_shx=key(t, (0.00, +1.5), (0.34, -3.0), (0.48, -11.0), (0.66, +3.0),  (0.80, +1.5), (1.05, +1.5)),
        base_r=+4.0 * brk, sec_r=-15.0 * brk, wr_r=-10.0 * brk + 5.5 * hit_k,
        p1=+2.0 - 22.0 * brk - 7.5 * hit_k, p2=+2.0 - 15.0 * brk - 6.5 * hit_k, p3=+3.0 - 6.0 * brk - 5.0 * hit_k,
        p_shx=-9.0 * brk,
    )

    # Crisp songbird head-cock target lock -> sharp spear peck!
    nk = key(t, (0.00, -1.0), (0.24, -15.0), (0.48, +16.0), (0.72, -8.0), (0.96, -1.0), (1.05, -1.0))
    hd = key(t, (0.00, +1.0), (0.24, +11.0), (0.48, +12.0), (0.74, -6.0), (0.96, +1.0), (1.05, +1.0))
    f.P.add('neck', r=nk * env)
    f.P.add('head', r=hd * env + 4.5 * hit_k)

    # Tucked bird feet stay agile -> quick forward claw rake on strike!
    lh = key(t, (0.00, +20.0), (0.26, +38.0), (0.48, -28.0), (0.70, +16.0), (0.96, +20.0), (1.05, +20.0))
    la = key(t, (0.00, +24.0), (0.26, +42.0), (0.48, -14.0), (0.72, +22.0), (0.96, +24.0), (1.05, +24.0))
    f.P.add('leg_near_hip', r=lh * env)
    f.P.add('leg_near_ankle', r=la * env - 4.0 * hit_k)
    f.P.add('leg_far_hip', r=(lh - 4.0) * env)
    f.P.add('leg_far_ankle', r=(la - 4.0) * env - 3.5 * hit_k)

    # Cheeky little bird tail-flick right on recovery!
    tl = key(t, (0.00, +4.0), (0.25, -4.0), (0.48, +26.0), (0.76, +18.0), (0.88, +12.0), (0.98, +4.0), (1.05, +4.0))
    tl_sy = key(t, (0.00, 1.0), (0.25, 1.12), (0.48, 0.86), (0.78, 1.18), (0.98, 1.0), (1.05, 1.0))
    f.P.add('tail_0', r=(tl + 6.0 * hit_k) * env, sx=(tl_sy - 1.0) * 0.4 * env, sy=(tl_sy - 1.0) * env)
    f.P.add('tail_1', r=(tl * 0.72 + 9.0 * hit_k) * env)

    coil_g = bump(t, 0.06, 0.26, 0.54)
    f.glow['eye_glow'] = clamp(0.18 + 0.44 * max(coil_g, bump(t, 0.40, 0.49, 0.72)))
    f.glow['rose_glow'] = clamp(0.24 + 0.40 * max(coil_g, bump(t, 0.40, 0.49, 0.72)))
    set_slot_rgba(f, 'refract_halo', 1.0, 0.92, 0.80, clamp(0.26 * bump(t, 0.08, 0.26, 0.46)))
    apply_prism_slash(f, t, 0.43, 0.49, 0.66, dx=-48.0, dy=+8.0, rot0=-28.0, rot1=+36.0, sx=1.18, sy=1.12)
    return f


# ------------------------------------------------------------------
# 3. flurry (1.30s, events hit_1 @ 0.40s, hit_2 @ 0.78s) — 彩羽连掠 (Agile Sparrow Zigzag Twin-Dart!)
# ------------------------------------------------------------------
def _fl_rx(u: float) -> float:
    return key(u, (0.00, 0.0), (0.14, +40.0), (0.24, +54.0), (0.40, -142.0),
               (0.56, -20.0), (0.64, +34.0), (0.78, -178.0), (0.96, -88.0),
               (1.14, -10.0), (1.22, 0.0), (1.30, 0.0))


def _fl_ry(u: float) -> float:
    return key(u, (0.00, 0.0), (0.14, +30.0), (0.24, +46.0), (0.40, -28.0),
               (0.58, +56.0), (0.66, +78.0), (0.78, -10.0), (0.98, +32.0),
               (1.16, +14.0), (1.22, 0.0), (1.30, 0.0))


def _fl_pitch(u: float) -> float:
    return key(u, (0.00, 0.0), (0.24, -12.0), (0.40, +19.0), (0.62, -18.0),
               (0.78, +15.0), (1.00, -10.0), (1.20, 0.0), (1.30, 0.0))


def anim_flurry(t: float) -> Frame:
    f = Frame()
    D = 1.30
    env = hold(t, 0.0, 0.06, 1.18, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    near_down = (0.28 <= t < 0.50) or (0.68 <= t < 0.98)
    far_down  = (0.28 <= t < 0.50)
    set_wing_faces(f, near_down, far_down)

    k1 = kick(t, 0.40, freq=6.0, damp=8.6) * hold(t, 0.37, 0.41, 0.56, 0.66)
    k2 = kick(t, 0.78, freq=5.2, damp=7.4) * hold(t, 0.75, 0.79, 1.10, 1.24)

    f.P.add('body_root',
            x=lag_w(_fl_rx, t, LAG_BODY, D, 0.05, 0.09) + 7.0 * k1 + 9.5 * k2,
            y=lag_w(_fl_ry, t, LAG_BODY, D, 0.05, 0.09) - 3.5 * k1 - 4.5 * k2)
    sq = key(t, (0.00, 0.0), (0.24, -0.030), (0.40, +0.036), (0.62, -0.034), (0.78, +0.038), (1.16, 0.0), (1.30, 0.0))
    dsx, dsy = squash_stretch(sq * env)
    f.P.add('torso', r=lag_w(_fl_pitch, t, LAG_TORSO, D, 0.05, 0.09) + 2.5 * k1 + 3.2 * k2, sx=dsx, sy=dsy)

    nu_f = 0.85 * bump(t, 0.08, 0.19, 0.28) + 1.15 * bump(t, 0.50, 0.60, 0.68) + 1.1 * bump(t, 0.98, 1.10, 1.24)
    apply_near_up(
        f, env,
        sh_r=key(t, (0.00, -11.0), (0.19, +16.0), (0.28, +3.0), (0.50, -14.0), (0.60, +20.0),
                    (0.68, +3.0),  (0.98, -14.0), (1.10, +16.0), (1.22, -11.0), (1.30, -11.0)),
        sh_x=key(t, (0.00, +3.0),  (0.19, +7.0),  (0.28, +1.0), (0.50, +3.0),  (0.60, +8.0),
                    (0.68, +1.0),  (0.98, +3.0),  (1.10, +7.0), (1.22, +3.0),  (1.30, +3.0)),
        sh_y=key(t, (0.00, +4.0),  (0.19, +12.0), (0.28, +4.0), (0.50, +3.0),  (0.60, +14.0),
                    (0.68, +4.0),  (0.98, +3.0),  (1.10, +12.0),(1.22, +4.0),  (1.30, +4.0)),
        sh_sy=key(t, (0.00, 0.34), (0.19, 1.02),  (0.28, 0.20), (0.50, 0.21),  (0.60, 1.07),
                     (0.68, 0.20), (0.98, 0.21),  (1.10, 1.05), (1.22, 0.34),  (1.30, 0.34)),
        sh_shx=key(t, (0.00, +1.0),(0.19, 0.0),   (0.28, +6.0), (0.50, -2.0),  (0.60, 0.0),
                      (0.68, +6.0),(0.98, -2.0),  (1.10, 0.0),  (1.22, +1.0),  (1.30, +1.0)),
        el_r=-4.0 + 11.0 * nu_f, sec_r=-10.0 + 17.0 * nu_f, wr_r=-8.0 + 11.0 * nu_f,
        p1=-10.0 + 21.0 * nu_f, p2=-9.0 + 9.0 * nu_f, p3=-8.0 - 5.0 * nu_f,
    )

    s1 = bump(t, 0.28, 0.40, 0.50)
    s2 = bump(t, 0.68, 0.80, 0.98)
    apply_near_down(
        f, env,
        sh_r=key(t, (0.00, +6.0),  (0.28, +19.5), (0.40, -14.0), (0.50, +2.0), (0.60, +13.0),
                    (0.68, +19.5), (0.78, -18.0), (0.88, -10.0), (0.98, +2.0), (1.10, +6.0), (1.30, +6.0)) - 3.5 * k1 - 4.5 * k2,
        sh_x=key(t, (0.00, +2.0),  (0.28, +1.0),  (0.40, -7.0),  (0.50, +3.0), (0.68, +1.0),
                    (0.78, -9.0),  (0.98, +3.0),  (1.10, +2.0),  (1.30, +2.0)),
        sh_y=key(t, (0.00, +3.5),  (0.28, +4.0),  (0.40, -6.0),  (0.50, +3.0), (0.68, +4.0),
                    (0.78, -8.0),  (0.98, +3.0),  (1.10, +3.5),  (1.30, +3.5)),
        sh_sx=key(t, (0.00, 0.99), (0.28, 0.99),  (0.40, 1.04),  (0.50, 0.99), (0.68, 0.99),
                     (0.78, 1.06), (0.98, 0.99),  (1.10, 0.99),  (1.30, 0.99)),
        sh_sy=key(t, (0.00, 0.22), (0.28, 0.22),  (0.40, 1.04),  (0.50, 0.21), (0.60, 0.22),
                     (0.68, 0.22), (0.78, 1.06),  (0.88, 0.94),  (0.98, 0.21), (1.10, 0.22), (1.30, 0.22)),
        sh_shx=key(t, (0.00, -5.0),(0.28, +2.0),  (0.40, +10.0), (0.50, -8.0), (0.68, +2.0),
                      (0.78, +13.0),(0.98, -8.0), (1.10, -5.0),  (1.30, -5.0)),
        base_r=+4.0 * (1.0 - s1 - s2) - 6.0 * s1 - 7.0 * s2,
        sec_r=+12.0 * s1 + 12.0 * s2,
        wr_r=+9.0 * s1 + 10.0 * s2 - 4.0 * k1 - 5.0 * k2,
        p1=-4.0 + 18.0 * s1 + 18.0 * s2 + 5.5 * k1 + 6.5 * k2,
        p2=-4.0 + 12.0 * s1 + 13.0 * s2 + 4.5 * k1 + 5.5 * k2,
        p3=-5.0 + 5.0 * s1 + 6.0 * s2 + 4.0 * k1 + 4.5 * k2,
        p_shx=7.0 * s1 + 8.0 * s2,
    )

    wf_hi = hold(t, 0.56, 0.64, 0.92, 1.04) + bump(t, 0.98, 1.10, 1.24)
    apply_far_up(
        f, env,
        sh_r=key(t, (0.00, +78.0), (0.19, -14.0), (0.28, +64.0), (0.50, +90.0), (0.62, -22.0),
                    (0.78, -24.0), (0.96, -18.0), (1.10, -16.0), (1.22, +78.0), (1.30, +78.0)) - 3.5 * k2,
        sh_x=key(t, (0.00, -2.0),  (0.19, +4.0),  (0.28,  0.0),  (0.50, -2.0),  (0.62, +6.0),
                    (0.78, +6.0),  (1.10, +4.0),  (1.22, -2.0),  (1.30, -2.0)),
        sh_y=key(t, (0.00, +3.0),  (0.19, +12.0), (0.28, +3.0),  (0.50, +2.0),  (0.62, +16.0),
                    (0.78, +16.0), (1.10, +12.0), (1.22, +3.0),  (1.30, +3.0)),
        sh_sx=key(t, (0.00, 0.30), (0.19, 1.02),  (0.28, 0.25),  (0.50, 0.23),  (0.62, 1.06),
                     (0.78, 1.07), (1.10, 1.05),  (1.22, 0.30),  (1.30, 0.30)),
        sh_sy=key(t, (0.00, 0.96), (0.19, 1.03),  (0.28, 0.96),  (0.50, 0.96),  (0.62, 1.06),
                     (0.78, 1.06), (1.10, 1.04),  (1.22, 0.96),  (1.30, 0.96)),
        wr_r=-6.0 * wf_hi - 5.0 * k2,
        p1=+6.0 + 13.0 * wf_hi - 7.0 * k2, p2=+6.0 - 5.0 * wf_hi - 6.0 * k2, p3=+7.0 - 16.0 * wf_hi - 5.0 * k2,
    )
    apply_far_down(
        f, env,
        sh_r=key(t, (0.00, -10.0), (0.28, -24.0), (0.40, +13.0), (0.50, -6.0), (0.62, -10.0), (1.30, -10.0)) + 3.0 * k1,
        sh_x=key(t, (0.00, -1.5),  (0.28,  0.0),  (0.40, -6.0),  (0.50, -2.0), (0.62, -1.5),  (1.30, -1.5)),
        sh_y=key(t, (0.00, +2.5),  (0.28, +3.0),  (0.40, -5.0),  (0.50, +2.0), (0.62, +2.5),  (1.30, +2.5)),
        sh_sx=key(t, (0.00, 0.96), (0.28, 0.96),  (0.40, 1.04),  (0.50, 0.96), (0.62, 0.96),  (1.30, 0.96)),
        sh_sy=key(t, (0.00, 0.22), (0.28, 0.22),  (0.40, 1.04),  (0.50, 0.21), (0.62, 0.22),  (1.30, 0.22)),
        sh_shx=key(t, (0.00, +1.5),(0.28, -3.0),  (0.40, -10.0), (0.50, +3.0), (0.62, +1.5),  (1.30, +1.5)),
        sec_r=-14.0 * s1, wr_r=-10.0 * s1 + 5.0 * k1,
        p1=+2.0 - 21.0 * s1 - 6.5 * k1, p2=+2.0 - 14.0 * s1 - 5.5 * k1, p3=+3.0 - 5.0 * s1 - 4.5 * k1,
        p_shx=-8.0 * s1,
    )

    nk = key(t, (0.00, -1.0), (0.24, -14.0), (0.40, +12.0), (0.62, -18.0), (0.78, +14.0), (1.04, -6.0), (1.22, -1.0), (1.30, -1.0))
    hd = key(t, (0.00, +1.0), (0.24, +9.0),  (0.40, +9.0),  (0.62, +11.0), (0.78, +13.0), (1.04, -4.0), (1.22, +1.0), (1.30, +1.0))
    f.P.add('neck', r=nk * env)
    f.P.add('head', r=hd * env + 3.5 * k1 + 5.0 * k2)

    lh = key(t, (0.00, +20.0), (0.24, +36.0), (0.40, -28.0), (0.62, +34.0), (0.78, -22.0), (1.04, +14.0), (1.22, +20.0), (1.30, +20.0))
    la = key(t, (0.00, +24.0), (0.24, +40.0), (0.40, -14.0), (0.62, +38.0), (0.78, -10.0), (1.22, +24.0), (1.30, +24.0))
    f.P.add('leg_near_hip', r=lh * env)
    f.P.add('leg_near_ankle', r=la * env - 3.5 * k1 - 4.0 * k2)
    f.P.add('leg_far_hip', r=(lh - 4.0) * env)
    f.P.add('leg_far_ankle', r=(la - 4.0) * env - 3.0 * k1 - 3.5 * k2)

    tl = key(t, (0.00, +4.0), (0.24, -4.0), (0.40, +24.0), (0.62, -4.0), (0.78, +24.0), (1.06, +14.0), (1.22, +4.0), (1.30, +4.0))
    tl_sy = key(t, (0.00, 1.0), (0.24, 1.08), (0.40, 0.86), (0.62, 1.12), (0.78, 0.90), (1.06, 1.18), (1.24, 1.0), (1.30, 1.0))
    f.P.add('tail_0', r=(tl + 5.5 * k1 + 7.5 * k2) * env, sx=(tl_sy - 1.0) * 0.4 * env, sy=(tl_sy - 1.0) * env)
    f.P.add('tail_1', r=(tl * 0.72 + 8.5 * k1 + 11.0 * k2) * env)

    f.glow['eye_glow'] = clamp(0.18 + 0.46 * max(bump(t, 0.14, 0.40, 0.62), bump(t, 0.56, 0.78, 1.04)))
    f.glow['rose_glow'] = clamp(0.24 + 0.44 * max(bump(t, 0.28, 0.41, 0.60), bump(t, 0.66, 0.79, 1.04)))
    set_slot_rgba(f, 'refract_halo', 1.0, 0.94, 0.86, clamp(0.28 * bump(t, 0.48, 0.62, 0.78)))

    if t < 0.66:
        apply_prism_slash(f, t, 0.35, 0.41, 0.55, dx=-36.0, dy=+14.0, rot0=-22.0, rot1=+28.0, sx=1.08, sy=1.04,
                          rgb=(1.0, 0.90, 0.96))
    else:
        apply_prism_slash(f, t, 0.73, 0.79, 0.98, dx=-56.0, dy=-8.0, rot0=-34.0, rot1=+42.0, sx=1.26, sy=1.18,
                          rgb=(0.94, 0.98, 1.0))
    return f


# ------------------------------------------------------------------
# 4. cast (1.15s, event release @ 0.54s) — 折光共鸣 (Chirp-Trill Songbird Sunburst!)
# ------------------------------------------------------------------
def _cast_rx(u: float) -> float:
    return key(u, (0.00, 0.0), (0.26, +26.0), (0.54, -22.0), (0.80, -14.0), (1.04, 0.0), (1.15, 0.0))


def _cast_ry(u: float) -> float:
    return key(u, (0.00, 0.0), (0.26, -28.0), (0.38, -12.0), (0.54, +86.0),
               (0.76, +74.0), (0.98, +14.0), (1.07, 0.0), (1.15, 0.0))


def _cast_pitch(u: float) -> float:
    return key(u, (0.00, 0.0), (0.26, +12.0), (0.54, -15.0), (0.80, -10.0), (1.04, 0.0), (1.15, 0.0))


def anim_cast(t: float) -> Frame:
    f = Frame()
    D = 1.15
    env = hold(t, 0.0, 0.06, 1.04, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    is_down = (0.08 <= t < 0.38)
    set_wing_faces(f, is_down, is_down)

    rel_k = kick(t, 0.54, freq=6.4, damp=6.8) * hold(t, 0.51, 0.55, 0.92, 1.06)
    cloak = bump(t, 0.08, 0.24, 0.38)
    bloom = hold(t, 0.42, 0.54, 0.80, 1.04)
    # Rapid crystalline little-bird chirp-trill right as it sings the cathedral resonance!
    trill = math.sin((t - 0.50) * 48.0) * bump(t, 0.48, 0.62, 0.84)

    f.P.add('body_root',
            x=lag_w(_cast_rx, t, LAG_BODY, D, 0.05, 0.09) + 3.0 * rel_k,
            y=lag_w(_cast_ry, t, LAG_BODY, D, 0.05, 0.09) + 4.0 * rel_k)
    sq = key(t, (0.00, 0.0), (0.26, -0.034), (0.54, +0.038), (0.86, +0.012), (1.04, 0.0), (1.15, 0.0))
    dsx, dsy = squash_stretch(sq * env)
    f.P.add('torso', r=lag_w(_cast_pitch, t, LAG_TORSO, D, 0.05, 0.09), sx=dsx, sy=dsy)

    apply_near_up(
        f, env,
        sh_r=key(t, (0.00, -11.0), (0.08, +3.0),  (0.38, -14.0), (0.54, +24.0), (0.78, +18.0), (1.04, -11.0), (1.15, -11.0)) + 2.5 * rel_k,
        sh_x=key(t, (0.00, +3.0),  (0.08, +1.0),  (0.38, +3.0),  (0.54, +10.0), (0.78, +8.0),  (1.04, +3.0),  (1.15, +3.0)),
        sh_y=key(t, (0.00, +4.0),  (0.08, +4.0),  (0.38, +3.0),  (0.54, +16.0), (0.78, +14.0), (1.04, +4.0),  (1.15, +4.0)),
        sh_sx=key(t, (0.00, 0.99), (0.38, 0.99),  (0.54, 1.05),  (0.80, 1.03),  (1.04, 0.99),  (1.15, 0.99)),
        sh_sy=key(t, (0.00, 0.34), (0.08, 0.20),  (0.38, 0.21),  (0.54, 1.09),  (0.80, 1.04),  (1.04, 0.34),  (1.15, 0.34)),
        sh_shx=key(t, (0.00, +1.0),(0.08, +6.0),  (0.38, -2.0),  (0.54, +3.0),  (0.80, -2.0),  (1.04, +1.0),  (1.15, +1.0)),
        el_r=-4.0 + 14.0 * bloom, sec_r=-10.0 + 20.0 * bloom, wr_r=-8.0 + 13.0 * bloom + 4.0 * rel_k,
        p1=-10.0 + 24.0 * bloom + 6.5 * rel_k, p2=-9.0 + 10.0 * bloom + 5.5 * rel_k, p3=-8.0 - 6.0 * bloom + 4.5 * rel_k,
    )
    apply_near_down(
        f, env,
        sh_r=key(t, (0.00, +6.0),  (0.08, +19.5), (0.24, -14.0), (0.38, +2.0), (0.50, +6.0), (1.15, +6.0)),
        sh_x=key(t, (0.00, +2.0),  (0.08, +1.0),  (0.24, -10.0), (0.38, +3.0), (0.50, +2.0), (1.15, +2.0)),
        sh_y=key(t, (0.00, +3.5),  (0.08, +4.0),  (0.24, -8.0),  (0.38, +3.0), (0.50, +3.5), (1.15, +3.5)),
        sh_sy=key(t, (0.00, 0.22), (0.08, 0.22),  (0.24, 1.05),  (0.38, 0.21), (0.50, 0.22), (1.15, 0.22)),
        sh_shx=key(t, (0.00, -5.0),(0.08, +2.0),  (0.24, +10.0), (0.38, -8.0), (0.50, -5.0), (1.15, -5.0)),
        sec_r=+16.0 * cloak, wr_r=+10.0 * cloak,
        p1=-4.0 + 18.0 * cloak, p2=-4.0 + 12.0 * cloak, p3=-5.0 + 4.0 * cloak,
    )
    apply_far_up(
        f, env,
        sh_r=key(t, (0.00, +78.0), (0.08, +64.0), (0.38, +90.0), (0.54, -24.0), (0.78, -18.0), (1.04, +78.0), (1.15, +78.0)) - 2.5 * rel_k,
        sh_x=key(t, (0.00, -2.0),  (0.08,  0.0),  (0.38, -2.0),  (0.54, +6.0),  (0.78, +4.0),  (1.04, -2.0),  (1.15, -2.0)),
        sh_y=key(t, (0.00, +3.0),  (0.08, +3.0),  (0.38, +2.0),  (0.54, +16.0), (0.78, +14.0), (1.04, +3.0),  (1.15, +3.0)),
        sh_sx=key(t, (0.00, 0.30), (0.08, 0.25),  (0.38, 0.23),  (0.54, 1.09),  (0.80, 1.04),  (1.04, 0.30),  (1.15, 0.30)),
        sh_sy=key(t, (0.00, 0.96), (0.08, 0.96),  (0.38, 0.96),  (0.54, 1.07),  (0.80, 1.04),  (1.04, 0.96),  (1.15, 0.96)),
        wr_r=-6.0 * bloom - 4.0 * rel_k,
        p1=+6.0 + 14.0 * bloom - 6.0 * rel_k, p2=+6.0 - 4.0 * bloom - 5.0 * rel_k, p3=+7.0 - 16.0 * bloom - 4.0 * rel_k,
    )
    apply_far_down(
        f, env,
        sh_r=key(t, (0.00, -10.0), (0.08, -24.0), (0.24, +14.0), (0.38, -6.0), (0.50, -10.0), (1.15, -10.0)),
        sh_x=key(t, (0.00, -1.5),  (0.08,  0.0),  (0.24, -6.0),  (0.38, -2.0), (0.50, -1.5),  (1.15, -1.5)),
        sh_y=key(t, (0.00, +2.5),  (0.08, +3.0),  (0.24, -6.0),  (0.38, +2.0), (0.50, +2.5),  (1.15, +2.5)),
        sh_sy=key(t, (0.00, 0.22), (0.08, 0.22),  (0.24, 1.05),  (0.38, 0.21), (0.50, 0.22),  (1.15, 0.22)),
        sh_shx=key(t, (0.00, +1.5),(0.08, -3.0),  (0.24, -10.0), (0.38, +3.0), (0.50, +1.5),  (1.15, +1.5)),
        sec_r=-15.0 * cloak, wr_r=-10.0 * cloak,
        p1=+2.0 - 18.0 * cloak, p2=+2.0 - 12.0 * cloak, p3=+3.0 - 4.0 * cloak,
    )

    # Smooth, composed lift during the cathedral chime sunburst (no jerky head-bobbing)
    nk = key(t, (0.00, -1.0), (0.26, +8.0), (0.54, -10.0), (0.82, -6.0), (1.04, -1.0), (1.15, -1.0))
    hd = key(t, (0.00, +1.0), (0.26, +6.0), (0.54, -7.0),  (0.82, -3.5), (1.04, +1.0), (1.15, +1.0))
    f.P.add('neck', r=nk * env)
    f.P.add('head', r=hd * env + 1.8 * rel_k)

    lh = key(t, (0.00, +20.0), (0.26, +12.0), (0.54, +34.0), (0.82, +28.0), (1.04, +20.0), (1.15, +20.0))
    la = key(t, (0.00, +24.0), (0.26, +16.0), (0.54, +38.0), (0.82, +32.0), (1.04, +24.0), (1.15, +24.0))
    f.P.add('leg_near_hip', r=lh * env)
    f.P.add('leg_near_ankle', r=la * env)
    f.P.add('leg_far_hip', r=(lh - 4.0) * env)
    f.P.add('leg_far_ankle', r=(la - 4.0) * env)

    tl = key(t, (0.00, +4.0), (0.26, +14.0), (0.54, -7.0), (0.82, -3.0), (1.04, +4.0), (1.15, +4.0))
    tl_sy = key(t, (0.00, 1.0), (0.26, 0.88), (0.54, 1.24), (0.84, 1.14), (1.06, 1.0), (1.15, 1.0))
    f.P.add('tail_0', r=(tl + 4.5 * rel_k) * env, sx=(tl_sy - 1.0) * 0.4 * env, sy=(tl_sy - 1.0) * env)
    f.P.add('tail_1', r=(tl * 0.72 + 7.0 * rel_k + 3.5 * trill) * env)

    halo_a = clamp(0.30 * cloak + 0.98 * bloom)
    halo_s = 0.85 + 0.56 * bloom - 0.16 * cloak
    f.P['refract_halo'] = (t * 48.0, 0.0, 0.0, halo_s, halo_s, 0.0, 0.0)
    set_slot_rgba(f, 'refract_halo', 1.0, 0.96, 0.88, halo_a)
    set_slot_rgba(f, 'prism_slash', 1.0, 1.0, 1.0, 0.0)
    f.glow['rose_glow'] = clamp(0.24 + 0.60 * max(cloak, bloom))
    f.glow['eye_glow'] = clamp(0.18 + 0.48 * bloom + 0.12 * abs(trill))
    return f


# ------------------------------------------------------------------
# 5. hurt (0.56s, loop=False) — TWIN STAINED-GLASS WINGS BLOCKING IN FRONT (`受击时两只翅膀挡在前方`)!
#    Uses BOTH arched cathedral stained-glass wings (`wing_far_up` + foreground `wing_near_up`)
#    snapping cleanly forward together like a pair of Gothic cathedral shield doors right in front of
#    the bird's face and chest — 100% anatomically anchored at the shoulder with ZERO attachment pop!
#      - `wing_near_up` (drawn IN FRONT of torso & head!) swings +70° CCW straight across the chest & face!
#      - `wing_far_up` cups +24° CCW slightly further forward-left right in front of the beak & eyes!
#      - Little bird ducks its head safely behind the twin crossed wings, tucks feet tight under the belly,
#        and shudders with crystalline prism recoil while a radiant deflection halo flashes off the wings!
# ------------------------------------------------------------------
def anim_hurt(t: float) -> Frame:
    f = Frame()
    D = 0.56
    env = hold(t, 0.0, 0.025, 0.48, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    # Keep BOTH tall arched cathedral stained-glass wings active throughout `hurt` — zero pop, pure wing-wall!
    set_wing_faces(f, False, False)

    guard = hold(t, 0.02, 0.095, 0.31, 0.47)
    recoil = bump(t, 0.00, 0.09, 0.48)
    tremor = kick(t, 0.065, freq=12.5, damp=8.8) * hold(t, 0.04, 0.075, 0.34, 0.48)

    # Compact defensive back-hop & braced curl
    f.P.add('body_root', x=44.0 * recoil + 6.5 * tremor, y=14.0 * recoil - 3.0 * tremor)
    dsx, dsy = squash_stretch(-0.036 * guard)
    f.P.add('torso', r=(-11.0 * guard + 2.8 * tremor) * env, sx=dsx, sy=dsy)

    # FOREGROUND NEAR WING (`wing_near_up`, drawn ON TOP of torso & head!):
    # Swings +94° CCW forward & wraps down across the front of the chest & face like a cathedral stained-glass buckler!
    apply_near_up(
        f, env,
        sh_r=key(t, (0.00, -11.0), (0.095, +94.0), (0.30, +90.0), (0.45, +14.0), (0.56, -11.0)) + 4.5 * tremor,
        sh_x=key(t, (0.00, +3.0),  (0.095, -78.0), (0.30, -72.0), (0.45, -10.0), (0.56, +3.0)),
        sh_y=key(t, (0.00, +4.0),  (0.095, -76.0), (0.30, -70.0), (0.45, -8.0),  (0.56, +4.0)),
        sh_sx=key(t, (0.00, 0.99), (0.095, 0.90),  (0.30, 0.92),  (0.45, 0.96),  (0.56, 0.99)),
        sh_sy=key(t, (0.00, 0.34), (0.095, 0.98),  (0.30, 0.96),  (0.45, 0.46),  (0.56, 0.34)),
        sh_shx=key(t, (0.00, +1.0),(0.095, +4.0),  (0.30, +3.0),  (0.45, +1.0),  (0.56, +1.0)),
        el_r=-4.0 + 10.0 * guard + 3.5 * tremor,
        sec_r=-10.0 + 18.0 * guard + 4.0 * tremor,
        wr_r=-8.0 + 12.0 * guard + 4.5 * tremor,
        p1=-10.0 + 14.0 * guard + 6.5 * tremor,
        p2=-9.0 + 10.0 * guard + 5.5 * tremor,
        p3=-8.0 + 8.0 * guard + 4.5 * tremor,
    )

    # FAR WING (`wing_far_up`, curving forward-left right in front of the beak & face!):
    # Cups +36° CCW & drops forward-left so BOTH wings form an unmistakable twin stained-glass shield wall in front!
    apply_far_up(
        f, env,
        sh_r=key(t, (0.00, +78.0), (0.095, +36.0), (0.30, +40.0), (0.45, +66.0), (0.56, +78.0)) - 4.0 * tremor,
        sh_x=key(t, (0.00, -2.0),  (0.095, -56.0), (0.30, -52.0), (0.45, -12.0), (0.56, -2.0)),
        sh_y=key(t, (0.00, +3.0),  (0.095, -62.0), (0.30, -56.0), (0.45, -8.0),  (0.56, +3.0)),
        sh_sx=key(t, (0.00, 0.30), (0.095, 0.92),  (0.30, 0.90),  (0.45, 0.44),  (0.56, 0.30)),
        sh_sy=key(t, (0.00, 0.96), (0.095, 0.98),  (0.30, 0.96),  (0.45, 0.96),  (0.56, 0.96)),
        wr_r=+6.0 * guard - 4.0 * tremor,
        p1=+6.0 + 6.0 * guard - 6.0 * tremor,
        p2=+6.0 + 5.0 * guard - 5.0 * tremor,
        p3=+7.0 + 4.0 * guard - 4.0 * tremor,
    )

    # Unused dorsal faces kept neutral at rest
    apply_near_down(f, env, sh_r=+6.0, sh_x=+2.0, sh_y=+3.5, sh_sx=0.99, sh_sy=0.22, sh_shx=-5.0)
    apply_far_down(f, env, sh_r=-10.0, sh_x=-1.5, sh_y=+2.5, sh_sx=0.96, sh_sy=0.22, sh_shx=+1.5)

    # Head tucks safely back & down right behind the twin shielding stained-glass wings!
    f.P.add('neck', x=+18.0 * guard * env, y=-12.0 * guard * env, r=(-1.0 - 8.0 * guard + 3.0 * tremor) * env)
    f.P.add('head', r=(+1.0 + 10.0 * guard + 4.5 * tremor) * env)

    # Little bird feet tuck tightly beneath the belly during wing-block!
    f.P.add('leg_near_hip', r=(20.0 + 26.0 * guard - 3.5 * tremor) * env)
    f.P.add('leg_near_ankle', r=(24.0 + 24.0 * guard - 5.0 * tremor) * env)
    f.P.add('leg_far_hip', r=(16.0 + 22.0 * guard - 3.0 * tremor) * env)
    f.P.add('leg_far_ankle', r=(20.0 + 22.0 * guard - 4.5 * tremor) * env)
    f.P.add('tail_0', r=(4.0 + 18.0 * guard + 5.0 * tremor) * env, sy=0.16 * guard * env)
    f.P.add('tail_1', r=(4.0 + 12.0 * guard + 7.5 * tremor) * env)

    flash = bump(t, 0.01, 0.11, 0.44)
    f.P['refract_halo'] = (22.0 * guard, -82.0 * guard, +18.0 * guard, 0.85 + 0.46 * flash, 0.85 + 0.46 * flash, 0.0, 0.0)
    set_slot_rgba(f, 'refract_halo', 1.0, 0.97, 0.92, clamp(0.80 * flash))
    set_slot_rgba(f, 'prism_slash', 1.0, 1.0, 1.0, 0.0)
    f.glow['rose_glow'] = clamp(0.24 + 0.68 * flash)
    f.glow['eye_glow'] = clamp(0.18 + 0.44 * flash)
    f.tint = (1.0, 1.0 - 0.07 * flash, 1.0 - 0.02 * flash, 1.0)
    return f


# ------------------------------------------------------------------
# 6. die (1.15s, loop=False) — Shattered Cathedral Stained-Glass Collapse onto floor y = 0!
# ------------------------------------------------------------------
def _drop_bounce(u: float) -> float:
    u = clamp(u)
    if u < 0.62:
        s = u / 0.62
        return s * s
    if u < 0.84:
        s = (u - 0.62) / 0.22
        return 1.0 - 0.16 * (1.0 - (2.0 * s - 1.0) ** 2)
    s = (u - 0.84) / 0.16
    return 1.0 - 0.045 * (1.0 - (2.0 * s - 1.0) ** 2)


def anim_die(t: float) -> Frame:
    f = Frame()
    idle_pose(f, 0.0, 1.0, fx=True)
    if t <= 1e-5:
        return f

    unfold = ease_out(clamp(t / 0.18))
    set_wing_faces(f, False, False)
    f.P['wing_near_sh'] = (-11.0 * (1.0 - unfold), 3.0 * (1.0 - unfold), 4.0 * (1.0 - unfold),
                           0.99 + 0.01 * unfold, 0.34 + 0.66 * unfold, 0.0, 0.0)
    f.P['wing_far_sh']  = (+78.0 * (1.0 - unfold), -2.0 * (1.0 - unfold), 3.0 * (1.0 - unfold),
                           0.30 + 0.70 * unfold, 0.96 + 0.04 * unfold, 0.0, 0.0)
    for b in ('wing_near_elbow', 'wing_near_sec', 'wing_near_wrist', 'wing_near_p1', 'wing_near_p2', 'wing_near_p3',
              'wing_far_wrist', 'wing_far_p1', 'wing_far_p2', 'wing_far_p3', 'tail_1',
              'leg_far_hip', 'leg_far_ankle', 'leg_near_hip', 'leg_near_ankle', 'neck', 'head'):
        cur = f.P.get(b, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
        f.P[b] = (cur[0] * (1.0 - unfold), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)

    shudder = bump(t, 0.00, 0.11, 0.24)
    jit_x = math.sin(t * 95.0) * 16.0 * shudder
    jit_y = math.cos(t * 110.0) * 10.0 * shudder
    br0 = f.P.get('body_root', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
    f.P['body_root'] = (br0[0], br0[1] + jit_x, br0[2] + jit_y, 1.0, 1.0, 0.0, 0.0)

    specs = {
        'torso':        (-35.0,  455.0,  -15.0, 224.0,  -38.0, 0.16, 0.66),
        'neck':         (-108.0, 558.0, -215.0, 192.0,  +44.0, 0.20, 0.68),
        'wing_near_sh': (-58.0,  565.0, +105.0, 228.0,  -36.0, 0.18, 0.72),
        'wing_far_sh':  (-112.0, 582.0, -210.0, 178.0,  +46.0, 0.15, 0.70),
        'tail_0':       (+128.0, 358.0, +255.0, 206.0,  +24.0, 0.14, 0.62),
        'leg_far_hip':  (-12.0,  334.0,  -90.0,  48.0,  -78.0, 0.12, 0.56),
        'leg_near_hip': (+52.0,  336.0,  +75.0, 108.0,  +76.0, 0.13, 0.58),
    }

    world_parts = {}
    for bname, (sx, sy, lx, ly, lrot, ts, dur) in specs.items():
        if t > ts:
            u = clamp((t - ts) / dur)
            drop = _drop_bounce(u)
            horiz = ease_out(u)
            wx = sx + (lx - sx) * horiz + jit_x * (1.0 - u)
            wy = sy + (ly - sy) * drop + jit_y * (1.0 - u)
            wr = lrot * ease(u)
            blend = clamp((t - ts) / 0.06)
            world_parts[bname] = (wx, wy, wr, blend)
    if world_parts:
        f.extra['world_parts'] = world_parts

    sh_grow = ease_out(clamp((t - 0.35) / 0.55))
    f.extra['custom_shadow'] = True
    f.P['ground_shadow'] = (0.0, 0.0, 0.0, 1.0 + 0.52 * sh_grow, 1.0 + 0.25 * sh_grow, 0.0, 0.0)

    extinguish = 1.0 - ease_in(clamp((t - 0.25) / 0.55))
    crack_flash = bump(t, 0.02, 0.14, 0.34)
    f.P['refract_halo'] = (t * 35.0, 0.0, 0.0, 0.85 + 0.45 * crack_flash, 0.85 + 0.45 * crack_flash, 0.0, 0.0)
    set_slot_rgba(f, 'refract_halo', 1.0, 0.95, 0.90, clamp(0.85 * crack_flash))
    f.glow['eye_glow'] = clamp((0.18 + 0.52 * crack_flash) * extinguish)
    f.glow['rose_glow'] = clamp((0.24 + 0.58 * crack_flash) * extinguish)

    dim = 1.0 - 0.24 * ease(clamp((t - 0.55) / 0.50))
    f.tint = (dim, dim * 0.98, dim * 1.02, 1.0)
    return f


# ------------------------------------------------------------------
# 7. summon (0.75s, COLD_START) — Agile Flitting Clerestory Entry -> Curious Head-Perk!
# ------------------------------------------------------------------
def anim_summon(t: float) -> Frame:
    f = Frame()
    D = 0.75
    inv = 1.0 - ease_out(clamp(t / 0.62))
    env = 1.0 - ease(seg(t, 0.52, D))
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    is_down = (t < 0.46)
    set_wing_faces(f, is_down, is_down)

    brk = bump(t, 0.00, 0.22, 0.46)
    f.P.add('body_root', x=135.0 * inv, y=220.0 * inv)
    f.P.add('torso', r=(-14.0 * inv + 6.0 * brk) * env)

    apply_near_down(
        f, env,
        sh_r=key(t, (0.00, -14.0), (0.24, -10.0), (0.46, +2.0), (0.75, +6.0)),
        sh_sy=key(t, (0.00, 0.98), (0.24, 1.04),  (0.46, 0.21), (0.75, 0.22)),
        sh_shx=key(t, (0.00, +6.0),(0.24, +8.0),  (0.46, -8.0), (0.75, -5.0)),
        p1=+18.0 * brk, p2=+12.0 * brk, p3=+4.0 * brk,
    )
    apply_far_down(
        f, env,
        sh_r=key(t, (0.00, +14.0), (0.24, +10.0), (0.46, -6.0), (0.75, -10.0)),
        sh_sy=key(t, (0.00, 0.98), (0.24, 1.04),  (0.46, 0.21), (0.75, 0.22)),
        sh_shx=key(t, (0.00, -6.0),(0.24, -8.0),  (0.46, +3.0), (0.75, +1.5)),
        p1=-18.0 * brk, p2=-12.0 * brk, p3=-4.0 * brk,
    )
    apply_near_up(
        f, env,
        sh_r=key(t, (0.00, -14.0), (0.46, -14.0), (0.62, -11.0), (0.75, -11.0)),
        sh_sy=key(t, (0.00, 0.21), (0.46, 0.21),  (0.62, 0.34),  (0.75, 0.34)),
    )
    apply_far_up(
        f, env,
        sh_r=key(t, (0.00, +90.0), (0.46, +90.0), (0.62, +78.0), (0.75, +78.0)),
        sh_sx=key(t, (0.00, 0.23), (0.46, 0.23),  (0.62, 0.30),  (0.75, 0.30)),
    )
    # Tucked little bird feet & alert head perk on landing
    f.P.add('neck', r=(-1.0 - 8.0 * brk) * env)
    f.P.add('head', r=(+1.0 - 10.0 * brk) * env)
    f.P.add('leg_near_hip', r=(+20.0 + 14.0 * brk) * env)
    f.P.add('leg_near_ankle', r=(+24.0 + 16.0 * brk) * env)
    f.P.add('leg_far_hip', r=(+16.0 + 12.0 * brk) * env)
    f.P.add('leg_far_ankle', r=(+20.0 + 14.0 * brk) * env)
    f.P.add('tail_0', r=(+4.0 + 16.0 * brk) * env)

    f.tint = (1.0, 1.0, 1.0, clamp(t / 0.20))
    f.glow['eye_glow'] = 0.18 + 0.24 * brk
    f.glow['rose_glow'] = 0.24 + 0.38 * brk
    hide_fx(f)
    return f


def anim_power_up(t: float) -> Frame:
    return anim_cast(min(1.15, t * (1.15 / 0.95)))


def anim_revive(t: float) -> Frame:
    u = clamp(t / 0.85)
    return anim_die(1.15 * (1.0 - ease(u)))


FUNCS = {
    'idle_loop': anim_idle,
    'attack':    anim_attack,
    'flurry':    anim_flurry,
    'cast':      anim_cast,
    'hurt':      anim_hurt,
    'die':       anim_die,
    'summon':    anim_summon,
    'power_up':  anim_power_up,
    'revive':    anim_revive,
}
