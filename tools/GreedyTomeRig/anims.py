"""V2 Expressive 2.5D Living Grimoire Choreography for ThingsGreedyTome (贪婪巨著).

Coordinate sign reminder (Spine Y-up, book spine hinge on RIGHT side):
  - `upper_jaw` rotation < 0 (CW)  -> OPENS the upper cover UPWARD!
  - `upper_jaw` rotation > 0 (CCW) -> SLAMS the upper cover DOWNWARD (closes jaws)!
  - `lower_jaw` rotation > 0 (CCW) -> OPENS the lower cover DOWNWARD!
  - `lower_jaw` rotation < 0 (CW)  -> SNAPS the lower cover UPWARD (closes jaws)!

Exact C# & Probe Contract (`ThingsGreedyTome.cs` + `NGreedyTomeVisuals.cs` + `GreedyTomeActionRegression.cs`):
  1. `idle_loop`   (5.20s, loop=True)  — 2 personality beats: impatient 3-page riffle + appraising greedy half-chomp!
  2. `hungry_loop` (1.80s, loop=True)  — 12/13 warning: hunched panting, bristling pages, lashing crimson tongue, gnashing fangs!
  3. `devour_snap` (1.30s, event `devour_snap` @ 0.36s) — Tongue lasso -> bear-trap clamp -> lateral shear chew -> peristaltic spine gulp -> smug burp!
  4. `attack`      (1.30s, event `hit` @ 0.52s) — 扉页啃噬: 2.5D spine-coil wind-up -> arcing pounce bite -> bulldog thrash rip!
  5. `slam`        (1.45s, event `hit` @ 0.56s) — 书脊重压: chain-locked slam shut -> apex spine show -> meteor floor smash -> iron-cover shield guard!
  6. `flurry`      (1.65s, events `hit_1` @ 0.42s, `hit_2` @ 0.78s, `hit_3` @ 1.14s) — 页刃连斩×3: page-peel bellows launching 3 distinct 3D-bending razor arcs!
  7. `cast`        (1.50s, event `release` @ 0.68s) — 贪婪编目: lectern levitation, furious Avaricious Index speed-flipping & 3D orbital page decree!
  8. `hurt`        (0.55s) — Startled cover-slap recoil, spilled inner pages biting back, rattling brass chain!
  9. `die`         (1.35s) — Convulsive death-gasp, leaf-flutter scattering pages, floor crash bounce, pathetic final lid-clack!
 10. `power_up`    (1.20s) — Covetous page-inhale, swelling iron spine, triumphant double-chomp flare!
 11. `summon`      (1.20s) — Deceptive sealed-tome ambush drop -> sudden mimic jump-scare burst open!
 12. `revive`      (1.00s) — Lid twitch, dust shake, creaking reanimation snarl!

Every clip guarantees 0 triangle inversions and exact 0.00px boundary continuity to `idle_loop(0)`.
"""
from __future__ import annotations

import math
from rigutil import (
    Frame, TAU, clamp, lerp, seg, ease, smootherstep,
    ease_out, ease_in, bump, hold, kick, key,
)

ANIMS = {
    'idle_loop':   (5.20, True),
    'hungry_loop': (1.80, True),
    'devour_snap': (1.30, False),
    'attack':      (1.30, False),
    'slam':        (1.45, False),
    'flurry':      (1.65, False),
    'cast':        (1.50, False),
    'hurt':        (0.55, False),
    'die':         (1.35, False),
    'power_up':    (1.20, False),
    'summon':      (1.20, False),
    'revive':      (1.00, False),
}

EVENTS = {
    'devour_snap': [('devour_snap', 0.36)],
    'attack':      [('hit', 0.52)],
    'slam':        [('hit', 0.56)],
    'flurry':      [('hit_1', 0.42), ('hit_2', 0.78), ('hit_3', 1.14)],
    'cast':        [('release', 0.68)],
}

COLD_START = ('summon', 'revive')


def set_slot_rgba(f: Frame, slot: str, r: float = 1.0, g: float = 1.0, b: float = 1.0, a: float = 1.0) -> None:
    d = f.extra.setdefault('slot_rgba', {})
    d[slot] = (r, g, b, clamp(a))


def hide_blades(f: Frame) -> None:
    for s in ('page_blade_1', 'page_blade_2', 'page_blade_3'):
        set_slot_rgba(f, s, 1.0, 1.0, 1.0, 0.0)


def hide_inner_pages(f: Frame) -> None:
    for s in ('inner_page_1', 'inner_page_2', 'inner_page_3'):
        set_slot_rgba(f, s, 1.0, 1.0, 1.0, 0.0)


def hide_tongue(f: Frame) -> None:
    set_slot_rgba(f, 'maw_tongue', 1.0, 1.0, 1.0, 0.0)


# =============================================================================
# 1. 2.5D Mechanical Book-Hinge, Peristaltic Gullet & Asymmetric Fang Solver
# =============================================================================
def apply_jaw_25d(
    f: Frame,
    open_amt: float,
    side_grind: float = 0.0,
    teeth_chatter: float = 0.0,
    gullet_pulse: float = 0.0,
    swallow_phase: float = -1.0,
    spine_arch: float = 0.0,
) -> None:
    """Unified 7-DOF book-hinge & peristaltic gullet solver:
      open_amt =  0.0 -> Exact approved hero rest pose
      open_amt = +1.0 -> Wide gaping maw with 2.5D foreshortened top cover
      open_amt = -1.0 -> Tightly clamped bear-trap seal (0 protruding throat!)
      side_grind      -> Lateral shearing grind between upper & lower covers during chewing!
      swallow_phase   -> 0..1 peristaltic bolus wave traveling front gullet -> mid -> spine!
    """
    if open_amt >= 0.0:
        u = open_amt
        # Opening wide: 2.5D cover foreshortening via shear + subtle vertical compression
        up_r = -23.5 * u
        up_x = -6.0 * u
        up_y = +15.0 * u
        up_sy = -0.048 * u
        up_shx = -7.0 * u
        up_shy = +4.2 * u

        lo_r = +9.6 * u
        lo_x = +3.0 * u
        lo_y = -11.0 * u
        lo_shx = +3.8 * u
        lo_shy = -2.4 * u

        # 3-bone peristaltic gullet expands organically
        th_d_sy = 1.0 + 0.24 * u + 0.06 * gullet_pulse
        th_m_sy = 1.0 + 0.34 * u + 0.09 * gullet_pulse
        th_f_sy = 1.0 + 0.22 * u - 0.04 * gullet_pulse
        th_d_r = -5.5 * u
        th_m_r = -2.0 * u + 2.5 * gullet_pulse
        th_f_r = +1.5 * u - 2.0 * gullet_pulse
        th_d_x = +12.0 * u
        th_d_y = +8.0 * u
        th_d_sx = 1.0 + 0.03 * u

        sp_top_r = -4.5 * u - 3.0 * spine_arch
        sp_top_y = +9.0 * u
        sp_mid_shx = -3.2 * u - 4.0 * spine_arch
        sp_bot_r = +3.2 * u + 2.5 * spine_arch
        sp_bot_y = -6.5 * u
    else:
        c = -open_amt  # 0..1.12
        # Clamping shut: covers snap tight + optional lateral millstone shear-grind!
        up_r = +15.8 * c
        up_x = +12.0 * c - 7.0 * side_grind * c
        up_y = -32.5 * c + 2.5 * abs(side_grind) * c
        up_sy = +0.025 * c
        up_shx = +2.8 * c + 5.2 * side_grind * c
        up_shy = -2.2 * c

        lo_r = -8.2 * c
        lo_x = -4.0 * c + 5.0 * side_grind * c
        lo_y = +24.5 * c
        lo_shx = -1.8 * c - 3.8 * side_grind * c
        lo_shy = +1.4 * c

        # Gullet compresses smoothly inside closed seam (zero protrusion!)
        th_d_sy = max(0.32, 1.0 - 0.64 * c)
        th_m_sy = max(0.72, 1.0 - 0.24 * c)
        th_f_sy = max(0.75, 1.0 - 0.20 * c)
        th_d_sx = max(0.70, 1.0 - 0.26 * c)
        th_d_r = +4.2 * c
        th_m_r = 0.0
        th_f_r = 0.0
        th_d_x = -26.0 * c
        th_d_y = -18.0 * c

        sp_top_r = +3.8 * c - 3.0 * spine_arch
        sp_top_y = -16.5 * c
        sp_mid_shx = +3.2 * c - 4.5 * spine_arch
        sp_bot_r = -2.6 * c + 2.5 * spine_arch
        sp_bot_y = +12.5 * c

    f.P.add('upper_jaw', r=up_r, x=up_x, y=up_y, sy=up_sy, shx=up_shx, shy=up_shy)
    f.P.add('lower_jaw', r=lo_r, x=lo_x, y=lo_y, shx=lo_shx, shy=lo_shy)

    # Peristaltic swallowing bolus wave traveling front -> mid -> leather spine!
    sw_f = sw_m = sw_t = sw_b = 0.0
    if 0.0 <= swallow_phase <= 1.0:
        sw_f = bump(swallow_phase, 0.00, 0.22, 0.48)
        sw_m = bump(swallow_phase, 0.18, 0.46, 0.74)
        sw_t = bump(swallow_phase, 0.36, 0.64, 0.90)
        sw_b = bump(swallow_phase, 0.52, 0.78, 1.00)

    f.P.add('throat_deep',  r=th_d_r, x=th_d_x, y=th_d_y, sx=(th_d_sx - 1.0) + 0.05 * sw_m, sy=(th_d_sy - 1.0) + 0.08 * sw_m)
    f.P.add('throat_mid',   r=th_m_r, sx=0.06 * sw_m, sy=(th_m_sy - 1.0) + 0.07 * sw_f)
    f.P.add('throat_front', r=th_f_r, sx=0.04 * sw_f, sy=(th_f_sy - 1.0) + 0.05 * sw_f)

    f.P.add('spine_top', r=sp_top_r + 3.5 * sw_t, y=sp_top_y + 6.0 * sw_t, sx=0.08 * sw_t, sy=0.06 * sw_t)
    f.P.add('spine_mid', r=2.0 * sw_m, x=10.0 * sw_m, sx=0.11 * sw_m + 0.05 * sw_t, sy=0.08 * sw_m, shx=sp_mid_shx + 4.0 * sw_m)
    f.P.add('spine_bot', r=sp_bot_r - 3.5 * sw_b, y=sp_bot_y - 5.0 * sw_b, sx=0.09 * sw_b, sy=0.06 * sw_b)

    # Tuck leftmost lower fang cleanly inside sealed brass corner when clamped shut (zero stray corner poke!)
    clamp_tuck = max(0.0, -open_amt)
    if clamp_tuck > 1e-4 or abs(teeth_chatter) > 1e-4 or abs(side_grind) > 1e-4:
        f.P.add('upper_teeth_front', r=teeth_chatter * 2.2, x=-2.0 * side_grind, y=-teeth_chatter * 2.8)
        f.P.add('upper_teeth_side',  r=-teeth_chatter * 1.1, y=-teeth_chatter * 1.4)
        f.P.add('lower_teeth_front',
                r=-teeth_chatter * 2.0 - 2.2 * clamp_tuck,
                x=+2.0 * side_grind + 22.0 * clamp_tuck,
                y=+teeth_chatter * 2.4 - 7.0 * clamp_tuck)
        f.P.add('lower_teeth_side',  r=+teeth_chatter * 1.0, y=+teeth_chatter * 1.2)


