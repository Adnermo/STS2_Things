"""Principal-Animator V2 Master Pass — 60Hz Avian Kinematics, Figure-8 Aerodynamics,
Expressive Jaw/Card Choreography & Cross-Carriage Aerial Card-Snatch Flight Clips
for ThingsSootSeagull (煤烟海鸥).

Spine 4.2 Sign Convention (Left-facing gull, Y-up, +deg = CCW):
- `torso` / `body_root`: +deg pitches nose DOWN-LEFT (dive); -deg lifts chest UP-RIGHT (flare/recoil).
- `neck` / `head`: +deg dips beak DOWN; -deg tilts head UP (squawk/proud/flinch).
- `jaw_lower`: -15.2 deg CLAMPS SHUT firmly onto `beak_card`; 0 deg is ajar rest; +24..+28 deg is WIDE OPEN!
- `beak_card`: +deg trails BACKWARD toward chest/tail in flight slipstream; -deg swings forward on braking.
- `wing_near_in`: +deg RAISES UP overhead; -deg DRIVES DOWN / tucks back.
- `wing_near_out`: -deg FOLDS carpal wrist cleanly on upstroke/dive (zero-crack limit: -46 deg);
                   +deg SNAPS OPEN on downstroke (zero-crack limit: +15 deg).
- `wing_far_in`: -deg RAISES UP-BACK; +deg DRIVES FORWARD-DOWN.
- `wing_far_out`: -deg FOLDS back (-38 deg); +deg SPREADS open (+24 deg).
- `tail`: +deg tips UP; -deg flares DOWN (air-brake); `sy > 1` fans tail wide.
- `leg_l` / `leg_r`: +deg streams BACKWARD-RIGHT (dive/flight); -deg swings FORWARD-LEFT (air-brake).
- `tag_1`: driven automatically by 240Hz second-order spring-pendulum physics (`CHAINS['luggage_tag']`)!

13 Exported Clips:
  1. `idle_loop`         (1.60s, loop=True)  — Alert sneaky hovering coastal scoundrel
  2. `holding_idle_loop` (1.50s, loop=True)  — Smug aerial thief swagger (jaw LOCKED -15.2 deg)
  3. `swoop_dive`        (0.46s, loop=False) — Cross-carriage explosive takeoff + high-speed dive TO player
  4. `snatch`            (0.42s, loop=False) — Air-brake flare + VIOLENT CHOMP @ 0.16s + upward yank!
  5. `fly_back`          (0.64s, loop=False) — 3 triumphant climbing wingbeats w/ streaming card + perch brake!
  6. `attack`            (1.05s, loop=False) — Falcon dive-coil -> whip beak peck @ 0.38s + 3-frame hitstop
  7. `cast`              (1.25s, loop=False) — Twin forward wing-clap Soot Gale (0.38s & 0.68s, hit @ 0.45s)
  8. `drop`              (0.78s, loop=False) — Dramatic startled recoil + wide-open (+28 deg) spit + 3 feathers
  9. `hurt`              (0.50s, loop=False) — Crisp mid-air feather-shedding recoil
 10. `power_up`          (1.00s, loop=False) — Deep dip -> majestic wing-flare soar + twin railway squawks
 11. `die`               (1.15s, loop=False) — Theatrical tumbling plummet flush onto carriage floor (y ~ 0)
 12. `summon`            (0.85s, loop=False) — Smooth swoop-in entrance + air-brake hover settle
 13. `revive`            (0.85s, loop=False) — Smooth swoop-in resurgence entrance + entry feathers
"""
from __future__ import annotations

import math

from motion import (
    C,
    TAU,
    avian_flap,
    bell,
    clamp,
    lerp,
    seg,
    shake,
    smooth,
    smoother,
    wing_foreshorten,
    window,
)
from rigutil import Frame

# Exact clamping / wide-open jaw angles (verified on zoom_head_beak.png & parts preview!)
JAW_CLAMP = -15.2   # Firmly clamped shut onto `beak_card`!
JAW_REST = 0.0      # Slightly ajar as painted in master art
JAW_WIDE = +25.0    # Dramatic wide-open snatch / dive approach
JAW_DROP = +28.0    # Startled wide-open card spit!

# Refined VFX alpha ceilings (strictly <= 0.54 soot, <= 0.58 smear!)
MAX_SOOT_A = 0.54
MAX_SMEAR_A = 0.58

# Airborne shadow floor during high cross-carriage flight
AIR_SHADOW_A = 0.12

# Exact hover loop phase=0 anchor values for seamless clip-to-clip blending
_SH_N0, _WR_N0, _SH_F0, _WR_F0, _LIFT0 = avian_flap(0.0)
IDLE_DY0 = 22.0 * _LIFT0 + 4.8         # +2.60px
HOLD_DY_OFFSET = 18.0
HOLD_TORSO0 = -6.2
HOLD_DY0 = HOLD_DY_OFFSET + (22.0 * _LIFT0 + 4.8) * 1.05


def _apply_shadow(
    f: Frame,
    dx: float,
    dy: float,
    alpha: float = 1.0,
    extra_sx: float = 0.0,
    extra_sy: float = 0.0,
) -> None:
    """Keep elevated ground shadow centered beneath the hovering gull and inversely scaled with altitude.
    Always writes explicit `ground_shadow` RGBA so Spine restores alpha deterministically across clips."""
    sc = clamp(1.0 - dy * 0.00110, 0.72, 1.32)
    f.P.add('ground_shadow', x=dx, sx=(sc - 1.0) + extra_sx, sy=(sc - 1.0) + extra_sy)
    f.extra.setdefault('slot_rgba', {})['ground_shadow'] = (1.0, 1.0, 1.0, clamp(alpha))


def _set_slot_alpha(f: Frame, slot: str, alpha: float, rgb: tuple[float, float, float] = (1.0, 1.0, 1.0)) -> None:
    f.extra.setdefault('slot_rgba', {})[slot] = (rgb[0], rgb[1], rgb[2], clamp(alpha))


def _apply_wings(f: Frame, sh_n: float, wr_n: float, sh_f: float, wr_f: float) -> None:
    """Apply 2-segment wings with zero-crack carpal clamps, subtle positive 2.5D foreshortening,
    and natural 3/4 far-wing vertical perspective dip during power downstrokes."""
    wn = clamp(wr_n, -46.0, 14.8)
    wf = clamp(wr_f, -38.0, 23.0)
    f.P.add('wing_near_in', r=sh_n)
    f.P.add('wing_near_out', r=wn, sx=wing_foreshorten(wn))
    # When far shoulder sweeps forward-down (`sh_f > 0`), add gentle 3/4 depth drop so the far wing
    # visibly dips behind the chest instead of jutting above the forehead!
    far_down = clamp(sh_f / 20.0, 0.0, 1.0)
    f.P.add('wing_far_in', r=sh_f, y=-24.0 * far_down, sy=-0.085 * far_down)
    f.P.add('wing_far_out', r=wf, sx=wing_foreshorten(wf) * 0.85)


def _animate_feathers(
    f: Frame,
    t: float,
    t_start: float,
    dur: float,
    count: int = 3,
    spread: float = 1.0,
    specs: list[tuple] | None = None,
) -> None:
    if specs is None:
        specs = [
            # (slot, dx_start, dy_start, dx_end, dy_peak, dy_end, rot_start, rot_spin, flutter_freq)
            # Keep feather_1 arcing cleanly ABOVE crown/beak so wide-open squawk/card stays 100% unobstructed!
            ('feather_1', -88.0, +110.0, -268.0 * spread, +150.0 * spread, +22.0 * spread, -16.0, +155.0, 3.3),
            ('feather_2', +68.0, +48.0,  +238.0 * spread, +166.0 * spread, -42.0 * spread, +22.0, -165.0, 2.9),
            ('feather_3', -38.0, -56.0,  -170.0 * spread, -32.0 * spread,  -168.0 * spread, +12.0, +132.0, 3.7),
        ]
    for idx in range(min(count, len(specs))):
        sname, dxs, dys, dxe, dyp, dye, r0, rspin, ffreq = specs[idx]
        ts = t_start + idx * 0.022
        te = ts + dur - idx * 0.014
        fa = window(t, ts, ts + 0.042, te - 0.13, te)
        if fa > 0.005:
            u = seg(t, ts, te)
            u_burst = 1.0 - (1.0 - u) ** 3.4
            fx = lerp(dxs, dxe, u_burst) + 20.0 * math.sin(TAU * ffreq * (t - ts)) * smooth(seg(u, 0.16, 0.48))
            fy = dys + dyp * math.sin(math.pi * min(1.0, u * 1.15)) + dye * (u ** 1.45)
            fr = r0 + rspin * u_burst + 26.0 * math.cos(TAU * ffreq * (t - ts))
            sc = lerp(-0.08, +0.20, smooth(seg(u, 0.0, 0.22)))
            f.P.add(sname, r=fr, x=fx, y=fy, s=sc)
            _set_slot_alpha(f, sname, fa)


