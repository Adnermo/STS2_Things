"""Spine 4.2 (4.2.43) skeleton, slot order, multi-bone sail/pennant/water skinning weights
for corsair_galleon (铁帆海盗船 / Ironclad Corsair).

Source art: 1234 x 723 RGBA (sailing RIGHT; prow right, stern cabin left).
RIG_SCALE = 442.0 / 723.0 (~0.611342) -> native ~745 x 434 px opaque at Godot SpineSprite scale (1, 1)!
Atlas textures remain at full crisp 1234 x 723 resolution (~1.64x supersampled!).
ORIGIN = (545.0, 704.0): bottom-center of the keel waterline (Spine +Y UP, +X RIGHT).
"""
from __future__ import annotations

import math
import numpy as np

NAME = 'corsair_galleon'
SPINE_VERSION = '4.2.43'

# Source pixel space (1234 x 723) -> Spine world px (~745 x 434 opaque, 442 px canvas height)
ORIGIN = (545.0, 704.0)
RIG_SCALE = 442.0 / 723.0  # 0.6113416320885201

# Mandatory exact tracker bone names queried at runtime by C# NCorsairZiplineCable & VFX!
TRACKER_BONES = (
    'pulley_aft',
    'pulley_fore',
    'cannon_muzzle_1',
    'cannon_muzzle_2',
    'cannon_muzzle_3',
    'funnel_top',
)

# Rigid armored ironclad hull bones enforced under max|shear| <= 3.0 deg in validate_motion.py
RIGID_HULL_BONES = (
    'hull_heave',
    'hull_master',
    'hull_rigid',
    'prow_crest_b',
)

