"""V3 Authentic Horological Mechanical Choreography for ThingsTimewarpPocketwatch (时间扭曲之怀表).

Exact C# & Event Contract (9 Spine Clips, 6 Events — 1:1 with ThingsTimewarpPocketwatch.cs & NTimewarpPocketwatchClockSync.cs):
  1. `idle_loop`      (2.00s, loop=True)  — 4 crisp 2Hz escapement beats, top bow-ring counter-rock, rigid cast brass!
  2. `reverberate`    (1.45s, loop=False, events `hit_1`@0.36, `hit_2`@0.68, `hit_3`@1.00) — "Tick — Tock — CLAP!"
  3. `ripple`         (1.35s, loop=False, event `release`@0.56) — 3-click crown wind -> armored closed lid -> CCW rewind!
  4. `pendulum_slam`  (1.40s, loop=False, event `hit`@0.58) — Grandfather pendulum hoist (untangled chain!) -> crescent cleave!
  5. `midnight_chime` (1.50s, loop=False, event `release`@0.52) — 23:59 overwound tremor -> 00:00 cathedral bell toll!
  6. `hurt`           (0.50s, loop=False) — Heavy-brass top-bow knockback, lid clatter past edge-on, gear skip!
  7. `die`            (1.35s, loop=False) — Mainspring snaps -> freewheel run-down -> floor crash -> hunter lid clicks shut!
  8. `summon`         (0.85s, loop=False, COLD_START) — Closed hunter case -> crown click -> spring lid pop open!
  9. `revive`         (0.85s, loop=False, COLD_START) — Rewind rise from closed floor pose -> crown click -> lid pop open!

CRITICAL C# Additive Hand Contract:
  - `hour_hand`, `minute_hand`, `second_hand` have ZERO Spine keyframes in ALL 9 clips!
  - All Spine hand animations drive `hour_hand_fx`, `minute_hand_fx`, `second_hand_fx` additively!
  - All non-death clips return `*_hand_fx` cleanly to `0 mod 360 deg`!

Exact 3D Hinged Hunter Lid Contract:
  - Uses `R(+LID_HINGE_DEG + tilt) · diag(1, sy) · R(-LID_HINGE_DEG)` on (`lid_hinge_axis -> watch_lid`)
    and (`lid_outer_axis -> watch_lid_outer`) with strictly positive `sy >= 0.08` on EVERY frame ->
    0 negative scales, 0 triangle inversions, seamless edge-on swap!
"""
from __future__ import annotations

import math
from rigdef import LID_HINGE_DEG
from rigutil import Frame, TAU, clamp, bump, hold, kick, ease, ease_out, ease_in, seg, key

ANIMS = {
    'idle_loop':      (2.00, True),
    'reverberate':    (1.45, False),
    'ripple':         (1.35, False),
    'pendulum_slam':  (1.40, False),
    'midnight_chime': (1.50, False),
    'hurt':           (0.50, False),
    'die':            (1.35, False),
    'summon':         (0.85, False),
    'revive':         (0.85, False),
}

EVENTS = {
    'reverberate':    [('hit_1', 0.36), ('hit_2', 0.68), ('hit_3', 1.00)],
    'ripple':         [('release', 0.56)],
    'pendulum_slam':  [('hit', 0.58)],
    'midnight_chime': [('release', 0.52)],
}

COLD_START = ('summon', 'revive')


# ------------------------------------------------------------------
# Shared Horological Kinematics Helpers
# ------------------------------------------------------------------
def set_slot_rgba(f: Frame, slot: str, r: float = 1.0, g: float = 1.0, b: float = 1.0, a: float = 1.0) -> None:
    f.extra.setdefault('slot_rgba', {})[slot] = (r, g, b, clamp(a))


def hide_all_vfx(f: Frame) -> None:
    set_slot_rgba(f, 'fx_clock_ripple', 1.0, 1.0, 1.0, 0.0)
    set_slot_rgba(f, 'fx_time_slash', 1.0, 1.0, 1.0, 0.0)


def brass_shock(amt: float) -> tuple[float, float]:
    """Strict rigid cast-brass micro-impact impulse (NEVER rubber/slime squash; capped at +-1.8%!)."""
    a = clamp(amt, -0.018, 0.018)
    return (1.0 / (1.0 + a) - 1.0, a)


def set_hunter_lid(f: Frame, lid_open: float, tilt: float = 0.0) -> None:
    """Exact 3D orthographic projection of hinged hunter lid around HINGE_PIVOT (330, 338).

    `lid_open` range:
      +1.25 : Flung max wide open (bell-ring / spring-pop overshoot)
      +1.00 : Exact open rest art (`open_sy = 1.00`, 0.00px distortion!)
       0.00 : Vertical edge-on along hinge barrel (`open_sy = 0.12`, `close_sy = 0.08`, 1-2 frame alpha swap!)
      -1.00 : 100% flush closed brass hunter case (`close_sy = 1.00`, covers dial cleanly!)

    Strictly guarantees `sx = 1.0, sy >= 0.08` on all 4 lid bones on EVERY frame -> 0 negative scales & 0 inversions!
    """
    lid_open = clamp(lid_open, -1.02, 1.32)

    # Strictly positive foreshortening scales matching screen thickness (~34px) across edge-on swap!
    open_sy = max(0.08, 0.14 + 0.86 * max(0.0, lid_open))
    close_sy = max(0.08, 0.08 + 0.92 * max(0.0, -lid_open))

    # Crisp 100% opaque binary swap right at edge-on (paired with native Spine 4.2 stepped RGBA curve ->
    # ZERO semi-transparent ghost double-sliver at any framerate!)
    if lid_open >= 0.0:
        a_open, a_closed = 1.0, 0.0
    else:
        a_open, a_closed = 0.0, 1.0

    # Exact R(+LID_HINGE_DEG + tilt) · diag(1, sy) · R(-LID_HINGE_DEG)
    f.P.add('lid_hinge_axis', r=LID_HINGE_DEG + tilt, sy=open_sy - 1.0)
    f.P.add('watch_lid', r=-LID_HINGE_DEG)

    f.P.add('lid_outer_axis', r=LID_HINGE_DEG + tilt * 0.45, sy=close_sy - 1.0)
    f.P.add('watch_lid_outer', r=-LID_HINGE_DEG)

    set_slot_rgba(f, 'watch_lid', 1.0, 1.0, 1.0, a_open)
    set_slot_rgba(f, 'watch_lid_outer', 1.0, 1.0, 1.0, a_closed)


def escapement_progress_v3(u: float, n_ticks: int = 4) -> float:
    """Razor-crisp antique anchor-escapement ratchet advancing 0 -> 1 over n_ticks mechanical beats.

    Each 0.50s beat snaps sharply forward with 13% mechanical tooth overshoot, rebounds subtly against
    the pallet lock, and holds DEAD STILL until the next zero-crossing!
    Exact 0.0 at u=0 and exact 1.0 at u=1.
    """
    u = clamp(u, 0.0, 1.0)
    if u >= 1.0 - 1e-9:
        return 1.0
    pos = u * n_ticks
    idx = int(math.floor(pos))
    loc = pos - idx
    step = key(
        loc,
        (0.00, 0.00),
        (0.03, 0.00),
        (0.14, 1.13),   # crisp 13% mechanical ratchet overshoot!
        (0.22, 0.985),  # pallet fork lock catch!
        (0.30, 1.00),   # hard mechanical detent!
        (1.00, 1.00),   # dead-still escapement lock hold!
    )
    return (idx + step) / n_ticks


def tick_beat_pulse(u: float, n_ticks: int = 4) -> tuple[float, float]:
    """Returns (pulse_amp in [0..1], alt_sign in {-1, +1}) firing cleanly right after each beat.
    Guaranteed 0.0 at u=0.0 and u=1.0 for 0.00px loop closure!
    """
    pos = (u % 1.0) * n_ticks
    idx = int(math.floor(pos)) % n_ticks
    loc = pos - math.floor(pos)
    amp = bump(loc, 0.02, 0.11, 0.30)
    sign = 1.0 if (idx % 2 == 0) else -1.0
    return amp, sign