def _apply_hover_base(
    f: Frame,
    t: float,
    period: float = 1.60,
    cycles: int = 2,
    amp: float = 1.0,
    dy_offset: float = 0.0,
    proud: bool = False,
) -> tuple[float, float]:
    """Reusable C1-periodic hovering gull cycle with authentic figure-8 aerodynamics."""
    phi = (cycles * t / period) % 1.0
    sh_n, wr_n, sh_f, wr_f, lift = avian_flap(phi)

    # Full-loop attitude oscillation (1 slow cycle per 2 wingbeats)
    a_slow = TAU * t / period
    slow = math.sin(a_slow)
    slow_c = math.cos(a_slow)
    a_beat = TAU * phi

    # Horizontal figure-8 hover surge + buoyant aerodynamic lift bob
    dx = (6.5 * slow + 3.2 * math.sin(a_beat)) * amp
    dy = dy_offset + (22.0 * lift + 4.8 * slow_c) * amp

    # Torso counter-pitches subtly against wingbeat thrust + volume-preserving breathing squash/stretch
    torso_base = HOLD_TORSO0 if proud else 0.0
    torso_r = torso_base + (4.2 * math.sin(a_beat + 0.10) + 2.2 * slow) * amp
    breath_s = 0.025 * math.sin(a_beat - 0.55) * amp

    f.P.add('body_root', x=dx, y=dy)
    f.P.add('torso', r=torso_r, sx=-breath_s * 0.62, sy=breath_s)

    # 2-segment figure-8 wings (crisp -45 deg carpal tuck on upstroke, +14.5 deg snap-open on downstroke!)
    _apply_wings(f, sh_n * amp, wr_n * amp, sh_f * amp, wr_f * amp)

    # Tail rudder counter-balances hover lift with smooth feather-tip aero lag & downstroke fan
    tail_r = ((-1.5 if proud else 0.0) - 5.2 * lift + 3.0 * slow) * amp
    tail_tip_r = (-6.2 * math.sin(a_beat + 1.55)) * amp
    tail_flare = (0.068 * max(0.0, -lift) + (0.055 if proud else 0.0)) * amp
    f.P.add('tail', r=tail_r, sy=tail_flare)
    f.P.add('tail_tip', r=tail_tip_r)

    # Gyroscopically stabilized deadpan coastal-scoundrel head & expressive jaw/card!
    if proud:
        # Unmistakable smug aerial thief swagger showing off the stolen card!
        swagger = math.sin(a_slow - 0.25)
        neck_r = -4.6 - 0.50 * (torso_r - torso_base) + 3.4 * slow
        head_r = -5.2 - 0.44 * (torso_r - torso_base) - 6.8 * swagger + 2.4 * math.sin(a_beat - 0.50)
        # Jaw LOCKED CLAMPED right at -15.2 deg (tiny ±0.25 deg bite pressure only)
        jaw_r = JAW_CLAMP - 0.25 * math.sin(a_beat)
        # Smooth aerodynamic pendulum swing on `beak_card` trailing the smug head sway + downstroke draft!
        card_r = +3.0 + 7.2 * math.sin(a_slow - 0.72) + 3.2 * math.sin(a_beat - 1.15)
        f.P.add('beak_card', r=card_r)
    else:
        # Alert, sneaky hovering seabird scanning the carriage with subtle head cocks & occasional squawk twitch!
        u_loop = (t % period) / period
        # Beat 1: slight inquisitive dip scanning left; Beat 2: suspicious cocked glance + tiny squawk twitch!
        scan_cock = C(
            (0.00, +1.2),
            (0.22, +6.2),
            (0.46, +3.0),
            (0.68, -6.8),
            (0.82, -5.2),
            period=1.0,
        )(u_loop)
        squawk_twitch = +7.8 * bell(u_loop, 0.72, 0.095)
        neck_r = -0.58 * torso_r + 2.6 * slow_c - 0.28 * squawk_twitch
        head_r = -0.38 * torso_r + scan_cock - 2.0 * math.sin(a_beat - 0.35) - 0.35 * squawk_twitch
        jaw_r = JAW_REST + 1.4 * math.sin(a_beat + 0.55) + squawk_twitch

    f.P.add('neck', r=neck_r)
    f.P.add('head', r=head_r)
    f.P.add('jaw_lower', r=jaw_r)

    # Organic out-of-phase dangling webbed feet (left & right alternate lazily behind hover lift!)
    leg_l_r = (6.0 + 11.2 * math.sin(a_beat - 0.88) + 4.4 * slow) * amp
    foot_l_r = (8.2 * math.sin(a_beat - 1.72)) * amp
    leg_r_r = (3.5 + 10.4 * math.sin(a_beat - 1.32) - 4.0 * slow) * amp
    foot_r_r = (7.4 * math.sin(a_beat - 2.12)) * amp
    f.P.add('leg_l', r=leg_l_r)
    f.P.add('foot_l', r=foot_l_r)
    f.P.add('leg_r', r=leg_r_r)
    f.P.add('foot_r', r=foot_r_r)

    _apply_shadow(f, dx, dy, alpha=1.0)
    return dx, dy


# =============================================================================
# 1. `idle_loop` (1.60s, loop=True) — Alert Sneaky Hovering Seabird
# =============================================================================
def anim_idle_loop(t: float) -> Frame:
    f = Frame()
    _apply_hover_base(f, t, period=1.60, cycles=2, amp=1.0, dy_offset=0.0, proud=False)
    return f


# =============================================================================
# 2. `holding_idle_loop` (1.50s, loop=True) — Smug Aerial Thief Swagger!
# =============================================================================
def anim_holding_idle_loop(t: float) -> Frame:
    f = Frame()
    _apply_hover_base(f, t, period=1.50, cycles=2, amp=1.05, dy_offset=HOLD_DY_OFFSET, proud=True)
    return f


# =============================================================================
# 3. `swoop_dive` (0.46s, loop=False) — Cross-Carriage High-Speed Flight TO Player!
# =============================================================================
# 0.00-0.12s: Explosive takeoff downstroke pitching torso aggressively forward (+18..+20 deg),
#             fading `ground_shadow` alpha 1.0 -> 0.12 so it never floats awkwardly in mid-air!
# 0.12-0.46s: Sleek high-speed coastal gull dive (+20..+26 deg torso), 2 rapid surging forward
#             wingbeats with tucked wrists (-45.5 deg), legs & brass tag streaming straight back
#             (+38..+48 deg), neck craning eagerly forward, `jaw_lower` WIDE OPEN (+25 deg)!
# End @ 0.46s: Poised seamlessly to enter `snatch(0.00s)`!
_SD_DX = C(
    (0.00,   0.0, 'stop'),
    (0.05, +14.0),            # Crisp takeoff coil recoil!
    (0.12, -20.0, 'go'),      # Explosive takeoff forward surge!
    (0.24, -10.0),            # Surge beat #1 rhythm
    (0.32, -24.0),            # Surge beat #2 rush!
    (0.46, -10.0, 'stop'),    # Seamless handoff into `snatch(0.00s)`!
)
_SD_DY = C(
    (0.00, IDLE_DY0, 'stop'),
    (0.05, +18.0),            # Launch pop!
    (0.12,  -8.0),            # Dive pitch-down!
    (0.22, +10.0),            # Beat #1 lift surge
    (0.34,  -6.0),            # Beat #2 low dart
    (0.46,  -4.0, 'stop'),    # Matches `snatch(0.00s)`!
)
_SD_TORSO = C(
    (0.00,  0.0, 'stop'),
    (0.04, -5.0),             # Micro-coil
    (0.12, +19.0, 'hit'),     # Explosive takeoff forward pitch!
    (0.24, +24.5),            # Sleek high-speed dive angle!
    (0.35, +26.0),            # Peak dart pitch!
    (0.46, +18.0, 'stop'),    # Ready to snap upright into `snatch` air-brake!
)
_SD_SH_N = C(
    (0.00, _SH_N0, 'stop'),
    (0.04, +21.0),            # Takeoff lift!
    (0.11, -56.0, 'hit'),     # EXPLOSIVE TAKEOFF DOWNSTROKE!
    (0.18, +16.0),            # Rapid tucked-wrist upstroke #1!
    (0.26, -52.0),            # Surging dive beat #1!
    (0.34, +18.0),            # Rapid tucked-wrist upstroke #2!
    (0.41, -44.0),            # Surging dive beat #2!
    (0.46,  -8.0, 'stop'),    # Lifting cleanly into `snatch(0.00s)` brake flare!
)
_SD_WR_N = C(
    (0.00, _WR_N0, 'stop'),
    (0.04, -44.0),            # Tucked for rapid launch
    (0.11, +14.5, 'hit'),     # Full primary snap-open on takeoff!
    (0.18, -45.5),            # Streamlined tucked wrist #1!
    (0.26, +12.0),            # Surge drive #1
    (0.34, -45.5),            # Streamlined tucked wrist #2!
    (0.41,  +8.0),            # Surge drive #2
    (0.46, -20.0, 'stop'),    # Matches `snatch(0.00s)`!
)
_SD_SH_F = C(
    (0.00, _SH_F0, 'stop'),
    (0.04, -22.0),
    (0.11, +16.0, 'hit'),     # Powerful takeoff stroke (clean 3/4 depth, no Mohawk!)
    (0.18, -22.0),            # Swept sleek back on tuck #1!
    (0.26, +14.0),            # Surge beat #1
    (0.34, -24.0),            # Swept sleek back on tuck #2!
    (0.41, +12.0),            # Surge beat #2
    (0.46,  -8.0, 'stop'),    # Matches `snatch(0.00s)`!
)
_SD_WR_F = C(
    (0.00, _WR_F0, 'stop'),
    (0.04, -34.0),
    (0.11,  -8.0, 'hit'),
    (0.18, -36.5),
    (0.26,  -6.0),
    (0.34, -36.5),
    (0.41,  -8.0),
    (0.46, -12.0, 'stop'),
)


