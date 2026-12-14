"""V19 Ground-Slam Overgrowth Tree + Supple 12-Bone Whip-Liana & Polished Canopy/Siphon Spine 4.2 Animations
for ThingsSnappingJaxtree (闪光贾克斯树).
- Immovable rooted base (`trunk_base` strictly locked at 0 on floor in all living clips) + heavy ancient ironwood weight.
- Both tentacle attacks (`attack_vine` T1 & `attack_heavy_slam` T4) slam violently DOWN onto the stone floor in front of 1P's
  feet with flat perspective floor shockwave craters & flying pebble/splinter debris.
- Thoroughly sculpted `crush_absorb` (deep inhale, suction tremor, mid-trunk throat gulp & peristaltic vine sap surge),
  `fruit_bloom` (sap surge lift -> heavy canopy bough sag/bounce), `hurt*` (ironwood recoil + bough/fruit whip lag),
  and `die` (pronounced dead-timber canopy droop & slack cobblestone vine collapse)."""
from __future__ import annotations

import math
from motion import TAU, clamp, ease_in, ease_out, lerp, pulse_bell, seg, shake, smooth, smoother, window
from rigutil import Frame, key

ANIMS = {
    "idle_loop": (4.80, True),
    "idle_fruited_loop": (4.80, True),
    "idle_overcharged_loop": (3.80, True),
    "fruit_bloom": (1.30, False),
    "crush_absorb": (2.10, False),
    "attack_vine": (1.35, False),
    "attack_heavy_slam": (1.70, False),
    "hurt": (0.55, False),
    "hurt_fruited": (0.55, False),
    "hurt_overcharged": (0.55, False),
    "die": (1.50, False),
    "attack": (1.35, False),
    "cast": (1.30, False),
    "power_up": (1.30, False),
    "summon": (2.10, False),
    "revive": (4.80, True),
}

EVENTS = {
    "fruit_bloom": [("fruit_bloom", 0.56)],
    "crush_absorb": [("fruit_pluck", 0.48), ("juice_splash", 1.04), ("sap_absorb", 1.56)],
    "attack_vine": [("hit", 0.62)],
    "attack_heavy_slam": [("vine_burrow", 0.48), ("hit", 0.82)],
    "attack": [("hit", 0.62)],
    "cast": [("fruit_bloom", 0.56)],
    "power_up": [("fruit_bloom", 0.56)],
    "summon": [("fruit_pluck", 0.48), ("juice_splash", 1.04), ("sap_absorb", 1.56)],
}

VINE_BONES = [
    "vine_0",
    "vine_1",
    "vine_1b",
    "vine_2",
    "vine_2b",
    "vine_3",
    "vine_3b",
    "vine_4",
    "vine_4b",
    "vine_5",
    "vine_6",
    "vine_7",
]
N_VINE = len(VINE_BONES)

def _bez12(p0: float, p1: float, p2: float, p3: float) -> list[float]:
    """Smooth C2 cubic Bernstein curvature profile across all 12 vine joints (max|dr| <= ~3.1 deg)."""
    out: list[float] = []
    for i in range(12):
        u = i / 11.0
        om = 1.0 - u
        v = (om ** 3) * p0 + 3.0 * (om ** 2) * u * p1 + 3.0 * om * (u ** 2) * p2 + (u ** 3) * p3
        out.append(round(v, 2))
    return out


# Verified ZERO-FOLD 12-bone FK key poses (`V0=(995,142)`, `SETUP_DEG=+54°`, `seg=65px`, C2 curvature continuity):
# Rest idle: deep mossy S-drape gliding beside trunk with gentle floor belly & curled outward tip (clear off dirt & HUD!)
VINE_IDLE = [22.0, 11.5, 1.5, -8.0, -15.5, -19.5, -18.0, -14.5, -10.5, -7.5, -4.0, 1.5]
VINE_IDLE_FRUITED = [21.0, 11.5, 1.5, -8.0, -15.5, -19.0, -18.0, -14.5, -9.5, -7.5, -4.0, 1.5]
VINE_IDLE_OVERCHARGED = [19.0, 10.5, 1.5, -7.5, -15.0, -18.5, -17.0, -14.0, -9.5, -7.5, -4.0, 1.5]

# V22 Natural C2 Whip-Crack Slam Poses (`max|dr| <= 3.1 deg`, smooth whip arc with zero S-kink elbows!):
VINE_GATHER_V21 = [23.0, 12.0, 2.0, -8.5, -16.5, -20.5, -19.0, -15.0, -10.5, -7.0, -2.5, 2.5]
VINE_WIND_T1 = _bez12(-8.8, -7.2, -8.2, -5.0)
VINE_WIND2_T1 = _bez12(-9.5, -7.6, -8.6, -5.0)
VINE_DROP_T1 = _bez12(-5.2, -4.4, -10.5, -5.8)
VINE_GROUND_HIT_T1 = _bez12(-12.0, 0.0, 4.0, 2.0)
VINE_HOLD_T1 = _bez12(-11.7, 0.0, 3.8, 2.0)
VINE_PEEL_T1 = _bez12(-4.0, -2.5, -9.5, 1.0)
VINE_OVER_T1 = [22.8, 11.8, 1.8, -7.8, -15.5, -19.8, -18.2, -14.5, -10.5, -7.6, -4.0, 1.5]

# V23 T4 Vertical Piledriver Plunge Poses (`_ENTRY_PT Spine (-524, +32)`, `max_y <= 435`, dead-vertical `-90 deg` spearhead!):
VINE_PLUNGE_COIL_T4 = [-6.5, -16.5, -22.5, -19.0, -5.0, 12.0, 23.0, 25.5, 25.0, 17.5, 5.0, -4.5]
VINE_PLUNGE_AIM_T4 = [-10.5, -20.9, -25.22, -18.47, -2.55, 14.86, 25.71, 27.73, 27.79, 19.72, 5.94, -5.13]
VINE_PLUNGE_PIERCE_T4 = [-22.4, -10.8, -2.0, 0.4, 0.2, 1.4, 8.2, 19.8, 24.4, 13.8, 3.6, -1.2]
VINE_PLUNGE_HOLD_T4 = [-21.6, -10.2, -1.7, 0.5, 0.3, 1.4, 7.9, 19.3, 24.0, 13.5, 3.4, -1.1]
VINE_PLUNGE_EXTRACT_T4 = [-25.01, -21.37, -15.66, -7.0, 4.06, 15.65, 24.68, 25.93, 25.05, 12.17, 1.45, -4.29]
VINE_PLUNGE_RECOVER_T4 = [6.0, -2.0, -7.5, -11.0, -12.5, -12.5, -10.5, -8.5, -6.5, -4.5, -2.0, 1.5]

# Pronounced dead-timber gravity collapse resting limp on cobblestones (compatible with calm die trunk slump)
VINE_DIE_SLUMP = [18.5, 7.0, -3.5, -13.0, -18.0, -20.0, -17.5, -12.5, -8.5, -4.5, 1.5, 5.5]

FLEX_PROFILE = [0.16, 0.25, 0.34, 0.44, 0.54, 0.64, 0.75, 0.86, 0.96, 1.06, 1.15, 1.22]


def _wave0(u: float, phase: float = 0.0, cycles: float = 1.0) -> float:
    """Zero-at-t=0 periodic sine wave so loop(0) aligns seamlessly with all one-shot entry/exit poses."""
    return math.sin(TAU * cycles * u + phase) - math.sin(phase)


def _apply_vine_angles(f: Frame, angs: list[float]) -> None:
    for bn, r in zip(VINE_BONES, angs):
        f.P.add(bn, r=r)


def _add_angles(a: list[float], b: list[float]) -> list[float]:
    return [a[i] + b[i] for i in range(N_VINE)]


def _blend_vine_wave(
    a: list[float],
    b: list[float],
    t: float,
    t0: float,
    t1: float,
    lag: float = 0.015,
    ease_fn=smoother,
    drag_amp: float = 0.0,
    overshoot_amp: float = 0.0,
) -> list[float]:
    """True root-to-tip propagating 12-bone vine transition with S-curve counter-drag & distal whip-crack overshoot."""
    out = []
    for i in range(N_VINE):
        shift = lag * (i ** 1.06)
        u_raw = seg(t, t0 + shift, t1 + shift)
        u = ease_fn(u_raw)
        val = lerp(a[i], b[i], u)
        delta = b[i] - a[i]
        if drag_amp != 0.0 and 0.0 < u_raw < 1.0:
            drag_env = math.sin(math.pi * u_raw) * (1.0 - 0.52 * u_raw)
            val -= drag_amp * FLEX_PROFILE[i] * delta * drag_env
        if overshoot_amp != 0.0 and i >= 5 and u_raw > 0.55:
            u_ov = (u_raw - 0.55) / 0.45
            ov_env = math.sin(math.pi * u_ov) ** 1.3
            val += overshoot_amp * (FLEX_PROFILE[i] - 0.45) * delta * ov_env
        out.append(val)
    return out


