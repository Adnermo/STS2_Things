"""Extract clean, overlap-inpainted Spine 4.2 cutout parts & Blade/Shield stamps for ThingsMisprintTypeImp.

Source (READ-ONLY, NEVER MODIFIED):
  STS2_Things/source_assets/monsters/misprint_type_imp/misprint_type_imp_hero_rgba.png

Outputs:
  STS2_Things/tools/MisprintTypeImpRig/parts/*.png + meta.json
  STS2_Things/tools/MisprintTypeImpRig/out/parts_sheet.png
"""
from __future__ import annotations

import json
import math
from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC = ROOT / 'source_assets/monsters/misprint_type_imp/misprint_type_imp_hero_rgba.png'
PARTS = HERE / 'parts'
OUT = HERE / 'out'
PARTS.mkdir(parents=True, exist_ok=True)
OUT.mkdir(parents=True, exist_ok=True)

# Exact perspective quad corners of the forehead movable-type stamp plate (TL, TR, BR, BL)
# Measured from misprint_type_imp_hero_rgba.png (1024x1024)
STAMP_QUAD = np.array([
    [422.5, 134.5],
    [564.5, 130.0],
    [544.5, 328.0],
    [404.5, 321.5],
], dtype=np.float32)


def poly_mask(w: int, h: int, pts: list[tuple[float, float]]) -> np.ndarray:
    im = Image.new('L', (w, h), 0)
    ImageDraw.Draw(im).polygon([(int(round(x)), int(round(y))) for x, y in pts], fill=255)
    return np.array(im) > 127


def poly_soft_mask(w: int, h: int, pts: list[tuple[float, float]], blur: float = 0.8) -> np.ndarray:
    im = Image.new('L', (w, h), 0)
    ImageDraw.Draw(im).polygon([(int(round(x)), int(round(y))) for x, y in pts], fill=255)
    if blur > 0:
        im = im.filter(ImageFilter.GaussianBlur(radius=blur))
    return np.array(im, dtype=np.float32) / 255.0


def save_part(name: str, rgba: np.ndarray, meta: dict, pad: int = 4) -> None:
    al = rgba[..., 3]
    ys, xs = np.where(al > 4)
    assert len(xs) > 0, f'Empty part: {name}'
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(rgba.shape[1], int(xs.max()) + 1 + pad)
    y1 = min(rgba.shape[0], int(ys.max()) + 1 + pad)
    crop = rgba[y0:y1, x0:x1]
    Image.fromarray(crop, 'RGBA').save(PARTS / f'{name}.png')
    meta[name] = {'x': x0, 'y': y0, 'w': int(x1 - x0), 'h': int(y1 - y0)}


def alpha_over(dst: np.ndarray, src: np.ndarray) -> np.ndarray:
    """Composite straight-alpha RGBA src over straight-alpha RGBA dst."""
    out = dst.astype(np.float32).copy()
    s = src.astype(np.float32)
    sa = s[..., 3:4] / 255.0
    da = out[..., 3:4] / 255.0
    oa = sa + da * (1.0 - sa)
    num = s[..., :3] * sa + out[..., :3] * da * (1.0 - sa)
    rgb = np.where(oa > 1e-5, num / np.maximum(oa, 1e-5), 0.0)
    out[..., :3] = np.clip(rgb, 0.0, 255.0)
    out[..., 3:4] = np.clip(oa * 255.0, 0.0, 255.0)
    return out.astype(np.uint8)


def fill_behind_only(part: np.ndarray, patch: np.ndarray) -> np.ndarray:
    """Composite patch strictly BEHIND existing opaque pixels of part (dst over src)."""
    return alpha_over(patch, part)


def paint_corrugated_tube(
    w: int,
    h: int,
    p0: tuple[float, float],
    p1: tuple[float, float],
    radius: float,
    rib_pitch: float = 11.0,
    base_rgb: tuple[int, int, int] = (72, 76, 84),
    hi_rgb: tuple[int, int, int] = (116, 122, 132),
    lo_rgb: tuple[int, int, int] = (40, 43, 49),
    light_dir: tuple[float, float] = (-0.55, -0.83),
) -> np.ndarray:
    """Synthesize a matte hand-painted corrugated flex-hose extension matching hero iron pipes."""
    out = np.zeros((h, w, 4), dtype=np.uint8)
    x0 = max(0, int(min(p0[0], p1[0]) - radius - 6))
    x1 = min(w, int(max(p0[0], p1[0]) + radius + 6))
    y0 = max(0, int(min(p0[1], p1[1]) - radius - 6))
    y1 = min(h, int(max(p0[1], p1[1]) + radius + 6))
    if x1 <= x0 or y1 <= y0:
        return out

    yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)
    dx = p1[0] - p0[0]
    dy = p1[1] - p0[1]
    L = max(math.hypot(dx, dy), 1e-5)
    ux, uy = dx / L, dy / L
    nx, ny = -uy, ux

    rx = xx - p0[0]
    ry = yy - p0[1]
    t = rx * ux + ry * uy
    d = rx * nx + ry * ny
    t_clamped = np.clip(t, 0.0, L)
    cx = p0[0] + ux * t_clamped
    cy = p0[1] + uy * t_clamped
    dist = np.hypot(xx - cx, yy - cy)

    # Slight corrugated scallop along tube radius
    rib_phase = (t / rib_pitch) * 2.0 * math.pi
    rib_wave = 0.5 + 0.5 * np.sin(rib_phase)
    eff_r = radius - 1.6 * (1.0 - rib_wave)

    alpha = np.clip((eff_r + 1.0 - dist) * 0.85, 0.0, 1.0)
    if not (alpha > 0.01).any():
        return out

    # Cylindrical normal shading from upper-left + corrugated rib grooves
    frac = np.clip(d / max(radius, 1.0), -1.0, 1.0)
    nz = np.sqrt(np.maximum(0.0, 1.0 - frac * frac))
    ndotl = np.clip(frac * (nx * light_dir[0] + ny * light_dir[1]) + nz * 0.65, -1.0, 1.0)
    shade = np.clip(0.45 + 0.35 * ndotl + 0.24 * (rib_wave - 0.45), 0.0, 1.0)

    # Subtle matte gouache dry-brush variation
    rng = np.random.default_rng(42)
    grain = rng.normal(0.0, 0.028, size=shade.shape).astype(np.float32)
    grain = cv2.GaussianBlur(grain, (3, 3), 0.7)
    shade = np.clip(shade + grain, 0.0, 1.0)

    lo = np.array(lo_rgb, dtype=np.float32)
    mid = np.array(base_rgb, dtype=np.float32)
    hi = np.array(hi_rgb, dtype=np.float32)
    rgb = np.where(
        shade[..., None] < 0.5,
        lo + (mid - lo) * (shade[..., None] * 2.0),
        mid + (hi - mid) * ((shade[..., None] - 0.5) * 2.0),
    )

    # Subtle dark local-color contour rim matching STS2 monster art
    rim = np.clip((dist - (eff_r - 3.2)) / 3.2, 0.0, 1.0)
    rgb = rgb * (1.0 - 0.42 * rim[..., None]) + lo * (0.42 * rim[..., None])

    out[y0:y1, x0:x1, :3] = np.clip(rgb, 0.0, 255.0).astype(np.uint8)
    out[y0:y1, x0:x1, 3] = np.clip(alpha * 255.0, 0.0, 255.0).astype(np.uint8)
    return out


