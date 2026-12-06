"""Pack the 5 generated 16:9 full-bleed worlds into isotropic 2048x960 (32:15) runtime PNGs,
synthesize tailored 1024x480 RGBA flow + progressive paint_order maps, archive raw sources +
manifest.json, and generate a 3x2 visual grounding audit sheet alongside `ascii`!
"""
from __future__ import annotations

import argparse
import json
import math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageOps

HERE = Path(__file__).resolve().parent
REPO_ROOT = HERE.parents[1]
ROOM_OUT = REPO_ROOT / "images" / "rooms" / "imagination_beast"
SRC_OUT = REPO_ROOT / "source_assets" / "imagination_beast_worlds_20261204"
REALISM_WORK = HERE / "work" / "realism"
ART_DIR = Path(r"C:\Users\adner\.gemini\antigravity\brain\c77b32f4-0daa-4322-8104-90c9314f7d43")

TARGET_W, TARGET_H = 2048, 960
FLOW_W, FLOW_H = 1024, 480

# Selected winning first-hand 16:9 generations + isotropic vertical crop center (0.0=top, 1.0=bottom)
# Raising cy toward 0.90..1.00 cleanly lifts a ~58..61% 16:9 horizon to ~47..52% in 32:15 with ZERO squish!
WORLD_SPECS = {
    "collage": {
        "src": ART_DIR / "raw_collage_world_v3_1796383826804.jpg",
        "title": "02 · COLLAGE · Victorian Paper-Theatre Diorama",
        "cy": 0.90,
        "sky_center": (0.31, 0.16),
        "floor_darken": 0.06,
    },
    "picasso": {
        "src": ART_DIR / "raw_picasso_world_v2_1796383816679.jpg",
        "title": "03 · PICASSO · Synthetic Cubism Mediterranean Atelier",
        "cy": 0.96,
        "sky_center": (0.40, 0.14),
        "floor_darken": 0.04,
    },
    "inkwash": {
        "src": ART_DIR / "raw_inkwash_world_1796383826369.jpg",
        "title": "04 · INKWASH · Song-Yuan Splash-Ink Mountain Scroll",
        "cy": 0.60,  # preserves full gnarled pine crown + full cinnabar setting sun disc!
        "sky_center": (0.43, 0.12),
        "floor_darken": 0.18,  # gently deepen river floor so ivory ink whale & white HP bar pop
    },
    "aero": {
        "src": ART_DIR / "aero_v6_fusion_balanced_1796394631437.jpg",
        "title": "05 · AERO · Painterly Frutiger Aero Eco-Earth Lagoon (v6)",
        "cy": 1.00,
        "sky_center": (0.369, 0.165),
        "floor_darken": 0.00,
        "sapphire_floor_depth": 0.05,  # v6 already has deep cohesive v2 sea-glass water; whisper-light polish only!
        "split_horizon_src": 506 / 768.0,  # keep sky/globe/towers/bubbles 100% isotropic; gently tilt flat water only!
        "split_horizon_dst": 0.542,        # lifts horizon cleanly above 4P back-row feet (57.4%) matching shader eff_hor!
    },
    "maximalist": {
        "src": ART_DIR / "raw_maximalist_world_v2_1796383824081.jpg",
        "title": "06 · MAXIMALIST · Celestial Wunderkammer Rotunda",
        "cy": 0.98,  # lifts curved rotunda wainscoting cleanly above 4P back-row (57.4%)!
        "sky_center": (0.36, 0.22),
        "floor_darken": 0.00,
    },
    "realism": {
        "src": REPO_ROOT / "source_assets" / "imagination_beast_realism" / "realism_world_raw.jpg",
        "title": "08 · REALISM · Stormy North Atlantic Basalt Coast & Lighthouse",
        "cy": 0.50,
        "sky_center": (0.2923, 0.1118),  # auto-refined from exact packed lantern peak
        "floor_darken": 0.00,
        "iso_top_raw": 64,               # 100% isotropic sky/lighthouse/headland/waves; full 16:9 safe box untouched!
        "split_horizon_src": 479 / 768.0,  # exact wet dark charcoal basalt tidal shelf shoreline in 1376x768 raw
        "split_horizon_dst": 519 / 960.0,  # 0.5406 (~0.540), safely above 4P back-row feet (57.4%) by 32px!
        "left_donor_x": 42,              # clean non-mirrored basalt cliff & storm-sky flank donor
        "right_donor_offset": 420,       # clean non-mirrored open North Atlantic surf & rain flank donor
    },
}


def _hash2(x: np.ndarray, y: np.ndarray, seed: float) -> np.ndarray:
    h = np.sin(x * 127.1 + y * 311.7 + seed * 74.7) * 43758.5453123
    return h - np.floor(h)


def _vnoise(x: np.ndarray, y: np.ndarray, seed: float) -> np.ndarray:
    ix, iy = np.floor(x), np.floor(y)
    fx, fy = x - ix, y - iy
    ux = fx * fx * (3.0 - 2.0 * fx)
    uy = fy * fy * (3.0 - 2.0 * fy)
    a = _hash2(ix, iy, seed)
    b = _hash2(ix + 1, iy, seed)
    c = _hash2(ix, iy + 1, seed)
    d = _hash2(ix + 1, iy + 1, seed)
    return (a * (1.0 - ux) + b * ux) * (1.0 - uy) + (c * (1.0 - ux) + d * ux) * uy


