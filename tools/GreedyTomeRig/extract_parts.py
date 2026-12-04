"""Anatomical 11+1 Layer Decomposition for ThingsGreedyTome (贪婪巨著).

All artwork is 100% real hand-painted ImageGen source archived under
`source_assets/monsters/greedy_tome/`:
  - `greedy_tome_hero_rgba.png` (1024x1024 clean hero tome)
  - `greedy_tome_extras_raw.jpg` (#00FF00 green screen sheet with 5 isolated parts:
      ribbed crimson inner gullet, 3 torn parchment page-blades, standalone 4-link brass chain)

Produces crisp, gap-free anatomical layers back-to-front (`ORDER`):
  1. `book_spine_back`  : heavy iron-banded leather spine along right hinge (extended inward behind pages)
  2. `maw_throat`       : deep ribbed crimson-burgundy inner gullet cavern (hero interior + ImageGen ribbed gullet)
  3. `lower_jaw_base`   : lower hardcover + fanned parchment stack + brass corners (ribbon overlap cleanly inpainted)
  4. `lower_teeth`      : lower curved jagged ivory fangs + dark crimson lower gums
  5. `ribbon_left`      : left hanging tattered crimson bookmark ribbon
  6. `ribbon_right`     : right hanging tattered crimson bookmark ribbon
  7. `upper_teeth`      : upper curved jagged ivory fangs + upper crimson gums (tucked under upper lip)
  8. `upper_jaw_cover`  : massive weathered oxblood-plum upper cover + brass corners + upper pages + clasp plate
                          (dangling chain cleanly removed/inpainted so standalone `clasp_chain` moves freely)
  9. `clasp_chain`      : standalone real ImageGen 4-link broken brass chain positioned at the clasp loop
 10. `page_blade_1`     : torn handwritten parchment page-blade 1 (rests hidden inside maw crease)
 11. `page_blade_2`     : curved torn parchment page-blade 2 with crimson ink blotch
 12. `page_blade_3`     : jagged narrow parchment shard 3
Plus additive glow layer:
 13. `maw_glow`         : smoldering crimson-amber inner hunger luminescence (`GLOW_OF = {'maw_glow': 'maw_throat'}`)
"""
from __future__ import annotations

import json
import math
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC_DIR = ROOT / 'source_assets/monsters/greedy_tome'
HERO_PATH = SRC_DIR / 'greedy_tome_hero_rgba.png'
EXTRAS_PATH = SRC_DIR / 'greedy_tome_extras_raw.jpg'

PARTS_DIR = HERE / 'parts'
OUT_DIR = HERE / 'out'
PARTS_DIR.mkdir(parents=True, exist_ok=True)
OUT_DIR.mkdir(parents=True, exist_ok=True)

ORDER = [
    'book_spine_back',
    'maw_throat',
    'lower_jaw_base',
    'lower_teeth',
    'ribbon_left',
    'ribbon_right',
    'upper_teeth',
    'upper_jaw_cover',
    'clasp_chain',
    'page_blade_1',
    'page_blade_2',
    'page_blade_3',
]


def poly_mask(h: int, w: int, pts) -> np.ndarray:
    m = np.zeros((h, w), np.uint8)
    cv2.fillPoly(m, [np.array(pts, np.int32)], 255)
    return m > 0


def keep_largest_cc(mask_bool: np.ndarray) -> np.ndarray:
    num, labels, stats, _ = cv2.connectedComponentsWithStats(mask_bool.astype(np.uint8), connectivity=8)
    if num <= 1:
        return mask_bool
    best = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    return labels == best


def remove_small_ccs(mask_bool: np.ndarray, min_area: int = 80) -> np.ndarray:
    num, labels, stats, _ = cv2.connectedComponentsWithStats(mask_bool.astype(np.uint8), connectivity=8)
    out = np.zeros_like(mask_bool)
    for i in range(1, num):
        if int(stats[i, cv2.CC_STAT_AREA]) >= min_area:
            out |= (labels == i)
    return out


def alpha_over(dst: np.ndarray, src: np.ndarray) -> np.ndarray:
    sa = src[..., 3:4].astype(np.float32) / 255.0
    da = dst[..., 3:4].astype(np.float32) / 255.0
    out_a = sa + da * (1.0 - sa)
    out_rgb = (
        src[..., :3].astype(np.float32) * sa
        + dst[..., :3].astype(np.float32) * da * (1.0 - sa)
    ) / np.maximum(out_a, 1e-6)
    res = np.zeros_like(dst)
    res[..., :3] = np.clip(out_rgb, 0, 255).astype(np.uint8)
    res[..., 3:4] = np.clip(out_a * 255.0, 0, 255).astype(np.uint8)
    return res


