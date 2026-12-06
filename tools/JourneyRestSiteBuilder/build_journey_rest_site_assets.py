#!/usr/bin/env python3
"""Deterministic asset baker for Act 3 Journey ("征程") Coastal Open-Air Railway Station Rest Site.

Builds:
  1. True 32:15 (`2048x960`) ultrawide-safe open-air coastal railway station background plate
     (`journey_rest_site_bg.png`) by SIFT-registering `bg_station_open_outpaint_raw.png` around
     the locked 16:9 centerpiece `bg_station_open_raw.png` (ZERO Rorschach mirror symmetry!).
  2. Horizon-locked painted-ocean mask (`journey_rest_site_ocean_mask.png`) for the seam-free
     analytic sea shader (`journey_rest_site_sea.gdshader`).
  3. Twilight-graded `station_hearth.png` + `station_hearth_lit_glow.png` (fire-lit inner stone
     rim & embers overlay toggled inside `%RestSiteLighting`), plus `station_bench.png` &
     `station_bench_lit_glow.png`.
  4. Razor-clean RGBA cutouts of all 5 bespoke Slay the Spire 2 rest-site characters:
     - `char_ironclad.png` (relaxed seated on waiting bench)
     - `char_silent.png` (leaning casually against canopy stone pillar)
     - `char_defect.png` (upright 1-point platform perspective `inscene_defect_platform_persp_raw.png`)
     - `char_necrobinder.png` & `char_osty.png` (cleanly split with static flames removed so live
       animated vanilla-style blue soul-fire shaders + dual sand contact shadows drive both!)
     - `char_regent.png` (monolithic stone throne + minion with leftover lantern rim neutralized)
  5. Visual QA sheets (`alpha_audit_sheet.png`, `mockup_1080p_ui.png`, `ocean_mask_preview.png`).
"""

from __future__ import annotations

import json
from collections import deque
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

ROOT = Path(__file__).resolve().parents[2]
SRC_DIR = ROOT / "source_assets" / "backgrounds" / "journey_rest_site"
OUT_DIR = ROOT / "images" / "rooms" / "journey_rest_site"
REVIEW_DIR = ROOT / "build" / "journey-rest-site" / "baker_review"

PLATE_W = 2048
PLATE_H = 960


