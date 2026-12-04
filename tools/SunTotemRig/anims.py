"""Fluid V2.5 4-Tier Floating Stone + 4 Orbital Shard Choreography for ThingsSunTotem (日之图腾).

Overhauled with shape-preserving cubic Hermite splines (`key()`), damped spring rebounds (`kick()`),
anticipation holds, explosive 0.08-0.10s snaps, real squash-and-stretch, physical blast recoil,
curved 3D-foreshortened orbital shard arcs, and parabolic multi-bounce stone collapse physics!

Exact C# contract (`ThingsSunTotem` + `ThingsSpineMonster` — preserved identically):
  1. `idle_loop` (2.40s, loop=True)
  2. `cast`      (1.45s, loop=False, event `release` @ 0.62s) — 曜昼降临 (Crunch Hold -> Dawn Burst -> Stone Bounce)
  3. `attack`    (1.35s, loop=False, event `hit`     @ 0.54s) — 日冕灼击 (S-Arc Coil -> Discharge Snap -> Recoil!)
  4. `power_up`  (1.30s, loop=False, event `release` @ 0.58s) — Partner-Death Instant Dawn Surge!
  5. `defend`    (1.20s, loop=False, event `release` @ 0.52s) — 余晖敛芒 / 蓄耀 (Flare -> 3D Curved Ward Clack!)
  6. `hurt`      (0.55s, loop=False) — Crisp 0.06-0.08s Top-Heavy Shock Whip + Magnetic Shard Snap-Back!
  7. `die`       (1.15s, loop=False) — Parabolic Ballistic Collapse + Multi-Bounce Stone Clatters onto y = 0!
  8. `summon`    (0.80s, loop=False, COLD_START) — Staggered Levitation Assembly + Lively Overshoot Bounce!
  9. `revive`    (0.80s, loop=False, COLD_START) — Rekindle Amber Eyes + Staggered Rubble Overshoot Assembly!

Coordinate sign reminder (Spine Y-up, Sun Totem faces LEFT toward player):
  - `x < 0` : moves LEFT (forward toward the player!)
  - `x > 0` : moves RIGHT (recoil / lean back!)
  - `y > 0` : levitates UPWARD!
  - `r > 0` (CCW) : tilts stone top FORWARD/LEFT toward the player!
  - `r < 0` (CW)  : tilts stone top BACKWARD/RIGHT away from the player!
  - Every non-death clip matches `idle_loop(0)` to 0.00px at `t = dur` (and `t = 0` except COLD_START)!
"""
import math
from rigutil import Frame, TAU, clamp, bump, hold, kick, ease, ease_out, ease_in, seg, key

ANIMS = {
    'idle_loop': (2.40, True),
    'cast':      (1.45, False),
    'attack':    (1.35, False),
    'power_up':  (1.30, False),
    'defend':    (1.20, False),
    'hurt':      (0.55, False),
    'die':       (1.15, False),
    'summon':    (0.80, False),
    'revive':    (0.80, False),
}

EVENTS = {
    'cast':     [('release', 0.62)],
    'attack':   [('hit', 0.54)],
    'power_up': [('release', 0.58)],
    'defend':   [('release', 0.52)],
}

COLD_START = ('summon', 'revive')

SHARDS = ('shard_tl', 'shard_tr', 'shard_ml', 'shard_mr')
ARM_OF = {
    'shard_tl': 'arm_tl',
    'shard_tr': 'arm_tr',
    'shard_ml': 'arm_ml',
    'shard_mr': 'arm_mr',
}

# World rest positions of the 4 shards in Spine Y-up space (ORIGIN=(512, 1060))
SHARD_WORLD_REST = {
    'shard_tl': (-320.0, 914.0),
    'shard_tr': (+359.0, 901.0),
    'shard_ml': (-336.0, 604.0),
    'shard_mr': (+364.0, 602.0),
}

# Unit outward radial vectors from shard_orbit (511, 330) in Spine Y-up space
SHARD_RADIAL = {
    'shard_tl': (-0.866, +0.500),
    'shard_tr': (+0.903, +0.429),
    'shard_ml': (-0.936, -0.352),
    'shard_mr': (+0.944, -0.331),
}

# 90-degree staggered orbital phases for organic counter-balanced floating motion
SHARD_PHASE = {
    'shard_tl': 0.0,
    'shard_tr': 1.5708,
    'shard_mr': 3.1416,
    'shard_ml': 4.7124,
}


def set_slot_rgba(f, slot, r=1.0, g=1.0, b=1.0, a=1.0):
    f.extra.setdefault('slot_rgba', {})[slot] = (r, g, b, clamp(a))


def hide_lance(f):
    set_slot_rgba(f, 'fx_lance', 1.0, 1.0, 1.0, 0.0)
    f.P.add('lance_0', x=+60.0, sx=-0.55, sy=-0.40)


def apply_solar_halo(f, alpha, sx=1.0, sy=None, rot=0.0, y=0.0, rgb=(1.0, 0.96, 0.78)):
    if sy is None:
        sy = sx
    set_slot_rgba(f, 'solar_halo_glow', rgb[0], rgb[1], rgb[2], clamp(alpha))
    f.P.add('solar_halo', r=rot, y=y, sx=sx - 1.0, sy=sy - 1.0)


def damped_kick(t, t0, t_end, freq=4.8, damp=7.0, fade=0.14):
    """Damped spring rebound guaranteed strictly 0.0 at t <= t0 and t >= t_end."""
    if t <= t0 or t >= t_end:
        return 0.0
    tail = 1.0 - ease(seg(t, max(t0, t_end - fade), t_end))
    return kick(t, t0, freq=freq, damp=damp) * tail


def level_lance_rot(mask_r_deg, mask_sx=1.0, mask_sy=1.0):
    """Exact counter-rotation on lance_0 keeping fx_lance 0.00 deg razor-level even under mask squash/stretch."""
    rad = math.radians(mask_r_deg)
    return math.degrees(math.atan2(-math.sin(rad) * mask_sx, math.cos(rad) * mask_sy))


def apply_shard_radial(f, amount, arm_spread=0.0, piece_rot=0.0, scale_x=0.0, scale_y=None, twist=0.0, per_shard_lag=None):
    """Expand/contract all 4 orbiting shards along curved radial spiral arcs + balanced arm fan."""
    if scale_y is None:
        scale_y = scale_x
    rot_signs = {'shard_tl': +1.0, 'shard_tr': -1.0, 'shard_ml': -1.0, 'shard_mr': +1.0}
    arm_signs = {'shard_tl': -1.0, 'shard_tr': +1.0, 'shard_ml': +1.0, 'shard_mr': -1.0}
    for sname, (rx, ry) in SHARD_RADIAL.items():
        gain = per_shard_lag.get(sname, 1.0) if per_shard_lag else 1.0
        a_amt = amount * gain
        a_spr = arm_spread * gain
        a_rot = piece_rot * gain
        a_tw = twist * gain
        if abs(a_spr) > 1e-6:
            f.P.add(ARM_OF[sname], r=arm_signs[sname] * a_spr)
        tx, ty = -ry * a_tw, rx * a_tw
        f.P.add(
            sname,
            x=rx * a_amt + tx,
            y=ry * a_amt + ty,
            r=rot_signs[sname] * a_rot,
            sx=scale_x * gain,
            sy=scale_y * gain,
        )


def ballistic_drop(t, t0, t_hit, drop_h, bounces, pop_h=0.0):
    """True parabolic gravity drop + sharp-cusp multi-bounce stone clatter. Strictly >= -drop_h everywhere."""
    if t <= t0:
        return 0.0
    if t <= t_hit:
        u = (t - t0) / max(t_hit - t0, 1e-6)
        return pop_h * 4.0 * u * (1.0 - u) * (1.0 - u) - drop_h * (u * u)
    cur = t_hit
    for dur, amp in bounces:
        if t < cur + dur:
            u = (t - cur) / max(dur, 1e-6)
            return -drop_h + 4.0 * amp * u * (1.0 - u)
        cur += dur
    return -drop_h


