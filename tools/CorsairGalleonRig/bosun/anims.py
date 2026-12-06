"""V3 Anti-Goofy & Weighty Biomechanical Spine 4.2.43 animations for corsair_bosun_bot (号角水手长机, facing LEFT).

V3 Overhaul (keeps exact V2 ~286px scale, 1024x1024 POT atlas, exact trolley_hook setup pose, sh=0.00deg, & all clips/events):
- KILLED Looney Tunes +34.5px flying sailor cap in cast/hurt/power_up/die: bosun_cap stays firmly seated on the brass
  horn housing and only rattles/tilts 3-4.5px on its brim/hinge under peak acoustic blast or recoil.
- KILLED wind-up metronome ankle rocking in idle_loop: skids_base & stalk_leg stay solidly planted (0.0000px drift),
  replaced with dignified Victorian naval-automaton presence — rhythmic 3-bone ribbed bellows-neck breathing, subtle
  poise-filled upper-chest steam cycle, realistic 0.25s delayed pendulum lag on hanging brass ship's bell & clapper,
  composed baton-hand readiness, and occasional delicate dorsal valve steam wisp.
- UPGRADED cast (Dreadnought Foghorn Rally, 1.22s, cast_hit @ 0.48s): tight bellows inhale tilting horn +13deg upward-back
  with baton raised high signaling charge -> thunderous decisive forward snap (-12deg downward-forward pitch) with tight
  high-frequency brass flare vibration, baton slashing forward at players, hanging bell whipping backward through 3
  smoothly diminishing pendulum arcs, layered octagonal sonic rings, and 3-4px brim-seated cap rattle.
- UPGRADED attack (Commanding Bell Strike, 1.00s, hit @ 0.42s): clean upper-body coil & wide outer shoulder wind-up ->
  decisive forceful strike onto ship_bell flank -> 40deg damped pendulum swing & impact rings while chest absorbs recoil.
- FIXED zipline_slide (0.56s, loop): hangs vertically poised directly beneath trolley_hook (<= 7deg gentle drag tilt,
  0.0000px trolley_hook drift, +360deg/loop pulley wheel & sparks).
- COMPACT zipline_land (0.48s): compact vertical drop <= 10.5px, crisp ski-skid brake dust, bellows absorbs shock cleanly.
- UPGRADED die (1.14s): steam pressure hisses from bellows/valves, heavy brass horn pitches steadily nose-down dragging
  coat forward until horn mouth slams onto carpet with a weighted rock & dust puff (cap stays seated on horn housing).
"""
from __future__ import annotations

import math

import rigdef as R
from rigutil import (
    TAU, Frame, Pose, blend_poses, bump, clamp, ease, ease_in, ease_out, hold, key, kick_win, lerp, pkey, seg,
)

ANIMS = {
    'idle_loop':     (2.40, True),
    'zipline_slide': (0.56, True),
    'zipline_land':  (0.48, False),
    'cast':          (1.22, False),
    'attack':        (1.00, False),
    'hurt':          (0.44, False),
    'die':           (1.14, False),
    'power_up':      (0.90, False),
    'summon':        (0.78, False),
    'revive':        (0.88, False),
}

EVENTS = {
    'attack':   [('hit', 0.42)],
    'cast':     [('cast_hit', 0.48)],
    'power_up': [('cast_hit', 0.40)],
}


def _set_slot(f: Frame, name: str, r: float, g: float, b: float, a: float) -> None:
    f.extra.setdefault('slot_rgba', {})[name] = (clamp(r), clamp(g), clamp(b), clamp(a))