def extract_stamp_blade_and_shield(src: np.ndarray) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    """Extract razor-clean stamp_blade, synthesize matching gouache stamp_shield, and return stamp alpha mask."""
    h, w = src.shape[:2]

    # Build exact rounded perspective quad mask refined by red plate chromaticity
    W_UV, H_UV = 320, 440
    dst_uv = np.array([
        [0.0, 0.0],
        [W_UV - 1.0, 0.0],
        [W_UV - 1.0, H_UV - 1.0],
        [0.0, H_UV - 1.0],
    ], dtype=np.float32)
    H_to_uv = cv2.getPerspectiveTransform(STAMP_QUAD, dst_uv)
    H_from_uv = cv2.getPerspectiveTransform(dst_uv, STAMP_QUAD)

    # Warp source stamp region to canonical flat UV space
    uv_src = cv2.warpPerspective(src, H_to_uv, (W_UV, H_UV), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)

    # Detect exact red-terracotta plate vs beige stone background in canonical UV space
    rgb_f = uv_src[..., :3].astype(np.float32)
    r, g, b = rgb_f[..., 0], rgb_f[..., 1], rgb_f[..., 2]
    # Stone is ochre/beige (R-G ~ 15..30, G-B ~ 30..50); terracotta stamp has R-G > 40 and R-B > 50
    red_score = (r - g) * 0.72 + (r - b) * 0.28
    plate_raw = (red_score > 40.5).astype(np.uint8) * 255

    # Clean morphological close/open + fill interior holes so entire plate (incl. dark bevel) is solid
    kernel = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9))
    plate_clean = cv2.morphologyEx(plate_raw, cv2.MORPH_CLOSE, kernel)
    plate_clean = cv2.morphologyEx(plate_clean, cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5)))

    # Keep largest connected component and fill any tiny interior dark carving gaps
    num_l, labels, stats, _ = cv2.connectedComponentsWithStats(plate_clean)
    best = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    plate_cc = (labels == best).astype(np.uint8) * 255
    contours, _ = cv2.findContours(plate_cc, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    plate_solid = np.zeros_like(plate_cc)
    cv2.drawContours(plate_solid, contours, -1, 255, thickness=-1)

    # Intersect with a clean rounded rectangle in UV space to eliminate any stray corner ochre pixels
    rr_im = Image.new('L', (W_UV, H_UV), 0)
    ImageDraw.Draw(rr_im).rounded_rectangle((4, 4, W_UV - 5, H_UV - 5), radius=18, fill=255)
    plate_solid = cv2.bitwise_and(plate_solid, np.array(rr_im))

    # Erode 1px then light 0.8px AA feather so zero beige stone fringe sticks to plate edge
    plate_eroded = cv2.erode(plate_solid, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3)))
    plate_alpha_uv = cv2.GaussianBlur(plate_eroded.astype(np.float32), (3, 3), 0.75)
    plate_alpha_uv = np.clip((plate_alpha_uv - 20.0) / 215.0, 0.0, 1.0)

    # Warp plate alpha mask back into hero canvas coordinates for stamp_blade
    stamp_alpha = cv2.warpPerspective(
        plate_alpha_uv, H_from_uv, (w, h), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0.0
    )
    stamp_alpha = np.clip(stamp_alpha, 0.0, 1.0)

    # Build clean stamp_blade.png directly from source pixels
    stamp_blade = np.zeros_like(src)
    m_sb = stamp_alpha > 0.02
    stamp_blade[m_sb, :3] = src[m_sb, :3]
    stamp_blade[m_sb, 3] = np.clip(stamp_alpha[m_sb] * 255.0, 0.0, 255.0).astype(np.uint8)

    # ------------------------------------------------------------------
    # Synthesize stamp_shield.png in canonical UV space from the EXACT
    # hand-painted gouache texture, lighting, and 3D bevel of stamp_blade!
    # ------------------------------------------------------------------
    # 1. Remove the carved blade groove in canonical UV space by smooth Navier-Stokes inpainting
    #    so we preserve the authentic hand-painted gouache brush texture, outer rim highlight, and thick right/bottom bevel!
    # Locate the central blade intaglio region (strictly inside face margin u in [52..252], v in [38..388])
    lum_uv = 0.299 * r + 0.587 * g + 0.114 * b
    # Measure smooth face luminance baseline using median filter on inner face
    inner_face = np.zeros((H_UV, W_UV), dtype=bool)
    inner_face[34:395, 42:262] = True
    # Blade groove is significantly darker OR has sharp highlight edge right inside central column
    blade_roi = np.zeros((H_UV, W_UV), dtype=np.uint8)
    # Tight polygon around the sword carving in canonical UV space (blade tip at top, crossguard mid-low, pommel low)
    sword_poly = np.array([
        [134, 38], [188, 38], [194, 224], [248, 226], [248, 278],
        [194, 288], [190, 404], [118, 404], [118, 288], [82, 276],
        [82, 224], [124, 224],
    ], dtype=np.int32)
    cv2.fillPoly(blade_roi, [sword_poly], 255)
    # Inpaint only where pixels differ from flat gouache face or inside sword_poly
    blank_uv_bgr = cv2.inpaint(
        cv2.cvtColor(uv_src[..., :3], cv2.COLOR_RGB2BGR),
        blade_roi,
        inpaintRadius=14,
        flags=cv2.INPAINT_TELEA,
    )
    blank_uv = cv2.cvtColor(blank_uv_bgr, cv2.COLOR_BGR2RGB).astype(np.float32)

    # Gentle organic matte gouache stroke smoothing strictly inside the inpainted sword center
    smooth_center = cv2.bilateralFilter(blank_uv.astype(np.uint8), 11, 26, 26).astype(np.float32)
    # Add fine matte brush paper grain sampled from the outer uncarved gouache face
    rng = np.random.default_rng(108)
    grain_uv = cv2.GaussianBlur(rng.normal(0.0, 2.4, (H_UV, W_UV)).astype(np.float32), (5, 5), 1.1)
    # Blend smoothly across sword_roi feathered mask
    roi_soft = cv2.GaussianBlur((blade_roi > 0).astype(np.float32), (17, 17), 5.0)[..., None]
    blank_uv = blank_uv * (1.0 - roi_soft) + (smooth_center + grain_uv[..., None]) * roi_soft

    # 2. Extract exact relative luminance of the blank gouache terracotta tablet
    #    Terracotta palette in hero:
    #      deep bevel/side shadow: lum ~ 48..75
    #      mid flat gouache face:  lum ~ 96..118
    #      top-left rim highlight: lum ~ 132..165
    bl_lum = 0.299 * blank_uv[..., 0] + 0.587 * blank_uv[..., 1] + 0.114 * blank_uv[..., 2]

    # Map normalized luminance cleanly to dusty cobalt-cerulean woodblock gouache ramp:
    #   #10294A (deepest bevel crevice) -> #173A66 (deep bevel/intaglio) -> #2A68B0 (face) -> #4E92DA (top-left rim highlight)
    stops_l = np.array([38.0, 66.0, 106.0, 138.0, 170.0], dtype=np.float32)
    stops_rgb = np.array([
        [15.0,  38.0,  68.0],  # deepest side crease
        [23.0,  58.0, 102.0],  # #173A66 deep bevel
        [42.0, 104.0, 176.0],  # #2A68B0 dusty cobalt-cerulean face
        [78.0, 146.0, 218.0],  # #4E92DA top-left rim highlight
        [114.0, 174.0, 232.0], # muted bright catch-edge
    ], dtype=np.float32)

    shield_uv = np.zeros((H_UV, W_UV, 3), dtype=np.float32)
    for c in range(3):
        shield_uv[..., c] = np.interp(bl_lum, stops_l, stops_rgb[:, c])

    # Subtle weathered stone dust warmth near lower bevel / edges (matching weathered terracotta ink block!)
    yy_uv, xx_uv = np.mgrid[0:H_UV, 0:W_UV].astype(np.float32)
    # Slight dusty desaturation variation so it looks hand-painted gouache, never flat plastic
    dust_noise = cv2.GaussianBlur(rng.normal(0.0, 1.0, (H_UV, W_UV)).astype(np.float32), (25, 25), 7.0)
    dust_amt = np.clip(0.06 + 0.08 * dust_noise, 0.0, 0.16)[..., None]
    warm_dust = np.array([76.0, 96.0, 122.0], dtype=np.float32)
    shield_uv = shield_uv * (1.0 - dust_amt) + warm_dust * dust_amt

    # 3. Carve an unmistakable, crisp intaglio KITE-SHIELD emblem matching the blade's exact carving depth & lighting!
    #    Center of usable front face (excluding right/bottom 3D side bevel thickness): cx=148, cy=208
    cx_s, cy_s = 148.0, 210.0

    def kite_shield_pts(cx: float, cy: float, sx: float, sy: float) -> np.ndarray:
        """Crisp heraldic pointed-top kite/heater shield matching shield_stamp_raw.png silhouette."""
        pts = [
            (0.00, -1.00),  # top center crest peak
            (0.46, -0.78),  # upper-right shoulder curve
            (0.86, -0.68),  # right shoulder corner
            (0.82, -0.18),  # upper right side
            (0.68,  0.26),  # mid-lower right taper
            (0.38,  0.66),  # lower-right curve
            (0.00,  1.02),  # bottom kite point
            (-0.38, 0.66),  # lower-left curve
            (-0.68, 0.26),  # mid-lower left taper
            (-0.82, -0.18), # upper left side
            (-0.86, -0.68), # left shoulder corner
            (-0.46, -0.78), # upper-left shoulder curve
        ]
        return np.array([(cx + px * sx, cy + py * sy) for px, py in pts], dtype=np.float32)

    # Outer carved intaglio shield recess + inner raised shield face + crisp central vertical ridge
    # (Gives huge silhouette readability even downscaled to 0.295x in-game!)
    outer_poly = kite_shield_pts(cx_s, cy_s, sx=90.0, sy=130.0)
    inner_poly = kite_shield_pts(cx_s, cy_s + 2.0, sx=56.0, sy=84.0)

    def poly_sdf(pts_f: np.ndarray) -> np.ndarray:
        """Signed distance field (positive inside, negative outside) on (H_UV, W_UV)."""
        m = np.zeros((H_UV, W_UV), dtype=np.uint8)
        cv2.fillPoly(m, [np.round(pts_f).astype(np.int32)], 255)
        d_in = cv2.distanceTransform(m, cv2.DIST_L2, 5)
        d_out = cv2.distanceTransform(255 - m, cv2.DIST_L2, 5)
        return d_in - d_out

    sdf_out = poly_sdf(outer_poly)
    sdf_in = poly_sdf(inner_poly)

    # Smooth heightfield H(x, y):
    #   0.0  = flat front face of cobalt tablet
    #  -1.0  = deeply carved intaglio channel (between outer & inner shield + recessed outer contour!)
    #  -0.38 = slightly recessed sculpted inner shield boss with crisp central vertical keel ridge!
    # This reads unmistakably as a carved intaglio kite-shield at both full res and 250px combat scale!
    rec_outer = np.clip((sdf_out + 1.5) / 10.0, 0.0, 1.0)
    rec_outer = rec_outer * rec_outer * (3.0 - 2.0 * rec_outer)

    boss_inner = np.clip((sdf_in + 1.0) / 11.0, 0.0, 1.0)
    boss_inner = boss_inner * boss_inner * (3.0 - 2.0 * boss_inner)

    # Subtle faceted keel ridge down the center of the inner shield (left facet catches light, right facet shaded)
    keel = np.clip(1.0 - np.abs(xx_uv - cx_s) / 48.0, 0.0, 1.0) * boss_inner
    height = -1.00 * rec_outer + 0.56 * boss_inner + 0.16 * keel

    # Compute surface normals from heightfield and light from UPPER-LEFT (-0.65, -0.76) — matching blade carving!
    gx = cv2.Sobel(height, cv2.CV_32F, 1, 0, ksize=5) / 16.0
    gy = cv2.Sobel(height, cv2.CV_32F, 0, 1, ksize=5) / 16.0
    # Upper-left light direction (from top-left toward bottom-right):
    # A wall sloping DOWN as we move right/down (gx < 0 or gy < 0 -> top/left inner wall of recess) faces AWAY from light -> SHADOW!
    # A wall sloping UP as we move right/down (gx > 0 or gy > 0 -> bottom/right inner lip of recess) faces TOWARD light -> HIGHLIGHT!
    slope_lit = gx * 0.64 + gy * 0.77

    # Deep intaglio recessed base darkening (especially in the deep outer channel around the shield boss)
    channel_mask = np.clip(rec_outer * (1.0 - 0.65 * boss_inner), 0.0, 1.0)
    deep_intaglio = np.array([17.0, 44.0, 82.0], dtype=np.float32)   # #112C52 / #173A66 deep carved cobalt
    crevice_dark  = np.array([11.0, 29.0, 56.0], dtype=np.float32)   # deepest cast shadow on top-left inner wall
    rim_highlight = np.array([98.0, 166.0, 232.0], dtype=np.float32) # #4E92DA+ crisp upper-left bevel catch-light

    # 1. Darken carved recess floor
    shield_uv = shield_uv * (1.0 - 0.68 * channel_mask[..., None]) + deep_intaglio * (0.68 * channel_mask[..., None])

    # 2. Inner shield boss: crisp heraldic two-tone left-lit / right-shaded relief (echoes shield_stamp_raw!)
    left_facet = np.clip((cx_s + 2.0 - xx_uv) / 6.0, 0.0, 1.0) * boss_inner
    right_facet = np.clip((xx_uv - cx_s + 2.0) / 6.0, 0.0, 1.0) * boss_inner
    boss_lit_col = np.array([62.0, 128.0, 198.0], dtype=np.float32)  # dusty cerulean lit facet
    boss_shd_col = np.array([29.0, 74.0, 132.0], dtype=np.float32)   # muted cobalt shaded facet
    shield_uv = shield_uv * (1.0 - 0.52 * left_facet[..., None]) + boss_lit_col * (0.52 * left_facet[..., None])
    shield_uv = shield_uv * (1.0 - 0.56 * right_facet[..., None]) + boss_shd_col * (0.56 * right_facet[..., None])

    # 3. Cast top-left inner wall deep shadow (shifted slightly down-right inside the outer carving)
    cast_shd = np.clip(-slope_lit * 3.6, 0.0, 1.0) * np.clip(rec_outer + 0.35 * (sdf_out > -4.0), 0.0, 1.0)
    shield_uv = shield_uv * (1.0 - 0.85 * cast_shd[..., None]) + crevice_dark * (0.85 * cast_shd[..., None])

    # 4. Crisp bottom-right inner catch-light lip + outer top-left boss highlight (matte gouache, ZERO neon!)
    catch_hi = np.clip(slope_lit * 2.8, 0.0, 1.0) * np.clip(rec_outer + 0.45 * (sdf_out > -5.0), 0.0, 1.0)
    shield_uv = shield_uv * (1.0 - 0.72 * catch_hi[..., None]) + rim_highlight * (0.72 * catch_hi[..., None])

    # 5. Subtle dry-brush hand-painted speckle & chisel grain across the carved shield
    speckle = cv2.GaussianBlur(rng.normal(0.0, 3.2, (H_UV, W_UV)).astype(np.float32), (3, 3), 0.6)
    shield_uv = np.clip(shield_uv + speckle[..., None] * rec_outer[..., None], 0.0, 255.0)

    # Warp shield tablet back to hero canvas using the EXACT same alpha silhouette as stamp_blade!
    shield_canvas_rgb = cv2.warpPerspective(
        shield_uv.astype(np.uint8), H_from_uv, (w, h), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE
    )
    stamp_shield = np.zeros_like(src)
    stamp_shield[m_sb, :3] = shield_canvas_rgb[m_sb]
    stamp_shield[m_sb, 3] = stamp_blade[m_sb, 3]

    return stamp_blade, stamp_shield, stamp_alpha