# =============================================================================
# 2. Living 4-Bone S-Whip Oxblood Mimic Tongue Solver
# =============================================================================
def apply_tongue(
    f: Frame,
    extend: float = 0.0,
    alpha: float = 0.0,
    curl: float = 0.0,
    wave_phase: float = 0.0,
    wave_amp: float = 0.0,
    droop: float = 0.0,
) -> None:
    """Drives the 4-bone S-whip crimson mimic tongue emerging over lower_teeth beneath upper_teeth."""
    a = clamp(alpha)
    if a <= 1e-4:
        hide_tongue(f)
        return
    ext = clamp(extend, 0.0, 1.30)
    # CRITICAL: Keep tongue_0 firmly ANCHORED deep inside the right dark gullet (x752 -> NEVER floating detached!).
    # Achieve dramatic forward-left lash via smooth cumulative X-extension across tongue_0 & tongue_1!
    sx0 = lerp(0.45, 1.22, min(ext, 1.0)) + 0.16 * max(0.0, ext - 1.0)
    sx1 = lerp(0.88, 1.14, min(ext, 1.0)) + 0.10 * max(0.0, ext - 1.0)
    sy0 = lerp(0.76, 1.02, min(ext, 1.0))
    f.P.add(
        'tongue_0',
        x=+12.0 * (1.0 - min(ext, 1.0)) - 14.0 * ext,
        y=-4.0 * ext - 14.0 * droop + 10.0 * curl,
        r=+6.0 * droop - 6.0 * curl + wave_amp * 4.5 * math.sin(wave_phase),
        sx=sx0 - 1.0,
        sy=sy0 - 1.0,
        shy=5.5 * curl - 5.5 * droop,
    )
    f.P.add(
        'tongue_1',
        r=-10.0 * curl + 10.0 * droop + wave_amp * 9.0 * math.sin(wave_phase - 0.90),
        sx=sx1 - 1.0,
    )
    f.P.add(
        'tongue_2',
        r=-14.0 * curl + 13.0 * droop + wave_amp * 12.5 * math.sin(wave_phase - 1.85),
    )
    f.P.add(
        'tongue_3',
        r=-16.0 * curl + 11.0 * droop + wave_amp * 14.5 * math.sin(wave_phase - 2.75),
    )
    set_slot_rgba(f, 'maw_tongue', 1.0, 1.0, 1.0, a)


# =============================================================================
# 3. Living 3-Bone Inner Turning Parchment Pages Solver
# =============================================================================
def apply_inner_page(
    f: Frame,
    idx: int,
    turn_u: float,
    alpha: float,
    flutter: float = 0.0,
    pull_out: float = 0.0,
) -> None:
    """Drives one 3-bone hinged inner page (`inner_page_1/2/3`) flipping smoothly across the open book!
      turn_u = 0.0 -> tucked near lower page stack
      turn_u = 0.5 -> sweeping upright across the gaping chasm with dramatic 2.5D curl!
      turn_u = 1.0 -> slapped cleanly up against the upper page stack!
    """
    sname = f'inner_page_{idx}'
    a = clamp(alpha)
    if a <= 1e-4:
        set_slot_rgba(f, sname, 1.0, 1.0, 1.0, 0.0)
        return

    u = clamp(turn_u)
    su = smootherstep(u)
    mid_arc = math.sin(su * math.pi)  # 0 at ends, 1 at mid-flip!
    vel_lag = math.sin(su * math.pi)  # outer leaf edge trails behind spine hinge!

    # Sweep from lower stack (+16 deg CCW down) -> upper stack (-24 deg CW up)
    base_r = lerp(+16.0, -24.0, su) + 4.5 * flutter
    # True 2.5D foreshortening + perspective shear as page curls upright mid-turn (sx >= 0.48 -> 0 inversions!)
    base_sx = lerp(0.82, 0.56, mid_arc) + 0.14 * pull_out
    base_sy = lerp(0.58, 1.02, mid_arc)
    base_shy = lerp(-12.0, +13.0, su)

    b0, b1, b2 = f'ipage_{idx}_0', f'ipage_{idx}_1', f'ipage_{idx}_2'
    f.P.add(
        b0,
        x=-34.0 * mid_arc - 58.0 * pull_out,
        y=lerp(-42.0, +48.0, su) + 12.0 * mid_arc,
        r=base_r,
        sx=base_sx - 1.0,
        sy=base_sy - 1.0,
        shy=base_shy,
    )
    # Outer segments curl smoothly behind motion (bounded <= +-14 deg -> 0 inversions!)
    f.P.add(b1, r=+11.0 * vel_lag - 7.5 * flutter + 6.0 * pull_out)
    f.P.add(b2, r=+13.0 * vel_lag + 9.0 * flutter + 8.0 * pull_out)
    set_slot_rgba(f, sname, 1.0, 1.0, 1.0, a)


# =============================================================================
# 4. Flexible 3-Bone Flying Razor Page-Blades (with 2.5D 3D Paper Flutter!)
# =============================================================================
def apply_blade_3d(
    f: Frame,
    idx: int,
    alpha: float,
    x: float,
    y: float,
    rot: float,
    sc: float = 1.0,
    flip_turns: float = 0.0,
    bow: float = 0.0,
    s_bend: float = 0.0,
    tint_rgb: tuple[float, float, float] = (1.0, 1.0, 1.0),
) -> None:
    """Drives a 3-bone flexible parchment blade with 2.5D 3D tumble foreshortening & paper flex."""
    sname = f'page_blade_{idx}'
    a = clamp(alpha)
    if a <= 1e-4:
        set_slot_rgba(f, sname, 1.0, 1.0, 1.0, 0.0)
        return

    b = f'blade_{idx}'
    ang = flip_turns * math.pi
    c = math.cos(ang)
    s = math.sin(ang)
    # Strictly positive sx >= 0.22 -> crisp 3D edge-turn illusion with ZERO triangle inversions!
    sx_eff = sc * max(0.22, abs(c))
    sy_eff = sc * (1.0 + 0.06 * abs(s))
    shy_eff = clamp(15.0 * s, -15.5, 15.5)

    f.P.add(b, x=x, y=y, r=rot, sx=sx_eff - 1.0, sy=sy_eff - 1.0, shy=shy_eff)
    hi_r = clamp(0.65 * bow + 0.60 * s_bend, -14.0, 14.0)
    lo_r = clamp(-0.60 * bow + 0.55 * s_bend, -14.0, 14.0)
    if abs(hi_r) > 1e-3:
        f.P.add(f'{b}_hi', r=hi_r, shx=clamp(0.30 * bow, -6.0, 6.0))
    if abs(lo_r) > 1e-3:
        f.P.add(f'{b}_lo', r=lo_r, shx=clamp(-0.28 * bow, -6.0, 6.0))
    set_slot_rgba(f, sname, tint_rgb[0], tint_rgb[1], tint_rgb[2], a)