def matte_green_screen(rgb_u8: np.ndarray, lo: float = 22.0, hi: float = 76.0, decon_px: int = 3) -> np.ndarray:
    """Clean #00FF00 chroma-key matting with 3px inward foreground color decontamination (zero green fringe!)."""
    rgb = rgb_u8.astype(np.float32)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    rb_max = np.maximum(r, b)
    g_dom = g - rb_max

    alpha = np.clip(1.0 - (g_dom - lo) / max(hi - lo, 1.0), 0.0, 1.0)
    alpha[g_dom > hi] = 0.0
    alpha[alpha < 0.04] = 0.0

    # Despill green channel wherever green exceeds max(R, B)
    clean_rgb = rgb.copy()
    spill = g > rb_max
    clean_rgb[spill, 1] = rb_max[spill] * 0.96 + g[spill] * 0.04

    # 3px inward foreground color decontamination: propagate deep interior colors outward onto edge pixels
    interior = (alpha > 0.96) & (g_dom < lo * 0.65)
    k3 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3))
    eroded = cv2.erode(interior.astype(np.uint8), k3, iterations=1) > 0
    if eroded.any():
        known = eroded.copy()
        col = clean_rgb.copy()
        for _ in range(decon_px + 3):
            dil = cv2.dilate(known.astype(np.uint8), k3) > 0
            s = cv2.blur(col * known[..., None].astype(np.float32), (3, 3))
            c = cv2.blur(known.astype(np.float32), (3, 3))
            new = dil & (~known)
            if not new.any():
                break
            col[new] = s[new] / np.maximum(c[new, None], 1e-6)
            known = dil
        edge_band = (alpha > 0.0) & (~eroded)
        clean_rgb[edge_band] = col[edge_band]

    out = np.zeros((*rgb_u8.shape[:2], 4), dtype=np.uint8)
    out[..., :3] = np.clip(clean_rgb, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    return out


def extract_extras_sheet(path: Path) -> dict[str, np.ndarray]:
    """Chroma-extract all 5 hand-painted parts from greedy_tome_extras_raw.jpg."""
    raw = np.asarray(Image.open(path).convert('RGB'))
    rgba = matte_green_screen(raw, lo=20.0, hi=72.0, decon_px=3)
    fg = (rgba[..., 3] > 30).astype(np.uint8)
    num, labels, stats, cent = cv2.connectedComponentsWithStats(fg, connectivity=8)

    comps = []
    for i in range(1, num):
        area = int(stats[i, cv2.CC_STAT_AREA])
        if area > 4000:
            x0, y0, w, h = (
                int(stats[i, cv2.CC_STAT_LEFT]),
                int(stats[i, cv2.CC_STAT_TOP]),
                int(stats[i, cv2.CC_STAT_WIDTH]),
                int(stats[i, cv2.CC_STAT_HEIGHT]),
            )
            comps.append((x0, y0, w, h, float(cent[i][0]), float(cent[i][1]), i))

    assert len(comps) == 5, f'Expected 5 isolated parts in extras sheet, found {len(comps)}'

    # Classify deterministically by centroid quadrant
    result = {}
    for x0, y0, w, h, cx, cy, cid in comps:
        pad = 4
        rx0, ry0 = max(0, x0 - pad), max(0, y0 - pad)
        rx1, ry1 = min(raw.shape[1], x0 + w + pad), min(raw.shape[0], y0 + h + pad)
        crop = rgba[ry0:ry1, rx0:rx1].copy()
        cc_m = cv2.dilate((labels[ry0:ry1, rx0:rx1] == cid).astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
        crop[~cc_m] = 0
        if cy < 520 and cx < 540:
            key = 'gullet_patch'
        elif cy < 520 and cx >= 540:
            key = 'page_blade_1'
        elif cy >= 520 and cx < 400:
            key = 'page_blade_2'
        elif cy >= 520 and cx < 740:
            key = 'page_blade_3'
        else:
            key = 'clasp_chain'
        result[key] = crop
        print(f'  extra[{key:14s}]: crop={crop.shape[1]}x{crop.shape[0]} opaque={int((crop[...,3]>20).sum())}')

    assert len(result) == 5, f'Duplicate extra classification: {list(result.keys())}'
    return result


def place_rgba(canvas: np.ndarray, patch: np.ndarray, cx: float, cy: float,
               scale_x: float = 1.0, scale_y: float = 1.0, angle_deg: float = 0.0) -> np.ndarray:
    """Place an RGBA patch onto a canvas centered at (cx, cy) with scale & rotation."""
    H, W = canvas.shape[:2]
    ph, pw = patch.shape[:2]
    nw = max(4, int(round(pw * scale_x)))
    nh = max(4, int(round(ph * scale_y)))
    interp = cv2.INTER_AREA if (scale_x < 1.0 or scale_y < 1.0) else cv2.INTER_LINEAR
    resized = cv2.resize(patch, (nw, nh), interpolation=interp)

    # Rotate around center and translate to (cx, cy)
    M = cv2.getRotationMatrix2D((nw * 0.5, nh * 0.5), angle_deg, 1.0)
    M[0, 2] += cx - nw * 0.5
    M[1, 2] += cy - nh * 0.5
    warped = cv2.warpAffine(
        resized, M, (W, H),
        flags=cv2.INTER_LINEAR,
        borderMode=cv2.BORDER_CONSTANT,
        borderValue=(0, 0, 0, 0),
    )
    warped[warped[..., 3] < 6] = 0
    return alpha_over(canvas, warped)


def feather_edge_inside(layer: np.ndarray, mask_region: np.ndarray, px: float = 3.0):
    """Softly feather alpha along the inner edge of mask_region."""
    dist = cv2.distanceTransform(mask_region.astype(np.uint8), cv2.DIST_L2, 3)
    band = mask_region & (dist < px) & (layer[..., 3] > 0)
    layer[band, 3] = np.clip(layer[band, 3].astype(np.float32) * (dist[band] / px), 0, 255).astype(np.uint8)


def main():
    src = np.asarray(Image.open(HERO_PATH).convert('RGBA'))
    H, W = src.shape[:2]
    al = src[..., 3] > 14
    rgb = src[..., :3].astype(np.float32)
    R, G, B = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    lum = 0.299 * R + 0.587 * G + 0.114 * B

    extras = extract_extras_sheet(EXTRAS_PATH)

    # ------------------------------------------------------------------
    # 1. book_spine_back: heavy iron-banded leather spine along right edge
    # ------------------------------------------------------------------
    # Left border follows the exact crease where the page block meets the leather spine
    spine_poly = [
        (884, 118), (940, 162), (960, 224), (924, 344), (874, 514),
        (812, 710), (792, 766), (736, 766), (722, 718), (754, 598),
        (792, 464), (830, 330), (864, 208), (874, 134),
    ]
    m_spine = keep_largest_cc(al & poly_mask(H, W, spine_poly))
    book_spine_back = np.zeros_like(src)
    book_spine_back[m_spine] = src[m_spine]

    # Extend pure dark leather spine shadow ~48px leftward behind the page block
    # Sample strictly from dark spine pixels (exclude any bright yellowed page fringe!)
    spine_inner = cv2.erode(m_spine.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
    is_bright_page = (R > 125) & (G > 106) & (B > 68)
    spine_seed = spine_inner & (~is_bright_page)
    spine_ext = np.zeros_like(src)
    spine_ext[spine_seed] = src[spine_seed]
    for dx in range(1, 52):
        fade = 1.0 - max(0.0, (dx - 34) / 18.0)
        shifted = np.roll(spine_ext, -1, axis=1)
        fill = (spine_ext[..., 3] < 20) & (shifted[..., 3] > 40)
        if not fill.any():
            break
        px = shifted[fill].astype(np.float32)
        px[:, :3] *= 0.972
        px[:, 3] = np.clip(px[:, 3] * fade, 0, 255)
        spine_ext[fill] = np.clip(px, 0, 255).astype(np.uint8)
    # Composite visible spine OVER the darkened leftward extension
    book_spine_back = alpha_over(spine_ext, book_spine_back)

    # ------------------------------------------------------------------
    # 2. ribbon_left & ribbon_right: independent hanging crimson bookmarks (100% pure crimson, ZERO parchment!)
    # ------------------------------------------------------------------
    is_ribbon_red = (R - G > 18) & (R - B > 14) & (G < 92) & (B < 90)

    def extract_clean_ribbon(poly_pts, y_solid_below: int):
        m_box = al & poly_mask(H, W, poly_pts)
        # In the top crease zone (y < y_solid_below), keep ONLY solid crimson ribbon pixels (morph-opened to drop 2px page shadow hairs)
        m_top_crimson = m_box & (np.arange(H)[:, None] < y_solid_below) & is_ribbon_red
        m_top_crimson = cv2.morphologyEx(
            m_top_crimson.astype(np.uint8) * 255,
            cv2.MORPH_OPEN,
            cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5)),
        ) > 0
        m_top_outline = (
            cv2.dilate(m_top_crimson.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5))) > 0
        ) & m_box & (np.arange(H)[:, None] < y_solid_below) & (lum < 76)
        m_bot = m_box & (np.arange(H)[:, None] >= y_solid_below)
        m_rib = keep_largest_cc(m_bot | m_top_crimson | m_top_outline)
        layer = np.zeros_like(src)
        layer[m_rib] = src[m_rib]
        return m_rib, layer

    ribbon_l_poly = [
        (280, 708), (350, 722), (336, 760), (338, 860), (336, 938),
        (250, 938), (254, 770), (262, 734), (270, 718),
    ]
    m_rib_l, ribbon_left = extract_clean_ribbon(ribbon_l_poly, y_solid_below=762)

    ribbon_r_poly = [
        (424, 730), (502, 744), (488, 780), (496, 880), (494, 976),
        (398, 976), (402, 814), (404, 756), (414, 738),
    ]
    m_rib_r, ribbon_right = extract_clean_ribbon(ribbon_r_poly, y_solid_below=784)

    # ------------------------------------------------------------------
    # 3. Jaw & Mouth Anatomical Polygons
    # ------------------------------------------------------------------
    # Exact upper lip polyline (bottom edge of upper parchment stack, just ABOVE upper gums)
    upper_lip_pts = [
        (110, 444), (174, 434), (218, 432), (248, 424), (274, 424), (318, 434),
        (382, 444), (446, 456), (510, 466), (572, 480), (618, 502),
        (652, 464), (696, 412), (746, 352), (804, 286), (860, 224),
        (878, 174), (888, 124),
    ]
    # Upper hardcover + upper pages region (everything ABOVE upper_lip_pts, excluding right spine)
    upper_cover_poly = [
        (50, 60), (900, 60), (886, 124),
    ] + list(reversed(upper_lip_pts[:-1])) + [(50, 444)]

    # Exact mouth-split polyline threading RIGHT THROUGH THE DARK CRIMSON THROAT GAP
    # between EVERY upper fang tip and EVERY lower fang tip!
    mouth_split_pts = [
        (252, 486),
        (266, 486),   # cleanly below Upper F1 (272,472) and above Lower F1 (264,536) & Lower F2 (286,498)
        (294, 490),   # just above Lower F2 tip (286,498) and left of Upper F2 (312,506)
        (312, 534),   # threads cleanly right of Lower F2 body and left of Upper F2 tip (334,540)
        (334, 544),   # right under Upper F2 tip (334,540)
        (340, 520),   # threads between Upper F2 right edge and Lower F3 tip (346,542)
        (366, 526),   # below Upper F4 (364,508), above Lower F3/F4
        (414, 534),   # wide open throat gap!
        (448, 532),   # below Upper F7 (448,522), left of Lower F7 (468,534)
        (466, 520),   # arches cleanly ABOVE Lower F7 tip (468,534) and left of Upper F8!
        (482, 546),   # descends between Lower F7 (468,534) and Huge Upper F8 (504,578)
        (504, 586),   # cleanly UNDER Huge Upper F8 tip (504,578)!
        (522, 556),   # rises between Upper F8 right edge and Lower F8 tip (538,566)
        (542, 544),   # below Upper F9 (532,528), above Lower F8 (538,566)
        (562, 550),   # below Upper F10 (556,540), left of Lower F9 (582,560)
        (602, 536),   # cleanly above Lower F9/F10, below Upper right lip
        (648, 514),   # below Upper F11 (656,502), above Lower F11 (646,540)
        (676, 498),   # below Upper F12 (680,486), above Lower F12 (668,514)
        (710, 456),   # below Upper F13 (718,438), above Lower F13 (706,488)
        (742, 424),   # below Upper F14 (744,412), above Lower F14 (734,444)
        (766, 386),   # between Upper F15 (766,382) and Lower F15 (766,392)
        (798, 336),
        (816, 306),
    ]

    # Exact lower gum outer rim (where dark crimson lower gums meet the flat yellowed lower parchment surface)
    lower_gum_rim_pts = [
        (250, 566), (254, 594), (296, 608), (344, 616), (392, 626),
        (444, 636), (496, 646), (552, 654), (602, 650), (636, 622),
        (672, 582), (710, 530), (748, 472), (784, 408), (812, 344),
        (828, 306),
    ]

    # Classify deep gullet interior (dark burgundy-black) vs ivory fangs & fleshy crimson gums
    is_dark_gullet = (lum < 54) & (R < 86) & (G < 34) & (B < 38)

    # ------------------------------------------------------------------
    # 4. upper_jaw_cover (preserves full left page corner; removes ONLY dangling chain below + rim overlap!)
    # ------------------------------------------------------------------
    m_upper_cov = al & poly_mask(H, W, upper_cover_poly) & (~m_spine)
    # Exclude ONLY hanging chain links strictly below the sloped left page bottom edge!
    m_chain_below = poly_mask(H, W, [
        (194, 434), (222, 432), (248, 424), (266, 424), (266, 570), (194, 570)
    ])
    # Narrow chain-link overlap crossing the parchment rim just left/below the clasp keyhole
    m_chain_rim_overlap = poly_mask(H, W, [
        (218, 402), (246, 396), (252, 412), (244, 426), (218, 430)
    ])
    m_upper_cov = keep_largest_cc(m_upper_cov & (~m_chain_below))

    upper_jaw_cover = np.zeros_like(src)
    upper_jaw_cover[m_upper_cov] = src[m_upper_cov]

    # Cleanly inpaint ONLY the narrow chain-link overlap on the left parchment rim using surrounding page lines
    inpaint_chain_m = (m_chain_rim_overlap & m_upper_cov).astype(np.uint8) * 255
    if inpaint_chain_m.any():
        inpaint_chain_m = cv2.dilate(inpaint_chain_m, np.ones((3, 3), np.uint8)) & (m_upper_cov.astype(np.uint8) * 255)
        repaired_rgb = cv2.inpaint(upper_jaw_cover[..., :3], inpaint_chain_m, 7, cv2.INPAINT_TELEA)
        upper_jaw_cover[inpaint_chain_m > 0, :3] = repaired_rgb[inpaint_chain_m > 0]

    # ------------------------------------------------------------------
    # 5. upper_teeth (upper ivory fangs + upper crimson gums; starts strictly at x=254, ZERO stray left flakes!)
    # ------------------------------------------------------------------
    upper_lip_teeth_span = [p for p in upper_lip_pts if 252 <= p[0] <= 816]
    upper_lip_tuck = [(x, y - 6) for x, y in upper_lip_teeth_span]
    upper_teeth_band = poly_mask(H, W, upper_lip_tuck + list(reversed(mouth_split_pts)))

    m_ut_non_gullet = al & upper_teeth_band & (~is_dark_gullet) & (~m_spine) & (~m_chain_below)
    ut_contour_halo = cv2.dilate(m_ut_non_gullet.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5))) > 0
    m_upper_teeth = remove_small_ccs(
        al & upper_teeth_band & (m_ut_non_gullet | (ut_contour_halo & is_dark_gullet)) & (~m_spine) & (~m_chain_below),
        min_area=90,
    )
    upper_teeth = np.zeros_like(src)
    upper_teeth[m_upper_teeth] = src[m_upper_teeth]

    # Extend upper gum root ~18px upward behind upper_jaw_cover so slight teeth flex NEVER reveals a seam
    upper_gum_strip = poly_mask(
        H, W,
        [(x, y - 20) for x, y in upper_lip_teeth_span] + list(reversed(upper_lip_teeth_span)),
    )
    gum_col = np.array([104, 46, 54, 255], dtype=np.uint8)
    fill_gum = upper_gum_strip & (upper_teeth[..., 3] < 20) & (upper_jaw_cover[..., 3] > 20)
    upper_teeth[fill_gum] = gum_col

    # ------------------------------------------------------------------
    # 6. lower_teeth (lower ivory fangs + lower crimson gums; ends cleanly at x<=812, ZERO stray top-right sliver!)
    # ------------------------------------------------------------------
    lower_teeth_band = poly_mask(H, W, mouth_split_pts + list(reversed(lower_gum_rim_pts)))
    m_lt_non_gullet = al & lower_teeth_band & (~is_dark_gullet) & (~m_spine) & (~m_chain_below)
    lt_contour_halo = cv2.dilate(m_lt_non_gullet.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5))) > 0
    m_lower_teeth = remove_small_ccs(
        al & lower_teeth_band & (m_lt_non_gullet | (lt_contour_halo & is_dark_gullet)) & (~m_spine) & (~m_chain_below),
        min_area=90,
    )
    lower_teeth = np.zeros_like(src)
    lower_teeth[m_lower_teeth] = src[m_lower_teeth]

    # ------------------------------------------------------------------
    # 7. lower_jaw_base (lower pages + lower cover + brass corners; ZERO spine notch, clean ribbon inpaint!)
    # ------------------------------------------------------------------
    # Stop top border right at lower_gum_rim_pts (plus tiny 4px parchment-only tuck) so NO duplicate gum line shows!
    lower_gum_tuck = [(x, y - 4) for x, y in lower_gum_rim_pts]
    lower_base_poly = (
        [(130, 560)] + lower_gum_tuck + [(852, 240), (856, 360), (770, 740), (760, 880), (130, 880)]
    )
    # Keep lower-right brass corner completely intact (only exclude spine where spine is clearly right of lower pages)
    m_spine_cut = m_spine & poly_mask(H, W, [
        (868, 120), (960, 120), (960, 770), (750, 770), (748, 690), (792, 490), (836, 320),
    ])
    m_lower_base_raw = al & poly_mask(H, W, lower_base_poly) & (~m_spine_cut) & (~m_chain_below)

    # Identify hanging ribbon parts below the lower hardcover bottom edge vs overlap ON the lower cover
    lower_cover_bottom_poly = [
        (150, 560), (850, 240), (760, 864), (710, 864), (600, 842),
        (500, 822), (390, 800), (260, 774), (164, 756),
    ]
    m_on_lower_cover = poly_mask(H, W, lower_cover_bottom_poly)
    m_ribbons_hanging = (m_rib_l | m_rib_r) & (~m_on_lower_cover)
    m_lower_base = keep_largest_cc(m_lower_base_raw & (~m_ribbons_hanging))

    lower_jaw_base = np.zeros_like(src)
    lower_jaw_base[m_lower_base] = src[m_lower_base]

    # Cleanly inpaint ONLY the two narrow strips where the ribbons cross the lower page rim & hardcover edge!
    m_rib_overlap = (m_rib_l | m_rib_r) & m_lower_base
    if m_rib_overlap.any():
        inpaint_rib_m = cv2.dilate(m_rib_overlap.astype(np.uint8) * 255, np.ones((5, 5), np.uint8)) & (m_lower_base.astype(np.uint8) * 255)
        repaired_ns = cv2.inpaint(lower_jaw_base[..., :3], inpaint_rib_m, 9, cv2.INPAINT_NS)
        repaired_h = lower_jaw_base[..., :3].copy().astype(np.float32)
        for y in range(695, 840):
            row_m = inpaint_rib_m[y] > 0
            if not row_m.any():
                continue
            xs_run = np.where(row_m)[0]
            splits = np.where(np.diff(xs_run) > 1)[0] + 1
            for run in np.split(xs_run, splits):
                lx = max(0, run[0] - 4)
                rx = min(W - 1, run[-1] + 4)
                if m_lower_base[y, lx] and m_lower_base[y, rx]:
                    cL = lower_jaw_base[y, lx, :3].astype(np.float32)
                    cR = lower_jaw_base[y, rx, :3].astype(np.float32)
                    u = (run - lx) / max(float(rx - lx), 1.0)
                    repaired_h[y, run] = cL[None, :] * (1.0 - u[:, None]) + cR[None, :] * u[:, None]
                else:
                    repaired_h[y, run] = repaired_ns[y, run]
        blend = 0.72 * repaired_h + 0.28 * repaired_ns.astype(np.float32)
        lower_jaw_base[inpaint_rib_m > 0, :3] = np.clip(blend[inpaint_rib_m > 0], 0, 255).astype(np.uint8)

    # ------------------------------------------------------------------
    # 8. maw_throat (100% clean continuous ImageGen ribbed dark crimson gullet — ZERO tooth ghosting!)
    # ------------------------------------------------------------------
    # Generously extends upward behind upper_jaw_cover & right into spine so wide open (+22 deg) NEVER
    # reveals a gap, while left boundary curves gently inward behind the far-left fang row with a soft
    # 16px shadow feather so no hard vertical wall ever peeks left of the leftmost fangs!
    maw_poly = [
        (292, 368), (446, 384), (622, 418), (754, 294), (866, 178),
        (884, 226), (812, 408), (712, 560), (618, 672), (446, 662),
        (296, 608), (284, 512),
    ]
    m_maw_env = poly_mask(H, W, maw_poly)
    maw_throat = np.zeros((H, W, 4), dtype=np.uint8)

    # Place real ImageGen ribbed dark crimson-burgundy gullet patch cleanly across the full cavern
    gullet = extras['gullet_patch']
    gullet_toned = gullet.copy()
    gf = gullet_toned[..., :3].astype(np.float32)
    gf[..., 0] *= 0.86
    gf[..., 1] *= 0.72
    gf[..., 2] *= 0.78
    gullet_toned[..., :3] = np.clip(gf, 0, 255).astype(np.uint8)

    # Stretch slightly along mouth axis so ribbed organic folds span the full mouth depth seamlessly
    maw_throat = place_rgba(maw_throat, gullet_toned, cx=566, cy=470, scale_x=1.48, scale_y=1.18, angle_deg=22.0)

    # Fill any tiny unreached far-right corners of m_maw_env using deep gullet shadow sampled directly from the patch
    deep_col = np.percentile(gullet_toned[gullet_toned[..., 3] > 200, :3], 10, axis=0).astype(np.uint8)
    maw_fill = m_maw_env & (maw_throat[..., 3] < 245)
    maw_throat[maw_fill, :3] = deep_col
    maw_throat[maw_fill, 3] = 255
    maw_throat[~m_maw_env] = 0

    # Natural interior depth vignette (rich ribbed mid-throat, deep dark shadow toward spine & outer lip rim)
    yy_m, xx_m = np.mgrid[:H, :W].astype(np.float32)
    depth_shade = 0.64 + 0.36 * np.exp(-(((xx_m - 480.0) / 210.0) ** 2 + ((yy_m - 520.0) / 145.0) ** 2))
    maw_throat[m_maw_env, :3] = np.clip(
        maw_throat[m_maw_env, :3].astype(np.float32) * depth_shade[m_maw_env, None], 0, 255
    ).astype(np.uint8)
    feather_edge_inside(maw_throat, m_maw_env, px=5.0)
    # Soft 20px alpha feather strictly on the left edge (x < 318) so left cavity rim fades cleanly behind fangs
    left_fade = np.clip((xx_m - 286.0) / 26.0, 0.0, 1.0)
    left_band = m_maw_env & (xx_m < 318.0)
    maw_throat[left_band, 3] = np.clip(
        maw_throat[left_band, 3].astype(np.float32) * left_fade[left_band], 0, 255
    ).astype(np.uint8)

    # ------------------------------------------------------------------
    # 9. clasp_chain (Real ImageGen standalone 4-link broken tarnished brass chain!)
    # ------------------------------------------------------------------
    # Top ring hooked dead-center onto the brass clasp loop at (240, 404)
    chain_patch = extras['clasp_chain']
    ch_h, ch_w = chain_patch.shape[:2]
    target_ch_h = 172.0
    sc_ch = target_ch_h / float(ch_h)
    ch_toned = chain_patch.copy()
    cf = ch_toned[..., :3].astype(np.float32)
    cf[..., 0] *= 0.96
    cf[..., 1] *= 0.94
    cf[..., 2] *= 0.92
    ch_toned[..., :3] = np.clip(cf, 0, 255).astype(np.uint8)
    clasp_chain = np.zeros((H, W, 4), dtype=np.uint8)
    clasp_chain = place_rgba(clasp_chain, ch_toned, cx=236.0, cy=468.0, scale_x=sc_ch * 1.04, scale_y=sc_ch, angle_deg=-3.0)

    # ------------------------------------------------------------------
    # 10. page_blade_1, page_blade_2, page_blade_3 (Real ImageGen torn parchment pages!)
    # ------------------------------------------------------------------
    # Placed at rest tucked inside/near the mouth crease (alpha=0 in idle_loop; burst out in flurry/cast/devour_snap!)
    page_blade_1 = np.zeros((H, W, 4), dtype=np.uint8)
    pb1 = extras['page_blade_1']
    page_blade_1 = place_rgba(page_blade_1, pb1, cx=428.0, cy=496.0, scale_x=0.52, scale_y=0.52, angle_deg=14.0)

    page_blade_2 = np.zeros((H, W, 4), dtype=np.uint8)
    pb2 = extras['page_blade_2']
    page_blade_2 = place_rgba(page_blade_2, pb2, cx=466.0, cy=520.0, scale_x=0.50, scale_y=0.50, angle_deg=-10.0)

    page_blade_3 = np.zeros((H, W, 4), dtype=np.uint8)
    pb3 = extras['page_blade_3']
    page_blade_3 = place_rgba(page_blade_3, pb3, cx=412.0, cy=528.0, scale_x=0.52, scale_y=0.52, angle_deg=24.0)

    # ------------------------------------------------------------------
    # 11. Save all 12 base parts + additive maw_glow + meta.json
    # ------------------------------------------------------------------
    parts = {
        'book_spine_back': book_spine_back,
        'maw_throat': maw_throat,
        'lower_jaw_base': lower_jaw_base,
        'lower_teeth': lower_teeth,
        'ribbon_left': ribbon_left,
        'ribbon_right': ribbon_right,
        'upper_teeth': upper_teeth,
        'upper_jaw_cover': upper_jaw_cover,
        'clasp_chain': clasp_chain,
        'page_blade_1': page_blade_1,
        'page_blade_2': page_blade_2,
        'page_blade_3': page_blade_3,
    }

    for old_png in PARTS_DIR.glob('*.png'):
        if old_png.stem not in parts and old_png.stem != 'maw_glow':
            old_png.unlink()

    meta = {}
    for name in ORDER:
        img = parts[name]
        ys, xs = np.where(img[..., 3] > 6)
        assert len(xs) > 0, f'Part {name} is empty!'
        pad = 4
        x0 = max(0, int(xs.min()) - pad)
        y0 = max(0, int(ys.min()) - pad)
        x1 = min(W, int(xs.max()) + pad + 1)
        y1 = min(H, int(ys.max()) + pad + 1)
        crop = img[y0:y1, x0:x1]
        Image.fromarray(crop).save(PARTS_DIR / f'{name}.png')
        meta[name] = {'x': x0, 'y': y0, 'w': x1 - x0, 'h': y1 - y0}
        print(f'  {name:18s}: x={x0:4d} y={y0:4d} w={x1-x0:4d} h={y1-y0:4d} opaque={int((crop[...,3]>20).sum())}')

    # Additive crimson-amber inner hunger luminescence (`maw_glow`, matched to `maw_throat` bbox!)
    mt_m = meta['maw_throat']
    sub_mt = maw_throat[mt_m['y']:mt_m['y'] + mt_m['h'], mt_m['x']:mt_m['x'] + mt_m['w']]
    mh, mw = sub_mt.shape[:2]
    a_mt = (sub_mt[..., 3].astype(np.float32) / 255.0)
    # Erode inward so glow stays deep inside the gullet cavern and never leaks past cover rims
    inner_m = cv2.erode((a_mt > 0.5).astype(np.float32), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (31, 31)))
    inner_blur = cv2.GaussianBlur(inner_m, (0, 0), 22.0)

    # Radial hot core centered right inside the dark throat chasm (~(490, 515) in full canvas)
    yy, xx = np.mgrid[:mh, :mw].astype(np.float32)
    gx = 486.0 - mt_m['x']
    gy = 516.0 - mt_m['y']
    ang = math.radians(-18.0)
    ca, sa = math.cos(ang), math.sin(ang)
    du = (xx - gx) * ca + (yy - gy) * sa
    dv = -(xx - gx) * sa + (yy - gy) * ca
    rad_core = np.exp(-((du / 155.0) ** 2 + (dv / 72.0) ** 2))
    rad_wide = np.exp(-((du / 245.0) ** 2 + (dv / 115.0) ** 2))

    glow_a = np.clip((0.62 * rad_core + 0.36 * rad_wide) * inner_blur * a_mt, 0.0, 1.0)
    # Subtle dark blood-crimson outer sheen -> smoldering burnished amber hunger core (preserves ribbed gullet detail!)
    col_crimson = np.array([168.0, 22.0, 24.0], np.float32)
    col_amber = np.array([232.0, 114.0, 38.0], np.float32)
    mix = np.clip(rad_core * 0.78, 0.0, 1.0)[..., None]
    glow_rgb = col_crimson * (1.0 - mix) + col_amber * mix

    maw_glow = np.zeros_like(sub_mt)
    maw_glow[..., :3] = np.clip(glow_rgb, 0, 255).astype(np.uint8)
    maw_glow[..., 3] = np.clip(glow_a * 255.0, 0, 255).astype(np.uint8)
    Image.fromarray(maw_glow).save(PARTS_DIR / 'maw_glow.png')
    meta['maw_glow'] = dict(mt_m)

    (PARTS_DIR / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Saved {len(meta)} parts + meta.json -> {PARTS_DIR}')

    # ------------------------------------------------------------------
    # 12. Visual verification sheets: (A) Individual parts grid, (B) Original vs Reassembled
    # ------------------------------------------------------------------
    tiles = []
    bg_dark = np.array([34, 38, 48], np.uint8)
    for name in ORDER + ['maw_glow']:
        tile = np.full((260, 260, 3), bg_dark, np.uint8)
        im = np.asarray(Image.open(PARTS_DIR / f'{name}.png').convert('RGBA'))
        ih, iw = im.shape[:2]
        sc = min(228.0 / max(iw, 1), 216.0 / max(ih, 1))
        nw, nh = max(1, int(round(iw * sc))), max(1, int(round(ih * sc)))
        rs = cv2.resize(im, (nw, nh), interpolation=cv2.INTER_AREA)
        ox = (260 - nw) // 2
        oy = 28 + (226 - nh) // 2
        a = rs[..., 3:4].astype(np.float32) / 255.0
        roi = tile[oy:oy + nh, ox:ox + nw].astype(np.float32)
        tile[oy:oy + nh, ox:ox + nw] = np.clip(rs[..., :3] * a + roi * (1.0 - a), 0, 255).astype(np.uint8)
        cv2.putText(tile, name, (8, 20), cv2.FONT_HERSHEY_SIMPLEX, 0.52, (248, 232, 186), 1, cv2.LINE_AA)
        cv2.rectangle(tile, (0, 0), (259, 259), (74, 80, 96), 1)
        tiles.append(tile)
    while len(tiles) % 4 != 0:
        tiles.append(np.full((260, 260, 3), bg_dark, np.uint8))
    rows = [np.hstack(tiles[r * 4:(r + 1) * 4]) for r in range(len(tiles) // 4)]
    Image.fromarray(np.vstack(rows)).save(OUT_DIR / 'parts_sheet.png')

    # Reassemble visible rest-pose layers (excluding hidden page_blade_*) side-by-side with original hero
    reasm = np.zeros((H, W, 4), dtype=np.uint8)
    for name in ORDER:
        if name.startswith('page_blade_'):
            continue
        reasm = alpha_over(reasm, parts[name])

    def on_bg(rgba_im, label):
        out = np.full((H, W, 3), bg_dark, np.uint8)
        a = rgba_im[..., 3:4].astype(np.float32) / 255.0
        out = np.clip(rgba_im[..., :3] * a + out * (1.0 - a), 0, 255).astype(np.uint8)
        out = cv2.resize(out, (560, 560), interpolation=cv2.INTER_AREA)
        cv2.putText(out, label, (14, 28), cv2.FONT_HERSHEY_SIMPLEX, 0.72, (250, 235, 190), 2, cv2.LINE_AA)
        return out

    # Also render a 3rd panel showing upper/lower teeth & ribbons isolated with slight explode offset to audit hidden edges!
    exploded = np.zeros((H, W, 4), dtype=np.uint8)
    for name, dy in [
        ('book_spine_back', 0),
        ('maw_throat', 0),
        ('lower_jaw_base', +45),
        ('lower_teeth', +30),
        ('ribbon_left', +65),
        ('ribbon_right', +65),
        ('upper_teeth', -35),
        ('upper_jaw_cover', -55),
        ('clasp_chain', -55),
    ]:
        p = np.roll(parts[name], dy, axis=0)
        if dy > 0:
            p[:dy] = 0
        elif dy < 0:
            p[dy:] = 0
        exploded = alpha_over(exploded, p)

    comp = np.hstack([
        on_bg(src, 'Original Hero'),
        on_bg(reasm, 'Reassembled Rest'),
        on_bg(exploded, 'Exploded Seam Audit'),
    ])
    Image.fromarray(comp).save(OUT_DIR / 'reassembly_compare.png')
    print(f'Saved out/parts_sheet.png and out/reassembly_compare.png')


if __name__ == '__main__':
    main()