def anim_swoop_dive(t: float) -> Frame:
    f = Frame()
    dx = _SD_DX(t)
    dy = _SD_DY(t)
    torso_r = _SD_TORSO(t)

    f.P.add('body_root', x=dx, y=dy)
    # Subtle aerodynamic speed-stretch during high-speed dive!
    speed_s = 0.055 * smooth(seg(t, 0.08, 0.24)) * (1.0 - 0.35 * smooth(seg(t, 0.40, 0.46)))
    f.P.add('torso', r=torso_r, sx=speed_s, sy=-speed_s * 0.65)

    # Neck cranes eagerly forward toward player, head laser-locked ahead, beak opening WIDE (+25.5 deg)!
    neck_r = C((0.00, 0.0, 'stop'), (0.12, -13.0), (0.28, -17.5), (0.38, -16.5), (0.46, -12.0, 'stop'))(t)
    head_r = C((0.00, 0.0, 'stop'), (0.12,  -7.5), (0.28, -10.0), (0.38,  -9.5), (0.46,  -8.0, 'stop'))(t)
    jaw_r = C((0.00, JAW_REST, 'stop'), (0.12, +11.0), (0.24, +22.5), (0.34, +25.5), (0.46, +25.5, 'stop'))(t)
    f.P.add('neck', r=neck_r)
    f.P.add('head', r=head_r)
    f.P.add('jaw_lower', r=jaw_r)

    _apply_wings(f, _SD_SH_N(t), _SD_WR_N(t), _SD_SH_F(t), _SD_WR_F(t))

    # Tail streams sleek horizontal-up behind diving torso!
    tail_r = C((0.00, 0.0, 'stop'), (0.12, +15.0), (0.30, +18.0), (0.46, +12.0, 'stop'))(t)
    f.P.add('tail', r=tail_r, sy=-0.04 * smooth(seg(t, 0.10, 0.26)))
    f.P.add('tail_tip', r=-0.35 * tail_r)

    # Webbed legs & brass tag streaming straight back behind the tail (+38..+48 deg)!
    leg_l_r = C((0.00, 6.0, 'stop'), (0.12, +38.0), (0.24, +46.0), (0.36, +48.0), (0.46, +42.0, 'stop'))(t)
    leg_r_r = C((0.00, 3.5, 'stop'), (0.12, +34.0), (0.24, +42.0), (0.36, +44.0), (0.46, +38.0, 'stop'))(t)
    f.P.add('leg_l', r=leg_l_r)
    f.P.add('foot_l', r=leg_l_r * 0.42)
    f.P.add('leg_r', r=leg_r_r)
    f.P.add('foot_r', r=leg_r_r * 0.40)

    # 1 sleek trailing takeoff feather slipping backward in the slipstream!
    _animate_feathers(
        f, t, t_start=0.08, dur=0.36, count=1, spread=1.0,
        specs=[('feather_2', +90.0, +42.0, +310.0, +55.0, -18.0, +18.0, -145.0, 3.4)],
    )

    # Smoothly fade `ground_shadow` alpha 1.0 -> 0.12 on takeoff so it never floats awkwardly in mid-air!
    sh_a = lerp(1.0, AIR_SHADOW_A, smoother(seg(t, 0.00, 0.14)))
    _apply_shadow(f, dx, dy, alpha=sh_a)
    return f


# =============================================================================
# 4. `snatch` (0.42s, loop=False, EXACT CHOMP @ 0.16s) — Air-Brake & Card Chomp!
# =============================================================================
# 0.00-0.14s: Dramatic vertical air-brake flare (torso snaps upright -13 deg, tail fans wide
#             downward, both wings flare wide vertical) while beak lunges wide open (+26 deg)!
# 0.16s:      EXACT VIOLENT JAW CHOMP (-15.2 deg) + crisp `swoop_smear` + 2-frame hitstop
#             (0.16..0.193s) + 2 feathers popping loose! (C# clamps live NCard onto `beak_card`!)
# 0.19-0.42s: Triumphant upward yank tearing the card loose (head whips proudly back with jaw
#             LOCKED at -15.2 deg, `beak_card` trailing with snap inertia, wings loading for
#             the 180-deg bank-turn into `fly_back(0.00s)`)!
_SN_DX = C(
    (0.00, -10.0, 'stop'),
    (0.09, -34.0),
    (0.16, -64.0, 'hit3'),    # Lunges right onto the player's card at 0.16s!
    (0.193, -64.0, 'stop'),   # Razor-sharp 2-frame chomp hitstop!
    (0.30, -24.0),            # Triumphant yank-back!
    (0.42,  -6.0, 'stop'),    # Seamless handoff into `fly_back(0.00s)`!
)
_SN_DY = C(
    (0.00,  -4.0, 'stop'),
    (0.09,  -8.0),
    (0.16, -24.0, 'hit3'),    # Dips cleanly onto card level at chomp!
    (0.193, -24.0, 'stop'),   # 2-frame hitstop!
    (0.31, +24.0),            # Triumphant upward yank!
    (0.42, +30.0, 'stop'),    # Matches `fly_back(0.00s)`!
)
_SN_TORSO = C(
    (0.00, +18.0, 'stop'),    # Matches `swoop_dive(0.46s)`!
    (0.10, -13.0, 'hit'),     # DRAMATIC VERTICAL AIR-BRAKE FLARE!
    (0.16,  -8.0, 'hit3'),    # Snaps into forward chomp bite!
    (0.193, -8.0, 'stop'),    # 2-frame hitstop!
    (0.29, -15.0),            # Proud yank recoil!
    (0.42, +10.0, 'stop'),    # Leaning cleanly into `fly_back(0.00s)` climb!
)
_SN_NECK = C(
    (0.00, -12.0, 'stop'),
    (0.10,  +4.0),
    (0.16, +14.0, 'hit3'),    # Neck snaps forward onto card!
    (0.193, +14.0, 'stop'),
    (0.29, -14.0),            # Proud upward yank!
    (0.42,  -8.5, 'stop'),    # Matches `fly_back(0.00s)` level proud neck!
)
_SN_HEAD = C(
    (0.00,  -8.0, 'stop'),
    (0.10,  +6.0),
    (0.16, +12.0, 'hit3'),    # Hooked beak bites right onto card!
    (0.193, +12.0, 'stop'),
    (0.29, -14.0),            # Proud smug whip-back!
    (0.42,  -3.5, 'stop'),    # Matches `fly_back(0.00s)` level proud head!
)
_SN_JAW = C(
    (0.00, +25.5, 'stop'),    # Matches `swoop_dive(0.46s)` wide open!
    (0.11, +26.5, 'stop'),    # Max open gaping bite right before contact!
    (0.16, JAW_CLAMP, 'hit3'),# EXACT VIOLENT CHOMP @ 0.16s!
    (0.21, JAW_CLAMP, 'stop'),
    (0.42, JAW_CLAMP, 'stop'),# LOCKED CLAMPED straight into `fly_back`!
)
_SN_CARD = C(
    (0.00,  +6.0, 'stop'),
    (0.15, +14.0, 'stop'),
    (0.16, -12.0, 'hit3'),    # Crisp clamp snap on contact!
    (0.20,  -8.0),
    (0.30, +16.0),            # Dynamic trailing inertia during upward yank!
    (0.42, +15.0, 'stop'),    # Seamless handoff into `fly_back` slipstream!
)
_SN_SH_N = C(
    (0.00,  -8.0, 'stop'),
    (0.10, +28.0, 'hit'),     # Wide vertical air-brake wing spread!
    (0.16, +22.0, 'stop'),
    (0.193, +22.0, 'stop'),
    (0.29, -48.0),            # Powerful upward-yank pull beat!
    (0.42, +22.0, 'stop'),    # Loaded high at apex for `fly_back` Beat #1!
)
_SN_WR_N = C(
    (0.00, -20.0, 'stop'),
    (0.10, +14.5, 'hit'),     # Primaries fanned wide for max air braking!
    (0.16, +14.0, 'stop'),
    (0.193, +14.0, 'stop'),
    (0.29, +13.5),            # Pulling hard on yank!
    (0.42, -30.0, 'stop'),    # Coiled cleanly for `fly_back(0.00s)`!
)
_SN_SH_F = C(
    (0.00,  -8.0, 'stop'),
    (0.10, -25.0, 'hit'),     # Far wing flared tall vertical!
    (0.16, -20.0, 'stop'),
    (0.193, -20.0, 'stop'),
    (0.29, +16.0),            # Yank pull stroke (clean 3/4 depth!)
    (0.42, -22.0, 'stop'),    # Loaded cleanly for `fly_back(0.00s)`!
)
_SN_WR_F = C(
    (0.00, -12.0, 'stop'),
    (0.10, +22.0, 'hit'),     # Far primaries spread wide!
    (0.16, +20.0, 'stop'),
    (0.193, +20.0, 'stop'),
    (0.29,  -8.0),
    (0.42, -22.0, 'stop'),    # Matches `fly_back(0.00s)`!
)


def anim_snatch(t: float) -> Frame:
    f = Frame()
    dx = _SN_DX(t)
    dy = _SN_DY(t)
    bite_shk = shake(t, 0.16, 3.0, freq=18.0, decay=16.0)

    f.P.add('body_root', x=dx, y=dy)
    chomp_s = 0.060 * bell(t, 0.16, 0.055)
    f.P.add('torso', r=_SN_TORSO(t) + bite_shk * 0.45, sx=chomp_s, sy=-chomp_s * 0.65)
    f.P.add('neck', r=_SN_NECK(t))
    f.P.add('head', r=_SN_HEAD(t) + bite_shk)
    f.P.add('jaw_lower', r=_SN_JAW(t))
    f.P.add('beak_card', r=_SN_CARD(t))

    _apply_wings(f, _SN_SH_N(t), _SN_WR_N(t), _SN_SH_F(t), _SN_WR_F(t))

    # Tail fans wide downward as vertical air-brake on approach, then streamlines for climb!
    tail_r = C((0.00, +12.0, 'stop'), (0.10, -28.0, 'hit'), (0.193, -24.0), (0.31, -12.0), (0.42, +10.0, 'stop'))(t)
    tail_sy = 0.26 * window(t, 0.02, 0.10, 0.22, 0.38)
    f.P.add('tail', r=tail_r, sy=tail_sy)
    f.P.add('tail_tip', r=-0.38 * tail_r)

    # Legs swing sharply forward during hover-brake, then trail cleanly back for `fly_back`!
    leg_l_r = C((0.00, +42.0, 'stop'), (0.12, -20.0, 'hit'), (0.193, -16.0), (0.31, +18.0), (0.42, +36.0, 'stop'))(t)
    leg_r_r = C((0.00, +38.0, 'stop'), (0.12, -16.0, 'hit'), (0.193, -12.0), (0.31, +14.0), (0.42, +32.0, 'stop'))(t)
    f.P.add('leg_l', r=leg_l_r)
    f.P.add('foot_l', r=leg_l_r * 0.36)
    f.P.add('leg_r', r=leg_r_r)
    f.P.add('foot_r', r=leg_r_r * 0.34)

    # Crisp additive `swoop_smear` flash cleanly arcing across/in front of clamping beak @ 0.16s!
    sm_a = MAX_SMEAR_A * window(t, 0.115, 0.152, 0.192, 0.255)
    if sm_a > 0.005:
        u_sm = seg(t, 0.115, 0.255)
        f.P.add(
            'swoop_smear',
            r=lerp(-18.0, +28.0, u_sm),
            x=lerp(-18.0, -108.0, u_sm),
            y=lerp(-28.0, -96.0, u_sm),
            s=lerp(+0.06, +0.28, u_sm),
        )
        _set_slot_alpha(f, 'swoop_smear', sm_a, (1.0, 0.94, 0.78))

    # 2 feathers popping loose cleanly on chomp (arcing high above crown — 100% clear of beak & clamped card!)
    _animate_feathers(
        f, t, t_start=0.15, dur=0.265, count=2, spread=0.92,
        specs=[
            ('feather_1', -15.0, +155.0, -165.0, +135.0, +68.0, -18.0, +135.0, 3.6),
            ('feather_2', +80.0,  +65.0, +225.0, +120.0, -20.0, +24.0, -145.0, 3.2),
        ],
    )

    # Keep `ground_shadow` faded low while airborne right in front of the player!
    # (`FORCE_RGBA_SLOTS` on `ground_shadow` guarantees clean cross-fade back to 1.0 if played standalone!)
    _apply_shadow(f, dx, dy, alpha=AIR_SHADOW_A)
    return f