# 65-bone living naval warship hierarchy (parent strictly before child!)
# Coordinates in 1234 x 723 source pixel space (top-left origin, Y down).
BONES = [
    # ── Root & Waterline (anchored on sea surface y=0; stays on sea during `die` sinking!) ──
    ('root',                None,                  (545.0, 704.0)),
    ('water_shadow_b',      'root',                (520.0, 707.0)),
    ('water_foam_l',        'root',                (180.0, 703.0)),
    ('water_foam_c',        'root',                (500.0, 702.0)),
    ('water_foam_r',        'root',                (835.0, 696.0)),
    ('foam_crest_a',        'root',                (320.0, 704.0)),
    ('foam_crest_b',        'root',                (740.0, 702.0)),
    ('vfx_bow_spray_a',     'root',                (984.0, 700.0)),
    ('vfx_bow_spray_b',     'root',                (994.0, 692.0)),
    ('vfx_splash_a',        'root',                (250.0, 704.0)),
    ('vfx_splash_c',        'root',                (520.0, 704.0)),
    ('vfx_splash_b',        'root',                (745.0, 704.0)),
    ('vfx_debris_1',        'root',                (520.0, 505.0)),
    ('vfx_debris_2',        'root',                (585.0, 495.0)),
    ('vfx_debris_3',        'root',                (635.0, 490.0)),
    ('vfx_debris_4',        'root',                (470.0, 515.0)),

    # ── Rigid Armored Hull & Buoyancy Decoupling (heave lags pitch!) ──
    ('hull_heave',          'root',                (545.0, 704.0)),
    ('hull_master',         'hull_heave',          (545.0, 646.0)),  # center of buoyancy pitch pivot
    ('hull_rigid',          'hull_master',         (545.0, 582.0)),
    ('prow_crest_b',        'hull_rigid',          (976.0, 558.0)),
    ('stern_lantern_b',     'hull_rigid',          (22.5,  444.0)),  # iron stern bracket hanging tip

    # ── 3 Broadside Brass Cannons (pivoted at recessed breech inside dark gunports!) ──
    ('cannon_1_b',          'hull_rigid',          (450.0, 597.0)),  # aft barrel (aims slightly down-left)
    ('cannon_muzzle_1',     'cannon_1_b',          (394.0, 601.0)),  # MANDATORY TRACKER
    ('cannon_2_b',          'hull_rigid',          (562.0, 597.0)),  # mid barrel (aims slightly down-left)
    ('cannon_muzzle_2',     'cannon_2_b',          (523.0, 604.5)),  # MANDATORY TRACKER
    ('cannon_3_b',          'hull_rigid',          (646.0, 597.0)),  # fore barrel (aims slightly down-right)
    ('cannon_muzzle_3',     'cannon_3_b',          (678.0, 599.0)),  # MANDATORY TRACKER

    # ── Broadside Firing VFX Anchors (all hull_rigid children -> zero parent recoil squash/shear!) ──
    ('vfx_flash_1',         'hull_rigid',          (392.0, 601.0)),
    ('vfx_flash_2',         'hull_rigid',          (521.0, 604.5)),
    ('vfx_flash_3',         'hull_rigid',          (680.0, 599.0)),
    ('vfx_ring_1',          'hull_rigid',          (392.0, 601.0)),
    ('vfx_ring_2',          'hull_rigid',          (522.0, 604.5)),
    ('vfx_ring_3',          'hull_rigid',          (680.0, 599.0)),
    ('vfx_csmoke_1',        'hull_rigid',          (390.0, 601.0)),
    ('vfx_csmoke_2',        'hull_rigid',          (520.0, 604.5)),
    ('vfx_csmoke_3',        'hull_rigid',          (682.0, 599.0)),

    # ── Central Iron Smokestack + Steam Slipstream + Boarding Horn Rings ──
    ('funnel_base',         'hull_rigid',          (660.0, 524.0)),
    ('funnel_lip',          'funnel_base',         (646.0, 416.0)),
    ('funnel_top',          'funnel_lip',          (645.0, 398.0)),  # MANDATORY TRACKER
    ('vfx_smoke_a',         'funnel_top',          (645.0, 392.0)),
    ('vfx_smoke_b',         'funnel_top',          (645.0, 392.0)),
    ('vfx_smoke_c',         'funnel_top',          (645.0, 392.0)),
    ('vfx_horn_a',          'funnel_top',          (645.0, 384.0)),
    ('vfx_horn_b',          'funnel_top',          (645.0, 368.0)),

    # ── Bowsprit (2-bone slight wooden whip flex + pins jib lower-right tack!) ──
    ('bowsprit_base',       'hull_rigid',          (982.0, 480.0)),
    ('bowsprit_tip',        'bowsprit_base',       (1170.0, 405.0)),

    # ── Aft Mast + 3-Bone Crimson Pennant + Hanging Brass Pulley + Wind Sails ──
    ('mast_aft_base',       'hull_rigid',          (468.0, 522.0)),
    ('mast_aft_top',        'mast_aft_base',       (462.0, 164.0)),
    ('pennant_aft_1',       'mast_aft_top',        (454.0, 36.0)),
    ('pennant_aft_2',       'pennant_aft_1',       (396.0, 43.0)),
    ('pennant_aft_3',       'pennant_aft_2',       (334.0, 50.0)),
    ('pulley_aft_rope_b',   'mast_aft_top',        (344.0, 148.0)),  # yardarm rope anchor
    ('pulley_aft',          'pulley_aft_rope_b',   (342.0, 276.5)),  # MANDATORY TRACKER (exact brass wheel center!)
    ('pulley_aft_wheel_b',  'pulley_aft',          (342.0, 276.5)),
    ('vfx_sparks_a',        'pulley_aft',          (342.0, 276.5)),

    # Aft blue gaff sail (4 billowing belly/tail bones + top pinned to diagonal spar on mast_aft_top)
    ('saft_mid_l',          'mast_aft_top',        (238.0, 248.0)),
    ('saft_mid_r',          'mast_aft_top',        (344.0, 288.0)),
    ('saft_bot_l',          'mast_aft_top',        (206.0, 344.0)),
    ('saft_bot_r',          'mast_aft_top',        (362.0, 378.0)),

    # Main crimson-anchor square sail (3x3 moving billow grid + top row pinned to mast_aft_top = 4-row mesh!)
    ('smain_1l',            'mast_aft_top',        (392.0, 232.0)),
    ('smain_1c',            'mast_aft_top',        (494.0, 240.0)),
    ('smain_1r',            'mast_aft_top',        (586.0, 246.0)),
    ('smain_2l',            'mast_aft_top',        (402.0, 324.0)),
    ('smain_2c',            'mast_aft_top',        (500.0, 330.0)),
    ('smain_2r',            'mast_aft_top',        (594.0, 332.0)),
    ('smain_3l',            'mast_aft_top',        (382.0, 434.0)),
    ('smain_3c',            'mast_aft_top',        (478.0, 420.0)),
    ('smain_3r',            'mast_aft_top',        (566.0, 434.0)),

    # ── Fore Mast + 3-Bone Crimson Pennant + Hanging Brass Pulley + Fore/Jib Sails ──
    ('mast_fore_base',      'hull_rigid',          (774.0, 476.0)),
    ('mast_fore_top',       'mast_fore_base',      (772.0, 206.0)),
    ('pennant_fore_1',      'mast_fore_top',       (766.0, 66.0)),
    ('pennant_fore_2',      'pennant_fore_1',      (718.0, 71.0)),
    ('pennant_fore_3',      'pennant_fore_2',      (670.0, 79.0)),
    ('pulley_fore_rope_b',  'mast_fore_top',       (697.0, 198.0)),  # fore yardarm rope anchor
    ('pulley_fore',         'pulley_fore_rope_b',  (696.0, 286.0)),  # MANDATORY TRACKER (exact brass wheel center!)
    ('pulley_fore_wheel_b', 'pulley_fore',         (696.0, 286.0)),
    ('vfx_sparks_b',        'pulley_fore',         (696.0, 286.0)),

    # Fore blue sail (2x3 moving billow grid + top pinned to mast_fore_top)
    ('sfore_1l',            'mast_fore_top',       (746.0, 284.0)),
    ('sfore_1c',            'mast_fore_top',       (838.0, 290.0)),
    ('sfore_1r',            'mast_fore_top',       (930.0, 312.0)),
    ('sfore_2l',            'mast_fore_top',       (726.0, 405.0)),
    ('sfore_2c',            'mast_fore_top',       (856.0, 406.0)),
    ('sfore_2r',            'mast_fore_top',       (1024.0, 406.0)),

    # Cream jib sail (top pinned mast_fore_top, bottom-right pinned bowsprit_tip, 3 billowing belly/clew bones!)
    ('sjib_mid_u',          'mast_fore_top',       (920.0, 234.0)),
    ('sjib_mid_l',          'mast_fore_top',       (1024.0, 320.0)),
    ('sjib_clew',           'mast_fore_top',       (972.0, 358.0)),
]