def paint_forehead_bezel(head_arr: np.ndarray, stamp_alpha: np.ndarray) -> np.ndarray:
    """Replace the forehead stamp area on head.png with a solid recessed dark weathered stone/iron bezel bed.

    Covers the entire stamp footprint cleanly so:
      - At rest (scaleX=1.0), stamp_blade / stamp_shield sits cleanly on top with zero red ghost edge!
      - During swap (scaleX -> 0.08), a solid dark mechanical revolving slot bed + central vertical spindle
        is visible behind the turning tablet — NEVER a hole or floating edge!
    """
    out = head_arr.copy()
    h, w = out.shape[:2]
    W_UV, H_UV = 320, 440
    dst_uv = np.array([
        [0.0, 0.0],
        [W_UV - 1.0, 0.0],
        [W_UV - 1.0, H_UV - 1.0],
        [0.0, H_UV - 1.0],
    ], dtype=np.float32)
    H_from_uv = cv2.getPerspectiveTransform(dst_uv, STAMP_QUAD)

    # Build recessed mechanical stone/iron slot in canonical UV space
    bezel = np.zeros((H_UV, W_UV, 3), dtype=np.float32)
    yy, xx = np.mgrid[0:H_UV, 0:W_UV].astype(np.float32)

    # Outer frame wall: dark weathered stone-iron (#4B4740)
    # Recessed cavity: deep slate-iron (#2A2B2E) with top-left cast wall shadow (#1B1C1E)
    # and bottom-right warm stone catch-ledge (#676054)
    bezel[:] = np.array([50.0, 48.0, 46.0], dtype=np.float32)

    # Deep recessed inner box (x in [24..288], y in [22..412])
    in_x = (xx >= 22) & (xx <= 290)
    in_y = (yy >= 20) & (yy <= 414)
    cavity = in_x & in_y
    bezel[cavity] = np.array([34.0, 35.0, 39.0], dtype=np.float32)

    # Top & left deep cast shadow inside recessed cavity (upper-left light)
    top_shd = cavity & (yy < 54)
    left_shd = cavity & (xx < 54)
    bezel[top_shd | left_shd] = np.array([22.0, 23.0, 26.0], dtype=np.float32)

    # Bottom & right inner stone ledge catching light
    bot_ledge = (yy >= 402) & (yy <= 426) & (xx >= 18) & (xx <= 300)
    right_ledge = (xx >= 278) & (xx <= 304) & (yy >= 18) & (yy <= 424)
    bezel[bot_ledge | right_ledge] = np.array([84.0, 77.0, 66.0], dtype=np.float32)

    # Subtle vertical iron axle rod & top/bottom brass pivot sockets right down the center (x=156)
    axle = cavity & (np.abs(xx - 156.0) < 9.5)
    axle_hi = cavity & (xx >= 149) & (xx <= 155)
    axle_lo = cavity & (xx > 157) & (xx <= 165)
    bezel[axle] = np.array([54.0, 56.0, 62.0], dtype=np.float32)
    bezel[axle_hi] = np.array([82.0, 84.0, 90.0], dtype=np.float32)
    bezel[axle_lo] = np.array([26.0, 27.0, 31.0], dtype=np.float32)

    # Subtle recessed horizontal back-plate ribs + matte gouache grain
    rib_y = ((yy > 70) & (yy < 370) & (((yy.astype(np.int32)) % 34) < 5)) & cavity & (~axle)
    bezel[rib_y] *= 0.82

    rng = np.random.default_rng(77)
    grain = cv2.GaussianBlur(rng.normal(0.0, 3.8, (H_UV, W_UV)).astype(np.float32), (3, 3), 0.7)
    bezel = np.clip(bezel + grain[..., None], 0.0, 255.0)
    bezel = cv2.GaussianBlur(bezel, (3, 3), 0.6)

    # Soft mask in canonical UV space slightly expanded (+2px) so zero red stamp halo survives on head.png!
    bezel_canvas = cv2.warpPerspective(
        bezel.astype(np.uint8), H_from_uv, (w, h), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE
    )
    # Dilate stamp_alpha slightly by 2px so every single red rim pixel on head.png is cleanly covered
    mask_u8 = np.clip(stamp_alpha * 255.0, 0, 255).astype(np.uint8)
    mask_dil = cv2.dilate(mask_u8, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5)))
    # Replace red-ish border pixels right outside too, keeping original ochre stone untouched
    m_blend = cv2.GaussianBlur(mask_dil.astype(np.float32) / 255.0, (5, 5), 1.1)
    # Clamp strictly to inside head alpha
    m_blend *= (out[..., 3] > 200).astype(np.float32)
    out[..., :3] = np.clip(
        out[..., :3].astype(np.float32) * (1.0 - m_blend[..., None]) + bezel_canvas.astype(np.float32) * m_blend[..., None],
        0.0, 255.0,
    ).astype(np.uint8)
    return out


