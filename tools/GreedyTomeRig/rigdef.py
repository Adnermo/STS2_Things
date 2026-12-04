"""49-Bone V2 2.5D Living Grimoire Spine 4.2 Skeleton & Flexible Skinning for ThingsGreedyTome (贪婪巨著).

V2 Architectural Upgrades (eliminating all stiff cardboard rotation/translation):
  1. Full 7-DOF Spine 4.2 (`rotate`, `translate`, `scale`, `shear`) on covers, gullet, spine, pages & tongue.
  2. 3-bone Peristaltic Gullet (`throat_deep -> throat_mid -> throat_front`) for real swallowing ripples & breathing.
  3. 2-zone Flexible Fang Arcs (`upper_teeth_front/side`, `lower_teeth_front/side`) for asymmetric gnashing & snarls.
  4. 4-bone S-Whip Living Oxblood Mimic Tongue (`tongue_0..3`) emerging over `lower_teeth` & beneath `upper_teeth`
     for hungry licking, card-lassoing in `devour_snap`, and limp death collapse (hidden cleanly at rest!).
  5. 3 Living Turning Inner Pages (`inner_page_1/2/3`, 3 bones each) hinged inside the right book spine crease
     for idle impatient page-riffles, angry bristling, flurry page-ripping, and Avaricious Index speed-reading!
  6. 3 Flexible 3-Bone Flying Razor Page-Blades (`blade_{1,2,3}` + `_hi/_lo`) for 3D bending & paper-flutter flight!
  7. 4-bone Pendulum Brass Clasp Chain & dual 3-bone Predator-Tail Crimson Bookmarks.
  8. Preserves exact `mouth_vfx` socket (`Visuals/MouthSocket`) & exact approved rest silhouette (`idle_loop(0)`).
"""
from __future__ import annotations

import numpy as np

NAME = 'greedy_tome'
ORIGIN = (500, 1070)
VIEW = dict(scale=0.36, W=540, H=440, ox=336, oy=456)

# Back-to-front draw order with genuine 3D interior depth layering!
ORDER = [
    'book_spine_back',
    'maw_throat',
    'lower_jaw_base',
    'inner_page_3',
    'inner_page_2',
    'inner_page_1',
    'lower_teeth',
    'maw_tongue',
    'ribbon_left',
    'ribbon_right',
    'upper_teeth',
    'upper_jaw_cover',
    'clasp_chain',
    'page_blade_1',
    'page_blade_2',
    'page_blade_3',
]

GLOW_OF = {
    'maw_glow': 'maw_throat',
}
GLOW_ALPHA = 0.78
GLOW_SCALE = 0.5

# Rest pose stays 100% faithful to the approved greedy_tome_hero_rgba.png!
HIDDEN_AT_REST = (
    'inner_page_1',
    'inner_page_2',
    'inner_page_3',
    'maw_tongue',
    'page_blade_1',
    'page_blade_2',
    'page_blade_3',
)

SPACING = {
    'book_spine_back': 20,
    'maw_throat': 24,
    'lower_jaw_base': 28,
    'inner_page_3': 18,
    'inner_page_2': 18,
    'inner_page_1': 18,
    'lower_teeth': 22,
    'maw_tongue': 14,
    'ribbon_left': 14,
    'ribbon_right': 14,
    'upper_teeth': 22,
    'upper_jaw_cover': 28,
    'clasp_chain': 12,
    'page_blade_1': 18,
    'page_blade_2': 18,
    'page_blade_3': 16,
}