# Slot draw order (back to front — 43 slots backed by 41 atlas textures!)
ORDER = [
    'water_keel_shadow',
    'bowsprit',
    'pennant_aft',
    'sail_aft_blue',
    'mast_aft',
    'pennant_fore',
    'mast_fore',
    'sail_fore_blue',
    'sail_main_anchor',
    'sail_jib_cream',
    'pulley_aft_rope',
    'pulley_aft_wheel',
    'pulley_fore_rope',
    'pulley_fore_wheel',
    'smoke_funnel_c',
    'smoke_funnel_b',
    'smoke_funnel_a',
    'horn_wave_b',
    'horn_wave_a',
    'stun_sparks_a',
    'stun_sparks_b',
    'funnel_stack',
    'stern_lantern',
    'hull_body',
    'stern_window_glow',
    'cannon_1',
    'cannon_2',
    'cannon_3',
    'prow_crest',
    'cannon_ring_1',
    'cannon_ring_2',
    'cannon_ring_3',
    'cannon_smoke_a',
    'cannon_smoke_b',
    'cannon_smoke_c',
    'cannon_flash_1',
    'cannon_flash_2',
    'cannon_flash_3',
    'debris_plank_4',
    'debris_plank_1',
    'debris_plank_2',
    'debris_plank_3',
    'water_foam_crest_a',
    'water_foam_base',
    'bow_spray_a',
    'bow_spray_b',
    'water_foam_crest_b',
    'sink_splash_a',
    'sink_splash_b',
    'sink_splash_c',
]

