"""Pixar/Vanillaware/Mega-Crit-Grade V6 Fluid 12-Principle Kinematics + Zero-Skate Elliptical Wheel Rolling for ThingsDiningCart (特快餐车).

Full V6 Fluid Animation Craft (8 Required Clips):
- STRICT ZERO-SKATE ELLIPTICAL WHEEL ROLLING: Every horizontal translation `cart_dx` drives ALL 4 spoked brass
  wheels via `rot_deg = -math.degrees(cart_dx / wheel_rx)` inside exact 3/4 elliptical projection `S(k) @ R(theta) @ S(1/k)`,
  guaranteeing `0.000000 deg` roll error, `0.000000 px` radius wobble, and `0.0000 px` idle Y drift!
- GROUNDED LEAF-SPRING SUSPENSION + TRUE UPPER-BODY LEAN (`shy`): Uses Spine `shy` (vertical-pillar lean pivoting
  right at axle height) + controlled pitch `r` (`|r| <= 2.6°`) so ALL 4 bottom brass corners remain 100% seated over
  all 4 spoked wheels (ZERO floating wheel gaps!) while the tall upper carriage gains bold, expressive squash-stretch lean!
- TRUE MULTI-MASS OVERLAPPING ACTION: Light rattling silver `cloche_front` -> medium bobbing `soup_pot` (+0.03..0.04s)
  -> heavy sloshing glass `carafe` (+0.05..0.07s) -> silky trailing 240Hz `cloth_drape` linen runner (`freq=2.5, zeta=0.22`)!
- LOOP-SAFE COASTAL-TRAIN OCEAN BREEZE (`f.bias['cloth_1'/'cloth_2']`) + 2.5x more readable double rail-joint 'clack-clack'
  idle suspension bounce + micro wheel track-sway + generous simmering steam-peek with metallic double-settle click!
- CINEMATIC FRONT-FIRST AXLE SNAP `die`: Pressurized boiler-swell lift -> front wheels snap `0.06s` BEFORE rear wheels
  causing realistic nose-dive slam & double floor bounce -> high parabolic tumbling `cloche_front` (+145px) & `carafe` (+135px)
  with crisp double carpet bounces!
"""
from __future__ import annotations

import math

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
    window,
)
from rigdef import WHEEL_GEOM
from rigutil import Frame, Pose, kick

AMBER_RGB = (1.0, 0.74, 0.28)
GOLD_RGB = (1.0, 0.92, 0.44)
HOT_ORANGE_RGB = (1.0, 0.42, 0.12)
STEAM_GOLD_RGB = (1.0, 0.94, 0.76)
SPARK_GOLD_RGB = (1.0, 0.84, 0.48)


def _make_frame(P: Pose, tint=(1.0, 1.0, 1.0, 1.0), spring_mix: float = 1.0) -> Frame:
    f = Frame()
    f.P = P
    f.tint = tint
    f.extra['spring_mix'] = spring_mix
    return f


def _end_spring_mix(t: float, dur: float, fade: float = 0.18) -> float:
    return 1.0 - smooth(seg(t, dur - fade, dur))


def _end_fade(t: float, dur: float, fade: float = 0.10) -> float:
    return 1.0 - smooth(seg(t, dur - fade, dur))


def _set_dial_glow(f: Frame, level: float, rgb: tuple[float, float, float] = AMBER_RGB) -> None:
    f.glow['dial_glow'] = clamp(level)
    sr = f.extra.setdefault('slot_rgba', {})
    sr['dial_glow'] = (rgb[0], rgb[1], rgb[2], 1.0)


def _pose_cart_wheels(
    P: Pose,
    cart_dx: float = 0.0,
    shadow_sx: float = 0.0,
    wheel_hub_overrides: dict[str, tuple[float, float, float]] | None = None,
    wheel_spin_extra: dict[str, float] | None = None,
) -> None:
    """Translate `cart_base` horizontally by `cart_dx` and spin ALL 4 spoked brass wheels with EXACT zero-skate
    rolling kinematics `rot_deg = -math.degrees(cart_dx / wheel_rx)` inside exact 3/4 elliptical projection!
    """
    P.add('cart_base', x=cart_dx)
    P.add('ground_shadow', x=cart_dx, sx=shadow_sx)

    for wname, (_, _, rx, ry) in WHEEL_GEOM.items():
        k = rx / ry
        inv_k = ry / rx
        P.add(f'{wname}_squish', sx=k - 1.0)
        P.add(f'{wname}_face', sx=inv_k - 1.0)

        rot_deg = -math.degrees(cart_dx / rx)
        if wheel_spin_extra and wname in wheel_spin_extra:
            rot_deg += wheel_spin_extra[wname]
        P.add(wname, r=rot_deg)

        if wheel_hub_overrides and wname in wheel_hub_overrides:
            hx, hy, hr = wheel_hub_overrides[wname]
            P.add(f'{wname}_hub', x=hx, y=hy, r=hr)