def extract_optic_eye_and_visor(head_arr: np.ndarray, src: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    """Extract the peach-orange triangular optic (+ crisp recessed dark rim) onto `optic_eye.png`,
    and paint a seamless dark-slate inner visor cavity behind it on `head.png`.

    At rest `(0,0, sx=1, sy=1)`, compositing `optic_eye` over `head` reproduces the exact hero pixels.
    In motion, `optic_eye` can glance left/right/up/down, squint vertically, widen, or dim without ever
    exposing a hole or stale shadow rim.
    """
    h, w = src.shape[:2]
    # Locate the exact glowing peach-orange triangle inside the visor arch
    sub_mask = np.zeros((h, w), dtype=bool)
    sub_mask[415:525, 390:512] = True
    r = src[..., 0].astype(np.float32)
    g = src[..., 1].astype(np.float32)
    b = src[..., 2].astype(np.float32)
    peach = sub_mask & (r > 185.0) & ((r - b) > 42.0) & (g > 100.0) & (g < 215.0)

    # Keep largest connected component and fill any tiny interior gaps
    peach_u8 = peach.astype(np.uint8) * 255
    num_l, labels, stats, _ = cv2.connectedComponentsWithStats(peach_u8)
    best = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    tri_core = (labels == best).astype(np.uint8) * 255
    tri_core = cv2.morphologyEx(tri_core, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5)))

    # Dilate by 4px to include the crisp dark recessed chamfer border immediately hugging the triangle
    # (gives crisp silhouette contrast when gliding across the mid-slate visor metal!)
    tri_eye = cv2.dilate(tri_core, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9)))
    # Clip strictly above the vertical seam gap below y=514 so the visor seam stays on head.png
    visor_clip = poly_mask(w, h, [
        (453, 418), (506, 514), (498, 520), (402, 514), (394, 507),
    ])
    tri_eye = cv2.bitwise_and(tri_eye, visor_clip.astype(np.uint8) * 255)
    eye_alpha = cv2.GaussianBlur(tri_eye.astype(np.float32) / 255.0, (3, 3), 0.75)
    eye_alpha = np.clip((eye_alpha - 0.08) / 0.84, 0.0, 1.0)

    optic_eye = np.zeros_like(src)
    m_eye = eye_alpha > 0.02
    optic_eye[m_eye, :3] = src[m_eye, :3]
    optic_eye[m_eye, 3] = np.clip(eye_alpha[m_eye] * 255.0, 0.0, 255.0).astype(np.uint8)

    # Paint a clean, smooth matte dark-slate inner visor cavity behind the extracted optic on head_arr.
    # Dilate generously beyond tri_eye (+16px) so ZERO dark triangular shadow ghost remains when eye glides!
    cavity_inpaint = cv2.dilate(tri_core, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (35, 35)))
    # Keep strictly inside the dark-slate visor interior (never touch the outer stone arch rim!)
    visor_inner = poly_mask(w, h, [
        (414, 398), (456, 390), (492, 404), (512, 444), (516, 518),
        (492, 524), (404, 520), (382, 512), (386, 448),
    ])
    cavity_mask = cv2.bitwise_and(cavity_inpaint, visor_inner.astype(np.uint8) * 255)

    head_out = head_arr.copy()
    # Fit a smooth linear 2D plane to the clean unshadowed outer slate visor pixels
    ring_outer = cv2.dilate(cavity_mask, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (23, 23)))
    ring = (ring_outer > 0) & (cavity_mask == 0) & visor_inner
    # Exclude dark vertical seam around x in [438..454], y > 508 and dark outer arch rim pixels
    ring &= ~((np.arange(w)[None, :] >= 438) & (np.arange(w)[None, :] <= 454) & (np.arange(h)[:, None] >= 508))
    ring &= (src[..., 0] > 76) & (src[..., 2] > 80)
    ry, rx = np.where(ring)
    A_mat = np.stack([rx.astype(np.float32), ry.astype(np.float32), np.ones_like(rx, dtype=np.float32)], axis=1)
    yy, xx = np.mgrid[385:535, 375:525].astype(np.float32)
    slate_patch = np.zeros((150, 150, 3), dtype=np.float32)
    for c in range(3):
        vals = src[ry, rx, c].astype(np.float32)
        coef, *_ = np.linalg.lstsq(A_mat, vals, rcond=None)
        slate_patch[..., c] = coef[0] * xx + coef[1] * yy + coef[2]

    # Add subtle brushed gouache texture matching the real visor metal
    rng = np.random.default_rng(512)
    grain = cv2.GaussianBlur(rng.normal(0.0, 2.4, (150, 150)).astype(np.float32), (5, 5), 1.1)
    # Subtle soft concave darkening right in the recessed visor middle so it has authentic depth
    dist_c = np.hypot((xx - 452.0) / 56.0, (yy - 472.0) / 58.0)
    concave = np.clip(1.0 - 0.12 * np.exp(-dist_c * dist_c * 1.4), 0.86, 1.0)
    slate_patch = np.clip(slate_patch * concave[..., None] + grain[..., None], 0.0, 255.0)

    blend = cv2.GaussianBlur(cavity_mask[385:535, 375:525].astype(np.float32) / 255.0, (15, 15), 4.0)
    head_roi = head_out[385:535, 375:525, :3].astype(np.float32)
    head_out[385:535, 375:525, :3] = np.clip(
        head_roi * (1.0 - blend[..., None]) + slate_patch * blend[..., None],
        0.0, 255.0,
    ).astype(np.uint8)

    return head_out, optic_eye