def _set_bellows(
    f: Frame,
    r_total: float = 0.0,
    compress_px: float = 0.0,
    s_curve: float = 0.0,
    bulge_sx: float = 0.0,
    r_parts: tuple[float, float, float] | None = None,
    c_parts: tuple[float, float, float] | tuple[float, float] | None = None,
) -> None:
    """Drive 3-bone weighted accordion leather neck cleanly (rigdef.post guarantees 0.000deg shear on horn_head!)."""
    if r_parts is not None:
        r0, r1, r2 = r_parts
    else:
        r0 = r_total * 0.30 + s_curve
        r1 = r_total * 0.36
        r2 = r_total * 0.34 - s_curve
    if c_parts is not None:
        dy1, dy2 = -c_parts[0], -c_parts[1]
    else:
        dy1 = dy2 = -compress_px * 0.50
    f.P.add('bellows_0', r=r0)
    f.P.add('bellows_1', r=r1, y=dy1, sx=bulge_sx)
    f.P.add('bellows_2', r=r2, y=dy2)
    # Taper top leather pleat neatly back into slate horn throat; rigdef.post handles exact orthogonal horn_head lock!
    if abs(bulge_sx) > 1e-5:
        b2 = f.P.get('bellows_2', (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
        f.P['bellows_2'] = (b2[0], b2[1], b2[2], b2[3] / (1.0 + bulge_sx), b2[4], b2[5], b2[6])
    f.extra['keep_horn_rigid'] = True


def idle_loop(t: float) -> Frame:
    """Dignified eerie Victorian naval-automaton presence (2.40s, loop).

    - skids_base & stalk_leg strictly planted (0.0000px drift, ZERO metronome ankle rocking!).
    - Rhythmic 3-bone ribbed bellows-neck steam-pressure breathing with smooth sequential pleat expansion/compression.
    - Poise-filled micro-posture shift in upper chest, realistic ~0.25s delayed pendulum lag on hanging brass ship's bell,
      composed authoritative baton-hand readiness, and delicate dorsal valve steam wisp once per cycle.
    """
    f = Frame()
    dur = 2.40
    u = (t / dur) % 1.0

    # Smooth steam-pressure breathing curve (gradual intake build -> dignified hold -> calm exhale)
    steam_p = pkey(u, (0.00, 0.0), (0.28, 0.85), (0.44, 1.0), (0.64, -0.45), (0.84, -0.70))
    steam_lag1 = pkey((u - 0.06) % 1.0, (0.00, 0.0), (0.28, 0.85), (0.44, 1.0), (0.64, -0.45), (0.84, -0.70))
    steam_lag2 = pkey((u - 0.12) % 1.0, (0.00, 0.0), (0.28, 0.85), (0.44, 1.0), (0.64, -0.45), (0.84, -0.70))
    # Subtle second-harmonic poise shimmer
    breath_s = math.sin(TAU * u)

    # skids_base & stalk_leg strictly untouched -> planted cast-brass pedestal (0.0000px drift, ZERO metronome rocking!)
    # Upper frockcoat torso performs only a dignified, poised chest elevation & micro-posture shift
    f.P.add('coat_torso',
            r=-1.35 * steam_p + 0.45 * math.sin(TAU * (u - 0.15)),
            y=1.65 * steam_p)

    # 3-bone ribbed bellows neck visibly breathes (accordion compression/expansion with internal steam pressure)
    _set_bellows(
        f,
        r_parts=(1.35 * steam_p, 1.75 * steam_lag1, 1.45 * steam_lag2),
        c_parts=(1.45 * steam_p, 1.65 * steam_lag1),
        bulge_sx=0.058 * max(0.0, steam_lag1) - 0.026 * max(0.0, -steam_lag1),
    )

    # Calm vigilant foghorn poise; officer cap stays FIRMLY seated on brass housing (zero cartoon hop!)
    f.P.add('horn_head', r=-1.4 * steam_lag2 + 1.1 * math.sin(TAU * (u - 0.22)))
    f.P.add('bosun_cap', r=-0.75 * math.sin(TAU * (u - 0.26)))

    # Rear pulley wheel & J-hook subtle mechanical tension settle
    f.P.add('trolley_wheel', r=2.6 * steam_p)
    f.P.add('trolley_hook_tip', r=-3.6 * math.sin(TAU * (u - 0.14)))

    # Realistic delayed pendulum lag (~0.25s = 0.104 phase of 2.40s) on hanging brass ship's bell & clapper!
    bell_phase = (u - 0.104) % 1.0
    clap_phase = (u - 0.175) % 1.0
    bell_lag = pkey(bell_phase, (0.00, 0.0), (0.28, 0.85), (0.44, 1.0), (0.64, -0.45), (0.84, -0.70))
    clap_lag = pkey(clap_phase, (0.00, 0.0), (0.28, 0.85), (0.44, 1.0), (0.64, -0.45), (0.84, -0.70))
    f.P.add('ship_bell', r=-4.8 * bell_lag - 1.2 * math.sin(TAU * 2.0 * bell_phase))
    f.P.add('bell_clapper', r=-7.2 * clap_lag - 2.0 * math.sin(TAU * 2.0 * clap_phase))

    # Subtle authoritative baton-hand readiness (calm deliberate officer poise, NOT bouncy metronome beats!)
    ready_u = pkey((u - 0.08) % 1.0, (0.00, 0.0), (0.34, 1.0), (0.52, 0.85), (0.78, -0.35))
    ready_w = pkey((u - 0.15) % 1.0, (0.00, 0.0), (0.34, 1.0), (0.52, 0.85), (0.78, -0.35))
    f.P.add('arm_upper', r=-2.8 * ready_u)
    f.P.add('arm_fore', r=-3.8 * ready_u + 1.2 * breath_s)
    f.P.add('bell_mallet', r=-4.6 * ready_w)

    # Occasional delicate steam wisp from dorsal valve (u = 0.60..0.84)
    quiv = bump(u, 0.58, 0.66, 0.76)
    f.P.add('whistle_pipes', r=-0.8 * steam_p + 1.5 * math.sin(TAU * 16.0 * u) * quiv)
    if 0.60 < u < 0.84:
        pu = seg(u, 0.60, 0.84)
        pa = math.sin(math.pi * pu) * 0.56
        pe = ease_out(pu)
        f.P.add('pipe_steam_a', r=10.0 * pe, x=15.0 * pe, y=20.0 * pe, s=-0.66 + 0.42 * pe)
        _set_slot(f, 'pipe_steam_a', 1.0, 1.0, 0.98, pa)
    if 0.66 < u < 0.87:
        pu2 = seg(u, 0.66, 0.87)
        pa2 = math.sin(math.pi * pu2) * 0.42
        pe2 = ease_out(pu2)
        f.P.add('pipe_steam_b', r=-8.0 * pe2, x=17.0 * pe2, y=15.0 * pe2, s=-0.70 + 0.36 * pe2)
        _set_slot(f, 'pipe_steam_b', 1.0, 1.0, 0.96, pa2)

    # Warm Victorian brass collar lamp pulse
    f.glow['jewel_glow'] = clamp(0.42 + 0.28 * (0.5 + 0.5 * math.sin(TAU * u + 0.25)) + 0.14 * quiv)
    f.glow['horn_glow'] = 0.04 + 0.04 * (0.5 + 0.5 * math.sin(TAU * u))
    f.P.add('ground_shadow', sx=-0.008 * steam_p)
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, 0.85)
    return f


def zipline_slide(t: float) -> Frame:
    """Vertically poised zip-line glide (0.56s, loop): <= 7deg gentle drag tilt under pinned trolley_hook (0.0000px drift!)."""
    f = Frame()
    dur = 0.56
    u = clamp(t / dur, 0.0, 1.0)
    cyc = u % 1.0
    s1 = math.sin(TAU * cyc)
    s2 = math.sin(TAU * cyc * 2.0 + 0.4)

    # Pin trolley_hook strictly to 0.0000 px world drift & keep rear brass trolley_arm upright on overhead wire!
    f.extra['pin_trolley_hook'] = True
    f.extra['trolley_arm_world_rot'] = -1.5 + 0.6 * s2

    # Hang vertically poised directly beneath trolley_hook (4.1..6.7 deg gentle slipstream drag, strictly <= 7deg!)
    f.P.add('hang_pivot', r=5.4 + 1.15 * s1 + 0.18 * s2)
    # Skis held poised & nearly horizontal ready for clean deck braking (zero cartoon ski-jumper bend!)
    f.P.add('skids_base', r=-5.5 + 1.0 * math.sin(TAU * (cyc - 0.18)))
    f.P.add('stalk_leg', r=4.2 - 0.6 * math.sin(TAU * (cyc - 0.12)))
    # Coat tail trails subtly back in slipstream
    f.P.add('coat_torso', r=2.4 + 0.7 * s1)

    # Ribbed bellows neck keeps horn aimed level & forward along the glide line
    _set_bellows(
        f,
        r_parts=(-2.2 - 0.4 * s1, -2.4 - 0.35 * math.sin(TAU * (cyc - 0.10)), -2.0 - 0.3 * math.sin(TAU * (cyc - 0.20))),
        compress_px=-1.2,
        bulge_sx=-0.02,
    )
    f.P.add('horn_head', r=-1.4 - 0.5 * s1)

    # Exact +360 deg/loop CCW spinning brass pulley wheel + natural slipstream J-hook flutter
    f.P.add('trolley_wheel', r=360.0 * u)
    f.P.add('trolley_hook_tip', r=14.0 + 4.5 * math.sin(TAU * (cyc * 2.0 - 0.25)))

    # Officer cap firmly seated on horn housing (subtle rushing-wind brim vibration only!)
    f.P.add('bosun_cap', r=1.8 + 1.4 * math.sin(TAU * cyc * 2.0), y=0.6 + 0.4 * abs(math.sin(TAU * cyc * 2.0)))

    # Hanging brass ship's bell under gravity + gentle slipstream drag
    f.P.add('ship_bell', r=11.5 + 3.2 * math.sin(TAU * (cyc - 0.22)))
    f.P.add('bell_clapper', r=8.5 + 6.0 * math.sin(TAU * (cyc * 2.0 - 0.34)))

    # Baton arm tucked composedly back in slipstream
    f.P.add('arm_upper', r=9.5 + 1.8 * math.sin(TAU * (cyc - 0.15)))
    f.P.add('arm_fore', r=7.0 + 2.2 * math.sin(TAU * (cyc - 0.26)))
    f.P.add('bell_mallet', r=8.5 + 2.8 * math.sin(TAU * (cyc - 0.36)))

    # Crisp golden friction sparks streaming behind brass pulley wheel
    pa = (cyc * 2.0) % 1.0
    pb = (cyc * 2.0 + 0.5) % 1.0
    sa_a = math.sin(math.pi * pa) ** 0.65
    sb_a = math.sin(math.pi * pb) ** 0.65
    f.P.add('slide_spark_a', r=-10.0 + 9.0 * pa, x=21.0 * pa, y=-4.5 * pa + 2.8 * sa_a, sx=-0.16 + 0.58 * pa)
    f.P.add('slide_spark_b', r=-15.0 - 10.0 * pb, x=25.0 * pb, y=-6.0 * pb + 2.4 * sb_a, sx=-0.14 + 0.54 * pb)
    _set_slot(f, 'slide_spark_a', 1.0, 0.96, 0.80, 0.96 * sa_a)
    _set_slot(f, 'slide_spark_b', 1.0, 0.90, 0.68, 0.92 * sb_a)

    f.P.add('ground_shadow', x=8.0, sx=-0.24, sy=-0.34)
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, 0.26)
    f.glow['jewel_glow'] = 0.72 + 0.12 * s2
    f.glow['horn_glow'] = 0.06
    return f


