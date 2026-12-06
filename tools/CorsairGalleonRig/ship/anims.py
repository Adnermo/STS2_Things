"""12 production-grade V3 Spine 4.2 (4.2.43) animations for corsair_galleon (铁帆海盗船 / Ironclad Corsair).

Coordinate conventions (Spine world px at native 1:1 scale ~745 x 434 opaque, 442 px canvas height):
  +X = RIGHT (toward bow/prow)
  +Y = UP (skyward)
  +rot (CCW):
    - Hull / horizontal bowsprit: +rot lifts BOW UP & dips STERN DOWN
    - Vertical masts (+Y):        +rot leans masthead LEFT (sternward), -rot leans RIGHT (bowward)
    - Leftward pennants (-X):     +rot dips tail DOWN, -rot lifts tail UP
    - Hanging pendulums (-Y):     +rot swings weight RIGHT (bowward), -rot swings LEFT (sternward)

V3 Anti-Goofy & Cinematic Weighty Biomechanical Overhaul:
1. `die` (1.85s): Real 3-stage Titanic-style submersion — Stage 1 (0.00..0.46s) keel crack with
   foremast breaking forward (-36 deg) & aftmast snapping backward (+30 deg) + 4 asynchronous
   tumbling planks + dark boiler smoke; Stage 2 (0.46..1.45s) heavy bow-up pitch (+24..+27.5 deg)
   with GENUINE downward submersion (hull_y -> -268..-288 px below waterline, cleanly occluded by
   ThingsCorsairSillOccluder in-game!); Stage 3 short-lived (0.40..0.42s) asymmetric evolving spray
   plumes & rising flooded-boiler steam settling to alpha=0.0000 (ZERO frozen scallop crowns!).
2. `attack` & `attack_rapid`: Run-out anticipation (0..0.22s, all 3 bronze barrels slide +5px OUT
   while hull heels back) -> staggered volley with hard inward barrel recoil (-12px muzzle slam),
   distinct weighty per-shot hull recoil roll + brief mast whip, directional angular gouache muzzle
   blast, and dual-layer lineless billowing gunsmoke clouds drifting organically aft on the breeze
   (ZERO hollow circle outline rings!).
3. `idle_loop` (3.20s): True elliptical ocean swell — exact 90-deg (0.80s) phase lag between vertical
   heave and angular pitch, 0.19..0.21s flexible timber whip lag on both masts, continuous traveling
   wind waves across all 4 sails + 3-bone pennants, gravity pendulum lag on stern lantern & pulleys,
   and smooth translucent trough mist (ZERO seesaw, ZERO blinking bow-spray stickers!).
4. `stun_enter`, `idle_reeling`, `stun_recover`, `summon`, `cast`, `power_up`, `hurt`: Heavy cable-snap
   heel (+11.5 deg) + opposing mast snap; visibly slack/luffing sails & irregular dark soot coughs
   in `idle_reeling`; crisp broken-arc brass whistle + steam vents + taut spinning pulleys in
   `summon`/`power_up`; clean ship-only impact shudder in `hurt` (ZERO pink sea foam!).
"""
from __future__ import annotations

import math
import rigdef as R
from rigutil import (
    Frame,
    Pose,
    TAU,
    blend_frames,
    bump,
    clamp,
    ease,
    ease_in,
    ease_out,
    ease_smoother,
    hold,
    key,
    kick_win,
    lerp,
    pkey,
    pulse_sharp,
    seg,
)

ANIMS: dict[str, tuple[float, bool]] = {
    'idle_loop':    (3.20, True),
    'attack':       (1.30, False),
    'attack_rapid': (1.55, False),
    'summon':       (1.20, False),
    'stun_enter':   (0.78, False),
    'idle_reeling': (1.90, True),
    'stun_recover': (0.75, False),
    'hurt':         (0.48, False),
    'die':          (1.85, False),
    'cast':         (1.15, False),
    'power_up':     (1.00, False),
    'revive':       (1.10, False),
}

EVENTS: dict[str, list[tuple[str, float]]] = {
    'attack': [
        ('cannon_fire_1', 0.36),
        ('cannon_fire_2', 0.50),
        ('cannon_fire_3', 0.64),
    ],
    'attack_rapid': [
        ('cannon_fire_1', 0.25),
        ('cannon_fire_2', 0.37),
        ('cannon_fire_3', 0.49),
        ('cannon_fire_1', 0.77),
        ('cannon_fire_2', 0.89),
        ('cannon_fire_3', 1.01),
    ],
    'summon': [
        ('summon_horn', 0.36),
    ],
    'cast': [
        ('summon_horn', 0.34),
    ],
    'die': [
        ('sink_splash', 0.72),
    ],
}

HIDDEN = set(R.HIDDEN_AT_REST)
ALL_SHIP_SLOTS = (
    R.SHIP_SLOTS_STERN
    + R.SHIP_SLOTS_HULL
    + R.SHIP_SLOTS_AFT
    + R.SHIP_SLOTS_FORE
)


# ─────────────────────────────────────────────────────────────────────────────
# Reusable Physical Sub-Solvers
# ─────────────────────────────────────────────────────────────────────────────

def _swell_pitch(u: float) -> float:
    """C1-smooth asymmetric ocean swell pitch wave (bow lifts on approaching crest, dips in trough)."""
    return pkey(
        u % 1.0,
        (0.00,  2.40),
        (0.10,  3.50),   # bow lifts FIRST on oncoming wave face!
        (0.35,  0.10),   # leveling across crest peak (heave peaks HERE, 90 deg later!)
        (0.60, -2.90),   # bow dips heavy into wave trough!
        (0.85, -0.20),   # leveling in trough bottom (heave troughs HERE, 90 deg later!)
    )


def _swell_heave(u: float) -> float:
    """Vertical hull buoyancy heave strictly lagging pitch by EXACTLY 90 deg (0.25 cycle = 0.80s)!"""
    return pkey(
        (u - 0.25) % 1.0,
        (0.00,   7.8),
        (0.10,  11.4),   # hull crests high at u=0.35!
        (0.35,   0.3),
        (0.60,  -9.6),   # hull settles heavy in trough at u=0.85!
        (0.85,  -0.7),
    )


def _apply_slipstream_smoke(
    f: Frame,
    phase01: float,
    speed_x: float = 166.0,
    rise_y: float = 192.0,
    scale_base: float = 0.36,
    scale_grow: float = 0.88,
    max_alpha: float = 0.78,
    rgb: tuple[float, float, float] = (1.0, 1.0, 1.0),
    wobble_amp: float = 9.0,
    irregular: bool = False,
) -> None:
    """3 staggered lineless matte-gouache steam/soot billows rising cleanly UP-LEFT from funnel_top."""
    if not irregular:
        specs = [
            ('vfx_smoke_a', 'smoke_funnel_a', 0.000000, 1.00,  16.0, 1.00),
            ('vfx_smoke_b', 'smoke_funnel_b', 0.333333, 0.94, -14.0, 1.00),
            ('vfx_smoke_c', 'smoke_funnel_c', 0.666667, 1.08,  20.0, 1.00),
        ]
    else:
        # Irregular sputtering cough cadence (quick double-cough, heavy stall, ragged wheeze!)
        specs = [
            ('vfx_smoke_a', 'smoke_funnel_a', 0.04, 1.12,  24.0, 0.68),
            ('vfx_smoke_b', 'smoke_funnel_b', 0.21, 0.90, -22.0, 0.56),
            ('vfx_smoke_c', 'smoke_funnel_c', 0.63, 1.24,  28.0, 0.72),
        ]
    for bn, sn, off, smul, rot_span, active_span in specs:
        u_raw = (phase01 - off) % 1.0
        if irregular and u_raw >= active_span:
            f.rgba(sn, rgb[0], rgb[1], rgb[2], 0.0)
            continue
        u = u_raw / active_span if irregular else u_raw
        a_in = ease_out(seg(u, 0.0, 0.14))
        a_out = 1.0 - ease(seg(u, 0.54, 0.96))
        a = max_alpha * a_in * a_out
        dx = -speed_x * (0.04 * u + 0.96 * (u ** 2.05))
        dy = rise_y * (1.0 - (1.0 - u) ** 2.35) + math.sin(u * TAU * 1.5 + off * 6.0) * wobble_amp * u
        sc = (scale_base + scale_grow * (u ** 0.70)) * smul
        sx = sc * (1.0 + 0.20 * u)
        sy = sc * (1.0 - 0.06 * u)
        rot = rot_span * (u - 0.32) + 7.0 * math.sin(u * TAU + off * 4.0)
        f.P.add(bn, r=rot, x=dx, y=dy, sx=sx - 1.0, sy=sy - 1.0)
        f.rgba(sn, rgb[0], rgb[1], rgb[2], a)


def _apply_bow_spray(
    f: Frame,
    u: float,
    hull_x: float = 0.0,
    hull_y: float = 0.0,
    intensity: float = 1.0,
    burst_boost: float = 0.0,
) -> None:
    """Smooth, flowing translucent prow sea-mist crest rising organically on bow-dip (trough)
    and dissolving gently aft as the bow lifts (ZERO blinking sticker pop-on/pop-off!)."""
    # Synchronized with bow-dip into wave trough (pitch dips negative around u=0.50..0.78!)
    # Single wide smooth C1-periodic swell curve -> rises gently, drifts aft, dissolves seamlessly!
    mist_a = pkey(
        u % 1.0,
        (0.00, 0.14),
        (0.24, 0.08),
        (0.46, 0.24),
        (0.62, 0.76),   # bow cuts deep into wave trough -> smooth translucent wake rises
        (0.76, 0.56),   # drifting softly aft
        (0.90, 0.26),
    )
    # Airy sea-mist veil lags bow-dip by +0.08 cycle and floats gently up-and-aft before dissolving
    mist_b = pkey(
        u % 1.0,
        (0.00, 0.04),
        (0.28, 0.00),
        (0.52, 0.16),
        (0.68, 0.64),
        (0.82, 0.44),
        (0.94, 0.12),
    )
    ma = clamp(mist_a * intensity + burst_boost * 0.42, 0.0, 0.95)
    mb = clamp(mist_b * intensity + burst_boost * 0.45, 0.0, 0.90)

    # Low sleek cutwater wake sheet hugging prow waterline
    drift_phase = math.sin(TAU * (u - 0.58))
    sc_ax = 0.74 + 0.34 * ma
    sc_ay = 0.58 + 0.38 * ma
    ax = hull_x * 0.68 - 14.0 * ma + 5.0 * drift_phase
    ay = hull_y * 0.16 + 3.5 * ma - 4.0
    ar = -2.0 - 5.5 * ma
    f.P.add('vfx_bow_spray_a', r=ar, x=ax, y=ay, sx=sc_ax - 1.0, sy=sc_ay - 1.0)
    f.rgba('bow_spray_a', 1.0, 1.0, 1.0, clamp(0.10 + 0.56 * ma, 0.0, 0.72))

    # Airy trailing sea-mist ribbon drifting aft & upward off cutwater
    sc_bx = 0.66 + 0.44 * mb
    sc_by = 0.56 + 0.44 * mb
    bx = hull_x * 0.68 - 28.0 * mb - 6.0 * max(0.0, drift_phase)
    by = hull_y * 0.18 + 11.5 * mb - 3.0
    br = -5.0 - 8.5 * mb
    f.P.add('vfx_bow_spray_b', r=br, x=bx, y=by, sx=sc_bx - 1.0, sy=sc_by - 1.0)
    f.rgba('bow_spray_b', 1.0, 1.0, 1.0, clamp(0.58 * mb, 0.0, 0.68))