# =============================================================================
# 5. Secondary Pendulum Brass Clasp Chain & Predator-Tail Crimson Ribbons
# =============================================================================
def apply_appendages(
    f: Frame,
    t: float,
    period: float = 5.20,
    rib_amp: float = 1.0,
    chain_amp: float = 1.0,
    rib_bias_l: float = 0.0,
    rib_bias_r: float = 0.0,
    chain_bias: float = 0.0,
    rib_whip: float = 0.0,
    chain_whip: float = 0.0,
    clasp_jolt: float = 0.0,
    flatten: float = 0.0,
    flick_l: float = 0.0,
    flick_r: float = 0.0,
) -> None:
    """Phase-lagged silk bookmark waves + independent predator-tail flicks + heavy brass pendulum chain."""
    w = TAU * t / max(period, 1e-6)

    # Left crimson bookmark (3 bones with silky phase lag + irritable predator-tail flick!)
    for i in range(3):
        lag = i * 0.85
        gain = 1.0 + 0.42 * i
        flick = flick_l * (8.0 if i == 0 else (-11.0 if i == 1 else +16.0))
        ang = (
            rib_amp * (3.8 * gain) * math.sin(w - lag)
            + rib_amp * (1.4 * gain) * math.sin(2.0 * w - lag * 1.2 + 0.4)
            + rib_bias_l * (0.72 + 0.36 * i)
            + rib_whip * (0.95 + 0.55 * i)
            + flick
            + flatten * (24.0 if i == 0 else (18.0 if i == 1 else 12.0))
        )
        f.P.add(f'ribbon_l_{i}', r=clamp(ang, -48.0, 48.0))

    # Right crimson bookmark (counter-phased independent flick!)
    for i in range(3):
        lag = i * 0.88
        gain = 1.0 + 0.42 * i
        flick = flick_r * (7.5 if i == 0 else (-10.5 if i == 1 else +15.5))
        ang = (
            rib_amp * (4.0 * gain) * math.sin(w + 1.55 - lag)
            + rib_amp * (1.5 * gain) * math.sin(2.0 * w + 0.9 - lag * 1.2)
            + rib_bias_r * (0.72 + 0.36 * i)
            + rib_whip * (0.90 + 0.52 * i)
            + flick
            + flatten * (21.0 if i == 0 else (16.0 if i == 1 else 10.0))
        )
        f.P.add(f'ribbon_r_{i}', r=clamp(ang, -48.0, 48.0))

    # Heavy tarnished brass clasp plate + 3-link broken chain (whips visibly over lid on slams!)
    if abs(clasp_jolt) > 1e-4:
        f.P.add('clasp_base', r=clamp(clasp_jolt * 10.0, -22.0, 22.0))
    for i, bname in enumerate(('chain_0', 'chain_1', 'chain_2')):
        lag = i * 0.72
        gain = 1.0 + 0.46 * i
        ang = (
            chain_amp * (3.4 * gain) * math.sin(w + 0.50 - lag)
            + chain_amp * (1.2 * gain) * math.sin(2.0 * w - lag)
            + chain_bias * (0.85 + 0.38 * i)
            + chain_whip * (1.05 + 0.58 * i)
        )
        f.P.add(bname, r=clamp(ang, -56.0, 56.0))


# =============================================================================
# 6. IDLE_LOOP (5.20s) — Sentient Grimoire: Page-Riffle Snicker + Greedy Half-Chomp
# =============================================================================
def living(f: Frame, t: float, strength: float = 1.0, include_beats: bool = True) -> None:
    """Rich 5.20s living grimoire idle (strictly periodic: f(0.0) == f(5.20), rest silhouette pure at t=0!)."""
    T = 5.20
    w = TAU * t / T
    w2 = 2.0 * w
    bob = math.sin(w2)
    sway = math.sin(w - 0.35)
    breathe = math.sin(w2 - 0.75)

    # Beat 1 (0.75..2.05s): Impatient 3-Page Riffle & Smug Jaw-Click!
    riffle_pose = bump(t, 0.72, 1.28, 2.02) if include_beats else 0.0
    riffle_click = bump(t, 1.72, 1.84, 2.00) if include_beats else 0.0

    # Beat 2 (2.65..4.18s): Predatory Appraising Lean-In + Quick Greedy Half-Chomp!
    lean_in = hold(t, 2.62, 3.05, 3.55, 4.18) if include_beats else 0.0
    half_open = bump(t, 2.86, 3.12, 3.30) if include_beats else 0.0
    half_snap = bump(t, 3.24, 3.36, 3.56) if include_beats else 0.0
    snap_jolt = kick(t, 3.34, freq=5.5, damp=8.5) * hold(t, 3.33, 3.36, 3.58, 3.74) if include_beats else 0.0

    # 2.5D levitating body with genuine perspective shear tilt!
    f.P.add(
        'tome_body',
        x=(7.0 * sway + 14.0 * riffle_pose - 22.0 * lean_in - 10.0 * half_snap) * strength,
        y=(15.5 * bob + 16.0 * riffle_pose - 8.0 * lean_in + 6.0 * half_open - 6.0 * half_snap) * strength,
        r=(2.2 * math.sin(w2 - 0.45) - 5.2 * riffle_pose + 5.8 * lean_in + 2.8 * half_snap) * strength,
        sx=(-0.008 * breathe + 0.018 * half_snap) * strength,
        sy=(+0.011 * breathe - 0.018 * half_snap) * strength,
        shx=(2.4 * sway - 3.6 * riffle_pose + 4.2 * lean_in) * strength,
        shy=(1.8 * math.sin(w2 - 0.3) + 2.8 * riffle_pose - 2.6 * lean_in) * strength,
    )

    # Jaw choreography: smooth breathing + riffle yawn + quick greedy half-chomp!
    jaw_open = (
        0.16 * breathe
        + 0.42 * riffle_pose
        - 0.28 * riffle_click
        + 0.44 * half_open
        - 0.56 * half_snap
    ) * strength
    apply_jaw_25d(
        f,
        jaw_open,
        teeth_chatter=(0.45 * snap_jolt + 0.30 * riffle_click) * strength,
        gullet_pulse=(0.35 * breathe + 0.50 * riffle_pose) * strength,
    )

    # Beat 1 Cascading 3-Page Idle Riffle (inner_page_3 -> 2 -> 1 flipping cleanly inside the gaping book!)
    if include_beats and strength > 0.05:
        page_windows = [
            (3, 0.88, 1.40),
            (2, 1.04, 1.58),
            (1, 1.20, 1.76),
        ]
        for pidx, t0, t1 in page_windows:
            if t0 < t < t1:
                u = seg(t, t0, t1)
                a = hold(t, t0, t0 + 0.08, t1 - 0.10, t1) * strength
                apply_inner_page(f, pidx, turn_u=u, alpha=a, flutter=0.35 * math.sin(u * TAU))
            else:
                set_slot_rgba(f, f'inner_page_{pidx}', 1.0, 1.0, 1.0, 0.0)
    else:
        hide_inner_pages(f)

    # Subtle cheeky tongue peek right during the appraising lean-in before the half-chomp (2.96..3.32s)!
    if include_beats and strength > 0.05 and 2.94 < t < 3.34:
        tp = bump(t, 2.94, 3.14, 3.34)
        apply_tongue(f, extend=0.46 * tp, alpha=0.92 * tp * strength, curl=0.55 * tp, wave_phase=w * 4.0, wave_amp=0.25)
    else:
        hide_tongue(f)

    # Crimson bookmark predator-tail flicks + brass clasp jingle on the half-chomp!
    flick_l = bump(t, 2.75, 3.00, 3.35) if include_beats else 0.0
    flick_r = bump(t, 3.15, 3.45, 3.85) if include_beats else 0.0
    apply_appendages(
        f, t, period=T,
        rib_amp=strength, chain_amp=strength,
        rib_bias_l=(-8.0 * riffle_pose + 11.0 * lean_in) * strength,
        rib_bias_r=(-6.5 * riffle_pose + 9.5 * lean_in) * strength,
        chain_bias=(+10.0 * riffle_pose - 12.0 * lean_in - 16.0 * half_snap) * strength,
        chain_whip=14.0 * snap_jolt * strength,
        clasp_jolt=(0.6 * snap_jolt + 0.4 * riffle_click) * strength,
        flick_l=flick_l * strength,
        flick_r=-flick_r * strength,
    )

    # Smoldering gullet sheen flares warmly during the riffle & greedy lean-in
    f.glow['maw_glow'] = clamp((0.09 + 0.04 * (0.5 + 0.5 * breathe) + 0.16 * riffle_pose + 0.24 * half_open) * strength)
    hide_blades(f)


def idle_loop(t: float) -> Frame:
    f = Frame()
    living(f, t, strength=1.0, include_beats=True)
    return f