# =============================================================================
# 5. `fly_back` (0.64s, loop=False) — Triumphant Climbing Fly-Back + Perch Brake!
# =============================================================================
# C# mirrors `Visuals.Scale.X` negative while flying right back to perch, then flips left on arrival.
# 0.00-0.48s: 3 crisp, powerful triumphant climbing wingbeats (`0.00-0.16`, `0.16-0.32`, `0.32-0.48`),
#             `jaw_lower` LOCKED CLAMPED (-15.2 deg) across ENTIRE clip, head proud & level,
#             `beak_card` streaming smoothly backward in slipstream (+10..+18 deg flutter!),
#             legs & brass tag trailing backward, 2 smug wake feathers, `ground_shadow` alpha 0.12!
# 0.48-0.64s: Perch arrival air-brake flare (tall wings, fanned tail, dropping feet, shadow 0.12 -> 1.0)
#             landing cleanly into `holding_idle_loop(0.00s)` with ZERO pop!
_FB_DX = C(
    (0.00,  -6.0, 'stop'),
    (0.08, -20.0),            # Beat #1 thrust surge
    (0.16,  -8.0),
    (0.24, -22.0),            # Beat #2 thrust surge
    (0.32,  -8.0),
    (0.40, -18.0),            # Beat #3 thrust surge
    (0.54, +14.0),            # Perch air-brake arrest!
    (0.64,   0.0, 'stop'),    # Exact `holding_idle_loop(0.00s)`!
)
_FB_DY = C(
    (0.00, +30.0, 'stop'),    # Matches `snatch(0.42s)`!
    (0.09, +12.0),            # Beat #1 dip-catch
    (0.14, +34.0),            # Beat #1 lift crest!
    (0.25, +14.0),            # Beat #2 dip-catch
    (0.30, +38.0),            # Beat #2 triumphant climb crest!
    (0.41, +16.0),            # Beat #3 dip-catch
    (0.49, +36.0),            # Flare loft!
    (0.64, HOLD_DY0, 'stop'), # Exact `holding_idle_loop(0.00s)` height!
)
_FB_TORSO = C(
    (0.00, +10.0, 'stop'),    # Matches `snatch(0.42s)`!
    (0.08, +14.0),            # Assertive climbing angle (Beat #1)
    (0.16,  +9.0),
    (0.24, +14.5),            # Beat #2
    (0.32,  +9.5),
    (0.40, +13.0),            # Beat #3
    (0.54, -13.5, 'hit'),     # PERCH ARRIVAL AIR-BRAKE FLARE!
    (0.64, HOLD_TORSO0, 'stop'),  # Exact `holding_idle_loop(0.00s)` proud chest!
)
_FB_SH_N = C(
    (0.00, +22.0, 'stop'),    # Loaded high from `snatch(0.42s)`!
    (0.08, -56.0),            # Beat #1 POWER DOWNSTROKE!
    (0.16, +23.0),            # Beat #1 brisk upstroke crest!
    (0.24, -58.0),            # Beat #2 POWER DOWNSTROKE!
    (0.32, +24.0),            # Beat #2 brisk upstroke crest!
    (0.40, -54.0),            # Beat #3 POWER DOWNSTROKE!
    (0.53, +27.0, 'hit'),     # Tall perch arrival brake flare!
    (0.64, _SH_N0 * 1.05, 'stop'),  # Exact `holding_idle_loop(0.00s)`!
)
_FB_WR_N = C(
    (0.00, -30.0, 'stop'),
    (0.07, +14.5),            # Beat #1 snap-open!
    (0.13, -45.0),            # Beat #1 crisp carpal fold!
    (0.23, +14.5),            # Beat #2 snap-open!
    (0.29, -45.0),            # Beat #2 crisp carpal fold!
    (0.39, +14.5),            # Beat #3 snap-open!
    (0.46, -24.0),
    (0.53, +14.0, 'hit'),     # Wide brake spread!
    (0.64, clamp(_WR_N0 * 1.05, -46.0, 14.8), 'stop'),
)
_FB_SH_F = C(
    (0.00, -22.0, 'stop'),
    (0.08, +16.0),            # Beat #1 power down (clean 3/4 depth, no forehead crest!)
    (0.16, -24.0),            # Beat #1 high upstroke!
    (0.24, +17.0),            # Beat #2 power down!
    (0.32, -24.0),            # Beat #2 high upstroke!
    (0.40, +15.0),            # Beat #3 power down!
    (0.53, -25.0, 'hit'),     # Tall perch brake flare!
    (0.64, _SH_F0 * 1.05, 'stop'),
)
_FB_WR_F = C(
    (0.00, -22.0, 'stop'),
    (0.07, -10.0),
    (0.13, -36.5),
    (0.23, -10.0),
    (0.29, -36.5),
    (0.39,  -9.0),
    (0.46,  +6.0),
    (0.53, +21.5, 'hit'),
    (0.64, clamp(_WR_F0 * 1.05, -38.0, 23.0), 'stop'),
)


def anim_fly_back(t: float) -> Frame:
    f = Frame()
    dx = _FB_DX(t)
    dy = _FB_DY(t)
    torso_r = _FB_TORSO(t)

    f.P.add('body_root', x=dx, y=dy)
    climb_s = 0.032 * math.sin(TAU * t / 0.16) * (1.0 - smooth(seg(t, 0.44, 0.56)))
    f.P.add('torso', r=torso_r, sx=climb_s, sy=-climb_s * 0.7)

    # Head held proud & truly level (`torso + neck + head ~ 0 deg`) across all 3 climbing beats
    # so `beak_card` slipstream sweep (+14..+19 deg) reads unmistakably in world space!
    neck_r = C(
        (0.00,  -8.5, 'stop'), (0.16, -8.0), (0.32, -8.5), (0.46, -8.0),
        (0.55,  +2.0), (0.64, -4.6, 'stop'),
    )(t)
    head_r = C(
        (0.00,  -3.5, 'stop'), (0.16, -3.0), (0.32, -3.5), (0.46, -3.5),
        (0.55,  -1.0), (0.64, -3.5, 'stop'),
    )(t)
    f.P.add('neck', r=neck_r)
    f.P.add('head', r=head_r)

    # `jaw_lower` LOCKED CLAMPED (-15.2 deg) across the ENTIRE 0.64s clip!
    f.P.add('jaw_lower', r=JAW_CLAMP)

    # `beak_card` streams back smoothly in the flight slipstream (+13..+19 deg rhythmic wind flutter!),
    # then swings gently forward on perch air-brake before settling seamlessly into `holding_idle_loop`!
    card_r = C(
        (0.00, +15.0, 'stop'),
        (0.08, +18.5),
        (0.16, +14.0),
        (0.24, +19.0),
        (0.32, +13.5),
        (0.40, +18.0),
        (0.47, +15.5),
        (0.56,  -2.5),            # Gentle forward braking inertia!
        (0.64,  +1.2, 'stop'),    # Smoothly joins `holding_idle_loop`!
    )(t)
    f.P.add('beak_card', r=card_r)

    _apply_wings(f, _FB_SH_N(t), _FB_WR_N(t), _FB_SH_F(t), _FB_WR_F(t))

    # Tail streams sleek during climb, then fans wide downward (-24 deg) as perch air-brake!
    tail_r = C(
        (0.00, +10.0, 'stop'), (0.24, +14.0), (0.44, +10.0),
        (0.54, -24.0, 'hit'), (0.64, -1.0, 'stop'),
    )(t)
    tail_sy = 0.04 + 0.23 * window(t, 0.46, 0.53, 0.57, 0.64)
    f.P.add('tail', r=tail_r, sy=tail_sy)
    f.P.add('tail_tip', r=-0.38 * tail_r)

    # Webbed feet & brass tag stream back during climb, then drop gracefully below torso on arrival!
    leg_l_r = C(
        (0.00, +36.0, 'stop'), (0.16, +43.0), (0.32, +42.0), (0.46, +36.0),
        (0.55, -14.0, 'hit'), (0.64, -2.5, 'stop'),
    )(t)
    leg_r_r = C(
        (0.00, +32.0, 'stop'), (0.16, +39.0), (0.32, +38.0), (0.46, +32.0),
        (0.55, -10.0, 'hit'), (0.64, -6.5, 'stop'),
    )(t)
    f.P.add('leg_l', r=leg_l_r)
    f.P.add('foot_l', r=leg_l_r * 0.40)
    f.P.add('leg_r', r=leg_r_r)
    f.P.add('foot_r', r=leg_r_r * 0.38)

    # 2 smug feathers fluttering off backward in its slipstream wake (+x behind gull, clear of face & card)!
    _animate_feathers(
        f, t, t_start=0.06, dur=0.40, count=2, spread=1.0,
        specs=[
            ('feather_1', +95.0, +78.0, +340.0, +68.0, -34.0, +16.0, -165.0, 3.5),
            ('feather_2', +80.0, +15.0, +320.0, +42.0, -78.0, -22.0, +150.0, 3.1),
        ],
    )

    # Shadow stays low (0.12) while airborne across 0.00-0.48s, smoothly returning 0.12 -> 1.0 on perch flare!
    sh_a = lerp(AIR_SHADOW_A, 1.0, smoother(seg(t, 0.48, 0.64)))
    _apply_shadow(f, dx, dy, alpha=sh_a)
    return f


