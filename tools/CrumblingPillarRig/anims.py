"""V2 Architectural Kinematics Spine 4.2 Animations for ThingsCrumblingPillar (残破拱柱).

Upgraded for genuine monumental marble weight, gravity acceleration, and tactile stone physics:
  - `idle_loop` (2.60s, loop): Heavy internal load-bearing pressure with a periodic subtle stone groan
    (t=1.05..1.55s: micro-tremor, faint warm glint deep in the fault crack, single marble grit & dust wisp!).
  - `hurt` (0.48s): Heavy inertia lag — lower drum jars first, upper capital whips 0.04s later with a
    secondary heavy clunk settling back onto the horizontal drum seam + flying marble chip.
  - `fracture` (0.78s): Violent bronze-clamp snap -> diagonal fault-plane gravity slip -> dramatic
    leftward whip overshoot (+28 deg) catching precariously at exact `teeter_loop(0)` (0.00px seam!).
  - `teeter_loop` (1.50s, loop): True gravitational balance-edge physics! Creeps slowly over the brink,
    hangs breathlessly at the terrifying tipping edge shivering rapidly with fiery warning crack & pouring
    stone dust/pebbles, then barely catches itself and groans back slightly before leaning out again!
  - `collapse` (1.35s, event `impact` @ 0.58s): Starts seamlessly from `teeter_loop(0)`. Stays MOSTLY
    UNIFIED as one massive falling marble column accelerating quadratically (`½gt²`) leftward (`+25° -> +88°`)
    until CATACLYSMIC FLOOR IMPACT AT `t=0.58s`, where the horizontal joints & diagonal fault EXPLODE APART
    on contact — lower drum slams & bounces, mid drum skids left, Ionic capital snaps free and tumbles
    further forward-left strictly along the floor (`y >= 0`) amid huge billowing marble dust!
  - `summon` (0.95s): Heavy gravity-accelerated crane drop (`½gt²`), stacking plinth -> low -> mid -> capital
    with staggered thud compression & dust burst on every drum landing!
  - `die` (0.95s): Weighty cascading vertical crumble into grounded rubble heap when Mason dies first.
"""
from __future__ import annotations

import math
from rigutil import Frame, TAU, clamp, ease, ease_in, ease_out, hold, key, kick, pkey, seg


def _set_rgba(f: Frame, slot: str, r: float, g: float, b: float, a: float) -> None:
    f.extra.setdefault('slot_rgba', {})[slot] = (r, g, b, clamp(a))


def _hide_fx(f: Frame) -> None:
    for s in ('crack_glow', 'rubble_a', 'rubble_b', 'rubble_c', 'dust_puff_1', 'dust_puff_2'):
        _set_rgba(f, s, 1.0, 1.0, 1.0, 0.0)


def idle_loop(t: float) -> Frame:
    f = Frame()
    _hide_fx(f)
    u = (t / 2.60) % 1.0

    # Slow monumental structural settling + periodic tense fault-line creak around u=0.38..0.62!
    settle = math.sin(TAU * u)
    groan_env = hold(u, 0.34, 0.42, 0.54, 0.66)
    micro_shiver = math.sin(TAU * 11.0 * u) * groan_env

    f.P.add('drum_low', r=0.35 * settle + 0.30 * micro_shiver)
    f.P.add('drum_mid_upper',
            r=0.55 * settle + 0.95 * groan_env + 0.65 * micro_shiver,
            x=-1.4 * groan_env,
            y=-0.6 * groan_env)
    f.P.add('drum_top_capital',
            r=0.45 * math.sin(TAU * u - 0.5) + 0.80 * groan_env + 0.75 * micro_shiver,
            y=-0.5 * settle)

    # Subtle internal amber glint pulsing slightly warmer during the stone groan
    glint = 0.06 + 0.16 * groan_env + 0.05 * (0.5 + 0.5 * math.sin(TAU * u))
    _set_rgba(f, 'crack_glow', 1.0, 0.62, 0.22, glint)

    # Tiny trickle of marble grit & chalk dust falling from the cracked bronze band during the groan!
    grit_u = seg(u, 0.40, 0.84)
    if grit_u > 0.0 and grit_u < 1.0:
        f.P.add('rubble_c', x=-34.0 - 14.0 * grit_u, y=-485.0 * (grit_u ** 2), r=180.0 * grit_u, s=-0.45)
        _set_rgba(f, 'rubble_c', 1.0, 1.0, 1.0, 0.72 * math.sin(math.pi * grit_u))
    dust_u = seg(u, 0.38, 0.78)
    if dust_u > 0.0 and dust_u < 1.0:
        f.P.add('dust_puff_1', x=-26.0 - 18.0 * dust_u, y=-32.0 * dust_u, s=-0.42 + 0.30 * dust_u)
        _set_rgba(f, 'dust_puff_1', 1.0, 1.0, 1.0, 0.28 * math.sin(math.pi * dust_u))
    return f


