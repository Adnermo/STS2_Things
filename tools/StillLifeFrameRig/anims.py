"""Cinema-Grade 2.5D Shadowbox Spine 4.2 Animation Clips for ThingsStillLifeFrame (静物陪框).

Haunted Dutch Vanitas shadowbox overhaul — every single object breaks gravity, interacts with
its neighbors, exhibits tiered inverse 2.5D shadowbox parallax, rattles airborne when struck,
and tumbles into a chaotic downhill heap when shattered!

Exact clip contract & gameplay sync timestamps (ALL 8 preserved):
  1. idle_loop (2.40s, loop)              — Uncanny living baroque still-life: inverse canvas parallax,
                                            magically suspended pitcher bob, skull breathing & jaw yawn,
                                            stepped uncanny eye saccades + double-blink, staggered fruit rolls,
                                            3-bone S-curve airflow-drag flame, 3-bone bulbous paint drips.
  2. cast      (1.10s, hit @ 0.48s)       — GILDED_GLAZE / VARNISH_COAT: pitcher detaches & levitates up
                                            out of frame -> swoops forward-left pouring a 3-bone travelling
                                            S-wave ribbon of molten honey-gold varnish (peak @ 0.48s w/ 4f hold)
                                            while bottom gold drip SWELLS FAT -> cutoff flick & landing jostle!
  3. attack    (1.05s, hit @ 0.46s)       — ROTTEN_STILL_LIFE: skull inhales w/ jaw wide open, all 3 fruits
                                            squeeze/bulge loading juice, flame sucks left -> explosive whip-crack
                                            skull lunge past gold rim (scale 1.19x) blasting 2-bone fanning
                                            pigment_spit (4f hit-stop @ 0.46s), airborne fruit clatter, plum drip lash!
  4. hurt      (0.48s)                    — Genuine crockery shelf-rattle physics: sharp shx wood-rack distortion,
                                            every prop pops airborne at distinct heights/angles/landing times,
                                            skull jaw double-chatters, flame nearly snuffs then pops back!
  5. die       (0.95s)                    — Instant candle snuff-out + rising 3-bone matte-gouache candle_smoke,
                                            extinguished hollow sockets -> two-bounce corridor floor crash (@ 0.44s
                                            & 0.62s) -> FULL downhill gravity tumble spill inside the tilted frame!
  + Compatibility aliases:
    power_up (1.10s -> cast), summon (0.78s -> gallery assembly), revive (0.78s -> gallery assembly).

Sign convention (Spine 4.2 Y-up, facing LEFT toward player):
  +x = right (away), -x = left (toward player); +y = up, -y = down
  +r = CCW (top tilts LEFT; pitcher tips FORWARD-LEFT to pour; flame bends LEFT; hanging drips swing RIGHT)
  -r = CW  (top tilts RIGHT; pitcher rears BACK-RIGHT; flame bends RIGHT; hanging drips swing LEFT)
"""
from __future__ import annotations

import math
from rigutil import Frame, Pose, TAU, bump, clamp, ease, ease_in, ease_out, hold, key, kick, lerp, pkey, seg


def _set_rgba(f: Frame, slot: str, r: float, g: float, b: float, a: float) -> None:
    f.extra.setdefault('slot_rgba', {})[slot] = (clamp(r), clamp(g), clamp(b), clamp(a))


def _hide_vfx(f: Frame) -> None:
    _set_rgba(f, 'glaze_stream', 1.0, 1.0, 1.0, 0.0)
    _set_rgba(f, 'pigment_spit', 1.0, 1.0, 1.0, 0.0)
    _set_rgba(f, 'candle_smoke', 1.0, 1.0, 1.0, 0.0)


def _set_canvas_parallax(
    P: Pose,
    dx: float = 0.0,
    dy: float = 0.0,
    sx: float = 1.0,
    sy: float = 1.0,
    shx: float = 0.0,
    shy: float = 0.0,
) -> None:
    """Shift recessed `canvas_bg` strictly inside safe bezel margin (+34px tuck, >= 67px outer wall)."""
    P.add(
        'canvas_bg',
        x=clamp(dx, -17.0, 17.0),
        y=clamp(dy, -13.0, 13.0),
        sx=clamp(sx, 0.96, 1.04) - 1.0,
        sy=clamp(sy, 0.96, 1.04) - 1.0,
        shx=clamp(shx, -3.5, 3.5),
        shy=clamp(shy, -2.5, 2.5),
    )


def _set_jaw(
    P: Pose,
    r: float = 0.0,
    x: float = 0.0,
    y: float = 0.0,
    sx: float = 1.0,
    sy: float = 1.0,
    shx: float = 0.0,
) -> None:
    """Articulate seamless lower cheekbone/maxilla/teeth bone `skull_jaw` (+r drops jaw down-back open)."""
    P.add(
        'skull_jaw',
        r=clamp(r, -10.0, 17.0),
        x=clamp(x, -8.0, 8.0),
        y=clamp(y, -17.0, 6.0),
        sx=clamp(sx, 0.88, 1.14) - 1.0,
        sy=clamp(sy, 0.86, 1.24) - 1.0,
        shx=clamp(shx, -5.0, 5.0),
    )


def _set_eyes(
    P: Pose,
    dx: float = 0.0,
    dy: float = 0.0,
    sx: float = 1.0,
    sy: float = 1.0,
    r: float = 0.0,
) -> None:
    """Safely position & squint `skull_eyes` strictly inside both dark hollow eye sockets."""
    P.add(
        'skull_eyes',
        x=clamp(dx, -6.8, 5.2),
        y=clamp(dy, -6.5, 6.8),
        sx=clamp(sx, 0.72, 1.18) - 1.0,
        sy=clamp(sy, 0.14, 1.18) - 1.0,
        r=clamp(r, -8.0, 8.0),
    )


def _set_shadow(
    P: Pose,
    f: Frame,
    frame_dx: float = 0.0,
    frame_dy: float = 0.0,
    extra_sx: float = 0.0,
    extra_sy: float = 0.0,
    alpha: float = 1.0,
) -> None:
    """Anchor soft elliptical floor shadow on Spine y=0 reacting smoothly to floating frame height & drift."""
    alt_sx = clamp(-0.0014 * frame_dy, -0.18, 0.36)
    alt_sy = clamp(-0.0010 * frame_dy, -0.14, 0.24)
    alt_a = clamp((0.86 - 0.0010 * frame_dy) * alpha, 0.0, 1.0)
    P.add(
        'ground_shadow',
        x=frame_dx * 0.78,
        sx=clamp(alt_sx + extra_sx, -0.45, 0.72),
        sy=clamp(alt_sy + extra_sy, -0.40, 0.55),
    )
    _set_rgba(f, 'ground_shadow', 1.0, 1.0, 1.0, alt_a)


def _set_flame(
    P: Pose,
    r1: float = 0.0,
    r2: float = 0.0,
    r3: float = 0.0,
    sx: float = 1.0,
    sy: float = 1.0,
    mid_sx: float = 1.0,
    tip_sy: float = 1.0,
    shx: float = 0.0,
) -> None:
    """Drive 3-bone S-curve candle flame (`candle_flame -> flame_mid -> flame_tip`) with airflow lag."""
    P.add(
        'candle_flame',
        r=clamp(r1, -24.0, 24.0),
        sx=clamp(sx, 0.35, 1.35) - 1.0,
        sy=clamp(sy, 0.20, 1.48) - 1.0,
        shx=clamp(shx, -8.0, 8.0),
    )
    P.add('flame_mid', r=clamp(r2, -20.0, 20.0), sx=clamp(mid_sx, 0.65, 1.25) - 1.0)
    P.add('flame_tip', r=clamp(r3, -18.0, 18.0), sy=clamp(tip_sy, 0.65, 1.35) - 1.0)


def _set_drips(
    P: Pose,
    g_r1: float = 0.0,
    g_r2: float = 0.0,
    g_r3: float = 0.0,
    p_r1: float = 0.0,
    p_r2: float = 0.0,
    p_r3: float = 0.0,
    g1_sx: float = 1.0,
    g1_sy: float = 1.0,
    g2_sx: float = 1.0,
    g2_sy: float = 1.0,
    g3_sx: float = 1.0,
    g3_sy: float = 1.0,
    p1_sx: float = 1.0,
    p1_sy: float = 1.0,
    p2_sx: float = 1.0,
    p2_sy: float = 1.0,
    p3_sx: float = 1.0,
    p3_sy: float = 1.0,
) -> None:
    """Drive 3-bone viscous gold & plum hanging paint tails (thin neck + bulbous tip swell!)."""
    P.add('drip_gold_1', r=clamp(g_r1, -36.0, 36.0), sx=clamp(g1_sx, 0.62, 1.48) - 1.0, sy=clamp(g1_sy, 0.26, 1.32) - 1.0)
    P.add('drip_gold_2', r=clamp(g_r2, -24.0, 24.0), sx=clamp(g2_sx, 0.68, 1.36) - 1.0, sy=clamp(g2_sy, 0.36, 1.32) - 1.0)
    P.add('drip_gold_3', r=clamp(g_r3, -20.0, 20.0), sx=clamp(g3_sx, 0.72, 1.44) - 1.0, sy=clamp(g3_sy, 0.42, 1.38) - 1.0)
    P.add('drip_plum_1', r=clamp(p_r1, -36.0, 36.0), sx=clamp(p1_sx, 0.62, 1.48) - 1.0, sy=clamp(p1_sy, 0.24, 1.32) - 1.0)
    P.add('drip_plum_2', r=clamp(p_r2, -24.0, 24.0), sx=clamp(p2_sx, 0.68, 1.36) - 1.0, sy=clamp(p2_sy, 0.36, 1.32) - 1.0)
    P.add('drip_plum_3', r=clamp(p_r3, -20.0, 20.0), sx=clamp(p3_sx, 0.72, 1.44) - 1.0, sy=clamp(p3_sy, 0.42, 1.38) - 1.0)


def _parabola_hop(t: float, t0: float, t1: float, height: float) -> float:
    """Crisp physical gravity hop arc `4u(1-u) * height` over [t0, t1], 0 outside."""
    if t <= t0 or t >= t1:
        return 0.0
    u = (t - t0) / (t1 - t0)
    return 4.0 * u * (1.0 - u) * height


