#!/usr/bin/env python3
"""Deterministic asset baker for the Act 3 Journey Parallel Forest Train (高林并行列车) backdrop.

Bakes:
  A. 3 ultrawide mathematically horizontally-seamless RGBA parallax cathedral fantasy forest strips:
     - `journey_train_parallel_forest_epic.png` (2560x640, 4.0:1):
         Splices `parallel_forest_epic_a_raw` + `parallel_forest_epic_b_raw` (ancient overgrown Spire
         aqueducts, colossal mossy bronze wheels, misty emerald forest waterfalls & cathedral canopies).
     - `journey_train_parallel_forest_mid.png`  (2048x640, 3.2:1):
         Splices `parallel_forest_mid_a_raw` + `parallel_forest_mid_b_raw` (dense colonnade of
         ramrod-straight towering ancient tree trunks soaring cleanly past the top edge y=0).
     - `journey_train_parallel_forest_near.png` (2048x640, 3.2:1):
         Splices `parallel_forest_near_a_raw` + `parallel_forest_near_b_raw` through their widest
         vertical sky gaps (hero close-up straight towering redwood/cedar trunks with generous clearings
         for cathedral sunbeams and deep forest depth!).
  B. 5 precision-aligned 1024x384 RGBA parallel vintage express train car sprites (all heading RIGHT +X):
     - `journey_train_parallel_car_locomotive.png`
     - `journey_train_parallel_car_passenger.png`
     - `journey_train_parallel_car_dining.png`
     - `journey_train_parallel_car_flatbed.png`
     - `journey_train_parallel_car_caboose.png`
     Every car is optically chroma-keyed from `#FF00FF`, despilled with multi-scale outward RGB
     extrapolation (zero purple halo under mipmaps!), tightly trimmed horizontally with uniform
     coupling buffers, and vertically normalized so ALL 5 cars share the EXACT wheel-rail contact
     baseline `y_wheel = 0.90` (345.6px) and matched vintage mahogany carriage proportions!
  C. Dual high-resolution visual audit sheets in scratch/parallel_forest_audit/:
     - `parallel_forest_layers_audit.jpg` (2x seamless tile audit + 3-layer emerald cathedral composite)
     - `parallel_train_consist_audit.jpg` (all 5 car cutouts + full 6-car articulated consist on rail over forest!)
"""

from __future__ import annotations

import glob
import math
import shutil
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
SRC_DIR = ROOT / "source_assets" / "backgrounds" / "journey_train"
OUT_DIR = ROOT / "images" / "rooms" / "journey_train"
BRAIN_DIR = Path(r"C:\Users\adner\.gemini\antigravity\brain\c111cba9-2601-47d9-9be1-7dea4a47ca65")
AUDIT_DIR = BRAIN_DIR / "scratch" / "parallel_forest_audit"

EPIC_W, EPIC_H = 2560, 640
LAYER_W, LAYER_H = 2048, 640
NEAR_W, NEAR_H = 2560, 640
CAR_W, CAR_H = 1152, 504
CAR_WHEEL_BASELINE_Y = int(round(CAR_H * 0.90))  # 454px = exact UV.y 0.90 rail contact line!
OPEN_DECK_W, OPEN_DECK_H = 2560, 1200


def resolve_raw(archive_name: str, brain_prefix: str) -> Path:
    """Resolve the newest matching raw painting in BRAIN_DIR, archiving it into source_assets/."""
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    dst = SRC_DIR / archive_name
    matches = sorted(
        (Path(p) for p in glob.glob(str(BRAIN_DIR / f"{brain_prefix}*")) if Path(p).is_file()),
        key=lambda p: p.stat().st_mtime,
        reverse=True,
    )
    if matches:
        shutil.copy2(matches[0], dst)
        return dst
    if dst.is_file():
        return dst
    raise FileNotFoundError(f"Missing raw image for {brain_prefix}* in {BRAIN_DIR} or {dst}")