def _apply_wind_sails(
    f: Frame,
    u: float,
    amp: float = 1.0,
    gust_offset_x: float = 0.0,
    gust_offset_y: float = 0.0,
    flutter_mult: float = 1.0,
    slack: float = 0.0,
) -> tuple[float, float]:
    """Continuous traveling sea-wind waves across ALL 4 weighted sails!
    - Smooth convex wind-pocket belly inflation when taut (slack == 0)
    - Visibly hollow inward collapse & erratic luffing wrinkles when slack > 0 (`idle_reeling`!)
    - Exact periodic integer harmonics guarantee 0.0000 px loop closure!
    Returns (aft_gust_load, fore_gust_load) in [-1, +1] for wooden mast recoil flex.
    """
    th = TAU * u

    gust_aft  = 0.70 * math.sin(th - 0.15) + 0.30 * math.sin(2.0 * th + 0.55)
    gust_fore = 0.70 * math.sin(th + 1.10) + 0.30 * math.sin(2.0 * th + 1.65)

    # ── 1. Main Anchor Square Sail (3x3 moving grid; row 0 pinned on yardarm!) ──
    rows_main = [
        # (row_idx, base_amp_x, base_amp_y, v_lag, sag_x, sag_y)
        (1,  7.4, 2.8, 0.00,  -8.2,  -7.5),
        (2, 13.6, 4.8, 0.56, -14.2, -13.5),
        (3, 19.2, 7.6, 1.18, -11.5, -10.5),
    ]
    for ri, ax, ay, vlag, sgx, sgy in rows_main:
        for ci, col_ch, ulag, c_bulge in ((0, 'l', 0.00, 0.84), (1, 'c', 0.34, 1.18), (2, 'r', 0.68, 0.96)):
            ph = th - vlag - ulag
            w1 = math.sin(ph)
            w2 = 0.42 * math.sin(2.0 * ph + 0.65 + ci * 0.35)
            w3 = (0.28 if ri == 3 else 0.09) * flutter_mult * math.sin(3.0 * th - vlag * 1.7 - ci * 1.15)
            # When slack > 0, outer leeches pinch inward & center collapses hollow (loses wind belly!)
            wrinkle_x = (5.4 if ci == 0 else (-5.8 if ci == 2 else -3.0)) * slack
            wrinkle_f = (4.2 * math.sin(4.0 * th + ci * 2.1 + ri * 1.4)) * slack * (flutter_mult * 0.52)
            pocket_push = (4.0 * gust_aft if (ci == 1 and ri in (1, 2)) else 0.0) * amp * (1.0 - 0.8 * clamp(slack))
            dx = (
                amp * ax * c_bulge * (w1 + w2 + w3)
                + pocket_push
                + gust_offset_x * (0.48 * ri)
                + slack * sgx * (0.85 + 0.15 * ci)
                + wrinkle_x + wrinkle_f
            )
            dy = (
                amp * ay * (math.cos(ph) + 0.48 * flutter_mult * math.sin(2.0 * ph + 1.0))
                + gust_offset_y * (0.42 * ri)
                + slack * sgy
                + (2.8 * math.cos(5.0 * th + ci * 1.8) * slack)
            )
            if ri == 3:
                r_lip = amp * (7.2 * w1 + 5.6 * flutter_mult * w3) + slack * (-7.5 if ci == 0 else (6.5 if ci == 2 else 2.4))
            else:
                r_lip = amp * 2.4 * w1 + slack * (-2.6 if ci == 0 else (2.6 if ci == 2 else 0.0))
            sc_p = (0.044 * gust_aft * amp if (ci == 1 and ri in (1, 2)) else 0.0) - 0.055 * slack
            f.P.add(f'smain_{ri}{col_ch}', r=r_lip, x=dx, y=dy, sx=sc_p, sy=sc_p * 0.5)

    # ── 2. Aft Blue Gaff Sail (phase-offset +0.28 cycles!) ──
    ph_a = th + TAU * 0.28
    for bn, ax, ay, lag, sgx, sgy in [
        ('saft_mid_l', 11.2, 4.4, 0.15, -5.8,  -8.2),
        ('saft_mid_r',  7.6, 3.2, 0.55, -4.4,  -6.5),
        ('saft_bot_l', 18.8, 8.2, 0.85, -8.2, -12.0),
        ('saft_bot_r', 12.2, 5.4, 1.28, -5.8,  -9.6),
    ]:
        p = ph_a - lag
        w = math.sin(p) + 0.44 * math.sin(2.0 * p + 0.5) + 0.24 * flutter_mult * math.sin(3.0 * th + lag)
        luff = 3.8 * math.sin(5.0 * th + lag * 2.3) * slack
        dx = amp * ax * w + gust_offset_x * (0.95 if 'bot' in bn else 0.55) + slack * sgx + luff
        dy = amp * ay * (math.cos(p) + 0.40 * flutter_mult * math.sin(3.0 * p)) + gust_offset_y * 0.45 + slack * sgy
        r_a = amp * (6.8 if 'bot' in bn else 3.2) * math.sin(p + 0.3)
        f.P.add(bn, r=r_a, x=dx, y=dy)

    # ── 3. Fore Blue Sail (phase-offset +0.57 cycles!) ──
    ph_f = th + TAU * 0.57
    for idx_b, (bn, ax, ay, lag, sgx, sgy) in enumerate([
        ('sfore_1l',  9.6, 3.6, 0.00,  -6.2,  -7.8),
        ('sfore_1c', 11.8, 4.2, 0.30,  -8.8,  -9.2),
        ('sfore_1r', 12.2, 4.4, 0.58, -10.2,  -8.2),
        ('sfore_2l', 16.8, 7.2, 0.55,  -8.0, -12.2),
        ('sfore_2c', 18.2, 7.6, 0.82, -10.4, -13.0),
        ('sfore_2r', 18.4, 7.8, 1.04, -12.6, -11.4),
    ]):
        p = ph_f - lag
        w = math.sin(p) + 0.40 * math.sin(2.0 * p - 0.4) + 0.22 * flutter_mult * math.sin(3.0 * th - lag * 1.3)
        luff = 3.8 * math.sin(5.0 * th + idx_b * 1.7) * slack
        dx = amp * ax * w + gust_offset_x * (1.12 if '_2' in bn else 0.65) + slack * sgx + luff
        dy = amp * ay * (math.cos(p) + 0.35 * flutter_mult * math.sin(2.0 * p + 0.9)) + gust_offset_y * 0.55 + slack * sgy
        r_f = amp * (3.6 if '_2' in bn else 2.2) * math.sin(p)
        f.P.add(bn, r=r_f, x=dx, y=dy)

    # ── 4. Cream Jib Sail (forestay locked mast_fore_top <-> bowsprit_tip!) ──
    ph_j = th + TAU * 0.81
    for bn, ax, ay, lag, sgx, sgy in [
        ('sjib_mid_u',  8.4, 4.6, 0.00, -5.4,  -6.8),
        ('sjib_mid_l', 10.6, 5.8, 0.44, -6.8,  -8.8),
        ('sjib_clew',  15.6, 8.2, 0.88, -8.8, -11.8),
    ]:
        p = ph_j - lag
        w = math.sin(p) + 0.40 * math.sin(2.0 * p + 0.9) + 0.24 * flutter_mult * math.sin(3.0 * th - lag)
        luff = 3.2 * math.sin(5.0 * th - lag * 2.1) * slack
        dx = amp * ax * w + gust_offset_x * 0.45 + slack * sgx + luff
        dy = amp * ay * (-0.52 * w + 0.68 * math.cos(p)) + gust_offset_y * 0.45 + slack * sgy
        f.P.add(bn, x=dx, y=dy)

    return gust_aft, gust_fore


def _apply_pennants(f: Frame, u: float, amp: float = 1.0, droop: float = 0.0, snap_lift: float = 0.0) -> None:
    """3-bone crimson pennants cascading root -> mid -> tip in continuous sea slipstream."""
    t2 = TAU * 2.0 * u
    t3 = TAU * 3.0 * u
    t4 = TAU * 4.0 * u
    r_a1 = amp * (8.5 * math.sin(t2) + 3.0 * math.sin(t3 + 0.5)) + droop * 10.0 - snap_lift * 8.0
    r_a2 = amp * (17.8 * math.sin(t2 - 1.15) + 6.5 * math.sin(t3 - 1.45) + 2.2 * math.sin(t4 - 0.8)) + droop * 11.5 - snap_lift * 4.5
    r_a3 = amp * (26.5 * math.sin(t2 - 2.28) + 10.2 * math.sin(t3 - 2.65) + 3.8 * math.sin(t4 - 1.9)) + droop * 11.0 + snap_lift * 3.5
    f.P.add('pennant_aft_1', r=r_a1, sx=snap_lift * 0.09 + 0.03 * amp * math.cos(t2))
    f.P.add('pennant_aft_2', r=r_a2, sx=snap_lift * 0.06)
    f.P.add('pennant_aft_3', r=r_a3)

    f2 = TAU * 2.0 * u + 1.95
    f3 = TAU * 3.0 * u + 2.55
    f4 = TAU * 4.0 * u + 1.15
    r_f1 = amp * (9.2 * math.sin(f2) + 3.4 * math.sin(f3)) + droop * 11.0 - snap_lift * 8.5
    r_f2 = amp * (19.2 * math.sin(f2 - 1.10) + 7.0 * math.sin(f3 - 1.38) + 2.6 * math.sin(f4 - 0.7)) + droop * 13.0 - snap_lift * 5.0
    r_f3 = amp * (28.5 * math.sin(f2 - 2.22) + 10.8 * math.sin(f3 - 2.58) + 4.2 * math.sin(f4 - 1.8)) + droop * 12.0 + snap_lift * 3.5
    f.P.add('pennant_fore_1', r=r_f1, sx=snap_lift * 0.09 + 0.03 * amp * math.cos(f2))
    f.P.add('pennant_fore_2', r=r_f2, sx=snap_lift * 0.06)
    f.P.add('pennant_fore_3', r=r_f3)


def _apply_waterline(f: Frame, u: float, chop: float = 1.0, surge_y: float = 0.0, alpha_mul: float = 1.0) -> None:
    """Organic multi-layer pale-aqua waterline wake & lapping horizontal chop crests."""
    th = TAU * u
    f.P.add('water_foam_r', x=6.6 * chop * math.sin(th),        y=2.8 * chop * math.sin(th * 2.0) + surge_y * 0.65)
    f.P.add('water_foam_c', x=8.0 * chop * math.sin(th - 1.1),  y=2.2 * chop * math.sin(th * 2.0 - 1.2) + surge_y * 0.55)
    f.P.add('water_foam_l', x=9.2 * chop * math.sin(th - 2.2),  y=2.6 * chop * math.sin(th * 2.0 - 2.3) + surge_y * 0.45)

    f.P.add('water_shadow_b', x=5.5 * math.sin(th - 0.6), sx=0.045 * chop * math.sin(th), sy=0.10 * chop * math.cos(th))
    f.rgba('water_keel_shadow', 1.0, 1.0, 1.0, 0.88 * alpha_mul)
    f.rgba('water_foam_base',   1.0, 1.0, 1.0, 1.00 * alpha_mul)

    ca_x = -16.0 * chop * math.sin(th) + 5.2 * math.cos(th * 2.0)
    ca_y = 2.6 * chop * math.sin(th * 2.0 + 0.6) + surge_y * 0.95
    ca_a = (0.42 + 0.22 * math.sin(th * 2.0 + 0.3) + clamp(surge_y * 0.05, 0.0, 0.38)) * alpha_mul
    f.P.add('foam_crest_a', x=ca_x, y=ca_y, sx=0.08 * chop * math.sin(th), sy=0.20 * chop * math.sin(th * 2.0) + clamp(surge_y * 0.08, 0.0, 0.65))
    f.rgba('water_foam_crest_a', 1.0, 1.0, 1.0, ca_a)

    cb_x = -18.0 * chop * math.sin(th + 2.1) - 5.0 * math.sin(th * 2.0)
    cb_y = 3.0 * chop * math.sin(th * 2.0 + 2.2) + surge_y * 1.1
    cb_a = (0.46 + 0.23 * math.sin(th * 2.0 + 1.9) + clamp(surge_y * 0.05, 0.0, 0.40)) * alpha_mul
    f.P.add('foam_crest_b', x=cb_x, y=cb_y, sx=0.09 * chop * math.cos(th), sy=0.22 * chop * math.sin(th * 2.0 + 1.4) + clamp(surge_y * 0.09, 0.0, 0.72))
    f.rgba('water_foam_crest_b', 1.0, 1.0, 1.0, cb_a)


