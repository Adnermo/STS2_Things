#!/usr/bin/env python3
"""
Perspective-unified layered runtime texture builder for Act 3 Journey Railway Line's
exclusive treasure chest: 《海风黄铜行李箱》 (Coastal Steamer Trunk).

Mathematical Perspective Unification (v2):
  1. Level-horizon 2-face continuous rectification of raw_trunk_closed.jpg:
     - Brings both vanishing points VP_L and VP_R onto a dead-level horizon (0.00 deg roll),
     - Softens the right side face pitch from -24.6/-32.7 deg to canonical STS2 -15.4/-26.2 deg,
     - Shares exact vertical seam P_FR -> B_FR (0.00 px continuity) while preserving 100% of
       the original hand-painted gouache brushwork, rivets, stickers, and wood grain.
  2. Exact 3x4 Pinhole Camera Matrix P solved from all 8 rectified 2-point box corners:
     - P_RL = intersect(P_FL->VP_R, P_RR->VP_L) with 0.00 px vanishing-point error.
     - Hollow interior cavity projects true 3D inset rim thickness + distinct inner back wall
       & inner left side wall meeting along a real vertical corner crease.
     - Open barrel-vault lid rotates rigidly around hinge axis (Z = D, Y = 0) to theta = 76 deg
       (matching vanilla Act 3's iconic open silhouette), projecting:
         * Curved exterior chestnut-wood & petrol-blue barrel crown roof above O_FL -> O_FR
         * Real hand-painted right barrel endcap warped from the rectified closed right endcap
         * Concave cylindrical quilted burgundy velvet lining + gold ribbons + moon postcard +
           coastal route map with cylindrical overhang shading & golden upward treasure bounce
         * Perspective-projected antique-brass rim, corner guards, flipped hasp & strap tips.
  3. Exact Ground-Plane Homography for platform_pool.png:
     - Projects raw_platform_pool.jpg stone slabs, wooden railway sleepers, gravel ballast &
       steel rail directly onto the trunk's exact 3D floor plane Y = -1.0 so track & slabs
       converge identically to (VP_L, VP_R) with zero twist or steep coaster tilt, then feathers
       organically into pure #000000 void.

Outputs (15 runtime RGBA PNGs under images/rooms/journey_rail_treasure/):
  platform_pool.png, trunk_closed.png, trunk_stroke.png, trunk_base.png, trunk_base_open.png,
  trunk_interior_cavity.png, trunk_lid_closed.png, trunk_lid_open.png, trunk_strap_left.png,
  trunk_strap_right.png, chest_shine.png, ticket_tag_hanging.png, ticket_burst_{ochre,coral,teal}.png
"""

from __future__ import annotations

import json
import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter
from scipy import ndimage
from scipy.linalg import rq

ROOT = Path(r"d:\Things\Things-Workspace\STS2_Things")
SRC_DIR = ROOT / "source_assets" / "treasure" / "rail_chest"
OUT_DIR = ROOT / "images" / "rooms" / "journey_rail_treasure"
SCRATCH_DIR = Path(
    r"C:\Users\adner\.gemini\antigravity\brain\61228bbe-2d9b-42ad-922a-ec443fb2b252\scratch\rail_chest"
)

# Unified high-res working canvas before final crisp downscale.
RAW_W, RAW_H = 1376, 768
PAD_X = 64
PAD_TOP = 260
PAD_BOT = 44
WORK_W = RAW_W + PAD_X * 2 + 120   # 1624
WORK_H = RAW_H + PAD_TOP + PAD_BOT  # 1072
OFFSET = np.array([float(PAD_X), float(PAD_TOP)], dtype=np.float64)

FINAL_SCALE = 0.75
OUT_W = int(round(WORK_W * FINAL_SCALE))  # 1218
OUT_H = int(round(WORK_H * FINAL_SCALE))  # 804

# Measured original corners in WORK coords (raw_trunk_closed.jpg placed at OFFSET)
P_FL0 = np.array([117.0, 326.0]) + OFFSET
P_FR0 = np.array([1000.0, 411.0]) + OFFSET
P_RR0 = np.array([1266.0, 289.0]) + OFFSET
B_FL0 = np.array([138.0, 583.0]) + OFFSET
B_FR0 = np.array([998.0, 722.0]) + OFFSET
B_RR0 = np.array([1250.0, 560.0]) + OFFSET
HANDLE0 = np.array([1146.0, 514.0]) + OFFSET
KEYHOLE0 = np.array([540.0, 418.0]) + OFFSET

# Target EXACT level-horizon 2-point (+ symmetric subtle 3-point) trunk corners in WORK coords:
# Horizon sits dead level at y_H = 275.0 (0.00 deg tilt), matching vanilla Act 3 grounded camera!
Y_HORIZON = 275.0
VP_L = np.array([-2780.0, Y_HORIZON], dtype=np.float64)
VP_R = np.array([2500.0, Y_HORIZON], dtype=np.float64)

P_FR = np.array([1064.0, 671.0], dtype=np.float64)
B_FR = np.array([1062.0, 982.0], dtype=np.float64)


def intersect(p1: np.ndarray, p2: np.ndarray, p3: np.ndarray, p4: np.ndarray) -> np.ndarray:
    x1, y1 = p1
    x2, y2 = p2
    x3, y3 = p3
    x4, y4 = p4
    den = (x1 - x2) * (y3 - y4) - (y1 - y2) * (x3 - x4)
    px = ((x1 * y2 - y1 * x2) * (x3 - x4) - (x1 - x2) * (x3 * y4 - y3 * x4)) / den
    py = ((x1 * y2 - y1 * x2) * (y3 - y4) - (y1 - y2) * (x3 * y4 - y3 * x4)) / den
    return np.array([px, py], dtype=np.float64)


P_FL = VP_L + ((181.0 - VP_L[0]) / (P_FR[0] - VP_L[0])) * (P_FR - VP_L)
B_FL = VP_L + ((198.0 - VP_L[0]) / (B_FR[0] - VP_L[0])) * (B_FR - VP_L)
P_RR = VP_R + ((1330.0 - VP_R[0]) / (P_FR[0] - VP_R[0])) * (P_FR - VP_R)
B_RR = VP_R + ((1314.0 - VP_R[0]) / (B_FR[0] - VP_R[0])) * (B_FR - VP_R)
P_RL = intersect(P_FL, VP_R, P_RR, VP_L)
B_RL = intersect(B_FL, VP_R, B_RR, VP_L)

# Open lid angle: 76 deg (matches vanilla Act 3's iconic dramatic angle with curved roof crown visible!)
OPEN_LID_DEG = 76.0


def find_homography(src_pts: np.ndarray, dst_pts: np.ndarray) -> np.ndarray:
    A = []
    for (x, y), (u, v) in zip(src_pts, dst_pts):
        A.append([-x, -y, -1, 0, 0, 0, u * x, u * y, u])
        A.append([0, 0, 0, -x, -y, -1, v * x, v * y, v])
    _, _, vt = np.linalg.svd(np.array(A, dtype=np.float64))
    H = vt[-1].reshape(3, 3)
    return H / H[2, 2]


def apply_H_pt(H: np.ndarray, pt: np.ndarray) -> np.ndarray:
    v = H @ np.array([pt[0], pt[1], 1.0], dtype=np.float64)
    return v[:2] / v[2]


def apply_H_grid(H: np.ndarray, gx: np.ndarray, gy: np.ndarray):
    w = H[2, 0] * gx + H[2, 1] * gy + H[2, 2]
    return (H[0, 0] * gx + H[0, 1] * gy + H[0, 2]) / w, (H[1, 0] * gx + H[1, 1] * gy + H[1, 2]) / w


def sample_bilinear(img: np.ndarray, sx: np.ndarray, sy: np.ndarray) -> np.ndarray:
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


def alpha_over(dst: np.ndarray, src: np.ndarray) -> np.ndarray:
    sa = src[:, :, 3:4] / 255.0
    da = dst[:, :, 3:4] / 255.0
    out_a = sa + da * (1.0 - sa)
    safe_a = np.maximum(out_a, 1e-5)
    out_rgb = (src[:, :, :3] * sa + dst[:, :, :3] * da * (1.0 - sa)) / safe_a
    return np.concatenate([out_rgb, out_a * 255.0], axis=2)


def solve_pinhole_camera():
    """Solve exact 3x4 pinhole camera matrix P from the 8 rectified level-horizon box corners."""
    pts2_8 = np.array([P_FL, P_FR, P_RR, P_RL, B_FL, B_FR, B_RR, B_RL], dtype=np.float64)
    # Realistic steamer trunk proportions near W ~ 2.95, D ~ 1.48, H = 1.00
    best = None
    for W in np.linspace(2.6, 3.4, 33):
        for D in np.linspace(1.25, 1.65, 21):
            pts3 = np.array([
                [0, 0, 0], [W, 0, 0], [W, 0, D], [0, 0, D],
                [0, -1, 0], [W, -1, 0], [W, -1, D], [0, -1, D],
            ], dtype=np.float64)
            A = []
            for (X, Y, Z), (u, v) in zip(pts3, pts2_8):
                A.append([X, Y, Z, 1, 0, 0, 0, 0, -u * X, -u * Y, -u * Z, -u])
                A.append([0, 0, 0, 0, X, Y, Z, 1, -v * X, -v * Y, -v * Z, -v])
            _, _, vt = np.linalg.svd(np.array(A))
            P = vt[-1].reshape(3, 4)
            pr = (P @ np.hstack([pts3, np.ones((8, 1))]).T).T
            pr = pr[:, :2] / pr[:, 2:3]
            err = np.linalg.norm(pr - pts2_8, axis=1).max()
            K, _ = rq(P[:, :3])
            T = np.diag(np.sign(np.diag(K)))
            K = K @ T
            K /= K[2, 2]
            aspect = abs(K[0, 0] / K[1, 1] - 1.0)
            skew = abs(K[0, 1] / K[0, 0])
            # Mild preference for natural steamer-trunk depth D ~= 1.48 so open lid matches vanilla height
            sc = aspect * 8.0 + skew * 5.0 + err * 0.05 + abs(D - 1.48) * 0.45
            if best is None or sc < best[0]:
                best = (sc, W, D, err, K, P)
    _, W, D, err, K, P = best
    print(f"Solved 3D pinhole camera: W={W:.3f}, D={D:.3f}, H=1.000, max_err={err:.2f}px, fx={K[0,0]:.1f}, fy={K[1,1]:.1f}")
    return P, W, D