# -----------------------------------------------------------------------------
# 1. idle_loop (2.40s, loop) — Uncanny Living Baroque Still-Life
#    Every bone strictly identity at u=0 and u=1 -> 0.0000px loop & action continuity!
# -----------------------------------------------------------------------------
def idle_loop(t: float) -> Frame:
    f = Frame()
    _hide_vfx(f)
    u = (t / 2.40) % 1.0

    # Calm, slightly asymmetrical figure-8 levitation
    fr_dx = pkey(u, (0.00, 0.0), (0.19, -11.0), (0.43, -2.5), (0.67, 12.0), (0.87, 3.5), (1.00, 0.0))
    fr_dy = pkey(u, (0.00, 0.0), (0.16, 13.0), (0.40, -12.5), (0.62, 4.5), (0.79, 16.0), (0.92, 4.5), (1.00, 0.0))
    f.P.add('frame_root', x=fr_dx, y=fr_dy)
    _set_shadow(f.P, f, frame_dx=fr_dx, frame_dy=fr_dy)

    # Gentle 2.5D yaw & perspective shear (sx 0.986..1.014, shx/shy ±2.0 deg)
    fb_r = pkey(u, (0.00, 0.0), (0.24, 2.5), (0.50, -1.1), (0.74, -2.8), (0.91, 0.7), (1.00, 0.0))
    fb_shx = pkey(u, (0.00, 0.0), (0.26, 2.0), (0.52, -0.4), (0.74, -2.0), (1.00, 0.0))
    fb_shy = pkey(u, (0.00, 0.0), (0.21, -1.5), (0.53, 1.4), (0.82, -1.2), (1.00, 0.0))
    fb_yaw = pkey(u, (0.00, 0.0), (0.25, 0.013), (0.54, -0.013), (0.81, 0.011), (1.00, 0.0))
    f.P.add('frame_body', r=fb_r, sx=fb_yaw, sy=-fb_yaw * 0.65, shx=fb_shx, shy=fb_shy)

    # True recessed shadowbox inverse 2.5D parallax (±6px X, ±4px Y opposite frame drift & yaw!)
    _set_canvas_parallax(
        f.P,
        dx=clamp(-0.42 * fr_dx - 0.9 * fb_shx, -6.4, 6.4),
        dy=clamp(-0.26 * fr_dy, -4.2, 4.2),
        sx=1.0 - 0.35 * fb_yaw,
        shx=-0.45 * fb_shx,
        shy=-0.35 * fb_shy,
    )

    # Copper pitcher: magically suspended & bobbing (+0.4s / ~0.17u lag!) with pour-tease rock
    pt_y = pkey(u, (0.00, 0.0), (0.14, -4.5), (0.36, 13.5), (0.58, -5.0), (0.82, 11.0), (1.00, 0.0))
    pt_x = pkey(u, (0.00, 0.0), (0.34, -7.5), (0.62, 3.0), (0.84, 6.8), (1.00, 0.0))
    pt_r = pkey(u, (0.00, 0.0), (0.16, -4.2), (0.38, 8.2), (0.64, -7.0), (0.86, 4.5), (1.00, 0.0))
    pt_shx = pkey(u, (0.00, 0.0), (0.38, 1.8), (0.66, -1.8), (1.00, 0.0))
    f.P.add('pitcher', x=pt_x, y=pt_y, r=pt_r, shx=pt_shx)

    # Ivory skull: slow breathing (±3.2% squash/stretch), curious tilt + tiny head-nods, expressive jaw yawn!
    sk_br = 0.032 * math.sin(TAU * 2.0 * u)
    sk_x = pkey(u, (0.00, 0.0), (0.20, -8.5), (0.38, -7.0), (0.54, 6.0), (0.74, 4.2), (0.88, -3.5), (1.00, 0.0))
    sk_y = pkey(u, (0.00, 0.0), (0.17, 9.0), (0.26, 3.5), (0.34, 7.2), (0.52, -4.8), (0.72, 10.5), (1.00, 0.0))
    sk_r = pkey(u, (0.00, 0.0), (0.19, 6.2), (0.29, 2.2), (0.37, 5.2), (0.55, -5.4), (0.76, -2.8), (0.90, 2.0), (1.00, 0.0))
    f.P.add('skull', x=sk_x, y=sk_y, r=sk_r, sx=-sk_br * 0.75, sy=sk_br)

    # Subtle jaw breathing + uncanny silent mid-idle yawn around u=0.50..0.84
    jaw_yawn = bump(u, 0.50, 0.67, 0.84)
    jaw_br = 0.5 * (1.0 - math.cos(TAU * 2.0 * u)) * 0.48
    _set_jaw(
        f.P,
        r=6.8 * jaw_yawn + 1.4 * jaw_br,
        y=-7.6 * jaw_yawn - 1.5 * jaw_br,
        sy=1.0 + 0.09 * jaw_yawn + 0.02 * jaw_br,
    )

    # Amber skull_eyes: stepped uncanny saccades (heroes -> glance up-right at Portrait -> quick double-blink -> snap back!)
    eye_dx = pkey(
        u,
        (0.00, 0.0), (0.09, -0.4), (0.14, -6.5), (0.35, -6.2),   # watch heroes steadily
        (0.41, 4.8), (0.57, 4.5),                                # quick glance up-right toward Portrait partner
        (0.70, 3.8), (0.76, -6.2), (0.88, -5.8),                 # snap back at heroes after double-blink!
        (0.95, -0.4), (1.00, 0.0),
    )
    eye_dy = pkey(
        u,
        (0.00, 0.0), (0.14, 0.8), (0.35, 0.6),
        (0.41, 5.4), (0.57, 5.0),
        (0.70, 2.2), (0.76, 0.6), (0.89, 0.5),
        (1.00, 0.0),
    )
    blink1 = bump(u, 0.575, 0.602, 0.630)
    blink2 = bump(u, 0.642, 0.668, 0.695)
    blink = max(blink1, blink2)
    squint = pkey(u, (0.00, 0.0), (0.14, -0.14), (0.35, -0.12), (0.42, 0.08), (0.56, 0.06), (0.77, -0.16), (0.90, -0.10), (1.00, 0.0))
    eye_sy = clamp(1.0 + squint - 0.84 * blink, 0.14, 1.15)
    _set_eyes(f.P, dx=eye_dx, dy=eye_dy, sx=1.0 + 0.08 * blink, sy=eye_sy)

    # Three fruits: gently settle & pulse-roll at DISTINCT staggered phases (NOT welded still!)
    fl_p = bump(u, 0.06, 0.24, 0.44) - 0.65 * bump(u, 0.54, 0.72, 0.92)
    f.P.add(
        'fruit_left',
        x=-4.4 * fl_p,
        y=pkey(u, (0.00, 0.0), (0.20, 6.5), (0.44, -2.2), (0.72, 4.4), (1.00, 0.0)),
        r=pkey(u, (0.00, 0.0), (0.22, 6.2), (0.48, -2.0), (0.74, -5.2), (1.00, 0.0)),
        sx=-0.032 * fl_p,
        sy=0.034 * fl_p,
    )
    pr_p = bump(u, 0.26, 0.46, 0.66) - 0.60 * bump(u, 0.72, 0.86, 0.98)
    f.P.add(
        'pear',
        x=4.6 * pr_p,
        y=pkey(u, (0.00, 0.0), (0.18, -2.0), (0.44, 7.2), (0.68, -2.4), (0.86, 4.8), (1.00, 0.0)),
        r=pkey(u, (0.00, 0.0), (0.20, -2.8), (0.46, -6.8), (0.74, 5.2), (1.00, 0.0)),
        sx=0.034 * pr_p,
        sy=-0.032 * pr_p,
    )
    fr_p = bump(u, 0.48, 0.68, 0.88) - 0.60 * bump(u, 0.10, 0.28, 0.46)
    f.P.add(
        'fruit_right',
        x=-3.8 * fr_p,
        y=pkey(u, (0.00, 0.0), (0.28, 4.8), (0.52, -2.4), (0.70, 6.8), (1.00, 0.0)),
        r=pkey(u, (0.00, 0.0), (0.28, 5.0), (0.54, -2.6), (0.72, -6.2), (1.00, 0.0)),
        sx=-0.030 * fr_p,
        sy=0.032 * fr_p,
    )

    # Wax candle + 3-bone S-curve flame bending OPPOSITE frame horizontal velocity!
    # Frame moves LEFT (u=0..0.19) -> flame bends RIGHT (-r); RIGHT (0.20..0.67) -> LEFT (+r); LEFT (0.68..1.0) -> RIGHT (-r)
    f.P.add('candle', r=pkey(u, (0.00, 0.0), (0.26, -1.8), (0.74, 1.9), (1.00, 0.0)))
    fl_r1 = pkey(u, (0.00, 0.0), (0.11, -11.5), (0.24, 5.0), (0.46, 13.0), (0.61, 8.0), (0.77, -13.5), (0.90, -5.5), (1.00, 0.0))
    fl_r2 = pkey(u, (0.00, 0.0), (0.15, -9.5), (0.29, 6.5), (0.51, 11.5), (0.66, 5.5), (0.82, -12.0), (0.93, -4.0), (1.00, 0.0))
    fl_r3 = pkey(u, (0.00, 0.0), (0.19, -8.0), (0.34, 7.5), (0.56, 10.5), (0.71, 3.5), (0.86, -10.5), (0.96, -2.5), (1.00, 0.0))
    fl_flick = 0.085 * math.sin(TAU * 3.0 * u) + 0.052 * math.sin(TAU * 5.0 * u)
    fl_draft = 0.115 * bump(u, 0.50, 0.72, 0.92)
    _set_flame(
        f.P,
        r1=fl_r1,
        r2=fl_r2 + 2.6 * math.sin(TAU * 4.0 * u),
        r3=fl_r3 - 3.2 * math.sin(TAU * 6.0 * u),
        sx=1.0 - 0.52 * fl_flick - 0.35 * fl_draft,
        sy=1.0 + fl_flick + fl_draft,
        mid_sx=1.0 - 0.04 * math.sin(TAU * 5.0 * u),
        tip_sy=1.0 + 0.08 * math.sin(TAU * 4.0 * u),
    )

    # 3-bone viscous bottom paint drips: staggered pendulum lag + slow neck-thin & bulbous tip recoil!
    g_r1 = pkey(u, (0.00, 0.0), (0.17, 9.5), (0.47, -8.5), (0.75, -11.5), (0.91, 4.0), (1.00, 0.0))
    g_r2 = pkey(u, (0.00, 0.0), (0.23, 11.0), (0.53, -9.5), (0.81, -13.0), (0.95, 3.0), (1.00, 0.0))
    g_r3 = pkey(u, (0.00, 0.0), (0.29, 9.5), (0.59, -8.5), (0.87, -11.0), (0.97, 2.0), (1.00, 0.0))
    p_r1 = pkey(u, (0.00, 0.0), (0.22, 11.0), (0.52, -9.5), (0.80, -13.0), (0.94, 4.2), (1.00, 0.0))
    p_r2 = pkey(u, (0.00, 0.0), (0.28, 12.5), (0.58, -10.5), (0.86, -14.0), (0.96, 3.2), (1.00, 0.0))
    p_r3 = pkey(u, (0.00, 0.0), (0.34, 10.5), (0.64, -9.5), (0.90, -12.0), (0.98, 2.2), (1.00, 0.0))
    g_ooze = math.sin(TAU * 2.0 * u)
    p_ooze = -math.sin(TAU * 2.0 * u)
    _set_drips(
        f.P,
        g_r1, g_r2, g_r3, p_r1, p_r2, p_r3,
        g1_sy=1.0 + 0.045 * g_ooze,
        g2_sx=1.0 - 0.055 * g_ooze, g2_sy=1.0 + 0.075 * g_ooze,
        g3_sx=1.0 + 0.085 * g_ooze, g3_sy=1.0 + 0.070 * g_ooze,
        p1_sy=1.0 + 0.040 * p_ooze,
        p2_sx=1.0 - 0.050 * p_ooze, p2_sy=1.0 + 0.070 * p_ooze,
        p3_sx=1.0 + 0.080 * p_ooze, p3_sy=1.0 + 0.065 * p_ooze,
    )

    f.glow['eye_glow'] = clamp((0.34 + 0.18 * bump(u, 0.14, 0.28, 0.48)) * (1.0 - 0.78 * blink))
    f.glow['flame_glow'] = clamp(0.46 + 0.15 * math.sin(TAU * 3.0 * u) + 0.22 * bump(u, 0.50, 0.72, 0.92))
    return f


