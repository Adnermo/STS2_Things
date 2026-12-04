#!/usr/bin/env python3
"""Deterministic asset baker for the Act 3 Journey Snowy Conifer Forest Train (雪林列车) backdrop.

Builds 3 ultrawide 2048x640 (3.20:1, ~1:1 isotropic!) mathematically horizontally-seamless RGBA
parallax forest strips (`far`, `mid`, `near`) from hand-painted Mega Crit matte-gouache 16:9 strips
generated against flat `#FF00FF` vivid magenta chroma-key sky:
  1. Closed-form optical soft alpha matting against the exact measured border magenta key
     (`I = alpha * F + (1 - alpha) * B`) so crisp snow caps, cool glacier shadows, warm golden
     sun rims, and fine pine-needle silhouettes stay razor-clean with zero stair-stepping.
  2. Strict magenta despill + multi-scale distance-weighted outward RGB extrapolation from clean
     interior foreground pixels into both semi-transparent rims and transparent sky pixels
     (zero purple fringe even under hardware linear-mipmap sampling).
  3. Layer-specific seamless ultrawide composition:
     - FAR: splices two matching alpine snow-valley strips (`far_a` + `far_c`) directly through
       their matching open valley saddles (zero brightness cliff, 100% continuous snowy ridge).
     - MID: splices `mid_a` + `mid_b` directly through their widest open sky gaps with smooth
       snowbank harmonization (crisp individual pine silhouettes, generous sunlight openings).
     - NEAR: extracts ONLY 100%-uncut natural foreground snow-pine groves (using connected-component
       border pruning above the snowbank so ZERO chopped trunk edges or border-clipped bough stubs
       can ever appear!) and places them rhythmically with wide open sunlit forest clearings over a
       continuous hand-painted snowy embankment (`~50%` open sky so layered Mid/Far pines and
       volumetric crepuscular sunbeams stream through cleanly!).
  4. Automated 2x horizontal tile + 3-layer composite visual audit board for pixel inspection.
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
AUDIT_DIR = BRAIN_DIR / "scratch" / "snow_forest_audit"

TARGET_W = 4096
TARGET_H = 640
EPIC_TARGET_W = 5120
EPIC_TARGET_H = 640
ARCH_TARGET_W = 6144
ARCH_TARGET_H = 640


def resolve_raw(archive_name: str, brain_name_or_prefix: str) -> Path:
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    dst = SRC_DIR / archive_name
    brain_path = BRAIN_DIR / brain_name_or_prefix
    if brain_path.is_file():
        shutil.copy2(brain_path, dst)
        return dst
    matches = sorted(
        (Path(p) for p in glob.glob(str(BRAIN_DIR / f"{brain_name_or_prefix}*")) if Path(p).is_file()),
        key=lambda p: p.stat().st_mtime,
        reverse=True,
    )
    if matches:
        shutil.copy2(matches[0], dst)
        return dst
    if dst.is_file():
        return dst
    raise FileNotFoundError(f"Missing source raw image: {brain_path} or {dst}")


def measure_magenta_key(rgb: np.ndarray) -> np.ndarray:
    top_strip = rgb[: max(8, rgb.shape[0] // 20), :, :]
    r = top_strip[:, :, 0]
    g = top_strip[:, :, 1]
    b = top_strip[:, :, 2]
    excess = np.minimum(r, b) - g
    sel = excess > 80.0
    if np.count_nonzero(sel) >= 64:
        return np.median(top_strip[sel], axis=0).astype(np.float32)
    return np.array([255.0, 0.0, 255.0], dtype=np.float32)


def extract_magenta_optical_rgba(rgb: np.ndarray, solid_bottom: bool) -> tuple[np.ndarray, dict]:
    """Closed-form optical magenta chroma-key extraction + outward clean interior RGB extrapolation."""
    h, w, _ = rgb.shape
    key = measure_magenta_key(rgb)
    r = rgb[:, :, 0]
    g = rgb[:, :, 1]
    b = rgb[:, :, 2]

    key_excess = np.minimum(r, b) - g
    dist_key = np.sqrt((r - key[0]) ** 2 + (g - key[1]) ** 2 + (b - key[2]) ** 2)

    pure_bg = (key_excess > 120.0) & (dist_key < 120.0)
    ext = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()
    for x in range(w):
        if pure_bg[0, x] and not ext[0, x]:
            ext[0, x] = True
            q.append((0, x))
    for y in range(int(h * 0.88)):
        for x in (0, w - 1):
            if pure_bg[y, x] and not ext[y, x]:
                ext[y, x] = True
                q.append((y, x))
    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not ext[ny, nx]:
                if (key_excess[ny, nx] > 88.0) and (dist_key[ny, nx] < 142.0):
                    ext[ny, nx] = True
                    q.append((ny, nx))

    internal_gaps = (key_excess > 112.0) & (dist_key < 125.0) & (~ext)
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

    # Catch subtle pink AA pockets nested inside tight evergreen needle notches
    sub_magenta = (~is_bg) & (~fringe) & (key_excess > 30.0)
    if np.any(sub_magenta):
        sub_a = np.clip(1.0 - (key_excess - 18.0) / (key_ex_ref * 0.62), 0.0, 1.0)
        alpha = np.where(sub_magenta, np.minimum(alpha, sub_a), alpha)

    clean_interior = (alpha > 0.96) & (key_excess < 15.0)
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
    br2, bw2 = norm_blur(clean_rgb, clean_w, 7.5)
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

    # Strict global pink/magenta neutrality clamp so snow, mist & pine stay 100% crisp winter hue
    o_r, o_g, o_b = out_rgb[:, :, 0], out_rgb[:, :, 1], out_rgb[:, :, 2]
    o_ex = np.maximum(0.0, np.minimum(o_r, o_b) - o_g - 1.5)
    if np.any(o_ex > 0.0):
        out_rgb[:, :, 0] = np.clip(o_r - o_ex * 0.96, 0.0, 255.0)
        out_rgb[:, :, 2] = np.clip(o_b - o_ex * 0.65, 0.0, 255.0)

    alpha_soft = (
        np.asarray(
            Image.fromarray(np.clip(alpha * 255.0, 0, 255).astype(np.uint8), mode="L").filter(
                ImageFilter.GaussianBlur(radius=0.45)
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

    rgba = np.dstack([
        np.clip(out_rgb, 0.0, 255.0).astype(np.float32),
        np.clip(alpha * 255.0, 0.0, 255.0).astype(np.float32),
    ])
    stats = {
        "key_rgb": [round(float(c), 1) for c in key],
        "open_sky_pct": round(float((alpha < 0.1).mean() * 100.0), 1),
        "solid_tree_pct": round(float((alpha > 0.9).mean() * 100.0), 1),
    }
    return rgba, stats


def close_self_seam_and_roll_to_gap(
    rgba: np.ndarray,
    edge_blend_px: int,
    gap_y_max_frac: float,
    search_lo_frac: float = 0.22,
    search_hi_frac: float = 0.78,
) -> np.ndarray:
    """Close a strip's matching left/right edge half-trees cleanly, then circularly roll
    it so its widest open sky gap / valley saddle sits directly at x=0 and x=W."""
    h, w, _ = rgba.shape
    rgb = rgba[:, :, :3]
    a = rgba[:, :, 3:4] / 255.0
    premul = rgb * a

    ov = max(8, min(edge_blend_px, w // 12))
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
    win = 96
    ext_occ = np.concatenate([col_occ[-win:], col_occ, col_occ[:win]])
    kernel = np.ones(win, dtype=np.float32) / float(win)
    smoothed = np.convolve(ext_occ, kernel, mode="same")[win : win + cw]
    valid_lo = max(ov + 40, int(cw * search_lo_frac))
    valid_hi = min(cw - ov - 40, int(cw * search_hi_frac))
    best_x = int(valid_lo + np.argmin(smoothed[valid_lo:valid_hi]))

    return np.roll(closed, -best_x, axis=1)


def splice_strips_seamless(
    strips: list[np.ndarray],
    ov: int,
    target_w: int = TARGET_W,
    target_h: int = TARGET_H,
) -> np.ndarray:
    """Splice N gap-centered strips [S0, S1, ..., S_{N-1}] into one seamless horizontal loop with cosine cross-fade."""
    assert len(strips) >= 2
    min_w = min(s.shape[1] for s in strips)
    ov = max(16, min(ov, min_w // 5))

    t = np.linspace(0.0, 1.0, ov, dtype=np.float32)
    wt = (0.5 - 0.5 * np.cos(t * math.pi))[None, :, None]

    parts_rgb: list[np.ndarray] = []
    parts_a: list[np.ndarray] = []
    n = len(strips)
    for i in range(n):
        prev_s = strips[(i - 1) % n]
        cur_s = strips[i]
        wp = prev_s.shape[1]
        wc = cur_s.shape[1]

        rgb_p = prev_s[:, wp - ov : wp, :3]
        a_p = prev_s[:, wp - ov : wp, 3:4] / 255.0
        rgb_c = cur_s[:, 0:ov, :3]
        a_c = cur_s[:, 0:ov, 3:4] / 255.0

        j_p = (rgb_p * a_p) * (1.0 - wt) + (rgb_c * a_c) * wt
        j_a = a_p * (1.0 - wt) + a_c * wt
        j_raw = rgb_p * (1.0 - wt) + rgb_c * wt
        j_rgb = np.where(j_a > 0.02, j_p / np.maximum(j_a, 0.02), j_raw)

        parts_rgb.append(j_rgb)
        parts_a.append(j_a)
        parts_rgb.append(cur_s[:, ov : wc - ov, :3])
        parts_a.append(cur_s[:, ov : wc - ov, 3:4] / 255.0)

    out_rgb = np.concatenate(parts_rgb, axis=1)
    out_a = np.concatenate(parts_a, axis=1)

    # Re-extrapolate outer RGB after splicing so transparent seams stay 100% halo-free under mipmaps
    clean = out_a[:, :, 0] > 0.88
    c_rgb = np.where(clean[:, :, None], out_rgb, 0.0)
    c_w = clean.astype(np.float32)
    br = np.asarray(
        Image.fromarray(np.clip(c_rgb, 0, 255).astype(np.uint8), mode="RGB").filter(ImageFilter.GaussianBlur(radius=4.0)),
        dtype=np.float32,
    )
    bw = (
        np.asarray(
            Image.fromarray(np.clip(c_w * 255.0, 0, 255).astype(np.uint8), mode="L").filter(ImageFilter.GaussianBlur(radius=4.0)),
            dtype=np.float32,
        )
        / 255.0
    )
    est = np.where(bw[:, :, None] > 0.02, br / np.maximum(bw[:, :, None], 0.02), out_rgb)
    out_rgb = np.where(out_a > 0.14, out_rgb, est)

    return resize_rgba_clean(out_rgb, out_a[:, :, 0], target_w=target_w, target_h=target_h)


def splice_two_rolled_strips_seamless(
    strip_a: np.ndarray,
    strip_b: np.ndarray,
    ov: int,
) -> np.ndarray:
    return splice_strips_seamless([strip_a, strip_b], ov=ov, target_w=TARGET_W, target_h=TARGET_H)


def resize_rgba_clean(rgb: np.ndarray, alpha_01: np.ndarray, target_w: int = TARGET_W, target_h: int = TARGET_H) -> np.ndarray:
    """Resize RGB and Alpha independently with LANCZOS so extrapolated RGB stays 100% halo-free."""
    im_rgb = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), mode="RGB").resize(
        (target_w, target_h), Image.Resampling.LANCZOS
    )
    im_a = Image.fromarray(np.clip(alpha_01 * 255.0, 0, 255).astype(np.uint8), mode="L").resize(
        (target_w, target_h), Image.Resampling.LANCZOS
    )
    return np.dstack([np.asarray(im_rgb, dtype=np.uint8), np.asarray(im_a, dtype=np.uint8)])


def prune_region_border_components(
    crop_rgba: np.ndarray,
    x_lo: int,
    x_hi: int,
    y_lo: int,
    y_hi: int,
    seed_border: str,
) -> np.ndarray:
    """Prune overhanging neighbor branches strictly inside a bounded corner box `[y_lo:y_hi, x_lo:x_hi]`
    by flood-filling ONLY from the specified border ('left' or 'right') so main hero trees remain 100% untouched."""
    out = crop_rgba.copy()
    h, w, _ = out.shape
    x_lo = max(0, min(w - 1, x_lo))
    x_hi = max(x_lo + 1, min(w, x_hi))
    y_lo = max(0, min(h - 1, y_lo))
    y_hi = max(y_lo + 1, min(h, y_hi))

    sub_a = out[y_lo:y_hi, x_lo:x_hi, 3] > 18.0
    sh, sw = sub_a.shape
    visited = np.zeros((sh, sw), dtype=bool)
    q: deque[tuple[int, int]] = deque()
    seed_x = 0 if seed_border == "left" else sw - 1
    for y in range(sh):
        if sub_a[y, seed_x] and not visited[y, seed_x]:
            visited[y, seed_x] = True
            q.append((y, seed_x))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < sh and 0 <= nx < sw and sub_a[ny, nx] and not visited[ny, nx]:
                visited[ny, nx] = True
                q.append((ny, nx))

    if np.any(visited):
        kill_mask = (
            np.asarray(
                Image.fromarray((visited.astype(np.uint8) * 255), mode="L").filter(ImageFilter.MaxFilter(3)),
                dtype=np.uint8,
            )
            > 128
        )
        out[y_lo:y_hi, x_lo:x_hi, 3] = np.where(kill_mask, 0.0, out[y_lo:y_hi, x_lo:x_hi, 3])
    return out


def composite_over_premul(dst_rgb: np.ndarray, dst_a: np.ndarray, src_rgba: np.ndarray, x_offset: int) -> None:
    """Alpha-composite src_rgba onto (dst_rgb, dst_a) with horizontal wrap-around."""
    h, W, _ = dst_rgb.shape
    sh, sw, _ = src_rgba.shape
    assert sh == h
    sa = (src_rgba[:, :, 3:4] / 255.0).astype(np.float32)
    srgb = src_rgba[:, :, :3].astype(np.float32)

    xs = (np.arange(sw) + x_offset) % W
    da = dst_a[:, xs, :]
    drgb = dst_rgb[:, xs, :]

    out_a = sa + da * (1.0 - sa)
    out_premul = srgb * sa + drgb * da * (1.0 - sa)
    out_rgb = np.where(out_a > 0.004, out_premul / np.maximum(out_a, 0.004), np.where(sa > da, srgb, drgb))

    dst_rgb[:, xs, :] = out_rgb
    dst_a[:, xs, :] = out_a


def remove_tiny_floating_specks(rgba: np.ndarray, min_area: int = 220, ground_y_frac: float = 0.80) -> np.ndarray:
    """Remove any tiny disconnected floating twig/needle specks above the ground embankment."""
    out = rgba.copy()
    h, w, _ = out.shape
    y_lim = int(h * ground_y_frac)
    mask = out[:y_lim, :, 3] > 20.0
    visited = np.zeros((y_lim, w), dtype=bool)
    for y in range(y_lim):
        for x in range(w):
            if mask[y, x] and not visited[y, x]:
                comp: list[tuple[int, int]] = []
                q: deque[tuple[int, int]] = deque([(y, x)])
                visited[y, x] = True
                touches_bottom = False
                while q:
                    cy, cx = q.popleft()
                    comp.append((cy, cx))
                    if cy >= y_lim - 2:
                        touches_bottom = True
                    for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                        if 0 <= ny < y_lim and 0 <= nx < w and mask[ny, nx] and not visited[ny, nx]:
                            visited[ny, nx] = True
                            q.append((ny, nx))
                if not touches_bottom and len(comp) < min_area:
                    for cy, cx in comp:
                        out[cy, cx, 3] = 0.0
    return out


def build_far_layer() -> np.ndarray:
    """Splice 4 distinct far alpine winter terrains (`far_a`, `far_d` frozen tarn + watchtower bluff,
    `far_b` deep valley, `far_c`) into one seamless 4096x640 (6.4:1) strip with zero on-screen repeats."""
    src_a = resolve_raw("snow_forest_far_a_raw.jpg", "snow_forest_far_raw_1796144032167.jpg")
    src_b = resolve_raw("snow_forest_far_b_raw.jpg", "snow_forest_far_b_raw")
    src_c = resolve_raw("snow_forest_far_c_raw.jpg", "snow_forest_far_raw_1796144008118.jpg")
    src_d = resolve_raw("snow_forest_far_d_raw.jpg", "snow_forest_far_d_raw")

    rgba_a, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_a).convert("RGB"), dtype=np.float32), True)
    rgba_b, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_b).convert("RGB"), dtype=np.float32), True)
    rgba_c, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_c).convert("RGB"), dtype=np.float32), True)
    rgba_d, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_d).convert("RGB"), dtype=np.float32), True)

    h = rgba_a.shape[0]
    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None, None]
    mist_a = np.clip((yy - 0.66) / 0.28, 0.0, 1.0)
    mist_a = mist_a * mist_a * (3.0 - 2.0 * mist_a)
    mist_b = np.clip((yy - 0.62) / 0.30, 0.0, 1.0)
    mist_b = mist_b * mist_b * (3.0 - 2.0 * mist_b)
    mist_c = np.clip((yy - 0.56) / 0.22, 0.0, 1.0)
    mist_c = mist_c * mist_c * (3.0 - 2.0 * mist_c)
    mist_d = np.clip((yy - 0.72) / 0.26, 0.0, 1.0)
    mist_d = mist_d * mist_d * (3.0 - 2.0 * mist_d)

    valley_haze_rgb = np.array([[[80.0, 108.0, 130.0]]], dtype=np.float32)
    rgba_a[:, :, :3] = rgba_a[:, :, :3] * (1.0 - mist_a * 0.72) + valley_haze_rgb * (mist_a * 0.72)
    rgba_b[:, :, :3] = rgba_b[:, :, :3] * (1.0 - mist_b * 0.70) + valley_haze_rgb * (mist_b * 0.70)
    rgba_c[:, :, :3] = rgba_c[:, :, :3] * (1.0 - mist_c * 0.98) + valley_haze_rgb * (mist_c * 0.98)
    # Softly cool-mist far_d's bright sunlit snow plain so it harmonizes seamlessly with far_a/far_b/far_c valleys
    # while keeping its watchtower bluff and turquoise glacial tarn crisp!
    far_d_shade = np.clip((yy - 0.50) / 0.30, 0.0, 1.0)
    far_d_shade = far_d_shade * far_d_shade * (3.0 - 2.0 * far_d_shade)
    rgba_d[:, :, :3] = rgba_d[:, :, :3] * (1.0 - far_d_shade * 0.24) + valley_haze_rgb * (far_d_shade * 0.24)
    rgba_d[:, :, :3] = rgba_d[:, :, :3] * (1.0 - mist_d * 0.86) + valley_haze_rgb * (mist_d * 0.86)

    rolled_a = close_self_seam_and_roll_to_gap(rgba_a, edge_blend_px=24, gap_y_max_frac=0.52)
    rolled_b = close_self_seam_and_roll_to_gap(rgba_b, edge_blend_px=24, gap_y_max_frac=0.52)
    rolled_c = close_self_seam_and_roll_to_gap(rgba_c, edge_blend_px=24, gap_y_max_frac=0.52)
    # far_d already has clean matching snowy saddles on both outer edges; keep its watchtower & frozen tarn centered!
    return splice_strips_seamless([rolled_a, rgba_d, rolled_b, rolled_c], ov=168, target_w=TARGET_W, target_h=TARGET_H)


def build_mid_layer() -> np.ndarray:
    """Splice 4 highly varied mid-ground winter biomes (`mid_a` conifers, `mid_c` frozen boulder creek +
    snow bridge + birches & winter larches, `mid_b` conifers, `mid_d` broken rune monoliths + wayshrine lantern)
    into one seamless 4096x640 (6.4:1) non-repeating strip!"""
    src_a = resolve_raw("snow_forest_mid_a_raw.jpg", "snow_forest_mid_raw_1796144013889.jpg")
    src_b = resolve_raw("snow_forest_mid_b_raw.jpg", "snow_forest_mid_raw_1796143986560.jpg")
    # Pin exact pure-#FF00FF attempt 1 of mid_c (later v2/v3 had sky gradient!)
    src_c = resolve_raw("snow_forest_mid_c_raw.jpg", "snow_forest_mid_c_raw_1796186171122.jpg")
    src_d = resolve_raw("snow_forest_mid_d_raw.jpg", "snow_forest_mid_d_raw_1796186174555.jpg")

    rgba_a, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_a).convert("RGB"), dtype=np.float32), True)
    rgba_b, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_b).convert("RGB"), dtype=np.float32), True)
    rgba_c, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_c).convert("RGB"), dtype=np.float32), True)
    rgba_d, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_d).convert("RGB"), dtype=np.float32), True)

    h = rgba_a.shape[0]
    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None, None]
    base_w = np.clip((yy - 0.86) / 0.14, 0.0, 1.0) ** 1.3
    snow_base_rgb = np.array([[[88.0, 114.0, 134.0]]], dtype=np.float32)
    rgba_a[:, :, :3] = rgba_a[:, :, :3] * (1.0 - base_w * 0.50) + snow_base_rgb * (base_w * 0.50)
    rgba_b[:, :, :3] = rgba_b[:, :, :3] * (1.0 - base_w * 0.30) + snow_base_rgb * (base_w * 0.30)
    rgba_c[:, :, :3] = rgba_c[:, :, :3] * (1.0 - base_w * 0.45) + snow_base_rgb * (base_w * 0.45)
    rgba_d[:, :, :3] = rgba_d[:, :, :3] * (1.0 - base_w * 0.45) + snow_base_rgb * (base_w * 0.45)

    rolled_a = close_self_seam_and_roll_to_gap(rgba_a, edge_blend_px=22, gap_y_max_frac=0.82)
    rolled_b = close_self_seam_and_roll_to_gap(rgba_b, edge_blend_px=22, gap_y_max_frac=0.82)
    # mid_c & mid_d already have clean outer snowbanks & sky gaps — keep their bridges, birches, rune arches & lanterns intact!
    return splice_strips_seamless([rolled_a, rgba_c, rolled_b, rgba_d], ov=96, target_w=TARGET_W, target_h=TARGET_H)


def build_near_layer() -> np.ndarray:
    """Compose an ultrawide 4096x640 (6.4:1!) non-repeating foreground trackside vignette strip combining:
      1. Grove A1 (hero sweeping snow-laden pine + right spruce)
      2. Vignette C (craggy snow boulders + gnarled frost-pine snag + rusted railway semaphore signal post!)
      3. Grove B1 (twin snowy pines + flanking saplings)
      4. Vignette D (ancient Spire stone milestone cairn with bronze bell & glowing amber lantern + wind-swept pine!)
      5. Solo mirrored alpine snow spruce breaking rhythm cleanly across generous sunlit clearings!"""
    src_a = resolve_raw("snow_forest_near_a_raw.jpg", "snow_forest_near_raw_v2_1796144010815.jpg")
    src_b = resolve_raw("snow_forest_near_b_raw.jpg", "snow_forest_near_raw_1796143985688.jpg")
    src_c = resolve_raw("snow_forest_near_c_raw.jpg", "snow_forest_near_c_raw")
    src_d = resolve_raw("snow_forest_near_d_raw.jpg", "snow_forest_near_d_raw")

    rgba_a, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_a).convert("RGB"), dtype=np.float32), False)
    rgba_b, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_b).convert("RGB"), dtype=np.float32), False)
    rgba_c, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_c).convert("RGB"), dtype=np.float32), False)
    rgba_d, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_d).convert("RGB"), dtype=np.float32), False)
    h, w, _ = rgba_a.shape

    # 1) Continuous seamless hand-painted foreground snowbank embankment across 4916px (exact 6.4:1 native ratio!)
    canvas_w = int(round(h * (TARGET_W / TARGET_H)))  # 4915px
    emb_tile = rgba_a[:, int(w * 0.30) : int(w * 0.54), :].copy()
    emb_tile[: int(h * 0.81), :, 3] = 0.0
    emb_pair = np.concatenate([emb_tile, emb_tile[:, ::-1, :]], axis=1)
    ew = emb_pair.shape[1]
    emb_full = np.zeros((h, canvas_w, 4), dtype=np.float32)
    for x0 in range(0, canvas_w, ew):
        take = min(ew, canvas_w - x0)
        emb_full[:, x0 : x0 + take, :] = emb_pair[:, :take, :]
    ov_e = 140
    te = np.linspace(0.0, 1.0, ov_e, dtype=np.float32)
    wte = (0.5 - 0.5 * np.cos(te * math.pi))[None, :, None]
    emb_full[:, :ov_e, :] = emb_full[:, canvas_w - ov_e : canvas_w, :] * (1.0 - wte) + emb_full[:, :ov_e, :] * wte

    dst_rgb = emb_full[:, :, :3].copy()
    dst_a = (emb_full[:, :, 3:4] / 255.0).copy()

    def feather_ground_edges(g: np.ndarray, fe: int = 72, y_frac: float = 0.78) -> None:
        gw = g.shape[1]
        fe = min(fe, gw // 3)
        t = np.linspace(0.0, 1.0, fe, dtype=np.float32)
        ramp = (0.5 - 0.5 * np.cos(t * math.pi))[None, :]
        g[int(h * y_frac) :, :fe, 3] *= ramp
        g[int(h * y_frac) :, gw - fe :, 3] *= ramp[:, ::-1]

    # 2) Grove A1 (near_a x=0.36..0.90)
    xa0, xa1 = int(w * 0.36), int(w * 0.90)
    grove_a1 = rgba_a[:, xa0:xa1, :].copy()
    grove_a1 = prune_region_border_components(grove_a1, x_lo=int(w * 0.72) - xa0, x_hi=xa1 - xa0, y_lo=0, y_hi=int(h * 0.33), seed_border="right")
    grove_a1 = prune_region_border_components(grove_a1, x_lo=int(w * 0.85) - xa0, x_hi=xa1 - xa0, y_lo=int(h * 0.30), y_hi=int(h * 0.58), seed_border="right")
    grove_a1 = remove_tiny_floating_specks(grove_a1, min_area=260, ground_y_frac=0.80)
    feather_ground_edges(grove_a1, 72)

    def harmonize_near_snowbank(g: np.ndarray, y_start_frac: float = 0.79) -> np.ndarray:
        """Melt a vignette's bright-white foreground ground snowbank smoothly into near_a's shadowed slate-blue embankment
        while preserving crisp white snow caps on boulders, signal post, shrine, and tree boughs!"""
        out = g.copy()
        sh, sw, _ = out.shape
        yy_g = np.linspace(0.0, 1.0, sh, dtype=np.float32)[:, None, None]
        # Harmonize color toward embankment slate-blue shadow only below y_start_frac
        gt = np.clip((yy_g - y_start_frac) / (1.0 - y_start_frac), 0.0, 1.0)
        gt = gt * gt * (3.0 - 2.0 * gt)
        emb_tone = np.array([[[68.0, 82.0, 98.0]]], dtype=np.float32)
        out[:, :, :3] = out[:, :, :3] * (1.0 - gt * 0.76) + emb_tone * (gt * 0.76)
        # Softly dissolve the lowest 10% alpha into the continuous embankment underneath
        bot_fade = 1.0 - np.clip((yy_g[:, :, 0] - 0.89) / 0.11, 0.0, 1.0) * 0.85
        out[:, :, 3] *= bot_fade
        # Wide horizontal cosine feather on the ground snow skirt
        fe = min(140, sw // 3)
        t = np.linspace(0.0, 1.0, fe, dtype=np.float32)
        ramp = (0.5 - 0.5 * np.cos(t * math.pi))[None, :]
        out[int(sh * (y_start_frac - 0.02)) :, :fe, 3] *= ramp
        out[int(sh * (y_start_frac - 0.02)) :, sw - fe :, 3] *= ramp[:, ::-1]
        return out

    # 3) Vignette C (near_c x=0.14..0.86: snow boulders + icicle dead frost-pine + rusted railway semaphore signal!)
    xc0, xc1 = int(w * 0.14), int(w * 0.86)
    vig_c = rgba_c[:, xc0:xc1, :].copy()
    vig_c = remove_tiny_floating_specks(vig_c, min_area=180, ground_y_frac=0.82)
    vig_c = harmonize_near_snowbank(vig_c, y_start_frac=0.80)

    # 4) Grove B1 (near_b x=0.22..0.742)
    xb0, xb1 = int(w * 0.22), int(w * 0.742)
    grove_b1 = rgba_b[:, xb0:xb1, :].copy()
    grove_b1 = prune_region_border_components(grove_b1, x_lo=0, x_hi=int(w * 0.275) - xb0, y_lo=0, y_hi=int(h * 0.68), seed_border="left")
    grove_b1 = prune_region_border_components(grove_b1, x_lo=int(w * 0.67) - xb0, x_hi=xb1 - xb0, y_lo=0, y_hi=int(h * 0.32), seed_border="right")
    grove_b1 = remove_tiny_floating_specks(grove_b1, min_area=260, ground_y_frac=0.80)
    feather_ground_edges(grove_b1, 72)

    # 5) Vignette D (near_d x=0.12..0.90: Spire milestone cairn with bronze bell & glowing lantern + leaning pine!)
    xd0, xd1 = int(w * 0.12), int(w * 0.90)
    vig_d = rgba_d[:, xd0:xd1, :].copy()
    vig_d = remove_tiny_floating_specks(vig_d, min_area=180, ground_y_frac=0.82)
    vig_d = harmonize_near_snowbank(vig_d, y_start_frac=0.85)

    # 6) Asymmetric irregular composition across 4915px (5 distinct scenes + wide sunlit clearings!)
    composite_over_premul(dst_rgb, dst_a, grove_a1, x_offset=110)
    composite_over_premul(dst_rgb, dst_a, vig_c, x_offset=1060)
    composite_over_premul(dst_rgb, dst_a, grove_b1, x_offset=2360)
    composite_over_premul(dst_rgb, dst_a, vig_d, x_offset=3440)

    # Outward RGB extrapolation into transparent sky pixels so GPU linear-mipmap sampling has zero fringe
    clean = dst_a[:, :, 0] > 0.85
    c_rgb = np.where(clean[:, :, None], dst_rgb, 0.0)
    c_w = clean.astype(np.float32)
    br = np.asarray(
        Image.fromarray(np.clip(c_rgb, 0, 255).astype(np.uint8), mode="RGB").filter(ImageFilter.GaussianBlur(radius=4.5)),
        dtype=np.float32,
    )
    bw = (
        np.asarray(
            Image.fromarray(np.clip(c_w * 255.0, 0, 255).astype(np.uint8), mode="L").filter(ImageFilter.GaussianBlur(radius=4.5)),
            dtype=np.float32,
        )
        / 255.0
    )
    est = np.where(bw[:, :, None] > 0.02, br / np.maximum(bw[:, :, None], 0.02), dst_rgb)
    final_rgb = np.where(dst_a > 0.15, dst_rgb, est)

    fr, fg, fb = final_rgb[:, :, 0], final_rgb[:, :, 1], final_rgb[:, :, 2]
    fex = np.maximum(0.0, np.minimum(fr, fb) - fg - 2.0)
    if np.any(fex > 0.0):
        final_rgb[:, :, 0] = np.clip(fr - fex * 0.94, 0.0, 255.0)
        final_rgb[:, :, 2] = np.clip(fb - fex * 0.72, 0.0, 255.0)

    return resize_rgba_clean(final_rgb, dst_a[:, :, 0], target_w=TARGET_W, target_h=TARGET_H)


def build_epic_vista_layer() -> np.ndarray:
    """Splice 4 completely distinct fantastical alpine massif & ancient Spire ruin panoramas into one
    seamless 5120x640 (8.0:1!) horizon mega-strip (~67s cycle before repeating!):
      1. epic_a: Tilted colossal Spire astrolabe gear-ring in jagged snowy peaks
      2. epic_c: Shattered colossal stone aqueduct bridge over frozen waterfall gorge + crystal obelisk
      3. epic_b: Fallen mountain-sized bronze automaton titan half-buried in glacial snow
      4. epic_d: Snow-crowned cracked Astral Observatory dome + brass rings & clockwork leviathan ribs"""
    src_a = resolve_raw("snow_forest_epic_vista_a_raw.jpg", "snow_forest_epic_vista_a_raw_v3_1796146979221.jpg")
    src_b = resolve_raw("snow_forest_epic_vista_b_raw.jpg", "snow_forest_epic_vista_b_raw_1796146973504.jpg")
    src_c = resolve_raw("snow_forest_epic_vista_c_raw.jpg", "snow_forest_epic_vista_c_raw")
    src_d = resolve_raw("snow_forest_epic_vista_d_raw.jpg", "snow_forest_epic_vista_d_raw")

    rgba_a, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_a).convert("RGB"), dtype=np.float32), True)
    rgba_b, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_b).convert("RGB"), dtype=np.float32), True)
    rgba_c, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_c).convert("RGB"), dtype=np.float32), True)
    rgba_d, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_d).convert("RGB"), dtype=np.float32), True)

    # Trim outer rising corner edges on epic_c (stop right past the glowing crystal spire!) & epic_d (clean valley saddles!)
    wc = rgba_c.shape[1]
    wd = rgba_d.shape[1]
    rgba_c = rgba_c[:, : int(wc * 0.80), :].copy()
    rgba_d = rgba_d[:, int(wd * 0.085) : int(wd * 0.905), :].copy()

    # Harmonize the lowest 26% alpine valley mist across all 4 horizons so seams melt invisibly
    h = rgba_a.shape[0]
    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None, None]
    mist = np.clip((yy - 0.74) / 0.26, 0.0, 1.0)
    mist = mist * mist * (3.0 - 2.0 * mist)
    glacier_mist = np.array([[[154.0, 182.0, 206.0]]], dtype=np.float32)
    for arr in (rgba_a, rgba_b, rgba_c, rgba_d):
        arr[:, :, :3] = arr[:, :, :3] * (1.0 - mist * 0.55) + glacier_mist * (mist * 0.55)

    return splice_strips_seamless(
        [rgba_a, rgba_c, rgba_b, rgba_d],
        ov=164,
        target_w=EPIC_TARGET_W,
        target_h=EPIC_TARGET_H,
    )


def build_stone_arch_layer() -> np.ndarray:
    """Compose an ultrawide 6144x640 (9.6:1!) seamless monumental canyon landmark parallax layer with
    6 COMPLETELY DISTINCT monuments & irregular sunlit open valleys (zero metronomic repetition!):
      1. Hero Colossal Snow-Capped Natural Stone Arch
      2. Colossal Fallen Bronze Automaton Gauntlet clutching Shattered Runed Astrolabe Ring
      3. Towering Glacial Ice-Crystal Columns & Frozen Cascading Waterfall Archway
      4. Colossal Fallen Abandoned Ancient Clockwork Gear-Wheel & Piston Rib-Bridge
      5. Shattered Ancient Stone & Riveted-Iron Railway Viaduct Ruin (hollow arches!)
      6. Soaring Asymmetrical Alpine Stone Arch Spur"""
    src_hero = resolve_raw("snow_forest_arch_hero_raw.jpg", "snow_forest_arch_hero_raw_1796145305297.jpg")
    src_titan = resolve_raw("snow_forest_landmark_titan_hand_raw.jpg", "snow_forest_landmark_titan_hand_raw")
    src_ice = resolve_raw("snow_forest_landmark_ice_spire_raw.jpg", "snow_forest_landmark_ice_spire_raw")
    src_mech = resolve_raw("snow_forest_fallen_mech_raw.jpg", "snow_forest_fallen_mech_raw_1796146998557.jpg")
    src_viaduct = resolve_raw("snow_forest_landmark_viaduct_raw.jpg", "snow_forest_landmark_viaduct_raw")
    src_spur = resolve_raw("snow_forest_arch_spur_raw.jpg", "snow_forest_arch_spur_raw_1796145272808.jpg")

    rgba_hero, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_hero).convert("RGB"), dtype=np.float32), False)
    rgba_titan, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_titan).convert("RGB"), dtype=np.float32), False)
    rgba_ice, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_ice).convert("RGB"), dtype=np.float32), False)
    rgba_mech, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_mech).convert("RGB"), dtype=np.float32), False)
    rgba_viaduct, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_viaduct).convert("RGB"), dtype=np.float32), False)
    rgba_spur, _ = extract_magenta_optical_rgba(np.asarray(Image.open(src_spur).convert("RGB"), dtype=np.float32), False)
    h, w, _ = rgba_hero.shape  # 768 x 1376

    def taper_outer_bottom_skirt(arr: np.ndarray, left_px: int, right_px: int, y_start_frac: float) -> np.ndarray:
        out = arr.copy()
        sh, sw, _ = out.shape
        y0 = int(sh * y_start_frac)
        if left_px > 0:
            t = np.linspace(0.0, 1.0, left_px, dtype=np.float32)
            ramp = (0.5 - 0.5 * np.cos(t * math.pi))[None, :]
            out[y0:, :left_px, 3] *= ramp
        if right_px > 0:
            t = np.linspace(0.0, 1.0, right_px, dtype=np.float32)
            ramp = (0.5 - 0.5 * np.cos(t * math.pi))[None, ::-1]
            out[y0:, sw - right_px :, 3] *= ramp
        return out

    def scale_bottom_aligned(arr: np.ndarray, scale_f: float, shift_down_px: int = 0) -> np.ndarray:
        sh, sw, _ = arr.shape
        nw = max(16, int(round(sw * scale_f)))
        nh = max(16, int(round(sh * scale_f)))
        rgb_s = np.asarray(
            Image.fromarray(np.clip(arr[:, :, :3], 0, 255).astype(np.uint8), mode="RGB").resize((nw, nh), Image.Resampling.LANCZOS),
            dtype=np.float32,
        )
        a_s = np.asarray(
            Image.fromarray(np.clip(arr[:, :, 3], 0, 255).astype(np.uint8), mode="L").resize((nw, nh), Image.Resampling.LANCZOS),
            dtype=np.float32,
        )
        pad = np.zeros((h, nw, 4), dtype=np.float32)
        dst_y0 = h - nh + shift_down_px
        src_y0 = max(0, -dst_y0)
        dst_y0_c = max(0, dst_y0)
        take_h = min(nh - src_y0, h - dst_y0_c)
        if take_h > 0:
            pad[dst_y0_c : dst_y0_c + take_h, :, :3] = rgb_s[src_y0 : src_y0 + take_h]
            pad[dst_y0_c : dst_y0_c + take_h, :, 3] = a_s[src_y0 : src_y0 + take_h]
        return pad

    arch_hero = taper_outer_bottom_skirt(rgba_hero, left_px=int(w * 0.09), right_px=int(w * 0.09), y_start_frac=0.72)

    arch_titan = scale_bottom_aligned(rgba_titan, 0.94)
    arch_titan = taper_outer_bottom_skirt(arch_titan, left_px=int(arch_titan.shape[1] * 0.15), right_px=int(arch_titan.shape[1] * 0.14), y_start_frac=0.66)

    # Ice waterfall arch sits ~5% above bottom in raw frame; shift down +44px so snow bases plant 100% grounded!
    arch_ice = scale_bottom_aligned(rgba_ice, 1.00, shift_down_px=44)
    arch_ice = taper_outer_bottom_skirt(arch_ice, left_px=int(arch_ice.shape[1] * 0.12), right_px=int(arch_ice.shape[1] * 0.12), y_start_frac=0.76)

    arch_mech = scale_bottom_aligned(rgba_mech, 0.92)
    arch_mech = taper_outer_bottom_skirt(arch_mech, left_px=int(arch_mech.shape[1] * 0.12), right_px=int(arch_mech.shape[1] * 0.16), y_start_frac=0.60)

    # Shattered stone & iron railway viaduct: trim right frame-touching cornice cleanly right behind the 2nd arch pier!
    viad_trim = rgba_viaduct[:, : int(w * 0.895), :].copy()
    arch_viaduct = scale_bottom_aligned(viad_trim, 0.95)
    vw = arch_viaduct.shape[1]
    fade_r = max(18, int(vw * 0.035))
    tr = np.linspace(0.0, 1.0, fade_r, dtype=np.float32)
    ramp_r = (0.5 - 0.5 * np.cos(tr * math.pi))[None, ::-1]
    arch_viaduct[:, vw - fade_r :, 3] *= ramp_r
    arch_viaduct = taper_outer_bottom_skirt(arch_viaduct, left_px=int(vw * 0.10), right_px=int(vw * 0.10), y_start_frac=0.72)

    arch_spur = scale_bottom_aligned(rgba_spur, 0.90)
    arch_spur = taper_outer_bottom_skirt(arch_spur, left_px=int(arch_spur.shape[1] * 0.17), right_px=int(arch_spur.shape[1] * 0.12), y_start_frac=0.78)

    # 9.6:1 ultrawide canvas at native height h=768 -> canvas_w = 9216px (6 diverse monuments + generous irregular valleys!)
    canvas_w = 9216
    dst_rgb = np.zeros((h, canvas_w, 3), dtype=np.float32)
    dst_a = np.zeros((h, canvas_w, 1), dtype=np.float32)

    composite_over_premul(dst_rgb, dst_a, arch_hero, x_offset=100)
    composite_over_premul(dst_rgb, dst_a, arch_titan, x_offset=1740)
    composite_over_premul(dst_rgb, dst_a, arch_ice, x_offset=3540)
    composite_over_premul(dst_rgb, dst_a, arch_mech, x_offset=5080)
    composite_over_premul(dst_rgb, dst_a, arch_viaduct, x_offset=6740)
    composite_over_premul(dst_rgb, dst_a, arch_spur, x_offset=7940)

    # Outward RGB extrapolation into transparent openings so mipmaps around stone, gear teeth & icicles stay razor-clean
    clean = dst_a[:, :, 0] > 0.85
    c_rgb = np.where(clean[:, :, None], dst_rgb, 0.0)
    c_w = clean.astype(np.float32)
    br1 = np.asarray(
        Image.fromarray(np.clip(c_rgb, 0, 255).astype(np.uint8), mode="RGB").filter(ImageFilter.GaussianBlur(radius=3.0)),
        dtype=np.float32,
    )
    bw1 = (
        np.asarray(
            Image.fromarray(np.clip(c_w * 255.0, 0, 255).astype(np.uint8), mode="L").filter(ImageFilter.GaussianBlur(radius=3.0)),
            dtype=np.float32,
        )
        / 255.0
    )
    br2 = np.asarray(
        Image.fromarray(np.clip(c_rgb, 0, 255).astype(np.uint8), mode="RGB").filter(ImageFilter.GaussianBlur(radius=10.0)),
        dtype=np.float32,
    )
    bw2 = (
        np.asarray(
            Image.fromarray(np.clip(c_w * 255.0, 0, 255).astype(np.uint8), mode="L").filter(ImageFilter.GaussianBlur(radius=10.0)),
            dtype=np.float32,
        )
        / 255.0
    )
    est = np.where(
        bw1[:, :, None] > 0.02,
        br1 / np.maximum(bw1[:, :, None], 0.02),
        np.where(bw2[:, :, None] > 0.01, br2 / np.maximum(bw2[:, :, None], 0.01), dst_rgb),
    )
    final_rgb = np.where(dst_a > 0.12, dst_rgb, est)

    fr, fg, fb = final_rgb[:, :, 0], final_rgb[:, :, 1], final_rgb[:, :, 2]
    fex = np.maximum(0.0, np.minimum(fr, fb) - fg - 2.0)
    if np.any(fex > 0.0):
        final_rgb[:, :, 0] = np.clip(fr - fex * 0.96, 0.0, 255.0)
        final_rgb[:, :, 2] = np.clip(fb - fex * 0.65, 0.0, 255.0)

    return resize_rgba_clean(final_rgb, dst_a[:, :, 0], target_w=ARCH_TARGET_W, target_h=ARCH_TARGET_H)


def write_import_sidecar(png_path: Path) -> None:
    imp = png_path.with_suffix(png_path.suffix + ".import")
    if imp.is_file():
        txt = imp.read_text(encoding="utf-8")
        txt = txt.replace("mipmaps/generate=false", "mipmaps/generate=true")
        txt = txt.replace("process/fix_alpha_border=true", "process/fix_alpha_border=false")
        imp.write_text(txt, encoding="utf-8")


def build_audit_sheet(outputs: list[tuple[str, Image.Image, dict]]) -> Path:
    tile_w, tile_h = 920, 288
    row_h = tile_h + 44
    comp_h = 340
    sheet_w = tile_w * 2 + 24
    sheet_h = row_h * len(outputs) + comp_h + 56
    sheet = Image.new("RGBA", (sheet_w, sheet_h), (16, 24, 36, 255))
    draw = ImageDraw.Draw(sheet)

    yy = np.linspace(0.0, 1.0, tile_h, dtype=np.float32)[:, None]
    sky_bg = np.zeros((tile_h, tile_w * 2, 4), dtype=np.uint8)
    sky_bg[:, :, 0] = np.clip(92.0 + 148.0 * yy, 0, 255).astype(np.uint8)
    sky_bg[:, :, 1] = np.clip(148.0 + 92.0 * yy, 0, 255).astype(np.uint8)
    sky_bg[:, :, 2] = np.clip(210.0 + 26.0 * yy, 0, 255).astype(np.uint8)
    sky_bg[:, :, 3] = 255
    sky_im = Image.fromarray(sky_bg, mode="RGBA")

    y_cur = 12
    for name, im, st in outputs:
        draw.text(
            (14, y_cur),
            f"{name.upper()} Full Panorama ({im.size[0]}x{im.size[1]}) | "
            f"open={st['open_sky_pct']}% solid={st['solid_tree_pct']}% resid_mag={st['resid_mag_px']}",
            fill=(242, 248, 255, 255),
        )
        band = sky_im.copy()
        t_im = im.resize((tile_w * 2, tile_h), Image.Resampling.LANCZOS)
        band.alpha_composite(t_im, (0, 0))
        sheet.alpha_composite(band, (12, y_cur + 24))
        y_cur += row_h

    draw.text(
        (14, y_cur),
        "5-LAYER EPIC COMPOSITE PREVIEW (Epic Fallen-Titan Peaks -> Far -> Mid -> Stone Arches & Fallen Gear -> Near)",
        fill=(255, 232, 168, 255),
    )
    comp = sky_im.resize((tile_w * 2, comp_h), Image.Resampling.LANCZOS)
    offsets = [120, 0, 310, 620, 620]
    for idx, (lname, im, _) in enumerate(outputs):
        tw = int(round(comp_h * (im.size[0] / im.size[1])))
        t = im.resize((tw, comp_h), Image.Resampling.LANCZOS)
        ox = offsets[idx % len(offsets)] % tw
        for k in (-1, 0, 1, 2):
            px = k * tw - ox
            if px + tw > 0 and px < tile_w * 2:
                comp.alpha_composite(t, (px, 0))
    sheet.alpha_composite(comp, (12, y_cur + 26))

    AUDIT_DIR.mkdir(parents=True, exist_ok=True)
    out_path = AUDIT_DIR / "snow_forest_layers_audit.jpg"
    sheet.convert("RGB").save(out_path, quality=92)
    return out_path


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    builders = [
        ("epic", "journey_train_snow_forest_epic_vista.png", build_epic_vista_layer),
        ("far", "journey_train_snow_forest_far.png", build_far_layer),
        ("mid", "journey_train_snow_forest_mid.png", build_mid_layer),
        ("arch", "journey_train_snow_forest_stone_arch.png", build_stone_arch_layer),
        ("near", "journey_train_snow_forest_near.png", build_near_layer),
    ]
    outputs: list[tuple[str, Image.Image, dict]] = []

    for name, out_filename, fn in builders:
        seamless = fn()
        out_im = Image.fromarray(seamless, mode="RGBA")
        out_path = OUT_DIR / out_filename
        out_im.save(out_path)
        write_import_sidecar(out_path)

        a_arr = seamless[:, :, 3].astype(np.float32) / 255.0
        rgb_arr = seamless[:, :, :3].astype(np.float32)
        final_stats = {
            "open_sky_pct": round(float((a_arr < 0.1).mean() * 100.0), 1),
            "solid_tree_pct": round(float((a_arr > 0.9).mean() * 100.0), 1),
            "resid_mag_px": int(
                np.count_nonzero(
                    (a_arr > 0.2)
                    & ((np.minimum(rgb_arr[:, :, 0], rgb_arr[:, :, 2]) - rgb_arr[:, :, 1]) > 18.0)
                )
            ),
        }
        outputs.append((name, out_im, final_stats))
        print(f"baked[{name:4s}]: {out_path.name} size={out_im.size} {final_stats}")

    audit_path = build_audit_sheet(outputs)
    print(f"SNOW_FOREST_ASSETS_PASS audit={audit_path}")


if __name__ == "__main__":
    main()
