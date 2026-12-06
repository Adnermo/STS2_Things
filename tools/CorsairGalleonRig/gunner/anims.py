"""V3 Anti-Goofy & Weighty Biomechanical Spine 4.2.43 animation suite for corsair_gunner_bot (火铳炮手机, facing LEFT).

V3 Overhaul (keeps exact V2 ~232px scale, 1024x1024 POT atlas, exact trolley_hook setup pose, dome_sq=0.0000, & all clips/events):
- KILLED 35deg startled-frog cartoon backflip & floating brown starburst sticks (pellet_streaks) in attack:
  replaced with Heavy Cast-Iron Naval Mortar Blast (1.06s, hit @ 0.38s): rigid tripod brace & breech lock -> sharp +18px
  horizontal-backward recoil slide along deck with believable +13.5deg weighted barrel kick (front feet lift only ~8px!),
  crisp incandescent gouache muzzle flash + dense billowing gouache gunsmoke (ZERO pellet_streaks!), front feet thud back
  down with deck dust puff and heavy carriage smoothly returns to firing mark.
- KILLED upside-down dead-turtle roll & cartoon smoke ring in die (1.08s):
  two short choked misfire puffs (0.14s, 0.30s) -> front iron tripod legs buckle inward so heavy cast-iron dome slumps
  heavily nose-first forward (+24deg nose-dive resting brass blunderbuss muzzle flat onto carpet with dust thud & one
  muted settle), eye dims strictly dark, thin grey smoke curls gently upward from drooping barrel.
- UPGRADED idle_loop (2.40s, loop): rock-solid tripod (0.0000px drift), zero dome squish (0.0000), deliberate smooth-eased
  mechanical barrel targeting sweeps (+4.5deg <-> -3.5deg) with subtle gear-lock detent micro-settle, steady amber lens
  pulse, and lively continuous sea-breeze traveling wave along both 3-bone striped bandana tails.
- UPGRADED cast (Load & Prime, 0.96s): smooth +18deg barrel elevation, two heavy mechanical breech-loading thuds (0.26s,
  0.54s) with subtle weighted iron carriage settle + dark powder smoke puffs from top vent & bright amber eye glow ->
  decisive horizontal lock.
- FIXED zipline_slide (0.56s, loop): hangs level-and-heavy beneath pinned trolley_hook (<= 6deg subtle drag sway, 0.0000px
  hook drift), tripod legs angled naturally downward under gravity, bandana streaming back in slipstream.
- COMPACT zipline_land (0.48s): compact vertical drop <= 9.3px (<= 10px), heavy iron thud + dust puff, zero rubbery bounce.

Spine Y-up CCW angle rules:
  - Left-pointing blunderbuss_barrel / optic_rim: +r = AIM DOWN-LEFT (nose-dive), -r = AIM UP-LEFT (elevate / recoil kick!)
  - Right-pointing bandana_tail_top/bot: +r = UP-RIGHT, -r = DOWN-RIGHT
  - Upward dome_body / trolley_mount: +r = PITCH FORWARD-LEFT (nose-dive), -r = PITCH BACKWARD-RIGHT (recoil!)
  - tripod_base hanging below trolley_hook: +r swings tripod feet RIGHTWARD (trailing subtly back in slipstream!)
"""
from __future__ import annotations

import math
from rigdef import WORLD_SCALE as WS
from rigutil import Frame, TAU, blend_poses, bump, clamp, ease, ease_in, ease_out, hold, key, kick_win, lerp, pkey, seg

ANIMS = {
    'idle_loop':     (2.40, True),
    'zipline_slide': (0.56, True),
    'zipline_land':  (0.48, False),
    'attack':        (1.06, False),
    'cast':          (0.96, False),
    'hurt':          (0.42, False),
    'die':           (1.08, False),
    'power_up':      (0.96, False),
    'summon':        (0.70, False),
    'revive':        (0.84, False),
}

EVENTS = {
    'attack': [('hit', 0.38)],
}


def _s(px: float) -> float:
    return px * WS


def _hide_vfx(rgba: dict) -> None:
    for sn in ('muzzle_flash', 'muzzle_ring', 'pellet_streaks',
               'muzzle_smoke_a', 'muzzle_smoke_b', 'reload_puff',
               'slide_spark_a', 'slide_spark_b', 'die_dust'):
        rgba[sn] = (1.0, 1.0, 1.0, 0.0)


def _bandana_wave(P, t: float, base_top: float = 0.0, base_bot: float = 0.0,
                  amp: float = 1.0, freq: float = 1.0, period: float | None = None,
                  snap: float = 0.70) -> None:
    """Traveling 3-bone sea-breeze wave along dual ochre/burgundy striped bandana knot tails."""
    w = (TAU / period) if period else (TAU * freq)
    t0 = math.sin(w * t + 0.20) + 0.28 * snap * math.sin(2.0 * w * t - 0.15)
    t1 = math.sin(w * t - 0.78) + 0.32 * snap * math.sin(2.0 * w * t - 1.12)
    t2 = math.sin(w * t - 1.72) + 0.36 * snap * math.sin(2.0 * w * t - 2.06)
    P.add('btail_t0', r=base_top + amp * 5.6 * t0)
    P.add('btail_t1', r=base_top * 0.24 + amp * 9.0 * t1)
    P.add('btail_t2', r=base_top * 0.18 + amp * 12.6 * t2)

    b0 = math.sin(w * t - 0.44) + 0.28 * snap * math.sin(2.0 * w * t - 0.68)
    b1 = math.sin(w * t - 1.42) + 0.32 * snap * math.sin(2.0 * w * t - 1.64)
    b2 = math.sin(w * t - 2.36) + 0.36 * snap * math.sin(2.0 * w * t - 2.58)
    P.add('btail_b0', r=base_bot + amp * 5.2 * b0)
    P.add('btail_b1', r=base_bot * 0.22 + amp * 8.4 * b1)
    P.add('btail_b2', r=base_bot * 0.16 + amp * 11.8 * b2)


