#!/usr/bin/env python3
"""
Cut, align, color-grade, and pack layered runtime textures for the Act 3
Journey Railway Line exclusive treasure chest: 《海风黄铜行李箱》.

Inputs (first-hand archived source art):
  source_assets/treasure/rail_chest/raw_trunk_closed.jpg
  source_assets/treasure/rail_chest/raw_platform_pool.jpg
  source_assets/treasure/rail_chest/raw_velvet_lining.jpg
  source_assets/treasure/rail_chest/raw_ticket_props.jpg

Outputs (runtime PNGs under images/rooms/journey_rail_treasure/):
  platform_pool.png
  trunk_closed.png
  trunk_stroke.png
  trunk_base.png
  trunk_interior_cavity.png
  trunk_lid_closed.png
  trunk_lid_open.png
  trunk_strap_left.png
  trunk_strap_right.png
  ticket_tag_hanging.png
  ticket_burst_ochre.png
  ticket_burst_coral.png
  ticket_burst_teal.png
  chest_shine.png

Also writes a dark+light alpha & seam verification contact sheet to scratch dir.
"""

from __future__ import annotations

import json
import math
import os
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter
from scipy import ndimage

ROOT = Path(r"d:\Things\Things-Workspace\STS2_Things")
SRC_DIR = ROOT / "source_assets" / "treasure" / "rail_chest"
OUT_DIR = ROOT / "images" / "rooms" / "journey_rail_treasure"
SCRATCH_DIR = Path(
    r"C:\Users\adner\.gemini\antigravity\brain\61228bbe-2d9b-42ad-922a-ec443fb2b252\scratch\rail_chest"
)

# Unified high-res working canvas before final crisp downscale.
# raw_trunk_closed.jpg (1376 x 768) is placed at (PAD_X, PAD_TOP) so the open
# barrel lid has ample vertical & right-side headroom without clipping.
RAW_W, RAW_H = 1376, 768
PAD_X = 64
PAD_TOP = 260
PAD_BOT = 44
WORK_W = RAW_W + PAD_X * 2 + 120   # 1624
WORK_H = RAW_H + PAD_TOP + PAD_BOT  # 1072

# Final runtime scale (~0.75 -> 1218 x 804; cleanly cropped & supersampled for 1080p).
FINAL_SCALE = 0.75
OUT_W = int(round(WORK_W * FINAL_SCALE))
OUT_H = int(round(WORK_H * FINAL_SCALE))

# Measured exact brass lip seam landmarks in raw_trunk_closed.jpg coords:
P_FL_RAW = np.array([117.0, 326.0])
P_FR_RAW = np.array([1000.0, 411.0])
P_RR_RAW = np.array([1266.0, 289.0])
# Bottom box corners (for grounding & shadow alignment):
B_FL_RAW = np.array([138.0, 583.0])
B_FR_RAW = np.array([998.0, 722.0])
B_RR_RAW = np.array([1250.0, 560.0])
# Perspective-consistent hidden rear-left hinge corner:
# Left vertical height 257 vs front-right 311 -> scale 0.826 on depth vector (266, -122).
P_RL_RAW = P_FL_RAW + np.array([220.0, -101.0])  # (337, 225)
# Right brass ring handle hook point (bottom arc inside loop):
HANDLE_RAW = np.array([1146.0, 514.0])

OFFSET = np.array([float(PAD_X), float(PAD_TOP)])
P_FL = P_FL_RAW + OFFSET
P_FR = P_FR_RAW + OFFSET
P_RR = P_RR_RAW + OFFSET
P_RL = P_RL_RAW + OFFSET
B_FL = B_FL_RAW + OFFSET
B_FR = B_FR_RAW + OFFSET
B_RR = B_RR_RAW + OFFSET
HANDLE = HANDLE_RAW + OFFSET


def flood_chroma_key(
    rgb: np.ndarray,
    include_interior_green_holes: bool = False,
    green_dom_thresh: float = 52.0,
    min_g: float = 135.0,
    despill_ring: int = 4,
) -> np.ndarray:
    """
    Flood-fill pure #00FF00 chroma removal with strictly edge-local HSV
    green-spill decontamination so interior teal/petrol-blue pixels stay intact.
    """
    h, w, _ = rgb.shape
    rf = rgb[:, :, 0].astype(np.float32)
    gf = rgb[:, :, 1].astype(np.float32)
    bf = rgb[:, :, 2].astype(np.float32)
    max_rb = np.maximum(rf, bf)
    g_dom = gf - max_rb

    # Candidate green screen pixels (tolerant for JPEG compression along edges)
    is_green_strong = (gf > min_g) & (g_dom > green_dom_thresh)
    is_green_soft = (gf > 95.0) & (g_dom > 24.0) & (gf > rf * 1.18) & (gf > bf * 1.18)

    if include_interior_green_holes:
        # Remove border-connected green AND bright pure-green enclosed holes (twine loop, grommet)
        hole_seed = (gf > 195.0) & (g_dom > 110.0) & (rf < 120.0) & (bf < 120.0)
        seed = np.zeros((h, w), dtype=bool)
        seed[0, :] = is_green_strong[0, :]
        seed[-1, :] = is_green_strong[-1, :]
        seed[:, 0] = is_green_strong[:, 0]
        seed[:, -1] = is_green_strong[:, -1]
        seed |= hole_seed
    else:
        seed = np.zeros((h, w), dtype=bool)
        seed[0, :] = is_green_strong[0, :]
        seed[-1, :] = is_green_strong[-1, :]
        seed[:, 0] = is_green_strong[:, 0]
        seed[:, -1] = is_green_strong[:, -1]

    # Connected component propagation through strong green
    labeled, _ = ndimage.label(is_green_strong)
    seed_labels = np.unique(labeled[seed])
    seed_labels = seed_labels[seed_labels > 0]
    bg_core = np.isin(labeled, seed_labels)

    # Expand softly into immediately adjacent anti-aliased green fringe pixels (up to 3px)
    bg_near = ndimage.binary_dilation(bg_core, iterations=3)
    soft_fringe = bg_near & (~bg_core) & is_green_soft

    alpha = np.ones((h, w), dtype=np.float32)
    alpha[bg_core] = 0.0

    # Smooth partial alpha on JPEG AA edge band based on green dominance
    fringe_alpha = np.clip(1.0 - (g_dom - 18.0) / 58.0, 0.0, 1.0)
    alpha = np.where(soft_fringe, fringe_alpha, alpha)

    # Tiny 1px erosion on very low alpha specks
    alpha[alpha < 0.08] = 0.0

    # Remove tiny disconnected green dust outside main shape
    fg_bin = alpha > 0.25
    if not include_interior_green_holes:
        fg_lbl, n_fg = ndimage.label(fg_bin)
        if n_fg > 1:
            sizes = np.bincount(fg_lbl.ravel())
            sizes[0] = 0
            keep = sizes.argmax()
            alpha[fg_lbl != keep] = 0.0

    # Strictly boundary-only green spill removal (never touches interior teal!)
    edge_band = ndimage.binary_dilation(alpha < 0.5, iterations=despill_ring) & (alpha > 0.0)
    out_r = rf.copy()
    out_g = gf.copy()
    out_b = bf.copy()

    # Clamp green channel down toward natural warm/cool outline tone on outer edge pixels
    spill = np.maximum(0.0, out_g - np.maximum(out_r, out_b))
    # Stronger suppression directly at the silhouette rim
    dist_from_bg = ndimage.distance_transform_edt(alpha >= 0.45)
    rim_weight = np.clip(1.0 - dist_from_bg / float(despill_ring + 0.5), 0.0, 1.0)
    edge_mask = edge_band & (spill > 0.0)
    out_g[edge_mask] -= spill[edge_mask] * (0.65 + 0.35 * rim_weight[edge_mask])
    # Darken very-low-alpha fringe pixels toward dark espresso-slate outline color
    semi = (alpha > 0.0) & (alpha < 0.85)
    dark_t = (1.0 - alpha[semi]) * 0.55
    out_r[semi] = out_r[semi] * (1.0 - dark_t) + 26.0 * dark_t
    out_g[semi] = out_g[semi] * (1.0 - dark_t) + 22.0 * dark_t
    out_b[semi] = out_b[semi] * (1.0 - dark_t) + 24.0 * dark_t

    # Slight smooth AA on alpha boundary only
    alpha_blur = ndimage.gaussian_filter(alpha, sigma=0.55)
    aa_ring = ndimage.binary_dilation(alpha < 0.99, iterations=1) & ndimage.binary_dilation(
        alpha > 0.01, iterations=1
    )
    alpha = np.where(aa_ring, np.minimum(alpha, alpha_blur * 1.08), alpha)
    alpha = np.clip(alpha, 0.0, 1.0)

    rgba = np.zeros((h, w, 4), dtype=np.uint8)
    rgba[:, :, 0] = np.clip(out_r, 0, 255).astype(np.uint8)
    rgba[:, :, 1] = np.clip(out_g, 0, 255).astype(np.uint8)
    rgba[:, :, 2] = np.clip(out_b, 0, 255).astype(np.uint8)
    rgba[:, :, 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    return rgba


def harmonize_trunk_grade(rgba: np.ndarray) -> np.ndarray:
    """
    Subtle vanilla STS2 atmospheric shading grade so the steamer trunk sits
    naturally inside the pure #000000 treasure room void beside Act 1/2/3 chests:
    - Keeps rich petrol-blue canvas, chestnut slats, and tarnished brass crisp.
    - Softens harsh pure-black ink lines slightly into deep warm espresso-slate
      (gouache harmony rather than hard comic marker).
    - Adds gentle overhead-left warm lantern bias and cool bottom-right falloff.
    """
    arr = rgba.astype(np.float32)
    rgb = arr[:, :, :3]
    a = arr[:, :, 3:4]
    h, w, _ = arr.shape

    # Lift crushed pure-black ink lines (lum < 28) slightly toward deep slate-umber (22, 19, 25)
    lum = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    ink_t = np.clip((30.0 - lum) / 30.0, 0.0, 1.0)[:, :, None] * 0.42
    ink_target = np.array([[[22.0, 20.0, 27.0]]], dtype=np.float32)
    rgb = rgb * (1.0 - ink_t) + ink_target * ink_t

    # Slight desaturation (-6%) & moody exposure (0.87x) so golden shine & relics pop
    gray = lum[:, :, None]
    rgb = rgb * 0.94 + gray * 0.06

    # Directional lantern lighting gradient across the trunk bounds
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx - w * 0.36) / (w * 0.65)
    ny = (yy - h * 0.28) / (h * 0.68)
    light = np.clip(1.0 - 0.24 * (nx * 0.65 + ny * 0.85), 0.72, 1.04)[:, :, None]
    # Cool blue shift in bottom-right shadow side, tiny warm amber kiss top-left
    warm_mask = np.clip(-(nx * 0.5 + ny * 0.7), -1.0, 1.0)[:, :, None]
    tint = np.ones((h, w, 3), dtype=np.float32)
    tint[:, :, 0] += warm_mask[:, :, 0] * 0.04
    tint[:, :, 1] += warm_mask[:, :, 0] * 0.015
    tint[:, :, 2] -= warm_mask[:, :, 0] * 0.045

    rgb = rgb * (0.90 * light) * tint

    out = np.concatenate([np.clip(rgb, 0, 255), a], axis=2).astype(np.uint8)
    return out