# 49 Biomechanical Grimoire Bones: (name, parent, pos_px[, setup_world_rot_deg])
BONES = [
    ('root', None, ORIGIN),
    ('tome_body', 'root', (515, 560)),

    # Mouth VFX target socket right inside the dark fanged chasm (bound by Visuals/MouthSocket!)
    ('mouth_vfx', 'tome_body', (458, 520)),

    # Right-side book binding crease & 3-segment iron-banded leather spine (with swallow wave!)
    ('spine_hinge', 'tome_body', (816, 336)),
    ('spine_top', 'spine_hinge', (882, 168)),
    ('spine_mid', 'spine_hinge', (824, 424)),
    ('spine_bot', 'spine_hinge', (772, 650)),

    # 3-Bone Peristaltic Ribbed Crimson Gullet
    ('throat_deep',  'spine_hinge', (725, 442)),
    ('throat_mid',   'throat_deep', (582, 496)),
    ('throat_front', 'throat_mid',  (418, 520)),

    # Upper jaw cover + 2-zone flexing fangs + 4-bone pendulum brass clasp chain
    ('upper_jaw',         'spine_hinge', (820, 312)),
    ('upper_teeth_front', 'upper_jaw',   (422, 486)),
    ('upper_teeth_side',  'upper_jaw',   (668, 398)),
    ('clasp_base',        'upper_jaw',   (240, 404)),
    ('chain_0',           'clasp_base',  (236, 434)),
    ('chain_1',           'chain_0',     (234, 486)),
    ('chain_2',           'chain_1',     (228, 536)),

    # Lower jaw cover + 2-zone flexing fangs + dual 3-bone flowing crimson bookmark tails
    ('lower_jaw',         'spine_hinge', (812, 344)),
    ('lower_teeth_front', 'lower_jaw',   (418, 614)),
    ('lower_teeth_side',  'lower_jaw',   (646, 558)),

    ('ribbon_l_0', 'lower_jaw',  (304, 722)),
    ('ribbon_l_1', 'ribbon_l_0', (296, 796)),
    ('ribbon_l_2', 'ribbon_l_1', (292, 868)),

    ('ribbon_r_0', 'lower_jaw',  (452, 744)),
    ('ribbon_r_1', 'ribbon_r_0', (448, 822)),
    ('ribbon_r_2', 'ribbon_r_1', (446, 898)),

    # 4-Bone S-Whip Oxblood Mimic Tongue (anchored DEEP in right gullet crease x=748, lashing left over lower_teeth!)
    ('tongue_0', 'spine_hinge', (748, 522)),
    ('tongue_1', 'tongue_0',    (618, 528)),
    ('tongue_2', 'tongue_1',    (482, 536)),
    ('tongue_3', 'tongue_2',    (352, 514)),

    # 3 Living Turning Inner Pages hinged right inside the real right book spine crease (3 bones each!)
    ('ipage_1_0', 'spine_hinge', (770, 446)),
    ('ipage_1_1', 'ipage_1_0',   (670, 444)),
    ('ipage_1_2', 'ipage_1_1',   (572, 442)),

    ('ipage_2_0', 'spine_hinge', (776, 466)),
    ('ipage_2_1', 'ipage_2_0',   (676, 464)),
    ('ipage_2_2', 'ipage_2_1',   (578, 462)),

    ('ipage_3_0', 'spine_hinge', (782, 480)),
    ('ipage_3_1', 'ipage_3_0',   (684, 480)),
    ('ipage_3_2', 'ipage_3_1',   (588, 478)),

    # 3 Flexible 3-Bone Torn Parchment Page-Blade Projectiles (center-out spines -> 0 inversions!)
    ('blades_anchor', 'tome_body', (436, 514)),

    ('blade_1',    'blades_anchor', (432, 495)),
    ('blade_1_hi', 'blade_1',       (432, 425)),
    ('blade_1_lo', 'blade_1',       (432, 565)),

    ('blade_2',    'blades_anchor', (466, 517)),
    ('blade_2_hi', 'blade_2',       (416, 466)),
    ('blade_2_lo', 'blade_2',       (516, 568)),

    ('blade_3',    'blades_anchor', (412, 528)),
    ('blade_3_hi', 'blade_3',       (346, 502)),
    ('blade_3_lo', 'blade_3',       (478, 554)),
]