def idle_loop(t: float) -> Frame:
    """Heavy, intimidating naval mortar turret (2.40s, loop) — ALL tripod feet pinned 0.0000px & zero dome squish (0.0000)!

    - Deliberate smooth-eased mechanical barrel targeting sweeps (+4.5deg elevation <-> -3.5deg depression)
      with subtle gear-lock detent micro-settle.
    - Rigid cast-iron dome (sx = sy = 1.0000 strictly!), subtle mechanical turret weight poise.
    - Steady warm amber optic lens pulse brightening on target acquisition.
    - Lively continuous sea-breeze traveling wave along both 3-bone striped bandana tails.
    """
    f = Frame()
    P = f.P
    dur = 2.40
    u = (t % dur) / dur
    ph = TAU * u

    # Deliberate smooth-eased mechanical barrel targeting sweeps:
    # -4.5deg CCW = +4.5deg UP elevation; +3.5deg CCW = -3.5deg DOWN aim at players, w/ crisp subtle detent settle!
    barrel_aim = pkey(
        u,
        (0.00, 0.0),  (0.08, 0.0),
        (0.24, -4.7), (0.28, -4.5), (0.42, -4.5),    # Smooth elevate +4.5deg -> gear detent settle & scan hold
        (0.58, 3.7),  (0.62, 3.5),  (0.78, 3.5),     # Deliberate sweep down -3.5deg -> target lock detent hold
        (0.91, -0.25),(0.95, 0.0),                   # Smooth return level w/ micro gear-lock detent
    )
    # Subtle gear-lock detent impulses right at lock-in moments (u=0.26, 0.60, 0.93)
    det1 = bump(u, 0.22, 0.265, 0.34)
    det2 = bump(u, 0.56, 0.605, 0.68)
    det3 = bump(u, 0.89, 0.930, 0.98)
    settle_y = -3.2 * det1 - 4.0 * det2 - 2.2 * det3 - 1.4 * (0.5 - 0.5 * math.cos(ph))

    # Rigid cast-iron dome: STRICTLY ZERO squish (sx=0, sy=0 -> dome_sq=0.0000!)
    dome_tilt = pkey(
        u,
        (0.00, 0.0), (0.08, 0.0),
        (0.26, -0.85), (0.42, -0.75),
        (0.60, 0.95),  (0.78, 0.85),
        (0.93, 0.0),
    )
    P.add('dome_body', y=_s(settle_y), r=dome_tilt)
    P.add('bandana_wrap', y=_s(-0.6 * (det1 + det2)), r=-0.35 * dome_tilt)

    # Top brass pulley wheel & hook settle lightly with internal gear ticks
    wheel_tick = pkey(
        u,
        (0.00, 0.0), (0.10, 0.0), (0.27, -5.5), (0.42, -5.0),
        (0.61, 5.5), (0.78, 4.8), (0.93, 0.0),
    )
    P.add('trolley_wheel', r=wheel_tick)
    P.add('trolley_hook_tip', r=4.2 * det1 - 4.8 * det2 + 3.0 * det3 + 2.4 * math.sin(ph - 0.5))

    # Blunderbuss barrel sweeps smoothly with micro breech seating on target lock
    lock_win = hold(u, 0.56, 0.63, 0.76, 0.84)
    P.add('blunderbuss_barrel', r=barrel_aim, x=_s(2.0 * det1 + 2.8 * det2 - 3.2 * lock_win))

    # Bronze optic tracks target smoothly & focuses slightly forward on lock
    optic_aim = pkey(
        u,
        (0.00, 0.0), (0.09, 0.0), (0.26, -5.2), (0.42, -5.0),
        (0.60, 4.2), (0.78, 4.0), (0.93, 0.0),
    )
    P.add('optic_rim', r=optic_aim, x=_s(-4.8 * lock_win + 1.8 * det1))

    # Lively continuous sea-breeze traveling wave on both 3-bone striped bandana tails (2 cycles/loop!)
    gust = 0.5 + 0.5 * math.sin(ph - 0.7)
    _bandana_wave(P, t, base_top=2.8 - 3.6 * gust, base_bot=-2.4 + 3.6 * gust,
                  amp=1.60, period=dur / 2.0, snap=0.82)

    # Subtle lazy powder heat wisp curling intermittently from blunderbuss mouth (vanishes cleanly at loop ends!)
    wisp_a = bump(u, 0.24, 0.46, 0.80)
    wisp_u = ease_out(seg(u, 0.24, 0.80))
    P.add('vfx_smoke_b',
          x=_s(-6.0 - 64.0 * wisp_u + 12.0 * math.sin(TAU * 1.5 * wisp_u)),
          y=_s(10.0 + 98.0 * wisp_u),
          r=-24.0 * wisp_u,
          sx=-0.78 + 0.30 * wisp_u,
          sy=-0.78 + 0.28 * wisp_u)

    # Steady warm amber optic lens pulse brightening subtly during target lock
    shutter = hold(u, 0.55, 0.62, 0.75, 0.84) * 0.26
    pulse = 0.32 + 0.16 * (0.5 + 0.5 * math.sin(ph + 0.3)) + shutter
    rgba = {}
    _hide_vfx(rgba)
    rgba['muzzle_smoke_b'] = (0.86, 0.84, 0.80, clamp(wisp_a * 0.26))
    rgba['optic_lens'] = (1.0, lerp(0.98, 0.86, clamp(shutter * 2.2)), lerp(0.88, 0.46, clamp(shutter * 2.2)), 1.0)
    rgba['optic_glow'] = (1.0, lerp(0.88, 0.72, clamp(shutter * 2.2)), lerp(0.52, 0.24, clamp(shutter * 2.2)), clamp(pulse))
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, 0.88)
    f.extra['slot_rgba'] = rgba
    return f