def extract_chroma_rgba(
    raw_path: Path,
    key_mode: str,
    low_thresh: float = 28.0,
    high_thresh: float = 82.0,
    shadow_thresh: float | None = None,
    max_dim: int = 768,
    pad: int = 16,
) -> Image.Image:
    """Border-connected optical chroma-key extraction with spill suppression and edge color recovery."""
    im = Image.open(raw_path).convert("RGB")
    rgb = np.asarray(im, dtype=np.float32)
    h, w, _ = rgb.shape
    r, g, b = rgb[:, :, 0], rgb[:, :, 1], rgb[:, :, 2]

    if key_mode == "green":
        excess = g - np.maximum(r, b)
        key_rgb = np.array([0.0, 255.0, 0.0], dtype=np.float32)
    elif key_mode == "magenta":
        excess = np.minimum(r, b) - g
        key_rgb = np.array([255.0, 0.0, 255.0], dtype=np.float32)
    else:
        raise ValueError(f"Unknown key_mode: {key_mode}")

    seed_thresh = shadow_thresh if shadow_thresh is not None else low_thresh
    bg_candidate = excess > seed_thresh
    visited = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()

    for x in range(w):
        if bg_candidate[0, x] and not visited[0, x]:
            visited[0, x] = True
            q.append((0, x))
        if bg_candidate[h - 1, x] and not visited[h - 1, x]:
            visited[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if bg_candidate[y, 0] and not visited[y, 0]:
            visited[y, 0] = True
            q.append((y, 0))
        if bg_candidate[y, w - 1] and not visited[y, w - 1]:
            visited[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        if cy > 0 and bg_candidate[cy - 1, cx] and not visited[cy - 1, cx]:
            visited[cy - 1, cx] = True
            q.append((cy - 1, cx))
        if cy + 1 < h and bg_candidate[cy + 1, cx] and not visited[cy + 1, cx]:
            visited[cy + 1, cx] = True
            q.append((cy + 1, cx))
        if cx > 0 and bg_candidate[cy, cx - 1] and not visited[cy, cx - 1]:
            visited[cy, cx - 1] = True
            q.append((cy, cx - 1))
        if cx + 1 < w and bg_candidate[cy, cx + 1] and not visited[cy, cx + 1]:
            visited[cy, cx + 1] = True
            q.append((cy, cx + 1))

    enclosed_chroma = excess > (high_thresh + 18.0)
    bg_region = visited | enclosed_chroma

    bg_dilated = (
        np.asarray(
            Image.fromarray((bg_region.astype(np.uint8) * 255), mode="L").filter(ImageFilter.MaxFilter(5)),
            dtype=np.uint8,
        )
        > 0
    )

    alpha = np.ones((h, w), dtype=np.float32)
    alpha[bg_region] = 0.0

    transition = bg_dilated & (~bg_region) & (excess > low_thresh * 0.45)
    t_val = np.clip((excess - low_thresh * 0.45) / max(high_thresh - low_thresh * 0.45, 1.0), 0.0, 1.0)
    alpha[transition] = 1.0 - t_val[transition]

    if shadow_thresh is not None and shadow_thresh < high_thresh:
        soft_ext = visited & (excess < high_thresh)
        alpha[soft_ext] = 0.0

    out_rgb = rgb.copy()
    edge_band = (alpha > 0.01) & bg_dilated

    if key_mode == "green":
        max_rb = np.maximum(out_rgb[:, :, 0], out_rgb[:, :, 2])
        spill = np.maximum(0.0, out_rgb[:, :, 1] - max_rb)
        out_rgb[:, :, 1] = np.where(edge_band, out_rgb[:, :, 1] - spill * 0.96, out_rgb[:, :, 1])
        inner_band = (
            np.asarray(
                Image.fromarray((bg_region.astype(np.uint8) * 255), mode="L").filter(ImageFilter.MaxFilter(9)),
                dtype=np.uint8,
            )
            > 0
        ) & (alpha > 0.01)
        out_rgb[:, :, 1] = np.where(inner_band, np.minimum(out_rgb[:, :, 1], max_rb + 6.0), out_rgb[:, :, 1])
    else:
        min_rb = np.minimum(out_rgb[:, :, 0], out_rgb[:, :, 2])
        spill = np.maximum(0.0, min_rb - out_rgb[:, :, 1])
        inner_band = (
            np.asarray(
                Image.fromarray((bg_region.astype(np.uint8) * 255), mode="L").filter(ImageFilter.MaxFilter(9)),
                dtype=np.uint8,
            )
            > 0
        ) & (alpha > 0.01)
        for ch_idx in (0, 2):
            out_rgb[:, :, ch_idx] = np.where(
                inner_band & (spill > 6.0),
                out_rgb[:, :, ch_idx] - spill * 0.92,
                out_rgb[:, :, ch_idx],
            )

    semi = (alpha > 0.02) & (alpha < 0.96)
    for c in range(3):
        unmixed = (out_rgb[:, :, c] - (1.0 - alpha) * key_rgb[c] * 0.15) / np.maximum(alpha, 0.25)
        out_rgb[:, :, c] = np.where(semi, np.clip(unmixed, 0.0, 255.0), out_rgb[:, :, c])

    solid = alpha > 0.18
    ys, xs = np.where(solid)
    if len(xs) == 0:
        raise RuntimeError(f"Empty alpha mask after chroma extraction: {raw_path}")

    out_rgb[alpha <= 0.01] = 0.0
    rgba = np.dstack([np.clip(out_rgb, 0, 255).astype(np.uint8), np.clip(alpha * 255.0, 0, 255).astype(np.uint8)])

    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(w, int(xs.max()) + 1 + pad)
    y1 = min(h, int(ys.max()) + 1 + pad)
    cropped = Image.fromarray(rgba[y0:y1, x0:x1], mode="RGBA")

    cw, ch = cropped.size
    if max(cw, ch) > max_dim:
        scale = max_dim / float(max(cw, ch))
        cropped = cropped.resize(
            (max(1, int(round(cw * scale))), max(1, int(round(ch * scale)))),
            Image.Resampling.LANCZOS,
        )

    return cropped


def extract_inscene_rgba(
    raw_path: Path,
    bg_1080_bgr: np.ndarray,
    bg_1080_gray: np.ndarray,
    roi: tuple[int, int, int, int],
    fg_th: float = 20.0,
    bg_th: float = 11.0,
    fill_interior: bool = True,
    min_area: int = 180,
    keep_largest_only: bool = False,
    strip_cast_shadow: bool = True,
    shadow_chroma_max: float = 0.025,
    shadow_luma_min: float = 0.52,
    shadow_diff_max: float = 24.0,
    ground_shadow_zones_vp: list[tuple[int, int, int, int]] | None = None,
    ground_shadow_polys_vp: list[list[tuple[int, int]]] | None = None,
    trim_px: float = 0.55,
    morph_open_size: int = 3,
    exclude_rects_vp: list[tuple[int, int, int, int]] | None = None,
    strip_cool_floor_shadow: bool = False,
    pad: int = 10,
) -> tuple[Image.Image, dict[str, int]]:
    """Extract a razor-clean RGBA sprite painted in-situ on the exact 1080p coastal station plate."""
    x0, y0, x1, y1 = roi
    im = cv2.imread(str(raw_path))
    if im is None:
        raise FileNotFoundError(f"Cannot read in-scene image: {raw_path}")
    im = cv2.resize(im, (1920, 1080), interpolation=cv2.INTER_LANCZOS4)

    warp = np.eye(2, 3, dtype=np.float32)
    im_g = cv2.cvtColor(im, cv2.COLOR_BGR2GRAY).astype(np.float32)
    mask_ref = np.ones((1080, 1920), dtype=np.uint8) * 255
    mask_ref[y0:y1, x0:x1] = 0
    try:
        cv2.findTransformECC(
            bg_1080_gray,
            im_g,
            warp,
            cv2.MOTION_AFFINE,
            (cv2.TERM_CRITERIA_EPS | cv2.TERM_CRITERIA_COUNT, 45, 1e-4),
            mask_ref,
            5,
        )
        aligned = cv2.warpAffine(im, warp, (1920, 1080), flags=cv2.INTER_LINEAR + cv2.WARP_INVERSE_MAP)
    except Exception:
        aligned = im

    ring_pad = 44
    bx0, by0 = max(0, x0 - ring_pad), max(0, y0 - ring_pad)
    bx1, by1 = min(1920, x1 + ring_pad), min(1080, y1 + ring_pad)
    ring = np.ones((by1 - by0, bx1 - bx0), dtype=bool)
    ring[(y0 - by0) : (y1 - by0), (x0 - bx0) : (x1 - bx0)] = False
    bg_ring = bg_1080_bgr[by0:by1, bx0:bx1][ring].astype(np.float32)
    al_ring = aligned[by0:by1, bx0:bx1][ring].astype(np.float32)

    al_roi_raw = aligned[y0:y1, x0:x1].astype(np.float32)
    al_roi = al_roi_raw.copy()
    bg_roi = bg_1080_bgr[y0:y1, x0:x1].astype(np.float32)
    for c in range(3):
        m_bg, s_bg = float(bg_ring[:, c].mean()), max(float(bg_ring[:, c].std()), 1.0)
        m_al, s_al = float(al_ring[:, c].mean()), max(float(al_ring[:, c].std()), 1.0)
        al_roi[:, :, c] = (al_roi[:, :, c] - m_al) * (s_bg / s_al) + m_bg
    al_roi_u8 = np.clip(al_roi, 0, 255).astype(np.uint8)

    diff = np.sqrt(np.mean((al_roi - bg_roi) ** 2, axis=2))
    diff_s = cv2.GaussianBlur(diff, (3, 3), 0)

    bg_norm = bg_roi / np.maximum(bg_roi.sum(axis=2, keepdims=True), 12.0)
    al_norm = al_roi / np.maximum(al_roi.sum(axis=2, keepdims=True), 12.0)
    chroma_diff = np.sqrt(np.mean((al_norm - bg_norm) ** 2, axis=2))
    bg_luma = 0.114 * bg_roi[:, :, 0] + 0.587 * bg_roi[:, :, 1] + 0.299 * bg_roi[:, :, 2]
    al_luma = 0.114 * al_roi[:, :, 0] + 0.587 * al_roi[:, :, 1] + 0.299 * al_roi[:, :, 2]
    luma_ratio = al_luma / np.maximum(bg_luma, 8.0)

    h, w = diff_s.shape
    if strip_cast_shadow:
        is_cast_shadow = (
            (chroma_diff < shadow_chroma_max)
            & (luma_ratio > shadow_luma_min)
            & (luma_ratio < 0.94)
            & (diff_s < shadow_diff_max)
        )
    else:
        is_cast_shadow = np.zeros_like(diff_s, dtype=bool)

    if ground_shadow_zones_vp or ground_shadow_polys_vp:
        gzone = np.zeros((h, w), dtype=np.uint8)
        for gx0, gy0, gx1, gy1 in (ground_shadow_zones_vp or []):
            lx0, ly0 = max(0, gx0 - x0), max(0, gy0 - y0)
            lx1, ly1 = min(w, gx1 - x0), min(h, gy1 - y0)
            if lx1 > lx0 and ly1 > ly0:
                gzone[ly0:ly1, lx0:lx1] = 255
        for poly in (ground_shadow_polys_vp or []):
            pts = np.array([[px - x0, py - y0] for px, py in poly], dtype=np.int32)
            cv2.fillPoly(gzone, [pts], 255)
        strong_floor_shadow = (
            (gzone > 0)
            & (chroma_diff < 0.048)
            & (luma_ratio > 0.20)
            & (luma_ratio < 0.95)
            & (diff_s < 52.0)
        )
        is_cast_shadow = is_cast_shadow | strong_floor_shadow

    bg_seed_map = ((diff_s < bg_th) | is_cast_shadow).astype(np.uint8)
    ext_bg = np.zeros((h + 2, w + 2), dtype=np.uint8)
    ff = bg_seed_map.copy()
    for sx in range(w):
        if ff[0, sx] == 1:
            cv2.floodFill(ff, ext_bg, (sx, 0), 2)
        if ff[h - 1, sx] == 1:
            cv2.floodFill(ff, ext_bg, (sx, h - 1), 2)
    for sy in range(h):
        if ff[sy, 0] == 1:
            cv2.floodFill(ff, ext_bg, (0, sy), 2)
        if ff[sy, w - 1] == 1:
            cv2.floodFill(ff, ext_bg, (w - 1, sy), 2)
    is_ext_bg = ff == 2

    big_holes = np.zeros_like(is_ext_bg)
    if not fill_interior:
        inner_untouched = (~is_ext_bg) & (diff_s < 7.5)
        num_u, lab_u, st_u, _ = cv2.connectedComponentsWithStats(inner_untouched.astype(np.uint8), connectivity=4)
        for i in range(1, num_u):
            if st_u[i, cv2.CC_STAT_AREA] >= 300:
                big_holes[lab_u == i] = True

    gc_mask = np.full((h, w), cv2.GC_PR_FGD, dtype=np.uint8)
    gc_mask[is_ext_bg] = cv2.GC_BGD
    gc_mask[big_holes] = cv2.GC_BGD
    ext_dil = cv2.dilate(is_ext_bg.astype(np.uint8), np.ones((9, 9), np.uint8)) > 0
    gc_mask[ext_dil & (~is_ext_bg) & (diff_s < fg_th)] = cv2.GC_PR_BGD
    gc_mask[(~is_ext_bg) & (~is_cast_shadow) & (diff_s >= fg_th)] = cv2.GC_FGD
    gc_mask[:5, :] = cv2.GC_BGD
    gc_mask[-5:, :] = cv2.GC_BGD
    gc_mask[:, :5] = cv2.GC_BGD
    gc_mask[:, -5:] = cv2.GC_BGD
    if exclude_rects_vp:
        for ex0, ey0, ex1, ey1 in exclude_rects_vp:
            lx0, ly0 = max(0, ex0 - x0), max(0, ey0 - y0)
            lx1, ly1 = min(w, ex1 - x0), min(h, ey1 - y0)
            if lx1 > lx0 and ly1 > ly0:
                gc_mask[ly0:ly1, lx0:lx1] = cv2.GC_BGD
                is_ext_bg[ly0:ly1, lx0:lx1] = True

    bgd_model = np.zeros((1, 65), np.float64)
    fgd_model = np.zeros((1, 65), np.float64)
    cv2.grabCut(al_roi_u8, gc_mask, None, bgd_model, fgd_model, 5, cv2.GC_INIT_WITH_MASK)
    fg = ((gc_mask == cv2.GC_FGD) | (gc_mask == cv2.GC_PR_FGD)).astype(np.uint8)
    if exclude_rects_vp:
        for ex0, ey0, ex1, ey1 in exclude_rects_vp:
            lx0, ly0 = max(0, ex0 - x0), max(0, ey0 - y0)
            lx1, ly1 = min(w, ex1 - x0), min(h, ey1 - y0)
            if lx1 > lx0 and ly1 > ly0:
                fg[ly0:ly1, lx0:lx1] = 0
    if strip_cool_floor_shadow:
        bgr_raw = aligned[y0:y1, x0:x1].astype(np.float32)
        b_c, g_c, r_c = bgr_raw[:, :, 0], bgr_raw[:, :, 1], bgr_raw[:, :, 2]
        cool_floor = (b_c - r_c > 12.0) & (b_c > g_c + 2.0) & (r_c < 72.0)
        fg[cool_floor] = 0

    num, labels, stats, _ = cv2.connectedComponentsWithStats(fg, connectivity=8)
    clean = np.zeros_like(fg, dtype=bool)
    if keep_largest_only and num > 1:
        best_i = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
        clean[labels == best_i] = True
    else:
        for i in range(1, num):
            if stats[i, cv2.CC_STAT_AREA] >= min_area:
                clean[labels == i] = True

    if fill_interior:
        clean = ndimage.binary_fill_holes(clean)
    else:
        inv = ~clean
        nh, lh, sh, _ = cv2.connectedComponentsWithStats(inv.astype(np.uint8), connectivity=4)
        for i in range(1, nh):
            if (
                sh[i, cv2.CC_STAT_LEFT] == 0
                or sh[i, cv2.CC_STAT_TOP] == 0
                or sh[i, cv2.CC_STAT_LEFT] + sh[i, cv2.CC_STAT_WIDTH] == w
                or sh[i, cv2.CC_STAT_TOP] + sh[i, cv2.CC_STAT_HEIGHT] == h
            ):
                continue
            if sh[i, cv2.CC_STAT_AREA] < 450:
                clean[lh == i] = True

    clean_u8 = (clean.astype(np.uint8)) * 255
    if morph_open_size >= 3:
        k_open = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (morph_open_size, morph_open_size))
        clean_u8 = cv2.morphologyEx(clean_u8, cv2.MORPH_OPEN, k_open)
    num2, lab2, st2, _ = cv2.connectedComponentsWithStats((clean_u8 > 0).astype(np.uint8), connectivity=8)
    clean2 = np.zeros_like(clean_u8)
    if keep_largest_only and num2 > 1:
        best_i = 1 + int(np.argmax(st2[1:, cv2.CC_STAT_AREA]))
        clean2[lab2 == best_i] = 255
    else:
        for i in range(1, num2):
            if st2[i, cv2.CC_STAT_AREA] >= min_area:
                clean2[lab2 == i] = 255

    dist_in = cv2.distanceTransform(clean2, cv2.DIST_L2, 3)
    alpha_f = np.clip((dist_in - trim_px) / 1.15, 0.0, 1.0)
    alpha_f = cv2.GaussianBlur(alpha_f, (3, 3), 0.55)

    rgb_u8 = cv2.cvtColor(aligned[y0:y1, x0:x1], cv2.COLOR_BGR2RGB)
    core_mask = (dist_in >= 1.6).astype(np.uint8)
    inpaint_band = ((alpha_f > 0.01) & (core_mask == 0)).astype(np.uint8)
    if np.any(core_mask) and np.any(inpaint_band):
        rgb_clean = cv2.inpaint(rgb_u8, inpaint_band * 255, 2, cv2.INPAINT_TELEA)
        rgb_f = np.where((alpha_f < 0.92)[:, :, None], rgb_clean.astype(np.float32), rgb_u8.astype(np.float32))
    else:
        rgb_f = rgb_u8.astype(np.float32)

    rgb_f[alpha_f <= 0.01] = 0.0
    rgba = np.dstack([np.clip(rgb_f, 0, 255).astype(np.uint8), np.clip(alpha_f * 255.0, 0, 255).astype(np.uint8)])

    ys, xs = np.where(alpha_f > 0.14)
    cx0, cy0 = max(0, int(xs.min()) - pad), max(0, int(ys.min()) - pad)
    cx1, cy1 = min(w, int(xs.max()) + 1 + pad), min(h, int(ys.max()) + 1 + pad)
    crop_rgba = Image.fromarray(rgba[cy0:cy1, cx0:cx1], "RGBA")

    vp_meta = {
        "vp_x0": x0 + cx0,
        "vp_y0": y0 + cy0,
        "vp_w": cx1 - cx0,
        "vp_h": cy1 - cy0,
        "center_x": x0 + cx0 + (cx1 - cx0) // 2,
        "bottom_y": y0 + cy1,
    }
    return crop_rgba, vp_meta


def build_background_plate_and_ocean_mask(
    center_bg_path: Path,
    outpaint_bg_path: Path,
) -> tuple[Image.Image, Image.Image]:
    """Build true 32:15 (2048x960) seamless open-air seaside station plate + horizon-locked ocean mask.

    Uses SIFT affine registration of `bg_station_open_outpaint_raw.png` around the locked central
    16:9 composition `bg_station_open_raw.png` so 21:9 ultrawide displays real painted twilight sea
    (left), dark coastal cliffs & iron railing (right), brooding clouds (top), and continuous
    tracks/platform (bottom) with ZERO mirror symmetry!
    """
    center_bgr = cv2.imread(str(center_bg_path))
    out_bgr = cv2.imread(str(outpaint_bg_path))
    if center_bgr is None or out_bgr is None:
        raise FileNotFoundError(f"Missing open-air station raw assets: {center_bg_path}, {outpaint_bg_path}")

    # Match color statistics of outpaint slightly to center before compositing
    sift = cv2.SIFT_create()
    kp1, des1 = sift.detectAndCompute(cv2.cvtColor(center_bgr, cv2.COLOR_BGR2GRAY), None)
    kp2, des2 = sift.detectAndCompute(cv2.cvtColor(out_bgr, cv2.COLOR_BGR2GRAY), None)
    bf = cv2.BFMatcher()
    matches = bf.knnMatch(des1, des2, k=2)
    good = [m for m, n in matches if m.distance < 0.72 * n.distance]
    pts1 = np.float32([kp1[m.queryIdx].pt for m in good])
    pts2 = np.float32([kp2[m.trainIdx].pt for m in good])
    M_c2o, inliers = cv2.estimateAffinePartial2D(pts1, pts2, method=cv2.RANSAC, ransacReprojThreshold=4.0)
    if M_c2o is None or int(inliers.sum()) < 25:
        raise RuntimeError("SIFT alignment between center open station and outpaint failed.")
    print(f"Open-air station SIFT alignment: {int(inliers.sum())}/{len(good)} inliers")

    # Target placement of center_bgr inside 2048x960 plate: (232, 32) size (1570, 876)
    ch, cw = center_bgr.shape[:2]
    target_w, target_h = 1570, 876
    paste_x, paste_y = 232, 32
    sx = target_w / float(cw)
    sy = target_h / float(ch)
    M_c2p = np.array([[sx, 0.0, float(paste_x)], [0.0, sy, float(paste_y)], [0.0, 0.0, 1.0]], dtype=np.float64)
    M_c2o_3 = np.vstack([M_c2o, [0.0, 0.0, 1.0]])
    # Transform from outpaint -> plate: M_o2p = M_c2p @ inv(M_c2o_3)
    M_o2p = (M_c2p @ np.linalg.inv(M_c2o_3))[:2, :]

    warped_out = cv2.warpAffine(
        out_bgr,
        M_o2p,
        (PLATE_W, PLATE_H),
        flags=cv2.INTER_LANCZOS4,
        borderMode=cv2.BORDER_REPLICATE,
    )
    valid_mask = cv2.warpAffine(
        np.ones((out_bgr.shape[0], out_bgr.shape[1]), dtype=np.uint8) * 255,
        M_o2p,
        (PLATE_W, PLATE_H),
        flags=cv2.INTER_NEAREST,
        borderMode=cv2.BORDER_CONSTANT,
        borderValue=0,
    )

    # Seamlessly blend any tiny uncovered outer sliver at extreme left/right 21:9 edges (pure open sea / dark cliff)
    # using softly blurred smooth gradient extrapolation (ZERO scanline streaks, ZERO mirror symmetry!)
    warped_rgb = cv2.cvtColor(warped_out, cv2.COLOR_BGR2RGB).astype(np.float32)
    row_mid = valid_mask[PLATE_H // 2, :] > 128
    vx = np.where(row_mid)[0]
    vx0, vx1 = int(vx.min()) + 6, int(vx.max()) - 6
    if vx0 > 0:
        # Take a wide smooth patch of open sea/sky directly beside vx0, heavily soften vertical transitions,
        # and cross-fade organically into the far-left twilight mist (zero hard streak, zero shoreline mirror!)
        patch_w = min(220, PLATE_W - vx0 - 1)
        src_patch = warped_rgb[:, vx0 : vx0 + patch_w, :].copy()
        # Smooth out crisp diagonal surf lines in the lower-left sliver so only tranquil deep twilight water extends left
        soft_patch = cv2.GaussianBlur(src_patch, (31, 45), 0)
        # Blend horizontally from vx0-1 leftward using stretched soft ocean + subtle dark vignette
        src_resized = cv2.resize(soft_patch, (vx0 + 24, PLATE_H), interpolation=cv2.INTER_LINEAR)
        # Match column at vx0 exactly so the join at vx0 is 100% invisible
        edge_col = cv2.GaussianBlur(warped_rgb[:, vx0 : vx0 + 8, :], (1, 9), 0).mean(axis=1)
        delta_edge = edge_col - src_resized[:, vx0, :]
        for x in range(vx0):
            t = x / float(max(vx0, 1))  # 0 at far-left edge -> 1 at vx0
            vign = 0.84 + 0.16 * (t ** 0.7)
            warped_rgb[:, x, :] = np.clip((src_resized[:, x, :] + delta_edge * (t ** 1.4)) * vign, 0.0, 255.0)
        # Softly feather 28px across vx0 so the join disappears completely
        blend_w = min(28, vx0)
        for dx in range(blend_w):
            w_orig = 0.5 - 0.5 * np.cos(np.pi * dx / float(blend_w))
            col_smooth = cv2.GaussianBlur(warped_rgb[:, max(0, vx0 - 4) : vx0 + blend_w + 4, :], (15, 11), 0)[:, dx + 4, :]
            warped_rgb[:, vx0 + dx, :] = warped_rgb[:, vx0 + dx, :] * w_orig + col_smooth * (1.0 - w_orig)
    if vx1 < PLATE_W - 1:
        right_w = PLATE_W - 1 - vx1
        src_r = warped_rgb[:, max(0, vx1 - 140) : vx1, :].copy()
        soft_r = cv2.GaussianBlur(src_r, (35, 35), 0)
        r_resized = cv2.resize(soft_r, (right_w + 16, PLATE_H), interpolation=cv2.INTER_LINEAR)
        edge_r = cv2.GaussianBlur(warped_rgb[:, vx1 - 8 : vx1, :], (1, 13), 0).mean(axis=1)
        delta_r = edge_r - r_resized[:, 0, :]
        for dx in range(1, right_w + 1):
            t = dx / float(max(right_w, 1))
            vign = 1.0 - 0.45 * (t ** 1.15)
            warped_rgb[:, vx1 + dx, :] = np.clip((r_resized[:, dx, :] + delta_r * ((1.0 - t) ** 1.5)) * vign, 0.0, 255.0)

    # Color-match warped_rgb to center_rgb inside overlap region so seam is 100% invisible
    center_scaled_rgb = cv2.cvtColor(
        cv2.resize(center_bgr, (target_w, target_h), interpolation=cv2.INTER_LANCZOS4),
        cv2.COLOR_BGR2RGB,
    ).astype(np.float32)
    ov_out = warped_rgb[paste_y : paste_y + target_h, paste_x : paste_x + target_w, :]
    for c in range(3):
        m_c, s_c = float(center_scaled_rgb[:, :, c].mean()), max(float(center_scaled_rgb[:, :, c].std()), 1.0)
        m_o, s_o = float(ov_out[:, :, c].mean()), max(float(ov_out[:, :, c].std()), 1.0)
        warped_rgb[:, :, c] = np.clip((warped_rgb[:, :, c] - m_o) * (s_c / s_o) + m_c, 0.0, 255.0)

    # Composite locked central 16:9 masterpiece over warped_rgb with smooth 36px cosine border feather!
    feather = 36
    fy = np.ones(target_h, dtype=np.float32)
    fx = np.ones(target_w, dtype=np.float32)
    ramp = 0.5 - 0.5 * np.cos(np.linspace(0.0, np.pi, feather, dtype=np.float32))
    fy[:feather] = ramp
    fy[-feather:] = ramp[::-1]
    fx[:feather] = ramp
    fx[-feather:] = ramp[::-1]
    w2d = (fy[:, None] * fx[None, :])[:, :, None]

    p_arr = warped_rgb.copy()
    p_arr[paste_y : paste_y + target_h, paste_x : paste_x + target_w, :] = (
        center_scaled_rgb * w2d + ov_out * (1.0 - w2d)
    )

    # Subtle Slay the Spire 2 twilight atmosphere balance (keeps dusk horizon glow rich while grounding foreground!)
    arr = np.clip(p_arr / 255.0, 0.0, 1.0)
    arr = np.power(arr, 1.05) * np.array([0.96, 0.96, 0.99], dtype=np.float32)
    yy = np.linspace(0.0, 1.0, PLATE_H, dtype=np.float32)[:, None]
    top_veil = np.clip(1.0 - yy / 0.24, 0.0, 1.0) ** 1.7
    arr = arr * (1.0 - 0.14 * top_veil[:, :, None]) + np.array([0.04, 0.06, 0.12], dtype=np.float32) * (0.14 * top_veil[:, :, None])
    bot_veil = np.clip((yy - 0.86) / 0.14, 0.0, 1.0) ** 1.5
    arr = arr * (1.0 - 0.18 * bot_veil[:, :, None])

    p_u8 = np.clip(arr * 255.0, 0, 255).astype(np.uint8)
    plate_img = Image.fromarray(p_u8, mode="RGB")

    # Horizon-locked painted-ocean mask (strictly BELOW the open-air station's sea horizon at py_norm ≈ 0.246!)
    pr, pg, pb = p_u8[:, :, 0].astype(np.float32), p_u8[:, :, 1].astype(np.float32), p_u8[:, :, 2].astype(np.float32)
    py_norm = np.linspace(0.0, 1.0, PLATE_H, dtype=np.float32)[:, None]
    px_norm = np.linspace(0.0, 1.0, PLATE_W, dtype=np.float32)[None, :]

    horizon_mask = py_norm > 0.246
    seawall_left_x = 0.440 - 0.150 * np.clip((py_norm - 0.24) / 0.76, 0.0, 1.0)
    left_zone = px_norm < seawall_left_x
    blue_sea = (pb - pr > 18.0) & (pg - pr > 8.0) & (pb > 62.0) & horizon_mask & left_zone
    luma = 0.299 * pr + 0.587 * pg + 0.114 * pb
    foam_candidate = (luma > 96.0) & (pb - pr > 2.0) & (pg - pr > 4.0) & horizon_mask & (px_norm < seawall_left_x - 0.03)

    ocean_raw = blue_sea | foam_candidate
    ov = np.zeros((PLATE_H, PLATE_W), dtype=bool)
    oq: deque[tuple[int, int]] = deque()
    for y in range(int(PLATE_H * 0.26), int(PLATE_H * 0.90)):
        for sx_seed in (0, 80, 200):
            if ocean_raw[y, sx_seed] and not ov[y, sx_seed]:
                ov[y, sx_seed] = True
                oq.append((y, sx_seed))
    while oq:
        cy, cx = oq.popleft()
        if cy > 0 and ocean_raw[cy - 1, cx] and not ov[cy - 1, cx]:
            ov[cy - 1, cx] = True
            oq.append((cy - 1, cx))
        if cy + 1 < PLATE_H and ocean_raw[cy + 1, cx] and not ov[cy + 1, cx]:
            ov[cy + 1, cx] = True
            oq.append((cy + 1, cx))
        if cx > 0 and ocean_raw[cy, cx - 1] and not ov[cy, cx - 1]:
            ov[cy, cx - 1] = True
            oq.append((cy, cx - 1))
        if cx + 1 < PLATE_W and ocean_raw[cy, cx + 1] and not ov[cy, cx + 1]:
            ov[cy, cx + 1] = True
            oq.append((cy, cx + 1))

    ocean_u8 = (ov.astype(np.uint8)) * 255
    ocean_soft = np.asarray(Image.fromarray(ocean_u8, mode="L").filter(ImageFilter.GaussianBlur(radius=3.0)), dtype=np.float32) / 255.0
    horizon_fade = np.clip((py_norm - 0.248) / 0.036, 0.0, 1.0)
    ocean_soft *= horizon_fade

    dilated = np.asarray(Image.fromarray(ocean_u8, mode="L").filter(ImageFilter.MaxFilter(23)), dtype=np.float32) / 255.0
    eroded = np.asarray(Image.fromarray(ocean_u8, mode="L").filter(ImageFilter.MinFilter(23)), dtype=np.float32) / 255.0
    shore_edge = np.clip(dilated - eroded, 0.0, 1.0) * (px_norm > 0.08) * horizon_fade
    shore_soft = (
        np.asarray(
            Image.fromarray(np.clip(shore_edge * 255.0, 0, 255).astype(np.uint8), mode="L").filter(ImageFilter.GaussianBlur(radius=5.0)),
            dtype=np.float32,
        )
        / 255.0
    )
    shore_soft *= np.clip(ocean_soft * 1.35, 0.0, 1.0)

    deep_weight = np.clip((pb - pg) / 52.0, 0.0, 1.0) * ocean_soft * (1.0 - shore_soft * 0.75)

    mask_rgb = np.dstack(
        [
            np.clip(ocean_soft * 255.0, 0, 255).astype(np.uint8),
            np.clip(shore_soft * 255.0, 0, 255).astype(np.uint8),
            np.clip(deep_weight * 255.0, 0, 255).astype(np.uint8),
        ]
    )
    return plate_img, Image.fromarray(mask_rgb, mode="RGB")


def grade_hearth_and_build_lit_glow(hearth_rgba: Image.Image) -> tuple[Image.Image, Image.Image]:
    """Match station hearth to cool twilight blue-slate platform value & bake warm inner fire-bounce mask."""
    arr = np.asarray(hearth_rgba, dtype=np.float32)
    h, w, _ = arr.shape
    a = arr[:, :, 3] / 255.0

    # Cool twilight slate grade (removes flat bright grey-lavender clipart look so it integrates into dark stone!)
    rgb = arr[:, :, :3].copy()
    rgb[:, :, 0] *= 0.66
    rgb[:, :, 1] *= 0.80
    rgb[:, :, 2] *= 1.02
    # Slightly darken lower exterior skirt & legs for heavier grounded weight
    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
    lower_ao = 1.0 - 0.24 * np.clip((yy - 0.58) / 0.42, 0.0, 1.0)
    rgb *= lower_ao[:, :, None]
    graded = np.dstack([np.clip(rgb, 0, 255).astype(np.uint8), arr[:, :, 3].astype(np.uint8)])

    # Build warm fire-lit inner bowl & inner rim highlight texture (placed inside %RestSiteLighting!)
    xx = np.linspace(-1.0, 1.0, w, dtype=np.float32)[None, :]
    yn = np.linspace(-1.0, 1.0, h, dtype=np.float32)[:, None]
    # Elliptical bowl centered slightly above center (where fire sits inside stone ring!)
    rad = np.sqrt((xx / 0.78) ** 2 + ((yn + 0.10) / 0.62) ** 2)
    inner_glow = np.clip(1.0 - rad, 0.0, 1.0) ** 1.45
    rim_ring = np.exp(-((rad - 0.72) ** 2) / 0.065) * 0.65
    # Emphasize lighter bevel faces of the inner stones and wood edges
    luma = (0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]) / 255.0
    lit_weight = np.clip((inner_glow * 0.92 + rim_ring * 0.70) * (0.45 + 0.85 * luma) * a, 0.0, 1.0)
    glow_r = np.clip(lit_weight * 255.0 * 1.15, 0, 255)
    glow_g = np.clip(lit_weight * 255.0 * 0.56, 0, 255)
    glow_b = np.clip(lit_weight * 255.0 * 0.14, 0, 255)
    glow_a = np.clip(lit_weight * 225.0, 0, 255)
    lit_glow = np.dstack([glow_r, glow_g, glow_b, glow_a]).astype(np.uint8)
    return Image.fromarray(graded, "RGBA"), Image.fromarray(lit_glow, "RGBA")


def build_bench_lit_glow(bench_rgba: Image.Image) -> Image.Image:
    """Subtle warm amber campfire catchlight along the hearth-facing left slats & front iron scroll of bench."""
    arr = np.asarray(bench_rgba, dtype=np.float32)
    h, w, _ = arr.shape
    a = arr[:, :, 3] / 255.0
    xx = np.linspace(0.0, 1.0, w, dtype=np.float32)[None, :]
    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
    # Left-lower side faces the hearth brazier
    facing = np.clip(1.0 - xx / 0.78, 0.0, 1.0) ** 1.35 * np.clip((yy - 0.18) / 0.75, 0.0, 1.0)
    luma = (0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]) / 255.0
    wgt = np.clip(facing * (0.40 + 0.90 * luma) * a, 0.0, 1.0)
    out = np.dstack([
        np.clip(wgt * 255.0, 0, 255),
        np.clip(wgt * 145.0, 0, 255),
        np.clip(wgt * 48.0, 0, 255),
        np.clip(wgt * 155.0, 0, 255),
    ]).astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def neutralize_regent_throne_lantern_rim(regent_rgba: Image.Image) -> Image.Image:
    """Gently cool the leftover orange tavern-lantern highlight baked on the upper-right edge of Regent's throne."""
    arr = np.asarray(regent_rgba, dtype=np.float32).copy()
    h, w, _ = arr.shape
    yy, xx = np.mgrid[0:h, 0:w]
    r, g, b, a = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2], arr[:, :, 3]
    # Target strictly the right-edge stone rim of the throne backrest (avoiding Regent's orange mask/pauldron/minion!)
    right_stone_zone = (a > 20) & (xx > int(w * 0.64)) & (yy < int(h * 0.66)) & (r - b > 14.0)
    if np.any(right_stone_zone):
        luma = 0.299 * r + 0.587 * g + 0.114 * b
        # Shift warm yellow-orange rim gently toward cool twilight plum-slate stone
        arr[right_stone_zone, 0] = r[right_stone_zone] * 0.48 + luma[right_stone_zone] * 0.44
        arr[right_stone_zone, 1] = g[right_stone_zone] * 0.56 + luma[right_stone_zone] * 0.40
        arr[right_stone_zone, 2] = np.clip(b[right_stone_zone] * 0.65 + luma[right_stone_zone] * 0.58, 0, 255)
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")


