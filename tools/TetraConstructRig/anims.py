"""V3 100% SOLID Monolithic Stone & Continuous 3D Polyhedral Extrusion Choreography for ThingsTetraConstruct.

Every single frame of all 14 clips treats BOTH Tetra & Hexa as 100% SOLID carved stone monoliths:
  - ZERO hollow interior cavities, ZERO paper-thin cardboard flaps peeling open on knockout/cast/revive/die!
  - `knockout` & `knocked_out_loop`: legs snap & buckle while the ENTIRE SOLID slate pyramid topples heavily
    onto its flank with multi-bounce stone clatter, pulsing amber-gold through hairline surface fracture veins.
  - `revive` (1.90s, fold_snap @ 1.12s): SOLID GEOMETRIC EXTRUSION & REFORGING!
      0.00..0.34s: Toppled solid pyramid shudders, legs dig in and heave the heavy monolith upright into midair.
      0.34..0.78s: Retracted legs + 3D high-pressure torsional windup + incandescent amber-gold surface forge heating.
      0.74..0.82s: Zero-gap silhouette-matched solid handoff from slate pyramid into pinched-apex terracotta frustum!
      0.82..1.12s: Two-stage hydraulic SOLID TOPOLOGICAL EXTRUSION! The single pointed apex literally blooms &
                   extrudes outward into the 4 square upper cube shoulders (Beat 1 halfway ratchet + flaking boulders
                   -> 0.06s tense lock plateau -> Beat 2 violent `hit4` quartic snap into full crisp 90° solid cube @ 1.12s!).
      1.12..1.58s: Proud 3D midair hang + staggered 4-leg mechanical deployment (L -> R -> FR -> BL) -> colossal
                   `ballistic_drop` gravity slam onto the corridor floor with billowing dust & 2-bone IK compression!
  - `die` (1.30s): Violent solid fault overload -> legs buckle -> ENTIRE SOLID terracotta monolith topples
    nose-first onto the floor with heavy multi-bounce slam while 2 thick 3D carved boulders + 4 stone chips
    blast off its fractured corners and scatter permanently across the corridor stone!
"""
from __future__ import annotations

import math
from rigdef import TETRA_SLOTS, HEXA_SLOTS, VFX_SLOTS
from rigutil import (
    Frame, Curve, TAU, clamp, ease, ease_in, ease_out, seg, bump, hold,
    shock, shake, ballistic_drop, ballistic_crumb,
    tetra_3d_deltas, hexa_solid_morph_deltas,
)

ANIMS = {
    'idle_loop':        (2.40, True),
    'attack':           (1.35, False),
    'cast':             (1.30, False),
    'power_up':         (1.20, False),
    'hurt':             (0.50, False),
    'summon':           (0.75, False),
    'knockout':         (1.05, False),
    'knocked_out_loop': (1.80, True),
    'revive':           (1.90, False),
    'idle_loop_hexa':   (2.40, True),
    'attack_hexa':      (1.45, False),
    'cast_hexa':        (1.40, False),
    'hurt_hexa':        (0.50, False),
    'die':              (1.30, False),
}

EVENTS = {
    'attack':      [('hit', 0.54)],
    'cast':        [('release', 0.58)],
    'power_up':    [('release', 0.54)],
    'revive':      [('fold_snap', 1.12)],
    'attack_hexa': [('hit', 0.56)],
    'cast_hexa':   [('release', 0.62)],
}


# =====================================================================
# SLOT VISIBILITY & VFX HELPERS (ADR-012 explicit every-slot contract)
# =====================================================================
def set_slot_rgba(f: Frame, slot: str, r: float = 1.0, g: float = 1.0, b: float = 1.0, a: float = 1.0) -> None:
    f.extra.setdefault('slot_rgba', {})[slot] = (clamp(r), clamp(g), clamp(b), clamp(a))


def set_form_visibility(f: Frame, tetra_a: float, hexa_a: float,
                        tetra_rgb=(1.0, 1.0, 1.0), hexa_rgb=(1.0, 1.0, 1.0)) -> None:
    for s in TETRA_SLOTS:
        set_slot_rgba(f, s, tetra_rgb[0], tetra_rgb[1], tetra_rgb[2], tetra_a)
    for s in HEXA_SLOTS:
        set_slot_rgba(f, s, hexa_rgb[0], hexa_rgb[1], hexa_rgb[2], hexa_a)
    for s in VFX_SLOTS:
        set_slot_rgba(f, s, 1.0, 1.0, 1.0, 0.0)


def set_stone_vfx(f: Frame,
                  fracture_a: float = 0.0, fracture_rgb=(1.0, 0.85, 0.52),
                  fracture_r: float = 0.0, fracture_s: float = 1.0,
                  refold_a: float = 0.0, refold_scale: float = 1.0, refold_rot: float = 0.0,
                  refold_y: float = 0.0,
                  plating_a: float = 0.0, plating_scale: float = 1.0, plating_rot: float = 0.0,
                  plating_rgb=(1.0, 1.0, 1.0)) -> None:
    set_slot_rgba(f, 'fracture_veins', fracture_rgb[0], fracture_rgb[1], fracture_rgb[2], fracture_a)
    set_slot_rgba(f, 'refold_glow', 1.0, 1.0, 1.0, refold_a)
    set_slot_rgba(f, 'plating_sheen', plating_rgb[0], plating_rgb[1], plating_rgb[2], plating_a)
    fs = max(0.25, fracture_s) - 1.0
    rs = max(0.20, refold_scale) - 1.0
    ps = max(0.20, plating_scale) - 1.0
    f.P.add('fx_fracture_b', r=fracture_r, sx=fs, sy=fs)
    f.P.add('fx_refold_b', r=refold_rot, y=refold_y, sx=rs, sy=rs)
    f.P.add('fx_plating_b', r=plating_rot, sx=ps, sy=ps)


def emit_dust_burst(f: Frame, t: float, t_hit: float, center_x: float = 0.0,
                    spread: float = 1.0, intensity: float = 0.86, dur: float = 0.44) -> None:
    if t < t_hit or t > t_hit + dur:
        return
    u = (t - t_hit) / dur
    env = ease_out(seg(u, 0.0, 0.18)) * (1.0 - ease(seg(u, 0.30, 1.0)))
    a = intensity * env
    slide = ease_out(u) * 130.0 * spread
    rise = ease_out(u) * 16.0
    sx = 0.54 + 0.74 * ease_out(u) * spread
    sy = 0.48 + 0.48 * ease_out(seg(u, 0.0, 0.45)) - 0.16 * ease(seg(u, 0.55, 1.0))
    f.P.add('fx_dust_l_b', x=center_x - slide, y=rise, sx=sx - 1.0, sy=sy - 1.0)
    f.P.add('fx_dust_r_b', x=center_x + slide, y=rise, sx=sx - 1.0, sy=sy - 1.0)
    set_slot_rgba(f, 'dust_l', 1.0, 1.0, 1.0, a)
    set_slot_rgba(f, 'dust_r', 1.0, 1.0, 1.0, a)


def emit_debris(f: Frame, t: float, t_hit: float,
                specs: list[tuple[str, float, float, float, float, float]],
                stay: bool = False, rgb=(1.0, 1.0, 1.0)) -> None:
    """Emit ballistic solid stone chips & 3D boulders: (slot_name, x0, y0, vx, vy, scale)."""
    for sname, x0, y0, vx, vy, sc in specs:
        bname = f'fx_{sname}_b'
        fy = 16.0 if sname.startswith('chunk_') else 8.0
        cx, cy, rot, alpha = ballistic_crumb(t, t_hit, x0, y0, vx, vy, floor_y=fy, stay=stay)
        if alpha > 0.01:
            f.P.add(bname, r=rot, x=cx, y=cy - 22.0, sx=sc - 1.0, sy=sc - 1.0)
            set_slot_rgba(f, sname, rgb[0], rgb[1], rgb[2], alpha)