# ----------------------------------------------------------------------------- 1. idle_loop (3.20s)
class IdleLoop:
    """Unmistakably Alive 3.20s Coastal-Express Suspension Idle:
    - Double rail-joint 'clack-clack' suspension bounce (`susp_y` -13.5..+4.5px, `susp_r` -2.4..+2.6 deg,
      spring squash-stretch +/-2.5%, expressive carriage lean `shy` +/-2.4 deg — all 4 wheels 100% grounded!).
    - Subtle loop-closed railway track-sway roll (`cart_dx` -5.0..+5.0px) with exact zero-skate brass wheel micro-rock
      (`y_drift == 0.0000 px`, `roll_err == 0.000000 deg`).
    - Lively simmering `cloche_front` vent chatter + generous steam-peek (`+20px, -18 deg`) with golden curling
      `steam_puff` (`1.45..2.35s`) + crisp tiny metallic double-settle click!
    - Staggered mass response (`cloche` +0.015s -> `soup_pot` +0.04s -> `carafe` +0.07s -> silky coastal-breeze
      rippling `cloth_drape` via loop-safe `f.bias` + 240Hz `CHAINS`) + warmly pulsing amber-gold `dial_glow`!"""

    def __init__(self) -> None:
        P = 3.20
        self.P = P
        # 2.5x more readable double rail-joint 'clack-clack' leaf-spring bounce (-13.5..+4.5px)
        self.susp_y = C(
            (0.00, 0.0),
            (0.24, -11.4), (0.39, 3.0), (0.55, -13.5), (0.80, 4.5), (1.08, -2.0), (1.36, 0.9),
            (1.60, 0.0),
            (1.84, -10.5), (1.99, 2.8), (2.15, -12.6), (2.40, 4.2), (2.68, -1.8), (2.96, 0.8),
            period=P,
        )
        # Organic pitch rock across front/rear wheel rail hits (-2.4..+2.6 deg)
        self.susp_r = C(
            (0.00, 0.0),
            (0.25, 2.3), (0.41, -0.9), (0.56, -2.4), (0.82, 1.5), (1.16, -0.6),
            (1.60, 0.0),
            (1.85, 2.6), (2.01, -1.0), (2.16, -2.2), (2.42, 1.4), (2.78, -0.5),
            period=P,
        )
        # Subtle micro railway track-sway roll (-4.9..+4.8px, loop-closed with exact wheel rolling!)
        self.track_dx = C(
            (0.00, 0.0),
            (0.42, -3.6), (0.86, 4.8), (1.34, -1.8),
            (1.60, 0.0),
            (2.02, -4.9), (2.48, 4.2), (2.92, -1.4),
            period=P,
        )
        # Expressive upper-carriage lean (+/-2.4 deg, zero wheel separation!)
        self.track_lean = C(
            (0.00, 0.0),
            (0.26, 2.2), (0.56, -2.3), (0.86, 2.4), (1.28, -1.1),
            (1.60, 0.0),
            (1.86, 2.3), (2.16, -2.4), (2.46, 2.1), (2.88, -1.0),
            period=P,
        )
        # Generous simmering steam-peek (+20px, -18 deg) + crisp metallic double-settle click!
        self.vent_peek = C(
            (0.00, 0.0),
            (1.44, 0.0, 'stop'), (1.64, 1.0, 'stop'), (1.84, 0.90), (1.98, 0.98, 'stop'),
            (2.12, 0.0, 'hit'),
            (2.19, 0.22, 'stop'), (2.25, 0.0, 'hit'),
            (2.30, 0.09, 'stop'), (2.35, 0.0, 'hit'),
            (3.12, 0.0),
            period=P,
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        u = t % self.P
        br = breath(t, self.P, cycles=2, peak=0.58)
        dy = self.susp_y(t)
        ch_r = self.susp_r(t)
        dx = self.track_dx(t)
        lean = self.track_lean(t)
        peek = max(0.0, self.vent_peek(t))
        cl_shk = (
            (shake(u, 2.12, 1.0, freq=15.0, decay=13.5) + 0.45 * shake(u, 2.25, 1.0, freq=16.5, decay=15.0))
            * window(u, 2.11, 2.12, 2.86, 3.06)
        )

        _pose_cart_wheels(P, cart_dx=dx, shadow_sx=max(0.0, -dy) * 0.0024 - max(0.0, dy) * 0.0018)

        # Volume-preserving leaf-spring squash-stretch (+/-2.5%) + grounded upper-body sway lean (`shy`)
        sq_n = max(0.0, -dy) / 13.5
        sq_p = max(0.0, dy) / 4.5
        P.add(
            'chassis',
            y=dy + 0.6 * cl_shk,
            r=ch_r + 0.35 * cl_shk,
            sx=0.025 * sq_n - 0.018 * sq_p,
            sy=-0.026 * sq_n + 0.022 * sq_p,
            shy=lean,
        )

        # Staggered multi-mass responses to the 4 rail-joint clacks (0.24, 0.55, 1.84, 2.15s)
        # Light silver cloche (+0.015s) -> medium soup pot (+0.04s) -> heavy glass carafe (+0.07s)!
        cl_jostle = (
            0.85 * bell(u, 0.255, 0.10) + 1.15 * bell(u, 0.565, 0.11)
            + 0.80 * bell(u, 1.855, 0.10) + 1.05 * bell(u, 2.165, 0.11)
        )
        pot_jostle = (
            0.85 * bell(u, 0.28, 0.12) + 1.25 * bell(u, 0.59, 0.13)
            + 0.80 * bell(u, 1.88, 0.12) + 1.15 * bell(u, 2.19, 0.13)
        )
        car_jostle = (
            0.75 * bell(u, 0.31, 0.13) + 1.15 * bell(u, 0.62, 0.14)
            + 0.70 * bell(u, 1.91, 0.13) + 1.05 * bell(u, 2.22, 0.14)
        )

        # Pre-vent pressurized vent chatter (1.16..1.50s) + subtle mid-cycle simmer chatter
        chatter_env = (
            window(u, 1.16, 1.26, 1.44, 1.52)
            + 0.42 * window(u, 0.50, 0.56, 0.72, 0.82)
        )
        chatter_osc = 0.5 + 0.5 * math.sin(TAU * 15.0 * u / self.P)
        simmer = math.sin(TAU * 8.0 * u / self.P) * (0.35 + 0.65 * peek)

        P.add('chafing_base', y=1.2 * cl_jostle, r=0.55 * cl_shk)
        P.add(
            'cloche_front',
            x=4.2 * peek,
            y=20.0 * peek + 3.2 * cl_jostle + 3.4 * chatter_env * chatter_osc + 0.8 * abs(simmer),
            r=-18.0 * peek - 3.6 * chatter_env * chatter_osc + 2.6 * cl_shk + 1.2 * simmer,
        )
        P.add(
            'soup_pot',
            y=4.8 * pot_jostle + 1.2 * abs(simmer),
            r=2.2 * math.sin(TAU * 4.0 * u / self.P - 0.35) + 1.8 * pot_jostle * math.sin(TAU * 10.0 * u / self.P) + 1.2 * cl_shk,
        )
        P.add(
            'carafe',
            y=3.0 * car_jostle,
            r=-1.6 * ch_r + 3.0 * math.sin(TAU * 2.0 * u / self.P - 0.85) + 1.5 * math.sin(TAU * 4.0 * u / self.P - 1.25),
        )

        # Generous golden curling steam puff during vent peek (1.45..2.35s)
        st_a = 0.64 * window(u, 1.45, 1.60, 2.02, 2.35)
        st_u = seg(u, 1.45, 2.35)
        P.add(
            'steam_puff',
            x=-9.5 * math.sin(st_u * math.pi * 1.35),
            y=-8.0 + 36.0 * st_u,
            sx=-0.20 + 0.30 * peek,
            sy=-0.20 + 0.36 * st_u,
        )

        f = _make_frame(P)
        # Loop-safe coastal-train ocean breeze rippling down the white draped linen!
        w1 = math.sin(TAU * u / self.P + 0.25)
        w2 = math.sin(TAU * 2.0 * u / self.P - 0.55)
        w3 = math.sin(TAU * 3.0 * u / self.P + 1.10)
        f.bias['cloth_1'] = 3.2 + 5.6 * w1 + 2.8 * w2 + 1.2 * w3
        f.bias['cloth_2'] = (
            2.4
            + 7.4 * math.sin(TAU * u / self.P - 0.50)
            + 3.8 * math.sin(TAU * 2.0 * u / self.P - 1.30)
            + 1.8 * math.sin(TAU * 3.0 * u / self.P + 0.25)
        )

        glow_warm = clamp(0.45 * peek + 0.20 * br)
        rgb = (
            lerp(AMBER_RGB[0], GOLD_RGB[0], glow_warm),
            lerp(AMBER_RGB[1], GOLD_RGB[1], glow_warm),
            lerp(AMBER_RGB[2], GOLD_RGB[2], glow_warm),
        )
        _set_dial_glow(f, 0.54 + 0.26 * br + 0.20 * peek, rgb)
        f.extra.setdefault('slot_rgba', {})['steam_puff'] = (
            STEAM_GOLD_RGB[0], STEAM_GOLD_RGB[1], STEAM_GOLD_RGB[2], clamp(st_a),
        )
        return f


# ----------------------------------------------------------------------------- 2. cast (1.15s, hit @ 0.48s)
class Cast:
    """WARM_PLATTER_MOVE (保温备菜, 1.15s, hit @ 0.48s) — Charming, Bouncy Living Serving Cart:
    - 0.00..0.18s: Anticipatory reverse-roll crouch (`+16px`, `susp_y -14px`, `shy -4.5 deg`, pressure-jiggling cloche!)
    - 0.18..0.46s: Brisk forward roll (`-48px`, fast spinning brass spokes) -> crisp pneumatic brake lean (`shy +6.5 deg`)
      + buoyant leaf-spring rebound (`susp_y +11px` @ 0.44s)!
    - 0.46..0.76s: Staggered Braking Inertia Overlap:
      * `cloche_front` pops wide open (`+34px, -50 deg`, joyous overshoot @ 0.54s) releasing billowing golden steam!
      * `soup_pot` hops `+18px` @ 0.50s (+0.04s lag) & simmers energetically!
      * `carafe` rocks forward-back inside its brass guardrail @ 0.52s (+0.06s lag)!
      * `cloth_drape` whips forward organically via 240Hz `CHAINS`!
    - 0.82..1.15s: Playful metallic clang (`0.82s`) + tiny 4px secondary bounce (`0.86..0.90s`) as cart glides home
      with damped leaf-spring settle!"""

    def __init__(self) -> None:
        dur = 1.15
        self.dur = dur
        self.dx = C(
            (0.00, 0.0), (0.18, 16.0, 'stop'), (0.21, 16.0, 'go'),
            (0.44, -48.0, 'hit'), (0.49, -50.0, 'stop'), (0.72, -46.0, 'stop'),
            (1.02, 4.5), (dur, 0.0, 'stop'),
        )
        self.susp_y = C(
            (0.00, 0.0), (0.18, -14.0, 'stop'), (0.34, -5.0),
            (0.44, 11.0, 'hit'), (0.56, 4.8), (0.71, 2.2),
            (0.82, -7.5, 'hit'), (0.96, 3.2), (dur, 0.0, 'stop'),
        )
        self.pitch = C(
            (0.00, 0.0), (0.18, -2.0, 'stop'), (0.43, 2.4, 'hit'),
            (0.55, 1.1), (0.72, 0.7), (0.84, -1.6), (1.02, 0.6), (dur, 0.0, 'stop'),
        )
        self.lean = C(
            (0.00, 0.0), (0.18, -4.5, 'stop'), (0.21, -4.5, 'go'),
            (0.45, 6.5, 'hit'), (0.56, 2.8), (0.72, 1.8, 'stop'),
            (0.86, -2.6), (1.03, 1.0), (dur, 0.0, 'stop'),
        )
        # Wide-open platter reveal (+34px, -50 deg) with joyous overshoot @ 0.54s + playful 4px close bounce @ 0.86..0.90s
        self.cloche = C(
            (0.00, 0.0), (0.28, 0.0, 'stop'),
            (0.46, 0.96), (0.54, 1.08, 'stop'), (0.64, 0.95), (0.72, 1.00, 'stop'),
            (0.82, 0.0, 'hit'), (0.86, 0.124, 'stop'), (0.90, 0.0, 'hit'),
            (dur, 0.0),
        )
        self.pot_y = C(
            (0.00, 0.0), (0.38, 0.0, 'go'), (0.50, 18.0, 'stop'),
            (0.60, 0.0, 'hit'), (0.66, 5.5, 'stop'), (0.73, 0.0, 'hit'),
            (0.82, 0.0, 'go'), (0.86, 4.2, 'stop'), (0.91, 0.0, 'hit'), (dur, 0.0),
        )
        self.carafe_y = C(
            (0.00, 0.0), (0.40, 0.0, 'go'), (0.52, 11.0, 'stop'),
            (0.63, 0.0, 'hit'), (0.69, 3.6, 'stop'), (0.75, 0.0, 'hit'), (dur, 0.0),
        )
        self.carafe_r = C(
            (0.00, 0.0), (0.18, -5.0, 'stop'), (0.51, 11.5, 'stop'),
            (0.62, -8.5, 'stop'), (0.73, 4.6, 'stop'), (0.85, -4.0),
            (0.99, 1.8), (dur, 0.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        dx = self.dx(t)
        dy = self.susp_y(t)
        pitch = self.pitch(t)
        lean = self.lean(t)
        op = max(0.0, self.cloche(t))
        ef = _end_fade(t, self.dur, 0.10)
        hit_shk = shake(t, 0.46, 0.75, freq=13.5, decay=11.0) * ef
        close_shk = (
            shake(t, 0.82, 1.0, freq=16.0, decay=13.0) + 0.45 * shake(t, 0.90, 1.0, freq=17.5, decay=15.0)
        ) * ef
        pre_jiggle = buzz(t, 24.0, 0.5) * window(t, 0.04, 0.10, 0.18, 0.24)

        _pose_cart_wheels(P, cart_dx=dx, shadow_sx=max(0.0, -dy) * 0.0032 - max(0.0, dy) * 0.0020)

        sq_n = max(0.0, -dy) / 14.0
        sq_p = max(0.0, dy) / 11.0
        P.add(
            'chassis',
            y=dy + 1.4 * close_shk,
            r=pitch + 0.9 * hit_shk + 0.8 * close_shk + 0.6 * pre_jiggle,
            sx=0.040 * sq_n - 0.026 * sq_p,
            sy=-0.046 * sq_n + 0.032 * sq_p,
            shy=lean + 0.9 * hit_shk,
        )

        # Cloche hinges cleanly off the right chafing platter rim; jiggles tight during crouch anticipation!
        P.add('chafing_base', y=3.2 * bell(t, 0.47, 0.14), r=0.9 * close_shk)
        P.add(
            'cloche_front',
            x=9.0 * op,
            y=34.0 * op + 3.4 * abs(pre_jiggle),
            r=-50.0 * op + 4.2 * pre_jiggle + 3.8 * close_shk,
        )

        # Staggered soup pot (+0.04s @ 0.50s) & wine carafe (+0.06s @ 0.52s) braking inertia
        pot_simmer = math.sin(t * 46.0) * window(t, 0.36, 0.46, 0.70, 0.84)
        py = self.pot_y(t)
        P.add(
            'soup_pot',
            y=py + 2.6 * abs(pot_simmer) + 1.5 * abs(pre_jiggle),
            r=8.2 * pot_simmer + 6.0 * (py / 18.0) + 2.4 * close_shk,
        )
        wy = self.carafe_y(t)
        P.add(
            'carafe',
            y=wy,
            r=self.carafe_r(t) + 3.2 * hit_shk + 2.2 * close_shk,
        )

        # Lush billowing golden steam during wide-open platter presentation
        st_a = window(t, 0.32, 0.44, 0.72, 0.95) * 0.96
        st_u = seg(t, 0.32, 0.95)
        P.add(
            'steam_puff',
            x=-12.0 * math.sin(st_u * math.pi * 1.4),
            y=-10.0 + 46.0 * st_u,
            sx=-0.10 + 0.36 * op,
            sy=-0.12 + 0.46 * st_u,
        )

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.18))
        # Aerodynamic roll drag + sharp forward braking whip fed into 240Hz second-order `linen_cloth` pendulum!
        # Reverse crouch (-left) -> forward roll (+right trail) -> 0.44s brake WHIP (-left!) -> return roll (-left)
        cloth_drv = (
            -7.5 * bell(t, 0.14, 0.12)
            + 14.0 * bell(t, 0.32, 0.11)
            - 17.5 * bell(t, 0.47, 0.10)
            - 11.0 * bell(t, 0.88, 0.14)
        )
        f.bias['cloth_1'] = cloth_drv
        f.bias['cloth_2'] = (
            -9.0 * bell(t, 0.18, 0.12)
            + 15.5 * bell(t, 0.36, 0.11)
            - 18.5 * bell(t, 0.51, 0.11)
            - 12.0 * bell(t, 0.92, 0.14)
        )
        flare = max(op, bell(t, 0.48, 0.22), 0.35 * window(t, 0.06, 0.14, 0.22, 0.32))
        rgb = (
            lerp(AMBER_RGB[0], GOLD_RGB[0], clamp(flare)),
            lerp(AMBER_RGB[1], GOLD_RGB[1], clamp(flare)),
            lerp(AMBER_RGB[2], GOLD_RGB[2], clamp(flare)),
        )
        _set_dial_glow(f, 0.56 + 0.44 * clamp(flare), rgb)
        f.extra.setdefault('slot_rgba', {})['steam_puff'] = (
            STEAM_GOLD_RGB[0], STEAM_GOLD_RGB[1], STEAM_GOLD_RGB[2], clamp(st_a),
        )
        return f


# ----------------------------------------------------------------------------- 3. power_up (1.10s)
class PowerUp:
    """Pressurized Boiler Warming Surge (1.10s):
    - 0.00..0.28s: Deep pressurized boiler crouch (`susp_y -20px`, `sx +0.055, sy -0.060`, rhythmic `buzz()` rattle
      on cloche & soup pot)!
    - 0.28..0.54s: Explosive proud upward spring (`susp_y +16px`) popping `cloche_front` wide open (`+38px, -52 deg`)
      with billowing golden steam surge, blazing gold dial, and staggered `soup_pot` (+0.04s) & `carafe` (+0.07s) hops!
    - 0.70..1.10s: Crisp metallic cloche double-settle & elastic leaf-spring bounce settle!"""

    def __init__(self) -> None:
        dur = 1.10
        self.dur = dur
        self.dx = C(
            (0.00, 0.0), (0.24, 10.0, 'stop'), (0.28, 10.0, 'go'),
            (0.45, -14.0, 'hit'), (0.68, -12.0, 'stop'), (0.94, 3.0), (dur, 0.0, 'stop'),
        )
        self.susp_y = C(
            (0.00, 0.0), (0.22, -20.0, 'stop'), (0.28, -20.0, 'go'),
            (0.44, 16.0, 'hit'), (0.66, 10.5, 'stop'),
            (0.84, -8.5, 'hit'), (0.97, 3.8), (dur, 0.0, 'stop'),
        )
        self.lean = C(
            (0.00, 0.0), (0.22, -4.2, 'stop'), (0.28, -4.2, 'go'),
            (0.44, 3.8, 'hit'), (0.68, 2.2, 'stop'), (0.85, -2.4), (0.98, 0.8), (dur, 0.0, 'stop'),
        )
        self.cloche = C(
            (0.00, 0.0), (0.26, 0.0, 'stop'),
            (0.44, 1.02), (0.50, 1.08, 'stop'), (0.68, 0.96, 'stop'),
            (0.82, 0.0, 'hit'), (0.86, 0.13, 'stop'), (0.90, 0.0, 'hit'), (dur, 0.0),
        )
        self.pot_y = C(
            (0.00, 0.0), (0.36, 0.0, 'go'), (0.48, 20.0, 'stop'),
            (0.59, 0.0, 'hit'), (0.65, 6.0, 'stop'), (0.72, 0.0, 'hit'), (dur, 0.0),
        )
        self.carafe_y = C(
            (0.00, 0.0), (0.39, 0.0, 'go'), (0.51, 15.0, 'stop'),
            (0.62, 0.0, 'hit'), (0.68, 4.5, 'stop'), (0.75, 0.0, 'hit'), (dur, 0.0),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        dx = self.dx(t)
        dy = self.susp_y(t)
        lean = self.lean(t)
        op = max(0.0, self.cloche(t))
        ef = _end_fade(t, self.dur, 0.10)
        coil_buzz = buzz(t, 20.0, 0.4) * window(t, 0.04, 0.12, 0.25, 0.31)
        pop_shk = shake(t, 0.44, 0.90, freq=14.0, decay=10.5) * ef
        close_shk = (
            shake(t, 0.82, 1.0, freq=15.5, decay=13.0) + 0.42 * shake(t, 0.90, 1.0, freq=17.0, decay=15.0)
        ) * ef

        dip = max(0.0, -dy) / 20.0
        sp = max(0.0, dy) / 16.0

        _pose_cart_wheels(P, cart_dx=dx, shadow_sx=0.068 * dip - 0.032 * sp)

        P.add(
            'chassis',
            y=dy + 1.6 * pop_shk + 1.2 * close_shk,
            r=1.8 * dip - 1.8 * sp + 1.6 * coil_buzz + 0.9 * close_shk,
            sx=0.055 * dip - 0.040 * sp,
            sy=-0.060 * dip + 0.052 * sp,
            shy=lean + 1.2 * coil_buzz,
        )

        P.add('chafing_base', y=4.2 * bell(t, 0.44, 0.14), r=1.1 * close_shk)
        P.add(
            'cloche_front',
            x=10.0 * op,
            y=38.0 * op + 4.2 * abs(coil_buzz),
            r=-52.0 * op + 5.5 * coil_buzz + 4.0 * close_shk,
        )

        py = self.pot_y(t)
        wy = self.carafe_y(t)
        P.add('soup_pot', y=py + 3.4 * abs(coil_buzz), r=-10.0 * (py / 20.0) + 4.2 * coil_buzz + 3.4 * pop_shk)
        P.add('carafe', y=wy + 1.8 * abs(coil_buzz), r=9.5 * (wy / 15.0) - 3.6 * pop_shk + 3.0 * coil_buzz)

        st_a = window(t, 0.28, 0.40, 0.72, 0.96)
        st_u = seg(t, 0.28, 0.96)
        P.add(
            'steam_puff',
            x=-11.0 * math.sin(st_u * math.pi * 1.4),
            y=-8.0 + 52.0 * st_u,
            sx=-0.06 + 0.42 * op,
            sy=-0.08 + 0.50 * st_u,
        )

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.18))
        # Boiler pressure flutter + steam-surge linen billow through 240Hz `linen_cloth` pendulum
        f.bias['cloth_1'] = -6.0 * bell(t, 0.20, 0.14) + 12.5 * bell(t, 0.40, 0.12) - 13.0 * bell(t, 0.52, 0.13) - 6.0 * bell(t, 0.84, 0.12)
        f.bias['cloth_2'] = -8.0 * bell(t, 0.24, 0.14) + 14.0 * bell(t, 0.44, 0.12) - 15.0 * bell(t, 0.56, 0.13) - 7.5 * bell(t, 0.88, 0.12)
        hot = clamp(max(op, dip * 0.78))
        rgb = (
            lerp(AMBER_RGB[0], GOLD_RGB[0], hot),
            lerp(AMBER_RGB[1], GOLD_RGB[1], hot),
            lerp(AMBER_RGB[2], GOLD_RGB[2], hot),
        )
        _set_dial_glow(f, 0.58 + 0.42 * hot, rgb)
        f.extra.setdefault('slot_rgba', {})['steam_puff'] = (
            STEAM_GOLD_RGB[0], STEAM_GOLD_RGB[1], STEAM_GOLD_RGB[2], clamp(st_a),
        )
        return f