def zipline_slide(t: float) -> Frame:
    """Level-and-heavy turret hanging directly below pinned `trolley_hook` (0.56s, loop, 0.0000px drift!).

    - Subtle <= 6deg drag sway (range 2.2..5.5deg — NEVER swinging wildly sideways!).
    - Tripod legs angled naturally downward under gravity.
    - Striped bandana tails streaming back in slipstream; +360deg/loop pulley spin & golden friction sparks.
    """
    f = Frame()
    P = f.P
    dur = 0.56
    u = t / dur
    ph = TAU * (u % 1.0)
    sw = math.sin(ph)
    vib = math.sin(2.0 * ph)

    # Hang level-and-heavy directly below trolley_hook (max 5.5deg <= 6.0deg subtle drag sway!)
    pend = 3.9 + 1.35 * sw + 0.22 * math.sin(2.0 * ph - 0.45)
    P.add('tripod_base', r=pend)
    P.add('dome_body', y=_s(2.0 + 1.4 * vib), r=0.8 * math.sin(ph - 0.35))

    # Top pulley trolley stays upright on overhead cable; wheel spins +360deg/loop!
    P.add('trolley_mount', r=-3.0 - 0.8 * sw)
    P.add('trolley_wheel', r=360.0 * u)
    P.add('trolley_hook_tip', r=-3.5 + 2.2 * vib)

    # Heavy iron tripod legs angled naturally downward under gravity (subtle air drag only!)
    P.add('foot_front', r=6.5 + 2.4 * math.sin(ph - 0.20))
    P.add('foot_mid',   r=5.2 + 2.0 * math.sin(ph - 1.35))
    P.add('foot_back',  r=4.2 + 1.8 * math.sin(ph - 2.45))

    # Blunderbuss & optic hold steady level-downward bead on players
    P.add('blunderbuss_barrel', r=5.2 + 1.2 * sw)
    P.add('optic_rim', r=4.8 - 1.0 * sw, x=_s(-3.5))

    # Striped bandana tails streaming cleanly back horizontally in slipstream
    _bandana_wave(P, t, base_top=-11.5, base_bot=12.5, amp=1.80, period=dur, snap=0.90)

    # Alternating golden friction sparks at brass pulley wheel
    sp_a = 0.5 + 0.5 * math.sin(2.0 * ph)
    sp_b = 0.5 + 0.5 * math.sin(2.0 * ph + math.pi)
    P.add('vfx_spark_a', r=-14.0 + 18.0 * sp_a, x=_s(8.0 * sp_a), y=_s(4.0 * sp_a),
          sx=-0.18 + 0.50 * sp_a, sy=-0.18 + 0.44 * sp_a)
    P.add('vfx_spark_b', r=-4.0 - 16.0 * sp_b, x=_s(10.0 * sp_b), y=_s(2.0 * sp_b),
          sx=-0.16 + 0.48 * sp_b, sy=-0.16 + 0.42 * sp_b)

    rgba = {}
    _hide_vfx(rgba)
    rgba['slide_spark_a'] = (1.0, 0.94, 0.66, clamp(0.26 + 0.74 * sp_a))
    rgba['slide_spark_b'] = (1.0, 0.90, 0.54, clamp(0.22 + 0.78 * sp_b))
    rgba['optic_lens'] = (1.0, 0.95, 0.80, 1.0)
    rgba['optic_glow'] = (1.0, 0.88, 0.50, 0.60)
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, 0.0)
    f.extra['slot_rgba'] = rgba
    f.extra['pin_trolley'] = True
    return f


def zipline_land(t: float) -> Frame:
    """Compact Heavy Iron Touchdown (0.48s): vertical drop <= 9.3px (<= 10px), heavy 4-leg thud + dust puff, ZERO rubbery dome bounce."""
    f = Frame()
    P = f.P
    f_idle0 = idle_loop(0.0)

    # Compact monotonic vertical drop: 32 native px = 9.26 Spine world px (strictly <= 10px!)
    drop_y = key(t, (0.00, 32.0), (0.055, 14.0), (0.11, 0.0), (0.48, 0.0))
    tilt = key(t, (0.00, 4.2), (0.08, 1.5), (0.11, 0.0), (0.48, 0.0))
    P.add('tripod_base', y=_s(drop_y), r=tilt)

    # Heavy dead-weight cast-iron carriage thud onto tripod — ZERO rubbery overshoot bounce & ZERO scale squish!
    dome_y = key(t, (0.00, 2.0), (0.11, 0.0), (0.18, -24.0), (0.30, -4.0), (0.40, 0.0), (0.48, 0.0))
    P.add('dome_body', y=_s(dome_y),
          r=key(t, (0.00, 0.0), (0.18, 3.2), (0.32, -0.8), (0.44, 0.0), (0.48, 0.0)))

    # Crisp iron tripod shock-brace at t=0.11s (heavy damped recovery, no rubbery rebound!)
    splay = key(t, (0.00, 0.0), (0.10, 0.0), (0.18, 1.0), (0.32, 0.12), (0.44, 0.0), (0.48, 0.0))
    air_d = 1.0 - ease(seg(t, 0.03, 0.11))
    P.add('foot_front', r=6.5 * air_d - 7.5 * splay, x=_s(-9.0 * splay))
    P.add('foot_mid',   r=5.2 * air_d, y=_s(-2.5 * splay))
    P.add('foot_back',  r=4.2 * air_d + 7.5 * splay, x=_s(9.0 * splay))

    P.add('blunderbuss_barrel', r=key(t, (0.00, 5.2), (0.19, 6.2), (0.33, -1.5), (0.45, 0.0), (0.48, 0.0)),
          x=_s(key(t, (0.00, 0.0), (0.19, 8.0), (0.35, 0.0), (0.48, 0.0))))
    P.add('optic_rim', r=key(t, (0.00, 4.8), (0.19, 4.5), (0.34, -1.0), (0.48, 0.0)))
    P.add('trolley_wheel', r=key(t, (0.00, 0.0), (0.20, 76.0), (0.48, 88.0)))
    P.add('trolley_hook_tip', r=key(t, (0.00, -3.5), (0.20, 20.0), (0.34, -7.0), (0.48, 0.0)))

    # Bandana tails whip forward naturally on touchdown deceleration then settle smoothly
    P.add('btail_t0', r=key(t, (0.00, -11.5), (0.13, 28.0), (0.21, 40.0), (0.33, -16.0), (0.42, 6.0), (0.48, 2.8)))
    P.add('btail_t1', r=key(t, (0.00, -9.0),  (0.16, 22.0), (0.24, 32.0), (0.36, -15.0), (0.44, 4.0), (0.48, -3.5)))
    P.add('btail_t2', r=key(t, (0.00, -7.0),  (0.19, 18.0), (0.27, 24.0), (0.39, -13.0), (0.45, 3.0), (0.48, -7.0)))
    P.add('btail_b0', r=key(t, (0.00, 12.5),  (0.13, 24.0), (0.21, 34.0), (0.33, -14.0), (0.42, 4.0), (0.48, -2.4)))
    P.add('btail_b1', r=key(t, (0.00, 9.0),   (0.16, 18.0), (0.24, 26.0), (0.36, -12.0), (0.44, 3.0), (0.48, -5.5)))
    P.add('btail_b2', r=key(t, (0.00, 7.0),   (0.19, 14.0), (0.27, 20.0), (0.39, -11.0), (0.45, 2.0), (0.48, -5.5)))

    # Crisp deck dust burst on heavy iron thud @ t=0.11s
    da = bump(t, 0.105, 0.18, 0.42)
    du = ease_out(seg(t, 0.105, 0.42))
    P.add('vfx_die_dust', y=_s(20.0 * du), sx=-0.20 + 0.94 * du, sy=-0.42 + 0.60 * du)
    P.add('shadow_b', sx=key(t, (0.00, -0.32), (0.11, 0.04), (0.18, 0.18), (0.33, 0.0), (0.48, 0.0)))

    w_end = ease(seg(t, 0.40, 0.48))
    if w_end > 0.0:
        f.P = blend_poses(P, f_idle0.P, w_end)

    rgba = {}
    _hide_vfx(rgba)
    rgba['die_dust'] = (0.95, 0.92, 0.87, clamp(0.82 * da))
    rgba['optic_lens'] = (1.0, 0.98, 0.88, 1.0)
    rgba['optic_glow'] = (1.0, 0.88, 0.52, lerp(0.54, f_idle0.extra['slot_rgba']['optic_glow'][3], w_end))
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, lerp(0.32, 0.88, ease(seg(t, 0.0, 0.14))))
    f.extra['slot_rgba'] = rgba
    return f