# =============================================================================
# 7. HUNGRY_LOOP (1.80s) — 12/13 Ravenous Predator: Licking Tongue + Bristling Pages!
# =============================================================================
def hungry_loop(t: float) -> Frame:
    """1.80s Predatory Hunger Warning (12/13 cards played!):
      - Hunched forward-left panting with predatory 2.5D crouch
      - Oxblood mimic tongue slithers out & licks greedily upward across the fangs!
      - All 3 inner parchment pages bristle & flutter frantically inside the open maw
      - Mid-cycle impatient tooth-gnash (*CLACK!*) + wildly rattling brass clasp chain!
    Strictly periodic: f(0.00) == f(1.80).
    """
    f = Frame()
    T = 1.80
    w = TAU * t / T
    pant = math.sin(2.0 * w)
    pulse = 0.5 + 0.5 * math.sin(w)
    chatter = math.sin(4.0 * w) * 0.65 + math.sin(6.0 * w + 0.5) * 0.35

    # Impatient impatient double-gnash beat around t=1.22..1.48s!
    gnash = bump(t, 1.16, 1.30, 1.46)
    gnash_jolt = kick(t, 1.30, freq=6.0, damp=9.0) * hold(t, 1.29, 1.32, 1.56, 1.72)

    # Eager forward-left predatory crouch with 2.5D lean shear!
    f.P.add(
        'tome_body',
        x=-28.0 + 9.0 * math.sin(w - 0.35) - 12.0 * gnash,
        y=+12.0 + 11.0 * pant - 7.0 * gnash,
        r=+6.8 + 2.4 * math.sin(w - 0.4) + 3.8 * gnash,
        sx=-0.018 * pant + 0.025 * gnash,
        sy=+0.022 * pant - 0.024 * gnash,
        shx=+5.8 + 2.6 * math.sin(w),
        shy=-3.6 + 1.8 * pant,
    )

    # Wide panting jaws with impatient gnash clack!
    open_val = 0.76 + 0.14 * pant + 0.04 * chatter - 0.88 * gnash
    apply_jaw_25d(
        f,
        open_val,
        teeth_chatter=0.90 * chatter + 1.35 * gnash_jolt,
        gullet_pulse=0.65 * pant + 0.35 * math.sin(w),
    )

    # Hero Hungry Beat A (0.10..1.05s): Anchored oxblood tongue slithers out & licks upward eagerly across clean glowing gullet!
    t_lick = hold(t, 0.08, 0.28, 0.80, 1.06)
    if t_lick > 1e-4:
        lick_curl = 0.35 + 0.65 * math.sin(seg(t, 0.08, 1.06) * math.pi)
        apply_tongue(
            f,
            extend=0.92 * t_lick + 0.10 * math.sin(3.0 * w) * t_lick,
            alpha=0.98 * t_lick,
            curl=lick_curl,
            wave_phase=3.0 * w,
            wave_amp=0.52 * t_lick,
        )
    else:
        hide_tongue(f)

    # Hero Hungry Beat B (1.02..1.74s): Tongue retracts as inner pages bristle & flutter around the impatient gnash!
    page_env = hold(t, 1.00, 1.12, 1.56, 1.74)
    if page_env > 1e-4:
        for idx, ph in ((1, 0.0), (2, 0.33), (3, 0.66)):
            u = ((t - 1.00) * 2.2 + ph) % 1.0
            vis = 0.92 * page_env * (1.0 - 0.55 * gnash) * math.sin(u * math.pi)
            apply_inner_page(
                f, idx,
                turn_u=0.16 + 0.68 * u,
                alpha=vis,
                flutter=0.90 * math.sin(4.0 * w + ph * TAU),
            )
    else:
        hide_inner_pages(f)

    # Taut cat-tail crimson ribbons & violently rattling tarnished brass clasp chain!
    apply_appendages(
        f, t, period=T,
        rib_amp=1.35, chain_amp=1.45,
        rib_bias_l=+13.0 + 9.0 * gnash,
        rib_bias_r=+11.5 + 8.0 * gnash,
        chain_bias=-16.0 + 7.5 * chatter - 16.0 * gnash,
        chain_whip=18.0 * gnash_jolt,
        clasp_jolt=0.95 * gnash_jolt + 0.35 * chatter,
        flick_l=0.65 * math.sin(2.0 * w),
        flick_r=0.65 * math.sin(2.0 * w + 1.2),
    )

    # Blazing crimson-gold hunger glow pulsing inside the wide-open gullet
    f.glow['maw_glow'] = clamp((0.36 + 0.44 * pulse) * (1.0 - 0.55 * gnash))
    hide_blades(f)
    return f


def _action_base(f: Frame, t: float, dur: float) -> float:
    """Exact 0.00px boundary lock to idle_loop(0) at BOTH t=0 and t=dur!"""
    env = hold(t, 0.0, min(0.11, dur * 0.13), max(dur - 0.16, dur * 0.84), dur)
    living(f, 0.0, 1.0 - env, include_beats=False)
    return env


# =============================================================================
# 8. DEVOUR_SNAP (1.30s, event `devour_snap` @ 0.36s)
#    Tongue Lasso -> Bear-Trap Clamp -> Lateral Shear Chew -> Peristaltic Gulp -> Smug Burp!
# =============================================================================
def devour_snap(t: float) -> Frame:
    f = Frame()
    dur = 1.30
    _action_base(f, t, dur)

    # Jaw curve: wide open lasso (0.22s) -> BEAR-TRAP CLAMP (0.36s) -> shear chew (0.36..0.58s)
    # -> sealed swallow gulp (0.58..0.88s) -> tiny smug BURP pop at 0.96s -> settle to idle_loop(0)!
    jaw_base = key(
        t,
        (0.00,  0.00),
        (0.10,  0.74),
        (0.24,  1.06),
        (0.30,  0.62),
        (0.36, -1.06),
        (0.58, -1.02),
        (0.86, -0.90),
        (0.96, +0.28),  # Smug little satisfied burp!
        (1.06, -0.18),
        (1.22,  0.00),
        (1.30,  0.00),
    )
    # Lateral millstone jaw-shear chewing & grinding (0.36..0.58s)!
    chew_env = hold(t, 0.36, 0.39, 0.52, 0.59)
    side_grind = math.sin(TAU * 6.0 * (t - 0.36)) * chew_env
    crunch = math.sin(TAU * 11.5 * (t - 0.36)) * chew_env

    # Peristaltic swallow bolus wave (0.56..0.90s) visibly bulging throat -> spine!
    swallow_p = seg(t, 0.56, 0.90) if 0.56 <= t <= 0.90 else -1.0
    burp = bump(t, 0.88, 0.96, 1.08)

    apply_jaw_25d(
        f,
        jaw_base + 0.06 * crunch,
        side_grind=side_grind,
        teeth_chatter=1.45 * crunch,
        gullet_pulse=0.85 * hold(t, 0.04, 0.20, 0.32, 0.38),
        swallow_phase=swallow_p,
        spine_arch=0.55 * bump(t, 0.08, 0.24, 0.36),
    )

    # Body trajectory: 2.5D rear-twist -> violent lunge snap at 0.36s -> heavy gulp bloat -> smug burp bounce!
    rear = key(t, (0.00, 0.0), (0.22, 1.0), (0.30, 0.15), (0.37, 0.0), (1.30, 0.0))
    lunge = key(t, (0.00, 0.0), (0.28, 0.0), (0.36, 1.0), (0.56, 0.82), (0.82, 0.24), (1.16, 0.0), (1.30, 0.0))
    gulp = bump(t, 0.56, 0.72, 0.90)
    snap_jolt = kick(t, 0.36, freq=7.5, damp=9.5) * hold(t, 0.35, 0.37, 0.54, 0.62)

    f.P.add(
        'tome_body',
        x=+32.0 * rear - 48.0 * lunge - 8.0 * snap_jolt + 8.0 * side_grind,
        y=+38.0 * rear - 14.0 * lunge - 14.0 * gulp + 14.0 * burp + 7.0 * snap_jolt,
        r=-9.5 * rear + 7.2 * lunge + 2.4 * snap_jolt - 3.5 * gulp - 4.0 * burp,
        sx=0.085 * gulp - 0.035 * rear + 0.055 * bump(t, 0.34, 0.37, 0.44) - 0.025 * burp,
        sy=0.080 * gulp + 0.042 * rear - 0.052 * bump(t, 0.34, 0.37, 0.44) + 0.032 * burp,
        shx=-6.5 * rear + 7.5 * lunge + 5.0 * side_grind,
        shy=+4.5 * rear - 4.0 * lunge,
    )

    # HERO TONGUE LASSO (0.04..0.35s): shoots out left to hook incoming 13th card & reels it into mouth_vfx!
    if 0.03 < t < 0.36:
        ext = key(t, (0.03, 0.0), (0.14, 0.92), (0.22, 1.20), (0.30, 0.68), (0.35, 0.08), (0.36, 0.0))
        a_t = hold(t, 0.03, 0.08, 0.32, 0.36)
        curl_t = key(t, (0.03, 0.0), (0.18, 0.35), (0.25, 1.05), (0.35, 0.25))
        apply_tongue(f, extend=ext, alpha=a_t, curl=curl_t, wave_phase=t * 22.0, wave_amp=0.45 * ext)
    else:
        hide_tongue(f)

    # Keep open maw uncluttered during tongue lasso (0.04..0.35s) so the anchored tongue owns the dark glowing gullet;
    # show 1 cheeky inner-page flutter during the satisfied burp (0.88..1.08s)!
    if 0.88 < t < 1.08:
        u_b = seg(t, 0.88, 1.08)
        apply_inner_page(f, 1, turn_u=0.30 + 0.40 * u_b, alpha=bump(t, 0.88, 0.96, 1.08) * 0.90, flutter=0.6)
        set_slot_rgba(f, 'inner_page_2', 1.0, 1.0, 1.0, 0.0)
        set_slot_rgba(f, 'inner_page_3', 1.0, 1.0, 1.0, 0.0)
    else:
        hide_inner_pages(f)

    # Brass clasp whips dramatically UP over the cover on the 0.36s slam!
    whip_env = hold(t, 0.02, 0.12, 1.12, 1.28)
    whip_wave = kick(t, 0.35, freq=3.4, damp=3.5) * whip_env
    apply_appendages(
        f, t, period=dur,
        rib_amp=0.85 * whip_env, chain_amp=0.90 * whip_env,
        rib_bias_l=-16.0 * rear + 22.0 * lunge,
        rib_bias_r=-14.0 * rear + 19.0 * lunge,
        chain_bias=+22.0 * rear - 32.0 * lunge - 14.0 * burp,
        rib_whip=18.0 * whip_wave,
        chain_whip=-28.0 * whip_wave,
        clasp_jolt=1.4 * whip_wave + 0.6 * burp,
    )

    # Gullet ember blazes while lassoing -> flashes at clamp seam -> tiny glowing puff on burp!
    glow_open = hold(t, 0.04, 0.18, 0.33, 0.39)
    glow_seam = bump(t, 0.34, 0.37, 0.48)
    f.glow['maw_glow'] = clamp(0.09 * (1.0 - whip_env) + 0.95 * glow_open + 0.55 * glow_seam + 0.52 * burp)

    # 3 Flexible 3D-fluttering torn parchment scraps explode from the clamped bite seam RIGHT AFTER 0.36s!
    # Plus blade_3 re-emerges as a tiny fluttering burp confetti scrap at 0.94..1.20s!
    burst_specs = [
        (1, 0.37, 0.82, -325.0, +155.0, +160.0, 0.98, 2.2),
        (2, 0.38, 0.84, -365.0,  -48.0, -145.0, 0.94, 2.6),
        (3, 0.39, 0.80, -275.0, -162.0, +190.0, 0.90, 2.0),
    ]
    for bidx, t0, t1, dx_end, dy_end, dr_end, sc_peak, flips in burst_specs:
        if t0 <= t <= t1:
            u = ease_out(seg(t, t0, t1))
            a_in = ease(seg(t, t0, t0 + 0.04))
            a_out = 1.0 - ease(seg(t, t1 - 0.16, t1))
            sc = lerp(0.42, sc_peak, ease_out(seg(t, t0, t0 + 0.14))) * lerp(1.0, 0.72, ease_in(seg(t, t0 + 0.22, t1)))
            apply_blade_3d(
                f, bidx, alpha=a_in * a_out,
                x=-48.0 + dx_end * u,
                y=-14.0 + dy_end * u + 36.0 * math.sin(u * math.pi),
                rot=dr_end * u,
                sc=sc,
                flip_turns=flips * u,
                bow=12.0 * math.sin(u * TAU * 1.5),
                s_bend=9.0 * (1.0 - u),
            )
        elif bidx == 3 and 0.94 <= t <= 1.24:
            # Tiny satisfied burp scrap puffing leisurely upward-left!
            ub = seg(t, 0.94, 1.24)
            ab = hold(t, 0.94, 0.98, 1.12, 1.24) * 0.90
            apply_blade_3d(
                f, 3, alpha=ab,
                x=-55.0 - 155.0 * ease_out(ub) + 18.0 * math.sin(ub * TAU),
                y=+10.0 + 78.0 * ease_out(ub) - 18.0 * ub * ub,
                rot=-65.0 * ub,
                sc=0.58 * (1.0 - 0.25 * ub),
                flip_turns=1.4 * ub,
                bow=10.0 * math.sin(ub * TAU),
                s_bend=5.0,
            )
        else:
            set_slot_rgba(f, f'page_blade_{bidx}', 1.0, 1.0, 1.0, 0.0)
    return f