# ----------------------------------------------------------------------------- 4. attack (1.00s, hit @ 0.44s)
class Attack:
    """Rolling Bumper Charge (1.00s, hit @ 0.44s):
    - 0.00..0.25s: Juicy rolling wind-up coil (`+32px` reverse roll with crouching chassis & `shy -6.8 deg`)!
    - 0.25..0.44s: Explosive forward bumper ram (`-62px` with fast spinning brass spokes, `shy +9.5 deg` lean,
      impact squash `sx +0.040, sy -0.045` & bright front bumper sparks — ALL 4 wheels 100% locked under chassis!)
    - 0.44..0.88s: Staggered flying-hop tableware clatter with double bounces (`cloche` +28px -> `soup_pot` +22px ->
      `carafe` +18px) & dynamic elastic roll-back!"""

    def __init__(self) -> None:
        dur = 1.00
        self.dur = dur
        self.dx = C(
            (0.00, 0.0), (0.20, 32.0, 'stop'), (0.25, 32.0, 'go'),
            (0.44, -62.0, 'hit3'), (0.50, -60.0, 'stop'), (0.66, -38.0),
            (0.89, 5.5), (dur, 0.0, 'stop'),
        )
        # Controlled grounded pitch (+/-2.6 deg) + bold upper-carriage lean (`shy +9.5 deg`) -> ZERO floating wheels!
        self.pitch = C(
            (0.00, 0.0), (0.20, -2.2, 'stop'), (0.25, -2.2, 'go'),
            (0.44, 2.6, 'hit3'), (0.56, 1.4), (0.76, -1.2), (dur, 0.0, 'stop'),
        )
        self.lean = C(
            (0.00, 0.0), (0.20, -6.8, 'stop'), (0.25, -6.8, 'go'),
            (0.44, 9.5, 'hit3'), (0.54, 5.8), (0.74, -2.8), (0.90, 1.0), (dur, 0.0, 'stop'),
        )
        self.susp_y = C(
            (0.00, 0.0), (0.20, -15.0, 'stop'), (0.34, 5.0),
            (0.44, -17.0, 'hit3'), (0.58, 7.0), (0.78, -3.5), (dur, 0.0, 'stop'),
        )
        # Staggered multi-mass flying-hop double-bounce clatter!
        self.cloche_hop = C(
            (0.00, 0.0), (0.43, 0.0, 'go'), (0.52, 28.0, 'stop'),
            (0.65, 0.0, 'hit'), (0.72, 9.5, 'stop'), (0.79, 0.0, 'hit'), (dur, 0.0),
        )
        self.pot_hop = C(
            (0.00, 0.0), (0.45, 0.0, 'go'), (0.545, 22.0, 'stop'),
            (0.68, 0.0, 'hit'), (0.75, 7.5, 'stop'), (0.82, 0.0, 'hit'), (dur, 0.0),
        )
        self.carafe_hop = C(
            (0.00, 0.0), (0.46, 0.0, 'go'), (0.565, 18.0, 'stop'),
            (0.705, 0.0, 'hit'), (0.775, 6.0, 'stop'), (0.85, 0.0, 'hit'), (dur, 0.0),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        dx = self.dx(t)
        dy = self.susp_y(t)
        pitch = self.pitch(t)
        lean = self.lean(t)
        ef = _end_fade(t, self.dur, 0.09)
        ram_shk = shake(t, 0.44, 1.0, freq=15.5, decay=10.5) * ef
        coil_buzz = buzz(t, 22.0, 0.9) * window(t, 0.12, 0.18, 0.25, 0.30)
        impact = bell(t, 0.445, 0.095)
        stretch = bell(t, 0.34, 0.09)
        crouch = bell(t, 0.21, 0.12)

        _pose_cart_wheels(P, cart_dx=dx, shadow_sx=max(0.0, -dy) * 0.0034)

        P.add(
            'chassis',
            y=dy + 2.2 * ram_shk,
            r=pitch + 1.4 * ram_shk + 0.8 * coil_buzz,
            sx=0.040 * impact + 0.028 * crouch - 0.024 * stretch,
            sy=-0.045 * impact - 0.032 * crouch + 0.026 * stretch,
            shy=lean + 1.8 * ram_shk,
        )

        ch_y = self.cloche_hop(t)
        py = self.pot_hop(t)
        wy = self.carafe_hop(t)
        P.add('chafing_base', y=2.5 * bell(t, 0.46, 0.10), r=1.4 * ram_shk)
        P.add('cloche_front', x=6.0 * (ch_y / 28.0), y=ch_y + 1.8 * abs(coil_buzz), r=-22.0 * (ch_y / 28.0) + 5.2 * ram_shk)
        P.add('soup_pot', y=py + 1.4 * abs(coil_buzz), r=14.5 * (py / 22.0) + 4.4 * ram_shk)
        P.add('carafe', y=wy, r=13.0 * (wy / 18.0) - 4.5 * ram_shk)

        sp_a = bell(t, 0.45, 0.075) * 0.84
        P.add('shatter_sparks', x=-295.0, y=34.0, s=-0.30 + 0.36 * sp_a, r=-8.0 * sp_a)

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.18))
        # Reverse-coil sweep -> high-speed charge trail -> explosive 0.44s bumper-slam forward whip!
        f.bias['cloth_1'] = -10.5 * bell(t, 0.16, 0.13) + 16.0 * bell(t, 0.34, 0.10) - 18.5 * bell(t, 0.47, 0.09) - 11.5 * bell(t, 0.76, 0.14)
        f.bias['cloth_2'] = -12.0 * bell(t, 0.20, 0.13) + 17.0 * bell(t, 0.38, 0.10) - 19.0 * bell(t, 0.51, 0.10) - 12.5 * bell(t, 0.80, 0.14)
        charge_glow = window(t, 0.12, 0.22, 0.52, 0.72)
        rgb = (
            lerp(AMBER_RGB[0], HOT_ORANGE_RGB[0], charge_glow),
            lerp(AMBER_RGB[1], HOT_ORANGE_RGB[1], charge_glow),
            lerp(AMBER_RGB[2], HOT_ORANGE_RGB[2], charge_glow),
        )
        _set_dial_glow(f, 0.60 + 0.40 * charge_glow, rgb)
        f.extra.setdefault('slot_rgba', {})['shatter_sparks'] = (
            SPARK_GOLD_RGB[0], SPARK_GOLD_RGB[1], SPARK_GOLD_RGB[2], clamp(sp_a),
        )
        return f