def attack(t: float) -> Frame:
    """Heavy Cast-Iron Naval Mortar Blast (1.06s, hit @ 0.38s):
    - Beat 1 (0.00-0.35s) Brace & Breech Lock: all iron tripod feet lock rigidly onto deck (0 lift!), heavy iron body
      settles tautly, brass blunderbuss barrel telescopes -6px inward locking breech, amber sight flares hot, bandana
      tails tug back tautly!
    - Beat 2 (0.36-0.56s) Believable Heavy Recoil: sharp +18px horizontal-backward recoil slide along deck with barrel
      kicking up ONLY a crisp weighted +13.5deg (-13.5deg CCW; front tripod feet lift a believable ~8px off carpet —
      heavy cast iron, NEVER a 35deg frog backflip!), barrel telescopes sharply back into carriage, crisp lineless
      gouache muzzle flash + dense billowing gouache gunsmoke (ZERO floating brown starburst sticks!).
    - Beat 3 (0.56-1.06s) Heavy Iron Slam & Reset: front tripod feet thud solidly back down (@ 0.60s) with crisp deck
      dust puff & muted dead-weight settle, heavy iron carriage smoothly returns forward to firing mark!
    """
    f = Frame()
    P = f.P
    f_idle0 = idle_loop(0.0)

    # Heavy cast-iron carriage suspension: taut lock brace -> sharp weighted kick -> solid floor slam -> smooth return
    dome_y = key(
        t,
        (0.00, 0.0), (0.16, -15.0), (0.35, -18.0),
        (0.41, 4.0), (0.48, 3.0),
        (0.60, -18.0), (0.68, -4.0), (0.78, -6.0), (0.94, 0.0), (1.06, 0.0),
    )
    dome_x = key(
        t,
        (0.00, 0.0), (0.24, -4.0), (0.36, -5.0),
        (0.42, 14.0), (0.50, 12.0),
        (0.62, 4.0), (0.86, 0.0), (1.06, 0.0),
    )
    # Weighted turret recoil pitch: ONLY -4.5deg on dome (+ -4.0deg tripod rock + -5.0deg barrel = -13.5deg total = +13.5deg up!)
    dome_r = key(
        t,
        (0.00, 0.0), (0.26, 1.4), (0.36, 1.5),
        (0.42, -4.5), (0.49, -4.0),
        (0.60, 2.2), (0.69, -0.6), (0.80, 0.4), (0.96, 0.0), (1.06, 0.0),
    )
    # Minimal mechanical shear (<= 1.0deg, rigid cast iron!)
    shx = key(t, (0.00, 0.0), (0.35, 0.6), (0.41, -0.9), (0.60, 0.5), (1.06, 0.0))

    # BELIEVABLE HEAVY RECOIL: rear-foot rock ONLY -4.0deg -> front tripod foot lifts ~8.0px (6..10px, NEVER 35deg frog backflip!)
    rock = key(
        t,
        (0.00, 0.0), (0.37, 0.0),
        (0.43, -4.0), (0.50, -3.5),
        (0.60, 0.0), (0.66, -1.0), (0.73, 0.0), (1.06, 0.0),
    )
    f.extra['rock_back_deg'] = rock

    # Sharp HORIZONTAL-BACKWARD recoil slide (+64.0 native px = +18.5px Spine world backward kick along deck!)
    skid_x = key(t, (0.00, 0.0), (0.37, 0.0), (0.44, 64.0), (0.56, 61.0), (0.64, 54.0), (0.94, 0.0), (1.06, 0.0))
    P.add('tripod_base', x=_s(skid_x))

    # Tripod feet lock rigidly onto deck during brace & absorb crisp slam @ 0.60s
    brace = hold(t, 0.06, 0.22, 0.34, 0.39) + 0.65 * bump(t, 0.58, 0.62, 0.76)
    P.add('foot_front', r=-3.5 * brace + 2.5 * bump(t, 0.40, 0.47, 0.58))
    P.add('foot_mid',   r=1.5 * bump(t, 0.40, 0.47, 0.58))
    P.add('foot_back',  r=3.5 * brace)

    # STRICTLY RIGID CAST-IRON DOME (sx=0, sy=0 -> ZERO rubber squish!)
    P.add('dome_body', x=_s(dome_x), y=_s(dome_y), r=dome_r, shx=shx)

    # Brass blunderbuss barrel telescopes -6px inward locking breech (0.00-0.36s) -> sharp recoil telescoping into carriage @ 0.38-0.52s!
    bar_x = key(
        t,
        (0.00, 0.0), (0.20, 18.0), (0.36, 20.5),       # Telescopes ~6px inward locking breech taut!
        (0.41, 32.0), (0.52, 26.0),                    # Sharp heavy hydraulic recoil into carriage!
        (0.66, 14.0), (0.84, 2.0), (0.94, -1.5), (1.06, 0.0),
    )
    bar_sx = key(
        t,
        (0.00, 0.0), (0.26, -0.035), (0.36, -0.042),
        (0.41, -0.095), (0.52, -0.075),
        (0.68, -0.038), (0.88, 0.0), (1.06, 0.0),
    )
    bar_sy = key(t, (0.00, 0.0), (0.36, 0.012), (0.41, 0.032), (0.52, 0.018), (0.72, 0.0), (1.06, 0.0))
    # Crisp weighted muzzle kick: -5.0deg local -> total world pitch = -4.0 - 4.5 - 5.0 = -13.5deg (+13.5deg up!)
    bar_r = key(t, (0.00, 0.0), (0.36, 0.0), (0.42, -5.0), (0.51, -3.8), (0.62, 2.6), (0.74, -0.8), (0.94, 0.0), (1.06, 0.0))
    P.add('blunderbuss_barrel', x=_s(bar_x), r=bar_r, sx=bar_sx, sy=bar_sy)

    # Amber sight flares hot focusing forward, recoils cleanly on blast
    P.add('optic_rim',
          x=_s(key(t, (0.00, 0.0), (0.34, -10.0), (0.42, 8.0), (0.62, -2.0), (1.06, 0.0))),
          r=key(t, (0.00, 0.0), (0.35, -1.0), (0.42, -5.5), (0.62, 2.8), (1.06, 0.0)))

    P.add('trolley_wheel', r=key(t, (0.00, 0.0), (0.34, 10.0), (0.44, -46.0), (0.74, -26.0), (1.06, 0.0)))
    P.add('trolley_hook_tip', r=key(t, (0.00, 0.0), (0.34, 6.0), (0.43, -28.0), (0.60, 18.0), (0.76, -8.0), (1.06, 0.0)))

    # Bandana tails tug tautly back during breech lock -> whip sharply from blast shockwave & snap on slam @ 0.60s!
    blast_w = bump(t, 0.37, 0.43, 0.68)
    slam_w = bump(t, 0.58, 0.64, 0.84)
    P.add('btail_t0', r=key(t, (0.00, 2.8), (0.32, -10.0), (0.42, -24.0), (0.54, 10.0), (0.64, 24.0), (0.84, -6.0), (1.06, 2.8)))
    P.add('btail_t1', r=-18.0 * blast_w + 18.0 * slam_w + 14.0 * kick_win(t, 0.40, 0.96, freq=4.2, damp=4.8))
    P.add('btail_t2', r=-14.0 * blast_w + 15.0 * slam_w + 18.0 * kick_win(t, 0.43, 0.98, freq=4.2, damp=4.6))
    P.add('btail_b0', r=key(t, (0.00, -2.4), (0.32, 10.0), (0.42, 22.0), (0.54, -8.0), (0.64, 20.0), (0.84, -5.0), (1.06, -2.4)))
    P.add('btail_b1', r=16.0 * blast_w + 14.0 * slam_w - 12.0 * kick_win(t, 0.40, 0.96, freq=4.2, damp=4.8))
    P.add('btail_b2', r=12.0 * blast_w + 12.0 * slam_w - 16.0 * kick_win(t, 0.43, 0.98, freq=4.2, damp=4.6))

    # ── Crisp Incandescent Lineless Gouache Muzzle Flash + Dense Billowing Gouache Gunsmoke (ZERO brown starburst sticks!) ──
    # Punchy brief flash (0.365..0.440s) so it NEVER lingers as a muddy half-transparent brown smudge during recoil!
    mf_a = bump(t, 0.365, 0.388, 0.440)
    mf_u = ease_out(seg(t, 0.365, 0.440))
    P.add('vfx_muzzle_flash', x=_s(4.0 - 20.0 * mf_u), sx=-0.10 + 0.56 * mf_u, sy=-0.08 + 0.50 * mf_u,
          r=lerp(-1.5, 4.0, mf_u))

    # Dense billowing lineless gouache gunsmoke rolling forward-left & curling upward out of the brass mouth!
    sa_a = ease(seg(t, 0.375, 0.420)) * (1.0 - ease_in(seg(t, 0.64, 0.96)))
    sa_u = ease_out(seg(t, 0.375, 0.96))
    P.add('vfx_smoke_a', x=_s(-16.0 - 205.0 * sa_u), y=_s(-4.0 + 78.0 * sa_u), r=38.0 * sa_u,
          sx=-0.30 + 1.25 * sa_u, sy=-0.30 + 1.18 * sa_u)

    sb_a = ease(seg(t, 0.395, 0.455)) * (1.0 - ease_in(seg(t, 0.68, 1.02)))
    sb_u = ease_out(seg(t, 0.395, 1.02))
    P.add('vfx_smoke_b', x=_s(-10.0 - 155.0 * sb_u), y=_s(8.0 + 126.0 * sb_u), r=-34.0 * sb_u,
          sx=-0.36 + 1.20 * sb_u, sy=-0.36 + 1.14 * sb_u)

    # Secondary dense muzzle smoke cloud (using reload_puff bone positioned near mouth via local offset? No, keep reload_puff on vent for breech puff!)
    rp_a = bump(t, 0.385, 0.44, 0.68)
    rp_u = ease_out(seg(t, 0.385, 0.68))
    P.add('vfx_reload_puff', x=_s(10.0 + 36.0 * rp_u), y=_s(32.0 + 96.0 * rp_u), r=18.0 * rp_u,
          sx=-0.28 + 0.68 * rp_u, sy=-0.28 + 0.64 * rp_u)

    # Heavy iron front-foot SLAM deck dust puff @ 0.60s!
    dd_a = bump(t, 0.59, 0.64, 0.88)
    dd_u = ease_out(seg(t, 0.59, 0.88))
    P.add('vfx_die_dust', x=_s(skid_x - 108.0), y=_s(18.0 * dd_u), sx=-0.36 + 0.72 * dd_u, sy=-0.46 + 0.54 * dd_u)

    P.add('shadow_b', x=_s(skid_x + 8.0 * bump(t, 0.38, 0.46, 0.60)),
          sx=-0.06 * bump(t, 0.38, 0.46, 0.60) + 0.06 * brace)

    w0 = 1.0 - ease(seg(t, 0.00, 0.06))
    we = ease(seg(t, 0.96, 1.06))
    if w0 > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, w0)
    if we > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, we)

    chg = hold(t, 0.06, 0.24, 0.44, 0.64)
    rgba = {}
    _hide_vfx(rgba)
    rgba['muzzle_flash'] = (1.0, 1.0, 1.0, clamp(mf_a))
    # pellet_streaks & muzzle_ring STRICTLY 0.0000 alpha!
    rgba['muzzle_smoke_a'] = (0.90, 0.88, 0.84, clamp(sa_a * 0.92))
    rgba['muzzle_smoke_b'] = (0.84, 0.82, 0.78, clamp(sb_a * 0.84))
    rgba['reload_puff'] = (0.64, 0.62, 0.58, clamp(rp_a * 0.52))
    rgba['die_dust'] = (0.95, 0.92, 0.87, clamp(dd_a * 0.78))
    rgba['optic_lens'] = (1.0, lerp(0.98, 0.76, chg), lerp(0.88, 0.30, chg), 1.0)
    rgba['optic_glow'] = (1.0, lerp(0.88, 0.60, chg), lerp(0.52, 0.16, chg),
                          clamp(f_idle0.extra['slot_rgba']['optic_glow'][3] + 0.68 * chg))
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, 0.88)
    f.extra['slot_rgba'] = rgba
    return f