def zipline_land(t: float) -> Frame:
    """Compact Ski-Skid Brake Touchdown (0.48s): drop <= 10.5px, crisp ski-brake dust, bellows absorbs shock cleanly."""
    dur = 0.48
    f = Frame()
    f_idle0 = idle_loop(0.0)

    # Compact monotonic vertical drop (10.5px <= 12px!) landing smoothly onto twin skids @ t=0.11s
    drop_y = key(t, (0.00, 10.5), (0.06, 5.2), (0.11, 0.0), (0.48, 0.0))
    slide_x = key(t, (0.00, 18.0), (0.11, 10.5), (0.25, -2.5), (0.37, 0.6), (0.48, 0.0))
    hang_r = key(t, (0.00, 5.5), (0.11, 0.0), (0.48, 0.0))

    f.P.add('hang_pivot', r=hang_r, x=slide_x, y=drop_y)
    f.P.add('skids_base', r=key(t, (0.00, -5.5), (0.09, -2.0), (0.11, 0.0), (0.48, 0.0)))
    # Controlled dignified ski-brake brace (NOT floppy!)
    f.P.add('stalk_leg', r=key(t, (0.00, 4.0), (0.11, -2.5), (0.19, -6.5), (0.34, 1.4), (0.48, 0.0)))
    f.P.add('coat_torso',
            r=key(t, (0.00, 2.2), (0.11, 2.5), (0.20, -4.5), (0.35, 1.5), (0.48, 0.0)),
            y=key(t, (0.00, 0.0), (0.11, 0.0), (0.19, -6.0), (0.34, 1.2), (0.48, 0.0)))

    # 3-bone ribbed bellows neck absorbs touchdown shock cleanly!
    bel_r = key(t, (0.00, -6.2), (0.11, 2.5), (0.20, 11.0), (0.35, -3.2), (0.48, 0.0))
    bel_c = key(t, (0.00, -1.2), (0.11, 0.0), (0.19, 6.8), (0.34, -1.6), (0.48, 0.0))
    _set_bellows(
        f,
        r_total=bel_r,
        compress_px=bel_c,
        s_curve=key(t, (0.0, 0.0), (0.20, 3.6), (0.35, -1.2), (0.48, 0.0)),
        bulge_sx=0.10 * bump(t, 0.11, 0.19, 0.34),
    )
    f.P.add('horn_head', r=key(t, (0.00, -1.5), (0.21, 5.5), (0.36, -1.8), (0.48, 0.0)))
    # Officer cap stays firmly seated with tiny 1.8px shock seat
    cap_j = bump(t, 0.11, 0.19, 0.33)
    f.P.add('bosun_cap', r=-3.8 * cap_j, y=1.8 * cap_j)

    # Ship's bell swings naturally forward from braking momentum & damps cleanly
    b_sw = kick_win(t, 0.10, 0.47, freq=3.4, damp=4.2)
    c_sw = kick_win(t, 0.13, 0.48, freq=4.3, damp=3.8)
    f.P.add('ship_bell', r=lerp(11.5, 0.0, ease(seg(t, 0.0, 0.15))) - 26.0 * b_sw)
    f.P.add('bell_clapper', r=-34.0 * c_sw)
    f.P.add('trolley_hook_tip', r=lerp(14.0, 0.0, ease(seg(t, 0.0, 0.16))) - 18.0 * b_sw)
    f.P.add('trolley_wheel', r=key(t, (0.0, 0.0), (0.11, 92.0), (0.30, 128.0), (0.48, 128.0)) * (1.0 - ease(seg(t, 0.36, 0.48))))

    f.P.add('arm_upper', r=key(t, (0.00, 9.5), (0.20, -11.0), (0.36, 3.0), (0.48, 0.0)))
    f.P.add('arm_fore', r=key(t, (0.00, 7.0), (0.22, -13.0), (0.38, 3.5), (0.48, 0.0)))
    f.P.add('bell_mallet', r=key(t, (0.00, 8.5), (0.24, -12.0), (0.40, 3.5), (0.48, 0.0)))

    # Crisp ski-skid brake dust puff spraying forward-left & subtle kick behind skids
    du = seg(t, 0.105, 0.41)
    if 0.0 < du < 1.0:
        da = math.sin(math.pi * du) * (1.0 - 0.30 * du)
        de = ease_out(du)
        f.P.add('land_dust_l', x=slide_x - 30.0 * de, y=2.2 * da, sx=-0.42 + 0.96 * de, sy=-0.44 + 0.68 * da)
        f.P.add('land_dust_r', x=slide_x + 16.0 * de, y=1.6 * da, sx=-0.48 + 0.68 * de, sy=-0.50 + 0.52 * da)
        _set_slot(f, 'land_dust_l', 1.0, 1.0, 1.0, 0.90 * da)
        _set_slot(f, 'land_dust_r', 1.0, 1.0, 1.0, 0.70 * da)

    f.P.add('ground_shadow', x=slide_x, sx=key(t, (0.00, -0.14), (0.11, 0.0), (0.19, 0.12), (0.48, 0.0)))
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, lerp(0.50, 0.85, ease(seg(t, 0.0, 0.14))))
    f.glow['jewel_glow'] = lerp(0.72, f_idle0.glow['jewel_glow'], ease(seg(t, 0.14, dur)))
    f.glow['horn_glow'] = 0.04

    tail = ease(seg(t, 0.38, dur))
    if tail > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, tail)
        f.glow['jewel_glow'] = lerp(f.glow['jewel_glow'], f_idle0.glow['jewel_glow'], tail)
        f.glow['horn_glow'] = lerp(f.glow['horn_glow'], f_idle0.glow['horn_glow'], tail)
        _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, lerp(f.extra['slot_rgba']['ground_shadow'][3], f_idle0.extra['slot_rgba']['ground_shadow'][3], tail))
    return f