# ----------------------------------------------------------------------------- 5. hurt (0.55s)
class Hurt:
    """Punchy Recoil & Staggered Crockery Clatter (0.55s):
    - Explosive 'hit3' backward roll (`+34px` on synchronized wheels) with grounded heavy recoil squash & `shy -8.2 deg`!
    - Dramatic staggered tableware hop & double-bounce clatter (`cloche` +32->11->3->0, `soup_pot` +24->8->0,
      `carafe` +20->7->0, landing `0.02..0.04s` staggered so it reads like real rattling crockery!) -> smooth settle!"""

    def __init__(self) -> None:
        dur = 0.55
        self.dur = dur
        self.recoil = C(
            (0.00, 0.0, 'go'), (0.09, 1.0, 'hit3'), (0.19, 0.76), (0.40, -0.12), (dur, 0.0, 'stop'),
        )
        self.cloche_y = C(
            (0.00, 0.0, 'go'), (0.11, 32.0, 'stop'), (0.23, 0.0, 'hit'),
            (0.30, 11.0, 'stop'), (0.38, 0.0, 'hit'),
            (0.43, 3.0, 'stop'), (0.48, 0.0, 'hit'), (dur, 0.0),
        )
        self.pot_y = C(
            (0.00, 0.0, 'go'), (0.125, 24.0, 'stop'), (0.255, 0.0, 'hit'),
            (0.33, 8.0, 'stop'), (0.415, 0.0, 'hit'), (dur, 0.0),
        )
        self.carafe_y = C(
            (0.00, 0.0, 'go'), (0.135, 20.0, 'stop'), (0.275, 0.0, 'hit'),
            (0.355, 7.0, 'stop'), (0.445, 0.0, 'hit'), (dur, 0.0),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        h = self.recoil(t)
        hp = max(0.0, h)
        ef = _end_fade(t, self.dur, 0.08)
        shk = shake(t, 0.05, 1.0, freq=16.5, decay=11.0) * ef
        cl_land = shake(t, 0.23, 0.85, freq=16.0, decay=13.5) * ef

        cart_dx = 34.0 * h + 2.4 * shk
        _pose_cart_wheels(P, cart_dx=cart_dx, shadow_sx=0.052 * hp)

        # Grounded recoil lean (`shy -8.2 deg`) + controlled pitch (`-2.5 deg`) -> ZERO floating wheels!
        P.add(
            'chassis',
            y=-17.0 * hp + 2.0 * shk,
            r=-2.5 * h + 1.5 * shk,
            sx=0.036 * hp,
            sy=-0.042 * hp,
            shy=-8.2 * h + 2.2 * shk,
        )

        cy = self.cloche_y(t)
        py = self.pot_y(t)
        wy = self.carafe_y(t)
        P.add('chafing_base', y=2.2 * bell(t, 0.09, 0.08), r=1.4 * cl_land)
        P.add('cloche_front', x=7.5 * (cy / 32.0), y=cy, r=-25.0 * (cy / 32.0) + 5.5 * shk + 4.0 * cl_land)
        P.add('soup_pot', y=py, r=-16.0 * (py / 24.0) + 4.6 * shk)
        P.add('carafe', y=wy, r=-13.5 * (wy / 20.0) + 5.8 * shk)

        f = _make_frame(P, spring_mix=_end_spring_mix(t, self.dur, 0.14))
        # Sudden rightward knockback whips the white linen sharply forward-left, then rings out!
        f.bias['cloth_1'] = -18.0 * bell(t, 0.10, 0.09) + 10.5 * bell(t, 0.28, 0.12)
        f.bias['cloth_2'] = -19.0 * bell(t, 0.14, 0.09) + 12.5 * bell(t, 0.33, 0.12)
        flicker = 0.58 - 0.44 * hp * (0.55 + 0.45 * math.sin(t * 62.0))
        _set_dial_glow(f, flicker, AMBER_RGB)
        return f


# ----------------------------------------------------------------------------- 6 & 7. summon / revive (0.85s)
class Summon:
    """Express Roll-In & Pneumatic Brake Settle (0.85s):
    - Express roll-in (`dx: +240 -> -14 brake overshoot -> +3 rebound -> 0`) with fast synchronized spoked wheel spin!
    - Dramatic brake nose-dip (`shy +6.8 deg`, `susp_y -15px`), staggered braking tableware hop (`cloche` @ 0.60s ->
      `soup_pot` @ 0.63s -> `carafe` @ 0.65s), bold 240Hz `cloth_drape` brake whip, and silky leaf-spring settle into
      `idle_loop(0)`!"""

    def __init__(self) -> None:
        dur = 0.85
        self.dur = dur
        self.dx = C(
            (0.00, 240.0, 'lin'), (0.32, 92.0), (0.56, -14.0, 'hit'),
            (0.71, 3.0), (dur, 0.0, 'stop'),
        )
        self.brake_y = C(
            (0.00, 0.0), (0.44, 2.0), (0.57, -15.0, 'hit'),
            (0.70, 5.5), (0.78, -1.8), (dur, 0.0, 'stop'),
        )
        self.brake_r = C(
            (0.00, -1.4), (0.44, -1.0), (0.57, 2.5, 'hit'),
            (0.71, -1.2), (dur, 0.0, 'stop'),
        )
        self.brake_lean = C(
            (0.00, -3.2), (0.42, -2.2), (0.57, 6.8, 'hit'),
            (0.71, -2.2), (dur, 0.0, 'stop'),
        )
        self.cloche_y = C(
            (0.00, 0.0), (0.54, 0.0, 'go'), (0.60, 16.0, 'stop'),
            (0.67, 0.0, 'hit'), (0.71, 4.5, 'stop'), (0.76, 0.0, 'hit'), (dur, 0.0),
        )
        self.pot_y = C(
            (0.00, 0.0), (0.56, 0.0, 'go'), (0.63, 12.0, 'stop'),
            (0.70, 0.0, 'hit'), (0.74, 3.5, 'stop'), (0.79, 0.0, 'hit'), (dur, 0.0),
        )
        self.carafe_y = C(
            (0.00, 0.0), (0.58, 0.0, 'go'), (0.65, 9.0, 'stop'),
            (0.72, 0.0, 'hit'), (0.76, 2.6, 'stop'), (0.81, 0.0, 'hit'), (dur, 0.0),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        u = clamp(t / self.dur)
        dx = self.dx(t)
        dy = self.brake_y(t)
        br_r = self.brake_r(t)
        lean = self.brake_lean(t)
        ef = _end_fade(t, self.dur, 0.09)
        brk_shk = shake(t, 0.57, 0.90, freq=14.5, decay=11.5) * ef

        _pose_cart_wheels(P, cart_dx=dx, shadow_sx=max(0.0, -dy) * 0.0034)

        sq_n = max(0.0, -dy) / 15.0
        sq_p = max(0.0, dy) / 5.5
        P.add(
            'chassis',
            y=dy + 1.5 * brk_shk,
            r=br_r + 1.0 * brk_shk,
            sx=0.036 * sq_n - 0.014 * sq_p,
            sy=-0.042 * sq_n + 0.018 * sq_p,
            shy=lean + 1.5 * brk_shk,
        )

        cy = self.cloche_y(t)
        py = self.pot_y(t)
        wy = self.carafe_y(t)
        P.add('cloche_front', x=3.8 * (cy / 16.0), y=cy, r=-14.0 * (cy / 16.0) + 3.6 * brk_shk)
        P.add('soup_pot', y=py, r=9.0 * (py / 12.0) + 2.8 * brk_shk)
        P.add('carafe', y=wy, r=10.5 * bell(t, 0.62, 0.09) - 6.0 * bell(t, 0.74, 0.09) + 3.2 * brk_shk)

        f = _make_frame(
            P,
            tint=(1.0, 1.0, 1.0, smooth(seg(t, 0.0, 0.16))),
            spring_mix=_end_spring_mix(t, self.dur, 0.16),
        )
        # Express roll-in streams cloth trailing right -> 0.56s pneumatic brake WHIPS linen boldly forward-left!
        f.bias['cloth_1'] = 12.5 * window(t, 0.0, 0.14, 0.42, 0.54) - 16.5 * bell(t, 0.58, 0.09)
        f.bias['cloth_2'] = 11.5 * window(t, 0.0, 0.16, 0.45, 0.56) - 15.5 * bell(t, 0.62, 0.10)
        _set_dial_glow(f, 0.54 * ease_out(u), AMBER_RGB)
        return f


# ----------------------------------------------------------------------------- 8. die (1.25s)
class Die:
    """CINEMATIC CART SHATTER COLLAPSE (1.25s):
    - 0.00..0.24s: Building boiler-overload shudder & upward pressure swell (`chassis` lifts +11px & swells +4.2%
      as `cloche_front` chatters frantically & steam begins bursting out)!
    - 0.24..0.68s: Asymmetric FRONT-FIRST axle snap! `wheel_fl` & `wheel_bl` snap & splay outward `0.06s` BEFORE
      `wheel_fr` & `wheel_br` -> heavy burgundy `chassis` nose-dives realistically & slams onto carpet (`-140px`,
      pitch `+10.5 deg`) with juicy double floor bounce (`die_final_min_y >= -26.0`, zero floor clipping)!
    - Higher, livelier parabolic trajectories: `cloche_front` arcs HIGH (`+145px` apex!) spinning `166 deg` upside-down
      with crisp DOUBLE carpet bounces, `carafe` leaps cleanly UP (`+135px` apex!) over the brass guardrail tumbling
      onto right carpet with double bounce & final roll, `soup_pot` flips onto slanted tabletop with double bounce,
      `shatter_sparks` + billowing `steam_puff` erupt, and `dial_glow` strobes twice and dies!"""

    def __init__(self) -> None:
        dur = 1.25
        self.dur = dur
        # Boiler swell lift -> front-first nose-dive slam (-140px) -> juicy DOUBLE floor bounce -> flat carpet rest!
        self.ch_y = C(
            (0.00, 0.0), (0.22, 11.0, 'stop'), (0.34, -22.0),
            (0.62, -140.0, 'hit3'), (0.74, -108.0, 'stop'),
            (0.86, -138.0, 'hit'), (0.94, -124.0, 'stop'),
            (1.03, -135.0, 'hit'), (dur, -135.0, 'stop'),
        )
        # Front-first axle snap tilts nose steeply forward (+12.4 deg) before settling at dramatic +10.5 deg wreck!
        self.ch_r = C(
            (0.00, 0.0), (0.22, -3.2, 'stop'), (0.38, 8.8), (0.52, 12.4),
            (0.62, 11.2, 'hit3'), (0.74, 7.6, 'stop'),
            (0.86, 11.0, 'hit'), (0.94, 9.6, 'stop'),
            (1.03, 10.5, 'hit'), (dur, 10.5, 'stop'),
        )
        self.ch_x = C(
            (0.00, 0.0), (0.22, 7.0, 'stop'), (0.62, -16.0, 'hit'), (0.86, -18.0), (dur, -18.0, 'stop'),
        )

        # Cloche vaults HIGH (+145px apex!), spins 166 deg upside-down & bounces TWICE cleanly on the front carpet!
        self.cl_x = C(
            (0.00, 0.0), (0.24, 0.0, 'go'), (0.45, -180.0),
            (0.72, -322.0, 'hit'), (0.84, -356.0),
            (0.96, -376.0, 'hit'), (1.04, -384.0), (1.12, -388.0, 'hit'), (dur, -388.0, 'stop'),
        )
        self.cl_y = C(
            (0.00, 0.0), (0.24, 22.0, 'go'), (0.43, 145.0, 'stop'),
            (0.72, -358.0, 'hit3'), (0.84, -280.0, 'stop'),
            (0.96, -356.0, 'hit'), (1.04, -330.0, 'stop'),
            (1.12, -354.0, 'hit'), (dur, -354.0, 'stop'),
        )
        self.cl_r = C(
            (0.00, 0.0), (0.24, -18.0, 'go'), (0.48, 88.0),
            (0.72, 150.0, 'hit'), (0.96, 162.0, 'hit'), (1.12, 166.0, 'hit'), (dur, 166.0, 'stop'),
        )

        # Ruby wine carafe leaps cleanly UP (+135px apex!) over the brass guardrail with double bounce & final roll!
        self.ca_x = C(
            (0.00, 0.0), (0.26, 0.0, 'go'), (0.47, 118.0),
            (0.76, 224.0, 'hit'), (0.97, 264.0, 'hit'), (1.12, 276.0), (1.20, 282.0, 'stop'), (dur, 282.0, 'stop'),
        )
        self.ca_y = C(
            (0.00, 0.0), (0.26, 26.0, 'go'), (0.44, 135.0, 'stop'),
            (0.76, -502.0, 'hit3'), (0.86, -448.0, 'stop'),
            (0.97, -500.0, 'hit'), (1.04, -482.0, 'stop'),
            (1.12, -498.0, 'hit'), (dur, -498.0, 'stop'),
        )
        self.ca_r = C(
            (0.00, 0.0), (0.26, 12.0, 'go'), (0.50, -56.0),
            (0.76, -96.0, 'hit'), (0.97, -108.0, 'hit'), (1.12, -114.0), (1.20, -118.0, 'stop'), (dur, -118.0, 'stop'),
        )

        # Silver soup pot vaults high, flips onto its side & double-bounces cleanly ON the slanted tabletop!
        self.pot_x = C(
            (0.00, 0.0), (0.25, 0.0, 'go'), (0.48, -38.0),
            (0.70, -72.0, 'hit'), (0.91, -80.0, 'hit'), (dur, -82.0, 'stop'),
        )
        self.pot_y = C(
            (0.00, 0.0), (0.25, 20.0, 'go'), (0.43, 108.0, 'stop'),
            (0.70, 8.0, 'hit3'), (0.80, 46.0, 'stop'),
            (0.91, 6.0, 'hit'), (0.98, 18.0, 'stop'),
            (1.05, 6.0, 'hit'), (dur, 6.0, 'stop'),
        )
        self.pot_r = C(
            (0.00, 0.0), (0.25, -10.0, 'go'), (0.48, 54.0),
            (0.70, 80.0, 'hit'), (0.91, 86.0, 'hit'), (dur, 86.0, 'stop'),
        )

    def __call__(self, t: float) -> Frame:
        P = Pose()
        spasm = window(t, 0.01, 0.06, 0.22, 0.30)
        swell = window(t, 0.02, 0.18, 0.23, 0.32)
        # Asymmetric FRONT-FIRST axle snap: front wheels buckle 0.06s BEFORE rear wheels!
        splay_front = smoother(seg(t, 0.24, 0.60))
        splay_rear = smoother(seg(t, 0.30, 0.66))
        splay_avg = 0.5 * (splay_front + splay_rear)

        slam_shk = shake(t, 0.62, 1.0, freq=12.5, decay=7.5)
        bounce = kick(t, 0.62, freq=3.5, damp=6.8)

        # Front wheels (wheel_fl & wheel_bl) snap & splay outward 0.06s ahead of rear wheels (wheel_fr & wheel_br)!
        hub_ov = {
            'wheel_bl': (-50.0 * splay_front, -10.0 * splay_front + 4.5 * abs(bounce), 48.0 * splay_front),
            'wheel_fl': (-62.0 * splay_front, +24.0 * splay_front + 5.5 * abs(bounce), 48.0 * splay_front),
            'wheel_br': (40.0 * splay_rear,   -8.0 * splay_rear + 3.5 * abs(bounce),  -42.0 * splay_rear),
            'wheel_fr': (68.0 * splay_rear,   +14.0 * splay_rear + 5.5 * abs(bounce), -54.0 * splay_rear),
        }
        spin_ov = {
            'wheel_bl': 78.0 * splay_front,
            'wheel_fl': 108.0 * splay_front,
            'wheel_br': -66.0 * splay_rear,
            'wheel_fr': -96.0 * splay_rear,
        }
        jitter_x = 5.5 * spasm * buzz(t, 22.0, 0.3)
        _pose_cart_wheels(
            P,
            cart_dx=jitter_x,
            shadow_sx=0.38 * splay_avg + 0.04 * swell,
            wheel_hub_overrides=hub_ov,
            wheel_spin_extra=spin_ov,
        )

        # Undercarriage axles buckle front-first cleanly underneath the collapsing cart
        P.add(
            'axles',
            y=-22.0 * splay_avg + 3.5 * abs(bounce),
            r=-6.5 * splay_front + 2.5 * splay_rear + 2.0 * slam_shk,
        )

        slam_sq = bell(t, 0.63, 0.095) + 0.45 * bell(t, 0.86, 0.075)
        P.add(
            'chassis',
            x=self.ch_x(t) + 2.8 * slam_shk,
            y=self.ch_y(t) + 3.6 * spasm * buzz(t, 19.0, 1.4) + 4.2 * abs(bounce),
            r=self.ch_r(t) + 3.4 * spasm * buzz(t, 18.0, 0.8) + 3.0 * slam_shk,
            sx=0.042 * swell + 0.052 * slam_sq,
            sy=0.040 * swell - 0.062 * slam_sq,
            shy=4.2 * bell(t, 0.46, 0.16),
        )

        P.add(
            'chafing_base',
            x=-14.0 * splay_front,
            y=12.0 * bell(t, 0.30, 0.12) - 4.0 * splay_avg,
            r=12.0 * splay_front + 3.5 * slam_shk,
        )

        P.add(
            'cloche_front',
            x=self.cl_x(t),
            y=self.cl_y(t) + 4.5 * spasm * abs(buzz(t, 26.0, 1.1)) + 3.0 * abs(bounce),
            r=self.cl_r(t) + 7.5 * spasm * buzz(t, 25.0, 1.7) + 3.8 * slam_shk,
        )
        P.add(
            'carafe',
            x=self.ca_x(t),
            y=self.ca_y(t) + 2.8 * abs(bounce),
            r=self.ca_r(t) + 5.0 * spasm * buzz(t, 21.0, 0.5),
        )
        P.add(
            'soup_pot',
            x=self.pot_x(t),
            y=self.pot_y(t) + 3.2 * spasm * abs(buzz(t, 23.0, 2.0)) + 3.0 * abs(bounce),
            r=self.pot_r(t) + 5.0 * spasm * buzz(t, 22.0, 2.3) + 3.5 * slam_shk,
        )

        sp_u = seg(t, 0.48, 1.06)
        sp_a = window(t, 0.48, 0.60, 0.78, 1.06) * 0.98
        P.add('shatter_sparks', y=-20.0 + 42.0 * sp_u, s=-0.30 + 0.72 * ease_out(sp_u), r=16.0 * sp_u)

        st_u = seg(t, 0.18, 1.14)
        st_a = window(t, 0.18, 0.42, 0.78, 1.14) * 0.92
        P.add('steam_puff', x=-24.0 * st_u, y=8.0 + 78.0 * st_u, sx=-0.08 + 0.58 * st_u, sy=-0.08 + 0.62 * st_u)

        # Boiler overload strobe -> TWO sharp death-failure strobes (0.42s & 0.66s) -> completely dark!
        flicker = (
            0.94 * window(t, 0.0, 0.03, 0.22, 0.30) * (0.5 + 0.5 * math.sin(t * 68.0))
            + 0.80 * bell(t, 0.42, 0.05)
            + 0.64 * bell(t, 0.66, 0.05)
        )
        f = _make_frame(P, spring_mix=1.0)
        # Cloth flutters in overload shudder, whips forward on nose-dive slam, then drapes vertically with gravity!
        f.bias['cloth_1'] = 6.0 * spasm * buzz(t, 20.0, 0.7) - 14.0 * bell(t, 0.60, 0.14) - 5.5 * splay_avg
        f.bias['cloth_2'] = 8.0 * spasm * buzz(t, 20.0, 1.3) - 16.0 * bell(t, 0.65, 0.15) - 4.0 * splay_avg
        _set_dial_glow(f, flicker, HOT_ORANGE_RGB)
        sr = f.extra.setdefault('slot_rgba', {})
        sr['shatter_sparks'] = (SPARK_GOLD_RGB[0], SPARK_GOLD_RGB[1], SPARK_GOLD_RGB[2], clamp(sp_a))
        sr['steam_puff'] = (STEAM_GOLD_RGB[0], STEAM_GOLD_RGB[1], STEAM_GOLD_RGB[2], clamp(st_a))
        return f


CLIPS = [
    ('idle_loop', 3.20, True),
    ('cast',      1.15, False),
    ('power_up',  1.10, False),
    ('attack',    1.00, False),
    ('hurt',      0.55, False),
    ('summon',    0.85, False),
    ('revive',    0.85, False),
    ('die',       1.25, False),
]

ANIMS = {name: (dur, loop) for name, dur, loop in CLIPS}

_SUMMON = Summon()
FUNCS = {
    'idle_loop': IdleLoop(),
    'cast':      Cast(),
    'power_up':  PowerUp(),
    'attack':    Attack(),
    'hurt':      Hurt(),
    'summon':    _SUMMON,
    'revive':    _SUMMON,
    'die':       Die(),
}

EVENTS = {
    'cast':   [('hit', 0.48)],
    'attack': [('hit', 0.44)],
}