# -----------------------------------------------------------------------------
# 2. cast (1.10s, event `hit` @ 0.48s) — GILDED_GLAZE / VARNISH_COAT
#    0.00..0.28s: Pitcher detaches & levitates dramatically UP-RIGHT rearing back!
#    0.28..0.56s: Pitcher swoops forward-left & tips sharply (+44 deg CCW), 3-bone glaze_stream shoots
#                 downward in a real travelling S-wave (reaching bottom rim @ 0.48s w/ 4f pulse-hold!)
#                 while bottom paint_drip_gold SWELLS FAT as varnish pours through the painting!
#    0.58..1.10s: Crisp cutoff flick shearing ribbon -> pitcher drops back @ 0.84s sending a shock-jostle
#                 hop through fruit_right, skull, pear & fruit_left -> seamless settle!
# -----------------------------------------------------------------------------
def cast(t: float) -> Frame:
    f = Frame()
    D = 1.10
    _set_rgba(f, 'pigment_spit', 1.0, 1.0, 1.0, 0.0)
    _set_rgba(f, 'candle_smoke', 1.0, 1.0, 1.0, 0.0)

    # Frame pitches gently back-right during wind-up, settles cleanly with subtle landing thud @ 0.84s
    thud = kick(t, 0.84, freq=7.5, damp=12.5) * hold(t, 0.83, 0.845, 0.94, 1.06)
    fr_dx = key(t, (0.00, 0.0), (0.24, 18.0), (0.48, 22.0), (0.68, 16.0), (0.86, -3.0), (1.06, 0.0), (D, 0.0))
    fr_dy = key(t, (0.00, 0.0), (0.24, 22.0), (0.48, 28.0), (0.70, 18.0), (0.85, -7.0), (0.98, 2.5), (1.08, 0.0), (D, 0.0)) - 3.5 * thud
    f.P.add('frame_root', x=fr_dx, y=fr_dy)
    _set_shadow(f.P, f, frame_dx=fr_dx, frame_dy=fr_dy)

    fb_r = key(t, (0.00, 0.0), (0.26, -7.2), (0.48, -6.4), (0.66, -4.8), (0.86, 2.2), (1.06, 0.0), (D, 0.0)) - 1.4 * thud
    fb_shx = key(t, (0.00, 0.0), (0.26, -3.4), (0.48, -2.6), (0.68, -1.8), (0.88, 1.2), (1.06, 0.0), (D, 0.0))
    fb_shy = key(t, (0.00, 0.0), (0.26, 2.0), (0.50, 1.6), (0.84, -0.6), (1.06, 0.0), (D, 0.0))
    fb_yaw = key(t, (0.00, 0.0), (0.26, -0.024), (0.50, -0.018), (0.86, 0.010), (1.06, 0.0), (D, 0.0))
    f.P.add('frame_body', r=fb_r, sx=fb_yaw, sy=-fb_yaw * 0.55, shx=fb_shx, shy=fb_shy)

    # Strong inverse shadowbox parallax as frame leans open!
    _set_canvas_parallax(
        f.P,
        dx=key(t, (0.00, 0.0), (0.26, -13.0), (0.50, -14.5), (0.84, 3.0), (1.06, 0.0), (D, 0.0)),
        dy=key(t, (0.00, 0.0), (0.26, -7.5), (0.50, -9.0), (0.86, 3.0), (1.06, 0.0), (D, 0.0)),
        shx=-0.5 * fb_shx,
        shy=-0.4 * fb_shy,
    )

    # Copper Pitcher: DETACHES & LEVITATES UP-RIGHT (0..0.28s, rearing back -24 deg CW, scale 1.09x!)
    # -> SWOOPS FORWARD-LEFT & TIPS SHARPLY (+44 deg CCW @ 0.48s, 4f golden pulse-hold 0.48..0.56s!)
    # -> Crisp cutoff flick (-11 deg CW @ 0.72s) -> Drops back onto perch @ 0.84s w/ metallic bounce!
    pour_vib = math.sin(TAU * 5.2 * t) * hold(t, 0.42, 0.48, 0.58, 0.66)
    pt_x = key(
        t,
        (0.00, 0.0), (0.14, 18.0), (0.26, 26.0),        # levitate up-right rear-back!
        (0.39, -6.0), (0.48, -12.0), (0.56, -14.0),     # swoop right over skull front-left + 4f hold!
        (0.64, -10.0), (0.74, 10.0), (0.84, 0.0),       # cutoff flick -> drop home @ 0.84s!
        (0.92, 2.5), (1.06, 0.0), (D, 0.0),
    )
    pt_y = key(
        t,
        (0.00, 0.0), (0.14, 40.0), (0.26, 62.0),        # soars cleanly above skull & handle rim!
        (0.40, 80.0), (0.48, 78.0), (0.56, 76.0),       # hovering pour crest!
        (0.65, 66.0), (0.74, 48.0), (0.84, -5.0),       # crisp drop landing thud!
        (0.90, 9.0), (0.98, -1.5), (1.07, 0.0), (D, 0.0),
    )
    pt_r = key(
        t,
        (0.00, 0.0), (0.14, -18.0), (0.26, -24.0),      # CW rear-back anticipation!
        (0.38, 22.0), (0.47, 42.0), (0.48, 44.0),       # sharp CCW pour tip!
        (0.56, 43.0), (0.63, 39.0),                     # golden pulse-hold!
        (0.73, -12.0), (0.84, 5.0), (0.92, -3.5),       # cutoff flick & metallic clang settle!
        (1.06, 0.0), (D, 0.0),
    ) + 2.2 * pour_vib
    pt_sc = key(
        t, (0.00, 1.0), (0.26, 1.095), (0.48, 1.085), (0.58, 1.075),
        (0.74, 1.04), (0.84, 0.965), (0.92, 1.015), (1.06, 1.0), (D, 1.0),
    )
    pt_sq = bump(t, 0.81, 0.85, 0.93) * 0.055
    f.P.add(
        'pitcher',
        x=pt_x, y=pt_y, r=pt_r,
        sx=(pt_sc - 1.0) + pt_sq,
        sy=(pt_sc - 1.0) - pt_sq,
        shx=key(t, (0.00, 0.0), (0.26, -2.5), (0.48, 3.2), (0.74, -2.0), (0.94, 0.0), (D, 0.0)),
    )

    # 3-bone liquid flowing `glaze_stream` (`glaze_root -> glaze_mid -> glaze_tip`):
    # Non-compounding per-bone sy so ribbon lands right on bottom gold rail directly over `paint_drip_gold`!
    # Sequential chute extension (root @ 0.34 -> mid @ 0.39 -> tip reaches bottom rim @ 0.48s!)
    gl_a = hold(t, 0.33, 0.38, 0.65, 0.74)
    if gl_a > 0.001:
        ext_root = key(t, (0.33, 0.24), (0.41, 0.94), (0.48, 0.99), (0.56, 1.00), (0.64, 0.94), (0.74, 0.26))
        ext_mid  = key(t, (0.33, 0.20), (0.38, 0.38), (0.45, 0.96), (0.48, 1.00), (0.58, 0.98), (0.66, 0.86), (0.74, 0.34))
        ext_tip  = key(t, (0.33, 0.20), (0.41, 0.32), (0.48, 0.98), (0.56, 1.02), (0.65, 0.90), (0.74, 0.38))
        wave_env = hold(t, 0.35, 0.43, 0.63, 0.73)
        w1 = math.sin(TAU * 4.8 * t) * wave_env
        w2 = math.sin(TAU * 4.8 * t - 1.35) * wave_env
        w3 = math.sin(TAU * 4.8 * t - 2.70) * wave_env
        thick_pulse = bump(t, 0.45, 0.51, 0.60) * 0.18
        pinch = ease(seg(t, 0.61, 0.74))
        # Aim cleanly past skull's left brow right down onto the bottom gold lip above `paint_drip_gold`!
        gl_r_base = -0.96 * pt_r + 16.5 + 6.5 * w1
        f.P.add(
            'glaze_root',
            x=-1.0, y=3.0,
            r=gl_r_base,
            sx=clamp((0.92 + thick_pulse + 0.11 * w1) * (1.0 - 0.54 * pinch), 0.35, 1.38) - 1.0,
            sy=clamp(ext_root, 0.18, 1.15) - 1.0,
        )
        f.P.add(
            'glaze_mid',
            r=clamp(14.5 * w2, -17.0, 17.0),
            sx=clamp(0.98 + 0.5 * thick_pulse + 0.12 * w2 - 0.25 * pinch, 0.45, 1.32) - 1.0,
            sy=clamp(ext_mid, 0.18, 1.12) - 1.0,
        )
        f.P.add(
            'glaze_tip',
            r=clamp(15.5 * w3, -17.0, 17.0),
            sx=clamp(1.02 + 0.14 * w3, 0.55, 1.34) - 1.0,
            sy=clamp(ext_tip, 0.18, 1.12) - 1.0,
        )
    _set_rgba(f, 'glaze_stream', 1.0, 0.99, 0.95, gl_a * 0.98)

    # Skull tips cranium UP-RIGHT admiring pitcher (r -14 deg CW!), jaw slightly open in reverence,
    # shifts slightly right (+10px) so golden ribbon cascades dramatically past its snout keeping eyes clear!
    sk_jost = _parabola_hop(t, 0.85, 0.99, 8.0)
    sk_x = key(t, (0.00, 0.0), (0.26, 6.0), (0.48, 12.0), (0.68, 8.0), (0.86, -4.0), (1.06, 0.0), (D, 0.0))
    sk_y = key(t, (0.00, 0.0), (0.26, -6.0), (0.48, -10.0), (0.68, -6.0), (0.84, -3.0), (1.06, 0.0), (D, 0.0)) + sk_jost
    sk_r = key(t, (0.00, 0.0), (0.26, -14.0), (0.48, -15.5), (0.68, -11.0), (0.88, 4.5), (1.06, 0.0), (D, 0.0))
    f.P.add('skull', x=sk_x, y=sk_y, r=sk_r)
    jaw_awe = hold(t, 0.14, 0.30, 0.60, 0.80)
    _set_jaw(f.P, r=7.5 * jaw_awe, y=-7.5 * jaw_awe + 1.5 * bump(t, 0.84, 0.88, 0.94), sy=1.0 + 0.08 * jaw_awe)

    eye_dx = key(t, (0.00, 0.0), (0.24, 5.0), (0.48, 1.8), (0.64, -4.6), (0.92, 0.0), (D, 0.0))
    eye_dy = key(t, (0.00, 0.0), (0.24, 6.4), (0.48, 4.8), (0.66, -1.8), (0.94, 0.0), (D, 0.0))
    eye_sy = key(t, (0.00, 1.0), (0.28, 1.15), (0.50, 1.17), (0.85, 0.88), (1.04, 1.0), (D, 1.0))
    _set_eyes(f.P, dx=eye_dx, dy=eye_dy, sy=eye_sy)

    # Fruits squash gently under arcane updraft (0.12..0.34s), then get SHOCK-JOSTLED when pitcher lands @ 0.84s!
    updraft_sq = bump(t, 0.06, 0.24, 0.42)
    hop_fr = _parabola_hop(t, 0.83, 0.96, 9.5) + _parabola_hop(t, 0.96, 1.04, 2.5)
    hop_pr = _parabola_hop(t, 0.86, 0.99, 8.0) + _parabola_hop(t, 0.99, 1.06, 2.0)
    hop_fl = _parabola_hop(t, 0.88, 1.01, 6.5)

    f.P.add(
        'fruit_left',
        x=key(t, (0.00, 0.0), (0.28, 4.0), (0.54, -4.0), (0.90, -3.5), (1.06, 0.0), (D, 0.0)),
        y=-4.0 * updraft_sq + 4.5 * hold(t, 0.34, 0.48, 0.62, 0.78) + hop_fl,
        r=key(t, (0.00, 0.0), (0.26, -5.0), (0.54, 4.5), (0.92, 8.0), (1.06, 0.0), (D, 0.0)),
        sx=0.075 * updraft_sq, sy=-0.075 * updraft_sq,
    )
    f.P.add(
        'pear',
        x=key(t, (0.00, 0.0), (0.28, 5.0), (0.54, -3.0), (0.90, -4.5), (1.06, 0.0), (D, 0.0)),
        y=-4.5 * updraft_sq + 5.5 * hold(t, 0.36, 0.50, 0.64, 0.80) + hop_pr,
        r=key(t, (0.00, 0.0), (0.28, -7.0), (0.56, 3.5), (0.91, -9.5), (1.06, 0.0), (D, 0.0)),
        sx=0.085 * updraft_sq, sy=-0.085 * updraft_sq,
    )
    f.P.add(
        'fruit_right',
        x=key(t, (0.00, 0.0), (0.28, 4.0), (0.54, -2.5), (0.89, -5.0), (1.06, 0.0), (D, 0.0)),
        y=-4.0 * updraft_sq + 4.0 * hold(t, 0.38, 0.52, 0.64, 0.79) + hop_fr,
        r=key(t, (0.00, 0.0), (0.26, -6.0), (0.54, 4.0), (0.89, 10.5), (1.06, 0.0), (D, 0.0)),
        sx=0.080 * updraft_sq, sy=-0.080 * updraft_sq,
    )

    # Candle flame stretches tall & bright golden (sy 1.38!) during arcane lift & pour, hops on thud!
    f.P.add('candle', r=key(t, (0.00, 0.0), (0.28, 4.5), (0.68, 3.0), (0.88, -5.5), (1.06, 0.0), (D, 0.0)))
    fl_flare = hold(t, 0.14, 0.32, 0.64, 0.86)
    fl_r1 = key(t, (0.00, 0.0), (0.20, 14.0), (0.48, 10.5), (0.72, -11.0), (0.89, -15.0), (1.06, 0.0), (D, 0.0))
    fl_r2 = key(t, (0.00, 0.0), (0.25, 11.0), (0.53, 8.5), (0.77, -10.0), (0.93, -12.0), (1.06, 0.0), (D, 0.0))
    fl_r3 = key(t, (0.00, 0.0), (0.30, 9.5), (0.58, 7.5), (0.81, -9.0), (0.97, -10.0), (1.06, 0.0), (D, 0.0))
    _set_flame(
        f.P,
        r1=fl_r1,
        r2=fl_r2 + 3.0 * pour_vib,
        r3=fl_r3 - 3.5 * pour_vib,
        sx=1.0 - 0.16 * fl_flare,
        sy=1.0 + 0.38 * fl_flare + 0.06 * pour_vib,
        tip_sy=1.0 + 0.16 * fl_flare,
    )

    # Bottom `paint_drip_gold` SWELLS FAT (0.42..0.82s) oozing downward as varnish pours through the painting!
    gold_swell = hold(t, 0.42, 0.54, 0.72, 0.94)
    gold_recoil = bump(t, 0.84, 0.94, 1.06)
    g_r1 = key(t, (0.00, 0.0), (0.22, -12.0), (0.50, 7.0), (0.82, 13.0), (0.95, -5.0), (1.08, 0.0), (D, 0.0))
    g_r2 = key(t, (0.00, 0.0), (0.27, -13.0), (0.56, 9.0), (0.87, 14.0), (0.99, -4.0), (1.08, 0.0), (D, 0.0))
    g_r3 = key(t, (0.00, 0.0), (0.32, -11.0), (0.61, 8.0), (0.91, 12.0), (1.03, -3.0), (1.08, 0.0), (D, 0.0))
    p_r1 = key(t, (0.00, 0.0), (0.24, -13.0), (0.54, 8.5), (0.84, 12.0), (1.08, 0.0), (D, 0.0))
    p_r2 = key(t, (0.00, 0.0), (0.29, -14.0), (0.60, 10.5), (0.89, 13.0), (1.08, 0.0), (D, 0.0))
    p_r3 = key(t, (0.00, 0.0), (0.34, -12.0), (0.65, 9.0), (0.93, 11.0), (1.08, 0.0), (D, 0.0))
    _set_drips(
        f.P,
        g_r1, g_r2, g_r3, p_r1, p_r2, p_r3,
        g1_sx=1.0 + 0.18 * gold_swell, g1_sy=1.0 + 0.11 * gold_swell - 0.04 * gold_recoil,
        g2_sx=1.0 + 0.06 * gold_swell, g2_sy=1.0 + 0.15 * gold_swell - 0.05 * gold_recoil,
        g3_sx=1.0 + 0.36 * gold_swell + 0.08 * gold_recoil, g3_sy=1.0 + 0.18 * gold_swell - 0.06 * gold_recoil,
        p1_sy=1.0 + 0.06 * fl_flare,
    )

    f.glow['eye_glow'] = clamp(0.34 + 0.48 * fl_flare)
    f.glow['flame_glow'] = clamp(0.46 + 0.52 * fl_flare)
    return f


