"""V5 Biomechanical 2.5D Choreography for ThingsVakuuRemnant (「我（瓦库之余孽）」).

Completely eliminates rigid 2D rotation & flat translation through:
1. True S-curve forearm -> wrist -> palm -> fingertip phase-lagged whip & follow-through
   with 2.5D palm pronation/supination (shearX/shearY + foreshortening scaleX).
2. Flexible 3-bone cardstock bending (card_*_hi / card_*_lo) — cards physically bow under
   thumb tension before flicking, flex aerodynamically in flight, and flutter like real cardstock!
3. Genuine 3D perspective two-sided card flips (scaleX cosine foreshortening + shearY perspective
   tilt + stepped Spine 4.2 attachment swap between card front and hand-painted Vakuu card-back!).
4. True 3-phalanx cascading finger articulation (thumb, index, mid, pinky) with distinct grips:
   pinch-bow, knife-hand whip, wide ritual splay, clenched guard fist, spider knuckle-drum, limp drop.
5. Shearing stacked-deck physics (lateral card-stack shearX), asymmetric deck fan riffles,
   lagged hanging cord-tail whip physics, traveling-wave serpentine smoke, and biological eye saccades.
"""
from __future__ import annotations

import math
from rigutil import Frame, TAU, clamp, lerp, key, bump, hold, kick, ease, smootherstep, ease_out, ease_in, seg

ANIMS = {
    'idle_loop': (5.20, True),
    'attack':    (1.35, False),
    'cast':      (1.45, False),
    'power_up':  (1.35, False),
    'fumble':    (1.30, False),
    'plan_card': (0.64, False),
    'hurt':      (0.60, False),
    'summon':    (1.15, False),
    'revive':    (1.05, False),
    'die':       (1.45, False),
}

EVENTS = {
    'attack':   [('contact', 0.56)],
    'cast':     [('contact', 0.60)],
    'power_up': [('contact', 0.56)],
    'fumble':   [('contact', 0.56)],
}

# Living palm eye almond plane (~+28.1 deg in Spine Y-up)
_EYE_COS = 0.8821
_EYE_SIN = 0.4710

# Exact V5 Spine world centers of the 3 hero STS2 cards (relative to ORIGIN=(690, 1150))
_RED_REST    = (-162.0, 818.0)
_BLUE_REST   = (-264.0, 788.0)
_PURPLE_REST = (-338.0, 702.0)
_DECK_MOUTH  = (42.0,   230.0)


def set_slot_rgba(f: Frame, slot: str, r: float = 1.0, g: float = 1.0, b: float = 1.0, a: float = 1.0) -> None:
    d = f.extra.setdefault('slot_rgba', {})
    d[slot] = (r, g, b, clamp(a))


def set_slot_att(f: Frame, slot: str, att_name: str) -> None:
    d = f.extra.setdefault('slot_att', {})
    d[slot] = att_name


def set_free_card(
    f: Frame, bone: str, blend: float, wx: float, wy: float,
    wr: float = 0.0, wsx: float = 1.0, wsy: float = 1.0,
    wshx: float = 0.0, wshy: float = 0.0,
    abs_angle: bool = False, multi_spin: bool = False,
) -> None:
    if blend <= 1e-6:
        return
    fc = f.extra.setdefault('free_cards', {})
    fc[bone] = {
        'blend': clamp(blend),
        'wx': wx,
        'wy': wy,
        'wr': wr,
        'wsx': max(0.07, wsx),
        'wsy': max(0.12, wsy),
        'wshx': wshx,
        'wshy': wshy,
        'abs_angle': abs_angle,
        'multi_spin': multi_spin,
    }


def apply_card_bend(f: Frame, cname: str, bow: float = 0.0, s_bend: float = 0.0, flutter: float = 0.0) -> None:
    """Physically bend a 3-bone flexible cardstock spine (card_*_hi & card_*_lo).
      - bow     > 0: C-curve bowing back (thumb/air tension flexing top & bottom opposite)
      - s_bend  > 0: S-curve whip drag (top trails behind bottom)
      - flutter > 0: asymmetric paper ripple
    """
    hi_r = clamp(0.68 * bow + 0.65 * s_bend + 0.50 * flutter, -13.5, 13.5)
    lo_r = clamp(-0.62 * bow + 0.55 * s_bend - 0.45 * flutter, -12.5, 12.5)
    hi_shx = clamp(0.36 * bow + 0.28 * s_bend, -7.5, 7.5)
    lo_shx = clamp(-0.32 * bow + 0.24 * s_bend, -7.5, 7.5)
    if abs(hi_r) > 1e-3 or abs(hi_shx) > 1e-3:
        f.P.add(f'{cname}_hi', r=hi_r, shx=hi_shx)
    if abs(lo_r) > 1e-3 or abs(lo_shx) > 1e-3:
        f.P.add(f'{cname}_lo', r=lo_r, shx=lo_shx)


def flip_3d_metrics(flip_half_turns: float, tilt_sign: float = 1.0):
    """True 2.5D card-flip projection from continuous half-turn count:
      0.0 -> front face full width (sx=1.0, is_back=False)
      0.5 -> edge-on (sx=0.09, peak perspective shearY)
      1.0 -> full Vakuu card-back facing viewer (sx=1.0, is_back=True)
      2.0 -> full 360-deg back to front face!
    Always keeps sx >= 0.09 (strictly positive -> ZERO triangle inversions!).
    """
    ang = flip_half_turns * math.pi
    c = math.cos(ang)
    s = math.sin(ang)
    wsx = max(0.09, abs(c))
    # Subtle vertical perspective stretch & shearY peak as card turns edge-on
    edge_factor = abs(s)
    wsy = 1.0 + 0.04 * edge_factor
    wshy = clamp(tilt_sign * 15.0 * s * (0.55 + 0.45 * edge_factor), -16.0, 16.0)
    is_back = c < 0.0
    # Elastic cardstock air-drag bow while slicing edge-on
    air_bow = 9.5 * s
    return wsx, wsy, wshy, is_back, air_bow


def apply_card_flip_in_hand(f: Frame, cname: str, flip_half_turns: float, tilt_sign: float = 1.0) -> bool:
    """Apply in-hand 3D card flip directly on the setup-aligned card bone."""
    wsx, wsy, wshy, is_back, air_bow = flip_3d_metrics(flip_half_turns, tilt_sign)
    f.P.add(cname, sx=wsx - 1.0, sy=wsy - 1.0, shy=wshy)
    apply_card_bend(f, cname, bow=air_bow * 0.75)
    set_slot_att(f, cname, f'{cname}_back' if is_back else cname)
    return is_back


def apply_finger_chain(
    f: Frame, prefix: str, base_r: float, mid_r: float = None, tip_r: float = None,
    shx: float = 0.0, sy: float = 0.0,
) -> None:
    """Drive a 3-phalanx finger chain with natural distal amplification."""
    if mid_r is None:
        mid_r = base_r * 1.15
    if tip_r is None:
        tip_r = base_r * 1.20
    f.P.add(f'{prefix}_0', r=base_r, shx=shx * 0.5, sy=sy * 0.4)
    f.P.add(f'{prefix}_1', r=mid_r, shx=shx * 0.6, sy=sy * 0.35)
    f.P.add(f'{prefix}_tip', r=tip_r, shx=shx * 0.4, sy=sy * 0.25)


def apply_eye(f: Frame, look_u: float = 0.0, look_v: float = 0.0,
              pupil_sx: float = 1.0, pupil_sy: float = 1.0,
              close: float = 0.0, wide: float = 0.0, glow: float = 0.0) -> None:
    px = _EYE_COS * look_u - _EYE_SIN * look_v
    py = _EYE_SIN * look_u + _EYE_COS * look_v
    f.P.add('eye_pupil', x=px, y=py, sx=pupil_sx - 1.0, sy=pupil_sy - 1.0)
    # Upper eyelid naturally tracks vertical gaze slightly!
    lid_track = clamp(-0.012 * look_v, -0.14, 0.14)
    c_eff = clamp(close + lid_track * (1.0 - close), -0.24 * wide, 1.06)
    up_d = 21.8 * c_eff
    lo_d = 17.2 * clamp(close - 0.5 * lid_track * (1.0 - close), -0.18 * wide, 1.06)
    f.P.add('eye_lid_upper', x=+_EYE_SIN * up_d, y=-_EYE_COS * up_d)
    f.P.add('eye_lid_lower', x=-_EYE_SIN * lo_d, y=+_EYE_COS * lo_d)
    if glow > 1e-4:
        f.glow['eye_glow'] = clamp(max(f.glow.get('eye_glow', 0.0), glow))


def apply_cord_tails(f: Frame, t: float, period: float = 5.2, swing: float = 0.0,
                     whip: float = 0.0, droop: float = 0.0, live_amp: float = 1.0) -> None:
    """Secondary physics for the bound deck's hanging plum cord tails (lagged behind deck motion!)."""
    w = TAU * t / max(period, 1e-6)
    t0 = live_amp * 3.8 * math.sin(w - 0.95) + swing * 0.45 + whip * 0.55 - droop * 6.5
    t1 = live_amp * 5.8 * math.sin(w - 1.65) + swing * 0.65 + whip * 0.85 - droop * 8.5
    f.P.add('deck_cord_tail_0', r=clamp(t0, -12.0, 13.0), shx=clamp(0.14 * whip, -4.5, 4.5))
    f.P.add('deck_cord_tail_1', r=clamp(t1, -15.0, 16.0), shx=clamp(0.18 * whip, -5.5, 5.5))


def smoke_wave(f: Frame, t: float, period: float = 5.2, amp_l: float = 1.0, amp_r: float = 1.0,
               flare: float = 0.0, droop: float = 0.0, wind_left: float = 0.0,
               coil: float = 0.0, scale: float = 1.0) -> None:
    """Rich progressive serpentine traveling wave along both 5-bone dark-violet smoke tendrils."""
    w = TAU * t / max(period, 1e-6)
    for i in range(5):
        gain = 1.0 + 0.42 * i
        # Traveling wave propagates base -> tip (phase lag = -0.88 * i)
        wave_l = (
            amp_l * (4.6 * gain) * math.sin(w - i * 0.88)
            + amp_l * (1.8 * gain) * math.sin(2.0 * w - i * 1.15 + 0.5)
        )
        wave_r = (
            amp_r * (4.8 * gain) * math.sin(w + 1.9 - i * 0.92)
            + amp_r * (1.9 * gain) * math.sin(2.0 * w + 1.1 - i * 1.22)
        )
        # Wind-left sweeps BOTH tendrils leftward in the slipstream of an attack!
        # Coil wraps tendrils inward around the rising wrist during telekinetic casts!
        ang_l = wave_l + flare * (4.0 + 2.2 * i) - droop * (5.2 + 2.4 * i) + wind_left * (4.5 + 2.6 * i) - coil * (4.0 + 2.5 * i)
        ang_r = wave_r - flare * (4.2 + 2.3 * i) + droop * (5.4 + 2.5 * i) + wind_left * (5.2 + 2.8 * i) + coil * (4.2 + 2.6 * i)
        sh_l = 0.25 * wave_l + 3.0 * wind_left
        sh_r = 0.25 * wave_r + 3.0 * wind_left
        f.P.add(f'smoke_l_{i}', r=clamp(ang_l, -30.0, 30.0), shx=clamp(sh_l, -11.0, 11.0))
        f.P.add(f'smoke_r_{i}', r=clamp(ang_r, -30.0, 30.0), shx=clamp(sh_r, -11.0, 11.0))
    if abs(scale - 1.0) > 1e-4:
        f.P.add('smoke_l_0', sx=scale - 1.0, sy=scale - 1.0)
        f.P.add('smoke_r_0', sx=scale - 1.0, sy=scale - 1.0)