def _apply_cannon_shot(
    f: Frame,
    t: float,
    t_fire: float,
    idx: int,
    t_runout_start: float = 0.02,
    t_runout_done: float = 0.22,
    smoke_scale: float = 1.15,
    is_rapid: bool = False,
) -> tuple[float, float, float]:
    """V3 Heavy naval broadside cannon cycle:
    1. Smooth run-out anticipation (0..0.22s): bronze barrel slides +5.2px OUT gleaming from gunport!
    2. Violent hard inward recoil (-12px muzzle slam deep inside gunport!) + slow weighted rope run-out!
    3. Directional angular gouache muzzle blast + DUAL-LAYER lineless billowing gunsmoke clouds
       (core cloud + sheared wispy plume, ZERO hollow circle outline!) expanding, rotating slowly,
       and curving naturally aft & upward on the sea breeze!
    Returns (hull_roll_impulse, heave_dip_impulse, mast_whip_impulse).
    """
    bn = f'cannon_{idx}_b'
    fn_b, fn_s = f'vfx_flash_{idx}', f'cannon_flash_{idx}'
    rn_b, rn_s = f'vfx_ring_{idx}', f'cannon_ring_{idx}'
    sm_k = ('a', 'b', 'c')[idx - 1]
    sn_b, sn_s = f'vfx_csmoke_{idx}', f'cannon_smoke_{sm_k}'

    # Perspective bore signs (C1 & C2 aim slightly down-left, C3 aims slightly down-right!)
    dir_x = -1.0 if idx in (1, 2) else 1.0
    rec_dur = 0.36 if is_rapid else 0.48

    # 1. Smooth run-out anticipation: all barrels smoothly slide OUT (+5.2px muzzle) & hold taut until fire!
    ant = hold(t, t_runout_start, t_runout_done, max(t_runout_done + 0.01, t_fire - 0.02), t_fire + 0.008)

    # 2. Hard inward recoil slam (-12px muzzle into dark recessed gunport!) + mechanical hydraulic run-out!
    dt = t - t_fire
    rec = 0.0
    muzzle_flip = 0.0
    rad_bulge = 0.0
    if 0.0 <= dt < rec_dur:
        if dt < 0.042:
            rec = ease_out(dt / 0.042)
            rad_bulge = math.sin((dt / 0.042) * math.pi) * 0.14
        else:
            u_r = (dt - 0.042) / (rec_dur - 0.042)
            # Weighted hydraulic/breech-rope run-out recovery with crisp mechanical settle!
            rec = (1.0 - ease_smoother(u_r)) - 0.07 * math.sin(u_r * math.pi) * (u_r ** 1.35)
        muzzle_flip = (
            -dir_x * 7.2 * math.exp(-8.5 * dt)
            * math.sin(min(1.0, dt / 0.045) * math.pi * 0.5)
            * (1.0 - ease(seg(dt, rec_dur * 0.58, rec_dur)))
        )

    # Geometric barrel kinematics around recessed breech pivot (keeps breech strictly inside dark gunport!):
    # Run-out: dx=+2.4px + sx=+0.085 -> muzzle extends ~+5.4px OUT!
    # Recoil:  dx=-3.2px + sx=-0.265 -> muzzle slams ~-12.4px INWARD into dark gunport recess!
    sx_delta = 0.085 * ant - 0.265 * rec
    sy_delta = 0.030 * ant + rad_bulge - 0.045 * rec
    tuck_x = dir_x * (2.4 * ant - 3.2 * rec)
    f.P.add(bn, r=muzzle_flip + dir_x * 1.8 * ant, x=tuck_x, y=-0.9 * rec, sx=sx_delta, sy=sy_delta)

    # 3a. Brief warm muzzle pre-ignition spark right at bore throat before detonation
    if -0.055 <= dt < 0.0:
        u_pre = (dt + 0.055) / 0.055
        p_sc = 0.22 + 0.20 * ease_out(u_pre)
        p_al = 0.62 * math.sin(u_pre * math.pi * 0.85)
        f.P.add(fn_b, r=dir_x * (-6.0 + 4.0 * u_pre), x=dir_x * 4.0, y=0.0, sx=p_sc - 1.0, sy=p_sc - 1.0)
        prev_a = f.slot_rgba.get(fn_s, (1, 1, 1, 0))[3]
        if p_al > prev_a:
            f.rgba(fn_s, 1.0, 0.74, 0.30, p_al)

    # 3b. Sharp directional angular gouache muzzle blast!
    if 0.0 <= dt < 0.14:
        u_f = dt / 0.14
        f_sc = 0.56 + 0.94 * ease_out(seg(dt, 0.0, 0.028)) - 0.34 * u_f
        f_al = 1.0 if dt < 0.055 else (1.0 - ease(seg(dt, 0.055, 0.14)))
        f_rot = dir_x * (-8.0 + 16.0 * u_f)
        f.P.add(fn_b, r=f_rot, x=dir_x * (10.0 + 15.0 * u_f), y=-2.8 * u_f, sx=f_sc - 1.0, sy=f_sc * 0.92 - 1.0)
        prev_a = f.slot_rgba.get(fn_s, (1, 1, 1, 0))[3]
        if f_al > prev_a:
            f.rgba(fn_s, 1.0, 0.98, 0.90, f_al)

    # 4. Secondary sheared wispy trailing gunsmoke cloud (`cannon_ring_*` — ZERO hollow circle ring!)
    #    Erupts rapidly ahead of muzzle, stretches & curves upward/aft faster in the sea breeze!
    wisp_dur = 0.44 if is_rapid else 0.58
    if 0.015 <= dt < wisp_dur:
        u_w = (dt - 0.015) / (wisp_dur - 0.015)
        sx_w = (0.44 + 1.28 * (u_w ** 0.58)) * smoke_scale
        sy_w = (0.38 + 0.84 * (u_w ** 0.65)) * smoke_scale
        w_al = 0.74 * ease_out(seg(u_w, 0.0, 0.12)) * (1.0 - ease(seg(u_w, 0.42, 1.0)))
        # Initial ballistic puff decelerating smoothly while sea wind curls it aft & upward!
        eje_w = dir_x * (30.0 * (1.0 - math.exp(-5.2 * u_w)))
        wind_x = -(152.0 if is_rapid else 178.0) * (0.20 * u_w + 0.80 * (u_w ** 1.50))
        wind_y = -4.0 * math.sin(u_w * math.pi * 0.55) + 68.0 * (u_w ** 1.25) + 6.5 * math.sin(u_w * TAU + idx)
        w_rot = -24.0 * u_w + (idx - 2) * 8.0
        f.P.add(rn_b, r=w_rot, x=eje_w + wind_x, y=wind_y, sx=sx_w - 1.0, sy=sy_w - 1.0)
        prev_a = f.slot_rgba.get(rn_s, (1, 1, 1, 0))[3]
        if w_al > prev_a:
            f.rgba(rn_s, 1.0, 1.0, 1.0, w_al)

    # 5. Primary rich billowing asymmetric gunsmoke cloud (soft cream-grey top + cool slate underside!)
    sm_dur = 0.48 if is_rapid else 0.68
    if 0.008 <= dt < sm_dur:
        u_s = (dt - 0.008) / (sm_dur - 0.008)
        s_sc = (0.42 + 1.12 * (u_s ** 0.58)) * smoke_scale
        s_al = 0.88 * ease_out(seg(u_s, 0.0, 0.10)) * (1.0 - ease(seg(u_s, 0.48, 1.0)))
        eje_x = dir_x * (22.0 * (1.0 - math.exp(-6.0 * u_s)))
        drift_x = -(118.0 if is_rapid else 144.0) * (0.18 * u_s + 0.82 * (u_s ** 1.48))
        drift_y = -3.5 * math.sin(u_s * math.pi * 0.5) + 52.0 * (u_s ** 1.28) + 4.5 * math.cos(u_s * TAU + idx * 1.4)
        s_rot = -32.0 * (u_s ** 0.90) + idx * 11.0
        f.P.add(sn_b, r=s_rot, x=eje_x + drift_x, y=drift_y, sx=s_sc * (1.0 + 0.14 * u_s) - 1.0, sy=s_sc * 0.92 - 1.0)
        prev_a = f.slot_rgba.get(sn_s, (1, 1, 1, 0))[3]
        if s_al > prev_a:
            f.rgba(sn_s, 1.0, 1.0, 1.0, s_al)

    # Distinct weighty per-shot recoil impulses (sharp punch + brief delayed mast whip!)
    roll_imp = pulse_sharp(t, t_fire, t_fire + 0.044, t_fire + 0.25) + 0.38 * kick_win(t, t_fire, t_fire + 0.44, freq=2.6, damp=5.2)
    dip_imp = pulse_sharp(t, t_fire, t_fire + 0.048, t_fire + 0.28)
    mast_imp = pulse_sharp(t, t_fire + 0.045, t_fire + 0.105, t_fire + 0.34) + 0.45 * kick_win(t, t_fire + 0.05, t_fire + 0.48, freq=3.2, damp=4.8)
    pitch_weight = (1.18, 0.95, 0.72)[idx - 1]
    return roll_imp * pitch_weight, dip_imp, mast_imp


def _apply_horn_blast(f: Frame, t: float, t0: float, strength: float = 1.0, single: bool = False) -> None:
    """Crisp sleek broken-arc brass whistle ripples rising & expanding cleanly from funnel_top!"""
    specs = [('vfx_horn_a', 'horn_wave_a', 0.00, 0.38, 1.72, 82.0)]
    if not single:
        specs.append(('vfx_horn_b', 'horn_wave_b', 0.12, 0.34, 1.92, 108.0))
    for bn, sn, delay, sc0, sc1, rise in specs:
        dt = t - (t0 + delay)
        dur = 0.50
        if 0.0 <= dt < dur:
            u = dt / dur
            sc = lerp(sc0, sc1, ease_out(u)) * strength
            a = 0.90 * ease_out(seg(u, 0.0, 0.10)) * (1.0 - ease(seg(u, 0.42, 1.0)))
            f.P.add(bn, r=-4.5 + 3.5 * u, x=-22.0 * (u ** 1.25), y=rise * ease_out(u), sx=sc - 1.0, sy=sc * (0.84 + 0.22 * u) - 1.0)
            f.rgba(sn, 1.0, 1.0, 1.0, a)


def _apply_stun_sparks(f: Frame, t: float, t0: float, dur: float = 0.34) -> None:
    """Crisp flat ochre-yellow snapped zip-line spark bursts at BOTH hanging pulley mastheads!"""
    for bn, sn, delay, r0 in [
        ('vfx_sparks_a', 'stun_sparks_a', 0.00,  10.0),
        ('vfx_sparks_b', 'stun_sparks_b', 0.04, -16.0),
    ]:
        dt = t - (t0 + delay)
        if 0.0 <= dt < dur:
            u = dt / dur
            sc = 0.32 + 1.28 * ease_out(seg(u, 0.0, 0.30)) + 0.20 * u
            a = 1.0 if u < 0.28 else (1.0 - ease(seg(u, 0.28, 1.0)))
            f.P.add(bn, r=r0 + 44.0 * u, y=18.0 * ease_out(u), sx=sc - 1.0, sy=sc - 1.0)
            f.rgba(sn, 1.0, 1.0, 1.0, a)


def _apply_spray_plume(
    f: Frame,
    t: float,
    bn: str,
    sn: str,
    t_start: float,
    dur: float,
    x0: float,
    x_shear: float,
    y_rise: float,
    sx_peak: float,
    sy_peak: float,
    rot_shear: float,
    max_alpha: float = 0.86,
) -> None:
    """Short-lived (0.36..0.42s), waterline-rooted evolving asymmetric sea-spray fan!
    Base stays anchored near the sea surface while upper spray shoots rapidly upward via `sy`,
    shears outward horizontally, and dissolves swiftly into mist — NEVER floating or frozen!"""
    dsp = t - t_start
    if 0.0 <= dsp < dur:
        u = dsp / dur
        up_arc = ease_out(seg(u, 0.0, 0.42))
        fall = ease_in(seg(u, 0.46, 1.0))
        dx = x0 + x_shear * (0.24 * u + 0.76 * ease_out(u))
        # Keep plume base firmly rooted along waterline (subtle surge lift, NEVER floating in mid-air!)
        dy = -10.0 + (y_rise * 0.32) * up_arc - (y_rise * 0.24) * fall
        sx = 0.56 + (sx_peak - 0.56) * ease_out(seg(u, 0.0, 0.68)) + 0.22 * u
        sy = max(0.18, 0.20 + (sy_peak - 0.20) * ease_out(seg(u, 0.0, 0.32)) * (1.0 - 0.58 * fall))
        rot = rot_shear * ease_out(u)
        al = max_alpha * ease_out(seg(u, 0.0, 0.14)) * (1.0 - ease(seg(u, 0.42, 1.0)))
        f.P.add(bn, r=rot, x=dx, y=dy, sx=sx - 1.0, sy=sy - 1.0)
        f.rgba(sn, 1.0, 1.0, 1.0, al)


# ─────────────────────────────────────────────────────────────────────────────
# 1. IDLE_LOOP (3.20s, looping — True Elliptical Ocean Swell, 90-deg Heave Lag!)
# ─────────────────────────────────────────────────────────────────────────────