def _gentle_floor_grade(rgb: np.ndarray, amount: float) -> np.ndarray:
    if amount <= 0.001:
        return rgb
    out = rgb.astype(np.float32)
    h = out.shape[0]
    yy = (np.arange(h, dtype=np.float32) + 0.5) / h
    # Smoothly darken lower floor band (y = 0.52..0.95) preserving hue saturation
    band = np.clip((yy - 0.50) / 0.22, 0.0, 1.0)
    band = band * band * (3.0 - 2.0 * band)
    scale = (1.0 - amount * band)[:, None, None]
    return np.clip(out * scale, 0.0, 255.0).astype(np.uint8)


def _sapphire_floor_polish(rgb: np.ndarray, amount: float, hor_y: float) -> np.ndarray:
    """Deepen bright turquoise mirror water slightly toward crisp glossy royal-cerulean blue
    (protecting blue channel & caustic sparkles) so white HP bars pop WITHOUT muddying into grey-teal."""
    if amount <= 0.001:
        return rgb
    out = rgb.astype(np.float32)
    h = out.shape[0]
    yy = (np.arange(h, dtype=np.float32) + 0.5) / h
    band = np.clip((yy - (hor_y + 0.015)) / 0.26, 0.0, 1.0)
    band = band * band * (3.0 - 2.0 * band)
    # Channel-weighted sapphire deepening: tame bright cyan-white red/green glare faster than royal blue!
    gain = np.stack([
        1.0 - amount * 1.45 * band,
        1.0 - amount * 0.92 * band,
        1.0 - amount * 0.22 * band,
    ], axis=-1)[:, None, :]
    return np.clip(out * gain, 0.0, 255.0).astype(np.uint8)


def _laplacian_blend(img_a: np.ndarray, img_b: np.ndarray, mask_a: np.ndarray, levels: int = 5) -> np.ndarray:
    """Burt-Adelson multi-band Laplacian pyramid blend (zero streaks, zero mirror ghosting)."""
    gp_a = [img_a.astype(np.float32)]
    gp_b = [img_b.astype(np.float32)]
    gp_m = [mask_a.astype(np.float32)]
    for _ in range(levels):
        gp_a.append(cv2.pyrDown(gp_a[-1]))
        gp_b.append(cv2.pyrDown(gp_b[-1]))
        gp_m.append(cv2.pyrDown(gp_m[-1]))

    lp_a = [gp_a[-1]]
    lp_b = [gp_b[-1]]
    for i in range(levels - 1, -1, -1):
        up_a = cv2.pyrUp(gp_a[i + 1], dstsize=(gp_a[i].shape[1], gp_a[i].shape[0]))
        up_b = cv2.pyrUp(gp_b[i + 1], dstsize=(gp_b[i].shape[1], gp_b[i].shape[0]))
        lp_a.append(gp_a[i] - up_a)
        lp_b.append(gp_b[i] - up_b)

    ls = []
    for i, (la, lb) in enumerate(zip(lp_a, lp_b)):
        gm = gp_m[levels - i]
        if gm.ndim == 2:
            gm = gm[:, :, None]
        ls.append(la * gm + lb * (1.0 - gm))

    out = ls[0]
    for i in range(1, len(ls)):
        out = cv2.pyrUp(out, dstsize=(ls[i].shape[1], ls[i].shape[0])) + ls[i]
    return np.clip(out, 0.0, 255.0)