def _traveling_ripple(
    t: float,
    t0: float,
    amp: float,
    speed: float = 28.0,
    freq: float = 4.2,
    decay: float = 4.6,
    reverse: bool = False,
    taper_tip: bool = True,
) -> list[float]:
    """Damped traveling wave packet propagating along the 12-bone vine (Root->Tip or Tip->Root impact reflection)."""
    out = []
    for i in range(N_VINE):
        dist = (N_VINE - 1 - i) if reverse else i
        delay = dist / max(speed, 1.0)
        dt = t - (t0 + delay)
        if dt <= 0.0:
            out.append(0.0)
            continue
        env = math.exp(-decay * dt) * smooth(dt / 0.024)
        if taper_tip:
            scale_i = (0.30 + 0.11 * i) if not reverse else (0.28 + 0.10 * (N_VINE - 1 - i) * 0.5 + 0.08 * i)
        else:
            scale_i = FLEX_PROFILE[i]
        val = amp * scale_i * env * math.sin(TAU * freq * dt)
        out.append(clamp(val, -11.0, 11.0))
    return out


def _jaw_articulate(f: Frame, open_amt: float = 0.0, stretch_amt: float = 0.0) -> None:
    """Gentle calyx-bud flare strictly on non-bending terminal `vine_7` head (zero anisotropic stem distortion)."""
    o = clamp(open_amt, -1.0, 1.0)
    st = clamp(stretch_amt, -1.0, 1.0)
    f.P.add("vine_7", sx=0.018 * st - 0.008 * o, sy=0.026 * o - 0.012 * st)


def _peristaltic_sap_pulse(f: Frame, phase_u: float, amp: float = 0.024) -> None:
    """Subtle uniform-aspect sap shimmer (kept disabled on active whips to prevent sausage pinching)."""
    pass


def _calm_idle_vine(u: float, base_pose: list[float], mode: str = "normal") -> list[float]:
    """Supple living Overgrowth liana sway: continuous smooth 2-harmonic traveling wave across 12 joints."""
    out = []
    if mode == "overcharged":
        pend_amp, wave_amp = 1.95, 2.35
    elif mode == "fruited":
        pend_amp, wave_amp = 1.45, 1.80
    else:
        pend_amp, wave_amp = 1.65, 2.00
    for i in range(N_VINE):
        frac = i / max(N_VINE - 1, 1)
        fl = 0.22 + 0.85 * frac
        pend = pend_amp * _wave0(u, phase=0.0) * (1.0 - frac) * 0.65
        w1 = wave_amp * fl * _wave0(u, phase=-i * 0.45)
        w2 = (0.32 * wave_amp) * (frac ** 1.6) * _wave0(u, phase=-i * 0.58 + 0.75, cycles=2.0)
        out.append(base_pose[i] + pend + w1 + w2)
    return out


def _clear_all_vfx(f: Frame) -> None:
    f.extra.setdefault("slot_rgba", {})
    for s in (
        "trunk_absorb_glow", "trunk_veins_glow", "bloom_mist", "sap_siphon_streams",
        "fruit_1", "fruit_1_glow", "fruit_2", "fruit_2_glow",
        "fruit_3", "fruit_3_glow", "fruit_4", "fruit_4_glow",
        "juice_splatter_trunk", "vine_sap_glow", "vine_fruit_bundle",
        "juice_burst_core", "juice_spray_left", "juice_spray_up", "juice_spray_down",
        "juice_absorb_wisps", "slam_shockwave", "slam_debris",
        "burrow_trail", "entry_crater_back", "entry_crater_front", "entry_debris",
        "emerge_slit_back_b", "emerge_vine_1", "emerge_sap_1", "emerge_vine_3", "emerge_sap_3", "emerge_slit_back_f",
        "emerge_slit_front_b", "emerge_vine_2", "emerge_sap_2", "emerge_vine_4", "emerge_sap_4", "emerge_slit_front_f",
        "emerge_debris",
    ):
        f.extra["slot_rgba"][s] = (1.0, 1.0, 1.0, 0.0)


def _apply_fruits(f: Frame, scales: list[float], alphas: list[float], glow_alphas: list[float]) -> None:
    f.extra.setdefault("slot_rgba", {})
    for i in range(4):
        sc = max(0.76, scales[i]) if alphas[i] <= 0.01 else scales[i]
        f.P.add(f"fruit_{i + 1}_b", s=sc - 1.0)
        f.extra["slot_rgba"][f"fruit_{i + 1}"] = (1.0, 1.0, 1.0, clamp(alphas[i]))
        f.extra["slot_rgba"][f"fruit_{i + 1}_glow"] = (1.0, 1.0, 1.0, clamp(glow_alphas[i]))


def _apply_companion_vines(
    f: Frame,
    phase: float,
    breeze: float = 1.0,
    gust: float = 0.0,
    droop_bias: float = 0.0,
    rest_scale: float = 1.0,
    zero_at_origin: bool = False,
) -> None:
    """Silky C1-continuous 5-bone Overgrowth moss-tendril drape (gentle breeze drift without harsh zigzags)."""
    specs = [
        (["hv1_0", "hv1_1", "hv1_2", "hv1_3", "hv1_4"], [2.4, -1.4, -3.8, -3.2, -1.0], 0.08, 2.10, 0.55),
        (["hv2_0", "hv2_1", "hv2_2", "hv2_3", "hv2_4"], [-2.2, 1.4, 3.5, 2.2, -0.5], 0.31, 2.00, 0.52),
        (["hv3_0", "hv3_1", "hv3_2", "hv3_3", "hv3_4"], [2.0, 0.2, -2.4, -3.0, -1.2], 0.59, 1.90, 0.50),
        (["hv4_0", "hv4_1", "hv4_2", "hv4_3", "hv4_4"], [-1.8, 1.0, 2.5, 1.4, -0.8], 0.22, 1.70, 0.46),
        (["hv5_0", "hv5_1", "hv5_2", "hv5_3", "hv5_4"], [2.0, -1.0, -2.8, -1.8, 0.8], 0.48, 1.85, 0.48),
    ]
    wfn = (lambda u, rad: _wave0(u, rad)) if zero_at_origin else (lambda u, rad: math.sin(TAU * u + rad))
    for bones, rest_angs, ph_cyc, amp, gmul in specs:
        n_b = len(bones)
        for k, bn in enumerate(bones):
            frac = k / max(n_b - 1, 1)
            rad = ph_cyc * TAU - k * 0.72
            taper = 0.34 + 0.96 * (frac ** 0.90)
            w1 = amp * breeze * taper * wfn(phase, rad)
            w2 = (0.34 * amp * breeze * (frac ** 1.5)) * wfn(phase * (2.0 if zero_at_origin else 1.0), rad * 1.35 + 0.8)
            g = gust * gmul * (0.36 + 0.48 * frac) * (1.0 - 0.12 * frac)
            d = droop_bias * (0.24 - 0.36 * frac)
            r_base = rest_angs[k] * rest_scale
            f.P.add(bn, r=clamp(r_base + w1 + w2 + g + d, -14.0, 14.0))


def _apply_fruited_bough_weight(f: Frame, w: float = 1.0) -> None:
    """Subtle steady branch weight under 4 ripe hanging Jaxfruits (exact match between fruit_bloom end & idle_fruited_loop)."""
    f.P.add("trunk_upper", r=0.22 * w)
    f.P.add("bough_left_base", r=0.55 * w)
    f.P.add("bough_left_tip", r=0.45 * w)
    f.P.add("bough_right", r=-0.20 * w)