# =============================================================================
# 9. ATTACK (1.30s, event `hit` @ 0.52s) — 扉页啃噬: Spine-Coil Pounce & Bulldog Rip!
# =============================================================================
def attack(t: float) -> Frame:
    f = Frame()
    dur = 1.30
    _action_base(f, t, dur)

    rear = key(t, (0.00, 0.0), (0.18, 0.85), (0.34, 1.0), (0.44, 0.0), (1.30, 0.0))
    lunge = key(t, (0.00, 0.0), (0.34, 0.0), (0.49, 0.96), (0.53, 1.0), (0.78, 0.78), (1.08, 0.08), (1.24, 0.0), (1.30, 0.0))
    # Bulldog head-thrash rip (0.52..0.86s) pulling slightly back-up while shaking hard!
    rip_env = hold(t, 0.52, 0.56, 0.76, 0.88)
    thrash = math.sin(TAU * 6.5 * (t - 0.52)) * rip_env
    pull_back = bump(t, 0.54, 0.72, 0.92)

    jaw_v = key(
        t,
        (0.00,  0.00),
        (0.22,  0.84),
        (0.36,  1.04),
        (0.45,  0.42),
        (0.52, -1.04),
        (0.80, -0.96),
        (1.06, -0.10),
        (1.24,  0.00),
        (1.30,  0.00),
    )
    apply_jaw_25d(
        f,
        jaw_v + 0.05 * thrash,
        side_grind=0.85 * thrash,
        teeth_chatter=1.15 * thrash,
        gullet_pulse=0.80 * rear,
        spine_arch=0.65 * rear - 0.35 * lunge,
    )

    # Arcing predatory pounce (dips slightly mid-flight, explodes forward-left, rips upward-right!)
    dip = bump(t, 0.32, 0.43, 0.53)
    f.P.add(
        'tome_body',
        x=+58.0 * rear - 132.0 * lunge + 28.0 * pull_back + 12.0 * thrash,
        y=+38.0 * rear - 28.0 * dip - 6.0 * lunge + 22.0 * pull_back + 9.0 * thrash,
        r=-12.5 * rear + 12.0 * lunge - 6.0 * pull_back + 5.8 * thrash,
        sx=-0.04 * rear + 0.06 * bump(t, 0.49, 0.53, 0.62),
        sy=+0.05 * rear - 0.055 * bump(t, 0.49, 0.53, 0.62),
        shx=-8.5 * rear + 9.0 * lunge + 6.5 * thrash,
        shy=+5.5 * rear - 4.5 * lunge - 4.0 * thrash,
    )

    # Keep open wind-up crisp on the anchored tongue snarl (zero overlapping pale page behind tongue!)
    hide_inner_pages(f)

    # Quick predatory tongue snarl-flick inside the coiled open jaws before the lunge!
    if 0.14 < t < 0.48:
        tf = bump(t, 0.14, 0.32, 0.48)
        apply_tongue(f, extend=0.72 * tf, alpha=0.95 * tf, curl=0.75 * tf, wave_phase=t * 18.0, wave_amp=0.35)
    else:
        hide_tongue(f)

    # Spit 1 ripped parchment shred during the bulldog thrash (0.55..0.94s)!
    set_slot_rgba(f, 'page_blade_1', 1.0, 1.0, 1.0, 0.0)
    set_slot_rgba(f, 'page_blade_3', 1.0, 1.0, 1.0, 0.0)
    if 0.54 <= t <= 0.96:
        ub = ease_out(seg(t, 0.54, 0.96))
        ab = hold(t, 0.54, 0.58, 0.80, 0.96)
        apply_blade_3d(
            f, 2, alpha=ab,
            x=-110.0 - 180.0 * ub,
            y=+12.0 + 96.0 * math.sin(ub * math.pi) - 60.0 * ub,
            rot=-210.0 * ub,
            sc=0.78 * (1.0 - 0.25 * ub),
            flip_turns=2.0 * ub,
            bow=12.0 * math.sin(ub * TAU),
            s_bend=7.0,
        )
    else:
        set_slot_rgba(f, 'page_blade_2', 1.0, 1.0, 1.0, 0.0)

    env = hold(t, 0.02, 0.12, 1.10, 1.28)
    whip = kick(t, 0.51, freq=3.1, damp=3.6) * env
    apply_appendages(
        f, t, period=dur,
        rib_amp=0.75 * env, chain_amp=0.85 * env,
        rib_bias_l=-18.0 * rear + 28.0 * lunge,
        rib_bias_r=-16.0 * rear + 25.0 * lunge,
        chain_bias=+24.0 * rear - 32.0 * lunge,
        rib_whip=16.0 * whip + 8.0 * thrash,
        chain_whip=-24.0 * whip - 10.0 * thrash,
        clasp_jolt=1.2 * whip,
    )
    f.glow['maw_glow'] = clamp(0.09 * (1.0 - env) + 0.76 * hold(t, 0.12, 0.32, 0.46, 0.54))
    return f


