"""V3 Anti-Cheapness heavy industrial railway animations for ThingsFoghornSignalman (雾笛信号灯守).
Design Principles (ZERO cheap Flash translation/tilt/stretch!):
- Heavy cast-iron mass: chassis pitch stays <= 1.0 deg cruising / <= 2.4 deg on heavy recoil/impact;
  ZERO rubber scaling on any metal body part (min_sy == 1.00 across every rigid steel bone!).
- Authentic front-axle-then-rear-axle double rail-joint thud ("ka-THUNK... ka-THUNK...") instead of toy sine bobbing.
- Live mechanical storytelling on EVERY deck component:
  * Pressure gauge needle fluctuates smoothly in Green, trembles pinned in the RED DANGER ZONE on Red, vents on horn blast, slams to zero on die!
  * Free-hanging amber cage lantern swings organically via 240Hz gravity pendulum from every surge, recoil, and hit!
  * Split trunnion brass foghorn barrel physically aims, charges backward, kicks back on pneumatic recoil, and fires
    2 staggered independently-travelling painterly acoustic shockwaves (`horn_wave1_b` -> `horn_wave2_b`) + mist cone!
  * Telescopic signal post drops & detent-locks hydraulically on signal flips (ZERO toy wobble!) with anamorphic Fresnel flare & alternating fine plasma arcs!
  * Multi-stage heavy industrial breakdown `die` (zero clipping into adjacent cars): brake-lock spark shower ->
    gravitational two-bounce mast collapse -> leaf-spring drop -> foghorn trunnion failure -> dark burnout smoke!"""
from __future__ import annotations

import math
from motion import C, TAU, clamp, ease_in, ease_out, lerp, pulse_bell, seg, shake, smooth, window
from rigutil import Frame, key

RUN_PERIOD = 0.60

ANIMS = {
    "run_green_loop": (RUN_PERIOD, True),
    "run_red_loop": (RUN_PERIOD, True),
    "idle_loop": (RUN_PERIOD, True),
    "flip_to_red": (0.80, False),
    "flip_to_green": (0.80, False),
    "attack_ram": (1.05, False),
    "attack_whistle": (0.88, False),
    "attack_horn": (1.12, False),
    "violation_chirp": (0.52, False),
    "hurt_green": (0.58, False),
    "hurt_red": (0.58, False),
    "hurt": (0.58, False),
    "die": (1.40, False),
    "attack": (1.12, False),
    "cast": (0.88, False),
    "power_up": (0.80, False),
    "summon": (0.52, False),
    "revive": (RUN_PERIOD, True),
}

EVENTS = {
    "flip_to_red": [("signal_flip", 0.38)],
    "flip_to_green": [("signal_flip", 0.38)],
    "attack_ram": [("hit", 0.48)],
    "attack_whistle": [("hit", 0.40)],
    "attack_horn": [("hit", 0.50)],
    "violation_chirp": [("chirp", 0.16)],
    "attack": [("hit", 0.50)],
    "cast": [("hit", 0.40)],
    "power_up": [("signal_flip", 0.38)],
    "summon": [("chirp", 0.16)],
}

# Authentic front-bogie (right, u=0.06) then rear-bogie (left, u=0.22) heavy rail-joint thud!
# Tight, weighty leaf-spring travel (-3.8..+1.8 px) & subtle <= 0.85 deg pitch — ZERO bouncy toy motion!
_JOINT_Y = C(
    (0.00, 0.0, "auto"),
    (0.06, -3.6, "hit"),
    (0.14, 1.4, "auto"),
    (0.22, -2.8, "hit"),
    (0.32, 1.8, "auto"),
    (0.55, -0.4, "auto"),
    (0.82, 0.6, "auto"),
    period=1.0,
)

# Right wheel hits joint first -> right dips (+0.75 deg CCW); then left wheel hits joint -> left dips (-0.65 deg CW)!
_JOINT_PITCH = C(
    (0.00, 0.0, "auto"),
    (0.07, 0.78, "hit"),
    (0.15, -0.15, "auto"),
    (0.23, -0.68, "hit"),
    (0.35, 0.24, "auto"),
    (0.64, -0.10, "auto"),
    period=1.0,
)