# Primary host bone & skin segment definitions
SKIN = {
    'book_spine_back': [
        ('spine_top', (892, 132), (848, 300)),
        ('spine_mid', (848, 300), (802, 510)),
        ('spine_bot', (802, 510), (754, 748)),
    ],
    'maw_throat': [
        ('throat_deep',  (760, 390), (675, 468)),
        ('throat_mid',   (640, 480), (520, 510)),
        ('throat_front', (475, 516), (340, 524)),
    ],
    'lower_jaw_base': [('lower_jaw', (812, 344), (360, 720))],
    'inner_page_3': [
        ('ipage_3_0', (784, 480), (710, 480)),
        ('ipage_3_1', (700, 480), (632, 479)),
        ('ipage_3_2', (622, 478), (560, 478)),
    ],
    'inner_page_2': [
        ('ipage_2_0', (778, 466), (702, 465)),
        ('ipage_2_1', (692, 464), (624, 463)),
        ('ipage_2_2', (614, 462), (548, 462)),
    ],
    'inner_page_1': [
        ('ipage_1_0', (772, 446), (696, 445)),
        ('ipage_1_1', (686, 444), (618, 443)),
        ('ipage_1_2', (608, 442), (542, 442)),
    ],
    'lower_teeth': [
        ('lower_teeth_front', (280, 588), (520, 626)),
        ('lower_teeth_side',  (560, 608), (748, 438)),
    ],
    'maw_tongue': [
        ('tongue_0', (752, 522), (650, 526)),
        ('tongue_1', (636, 528), (522, 534)),
        ('tongue_2', (506, 536), (400, 532)),
        ('tongue_3', (386, 526), (304, 496)),
    ],
    'ribbon_left': [
        ('lower_jaw',  (304, 708), (304, 720)),
        ('ribbon_l_0', (304, 722), (296, 796)),
        ('ribbon_l_1', (296, 796), (292, 868)),
        ('ribbon_l_2', (292, 868), (292, 934)),
    ],
    'ribbon_right': [
        ('lower_jaw',  (452, 730), (452, 742)),
        ('ribbon_r_0', (452, 744), (448, 822)),
        ('ribbon_r_1', (448, 822), (446, 898)),
        ('ribbon_r_2', (446, 898), (448, 968)),
    ],
    'upper_teeth': [
        ('upper_teeth_front', (290, 458), (540, 514)),
        ('upper_teeth_side',  (585, 480), (795, 290)),
    ],
    'upper_jaw_cover': [('upper_jaw', (820, 312), (320, 320))],
    'clasp_chain': [
        ('clasp_base', (240, 392), (240, 412)),
        ('chain_0',    (236, 416), (235, 474)),
        ('chain_1',    (234, 478), (230, 526)),
        ('chain_2',    (228, 528), (226, 558)),
    ],
    'page_blade_1': [('blade_1', (432, 495), (432, 410))],
    'page_blade_2': [('blade_2', (466, 517), (416, 466))],
    'page_blade_3': [('blade_3', (412, 528), (346, 502))],
}


def _seg_sq_dist(pts: np.ndarray, a, b) -> np.ndarray:
    a = np.asarray(a, float)
    b = np.asarray(b, float)
    ab = b - a
    denom = max(float(ab @ ab), 1e-6)
    u = np.clip(((pts - a) @ ab) / denom, 0.0, 1.0)
    diff = pts - (a + u[:, None] * ab)
    return np.sum(diff * diff, axis=1)


