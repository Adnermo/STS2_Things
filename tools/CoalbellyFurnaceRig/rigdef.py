"""Spine 4.2 V2 skeleton (56 bones), setup-pose 1-point foreshortening planes, slot order & mesh skinning
for ThingsCoalbellyFurnace (燃煤胃炉 / coalbelly_furnace, V6-B armless 1-point bulkhead).

Working canvas: 1100 x 900 (0..899 bit-exact V6-B cutout + 200px seamless riveted barrel extension).
ORIGIN = (534.0, 814.0): exact near-front floor corner; mounts at native scale (1, 1) at (1624, 864) on 1920x1080.
"""
from __future__ import annotations

import math
import numpy as np

NAME = 'coalbelly_furnace'
ORIGIN = (534.0, 814.0)

# Exact measured V6-B elliptical planes (rot_spine_deg, scaleX, scaleY, shearX_deg, shearY_deg)
VALVE_WHEEL_C = (441.4, 394.4)
MICRO_VALVE_C = (165.2, 310.0)
MAIN_GAUGE_C = (323.0, 245.75)
AUX_GAUGE_C = (347.5, 330.3)

# Fitted cream+red ellipse on main pressure gauge for validator needle containment check
MAIN_GAUGE_ELLIPSE = (325.80, 246.40, 35.96, 53.17, 11.19)  # (cx, cy, rx, ry, cv_angle_deg)
MAIN_GAUGE_NEEDLE_LEN = 37.5

BONE_SETUP = {
    'wheel_plane':       (0.97,   35.18 / 60.47, 1.0, 0.0, 0.0),
    'micro_valve_plane': (-1.61,  11.80 / 20.51, 1.0, 0.0, 0.0),
    'aux_gauge_plane':   (-5.08,  16.29 / 22.95, 1.0, 0.0, 0.0),
    'gauge_plane':       (-11.19, 35.96 / 53.17, 1.0, 0.0, 0.0),
}

# Strict Track 0 vs Track 1 ownership (C# sets gauge_0..gauge_5 on trackId = 1!)
TRACK1_CLIPS = ('gauge_0', 'gauge_1', 'gauge_2', 'gauge_3', 'gauge_4', 'gauge_5')
TRACK1_BONES = ('gauge_needle',)
TRACK1_SLOTS = ('gauge_red_glow',)

# Rigid cast-iron hull bones enforced under strict shear/stretch caps in validate_motion.py
RIGID_HULL_BONES = ('hull_mid', 'hull_crown', 'hull_belly')

