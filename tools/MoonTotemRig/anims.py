"""Fluid Mega Crit Multi-Tier Floating Monolith & Lunar Choreography for ThingsMoonTotem V2.5 (月之图腾).

Exact C# Timing Contract (`ThingsMoonTotem.cs` + `ThingsSpineMonster.cs`):
  1. `idle_loop` (2.60s, loop=True)
  2. `cast`      (1.45s, loop=False, event `release` @ 0.62s) — 永夜寒临 Nightfall Awakening
  3. `attack`    (1.35s, loop=False, event `hit`     @ 0.54s) — 寒月凛斩 Asymmetric Lunar Cleave
  4. `power_up`  (1.30s, loop=False, event `release` @ 0.58s) — Partner-Death Instant Nightfall Surge
  5. `defend`    (1.20s, loop=False, event `release` @ 0.52s) — 星幕护持 / 月华凝势 (3D Orbital Shield Lock)
  6. `hurt`      (0.55s, loop=False)
  7. `die`       (1.15s, loop=False) — Ballistic Gravity + Double Heavy-Stone Floor Bounces
  8. `summon`    (0.80s, loop=False, COLD_START)
  9. `revive`    (0.80s, loop=False, COLD_START)

Coordinate sign reminder (Spine Y-up, Moon Totem faces LEFT toward player):
  - `r > 0` (CCW): tilts top LEFT / forward toward player
  - `r < 0` (CW) : tilts top RIGHT / backward away from player
  - `x < 0`      : moves LEFT toward player
  - `y > 0`      : levitates HIGHER above the floor
  - Every non-death clip matches `idle_loop(0)` to 0.00px at `t = dur` (and `t = 0` except COLD_START)!
"""
import math
from rigutil import Frame, TAU, clamp, bump, hold, kick, key, ease, ease_out, ease_in, seg