def proj3(P: np.ndarray, X: float, Y: float, Z: float) -> np.ndarray:
    v = P @ np.array([X, Y, Z, 1.0], dtype=np.float64)
    return v[:2] / v[2]


def flood_chroma_key(
    rgb: np.ndarray,
    include_interior_green_holes: bool = False,
    green_dom_thresh: float = 52.0,
    min_g: float = 135.0,
    despill_ring: int = 4,
) -> np.ndarray:
    """Flood-fill pure #00FF00 chroma removal with strictly outer-edge green-spill removal."""
    h, w, _ = rgb.shape
    rf = rgb[:, :, 0].astype(np.float32)
    gf = rgb[:, :, 1].astype(np.float32)
    bf = rgb[:, :, 2].astype(np.float32)
    max_rb = np.maximum(rf, bf)
    g_dom = gf - max_rb

    is_green_strong = (gf > min_g) & (g_dom > green_dom_thresh)
    is_green_soft = (gf > 95.0) & (g_dom > 24.0) & (gf > rf * 1.18) & (gf > bf * 1.18)

    seed = np.zeros((h, w), dtype=bool)
    seed[0, :] = is_green_strong[0, :]
    seed[-1, :] = is_green_strong[-1, :]
    seed[:, 0] = is_green_strong[:, 0]
    seed[:, -1] = is_green_strong[:, -1]
    if include_interior_green_holes:
        seed |= (gf > 195.0) & (g_dom > 110.0) & (rf < 120.0) & (bf < 120.0)

    labeled, _ = ndimage.label(is_green_strong)
    seed_labels = np.unique(labeled[seed])
    seed_labels = seed_labels[seed_labels > 0]
    bg_core = np.isin(labeled, seed_labels)

    bg_near = ndimage.binary_dilation(bg_core, iterations=3)
    soft_fringe = bg_near & (~bg_core) & is_green_soft

    alpha = np.ones((h, w), dtype=np.float32)
    alpha[bg_core] = 0.0
    fringe_alpha = np.clip(1.0 - (g_dom - 18.0) / 58.0, 0.0, 1.0)
    alpha = np.where(soft_fringe, fringe_alpha, alpha)
    alpha[alpha < 0.08] = 0.0

    fg_bin = alpha > 0.25
    if not include_interior_green_holes:
        fg_lbl, n_fg = ndimage.label(fg_bin)
        if n_fg > 1:
            sizes = np.bincount(fg_lbl.ravel())
            sizes[0] = 0
            alpha[fg_lbl != sizes.argmax()] = 0.0

    edge_band = ndimage.binary_dilation(alpha < 0.5, iterations=despill_ring) & (alpha > 0.0)
    out_r, out_g, out_b = rf.copy(), gf.copy(), bf.copy()
    spill = np.maximum(0.0, out_g - np.maximum(out_r, out_b))
    dist_from_bg = ndimage.distance_transform_edt(alpha >= 0.45)
    rim_weight = np.clip(1.0 - dist_from_bg / float(despill_ring + 0.5), 0.0, 1.0)
    edge_mask = edge_band & (spill > 0.0)
    out_g[edge_mask] -= spill[edge_mask] * (0.65 + 0.35 * rim_weight[edge_mask])

    semi = (alpha > 0.0) & (alpha < 0.85)
    dark_t = (1.0 - alpha[semi]) * 0.55
    out_r[semi] = out_r[semi] * (1.0 - dark_t) + 26.0 * dark_t
    out_g[semi] = out_g[semi] * (1.0 - dark_t) + 22.0 * dark_t
    out_b[semi] = out_b[semi] * (1.0 - dark_t) + 24.0 * dark_t

    alpha_blur = ndimage.gaussian_filter(alpha, sigma=0.55)
    aa_ring = ndimage.binary_dilation(alpha < 0.99, iterations=1) & ndimage.binary_dilation(alpha > 0.01, iterations=1)
    alpha = np.where(aa_ring, np.minimum(alpha, alpha_blur * 1.08), alpha)
    alpha = np.clip(alpha, 0.0, 1.0)

    rgba = np.zeros((h, w, 4), dtype=np.uint8)
    rgba[:, :, 0] = np.clip(out_r, 0, 255).astype(np.uint8)
    rgba[:, :, 1] = np.clip(out_g, 0, 255).astype(np.uint8)
    rgba[:, :, 2] = np.clip(out_b, 0, 255).astype(np.uint8)
    rgba[:, :, 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    return rgba


def harmonize_trunk_grade(rgba: np.ndarray) -> np.ndarray:
    """Gentle vanilla STS2 atmospheric shading grade."""
    arr = rgba.astype(np.float32)
    rgb = arr[:, :, :3]
    a = arr[:, :, 3:4]
    h, w, _ = arr.shape

    lum = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    ink_t = np.clip((30.0 - lum) / 30.0, 0.0, 1.0)[:, :, None] * 0.42
    rgb = rgb * (1.0 - ink_t) + np.array([[[22.0, 20.0, 27.0]]], dtype=np.float32) * ink_t

    rgb = rgb * 0.94 + lum[:, :, None] * 0.06
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx - w * 0.36) / (w * 0.65)
    ny = (yy - h * 0.28) / (h * 0.68)
    light = np.clip(1.0 - 0.22 * (nx * 0.65 + ny * 0.85), 0.74, 1.04)[:, :, None]
    warm_mask = np.clip(-(nx * 0.5 + ny * 0.7), -1.0, 1.0)[:, :, None]
    tint = np.ones((h, w, 3), dtype=np.float32)
    tint[:, :, 0] += warm_mask[:, :, 0] * 0.04
    tint[:, :, 1] += warm_mask[:, :, 0] * 0.015
    tint[:, :, 2] -= warm_mask[:, :, 0] * 0.045
    rgb = rgb * (0.91 * light) * tint
    return np.concatenate([np.clip(rgb, 0, 255), a], axis=2).astype(np.uint8)


def seam_y_for_x(x: np.ndarray) -> np.ndarray:
    t_front = (x - P_FL[0]) / (P_FR[0] - P_FL[0])
    y_front = P_FL[1] + t_front * (P_FR[1] - P_FL[1])
    t_right = (x - P_FR[0]) / (P_RR[0] - P_FR[0])
    y_right = P_FR[1] + t_right * (P_RR[1] - P_FR[1])
    return np.where(x <= P_FR[0], y_front, y_right)


def warp_rgba_quad(src_rgba: np.ndarray, src_pts: np.ndarray, dst_pts: np.ndarray, out_w: int, out_h: int) -> np.ndarray:
    H_inv = find_homography(dst_pts, src_pts)
    im = Image.fromarray(src_rgba, mode="RGBA")
    warped = im.transform((out_w, out_h), Image.Transform.PERSPECTIVE, H_inv.ravel()[:8], Image.Resampling.BICUBIC)
    return np.array(warped)