def living(f: Frame, t: float, strength: float = 1.0, include_eye: bool = True,
           include_smoke: bool = True, include_flourish: bool = True, include_cord: bool = True) -> None:
    """5.20s Living, Aristocratic, Tactile Card-Player Idle (exact periodic closure f(0) == f(5.20)):
      - Continuous S-curve counter-phased forearm/wrist/palm figure-8 poise (ZERO stiff banana tilt!)
      - 0.45-2.05s: Sleight-of-hand 3D FLIP PEEK — thumb & index physically bow card_blue, lift it
                    out, spin a crisp 3D front->back->front flip right between the fingertips while
                    the palm eye snaps in a sharp saccade to inspect it, then snap it cleanly back!
      - 2.25-3.60s: Calculating lean-in (deck shearX + wrist pronation) with creepy cascading
                    4-finger spider-drum (pinky -> mid -> index -> thumb) & narrowing slit stare!
      - 3.70-5.20s: Asymmetric deck fan riffle, hanging cord-tail sway, serpentine smoke undulation,
                    and one weighted asymmetric blink returning cleanly to t=0!
    """
    T = 5.20
    w = TAU * t / T
    breath = math.sin(w)
    # Counter-phased S-curve arm breathing (forearm & palm oppose each other smoothly!)
    arm_0 = math.sin(w) * strength
    arm_1 = math.sin(w - 0.65) * strength
    arm_2 = math.sin(w - 1.35) * strength
    palm_counter = math.sin(w - 2.15) * strength

    # Idle signature beats
    peek_lift = hold(t, 0.42, 0.72, 1.56, 1.98) * strength if include_flourish else 0.0
    peek_bow  = bump(t, 0.30, 0.50, 0.74) * strength if include_flourish else 0.0
    peek_catch_snap = kick(t, 1.84, freq=3.4, damp=6.5) * hold(t, 1.84, 1.86, 2.10, 2.30) * strength if include_flourish else 0.0
    lean_in   = hold(t, 2.22, 2.66, 3.24, 3.70) * strength if include_flourish else 0.0

    # Cascading spider knuckle-drum during lean_in (pinky -> mid -> index -> thumb)
    drum_p = bump(t, 2.38, 2.54, 2.76) * strength if include_flourish else 0.0
    drum_m = bump(t, 2.52, 2.68, 2.90) * strength if include_flourish else 0.0
    drum_i = bump(t, 2.66, 2.82, 3.04) * strength if include_flourish else 0.0
    drum_t = bump(t, 2.80, 2.96, 3.18) * strength if include_flourish else 0.0

    # Asymmetric deck fan riffle (left -> front -> right)
    riff_l = bump(t, 3.72, 4.02, 4.44) * strength if include_flourish else 0.0
    riff_f = bump(t, 3.84, 4.14, 4.56) * strength if include_flourish else 0.0
    riff_r = bump(t, 3.96, 4.26, 4.68) * strength if include_flourish else 0.0

    # Grounded deck with subtle lateral stack shearX (real stacked-card shift, NOT stiff rocking!)
    deck_sh = 1.6 * math.sin(w - 0.3) * strength - 3.6 * lean_in + 1.4 * peek_lift
    f.P.add('deck_base', sx=-0.012 * breath * strength + 0.014 * lean_in,
            sy=0.016 * breath * strength - 0.016 * lean_in, shx=deck_sh * 0.55)
    f.P.add('deck_mid', shx=deck_sh * 0.85, r=0.45 * math.sin(w) * strength)
    f.P.add('deck_top', y=2.6 * breath * strength - 2.0 * lean_in, shx=deck_sh * 0.5)
    f.P.add('deck_front_card', y=11.0 * riff_f, r=1.2 * math.sin(w - 0.6) * strength + 4.2 * riff_f,
            shx=3.5 * riff_f)
    f.P.add('deck_fan_l_0', r=2.6 * math.sin(w - 0.2) * strength + 8.5 * riff_l - 3.0 * lean_in)
    f.P.add('deck_fan_l_1', r=2.8 * math.sin(w - 0.85) * strength + 7.0 * riff_l)
    f.P.add('deck_fan_r_0', r=-2.6 * math.sin(w + 0.4) * strength - 8.5 * riff_r + 3.0 * lean_in)
    f.P.add('deck_fan_r_1', r=-2.8 * math.sin(w - 0.25) * strength - 7.0 * riff_r)

    if include_cord:
        apply_cord_tails(f, t, period=T, swing=-5.5 * lean_in + 4.5 * riff_r, live_amp=strength)

    # S-curve forearm -> wrist -> palm with subtle 2.5D pronation shear!
    f.P.add('wrist_base',
            x=6.5 * arm_0 - 11.0 * lean_in + 5.0 * peek_lift,
            y=7.5 * math.sin(w - 0.25) * strength - 9.0 * lean_in + 4.0 * peek_lift,
            r=2.8 * arm_0 + 4.2 * lean_in - 2.5 * peek_lift,
            shx=-2.2 * lean_in)
    f.P.add('wrist_mid',
            r=3.6 * arm_1 - 3.5 * lean_in + 3.2 * peek_lift,
            shx=1.8 * arm_1)
    f.P.add('wrist_upper',
            r=4.2 * arm_2 - 5.5 * lean_in - 3.8 * peek_lift)
    # Palm counter-balances wrist + subtle 2.5D turn via sx/shy!
    f.P.add('hand_palm',
            r=5.2 * palm_counter + 8.5 * lean_in + 4.8 * peek_lift - 2.2 * peek_catch_snap,
            sx=-0.035 * lean_in - 0.025 * peek_lift,
            shx=-2.8 * lean_in + 2.2 * peek_lift,
            shy=2.6 * palm_counter - 3.8 * lean_in)

    # 3-phalanx expressive finger articulation (spider drum + card pinch/flip!)
    apply_finger_chain(
        f, 'thumb',
        base_r=2.4 * arm_2 - 8.5 * peek_bow + 7.5 * peek_lift - 5.5 * lean_in - 12.0 * drum_t,
        mid_r=3.0 * palm_counter - 10.5 * peek_bow + 6.5 * peek_lift - 15.0 * drum_t,
        tip_r=2.5 * palm_counter + 8.5 * peek_bow - 11.0 * drum_t,
    )
    apply_finger_chain(
        f, 'index',
        base_r=2.6 * arm_1 + 8.5 * peek_bow + 10.5 * peek_lift - 11.5 * drum_i,
        mid_r=3.2 * arm_2 + 10.5 * peek_bow + 12.0 * peek_lift - 15.0 * drum_i,
        tip_r=3.5 * palm_counter + 7.0 * peek_bow + 9.5 * peek_lift - 16.0 * drum_i,
    )
    apply_finger_chain(
        f, 'mid',
        base_r=2.4 * arm_2 - 4.5 * peek_lift + 6.0 * lean_in - 11.0 * drum_m,
        mid_r=3.0 * palm_counter - 5.5 * peek_lift - 14.5 * drum_m,
        tip_r=3.2 * palm_counter - 5.0 * peek_lift - 15.5 * drum_m,
    )
    apply_finger_chain(
        f, 'pinky',
        base_r=-2.8 * arm_2 - 6.0 * peek_lift + 6.0 * lean_in + 12.0 * drum_p,
        mid_r=-3.5 * palm_counter - 7.0 * peek_lift + 15.0 * drum_p,
        tip_r=-3.0 * palm_counter - 5.0 * peek_lift + 15.0 * drum_p,
    )

    # Subtle reactive counterweight on held cards + Sleight-of-Hand 3D Flip Peek on card_blue!
    f.P.add('cards_anchor', r=-2.8 * palm_counter - 4.5 * lean_in)
    f.P.add('card_red',
            x=7.0 * peek_lift + 11.0 * lean_in,
            y=6.0 * peek_lift + 10.0 * lean_in + 7.0 * drum_p,
            r=-2.8 * arm_2 - 7.0 * peek_lift - 6.5 * lean_in - 6.5 * drum_p,
            shy=-5.0 * lean_in)
    apply_card_bend(f, 'card_red', bow=6.5 * drum_p - 3.5 * peek_lift + 2.2 * arm_2)

    f.P.add('card_purple',
            x=-8.0 * peek_lift - 14.0 * lean_in,
            y=5.0 * peek_lift - 8.0 * lean_in + 7.0 * drum_t,
            r=2.8 * arm_2 + 8.0 * peek_lift + 7.5 * lean_in + 7.0 * drum_t,
            shy=+5.5 * lean_in)
    apply_card_bend(f, 'card_purple', bow=-6.5 * drum_t + 3.5 * peek_lift - 2.2 * arm_2)

    # Hero Idle Beat: Sleight-of-Hand 3D Flip on card_blue (front -> card-back -> front!)
    if include_flourish and peek_lift > 1e-4:
        # Smooth full 360-deg (2.0 half-turns) flip between t=0.68..1.66!
        flip_u = smootherstep(seg(t, 0.68, 1.66))
        flip_ht = 2.0 * flip_u
        f.P.add('card_blue',
                x=-12.0 * peek_lift,
                y=42.0 * peek_lift - 6.0 * peek_catch_snap,
                r=5.5 * peek_lift + 3.0 * peek_catch_snap)
        is_back = apply_card_flip_in_hand(f, 'card_blue', flip_ht, tilt_sign=1.0)
        apply_card_bend(f, 'card_blue', bow=11.0 * peek_bow + 6.5 * peek_catch_snap)
        f.glow['card_blue_glow'] = clamp(0.28 * peek_lift * (0.35 if is_back else 1.0))
    else:
        f.P.add('card_blue', y=-4.0 * peek_bow + 5.0 * drum_i, r=1.5 * arm_2 + 3.5 * drum_i)
        apply_card_bend(f, 'card_blue', bow=11.0 * peek_bow + 4.0 * drum_i)
        set_slot_att(f, 'card_blue', 'card_blue')
        f.glow['card_blue_glow'] = clamp(0.14 * drum_i)

    f.glow['card_red_glow'] = clamp(0.14 * drum_p + 0.10 * riff_r)
    f.glow['card_purple_glow'] = clamp(0.14 * drum_t + 0.10 * riff_l)
    set_slot_att(f, 'card_red', 'card_red')
    set_slot_att(f, 'card_purple', 'card_purple')

    if include_eye:
        # Crisp biological saccades (rapid 0.10s darts followed by steady fixation!)
        look_u = key(t,
                     (0.00, 0.0), (0.44, 0.0), (0.56, +6.5), (1.72, +6.0),
                     (1.92, -2.0), (2.26, -2.0), (2.38, -14.5), (3.44, -14.0),
                     (3.62, +3.5), (4.20, +2.0), (4.55, 0.0), (5.20, 0.0))
        look_v = key(t,
                     (0.00, 0.0), (0.44, 0.0), (0.56, +8.5), (1.72, +7.5),
                     (2.26, +2.0), (2.38, -2.5), (3.44, -2.0),
                     (3.66, -4.5), (4.25, -1.0), (4.65, 0.0), (5.20, 0.0))
        blink = key(t, (0.00, 0.0), (4.42, 0.0), (4.51, 1.0), (4.59, 1.0), (4.76, 0.0), (5.20, 0.0))
        squint = 0.28 * lean_in
        slit_s = 1.0 - 0.30 * lean_in + 0.08 * peek_lift
        apply_eye(
            f,
            look_u=look_u * strength,
            look_v=look_v * strength,
            pupil_sx=1.0 + (slit_s - 1.0) * strength,
            close=max(blink, squint) * strength,
            wide=0.22 * peek_lift,
            glow=0.18 * lean_in + 0.12 * peek_lift,
        )

    if include_smoke:
        smoke_wave(f, t, period=T, amp_l=strength, amp_r=strength, coil=0.25 * lean_in)