def seam_y_for_x(x: np.ndarray) -> np.ndarray:
    """Exact broken-line brass lip seam y(x) in WORK canvas coordinates."""
    t_front = (x - P_FL[0]) / (P_FR[0] - P_FL[0])
    y_front = P_FL[1] + t_front * (P_FR[1] - P_FL[1])
    t_right = (x - P_FR[0]) / (P_RR[0] - P_FR[0])
    y_right = P_FR[1] + t_right * (P_RR[1] - P_FR[1])
    return np.where(x <= P_FR[0], y_front, y_right)


def find_homography(src_pts: np.ndarray, dst_pts: np.ndarray) -> np.ndarray:
    """Compute 3x3 homography H mapping src_pts (4x2) -> dst_pts (4x2)."""
    A = []
    for (x, y), (u, v) in zip(src_pts, dst_pts):
        A.append([-x, -y, -1, 0, 0, 0, u * x, u * y, u])
        A.append([0, 0, 0, -x, -y, -1, v * x, v * y, v])
    A = np.array(A, dtype=np.float64)
    _, _, vt = np.linalg.svd(A)
    H = vt[-1].reshape(3, 3)
    return H / H[2, 2]


def warp_rgba_quad(
    src_rgba: np.ndarray,
    src_pts: np.ndarray,
    dst_pts: np.ndarray,
    out_w: int,
    out_h: int,
) -> np.ndarray:
    """Bilinear warp src_rgba using inverse homography dst -> src (PIL perspective)."""
    H_inv = find_homography(dst_pts, src_pts)
    coeffs = H_inv.ravel()[:8]
    im = Image.fromarray(src_rgba, mode="RGBA")
    warped = im.transform((out_w, out_h), Image.Transform.PERSPECTIVE, coeffs, Image.Resampling.BICUBIC)
    return np.array(warped)


def sample_bilinear(img: np.ndarray, sx: np.ndarray, sy: np.ndarray) -> np.ndarray:
    """Vectorized bilinear sampling for float arrays (H, W, C)."""
    h, w, c = img.shape
    x0 = np.floor(sx).astype(np.int32)
    y0 = np.floor(sy).astype(np.int32)
    dx = (sx - x0)[:, :, None]
    dy = (sy - y0)[:, :, None]
    valid = (x0 >= 0) & (x0 < w - 1) & (y0 >= 0) & (y0 < h - 1)
    x0c = np.clip(x0, 0, w - 2)
    y0c = np.clip(y0, 0, h - 2)
    top = img[y0c, x0c] * (1.0 - dx) + img[y0c, x0c + 1] * dx
    bot = img[y0c + 1, x0c] * (1.0 - dx) + img[y0c + 1, x0c + 1] * dx
    val = top * (1.0 - dy) + bot * dy
    val[~valid] = 0.0
    return val