# ------------------------------------------------------------------
# 1. IDLE_LOOP (2.00s, loop=True) — "2Hz Antique Pocketwatch Escapement & Top-Suspended Brass Poise"
#    - 4 crisp escapement beats (0.00, 0.50, 1.00, 1.50s) coupled to 2 full gravity pendulum swings!
#    - Heavy Newton's-3rd-law counter-rock on `suspend_pivot` around top bow ring (622, 206)!
#    - ZERO rubber squash on `watch_case` (rigid cast brass!).
#    - ZERO keyframes on `hour_hand`, `minute_hand`, `second_hand`!
# ------------------------------------------------------------------
def _idle_state(u: float) -> tuple[dict[str, tuple[float, float, float, float, float]], float, float]:
    """Exact periodic state of all non-gear bones + (lid_open, lid_tilt) on phase u in [0, 1]."""
    ph1 = TAU * u        # 1Hz dignified hover breath (1 cycle / 2.00s)
    ph2 = 2.0 * TAU * u  # 2Hz pendulum cadence (2 full swings = 4 crisp beats / 2.00s!)

    t_amp, t_sgn = tick_beat_pulse(u, 4)

    # Top-suspended dignified levitation (body_root at top bow ring 622, 206)
    hover_x = 3.5 * math.sin(ph1)
    hover_y = 7.5 * math.sin(ph1 - 0.20)

    # Heavy Newton's-3rd-law pendular counter-rock around top bow ring (opposite phase to pendulum!)
    # + razor-sharp 0.55 deg mechanical escapement impulse on each beat!
    susp_r = -2.4 * math.sin(ph2 - 0.12) - 0.55 * t_sgn * t_amp

    # Solid cast-brass watch_case: ZERO rubber squash! Tiny crisp mechanical escapement shiver only!
    case_r = 0.35 * t_sgn * t_amp

    # Weighty antique gravity pendulum (+-26 deg, zero crossings right at u = 0, 0.25, 0.50, 0.75!)
    pend0_r = 26.0 * math.sin(ph2)
    pend1_r = 8.5 * math.sin(ph2 - 0.72)

    # Heavy gravity-draped fob chain catenary wave with staggered lag to suspend_pivot counter-rock
    ch0_r = 4.5 * math.sin(ph2 - 0.45) + 2.0 * math.sin(ph1 - 0.30)
    ch1_r = 1.8 + 6.2 * math.sin(ph2 - 0.95) + 2.4 * math.sin(ph1 - 0.80)
    ch2_r = 2.6 + 8.0 * math.sin(ph2 - 1.45) + 2.8 * math.sin(ph1 - 1.30)

    # Winding crown crisp plunger micro-pulse along +18 deg stem axis + pendular bow sway
    cr_push = -2.5 * t_amp
    cr_x = cr_push * 0.31
    cr_y = cr_push * 0.95 + 0.8 * math.sin(ph1)
    cr_r = 1.0 * math.sin(ph1 - 0.40) - 1.2 * t_amp
    bow_r = 2.4 * math.sin(ph2 - 0.12) + 3.2 * t_sgn * t_amp

    # Additive escapement hand micro-shimmers (strictly on *_fx children; C# owns parents!)
    min_fx_r = -1.2 * t_amp
    # Crisp 2Hz escapement tick shudder on second_hand_fx (quick forward twitch + detent settle to 0!)
    pos4 = (u % 1.0) * 4.0
    loc4 = pos4 - math.floor(pos4)
    sec_fx_r = key(
        loc4,
        (0.00,  0.00),
        (0.03,  0.00),
        (0.11, -1.80),  # crisp CW tick impulse!
        (0.19,  0.55),  # tiny mechanical spring-back detent!
        (0.28,  0.00),
        (1.00,  0.00),
    )

    # 3D spring hunter lid gentle breath (sy ~ 0.95..1.04) + crisp metallic tick resonance!
    lid_open = 1.00 + 0.042 * math.sin(ph1 - 0.45) - 0.022 * t_amp
    lid_tilt = 1.4 * math.sin(ph1 - 0.55) + 0.7 * t_sgn * t_amp

    bones = {
        'body_root':      (0.0,    hover_x, hover_y, 0.0, 0.0),
        'suspend_pivot':  (susp_r, 0.0,     0.0,     0.0, 0.0),
        'watch_case':     (case_r, 0.0,     0.0,     0.0, 0.0),
        'crown_root':     (cr_r,   cr_x,    cr_y,    0.0, 0.0),
        'bow_ring':       (bow_r,  0.0,     0.0,     0.0, 0.0),
        'pendulum_0':     (pend0_r, 0.0,    0.0,     0.0, 0.0),
        'pendulum_1':     (pend1_r, 0.0,    0.0,     0.0, 0.0),
        'chain_0':        (ch0_r,  0.0,     0.0,     0.0, 0.0),
        'chain_1':        (ch1_r,  0.0,     0.0,     0.0, 0.0),
        'chain_2':        (ch2_r,  0.0,     0.0,     0.0, 0.0),
        'minute_hand_fx': (min_fx_r, 0.0,   0.0,     0.0, 0.0),
        'second_hand_fx': (sec_fx_r, 0.0,   0.0,     0.0, 0.0),
    }
    return bones, lid_open, lid_tilt


IDLE0_BONES, IDLE0_LID_OPEN, IDLE0_LID_TILT = _idle_state(0.0)


def apply_idle0_bones(f: Frame, weight: float) -> None:
    """Blend exact idle_loop(0.0) non-lid rest snapshot into Frame by `weight` in [0, 1] for 0.00px boundaries."""
    if weight <= 1e-6:
        return
    for b, (r, x, y, sx, sy) in IDLE0_BONES.items():
        f.P.add(b, r=r * weight, x=x * weight, y=y * weight, sx=sx * weight, sy=sy * weight)


def blend_idle0_lid(lid_open: float, lid_tilt: float, act_env: float) -> tuple[float, float]:
    """Blend active clip's (lid_open, lid_tilt) seamlessly with idle_loop(0.0) by act_env in [0, 1]."""
    w0 = 1.0 - act_env
    return (lid_open * act_env + IDLE0_LID_OPEN * w0, lid_tilt * act_env + IDLE0_LID_TILT * w0)


def idle_loop(t: float) -> Frame:
    D = ANIMS['idle_loop'][0]
    u = clamp(t / D, 0.0, 1.0)
    f = Frame()
    hide_all_vfx(f)

    st, lid_open, lid_tilt = _idle_state(u)
    for b, (r, x, y, sx, sy) in st.items():
        f.P.add(b, r=r, x=x, y=y, sx=sx, sy=sy)
    set_hunter_lid(f, lid_open, lid_tilt)

    # 4 crisp 22.5-deg escapement tooth clicks (-90/+90 deg = 2 full teeth = 100% seamless loop!)
    prog = escapement_progress_v3(u, n_ticks=4)
    f.P.add('gear_right', r=-90.0 * prog)
    f.P.add('gear_left',  r=+90.0 * prog)

    return f