# =============================================================================
# 10. SLAM (1.45s, event `hit` @ 0.56s) — 书脊重压: Chain Lock -> Meteor Slam -> Iron Guard!
# =============================================================================
def slam(t: float) -> Frame:
    f = Frame()
    dur = 1.45
    _action_base(f, t, dur)

    # Tightly sealed armored brick from 0.22s through fortified shield stance (1.14s)!
    jaw_v = key(
        t,
        (0.00,  0.00),
        (0.12, -0.82),
        (0.22, -1.06),
        (1.10, -1.04),
        (1.28, -0.18),
        (1.41,  0.00),
        (1.45,  0.00),
    )
    lock_bounce = kick(t, 0.22, freq=6.0, damp=11.0) * hold(t, 0.21, 0.23, 0.34, 0.42)
    squash = bump(t, 0.52, 0.57, 0.70)

    apply_jaw_25d(f, jaw_v, spine_arch=-0.65 * bump(t, 0.24, 0.40, 0.54) + 0.75 * squash)

    # High dramatic hang-time -> crushing plummet at 0.56s -> commanding upright Iron Fortress Guard!
    rise = key(t, (0.00, 0.0), (0.18, 0.52), (0.36, 1.0), (0.45, 0.92), (0.51, 0.18), (0.56, 0.0), (1.45, 0.0))
    impact = key(t, (0.00, 0.0), (0.47, 0.0), (0.56, 1.0), (0.68, 0.88), (0.82, 0.0), (1.45, 0.0))
    guard = key(t, (0.00, 0.0), (0.70, 0.0), (0.84, 1.0), (1.14, 0.98), (1.34, 0.04), (1.43, 0.0), (1.45, 0.0))
    guard_pulse = bump(t, 0.82, 0.96, 1.12)

    f.P.add(
        'tome_body',
        x=+34.0 * rise - 112.0 * impact - 38.0 * guard,
        y=+138.0 * rise - 108.0 * impact + 28.0 * guard + 8.0 * guard_pulse,
        r=-24.0 * rise + 19.5 * impact + 12.5 * guard,
        sx=-0.055 * rise + 0.135 * squash + 0.035 * guard + 0.025 * guard_pulse,
        sy=+0.068 * rise - 0.138 * squash - 0.020 * guard + 0.020 * guard_pulse,
        shx=-9.5 * rise + 11.5 * impact - 6.5 * guard,
        shy=+7.0 * rise - 7.5 * impact + 4.0 * guard,
    )

    # Heavy shockwave travels UP the iron-banded leather spine on floor impact!
    f.P.add('spine_bot', sx=0.10 * bump(t, 0.54, 0.58, 0.68))
    f.P.add('spine_mid', sx=0.09 * bump(t, 0.57, 0.62, 0.72), shx=-6.0 * impact)
    f.P.add('spine_top', sx=0.08 * bump(t, 0.60, 0.66, 0.76))

    env = hold(t, 0.02, 0.12, 1.26, 1.43)
    whip = kick(t, 0.56, freq=3.2, damp=3.6) * env
    # On slam impact, ribbons pancake outward cleanly; on rise, chain whips over the brass clasp!
    apply_appendages(
        f, t, period=dur,
        rib_amp=0.65 * env, chain_amp=0.75 * env,
        rib_bias_l=-22.0 * rise + 28.0 * impact + 10.0 * guard,
        rib_bias_r=-20.0 * rise + 26.0 * impact + 8.0 * guard,
        chain_bias=+28.0 * rise - 36.0 * impact - 12.0 * guard,
        rib_whip=20.0 * whip,
        chain_whip=-28.0 * whip + 14.0 * lock_bounce,
        clasp_jolt=1.5 * whip + 1.1 * lock_bounce,
        flatten=0.65 * squash,
    )

    # Gullet darkens tightly while armored; brief ember gleam as it unlatches!
    f.glow['maw_glow'] = clamp(0.09 * (1.0 - hold(t, 0.05, 0.16, 1.16, 1.38)))
    hide_inner_pages(f)
    hide_tongue(f)
    hide_blades(f)
    return f


# =============================================================================
# 11. FLURRY (1.65s, events `hit_1 @ 0.42`, `hit_2 @ 0.78`, `hit_3 @ 1.14`)
#     页刃连斩×3: Inner-Page Peel -> Accordion Bellows -> 3 Distinct 3D-Bending Razor Arcs!
# =============================================================================
def flurry(t: float) -> Frame:
    f = Frame()
    dur = 1.65
    _action_base(f, t, dur)

    open_hold = hold(t, 0.04, 0.20, 1.28, 1.56)
    # Distinct anticipation wind-ups BEFORE each of the 3 beats + crisp bellows-snap AT each beat!
    w1 = bump(t, 0.14, 0.28, 0.40)
    b1 = bump(t, 0.28, 0.42, 0.60)
    w2 = bump(t, 0.50, 0.64, 0.76)
    b2 = bump(t, 0.64, 0.78, 0.96)
    w3 = bump(t, 0.84, 1.00, 1.12)
    b3 = bump(t, 1.00, 1.14, 1.38)

    # Jaw pumps like a living bellows: opens wider on wind-up, SNAPS half-shut firing each page-blade!
    jaw_v = (
        0.74 * open_hold
        + 0.28 * w1 - 0.56 * b1
        + 0.30 * w2 - 0.58 * b2
        + 0.36 * w3 - 0.78 * b3
    )
    apply_jaw_25d(
        f,
        jaw_v,
        teeth_chatter=0.75 * (b1 - b2 + 1.3 * b3),
        gullet_pulse=0.65 * (w1 + w2 + w3),
    )

    # 3 Distinct Body Silhouettes:
    #   Beat 1 (0.42s): High forehand tilt-whip!
    #   Beat 2 (0.78s): Low counter-sheared underhand scoop!
    #   Beat 3 (1.14s): Massive coiled peacock wind-up -> crushing center blast!
    f.P.add(
        'tome_body',
        x=+26.0 * (w1 + w2 + 1.3 * w3) - 56.0 * b1 - 62.0 * b2 - 86.0 * b3,
        y=+18.0 * open_hold + 34.0 * b1 - 36.0 * b2 + 16.0 * w3 - 10.0 * b3,
        r=-8.5 * (w1 + w3) + 6.0 * w2 + 12.5 * b1 - 10.5 * b2 + 15.0 * b3,
        sx=0.04 * (b1 + b2 + 1.4 * b3) - 0.025 * (w1 + w2 + w3),
        sy=-0.035 * (b1 + b2 + 1.4 * b3) + 0.030 * (w1 + w2 + w3),
        shx=-6.0 * w1 + 8.5 * b1 + 7.5 * w2 - 8.5 * b2 - 8.0 * w3 + 11.5 * b3,
        shy=+4.5 * b1 - 5.5 * b2 + 6.5 * b3,
    )

    # Inner turning pages visibly PEEL UP from the spine right before each blade tears loose!
    peel_specs = [
        (1, 0.16, 0.40),
        (2, 0.52, 0.76),
        (3, 0.86, 1.12),
    ]
    for pidx, t0, t1 in peel_specs:
        if t0 < t < t1:
            u = seg(t, t0, t1)
            a = hold(t, t0, t0 + 0.06, t1 - 0.05, t1)
            apply_inner_page(f, pidx, turn_u=u, alpha=a, flutter=0.9 * math.sin(u * TAU), pull_out=ease_in(u))
        else:
            set_slot_rgba(f, f'inner_page_{pidx}', 1.0, 1.0, 1.0, 0.0)

    hide_tongue(f)

    # 3 Distinct 3-Bone Flexible 3D-Tumbling Razor Page-Blades synced strictly to 0.42s / 0.78s / 1.14s!
    slashes = [
        # (idx, t_launch, t_hit, t_end, y_arc, end_x, end_y, spin_deg, sc_max, flips, tint)
        (1, 0.24, 0.42, 0.64, +92.0,  -555.0, +68.0, -260.0, 1.14, 2.2, (1.00, 0.98, 0.94)),
        (2, 0.60, 0.78, 1.00, -96.0,  -575.0, -64.0, +250.0, 1.16, 2.4, (1.00, 0.95, 0.92)),
        (3, 0.96, 1.14, 1.40, +48.0,  -635.0, +16.0, -320.0, 1.28, 3.0, (1.00, 0.86, 0.80)),
    ]
    for bidx, t0, thit, t1, y_arc, ex, ey, spin, sc_max, flips, tint in slashes:
        if t0 <= t <= t1:
            u = ease_out(seg(t, t0, t1))
            a_in = ease(seg(t, t0, t0 + 0.05))
            a_out = 1.0 - ease(seg(t, thit + 0.06, t1))
            sc = lerp(0.52, sc_max, ease_out(seg(t, t0, thit)))
            apply_blade_3d(
                f, bidx, alpha=a_in * a_out,
                x=ex * u,
                y=ey * u + y_arc * math.sin(u * math.pi),
                rot=spin * u,
                sc=sc,
                flip_turns=flips * u,
                bow=14.0 * math.sin(u * math.pi),
                s_bend=11.0 * math.cos(u * math.pi),
                tint_rgb=tint,
            )
        else:
            set_slot_rgba(f, f'page_blade_{bidx}', 1.0, 1.0, 1.0, 0.0)

    env = hold(t, 0.02, 0.12, 1.44, 1.63)
    apply_appendages(
        f, t, period=dur,
        rib_amp=1.05 * env, chain_amp=1.20 * env,
        rib_bias_l=+20.0 * b1 - 16.0 * b2 + 26.0 * b3,
        rib_bias_r=+18.0 * b1 - 14.0 * b2 + 24.0 * b3,
        chain_bias=-22.0 * b1 + 18.0 * b2 - 30.0 * b3,
        clasp_jolt=0.9 * (b1 - b2 + 1.3 * b3),
    )
    f.glow['maw_glow'] = clamp(0.09 * (1.0 - env) + 0.30 * open_hold + 0.44 * (b1 + b2 + 1.2 * b3))
    return f