# 56-bone expressive V2 mechanical hierarchy (parent strictly before child!)
BONES = [
    ('root',              None,                (534.0, 814.0)),
    ('fire_floor_glow_b', 'root',              (210.0, 668.0)),
    ('hull_base',         'root',              (534.0, 814.0)),  # 0.0000px drift on idle_loop!
    ('hull_mid',          'hull_base',         (515.0, 680.0)),
    ('hull_belly',        'hull_mid',          (260.0, 480.0)),
    ('hull_crown',        'hull_mid',          (440.0, 270.0)),

    # Internal layered firebox vault + 3 two-bone S-curve flames + 2 rising ember spark clusters
    ('fire_cavity',       'hull_belly',        (254.0, 476.0)),
    ('flame_l_base',      'fire_cavity',       (208.0, 500.0)),
    ('flame_l_tip',       'flame_l_base',      (208.0, 424.0)),
    ('flame_c_base',      'fire_cavity',       (254.0, 518.0)),
    ('flame_c_tip',       'flame_c_base',      (254.0, 420.0)),
    ('flame_r_base',      'fire_cavity',       (298.0, 536.0)),
    ('flame_r_tip',       'flame_r_base',      (298.0, 456.0)),
    ('vfx_sparks_a',      'fire_cavity',       (228.0, 480.0)),
    ('vfx_sparks_b',      'fire_cavity',       (278.0, 496.0)),

    # Articulated haunted toothed-arch door (hinged strictly on left pins) + right latch handle
    ('door_hinge',        'hull_belly',        (172.0, 456.0)),
    ('door_latch',        'door_hinge',        (326.0, 505.0)),

    # 5-bone traveling-wave pleated leather accordion bellows on right side barrel
    ('bellows_0',         'hull_mid',          (618.0, 678.0)),  # anchored left brass bracket
    ('bellows_1',         'bellows_0',         (656.0, 678.0)),
    ('bellows_2',         'bellows_1',         (695.0, 678.0)),
    ('bellows_3',         'bellows_2',         (733.0, 678.0)),
    ('bellows_4',         'bellows_3',         (772.0, 678.0)),  # outer right brass plate

    # Top flared iron chimney stack (2-bone elastic chug squash/stretch)
    ('chimney_base',      'hull_crown',        (455.0, 112.0)),
    ('chimney_lip',       'chimney_base',      (455.0, 42.0)),

    # Top brass flip-cap whistle
    ('whistle_pipe',      'hull_crown',        (327.0, 102.0)),
    ('whistle_cap',       'whistle_pipe',      (322.0, 43.0)),

    # Left protruding 2-bone telescopic exhaust steam cannon
    ('nozzle_base',       'hull_crown',        (184.0, 245.0)),
    ('nozzle_tip',        'nozzle_base',       (98.0, 245.0)),

    # Foreshortened elliptical spinning valves (zero coin wobble!)
    ('wheel_plane',       'hull_mid',          VALVE_WHEEL_C),
    ('valve_wheel',       'wheel_plane',       VALVE_WHEEL_C),
    ('micro_valve_plane', 'hull_mid',          MICRO_VALVE_C),
    ('micro_valve',       'micro_valve_plane', MICRO_VALVE_C),

    # Aux mini pressure dial (Track 0 stepped Bourdon-tube kicks)
    ('aux_gauge_plane',   'hull_mid',          AUX_GAUGE_C),
    ('aux_gauge_needle',  'aux_gauge_plane',   AUX_GAUGE_C),

    # Main big oval pressure dial (gauge_plane = Track 0; gauge_needle = TRACK 1 ONLY!)
    ('gauge_plane',       'hull_crown',        MAIN_GAUGE_C),
    ('gauge_needle',      'gauge_plane',       MAIN_GAUGE_C),

    # Multi-layer matte-gouache V2 VFX anchors
    ('vfx_smoke_a',       'chimney_lip',       (455.0, 34.0)),
    ('vfx_smoke_b',       'chimney_lip',       (460.0, 32.0)),
    ('vfx_smoke_c',       'chimney_lip',       (452.0, 33.0)),
    ('vfx_whistle_a',     'whistle_pipe',      (328.0, 38.0)),
    ('vfx_whistle_b',     'whistle_pipe',      (330.0, 36.0)),
    ('vfx_nozzle_ring',   'nozzle_tip',        (91.0, 243.0)),
    ('vfx_nozzle_jet_a',  'nozzle_tip',        (92.0, 243.0)),
    ('vfx_nozzle_jet_b',  'nozzle_tip',        (90.0, 243.0)),
    ('maw_core_root',     'fire_cavity',       (252.0, 474.0)),  # 2-bone whipping plasma tongue
    ('maw_core_tip',      'maw_core_root',     (102.0, 474.0)),
    ('vfx_maw_plume_a',   'fire_cavity',       (246.0, 476.0)),
    ('vfx_maw_plume_b',   'fire_cavity',       (246.0, 476.0)),  # also drives smoke_firebox_die on `die`
    ('vfx_slag_a',        'root',              (240.0, 484.0)),  # world-grounded parabolic trajectories!
    ('vfx_slag_b',        'root',              (254.0, 496.0)),
    ('vfx_slag_c',        'root',              (228.0, 470.0)),
    ('vfx_slag_d',        'root',              (266.0, 506.0)),
    ('vfx_vent_steam_a',  'hull_mid',          (696.0, 444.0)),
    ('vfx_vent_steam_b',  'hull_mid',          (712.0, 492.0)),
    ('vfx_pipe_leak',     'hull_mid',          (165.0, 298.0)),
    ('vfx_die_dust',      'root',              (196.0, 696.0)),
]