def idle_pose(f, t, strength=1.0, fx=True):
    """Rich, weighty, hypnotic ancient stone levitation with staggered traveling wave & 3D elliptical shard orbit.

    Strictly periodic over T = 2.40s: idle_pose(0.0) == idle_pose(2.40).
    """
    T = 2.40
    w = TAU * t / T

    # Weighty levitation core with subtle 2nd harmonic hang-time at apex
    f.P.add(
        'hover_core',
        x=4.2 * math.sin(w + 0.45) * strength,
        y=(14.5 * math.sin(w) + 2.2 * math.sin(2.0 * w - 0.50)) * strength,
    )

    # Deeper staggered traveling wave (0.00s -> 0.18s -> 0.36s -> 0.54s upward through the stone stack!)
    ph_k = w
    ph_p = w - 0.18 * TAU / T
    ph_m = w - 0.36 * TAU / T
    ph_c = w - 0.54 * TAU / T

    # Keystone anchors the traveling levitation wave at base
    f.P.add(
        'keystone',
        x=-2.2 * math.sin(ph_k - 0.30) * strength,
        y=(11.5 * math.sin(ph_k) + 1.4 * math.sin(2.0 * ph_k - 0.40)) * strength,
        r=2.8 * math.sin(ph_k + 0.35) * strength,
    )

    # Pillar block lags 0.18s with heavy solemn counter-tilt
    f.P.add(
        'pillar_block',
        x=3.4 * math.sin(ph_p + 0.40) * strength,
        y=(14.0 * math.sin(ph_p) + 1.6 * math.sin(2.0 * ph_p - 0.40)) * strength,
        r=2.3 * math.sin(ph_p - 0.25) * strength,
    )

    # Solar mask lags 0.36s with hypnotic solemn gaze sway & micro-breathing volume
    f.P.add(
        'solar_mask',
        x=-5.2 * math.sin(ph_m + 0.25) * strength,
        y=(17.5 * math.sin(ph_m) + 2.0 * math.sin(2.0 * ph_m - 0.40)) * strength,
        r=3.2 * math.sin(ph_m - 0.40) * strength,
        sx=0.011 * math.sin(ph_m - 0.30) * strength,
        sy=-0.009 * math.sin(ph_m - 0.30) * strength,
    )

    # Sun crown lags 0.54s hovering majestically above the idol face
    f.P.add(
        'sun_crown',
        x=4.0 * math.sin(ph_c - 0.20) * strength,
        y=(22.0 * math.sin(ph_c) + 2.6 * math.sin(2.0 * ph_c - 0.40)) * strength,
        r=-3.8 * math.sin(ph_c + 0.25) * strength,
        sy=0.012 * math.sin(ph_c) * strength,
    )

    # 4 orbiting sun-shards tracing tilted 3D-foreshortened ellipses around the monolith
    f.P.add('shard_orbit', r=2.8 * math.sin(w - 0.55) * strength, y=4.0 * math.sin(w - 0.35) * strength)
    arm_signs = {'shard_tl': +1.0, 'shard_tr': -1.0, 'shard_ml': -1.0, 'shard_mr': +1.0}
    side_signs = {'shard_tl': -1.0, 'shard_tr': +1.0, 'shard_ml': -1.0, 'shard_mr': +1.0}
    for sname in SHARDS:
        ph = SHARD_PHASE[sname]
        cs = math.cos(w + ph)
        sn = math.sin(w + ph)
        # Orbital arm swing + tilted 3D elliptical path + rhythmic perspective depth pulse on sx!
        f.P.add(ARM_OF[sname], r=5.4 * arm_signs[sname] * sn * strength)
        f.P.add(
            sname,
            x=(22.0 * cs + 4.5 * sn) * strength,
            y=(15.0 * sn - 5.2 * cs * side_signs[sname]) * strength,
            r=8.2 * math.sin(w + ph - 0.50) * strength,
            sx=0.068 * cs * strength,
            sy=0.024 * sn * strength,
        )

    # Warm living molten-ember heartbeat in sunken eye sockets
    pulse = 0.5 + 0.5 * math.sin(w + 0.25)
    ember = 0.28 + 0.28 * (pulse ** 1.35)
    f.glow['eye_ember_glow'] = ember * strength + 0.28 * (1.0 - strength)

    if fx:
        apply_solar_halo(f, alpha=0.0, sx=0.88, sy=0.88)
        hide_lance(f)


# ------------------------------------------------------------------
# 1. idle_loop (2.40s, loop=True)
# ------------------------------------------------------------------
def anim_idle(t):
    f = Frame()
    idle_pose(f, t, 1.0, fx=True)
    return f