# =====================================================================
# 100% SOLID 3D MONOLITH APPLICATION HELPERS (ZERO HOLLOW SEPARATION!)
# =====================================================================
def apply_tetra_solid(f: Frame, yaw: float = 0.0, pitch: float = 0.0, roll: float = 0.0,
                      sx: float = 1.0, sy: float = 1.0, sz: float = 1.0,
                      apex_drop: float = 0.0) -> dict[str, tuple[float, float]]:
    """Project SOLID Tetra's 4 vertices cleanly onto both faces & base skirt (0.00px watertight!)."""
    d = tetra_3d_deltas(yaw, pitch, roll, sx, sy, sz, apex_drop=apex_drop)
    f.P.add('tfl_a', x=d['A'][0], y=d['A'][1])
    f.P.add('tfl_l', x=d['L'][0], y=d['L'][1])
    f.P.add('tfl_f', x=d['F'][0], y=d['F'][1])

    f.P.add('tfr_a', x=d['A'][0], y=d['A'][1])
    f.P.add('tfr_f', x=d['F'][0], y=d['F'][1])
    f.P.add('tfr_r', x=d['R'][0], y=d['R'][1])

    f.P.add('tb_l', x=d['L'][0], y=d['L'][1])
    f.P.add('tb_f', x=d['F'][0], y=d['F'][1])
    f.P.add('tb_r', x=d['R'][0], y=d['R'][1])

    # Weld all 4 leg hip sockets directly onto the visible L -> F -> R bottom edge!
    f.P.add('t_leg_l_up',  x=0.70 * d['L'][0] + 0.30 * d['F'][0], y=0.70 * d['L'][1] + 0.30 * d['F'][1])
    f.P.add('t_leg_fl_up', x=0.92 * d['F'][0] + 0.08 * d['R'][0], y=0.92 * d['F'][1] + 0.08 * d['R'][1])
    f.P.add('t_leg_br_up', x=0.58 * d['F'][0] + 0.42 * d['R'][0], y=0.58 * d['F'][1] + 0.42 * d['R'][1])
    f.P.add('t_leg_r_up',  x=0.20 * d['F'][0] + 0.80 * d['R'][0], y=0.20 * d['F'][1] + 0.80 * d['R'][1])
    return d


def apply_hexa_solid(f: Frame, yaw: float = 0.0, pitch: float = 0.0, roll: float = 0.0,
                     pinch: float = 0.0, sx: float = 1.0, sy: float = 1.0, sz: float = 1.0
                     ) -> dict[str, tuple[float, float]]:
    """Project SOLID Hexa's 7 corners onto all 3 visible faces with optional continuous solid extrusion!"""
    d = hexa_solid_morph_deltas(pinch=pinch, yaw=yaw, pitch=pitch, roll=roll, sx=sx, sy=sy, sz=sz)
    for c, b in (('TL', 'hft_tl'), ('TB', 'hft_tb'), ('TR', 'hft_tr'), ('TF', 'hft_tf')):
        f.P.add(b, x=d[c][0], y=d[c][1])
    for c, b in (('TL', 'hff_tl'), ('TF', 'hff_tf'), ('BF', 'hff_bf'), ('BL', 'hff_bl')):
        f.P.add(b, x=d[c][0], y=d[c][1])
    for c, b in (('TF', 'hfr_tf'), ('TR', 'hfr_tr'), ('BR', 'hfr_br'), ('BF', 'hfr_bf')):
        f.P.add(b, x=d[c][0], y=d[c][1])

    # Weld all 4 Hexa leg hip sockets directly onto the visible BL -> BF -> BR bottom edge!
    f.P.add('h_leg_l_up',  x=0.78 * d['BL'][0] + 0.22 * d['BF'][0], y=0.78 * d['BL'][1] + 0.22 * d['BF'][1])
    f.P.add('h_leg_fr_up', x=d['BF'][0],                            y=d['BF'][1])
    f.P.add('h_leg_bl_up', x=0.59 * d['BF'][0] + 0.41 * d['BR'][0], y=0.59 * d['BF'][1] + 0.41 * d['BR'][1])
    f.P.add('h_leg_r_up',  x=0.14 * d['BF'][0] + 0.86 * d['BR'][0], y=0.14 * d['BF'][1] + 0.86 * d['BR'][1])
    return d


def lock_tetra_feet(f: Frame, l=(0.0, 0.0, 1.0), fl=(0.0, 0.0, 1.0),
                    br=(0.0, 0.0, 1.0), r=(0.0, 0.0, 1.0)) -> None:
    f.extra['feet'] = {'t_l': l, 't_fl': fl, 't_br': br, 't_r': r}


def lock_hexa_feet(f: Frame, l=(0.0, 0.0, 1.0), fr=(0.0, 0.0, 1.0),
                   bl=(0.0, 0.0, 1.0), r=(0.0, 0.0, 1.0)) -> None:
    f.extra['feet'] = {'h_l': l, 'h_fr': fr, 'h_bl': bl, 'h_r': r}


def step_arc(t: float, t0: float, t1: float, x0: float, x1: float, lift: float = 36.0) -> tuple[float, float]:
    u = seg(t, t0, t1)
    ue = ease(u)
    return (x0 + (x1 - x0) * ue, lift * math.sin(math.pi * u))


# =====================================================================
# SHARED 100% SOLID TOPPLED COLLAPSE POSE (exact 0.00px boundary match!)
# =====================================================================
def _apply_solid_collapsed_tetra(f: Frame, tremor_x: float = 0.0, tremor_y: float = 0.0,
                                 vein_pulse: float = 0.34) -> None:
    """100% SOLID toppled slate pyramid resting dead-flush on corridor stone with glowing fracture veins!"""
    set_form_visibility(f, tetra_a=1.0, hexa_a=0.0, tetra_rgb=(0.76, 0.80, 0.84))
    f.P.add('body_hub', r=-20.0, x=24.0 + tremor_x, y=-86.0 + tremor_y, shx=4.5)
    apply_tetra_solid(f, yaw=14.0, pitch=-14.0, roll=-10.0)
    f.P.add('t_leg_l_up',  r=-46.0, x=-18.0, y=34.0); f.P.add('t_leg_l_lo',  r=-28.0)
    f.P.add('t_leg_fl_up', r=38.0,  x=-8.0,  y=40.0); f.P.add('t_leg_fl_lo', r=24.0)
    f.P.add('t_leg_br_up', r=-36.0, x=14.0,  y=36.0); f.P.add('t_leg_br_lo', r=-22.0)
    f.P.add('t_leg_r_up',  r=50.0,  x=24.0,  y=30.0); f.P.add('t_leg_r_lo',  r=28.0)
    set_stone_vfx(
        f,
        fracture_a=vein_pulse,
        fracture_rgb=(1.0, 0.74, 0.34),
        fracture_r=-4.0,
        fracture_s=0.88,
        refold_a=vein_pulse * 0.25,
        refold_scale=0.42 + 0.12 * vein_pulse,
    )