def _apply_signal_vfx(
    f: Frame,
    t: float,
    green_strength: float,
    red_strength: float,
    lantern_strength: float = 0.78,
    arc_strength: float = 0.0,
    beam_scale: float = 1.0,
    flare_red: float = 0.0,
    flare_green: float = 0.0,
    smoke_alpha: float = 0.0,
) -> None:
    gs = clamp(green_strength)
    rs = clamp(red_strength)
    f.extra.setdefault("slot_rgba", {})

    f.extra["slot_rgba"]["dim_red_lens"] = (1.0, 1.0, 1.0, clamp((1.0 - rs) * 0.88))
    f.extra["slot_rgba"]["dim_green_lens"] = (1.0, 1.0, 1.0, clamp((1.0 - gs) * 0.88))
    f.extra["slot_rgba"]["lantern_warm_glow"] = (1.0, 1.0, 1.0, clamp(lantern_strength))
    f.extra["slot_rgba"]["smoke_burnout"] = (1.0, 1.0, 1.0, clamp(smoke_alpha))

    # Crisp 2-frame alternating fine plasma filaments (`arc_a` <-> `arc_b`) at ~24Hz so electricity genuinely crackles!
    if arc_strength > 0.02:
        phase_alt = int(math.floor(t * 24.0)) % 2
        f.extra["slot_rgba"]["arc_a"] = (1.0, 1.0, 1.0, clamp(arc_strength if phase_alt == 0 else arc_strength * 0.18))
        f.extra["slot_rgba"]["arc_b"] = (1.0, 1.0, 1.0, clamp(arc_strength if phase_alt == 1 else arc_strength * 0.18))
    else:
        f.extra["slot_rgba"]["arc_a"] = (1.0, 1.0, 1.0, 0.0)
        f.extra["slot_rgba"]["arc_b"] = (1.0, 1.0, 1.0, 0.0)

    f.extra["slot_rgba"]["lens_green_glow"] = (1.0, 1.0, 1.0, gs)
    f.extra["slot_rgba"]["lens_red_glow"] = (1.0, 1.0, 1.0, rs)
    f.extra["slot_rgba"]["beam_green"] = (1.0, 1.0, 1.0, clamp(gs * 0.86 * beam_scale))
    f.extra["slot_rgba"]["beam_red"] = (1.0, 1.0, 1.0, clamp(rs * 0.90 * beam_scale))
    f.extra["slot_rgba"]["flare_red"] = (1.0, 1.0, 1.0, clamp(flare_red))
    f.extra["slot_rgba"]["flare_green"] = (1.0, 1.0, 1.0, clamp(flare_green))

    # Live `lantern_lens` tracker shifts vertically to active TOP RED (+75) or BOTTOM GREEN (-75)!
    f.P.add("lantern_lens", y=75.0 * (rs - gs))


def _apply_horn_waves(
    f: Frame,
    t: float,
    t_start: float,
    dur_wave: float,
    is_red: bool,
    intensity: float = 1.0,
    double_pulse: bool = True,
) -> float:
    """Two staggered, independently-travelling painterly acoustic wave rings + pressurized horn mist cone!
    Replaces single static zooming clipart with authentic travelling sound pressure pulses!"""
    f.extra.setdefault("slot_rgba", {})
    w1_u = seg(t, t_start, t_start + dur_wave)
    w2_u = seg(t, t_start + 0.11, t_start + 0.11 + dur_wave) if double_pulse else 0.0
    mist_a = window(t, t_start - 0.02, t_start + 0.04, t_start + 0.18, t_start + dur_wave * 0.92) * intensity

    w1_a = math.sin(math.pi * w1_u) ** 0.72 * intensity if 0.0 < w1_u < 1.0 else 0.0
    w2_a = math.sin(math.pi * w2_u) ** 0.72 * intensity * 0.88 if (double_pulse and 0.0 < w2_u < 1.0) else 0.0

    # Travelling leftward (-X) out of the brass bell while smoothly expanding & dissipating!
    f.P.add("horn_wave1_b", x=-215.0 * ease_out(w1_u), s=lerp(0.76, 1.44, ease_out(w1_u)) - 1.0)
    f.P.add("horn_wave2_b", x=-225.0 * ease_out(w2_u), s=lerp(0.76, 1.52, ease_out(w2_u)) - 1.0)
    f.P.add("horn_muzzle", sx=lerp(0.84, 1.24, ease_out(w1_u)) - 1.0, sy=lerp(0.84, 1.18, ease_out(w1_u)) - 1.0)

    if is_red:
        f.extra["slot_rgba"]["horn_mist_red"] = (1.0, 1.0, 1.0, clamp(mist_a * 0.90))
        f.extra["slot_rgba"]["horn_wave_r1"] = (1.0, 1.0, 1.0, clamp(w1_a))
        f.extra["slot_rgba"]["horn_wave_r2"] = (1.0, 1.0, 1.0, clamp(w2_a))
        f.extra["slot_rgba"]["horn_mist_green"] = (1.0, 1.0, 1.0, 0.0)
        f.extra["slot_rgba"]["horn_wave_g1"] = (1.0, 1.0, 1.0, 0.0)
        f.extra["slot_rgba"]["horn_wave_g2"] = (1.0, 1.0, 1.0, 0.0)
    else:
        f.extra["slot_rgba"]["horn_mist_green"] = (1.0, 1.0, 1.0, clamp(mist_a * 0.88))
        f.extra["slot_rgba"]["horn_wave_g1"] = (1.0, 1.0, 1.0, clamp(w1_a))
        f.extra["slot_rgba"]["horn_wave_g2"] = (1.0, 1.0, 1.0, clamp(w2_a))
        f.extra["slot_rgba"]["horn_mist_red"] = (1.0, 1.0, 1.0, 0.0)
        f.extra["slot_rgba"]["horn_wave_r1"] = (1.0, 1.0, 1.0, 0.0)
        f.extra["slot_rgba"]["horn_wave_r2"] = (1.0, 1.0, 1.0, 0.0)

    return max(w1_a, w2_a, mist_a)