def idle_loop(t: float) -> Frame:
    f = Frame()
    living(f, t, 1.0, include_eye=True, include_smoke=True, include_flourish=True)
    return f


def _action_base(f: Frame, t: float, dur: float, active_floor: float = 0.06,
                 flare: float = 0.0, droop: float = 0.0, wind_left: float = 0.0,
                 coil: float = 0.0, cord_swing: float = 0.0, cord_whip: float = 0.0,
                 cord_droop: float = 0.0, cycles: int = 1) -> None:
    """Exact 0.00px boundary lock to idle_loop(0) at BOTH t=0 and t=dur."""
    env = hold(t, 0.0, min(0.12, dur * 0.14), max(dur - 0.18, dur * 0.84), dur)
    live_str = 1.0 - (1.0 - active_floor) * env
    living(f, 0.0, live_str, include_eye=False, include_smoke=False, include_flourish=False, include_cord=False)
    t_per = 5.20 * max(1, cycles) * (t / max(dur, 1e-6))
    s_amp = 1.0 - (1.0 - 0.55) * env
    smoke_wave(f, t_per, period=5.20, amp_l=s_amp, amp_r=s_amp,
               flare=flare, droop=droop, wind_left=wind_left, coil=coil)
    apply_cord_tails(f, t_per, period=5.20, swing=cord_swing, whip=cord_whip, droop=cord_droop, live_amp=s_amp)


def attack(t: float) -> Frame:
    """Biomechanical Card-Dealer Tension-Bow, Whip-Flick & Mid-Air 3D Flip Draw (1.35s, contact @ 0.56s):
      - 0.00-0.32s: True S-curve wind-up! Forearm coils RIGHT & LOW, palm turns 3/4 edge-on (pronation
                    sx/shy) while thumb & index PINCH AND VISIBLY BOW card_red BACKWARD (+20 deg curve!).
      - 0.32-0.56s: Cascading whip snap (wrist_base -> wrist_mid [+0.04s] -> wrist_upper [+0.08s] ->
                    hand_palm [+0.11s] -> knife-hand fingertips [+0.14s])!
                    card_red UNBENDS WITH ELASTIC SNAP and slices left along a fast curved S-arc with
                    genuine 3D perspective edge-flips (front <-> card_red_back!) + aerodynamic bend,
                    impacting cleanly at 0.56s!
      - 0.64-1.35s: Hand swoops low toward the shearing deck mouth; a face-down card_red_back shoots
                    upward out of the parted fans, executes a crisp mid-air 3D flip into card_red front,
                    bows slightly as fingertips catch it, and snaps back to idle_loop(0)!
    """
    f = Frame()
    dur = 1.35

    # Phase-lagged S-curve arm whip channels (base -> mid -> upper -> palm -> fingers!)
    def whip_sig(ts: float) -> float:
        # -1.0 = coiled back right, +1.0 = snapped forward left, 0 = rest
        return key(ts, (0.00, 0.0), (0.16, -0.78), (0.30, -1.0), (0.38, +0.25),
                   (0.46, +1.08), (0.56, +0.86), (0.72, 0.0), (1.35, 0.0))

    w_base  = whip_sig(t)
    w_mid   = whip_sig(max(0.0, t - 0.04))
    w_upper = whip_sig(max(0.0, t - 0.08))
    w_palm  = whip_sig(max(0.0, t - 0.11))

    bow_load = bump(t, 0.05, 0.27, 0.36)
    dip_draw = key(t, (0.00, 0.0), (0.58, 0.0), (0.76, 1.0), (0.94, 0.85), (1.16, 0.06), (1.32, 0.0), (1.35, 0.0))
    catch_recoil = kick(t, 1.06, freq=3.6, damp=7.0) * hold(t, 1.06, 1.08, 1.24, 1.34)
    snap_wind = bump(t, 0.34, 0.49, 0.72)

    deck_open = bump(t, 0.62, 0.82, 1.15)
    _action_base(f, t, dur, active_floor=0.06, flare=1.4 * snap_wind, wind_left=2.4 * snap_wind,
                 cord_swing=-10.0 * w_mid, cord_whip=14.0 * snap_wind - 8.0 * deck_open, cycles=1)

    # Grounded deck leans counter-weight via lateral shearX + parts fans smoothly for fresh draw!
    deck_sh = -7.5 * w_base + 5.5 * dip_draw
    f.P.add('deck_base',
            x=-10.0 * w_base + 8.0 * dip_draw,
            y=-4.0 * abs(w_base) - 5.0 * dip_draw,
            sx=0.035 * max(0.0, -w_base) + 0.045 * deck_open,
            sy=-0.035 * max(0.0, -w_base) - 0.048 * deck_open,
            shx=deck_sh * 0.55)
    f.P.add('deck_mid', shx=deck_sh * 0.90)
    f.P.add('deck_top', y=5.0 * snap_wind - 7.0 * dip_draw, shx=deck_sh * 0.45)
    f.P.add('deck_front_card', y=20.0 * deck_open, r=8.5 * deck_open - 4.0 * max(0.0, -w_base), shx=6.0 * deck_open)
    f.P.add('deck_fan_l_0', r=-5.0 * max(0.0, -w_base) + 15.0 * deck_open)
    f.P.add('deck_fan_l_1', r=-4.0 * max(0.0, -w_base) + 11.0 * deck_open)
    f.P.add('deck_fan_r_0', r=5.0 * max(0.0, -w_base) - 16.0 * deck_open)
    f.P.add('deck_fan_r_1', r=4.0 * max(0.0, -w_base) - 12.0 * deck_open)

    # Biomechanical S-curve forearm -> wrist -> palm pronation!
    wrist_drag = w_base - w_palm
    f.P.add('wrist_base',
            x=-36.0 * w_base + 14.0 * dip_draw,
            y=-14.0 * max(0.0, -w_base) + 12.0 * max(0.0, w_base) - 66.0 * dip_draw,
            r=8.0 * w_base + 6.5 * dip_draw,
            shx=-5.0 * w_base)
    f.P.add('wrist_mid',
            r=9.5 * w_mid - 3.5 * wrist_drag + 7.5 * dip_draw,
            shx=-3.5 * w_mid)
    f.P.add('wrist_upper',
            r=9.0 * w_upper - 4.5 * wrist_drag + 8.0 * dip_draw)
    knife_turn = hold(t, 0.14, 0.30, 0.56, 0.74)
    f.P.add('hand_palm',
            r=12.5 * w_palm - 6.0 * wrist_drag + 9.5 * dip_draw - 4.0 * catch_recoil,
            sx=-0.09 * knife_turn,
            shx=-4.5 * w_palm + 3.5 * dip_draw,
            shy=-6.5 * knife_turn + 5.0 * dip_draw)

    # Distinct tactile hand shapes: PINCH-BOW (0.10-0.32) -> KNIFE-HAND FLICK (0.36-0.58) -> CUP CATCH (0.70-1.10)!
    snap_open = hold(t, 0.34, 0.44, 0.58, 0.72)
    cup_catch = hold(t, 0.66, 0.80, 1.02, 1.18)
    apply_finger_chain(
        f, 'thumb',
        base_r=-11.0 * bow_load + 14.0 * snap_open - 9.0 * cup_catch,
        mid_r=-14.0 * bow_load + 16.0 * snap_open - 11.0 * cup_catch,
        tip_r=+10.0 * bow_load + 11.0 * snap_open - 7.0 * cup_catch,
    )
    apply_finger_chain(
        f, 'index',
        base_r=+8.0 * bow_load + 16.0 * snap_open + 7.0 * cup_catch,
        mid_r=+11.0 * bow_load + 18.0 * snap_open + 9.0 * cup_catch,
        tip_r=+10.0 * bow_load + 14.0 * snap_open + 8.0 * cup_catch,
    )
    apply_finger_chain(
        f, 'mid',
        base_r=-5.0 * bow_load + 12.0 * snap_open + 6.0 * cup_catch,
        mid_r=-6.0 * bow_load + 13.0 * snap_open + 7.0 * cup_catch,
        tip_r=-5.0 * bow_load + 11.0 * snap_open + 6.0 * cup_catch,
    )
    apply_finger_chain(
        f, 'pinky',
        base_r=+10.0 * bow_load - 18.0 * snap_open - 12.0 * cup_catch,
        mid_r=+12.0 * bow_load - 20.0 * snap_open - 14.0 * cup_catch,
        tip_r=+9.0 * bow_load - 14.0 * snap_open - 10.0 * cup_catch,
    )

    # Reactive inertia on held card_blue & card_purple (they flex & lag against the whip!)
    f.P.add('cards_anchor', r=-5.5 * wrist_drag + 4.0 * dip_draw)
    f.P.add('card_blue', r=6.5 * snap_open - 4.0 * dip_draw, y=8.0 * snap_open - 4.0 * catch_recoil)
    apply_card_bend(f, 'card_blue', s_bend=-10.0 * wrist_drag, bow=6.0 * catch_recoil)
    f.P.add('card_purple', r=8.5 * snap_open - 5.0 * dip_draw, y=6.0 * snap_open)
    apply_card_bend(f, 'card_purple', s_bend=-11.5 * wrist_drag, bow=5.0 * catch_recoil)
    set_slot_att(f, 'card_blue', 'card_blue')
    set_slot_att(f, 'card_purple', 'card_purple')

    # ---- HERO CARD_RED: TENSION BOW -> 3D EDGE-FLIP SLICING FLIGHT -> 3D FLIP DRAW FROM DECK ----
    if t < 0.34:
        # Drawn slightly up & PHYSICALLY BOWED BACKWARD like loading a real throwing card!
        u = ease(seg(t, 0.0, 0.32))
        f.P.add('card_red', x=-12.0 * u, y=68.0 * u, r=14.0 * u, sx=-0.08 * u, shy=-8.0 * u)
        apply_card_bend(f, 'card_red', bow=+20.0 * u, s_bend=-6.0 * u)
        set_slot_att(f, 'card_red', 'card_red')
        f.glow['card_red_glow'] = 0.80 * u
    elif t <= 0.62:
        # Fast curved slicing arc with genuine 3D perspective edge-flips (front -> back -> front!)
        u = ease_out(seg(t, 0.34, 0.57))
        u_imp = seg(t, 0.54, 0.62)
        wx = lerp(_RED_REST[0] - 18.0, _RED_REST[0] - 565.0, u)
        wy = lerp(_RED_REST[1] + 64.0, _RED_REST[1] - 108.0, u) + 58.0 * math.sin(u * math.pi)
        # Sleek banking pitch along trajectory tangent (NOT cheap 2D fidget-spinner spin!)
        wr = lerp(+14.0, -58.0, u)
        # Genuine 2.0 half-turns (front -> edge -> Vakuu card-back -> edge -> front right at impact!)
        wsx, wsy, wshy, is_back, air_bow = flip_3d_metrics(2.0 * u, tilt_sign=-1.0)
        burst = 1.0 + 0.24 * ease_out(u_imp)
        set_free_card(
            f, 'card_red', blend=1.0, wx=wx, wy=wy, wr=wr,
            wsx=wsx * burst, wsy=wsy * burst, wshy=wshy,
        )
        # Elastic un-bend snap at launch (0.34..0.44) + aerodynamic flight bow!
        launch_whip = -16.0 * math.exp(-16.0 * (t - 0.34))
        apply_card_bend(f, 'card_red', bow=air_bow + launch_whip, s_bend=-8.5 * (1.0 - u))
        set_slot_att(f, 'card_red', 'card_red_back' if is_back else 'card_red')
        alpha = 1.0 - ease(seg(t, 0.56, 0.62))
        set_slot_rgba(f, 'card_red', 1.0, 1.0, 1.0, alpha)
        f.glow['card_red_glow'] = clamp(0.92 * (1.0 - ease(seg(t, 0.57, 0.62))) * (0.45 if is_back else 1.0))
    elif t < 0.66:
        set_free_card(f, 'card_red', blend=1.0, wx=_DECK_MOUTH[0], wy=_DECK_MOUTH[1], wr=+12.0, wsx=0.72, wsy=0.72)
        set_slot_att(f, 'card_red', 'card_red_back')
        set_slot_rgba(f, 'card_red', 1.0, 1.0, 1.0, 0.0)
        f.glow['card_red_glow'] = 0.0
    else:
        # Emerges FACE-DOWN (card_red_back) out of bound deck -> crisp 3D flip mid-air -> snaps into fingertips!
        u_em = ease(seg(t, 0.66, 0.90))
        u_li = ease_out(seg(t, 0.84, 1.14))
        b_free = 1.0 - ease(seg(t, 1.06, 1.24))
        wx = lerp(lerp(_DECK_MOUTH[0], -36.0, u_em), _RED_REST[0], u_li)
        wy = lerp(lerp(_DECK_MOUTH[1], 520.0, u_em), _RED_REST[1], u_li)
        wr = lerp(lerp(+14.0, -8.0, u_em), 0.0, u_li)
        sc = lerp(0.72, 1.0, ease_out(seg(t, 0.66, 1.06)))
        # 1.0 -> 2.0 half-turns = clean face-down back -> edge -> face-up front flip!
        flip_ht = 1.0 + smootherstep(seg(t, 0.78, 1.06))
        wsx, wsy, wshy, is_back, air_bow = flip_3d_metrics(flip_ht, tilt_sign=+1.0)
        set_free_card(
            f, 'card_red', blend=b_free, wx=wx, wy=wy, wr=wr,
            wsx=sc * wsx, wsy=sc * wsy, wshy=wshy * b_free,
        )
        apply_card_bend(f, 'card_red', bow=air_bow * 0.8 + 12.0 * catch_recoil)
        set_slot_att(f, 'card_red', 'card_red_back' if is_back else 'card_red')
        set_slot_rgba(f, 'card_red', 1.0, 1.0, 1.0, ease(seg(t, 0.66, 0.76)))
        f.glow['card_red_glow'] = 0.55 * bump(t, 0.72, 0.96, 1.22) * (0.4 if is_back else 1.0)

    # Sharp predatory eye saccades locking onto target at contact!
    look_u = key(t, (0.00, 0.0), (0.14, +9.0), (0.30, +8.5), (0.38, -17.0), (0.64, -17.0), (0.76, +8.5), (1.06, +5.0), (1.35, 0.0))
    look_v = key(t, (0.00, 0.0), (0.16, +8.5), (0.36, -1.0), (0.64, -1.5),  (0.76, -10.5), (1.08, +5.5), (1.35, 0.0))
    squint = key(t, (0.00, 0.0), (0.24, 0.25), (0.48, 0.42), (0.66, 0.14),  (1.16, 0.0), (1.35, 0.0))
    slit_w = key(t, (0.00, 1.0), (0.30, 0.52), (0.60, 0.48), (0.88, 0.86),  (1.35, 1.0))
    apply_eye(f, look_u=look_u, look_v=look_v, pupil_sx=slit_w, close=squint,
              glow=0.72 * hold(t, 0.16, 0.34, 0.58, 0.78))
    return f