# Primary bone for each slot
SLOT_BONE = {
    'water_keel_shadow':   'water_shadow_b',
    'smoke_funnel_c':      'vfx_smoke_c',
    'smoke_funnel_b':      'vfx_smoke_b',
    'smoke_funnel_a':      'vfx_smoke_a',
    'horn_wave_b':         'vfx_horn_b',
    'horn_wave_a':         'vfx_horn_a',
    'bowsprit':            'bowsprit_base',
    'pennant_aft':         'pennant_aft_1',
    'sail_aft_blue':       'mast_aft_top',
    'mast_aft':            'mast_aft_base',
    'pennant_fore':        'pennant_fore_1',
    'mast_fore':           'mast_fore_base',
    'sail_fore_blue':      'mast_fore_top',
    'sail_main_anchor':    'mast_aft_top',
    'sail_jib_cream':      'mast_fore_top',
    'pulley_aft_rope':     'pulley_aft_rope_b',
    'pulley_aft_wheel':    'pulley_aft_wheel_b',
    'pulley_fore_rope':    'pulley_fore_rope_b',
    'pulley_fore_wheel':   'pulley_fore_wheel_b',
    'stun_sparks_a':       'vfx_sparks_a',
    'stun_sparks_b':       'vfx_sparks_b',
    'funnel_stack':        'funnel_base',
    'stern_lantern':       'stern_lantern_b',
    'hull_body':           'hull_rigid',
    'stern_window_glow':   'hull_rigid',
    'cannon_1':            'cannon_1_b',
    'cannon_2':            'cannon_2_b',
    'cannon_3':            'cannon_3_b',
    'prow_crest':          'prow_crest_b',
    'cannon_ring_1':       'vfx_ring_1',
    'cannon_ring_2':       'vfx_ring_2',
    'cannon_ring_3':       'vfx_ring_3',
    'cannon_smoke_a':      'vfx_csmoke_1',
    'cannon_smoke_b':      'vfx_csmoke_2',
    'cannon_smoke_c':      'vfx_csmoke_3',
    'cannon_flash_1':      'vfx_flash_1',
    'cannon_flash_2':      'vfx_flash_2',
    'cannon_flash_3':      'vfx_flash_3',
    'debris_plank_1':      'vfx_debris_1',
    'debris_plank_2':      'vfx_debris_2',
    'debris_plank_3':      'vfx_debris_3',
    'debris_plank_4':      'vfx_debris_4',
    'water_foam_crest_a':  'foam_crest_a',
    'water_foam_base':     'water_foam_c',
    'bow_spray_a':         'vfx_bow_spray_a',
    'bow_spray_b':         'vfx_bow_spray_b',
    'water_foam_crest_b':  'foam_crest_b',
    'sink_splash_a':       'vfx_splash_a',
    'sink_splash_b':       'vfx_splash_b',
    'sink_splash_c':       'vfx_splash_c',
}

# Slots sharing one atlas image (slot -> (atlas_region_name, center_x, center_y))
SHARED_REGION = {
    'cannon_ring_1': ('cannon_ring', 392.0, 601.0),
    'cannon_ring_2': ('cannon_ring', 522.0, 604.5),
    'cannon_ring_3': ('cannon_ring', 680.0, 599.0),
}

ADDITIVE_SLOTS = {
    'stern_window_glow',
}

HIDDEN_AT_REST = {
    'smoke_funnel_a',
    'smoke_funnel_b',
    'smoke_funnel_c',
    'horn_wave_a',
    'horn_wave_b',
    'stun_sparks_a',
    'stun_sparks_b',
    'cannon_ring_1',
    'cannon_ring_2',
    'cannon_ring_3',
    'cannon_smoke_a',
    'cannon_smoke_b',
    'cannon_smoke_c',
    'cannon_flash_1',
    'cannon_flash_2',
    'cannon_flash_3',
    'debris_plank_1',
    'debris_plank_2',
    'debris_plank_3',
    'debris_plank_4',
    'bow_spray_a',
    'bow_spray_b',
    'sink_splash_a',
    'sink_splash_b',
    'sink_splash_c',
}

# Slots whose color/alpha timelines should always be emitted on die/revive/all clips cleanly
EXTRA_REST_SLOTS = {
    'water_keel_shadow',
    'water_foam_crest_a',
    'water_foam_crest_b',
    'stern_window_glow',
}

# All ship silhouette slots (used for staggered submergence fade in `die`: stern -> hull -> aft -> bow/fore!)
SHIP_SLOTS_STERN = ('stern_lantern', 'stern_window_glow')
SHIP_SLOTS_HULL  = ('hull_body', 'cannon_1', 'cannon_2', 'cannon_3', 'funnel_stack')
SHIP_SLOTS_AFT   = ('sail_aft_blue', 'mast_aft', 'sail_main_anchor', 'pulley_aft_rope', 'pulley_aft_wheel', 'pennant_aft')
SHIP_SLOTS_FORE  = ('prow_crest', 'bowsprit', 'mast_fore', 'sail_fore_blue', 'sail_jib_cream', 'pulley_fore_rope', 'pulley_fore_wheel', 'pennant_fore')
WATER_SLOTS      = ('water_keel_shadow', 'water_foam_base', 'water_foam_crest_a', 'water_foam_crest_b')