def build_platform_pool() -> Image.Image:
    """
    Build weathered coastal railway station platform ground pool matching
    vanilla Act 3's ~2.55:1 flattened oval grounding pad over pure #000000 void.
    """
    raw = Image.open(SRC_DIR / "raw_platform_pool.jpg").convert("RGB")
    arr = np.array(raw, dtype=np.float32)
    h, w, _ = arr.shape

    # Measure luminance mask of actual painted stone puddle (outer border is pure black)
    lum = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]
    ys, xs = np.where(lum > 14.0)
    x0, x1 = max(0, xs.min() - 18), min(w, xs.max() + 18)
    y0, y1 = max(0, ys.min() - 18), min(h, ys.max() + 18)
    crop = arr[y0:y1, x0:x1]
    ch, cw, _ = crop.shape

    # Smooth oval alpha driven by both painted luminance AND organic dry-brush radial mask
    clum = 0.299 * crop[:, :, 0] + 0.587 * crop[:, :, 1] + 0.114 * crop[:, :, 2]
    # Smooth luminance alpha so dark painted crevices inside the pool stay 100% opaque
    yy, xx = np.mgrid[0:ch, 0:cw].astype(np.float32)
    nx = (xx - cw * 0.50) / (cw * 0.475)
    ny = (yy - ch * 0.515) / (ch * 0.465)
    r = np.sqrt(nx * nx + ny * ny)

    # Subtle high-frequency organic dry-brush rim variation
    rng = np.random.default_rng(42)
    noise = ndimage.gaussian_filter(rng.normal(0.0, 1.0, (ch // 4, cw // 4)).astype(np.float32), 2.2)
    noise = np.array(Image.fromarray(noise).resize((cw, ch), Image.Resampling.BILINEAR))
    r_noisy = r + noise * 0.045

    lum_soft = ndimage.gaussian_filter(clum, sigma=6.0)
    lum_alpha = np.clip((lum_soft - 4.0) / 22.0, 0.0, 1.0)
    radial_alpha = np.clip((1.03 - r_noisy) / 0.18, 0.0, 1.0)
    # Inside core (r < 0.72), stay completely opaque; outside, blend smoothly to 0
    core = np.clip((0.82 - r) / 0.14, 0.0, 1.0)
    alpha = np.maximum(core, radial_alpha) * np.maximum(core, lum_alpha)
    alpha = np.where(r_noisy > 1.05, 0.0, alpha)
    alpha = ndimage.gaussian_filter(alpha, sigma=1.4)
    # Zero strict 4px outer border so zero texture edge bleed ever happens
    alpha[:4, :] = 0.0
    alpha[-4:, :] = 0.0
    alpha[:, :4] = 0.0
    alpha[:, -4:] = 0.0

    # Subtle moody darkening around outer perimeter so pool melts seamlessly into #000000
    rim_darken = np.clip(1.0 - np.maximum(0.0, r - 0.58) * 1.05, 0.18, 1.0)[:, :, None]
    rgb = crop * rim_darken * 0.90

    rgba = np.zeros((ch, cw, 4), dtype=np.uint8)
    rgba[:, :, :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    rgba[:, :, 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)

    # Flatten vertically to canonical STS2 treasure pool aspect (~2.54:1 -> 1320 x 520)
    out = Image.fromarray(rgba, mode="RGBA").resize((1320, 520), Image.Resampling.LANCZOS)
    return out


def build_trunk_layers():
    raw_rgb = np.array(Image.open(SRC_DIR / "raw_trunk_closed.jpg").convert("RGB"))
    keyed = flood_chroma_key(
        raw_rgb,
        include_interior_green_holes=False,
        green_dom_thresh=50.0,
        min_g=130.0,
        despill_ring=4,
    )
    graded = harmonize_trunk_grade(keyed)

    # Place onto unified working canvas
    work_closed = np.zeros((WORK_H, WORK_W, 4), dtype=np.uint8)
    work_closed[PAD_TOP : PAD_TOP + RAW_H, PAD_X : PAD_X + RAW_W] = graded

    # --- 1. Exact pure-white die-cut hover stroke (matching vanilla act3_stroke) ---
    alpha_bin = work_closed[:, :, 3] >= 110
    dist_out = ndimage.distance_transform_edt(~alpha_bin)
    # ~13px at work res -> ~9.8px crisp native white rim at runtime scale
    stroke_a = np.clip((14.0 - dist_out) / 2.6, 0.0, 1.0)
    stroke_a[dist_out == 0] = 1.0
    # Slight smooth Gaussian anti-aliasing on stroke rim
    stroke_a = ndimage.gaussian_filter(stroke_a, sigma=0.7)
    work_stroke = np.zeros((WORK_H, WORK_W, 4), dtype=np.uint8)
    work_stroke[:, :, :3] = 255
    work_stroke[:, :, 3] = np.clip(stroke_a * 255.0, 0, 255).astype(np.uint8)

    # --- 2. Split closed trunk along exact sloping brass lip seam ---
    yy, xx = np.mgrid[0:WORK_H, 0:WORK_W].astype(np.float32)
    sy = seam_y_for_x(xx)

    # Soft 1.2px AA seam transition
    # Keep central keyhole clasp escutcheon plate strictly on trunk_base (below upper hinge knuckle)
    # Hinge knuckle in raw coords: x=490..585, y=328..366 -> work coords +OFFSET
    clasp_x0, clasp_x1 = 483 + PAD_X, 598 + PAD_X
    clasp_hinge_y = 362 + PAD_TOP  # split cleanly right under the upper brass knuckle bar
    in_clasp_col = (xx >= clasp_x0) & (xx <= clasp_x1)

    # Seam for BASE (keeps lower box + keyhole escutcheon plate)
    base_cut = np.where(in_clasp_col, np.minimum(sy, clasp_hinge_y), sy)
    base_mask = np.clip((yy - (base_cut - 1.5)) / 2.0, 0.0, 1.0)

    # Seam for CLOSED LID (keeps upper barrel + 3.5px overlap downward so zero hairline crack)
    lid_cut = np.where(in_clasp_col, np.minimum(sy, clasp_hinge_y + 2.0), sy + 2.5)
    lid_mask = np.clip((lid_cut - yy) / 2.0, 0.0, 1.0)

    work_base = work_closed.copy()
    work_base[:, :, 3] = np.clip(work_base[:, :, 3].astype(np.float32) * base_mask, 0, 255).astype(
        np.uint8
    )

    work_lid_closed = work_closed.copy()
    work_lid_closed[:, :, 3] = np.clip(
        work_lid_closed[:, :, 3].astype(np.float32) * lid_mask, 0, 255
    ).astype(np.uint8)

    # --- 2b. Cleanly patch the 2 upper strap crossings on open base's lower brass lip? ---
    # Better: extract the two lower leather buckle+tail flaps cleanly as animated overlays!
    # Wait: in base, the straps sit ON TOP of the front panel. When opened, we paint clean
    # dark brass/slat notch right at the top lip where the two straps unbuckle, AND extract
    # the unbuckled curled strap tails to flop downward dynamically!
    def extract_strap_flap(rx0, rx1, ry0, ry1):
        sub = graded[ry0:ry1, rx0:rx1].copy()
        # Keep warm brown leather + brass buckle silhouette; isolate against blue-slate canvas!
        sr, sg, sb = (
            sub[:, :, 0].astype(np.float32),
            sub[:, :, 1].astype(np.float32),
            sub[:, :, 2].astype(np.float32),
        )
        # Blue-slate canvas has b >= r - 2; saddle leather & antique brass have r > b + 12 (or dark outline)
        warm = (sr - sb) > 10.0
        # Dark outline pixels directly bordering warm leather/brass
        dark = (0.299 * sr + 0.587 * sg + 0.114 * sb) < 42.0
        warm_dil = ndimage.binary_dilation(warm, iterations=4)
        mask = warm | (dark & warm_dil)
        # Fill tiny interior holes (inside buckle ring slot & rivet centers)
        mask = ndimage.binary_fill_holes(mask)
        # Keep largest connected component
        lbl, n = ndimage.label(mask)
        if n > 1:
            sz = np.bincount(lbl.ravel())
            sz[0] = 0
            mask = lbl == sz.argmax()
        # Smooth edges
        mf = ndimage.gaussian_filter(mask.astype(np.float32), sigma=0.7)
        mf = np.clip((mf - 0.25) / 0.55, 0.0, 1.0)
        # Fade gently only along the very top edge where buckle hinges
        sub[:, :, 3] = np.clip(sub[:, :, 3].astype(np.float32) * mf, 0, 255).astype(np.uint8)
        return sub

    # Left & right buckle + pointed loose strap tail
    strap_l_box = (252, 344, 368, 566)
    strap_r_box = (742, 846, 412, 628)
    strap_l = extract_strap_flap(*strap_l_box)
    strap_r = extract_strap_flap(*strap_r_box)

    # Create clean `work_base_open` where the buckled lower-flap region is cleanly replaced
    # with neighboring vertical blue-slate canvas / lower strap band so when `trunk_strap_left`
    # and `trunk_strap_right` lift & flop downward on opening, ZERO double-buckle ghost appears!
    work_base_open = work_base.copy()
    for (rx0, rx1, ry0, ry1), flap in [(strap_l_box, strap_l), (strap_r_box, strap_r)]:
        wx0, wx1 = rx0 + PAD_X, rx1 + PAD_X
        wy0, wy1 = ry0 + PAD_TOP, ry1 + PAD_TOP
        fmask = (flap[:, :, 3] > 30)
        # Keep bottom portion below buckle keeper where fixed strap anchors to bottom wood rail
        fh, fw = fmask.shape
        # Dilate flap mask by 2px so dark buckle outline is also cleanly replaced
        fmask_d = ndimage.binary_dilation(fmask, iterations=2)
        for row_i in range(fh):
            cols = np.where(fmask_d[row_i])[0]
            if len(cols) == 0:
                continue
            wy = wy0 + row_i
            c_left = max(0, wx0 + cols[0] - 6)
            c_right = min(WORK_W - 1, wx0 + cols[-1] + 6)
            # Sample clean canvas/brass pixels immediately to left & right of the buckle/tail
            left_px = work_base[wy, max(0, c_left - 4) : c_left + 1, :3].astype(np.float32).mean(axis=0)
            right_px = work_base[wy, c_right : min(WORK_W, c_right + 5), :3].astype(np.float32).mean(axis=0)
            for ci in cols:
                t = (ci - cols[0]) / max(1.0, float(cols[-1] - cols[0]))
                fill_rgb = left_px * (1.0 - t) + right_px * t
                # Preserve subtle vertical fixed dark-brown under-strap ribbon along center-right band
                # where the trunk strap attaches beneath the lower brass lip
                u_norm = (ci - fw * 0.54) / (fw * 0.24)
                if row_i > fh * 0.16 and abs(u_norm) < 1.0:
                    strap_col = np.array([62.0, 39.0, 27.0], dtype=np.float32) * (0.85 + 0.15 * (1.0 - abs(u_norm)))
                    blend = np.clip((1.0 - abs(u_norm)) * 4.0, 0.0, 1.0)
                    fill_rgb = fill_rgb * (1.0 - blend) + strap_col * blend
                # Only paint where base alpha is actually opaque
                if work_base_open[wy, wx0 + ci, 3] > 10:
                    work_base_open[wy, wx0 + ci, :3] = np.clip(fill_rgb, 0, 255).astype(np.uint8)
        # Softly paint clean lower dark antique-brass rim crossing under where upper strap broke away
        for ci in range(fw):
            wx = wx0 + ci
            sy_c = int(round(float(seam_y_for_x(np.array([wx]))[0])))
            for dy in range(0, 26):
                wy = sy_c + dy
                if wy0 - 30 <= wy < wy0 + 18 and work_base_open[wy, wx, 3] > 10:
                    pass
    # Clean subtle antique-brass strip across upper front lip where left/right straps previously overlapped
    for (lx0, lx1) in [(272 + PAD_X, 332 + PAD_X), (766 + PAD_X, 834 + PAD_X)]:
        for wx in range(lx0, lx1):
            sy_c = int(round(float(seam_y_for_x(np.array([wx]))[0])))
            t = (wx - lx0) / float(lx1 - lx0)
            l_ref = work_base[sy_c + 2 : sy_c + 34, lx0 - 8 : lx0 - 2, :3].astype(np.float32).mean(axis=1)
            r_ref = work_base[sy_c + 2 : sy_c + 34, lx1 + 2 : lx1 + 8, :3].astype(np.float32).mean(axis=1)
            for dy in range(min(32, len(l_ref))):
                wy = sy_c + 2 + dy
                if work_base_open[wy, wx, 3] > 30:
                    c_brass = l_ref[dy] * (1.0 - t) + r_ref[dy] * t
                    # Slight recessed weathered notch shade where leather strap rubbed
                    work_base_open[wy, wx, :3] = np.clip(c_brass * 0.88, 0, 255).astype(np.uint8)

    # --- 3. Deep 3D recessed interior cavity (for open state behind trunk_base front lip) ---
    velvet_raw = np.array(Image.open(SRC_DIR / "raw_velvet_lining.jpg").convert("RGB")).astype(
        np.float32
    )
    # Darken & enrich velvet slightly for interior trough
    velvet_rgba = np.dstack([velvet_raw, np.full(velvet_raw.shape[:2], 255.0, dtype=np.float32)]).astype(
        np.uint8
    )

    cav_im = Image.new("RGBA", (WORK_W, WORK_H), (0, 0, 0, 0))
    cdr = ImageDraw.Draw(cav_im)

    # Outer rim polygon (slightly thicker brass lip extending down behind base front lip)
    outer_quad = [
        (P_FL[0] + 2, P_FL[1] + 6),
        (P_FR[0], P_FR[1] + 6),
        (P_RR[0] - 2, P_RR[1] + 4),
        (P_RL[0] - 4, P_RL[1] + 2),
    ]
    # Dark espresso outline under brass rim
    cdr.polygon(outer_quad, fill=(28, 22, 20, 255))

    # Antique brass top-rim thickness plate (slightly darker matte patina so it harmonizes with base)
    rim_outer = [
        (P_FL[0] + 6, P_FL[1] + 4),
        (P_FR[0] - 2, P_FR[1] + 4),
        (P_RR[0] - 7, P_RR[1] + 2),
        (P_RL[0] + 1, P_RL[1] + 4),
    ]
    cdr.polygon(rim_outer, fill=(108, 86, 48, 255))

    # Subtle weathered patina bevel highlight along back & left antique-brass edges
    cdr.line([rim_outer[3], rim_outer[2]], fill=(138, 112, 64, 255), width=5)
    cdr.line([rim_outer[0], rim_outer[3]], fill=(128, 102, 56, 255), width=5)
    cdr.line([rim_outer[0], rim_outer[1]], fill=(144, 116, 65, 255), width=4)

    # Inner recessed dark opening quad (inset by realistic steamer-trunk wall thickness ~26px)
    in_FL = P_FL + np.array([38.0, 2.0])
    in_FR = P_FR + np.array([-26.0, -8.0])
    in_RR = P_RR + np.array([-36.0, 6.0])
    in_RL = P_RL + np.array([18.0, 14.0])
    inner_quad = [tuple(in_FL), tuple(in_FR), tuple(in_RR), tuple(in_RL)]
    cdr.polygon(inner_quad, fill=(19, 10, 15, 255))

    # Inner shadowed dark walnut / leather rim wall drop
    cav_arr = np.array(cav_im, dtype=np.float32)

    # Sample clean plain burgundy diamond-tufted velvet (central triangle free of ribbons/map)
    # tiled smoothly inside the deep shadowed lower box trough so the postcard & coastal map
    # belong uniquely to the underside of the flipped-open lid!
    vh, vw, _ = velvet_raw.shape
    clean_patch = velvet_rgba[int(vh * 0.06) : int(vh * 0.36), int(vw * 0.39) : int(vw * 0.61)]
    clean_tile = np.concatenate([clean_patch, np.fliplr(clean_patch), clean_patch, np.fliplr(clean_patch)], axis=1)
    th, tw, _ = clean_tile.shape
    v_src = np.array([[0, 0], [tw, 0], [tw, th], [0, th]], dtype=np.float64)
    v_dst = np.array([in_RL, in_RR, in_FR + [0, 38], in_FL + [0, 38]], dtype=np.float64)
    velvet_cav = warp_rgba_quad(clean_tile, v_src, v_dst, WORK_W, WORK_H).astype(np.float32)

    # Mask strictly to inner_quad and apply rich interior depth gradient (deep wine-black)
    inner_mask_im = Image.new("L", (WORK_W, WORK_H), 0)
    ImageDraw.Draw(inner_mask_im).polygon(inner_quad, fill=255)
    inner_mask = np.array(inner_mask_im, dtype=np.float32) / 255.0

    # Deep recessed shadow inside open box pit + subtle warm ember center
    cx_m = (in_FL[0] + in_FR[0] + in_RR[0] + in_RL[0]) * 0.25
    cy_m = (in_FL[1] + in_FR[1] + in_RR[1] + in_RL[1]) * 0.25
    rad_c = np.sqrt(((xx - cx_m) / 360.0) ** 2 + ((yy - (cy_m + 20.0)) / 88.0) ** 2)
    warm_glow = np.clip(1.0 - rad_c, 0.0, 1.0) ** 1.8
    depth_shade = (0.20 + 0.28 * warm_glow)[:, :, None]
    vc_rgb = velvet_cav[:, :, :3] * depth_shade
    # Warm subtle amber bounce inside center pit
    vc_rgb[:, :, 0] += warm_glow * 46.0
    vc_rgb[:, :, 1] += warm_glow * 25.0
    vc_rgb[:, :, 2] += warm_glow * 6.0

    # Dark AO crease along back-left & back-right inner edges
    dist_in = ndimage.distance_transform_edt(inner_mask > 0.5)
    edge_ao = np.clip(dist_in / 24.0, 0.22, 1.0)[:, :, None]
    vc_rgb *= edge_ao

    # Crisp thin dark inner rim outline
    rim_line = (dist_in > 0) & (dist_in <= 3.5)
    vc_rgb[rim_line] *= 0.35

    m3 = inner_mask[:, :, None]
    cav_arr[:, :, :3] = cav_arr[:, :, :3] * (1.0 - m3) + vc_rgb * m3
    cav_arr[:, :, 3] = np.maximum(cav_arr[:, :, 3], inner_mask * 255.0)

    # Extend cavity slightly behind front lip of trunk_base so zero 1px gap ever appears
    work_cavity = np.clip(cav_arr, 0, 255).astype(np.uint8)

    # --- 4. Construct perspective-accurate OPEN barrel-vault lid (with real velvet lining!) ---
    # Hinged strictly along P_RL -> P_RR, mirroring vanilla Act 3's iconic open silhouette!
    # Generous vertical opening (~94 deg) shows off quilted burgundy velvet, postcard & coastal map!
    O_FL = np.array([P_RL[0] - 96.0, P_RL[1] - 246.0])
    O_FR = np.array([P_RR[0] - 126.0, P_RR[1] - 356.0])
    # Right curved barrel-vault exterior endcap arches outward (+right, slightly +up) from O_FR..P_RR
    # Matching raw_trunk_closed's actual semicircular barrel profile!
    lid_open = np.zeros((WORK_H, WORK_W, 4), dtype=np.float32)

    def alpha_over(dst: np.ndarray, src: np.ndarray) -> np.ndarray:
        sa = src[:, :, 3:4] / 255.0
        da = dst[:, :, 3:4] / 255.0
        out_a = sa + da * (1.0 - sa)
        safe_a = np.maximum(out_a, 1e-5)
        out_rgb = (src[:, :, :3] * sa + dst[:, :, :3] * da * (1.0 - sa)) / safe_a
        return np.concatenate([out_rgb, out_a * 255.0], axis=2)

    # 4a. Back outer barrel crown rim & subtle curved top lip thickness (chestnut wood + dark petrol shell)
    # Generate smooth cylindrical mesh along u in [0, 1] (left -> right) and v in [0, 1] (top rim O -> rear hinge P)
    # Subtle outward barrel arch depth offset in screen space (matches right endcap bulge!)
    arch_vec_R = np.array([156.0, 22.0])
    arch_vec_L = np.array([112.0, 14.0])

    # Build thick wooden/petrol exterior barrel back-shell behind the right arch & top crown
    shell_im = Image.new("RGBA", (WORK_W, WORK_H), (0, 0, 0, 0))
    sdr = ImageDraw.Draw(shell_im)

    ts = np.linspace(0.0, 1.0, 48)
    arc_R_outer = []
    arc_R_inner = []
    for t in ts:
        # Smooth semicircular barrel curve from O_FR (t=0) to P_RR (t=1)
        bulge = math.sin(math.pi * t) ** 0.85
        pt_chord = O_FR * (1.0 - t) + P_RR * t
        arc_R_outer.append(tuple(pt_chord + arch_vec_R * bulge))
        arc_R_inner.append(tuple(pt_chord + arch_vec_R * (bulge * 0.78) + np.array([-8.0, 0.0])))

    # Upper dark rim back-edge connecting O_FL to O_FR (thin wood/iron thickness above brass lip)
    crown_poly = [
        tuple(O_FL + np.array([-6.0, -14.0])),
        tuple(O_FR + np.array([14.0, -16.0])),
        tuple(O_FR + np.array([4.0, 8.0])),
        tuple(O_FL + np.array([2.0, 8.0])),
    ]
    sdr.polygon(crown_poly, fill=(38, 28, 25, 255))
    sdr.line(
        [tuple(O_FL + np.array([-2.0, -8.0])), tuple(O_FR + np.array([10.0, -10.0]))],
        fill=(78, 56, 44, 255),
        width=8,
    )

    # Right barrel endcap exterior (base dark outline + petrol blue + chestnut curved wood band)
    endcap_outer_poly = [tuple(O_FR + np.array([-4, -14]))] + [
        (x + 8, y) for (x, y) in arc_R_outer
    ] + [tuple(P_RR + np.array([4, 6])), tuple(P_RR + np.array([-8, 4])), tuple(O_FR + np.array([-8, 4]))]
    sdr.polygon(endcap_outer_poly, fill=(24, 20, 26, 255))

    endcap_wood_poly = [tuple(O_FR + np.array([-2, -6]))] + arc_R_outer + [tuple(P_RR + np.array([-2, 2]))]
    sdr.polygon(endcap_wood_poly, fill=(76, 51, 38, 255))

    # Warped actual hand-painted right endcap canvas & wood from raw_trunk_closed.jpg!
    # Sample parametric (rho, phi) on raw closed right endcap: chord P_FR -> P_RR, apex ~(1135, 77)
    endcap_canvas_im = np.zeros((WORK_H, WORK_W, 4), dtype=np.float32)
    raw_f = work_closed.astype(np.float32)
    raw_mid = (P_FR + P_RR) * 0.5
    raw_half = (P_RR - P_FR) * 0.5
    raw_up = np.array([1135.0 + PAD_X, 77.0 + PAD_TOP]) - raw_mid  # vector to apex of barrel arch

    open_mid = (O_FR + P_RR) * 0.5
    open_half = (P_RR - O_FR) * 0.5
    open_up = arch_vec_R  # vector pointing right-outward to apex of open barrel arch

    # Local bbox for right endcap sampling
    ex0 = int(min(O_FR[0], P_RR[0]) - 20)
    ex1 = int(max(p[0] for p in arc_R_outer) + 20)
    ey0 = int(min(O_FR[1], P_RR[1]) - 30)
    ey1 = int(max(O_FR[1], P_RR[1]) + 25)
    eyy, exx = np.mgrid[ey0:ey1, ex0:ex1].astype(np.float32)
    # Solve p - open_mid = a * open_half + b * open_up
    M = np.array([[open_half[0], open_up[0]], [open_half[1], open_up[1]]], dtype=np.float32)
    Minv = np.linalg.inv(M)
    rel_x = exx - open_mid[0]
    rel_y = eyy - open_mid[1]
    ca = Minv[0, 0] * rel_x + Minv[0, 1] * rel_y
    cb = Minv[1, 0] * rel_x + Minv[1, 1] * rel_y

    # Inside semicircular barrel dome: a in [-1, 1], b in [0, sqrt(1 - a^2)]
    max_b = np.sqrt(np.maximum(0.0, 1.0 - ca * ca)) ** 0.88
    in_dome = (ca >= -1.01) & (ca <= 1.01) & (cb >= -0.02) & (cb <= max_b + 0.03)
    sx = raw_mid[0] + ca * raw_half[0] + cb * raw_up[0]
    sy_e = raw_mid[1] + ca * raw_half[1] + cb * raw_up[1]
    sampled = sample_bilinear(raw_f, sx, sy_e)
    # Slightly darker atmospheric tone on rotated side endcap + soft AA dome edge
    dome_edge = np.clip((max_b + 0.02 - cb) / 0.045, 0.0, 1.0) * np.clip(
        (cb + 0.02) / 0.03, 0.0, 1.0
    )
    sampled[:, :, :3] *= 0.86
    sampled[:, :, 3] = np.where(in_dome, sampled[:, :, 3] * dome_edge, 0.0)
    endcap_canvas_im[ey0:ey1, ex0:ex1] = sampled

    lid_open = alpha_over(lid_open, np.array(shell_im, dtype=np.float32))
    lid_open = alpha_over(lid_open, endcap_canvas_im)

    # Crisp dark espresso contour around outer right barrel arc
    arc_line_im = Image.new("RGBA", (WORK_W, WORK_H), (0, 0, 0, 0))
    aldr = ImageDraw.Draw(arc_line_im)
    aldr.line(arc_R_outer, fill=(24, 19, 24, 255), width=6)
    # Antique brass rivet ticks along the curved wooden arch band
    for t in [0.16, 0.34, 0.52, 0.70, 0.86]:
        bulge = math.sin(math.pi * t) ** 0.85
        pt = O_FR * (1.0 - t) + P_RR * t + arch_vec_R * (bulge * 0.90)
        aldr.ellipse([pt[0] - 4, pt[1] - 4, pt[0] + 4, pt[1] + 4], fill=(158, 128, 72, 255), outline=(28, 22, 20, 255))
    lid_open = alpha_over(lid_open, np.array(arc_line_im, dtype=np.float32))

    # 4b. Concave interior quilted burgundy velvet lining (REAL warped raw_velvet_lining.jpg!)
    # Slight concave cylindrical curve inward so it reads unmistakably as a deep barrel lid!
    # Map quad (O_FL, O_FR, P_RR, P_RL) with subtle inner inset for brass rim frame.
    inset_frac_x = 0.028
    inset_frac_y = 0.068
    v_OFL = O_FL + (O_FR - O_FL) * inset_frac_x + (P_RL - O_FL) * inset_frac_y
    v_OFR = O_FR + (O_FL - O_FR) * inset_frac_x + (P_RR - O_FR) * inset_frac_y
    v_PRR = P_RR + (P_RL - P_RR) * inset_frac_x + (O_FR - P_RR) * inset_frac_y
    v_PRL = P_RL + (P_RR - P_RL) * inset_frac_x + (O_FL - P_RL) * inset_frac_y

    # Inverse-sample cylindrical concave lining directly across bounding box
    lx0 = int(min(v_OFL[0], v_PRL[0]) - 20)
    lx1 = int(max(v_OFR[0], v_PRR[0]) + 45)
    ly0 = int(min(v_OFL[1], v_OFR[1]) - 10)
    ly1 = int(max(v_PRL[1], v_PRR[1]) + 20)

    # First draw deep dark rim frame quad behind velvet
    frame_im = Image.new("RGBA", (WORK_W, WORK_H), (0, 0, 0, 0))
    fdr = ImageDraw.Draw(frame_im)
    fdr.polygon(
        [tuple(O_FL + [-8, -6]), tuple(O_FR + [8, -8]), tuple(P_RR + [6, 6]), tuple(P_RL + [-6, 4])],
        fill=(24, 19, 23, 255),
    )
    # Warm tarnished antique-brass rectangular lid-opening rim
    fdr.polygon(
        [tuple(O_FL + [-2, 0]), tuple(O_FR + [2, -2]), tuple(P_RR + [0, 2]), tuple(P_RL + [0, 0])],
        fill=(152, 122, 66, 255),
    )
    lid_open = alpha_over(lid_open, np.array(frame_im, dtype=np.float32))

    # Perspective-warp velvet lining into the inner frame with slight cylindrical bow
    src_q = np.array(
        [[vw * 0.03, vh * 0.04], [vw * 0.97, vh * 0.04], [vw * 0.97, vh * 0.96], [vw * 0.03, vh * 0.96]],
        dtype=np.float64,
    )
    dst_q = np.array([v_OFL, v_OFR, v_PRR, v_PRL], dtype=np.float64)
    H_inv = find_homography(dst_q, src_q)

    lyy, lxx = np.mgrid[ly0:ly1, lx0:lx1].astype(np.float64)
    denom = H_inv[2, 0] * lxx + H_inv[2, 1] * lyy + 1.0
    uv_x = (H_inv[0, 0] * lxx + H_inv[0, 1] * lyy + H_inv[0, 2]) / denom
    uv_y = (H_inv[1, 0] * lxx + H_inv[1, 1] * lyy + H_inv[1, 2]) / denom
    nu = (uv_x - vw * 0.03) / (vw * 0.94)
    nv = (uv_y - vh * 0.04) / (vh * 0.92)

    # Apply subtle concave barrel depth cue on nv (pushes center slightly deeper)
    nv_curved = nv + 0.055 * np.sin(np.pi * np.clip(nv, 0.0, 1.0)) * (1.0 - 0.15 * np.abs(nu - 0.5))
    sx_v = (vw * 0.03 + nu * vw * 0.94).astype(np.float32)
    sy_v = (vh * 0.04 + nv_curved * vh * 0.92).astype(np.float32)

    vel_sample = sample_bilinear(velvet_rgba.astype(np.float32), sx_v, sy_v)
    in_vel = (nu >= 0.0) & (nu <= 1.0) & (nv >= 0.0) & (nv <= 1.0)

    # Rich cylindrical lighting: subtle shadow under top overhanging arch & bottom hinge,
    # warm golden treasure bounce right up the middle!
    cyl_shade = 0.68 + 0.36 * np.sin(np.pi * np.clip(nv, 0.0, 1.0)) ** 0.7
    # Slight darker left corner & deeper recessed arch feel
    side_ao = np.clip(np.minimum(nu, 1.0 - nu) / 0.06, 0.42, 1.0)
    top_ao = np.clip(nv / 0.09, 0.45, 1.0)
    bot_ao = np.clip((1.0 - nv) / 0.10, 0.40, 1.0)
    ao = (cyl_shade * side_ao * top_ao * bot_ao).astype(np.float32)[:, :, None]

    # Golden upward glow reflection from chest mouth onto lower-center velvet lining
    glow_u = np.exp(-((nu - 0.49) / 0.36) ** 2)
    glow_v = np.exp(-((nv - 0.80) / 0.42) ** 2)
    bounce = (glow_u * glow_v).astype(np.float32)

    vel_rgb = vel_sample[:, :, :3] * ao * 0.95
    vel_rgb[:, :, 0] += bounce * 68.0
    vel_rgb[:, :, 1] += bounce * 44.0
    vel_rgb[:, :, 2] += bounce * 10.0

    # Smooth AA border into brass rim
    aa_u = np.clip(np.minimum(nu, 1.0 - nu) * 60.0, 0.0, 1.0)
    aa_v = np.clip(np.minimum(nv, 1.0 - nv) * 35.0, 0.0, 1.0)
    vel_a = np.where(in_vel, aa_u * aa_v * 255.0, 0.0).astype(np.float32)

    vel_layer = np.zeros((WORK_H, WORK_W, 4), dtype=np.float32)
    vel_layer[ly0:ly1, lx0:lx1, :3] = np.clip(vel_rgb, 0, 255)
    vel_layer[ly0:ly1, lx0:lx1, 3] = vel_a
    lid_open = alpha_over(lid_open, vel_layer)

    # 4c. Crisp antique brass trim bevel highlights, corner brackets, rivets, dark outline,
    # upside-down top hasp tongue, and two relaxed unbuckled upper strap tips!
    trim_im = Image.new("RGBA", (WORK_W, WORK_H), (0, 0, 0, 0))
    tdr = ImageDraw.Draw(trim_im)

    # Inner dark recess outline around velvet opening
    tdr.polygon(
        [tuple(v_OFL), tuple(v_OFR), tuple(v_PRR), tuple(v_PRL)],
        outline=(26, 17, 19, 255),
        width=5,
    )
    # Top & right brass rim beveled highlight strokes
    tdr.line([tuple(O_FL + [4, 7]), tuple(O_FR + [-4, 5])], fill=(208, 176, 108, 230), width=5)
    tdr.line([tuple(O_FR + [-6, 6]), tuple(P_RR + [-6, -2])], fill=(192, 158, 92, 220), width=4)
    tdr.line([tuple(O_FL + [5, 7]), tuple(P_RL + [5, -2])], fill=(172, 140, 80, 210), width=4)
    # Dark bottom shadow edge on top brass rail
    tdr.line([tuple(v_OFL + [0, -2]), tuple(v_OFR + [0, -2])], fill=(88, 66, 36, 220), width=3)

    # Riveted antique brass corner guards at O_FL and O_FR
    for corner, sx_dir in [(O_FL, 1), (O_FR, -1)]:
        cg = [
            tuple(corner + np.array([-4 * sx_dir, -4])),
            tuple(corner + np.array([58 * sx_dir, -2])),
            tuple(corner + np.array([54 * sx_dir, 20])),
            tuple(corner + np.array([18 * sx_dir, 20])),
            tuple(corner + np.array([16 * sx_dir, 46])),
            tuple(corner + np.array([-3 * sx_dir, 44])),
        ]
        tdr.polygon(cg, fill=(176, 143, 79, 255), outline=(28, 22, 20, 255))
        for rx, ry in [(11, 8), (38, 8), (8, 30)]:
            p = corner + np.array([rx * sx_dir, ry])
            tdr.ellipse([p[0] - 3, p[1] - 3, p[0] + 3, p[1] + 3], fill=(95, 72, 38, 255))

    # Central flipped-up brass clasp knuckle & hasp plate right on top rail (matches closed x-frac!)
    clasp_frac = (540.0 - P_FL_RAW[0]) / (P_FR_RAW[0] - P_FL_RAW[0])
    clasp_top = O_FL * (1.0 - clasp_frac) + O_FR * clasp_frac
    hasp_rect = [
        clasp_top[0] - 42,
        clasp_top[1] - 24,
        clasp_top[0] + 42,
        clasp_top[1] + 16,
    ]
    tdr.rounded_rectangle(hasp_rect, radius=7, fill=(184, 150, 84, 255), outline=(26, 20, 18, 255), width=4)
    tdr.rounded_rectangle(
        [clasp_top[0] - 28, clasp_top[1] - 14, clasp_top[0] + 28, clasp_top[1] + 2],
        radius=4,
        fill=(132, 104, 52, 255),
        outline=(42, 30, 20, 255),
        width=2,
    )

    # Two short unbuckled saddle-brown leather upper strap tips draping softly over top flipped lip
    for raw_sx, droop_x in [(302.0, -8.0), (800.0, 9.0)]:
        sf = (raw_sx - P_FL_RAW[0]) / (P_FR_RAW[0] - P_FL_RAW[0])
        sp = O_FL * (1.0 - sf) + O_FR * sf
        strap_poly = [
            (sp[0] - 24, sp[1] - 12),
            (sp[0] + 24, sp[1] - 13),
            (sp[0] + 26 + droop_x * 0.4, sp[1] + 28),
            (sp[0] + droop_x, sp[1] + 48),
            (sp[0] - 22 + droop_x * 0.4, sp[1] + 27),
        ]
        # Soft drop shadow under strap tip on velvet
        sh_poly = [(x + 4, y + 6) for (x, y) in strap_poly]
        tdr.polygon(sh_poly, fill=(18, 8, 12, 130))
        tdr.polygon(strap_poly, fill=(112, 68, 43, 255), outline=(26, 18, 15, 255))
        # Subtle worn leather highlight + 2 buckle pin holes
        tdr.line(
            [(sp[0] - 14, sp[1] - 6), (sp[0] - 12 + droop_x * 0.3, sp[1] + 24)],
            fill=(146, 94, 60, 190),
            width=4,
        )
        for hy in (10, 24):
            tdr.ellipse(
                [sp[0] - 3 + droop_x * 0.2, sp[1] + hy - 3, sp[0] + 3 + droop_x * 0.2, sp[1] + hy + 3],
                fill=(32, 18, 14, 255),
            )

    # Crisp dark espresso-slate outer border around top & left rim
    tdr.line([tuple(O_FL + [-4, -1]), tuple(P_RL + [-3, 1])], fill=(24, 19, 24, 255), width=6)
    tdr.line([tuple(O_FL + [-4, -1]), tuple(O_FR + [4, -3])], fill=(24, 19, 24, 255), width=6)
    tdr.line([tuple(O_FR + [2, -2]), tuple(P_RR + [1, 2])], fill=(26, 20, 24, 255), width=5)

    # Rear hinge brass pins connecting open lid neatly to P_RL..P_RR
    for hf in (0.14, 0.86):
        hp = P_RL * (1.0 - hf) + P_RR * hf
        tdr.rounded_rectangle(
            [hp[0] - 24, hp[1] - 10, hp[0] + 24, hp[1] + 10],
            radius=5,
            fill=(136, 106, 56, 255),
            outline=(24, 18, 16, 255),
            width=3,
        )

    # Add subtle hand-painted matte gouache patina modulation to open lid brass rim rails
    rng_pat = np.random.default_rng(77)
    pat_small = ndimage.gaussian_filter(rng_pat.normal(0.0, 1.0, (WORK_H // 8, WORK_W // 8)).astype(np.float32), 1.6)
    pat = np.array(Image.fromarray(pat_small).resize((WORK_W, WORK_H), Image.Resampling.BILINEAR))
    trim_arr = np.array(trim_im, dtype=np.float32)
    is_brass_rim = (lid_open[:, :, 3] > 200) & (vel_layer[:, :, 3] < 40) & (
        lid_open[:, :, 0] > lid_open[:, :, 2] + 35
    )
    lid_open[is_brass_rim, :3] *= np.clip(0.90 + 0.11 * pat[is_brass_rim], 0.72, 1.06)[:, None]
    # Darken lower rear brass rail gently near hinge crease so no harsh double-bar glare competes with cavity
    hinge_y_map = P_RL[1] + ((xx - P_RL[0]) / (P_RR[0] - P_RL[0])) * (P_RR[1] - P_RL[1])
    hinge_ao = np.clip((hinge_y_map - yy) / 42.0, 0.52, 1.0)[:, :, None]
    lid_open[:, :, :3] *= hinge_ao

    lid_open = alpha_over(lid_open, trim_arr)
    work_lid_open = np.clip(lid_open, 0, 255).astype(np.uint8)

    # --- 5. Painterly golden trapezoidal opening light cone (chest_shine.png) ---
    shine_w, shine_h = 1040, 680
    syy, sxx = np.mgrid[0:shine_h, 0:shine_w].astype(np.float32)
    # Bottom edge spans roughly x=[190..870], fans outward at top to x=[30..1010]
    vt = 1.0 - syy / float(shine_h - 1)  # 0 at bottom mouth, 1 at top
    half_span = 335.0 + vt * 165.0
    center_x = 528.0 + vt * 4.0
    dx_n = np.abs(sxx - center_x) / half_span
    horiz = np.clip((1.0 - dx_n) / 0.28, 0.0, 1.0) ** 1.45
    # Rich core glow rising from chest mouth and dissolving smoothly before top edge
    vert = (np.clip(1.0 - vt, 0.0, 1.0) ** 1.35) * np.clip(vt / 0.06, 0.0, 1.0)
    # Soft painterly diagonal god-rays inside cone
    angle_u = (sxx - center_x) / np.maximum(140.0, half_span)
    rays = (
        0.86
        + 0.09 * np.sin(angle_u * 13.0 + 0.4)
        + 0.06 * np.sin(angle_u * 23.0 - 1.1)
    )
    sa = np.clip(horiz * vert * rays * 0.92, 0.0, 1.0)
    # Bottom mouth warm slanted clip (slight upward tilt matching chest rim slope)
    mouth_y = shine_h - 52 + (sxx - center_x) * 0.075
    mouth_fade = np.clip((mouth_y - syy) / 36.0, 0.0, 1.0)
    sa *= mouth_fade

    # Core hot champagne-gold (#FFF0A8) -> mid warm amber-gold (#F6BD44) -> soft honey edge (#E49A28)
    core_t = np.clip((1.0 - vt * 1.15) * (1.0 - dx_n * 0.9), 0.0, 1.0)
    sr = 232.0 + core_t * 23.0
    sg = 166.0 + core_t * 76.0
    sb = 48.0 + core_t * 116.0
    shine_rgba = np.zeros((shine_h, shine_w, 4), dtype=np.uint8)
    shine_rgba[:, :, 0] = np.clip(sr, 0, 255).astype(np.uint8)
    shine_rgba[:, :, 1] = np.clip(sg, 0, 255).astype(np.uint8)
    shine_rgba[:, :, 2] = np.clip(sb, 0, 255).astype(np.uint8)
    shine_rgba[:, :, 3] = np.clip(sa * 255.0, 0, 255).astype(np.uint8)

    # Downscale unified layers cleanly to runtime resolution
    def resize_work(arr: np.ndarray) -> Image.Image:
        return Image.fromarray(arr, mode="RGBA").resize((OUT_W, OUT_H), Image.Resampling.LANCZOS)

    layers = {
        "trunk_closed.png": resize_work(work_closed),
        "trunk_stroke.png": resize_work(work_stroke),
        "trunk_base.png": resize_work(work_base),
        "trunk_base_open.png": resize_work(work_base_open),
        "trunk_interior_cavity.png": resize_work(work_cavity),
        "trunk_lid_closed.png": resize_work(work_lid_closed),
        "trunk_lid_open.png": resize_work(work_lid_open),
        "trunk_strap_left.png": Image.fromarray(strap_l, mode="RGBA").resize(
            (int(round(strap_l.shape[1] * FINAL_SCALE)), int(round(strap_l.shape[0] * FINAL_SCALE))),
            Image.Resampling.LANCZOS,
        ),
        "trunk_strap_right.png": Image.fromarray(strap_r, mode="RGBA").resize(
            (int(round(strap_r.shape[1] * FINAL_SCALE)), int(round(strap_r.shape[0] * FINAL_SCALE))),
            Image.Resampling.LANCZOS,
        ),
        "chest_shine.png": Image.fromarray(shine_rgba, mode="RGBA"),
    }

    meta = {
        "work_size": [WORK_W, WORK_H],
        "out_size": [OUT_W, OUT_H],
        "final_scale": FINAL_SCALE,
        "points_out": {
            "P_FL": (P_FL * FINAL_SCALE).round(1).tolist(),
            "P_FR": (P_FR * FINAL_SCALE).round(1).tolist(),
            "P_RR": (P_RR * FINAL_SCALE).round(1).tolist(),
            "P_RL": (P_RL * FINAL_SCALE).round(1).tolist(),
            "B_FL": (B_FL * FINAL_SCALE).round(1).tolist(),
            "B_FR": (B_FR * FINAL_SCALE).round(1).tolist(),
            "B_RR": (B_RR * FINAL_SCALE).round(1).tolist(),
            "O_FL": (O_FL * FINAL_SCALE).round(1).tolist(),
            "O_FR": (O_FR * FINAL_SCALE).round(1).tolist(),
            "HANDLE": (HANDLE * FINAL_SCALE).round(1).tolist(),
            "HINGE_MID": (((P_RL + P_RR) * 0.5) * FINAL_SCALE).round(1).tolist(),
            "BASE_BOTTOM_MID": (((B_FL + B_FR) * 0.5) * FINAL_SCALE).round(1).tolist(),
            "STRAPS": {
                "left_topleft_out": [
                    round((strap_l_box[0] + PAD_X) * FINAL_SCALE, 1),
                    round((strap_l_box[2] + PAD_TOP) * FINAL_SCALE, 1),
                ],
                "right_topleft_out": [
                    round((strap_r_box[0] + PAD_X) * FINAL_SCALE, 1),
                    round((strap_r_box[2] + PAD_TOP) * FINAL_SCALE, 1),
                ],
            },
        },
    }
    return layers, meta


def build_ticket_props() -> tuple[dict[str, Image.Image], dict]:
    raw_rgb = np.array(Image.open(SRC_DIR / "raw_ticket_props.jpg").convert("RGB"))
    keyed = flood_chroma_key(
        raw_rgb,
        include_interior_green_holes=True,
        green_dom_thresh=48.0,
        min_g=128.0,
        despill_ring=4,
    )
    fg = keyed[:, :, 3] > 60
    lbl, n = ndimage.label(ndimage.binary_dilation(fg, iterations=4))
    comps = []
    for i in range(1, n + 1):
        ys, xs = np.where((lbl == i) & fg)
        if len(xs) < 1500:
            continue
        comps.append((int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max()), len(xs)))
    assert len(comps) == 4, f"Expected 4 ticket props, got {len(comps)}: {comps}"

    # Identify each of the 4 props geometrically:
    # - leftmost tall -> hanging luggage tag
    # - rightmost -> sea-teal triple-wave express ticket
    # - middle-upper -> ochre steam-wheel ticket
    # - middle-lower -> dusty coral moon+lantern stamp
    comps.sort(key=lambda c: c[0])
    tag_box = comps[0]
    teal_box = comps[3]
    mids = sorted([comps[1], comps[2]], key=lambda c: c[1])
    ochre_box, coral_box = mids[0], mids[1]

    def crop_resize(box, max_dim: int, pad: int = 8) -> Image.Image:
        x0, y0, x1, y1, _ = box
        h, w, _ = keyed.shape
        sub = keyed[max(0, y0 - pad) : min(h, y1 + pad + 1), max(0, x0 - pad) : min(w, x1 + pad + 1)]
        im = Image.fromarray(sub, mode="RGBA")
        # Gentle moody harmony with trunk palette (-6% brightness so cream paper doesn't glow neon)
        r, g, b, a = im.split()
        rgb = Image.merge("RGB", (r, g, b))
        rgb = ImageEnhance.Brightness(rgb).enhance(0.92)
        im = Image.merge("RGBA", (*rgb.split(), a))
        scale = min(1.0, max_dim / float(max(im.size)))
        nw, nh = max(1, int(round(im.width * scale))), max(1, int(round(im.height * scale)))
        return im.resize((nw, nh), Image.Resampling.LANCZOS)

    tag_im = crop_resize(tag_box, 300)
    ochre_im = crop_resize(ochre_box, 220)
    coral_im = crop_resize(coral_box, 190)
    teal_im = crop_resize(teal_box, 220)

    # Locate top inner apex of twine loop on tag_im for exact pendulum pivot
    ta = np.array(tag_im)[:, :, 3]
    top_ys = np.where(ta.max(axis=1) > 120)[0]
    top_y = int(top_ys[0]) if len(top_ys) else 8
    band_xs = np.where(ta[top_y : top_y + 18].max(axis=0) > 120)[0]
    pivot_x = float(band_xs.mean()) if len(band_xs) else tag_im.width * 0.5
    pivot_y = float(top_y + 9)

    props = {
        "ticket_tag_hanging.png": tag_im,
        "ticket_burst_ochre.png": ochre_im,
        "ticket_burst_coral.png": coral_im,
        "ticket_burst_teal.png": teal_im,
    }
    pmeta = {
        "tag_size": list(tag_im.size),
        "tag_pivot": [round(pivot_x, 1), round(pivot_y, 1)],
        "ochre_size": list(ochre_im.size),
        "coral_size": list(coral_im.size),
        "teal_size": list(teal_im.size),
    }
    return props, pmeta


def write_png_import(png_path: Path):
    """Write Godot 4.5.1 compatible lossless .png.import stub (Godot --import refreshes UID/ctex)."""
    rel = png_path.relative_to(ROOT).as_posix()
    imp_path = Path(str(png_path) + ".import")
    if imp_path.exists():
        return
    content = f"""[remap]

importer="texture"
type="CompressedTexture2D"
metadata={{
"vram_texture": false
}}

[deps]

source_file="res://{rel}"

[params]

compress/mode=0
compress/high_quality=false
compress/lossy_quality=0.7
compress/uastc_level=0
compress/rdo_quality_loss=0.0
compress/hdr_compression=1
compress/normal_map=0
compress/channel_pack=0
mipmaps/generate=false
mipmaps/limit=-1
roughness/mode=0
roughness/src_normal=""
process/channel_remap/red=0
process/channel_remap/green=1
process/channel_remap/blue=2
process/channel_remap/alpha=3
process/fix_alpha_border=true
process/premult_alpha=false
process/normal_map_invert_y=false
process/hdr_as_srgb=false
process/hdr_clamp_exposure=false
process/size_limit=0
detect_3d/compress_to=1
"""
    imp_path.write_text(content, encoding="utf-8")


def build_audit_sheet(pool: Image.Image, layers: dict[str, Image.Image], props: dict[str, Image.Image], meta: dict):
    """Build dark + light alpha audit & closed/hover/open composite preview."""
    SCRATCH_DIR.mkdir(parents=True, exist_ok=True)
    W, H = 1920, 1080
    sheet = Image.new("RGB", (W, H), (14, 14, 18))
    dr = ImageDraw.Draw(sheet)

    def paste_fit(dst: Image.Image, src: Image.Image, box: tuple[int, int, int, int]):
        x0, y0, x1, y1 = box
        bw, bh = x1 - x0, y1 - y0
        s = min(bw / src.width, bh / src.height)
        nw, nh = int(src.width * s), int(src.height * s)
        r = src.resize((nw, nh), Image.Resampling.LANCZOS)
        dst.paste(r, (x0 + (bw - nw) // 2, y0 + (bh - nh) // 2), r)

    # Compose mock 16:9 scene on #000000 void for closed / hover / open
    def compose_scene(mode: str) -> Image.Image:
        sc = Image.new("RGBA", (1480, 900), (0, 0, 0, 255))
        # Platform pool centered low
        sc.alpha_composite(pool, (80, 385))
        # Ground contact shadow oval under trunk
        sh = Image.new("RGBA", (1480, 900), (0, 0, 0, 0))
        ImageDraw.Draw(sh).ellipse([240, 560, 1210, 770], fill=(0, 0, 0, 170))
        sh = sh.filter(ImageFilter.GaussianBlur(28))
        sc.alpha_composite(sh)

        tx, ty = 155, -20
        if mode == "hover":
            sc.alpha_composite(layers["trunk_stroke.png"], (tx, ty))
            sc.alpha_composite(layers["trunk_closed.png"], (tx, ty))
        elif mode == "closed":
            sc.alpha_composite(layers["trunk_closed.png"], (tx, ty))
        elif mode == "seam_check":
            # Verify base + closed_lid reconstructs closed with ZERO seam gap
            sc.alpha_composite(layers["trunk_base.png"], (tx, ty))
            sc.alpha_composite(layers["trunk_lid_closed.png"], (tx, ty))
        elif mode == "open":
            sc.alpha_composite(layers["trunk_lid_open.png"], (tx, ty))
            sc.alpha_composite(layers["trunk_interior_cavity.png"], (tx, ty))
            sc.alpha_composite(layers["chest_shine.png"], (tx + 55, ty - 140))
            sc.alpha_composite(layers["trunk_base_open.png"], (tx, ty))
            # Unbuckled flopped straps with ZERO double-buckle ghost!
            sl = layers["trunk_strap_left.png"].rotate(-14, expand=True, resample=Image.Resampling.BICUBIC)
            sr = layers["trunk_strap_right.png"].rotate(13, expand=True, resample=Image.Resampling.BICUBIC)
            lx, ly = meta["points_out"]["STRAPS"]["left_topleft_out"]
            rx, ry = meta["points_out"]["STRAPS"]["right_topleft_out"]
            sc.alpha_composite(sl, (tx + int(lx) - 18, ty + int(ly) + 18))
            sc.alpha_composite(sr, (tx + int(rx) + 2, ty + int(ry) + 18))

        # Hang luggage tag from right brass ring handle (subtle moody scale & warm tint)
        hx, hy = meta["points_out"]["HANDLE"]
        tag = props["ticket_tag_hanging.png"]
        ts_scale = 0.36
        ts = tag.resize((int(tag.width * ts_scale), int(tag.height * ts_scale)), Image.Resampling.LANCZOS)
        px = int(meta["props"]["tag_pivot"][0] * ts_scale)
        py = int(meta["props"]["tag_pivot"][1] * ts_scale)
        sc.alpha_composite(ts, (tx + int(hx) - px, ty + int(hy) - py - 4))
        return sc

    # Top row: Closed (dark), Hover white stroke (dark), Open velvet+shine (dark)
    panels = [
        ("CLOSED (pure #000 void)", compose_scene("closed"), (10, 28, 635, 420), (0, 0, 0)),
        ("HOVER (#FFFFFF stroke)", compose_scene("hover"), (648, 28, 1273, 420), (0, 0, 0)),
        ("OPEN (velvet + shine + base lock)", compose_scene("open"), (1286, 28, 1910, 420), (0, 0, 0)),
    ]
    for label, im, box, bg in panels:
        dr.rectangle(box, fill=bg, outline=(70, 72, 82))
        paste_fit(sheet, im, box)
        dr.text((box[0] + 6, box[1] - 18), label, fill=(220, 224, 232))

    # Bottom-left: Pure WHITE #FFFFFF alpha fringe audit (trunk_closed + ticket props!)
    wbox = (10, 460, 635, 1065)
    dr.rectangle(wbox, fill=(255, 255, 255), outline=(120, 120, 120))
    paste_fit(sheet, layers["trunk_closed.png"], (20, 470, 625, 830))
    px = 35
    for k in ["ticket_tag_hanging.png", "ticket_burst_ochre.png", "ticket_burst_coral.png", "ticket_burst_teal.png"]:
        paste_fit(sheet, props[k], (px, 845, px + 135, 1050))
        px += 145
    dr.text((wbox[0] + 6, wbox[1] - 18), "WHITE #FFFFFF ALPHA FRINGE AUDIT (check zero green halo!)", fill=(255, 230, 130))

    # Bottom-middle: Side-by-side seam reconstruction check (base + lid_closed vs closed) + open lid closeup
    sbox = (648, 460, 1273, 760)
    dr.rectangle(sbox, fill=(0, 0, 0), outline=(70, 72, 82))
    paste_fit(sheet, compose_scene("seam_check"), sbox)
    dr.text((sbox[0] + 6, sbox[1] - 18), "SEAM RECONSTRUCTION (trunk_base + trunk_lid_closed)", fill=(160, 235, 180))

    lbox = (648, 790, 1273, 1065)
    dr.rectangle(lbox, fill=(18, 18, 26), outline=(70, 72, 82))
    paste_fit(sheet, layers["trunk_lid_open.png"], lbox)
    dr.text((lbox[0] + 6, lbox[1] - 18), "OPEN LID ISOLATED (warped velvet + real right endcap)", fill=(220, 200, 240))

    # Bottom-right: Vanilla Act 3 comparison
    vbox = (1286, 460, 1910, 1065)
    dr.rectangle(vbox, fill=(10, 12, 16), outline=(70, 72, 82))
    vref = SCRATCH_DIR / "vanilla_chest_ref_board_clean.png"
    if vref.exists():
        vim = Image.open(vref).convert("RGBA")
        paste_fit(sheet, vim, vbox)
    dr.text((vbox[0] + 6, vbox[1] - 18), "VANILLA ACT 1/2/3 REFERENCE BOARD", fill=(180, 210, 240))

    out_path = SCRATCH_DIR / "rail_chest_cut_audit.png"
    sheet.save(out_path)
    print(f"Saved audit contact sheet -> {out_path}")


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    pool = build_platform_pool()
    layers, meta = build_trunk_layers()
    props, pmeta = build_ticket_props()
    meta["props"] = pmeta
    meta["pool_size"] = list(pool.size)

    all_out: dict[str, Image.Image] = {"platform_pool.png": pool}
    all_out.update(layers)
    all_out.update(props)

    total_bytes = 0
    for name, im in all_out.items():
        p = OUT_DIR / name
        im.save(p, format="PNG", optimize=True)
        write_png_import(p)
        sz = p.stat().st_size
        total_bytes += sz
        # Check residual bright-green edge pixel count on alpha > 40
        arr = np.array(im)
        r, g, b, a = arr[:, :, 0].astype(int), arr[:, :, 1].astype(int), arr[:, :, 2].astype(int), arr[:, :, 3]
        bright_green = int(((a > 40) & (g > 160) & (g - r > 55) & (g - b > 55)).sum())
        print(f"  {name:28s} {im.width:4d}x{im.height:<4d}  {sz/1024:6.1f} KiB  green_leaks={bright_green}")

    print(f"Total runtime PNG size: {total_bytes/1024/1024:.2f} MiB ({len(all_out)} textures)")

    meta_path = SRC_DIR / "rail_chest_layout.json"
    meta_path.write_text(json.dumps(meta, indent=2), encoding="utf-8")
    print(f"Saved layout metadata -> {meta_path}")
    print(json.dumps(meta["points_out"], indent=2))

    build_audit_sheet(pool, layers, props, meta)


if __name__ == "__main__":
    main()