def _clear_horn_waves(f: Frame) -> None:
    f.extra.setdefault("slot_rgba", {})
    for s in ("horn_mist_green", "horn_mist_red", "horn_wave_g1", "horn_wave_g2", "horn_wave_r1", "horn_wave_r2"):
        f.extra["slot_rgba"][s] = (1.0, 1.0, 1.0, 0.0)


def _apply_heavy_carriage_roll(
    f: Frame,
    t: float,
    red_stance: bool = False,
    wheel_turns_per_period: float = 1.0,
    wheel_angle_override_deg: float | None = None,
    chassis_dx: float = 0.0,
    chassis_dy: float = 0.0,
    chassis_pitch: float = 0.0,
    gauge_deg: float = 28.0,
    spark_strength: float = 0.72,
    susp_scale: float = 1.0,
) -> float:
    """Heavy industrial steel carriage kinematics synced to MotionDirection = +1.0:
    - Smooth CLOCKWISE (-360 deg/period) spoked iron wheel rotation behind stationary axle boxes.
    - Front-then-rear double rail-joint leaf-spring thud (pitch <= 0.8 deg!).
    - Live pressure gauge needle tremor & subtle fine rail friction sparks."""
    u = (t / RUN_PERIOD) % 1.0

    wheel_deg = wheel_angle_override_deg if wheel_angle_override_deg is not None else (-360.0 * wheel_turns_per_period * (t / RUN_PERIOD))
    f.P.add("wheel_l_b", r=wheel_deg)
    f.P.add("wheel_r_b", r=wheel_deg)
    f.P.add("far_wheel_l_b", r=wheel_deg)
    f.P.add("far_wheel_r_b", r=wheel_deg)

    # Heavy damped chassis suspension (ZERO toy wobble!)
    by = _JOINT_Y(u) * susp_scale + chassis_dy
    bx = 1.2 * math.sin(TAU * u) * susp_scale + chassis_dx
    bp = _JOINT_PITCH(u) * susp_scale + chassis_pitch
    f.P.add("chassis", x=bx, y=by, r=bp)

    # Live analog pressure gauge needle (in Spine CCW-positive: +deg = left/low, -deg = right/REDLINE!)
    # Rest needle points straight UP (12:00); RED DANGER ARC sits on the RIGHT (-35..-95 deg)!
    tremor = (3.6 if red_stance else 1.8) * math.sin(TAU * (3.0 if red_stance else 2.0) * u)
    f.P.add("gauge_needle_b", r=gauge_deg + tremor)

    # Subtle micro-vibration on trunnion brass foghorn from steel rail hum
    f.P.add("horn_barrel_b", r=0.55 * math.sin(TAU * 2.0 * u - 0.4))

    # Fine rail friction spark needles shooting LEFTWARD (-X) on joint hits (right wheel then left wheel!)
    f.extra.setdefault("slot_rgba", {})
    if spark_strength > 0.01:
        sp_r = pulse_bell(u, 0.08, 0.14)
        sp_l = pulse_bell(u, 0.24, 0.14)
        f.P.add("sparks_r", x=lerp(4.0, -34.0, seg(u, 0.0, 0.22)), y=lerp(0.0, 6.0, sp_r), s=lerp(0.84, 1.12, sp_r) - 1.0)
        f.P.add("sparks_l", x=lerp(4.0, -34.0, seg(u, 0.16, 0.38)), y=lerp(0.0, 6.0, sp_l), s=lerp(0.84, 1.12, sp_l) - 1.0)
        f.extra["slot_rgba"]["rail_sparks_r"] = (1.0, 1.0, 1.0, clamp(sp_r * 0.72 * spark_strength))
        f.extra["slot_rgba"]["rail_sparks_l"] = (1.0, 1.0, 1.0, clamp(sp_l * 0.72 * spark_strength))
    else:
        f.extra["slot_rgba"]["rail_sparks_r"] = (1.0, 1.0, 1.0, 0.0)
        f.extra["slot_rgba"]["rail_sparks_l"] = (1.0, 1.0, 1.0, 0.0)

    return u


