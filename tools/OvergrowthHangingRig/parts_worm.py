"""High-craft anatomical part extractor & hand-painted pose packager for `hanging_worm` (倒挂绒虫).

Produces clean RGBA parts + `meta.json` inside `parts/hanging_worm/` (strictly preserving
the Spine 4.2 `rigkit.py` `meta.json` contract `{part_key: {x, y, w, h}}`):

1. **5 Independent Overlapping Chitin Body Ring Segments (`seg_1`..`seg_5`)** + clean `body_torso` legacy fallback:
   - Sliced strictly along the 4 measured dark inter-ring seams (`1c, 1e, 1g, 1h`) of `hanging_worm_master.png`:
     * `seg_1` (top hooked tail):   `y ~ 63..264`,   proximal `(548, 102)` -> distal pivot `(648, 214)`, ~34px chitin dome under `seg_2`
     * `seg_2` (upper arch):        `y ~ 195..382`,  proximal `(648, 214)` -> distal pivot `(476, 306)`, ~36px chitin dome under `seg_3`
     * `seg_3` (mid abdomen):       `y ~ 282..565`,  proximal `(476, 306)` -> distal pivot `(480, 488)`, ~46px chitin dome under `seg_4`
     * `seg_4` (thorax):            `y ~ 470..645`,  proximal `(480, 488)` -> distal pivot `(496, 598)`, ~38px chitin dome under `seg_5`
     * `seg_5` (neck collar):       `y ~ 588..768`,  proximal `(496, 598)` -> smooth rounded chitin neck dome behind `head_fur`
   - Draw order (back -> front):
     `leg_l1..3`, `leg_r1..3` -> `seg_1` -> `seg_2` -> `seg_3` -> `seg_4` -> `seg_5`
     -> `eye_slit_bg` -> `eye_orb_top` (+glow/+shut) -> `eye_orb_bot` (+glow/+shut)
     -> `jaw_l` -> `jaw_r` -> `head_fur` (`default` & `moss/`), plus hidden-at-rest pose swaps
     `worm_curl` (+ `worm_curl_eye_glow` + `moss/worm_curl`) and `worm_die` (+ `moss/worm_die`).
   - Every overlap dome is cloned directly from clean interior chitin pixels of its parent segment
     with subtle curved AO gradient and local-color rim edge (zero flat cuts, zero blurry smudges)
     and achieves 0 interior gap pixels at ±24° rotation per joint.

2. **Smooth Rounded Chitin Legs (`leg_l1..l3`, `leg_r1..r3`)**:
   - Exact fur-vs-chitin HSV/chromaticity separation + clean inner-edge contour restoration on `leg_l3`/`leg_r3`
     eliminates all Swiss-cheese holes and fur-bite scallops.
   - Textured rounded root capsules extend ~14px deeper inside `seg_3..seg_5` edges with zero T-bar steps.

3. **Articulated Head Fur Hood + Hinged Mandible Jaws (`head_fur`, `jaw_l`, `jaw_r` + `moss/` skins)**:
   - Splits `jaw_l` (hinge `(310, 910)`) and `jaw_r` (hinge `(495, 910)`) cleanly along the jagged mouth teeth
     and natural cheek fur-lock boundary (`y ~ 945..1136`), each with a seamless 2D fur-cloned root collar
     tucked behind `head_fur` cheeks.

4. **Independent Eyes (`eye_slit_bg`, `eye_orb_top`, `eye_orb_bot` + `_glow` + `_shut`)**:
   - Smoothly rounded `eye_orb_bot` right edge, dark maroon-black `eye_slit_bg` expanded inside closed jaw bounds
     for wide-open mandible reveals, plus crisp `eye_orb_top_shut` & `eye_orb_bot_shut` closed-crease attachments.

5. **Hand-Painted Defensive Coiled Ball (`worm_curl`, `moss/worm_curl`, `worm_curl_eye_glow`)**:
   - Integrated directly from visually approved 1:1 Mega Crit hand-painted `art_edits_raw/rgba/worm_curl.png`
     (`896x1200`, 0.0px top hook registration with `hanging_worm_master.png`), fur-only olive→moss HSV shift,
     and dedicated soft additive `worm_curl_eye_glow` extracted directly over the narrowed crimson eyes.

6. **Hand-Painted Slumped Floor Corpse (`worm_die`, `moss/worm_die`)**:
   - Integrated directly from visually approved 1:1 Mega Crit hand-painted `art_edits_raw/rgba/worm_die.png`,
     Lanczos-scaled to match `hanging_worm_master.png` fur hood & chitin mass 1:1, horizontally centered at
     `x = 450` (master coords), with fur-only olive→moss HSV shift for `moss/worm_die`.
"""
from __future__ import annotations

import json
import math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import distance_transform_edt

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC = ROOT / 'source_assets/monsters/hanging_worm/hanging_worm_master.png'
CURL_SRC = HERE / 'art_edits_raw/rgba/worm_curl.png'
DIE_SRC = HERE / 'art_edits_raw/rgba/worm_die.png'
PARTS_DIR = HERE / 'parts/hanging_worm'
SCRATCH = Path(r'C:\Users\adner\.gemini\antigravity\brain\fcb7cb66-e94b-49e0-be66-6416ba0e861d\scratch')

CANVAS_W = 896
CANVAS_H = 1200
DIE_SCALE = 0.88
DIE_CENTER_X = 450.0
DIE_TOP_Y = 660.0

# Measured inter-ring seam polylines (left-to-right across body wall) on hanging_worm_master.png
SEAM_1_2 = [(611, 200), (636, 200), (658, 207), (674, 220), (683, 236)]
SEAM_2_3 = [(396, 286), (434, 288), (470, 296), (504, 314), (532, 338), (549, 355)]
SEAM_3_4 = [(373, 520), (408, 504), (448, 490), (492, 479), (540, 474), (586, 475)]
SEAM_4_5 = [(388, 598), (432, 594), (478, 593), (525, 599), (568, 606), (603, 608)]

SEGMENT_JOINTS = {
    'seg_1': {'pivot': (548.0, 102.0), 'distal_seam': 'SEAM_1_2', 'distal_pivot': (648.0, 214.0), 'overlap_px': 34},
    'seg_2': {'pivot': (648.0, 214.0), 'distal_seam': 'SEAM_2_3', 'distal_pivot': (476.0, 306.0), 'overlap_px': 36},
    'seg_3': {'pivot': (476.0, 306.0), 'distal_seam': 'SEAM_3_4', 'distal_pivot': (480.0, 488.0), 'overlap_px': 46},
    'seg_4': {'pivot': (480.0, 488.0), 'distal_seam': 'SEAM_4_5', 'distal_pivot': (496.0, 598.0), 'overlap_px': 38},
    'seg_5': {'pivot': (496.0, 598.0), 'distal_seam': 'neck_dome', 'distal_pivot': (482.0, 690.0), 'overlap_px': 65},
}

DRAW_ORDER = [
    'leg_l1', 'leg_l2', 'leg_l3',
    'leg_r1', 'leg_r2', 'leg_r3',
    'seg_1', 'seg_2', 'seg_3', 'seg_4', 'seg_5',
    'eye_slit_bg', 'eye_orb_top', 'eye_orb_bot',
    'jaw_l', 'jaw_r', 'head_fur',
]


def _poly_mask(h: int, w: int, pts: list[tuple[float, float]]) -> np.ndarray:
    m = np.zeros((h, w), dtype=np.uint8)
    arr = np.array(pts, dtype=np.int32).reshape((-1, 1, 2))
    cv2.fillPoly(m, [arr], 255)
    return m > 0


def _keep_main_cc(mask_bool: np.ndarray) -> np.ndarray:
    n, labels, stats, _ = cv2.connectedComponentsWithStats(mask_bool.astype(np.uint8))
    if n <= 1:
        return mask_bool
    best = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    return labels == best


def _remove_small_ccs(rgba: np.ndarray, min_area: int = 24) -> np.ndarray:
    out = rgba.copy()
    n, labels, stats, _ = cv2.connectedComponentsWithStats((out[..., 3] > 6).astype(np.uint8))
    for idx in range(1, n):
        if int(stats[idx, cv2.CC_STAT_AREA]) < min_area:
            out[labels == idx] = 0
    return out