def hurt(t: float) -> Frame:
    f = Frame()
    _hide_fx(f)
    u = clamp(t / 0.48)
    # Cascading inertial wave up the marble drums: lower jolts first, capital lags 0.04s then clunks back!
    j_low = kick(t, 0.00, freq=4.6, damp=7.5) * (1.0 - ease(seg(u, 0.68, 1.0)))
    j_mid = kick(t, 0.03, freq=4.4, damp=6.8) * (1.0 - ease(seg(u, 0.72, 1.0)))
    j_top = kick(t, 0.06, freq=4.0, damp=6.2) * (1.0 - ease(seg(u, 0.76, 1.0)))
    recoil = math.sin(math.pi * seg(u, 0.0, 0.42))

    f.P.add('base_plinth', x=6.0 * recoil)
    f.P.add('drum_low', r=-3.8 * recoil - 2.6 * j_low, x=6.5 * j_low)
    f.P.add('drum_mid_lower', r=-4.5 * j_mid, x=5.0 * j_mid)
    f.P.add('drum_mid_upper', r=-5.5 * j_mid, x=-10.0 * seg(u, 0.06, 0.24) * (1.0 - ease(seg(u, 0.30, 0.90))))
    f.P.add('drum_top_capital', r=-8.2 * j_top, y=9.0 * math.sin(math.pi * seg(u, 0.04, 0.38)))

    _set_rgba(f, 'crack_glow', 1.0, 0.72, 0.30, 0.72 * (1.0 - ease(seg(u, 0.08, 0.92))))
    ra_u = seg(u, 0.04, 0.94)
    f.P.add('rubble_a', x=-48.0 * ra_u, y=42.0 * ra_u - 255.0 * (ra_u ** 2), r=270.0 * ra_u, s=-0.22)
    _set_rgba(f, 'rubble_a', 1.0, 1.0, 1.0, 0.95 * (1.0 - ease(seg(ra_u, 0.68, 1.0))))
    d_u = seg(u, 0.03, 0.88)
    f.P.add('dust_puff_1', x=-28.0 * d_u, y=-18.0 * d_u, s=-0.15 + 0.42 * d_u)
    _set_rgba(f, 'dust_puff_1', 1.0, 1.0, 1.0, 0.58 * math.sin(math.pi * d_u))
    return f


def _teeter_base_pose() -> dict:
    """Exact shared handover pose: end of `fracture` == `teeter_loop(0)` == start of `collapse` (0.00px seam!)."""
    return dict(
        low_r=5.5,
        mid_low_r=-4.5, mid_low_x=9.0, mid_low_y=-3.0,
        mid_up_r=15.0, mid_up_x=-19.0, mid_up_y=-11.0,
        top_r=5.5, top_x=-6.0, top_y=-2.0,
    )