def cast(t: float) -> Frame:
    """Load & Prime (0.96s):
    Barrel elevates smoothly +18deg (-18deg CCW: -3.5deg dome + -14.5deg barrel) -> two heavy mechanical breech-loading
    thuds (0.26s, 0.54s) with subtle weighted iron carriage settle + dark powder smoke puffs from top vent & brighter
    amber eye glow -> levels decisively with crisp mechanical gear-lock detent!
    """
    f = Frame()
    P = f.P
    f_idle0 = idle_loop(0.0)

    # Two heavy mechanical breech-loading thuds at t=0.26s and t=0.54s!
    thud1 = bump(t, 0.17, 0.26, 0.37)
    thud2 = bump(t, 0.45, 0.54, 0.66)
    thud = thud1 + 1.12 * thud2
    elev = hold(t, 0.06, 0.18, 0.66, 0.79)
    lock_snap = bump(t, 0.76, 0.82, 0.92)

    # Subtle weighted iron carriage settle (ZERO rubber dome squish: sx=0, sy=0!)
    P.add('dome_body',
          y=_s(-18.0 * thud + 4.0 * bump(t, 0.33, 0.41, 0.48) - 6.0 * lock_snap),
          r=-3.5 * elev + 1.8 * lock_snap)
    P.add('foot_front', r=-4.0 * thud, x=_s(-3.5 * thud))
    P.add('foot_back',  r=4.0 * thud,  x=_s(3.5 * thud))

    # Barrel elevates smoothly +18deg (-3.5deg dome + -14.5deg barrel = -18.0deg CCW!), rams breech twice, locks level!
    P.add('blunderbuss_barrel',
          r=-14.5 * elev + 2.4 * lock_snap,
          x=_s(15.0 * thud - 6.0 * lock_snap),
          sx=-0.048 * thud + 0.015 * lock_snap,
          sy=0.022 * thud)
    P.add('optic_rim', r=-11.0 * elev + 1.5 * lock_snap, x=_s(-6.5 * lock_snap))
    P.add('trolley_wheel', r=key(t, (0.00, 0.0), (0.26, -24.0), (0.54, -52.0), (0.82, -12.0), (0.96, 0.0)))
    P.add('trolley_hook_tip', r=12.0 * thud1 - 14.0 * thud2 + 8.0 * lock_snap)

    _bandana_wave(P, t, base_top=2.8 + 11.0 * thud, base_bot=-2.4 - 10.0 * thud, amp=1.45, freq=2.2, snap=0.85)

    # Dark powder smoke puffs venting cleanly from top brass valve on both loading thuds (0.26s & 0.54s)!
    if t < 0.46:
        pa = bump(t, 0.23, 0.30, 0.44)
        pu = ease_out(seg(t, 0.23, 0.44))
    else:
        pa = bump(t, 0.51, 0.59, 0.82)
        pu = ease_out(seg(t, 0.51, 0.82))
    P.add('vfx_reload_puff',
          x=_s(-14.0 + 38.0 * pu), y=_s(42.0 + 128.0 * pu), r=20.0 * pu,
          sx=-0.12 + 0.88 * pu, sy=-0.12 + 0.84 * pu)

    P.add('shadow_b', sx=0.06 * thud)

    w0 = 1.0 - ease(seg(t, 0.00, 0.06))
    we = ease(seg(t, 0.88, 0.96))
    if w0 > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, w0)
    if we > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, we)

    glow_w = clamp(0.68 * elev + 0.34 * thud)
    rgba = {}
    _hide_vfx(rgba)
    # Charcoal-ash black-powder smoke tint from top vent!
    rgba['reload_puff'] = (0.64, 0.61, 0.58, clamp(pa * 0.92))
    rgba['optic_lens'] = (1.0, lerp(0.98, 0.74, glow_w), lerp(0.88, 0.28, glow_w), 1.0)
    rgba['optic_glow'] = (1.0, lerp(0.88, 0.58, glow_w), lerp(0.52, 0.14, glow_w),
                          clamp(f_idle0.extra['slot_rgba']['optic_glow'][3] + 0.68 * glow_w))
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, 0.88)
    f.extra['slot_rgba'] = rgba
    return f