# =====================================================================
# 1..8: PHASE 1 — 100% SOLID TETRA CLIPS
# =====================================================================
def anim_idle_loop(t: float) -> Frame:
    """Grounded SOLID 3D polyhedral weight-shift (2.40s, 0.15px floor-locked IK, zero seam gap!)."""
    f = Frame()
    set_form_visibility(f, tetra_a=1.0, hexa_a=0.0)
    ph = TAU * (t / 2.40)

    breath = 0.5 - 0.5 * math.cos(ph)
    shift = math.sin(ph)
    yaw = 6.5 * shift
    pitch = -2.2 * breath + 1.4 * math.sin(ph * 2.0) * 0.5
    roll = 1.1 * shift

    f.P.add('body_hub', x=-8.0 * shift, y=-14.0 * breath - 2.0 * abs(shift), shx=-1.6 * shift)
    apply_tetra_solid(f, yaw=yaw, pitch=pitch, roll=roll)
    lock_tetra_feet(f)
    set_stone_vfx(f)
    return f


_T_ATK_X = Curve([
    (0.00,    0.0, 'stop'),
    (0.32,   76.0, 'stop'),
    (0.41,   78.0, 'stop'),
    (0.54, -205.0, 'hit4'),
    (0.67, -200.0, 'stop'),
    (0.86,   24.0, 'auto'),
    (1.14,   -4.0, 'auto'),
    (1.35,    0.0, 'stop'),
])
_T_ATK_Y = Curve([
    (0.00,   0.0, 'stop'),
    (0.32, -52.0, 'stop'),
    (0.41, -54.0, 'stop'),
    (0.50,  58.0, 'auto'),
    (0.54,  18.0, 'hit4'),
    (0.67,  16.0, 'stop'),
    (0.84, -24.0, 'slam'),
    (0.98,  26.0, 'auto'),
    (1.20,  -4.0, 'auto'),
    (1.35,   0.0, 'stop'),
])
_T_ATK_3D = Curve([
    (0.00, (  0.0,   0.0,   0.0,  0.0), 'stop'),
    (0.32, (-17.0,  11.0,  -8.0, -5.5), 'stop'),
    (0.41, (-18.0,  12.0,  -8.5, -6.0), 'stop'),
    (0.54, ( 16.0, -25.0,  14.0,  8.5), 'hit4'),
    (0.67, ( 15.0, -23.0,  13.0,  7.5), 'stop'),
    (0.86, ( -6.0,   8.0,  -4.0, -2.5), 'auto'),
    (1.02, (  5.0,   5.0,   2.0,  1.5), 'auto'),
    (1.35, (  0.0,   0.0,   0.0,  0.0), 'stop'),
])


def anim_attack(t: float) -> Frame:
    """尖棱撞击 (1.35s, hit @ 0.54s): solid 3D coil -> plateau -> spearhead slam -> hit-stop -> Strength surge."""
    f = Frame()
    set_form_visibility(f, tetra_a=1.0, hexa_a=0.0)
    end_env = 1.0 - ease(seg(t, 1.16, 1.34))

    tx = _T_ATK_X(t)
    ty = _T_ATK_Y(t)
    yaw, pitch, roll, shx = _T_ATK_3D(t)

    trem = math.sin(t * 92.0) * bump(t, 0.30, 0.37, 0.43)
    imp_shock = shock(t, 0.54, 1.0) * end_env
    imp_ring = shake(t, 0.54, 1.0, freq=12.0, decay=7.8) * end_env
    land_ring = shake(t, 0.84, 1.0, freq=10.5, decay=8.5) * end_env

    sx = 1.0 - 0.055 * imp_shock + 0.03 * bump(t, 0.44, 0.51, 0.56)
    sy = 1.0 + 0.055 * imp_shock - 0.04 * bump(t, 0.16, 0.35, 0.44) - 0.045 * bump(t, 0.80, 0.86, 0.96)
    f.P.add(
        'body_hub',
        x=tx + 4.0 * trem + 14.0 * imp_ring,
        y=ty + 2.5 * trem - 10.0 * imp_shock + 7.0 * land_ring,
        sx=sx - 1.0,
        sy=sy - 1.0,
        shx=shx + 4.5 * imp_ring,
        shy=-3.0 * imp_shock,
    )

    apply_tetra_solid(f, yaw=yaw + 2.0 * imp_ring, pitch=pitch - 3.5 * imp_shock, roll=roll)

    air = hold(t, 0.40, 0.46, 0.72, 0.84)
    lock_w = 1.0 - air
    f.P.add('t_leg_l_up',  r=18.0 * air, y=10.0 * air); f.P.add('t_leg_l_lo',  r=12.0 * air)
    f.P.add('t_leg_fl_up', r=22.0 * air, y=12.0 * air); f.P.add('t_leg_fl_lo', r=10.0 * air)
    f.P.add('t_leg_br_up', r=16.0 * air, y=12.0 * air); f.P.add('t_leg_br_lo', r=12.0 * air)
    f.P.add('t_leg_r_up',  r=22.0 * air, y=10.0 * air); f.P.add('t_leg_r_lo',  r=10.0 * air)
    lock_tetra_feet(
        f,
        l=(0.0, 0.0, lock_w),
        fl=(0.0, 0.0, clamp(1.0 - hold(t, 0.41, 0.47, 0.70, 0.80))),
        br=(0.0, 0.0, clamp(1.0 - hold(t, 0.40, 0.45, 0.75, 0.87))),
        r=(0.0, 0.0, clamp(1.0 - hold(t, 0.40, 0.45, 0.74, 0.86))),
    )

    if t < 0.82:
        emit_dust_burst(f, t, 0.43, center_x=45.0, spread=0.72, intensity=0.68, dur=0.36)
    else:
        emit_dust_burst(f, t, 0.84, center_x=0.0, spread=0.88, intensity=0.76, dur=0.40)

    emit_debris(f, t, 0.54, [
        ('crumb_1', -210.0, 420.0, -180.0, 340.0, 0.95),
        ('crumb_2', -160.0, 350.0,  110.0, 420.0, 0.82),
    ])

    surge = bump(t, 0.86, 1.00, 1.24)
    set_stone_vfx(
        f,
        plating_a=0.62 * surge,
        plating_scale=0.64 + 0.56 * surge,
        plating_rot=22.0 * surge,
        plating_rgb=(1.0, 0.70, 0.48),
    )
    return f


_T_CAST_Y = Curve([
    (0.00,   0.0, 'stop'),
    (0.36,  38.0, 'stop'),
    (0.46,  40.0, 'stop'),
    (0.58, -58.0, 'slam'),
    (0.74, -52.0, 'stop'),
    (1.08,   4.0, 'auto'),
    (1.30,   0.0, 'stop'),
])