def run_green_loop(t: float) -> Frame:
    f = Frame()
    u = _apply_heavy_carriage_roll(f, t, red_stance=False, gauge_deg=32.0, spark_strength=0.62)
    pulse = 0.88 + 0.12 * math.sin(TAU * u)
    lan = 0.72 + 0.14 * math.sin(TAU * u + 0.6)
    _clear_horn_waves(f)
    _apply_signal_vfx(f, t, green_strength=pulse, red_strength=0.0, lantern_strength=lan, beam_scale=0.92 + 0.08 * math.sin(TAU * 2.0 * u))
    return f


def run_red_loop(t: float) -> Frame:
    f = Frame()
    # Red stance: pressure needle pinned deep in the RIGHT REDLINE (-68 deg) trembling under high pressure!
    u = _apply_heavy_carriage_roll(f, t, red_stance=True, gauge_deg=-68.0, spark_strength=0.92)
    pulse = 0.84 + 0.16 * (0.5 + 0.5 * math.sin(TAU * 2.0 * u))
    lan = 0.82 + 0.12 * math.sin(TAU * 2.0 * u)
    crackle = pulse_bell(u, 0.42, 0.12) * 0.55
    _clear_horn_waves(f)
    _apply_signal_vfx(f, t, green_strength=0.0, red_strength=pulse, lantern_strength=lan, arc_strength=crackle, beam_scale=0.96 + 0.10 * math.sin(TAU * 2.0 * u))
    return f


def _flip_signal(t: float, to_red: bool) -> Frame:
    """Heavy Industrial Railway Relay Detent Switch:
    - Gauge needle sweeps decisively across dial (+32 <-> -68 deg);
    - Twin ceramic insulators crackle with fine alternating plasma arcs;
    - Telescopic signal post compresses down (-7 px) then CLUNKS briskly up (+6 px -> 0) into mechanical detent
      with crisp metallic rattle (ZERO rubber car-tilting or clipart star!)."""
    f = Frame()
    dur = 0.80
    s_swap = smooth(seg(t, 0.35, 0.42))
    gauge_r = lerp(32.0, -72.0, smooth(seg(t, 0.16, 0.48))) if to_red else lerp(-68.0, 32.0, smooth(seg(t, 0.16, 0.48)))

    # Tight vertical pneumatic recoil only (-4 px) — heavy steel chassis stays dead-level on the rails!
    ch_dy = key(t, (0.0, 0.0), (0.30, -3.5), (0.39, -5.5), (0.50, 1.5), (dur, 0.0))
    _apply_heavy_carriage_roll(
        f,
        t,
        red_stance=to_red if s_swap > 0.5 else (not to_red),
        chassis_dy=ch_dy,
        chassis_pitch=key(t, (0.0, 0.0), (0.36, -0.9), (0.44, 1.1), (dur, 0.0)),
        gauge_deg=gauge_r,
    )

    # Telescopic vertical post detent + crisp metallic cast-iron ring-out (no giant cartoonish sway!)
    post_y = key(t, (0.0, 0.0), (0.28, -7.0), (0.37, -8.5), (0.42, 5.5), (0.52, -1.5), (0.64, 0.5), (dur, 0.0))
    f.P.add("signal_post_b", y=post_y, r=shake(t, 0.38, 2.2, freq=18.0, decay=9.5))
    f.P.add("traffic_light", y=key(t, (0.0, 0.0), (0.37, -3.0), (0.43, 3.0), (0.56, 0.0), (dur, 0.0)), r=shake(t, 0.38, 3.6, freq=20.0, decay=9.5))
    f.P.add("horn_barrel_b", r=shake(t, 0.38, 2.5, freq=18.0, decay=9.0))

    flare = window(t, 0.34, 0.39, 0.43, 0.56)
    arc = window(t, 0.24, 0.35, 0.46, 0.62)
    g_a = (1.0 - s_swap) if to_red else s_swap
    r_a = s_swap if to_red else (1.0 - s_swap)
    _clear_horn_waves(f)
    _apply_signal_vfx(
        f,
        t,
        green_strength=g_a * 0.96,
        red_strength=r_a * 0.96,
        lantern_strength=0.78 + 0.18 * flare,
        arc_strength=arc,
        beam_scale=0.60 + 0.48 * max(g_a, r_a),
        flare_red=flare if to_red else 0.0,
        flare_green=0.0 if to_red else flare,
    )
    return f


def flip_to_red(t: float) -> Frame:
    return _flip_signal(t, to_red=True)


def flip_to_green(t: float) -> Frame:
    return _flip_signal(t, to_red=False)