def hurt(t: float) -> Frame:
    """Weighted cast-iron knockback (0.42s): believable rear-foot tilt (~8px front lift), clang settle, optic flicker."""
    f = Frame()
    P = f.P
    f_idle0 = idle_loop(0.0)

    rec = key(t, (0.00, 0.0), (0.07, 1.0), (0.16, 0.74), (0.28, 0.0), (0.34, 0.18), (0.42, 0.0))
    k = kick_win(t, 0.03, 0.38, freq=7.5, damp=9.0)

    f.extra['rock_back_deg'] = -4.2 * rec
    P.add('tripod_base', x=_s(30.0 * rec + 5.0 * k))
    P.add('dome_body', r=-4.5 * rec - 1.5 * k, y=_s(-10.0 * bump(t, 0.23, 0.29, 0.38)), shx=-0.9 * rec)
    P.add('blunderbuss_barrel', r=-6.5 * rec + 2.5 * k, x=_s(14.0 * rec))
    P.add('optic_rim', r=-7.0 * rec, x=_s(8.0 * rec))
    P.add('trolley_hook_tip', r=-24.0 * rec + 10.0 * k)
    P.add('btail_t0', r=2.8 - 20.0 * rec + 8.0 * k)
    P.add('btail_b0', r=-2.4 + 18.0 * rec - 8.0 * k)
    P.add('shadow_b', x=_s(24.0 * rec))

    w0 = 1.0 - ease(seg(t, 0.00, 0.04))
    we = ease(seg(t, 0.34, 0.42))
    if w0 > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, w0)
    if we > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, we)

    flick = 0.20 if (0.04 < t < 0.13 or 0.17 < t < 0.22) else 1.0
    rgba = {}
    _hide_vfx(rgba)
    rgba['optic_lens'] = (flick, flick * 0.92, flick * 0.74, 1.0)
    rgba['optic_glow'] = (1.0, 0.84, 0.50, f_idle0.extra['slot_rgba']['optic_glow'][3] * flick)
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, 0.88)
    f.extra['slot_rgba'] = rgba
    return f