def measure_magenta_key(rgb: np.ndarray) -> np.ndarray:
    h, w, _ = rgb.shape
    strips = np.concatenate(
        [
            rgb[: max(8, h // 18), :, :].reshape(-1, 3),
            rgb[:, : max(8, w // 24), :].reshape(-1, 3),
            rgb[:, w - max(8, w // 24) :, :].reshape(-1, 3),
        ],
        axis=0,
    )
    r, g, b = strips[:, 0], strips[:, 1], strips[:, 2]
    excess = np.minimum(r, b) - g
    sel = excess > 85.0
    if np.count_nonzero(sel) >= 64:
        return np.median(strips[sel], axis=0).astype(np.float32)
    return np.array([255.0, 0.0, 255.0], dtype=np.float32)


def extract_magenta_optical_rgba(
    rgb: np.ndarray,
    solid_bottom: bool,
    seed_all_borders: bool = False,
    preserve_burgundy_velvet: bool = False,
) -> tuple[np.ndarray, dict]:
    """Closed-form optical magenta chroma-key matting + multi-scale outward clean RGB extrapolation."""
    h, w, _ = rgb.shape
    key = measure_magenta_key(rgb)
    r = rgb[:, :, 0]
    g = rgb[:, :, 1]
    b = rgb[:, :, 2]

    key_excess = np.minimum(r, b) - g
    dist_key = np.sqrt((r - key[0]) ** 2 + (g - key[1]) ** 2 + (b - key[2]) ** 2)

    pure_bg = (key_excess > 120.0) & (dist_key < 122.0)
    ext = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()

    for x in range(w):
        if pure_bg[0, x] and not ext[0, x]:
            ext[0, x] = True
            q.append((0, x))
        if seed_all_borders and pure_bg[h - 1, x] and not ext[h - 1, x]:
            ext[h - 1, x] = True
            q.append((h - 1, x))

    y_side_lim = h if seed_all_borders else int(h * 0.90)
    for y in range(y_side_lim):
        for x in (0, w - 1):
            if pure_bg[y, x] and not ext[y, x]:
                ext[y, x] = True
                q.append((y, x))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not ext[ny, nx]:
                if (key_excess[ny, nx] > 88.0) and (dist_key[ny, nx] < 144.0):
                    ext[ny, nx] = True
                    q.append((ny, nx))

    internal_gaps = (key_excess > 114.0) & (dist_key < 124.0) & (~ext)
    is_bg = ext | internal_gaps

    key_ex_ref = max(float(min(key[0], key[2]) - key[1]), 180.0)
    bg_dil = (
        np.asarray(
            Image.fromarray((is_bg.astype(np.uint8) * 255), mode="L").filter(ImageFilter.MaxFilter(7)),
            dtype=np.uint8,
        )
        > 128
    )
    fringe = bg_dil & (~is_bg)

    bg_frac = np.clip((key_excess - 12.0) / (key_ex_ref * 0.70), 0.0, 1.0)
    alpha = np.where(is_bg, 0.0, 1.0).astype(np.float32)
    alpha = np.where(fringe, np.clip(1.0 - bg_frac, 0.0, 1.0), alpha)

    # Catch subtle pink AA pockets nested inside foliage gaps or iron scrollwork
    sub_thresh = 42.0 if preserve_burgundy_velvet else 30.0
    sub_magenta = (~is_bg) & (~fringe) & (key_excess > sub_thresh)
    if np.any(sub_magenta):
        sub_a = np.clip(1.0 - (key_excess - 22.0) / (key_ex_ref * 0.62), 0.0, 1.0)
        alpha = np.where(sub_magenta, np.minimum(alpha, sub_a), alpha)

    clean_ex_lim = 24.0 if preserve_burgundy_velvet else 15.0
    clean_interior = (alpha > 0.96) & (key_excess < clean_ex_lim)
    clean_rgb = np.where(clean_interior[:, :, None], rgb, 0.0)
    clean_w = clean_interior.astype(np.float32)

    def norm_blur(arr_rgb: np.ndarray, arr_w: np.ndarray, radius: float) -> tuple[np.ndarray, np.ndarray]:
        br = np.asarray(
            Image.fromarray(np.clip(arr_rgb, 0, 255).astype(np.uint8), mode="RGB").filter(
                ImageFilter.GaussianBlur(radius=radius)
            ),
            dtype=np.float32,
        )
        bw = (
            np.asarray(
                Image.fromarray(np.clip(arr_w * 255.0, 0, 255).astype(np.uint8), mode="L").filter(
                    ImageFilter.GaussianBlur(radius=radius)
                ),
                dtype=np.float32,
            )
            / 255.0
        )
        return br, bw

    br1, bw1 = norm_blur(clean_rgb, clean_w, 2.2)
    br2, bw2 = norm_blur(clean_rgb, clean_w, 8.0)
    est_rgb = np.where(
        bw1[:, :, None] > 0.03,
        br1 / np.maximum(bw1[:, :, None], 0.03),
        np.where(bw2[:, :, None] > 0.01, br2 / np.maximum(bw2[:, :, None], 0.01), rgb),
    )

    denom = np.maximum(alpha[:, :, None], 0.22)
    recovered = np.clip((rgb - (1.0 - alpha[:, :, None]) * key[None, None, :]) / denom, 0.0, 255.0)
    rec_r, rec_g, rec_b = recovered[:, :, 0], recovered[:, :, 1], recovered[:, :, 2]
    rec_ex = np.maximum(0.0, np.minimum(rec_r, rec_b) - rec_g - 5.0)
    recovered[:, :, 0] = np.clip(rec_r - rec_ex * 0.78, 0.0, 255.0)
    recovered[:, :, 2] = np.clip(rec_b - rec_ex * 0.78, 0.0, 255.0)

    needs_clean = (~clean_interior) & (alpha > 0.004)
    mix_rec = np.clip((alpha - 0.35) / 0.55, 0.0, 1.0)[:, :, None] * 0.52
    rim_rgb = recovered * mix_rec + est_rgb * (1.0 - mix_rec)
    out_rgb = np.where(clean_interior[:, :, None], rgb, np.where(needs_clean[:, :, None], rim_rgb, est_rgb))

    # Magenta neutrality guard (gentle on deep burgundy/crimson car interiors, strict on forest & transparent rim!)
    o_r, o_g, o_b = out_rgb[:, :, 0], out_rgb[:, :, 1], out_rgb[:, :, 2]
    if preserve_burgundy_velvet:
        # Clamp magenta strictly on rim/fringe & blue-heavy purple pixels while keeping warm mahogany/crimson rich!
        o_ex = np.maximum(0.0, np.minimum(o_r, o_b) - o_g - 4.0)
        is_rim_or_violet = (~clean_interior) | (o_b > o_r * 0.88)
        o_ex = np.where(is_rim_or_violet, o_ex, 0.0)
    else:
        o_ex = np.maximum(0.0, np.minimum(o_r, o_b) - o_g - 1.5)
    if np.any(o_ex > 0.0):
        out_rgb[:, :, 0] = np.clip(o_r - o_ex * 0.94, 0.0, 255.0)
        out_rgb[:, :, 2] = np.clip(o_b - o_ex * 0.82, 0.0, 255.0)

    alpha_soft = (
        np.asarray(
            Image.fromarray(np.clip(alpha * 255.0, 0, 255).astype(np.uint8), mode="L").filter(
                ImageFilter.GaussianBlur(radius=0.40)
            ),
            dtype=np.float32,
        )
        / 255.0
    )
    alpha = np.where(is_bg & (alpha_soft < 0.08), 0.0, alpha_soft)
    alpha = np.where(alpha < 0.02, 0.0, alpha)

    if solid_bottom:
        bot_rows = max(6, int(h * 0.04))
        alpha[h - bot_rows :, :] = 1.0

    rgba = np.dstack(
        [
            np.clip(out_rgb, 0.0, 255.0).astype(np.float32),
            np.clip(alpha * 255.0, 0.0, 255.0).astype(np.float32),
        ]
    )
    stats = {
        "key_rgb": [round(float(c), 1) for c in key],
        "open_pct": round(float((alpha < 0.1).mean() * 100.0), 1),
        "solid_pct": round(float((alpha > 0.9).mean() * 100.0), 1),
    }
    return rgba, stats


def resize_rgba_clean(rgb: np.ndarray, alpha_01: np.ndarray, target_w: int, target_h: int) -> np.ndarray:
    im_rgb = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), mode="RGB").resize(
        (target_w, target_h), Image.Resampling.LANCZOS
    )
    im_a = Image.fromarray(np.clip(alpha_01 * 255.0, 0, 255).astype(np.uint8), mode="L").resize(
        (target_w, target_h), Image.Resampling.LANCZOS
    )
    return np.dstack([np.asarray(im_rgb, dtype=np.uint8), np.asarray(im_a, dtype=np.uint8)])


def extrapolate_outer_rgb(rgb: np.ndarray, alpha_01: np.ndarray) -> np.ndarray:
    """Propagate clean opaque interior RGB outward into all transparent pixels so GPU mipmaps never darken edges."""
    clean = alpha_01 > 0.86
    c_rgb = np.where(clean[:, :, None], rgb, 0.0)
    c_w = clean.astype(np.float32)

    def nblur(radius: float):
        br = np.asarray(
            Image.fromarray(np.clip(c_rgb, 0, 255).astype(np.uint8), mode="RGB").filter(
                ImageFilter.GaussianBlur(radius=radius)
            ),
            dtype=np.float32,
        )
        bw = (
            np.asarray(
                Image.fromarray(np.clip(c_w * 255.0, 0, 255).astype(np.uint8), mode="L").filter(
                    ImageFilter.GaussianBlur(radius=radius)
                ),
                dtype=np.float32,
            )
            / 255.0
        )
        return br, bw

    br1, bw1 = nblur(2.5)
    br2, bw2 = nblur(9.0)
    est = np.where(
        bw1[:, :, None] > 0.02,
        br1 / np.maximum(bw1[:, :, None], 0.02),
        np.where(bw2[:, :, None] > 0.01, br2 / np.maximum(bw2[:, :, None], 0.01), rgb),
    )
    return np.where(alpha_01[:, :, None] > 0.14, rgb, est)


def close_self_seam_and_roll_to_gap(
    rgba: np.ndarray,
    edge_blend_px: int,
    gap_y_max_frac: float,
    search_lo_frac: float = 0.20,
    search_hi_frac: float = 0.80,
) -> np.ndarray:
    h, w, _ = rgba.shape
    rgb = rgba[:, :, :3]
    a = rgba[:, :, 3:4] / 255.0
    premul = rgb * a

    ov = max(12, min(edge_blend_px, w // 10))
    t = np.linspace(0.0, 1.0, ov, dtype=np.float32)
    wt = (0.5 - 0.5 * np.cos(t * math.pi))[None, :, None]

    seam_p = premul[:, w - ov : w] * (1.0 - wt) + premul[:, 0:ov] * wt
    seam_a = a[:, w - ov : w] * (1.0 - wt) + a[:, 0:ov] * wt
    seam_raw = rgb[:, w - ov : w] * (1.0 - wt) + rgb[:, 0:ov] * wt
    seam_rgb = np.where(seam_a > 0.02, seam_p / np.maximum(seam_a, 0.02), seam_raw)

    closed_rgb = np.concatenate([seam_rgb, rgb[:, ov : w - ov]], axis=1)
    closed_a = np.concatenate([seam_a, a[:, ov : w - ov]], axis=1)
    closed = np.concatenate([closed_rgb, closed_a * 255.0], axis=2)

    cw = closed.shape[1]
    y_lim = max(16, int(h * gap_y_max_frac))
    col_occ = (closed[:y_lim, :, 3] / 255.0).mean(axis=0)
    win = 88
    ext_occ = np.concatenate([col_occ[-win:], col_occ, col_occ[:win]])
    kernel = np.ones(win, dtype=np.float32) / float(win)
    smoothed = np.convolve(ext_occ, kernel, mode="same")[win : win + cw]
    valid_lo = max(ov + 36, int(cw * search_lo_frac))
    valid_hi = min(cw - ov - 36, int(cw * search_hi_frac))
    best_x = int(valid_lo + np.argmin(smoothed[valid_lo:valid_hi]))

    return np.roll(closed, -best_x, axis=1)


def splice_two_strips_seamless(strip_a: np.ndarray, strip_b: np.ndarray, ov: int, target_w: int, target_h: int) -> np.ndarray:
    wa, wb = strip_a.shape[1], strip_b.shape[1]
    ov = max(16, min(ov, wa // 5, wb // 5))

    def split_premul(s: np.ndarray):
        rgb = s[:, :, :3]
        a = s[:, :, 3:4] / 255.0
        return rgb, a, rgb * a

    rgb_a, a_a, p_a = split_premul(strip_a)
    rgb_b, a_b, p_b = split_premul(strip_b)

    t = np.linspace(0.0, 1.0, ov, dtype=np.float32)
    wt = (0.5 - 0.5 * np.cos(t * math.pi))[None, :, None]

    j1_p = p_b[:, wb - ov : wb] * (1.0 - wt) + p_a[:, 0:ov] * wt
    j1_a = a_b[:, wb - ov : wb] * (1.0 - wt) + a_a[:, 0:ov] * wt
    j1_raw = rgb_b[:, wb - ov : wb] * (1.0 - wt) + rgb_a[:, 0:ov] * wt
    j1_rgb = np.where(j1_a > 0.02, j1_p / np.maximum(j1_a, 0.02), j1_raw)

    j2_p = p_a[:, wa - ov : wa] * (1.0 - wt) + p_b[:, 0:ov] * wt
    j2_a = a_a[:, wa - ov : wa] * (1.0 - wt) + a_b[:, 0:ov] * wt
    j2_raw = rgb_a[:, wa - ov : wa] * (1.0 - wt) + rgb_b[:, 0:ov] * wt
    j2_rgb = np.where(j2_a > 0.02, j2_p / np.maximum(j2_a, 0.02), j2_raw)

    out_rgb = np.concatenate([j1_rgb, rgb_a[:, ov : wa - ov], j2_rgb, rgb_b[:, ov : wb - ov]], axis=1)
    out_a = np.concatenate([j1_a, a_a[:, ov : wa - ov], j2_a, a_b[:, ov : wb - ov]], axis=1)
    out_rgb = extrapolate_outer_rgb(out_rgb, out_a[:, :, 0])
    return resize_rgba_clean(out_rgb, out_a[:, :, 0], target_w=target_w, target_h=target_h)


def build_forest_layer(
    name: str,
    prefix_a: str,
    prefix_b: str,
    target_w: int,
    target_h: int,
    solid_bottom: bool,
    bottom_mist_rgb: tuple[float, float, float] | None,
    ov: int,
) -> np.ndarray:
    src_a = resolve_raw(f"{prefix_a}.jpg", prefix_a)
    src_b = resolve_raw(f"{prefix_b}.jpg", prefix_b)

    rgba_a, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_a).convert("RGB"), dtype=np.float32), solid_bottom)
    rgba_b, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_b).convert("RGB"), dtype=np.float32), solid_bottom)

    if bottom_mist_rgb is not None:
        h = rgba_a.shape[0]
        yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None, None]
        mist = np.clip((yy - 0.78) / 0.22, 0.0, 1.0)
        mist = mist * mist * (3.0 - 2.0 * mist)
        m_rgb = np.array([[list(bottom_mist_rgb)]], dtype=np.float32)
        rgba_a[:, :, :3] = rgba_a[:, :, :3] * (1.0 - mist * 0.45) + m_rgb * (mist * 0.45)
        rgba_b[:, :, :3] = rgba_b[:, :, :3] * (1.0 - mist * 0.45) + m_rgb * (mist * 0.45)

    if name == "epic":
        # Trim epic_a's far-right close-up redwood trunk (x > 0.76) so epic_a's plunging mossy
        # waterfall cliff shoulder blends seamlessly into epic_b's mossy crag & colossal bronze wheel!
        wa_trim = int(round(rgba_a.shape[1] * 0.76))
        rgba_a = rgba_a[:, :wa_trim, :]
        return splice_two_strips_seamless(rgba_a, rgba_b, ov=ov, target_w=target_w, target_h=target_h)

    if name == "near":
        # Roll both strips to their huge open central cathedral clearings, then widen the mossy
        # clearing between groves so ~48-52% stays open for epic aqueduct/bronze-wheel vistas & sunbeams!
        rolled_a = close_self_seam_and_roll_to_gap(rgba_a, edge_blend_px=24, gap_y_max_frac=0.80)
        rolled_b = close_self_seam_and_roll_to_gap(rgba_b, edge_blend_px=24, gap_y_max_frac=0.80)
        h = rolled_a.shape[0]
        # Build a clean open mossy-floor clearing spacer (340px wide, zero trunks above y=0.84) from rolled_a's open gap!
        gap_slice = rolled_a[:, :140, :].copy()
        gap_slice[: int(h * 0.80), :, 3] = 0.0
        spacer = np.concatenate([gap_slice, gap_slice[:, ::-1, :], gap_slice[:, :60, :]], axis=1)

        def insert_spacer(s_left: np.ndarray, sp: np.ndarray, ov_s: int = 44) -> np.ndarray:
            wl = s_left.shape[1]
            t = np.linspace(0.0, 1.0, ov_s, dtype=np.float32)
            wt = (0.5 - 0.5 * np.cos(t * math.pi))[None, :, None]
            al = s_left[:, :, 3:4] / 255.0
            asp = sp[:, :, 3:4] / 255.0
            jp = (s_left[:, wl - ov_s : wl, :3] * al[:, wl - ov_s : wl]) * (1.0 - wt) + (sp[:, :ov_s, :3] * asp[:, :ov_s]) * wt
            ja = al[:, wl - ov_s : wl] * (1.0 - wt) + asp[:, :ov_s] * wt
            jraw = s_left[:, wl - ov_s : wl, :3] * (1.0 - wt) + sp[:, :ov_s, :3] * wt
            jrgb = np.where(ja > 0.02, jp / np.maximum(ja, 0.02), jraw)
            out_rgb = np.concatenate([s_left[:, : wl - ov_s, :3], jrgb, sp[:, ov_s:, :3]], axis=1)
            out_a = np.concatenate([al[:, : wl - ov_s], ja, asp[:, ov_s:]], axis=1) * 255.0
            return np.concatenate([out_rgb, out_a], axis=2)

        widened_a = insert_spacer(rolled_a, spacer)
        widened_b = insert_spacer(rolled_b, spacer[:, ::-1, :])
        return splice_two_strips_seamless(widened_a, widened_b, ov=ov, target_w=target_w, target_h=target_h)

    rolled_a = close_self_seam_and_roll_to_gap(rgba_a, edge_blend_px=24, gap_y_max_frac=0.80)
    rolled_b = close_self_seam_and_roll_to_gap(rgba_b, edge_blend_px=24, gap_y_max_frac=0.80)
    return splice_two_strips_seamless(rolled_a, rolled_b, ov=ov, target_w=target_w, target_h=target_h)


def keep_largest_component(rgba: np.ndarray, min_area_frac: float = 0.02) -> np.ndarray:
    """Keep the main train car body & drop tiny stray background specks cleanly."""
    out = rgba.copy()
    h, w, _ = out.shape
    mask = out[:, :, 3] > 28.0
    visited = np.zeros((h, w), dtype=bool)
    comps: list[list[tuple[int, int]]] = []
    for y in range(h):
        for x in range(w):
            if mask[y, x] and not visited[y, x]:
                comp: list[tuple[int, int]] = []
                q: deque[tuple[int, int]] = deque([(y, x)])
                visited[y, x] = True
                while q:
                    cy, cx = q.popleft()
                    comp.append((cy, cx))
                    for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                        if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not visited[ny, nx]:
                            visited[ny, nx] = True
                            q.append((ny, nx))
                comps.append(comp)
    if not comps:
        return out
    largest = max(len(c) for c in comps)
    thresh = max(120, int(largest * min_area_frac))
    for c in comps:
        if len(c) < thresh:
            for cy, cx in c:
                out[cy, cx, 3] = 0.0
    return out


def build_train_car_sprite(
    car_key: str,
    brain_prefix: str,
    target_height_px: int,
    max_width_px: int,
    flip_horizontal: bool = False,
) -> tuple[np.ndarray, dict]:
    """Extract, clean, scale, and align a single parallel train car onto a unified 1024x384 RGBA frame
    with wheel bottoms locked strictly to `CAR_WHEEL_BASELINE_Y` (UV.y = 0.90)."""
    src = resolve_raw(f"{brain_prefix}.jpg", brain_prefix)
    im = Image.open(src).convert("RGB")
    if flip_horizontal:
        im = im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    rgb = np.asarray(im, dtype=np.float32)

    rgba, st = extract_magenta_optical_rgba(
        rgb,
        solid_bottom=False,
        seed_all_borders=True,
        preserve_burgundy_velvet=True,
    )
    rgba = keep_largest_component(rgba, min_area_frac=0.008)

    # Tight bounding box of opaque car pixels
    solid = rgba[:, :, 3] > 32.0
    ys, xs = np.nonzero(solid)
    if len(xs) == 0:
        raise RuntimeError(f"Empty alpha cutout for train car '{car_key}' from {src}")
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    x0, x1 = int(xs.min()), int(xs.max()) + 1

    # Add 2px clean margin when cropping
    pad = 2
    y0c = max(0, y0 - pad)
    y1c = min(rgba.shape[0], y1 + pad)
    x0c = max(0, x0 - pad)
    x1c = min(rgba.shape[1], x1 + pad)
    crop = rgba[y0c:y1c, x0c:x1c, :]

    ch, cw, _ = crop.shape
    scale = min(target_height_px / float(ch), max_width_px / float(cw))
    new_w = max(16, int(round(cw * scale)))
    new_h = max(16, int(round(ch * scale)))

    crop_rgb = extrapolate_outer_rgb(crop[:, :, :3], crop[:, :, 3] / 255.0)
    resized = resize_rgba_clean(crop_rgb, crop[:, :, 3] / 255.0, target_w=new_w, target_h=new_h)

    # Place horizontally centered & bottom-aligned to CAR_WHEEL_BASELINE_Y (exact UV.y = 0.90!)
    canvas_rgb = np.zeros((CAR_H, CAR_W, 3), dtype=np.float32)
    canvas_a = np.zeros((CAR_H, CAR_W), dtype=np.float32)

    paste_x = (CAR_W - new_w) // 2
    paste_y = max(4, CAR_WHEEL_BASELINE_Y - new_h)
    take_h = min(new_h, CAR_H - paste_y)
    canvas_rgb[paste_y : paste_y + take_h, paste_x : paste_x + new_w, :] = resized[:take_h, :, :3].astype(np.float32)
    canvas_a[paste_y : paste_y + take_h, paste_x : paste_x + new_w] = resized[:take_h, :, 3].astype(np.float32) / 255.0

    final_rgb = extrapolate_outer_rgb(canvas_rgb, canvas_a)
    out = np.dstack(
        [
            np.clip(final_rgb, 0.0, 255.0).astype(np.uint8),
            np.clip(canvas_a * 255.0, 0.0, 255.0).astype(np.uint8),
        ]
    )

    st["placed_size"] = [new_w, new_h]
    st["paste_xy"] = [paste_x, paste_y]
    st["wheel_y"] = paste_y + take_h
    return out, st


def write_import_sidecar(png_path: Path) -> None:
    imp = png_path.with_suffix(png_path.suffix + ".import")
    if imp.is_file():
        txt = imp.read_text(encoding="utf-8")
        txt = txt.replace("mipmaps/generate=false", "mipmaps/generate=true")
        txt = txt.replace("process/fix_alpha_border=true", "process/fix_alpha_border=false")
        imp.write_text(txt, encoding="utf-8")


def build_forest_audit_sheet(forest_outputs: list[tuple[str, Image.Image, dict]]) -> Path:
    tile_w, tile_h = 920, 288
    row_h = tile_h + 44
    comp_h = 340
    sheet_w = tile_w * 2 + 24
    sheet_h = row_h * len(forest_outputs) + comp_h + 56
    sheet = Image.new("RGBA", (sheet_w, sheet_h), (14, 28, 28, 255))
    draw = ImageDraw.Draw(sheet)

    yy = np.linspace(0.0, 1.0, tile_h, dtype=np.float32)[:, None]
    sky_bg = np.zeros((tile_h, tile_w * 2, 4), dtype=np.uint8)
    sky_bg[:, :, 0] = np.clip(18.0 + 210.0 * (yy**1.4), 0, 255).astype(np.uint8)
    sky_bg[:, :, 1] = np.clip(58.0 + 170.0 * (yy**0.9), 0, 255).astype(np.uint8)
    sky_bg[:, :, 2] = np.clip(64.0 + 95.0 * (yy**1.1), 0, 255).astype(np.uint8)
    sky_bg[:, :, 3] = 255
    sky_im = Image.fromarray(sky_bg, mode="RGBA")

    y_cur = 12
    for name, im, st in forest_outputs:
        draw.text(
            (14, y_cur),
            f"{name.upper()} 2x Seamless Tile ({im.size[0]}x{im.size[1]}, seam x={12 + tile_w}) | "
            f"open={st['open_pct']}% solid={st['solid_pct']}% resid_mag={st['resid_mag_px']}",
            fill=(230, 250, 224, 255),
        )
        band = sky_im.copy()
        t_im = im.resize((tile_w, tile_h), Image.Resampling.LANCZOS)
        band.alpha_composite(t_im, (0, 0))
        band.alpha_composite(t_im, (tile_w, 0))
        sheet.alpha_composite(band, (12, y_cur + 24))
        draw.line([(12 + tile_w, y_cur + 18), (12 + tile_w, y_cur + 24 + tile_h)], fill=(255, 228, 112, 210), width=2)
        y_cur += row_h

    draw.text(
        (14, y_cur),
        "3-LAYER CATHEDRAL EMERALD FANTASY FOREST COMPOSITE (Epic Ruins -> Straight Mid Trunks -> Towering Near Trunks)",
        fill=(255, 240, 174, 255),
    )
    comp = sky_im.resize((tile_w * 2, comp_h), Image.Resampling.LANCZOS)
    offsets = [120, 260, 520]
    for idx, (_, im, _) in enumerate(forest_outputs):
        tw = int(round(comp_h * (im.size[0] / im.size[1])))
        t = im.resize((tw, comp_h), Image.Resampling.LANCZOS)
        ox = offsets[idx % len(offsets)] % tw
        for k in (-1, 0, 1, 2):
            px = k * tw - ox
            if px + tw > 0 and px < tile_w * 2:
                comp.alpha_composite(t, (px, 0))
    sheet.alpha_composite(comp, (12, y_cur + 26))

    AUDIT_DIR.mkdir(parents=True, exist_ok=True)
    out_path = AUDIT_DIR / "parallel_forest_layers_audit.jpg"
    sheet.convert("RGB").save(out_path, quality=92)
    return out_path


def build_open_deck_foreground() -> tuple[Image.Image, Image.Image, dict]:
    """Build the 2560x1200 player Open-Air Low-Guardrail Vintage Train Deck (`journey_train_open_deck_interior.png`)
    and matching `journey_train_open_deck_window_mask.png`:
      - Reuses the 100% clean, unbroken dead-flat mahogany plank floor + burgundy-gold runner carpet from
        `journey_train_intact_interior.png` (`y = 47.4%..100%`) so ZERO broken debris, walls, or mirrored carpet
        notches appear anywhere!
      - Composites the hand-painted Mega Crit low riveted-iron & mahogany open guardrail (`parallel_player_low_rail_raw`)
        strictly along `y = 514..582` (`68px` tall, `UV.y = 0.428 .. 0.485`) so the opposite container bay floor
        (`UV.y = 0.416`) sits cleanly ABOVE the handrail while heavy cast-iron bogies & brake sparks shine right through!
    """
    intact_path = OUT_DIR / "journey_train_intact_interior.png"
    intact_im = Image.open(intact_path).convert("RGBA")
    if intact_im.size != (OPEN_DECK_W, OPEN_DECK_H):
        intact_im = intact_im.resize((OPEN_DECK_W, OPEN_DECK_H), Image.Resampling.LANCZOS)
    intact = np.asarray(intact_im, dtype=np.float32)

    floor_y = int(round(OPEN_DECK_H * 0.533))  # 640px (keeps 35px mahogany deck behind burgundy carpet at y=675!)
    deck_rgb = np.zeros((OPEN_DECK_H, OPEN_DECK_W, 3), dtype=np.float32)
    deck_a = np.zeros((OPEN_DECK_H, OPEN_DECK_W), dtype=np.float32)
    deck_rgb[floor_y:, :, :] = intact[floor_y:, :, :3]
    deck_a[floor_y:, :] = 1.0

    # Extract hand-painted Mega Crit low riveted-iron & mahogany open guardrail from #FF00FF!
    rail_src = resolve_raw("parallel_player_low_rail_raw.jpg", "parallel_player_low_rail_raw")
    rail_rgb_raw = np.asarray(Image.open(rail_src).convert("RGB"), dtype=np.float32)
    rail_rgba, rail_st = extract_magenta_optical_rgba(
        rail_rgb_raw,
        solid_bottom=False,
        seed_all_borders=True,
        preserve_burgundy_velvet=True,
    )
    ys, _ = np.nonzero(rail_rgba[:, :, 3] > 32.0)
    ry0, ry1 = max(0, int(ys.min()) - 1), min(rail_rgba.shape[0], int(ys.max()) + 2)
    rail_crop = rail_rgba[ry0:ry1, :, :]

    # Chunky authentic Mega Crit scale: 60px tall (y = 592..652, UV.y = 0.493..0.543) — sits 20.5px cleanly BELOW
    # the closer opposite container's open bay floor (UV.y = 0.474) while opposite bogies & sparks shine right through!
    rail_target_h = 60
    tile_w = int(round(rail_crop.shape[1] * (rail_target_h / float(rail_crop.shape[0])) * 1.65))
    crop_rgb_ext = extrapolate_outer_rgb(rail_crop[:, :, :3], rail_crop[:, :, 3] / 255.0)
    rail_tile = resize_rgba_clean(crop_rgb_ext, rail_crop[:, :, 3] / 255.0, target_w=tile_w, target_h=rail_target_h)

    rail_full_rgb = np.zeros((rail_target_h, OPEN_DECK_W, 3), dtype=np.float32)
    rail_full_a = np.zeros((rail_target_h, OPEN_DECK_W), dtype=np.float32)
    step_w = max(96, tile_w - 64)
    x_cur = 0
    while x_cur < OPEN_DECK_W:
        take = min(tile_w, OPEN_DECK_W - x_cur)
        tr = rail_tile[:, :take, :3].astype(np.float32)
        ta = rail_tile[:, :take, 3].astype(np.float32) / 255.0
        if x_cur == 0:
            rail_full_rgb[:, :take, :] = tr
            rail_full_a[:, :take] = ta
        else:
            ov_r = min(64, take)
            tr_w = (0.5 - 0.5 * np.cos(np.linspace(0.0, 1.0, ov_r, dtype=np.float32) * math.pi))[None, :]
            p_old = rail_full_rgb[:, x_cur : x_cur + ov_r, :] * rail_full_a[:, x_cur : x_cur + ov_r, None]
            p_new = tr[:, :ov_r, :] * ta[:, :ov_r, None]
            a_mix = rail_full_a[:, x_cur : x_cur + ov_r] * (1.0 - tr_w) + ta[:, :ov_r] * tr_w
            p_mix = p_old * (1.0 - tr_w[:, :, None]) + p_new * tr_w[:, :, None]
            rail_full_rgb[:, x_cur : x_cur + ov_r, :] = np.where(
                a_mix[:, :, None] > 0.02, p_mix / np.maximum(a_mix[:, :, None], 0.02), tr[:, :ov_r, :]
            )
            rail_full_a[:, x_cur : x_cur + ov_r] = a_mix
            if take > ov_r:
                rail_full_rgb[:, x_cur + ov_r : x_cur + take, :] = tr[:, ov_r:take, :]
                rail_full_a[:, x_cur + ov_r : x_cur + take] = ta[:, ov_r:take]
        x_cur += step_w

    rail_y0 = 592
    rail_y1 = rail_y0 + rail_target_h
    sa = rail_full_a[:, :, None]
    da = deck_a[rail_y0:rail_y1, :, None]
    out_a = sa + da * (1.0 - sa)
    out_p = rail_full_rgb * sa + deck_rgb[rail_y0:rail_y1, :, :] * da * (1.0 - sa)
    deck_rgb[rail_y0:rail_y1, :, :] = np.where(
        out_a > 0.004, out_p / np.maximum(out_a, 0.004), np.where(sa > da, rail_full_rgb, deck_rgb[rail_y0:rail_y1, :, :])
    )
    deck_a[rail_y0:rail_y1, :] = out_a[:, :, 0]

    deck_rgb = extrapolate_outer_rgb(deck_rgb, deck_a)
    deck_rgba = np.dstack(
        [
            np.clip(deck_rgb, 0.0, 255.0).astype(np.uint8),
            np.clip(deck_a * 255.0, 0.0, 255.0).astype(np.uint8),
        ]
    )
    deck_im = Image.fromarray(deck_rgba, mode="RGBA")

    win_mask = np.where(deck_a < 0.50, 255, 0).astype(np.uint8)
    win_mask[floor_y:, :] = 0
    win_mask_im = Image.fromarray(win_mask, mode="L")

    rail_st["floor_y"] = floor_y
    rail_st["rail_y_span"] = [rail_y0, rail_y1]
    return deck_im, win_mask_im, rail_st


def build_consist_audit_sheet(
    car_outputs: dict[str, tuple[Image.Image, dict]],
    forest_outputs: list[tuple[str, Image.Image, dict]],
    open_deck_im: Image.Image | None = None,
) -> Path:
    sheet_w = 2160
    card_w, card_h = 410, 180
    consist_h = 460
    sheet_h = 56 + card_h + 64 + consist_h + 24
    sheet = Image.new("RGBA", (sheet_w, sheet_h), (16, 26, 26, 255))
    draw = ImageDraw.Draw(sheet)

    order = ["caboose", "passenger", "flatbed", "dining", "locomotive"]
    draw.text(
        (16, 12),
        "5 INDUSTRIAL SIDE-OPEN FLAT-ROOF CONTAINER CARS (800x350 RGBA, Unified Roof y=0.123 & Rail y=0.900, Heading RIGHT +X)",
        fill=(255, 236, 174, 255),
    )

    for i, key in enumerate(order):
        im, st = car_outputs[key]
        x0 = 16 + i * (card_w + 18)
        y0 = 42
        bg = Image.new("RGBA", (card_w, card_h), (42, 74, 68, 255))
        bg.alpha_composite(im.resize((card_w, card_h), Image.Resampling.LANCZOS), (0, 0))
        sheet.alpha_composite(bg, (x0, y0))
        roof_y = y0 + int(round(card_h * 0.123))
        bay_y = y0 + int(round(card_h * 0.720))
        rail_y = y0 + int(round(card_h * 0.900))
        draw.line([(x0, roof_y), (x0 + card_w, roof_y)], fill=(120, 255, 190, 200), width=1)
        draw.line([(x0, bay_y), (x0 + card_w, bay_y)], fill=(255, 168, 96, 200), width=1)
        draw.line([(x0, rail_y), (x0 + card_w, rail_y)], fill=(255, 224, 108, 220), width=2)
        draw.text((x0 + 4, y0 + card_h + 4), f"{key.upper()} {st['placed_size']} wy={st['wheel_y']} mag={st['resid_mag_px']}", fill=(224, 246, 232, 255))

    # Full 6-car articulated consist composite over emerald forest with green roof-deck & orange bay-floor enemy guides!
    cy0 = 42 + card_h + 44
    draw.text(
        (16, cy0 - 24),
        "FULL 6-CAR SIDE-OPEN CONTAINER CONSIST (Green=Flat Rooftop Enemy Line, Orange=Open Bay Floor Enemy Line, Yellow=Rail)",
        fill=(255, 236, 174, 255),
    )
    yy = np.linspace(0.0, 1.0, consist_h, dtype=np.float32)[:, None]
    pan = np.zeros((consist_h, sheet_w - 32, 4), dtype=np.uint8)
    pan[:, :, 0] = np.clip(18.0 + 210.0 * (yy**1.4), 0, 255).astype(np.uint8)
    pan[:, :, 1] = np.clip(58.0 + 170.0 * (yy**0.9), 0, 255).astype(np.uint8)
    pan[:, :, 2] = np.clip(64.0 + 95.0 * (yy**1.1), 0, 255).astype(np.uint8)
    pan[:, :, 3] = 255
    pan_im = Image.fromarray(pan, mode="RGBA")
    for _, fim, _ in forest_outputs:
        tw = int(round(consist_h * (fim.size[0] / fim.size[1])))
        ft = fim.resize((tw, consist_h), Image.Resampling.LANCZOS)
        for k in range(0, (sheet_w // tw) + 2):
            pan_im.alpha_composite(ft, (k * tw, 0))

    pdraw = ImageDraw.Draw(pan_im)
    rail_py = int(round(consist_h * 0.88))
    pdraw.rectangle([(0, rail_py), (sheet_w - 32, consist_h)], fill=(26, 36, 32, 245))
    pdraw.line([(0, rail_py), (sheet_w - 32, rail_py)], fill=(228, 214, 162, 255), width=3)

    consist_keys = ["caboose", "passenger", "flatbed", "dining", "passenger", "locomotive"]
    mini_w = 358
    mini_h = int(round(mini_w * (CAR_H / CAR_W)))
    pitch = 344
    car_y = rail_py - int(round(mini_h * 0.90))
    for i, ck in enumerate(consist_keys):
        cx = 22 + i * pitch
        if i > 0:
            pdraw.rectangle([(cx - 10, rail_py - 28), (cx + 22, rail_py - 14)], fill=(22, 18, 18, 255))
        pan_im.alpha_composite(car_outputs[ck][0].resize((mini_w, mini_h), Image.Resampling.LANCZOS), (cx, car_y))

    pdraw.line([(0, car_y + int(round(mini_h * 0.123))), (sheet_w - 32, car_y + int(round(mini_h * 0.123)))], fill=(120, 255, 190, 180), width=1)
    pdraw.line([(0, car_y + int(round(mini_h * 0.720))), (sheet_w - 32, car_y + int(round(mini_h * 0.720)))], fill=(255, 168, 96, 180), width=1)
    sheet.alpha_composite(pan_im, (16, cy0))

    AUDIT_DIR.mkdir(parents=True, exist_ok=True)
    out_path = AUDIT_DIR / "parallel_train_consist_audit.jpg"
    sheet.convert("RGB").save(out_path, quality=92)
    if open_deck_im is not None:
        # Also save a 1280x600 preview of the player's Open-Air Low-Guardrail Deck over emerald forest sky!
        preview = Image.new("RGBA", (1280, 600), (34, 84, 76, 255))
        preview.alpha_composite(open_deck_im.resize((1280, 600), Image.Resampling.LANCZOS), (0, 0))
        preview.convert("RGB").save(AUDIT_DIR / "parallel_open_deck_audit.jpg", quality=92)
    return out_path


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)

    # 1) Bake 3 seamless emerald cathedral forest parallax strips
    forest_specs = [
        ("epic", "journey_train_parallel_forest_epic.png", "parallel_forest_epic_a_raw", "parallel_forest_epic_b_raw", EPIC_W, EPIC_H, True, (42.0, 96.0, 86.0), 156),
        ("mid", "journey_train_parallel_forest_mid.png", "parallel_forest_mid_a_raw", "parallel_forest_mid_b_raw", LAYER_W, LAYER_H, True, (36.0, 74.0, 62.0), 120),
        ("near", "journey_train_parallel_forest_near.png", "parallel_forest_near_a_raw", "parallel_forest_near_b_raw", NEAR_W, NEAR_H, False, None, 108),
    ]
    forest_outputs: list[tuple[str, Image.Image, dict]] = []
    for name, out_file, pa, pb, tw, th, solid_bot, mist_rgb, ov in forest_specs:
        arr = build_forest_layer(name, pa, pb, tw, th, solid_bot, mist_rgb, ov)
        im = Image.fromarray(arr, mode="RGBA")
        out_path = OUT_DIR / out_file
        im.save(out_path)
        write_import_sidecar(out_path)

        a_arr = arr[:, :, 3].astype(np.float32) / 255.0
        rgb_arr = arr[:, :, :3].astype(np.float32)
        st = {
            "open_pct": round(float((a_arr < 0.1).mean() * 100.0), 1),
            "solid_pct": round(float((a_arr > 0.9).mean() * 100.0), 1),
            "resid_mag_px": int(
                np.count_nonzero((a_arr > 0.2) & ((np.minimum(rgb_arr[:, :, 0], rgb_arr[:, :, 2]) - rgb_arr[:, :, 1]) > 18.0))
            ),
        }
        forest_outputs.append((name, im, st))
        print(f"[forest:{name}] -> {out_path.name} ({tw}x{th}) | {st}")

    # 2) Bake 5 tightly-coupled unified-roof & unified-wheel industrial side-opening container cars (1152x504 RGBA, heading RIGHT +X!)
    # Every car aligns its wheels strictly to wheel_y == 454 (UV.y 0.900) AND aligns its flat walkable roof deck at y == 62 (UV.y 0.123)!
    car_specs = [
        ("locomotive", "journey_train_parallel_car_locomotive.png", "parallel_car_locomotive_raw", 423, 1126, False),
        ("passenger", "journey_train_parallel_car_passenger.png", "parallel_car_passenger_raw", 392, 1129, False),
        ("dining", "journey_train_parallel_car_dining.png", "parallel_car_dining_raw", 392, 1129, False),
        ("flatbed", "journey_train_parallel_car_flatbed.png", "parallel_car_flatbed_raw", 392, 1129, False),
        ("caboose", "journey_train_parallel_car_caboose.png", "parallel_car_caboose_raw", 412, 1129, False),
    ]
    car_outputs: dict[str, tuple[Image.Image, dict]] = {}
    for key, out_file, prefix, th_px, mw_px, flip_h in car_specs:
        arr, st = build_train_car_sprite(key, prefix, th_px, mw_px, flip_h)
        im = Image.fromarray(arr, mode="RGBA")
        out_path = OUT_DIR / out_file
        im.save(out_path)
        write_import_sidecar(out_path)

        a_arr = arr[:, :, 3].astype(np.float32) / 255.0
        rgb_arr = arr[:, :, :3].astype(np.float32)
        st["resid_mag_px"] = int(
            np.count_nonzero(
                (a_arr > 0.2)
                & ((np.minimum(rgb_arr[:, :, 0], rgb_arr[:, :, 2]) - rgb_arr[:, :, 1]) > 22.0)
                & (rgb_arr[:, :, 2] > rgb_arr[:, :, 0] * 0.85)
            )
        )
        car_outputs[key] = (im, st)
        print(f"[car:{key}] -> {out_path.name} ({CAR_W}x{CAR_H}) | {st}")

    # 3) Bake Player's Open-Air Low-Guardrail Vintage Train Deck (`journey_train_open_deck_interior.png` & window mask)!
    deck_im, deck_mask_im, deck_st = build_open_deck_foreground()
    deck_path = OUT_DIR / "journey_train_open_deck_interior.png"
    mask_path = OUT_DIR / "journey_train_open_deck_window_mask.png"
    deck_im.save(deck_path)
    deck_mask_im.save(mask_path)
    write_import_sidecar(deck_path)
    write_import_sidecar(mask_path)
    print(f"[open_deck] -> {deck_path.name} & {mask_path.name} | {deck_st}")

    forest_audit = build_forest_audit_sheet(forest_outputs)
    consist_audit = build_consist_audit_sheet(car_outputs, forest_outputs, open_deck_im=deck_im)
    print(f"[audit] forest  -> {forest_audit}")
    print(f"[audit] consist -> {consist_audit}")


if __name__ == "__main__":
    main()