def extract_chest_core_and_band(torso_arr: np.ndarray, src: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    """Extract the pale turquoise chest orb + recessed brass bezel ring onto `chest_core.png`,
    and paint a seamless curved bronze-trim-and-verdigris drum band behind it on `torso.png`.

    Enables true 2.5D cylindrical torso twist parallax (`chest_core` shifts +-15px & foreshortens!).
    """
    h, w = src.shape[:2]
    cx, cy = 496.5, 691.5
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dist = np.hypot(xx - cx, yy - cy)

    # Crisp circular mask matching the exact outer dark rim of the brass bezel (radius ~40.5px)
    core_alpha = np.clip((41.2 - dist) / 1.6, 0.0, 1.0)
    chest_core = np.zeros_like(src)
    m_core = core_alpha > 0.02
    chest_core[m_core, :3] = src[m_core, :3]
    chest_core[m_core, 3] = np.clip(core_alpha[m_core] * 255.0, 0.0, 255.0).astype(np.uint8)

    # Reconstruct the continuous curved horizontal bronze-and-verdigris band behind the bezel on torso_arr!
    # The torso drum bands curve gently downward toward x_mid = 497: y_curve(x) = y0 - k * (x - 497)^2
    # Measured from hero left (x=445) & right (x=548) of bezel:
    #   at x=445 / 548 (dx=52), band sits ~6px higher than at center x=497 -> k = 6.0 / (52^2) = 0.00222
    k_arc = 0.00222
    y0, y1 = 635, 755
    x0, x1 = 438, 558
    ny, nx = y1 - y0, x1 - x0

    # Sample clean left column strip (x in [444..452]) and right column strip (x in [541..549])
    # warped into flattened arc-corrected y_flat = y + k_arc * (x - cx)^2 so horizontal seams match cleanly!
    def sample_strip_profile(xs_range: range) -> np.ndarray:
        prof = np.zeros((ny, 3), dtype=np.float32)
        cnt = np.zeros((ny, 1), dtype=np.float32)
        for sx in xs_range:
            dy_arc = k_arc * (sx - cx) ** 2
            for yi in range(ny):
                y_world = y0 + yi - dy_arc
                yf = int(math.floor(y_world))
                frac = y_world - yf
                if 0 <= yf < h - 1:
                    c_val = src[yf, sx, :3].astype(np.float32) * (1.0 - frac) + src[yf + 1, sx, :3].astype(np.float32) * frac
                    prof[yi] += c_val
                    cnt[yi] += 1.0
        return prof / np.maximum(cnt, 1.0)

    prof_L = sample_strip_profile(range(445, 453))
    prof_R = sample_strip_profile(range(541, 549))

    # Synthesize the seamless curved drum band across x in [x0..x1]
    band_patch = np.zeros((ny, nx, 3), dtype=np.float32)
    for xi in range(nx):
        wx = x0 + xi
        u_lr = clamp_f((wx - 449.0) / (545.0 - 449.0), 0.0, 1.0)
        # Smooth cylindrical diffuse lighting boost slightly brighter toward center-left (upper-left key light)
        cyl_lit = 1.0 + 0.055 * math.sin(math.pi * u_lr)
        dy_arc = k_arc * (wx - cx) ** 2
        for yi in range(ny):
            y_flat = yi + dy_arc
            yf = int(math.floor(y_flat))
            frac = y_flat - yf
            yf0 = max(0, min(ny - 1, yf))
            yf1 = max(0, min(ny - 1, yf + 1))
            cL = prof_L[yf0] * (1.0 - frac) + prof_L[yf1] * frac
            cR = prof_R[yf0] * (1.0 - frac) + prof_R[yf1] * frac
            band_patch[yi, xi] = (cL * (1.0 - u_lr) + cR * u_lr) * cyl_lit

    # Add subtle weathered gouache dry-brush texture matching torso bronze/patina
    rng = np.random.default_rng(731)
    grain = cv2.GaussianBlur(rng.normal(0.0, 3.0, (ny, nx)).astype(np.float32), (5, 5), 1.2)
    band_patch = np.clip(band_patch + grain[..., None], 0.0, 255.0)

    # Blend smoothly across circular bezel footprint (r <= 47.5px) with wide 8px feather
    dist_roi = dist[y0:y1, x0:x1]
    m_rep = np.clip((47.5 - dist_roi) / 8.0, 0.0, 1.0)
    m_rep = m_rep * m_rep * (3.0 - 2.0 * m_rep)

    torso_out = torso_arr.copy()
    sub = torso_out[y0:y1, x0:x1, :3].astype(np.float32)
    torso_out[y0:y1, x0:x1, :3] = np.clip(
        sub * (1.0 - m_rep[..., None]) + band_patch * m_rep[..., None],
        0.0, 255.0,
    ).astype(np.uint8)
    return torso_out, chest_core


def clamp_f(v: float, lo: float, hi: float) -> float:
    return max(lo, min(hi, v))


def build_neck_collar(w: int, h: int, src: np.ndarray, m_head: np.ndarray, m_torso: np.ndarray) -> np.ndarray:
    """Build a dedicated ribbed mechanical hydraulic neck cylinder (`neck_collar.png`).

    Extends generously UP behind `head` (y=484..582) and DOWN behind `torso` front collar rim (y=582..646)
    so head hops, deep spring-compressions, and 35°+ tilts NEVER expose a neck gap!
    Preserves the exact original exposed dark neck shadow pixels between head and torso at rest.
    """
    yy, xx = np.mgrid[480:652, 392:664].astype(np.float32)
    ny, nx = yy.shape
    cx_n = 524.0
    # Slight trapezoid taper: wider at torso socket (half-width ~118 at y=640), slightly narrower under head (~104 at y=488)
    frac_y = np.clip((yy - 488.0) / (640.0 - 488.0), 0.0, 1.0)
    half_w = 104.0 + 16.0 * frac_y
    dx = xx - cx_n
    # Curved top and bottom ends matching cylinder perspective
    y_top = 486.0 + 8.0 * (dx / np.maximum(half_w, 1.0)) ** 2
    y_bot = 642.0 - 12.0 * (dx / np.maximum(half_w, 1.0)) ** 2

    inside_x = np.clip((half_w + 1.2 - np.abs(dx)) / 2.2, 0.0, 1.0)
    inside_y = np.clip((yy - y_top + 1.0) / 2.0, 0.0, 1.0) * np.clip((y_bot - yy + 1.0) / 2.0, 0.0, 1.0)
    alpha = inside_x * inside_y

    # Cylindrical horizontal rib curvature (bows gently downward in middle like the bronze collar lip)
    rib_y = yy - 10.0 * (1.0 - np.clip((dx / np.maximum(half_w, 1.0)) ** 2, 0.0, 1.0))
    rib_pitch = 13.0
    rib_wave = 0.5 + 0.5 * np.sin((rib_y / rib_pitch) * 2.0 * math.pi)
    # Dark weathered gunmetal iron shading with upper-left key light + cast shadow right under head chin
    u_x = np.clip(dx / np.maximum(half_w, 1.0), -1.0, 1.0)
    nz = np.sqrt(np.maximum(0.0, 1.0 - u_x * u_x))
    lit_x = np.clip(0.55 - 0.34 * u_x + 0.32 * nz, 0.22, 1.05)
    chin_shd = np.clip(0.58 + 0.42 * np.clip((yy - 548.0) / 52.0, 0.0, 1.0), 0.58, 1.0)
    shade = np.clip((0.32 + 0.46 * lit_x) * chin_shd + 0.24 * (rib_wave - 0.45), 0.0, 1.0)

    rng = np.random.default_rng(909)
    grain = cv2.GaussianBlur(rng.normal(0.0, 0.025, shade.shape).astype(np.float32), (3, 3), 0.7)
    shade = np.clip(shade + grain, 0.0, 1.0)

    lo = np.array([22.0, 25.0, 29.0], dtype=np.float32)
    mid = np.array([43.0, 47.0, 54.0], dtype=np.float32)
    hi = np.array([76.0, 82.0, 92.0], dtype=np.float32)
    rgb = np.where(
        shade[..., None] < 0.5,
        lo + (mid - lo) * (shade[..., None] * 2.0),
        mid + (hi - mid) * ((shade[..., None] - 0.5) * 2.0),
    )
    # Dark outer contour rim on left/right sides of neck cylinder
    rim = np.clip((np.abs(dx) - (half_w - 5.0)) / 5.0, 0.0, 1.0)
    rgb = rgb * (1.0 - 0.55 * rim[..., None]) + lo * (0.55 * rim[..., None])

    neck_arr = np.zeros((h, w, 4), dtype=np.uint8)
    neck_arr[480:652, 392:664, :3] = np.clip(rgb, 0.0, 255.0).astype(np.uint8)
    neck_arr[480:652, 392:664, 3] = np.clip(alpha * 255.0, 0.0, 255.0).astype(np.uint8)

    # Preserve exact original exposed dark iron neck pixels from hero (strictly excluding golden bronze collar!)
    alpha_ok = src[..., 3] > 6
    is_dark_iron = (src[..., 0].astype(np.int16) < 76) & ((src[..., 0].astype(np.int16) - src[..., 2].astype(np.int16)) < 18)
    m_exposed_neck = alpha_ok & is_dark_iron & (~m_head) & (~m_torso) & poly_mask(w, h, [
        (410, 556), (636, 554), (636, 598), (410, 598),
    ])
    neck_orig = np.zeros_like(src)
    neck_orig[m_exposed_neck] = src[m_exposed_neck]
    # Composite original exposed neck pixels cleanly on top of the synthesized extended cylinder
    return alpha_over(neck_arr, neck_orig)


def make_optic_glow(w: int, h: int) -> np.ndarray:
    """Restrained soft peach-amber triangular halo centered on the flat-edged optic (452, 480)."""
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    # Outer soft warm peach-orange halo
    d.polygon([(453, 408), (516, 522), (392, 518)], fill=(255, 148, 92, 130))
    # Inner focused triangle glow
    d.polygon([(453, 430), (496, 510), (410, 507)], fill=(255, 198, 146, 210))
    im = im.filter(ImageFilter.GaussianBlur(radius=14))
    dc = ImageDraw.Draw(im)
    dc.polygon([(453, 444), (482, 502), (422, 500)], fill=(255, 224, 188, 125))
    im = im.filter(ImageFilter.GaussianBlur(radius=4))
    return np.array(im)


def make_core_glow(w: int, h: int) -> np.ndarray:
    """Restrained soft icy-cyan circular glow centered on chest core orb (497, 692)."""
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx, cy = 497, 692
    d.ellipse((cx - 52, cy - 52, cx + 52, cy + 52), fill=(96, 214, 232, 115))
    d.ellipse((cx - 30, cy - 30, cx + 30, cy + 30), fill=(172, 242, 250, 195))
    im = im.filter(ImageFilter.GaussianBlur(radius=13))
    dc = ImageDraw.Draw(im)
    dc.ellipse((cx - 16, cy - 16, cx + 16, cy + 16), fill=(224, 252, 255, 140))
    im = im.filter(ImageFilter.GaussianBlur(radius=4))
    return np.array(im)


def make_ink_splash(
    w: int,
    h: int,
    center: tuple[int, int],
    main_rgb: tuple[int, int, int],
    dark_rgb: tuple[int, int, int],
    hi_rgb: tuple[int, int, int],
    seed: int,
) -> np.ndarray:
    """Matte hand-painted woodblock ink splatter (NOT neon glow!) for slam/press/swap bursts."""
    rng = np.random.default_rng(seed)
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx, cy = center

    # 1. Dynamic radial woodblock ink streaks & hand-painted brush droplets
    for ang_deg, r0, r1, w0, w1 in [
        (-168, 28, 148, 22, 5),
        (-138, 24, 165, 26, 6),
        (-102, 22, 134, 18, 4),
        (-62,  26, 128, 16, 4),
        (165,  24, 142, 20, 5),
        (132,  28, 118, 15, 4),
        (42,   30, 108, 14, 4),
        (-24,  28, 114, 15, 4),
    ]:
        rad = math.radians(ang_deg)
        nx, ny = -math.sin(rad), math.cos(rad)
        p_a = (cx + math.cos(rad) * r0 + nx * w0 * 0.5, cy + math.sin(rad) * r0 + ny * w0 * 0.5)
        p_b = (cx + math.cos(rad) * r0 - nx * w0 * 0.5, cy + math.sin(rad) * r0 - ny * w0 * 0.5)
        p_c = (cx + math.cos(rad) * r1 - nx * w1 * 0.5, cy + math.sin(rad) * r1 - ny * w1 * 0.5)
        p_d = (cx + math.cos(rad) * r1 + nx * w1 * 0.5, cy + math.sin(rad) * r1 + ny * w1 * 0.5)
        # Outer darker ink shadow edge + core matte gouache body
        d.polygon([p_a, p_b, p_c, p_d], fill=(*dark_rgb, 232))
        d.ellipse(
            (cx + math.cos(rad) * r1 - w1 * 1.4, cy + math.sin(rad) * r1 - w1 * 1.4,
             cx + math.cos(rad) * r1 + w1 * 1.4, cy + math.sin(rad) * r1 + w1 * 1.4),
            fill=(*main_rgb, 238),
        )
        # Inner slightly lighter gouache ridge
        mid_r = r0 + (r1 - r0) * 0.52
        d.ellipse(
            (cx + math.cos(rad) * mid_r - w0 * 0.42, cy + math.sin(rad) * mid_r - w0 * 0.42,
             cx + math.cos(rad) * mid_r + w0 * 0.42, cy + math.sin(rad) * mid_r + w0 * 0.42),
            fill=(*main_rgb, 240),
        )

    # 2. Central chunky woodblock splatter core + dry-brush scattered droplets
    d.ellipse((cx - 46, cy - 42, cx + 46, cy + 42), fill=(*dark_rgb, 226))
    d.ellipse((cx - 38, cy - 35, cx + 34, cy + 32), fill=(*main_rgb, 238))
    d.ellipse((cx - 24, cy - 24, cx + 10, cy + 8), fill=(*hi_rgb, 185))

    for _ in range(28):
        ang = rng.uniform(0, math.tau)
        dist = rng.uniform(52, 182)
        rr = rng.uniform(4.0, 14.5)
        dx = cx + math.cos(ang) * dist
        dy = cy + math.sin(ang) * dist
        col = main_rgb if rng.random() > 0.35 else dark_rgb
        d.ellipse((dx - rr, dy - rr * 0.85, dx + rr, dy + rr * 0.85), fill=(*col, int(rng.uniform(195, 242))))

    # Subtle paper-edge crisp softening (no neon halo!)
    arr = np.array(im, dtype=np.float32)
    grain = cv2.GaussianBlur(rng.normal(0.0, 7.5, (h, w)).astype(np.float32), (3, 3), 0.7)
    arr[..., :3] = np.clip(arr[..., :3] + grain[..., None], 0.0, 255.0)
    # Crisp 0.8px anti-alias on alpha only
    arr[..., 3] = cv2.GaussianBlur(arr[..., 3], (3, 3), 0.7)
    return arr.astype(np.uint8)


def main() -> None:
    # Clean any stale leftover part PNGs from earlier aborted draft
    for old_png in PARTS.glob('*.png'):
        old_png.unlink()

    src = np.array(Image.open(SRC).convert('RGBA'))
    h, w = src.shape[:2]
    alpha_ok = src[..., 3] > 6

    # ------------------------------------------------------------------
    # 1. Forehead movable-type stamp plates: Blade (exact cutout) + Shield (cobalt intaglio)
    # ------------------------------------------------------------------
    stamp_blade, stamp_shield, stamp_alpha = extract_stamp_blade_and_shield(src)

    # ------------------------------------------------------------------
    # 2. Head: weathered stone type-block + dark arched visor (cavity inpainted)
    #          + separate movable `optic_eye` + recessed dark bezel bed behind stamp!
    # ------------------------------------------------------------------
    m_head = alpha_ok & poly_mask(w, h, [
        (320, 78), (668, 76), (795, 178), (762, 535),
        (736, 545), (676, 558), (618, 566), (558, 574),
        (518, 576), (484, 571), (455, 560), (350, 556),
        (298, 542), (305, 340),
    ])
    head_arr = np.zeros_like(src)
    head_arr[m_head] = src[m_head]
    head_arr = paint_forehead_bezel(head_arr, stamp_alpha)
    head_arr, optic_eye = extract_optic_eye_and_visor(head_arr, src)

    # ------------------------------------------------------------------
    # 3. Far Arm (`arm_roller`) & Rigid Ink Brayer (`roller_drum`)
    #    Cleanly split at brass mitten grip:
    #      - `arm_roller`: corrugated arm (extended into torso) + brass gauntlet + brass mitten fist
    #      - `roller_drum`: wooden handle (butt + inner grip shaft + lower neck) + brass yoke + charcoal ink drum!
    #    Layer order: roller_drum BEHIND arm_roller -> mitten fingers naturally grip over wooden handle!
    # ------------------------------------------------------------------
    # Wooden handle butt poking out upper-right behind mitten thumb: (286..334, 720..774)
    m_handle_butt = alpha_ok & poly_mask(w, h, [
        (292, 742), (318, 720), (336, 732), (315, 774), (294, 770),
    ])
    # Main ink roller yoke + cylinder + lower handle stem below brass fingers
    m_roller_main = alpha_ok & poly_mask(w, h, [
        (98, 760), (206, 764), (235, 792), (266, 798), (275, 816),
        (334, 845), (334, 946), (98, 946),
    ])
    m_roller_drum = m_roller_main | m_handle_butt
    roller_drum = np.zeros_like(src)
    roller_drum[m_roller_drum] = src[m_roller_drum]
    # Connect wooden handle continuously behind the brass mitten fist from butt (312, 742) -> ferrule (238, 798)
    wood_shaft = paint_corrugated_tube(
        w, h, p0=(310, 742), p1=(242, 796), radius=14.5, rib_pitch=90.0,
        base_rgb=(116, 70, 48), hi_rgb=(162, 106, 74), lo_rgb=(74, 42, 28),
    )
    roller_drum = fill_behind_only(roller_drum, wood_shaft)

    # Far arm (`arm_roller`): everything on screen-left of torso left contour excluding head & roller_drum
    m_arm_roller = alpha_ok & poly_mask(w, h, [
        (196, 622), (280, 560), (356, 566), (352, 626), (355, 668),
        (332, 730), (296, 762), (294, 814), (200, 814),
    ]) & (~m_head) & (~m_roller_drum)
    arm_roller = np.zeros_like(src)
    arm_roller[m_arm_roller] = src[m_arm_roller]
    # Extend corrugated arm generously inward behind torso left flank (330, 612) -> (426, 620) for 2.5D shoulder depth shift
    ext_arm_roller = paint_corrugated_tube(
        w, h, p0=(330, 612), p1=(426, 620), radius=30.0, rib_pitch=11.0,
        base_rgb=(54, 58, 66), hi_rgb=(88, 94, 106), lo_rgb=(28, 31, 37),
    )
    arm_roller = fill_behind_only(arm_roller, ext_arm_roller)

    # ------------------------------------------------------------------
    # 4. Far Leg (screen-left corrugated leg + far left-facing boot)
    #    Strictly clear of roller_drum (x >= 336) & extended upward behind bronze pelvis!
    # ------------------------------------------------------------------
    m_leg_far = alpha_ok & poly_mask(w, h, [
        (336, 855), (398, 850), (398, 788), (464, 810), (478, 860), (480, 956), (336, 956),
    ]) & (~m_roller_drum)
    leg_far = np.zeros_like(src)
    leg_far[m_leg_far] = src[m_leg_far]
    ext_leg_far = paint_corrugated_tube(
        w, h, p0=(434, 734), p1=(429, 822), radius=30.5, rib_pitch=11.5,
        base_rgb=(54, 58, 66), hi_rgb=(88, 94, 106), lo_rgb=(28, 31, 37),
    )
    leg_far = fill_behind_only(leg_far, ext_leg_far)

    # ------------------------------------------------------------------
    # 5. Near Leg (screen-right corrugated leg + near left-facing boot)
    #    Fix tiny transparent cutout notch at (665..688, 839..849) & extend upward into pelvis!
    # ------------------------------------------------------------------
    m_leg_near = alpha_ok & poly_mask(w, h, [
        (555, 855), (610, 845), (608, 804), (674, 774), (694, 835), (696, 958), (555, 958),
    ])
    leg_near = np.zeros_like(src)
    leg_near[m_leg_near] = src[m_leg_near]
    # Cleanly patch the tiny transparent notch at (665..688, 839..849) on the near ankle hose
    ext_leg_near_notch = paint_corrugated_tube(
        w, h, p0=(645, 795), p1=(655, 862), radius=30.0, rib_pitch=11.0,
        base_rgb=(52, 57, 65), hi_rgb=(84, 90, 102), lo_rgb=(26, 29, 35),
    )
    leg_near = fill_behind_only(leg_near, ext_leg_near_notch)
    # Extend upper corrugated leg cleanly behind torso pelvis
    ext_leg_near_top = paint_corrugated_tube(
        w, h, p0=(634, 730), p1=(648, 818), radius=31.0, rib_pitch=11.5,
        base_rgb=(52, 57, 65), hi_rgb=(84, 90, 102), lo_rgb=(26, 29, 35),
    )
    leg_near = fill_behind_only(leg_near, ext_leg_near_top)

    # ------------------------------------------------------------------
    # 6. Torso (`torso.png`), Separate `chest_core.png`, & Separate `neck_collar.png`
    #    - Torso upper lip follows the exact curved bronze collar rim so `neck_collar` sits
    #      cleanly behind both `torso` front lip and `head`!
    #    - `chest_core` (cyan orb + brass bezel) extracted cleanly for real 2.5D chest twist parallax,
    #      leaving a seamless bronze-trim-and-verdigris band behind it on `torso.png`!
    #    - Dark recessed shoulder socket cups tucked behind both arm roots so gaps NEVER appear!
    # ------------------------------------------------------------------
    m_torso = alpha_ok & poly_mask(w, h, [
        (354, 550), (380, 556), (406, 565), (434, 578), (464, 588),
        (502, 595), (546, 595), (586, 587), (622, 574), (652, 563),
        (684, 552), (704, 550),
        (716, 616), (714, 690), (698, 745),
        (672, 776), (626, 804), (566, 825), (488, 825), (434, 808),
        (386, 774), (360, 725), (348, 665), (348, 600),
    ]) & (~m_head)
    torso_arr = np.zeros_like(src)
    torso_arr[m_torso] = src[m_torso]
    torso_arr, chest_core = extract_chest_core_and_band(torso_arr, src)

    # Dark circular recessed shoulder socket caps tucked cleanly into both flanks of torso
    sock = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    sdr = ImageDraw.Draw(sock)
    sdr.ellipse((326, 572, 396, 650), fill=(36, 40, 46, 255))
    sdr.ellipse((668, 566, 726, 648), fill=(36, 40, 46, 255))
    sdr.arc((672, 568, 724, 646), start=110, end=250, fill=(104, 84, 52, 255), width=6)
    torso_arr = fill_behind_only(torso_arr, np.array(sock))

    # Separate hydraulic ribbed mechanical neck cylinder (`neck_collar.png`)
    neck_collar = build_neck_collar(w, h, src, m_head, m_torso)

    # ------------------------------------------------------------------
    # 7. Near Arm (`arm_stamp`): screen-right corrugated arm + brass gauntlet + mitten + red-pad hand stamp!
    #    Strictly excludes torso bronze edge (`~m_torso`) & tucked smoothly with dark corrugated shoulder ball!
    # ------------------------------------------------------------------
    m_arm_stamp = alpha_ok & poly_mask(w, h, [
        (706, 562), (765, 562), (885, 650), (885, 890),
        (710, 890), (705, 765), (724, 682), (722, 650),
    ]) & (~m_head) & (~m_torso) & (~m_leg_near)
    arm_stamp = np.zeros_like(src)
    arm_stamp[m_arm_stamp] = src[m_arm_stamp]
    ext_arm_stamp = paint_corrugated_tube(
        w, h, p0=(672, 600), p1=(726, 608), radius=30.0, rib_pitch=11.0,
        base_rgb=(54, 58, 66), hi_rgb=(86, 92, 104), lo_rgb=(28, 31, 37),
    )
    arm_stamp = fill_behind_only(arm_stamp, ext_arm_stamp)

    # ------------------------------------------------------------------
    # 8. Ground shadow, restrained additive glows, and matte woodblock ink splashes
    # ------------------------------------------------------------------
    sh_im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(sh_im).ellipse((292, 922, 722, 978), fill=(24, 19, 16, 150))
    sh_im = sh_im.filter(ImageFilter.GaussianBlur(radius=16))
    ground_shadow = np.array(sh_im)

    optic_glow = make_optic_glow(w, h)
    core_glow = make_core_glow(w, h)

    # Matte vermilion & cobalt woodblock ink splashes centered at forehead stamp / impact burst center (485, 229)
    ink_splash_blade = make_ink_splash(
        w, h, center=(485, 229),
        main_rgb=(176, 66, 44), dark_rgb=(112, 36, 24), hi_rgb=(210, 108, 82), seed=21,
    )
    ink_splash_shield = make_ink_splash(
        w, h, center=(485, 229),
        main_rgb=(42, 104, 176), dark_rgb=(23, 58, 102), hi_rgb=(78, 146, 218), seed=37,
    )

    # ------------------------------------------------------------------
    # 9. Save all 17 parts + meta.json
    # ------------------------------------------------------------------
    meta: dict[str, dict[str, int]] = {}
    ordered_parts = [
        ('ground_shadow', ground_shadow),
        ('leg_far', leg_far),
        ('leg_near', leg_near),
        ('roller_drum', roller_drum),
        ('arm_roller', arm_roller),
        ('neck_collar', neck_collar),
        ('torso', torso_arr),
        ('chest_core', chest_core),
        ('head', head_arr),
        ('optic_eye', optic_eye),
        ('optic_glow', optic_glow),
        ('core_glow', core_glow),
        ('stamp_blade', stamp_blade),
        ('stamp_shield', stamp_shield),
        ('arm_stamp', arm_stamp),
        ('ink_splash_blade', ink_splash_blade),
        ('ink_splash_shield', ink_splash_shield),
    ]
    for pname, arr in ordered_parts:
        save_part(pname, arr, meta)

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Extracted {len(meta)} misprint_type_imp parts -> {PARTS}')

    # ------------------------------------------------------------------
    # 10. Render comprehensive audit sheet (`out/parts_sheet.png`)
    #     Row 0: Source Hero | Recon Blade | Recon Shield | Cavities (No Eye/Core/Stamp) | Zoom Blade vs Shield
    #     Rows 1-4: Every individual extracted part on slate tiles
    # ------------------------------------------------------------------
    def compose_stack(names: list[str]) -> Image.Image:
        canvas = np.zeros((h, w, 4), dtype=np.uint8)
        part_map = dict(ordered_parts)
        for n in names:
            canvas = alpha_over(canvas, part_map[n])
        return Image.fromarray(canvas, 'RGBA')

    recon_blade = compose_stack([
        'ground_shadow', 'leg_far', 'leg_near', 'roller_drum', 'arm_roller',
        'neck_collar', 'torso', 'chest_core', 'head', 'optic_eye', 'stamp_blade', 'arm_stamp',
    ])
    recon_shield = compose_stack([
        'ground_shadow', 'leg_far', 'leg_near', 'roller_drum', 'arm_roller',
        'neck_collar', 'torso', 'chest_core', 'head', 'optic_eye', 'stamp_shield', 'arm_stamp',
    ])
    recon_cavities = compose_stack([
        'ground_shadow', 'leg_far', 'leg_near', 'roller_drum', 'arm_roller',
        'neck_collar', 'torso', 'head', 'arm_stamp',
    ])

    # Pixel-fidelity sanity check on visible foreground (excluding ground shadow):
    recon_fg = compose_stack([
        'leg_far', 'leg_near', 'roller_drum', 'arm_roller',
        'neck_collar', 'torso', 'chest_core', 'head', 'optic_eye', 'stamp_blade', 'arm_stamp',
    ])
    rf = np.array(recon_fg, dtype=np.float32)
    sf = src.astype(np.float32)
    fg_mask = sf[..., 3] > 200
    mae = float(np.mean(np.abs(rf[fg_mask, :3] - sf[fg_mask, :3])))
    print(f'Rest reconstruction foreground RGB MAE vs hero = {mae:.3f} (0 = pixel exact)')

    TW, TH = 340, 340
    # Row 0 (5 comparison tiles) + 17 parts in 4 rows of 5 = 5 rows total (1700x1700)
    sheet = Image.new('RGB', (TW * 5, TH * 5), (24, 28, 36))
    dr = ImageDraw.Draw(sheet)

    def paste_fit(img_rgba: Image.Image, col_i: int, row_i: int, label: str, bg=(34, 38, 48)) -> None:
        x0, y0 = col_i * TW, row_i * TH
        tile = Image.new('RGBA', (TW, TH), (*bg, 255))
        im = img_rgba
        scale = min((TW - 28) / max(im.width, 1), (TH - 44) / max(im.height, 1))
        nw, nh = max(1, int(round(im.width * scale))), max(1, int(round(im.height * scale)))
        resized = im.resize((nw, nh), Image.LANCZOS)
        tile.alpha_composite(resized, ((TW - nw) // 2, 32 + (TH - 36 - nh) // 2))
        sheet.paste(tile.convert('RGB'), (x0, y0))
        dr.rectangle((x0 + 4, y0 + 4, x0 + TW - 4, y0 + 28), fill=(16, 19, 25))
        dr.text((x0 + 10, y0 + 10), label, fill=(250, 232, 165))
        dr.rectangle((x0, y0, x0 + TW - 1, y0 + TH - 1), outline=(62, 68, 82))

    # Row 0: Full reconstructions & cavity check
    paste_fit(Image.fromarray(src, 'RGBA').crop((95, 75, 895, 975)), 0, 0, 'SOURCE HERO (Blade)')
    paste_fit(recon_blade.crop((95, 75, 895, 975)), 1, 0, f'RECON: BLADE (MAE {mae:.2f})')
    paste_fit(recon_shield.crop((95, 75, 895, 975)), 2, 0, 'RECON: SHIELD (Rest)')
    paste_fit(recon_cavities.crop((95, 75, 895, 975)), 3, 0, 'CAVITIES (No Eye/Core/Stamp)')
    # Zoomed 2.5D parallax & visor cavity check tile (head visor + torso band without overlays!)
    cmp_tile = Image.new('RGBA', (440, 300), (34, 38, 48, 255))
    visor_empty = Image.fromarray(head_arr, 'RGBA').crop((345, 375, 555, 565))
    chest_empty = Image.fromarray(torso_arr, 'RGBA').crop((395, 595, 605, 785))
    cmp_tile.alpha_composite(visor_empty, (6, 55))
    cmp_tile.alpha_composite(chest_empty, (224, 55))
    paste_fit(cmp_tile, 4, 0, 'ZOOM: VISOR & CHEST BACKINGS')

    # Rows 1..4: Every extracted part cropped tightly
    for idx, (pname, _) in enumerate(ordered_parts):
        r = 1 + idx // 5
        c = idx % 5
        pim = Image.open(PARTS / f'{pname}.png').convert('RGBA')
        info = meta[pname]
        paste_fit(pim, c, r, f'{pname} ({info["w"]}x{info["h"]})')

    out_sheet = OUT / 'parts_sheet.png'
    sheet.save(out_sheet)
    print(f'Saved audit sheet -> {out_sheet}')


if __name__ == '__main__':
    main()