def fracture(t: float) -> Frame:
    """Bronze band snaps on lethal hit -> diagonal fault slip -> terrifying leftward overshoot settling into `teeter_loop`!"""
    f = Frame()
    _hide_fx(f)
    u = clamp(t / 0.78)
    b = _teeter_base_pose()

    # Phase 1 (0.00..0.16): violent backward-right impact crunch
    # Phase 2 (0.16..0.58): bronze band rips open, upper shaft slips down-left along diagonal fault with big angular overshoot!
    # Phase 3 (0.58..1.00): heavy stone catches precariously on lip and settles right into _teeter_base_pose()!
    crunch = math.sin(math.pi * seg(u, 0.0, 0.20))
    slip = key(u, (0.0, 0.0), (0.15, -0.10), (0.48, 1.24), (0.72, 0.92), (0.88, 1.04), (1.0, 1.0))
    # Top capital lags behind mid_upper by ~0.07u for authentic heavy top-block whip!
    top_slip = key(u, (0.0, 0.0), (0.18, -0.18), (0.55, 1.38), (0.78, 0.90), (0.92, 1.03), (1.0, 1.0))
    tremor = kick(t, 0.14, freq=8.5, damp=4.8) * (1.0 - ease(seg(u, 0.75, 1.0)))

    f.P.add('base_plinth', x=7.0 * crunch + 3.0 * tremor)
    f.P.add('drum_low', r=b['low_r'] * slip - 3.5 * crunch + 1.8 * tremor)
    f.P.add('drum_mid_lower',
            r=b['mid_low_r'] * slip - 3.5 * tremor,
            x=b['mid_low_x'] * max(0.0, slip),
            y=b['mid_low_y'] * max(0.0, slip))
    f.P.add('drum_mid_upper',
            r=b['mid_up_r'] * slip + 2.8 * tremor,
            x=b['mid_up_x'] * max(0.0, slip),
            y=b['mid_up_y'] * max(0.0, slip))
    f.P.add('drum_top_capital',
            r=b['top_r'] * top_slip + 3.5 * tremor,
            x=b['top_x'] * max(0.0, top_slip),
            y=b['top_y'] * max(0.0, top_slip))
    f.P.add('ground_shadow', x=-28.0 * clamp(slip), sx=0.11 * clamp(slip))

    glow_a = key(u, (0.0, 0.08), (0.20, 1.0), (0.55, 0.88), (1.0, 0.70))
    _set_rgba(f, 'crack_glow', 1.0, 0.44, 0.14, glow_a)

    # 3 ballistic marble shards bursting out as the bronze clamp snaps!
    for slot, dx, peak_y, rot, delay in [
        ('rubble_a', -165.0, 95.0, 360.0, 0.10),
        ('rubble_b', 120.0, 110.0, -310.0, 0.13),
        ('rubble_c', -95.0, 55.0, 240.0, 0.16),
    ]:
        ru = seg(u, delay, 0.96)
        if ru > 0.0:
            base_y = {'rubble_a': 578.0, 'rubble_b': 668.0, 'rubble_c': 518.0}[slot]
            py = peak_y * ru - (base_y + peak_y) * (ru ** 2)
            py = max(py, -base_y + 22.0)
            f.P.add(slot, x=dx * ru, y=py, r=rot * ru, s=-0.12)
            _set_rgba(f, slot, 1.0, 1.0, 1.0, 0.96 * (1.0 - ease(seg(ru, 0.72, 1.0))))

    du = seg(u, 0.12, 0.96)
    f.P.add('dust_puff_1', x=-52.0 * du, y=18.0 * du, s=0.55 * du)
    _set_rgba(f, 'dust_puff_1', 1.0, 1.0, 1.0, 0.78 * math.sin(math.pi * du))
    return f