# Slot draw order (back to front — 49 slots, 50 attachments!)
ORDER = [
    'ground_shadow',
    'fire_floor_glow',
    'smoke_chimney_c',
    'smoke_chimney_b',
    'smoke_chimney_a',
    'whistle_steam_b',
    'whistle_steam_a',
    'whistle_pipe',
    'whistle_cap',
    'chimney_stack',
    'side_vent_bg',
    'side_vent_glow',
    'ash_pan_bg',
    'ash_pan_glow',
    'firebox_bg',
    'coal_ash_dead',
    'coal_bed_back',
    'firebox_sparks_a',
    'fire_tongue_l',
    'fire_tongue_c',
    'fire_tongue_r',
    'firebox_sparks_b',
    'coal_bed_front',
    'fire_core_glow',
    'boiler_hull',
    'boiler_heat_seams',
    'bellows_side',
    'micro_valve',
    'pipe_steam_leak',
    'valve_wheel',
    'aux_gauge_needle',
    'gauge_red_glow',
    'gauge_needle',
    'steam_nozzle',
    'nozzle_muzzle_glow',
    'smoke_firebox_die',
    'furnace_door',
    'door_seam_glow',
    'door_latch',
    'die_dust_puff',
    'maw_plume_b',
    'maw_plume_a',
    'maw_jet_core',
    'slag_c',
    'slag_a',
    'slag_b',
    'slag_d',
    'nozzle_jet_b',
    'nozzle_jet_a',
    'nozzle_ring',
    'vent_steam_b',
    'vent_steam_a',
]

# Swappable door attachment: edge-on swap at sx >= 0.15 eliminates ALL negative scales!
SLOT_ATTACHMENTS = {
    'furnace_door': ['furnace_door', 'furnace_door_open_inner'],
}
ATTACHMENT_SWAPPED_SLOTS = ('furnace_door',)

ADDITIVE_SLOTS = (
    'fire_floor_glow',
    'fire_core_glow',
    'firebox_sparks_a',
    'firebox_sparks_b',
    'boiler_heat_seams',
    'door_seam_glow',
    'nozzle_muzzle_glow',
    'gauge_red_glow',
)

# Hidden at setup/rest pose (alpha = 0) so setup pose matches V6-B bit-cleanly & VFX stay dormant until triggered
HIDDEN_AT_REST = (
    'fire_floor_glow',
    'fire_core_glow',
    'firebox_sparks_a',
    'firebox_sparks_b',
    'boiler_heat_seams',
    'door_seam_glow',
    'nozzle_muzzle_glow',
    'gauge_red_glow',
    'smoke_chimney_a',
    'smoke_chimney_b',
    'smoke_chimney_c',
    'smoke_firebox_die',
    'whistle_steam_a',
    'whistle_steam_b',
    'nozzle_ring',
    'nozzle_jet_a',
    'nozzle_jet_b',
    'maw_jet_core',
    'maw_plume_a',
    'maw_plume_b',
    'slag_a',
    'slag_b',
    'slag_c',
    'slag_d',
    'vent_steam_a',
    'vent_steam_b',
    'pipe_steam_leak',
    'die_dust_puff',
)

# Always write RGBA timelines for glowing / shading / extinguishing / swapping slots so Track-0 mixing never stalls
FORCE_RGBA_SLOTS = (
    'side_vent_glow',
    'ash_pan_glow',
    'coal_bed_back',
    'coal_bed_front',
    'fire_tongue_l',
    'fire_tongue_c',
    'fire_tongue_r',
    'bellows_side',
    'furnace_door',
    'door_latch',
)