# ------------------------------------------------------------------
# 2. cast (1.45s, event release @ 0.62s) — 曜昼降临 (Dawn Awakening!)
# ------------------------------------------------------------------
def anim_cast(t):
    f = Frame()
    D = 1.45
    env = hold(t, 0.0, 0.08, 1.32, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    # Phase 1 (0.00..0.44s): Heavy magnetic crunch + tense seismic hold (0.22..0.44s)
    crunch = key(t, (0.00, 0.0), (0.14, 0.78), (0.22, 1.00), (0.43, 1.04), (0.50, 0.0), (D, 0.0))

    # Phase 2 (0.44..0.62s): Explosive 0.10s Dawn burst peaking dead-on at 0.62s with radiant apex hang
    burst = key(t, (0.00, 0.0), (0.44, 0.0), (0.54, 0.92), (0.62, 1.00), (0.71, 0.94), (0.92, 0.0), (D, 0.0))
    burst_snap = key(t, (0.00, 0.0), (0.45, 0.0), (0.54, 1.00), (0.62, 0.88), (0.74, 0.0), (D, 0.0))
    peak_flash = key(t, (0.00, 0.0), (0.48, 0.0), (0.62, 1.00), (0.76, 0.0), (D, 0.0))

    # Escalating seismic shudder during crunch hold (0.20..0.45s) & dawn ignition peak
    shudder_env = key(t, (0.00, 0.0), (0.18, 0.0), (0.26, 0.55), (0.43, 1.00), (0.50, 0.30),
                      (0.62, 0.75), (0.74, 0.0), (D, 0.0))
    tremor = shudder_env * (0.65 * math.sin(t * 72.0) + 0.35 * math.sin(t * 47.0))

    # Phase 3 (0.74..1.45s): Staggered weighted stone clack & damped rebound (keystone -> pillar -> mask -> crown!)
    clack_k = key(t, (0.00, 0.0), (0.80, 0.0), (0.90, -14.0), (1.03, +5.0), (1.18, -1.5), (D, 0.0)) \
        - 7.0 * damped_kick(t, 0.88, D, freq=4.8, damp=7.5, fade=0.14)
    clack_p = key(t, (0.00, 0.0), (0.86, 0.0), (0.96, -16.0), (1.09, +5.5), (1.24, -1.5), (D, 0.0)) \
        - 8.0 * damped_kick(t, 0.94, D, freq=4.6, damp=7.2, fade=0.14)
    clack_m = key(t, (0.00, 0.0), (0.92, 0.0), (1.02, -18.0), (1.16, +6.5), (1.30, -1.8), (D, 0.0)) \
        - 9.0 * damped_kick(t, 1.00, D, freq=4.4, damp=7.0, fade=0.14)
    clack_c = key(t, (0.00, 0.0), (0.98, 0.0), (1.09, -21.0), (1.23, +7.5), (1.36, -1.5), (D, 0.0)) \
        - 10.0 * damped_kick(t, 1.07, D, freq=4.2, damp=6.8, fade=0.13)

    # Landing micro-squash on stone clack impact
    land_sq_m = key(t, (0.00, 0.0), (0.95, 0.0), (1.03, 1.0), (1.16, 0.0), (D, 0.0))
    land_sq_c = key(t, (0.00, 0.0), (1.01, 0.0), (1.10, 1.0), (1.23, 0.0), (D, 0.0))

    # Master monolith vertical drive: heavy -24px sink during crunch -> +38px Dawn surge -> weighty settle!
    core_y = key(t, (0.00, 0.0), (0.20, -24.0), (0.43, -26.0), (0.54, +34.0), (0.62, +38.0),
                 (0.73, +32.0), (0.96, -10.0), (1.14, +4.0), (D, 0.0))
    core_x = key(t, (0.00, 0.0), (0.22, +11.0), (0.43, +12.0), (0.56, -10.0), (0.62, -9.0),
                 (0.76, -6.0), (1.04, +3.0), (D, 0.0))
    f.P.add('hover_core', x=core_x + 3.2 * tremor, y=core_y + 2.2 * tremor)

    # Keystone clamps UP during crunch, then SLAMS DOWN (-34px) anchoring the Dawn column!
    k_y = key(t, (0.00, 0.0), (0.22, +18.0), (0.43, +20.0), (0.53, -36.0), (0.62, -32.0),
              (0.74, -26.0), (0.88, 0.0), (D, 0.0)) + clack_k
    f.P.add(
        'keystone',
        x=4.0 * crunch + 1.8 * tremor,
        y=k_y,
        r=-4.0 * crunch - 5.0 * burst + 1.5 * damped_kick(t, 0.88, D, freq=4.8, damp=7.5),
        sx=0.055 * crunch - 0.035 * burst_snap + 0.025 * land_sq_m,
        sy=-0.050 * crunch + 0.040 * burst_snap - 0.022 * land_sq_m,
    )

    # Pillar block compresses tightly, then rises slightly as glowing energy pours through the seam
    p_y = key(t, (0.00, 0.0), (0.22, +6.0), (0.43, +7.0), (0.54, +8.0), (0.62, +6.0),
              (0.75, +4.0), (0.92, 0.0), (D, 0.0)) + clack_p
    f.P.add(
        'pillar_block',
        x=6.0 * crunch - 2.5 * burst + 2.2 * tremor,
        y=p_y,
        r=-3.0 * crunch + 3.5 * burst - 1.8 * damped_kick(t, 0.94, D, freq=4.6, damp=7.2),
        sx=0.052 * crunch - 0.038 * burst_snap + 0.024 * land_sq_m,
        sy=-0.048 * crunch + 0.048 * burst_snap - 0.022 * land_sq_m,
    )

    # Solar mask clamps down & squashes, then SHOOTS UP & glares forward with real vertical stretch!
    m_y = key(t, (0.00, 0.0), (0.22, -12.0), (0.43, -14.0), (0.55, +38.0), (0.62, +36.0),
              (0.74, +30.0), (0.96, 0.0), (D, 0.0)) + clack_m
    f.P.add(
        'solar_mask',
        x=5.0 * crunch - 16.0 * burst + 2.5 * tremor,
        y=m_y,
        r=-5.5 * crunch + 8.5 * burst + 2.2 * damped_kick(t, 1.00, D, freq=4.4, damp=7.0),
        sx=0.055 * crunch - 0.055 * burst_snap + 0.028 * peak_flash + 0.032 * land_sq_m,
        sy=-0.050 * crunch + 0.075 * burst_snap + 0.022 * peak_flash - 0.028 * land_sq_m,
    )

    # Sun crown clamps hardest, then ROCKETS HIGHEST (+78px) revealing golden light through the eyelet!
    c_y = key(t, (0.00, 0.0), (0.22, -24.0), (0.43, -27.0), (0.56, +82.0), (0.62, +78.0),
              (0.75, +68.0), (1.02, 0.0), (D, 0.0)) + clack_c
    f.P.add(
        'sun_crown',
        x=8.0 * crunch - 8.0 * burst + 3.0 * tremor,
        y=c_y,
        r=-7.0 * crunch + 5.5 * burst - 3.0 * damped_kick(t, 1.07, D, freq=4.2, damp=6.8),
        sx=0.050 * crunch - 0.055 * burst_snap + 0.022 * peak_flash + 0.030 * land_sq_c,
        sy=-0.048 * crunch + 0.075 * burst_snap + 0.020 * peak_flash - 0.026 * land_sq_c,
    )

    # 4 sun-shards swoop INWARD along curved orbital paths during crunch hold (clean gap between tl/ml & tr/mr!),
    # then WHIP radially outward along twisting spiral arcs with rotational overshoot + damped orbit settle!
    sh_rad = key(t, (0.00, 0.0), (0.20, -48.0), (0.43, -54.0), (0.55, +96.0), (0.62, +88.0),
                 (0.75, +78.0), (1.04, -12.0), (1.24, +5.0), (D, 0.0))
    sh_arm = key(t, (0.00, 0.0), (0.22, -3.5), (0.43, -4.5), (0.56, +10.5), (0.64, +8.0),
                 (0.80, +6.0), (1.08, -2.5), (1.26, +1.0), (D, 0.0))
    sh_rot = key(t, (0.00, 0.0), (0.22, -20.0), (0.43, -24.0), (0.56, +40.0), (0.64, +30.0),
                 (0.80, +22.0), (1.08, -9.0), (1.28, +3.5), (D, 0.0))
    sh_tw = key(t, (0.00, 0.0), (0.18, -24.0), (0.43, -18.0), (0.54, +32.0), (0.64, +14.0),
                (0.92, -12.0), (1.22, +3.0), (D, 0.0))
    sh_sx = key(t, (0.00, 0.0), (0.22, -0.055), (0.43, -0.060), (0.55, +0.085), (0.64, +0.065),
                (0.96, -0.020), (D, 0.0))
    sh_sy = key(t, (0.00, 0.0), (0.22, +0.030), (0.43, +0.035), (0.55, +0.070), (0.64, +0.058),
                (0.96, -0.015), (D, 0.0))

    f.P.add('shard_orbit', r=-8.0 * crunch + 12.0 * burst + 2.5 * damped_kick(t, 0.54, D, freq=4.5, damp=6.5),
            y=-10.0 * crunch + 18.0 * burst)
    apply_shard_radial(
        f,
        amount=sh_rad,
        arm_spread=sh_arm,
        piece_rot=sh_rot,
        scale_x=sh_sx,
        scale_y=sh_sy,
        twist=sh_tw,
    )

    # Molten ember heat rises violently through the hold, blinding at 0.62s Dawn Burst!
    heat_build = key(t, (0.00, 0.0), (0.22, 0.45), (0.44, 0.78), (0.62, 1.00), (0.85, 0.45), (1.28, 0.0), (D, 0.0))
    f.glow['eye_ember_glow'] = clamp(0.28 + 0.72 * heat_build + 0.15 * peak_flash)

    # Additive golden dawn column & halo blooms dramatically behind the separated stone tiers (0 at rest!)
    halo_a = key(t, (0.00, 0.0), (0.24, 0.24), (0.44, 0.44), (0.55, 0.96), (0.62, 1.00),
                 (0.76, 0.72), (1.16, 0.0), (D, 0.0))
    apply_solar_halo(
        f,
        alpha=halo_a,
        sx=0.76 - 0.14 * crunch + 0.62 * burst + 0.14 * peak_flash,
        sy=0.80 - 0.10 * crunch + 0.68 * burst + 0.14 * peak_flash,
        rot=-10.0 * crunch + 24.0 * burst,
        y=+22.0 * burst,
        rgb=(1.0, 0.89 + 0.09 * peak_flash, 0.50 + 0.30 * peak_flash),
    )

    warm = 0.16 * peak_flash
    for tier in ('keystone', 'pillar_block', 'solar_mask', 'sun_crown'):
        set_slot_rgba(f, tier, 1.0, 1.0 - 0.02 * warm, 1.0 - 0.11 * warm, 1.0)
    hide_lance(f)
    return f


# ------------------------------------------------------------------
# 3. attack (1.35s, event hit @ 0.54s) — 日冕灼击 (Solar Flare Lance!)
# ------------------------------------------------------------------
def anim_attack(t):
    f = Frame()
    D = 1.35
    env = hold(t, 0.0, 0.08, 1.22, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    # Curved S-Arc Windup (0.00..0.30s) -> Tense Focusing Aim Hold (0.30..0.42s)
    # -> 0.09-0.12s Explosive Discharge Snap peaking DEAD-ON @ 0.54s
    # -> REAL Physical Blast Recoil Kickback (0.55..0.76s, cascading down mask/crown -> pillar -> keystone!)
    # -> Damped Weighted Stone Settle (0.85..1.35s)

    aim_tremor = key(t, (0.00, 0.0), (0.24, 0.0), (0.32, 0.65), (0.42, 1.00), (0.47, 0.0), (D, 0.0)) \
        * (0.6 * math.sin(t * 76.0) + 0.4 * math.sin(t * 51.0))
    blast_tremor = key(t, (0.00, 0.0), (0.48, 0.0), (0.54, 1.00), (0.65, 0.45), (0.76, 0.0), (D, 0.0)) \
        * math.sin(t * 68.0)

    # Shared hover core drive: coils back & up -> plunges forward/down @ 0.54s -> kicks back -> settles
    hc_x = key(t, (0.00, 0.0), (0.28, +18.0), (0.42, +20.0), (0.54, -22.0), (0.69, +20.0),
               (0.92, -6.0), (1.12, +2.0), (D, 0.0))
    hc_y = key(t, (0.00, 0.0), (0.18, +12.0), (0.30, +16.0), (0.42, +14.0), (0.54, -10.0),
               (0.70, -14.0), (0.94, +5.0), (D, 0.0))
    f.P.add('hover_core', x=hc_x + 2.2 * aim_tremor + 3.2 * blast_tremor, y=hc_y + 1.5 * aim_tremor)

    # 1. Keystone: anchors low counterweight during coil, snaps forward first, catches recoil +0.08s later
    k_x = key(t, (0.00, 0.0), (0.26, +12.0), (0.40, +13.0), (0.51, -14.0), (0.75, +14.0),
              (0.96, -4.0), (1.15, +1.5), (D, 0.0))
    k_y = key(t, (0.00, 0.0), (0.26, -12.0), (0.40, -13.0), (0.51, -8.0), (0.75, -14.0),
              (0.96, +4.0), (D, 0.0))
    k_r = key(t, (0.00, 0.0), (0.26, -4.5), (0.40, -5.0), (0.51, +5.5), (0.75, -4.5),
              (0.96, +1.6), (D, 0.0))
    f.P.add('keystone', x=k_x, y=k_y, r=k_r)

    # 2. Pillar block: coils back-up -> whips forward -> catches blast recoil +0.05s AFTER mask (peak @ 0.73s!)
    p_x = key(t, (0.00, 0.0), (0.28, +28.0), (0.41, +30.0), (0.525, -34.0), (0.73, +26.0),
              (0.94, -8.0), (1.13, +3.0), (D, 0.0)) + 4.5 * damped_kick(t, 0.72, D, freq=4.5, damp=7.0)
    p_y = key(t, (0.00, 0.0), (0.16, +10.0), (0.28, +8.0), (0.41, +6.0), (0.525, -5.0),
              (0.73, -12.0), (0.94, +5.0), (D, 0.0))
    p_r = key(t, (0.00, 0.0), (0.28, -9.0), (0.41, -9.5), (0.525, +10.0), (0.73, -7.8),
              (0.94, +2.8), (D, 0.0)) - 1.8 * damped_kick(t, 0.72, D, freq=4.5, damp=7.0)
    f.P.add('pillar_block', x=p_x, y=p_y, r=p_r)

    # 3. Solar mask: S-Arc back & up (+52, +24), locked hold 0.30..0.42s -> VIOLENT DOWN-FORWARD SNAP @ 0.54s
    #    with impact stretch (sx +0.08, sy -0.06) -> PHYSICAL BLAST RECOIL (+44px, -13.5 deg @ 0.68s)!
    m_x = key(t, (0.00, 0.0), (0.15, +24.0), (0.30, +52.0), (0.42, +54.0), (0.54, -64.0),
              (0.56, -56.0), (0.68, +44.0), (0.90, -11.0), (1.10, +3.5), (D, 0.0)) \
        + 6.5 * damped_kick(t, 0.68, D, freq=4.6, damp=7.2)
    m_y = key(t, (0.00, 0.0), (0.16, +18.0), (0.30, +24.0), (0.42, +22.0), (0.54, -12.0),
              (0.68, +12.0), (0.86, -12.0), (1.06, +4.0), (D, 0.0))
    mask_r = key(t, (0.00, 0.0), (0.30, -13.5), (0.42, -14.2), (0.54, +14.5),
                 (0.68, -13.5), (0.90, +4.2), (1.10, -1.4), (D, 0.0)) \
        - 2.6 * damped_kick(t, 0.68, D, freq=4.6, damp=7.2)
    m_sx = key(t, (0.00, 0.0), (0.30, -0.032), (0.42, -0.036), (0.54, +0.080),
               (0.60, +0.040), (0.69, -0.052), (0.90, +0.015), (D, 0.0))
    m_sy = key(t, (0.00, 0.0), (0.30, +0.034), (0.42, +0.038), (0.54, -0.060),
               (0.60, -0.025), (0.69, +0.050), (0.90, -0.014), (D, 0.0))
    f.P.add('solar_mask', x=m_x + 1.8 * aim_tremor, y=m_y, r=mask_r, sx=m_sx, sy=m_sy)

    # 4. Sun crown: lags +0.015s for top-heavy whip snap & strong backward blast kick (+60px, -18.5 deg @ 0.70s!)
    c_x = key(t, (0.00, 0.0), (0.16, +34.0), (0.32, +68.0), (0.43, +72.0), (0.55, -76.0),
              (0.70, +60.0), (0.93, -15.0), (1.12, +5.0), (D, 0.0)) \
        + 8.5 * damped_kick(t, 0.70, D, freq=4.3, damp=6.8)
    c_y = key(t, (0.00, 0.0), (0.18, +26.0), (0.32, +38.0), (0.43, +36.0), (0.55, +4.0),
              (0.70, +24.0), (0.90, -16.0), (1.10, +5.0), (D, 0.0))
    c_r = key(t, (0.00, 0.0), (0.32, -19.5), (0.43, -20.5), (0.55, +18.0),
              (0.70, -18.5), (0.93, +5.5), (1.12, -1.8), (D, 0.0)) \
        - 3.4 * damped_kick(t, 0.70, D, freq=4.3, damp=6.8)
    c_sx = key(t, (0.00, 0.0), (0.32, -0.028), (0.43, -0.032), (0.55, +0.065),
               (0.70, -0.045), (0.93, +0.014), (D, 0.0))
    c_sy = key(t, (0.00, 0.0), (0.32, +0.030), (0.43, +0.034), (0.55, -0.050),
               (0.70, +0.044), (0.93, -0.012), (D, 0.0))
    f.P.add('sun_crown', x=c_x + 2.4 * aim_tremor, y=c_y, r=c_r, sx=c_sx, sy=c_sy)

    # 4 shards swoop along curved arcs into flanking solar focusing-lens positions during coil & hold (0.30..0.42s),
    # 100% clear of the coiled crown/mask & clear of the railgun firing lane, then WHIP outward in blast recoil!
    w_lens = key(t, (0.00, 0.0), (0.16, 0.62), (0.30, 1.00), (0.42, 1.02), (0.51, 0.0), (D, 0.0))
    b_kick = key(t, (0.00, 0.0), (0.44, 0.0), (0.54, 0.88), (0.65, 1.10), (0.77, 0.72),
                 (0.98, -0.16), (1.16, +0.05), (D, 0.0))
    lens_arc = key(t, (0.00, 0.0), (0.16, 1.0), (0.32, 0.0), (0.44, 0.0), (0.56, -0.8),
                   (0.78, 0.0), (1.00, 0.45), (D, 0.0))

    focus_vec = {
        'shard_tl': (-52.0, -34.0, +24.0, +8.0),
        'shard_ml': (-62.0, -18.0, -22.0, -8.0),
        'shard_tr': (+14.0, +34.0, +20.0, -6.0),
        'shard_mr': (+22.0, -14.0, -20.0, +6.0),
    }
    recoil_vec = {
        'shard_tl': (-28.0, +78.0, -28.0, -8.0),
        'shard_ml': (-36.0, -82.0, +30.0, +8.0),
        'shard_tr': (+76.0, +52.0, -30.0, +9.0),
        'shard_mr': (+84.0, -48.0, +28.0, -9.0),
    }
    f.P.add('shard_orbit', r=-5.0 * w_lens + 6.0 * b_kick)
    for sname in SHARDS:
        fx_w, fy_w, fr_w, fa_w = focus_vec[sname]
        fx_b, fy_b, fr_b, fa_b = recoil_vec[sname]
        rx, ry = SHARD_RADIAL[sname]
        # Curved orbital arc bow + 3D edge-turn foreshortening during swing!
        f.P.add(ARM_OF[sname], r=fa_w * w_lens + fa_b * b_kick)
        f.P.add(
            sname,
            x=fx_w * w_lens + fx_b * b_kick + (-ry * 22.0) * lens_arc,
            y=fy_w * w_lens + fy_b * b_kick + (rx * 22.0) * lens_arc,
            r=fr_w * w_lens + fr_b * b_kick + 4.5 * damped_kick(t, 0.64, D, freq=4.8, damp=6.8),
            sx=-0.065 * abs(lens_arc) + 0.055 * b_kick,
            sy=0.030 * b_kick,
        )

    # Glowing eyes & solar halo charge up through focus lock, blinding right at 0.54s hit!
    charge = key(t, (0.00, 0.0), (0.30, 0.64), (0.42, 0.78), (0.54, 1.00), (0.72, 0.45), (1.12, 0.0), (D, 0.0))
    hit_flash = key(t, (0.00, 0.0), (0.45, 0.0), (0.54, 1.00), (0.70, 0.0), (D, 0.0))
    f.glow['eye_ember_glow'] = clamp(0.28 + 0.72 * charge + 0.20 * hit_flash)
    apply_solar_halo(
        f,
        alpha=clamp(0.22 * w_lens + 0.86 * hit_flash),
        sx=0.80 - 0.08 * w_lens + 0.52 * hit_flash,
        sy=0.84 - 0.06 * w_lens + 0.44 * hit_flash,
        rot=-8.0 * w_lens + 22.0 * hit_flash,
        rgb=(1.0, 0.91 + 0.07 * hit_flash, 0.52 + 0.28 * hit_flash),
    )

    # V2.5 Lineless Painterly 3-Bone `fx_lance`: fast-in explosive elongation (0.45..0.54s),
    # energetic plasma flutter across lance_1/lance_2, exact 0.00 deg level flight, clean vaporizing taper!
    lance_alpha = key(t, (0.00, 0.0), (0.43, 0.0), (0.47, 0.92), (0.54, 1.00),
                      (0.60, 0.94), (0.70, 0.22), (0.76, 0.0), (D, 0.0))
    if lance_alpha <= 1e-4:
        hide_lance(f)
    else:
        # Fast-in explosive streak leftward from solar_mask face (+16 -> -275), full extension right at 0.54s!
        lx = key(t, (0.43, +24.0), (0.48, -68.0), (0.54, -205.0), (0.62, -268.0), (0.76, -310.0))
        lsx = key(t, (0.43, 0.30), (0.48, 0.88), (0.54, 1.32), (0.60, 1.24), (0.76, 0.96))
        # Blazing fat core on impact -> clean vaporizing needle taper as beam dissipates!
        lsy = key(t, (0.43, 0.58), (0.48, 1.02), (0.54, 1.18), (0.61, 0.86), (0.76, 0.16))
        set_slot_rgba(f, 'fx_lance', 1.0, 0.99, 0.90 + 0.08 * hit_flash, clamp(lance_alpha))

        # Exact shear-compensated counter-rotation so the solar lance flies dead-level 0.00 deg straight LEFT!
        level_r = level_lance_rot(mask_r, 1.0 + m_sx, 1.0 + m_sy)
        # Energetic plasma flutter whipping down lance_1 -> lance_2!
        flut = key(t, (0.43, 0.0), (0.49, 1.0), (0.60, 0.85), (0.76, 0.0))
        w1 = 5.4 * math.sin(t * 50.0) * flut
        w2 = -6.8 * math.sin(t * 50.0 - 1.15) * flut
        f.P.add('lance_0', r=level_r, x=lx, y=+6.0 * hit_flash, sx=lsx - 1.0, sy=lsy - 1.0)
        f.P.add('lance_1', r=w1, sx=0.07 * hit_flash, sy=0.08 * math.sin(t * 54.0) * flut)
        f.P.add('lance_2', r=w2, sx=0.10 * hit_flash, sy=-0.06 * math.sin(t * 54.0 - 0.8) * flut)
    return f


# ------------------------------------------------------------------
# 4. power_up (1.30s, event release @ 0.58s) — Partner-Death Instant Dawn Surge!
# ------------------------------------------------------------------
def anim_power_up(t):
    f = Frame()
    D = 1.30
    env = hold(t, 0.0, 0.08, 1.16, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    # Heavy crush coil (y -34, tight clamp, tense seismic shudder 0.22..0.42s)
    # -> Explosive skyward Dawn eruption peaking DEAD-ON @ 0.58s (dramatic +56px height surge, wide 4-tier split,
    #    blinding golden column & spinning solar shard crown, heavy damped stone bounce settle!)
    coil = key(t, (0.00, 0.0), (0.15, 0.82), (0.22, 1.00), (0.42, 1.06), (0.49, 0.0), (D, 0.0))
    surge = key(t, (0.00, 0.0), (0.42, 0.0), (0.52, 0.94), (0.58, 1.00), (0.70, 0.92), (0.90, 0.0), (D, 0.0))
    surge_snap = key(t, (0.00, 0.0), (0.43, 0.0), (0.52, 1.00), (0.58, 0.90), (0.72, 0.0), (D, 0.0))
    peak_flash = key(t, (0.00, 0.0), (0.46, 0.0), (0.58, 1.00), (0.75, 0.0), (D, 0.0))

    quake_env = key(t, (0.00, 0.0), (0.16, 0.0), (0.24, 0.70), (0.42, 1.05), (0.48, 0.45),
                    (0.58, 0.95), (0.72, 0.0), (D, 0.0))
    quake = quake_env * (0.60 * math.sin(t * 76.0) + 0.40 * math.sin(t * 49.0))

    # Staggered heavy stone landing bounces after skyward surge
    settle_k = key(t, (0.00, 0.0), (0.76, 0.0), (0.86, -15.0), (0.99, +5.5), (1.12, -1.5), (D, 0.0)) \
        - 8.0 * damped_kick(t, 0.85, D, freq=5.0, damp=7.8, fade=0.12)
    settle_p = key(t, (0.00, 0.0), (0.81, 0.0), (0.91, -17.0), (1.04, +6.0), (1.16, -1.5), (D, 0.0)) \
        - 9.0 * damped_kick(t, 0.90, D, freq=4.8, damp=7.5, fade=0.12)
    settle_m = key(t, (0.00, 0.0), (0.86, 0.0), (0.97, -20.0), (1.10, +7.0), (1.20, -1.8), (D, 0.0)) \
        - 10.0 * damped_kick(t, 0.95, D, freq=4.6, damp=7.2, fade=0.12)
    settle_c = key(t, (0.00, 0.0), (0.91, 0.0), (1.02, -24.0), (1.15, +8.0), (1.24, -1.8), (D, 0.0)) \
        - 11.0 * damped_kick(t, 1.00, D, freq=4.4, damp=7.0, fade=0.11)

    land_sq = key(t, (0.00, 0.0), (0.90, 0.0), (0.98, 1.0), (1.12, 0.0), (D, 0.0))

    # Master height surge: crushes -34px -> erupts skyward +56px -> heavy damped drop!
    hc_y = key(t, (0.00, 0.0), (0.20, -32.0), (0.42, -34.0), (0.52, +52.0), (0.58, +56.0),
               (0.71, +48.0), (0.94, -14.0), (1.12, +5.0), (D, 0.0))
    f.P.add('hover_core', x=+8.0 * coil - 10.0 * surge + 4.2 * quake, y=hc_y + 2.8 * quake)

    # Wide 4-tier vertical eruption with squash-and-stretch!
    f.P.add(
        'keystone',
        x=2.2 * quake,
        y=key(t, (0.00, 0.0), (0.22, +20.0), (0.42, +22.0), (0.52, -36.0), (0.58, -34.0),
              (0.72, -28.0), (0.85, 0.0), (D, 0.0)) + settle_k,
        r=+5.5 * coil - 6.5 * surge,
        sx=0.065 * coil - 0.042 * surge_snap + 0.032 * land_sq,
        sy=-0.060 * coil + 0.048 * surge_snap - 0.028 * land_sq,
    )
    f.P.add(
        'pillar_block',
        x=2.8 * quake,
        y=key(t, (0.00, 0.0), (0.22, +8.0), (0.42, +9.0), (0.53, +2.0), (0.58, -2.0),
              (0.72, -2.0), (0.88, 0.0), (D, 0.0)) + settle_p,
        r=+4.5 * coil + 3.5 * surge,
        sx=0.062 * coil - 0.045 * surge_snap + 0.032 * land_sq,
        sy=-0.058 * coil + 0.055 * surge_snap - 0.028 * land_sq,
    )
    f.P.add(
        'solar_mask',
        x=-12.0 * surge + 3.2 * quake,
        y=key(t, (0.00, 0.0), (0.22, -14.0), (0.42, -16.0), (0.53, +44.0), (0.58, +40.0),
              (0.72, +34.0), (0.92, 0.0), (D, 0.0)) + settle_m,
        r=+3.5 * coil + 7.0 * surge + 2.5 * damped_kick(t, 0.95, D, freq=4.6, damp=7.2),
        sx=0.065 * coil - 0.060 * surge_snap + 0.035 * peak_flash + 0.036 * land_sq,
        sy=-0.060 * coil + 0.085 * surge_snap + 0.030 * peak_flash - 0.032 * land_sq,
    )
    f.P.add(
        'sun_crown',
        x=-8.0 * surge + 3.8 * quake,
        y=key(t, (0.00, 0.0), (0.22, -26.0), (0.42, -29.0), (0.54, +88.0), (0.58, +84.0),
              (0.73, +72.0), (0.97, 0.0), (D, 0.0)) + settle_c,
        r=+5.0 * coil - 7.5 * surge - 3.2 * damped_kick(t, 1.00, D, freq=4.4, damp=7.0),
        sx=0.060 * coil - 0.058 * surge_snap + 0.030 * peak_flash + 0.034 * land_sq,
        sy=-0.056 * coil + 0.085 * surge_snap + 0.028 * peak_flash - 0.030 * land_sq,
    )

    # Spinning solar shard crown: slams tight inward (clean shard gaps!) -> erupts wide in a blazing solar halo!
    sh_rad = key(t, (0.00, 0.0), (0.22, -50.0), (0.42, -56.0), (0.53, +98.0), (0.58, +90.0),
                 (0.73, +80.0), (0.98, -14.0), (1.16, +5.0), (D, 0.0))
    sh_arm = key(t, (0.00, 0.0), (0.22, -4.0), (0.42, -5.0), (0.54, +10.5), (0.60, +8.5),
                 (0.76, +6.5), (1.02, -3.0), (D, 0.0))
    sh_rot = key(t, (0.00, 0.0), (0.22, -22.0), (0.42, -26.0), (0.54, +44.0), (0.60, +36.0),
                 (0.76, +26.0), (1.04, -10.0), (D, 0.0))
    sh_tw = key(t, (0.00, 0.0), (0.20, -26.0), (0.42, -20.0), (0.53, +36.0), (0.62, +18.0),
                (0.90, -14.0), (D, 0.0))
    f.P.add('shard_orbit',
            r=key(t, (0.00, 0.0), (0.22, -7.5), (0.42, -9.0), (0.56, +14.0), (0.72, +11.0), (1.02, -3.0), (D, 0.0))
            + 2.2 * quake,
            y=-14.0 * coil + 20.0 * surge)
    apply_shard_radial(
        f,
        amount=sh_rad,
        arm_spread=sh_arm,
        piece_rot=sh_rot,
        scale_x=-0.060 * coil + 0.095 * surge,
        scale_y=+0.035 * coil + 0.085 * surge,
        twist=sh_tw,
    )

    f.glow['eye_ember_glow'] = clamp(0.28 + 0.58 * coil + 0.95 * surge + 0.25 * peak_flash)
    halo_a = key(t, (0.00, 0.0), (0.22, 0.28), (0.42, 0.48), (0.52, 0.98), (0.58, 1.00),
                 (0.74, 0.78), (1.10, 0.0), (D, 0.0))
    apply_solar_halo(
        f,
        alpha=halo_a,
        sx=0.78 - 0.16 * coil + 0.70 * surge + 0.16 * peak_flash,
        sy=0.82 - 0.12 * coil + 0.76 * surge + 0.16 * peak_flash,
        rot=-12.0 * coil + 32.0 * surge,
        y=+26.0 * surge,
        rgb=(1.0, 0.92 + 0.06 * peak_flash, 0.54 + 0.28 * peak_flash),
    )
    hide_lance(f)
    return f


# ------------------------------------------------------------------
# 5. defend (1.20s, event release @ 0.52s) — 余晖敛芒 / 蓄耀 (Bastion + 3D Curved Ward Ring!)
# ------------------------------------------------------------------
def anim_defend(t):
    f = Frame()
    D = 1.20
    env = hold(t, 0.0, 0.07, 1.08, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    # Phase 1 (0.00..0.22s): Anticipation outward flare & monolith breath-up!
    flare = key(t, (0.00, 0.0), (0.14, 1.00), (0.22, 0.88), (0.34, 0.0), (D, 0.0))

    # Phase 2 (0.22..0.52s): Curved 3D-foreshortened sweep slamming into ward ring DEAD-ON @ 0.52s!
    # Phase 3 (0.52..0.84s): Solid armored bastion hold with subtle breathing resonance
    # Phase 4 (0.84..1.20s): Clean curved unfurl back to idle_loop(0)
    guard = key(t, (0.00, 0.0), (0.20, 0.0), (0.44, 0.84), (0.52, 1.04), (0.58, 0.99),
                (0.84, 0.98), (1.06, 0.12), (D, 0.0))
    # Crisp magnetic *clack* micro-bounce right at 0.52s!
    clack = damped_kick(t, 0.52, 0.86, freq=7.0, damp=13.5, fade=0.08)
    clack_pulse = key(t, (0.00, 0.0), (0.46, 0.0), (0.52, 1.00), (0.62, 0.0), (D, 0.0))

    # Bastion monolith: lifts slightly on flare -> compresses tightly with squash & clack bounce @ 0.52s!
    f.P.add(
        'hover_core',
        x=-7.0 * flare + 18.0 * guard + 3.0 * clack,
        y=+14.0 * flare - 22.0 * guard - 6.0 * clack_pulse + 4.5 * clack,
    )
    f.P.add(
        'keystone',
        y=-8.0 * flare + 20.0 * guard - 3.0 * clack,
        r=-2.5 * flare + 3.0 * guard,
        sx=0.044 * clack_pulse + 0.016 * guard,
        sy=-0.038 * clack_pulse - 0.012 * guard,
    )
    f.P.add(
        'pillar_block',
        y=-2.0 * flare + 8.0 * guard - 2.0 * clack,
        r=+2.0 * flare - 2.2 * guard,
        sx=0.042 * clack_pulse + 0.014 * guard,
        sy=-0.036 * clack_pulse - 0.012 * guard,
    )
    f.P.add(
        'solar_mask',
        x=-4.0 * flare + 5.0 * guard,
        y=+6.0 * flare - 12.0 * guard + 2.5 * clack,
        r=-2.5 * flare + 3.0 * guard,
        sx=0.048 * clack_pulse + 0.018 * guard,
        sy=-0.040 * clack_pulse - 0.010 * guard,
    )
    f.P.add(
        'sun_crown',
        y=+12.0 * flare - 30.0 * guard - 4.0 * clack_pulse + 3.5 * clack,
        r=+3.0 * flare - 3.5 * guard,
        sx=0.040 * clack_pulse + 0.015 * guard,
        sy=-0.036 * clack_pulse - 0.012 * guard,
    )

    # All 4 shards flare wide first (0.00..0.22s), then sweep along CURVED 3D-foreshortened arcs
    # (bowing outward + narrowing sx mid-swing as slabs turn edge-on in 3D!) before snapping cleanly
    # into an interlocking front ward ring framing the glowing idol face (eyes 100% unobstructed!) @ 0.52s!
    sweep_in = key(t, (0.00, 0.0), (0.20, 0.0), (0.37, 1.00), (0.52, 0.0), (D, 0.0))
    sweep_out = key(t, (0.00, 0.0), (0.84, 0.0), (1.01, 1.00), (D, 0.0))
    mid_3d = sweep_in + 0.80 * sweep_out

    # Crisp framing deltas around idol face (eyes 100% unobstructed, clean interlocking halo spacing!)
    ward_deltas = {
        'shard_tl': (+60.0,  -142.0, -32.0, +15.0, (-34.0, +42.0)),
        'shard_tr': (-172.0, -138.0, +34.0, -15.0, (+38.0, +38.0)),
        'shard_ml': (+78.0,   -98.0, +28.0, -14.0, (-38.0, -36.0)),
        'shard_mr': (-176.0,  -96.0, -28.0, +14.0, (+40.0, -34.0)),
    }
    ring_orbit = key(t, (0.00, 0.0), (0.18, -5.0), (0.52, +6.5), (0.84, +11.5), (1.06, +2.0), (D, 0.0))
    f.P.add('shard_orbit', r=ring_orbit * 0.45, y=+8.0 * flare - 10.0 * guard)
    rot_signs = {'shard_tl': +1.0, 'shard_tr': -1.0, 'shard_ml': -1.0, 'shard_mr': +1.0}
    arm_signs = {'shard_tl': -1.0, 'shard_tr': +1.0, 'shard_ml': +1.0, 'shard_mr': -1.0}
    for sname, (dx_w, dy_w, dr_w, arc_arm, (bx, by)) in ward_deltas.items():
        rx, ry = SHARD_RADIAL[sname]
        cinch = 1.0 + 0.035 * clack_pulse - 0.025 * clack
        # Anticipation outward flare + curved orbital arc bow + ward lock!
        f.P.add(ARM_OF[sname], r=8.5 * arm_signs[sname] * flare + arc_arm * (sweep_in - 0.75 * sweep_out))
        f.P.add(
            sname,
            x=rx * 44.0 * flare + dx_w * guard * cinch + bx * (sweep_in + 0.70 * sweep_out),
            y=ry * 44.0 * flare + dy_w * guard * cinch + by * (sweep_in + 0.70 * sweep_out),
            r=rot_signs[sname] * 16.0 * flare + dr_w * guard + 9.0 * clack_pulse - 6.0 * clack,
            # 3D perspective foreshortening: narrows sx as slabs slice edge-on mid-swing, pops wide on shield lock!
            sx=-0.16 * mid_3d + 0.065 * guard + 0.055 * clack_pulse - 0.020 * clack,
            sy=+0.02 * mid_3d + 0.055 * guard + 0.045 * clack_pulse,
        )

    f.glow['eye_ember_glow'] = clamp(0.28 + 0.14 * flare + 0.50 * guard + 0.36 * clack_pulse)
    apply_solar_halo(
        f,
        alpha=clamp(0.12 * flare + 0.34 * guard + 0.44 * clack_pulse),
        sx=0.82 + 0.08 * flare + 0.24 * clack_pulse,
        sy=0.78 + 0.08 * flare + 0.22 * clack_pulse,
        rot=+6.0 * flare - 16.0 * guard,
        rgb=(1.0, 0.88 + 0.06 * clack_pulse, 0.48 + 0.14 * clack_pulse),
    )
    hide_lance(f)
    return f


# ------------------------------------------------------------------
# 6. hurt (0.55s) — Crisp 0.06s Top-Heavy Shock Whip + Magnetic Shard Snap-Back
# ------------------------------------------------------------------
def anim_hurt(t):
    f = Frame()
    D = 0.55
    env = hold(t, 0.0, 0.03, 0.45, D)
    idle_pose(f, 0.0, 1.0 - env, fx=False)

    # Crisp 0.06-0.08s staggered shock whip (crown whips hardest -23 deg, mask -16.5 deg, pillar -9.5 deg, keystone -4.5 deg)
    # followed by elastic magnetic snap-back overshoot & damped oscillation!
    h_k = key(t, (0.00, 0.0), (0.058, 1.00), (0.13, 0.62), (0.26, -0.18), (0.39, +0.05), (D, 0.0))
    h_p = key(t, (0.00, 0.0), (0.064, 1.00), (0.14, 0.66), (0.28, -0.20), (0.41, +0.06), (D, 0.0))
    h_m = key(t, (0.00, 0.0), (0.070, 1.00), (0.15, 0.70), (0.29, -0.22), (0.43, +0.07), (D, 0.0))
    h_c = key(t, (0.00, 0.0), (0.082, 1.00), (0.17, 0.74), (0.31, -0.25), (0.45, +0.08), (D, 0.0))

    osc_lo = damped_kick(t, 0.065, D, freq=6.8, damp=8.6, fade=0.09)
    osc_hi = damped_kick(t, 0.080, D, freq=6.2, damp=7.8, fade=0.09)

    f.P.add('hover_core', x=+20.0 * h_p + 5.5 * osc_lo, y=-12.0 * h_p + 2.5 * osc_lo)

    f.P.add('keystone',
            x=+16.0 * h_k + 4.5 * osc_lo,
            y=-7.0 * h_k,
            r=-4.5 * h_k - 1.6 * osc_lo)
    f.P.add('pillar_block',
            x=+36.0 * h_p + 8.0 * osc_lo,
            y=-11.0 * h_p + 3.5 * osc_lo,
            r=-9.5 * h_p - 2.8 * osc_lo)
    f.P.add('solar_mask',
            x=+60.0 * h_m + 12.0 * osc_hi,
            y=-6.0 * h_m + 5.0 * osc_hi,
            r=-16.5 * h_m - 4.4 * osc_hi,
            sx=-0.055 * max(0.0, h_m),
            sy=+0.050 * max(0.0, h_m))
    f.P.add('sun_crown',
            x=+90.0 * h_c + 16.0 * osc_hi,
            y=+14.0 * h_c + 7.0 * osc_hi,
            r=-23.0 * h_c - 6.0 * osc_hi,
            sx=-0.045 * max(0.0, h_c),
            sy=+0.042 * max(0.0, h_c))

    # Asymmetric shard scatter with crisp snap-back overshoot & damped magnetic ring!
    scatter_vec = {
        'shard_tl': (-74.0, +88.0, +40.0, 0.068),
        'shard_tr': (+110.0, +72.0, -44.0, 0.078),
        'shard_ml': (-82.0, -60.0, -34.0, 0.064),
        'shard_mr': (+118.0, -50.0, +42.0, 0.074),
    }
    for sname, (sx_v, sy_v, sr_v, t_pk) in scatter_vec.items():
        sc = key(t, (0.00, 0.0), (t_pk, 1.00), (t_pk + 0.09, 0.68), (0.30, -0.22), (0.43, +0.06), (D, 0.0))
        f.P.add(
            sname,
            x=sx_v * sc + 12.0 * osc_hi,
            y=sy_v * sc + 5.0 * osc_hi,
            r=sr_v * sc + 7.5 * osc_hi,
        )

    fl = key(t, (0.00, 0.0), (0.05, 1.00), (0.20, 0.0), (D, 0.0))
    f.tint = (1.0, 1.0 - 0.20 * fl, 1.0 - 0.24 * fl, 1.0)
    f.glow['eye_ember_glow'] = clamp(0.28 * (1.0 - 0.85 * max(0.0, h_m)))
    apply_solar_halo(f, alpha=0.0, sx=0.85, sy=0.85)
    hide_lance(f)
    return f


# ------------------------------------------------------------------
# 7. die (1.15s) — Parabolic Ballistic Collapse + Multi-Bounce Stone Clatters onto y = 0!
# ------------------------------------------------------------------
def anim_die(t):
    f = Frame()
    start_idle = 1.0 - ease(seg(t, 0.0, 0.10))
    idle_pose(f, 0.0, start_idle, fx=False)

    # Brief power-failure levitation shock jolt (returns strictly to 0 by 0.20s so grounded rests stay exact!)
    jolt = key(t, (0.00, 0.0), (0.075, 1.00), (0.19, 0.0), (1.15, 0.0))
    f.P.add('hover_core', x=+14.0 * jolt, y=+14.0 * jolt)

    # 1. Keystone drops FIRST (0.09..0.34s) with double heavy stone bounce onto y = 0!
    yk = ballistic_drop(t, 0.09, 0.34, 79.0, [(0.14, 22.0), (0.10, 7.0)], pop_h=4.0)
    xk = -36.0 * key(t, (0.09, 0.0), (0.34, 0.72), (0.48, 0.94), (0.58, 1.00))
    rk = key(t, (0.09, 0.0), (0.34, -38.0), (0.41, -57.0), (0.48, -51.0), (0.54, -53.5), (0.60, -52.0))
    f.P.add('keystone', x=xk, y=yk, r=rk)

    # 2. Pillar block slams SECOND (0.13..0.48s) with double heavy stone bounce & tip onto y = 0!
    yp = ballistic_drop(t, 0.13, 0.48, 199.0, [(0.16, 25.0), (0.10, 8.0)], pop_h=9.0)
    xp = +74.0 * key(t, (0.13, 0.0), (0.48, 0.74), (0.64, 0.94), (0.74, 1.00))
    rp = key(t, (0.13, 0.0), (0.24, +4.0), (0.48, -11.0), (0.56, -21.0), (0.64, -15.5), (0.70, -17.0), (0.76, -16.0))
    f.P.add('pillar_block', x=xp, y=yp, r=rp)

    # 3. Solar mask tumbles LEFT (0.16..0.58s) with dramatic double stone bounce & roll!
    ym = ballistic_drop(t, 0.16, 0.58, 427.0, [(0.19, 42.0), (0.13, 13.0)], pop_h=16.0)
    xm = -198.0 * key(t, (0.16, 0.0), (0.58, 0.74), (0.77, 0.94), (0.90, 1.00))
    rm = key(t, (0.00, 0.0), (0.08, -8.0), (0.18, -5.0), (0.58, +26.0),
             (0.67, +43.0), (0.77, +35.0), (0.85, +37.5), (0.92, +36.0))
    f.P.add('solar_mask', x=xm, y=ym, r=rm)

    # 4. Sun crown arcs high right-front (0.19..0.68s), bounces twice & rolls beside pillar_block!
    yc = ballistic_drop(t, 0.19, 0.68, 674.0, [(0.21, 52.0), (0.14, 16.0)], pop_h=24.0)
    xc = +246.0 * key(t, (0.19, 0.0), (0.68, 0.75), (0.89, 0.95), (1.03, 1.00))
    rc = key(t, (0.00, 0.0), (0.08, -12.0), (0.20, -8.0), (0.68, -18.0),
             (0.78, -31.0), (0.89, -23.0), (0.97, -25.5), (1.05, -24.0))
    f.P.add('sun_crown', x=xc, y=yc, r=rc)

    # Ground shadow widens smoothly beneath the spreading rubble pile
    sh_spread = key(t, (0.00, 0.0), (0.22, 0.0), (0.68, 0.84), (0.96, 1.00), (1.15, 1.00))
    f.P.add('ground_shadow', x=+18.0 * sh_spread, sx=+0.52 * sh_spread, sy=+0.12 * sh_spread)

    # All 4 shards detach into true world-space parabolic arcs & clatter with double bounces onto y = 0!
    shard_drops = {
        # sname: (end_x, end_y, end_r, t0, t_hit, pop_h, bounces)
        'shard_ml': (-380.0, +56.0,  +68.0, 0.11, 0.46, 16.0, [(0.16, 30.0), (0.10,  9.0)]),
        'shard_mr': (+392.0, +65.0,  -72.0, 0.14, 0.52, 18.0, [(0.16, 32.0), (0.10, 10.0)]),
        'shard_tl': (-278.0, +88.0, +104.0, 0.18, 0.64, 24.0, [(0.18, 38.0), (0.11, 12.0)]),
        'shard_tr': (+305.0, +79.0,  -98.0, 0.21, 0.70, 26.0, [(0.19, 40.0), (0.12, 12.0)]),
    }
    world_shards = {}
    for sname, (ex, ey, er, t0, t_hit, pop_h, bounces) in shard_drops.items():
        if t <= t0:
            continue
        sx0, sy0 = SHARD_WORLD_REST[sname]
        t_b1 = t_hit + bounces[0][0]
        t_b1_mid = 0.5 * (t_hit + t_b1)
        t_b2 = t_b1 + bounces[1][0]
        px = key(t, (t0, 0.0), (t_hit, 0.76), (t_b1, 0.94), (t_b2, 1.00))
        pr = key(t, (t0, 0.0), (t_hit, 0.78), (t_b1_mid, 1.08), (t_b1, 0.98), (t_b2, 1.00))
        wx = sx0 + (ex - sx0) * px
        wy = sy0 + ballistic_drop(t, t0, t_hit, sy0 - ey, bounces, pop_h=pop_h)
        wr = er * pr
        # Smooth handoff from idle/jolt into world parabolic physics over first 0.06s (0.0 at t=0!)
        blend = ease(seg(t, t0, t0 + 0.06))
        world_shards[sname] = (wx, wy, wr, blend)
    if world_shards:
        f.extra['world_shards'] = world_shards

    # Molten eyes violently sputter and extinguish to cold dark ash!
    flicker = bump(t, 0.05, 0.13, 0.23) * 0.55 * (0.5 + 0.5 * math.sin(t * 78.0))
    f.glow['eye_ember_glow'] = clamp(0.28 * (1.0 - ease(seg(t, 0.02, 0.26))) + flicker)
    ash = ease(seg(t, 0.08, 0.52))
    f.tint = (1.0 - 0.50 * ash, 1.0 - 0.51 * ash, 1.0 - 0.52 * ash, 1.0)
    apply_solar_halo(f, alpha=0.0, sx=0.80, sy=0.80)
    hide_lance(f)
    return f


# ------------------------------------------------------------------
# 8. summon (0.80s, COLD_START) — Staggered Levitation Assembly + Lively Overshoot Bounce!
# ------------------------------------------------------------------
def anim_summon(t):
    f = Frame()
    D = 0.80
    end_idle = ease(seg(t, 0.58, D))
    idle_pose(f, 0.0, end_idle, fx=False)

    # Staggered bottom-to-top levitation with lively magnetic overshoot bounce & micro-stretch!
    rk = key(t, (0.00, 1.00), (0.28, -0.14), (0.44, +0.05), (0.58, -0.015), (0.68, 0.0), (D, 0.0))
    rp = key(t, (0.00, 1.00), (0.07, 1.00), (0.37, -0.11), (0.53, +0.04), (0.66, -0.01), (0.74, 0.0), (D, 0.0))
    rm = key(t, (0.00, 1.00), (0.14, 1.00), (0.46, -0.08), (0.62, +0.03), (0.72, -0.008), (0.78, 0.0), (D, 0.0))
    rc = key(t, (0.00, 1.00), (0.20, 1.00), (0.54, -0.07), (0.68, +0.025), (0.76, -0.005), (D, 0.0))

    # Crisp magnetic lock-in pop on mask & crown
    ign = key(t, (0.00, 0.0), (0.32, 0.0), (0.48, 1.00), (0.62, 0.45), (0.76, 0.0), (D, 0.0))
    str_m = key(t, (0.00, 0.0), (0.24, 0.0), (0.38, 1.00), (0.52, -0.35), (0.68, 0.0), (D, 0.0))
    str_c = key(t, (0.00, 0.0), (0.30, 0.0), (0.46, 1.00), (0.60, -0.35), (0.75, 0.0), (D, 0.0))

    f.P.add('keystone',
            x=-32.0 * rk, y=-78.0 * rk + 10.0 * damped_kick(t, 0.28, D, freq=4.8, damp=7.5, fade=0.10),
            r=-48.0 * rk)
    f.P.add('pillar_block',
            x=+68.0 * rp, y=-196.0 * rp + 12.0 * damped_kick(t, 0.37, D, freq=4.6, damp=7.5, fade=0.10),
            r=-15.0 * rp)
    f.P.add('solar_mask',
            x=-175.0 * rm, y=-420.0 * rm + 14.0 * damped_kick(t, 0.46, D, freq=4.4, damp=7.8, fade=0.10),
            r=+34.0 * rm, sx=-0.035 * str_m, sy=+0.050 * str_m)
    f.P.add('sun_crown',
            x=+220.0 * rc, y=-660.0 * rc + 16.0 * damped_kick(t, 0.54, D, freq=4.2, damp=8.0, fade=0.09),
            r=-22.0 * rc, sx=-0.032 * str_c, sy=+0.048 * str_c)

    # Individually staggered shards rising from rubble with lively outward snap-in overshoot!
    shard_stagger = [
        ('shard_ml', -365.0, +56.0, +66.0, 0.20, 0.54),
        ('shard_mr', +375.0, +66.0, -70.0, 0.24, 0.58),
        ('shard_tl', -265.0, +88.0, +98.0, 0.28, 0.62),
        ('shard_tr', +295.0, +79.0, -94.0, 0.32, 0.66),
    ]
    world_shards = {}
    for sname, wx, wy, wr, t0, t1 in shard_stagger:
        u_rem = 1.0 - ease_out(seg(t, t0, t1))
        if u_rem > 1e-5:
            world_shards[sname] = (wx, wy, wr, u_rem)
        # Snap-in radial overshoot bounce as each shard locks into orbit!
        ov = key(t, (0.00, 0.0), (t1 - 0.08, 0.0), (t1, +32.0), (min(D - 0.02, t1 + 0.09), -8.0), (D, 0.0))
        rx, ry = SHARD_RADIAL[sname]
        f.P.add(sname, x=rx * ov, y=ry * ov, r=0.45 * ov)
    if world_shards:
        f.extra['world_shards'] = world_shards

    fade_in = ease(seg(t, 0.0, 0.24))
    warm_up = 0.58 + 0.42 * fade_in
    f.tint = (warm_up, warm_up, warm_up, fade_in)
    f.glow['eye_ember_glow'] = clamp(0.28 * ease(seg(t, 0.18, 0.54)) + 0.75 * ign)
    apply_solar_halo(
        f,
        alpha=clamp(0.68 * ign),
        sx=0.86 + 0.38 * ign,
        sy=0.88 + 0.42 * ign,
        rot=20.0 * ign,
        rgb=(1.0, 0.90, 0.54),
    )
    hide_lance(f)
    return f


# ------------------------------------------------------------------
# 9. revive (0.80s, COLD_START) — Rekindle Amber Eyes + Staggered Rubble Overshoot Assembly!
# ------------------------------------------------------------------
def anim_revive(t):
    f = Frame()
    D = 0.80
    end_idle = ease(seg(t, 0.58, D))
    idle_pose(f, 0.0, end_idle, fx=False)

    # Brief seismic rekindle shudder in rubble (0.00..0.14s) -> staggered magnetic levitation with overshoot!
    shudder = key(t, (0.00, 0.0), (0.05, 1.0), (0.14, 0.6), (0.24, 0.0), (D, 0.0)) * math.sin(t * 72.0)

    rk = key(t, (0.00, 1.00), (0.05, 1.00), (0.31, -0.15), (0.47, +0.05), (0.60, -0.015), (0.70, 0.0), (D, 0.0))
    rp = key(t, (0.00, 1.00), (0.10, 1.00), (0.39, -0.12), (0.55, +0.04), (0.67, -0.01), (0.75, 0.0), (D, 0.0))
    rm = key(t, (0.00, 1.00), (0.16, 1.00), (0.48, -0.085), (0.63, +0.03), (0.73, -0.008), (0.78, 0.0), (D, 0.0))
    rc = key(t, (0.00, 1.00), (0.22, 1.00), (0.55, -0.075), (0.69, +0.025), (0.77, -0.005), (D, 0.0))

    ign = key(t, (0.00, 0.0), (0.28, 0.0), (0.48, 1.00), (0.62, 0.50), (0.77, 0.0), (D, 0.0))
    str_m = key(t, (0.00, 0.0), (0.26, 0.0), (0.40, 1.00), (0.54, -0.35), (0.70, 0.0), (D, 0.0))
    str_c = key(t, (0.00, 0.0), (0.32, 0.0), (0.47, 1.00), (0.61, -0.35), (0.76, 0.0), (D, 0.0))

    # Starts from EXACT fallen rubble coordinates of die(1.15s)!
    f.P.add('keystone',
            x=-36.0 * rk + 3.0 * shudder,
            y=-79.0 * rk + 10.0 * damped_kick(t, 0.31, D, freq=4.8, damp=7.5, fade=0.10),
            r=-52.0 * rk)
    f.P.add('pillar_block',
            x=+74.0 * rp - 3.0 * shudder,
            y=-199.0 * rp + 12.0 * damped_kick(t, 0.39, D, freq=4.6, damp=7.5, fade=0.10),
            r=-16.0 * rp)
    f.P.add('solar_mask',
            x=-198.0 * rm + 4.0 * shudder,
            y=-427.0 * rm + 15.0 * damped_kick(t, 0.48, D, freq=4.4, damp=7.8, fade=0.10),
            r=+36.0 * rm, sx=-0.038 * str_m, sy=+0.055 * str_m)
    f.P.add('sun_crown',
            x=+246.0 * rc - 4.0 * shudder,
            y=-674.0 * rc + 18.0 * damped_kick(t, 0.55, D, freq=4.2, damp=8.0, fade=0.09),
            r=-24.0 * rc, sx=-0.035 * str_c, sy=+0.052 * str_c)

    shard_stagger = [
        ('shard_ml', -380.0, +56.0, +68.0, 0.22, 0.55),
        ('shard_mr', +392.0, +65.0, -72.0, 0.26, 0.59),
        ('shard_tl', -278.0, +88.0, +104.0, 0.30, 0.63),
        ('shard_tr', +305.0, +79.0, -98.0, 0.34, 0.67),
    ]
    world_shards = {}
    for sname, wx, wy, wr, t0, t1 in shard_stagger:
        u_rem = 1.0 - ease_out(seg(t, t0, t1))
        if u_rem > 1e-5:
            world_shards[sname] = (wx, wy, wr, u_rem)
        ov = key(t, (0.00, 0.0), (t1 - 0.08, 0.0), (t1, +34.0), (min(D - 0.02, t1 + 0.09), -9.0), (D, 0.0))
        rx, ry = SHARD_RADIAL[sname]
        f.P.add(sname, x=rx * ov, y=ry * ov, r=0.48 * ov)
    if world_shards:
        f.extra['world_shards'] = world_shards

    # Lifeless ash stone warms back to living sunlit sandstone as molten amber eyes rekindle!
    ash = 1.0 - ease(seg(t, 0.06, 0.48))
    f.tint = (1.0 - 0.50 * ash, 1.0 - 0.51 * ash, 1.0 - 0.52 * ash, 1.0)
    f.glow['eye_ember_glow'] = clamp(0.28 * (1.0 - ash) + 0.80 * ign)
    apply_solar_halo(
        f,
        alpha=clamp(0.76 * ign),
        sx=0.86 + 0.42 * ign,
        sy=0.90 + 0.46 * ign,
        rot=24.0 * ign,
        rgb=(1.0, 0.90, 0.54),
    )
    hide_lance(f)
    return f


FUNCS = {
    'idle_loop': anim_idle,
    'cast':      anim_cast,
    'attack':    anim_attack,
    'power_up':  anim_power_up,
    'defend':    anim_defend,
    'hurt':      anim_hurt,
    'die':       anim_die,
    'summon':    anim_summon,
    'revive':    anim_revive,
}