def cast(t: float) -> Frame:
    """Dreadnought Foghorn Rally (1.22s, cast_hit @ 0.48s):
    - Beat 1 (0.00-0.40s) Deep Bellows Inhale: ribbed neck compresses tightly, horn tilts +13deg upward-back (-13deg CCW),
      upper chest expands with pressurized steam, baton arm lifts high signaling charge!
    - Beat 2 (0.42-0.82s) Thunderous Forward Blast: horn snaps decisively forward to -12deg downward-forward (+12deg CCW)
      with tight high-frequency brass flare vibration, bellows extends forward under pressure, baton slashes crisply forward
      pointing at players, ship's bell whips backward from shockwave, 3 layered octagonal sonic rings burst from horn mouth,
      and bosun_cap ONLY rattles 3-4px on its brim/hinge (ZERO cartoon cap launch!).
    - Beat 3 (0.82-1.22s) Authoritative Settle: horn eases back with damped resonance, ship's bell swings through 3 smoothly
      diminishing pendulum arcs!
    """
    dur = 1.22
    f = Frame()
    f_idle0 = idle_loop(0.0)

    blast_env = hold(t, 0.44, 0.48, 0.72, 0.84)
    # Tight high-frequency metallic brass vibration on horn flare
    vib = math.sin(TAU * 30.0 * t) * blast_env
    vib2 = math.cos(TAU * 26.0 * t) * blast_env

    # Solidly planted brass pedestal: minimal dignified brace, ZERO cartoonish back-bend!
    f.P.add('stalk_leg', r=key(t,
                               (0.00, 0.0), (0.18, -1.6), (0.38, -2.6),
                               (0.45, 1.4), (0.49, 2.2), (0.72, 1.6),
                               (0.92, -0.6), (1.08, 0.3), (1.22, 0.0)))
    # Upper frockcoat expands proudly with pressurized steam -> leans authoritatively into forward blast
    f.P.add('coat_torso',
            r=key(t,
                  (0.00, 0.0), (0.20, -2.4), (0.38, -3.8),
                  (0.45, 2.2), (0.49, 3.4), (0.72, 2.4),
                  (0.92, -0.8), (1.08, 0.4), (1.22, 0.0)) + 0.55 * vib,
            y=key(t,
                  (0.00, 0.0), (0.22, 2.2), (0.38, 3.8),
                  (0.45, -1.5), (0.49, -2.2), (0.72, -1.4),
                  (0.92, 0.8), (1.22, 0.0)))

    # 3-bone ribbed bellows neck: compresses tightly & bulges on inhale -> extends forcefully forward on blast!
    bel_rot = key(t,
                  (0.00, 0.0), (0.20, -3.2), (0.38, -4.8),
                  (0.45, 3.2), (0.49, 4.6), (0.72, 3.6),
                  (0.92, -1.2), (1.08, 0.5), (1.22, 0.0)) + 0.9 * vib
    bel_comp = key(t,
                   (0.00, 0.0), (0.20, 6.2), (0.38, 10.2),    # Tight ribbed accordion inhale compression
                   (0.45, -4.8), (0.49, -7.8), (0.72, -6.2),  # Forceful pressurized forward extension
                   (0.92, 1.6), (1.08, -0.5), (1.22, 0.0)) + 0.7 * vib2
    bel_bulge = key(t,
                    (0.00, 0.0), (0.38, 0.16),
                    (0.49, -0.08), (0.72, -0.06),
                    (0.92, 0.03), (1.22, 0.0))
    bel_scurve = key(t, (0.00, 0.0), (0.38, -3.8), (0.49, 4.6), (0.72, 3.2), (0.94, -0.8), (1.22, 0.0))
    _set_bellows(f, r_total=bel_rot, compress_px=bel_comp, s_curve=bel_scurve, bulge_sx=bel_bulge)

    # Horn head: exact +13deg upward-back inhale (-13.0deg total CCW @ 0.38s) -> snaps decisively -12deg forward (+12.4deg total CCW @ 0.49s)!
    f.P.add('horn_head',
            r=key(t, (0.00, 0.0), (0.38, -1.8), (0.46, 2.0), (0.49, 2.2), (0.72, 1.8), (0.92, -1.0), (1.08, 0.4), (1.22, 0.0)) - 2.1 * vib,
            x=key(t, (0.00, 0.0), (0.38, 2.2), (0.48, -2.8), (0.72, -1.8), (0.94, 0.6), (1.22, 0.0)) + 1.35 * vib2)

    # ANTI-GOOFY CAP LOCK: firmly seated on brass horn housing — ONLY tight 3.0-4.0px metallic brim rattle on blast!
    cap_rat = hold(t, 0.45, 0.48, 0.70, 0.82)
    cap_y = key(t, (0.00, 0.0), (0.38, -0.5), (0.47, 3.2), (0.56, 3.6), (0.70, 2.8), (0.82, 0.0), (1.22, 0.0)) + 0.55 * abs(vib) * cap_rat
    cap_x = 0.8 * cap_rat + 0.35 * vib2 * cap_rat
    cap_r = key(t, (0.00, 0.0), (0.38, 2.2), (0.47, -5.8), (0.60, -4.5), (0.74, -3.2), (0.86, 1.2), (0.98, 0.0), (1.22, 0.0)) + 2.8 * vib * cap_rat
    f.P.add('bosun_cap', r=cap_r, x=cap_x, y=cap_y)

    # Hanging brass ship's bell whips backward from blast shockwave -> 3 smoothly diminishing pendulum arcs!
    bell_arc = kick_win(t, 0.46, 1.20, freq=2.65, damp=2.55)
    clap_arc = kick_win(t, 0.49, 1.21, freq=3.45, damp=2.35)
    f.P.add('ship_bell', r=key(t, (0.00, 0.0), (0.38, 12.0), (0.46, 6.0), (0.58, 0.0), (1.22, 0.0)) + 34.0 * bell_arc + 3.8 * vib)
    f.P.add('bell_clapper', r=key(t, (0.00, 0.0), (0.39, 14.0), (0.48, 0.0), (1.22, 0.0)) + 44.0 * clap_arc - 5.2 * vib2)
    f.P.add('trolley_hook_tip', r=20.0 * bell_arc + 3.2 * vib)
    f.P.add('trolley_wheel', r=10.0 * vib)

    # Naval commander baton choreography: lifts HIGH clear in front of horn signaling charge (0.36-0.40s)
    # -> slashes crisply forward pointing DEAD HORIZONTAL at players (0.48-0.76s)!
    f.P.add('arm_upper', r=key(t,
                               (0.00, 0.0), (0.16, -46.0), (0.36, -90.0), (0.40, -92.0),
                               (0.47, -70.0), (0.50, -68.0), (0.74, -64.0),
                               (0.98, -10.0), (1.12, 2.0), (1.22, 0.0)))
    f.P.add('arm_fore', r=key(t,
                              (0.00, 0.0), (0.18, -14.0), (0.37, -18.0), (0.41, -16.0),
                              (0.48, 22.0), (0.51, 24.0), (0.74, 22.0),
                              (1.00, 4.0), (1.22, 0.0)))
    f.P.add('bell_mallet', r=key(t,
                                 (0.00, 0.0), (0.20, -6.0), (0.38, -8.0),
                                 (0.49, 10.0), (0.52, 12.0), (0.76, 10.0),
                                 (1.02, 2.0), (1.22, 0.0)) + 2.0 * vib)

    # Dorsal valve steam hiss on pressurized inhale + authoritative exhaust on blast
    f.P.add('whistle_pipes', r=3.2 * math.sin(TAU * 22.0 * t) * (bump(t, 0.16, 0.30, 0.42) + blast_env))
    for slot_n, t0_a, t1_a, t0_b, t1_b, ang_d in [
        ('pipe_steam_a', 0.18, 0.42, 0.47, 0.84, 14.0),
        ('pipe_steam_b', 0.24, 0.44, 0.52, 0.90, -12.0),
    ]:
        if t0_a < t < t1_a:
            pu = seg(t, t0_a, t1_a)
            pa = math.sin(math.pi * pu) * 0.68
            pe = ease_out(pu)
            f.P.add(slot_n, r=ang_d * pe, x=17.0 * pe, y=20.0 * pe, s=-0.56 + 0.52 * pe)
            _set_slot(f, slot_n, 1.0, 1.0, 1.0, pa)
        elif t0_b < t < t1_b:
            pu = seg(t, t0_b, t1_b)
            pa = math.sin(math.pi * pu) * 0.88
            pe = ease_out(pu)
            f.P.add(slot_n, r=ang_d * 1.3 * pe, x=26.0 * pe, y=29.0 * pe, s=-0.42 + 0.80 * pe)
            _set_slot(f, slot_n, 1.0, 1.0, 1.0, pa)

    # 3 layered octagonal sonic rings bursting cleanly leftward from horn mouth!
    for sname, t_start, t_end, dist_x, s0, s1 in [
        ('sound_wave_a', 0.46, 0.76, -102.0, -0.44, 0.20),
        ('sound_wave_b', 0.52, 0.84, -128.0, -0.42, 0.26),
        ('sound_wave_c', 0.58, 0.92, -152.0, -0.40, 0.32),
    ]:
        if t_start < t < t_end:
            wu = seg(t, t_start, t_end)
            wa = ease(seg(wu, 0.0, 0.14)) * (1.0 - ease_in(seg(wu, 0.44, 1.0))) * 0.94
            we = ease_out(wu)
            f.P.add(sname, x=dist_x * we, y=3.5 * we, sx=lerp(s0, s1 * 0.74, we), sy=lerp(s0, s1, we))
            _set_slot(f, sname, 1.0, 1.0, 0.96, wa)

    f.glow['horn_glow'] = clamp(0.04 + 0.88 * blast_env + 0.12 * vib)
    f.glow['jewel_glow'] = clamp(f_idle0.glow['jewel_glow'] + 0.28 * bump(t, 0.14, 0.36, 0.46) + 0.56 * blast_env)
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, 0.85 + 0.05 * blast_env)

    env = ease(seg(t, 0.0, 0.07)) * (1.0 - ease(seg(t, 1.10, dur)))
    if env < 1.0:
        f.P = blend_poses(f_idle0.P, f.P, env)
        f.glow['jewel_glow'] = lerp(f_idle0.glow['jewel_glow'], f.glow['jewel_glow'], env)
        f.glow['horn_glow'] = lerp(f_idle0.glow['horn_glow'], f.glow['horn_glow'], env)
        _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, lerp(f_idle0.extra['slot_rgba']['ground_shadow'][3], f.extra['slot_rgba']['ground_shadow'][3], env))
    return f