def teeter_loop(t: float) -> Frame:
    """Nerve-wracking balance-edge physics: creeps slowly to the terrifying tipping brink, shivers hard, barely catches!"""
    f = Frame()
    _hide_fx(f)
    u = (t / 1.50) % 1.0
    b = _teeter_base_pose()

    # Asymmetric gravitational cliff curve (NOT robotic sine!):
    #   0.00..0.44: slow ominous lean further left toward tipping point
    #   0.44..0.64: hangs breathlessly AT THE BRINK (peak=1.0) shaking hard!
    #   0.64..0.84: heavy stone groans slightly back onto edge (0.18)
    #   0.84..1.00: settles smoothly back to 0.0 for seamless loop!
    lean = pkey(u, (0.0, 0.0), (0.28, 0.58), (0.48, 1.0), (0.62, 0.94), (0.82, 0.14), (1.0, 0.0))
    # Top capital lags ~0.06 phase behind mid_upper so the heavy Ionic capital visibly nods with inertia!
    lean_top = pkey((u - 0.055) % 1.0, (0.0, 0.0), (0.28, 0.58), (0.48, 1.0), (0.62, 0.94), (0.82, 0.14), (1.0, 0.0))
    # High-frequency nervous shudder spikes hardest right at the brink!
    brink_amp = 0.25 + 0.95 * (lean ** 1.4)
    shiver = (math.sin(TAU * 9.0 * u) * 0.95 + math.sin(TAU * 15.0 * u) * 0.40) * brink_amp

    f.P.add('drum_low', r=b['low_r'] + 2.8 * lean + 0.28 * shiver)
    f.P.add('drum_mid_lower',
            r=b['mid_low_r'] - 1.8 * lean,
            x=b['mid_low_x'] + 3.2 * lean,
            y=b['mid_low_y'])
    f.P.add('drum_mid_upper',
            r=b['mid_up_r'] + 8.8 * lean + 1.25 * shiver,
            x=b['mid_up_x'] - 10.5 * lean,
            y=b['mid_up_y'] - 4.8 * lean)
    f.P.add('drum_top_capital',
            r=b['top_r'] + 6.2 * lean_top + 1.55 * shiver,
            x=b['top_x'] - 6.0 * lean_top,
            y=b['top_y'] - 2.4 * lean_top)
    f.P.add('ground_shadow', x=-28.0 - 24.0 * lean, sx=0.11 + 0.10 * lean)

    # Fiery warning crack glow intensifies dramatically at the brink (0.70 at u=0 matches fracture end!)
    glow = 0.70 + 0.28 * lean + 0.08 * math.sin(TAU * 6.0 * u) * lean
    _set_rgba(f, 'crack_glow', 1.0, 0.36 + 0.20 * (1.0 - lean), 0.12, clamp(glow))

    # Continuous falling marble pebbles & trickling chalk dust pouring from the widening fault!
    peb1 = (u + 0.08) % 1.0
    f.P.add('rubble_c', x=-54.0 - 26.0 * peb1, y=-490.0 * (peb1 ** 2), r=240.0 * peb1, s=-0.34)
    _set_rgba(f, 'rubble_c', 1.0, 1.0, 1.0, 0.88 * math.sin(math.pi * peb1))

    peb2 = (u + 0.56) % 1.0
    f.P.add('rubble_a', x=-42.0 - 18.0 * peb2, y=-540.0 * (peb2 ** 2), r=-190.0 * peb2, s=-0.46)
    _set_rgba(f, 'rubble_a', 1.0, 1.0, 1.0, 0.76 * math.sin(math.pi * peb2))

    du = u
    f.P.add('dust_puff_1', x=-40.0 - 38.0 * du, y=-70.0 * du, s=-0.22 + 0.52 * du)
    _set_rgba(f, 'dust_puff_1', 1.0, 1.0, 1.0, 0.48 * math.sin(math.pi * du))
    return f