# =============================================================================
# 12. CAST (1.50s, event `release` @ 0.68s) — 贪婪编目: Rapid Index Speed-Flipping & 3D Vortex!
# =============================================================================
def cast(t: float) -> Frame:
    f = Frame()
    dur = 1.50
    _action_base(f, t, dur)

    rise = key(t, (0.00, 0.0), (0.26, 0.88), (0.50, 1.0), (0.90, 0.94), (1.28, 0.06), (1.44, 0.0), (1.50, 0.0))
    decree = bump(t, 0.56, 0.68, 0.92)  # Sharp authoritative decree pulse AT 0.68s!
    shudder = math.sin(TAU * 10.5 * t) * hold(t, 0.30, 0.46, 0.82, 0.98)

    apply_jaw_25d(
        f,
        1.00 * rise + 0.06 * decree,
        teeth_chatter=0.65 * shudder,
        gullet_pulse=0.75 * rise + 0.55 * decree,
        spine_arch=0.65 * rise + 0.35 * decree,
    )

    f.P.add(
        'tome_body',
        x=+22.0 * rise - 34.0 * decree + 3.5 * shudder,
        y=+78.0 * rise + 20.0 * decree,
        r=-10.5 * rise + 7.5 * decree + 1.5 * shudder,
        sx=0.045 * decree - 0.025 * rise,
        sy=0.055 * decree + 0.035 * rise,
        shx=-6.5 * rise + 9.5 * decree,
        shy=+5.5 * rise - 4.0 * decree,
    )

    # SIGNATURE CAST PERSONALITY: Furious "Avaricious Index" Speed-Flipping (0.10..0.92s)!
    # All 3 inner pages cycle rapidly back-to-front like a haunted ledger searching your debt!
    flip_env = hold(t, 0.08, 0.18, 0.84, 1.02)
    if flip_env > 1e-4:
        speed = 4.2  # ~4 rapid page turns per second!
        for idx, ph in ((1, 0.0), (2, 0.333), (3, 0.666)):
            u = ((t - 0.08) * speed + ph) % 1.0
            vis = flip_env * math.sin(u * math.pi)
            apply_inner_page(f, idx, turn_u=u, alpha=vis, flutter=0.95 * math.sin(u * TAU))
    else:
        hide_inner_pages(f)

    # Keep cast focused 100% on the furious Avaricious Index speed-flipping & 3D orbital pages (no tongue overlap clutter!)
    hide_tongue(f)

    # 3 Flexible 3D-tumbling pages orbit in a tilted elliptical halo -> burst outward in decree ring at 0.68s!
    orb_env = hold(t, 0.14, 0.34, 0.98, 1.26)
    if orb_env > 1e-4:
        prog = seg(t, 0.14, 1.26)
        theta = TAU * 1.55 * prog
        rad_base = 175.0 * ease_out(seg(t, 0.14, 0.56)) + 108.0 * decree
        orbit_specs = [
            (1, 0.0,             +180.0, 2.2),
            (2, TAU / 3.0,       -170.0, 2.6),
            (3, 2.0 * TAU / 3.0, +210.0, 2.4),
        ]
        for bidx, ph, spin_rate, flips in orbit_specs:
            ang = theta + ph
            depth = 0.5 + 0.5 * math.sin(ang)  # Front/back perspective scaling!
            ox = -68.0 * orb_env + rad_base * 1.22 * math.cos(ang)
            oy = +24.0 * orb_env + rad_base * 0.68 * math.sin(ang)
            sc = (0.58 + 0.42 * orb_env + 0.14 * decree) * (0.86 + 0.24 * depth)
            apply_blade_3d(
                f, bidx, alpha=orb_env,
                x=ox, y=oy,
                rot=spin_rate * prog,
                sc=sc,
                flip_turns=flips * prog + ph / math.pi,
                bow=12.0 * math.cos(ang),
                s_bend=8.0 * math.sin(ang),
            )
    else:
        hide_blades(f)

    env = hold(t, 0.02, 0.12, 1.30, 1.48)
    apply_appendages(
        f, t, period=dur,
        rib_amp=1.40 * env, chain_amp=1.40 * env,
        rib_bias_l=-12.0 * rise + 24.0 * decree,
        rib_bias_r=+12.0 * rise - 24.0 * decree,
        chain_bias=+14.0 * rise - 22.0 * decree + 9.0 * shudder,
        clasp_jolt=0.9 * decree,
    )
    f.glow['maw_glow'] = clamp(0.09 * (1.0 - env) + 0.52 * rise + 0.46 * decree)
    return f


# =============================================================================
# 13. HURT (0.55s) — Startled Cover-Slap Recoil + Spilled Fluttering Pages
# =============================================================================
def hurt(t: float) -> Frame:
    f = Frame()
    dur = 0.55
    _action_base(f, t, dur)

    hit = key(t, (0.00, 0.0), (0.06, 1.0), (0.19, 0.68), (0.36, -0.08), (0.48, 0.02), (0.55, 0.0))
    # Startled pop OPEN -> painful clack SHUT -> quick glare settle!
    clack = key(t, (0.00, 0.0), (0.07, +0.58), (0.17, -0.78), (0.30, +0.26), (0.46, 0.0), (0.55, 0.0))

    apply_jaw_25d(f, clack, teeth_chatter=0.9 * hit)

    f.P.add(
        'tome_body',
        x=+52.0 * hit,
        y=+18.0 * hit,
        r=-13.5 * hit,
        sx=0.055 * hit,
        sy=-0.058 * hit,
        shx=+9.5 * hit,
        shy=-5.5 * hit,
    )

    # Startled inner pages blow wildly askew then snap back inside!
    if 0.02 < t < 0.40:
        u = seg(t, 0.02, 0.40)
        a = hold(t, 0.02, 0.07, 0.24, 0.40)
        apply_inner_page(f, 1, turn_u=0.25 + 0.65 * math.sin(u * math.pi), alpha=a, flutter=1.2, pull_out=0.35 * hit)
        apply_inner_page(f, 2, turn_u=0.60 - 0.45 * math.sin(u * math.pi), alpha=a * 0.85, flutter=-1.1, pull_out=0.25 * hit)
        set_slot_rgba(f, 'inner_page_3', 1.0, 1.0, 1.0, 0.0)
    else:
        hide_inner_pages(f)

    hide_tongue(f)
    hide_blades(f)

    env = hold(t, 0.01, 0.06, 0.42, 0.54)
    whip = kick(t, 0.04, freq=4.5, damp=5.5) * env
    apply_appendages(
        f, t, period=dur,
        rib_amp=0.6 * env, chain_amp=0.6 * env,
        rib_bias_l=-24.0 * hit,
        rib_bias_r=-22.0 * hit,
        chain_bias=+30.0 * hit,
        rib_whip=16.0 * whip,
        chain_whip=-26.0 * whip,
        clasp_jolt=1.4 * whip,
    )
    f.glow['maw_glow'] = clamp(0.09 * (1.0 - env))
    return f


# =============================================================================
# 14. DIE (1.35s) — Death-Gasp -> Leaf-Flutter Page Scatter -> Floor Crash -> Final Clack!
# =============================================================================
def die(t: float) -> Frame:
    f = Frame()
    dur = 1.35
    start_live = 1.0 - ease(seg(t, 0.00, 0.14))
    living(f, 0.0, start_live, include_beats=False)

    shudder = math.sin(TAU * 10.5 * t) * hold(t, 0.00, 0.05, 0.18, 0.26)

    # Convulsive death-gasp yawn (0.16s) -> slam shut on crash (0.56s) -> weak final twitch (0.86s) -> dead flat!
    jaw_v = key(
        t,
        (0.00,  0.00),
        (0.16, +0.92),
        (0.32, +0.35),
        (0.56, -1.04),
        (0.76, -1.04),
        (0.88, -0.58),  # Pathetic final dying lid-clack!
        (1.00, -1.05),
        (1.35, -1.05),
    )
    apply_jaw_25d(f, jaw_v, spine_arch=0.45 * bump(t, 0.04, 0.16, 0.34))

    # Heavy plummet onto stone floor with solid double bounce!
    fall_y = key(
        t,
        (0.00,    0.0),
        (0.16,  +28.0),
        (0.56, -154.0),
        (0.68, -118.0),
        (0.82, -158.0),
        (0.94, -149.0),
        (1.10, -156.0),
        (1.35, -156.0),
    )
    fall_x = key(t, (0.00, 0.0), (0.18, +20.0), (0.60, +44.0), (1.02, +48.0), (1.35, +48.0))
    tilt_r = key(t, (0.00, 0.0), (0.16, -12.0), (0.56, +12.0), (0.86, +15.0), (1.35, +15.0))
    thud = bump(t, 0.50, 0.57, 0.68) + 0.45 * bump(t, 0.76, 0.83, 0.94)

    f.P.add(
        'tome_body',
        x=fall_x + 5.5 * shudder,
        y=fall_y,
        r=tilt_r + 2.5 * shudder,
        sx=0.095 * thud,
        sy=-0.105 * thud,
        shx=-6.0 * bump(t, 0.04, 0.18, 0.36) + 4.0 * ease(seg(t, 0.36, 0.72)),
    )

    # Limp crimson tongue lolls pathetically during the death-gasp then tucks under the closing lid!
    if 0.06 < t < 0.54:
        lt = hold(t, 0.06, 0.16, 0.36, 0.54)
        apply_tongue(f, extend=0.78 * lt, alpha=0.95 * lt, droop=1.0 * lt, wave_phase=t * 5.0, wave_amp=0.15)
    else:
        hide_tongue(f)

    hide_inner_pages(f)

    # All 3 torn parchment pages blow loose during the death-gasp & scatter cleanly across the floor!
    # Integer half-turn counts (2.0 / 3.0) so EVERY fallen page lands flat & readable on the stone!
    falls = [
        (1, 0.14, 1.06, -325.0, -185.0, -64.0, 56.0, 1.30, 2.0),
        (2, 0.18, 1.12, -165.0, -210.0, +58.0, 58.0, 1.40, 3.0),
        (3, 0.22, 1.16, +155.0, -195.0, -42.0, 48.0, 1.25, 2.0),
    ]
    for bidx, t0, t1, dx_end, dy_end, rot_end, gamp, freq, flips in falls:
        if t >= t0:
            u = ease_in(seg(t, t0, t1))
            a_in = ease(seg(t, t0, t0 + 0.08))
            a_out = 1.0 - 0.22 * ease(seg(t, 1.05, 1.35))
            sway = math.sin(u * TAU * freq) * (1.0 - 0.50 * u) * gamp
            apply_blade_3d(
                f, bidx, alpha=a_in * a_out,
                x=-30.0 + dx_end * u + sway,
                y=+45.0 * (1.0 - u) + dy_end * u + 22.0 * abs(math.sin(u * TAU * freq)) * (1.0 - u),
                rot=rot_end * u + 18.0 * math.cos(u * TAU * freq) * (1.0 - 0.4 * u),
                sc=0.82,
                flip_turns=flips * u,
                bow=10.0 * math.sin(u * TAU * freq) * (1.0 - 0.5 * u),
                s_bend=7.0 * (1.0 - u),
            )
        else:
            set_slot_rgba(f, f'page_blade_{bidx}', 1.0, 1.0, 1.0, 0.0)

    flat = ease(seg(t, 0.44, 0.96))
    die_env = ease(seg(t, 0.00, 0.14))
    chain_whip = key(t, (0.00, 0.0), (0.18, -28.0), (0.56, +48.0), (0.82, +30.0), (1.14, +36.0), (1.35, +36.0))
    apply_appendages(
        f, t, period=dur,
        rib_amp=(1.0 - flat) * die_env, chain_amp=(1.0 - flat) * die_env,
        chain_bias=chain_whip,
        flatten=flat,
    )
    f.glow['maw_glow'] = clamp(0.09 * (1.0 - ease(seg(t, 0.14, 0.36))) + 0.28 * bump(t, 0.06, 0.16, 0.30))
    return f