def _apply_tree_idle_sway(
    f: Frame,
    t: float,
    period: float,
    amp: float = 1.0,
    fruited: bool = False,
    overcharged: bool = False,
) -> None:
    """Colossal rooted ancient-tree idle: bedrock-locked roots & calm stoic canopy sway."""
    u = (t / period) % 1.0
    s_trunk = _wave0(u, phase=0.0)
    s_upper = _wave0(u, phase=-0.42)
    s_bough_l = _wave0(u, phase=-0.78)
    s_bough_t = _wave0(u, phase=-1.45)
    s_bough_c = _wave0(u, phase=-0.52)
    s_bough_r = _wave0(u, phase=-1.05)

    f.P.add("trunk_mid", r=0.14 * amp * s_trunk)
    f.P.add("trunk_upper", r=0.22 * amp * s_upper)

    if fruited:
        _apply_fruited_bough_weight(f, 1.0)

    f.P.add("bough_left_base", r=0.42 * amp * s_bough_l)
    f.P.add("bough_left_tip", r=0.62 * amp * s_bough_t)
    f.P.add("bough_center", r=0.30 * amp * s_bough_c)
    f.P.add("bough_right", r=-0.38 * amp * s_bough_r)

    mode = "overcharged" if overcharged else ("fruited" if fruited else "normal")
    base_pose = VINE_IDLE_OVERCHARGED if overcharged else (VINE_IDLE_FRUITED if fruited else VINE_IDLE)
    _apply_vine_angles(f, _calm_idle_vine(u, base_pose, mode=mode))
    _apply_companion_vines(f, u, breeze=0.78 if overcharged else (0.70 if fruited else 0.65), zero_at_origin=True)


def idle_loop(t: float) -> Frame:
    f = Frame()
    u = (t / 4.80) % 1.0
    _clear_all_vfx(f)
    _apply_tree_idle_sway(f, t, 4.80, amp=1.0, fruited=False, overcharged=False)
    ember = 0.14 + 0.08 * (0.5 - 0.5 * math.cos(TAU * u))
    f.extra["slot_rgba"]["trunk_veins_glow"] = (1.0, 1.0, 1.0, ember)
    f.extra["slot_rgba"]["trunk_absorb_glow"] = (1.0, 1.0, 1.0, ember * 0.30)
    return f


def idle_fruited_loop(t: float) -> Frame:
    """Combo Turn 1 active: 4 crisp mottled dusty-plum Jaxfruits hang calmly beneath the heavy bough."""
    f = Frame()
    u = (t / 4.80) % 1.0
    _clear_all_vfx(f)
    _apply_tree_idle_sway(f, t, 4.80, amp=1.0, fruited=True, overcharged=False)

    # Subtle gentle organic fruit pulse & calm staggered pendulum micro-sway
    sc = [1.0 + 0.024 * _wave0(u, phase=-i * 1.1) for i in range(4)]
    ga = [0.24 + 0.16 * (0.5 + 0.5 * math.sin(TAU * u - i * 1.1)) for i in range(4)]
    _apply_fruits(f, sc, [1.0, 1.0, 1.0, 1.0], ga)
    for i in range(4):
        f.P.add(f"fruit_{i + 1}_b", r=1.4 * _wave0(u, phase=-i * 0.85))

    ember = 0.22 + 0.10 * (0.5 - 0.5 * math.cos(TAU * u))
    f.extra["slot_rgba"]["trunk_veins_glow"] = (1.0, 1.0, 1.0, ember)
    f.extra["slot_rgba"]["trunk_absorb_glow"] = (1.0, 1.0, 1.0, ember * 0.36)
    return f


def idle_overcharged_loop(t: float) -> Frame:
    """Combo Turn 2 absorbed: deep coral-crimson sap pressure pulses steadily through bark cracks — composed, menacing, unhurried."""
    f = Frame()
    u = (t / 3.80) % 1.0
    _clear_all_vfx(f)
    _apply_tree_idle_sway(f, t, 3.80, amp=1.22, fruited=False, overcharged=True)

    pulse = 0.62 + 0.22 * (0.5 - 0.5 * math.cos(TAU * u))
    f.extra["slot_rgba"]["trunk_veins_glow"] = (1.0, 1.0, 1.0, pulse)
    f.extra["slot_rgba"]["trunk_absorb_glow"] = (1.0, 1.0, 1.0, 0.36 + 0.20 * (0.5 - 0.5 * math.cos(TAU * u - 0.4)))
    f.extra["slot_rgba"]["vine_sap_glow"] = (1.0, 1.0, 1.0, 0.46 + 0.16 * (0.5 - 0.5 * math.cos(TAU * u)))
    return f


def fruit_bloom(t: float) -> Frame:
    """Combo Turn 1 (`BuffIntent`, 1.30s): Deep sap surge lifts canopy -> boughs visibly sag & bounce under 4 heavy blooming Jaxfruits."""
    f = Frame()
    dur = 1.30
    _clear_all_vfx(f)
    f.extra["spring_mix"] = window(t, 0.02, 0.12, 0.98, 1.26)

    # Rooted ancient trunk holds stoic poise; canopy gently lifts & settles under 4 blooming fruits
    t_mid_r = key(t, (0.0, 0.0), (0.28, -0.45), (0.64, 0.42), (0.98, 0.08), (dur, 0.0))
    t_up_r = key(t, (0.0, 0.0), (0.30, -0.65), (0.66, 0.60), (1.02, 0.25), (dur, 0.22))
    t_surge_sy = key(t, (0.0, 0.0), (0.30, 0.006), (0.64, -0.004), (1.02, 0.0), (dur, 0.0))
    t_surge_sx = key(t, (0.0, 0.0), (0.30, -0.004), (0.64, 0.004), (1.02, 0.0), (dur, 0.0))
    f.P.add("trunk_mid", r=t_mid_r, sx=t_surge_sx * 0.8, sy=t_surge_sy * 0.8)
    f.P.add("trunk_upper", r=t_up_r, sx=t_surge_sx, sy=t_surge_sy)

    # Restrained canopy bough lift followed by heavy downward settle onto fruited idle weight
    b_l = key(t, (0.0, 0.0), (0.30, -1.10), (0.64, 1.25), (0.90, 0.42), (1.12, 0.62), (dur, 0.55))
    b_t = key(t, (0.0, 0.0), (0.33, -1.45), (0.68, 1.50), (0.92, 0.25), (1.14, 0.55), (dur, 0.45))
    f.P.add("bough_left_base", r=b_l)
    f.P.add("bough_left_tip", r=b_t)
    f.P.add("bough_center", r=key(t, (0.0, 0.0), (0.32, -0.75), (0.68, 0.60), (0.98, -0.10), (dur, 0.0)))
    f.P.add("bough_right", r=key(t, (0.0, 0.0), (0.32, 0.65), (0.68, -0.55), (1.00, -0.15), (dur, -0.20)))

    # Hero vine stirs with sap pressure push as fruit buds open
    v_base = _blend_vine_wave(VINE_IDLE, VINE_IDLE_FRUITED, t, 0.20, 1.08, lag=0.025, drag_amp=0.14)
    v_surge = _traveling_ripple(t, 0.28, amp=2.6, speed=19.0, freq=3.4, decay=4.4, reverse=False)
    _apply_vine_angles(f, _add_angles(v_base, v_surge))
    _apply_companion_vines(
        f,
        t / dur,
        breeze=0.68,
        gust=key(t, (0.0, 0.0), (0.34, -1.5), (0.68, 1.3), (0.98, -0.4), (dur, 0.0)),
        zero_at_origin=True,
    )

    pop_times = [0.32, 0.42, 0.52, 0.60]
    scales, alphas, glows = [], [], []
    for i_p, pt in enumerate(pop_times):
        u_p = seg(t, pt, pt + 0.34)
        a = smooth(seg(t, pt, pt + 0.12))
        if u_p <= 0.0:
            sc = 0.76
        elif u_p < 0.52:
            sc = lerp(0.76, 1.18, ease_out(u_p / 0.52))
        else:
            sc = lerp(1.18, 1.00, smooth((u_p - 0.52) / 0.48))
        # Pendulum settle swing as each fruit bursts open and hangs heavily
        dt_p = max(0.0, t - pt)
        swing = 6.5 * math.exp(-4.6 * dt_p) * math.sin(TAU * 2.1 * dt_p + i_p * 0.65) if t > pt else 0.0
        f.P.add(f"fruit_{i_p + 1}_b", r=swing * (1.0 - smooth(seg(t, 1.06, 1.28))))
        scales.append(sc)
        alphas.append(a)
        glows.append(a * (0.32 + 0.28 * pulse_bell(t / dur, (pt + 0.18) / dur, 0.10)))
    _apply_fruits(f, scales, alphas, glows)

    mist = window(t, 0.22, 0.50, 0.76, 1.18)
    f.extra["slot_rgba"]["bloom_mist"] = (1.0, 1.0, 1.0, mist * 0.74)
    f.extra["slot_rgba"]["trunk_veins_glow"] = (1.0, 1.0, 1.0, 0.18 + 0.56 * window(t, 0.10, 0.36, 0.62, 1.12))
    f.extra["slot_rgba"]["trunk_absorb_glow"] = (1.0, 1.0, 1.0, 0.10 + 0.32 * mist)
    return f