def idle_loop(t: float) -> Frame:
    DUR = 3.20
    u = (t % DUR) / DUR
    th = TAU * u
    f = Frame()

    # Exact 90-deg (0.80s) phase lag between vertical heave and angular pitch -> true elliptical buoyancy!
    # Bow lifts first (u=0.10) -> hull crests high (u=0.35) -> bow dips in trough (u=0.60) -> hull settles heavy (u=0.85)!
    pitch = _swell_pitch(u)
    heave_y = _swell_heave(u)
    surge_x = 6.2 * math.sin(th - 0.55) + 1.4 * math.sin(2.0 * th + 0.40)

    f.P.add('hull_heave', x=surge_x, y=heave_y)
    f.P.add('hull_master', r=pitch)
    # hull_rigid stays strictly rigid ironclad armor (idle_sh = 0.000 deg!)

    # Continuous traveling wind waves across ALL 4 weighted sails
    gust_aft, gust_fore = _apply_wind_sails(f, u, amp=1.0)

    # 0.19..0.21s flexible timber whip lag on BOTH foremast & aftmast relative to hull pitch!
    p_lag_aft_b  = _swell_pitch((u - 0.18 / DUR) % 1.0)
    p_lag_aft_t  = _swell_pitch((u - 0.21 / DUR) % 1.0)
    p_lag_fore_b = _swell_pitch((u - 0.20 / DUR) % 1.0)
    p_lag_fore_t = _swell_pitch((u - 0.23 / DUR) % 1.0)

    # Inertial timber flex: mast resists instantaneous pitch & whips with 0.18..0.22s delayed recoil + gust load!
    r_ma_base = 0.36 * (p_lag_aft_b - pitch) - 0.22 * pitch - 0.95 * gust_aft
    r_ma_top  = 0.62 * (p_lag_aft_t - pitch) - 1.35 * gust_aft + 0.55 * math.sin(2.0 * th - 1.2)
    f.P.add('mast_aft_base', r=r_ma_base)
    f.P.add('mast_aft_top',  r=r_ma_top)

    r_mf_base = 0.38 * (p_lag_fore_b - pitch) - 0.22 * pitch - 1.05 * gust_fore
    r_mf_top  = 0.66 * (p_lag_fore_t - pitch) - 1.50 * gust_fore + 0.62 * math.sin(2.0 * th - 1.6)
    f.P.add('mast_fore_base', r=r_mf_base)
    f.P.add('mast_fore_top',  r=r_mf_top)

    # Bowsprit flexible timber whip under jib stay load
    f.P.add('bowsprit_base', r=0.35 * (p_lag_fore_b - pitch) + 0.55 * gust_fore)
    f.P.add('bowsprit_tip',  r=0.58 * (p_lag_fore_t - pitch) + 0.85 * gust_fore)

    # Smokestack rhythmic boiler chug (3 steady steam beats per 3.20s loop)
    chug = math.sin(3.0 * th)
    f.P.add('funnel_base', r=0.22 * (p_lag_aft_b - pitch) - 0.16 * pitch)
    f.P.add('funnel_lip', sx=0.040 * chug, sy=-0.030 * chug + 0.016 * math.sin(6.0 * th))

    # Continuous staggered 3-puff lineless boiler steam streaming UP-LEFT above yardarm
    _apply_slipstream_smoke(f, u, speed_x=166.0, rise_y=192.0, scale_base=0.36, scale_grow=0.86, max_alpha=0.78)

    # Aft stern lantern: genuine gravity-restoring pendulum with 0.24s inertial lag!
    p_lag_lant = _swell_pitch((u - 0.24 / DUR) % 1.0)
    lant_r = -pitch * 1.04 + 2.35 * (p_lag_lant - pitch) + 4.4 * math.sin(th - 1.35) + 1.8 * math.sin(2.0 * th - 1.9)
    f.P.add('stern_lantern_b', r=lant_r)

    # Warm flickering amber cabin window glow
    win_a = 0.26 + 0.15 * math.sin(2.0 * th + 0.4) + 0.08 * math.sin(5.0 * th + 1.2) + 0.04 * math.cos(7.0 * th)
    f.rgba('stern_window_glow', 1.0, 0.92 + 0.06 * math.sin(5.0 * th), 0.76, win_a)

    # Hanging brass pulleys: true gravity-seeking pendulums with out-of-phase lag
    ma_tot = pitch + r_ma_base + r_ma_top
    mf_tot = pitch + r_mf_base + r_mf_top
    pa_r = -ma_tot * 0.88 + 6.4 * math.sin(th - 1.15) + 2.2 * math.sin(2.0 * th - 0.55)
    pf_r = -mf_tot * 0.88 + 7.2 * math.sin(th - 1.75) + 2.4 * math.sin(2.0 * th + 0.75)
    f.P.add('pulley_aft_rope_b', r=pa_r)
    f.P.add('pulley_aft_wheel_b', r=3.6 * math.sin(2.0 * th - 0.85))
    f.P.add('pulley_fore_rope_b', r=pf_r)
    f.P.add('pulley_fore_wheel_b', r=4.0 * math.sin(2.0 * th + 0.55))

    # Subtle hull-locked poise on broadside cannons
    for idx, ph_c in ((1, 0.0), (2, 1.3), (3, 2.6)):
        f.P.add(f'cannon_{idx}_b', r=0.65 * math.sin(th + ph_c))

    # Continuous 3-bone pennant wave cascade (root -> mid -> tip)
    _apply_pennants(f, u, amp=1.0)
    # Organic breathing waterline foam + flowing trough sea-mist (ZERO blinking sticker!)
    _apply_waterline(f, u, chop=1.10)
    _apply_bow_spray(f, u, hull_x=surge_x, hull_y=heave_y, intensity=0.92)

    return f


# ─────────────────────────────────────────────────────────────────────────────
# 6. IDLE_REELING (1.90s, looping — Heavy Off-Kilter Wallow, Slack Sails & Irregular Soot!)
# ─────────────────────────────────────────────────────────────────────────────

def idle_reeling(t: float) -> Frame:
    DUR = 1.90
    u = (t % DUR) / DUR
    th = TAU * u
    f = Frame()

    # Heavy waterlogged off-kilter drunken wallow (-7.2 deg bow-down list to +3.4 deg roll)
    # with 90-deg (0.25 cycle) lagged heave so it wallows ponderously, NEVER bounces!
    pitch = pkey(
        u,
        (0.00, -4.80),
        (0.20, -7.20),   # heavy bow-down list!
        (0.46, -2.60),
        (0.70,  3.40),   # sluggish off-balance roll back
        (0.86,  0.20),
    )
    u_hv = (u - 0.25) % 1.0  # 90-deg lagged waterlogged buoyancy!
    heave_y = pkey(
        u_hv,
        (0.00,  -6.5),
        (0.20, -12.4),
        (0.46,  -4.2),
        (0.70,   6.8),
        (0.86,   0.4),
    )
    surge_x = -5.0 + 7.2 * math.cos(th - 0.65)

    f.P.add('hull_heave', x=surge_x, y=heave_y)
    f.P.add('hull_master', r=pitch)
    f.P.add('hull_rigid', shx=0.85 * math.sin(th - 0.35))

    # Heavy lagged out-of-phase mast sway
    r_ma_b = -0.34 * pitch - 1.4 + 3.4 * math.sin(th - 0.72)
    r_ma_t = -1.8 + 4.8 * math.sin(th - 1.28)
    f.P.add('mast_aft_base', r=r_ma_b)
    f.P.add('mast_aft_top',  r=r_ma_t)

    r_mf_b = -0.34 * pitch - 2.0 + 3.8 * math.sin(th - 1.22)
    r_mf_t = -2.4 + 5.2 * math.sin(th - 1.78)
    f.P.add('mast_fore_base', r=r_mf_b)
    f.P.add('mast_fore_top',  r=r_mf_t)

    f.P.add('bowsprit_base', r=-2.0 + 2.2 * math.sin(th - 0.70))
    f.P.add('bowsprit_tip',  r=-2.4 + 3.2 * math.sin(th - 1.25))

    # Irregular sputtering dark charcoal-soot coughs from damaged iron funnel!
    c1 = bump(u, 0.00, 0.08, 0.22)
    c2 = bump(u, 0.16, 0.24, 0.36)
    c3 = bump(u, 0.58, 0.67, 0.82)
    cough = clamp(c1 + 0.85 * c2 + 1.10 * c3, 0.0, 1.35)
    f.P.add('funnel_base', r=-1.5 + 1.8 * math.sin(th - 0.5) - 1.2 * cough)
    f.P.add('funnel_lip', sx=0.095 * cough, sy=-0.068 * cough)
    _apply_slipstream_smoke(
        f, u, speed_x=104.0, rise_y=146.0,
        scale_base=0.44, scale_grow=0.98, max_alpha=0.88,
        rgb=(0.24, 0.23, 0.26), wobble_amp=16.0,
        irregular=True,
    )

    # Heavy swinging stern lantern + dying flickering cabin windows
    f.P.add('stern_lantern_b', r=-pitch * 1.06 + 21.0 * math.sin(th - 1.18) + 7.2 * math.sin(2.0 * th - 0.60))
    flick = 0.03 + 0.16 * (max(0.0, math.sin(3.0 * th + 0.2) * math.cos(5.0 * th - 0.7)) ** 1.4)
    f.rgba('stern_window_glow', 0.90, 0.56, 0.30, flick)

    # Severed pulleys swinging wildly out of phase
    ma_tot = pitch + r_ma_b + r_ma_t
    mf_tot = pitch + r_mf_b + r_mf_t
    f.P.add('pulley_aft_rope_b', r=-ma_tot * 0.90 + 21.0 * math.sin(th - 0.85) + 6.2 * math.sin(2.0 * th + 0.5))
    f.P.add('pulley_aft_wheel_b', r=13.5 * math.sin(th - 1.35))
    f.P.add('pulley_fore_rope_b', r=-mf_tot * 0.90 + 24.0 * math.sin(th - 1.80) + 6.8 * math.sin(2.0 * th - 0.9))
    f.P.add('pulley_fore_wheel_b', r=-15.0 * math.sin(th - 2.20))

    # Cannons drooped & retracted while reeling
    f.P.add('cannon_1_b', r=5.4 + 1.6 * math.sin(th), sx=-0.14)
    f.P.add('cannon_2_b', r=4.8 + 1.5 * math.sin(th + 1.1), sx=-0.14)
    f.P.add('cannon_3_b', r=-5.4 - 1.6 * math.sin(th + 2.2), sx=-0.14)

    # VISIBLY SLACK, INWARD-COLLAPSED LUFFING SAILS (clearly lost wind tautness!) + limp pennants!
    _apply_wind_sails(f, u, amp=0.38, flutter_mult=3.1, slack=1.12)
    _apply_pennants(f, u, amp=0.58, droop=1.22)
    _apply_waterline(f, u, chop=1.35, surge_y=2.0)
    _apply_bow_spray(f, u, hull_x=surge_x, hull_y=heave_y, intensity=0.32)
    return f


_IDLE0 = idle_loop(0.0)
_REEL0 = idle_reeling(0.0)


def _edge_blend(f: Frame, t: float, dur: float, f_start: Frame, f_end: Frame, win_in: float = 0.12, win_out: float = 0.22) -> Frame:
    """Guarantee exact 0.0000 px & 0.0000 alpha boundary closure into target stances."""
    out = f
    if win_in > 0.0 and t < win_in:
        w = ease_smoother(t / win_in)
        out = blend_frames(f_start, out, w, HIDDEN)
    if win_out > 0.0 and t > dur - win_out:
        w = ease_smoother((dur - t) / win_out)
        out = blend_frames(f_end, out, w, HIDDEN)
    if t <= 1e-6:
        return blend_frames(f_start, f_start, 0.0, HIDDEN)
    if t >= dur - 1e-6:
        return blend_frames(f_end, f_end, 0.0, HIDDEN)
    return out


# ─────────────────────────────────────────────────────────────────────────────
# 2. ATTACK (1.30s — Real Heavy Naval Broadside Recoil!)
# ─────────────────────────────────────────────────────────────────────────────

def attack(t: float) -> Frame:
    DUR = 1.30
    f = idle_loop(t)
    t_shots = (0.36, 0.50, 0.64)

    # Run-Out Anticipation (0..0.22s): hull heels subtly back on a swell trough while all 3 barrels slide +5px OUT!
    ant = hold(t, 0.02, 0.22, 0.34, 0.42)
    roll_sum = 0.0
    dip_sum = 0.0
    mast_sum = 0.0
    for idx, ts in enumerate(t_shots, start=1):
        rk, dp, mw = _apply_cannon_shot(
            f, t, ts, idx,
            t_runout_start=0.02, t_runout_done=0.22,
            smoke_scale=1.18, is_rapid=False,
        )
        roll_sum += rk
        dip_sum += dp
        mast_sum += mw

    # Distinct weighty staggered hull recoil roll & damped wave rebound!
    rebound = kick_win(t, 0.64, 1.26, freq=1.9, damp=3.8)
    shud = math.sin(t * 46.0) * 0.75 * clamp(dip_sum, 0.0, 1.5)
    hull_r = 3.2 * ant - 3.6 * roll_sum + 2.8 * rebound + shud * 0.45
    hull_y = -5.5 * ant - 8.2 * dip_sum + 5.4 * rebound
    hull_x = -4.5 * ant - 8.6 * dip_sum + 3.6 * rebound

    f.P.add('hull_heave', x=hull_x, y=hull_y)
    f.P.add('hull_master', r=hull_r)
    f.P.add('hull_rigid', shx=clamp(-1.35 * dip_sum + 0.85 * ant, -2.25, 2.25), sy=-0.014 * clamp(dip_sum, 0.0, 1.3))
    f.P.add('prow_crest_b', r=2.0 * kick_win(t, 0.64, 1.12, freq=4.8, damp=6.0))

    # Brief weighty staggered mast whip trailing each cannon blast!
    mast_whip = -2.8 * ant + 3.6 * clamp(mast_sum, 0.0, 2.1)
    f.P.add('mast_aft_base',  r=mast_whip * 0.46)
    f.P.add('mast_aft_top',   r=mast_whip * 0.84 + shud)
    f.P.add('mast_fore_base', r=mast_whip * 0.42)
    f.P.add('mast_fore_top',  r=mast_whip * 0.74 - shud * 0.75)
    f.P.add('bowsprit_tip',   r=-mast_whip * 0.34)

    # Sails billow outward from staggered broadside concussion!
    gust = bump(t, 0.35, 0.62, 1.12)
    for ri in (1, 2, 3):
        for col in ('l', 'c', 'r'):
            f.P.add(f'smain_{ri}{col}', x=(6.0 * ri) * gust, y=(1.6 * ri) * gust)
    for bn in ('saft_bot_l', 'saft_bot_r', 'sfore_2l', 'sfore_2c', 'sfore_2r'):
        f.P.add(bn, x=12.5 * gust + 4.4 * kick_win(t, 0.36, 1.20, freq=4.0, damp=4.2), y=4.2 * gust)
    f.P.add('sjib_mid_u', x=-3.6 * gust, y=-2.8 * gust)
    f.P.add('sjib_mid_l', x=-5.0 * gust, y=-4.0 * gust)
    f.P.add('sjib_clew',  x=-6.8 * gust - 2.6 * kick_win(t, 0.36, 1.20, freq=4.0, damp=4.2), y=-5.0 * gust)

    # Stern lantern & pulleys jolt with recoil, pennants crack!
    p_jolt = kick_win(t, 0.36, 1.26, freq=2.6, damp=3.0)
    f.P.add('stern_lantern_b', r=16.5 * dip_sum + 20.0 * p_jolt)
    f.P.add('pulley_aft_rope_b', r=-8.0 * ant + 14.0 * dip_sum + 12.5 * p_jolt)
    f.P.add('pulley_aft_wheel_b', r=10.5 * p_jolt)
    f.P.add('pulley_fore_rope_b', r=-7.5 * ant + 13.0 * dip_sum + 13.5 * kick_win(t, 0.50, 1.26, freq=2.7, damp=3.0))
    f.P.add('pulley_fore_wheel_b', r=-11.0 * p_jolt)
    f.P.add('pennant_aft_2', r=-14.0 * gust)
    f.P.add('pennant_aft_3', r=18.5 * kick_win(t, 0.36, 1.22, freq=5.2, damp=3.8))
    f.P.add('pennant_fore_2', r=-15.0 * gust)
    f.P.add('pennant_fore_3', r=20.0 * kick_win(t, 0.50, 1.22, freq=5.4, damp=3.8))

    f.P.add('funnel_lip', sx=0.090 * dip_sum, sy=-0.065 * dip_sum)
    f.rgba('stern_window_glow', 1.0, 0.96, 0.78, clamp(0.28 + 0.38 * dip_sum))
    _apply_waterline(f, (t / 3.2) % 1.0, chop=1.15 + 1.05 * dip_sum, surge_y=6.8 * dip_sum)
    _apply_bow_spray(f, (t / 3.2) % 1.0, hull_x=hull_x, hull_y=hull_y, intensity=0.92, burst_boost=0.40 * clamp(dip_sum, 0.0, 1.0))

    return _edge_blend(f, t, DUR, _IDLE0, _IDLE0, win_in=0.05, win_out=0.20)