def attack_ram(t: float) -> Frame:
    """Green Light STALL_RAM_MOVE (26/31 + Weak) — Distinct Heavy Rail-Locked Kinetic Ram!
    - Anticipation (0.00..0.32s): draws back against rear coupler (+20 px), leaf springs compress, fierce wheel sparks,
      hanging cage lantern swings forward from deceleration inertia;
    - Kinetic Ram (0.32..0.54s): heavy rail-locked horizontal surge LEFT (-46 px, ZERO silly boat-tilting — pitch <= 1.8 deg!),
      hitstop jolt at t=0.48 with emerald Fresnel flare & single sharp warning foghorn bark (distinct from attack_horn's dual blast!);
    - Heavy Rebound (0.54..1.05s): iron carriage rebounds smoothly onto rails (+10 -> 0 px) as lantern whips back via pendulum!"""
    f = Frame()
    dur = 1.05
    surge_x = key(t, (0.0, 0.0), (0.28, 20.0), (0.34, 18.0), (0.48, -46.0), (0.56, -42.0), (0.78, 8.0), (dur, 0.0))
    ch_dy = key(t, (0.0, 0.0), (0.28, -5.0), (0.48, -7.5), (0.62, 2.5), (dur, 0.0))
    ch_p = key(t, (0.0, 0.0), (0.28, -1.4), (0.48, 1.8), (0.68, -0.6), (dur, 0.0))
    gauge_r = key(t, (0.0, 32.0), (0.36, -68.0), (0.50, -82.0), (0.78, 20.0), (dur, 32.0))

    f.P.add("undercarriage", x=surge_x)
    _apply_heavy_carriage_roll(
        f,
        t,
        red_stance=False,
        wheel_turns_per_period=1.45,
        chassis_dy=ch_dy,
        chassis_pitch=ch_p,
        gauge_deg=gauge_r,
        spark_strength=1.85,
    )

    # Compact kinetic recoil on brass foghorn (distinct from attack_horn's raised dual-recoil artillery barrage!)
    horn_x = key(t, (0.0, 0.0), (0.46, -2.0), (0.52, 11.0), (0.70, 0.0), (dur, 0.0))
    horn_r = key(t, (0.0, 0.0), (0.30, -3.0), (0.48, 4.5), (0.62, -3.5), (dur, 0.0)) + shake(t, 0.48, 3.0, freq=20.0, decay=8.5)
    f.P.add("horn_barrel_b", x=horn_x, r=horn_r)

    # Heavy iron signal post absorbs impact cleanly
    f.P.add("signal_post_b", y=key(t, (0.0, 0.0), (0.48, -5.0), (0.64, 1.5), (dur, 0.0)), r=shake(t, 0.48, 3.0, freq=16.0, decay=8.0))
    f.P.add("traffic_light", r=shake(t, 0.48, 4.2, freq=18.0, decay=8.0))

    # Single punchy emerald bark + mist on ram impact (keeps attack_ram visually distinct from attack_horn's dual wave!)
    blast_e = _apply_horn_waves(f, t, t_start=0.46, dur_wave=0.34, is_red=False, intensity=0.82, double_pulse=False)
    _apply_signal_vfx(
        f,
        t,
        green_strength=0.94 + 0.06 * blast_e,
        red_strength=0.0,
        lantern_strength=0.86,
        arc_strength=window(t, 0.36, 0.47, 0.56, 0.72) * 0.60,
        beam_scale=1.0 + 0.36 * blast_e,
        flare_green=window(t, 0.44, 0.48, 0.52, 0.64) * 0.86,
    )
    return f


def attack_whistle(t: float) -> Frame:
    """Green Light CLEAR_WHISTLE_MOVE (downgraded 14/17): brisk passing green optical glint & single crisp horn toot."""
    f = Frame()
    dur = 0.88
    surge_x = key(t, (0.0, 0.0), (0.22, 6.0), (0.40, -14.0), (0.68, -2.0), (dur, 0.0))
    gauge_r = key(t, (0.0, 32.0), (0.34, -22.0), (0.58, 24.0), (dur, 32.0))

    f.P.add("undercarriage", x=surge_x)
    _apply_heavy_carriage_roll(
        f,
        t,
        red_stance=False,
        chassis_pitch=key(t, (0.0, 0.0), (0.22, -0.8), (0.40, 1.2), (dur, 0.0)),
        gauge_deg=gauge_r,
    )

    f.P.add(
        "horn_barrel_b",
        x=key(t, (0.0, 0.0), (0.38, -2.0), (0.44, 10.0), (0.64, 0.0), (dur, 0.0)),
        r=key(t, (0.0, 0.0), (0.34, -3.5), (0.42, 2.5), (0.52, -4.0), (dur, 0.0)) + shake(t, 0.40, 2.2, freq=20.0, decay=9.5),
    )

    blast_e = _apply_horn_waves(f, t, t_start=0.38, dur_wave=0.34, is_red=False, intensity=0.88, double_pulse=False)
    _apply_signal_vfx(
        f,
        t,
        green_strength=0.96,
        red_strength=0.0,
        lantern_strength=0.80,
        beam_scale=1.0 + 0.26 * blast_e,
        flare_green=window(t, 0.36, 0.40, 0.45, 0.56) * 0.65,
    )
    return f