# ------------------------------------------------------------------
# 2. REVERBERATE (1.45s, events: hit_1@0.36, hit_2@0.68, hit_3@1.00)
#    "Tick — Tock — CLAP!" — Distinct mechanical snapping cadence:
#      - Hit 1 (0.36): Crown plunges, gears snap -90, upper-left lunge + 3D lid claps HALFWAY shut!
#      - Hit 2 (0.68): Crown clicks, gears snap -180, low-to-high lunge + 3D lid claps to EDGE-ON!
#      - Hit 3 (1.00): Heavy crown plunge, 3D lid SWINGS ALL THE WAY SHUT (watch_lid_outer visible!)
#                      ramming forward like a solid brass fist (gears -360), then crown pops & lid SPRINGS OPEN!
# ------------------------------------------------------------------
def reverberate(t: float) -> Frame:
    D = ANIMS['reverberate'][0]
    f = Frame()
    hide_all_vfx(f)

    env = hold(t, 0.0, 0.08, D - 0.15, D)
    apply_idle0_bones(f, 1.0 - env)

    bx = key(
        t,
        (0.00,    0.0),
        (0.20,   40.0),  # coil 1
        (0.36,  -84.0),  # HIT 1 upper-left snap!
        (0.45,  -48.0),
        (0.55,   34.0),  # coil 2 low-right
        (0.68, -104.0),  # HIT 2 reverse low-to-high!
        (0.77,  -56.0),
        (0.88,   56.0),  # deep coil 3
        (1.00, -134.0),  # HIT 3 closed brass-fist ram!
        (1.12,  -72.0),
        (1.28,   12.0),
        (D,       0.0),
    )
    by = key(
        t,
        (0.00,   0.0),
        (0.20,  16.0),
        (0.36,  24.0),   # Hit 1 crisp upper-left!
        (0.55, -14.0),   # Hit 2 dips low before surging upward!
        (0.68,  28.0),   # Hit 2 high upper-cut!
        (0.88,  30.0),
        (1.00, -10.0),   # Hit 3 level brass-fist ram!
        (1.16,  14.0),
        (D,      0.0),
    )

    k1 = kick(t, 0.36, freq=8.5, damp=10.5) * (1.0 - ease(seg(t, 0.49, 0.56)))
    k2 = kick(t, 0.68, freq=8.5, damp=10.5) * (1.0 - ease(seg(t, 0.81, 0.88)))
    k3 = kick(t, 1.00, freq=7.5, damp=7.5) * (1.0 - ease(seg(t, 1.24, D)))
    vib = k1 * 0.7 + k2 * 0.85 + k3 * 1.15

    # Top-bow suspension rock + rigid cast-brass case angle
    susp_r = key(
        t,
        (0.00,   0.0),
        (0.20,  -9.0),
        (0.36,  11.0),
        (0.55, -11.0),
        (0.68,  14.0),
        (0.88, -14.0),
        (1.00,  17.0),
        (1.16,   5.0),
        (1.32,  -2.0),
        (D,      0.0),
    ) + vib * 2.5
    case_r = key(
        t,
        (0.00,  0.0),
        (0.20, -4.0),
        (0.36,  5.0),
        (0.55, -5.0),
        (0.68,  7.0),
        (0.88, -6.0),
        (1.00,  8.0),
        (1.20,  2.0),
        (D,     0.0),
    ) + vib * 1.8

    # Strict cast-brass micro-shock (<= 1.8%, zero gummy squash!)
    sq = (
        bump(t, 0.33, 0.36, 0.43) * 0.014
        + bump(t, 0.65, 0.68, 0.75) * 0.016
        + bump(t, 0.97, 1.00, 1.10) * 0.018
    )
    sx, sy = brass_shock(sq)
    f.P.add('body_root', x=bx * env, y=by * env)
    f.P.add('suspend_pivot', r=susp_r * env)
    f.P.add('watch_case', r=case_r * env, sx=sx * env, sy=sy * env)

    # Signature 3D Hunter Lid "Half-Clap -> Edge-Clap -> FULL BRASS SHUT -> SPRING POP OPEN!"
    lid_open_raw = key(
        t,
        (0.00,  1.00),
        (0.20,  1.12),   # coil 1 opens wide
        (0.36,  0.22),   # HIT 1: CLAPS halfway shut!
        (0.45,  0.86),
        (0.55,  1.14),   # coil 2 opens wide
        (0.68,  0.04),   # HIT 2: CLAPS razor-sharp right to edge-on!
        (0.76,  0.90),
        (0.86,  1.18),   # coil 3 flings wide
        (1.00, -0.96),   # HIT 3: SWINGS ALL THE WAY SHUT (watch_lid_outer brass fist!)
        (1.08, -0.94),   # holds closed briefly through ram impact!
        (1.21,  1.18),   # crown pops -> SPRINGS WIDE OPEN!
        (1.31,  0.96),   # crisp metallic spring rebound
        (D,     1.00),
    )
    lid_tilt_raw = vib * 3.5
    lo, lt = blend_idle0_lid(lid_open_raw, lid_tilt_raw, env)
    set_hunter_lid(f, lo, lt)

    # Gears snap in 3 distinct crisp escapement steps (-90 -> -180 -> -360 = 0 mod 360!)
    gr_r = key(
        t,
        (0.00,    0.0),
        (0.20,   20.0),
        (0.36,  -98.0),
        (0.44,  -90.0),
        (0.55,  -72.0),
        (0.68, -190.0),
        (0.76, -180.0),
        (0.88, -152.0),
        (1.00, -372.0),
        (1.16, -356.0),
        (D,    -360.0),
    )
    f.P.add('gear_right', r=gr_r)
    f.P.add('gear_left',  r=-gr_r)

    # Winding crown plunges BEFORE each hit to trigger the clap, then POPS UP at 1.12s to spring lid open!
    cr_y = key(
        t,
        (0.00,   0.0),
        (0.24,  -9.5),   # plunge 1
        (0.38,   5.0),
        (0.57, -11.0),   # plunge 2
        (0.70,   6.0),
        (0.90, -14.0),   # heavy plunge 3
        (1.04, -10.0),
        (1.14,  13.5),   # POP! Springs lid back open!
        (1.30,  -2.0),
        (D,      0.0),
    )
    f.P.add('crown_root', x=cr_y * 0.31 * env, y=cr_y * 0.95 * env, r=(-susp_r * 0.25 + vib * 4.0) * env)
    f.P.add('bow_ring', r=(-susp_r * 0.45 + vib * 9.0) * env)

    # Heavy pendulum & 3-bone chain whip with crisp inertial lag
    pend0_r = key(
        t,
        (0.00,   0.0),
        (0.22,  26.0),
        (0.38, -32.0),
        (0.56,  30.0),
        (0.70, -36.0),
        (0.90,  42.0),
        (1.03, -48.0),
        (1.22,  18.0),
        (1.35,  -4.0),
        (D,      0.0),
    )
    pend1_r = key(
        t,
        (0.00,   0.0),
        (0.26,  10.0),
        (0.42, -13.0),
        (0.60,  11.0),
        (0.74, -14.0),
        (0.94,  14.0),
        (1.08, -16.0),
        (1.26,   8.0),
        (D,      0.0),
    )
    f.P.add('pendulum_0', r=pend0_r * env)
    f.P.add('pendulum_1', r=pend1_r * env)
    ch_drive = pend0_r * 0.55
    f.P.add('chain_0', r=(ch_drive * 0.72 + vib * 4.0) * env)
    f.P.add('chain_1', r=(ch_drive * 0.85 + vib * 6.5) * env)
    f.P.add('chain_2', r=(ch_drive * 0.96 + vib * 9.5) * env)

    # Additive clock-hand impact snaps (strictly on *_fx children, settling cleanly at 0!)
    m_tick = (
        bump(t, 0.32, 0.36, 0.46) * -32.0
        + bump(t, 0.64, 0.68, 0.78) * -42.0
        + bump(t, 0.96, 1.00, 1.20) * -60.0
    )
    s_tick = (
        bump(t, 0.32, 0.36, 0.46) * -75.0
        + bump(t, 0.64, 0.68, 0.78) * -95.0
        + bump(t, 0.95, 1.02, 1.24) * -140.0
    )
    f.P.add('minute_hand_fx', r=m_tick * env)
    f.P.add('second_hand_fx', r=s_tick * env)

    # Three distinct crisp fx_time_slash arcs clearly forward-left (keeping dial & clapping lid 100% legible!)
    s1 = bump(t, 0.31, 0.36, 0.47)
    s2 = bump(t, 0.63, 0.68, 0.79)
    s3 = bump(t, 0.94, 1.00, 1.16)
    if s1 >= s2 and s1 >= s3 and s1 > 0.01:
        p = seg(t, 0.31, 0.47)
        f.P.add('fx_time_slash_bone', x=-196.0 - 74.0 * p, y=58.0 - 46.0 * p, r=-18.0 + 28.0 * p, s=0.05 + 0.20 * p)
        set_slot_rgba(f, 'fx_time_slash', 1.0, 0.96, 0.88, min(1.0, s1 * 1.18))
    elif s2 >= s3 and s2 > 0.01:
        p = seg(t, 0.63, 0.79)
        f.P.add('fx_time_slash_bone', x=-210.0 - 78.0 * p, y=-38.0 + 76.0 * p, r=24.0 - 36.0 * p, s=0.14 + 0.22 * p)
        set_slot_rgba(f, 'fx_time_slash', 1.0, 0.94, 0.82, min(1.0, s2 * 1.20))
    elif s3 > 0.01:
        p = seg(t, 0.94, 1.16)
        f.P.add('fx_time_slash_bone', x=-224.0 - 88.0 * p, y=10.0 - 20.0 * p, r=-8.0 + 22.0 * p, s=0.34 + 0.30 * p)
        set_slot_rgba(f, 'fx_time_slash', 1.0, 0.98, 0.90, min(1.0, s3 * 1.25))

    return f