# ─────────────────────────────────────────────────────────────────────────────
# 3. ATTACK_RAPID (1.55s — Heavy Fury Double Broadside Volley: 1-2-3-1-2-3!)
# ─────────────────────────────────────────────────────────────────────────────

def attack_rapid(t: float) -> Frame:
    DUR = 1.55
    f = idle_loop(t)
    volley_a = (0.25, 0.37, 0.49)
    volley_b = (0.77, 0.89, 1.01)

    ant = hold(t, 0.02, 0.18, 0.24, 0.30)
    mid_reload = bump(t, 0.54, 0.67, 0.77)
    roll_sum = 0.0
    dip_sum = 0.0
    mast_sum = 0.0
    for idx, ts in enumerate(volley_a, start=1):
        rk, dp, mw = _apply_cannon_shot(
            f, t, ts, idx,
            t_runout_start=0.02, t_runout_done=0.18,
            smoke_scale=1.10, is_rapid=True,
        )
        roll_sum += rk; dip_sum += dp; mast_sum += mw
    for idx, ts in enumerate(volley_b, start=1):
        rk, dp, mw = _apply_cannon_shot(
            f, t, ts, idx,
            t_runout_start=0.56, t_runout_done=0.72,
            smoke_scale=1.28, is_rapid=True,
        )
        roll_sum += rk; dip_sum += dp; mast_sum += mw

    fury_env = hold(t, 0.18, 0.28, 1.08, 1.42)
    rebound = kick_win(t, 1.01, 1.52, freq=2.0, damp=3.6)
    hull_r = 3.8 * ant + 3.0 * mid_reload - 3.8 * roll_sum + 3.4 * rebound
    hull_y = -6.0 * ant + 5.5 * mid_reload - 9.0 * clamp(dip_sum, 0.0, 2.0) + 5.8 * rebound
    hull_x = -5.5 * ant - 10.5 * clamp(dip_sum, 0.0, 2.0) + 4.2 * rebound

    f.P.add('hull_heave', x=hull_x, y=hull_y)
    f.P.add('hull_master', r=hull_r)
    f.P.add('hull_rigid', shx=clamp(-1.35 * dip_sum + 0.90 * ant, -2.30, 2.30), sy=-0.015 * clamp(dip_sum, 0.0, 1.2))

    # Heavy coal-boiler surge
    f.P.add('funnel_base', r=-2.4 * fury_env + 1.8 * math.sin(t * 30.0) * fury_env)
    f.P.add('funnel_lip', sx=0.11 * fury_env * (0.6 + 0.4 * math.sin(t * 34.0)), sy=-0.075 * fury_env)
    _apply_slipstream_smoke(
        f, (t * 0.95) % 1.0,
        speed_x=185.0, rise_y=188.0,
        scale_base=0.44, scale_grow=1.08, max_alpha=0.88,
        rgb=(0.94, 0.91, 0.86), wobble_amp=12.0,
    )

    shud = math.sin(t * 38.0) * 1.2 * fury_env
    whip = -3.0 * ant + 3.8 * clamp(mast_sum, 0.0, 2.2) + 3.8 * kick_win(t, 0.77, 1.50, freq=2.5, damp=3.5)
    f.P.add('mast_aft_base',  r=whip * 0.46 + shud * 0.40)
    f.P.add('mast_aft_top',   r=whip * 0.80 + shud)
    f.P.add('mast_fore_base', r=whip * 0.42 - shud * 0.35)
    f.P.add('mast_fore_top',  r=whip * 0.70 - shud * 0.70)
    f.P.add('bowsprit_tip',   r=-whip * 0.34 + shud * 0.45)

    for ri in (1, 2, 3):
        for col in ('l', 'c', 'r'):
            f.P.add(f'smain_{ri}{col}', x=(6.2 * ri) * fury_env, y=(1.6 * ri) * fury_env)
    for bn in ('saft_bot_l', 'saft_bot_r', 'sfore_2l', 'sfore_2c', 'sfore_2r'):
        f.P.add(bn, x=13.0 * fury_env + 3.8 * shud, y=4.0 * fury_env)
    f.P.add('sjib_mid_u', x=-3.8 * fury_env, y=-3.0 * fury_env)
    f.P.add('sjib_mid_l', x=-5.2 * fury_env, y=-4.2 * fury_env)
    f.P.add('sjib_clew',  x=-7.4 * fury_env - 2.4 * shud, y=-5.4 * fury_env)

    j1 = kick_win(t, 0.25, 1.50, freq=3.0, damp=2.5)
    j2 = kick_win(t, 0.77, 1.50, freq=3.2, damp=2.6)
    f.P.add('stern_lantern_b', r=18.5 * clamp(dip_sum, 0.0, 1.5) + 20.0 * j1 + 15.0 * j2)
    f.P.add('pulley_aft_rope_b', r=14.0 * clamp(dip_sum, 0.0, 1.5) + 13.0 * j1 + 10.5 * j2)
    f.P.add('pulley_fore_rope_b', r=13.5 * clamp(dip_sum, 0.0, 1.5) + 12.5 * j2 + 9.5 * j1)
    f.P.add('pennant_aft_2', r=-16.5 * fury_env + 6.5 * shud)
    f.P.add('pennant_fore_2', r=-17.5 * fury_env - 6.5 * shud)

    f.rgba('stern_window_glow', 1.0, 0.92, 0.66, clamp(0.30 + 0.44 * fury_env))
    _apply_waterline(f, (t / 3.2) % 1.0, chop=1.15 + 1.35 * fury_env, surge_y=8.2 * clamp(dip_sum, 0.0, 1.5))
    _apply_bow_spray(f, (t / 3.2) % 1.0, hull_x=hull_x, hull_y=hull_y, intensity=0.95, burst_boost=0.52 * fury_env)

    return _edge_blend(f, t, DUR, _IDLE0, _IDLE0, win_in=0.05, win_out=0.22)


# ─────────────────────────────────────────────────────────────────────────────
# 4. SUMMON (1.20s — Boarding Whistle! Brass Ripples + Steam Vent + Taut Spinning Pulleys!)
# ─────────────────────────────────────────────────────────────────────────────

def summon(t: float) -> Frame:
    DUR = 1.20
    f = idle_loop(t)

    dip = bump(t, 0.03, 0.22, 0.34)
    swell = hold(t, 0.24, 0.42, 0.72, 1.08)
    # Rhythmic dual steam-whistle pressure blasts synced with `summon_horn` @ 0.36s!
    blast1 = pulse_sharp(t, 0.34, 0.42, 0.68)
    blast2 = pulse_sharp(t, 0.52, 0.60, 0.88)
    blast = clamp(blast1 + 0.85 * blast2, 0.0, 1.25)

    hull_x = 9.0 * swell - 5.0 * dip
    hull_y = 14.5 * swell - 8.0 * dip
    f.P.add('hull_heave', x=hull_x, y=hull_y)
    f.P.add('hull_master', r=6.0 * swell - 3.4 * dip + 2.0 * kick_win(t, 0.72, 1.16, freq=2.0, damp=4.2))
    f.P.add('hull_rigid', shx=clamp(1.5 * swell - 0.9 * dip, -2.0, 2.0))

    # Crisp heavy brass whistle ripples + rhythmic venting boiler steam!
    vib = math.sin(t * 60.0) * 1.5 * blast
    f.P.add('funnel_base', r=2.2 * dip - 3.4 * blast + vib * 0.40, sx=-0.04 * dip + 0.07 * blast, sy=-0.08 * dip + 0.14 * blast)
    f.P.add('funnel_lip', sx=0.19 * blast, sy=0.09 * blast - 0.06 * dip, y=4.5 * blast)
    _apply_horn_blast(f, t, 0.36, strength=1.08)
    _apply_slipstream_smoke(
        f, (t * 0.96 + 0.10) % 1.0,
        speed_x=176.0, rise_y=200.0,
        scale_base=0.48, scale_grow=1.18, max_alpha=0.90,
        rgb=(1.0, 0.99, 0.95), wobble_amp=9.0,
    )

    # BOTH hanging brass pulley sheaves yank taut & spin crisply in sync with boarding cable launch!
    yank = hold(t, 0.28, 0.38, 0.74, 1.06)
    spin_a = 145.0 * ease_out(seg(t, 0.36, 0.96)) * (1.0 - ease(seg(t, 0.92, 1.16)))
    spin_b = -155.0 * ease_out(seg(t, 0.40, 0.98)) * (1.0 - ease(seg(t, 0.94, 1.16)))
    f.P.add('pulley_aft_rope_b', r=-18.5 * yank + 9.5 * kick_win(t, 0.36, 1.12, freq=3.6, damp=3.2), sy=0.09 * yank)
    f.P.add('pulley_aft_wheel_b', r=spin_a, s=0.09 * blast)
    f.P.add('pulley_fore_rope_b', r=19.5 * yank - 10.0 * kick_win(t, 0.40, 1.14, freq=3.8, damp=3.2), sy=0.09 * yank)
    f.P.add('pulley_fore_wheel_b', r=spin_b, s=0.09 * blast)

    # Masts bow forward authoritatively, sails snap taut!
    f.P.add('mast_aft_base',  r=-3.2 * swell + 2.2 * dip)
    f.P.add('mast_aft_top',   r=-4.2 * swell + 2.8 * kick_win(t, 0.36, 1.10, freq=2.6, damp=4.0))
    f.P.add('mast_fore_base', r=-3.6 * swell + 2.4 * dip)
    f.P.add('mast_fore_top',  r=-4.8 * swell + 3.2 * kick_win(t, 0.40, 1.12, freq=2.6, damp=4.0))
    f.P.add('bowsprit_tip',   r=4.0 * swell)

    _apply_wind_sails(f, (t / 1.20) % 1.0, amp=0.60 * swell, gust_offset_x=13.0 * swell, gust_offset_y=4.0 * swell, flutter_mult=1.6)
    _apply_pennants(f, (t / 0.80) % 1.0, amp=0.90 * swell, snap_lift=1.45 * swell)

    f.P.add('stern_lantern_b', r=-15.5 * swell + 13.0 * kick_win(t, 0.36, 1.14, freq=2.5, damp=3.2))
    f.rgba('stern_window_glow', 1.0, 0.96, 0.80, clamp(0.28 + 0.44 * blast))
    _apply_waterline(f, (t / 3.2) % 1.0, chop=1.15 + 1.00 * swell, surge_y=6.5 * swell)
    _apply_bow_spray(f, (t / 3.2) % 1.0, hull_x=hull_x, hull_y=hull_y, intensity=0.95, burst_boost=0.60 * swell)

    return _edge_blend(f, t, DUR, _IDLE0, _IDLE0, win_in=0.06, win_out=0.20)


# ─────────────────────────────────────────────────────────────────────────────
# 5. STUN_ENTER (0.78s — Cable Tension Lost! Violent +11.5 deg Heel + Opposing Mast Snap!)
# ─────────────────────────────────────────────────────────────────────────────