def cast(t: float) -> Frame:
    """Telekinetic Puppeteer Splay, 3D Orbital Card Vortex & Flip-Reveal Rare Decree (1.45s, contact @ 0.60s):
      - 0.00-0.40s: Dramatic full-hand puppeteer splay! Forearm coils low then lifts palm wide-open
                    (supinated shear + all 4 fingers splayed wide backward!). All 3 cards peel off
                    into a tilted 3D elliptical orbital halo (depth scale + shear + staggered 3D flips!).
      - 0.40-0.68s: Wrist thrusts palm forward with clawing marionette pull; card_purple swoops out
                    from the orbit, FLIPS FROM card_purple_back -> blazing card_purple front right at
                    0.52-0.60s with curved paper-snap & radiant arcane flare (zero cheap linear scale!).
      - 0.74-1.45s: Fingers reel the orbiting cards smoothly back into grip while a face-down
                    card_purple_back rises out of the deck, 3D-flips upright, and locks cleanly into idle_loop(0)!
    """
    f = Frame()
    dur = 1.45

    def open_sig(ts: float) -> float:
        return key(ts, (0.00, 0.0), (0.18, 0.72), (0.36, 1.0), (0.84, 1.0), (1.18, 0.04), (1.33, 0.0), (1.45, 0.0))

    def thrust_sig(ts: float) -> float:
        return key(ts, (0.00, 0.0), (0.36, 0.0), (0.48, -0.35), (0.59, 1.05), (0.72, 0.75), (1.04, 0.0), (1.45, 0.0))

    op_0 = open_sig(t)
    op_1 = open_sig(max(0.0, t - 0.05))
    op_2 = open_sig(max(0.0, t - 0.10))
    th_0 = thrust_sig(t)
    th_1 = thrust_sig(max(0.0, t - 0.05))
    th_2 = thrust_sig(max(0.0, t - 0.09))

    _action_base(f, t, dur, active_floor=0.06, flare=1.8 * max(0.0, th_0) + 0.8 * op_0,
                 coil=1.6 * op_0 - 0.8 * max(0.0, th_0),
                 cord_swing=-9.0 * op_1, cord_whip=12.0 * th_1, cycles=1)

    deck_sh = 5.0 * op_0 - 8.5 * max(0.0, th_0)
    f.P.add('deck_base', x=6.0 * op_0 - 12.0 * max(0.0, th_0),
            sx=-0.02 * op_0 - 0.03 * max(0.0, th_0),
            sy=0.035 * op_0 + 0.05 * max(0.0, th_0), shx=deck_sh * 0.5)
    f.P.add('deck_mid', shx=deck_sh * 0.85)
    f.P.add('deck_top', y=5.0 * op_0 + 7.0 * max(0.0, th_0))
    f.P.add('deck_front_card', y=20.0 * max(0.0, th_0), r=7.5 * max(0.0, th_0), shx=5.0 * max(0.0, th_0))
    f.P.add('deck_fan_l_0', r=10.0 * op_0 + 11.0 * max(0.0, th_0))
    f.P.add('deck_fan_l_1', r=8.0 * op_1 + 9.0 * max(0.0, th_1))
    f.P.add('deck_fan_r_0', r=-10.0 * op_0 - 11.0 * max(0.0, th_0))
    f.P.add('deck_fan_r_1', r=-8.0 * op_1 - 9.0 * max(0.0, th_1))

    # S-curve puppeteer lift + dramatic wide palm opening -> forward decree thrust!
    f.P.add('wrist_base',
            x=16.0 * op_0 - 28.0 * th_0,
            y=-22.0 * op_0 + 22.0 * max(0.0, th_0),
            r=-4.5 * op_0 + 6.5 * th_0,
            shx=4.5 * op_0 - 5.0 * th_0)
    f.P.add('wrist_mid',   r=-5.5 * op_1 + 7.0 * th_1)
    f.P.add('wrist_upper', r=-5.5 * op_2 + 7.5 * th_2)
    f.P.add('hand_palm',
            r=-7.5 * op_2 + 10.0 * th_2,
            sx=0.04 * op_2 - 0.05 * max(0.0, th_2),
            shx=-3.5 * op_2 + 4.0 * th_2,
            shy=4.5 * op_2 - 4.5 * th_2)

    # Wide ritual spider-splay -> curling puppeteer claw pull at contact (0.60s)!
    # Hook long index & mid phalanges forward (+CCW) into menacing arachnid conducting claws.
    claw_pull = bump(t, 0.44, 0.62, 0.88)
    apply_finger_chain(f, 'thumb',
                       base_r=17.0 * op_1 - 12.0 * claw_pull,
                       mid_r=16.0 * op_2 - 14.0 * claw_pull,
                       tip_r=10.0 * op_2 - 10.0 * claw_pull)
    apply_finger_chain(f, 'pinky',
                       base_r=-16.0 * op_1 + 12.0 * claw_pull,
                       mid_r=-15.0 * op_2 + 14.0 * claw_pull,
                       tip_r=-10.0 * op_2 + 10.0 * claw_pull)
    apply_finger_chain(f, 'index',
                       base_r=14.0 * op_1 + 11.0 * claw_pull,
                       mid_r=16.0 * op_2 + 15.0 * claw_pull,
                       tip_r=13.0 * op_2 + 14.0 * claw_pull)
    apply_finger_chain(f, 'mid',
                       base_r=6.0 * op_1 + 13.0 * claw_pull,
                       mid_r=10.0 * op_2 + 16.0 * claw_pull,
                       tip_r=11.0 * op_2 + 14.0 * claw_pull)

    # 3D Elliptical Orbital Halo for card_red & card_blue (with gentle depth scale & slow 3D turn!)
    lev = hold(t, 0.06, 0.34, 0.90, 1.26)
    if lev > 1e-4:
        theta = TAU * 0.95 * seg(t, 0.06, 1.26)
        # card_red orbits upper-right halo with gentle 3D sway & subtle partial perspective turn
        wx_r = _RED_REST[0] + 72.0 * lev + 24.0 * math.sin(theta) * lev
        wy_r = _RED_REST[1] + 82.0 * lev + 18.0 * math.cos(theta) * lev
        wr_r = -26.0 * lev - 12.0 * max(0.0, th_1)
        turn_r = 0.28 * math.sin(theta) * lev
        wsx_r, wsy_r, wshy_r, is_b_r, bow_r = flip_3d_metrics(turn_r, tilt_sign=+1.0)
        set_free_card(f, 'card_red', blend=lev, wx=wx_r, wy=wy_r, wr=wr_r,
                      wsx=wsx_r * (1.0 + 0.05 * max(0.0, th_1)),
                      wsy=wsy_r * (1.0 + 0.05 * max(0.0, th_1)), wshy=wshy_r)
        apply_card_bend(f, 'card_red', bow=bow_r + 7.5 * math.cos(theta) * lev)
        set_slot_att(f, 'card_red', 'card_red_back' if is_b_r else 'card_red')
        f.glow['card_red_glow'] = 0.42 * lev

        # card_blue orbits high apex with slow full 360-deg ritual flip!
        wx_b = _BLUE_REST[0] - 14.0 * lev - 26.0 * math.sin(theta + 0.8) * lev
        wy_b = _BLUE_REST[1] + 126.0 * lev + 16.0 * math.cos(theta + 0.8) * lev
        wr_b = -22.0 * lev + 8.0 * max(0.0, th_1)
        flip_b = 2.0 * smootherstep(seg(t, 0.24, 1.06))
        wsx_b, wsy_b, wshy_b, is_b_b, bow_b = flip_3d_metrics(flip_b, tilt_sign=-1.0)
        set_free_card(f, 'card_blue', blend=lev, wx=wx_b, wy=wy_b, wr=wr_b,
                      wsx=wsx_b * (1.0 + 0.05 * max(0.0, th_1)),
                      wsy=wsy_b * (1.0 + 0.05 * max(0.0, th_1)), wshy=wshy_b)
        apply_card_bend(f, 'card_blue', bow=bow_b + 6.0 * math.sin(theta) * lev)
        set_slot_att(f, 'card_blue', 'card_blue_back' if is_b_b else 'card_blue')
        f.glow['card_blue_glow'] = 0.45 * lev * (0.4 if is_b_b else 1.0)
    else:
        set_slot_att(f, 'card_red', 'card_red')
        set_slot_att(f, 'card_blue', 'card_blue')

    # Hero card_purple: flips face-down while rising into ritual position -> DRAMATIC 3D REVEAL FLIP at 0.50-0.60s!
    if t <= 0.72:
        b_p = ease(seg(t, 0.05, 0.28))
        u_swoop = smootherstep(seg(t, 0.26, 0.59))
        u_burst = seg(t, 0.59, 0.72)
        wx_p = lerp(_PURPLE_REST[0] - 42.0, _PURPLE_REST[0] - 255.0, u_swoop)
        wy_p = lerp(_PURPLE_REST[1] + 74.0, _PURPLE_REST[1] + 58.0, u_swoop) + 46.0 * math.sin(u_swoop * math.pi)
        # Rotate cleanly upright (abs_angle=True -> +6 deg subtle menacing cant!)
        wr_p = lerp(53.6, 4.0, ease_out(seg(t, 0.14, 0.56)))
        # 0.0 -> 1.0 (turns face-down mysterious during charge 0.12..0.38) -> 2.0 (snaps face-up REVEAL at 0.44..0.59!)
        flip_p = smootherstep(seg(t, 0.12, 0.36)) + smootherstep(seg(t, 0.43, 0.59))
        wsx_p, wsy_p, wshy_p, is_b_p, bow_p = flip_3d_metrics(flip_p, tilt_sign=-1.0)
        sc_p = lerp(1.02, 1.32, u_swoop) + 0.14 * ease_out(u_burst)
        set_free_card(
            f, 'card_purple', blend=b_p, wx=wx_p, wy=wy_p, wr=wr_p, abs_angle=True,
            wsx=sc_p * wsx_p, wsy=sc_p * wsy_p, wshy=wshy_p,
        )
        snap_bow = 15.0 * bump(t, 0.52, 0.59, 0.70)
        apply_card_bend(f, 'card_purple', bow=bow_p + snap_bow)
        set_slot_att(f, 'card_purple', 'card_purple_back' if is_b_p else 'card_purple')
        alpha_p = 1.0 - ease(seg(t, 0.62, 0.72))
        set_slot_rgba(f, 'card_purple', 1.0, 1.0, 1.0, alpha_p)
        f.glow['card_purple_glow'] = clamp((0.50 * b_p + 0.48 * u_swoop) * (1.0 - ease(seg(t, 0.64, 0.72))) * (0.35 if is_b_p else 1.0))
    elif t < 0.76:
        set_free_card(f, 'card_purple', blend=1.0, wx=_DECK_MOUTH[0] - 18.0, wy=_DECK_MOUTH[1], wr=22.0, wsx=0.72, wsy=0.72)
        set_slot_att(f, 'card_purple', 'card_purple_back')
        set_slot_rgba(f, 'card_purple', 1.0, 1.0, 1.0, 0.0)
        f.glow['card_purple_glow'] = 0.0
    else:
        u_rise = ease_out(seg(t, 0.76, 1.24))
        b_free = 1.0 - ease(seg(t, 1.14, 1.35))
        wx_p = lerp(_DECK_MOUTH[0] - 18.0, _PURPLE_REST[0], u_rise) - 70.0 * math.sin(u_rise * math.pi)
        wy_p = lerp(_DECK_MOUTH[1], _PURPLE_REST[1] + 10.0, u_rise)
        wr_p = lerp(24.0, 0.0, u_rise)
        sc_p = lerp(0.72, 1.0, u_rise)
        flip_r = 1.0 + smootherstep(seg(t, 0.86, 1.16))
        wsx_p, wsy_p, wshy_p, is_b_p, bow_p = flip_3d_metrics(flip_r, tilt_sign=+1.0)
        set_free_card(f, 'card_purple', blend=b_free, wx=wx_p, wy=wy_p, wr=wr_p,
                      wsx=sc_p * wsx_p, wsy=sc_p * wsy_p, wshy=wshy_p * b_free)
        apply_card_bend(f, 'card_purple', bow=bow_p * 0.85)
        set_slot_att(f, 'card_purple', 'card_purple_back' if is_b_p else 'card_purple')
        set_slot_rgba(f, 'card_purple', 1.0, 1.0, 1.0, ease(seg(t, 0.76, 0.90)))
        f.glow['card_purple_glow'] = 0.56 * bump(t, 0.80, 1.04, 1.30) * (0.4 if is_b_p else 1.0)

    look_u = key(t, (0.00, 0.0), (0.18, -5.0), (0.42, -5.0), (0.52, -16.5), (0.74, -15.5), (0.86, +7.0), (1.20, -2.0), (1.45, 0.0))
    look_v = key(t, (0.00, 0.0), (0.20, +8.5), (0.50, +3.0), (0.78, -9.0),  (1.22, +2.0), (1.45, 0.0))
    apply_eye(f, look_u=look_u, look_v=look_v,
              pupil_sx=1.0 - 0.42 * op_1, wide=0.75 * op_1,
              glow=0.80 * hold(t, 0.14, 0.34, 0.74, 1.06))
    return f