def _blend_segs(pts: np.ndarray, segs, sigmas):
    d2 = np.stack([_seg_sq_dist(pts, a, b) for _, a, b in segs], axis=1)
    sig = np.asarray(sigmas, float)[None, :]
    scaled = d2 / (sig * sig)
    scaled -= scaled.min(axis=1, keepdims=True)
    w = np.exp(-scaled)
    w /= np.maximum(w.sum(axis=1, keepdims=True), 1e-300)
    out = []
    for row in w:
        acc = {}
        for i, val in enumerate(row):
            if val > 0.006:
                bname = segs[i][0]
                acc[bname] = acc.get(bname, 0.0) + float(val)
        s = sum(acc.values())
        out.append([(k, v / s) for k, v in acc.items()])
    return out


def _blade_3bone_weights(pts: np.ndarray, b_mid: str, b_hi: str, b_lo: str, center, axis_vec, half_span: float):
    """Smooth C1 3-bone cardstock bending weight field along blade principal axis (zero inversions)."""
    c = np.asarray(center, float)
    ax = np.asarray(axis_vec, float)
    ax = ax / max(float(np.linalg.norm(ax)), 1e-6)
    proj = (pts - c) @ ax  # positive toward _hi, negative toward _lo
    out = []
    for s in proj:
        u = np.clip(abs(s) / half_span, 0.0, 1.0)
        end_w = float(u * u * (3.0 - 2.0 * u)) * 0.88
        mid_w = 1.0 - end_w
        if s >= 0.0:
            items = [(b_mid, mid_w), (b_hi, end_w)] if end_w > 0.006 else [(b_mid, 1.0)]
        else:
            items = [(b_mid, mid_w), (b_lo, end_w)] if end_w > 0.006 else [(b_mid, 1.0)]
        tot = sum(w for _, w in items)
        out.append([(k, w / tot) for k, w in items])
    return out


def weights(name: str, points):
    pts = np.asarray(points, float)

    # Hardcover lids stay structurally solid (2.5D perspective comes from bone shear/scale, not rubber mush!)
    if name == 'upper_jaw_cover':
        return [[('upper_jaw', 1.0)] for _ in range(len(pts))]
    if name == 'lower_jaw_base':
        return [[('lower_jaw', 1.0)] for _ in range(len(pts))]

    if name == 'book_spine_back':
        return _blend_segs(pts, SKIN['book_spine_back'], [105.0, 105.0, 105.0])

    if name == 'maw_throat':
        return _blend_segs(pts, SKIN['maw_throat'], [125.0, 130.0, 125.0])

    if name == 'upper_teeth':
        return _blend_segs(pts, SKIN['upper_teeth'], [155.0, 155.0])

    if name == 'lower_teeth':
        return _blend_segs(pts, SKIN['lower_teeth'], [155.0, 155.0])

    if name == 'maw_tongue':
        return _blend_segs(pts, SKIN['maw_tongue'], [74.0, 78.0, 78.0, 74.0])

    if name in ('inner_page_1', 'inner_page_2', 'inner_page_3'):
        return _blend_segs(pts, SKIN[name], [96.0, 98.0, 96.0])

    if name == 'clasp_chain':
        return _blend_segs(pts, SKIN['clasp_chain'], [22.0, 30.0, 30.0, 28.0])

    if name == 'ribbon_left':
        return _blend_segs(pts, SKIN['ribbon_left'], [20.0, 42.0, 44.0, 46.0])

    if name == 'ribbon_right':
        return _blend_segs(pts, SKIN['ribbon_right'], [20.0, 44.0, 46.0, 48.0])

    if name == 'page_blade_1':
        return _blade_3bone_weights(pts, 'blade_1', 'blade_1_hi', 'blade_1_lo', (432, 495), (0.0, -1.0), 118.0)

    if name == 'page_blade_2':
        return _blade_3bone_weights(pts, 'blade_2', 'blade_2_hi', 'blade_2_lo', (466, 517), (-1.0, -1.0), 108.0)

    if name == 'page_blade_3':
        return _blade_3bone_weights(pts, 'blade_3', 'blade_3_hi', 'blade_3_lo', (412, 528), (-1.0, -0.35), 110.0)

    raise KeyError(f'Unknown part {name}')