def _fit_world_canvas(raw_im: Image.Image, spec: dict) -> Image.Image:
    if "iso_top_raw" in spec:
        # 100% isotropic upper sky/landmarks/waves with full vertical landmark framing + gentle pitch-tilt
        # on the flat lower floor ONLY + non-mirrored Laplacian multi-band ultrawide flanks!
        rw, rh = raw_im.size
        top_raw = int(spec["iso_top_raw"])
        src_hor_px = int(round(spec["split_horizon_src"] * rh))
        dst_hor_px = int(round(spec["split_horizon_dst"] * TARGET_H))
        scale = dst_hor_px / float(src_hor_px - top_raw)
        new_w = int(round(rw * scale))

        upper = raw_im.crop((0, top_raw, rw, src_hor_px)).resize((new_w, dst_hor_px), Image.Resampling.LANCZOS)
        lower = raw_im.crop((0, src_hor_px, rw, rh)).resize((new_w, TARGET_H - dst_hor_px), Image.Resampling.LANCZOS)
        core = np.vstack([np.array(upper, dtype=np.float32), np.array(lower, dtype=np.float32)])

        if new_w >= TARGET_W:
            x0 = (new_w - TARGET_W) // 2
            return Image.fromarray(np.clip(core[:, x0:x0 + TARGET_W], 0, 255).astype(np.uint8), "RGB")

        pad_total = TARGET_W - new_w
        pad_l = pad_total // 2
        pad_r = pad_total - pad_l

        # Build full-canvas layer A (core centered, edge-replicated outside) and layer B (non-mirrored flank donors)
        layer_core = np.zeros((TARGET_H, TARGET_W, 3), dtype=np.float32)
        layer_core[:, pad_l:pad_l + new_w] = core
        if pad_l > 0:
            layer_core[:, :pad_l] = core[:, 0:1]
        if pad_r > 0:
            layer_core[:, pad_l + new_w:] = core[:, -1:]

        layer_flanks = layer_core.copy()
        xx_full = np.arange(TARGET_W, dtype=np.float32)[None, :]
        mask_core = np.ones((TARGET_H, TARGET_W), dtype=np.float32)

        if pad_l > 0:
            # Non-mirrored left headland cliff + storm sky + wet basalt continuation (ZERO mirror symmetry!)
            dl_x0 = int(spec.get("left_donor_x", 42))
            ext_w = pad_l + 64
            donor_l = core[:, dl_x0:dl_x0 + ext_w].copy()
            # Gently lift cliff silhouette ~12px to continue natural headland slope cleanly
            yy_w, xx_w = np.mgrid[0:TARGET_H, 0:ext_w].astype(np.float32)
            cliff_w = np.exp(-((yy_w - 310.0) / 145.0) ** 2)
            donor_l = cv2.remap(
                donor_l, xx_w, np.clip(yy_w + 12.0 * cliff_w, 0.0, TARGET_H - 1.0),
                interpolation=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE,
            )
            layer_flanks[:, :ext_w] = donor_l
            # Seam sits cleanly outside the 16:9 safe box (x = 170): ramp 0 -> 1 over [pad_l - 8, pad_l + 24]
            seam_l0 = float(pad_l - 4)
            seam_l1 = float(pad_l + 24)
            ml = np.clip((xx_full - seam_l0) / max(1.0, seam_l1 - seam_l0), 0.0, 1.0)
            ml = ml * ml * (3.0 - 2.0 * ml)
            mask_core = np.minimum(mask_core, ml)

        if pad_r > 0:
            # Non-mirrored right North Atlantic open sea + slanting rain + wet basalt continuation!
            dr_off = int(spec.get("right_donor_offset", 420))
            ext_w = pad_r + 64
            dr_x0 = max(0, new_w - dr_off)
            donor_r = core[:, dr_x0:dr_x0 + ext_w].copy()
            layer_flanks[:, TARGET_W - ext_w:] = donor_r
            seam_r0 = float(pad_l + new_w - 24)
            seam_r1 = float(pad_l + new_w + 4)
            mr = 1.0 - np.clip((xx_full - seam_r0) / max(1.0, seam_r1 - seam_r0), 0.0, 1.0)
            mr = mr * mr * (3.0 - 2.0 * mr)
            mask_core = np.minimum(mask_core, mr)

        blended = _laplacian_blend(layer_core, layer_flanks, mask_core, levels=5)
        return Image.fromarray(np.clip(blended, 0, 255).astype(np.uint8), "RGB")

    if "split_horizon_src" not in spec:
        return ImageOps.fit(raw_im, (TARGET_W, TARGET_H), method=Image.Resampling.LANCZOS, centering=(0.5, spec["cy"]))
    # Scale entire 16:9 image 100% ISOTROPICALLY to TARGET_W first so circles, globes, bubbles & towers NEVER squish!
    rw, rh = raw_im.size
    iso_h = int(round(rh * (TARGET_W / float(rw))))
    iso_im = raw_im.resize((TARGET_W, iso_h), Image.Resampling.LANCZOS)
    src_hor = int(round(spec["split_horizon_src"] * iso_h))
    dst_hor = int(round(spec["split_horizon_dst"] * TARGET_H))
    top_y = max(0, src_hor - dst_hor)
    upper = iso_im.crop((0, top_y, TARGET_W, src_hor))
    if upper.size[1] != dst_hor:
        upper = upper.resize((TARGET_W, dst_hor), Image.Resampling.LANCZOS)
    # Only the dead-flat horizontal mirror-lagoon strip receives a gentle ~1.12x vertical camera pitch tilt.
    water_src = iso_im.crop((0, src_hor, TARGET_W, iso_h))
    water_dst = water_src.resize((TARGET_W, TARGET_H - dst_hor), Image.Resampling.LANCZOS)
    canvas = Image.new("RGB", (TARGET_W, TARGET_H))
    canvas.paste(upper, (0, 0))
    canvas.paste(water_dst, (0, dst_hor))
    return canvas