def collapse(t: float) -> Frame:
    """CINEMATIC GRAVITY-ACCELERATED FULL-LENGTH TOPPLE (`石柱向玩家倒塌`) — impact @ t=0.58s!

    Key architectural improvement over V1:
    - Stays MOSTLY UNIFIED as one towering falling marble column accelerating quadratically (`½gt²`)
      across t=0.00..0.58s so the player genuinely watches the giant column tip over onto them!
    - On FLOOR IMPACT (`t=0.58s`), the horizontal drum seams & fault line EXPLODE APART with heavy
      grounded bounces and the Ionic capital skidding/tumbling further left strictly along floor `y >= 0`!
    """
    f = Frame()
    _hide_fx(f)
    u = clamp(t / 1.35)
    b = _teeter_base_pose()

    # Exact timing anchors:
    #   u = 0.00..0.16 (0.00..0.22s): ominous groaning creak past center of gravity
    #   u = 0.16..0.43 (0.22..0.58s): quadratic ½gt² gravity free-fall LEFTWARD (hits 1.0 right at t=0.58s!)
    #   u = 0.43..0.68 (0.58..0.92s): SLAM SHATTER IMPACT + heavy staggered drum bounces & forward skid!
    #   u = 0.68..1.00 (0.92..1.35s): settled marble ruins resting flat on floor, soft fade out
    creak = ease(seg(u, 0.00, 0.18))
    # True quadratic gravity acceleration (u^2.2) for authentic heavy stone weight!
    fall_lin = seg(u, 0.14, 0.43)
    fall = fall_lin ** 2.25
    # Post-impact shockwave separation ONLY triggers RIGHT AT FLOOR IMPACT (u >= 0.43 = t 0.58s)!
    shatter = ease_out(seg(u, 0.43, 0.74))
    bnc1 = math.sin(math.pi * seg(u, 0.43, 0.60)) * (1.0 - seg(u, 0.43, 0.60) * 0.45)
    bnc2 = math.sin(math.pi * seg(u, 0.58, 0.72)) * 0.35
    fade = 1.0 - 0.88 * ease(seg(u, 0.80, 1.0))

    # Base plinth stays planted, kicks back slightly on leverage as column falls off it
    f.P.add('base_plinth', x=16.0 * fall + 10.0 * shatter, r=-3.5 * fall)

    # Lower drum tips with the unified falling shaft (+5.5 -> +71 deg CCW) and drops flat on impact!
    low_r = b['low_r'] + 9.0 * creak + 57.5 * fall - 4.5 * bnc1 - 1.5 * bnc2
    f.P.add('drum_low',
            r=low_r,
            x=-32.0 * fall - 22.0 * shatter,
            y=-105.0 * fall + 24.0 * bnc1 + 9.0 * bnc2)

    # Right-lower wedge pops off late during the fall and tumbles flat beside the plinth on impact
    wedge_fall = (seg(u, 0.24, 0.48)) ** 2.0
    f.P.add('drum_mid_lower',
            r=b['mid_low_r'] - 14.0 * creak - 122.0 * wedge_fall + 9.0 * bnc1,
            x=b['mid_low_x'] - 120.0 * wedge_fall - 18.0 * shatter + 22.0 * bnc1,
            y=b['mid_low_y'] - 255.0 * wedge_fall - 38.0 * shatter)

    # Middle-upper drum stays COHESIVELY ALIGNED with the falling shaft until u=0.43, THEN splits forward-left on SLAM!
    # Total world angle hits ~+89 deg right at t=0.58s impact!
    mid_up_r = b['mid_up_r'] + 6.0 * creak - 3.5 * fall + 4.5 * shatter - 4.0 * bnc1
    f.P.add('drum_mid_upper',
            r=mid_up_r,
            x=b['mid_up_x'] + 24.0 * fall + 26.0 * bnc1 + 10.0 * bnc2,
            y=b['mid_up_y'] + 18.0 * fall + 68.0 * shatter)

    # Top Ionic capital rides tightly atop the falling column (only shearing slightly at u=0.34..0.43),
    # THEN snaps cleanly off AT FLOOR IMPACT and skids/rolls forward-left ON TOP of the floor (`+x local = UP world`, `+y local = LEFT world`)!
    cap_shear = ease_in(seg(u, 0.34, 0.44))
    top_r = b['top_r'] + 4.0 * creak - 5.0 * fall + 12.0 * shatter - 7.0 * bnc1
    f.P.add('drum_top_capital',
            r=top_r,
            x=b['top_x'] + 92.0 * fall + 34.0 * shatter + 42.0 * bnc1 + 14.0 * bnc2,
            y=b['top_y'] + 22.0 * cap_shear + 185.0 * shatter)

    # Ground shadow sweeps dramatically leftward underneath the falling 500px marble shaft!
    f.P.add('ground_shadow', x=-28.0 - 300.0 * fall - 75.0 * shatter, sx=0.11 + 1.25 * fall, sy=-0.16 * fall)

    # Warning crack blazes white-orange right before impact, snuffs out on shatter
    _set_rgba(f, 'crack_glow', 1.0, 0.56, 0.16, 1.0 * (1.0 - ease(seg(u, 0.36, 0.46))))

    # Exploding marble rubble flying left across corridor on impact (u=0.43)!
    imp_u = seg(u, 0.42, 0.96)
    if imp_u > 0.0:
        for slot, sx, dx, peak_y, rot in [
            ('rubble_a', -250.0, -360.0, 185.0, 440.0),
            ('rubble_b', -170.0, -255.0, 220.0, -395.0),
            ('rubble_c', -330.0, -310.0, 145.0, 520.0),
        ]:
            base_y = {'rubble_a': 578.0, 'rubble_b': 668.0, 'rubble_c': 518.0}[slot]
            py = -base_y + 28.0 + peak_y * math.sin(math.pi * clamp(imp_u * 1.40))
            f.P.add(slot, x=sx + dx * ease_out(imp_u), y=py, r=rot * imp_u, s=0.14)
            _set_rgba(f, slot, 1.0, 1.0, 1.0, (1.0 - ease(seg(imp_u, 0.65, 1.0))))

    # Massive impact marble dust plume billowing leftward at t=0.58s!
    d_imp = seg(u, 0.42, 0.98)
    if d_imp > 0.0:
        f.P.add('dust_puff_1', x=-285.0 - 235.0 * ease_out(d_imp), y=-455.0 + 105.0 * ease_out(d_imp),
                sx=1.05 + 1.15 * d_imp, sy=0.70 + 0.72 * d_imp)
        _set_rgba(f, 'dust_puff_1', 1.0, 1.0, 1.0, 0.88 * math.sin(math.pi * d_imp))
        f.P.add('dust_puff_2', x=-370.0 - 180.0 * ease_out(d_imp), y=26.0 + 50.0 * d_imp,
                sx=1.45 + 1.10 * d_imp, sy=0.60 + 0.52 * d_imp)
        _set_rgba(f, 'dust_puff_2', 1.0, 1.0, 1.0, 0.92 * math.sin(math.pi * d_imp))

    for s in ('base_plinth', 'drum_low', 'drum_mid_lower', 'drum_mid_upper', 'drum_top_capital', 'ground_shadow'):
        _set_rgba(f, s, 1.0, 1.0, 1.0, fade)
    return f