# ------------------------------------------------------------------
# 3. RIPPLE (1.35s, event: release@0.56)
#    "3-Click Crown Wind -> Armored Brass Lid Shut -> Backward Time Rewind!"
#      - 0.00..0.46s: Crown ratchets down 3 distinct clicks (`click-click-click!`) as watch elevates
#                     and 3D hunter lid SWINGS COMPLETELY SHUT (watch_lid_outer close_sy=1.00)!
#      - 0.56s (release): Crown POPS UP -> hunter lid FLINGS WIDE OPEN (1.22 spring bounce!) ->
#                         gears (+360 CCW), minute_hand_fx (+360 CCW), second_hand_fx (+720 CCW)
#                         WHIRL BACKWARD IN TIME with twin concentric fx_clock_ripple bursts!
# ------------------------------------------------------------------
def ripple(t: float) -> Frame:
    D = ANIMS['ripple'][0]
    f = Frame()
    hide_all_vfx(f)

    env = hold(t, 0.0, 0.08, D - 0.15, D)
    apply_idle0_bones(f, 1.0 - env)

    bx = key(
        t,
        (0.00,   0.0),
        (0.38,  22.0),
        (0.56, -22.0),
        (0.76,  -6.0),
        (1.08,   5.0),
        (D,      0.0),
    )
    by = key(
        t,
        (0.00,  0.0),
        (0.42, 46.0),   # elevates regally during 3-click armor wind-up!
        (0.56, 28.0),   # crisp temporal release pulse
        (0.74, 42.0),
        (1.08, 10.0),
        (D,     0.0),
    )
    k_rel = kick(t, 0.56, freq=5.5, damp=5.8) * (1.0 - ease(seg(t, 1.05, D)))

    # Subtle mechanical ratchet jolt on each of the 3 crown clicks (0.11, 0.24, 0.37s)
    c1 = bump(t, 0.07, 0.11, 0.17)
    c2 = bump(t, 0.20, 0.24, 0.30)
    c3 = bump(t, 0.33, 0.37, 0.44)
    clicks = c1 + c2 + c3

    susp_r = key(
        t,
        (0.00,  0.0),
        (0.42, -9.0),
        (0.56,  8.0),
        (0.80, -3.5),
        (D,     0.0),
    ) + k_rel * 3.5 - clicks * 1.4
    case_r = k_rel * 2.0 - clicks * 0.8

    sq = bump(t, 0.53, 0.57, 0.72) * 0.016
    sx, sy = brass_shock(sq)
    f.P.add('body_root', x=bx * env, y=by * env)
    f.P.add('suspend_pivot', r=susp_r * env)
    f.P.add('watch_case', r=case_r * env, sx=sx * env, sy=sy * env)

    # 3D Hunter Lid: swings COMPLETELY SHUT by 0.36s (Armored Brass Block!), holds flush closed through 0.50s,
    # then FLINGS WIDE OPEN (1.22 spring bounce!) right across release@0.56!
    lid_open_raw = key(
        t,
        (0.00,  1.00),
        (0.11,  0.42),   # click 1 starts closing
        (0.24, -0.38),   # click 2 crosses edge-on onto watch_lid_outer!
        (0.36, -1.00),   # click 3 LOCKS FLUSH CLOSED (100% armored brass dome!)
        (0.49, -1.00),   # armored block hold!
        (0.58,  1.22),   # RELEASE! FLINGS WIDE OPEN!
        (0.72,  0.94),   # brass hinge spring rebound
        (0.86,  1.06),
        (1.08,  1.00),
        (D,     1.00),
    )
    lid_tilt_raw = k_rel * 3.5
    lo, lt = blend_idle0_lid(lid_open_raw, lid_tilt_raw, env)
    set_hunter_lid(f, lo, lt)

    # 3-click crown ratchet plunge -> POP UP on release@0.56!
    cr_y = (
        -11.0 * c1 - 12.5 * c2 - 14.5 * c3
        + key(t, (0.00, 0.0), (0.44, -6.0), (0.56, 14.5), (0.74, 4.0), (D, 0.0))
    )
    f.P.add('crown_root', x=cr_y * 0.31 * env, y=cr_y * 0.95 * env, r=(k_rel * 4.5 - clicks * 2.5) * env)
    f.P.add('bow_ring', r=(key(t, (0.00, 0.0), (0.42, -10.0), (0.56, 16.0), (0.90, -4.0), (D, 0.0)) + k_rel * 8.0 + clicks * 5.0) * env)

    # Gears wind CW in 3 crisp notches (-32 -> -64 -> -96 deg), then WHIRL BACKWARD (+360 deg CCW!) on release!
    gr_r = key(
        t,
        (0.00,    0.0),
        (0.12,  -34.0),
        (0.18,  -32.0),
        (0.25,  -66.0),
        (0.31,  -64.0),
        (0.38,  -98.0),
        (0.49,  -96.0),
        (0.62,  105.0),
        (0.84,  295.0),
        (1.08,  358.0),
        (D,     360.0),  # exact 0 mod 360!
    )
    f.P.add('gear_right', r=gr_r)
    f.P.add('gear_left',  r=-gr_r)

    # Additive backward time rewind on minute_hand_fx (+360 CCW) & second_hand_fx (+720 CCW)!
    min_fx_r = key(
        t,
        (0.00,   0.0),
        (0.46, -16.0),
        (0.56,  95.0),
        (0.84, 315.0),
        (1.08, 358.0),
        (D,    360.0),
    )
    sec_fx_r = key(
        t,
        (0.00,   0.0),
        (0.46, -24.0),
        (0.58, 220.0),
        (0.84, 620.0),
        (1.08, 716.0),
        (D,    720.0),
    )
    f.P.add('minute_hand_fx', r=min_fx_r)
    f.P.add('second_hand_fx', r=sec_fx_r)

    # Pendulum & chain draw back under temporal tension then flare outward on release!
    pend0_r = key(t, (0.00, 0.0), (0.42, 26.0), (0.58, -28.0), (0.82, 16.0), (1.08, -7.0), (D, 0.0))
    pend1_r = key(t, (0.00, 0.0), (0.46, 10.0), (0.62, -12.0), (0.88, 8.0), (D, 0.0))
    f.P.add('pendulum_0', r=pend0_r * env)
    f.P.add('pendulum_1', r=pend1_r * env)
    f.P.add('chain_0', r=(pend0_r * 0.52 + k_rel * 7.0) * env)
    f.P.add('chain_1', r=(pend0_r * 0.70 + k_rel * 10.0) * env)
    f.P.add('chain_2', r=(pend0_r * 0.86 + k_rel * 13.0) * env)

    # Twin concentric chipped ochre-indigo fx_clock_ripple shockwaves bursting from (495, 495.5)!
    r1 = bump(t, 0.51, 0.62, 0.96)
    r2 = bump(t, 0.78, 0.88, 1.18)
    if r1 >= r2 and r1 > 0.01:
        p = ease_out(seg(t, 0.51, 0.96))
        sc = 0.42 + 1.50 * p
        f.P.add('fx_clock_ripple_bone', r=85.0 * p, s=sc - 1.0)
        set_slot_rgba(f, 'fx_clock_ripple', 1.0, 0.96, 0.88, min(1.0, r1 * 1.25))
    elif r2 > 0.01:
        p = ease_out(seg(t, 0.78, 1.18))
        sc = 0.50 + 1.28 * p
        f.P.add('fx_clock_ripple_bone', r=35.0 - 70.0 * p, s=sc - 1.0)
        set_slot_rgba(f, 'fx_clock_ripple', 0.92, 0.94, 1.0, min(0.85, r2 * 1.05))

    return f