def attack(t: float) -> Frame:
    """Commanding Bell Strike (1.00s, hit @ 0.42s):
    - Full upper-body coil & wide outer shoulder wind-up drawing baton arm clearly back-wide (0.00-0.25s)
    - Decisive forceful upward-forward strike onto brass ship_bell left rim @ 0.42s
    - Ship's bell swings dynamically (40deg damped pendulum) radiating crisp impact crescents while chest absorbs recoil!
    """
    dur = 1.00
    f = Frame()
    f_idle0 = idle_loop(0.0)

    # Planted stance with crisp authoritative upper-body coil -> weighted recoil absorption on bell impact
    f.P.add('stalk_leg', r=key(t, (0.00, 0.0), (0.24, -2.4), (0.42, 2.2), (0.56, -0.8), (1.00, 0.0)))
    f.P.add('coat_torso',
            r=key(t, (0.00, 0.0), (0.24, -5.2), (0.37, 2.0), (0.42, 3.8), (0.52, -2.8), (0.68, 0.8), (1.00, 0.0)),
            y=key(t, (0.00, 0.0), (0.24, -3.2), (0.42, 2.6), (0.52, -2.6), (0.72, 0.4), (1.00, 0.0)))

    # Ribbed bellows holds authoritative posture -> tight resonant brass shudder on bell impact
    ring_vib = kick_win(t, 0.42, 0.78, freq=18.0, damp=8.5)
    _set_bellows(
        f,
        r_total=key(t, (0.00, 0.0), (0.24, 3.2), (0.42, 1.4), (0.54, -2.6), (1.00, 0.0)) + 1.4 * ring_vib,
        compress_px=key(t, (0.00, 0.0), (0.24, 3.2), (0.42, -1.6), (0.54, 2.4), (1.00, 0.0)),
        bulge_sx=0.045 * bump(t, 0.08, 0.24, 0.36),
    )
    f.P.add('horn_head', r=key(t, (0.00, 0.0), (0.24, 2.0), (0.42, -1.2), (0.54, -2.4), (1.00, 0.0)) - 2.2 * ring_vib)
    # Officer cap stays firmly seated with subtle metallic micro-vibration
    f.P.add('bosun_cap', r=2.6 * ring_vib, y=1.8 * bump(t, 0.41, 0.46, 0.58))

    # Wide outer commanding backswing (baton extends wide OUT-LEFT in clean silhouette!) -> decisive whip UP-RIGHT striking ship_bell @ 0.42s!
    au_r = key(t,
               (0.00, 0.0), (0.14, -36.0), (0.24, -52.0),   # Draws shoulder wide out-left in clear commanding silhouette!
               (0.35, -45.0), (0.42, -41.5),                # Decisive forward-up strike into bell @ 0.42s!
               (0.48, -28.0), (0.60, -14.0),                # Controlled metallic rebound
               (0.82, 2.5), (1.00, 0.0))
    af_r = key(t,
               (0.00, 0.0), (0.16, 12.0), (0.26, 18.0),     # Forearm draws wide open out-left clear of body!
               (0.36, -34.0), (0.42, -88.0),                # Snaps decisively UP-RIGHT striking brass bell flank!
               (0.49, -52.0), (0.62, -22.0),
               (0.84, 3.0), (1.00, 0.0))
    ml_r = key(t,
               (0.00, 0.0), (0.18, 16.0), (0.28, 26.0),     # Clear mallet head lag behind wide forearm backswing!
               (0.36, -12.0), (0.42, -47.0),                # Brass mallet striker contacts left rim of ship_bell!
               (0.49, -22.0), (0.65, -8.0),
               (0.86, 2.5), (1.00, 0.0))
    f.P.add('arm_upper', r=au_r)
    f.P.add('arm_fore', r=af_r)
    f.P.add('bell_mallet', r=ml_r)

    # Dynamic 40deg damped pendulum swing on brass ship's bell + delayed inner clapper double-ring!
    b_kick = kick_win(t, 0.415, 0.98, freq=3.2, damp=3.1)
    c_kick = kick_win(t, 0.448, 1.00, freq=4.4, damp=2.8)
    f.P.add('ship_bell', r=key(t, (0.00, 0.0), (0.24, -4.5), (0.41, 0.0), (1.00, 0.0)) + 40.0 * b_kick)
    f.P.add('bell_clapper', r=key(t, (0.00, 0.0), (0.27, -7.0), (0.42, 0.0), (1.00, 0.0)) - 22.0 * bump(t, 0.415, 0.448, 0.51) + 52.0 * c_kick)
    f.P.add('trolley_hook_tip', r=14.0 * kick_win(t, 0.43, 0.94, freq=3.2, damp=4.0))

    # Crisp golden impact crescents radiating cleanly from struck brass bell
    for sn, t0, t1, dx_dir in [
        ('bell_ring_a', 0.415, 0.72, -19.0),
        ('bell_ring_b', 0.430, 0.76,  19.0),
    ]:
        if t0 < t < t1:
            cu = seg(t, t0, t1)
            ca = ease(seg(cu, 0.0, 0.12)) * (1.0 - ease_in(seg(cu, 0.42, 1.0))) * 0.96
            ce = ease_out(cu)
            f.P.add(sn, x=dx_dir * ce, s=-0.46 + 0.92 * ce)
            _set_slot(f, sn, 1.0, 0.98, 0.82, ca)

    ring_fl = bump(t, 0.41, 0.46, 0.74)
    f.glow['horn_glow'] = clamp(0.04 + 0.56 * ring_fl)
    f.glow['jewel_glow'] = clamp(f_idle0.glow['jewel_glow'] + 0.52 * ring_fl)
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, 0.85)

    env = ease(seg(t, 0.0, 0.06)) * (1.0 - ease(seg(t, 0.91, dur)))
    if env < 1.0:
        f.P = blend_poses(f_idle0.P, f.P, env)
        f.glow['jewel_glow'] = lerp(f_idle0.glow['jewel_glow'], f.glow['jewel_glow'], env)
        f.glow['horn_glow'] = lerp(f_idle0.glow['horn_glow'], f.glow['horn_glow'], env)
    return f


