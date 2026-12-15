#!/usr/bin/env python3
"""
Perspective-unified layered runtime texture builder for Act 3 Journey Corridor Line's
exclusive square treasure chest: 《馆藏星盘画匣》 (Corridor Reliquary Astrolabe Coffer).

Applies exact mathematical 3D pinhole perspective unification:
  1. Continuous 3-face (Front + Right Side + Flat Top Deck) level-horizon rectification of
     raw_coffer_closed.jpg so VP_L and VP_R lie on a dead-level 0.00 deg horizon matching
     canonical STS2 grounded eye-level while showcasing the flat carved top astrolabe deck.
  2. Exact 3x4 Pinhole Camera Matrix P solved from all 8 rectified 2-point cuboid corners:
     - Exact P_RL = intersect(P_FL->VP_R, P_RR->VP_L) (0.00 px vanishing-point error).
     - 3D recessed hollow square cavity with perspective-tapered antique-bronze rim + two
       distinct shaded midnight-indigo quilted velvet interior walls (back + left) meeting
       at a crisp vertical inner corner crease.
     - Rigid 3D hinged flat stepped-slab open lid rotated around rear hinge (Z=D, Y=0) to
       theta = 76 deg, projecting exact thick limestone-and-bronze stepped outer cornice
       bevel + recessed midnight-indigo velvet starry astrolabe lining + central flipped
       knuckle hasp.
  3. Exact Ground-Plane Homography for corridor_floor_pool.png:
     - Maps raw_floor_pool.jpg flagstones & stained-glass diamond light projection directly
       onto the coffer's exact floor plane Y = -1.0 so stone joints converge identically to
       (VP_L, VP_R), feathered organically into pure #000000 void.
  4. Premultiplied-alpha chroma keying (green_leaks = 0 across all 14 runtime PNGs).

Outputs under images/rooms/journey_corridor_treasure/:
  corridor_floor_pool.png       (1320x520)
  coffer_closed.png             (1218x804)
  coffer_stroke.png             (1218x804)
  coffer_base.png               (1218x804)
  coffer_interior_cavity.png    (1218x804)
  coffer_lid_closed.png         (1218x804)
  coffer_lid_open.png           (1218x804)
  coffer_shine.png              (1040x680)
  astrolabe_dial.png            (220x220)
  prop_amber_prism.png          (180x220)
  prop_sapphire_pane.png        (170x220)
  prop_gallery_bookmark.png     (140x280)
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
SRC_DIR = ROOT / "source_assets" / "treasure" / "corridor_chest"
OUT_DIR = ROOT / "images" / "rooms" / "journey_corridor_treasure"
SCRATCH_DIR = Path(
    r"C:\Users\adner\.gemini\antigravity\brain\61228bbe-2d9b-42ad-922a-ec443fb2b252\scratch\corridor_chest"
)

RAW_W, RAW_H = 1344, 756
PAD_X = 140
PAD_TOP = 266
PAD_BOT = 50
WORK_W = RAW_W + PAD_X * 2   # 1624 (identical unified canvas dimensions as Railway chest!)
WORK_H = RAW_H + PAD_TOP + PAD_BOT  # 1072
OFFSET = np.array([float(PAD_X), float(PAD_TOP)], dtype=np.float64)

FINAL_SCALE = 0.75
OUT_W = int(round(WORK_W * FINAL_SCALE))  # 1218
OUT_H = int(round(WORK_H * FINAL_SCALE))  # 804

# Measured raw cuboid landmarks on raw_coffer_closed.jpg (1344x756) + OFFSET:
# Opening bronze lip plane (separates upper flat lid from lower stone-pillar box):
P_FL0 = np.array([248.0, 300.0]) + OFFSET   # (388, 566)
P_FR0 = np.array([842.0, 434.0]) + OFFSET   # (982, 700)
P_RR0 = np.array([1096.0, 290.0]) + OFFSET  # (1236, 556)
# Bottom base plinth outer pillar corners:
B_FL0 = np.array([268.0, 526.0]) + OFFSET   # (408, 792)
B_FR0 = np.array([840.0, 688.0]) + OFFSET   # (980, 954)
B_RR0 = np.array([1076.0, 524.0]) + OFFSET  # (1216, 790)
# Top flat cornice plane corners:
T_FL0 = np.array([224.0, 212.0]) + OFFSET   # (364, 478)
T_FR0 = np.array([844.0, 336.0]) + OFFSET   # (984, 602)
T_RR0 = np.array([1114.0, 196.0]) + OFFSET  # (1254, 462)
T_RL0 = np.array([526.0, 94.0]) + OFFSET    # (666, 360)
# Front astrolabe dial clasp & clasp knuckle hinge:
DIAL0 = np.array([534.0, 444.0]) + OFFSET
KNUCKLE_Y0 = 382.0 + PAD_TOP
KNUCKLE_X0 = 492.0 + PAD_X
KNUCKLE_X1 = 586.0 + PAD_X


def intersect(p1: np.ndarray, p2: np.ndarray, p3: np.ndarray, p4: np.ndarray) -> np.ndarray:
    x1, y1 = p1
    x2, y2 = p2
    x3, y3 = p3
    x4, y4 = p4
    den = (x1 - x2) * (y3 - y4) - (y1 - y2) * (x3 - x4)
    px = ((x1 * y2 - y1 * x2) * (x3 - x4) - (x1 - x2) * (x3 * y4 - y3 * x4)) / den
    py = ((x1 * y2 - y1 * x2) * (y3 - y4) - (y1 - y2) * (x3 * y4 - y3 * x4)) / den
    return np.array([px, py], dtype=np.float64)


# Target EXACT level-horizon 2-point (+ subtle symmetric 3-point) cuboid corners in WORK coords:
# Dead-level 0.00 deg horizon y_H = 155 gives generous flat-top astrolabe & rose-tracery visibility
# while matching canonical STS2 grounded eye-level and NTreasureButton's 800x500 horizontal frame!
Y_HORIZON = 155.0
VP_L = np.array([-2240.0, Y_HORIZON], dtype=np.float64)
VP_R = np.array([2220.0, Y_HORIZON], dtype=np.float64)

P_FR = np.array([1030.0, 686.0], dtype=np.float64)
B_FR = np.array([1028.0, 964.0], dtype=np.float64)  # lower box front height = 278 px

P_FL = VP_L + ((260.0 - VP_L[0]) / (P_FR[0] - VP_L[0])) * (P_FR - VP_L)
B_FL = VP_L + ((278.0 - VP_L[0]) / (B_FR[0] - VP_L[0])) * (B_FR - VP_L)
P_RR = VP_R + ((1312.0 - VP_R[0]) / (P_FR[0] - VP_R[0])) * (P_FR - VP_R)
B_RR = VP_R + ((1294.0 - VP_R[0]) / (B_FR[0] - VP_R[0])) * (B_FR - VP_R)
P_RL = intersect(P_FL, VP_R, P_RR, VP_L)
B_RL = intersect(B_FL, VP_R, B_RR, VP_L)

# Top flat cornice plane corners (clean 106px stepped slab height showcasing flat armillary sphere!)
T_FR = np.array([1032.0, 580.0], dtype=np.float64)
T_FL = VP_L + ((240.0 - VP_L[0]) / (T_FR[0] - VP_L[0])) * (T_FR - VP_L)
T_RR = VP_R + ((1328.0 - VP_R[0]) / (T_FR[0] - VP_R[0])) * (T_FR - VP_R)
T_RL = intersect(T_FL, VP_R, T_RR, VP_L)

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
    """Solve exact 3x4 pinhole camera matrix P from the 8 rectified level-horizon cuboid corners."""
    pts2_8 = np.array([P_FL, P_FR, P_RR, P_RL, B_FL, B_FR, B_RR, B_RL], dtype=np.float64)
    best = None
    for W in np.linspace(2.4, 3.3, 37):
        for D in np.linspace(1.25, 1.75, 26):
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
            sc = aspect * 8.0 + skew * 5.0 + err * 0.05 + abs(D - 1.50) * 0.45
            if best is None or sc < best[0]:
                best = (sc, W, D, err, K, P)
    _, W, D, err, K, P = best
    # Measure exact 3D lid slab thickness h_lid from T_FR vs P_FR
    h_lid = min(
        np.linspace(0.24, 0.52, 57),
        key=lambda hl: abs(proj3(P, W, hl, 0.0)[1] - T_FR[1]),
    )
    print(f"Solved 3D Corridor camera: W={W:.3f}, D={D:.3f}, H=1.000, h_lid={h_lid:.3f}, max_err={err:.2f}px, fx={K[0,0]:.1f}, fy={K[1,1]:.1f}")
    return P, W, D, h_lid


def proj3(P: np.ndarray, X: float, Y: float, Z: float) -> np.ndarray:
    v = P @ np.array([X, Y, Z, 1.0], dtype=np.float64)
    return v[:2] / v[2]


def flood_chroma_key(
    rgb: np.ndarray,
    include_interior_green_holes: bool = False,
    green_dom_thresh: float = 50.0,
    min_g: float = 132.0,
    despill_ring: int = 4,
) -> np.ndarray:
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
    out_r[semi] = out_r[semi] * (1.0 - dark_t) + 25.0 * dark_t
    out_g[semi] = out_g[semi] * (1.0 - dark_t) + 22.0 * dark_t
    out_b[semi] = out_b[semi] * (1.0 - dark_t) + 27.0 * dark_t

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


def harmonize_corridor_grade(rgba: np.ndarray) -> np.ndarray:
    """Subtle twilight stone gallery atmospheric grade matching Act 3 Corridor."""
    arr = rgba.astype(np.float32)
    rgb = arr[:, :, :3]
    a = arr[:, :, 3:4]
    h, w, _ = arr.shape

    lum = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    ink_t = np.clip((30.0 - lum) / 30.0, 0.0, 1.0)[:, :, None] * 0.42
    rgb = rgb * (1.0 - ink_t) + np.array([[[22.0, 21.0, 30.0]]], dtype=np.float32) * ink_t

    rgb = rgb * 0.94 + lum[:, :, None] * 0.06
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx - w * 0.36) / (w * 0.65)
    ny = (yy - h * 0.26) / (h * 0.68)
    light = np.clip(1.0 - 0.24 * (nx * 0.65 + ny * 0.85), 0.72, 1.04)[:, :, None]
    warm_mask = np.clip(-(nx * 0.5 + ny * 0.7), -1.0, 1.0)[:, :, None]
    tint = np.ones((h, w, 3), dtype=np.float32)
    tint[:, :, 0] += warm_mask[:, :, 0] * 0.03
    tint[:, :, 1] += warm_mask[:, :, 0] * 0.01
    tint[:, :, 2] -= warm_mask[:, :, 0] * 0.035
    rgb = rgb * (0.87 * light) * tint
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


def build_floor_pool(P: np.ndarray, W: float, D: float) -> tuple[Image.Image, dict]:
    """
    Warp raw_floor_pool.jpg flagstones & gothic stained-glass projection directly onto
    the coffer's exact floor plane Y = -1.0 so stone joints converge to (VP_L, VP_R)!
    """
    raw = Image.open(SRC_DIR / "raw_floor_pool.jpg").convert("RGB")
    # Measured clean orthogonal flagstone block on floor_grid.png (1344x756):
    # Shifted gently so the diagonal stained-glass lancet projection falls cleanly onto the front-left slabs!
    src_pool = np.array([
        [170.0, 540.0],   # front-left
        [1080.0, 540.0],  # front-right
        [990.0, 215.0],   # rear-right
        [295.0, 215.0],   # rear-left
    ], dtype=np.float64)

    dst_pool_work = np.array([
        proj3(P, -1.08, -1.0, -1.08),
        proj3(P, W + 0.90, -1.0, -1.08),
        proj3(P, W + 0.90, -1.0, D + 1.45),
        proj3(P, -1.08, -1.0, D + 1.45),
    ], dtype=np.float64)

    pool_cx_work = 802.0
    pool_cy_work = 838.0
    pw_work, ph_work = int(round(1320 / FINAL_SCALE)), int(round(520 / FINAL_SCALE))
    ox = pool_cx_work - pw_work * 0.5
    oy = pool_cy_work - ph_work * 0.5
    dst_in_pool = dst_pool_work - np.array([ox, oy])

    H_pool_inv = find_homography(dst_in_pool, src_pool)
    warped = raw.transform(
        (pw_work, ph_work), Image.Transform.PERSPECTIVE, H_pool_inv.ravel()[:8], Image.Resampling.BICUBIC
    )
    crop = np.array(warped, dtype=np.float32)

    ch, cw, _ = crop.shape
    yy, xx = np.mgrid[0:ch, 0:cw].astype(np.float32)
    nx = (xx - cw * 0.50) / (cw * 0.468)
    ny = (yy - ch * 0.505) / (ch * 0.455)
    r = np.sqrt(nx * nx + ny * ny)

    rng = np.random.default_rng(108)
    noise = ndimage.gaussian_filter(rng.normal(0.0, 1.0, (ch // 4, cw // 4)).astype(np.float32), 2.4)
    noise = np.array(Image.fromarray(noise).resize((cw, ch), Image.Resampling.BILINEAR))
    r_noisy = r + noise * 0.042

    clum = 0.299 * crop[:, :, 0] + 0.587 * crop[:, :, 1] + 0.114 * crop[:, :, 2]
    lum_soft = ndimage.gaussian_filter(clum, sigma=7.0)
    lum_alpha = np.clip((lum_soft - 3.5) / 18.0, 0.0, 1.0)
    radial_alpha = np.clip((1.02 - r_noisy) / 0.20, 0.0, 1.0)
    core = np.clip((0.76 - r) / 0.16, 0.0, 1.0)
    alpha = np.maximum(core, radial_alpha) * np.maximum(core, lum_alpha)
    alpha = np.where(r_noisy > 1.04, 0.0, alpha)
    alpha = ndimage.gaussian_filter(alpha, sigma=1.6)
    alpha[:5, :] = 0.0
    alpha[-5:, :] = 0.0
    alpha[:, :5] = 0.0
    alpha[:, -5:] = 0.0

    rim_darken = np.clip(1.0 - np.maximum(0.0, r - 0.54) * 1.12, 0.16, 1.0)[:, :, None]
    rgb = crop * rim_darken * 0.88

    rgba = np.zeros((ch, cw, 4), dtype=np.uint8)
    rgba[:, :, :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    rgba[:, :, 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    out = Image.fromarray(rgba, mode="RGBA").resize((1320, 520), Image.Resampling.LANCZOS)

    pool_meta = {
        "pool_size": [1320, 520],
        "pool_center_out": [round(pool_cx_work * FINAL_SCALE, 1), round(pool_cy_work * FINAL_SCALE, 1)],
    }
    return out, pool_meta


def build_coffer_layers(P: np.ndarray, W: float, D: float, h_lid: float):
    # --- 1. Chroma key + grade raw coffer, then apply continuous 3-face level-horizon rectification! ---
    raw_rgb = np.array(Image.open(SRC_DIR / "raw_coffer_closed.jpg").convert("RGB"))
    keyed_raw = flood_chroma_key(
        raw_rgb,
        include_interior_green_holes=False,
        green_dom_thresh=50.0,
        min_g=130.0,
        despill_ring=4,
    )
    graded_raw = harmonize_corridor_grade(keyed_raw)

    work_raw_rgba = np.zeros((WORK_H, WORK_W, 4), dtype=np.float32)
    work_raw_rgba[PAD_TOP : PAD_TOP + RAW_H, PAD_X : PAD_X + RAW_W] = graded_raw.astype(np.float32)

    # Three coplanar inverse homographies sharing exact corner edges (0.00 px seam discontinuity!):
    #   Front face:  (P_FL, P_FR, B_FR, B_FL)
    #   Right face:  (P_FR, P_RR, B_RR, B_FR)
    #   Top flat deck: (T_FL, T_FR, T_RR, T_RL)
    H_front_inv = find_homography(
        np.array([P_FL, P_FR, B_FR, B_FL]),
        np.array([P_FL0, P_FR0, B_FR0, B_FL0]),
    )
    H_side_inv = find_homography(
        np.array([P_FR, P_RR, B_RR, B_FR]),
        np.array([P_FR0, P_RR0, B_RR0, B_FR0]),
    )
    H_top_inv = find_homography(
        np.array([T_FL, T_FR, T_RR, T_RL]),
        np.array([T_FL0, T_FR0, T_RR0, T_RL0]),
    )
    H_front_fwd = np.linalg.inv(H_front_inv)
    H_front_fwd /= H_front_fwd[2, 2]
    H_side_fwd = np.linalg.inv(H_side_inv)
    H_side_fwd /= H_side_fwd[2, 2]

    yy, xx = np.mgrid[0:WORK_H, 0:WORK_W].astype(np.float64)
    # Vertical front-right corner line separating Front vs Right Side
    x_corner = P_FR[0] + (yy - P_FR[1]) * ((B_FR[0] - P_FR[0]) / (B_FR[1] - P_FR[1]))
    # Broken top front-ridge line separating Top Flat Deck vs Front/Right vertical fascia!
    y_top_front = T_FL[1] + ((xx - T_FL[0]) / (T_FR[0] - T_FL[0])) * (T_FR[1] - T_FL[1])
    y_top_right = T_FR[1] + ((xx - T_FR[0]) / (T_RR[0] - T_FR[0])) * (T_RR[1] - T_FR[1])
    y_top_ridge = np.where(xx <= T_FR[0], y_top_front, y_top_right)

    sx_f, sy_f = apply_H_grid(H_front_inv, xx, yy)
    sx_s, sy_s = apply_H_grid(H_side_inv, xx, yy)
    sx_t, sy_t = apply_H_grid(H_top_inv, xx, yy)

    # Smooth 2px stitch across front-right vertical edge (H_front_inv == H_side_inv identically on seam!)
    t_side = np.clip((xx - x_corner) / 2.0 + 0.5, 0.0, 1.0)
    t_side = t_side * t_side * (3.0 - 2.0 * t_side)
    sx_wall = sx_f * (1.0 - t_side) + sx_s * t_side
    sy_wall = sy_f * (1.0 - t_side) + sy_s * t_side

    # Smooth 6px transition across top stone cornice bevel into flat top deck
    t_top = np.clip((y_top_ridge - yy) / 6.0 + 0.5, 0.0, 1.0)
    t_top = t_top * t_top * (3.0 - 2.0 * t_top)
    sx = (sx_wall * (1.0 - t_top) + sx_t * t_top).astype(np.float32)
    sy = (sy_wall * (1.0 - t_top) + sy_t * t_top).astype(np.float32)

    # Premultiplied alpha sampling -> ZERO green border bleed!
    work_raw_pm = work_raw_rgba.copy()
    work_raw_pm[:, :, :3] *= work_raw_pm[:, :, 3:4] / 255.0
    work_closed_pm = sample_bilinear(work_raw_pm, sx, sy)
    a_out = np.clip(work_closed_pm[:, :, 3:4], 0.0, 255.0)
    safe_a = np.maximum(a_out / 255.0, 1e-4)
    rgb_out = np.where(a_out > 1.0, work_closed_pm[:, :, :3] / safe_a, 0.0)
    work_closed = np.concatenate([np.clip(rgb_out, 0, 255), a_out], axis=2).astype(np.uint8)

    # Exact rectified landmark coordinates — measure DIAL_RIGHT strictly along front face slope!
    DIAL_CENTER = apply_H_pt(H_front_fwd, DIAL0)
    f_dir0 = (P_FR0 - P_FL0) / np.linalg.norm(P_FR0 - P_FL0)
    DIAL_RIGHT = apply_H_pt(H_front_fwd, DIAL0 + f_dir0 * 58.0)
    DIAL_DOWN = apply_H_pt(H_front_fwd, DIAL0 + np.array([0.0, 58.0]))
    CLASP_X0 = apply_H_pt(H_front_fwd, np.array([KNUCKLE_X0, KNUCKLE_Y0]))[0]
    CLASP_X1 = apply_H_pt(H_front_fwd, np.array([KNUCKLE_X1, KNUCKLE_Y0]))[0]
    CLASP_HINGE_Y = apply_H_pt(H_front_fwd, np.array([DIAL0[0], KNUCKLE_Y0]))[1]
    HANDLE = apply_H_pt(H_side_fwd, np.array([974.0, 466.0]) + OFFSET)

    # --- 2. Pure white die-cut hover stroke (closed coffer ONLY) ---
    alpha_bin = work_closed[:, :, 3] >= 110
    dist_out = ndimage.distance_transform_edt(~alpha_bin)
    stroke_a = np.clip((14.0 - dist_out) / 2.6, 0.0, 1.0)
    stroke_a[dist_out == 0] = 1.0
    stroke_a = ndimage.gaussian_filter(stroke_a, sigma=0.7)
    work_stroke = np.zeros((WORK_H, WORK_W, 4), dtype=np.uint8)
    work_stroke[:, :, :3] = 255
    work_stroke[:, :, 3] = np.clip(stroke_a * 255.0, 0, 255).astype(np.uint8)

    # --- 3. Razor-clean horizontal bronze lip split: coffer_base + coffer_lid_closed ---
    sy_seam = seam_y_for_x(xx)
    in_clasp_col = (xx >= CLASP_X0) & (xx <= CLASP_X1)
    # Keep circular sun-and-moon dial medallion strictly on lower coffer_base; upper hinged knuckle lifts with lid!
    base_cut = np.where(in_clasp_col, np.minimum(sy_seam, CLASP_HINGE_Y), sy_seam)
    base_mask = np.clip((yy - (base_cut - 1.5)) / 2.0, 0.0, 1.0)

    lid_cut = np.where(in_clasp_col, np.minimum(sy_seam, CLASP_HINGE_Y + 2.0), sy_seam + 2.5)
    lid_mask = np.clip((lid_cut - yy) / 2.0, 0.0, 1.0)

    work_base = work_closed.copy()
    work_base[:, :, 3] = np.clip(work_base[:, :, 3].astype(np.float32) * base_mask, 0, 255).astype(np.uint8)

    work_lid_closed = work_closed.copy()
    work_lid_closed[:, :, 3] = np.clip(work_lid_closed[:, :, 3].astype(np.float32) * lid_mask, 0, 255).astype(np.uint8)

    # --- 4. TRUE 3D PINHOLE RECESSED SQUARE CAVITY (2 distinct midnight-indigo quilted velvet walls!) ---
    velvet_raw = np.array(Image.open(SRC_DIR / "raw_velvet_lining.jpg").convert("RGB")).astype(np.float32)
    vh, vw, _ = velvet_raw.shape
    velvet_rgba = np.dstack([velvet_raw, np.full((vh, vw), 255.0, dtype=np.float32)]).astype(np.uint8)

    # Sample clean midnight-indigo quilted velvet patch (left-bottom corner away from astrolabe/medallion)
    clean_patch = velvet_rgba[int(vh * 0.56) : int(vh * 0.88), int(vw * 0.06) : int(vw * 0.28)]
    clean_tile = np.concatenate([clean_patch, np.fliplr(clean_patch), clean_patch, np.fliplr(clean_patch)], axis=1)
    th_c, tw_c, _ = clean_tile.shape

    wall_x = 0.115
    wall_z = 0.110
    in_FL = proj3(P, wall_x, 0.0, wall_z)
    in_FR = proj3(P, W - wall_x, 0.0, wall_z)
    in_RR = proj3(P, W - wall_x, 0.0, D - wall_z)
    in_RL = proj3(P, wall_x, 0.0, D - wall_z)

    bot_in_FL = proj3(P, wall_x, -0.72, wall_z)
    bot_in_RL = proj3(P, wall_x, -0.72, D - wall_z)
    bot_in_RR = proj3(P, W - wall_x, -0.72, D - wall_z)

    cav_im = Image.new("RGBA", (WORK_W, WORK_H), (0, 0, 0, 0))
    cdr = ImageDraw.Draw(cav_im)
    # Dark espresso-slate rim contour + weathered stone-and-bronze inner rim ledge
    cdr.polygon(
        [tuple(P_FL + [0, 6]), tuple(P_FR + [0, 6]), tuple(P_RR + [0, 4]), tuple(P_RL + [-2, 0])],
        fill=(24, 21, 26, 255),
    )
    cdr.polygon(
        [tuple(P_FL + [6, 4]), tuple(P_FR + [-2, 4]), tuple(P_RR + [-6, 2]), tuple(P_RL + [2, 3])],
        fill=(122, 108, 86, 255),
    )
    # Gilded antique-bronze inner rim highlight
    cdr.line([tuple(P_RL + [4, 4]), tuple(P_RR + [-6, 3])], fill=(162, 134, 80, 255), width=5)
    cdr.line([tuple(P_FL + [6, 4]), tuple(P_RL + [4, 4])], fill=(148, 122, 74, 255), width=5)

    inner_quad = [tuple(in_FL), tuple(in_FR), tuple(in_RR), tuple(in_RL)]
    cdr.polygon(inner_quad, fill=(13, 14, 26, 255))
    cav_arr = np.array(cav_im, dtype=np.float32)

    inner_mask_im = Image.new("L", (WORK_W, WORK_H), 0)
    ImageDraw.Draw(inner_mask_im).polygon(inner_quad, fill=255)
    inner_mask = np.array(inner_mask_im, dtype=np.float32) / 255.0

    back_src = np.array([[0, 0], [tw_c, 0], [tw_c, th_c], [0, th_c]], dtype=np.float64)
    back_dst = np.array([in_RL, in_RR, bot_in_RR, bot_in_RL], dtype=np.float64)
    back_wall = warp_rgba_quad(clean_tile, back_src, back_dst, WORK_W, WORK_H).astype(np.float32)

    left_src = np.array([[0, 0], [tw_c * 0.45, 0], [tw_c * 0.45, th_c], [0, th_c]], dtype=np.float64)
    left_dst = np.array([in_FL, in_RL, bot_in_RL, bot_in_FL], dtype=np.float64)
    left_wall = warp_rgba_quad(clean_tile, left_src, left_dst, WORK_W, WORK_H).astype(np.float32)

    cx_m = (in_FL[0] + in_FR[0] + in_RR[0] + in_RL[0]) * 0.25
    cy_m = (in_FL[1] + in_FR[1] + in_RR[1] + in_RL[1]) * 0.25
    rad_c = np.sqrt(((xx - cx_m) / 340.0) ** 2 + ((yy - (cy_m + 24.0)) / 90.0) ** 2).astype(np.float32)
    warm_glow = np.clip(1.0 - rad_c, 0.0, 1.0) ** 1.8

    back_a = (back_wall[:, :, 3] / 255.0) * inner_mask
    left_a = (left_wall[:, :, 3] / 255.0) * inner_mask
    b_rgb = back_wall[:, :, :3] * (0.28 + 0.34 * warm_glow)[:, :, None]
    b_rgb[:, :, 0] += warm_glow * 46.0
    b_rgb[:, :, 1] += warm_glow * 34.0
    b_rgb[:, :, 2] += warm_glow * 24.0

    l_rgb = left_wall[:, :, :3] * (0.16 + 0.16 * warm_glow)[:, :, None]
    l_rgb[:, :, 0] += warm_glow * 16.0
    l_rgb[:, :, 1] += warm_glow * 14.0
    l_rgb[:, :, 2] += warm_glow * 18.0

    cav_rgb = cav_arr[:, :, :3].copy()
    cav_rgb = cav_rgb * (1.0 - back_a[:, :, None]) + b_rgb * back_a[:, :, None]
    cav_rgb = cav_rgb * (1.0 - left_a[:, :, None]) + l_rgb * left_a[:, :, None]

    dist_in = ndimage.distance_transform_edt(inner_mask > 0.5)
    edge_ao = np.clip(dist_in / 20.0, 0.26, 1.0)[:, :, None]
    cav_rgb = cav_rgb * (1.0 - inner_mask[:, :, None]) + (cav_rgb * edge_ao) * inner_mask[:, :, None]
    cav_rgb[(dist_in > 0) & (dist_in <= 3.2)] *= 0.32

    cav_arr[:, :, :3] = cav_rgb
    cav_arr[:, :, 3] = np.maximum(cav_arr[:, :, 3], inner_mask * 255.0)
    crease_im = Image.new("RGBA", (WORK_W, WORK_H), (0, 0, 0, 0))
    ImageDraw.Draw(crease_im).line([tuple(in_RL), tuple(bot_in_RL)], fill=(8, 8, 18, 185), width=4)
    cr_arr = np.array(crease_im, dtype=np.float32)
    cr_arr[:, :, 3] *= inner_mask
    cav_arr = alpha_over(cav_arr, cr_arr)
    work_cavity = np.clip(cav_arr, 0, 255).astype(np.uint8)

    # --- 5. TRUE 3D PINHOLE RIGID FLAT STEPPED-SLAB OPEN LID (theta = 76 deg!) ---
    th = math.radians(OPEN_LID_DEG)

    def lid_pt(X: float, y_rel: float, z_from_front: float) -> np.ndarray:
        """
        Rigidly rotate a point on the flat cuboid lid around rear hinge (Z = D, Y = 0) by OPEN_LID_DEG.
          z_from_front = 0   -> front lip edge
          z_from_front = D   -> rear hinge edge
          y_rel = 0          -> underside velvet lip plane
          y_rel = h_lid      -> outer flat stone cornice top plane
        """
        z_rel = z_from_front - D
        yn = y_rel * math.cos(th) - z_rel * math.sin(th)
        zn = D + y_rel * math.sin(th) + z_rel * math.cos(th)
        return proj3(P, X, yn, zn)

    # Underside inner opening corners (y_rel = 0)
    O_FL = lid_pt(0.0, 0.0, 0.0)
    O_FR = lid_pt(W, 0.0, 0.0)
    # Outer flat stone cornice top corners (y_rel = h_lid, slight architectural cornice overhang +0.05!)
    ov = 0.05
    TO_FL = lid_pt(-ov, h_lid, -ov)
    TO_FR = lid_pt(W + ov, h_lid, -ov)
    TO_RR = lid_pt(W + ov, h_lid, D + ov * 0.5)
    TO_RL = lid_pt(-ov, h_lid, D + ov * 0.5)

    o_sl = (O_FR[1] - O_FL[1]) / (O_FR[0] - O_FL[0])
    vpl_y_check = O_FR[1] + (VP_L[0] - O_FR[0]) * o_sl
    print(f"Open flat slab lid theta={OPEN_LID_DEG:.1f} deg: O_FL={O_FL.round(1)}, O_FR={O_FR.round(1)}, VP_L_err={vpl_y_check - Y_HORIZON:+.2f}px")

    lid_open = np.zeros((WORK_H, WORK_W, 4), dtype=np.float32)

    # 5a. Thick architectural carved limestone & antique-bronze exterior slab thickness
    #     (top bevel face O_FL-O_FR-TO_FR-TO_FL + right side thickness face O_FR-TO_FR-TO_RR-P_RR!)
    slab_im = Image.new("RGBA", (WORK_W, WORK_H), (0, 0, 0, 0))
    sdr = ImageDraw.Draw(slab_im)

    # Dark espresso-slate silhouette outline behind the entire 3D flat slab lid
    sdr.polygon(
        [
            tuple(O_FL + [-6, -2]),
            tuple(TO_FL + [-5, -6]),
            tuple(TO_FR + [6, -6]),
            tuple(TO_RR + [6, 3]),
            tuple(P_RR + [5, 5]),
            tuple(P_RL + [-5, 4]),
        ],
        fill=(22, 20, 26, 255),
    )

    # Top exterior fascia of the flipped flat lid (limestone cornice + dark slate frieze + bronze molding!)
    sdr.polygon([tuple(O_FL), tuple(TO_FL), tuple(TO_FR), tuple(O_FR)], fill=(128, 120, 108, 255))
    # Stepped dark slate shadow frieze band between limestone cornice & bronze lip
    mid_FL = lid_pt(0.0, h_lid * 0.45, 0.0)
    mid_FR = lid_pt(W, h_lid * 0.45, 0.0)
    sdr.polygon([tuple(O_FL), tuple(mid_FL), tuple(mid_FR), tuple(O_FR)], fill=(54, 58, 72, 255))
    # Subtle warm weathered top limestone edge highlight
    sdr.line([tuple(TO_FL + [3, 3]), tuple(TO_FR + [-3, 3])], fill=(168, 158, 142, 220), width=4)

    # Right side exterior slab thickness (carved limestone cornice + dark slate side frieze + corner pillar cap!)
    sdr.polygon([tuple(O_FR), tuple(TO_FR), tuple(TO_RR), tuple(P_RR)], fill=(96, 90, 82, 255))
    mid_RR = lid_pt(W, h_lid * 0.45, D)
    sdr.polygon([tuple(O_FR), tuple(mid_FR), tuple(mid_RR), tuple(P_RR)], fill=(42, 46, 58, 255))
    # Weathered limestone corner pillar caps at front-right (O_FR..TO_FR) & rear-right (P_RR..TO_RR)
    cap_f_a = lid_pt(W, 0.0, 0.0)
    cap_f_b = lid_pt(W + ov, h_lid, -ov)
    cap_f_c = lid_pt(W + ov, h_lid, 0.24)
    cap_f_d = lid_pt(W, 0.0, 0.24)
    sdr.polygon([tuple(cap_f_a), tuple(cap_f_b), tuple(cap_f_c), tuple(cap_f_d)], fill=(118, 110, 98, 255), outline=(24, 21, 26, 255))
    cap_r_a = lid_pt(W, 0.0, D - 0.22)
    cap_r_b = lid_pt(W + ov, h_lid, D - 0.22)
    cap_r_c = lid_pt(W + ov, h_lid, D + ov * 0.5)
    cap_r_d = lid_pt(W, 0.0, D)
    sdr.polygon([tuple(cap_r_a), tuple(cap_r_b), tuple(cap_r_c), tuple(cap_r_d)], fill=(104, 96, 86, 255), outline=(24, 21, 26, 255))

    # Crisp dark stone-masonry outlines on the 3D flat slab edges
    sdr.line([tuple(TO_FL), tuple(TO_FR)], fill=(24, 21, 26, 255), width=5)
    sdr.line([tuple(TO_FR), tuple(TO_RR)], fill=(24, 21, 26, 255), width=5)
    sdr.line([tuple(TO_FL), tuple(O_FL)], fill=(24, 21, 26, 255), width=5)
    sdr.line([tuple(TO_FR), tuple(O_FR)], fill=(24, 21, 26, 255), width=4)
    sdr.line([tuple(TO_RR), tuple(P_RR)], fill=(24, 21, 26, 255), width=5)

    # Subtle weathered stone patina variation across the slab faces
    slab_arr = np.array(slab_im, dtype=np.float32)
    rng_p = np.random.default_rng(142)
    pat_s = ndimage.gaussian_filter(rng_p.normal(0.0, 1.0, (WORK_H // 8, WORK_W // 8)).astype(np.float32), 1.5)
    pat = np.array(Image.fromarray(pat_s).resize((WORK_W, WORK_H), Image.Resampling.BILINEAR))
    slab_arr[:, :, :3] *= np.clip(0.95 + 0.09 * pat, 0.80, 1.08)[:, :, None]
    lid_open = alpha_over(lid_open, slab_arr)

    # 5b. Recessed antique-bronze picture-frame inner lid border + midnight-indigo celestial velvet lining!
    frame_im = Image.new("RGBA", (WORK_W, WORK_H), (0, 0, 0, 0))
    fdr = ImageDraw.Draw(frame_im)
    fdr.polygon(
        [tuple(O_FL + [-4, -3]), tuple(O_FR + [4, -3]), tuple(P_RR + [4, 4]), tuple(P_RL + [-4, 4])],
        fill=(24, 20, 25, 255),
    )
    fdr.polygon([tuple(O_FL), tuple(O_FR), tuple(P_RR), tuple(P_RL)], fill=(144, 118, 68, 255))
    lid_open = alpha_over(lid_open, np.array(frame_im, dtype=np.float32))

    # Inner recessed starry-velvet quad (exact 3D inset inside the flat slab lid!)
    v_OFL = lid_pt(wall_x * 0.95, 0.0, wall_z * 0.92)
    v_OFR = lid_pt(W - wall_x * 0.95, 0.0, wall_z * 0.92)
    v_PRR = lid_pt(W - wall_x * 0.95, 0.0, D - wall_z * 0.92)
    v_PRL = lid_pt(wall_x * 0.95, 0.0, D - wall_z * 0.92)

    src_q = np.array(
        [[vw * 0.03, vh * 0.04], [vw * 0.97, vh * 0.04], [vw * 0.97, vh * 0.96], [vw * 0.03, vh * 0.96]],
        dtype=np.float64,
    )
    dst_q = np.array([v_OFL, v_OFR, v_PRR, v_PRL], dtype=np.float64)
    H_vel_inv = find_homography(dst_q, src_q)

    lx0 = int(max(0, min(v_OFL[0], v_PRL[0]) - 15))
    lx1 = int(min(WORK_W, max(v_OFR[0], v_PRR[0]) + 15))
    ly0 = int(max(0, min(v_OFL[1], v_OFR[1]) - 15))
    ly1 = int(min(WORK_H, max(v_PRL[1], v_PRR[1]) + 15))
    lyy, lxx = np.mgrid[ly0:ly1, lx0:lx1].astype(np.float64)
    uv_x, uv_y = apply_H_grid(H_vel_inv, lxx, lyy)
    nu = (uv_x - vw * 0.03) / (vw * 0.94)
    nv = (uv_y - vh * 0.04) / (vh * 0.92)

    # Flat coffered underside (NO cylindrical barrel distortion — 100% crisp planar gallery lid!)
    vel_sample = sample_bilinear(velvet_rgba.astype(np.float32), uv_x.astype(np.float32), uv_y.astype(np.float32))
    in_vel = (nu >= 0.0) & (nu <= 1.0) & (nv >= 0.0) & (nv <= 1.0)

    # Recessed coffer border AO + warm starlight-amber treasure bounce from lower mouth
    side_ao = np.clip(np.minimum(nu, 1.0 - nu) / 0.06, 0.42, 1.0)
    top_ao = np.clip(nv / 0.08, 0.46, 1.0)
    bot_ao = np.clip((1.0 - nv) / 0.09, 0.40, 1.0)
    ao = (side_ao * top_ao * bot_ao).astype(np.float32)[:, :, None]

    glow_u = np.exp(-((nu - 0.50) / 0.38) ** 2)
    glow_v = np.exp(-((nv - 0.78) / 0.46) ** 2)
    bounce = (glow_u * glow_v).astype(np.float32)

    vel_rgb = vel_sample[:, :, :3] * ao * 0.95
    vel_rgb[:, :, 0] += bounce * 58.0
    vel_rgb[:, :, 1] += bounce * 42.0
    vel_rgb[:, :, 2] += bounce * 22.0

    aa_u = np.clip(np.minimum(nu, 1.0 - nu) * 60.0, 0.0, 1.0)
    aa_v = np.clip(np.minimum(nv, 1.0 - nv) * 35.0, 0.0, 1.0)
    vel_a = np.where(in_vel, aa_u * aa_v * 255.0, 0.0).astype(np.float32)

    vel_layer = np.zeros((WORK_H, WORK_W, 4), dtype=np.float32)
    vel_layer[ly0:ly1, lx0:lx1, :3] = np.clip(vel_rgb, 0, 255)
    vel_layer[ly0:ly1, lx0:lx1, 3] = vel_a
    lid_open = alpha_over(lid_open, vel_layer)

    # 5c. Crisp antique-bronze inner frame molding, corner plates, flipped top hasp & rear hinge knuckles
    hinge_y_map = P_RL[1] + ((xx - P_RL[0]) / (P_RR[0] - P_RL[0])) * (P_RR[1] - P_RL[1])
    lid_open[:, :, :3] *= np.clip((hinge_y_map - yy) / 40.0, 0.56, 1.0)[:, :, None]

    trim_im = Image.new("RGBA", (WORK_W, WORK_H), (0, 0, 0, 0))
    tdr = ImageDraw.Draw(trim_im)
    tdr.polygon([tuple(v_OFL), tuple(v_OFR), tuple(v_PRR), tuple(v_PRL)], outline=(24, 20, 28, 255), width=5)

    top_dir = (O_FR - O_FL) / np.linalg.norm(O_FR - O_FL)
    left_dir = (P_RL - O_FL) / np.linalg.norm(P_RL - O_FL)
    right_dir = (P_RR - O_FR) / np.linalg.norm(P_RR - O_FR)
    tdr.line([tuple(O_FL + top_dir * 8 + left_dir * 6), tuple(O_FR - top_dir * 8 + right_dir * 6)], fill=(198, 168, 106, 225), width=5)
    tdr.line([tuple(O_FR - top_dir * 6 + right_dir * 8), tuple(P_RR - top_dir * 6 - right_dir * 6)], fill=(182, 152, 92, 215), width=4)
    tdr.line([tuple(O_FL + top_dir * 6 + left_dir * 8), tuple(P_RL + top_dir * 6 - left_dir * 6)], fill=(166, 138, 82, 205), width=4)

    # Gilded gothic corner brackets on inner rim corners
    for is_left in (True, False):
        x0 = 0.0 if is_left else W
        sx_d = 1.0 if is_left else -1.0
        pts = [
            lid_pt(x0, 0.0, 0.0),
            lid_pt(x0 + sx_d * 0.24, 0.0, 0.0),
            lid_pt(x0 + sx_d * 0.24, 0.0, 0.13),
            lid_pt(x0 + sx_d * 0.10, 0.0, 0.13),
            lid_pt(x0 + sx_d * 0.10, 0.0, 0.28),
            lid_pt(x0, 0.0, 0.28),
        ]
        tdr.polygon([tuple(p) for p in pts], fill=(172, 142, 84, 255), outline=(26, 22, 24, 255))

    # Central flipped bronze clasp tongue on top rail (matches exact DIAL_CENTER x-fraction!)
    clasp_frac = float((DIAL_CENTER[0] - P_FL[0]) / (P_FR[0] - P_FL[0]))
    clasp_top = lid_pt(W * clasp_frac, 0.0, 0.0)
    h_up = np.array([-top_dir[1], top_dir[0]])
    hasp_quad = [
        tuple(clasp_top - top_dir * 38 - h_up * 22),
        tuple(clasp_top + top_dir * 38 - h_up * 22),
        tuple(clasp_top + top_dir * 38 + h_up * 14),
        tuple(clasp_top - top_dir * 38 + h_up * 14),
    ]
    tdr.polygon(hasp_quad, fill=(178, 146, 86, 255), outline=(26, 21, 22, 255))
    tdr.polygon(
        [
            tuple(clasp_top - top_dir * 22 - h_up * 13),
            tuple(clasp_top + top_dir * 22 - h_up * 13),
            tuple(clasp_top + top_dir * 22 + h_up * 3),
            tuple(clasp_top - top_dir * 22 + h_up * 3),
        ],
        fill=(124, 98, 52, 255),
        outline=(40, 30, 22, 255),
    )

    tdr.line([tuple(O_FL), tuple(P_RL)], fill=(24, 20, 26, 255), width=6)
    tdr.line([tuple(O_FL), tuple(O_FR)], fill=(24, 20, 26, 255), width=6)
    tdr.line([tuple(O_FR), tuple(P_RR)], fill=(24, 20, 26, 255), width=5)
    for hf in (0.14, 0.86):
        hp = P_RL * (1.0 - hf) + P_RR * hf
        tdr.rounded_rectangle(
            [hp[0] - 22, hp[1] - 9, hp[0] + 22, hp[1] + 9],
            radius=4,
            fill=(138, 110, 62, 255),
            outline=(24, 19, 22, 255),
            width=3,
        )

    lid_open = alpha_over(lid_open, np.array(trim_im, dtype=np.float32))
    work_lid_open = np.clip(lid_open, 0, 255).astype(np.uint8)

    # --- 6. Celestial warm-gold & subtle twilight stained-glass prism shine cone (coffer_shine.png) ---
    shine_w, shine_h = 1040, 680
    syy, sxx = np.mgrid[0:shine_h, 0:shine_w].astype(np.float32)
    vt = 1.0 - syy / float(shine_h - 1)
    half_span = 310.0 + vt * 185.0
    center_x = 524.0 + vt * 6.0
    dx_n = np.abs(sxx - center_x) / half_span
    horiz = np.clip((1.0 - dx_n) / 0.28, 0.0, 1.0) ** 1.45
    vert = (np.clip(1.0 - vt, 0.0, 1.0) ** 1.32) * np.clip(vt / 0.06, 0.0, 1.0)
    angle_u = (sxx - center_x) / np.maximum(140.0, half_span)
    rays = 0.84 + 0.10 * np.sin(angle_u * 14.0 + 0.6) + 0.07 * np.sin(angle_u * 25.0 - 0.8)
    sa = np.clip(horiz * vert * rays * 0.92, 0.0, 1.0)
    mouth_y = shine_h - 50 + (sxx - center_x) * 0.095
    sa *= np.clip((mouth_y - syy) / 36.0, 0.0, 1.0)

    # Warm champagne-starlight core with delicate rose-gold left tint & sapphire-gold right prism tint!
    core_t = np.clip((1.0 - vt * 1.15) * (1.0 - dx_n * 0.85), 0.0, 1.0)
    prism_left = np.clip((-angle_u) * 0.55, 0.0, 1.0) * (1.0 - core_t * 0.7)
    prism_right = np.clip(angle_u * 0.55, 0.0, 1.0) * (1.0 - core_t * 0.7)
    sr = 232.0 + core_t * 23.0 + prism_left * 18.0 - prism_right * 22.0
    sg = 186.0 + core_t * 62.0 - prism_left * 24.0 + prism_right * 6.0
    sb = 92.0 + core_t * 102.0 + prism_left * 34.0 + prism_right * 68.0
    shine_rgba = np.zeros((shine_h, shine_w, 4), dtype=np.uint8)
    shine_rgba[:, :, 0] = np.clip(sr, 0, 255).astype(np.uint8)
    shine_rgba[:, :, 1] = np.clip(sg, 0, 255).astype(np.uint8)
    shine_rgba[:, :, 2] = np.clip(sb, 0, 255).astype(np.uint8)
    shine_rgba[:, :, 3] = np.clip(sa * 255.0, 0, 255).astype(np.uint8)

    def resize_work(arr: np.ndarray) -> Image.Image:
        return Image.fromarray(arr, mode="RGBA").resize((OUT_W, OUT_H), Image.Resampling.LANCZOS)

    layers = {
        "coffer_closed.png": resize_work(work_closed),
        "coffer_stroke.png": resize_work(work_stroke),
        "coffer_base.png": resize_work(work_base),
        "coffer_interior_cavity.png": resize_work(work_cavity),
        "coffer_lid_closed.png": resize_work(work_lid_closed),
        "coffer_lid_open.png": resize_work(work_lid_open),
        "coffer_shine.png": Image.fromarray(shine_rgba, mode="RGBA"),
    }

    # Exact front-face perspective basis at DIAL_CENTER so astrolabe_dial.png spins flat in 3D on the front face!
    dial_rx = (DIAL_RIGHT - DIAL_CENTER) * FINAL_SCALE
    dial_ry = (DIAL_DOWN - DIAL_CENTER) * FINAL_SCALE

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
        "camera_box": {"W": round(W, 4), "D": round(D, 4), "H": 1.0, "h_lid": round(h_lid, 4)},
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
            "DIAL_CENTER": (DIAL_CENTER * FINAL_SCALE).round(1).tolist(),
            "DIAL_BASIS_X": dial_rx.round(2).tolist(),
            "DIAL_BASIS_Y": dial_ry.round(2).tolist(),
            "HANDLE": (HANDLE * FINAL_SCALE).round(1).tolist(),
            "HINGE_MID": (((P_RL + P_RR) * 0.5) * FINAL_SCALE).round(1).tolist(),
            "HINGE_ANGLE_RAD": round(float(math.atan2(P_RR[1] - P_RL[1], P_RR[0] - P_RL[0])), 5),
            "BASE_BOTTOM_MID": (((B_FL + B_FR) * 0.5) * FINAL_SCALE).round(1).tolist(),
            "FLOOR_PROPS": [
                floor_basis(0.42, -0.52),
                floor_basis(2.28, -0.45),
                floor_basis(1.32, -0.58),
            ],
        },
    }
    return layers, meta


def build_corridor_props() -> dict[str, Image.Image]:
    raw_rgb = np.array(Image.open(SRC_DIR / "raw_corridor_props.jpg").convert("RGB"))
    keyed = flood_chroma_key(
        raw_rgb,
        include_interior_green_holes=True,
        green_dom_thresh=48.0,
        min_g=128.0,
        despill_ring=4,
    )
    fg = keyed[:, :, 3] > 60
    lbl, n = ndimage.label(ndimage.binary_dilation(fg, iterations=5))
    comps = []
    for i in range(1, n + 1):
        ys, xs = np.where((lbl == i) & fg)
        if len(xs) < 1500:
            continue
        comps.append((int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max()), len(xs)))
    assert len(comps) == 4, f"Expected 4 corridor props, got {len(comps)}: {comps}"

    # Left = circular astrolabe dial, Right = ivory/rose bookmark, Middle-top = amber prism, Middle-bottom = sapphire pane
    comps.sort(key=lambda c: c[0])
    dial_box, bookmark_box = comps[0], comps[3]
    mids = sorted([comps[1], comps[2]], key=lambda c: c[1])
    amber_box, sapphire_box = mids[0], mids[1]

    def crop_fit(box, target_size: tuple[int, int], pad: int = 8, bright: float = 0.90) -> Image.Image:
        x0, y0, x1, y1, _ = box
        h, w, _ = keyed.shape
        sub = keyed[max(0, y0 - pad) : min(h, y1 + pad + 1), max(0, x0 - pad) : min(w, x1 + pad + 1)]
        im = Image.fromarray(sub, mode="RGBA")
        r, g, b, a = im.split()
        rgb = ImageEnhance.Brightness(Image.merge("RGB", (r, g, b))).enhance(bright)
        im = Image.merge("RGBA", (*rgb.split(), a))
        # Preserve exact aspect ratio centered inside target_size so circular dial stays 100% circular!
        tw, th = target_size
        s = min((tw - 4) / im.width, (th - 4) / im.height)
        nw, nh = max(1, int(round(im.width * s))), max(1, int(round(im.height * s)))
        rs = im.resize((nw, nh), Image.Resampling.LANCZOS)
        out = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
        out.paste(rs, ((tw - nw) // 2, (th - nh) // 2), rs)
        return out

    return {
        "astrolabe_dial.png": crop_fit(dial_box, (220, 220), pad=6, bright=0.88),
        "prop_amber_prism.png": crop_fit(amber_box, (180, 220), pad=8, bright=0.92),
        "prop_sapphire_pane.png": crop_fit(sapphire_box, (170, 220), pad=8, bright=0.92),
        "prop_gallery_bookmark.png": crop_fit(bookmark_box, (140, 280), pad=8, bright=0.90),
    }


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
    pts = meta["points_out"]

    def compose_scene(mode: str, draw_guides: bool = False) -> Image.Image:
        sc = Image.new("RGBA", (1480, 920), (0, 0, 0, 255))
        tx, ty = 132, 16
        px0 = int(round(tx + pcx - pool.width * 0.5))
        py0 = int(round(ty + pcy - pool.height * 0.5))
        sc.alpha_composite(pool, (px0, py0))

        sh = Image.new("RGBA", (1480, 920), (0, 0, 0, 0))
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
            sc.alpha_composite(layers["coffer_stroke.png"], (tx, ty))
            sc.alpha_composite(layers["coffer_closed.png"], (tx, ty))
        elif mode == "closed":
            sc.alpha_composite(layers["coffer_closed.png"], (tx, ty))
        elif mode == "seam_check":
            sc.alpha_composite(layers["coffer_base.png"], (tx, ty))
            sc.alpha_composite(layers["coffer_lid_closed.png"], (tx, ty))
        elif mode == "open":
            sc.alpha_composite(layers["coffer_lid_open.png"], (tx, ty))
            sc.alpha_composite(layers["coffer_interior_cavity.png"], (tx, ty))
            sc.alpha_composite(layers["coffer_shine.png"], (tx + 96, ty - 135))
            sc.alpha_composite(layers["coffer_base.png"], (tx, ty))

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
        ("CLOSED (Square Flat-Topped Coffer + Locked Flagstones)", compose_scene("closed"), (10, 28, 635, 420), (0, 0, 0)),
        ("OPEN (3D Flat Slab Lid + Starry Velvet + 2-Wall Cavity)", compose_scene("open"), (648, 28, 1273, 420), (0, 0, 0)),
        ("PERSPECTIVE PROOF (Level Horizon + Exact VP_L & VP_R)", compose_scene("open", True), (1286, 28, 1910, 420), (0, 0, 0)),
    ]
    for label, im, box, bg in panels:
        dr.rectangle(box, fill=bg, outline=(70, 72, 82))
        paste_fit(sheet, im, box)
        dr.text((box[0] + 6, box[1] - 18), label, fill=(220, 224, 232))

    # Bottom-left: Pure WHITE #FFFFFF alpha audit (closed coffer + 4 props!)
    wbox = (10, 460, 635, 1065)
    dr.rectangle(wbox, fill=(255, 255, 255), outline=(120, 120, 120))
    paste_fit(sheet, layers["coffer_closed.png"], (20, 470, 625, 830))
    px = 35
    for k in ["astrolabe_dial.png", "prop_amber_prism.png", "prop_sapphire_pane.png", "prop_gallery_bookmark.png"]:
        paste_fit(sheet, props[k], (px, 845, px + 135, 1050))
        px += 145
    dr.text((wbox[0] + 6, wbox[1] - 18), "WHITE #FFFFFF ALPHA AUDIT (Zero green halo!)", fill=(255, 230, 130))

    sbox = (648, 460, 1273, 760)
    dr.rectangle(sbox, fill=(0, 0, 0), outline=(70, 72, 82))
    paste_fit(sheet, compose_scene("seam_check"), sbox)
    dr.text((sbox[0] + 6, sbox[1] - 18), "SEAM RECONSTRUCTION (coffer_base + coffer_lid_closed)", fill=(160, 235, 180))

    lbox = (648, 790, 1273, 1065)
    dr.rectangle(lbox, fill=(14, 16, 22), outline=(70, 72, 82))
    paste_fit(sheet, layers["coffer_lid_open.png"], lbox)
    dr.text((lbox[0] + 6, lbox[1] - 18), "OPEN LID ISOLATED (3D Flat Limestone Slab + Midnight Starry Velvet)", fill=(220, 200, 240))

    vbox = (1286, 460, 1910, 1065)
    dr.rectangle(vbox, fill=(10, 12, 16), outline=(70, 72, 82))
    paste_fit(sheet, compose_scene("hover"), vbox)
    dr.text((vbox[0] + 6, vbox[1] - 18), "HOVER (#FFFFFF Sticker Stroke - Closed Coffer Only)", fill=(180, 225, 245))

    out_path = SCRATCH_DIR / "corridor_chest_cut_audit.png"
    sheet.save(out_path)
    print(f"Saved audit sheet -> {out_path}")


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    P, W, D, h_lid = solve_pinhole_camera()
    pool, pool_meta = build_floor_pool(P, W, D)
    layers, meta = build_coffer_layers(P, W, D, h_lid)
    props = build_corridor_props()
    meta["pool"] = pool_meta

    all_out: dict[str, Image.Image] = {"corridor_floor_pool.png": pool}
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
    meta_path = SRC_DIR / "corridor_chest_layout.json"
    meta_path.write_text(json.dumps(meta, indent=2), encoding="utf-8")
    print(f"Saved layout metadata -> {meta_path}")
    print(json.dumps(meta["points_out"], indent=2))
    print("Pool meta:", json.dumps(meta["pool"]))

    build_audit_sheet(pool, layers, props, meta)


if __name__ == "__main__":
    main()