def crush_absorb(t: float) -> Frame:
    """Combo Turn 2 (`HealIntent + BuffIntent`, 2.10s) — V19 Grounded Deep-Inhale Sap Siphon, Throat Gulp & Hero Vine Charge:
    1) `0.00..0.48s`: Trunk arches upright in deep inhale (`sy=+0.026`), lifting boughs as siphons ignite;
    2) `0.48..1.16s`: Vacuum tremor shudders fruits dry (`干瘪`) while unloaded canopy springs upward;
    3) `0.82..1.68s`: Unmistakable gullet swallow (`trunk_upper -> trunk_mid sx=+0.044`) cascades glowing sap out into `giant_vine`;
    4) `1.31..2.10s`: Dry husks shed & boughs settle calmly into Overcharged power (`t=1.56..2.10s`)."""
    f = Frame()
    dur = 2.10
    _clear_all_vfx(f)
    f.extra["spring_mix"] = 0.0

    # Rock-steady ironwood trunk during sap siphon (subtle heavy wood swallow bulge, ZERO head wobble!)
    t_mid_r = key(t, (0.00, 0.0), (0.36, -0.65), (0.68, 0.50), (1.02, 0.75), (1.42, 0.25), (dur, 0.0))
    t_up_r = key(t, (0.00, 0.22), (0.38, -0.90), (0.70, 0.65), (1.00, 1.05), (1.42, 0.30), (dur, 0.0))
    inhale = window(t, 0.04, 0.34, 0.48, 0.72)
    gulp_up = pulse_bell(t / dur, 1.00 / dur, 0.105)
    gulp_mid = pulse_bell(t / dur, 1.24 / dur, 0.115)
    f.P.add("trunk_upper", r=t_up_r, sx=-0.004 * inhale + 0.012 * gulp_up, sy=0.006 * inhale - 0.006 * gulp_up)
    f.P.add("trunk_mid", r=t_mid_r, sx=-0.004 * inhale + 0.014 * gulp_mid, sy=0.006 * inhale - 0.006 * gulp_mid)

    # Restrained canopy lift & release as 4 heavy fruits wither into husks
    b_l = key(t, (0.00, 0.55), (0.36, -0.85), (0.72, -0.55), (1.08, -1.05), (1.48, 0.25), (dur, 0.0))
    b_t = key(t, (0.00, 0.45), (0.38, -1.15), (0.76, -0.75), (1.10, -1.35), (1.52, 0.32), (dur, 0.0))
    f.P.add("bough_left_base", r=b_l)
    f.P.add("bough_left_tip", r=b_t)
    f.P.add("bough_center", r=key(t, (0.00, 0.0), (0.36, -0.50), (0.88, 0.40), (1.36, -0.15), (dur, 0.0)))
    f.P.add("bough_right", r=key(t, (0.00, -0.20), (0.36, 0.55), (0.88, -0.40), (1.36, 0.15), (dur, 0.0)))
    _apply_companion_vines(
        f,
        t / dur,
        breeze=0.68,
        gust=key(t, (0.0, 0.0), (0.36, -1.6), (0.78, 1.4), (1.28, -0.8), (dur, 0.0)),
        zero_at_origin=True,
    )

    # Continuous smooth charge lift on giant_vine (zero piecewise step discontinuity!)
    v_base = _blend_vine_wave(VINE_IDLE_FRUITED, VINE_IDLE_OVERCHARGED, t, 0.20, 1.68, lag=0.024, ease_fn=smoother, drag_amp=0.14)
    charge_lift = window(t, 0.92, 1.24, 1.44, 1.82)
    v_charge = [charge_lift * lerp(-3.8, +1.8, (i / (N_VINE - 1)) ** 1.15) for i in range(N_VINE)]
    v_sip = _traveling_ripple(t, 0.44, amp=2.2, speed=15.0, freq=3.2, decay=4.0, reverse=True)
    v_surge = _traveling_ripple(t, 1.00, amp=3.2, speed=19.0, freq=3.2, decay=3.6, reverse=False)
    _apply_vine_angles(f, _add_angles(_add_angles(v_base, v_charge), _add_angles(v_sip, v_surge)))

    # Progressive trunk-inward -> tip-outward siphon drain & shriveling (all 4 dry husks by 1.04s):
    drain_specs = [
        (0.56, 0.68, 0.96, 1.40, -9.0),
        (0.50, 0.62, 0.90, 1.37, +8.0),
        (0.44, 0.56, 0.84, 1.34, -7.5),
        (0.38, 0.50, 0.78, 1.31, +8.5),
    ]
    f.extra.setdefault("slot_att", {})
    f_scales, f_alphas, f_glows = [], [], []
    for idx_f, (t_st, t_wt, t_dr, t_dp, d_tilt) in enumerate(drain_specs):
        fn = f"fruit_{idx_f + 1}"
        if t < t_wt:
            f.extra["slot_att"][fn] = fn
        elif t < t_dr:
            f.extra["slot_att"][fn] = f"{fn}_wilt"
        else:
            f.extra["slot_att"][fn] = f"{fn}_dry"

        u_wilt = smooth(seg(t, t_st, t_wt + 0.06))
        u_dry = smooth(seg(t, t_wt, t_dr + 0.04))
        u_drop = smooth(seg(t, t_dp, t_dp + 0.34))

        sc = lerp(1.00, 0.93, u_wilt) - 0.08 * u_dry - 0.04 * u_drop
        a_f = 1.0 - ease_in(seg(t, t_dp + 0.06, t_dp + 0.34))

        # Stronger suction pull UPWARD into the stem + shudder as juice empties out
        quiver_env = window(t, t_st - 0.04, t_wt, t_dr - 0.02, t_dr + 0.08)
        quiver_r = 4.5 * quiver_env * math.sin(TAU * 8.2 * (t - t_st) + idx_f * 1.3)
        quiver_y = 5.5 * quiver_env * (0.5 - 0.5 * math.cos(TAU * 6.5 * (t - t_st)))
        drop_y = -48.0 * ease_in(seg(t, t_dp, t_dp + 0.34))
        f.P.add(f"{fn}_b", y=quiver_y + drop_y, r=quiver_r + d_tilt * u_drop)

        pre_pulse = 0.28 + 0.68 * smooth(seg(t, 0.14, max(0.32, t_st + 0.04)))
        drain_dim = 1.0 - smooth(seg(t, t_st + 0.02, t_dr - 0.02))
        g_val = pre_pulse * drain_dim * (1.0 - smooth(seg(t, t_dr - 0.03, t_dr)))

        f_scales.append(sc)
        f_alphas.append(a_f)
        f_glows.append(g_val)

    _apply_fruits(f, f_scales, f_alphas, f_glows)

    f.extra["slot_rgba"]["bloom_mist"] = (1.0, 1.0, 1.0, 0.42 * window(t, 0.08, 0.26, 0.48, 0.78))

    # Brisk 6-frame gouache sap streams sucking up out of all 4 fruits -> down glowing trunk cracks
    ss_idx = int(max(0.0, t - 0.08) * 12.0) % 6
    f.extra["slot_att"]["sap_siphon_streams"] = f"ss_f{ss_idx}"
    a_ss = 0.98 * window(t, 0.12, 0.34, 1.10, 1.42)
    f.extra["slot_rgba"]["sap_siphon_streams"] = (1.0, 1.0, 1.0, a_ss)

    drain_in = smooth(seg(t, 0.34, 1.24))
    drink_peak = pulse_bell(t / dur, 1.30 / dur, 0.18)
    end_settle = smooth(seg(t, 1.50, dur))
    veins_a = lerp(0.22 + 0.66 * drain_in + 0.16 * drink_peak, 0.62, end_settle)
    absorb_a = lerp(0.08 + 0.58 * drain_in + 0.18 * drink_peak, 0.36, end_settle)
    f.extra["slot_rgba"]["trunk_veins_glow"] = (1.0, 1.0, 1.0, clamp(veins_a))
    f.extra["slot_rgba"]["trunk_absorb_glow"] = (1.0, 1.0, 1.0, clamp(absorb_a))
    f.extra["slot_rgba"]["vine_sap_glow"] = (1.0, 1.0, 1.0, clamp(0.56 * smooth(seg(t, 0.90, 1.48)) * (1.0 - 0.18 * end_settle)))
    return f