def split_necrobinder_and_osty_clean(combined_rgba: Image.Image) -> tuple[Image.Image, Image.Image]:
    """Split Necrobinder & Osty into two crisp sprites and strip dead static painted blue ghost flames.

    Preserves Necrobinder's full smooth round cranium dome and Osty's crisp severed bone wrist so
    live animated vanilla-style blue soul-fire shaders (`journey_rest_site_soulfire.gdshader`) and
    independent sand contact shadows can drive both!
    """
    na = np.asarray(combined_rgba).copy()
    h, w, _ = na.shape
    r, g, b_c, a = na[:, :, 0].astype(np.float32), na[:, :, 1].astype(np.float32), na[:, :, 2].astype(np.float32), na[:, :, 3].astype(np.float32)
    luma = 0.299 * r + 0.587 * g + 0.114 * b_c

    solid = (a > 16).astype(np.uint8)
    num, labels, stats, centroids = cv2.connectedComponentsWithStats(solid, connectivity=8)
    necro_id = max(range(1, num), key=lambda i: stats[i, cv2.CC_STAT_AREA] if centroids[i][0] < w * 0.56 else 0)
    osty_id = max(range(1, num), key=lambda i: stats[i, cv2.CC_STAT_AREA] if centroids[i][0] >= w * 0.56 else 0)

    yy, xx = np.mgrid[0:h, 0:w]
    # Protect Necrobinder's full round cranium dome (centered at (146, 108) in 361x348 cutout)
    skull_protect = (((xx - 146.0) / 26.5) ** 2 + ((yy - 108.0) / 27.5) ** 2) <= 1.0
    is_cool_flame = ((b_c - r > 14.0) & (b_c > 32.0)) | ((b_c > r + 4.0) & (luma < 62.0))

    necro_flame = (labels == necro_id) & (yy < 130) & (xx > 110) & (~skull_protect) & is_cool_flame
    nb_mask = (labels == necro_id) & (~necro_flame)
    nb_n, nb_l, nb_s, _ = cv2.connectedComponentsWithStats(nb_mask.astype(np.uint8), connectivity=8)
    best_nb = 1 + int(np.argmax(nb_s[1:, cv2.CC_STAT_AREA]))
    necro_clean = nb_l == best_nb
    necro_out = na.copy()
    necro_out[~necro_clean] = 0
    skull_top_rim = necro_clean & skull_protect & (yy < 105) & (xx > 142) & (b_c > r + 8)
    if np.any(skull_top_rim):
        necro_out[skull_top_rim, 0] = np.clip(r[skull_top_rim] * 0.85 + g[skull_top_rim] * 0.25, 0, 255).astype(np.uint8)
        necro_out[skull_top_rim, 2] = np.clip(b_c[skull_top_rim] * 0.88 + g[skull_top_rim] * 0.12, 0, 255).astype(np.uint8)

    osty_flame = (labels == osty_id) & (
        (
            (yy < 182)
            & (xx > 235)
            & (
                ((b_c - r > 12.0) & (b_c > 30.0))
                | ((yy < 138) & (b_c >= r - 2.0) & (luma < 85.0))
                | ((yy < 168) & (xx > 295) & (b_c > r + 4.0) & (luma < 72.0))
            )
        )
        | ((xx > 330) & (luma < 90.0))
    )
    ob_mask = (labels == osty_id) & (~osty_flame)
    ob_n, ob_l, ob_s, _ = cv2.connectedComponentsWithStats(ob_mask.astype(np.uint8), connectivity=8)
    best_ob = 1 + int(np.argmax(ob_s[1:, cv2.CC_STAT_AREA]))
    osty_clean = ob_l == best_ob
    osty_out = na.copy()
    osty_out[~osty_clean] = 0

    def tight_crop(arr_in: np.ndarray, pad: int = 8) -> Image.Image:
        ys, xs = np.where(arr_in[:, :, 3] > 12)
        return Image.fromarray(
            arr_in[
                max(0, int(ys.min()) - pad) : min(arr_in.shape[0], int(ys.max()) + pad + 1),
                max(0, int(xs.min()) - pad) : min(arr_in.shape[1], int(xs.max()) + pad + 1),
            ],
            "RGBA",
        )

    return tight_crop(necro_out), tight_crop(osty_out)