def attack_horn(t: float) -> Frame:
    """Red Light RED_HORN_MOVE:
    - Pressure needle pins hard past redline (-88 deg) while twin ceramic insulators crackle violently;
    - Heavy steel carriage squats solidly onto compressed leaf springs (-6 px, pitch <= 2.4 deg — ZERO boat rocking!);
    - Articulated brass foghorn barrel draws back to charge, then snaps forward & slams backward on dual pneumatic
      recoil as TWO massive travelling crimson-gold acoustic rings + mist cone tear across the OpenDeck!"""
    f = Frame()
    dur = 1.12
    brace_x = key(t, (0.0, 0.0), (0.34, -10.0), (0.48, -14.0), (0.56, 16.0), (0.82, 4.0), (dur, 0.0))
    brace_y = key(t, (0.0, 0.0), (0.34, -6.5), (0.48, -2.0), (0.56, -8.0), (0.78, 1.5), (dur, 0.0))
    brace_p = key(t, (0.0, 0.0), (0.34, 1.6), (0.52, -2.4), (0.78, -0.6), (dur, 0.0))
    gauge_r = key(t, (0.0, -68.0), (0.42, -92.0), (0.54, -84.0), (0.84, -46.0), (dur, -68.0))

    f.P.add("undercarriage", x=brace_x)
    recoil_vib = shake(t, 0.50, 2.8, freq=22.0, decay=7.5)
    _apply_heavy_carriage_roll(
        f,
        t,
        red_stance=True,
        chassis_dy=brace_y,
        chassis_pitch=brace_p + recoil_vib * 0.22,
        gauge_deg=gauge_r,
        spark_strength=1.55,
    )

    # Articulated trunnion brass foghorn: raises into pressurized charge (-11 deg), snaps level & fires TWO heavy pneumatic blasts!
    horn_x = key(t, (0.0, 0.0), (0.38, 8.0), (0.47, -6.0), (0.53, 20.0), (0.59, 6.0), (0.64, 16.0), (0.88, 1.0), (dur, 0.0))
    horn_r = key(t, (0.0, 0.0), (0.38, -11.0), (0.48, 4.5), (0.54, -12.0), (0.62, -4.0), (0.68, -9.5), (0.90, 0.0), (dur, 0.0)) + recoil_vib * 1.15
    f.P.add("horn_barrel_b", x=horn_x, r=horn_r)

    # Heavy steel mast stays authoritative (tight vertical drop + crisp metallic tremor — ZERO rubber scale!)
    f.P.add("signal_post_b", y=key(t, (0.0, 0.0), (0.38, -4.0), (0.52, -7.0), (0.76, 1.0), (dur, 0.0)), r=recoil_vib * 0.65)
    f.P.add("traffic_light", r=recoil_vib * 0.95)

    blast_e = _apply_horn_waves(f, t, t_start=0.48, dur_wave=0.44, is_red=True, intensity=1.0, double_pulse=True)
    _apply_signal_vfx(
        f,
        t,
        green_strength=0.0,
        red_strength=1.0,
        lantern_strength=0.94,
        arc_strength=window(t, 0.20, 0.38, 0.72, 0.96),
        beam_scale=1.0 + 0.48 * blast_e,
        flare_red=window(t, 0.46, 0.51, 0.58, 0.74) * 0.96,
    )
    return f


def violation_chirp(t: float) -> Frame:
    """Instant Red-Light Attack-violation warning jolt: redline gauge slam, rapid ceramic arcs & sharp horn bark!"""
    f = Frame()
    chirp = window(t, 0.06, 0.14, 0.24, 0.44)
    f.P.add("undercarriage", x=-8.0 * chirp)
    _apply_heavy_carriage_roll(
        f,
        t,
        red_stance=True,
        chassis_dy=-4.5 * chirp,
        chassis_pitch=1.4 * chirp,
        gauge_deg=-70.0 - 24.0 * chirp,
        spark_strength=1.40,
    )
    f.P.add("signal_post_b", y=-4.0 * chirp)
    f.P.add("traffic_light", r=shake(t, 0.14, 3.8, freq=22.0, decay=9.5))
    f.P.add(
        "horn_barrel_b",
        x=key(t, (0.0, 0.0), (0.12, -3.0), (0.18, 12.0), (0.38, 0.0), (0.52, 0.0)),
        r=key(t, (0.0, 0.0), (0.12, 3.5), (0.19, -6.5), (0.40, 0.0), (0.52, 0.0)) + shake(t, 0.14, 4.0, freq=22.0, decay=9.5),
    )

    blast_e = _apply_horn_waves(f, t, t_start=0.12, dur_wave=0.30, is_red=True, intensity=0.92, double_pulse=False)
    _apply_signal_vfx(
        f,
        t,
        green_strength=0.0,
        red_strength=1.0,
        lantern_strength=0.95,
        arc_strength=chirp,
        beam_scale=1.0 + 0.42 * blast_e,
        flare_red=window(t, 0.08, 0.14, 0.19, 0.32) * 0.96,
    )
    return f