def _ease_mode(u: float, mode: str) -> float:
    u = clamp(u)
    if mode == "smooth":
        return smooth(u)
    if mode == "smoother":
        return smoother(u)
    if mode == "in_quad":
        return u * u
    if mode == "in_cubic":
        return u ** 2.6
    if mode == "out_quad":
        return 1.0 - (1.0 - u) * (1.0 - u)
    if mode == "out_cubic":
        return 1.0 - (1.0 - u) ** 3
    if mode == "snap_slam":
        # Non-zero entry slope (~0.62) merges smoothly from DROP without any mid-air stall, hitting top speed at floor impact!
        return 0.62 * u + 0.38 * (u ** 2.4)
    return u


def _ease_key(t: float, points_eased: list[tuple[float, float, str]]) -> float:
    if t <= points_eased[0][0]:
        return points_eased[0][1]
    for k in range(len(points_eased) - 1):
        t0, v0, _ = points_eased[k]
        t1, v1, mode = points_eased[k + 1]
        if t <= t1:
            return lerp(v0, v1, _ease_mode((t - t0) / max(1e-6, t1 - t0), mode))
    return points_eased[-1][1]


def _eval_cascaded_vine(
    keyframes: list[tuple[float, list[float], str]],
    t: float,
    dur: float,
    lag_fn,
    ripple_fn=None,
) -> list[float]:
    """Continuous C1 multi-bone whip cascade: eliminates piecewise slope breaks and guarantees exact floor landing."""
    start_w = min(0.14, dur * 0.11)
    end_w = min(0.22, dur * 0.16)
    edge_env = smooth(seg(t, 0.0, start_w)) * (1.0 - smooth(seg(t, dur - end_w, dur)))
    out: list[float] = []
    t_min, t_max = keyframes[0][0], keyframes[-1][0]
    for i in range(N_VINE):
        u = i / (N_VINE - 1)
        t_q = clamp(t - lag_fn(t, u) * edge_env, t_min, t_max)
        ang = keyframes[-1][1][i]
        if t_q <= t_min:
            ang = keyframes[0][1][i]
        elif t_q < t_max:
            for k in range(len(keyframes) - 1):
                t0, p0, _ = keyframes[k]
                t1, p1, mode = keyframes[k + 1]
                if t0 <= t_q <= t1:
                    w = _ease_mode((t_q - t0) / max(1e-6, t1 - t0), mode)
                    ang = p0[i] + (p1[i] - p0[i]) * w
                    break
        if ripple_fn is not None:
            ang += ripple_fn(t, u) * edge_env
        out.append(ang)
    return out


def _apply_vine_slam_shared(
    f: Frame,
    t: float,
    dur: float,
    *,
    t_gather: float,
    t_wind: float,
    t_wind2: float,
    t_drop: float,
    t_hit: float,
    t_hold: float,
    t_peel: float,
    t_over: float,
    keyframes: list[tuple[float, list[float], str]],
    lag_fn,
    ripple_fn,
    t_mid_points: list[tuple[float, float, str]],
    t_up_points: list[tuple[float, float, str]],
    pwr: float = 1.0,
) -> None:
    """V22 Grounded Ironwood Anchor + Pure-Rotational C2 Whip-Transmission Slam."""
    f.extra["spring_mix"] = 0.0

    # Zero anisotropic per-bone scaling on VINE_BONES[0..10] -> clean cylindrical braid silhouette through full whip!
    v_ang = _eval_cascaded_vine(keyframes, t, dur, lag_fn, ripple_fn)
    _apply_vine_angles(f, v_ang)

    jaw = 0.70 * pwr * window(t, t_gather + 0.08, t_wind2 - 0.02, t_hit - 0.08, t_hit - 0.02) - 0.75 * pwr * window(t, t_hit - 0.02, t_hit + 0.002, t_hold - 0.04, t_hold + 0.10)
    stretch = 0.55 * pwr * window(t, t_drop - 0.01, t_hit - 0.002, t_hit + 0.03, t_hit + 0.13)
    _jaw_articulate(f, open_amt=jaw, stretch_amt=stretch)

    # Colossal ancient ironwood braces steadily (`<= 3.6 deg` combined trunk lean, damped low thud, zero 16Hz wobble!)
    imp_sq = window(t, t_hit - 0.018, t_hit + 0.002, t_hit + 0.055, t_hold + 0.05)
    hit_decay = 1.0 - smooth(seg(t, t_hold + 0.10, t_over + 0.04))
    t_mid_r = _ease_key(t, t_mid_points)
    t_up_r = _ease_key(t, t_up_points) + shake(t, t_hit, 0.35 * pwr, freq=7.5, decay=11.0) * hit_decay
    f.P.add("trunk_mid", r=t_mid_r, sx=0.005 * pwr * imp_sq, sy=-0.007 * pwr * imp_sq)
    f.P.add("trunk_upper", r=t_up_r, sx=0.005 * pwr * imp_sq, sy=-0.007 * pwr * imp_sq)

    # Restrained canopy boughs keep high dignified silhouette (`<= 2.0 deg` tip dip, soft damped settle)
    b_base_lag = t_hit + 0.030
    b_tip_lag = t_hit + 0.060
    f.P.add("bough_left_base", r=key(t, (0.0, 0.0), (t_gather, 0.35 * pwr), (t_wind, -1.0 * pwr), (t_wind2, -1.0 * pwr), (b_base_lag, 1.35 * pwr), (t_peel - 0.08, -0.25 * pwr), (dur, 0.0)) + shake(t, t_hit + 0.02, 0.35 * pwr, freq=6.0, decay=9.0) * hit_decay)
    f.P.add("bough_left_tip", r=key(t, (0.0, 0.0), (t_gather + 0.01, 0.45 * pwr), (t_wind + 0.02, -1.35 * pwr), (t_wind2 + 0.02, -1.35 * pwr), (b_tip_lag, 1.75 * pwr), (t_peel - 0.06, -0.35 * pwr), (dur, 0.0)) + shake(t, t_hit + 0.03, 0.48 * pwr, freq=5.5, decay=8.5) * hit_decay)
    f.P.add("bough_center", r=key(t, (0.0, 0.0), (t_wind, -0.65 * pwr), (b_base_lag, 0.90 * pwr), (dur, 0.0)) + shake(t, t_hit + 0.02, 0.25 * pwr, freq=6.5, decay=9.5) * hit_decay)
    f.P.add("bough_right", r=key(t, (0.0, 0.0), (t_wind, 0.60 * pwr), (b_base_lag, -0.80 * pwr), (dur, 0.0)) + shake(t, t_hit + 0.02, 0.22 * pwr, freq=6.5, decay=9.5) * hit_decay)
    _apply_companion_vines(
        f,
        t / dur,
        breeze=0.66,
        gust=key(t, (0.0, 0.0), (t_wind + 0.01, -1.8 * pwr), (b_tip_lag, 3.0 * pwr), (t_peel - 0.06, -0.8 * pwr), (dur, 0.0)) + shake(t, t_hit + 0.02, 1.1 * pwr, freq=6.5, decay=7.5) * hit_decay,
        zero_at_origin=True,
    )

    # Align ground fracture crater & stone splinters directly beneath the impacting floral bud (`x=+20, y=+4`)!
    u_sw = clamp(seg(t, t_hit - 0.006, t_hold + 0.21)) ** 0.38
    a_sw = window(t, t_hit - 0.006, t_hit, t_hold, t_hold + 0.22)
    f.P.add("slam_shock_b", x=20.0, y=4.0, sx=lerp(0.96, 1.56 * pwr, u_sw) - 1.0, sy=lerp(0.86, 1.24 * pwr, u_sw) - 1.0)
    f.extra["slot_rgba"]["slam_shockwave"] = (1.0, 1.0, 1.0, a_sw)

    u_db = clamp(seg(t, t_hit - 0.006, t_hold + 0.23))
    a_db = window(t, t_hit - 0.006, t_hit, t_hold + 0.02, t_hold + 0.23)
    db_y = -2.0 + (48.0 * pwr) * (4.0 * u_db * (1.0 - u_db)) - (10.0 * pwr) * u_db if u_db > 0.0 else -2.0
    f.P.add("slam_debris_b", x=20.0, y=db_y, s=lerp(0.78, 1.32 * pwr, u_db ** 0.55) - 1.0)
    f.extra["slot_rgba"]["slam_debris"] = (1.0, 1.0, 1.0, a_db * 0.98)