# =============================================================================
# 15. POWER_UP (1.20s) — Covetous Inhale, Spine Swell & Triumphant Flare!
# =============================================================================
def power_up(t: float) -> Frame:
    f = Frame()
    dur = 1.20
    _action_base(f, t, dur)

    clamp_in = bump(t, 0.04, 0.22, 0.40)
    surge = key(t, (0.00, 0.0), (0.34, 0.0), (0.56, 1.0), (0.84, 0.92), (1.12, 0.02), (1.20, 0.0))
    swallow_p = seg(t, 0.34, 0.78) if 0.34 <= t <= 0.78 else -1.0

    apply_jaw_25d(
        f,
        -0.84 * clamp_in + 0.92 * surge,
        gullet_pulse=0.90 * surge,
        swallow_phase=swallow_p,
        spine_arch=0.65 * surge,
    )

    f.P.add(
        'tome_body',
        x=-20.0 * surge,
        y=-20.0 * clamp_in + 52.0 * surge,
        r=+5.5 * clamp_in - 8.0 * surge,
        sx=0.06 * clamp_in + 0.05 * surge,
        sy=-0.06 * clamp_in + 0.06 * surge,
        shx=+5.0 * clamp_in - 6.5 * surge,
        shy=-3.5 * clamp_in + 4.5 * surge,
    )

    if 0.36 < t < 0.98:
        u = seg(t, 0.36, 0.98)
        a = hold(t, 0.36, 0.48, 0.80, 0.98)
        apply_inner_page(f, 1, turn_u=u, alpha=a, flutter=0.8 * math.sin(u * TAU * 2.0))
        apply_inner_page(f, 3, turn_u=1.0 - u, alpha=a * 0.85, flutter=-0.7 * math.sin(u * TAU * 2.0))
        set_slot_rgba(f, 'inner_page_2', 1.0, 1.0, 1.0, 0.0)
    else:
        hide_inner_pages(f)

    hide_tongue(f)
    hide_blades(f)

    env = hold(t, 0.02, 0.12, 1.02, 1.18)
    apply_appendages(
        f, t, period=dur,
        rib_amp=1.20 * env, chain_amp=1.25 * env,
        rib_bias_l=+16.0 * surge, rib_bias_r=+14.0 * surge,
        chain_bias=-22.0 * surge,
    )
    f.glow['maw_glow'] = clamp(0.09 * (1.0 - env) + 0.88 * surge)
    return f


# =============================================================================
# 16. SUMMON (1.20s) — Deceptive Sealed Tome Drop -> Mimic Jump-Scare Reveal!
# =============================================================================
def summon(t: float) -> Frame:
    f = Frame()
    dur = 1.20
    appear = ease(seg(t, 0.00, 0.22))
    drop = key(t, (0.00, 1.0), (0.42, 0.0), (0.58, -0.10), (0.92, 0.0), (1.20, 0.0))
    # Tightly sealed innocent book until 0.44s -> SUDDEN MIMIC BURST OPEN at 0.62s!
    jaw_v = key(t, (0.00, -1.04), (0.42, -1.00), (0.62, +0.86), (0.92, +0.08), (1.16, 0.0), (1.20, 0.0))
    reveal = bump(t, 0.44, 0.64, 1.02)

    end_live = ease(seg(t, 0.68, 1.20))
    living(f, 0.0, end_live, include_beats=False)
    apply_jaw_25d(f, jaw_v, gullet_pulse=0.8 * reveal)

    f.P.add(
        'tome_body',
        y=+148.0 * drop + 18.0 * reveal,
        r=-16.0 * drop - 6.5 * reveal,
        sx=-0.16 * max(0.0, drop) + 0.04 * reveal,
        sy=-0.16 * max(0.0, drop) + 0.05 * reveal,
        shx=-8.0 * drop,
    )

    if 0.48 < t < 0.94:
        u = seg(t, 0.48, 0.94)
        a = hold(t, 0.48, 0.56, 0.80, 0.94)
        apply_inner_page(f, 1, turn_u=u, alpha=a, flutter=0.9 * math.sin(u * TAU))
        apply_tongue(f, extend=0.65 * bump(t, 0.50, 0.68, 0.92), alpha=0.92 * bump(t, 0.50, 0.66, 0.92),
                     curl=0.75 * reveal, wave_phase=t * 16.0, wave_amp=0.35)
        set_slot_rgba(f, 'inner_page_2', 1.0, 1.0, 1.0, 0.0)
        set_slot_rgba(f, 'inner_page_3', 1.0, 1.0, 1.0, 0.0)
    else:
        hide_inner_pages(f)
        hide_tongue(f)

    hide_blades(f)
    act_env = 1.0 - end_live
    apply_appendages(
        f, t, period=dur,
        rib_amp=0.85 * act_env, chain_amp=0.95 * act_env,
        chain_bias=-24.0 * drop + 18.0 * reveal,
        clasp_jolt=1.0 * reveal,
    )
    f.glow['maw_glow'] = clamp(0.09 * end_live + 0.72 * reveal)
    f.tint = (1.0, 1.0, 1.0, appear)
    return f


# =============================================================================
# 17. REVIVE (1.00s) — Lid Twitch -> Dust-Shaking Reanimation Snarl!
# =============================================================================
def revive(t: float) -> Frame:
    f = Frame()
    dur = 1.00
    down = key(t, (0.00, 1.0), (0.24, 0.86), (0.64, 0.04), (0.84, -0.05), (1.00, 0.0))
    twitch = bump(t, 0.08, 0.16, 0.24)
    jaw_v = key(t, (0.00, -1.05), (0.16, -0.62), (0.26, -0.98), (0.64, +0.72), (0.92, +0.02), (1.00, 0.0))
    end_live = ease(seg(t, 0.56, 1.00))

    living(f, 0.0, end_live, include_beats=False)
    apply_jaw_25d(f, jaw_v, teeth_chatter=0.7 * twitch)

    shake = math.sin(TAU * 7.5 * t) * hold(t, 0.42, 0.52, 0.72, 0.84)
    f.P.add(
        'tome_body',
        x=+58.0 * down + 7.0 * shake,
        y=-154.0 * down,
        r=+26.0 * down + 4.5 * shake,
        shx=+8.0 * down + 5.0 * shake,
    )

    if 0.46 < t < 0.88:
        u = seg(t, 0.46, 0.88)
        apply_inner_page(f, 2, turn_u=u, alpha=hold(t, 0.46, 0.56, 0.76, 0.88), flutter=1.0 * shake)
        set_slot_rgba(f, 'inner_page_1', 1.0, 1.0, 1.0, 0.0)
        set_slot_rgba(f, 'inner_page_3', 1.0, 1.0, 1.0, 0.0)
    else:
        hide_inner_pages(f)

    hide_tongue(f)
    hide_blades(f)

    act_env = 1.0 - end_live
    apply_appendages(
        f, t, period=dur,
        rib_amp=(1.0 - max(0.0, down)) * act_env,
        chain_amp=(1.0 - max(0.0, down)) * act_env,
        chain_bias=+34.0 * down - 14.0 * shake,
        flatten=max(0.0, down),
    )
    f.glow['maw_glow'] = clamp(0.09 * end_live + 0.70 * bump(t, 0.36, 0.64, 0.94))
    return f


FUNCS = {name: globals()[name] for name in ANIMS}