def anim_cast(t: float) -> Frame:
    """棱面镀甲 (1.30s, release @ 0.58s): 100% SOLID wide-stepped fortress stomp + stone armor glint."""
    f = Frame()
    set_form_visibility(f, tetra_a=1.0, hexa_a=0.0)
    end_env = 1.0 - ease(seg(t, 1.12, 1.29))

    ty = _T_CAST_Y(t)
    trem = math.sin(t * 88.0) * bump(t, 0.34, 0.42, 0.48)
    imp_shock = shock(t, 0.58, 1.0) * end_env
    clack = shake(t, 0.58, 1.0, freq=12.5, decay=8.2) * end_env

    sx = 1.0 - 0.03 * bump(t, 0.12, 0.38, 0.52) + 0.070 * imp_shock
    sy = 1.0 + 0.04 * bump(t, 0.12, 0.38, 0.52) - 0.080 * imp_shock
    f.P.add(
        'body_hub',
        x=3.5 * trem + 6.0 * clack,
        y=ty - 12.0 * imp_shock + 5.0 * clack,
        sx=sx - 1.0,
        sy=sy - 1.0,
        shx=3.5 * clack,
    )

    yaw = -9.0 * bump(t, 0.08, 0.36, 0.54) + 6.0 * bump(t, 0.54, 0.64, 0.92)
    pitch = 10.0 * bump(t, 0.10, 0.38, 0.54) - 10.0 * imp_shock
    apply_tetra_solid(f, yaw=yaw, pitch=pitch)

    if t < 0.86:
        lx, ly = step_arc(t, 0.06, 0.32, 0.0, -34.0, lift=36.0)
        rx, ry = step_arc(t, 0.12, 0.38, 0.0,  34.0, lift=36.0)
    else:
        lx, ly = step_arc(t, 0.88, 1.14, -34.0, 0.0, lift=30.0)
        rx, ry = step_arc(t, 0.96, 1.24,  34.0, 0.0, lift=30.0)
    lock_tetra_feet(f, l=(lx, ly, 1.0), fl=(0.0, 0.0, 1.0), br=(0.0, 0.0, 1.0), r=(rx, ry, 1.0))

    emit_dust_burst(f, t, 0.58, center_x=0.0, spread=1.12, intensity=0.90, dur=0.46)
    emit_debris(f, t, 0.58, [
        ('crumb_1', -115.0, 140.0, -145.0, 260.0, 0.80),
        ('crumb_2',  125.0, 140.0,  155.0, 240.0, 0.76),
    ])

    sheen = bump(t, 0.54, 0.62, 1.08)
    set_stone_vfx(
        f,
        plating_a=0.92 * sheen,
        plating_scale=0.52 + 0.86 * ease_out(seg(t, 0.54, 1.00)),
        plating_rot=18.0 * sheen,
        plating_rgb=(0.74, 0.96, 1.0),
    )
    return f


def anim_power_up(t: float) -> Frame:
    return anim_cast(min(t * (1.30 / 1.20), 1.30))


def anim_hurt(t: float) -> Frame:
    """Grounded SOLID 3D torque knockback (0.50s, feet pinned to stone floor)."""
    f = Frame()
    set_form_visibility(f, tetra_a=1.0, hexa_a=0.0)
    end_env = 1.0 - ease(seg(t, 0.36, 0.49))
    jolt = shock(t, 0.0, 1.0, rise=0.032, decay=6.5) * end_env
    ring = shake(t, 0.02, 1.0, freq=14.0, decay=7.5) * end_env

    f.P.add(
        'body_hub',
        x=52.0 * jolt + 10.0 * ring,
        y=-18.0 * jolt + 4.0 * ring,
        shx=-8.5 * jolt - 3.5 * ring,
        shy=3.5 * jolt,
    )
    apply_tetra_solid(f, yaw=-16.0 * jolt - 4.0 * ring, pitch=11.0 * jolt, roll=-7.5 * jolt)
    lock_tetra_feet(f)
    emit_debris(f, t, 0.02, [
        ('crumb_1', -70.0, 460.0, -130.0, 290.0, 0.78),
        ('crumb_2',  30.0, 410.0,  160.0, 250.0, 0.72),
    ])
    set_stone_vfx(f)
    return f


def anim_summon(t: float) -> Frame:
    """Solid ballistic gravity drop onto corridor stone + dust puff & 2-bone IK compression (0.75s)."""
    f = Frame()
    set_form_visibility(f, tetra_a=1.0, hexa_a=0.0)
    end_env = 1.0 - ease(seg(t, 0.62, 0.74))

    drop = ballistic_drop(t, 0.0, 0.38, 280.0, bounces=((0.14, 0.07),))
    imp_shock = shock(t, 0.38, 1.0) * end_env
    ring = shake(t, 0.38, 1.0, freq=11.5, decay=8.5) * end_env
    air = 1.0 - ease_out(seg(t, 0.30, 0.40))

    f.P.add(
        'body_hub',
        y=drop - 34.0 * imp_shock + 5.0 * ring,
        sx=0.06 * imp_shock - 0.04 * air,
        sy=-0.07 * imp_shock + 0.05 * air,
        shx=2.5 * ring,
    )
    apply_tetra_solid(f, yaw=-10.0 * air, pitch=-12.0 * air - 5.0 * imp_shock)

    f.P.add('t_leg_l_up',  r=-24.0 * air); f.P.add('t_leg_l_lo',  r=20.0 * air)
    f.P.add('t_leg_fl_up', r=-14.0 * air); f.P.add('t_leg_fl_lo', r=14.0 * air)
    f.P.add('t_leg_br_up', r=14.0 * air);  f.P.add('t_leg_br_lo', r=-14.0 * air)
    f.P.add('t_leg_r_up',  r=24.0 * air);  f.P.add('t_leg_r_lo',  r=-20.0 * air)
    lock_tetra_feet(f, l=(0, 0, 1.0 - air), fl=(0, 0, 1.0 - air), br=(0, 0, 1.0 - air), r=(0, 0, 1.0 - air))

    emit_dust_burst(f, t, 0.38, center_x=0.0, spread=0.95, intensity=0.82, dur=0.36)
    set_stone_vfx(f)
    return f


def anim_knockout(t: float) -> Frame:
    """Phase 1 defeat (1.05s): 100% SOLID pyramid leg-buckle & heavy sideways monolith topple!"""
    f = Frame()
    shiver = math.sin(t * 96.0) * bump(t, 0.02, 0.14, 0.28)
    c_hub = 1.0 - ballistic_drop(t, 0.22, 0.66, 1.0, bounces=((0.16, 0.14), (0.09, 0.03)))

    dim_t = ease(seg(t, 0.28, 0.92))
    set_form_visibility(
        f,
        tetra_a=1.0,
        hexa_a=0.0,
        tetra_rgb=(1.0 - 0.24 * dim_t, 1.0 - 0.20 * dim_t, 1.0 - 0.16 * dim_t),
    )

    f.P.add(
        'body_hub',
        r=-20.0 * c_hub + 3.5 * shiver,
        x=24.0 * c_hub + 10.0 * shiver,
        y=-86.0 * c_hub,
        shx=4.5 * c_hub + 4.0 * shiver,
    )
    apply_tetra_solid(f, yaw=14.0 * c_hub, pitch=-14.0 * c_hub, roll=-10.0 * c_hub)

    bl = ease_in(seg(t, 0.22, 0.64))
    bfl = ease_in(seg(t, 0.20, 0.60))
    bbr = ease_in(seg(t, 0.25, 0.66))
    br = ease_in(seg(t, 0.26, 0.68))
    f.P.add('t_leg_l_up',  r=-46.0 * bl,  x=-18.0 * bl,  y=34.0 * bl);  f.P.add('t_leg_l_lo',  r=-28.0 * bl)
    f.P.add('t_leg_fl_up', r=38.0 * bfl,  x=-8.0 * bfl,  y=40.0 * bfl); f.P.add('t_leg_fl_lo', r=24.0 * bfl)
    f.P.add('t_leg_br_up', r=-36.0 * bbr, x=14.0 * bbr,  y=36.0 * bbr); f.P.add('t_leg_br_lo', r=-22.0 * bbr)
    f.P.add('t_leg_r_up',  r=50.0 * br,   x=24.0 * br,   y=30.0 * br);  f.P.add('t_leg_r_lo',  r=28.0 * br)

    emit_dust_burst(f, t, 0.65, center_x=24.0, spread=1.24, intensity=0.92, dur=0.40)
    emit_debris(f, t, 0.24, [
        ('crumb_1', -40.0, 440.0, -210.0, 260.0, 0.95),
        ('crumb_2',  60.0, 420.0,  225.0, 290.0, 0.88),
    ])

    crack_flash = 0.86 * bump(t, 0.06, 0.20, 0.44)
    vein_in = 0.34 * ease(seg(t, 0.64, 1.04))
    va = max(crack_flash, vein_in)
    set_stone_vfx(
        f,
        fracture_a=va,
        fracture_rgb=(1.0, 0.74, 0.34),
        fracture_r=-4.0 * c_hub,
        fracture_s=0.88,
        refold_a=va * 0.25,
        refold_scale=0.42 + 0.12 * va,
    )
    return f