def attack_vine(t: float) -> Frame:
    """T1 `VINE_SWEEP_MOVE` -> `巨藤砸地 / Vine Slam` (1.35s, exact floor impact @ 0.620s) — V22 Smooth Whip + Steady Tree."""
    f = Frame()
    dur = 1.35
    _clear_all_vfx(f)
    kf_t1 = [
        (0.00, VINE_IDLE, "smooth"),
        (0.13, VINE_GATHER_V21, "out_quad"),
        (0.38, VINE_WIND_T1, "out_cubic"),
        (0.455, VINE_WIND2_T1, "smooth"),
        (0.562, VINE_DROP_T1, "in_cubic"),
        (0.620, VINE_GROUND_HIT_T1, "snap_slam"),
        (0.770, VINE_HOLD_T1, "smooth"),
        (1.040, VINE_PEEL_T1, "out_quad"),
        (1.200, VINE_OVER_T1, "out_cubic"),
        (1.350, VINE_IDLE, "smoother"),
    ]

    def lag_t1(tt: float, u: float) -> float:
        # Smooth monotonic C1 delay: ramps in after gather, releases over 0.165s downstroke (max dt_q/dt <= 1.6x)
        up_env = smooth(seg(tt, 0.13, 0.34))
        rel_env = 1.0 - smoother(seg(tt, 0.455, 0.620))
        peel_w = 0.088 * smooth(seg(tt, 0.77, 0.96)) * (1.0 - smooth(seg(tt, 1.12, 1.28)))
        return (0.072 * up_env * rel_env + peel_w) * (u ** 1.15)

    _apply_vine_slam_shared(
        f,
        t,
        dur,
        t_gather=0.13,
        t_wind=0.38,
        t_wind2=0.455,
        t_drop=0.562,
        t_hit=0.620,
        t_hold=0.770,
        t_peel=1.040,
        t_over=1.200,
        keyframes=kf_t1,
        lag_fn=lag_t1,
        ripple_fn=None,
        t_mid_points=[
            (0.0, 0.0, "smooth"), (0.12, 0.40, "out_quad"), (0.39, -0.95, "out_cubic"), (0.455, -0.95, "smooth"),
            (0.592, 0.95, "in_cubic"), (0.620, 1.15, "out_quad"), (0.770, 1.05, "smooth"), (1.04, 0.25, "out_quad"), (dur, 0.0, "smoother"),
        ],
        t_up_points=[
            (0.0, 0.0, "smooth"), (0.12, 0.55, "out_quad"), (0.40, -1.35, "out_cubic"), (0.455, -1.35, "smooth"),
            (0.592, 1.35, "in_cubic"), (0.620, 1.65, "out_quad"), (0.770, 1.48, "smooth"), (1.06, 0.35, "out_quad"), (dur, 0.0, "smoother"),
        ],
        pwr=1.0,
    )

    ember = 0.14 + 0.44 * window(t, 0.18, 0.58, 0.74, 1.12)
    f.extra["slot_rgba"]["trunk_veins_glow"] = (1.0, 1.0, 1.0, ember)
    f.extra["slot_rgba"]["trunk_absorb_glow"] = (1.0, 1.0, 1.0, ember * 0.48)
    return f