# Primary bone for each slot (used by rigkit for slot['bone'] metadata & single-bone rigid attachments)
SKIN = {
    'ground_shadow':      [('root', 1.0)],
    'fire_floor_glow':    [('fire_floor_glow_b', 1.0)],
    'smoke_chimney_c':    [('vfx_smoke_c', 1.0)],
    'smoke_chimney_b':    [('vfx_smoke_b', 1.0)],
    'smoke_chimney_a':    [('vfx_smoke_a', 1.0)],
    'whistle_steam_b':    [('vfx_whistle_b', 1.0)],
    'whistle_steam_a':    [('vfx_whistle_a', 1.0)],
    'whistle_pipe':       [('whistle_pipe', 1.0)],
    'whistle_cap':        [('whistle_cap', 1.0)],
    'chimney_stack':      [('chimney_base', 1.0)],
    'side_vent_bg':       [('hull_mid', 1.0)],
    'side_vent_glow':     [('hull_mid', 1.0)],
    'ash_pan_bg':         [('hull_mid', 1.0)],
    'ash_pan_glow':       [('hull_mid', 1.0)],
    'firebox_bg':         [('fire_cavity', 1.0)],
    'coal_ash_dead':      [('fire_cavity', 1.0)],
    'coal_bed_back':      [('fire_cavity', 1.0)],
    'firebox_sparks_a':   [('vfx_sparks_a', 1.0)],
    'fire_tongue_l':      [('flame_l_base', 1.0)],
    'fire_tongue_c':      [('flame_c_base', 1.0)],
    'fire_tongue_r':      [('flame_r_base', 1.0)],
    'firebox_sparks_b':   [('vfx_sparks_b', 1.0)],
    'coal_bed_front':     [('fire_cavity', 1.0)],
    'fire_core_glow':     [('fire_cavity', 1.0)],
    'boiler_hull':        [('hull_base', 1.0)],
    'boiler_heat_seams':  [('hull_base', 1.0)],
    'bellows_side':       [('bellows_0', 1.0)],
    'micro_valve':        [('micro_valve', 1.0)],
    'pipe_steam_leak':    [('vfx_pipe_leak', 1.0)],
    'valve_wheel':        [('valve_wheel', 1.0)],
    'aux_gauge_needle':   [('aux_gauge_needle', 1.0)],
    'gauge_red_glow':     [('hull_crown', 1.0)],
    'gauge_needle':       [('gauge_needle', 1.0)],
    'steam_nozzle':       [('nozzle_base', 1.0)],
    'nozzle_muzzle_glow': [('nozzle_tip', 1.0)],
    'smoke_firebox_die':  [('vfx_maw_plume_b', 1.0)],
    'furnace_door':       [('door_hinge', 1.0)],
    'door_seam_glow':     [('hull_base', 1.0)],
    'door_latch':         [('door_latch', 1.0)],
    'die_dust_puff':      [('vfx_die_dust', 1.0)],
    'maw_plume_b':        [('vfx_maw_plume_b', 1.0)],
    'maw_plume_a':        [('vfx_maw_plume_a', 1.0)],
    'maw_jet_core':       [('maw_core_root', 1.0)],
    'slag_a':             [('vfx_slag_a', 1.0)],
    'slag_b':             [('vfx_slag_b', 1.0)],
    'slag_c':             [('vfx_slag_c', 1.0)],
    'slag_d':             [('vfx_slag_d', 1.0)],
    'nozzle_jet_b':       [('vfx_nozzle_jet_b', 1.0)],
    'nozzle_jet_a':       [('vfx_nozzle_jet_a', 1.0)],
    'nozzle_ring':        [('vfx_nozzle_ring', 1.0)],
    'vent_steam_b':       [('vfx_vent_steam_b', 1.0)],
    'vent_steam_a':       [('vfx_vent_steam_a', 1.0)],
}

# Mesh grid density (px): denser on deforming meshes (bellows, nozzle, chimney, all 3 flames, maw_jet_core, heat seams)
SPACING = {
    'boiler_hull':             38,
    'boiler_heat_seams':       34,
    'door_seam_glow':          32,
    'bellows_side':            16,
    'chimney_stack':           22,
    'steam_nozzle':            22,
    'fire_tongue_l':           20,
    'fire_tongue_c':           20,
    'fire_tongue_r':           20,
    'maw_jet_core':            24,
    'ash_pan_bg':              26,
    'ash_pan_glow':            26,
    'side_vent_bg':            36,
    'side_vent_glow':          36,
    'ground_shadow':          120,
    'fire_floor_glow':        100,
    'furnace_door':            44,
    'furnace_door_open_inner': 44,
    'valve_wheel':             38,
    'micro_valve':             28,
    'gauge_needle':            42,
    'aux_gauge_needle':        26,
    'gauge_red_glow':          28,
    'whistle_pipe':            28,
    'whistle_cap':             24,
    'door_latch':              28,
    'firebox_bg':              48,
    'coal_ash_dead':           48,
    'coal_bed_back':           48,
    'coal_bed_front':          48,
    'firebox_sparks_a':        44,
    'firebox_sparks_b':        44,
    'fire_core_glow':          64,
    'smoke_chimney_a':         48,
    'smoke_chimney_b':         48,
    'smoke_chimney_c':         48,
    'smoke_firebox_die':       48,
    'whistle_steam_a':         52,
    'whistle_steam_b':         52,
    'nozzle_muzzle_glow':      32,
    'nozzle_ring':             36,
    'nozzle_jet_a':            56,
    'nozzle_jet_b':            56,
    'maw_plume_a':             54,
    'maw_plume_b':             54,
    'slag_a':                  32,
    'slag_b':                  32,
    'slag_c':                  32,
    'slag_d':                  32,
    'vent_steam_a':            48,
    'vent_steam_b':            48,
    'pipe_steam_leak':         44,
    'die_dust_puff':           56,
}