def make_alpha_audit_sheet(sprites: dict[str, Image.Image], out_path: Path) -> None:
    """Visual QA sheet showing every extracted sprite on BOTH dark navy & light cream backgrounds."""
    cols = len(sprites)
    cell_w, cell_h = 250, 290
    sheet = Image.new("RGB", (cols * cell_w, 2 * cell_h), (24, 30, 40))
    draw = ImageDraw.Draw(sheet)

    for idx, (name, sp) in enumerate(sprites.items()):
        for row, bg_col in enumerate([(22, 28, 38), (228, 224, 212)]):
            gx, gy = idx * cell_w, row * cell_h
            draw.rectangle((gx, gy, gx + cell_w - 1, gy + cell_h - 1), fill=bg_col, outline=(90, 100, 115))
            fit = sp.copy()
            fit.thumbnail((cell_w - 24, cell_h - 52), Image.Resampling.LANCZOS)
            px = gx + (cell_w - fit.width) // 2
            py = gy + 36 + (cell_h - 48 - fit.height) // 2
            sheet.paste(fit, (px, py), fit)
            txt_col = (240, 240, 225) if row == 0 else (30, 34, 42)
            draw.text((gx + 8, gy + 8), f"{name} ({sp.width}x{sp.height})", fill=txt_col)

    sheet.save(out_path)