ANIMS = {
    'idle_loop': (2.60, True),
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

# Shared rest-elevation baseline so active clips transition cleanly out of idle_loop(0)
IDLE_BASE_Y = 9.0

# Final grounded rubble pose offsets on y = 0 (calibrated to exact mesh min_y ≈ -1.5px -> painted bottom flush on y=0!)
DIE_RUBBLE = {
    'keystone_ice': (+6.0,   -57.0,  -30.0),
    'pillar_mid':   (+150.0, -310.0, -84.0),
    'horned_mask':  (-178.0, -568.0, +78.0),
    'wing_left':    (-218.0, -456.0, +92.0),
    'wing_right':   (+210.0, -436.5, -88.0),
    'shards_left':  (-194.0, -509.5, +108.0),
    'shards_right': (+214.0, -460.0, -104.0),
}


def set_slot_rgba(f, slot, r=1.0, g=1.0, b=1.0, a=1.0):
    f.extra.setdefault('slot_rgba', {})[slot] = (clamp(r), clamp(g), clamp(b), clamp(a))


def hide_fx(f):
    set_slot_rgba(f, 'lunar_wave', 1.0, 1.0, 1.0, 0.0)
    set_slot_rgba(f, 'ice_shards_l', 1.0, 1.0, 1.0, 0.0)
    set_slot_rgba(f, 'ice_shards_r', 1.0, 1.0, 1.0, 0.0)


def apply_ice_burst(
    f, u,
    spread_x=185.0, lift_y=130.0, base_y=0.0,
    rot_deg=28.0, scale_peak=1.22, alpha_peak=0.96,
):
    """Explosive snap radial burst of matte pale-ice flat-faceted crystal fans (u in 0..1)."""
    if u <= 1e-4 or u >= 0.999:
        set_slot_rgba(f, 'ice_shards_l', 1.0, 1.0, 1.0, 0.0)
        set_slot_rgba(f, 'ice_shards_r', 1.0, 1.0, 1.0, 0.0)
        return
    # Fast explosive outward snap (quartic ease-out) with slight gravity sag at the tail
    out_p = 1.0 - (1.0 - clamp(u)) ** 4
    a = alpha_peak * ease_out(seg(u, 0.0, 0.11)) * (1.0 - ease_in(seg(u, 0.48, 1.0)))
    s = (0.36 + (scale_peak - 0.36) * out_p) - 1.0
    dx = spread_x * out_p
    dy = base_y + lift_y * math.sin(u * math.pi * 0.80) - 34.0 * (u * u)
    f.P.add('ice_burst_l', x=-dx, y=dy, r=+rot_deg * out_p, sx=s, sy=s)
    f.P.add('ice_burst_r', x=+dx, y=dy, r=-rot_deg * out_p, sx=s, sy=s)
    set_slot_rgba(f, 'ice_shards_l', 0.94, 0.99, 1.0, a)
    set_slot_rgba(f, 'ice_shards_r', 0.94, 0.99, 1.0, a)


def ballistic_drop(t, t_start, t_hit1, drop_h, v0=16.0, h_b1=24.0, dt_b1=0.18, h_b2=6.0, dt_b2=0.09):
    """True parabolic gravity drop from y=0 to y=-drop_h with TWO heavy-stone floor bounces!

    Returns (y_offset, bounce_rock_norm, land_prog):
      - `y_offset`: exact piecewise-parabolic trajectory landing on `-drop_h` at `t_hit1`,
        bouncing twice with heights `h_b1`, `h_b2`, then resting strictly at `-drop_h`.
      - `bounce_rock_norm`: signed angular clatter kick during bounce 1 (+1) and bounce 2 (-0.35).
      - `land_prog`: smooth 0..1 freefall progress (1.0 from `t_hit1` onward) for horizontal skid/tumble.
    """
    if t <= t_start:
        return 0.0, 0.0, 0.0
    dt1 = max(t_hit1 - t_start, 1e-4)
    if t < t_hit1:
        u = t - t_start
        g = 2.0 * (drop_h + v0 * dt1) / (dt1 * dt1)
        y = v0 * u - 0.5 * g * u * u
        prog = (u / dt1) ** 1.65
        return y, 0.0, prog
    t_hit2 = t_hit1 + dt_b1
    if t < t_hit2 and dt_b1 > 1e-4:
        u = (t - t_hit1) / dt_b1
        # Exact inverted parabola 4*u*(1-u) peaking at h_b1
        y = -drop_h + 4.0 * h_b1 * u * (1.0 - u)
        rock = math.sin(math.pi * u)
        return y, rock, 1.0
    t_hit3 = t_hit2 + dt_b2
    if t < t_hit3 and dt_b2 > 1e-4:
        u = (t - t_hit2) / dt_b2
        y = -drop_h + 4.0 * h_b2 * u * (1.0 - u)
        rock = -0.38 * math.sin(math.pi * u)
        return y, rock, 1.0
    return -drop_h, 0.0, 1.0


def idle_pose(f, t, strength=1.0, reset_fx=True):
    """Weighty mesmerizing multi-tier tidal levitation with 3D-foreshortened elliptical orbital drift.

    Strictly periodic over T = 2.60s: idle_pose(0.0) == idle_pose(2.60).
    Wave propagation: keystone_ice (0.00s) -> pillar_mid (+0.18s) -> horned_mask (+0.36s) -> moon_orb (+0.54s).
    """
    T = 2.60
    w = TAU * t / T

    dt_p = 0.18 * TAU / T
    dt_m = 0.36 * TAU / T
    dt_o = 0.54 * TAU / T

    # Master hover center: lingering buoyant high tide + weighty sink (2nd harmonic breaks mechanical sine feel)
    f.P.add(
        'hover_core',
        x=4.4 * math.sin(w - 0.35) * strength,
        y=(IDLE_BASE_Y + 13.0 * math.sin(w) + 2.2 * math.sin(2.0 * w - 0.40)) * strength,
        r=1.15 * math.cos(w - 0.15) * strength,
    )

    # Organic bottom-to-top tidal wave propagation across the 3 floating stone tiers!
    ph_k = w
    ph_p = w - dt_p
    ph_m = w - dt_m
    ph_o = w - dt_o

    f.P.add(
        'keystone_ice',
        x=-2.8 * math.cos(ph_k + 0.15) * strength,
        y=(8.5 * math.sin(ph_k) + 1.4 * math.sin(2.0 * ph_k)) * strength,
        r=-2.5 * math.sin(ph_k - 0.35) * strength,
    )
    f.P.add(
        'pillar_mid',
        x=2.2 * math.sin(ph_p + 0.25) * strength,
        y=(5.5 * math.sin(ph_p) + 0.9 * math.sin(2.0 * ph_p)) * strength,
        r=1.5 * math.sin(ph_p - 0.25) * strength,
    )
    f.P.add(
        'horned_mask',
        x=-3.6 * math.cos(ph_m - 0.20) * strength,
        y=(10.5 * math.sin(ph_m) + 1.8 * math.sin(2.0 * ph_m - 0.20)) * strength,
        r=(2.4 * math.sin(ph_m - 0.30) + 0.55 * math.cos(2.0 * ph_m)) * strength,
    )

    # Moon orb: smooth figure-8 Lissajous orbit with gentle vertical float lag inside the horns
    f.P.add(
        'moon_orb',
        x=12.5 * math.sin(ph_o) * strength,
        y=(4.0 + 9.5 * math.sin(2.0 * ph_o - 0.25) + 4.2 * math.sin(ph_o - 0.40)) * strength,
        r=5.6 * math.cos(ph_o) * strength,
        sx=0.022 * math.sin(ph_o - 0.50) * strength,
        sy=0.022 * math.sin(ph_o - 0.50) * strength,
    )
    halo_breath = (0.10 * math.sin(ph_o - 0.35) + 0.025 * math.cos(2.0 * ph_o)) * strength
    f.P.add('moon_orb_glow', sx=halo_breath, sy=halo_breath)

    # Twin weathered moonstone crescent wings: 3D-foreshortened elliptical orbital drift (slightly out of phase!)
    ph_wl = w - 0.52
    ph_wr = w - 0.96
    f.P.add(
        'wing_left',
        x=(-5.0 - 15.0 * math.sin(ph_wl)) * strength,
        y=14.5 * math.cos(ph_wl - 0.25) * strength,
        r=(5.8 * math.sin(ph_wl - 0.35) + 1.5 * math.cos(ph_wl)) * strength,
        sx=+0.034 * math.cos(ph_wl) * strength,
        sy=-0.012 * math.sin(ph_wl) * strength,
    )
    f.P.add(
        'wing_right',
        x=(+5.0 + 15.0 * math.sin(ph_wr)) * strength,
        y=14.5 * math.cos(ph_wr - 0.25) * strength,
        r=(-5.8 * math.sin(ph_wr - 0.35) - 1.5 * math.cos(ph_wr)) * strength,
        sx=-0.034 * math.cos(ph_wr) * strength,
        sy=-0.012 * math.sin(ph_wr) * strength,
    )

    # Detached pale-cyan frost-stone chips: wider counter-phase 3D elliptical orbit
    ph_sl = w - 1.25
    ph_sr = w - 1.85
    f.P.add(
        'shards_left',
        x=(-4.0 - 13.0 * math.sin(ph_sl)) * strength,
        y=19.0 * math.cos(ph_sl) * strength,
        r=10.5 * math.sin(ph_sl - 0.45) * strength,
        sx=+0.036 * math.cos(ph_sl) * strength,
        sy=+0.016 * math.sin(ph_sl) * strength,
    )
    f.P.add(
        'shards_right',
        x=(+4.0 + 13.0 * math.sin(ph_sr)) * strength,
        y=19.0 * math.cos(ph_sr) * strength,
        r=-10.5 * math.sin(ph_sr - 0.45) * strength,
        sx=-0.036 * math.cos(ph_sr) * strength,
        sy=+0.016 * math.sin(ph_sr) * strength,
    )

    # Organic breathing pulse on lunar corona & eerie glacial-cyan eye slits
    idle_orb_glow = 0.27 + 0.13 * (0.5 + 0.5 * math.sin(ph_o)) + 0.03 * math.sin(2.0 * ph_o)
    idle_eye_glow = 0.28 + 0.18 * (0.5 + 0.5 * math.sin(ph_m + 0.55)) + 0.04 * math.sin(2.0 * ph_m)
    f.glow['moon_orb_glow'] = clamp(idle_orb_glow) * strength
    f.glow['eye_lunar_glow'] = clamp(idle_eye_glow) * strength
    if reset_fx:
        hide_fx(f)


# ------------------------------------------------------------------
# 1. idle_loop (2.60s, loop=True)
# ------------------------------------------------------------------
def anim_idle(t):
    f = Frame()
    idle_pose(f, t, 1.0, reset_fx=True)
    return f


# ------------------------------------------------------------------
# 2. cast (1.45s, event release @ 0.62s) — 永夜寒临 Nightfall Awakening
#    Tense lunar compression & moving hold -> explosive 0.10s celestial snap -> weighted overshoot settle!
# ------------------------------------------------------------------
def anim_cast(t):
    f = Frame()
    D = 1.45
    env = hold(t, 0.0, 0.08, 1.32, D)
    idle_pose(f, 0.0, 1.0 - env, reset_fx=False)
    hide_fx(f)

    # Micro-tremor during tense magnetic hold (0.22..0.44s) & celestial peak burst (0.52..0.72s)
    trem_hold = hold(t, 0.20, 0.25, 0.41, 0.46) * math.sin(t * 74.0)
    trem_peak = bump(t, 0.52, 0.62, 0.76) * math.sin(t * 58.0)

    # Master hover_core: graceful dip & tense hold -> whip-fast upward snap -> overshoot dip & spring settle
    f.P.add(
        'hover_core',
        x=key(t, (0.0, 0), (0.22, +10), (0.43, +12), (0.54, -10), (0.62, -12), (0.78, -6), (1.06, +6), (1.26, -2), (1.42, 0))
          + 2.8 * trem_hold + 2.2 * trem_peak,
        y=IDLE_BASE_Y * env
          + key(t, (0.0, 0), (0.22, -26), (0.43, -30), (0.53, +32), (0.62, +46), (0.74, +40), (1.06, -12), (1.24, +4), (1.42, 0)),
        r=key(t, (0.0, 0), (0.22, +2.4), (0.43, +2.8), (0.54, -2.6), (0.62, -3.0), (0.80, -1.6), (1.08, +1.2), (1.38, 0)),
    )

    # Keystone anchors DOWN (-52px) on snap & settles FIRST (0.94s) with magnetic rebound!
    f.P.add(
        'keystone_ice',
        x=-2.0 * trem_hold,
        y=key(t, (0.0, 0), (0.22, +22), (0.43, +26), (0.52, -46), (0.62, -54), (0.74, -44), (0.94, +12), (1.10, -4.5), (1.28, 0)),
        r=key(t, (0.0, 0), (0.22, +4.2), (0.43, +5.2), (0.54, -7.2), (0.62, -6.2), (0.94, +2.8), (1.12, -1.0), (1.30, 0)),
        sx=key(t, (0.0, 0), (0.22, +0.042), (0.43, +0.046), (0.54, -0.040), (0.64, -0.026), (0.94, +0.020), (1.14, -0.006), (1.30, 0)),
        sy=key(t, (0.0, 0), (0.22, -0.042), (0.43, -0.046), (0.54, +0.048), (0.64, +0.032), (0.94, -0.020), (1.14, +0.006), (1.30, 0)),
    )

    # Pillar compresses (sx +0.045, sy -0.045) in coil hold -> stretches tall (sy +0.06, sx -0.05) on snap -> rebounds SECOND (1.04s)
    f.P.add(
        'pillar_mid',
        x=+2.2 * trem_hold + 1.8 * trem_peak,
        y=key(t, (0.0, 0), (0.22, +4), (0.43, +6), (0.54, -5), (0.62, -8), (0.76, -4), (1.04, -14), (1.20, +5), (1.36, 0)),
        r=key(t, (0.0, 0), (0.22, -2.0), (0.43, -2.6), (0.54, +2.4), (0.64, +2.0), (1.04, -1.5), (1.24, 0)),
        sx=key(t, (0.0, 0), (0.22, +0.045), (0.43, +0.048), (0.54, -0.052), (0.62, -0.048), (0.76, -0.015), (1.04, +0.028), (1.20, -0.009), (1.36, 0)),
        sy=key(t, (0.0, 0), (0.22, -0.045), (0.43, -0.048), (0.54, +0.062), (0.62, +0.058), (0.76, +0.018), (1.04, -0.026), (1.20, +0.009), (1.36, 0)),
    )

    # Horned mask draws tight in hold -> shoots UP +58px with solemn backward head-tilt -> rebounds THIRD (1.14s)
    f.P.add(
        'horned_mask',
        x=+2.5 * trem_hold - 2.0 * trem_peak,
        y=key(t, (0.0, 0), (0.22, -20), (0.43, -24), (0.53, +48), (0.62, +60), (0.76, +52), (1.14, -16), (1.29, +5.5), (1.42, 0)),
        r=key(t, (0.0, 0), (0.22, +5.8), (0.43, +7.2), (0.54, -9.2), (0.62, -10.6), (0.78, -6.8), (1.14, +3.6), (1.30, -1.2), (1.42, 0)),
        sx=key(t, (0.0, 0), (0.22, +0.036), (0.43, +0.042), (0.54, -0.032), (0.62, +0.018), (0.78, +0.008), (1.14, +0.018), (1.36, 0)),
        sy=key(t, (0.0, 0), (0.22, -0.036), (0.43, -0.042), (0.54, +0.046), (0.62, +0.030), (0.78, +0.012), (1.14, -0.016), (1.36, 0)),
    )

    # Moon orb coils low -> spirals upward on curved S-arc rocketing +115px high -> floats down LAST like a feather!
    f.P.add(
        'moon_orb',
        x=key(t, (0.0, 0), (0.18, -16), (0.34, +18), (0.47, -22), (0.62, +6), (0.82, +22), (1.06, -12), (1.28, +4), (1.44, 0))
          + 2.4 * trem_peak,
        y=key(t, (0.0, 0), (0.20, -24), (0.34, -20), (0.44, +16), (0.55, +96), (0.62, +116), (0.78, +110), (1.04, +46), (1.26, -10), (1.38, +3), (1.44, 0)),
        r=key(t, (0.0, 0), (0.22, -16), (0.42, +14), (0.62, -26), (0.86, +18), (1.16, -8), (1.44, 0)),
        sx=key(t, (0.0, 0), (0.22, -0.08), (0.42, -0.04), (0.55, +0.20), (0.62, +0.26), (0.76, +0.16), (1.12, -0.03), (1.38, 0)),
        sy=key(t, (0.0, 0), (0.22, -0.08), (0.42, -0.04), (0.55, +0.20), (0.62, +0.26), (0.76, +0.16), (1.12, -0.03), (1.38, 0)),
    )
    orb_halo = key(t, (0.0, 0), (0.24, 0.16), (0.43, 0.24), (0.55, 0.62), (0.62, 0.78), (0.80, 0.42), (1.18, 0.05), (1.42, 0))
    f.P.add('moon_orb_glow', sx=orb_halo, sy=orb_halo)

    # Crescent wings: curved downward-then-inward embrace -> whip WIDE open with rotational whip-lag & overshoot!
    f.P.add(
        'wing_left',
        x=key(t, (0.0, 0), (0.14, -14), (0.30, +68), (0.43, +74), (0.54, -124), (0.62, -136), (0.76, -114), (1.06, +24), (1.26, -8), (1.42, 0)),
        y=key(t, (0.0, 0), (0.14, -36), (0.30, +8),  (0.43, +16), (0.54, +50),  (0.62, +62),  (0.78, +48),  (1.06, -18), (1.26, +6), (1.42, 0)),
        r=key(t, (0.0, 0), (0.14, +9),  (0.30, -20), (0.43, -24), (0.54, +30),  (0.64, +40),  (0.78, +32),  (1.08, -10), (1.28, +3), (1.43, 0)),
        sx=key(t, (0.0, 0), (0.16, -0.03), (0.36, -0.075), (0.54, +0.05), (0.64, +0.04), (1.06, -0.025), (1.38, 0)),
    )
    f.P.add(
        'wing_right',
        x=key(t, (0.0, 0), (0.16, +16), (0.32, -70), (0.44, -76), (0.56, +128), (0.64, +140), (0.78, +116), (1.10, -24), (1.29, +8), (1.44, 0)),
        y=key(t, (0.0, 0), (0.16, -40), (0.32, +14), (0.44, +22), (0.56, +56),  (0.64, +68),  (0.80, +52),  (1.10, -16), (1.29, +6), (1.44, 0)),
        r=key(t, (0.0, 0), (0.16, -10), (0.32, +22), (0.44, +26), (0.56, -32),  (0.66, -42),  (0.80, -34),  (1.12, +10), (1.31, -3), (1.44, 0)),
        sx=key(t, (0.0, 0), (0.18, -0.03), (0.38, -0.075), (0.56, +0.05), (0.66, +0.04), (1.10, -0.025), (1.40, 0)),
    )

    # Shards trail the wing arcs by ~0.04s with centrifugal flourish
    f.P.add(
        'shards_left',
        x=key(t, (0.0, 0), (0.16, -10), (0.34, +40), (0.45, +44), (0.57, -96), (0.66, -108), (0.82, -84), (1.12, +18), (1.32, -5), (1.44, 0)),
        y=key(t, (0.0, 0), (0.16, -28), (0.34, +22), (0.45, +30), (0.57, +64), (0.66, +76),  (0.84, +54), (1.12, -16), (1.34, 0)),
        r=key(t, (0.0, 0), (0.18, +14), (0.36, -26), (0.46, -30), (0.58, +42), (0.68, +52),  (1.14, -14), (1.42, 0)),
    )
    f.P.add(
        'shards_right',
        x=key(t, (0.0, 0), (0.18, +12), (0.36, -42), (0.46, -46), (0.59, +98), (0.68, +110), (0.84, +86), (1.14, -18), (1.34, +5), (1.44, 0)),
        y=key(t, (0.0, 0), (0.18, -32), (0.36, +26), (0.46, +34), (0.59, +68), (0.68, +80),  (0.86, +58), (1.14, -14), (1.36, 0)),
        r=key(t, (0.0, 0), (0.20, -14), (0.38, +26), (0.48, +32), (0.60, -44), (0.70, -54),  (1.16, +14), (1.43, 0)),
    )

    # Cool Nightfall moonlight wash + blazing corona & glacial-cyan eye ignition peaking at 0.62s!
    release_glow = key(t, (0.0, 0), (0.24, 0.30), (0.44, 0.42), (0.56, 0.92), (0.62, 1.0), (0.78, 0.62), (1.18, 0.08), (1.42, 0))
    flash = bump(t, 0.52, 0.62, 0.78)
    cool = 0.22 * release_glow + 0.12 * flash
    f.tint = (1.0 - cool * 0.65, 1.0 - cool * 0.05, 1.0, 1.0)
    f.glow['moon_orb_glow'] = clamp(f.glow['moon_orb_glow'] + (0.28 + 0.68 * release_glow + 0.22 * flash) * env)
    f.glow['eye_lunar_glow'] = clamp(f.glow['eye_lunar_glow'] + (0.28 + 0.78 * release_glow + 0.26 * flash) * env)
    set_slot_rgba(f, 'moon_orb_glow', 0.84 + 0.16 * flash, 0.98, 1.0, 1.0)

    # Radial crystal shard fan blossoms explosively right on the 0.62s release beat!
    burst_u = seg(t, 0.50, 1.06)
    apply_ice_burst(f, burst_u, spread_x=208.0, lift_y=142.0, base_y=42.0, rot_deg=30.0, scale_peak=1.30, alpha_peak=0.98)
    return f


# ------------------------------------------------------------------
# 3. attack (1.35s, event hit @ 0.54s) — 寒月凛斩 Asymmetric Lunar Cleave
#    Curved S-arc coil & tense hold -> explosive 0.11s asymmetric X-scissor cleave -> recoil & spring settle!
# ------------------------------------------------------------------
def anim_attack(t):
    f = Frame()
    D = 1.35
    env = hold(t, 0.0, 0.08, 1.22, D)
    idle_pose(f, 0.0, 1.0 - env, reset_fx=False)
    hide_fx(f)

    # Subtle tension quiver at top of coiled hold (0.28..0.41s)
    coil_trem = hold(t, 0.26, 0.30, 0.39, 0.43) * math.sin(t * 68.0)

    # Whole totem arcs BACK & UP (+58x, +26y) -> tense hold -> explosive curved lunge DOWN & FORWARD (-86x, -16y) @ 0.54s!
    f.P.add(
        'hover_core',
        x=key(t, (0.0, 0), (0.16, +32), (0.28, +56), (0.41, +62), (0.49, -42), (0.54, -86), (0.63, -94), (0.86, +26), (1.06, -9), (1.22, +3), (1.34, 0))
          + 2.4 * coil_trem,
        y=IDLE_BASE_Y * env
          + key(t, (0.0, 0), (0.16, +18), (0.28, +26), (0.41, +28), (0.49, +4), (0.54, -15), (0.64, -20), (0.88, +14), (1.08, -5), (1.32, 0)),
    )

    # Staggered kinetic stone whip wave: keystone (0.51s) -> pillar_mid (0.53s) -> horned_mask (0.54s)!
    f.P.add(
        'keystone_ice',
        x=key(t, (0.0, 0), (0.26, +14), (0.39, +16), (0.51, -18), (0.60, -20), (0.84, +7), (1.04, -2.5), (1.26, 0)),
        y=key(t, (0.0, 0), (0.26, +10), (0.39, +12), (0.51, -8),  (0.62, -10), (0.86, +4), (1.22, 0)),
        r=key(t, (0.0, 0), (0.26, -8),  (0.39, -9.5), (0.51, +11), (0.60, +12.5), (0.84, -4.5), (1.06, +1.5), (1.26, 0)),
    )
    f.P.add(
        'pillar_mid',
        x=key(t, (0.0, 0), (0.28, +10), (0.40, +12), (0.53, -14), (0.62, -16), (0.86, +6), (1.08, -2), (1.28, 0)),
        r=key(t, (0.0, 0), (0.28, -13), (0.40, -15), (0.53, +16.5), (0.62, +18), (0.86, -6.5), (1.08, +2.2), (1.28, 0)),
        sx=key(t, (0.0, 0), (0.28, -0.028), (0.40, -0.032), (0.54, +0.050), (0.64, +0.024), (0.88, -0.016), (1.18, 0)),
        sy=key(t, (0.0, 0), (0.28, +0.030), (0.40, +0.034), (0.54, -0.044), (0.64, -0.020), (0.88, +0.015), (1.18, 0)),
    )
    f.P.add(
        'horned_mask',
        x=key(t, (0.0, 0), (0.30, +20), (0.42, +24), (0.54, -30), (0.64, -34), (0.88, +12), (1.10, -4), (1.32, 0)),
        y=key(t, (0.0, 0), (0.30, -10), (0.42, -12), (0.54, +14), (0.64, +10), (0.90, -5),  (1.28, 0)),
        r=key(t, (0.0, 0), (0.30, -18), (0.42, -21), (0.54, +24.5), (0.64, +27), (0.88, -9.5), (1.10, +3.2), (1.32, 0)),
    )

    # Moon orb trails whip-lag then slingshots fiercely forward bright on the cleave!
    f.P.add(
        'moon_orb',
        x=key(t, (0.0, 0), (0.32, +26), (0.43, +30), (0.55, -36), (0.66, -42), (0.92, +18), (1.14, -7), (1.34, 0)),
        y=key(t, (0.0, 0), (0.30, -24), (0.42, -28), (0.55, +34), (0.66, +26), (0.92, -10), (1.30, 0)),
        r=key(t, (0.0, 0), (0.32, -18), (0.43, -22), (0.55, +26), (0.66, +30), (0.92, -12), (1.32, 0)),
        sx=key(t, (0.0, 0), (0.30, -0.06), (0.42, -0.04), (0.54, +0.16), (0.64, +0.11), (0.92, -0.03), (1.28, 0)),
        sy=key(t, (0.0, 0), (0.30, -0.06), (0.42, -0.04), (0.54, +0.16), (0.64, +0.11), (0.92, -0.03), (1.28, 0)),
    )
    orb_fl = key(t, (0.0, 0), (0.30, 0.12), (0.42, 0.16), (0.54, 0.52), (0.64, 0.34), (0.96, 0.04), (1.30, 0))
    f.P.add('moon_orb_glow', sx=orb_fl, sy=orb_fl)

    # ASYMMETRIC SCISSORING SCYTHE WINGS (ZERO windshield-wiper symmetry!):
    # Lead blade (`wing_left`): coils LOW & BACK (+46x, -22y, -32°) -> whips HIGH-LEFT upward-forward scythe (-152x, +72y, +56°)!
    f.P.add(
        'wing_left',
        x=key(t, (0.0, 0), (0.14, +26), (0.28, +45), (0.41, +48), (0.49, -92), (0.54, -152), (0.63, -164), (0.90, +30), (1.12, -9), (1.34, 0)),
        y=key(t, (0.0, 0), (0.14, -18), (0.28, -20), (0.41, -24), (0.49, +32), (0.54, +72),  (0.63, +84),  (0.90, +18), (1.12, -5), (1.34, 0)),
        r=key(t, (0.0, 0), (0.14, -18), (0.28, -30), (0.41, -34), (0.49, +24), (0.54, +56),  (0.63, +64),  (0.90, -14), (1.12, +4), (1.34, 0)),
        sx=key(t, (0.0, 0), (0.28, -0.05), (0.41, -0.06), (0.54, +0.06), (0.64, +0.04), (0.90, -0.03), (1.30, 0)),
    )
    # Rear blade (`wing_right`): coils HIGH & FAR BACK (+102x, +66y, -49°) -> cleaves LOW-LEFT right across the front (-182x, -46y, +54°)!
    f.P.add(
        'wing_right',
        x=key(t, (0.0, 0), (0.16, +58), (0.29, +100), (0.42, +106), (0.50, -28), (0.54, -182), (0.65, -206), (0.92, +38), (1.14, -10), (1.34, 0)),
        y=key(t, (0.0, 0), (0.16, +42), (0.29, +65),  (0.42, +70),  (0.50, +12), (0.54, -46),  (0.65, -58),  (0.92, -18), (1.14, +6),  (1.34, 0)),
        r=key(t, (0.0, 0), (0.16, -28), (0.29, -48),  (0.42, -52),  (0.50, -6),  (0.54, +54),  (0.65, +64),  (0.92, -16), (1.14, +5),  (1.34, 0)),
        sx=key(t, (0.0, 0), (0.29, -0.06), (0.42, -0.07), (0.54, +0.065), (0.66, +0.04), (0.92, -0.03), (1.32, 0)),
    )

    # Shards trail the asymmetric scissor arcs with whip lag
    f.P.add(
        'shards_left',
        x=key(t, (0.0, 0), (0.31, +34), (0.43, +38), (0.56, -116), (0.66, -130), (0.94, +24), (1.16, -7), (1.34, 0)),
        y=key(t, (0.0, 0), (0.31, -24), (0.43, -28), (0.56, +56),  (0.66, +68),  (0.94, +14), (1.32, 0)),
        r=key(t, (0.0, 0), (0.31, -28), (0.43, -32), (0.56, +50),  (0.68, +62),  (0.94, -18), (1.33, 0)),
    )
    f.P.add(
        'shards_right',
        x=key(t, (0.0, 0), (0.32, +68), (0.44, +74), (0.57, -118), (0.68, -138), (0.96, +28), (1.18, -8), (1.34, 0)),
        y=key(t, (0.0, 0), (0.32, +44), (0.44, +48), (0.57, -42),  (0.68, -54),  (0.96, -16), (1.33, 0)),
        r=key(t, (0.0, 0), (0.32, -38), (0.44, -44), (0.57, +48),  (0.69, +60),  (0.96, -18), (1.34, 0)),
    )

    hit_glow = key(t, (0.0, 0), (0.28, 0.24), (0.42, 0.34), (0.54, 0.96), (0.66, 0.60), (0.98, 0.08), (1.32, 0))
    f.glow['moon_orb_glow'] = clamp(f.glow['moon_orb_glow'] + (0.26 + 0.62 * hit_glow) * env)
    f.glow['eye_lunar_glow'] = clamp(f.glow['eye_lunar_glow'] + (0.28 + 0.78 * hit_glow) * env)

    # Painterly leftward Lunar Frost Crescent Slash Wave launching at blazing speed right through hit @ 0.54s!
    if 0.44 <= t <= 0.88:
        wu = seg(t, 0.44, 0.88)
        # Blazing initial snap travel (quartic ease-out) curving slightly downward as it rips left
        travel = 1.0 - (1.0 - wu) ** 3.4
        wx = -52.0 - 655.0 * travel
        wy = +34.0 * math.sin(wu * math.pi * 0.88) - 28.0 * travel
        wr = +18.0 - 34.0 * travel
        wa = ease_out(seg(t, 0.44, 0.50)) * (1.0 - ease_in(seg(t, 0.62, 0.88)))
        wsx = (0.58 + 0.88 * ease_out(seg(t, 0.44, 0.54)) + 0.14 * wu) - 1.0
        wsy = (0.72 + 0.60 * ease_out(seg(t, 0.44, 0.54)) - 0.22 * ease_in(seg(t, 0.60, 0.88))) - 1.0
        f.P.add('lunar_wave_bone', x=wx, y=wy, r=wr, sx=wsx, sy=wsy)
        set_slot_rgba(f, 'lunar_wave', 0.95, 1.0, 1.0, clamp(wa * 1.16))

    return f


# ------------------------------------------------------------------
# 4. power_up (1.30s, event release @ 0.58s) — Partner-Death Instant Nightfall Surge
#    Deep heavy crush coil + seismic hold (0.24..0.42s) -> explosive skyward Nightfall eruption @ 0.58s!
# ------------------------------------------------------------------
def anim_power_up(t):
    f = Frame()
    D = 1.30
    env = hold(t, 0.0, 0.08, 1.18, D)
    idle_pose(f, 0.0, 1.0 - env, reset_fx=False)
    hide_fx(f)

    trem_coil = hold(t, 0.20, 0.25, 0.40, 0.45) * math.sin(t * 80.0)
    trem_peak = bump(t, 0.48, 0.58, 0.78) * math.sin(t * 62.0)

    # Heavy squat/crush coil (-36y) -> explosive skyward surge (+62y) peaking at 0.58s -> buoyant damped settle!
    f.P.add(
        'hover_core',
        x=key(t, (0.0, 0), (0.24, +8), (0.42, +10), (0.58, -8), (0.76, -4), (1.02, +5), (1.26, 0))
          + 6.5 * trem_coil + 5.2 * trem_peak,
        y=IDLE_BASE_Y * env
          + key(t, (0.0, 0), (0.24, -34), (0.42, -38), (0.51, +42), (0.58, +64), (0.74, +54), (1.00, -14), (1.16, +5), (1.28, 0)),
        r=key(t, (0.0, 0), (0.24, +3.2), (0.42, +3.6), (0.54, -3.4), (0.62, -2.8), (1.00, +1.6), (1.26, 0)) + 2.0 * trem_peak,
    )

    # Keystone crushes tight -> slams DOWN (-58px) on eruption -> rebounds FIRST (0.92s)
    f.P.add(
        'keystone_ice',
        x=-3.5 * trem_coil - 2.5 * trem_peak,
        y=key(t, (0.0, 0), (0.24, +24), (0.42, +28), (0.52, -52), (0.58, -60), (0.74, -48), (0.92, +14), (1.08, -5), (1.25, 0)),
        r=key(t, (0.0, 0), (0.24, +5.5), (0.42, +6.5), (0.54, -8.5), (0.62, -7.0), (0.92, +3.2), (1.12, -1.0), (1.26, 0)),
        sx=key(t, (0.0, 0), (0.24, +0.056), (0.42, +0.060), (0.54, -0.052), (0.62, -0.044), (0.92, +0.024), (1.24, 0)),
        sy=key(t, (0.0, 0), (0.24, -0.056), (0.42, -0.060), (0.54, +0.066), (0.62, +0.058), (0.92, -0.024), (1.24, 0)),
    )

    # Pillar heavy crush squash (sx +0.06, sy -0.06) -> towering vertical stretch (sy +0.08, sx -0.06) @ 0.58s!
    f.P.add(
        'pillar_mid',
        x=+3.0 * trem_coil + 2.5 * trem_peak,
        y=key(t, (0.0, 0), (0.24, +4), (0.42, +6), (0.58, -6), (0.76, -2), (1.00, -14), (1.16, +4.5), (1.28, 0)),
        sx=key(t, (0.0, 0), (0.24, +0.058), (0.42, +0.062), (0.52, -0.058), (0.58, -0.062), (0.74, -0.026), (1.00, +0.032), (1.16, -0.010), (1.28, 0)),
        sy=key(t, (0.0, 0), (0.24, -0.058), (0.42, -0.062), (0.52, +0.076), (0.58, +0.082), (0.74, +0.036), (1.00, -0.030), (1.16, +0.011), (1.28, 0)),
    )

    # Horned mask hunkers low -> blasts skyward +64px with fierce backward gaze -> rebounds THIRD (1.08s)
    f.P.add(
        'horned_mask',
        x=+4.0 * trem_coil - 3.0 * trem_peak,
        y=key(t, (0.0, 0), (0.24, -24), (0.42, -28), (0.52, +52), (0.58, +64), (0.74, +54), (1.08, -16), (1.20, +5), (1.29, 0)),
        r=key(t, (0.0, 0), (0.24, +8.0), (0.42, +9.6), (0.53, -10.8), (0.58, -12.4), (0.76, -8.0), (1.08, +4.0), (1.26, 0)),
        sx=key(t, (0.0, 0), (0.24, +0.048), (0.42, +0.052), (0.54, -0.042), (0.62, +0.026), (1.08, +0.020), (1.28, 0)),
        sy=key(t, (0.0, 0), (0.24, -0.048), (0.42, -0.052), (0.54, +0.060), (0.62, +0.042), (1.08, -0.020), (1.28, 0)),
    )

    # Moon orb burrows deep then erupts sky-high (+126px) with blinding glacial corona!
    f.P.add(
        'moon_orb',
        x=key(t, (0.0, 0), (0.22, -16), (0.40, +16), (0.52, -14), (0.58, +4), (0.80, +18), (1.08, -8), (1.28, 0)) + 4.8 * trem_peak,
        y=key(t, (0.0, 0), (0.24, -26), (0.41, -28), (0.52, +104), (0.58, +126), (0.76, +116), (1.14, -12), (1.24, +4), (1.29, 0)),
        r=key(t, (0.0, 0), (0.24, -18), (0.42, +16), (0.58, -28), (0.84, +20), (1.12, -8), (1.29, 0)),
        sx=key(t, (0.0, 0), (0.24, -0.10), (0.42, -0.06), (0.54, +0.24), (0.58, +0.30), (0.76, +0.18), (1.10, -0.04), (1.28, 0)),
        sy=key(t, (0.0, 0), (0.24, -0.10), (0.42, -0.06), (0.54, +0.24), (0.58, +0.30), (0.76, +0.18), (1.10, -0.04), (1.28, 0)),
    )
    halo_s = key(t, (0.0, 0), (0.24, 0.16), (0.42, 0.24), (0.54, 0.72), (0.58, 0.90), (0.78, 0.48), (1.12, 0.06), (1.28, 0))
    f.P.add('moon_orb_glow', sx=halo_s, sy=halo_s)

    # Wings clamp tightly along curved crush arc -> EXPLODE fiercely wide & high with subtle left/right stagger!
    f.P.add(
        'wing_left',
        x=key(t, (0.0, 0), (0.14, -16), (0.28, +66), (0.42, +74), (0.52, -138), (0.58, -152), (0.74, -124), (1.02, +26), (1.18, -8), (1.29, 0)),
        y=key(t, (0.0, 0), (0.14, -36), (0.28, -12), (0.42, -6),  (0.52, +58),  (0.58, +72),  (0.76, +52),  (1.02, -18), (1.18, +6), (1.29, 0)),
        r=key(t, (0.0, 0), (0.14, +10), (0.28, -22), (0.42, -26), (0.52, +36),  (0.60, +46),  (0.76, +34),  (1.04, -12), (1.20, +4), (1.29, 0)) + 4.5 * trem_peak,
        sx=key(t, (0.0, 0), (0.34, -0.075), (0.58, +0.065), (1.02, -0.025), (1.28, 0)),
    )
    f.P.add(
        'wing_right',
        x=key(t, (0.0, 0), (0.16, +18), (0.30, -68), (0.43, -76), (0.54, +142), (0.60, +156), (0.76, +126), (1.05, -26), (1.20, +8), (1.29, 0)),
        y=key(t, (0.0, 0), (0.16, -40), (0.30, -8),  (0.43, -2),  (0.54, +64),  (0.60, +78),  (0.78, +56),  (1.05, -16), (1.20, +6), (1.29, 0)),
        r=key(t, (0.0, 0), (0.16, -12), (0.30, +24), (0.43, +28), (0.54, -38),  (0.62, -48),  (0.78, -36),  (1.06, +12), (1.22, -4), (1.29, 0)) - 4.5 * trem_peak,
        sx=key(t, (0.0, 0), (0.36, -0.075), (0.60, +0.065), (1.05, -0.025), (1.29, 0)),
    )

    f.P.add(
        'shards_left',
        x=key(t, (0.0, 0), (0.30, +42), (0.43, +46), (0.55, -108), (0.62, -122), (0.80, -92), (1.06, +20), (1.28, 0)),
        y=key(t, (0.0, 0), (0.30, -18), (0.43, -12), (0.55, +74),  (0.62, +88),  (0.82, +62), (1.06, -16), (1.28, 0)),
        r=key(t, (0.0, 0), (0.32, -30), (0.44, -34), (0.56, +52),  (0.64, +64),  (1.08, -16), (1.29, 0)) + 7.5 * trem_peak,
    )
    f.P.add(
        'shards_right',
        x=key(t, (0.0, 0), (0.32, -44), (0.44, -48), (0.57, +112), (0.64, +124), (0.82, +94), (1.08, -20), (1.29, 0)),
        y=key(t, (0.0, 0), (0.32, -14), (0.44, -8),  (0.57, +78),  (0.64, +92),  (0.84, +66), (1.08, -14), (1.29, 0)),
        r=key(t, (0.0, 0), (0.34, +32), (0.45, +36), (0.58, -54),  (0.66, -66),  (1.10, +16), (1.29, 0)) - 7.5 * trem_peak,
    )

    surge_g = key(t, (0.0, 0), (0.24, 0.34), (0.42, 0.46), (0.53, 0.94), (0.58, 1.0), (0.76, 0.68), (1.10, 0.08), (1.28, 0))
    flare = bump(t, 0.48, 0.58, 0.80)
    f.tint = (1.0 - 0.18 * surge_g, 1.0, 1.0, 1.0)
    f.glow['moon_orb_glow'] = clamp(f.glow['moon_orb_glow'] + (0.30 + 0.72 * surge_g + 0.24 * flare) * env)
    f.glow['eye_lunar_glow'] = clamp(f.glow['eye_lunar_glow'] + (0.32 + 0.86 * surge_g + 0.28 * flare) * env)
    set_slot_rgba(f, 'moon_orb_glow', 0.80 + 0.20 * flare, 0.98, 1.0, 1.0)

    burst_u = seg(t, 0.46, 1.02)
    apply_ice_burst(f, burst_u, spread_x=236.0, lift_y=162.0, base_y=48.0, rot_deg=38.0, scale_peak=1.38, alpha_peak=1.0)
    return f


# ------------------------------------------------------------------
# 5. defend (1.20s, event release @ 0.52s) — 星幕护持 / 月华凝势
#    Outward anticipation arc -> 3D-foreshortened orbital wing sweep -> magnetic CLACK lock @ 0.52s -> proud hold!
# ------------------------------------------------------------------
def anim_defend(t):
    f = Frame()
    D = 1.20
    env = hold(t, 0.0, 0.08, 1.08, D)
    idle_pose(f, 0.0, 1.0 - env, reset_fx=False)
    hide_fx(f)

    # Compact fortified stance with sharp magnetic *clack* micro-bounce right at 0.52s!
    f.P.add(
        'hover_core',
        x=key(t, (0.0, 0), (0.18, -6), (0.48, +16), (0.52, +14), (0.60, +13), (0.84, +12), (1.04, -3), (1.18, 0)),
        y=IDLE_BASE_Y * env
          + key(t, (0.0, 0), (0.18, -10), (0.42, +14), (0.50, +4), (0.54, +11), (0.64, +9), (0.84, +10), (1.04, -4), (1.18, 0)),
        r=key(t, (0.0, 0), (0.18, +1.5), (0.48, -2.8), (0.54, -2.0), (0.84, -2.0), (1.16, 0)),
    )
    f.P.add(
        'keystone_ice',
        y=key(t, (0.0, 0), (0.18, -6), (0.48, +20), (0.52, +16), (0.60, +17), (0.84, +15), (1.04, -4), (1.18, 0)),
        r=key(t, (0.0, 0), (0.18, +2.5), (0.50, -3.0), (0.84, -1.5), (1.16, 0)),
    )
    f.P.add(
        'pillar_mid',
        sx=key(t, (0.0, 0), (0.20, -0.014), (0.49, +0.032), (0.54, +0.012), (0.64, +0.016), (0.84, +0.014), (1.14, 0)),
        sy=key(t, (0.0, 0), (0.20, +0.014), (0.49, -0.026), (0.54, -0.010), (0.64, -0.012), (0.84, -0.010), (1.14, 0)),
    )
    f.P.add(
        'horned_mask',
        y=key(t, (0.0, 0), (0.18, +6), (0.49, -18), (0.54, -13), (0.64, -14), (0.84, -13), (1.04, +4), (1.18, 0)),
        r=key(t, (0.0, 0), (0.18, -2.2), (0.49, +3.6), (0.55, +2.2), (0.84, +2.0), (1.16, 0)),
    )

    # Moon orb rises calmly above the locked lunar shield glowing pale frost-silver
    f.P.add(
        'moon_orb',
        y=key(t, (0.0, 0), (0.18, -8), (0.48, +38), (0.54, +30), (0.66, +32), (0.84, +28), (1.06, -5), (1.18, 0)),
        sx=key(t, (0.0, 0), (0.20, -0.04), (0.50, +0.16), (0.56, +0.10), (0.84, +0.09), (1.16, 0)),
        sy=key(t, (0.0, 0), (0.20, -0.04), (0.50, +0.16), (0.56, +0.10), (0.84, +0.09), (1.16, 0)),
    )
    orb_g = key(t, (0.0, 0), (0.20, 0.04), (0.50, 0.38), (0.58, 0.24), (0.84, 0.22), (1.16, 0))
    f.P.add('moon_orb_glow', sx=orb_g, sy=orb_g)

    # Curved 3D-foreshortened orbital wing sweep:
    # 1) Anticipation outward-down arc (0.00..0.22s)
    # 2) Sweeping curved front orbit with 3D sx compression (-0.14 @ 0.36s)
    # 3) Sharp magnetic CLACK lock @ 0.50..0.52s (+102 -> +96 -> +92 -> +96 non-crossing `()` shield, ~54px crisp gap!)
    # 4) Proud fortified hold (0.52..0.84s) -> gentle curved orbital glide back to rest!
    # Note: flipped wing_right sits 15px lower than wing_left in rest pose, so wing_right lifts +15px higher to align symmetrically!
    f.P.add(
        'wing_left',
        x=key(t, (0.0, 0), (0.18, -32), (0.34, +34), (0.49, +102), (0.52, +96), (0.58, +91), (0.66, +96), (0.84, +95), (1.02, -16), (1.18, 0)),
        y=key(t, (0.0, 0), (0.18, -14), (0.36, +32), (0.49, +16),  (0.53, +20), (0.66, +18), (0.84, +18), (1.00, -14), (1.18, 0)),
        r=key(t, (0.0, 0), (0.18, +13), (0.36, -8),  (0.49, +6.0), (0.53, +3.0), (0.64, +3.5), (0.84, +3.2), (1.02, -6.5), (1.18, 0)),
        sx=key(t, (0.0, 0), (0.18, -0.04), (0.36, -0.14), (0.50, +0.090), (0.56, +0.058), (0.84, +0.056), (1.00, -0.075), (1.18, 0)),
        sy=key(t, (0.0, 0), (0.18, +0.02), (0.36, +0.04), (0.50, +0.082), (0.56, +0.058), (0.84, +0.056), (1.00, -0.020), (1.18, 0)),
    )
    f.P.add(
        'wing_right',
        x=key(t, (0.0, 0), (0.20, +34), (0.36, -32), (0.50, -102), (0.53, -96), (0.59, -91), (0.67, -96), (0.84, -95), (1.03, +16), (1.18, 0)),
        y=key(t, (0.0, 0), (0.20, -10), (0.37, +46), (0.50, +30),  (0.54, +34), (0.67, +32), (0.84, +32), (1.01, -12), (1.18, 0)),
        r=key(t, (0.0, 0), (0.20, -13), (0.37, +8),  (0.50, -6.0), (0.54, -3.0), (0.65, -3.5), (0.84, -3.2), (1.03, +6.5), (1.18, 0)),
        sx=key(t, (0.0, 0), (0.20, -0.04), (0.37, -0.14), (0.51, +0.090), (0.57, +0.058), (0.84, +0.056), (1.01, -0.075), (1.18, 0)),
        sy=key(t, (0.0, 0), (0.20, +0.02), (0.37, +0.04), (0.51, +0.082), (0.57, +0.058), (0.84, +0.056), (1.01, -0.020), (1.18, 0)),
    )

    # Shards orbit smoothly along the outer rim of the shield arc and lock cleanly at 0.52s
    f.P.add(
        'shards_left',
        x=key(t, (0.0, 0), (0.20, -24), (0.38, +32), (0.51, +88), (0.56, +80), (0.84, +82), (1.04, -14), (1.18, 0)),
        y=key(t, (0.0, 0), (0.20, -12), (0.38, +36), (0.51, +26), (0.84, +24), (1.02, -10), (1.18, 0)),
        r=key(t, (0.0, 0), (0.20, +16), (0.51, -14), (0.84, -10), (1.18, 0)),
        sx=key(t, (0.0, 0), (0.38, -0.10), (0.52, +0.05), (0.84, +0.04), (1.02, -0.05), (1.18, 0)),
    )
    f.P.add(
        'shards_right',
        x=key(t, (0.0, 0), (0.22, +24), (0.40, -32), (0.52, -88), (0.57, -80), (0.84, -82), (1.05, +14), (1.18, 0)),
        y=key(t, (0.0, 0), (0.22, -8),  (0.40, +52), (0.52, +44), (0.84, +42), (1.03, -8),  (1.18, 0)),
        r=key(t, (0.0, 0), (0.22, -16), (0.52, +14), (0.84, +10), (1.18, 0)),
        sx=key(t, (0.0, 0), (0.40, -0.10), (0.53, +0.05), (0.84, +0.04), (1.03, -0.05), (1.18, 0)),
    )

    clack = bump(t, 0.44, 0.52, 0.72)
    guard_g = key(t, (0.0, 0), (0.20, 0.12), (0.52, 0.72), (0.84, 0.54), (1.16, 0))
    f.glow['moon_orb_glow'] = clamp(f.glow['moon_orb_glow'] + (0.28 + 0.42 * guard_g + 0.26 * clack) * env)
    f.glow['eye_lunar_glow'] = clamp(f.glow['eye_lunar_glow'] + (0.28 + 0.46 * guard_g + 0.30 * clack) * env)
    w_shimmer = 0.94 + 0.06 * clack
    set_slot_rgba(f, 'wing_left', w_shimmer, 0.99, 1.0, 1.0)
    set_slot_rgba(f, 'wing_right', w_shimmer, 0.99, 1.0, 1.0)
    return f


# ------------------------------------------------------------------
# 6. hurt (0.55s) — Instant 0.06s Impact Whip Right + Slingshot Orb Oscillation & Async Shard Scatter
# ------------------------------------------------------------------
def anim_hurt(t):
    f = Frame()
    D = 0.55
    env = hold(t, 0.0, 0.025, 0.45, D)
    idle_pose(f, 0.0, 1.0 - env, reset_fx=False)
    hide_fx(f)

    osc = kick(t, 0.05, freq=5.2, damp=6.4) * hold(t, 0.02, 0.06, 0.42, D)

    # Instant 0.06s violent impact knockback right (+52px) + damped magnetic rebound
    f.P.add(
        'hover_core',
        x=key(t, (0.0, 0), (0.06, +52), (0.14, +44), (0.28, -14), (0.40, +5), (0.53, 0)) + 5.5 * osc,
        y=IDLE_BASE_Y * env + key(t, (0.0, 0), (0.06, -18), (0.22, +8), (0.38, -3), (0.52, 0)),
    )

    # Staggered stone whip: horned_mask snaps hardest (-25°) > pillar_mid (-14.5°) > keystone (-8.5°)!
    f.P.add(
        'keystone_ice',
        x=key(t, (0.0, 0), (0.05, +12), (0.24, -4), (0.48, 0)),
        r=key(t, (0.0, 0), (0.05, -8.5), (0.24, +3.5), (0.38, -1.2), (0.50, 0)) - 1.5 * osc,
    )
    f.P.add(
        'pillar_mid',
        x=key(t, (0.0, 0), (0.06, +14), (0.26, -5), (0.50, 0)),
        r=key(t, (0.0, 0), (0.06, -14.5), (0.14, -12.0), (0.28, +5.5), (0.40, -2.0), (0.52, 0)) - 2.2 * osc,
        sx=key(t, (0.0, 0), (0.06, -0.038), (0.22, +0.022), (0.46, 0)),
        sy=key(t, (0.0, 0), (0.06, +0.032), (0.22, -0.018), (0.46, 0)),
    )
    f.P.add(
        'horned_mask',
        x=key(t, (0.0, 0), (0.07, +30), (0.15, +24), (0.30, -11), (0.42, +4), (0.53, 0)) + 4.0 * osc,
        y=key(t, (0.0, 0), (0.07, +10), (0.26, -6), (0.50, 0)),
        r=key(t, (0.0, 0), (0.07, -25.0), (0.14, -21.5), (0.30, +9.5), (0.42, -3.5), (0.53, 0)) - 3.6 * osc,
    )

    # Moon orb slingshots RIGHT past the horn (+48px) then springs LEFT past center (-34px) in damped oscillation!
    f.P.add(
        'moon_orb',
        x=key(t, (0.0, 0), (0.08, +48), (0.21, -34), (0.33, +16), (0.44, -6), (0.53, 0)) + 12.0 * osc,
        y=key(t, (0.0, 0), (0.08, +24), (0.19, -18), (0.31, +10), (0.44, -4), (0.53, 0)),
        r=key(t, (0.0, 0), (0.08, -32), (0.22, +24), (0.36, -10), (0.52, 0)) + 14.0 * osc,
    )

    # Wings & frost shards jolt outward ASYNCHRONOUSLY before snapping back magnetically!
    f.P.add(
        'wing_left',
        x=key(t, (0.0, 0), (0.06, -44), (0.16, -34), (0.30, +18), (0.42, -6), (0.53, 0)),
        y=key(t, (0.0, 0), (0.06, +32), (0.26, -12), (0.42, +4),  (0.53, 0)),
        r=key(t, (0.0, 0), (0.06, +34), (0.16, +26), (0.30, -14), (0.43, +4), (0.53, 0)),
    )
    f.P.add(
        'wing_right',
        x=key(t, (0.0, 0), (0.08, +58), (0.18, +46), (0.33, -20), (0.44, +7), (0.54, 0)),
        y=key(t, (0.0, 0), (0.08, -28), (0.29, +14), (0.44, -4),  (0.54, 0)),
        r=key(t, (0.0, 0), (0.08, -38), (0.18, -30), (0.33, +16), (0.45, -5), (0.54, 0)),
    )
    f.P.add(
        'shards_left',
        x=key(t, (0.0, 0), (0.08, -74), (0.20, -54), (0.34, +24), (0.46, -6), (0.54, 0)),
        y=key(t, (0.0, 0), (0.08, +44), (0.32, -14), (0.53, 0)),
        r=key(t, (0.0, 0), (0.08, +56), (0.34, -18), (0.54, 0)),
    )
    f.P.add(
        'shards_right',
        x=key(t, (0.0, 0), (0.10, +78), (0.22, +58), (0.36, -24), (0.47, +6), (0.54, 0)),
        y=key(t, (0.0, 0), (0.10, -38), (0.34, +14), (0.54, 0)),
        r=key(t, (0.0, 0), (0.10, -58), (0.36, +20), (0.54, 0)),
    )

    fl = bump(t, 0.0, 0.06, 0.22)
    hit_dim = key(t, (0.0, 0), (0.06, 1.0), (0.20, 0.72), (0.48, 0.0))
    f.tint = (1.0 - 0.16 * fl, 1.0 - 0.07 * fl, 1.0, 1.0)
    f.glow['moon_orb_glow'] = clamp(f.glow['moon_orb_glow'] + (0.28 * (1.0 - 0.75 * hit_dim) + 0.30 * fl) * env)
    f.glow['eye_lunar_glow'] = clamp(f.glow['eye_lunar_glow'] + (0.28 * (1.0 - 0.90 * hit_dim)) * env)
    return f


# ------------------------------------------------------------------
# 7. die (1.15s) — Orb Shatter + True Ballistic Gravity & Double Heavy-Stone Bounces onto y = 0!
# ------------------------------------------------------------------
def anim_die(t):
    f = Frame()
    start_idle = 1.0 - ease(seg(t, 0.0, 0.12))
    idle_pose(f, 0.0, start_idle, reset_fx=False)
    hide_fx(f)

    # 0.00..0.24s: violent levitation failure shudder & moon_orb overload shatter!
    jolt = key(t, (0.0, 0), (0.07, 0.85), (0.16, 1.0), (0.26, 0.0))
    tremor = jolt * math.sin(t * 78.0)

    shatter = ease(seg(t, 0.15, 0.40))
    orb_alpha = 1.0 - shatter
    orb_s = (1.0 + 0.30 * jolt - 0.62 * shatter) - 1.0

    # Master hover_core trembles sharply during levitation failure, then neutralizes cleanly at rest
    f.P.add('hover_core', x=8.0 * tremor, y=IDLE_BASE_Y * (1.0 - start_idle) * jolt)

    # 1) keystone_ice: drops FIRST, hitting y = 0 @ 0.52s with double heavy-stone bounce!
    ks_tx, ks_ty, ks_tr = DIE_RUBBLE['keystone_ice']
    y_ks, rk_ks, p_ks = ballistic_drop(t, 0.22, 0.52, -ks_ty, v0=+22.0, h_b1=16.0, dt_b1=0.18, h_b2=4.5, dt_b2=0.10)
    f.P.add(
        'keystone_ice',
        x=ks_tx * p_ks - 4.0 * tremor,
        y=y_ks,
        r=ks_tr * p_ks + 6.5 * rk_ks + 3.0 * tremor,
    )

    # 2) pillar_mid: tips right & slams onto y = 0 @ 0.64s with tipping bounce + settle skid!
    pl_tx, pl_ty, pl_tr = DIE_RUBBLE['pillar_mid']
    y_pl, rk_pl, p_pl = ballistic_drop(t, 0.25, 0.64, -pl_ty, v0=+28.0, h_b1=28.0, dt_b1=0.22, h_b2=7.5, dt_b2=0.11)
    skid_pl = ease_out(seg(t, 0.64, 0.96))
    f.P.add(
        'pillar_mid',
        x=18.0 * jolt + (pl_tx - 16.0) * p_pl + 16.0 * skid_pl + 5.0 * tremor,
        y=y_pl,
        r=-8.0 * jolt + (pl_tr + 8.0) * p_pl - 8.0 * skid_pl + 9.0 * rk_pl,
    )

    # 3) horned_mask: tumbles & bounces TWICE onto y = 0 @ 0.78s, rolling slightly left on bounce!
    hm_tx, hm_ty, hm_tr = DIE_RUBBLE['horned_mask']
    y_hm, rk_hm, p_hm = ballistic_drop(t, 0.27, 0.78, -hm_ty, v0=+40.0, h_b1=38.0, dt_b1=0.24, h_b2=9.5, dt_b2=0.11)
    roll_hm = ease_out(seg(t, 0.78, 1.12))
    f.P.add(
        'horned_mask',
        x=16.0 * jolt + (hm_tx + 24.0) * p_hm - 24.0 * roll_hm - 6.0 * tremor,
        y=y_hm,
        r=-10.0 * jolt + (hm_tr - 14.0) * p_hm + 14.0 * roll_hm - 11.0 * rk_hm,
    )

    # Moon orb flashes blinding cyan, shatters explosively at 0.16..0.40s & vanishes!
    f.P.add('moon_orb', x=6.0 * tremor, y=+32.0 * jolt - 24.0 * shatter, sx=orb_s, sy=orb_s)
    f.P.add('moon_orb_glow', sx=0.58 * jolt, sy=0.58 * jolt)
    set_slot_rgba(f, 'moon_orb', 1.0, 1.0, 1.0, orb_alpha)
    f.glow['moon_orb_glow'] = clamp(f.glow['moon_orb_glow'] + 0.85 * jolt * orb_alpha)
    # Eyes flicker & extinguish completely
    eye_die = 1.0 - ease(seg(t, 0.14, 0.38))
    f.glow['eye_lunar_glow'] = clamp(f.glow['eye_lunar_glow'] * eye_die)

    # Radial frost crystal shatter burst centered right up at the breaking moon_orb!
    burst_u = seg(t, 0.15, 0.62)
    apply_ice_burst(f, burst_u, spread_x=210.0, lift_y=148.0, base_y=265.0, rot_deg=48.0, scale_peak=1.24, alpha_peak=0.98)

    # 4) Twin wings clatter flat onto y = 0 @ 0.86s (`wing_left`) & 0.94s (`wing_right`) with crisp double bounces!
    wl_tx, wl_ty, wl_tr = DIE_RUBBLE['wing_left']
    y_wl, rk_wl, p_wl = ballistic_drop(t, 0.28, 0.86, -wl_ty, v0=+34.0, h_b1=26.0, dt_b1=0.19, h_b2=6.0, dt_b2=0.09)
    f.P.add(
        'wing_left',
        x=wl_tx * p_wl - 18.0 * jolt,
        y=y_wl,
        r=wl_tr * p_wl - 10.0 * rk_wl + 12.0 * jolt,
    )

    wr_tx, wr_ty, wr_tr = DIE_RUBBLE['wing_right']
    y_wr, rk_wr, p_wr = ballistic_drop(t, 0.30, 0.94, -wr_ty, v0=+30.0, h_b1=22.0, dt_b1=0.14, h_b2=5.0, dt_b2=0.07)
    f.P.add(
        'wing_right',
        x=wr_tx * p_wr + 18.0 * jolt,
        y=y_wr,
        r=wr_tr * p_wr + 10.0 * rk_wr - 12.0 * jolt,
    )

    # 5) Detached frost chips scatter & bounce onto y = 0!
    sl_tx, sl_ty, sl_tr = DIE_RUBBLE['shards_left']
    y_sl, rk_sl, p_sl = ballistic_drop(t, 0.28, 0.88, -sl_ty, v0=+44.0, h_b1=20.0, dt_b1=0.17, h_b2=5.0, dt_b2=0.08)
    f.P.add('shards_left', x=sl_tx * p_sl - 22.0 * jolt, y=y_sl, r=sl_tr * p_sl - 12.0 * rk_sl)

    sr_tx, sr_ty, sr_tr = DIE_RUBBLE['shards_right']
    y_sr, rk_sr, p_sr = ballistic_drop(t, 0.31, 0.96, -sr_ty, v0=+40.0, h_b1=18.0, dt_b1=0.13, h_b2=4.0, dt_b2=0.06)
    f.P.add('shards_right', x=sr_tx * p_sr + 22.0 * jolt, y=y_sr, r=sr_tr * p_sr + 12.0 * rk_sr)

    # Seamless shadow widen via rigdef.post (0.0 at t=0 -> 0.00px continuity with idle_loop(0)!)
    f.extra['die_shadow_widen'] = ease(seg(t, 0.24, 0.94))

    # Cold lifeless slate dim once fallen
    dim = 1.0 - 0.30 * ease(seg(t, 0.34, 0.96))
    f.tint = (dim * 0.94, dim * 0.98, min(1.0, dim * 1.06), 1.0)
    return f


# ------------------------------------------------------------------
# 8. summon (0.80s, COLD_START) — Organic Staggered Tier Levitation with Magnetic Overshoot & Orb Pop
# ------------------------------------------------------------------
def anim_summon(t):
    f = Frame()
    D = 0.80
    end_idle = ease(seg(t, 0.64, D))
    idle_pose(f, 0.0, end_idle, reset_fx=False)
    hide_fx(f)

    # Master base lift with tiny buoyant settle
    f.P.add(
        'hover_core',
        y=IDLE_BASE_Y * (1.0 - end_idle) + key(t, (0.0, -24), (0.34, +8), (0.56, -3), (0.74, 0)),
    )

    # Staggered stone-by-stone levitation with crisp overshoot & magnetic bounce into lock!
    f.P.add(
        'keystone_ice',
        y=key(t, (0.0, -72), (0.28, +14), (0.44, -5), (0.60, 0)),
        r=key(t, (0.0, -20), (0.28, +5),  (0.46, -2), (0.62, 0)),
    )
    f.P.add(
        'pillar_mid',
        y=key(t, (0.0, -158), (0.06, -152), (0.38, +18), (0.54, -6), (0.68, 0)),
        r=key(t, (0.0, -16),  (0.06, -15),  (0.38, +4.5), (0.54, -1.5), (0.68, 0)),
        sx=key(t, (0.0, +0.03), (0.26, -0.04), (0.44, +0.02), (0.66, 0)),
        sy=key(t, (0.0, -0.03), (0.26, +0.05), (0.44, -0.02), (0.66, 0)),
    )
    f.P.add(
        'horned_mask',
        y=key(t, (0.0, -220), (0.12, -208), (0.46, +22), (0.62, -7), (0.76, 0)),
        r=key(t, (0.0, +18),  (0.12, +16),  (0.46, -6),  (0.62, +2), (0.76, 0)),
    )

    # Wings sweep outward along curved rising arcs, flaring briefly wide before settling cleanly
    f.P.add(
        'wing_left',
        x=key(t, (0.0, +68),  (0.16, +62),  (0.48, -28), (0.64, +8),  (0.78, 0)),
        y=key(t, (0.0, -150), (0.16, -142), (0.48, +18), (0.64, -6),  (0.78, 0)),
        r=key(t, (0.0, -34),  (0.16, -30),  (0.48, +12), (0.64, -4),  (0.78, 0)),
    )
    f.P.add(
        'wing_right',
        x=key(t, (0.0, -68),  (0.18, -62),  (0.50, +28), (0.66, -8),  (0.78, 0)),
        y=key(t, (0.0, -150), (0.18, -142), (0.50, +20), (0.66, -6),  (0.78, 0)),
        r=key(t, (0.0, +34),  (0.18, +30),  (0.50, -12), (0.66, +4),  (0.78, 0)),
    )
    f.P.add(
        'shards_left',
        x=key(t, (0.0, +48),  (0.20, +42),  (0.52, -20), (0.68, +6), (0.79, 0)),
        y=key(t, (0.0, -130), (0.20, -120), (0.52, +22), (0.68, -6), (0.79, 0)),
        r=key(t, (0.0, -40),  (0.52, +16),  (0.78, 0)),
    )
    f.P.add(
        'shards_right',
        x=key(t, (0.0, -48),  (0.22, -42),  (0.54, +20), (0.70, -6), (0.79, 0)),
        y=key(t, (0.0, -130), (0.22, -120), (0.54, +22), (0.70, -6), (0.79, 0)),
        r=key(t, (0.0, +40),  (0.54, -16),  (0.79, 0)),
    )

    # Moon orb coalesces with a crisp luminous pop!
    orb_in = ease_out(seg(t, 0.24, 0.52))
    orb_pop = key(t, (0.0, -0.72), (0.24, -0.72), (0.46, +0.12), (0.54, +0.20), (0.66, -0.04), (0.78, 0.0))
    ign = bump(t, 0.34, 0.54, 0.78)
    f.P.add(
        'moon_orb',
        y=key(t, (0.0, -48), (0.24, -44), (0.54, +22), (0.68, -5), (0.79, 0)),
        sx=orb_pop,
        sy=orb_pop,
    )
    f.P.add('moon_orb_glow', sx=0.52 * ign, sy=0.52 * ign)

    fade_in = ease(seg(t, 0.00, 0.22))
    f.tint = (1.0, 1.0, 1.0, fade_in)
    set_slot_rgba(f, 'moon_orb', 1.0, 1.0, 1.0, orb_in)
    f.glow['moon_orb_glow'] = clamp(f.glow['moon_orb_glow'] + (0.28 * orb_in + 0.72 * ign) * (1.0 - end_idle))
    f.glow['eye_lunar_glow'] = clamp(f.glow['eye_lunar_glow'] + (0.28 * ease(seg(t, 0.20, 0.48)) + 0.62 * ign) * (1.0 - end_idle))
    return f


# ------------------------------------------------------------------
# 9. revive (0.80s, COLD_START) — Reassemble Directly from Floor Rubble with Overshoot Lock & Orb Pop
# ------------------------------------------------------------------
def anim_revive(t):
    f = Frame()
    D = 0.80
    end_idle = ease(seg(t, 0.66, D))
    idle_pose(f, 0.0, end_idle, reset_fx=False)
    hide_fx(f)

    # Subtle magnetic awakening shiver at floor level before sequential liftoff!
    wake_trem = bump(t, 0.00, 0.06, 0.14) * math.sin(t * 72.0)

    ks_x, ks_y, ks_r = DIE_RUBBLE['keystone_ice']
    pl_x, pl_y, pl_r = DIE_RUBBLE['pillar_mid']
    hm_x, hm_y, hm_r = DIE_RUBBLE['horned_mask']
    wl_x, wl_y, wl_r = DIE_RUBBLE['wing_left']
    wr_x, wr_y, wr_r = DIE_RUBBLE['wing_right']
    sl_x, sl_y, sl_r = DIE_RUBBLE['shards_left']
    sr_x, sr_y, sr_r = DIE_RUBBLE['shards_right']

    f.P.add('hover_core', y=IDLE_BASE_Y * (1.0 - end_idle) + key(t, (0.0, 0), (0.44, +10), (0.64, -3), (0.78, 0)))

    # Sequential rubble levitation along curved arcs with overshoot & bounce lock!
    f.P.add(
        'keystone_ice',
        x=key(t, (0.0, ks_x), (0.32, -4), (0.50, 0)) + 2.5 * wake_trem,
        y=key(t, (0.0, ks_y), (0.32, +14), (0.48, -4.5), (0.62, 0)),
        r=key(t, (0.0, ks_r), (0.32, +5),  (0.48, -1.5), (0.62, 0)),
    )
    f.P.add(
        'pillar_mid',
        x=key(t, (0.0, pl_x), (0.06, pl_x), (0.40, -14), (0.56, +4), (0.70, 0)) - 3.0 * wake_trem,
        y=key(t, (0.0, pl_y), (0.06, pl_y), (0.40, +18), (0.56, -6), (0.70, 0)),
        r=key(t, (0.0, pl_r), (0.06, pl_r), (0.40, +6),  (0.56, -2), (0.70, 0)),
    )
    f.P.add(
        'horned_mask',
        x=key(t, (0.0, hm_x), (0.12, hm_x), (0.48, +16), (0.64, -5), (0.76, 0)) + 3.5 * wake_trem,
        y=key(t, (0.0, hm_y), (0.12, hm_y), (0.48, +22), (0.64, -7), (0.76, 0)),
        r=key(t, (0.0, hm_r), (0.12, hm_r), (0.48, -7),  (0.64, +2.5), (0.76, 0)),
    )
    f.P.add(
        'wing_left',
        x=key(t, (0.0, wl_x), (0.16, wl_x), (0.52, -22), (0.66, +7), (0.78, 0)),
        y=key(t, (0.0, wl_y), (0.16, wl_y), (0.52, +20), (0.66, -6), (0.78, 0)),
        r=key(t, (0.0, wl_r), (0.16, wl_r), (0.52, -10), (0.66, +3), (0.78, 0)),
    )
    f.P.add(
        'wing_right',
        x=key(t, (0.0, wr_x), (0.18, wr_x), (0.54, +22), (0.68, -7), (0.78, 0)),
        y=key(t, (0.0, wr_y), (0.18, wr_y), (0.54, +20), (0.68, -6), (0.78, 0)),
        r=key(t, (0.0, wr_r), (0.18, wr_r), (0.54, +10), (0.68, -3), (0.78, 0)),
    )
    f.P.add(
        'shards_left',
        x=key(t, (0.0, sl_x), (0.20, sl_x), (0.54, -16), (0.70, +5), (0.79, 0)),
        y=key(t, (0.0, sl_y), (0.20, sl_y), (0.54, +20), (0.70, -5), (0.79, 0)),
        r=key(t, (0.0, sl_r), (0.20, sl_r), (0.54, -12), (0.78, 0)),
    )
    f.P.add(
        'shards_right',
        x=key(t, (0.0, sr_x), (0.22, sr_x), (0.56, +16), (0.72, -5), (0.79, 0)),
        y=key(t, (0.0, sr_y), (0.22, sr_y), (0.56, +20), (0.72, -5), (0.79, 0)),
        r=key(t, (0.0, sr_r), (0.22, sr_r), (0.56, +12), (0.79, 0)),
    )

    # Moon orb coalesces & pops back to luminous life as the horns lock overhead!
    orb_on = ease_out(seg(t, 0.26, 0.54))
    orb_pop = key(t, (0.0, -0.70), (0.26, -0.70), (0.48, +0.14), (0.56, +0.22), (0.68, -0.04), (0.79, 0.0))
    ign = bump(t, 0.36, 0.56, 0.78)
    f.P.add(
        'moon_orb',
        y=key(t, (0.0, -42), (0.26, -40), (0.56, +24), (0.70, -5), (0.79, 0)),
        sx=orb_pop,
        sy=orb_pop,
    )
    f.P.add('moon_orb_glow', sx=0.56 * ign, sy=0.56 * ign)

    # Shadow shrinks seamlessly from wide collapsed rubble shadow back to idle hover shadow!
    f.extra['die_shadow_widen'] = 1.0 - ease(seg(t, 0.08, 0.68))

    set_slot_rgba(f, 'moon_orb', 1.0, 1.0, 1.0, orb_on)
    f.glow['moon_orb_glow'] = clamp(f.glow['moon_orb_glow'] + (0.28 * orb_on + 0.74 * ign) * (1.0 - end_idle))
    f.glow['eye_lunar_glow'] = clamp(f.glow['eye_lunar_glow'] + (0.28 * ease(seg(t, 0.22, 0.50)) + 0.66 * ign) * (1.0 - end_idle))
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