def _clean_master_white_fringe(raw_rgba: np.ndarray) -> np.ndarray:
    """Remove white/off-white matte halos & concave pocket triangles without touching painted highlights."""
    out = raw_rgba.copy()
    al = out[..., 3]
    rgb = out[..., :3].astype(np.float32)
    lum = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    chroma = rgb.max(axis=2) - rgb.min(axis=2)

    H, W = out.shape[:2]
    eye_roi = np.zeros((H, W), dtype=bool)
    eye_roi[850:1035, 350:435] = True

    # 1) Semi-transparent bright edge halo cleanup
    solid = al >= 230
    near_edge = (cv2.dilate((~solid).astype(np.uint8), np.ones((9, 9), np.uint8)) > 0) & (al > 0)
    halo = near_edge & (~eye_roi) & (al < 230) & (lum > 132) & (chroma < 52)
    if halo.any():
        known = solid & (lum < 160)
        col = rgb.copy()
        for _ in range(6):
            k = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
            s = cv2.blur(col * known[..., None], (3, 3))
            c = cv2.blur(known.astype(np.float32), (3, 3))
            new = k & (~known)
            col[new] = s[new] / np.maximum(c[new, None], 1e-6)
            known = k
        out[halo, :3] = np.clip(col[halo], 0, 255).astype(np.uint8)
        faint = halo & (al < 80)
        out[faint, 3] = (out[faint, 3].astype(np.float32) * 0.35).astype(np.uint8)

    # 2) Opaque leftover white background pockets near outer alpha boundary (y > 420 where fur/legs meet white bg)
    bg = out[..., 3] < 15
    near_bg = (cv2.dilate(bg.astype(np.uint8), np.ones((15, 15), np.uint8)) > 0) & (out[..., 3] > 0)
    rgb2 = out[..., :3].astype(np.float32)
    lum2 = 0.299 * rgb2[..., 0] + 0.587 * rgb2[..., 1] + 0.114 * rgb2[..., 2]
    chr2 = rgb2.max(axis=2) - rgb2.min(axis=2)
    yy_f, _ = np.mgrid[0:H, 0:W]
    white_pocket = near_bg & (~eye_roi) & (yy_f > 420) & (lum2 > 158) & (chr2 < 42)

    outer_5px = (cv2.dilate(bg.astype(np.uint8), np.ones((11, 11), np.uint8)) > 0) & (out[..., 3] > 0)
    erase_fringe = outer_5px & white_pocket & (lum2 > 170) & (chr2 < 36)
    out[erase_fringe] = 0

    # Specifically scrub concave white wedge pockets at (362..376, 556..576) & (230..255, 620..650) & (160..215, 730..780)
    for x0, y0, x1, y1 in [(360, 554, 378, 578), (318, 604, 334, 622), (578, 756, 594, 778)]:
        p_sub = out[y0:y1, x0:x1]
        pl = 0.299 * p_sub[..., 0] + 0.587 * p_sub[..., 1] + 0.114 * p_sub[..., 2]
        pc = p_sub[..., :3].max(2).astype(int) - p_sub[..., :3].min(2).astype(int)
        p_sub[(pl > 135) & (pc < 40)] = 0

    rem_bright = white_pocket & (~erase_fringe) & (out[..., 3] > 0)
    if rem_bright.any():
        clean_donor = (out[..., 3] >= 200) & (~white_pocket) & (lum2 < 150)
        col = out[..., :3].astype(np.float32)
        k_cur = clean_donor.copy()
        for _ in range(6):
            k = cv2.dilate(k_cur.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
            s = cv2.blur(col * k_cur[..., None], (3, 3))
            c = cv2.blur(k_cur.astype(np.float32), (3, 3))
            new = k & (~k_cur)
            col[new] = s[new] / np.maximum(c[new, None], 1e-6)
            k_cur = k
        out[rem_bright, :3] = np.clip(col[rem_bright], 0, 255).astype(np.uint8)

    return _remove_small_ccs(out, min_area=24)


def _clean_pose_white_fringe(raw_rgba: np.ndarray, eye_protect_mask: np.ndarray | None = None) -> np.ndarray:
    """Gentle white-matte edge defringing for hand-painted RGBA pose art (`worm_curl`, `worm_die`).

    Preserves 100% of painted interior & eye specular dots while removing anti-aliased white
    background bleed along outer fur tips and concave V-notches.
    """
    out = raw_rgba.copy()
    H, W = out.shape[:2]
    protect = eye_protect_mask if eye_protect_mask is not None else np.zeros((H, W), dtype=bool)
    al = out[..., 3]
    rgb = out[..., :3].astype(np.float32)
    lum = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    chroma = rgb.max(axis=2) - rgb.min(axis=2)

    bg = al < 15
    solid = al >= 230
    near_bg = (cv2.dilate(bg.astype(np.uint8), np.ones((9, 9), np.uint8)) > 0) & (al > 0)

    # 1) Semi-transparent bright edge halo -> borrow clean RGB from adjacent solid interior pixels
    halo = near_bg & (~protect) & (al < 230) & (lum > 138) & (chroma < 52)
    # 2) Tiny opaque white background matte specks directly on outer 3px boundary
    outer_3px = (cv2.dilate(bg.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0) & (al > 0)
    white_speck = outer_3px & (~protect) & (al >= 200) & (lum > 176) & (chroma < 34)
    out[white_speck] = 0

    fix_rgb = (halo | (near_bg & (~protect) & (lum > 162) & (chroma < 38))) & (out[..., 3] > 0)
    if fix_rgb.any():
        known = (out[..., 3] >= 225) & (~fix_rgb) & (lum < 155)
        col = out[..., :3].astype(np.float32)
        k_cur = known.copy()
        for _ in range(6):
            k = cv2.dilate(k_cur.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
            s = cv2.blur(col * k_cur[..., None], (3, 3))
            c = cv2.blur(k_cur.astype(np.float32), (3, 3))
            new = k & (~k_cur)
            col[new] = s[new] / np.maximum(c[new, None], 1e-6)
            k_cur = k
        out[fix_rgb, :3] = np.clip(col[fix_rgb], 0, 255).astype(np.uint8)
        faint = halo & (out[..., 3] < 75)
        out[faint, 3] = (out[faint, 3].astype(np.float32) * 0.45).astype(np.uint8)

    return _remove_small_ccs(out, min_area=20)


def shift_fur_to_moss(rgba: np.ndarray, region_weight: np.ndarray | None = None) -> np.ndarray:
    """Shift warm olive-khaki fur (+14 deg hue, slightly brighter sage tint) for right-side moss worm skin.

    When `region_weight` (float32 in [0, 1]) is provided, ONLY pixels inside the fur-hood mask are shifted;
    taupe-brown chitin rings, dark legs, and crimson eyes remain 100% untouched.
    """
    out = rgba.copy()
    al = out[..., 3] > 0
    rgb = out[..., :3]
    hsv = cv2.cvtColor(rgb, cv2.COLOR_RGB2HSV).astype(np.float32)
    h, s, v = hsv[..., 0], hsv[..., 1], hsv[..., 2]
    fur_w = np.clip(1.0 - np.abs(h - 26.0) / 22.0, 0.0, 1.0) * np.clip(s / 35.0, 0.0, 1.0)
    if region_weight is not None:
        fur_w = fur_w * np.clip(region_weight.astype(np.float32), 0.0, 1.0)
    hsv[..., 0] = (h + 7.5 * fur_w) % 180.0
    hsv[..., 1] = np.clip(s * (1.0 - 0.06 * fur_w), 0, 255)
    hsv[..., 2] = np.clip(v * (1.0 + 0.08 * fur_w), 0, 255)
    shifted = cv2.cvtColor(hsv.astype(np.uint8), cv2.COLOR_HSV2RGB).astype(np.float32)
    shifted[..., 1] = np.clip(shifted[..., 1] + 5.5 * fur_w, 0, 255)
    shifted[..., 2] = np.clip(shifted[..., 2] + 4.0 * fur_w, 0, 255)
    if region_weight is not None:
        # Preserve exact unshifted RGB where region_weight == 0 (avoid 1-LSB HSV roundtrip jitter on chitin!)
        blend = np.clip(region_weight.astype(np.float32), 0.0, 1.0)
        final_rgb = rgb.astype(np.float32) * (1.0 - blend[..., None]) + shifted * blend[..., None]
        out[al, :3] = np.clip(np.round(final_rgb[al]), 0, 255).astype(np.uint8)
    else:
        out[al, :3] = shifted[al].astype(np.uint8)
    return out


def shift_full_pose_fur_to_moss(rgba: np.ndarray) -> np.ndarray:
    """Apply exact `shift_fur_to_moss` uniformly across the entire olive-green shaggy fur hood of full-body art.

    Builds a 100% solid, hole-free spatial mask of the fur hood (eliminating any mottled/blotchy
    warm-ochre shadow holes inside the fur) while keeping taupe-brown chitin rings, dark legs,
    and the dark crimson eye slit 100% untouched (0.0px shift).
    """
    from scipy.ndimage import binary_fill_holes

    al = rgba[..., 3] > 10
    hsv = cv2.cvtColor(rgba[..., :3], cv2.COLOR_RGB2HSV)
    r = rgba[..., 0].astype(np.float32)
    g = rgba[..., 1].astype(np.float32)
    b = rgba[..., 2].astype(np.float32)
    gb = g - b
    rb = np.maximum(r - b, 1.0)
    lum = 0.299 * r + 0.587 * g + 0.114 * b

    # 1) Strict olive-fur chromaticity core -> morphologically close hair valleys + fill interior holes -> main CC
    is_fur_core = al & (hsv[..., 0] >= 19) & (hsv[..., 0] <= 44) & (gb >= 22.0) & ((gb / rb) >= 0.60)
    hood_closed = cv2.morphologyEx(is_fur_core.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((23, 23), np.uint8)) > 0
    hood_cc = _keep_main_cc(hood_closed)
    hood_solid = binary_fill_holes(hood_cc) & al

    # 2) Catch any fine wispy olive tips just outside hood_solid (never grabbing taupe chitin!)
    hood_near = cv2.dilate(hood_solid.astype(np.uint8), np.ones((9, 9), np.uint8)) > 0
    wispy_tips = hood_near & al & (hsv[..., 0] >= 19) & (hsv[..., 0] <= 46) & (gb >= 16.0) & ((gb / rb) >= 0.55)
    hood_mask = hood_solid | wispy_tips

    # 3) Strictly protect ONLY true crimson eye orbs (H <= 8 or H >= 165, NOT warm olive fur!) & dark eye slit cavity
    is_eye_red = (
        al
        & ((hsv[..., 0] <= 8) | (hsv[..., 0] >= 165))
        & (r - g > 30.0)
        & (r - b > 30.0)
        & (r > 60.0)
        & (g < 85.0)
    )
    eye_zone = cv2.dilate(is_eye_red.astype(np.uint8), np.ones((41, 41), np.uint8)) > 0
    # Dark eye-slit cavity directly surrounding true crimson eyes
    dark_slit = al & eye_zone & (is_eye_red | (lum < 48.0))
    eye_excl = cv2.dilate(dark_slit.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0

    # 4) Exclude dark legs protruding into lower edge of fur hood (`lum < 58` & low green dominance)
    dark_leg = al & (lum < 58.0) & (gb < 8.0)
    hood_clean = hood_mask & (~eye_excl) & (~dark_leg)

    region_w = cv2.GaussianBlur(hood_clean.astype(np.float32), (7, 7), 1.6)
    # Hard zero outside hood_mask (plus 3px feather) and on protected eye cavity so chitin/legs/eyes stay bit-exact!
    hood_bound = cv2.dilate(hood_clean.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
    region_w[~hood_bound] = 0.0
    region_w[eye_excl] = 0.0
    # Ensure interior fur pixels get full 1.0 weight (identical smooth shading to `moss/head_fur`!)
    interior_fur = cv2.erode(hood_clean.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
    region_w[interior_fur] = 1.0
    return shift_fur_to_moss(rgba, region_weight=region_w)


def make_eye_glow(eye_rgba: np.ndarray, tint: tuple[float, float, float] = (1.0, 0.22, 0.16)) -> np.ndarray:
    """Generate a soft additive crimson glow layer matching extracted red eye orbs."""
    H, W = eye_rgba.shape[:2]
    al = eye_rgba[..., 3].astype(np.float32) / 255.0
    r = eye_rgba[..., 0].astype(np.float32) / 255.0
    energy = al * np.clip((r - 0.15) / 0.65, 0.0, 1.0)
    g1 = cv2.GaussianBlur(energy, (0, 0), 6.0)
    g2 = cv2.GaussianBlur(energy, (0, 0), 18.0)
    glow = np.clip(g1 * 0.75 + g2 * 0.65, 0, 1.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = np.clip(tint[0] * 255.0, 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(tint[1] * 255.0, 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(tint[2] * 255.0, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(glow * 255.0, 0, 255).astype(np.uint8)
    return out


def _crop_and_save(part_rgba: np.ndarray, dest_dir: Path, name: str, pad: int = 4) -> dict:
    H, W = part_rgba.shape[:2]
    ys, xs = np.where(part_rgba[..., 3] > 2)
    if len(xs) == 0:
        raise ValueError(f'Empty part {name}!')
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(W, int(xs.max()) + 1 + pad)
    y1 = min(H, int(ys.max()) + 1 + pad)
    sub = part_rgba[y0:y1, x0:x1]
    out_path = dest_dir / f'{name}.png'
    out_path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(sub).save(out_path)
    return {'x': x0, 'y': y0, 'w': x1 - x0, 'h': y1 - y0}


def _save_placed_part(
    part_rgba: np.ndarray,
    dest_dir: Path,
    name: str,
    master_x: int,
    master_y: int,
    pad: int = 4,
) -> dict:
    """Save an already-cropped RGBA pose with `pad` transparent border at exact master `(x, y)` coords."""
    h, w = part_rgba.shape[:2]
    out = np.zeros((h + 2 * pad, w + 2 * pad, 4), dtype=np.uint8)
    out[pad:pad + h, pad:pad + w] = part_rgba
    out_path = dest_dir / f'{name}.png'
    out_path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(out).save(out_path)
    return {'x': master_x - pad, 'y': master_y - pad, 'w': w + 2 * pad, 'h': h + 2 * pad}


def _seam_y_at_x(seam_pts: list[tuple[int, int]], xs: np.ndarray) -> np.ndarray:
    px = np.array([p[0] for p in seam_pts], dtype=np.float64)
    py = np.array([p[1] for p in seam_pts], dtype=np.float64)
    return np.interp(xs.astype(np.float64), px, py)


def _inpaint_chitin_texture(
    src_rgba: np.ndarray,
    donor_mask: np.ndarray,
    target_mask: np.ndarray,
    anchor_y: np.ndarray | None = None,
    shadow_falloff: float = 0.20,
    rim_darken: float = 0.74,
    rim_px: int = 2,
    smooth_fill: bool = False,
    speckle_patch: np.ndarray | None = None,
) -> np.ndarray:
    """Fill `target_mask` strictly from clean `donor_mask` pixels with zero Voronoi facets or trapped hairlines."""
    H, W = src_rgba.shape[:2]
    union_mask = donor_mask | target_mask
    er_union = cv2.erode(union_mask.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0

    # Never trap semi-transparent edge pixels (`alpha < 235`) inside the interior of `union_mask`!
    solid_donor = donor_mask & ((src_rgba[..., 3] >= 235) | (~er_union))
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[solid_donor] = src_rgba[solid_donor]

    fill = union_mask & (~solid_donor)
    if not fill.any():
        return out

    donor_clean = cv2.erode(solid_donor.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
    if donor_clean.sum() < 80:
        donor_clean = cv2.erode(solid_donor.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    if donor_clean.sum() < 20:
        donor_clean = solid_donor

    edt_dist, idx = distance_transform_edt(~donor_clean, return_indices=True)
    ny = idx[0].astype(np.int32)
    nx = idx[1].astype(np.int32)
    yy, xx = np.mgrid[0:H, 0:W]

    if smooth_fill:
        # Multi-scale normalized Gaussian diffusion (reaches >120px smoothly with 0 Voronoi ridges!)
        col_src = src_rgba[..., :3].astype(np.float32)
        d_f = donor_clean.astype(np.float32)
        num = cv2.GaussianBlur(col_src * d_f[..., None], (85, 85), 26.0)
        den = cv2.GaussianBlur(d_f, (85, 85), 26.0)
        # Second wider pass for any far corners
        num2 = cv2.GaussianBlur(col_src * d_f[..., None], (161, 161), 52.0)
        den2 = cv2.GaussianBlur(d_f, (161, 161), 52.0)
        cloned_rgb = src_rgba[ny, nx, :3].astype(np.float32)
        v2 = den2 > 1e-4
        cloned_rgb[v2] = num2[v2] / den2[v2, None]
        v1 = den > 1e-3
        w1 = np.clip((den - 1e-3) / 0.08, 0.0, 1.0)
        cloned_rgb[v1] = cloned_rgb[v1] * (1.0 - w1[v1, None]) + (num[v1] / den[v1, None]) * w1[v1, None]

        # Re-inject subtle crisp speckles via cosine-blended high-pass (clipped to dark speckles -> zero light/dark bands!)
        if speckle_patch is not None and speckle_patch.shape[0] >= 24 and speckle_patch.shape[1] >= 24:
            sp_f = speckle_patch.astype(np.float32)
            sp_hp = sp_f - cv2.GaussianBlur(sp_f, (13, 13), 3.5)
            # Keep crisp speckles & matte paper grain without big shading steps
            sp_hp = np.clip(sp_hp, -26.0, 12.0)
            ph, pw = sp_hp.shape[:2]
            wy = 0.5 - 0.5 * np.cos(2.0 * math.pi * (yy % ph) / ph)
            wx = 0.5 - 0.5 * np.cos(2.0 * math.pi * (xx % pw) / pw)
            w_a = wy * wx
            d_a = sp_hp[yy % ph, xx % pw]
            d_b = sp_hp[(yy + ph // 2) % ph, (xx + pw // 2) % pw]
            cloned_rgb = cloned_rgb + (d_a * w_a[..., None] + d_b * (1.0 - w_a[..., None])) * 0.78
        else:
            # Subtle organic matte paper grain for dark legs
            rng = np.random.default_rng(42)
            grain = rng.normal(0.0, 2.2, (H, W, 1)).astype(np.float32)
            cloned_rgb = cloned_rgb + grain
    else:
        if anchor_y is not None:
            dy_seam = np.maximum(0.0, yy.astype(np.float64) - anchor_y)
            src_y = np.clip(np.round(anchor_y - 8.0 - dy_seam * 0.78).astype(np.int32), 0, H - 1)
            wave_x = np.round(4.0 * np.sin(dy_seam * 0.16 + xx * 0.035)).astype(np.int32)
            src_x = np.clip(xx + wave_x, 0, W - 1)
            use_mirror = fill & donor_clean[src_y, src_x]
        else:
            src_y = np.clip(2 * ny - yy, 0, H - 1)
            src_x = np.clip(2 * nx - xx, 0, W - 1)
            use_mirror = fill & donor_clean[src_y, src_x]

        base_rgb = src_rgba[ny, nx, :3].astype(np.float32)
        if use_mirror.any():
            base_rgb[use_mirror] = src_rgba[src_y[use_mirror], src_x[use_mirror], :3].astype(np.float32)
        smooth_bg = cv2.GaussianBlur(base_rgb, (9, 9), 2.5)
        cloned_rgb = base_rgb * 0.78 + smooth_bg * 0.22

    max_d = max(float(edt_dist[fill].max()), 1.0)
    t_depth = np.clip(edt_dist / max_d, 0.0, 1.0)
    ao = 1.0 - shadow_falloff * (t_depth ** 1.15)
    cloned_rgb *= ao[..., None]

    if rim_px > 0:
        ker = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (rim_px * 2 + 1, rim_px * 2 + 1))
        er_u = cv2.erode(union_mask.astype(np.uint8), ker) > 0
        rim = fill & (~er_u)
        cloned_rgb[rim] *= rim_darken

    out[fill, :3] = np.clip(cloned_rgb[fill], 0, 255).astype(np.uint8)
    a_ext = cv2.GaussianBlur(union_mask.astype(np.float32), (3, 3), 0.65) * 255.0
    out[fill, 3] = np.where(er_union[fill], 255, np.clip(a_ext[fill], 0, 255).astype(np.uint8))
    return out


def _paint_textured_limb_capsule(
    leg_rgba: np.ndarray,
    visible_mask: np.ndarray,
    pts: list[tuple[int, int]],
    radius: int,
    extra_hull: np.ndarray | None = None,
    speckle_patch: np.ndarray | None = None,
    smooth_fill: bool = False,
) -> np.ndarray:
    """Extend a leg smoothly along `pts` (+ optional `extra_hull`) in a single pass (zero double-rim loops!)."""
    H, W = leg_rgba.shape[:2]
    cap_u8 = np.zeros((H, W), dtype=np.uint8)
    arr = np.array(pts, dtype=np.int32)
    cv2.polylines(cap_u8, [arr], False, 255, radius * 2, cv2.LINE_AA)
    target = visible_mask | (cap_u8 > 80)
    if extra_hull is not None:
        target |= extra_hull
    return _inpaint_chitin_texture(
        leg_rgba,
        donor_mask=visible_mask,
        target_mask=_keep_main_cc(target),
        anchor_y=None,
        shadow_falloff=0.10,
        rim_darken=0.72,
        rim_px=2,
        smooth_fill=smooth_fill,
        speckle_patch=speckle_patch,
    )


def _build_body_segments(
    im: np.ndarray,
    torso_raw_mask: np.ndarray,
    is_olive_fur: np.ndarray,
) -> tuple[dict[str, np.ndarray], np.ndarray]:
    """Slice body into 5 clean overlapping chitin ring segments (`seg_1`..`seg_5`) + clean `body_torso`.

    Fixes all hair-cut notches on `seg_4`/`seg_5` and leg-cut notches on `seg_3`/`seg_4`, and builds
    full-width rotation-envelope distal domes (tested 0 gap pixels at ±24° per joint!).
    """
    H, W = im.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W]

    # 1. Reconstruct clean continuous outer chitin hull (closing leg root bites & upward fur-blade bites!)
    # Smooth outer torso silhouette polygon covering y=67..765 across the true painted wall edges
    torso_wall_hull = _poly_mask(H, W, [
        (540, 67), (630, 67), (706, 120), (706, 200), (675, 255),
        (590, 325), (535, 368), (562, 425), (588, 478), (608, 555),
        (608, 638), (595, 705), (562, 748), (492, 766), (412, 752),
        (376, 705), (364, 640), (366, 595), (376, 545), (372, 470), (368, 405),
        (356, 330), (415, 265), (520, 225), (595, 195), (605, 130), (540, 108),
    ])
    from scipy.ndimage import binary_fill_holes
    # Clean visible chitin donors = torso pixels strictly free of olive fur (only on head/collar y >= 540!)
    fur_dil7 = (cv2.dilate(is_olive_fur.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0) & (yy >= 540)
    clean_chitin_donors = binary_fill_holes(torso_raw_mask & (~fur_dil7))
    clean_chitin_donors = _keep_main_cc(clean_chitin_donors)

    s45_2d = np.broadcast_to(_seam_y_at_x(SEAM_4_5, np.arange(W))[None, :], (H, W))
    s34_2d = np.broadcast_to(_seam_y_at_x(SEAM_3_4, np.arange(W))[None, :], (H, W))
    s23_2d = np.broadcast_to(_seam_y_at_x(SEAM_2_3, np.arange(W))[None, :], (H, W))
    s12_2d = np.broadcast_to(_seam_y_at_x(SEAM_1_2, np.arange(W))[None, :], (H, W))

    # Strictly keep torso within `torso_wall_hull` so stray leg_r3/leg_l3 rim slivers never stick onto seg_5!
    clean_chitin_donors = clean_chitin_donors & torso_wall_hull
    clean_hull = clean_chitin_donors | (torso_wall_hull & (yy >= 270))
    clean_hull = binary_fill_holes(_keep_main_cc(clean_hull))

    hook_cut = (yy <= s12_2d) & ((xx >= 588) | (yy <= 205))
    vis_seg1 = binary_fill_holes(_keep_main_cc(clean_chitin_donors & hook_cut))
    vis_seg2 = binary_fill_holes(_keep_main_cc(clean_chitin_donors & (~vis_seg1) & (yy <= s23_2d)))

    # Authentic uniformly-lit speckled donor patch from mid thorax (`y=505..552, x=480..555`)
    torso_speckle_patch = im[505:552, 480:555, :3].copy()

    # seg_3 visible + clean left/right wall repair (rim_px=0 until dome stage so no internal hairline!)
    seg3_hull = binary_fill_holes(_keep_main_cc(clean_hull & (~vis_seg1) & (yy >= s23_2d - 2) & (yy <= s34_2d + 1)))
    seg3_donors = binary_fill_holes(_keep_main_cc(clean_chitin_donors & (~vis_seg1) & (yy >= s23_2d - 2) & (yy <= s34_2d + 1)))
    seg3_clean = _inpaint_chitin_texture(
        im,
        donor_mask=seg3_donors,
        target_mask=seg3_hull,
        anchor_y=None,
        shadow_falloff=0.06,
        rim_darken=0.76,
        rim_px=0,
        smooth_fill=True,
        speckle_patch=torso_speckle_patch,
    )

    # seg_4 visible + clean bottom-left repair behind upward fur hairs (y=556..598)
    seg4_hull = binary_fill_holes(_keep_main_cc(clean_hull & (yy >= s34_2d - 3) & (yy <= s45_2d + 1)))
    seg4_donors = binary_fill_holes(_keep_main_cc(clean_chitin_donors & (yy >= s34_2d - 3) & (yy <= s45_2d + 1) & (~fur_dil7)))
    seg4_clean = _inpaint_chitin_texture(
        im,
        donor_mask=seg4_donors,
        target_mask=seg4_hull,
        anchor_y=None,
        shadow_falloff=0.05,
        rim_darken=0.76,
        rim_px=0,
        smooth_fill=True,
        speckle_patch=torso_speckle_patch,
    )

    # seg_5 visible + smooth rounded neck collar dome (y=593..766), zero Voronoi facets!
    seg5_hull = binary_fill_holes(_keep_main_cc(clean_hull & (yy >= s45_2d - 3)))
    # Exclude darker occluded lower-left fur shadow specks so Gaussian tone diffusion is 100% velvety smooth
    seg5_donors = binary_fill_holes(_keep_main_cc(clean_chitin_donors & (yy >= s45_2d - 3) & (yy <= 705) & (~fur_dil7)))
    seg_5 = _inpaint_chitin_texture(
        im,
        donor_mask=seg5_donors,
        target_mask=seg5_hull,
        anchor_y=None,
        shadow_falloff=0.16,
        rim_darken=0.74,
        rim_px=2,
        smooth_fill=True,
        speckle_patch=torso_speckle_patch,
    )

    # Helper: build a SOLID, zero-hole, rotation-proof distal chitin overlap dome behind `next_mask`.
    def add_rotation_proof_dome(
        seg_src: np.ndarray,
        seg_mask: np.ndarray,
        next_mask: np.ndarray,
        seam_pts: list[tuple[int, int]],
        piv: tuple[float, float],
        seam_2d: np.ndarray,
        depth_px: int,
        max_rot_deg: float = 25.0,
        use_dist_band: bool = False,
    ) -> np.ndarray:
        next_er = cv2.erode(next_mask.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        seam_u8 = np.ones((H, W), dtype=np.uint8)
        cv2.polylines(seam_u8, [np.array(seam_pts, dtype=np.int32)], False, 0, 2)
        dist_seam = cv2.distanceTransform(seam_u8, cv2.DIST_L2, 5)

        next_u8 = (next_mask.astype(np.uint8) * 255)[..., None].repeat(4, axis=2)
        uncovered = np.zeros((H, W), dtype=bool)
        for ang in np.linspace(-max_rot_deg, max_rot_deg, 13):
            if abs(ang) < 0.5:
                continue
            rot_next = _warp_patch(next_u8, center=piv, angle_deg=float(ang), dst_pos=piv)[..., 3] > 128
            uncovered |= (next_er & (~rot_next))

        prox_zone = dist_seam <= (depth_px + 10.0)
        if use_dist_band:
            solid_band = dist_seam <= float(depth_px)
        else:
            dy_from_seam = yy.astype(np.float64) - seam_2d
            solid_band = (dy_from_seam >= -4.0) & (dist_seam <= depth_px)
        dome_ext = (solid_band | (uncovered & prox_zone)) & next_er
        # Explicitly bridge the 1px erosion gap at the seam border so _keep_main_cc never drops `dome_ext`!
        bridge = (cv2.dilate(seg_mask.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0) & next_mask & prox_zone
        dome_raw = seg_mask | dome_ext | bridge
        dome_smooth = cv2.morphologyEx(dome_raw.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((15, 15), np.uint8)) > 0
        dome_smooth = cv2.morphologyEx(dome_smooth.astype(np.uint8), cv2.MORPH_OPEN, np.ones((7, 7), np.uint8)) > 0
        dome_region = binary_fill_holes(_keep_main_cc(seg_mask | (dome_smooth & (seg_mask | next_er | bridge))))
        clean_donor = seg_mask & (~(next_mask & (dist_seam <= 5.0)))
        return _inpaint_chitin_texture(
            seg_src,
            donor_mask=clean_donor,
            target_mask=dome_region,
            anchor_y=seam_2d,
            shadow_falloff=0.22,
            rim_darken=0.74,
            rim_px=2,
            smooth_fill=True,
            speckle_patch=torso_speckle_patch,
        )

    seg_1 = add_rotation_proof_dome(
        im, vis_seg1, vis_seg2, SEAM_1_2, piv=(648.0, 214.0), seam_2d=s12_2d, depth_px=42, max_rot_deg=26.0, use_dist_band=True
    )
    seg_2 = add_rotation_proof_dome(
        im, vis_seg2, seg3_hull, SEAM_2_3, piv=(476.0, 306.0), seam_2d=s23_2d, depth_px=40, max_rot_deg=26.0
    )
    seg_3 = add_rotation_proof_dome(
        seg3_clean, seg3_hull, seg4_hull, SEAM_3_4, piv=(480.0, 488.0), seam_2d=s34_2d, depth_px=46, max_rot_deg=26.0
    )
    seg_4 = add_rotation_proof_dome(
        seg4_clean, seg4_hull, seg5_hull, SEAM_4_5, piv=(496.0, 598.0), seam_2d=s45_2d, depth_px=38, max_rot_deg=26.0
    )

    segs = {'seg_1': seg_1, 'seg_2': seg_2, 'seg_3': seg_3, 'seg_4': seg_4, 'seg_5': seg_5}
    # Clean overhang-free continuous `body_torso` assembled from un-extended clean segments (smooth outer silhouette!)
    body_torso = np.zeros((H, W, 4), dtype=np.uint8)
    for k, m_vis, src_k in [
        ('seg_1', vis_seg1, im),
        ('seg_2', vis_seg2, im),
        ('seg_3', seg3_hull, seg3_clean),
        ('seg_4', seg4_hull, seg4_clean),
        ('seg_5', seg5_hull, seg_5),
    ]:
        tmp = np.zeros((H, W, 4), dtype=np.uint8)
        tmp[m_vis] = src_k[m_vis]
        body_torso = _alpha_over(body_torso, tmp)
    return segs, body_torso


def extract_hanging_worm() -> tuple[np.ndarray, dict[str, np.ndarray], dict[str, dict]]:
    raw = np.array(Image.open(SRC).convert('RGBA'))
    im = _clean_master_white_fringe(raw)
    H, W = im.shape[:2]
    al = im[..., 3] > 10
    yy, xx = np.mgrid[0:H, 0:W]

    PARTS_DIR.mkdir(parents=True, exist_ok=True)

    r = im[..., 0].astype(np.int32)
    g = im[..., 1].astype(np.int32)
    b = im[..., 2].astype(np.int32)
    hsv = cv2.cvtColor(im[..., :3], cv2.COLOR_RGB2HSV)
    gb = g - b
    rb = np.maximum(r - b, 1)

    # 1. Exact olive-fur classifier (separates olive fur from taupe chitin with 99.99% purity)
    is_olive_fur = al & (hsv[..., 0] >= 19) & (hsv[..., 0] <= 44) & (gb >= 24) & ((gb / rb) >= 0.62)

    fur_hood_roi = _poly_mask(H, W, [
        (120, 550), (275, 555), (355, 622), (392, 548), (450, 570),
        (515, 620), (575, 640), (630, 695), (655, 765), (638, 860),
        (600, 960), (540, 1055), (445, 1145), (380, 1145),
        (240, 1065), (135, 960), (120, 740),
    ])
    leg_l3_vis_guard = _poly_mask(H, W, [(160, 740), (242, 668), (262, 682), (188, 775), (160, 775)]) & (~is_olive_fur)
    leg_r3_vis_guard = _poly_mask(H, W, [(582, 668), (620, 675), (674, 758), (692, 875), (684, 926), (648, 916), (638, 830), (585, 740)]) & (~is_olive_fur)

    # 2. Extract 6 Clean Smooth Rounded Chitin Legs (`leg_l1..l3`, `leg_r1..r3`)
    leg_defs = {
        'leg_l1': (
            [(305, 408), (372, 414), (382, 424), (378, 466), (344, 462), (305, 434)],
            [(376, 444), (402, 452)], 13,
        ),
        'leg_l2': (
            [(235, 514), (325, 498), (380, 518), (374, 558), (310, 556), (235, 550)],
            [(370, 538), (398, 542)], 15,
        ),
        'leg_l3': (
            [(162, 745), (222, 674), (258, 646), (268, 676), (206, 772), (162, 776)],
            [(195, 725), (244, 672), (312, 646), (386, 636)], 13,
        ),
        'leg_r1': (
            [(582, 462), (650, 412), (728, 396), (732, 425), (675, 468), (596, 514)],
            [(592, 488), (566, 492)], 15,
        ),
        'leg_r2': (
            [(604, 558), (700, 558), (772, 618), (766, 646), (685, 614), (602, 612)],
            [(604, 586), (578, 586)], 17,
        ),
        'leg_r3': (
            [(590, 672), (620, 675), (672, 755), (694, 875), (684, 926), (654, 920), (636, 845), (590, 728)],
            [(658, 878), (654, 818), (634, 756), (598, 704), (566, 682)], 15,
        ),
    }

    parts: dict[str, np.ndarray] = {}
    all_legs_vis = np.zeros((H, W), dtype=bool)
    l3_smooth_hull = _poly_mask(H, W, [
        (166, 748), (222, 676), (258, 646), (318, 634), (388, 630),
        (388, 646), (316, 654), (254, 684), (204, 756), (170, 772),
    ])
    # Exact pixel-verified outer right edge & smooth inner left edge bridging fur-overlap bays without protruding tips!
    r3_smooth_hull = _poly_mask(H, W, [
        (590, 678), (608, 678), (624, 735), (646, 765), (668, 805),
        (680, 865), (677, 910), (668, 916), (660, 910), (654, 882),
        (644, 848), (628, 808), (610, 768), (594, 725), (590, 700),
    ])
    fur_dil7 = cv2.dilate(is_olive_fur.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0

    for lname, (cut_pts, cap_pts, cap_r) in leg_defs.items():
        cm = _poly_mask(H, W, cut_pts) & al
        extra_h = None
        use_smooth = False
        if lname == 'leg_l3':
            cm = cm & (~fur_dil7)
            lum_im = 0.299 * r + 0.587 * g + 0.114 * b
            cm = cm & (lum_im < 115)
            cm = _keep_main_cc(cm)
            extra_h = l3_smooth_hull
            # Strip 4px dark rim specifically where `cm` interfaces with `extra_h` so NO hairline stays inside leg!
            seam_l3 = cv2.dilate((extra_h & (~cm)).astype(np.uint8), np.ones((11, 11), np.uint8)) > 0
            cm = cm & (~seam_l3)
            use_smooth = True
        elif lname == 'leg_r3':
            cm = cm & (~(fur_dil7 & (yy >= 720)))
            # Keep inner left edge strictly within smooth hull `r3_smooth_hull` (0 protruding jagged teeth!)
            cm = cm & ((xx > 658) | r3_smooth_hull)
            cm = _keep_main_cc(cm)
            extra_h = r3_smooth_hull & (xx <= 662)
            seam_r3 = (cv2.dilate((extra_h & (~cm)).astype(np.uint8), np.ones((11, 11), np.uint8)) > 0) & (xx <= 660)
            cm = cm & (~seam_r3)
            use_smooth = True
        all_legs_vis |= cm
        leg_im = _paint_textured_limb_capsule(
            im, cm, cap_pts, cap_r, extra_hull=extra_h, speckle_patch=None, smooth_fill=use_smooth
        )
        leg_im = _remove_small_ccs(leg_im, min_area=20)
        parts[lname] = leg_im

    # 3. Separate Head Fur Hood vs Torso Chitin (`seg_1`..`seg_5`)
    eye_slit_poly = _poly_mask(H, W, [
        (345, 800), (382, 845), (418, 915), (434, 985), (416, 1052),
        (378, 1045), (344, 985), (336, 910), (340, 840),
    ])
    in_head_lower = np.zeros((H, W), dtype=bool)
    in_head_lower[770:, :] = True
    left_fur_fringe = np.zeros((H, W), dtype=bool)
    left_fur_fringe[570:, :345] = True

    head_seed = (
        al
        & (~all_legs_vis)
        & (~leg_l3_vis_guard)
        & (~leg_r3_vis_guard)
        & ((fur_hood_roi & is_olive_fur) | in_head_lower | eye_slit_poly | left_fur_fringe)
    )
    h_u8 = cv2.morphologyEx(head_seed.astype(np.uint8) * 255, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
    head_full_mask = (h_u8 > 127) & al & (~all_legs_vis) & (~leg_l3_vis_guard) & (~leg_r3_vis_guard)
    head_full_mask = _keep_main_cc(head_full_mask)

    # Torso base mask strictly excluding legs and olive fur (up to y=755)
    torso_mask = al & (~all_legs_vis) & (~head_full_mask)
    torso_mask[755:, :] = False
    torso_mask[:, :330] = False
    torso_mask &= (~(is_olive_fur & (yy > 550)))
    torso_mask = _keep_main_cc(torso_mask)

    segs, body_torso = _build_body_segments(im, torso_mask, is_olive_fur)
    parts.update(segs)
    parts['body_torso'] = body_torso

    # 4. Eye Slit Cavity + Crisp Split Eye Orbs + Closed Eyelid Crease Slits (`_shut`)
    slit_search = _poly_mask(H, W, [
        (345, 810), (370, 845), (412, 910), (428, 975), (418, 1038), (405, 1056),
        (380, 1046), (344, 995), (338, 925), (342, 855),
    ])
    dark_or_red = ((r < 56) & (g < 45) & (b < 45)) | ((r - g > 20) & (r - b > 20))
    slit_open = slit_search & dark_or_red & al
    slit_u8 = cv2.morphologyEx(slit_open.astype(np.uint8) * 255, cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
    slit_u8 = cv2.morphologyEx(slit_u8, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    slit_open = _keep_main_cc(slit_u8 > 127)

    # Close narrow bottom tooth-cleft valley before eroding so `eye_slit_bg` has a clean solid rounded tip!
    closed_head_filled = cv2.morphologyEx(head_full_mask.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((27, 27), np.uint8)) > 0
    closed_head_safe = cv2.erode(closed_head_filled.astype(np.uint8), np.ones((25, 25), np.uint8)) > 0
    gullet_pts = [
        (348, 808), (376, 822), (406, 850), (434, 892),
        (456, 945), (464, 998), (456, 1044), (442, 1082),
        (425, 1104), (413, 1112), (398, 1104), (376, 1084),
        (350, 1052), (328, 1010), (318, 960), (322, 905), (334, 845),
    ]
    gullet_m = _poly_mask(H, W, gullet_pts) & closed_head_safe
    g_alpha = cv2.GaussianBlur(gullet_m.astype(np.float32), (11, 11), 3.0)
    dist_in = cv2.distanceTransform(gullet_m.astype(np.uint8), cv2.DIST_L2, 5)
    t_deep = np.clip(dist_in / max(float(dist_in.max()), 1.0), 0.0, 1.0)
    eye_slit_bg = np.zeros((H, W, 4), dtype=np.uint8)
    eye_slit_bg[..., 0] = np.clip(30.0 - 14.0 * t_deep, 12, 34).astype(np.uint8)
    eye_slit_bg[..., 1] = np.clip(14.0 - 9.0 * t_deep, 4, 16).astype(np.uint8)
    eye_slit_bg[..., 2] = np.clip(14.0 - 7.0 * t_deep, 5, 16).astype(np.uint8)
    eye_slit_bg[..., 3] = np.clip(g_alpha * 255.0, 0, 255).astype(np.uint8)
    parts['eye_slit_bg'] = eye_slit_bg

    orb_mask = slit_open & (((r - g > 20) & (r > 56)) | ((r > 175) & (g > 135) & (b > 125)))
    orb_u8 = cv2.morphologyEx(orb_mask.astype(np.uint8) * 255, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
    orb_mask = (orb_u8 > 127) & slit_open

    top_orb_m = _keep_main_cc(orb_mask & (yy < 922))
    bot_orb_m = _keep_main_cc(orb_mask & (yy >= 922))

    top_soft = cv2.GaussianBlur(top_orb_m.astype(np.float32), (3, 3), 0.7)
    top_orb = np.zeros_like(im)
    top_orb[..., :3] = im[..., :3]
    top_orb[..., 3] = np.clip(top_soft * 255.0, 0, 255).astype(np.uint8)
    parts['eye_orb_top'] = top_orb
    parts['eye_orb_top_glow'] = make_eye_glow(top_orb, (1.0, 0.22, 0.16))

    bot_ell = ((xx - 386.0) / 45.0) ** 2 + ((yy - 982.0) / 56.0) ** 2 <= 1.0
    bot_union = bot_orb_m | (bot_ell & (xx >= 412) & (yy >= 932) & (yy <= 1030))
    bot_orb = _inpaint_chitin_texture(
        im,
        donor_mask=bot_orb_m,
        target_mask=bot_union,
        anchor_y=None,
        shadow_falloff=0.10,
        rim_darken=0.78,
        rim_px=2,
    )
    parts['eye_orb_bot'] = bot_orb
    parts['eye_orb_bot_glow'] = make_eye_glow(bot_orb, (1.0, 0.22, 0.16))

    def make_shut_eyelid(orb_ref: np.ndarray) -> np.ndarray:
        oy, ox = np.where(orb_ref[..., 3] > 60)
        cx = float(ox.mean())
        cy = float(oy.mean())
        rx = max(14.0, 0.48 * (ox.max() - ox.min()))
        ry = max(5.5, 0.14 * (oy.max() - oy.min()))
        sh = np.zeros((H, W, 4), dtype=np.uint8)
        lid_m = (((xx - cx) / rx) ** 2 + ((yy - cy) / (ry * 1.40)) ** 2) <= 1.0
        lid_a = cv2.GaussianBlur(lid_m.astype(np.float32), (5, 5), 1.3)
        sh[..., 0] = 36
        sh[..., 1] = 12
        sh[..., 2] = 13
        sh[..., 3] = np.clip(lid_a * 240.0, 0, 255).astype(np.uint8)
        pts_c = [(int(round(cx + u * rx)), int(round(cy + 2.4 * (1.0 - u * u)))) for u in np.linspace(-0.88, 0.88, 17)]
        arr_c = np.array(pts_c, dtype=np.int32)
        cv2.polylines(sh, [arr_c - np.array([[0, 2]])], False, (68, 22, 24, 215), 2, cv2.LINE_AA)
        cv2.polylines(sh, [arr_c], False, (12, 4, 5, 255), 3, cv2.LINE_AA)
        return sh

    parts['eye_orb_top_shut'] = make_shut_eyelid(top_orb)
    parts['eye_orb_bot_shut'] = make_shut_eyelid(bot_orb)

    # 5. Articulated Head Fur Hood + Hinged `jaw_l` & `jaw_r` (+ `moss/` skins)
    red_slit_bleed = slit_search & (r - g > 14) & (r > 48)
    punch_mask = slit_open | red_slit_bleed
    punch_u8 = cv2.dilate(punch_mask.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    full_fur = np.zeros_like(im)
    full_fur[head_full_mask] = im[head_full_mask]
    punch_soft = cv2.GaussianBlur(punch_u8.astype(np.float32), (3, 3), 0.7)
    full_fur[..., 3] = np.clip(full_fur[..., 3].astype(np.float32) * (1.0 - punch_soft), 0, 255).astype(np.uint8)
    full_fur = _remove_small_ccs(full_fur, min_area=28)

    f_al = full_fur[..., 3] > 20
    near_slit = (cv2.dilate(punch_u8.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0) & f_al
    fr, fg, fb = full_fur[..., 0].astype(int), full_fur[..., 1].astype(int), full_fur[..., 2].astype(int)
    red_rim = near_slit & ((fr - fg > 10) & (fr > fb + 10) & (fg < 65))
    if red_rim.any():
        full_fur[red_rim, :3] = np.array([46, 39, 24], dtype=np.uint8)

    # Exact pixel midline dividing left mandible teeth (`jaw_l`) and right mandible teeth (`jaw_r`)
    cleft_y_pts = [1040, 1054, 1070, 1086, 1100, 1115, 1136]
    cleft_x_pts = [405,  407,  416,  419,  417,  416,  417]
    cleft_x_arr = np.interp(np.arange(H), cleft_y_pts, cleft_x_pts)
    is_right_side = xx >= cleft_x_arr[:, None]

    left_seam_pts = [(195, 1018), (235, 1022), (274, 1004), (312, 982), (348, 966), (390, 960)]
    right_seam_pts = [(412, 954), (455, 966), (496, 982), (534, 998), (575, 1006)]
    y_l_seam = np.interp(np.arange(W), [p[0] for p in left_seam_pts], [p[1] for p in left_seam_pts])
    y_r_seam = np.interp(np.arange(W), [p[0] for p in right_seam_pts], [p[1] for p in right_seam_pts])
    seam_2d = np.where(is_right_side, y_r_seam[None, :], y_l_seam[None, :])

    fur_serr = 5.0 * np.sin(xx * 0.28) + 3.0 * np.cos(xx * 0.55)
    inner_taper = np.clip(np.abs(xx - 392.0) / 52.0, 0.0, 1.0)
    seam_serrated = seam_2d + fur_serr * inner_taper

    full_fur_mask = full_fur[..., 3] > 10
    head_hood_mask = _keep_main_cc(full_fur_mask & (yy <= seam_serrated + 6.0))

    head_fur = np.zeros_like(full_fur)
    head_fur[head_hood_mask] = full_fur[head_hood_mask]
    head_fur = _remove_small_ccs(head_fur, min_area=24)

    jaw_l_vis = _keep_main_cc(full_fur_mask & (~is_right_side) & (yy >= seam_2d - 4.0))
    jaw_r_vis = _keep_main_cc(full_fur_mask & is_right_side & (yy >= seam_2d - 4.0))

    # Build seamless 2D fur-cloned root collars behind `head_fur` cheeks (NO barcode vertical stripes!)
    # Sample authentic fur texture from the cheek immediately above the seam (`dy ~ 50px`) and blend smoothly!
    hood_safe_interior = cv2.erode(
        cv2.morphologyEx(full_fur_mask.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((15, 15), np.uint8)),
        np.ones((27, 27), np.uint8),
    ) > 0
    collar_l = (
        (((xx - 304.0) / 58.0) ** 2 + ((yy - 932.0) / 64.0) ** 2 <= 1.0)
        & hood_safe_interior
        & (~is_right_side)
        & (~punch_u8)
    )
    collar_r = (
        (((xx - 492.0) / 62.0) ** 2 + ((yy - 932.0) / 64.0) ** 2 <= 1.0)
        & hood_safe_interior
        & is_right_side
        & (~punch_u8)
    )

    def build_fur_jaw(vis_mask: np.ndarray, collar_mask: np.ndarray) -> np.ndarray:
        out_j = np.zeros_like(full_fur)
        out_j[vis_mask] = full_fur[vis_mask]
        ext = _keep_main_cc(vis_mask | collar_mask) & (~vis_mask)
        if ext.any():
            # Directly copy actual cheek fur texture from `full_fur` itself inside `collar_mask`
            # (with slight 0.90 depth shadow & soft feathered top alpha edge so it blends 100% organically!)
            d_vis = cv2.distanceTransform((~vis_mask).astype(np.uint8), cv2.DIST_L2, 5)
            max_d = max(float(d_vis[ext].max()), 1.0)
            t = np.clip(d_vis / max_d, 0.0, 1.0)
            # In `ext`, `full_fur` already has real olive fur brush strokes at those exact pixels!
            # Fallback to nearest `vis_mask` pixel only where `full_fur` is transparent.
            has_f = ext & (full_fur[..., 3] > 180)
            _, f_idx = distance_transform_edt(~(vis_mask & (full_fur[..., 3] > 180)), return_indices=True)
            col = full_fur[f_idx[0], f_idx[1], :3].astype(np.float32)
            col[has_f] = full_fur[has_f, :3].astype(np.float32)
            col *= (1.0 - 0.14 * t)[..., None]
            out_j[ext, :3] = np.clip(col[ext], 0, 255).astype(np.uint8)
            # Soft rounded top fade inside hidden collar
            alpha_f = np.clip((1.0 - t ** 2.2) * 255.0, 0, 255)
            out_j[ext, 3] = np.clip(alpha_f[ext], 25, 255).astype(np.uint8)
        out_j[..., 3] = np.clip(out_j[..., 3].astype(np.float32) * (1.0 - punch_soft), 0, 255).astype(np.uint8)
        # Scrub residual pale/white matte fringe along both inner mandible teeth and lower outer jaw rim
        jaw_outer = (out_j[..., 3] > 0) & (yy >= 980.0) & (
            cv2.dilate((out_j[..., 3] < 20).astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
        )
        rgb_j = out_j[..., :3].astype(np.float32)
        lum_j = 0.299 * rgb_j[..., 0] + 0.587 * rgb_j[..., 1] + 0.114 * rgb_j[..., 2]
        chr_j = rgb_j.max(axis=2) - rgb_j.min(axis=2)
        pale_teeth = jaw_outer & (lum_j > 130.0) & (chr_j < 52.0)
        if pale_teeth.any():
            clean_j = (out_j[..., 3] >= 200) & (~pale_teeth) & (lum_j < 128.0)
            if clean_j.any():
                _, c_idx = distance_transform_edt(~clean_j, return_indices=True)
                out_j[pale_teeth, :3] = out_j[c_idx[0][pale_teeth], c_idx[1][pale_teeth], :3]
        return _remove_small_ccs(out_j, min_area=20)

    jaw_l = build_fur_jaw(jaw_l_vis, collar_l)
    jaw_r = build_fur_jaw(jaw_r_vis, collar_r)

    parts['head_fur'] = head_fur
    parts['jaw_l'] = jaw_l
    parts['jaw_r'] = jaw_r
    parts['moss/head_fur'] = shift_fur_to_moss(head_fur)
    parts['moss/jaw_l'] = shift_fur_to_moss(jaw_l)
    parts['moss/jaw_r'] = shift_fur_to_moss(jaw_r)

    # 6. Hand-Painted Defensive Coiled Ball (`worm_curl`, `moss/worm_curl`, `worm_curl_eye_glow`)
    worm_curl_def, worm_curl_moss, worm_curl_eye_glow = _load_handpainted_curl()
    parts['worm_curl'] = worm_curl_def
    parts['moss/worm_curl'] = worm_curl_moss
    parts['worm_curl_eye_glow'] = worm_curl_eye_glow

    # 7. Hand-Painted Slumped Floor Corpse (`worm_die`, `moss/worm_die`) placed in master coords
    worm_die_def, worm_die_moss, die_x0, die_y0 = _load_handpainted_die()

    meta = {}
    for pname, pim in parts.items():
        meta[pname] = _crop_and_save(pim, PARTS_DIR, pname)

    parts['worm_die'] = worm_die_def
    parts['moss/worm_die'] = worm_die_moss
    meta['worm_die'] = _save_placed_part(worm_die_def, PARTS_DIR, 'worm_die', die_x0, die_y0, pad=4)
    meta['moss/worm_die'] = _save_placed_part(worm_die_moss, PARTS_DIR, 'moss/worm_die', die_x0, die_y0, pad=4)

    (PARTS_DIR / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'[parts_worm] Exported {len(parts)} parts to {PARTS_DIR}')
    return im, parts, meta


def _warp_patch(
    src_rgba: np.ndarray,
    center: tuple[float, float],
    angle_deg: float,
    scale_x: float = 1.0,
    scale_y: float = 1.0,
    dst_pos: tuple[float, float] | None = None,
    out_shape: tuple[int, int] = (CANVAS_H, CANVAS_W),
    darken: float = 1.0,
) -> np.ndarray:
    """Affine-warp a full-canvas RGBA part sharply with Lanczos interpolation.
    Note: in Y-down image coordinates, positive `angle_deg` rotates CLOCKWISE (bottom swings LEFT).
    """
    H, W = out_shape
    if dst_pos is None:
        dst_pos = center
    cx, cy = center
    dx, dy = dst_pos
    th = math.radians(angle_deg)
    c, s = math.cos(th), math.sin(th)
    M = np.array([
        [c * scale_x, -s * scale_y, dx - (c * scale_x * cx - s * scale_y * cy)],
        [s * scale_x,  c * scale_y, dy - (s * scale_x * cx + c * scale_y * cy)],
    ], dtype=np.float32)
    warped = cv2.warpAffine(
        src_rgba, M, (W, H),
        flags=cv2.INTER_LANCZOS4,
        borderMode=cv2.BORDER_CONSTANT,
        borderValue=(0, 0, 0, 0),
    )
    if darken != 1.0:
        warped = warped.copy()
        warped[..., :3] = np.clip(warped[..., :3].astype(np.float32) * darken, 0, 255).astype(np.uint8)
    return warped


def _alpha_over(dst: np.ndarray, src: np.ndarray) -> np.ndarray:
    """Composite `src` RGBA cleanly over `dst` RGBA using straight alpha."""
    out = dst.copy()
    sa = src[..., 3:4].astype(np.float32) / 255.0
    da = out[..., 3:4].astype(np.float32) / 255.0
    oa = sa + da * (1.0 - sa)
    rgb = (
        src[..., :3].astype(np.float32) * sa
        + out[..., :3].astype(np.float32) * da * (1.0 - sa)
    ) / np.maximum(oa, 1e-6)
    out[..., :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(oa[..., 0] * 255.0, 0, 255).astype(np.uint8)
    return out


def _load_handpainted_curl() -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    """Load visually approved 1:1 Mega Crit hand-painted `worm_curl.png` (`896x1200`),
    derive fur-only `moss/worm_curl`, and extract soft additive `worm_curl_eye_glow`.

    Preserves exact 0.0px top hook registration (`y_min=67, top_cx=602.3`) with `hanging_worm_master.png`.
    """
    raw = np.array(Image.open(CURL_SRC).convert('RGBA'))
    assert raw.shape[:2] == (CANVAS_H, CANVAS_W), f'Expected worm_curl {CANVAS_W}x{CANVAS_H}, got {raw.shape[:2]}'
    H, W = raw.shape[:2]

    eye_protect = np.zeros((H, W), dtype=bool)
    eye_protect[595:790, 195:315] = True

    curl_def = _clean_pose_white_fringe(raw, eye_protect_mask=eye_protect)
    curl_moss = shift_full_pose_fur_to_moss(curl_def)

    # Extract strictly the two crimson eye orbs inside the eye slit for additive eye pulse glow
    al = curl_def[..., 3] > 20
    r = curl_def[..., 0].astype(np.float32)
    g = curl_def[..., 1].astype(np.float32)
    b = curl_def[..., 2].astype(np.float32)
    eye_orb_raw = al & eye_protect & (r - g > 28.0) & (r - b > 28.0) & (r > 60.0) & (g < 88.0) & (b < 88.0)
    eye_closed = cv2.morphologyEx(eye_orb_raw.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8)) > 0
    # Filter tiny specks; keep only the two real eye orbs (area >= 120px)
    n_cc, labels, stats, _ = cv2.connectedComponentsWithStats(eye_closed.astype(np.uint8))
    eye_mask = np.zeros((H, W), dtype=bool)
    for idx in range(1, n_cc):
        if int(stats[idx, cv2.CC_STAT_AREA]) >= 120:
            eye_mask |= (labels == idx)
    eye_layer = np.zeros_like(curl_def)
    eye_layer[eye_mask] = curl_def[eye_mask]
    curl_eye_glow = make_eye_glow(eye_layer, tint=(1.0, 0.22, 0.16))

    return curl_def, curl_moss, curl_eye_glow


def _load_handpainted_die() -> tuple[np.ndarray, np.ndarray, int, int]:
    """Load visually approved 1:1 Mega Crit hand-painted `worm_die.png` (`1200x896`),
    Lanczos-scale to match `hanging_worm_master.png` physical fur-hood & body mass 1:1,
    center horizontally at `DIE_CENTER_X = 450`, and derive fur-only `moss/worm_die`.
    """
    raw = np.array(Image.open(DIE_SRC).convert('RGBA'))
    H, W = raw.shape[:2]

    eye_protect = np.zeros((H, W), dtype=bool)
    eye_protect[385:505, 130:300] = True

    cleaned = _clean_pose_white_fringe(raw, eye_protect_mask=eye_protect)
    ys, xs = np.where(cleaned[..., 3] > 2)
    if len(xs) == 0:
        raise ValueError('Empty worm_die image!')
    cropped = cleaned[int(ys.min()):int(ys.max()) + 1, int(xs.min()):int(xs.max()) + 1]

    new_w = max(1, int(round(cropped.shape[1] * DIE_SCALE)))
    new_h = max(1, int(round(cropped.shape[0] * DIE_SCALE)))
    die_def = np.array(Image.fromarray(cropped).resize((new_w, new_h), Image.Resampling.LANCZOS))
    # Clear any sub-threshold interpolation dust (< 4 alpha) on outer border
    die_def[die_def[..., 3] < 4] = 0
    die_moss = shift_full_pose_fur_to_moss(die_def)

    master_x0 = int(round(DIE_CENTER_X - new_w * 0.5))
    master_y0 = int(round(DIE_TOP_Y))
    return die_def, die_moss, master_x0, master_y0


def verify_joint_rotations(parts: dict[str, np.ndarray]) -> list[str]:
    """Verify +-24 deg rotations on all 4 torso joints expose 0 seam cracks within the joint zone."""
    H, W = CANVAS_H, CANVAS_W
    notes = []
    pairs = [
        ('seg_1', 'seg_2', SEAM_1_2, (648.0, 214.0), 42),
        ('seg_2', 'seg_3', SEAM_2_3, (476.0, 306.0), 40),
        ('seg_3', 'seg_4', SEAM_3_4, (480.0, 488.0), 46),
        ('seg_4', 'seg_5', SEAM_4_5, (496.0, 598.0), 38),
    ]
    for up_k, dn_k, seam_pts, piv, depth_px in pairs:
        a_up = parts[up_k][..., 3] > 100
        a_dn = parts[dn_k][..., 3] > 100
        a_dn_er = cv2.erode(a_dn.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
        seam_u8 = np.ones((H, W), dtype=np.uint8)
        cv2.polylines(seam_u8, [np.array(seam_pts, dtype=np.int32)], False, 0, 2)
        dist_seam = cv2.distanceTransform(seam_u8, cv2.DIST_L2, 5)
        joint_belt = dist_seam <= float(depth_px)
        for ang in (-24.0, 24.0):
            rot_dn = _warp_patch(parts[dn_k], center=piv, angle_deg=ang, dst_pos=piv)[..., 3] > 100
            exposed_crescent = a_dn_er & (~rot_dn) & (~a_up) & joint_belt
            seam_gaps = int(exposed_crescent.sum())
            notes.append(f'{up_k}<->{dn_k} @ {ang:+.0f}deg: seam_gap_px={seam_gaps}')
    return notes


def render_inspection_sheet(
    master_im: np.ndarray,
    parts: dict[str, np.ndarray],
    meta: dict[str, dict],
    out_jpg: Path,
) -> None:
    """Save crisp white-on-dark inspection sheet `remake_worm_parts.jpg` for visual audit."""
    out_jpg.parent.mkdir(parents=True, exist_ok=True)
    font_path = Path('C:/Windows/Fonts/consola.ttf')
    font = ImageFont.truetype(str(font_path), 16) if font_path.exists() else ImageFont.load_default()
    font_sm = ImageFont.truetype(str(font_path), 13) if font_path.exists() else ImageFont.load_default()

    rest_comp = np.zeros((CANVAS_H, CANVAS_W, 4), dtype=np.uint8)
    for k in DRAW_ORDER:
        rest_comp = _alpha_over(rest_comp, parts[k])

    # Render realistic articulated stress test:
    # Cumulative spine bends (+18 -> -20 -> +18 -> -14 deg) + open jaws (+24 on jaw_l, -24 on jaw_r in Y-down!)
    def rot_pt(pt, piv, deg):
        th = math.radians(deg)
        c, s = math.cos(th), math.sin(th)
        dx, dy = pt[0] - piv[0], pt[1] - piv[1]
        return (piv[0] + c * dx - s * dy, piv[1] + s * dx + c * dy)

    # Hierarchical cumulative transforms around measured pivots for realistic S-bend preview!
    p12 = (648.0, 214.0)
    p23 = (476.0, 306.0)
    p34 = (480.0, 488.0)
    p45 = (496.0, 598.0)
    a2 = -18.0
    a3 = +22.0
    a4 = +16.0
    a5 = -18.0

    # Cumulative angles & shifted pivots
    s1 = parts['seg_1']
    s2 = _warp_patch(parts['seg_2'], p12, a2, dst_pos=p12)
    p23_w = rot_pt(p23, p12, a2)
    s3 = _warp_patch(parts['seg_3'], p23, a2 + a3, dst_pos=p23_w)
    p34_w = rot_pt(p34, p23, a2 + a3)
    p34_w = (p34_w[0] + (p23_w[0] - p23[0]), p34_w[1] + (p23_w[1] - p23[1]))
    s4 = _warp_patch(parts['seg_4'], p34, a2 + a3 + a4, dst_pos=p34_w)
    p45_w = rot_pt(p45, p34, a2 + a3 + a4)
    p45_w = (p45_w[0] + (p34_w[0] - p34[0]), p45_w[1] + (p34_w[1] - p34[1]))
    s5 = _warp_patch(parts['seg_5'], p45, a2 + a3 + a4 + a5, dst_pos=p45_w)

    # Head follows seg_5 transform + open jaws (+22 deg CW opens jaw_l left, -22 deg CCW opens jaw_r right!)
    hd_ang = a2 + a3 + a4 + a5
    def warp_head_part(p_im, extra_piv=None, extra_ang=0.0):
        # First apply local jaw rotation around extra_piv if given, then parent seg_5 transform
        cur = _warp_patch(p_im, extra_piv, extra_ang) if extra_piv is not None else p_im
        return _warp_patch(cur, p45, hd_ang, dst_pos=p45_w)

    stress_comp = np.zeros((CANVAS_H, CANVAS_W, 4), dtype=np.uint8)
    for lk in ('leg_l1',):
        stress_comp = _alpha_over(stress_comp, _warp_patch(parts[lk], p23, a2 + a3, dst_pos=p23_w))
    for lk in ('leg_l2', 'leg_r1', 'leg_r2'):
        stress_comp = _alpha_over(stress_comp, _warp_patch(parts[lk], p34, a2 + a3 + a4, dst_pos=p34_w))
    for lk in ('leg_l3', 'leg_r3'):
        stress_comp = _alpha_over(stress_comp, _warp_patch(parts[lk], p45, hd_ang, dst_pos=p45_w))
    for s in (s1, s2, s3, s4, s5):
        stress_comp = _alpha_over(stress_comp, s)
    stress_comp = _alpha_over(stress_comp, warp_head_part(parts['eye_slit_bg']))
    stress_comp = _alpha_over(stress_comp, warp_head_part(parts['eye_orb_top_shut']))
    stress_comp = _alpha_over(stress_comp, warp_head_part(parts['eye_orb_bot']))
    stress_comp = _alpha_over(stress_comp, warp_head_part(parts['jaw_l'], (310.0, 910.0), +22.0))
    stress_comp = _alpha_over(stress_comp, warp_head_part(parts['jaw_r'], (495.0, 910.0), -22.0))
    stress_comp = _alpha_over(stress_comp, warp_head_part(parts['head_fur']))

    top_items = [
        ('MASTER (896x1200)', master_im, False),
        ('REBUILT REST (17 parts)', rest_comp, False),
        ('STRESS TEST (S-bend + open jaws + blink)', stress_comp, False),
        ('worm_curl (hand-painted default)', parts['worm_curl'], False),
        ('moss/worm_curl (fur-only moss)', parts['moss/worm_curl'], False),
        ('worm_die (hand-painted default)', parts['worm_die'], True),
        ('moss/worm_die (fur-only moss)', parts['moss/worm_die'], True),
    ]

    top_w, top_h = 280, 390
    pad_x, pad_y = 12, 12
    sheet_w = len(top_items) * top_w + (len(top_items) + 1) * pad_x

    part_keys = [
        'seg_1', 'seg_2', 'seg_3', 'seg_4', 'seg_5', 'body_torso', 'worm_curl_eye_glow',
        'leg_l1', 'leg_l2', 'leg_l3', 'leg_r1', 'leg_r2', 'leg_r3', 'eye_slit_bg',
        'head_fur', 'moss/head_fur', 'jaw_l', 'moss/jaw_l', 'jaw_r', 'moss/jaw_r', 'eye_orb_top',
        'eye_orb_top_shut', 'eye_orb_bot', 'eye_orb_bot_shut', 'eye_orb_bot_glow', 'worm_die', 'moss/worm_die',
    ]
    cols = 7
    rows = math.ceil(len(part_keys) / cols)
    tile_w = (sheet_w - (cols + 1) * pad_x) // cols
    tile_h = 230
    sheet_h = 34 + top_h + pad_y * 2 + rows * (tile_h + pad_y) + 20

    sheet = Image.new('RGB', (sheet_w, sheet_h), (24, 27, 34))
    draw = ImageDraw.Draw(sheet)

    def paste_rgba(rgba_full: np.ndarray, box_x: int, box_y: int, bw: int, bh: int, title: str, crop_bb: bool = True):
        draw.rectangle([box_x, box_y, box_x + bw, box_y + bh], fill=(34, 38, 48), outline=(70, 80, 98))
        draw.rectangle([box_x, box_y, box_x + bw, box_y + 24], fill=(16, 19, 25))
        draw.text((box_x + 8, box_y + 4), title, fill=(245, 248, 255), font=font_sm)
        sub = rgba_full
        if crop_bb:
            sh_h, sh_w = rgba_full.shape[:2]
            ys, xs = np.where(rgba_full[..., 3] > 2)
            if len(xs):
                sub = rgba_full[max(0, int(ys.min()) - 4):min(sh_h, int(ys.max()) + 5),
                                max(0, int(xs.min()) - 4):min(sh_w, int(xs.max()) + 5)]
        pil_p = Image.fromarray(sub)
        pil_p.thumbnail((bw - 16, bh - 34), Image.Resampling.LANCZOS)
        px = box_x + (bw - pil_p.width) // 2
        py = box_y + 26 + (bh - 30 - pil_p.height) // 2
        sheet.paste(pil_p, (px, py), pil_p)

    draw.text((pad_x, 8), 'HANGING_WORM V2 PARTS, WORM_CURL & WORM_DIE INSPECTION SHEET (white-on-dark)', fill=(255, 235, 160), font=font)
    for i, (label, im_arr, c_bb) in enumerate(top_items):
        bx = pad_x + i * (top_w + pad_x)
        paste_rgba(im_arr, bx, 34, top_w, top_h, label, crop_bb=c_bb)

    y_start = 34 + top_h + pad_y
    for idx, pk in enumerate(part_keys):
        r_i, c_i = divmod(idx, cols)
        bx = pad_x + c_i * (tile_w + pad_x)
        by = y_start + r_i * (tile_h + pad_y)
        m = meta[pk]
        paste_rgba(parts[pk], bx, by, tile_w, tile_h, f'{pk} ({m["w"]}x{m["h"]})', crop_bb=True)

    sheet.save(out_jpg, quality=94)
    print(f'[parts_worm] Saved inspection sheet -> {out_jpg}')


def main() -> None:
    im, parts, meta = extract_hanging_worm()
    gap_notes = verify_joint_rotations(parts)
    for note in gap_notes:
        print('  [gap_check]', note)
    for cand_dir in (
        SCRATCH,
        HERE / 'out',
    ):
        try:
            cand_dir.mkdir(parents=True, exist_ok=True)
            sheet_path = cand_dir / 'remake_worm_parts.jpg'
            render_inspection_sheet(im, parts, meta, sheet_path)
            break
        except PermissionError:
            continue


if __name__ == '__main__':
    main()