def _synthesize_flow_maps(form_id: str, rgb: np.ndarray, sky_center: tuple[float, float]) -> tuple[np.ndarray, np.ndarray]:
    """Compute structure-aware 1024x480 RGBA flow maps with bespoke per-style paint_order (A)."""
    small = cv2.resize(rgb, (FLOW_W, FLOW_H), interpolation=cv2.INTER_AREA)
    gray = cv2.cvtColor(small, cv2.COLOR_RGB2GRAY).astype(np.float32) / 255.0

    # Local structure tensor tangent field for natural image-aligned micro-motion
    gx = cv2.Sobel(gray, cv2.CV_32F, 1, 0, ksize=3)
    gy = cv2.Sobel(gray, cv2.CV_32F, 0, 1, ksize=3)
    jxx = cv2.GaussianBlur(gx * gx, (0, 0), 4.0)
    jyy = cv2.GaussianBlur(gy * gy, (0, 0), 4.0)
    jxy = cv2.GaussianBlur(gx * gy, (0, 0), 4.0)
    theta = 0.5 * np.arctan2(2.0 * jxy, jxx - jyy) + math.pi * 0.5
    st_vx = np.cos(theta)
    st_vy = np.sin(theta)
    trace = jxx + jyy + 1e-6
    diff = np.sqrt((jxx - jyy) ** 2 + 4.0 * jxy * jxy)
    coh = np.clip(diff / trace, 0.0, 1.0)
    coh = cv2.GaussianBlur(coh, (0, 0), 2.0)

    yy, xx = np.mgrid[0:FLOW_H, 0:FLOW_W].astype(np.float32)
    ux = (xx + 0.5) / FLOW_W
    uy = (yy + 0.5) / FLOW_H
    aspect = FLOW_W / float(FLOW_H)
    cx, cy = sky_center
    dx = (ux - cx) * aspect
    dy = uy - cy
    rad = np.maximum(np.hypot(dx, dy), 1e-4)
    orb_vx, orb_vy = -dy / rad, dx / rad

    if form_id == "collage":
        # Stepped hand-torn paper scrapbook patchwork reveal cascading top->bottom!
        vx = st_vx * 0.45 + 0.55
        vy = st_vy * 0.45
        cell_x = np.floor(ux * 11.0 + _vnoise(ux * 22.0, uy * 12.0, 1.2) * 0.42)
        cell_y = np.floor(uy * 6.0 + _vnoise(ux * 18.0, uy * 14.0, 3.7) * 0.36)
        patch_rnd = _hash2(cell_x, cell_y, 9.1)
        order_raw = uy * 0.68 + patch_rnd * 0.24 + (_vnoise(ux * 28.0, uy * 16.0, 5.5) - 0.5) * 0.08
    elif form_id == "picasso":
        # Crisp diagonal cubist facet plane sweep (top-left atelier -> bottom-right plaza)!
        vx = st_vx * 0.65 + 0.35 * 0.85
        vy = st_vy * 0.65 - 0.35 * 0.52
        rx = ux * 1.45 - uy * 0.55
        ry = ux * 0.60 + uy * 1.15
        facet_rnd = _hash2(np.floor(rx * 6.0), np.floor(ry * 5.0), 17.3)
        order_raw = (uy * 0.56 + ux * 0.24) + facet_rnd * 0.22
    elif form_id == "inkwash":
        # Horizontal misty cloud-sea & wet-ink river bleed from upper peaks downward!
        mist_w = np.exp(-((uy - 0.49) / 0.16) ** 2)
        vx = st_vx * (0.45 * (1.0 - mist_w)) + (0.55 + 0.45 * mist_w)
        vy = st_vy * (0.35 * (1.0 - mist_w))
        ink_n1 = _vnoise(ux * 7.5, uy * 4.5, 21.4)
        ink_n2 = _vnoise(ux * 21.0, uy * 13.0, 42.8)
        order_raw = uy * 0.64 + (1.0 - gray) * 0.14 + (ink_n1 * 0.65 + ink_n2 * 0.35) * 0.24
    elif form_id == "aero":
        # Flowing curved aurora ribbons above + gentle shallow-water horizontal drift below!
        is_water = np.clip((uy - 0.50) / 0.08, 0.0, 1.0)
        aur_vx = np.ones_like(ux) * 0.92
        aur_vy = -0.36 * np.cos(ux * 5.2 - 0.8)
        vx = aur_vx * (1.0 - is_water) + np.ones_like(ux) * is_water
        vy = aur_vy * (1.0 - is_water) + (st_vy * 0.18) * is_water
        wave_n = _vnoise(ux * 6.0, uy * 5.0, 55.2)
        order_raw = uy * 0.58 + np.clip(rad / 1.4, 0.0, 1.0) * 0.26 + wave_n * 0.16
    elif form_id == "realism":
        return _synthesize_realism_ocean_masks(rgb, sky_center)
    else:  # maximalist
        # Radial Tiffany rose-window bloom expanding across the circular observatory dome & marble floor!
        is_floor = np.clip((uy - 0.52) / 0.08, 0.0, 1.0)
        vx = orb_vx * (1.0 - is_floor) + st_vx * is_floor
        vy = orb_vy * (1.0 - is_floor) + st_vy * is_floor
        ang = np.arctan2(dy, dx)
        petal = 0.5 + 0.5 * np.cos(ang * 8.0)
        order_raw = np.clip(rad / 1.55, 0.0, 1.0) * 0.46 + uy * 0.44 + petal * 0.06 + _vnoise(ux * 12.0, uy * 8.0, 77.7) * 0.08

    vlen = np.maximum(np.hypot(vx, vy), 1e-4)
    vx /= vlen
    vy /= vlen
    order = np.clip((order_raw - order_raw.min()) / max(1e-5, order_raw.max() - order_raw.min()), 0.0, 1.0)
    coh_out = np.clip(0.22 + 0.78 * coh, 0.0, 1.0)

    corr_flow = np.stack([
        np.clip(vx * 0.5 + 0.5, 0.0, 1.0),
        np.clip(vy * 0.5 + 0.5, 0.0, 1.0),
        coh_out,
        order,
    ], axis=-1)
    sky_flow = np.stack([
        np.clip(orb_vx * 0.5 + 0.5, 0.0, 1.0),
        np.clip(orb_vy * 0.5 + 0.5, 0.0, 1.0),
        np.clip(np.exp(-((rad - 0.24) / 0.30) ** 2), 0.18, 1.0),
        order,
    ], axis=-1)
    return (corr_flow * 255.0).round().astype(np.uint8), (sky_flow * 255.0).round().astype(np.uint8)