def die(t: float) -> Frame:
    """Weighted Nose-Dive Mechanical Collapse (1.08s — ZERO upside-down dead-turtle flip, ZERO cartoon smoke ring!):
    - Beat 1 (0.00-0.42s): Two short choked misfire puffs from barrel (0.14s, 0.30s) as amber optic sputters dark.
    - Beat 2 (0.38-0.84s): Front iron tripod legs buckle inward so heavy cast-iron dome slumps heavily nose-first
      forward (+24deg forward nose-dive!) resting its heavy brass blunderbuss muzzle flat onto the carpet @ 0.64s
      with a crisp carpet dust thud & ONE muted heavy settle (no bouncy roll!).
    - Thin grey smoke curls gently upward from the drooping barrel (0.64..1.05s), optic completely dark (0.0000).
    """
    f = Frame()
    P = f.P
    f_idle0 = idle_loop(0.0)

    shud = math.sin(TAU * 16.0 * t) * bump(t, 0.02, 0.18, 0.40)
    # Two short choked misfire puffs @ 0.14s and 0.30s
    misfire1 = bump(t, 0.08, 0.14, 0.23)
    misfire2 = bump(t, 0.24, 0.30, 0.39)
    misfire = misfire1 + 1.15 * misfire2

    # Front tripod legs buckle inward (0.36..0.52s) -> heavy cast-iron dome slumps nose-first forward @ 0.64s w/ ONE muted settle!
    buckle = ease(seg(t, 0.36, 0.54))
    slump = key(
        t,
        (0.00, 0.0), (0.36, 0.0), (0.48, 0.22), (0.64, 1.0),
        (0.73, 0.92), (0.84, 1.0), (1.08, 1.0),
    )

    # Forward nose-dive (+24deg CCW total on heavy cast-iron dome: +21deg tripod_base + +3deg dome_body = +24deg!)
    # Resting heavy brass blunderbuss muzzle flat onto carpet while keeping dome & feet cleanly at y >= 0!
    P.add('tripod_base',
          x=_s(lerp(0.0, -28.0, slump) + 4.0 * shud),
          y=_s(lerp(0.0, 22.0, slump)),
          r=lerp(0.0, 21.0, slump) + 2.0 * shud)
    P.add('dome_body',
          y=_s(-14.0 * misfire - 36.0 * slump),
          r=lerp(0.0, 3.0, slump) + 2.0 * buckle * (1.0 - slump) + 1.2 * shud)

    # Front iron tripod legs buckle visibly INWARD beneath the slumped cast-iron dome; rear leg stays bolted & tilts naturally!
    P.add('foot_front', r=lerp(0.0, 62.0, clamp(buckle * 0.65 + slump * 0.45)), x=_s(28.0 * slump), y=_s(38.0 * slump))
    P.add('foot_mid',   r=lerp(0.0, 36.0, slump), x=_s(12.0 * slump), y=_s(18.0 * slump))
    P.add('foot_back',  r=lerp(0.0, -20.0, slump), y=_s(-24.0 * slump))

    # Heavy brass blunderbuss barrel droops nose-first resting its flared brass muzzle flat onto the carpet!
    P.add('blunderbuss_barrel',
          x=_s(12.0 * misfire + 4.0 * slump),
          y=_s(-8.0 * slump),
          r=lerp(0.0, 25.0, slump) - 4.0 * misfire1 - 5.0 * misfire2)
    P.add('optic_rim', x=_s(6.0 * slump), r=lerp(0.0, 10.0, slump))
    P.add('trolley_wheel', r=key(t, (0.00, 0.0), (0.64, 58.0), (0.86, 72.0), (1.08, 72.0)))
    P.add('trolley_hook_tip', r=lerp(0.0, -34.0, slump) - 8.0 * bump(t, 0.63, 0.72, 0.86))

    # Bandana tails drape naturally forward-down over slumped dome
    P.add('btail_t0', r=lerp(2.8, 22.0, slump))
    P.add('btail_t1', r=lerp(-3.5, 14.0, slump))
    P.add('btail_t2', r=lerp(-7.0, 8.0, slump))
    P.add('btail_b0', r=lerp(-2.4, 16.0, slump))
    P.add('btail_b1', r=lerp(-5.5, 8.0, slump))
    P.add('btail_b2', r=lerp(-5.5, 4.0, slump))

    # Choked misfire puff #1 @ 0.14s (muzzle_smoke_a)
    c1_a = bump(t, 0.11, 0.17, 0.36)
    c1_u = ease_out(seg(t, 0.11, 0.36))
    P.add('vfx_smoke_a', x=_s(-14.0 - 68.0 * c1_u), y=_s(48.0 * c1_u), r=18.0 * c1_u,
          sx=-0.68 + 0.42 * c1_u, sy=-0.68 + 0.40 * c1_u)

    # Choked misfire puff #2 @ 0.30s -> then thin grey smoke curling gently UPWARD from the drooping barrel (0.64..1.05s)!
    if t < 0.58:
        c2_a = bump(t, 0.27, 0.33, 0.56)
        c2_u = ease_out(seg(t, 0.27, 0.56))
        P.add('vfx_smoke_b', x=_s(-16.0 - 76.0 * c2_u), y=_s(56.0 * c2_u), r=-22.0 * c2_u,
              sx=-0.64 + 0.44 * c2_u, sy=-0.64 + 0.42 * c2_u)
        smk_b_alpha = clamp(c2_a * 0.72)
    else:
        # Barrel world rotation is ~+49deg CCW, so local (+sin49, +cos49) points straight WORLD UP!
        ws_a = bump(t, 0.64, 0.78, 1.05)
        ws_u = ease_out(seg(t, 0.64, 1.05))
        # Curl gently upward in world space right out of the drooping muzzle mouth!
        ang = math.radians(49.0)
        wx, wy = -16.0 * math.sin(TAU * ws_u), 175.0 * ws_u
        lx = math.cos(ang) * wx + math.sin(ang) * wy
        ly = -math.sin(ang) * wx + math.cos(ang) * wy
        P.add('vfx_smoke_b', x=_s(-18.0 + lx), y=_s(22.0 + ly), r=-44.0 - 20.0 * ws_u,
              sx=-0.76 + 0.30 * ws_u, sy=-0.70 + 0.38 * ws_u)
        smk_b_alpha = clamp(ws_a * 0.64)

    # Crisp carpet dust thud directly beneath the heavy brass muzzle slam @ 0.64s!
    dd_a = bump(t, 0.62, 0.70, 0.96)
    dd_u = ease_out(seg(t, 0.62, 0.96))
    P.add('vfx_die_dust', x=_s(-142.0 - 24.0 * dd_u), y=_s(28.0 * dd_u),
          sx=-0.16 + 0.86 * dd_u, sy=-0.34 + 0.64 * dd_u)

    P.add('shadow_b', x=_s(lerp(0.0, -56.0, slump)), sx=lerp(0.0, 0.24, slump))

    # Amber eye sputters & dims strictly dark (0.0000 by t=0.46s!)
    if t < 0.05:
        on = 1.0
    elif t < 0.36:
        on = 1.0 if math.sin(TAU * 15.0 * t) > 0.0 else 0.12
    else:
        on = max(0.0, 1.0 - seg(t, 0.36, 0.46))

    w0 = 1.0 - ease(seg(t, 0.00, 0.05))
    if w0 > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, w0)

    rgba = {}
    _hide_vfx(rgba)
    rgba['muzzle_smoke_a'] = (0.82, 0.80, 0.78, clamp(c1_a * 0.68))
    rgba['muzzle_smoke_b'] = (0.78, 0.78, 0.78, smk_b_alpha)
    # muzzle_ring STRICTLY 0.0000 (ZERO cartoon smoke ring!)
    rgba['die_dust'] = (0.94, 0.91, 0.86, clamp(dd_a * 0.82))
    rgba['optic_lens'] = (1.0, 0.84, 0.52, clamp(on))
    rgba['optic_glow'] = (1.0, 0.78, 0.38, clamp(on * f_idle0.extra['slot_rgba']['optic_glow'][3]))
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, lerp(0.88, 0.80, slump))
    f.extra['slot_rgba'] = rgba
    return f