def stun_enter(t: float) -> Frame:
    DUR = 0.78
    u = clamp(t / DUR)
    base = blend_frames(_IDLE0, _REEL0, ease_smoother(seg(u, 0.18, 0.94)), HIDDEN)

    snap = pulse_sharp(t, 0.03, 0.14, 0.56)
    whip_osc = kick_win(t, 0.07, 0.75, freq=3.4, damp=3.1)

    # Sudden loss of cable tension heels the ship VIOLENTLY BACK (+11.5 deg bow-up recoil!),
    # then slams heavily down into the trough (-7.0 deg)!
    pitch_add = key(t,
        (0.00,  0.0),
        (0.08,  4.8),
        (0.19, 11.6),    # violent cable-release heel-back!
        (0.42, -7.0),    # heavy trough slam!
        (0.60,  2.4),
        (0.78,  0.0),
    )
    heave_add = key(t,
        (0.00,   0.0),
        (0.18,  12.0),
        (0.42, -16.5),
        (0.60,   3.5),
        (0.78,   0.0),
    )
    base.P.add('hull_heave', x=-13.5 * snap + 7.2 * whip_osc, y=heave_add)
    base.P.add('hull_master', r=pitch_add)
    base.P.add('hull_rigid', shx=clamp(2.15 * snap - 1.35 * whip_osc, -2.30, 2.30))

    # Opposing flexible timber mast snap (aft sternward +13.2 deg, fore bowward -12.0 deg, then cross!)
    mw_aft  = key(t, (0.00, 0.0), (0.16,  13.2), (0.38, -8.4), (0.58,  3.8), (0.78, 0.0))
    mw_fore = key(t, (0.00, 0.0), (0.14, -12.0), (0.36,  9.8), (0.56, -4.2), (0.78, 0.0))
    base.P.add('mast_aft_base',  r=mw_aft * 0.48)
    base.P.add('mast_aft_top',   r=mw_aft * 0.92)
    base.P.add('mast_fore_base', r=mw_fore * 0.48)
    base.P.add('mast_fore_top',  r=mw_fore * 0.92)
    base.P.add('bowsprit_tip',   r=mw_fore * 0.50)

    # Severed pulleys fly sharply upward + crisp ochre snapped-cable sparks!
    fly_up = bump(t, 0.03, 0.17, 0.54)
    base.P.add('pulley_aft_rope_b', r=44.0 * fly_up + 24.0 * whip_osc, sy=-0.20 * fly_up)
    base.P.add('pulley_aft_wheel_b', r=-38.0 * whip_osc)
    base.P.add('pulley_fore_rope_b', r=-46.0 * fly_up - 26.0 * whip_osc, sy=-0.20 * fly_up)
    base.P.add('pulley_fore_wheel_b', r=40.0 * whip_osc)
    _apply_stun_sparks(base, t, 0.05)

    # Stern lantern whips wildly
    base.P.add('stern_lantern_b', r=-36.0 * fly_up + 30.0 * whip_osc)

    # Sails visibly lose wind tautness & collapse inward!
    collapse = ease_out(seg(t, 0.08, 0.44)) * (1.0 - ease(seg(t, 0.56, 0.78)))
    for ri in (1, 2, 3):
        for ci, col in enumerate(('l', 'c', 'r')):
            pinch = (5.6 if ci == 0 else (-5.8 if ci == 2 else -2.5)) * collapse
            base.P.add(f'smain_{ri}{col}', x=-5.2 * ri * collapse + pinch + 5.2 * whip_osc, y=-4.6 * ri * collapse)
    for bn in ('saft_bot_l', 'saft_bot_r', 'sfore_2l', 'sfore_2c', 'sfore_2r', 'sjib_clew'):
        base.P.add(bn, x=-13.0 * collapse + 6.0 * whip_osc, y=-9.2 * collapse)

    base.P.add('pennant_aft_1', r=20.0 * whip_osc)
    base.P.add('pennant_aft_2', r=-28.0 * whip_osc)
    base.P.add('pennant_aft_3', r=34.0 * whip_osc)
    base.P.add('pennant_fore_1', r=-22.0 * whip_osc)
    base.P.add('pennant_fore_2', r=30.0 * whip_osc)
    base.P.add('pennant_fore_3', r=-34.0 * whip_osc)

    # Crisp fast-dissipating bow/broadside spray burst on trough slam @ 0.36..0.72s (ZERO giant scallop wall!)
    slam_sp = bump(t, 0.32, 0.44, 0.72)
    base.P.add('foam_crest_a', y=6.5 * slam_sp, sy=0.58 * slam_sp)
    base.P.add('foam_crest_b', y=8.5 * slam_sp, sy=0.70 * slam_sp)
    base.rgba('water_foam_crest_a', 1.0, 1.0, 1.0, clamp(0.42 + 0.46 * slam_sp))
    base.rgba('water_foam_crest_b', 1.0, 1.0, 1.0, clamp(0.46 + 0.44 * slam_sp))
    _apply_spray_plume(
        base, t, 'vfx_splash_b', 'sink_splash_b',
        t_start=0.35, dur=0.36,
        x0=28.0, x_shear=46.0, y_rise=42.0,
        sx_peak=0.72, sy_peak=0.68, rot_shear=-14.0, max_alpha=0.72,
    )
    _apply_bow_spray(base, u, hull_x=-6.0 * snap, hull_y=heave_add * 0.5, intensity=0.45, burst_boost=0.68 * slam_sp)

    return _edge_blend(base, t, DUR, _IDLE0, _REEL0, win_in=0.04, win_out=0.12)


# ─────────────────────────────────────────────────────────────────────────────
# 7. STUN_RECOVER (0.75s — Heavy Righting Roll + Brass Whistle + Sails Snap Taut!)
# ─────────────────────────────────────────────────────────────────────────────

def stun_recover(t: float) -> Frame:
    DUR = 0.75
    u = clamp(t / DUR)
    base = blend_frames(_REEL0, _IDLE0, ease_smoother(seg(u, 0.14, 0.88)), HIDDEN)

    dip = bump(t, 0.02, 0.16, 0.28)
    snap_up = bump(t, 0.19, 0.39, 0.70)
    hull_x = 10.5 * snap_up - 4.5 * dip
    hull_y = 16.0 * snap_up - 7.5 * dip
    base.P.add('hull_heave', x=hull_x, y=hull_y)
    base.P.add('hull_master', r=-4.2 * dip + 6.2 * snap_up + 2.0 * kick_win(t, 0.39, 0.72, freq=2.5, damp=4.8))
    base.P.add('hull_rigid', shx=clamp(1.6 * snap_up - 0.9 * dip, -2.05, 2.05))

    # Crisp double boiler steam vent + sleek broken-arc brass whistle ripples!
    b1 = pulse_sharp(t, 0.20, 0.27, 0.42)
    b2 = pulse_sharp(t, 0.38, 0.45, 0.65)
    bt = b1 + b2
    base.P.add('funnel_base', sy=0.13 * bt, sx=-0.05 * bt)
    base.P.add('funnel_lip', sx=0.19 * bt, sy=-0.08 * bt + 0.08 * snap_up)
    _apply_horn_blast(base, t, 0.22, strength=0.86)
    _apply_slipstream_smoke(
        base, (t * 1.35 + 0.08) % 1.0,
        speed_x=180.0, rise_y=195.0,
        scale_base=0.46, scale_grow=1.14, max_alpha=0.90,
        rgb=(1.0, 0.98, 0.94), wobble_amp=10.0,
    )

    # Sails SNAP taut & crisp forward!
    for ri in (1, 2, 3):
        for col in ('l', 'c', 'r'):
            base.P.add(f'smain_{ri}{col}', x=(6.5 * ri) * snap_up, y=(2.0 * ri) * snap_up)
    for bn in ('saft_bot_l', 'saft_bot_r', 'sfore_2l', 'sfore_2c', 'sfore_2r'):
        base.P.add(bn, x=13.0 * snap_up, y=4.6 * snap_up)
    base.P.add('sjib_mid_u', x=-3.0 * snap_up, y=-2.5 * snap_up)
    base.P.add('sjib_mid_l', x=-4.5 * snap_up, y=-3.8 * snap_up)
    base.P.add('sjib_clew',  x=-6.5 * snap_up, y=-4.8 * snap_up)

    # All 3 bronze cannons smoothly run forward gleaming (+5px) back into battle battery!
    runout = bump(t, 0.24, 0.44, 0.70)
    for idx in (1, 2, 3):
        dx_c = -2.4 if idx != 3 else 2.4
        base.P.add(f'cannon_{idx}_b', sx=0.09 * runout, sy=0.03 * runout, x=dx_c * runout)

    settle = kick_win(t, 0.34, 0.72, freq=2.8, damp=4.0)
    base.P.add('mast_aft_top', r=-4.6 * snap_up + 2.8 * settle)
    base.P.add('mast_fore_top', r=-5.2 * snap_up + 3.2 * settle)
    base.P.add('pulley_aft_rope_b', r=-14.5 * snap_up + 10.5 * settle)
    base.P.add('pulley_fore_rope_b', r=14.5 * snap_up - 10.5 * settle)
    base.P.add('stern_lantern_b', r=-17.5 * snap_up + 13.5 * settle)
    base.rgba('stern_window_glow', 1.0, 0.96, 0.76, clamp(0.28 + 0.42 * snap_up))
    _apply_bow_spray(base, u, hull_x=hull_x, hull_y=hull_y, intensity=0.82, burst_boost=0.58 * snap_up)

    return _edge_blend(base, t, DUR, _REEL0, _IDLE0, win_in=0.04, win_out=0.12)


# ─────────────────────────────────────────────────────────────────────────────
# 8. HURT (0.48s — Directional Cannon-Hit Shudder + Flexible Mast Whip, ZERO Pink Foam!)
# ─────────────────────────────────────────────────────────────────────────────

def hurt(t: float) -> Frame:
    DUR = 0.48
    f = idle_loop(t)

    hit = pulse_sharp(t, 0.00, 0.062, 0.33)
    shud = kick_win(t, 0.02, 0.46, freq=7.2, damp=6.6)
    osc = kick_win(t, 0.05, 0.47, freq=3.2, damp=4.5)

    hull_x = 12.5 * hit + 4.8 * shud
    hull_y = -9.5 * hit + 4.6 * osc
    f.P.add('hull_heave', x=hull_x, y=hull_y)
    f.P.add('hull_master', r=-6.2 * hit + 3.8 * osc)
    f.P.add('hull_rigid', shx=clamp(2.15 * hit + 0.85 * shud, -2.30, 2.30), sx=-0.014 * hit, sy=0.012 * hit)
    f.P.add('prow_crest_b', r=-4.8 * hit + 3.4 * shud)

    # Sharp directional out-of-phase flexible mast whip damped smoothly back to wave phase!
    f.P.add('mast_aft_base',  r=4.6 * hit - 3.2 * osc)
    f.P.add('mast_aft_top',   r=8.6 * hit - 5.8 * osc + 2.2 * shud)
    f.P.add('mast_fore_base', r=5.4 * hit - 3.8 * kick_win(t, 0.08, 0.47, freq=3.4, damp=4.6))
    f.P.add('mast_fore_top',  r=9.8 * hit - 6.6 * kick_win(t, 0.08, 0.47, freq=3.4, damp=4.6))
    f.P.add('bowsprit_tip',   r=-6.2 * hit + 4.5 * osc)

    # Lantern & pulleys whip inertially against hit
    f.P.add('stern_lantern_b', r=28.0 * hit - 24.0 * osc)
    f.P.add('pulley_aft_rope_b', r=19.0 * hit - 16.0 * osc)
    f.P.add('pulley_aft_wheel_b', r=-16.0 * osc)
    f.P.add('pulley_fore_rope_b', r=22.0 * hit - 18.0 * kick_win(t, 0.07, 0.47, freq=3.4, damp=4.4))
    f.P.add('pulley_fore_wheel_b', r=18.0 * osc)

    # Sail rattle & pennant crack
    for ri in (1, 2, 3):
        for col in ('l', 'c', 'r'):
            f.P.add(f'smain_{ri}{col}', x=-4.4 * ri * hit + 3.6 * shud, y=-1.8 * ri * hit)
    f.P.add('pennant_aft_2', r=17.5 * shud)
    f.P.add('pennant_fore_2', r=-19.5 * shud)

    for idx in (1, 2, 3):
        f.P.add(f'cannon_{idx}_b', sx=-0.10 * hit, r=(3.6 if idx != 3 else -3.6) * shud)

    # Subtle warm impact flash strictly on SHIP slots (NEVER tinting water foam pink!)
    fl = bump(t, 0.0, 0.052, 0.16)
    if fl > 1e-4:
        for s in ALL_SHIP_SLOTS:
            if s == 'stern_window_glow':
                continue
            f.rgba(s, 1.0, 1.0 - 0.15 * fl, 1.0 - 0.18 * fl, 1.0)

    _apply_waterline(f, (t / 3.2) % 1.0, chop=1.15 + 1.50 * hit, surge_y=8.5 * hit)
    _apply_bow_spray(f, (t / 3.2) % 1.0, hull_x=hull_x, hull_y=hull_y, intensity=0.92, burst_boost=0.55 * hit)

    return _edge_blend(f, t, DUR, _IDLE0, _IDLE0, win_in=0.02, win_out=0.10)


# ─────────────────────────────────────────────────────────────────────────────
# 9. DIE (1.85s — V3 3-Stage Titanic Submersion + Evolving Short-Lived Spray Plumes!)
# ─────────────────────────────────────────────────────────────────────────────