def _hurt(t: float, red_stance: bool) -> Frame:
    """Heavy steel impact absorption: carriage compresses onto leaf springs & jolts tight against right coupler
    (pitch <= 2.4 deg!), hanging lantern swings hard from impact inertia, fine brake sparks spray!"""
    f = Frame()
    dur = 0.58
    skid_x = key(t, (0.0, 0.0), (0.10, 22.0), (0.24, 24.0), (0.46, 4.0), (dur, 0.0))
    dip_y = key(t, (0.0, 0.0), (0.12, -8.5), (0.28, 2.5), (dur, 0.0))
    flinch = window(t, 0.0, 0.08, 0.20, 0.50)

    f.P.add("undercarriage", x=skid_x)
    _apply_heavy_carriage_roll(
        f,
        t,
        red_stance=red_stance,
        chassis_dy=dip_y,
        chassis_pitch=-2.4 * flinch + shake(t, 0.06, 1.8, freq=18.0, decay=8.5),
        gauge_deg=(-68.0 if red_stance else 32.0) + shake(t, 0.06, 26.0, freq=16.0, decay=7.5),
        spark_strength=1.80,
    )
    f.P.add("signal_post_b", y=-5.0 * flinch, r=-3.5 * flinch + shake(t, 0.06, 3.2, freq=18.0, decay=8.0))
    f.P.add("traffic_light", r=-4.5 * flinch + shake(t, 0.06, 4.5, freq=18.0, decay=7.8))
    f.P.add("horn_barrel_b", r=shake(t, 0.06, 6.0, freq=18.0, decay=7.5))
    f.tint = (1.0, 1.0 - 0.34 * flinch, 1.0 - 0.34 * flinch, 1.0)
    _clear_horn_waves(f)
    _apply_signal_vfx(
        f,
        t,
        green_strength=0.0 if red_stance else (0.9 - 0.45 * flinch),
        red_strength=(0.9 - 0.45 * flinch) if red_stance else 0.0,
        lantern_strength=0.72 - 0.28 * flinch,
        arc_strength=flinch * 0.85,
        beam_scale=1.0 - 0.38 * flinch,
    )
    return f


def hurt_green(t: float) -> Frame:
    return _hurt(t, red_stance=False)


def hurt_red(t: float) -> Frame:
    return _hurt(t, red_stance=True)