def power_up(t: float) -> Frame:
    """Visceral Deck Shear-Cut & Interlocking 3D Flip-Snap Barricade Wall (1.35s, contact @ 0.56s):
      - 0.00-0.38s: Heavy downward press onto bound deck! Deck squashes & SHEARS LATERALLY like
                    physically cutting a thick grimoire deck in two; front card pops with flex,
                    deck fans riffle wide asymmetrically, cord tails whip outward!
      - 0.38-0.94s: Hand yanks upright into a tight protective guard posture (palm turned inward,
                    fingers curled firm). All 3 cards surge out in crisp staggered beats (0.36, 0.44,
                    0.52), EACH executing a crisp 3D half-flip (back -> front!) with elastic cardstock
                    lock-in recoil into an imposing angled 3D Shield Phalanx!
      - 0.94-1.35s: Shield phalanx folds sequentially back into Vakuu's grip -> idle_loop(0).
    """
    f = Frame()
    dur = 1.35

    def press_sig(ts: float) -> float:
        return key(ts, (0.00, 0.0), (0.16, 1.0), (0.30, 0.94), (0.42, 0.0), (1.35, 0.0))

    def rise_sig(ts: float) -> float:
        return key(ts, (0.00, 0.0), (0.34, 0.0), (0.49, 1.06), (0.58, 1.0), (0.84, 0.94),
                   (1.10, 0.08), (1.24, 0.0), (1.35, 0.0))

    pr_0 = press_sig(t)
    pr_1 = press_sig(max(0.0, t - 0.05))
    ri_0 = rise_sig(t)
    ri_1 = rise_sig(max(0.0, t - 0.05))
    ri_2 = rise_sig(max(0.0, t - 0.09))
    cut_wave = bump(t, 0.06, 0.24, 0.46)

    _action_base(f, t, dur, active_floor=0.06, flare=2.2 * ri_0 - 0.4 * pr_0, coil=0.8 * ri_0,
                 cord_swing=9.0 * cut_wave, cord_whip=-10.0 * ri_1 + 8.0 * cut_wave, cycles=1)

    # True lateral card-stack shear-cut!
    cut_sh = 9.0 * cut_wave - 6.5 * ri_0
    f.P.add('deck_base',
            sx=0.060 * pr_0 - 0.036 * ri_0,
            sy=-0.072 * pr_0 + 0.060 * ri_0,
            y=-5.5 * pr_0 + 6.0 * ri_0,
            shx=cut_sh * 0.45)
    f.P.add('deck_mid', shx=cut_sh * 0.90)
    f.P.add('deck_top', y=-8.0 * pr_0 + 10.0 * ri_0, shx=-cut_sh * 0.35)
    f.P.add('deck_front_card', y=42.0 * cut_wave, r=11.0 * cut_wave - 5.0 * pr_0, shx=8.0 * cut_wave)
    f.P.add('deck_fan_l_0', r=-7.0 * pr_0 + 19.0 * cut_wave + 11.0 * ri_0)
    f.P.add('deck_fan_l_1', r=-5.5 * pr_1 + 15.0 * cut_wave + 8.5 * ri_1)
    f.P.add('deck_fan_r_0', r=7.0 * pr_0 - 19.0 * cut_wave - 11.0 * ri_0)
    f.P.add('deck_fan_r_1', r=5.5 * pr_1 - 15.0 * cut_wave - 8.5 * ri_1)

    # S-curve heavy press down -> commanding vertical guard rise!
    f.P.add('wrist_base',
            x=18.0 * pr_0 - 12.0 * ri_0,
            y=-48.0 * pr_0 + 14.0 * ri_0,
            r=5.5 * pr_0 - 4.5 * ri_0,
            shx=5.0 * pr_0 - 4.5 * ri_0)
    f.P.add('wrist_mid',   r=6.5 * pr_1 - 5.5 * ri_1)
    f.P.add('wrist_upper', r=7.0 * pr_1 - 5.0 * ri_2)
    f.P.add('hand_palm',
            r=10.5 * pr_1 - 7.5 * ri_2,
            sx=-0.06 * ri_2,
            shx=5.5 * pr_1 - 4.5 * ri_2,
            shy=-6.5 * ri_2)

    # Fingers press flat during deck cut -> curl forward into an authoritative shield-commanding claw!
    apply_finger_chain(f, 'thumb', base_r=10.0 * pr_1 - 10.0 * ri_2, mid_r=11.0 * pr_1 - 14.0 * ri_2, tip_r=8.0 * pr_1 - 12.0 * ri_2)
    apply_finger_chain(f, 'pinky', base_r=-10.0 * pr_1 + 11.0 * ri_2, mid_r=-11.0 * pr_1 + 14.0 * ri_2, tip_r=-8.0 * pr_1 + 12.0 * ri_2)
    apply_finger_chain(f, 'index', base_r=-7.0 * pr_1 + 15.0 * ri_2, mid_r=-8.0 * pr_1 + 19.0 * ri_2, tip_r=-6.0 * pr_1 + 17.0 * ri_2)
    apply_finger_chain(f, 'mid',   base_r=-6.0 * pr_1 + 14.0 * ri_2, mid_r=-7.0 * pr_1 + 18.0 * ri_2, tip_r=-5.0 * pr_1 + 16.0 * ri_2)

    # Staggered 3D Flip-Snap Shield Barricade (all 3 cards locked face-forward in dramatic separated phalanx by t=0.58!)
    shield_specs = [
        # (name, glow, rest, t0, t_lock, t_hold_end, t_end, wx_off, wy_off, abs_r, scale_boost, tilt_s)
        ('card_blue',   'card_blue_glow',   _BLUE_REST,   0.32, 0.50, 0.88, 1.18, -148.0,  -8.0,   0.0, 0.24, -1.0),
        ('card_red',    'card_red_glow',    _RED_REST,    0.37, 0.55, 0.90, 1.22, -124.0, +94.0, -16.0, 0.14, +1.0),
        ('card_purple', 'card_purple_glow', _PURPLE_REST, 0.42, 0.59, 0.92, 1.24, -108.0, -112.0, +18.0, 0.14, -1.0),
    ]
    for cname, gname, rest_pt, t0, t_lock, t_he, t_end, ox, oy, abs_r, sb, tsgn in shield_specs:
        pop = hold(t, t0, t_lock, t_he, t_end)
        if pop > 1e-4:
            # Flip 1.0 -> 2.0 (back -> front snap!) on deploy, gentle perspective angle on hold
            u_in = smootherstep(seg(t, t0, t_lock))
            lock_kick = kick(t, t_lock, freq=4.5, damp=8.5) * hold(t, t_lock, t_lock + 0.02, t_he, t_end)
            flip_ht = 1.0 + u_in if t < t_he else 2.0
            wsx, wsy, wshy, is_back, air_bow = flip_3d_metrics(flip_ht, tilt_sign=tsgn)
            # Subtle 3D angled wing perspective while locked in barricade!
            wing_shy = tsgn * 7.0 * pop * (1.0 - abs(1.0 - u_in))
            sc = 1.0 + sb * pop + 0.06 * lock_kick
            set_free_card(
                f, cname, blend=pop,
                wx=rest_pt[0] + ox * pop - 12.0 * lock_kick,
                wy=rest_pt[1] + oy * pop,
                wr=abs_r, abs_angle=True,
                wsx=sc * wsx, wsy=sc * wsy, wshy=wshy + wing_shy,
            )
            apply_card_bend(f, cname, bow=air_bow + 11.0 * lock_kick)
            set_slot_att(f, cname, f'{cname}_back' if is_back else cname)
            f.glow[gname] = clamp((0.88 if cname == 'card_blue' else 0.58) * pop * (0.35 if is_back else 1.0))
        else:
            apply_card_bend(f, cname, bow=-8.0 * cut_wave)
            set_slot_att(f, cname, cname)
            if cname == 'card_blue':
                f.glow[gname] = clamp(0.32 * cut_wave)

    eye_close = key(t, (0.00, 0.0), (0.16, 0.58), (0.36, 0.22), (0.86, 0.22), (1.18, 0.0), (1.35, 0.0))
    apply_eye(f, look_u=-13.0 * ri_1, look_v=-8.5 * pr_0 + 2.0 * ri_1,
              pupil_sx=1.0 - 0.42 * ri_1, close=eye_close, glow=0.68 * ri_1)
    return f