# -----------------------------------------------------------------------------
# 3. attack (1.05s, event `hit` @ 0.46s) — ROTTEN_STILL_LIFE
#    0.00..0.31s: Frame cocks far back-right, skull reels back-up inhaling w/ skull_jaw WIDE OPEN,
#                 all 3 fruits SQUEEZE/BULGE loading juice, flame sucks sharply LEFT toward skull!
#    0.31..0.52s: WHIP-CRACK LUNGE right past gold frame (x -58px, scale 1.19x!), 2-bone fanning
#                 pigment_spit blast + crisp 4-frame recoil hit-stop (0.46..0.52s)!
#                 Pitcher recoils, all 3 fruits hop airborne sequentially, flame blows FLAT RIGHT,
#                 paint_drip_plum swells & lashes!
#    0.52..1.05s: Double clatter-nod snap-back, jaw click shut, playful flame double-flicker!
# -----------------------------------------------------------------------------
def attack(t: float) -> Frame:
    f = Frame()
    D = 1.05
    _set_rgba(f, 'glaze_stream', 1.0, 1.0, 1.0, 0.0)
    _set_rgba(f, 'candle_smoke', 1.0, 1.0, 1.0, 0.0)

    trem = math.sin(TAU * 20.0 * t) * hold(t, 0.21, 0.25, 0.30, 0.33)
    hit_k = kick(t, 0.46, freq=12.0, damp=14.0) * hold(t, 0.45, 0.465, 0.58, 0.72)

    # Frame cocks back-right -> whips forward-left -> 4f hit-stop (0.46..0.527s) -> settle
    fr_dx = key(
        t, (0.00, 0.0), (0.16, 22.0), (0.28, 34.0), (0.32, 35.0),
        (0.44, -56.0), (0.46, -60.0), (0.525, -58.0),
        (0.72, -10.0), (0.87, 7.5), (1.03, 0.0), (D, 0.0),
    ) + 2.2 * trem + 5.0 * hit_k
    fr_dy = key(
        t, (0.00, 0.0), (0.18, 14.0), (0.31, 18.0),
        (0.42, 4.0), (0.46, -14.0), (0.525, -13.0),
        (0.70, 11.0), (0.94, 0.0), (D, 0.0),
    ) - 3.0 * hit_k
    f.P.add('frame_root', x=fr_dx, y=fr_dy)
    _set_shadow(f.P, f, frame_dx=fr_dx, frame_dy=fr_dy)

    fb_r = key(
        t, (0.00, 0.0), (0.26, -11.0), (0.31, -11.5),
        (0.44, 12.5), (0.46, 13.8), (0.525, 13.2),
        (0.76, -4.4), (0.91, 1.6), (1.03, 0.0), (D, 0.0),
    ) + 1.4 * trem + 2.8 * hit_k
    fb_shx = key(
        t, (0.00, 0.0), (0.30, -4.6), (0.46, 5.2), (0.525, 4.9),
        (0.78, -1.8), (1.03, 0.0), (D, 0.0),
    )
    fb_shy = key(t, (0.00, 0.0), (0.30, 2.2), (0.46, -2.0), (0.525, -1.8), (0.82, 0.6), (1.03, 0.0), (D, 0.0))
    fb_yaw = key(t, (0.00, 0.0), (0.30, -0.052), (0.46, 0.048), (0.525, 0.044), (0.78, -0.016), (1.02, 0.0), (D, 0.0))
    f.P.add('frame_body', r=fb_r, sx=fb_yaw, sy=-fb_yaw * 0.72, shx=fb_shx, shy=fb_shy)

    # Strong 2.5D shadowbox inverse parallax accentuates skull leaping out past the bezel!
    _set_canvas_parallax(
        f.P,
        dx=key(t, (0.00, 0.0), (0.30, -15.5), (0.46, 15.5), (0.525, 14.5), (0.80, -4.0), (1.02, 0.0), (D, 0.0)),
        dy=key(t, (0.00, 0.0), (0.30, -7.5), (0.46, 7.0), (0.525, 6.5), (0.84, -2.0), (1.02, 0.0), (D, 0.0)),
        shx=-0.5 * fb_shx,
        shy=-0.4 * fb_shy,
    )

    # Skull: reels back-right & RISES (+28, +22, -16 deg CW) inhaling ->
    # ROCKETS FORWARD-LEFT RIGHT PAST THE GOLD FRAME (-58, -6, +20 deg CCW, SCALE 1.19x!)
    # -> 4f hit-stop (0.46..0.525s) -> snap back w/ double clatter-nod!
    sk_x = key(
        t, (0.00, 0.0), (0.18, 20.0), (0.29, 28.0), (0.32, 29.0),
        (0.43, -52.0), (0.46, -58.0), (0.525, -56.0),
        (0.69, 6.0), (0.78, -7.0), (0.88, 4.0), (1.02, 0.0), (D, 0.0),
    ) + 3.5 * hit_k
    sk_y = key(
        t, (0.00, 0.0), (0.18, 16.0), (0.30, 22.0),
        (0.41, 8.0), (0.46, -6.0), (0.525, -5.5),
        (0.68, 7.0), (0.76, -4.0), (0.86, 5.0), (1.02, 0.0), (D, 0.0),
    )
    sk_r = key(
        t, (0.00, 0.0), (0.28, -16.0), (0.32, -16.5),
        (0.44, 18.5), (0.46, 20.5), (0.525, 19.5),
        (0.68, -8.5), (0.77, 6.5), (0.87, -3.2), (1.02, 0.0), (D, 0.0),
    ) + 2.0 * trem + 3.8 * hit_k
    sk_scale = key(
        t, (0.00, 1.0), (0.30, 0.94), (0.44, 1.17), (0.46, 1.19), (0.525, 1.18),
        (0.70, 0.98), (0.86, 1.015), (1.02, 1.0), (D, 1.0),
    )
    sk_str = key(t, (0.00, 0.0), (0.30, -0.04), (0.44, 0.065), (0.525, 0.055), (0.72, -0.02), (1.02, 0.0), (D, 0.0))
    f.P.add('skull', x=sk_x, y=sk_y, r=sk_r, sx=(sk_scale - 1.0) + sk_str, sy=(sk_scale - 1.0) - sk_str * 0.55)

    # Skull jaw: OPENS WIDE inhaling (0.10..0.32s) -> MAX GAPE on spit blast (0.43..0.53s) -> crisp CLICK SHUT @ 0.60s!
    jaw_r = key(
        t, (0.00, 0.0), (0.16, 11.0), (0.30, 14.5), (0.38, 10.0),
        (0.45, 16.5), (0.525, 16.0), (0.60, -4.5), (0.68, 3.5), (0.76, -1.5), (0.94, 0.0), (D, 0.0),
    )
    jaw_y = key(
        t, (0.00, 0.0), (0.16, -10.5), (0.30, -14.0), (0.38, -9.0),
        (0.45, -16.0), (0.525, -15.5), (0.60, 3.0), (0.68, -2.5), (0.94, 0.0), (D, 0.0),
    )
    jaw_sy = key(
        t, (0.00, 1.0), (0.30, 1.19), (0.45, 1.22), (0.525, 1.21), (0.60, 0.92), (0.72, 1.02), (0.96, 1.0), (D, 1.0),
    )
    jaw_sx = key(
        t, (0.00, 1.0), (0.30, 0.93), (0.46, 1.06), (0.60, 1.04), (0.96, 1.0), (D, 1.0),
    )
    _set_jaw(f.P, r=jaw_r, y=jaw_y, sx=jaw_sx, sy=jaw_sy)

    # Eyes narrow furious & blazing!
    eye_dx = key(t, (0.00, 0.0), (0.18, -6.6), (0.56, -6.6), (0.86, 0.0), (D, 0.0))
    eye_dy = key(t, (0.00, 0.0), (0.24, -2.8), (0.46, -1.8), (0.86, 0.0), (D, 0.0))
    eye_sy = key(t, (0.00, 1.0), (0.22, 0.38), (0.32, 0.34), (0.46, 0.32), (0.54, 0.38), (0.76, 1.08), (1.00, 1.0), (D, 1.0))
    eye_w = 1.0 + 0.12 * hold(t, 0.14, 0.28, 0.56, 0.82)
    _set_eyes(f.P, dx=eye_dx, dy=eye_dy, sx=eye_w, sy=eye_sy)

    # 2-bone explosive spreading `pigment_spit` (`spit_base -> spit_fan`) blasting out of the gaping snout!
    sp_a = hold(t, 0.41, 0.445, 0.53, 0.64)
    if sp_a > 0.001:
        sp_u = seg(t, 0.41, 0.64)
        sp_eo = ease_out(sp_u)
        f.P.add(
            'spit_base',
            x=-4.0 - 44.0 * sp_eo,
            y=-5.0 - 7.0 * (sp_u ** 1.3),
            r=-10.0 + 8.0 * sp_u,
            sx=clamp(0.58 + 0.72 * sp_eo, 0.35, 1.38) - 1.0,
            sy=clamp(0.66 + 0.46 * sp_eo, 0.35, 1.28) - 1.0,
        )
        f.P.add(
            'spit_fan',
            x=-4.0 - 38.0 * (sp_eo ** 0.85),
            y=-14.0 * (sp_u ** 1.5),
            r=11.0 * sp_u,
            sx=clamp(0.48 + 0.84 * sp_eo, 0.35, 1.44) - 1.0,
            sy=clamp(0.46 + 0.98 * sp_eo, 0.35, 1.52) - 1.0,
        )
    _set_rgba(f, 'pigment_spit', 1.0, 1.0, 1.0, sp_a * 0.98)

    # Pitcher recoils & rattles BACKWARD away from the blast, then clangs forward & settles!
    pt_x = key(t, (0.00, 0.0), (0.30, 10.0), (0.48, 22.0), (0.58, 16.0), (0.76, -8.0), (0.90, 4.0), (1.03, 0.0), (D, 0.0))
    pt_y = key(t, (0.00, 0.0), (0.30, -5.0), (0.49, 26.0), (0.64, -6.0), (0.74, 10.0), (0.94, 0.0), (D, 0.0))
    pt_r = key(t, (0.00, 0.0), (0.30, -10.0), (0.48, -22.0), (0.62, 13.0), (0.78, -6.0), (1.03, 0.0), (D, 0.0)) - 4.0 * hit_k
    f.P.add('pitcher', x=pt_x, y=pt_y, r=pt_r)

    # ALL 3 FRUITS visibly SQUEEZE/BULGE during inhale (loading rotten crimson juice!),
    # then HOP/TUMBLE AIRBORNE (+22..29px) & clatter down SEQUENTIALLY on the spit blast!
    sq_fl = key(t, (0.00, 0.0), (0.16, 0.22), (0.28, -0.17), (0.36, 0.0), (0.65, 0.11), (0.78, 0.0), (D, 0.0))
    sq_pr = key(t, (0.00, 0.0), (0.18, 0.24), (0.30, -0.19), (0.38, 0.0), (0.69, 0.12), (0.82, 0.0), (D, 0.0))
    sq_fr = key(t, (0.00, 0.0), (0.20, 0.21), (0.31, -0.16), (0.39, 0.0), (0.73, 0.10), (0.85, 0.0), (D, 0.0))

    hop_fl = _parabola_hop(t, 0.43, 0.65, 24.0) + _parabola_hop(t, 0.65, 0.78, 8.0)
    hop_pr = _parabola_hop(t, 0.45, 0.69, 29.0) + _parabola_hop(t, 0.69, 0.82, 9.0)
    hop_fr = _parabola_hop(t, 0.47, 0.73, 22.0) + _parabola_hop(t, 0.73, 0.86, 7.5)

    f.P.add(
        'fruit_left',
        x=key(t, (0.00, 0.0), (0.28, 12.0), (0.50, -14.0), (0.68, -4.0), (0.94, 0.0), (D, 0.0)),
        y=key(t, (0.00, 0.0), (0.16, -6.0), (0.28, 8.0), (0.41, 0.0), (D, 0.0)) + hop_fl,
        r=key(t, (0.00, 0.0), (0.28, -12.0), (0.52, 24.0), (0.66, -10.0), (0.82, 5.0), (1.02, 0.0), (D, 0.0)),
        sx=sq_fl, sy=-sq_fl * 0.88,
    )
    f.P.add(
        'pear',
        x=key(t, (0.00, 0.0), (0.30, 10.0), (0.53, -12.0), (0.72, 4.0), (0.96, 0.0), (D, 0.0)),
        y=key(t, (0.00, 0.0), (0.18, -7.0), (0.30, 10.0), (0.43, 0.0), (D, 0.0)) + hop_pr,
        r=key(t, (0.00, 0.0), (0.30, -14.0), (0.55, -26.0), (0.70, 14.0), (0.86, -5.0), (1.03, 0.0), (D, 0.0)),
        sx=sq_pr, sy=-sq_pr * 0.88,
    )
    f.P.add(
        'fruit_right',
        x=key(t, (0.00, 0.0), (0.31, 9.0), (0.56, 10.0), (0.75, -3.0), (0.98, 0.0), (D, 0.0)),
        y=key(t, (0.00, 0.0), (0.20, -6.0), (0.31, 7.5), (0.45, 0.0), (D, 0.0)) + hop_fr,
        r=key(t, (0.00, 0.0), (0.31, -10.0), (0.57, 22.0), (0.74, -11.0), (0.89, 4.0), (1.03, 0.0), (D, 0.0)),
        sx=sq_fr, sy=-sq_fr * 0.88,
    )

    # Candle flame: SUCKS SHARPLY LEFT toward skull on inhale (+56 deg cumulative CCW!)
    # -> BLOWS HARD RIGHT nearly flat from blast gust (-62 deg cumulative CW!) -> playful double flicker recovery!
    f.P.add('candle', r=key(t, (0.00, 0.0), (0.30, 5.0), (0.48, -9.5), (0.74, 4.5), (1.02, 0.0), (D, 0.0)))
    fl_r1 = key(t, (0.00, 0.0), (0.25, 22.0), (0.32, 21.0), (0.46, -24.0), (0.56, -21.0), (0.72, 12.0), (0.84, -7.0), (0.94, 4.0), (1.03, 0.0), (D, 0.0))
    fl_r2 = key(t, (0.00, 0.0), (0.28, 18.0), (0.34, 17.0), (0.49, -20.0), (0.60, -17.0), (0.76, 10.0), (0.88, -6.0), (0.97, 3.0), (1.03, 0.0), (D, 0.0))
    fl_r3 = key(t, (0.00, 0.0), (0.30, 16.0), (0.36, 15.0), (0.52, -18.0), (0.63, -15.0), (0.80, 9.0), (0.91, -5.0), (0.99, 2.0), (1.03, 0.0), (D, 0.0))
    fl_sy = key(t, (0.00, 1.0), (0.28, 1.18), (0.46, 1.34), (0.62, 0.86), (0.76, 1.16), (0.89, 0.94), (1.02, 1.0), (D, 1.0))
    _set_flame(
        f.P, r1=fl_r1, r2=fl_r2, r3=fl_r3,
        sx=1.0 / math.sqrt(fl_sy), sy=fl_sy,
        shx=key(t, (0.00, 0.0), (0.28, 4.5), (0.48, -6.5), (0.74, 2.0), (1.02, 0.0), (D, 0.0)),
    )

    # Bottom drips whip wildly + `paint_drip_plum` SWELLS & LASHES SIDEWAYS on the plum pigment blast!
    plum_swell = hold(t, 0.42, 0.50, 0.64, 0.88)
    g_r1 = key(t, (0.00, 0.0), (0.28, -20.0), (0.48, 28.0), (0.64, 14.0), (0.84, -12.0), (1.03, 0.0), (D, 0.0))
    g_r2 = key(t, (0.00, 0.0), (0.33, -18.0), (0.53, 22.0), (0.70, 10.0), (0.89, -11.0), (1.03, 0.0), (D, 0.0))
    g_r3 = key(t, (0.00, 0.0), (0.37, -15.0), (0.57, 18.0), (0.75, 8.0), (0.94, -9.0), (1.03, 0.0), (D, 0.0))
    p_r1 = key(t, (0.00, 0.0), (0.29, -22.0), (0.49, 34.0), (0.64, 18.0), (0.84, -15.0), (1.03, 0.0), (D, 0.0))
    p_r2 = key(t, (0.00, 0.0), (0.34, -20.0), (0.54, 23.0), (0.70, 12.0), (0.89, -13.0), (1.03, 0.0), (D, 0.0))
    p_r3 = key(t, (0.00, 0.0), (0.38, -16.0), (0.58, 19.0), (0.76, 10.0), (0.94, -10.0), (1.03, 0.0), (D, 0.0))
    _set_drips(
        f.P,
        g_r1, g_r2, g_r3, p_r1, p_r2, p_r3,
        g1_sy=1.0 + 0.10 * bump(t, 0.34, 0.48, 0.72),
        p1_sx=1.0 + 0.12 * plum_swell, p1_sy=1.0 + 0.16 * plum_swell,
        p2_sx=1.0 + 0.06 * plum_swell, p2_sy=1.0 + 0.24 * plum_swell,
        p3_sx=1.0 + 0.32 * plum_swell, p3_sy=1.0 + 0.30 * plum_swell,
    )

    f.glow['eye_glow'] = clamp(0.34 + 0.60 * bump(t, 0.18, 0.46, 0.74))
    f.glow['flame_glow'] = clamp(0.46 + 0.30 * bump(t, 0.22, 0.46, 0.70))
    return f