def attack_heavy_slam(t: float) -> Frame:
    """Turn 4 (`OVERDRIVE_SLAM_MOVE`, 1.70s, burrow @ 0.480s -> subterranean travel -> 3-vine upward impale @ 0.820s).
    - Right-side Overcharged vine coils vertically above entry pit and plunges STRAIGHT DOWN into forest dirt (`entry_clip` ground mask).
    - Heaving earth fissure races right-to-left (`burrow_0..3` sequential mound wave), erupting into X-crossed thorny spears
      beneath 1P (`emerge_clip` ground mask) before smoothly retracting back into `idle_loop`."""
    f = Frame()
    dur = 1.70
    _clear_all_vfx(f)
    f.extra["spring_mix"] = 0.0
    f.extra.setdefault("slot_att", {})

    kf_t4 = [
        (0.000, VINE_IDLE_OVERCHARGED, "smooth"),
        (0.145, VINE_GATHER_V21, "out_quad"),
        (0.265, VINE_PLUNGE_COIL_T4, "smooth"),
        (0.355, VINE_PLUNGE_AIM_T4, "out_cubic"),
        (0.410, VINE_PLUNGE_AIM_T4, "smooth"),
        (0.480, VINE_PLUNGE_PIERCE_T4, "snap_slam"),
        (0.560, VINE_PLUNGE_HOLD_T4, "out_quad"),
        (0.980, VINE_PLUNGE_HOLD_T4, "smooth"),
        (1.240, VINE_PLUNGE_EXTRACT_T4, "out_cubic"),
        (1.440, VINE_PLUNGE_RECOVER_T4, "out_quad"),
        (1.700, VINE_IDLE, "smoother"),
    ]

    def lag_t4(tt: float, u: float) -> float:
        lift_w = 0.048 * smooth(seg(tt, 0.10, 0.28)) * (1.0 - smoother(seg(tt, 0.34, 0.48)))
        pull_w = 0.056 * smooth(seg(tt, 0.98, 1.18)) * (1.0 - smooth(seg(tt, 1.38, 1.62)))
        return (lift_w + pull_w) * (u ** 1.1)

    v_ang = _eval_cascaded_vine(kf_t4, t, dur, lag_t4, None)
    # Subtle underground driving quiver while sap surges horizontally through buried root (`0.52..0.94s`)
    quiv = window(t, 0.50, 0.58, 0.86, 0.98) * 1.4 * math.sin(TAU * 11.0 * t)
    v_ang = [v_ang[i] + quiv * (0.25 if i < 6 else 0.05) for i in range(N_VINE)]
    _apply_vine_angles(f, v_ang)

    # Enable ground-slice clipping slots ONLY over active burrow/emerge intervals so idle transitions stay 100% unclipped
    if 0.36 <= t <= 1.38:
        f.extra["slot_att"]["entry_clip"] = "entry_clip"
    if 0.68 <= t <= 1.38:
        f.extra["slot_att"]["emerge_back_clip"] = "emerge_back_clip"
    if 0.72 <= t <= 1.36:
        f.extra["slot_att"]["emerge_front_clip"] = "emerge_front_clip"

    # Grounded stoic ancient ironwood stance: heavy plunge brace @ 0.48s, subterranean heave tremor @ 0.82s
    hit_decay_p = 1.0 - smooth(seg(t, 0.54, 0.82))
    hit_decay_e = 1.0 - smooth(seg(t, 0.90, 1.24))
    t_mid_r = _ease_key(t, [
        (0.0, 0.0, "smooth"), (0.14, 0.45, "out_quad"), (0.35, -1.25, "out_cubic"),
        (0.48, 1.15, "in_cubic"), (0.58, 1.05, "smooth"), (0.82, 1.45, "out_quad"),
        (1.06, 0.85, "smooth"), (1.36, 0.15, "out_quad"), (dur, 0.0, "smoother"),
    ])
    t_up_r = _ease_key(t, [
        (0.0, 0.0, "smooth"), (0.14, 0.65, "out_quad"), (0.35, -1.70, "out_cubic"),
        (0.48, 1.55, "in_cubic"), (0.58, 1.40, "smooth"), (0.82, 1.95, "out_quad"),
        (1.06, 1.10, "smooth"), (1.38, 0.20, "out_quad"), (dur, 0.0, "smoother"),
    ]) + shake(t, 0.48, 0.32, freq=8.5, decay=11.0) * hit_decay_p + shake(t, 0.82, 0.42, freq=7.5, decay=9.5) * hit_decay_e
    sq_p = window(t, 0.46, 0.48, 0.53, 0.64)
    sq_e = window(t, 0.80, 0.82, 0.89, 1.02)
    f.P.add("trunk_mid", r=t_mid_r, sx=0.005 * sq_p + 0.006 * sq_e, sy=-0.007 * sq_p - 0.008 * sq_e)
    f.P.add("trunk_upper", r=t_up_r, sx=0.005 * sq_p + 0.006 * sq_e, sy=-0.007 * sq_p - 0.008 * sq_e)

    b_shake = shake(t, 0.48, 0.30, freq=6.0, decay=9.0) * hit_decay_p + shake(t, 0.82, 0.45, freq=5.5, decay=8.5) * hit_decay_e
    f.P.add("bough_left_base", r=key(t, (0.0, 0.0), (0.14, 0.35), (0.35, -1.05), (0.50, 1.10), (0.84, 1.40), (1.34, -0.25), (dur, 0.0)) + b_shake)
    f.P.add("bough_left_tip", r=key(t, (0.0, 0.0), (0.15, 0.45), (0.37, -1.40), (0.53, 1.45), (0.86, 1.85), (1.36, -0.35), (dur, 0.0)) + 1.25 * b_shake)
    f.P.add("bough_center", r=key(t, (0.0, 0.0), (0.35, -0.65), (0.50, 0.70), (0.84, 0.95), (dur, 0.0)) + 0.7 * b_shake)
    f.P.add("bough_right", r=key(t, (0.0, 0.0), (0.35, 0.55), (0.50, -0.60), (0.84, -0.80), (dur, 0.0)) - 0.6 * b_shake)
    _apply_companion_vines(
        f,
        t / dur,
        breeze=0.66,
        gust=key(t, (0.0, 0.0), (0.35, -1.9), (0.52, 2.3), (0.86, 2.9), (1.30, -0.8), (dur, 0.0)) + 2.4 * b_shake,
        zero_at_origin=True,
    )

    # 1) Right-side entry burrow crater & focused soil spray (`t = 0.46..1.38s`)
    u_ent = clamp(seg(t, 0.465, 0.53))
    a_ent = window(t, 0.465, 0.485, 1.20, 1.44)
    sc_ent = lerp(0.75, 1.02, ease_out(u_ent)) * lerp(1.00, 0.78, smooth(seg(t, 1.24, 1.44)))
    f.P.add("entry_crater_b", s=sc_ent - 1.0)
    f.extra["slot_rgba"]["entry_crater_back"] = (1.0, 1.0, 1.0, a_ent)
    f.extra["slot_rgba"]["entry_crater_front"] = (1.0, 1.0, 1.0, a_ent)

    u_edb = clamp(seg(t, 0.475, 0.76))
    a_edb = window(t, 0.475, 0.490, 0.56, 0.76)
    f.P.add("entry_debris_b", y=42.0 * (4.0 * u_edb * (1.0 - u_edb)) if u_edb > 0 else 0.0, s=lerp(0.74, 1.26, u_edb ** 0.55) - 1.0)
    f.extra["slot_rgba"]["entry_debris"] = (1.0, 1.0, 1.0, a_edb)

    # 2) Subterranean earth fissure & sequential dirt mound heave (`right -> left`, `0.48..0.98s`)
    a_tr = window(t, 0.485, 0.54, 0.90, 1.18)
    f.extra["slot_rgba"]["burrow_trail"] = (1.0, 1.0, 1.0, a_tr)
    for bk, t_peak in enumerate((0.525, 0.585, 0.645, 0.705)):
        pulse = math.exp(-((t - t_peak) / 0.068) ** 2) if t >= 0.48 else 0.0
        settled = 0.28 * smooth(seg(t, t_peak - 0.02, t_peak + 0.05)) * (1.0 - smooth(seg(t, 0.92, 1.18)))
        f.P.add(f"burrow_{bk}", y=18.0 * pulse, sx=0.06 * pulse, sy=0.38 * pulse + 0.08 * settled)

    # 3) Left-side 1P 4 independent upward thorny-vine ambush eruptions (back/front rows with own turf slits, exact hit @ 0.820s!)
    a_sb = window(t, 0.688, 0.742, 1.240, 1.440)
    sc_sb = lerp(0.72, 1.05, ease_out(seg(t, 0.688, 0.77))) * lerp(1.00, 0.78, smooth(seg(t, 1.24, 1.44)))
    f.P.add("emerge_slit_back_pos", s=sc_sb - 1.0)
    f.extra["slot_rgba"]["emerge_slit_back_b"] = (1.0, 1.0, 1.0, a_sb)
    f.extra["slot_rgba"]["emerge_slit_back_f"] = (1.0, 1.0, 1.0, a_sb)

    a_sf = window(t, 0.735, 0.788, 1.220, 1.420)
    sc_sf = lerp(0.72, 1.05, ease_out(seg(t, 0.735, 0.82))) * lerp(1.00, 0.78, smooth(seg(t, 1.22, 1.42)))
    f.P.add("emerge_slit_front_pos", s=sc_sf - 1.0)
    f.extra["slot_rgba"]["emerge_slit_front_b"] = (1.0, 1.0, 1.0, a_sf)
    f.extra["slot_rgba"]["emerge_slit_front_f"] = (1.0, 1.0, 1.0, a_sf)

    # Helper evaluating vertical stab `0 -> peak -> hold -> rapid burrow retract`
    def _thrust_y(t_start: float, t_hit: float, t_ret0: float, t_ret1: float, depth: float, ov_y: float) -> float:
        if t <= t_start or t >= t_ret1:
            return -depth
        if t < t_hit:
            return lerp(-depth, ov_y, ease_out((t - t_start) / (t_hit - t_start)))
        if t < t_hit + 0.065:
            return lerp(ov_y, 0.0, smooth((t - t_hit) / 0.065))
        if t < t_ret0:
            return 0.0
        return lerp(0.0, -depth, ease_in((t - t_ret0) / (t_ret1 - t_ret0)))

    # 4 independent vines bursting staggered out of their own separated ground slits (ZERO trident symmetry!)
    vine_specs = (
        # idx, t_start, t_hit, t_ret0, t_ret1, depth, ov_y, whip_amp, freq, sign_bend
        (1, 0.700, 0.805, 1.040, 1.280, 232.0, 14.0, 4.8, 5.4, -1.0),
        (2, 0.750, 0.840, 1.055, 1.305, 218.0, 14.0, 4.4, 5.8, 1.0),
        (3, 0.725, 0.820, 1.080, 1.335, 286.0, 18.0, 5.2, 5.0, -1.0),
        (4, 0.775, 0.855, 1.015, 1.255, 192.0, 12.0, 4.2, 6.2, 1.0),
    )
    flash_sap = 0.56 + 0.44 * pulse_bell(t / dur, 0.825 / dur, 0.09)
    for vk, t_s, t_h, t_r0, t_r1, depth, ov_y, w_amp, w_freq, sgn in vine_specs:
        yv = _thrust_y(t_s, t_h, t_r0, t_r1, depth, ov_y)
        f.P.add(f"ev{vk}_0", y=yv)
        snap = shake(t, t_h, sgn * w_amp, freq=w_freq, decay=8.4)
        lean = sgn * 2.2 * window(t, t_s, t_h, t_r0, t_r1)
        f.P.add(f"ev{vk}_1", r=snap * 0.65 + lean * 0.55)
        f.P.add(f"ev{vk}_2", r=snap + lean)
        av = window(t, t_s - 0.005, t_s + 0.015, t_r1 - 0.025, t_r1)
        f.extra["slot_rgba"][f"emerge_vine_{vk}"] = (1.0, 1.0, 1.0, av)
        f.extra["slot_rgba"][f"emerge_sap_{vk}"] = (1.0, 1.0, 1.0, clamp(av * flash_sap))

    u_mdb = clamp(seg(t, 0.765, 1.10))
    a_mdb = window(t, 0.765, 0.790, 0.89, 1.10)
    f.P.add("emerge_debris_b", y=56.0 * (4.0 * u_mdb * (1.0 - u_mdb)) if u_mdb > 0 else 0.0, s=lerp(0.74, 1.30, u_mdb ** 0.55) - 1.0)
    f.extra["slot_rgba"]["emerge_debris"] = (1.0, 1.0, 1.0, a_mdb)

    oc = 1.0 - smooth(seg(t, 1.02, 1.62))
    sap_pulse = 0.56 + 0.34 * math.sin(TAU * 1.6 * t) + 0.16 * pulse_bell(t / dur, 0.48 / dur, 0.08)
    f.extra["slot_rgba"]["trunk_veins_glow"] = (1.0, 1.0, 1.0, clamp(0.14 + 0.72 * oc))
    f.extra["slot_rgba"]["trunk_absorb_glow"] = (1.0, 1.0, 1.0, clamp(0.08 + 0.56 * oc))
    f.extra["slot_rgba"]["vine_sap_glow"] = (1.0, 1.0, 1.0, clamp(sap_pulse * oc))
    return f