def fumble(t: float) -> Frame:
    """Authentic Tumbling-Card Gravity Slip & Decisive S-Curve Snatch (1.30s, contact @ 0.56s):
      - 0.00-0.22s: Aristocratic flourish attempt — wrist cocks proudly, fingers lift to spin the cards...
      - 0.22-0.66s: Grip gives way! All 3 cards detach into GENUINE AERODYNAMIC FLUTTERING TUMBLE
                    (leaf-glide side-sway + continuous 3D front<->back card flips + opposing elastic
                    paper flutter!) — NOT flat stickers sliding away! Wrist freezes startled; eye
                    snaps wide open with darting shocked saccades tracking the falling cards!
      - 0.66-1.08s: True S-curve low swoop-grab! Forearm lunges low & forward, fingers clench shut
                    snatching all 3 tumbling cards mid-air with elastic catch-recoil!
      - 1.08-1.30s: Dignified slow blink & calm recovery to idle_loop(0).
    """
    f = Frame()
    dur = 1.30

    poise = key(t, (0.00, 0.0), (0.14, 1.0), (0.24, 0.0), (1.30, 0.0))
    slip  = key(t, (0.00, 0.0), (0.18, 0.0), (0.34, 0.90), (0.58, 1.0), (0.72, 0.80), (0.94, 0.0), (1.30, 0.0))

    def scoop_sig(ts: float) -> float:
        return key(ts, (0.00, 0.0), (0.58, 0.0), (0.78, 1.05), (0.92, 0.25), (1.12, 0.0), (1.30, 0.0))

    sc_0 = scoop_sig(t)
    sc_1 = scoop_sig(max(0.0, t - 0.05))
    sc_2 = scoop_sig(max(0.0, t - 0.09))
    snatch_kick = kick(t, 0.84, freq=4.0, damp=7.5) * hold(t, 0.84, 0.86, 1.04, 1.18)

    _action_base(f, t, dur, active_floor=0.06, droop=1.6 * slip, wind_left=0.8 * sc_0,
                 cord_swing=8.0 * sc_1, cord_whip=-10.0 * sc_1, cord_droop=0.5 * slip, cycles=1)

    deck_sh = -7.0 * sc_0 + 4.0 * poise
    f.P.add('deck_base', x=-10.0 * sc_0, sx=0.036 * sc_0, sy=-0.042 * sc_0, shx=deck_sh * 0.5)
    f.P.add('deck_mid', shx=deck_sh * 0.85)
    f.P.add('deck_front_card', y=10.0 * slip, r=8.0 * sc_0)
    f.P.add('deck_fan_l_0', r=-7.0 * sc_0)
    f.P.add('deck_fan_r_0', r=7.0 * sc_0)

    # Poised flourish -> startled freeze -> dramatic S-curve swoop-snatch!
    f.P.add('wrist_base',
            x=14.0 * poise - 48.0 * sc_0,
            y=16.0 * poise - 68.0 * sc_0,
            r=-5.5 * poise + 10.5 * sc_0,
            shx=-6.5 * sc_0)
    f.P.add('wrist_mid',   r=-6.0 * poise + 11.5 * sc_1)
    f.P.add('wrist_upper', r=-5.5 * poise + 12.0 * sc_2)
    f.P.add('hand_palm',
            r=-9.0 * poise + 16.5 * sc_2 - 7.5 * snatch_kick,
            sx=-0.07 * sc_2,
            shx=5.0 * slip - 6.0 * sc_2,
            shy=6.5 * slip - 8.5 * sc_2)

    # Fingers fly wide open in startled slip -> CLENCH SHUT to snatch the falling cards!
    clench = bump(t, 0.72, 0.86, 1.10)
    apply_finger_chain(f, 'thumb', base_r=15.0 * slip - 14.0 * clench, mid_r=16.0 * slip - 16.0 * clench)
    apply_finger_chain(f, 'pinky', base_r=-15.0 * slip + 14.0 * clench, mid_r=-16.0 * slip + 16.0 * clench)
    apply_finger_chain(f, 'index', base_r=12.0 * slip - 12.0 * clench, mid_r=14.0 * slip - 15.0 * clench)
    apply_finger_chain(f, 'mid',   base_r=-11.0 * slip + 11.0 * clench, mid_r=-13.0 * slip + 14.0 * clench)

    # Genuine aerodynamic tumbling & 3D front<->back flipping for all 3 slipping cards!
    tumbles = [
        # (name, rest, t0, t_end, dx, dy, rot, flip_turns, glide_amp, tilt_s)
        ('card_purple', _PURPLE_REST, 0.19, 1.00, -108.0, -225.0, +44.0, 2.0, 34.0, +1.0),
        ('card_blue',   _BLUE_REST,   0.20, 1.02, -162.0,  -55.0, +28.0, 2.0, 28.0, -1.0),
        ('card_red',    _RED_REST,    0.21, 1.06,  +86.0, +104.0, -34.0, 2.0, 26.0, +1.0),
    ]
    for cname, rest_pt, t0, t_end, dx, dy, rot, fturns, gamp, tsgn in tumbles:
        b = hold(t, t0, t0 + 0.12, t_end - 0.22, t_end)
        if b > 1e-4:
            arc = key(t, (t0, 0.0), (0.44, 0.88), (0.58, 1.0), (0.78, 0.52), (t_end, 0.0))
            u_prog = seg(t, t0, t_end)
            glide = math.sin(u_prog * TAU * 1.5) * arc * gamp
            wx = rest_pt[0] + dx * arc + glide
            wy = rest_pt[1] + dy * arc + 18.0 * math.sin(u_prog * math.pi)
            wr = rot * arc + 14.0 * math.cos(u_prog * TAU * 1.5) * arc
            flip_ht = fturns * smootherstep(seg(t, t0 + 0.02, t_end - 0.08))
            wsx, wsy, wshy, is_back, air_bow = flip_3d_metrics(flip_ht, tilt_sign=tsgn)
            set_free_card(f, cname, blend=b, wx=wx, wy=wy, wr=wr, wsx=wsx, wsy=wsy, wshy=wshy * b)
            apply_card_bend(f, cname, bow=air_bow + 10.0 * snatch_kick, flutter=11.0 * math.sin(u_prog * TAU * 2.0) * arc)
            set_slot_att(f, cname, f'{cname}_back' if is_back else cname)
        else:
            set_slot_att(f, cname, cname)

    # Startled wide eye darting rapidly between tumbling cards -> ONE dignified embarrassed blink!
    startle = hold(t, 0.20, 0.30, 0.80, 0.96)
    look_u = key(t, (0.00, 0.0), (0.28, +7.0), (0.40, -14.0), (0.56, -12.0), (0.74, -8.0), (1.02, 0.0), (1.30, 0.0))
    look_v = key(t, (0.00, 0.0), (0.28, +6.0), (0.42, -9.0),  (0.58, -12.5), (0.78, -9.5), (1.02, 0.0), (1.30, 0.0))
    calm_blink = key(t, (0.00, 0.0), (1.02, 0.0), (1.10, 1.0), (1.16, 1.0), (1.26, 0.0), (1.30, 0.0))
    apply_eye(f, look_u=look_u, look_v=look_v,
              pupil_sx=1.0 - 0.38 * startle, pupil_sy=1.0 - 0.24 * startle,
              close=calm_blink, wide=0.95 * startle, glow=0.40 * startle)
    return f


def plan_card(t: float) -> Frame:
    """Snappy Live Dealer's Tell (0.64s) when human player plays a Monster Command card:
      - Crisp wrist acknowledgment nod (S-curve), sequential finger ripple, and a slick 0.34s
        3D spin-glint flip on card_blue while deck front card taps and palm eye locks hard left!
    """
    f = Frame()
    dur = 0.64

    nod_0 = bump(t, 0.00, 0.16, 0.42)
    nod_1 = bump(t, 0.04, 0.20, 0.48)
    nod_2 = bump(t, 0.08, 0.24, 0.54)
    p_r   = bump(t, 0.03, 0.18, 0.44)
    p_b   = bump(t, 0.07, 0.25, 0.54)
    p_p   = bump(t, 0.12, 0.28, 0.58)

    _action_base(f, t, dur, active_floor=0.14, flare=1.2 * nod_0, cord_whip=9.0 * nod_1, cycles=1)

    f.P.add('deck_base', sx=-0.024 * nod_0, sy=0.032 * nod_0, y=3.5 * nod_0, shx=-3.5 * nod_0)
    f.P.add('deck_mid', shx=-4.0 * nod_0)
    f.P.add('deck_front_card', y=22.0 * nod_0, r=6.5 * nod_0, shx=5.0 * nod_0)
    f.P.add('deck_fan_l_0', r=8.5 * nod_0)
    f.P.add('deck_fan_r_0', r=-8.5 * nod_0)

    f.P.add('wrist_base', x=-10.0 * nod_0, y=12.0 * nod_0, r=-4.5 * nod_0)
    f.P.add('wrist_mid',   r=-5.0 * nod_1)
    f.P.add('wrist_upper', r=-5.0 * nod_2)
    f.P.add('hand_palm',   r=6.0 * nod_0 - 8.5 * nod_2, sx=-0.04 * nod_1, shy=-5.0 * nod_1)

    apply_finger_chain(f, 'thumb', base_r=7.0 * p_p)
    apply_finger_chain(f, 'pinky', base_r=-7.0 * p_r)
    apply_finger_chain(f, 'index', base_r=9.0 * p_b)
    apply_finger_chain(f, 'mid',   base_r=-6.0 * p_b)

    f.P.add('card_red',    y=24.0 * p_r, r=-8.5 * p_r, s=0.05 * p_r)
    apply_card_bend(f, 'card_red', bow=9.0 * p_r)
    f.P.add('card_purple', y=22.0 * p_p, r=+8.5 * p_p, s=0.05 * p_p)
    apply_card_bend(f, 'card_purple', bow=-9.0 * p_p)
    set_slot_att(f, 'card_red', 'card_red')
    set_slot_att(f, 'card_purple', 'card_purple')

    # Slick 3D 360-deg flourish flip on card_blue!
    f.P.add('card_blue', y=42.0 * p_b, r=3.0 * p_b, s=0.06 * p_b)
    if 0.06 < t < 0.56:
        flip_b = 2.0 * smootherstep(seg(t, 0.08, 0.50))
        is_b = apply_card_flip_in_hand(f, 'card_blue', flip_b, tilt_sign=-1.0)
        f.glow['card_blue_glow'] = 0.68 * p_b * (0.4 if is_b else 1.0)
    else:
        set_slot_att(f, 'card_blue', 'card_blue')
        f.glow['card_blue_glow'] = 0.60 * p_b

    f.glow['card_red_glow'] = 0.55 * p_r
    f.glow['card_purple_glow'] = 0.55 * p_p

    look_u = key(t, (0.00, 0.0), (0.10, +5.0), (0.24, -15.5), (0.48, -12.0), (0.64, 0.0))
    look_v = key(t, (0.00, 0.0), (0.10, +6.5), (0.28, -1.5),  (0.64, 0.0))
    apply_eye(f, look_u=look_u, look_v=look_v, pupil_sx=1.0 - 0.30 * nod_1, wide=0.35 * nod_0, glow=0.58 * nod_1)
    return f