# =============================================================================
# 6. `attack` (1.05s, loop=False, event `hit @ 0.38s`) — Falcon Dive-Coil & Peck!
# =============================================================================
_ATK_DX = C(
    (0.00,    0.0, 'stop'),
    (0.22,  +52.0, 'stop'),   # Falcon dive-coil soaring back-up!
    (0.38, -162.0, 'hit3'),   # Whip-fast forward beak peck @ 0.38s!
    (0.43, -162.0, 'stop'),   # Crisp 3-frame hitstop (0.05s @ 60fps)!
    (0.64,  -84.0),
    (0.88,  -14.0),
    (1.05,    0.0, 'stop'),
)
_ATK_DY = C(
    (0.00, IDLE_DY0, 'stop'),
    (0.22,  +66.0, 'stop'),   # High altitude dive-coil!
    (0.38,  -50.0, 'hit3'),   # Steep falcon peck strike!
    (0.43,  -50.0, 'stop'),   # 3-frame hitstop!
    (0.65,  +28.0),           # Buoyant catch lift!
    (0.88,  +12.0),
    (1.05, IDLE_DY0, 'stop'),
)
_ATK_TORSO = C(
    (0.00,   0.0, 'stop'),
    (0.22, -15.0, 'stop'),
    (0.38, +22.0, 'hit3'),
    (0.43, +22.0, 'stop'),
    (0.63, -14.0),
    (0.88,  -3.0),
    (1.05,   0.0, 'stop'),
)
_ATK_SH_N = C(
    (0.00, _SH_N0, 'stop'),
    (0.22, +27.0, 'stop'),    # High falcon crest coil!
    (0.38, -50.0, 'hit'),     # Swept-back falcon dart!
    (0.43, -50.0, 'stop'),
    (0.53, +24.0),            # Recovery beat #1 up
    (0.66, -58.0),            # Recovery beat #1 power down
    (0.80, +18.0),            # Recovery beat #2 up
    (0.93, -32.0),
    (1.05, _SH_N0, 'stop'),
)
_ATK_WR_N = C(
    (0.00, _WR_N0, 'stop'),
    (0.22, -30.0, 'stop'),
    (0.38, -42.0, 'hit'),     # Swept streamlined primaries!
    (0.43, -42.0, 'stop'),
    (0.53, -44.0),            # Crisp carpal fold on upstroke!
    (0.65, +14.5),            # Snap open on recovery power stroke!
    (0.80, -42.0),
    (0.93, +10.0),
    (1.05, _WR_N0, 'stop'),
)
_ATK_SH_F = C(
    (0.00, _SH_F0, 'stop'),
    (0.22, -25.0, 'stop'),
    (0.38, -38.0, 'hit'),     # Swept sleek behind shoulders!
    (0.43, -38.0, 'stop'),
    (0.53, -22.0),
    (0.66, +16.0),            # Clean 3/4 recovery downstroke!
    (0.80, -18.0),
    (0.93, +12.0),
    (1.05, _SH_F0, 'stop'),
)
_ATK_WR_F = C(
    (0.00, _WR_F0, 'stop'),
    (0.22, -24.0, 'stop'),
    (0.38, -36.5, 'hit'),
    (0.43, -36.5, 'stop'),
    (0.53, -34.0),
    (0.65,  -8.0),
    (0.80, -30.0),
    (0.93,  -8.0),
    (1.05, _WR_F0, 'stop'),
)


def anim_attack(t: float) -> Frame:
    f = Frame()
    dx = _ATK_DX(t)
    dy = _ATK_DY(t)
    hit_shk = shake(t, 0.38, 3.4, freq=18.0, decay=13.5)

    f.P.add('body_root', x=dx, y=dy)
    dive_s = 0.068 * bell(t, 0.37, 0.09)
    f.P.add('torso', r=_ATK_TORSO(t) + hit_shk * 0.45, sx=dive_s, sy=-dive_s * 0.65)

    neck_r = C((0.0, 0.0, 'stop'), (0.22, -15.0, 'stop'), (0.38, +16.0, 'hit3'), (0.43, +16.0, 'stop'), (0.66, -10.0), (1.05, 0.0, 'stop'))(t)
    head_r = C((0.0, 0.0, 'stop'), (0.22, -11.0, 'stop'), (0.38, +14.0, 'hit3'), (0.43, +14.0, 'stop'), (0.66,  -8.0), (1.05, 0.0, 'stop'))(t)
    # Fierce clenched peck beak — stays tight enough to read clean whether empty OR holding a stolen card!
    jaw_r = C((0.0, -4.0, 'stop'), (0.22, -6.0), (0.38, JAW_CLAMP, 'hit3'), (0.48, JAW_CLAMP), (0.76, -8.0), (1.05, 0.0, 'stop'))(t)
    card_r = C((0.0, 0.0, 'stop'), (0.22, -8.0), (0.37, +18.0), (0.38, -10.0, 'hit3'), (0.58, +8.0), (1.05, 0.0, 'stop'))(t)
    f.P.add('neck', r=neck_r)
    f.P.add('head', r=head_r + hit_shk)
    f.P.add('jaw_lower', r=jaw_r)
    f.P.add('beak_card', r=card_r)

    _apply_wings(f, _ATK_SH_N(t), _ATK_WR_N(t), _ATK_SH_F(t), _ATK_WR_F(t))

    tail_r = C((0.0, 0.0, 'stop'), (0.22, -18.0), (0.38, +23.0, 'hit'), (0.63, -24.0), (1.05, 0.0, 'stop'))(t)
    f.P.add('tail', r=tail_r, sy=0.22 * window(t, 0.43, 0.54, 0.72, 0.96))
    f.P.add('tail_tip', r=-0.38 * tail_r)

    leg_r = C((0.0, 6.0, 'stop'), (0.22, -15.0), (0.38, +52.0, 'hit'), (0.63, -18.0), (0.86, +12.0), (1.05, 6.0, 'stop'))(t)
    f.P.add('leg_l', r=leg_r + 5.0)
    f.P.add('foot_l', r=leg_r * 0.36)
    f.P.add('leg_r', r=leg_r)
    f.P.add('foot_r', r=leg_r * 0.32)

    # Steep dive peck kinetic smear aligned cleanly OUT IN FRONT of the dipped hooked beak (0.33..0.49s)!
    sm_a = MAX_SMEAR_A * window(t, 0.33, 0.372, 0.425, 0.49)
    if sm_a > 0.005:
        u_sm = seg(t, 0.33, 0.49)
        f.P.add(
            'swoop_smear',
            r=lerp(-24.0, +24.0, u_sm),
            x=lerp(-28.0, -132.0, u_sm),
            y=lerp(-112.0, -200.0, u_sm),
            s=lerp(+0.12, +0.34, u_sm),
        )
        _set_slot_alpha(f, 'swoop_smear', sm_a, (1.0, 0.92, 0.74))

    _apply_shadow(f, dx, dy, alpha=1.0)
    return f


# =============================================================================
# 7. `cast` (1.25s, loop=False, event `hit @ 0.45s`) — Commanding Twin Wing-Clap Soot Gale!
# =============================================================================
# Twin forward wing-clap gusts at `0.38s` & `0.68s` launching billowing twin soot clouds
# (`soot_puff_1/2`, alpha <= 0.54) + 3 tumbling feathers, clean aerodynamic recoil & steady head!
_CS_DX = C(
    (0.00,   0.0, 'stop'),
    (0.26, +32.0, 'stop'),    # High hover gather!
    (0.38, -42.0, 'hit'),     # Wing-Clap Gust #1 forward thrust!
    (0.45, -24.0),            # Recoil catch on hit!
    (0.56, +22.0, 'stop'),    # Re-cock!
    (0.68, -50.0, 'hit'),     # Wing-Clap Gust #2 forward blast!
    (0.86, +24.0),            # Clean twin-gale recoil drift!
    (1.06,  +6.0),
    (1.25,   0.0, 'stop'),
)
_CS_DY = C(
    (0.00, IDLE_DY0, 'stop'),
    (0.26, +62.0, 'stop'),
    (0.38, +12.0, 'hit'),
    (0.56, +56.0, 'stop'),
    (0.68,  +2.0, 'hit'),
    (0.88, +32.0),
    (1.08, +10.0),
    (1.25, IDLE_DY0, 'stop'),
)
_CS_SH_N = C(
    (0.00, _SH_N0, 'stop'),
    (0.26, +28.0, 'stop'),    # Flare commanding & tall overhead!
    (0.38, -68.0, 'hit3'),    # WING-CLAP GUST #1 @ 0.38s!
    (0.56, +26.0, 'stop'),    # Crisp re-cock overhead!
    (0.68, -70.0, 'hit3'),    # WING-CLAP GUST #2 @ 0.68s!
    (0.86, +20.0),            # Recovery beat #1 up
    (1.04, -36.0),            # Recovery beat #1 down
    (1.25, _SH_N0, 'stop'),
)
_CS_WR_N = C(
    (0.00, _WR_N0, 'stop'),
    (0.18, -44.0),            # Crisp carpal fold lifting up!
    (0.28, +12.0),            # Spreads wide at top of clap!
    (0.38, +14.5, 'hit'),     # Maximum primary fan on Gust #1!
    (0.51, -45.0),            # Crisp fold on rapid re-cock!
    (0.60, +12.0),
    (0.68, +14.5, 'hit'),     # Maximum primary fan on Gust #2!
    (0.85, -42.0),
    (1.03, +11.0),
    (1.25, _WR_N0, 'stop'),
)
_CS_SH_F = C(
    (0.00, _SH_F0, 'stop'),
    (0.26, -26.0, 'stop'),
    (0.38, +18.0, 'hit3'),    # Gust #1 far clap (clean 3/4 depth!)
    (0.56, -24.0, 'stop'),
    (0.68, +20.0, 'hit3'),    # Gust #2 far clap!
    (0.86, -18.0),
    (1.04, +14.0),
    (1.25, _SH_F0, 'stop'),
)
_CS_WR_F = C(
    (0.00, _WR_F0, 'stop'),
    (0.18, -36.0),
    (0.28, +18.0),
    (0.38,  -8.0, 'hit'),
    (0.51, -36.5),
    (0.60, +16.0),
    (0.68, -10.0, 'hit'),
    (0.85, -32.0),
    (1.03,  -8.0),
    (1.25, _WR_F0, 'stop'),
)