# ------------------------------------------------------------------
# 4. PENDULUM_SLAM (1.40s, event: hit@0.58)
#    "Grandfather Pendulum Hoist & Crescent Cleave!"
#      - 0.00..0.44s: Watch tilts back-right hoisting crescent pendulum HIGH (+62 deg) while
#                     sweeping chain_0/1/2 CLEANLY UPWARD & BACK-RIGHT (+36/+28/+22 deg) -> ZERO tangling!
#      - 0.44..0.58s (hit@0.58): Full-arc pendulum hammer cleave (+62 -> -76 deg) with clean axial
#                     swing smear (pendulum_0 sy=+0.16 strictly across 0.50..0.62s!), bold forward-left
#                     fx_time_slash (x=-210..-310, clear of watch dial & crescent!), rigid brass recoil!
# ------------------------------------------------------------------
def pendulum_slam(t: float) -> Frame:
    D = ANIMS['pendulum_slam'][0]
    f = Frame()
    hide_all_vfx(f)

    env = hold(t, 0.0, 0.08, D - 0.15, D)
    apply_idle0_bones(f, 1.0 - env)

    bx = key(
        t,
        (0.00,    0.0),
        (0.36,   78.0),  # heavy coiled rear-back hoist!
        (0.44,   82.0),
        (0.58, -128.0),  # THUNDEROUS CRESCENT CLEAVE @ 0.58!
        (0.69, -102.0),
        (0.88,  -28.0),
        (1.12,   10.0),
        (D,       0.0),
    )
    by = key(
        t,
        (0.00,   0.0),
        (0.38,  48.0),   # rises high hoisting crescent pendulum!
        (0.58, -26.0),   # drives down-forward!
        (0.72,  -6.0),
        (0.96,  16.0),
        (D,      0.0),
    )
    k_hit = kick(t, 0.58, freq=6.2, damp=5.8) * (1.0 - ease(seg(t, 1.12, D)))

    susp_r = key(
        t,
        (0.00,   0.0),
        (0.38, -11.0),   # poised back-right tilt around top bow (keeps hoist arc dramatic!)
        (0.58,  10.0),   # tight forward-left drive (lets crescent bob cleave WAY forward-left!)
        (0.74,   5.0),
        (0.98,  -3.0),
        (D,      0.0),
    ) + k_hit * 3.0
    case_r = key(
        t,
        (0.00,  0.0),
        (0.38, -4.0),
        (0.58,  5.0),
        (0.76,  2.5),
        (D,     0.0),
    ) + k_hit * 1.8

    # Solid brass shock recoil (<= 1.8% max!)
    sq = bump(t, 0.55, 0.59, 0.72) * 0.018
    sx, sy = brass_shock(sq)
    f.P.add('body_root', x=bx * env, y=by * env)
    f.P.add('suspend_pivot', r=susp_r * env)
    f.P.add('watch_case', r=case_r * env, sx=sx * env, sy=sy * env)

    # Grandfather Crescent Pendulum: HOISTS CLEANLY BACK-RIGHT (+46 deg + centrifugal rod throw so 100% clear of bezel!)
    # -> MASSIVE UNOCCLUDED FORWARD-LEFT CLEAVE (-62 deg + dynamic 2D whip smear & safe 24px shaft extension; 40px still tucked behind case!)
    pend0_r = key(
        t,
        (0.00,   0.0),
        (0.38,  46.0),   # HOISTED HIGH & 100% UNOCCLUDED BACK-RIGHT!
        (0.45,  48.0),
        (0.58, -62.0),   # MASSIVE UNOCCLUDED FORWARD-LEFT HAMMER CLEAVE!
        (0.72, -48.0),
        (0.94,  24.0),   # heavy damped back-swing!
        (1.14,  -9.0),
        (1.28,   3.0),
        (D,      0.0),
    ) + k_hit * 4.5
    pend1_r = key(
        t,
        (0.00,   0.0),
        (0.42,  14.0),
        (0.53,  16.0),   # trailing drag during acceleration
        (0.60, -15.0),   # whips cleanly through impact!
        (0.78,  -9.0),
        (0.99,  10.0),
        (1.18,  -4.0),
        (D,      0.0),
    )
    # Centrifugal outward rod throw (max 24px of 64px hidden shaft -> 40px remains buried behind watch_case!)
    # + clean 2D axial swing smear strictly across 0.50..0.62s!
    pend_throw_y = key(t, (0.00, 0.0), (0.38, -16.0), (0.58, -24.0), (0.76, -8.0), (1.02, 0.0), (D, 0.0))
    pend_smear_sy = 0.16 * bump(t, 0.49, 0.56, 0.63)
    f.P.add('pendulum_0', r=pend0_r * env, y=pend_throw_y * env, sy=pend_smear_sy * env)
    f.P.add('pendulum_1', r=pend1_r * env)

    # ANTI-TANGLE CHAIN CHOREOGRAPHY:
    # Lifts chain_0 HIGH UPWARD & BACK-RIGHT (+70 deg!) above gear_right during hoist so the entire fob chain
    # clears the hoisted crescent pendulum with a wide, unmistakable gap of empty air (ZERO tangling!)
    f.P.add('chain_0', r=key(t, (0.00, 0.0), (0.38, 70.0), (0.46, 68.0), (0.60, -24.0), (0.86, 18.0), (1.14, -6.0), (D, 0.0)) * env)
    f.P.add('chain_1', r=key(t, (0.00, 0.0), (0.42, 18.0), (0.50, 16.0), (0.63, -22.0), (0.90, 15.0), (1.18, -5.0), (D, 0.0)) * env)
    f.P.add('chain_2', r=key(t, (0.00, 0.0), (0.45, 12.0), (0.52, 10.0), (0.66, -18.0), (0.95, 13.0), (1.22, -4.0), (D, 0.0)) * env)

    # 3D Hunter Lid opens wide during hoist, snaps fiercely across edge-on during cleave impact, then springs back!
    lid_open_raw = key(
        t,
        (0.00,  1.00),
        (0.38,  1.18),   # wide open during hoist
        (0.58, -0.58),   # slams past edge-on at cleave hit!
        (0.72, -0.35),
        (0.92,  1.12),   # rebounds wide open
        (1.14,  0.97),
        (D,     1.00),
    )
    lo, lt = blend_idle0_lid(lid_open_raw, k_hit * 4.5, env)
    set_hunter_lid(f, lo, lt)

    # Gears crank back during hoist then spin powerfully forward through impact!
    gr_r = key(
        t,
        (0.00,    0.0),
        (0.40,  110.0),
        (0.58, -245.0),
        (0.86, -348.0),
        (1.14, -364.0),
        (D,    -360.0),
    )
    f.P.add('gear_right', r=gr_r)
    f.P.add('gear_left',  r=-gr_r)

    # Crown lifts during hoist, compresses hard on smash impact, bow ring rattles!
    cr_y = key(t, (0.00, 0.0), (0.38, 9.0), (0.58, -12.0), (0.76, 8.0), (D, 0.0))
    f.P.add('crown_root', x=cr_y * 0.31 * env, y=cr_y * 0.95 * env, r=k_hit * 6.5 * env)
    f.P.add('bow_ring', r=(key(t, (0.00, 0.0), (0.38, 16.0), (0.58, -22.0), (0.80, 12.0), (D, 0.0)) + k_hit * 12.0) * env)

    # Additive clock-hand smash recoil (returns cleanly to 0!)
    f.P.add('minute_hand_fx', r=(bump(t, 0.54, 0.59, 0.86) * -46.0 + k_hit * 8.0) * env)
    f.P.add('second_hand_fx', r=(bump(t, 0.53, 0.59, 0.88) * -96.0 + k_hit * 14.0) * env)

    # Bold forward-left fx_time_slash projecting strictly into player strike zone (x = -210..-310)
    # so BOTH the watch dial AND the swinging crescent bob read 100% crystal-clear!
    s_arc = bump(t, 0.51, 0.58, 0.78)
    if s_arc > 0.01:
        p = seg(t, 0.51, 0.78)
        f.P.add(
            'fx_time_slash_bone',
            x=-210.0 - 100.0 * p,
            y=-42.0 - 52.0 * p,
            r=-24.0 + 42.0 * p,
            s=0.38 + 0.32 * p,
        )
        set_slot_rgba(f, 'fx_time_slash', 1.0, 0.95, 0.84, min(1.0, s_arc * 1.25))

    return f


# ------------------------------------------------------------------
# 5. MIDNIGHT_CHIME (1.50s, event: release@0.52)
#    "23:59 Overwound Tremor -> 00:00 Cathedral Bell Toll!"
#      - 0.00..0.46s: Overwound mainspring shudder! Crown jams down, 3D lid trembles closed over half
#                     the dial (watch_lid_outer close_sy ~ 0.65 rattling!), minute_hand_fx & second_hand_fx
#                     twitch furiously at 23:59, gears strain against escapement lock!
#      - 0.52s (release): Crown launches high -> 3D lid FLINGS MAX OPEN (open_sy=1.24 bell ring!) ->
#                     watch rises tall & stately -> minute_hand_fx -720, second_hand_fx +720, gears -360/+360 ->
#                     3 dramatic cathedral bell-clapper pendulum swings + twin HUGE fx_clock_ripple shockwaves!
# ------------------------------------------------------------------
def midnight_chime(t: float) -> Frame:
    D = ANIMS['midnight_chime'][0]
    f = Frame()
    hide_all_vfx(f)

    env = hold(t, 0.0, 0.08, D - 0.15, D)
    apply_idle0_bones(f, 1.0 - env)

    # 23:59 Overwound mainspring tremor (0.06..0.46s)
    tens = bump(t, 0.05, 0.34, 0.48)
    trem_x = tens * 6.0 * math.sin(TAU * 20.0 * t)
    trem_y = tens * 4.2 * math.cos(TAU * 24.0 * t)

    # 00:00 Bronze cathedral bell resonance starting cleanly at release@0.52!
    ring = kick(t, 0.52, freq=5.2, damp=3.2) * (1.0 - ease(seg(t, 1.18, D)))

    bx = key(
        t,
        (0.00,  0.0),
        (0.36, 16.0),
        (0.52, -14.0),
        (0.78,  -5.0),
        (1.12,   5.0),
        (D,      0.0),
    ) + trem_x + ring * 9.0

    by = key(
        t,
        (0.00,   0.0),
        (0.38, -20.0),  # crouches tight under 23:59 overwound strain!
        (0.45, -22.0),
        (0.52,  60.0),  # RISES TALL & STATELY ON 00:00 MIDNIGHT TOLL!
        (0.74,  64.0),
        (1.06,  30.0),
        (1.30,   5.0),
        (D,      0.0),
    ) + trem_y + ring * 6.5

    susp_r = key(
        t,
        (0.00,  0.0),
        (0.38, -8.0),
        (0.52,  7.0),
        (0.84, -3.5),
        (D,     0.0),
    ) + ring * 7.5 + tens * 3.0 * math.sin(TAU * 18.0 * t)
    case_r = ring * 3.0 + tens * 1.8 * math.cos(TAU * 21.0 * t)

    sq = bump(t, 0.49, 0.54, 0.70) * 0.018
    sx, sy = brass_shock(sq)
    f.P.add('body_root', x=bx * env, y=by * env)
    f.P.add('suspend_pivot', r=susp_r * env)
    f.P.add('watch_case', r=case_r * env, sx=sx * env, sy=sy * env)

    # 3D Hunter Lid: trembles half-closed over dial (`watch_lid_outer` close_sy ~ 0.65 rattling!) during 23:59,
    # then FLINGS MAX OPEN (`open_sy = 1.24`, i.e., lid_open = 1.27!) with damped bronze-bell spring ring!
    lid_open_raw = key(
        t,
        (0.00,  1.00),
        (0.24, -0.58),   # closes halfway over dial under tension (`close_sy ~ 0.62`!)
        (0.43, -0.64),   # rattles half-shut right at 23:59!
        (0.54,  1.27),   # 00:00 RELEASE: FLINGS MAX OPEN (`open_sy = 1.24`!)
        (0.72,  1.04),   # bronze-bell spring ring
        (0.88,  1.16),
        (1.08,  1.02),
        (D,     1.00),
    ) + tens * 0.08 * math.sin(TAU * 22.0 * t) + ring * 0.08
    lid_tilt_raw = ring * 6.0 + tens * 3.5 * math.sin(TAU * 20.0 * t)
    lo, lt = blend_idle0_lid(lid_open_raw, lid_tilt_raw, env)
    set_hunter_lid(f, lo, lt)

    # Gears strain tightly against escapement lock then WHIRL FURIOUSLY (-360/+360 deg)!
    gr_r = key(
        t,
        (0.00,    0.0),
        (0.42,   30.0),
        (0.52,  -95.0),
        (0.82, -305.0),
        (1.14, -366.0),
        (1.32, -358.0),
        (D,    -360.0),
    )
    f.P.add('gear_right', r=gr_r)
    f.P.add('gear_left',  r=-gr_r)

    # 23:59 strained mechanical twitch -> 00:00 dramatic -720 deg minute_hand_fx & +720 deg second_hand_fx sweep!
    min_fx_r = key(
        t,
        (0.00,    0.0),
        (0.44,    6.0),
        (0.54, -140.0),
        (0.86, -610.0),
        (1.16, -726.0),
        (D,    -720.0),
    ) + tens * 12.0 * math.sin(TAU * 24.0 * t)
    sec_fx_r = key(
        t,
        (0.00,   0.0),
        (0.44, -10.0),
        (0.54, 180.0),
        (0.86, 620.0),
        (1.16, 728.0),
        (D,    720.0),
    ) + tens * 26.0 * math.cos(TAU * 28.0 * t)
    f.P.add('minute_hand_fx', r=min_fx_r)
    f.P.add('second_hand_fx', r=sec_fx_r)

    # Crown jams all the way down during 23:59, then launches high on 00:00 bell chime!
    cr_y = key(t, (0.00, 0.0), (0.38, -15.5), (0.45, -16.0), (0.54, 16.0), (0.86, 6.0), (D, 0.0))
    f.P.add('crown_root', x=cr_y * 0.31 * env, y=cr_y * 0.95 * env, r=(ring * 8.5 + tens * 5.0 * math.sin(TAU * 20.0 * t)) * env)
    f.P.add('bow_ring', r=(ring * 16.0 + tens * 8.0 * math.cos(TAU * 20.0 * t)) * env)

    # 3 dramatic cathedral bell-clapper pendulum swings synced to twin shockwaves!
    pend0_r = key(
        t,
        (0.00,   0.0),
        (0.38,  24.0),
        (0.56, -48.0),   # TOLL 1 (left!)
        (0.78,  44.0),   # TOLL 2 (right!)
        (1.00, -30.0),   # TOLL 3 (left!)
        (1.22,  11.0),
        (D,      0.0),
    ) + tens * 5.0 * math.sin(TAU * 19.0 * t)
    pend1_r = key(
        t,
        (0.00,   0.0),
        (0.42,   9.0),
        (0.60, -16.0),
        (0.82,  15.0),
        (1.04, -11.0),
        (1.26,   5.0),
        (D,      0.0),
    )
    f.P.add('pendulum_0', r=pend0_r * env)
    f.P.add('pendulum_1', r=pend1_r * env)
    f.P.add('chain_0', r=(pend0_r * 0.52 + tens * 5.0 * math.sin(TAU * 18.0 * t)) * env)
    f.P.add('chain_1', r=(pend0_r * 0.64 + ring * 12.0) * env)
    f.P.add('chain_2', r=(pend0_r * 0.74 + kick(t, 0.56, freq=3.6, damp=2.5) * (1.0 - ease(seg(t, 1.26, D))) * 22.0) * env)

    # Twin HUGE concentric fx_clock_ripple shockwaves (scale 0.42 -> 2.15)!
    w1 = bump(t, 0.48, 0.56, 0.92)
    w2 = bump(t, 0.80, 0.90, 1.32)
    if w1 >= w2 and w1 > 0.01:
        p = ease_out(seg(t, 0.48, 0.92))
        sc = 0.42 + 1.73 * p  # HUGE 0.42 -> 2.15!
        f.P.add('fx_clock_ripple_bone', r=-95.0 * p, s=sc - 1.0)
        set_slot_rgba(f, 'fx_clock_ripple', 1.0, 0.96, 0.84, min(1.0, w1 * 1.35))
    elif w2 > 0.01:
        p = ease_out(seg(t, 0.80, 1.32))
        sc = 0.48 + 1.58 * p  # Second tolling wave 0.48 -> 2.06!
        f.P.add('fx_clock_ripple_bone', r=90.0 * p, s=sc - 1.0)
        set_slot_rgba(f, 'fx_clock_ripple', 0.94, 0.90, 1.0, min(0.95, w2 * 1.20))

    return f