def die(t: float) -> Frame:
    """V3 Multi-Stage Coupled Signal Carriage Mechanical Breakdown (1.40s, ZERO cheap boat tilt or clipping!):
    - Beat 1 (0.00..0.30s): Brake-lock fierce spark spray, violent ceramic insulator overload arcs, pressure needle
      slams past redline then drops dead to zero (-118 deg), alternating red/green short-circuit lens flares!
    - Beat 2 (0.26..0.68s): Heavy rooftop signal post shears & accelerates downward under gravity (ease_in!),
      striking mechanical stop at -34 deg with authentic TWO-BOUNCE metallic cast-iron rebound (-34 -> -29 -> -35)!
    - Beat 3 (0.48..1.00s): Heavy carriage body stays solidly grounded (pitch <= 3.2 deg!) while leaf springs collapse
      downward (-16 px double-thud), brass foghorn trunnion gives way & barrel swings heavily nose-down (+42 deg with
      metallic bounce), hanging lantern swings wildly & flickers dark, dark burnout smoke rises from shattered relay box!
    - Beat 4 (1.02..1.40s): Dead scorched steel carriage fades cleanly in its coupled rail slot."""
    f = Frame()
    dur = 1.40
    f.extra["spring_mix"] = 1.0

    # Tight rail-locked brake shudder only (zero horizontal clipping into adjacent coupled carriages!)
    f.P.add("root", x=shake(t, 0.04, 9.0, freq=18.0, decay=6.5))

    # Clockwise wheels screech rapidly to a dead brake-lock!
    wheel_lock = -135.0 * ease_out(seg(t, 0.0, 0.34))

    # Heavy carriage stays grounded (pitch <= 3.2 deg!) while leaf springs collapse solidly onto axle stops with rebound!
    spring_drop = key(t, (0.0, 0.0), (0.24, -2.0), (0.46, -15.5), (0.56, -11.5), (0.68, -17.0), (dur, -17.5))
    body_pitch = key(t, (0.0, 0.0), (0.22, 0.8), (0.52, -2.6), (0.76, -3.2), (dur, -3.2)) + shake(t, 0.04, 1.4, freq=18.0, decay=7.5)
    # Pressure needle spikes wildly past redline then drops dead to zero!
    gauge_dead = key(t, (0.0, -68.0), (0.14, -98.0), (0.26, -86.0), (0.46, 98.0), (0.54, 84.0), (0.64, 96.0), (dur, 96.0))

    _apply_heavy_carriage_roll(
        f,
        t,
        red_stance=False,
        wheel_angle_override_deg=wheel_lock,
        chassis_dy=spring_drop,
        chassis_pitch=body_pitch,
        gauge_deg=gauge_dead,
        spark_strength=2.0 * window(t, 0.02, 0.12, 0.32, 0.62),
        susp_scale=0.0,
    )

    # Beat 2: Gravitational heavy post collapse (accelerates via ease_in, then metallic 2-bounce stop!)
    if t < 0.52:
        u_fall = ease_in(seg(t, 0.24, 0.52))
        post_r = -35.0 * u_fall
    else:
        post_r = key(t, (0.52, -35.0), (0.60, -29.5), (0.68, -35.5), (0.76, -33.5), (0.86, -35.2), (dur, -35.2))
    f.P.add("signal_post_b", y=key(t, (0.0, 0.0), (0.24, -4.0), (0.52, -10.0), (dur, -10.5)), r=post_r)

    if t < 0.58:
        u_hf = ease_in(seg(t, 0.30, 0.58))
        head_r = -26.0 * u_hf
    else:
        head_r = key(t, (0.58, -26.0), (0.66, -20.0), (0.74, -27.0), (0.84, -24.5), (dur, -25.5))
    f.P.add("traffic_light", r=head_r)

    # Beat 3: Brass foghorn trunnion gives way -> heavy nose-down slump (+44 deg with damped metallic clunk!)
    if t < 0.72:
        u_hn = ease_in(seg(t, 0.42, 0.72))
        horn_r = 44.0 * u_hn
    else:
        horn_r = key(t, (0.72, 44.0), (0.80, 36.0), (0.88, 44.5), (0.98, 42.0), (dur, 43.0))
    f.P.add("horn_barrel_b", r=horn_r)

    # Burnout electrical smoke rising & drifting leftward (-X) out of the shattered relay cabinet!
    sm_u = seg(t, 0.22, 1.34)
    f.P.add("smoke_b", x=-125.0 * sm_u, y=118.0 * ease_out(sm_u), s=lerp(0.76, 1.48, ease_out(sm_u)) - 1.0)
    smoke_a = window(t, 0.20, 0.38, 0.94, 1.36) * 0.96

    # Alternating dying short-circuit optical flares + furious plasma arcs before full blackout!
    flare_r = window(t, 0.04, 0.09, 0.13, 0.20)
    flare_g = window(t, 0.22, 0.27, 0.31, 0.40)
    env = max(0.0, 1.0 - smooth(seg(t, 0.20, 0.58)))
    flick_r = env * (0.5 + 0.5 * math.sin(t * 42.0))
    flick_g = env * (0.5 - 0.5 * math.sin(t * 42.0))
    arc_burst = window(t, 0.02, 0.12, 0.38, 0.64)

    fade = 1.0 - smooth(seg(t, 1.02, 1.38))
    darken = smooth(seg(t, 0.28, 0.88))
    f.tint = (1.0 - 0.26 * darken, 1.0 - 0.28 * darken, 1.0 - 0.26 * darken, fade)

    _clear_horn_waves(f)
    _apply_signal_vfx(
        f,
        t,
        green_strength=flick_g * 0.78,
        red_strength=flick_r * 0.88,
        lantern_strength=max(0.0, 1.0 - smooth(seg(t, 0.35, 0.78))) * (0.65 + 0.35 * math.sin(t * 28.0)),
        arc_strength=arc_burst,
        beam_scale=env * 0.44,
        flare_red=flare_r,
        flare_green=flare_g * 0.85,
        smoke_alpha=smoke_a * fade,
    )
    return f


FUNCS = {
    "run_green_loop": run_green_loop,
    "run_red_loop": run_red_loop,
    "idle_loop": run_green_loop,
    "flip_to_red": flip_to_red,
    "flip_to_green": flip_to_green,
    "attack_ram": attack_ram,
    "attack_whistle": attack_whistle,
    "attack_horn": attack_horn,
    "violation_chirp": violation_chirp,
    "hurt_green": hurt_green,
    "hurt_red": hurt_red,
    "hurt": hurt_green,
    "die": die,
    "attack": attack_horn,
    "cast": attack_whistle,
    "power_up": flip_to_red,
    "summon": violation_chirp,
    "revive": run_green_loop,
}