BELLOWS_XS = (618.0, 656.0, 695.0, 733.0, 772.0)


def _sstep(x: float) -> float:
    x = max(0.0, min(1.0, x))
    return x * x * (3.0 - 2.0 * x)


def _norm_w(pairs: list[tuple[str, float]]) -> list[tuple[str, float]]:
    acc: dict[str, float] = {}
    for b, w in pairs:
        if w > 1e-4:
            acc[b] = acc.get(b, 0.0) + float(w)
    tot = sum(acc.values())
    if tot <= 1e-8:
        return [('hull_base', 1.0)]
    items = sorted(((b, w / tot) for b, w in acc.items()), key=lambda kv: -kv[1])[:4]
    tot2 = sum(w for _, w in items)
    return [(b, round(w / tot2, 4)) for b, w in items]


def floor_seam_y(x: float) -> float:
    """Exact 1-point perspective floor seam y(x) inside 1100x900 canvas."""
    if x <= 529.0:
        return 525.0 + (x - 130.0) * (819.0 - 525.0) / (529.0 - 130.0)
    return 814.0


def hull_point_weights(x: float, y: float) -> list[tuple[str, float]]:
    """Continuous multi-band 2.5D weight field shared by boiler_hull, thermal seams & punched grate backings.

    Guarantees:
    - All bottom floor seam verts (36.4° front + 0.0° right) stay 100% bolted to `hull_base` (0.0000px drift!).
    - Rigid hardware zones match their child bone's exact parent so needles/wheels/flanges never drift!
    - Far-right barrel (x >= 840..1040) eases straight to `hull_base` so horizontal iron plates stay rock-solid
      in 1-point perspective and right edge stays locked past x >= 2180px (32:15 ultrawide safe!).
    """
    ys = floor_seam_y(x)
    h_above = ys - y

    # 1. Floor seam lock: within 22px of carpet -> 100% hull_base, smooth ramp to upper hull by 114px
    w_free = _sstep((h_above - 22.0) / 92.0)

    # 2. Far-right screen-edge lock (x > 840 smoothly anchors right barrel back to bolted hull_base!)
    w_right_lock = _sstep((x - 840.0) / 180.0)

    # 3. Upper crown blend: y < 292 transitions cleanly to hull_crown (locks main gauge, nozzle flange, chimney, whistle!)
    w_crown = _sstep((308.0 - y) / 62.0) * (1.0 - _sstep((x - 590.0) / 140.0))

    # 4. Front firebox belly island: x in [156..356], y in [340..570] smoothly tracks hull_belly!
    bx_in = _sstep((x - 136.0) / 26.0) * (1.0 - _sstep((x - 348.0) / 36.0))
    by_in = _sstep((y - 318.0) / 28.0) * (1.0 - _sstep((y - (ys - 48.0)) / 36.0))
    w_belly = bx_in * by_in * (1.0 - w_crown)

    # Ensure aux gauge (324..376, 304..360) stays cleanly pinned to hull_mid (zero belly pull!)
    aux_d = math.hypot((x - AUX_GAUGE_C[0]) / 28.0, (y - AUX_GAUGE_C[1]) / 32.0)
    if aux_d < 1.35:
        keep_mid = 1.0 - _sstep((aux_d - 0.90) / 0.45)
        w_belly *= (1.0 - keep_mid)
        w_crown *= (1.0 - keep_mid)

    # Ensure main gauge bezel (272..386, 180..308) stays 100% locked to hull_crown!
    mg_d = math.hypot((x - 328.0) / 56.0, (y - 246.0) / 62.0)
    if mg_d < 1.25:
        lock_c = 1.0 - _sstep((mg_d - 0.95) / 0.30)
        w_crown = max(w_crown, lock_c)
        w_belly *= (1.0 - lock_c)
        w_free = max(w_free, lock_c)

    # Ensure valve wheel wall (398..488, 326..464) stays cleanly on hull_mid!
    vw_d = math.hypot((x - VALVE_WHEEL_C[0]) / 48.0, (y - VALVE_WHEEL_C[1]) / 70.0)
    if vw_d < 1.25:
        keep_m = 1.0 - _sstep((vw_d - 0.95) / 0.30)
        w_crown *= (1.0 - keep_m)
        w_belly *= (1.0 - keep_m)
        w_free = max(w_free, keep_m)

    # Ensure right-side heat vent (622..770, 404..556) stays cleanly on hull_mid!
    if 610.0 <= x <= 776.0 and 400.0 <= y <= 562.0:
        w_crown = 0.0
        w_belly = 0.0
        w_free = max(w_free, 0.92)

    upper_sum = w_crown + w_belly
    if upper_sum > 1.0:
        w_crown /= upper_sum
        w_belly /= upper_sum
        w_mid = 0.0
    else:
        w_mid = 1.0 - upper_sum

    eff_free = w_free * (1.0 - w_right_lock * 0.96)
    return _norm_w([
        ('hull_base',  1.0 - eff_free),
        ('hull_mid',   eff_free * w_mid),
        ('hull_crown', eff_free * w_crown),
        ('hull_belly', eff_free * w_belly),
    ])