def anim_cast(t: float) -> Frame:
    f = Frame()
    dx = _CS_DX(t)
    dy = _CS_DY(t)
    shk1 = shake(t, 0.38, 2.5, freq=15.0, decay=12.0)
    shk2 = shake(t, 0.68, 2.8, freq=15.0, decay=11.5)

    f.P.add('body_root', x=dx, y=dy)
    torso_r = C(
        (0.00,   0.0, 'stop'), (0.26, -14.0, 'stop'), (0.38, +14.0, 'hit'),
        (0.56, -12.0, 'stop'), (0.68, +16.0, 'hit'),  (0.90,  -8.0), (1.25, 0.0, 'stop'),
    )(t)
    puff_s = 0.045 * (bell(t, 0.26, 0.12) + bell(t, 0.56, 0.10))
    f.P.add('torso', r=torso_r + (shk1 + shk2) * 0.4, sx=-puff_s * 0.5, sy=puff_s)

    # Gyroscopically steady head control bracing into both gale blasts!
    f.P.add('neck', r=-0.52 * torso_r + 3.5 * bell(t, 0.38, 0.08) + 4.0 * bell(t, 0.68, 0.08))
    f.P.add('head', r=-0.42 * torso_r + (shk1 + shk2) * 0.45)
    # Determined clenched gale-glare (clean whether holding card or empty!)
    jaw_r = C((0.0, -2.0, 'stop'), (0.25, -4.0), (0.38, -13.5), (0.55, -5.0), (0.68, -14.5), (0.98, -4.0), (1.25, 0.0, 'stop'))(t)
    card_r = C((0.0, 0.0, 'stop'), (0.26, -6.0), (0.40, +16.0), (0.56, -5.0), (0.70, +18.0), (1.02, -3.0), (1.25, 0.0, 'stop'))(t)
    f.P.add('jaw_lower', r=jaw_r)
    f.P.add('beak_card', r=card_r)

    _apply_wings(f, _CS_SH_N(t), _CS_WR_N(t), _CS_SH_F(t), _CS_WR_F(t))

    # Wide fanned tail acts as aerodynamic thrust brace!
    tail_r = C((0.0, 0.0, 'stop'), (0.26, -18.0), (0.38, +15.0), (0.56, -16.0), (0.68, +18.0), (0.94, -10.0), (1.25, 0.0, 'stop'))(t)
    tail_sy = 0.25 * window(t, 0.14, 0.26, 0.74, 1.08)
    f.P.add('tail', r=tail_r, sy=tail_sy)
    f.P.add('tail_tip', r=-0.42 * tail_r)

    leg_r = C((0.0, 6.0, 'stop'), (0.26, -14.0), (0.38, +36.0), (0.56, -10.0), (0.68, +42.0), (0.96, -4.0), (1.25, 6.0, 'stop'))(t)
    f.P.add('leg_l', r=leg_r + 4.0)
    f.P.add('foot_l', r=leg_r * 0.36)
    f.P.add('leg_r', r=leg_r)
    f.P.add('foot_r', r=leg_r * 0.32)

    # Billowing twin chimney-ash & soot gale clouds blasting forward-left on BOTH claps (alpha <= 0.54)!
    # Use crisp explosive launch curve `1 - (1 - u)^2.6` so Gust #1 is already billowing big at `hit @ 0.45s`!
    p1_a = MAX_SOOT_A * window(t, 0.35, 0.41, 0.76, 1.04)
    if p1_a > 0.005:
        u1 = seg(t, 0.35, 1.04)
        u1_blast = 1.0 - (1.0 - u1) ** 2.6
        f.P.add(
            'soot_puff_1',
            r=lerp(-14.0, +38.0, u1),
            x=lerp(-78.0, -455.0, u1_blast),
            y=lerp(+18.0, -68.0, u1) + 24.0 * math.sin(math.pi * u1),
            s=lerp(-0.08, +0.68, u1_blast),
        )
        _set_slot_alpha(f, 'soot_puff_1', p1_a)

    p2_a = (MAX_SOOT_A - 0.02) * window(t, 0.63, 0.69, 0.99, 1.24)
    if p2_a > 0.005:
        u2 = seg(t, 0.63, 1.24)
        u2_blast = 1.0 - (1.0 - u2) ** 2.6
        f.P.add(
            'soot_puff_2',
            r=lerp(+16.0, -42.0, u2),
            x=lerp(-70.0, -470.0, u2_blast),
            y=lerp(-14.0, +64.0, u2) - 20.0 * math.sin(math.pi * u2),
            s=lerp(-0.06, +0.72, u2_blast),
        )
        _set_slot_alpha(f, 'soot_puff_2', p2_a)

    # Tumbling feathers whipped forward-outward on BOTH Soot Gale gusts (1 on Gust #1, 2 on Gust #2)!
    _animate_feathers(
        f, t, t_start=0.36, dur=0.58, count=1, spread=1.0,
        specs=[
            ('feather_1', -75.0, +132.0, -355.0, +115.0, +42.0, -20.0, +195.0, 3.8),
        ],
    )
    _animate_feathers(
        f, t, t_start=0.64, dur=0.58, count=2, spread=1.0,
        specs=[
            ('feather_2', -65.0,  -78.0, -345.0,  -30.0, -145.0, +25.0, -185.0, 3.4),
            ('feather_3', +40.0, +115.0, -230.0, +135.0,  -30.0, +12.0, +165.0, 3.6),
        ],
    )

    _apply_shadow(f, dx, dy, alpha=1.0)
    return f


# =============================================================================
# 8. `drop` (0.78s, loop=False) — Startled Recoil, Wide Spit (+28 deg) & 3 Feathers!
# =============================================================================
def anim_drop(t: float) -> Frame:
    f = Frame()
    dx = C((0.00, 0.0, 'stop'), (0.13, +72.0, 'hit3'), (0.32, +48.0), (0.56, +12.0), (0.78, 0.0, 'stop'))(t)
    dy = C((0.00, HOLD_DY0, 'stop'), (0.13, +56.0, 'hit'), (0.34, -14.0), (0.56, +16.0), (0.78, IDLE_DY0, 'stop'))(t)
    shk = shake(t, 0.04, 4.8, freq=18.5, decay=10.5)

    f.P.add('body_root', x=dx, y=dy)
    torso_r = C((0.00, HOLD_TORSO0, 'stop'), (0.13, -20.0, 'hit3'), (0.36, +7.5), (0.58, -3.5), (0.78, 0.0, 'stop'))(t)
    flinch_s = 0.055 * bell(t, 0.12, 0.09)
    f.P.add('torso', r=torso_r + shk * 0.4, sx=-flinch_s * 0.7, sy=flinch_s)

    # Head whips dramatically up-back (-22 deg) & beak flies WIDE OPEN (+28 deg) spitting the card loose!
    neck_r = C((0.00, -4.6, 'stop'), (0.13, -21.0, 'hit3'), (0.34, -8.0), (0.56, +4.0), (0.78, 0.0, 'stop'))(t)
    head_r = C((0.00, -5.2, 'stop'), (0.13, -23.0, 'hit3'), (0.34, -7.0), (0.56, +4.5), (0.78, 0.0, 'stop'))(t)
    jaw_r = C((0.00, JAW_CLAMP, 'stop'), (0.10, JAW_DROP, 'hit3'), (0.28, JAW_DROP - 1.5), (0.52, +9.0), (0.78, 0.0, 'stop'))(t)
    f.P.add('neck', r=neck_r)
    f.P.add('head', r=head_r + shk)
    f.P.add('jaw_lower', r=jaw_r)
    f.P.add('beak_card', r=C((0.0, 0.0, 'stop'), (0.10, -28.0, 'hit3'), (0.34, 0.0), (0.78, 0.0, 'stop'))(t))

    # Frantic startled wing flail -> steadying hover recovery!
    sh_n = C((0.00, _SH_N0, 'stop'), (0.12, +28.0, 'hit'), (0.26, -58.0), (0.42, +24.0), (0.58, -42.0), (0.78, _SH_N0, 'stop'))(t)
    wr_n = C((0.00, _WR_N0, 'stop'), (0.12, +13.5), (0.26, -44.0), (0.42, +12.5), (0.58, -38.0), (0.78, _WR_N0, 'stop'))(t)
    sh_f = C((0.00, _SH_F0, 'stop'), (0.12, -25.0, 'hit'), (0.26, +18.0), (0.42, -20.0), (0.58, +14.0), (0.78, _SH_F0, 'stop'))(t)
    wr_f = C((0.00, _WR_F0, 'stop'), (0.12, +20.0), (0.26, -24.0), (0.42, +18.0), (0.58, -22.0), (0.78, _WR_F0, 'stop'))(t)
    _apply_wings(f, sh_n, wr_n, sh_f, wr_f)

    f.P.add('tail', r=C((0.0, 0.0, 'stop'), (0.13, -28.0, 'hit'), (0.40, +12.0), (0.78, 0.0, 'stop'))(t), sy=0.24 * window(t, 0.04, 0.14, 0.42, 0.72))
    f.P.add('tail_tip', r=14.0 * bell(t, 0.18, 0.14))

    # Legs kick forward startled, then settle gracefully!
    leg_r = C((0.0, 6.0, 'stop'), (0.15, -28.0, 'hit'), (0.42, +20.0), (0.78, 6.0, 'stop'))(t)
    f.P.add('leg_l', r=leg_r - 9.0)
    f.P.add('foot_l', r=-15.0 * bell(t, 0.19, 0.15))
    f.P.add('leg_r', r=leg_r)
    f.P.add('foot_r', r=-11.0 * bell(t, 0.21, 0.15))

    # 3 spinning hand-painted gull feathers bursting cleanly outward!
    _animate_feathers(f, t, t_start=0.05, dur=0.68, count=3, spread=1.08)
    _apply_shadow(f, dx, dy, alpha=1.0)
    return f