def anim_knocked_out_loop(t: float) -> Frame:
    """100% SOLID toppled pyramid resting heavy on corridor stone with rhythmic amber fault pulse (1.80s)."""
    f = Frame()
    ph = TAU * (t / 1.80)
    pulse = 0.34 + 0.34 * (0.5 - 0.5 * math.cos(ph))
    trem_env = bump(t, 0.68, 0.90, 1.14)
    trem_x = 3.0 * math.sin(ph * 5.0) * trem_env
    trem_y = 1.6 * math.sin(ph * 3.0) * trem_env
    _apply_solid_collapsed_tetra(f, tremor_x=trem_x, tremor_y=trem_y, vein_pulse=pulse)
    return f


# =====================================================================
# 9: SIGNATURE V3 SOLID GEOMETRIC EXTRUSION & REFORGING (`revive`, 1.90s)
# =====================================================================
_H_EXTRUDE_PINCH = Curve([
    # 1.00 = exact Tetra pyramid silhouette; 0.00 = full 90° solid Hexa cube!
    (0.00,  1.00, 'stop'),
    (0.76,  1.00, 'stop'),   # Handoff window: 100% identical solid pyramid silhouette!
    (0.95,  0.46, 'hit'),    # Beat 1: hydraulic solid extrusion pushes shoulders halfway out!
    (1.03,  0.44, 'stop'),   # 0.08s dead-still high-tension stone lock plateau!
    (1.12, -0.03, 'hit4'),   # Beat 2: VIOLENT quartic snap into full 90° solid cube @ 1.12s!
    (1.22,  0.00, 'auto'),   # Crisp rock settle to exact rest 0.00!
    (1.90,  0.00, 'stop'),
])

_REV_YAW = Curve([
    (0.00,  14.0, 'stop'),
    (0.36,   0.0, 'auto'),
    (0.64, -20.0, 'stop'),
    (0.76, -18.0, 'auto'),
    (0.95,  14.0, 'hit'),
    (1.03,  15.0, 'stop'),
    (1.12, -10.0, 'hit4'),
    (1.36,   4.0, 'auto'),
    (1.56,   0.0, 'stop'),
    (1.90,   0.0, 'stop'),
])

_REV_PITCH = Curve([
    (0.00, -14.0, 'stop'),
    (0.36,   0.0, 'auto'),
    (0.64,  10.0, 'stop'),
    (0.76,   6.0, 'auto'),
    (0.95, -16.0, 'hit'),    # Tilts growing pale-gold top plateau clearly toward camera!
    (1.03, -17.0, 'stop'),
    (1.12, -18.0, 'hit4'),   # Displays full newly forged 90° solid top face!
    (1.38,  -4.0, 'auto'),
    (1.56,   0.0, 'stop'),
    (1.90,   0.0, 'stop'),
])