# ------------------------------------------------------------------
# 6. HURT (0.50s, loop=False)
#    Heavy-brass top-bow knockback (`suspend_pivot` kicks back -20 deg, ZERO slime squash!),
#    3D hunter lid clatters past edge-on (brief watch_lid_outer peek -> bounces wide open!),
#    gears skip backward 2 teeth, minute_hand_fx & second_hand_fx jolt sharply, bow ring rattles!
# ------------------------------------------------------------------
def hurt(t: float) -> Frame:
    D = ANIMS['hurt'][0]
    f = Frame()
    hide_all_vfx(f)

    env = hold(t, 0.0, 0.04, D - 0.11, D)
    apply_idle0_bones(f, 1.0 - env)

    bx = key(t, (0.00, 0.0), (0.07, 56.0), (0.18, 34.0), (0.34, -8.0), (D, 0.0))
    by = key(t, (0.00, 0.0), (0.07, 14.0), (0.20, -8.0), (0.36, 4.0), (D, 0.0))
    # Heavy top-bow knockback swing (-20 deg around bow ring!), ZERO slime squash!
    susp_r = key(t, (0.00, 0.0), (0.07, -20.0), (0.22, 8.0), (0.38, -3.0), (D, 0.0))
    case_r = key(t, (0.00, 0.0), (0.08, -5.0), (0.24, 3.0), (D, 0.0))
    sx, sy = brass_shock(bump(t, 0.02, 0.07, 0.18) * -0.015)

    f.P.add('body_root', x=bx * env, y=by * env)
    f.P.add('suspend_pivot', r=susp_r * env)
    f.P.add('watch_case', r=case_r * env, sx=sx * env, sy=sy * env)

    # 3D Hunter Lid clatters violently past edge-on (brief watch_lid_outer peek @ 0.19s -> bounces wide open!)
    lid_open_raw = key(
        t,
        (0.00,  1.00),
        (0.07,  1.18),   # thrown open by impact
        (0.19, -0.36),   # clatters past edge-on (brief closed-dome peek!)
        (0.34,  1.14),   # springs wide open again!
        (0.44,  0.97),
        (D,     1.00),
    )
    lo, lt = blend_idle0_lid(lid_open_raw, key(t, (0.00, 0.0), (0.08, 6.0), (0.20, -5.0), (D, 0.0)), env)
    set_hunter_lid(f, lo, lt)

    # Gears skip backward 2 teeth (+45 deg -> -12 deg -> 0 deg)
    gr_r = key(t, (0.00, 0.0), (0.09, 45.0), (0.24, -12.0), (D, 0.0))
    f.P.add('gear_right', r=gr_r)
    f.P.add('gear_left',  r=-gr_r)

    # Crown & bow ring rattle sharply
    f.P.add('crown_root', y=bump(t, 0.02, 0.09, 0.28) * 9.5 * env, r=key(t, (0.00, 0.0), (0.08, 12.0), (0.24, -8.0), (D, 0.0)) * env)
    f.P.add('bow_ring', r=key(t, (0.00, 0.0), (0.09, 22.0), (0.24, -16.0), (0.38, 6.0), (D, 0.0)) * env)

    # Pendulum & chain fly left from knockback inertia then swing back
    f.P.add('pendulum_0', r=key(t, (0.00, 0.0), (0.09, -36.0), (0.26, 20.0), (0.40, -6.0), (D, 0.0)) * env)
    f.P.add('pendulum_1', r=key(t, (0.00, 0.0), (0.13, -15.0), (0.30, 10.0), (D, 0.0)) * env)
    f.P.add('chain_0', r=key(t, (0.00, 0.0), (0.09, -22.0), (0.26, 14.0), (D, 0.0)) * env)
    f.P.add('chain_1', r=key(t, (0.00, 0.0), (0.13, -24.0), (0.30, 14.0), (D, 0.0)) * env)
    f.P.add('chain_2', r=key(t, (0.00, 0.0), (0.17, -26.0), (0.34, 12.0), (D, 0.0)) * env)

    # Additive clock-hand jolt then crisp snap back to 0!
    f.P.add('minute_hand_fx', r=bump(t, 0.02, 0.09, 0.34) * 34.0 * env)
    f.P.add('second_hand_fx', r=bump(t, 0.02, 0.09, 0.36) * -72.0 * env)
    return f