def make_1080p_mockup(plate: Image.Image, sprites: dict[str, Image.Image], out_path: Path) -> None:
    """Exact 1920x1080 viewport projection matching Godot BgContainer + RestSiteBG offsets."""
    scaled = plate.resize((2765, 1296), Image.Resampling.LANCZOS)
    crop = scaled.crop((418, 65, 418 + 1920, 65 + 1080)).convert("RGBA")

    def place_centered_bottom(
        name: str,
        cx: int,
        by: int,
        target_h: int,
        shadow_rx: int = 0,
        shadow_ry: int = 0,
        shadow_a: int = 120,
        shadow_dx: int = 0,
        shadow_dy: int = -4,
    ) -> None:
        sp = sprites[name]
        scale = target_h / float(sp.height)
        rw = max(1, int(round(sp.width * scale)))
        rh = max(1, int(round(sp.height * scale)))
        rs = sp.resize((rw, rh), Image.Resampling.LANCZOS)
        if shadow_rx > 0 and shadow_ry > 0:
            sh = Image.new("RGBA", crop.size, (0, 0, 0, 0))
            sd = ImageDraw.Draw(sh)
            sx, sy = cx + shadow_dx, by + shadow_dy
            sd.ellipse((sx - shadow_rx, sy - shadow_ry, sx + shadow_rx, sy + shadow_ry), fill=(6, 11, 20, shadow_a))
            sh = sh.filter(ImageFilter.GaussianBlur(radius=12))
            crop.alpha_composite(sh)
        crop.alpha_composite(rs, (cx - rw // 2, by - rh))

    # Grounded open-air coastal station layout (all 5 heroes + bench + hearth)
    place_centered_bottom("char_defect", cx=1290, by=652, target_h=204, shadow_rx=96, shadow_ry=24, shadow_a=135, shadow_dx=-10, shadow_dy=-10)
    place_centered_bottom("char_silent", cx=1596, by=722, target_h=248, shadow_rx=52, shadow_ry=16, shadow_a=145, shadow_dx=6, shadow_dy=-4)
    place_centered_bottom("char_regent", cx=1454, by=788, target_h=348, shadow_rx=94, shadow_ry=28, shadow_a=155, shadow_dx=0, shadow_dy=-8)
    place_centered_bottom("char_necrobinder", cx=408, by=906, target_h=216, shadow_rx=76, shadow_ry=20, shadow_a=115, shadow_dx=0, shadow_dy=-8)
    place_centered_bottom("char_osty", cx=518, by=832, target_h=92, shadow_rx=54, shadow_ry=15, shadow_a=95, shadow_dx=0, shadow_dy=10)
    place_centered_bottom("station_hearth", cx=1398, by=966, target_h=148, shadow_rx=96, shadow_ry=28, shadow_a=170, shadow_dx=0, shadow_dy=-8)
    place_centered_bottom("station_bench", cx=1708, by=986, target_h=338, shadow_rx=148, shadow_ry=36, shadow_a=150, shadow_dx=0, shadow_dy=-12)
    place_centered_bottom("char_ironclad", cx=1662, by=936, target_h=274, shadow_rx=74, shadow_ry=20, shadow_a=140, shadow_dx=-24, shadow_dy=-6)

    # Overlay vanilla RestSiteRoom UI rectangles for clearance check
    draw = ImageDraw.Draw(crop, "RGBA")
    draw.rectangle((460, 154, 1460, 234), outline=(255, 224, 120, 210), width=2)
    draw.rectangle((561, 255, 1360, 418), outline=(120, 255, 160, 210), width=2)
    draw.rectangle((660, 513, 1260, 565), outline=(120, 210, 255, 180), width=2)
    draw.rectangle((1600, 820, 1900, 960), outline=(255, 130, 130, 210), width=2)

    crop.convert("RGB").save(out_path)


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    REVIEW_DIR.mkdir(parents=True, exist_ok=True)

    # 1. Build new open-air seaside railway shelter 32:15 plate & horizon-locked ocean mask
    plate, ocean_mask = build_background_plate_and_ocean_mask(
        SRC_DIR / "bg_station_open_raw.png",
        SRC_DIR / "bg_station_open_outpaint_raw.png",
    )
    plate.save(OUT_DIR / "journey_rest_site_bg.png")
    ocean_mask.save(OUT_DIR / "journey_rest_site_ocean_mask.png")

    # Legacy plate references used ONLY to ECC-extract previously in-scene painted sprites (`bench`, `necro`, `regent`, `ironclad`, `defect`)
    legacy_raw_bgr = cv2.imread(str(SRC_DIR / "bg_station_raw.jpg"))
    legacy_ungraded_1080 = cv2.resize(legacy_raw_bgr, (1920, 1080), interpolation=cv2.INTER_LANCZOS4)
    legacy_ungraded_gray = cv2.cvtColor(legacy_ungraded_1080, cv2.COLOR_BGR2GRAY).astype(np.float32)

    # Graded legacy plate matching the exact reference canvas used when bench/necro/regent/ironclad were originally painted
    legacy_rgb = np.asarray(Image.open(SRC_DIR / "bg_station_raw.jpg").convert("RGB"), dtype=np.float32) / 255.0
    lh, lw, _ = legacy_rgb.shape
    legacy_rgb = np.power(np.clip(legacy_rgb, 0.0, 1.0), 1.08) * np.array([0.92, 0.94, 0.98], dtype=np.float32)
    lyy = np.linspace(0.0, 1.0, lh, dtype=np.float32)[:, None]
    ltop = np.clip(1.0 - lyy / 0.40, 0.0, 1.0) ** 1.6
    legacy_rgb = legacy_rgb * (1.0 - 0.20 * ltop[:, :, None]) + np.array([0.04, 0.08, 0.14], dtype=np.float32) * (0.20 * ltop[:, :, None])
    lbot = np.clip((lyy - 0.84) / 0.16, 0.0, 1.0) ** 1.5
    legacy_rgb = legacy_rgb * (1.0 - 0.22 * lbot[:, :, None])
    legacy_scaled = Image.fromarray(np.clip(legacy_rgb * 255.0, 0, 255).astype(np.uint8)).resize((1570, 876), Image.Resampling.LANCZOS)
    legacy_plate = Image.new("RGB", (PLATE_W, PLATE_H), (18, 30, 44))
    legacy_plate.paste(legacy_scaled, (232, 32))
    legacy_1080_rgb = legacy_plate.crop((310, 48, 1732, 848)).resize((1920, 1080), Image.Resampling.LANCZOS)
    legacy_1080_bgr = cv2.cvtColor(np.asarray(legacy_1080_rgb, dtype=np.uint8), cv2.COLOR_RGB2BGR)
    legacy_1080_gray = cv2.cvtColor(legacy_1080_bgr, cv2.COLOR_BGR2GRAY).astype(np.float32)

    sprites: dict[str, Image.Image] = {}
    manifest: dict[str, object] = {
        "plate": {
            "size": [plate.width, plate.height],
            "source": "bg_station_open_raw.png + bg_station_open_outpaint_raw.png",
        },
        "ocean_mask": {"size": [ocean_mask.width, ocean_mask.height]},
        "sprites": {},
    }

    # 2. Chroma-keyed props & Silent
    hearth_raw = extract_chroma_rgba(SRC_DIR / "prop_station_hearth_raw.jpg", "green", 24.0, 80.0, None, 512)
    hearth_graded, hearth_lit = grade_hearth_and_build_lit_glow(hearth_raw)
    hearth_graded.save(OUT_DIR / "station_hearth.png")
    hearth_lit.save(OUT_DIR / "station_hearth_lit_glow.png")
    sprites["station_hearth"] = hearth_graded
    manifest["sprites"]["station_hearth"] = {"source": "prop_station_hearth_raw.jpg", "mode": "chroma_green_twilight_graded", "size": list(hearth_graded.size)}
    manifest["sprites"]["station_hearth_lit_glow"] = {"source": "derived_from_station_hearth", "mode": "inner_firelight_mask", "size": list(hearth_lit.size)}

    sp_silent = extract_chroma_rgba(SRC_DIR / "char_silent_raw.jpg", "magenta", 26.0, 78.0, None, 640)
    sp_silent.save(OUT_DIR / "char_silent.png")
    sprites["char_silent"] = sp_silent
    manifest["sprites"]["char_silent"] = {"source": "char_silent_raw.jpg", "mode": "chroma_magenta", "size": list(sp_silent.size)}

    # 3. Bench, Necrobinder+Osty (split & static flames stripped!), Regent (lantern rim neutralized!)
    bench_ground_polys = [
        [(1373, 685), (1440, 685), (1600, 915), (1590, 988), (1373, 988)],
        [(1658, 932), (1742, 922), (1746, 988), (1654, 988)],
    ]
    sp_bench, bench_meta = extract_inscene_rgba(
        SRC_DIR / "inscene_bench_raw.png", legacy_1080_bgr, legacy_1080_gray,
        roi=(1340, 420, 1900, 1020), fg_th=20.0, bg_th=9.5, fill_interior=False, min_area=180,
        keep_largest_only=True, strip_cast_shadow=True, shadow_chroma_max=0.018, shadow_luma_min=0.60,
        shadow_diff_max=18.0, ground_shadow_polys_vp=bench_ground_polys, trim_px=0.35, morph_open_size=0,
    )
    sp_bench.save(OUT_DIR / "station_bench.png")
    bench_lit = build_bench_lit_glow(sp_bench)
    bench_lit.save(OUT_DIR / "station_bench_lit_glow.png")
    sprites["station_bench"] = sp_bench
    manifest["sprites"]["station_bench"] = {"source": "inscene_bench_raw.png", "mode": "inscene_ecc_grabcut", "size": list(sp_bench.size), "native_vp": bench_meta}

    necro_ground_zones = [
        (330, 862, 635, 935),
        (485, 822, 635, 935),
        (510, 758, 635, 845),
    ]
    sp_necro_combined, necro_meta = extract_inscene_rgba(
        SRC_DIR / "inscene_necrobinder_raw.png", legacy_1080_bgr, legacy_1080_gray,
        roi=(230, 520, 660, 960), fg_th=19.0, bg_th=9.5, fill_interior=True, min_area=120,
        keep_largest_only=False, strip_cast_shadow=True, shadow_chroma_max=0.020, shadow_luma_min=0.55,
        shadow_diff_max=22.0, ground_shadow_zones_vp=necro_ground_zones, trim_px=0.55, morph_open_size=5,
    )
    sp_necro, sp_osty = split_necrobinder_and_osty_clean(sp_necro_combined)
    sp_necro.save(OUT_DIR / "char_necrobinder.png")
    sp_osty.save(OUT_DIR / "char_osty.png")
    sprites["char_necrobinder"] = sp_necro
    sprites["char_osty"] = sp_osty
    manifest["sprites"]["char_necrobinder"] = {"source": "inscene_necrobinder_raw.png", "mode": "inscene_split_live_soulfire", "size": list(sp_necro.size), "native_vp": necro_meta}
    manifest["sprites"]["char_osty"] = {"source": "inscene_necrobinder_raw.png", "mode": "inscene_split_live_soulfire", "size": list(sp_osty.size)}

    regent_ground_zones = [(1505, 588, 1620, 785)]
    sp_regent, regent_meta = extract_inscene_rgba(
        SRC_DIR / "inscene_regent_raw.png", legacy_1080_bgr, legacy_1080_gray,
        roi=(1260, 290, 1620, 820), fg_th=18.0, bg_th=9.5, fill_interior=True, min_area=180,
        keep_largest_only=False, strip_cast_shadow=False, shadow_chroma_max=0.016, shadow_luma_min=0.68,
        shadow_diff_max=16.0, ground_shadow_zones_vp=regent_ground_zones, trim_px=0.50, morph_open_size=3,
    )
    # Gentle 6% right-base level so stone throne sits solidly flat on horizontal slate tiles, plus cool leftover lantern rim
    rw, rh = sp_regent.size
    pad_y = 24
    padded = Image.new("RGBA", (rw, rh + pad_y * 2), (0, 0, 0, 0))
    padded.paste(sp_regent, (0, pad_y))
    pw, ph = padded.size
    src_pts = np.float32([[0, pad_y], [pw, pad_y], [0, pad_y + rh], [pw, pad_y + rh]])
    dst_pts = np.float32([[3, pad_y - 4], [pw - 3, pad_y + 8], [0, pad_y + rh - 8], [pw, pad_y + rh + 14]])
    warped = cv2.warpPerspective(
        np.asarray(padded), cv2.getPerspectiveTransform(src_pts, dst_pts), (pw, ph),
        flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0),
    )
    wys, wxs = np.where(warped[:, :, 3] > 20)
    sp_regent = Image.fromarray(
        warped[max(0, int(wys.min()) - 8) : min(ph, int(wys.max()) + 9), max(0, int(wxs.min()) - 8) : min(pw, int(wxs.max()) + 9)],
        "RGBA",
    )
    sp_regent = neutralize_regent_throne_lantern_rim(sp_regent)
    sp_regent.save(OUT_DIR / "char_regent.png")
    sprites["char_regent"] = sp_regent
    manifest["sprites"]["char_regent"] = {"source": "inscene_regent_raw.png", "mode": "inscene_ecc_grabcut_rim_neutralized", "size": list(sp_regent.size), "native_vp": regent_meta}

    # 4. Brand-new upright platform-perspective Defect (aligned directly against ungraded bg_station_raw.jpg!)
    defect_polys = [
        [(1265, 635), (1465, 625), (1485, 680), (1320, 745), (1250, 730)],
        [(1125, 720), (1320, 720), (1320, 835), (1125, 835)],
    ]
    sp_defect, defect_meta = extract_inscene_rgba(
        SRC_DIR / "inscene_defect_platform_persp_raw.png", legacy_ungraded_1080, legacy_ungraded_gray,
        roi=(1115, 365, 1685, 840), fg_th=18.0, bg_th=10.0, fill_interior=True, min_area=260,
        keep_largest_only=True, strip_cast_shadow=True, shadow_chroma_max=0.035, shadow_luma_min=0.28,
        shadow_diff_max=40.0, ground_shadow_polys_vp=defect_polys,
        exclude_rects_vp=[(1435, 365, 1685, 495), (1545, 495, 1685, 595)],
        strip_cool_floor_shadow=False, trim_px=0.55, morph_open_size=3,
    )
    sp_defect.save(OUT_DIR / "char_defect.png")
    sprites["char_defect"] = sp_defect
    manifest["sprites"]["char_defect"] = {"source": "inscene_defect_platform_persp_raw.png", "mode": "inscene_platform_persp_ecc_grabcut", "size": list(sp_defect.size), "native_vp": defect_meta}

    # 5. Stage-anchored in-scene cutout for relaxed bench-sitting Ironclad
    anchor_rgba = legacy_1080_rgb.convert("RGBA")

    def paste_anchor(canvas_rgba: Image.Image, sp_img: Image.Image, cx: int, by: int, target_h: int, rx: int = 0, ry: int = 0, sa: int = 0) -> None:
        sc = target_h / float(sp_img.height)
        rw, rh = max(1, int(round(sp_img.width * sc))), max(1, int(round(sp_img.height * sc)))
        rs = sp_img.resize((rw, rh), Image.Resampling.LANCZOS)
        if rx > 0 and ry > 0:
            sh = Image.new("RGBA", canvas_rgba.size, (0, 0, 0, 0))
            ImageDraw.Draw(sh).ellipse((cx - rx, by - ry, cx + rx, by + ry), fill=(10, 16, 26, sa))
            sh = sh.filter(ImageFilter.GaussianBlur(radius=14))
            canvas_rgba.alpha_composite(sh)
        canvas_rgba.alpha_composite(rs, (cx - rw // 2, by - rh))

    paste_anchor(anchor_rgba, sp_necro_combined, 414, 952, 284)
    paste_anchor(anchor_rgba, sp_silent, 1554, 582, 224, 46, 14, 92)
    paste_anchor(anchor_rgba, hearth_raw, 1326, 948, 148, 86, 24, 105)
    paste_anchor(anchor_rgba, sp_bench, 1664, 962, 360)
    anchor_bgr = cv2.cvtColor(np.asarray(anchor_rgba.convert("RGB"), dtype=np.uint8), cv2.COLOR_RGB2BGR)
    anchor_gray = cv2.cvtColor(anchor_bgr, cv2.COLOR_BGR2GRAY).astype(np.float32)

    sp_ic, ic_meta = extract_inscene_rgba(
        SRC_DIR / "inscene_ironclad_raw.png", anchor_bgr, anchor_gray,
        roi=(1360, 458, 1785, 938), fg_th=20.0, bg_th=11.0, fill_interior=True, min_area=180,
        keep_largest_only=True, strip_cast_shadow=True, shadow_chroma_max=0.032, shadow_luma_min=0.35,
        shadow_diff_max=34.0, ground_shadow_zones_vp=[(1565, 760, 1730, 825)], trim_px=0.55,
        morph_open_size=3, exclude_rects_vp=[(1360, 458, 1558, 578)], strip_cool_floor_shadow=True,
    )
    sp_ic.save(OUT_DIR / "char_ironclad.png")
    sprites["char_ironclad"] = sp_ic
    manifest["sprites"]["char_ironclad"] = {"source": "inscene_ironclad_raw.png", "mode": "inscene_stage_anchored_ecc_grabcut", "size": list(sp_ic.size), "native_vp": ic_meta}

    fool_raw_path = SRC_DIR / "char_fool_raw.png"
    if fool_raw_path.exists():
        import build_journey_corridor_rest_site_assets as corr_baker
        fool_raw = Image.open(fool_raw_path).convert("RGB")
        fool_rgba = corr_baker._extract_chroma(fool_raw, "magenta", inner_holes=True, key_thresh=0.18, soft_band=0.18)
        fool_rgba = corr_baker.grade_twilight(fool_rgba, (0.83, 0.86, 0.92), highlight_compress=0.14, sat_scale=0.90)
        sp_fool = corr_baker.trim_and_resize(fool_rgba, max_dim=620, pad_px=10)
        sp_fool.save(OUT_DIR / "char_fool.png", optimize=True)
        sprites["char_fool"] = sp_fool
        manifest["sprites"]["char_fool"] = {"source": "char_fool_raw.png", "mode": "magenta_chroma_twilight", "size": list(sp_fool.size)}

    (SRC_DIR / "manifest.json").write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8")
    make_alpha_audit_sheet(sprites, REVIEW_DIR / "alpha_audit_sheet.png")
    make_1080p_mockup(plate, sprites, REVIEW_DIR / "mockup_1080p_ui.png")
    ocean_mask.save(REVIEW_DIR / "ocean_mask_preview.png")
    print("Baker completed cleanly ->", REVIEW_DIR)
    for k, v in sprites.items():
        print(f"  {k}: {v.size}")


if __name__ == "__main__":
    main()