def hurt(t: float) -> Frame:
    """Distal-to-Proximal Shockwave Recoil (0.60s):
      - Impact hits cards & palm FIRST (t=0.00-0.08s: cards violently bend & flutter apart, palm winces
        & shears right) -> propagates down wrist_upper (+0.03s) -> wrist_mid (+0.06s) -> deck_base
        shearing hard right (+0.09s) while cord tails & smoke whip right -> cold narrowed glare recovery!
    """
    f = Frame()
    dur = 0.60

    h_card  = key(t, (0.00, 0.0), (0.06, 1.0), (0.17, 0.72), (0.34, -0.14), (0.48, 0.03), (0.60, 0.0))
    h_palm  = key(t, (0.00, 0.0), (0.08, 1.0), (0.20, 0.68), (0.38, -0.10), (0.50, 0.02), (0.60, 0.0))
    h_wrist = key(t, (0.00, 0.0), (0.11, 1.0), (0.24, 0.66), (0.41, -0.08), (0.53, 0.02), (0.60, 0.0))
    h_deck  = key(t, (0.00, 0.0), (0.14, 1.0), (0.27, 0.62), (0.44, -0.06), (0.55, 0.01), (0.60, 0.0))

    _action_base(f, t, dur, active_floor=0.10, flare=1.5 * h_deck, wind_left=-2.2 * h_palm,
                 cord_whip=-14.0 * h_deck, cycles=1)

    # Heavy lateral stack shear right on impact!
    f.P.add('deck_base', x=26.0 * h_deck, sx=0.062 * h_deck, sy=-0.072 * h_deck, shx=9.0 * h_deck)
    f.P.add('deck_mid', shx=9.5 * h_deck)
    f.P.add('deck_front_card', y=22.0 * h_deck, r=-13.0 * h_deck, shx=8.0 * h_deck)
    f.P.add('deck_fan_l_0', r=-14.0 * h_deck)
    f.P.add('deck_fan_r_0', r=14.5 * h_deck)

    f.P.add('wrist_base', x=32.0 * h_wrist, y=-20.0 * h_wrist, r=-10.0 * h_wrist, shx=6.8 * h_wrist)
    f.P.add('wrist_mid',   r=-11.0 * h_wrist)
    f.P.add('wrist_upper', r=-10.0 * h_palm)
    f.P.add('hand_palm',   r=-14.0 * h_palm, sx=-0.07 * h_palm, shx=6.0 * h_palm, shy=6.0 * h_palm)

    apply_finger_chain(f, 'thumb', base_r=11.0 * h_card)
    apply_finger_chain(f, 'pinky', base_r=-11.0 * h_card)
    apply_finger_chain(f, 'index', base_r=10.0 * h_card)
    apply_finger_chain(f, 'mid',   base_r=-9.0 * h_card)

    # Cards violently jolt & flex backward from the shockwave!
    f.P.add('cards_anchor', r=-7.0 * h_card)
    f.P.add('card_purple', x=-24.0 * h_card, y=30.0 * h_card, r=19.0 * h_card, shy=7.0 * h_card)
    f.P.add('card_blue',   x=-6.0 * h_card,  y=40.0 * h_card, r=-14.0 * h_card, shy=-7.0 * h_card)
    f.P.add('card_red',    x=24.0 * h_card,  y=32.0 * h_card, r=-20.0 * h_card, shy=7.5 * h_card)
    apply_card_bend(f, 'card_purple', bow=-14.0 * h_card, s_bend=7.0 * h_card)
    apply_card_bend(f, 'card_blue',   bow=-15.0 * h_card, s_bend=-6.0 * h_card)
    apply_card_bend(f, 'card_red',    bow=-14.0 * h_card, s_bend=7.0 * h_card)
    set_slot_att(f, 'card_red', 'card_red')
    set_slot_att(f, 'card_blue', 'card_blue')
    set_slot_att(f, 'card_purple', 'card_purple')

    wince = key(t, (0.00, 0.0), (0.04, 1.0), (0.24, 1.0), (0.40, 0.0), (0.60, 0.0))
    glare = bump(t, 0.34, 0.47, 0.60)
    apply_eye(f, look_u=-8.0 * h_palm - 13.0 * glare,
              pupil_sx=0.58 + 0.42 * (1.0 - max(h_palm, glare)),
              close=wince, glow=0.52 * glare)
    return f


def summon(t: float) -> Frame:
    """Clawing Emergence & Sequential 3D Flip-Draw (1.15s):
      - Bound deck swells & parts its fans -> gaunt talons claw upward out of the recessed deck
        pocket wrist-first with trailing curled fingers -> fingers unfurl & palm eye snaps awake ->
        3 face-down card-backs shoot sequentially out of the deck mouth and 3D-FLIP mid-air into
        card_red, card_blue, and card_purple right into the catching fingertips!
    """
    f = Frame()
    dur = 1.15

    appear   = ease(seg(t, 0.00, 0.16))
    deck_pop = key(t, (0.00, 1.0), (0.28, 0.38), (0.52, -0.08), (0.78, 0.02), (1.15, 0.0))
    emerge_0 = key(t, (0.00, 1.0), (0.22, 0.94), (0.58, 0.04), (0.78, -0.05), (1.15, 0.0))
    emerge_1 = key(t, (0.00, 1.0), (0.28, 0.94), (0.64, 0.05), (0.84, -0.04), (1.15, 0.0))
    end_live = ease(seg(t, 0.56, 1.15))

    living(f, 0.0, end_live, include_eye=False, include_smoke=False, include_flourish=False, include_cord=False)

    f.P.add('deck_base', sx=0.12 * deck_pop, sy=-0.18 * deck_pop, y=-10.0 * deck_pop, shx=-5.0 * deck_pop)
    f.P.add('deck_front_card', y=22.0 * bump(t, 0.18, 0.40, 0.72), shx=5.0 * bump(t, 0.18, 0.40, 0.72))
    f.P.add('deck_fan_l_0', r=-14.0 * emerge_0 + 15.0 * bump(t, 0.26, 0.52, 0.88))
    f.P.add('deck_fan_r_0', r=14.0 * emerge_0 - 15.0 * bump(t, 0.26, 0.52, 0.88))
    apply_cord_tails(f, 5.20 * (t / dur), period=5.20, whip=10.0 * deck_pop, droop=0.7 * max(0.0, emerge_0), live_amp=end_live)

    hand_alpha = ease(seg(t, 0.18, 0.36))
    f.P.add('wrist_base', x=14.0 * emerge_0, y=-205.0 * emerge_0, r=10.0 * emerge_0,
            sx=-0.32 * max(0.0, emerge_0), sy=-0.32 * max(0.0, emerge_0))
    f.P.add('wrist_mid',   r=11.0 * emerge_1)
    f.P.add('wrist_upper', r=12.0 * emerge_1)
    f.P.add('hand_palm',   r=18.0 * emerge_1, shy=10.0 * emerge_1)

    # Curled claws while pulling up -> wide dramatic unfurl!
    unfurl = bump(t, 0.28, 0.56, 0.94)
    apply_finger_chain(f, 'thumb', base_r=-12.0 * max(0.0, emerge_1) + 14.0 * unfurl)
    apply_finger_chain(f, 'pinky', base_r=12.0 * max(0.0, emerge_1) - 14.0 * unfurl)
    apply_finger_chain(f, 'index', base_r=-10.0 * max(0.0, emerge_1) + 11.0 * unfurl)
    apply_finger_chain(f, 'mid',   base_r=-10.0 * max(0.0, emerge_1) + 10.0 * unfurl)

    for sname in ('wrist_arm', 'hand_palm', 'finger_thumb_back', 'finger_pinky_back',
                  'finger_index_back', 'finger_mid_back', 'thumb_claw_front', 'pinky_claw_front',
                  'eye_sclera', 'eye_pupil', 'eye_lid_upper', 'eye_lid_lower'):
        set_slot_rgba(f, sname, 1.0, 1.0, 1.0, hand_alpha)

    # Sequential 3D flip-draw from bound deck mouth (face-down card_back -> crisp 3D flip -> face-up!)
    draws = [
        ('card_red',    'card_red_glow',    _RED_REST,    0.52, 0.86, +18.0, +1.0),
        ('card_blue',   'card_blue_glow',   _BLUE_REST,   0.62, 0.96,  +6.0, -1.0),
        ('card_purple', 'card_purple_glow', _PURPLE_REST, 0.72, 1.08, -12.0, +1.0),
    ]
    for cname, gname, rest_pt, t0, t1, start_r, tsgn in draws:
        if t < t0:
            set_free_card(f, cname, blend=1.0, wx=_DECK_MOUTH[0], wy=_DECK_MOUTH[1], wr=start_r, wsx=0.70, wsy=0.70)
            set_slot_att(f, cname, f'{cname}_back')
            set_slot_rgba(f, cname, 1.0, 1.0, 1.0, 0.0)
            f.glow[gname] = 0.0
        else:
            u = ease_out(seg(t, t0, t1))
            b_free = 1.0 - ease(seg(t, t1 - 0.09, min(dur, t1 + 0.06)))
            wx = lerp(_DECK_MOUTH[0], rest_pt[0], u) - 36.0 * math.sin(u * math.pi)
            wy = lerp(_DECK_MOUTH[1], rest_pt[1], u) + 32.0 * math.sin(u * math.pi)
            wr = lerp(start_r, 0.0, u)
            sc = lerp(0.70, 1.0, u)
            flip_ht = 1.0 + smootherstep(seg(t, t0 + 0.08, t1 - 0.04))
            wsx, wsy, wshy, is_back, air_bow = flip_3d_metrics(flip_ht, tilt_sign=tsgn)
            set_free_card(f, cname, blend=b_free, wx=wx, wy=wy, wr=wr,
                          wsx=sc * wsx, wsy=sc * wsy, wshy=wshy * b_free)
            apply_card_bend(f, cname, bow=air_bow * 0.85)
            set_slot_att(f, cname, f'{cname}_back' if is_back else cname)
            set_slot_rgba(f, cname, 1.0, 1.0, 1.0, ease(seg(t, t0, t0 + 0.11)))
            f.glow[gname] = 0.60 * bump(t, t0, (t0 + t1) * 0.5, min(dur, t1 + 0.06)) * (0.4 if is_back else 1.0)

    eye_shut = 1.0 - ease_out(seg(t, 0.40, 0.62))
    apply_eye(f, look_u=-11.0 * bump(t, 0.46, 0.74, 1.15),
              pupil_sx=0.64 + 0.36 * ease(seg(t, 0.64, 1.15)),
              close=eye_shut, glow=0.72 * bump(t, 0.46, 0.66, 1.04))

    smoke_scale = 0.36 + 0.64 * ease_out(seg(t, 0.14, 0.94))
    smoke_wave(f, 5.20 * (t / dur), period=5.20, amp_l=0.5 + 0.5 * end_live, amp_r=0.5 + 0.5 * end_live,
               flare=1.4 * bump(t, 0.26, 0.64, 1.10), droop=1.4 * max(0.0, emerge_0), scale=smoke_scale)
    f.tint = (1.0, 1.0, 1.0, appear)
    return f