def build_platform_pool(P: np.ndarray, W: float, D: float) -> tuple[Image.Image, dict]:
    """
    Warp raw_platform_pool.jpg via exact 3D floor-plane homography onto Y = -1.0
    so stone slabs, railway sleepers, gravel ballast & steel rail share the EXACT
    (VP_L, VP_R) vanishing points as the steamer trunk!
    Exported at 1320x520 (centered cleanly under trunk floor footprint).
    """
    raw = Image.open(SRC_DIR / "raw_platform_pool.jpg").convert("RGB")

    # Measured architectural corners of the stone slab block on raw_platform_pool.jpg:
    src_pool = np.array([
        [210.0, 444.0],   # front-left (curb meets left sleeper)
        [685.0, 622.0],   # front-right (curb meets right sleeper)
        [1135.0, 345.0],  # rear-right (along right sleeper)
        [660.0, 175.0],   # rear-left (along left sleeper)
    ], dtype=np.float64)

    # Map onto exact 3D floor plane Y = -1.0 around trunk footprint (X in [0..W], Z in [0..D]):
    # Front curb & steel rail sit comfortably in front of trunk at Z = -0.92!
    dst_pool_work = np.array([
        proj3(P, -0.92, -1.0, -0.92),
        proj3(P, W + 0.56, -1.0, -0.92),
        proj3(P, W + 0.56, -1.0, D + 1.50),
        proj3(P, -0.92, -1.0, D + 1.50),
    ], dtype=np.float64)

    # Render warped floor onto an extended canvas aligned with WORK coords, then crop 1320x520 centered under trunk!
    # Floor center in WORK coords (visual center of trunk footprint + foreground steel rail):
    pool_cx_work = 768.0
    pool_cy_work = 865.0
    # Pool output size = 1320 x 520 at FINAL_SCALE = 0.75 -> 1760 x 693 in WORK coords
    pw_work, ph_work = int(round(1320 / FINAL_SCALE)), int(round(520 / FINAL_SCALE))
    ox = pool_cx_work - pw_work * 0.5
    oy = pool_cy_work - ph_work * 0.5
    dst_in_pool = dst_pool_work - np.array([ox, oy])

    H_pool_inv = find_homography(dst_in_pool, src_pool)
    warped = raw.transform(
        (pw_work, ph_work), Image.Transform.PERSPECTIVE, H_pool_inv.ravel()[:8], Image.Resampling.BICUBIC
    )
    crop = np.array(warped, dtype=np.float32)

    # Organic dry-brush oval feathered alpha mask dissolving smoothly to pure #000000 void
    ch, cw, _ = crop.shape
    yy, xx = np.mgrid[0:ch, 0:cw].astype(np.float32)
    nx = (xx - cw * 0.50) / (cw * 0.468)
    ny = (yy - ch * 0.505) / (ch * 0.455)
    r = np.sqrt(nx * nx + ny * ny)

    rng = np.random.default_rng(42)
    noise = ndimage.gaussian_filter(rng.normal(0.0, 1.0, (ch // 4, cw // 4)).astype(np.float32), 2.4)
    noise = np.array(Image.fromarray(noise).resize((cw, ch), Image.Resampling.BILINEAR))
    r_noisy = r + noise * 0.042

    clum = 0.299 * crop[:, :, 0] + 0.587 * crop[:, :, 1] + 0.114 * crop[:, :, 2]
    lum_soft = ndimage.gaussian_filter(clum, sigma=7.0)
    lum_alpha = np.clip((lum_soft - 3.5) / 20.0, 0.0, 1.0)
    radial_alpha = np.clip((1.02 - r_noisy) / 0.20, 0.0, 1.0)
    core = np.clip((0.76 - r) / 0.16, 0.0, 1.0)
    alpha = np.maximum(core, radial_alpha) * np.maximum(core, lum_alpha)
    alpha = np.where(r_noisy > 1.04, 0.0, alpha)
    alpha = ndimage.gaussian_filter(alpha, sigma=1.6)
    alpha[:5, :] = 0.0
    alpha[-5:, :] = 0.0
    alpha[:, :5] = 0.0
    alpha[:, -5:] = 0.0

    # Moody outer rim falloff so stone/ballast melts invisibly into #000000 void
    rim_darken = np.clip(1.0 - np.maximum(0.0, r - 0.54) * 1.12, 0.16, 1.0)[:, :, None]
    rgb = crop * rim_darken * 0.91

    rgba = np.zeros((ch, cw, 4), dtype=np.uint8)
    rgba[:, :, :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    rgba[:, :, 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    out = Image.fromarray(rgba, mode="RGBA").resize((1320, 520), Image.Resampling.LANCZOS)

    pool_meta = {
        "pool_size": [1320, 520],
        "pool_center_out": [round(pool_cx_work * FINAL_SCALE, 1), round(pool_cy_work * FINAL_SCALE, 1)],
    }
    return out, pool_meta


def build_trunk_layers(P: np.ndarray, W: float, D: float):
    # --- 1. Chroma key + grade raw trunk FIRST on its original pixels, then apply clean
    #        2-face level-horizon projective rectification (0.00 px seam discontinuity!) ---
    raw_rgb = np.array(Image.open(SRC_DIR / "raw_trunk_closed.jpg").convert("RGB"))
    keyed_raw = flood_chroma_key(
        raw_rgb,
        include_interior_green_holes=False,
        green_dom_thresh=50.0,
        min_g=130.0,
        despill_ring=4,
    )
    graded_raw = harmonize_trunk_grade(keyed_raw)

    work_raw_rgba = np.zeros((WORK_H, WORK_W, 4), dtype=np.float32)
    work_raw_rgba[PAD_TOP : PAD_TOP + RAW_H, PAD_X : PAD_X + RAW_W] = graded_raw.astype(np.float32)

    H_front_inv = find_homography(
        np.array([P_FL, P_FR, B_FR, B_FL]),
        np.array([P_FL0, P_FR0, B_FR0, B_FL0]),
    )
    H_side_inv = find_homography(
        np.array([P_FR, P_RR, B_RR, B_FR]),
        np.array([P_FR0, P_RR0, B_RR0, B_FR0]),
    )
    H_front_fwd = np.linalg.inv(H_front_inv)
    H_front_fwd /= H_front_fwd[2, 2]
    H_side_fwd = np.linalg.inv(H_side_inv)
    H_side_fwd /= H_side_fwd[2, 2]

    yy, xx = np.mgrid[0:WORK_H, 0:WORK_W].astype(np.float64)
    x_corner = P_FR[0] + (yy - P_FR[1]) * ((B_FR[0] - P_FR[0]) / (B_FR[1] - P_FR[1]))
    sx_f, sy_f = apply_H_grid(H_front_inv, xx, yy)
    sx_s, sy_s = apply_H_grid(H_side_inv, xx, yy)
    blend_w = np.where(yy < P_FR[1], 14.0, 1.5)
    t_side = np.clip((xx - x_corner) / blend_w + 0.5, 0.0, 1.0)
    t_side = t_side * t_side * (3.0 - 2.0 * t_side)
    sx = (sx_f * (1.0 - t_side) + sx_s * t_side).astype(np.float32)
    sy = (sy_f * (1.0 - t_side) + sy_s * t_side).astype(np.float32)

    # Premultiply alpha before bilinear warp so transparent border pixels NEVER bleed green into RGB!
    work_raw_pm = work_raw_rgba.copy()
    work_raw_pm[:, :, :3] *= work_raw_pm[:, :, 3:4] / 255.0
    work_closed_pm = sample_bilinear(work_raw_pm, sx, sy)
    a_out = np.clip(work_closed_pm[:, :, 3:4], 0.0, 255.0)
    safe_a = np.maximum(a_out / 255.0, 1e-4)
    rgb_out = np.where(a_out > 1.0, work_closed_pm[:, :, :3] / safe_a, 0.0)
    work_closed = np.concatenate([np.clip(rgb_out, 0, 255), a_out], axis=2).astype(np.uint8)

    # Exact rectified landmark coordinates
    HANDLE = apply_H_pt(H_side_fwd, HANDLE0)
    KEYHOLE = apply_H_pt(H_front_fwd, KEYHOLE0)
    CLASP_X0 = apply_H_pt(H_front_fwd, np.array([483.0, 362.0]) + OFFSET)[0]
    CLASP_X1 = apply_H_pt(H_front_fwd, np.array([598.0, 362.0]) + OFFSET)[0]
    CLASP_HINGE_Y = apply_H_pt(H_front_fwd, np.array([540.0, 362.0]) + OFFSET)[1]

    # Measure exact barrel arch height h_arch on the rectified closed right endcap
    mid_right_x = int(round((P_FR[0] + P_RR[0]) * 0.5))
    col_opaque = np.where(work_closed[:, mid_right_x, 3] > 120)[0]
    arch_top_y = float(col_opaque.min()) if len(col_opaque) else 375.0
    h_arch = min(
        np.linspace(0.55, 1.10, 56),
        key=lambda ha: abs(proj3(P, W, ha, D * 0.5)[1] - arch_top_y),
    )
    print(f"Rectified right barrel apex y={arch_top_y:.1f} -> exact 3D h_arch={h_arch:.3f}")

    # --- 2. Pure white die-cut hover stroke (closed trunk ONLY) ---
    alpha_bin = work_closed[:, :, 3] >= 110
    dist_out = ndimage.distance_transform_edt(~alpha_bin)
    stroke_a = np.clip((14.0 - dist_out) / 2.6, 0.0, 1.0)
    stroke_a[dist_out == 0] = 1.0
    stroke_a = ndimage.gaussian_filter(stroke_a, sigma=0.7)
    work_stroke = np.zeros((WORK_H, WORK_W, 4), dtype=np.uint8)
    work_stroke[:, :, :3] = 255
    work_stroke[:, :, 3] = np.clip(stroke_a * 255.0, 0, 255).astype(np.uint8)

    # --- 3. Seam split: trunk_base + trunk_lid_closed + trunk_base_open + strap flaps ---
    sy_seam = seam_y_for_x(xx)
    in_clasp_col = (xx >= CLASP_X0) & (xx <= CLASP_X1)

    base_cut = np.where(in_clasp_col, np.minimum(sy_seam, CLASP_HINGE_Y), sy_seam)
    base_mask = np.clip((yy - (base_cut - 1.5)) / 2.0, 0.0, 1.0)

    lid_cut = np.where(in_clasp_col, np.minimum(sy_seam, CLASP_HINGE_Y + 2.0), sy_seam + 2.5)
    lid_mask = np.clip((lid_cut - yy) / 2.0, 0.0, 1.0)

    work_base = work_closed.copy()
    work_base[:, :, 3] = np.clip(work_base[:, :, 3].astype(np.float32) * base_mask, 0, 255).astype(np.uint8)

    work_lid_closed = work_closed.copy()
    work_lid_closed[:, :, 3] = np.clip(work_lid_closed[:, :, 3].astype(np.float32) * lid_mask, 0, 255).astype(np.uint8)

    # Map strap flap bounding boxes from raw -> rectified WORK coords
    def rect_box(rx0, rx1, ry0, ry1):
        pts = np.array([
            apply_H_pt(H_front_fwd, np.array([rx0, ry0]) + OFFSET),
            apply_H_pt(H_front_fwd, np.array([rx1, ry0]) + OFFSET),
            apply_H_pt(H_front_fwd, np.array([rx1, ry1]) + OFFSET),
            apply_H_pt(H_front_fwd, np.array([rx0, ry1]) + OFFSET),
        ])
        return (
            int(math.floor(pts[:, 0].min())),
            int(math.ceil(pts[:, 0].max())),
            int(math.floor(pts[:, 1].min())),
            int(math.ceil(pts[:, 1].max())),
        )

    strap_l_wbox = rect_box(252, 344, 368, 566)
    strap_r_wbox = rect_box(742, 846, 412, 628)

    def extract_strap_flap_work(wx0, wx1, wy0, wy1):
        sub = work_closed[wy0:wy1, wx0:wx1].copy()
        sr, sg, sb = (
            sub[:, :, 0].astype(np.float32),
            sub[:, :, 1].astype(np.float32),
            sub[:, :, 2].astype(np.float32),
        )
        warm = (sr - sb) > 10.0
        dark = (0.299 * sr + 0.587 * sg + 0.114 * sb) < 42.0
        warm_dil = ndimage.binary_dilation(warm, iterations=4)
        mask = ndimage.binary_fill_holes(warm | (dark & warm_dil))
        lbl, n = ndimage.label(mask)
        if n > 1:
            sz = np.bincount(lbl.ravel())
            sz[0] = 0
            mask = lbl == sz.argmax()
        mf = ndimage.gaussian_filter(mask.astype(np.float32), sigma=0.7)
        mf = np.clip((mf - 0.25) / 0.55, 0.0, 1.0)
        sub[:, :, 3] = np.clip(sub[:, :, 3].astype(np.float32) * mf, 0, 255).astype(np.uint8)
        return sub

    strap_l = extract_strap_flap_work(*strap_l_wbox)
    strap_r = extract_strap_flap_work(*strap_r_wbox)

    # Cleanly remove buckled flaps on work_base_open so zero double-buckle ghost appears when open!
    work_base_open = work_base.copy()
    for (wx0, wx1, wy0, wy1), flap in [(strap_l_wbox, strap_l), (strap_r_wbox, strap_r)]:
        fmask_d = ndimage.binary_dilation(flap[:, :, 3] > 30, iterations=2)
        fh, fw = fmask_d.shape
        for row_i in range(fh):
            cols = np.where(fmask_d[row_i])[0]
            if len(cols) == 0:
                continue
            wy = wy0 + row_i
            c_left = max(0, wx0 + cols[0] - 6)
            c_right = min(WORK_W - 1, wx0 + cols[-1] + 6)
            left_px = work_base[wy, max(0, c_left - 4) : c_left + 1, :3].astype(np.float32).mean(axis=0)
            right_px = work_base[wy, c_right : min(WORK_W, c_right + 5), :3].astype(np.float32).mean(axis=0)
            for ci in cols:
                t = (ci - cols[0]) / max(1.0, float(cols[-1] - cols[0]))
                fill_rgb = left_px * (1.0 - t) + right_px * t
                u_norm = (ci - fw * 0.54) / (fw * 0.24)
                if row_i > fh * 0.16 and abs(u_norm) < 1.0:
                    strap_col = np.array([62.0, 39.0, 27.0], dtype=np.float32) * (0.85 + 0.15 * (1.0 - abs(u_norm)))
                    blend = np.clip((1.0 - abs(u_norm)) * 4.0, 0.0, 1.0)
                    fill_rgb = fill_rgb * (1.0 - blend) + strap_col * blend
                if work_base_open[wy, wx0 + ci, 3] > 10:
                    work_base_open[wy, wx0 + ci, :3] = np.clip(fill_rgb, 0, 255).astype(np.uint8)

    # Clean subtle antique-brass strip across upper front lip where straps unbuckle
    for rx0, rx1 in [(272.0, 332.0), (766.0, 834.0)]:
        lx0 = int(round(apply_H_pt(H_front_fwd, np.array([rx0, 360.0]) + OFFSET)[0]))
        lx1 = int(round(apply_H_pt(H_front_fwd, np.array([rx1, 360.0]) + OFFSET)[0]))
        for wx in range(lx0, lx1):
            sy_c = int(round(float(seam_y_for_x(np.array([wx]))[0])))
            t = (wx - lx0) / float(max(1, lx1 - lx0))
            l_ref = work_base[sy_c + 2 : sy_c + 34, lx0 - 8 : lx0 - 2, :3].astype(np.float32).mean(axis=1)
            r_ref = work_base[sy_c + 2 : sy_c + 34, lx1 + 2 : lx1 + 8, :3].astype(np.float32).mean(axis=1)
            for dy in range(min(32, len(l_ref))):
                wy = sy_c + 2 + dy
                if work_base_open[wy, wx, 3] > 30:
                    work_base_open[wy, wx, :3] = np.clip((l_ref[dy] * (1.0 - t) + r_ref[dy] * t) * 0.88, 0, 255).astype(np.uint8)

    # --- 4. TRUE 3D PINHOLE RECESSED INTERIOR CAVITY (exact P_RL, 3D rim taper + back/left walls!) ---
    velvet_raw = np.array(Image.open(SRC_DIR / "raw_velvet_lining.jpg").convert("RGB")).astype(np.float32)
    vh, vw, _ = velvet_raw.shape
    velvet_rgba = np.dstack([velvet_raw, np.full((vh, vw), 255.0, dtype=np.float32)]).astype(np.uint8)

    # Plain diamond-tufted burgundy velvet patch (free of postcard/map so lower box never duplicates lid art)
    clean_patch = velvet_rgba[int(vh * 0.06) : int(vh * 0.36), int(vw * 0.39) : int(vw * 0.61)]
    clean_tile = np.concatenate([clean_patch, np.fliplr(clean_patch), clean_patch, np.fliplr(clean_patch)], axis=1)
    th_c, tw_c, _ = clean_tile.shape

    # Exact 3D inset rim thickness (tapers authentically in perspective: thicker near front-right, thinner far rear-left!)
    wall_x = 0.095
    wall_z = 0.090
    in_FL = proj3(P, wall_x, 0.0, wall_z)
    in_FR = proj3(P, W - wall_x, 0.0, wall_z)
    in_RR = proj3(P, W - wall_x, 0.0, D - wall_z)
    in_RL = proj3(P, wall_x, 0.0, D - wall_z)

    # Deep bottom corners of inner back & left walls (Y = -0.68) for unmistakable 3D hollow box depth!
    bot_in_FL = proj3(P, wall_x, -0.68, wall_z)
    bot_in_RL = proj3(P, wall_x, -0.68, D - wall_z)
    bot_in_RR = proj3(P, W - wall_x, -0.68, D - wall_z)

    cav_im = Image.new("RGBA", (WORK_W, WORK_H), (0, 0, 0, 0))
    cdr = ImageDraw.Draw(cav_im)
    # Dark espresso outer rim outline
    cdr.polygon(
        [tuple(P_FL + [0, 6]), tuple(P_FR + [0, 6]), tuple(P_RR + [0, 4]), tuple(P_RL + [-2, 0])],
        fill=(26, 20, 19, 255),
    )
    # Weathered matte antique-brass top-rim thickness plate
    cdr.polygon(
        [tuple(P_FL + [5, 4]), tuple(P_FR + [-2, 4]), tuple(P_RR + [-5, 2]), tuple(P_RL + [2, 3])],
        fill=(112, 89, 50, 255),
    )
    cdr.line([tuple(P_RL + [3, 4]), tuple(P_RR + [-5, 3])], fill=(142, 114, 65, 255), width=5)
    cdr.line([tuple(P_FL + [5, 4]), tuple(P_RL + [3, 4])], fill=(134, 108, 60, 255), width=5)

    # Dark cavity interior void
    inner_quad = [tuple(in_FL), tuple(in_FR), tuple(in_RR), tuple(in_RL)]
    cdr.polygon(inner_quad, fill=(17, 9, 13, 255))
    cav_arr = np.array(cav_im, dtype=np.float32)

    # Project plain burgundy quilted velvet onto TWO distinct 3D interior walls (back wall + left wall)
    # masked strictly inside the box opening polygon inner_quad!
    inner_mask_im = Image.new("L", (WORK_W, WORK_H), 0)
    ImageDraw.Draw(inner_mask_im).polygon(inner_quad, fill=255)
    inner_mask = np.array(inner_mask_im, dtype=np.float32) / 255.0

    # Back interior wall (Z = D - wall_z): receives warm golden bounce from treasure pit
    back_src = np.array([[0, 0], [tw_c, 0], [tw_c, th_c], [0, th_c]], dtype=np.float64)
    back_dst = np.array([in_RL, in_RR, bot_in_RR, bot_in_RL], dtype=np.float64)
    back_wall = warp_rgba_quad(clean_tile, back_src, back_dst, WORK_W, WORK_H).astype(np.float32)

    # Left interior side wall (X = wall_x): deeper cool-wine shadow contrasting with back wall!
    left_src = np.array([[0, 0], [tw_c * 0.45, 0], [tw_c * 0.45, th_c], [0, th_c]], dtype=np.float64)
    left_dst = np.array([in_FL, in_RL, bot_in_RL, bot_in_FL], dtype=np.float64)
    left_wall = warp_rgba_quad(clean_tile, left_src, left_dst, WORK_W, WORK_H).astype(np.float32)

    # Compose left wall & back wall inside inner_quad with authentic 3D depth shading
    cx_m = (in_FL[0] + in_FR[0] + in_RR[0] + in_RL[0]) * 0.25
    cy_m = (in_FL[1] + in_FR[1] + in_RR[1] + in_RL[1]) * 0.25
    rad_c = np.sqrt(((xx - cx_m) / 360.0) ** 2 + ((yy - (cy_m + 24.0)) / 92.0) ** 2).astype(np.float32)
    warm_glow = np.clip(1.0 - rad_c, 0.0, 1.0) ** 1.8

    back_a = (back_wall[:, :, 3] / 255.0) * inner_mask
    left_a = (left_wall[:, :, 3] / 255.0) * inner_mask
    # Depth fade downward along walls
    b_rgb = back_wall[:, :, :3] * (0.24 + 0.30 * warm_glow)[:, :, None]
    b_rgb[:, :, 0] += warm_glow * 46.0
    b_rgb[:, :, 1] += warm_glow * 25.0
    b_rgb[:, :, 2] += warm_glow * 6.0

    l_rgb = left_wall[:, :, :3] * (0.14 + 0.14 * warm_glow)[:, :, None]
    l_rgb[:, :, 0] += warm_glow * 18.0
    l_rgb[:, :, 1] += warm_glow * 10.0

    cav_rgb = cav_arr[:, :, :3].copy()
    cav_rgb = cav_rgb * (1.0 - back_a[:, :, None]) + b_rgb * back_a[:, :, None]
    cav_rgb = cav_rgb * (1.0 - left_a[:, :, None]) + l_rgb * left_a[:, :, None]

    # Subtle dark AO along rim lip & vertical inner corner crease (in_RL -> bot_in_RL)
    dist_in = ndimage.distance_transform_edt(inner_mask > 0.5)
    edge_ao = np.clip(dist_in / 20.0, 0.26, 1.0)[:, :, None]
    cav_rgb = cav_rgb * (1.0 - inner_mask[:, :, None]) + (cav_rgb * edge_ao) * inner_mask[:, :, None]
    rim_line = (dist_in > 0) & (dist_in <= 3.2)
    cav_rgb[rim_line] *= 0.32

    cav_arr[:, :, :3] = cav_rgb
    cav_arr[:, :, 3] = np.maximum(cav_arr[:, :, 3], inner_mask * 255.0)
    # Crisp thin vertical shadow line at inner rear-left corner crease
    crease_im = Image.new("RGBA", (WORK_W, WORK_H), (0, 0, 0, 0))
    ImageDraw.Draw(crease_im).line([tuple(in_RL), tuple(bot_in_RL)], fill=(12, 6, 10, 175), width=4)
    cr_arr = np.array(crease_im, dtype=np.float32)
    cr_arr[:, :, 3] *= inner_mask
    cav_arr = alpha_over(cav_arr, cr_arr)
    work_cavity = np.clip(cav_arr, 0, 255).astype(np.uint8)

    # --- 5. TRUE 3D PINHOLE RIGID BARREL-VAULT OPEN LID (theta = 76 deg!) ---
    th = math.radians(OPEN_LID_DEG)

    def barrel_3d(X: float, phi: float, r_scale: float = 1.0) -> tuple[float, float, float]:
        """
        Point on the rigidly rotated barrel-vault lid at angle OPEN_LID_DEG:
          phi = 0   -> front brass lip (originally Z = 0, Y = 0)
          phi = pi  -> rear hinge line (Z = D, Y = 0)
          phi = pi/2 -> barrel dome apex (originally Z = D/2, Y = h_arch * r_scale)
        """
        y_rel = (h_arch * r_scale) * math.sin(phi)
        z_rel = -D * 0.5 * (1.0 + math.cos(phi))
        yn = y_rel * math.cos(th) - z_rel * math.sin(th)
        zn = D + y_rel * math.sin(th) + z_rel * math.cos(th)
        return X, yn, zn

    def barrel_2d(X: float, phi: float, r_scale: float = 1.0) -> np.ndarray:
        return proj3(P, *barrel_3d(X, phi, r_scale))

    O_FL = barrel_2d(0.0, 0.0)
    O_FR = barrel_2d(W, 0.0)
    # Verify exact VP_L convergence!
    o_sl = (O_FR[1] - O_FL[1]) / (O_FR[0] - O_FL[0])
    vpl_y_check = O_FR[1] + (VP_L[0] - O_FR[0]) * o_sl
    print(f"Open lid theta={OPEN_LID_DEG:.1f} deg: O_FL={O_FL.round(1)}, O_FR={O_FR.round(1)}, VP_L_err={vpl_y_check - Y_HORIZON:+.2f}px")

    lid_open = np.zeros((WORK_H, WORK_W, 4), dtype=np.float32)

    # 5a. TRUE 3D EXTERIOR BARREL ROOF CROWN (peeking smoothly above O_FL -> O_FR!)
    #     and TRUE 3D RIGHT CURVED ENDCAP warped from rectified closed right endcap!
    phis = np.linspace(0.0, math.pi, 48)
    arc_R_outer = [barrel_2d(W, ph, 1.02) for ph in phis]
    arc_L_outer = [barrel_2d(0.0, ph, 1.02) for ph in phis]
    # Find visual silhouette crest phi along top barrel roof (lowest screen y)
    top_i_R = int(np.argmin([p[1] for p in arc_R_outer]))
    top_i_L = int(np.argmin([p[1] for p in arc_L_outer]))
    phi_crest = float(phis[int(round((top_i_R + top_i_L) * 0.5))])

    shell_im = Image.new("RGBA", (WORK_W, WORK_H), (0, 0, 0, 0))
    sdr = ImageDraw.Draw(shell_im)

    # Exterior barrel silhouette polygon (dark espresso outline + petrol-blue canvas roof + right endcap)
    crest_pts = [tuple(barrel_2d(xf, phi_crest, 1.03)) for xf in np.linspace(0.0, W, 24)]
    left_arch_top = [tuple(p) for p in arc_L_outer[: top_i_L + 1]]
    right_arch_back = [tuple(p) for p in arc_R_outer[top_i_R:]]

    # Thick outer espresso contour behind crown + right endcap
    outline_poly = (
        [tuple(O_FL + [-6, 0])]
        + [(x - 4, y - 5) for (x, y) in left_arch_top]
        + [(x, y - 6) for (x, y) in crest_pts]
        + [(x + 6, y) for (x, y) in right_arch_back]
        + [tuple(P_RR + [5, 5]), tuple(P_RL + [-4, 4])]
    )
    sdr.polygon(outline_poly, fill=(24, 19, 24, 255))

    # Curved barrel exterior crown roof (petrol-blue canvas visible over O_FL..O_FR!)
    roof_poly = (
        [tuple(O_FL)]
        + left_arch_top
        + crest_pts
        + [tuple(O_FR)]
    )
    sdr.polygon(roof_poly, fill=(44, 64, 76, 255))

    # Paint matching chestnut hardwood reinforcing bands + leather straps curving over the visible exterior crown!
    # Match exact X-fractions of the 4 vertical wood/leather ribs on closed_b!
    for x_frac, is_leather in [(0.02, False), (0.21, True), (0.34, False), (0.61, False), (0.76, True), (0.98, False)]:
        x0_b = max(0.0, W * (x_frac - 0.032))
        x1_b = min(W, W * (x_frac + 0.032))
        band_poly = [
            tuple(barrel_2d(x0_b, 0.0, 1.0)),
            tuple(barrel_2d(x0_b, phi_crest, 1.03)),
            tuple(barrel_2d(x1_b, phi_crest, 1.03)),
            tuple(barrel_2d(x1_b, 0.0, 1.0)),
        ]
        fill_col = (108, 66, 42, 255) if is_leather else (78, 52, 38, 255)
        sdr.polygon(band_poly, fill=fill_col, outline=(24, 18, 16, 255))

    # Subtle lantern rim highlight along curved barrel crown crest
    sdr.line([(x, y + 3) for (x, y) in crest_pts], fill=(92, 108, 118, 130), width=4)
    lid_open = alpha_over(lid_open, np.array(shell_im, dtype=np.float32))

    # 5b. TRUE 3D-PROJECTED REAL RIGHT BARREL ENDCAP (warped pixel-by-pixel from rectified work_closed!)
    # Solve exact 2D planar homography mapping the closed right endcap plane (X = W) rotated by OPEN_LID_DEG!
    # 4 coplanar points on plane X = W:
    #   closed: (W, 0, 0), (W, 0, D), (W, h_arch, D/2), (W, h_arch*0.707, D*0.146)
    #   open:   same 4 points rigidly rotated by OPEN_LID_DEG around hinge (W, 0, D)!
    endcap_phis = [0.0, math.pi, math.pi * 0.5, math.pi * 0.25]
    src_ec = np.array([
        proj3(P, W, h_arch * math.sin(ph), D * 0.5 * (1.0 - math.cos(ph)))
        for ph in endcap_phis
    ], dtype=np.float64)
    dst_ec = np.array([barrel_2d(W, ph, 1.0) for ph in endcap_phis], dtype=np.float64)
    H_ec_inv = find_homography(dst_ec, src_ec)

    ec_mask_im = Image.new("L", (WORK_W, WORK_H), 0)
    ec_poly = [tuple(O_FR)] + [tuple(p) for p in arc_R_outer] + [tuple(P_RR)]
    ImageDraw.Draw(ec_mask_im).polygon(ec_poly, fill=255)
    ec_mask = ndimage.gaussian_filter(np.array(ec_mask_im, dtype=np.float32) / 255.0, sigma=0.7)

    ex0 = int(max(0, min(p[0] for p in ec_poly) - 10))
    ex1 = int(min(WORK_W, max(p[0] for p in ec_poly) + 12))
    ey0 = int(max(0, min(p[1] for p in ec_poly) - 10))
    ey1 = int(min(WORK_H, max(p[1] for p in ec_poly) + 12))
    eyy, exx = np.mgrid[ey0:ey1, ex0:ex1].astype(np.float64)
    esx, esy = apply_H_grid(H_ec_inv, exx, eyy)
    ec_sampled = sample_bilinear(work_closed.astype(np.float32), esx.astype(np.float32), esy.astype(np.float32))
    ec_sampled[:, :, :3] *= 0.88
    ec_sampled[:, :, 3] *= ec_mask[ey0:ey1, ex0:ex1]
    ec_layer = np.zeros((WORK_H, WORK_W, 4), dtype=np.float32)
    ec_layer[ey0:ey1, ex0:ex1] = ec_sampled
    lid_open = alpha_over(lid_open, ec_layer)

    # Crisp dark espresso contour + antique brass rivets around exact 3D right barrel endcap arc
    arc_line_im = Image.new("RGBA", (WORK_W, WORK_H), (0, 0, 0, 0))
    aldr = ImageDraw.Draw(arc_line_im)
    aldr.line([tuple(p) for p in arc_R_outer], fill=(24, 19, 24, 255), width=6)
    aldr.line(crest_pts, fill=(24, 19, 24, 255), width=5)
    for ph in [0.42, 0.95, 1.52, 2.08, 2.64]:
        pt = barrel_2d(W, ph, 0.93)
        aldr.ellipse([pt[0] - 4, pt[1] - 4, pt[0] + 4, pt[1] + 4], fill=(162, 130, 74, 255), outline=(28, 22, 20, 255))
    lid_open = alpha_over(lid_open, np.array(arc_line_im, dtype=np.float32))

    # 5c. Antique-brass rectangular lid opening frame (exact 3D projected quad O_FL, O_FR, P_RR, P_RL)
    v_OFL = barrel_2d(wall_x * 0.92, 0.10, 0.0)
    v_OFR = barrel_2d(W - wall_x * 0.92, 0.10, 0.0)
    v_PRR = barrel_2d(W - wall_x * 0.92, math.pi - 0.10, 0.0)
    v_PRL = barrel_2d(wall_x * 0.92, math.pi - 0.10, 0.0)

    frame_im = Image.new("RGBA", (WORK_W, WORK_H), (0, 0, 0, 0))
    fdr = ImageDraw.Draw(frame_im)
    fdr.polygon(
        [tuple(O_FL + [-5, -4]), tuple(O_FR + [5, -4]), tuple(P_RR + [4, 4]), tuple(P_RL + [-4, 4])],
        fill=(24, 19, 23, 255),
    )
    fdr.polygon(
        [tuple(O_FL), tuple(O_FR), tuple(P_RR), tuple(P_RL)],
        fill=(152, 122, 66, 255),
    )
    lid_open = alpha_over(lid_open, np.array(frame_im, dtype=np.float32))

    # 5d. Quilted burgundy velvet underside with subtle concave barrel depth cue & golden bounce!
    lx0 = int(max(0, min(v_OFL[0], v_PRL[0]) - 20))
    lx1 = int(min(WORK_W, max(v_OFR[0], v_PRR[0]) + 30))
    ly0 = int(max(0, min(v_OFL[1], v_OFR[1]) - 10))
    ly1 = int(min(WORK_H, max(v_PRL[1], v_PRR[1]) + 20))

    src_q = np.array(
        [[vw * 0.03, vh * 0.04], [vw * 0.97, vh * 0.04], [vw * 0.97, vh * 0.96], [vw * 0.03, vh * 0.96]],
        dtype=np.float64,
    )
    dst_q = np.array([v_OFL, v_OFR, v_PRR, v_PRL], dtype=np.float64)
    H_vel_inv = find_homography(dst_q, src_q)

    lyy, lxx = np.mgrid[ly0:ly1, lx0:lx1].astype(np.float64)
    uv_x, uv_y = apply_H_grid(H_vel_inv, lxx, lyy)
    nu = (uv_x - vw * 0.03) / (vw * 0.94)
    nv = (uv_y - vh * 0.04) / (vh * 0.92)

    # Concave arch barrel foreshortening inside the open dome
    nv_curved = nv + 0.070 * np.sin(np.pi * np.clip(nv, 0.0, 1.0)) * (1.0 - 0.14 * np.abs(nu - 0.5))
    sx_v = (vw * 0.03 + nu * vw * 0.94).astype(np.float32)
    sy_v = (vh * 0.04 + nv_curved * vh * 0.92).astype(np.float32)
    vel_sample = sample_bilinear(velvet_rgba.astype(np.float32), sx_v, sy_v)
    in_vel = (nu >= 0.0) & (nu <= 1.0) & (nv >= 0.0) & (nv <= 1.0)

    # Rich curved-vault lighting: deep top arch shadow + hinge crease AO + warm golden upward bounce
    cyl_shade = 0.64 + 0.38 * np.sin(np.pi * np.clip(nv, 0.0, 1.0)) ** 0.72
    side_ao = np.clip(np.minimum(nu, 1.0 - nu) / 0.065, 0.40, 1.0)
    top_ao = np.clip(nv / 0.11, 0.42, 1.0)
    bot_ao = np.clip((1.0 - nv) / 0.11, 0.38, 1.0)
    ao = (cyl_shade * side_ao * top_ao * bot_ao).astype(np.float32)[:, :, None]

    glow_u = np.exp(-((nu - 0.50) / 0.36) ** 2)
    glow_v = np.exp(-((nv - 0.80) / 0.44) ** 2)
    bounce = (glow_u * glow_v).astype(np.float32)

    vel_rgb = vel_sample[:, :, :3] * ao * 0.96
    vel_rgb[:, :, 0] += bounce * 68.0
    vel_rgb[:, :, 1] += bounce * 44.0
    vel_rgb[:, :, 2] += bounce * 10.0

    aa_u = np.clip(np.minimum(nu, 1.0 - nu) * 60.0, 0.0, 1.0)
    aa_v = np.clip(np.minimum(nv, 1.0 - nv) * 35.0, 0.0, 1.0)
    vel_a = np.where(in_vel, aa_u * aa_v * 255.0, 0.0).astype(np.float32)

    vel_layer = np.zeros((WORK_H, WORK_W, 4), dtype=np.float32)
    vel_layer[ly0:ly1, lx0:lx1, :3] = np.clip(vel_rgb, 0, 255)
    vel_layer[ly0:ly1, lx0:lx1, 3] = vel_a
    lid_open = alpha_over(lid_open, vel_layer)

    # 5e. Patina modulation on brass rim + perspective-projected corner guards, central hasp & strap tips
    rng_pat = np.random.default_rng(77)
    pat_small = ndimage.gaussian_filter(rng_pat.normal(0.0, 1.0, (WORK_H // 8, WORK_W // 8)).astype(np.float32), 1.6)
    pat = np.array(Image.fromarray(pat_small).resize((WORK_W, WORK_H), Image.Resampling.BILINEAR))
    is_brass_rim = (lid_open[:, :, 3] > 200) & (vel_layer[:, :, 3] < 40) & (lid_open[:, :, 0] > lid_open[:, :, 2] + 35)
    lid_open[is_brass_rim, :3] *= np.clip(0.90 + 0.11 * pat[is_brass_rim], 0.72, 1.06)[:, None]

    # Hinge AO darkening along rear brass bar
    hinge_y_map = P_RL[1] + ((xx - P_RL[0]) / (P_RR[0] - P_RL[0])) * (P_RR[1] - P_RL[1])
    hinge_ao = np.clip((hinge_y_map - yy) / 42.0, 0.52, 1.0)[:, :, None]
    lid_open[:, :, :3] *= hinge_ao

    trim_im = Image.new("RGBA", (WORK_W, WORK_H), (0, 0, 0, 0))
    tdr = ImageDraw.Draw(trim_im)
    tdr.polygon([tuple(v_OFL), tuple(v_OFR), tuple(v_PRR), tuple(v_PRL)], outline=(26, 17, 19, 255), width=5)

    # Brass bevel highlights along perspective rails
    top_dir = (O_FR - O_FL) / np.linalg.norm(O_FR - O_FL)
    left_dir = (P_RL - O_FL) / np.linalg.norm(P_RL - O_FL)
    right_dir = (P_RR - O_FR) / np.linalg.norm(P_RR - O_FR)
    tdr.line([tuple(O_FL + top_dir * 8 + left_dir * 6), tuple(O_FR - top_dir * 8 + right_dir * 6)], fill=(208, 176, 108, 225), width=5)
    tdr.line([tuple(O_FR - top_dir * 6 + right_dir * 8), tuple(P_RR - top_dir * 6 - right_dir * 6)], fill=(192, 158, 92, 215), width=4)
    tdr.line([tuple(O_FL + top_dir * 6 + left_dir * 8), tuple(P_RL + top_dir * 6 - left_dir * 6)], fill=(172, 140, 80, 205), width=4)

    # Perspective-projected antique brass corner guards at O_FL and O_FR
    def corner_guard(is_left: bool):
        x0 = 0.0 if is_left else W
        sx = 1.0 if is_left else -1.0
        pts = [
            barrel_2d(x0, 0.0),
            barrel_2d(x0 + sx * 0.24, 0.0),
            barrel_2d(x0 + sx * 0.24, 0.14),
            barrel_2d(x0 + sx * 0.095, 0.14),
            barrel_2d(x0 + sx * 0.095, 0.34),
            barrel_2d(x0, 0.34),
        ]
        tdr.polygon([tuple(p) for p in pts], fill=(176, 143, 79, 255), outline=(28, 22, 20, 255))
        for dx, dp in [(0.055, 0.06), (0.17, 0.06), (0.045, 0.24)]:
            rp = barrel_2d(x0 + sx * dx, dp)
            tdr.ellipse([rp[0] - 3, rp[1] - 3, rp[0] + 3, rp[1] + 3], fill=(92, 70, 36, 255))

    corner_guard(True)
    corner_guard(False)

    # Central flipped brass hasp right at exact closed clasp x-fraction along O_FL -> O_FR!
    clasp_frac = float((KEYHOLE[0] - P_FL[0]) / (P_FR[0] - P_FL[0]))
    clasp_top = barrel_2d(W * clasp_frac, 0.0)
    h_w = 40.0
    h_up = np.array([-top_dir[1], top_dir[0]])
    hasp_quad = [
        tuple(clasp_top - top_dir * h_w - h_up * 20),
        tuple(clasp_top + top_dir * h_w - h_up * 20),
        tuple(clasp_top + top_dir * h_w + h_up * 16),
        tuple(clasp_top - top_dir * h_w + h_up * 16),
    ]
    tdr.polygon(hasp_quad, fill=(184, 150, 84, 255), outline=(26, 20, 18, 255))
    inner_hasp = [
        tuple(clasp_top - top_dir * 26 - h_up * 11),
        tuple(clasp_top + top_dir * 26 - h_up * 11),
        tuple(clasp_top + top_dir * 26 + h_up * 4),
        tuple(clasp_top - top_dir * 26 + h_up * 4),
    ]
    tdr.polygon(inner_hasp, fill=(132, 104, 52, 255), outline=(42, 30, 20, 255))

    # Two short unbuckled upper leather strap tips draping downward under gravity over top rail!
    for raw_sx, droop in [(302.0, -5.0), (800.0, 6.0)]:
        wx_s = apply_H_pt(H_front_fwd, np.array([raw_sx, 360.0]) + OFFSET)[0]
        sf = float((wx_s - P_FL[0]) / (P_FR[0] - P_FL[0]))
        sp0 = barrel_2d(W * sf, 0.0)
        down_v = np.array([0.04, 1.0], dtype=np.float64)
        down_v /= np.linalg.norm(down_v)
        half_w = 22.0 * (0.86 + 0.14 * sf)  # subtle perspective taper!
        strap_poly = [
            tuple(sp0 - top_dir * half_w - down_v * 10),
            tuple(sp0 + top_dir * half_w - down_v * 10),
            tuple(sp0 + top_dir * half_w + down_v * 28 + np.array([droop * 0.4, 0])),
            tuple(sp0 + down_v * 47 + np.array([droop, 0])),
            tuple(sp0 - top_dir * half_w + down_v * 27 + np.array([droop * 0.4, 0])),
        ]
        tdr.polygon([(x + 4, y + 6) for (x, y) in strap_poly], fill=(18, 8, 12, 130))
        tdr.polygon(strap_poly, fill=(112, 68, 43, 255), outline=(26, 18, 15, 255))
        for hy in (10, 24):
            hp = sp0 + down_v * hy + np.array([droop * 0.25, 0])
            tdr.ellipse([hp[0] - 3, hp[1] - 3, hp[0] + 3, hp[1] + 3], fill=(32, 18, 14, 255))

    # Crisp dark outer edges + rear brass hinge knuckles
    tdr.line([tuple(O_FL), tuple(P_RL)], fill=(24, 19, 24, 255), width=6)
    tdr.line([tuple(O_FL), tuple(O_FR)], fill=(24, 19, 24, 255), width=6)
    tdr.line([tuple(O_FR), tuple(P_RR)], fill=(26, 20, 24, 255), width=5)
    for hf in (0.14, 0.86):
        hp = P_RL * (1.0 - hf) + P_RR * hf
        tdr.rounded_rectangle(
            [hp[0] - 22, hp[1] - 9, hp[0] + 22, hp[1] + 9],
            radius=5,
            fill=(136, 106, 56, 255),
            outline=(24, 18, 16, 255),
            width=3,
        )

    lid_open = alpha_over(lid_open, np.array(trim_im, dtype=np.float32))
    work_lid_open = np.clip(lid_open, 0, 255).astype(np.uint8)

    # --- 6. Painterly golden trapezoidal opening shine cone (chest_shine.png) ---
    shine_w, shine_h = 1040, 680
    syy, sxx = np.mgrid[0:shine_h, 0:shine_w].astype(np.float32)
    vt = 1.0 - syy / float(shine_h - 1)
    half_span = 335.0 + vt * 165.0
    center_x = 528.0 + vt * 4.0
    dx_n = np.abs(sxx - center_x) / half_span
    horiz = np.clip((1.0 - dx_n) / 0.28, 0.0, 1.0) ** 1.45
    vert = (np.clip(1.0 - vt, 0.0, 1.0) ** 1.35) * np.clip(vt / 0.06, 0.0, 1.0)
    angle_u = (sxx - center_x) / np.maximum(140.0, half_span)
    rays = 0.86 + 0.09 * np.sin(angle_u * 13.0 + 0.4) + 0.06 * np.sin(angle_u * 23.0 - 1.1)
    sa = np.clip(horiz * vert * rays * 0.92, 0.0, 1.0)
    mouth_y = shine_h - 52 + (sxx - center_x) * 0.075
    sa *= np.clip((mouth_y - syy) / 36.0, 0.0, 1.0)

    core_t = np.clip((1.0 - vt * 1.15) * (1.0 - dx_n * 0.9), 0.0, 1.0)
    shine_rgba = np.zeros((shine_h, shine_w, 4), dtype=np.uint8)
    shine_rgba[:, :, 0] = np.clip(232.0 + core_t * 23.0, 0, 255).astype(np.uint8)
    shine_rgba[:, :, 1] = np.clip(166.0 + core_t * 76.0, 0, 255).astype(np.uint8)
    shine_rgba[:, :, 2] = np.clip(48.0 + core_t * 116.0, 0, 255).astype(np.uint8)
    shine_rgba[:, :, 3] = np.clip(sa * 255.0, 0, 255).astype(np.uint8)

    def resize_work(arr: np.ndarray) -> Image.Image:
        return Image.fromarray(arr, mode="RGBA").resize((OUT_W, OUT_H), Image.Resampling.LANCZOS)

    # Keep exact strap target sizes (69x148, 78x162) so verify_pck.gd size contract stays 100% stable!
    strap_l_out = Image.fromarray(strap_l, mode="RGBA").resize((69, 148), Image.Resampling.LANCZOS)
    strap_r_out = Image.fromarray(strap_r, mode="RGBA").resize((78, 162), Image.Resampling.LANCZOS)

    layers = {
        "trunk_closed.png": resize_work(work_closed),
        "trunk_stroke.png": resize_work(work_stroke),
        "trunk_base.png": resize_work(work_base),
        "trunk_base_open.png": resize_work(work_base_open),
        "trunk_interior_cavity.png": resize_work(work_cavity),
        "trunk_lid_closed.png": resize_work(work_lid_closed),
        "trunk_lid_open.png": resize_work(work_lid_open),
        "trunk_strap_left.png": strap_l_out,
        "trunk_strap_right.png": strap_r_out,
        "chest_shine.png": Image.fromarray(shine_rgba, mode="RGBA"),
    }

    # Compute exact ground-plane tangent unit vectors at settled ticket positions (for true floor perspective!)
    def floor_basis(fx: float, fz: float):
        p0 = proj3(P, fx, -1.0, fz) * FINAL_SCALE
        px = proj3(P, fx + 0.5, -1.0, fz) * FINAL_SCALE - p0
        pz = proj3(P, fx, -1.0, fz + 0.5) * FINAL_SCALE - p0
        return {
            "pos_out": p0.round(1).tolist(),
            "ux": (px / np.linalg.norm(px)).round(4).tolist(),
            "uz": (pz / np.linalg.norm(pz)).round(4).tolist(),
            "sy_ratio": round(float(np.linalg.norm(pz) / np.linalg.norm(px)), 4),
        }

    meta = {
        "work_size": [WORK_W, WORK_H],
        "out_size": [OUT_W, OUT_H],
        "final_scale": FINAL_SCALE,
        "horizon_y_out": round(Y_HORIZON * FINAL_SCALE, 1),
        "open_lid_deg": OPEN_LID_DEG,
        "camera_box": {"W": round(W, 4), "D": round(D, 4), "H": 1.0, "h_arch": round(h_arch, 4)},
        "points_out": {
            "P_FL": (P_FL * FINAL_SCALE).round(1).tolist(),
            "P_FR": (P_FR * FINAL_SCALE).round(1).tolist(),
            "P_RR": (P_RR * FINAL_SCALE).round(1).tolist(),
            "P_RL": (P_RL * FINAL_SCALE).round(1).tolist(),
            "B_FL": (B_FL * FINAL_SCALE).round(1).tolist(),
            "B_FR": (B_FR * FINAL_SCALE).round(1).tolist(),
            "B_RR": (B_RR * FINAL_SCALE).round(1).tolist(),
            "B_RL": (B_RL * FINAL_SCALE).round(1).tolist(),
            "O_FL": (O_FL * FINAL_SCALE).round(1).tolist(),
            "O_FR": (O_FR * FINAL_SCALE).round(1).tolist(),
            "HANDLE": (HANDLE * FINAL_SCALE).round(1).tolist(),
            "KEYHOLE": (KEYHOLE * FINAL_SCALE).round(1).tolist(),
            "HINGE_MID": (((P_RL + P_RR) * 0.5) * FINAL_SCALE).round(1).tolist(),
            "HINGE_ANGLE_RAD": round(float(math.atan2(P_RR[1] - P_RL[1], P_RR[0] - P_RL[0])), 5),
            "BASE_BOTTOM_MID": (((B_FL + B_FR) * 0.5) * FINAL_SCALE).round(1).tolist(),
            "STRAPS": {
                "left_topleft_out": [round(strap_l_wbox[0] * FINAL_SCALE, 1), round(strap_l_wbox[2] * FINAL_SCALE, 1)],
                "right_topleft_out": [round(strap_r_wbox[0] * FINAL_SCALE, 1), round(strap_r_wbox[2] * FINAL_SCALE, 1)],
            },
            "FLOOR_TICKETS": [
                floor_basis(0.45, -0.52),
                floor_basis(2.40, -0.46),
                floor_basis(1.38, -0.58),
            ],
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

    comps.sort(key=lambda c: c[0])
    tag_box, teal_box = comps[0], comps[3]
    mids = sorted([comps[1], comps[2]], key=lambda c: c[1])
    ochre_box, coral_box = mids[0], mids[1]

    def crop_resize(box, exact_size: tuple[int, int], pad: int = 8) -> Image.Image:
        x0, y0, x1, y1, _ = box
        h, w, _ = keyed.shape
        sub = keyed[max(0, y0 - pad) : min(h, y1 + pad + 1), max(0, x0 - pad) : min(w, x1 + pad + 1)]
        im = Image.fromarray(sub, mode="RGBA")
        r, g, b, a = im.split()
        rgb = ImageEnhance.Brightness(Image.merge("RGB", (r, g, b))).enhance(0.92)
        im = Image.merge("RGBA", (*rgb.split(), a))
        return im.resize(exact_size, Image.Resampling.LANCZOS)

    tag_im = crop_resize(tag_box, (145, 300))
    ochre_im = crop_resize(ochre_box, (220, 140))
    coral_im = crop_resize(coral_box, (190, 131))
    teal_im = crop_resize(teal_box, (220, 132))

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
    }
    return props, pmeta


def write_png_import(png_path: Path):
    rel = png_path.relative_to(ROOT).as_posix()
    imp_path = Path(str(png_path) + ".import")
    if imp_path.exists():
        return
    imp_path.write_text(
        f"""[remap]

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
""",
        encoding="utf-8",
    )


def build_audit_sheet(pool: Image.Image, layers: dict[str, Image.Image], props: dict[str, Image.Image], meta: dict):
    SCRATCH_DIR.mkdir(parents=True, exist_ok=True)
    sheet = Image.new("RGB", (1920, 1080), (14, 14, 18))
    dr = ImageDraw.Draw(sheet)

    def paste_fit(dst: Image.Image, src: Image.Image, box: tuple[int, int, int, int]):
        x0, y0, x1, y1 = box
        bw, bh = x1 - x0, y1 - y0
        s = min(bw / src.width, bh / src.height)
        nw, nh = int(src.width * s), int(src.height * s)
        r = src.resize((nw, nh), Image.Resampling.LANCZOS)
        dst.paste(r, (x0 + (bw - nw) // 2, y0 + (bh - nh) // 2), r)

    pcx, pcy = meta["pool"]["pool_center_out"]

    def compose_scene(mode: str, draw_guides: bool = False) -> Image.Image:
        sc = Image.new("RGBA", (1480, 920), (0, 0, 0, 255))
        tx, ty = 132, 8
        # Place pool using exact co-registered coordinates!
        px0 = int(round(tx + pcx - pool.width * 0.5))
        py0 = int(round(ty + pcy - pool.height * 0.5))
        sc.alpha_composite(pool, (px0, py0))

        # Ground shadow aligned with actual 4 bottom corners!
        sh = Image.new("RGBA", (1480, 920), (0, 0, 0, 0))
        pts = meta["points_out"]
        bpoly = [
            (tx + pts["B_FL"][0] - 18, ty + pts["B_FL"][1] + 6),
            (tx + pts["B_FR"][0] + 6, ty + pts["B_FR"][1] + 18),
            (tx + pts["B_RR"][0] + 22, ty + pts["B_RR"][1] + 6),
            (tx + pts["B_RL"][0], ty + pts["B_RL"][1] - 6),
        ]
        ImageDraw.Draw(sh).polygon(bpoly, fill=(0, 0, 0, 185))
        sh = sh.filter(ImageFilter.GaussianBlur(24))
        sc.alpha_composite(sh)

        if mode == "hover":
            sc.alpha_composite(layers["trunk_stroke.png"], (tx, ty))
            sc.alpha_composite(layers["trunk_closed.png"], (tx, ty))
        elif mode == "closed":
            sc.alpha_composite(layers["trunk_closed.png"], (tx, ty))
        elif mode == "seam_check":
            sc.alpha_composite(layers["trunk_base.png"], (tx, ty))
            sc.alpha_composite(layers["trunk_lid_closed.png"], (tx, ty))
        elif mode == "open":
            sc.alpha_composite(layers["trunk_lid_open.png"], (tx, ty))
            sc.alpha_composite(layers["trunk_interior_cavity.png"], (tx, ty))
            sc.alpha_composite(layers["chest_shine.png"], (tx + 88, ty - 140))
            sc.alpha_composite(layers["trunk_base_open.png"], (tx, ty))
            sl = layers["trunk_strap_left.png"].rotate(-14, expand=True, resample=Image.Resampling.BICUBIC)
            sr = layers["trunk_strap_right.png"].rotate(13, expand=True, resample=Image.Resampling.BICUBIC)
            lx, ly = pts["STRAPS"]["left_topleft_out"]
            rx, ry = pts["STRAPS"]["right_topleft_out"]
            sc.alpha_composite(sl, (tx + int(lx) - 18, ty + int(ly) + 18))
            sc.alpha_composite(sr, (tx + int(rx) + 2, ty + int(ry) + 18))

        hx, hy = pts["HANDLE"]
        tag = props["ticket_tag_hanging.png"]
        ts_scale = 0.35
        ts = tag.resize((int(tag.width * ts_scale), int(tag.height * ts_scale)), Image.Resampling.LANCZOS)
        ppx = int(meta["props"]["tag_pivot"][0] * ts_scale)
        ppy = int(meta["props"]["tag_pivot"][1] * ts_scale)
        sc.alpha_composite(ts, (tx + int(hx) - ppx, ty + int(hy) - ppy - 4))

        if draw_guides:
            gdr = ImageDraw.Draw(sc)
            yh = ty + meta["horizon_y_out"]
            gdr.line([(0, yh), (1480, yh)], fill=(255, 255, 0, 200), width=2)
            def pt(k): return (tx + pts[k][0], ty + pts[k][1])
            gdr.polygon([pt("P_FL"), pt("P_FR"), pt("P_RR"), pt("P_RL")], outline=(80, 255, 110, 220), width=2)
            gdr.polygon([pt("O_FL"), pt("O_FR"), pt("P_RR"), pt("P_RL")], outline=(255, 110, 255, 220), width=2)
            gdr.line([pt("B_FL"), pt("B_FR"), pt("B_RR")], fill=(0, 230, 255, 220), width=2)
        return sc

    panels = [
        ("CLOSED v2 (Level 0.00 deg Horizon + Locked Platform)", compose_scene("closed"), (10, 28, 635, 420), (0, 0, 0)),
        ("OPEN v2 (True 3D Pinhole Barrel Lid + 2-Wall Cavity)", compose_scene("open"), (648, 28, 1273, 420), (0, 0, 0)),
        ("PERSPECTIVE PROOF (Horizon + Exact VP_L & VP_R Lock)", compose_scene("open", True), (1286, 28, 1910, 420), (0, 0, 0)),
    ]
    for label, im, box, bg in panels:
        dr.rectangle(box, fill=bg, outline=(70, 72, 82))
        paste_fit(sheet, im, box)
        dr.text((box[0] + 6, box[1] - 18), label, fill=(220, 224, 232))

    # Bottom row: White alpha check, Seam check, Vanilla Act 3 comparison
    wbox = (10, 460, 635, 1065)
    dr.rectangle(wbox, fill=(255, 255, 255), outline=(120, 120, 120))
    paste_fit(sheet, layers["trunk_closed.png"], (20, 470, 625, 830))
    paste_fit(sheet, layers["trunk_lid_open.png"], (20, 835, 625, 1055))
    dr.text((wbox[0] + 6, wbox[1] - 18), "WHITE #FFFFFF ALPHA AUDIT (Closed + 3D Open Lid)", fill=(255, 230, 130))

    sbox = (648, 460, 1273, 760)
    dr.rectangle(sbox, fill=(0, 0, 0), outline=(70, 72, 82))
    paste_fit(sheet, compose_scene("seam_check"), sbox)
    dr.text((sbox[0] + 6, sbox[1] - 18), "SEAM RECONSTRUCTION (trunk_base + trunk_lid_closed)", fill=(160, 235, 180))

    lbox = (648, 790, 1273, 1065)
    dr.rectangle(lbox, fill=(14, 16, 22), outline=(70, 72, 82))
    paste_fit(sheet, layers["trunk_lid_open.png"], lbox)
    dr.text((lbox[0] + 6, lbox[1] - 18), "OPEN LID ISOLATED (3D Barrel Crown + Concave Velvet + Real Endcap)", fill=(220, 200, 240))

    vbox = (1286, 460, 1910, 1065)
    dr.rectangle(vbox, fill=(10, 12, 16), outline=(70, 72, 82))
    vref = SCRATCH_DIR / "vanilla_chest_ref_board_clean.png"
    if vref.exists():
        paste_fit(sheet, Image.open(vref).convert("RGBA"), vbox)
    dr.text((vbox[0] + 6, vbox[1] - 18), "VANILLA ACT 1/2/3 REFERENCE BOARD", fill=(180, 210, 240))

    out_path = SCRATCH_DIR / "rail_chest_persp_v2_audit.png"
    sheet.save(out_path)
    print(f"Saved perspective v2 audit sheet -> {out_path}")


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    P, W, D = solve_pinhole_camera()
    pool, pool_meta = build_platform_pool(P, W, D)
    layers, meta = build_trunk_layers(P, W, D)
    props, pmeta = build_ticket_props()
    meta["props"] = pmeta
    meta["pool"] = pool_meta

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
        arr = np.array(im)
        r, g, b, a = arr[:, :, 0].astype(int), arr[:, :, 1].astype(int), arr[:, :, 2].astype(int), arr[:, :, 3]
        bright_green = int(((a > 40) & (g > 160) & (g - r > 55) & (g - b > 55)).sum())
        print(f"  {name:28s} {im.width:4d}x{im.height:<4d}  {sz/1024:6.1f} KiB  green_leaks={bright_green}")

    print(f"Total runtime PNG size: {total_bytes/1024/1024:.2f} MiB ({len(all_out)} textures)")
    meta_path = SRC_DIR / "rail_chest_layout.json"
    meta_path.write_text(json.dumps(meta, indent=2), encoding="utf-8")
    print(f"Saved layout metadata -> {meta_path}")
    print(json.dumps(meta["points_out"], indent=2))
    print("Pool meta:", json.dumps(meta["pool"]))

    build_audit_sheet(pool, layers, props, meta)


if __name__ == "__main__":
    main()