def hurt(t: float) -> Frame:
    """Weighted metallic recoil (0.44s): bellows absorbs jolt, bell clangs, cap only rattles 3.8px on brim (NO launch!)."""
    dur = 0.44
    f = Frame()
    f_idle0 = idle_loop(0.0)
    imp = bump(t, 0.0, 0.075, 0.38)
    rat = kick_win(t, 0.04, 0.41, freq=14.0, damp=7.5)

    f.P.add('stalk_leg', r=-4.8 * imp + 1.4 * rat)
    f.P.add('coat_torso', r=-6.8 * imp - 1.6 * rat, y=-4.2 * imp)
    _set_bellows(f, r_total=-12.5 * imp + 3.2 * rat, compress_px=7.8 * imp, bulge_sx=0.14 * imp)
    f.P.add('horn_head', r=-8.0 * imp - 2.6 * rat)

    # ANTI-GOOFY CAP LOCK: tight 3.8px metallic brim rattle only — NEVER detaches into air!
    cpop = bump(t, 0.02, 0.10, 0.28)
    f.P.add('bosun_cap', r=-6.5 * cpop + 2.8 * rat, x=1.2 * cpop, y=3.6 * cpop)

    f.P.add('ship_bell', r=34.0 * kick_win(t, 0.03, 0.43, freq=4.2, damp=4.2))
    f.P.add('bell_clapper', r=46.0 * kick_win(t, 0.05, 0.44, freq=5.2, damp=3.8))
    f.P.add('trolley_hook_tip', r=22.0 * rat)
    f.P.add('arm_upper', r=13.0 * imp + 3.8 * rat)
    f.P.add('arm_fore', r=18.0 * imp - 5.0 * rat)
    f.P.add('bell_mallet', r=22.0 * imp + 7.0 * rat)

    flick = 0.5 + 0.5 * math.sin(TAU * 20.0 * t)
    f.glow['jewel_glow'] = clamp(lerp(f_idle0.glow['jewel_glow'], 0.08 + 0.78 * flick, imp))
    f.glow['horn_glow'] = 0.04
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, 0.85)
    hf = bump(t, 0.0, 0.04, 0.14)
    f.tint = (1.0, 1.0 - 0.08 * hf, 1.0 - 0.12 * hf, 1.0)

    env = ease(seg(t, 0.0, 0.03)) * (1.0 - ease(seg(t, 0.36, dur)))
    if env < 1.0:
        f.P = blend_poses(f_idle0.P, f.P, env)
        f.glow['jewel_glow'] = lerp(f_idle0.glow['jewel_glow'], f.glow['jewel_glow'], env)
    return f