# =============================================================================
# 9. `hurt` (0.50s, loop=False) — Crisp Feather-Shedding Hit Recoil!
# =============================================================================
def anim_hurt(t: float) -> Frame:
    f = Frame()
    dx = C((0.00, 0.0, 'stop'), (0.09, +68.0, 'hit3'), (0.24, +36.0), (0.50, 0.0, 'stop'))(t)
    dy = C((0.00, IDLE_DY0, 'stop'), (0.10, +28.0, 'hit'), (0.26, -14.0), (0.50, IDLE_DY0, 'stop'))(t)
    shk = shake(t, 0.035, 5.4, freq=20.0, decay=12.0)

    f.P.add('body_root', x=dx, y=dy)
    torso_r = C((0.00, 0.0, 'stop'), (0.09, -19.0, 'hit3'), (0.26, +7.5), (0.50, 0.0, 'stop'))(t)
    f.P.add('torso', r=torso_r + shk * 0.45, sx=-0.058 * bell(t, 0.10, 0.08), sy=0.058 * bell(t, 0.10, 0.08))
    f.P.add('neck', r=C((0.00, 0.0, 'stop'), (0.10, -16.0, 'hit'), (0.30, +4.0), (0.50, 0.0, 'stop'))(t))
    f.P.add('head', r=C((0.00, 0.0, 'stop'), (0.10, -19.0, 'hit'), (0.30, +6.0), (0.50, 0.0, 'stop'))(t) + shk)
    f.P.add('jaw_lower', r=C((0.00, 0.0, 'stop'), (0.09, +21.5, 'hit'), (0.28, +11.0), (0.50, 0.0, 'stop'))(t))

    sh_n = C((0.00, _SH_N0, 'stop'), (0.09, +25.0, 'hit'), (0.23, -48.0), (0.37, +16.0), (0.50, _SH_N0, 'stop'))(t)
    wr_n = C((0.00, _WR_N0, 'stop'), (0.09, -43.0), (0.23, +13.5), (0.37, -40.0), (0.50, _WR_N0, 'stop'))(t)
    sh_f = C((0.00, _SH_F0, 'stop'), (0.09, -23.0, 'hit'), (0.23, +17.0), (0.37, -14.0), (0.50, _SH_F0, 'stop'))(t)
    wr_f = C((0.00, _WR_F0, 'stop'), (0.09, -34.0), (0.23, -10.0), (0.37, -28.0), (0.50, _WR_F0, 'stop'))(t)
    _apply_wings(f, sh_n, wr_n, sh_f, wr_f)

    f.P.add('tail', r=C((0.0, 0.0, 'stop'), (0.10, -25.0, 'hit'), (0.32, +9.0), (0.50, 0.0, 'stop'))(t), sy=0.20 * bell(t, 0.14, 0.12))
    f.P.add('tail_tip', r=11.0 * bell(t, 0.15, 0.12))

    leg_r = C((0.0, 6.0, 'stop'), (0.11, -25.0, 'hit'), (0.30, +16.0), (0.50, 6.0, 'stop'))(t)
    f.P.add('leg_l', r=leg_r - 6.0)
    f.P.add('foot_l', r=-12.0 * bell(t, 0.14, 0.10))
    f.P.add('leg_r', r=leg_r)
    f.P.add('foot_r', r=-10.0 * bell(t, 0.15, 0.10))

    # 2 crisp loose gull feathers popping outward!
    _animate_feathers(f, t, t_start=0.045, dur=0.435, count=2, spread=0.90)
    _apply_shadow(f, dx, dy, alpha=1.0)
    return f


# =============================================================================
# 10. `power_up` (1.00s, loop=False) — Deep Dip -> Majestic Wing-Flare & Twin Squawk!
# =============================================================================
def anim_power_up(t: float) -> Frame:
    f = Frame()
    dx = C((0.00, 0.0, 'stop'), (0.20, +16.0), (0.44, -18.0), (0.72, -8.0), (1.00, 0.0, 'stop'))(t)
    dy = C((0.00, IDLE_DY0, 'stop'), (0.20, -32.0, 'stop'), (0.40, +66.0, 'go'), (0.64, +54.0), (1.00, IDLE_DY0, 'stop'))(t)

    f.P.add('body_root', x=dx, y=dy)
    torso_r = C((0.00, 0.0, 'stop'), (0.20, +12.0, 'stop'), (0.40, -16.5, 'go'), (0.66, -12.0), (1.00, 0.0, 'stop'))(t)
    puff_s = 0.072 * window(t, 0.24, 0.40, 0.66, 0.90)
    f.P.add('torso', r=torso_r, sx=puff_s * 0.7, sy=puff_s)

    # Throws head skyward delivering 2 crisp boastful railway squawks!
    squawk_pulse = 5.8 * bell(t, 0.38, 0.08) + 6.8 * bell(t, 0.58, 0.08)
    neck_r = C((0.00, 0.0, 'stop'), (0.20, +11.0), (0.40, -19.0), (0.66, -14.5), (1.00, 0.0, 'stop'))(t) - squawk_pulse * 0.5
    head_r = C((0.00, 0.0, 'stop'), (0.20,  +9.0), (0.40, -21.0), (0.66, -16.5), (1.00, 0.0, 'stop'))(t) - squawk_pulse
    jaw_r = C((0.00, 0.0, 'stop'), (0.20, -4.0), (0.36, +24.0, 'hit'), (0.46, +10.0), (0.58, +26.0, 'hit'), (0.74, +6.0), (1.00, 0.0, 'stop'))(t)
    f.P.add('neck', r=neck_r)
    f.P.add('head', r=head_r)
    f.P.add('jaw_lower', r=jaw_r)

    sh_n = C((0.00, _SH_N0, 'stop'), (0.20, -46.0, 'stop'), (0.40, +28.0, 'go'), (0.64, +20.0), (0.82, -38.0), (1.00, _SH_N0, 'stop'))(t)
    wr_n = C((0.00, _WR_N0, 'stop'), (0.20, -43.0), (0.40, +14.0, 'go'), (0.64, +11.0), (0.82, -40.0), (1.00, _WR_N0, 'stop'))(t)
    sh_f = C((0.00, _SH_F0, 'stop'), (0.20, +16.0, 'stop'), (0.40, -26.0, 'go'), (0.64, -18.0), (0.82, +14.0), (1.00, _SH_F0, 'stop'))(t)
    wr_f = C((0.00, _WR_F0, 'stop'), (0.20, -34.0), (0.40, +22.0, 'go'), (0.64, +17.0), (0.82, -26.0), (1.00, _WR_F0, 'stop'))(t)
    _apply_wings(f, sh_n, wr_n, sh_f, wr_f)

    f.P.add('tail', r=C((0.0, 0.0, 'stop'), (0.20, +15.0), (0.44, -22.0), (0.68, -14.0), (1.00, 0.0, 'stop'))(t), sy=0.24 * window(t, 0.24, 0.40, 0.66, 0.92))
    f.P.add('tail_tip', r=-9.0 * window(t, 0.26, 0.42, 0.66, 0.88))

    leg_r = C((0.0, 6.0, 'stop'), (0.20, +22.0), (0.44, -18.0), (0.72, +10.0), (1.00, 6.0, 'stop'))(t)
    f.P.add('leg_l', r=leg_r - 4.0)
    f.P.add('foot_l', r=leg_r * 0.28)
    f.P.add('leg_r', r=leg_r)
    f.P.add('foot_r', r=leg_r * 0.26)

    _apply_shadow(f, dx, dy, alpha=1.0)
    return f