# Deformable mesh grid spacing (rigid slots default to compact 2-triangle quad!)
DEFORM_SPACING = {
    'sail_main_anchor': 24,
    'sail_aft_blue':    24,
    'sail_fore_blue':   26,
    'sail_jib_cream':   24,
    'pennant_aft':      14,
    'pennant_fore':     14,
    'water_foam_base':  36,
    'mast_aft':         40,
    'mast_fore':        40,
    'bowsprit':         36,
    'funnel_stack':     28,
}


# ─────────────────────────────────────────────────────────────────────────────
# Smooth Normalized Skinning Weight Fields
# ─────────────────────────────────────────────────────────────────────────────

def _norm(pairs: list[tuple[str, float]], thresh: float = 0.008) -> list[tuple[str, float]]:
    pairs = [(b, float(w)) for b, w in pairs if w > thresh]
    if not pairs:
        raise ValueError('Empty weight list!')
    # Keep top 4 influences for Spine GPU/CPU cleanliness
    pairs.sort(key=lambda kv: -kv[1])
    pairs = pairs[:4]
    s = sum(w for _, w in pairs)
    return [(b, w / s) for b, w in pairs]


def _smoothstep(x: float) -> float:
    x = max(0.0, min(1.0, x))
    return x * x * (3.0 - 2.0 * x)


def _hat3(u: float) -> tuple[float, float, float]:
    """Smooth partition-of-unity across 3 nodes at u = 0, 0.5, 1.0."""
    u = max(0.0, min(1.0, u))
    if u <= 0.5:
        t = _smoothstep(u * 2.0)
        return (1.0 - t, t, 0.0)
    t = _smoothstep((u - 0.5) * 2.0)
    return (0.0, 1.0 - t, t)


def _hat4(v: float) -> tuple[float, float, float, float]:
    """Smooth partition-of-unity across 4 rows at v = 0, 1/3, 2/3, 1.0."""
    v = max(0.0, min(1.0, v))
    if v <= 1.0 / 3.0:
        t = _smoothstep(v * 3.0)
        return (1.0 - t, t, 0.0, 0.0)
    if v <= 2.0 / 3.0:
        t = _smoothstep((v - 1.0 / 3.0) * 3.0)
        return (0.0, 1.0 - t, t, 0.0)
    t = _smoothstep((v - 2.0 / 3.0) * 3.0)
    return (0.0, 0.0, 1.0 - t, t)