def die(t: float) -> Frame:
    """Weighted Steam-Deflating Collapse (1.14s):
    Steam pressure hisses out of the ribbed bellows neck & dorsal valves, collar jewel goes dark, heavy brass horn
    pitches steadily nose-down dragging the upper coat forward until the heavy brass mouth slams onto the carpet @ 0.60s
    with a weighted rock + small dust puff and settles dark. Officer cap stays ON the horn housing (NO detached cap!).
    """
    f = Frame()
    f_idle0 = idle_loop(0.0)

    # Collar jewel sputters and dies strictly dark (0.0000 by t=0.38s)
    sput = (0.5 + 0.5 * math.sin(TAU * 16.0 * t)) * bump(t, 0.04, 0.12, 0.28)
    f.glow['jewel_glow'] = clamp(f_idle0.glow['jewel_glow'] * (1.0 - ease(seg(t, 0.08, 0.36))) + 0.30 * sput) if t < 0.38 else 0.0
    f.glow['horn_glow'] = 0.0

    # Heavy weighted forward pitch: brass horn drags upper coat steadily nose-down until heavy slam @ 0.60s w/ muted weighted rock!
    f.P.add('stalk_leg', r=key(t,
                               (0.00, 0.0), (0.16, -2.5), (0.36, 14.0),
                               (0.60, 47.2), (0.71, 44.2), (0.82, 46.6),
                               (0.94, 46.2), (1.14, 46.2)))
    f.P.add('coat_torso',
            r=key(t, (0.00, 0.0), (0.16, -2.0), (0.38, 6.0), (0.60, 13.8), (0.71, 12.2), (0.84, 13.2), (1.14, 13.2)),
            y=key(t, (0.00, 0.0), (0.60, -4.2), (1.14, -4.2)))

    # Ribbed bellows neck loses steam pressure & sags forward under heavy brass horn mass
    bel_r = key(t,
                (0.00, 0.0), (0.14, 3.0), (0.36, 13.5),
                (0.60, 21.5), (0.71, 18.5), (0.84, 20.2), (1.14, 20.2))
    bel_c = key(t, (0.00, 0.0), (0.14, 1.5), (0.42, 6.5), (0.60, 8.8), (0.72, 8.0), (0.88, 8.4), (1.14, 8.4))
    _set_bellows(f, r_total=bel_r, compress_px=bel_c, s_curve=key(t, (0.0, 0.0), (0.60, 4.0), (1.14, 4.0)))
    f.P.add('horn_head', r=key(t,
                               (0.00, 0.0), (0.16, 4.0), (0.42, -6.0),
                               (0.60, -24.5), (0.71, -21.2), (0.82, -23.6),
                               (0.94, -23.2), (1.14, -23.2)))

    # ANTI-GOOFY CAP LOCK: cap stays firmly ON the brass horn housing — only tilts slightly down with impact!
    cap_jolt = bump(t, 0.58, 0.64, 0.78)
    f.P.add('bosun_cap',
            r=key(t, (0.00, 0.0), (0.58, 2.0), (0.66, 8.5), (0.80, 5.5), (1.14, 5.5)),
            x=-1.2 * ease(seg(t, 0.56, 0.72)),
            y=2.2 * cap_jolt)

    # Ship's bell & clapper hang heavy toward floorboards
    f.P.add('ship_bell', r=key(t, (0.00, 0.0), (0.16, 8.0), (0.60, -56.0), (0.72, -48.0), (0.84, -54.0), (0.98, -52.5), (1.14, -52.5)))
    f.P.add('bell_clapper', r=key(t, (0.00, 0.0), (0.20, 10.0), (0.66, -16.0), (0.86, -6.0), (1.14, -6.0)))
    f.P.add('trolley_hook_tip', r=key(t, (0.00, 0.0), (0.62, -55.0), (0.84, -53.0), (1.14, -53.0)))
    f.P.add('trolley_wheel', r=key(t, (0.00, 0.0), (0.62, -48.0), (0.90, -40.0), (1.14, -40.0)))

    # Mallet arm settles heavy resting cleanly on deck line
    f.P.add('arm_upper', r=key(t, (0.00, 0.0), (0.60, 16.5), (1.14, 16.5)))
    f.P.add('arm_fore', r=key(t, (0.00, 0.0), (0.64, 24.0), (1.14, 24.0)))
    f.P.add('bell_mallet', r=key(t, (0.00, 0.0), (0.68, 18.0), (1.14, 18.0)))

    # Small weighted carpet dust puff around heavy brass horn mouth on slam @ t=0.60s
    du = seg(t, 0.58, 0.96)
    if 0.0 < du < 1.0:
        da = ease(seg(du, 0.0, 0.14)) * (1.0 - ease_in(seg(du, 0.34, 1.0)))
        de = ease_out(du)
        f.P.add('land_dust_l', x=-122.0 - 40.0 * de, y=3.5 * da, sx=-0.26 + 0.98 * de, sy=-0.32 + 0.74 * da)
        f.P.add('land_dust_r', x=-78.0 + 30.0 * de, y=2.6 * da, sx=-0.30 + 0.82 * de, sy=-0.36 + 0.62 * da)
        _set_slot(f, 'land_dust_l', 1.0, 1.0, 1.0, 0.86 * da)
        _set_slot(f, 'land_dust_r', 1.0, 1.0, 1.0, 0.74 * da)

    # Steam pressure hissing out continuously as bellows collapses (0.08..0.52s) + faint dying exhaust (0.62..1.04s)
    if 0.08 < t < 0.52:
        pu0 = seg(t, 0.08, 0.52)
        pa0 = math.sin(math.pi * pu0) * 0.72
        pe0 = ease_out(pu0)
        f.P.add('pipe_steam_a', r=16.0 * pe0, x=15.0 * pe0, y=22.0 * pe0, s=-0.56 + 0.48 * pe0)
        _set_slot(f, 'pipe_steam_a', 0.90, 0.90, 0.86, pa0)
    elif 0.62 < t < 1.04:
        pu1 = seg(t, 0.62, 1.04)
        pa1 = math.sin(math.pi * pu1) * 0.56
        pe1 = ease_out(pu1)
        f.P.add('pipe_steam_a', r=-28.0 * pe1, x=15.0 * pe1, y=22.0 * pe1, s=-0.62 + 0.44 * pe1)
        _set_slot(f, 'pipe_steam_a', 0.86, 0.86, 0.82, pa1)
    if 0.16 < t < 0.56:
        pu2 = seg(t, 0.16, 0.56)
        pa2 = math.sin(math.pi * pu2) * 0.54
        pe2 = ease_out(pu2)
        f.P.add('pipe_steam_b', r=-14.0 * pe2, x=18.0 * pe2, y=18.0 * pe2, s=-0.62 + 0.40 * pe2)
        _set_slot(f, 'pipe_steam_b', 0.86, 0.86, 0.82, pa2)
    elif 0.68 < t < 1.06:
        pu3 = seg(t, 0.68, 1.06)
        pa3 = math.sin(math.pi * pu3) * 0.44
        pe3 = ease_out(pu3)
        f.P.add('pipe_steam_b', r=-34.0 * pe3, x=18.0 * pe3, y=16.0 * pe3, s=-0.68 + 0.36 * pe3)
        _set_slot(f, 'pipe_steam_b', 0.84, 0.84, 0.80, pa3)

    sp = ease(seg(t, 0.28, 0.68))
    f.P.add('ground_shadow', x=-94.0 * sp, sx=0.78 * sp, sy=0.06 * sp)
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, lerp(0.85, 0.93, sp))

    dim = ease(seg(t, 0.22, 0.94))
    f.tint = (lerp(1.0, 0.68, dim), lerp(1.0, 0.70, dim), lerp(1.0, 0.74, dim), 1.0)

    s_env = ease(seg(t, 0.0, 0.05))
    if s_env < 1.0:
        f.P = blend_poses(f_idle0.P, f.P, s_env)
        f.glow['jewel_glow'] = lerp(f_idle0.glow['jewel_glow'], f.glow['jewel_glow'], s_env)
        f.glow['horn_glow'] = lerp(f_idle0.glow['horn_glow'], f.glow['horn_glow'], s_env)
    return f


def power_up(t: float) -> Frame:
    """Brisk Dreadnought Horn Rally variant w/ tight 3.4px cap brim rattle & 2 octagonal sonic waves (0.90s, cast_hit @ 0.40s)."""
    dur = 0.90
    f = Frame()
    f_idle0 = idle_loop(0.0)
    bl = hold(t, 0.37, 0.41, 0.58, 0.72)
    vib = math.sin(TAU * 28.0 * t) * bl

    f.P.add('stalk_leg', r=key(t, (0.0, 0.0), (0.28, -2.2), (0.41, 1.8), (0.64, -0.6), (0.90, 0.0)))
    f.P.add('coat_torso',
            r=key(t, (0.0, 0.0), (0.28, -3.2), (0.41, 3.0), (0.66, -0.6), (0.90, 0.0)),
            y=key(t, (0.0, 0.0), (0.28, 3.0), (0.41, -1.8), (0.90, 0.0)))
    _set_bellows(
        f,
        r_total=key(t, (0.0, 0.0), (0.28, -4.4), (0.41, 4.2), (0.68, 0.0), (0.90, 0.0)) + 0.8 * vib,
        compress_px=key(t, (0.0, 0.0), (0.28, 8.5), (0.41, -6.5), (0.70, 0.0), (0.90, 0.0)),
        bulge_sx=key(t, (0.0, 0.0), (0.28, 0.14), (0.41, -0.07), (0.70, 0.0), (0.90, 0.0)),
    )
    f.P.add('horn_head', r=key(t, (0.0, 0.0), (0.28, -1.8), (0.41, 2.0), (0.90, 0.0)) - 1.8 * vib)
    # ANTI-GOOFY CAP LOCK: tight 3.4px brim rattle only!
    f.P.add('bosun_cap', r=-4.8 * bl + 2.2 * vib, x=0.7 * bl, y=3.2 * bl + 0.4 * abs(vib))
    f.P.add('ship_bell', r=26.0 * kick_win(t, 0.39, 0.88, freq=3.0, damp=3.2))
    f.P.add('bell_clapper', r=36.0 * kick_win(t, 0.41, 0.89, freq=4.0, damp=2.9))
    f.P.add('arm_upper', r=key(t, (0.0, 0.0), (0.28, -54.0), (0.42, -38.0), (0.66, -32.0), (0.90, 0.0)))
    f.P.add('arm_fore', r=key(t, (0.0, 0.0), (0.28, -26.0), (0.42, 12.0), (0.68, 8.0), (0.90, 0.0)))

    for sn, t0, t1, dx in [('sound_wave_a', 0.39, 0.70, -112.0), ('sound_wave_b', 0.45, 0.82, -138.0)]:
        if t0 < t < t1:
            wu = seg(t, t0, t1)
            wa = ease(seg(wu, 0.0, 0.14)) * (1.0 - ease_in(seg(wu, 0.45, 1.0))) * 0.94
            we = ease_out(wu)
            f.P.add(sn, x=dx * we, y=5.0 * we, s=-0.46 + 0.82 * we)
            _set_slot(f, sn, 1.0, 1.0, 0.96, wa)

    f.glow['horn_glow'] = clamp(0.04 + 0.80 * bl)
    f.glow['jewel_glow'] = clamp(f_idle0.glow['jewel_glow'] + 0.54 * bl)
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, 0.85)

    env = ease(seg(t, 0.0, 0.06)) * (1.0 - ease(seg(t, 0.80, dur)))
    if env < 1.0:
        f.P = blend_poses(f_idle0.P, f.P, env)
        f.glow['jewel_glow'] = lerp(f_idle0.glow['jewel_glow'], f.glow['jewel_glow'], env)
        f.glow['horn_glow'] = lerp(f_idle0.glow['horn_glow'], f.glow['horn_glow'], env)
    return f