def revive(t: float) -> Frame:
    """Heavy Wrist-First Lift from Collapsed Deck & Flutter-Flip Card Recollection (1.05s)."""
    f = Frame()
    dur = 1.05
    down_0 = key(t, (0.00, 1.0), (0.18, 0.88), (0.60, 0.05), (0.80, -0.05), (1.05, 0.0))
    down_1 = key(t, (0.00, 1.0), (0.24, 0.90), (0.68, 0.06), (0.86, -0.04), (1.05, 0.0))
    end_live = ease(seg(t, 0.46, 1.05))

    living(f, 0.0, end_live, include_eye=False, include_smoke=False, include_flourish=False, include_cord=False)

    f.P.add('deck_base', sx=0.10 * max(0.0, down_0), sy=-0.16 * max(0.0, down_0), y=-8.0 * max(0.0, down_0))
    f.P.add('deck_fan_l_0', r=-12.0 * down_0)
    f.P.add('deck_fan_r_0', r=12.0 * down_0)
    apply_cord_tails(f, 5.20 * (t / dur), period=5.20, droop=0.9 * max(0.0, down_1), live_amp=end_live)

    f.P.add('wrist_base', x=-10.0 * down_0, y=-118.0 * down_0, r=13.0 * down_0,
            sx=-0.18 * max(0.0, down_0), sy=-0.18 * max(0.0, down_0))
    f.P.add('wrist_mid',   r=11.0 * down_1)
    f.P.add('wrist_upper', r=12.0 * down_1)
    f.P.add('hand_palm',   r=18.0 * down_1, shy=9.0 * down_1)

    apply_finger_chain(f, 'thumb', base_r=11.0 * down_1)
    apply_finger_chain(f, 'pinky', base_r=-11.0 * down_1)
    apply_finger_chain(f, 'index', base_r=9.0 * down_1)
    apply_finger_chain(f, 'mid',   base_r=-8.0 * down_1)

    recol = 1.0 - ease_out(seg(t, 0.16, 0.90))
    if recol > 1e-4:
        recs = [
            ('card_purple', _PURPLE_REST, -395.0, 210.0, +68.0, +1.0),
            ('card_blue',   _BLUE_REST,   -275.0, 185.0, -48.0, -1.0),
            ('card_red',    _RED_REST,    -110.0, 225.0, +72.0, +1.0),
        ]
        for cname, rest_pt, fx, fy, frot, tsgn in recs:
            flip_ht = 1.0 + smootherstep(seg(t, 0.24, 0.86))
            wsx, wsy, wshy, is_back, air_bow = flip_3d_metrics(flip_ht, tilt_sign=tsgn)
            set_free_card(
                f, cname, blend=recol,
                wx=lerp(rest_pt[0], fx, recol),
                wy=lerp(rest_pt[1], fy, recol),
                wr=frot * recol, wsx=wsx, wsy=wsy, wshy=wshy * recol,
            )
            apply_card_bend(f, cname, bow=air_bow * 0.8)
            set_slot_att(f, cname, f'{cname}_back' if is_back else cname)
    else:
        for cname in ('card_red', 'card_blue', 'card_purple'):
            set_slot_att(f, cname, cname)

    eye_shut = key(t, (0.00, 1.0), (0.36, 1.0), (0.56, 0.16), (0.68, 0.72), (0.86, 0.0), (1.05, 0.0))
    apply_eye(f, look_u=-8.0 * bump(t, 0.52, 0.78, 1.05), close=eye_shut, glow=0.55 * bump(t, 0.52, 0.74, 0.98))

    smoke_scale = 0.56 + 0.44 * ease(seg(t, 0.10, 0.88))
    smoke_wave(f, 5.20 * (t / dur), period=5.20, amp_l=0.6 + 0.4 * end_live, amp_r=0.6 + 0.4 * end_live,
               droop=2.0 * max(0.0, down_0), scale=smoke_scale)
    return f


def die(t: float) -> Frame:
    """Tragic Final Discard — Sequential Limp Finger Release & True Leaf-Fluttering 3D Card Fall (1.45s):
      - Sharp impact jolt -> palm eye closes heavily -> fingers lose strength ONE BY ONE
        (pinky -> mid -> index -> thumb) -> wrist folds limp into deck pocket while stacked deck
        slumps & shears -> all 3 cards detach and flutter down like real weightless playing cards
        catching air (sinusoidal leaf-glide arcs, continuous 3D front<->back flips, and paper flutter!)
    """
    f = Frame()
    shock = key(t, (0.00, 0.0), (0.09, 1.0), (0.22, 0.24), (0.36, 0.0), (1.45, 0.0))
    wilt_0 = ease(seg(t, 0.16, 0.90))
    wilt_1 = ease(seg(t, 0.22, 0.98))
    sink   = ease_in(seg(t, 0.34, 1.24))
    slump  = ease(seg(t, 0.40, 1.26))
    fade   = 1.0 - ease(seg(t, 0.98, 1.43))
    start_live = 1.0 - ease(seg(t, 0.0, 0.26))

    living(f, 0.0, start_live, include_eye=False, include_smoke=False, include_flourish=False, include_cord=False)

    # Sequential limp finger release!
    rel_p = ease(seg(t, 0.16, 0.56))
    rel_m = ease(seg(t, 0.21, 0.62))
    rel_i = ease(seg(t, 0.26, 0.68))
    rel_t = ease(seg(t, 0.31, 0.74))

    f.P.add('deck_base', x=14.0 * shock, y=-16.0 * slump, r=-5.0 * shock + 4.5 * slump,
            sx=0.05 * shock + 0.12 * slump, sy=-0.06 * shock - 0.25 * slump, shx=7.0 * shock - 7.0 * slump)
    f.P.add('deck_mid', shx=7.5 * shock - 6.0 * slump)
    f.P.add('deck_front_card', r=-7.0 * shock + 16.0 * slump, y=-8.0 * slump)
    f.P.add('deck_fan_l_0', r=-7.0 * shock - 17.0 * slump)
    f.P.add('deck_fan_r_0', r=7.0 * shock + 17.0 * slump)
    apply_cord_tails(f, 0.0, period=5.20, whip=-10.0 * shock, droop=1.1 * slump, live_amp=start_live)

    f.P.add('wrist_base', x=14.0 * shock - 16.0 * wilt_0, y=-178.0 * sink,
            r=-6.5 * shock + 15.0 * wilt_0, sx=-0.32 * sink, sy=-0.32 * sink)
    f.P.add('wrist_mid',   r=-8.0 * shock + 15.0 * wilt_1)
    f.P.add('wrist_upper', r=-8.0 * shock + 16.0 * wilt_1)
    f.P.add('hand_palm',   r=-11.0 * shock + 26.0 * wilt_1, shy=11.0 * wilt_1)

    apply_finger_chain(f, 'pinky', base_r=-16.0 * rel_p, mid_r=-17.0 * rel_p, tip_r=-14.0 * rel_p)
    apply_finger_chain(f, 'mid',   base_r=-13.0 * rel_m, mid_r=-15.0 * rel_m, tip_r=-13.0 * rel_m)
    apply_finger_chain(f, 'index', base_r=+14.0 * rel_i, mid_r=+15.0 * rel_i, tip_r=+12.0 * rel_i)
    apply_finger_chain(f, 'thumb', base_r=+16.0 * rel_t, mid_r=+15.0 * rel_t, tip_r=+11.0 * rel_t)

    # All 3 cards detach and flutter downward like real falling playing cards (leaf-glide + 3D flips!)
    # Integer half-turn counts (2.0 = clean face-up, 3.0 = clean face-down Vakuu card-back) so ZERO cards land edge-on!
    falls = [
        # (name, rest, t0, t1, dx_end, y_end, rot_end, glide_amp, freq, flip_turns, tsgn)
        ('card_purple', _PURPLE_REST, 0.18, 1.06, -195.0, 118.0, +68.0, 52.0, 1.25, 2.0, +1.0),
        ('card_blue',   _BLUE_REST,   0.24, 1.12,  -75.0,  96.0, -56.0, 58.0, 1.35, 3.0, -1.0),
        ('card_red',    _RED_REST,    0.30, 1.18, +215.0, 128.0, +76.0, 50.0, 1.20, 3.0, +1.0),
    ]
    for cname, rest_pt, t0, t1, dx_end, y_end, rot_end, gamp, freq, fturns, tsgn in falls:
        if t > t0:
            b_free = ease(seg(t, t0, t0 + 0.12))
            u = ease_in(seg(t, t0, t1))
            sway = math.sin(u * TAU * freq) * (1.0 - 0.45 * u) * gamp
            wx = rest_pt[0] + dx_end * u + sway
            wy = lerp(rest_pt[1], y_end, u) + 22.0 * abs(math.sin(u * TAU * freq)) * (1.0 - u)
            wr = rot_end * u + 22.0 * math.cos(u * TAU * freq) * (1.0 - 0.35 * u)
            wsx, wsy, wshy, is_back, air_bow = flip_3d_metrics(fturns * u, tilt_sign=tsgn)
            set_free_card(f, cname, blend=b_free, wx=wx, wy=wy, wr=wr, wsx=wsx, wsy=wsy, wshy=wshy * b_free)
            apply_card_bend(f, cname, bow=air_bow, flutter=12.0 * math.sin(u * TAU * freq * 1.5))
            set_slot_att(f, cname, f'{cname}_back' if is_back else cname)
        else:
            set_slot_att(f, cname, cname)

    eye_close = ease(seg(t, 0.16, 0.56))
    apply_eye(f, look_u=-3.0 * shock, look_v=-8.0 * wilt_1,
              pupil_sx=1.0 + 0.28 * shock, close=eye_close, wide=0.65 * shock)

    smoke_scale = 1.0 - 0.54 * slump
    smoke_amp = max(0.0, start_live + 0.30 * (1.0 - wilt_0) * (1.0 - start_live))
    smoke_wave(f, 0.0, period=5.20, amp_l=smoke_amp, amp_r=smoke_amp, droop=2.8 * wilt_1, scale=smoke_scale)
    f.tint = (1.0, 1.0, 1.0, fade)
    return f


FUNCS = {name: globals()[name] for name in ANIMS}