def weights(sname: str, world_xy: np.ndarray) -> list[list[tuple[str, float]]]:
    """Compute per-vertex Spine skinning weights [(bone_name, weight), ...] in source pixel space."""
    out: list[list[tuple[str, float]]] = []

    if sname == 'sail_main_anchor':
        # 4-row x 3-col smooth bilinear partition-of-unity!
        # Row 0 (top yardarm edge) pinned 100% to mast_aft_top so canvas NEVER cracks off yardarm.
        # Rows 1, 2, 3 driven by smain_{1,2,3}{l,c,r} -> crisp crimson anchor billows convexly!
        for x, y in world_xy:
            y_top = 149.0 + (x - 344.0) * (182.0 - 149.0) / (580.0 - 344.0)
            y_bot = 456.0
            v = max(0.0, min(1.0, (y - y_top) / max(1.0, y_bot - y_top)))
            # Keep top 12px along yardarm tightly anchored
            v_eff = max(0.0, (v - 0.035) / 0.965)
            x_l = 350.0 + 34.0 * math.sin(v * math.pi * 0.72)
            x_r = 580.0 + 32.0 * math.sin(v * math.pi * 0.72)
            u = max(0.0, min(1.0, (x - x_l) / max(1.0, x_r - x_l)))
            r0, r1, r2, r3 = _hat4(v_eff)
            cl, cc, cr = _hat3(u)
            pairs = [('mast_aft_top', r0)]
            if r1 > 0:
                pairs += [('smain_1l', r1 * cl), ('smain_1c', r1 * cc), ('smain_1r', r1 * cr)]
            if r2 > 0:
                pairs += [('smain_2l', r2 * cl), ('smain_2c', r2 * cc), ('smain_2r', r2 * cr)]
            if r3 > 0:
                pairs += [('smain_3l', r3 * cl), ('smain_3c', r3 * cc), ('smain_3r', r3 * cr)]
            out.append(_norm(pairs))
        return out

    if sname == 'sail_aft_blue':
        # Top pinned to diagonal gaff spar (212, 120) -> (400, 256) on mast_aft_top!
        # Mid & bottom rows driven by saft_{mid,bot}_{l,r}.
        for x, y in world_xy:
            y_spar = 120.0 + (x - 212.0) * (256.0 - 120.0) / (400.0 - 212.0)
            y_bot = 352.0 + (x - 190.0) * (396.0 - 352.0) / (395.0 - 190.0)
            v = max(0.0, min(1.0, (y - y_spar) / max(30.0, y_bot - y_spar)))
            v_eff = max(0.0, (v - 0.06) / 0.94)
            u = _smoothstep((x - 208.0) / (378.0 - 208.0))
            r0, r1, r2 = _hat3(v_eff)
            pairs = [
                ('mast_aft_top', r0),
                ('saft_mid_l', r1 * (1.0 - u)),
                ('saft_mid_r', r1 * u),
                ('saft_bot_l', r2 * (1.0 - u)),
                ('saft_bot_r', r2 * u),
            ]
            out.append(_norm(pairs))
        return out

    if sname == 'sail_fore_blue':
        # Top pinned along horizontal fore yardarm (698, 200) -> (858, 218) + crow's nest stay (775, 176)!
        # For x > 858 (free billowing right leech), keep y_top horizontal at 218 so lower-right clew is NEVER pinned!
        for x, y in world_xy:
            if x <= 858.0:
                y_top = 200.0 + (x - 698.0) * (218.0 - 200.0) / (858.0 - 698.0)
            else:
                y_top = 218.0
            y_bot = 425.0
            v = max(0.0, min(1.0, (y - y_top) / max(35.0, y_bot - y_top)))
            # Keep upper stay tip & yardarm ridge tightly pinned
            if y < 216.0 and x < 855.0:
                v_eff = 0.0
            else:
                v_eff = max(0.0, (v - 0.04) / 0.96)
            x_r = 858.0 + (1065.0 - 858.0) * v
            u = max(0.0, min(1.0, (x - 712.0) / max(40.0, x_r - 712.0)))
            r0, r1, r2 = _hat3(v_eff)
            cl, cc, cr = _hat3(u)
            pairs = [('mast_fore_top', r0)]
            if r1 > 0:
                pairs += [('sfore_1l', r1 * cl), ('sfore_1c', r1 * cc), ('sfore_1r', r1 * cr)]
            if r2 > 0:
                pairs += [('sfore_2l', r2 * cl), ('sfore_2c', r2 * cc), ('sfore_2r', r2 * cr)]
            out.append(_norm(pairs))
        return out

    if sname == 'sail_jib_cream':
        # Forestay line runs straight from mast_fore_top (766, 76) -> bowsprit_tip (1172, 405)!
        # Smooth linear stay blend from t=0..1 keeps the narrow forestay rope 100% taut & inversion-free
        # even under extreme mast flex in stun_enter / die / revive, while wide belly & clew billow richly!
        ax, ay = 766.0, 76.0
        bx, by = 1172.0, 405.0
        vx_ab, vy_ab = bx - ax, by - ay
        len_ab = math.sqrt(vx_ab * vx_ab + vy_ab * vy_ab)
        len2 = len_ab * len_ab
        for x, y in world_xy:
            t_stay = max(0.0, min(1.0, ((x - ax) * vx_ab + (y - ay) * vy_ab) / len2))
            px_s = ax + t_stay * vx_ab
            py_s = ay + t_stay * vy_ab
            # Signed perpendicular distance BELOW-LEFT of forestay (positive inside triangular sail belly)
            perp = ((px_s - x) * vy_ab - (py_s - y) * vx_ab) / len_ab
            end_env = _smoothstep((t_stay - 0.18) / 0.24) * (1.0 - _smoothstep((t_stay - 0.78) / 0.16))
            belly = _smoothstep((perp - 16.0) / 56.0) * end_env
            stay_w = 1.0 - belly
            w_bowsprit = stay_w * t_stay
            w_mast = stay_w * (1.0 - t_stay)
            d_clew = math.hypot(x - 965.0, y - 358.0)
            w_cl = math.exp(-((d_clew / 78.0) ** 2))
            w_u = (1.0 - _smoothstep((t_stay - 0.36) / 0.34)) * (1.0 - 0.55 * w_cl)
            w_l = _smoothstep((t_stay - 0.36) / 0.34) * (1.0 - 0.55 * w_cl)
            # Keep at most 2 belly influences so (mast_fore_top, bowsprit_tip) are NEVER truncated by top-4!
            if d_clew < 82.0:
                belly_pairs = [('sjib_mid_l', w_l), ('sjib_clew', w_cl)]
            else:
                belly_pairs = [('sjib_mid_u', w_u), ('sjib_mid_l', w_l)]
            bs = max(1e-5, sum(wv for _, wv in belly_pairs))
            pairs = [
                ('mast_fore_top', w_mast),
                ('bowsprit_tip', w_bowsprit),
            ] + [(bn, belly * (wv / bs)) for bn, wv in belly_pairs]
            out.append(_norm(pairs))
        return out

    if sname == 'pennant_aft':
        # 3-bone chain whip flowing LEFT from masthead x=454 -> tip x=282
        for x, _ in world_xy:
            u = max(0.0, min(1.0, (454.0 - x) / (454.0 - 284.0)))
            w1, w2, w3 = _hat3(u)
            if x >= 446.0:
                out.append([('mast_aft_top', 1.0)])
            else:
                pin = 1.0 - _smoothstep((446.0 - x) / 14.0)
                out.append(_norm([
                    ('mast_aft_top', pin),
                    ('pennant_aft_1', (1.0 - pin) * w1),
                    ('pennant_aft_2', (1.0 - pin) * w2),
                    ('pennant_aft_3', (1.0 - pin) * w3),
                ]))
        return out

    if sname == 'pennant_fore':
        # 3-bone chain whip flowing LEFT from fore masthead x=766 -> tip x=640
        for x, _ in world_xy:
            u = max(0.0, min(1.0, (766.0 - x) / (766.0 - 640.0)))
            w1, w2, w3 = _hat3(u)
            if x >= 758.0:
                out.append([('mast_fore_top', 1.0)])
            else:
                pin = 1.0 - _smoothstep((758.0 - x) / 12.0)
                out.append(_norm([
                    ('mast_fore_top', pin),
                    ('pennant_fore_1', (1.0 - pin) * w1),
                    ('pennant_fore_2', (1.0 - pin) * w2),
                    ('pennant_fore_3', (1.0 - pin) * w3),
                ]))
        return out

    if sname == 'water_foam_base':
        # Gentle 3-bone horizontal/vertical lapping wake across x=22..954
        for x, _ in world_xy:
            u = max(0.0, min(1.0, (x - 40.0) / (920.0 - 40.0)))
            wl, wc, wr = _hat3(u)
            out.append(_norm([('water_foam_l', wl), ('water_foam_c', wc), ('water_foam_r', wr)]))
        return out

    if sname == 'mast_aft':
        # Smooth wooden mast flex: iron base collar & lower mast follow mast_aft_base,
        # upper mast + crow's nest + yardarm + diagonal gaff spar follow mast_aft_top rigidly!
        for x, y in world_xy:
            if x < 410.0 or y <= 230.0:
                t = 1.0
            else:
                t = _smoothstep((475.0 - y) / (475.0 - 230.0))
            out.append(_norm([('mast_aft_base', 1.0 - t), ('mast_aft_top', t)]))
        return out

    if sname == 'mast_fore':
        for x, y in world_xy:
            if y <= 250.0:
                t = 1.0
            else:
                t = _smoothstep((450.0 - y) / (450.0 - 250.0))
            out.append(_norm([('mast_fore_base', 1.0 - t), ('mast_fore_top', t)]))
        return out

    if sname == 'bowsprit':
        for x, _ in world_xy:
            t = _smoothstep((x - 995.0) / (1165.0 - 995.0))
            out.append(_norm([('bowsprit_base', 1.0 - t), ('bowsprit_tip', t)]))
        return out

    if sname == 'funnel_stack':
        for _, y in world_xy:
            t = _smoothstep((505.0 - y) / (505.0 - 418.0))
            out.append(_norm([('funnel_base', 1.0 - t), ('funnel_lip', t)]))
        return out

    # Default rigid single-bone attachment
    bn = SLOT_BONE[sname]
    return [[(bn, 1.0)] for _ in range(len(world_xy))]