def summon(t: float) -> Frame:
    """Poised ski-arrival brake + authoritative single bell toll + dorsal steam vent (0.78s)."""
    dur = 0.78
    f = Frame()
    f_idle0 = idle_loop(0.0)
    f.P.add('hang_pivot', x=key(t, (0.0, 22.0), (0.16, 0.0), (0.78, 0.0)), y=key(t, (0.0, 10.0), (0.15, 0.0), (0.78, 0.0)))
    f.P.add('stalk_leg', r=key(t, (0.0, 4.5), (0.18, -4.5), (0.40, 1.5), (0.78, 0.0)))
    f.P.add('coat_torso', y=key(t, (0.0, 0.0), (0.20, -4.8), (0.40, 1.8), (0.78, 0.0)))
    _set_bellows(
        f,
        r_total=key(t, (0.0, -5.0), (0.22, 6.5), (0.44, -3.5), (0.78, 0.0)),
        compress_px=key(t, (0.0, 0.0), (0.20, 5.2), (0.40, -3.2), (0.78, 0.0)),
    )
    f.P.add('arm_upper', r=key(t, (0.0, 8.0), (0.20, -20.0), (0.34, -41.5), (0.56, -10.0), (0.78, 0.0)))
    f.P.add('arm_fore', r=key(t, (0.0, 10.0), (0.20, 22.0), (0.34, -84.0), (0.58, -12.0), (0.78, 0.0)))
    f.P.add('bell_mallet', r=key(t, (0.0, 10.0), (0.22, 18.0), (0.34, -46.0), (0.60, -6.0), (0.78, 0.0)))
    f.P.add('ship_bell', r=36.0 * kick_win(t, 0.34, 0.77, freq=3.4, damp=3.6))
    f.P.add('bell_clapper', r=46.0 * kick_win(t, 0.36, 0.78, freq=4.5, damp=3.2))
    if 0.33 < t < 0.64:
        cu = seg(t, 0.33, 0.64)
        ca = math.sin(math.pi * cu) * 0.94
        f.P.add('bell_ring_a', x=-16.0 * ease_out(cu), s=-0.48 + 0.80 * ease_out(cu))
        f.P.add('bell_ring_b', x=16.0 * ease_out(cu), s=-0.48 + 0.80 * ease_out(cu))
        _set_slot(f, 'bell_ring_a', 1.0, 0.98, 0.82, ca)
        _set_slot(f, 'bell_ring_b', 1.0, 0.98, 0.82, ca)
    if 0.34 < t < 0.70:
        pu = seg(t, 0.34, 0.70)
        pa = math.sin(math.pi * pu) * 0.84
        pe = ease_out(pu)
        f.P.add('pipe_steam_a', x=20.0 * pe, y=24.0 * pe, s=-0.50 + 0.68 * pe)
        f.P.add('pipe_steam_b', x=22.0 * pe, y=19.0 * pe, s=-0.54 + 0.62 * pe)
        _set_slot(f, 'pipe_steam_a', 1.0, 1.0, 1.0, pa)
        _set_slot(f, 'pipe_steam_b', 1.0, 1.0, 1.0, pa)
    f.glow['jewel_glow'] = clamp(lerp(0.0, f_idle0.glow['jewel_glow'], ease(seg(t, 0.0, 0.34))) + 0.48 * bump(t, 0.32, 0.40, 0.68))
    f.glow['horn_glow'] = 0.04 + 0.24 * bump(t, 0.33, 0.40, 0.60)
    f.tint = (1.0, 1.0, 1.0, ease(seg(t, 0.0, 0.16)))
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, lerp(0.36, 0.85, ease(seg(t, 0.0, 0.22))))
    tail = ease(seg(t, 0.66, dur))
    if tail > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, tail)
        f.glow['jewel_glow'] = lerp(f.glow['jewel_glow'], f_idle0.glow['jewel_glow'], tail)
        f.glow['horn_glow'] = lerp(f.glow['horn_glow'], f_idle0.glow['horn_glow'], tail)
    return f


def revive(t: float) -> Frame:
    """Exact die(end) -> re-pressurize ribbed bellows upright with cap seated -> idle_loop(0) (0.88s)."""
    dur = 0.88
    f_dead = die(ANIMS['die'][0])
    f_idle0 = idle_loop(0.0)
    w = ease(seg(t, 0.0, dur))
    f = Frame()
    f.P = blend_poses(f_dead.P, f_idle0.P, w)
    f.P.add('bosun_cap', y=1.4 * bump(t, 0.40, 0.62, 0.80))
    ign = bump(t, 0.18, 0.44, 0.80)
    f.glow['jewel_glow'] = clamp(lerp(0.0, f_idle0.glow['jewel_glow'], w) + 0.56 * ign)
    f.glow['horn_glow'] = clamp(lerp(0.0, f_idle0.glow['horn_glow'], w) + 0.22 * ign)
    f.tint = tuple(lerp(f_dead.tint[i], 1.0, w) for i in range(4))
    _set_slot(f, 'ground_shadow', 1.0, 1.0, 1.0, lerp(0.93, 0.85, w))
    return f


FUNCS = {
    'idle_loop': idle_loop,
    'zipline_slide': zipline_slide,
    'zipline_land': zipline_land,
    'cast': cast,
    'attack': attack,
    'hurt': hurt,
    'die': die,
    'power_up': power_up,
    'summon': summon,
    'revive': revive,
}