# -----------------------------------------------------------------------------
# 4. hurt (0.48s) — Genuine Crockery Shelf-Rattle Physics!
#    Impact slams frame right-back w/ sharp shx parallelogram wood-rack distortion (-7.5 -> +4.2 -> -1.8 -> 0).
#    EVERY prop inside pops airborne at distinct heights, angles & landing times:
#      pear (1st @ 0.26s) -> fruit_left (2nd @ 0.30s) -> skull + double jaw chatter (3rd @ 0.33s) ->
#      fruit_right (4th @ 0.36s) -> pitcher (heaviest, LAST @ 0.40s)!
#    Candle flame wildly stretches thin & nearly snuffs (alpha 0.35) before popping back brightly!
# -----------------------------------------------------------------------------
def hurt(t: float) -> Frame:
    f = Frame()
    D = 0.48
    _hide_vfx(f)

    j = kick(t, 0.015, freq=14.0, damp=13.5) * (1.0 - ease(seg(t, 0.28, 0.46)))

    fr_dx = key(t, (0.00, 0.0), (0.065, 44.0), (0.16, 22.0), (0.31, -9.0), (0.45, 0.0), (D, 0.0)) + 4.5 * j
    fr_dy = key(t, (0.00, 0.0), (0.06, -8.0), (0.14, 12.0), (0.28, -5.0), (0.45, 0.0), (D, 0.0))
    f.P.add('frame_root', x=fr_dx, y=fr_dy)
    _set_shadow(f.P, f, frame_dx=fr_dx, frame_dy=fr_dy)

    # Sharp parallelogram wood-rack distortion (-8.2 -> +4.8 -> -2.2 -> 0!) + restrained tilt so prop rattle steals focus!
    fb_r = key(
        t, (0.00, 0.0), (0.07, -10.5), (0.19, 6.2), (0.31, -2.8), (0.41, 1.0), (0.47, 0.0), (D, 0.0),
    ) + 1.8 * j
    fb_shx = key(
        t, (0.00, 0.0), (0.065, -8.2), (0.18, 4.8), (0.30, -2.2), (0.41, 0.7), (0.47, 0.0), (D, 0.0),
    )
    fb_shy = key(t, (0.00, 0.0), (0.065, 3.6), (0.19, -2.0), (0.33, 0.8), (0.47, 0.0), (D, 0.0))
    fb_sq = key(t, (0.00, 0.0), (0.06, -0.062), (0.18, 0.034), (0.34, -0.012), (0.47, 0.0), (D, 0.0))
    f.P.add('frame_body', r=fb_r, sx=fb_sq, sy=-fb_sq * 0.82, shx=fb_shx, shy=fb_shy)

    # Inverse parallax slip behind the kicked frame rim!
    _set_canvas_parallax(
        f.P,
        dx=key(t, (0.00, 0.0), (0.075, -16.0), (0.20, 9.5), (0.34, -3.5), (0.47, 0.0), (D, 0.0)),
        dy=key(t, (0.00, 0.0), (0.075, 6.5), (0.22, -4.5), (0.47, 0.0), (D, 0.0)),
        shx=-0.40 * fb_shx,
    )

    # 1st to land: `pear` pops fast (+34px, r -28 deg), lands @ 0.26s w/ crisp mini bounce!
    pear_y = _parabola_hop(t, 0.025, 0.26, 34.0) + _parabola_hop(t, 0.26, 0.36, 9.5)
    pear_sq = bump(t, 0.24, 0.265, 0.31) * 0.13
    f.P.add(
        'pear',
        x=key(t, (0.00, 0.0), (0.12, -16.0), (0.26, 6.0), (0.38, -2.0), (0.46, 0.0), (D, 0.0)),
        y=pear_y - 2.0 * pear_sq * 12.0,
        r=key(t, (0.00, 0.0), (0.12, -28.0), (0.26, 10.0), (0.36, -5.0), (0.46, 0.0), (D, 0.0)),
        sx=pear_sq, sy=-pear_sq * 0.85,
    )

    # 2nd to land: `fruit_left` pops (+38px, r +26 deg), lands @ 0.30s w/ mini bounce!
    fl_y = _parabola_hop(t, 0.03, 0.30, 38.0) + _parabola_hop(t, 0.30, 0.40, 9.0)
    fl_sq = bump(t, 0.28, 0.305, 0.35) * 0.12
    f.P.add(
        'fruit_left',
        x=key(t, (0.00, 0.0), (0.14, -18.0), (0.30, 7.0), (0.45, 0.0), (D, 0.0)),
        y=fl_y,
        r=key(t, (0.00, 0.0), (0.14, 26.0), (0.30, -11.0), (0.40, 5.0), (0.47, 0.0), (D, 0.0)),
        sx=fl_sq, sy=-fl_sq * 0.85,
    )

    # 3rd to land: `skull` snaps back (+42px, r -22 deg), jaw CHATTERS TWICE, lands @ 0.33s!
    sk_y = _parabola_hop(t, 0.03, 0.33, 42.0) + _parabola_hop(t, 0.33, 0.43, 8.5)
    f.P.add(
        'skull',
        x=key(t, (0.00, 0.0), (0.13, -20.0), (0.27, 9.0), (0.39, -3.5), (0.47, 0.0), (D, 0.0)),
        y=sk_y,
        r=key(t, (0.00, 0.0), (0.14, -22.0), (0.28, 10.0), (0.40, -3.5), (0.47, 0.0), (D, 0.0)) + 3.0 * j,
    )
    # Double jaw chatter!
    _set_jaw(
        f.P,
        r=key(t, (0.00, 0.0), (0.075, 15.0), (0.14, -3.0), (0.21, 11.5), (0.28, -2.5), (0.35, 4.5), (0.45, 0.0), (D, 0.0)),
        y=key(t, (0.00, 0.0), (0.075, -14.0), (0.14, 3.0), (0.21, -10.5), (0.28, 2.5), (0.35, -4.0), (0.45, 0.0), (D, 0.0)),
        sy=key(t, (0.00, 1.0), (0.075, 1.18), (0.14, 0.93), (0.21, 1.13), (0.28, 0.95), (0.45, 1.0), (D, 1.0)),
    )

    eye_sy = key(t, (0.00, 1.0), (0.025, 1.16), (0.065, 0.14), (0.20, 0.15), (0.34, 0.98), (0.46, 1.0), (D, 1.0))
    eye_a = key(t, (0.00, 1.0), (0.06, 0.20), (0.19, 0.22), (0.33, 0.96), (0.45, 1.0), (D, 1.0))
    _set_eyes(f.P, dx=key(t, (0.00, 0.0), (0.08, 4.8), (0.24, -3.2), (0.46, 0.0), (D, 0.0)), sy=eye_sy)
    _set_rgba(f, 'skull_eyes', 1.0, 1.0, 1.0, eye_a)

    # 4th to land: `fruit_right` pops (+32px, r -30 deg), lands @ 0.36s w/ tiny bounce!
    frt_y = _parabola_hop(t, 0.04, 0.36, 32.0) + _parabola_hop(t, 0.36, 0.45, 6.5)
    frt_sq = bump(t, 0.34, 0.365, 0.41) * 0.11
    f.P.add(
        'fruit_right',
        x=key(t, (0.00, 0.0), (0.17, -14.0), (0.36, 6.0), (0.47, 0.0), (D, 0.0)),
        y=frt_y,
        r=key(t, (0.00, 0.0), (0.18, -30.0), (0.36, 10.0), (0.47, 0.0), (D, 0.0)),
        sx=frt_sq, sy=-frt_sq * 0.85,
    )

    # 5th & LAST to land (heaviest, highest!): `pitcher` kicks up-right (+48px, r +28 deg), clangs @ 0.40s!
    pt_y = _parabola_hop(t, 0.04, 0.40, 48.0) + _parabola_hop(t, 0.40, 0.47, 6.5)
    pt_sq = bump(t, 0.38, 0.405, 0.45) * 0.08
    f.P.add(
        'pitcher',
        x=key(t, (0.00, 0.0), (0.19, 18.0), (0.34, -6.0), (0.47, 0.0), (D, 0.0)),
        y=pt_y,
        r=key(t, (0.00, 0.0), (0.18, 28.0), (0.34, -12.0), (0.41, 6.5), (0.47, 0.0), (D, 0.0)),
        sx=pt_sq, sy=-pt_sq * 0.80,
    )

    # Candle hops (+18px); 3-bone flame stretches thin & NEARLY SNUFFS (alpha 0.28, bent flat!) -> pops back bright!
    f.P.add(
        'candle',
        y=_parabola_hop(t, 0.03, 0.25, 18.0),
        r=key(t, (0.00, 0.0), (0.09, 14.0), (0.24, -8.0), (0.46, 0.0), (D, 0.0)),
    )
    fl_a = key(t, (0.00, 1.0), (0.07, 0.28), (0.16, 0.30), (0.27, 1.0), (D, 1.0))
    fl_r1 = key(t, (0.00, 0.0), (0.08, 24.0), (0.21, -20.0), (0.34, 9.0), (0.46, 0.0), (D, 0.0))
    fl_r2 = key(t, (0.00, 0.0), (0.10, 20.0), (0.24, -17.0), (0.37, 7.0), (0.46, 0.0), (D, 0.0))
    fl_r3 = key(t, (0.00, 0.0), (0.12, 18.0), (0.27, -15.0), (0.40, 5.0), (0.46, 0.0), (D, 0.0))
    _set_flame(
        f.P, r1=fl_r1, r2=fl_r2, r3=fl_r3,
        sx=key(t, (0.00, 1.0), (0.09, 0.48), (0.27, 0.90), (0.46, 1.0), (D, 1.0)),
        sy=key(t, (0.00, 1.0), (0.09, 1.28), (0.20, 0.68), (0.30, 1.24), (0.46, 1.0), (D, 1.0)),
        shx=key(t, (0.00, 0.0), (0.09, 7.0), (0.23, -5.0), (0.46, 0.0), (D, 0.0)),
    )
    _set_rgba(f, 'candle_flame', 1.0, lerp(1.0, 0.72, 1.0 - fl_a), lerp(1.0, 0.42, 1.0 - fl_a), fl_a)

    # Bottom 3-bone drips snap violently opposite the impact!
    g_r1 = key(t, (0.00, 0.0), (0.09, -30.0), (0.24, 22.0), (0.37, -9.0), (0.47, 0.0), (D, 0.0))
    g_r2 = key(t, (0.00, 0.0), (0.13, -22.0), (0.28, 17.0), (0.41, -7.0), (0.47, 0.0), (D, 0.0))
    g_r3 = key(t, (0.00, 0.0), (0.17, -18.0), (0.32, 14.0), (0.44, -5.0), (0.47, 0.0), (D, 0.0))
    p_r1 = key(t, (0.00, 0.0), (0.10, -32.0), (0.25, 24.0), (0.38, -10.0), (0.47, 0.0), (D, 0.0))
    p_r2 = key(t, (0.00, 0.0), (0.14, -23.0), (0.29, 18.0), (0.42, -7.0), (0.47, 0.0), (D, 0.0))
    p_r3 = key(t, (0.00, 0.0), (0.18, -19.0), (0.33, 15.0), (0.45, -5.0), (0.47, 0.0), (D, 0.0))
    _set_drips(f.P, g_r1, g_r2, g_r3, p_r1, p_r2, p_r3)

    f.glow['eye_glow'] = clamp(0.05 + 0.29 * ease(seg(t, 0.20, 0.46)))
    f.glow['flame_glow'] = clamp(0.10 + 0.46 * bump(t, 0.22, 0.30, 0.42) + 0.36 * ease(seg(t, 0.18, 0.46)))
    return f