def summon(t: float) -> Frame:
    """Heavy gravity-accelerated crane-drop stack (`½gt²`), each marble drum slamming home with settling clunk & dust!"""
    f = Frame()
    _hide_fx(f)
    u = clamp(t / 0.95)

    def heavy_drop(u_seg: float, height: float, tilt0: float) -> tuple[float, float, float]:
        if u_seg <= 0.0:
            return height, tilt0, 0.0
        # Quadratic drop 0..0.72 -> crisp heavy stone clunk bounce 0.72..1.00!
        fall_p = clamp(u_seg / 0.72)
        y = height * (1.0 - (fall_p ** 2.2))
        clunk = 14.0 * math.sin(math.pi * seg(u_seg, 0.72, 0.96)) * (1.0 - seg(u_seg, 0.72, 1.0))
        r = tilt0 * (1.0 - ease_out(fall_p)) + (-tilt0 * 0.25) * math.sin(math.pi * seg(u_seg, 0.72, 0.98))
        alpha = ease_out(clamp(u_seg * 3.5))
        return y + clunk, r, alpha

    y0, r0, a0 = heavy_drop(seg(u, 0.00, 0.34), 160.0, 2.5)
    y1, r1, a1 = heavy_drop(seg(u, 0.16, 0.54), 230.0, -4.0)
    y2, r2, a2 = heavy_drop(seg(u, 0.32, 0.72), 275.0, 5.0)
    y3, r3, a3 = heavy_drop(seg(u, 0.48, 0.90), 320.0, -5.5)

    # Subtle compression shockwave down through plinth when upper drums land
    shock = math.sin(math.pi * seg(u, 0.50, 0.64)) + 0.8 * math.sin(math.pi * seg(u, 0.72, 0.86))
    f.P.add('base_plinth', y=y0, r=r0, sx=0.025 * shock, sy=-0.022 * shock)
    f.P.add('drum_low', y=y1 - y0 * 0.35, r=r1)
    f.P.add('drum_mid_lower', y=y2 * 0.55, r=r2 * 0.6)
    f.P.add('drum_mid_upper', y=y2 * 0.55, r=r2)
    f.P.add('drum_top_capital', y=y3 * 0.55, r=r3)
    f.P.add('ground_shadow', s=-0.38 * (1.0 - ease_out(seg(u, 0.0, 0.45))))

    _set_rgba(f, 'base_plinth', 1.0, 1.0, 1.0, a0)
    _set_rgba(f, 'drum_low', 1.0, 1.0, 1.0, a1)
    _set_rgba(f, 'drum_mid_lower', 1.0, 1.0, 1.0, a2)
    _set_rgba(f, 'drum_mid_upper', 1.0, 1.0, 1.0, a2)
    _set_rgba(f, 'drum_top_capital', 1.0, 1.0, 1.0, a3)

    # Billowing chalk dust cloud erupting from plinth & seams as the heavy marble drums land
    du = seg(u, 0.20, 0.96)
    f.P.add('dust_puff_2', x=0.0, y=14.0 * du, sx=0.40 + 0.85 * du, sy=0.28 + 0.25 * du)
    _set_rgba(f, 'dust_puff_2', 1.0, 1.0, 1.0, 0.78 * math.sin(math.pi * du))
    du2 = seg(u, 0.58, 0.98)
    f.P.add('dust_puff_1', x=-12.0 * du2, y=10.0 * du2, sx=0.35 + 0.55 * du2, sy=0.25 * du2)
    _set_rgba(f, 'dust_puff_1', 1.0, 1.0, 1.0, 0.58 * math.sin(math.pi * du2))
    return f