# ------------------------------------------------------------------
# 7. DIE (1.35s, loop=False)
#    "Mainspring Snaps -> Freewheel Run-Down -> Floor Crash -> Hunter Lid Slowly Tips & Clicks Shut!"
#      - 0.00..0.34s: Mainspring snaps! Crown springs loose upward, gears, minute_hand_fx (-380),
#                     second_hand_fx (+540), hour_hand_fx (-28) spin/shudder erratically!
#      - 0.34..0.74s: Heavy brass gravity plummet & sideways crash onto floor (`min_y >= +4px`, NEVER underground!)
#                     with crisp metallic bounce (0.74..0.90s).
#      - 0.86..1.18s: Gears & hands jam dead still -> heavy 3D brass hunter lid tips gracefully over the
#                     fallen dial (`watch_lid` -> edge-on -> `watch_lid_outer` closes flush with tiny metallic
#                     click-bounce at 1.12s!), then 100% motionless dead hold 1.18..1.35s (0.00px settle jitter)!
# ------------------------------------------------------------------
def die(t: float) -> Frame:
    D = ANIMS['die'][0]
    t = min(t, 1.16)  # Exact motionless dead-still freeze from 1.16s..1.35s (0.000px settle jitter across 1.20..1.35s!)
    f = Frame()
    hide_all_vfx(f)

    start_w = 1.0 - ease(seg(t, 0.00, 0.07))
    apply_idle0_bones(f, start_w)
    act = 1.0 - start_w

    # Mainspring snap seizure shudder strictly over 0.04..0.34s (zero after 0.36s!)
    sz = bump(t, 0.04, 0.18, 0.35)
    sh_x = sz * 11.0 * math.sin(TAU * 19.0 * t)
    sh_y = sz * 8.0 * math.cos(TAU * 22.0 * t)

    # Heavy brass plummet -> floor crash @ 0.72s -> crisp metallic bounce @ 0.82s -> DEAD STILL from 1.16..1.35s!
    bx = key(
        t,
        (0.00,   0.0),
        (0.24,  16.0),
        (0.46, -12.0),
        (0.72, -38.0),  # floor crash!
        (0.84, -44.0),  # metallic bounce roll
        (0.96, -46.0),
        (1.06, -46.0),
        (1.20, -46.0),
        (D,    -46.0),
    ) + sh_x

    by = key(
        t,
        (0.00,    0.0),
        (0.18,   22.0),  # mainspring snap jolt upward!
        (0.32,    6.0),
        (0.56, -104.0),  # heavy gravity plummet!
        (0.72, -177.0),  # HEAVY FLOOR CRASH!
        (0.81, -156.0),  # crisp metallic bounce!
        (0.91, -175.0),  # second thud!
        (0.98, -174.0),  # DEAD STILL FLOOR REST (`gear_left` sits cleanly at min_y ~ +8.9px >= +4px!)
        (1.06, -174.0),
        (1.20, -174.0),
        (D,    -174.0),
    ) + sh_y

    # Tilt primarily on `watch_case` (around dial center) + modest `suspend_pivot` drop so floor height is exact!
    susp_r = key(
        t,
        (0.00,   0.0),
        (0.22,  -8.0),
        (0.72,   6.0),
        (0.96,   6.0),
        (1.06,   6.0),
        (1.20,   6.0),
        (D,      6.0),
    )
    case_r = key(
        t,
        (0.00,   0.0),
        (0.24, -14.0),
        (0.50,  28.0),
        (0.72,  60.0),   # tumbles sideways onto its left bezel & gear!
        (0.82,  54.0),   # metallic bounce
        (0.92,  59.0),
        (0.98,  58.0),
        (1.06,  58.0),
        (1.20,  58.0),
        (D,     58.0),
    ) + sz * 5.5 * math.sin(TAU * 16.0 * t)

    sx, sy = brass_shock(bump(t, 0.69, 0.73, 0.83) * 0.018)
    f.P.add('body_root', x=bx * act, y=by * act)
    f.P.add('suspend_pivot', r=susp_r * act)
    f.P.add('watch_case', r=case_r * act, sx=sx * act, sy=sy * act)

    # Signature Finale: Flaps during snap -> settles ajar on crash -> SLOWLY TIPS & CLICKS SHUT (0.86..1.16s)!
    # 100% motionless dead hold 1.18..1.35s (`watch_lid_outer` flush closed at -1.00, 0.00px settle jitter!)
    lid_open_raw = key(
        t,
        (0.00,  1.00),
        (0.16,  1.22),   # mainspring snap throws lid wide!
        (0.32,  0.65),   # shudders
        (0.68,  0.74),   # ajar during fall
        (0.74,  0.48),   # floor crash jolts lid inward
        (0.84,  0.62),   # brief poignant pause ajar...
        (0.98,  0.00),   # tips smoothly past edge-on!
        (1.08, -1.00),   # CLICKS SHUT flush over the dead dial!
        (1.12, -0.90),   # one tiny metallic brass bounce!
        (1.16, -1.00),   # DEAD SHUT!
        (1.20, -1.00),
        (D,    -1.00),
    )
    lo, lt = blend_idle0_lid(lid_open_raw, sz * 4.0 * math.sin(TAU * 18.0 * t), act)
    set_hunter_lid(f, lo, lt)

    # Mainspring freewheel run-down -> jams dead still by 0.96s!
    gr_r = key(
        t,
        (0.00,    0.0),
        (0.16,  -85.0),
        (0.32, -165.0),
        (0.56, -125.0),
        (0.74, -182.0),
        (0.88, -176.0),
        (0.94, -178.0),
        (1.06, -178.0),
        (1.20, -178.0),
        (D,    -178.0),
    )
    f.P.add('gear_right', r=gr_r)
    f.P.add('gear_left',  r=-gr_r * 0.92)

    # Broken mainspring hand freewheel (strictly on *_fx children!) -> stops dead by 0.94s!
    f.P.add('hour_hand_fx', r=key(t, (0.00, 0.0), (0.28, -22.0), (0.68, -30.0), (0.90, -28.0), (1.06, -28.0), (1.20, -28.0), (D, -28.0)) * act)
    f.P.add('minute_hand_fx', r=key(t, (0.00, 0.0), (0.24, -195.0), (0.46, -345.0), (0.72, -388.0), (0.90, -380.0), (1.06, -380.0), (1.20, -380.0), (D, -380.0)) * act)
    f.P.add('second_hand_fx', r=key(t, (0.00, 0.0), (0.20, 260.0), (0.44, 490.0), (0.72, 552.0), (0.90, 540.0), (1.06, 540.0), (1.20, 540.0), (D, 540.0)) * act)

    # Crown springs violently loose upward when mainspring snaps, then rests askew
    cr_y = key(t, (0.00, 0.0), (0.18, 18.0), (0.44, 12.0), (0.72, 2.0), (0.96, 6.0), (1.06, 6.0), (1.20, 6.0), (D, 6.0))
    f.P.add('crown_root', x=cr_y * 0.31 * act, y=cr_y * 0.95 * act,
            r=key(t, (0.00, 0.0), (0.22, 12.0), (0.72, -14.0), (0.96, -10.0), (1.06, -10.0), (1.20, -10.0), (D, -10.0)) * act)
    f.P.add('bow_ring', r=key(t, (0.00, 0.0), (0.24, 22.0), (0.74, -20.0), (0.96, -15.0), (1.06, -15.0), (1.20, -15.0), (D, -15.0)) * act)

    # Pendulum & chain sag naturally onto the floor (resting cleanly >= +4px above y=0!)
    f.P.add('pendulum_0', r=key(t, (0.00, 0.0), (0.26, -30.0), (0.58, -16.0), (0.74, -28.0), (0.96, -24.0), (1.06, -24.0), (1.20, -24.0), (D, -24.0)) * act)
    f.P.add('pendulum_1', r=key(t, (0.00, 0.0), (0.30, -14.0), (0.76, -12.0), (0.96, -10.0), (1.06, -10.0), (1.20, -10.0), (D, -10.0)) * act)

    f.P.add('chain_0', r=key(t, (0.00, 0.0), (0.30, -18.0), (0.72, -48.0), (0.96, -54.0), (1.06, -54.0), (1.20, -54.0), (D, -54.0)) * act)
    f.P.add('chain_1', r=key(t, (0.00, 0.0), (0.34, -15.0), (0.76, -26.0), (0.96, -28.0), (1.06, -28.0), (1.20, -28.0), (D, -28.0)) * act)
    f.P.add('chain_2', r=key(t, (0.00, 0.0), (0.38, -12.0), (0.80, -15.0), (0.96, -16.0), (1.06, -16.0), (1.20, -16.0), (D, -16.0)) * act)

    # Subtle weathered dim-down tint on death (stays solid opaque, settles completely by 1.12s!)
    dim = ease(seg(t, 0.66, 1.12))
    f.tint = (1.0 - 0.16 * dim, 1.0 - 0.18 * dim, 1.0 - 0.14 * dim, 1.0)
    return f