def weights(slot_name: str, world_pts: np.ndarray) -> list[list[tuple[str, float]]]:
    """Per-vertex normalized bone weights for Spine 4.2 mesh deformation."""
    if slot_name in (
        'boiler_hull', 'boiler_heat_seams', 'door_seam_glow',
        'ash_pan_bg', 'ash_pan_glow', 'side_vent_bg', 'side_vent_glow',
    ):
        return [hull_point_weights(float(p[0]), float(p[1])) for p in world_pts]

    if slot_name == 'bellows_side':
        # 5-bone traveling-wave horizontal leather accordion:
        # Left brass bracket (x <= 622) -> 100% bellows_0, right brass plate (x >= 768) -> 100% bellows_4!
        knots = (622.0, 658.5, 695.0, 731.5, 768.0)
        names = ('bellows_0', 'bellows_1', 'bellows_2', 'bellows_3', 'bellows_4')
        out = []
        for x, _ in world_pts:
            xf = float(x)
            if xf <= knots[0]:
                out.append([(names[0], 1.0)])
            elif xf >= knots[-1]:
                out.append([(names[-1], 1.0)])
            else:
                for i in range(4):
                    if xf <= knots[i + 1]:
                        u = _sstep((xf - knots[i]) / (knots[i + 1] - knots[i]))
                        out.append(_norm_w([(names[i], 1.0 - u), (names[i + 1], u)]))
                        break
        return out

    if slot_name == 'chimney_stack':
        out = []
        for _, y in world_pts:
            u = _sstep((110.0 - float(y)) / (110.0 - 44.0))
            out.append(_norm_w([('chimney_base', 1.0 - u), ('chimney_lip', u)]))
        return out

    if slot_name == 'steam_nozzle':
        out = []
        for x, _ in world_pts:
            u = _sstep((180.0 - float(x)) / (180.0 - 102.0))
            out.append(_norm_w([('nozzle_base', 1.0 - u), ('nozzle_tip', u)]))
        return out

    if slot_name == 'fire_tongue_l':
        out = []
        for _, y in world_pts:
            u = _sstep((496.0 - float(y)) / (496.0 - 404.0))
            out.append(_norm_w([('flame_l_base', 1.0 - u), ('flame_l_tip', u)]))
        return out

    if slot_name == 'fire_tongue_c':
        out = []
        for _, y in world_pts:
            u = _sstep((514.0 - float(y)) / (514.0 - 400.0))
            out.append(_norm_w([('flame_c_base', 1.0 - u), ('flame_c_tip', u)]))
        return out

    if slot_name == 'fire_tongue_r':
        out = []
        for _, y in world_pts:
            u = _sstep((532.0 - float(y)) / (532.0 - 436.0))
            out.append(_norm_w([('flame_r_base', 1.0 - u), ('flame_r_tip', u)]))
        return out

    if slot_name == 'maw_jet_core':
        # 2-bone deformable horizontal-left whipping plasma flame tongue
        out = []
        for x, _ in world_pts:
            u = _sstep((242.0 - float(x)) / (242.0 - 68.0))
            out.append(_norm_w([('maw_core_root', 1.0 - u), ('maw_core_tip', u)]))
        return out

    # Rigid single-bone parts (including foreshortened circular wheels & gauge needles!)
    b = SKIN[slot_name][0][0]
    return [[(b, 1.0)] for _ in world_pts]