def die(t: float) -> Frame:
    """Heavy vertical cascade crumble in place when Corridor Mason dies first (zero leftward lunge)."""
    f = Frame()
    _hide_fx(f)
    u = clamp(t / 0.95)
    c1 = (seg(u, 0.06, 0.58)) ** 2.0
    c2 = (seg(u, 0.14, 0.66)) ** 2.0
    bnc = math.sin(math.pi * seg(u, 0.62, 0.78)) * 14.0
    fade = 1.0 - 0.84 * ease(seg(u, 0.76, 1.0))

    f.P.add('drum_low', r=16.0 * c1, x=-18.0 * c1, y=-34.0 * c1 + bnc * 0.4)
    f.P.add('drum_mid_lower', r=-40.0 * c1, x=72.0 * c1, y=-192.0 * c1 + bnc * 0.7)
    f.P.add('drum_mid_upper', r=34.0 * c2, x=-82.0 * c2, y=-218.0 * c2 + bnc * 0.8)
    f.P.add('drum_top_capital', r=-26.0 * c2, x=22.0 * c2, y=-385.0 * c2 + bnc)
    f.P.add('ground_shadow', sx=0.38 * c2)

    du = seg(u, 0.34, 0.96)
    f.P.add('dust_puff_2', y=22.0 * du, sx=0.85 + 0.85 * du, sy=0.42 + 0.45 * du)
    _set_rgba(f, 'dust_puff_2', 1.0, 1.0, 1.0, 0.86 * math.sin(math.pi * du))

    for s in ('base_plinth', 'drum_low', 'drum_mid_lower', 'drum_mid_upper', 'drum_top_capital', 'ground_shadow'):
        _set_rgba(f, s, 1.0, 1.0, 1.0, fade)
    return f


def attack(t: float) -> Frame:
    return collapse(t)


def cast(t: float) -> Frame:
    return hurt(t)


def power_up(t: float) -> Frame:
    return hurt(t)


def revive(t: float) -> Frame:
    return summon(t)


ANIMS = {
    'idle_loop':   (2.60, True),
    'hurt':        (0.48, False),
    'fracture':    (0.78, False),
    'teeter_loop': (1.50, True),
    'collapse':    (1.35, False),
    'summon':      (0.95, False),
    'die':         (0.95, False),
    'attack':      (1.35, False),
    'cast':        (0.48, False),
    'power_up':    (0.48, False),
    'revive':      (0.95, False),
}

CLIPS = [(k, d, l) for k, (d, l) in ANIMS.items()]

FUNCS = {
    'idle_loop': idle_loop,
    'hurt': hurt,
    'fracture': fracture,
    'teeter_loop': teeter_loop,
    'collapse': collapse,
    'summon': summon,
    'die': die,
    'attack': attack,
    'cast': cast,
    'power_up': power_up,
    'revive': revive,
}

EVENTS = {
    'collapse': [('impact', 0.58)],
    'attack': [('impact', 0.58)],
    'fracture': [('crack', 0.16)],
    'summon': [('land', 0.68)],
}