# =============================================================================
# 11. `die` (1.15s, loop=False) — Theatrical Tumbling Plummet Flush Onto Floor!
# =============================================================================
def anim_die(t: float) -> Frame:
    f = Frame()
    # Mid-air startled pop UP-BACK (0..0.22s), frantic tumbling plunge, then solid flush landing
    # onto the carriage floor baseline (`die_final_min_y` cleanly near 0)!
    dx = C((0.00, 0.0, 'stop'), (0.20, +56.0, 'hit'), (0.44, +24.0), (0.76, +58.0), (0.94, +64.0, 'stop'), (1.15, +64.0, 'stop'))(t)
    dy = C(
        (0.00, IDLE_DY0, 'stop'),
        (0.20,  +64.0, 'hit'),    # Dramatic startled knock-up!
        (0.42,  -58.0),           # Spiral flutter wobble
        (0.60, -198.0),           # Tumble plummet!
        (0.84, -408.0, 'hit'),    # Solid thud onto carriage floor!
        (0.95, -390.0),           # Comical puff bounce!
        (1.04, -405.0, 'stop'),   # Grounded cleanly flush near y = 0!
        (1.15, -405.0, 'stop'),
    )(t)

    # Damp spring-tag physics cleanly once grounded so brass tag settles flush on the floor!
    f.extra['spring_mix'] = 1.0 - 0.88 * smooth(seg(t, 0.78, 1.02))

    torso_r = C(
        (0.00,  0.0, 'stop'),
        (0.20, -25.0, 'hit'),
        (0.46, +34.0),
        (0.68, -14.0),
        (0.84, +14.0, 'hit'),
        (0.96, +10.0),
        (1.06, +12.0, 'stop'),
        (1.15, +12.0, 'stop'),
    )(t)
    f.P.add('body_root', x=dx, y=dy)
    squish = 0.088 * bell(t, 0.85, 0.085)
    f.P.add('torso', r=torso_r, sx=squish, sy=-squish)

    neck_r = C((0.00, 0.0, 'stop'), (0.20, -21.0), (0.50, +16.0), (0.84, +22.0, 'hit'), (1.04, +18.0, 'stop'), (1.15, +18.0, 'stop'))(t)
    head_r = C((0.00, 0.0, 'stop'), (0.20, -23.0), (0.50, +24.0), (0.84, +26.0, 'hit'), (1.04, +22.0, 'stop'), (1.15, +22.0, 'stop'))(t)
    jaw_r = C((0.00, 0.0, 'stop'), (0.16, +25.0, 'hit'), (0.50, +18.0), (0.86, +12.0), (1.06, +10.0, 'stop'), (1.15, +10.0, 'stop'))(t)
    f.P.add('neck', r=neck_r)
    f.P.add('head', r=head_r)
    f.P.add('jaw_lower', r=jaw_r)

    sh_n = C((0.00, _SH_N0, 'stop'), (0.16, +27.0), (0.30, -58.0), (0.46, +23.0), (0.62, -48.0), (0.84, -46.0, 'hit'), (0.96, -38.0), (1.06, -44.0, 'stop'), (1.15, -44.0, 'stop'))(t)
    wr_n = C((0.00, _WR_N0, 'stop'), (0.16, +12.0), (0.30, -44.0), (0.46, +11.0), (0.62, -38.0), (0.84, -30.0), (1.06, -26.0, 'stop'), (1.15, -26.0, 'stop'))(t)
    sh_f = C((0.00, _SH_F0, 'stop'), (0.18, -25.0), (0.34, +26.0), (0.50, -22.0), (0.68, -42.0), (0.84, -70.0, 'hit'), (1.06, -68.0, 'stop'), (1.15, -68.0, 'stop'))(t)
    wr_f = C((0.00, _WR_F0, 'stop'), (0.18, +18.0), (0.34, -34.0), (0.50, +16.0), (0.68, -26.0), (0.84, -34.0), (1.06, -32.0, 'stop'), (1.15, -32.0, 'stop'))(t)
    _apply_wings(f, sh_n, wr_n, sh_f, wr_f)

    f.P.add('tail', r=C((0.0, 0.0, 'stop'), (0.20, -25.0), (0.54, +24.0), (0.84, +16.0), (1.06, +14.0, 'stop'), (1.15, +14.0, 'stop'))(t), sy=0.16 * bell(t, 0.26, 0.20))
    f.P.add('tail_tip', r=C((0.0, 0.0), (0.84, +10.0), (1.15, +8.0))(t))

    # Legs kick frantically in air, then BOTH tuck cleanly backward-horizontal flush on the floor!
    leg_l_r = C((0.00, 6.0, 'stop'), (0.18, -28.0), (0.38, +38.0), (0.58, -14.0), (0.84, +91.0, 'hit'), (1.04, +93.0, 'stop'), (1.15, +93.0, 'stop'))(t)
    leg_r_r = C((0.00, 4.0, 'stop'), (0.20, +24.0), (0.40, -22.0), (0.60, +42.0), (0.84, +81.0, 'hit'), (1.04, +83.0, 'stop'), (1.15, +83.0, 'stop'))(t)
    f.P.add('leg_l', r=leg_l_r)
    f.P.add('foot_l', r=C((0.0, 0.0), (0.84, +14.0), (1.15, +14.0))(t))
    f.P.add('leg_r', r=leg_r_r)
    f.P.add('foot_r', r=C((0.0, 0.0), (0.84, +14.0), (1.15, +14.0))(t))

    # Comedic soot-poof on knock-up AND soft floor-landing puff (strictly alpha <= 0.54)!
    p1_a = MAX_SOOT_A * window(t, 0.06, 0.16, 0.44, 0.78)
    if p1_a > 0.005:
        u1 = seg(t, 0.06, 0.78)
        f.P.add('soot_puff_1', r=lerp(0.0, +48.0, u1), x=lerp(-20.0, -198.0, u1), y=lerp(+30.0, +168.0, u1), s=lerp(-0.18, +0.52, u1))
        _set_slot_alpha(f, 'soot_puff_1', p1_a)

    p2_a = (MAX_SOOT_A - 0.04) * window(t, 0.76, 0.85, 0.96, 1.14)
    if p2_a > 0.005:
        u2 = seg(t, 0.76, 1.14)
        f.P.add('soot_puff_2', r=lerp(-10.0, -45.0, u2), x=lerp(+95.0, +198.0, u2), y=lerp(-80.0, +16.0, u2), s=lerp(-0.40, +0.36, u2))
        _set_slot_alpha(f, 'soot_puff_2', p2_a)

    # Burst all 3 gull feathers tumbling lazily outward during knock-up & descent!
    _animate_feathers(f, t, t_start=0.07, dur=0.94, count=3, spread=1.20)

    _apply_shadow(f, dx, dy, alpha=1.0, extra_sx=0.14 * smooth(seg(t, 0.55, 0.90)), extra_sy=0.10 * smooth(seg(t, 0.55, 0.90)))
    return f


# =============================================================================
# 12 & 13. `summon` & `revive` (0.85s, loop=False) — Sweeping Swoop-In Entrance!
# =============================================================================
def _anim_swoop_entry(t: float, with_feathers: bool = False) -> Frame:
    f = Frame()
    dx = C((0.00, +295.0, 'go'), (0.32, +92.0), (0.58, -18.0), (0.85, 0.0, 'stop'))(t)
    dy = C((0.00, +190.0, 'go'), (0.32, +32.0), (0.56, -14.0), (0.85, IDLE_DY0, 'stop'))(t)

    f.P.add('body_root', x=dx, y=dy)
    torso_r = C((0.00, +20.0, 'stop'), (0.32, +10.0), (0.52, -15.0), (0.72, -4.0), (0.85, 0.0, 'stop'))(t)
    f.P.add('torso', r=torso_r)
    f.P.add('neck', r=C((0.00, -12.0), (0.34, -6.0), (0.54, +6.0), (0.85, 0.0, 'stop'))(t))
    f.P.add('head', r=C((0.00,  -9.0), (0.34, -4.0), (0.54, +4.0), (0.85, 0.0, 'stop'))(t))
    f.P.add('jaw_lower', r=C((0.00, +8.0), (0.44, +15.0), (0.70, +2.0), (0.85, 0.0, 'stop'))(t))

    # Sleek tucked glide swoop-in -> dramatic vertical brake flare + 2 buoyant hover catch beats!
    sh_n = C((0.00, -38.0, 'stop'), (0.26, +26.0), (0.44, -56.0), (0.62, +20.0), (0.75, -28.0), (0.85, _SH_N0, 'stop'))(t)
    wr_n = C((0.00, -45.0, 'stop'), (0.26, -34.0), (0.43, +14.5), (0.62, -42.0), (0.75,  +9.0), (0.85, _WR_N0, 'stop'))(t)
    sh_f = C((0.00, +14.0, 'stop'), (0.26, -24.0), (0.44, +18.0), (0.62, -18.0), (0.75, +12.0), (0.85, _SH_F0, 'stop'))(t)
    wr_f = C((0.00, -35.0, 'stop'), (0.26, -12.0), (0.43,  -8.0), (0.62, -32.0), (0.75, -10.0), (0.85, _WR_F0, 'stop'))(t)
    _apply_wings(f, sh_n, wr_n, sh_f, wr_f)

    f.P.add('tail', r=C((0.00, +16.0), (0.34, -24.0), (0.62, -10.0), (0.85, 0.0, 'stop'))(t), sy=0.24 * window(t, 0.22, 0.38, 0.60, 0.82))
    f.P.add('tail_tip', r=C((0.0, -8.0), (0.42, +11.0), (0.85, 0.0))(t))

    leg_r = C((0.00, +46.0, 'stop'), (0.34, +26.0), (0.54, -20.0), (0.74, +10.0), (0.85, 6.0, 'stop'))(t)
    f.P.add('leg_l', r=leg_r + 4.0)
    f.P.add('foot_l', r=leg_r * 0.34)
    f.P.add('leg_r', r=leg_r)
    f.P.add('foot_r', r=leg_r * 0.30)

    if with_feathers:
        _animate_feathers(
            f, t, t_start=0.22, dur=0.58, count=2, spread=0.85,
            specs=[
                ('feather_1', +85.0, +95.0, +260.0, +95.0, -25.0, +18.0, -145.0, 3.3),
                ('feather_2', -50.0, +85.0, -205.0, +110.0, +10.0, -14.0, +135.0, 3.0),
            ],
        )

    ent_a = smooth(seg(t, 0.0, 0.16))
    f.tint = (1.0, 1.0, 1.0, ent_a)
    _apply_shadow(f, dx, dy, alpha=ent_a)
    return f


def anim_summon(t: float) -> Frame:
    return _anim_swoop_entry(t, with_feathers=False)


def anim_revive(t: float) -> Frame:
    return _anim_swoop_entry(t, with_feathers=True)


# =============================================================================
# Registry (EXACT 13-Clip Contract & Event Timestamps!)
# =============================================================================
CLIPS = [
    ('idle_loop',         1.60, True),
    ('holding_idle_loop', 1.50, True),
    ('swoop_dive',        0.46, False),
    ('snatch',            0.42, False),
    ('fly_back',          0.64, False),
    ('attack',            1.05, False),
    ('cast',              1.25, False),
    ('drop',              0.78, False),
    ('hurt',              0.50, False),
    ('power_up',          1.00, False),
    ('die',               1.15, False),
    ('summon',            0.85, False),
    ('revive',            0.85, False),
]

ANIMS = {name: (dur, loop) for name, dur, loop in CLIPS}

FUNCS = {
    'idle_loop':         anim_idle_loop,
    'holding_idle_loop': anim_holding_idle_loop,
    'swoop_dive':        anim_swoop_dive,
    'snatch':            anim_snatch,
    'fly_back':          anim_fly_back,
    'attack':            anim_attack,
    'cast':              anim_cast,
    'drop':              anim_drop,
    'hurt':              anim_hurt,
    'power_up':          anim_power_up,
    'die':               anim_die,
    'summon':            anim_summon,
    'revive':            anim_revive,
}

EVENTS = {
    'snatch': [('hit', 0.16)],
    'attack': [('hit', 0.38)],
    'cast':   [('hit', 0.45)],
}