def die(t: float) -> Frame:
    DUR = 1.85
    f = Frame()
    u = clamp(t / DUR)

    # ── Stage 1 (0.00..0.46s): Structural Timber Break! ──────────────────────
    #   - Violent midship keel jolt cracks the hull: foremast breaks FORWARD (-36 deg) &
    #     aftmast snaps BACKWARD (+30 deg), 4 broken hull planks tumble asynchronously, and
    #     dense dark boiler smoke erupts from the funnel!
    # ── Stage 2 (0.46..1.45s, event `sink_splash` @ 0.72s): Real Heavy Titanic Submersion! ──
    #   - Hull pitches heavily bow-up (+24..+27.5 deg) and GENUINELY SINKS DOWNWARD
    #     (hull_y descends smoothly -18px -> -268px -> -288px below waterline; cleanly masked
    #     by ThingsCorsairSillOccluder in live combat!).
    # ── Stage 3 (Staggered Short-Lived Asymmetric Spray Plumes + Rising Boiler Steam): ──
    #   - 3 evolving asymmetric angular gouache spray plumes erupt rapidly at t=0.50s, 0.78s,
    #     1.08s, arc upward, shear outward, and dissipate within 0.40..0.42s each (ZERO frozen
    #     scallops!). Flooded-boiler steam rises skyward and fades smoothly to alpha==0.0000!
    hit1 = pulse_sharp(t, 0.0, 0.082, 0.40)
    shud = kick_win(t, 0.03, 0.56, freq=6.8, damp=4.2)
    s2 = ease_in(seg(t, 0.50, 1.54))

    # Real heavy stern-down / bow-up pitch (+24..+27.5 deg)
    hull_r = key(t,
        (0.00,  0.0),
        (0.09, -6.2),    # violent midship keel crack shock!
        (0.26, -1.2),    # brief timber-snap recoil hang
        (0.46,  6.5),    # stern floods & lists heavy!
        (0.72, 17.5),    # heavy stern plunge (`sink_splash`)!
        (1.00, 24.8),    # bow pitched high skyward (+24.8 deg)!
        (1.28, 27.2),    # steep Titanic submersion angle (+27.2 deg)!
        (1.52, 27.5),
        (1.85, 27.0),
    ) + 1.6 * shud

    # GENUINE heavy downward submersion (-268px @ 1.45s -> -288px @ 1.85s below waterline!)
    hull_y = key(t,
        (0.00,    0.0),
        (0.10,  -11.0),
        (0.28,   -5.5),
        (0.46,  -18.0),
        (0.72,  -76.0),
        (1.00, -156.0),
        (1.25, -224.0),
        (1.45, -268.0),
        (1.70, -286.0),
        (1.85, -288.0),
    )
    hull_x = key(t,
        (0.00,   0.0),
        (0.11,   8.5),
        (0.46,  -4.0),
        (1.05, -26.0),
        (1.50, -40.0),
        (1.85, -44.0),
    )
    f.P.add('hull_heave', x=hull_x, y=hull_y)
    f.P.add('hull_master', r=hull_r)
    f.P.add('hull_rigid', shx=clamp(2.05 * hit1 + 0.75 * shud, -2.30, 2.30))

    # DRAMATIC OPPOSING MAST FRACTURE IN STAGE 1 (0.06..0.46s)!
    # Foremast breaks FORWARD (-36.0 deg CW: -15.5 base + -20.5 top)!
    # Aftmast snaps BACKWARD (+30.0 deg CCW: +13.0 base + +17.0 top)!
    crack = ease_out(seg(t, 0.06, 0.46))
    drag = ease(seg(t, 0.46, 1.38))
    r_aft_b  =  13.0 * crack + 2.5 * drag + 2.0 * shud
    r_aft_t  =  17.0 * crack + 3.0 * drag + 2.8 * shud
    r_fore_b = -15.5 * crack - 2.5 * drag - 2.0 * shud
    r_fore_t = -20.5 * crack - 3.5 * drag - 2.6 * shud
    f.P.add('mast_aft_base',  r=r_aft_b)
    f.P.add('mast_aft_top',   r=r_aft_t)
    f.P.add('mast_fore_base', r=r_fore_b)
    f.P.add('mast_fore_top',  r=r_fore_t)

    # Bowsprit bends downward under snapped forestay load so `sail_jib_cream` stays 100% inversion-free!
    f.P.add('bowsprit_base', r=-7.2 * crack - 2.2 * drag)
    f.P.add('bowsprit_tip',  r=-9.5 * crack - 3.0 * drag)

    # Sails collapse & drape heavily downward as masts fracture (tuned strictly for ZERO mesh inversions!)
    col_p = ease_out(seg(t, 0.06, 0.62))
    flut = math.sin(t * 24.0) * (1.0 - s2)
    for ri, sgx, sgy in ((1, -6.0, -8.0), (2, -10.5, -14.0), (3, -9.5, -12.5)):
        for ci, col in enumerate(('l', 'c', 'r')):
            pinch_x = (4.5 if ci == 0 else (-4.5 if ci == 2 else 0.0)) * col_p
            f.P.add(f'smain_{ri}{col}', x=sgx * col_p + pinch_x + 2.2 * flut, y=sgy * col_p)
    for bn, sgx, sgy in [
        ('saft_mid_l', -3.0, -7.5), ('saft_mid_r', -4.5, -6.5),
        ('saft_bot_l', -1.8, -12.0), ('saft_bot_r', -6.0, -10.5),
        ('sfore_1l', -3.5, -8.0), ('sfore_1c', -6.0, -9.5), ('sfore_1r', -7.5, -8.5),
        ('sfore_2l', -3.0, -12.5), ('sfore_2c', -6.8, -14.0), ('sfore_2r', -9.8, -11.5),
        # Keep jib belly gracefully clear of shortened forestay during -36 deg foremast break!
        ('sjib_mid_u', -8.0, -9.5), ('sjib_mid_l', -10.5, -12.5), ('sjib_clew', -13.5, -15.5),
    ]:
        f.P.add(bn, x=sgx * col_p + 1.8 * flut, y=sgy * col_p)

    # Pennants hang limp & slip last beneath waterline
    _apply_pennants(f, u, amp=0.40 * (1.0 - s2), droop=1.55 * col_p)

    # Lantern & brass pulleys dangle plausibly toward gravity
    f.P.add('stern_lantern_b', r=-hull_r * 0.90 + 26.0 * hit1 + 16.0 * shud)
    f.P.add('pulley_aft_rope_b', r=-(hull_r + r_aft_b + r_aft_t) * 0.84 + 24.0 * hit1 + 14.0 * shud)
    f.P.add('pulley_fore_rope_b', r=-(hull_r + r_fore_b + r_fore_t) * 0.84 - 22.0 * hit1 - 12.0 * shud)

    # Cannons slump lifelessly inward
    for idx in (1, 2, 3):
        f.P.add(f'cannon_{idx}_b', sx=-0.26 * col_p, r=(7.5 if idx != 3 else -7.5) * col_p)

    # ── 4 Asynchronous Tumbling Broken Hull Planks/Splinters (Stage 1 -> Splashdown!) ──
    # (bone, slot, t0, dur, vx_tot, v_up, g_drop, rot_tot, sc_base)
    debris_specs = [
        ('vfx_debris_1', 'debris_plank_1', 0.03, 0.86, -152.0, 390.0, 515.0, -520.0, 1.18),
        ('vfx_debris_2', 'debris_plank_2', 0.09, 0.92,  -28.0, 465.0, 575.0,  590.0, 1.22),
        ('vfx_debris_3', 'debris_plank_3', 0.14, 0.88,  138.0, 415.0, 535.0, -470.0, 1.16),
        ('vfx_debris_4', 'debris_plank_4', 0.20, 0.78, -196.0, 305.0, 425.0,  390.0, 1.12),
    ]
    for bn, sn, t0_d, dur_d, vx_d, vy_d, g_d, rot_d, sc_d in debris_specs:
        dd = t - t0_d
        if 0.0 <= dd < dur_d:
            ud = dd / dur_d
            dx_d = vx_d * ud
            dy_d = vy_d * ud - g_d * (ud * ud)
            al_d = ease_out(seg(ud, 0.0, 0.08)) * (1.0 - ease(seg(ud, 0.78, 1.0)))
            sc_v = sc_d * (0.68 + 0.34 * ease_out(seg(ud, 0.0, 0.14)))
            f.P.add(bn, r=rot_d * ud, x=dx_d, y=dy_d, sx=sc_v - 1.0, sy=sc_v - 1.0)
            f.rgba(sn, 1.0, 1.0, 1.0, al_d)

    # Snapped rigging sparks at both pulleys on initial timber break
    _apply_stun_sparks(f, t, 0.03, dur=0.22)

    # ── Dense Dark Boiler Smoke (Stage 1) -> Rising Flooded-Boiler Steam Bursts (Stage 2-3)! ──
    # Compensate ONLY the funnel's sinking drop since each puff erupted so steam rises organically
    # right out of the boiling waterline (y_world ~ +80..+240 px, NEVER teleporting to the top border)!
    f.P.add('funnel_lip', sx=0.18 * bump(t, 0.04, 0.22, 0.56) + 0.15 * bump(t, 0.68, 0.88, 1.24), sy=-0.10 * hit1)
    hr_rad = math.radians(hull_r)
    c_hr, s_hr = math.cos(-hr_rad), math.sin(-hr_rad)

    def _funnel_world_offset(wx_des: float, wy_des: float, y_ref_hull: float) -> tuple[float, float]:
        wy_comp = wy_des - (hull_y - y_ref_hull) * 0.90
        wx_comp = wx_des - hull_x * 0.55
        return (wx_comp * c_hr - wy_comp * s_hr, wx_comp * s_hr + wy_comp * c_hr)

    smoke_specs = [
        # (bone, slot, t0, dur, y_ref_hull, wx_drift, wy_rise, sc_grow, rgb)
        ('vfx_smoke_a', 'smoke_funnel_a', 0.03, 0.74,   -4.0,  -54.0, 138.0, 1.48, (0.20, 0.20, 0.24)),  # Stage 1 dark blast soot!
        ('vfx_smoke_b', 'smoke_funnel_b', 0.22, 0.82,  -12.0,  -84.0, 165.0, 1.65, (0.28, 0.29, 0.33)),  # Stage 1->2 heavy boiler smoke!
        ('vfx_smoke_c', 'smoke_funnel_c', 0.80, 0.96, -108.0, -102.0, 145.0, 1.85, (0.90, 0.95, 0.96)),  # Stage 2->3 rising flooded-boiler white steam!
    ]
    for bn, sn, t0_s, dur_s, yref, wx_m, wy_m, sc_m, rgb_s in smoke_specs:
        ds = t - t0_s
        if 0.0 <= ds < dur_s:
            us = ds / dur_s
            sc = 0.44 + sc_m * ease_out(us)
            al = 0.88 * ease_out(seg(us, 0.0, 0.14)) * (1.0 - ease(seg(us, 0.50, 1.0)))
            lx_s, ly_s = _funnel_world_offset(wx_m * us, wy_m * ease_out(us), yref)
            f.P.add(bn, r=-hull_r - 26.0 * us, x=lx_s, y=ly_s, sx=sc - 1.0, sy=sc - 1.0)
            f.rgba(sn, rgb_s[0], rgb_s[1], rgb_s[2], al)

    # ── Staggered Submergence Alpha (stays 100% solid above waterline, fades cleanly as each section goes deep under!) ──
    dark = 1.0 - 0.30 * ease(seg(t, 0.28, 1.24))
    a_stern = 1.0 - ease(seg(t, 0.66, 0.96))
    a_hull  = 1.0 - ease(seg(t, 0.88, 1.24))
    a_aft   = 1.0 - ease(seg(t, 1.08, 1.44))
    a_fore  = 1.0 - ease(seg(t, 1.30, 1.62))
    for s in R.SHIP_SLOTS_STERN:
        if s == 'stern_window_glow':
            f.rgba(s, 0.9, 0.48, 0.26, 0.22 * (1.0 - ease(seg(t, 0.08, 0.44))))
        else:
            f.rgba(s, dark, dark, dark * 1.04, a_stern)
    for s in R.SHIP_SLOTS_HULL:
        f.rgba(s, dark, dark, dark * 1.05, a_hull)
    for s in R.SHIP_SLOTS_AFT:
        f.rgba(s, dark, dark, dark * 1.05, a_aft)
    for s in R.SHIP_SLOTS_FORE:
        f.rgba(s, dark, dark, dark * 1.06, a_fore)

    # ── Waterline Foam Settling + 3 Evolving Short-Lived Asymmetric Spray Plumes (ZERO Frozen Scallops!) ──
    boil = hold(t, 0.46, 0.72, 1.28, 1.76)
    water_fade = 1.0 - ease(seg(t, 1.46, 1.83))
    _apply_waterline(f, u, chop=1.2 + 2.0 * boil, surge_y=12.0 * boil, alpha_mul=water_fade)
    _apply_bow_spray(f, u, hull_x=hull_x * 0.4, hull_y=0.0, intensity=0.55 * (1.0 - ease(seg(t, 0.90, 1.32))), burst_boost=0.45 * bump(t, 0.46, 0.72, 1.06))

    # Each asymmetric plume erupts rapidly, arcs upward, shears outward, and dissipates completely in 0.40..0.42s!
    # Plume 1 (t=0.50..0.92s): Stern plunge spray shearing UP-LEFT!
    _apply_spray_plume(
        f, t, 'vfx_splash_a', 'sink_splash_a',
        t_start=0.50, dur=0.42,
        x0=10.0, x_shear=-66.0, y_rise=56.0,
        sx_peak=1.18, sy_peak=1.16, rot_shear=14.0, max_alpha=0.88,
    )
    # Plume 2 (t=0.78..1.20s): Midship keel-flood geyser shooting UP & shearing apart!
    _apply_spray_plume(
        f, t, 'vfx_splash_c', 'sink_splash_c',
        t_start=0.78, dur=0.42,
        x0=-6.0, x_shear=-24.0, y_rise=68.0,
        sx_peak=1.24, sy_peak=1.26, rot_shear=8.0, max_alpha=0.90,
    )
    # Plume 3 (t=1.08..1.48s): Bow/foredeck submersion spray fan bursting UP-RIGHT!
    _apply_spray_plume(
        f, t, 'vfx_splash_b', 'sink_splash_b',
        t_start=1.08, dur=0.40,
        x0=-12.0, x_shear=54.0, y_rise=52.0,
        sx_peak=1.12, sy_peak=1.10, rot_shear=-14.0, max_alpha=0.84,
    )

    if t < 0.07:
        f = blend_frames(_IDLE0, f, ease_smoother(t / 0.07), HIDDEN)
    if t >= DUR - 1e-6:
        # Exact silent vanished aftermath: alpha == 0.0000 across ALL slots!
        for s in R.ORDER:
            f.rgba(s, dark, dark, dark, 0.0)
    return f