# -----------------------------------------------------------------------------
# 5. die (0.95s) — Snuff-Out, Smoke Wisp, Two-Bounce Floor Crash & FULL Prop Tumble Spill!
#    0.00..0.18s: Violent shock jolt (shx +8 deg) -> candle_flame SNUFFS OUT INSTANTLY -> spawns rising
#                 curling matte-gouache candle_smoke (0.12..0.95s); skull_eyes go pitch dark!
#    0.18..0.64s: Levitation fails -> bottom-left corner crashes onto stone floor @ 0.44s -> rebounds +16px ->
#                 heavy flat-skewed second slap @ 0.62s -> settles firmly tilted (+17 deg CCW, min_y >= +0.5px!).
#    0.22..0.88s: FULL GRAVITY SPILL INSIDE THE FALLEN FRAME! Pitcher crashes sideways (-54, -88, +54 deg),
#                 skull nose-dives onto bottom-left molding (jaw slack ajar!), all 3 fruits roll/flop downhill,
#                 candle leans crookedly with lazy smoke ribbon curling straight up!
# -----------------------------------------------------------------------------
def die(t: float) -> Frame:
    f = Frame()
    D = 0.95
    _set_rgba(f, 'glaze_stream', 1.0, 1.0, 1.0, 0.0)
    _set_rgba(f, 'pigment_spit', 1.0, 1.0, 1.0, 0.0)

    # Phase 1 (0.00..0.18s): Violent shock jolt shattering floating enchantment!
    shud_env = hold(t, 0.005, 0.035, 0.14, 0.22)
    sh1 = math.sin(TAU * 18.0 * t) * shud_env
    sh2 = math.sin(TAU * 23.0 * t + 1.1) * shud_env

    # Phase 2 (0.18..0.64s): Free-fall -> Crash #1 @ 0.44s -> Rebound +15px -> Slap #2 @ 0.62s -> dead stop!
    fall_u = seg(t, 0.18, 0.44)
    fall = fall_u ** 2.10
    bnc1 = _parabola_hop(t, 0.44, 0.62, 16.0)
    bnc2 = _parabola_hop(t, 0.62, 0.72, 4.0)
    bnc = bnc1 + bnc2

    # Drop height calibrated cleanly so frame_rim_front & ALL tumbled props stay >= +0.5px above Spine y=0!
    # At fb_r = +17.0 deg CCW, bottom-left bezel corner drops ~36px lower than at +10.5 deg -> target drop_y ~ -94px
    # (will be verified & tuned to exact +2..+4px using 60Hz validate_motion.py!).
    DROP_Y = -96.0
    fr_dx = 12.0 * shud_env - 22.0 * ease_out(seg(t, 0.18, 0.62)) + 6.5 * sh1
    fr_dy = 9.0 * shud_env + DROP_Y * fall + bnc + 4.0 * sh2
    f.P.add('frame_root', x=fr_dx, y=fr_dy)

    land_env = ease(seg(t, 0.30, 0.62))
    _set_shadow(
        f.P, f, frame_dx=fr_dx - 10.0 * land_env, frame_dy=fr_dy,
        extra_sx=0.32 * land_env, extra_sy=0.12 * land_env, alpha=1.0,
    )

    # Frame tilts steeply left-low (+17.0 deg CCW) with crisp wood-rack shx crunch on BOTH impacts!
    crunch1 = bump(t, 0.42, 0.45, 0.54)
    crunch2 = bump(t, 0.60, 0.63, 0.71)
    fb_r = (
        6.5 * sh1
        + 17.0 * ease_in(seg(t, 0.16, 0.44))
        - 0.28 * bnc1
        - 0.22 * bnc2
    )
    fb_shx = (
        key(t, (0.00, 0.0), (0.06, 8.0), (0.16, -4.2), (0.28, 1.5), (0.44, 3.2), (D, 3.2))
        + 5.2 * crunch1
        + 2.4 * crunch2
    )
    imp_sq = 0.055 * crunch1 + 0.025 * crunch2
    f.P.add('frame_body', r=fb_r, sx=imp_sq, sy=-imp_sq * 0.85, shx=fb_shx)

    # Slight recessed canvas jar on shock & settle
    _set_canvas_parallax(
        f.P,
        dx=-8.0 * shud_env * (0.5 + 0.5 * sh1) + 5.0 * land_env,
        dy=4.0 * fall - 0.3 * bnc,
        shx=-0.30 * fb_shx,
    )

    # Candle flame SNUFFS OUT INSTANTLY by 0.14s (quick stretch-pop -> alpha 0!)
    fl_pop = bump(t, 0.02, 0.065, 0.12)
    fl_a = 1.0 - ease(seg(t, 0.06, 0.14)) if t < 0.14 else 0.0
    _set_flame(
        f.P,
        r1=18.0 * sh1,
        r2=14.0 * sh2,
        r3=-12.0 * sh1,
        sx=lerp(1.0, 0.38, ease(seg(t, 0.04, 0.14))),
        sy=lerp(1.0, 0.22, ease(seg(t, 0.07, 0.14))) + 0.42 * fl_pop,
    )
    _set_rgba(f, 'candle_flame', 1.0, 0.76, 0.42, fl_a)
    f.glow['flame_glow'] = clamp(0.55 * fl_pop + 0.35 * fl_a) if t < 0.14 else 0.0

    # Skull eyes extinguish pitch dark by 0.17s!
    eye_sp = (0.5 + 0.5 * math.sin(t * 78.0)) * (1.0 - ease(seg(t, 0.03, 0.17)))
    eye_a = clamp(1.0 - ease(seg(t, 0.04, 0.16)) + 0.30 * eye_sp) if t < 0.17 else 0.0
    _set_eyes(f.P, dx=5.0 * sh2, dy=4.5 * sh1, sy=lerp(1.0, 0.18, ease(seg(t, 0.04, 0.16))))
    _set_rgba(f, 'skull_eyes', 1.0, 0.84, 0.62, eye_a)
    f.glow['eye_glow'] = clamp(0.45 * eye_sp) if t < 0.17 else 0.0

    # ------------------------------------------------------------------
    # REAL GRAVITY SPILL INSIDE THE FALLEN FRAME (0.22..0.88s)!
    # Slight upward float-lag during freefall (0.20..0.42s), then dramatic downhill tumble & bounces!
    # ------------------------------------------------------------------
    float_lag = bump(t, 0.18, 0.34, 0.45)

    # 1. Copper Pitcher: tips RIGHT OFF its perch & crashes SIDEWAYS (+52 deg CCW!) across lower-center
    #    keeping BOTH the fallen skull's hollow eyes (left) AND candle_smoke wisp (right) 100% UNOBSTRUCTED!
    pt_tumb = ease_out(seg(t, 0.34, 0.74))
    pt_bnc = _parabola_hop(t, 0.46, 0.62, 26.0) + _parabola_hop(t, 0.62, 0.75, 10.0) + _parabola_hop(t, 0.75, 0.84, 3.0)
    f.P.add(
        'pitcher',
        x=18.0 * pt_tumb + 6.0 * sh2,
        y=18.0 * float_lag - 108.0 * ease_in(seg(t, 0.32, 0.60)) + pt_bnc,
        r=48.0 * pt_tumb - 10.0 * sh1 - 0.35 * pt_bnc,
    )

    # 2. Ivory Skull: tumbles DOWN-LEFT & nose-dives onto the bottom-left molding, jaw slack & ajar!
    sk_tumb = ease_out(seg(t, 0.36, 0.74))
    sk_bnc = _parabola_hop(t, 0.44, 0.59, 19.0) + _parabola_hop(t, 0.59, 0.71, 6.5)
    f.P.add(
        'skull',
        x=-58.0 * sk_tumb + 5.0 * sh2,
        y=12.0 * float_lag - 42.0 * sk_tumb + sk_bnc,
        r=36.0 * sk_tumb + 7.5 * sh1 - 0.30 * sk_bnc,
    )
    jaw_dead = ease_out(seg(t, 0.36, 0.76))
    _set_jaw(
        f.P,
        r=14.0 * jaw_dead + 6.0 * bump(t, 0.42, 0.49, 0.58),
        y=-12.0 * jaw_dead - 3.5 * bump(t, 0.42, 0.49, 0.58),
        sy=1.0 + 0.13 * jaw_dead,
    )

    # 3. Left Pomegranate: rolls tight downhill into the low bottom-left corner beside skull!
    fl_tumb = ease_out(seg(t, 0.38, 0.72))
    fl_bnc = _parabola_hop(t, 0.44, 0.56, 16.0) + _parabola_hop(t, 0.56, 0.66, 5.5)
    f.P.add(
        'fruit_left',
        x=-28.0 * fl_tumb + 3.5 * sh1,
        y=12.0 * float_lag - 14.0 * fl_tumb + fl_bnc,
        r=48.0 * fl_tumb + 8.0 * sh2,
    )

    # 4. Weathered Pear: flops sideways flat onto its belly (-56 deg CW)!
    pr_tumb = ease_out(seg(t, 0.38, 0.76))
    pr_bnc = _parabola_hop(t, 0.45, 0.58, 22.0) + _parabola_hop(t, 0.58, 0.69, 7.0)
    f.P.add(
        'pear',
        x=-18.0 * pr_tumb - 4.0 * sh2,
        y=15.0 * float_lag - 18.0 * pr_tumb + pr_bnc,
        r=-56.0 * pr_tumb - 10.0 * sh1 + 0.32 * pr_bnc,
    )

    # 5. Right Pomegranate: rolls downhill bumping between fallen skull and crashed pitcher!
    frt_tumb = ease_out(seg(t, 0.38, 0.80))
    frt_bnc = _parabola_hop(t, 0.45, 0.60, 19.0) + _parabola_hop(t, 0.60, 0.72, 6.5)
    f.P.add(
        'fruit_right',
        x=-58.0 * frt_tumb + 3.5 * sh2,
        y=14.0 * float_lag - 22.0 * frt_tumb + frt_bnc,
        r=56.0 * frt_tumb + 8.0 * sh1,
    )

    # 6. Wax Candle: leans crookedly downhill (+26 deg CCW) right of fallen pitcher w/ clear smoke wisp!
    cn_tumb = ease_out(seg(t, 0.40, 0.76))
    cn_bnc = _parabola_hop(t, 0.45, 0.57, 12.0)
    candle_r = 26.0 * cn_tumb - 6.0 * sh1
    f.P.add(
        'candle',
        x=2.0 * cn_tumb,
        y=8.0 * float_lag - 12.0 * cn_tumb + cn_bnc,
        r=candle_r,
    )

    # Curling matte-gouache `candle_smoke` rises straight UP in world space off the charred dark wick (0.12..0.95s)!
    sm_a = ease_out(seg(t, 0.12, 0.24)) * lerp(0.96, 0.90, ease(seg(t, 0.72, 0.95))) if t >= 0.12 else 0.0
    if sm_a > 0.001:
        sm_u = seg(t, 0.12, 0.95)
        sm_grow = ease_out(seg(t, 0.12, 0.48))
        sw1 = math.sin(TAU * 1.45 * sm_u)
        sw2 = math.sin(TAU * 1.45 * sm_u - 1.2)
        sw3 = math.sin(TAU * 1.45 * sm_u - 2.4)
        # Counter-rotate cleanly against frame + crooked candle so smoke floats physically STRAIGHT UP!
        f.P.add(
            'smoke_base',
            x=4.0 * sm_u,
            y=6.0 + 26.0 * sm_u,
            r=-(fb_r + candle_r) + 6.5 * sw1,
            sx=clamp(0.58 + 0.72 * sm_grow, 0.30, 1.40) - 1.0,
            sy=clamp(0.30 + 1.06 * sm_grow + 0.16 * sm_u, 0.20, 1.52) - 1.0,
        )
        f.P.add(
            'smoke_mid',
            r=clamp(13.0 * sw2, -16.0, 16.0),
            sx=clamp(0.90 + 0.26 * sm_u, 0.60, 1.35) - 1.0,
        )
        f.P.add(
            'smoke_tip',
            r=clamp(15.0 * sw3, -18.0, 18.0),
            sx=clamp(0.94 + 0.32 * sm_u, 0.65, 1.45) - 1.0,
        )
    _set_rgba(f, 'candle_smoke', 1.0, 1.0, 1.0, sm_a)

    # Viscous bottom paint drips stream upward slightly on fall, then flatten & splay onto stone floor (>= 0px!)
    pool = ease(seg(t, 0.34, 0.46))
    _set_drips(
        f.P,
        g_r1=14.0 * sh1 + 35.0 * pool, g_r2=10.0 * sh2 + 22.0 * pool, g_r3=8.0 * sh1 + 16.0 * pool,
        p_r1=-14.0 * sh2 - 35.0 * pool, p_r2=-10.0 * sh1 - 22.0 * pool, p_r3=-8.0 * sh2 - 16.0 * pool,
        g1_sx=lerp(1.0, 1.34, pool), g1_sy=lerp(1.0, 0.34, pool),
        g2_sy=lerp(1.0, 0.56, pool), g3_sx=lerp(1.0, 1.24, pool), g3_sy=lerp(1.0, 0.56, pool),
        p1_sx=lerp(1.0, 1.36, pool), p1_sy=lerp(1.0, 0.32, pool),
        p2_sy=lerp(1.0, 0.54, pool), p3_sx=lerp(1.0, 1.26, pool), p3_sy=lerp(1.0, 0.54, pool),
    )

    # Lifeless desaturated baroque dim after enchantment extinguishes
    dead_dim = ease(seg(t, 0.16, 0.64))
    f.tint = (
        lerp(1.0, 0.84, dead_dim),
        lerp(1.0, 0.82, dead_dim),
        lerp(1.0, 0.86, dead_dim),
        1.0,
    )
    return f