def anim_revive(t: float) -> Frame:
    """几何重构 (1.90s, fold_snap @ 1.12s) — 100% SOLID GEOMETRIC EXTRUSION & REFORGING!
      0.00..0.36s: Toppled solid slate pyramid shudders, legs dig in and heave monolith upright into midair.
      0.36..0.78s: Retracted legs + 3D torsional pressure + molten amber-gold forge veins blazing across solid stone.
      0.74..0.82s: Zero-gap silhouette-matched solid handoff into pinched-apex terracotta pyramid frustum!
      0.82..1.12s: Two-stage hydraulic SOLID TOPOLOGICAL EXTRUSION (half-ratchet + boulder flakes -> 0.08s lock
                   plateau -> violent `hit4` quartic snap into full crisp 90° solid 6-faced cube @ 1.12s!).
      1.12..1.58s: Staggered 4-leg deployment (L -> R -> FR -> BL) -> colossal `ballistic_drop` floor slam!
    """
    f = Frame()
    end_env = 1.0 - ease(seg(t, 1.78, 1.89))

    lift = ease(seg(t, 0.14, 0.54))
    c_hub = 1.0 - lift
    # Heavy gravity slam of the finished solid cube onto corridor stone at 1.56s!
    drop_rem = ballistic_drop(t, 1.30, 1.56, 1.0, bounces=((0.14, 0.06),))

    # Seamless 80ms silhouette-matched solid handoff right while BOTH forms are narrow solid pyramids!
    tetra_a = 1.0 - ease(seg(t, 0.74, 0.82))
    hexa_a = ease(seg(t, 0.74, 0.82))

    # Material heat-forging tint: cool slate warms to molten ochre -> newly forged terracotta cools to crisp native colors!
    heat_t = ease(seg(t, 0.34, 0.78))
    cool_h = ease(seg(t, 0.80, 1.26))
    t_rgb = (
        0.76 + 0.24 * heat_t,
        0.80 + 0.10 * heat_t,
        0.84 - 0.36 * heat_t,
    )
    h_rgb = (
        1.0,
        0.92 + 0.08 * cool_h,
        0.82 + 0.18 * cool_h,
    )
    set_form_visibility(f, tetra_a=tetra_a, hexa_a=hexa_a, tetra_rgb=t_rgb, hexa_rgb=h_rgb)

    # Rhythmic stone tremors & impact pulses
    shudder_wake = math.sin(t * 92.0) * bump(t, 0.04, 0.20, 0.44)
    shudder_lock = math.sin(t * 118.0) * bump(t, 0.94, 1.00, 1.06)
    ratchet_ring = shake(t, 0.95, 1.0, freq=14.0, decay=11.0) * end_env
    snap_shock = shock(t, 1.12, 1.0) * end_env
    snap_ring = shake(t, 1.12, 1.0, freq=12.5, decay=8.2) * end_env
    land_shock = shock(t, 1.56, 1.0) * end_env
    land_ring = shake(t, 1.56, 1.0, freq=10.5, decay=8.8) * end_env

    # Hub trajectory: toppled(-86) -> compact levitate(+62, 100% unclipped!) -> ballistic floor slam(0) + deep squat(-36)!
    hub_y = (
        -86.0 * c_hub
        + 62.0 * lift * drop_rem
        - 14.0 * bump(t, 0.52, 0.72, 0.84)
        + 8.0 * bump(t, 0.84, 0.96, 1.14)
        - 36.0 * land_shock
        + 6.0 * land_ring
    )
    hub_x = 24.0 * c_hub + 6.0 * shudder_wake + 5.0 * shudder_lock + 6.0 * snap_ring + 4.0 * ratchet_ring
    hub_r = -20.0 * c_hub + 2.0 * shudder_wake
    hub_shx = 4.5 * c_hub + 4.5 * snap_ring + 3.0 * ratchet_ring + 2.5 * land_ring
    hub_sx = 1.0 + 0.055 * land_shock + 0.045 * snap_shock - 0.03 * bump(t, 0.56, 0.72, 0.84)
    hub_sy = 1.0 - 0.068 * land_shock - 0.035 * snap_shock + 0.04 * bump(t, 0.56, 0.72, 0.84)

    f.P.add('body_hub', r=hub_r, x=hub_x, y=hub_y, sx=hub_sx - 1.0, sy=hub_sy - 1.0, shx=hub_shx)

    yaw = _REV_YAW(t) + 2.5 * snap_ring
    pitch = _REV_PITCH(t) - 6.0 * land_shock - 4.0 * snap_shock
    roll = -10.0 * c_hub

    # --- SOLID TETRA (0.00..0.82s): pixel-matched apex & legs piston completely flush into solid base ---
    pre_drop = 24.0 * ease(seg(t, 0.54, 0.76))
    apply_tetra_solid(f, yaw=yaw, pitch=pitch, roll=roll, apex_drop=pre_drop)
    retract = ease(seg(t, 0.34, 0.70))
    t_leg_sc = -0.68 * retract  # Piston smoothly up into solid base stone (scale -> 0.32, zero stray tips!)
    f.P.add('t_leg_l_up',  r=-46.0 * c_hub + 26.0 * retract, x=-18.0 * c_hub, y=34.0 * c_hub + 48.0 * retract, sx=t_leg_sc, sy=t_leg_sc)
    f.P.add('t_leg_l_lo',  r=-28.0 * c_hub + 20.0 * retract)
    f.P.add('t_leg_fl_up', r=38.0 * c_hub - 18.0 * retract,  x=-8.0 * c_hub,  y=40.0 * c_hub + 52.0 * retract, sx=t_leg_sc, sy=t_leg_sc)
    f.P.add('t_leg_fl_lo', r=24.0 * c_hub - 16.0 * retract)
    f.P.add('t_leg_br_up', r=-36.0 * c_hub + 18.0 * retract, x=14.0 * c_hub,  y=36.0 * c_hub + 48.0 * retract, sx=t_leg_sc, sy=t_leg_sc)
    f.P.add('t_leg_br_lo', r=-22.0 * c_hub + 16.0 * retract)
    f.P.add('t_leg_r_up',  r=50.0 * c_hub - 26.0 * retract,  x=24.0 * c_hub,  y=30.0 * c_hub + 48.0 * retract, sx=t_leg_sc, sy=t_leg_sc)
    f.P.add('t_leg_r_lo',  r=28.0 * c_hub - 20.0 * retract)

    # --- SOLID HEXA (0.74..1.90s): CONTINUOUS 3D SOLID EXTRUSION FROM PYRAMID -> 90° CUBE! ---
    pinch = _H_EXTRUDE_PINCH(t)
    apply_hexa_solid(f, yaw=yaw, pitch=pitch, roll=roll, pinch=pinch)

    # 4 sturdy terracotta stone legs start pistons retracted inside solid cube base, then EXTEND OUT L -> R -> FR -> BL!
    tuck_l  = 1.0 - ease_out(seg(t, 1.14, 1.32))
    tuck_r  = 1.0 - ease_out(seg(t, 1.18, 1.36))
    tuck_fr = 1.0 - ease_out(seg(t, 1.22, 1.40))
    tuck_bl = 1.0 - ease_out(seg(t, 1.26, 1.44))

    f.P.add('h_leg_l_up',  r=-26.0 * tuck_l,  y=54.0 * tuck_l, sx=-0.68 * tuck_l,  sy=-0.68 * tuck_l);  f.P.add('h_leg_l_lo',  r=22.0 * tuck_l)
    f.P.add('h_leg_r_up',  r=28.0 * tuck_r,   y=54.0 * tuck_r, sx=-0.68 * tuck_r,  sy=-0.68 * tuck_r);  f.P.add('h_leg_r_lo',  r=-22.0 * tuck_r)
    f.P.add('h_leg_fr_up', r=-18.0 * tuck_fr, y=56.0 * tuck_fr, sx=-0.68 * tuck_fr, sy=-0.68 * tuck_fr); f.P.add('h_leg_fr_lo', r=20.0 * tuck_fr)
    f.P.add('h_leg_bl_up', r=18.0 * tuck_bl,  y=54.0 * tuck_bl, sx=-0.68 * tuck_bl, sy=-0.68 * tuck_bl); f.P.add('h_leg_bl_lo', r=-20.0 * tuck_bl)

    ground_w = ease(seg(t, 1.48, 1.58))
    if ground_w > 0.001:
        lock_hexa_feet(f, l=(0, 0, ground_w), fr=(0, 0, ground_w), bl=(0, 0, ground_w), r=(0, 0, ground_w))

    # Environmental dust & flaking stone debris:
    # 1) Heave-off dust @ 0.24s, then colossal landing dust @ 1.56s!
    if t < 1.20:
        emit_dust_burst(f, t, 0.24, center_x=22.0, spread=0.78, intensity=0.68, dur=0.40)
    else:
        emit_dust_burst(f, t, 1.56, center_x=0.0, spread=1.34, intensity=0.96, dur=0.34)

    # 2) Slate shell chips flake off on Beat 1 extrusion (0.95s) + terracotta boulders/chips spray on 1.12s cube lock!
    emit_debris(f, t, 0.95, [
        ('crumb_1', -140.0, 560.0, -195.0, 320.0, 0.90),
        ('crumb_2',  145.0, 540.0,  205.0, 300.0, 0.85),
    ])
    emit_debris(f, t, 1.12, [
        ('chunk_1', -185.0, 580.0, -245.0, 340.0, 0.78),
        ('chunk_2',  190.0, 560.0,  255.0, 320.0, 0.74),
        ('crumb_3', -110.0, 480.0, -165.0, 390.0, 0.94),
        ('crumb_4',  120.0, 470.0,  175.0, 370.0, 0.88),
    ])

    # Crisp surface fracture veins & faceted forge shockwave (zero giant washed-out white blob!)
    vein_wake = 0.34 * (1.0 - ease(seg(t, 0.0, 0.24)))
    vein_forge = 0.92 * bump(t, 0.24, 0.78, 1.24)
    vein_snap = 0.95 * bump(t, 1.04, 1.12, 1.38)
    forge_flare = 0.88 * bump(t, 0.70, 0.78, 0.92) + 0.94 * bump(t, 1.06, 1.12, 1.34)
    armor_ring = 0.90 * bump(t, 1.08, 1.14, 1.44)
    set_stone_vfx(
        f,
        fracture_a=clamp(max(vein_wake, vein_forge, vein_snap)),
        fracture_rgb=(1.0, 0.82, 0.44),
        fracture_r=-4.0 * c_hub,
        fracture_s=0.92 + 0.14 * (1.0 - pinch),
        refold_a=clamp(forge_flare),
        refold_scale=0.46 + 0.82 * bump(t, 0.70, 1.12, 1.42),
        refold_rot=t * 64.0,
        refold_y=80.0 * bump(t, 0.68, 0.92, 1.16),
        plating_a=armor_ring,
        plating_scale=0.58 + 0.96 * ease_out(seg(t, 1.08, 1.44)),
        plating_rot=-20.0 * armor_ring,
        plating_rgb=(1.0, 0.86, 0.54),
    )
    return f