def _hurt(t: float, fruited: bool = False, overcharged: bool = False) -> Frame:
    """Weighty ironwood blow absorption (0.55s): solid heavy ironwood flinch without wild trunk swing."""
    f = Frame()
    dur = 0.55
    _clear_all_vfx(f)
    f.extra["spring_mix"] = 0.0

    fl = window(t, 0.0, 0.08, 0.16, 0.50)
    reb = key(t, (0.0, 0.0), (0.08, 1.0), (0.28, -0.30), (0.44, 0.06), (dur, 0.0))
    wood_ring = shake(t, 0.02, 0.42, freq=6.8, decay=10.5) * (1.0 - smooth(seg(t, 0.30, 0.48)))

    if fruited:
        _apply_fruited_bough_weight(f, 1.0)

    # Heavy stoic trunk recoil (`-1.5° / -2.05°`) + minimal ironwood compression (`sy=-0.008`)
    f.P.add("trunk_mid", r=-1.50 * reb + wood_ring * 0.60, sx=0.006 * fl, sy=-0.008 * fl)
    f.P.add("trunk_upper", r=-2.05 * reb + wood_ring, sx=0.006 * fl, sy=-0.009 * fl)

    # Restrained canopy boughs settle smoothly opposite the recoil
    bough_whip = key(t, (0.0, 0.0), (0.09, 1.0), (0.27, -0.60), (0.44, 0.12), (dur, 0.0))
    f.P.add("bough_left_base", r=1.35 * bough_whip - 0.35 * wood_ring)
    f.P.add("bough_left_tip", r=1.80 * bough_whip - 0.45 * wood_ring)
    f.P.add("bough_center", r=0.95 * bough_whip)
    f.P.add("bough_right", r=-0.90 * bough_whip)
    _apply_companion_vines(f, t / dur, breeze=0.62, gust=2.4 * bough_whip + wood_ring * 0.7, zero_at_origin=True)

    base = VINE_IDLE_OVERCHARGED if overcharged else (VINE_IDLE_FRUITED if fruited else VINE_IDLE)
    jolt = _traveling_ripple(t, 0.01, amp=-3.2, speed=26.0, freq=4.0, decay=7.5, reverse=False)
    recoil_root = [base[i] - lerp(3.4, 1.2, i / (N_VINE - 1)) * reb for i in range(N_VINE)]
    _apply_vine_angles(f, _add_angles(recoil_root, jolt))

    f.tint = (1.0, 1.0 - 0.28 * fl, 1.0 - 0.28 * fl, 1.0)
    if fruited:
        # Visible staggered pendulum swing on all 4 hanging fruits (`±11.5°`) under bough impact
        p_env = window(t, 0.02, 0.08, 0.22, 0.50)
        for idx_fr in range(4):
            ang_fr = 11.5 * p_env * math.sin(TAU * 3.8 * t - idx_fr * 0.55)
            f.P.add(f"fruit_{idx_fr + 1}_b", r=ang_fr)
        _apply_fruits(f, [1.0] * 4, [1.0] * 4, [0.36] * 4)
    if overcharged:
        f.extra["slot_rgba"]["trunk_veins_glow"] = (1.0, 1.0, 1.0, 0.70)
        f.extra["slot_rgba"]["trunk_absorb_glow"] = (1.0, 1.0, 1.0, 0.44)
        f.extra["slot_rgba"]["vine_sap_glow"] = (1.0, 1.0, 1.0, 0.52)
    else:
        f.extra["slot_rgba"]["trunk_veins_glow"] = (1.0, 1.0, 1.0, 0.18)
    return f


def hurt(t: float) -> Frame:
    return _hurt(t, fruited=False, overcharged=False)


def hurt_fruited(t: float) -> Frame:
    return _hurt(t, fruited=True, overcharged=False)


def hurt_overcharged(t: float) -> Frame:
    return _hurt(t, fruited=False, overcharged=True)


def die(t: float) -> Frame:
    """Grounded Ancient Ironwood Death Collapse (1.50s): Roots stay planted on floor while trunk slumps heavy,
    boughs droop conspicuously as dead wood, sap blows out & dies dark, and giant vine collapses limp onto cobblestones (`y=711`)."""
    f = Frame()
    dur = 1.50
    _clear_all_vfx(f)

    f.extra["spring_mix"] = 0.0

    u_fall = ease_in(seg(t, 0.26, 1.14))

    # Bedrock roots stay planted on cobblestones (`trunk_base` settles lightly without tilt or buzz); controlled heavy ironwood timber slump
    f.P.add("trunk_base", y=-2.0 * u_fall, r=0.0)
    f.P.add(
        "trunk_mid",
        r=key(t, (0.0, 0.0), (0.24, -0.55), (1.08, 2.55), (dur, 2.60)),
        sx=0.008 * u_fall,
        sy=-0.012 * u_fall,
    )
    f.P.add(
        "trunk_upper",
        r=key(t, (0.0, 0.0), (0.24, -0.75), (1.12, 3.55), (dur, 3.60)),
        sx=0.009 * u_fall,
        sy=-0.014 * u_fall,
    )

    # Clear dead-timber canopy sag without wild whip or seam shear
    f.P.add("bough_left_base", r=5.2 * u_fall)
    f.P.add("bough_left_tip", r=6.4 * u_fall)
    f.P.add("bough_center", r=4.0 * u_fall)
    f.P.add("bough_right", r=-4.2 * u_fall)
    _apply_companion_vines(
        f,
        t / dur,
        breeze=lerp(0.55, 0.06, u_fall),
        gust=0.0,
        droop_bias=-6.5 * u_fall,
        rest_scale=1.0 - 0.35 * u_fall,
        zero_at_origin=True,
    )

    spasm = _traveling_ripple(t, 0.02, amp=3.2, speed=24.0, freq=4.5, decay=5.5, reverse=False)
    collapse = _blend_vine_wave(VINE_IDLE, VINE_DIE_SLUMP, t, 0.24, 0.96, lag=0.018, ease_fn=ease_in, drag_amp=0.16)
    _apply_vine_angles(f, _add_angles(collapse, spasm))

    flare = window(t, 0.04, 0.22, 0.42, 0.72)
    u_burst = seg(t, 0.20, 0.82)
    f.extra.setdefault("slot_att", {})["juice_burst_core"] = f"jb_f{min(5, int(u_burst * 6.0))}"
    f.P.add("juice_burst_b", s=lerp(0.84, 1.24, ease_out(u_burst)) - 1.0)
    f.extra["slot_rgba"]["juice_burst_core"] = (1.0, 1.0, 1.0, window(t, 0.18, 0.24, 0.56, 0.78) * 0.82)
    f.extra["slot_rgba"]["trunk_veins_glow"] = (1.0, 1.0, 1.0, flare * 0.76)
    f.extra["slot_rgba"]["trunk_absorb_glow"] = (1.0, 1.0, 1.0, flare * 0.62)

    darken = smooth(seg(t, 0.36, 1.08))
    fade = 1.0 - smooth(seg(t, 1.06, 1.48))
    f.tint = (1.0 - 0.42 * darken, 1.0 - 0.46 * darken, 1.0 - 0.42 * darken, fade)
    return f


FUNCS = {
    "idle_loop": idle_loop,
    "idle_fruited_loop": idle_fruited_loop,
    "idle_overcharged_loop": idle_overcharged_loop,
    "fruit_bloom": fruit_bloom,
    "crush_absorb": crush_absorb,
    "attack_vine": attack_vine,
    "attack_heavy_slam": attack_heavy_slam,
    "hurt": hurt,
    "hurt_fruited": hurt_fruited,
    "hurt_overcharged": hurt_overcharged,
    "die": die,
    "attack": attack_vine,
    "cast": fruit_bloom,
    "power_up": fruit_bloom,
    "summon": crush_absorb,
    "revive": idle_loop,
}