# -----------------------------------------------------------------------------
# 6. summon / revive (0.78s) — Playful Haunted Gallery Assembly
#    Frame materializes into hover w/ quick shx settle while props hop softly into their crisp
#    museum positions; candle flame (@ 0.34s) & amber skull eyes (@ 0.46s) ignite one beat apart!
# -----------------------------------------------------------------------------
def summon(t: float) -> Frame:
    f = Frame()
    D = 0.78
    _hide_vfx(f)

    rise = ease_out(seg(t, 0.00, 0.52))
    settle = bump(t, 0.42, 0.56, 0.75)

    fr_dy = lerp(-66.0, 0.0, rise) + 12.0 * settle
    fr_dx = lerp(20.0, 0.0, rise)
    f.P.add('frame_root', x=fr_dx, y=fr_dy)

    sc = lerp(0.74, 1.0, rise) + 0.03 * settle
    fb_r = lerp(-12.0, 0.0, rise) + 2.8 * settle
    fb_shx = key(t, (0.00, -5.8), (0.34, -2.0), (0.50, 2.4), (0.64, -0.9), (0.76, 0.0), (D, 0.0))
    f.P.add('frame_body', r=fb_r, s=sc - 1.0, shx=fb_shx)
    _set_canvas_parallax(f.P, dx=-10.0 * (1.0 - rise), dy=6.0 * (1.0 - rise), shx=-0.4 * fb_shx)

    vis_a = ease(seg(t, 0.00, 0.28))
    f.tint = (1.0, 1.0, 1.0, vis_a)
    _set_shadow(f.P, f, frame_dx=fr_dx, frame_dy=fr_dy, alpha=vis_a)

    # Staggered playful hops settling every museum prop cleanly into its frame slot!
    fl_lag = 1.0 - ease_out(seg(t, 0.14, 0.42))
    f.P.add('fruit_left', x=-10.0 * fl_lag, y=-12.0 * fl_lag + _parabola_hop(t, 0.24, 0.44, 14.0), r=14.0 * fl_lag)

    pr_lag = 1.0 - ease_out(seg(t, 0.18, 0.48))
    f.P.add('pear', x=8.0 * pr_lag, y=-14.0 * pr_lag + _parabola_hop(t, 0.28, 0.50, 16.0), r=-16.0 * pr_lag)

    frt_lag = 1.0 - ease_out(seg(t, 0.22, 0.52))
    f.P.add('fruit_right', x=10.0 * frt_lag, y=-12.0 * frt_lag + _parabola_hop(t, 0.32, 0.54, 14.0), r=12.0 * frt_lag)

    sk_lag = 1.0 - ease_out(seg(t, 0.22, 0.56))
    f.P.add('skull', x=-8.0 * sk_lag, y=-16.0 * sk_lag + _parabola_hop(t, 0.34, 0.56, 15.0), r=11.0 * sk_lag)
    _set_jaw(f.P, r=8.0 * bump(t, 0.36, 0.48, 0.60), y=-7.0 * bump(t, 0.36, 0.48, 0.60))

    pt_lag = 1.0 - ease_out(seg(t, 0.26, 0.64))
    f.P.add('pitcher', x=14.0 * pt_lag, y=22.0 * pt_lag + _parabola_hop(t, 0.40, 0.64, 14.0), r=-18.0 * pt_lag)

    cn_lag = 1.0 - ease_out(seg(t, 0.16, 0.44))
    f.P.add('candle', y=-10.0 * cn_lag + _parabola_hop(t, 0.22, 0.40, 10.0), r=-10.0 * cn_lag)

    # Beat 1 — Candle flame ignites @ 0.34s!
    fl_ig = ease(seg(t, 0.30, 0.44))
    fl_pop = bump(t, 0.33, 0.42, 0.58)
    _set_flame(
        f.P,
        r1=lerp(16.0, 0.0, fl_ig), r2=lerp(12.0, 0.0, fl_ig), r3=lerp(10.0, 0.0, fl_ig),
        sx=lerp(0.45, 1.0, fl_ig) - 0.12 * fl_pop,
        sy=lerp(0.24, 1.0, fl_ig) + 0.32 * fl_pop,
    )
    _set_rgba(f, 'candle_flame', 1.0, 1.0, 1.0, fl_ig)

    # Beat 2 — Amber skull eyes ignite one beat later @ 0.46s w/ alert glance left -> rest!
    eye_ig = ease(seg(t, 0.43, 0.56))
    eye_pop = bump(t, 0.45, 0.53, 0.66)
    _set_eyes(
        f.P,
        dx=-4.5 * bump(t, 0.46, 0.58, 0.75),
        sy=lerp(0.18, 1.0, eye_ig) + 0.14 * eye_pop,
    )
    _set_rgba(f, 'skull_eyes', 1.0, 1.0, 1.0, eye_ig)

    drip_lag = 1.0 - ease(seg(t, 0.20, 0.74))
    _set_drips(
        f.P,
        -12.0 * drip_lag, -10.0 * drip_lag, -8.0 * drip_lag,
        -12.0 * drip_lag, -10.0 * drip_lag, -8.0 * drip_lag,
        g1_sy=lerp(0.58, 1.0, rise), p1_sy=lerp(0.58, 1.0, rise),
    )

    f.glow['flame_glow'] = clamp(0.46 * fl_ig + 0.38 * fl_pop)
    f.glow['eye_glow'] = clamp(0.34 * eye_ig + 0.36 * eye_pop)
    return f


# -----------------------------------------------------------------------------
# Registry — All 8 Standard NThingsSpineCreatureVisuals Clips (Zero Warnings!)
# -----------------------------------------------------------------------------
CLIPS = [
    ('idle_loop', 2.40, True),
    ('cast',      1.10, False),
    ('attack',    1.05, False),
    ('hurt',      0.48, False),
    ('die',       0.95, False),
    ('power_up',  1.10, False),
    ('summon',    0.78, False),
    ('revive',    0.78, False),
]

ANIMS = {name: (dur, loop) for name, dur, loop in CLIPS}

FUNCS = {
    'idle_loop': idle_loop,
    'cast':      cast,
    'attack':    attack,
    'hurt':      hurt,
    'die':       die,
    'power_up':  cast,
    'summon':    summon,
    'revive':    summon,
}

EVENTS = {
    'cast':     [('hit', 0.48)],
    'power_up': [('hit', 0.48)],
    'attack':   [('hit', 0.46)],
}