_DIE_END = die(1.85)


# ─────────────────────────────────────────────────────────────────────────────
# 10. CAST (1.15s — Authoritative Naval Signal-Horn Command!)
# ─────────────────────────────────────────────────────────────────────────────

def cast(t: float) -> Frame:
    DUR = 1.15
    f = idle_loop(t)
    dip = bump(t, 0.04, 0.20, 0.32)
    rise = hold(t, 0.22, 0.40, 0.66, 1.04)
    blast = pulse_sharp(t, 0.32, 0.41, 0.82)

    hull_x = 7.5 * rise - 4.0 * dip
    hull_y = 12.0 * rise - 6.5 * dip
    f.P.add('hull_heave', x=hull_x, y=hull_y)
    f.P.add('hull_master', r=5.4 * rise - 2.8 * dip)
    f.P.add('hull_rigid', shx=clamp(1.3 * rise, -2.0, 2.0))
    f.P.add('funnel_base', sy=0.14 * blast - 0.07 * dip, sx=0.06 * blast)
    f.P.add('funnel_lip', sx=0.18 * blast, sy=0.09 * blast)
    _apply_horn_blast(f, t, 0.34, strength=1.02)

    f.P.add('mast_aft_top', r=-3.8 * rise + 2.4 * dip)
    f.P.add('mast_fore_top', r=-4.4 * rise + 2.6 * dip)
    f.P.add('pulley_aft_rope_b', r=-11.5 * rise)
    f.P.add('pulley_fore_rope_b', r=12.0 * rise)
    f.P.add('stern_lantern_b', r=-14.0 * rise + 11.0 * kick_win(t, 0.34, 1.10, freq=2.6, damp=3.6))
    _apply_wind_sails(f, (t / 1.15) % 1.0, amp=0.55 * rise, gust_offset_x=10.5 * rise, gust_offset_y=3.2 * rise)
    _apply_pennants(f, (t / 0.85) % 1.0, amp=0.80 * rise, snap_lift=1.25 * rise)
    f.rgba('stern_window_glow', 1.0, 0.98, 0.82, clamp(0.30 + 0.50 * blast))
    _apply_waterline(f, (t / 3.2) % 1.0, chop=1.15 + 0.85 * rise, surge_y=5.2 * rise)
    _apply_bow_spray(f, (t / 3.2) % 1.0, hull_x=hull_x, hull_y=hull_y, intensity=0.92, burst_boost=0.50 * rise)

    return _edge_blend(f, t, DUR, _IDLE0, _IDLE0, win_in=0.06, win_out=0.20)


# ─────────────────────────────────────────────────────────────────────────────
# 11. POWER_UP (1.00s — Heavy Brass Whistle + Rhythmic Steam Vent + Authoritative Heave!)
# ─────────────────────────────────────────────────────────────────────────────

def power_up(t: float) -> Frame:
    DUR = 1.00
    f = idle_loop(t)
    charge = bump(t, 0.04, 0.26, 0.42)
    surge = hold(t, 0.32, 0.48, 0.74, 0.96)
    # Rhythmic dual steam-valve vent beats
    v1 = pulse_sharp(t, 0.34, 0.41, 0.58)
    v2 = pulse_sharp(t, 0.54, 0.61, 0.82)
    vent = clamp(v1 + 0.90 * v2, 0.0, 1.25)
    vib = math.sin(t * 54.0) * 1.3 * (charge + 0.55 * surge)

    hull_x = 8.5 * surge - 4.8 * charge
    hull_y = 13.5 * surge - 8.2 * charge
    f.P.add('hull_heave', x=hull_x, y=hull_y)
    f.P.add('hull_master', r=5.6 * surge - 3.6 * charge)
    f.P.add('hull_rigid', shx=clamp(1.55 * surge - 1.05 * charge, -2.05, 2.05), sy=0.015 * surge - 0.012 * charge)

    # Crisp brass whistle ripple + rhythmic pressurized boiler steam vents!
    f.P.add('funnel_base', sx=0.08 * charge + 0.06 * vent, sy=-0.11 * charge + 0.15 * vent, r=vib)
    f.P.add('funnel_lip', sx=0.22 * vent, sy=0.10 * vent)
    _apply_horn_blast(f, t, 0.34, strength=0.92, single=True)
    _apply_slipstream_smoke(
        f, (t * 1.18) % 1.0,
        speed_x=185.0, rise_y=198.0,
        scale_base=0.48, scale_grow=1.18, max_alpha=0.92,
        rgb=(1.0, 0.97, 0.88), wobble_amp=10.0,
    )

    # Pulley sheaves spin taut & all 3 bronze cannons retract then snap gleamingly out (+5.4px)!
    spin_p = 110.0 * ease_out(seg(t, 0.34, 0.86)) * (1.0 - ease(seg(t, 0.82, 0.98)))
    f.P.add('pulley_aft_rope_b', r=-12.0 * surge, sy=0.07 * surge)
    f.P.add('pulley_aft_wheel_b', r=spin_p)
    f.P.add('pulley_fore_rope_b', r=12.5 * surge, sy=0.07 * surge)
    f.P.add('pulley_fore_wheel_b', r=-spin_p)

    for idx in (1, 2, 3):
        dir_x = -1.0 if idx != 3 else 1.0
        f.P.add(f'cannon_{idx}_b', x=dir_x * (-2.0 * charge + 2.4 * surge), sx=-0.14 * charge + 0.09 * surge, sy=0.04 * surge)

    _apply_wind_sails(f, (t / 1.00) % 1.0, amp=0.58 * surge, gust_offset_x=13.5 * surge, gust_offset_y=4.0 * surge)
    _apply_pennants(f, (t / 0.78) % 1.0, amp=0.92 * surge, snap_lift=1.40 * surge)
    f.P.add('mast_aft_top', r=3.0 * charge - 4.4 * surge)
    f.P.add('mast_fore_top', r=3.4 * charge - 4.8 * surge)
    f.P.add('stern_lantern_b', r=12.5 * charge - 15.0 * surge)
    f.rgba('stern_window_glow', 1.0, 0.94, 0.70, clamp(0.28 + 0.54 * surge))
    _apply_waterline(f, (t / 3.2) % 1.0, chop=1.15 + 1.05 * surge, surge_y=6.8 * surge)
    _apply_bow_spray(f, (t / 3.2) % 1.0, hull_x=hull_x, hull_y=hull_y, intensity=0.95, burst_boost=0.62 * surge)

    return _edge_blend(f, t, DUR, _IDLE0, _IDLE0, win_in=0.06, win_out=0.18)


# ─────────────────────────────────────────────────────────────────────────────
# 12. REVIVE (1.10s — Breaches Cleanly Out of Deep Water With Short-Lived Spray Plumes!)
# ─────────────────────────────────────────────────────────────────────────────

def revive(t: float) -> Frame:
    DUR = 1.10
    u = clamp(t / DUR)
    f = Frame()

    rise = ease_out(seg(u, 0.06, 0.76))
    overshoot = bump(u, 0.56, 0.75, 0.98)
    hull_y = lerp(-288.0, 0.0, rise) + 15.0 * overshoot
    hull_r = lerp(27.0, 0.0, ease_smoother(seg(u, 0.12, 0.84))) - 4.5 * overshoot
    hull_x = lerp(-44.0, 0.0, rise) + 5.0 * overshoot

    f.P.add('hull_heave', x=hull_x, y=hull_y)
    f.P.add('hull_master', r=hull_r)

    rem = 1.0 - rise
    # Straighten cleanly from -36 deg / +30 deg broken mast angles back into proud battle trim!
    f.P.add('mast_aft_base',  r= 15.5 * rem - 2.6 * overshoot)
    f.P.add('mast_aft_top',   r= 20.0 * rem - 4.0 * overshoot)
    f.P.add('mast_fore_base', r=-18.0 * rem - 2.8 * overshoot)
    f.P.add('mast_fore_top',  r=-24.0 * rem - 4.2 * overshoot)
    f.P.add('bowsprit_base',  r=-9.4 * rem)
    f.P.add('bowsprit_tip',   r=-12.5 * rem + 3.2 * overshoot)
    f.P.add('stern_lantern_b', r=-hull_r * 0.90 + 15.0 * overshoot)
    f.P.add('pulley_aft_rope_b', r=-(hull_r + 35.5 * rem) * 0.84 - 11.0 * overshoot)
    f.P.add('pulley_fore_rope_b', r=-(hull_r - 42.0 * rem) * 0.84 + 11.0 * overshoot)

    # Sails shake off water & snap full as hull breaches surface!
    for ri in (1, 2, 3):
        for col in ('l', 'c', 'r'):
            f.P.add(f'smain_{ri}{col}', x=-6.0 * ri * rem + 5.2 * ri * overshoot, y=-4.6 * ri * rem + 1.8 * ri * overshoot)
    for bn, sgx, sgy in [
        ('sjib_mid_u', -8.0, -9.5), ('sjib_mid_l', -10.5, -12.5), ('sjib_clew', -13.5, -15.5),
        ('sfore_1l', -3.5, -8.0), ('sfore_1c', -6.0, -9.5), ('sfore_1r', -7.5, -8.5),
        ('sfore_2l', -3.0, -12.5), ('sfore_2c', -6.8, -14.0), ('sfore_2r', -9.8, -11.5),
    ]:
        f.P.add(bn, x=sgx * rem + 6.0 * overshoot, y=sgy * rem + 2.2 * overshoot)

    # Reverse staggered emergence fade-in (bow/foremast FIRST -> aft -> hull -> stern!)
    a_fore  = ease(seg(u, 0.04, 0.34))
    a_aft   = ease(seg(u, 0.14, 0.46))
    a_hull  = ease(seg(u, 0.26, 0.58))
    a_stern = ease(seg(u, 0.38, 0.70))
    for s in R.SHIP_SLOTS_FORE:
        f.rgba(s, 1.0, 1.0, 1.0, a_fore)
    for s in R.SHIP_SLOTS_AFT:
        f.rgba(s, 1.0, 1.0, 1.0, a_aft)
    for s in R.SHIP_SLOTS_HULL:
        f.rgba(s, 1.0, 1.0, 1.0, a_hull)
    for s in R.SHIP_SLOTS_STERN:
        if s == 'stern_window_glow':
            f.rgba(s, 1.0, 0.92, 0.76, 0.30 * a_stern)
        else:
            f.rgba(s, 1.0, 1.0, 1.0, a_stern)

    # Short-lived asymmetric breaching spray plumes (0.38..0.42s each, ZERO frozen scallops!)
    w_a = ease(seg(u, 0.04, 0.30))
    boil = bump(u, 0.06, 0.42, 0.88)
    _apply_waterline(f, u, chop=1.1 + 1.9 * boil, surge_y=11.0 * boil, alpha_mul=w_a)
    _apply_bow_spray(f, u, hull_x=hull_x * 0.4, hull_y=0.0, intensity=w_a * 0.85, burst_boost=0.65 * overshoot)
    _apply_spray_plume(
        f, t, 'vfx_splash_b', 'sink_splash_b',
        t_start=0.06, dur=0.40,
        x0=-8.0, x_shear=52.0, y_rise=56.0,
        sx_peak=1.08, sy_peak=1.10, rot_shear=-12.0, max_alpha=0.86,
    )
    _apply_spray_plume(
        f, t, 'vfx_splash_c', 'sink_splash_c',
        t_start=0.18, dur=0.42,
        x0=-4.0, x_shear=-18.0, y_rise=64.0,
        sx_peak=1.16, sy_peak=1.18, rot_shear=8.0, max_alpha=0.88,
    )
    _apply_spray_plume(
        f, t, 'vfx_splash_a', 'sink_splash_a',
        t_start=0.30, dur=0.40,
        x0=10.0, x_shear=-58.0, y_rise=50.0,
        sx_peak=1.08, sy_peak=1.06, rot_shear=14.0, max_alpha=0.82,
    )

    return _edge_blend(f, t, DUR, _DIE_END, _IDLE0, win_in=0.05, win_out=0.20)


FUNCS = {
    'idle_loop':    idle_loop,
    'attack':       attack,
    'attack_rapid': attack_rapid,
    'summon':       summon,
    'stun_enter':   stun_enter,
    'idle_reeling': idle_reeling,
    'stun_recover': stun_recover,
    'hurt':         hurt,
    'die':          die,
    'cast':         cast,
    'power_up':     power_up,
    'revive':       revive,
}