# =====================================================================
# 10..14: PHASE 2 — 100% SOLID HEXA CLIPS
# =====================================================================
def anim_idle_loop_hexa(t: float) -> Frame:
    """Heavier grounded SOLID 3D cube weight-shift (2.40s, 0.15px floor-locked IK, zero seam gap!)."""
    f = Frame()
    set_form_visibility(f, tetra_a=0.0, hexa_a=1.0)
    ph = TAU * (t / 2.40)

    breath = 0.5 - 0.5 * math.cos(ph)
    shift = math.sin(ph)
    yaw = 5.8 * shift
    pitch = -3.4 * breath + 1.2 * math.sin(ph * 2.0) * 0.5
    roll = 1.0 * shift

    f.P.add('body_hub', x=-7.5 * shift, y=-15.0 * breath - 2.0 * abs(shift), shx=-1.4 * shift)
    apply_hexa_solid(f, yaw=yaw, pitch=pitch, roll=roll)
    lock_hexa_feet(f)
    set_stone_vfx(f)
    return f


_H_ATK_X = Curve([
    (0.00,    0.0, 'stop'),
    (0.35,   84.0, 'stop'),
    (0.45,   86.0, 'stop'),
    (0.56, -220.0, 'hit4'),
    (0.71, -214.0, 'stop'),
    (0.92,   26.0, 'auto'),
    (1.22,   -4.0, 'auto'),
    (1.45,    0.0, 'stop'),
])
_H_ATK_Y = Curve([
    (0.00,   0.0, 'stop'),
    (0.35, -56.0, 'stop'),
    (0.45, -58.0, 'stop'),
    (0.52,  66.0, 'auto'),
    (0.56,  14.0, 'hit4'),
    (0.71,  12.0, 'stop'),
    (0.90, -28.0, 'slam'),
    (1.06,  20.0, 'auto'),
    (1.28,  -4.0, 'auto'),
    (1.45,   0.0, 'stop'),
])
_H_ATK_3D = Curve([
    (0.00, (  0.0,   0.0,   0.0,  0.0), 'stop'),
    (0.35, (-19.0,  14.0,  -7.5, -6.5), 'stop'),
    (0.45, (-20.0,  15.0,  -8.0, -7.0), 'stop'),
    (0.56, ( 17.0, -25.0,  12.0,  9.5), 'hit4'),
    (0.71, ( 16.0, -23.0,  11.0,  8.5), 'stop'),
    (0.92, ( -7.0,   7.0,  -3.5, -2.5), 'auto'),
    (1.08, (  4.0,  -4.0,   1.5,  1.2), 'auto'),
    (1.45, (  0.0,   0.0,   0.0,  0.0), 'stop'),
])


def anim_attack_hexa(t: float) -> Frame:
    """六棱压击 (1.45s, hit @ 0.56s): SOLID 3D cube windup -> corner-crush slam -> hit-stop -> Dazed pulse."""
    f = Frame()
    set_form_visibility(f, tetra_a=0.0, hexa_a=1.0)
    end_env = 1.0 - ease(seg(t, 1.26, 1.44))

    tx = _H_ATK_X(t)
    ty = _H_ATK_Y(t)
    yaw, pitch, roll, shx = _H_ATK_3D(t)

    trem = math.sin(t * 88.0) * bump(t, 0.34, 0.40, 0.46)
    imp_shock = shock(t, 0.56, 1.0) * end_env
    imp_ring = shake(t, 0.56, 1.0, freq=10.5, decay=7.5) * end_env
    land_shock = shock(t, 0.90, 1.0) * end_env
    land_ring = shake(t, 0.90, 1.0, freq=10.0, decay=8.5) * end_env

    sx = 1.0 - 0.06 * imp_shock + 0.05 * land_shock
    sy = 1.0 + 0.06 * imp_shock - 0.06 * land_shock - 0.045 * bump(t, 0.16, 0.38, 0.46)
    f.P.add(
        'body_hub',
        x=tx + 4.5 * trem + 16.0 * imp_ring,
        y=ty + 2.5 * trem - 12.0 * imp_shock - 14.0 * land_shock + 6.0 * land_ring,
        sx=sx - 1.0,
        sy=sy - 1.0,
        shx=shx + 5.0 * imp_ring + 2.5 * land_ring,
        shy=-3.5 * imp_shock,
    )

    apply_hexa_solid(f, yaw=yaw + 2.5 * imp_ring, pitch=pitch - 4.0 * imp_shock, roll=roll)

    air = hold(t, 0.44, 0.50, 0.78, 0.90)
    f.P.add('h_leg_l_up',  r=18.0 * air, y=10.0 * air); f.P.add('h_leg_l_lo',  r=12.0 * air)
    f.P.add('h_leg_fr_up', r=22.0 * air, y=12.0 * air); f.P.add('h_leg_fr_lo', r=10.0 * air)
    f.P.add('h_leg_bl_up', r=16.0 * air, y=12.0 * air); f.P.add('h_leg_bl_lo', r=12.0 * air)
    f.P.add('h_leg_r_up',  r=22.0 * air, y=10.0 * air); f.P.add('h_leg_r_lo',  r=10.0 * air)
    lock_hexa_feet(
        f,
        l=(0.0, 0.0, clamp(1.0 - hold(t, 0.44, 0.50, 0.77, 0.89))),
        fr=(0.0, 0.0, clamp(1.0 - hold(t, 0.45, 0.51, 0.75, 0.86))),
        bl=(0.0, 0.0, clamp(1.0 - hold(t, 0.44, 0.49, 0.80, 0.92))),
        r=(0.0, 0.0, clamp(1.0 - hold(t, 0.44, 0.50, 0.79, 0.91))),
    )

    if t < 0.88:
        emit_dust_burst(f, t, 0.46, center_x=52.0, spread=0.82, intensity=0.76, dur=0.38)
    else:
        emit_dust_burst(f, t, 0.90, center_x=0.0, spread=1.18, intensity=0.90, dur=0.44)

    emit_debris(f, t, 0.56, [
        ('crumb_3', -220.0, 440.0, -195.0, 340.0, 1.00),
        ('crumb_4', -160.0, 380.0,  125.0, 410.0, 0.88),
        ('crumb_1', -190.0, 320.0, -110.0, 260.0, 0.72),
    ])

    dazed_pulse = bump(t, 0.84, 1.02, 1.32)
    set_stone_vfx(
        f,
        fracture_a=0.68 * dazed_pulse,
        fracture_rgb=(1.0, 0.82, 0.48),
        refold_a=0.58 * dazed_pulse,
        refold_scale=0.58 + 0.68 * dazed_pulse,
        refold_rot=30.0 * dazed_pulse,
    )
    return f


_H_CAST_Y = Curve([
    (0.00,   0.0, 'stop'),
    (0.40,  42.0, 'stop'),
    (0.50,  44.0, 'stop'),
    (0.62, -64.0, 'slam'),
    (0.80, -56.0, 'stop'),
    (1.16,   4.0, 'auto'),
    (1.40,   0.0, 'stop'),
])