def power_up(t: float) -> Frame:
    """Load & Prime power-up alias of cast (0.96s)."""
    return cast(t)


def summon(t: float) -> Frame:
    """Weighted cast-iron turret lock-in & amber optic focus (0.70s — zero rubber dome squish!)."""
    f = Frame()
    P = f.P
    f_idle0 = idle_loop(0.0)
    sq = bump(t, 0.04, 0.20, 0.46)
    P.add('dome_body', y=_s(-20.0 * sq + 4.0 * bump(t, 0.38, 0.50, 0.66)),
          r=-3.5 * sq + 2.0 * bump(t, 0.38, 0.50, 0.66))
    P.add('foot_front', r=-5.0 * sq)
    P.add('foot_back',  r=5.0 * sq)
    P.add('blunderbuss_barrel', r=-12.0 * sq, x=_s(12.0 * sq - 8.0 * bump(t, 0.38, 0.50, 0.64)))
    P.add('optic_rim', x=_s(-8.0 * bump(t, 0.36, 0.50, 0.66)))
    _bandana_wave(P, t, base_top=2.8 + 11.0 * sq, base_bot=-2.4 - 11.0 * sq, amp=1.40, freq=2.2, snap=0.85)

    pa = bump(t, 0.20, 0.31, 0.52)
    pu = ease_out(seg(t, 0.20, 0.52))
    P.add('vfx_reload_puff', y=_s(78.0 * pu), sx=-0.42 + 0.68 * pu, sy=-0.42 + 0.64 * pu)

    w0 = 1.0 - ease(seg(t, 0.00, 0.06))
    we = ease(seg(t, 0.62, 0.70))
    if w0 > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, w0)
    if we > 0.0:
        f.P = blend_poses(f.P, f_idle0.P, we)

    rgba = {}
    _hide_vfx(rgba)
    rgba['reload_puff'] = (0.64, 0.62, 0.58, clamp(pa * 0.76))
    rgba['optic_lens'] = (1.0, 0.94, 0.76, 1.0)
    rgba['optic_glow'] = (1.0, 0.84, 0.46, clamp(f_idle0.extra['slot_rgba']['optic_glow'][3] + 0.46 * sq))
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, 0.88)
    f.extra['slot_rgba'] = rgba
    return f


def revive(t: float) -> Frame:
    """Righting cleanly back onto tripod from V3 nose-dive die(end) into idle_loop(0) (0.84s)."""
    dur = 0.84
    f_dead = die(ANIMS['die'][0])
    f_idle0 = idle_loop(0.0)
    w = ease(seg(t, 0.0, dur))
    f = Frame()
    f.P = blend_poses(f_dead.P, f_idle0.P, w)
    f.P.add('tripod_base', y=_s(14.0 * bump(t, 0.20, 0.48, 0.74)))
    rgba = {}
    _hide_vfx(rgba)
    eye_w = ease(seg(t, 0.26, 0.66))
    rgba['optic_lens'] = (1.0, 0.98, 0.88, eye_w)
    rgba['optic_glow'] = (1.0, 0.88, 0.52, eye_w * f_idle0.extra['slot_rgba']['optic_glow'][3])
    rgba['ground_shadow'] = (1.0, 1.0, 1.0, lerp(0.80, 0.88, w))
    f.extra['slot_rgba'] = rgba
    return f


FUNCS = {
    'idle_loop':     idle_loop,
    'zipline_slide': zipline_slide,
    'zipline_land':  zipline_land,
    'attack':        attack,
    'cast':          cast,
    'hurt':          hurt,
    'die':           die,
    'power_up':      power_up,
    'summon':        summon,
    'revive':        revive,
}