def _synthesize_realism_ocean_masks(
    rgb: np.ndarray,
    sky_center: tuple[float, float],
) -> tuple[np.ndarray, np.ndarray]:
    """Bake pixel-exact geographic ocean/cliff/rock masks into `realism_corridor_flow.png` (1024x480 RGBA)
    so `sample_realism_corridor()` runs a true perspective-marching, cliff-slamming, shelf-slapping
    North Atlantic ocean with ZERO extra sampler2D uniforms!

    Channel contract (`realism_corridor_flow.png`):
      R = `ocean_mask`   (0..1 exact open ocean + lower cliff surf channel in y in [0.3726, 0.5406])
      G = `cliff_impact` (0..1 proximity to jagged basalt headland waterline where swells slam & erupt)
      B = `rock_lock`    (0..1 solid dark basalt crags + white stone lighthouse tower lock)
      A = `paint_order`  (0..1 smooth radial transition wave edge jitter)
    """
    sm = cv2.resize(rgb, (FLOW_W, FLOW_H), interpolation=cv2.INTER_AREA).astype(np.float32)
    r, g, b = sm[:, :, 0], sm[:, :, 1], sm[:, :, 2]
    luma = 0.299 * r + 0.587 * g + 0.114 * b
    gray = luma / 255.0
    cool = 0.5 * (g + b) - r

    uy = np.linspace(0.0, 1.0, FLOW_H, dtype=np.float32)[:, None]
    ux = np.linspace(0.0, 1.0, FLOW_W, dtype=np.float32)[None, :]

    # 1. Exact dark basalt headland + coastal grass slope lock (left side, x < 0.49, y in [0.20, 0.532])
    rock_seed = (ux < 0.49) & (uy >= 0.20) & (uy <= 0.532) & (
        ((luma < 62.0) & (cool < 11.0))
        | ((luma < 96.0) & (g >= b - 1.0) & (r >= b - 2.0) & (uy < 0.42))
        | ((luma < 78.0) & (cool < 6.0) & (ux < 0.44) & (uy < 0.50))
    )
    num_l, lbl, stats, _ = cv2.connectedComponentsWithStats(rock_seed.astype(np.uint8), connectivity=8)
    rock_bin = np.zeros((FLOW_H, FLOW_W), dtype=np.uint8)
    for i in range(1, num_l):
        area = stats[i, cv2.CC_STAT_AREA]
        cx = stats[i, cv2.CC_STAT_LEFT] + stats[i, cv2.CC_STAT_WIDTH] * 0.5
        cy = stats[i, cv2.CC_STAT_TOP] + stats[i, cv2.CC_STAT_HEIGHT] * 0.5
        if area >= 60 or (area >= 20 and cx < FLOW_W * 0.44 and cy < FLOW_H * 0.51):
            rock_bin[lbl == i] = 1
    rock_bin = cv2.morphologyEx(rock_bin, cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
    # Fill interior misty-grass pockets strictly below the left headland crest line so sky drift never nudges grass
    inv_rock = (1 - rock_bin).astype(np.uint8) * 255
    ff_mask = np.zeros((FLOW_H + 2, FLOW_W + 2), dtype=np.uint8)
    cv2.floodFill(inv_rock, ff_mask, (FLOW_W - 1, 0), 128)
    cv2.floodFill(inv_rock, ff_mask, (0, 0), 128)
    cv2.floodFill(inv_rock, ff_mask, (FLOW_W - 1, FLOW_H - 1), 128)
    cv2.floodFill(inv_rock, ff_mask, (0, FLOW_H - 1), 128)
    interior_holes = (inv_rock == 255) & (ux < 0.44) & (uy < 0.46)
    rock_bin[interior_holes] = 1

    # Tight white stone lighthouse tower + black lantern dome lock centered around sky_center
    lh_x = float(sky_center[0])
    lh_bin = np.zeros((FLOW_H, FLOW_W), dtype=np.uint8)
    lh_core = (ux >= lh_x - 0.023) & (ux <= lh_x + 0.022) & (uy >= 0.140) & (uy <= 0.315)
    lh_head = (
        (ux >= lh_x - 0.027)
        & (ux <= lh_x + 0.026)
        & (uy >= 0.056)
        & (uy <= 0.145)
        & ((luma < 155.0) | ((r - b) > 12.0) | ((ux >= lh_x - 0.017) & (ux <= lh_x + 0.016) & (uy >= 0.088)))
    )
    lh_bin[lh_core | lh_head] = 1
    lh_bin = cv2.dilate(lh_bin, np.ones((3, 3), np.uint8))

    solid_lock = np.clip(rock_bin.astype(np.float32) + lh_bin.astype(np.float32), 0.0, 1.0)
    rock_lock_soft = cv2.GaussianBlur(solid_lock, (5, 5), 1.35)

    # 2. Exact open ocean + lower cliff surf apron mask (y in [0.3726, 0.5406], carving around rock crags!)
    ocean_band = (
        np.clip((uy - 0.369) / 0.007, 0.0, 1.0)
        * (1.0 - np.clip((uy - 0.538) / 0.006, 0.0, 1.0))
    )
    # Keep spray/foam pockets embedded inside the cliff waterline responsive while keeping solid rock untouched
    rock_eroded = cv2.erode(rock_bin, np.ones((3, 3), np.uint8)).astype(np.float32)
    rock_soft_cut = cv2.GaussianBlur(rock_eroded, (5, 5), 1.25)
    ocean_mask = np.clip(ocean_band * (1.0 - rock_soft_cut), 0.0, 1.0)
    # Protect open sky above the sloped left headland (x < 0.425, y < 0.390) from any water bleed
    ocean_mask[(ux < 0.425) & (uy < 0.388)] = 0.0

    # Also suppress any isolated enclosed bright mist speck high up inside the left headland away from sea
    water_cc = (ocean_mask > 0.35).astype(np.uint8)
    wn, wlbl, wstats, _ = cv2.connectedComponentsWithStats(water_cc, connectivity=8)
    main_sea = np.zeros((FLOW_H, FLOW_W), dtype=np.uint8)
    for i in range(1, wn):
        # Keep any component touching the right ocean or bottom surf apron (area >= 400)
        if wstats[i, cv2.CC_STAT_AREA] >= 400:
            main_sea[wlbl == i] = 1
    main_sea_soft = cv2.GaussianBlur(cv2.dilate(main_sea, np.ones((5, 5), np.uint8)).astype(np.float32), (7, 7), 1.6)
    ocean_mask = np.clip(ocean_mask * main_sea_soft, 0.0, 1.0)

    # 3. Exact cliff-waterline impact zone (where incoming North Atlantic swells smash & throw foam up the crags)
    water_dil = cv2.dilate(main_sea, np.ones((15, 15), np.uint8))
    impact_border = (rock_bin > 0) & (water_dil > 0) & (uy >= 0.345) & (uy <= 0.538)
    dist_imp = cv2.distanceTransform((~impact_border).astype(np.uint8), cv2.DIST_L2, 5)
    # Asymmetric vertical lift: spray climbs UP onto wet cliff faces more than seaward
    cliff_impact = (
        np.exp(-((dist_imp / 17.5) ** 2))
        * np.clip((uy - 0.265) / 0.075, 0.0, 1.0)
        * (1.0 - np.clip((uy - 0.544) / 0.010, 0.0, 1.0))
    )
    # Highlight the dramatic headland spray cove under the lighthouse (x in 0.14..0.46)
    pocket_boost = 0.72 + 0.52 * np.exp(-(((ux - 0.335) / 0.145) ** 2))
    cliff_impact = np.clip(cliff_impact * pocket_boost, 0.0, 1.0)

    # 4. Smooth radial transition paint_order (A channel)
    rain_streak = _vnoise(ux * 18.0 - uy * 9.0, uy * 6.0, 88.3)
    order_raw = uy * 0.48 + ux * 0.28 + rain_streak * 0.16 + (1.0 - gray) * 0.08
    order = np.clip((order_raw - order_raw.min()) / max(1e-5, order_raw.max() - order_raw.min()), 0.0, 1.0)

    # Write visual segmentation audit PNG for human verification!
    REALISM_WORK.mkdir(parents=True, exist_ok=True)
    vis = sm.copy()
    vis[:, :, 0] = np.clip(vis[:, :, 0] * (1.0 - 0.38 * ocean_mask) + 28.0 * 0.38 * ocean_mask, 0, 255)
    vis[:, :, 1] = np.clip(vis[:, :, 1] * (1.0 - 0.38 * ocean_mask) + 205.0 * 0.38 * ocean_mask, 0, 255)
    vis[:, :, 2] = np.clip(vis[:, :, 2] * (1.0 - 0.38 * ocean_mask) + 255.0 * 0.38 * ocean_mask, 0, 255)
    vis[:, :, 0] = np.clip(vis[:, :, 0] + 155.0 * cliff_impact * 0.52, 0, 255)
    vis[:, :, 1] = np.clip(vis[:, :, 1] + 100.0 * cliff_impact * 0.52, 0, 255)
    edge = (
        cv2.dilate((solid_lock > 0.5).astype(np.uint8), np.ones((3, 3), np.uint8))
        - (solid_lock > 0.5).astype(np.uint8)
    ) > 0
    vis[edge] = [255, 65, 95]
    raw_rgb = np.stack([ocean_mask * 255.0, cliff_impact * 255.0, rock_lock_soft * 255.0], axis=-1).astype(np.uint8)
    audit_path = REALISM_WORK / "realism_ocean_mask_audit.png"
    Image.fromarray(np.vstack([vis.astype(np.uint8), raw_rgb])).save(audit_path, optimize=True)
    print(f"REALISM_OCEAN_MASK_AUDIT {audit_path} ocean_cov={ocean_mask[int(0.373*FLOW_H):int(0.540*FLOW_H), :].mean():.3f} rock_px={int(rock_bin.sum())}")

    dx = (ux - sky_center[0]) * (FLOW_W / FLOW_H)
    dy = uy - sky_center[1]
    rad = np.hypot(dx, dy) + 1e-4
    orb_vx = -dy / rad
    orb_vy = dx / rad

    corr_flow = np.stack([ocean_mask, cliff_impact, rock_lock_soft, order], axis=-1)
    sky_flow = np.stack([
        np.clip(orb_vx * 0.5 + 0.5, 0.0, 1.0),
        np.clip(orb_vy * 0.5 + 0.5, 0.0, 1.0),
        np.clip(np.exp(-((rad - 0.24) / 0.30) ** 2), 0.18, 1.0),
        order,
    ], axis=-1)
    return (corr_flow * 255.0).round().astype(np.uint8), (sky_flow * 255.0).round().astype(np.uint8)


def _detect_realism_landmarks(rgb: np.ndarray, spec: dict) -> dict[str, float]:
    """Verify exact lighthouse lantern & basalt-shelf horizon coordinates directly on the packed 2048x960 image."""
    h, w = rgb.shape[:2]
    # Search warm amber lantern glass inside upper-left quadrant (x in 0.20..0.38, y in 0.05..0.22)
    x0, x1 = int(w * 0.20), int(w * 0.38)
    y0, y1 = int(h * 0.05), int(h * 0.22)
    roi = rgb[y0:y1, x0:x1].astype(np.float32)
    r, g, b = roi[:, :, 0], roi[:, :, 1], roi[:, :, 2]
    score = np.where((r > 180.0) & (r - b > 42.0), r + g - b, 0.0)
    ys, xs = np.where(score > 0.0)
    assert len(xs) > 0, "Could not locate warm amber lighthouse lantern in packed realism world!"
    ws = score[ys, xs]
    lx = x0 + float(np.average(xs, weights=ws))
    ly = y0 + float(np.average(ys, weights=ws))

    # Measure sharp luminance drop across wet basalt shelf shoreline around expected dst_hor
    luma = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    exp_hor = int(round(spec["split_horizon_dst"] * h))
    band = luma[exp_hor - 14:exp_hor + 14, int(w * 0.12):int(w * 0.88)].mean(axis=1)
    dy = np.diff(band)
    measured_hor = (exp_hor - 14) + int(np.argmin(dy)) + 1

    # Estimate ocean-sky horizon from raw 350px mapped isotropically
    raw_rh = 768.0
    top_raw = float(spec["iso_top_raw"])
    src_hor_px = spec["split_horizon_src"] * raw_rh
    scale = (spec["split_horizon_dst"] * h) / (src_hor_px - top_raw)
    ocean_hor_y = (350.0 - top_raw) * scale
    spire_tip_y = (109.0 - top_raw) * scale
    return {
        "lantern_px_x": round(lx, 1),
        "lantern_px_y": round(ly, 1),
        "lantern_norm_x": round(lx / w, 4),
        "lantern_norm_y": round(ly / h, 4),
        "spire_tip_norm_y": round(spire_tip_y / h, 4),
        "ocean_horizon_norm_y": round(ocean_hor_y / h, 4),
        "shelf_horizon_px": int(measured_hor),
        "shelf_horizon_norm_y": round(measured_hor / h, 4),
        "target_horizon_norm_y": round(spec["split_horizon_dst"], 4),
    }


def _draw_annotated_tile(
    rgb: np.ndarray,
    title: str,
    tw: int = 800,
    th: int = 375,
    boss_box: tuple[float, float, float, float] = (0.52, 0.16, 0.85, 0.58),
    horizon_override: float | None = None,
    lantern_norm: tuple[float, float] | None = None,
) -> Image.Image:
    im = Image.fromarray(rgb).resize((tw, th), Image.Resampling.LANCZOS)
    dr = ImageDraw.Draw(im)
    w_crop = int(round(tw * (16.0 / 9.0) / (32.0 / 15.0)))
    x0 = (tw - w_crop) // 2
    x1 = x0 + w_crop
    dr.rectangle([x0, 0, x1, th - 1], outline=(70, 225, 255), width=2)
    # Horizon guide lines
    if horizon_override is not None:
        hy = int(round(th * horizon_override))
        dr.line([(0, hy), (tw - 1, hy)], fill=(255, 225, 90), width=2)
        dr.text((x0 + 6, hy - 14), f"Shelf Horizon {horizon_override * 100:.1f}%", fill=(255, 225, 90))
    else:
        dr.line([(0, int(th * 0.46)), (tw - 1, int(th * 0.46))], fill=(255, 225, 90), width=1)
        dr.line([(0, int(th * 0.50)), (tw - 1, int(th * 0.50))], fill=(255, 165, 55), width=1)
    # 4P Back (57.4% = Y620/1080), 1P Front (68.5% = Y740/1080), Hand Safe (79.6% = Y860/1080)
    for frac, col, lbl in (
        (0.574, (110, 255, 155), "4P Back Y=620 (57.4%)"),
        (0.685, (55, 240, 110), "1P/Front Y=740 (68.5%)"),
        (0.796, (255, 105, 120), "Hand Top Y=860 (79.6%)"),
    ):
        yy = int(round(th * frac))
        dr.line([(x0, yy), (x1, yy)], fill=col, width=1)
        dr.text((x0 + 6, yy - 12), lbl, fill=col)
    # Boss whale pocket guide
    bx0, by0, bx1, by1 = boss_box
    dr.rectangle([int(tw * bx0), int(th * by0), int(tw * bx1), int(th * by1)],
                 outline=(255, 120, 225), width=2)
    dr.text((int(tw * bx0) + 6, int(th * by0) + 4), f"Boss x:[{bx0:.2f},{bx1:.2f}] y:[{by0:.2f},{by1:.2f}]", fill=(255, 160, 235))
    # Optional lighthouse lantern crosshair
    if lantern_norm is not None:
        lx_p = int(round(tw * lantern_norm[0]))
        ly_p = int(round(th * lantern_norm[1]))
        dr.ellipse([lx_p - 8, ly_p - 8, lx_p + 8, ly_p + 8], outline=(255, 210, 80), width=2)
        dr.line([(lx_p - 14, ly_p), (lx_p + 14, ly_p)], fill=(255, 210, 80), width=1)
        dr.line([(lx_p, ly_p - 14), (lx_p, ly_p + 14)], fill=(255, 210, 80), width=1)
        dr.text((lx_p + 12, ly_p - 6), f"Lantern ({lantern_norm[0]:.4f}, {lantern_norm[1]:.4f})", fill=(255, 225, 120))
    # Header label strip
    dr.rectangle([0, 0, tw, 24], fill=(10, 12, 20))
    luma = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    fl = luma[int(TARGET_H * 0.54):int(TARGET_H * 0.88), :]
    dr.text((10, 6), f"{title}   | med={np.median(luma):.0f} floor={np.median(fl):.0f}", fill=(240, 244, 252))
    return im


def main() -> None:
    parser = argparse.ArgumentParser(description="Pack Imagination Beast full-bleed worlds into 2048x960 runtime PNGs + flow maps.")
    parser.add_argument("--only", nargs="+", choices=sorted(WORLD_SPECS.keys()), default=None,
                        help="Pack only the specified world(s) without overwriting other verified worlds.")
    args = parser.parse_args()

    SRC_OUT.mkdir(parents=True, exist_ok=True)
    ROOM_OUT.mkdir(parents=True, exist_ok=True)
    REALISM_WORK.mkdir(parents=True, exist_ok=True)

    manifest_path = SRC_OUT / "manifest.json"
    if args.only and manifest_path.exists():
        manifest: dict[str, dict] = json.loads(manifest_path.read_text(encoding="utf-8"))
        manifest.setdefault("worlds", {})
    else:
        manifest = {"pipeline": "Antigravity image-generator (16:9) + isotropic ImageOps.fit (32:15 2048x960)", "worlds": {}}

    target_ids = args.only if args.only else list(WORLD_SPECS.keys())
    tiles: list[Image.Image] = []

    for form_id in target_ids:
        spec = WORLD_SPECS[form_id]
        src_path: Path = spec["src"]
        if not src_path.exists():
            raise FileNotFoundError(f"Missing generated source for {form_id}: {src_path}")
        raw_im = Image.open(src_path).convert("RGB")
        rw, rh = raw_im.size
        raw_archive = SRC_OUT / f"raw_{form_id}_world.png"
        raw_im.save(raw_archive, optimize=True)

        fitted = _fit_world_canvas(raw_im, spec)
        rgb = _gentle_floor_grade(np.array(fitted), spec["floor_darken"])
        if spec.get("sapphire_floor_depth", 0.0) > 0.0:
            rgb = _sapphire_floor_polish(rgb, spec["sapphire_floor_depth"], spec.get("split_horizon_dst", 0.54))

        landmarks: dict[str, float] | None = None
        sky_center = spec["sky_center"]
        if form_id == "realism":
            landmarks = _detect_realism_landmarks(rgb, spec)
            sky_center = (landmarks["lantern_norm_x"], landmarks["lantern_norm_y"])

        corr_path = ROOM_OUT / f"{form_id}_corridor.png"
        sky_path = ROOM_OUT / f"{form_id}_sky_panorama.png"
        Image.fromarray(rgb).save(corr_path, optimize=True)
        Image.fromarray(rgb).save(sky_path, optimize=True)

        corr_flow, sky_flow = _synthesize_flow_maps(form_id, rgb, sky_center)
        Image.fromarray(corr_flow, mode="RGBA").save(ROOM_OUT / f"{form_id}_corridor_flow.png", optimize=True)
        Image.fromarray(sky_flow, mode="RGBA").save(ROOM_OUT / f"{form_id}_sky_flow.png", optimize=True)

        luma = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
        fl = luma[int(TARGET_H * 0.54):int(TARGET_H * 0.88), :]
        print(
            f"PACKED {form_id:10s} raw={rw}x{rh} cy={spec['cy']:.2f} -> {TARGET_W}x{TARGET_H} "
            f"med_luma={np.median(luma):.1f} floor_med={np.median(fl):.1f}"
        )
        entry: dict = {
            "raw_source": str(src_path.name),
            "raw_size": f"{rw}x{rh}",
            "crop_centering_y": spec["cy"],
            "floor_darken": spec["floor_darken"],
            "output_size": f"{TARGET_W}x{TARGET_H}",
            "median_luma": round(float(np.median(luma)), 2),
            "floor_median_luma": round(float(np.median(fl)), 2),
        }
        if landmarks is not None:
            entry["landmarks"] = landmarks
            print(f"REALISM_LANDMARKS {json.dumps(landmarks)}")
            realism_audit = _draw_annotated_tile(
                rgb,
                spec["title"],
                tw=1280,
                th=600,
                boss_box=(0.52, 0.22, 0.85, 0.60),
                horizon_override=landmarks["target_horizon_norm_y"],
                lantern_norm=(landmarks["lantern_norm_x"], landmarks["lantern_norm_y"]),
            )
            realism_audit_path = REALISM_WORK / "realism_world_layout_audit.png"
            realism_audit.save(realism_audit_path, optimize=True)
            print(f"REALISM_LAYOUT_AUDIT {realism_audit_path}")
        manifest["worlds"][form_id] = entry
        tiles.append(_draw_annotated_tile(rgb, spec["title"]))

    manifest_path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8")

    if not args.only:
        # Append procedural ASCII world and write full grid audit sheet
        ascii_rgb = np.array(Image.open(ROOM_OUT / "ascii_corridor.png").convert("RGB"))
        tiles.append(_draw_annotated_tile(ascii_rgb, "07 · ASCII · Orbital Mainframe Abyss (256x80 CP437)"))
        manifest["worlds"]["ascii"] = {
            "pipeline": "tools/ImaginationBeastRig/build_ascii_world.py (256x80 exact 8x12 CP437 glyphs)",
            "output_size": f"{TARGET_W}x{TARGET_H}",
        }
        manifest_path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8")

        pad = 10
        tw, th = tiles[0].size
        cols = 2
        rows = math.ceil(len(tiles) / cols)
        sheet = Image.new("RGB", (tw * cols + pad * (cols + 1), th * rows + pad * (rows + 1)), (14, 16, 22))
        for i, tile in enumerate(tiles):
            r, c = divmod(i, cols)
            sheet.paste(tile, (pad + c * (tw + pad), pad + r * (th + pad)))
        sheet_path = SRC_OUT / "all_worlds_layout_audit.png"
        sheet.save(sheet_path, optimize=True)
        print(f"ALL_WORLDS_PACKED_OK sheet={sheet_path}")
    else:
        print(f"PACKED_ONLY_OK worlds={target_ids}")


if __name__ == "__main__":
    main()