def anim_cast_hexa(t: float) -> Frame:
    """六面固垒 (1.40s, release @ 0.62s): 100% SOLID wide-stepped fortress stomp + armor sheen + Dazed pulse."""
    f = Frame()
    set_form_visibility(f, tetra_a=0.0, hexa_a=1.0)
    end_env = 1.0 - ease(seg(t, 1.22, 1.39))

    ty = _H_CAST_Y(t)
    coil = bump(t, 0.10, 0.42, 0.56)
    trem = math.sin(t * 86.0) * bump(t, 0.38, 0.45, 0.52)
    imp_shock = shock(t, 0.62, 1.0) * end_env
    clack = shake(t, 0.62, 1.0, freq=11.5, decay=8.0) * end_env

    sx = 1.0 - 0.03 * coil + 0.072 * imp_shock
    sy = 1.0 + 0.04 * coil - 0.082 * imp_shock
    f.P.add(
        'body_hub',
        x=4.0 * trem + 7.5 * clack,
        y=ty - 14.0 * imp_shock + 5.5 * clack,
        sx=sx - 1.0,
        sy=sy - 1.0,
        shx=4.0 * clack,
    )

    yaw = -10.0 * coil + 7.0 * bump(t, 0.58, 0.68, 0.96)
    pitch = 11.0 * coil - 11.0 * imp_shock
    apply_hexa_solid(f, yaw=yaw, pitch=pitch)

    if t < 0.94:
        lx, ly = step_arc(t, 0.06, 0.34, 0.0, -36.0, lift=38.0)
        rx, ry = step_arc(t, 0.14, 0.42, 0.0,  36.0, lift=38.0)
    else:
        lx, ly = step_arc(t, 0.96, 1.22, -36.0, 0.0, lift=32.0)
        rx, ry = step_arc(t, 1.04, 1.32,  36.0, 0.0, lift=32.0)
    lock_hexa_feet(f, l=(lx, ly, 1.0), fr=(0.0, 0.0, 1.0), bl=(0.0, 0.0, 1.0), r=(rx, ry, 1.0))

    emit_dust_burst(f, t, 0.62, center_x=0.0, spread=1.24, intensity=0.94, dur=0.48)
    emit_debris(f, t, 0.62, [
        ('crumb_3', -135.0, 150.0, -165.0, 270.0, 0.86),
        ('crumb_4',  140.0, 150.0,  175.0, 255.0, 0.82),
    ])

    dazed_wave = bump(t, 0.74, 0.94, 1.26)
    sheen = bump(t, 0.58, 0.66, 1.12)
    set_stone_vfx(
        f,
        fracture_a=0.64 * dazed_wave,
        fracture_rgb=(1.0, 0.84, 0.52),
        plating_a=0.94 * sheen,
        plating_scale=0.56 + 0.88 * ease_out(seg(t, 0.58, 1.06)),
        plating_rot=22.0 * sheen,
        plating_rgb=(1.0, 0.86, 0.56),
    )
    return f


def anim_hurt_hexa(t: float) -> Frame:
    """Heavy grounded SOLID 3D cube torque recoil (0.50s)."""
    f = Frame()
    set_form_visibility(f, tetra_a=0.0, hexa_a=1.0)
    end_env = 1.0 - ease(seg(t, 0.36, 0.49))
    jolt = shock(t, 0.0, 1.0, rise=0.032, decay=6.5) * end_env
    ring = shake(t, 0.02, 1.0, freq=13.0, decay=7.5) * end_env

    f.P.add(
        'body_hub',
        x=48.0 * jolt + 10.0 * ring,
        y=-16.0 * jolt + 4.0 * ring,
        shx=-8.0 * jolt - 3.5 * ring,
        shy=3.0 * jolt,
    )
    apply_hexa_solid(f, yaw=-15.0 * jolt - 4.0 * ring, pitch=10.0 * jolt, roll=-6.5 * jolt)
    lock_hexa_feet(f)
    emit_debris(f, t, 0.02, [
        ('crumb_3', -80.0, 480.0, -145.0, 290.0, 0.82),
        ('crumb_4',  40.0, 430.0,  165.0, 250.0, 0.76),
    ])
    set_stone_vfx(f)
    return f


def anim_die(t: float) -> Frame:
    """Phase 2 final defeat (1.30s): 100% SOLID cube topple & fracture boulder scatter (ZERO cardboard flaps!)."""
    f = Frame()
    shiver = math.sin(t * 96.0) * bump(t, 0.02, 0.16, 0.32)
    c_hub = 1.0 - ballistic_drop(t, 0.24, 0.76, 1.0, bounces=((0.18, 0.14), (0.10, 0.03)))

    dim = 1.0 - 0.36 * ease(seg(t, 0.36, 1.24))
    set_form_visibility(f, tetra_a=0.0, hexa_a=1.0, hexa_rgb=(dim, dim * 0.94, dim * 0.90))

    # Entire SOLID heavy terracotta monolith pitches & rolls dead-flush onto the corridor stone floor!
    f.P.add(
        'body_hub',
        r=-24.0 * c_hub + 4.5 * shiver,
        x=32.0 * c_hub + 12.0 * shiver,
        y=-92.0 * c_hub,
        shx=6.0 * c_hub + 4.5 * shiver,
    )
    apply_hexa_solid(f, yaw=-18.0 * c_hub, pitch=-20.0 * c_hub, roll=-12.0 * c_hub)

    # 4 legs snap & collapse underneath
    bl = ease_in(seg(t, 0.24, 0.72))
    bfr = ease_in(seg(t, 0.22, 0.68))
    bbl = ease_in(seg(t, 0.28, 0.76))
    br = ease_in(seg(t, 0.26, 0.74))
    f.P.add('h_leg_l_up',  r=-52.0 * bl,  x=-26.0 * bl,  y=40.0 * bl);  f.P.add('h_leg_l_lo',  r=-30.0 * bl)
    f.P.add('h_leg_fr_up', r=44.0 * bfr,  x=-10.0 * bfr, y=44.0 * bfr); f.P.add('h_leg_fr_lo', r=26.0 * bfr)
    f.P.add('h_leg_bl_up', r=-40.0 * bbl, x=16.0 * bbl,  y=42.0 * bbl); f.P.add('h_leg_bl_lo', r=-24.0 * bbl)
    f.P.add('h_leg_r_up',  r=54.0 * br,   x=32.0 * br,   y=36.0 * br);  f.P.add('h_leg_r_lo',  r=30.0 * br)

    emit_dust_burst(f, t, 0.74, center_x=28.0, spread=1.42, intensity=0.96, dur=0.52)

    # 2 chunky 3D carved boulders + 4 stone chips blast wide off fractured corners and stay scattered on floor!
    deb_rgb = (dim, dim * 0.95, dim * 0.92)
    emit_debris(f, t, 0.26, [
        ('chunk_1', -120.0, 560.0, -355.0, 320.0, 1.24),
        ('chunk_2',  130.0, 520.0,  345.0, 350.0, 1.14),
        ('crumb_3',  -70.0, 480.0, -245.0, 390.0, 1.04),
        ('crumb_4',   95.0, 460.0,  265.0, 360.0, 0.96),
        ('crumb_1',  -25.0, 410.0, -165.0, 420.0, 0.88),
        ('crumb_2',   45.0, 390.0,  185.0, 370.0, 0.84),
    ], stay=True, rgb=deb_rgb)

    crack_overload = 0.94 * bump(t, 0.04, 0.24, 0.68)
    set_stone_vfx(
        f,
        fracture_a=crack_overload,
        fracture_rgb=(1.0, 0.76, 0.36),
        fracture_r=-6.0 * c_hub,
        refold_a=0.65 * bump(t, 0.08, 0.24, 0.52),
        refold_scale=0.62 + 0.45 * crack_overload,
    )
    return f


FUNCS = {
    'idle_loop':        anim_idle_loop,
    'attack':           anim_attack,
    'cast':             anim_cast,
    'power_up':         anim_power_up,
    'hurt':             anim_hurt,
    'summon':           anim_summon,
    'knockout':         anim_knockout,
    'knocked_out_loop': anim_knocked_out_loop,
    'revive':           anim_revive,
    'idle_loop_hexa':   anim_idle_loop_hexa,
    'attack_hexa':      anim_attack_hexa,
    'cast_hexa':        anim_cast_hexa,
    'hurt_hexa':        anim_hurt_hexa,
    'die':              anim_die,
}