# ------------------------------------------------------------------
# 8. SUMMON (0.85s, loop=False, COLD_START)
#    "Closed Hunter Case -> Crown Click -> Spring Lid Pop Open!"
#      - 0.00..0.28s: Appears floating cleanly in CLOSED BRASS HUNTER-CASE POSE (`watch_lid_outer` flush!),
#                     alpha fades smoothly 0 -> 1 over 0.00..0.16s with subtle arrival ripple.
#      - 0.24..0.34s: Top winding crown presses sharply DOWN (`CLICK!`)!
#      - 0.34..0.64s: Spring-loaded 3D hunter lid POPS WIDE OPEN (`-1.00 -> 0.00 -> +1.22 -> +0.96 -> +1.00`!)
#                     revealing the pristine 00:00 dial as gears engage & pendulum swings into exact idle_loop(0.0)!
# ------------------------------------------------------------------
def summon(t: float) -> Frame:
    D = ANIMS['summon'][0]
    f = Frame()
    hide_all_vfx(f)

    end_w = ease(seg(t, D - 0.15, D))
    apply_idle0_bones(f, end_w)
    act = 1.0 - end_w

    # Dignified solid brass arrival (NOT tiny squishy blob pop!)
    sc = key(t, (0.00, 0.88), (0.24, 1.00), (D, 1.00))
    by = key(t, (0.00, 38.0), (0.24, 6.0), (0.32, -6.0), (0.48, 10.0), (0.66, -2.0), (D, 0.0))
    susp_r = key(t, (0.00, -10.0), (0.28, -3.0), (0.44, 6.0), (0.64, -2.0), (D, 0.0))
    f.P.add('body_root', y=by * act, s=(sc - 1.0) * act)
    f.P.add('suspend_pivot', r=susp_r * act)

    # Top winding crown presses sharply DOWN at 0.24..0.34s (CLICK!) -> pops up releasing the hunter lid!
    cr_y = key(t, (0.00, 0.0), (0.20, 0.0), (0.31, -14.5), (0.39, 9.0), (0.56, -2.0), (D, 0.0))
    f.P.add('crown_root', x=cr_y * 0.31 * act, y=cr_y * 0.95 * act, r=key(t, (0.00, -6.0), (0.31, -8.0), (0.42, 6.0), (D, 0.0)) * act)
    f.P.add('bow_ring', r=key(t, (0.00, -10.0), (0.31, -12.0), (0.44, 12.0), (0.64, -4.0), (D, 0.0)) * act)

    # Signature 3D Hunter Lid: CLOSED BRASS CASE (0.00..0.33s) -> SPRING POP WIDE OPEN (0.34..0.66s)!
    lid_open_raw = key(
        t,
        (0.00, -1.00),   # CLOSED BRASS HUNTER CASE!
        (0.32, -1.00),   # holds flush closed right until crown CLICK!
        (0.41,  0.00),   # zips past edge-on!
        (0.51,  1.22),   # SPRING-LOADED POP WIDE OPEN OVERSHOOT!
        (0.63,  0.96),   # authentic brass hinge spring bounce!
        (0.73,  1.02),
        (D,     1.00),
    )
    lo, lt = blend_idle0_lid(lid_open_raw, key(t, (0.00, 0.0), (0.50, 4.5), (0.64, -2.0), (D, 0.0)), act)
    set_hunter_lid(f, lo, lt)

    # Gears click alive right as lid springs open, settling cleanly at 0 deg!
    gr_r = key(t, (0.00, 90.0), (0.32, 90.0), (0.52, -8.0), (0.68, 3.0), (D, 0.0))
    f.P.add('gear_right', r=gr_r)
    f.P.add('gear_left',  r=-gr_r)

    # Escapement wake-up tick shudder on second_hand_fx once lid pops open
    f.P.add('second_hand_fx', r=key(t, (0.00, 0.0), (0.38, 0.0), (0.50, -14.0), (0.62, 4.0), (D, 0.0)) * act)

    # Pendulum & fob chain swing gracefully into idle cadence
    f.P.add('pendulum_0', r=key(t, (0.00, 18.0), (0.34, 14.0), (0.54, -18.0), (0.72, 6.0), (D, 0.0)) * act)
    f.P.add('pendulum_1', r=key(t, (0.00, 7.0), (0.40, 6.0), (0.58, -8.0), (D, 0.0)) * act)
    f.P.add('chain_0', r=key(t, (0.00, 14.0), (0.36, 10.0), (0.56, -12.0), (D, 0.0)) * act)
    f.P.add('chain_1', r=key(t, (0.00, 12.0), (0.40, 8.0), (0.60, -10.0), (D, 0.0)) * act)
    f.P.add('chain_2', r=key(t, (0.00, 10.0), (0.44, 6.0), (0.64, -8.0), (D, 0.0)) * act)

    # Global alpha fades smoothly 0 -> 1 over 0.00..0.16s
    f.tint = (1.0, 1.0, 1.0, ease(seg(t, 0.00, 0.16)))

    # Crisp temporal wake-up ripple bursting right as the crown clicks & hunter lid springs open (0.34..0.68s)
    # so the closed hunter-case pose (0.16..0.33s) & crown CLICK read 100% unobstructed!
    ra = bump(t, 0.34, 0.48, 0.72)
    if ra > 0.01:
        rp = ease_out(seg(t, 0.34, 0.72))
        f.P.add('fx_clock_ripple_bone', r=-70.0 * rp, s=(0.55 + 1.15 * rp) - 1.0)
        set_slot_rgba(f, 'fx_clock_ripple', 1.0, 0.95, 0.85, min(1.0, ra * 1.15))

    return f


# ------------------------------------------------------------------
# 9. REVIVE (0.85s, loop=False, COLD_START)
#    Rises from fallen closed-lid floor pose as temporal ripple contracts inward (1.85 -> 0.45),
#    gears & hands rewind backward, crown clicks and 3D hunter lid pops proudly open into idle_loop(0.0)!
# ------------------------------------------------------------------
def revive(t: float) -> Frame:
    D = ANIMS['revive'][0]
    f = Frame()
    hide_all_vfx(f)

    end_w = ease(seg(t, D - 0.15, D))
    apply_idle0_bones(f, end_w)
    act = 1.0 - end_w

    # Starts matching die's fallen closed-lid floor pose!
    bx = key(t, (0.00, -46.0), (0.42, 8.0), (D, 0.0))
    by = key(t, (0.00, -174.0), (0.44, 24.0), (0.62, -5.0), (D, 0.0))
    susp_r = key(t, (0.00, 6.0), (0.44, -8.0), (0.64, 3.0), (D, 0.0))
    case_r = key(t, (0.00, 58.0), (0.42, -6.0), (0.62, 2.0), (D, 0.0))
    f.P.add('body_root', x=bx * act, y=by * act)
    f.P.add('suspend_pivot', r=susp_r * act)
    f.P.add('watch_case', r=case_r * act)

    # Crown clicks at 0.42s -> 3D hunter lid POPS PROUDLY OPEN from fallen closed dome!
    cr_y = key(t, (0.00, 6.0), (0.34, 2.0), (0.42, -12.5), (0.52, 11.0), (0.68, -2.0), (D, 0.0))
    f.P.add('crown_root', x=cr_y * 0.31 * act, y=cr_y * 0.95 * act, r=key(t, (0.00, -10.0), (0.46, 8.0), (D, 0.0)) * act)
    f.P.add('bow_ring', r=key(t, (0.00, -15.0), (0.48, 14.0), (D, 0.0)) * act)

    lid_open_raw = key(
        t,
        (0.00, -1.00),   # starts CLOSED matching die's final rest!
        (0.40, -1.00),   # stays closed while levitating upright
        (0.50,  0.00),   # swings past edge-on after crown click!
        (0.60,  1.22),   # POPS PROUDLY OPEN!
        (0.71,  0.96),
        (D,     1.00),
    )
    lo, lt = blend_idle0_lid(lid_open_raw, key(t, (0.00, 0.0), (0.58, 4.0), (D, 0.0)), act)
    set_hunter_lid(f, lo, lt)

    # Gears & additive hands rewind cleanly back to 0!
    gr_r = key(t, (0.00, -360.0), (0.52, 16.0), (D, 0.0))
    f.P.add('gear_right', r=gr_r)
    f.P.add('gear_left',  r=-gr_r)
    f.P.add('minute_hand_fx', r=key(t, (0.00, -360.0), (0.54, 12.0), (D, 0.0)))
    f.P.add('second_hand_fx', r=key(t, (0.00, 360.0), (0.54, -18.0), (D, 0.0)))

    f.P.add('pendulum_0', r=key(t, (0.00, -18.0), (0.46, 22.0), (0.64, -10.0), (D, 0.0)) * act)
    f.P.add('pendulum_1', r=key(t, (0.00, -8.0), (0.50, 9.0), (0.68, -4.0), (D, 0.0)) * act)
    f.P.add('chain_0', r=key(t, (0.00, -48.0), (0.46, 14.0), (0.66, -8.0), (D, 0.0)) * act)
    f.P.add('chain_1', r=key(t, (0.00, -25.0), (0.50, 10.0), (0.70, -6.0), (D, 0.0)) * act)
    f.P.add('chain_2', r=key(t, (0.00, -14.0), (0.54, 8.0), (0.72, -5.0), (D, 0.0)) * act)

    # Temporal rewind ripple contracts INWARD (1.85 -> 0.45) over 0.00..0.54s!
    ra = bump(t, 0.00, 0.20, 0.54)
    if ra > 0.01:
        rp = ease(seg(t, 0.00, 0.54))
        sc = 1.85 - 1.40 * rp
        f.P.add('fx_clock_ripple_bone', r=90.0 * (1.0 - rp), s=sc - 1.0)
        set_slot_rgba(f, 'fx_clock_ripple', 1.0, 0.94, 0.80, min(1.0, ra * 1.25))

    return f


FUNCS = {
    'idle_loop':      idle_loop,
    'reverberate':    reverberate,
    'ripple':         ripple,
    'pendulum_slam':  pendulum_slam,
    'midnight_chime': midnight_chime,
    'hurt':           hurt,
    'die':            die,
    'summon':         summon,
    'revive':         revive,
}
