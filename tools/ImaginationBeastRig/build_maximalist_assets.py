"""Build all Gothic Stained-Glass × Illuminated Manuscript × Victorian Cabinet-of-Curiosities
Maximalist (哥特彩窗 × 奇珍柜泥金手抄本极繁) art assets & native Spine 4.2 'maximalist' skin
for 想象之兽 (Beast of Imagination):
  1. 1:1 window-aligned Maximalist Wunderkammer Cathedral Corridor
     (`images/rooms/imagination_beast/maximalist_corridor.png`, 2048x960 RGB)
     + stained-glass mosaic & gold-filigree flow map (`maximalist_corridor_flow.png`, 1024x480 RGBA)
  2. Gothic Stained-Glass Rose Window & Illuminated Celestial Sky Panorama
     (`images/rooms/imagination_beast/maximalist_sky_panorama.png`, 2048x960 RGB)
     + astrolabe sun-rotation & gold-cloud flow map (`maximalist_sky_flow.png`, 1024x480 RGBA)
  3. Native Spine 4.2 'maximalist' skin packed as Page 6 (`imagination_beast_maximalist.png`) at
     BIT-EXACT 1:1 UV coordinates matching Pages 1-5 (`default`, `collage`, `picasso`, `inkwash`, `aero`)
     in `STS2_Things/animations/monsters/imagination_beast/imagination_beast.{atlas,spatlas,spjson}`.
  4. 6 chroma-key extracted Maximalist stage & VFX props
     (`images/vfx/imagination_beast/maximalist/*.png`).
  5. Authentic STS2 flat-vector Power UI icon (`images/powers/things_maximalism_power.png`, 256x256 RGBA,
     `things_maximalism_power_packed.png`, 64x64 RGBA, and `power_atlas.sprites/things_maximalism_power.tres`)
     for `ThingsMaximalismPower` (【极繁主义】).
"""
from __future__ import annotations

import copy
import json
import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
WORK = HERE / "work"
MAX_WORK = WORK / "maximalist"
MAX_PARTS_DIR = MAX_WORK / "parts"
REPO_ROOT = HERE.parents[1]
SRC_DIR = REPO_ROOT / "source_assets" / "imagination_beast_maximalist"
ROOM_OUT = REPO_ROOT / "images" / "rooms" / "imagination_beast"
SPINE_OUT = REPO_ROOT / "STS2_Things" / "animations" / "monsters" / "imagination_beast"
THEATRE_OUT = REPO_ROOT / "images" / "vfx" / "imagination_beast" / "maximalist"
POWER_OUT = REPO_ROOT / "images" / "powers"
ATLAS_SPRITE_OUT = REPO_ROOT / "images" / "atlases" / "power_atlas.sprites"
BASE_CORRIDOR = REPO_ROOT / "images" / "rooms" / "journey_corridor" / "journey_corridor_01_interior.png"


def bleed_transparent_rgb(rgba: np.ndarray, iterations: int = 3) -> np.ndarray:
    out = rgba.astype(np.float32).copy()
    known = out[:, :, 3] > 0
    col = out[:, :, :3].copy()
    for _ in range(iterations):
        dil = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        new_px = dil & (~known)
        if not new_px.any():
            break
        s = cv2.blur(col * known[:, :, None], (3, 3))
        c = cv2.blur(known.astype(np.float32), (3, 3))
        col[new_px] = s[new_px] / np.maximum(c[new_px, None], 1e-6)
        known = dil
    out[:, :, :3] = col
    return np.clip(out, 0, 255).astype(np.uint8)


def chroma_key_maximalist_green(rgb: np.ndarray, allow_interior_holes: bool = True) -> np.ndarray:
    """Emerald-teal & gold-safe #00FF00 chroma-key extraction for Maximalist stained-glass art.
    Preserves rich emerald-teal glass and antique gold inside the subject while cleanly keying out
    pure #00FF00 chroma green background and hollow ring / armillary-sphere interiors.
    """
    h, w = rgb.shape[:2]
    rf = rgb[:, :, 0].astype(np.float32)
    gf = rgb[:, :, 1].astype(np.float32)
    bf = rgb[:, :, 2].astype(np.float32)

    excess_g = gf - np.maximum(rf, bf)
    pure_bg = (excess_g > 115.0) & (gf > 145.0)
    soft_bg = (excess_g > 48.0) & (gf > 105.0)

    flood_mask = np.zeros((h + 2, w + 2), dtype=np.uint8)
    soft_u8 = soft_bg.astype(np.uint8) * 255
    for sx in range(0, w, max(1, w // 32)):
        if soft_u8[0, sx] and flood_mask[1, sx + 1] == 0:
            cv2.floodFill(soft_u8, flood_mask, (sx, 0), 128)
        if soft_u8[h - 1, sx] and flood_mask[h, sx + 1] == 0:
            cv2.floodFill(soft_u8, flood_mask, (sx, h - 1), 128)
    for sy in range(0, h, max(1, h // 32)):
        if soft_u8[sy, 0] and flood_mask[sy + 1, 1] == 0:
            cv2.floodFill(soft_u8, flood_mask, (0, sy), 128)
        if soft_u8[sy, w - 1] and flood_mask[sy + 1, w] == 0:
            cv2.floodFill(soft_u8, flood_mask, (w - 1, sy), 128)

    bg_region = flood_mask[1:-1, 1:-1] > 0
    if allow_interior_holes:
        # Open genuine #00FF00 interior cutouts (e.g. hollow rose-window center & astrolabe ring gaps)
        n_l, lbl_h, stats_h, _ = cv2.connectedComponentsWithStats(pure_bg.astype(np.uint8), connectivity=8)
        for lbl in range(1, n_l):
            if stats_h[lbl, cv2.CC_STAT_AREA] >= 18:
                hole_seed = (lbl_h == lbl)
                hole_dil = cv2.dilate(hole_seed.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
                bg_region |= hole_seed | (hole_dil & soft_bg)

    bg_zone = cv2.dilate(bg_region.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
    bg_prob = np.clip((excess_g - 48.0) / 72.0, 0.0, 1.0)
    alpha = np.where(bg_zone, 1.0 - bg_prob, 1.0)
    alpha = np.where(pure_bg & bg_region, 0.0, alpha)

    fg_bin = (alpha > 0.35).astype(np.uint8)
    n_labels, labels, stats, _ = cv2.connectedComponentsWithStats(fg_bin, connectivity=8)
    keep = np.zeros_like(fg_bin, dtype=bool)
    for lbl in range(1, n_labels):
        if stats[lbl, cv2.CC_STAT_AREA] >= 20:
            keep |= (labels == lbl)
    alpha = np.where(keep | (cv2.dilate(keep.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0), alpha, 0.0)
    alpha_u8 = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)

    # Inward foreground decontamination strictly along the chroma edge band (preserves interior emerald!)
    clean_rgb = rgb.astype(np.float32).copy()
    edge_contaminated = bg_zone & ((alpha_u8 < 248) | (excess_g > 30.0))
    solid = (alpha_u8 >= 248) & (~edge_contaminated)
    known = solid.copy()
    for _ in range(5):
        dil = cv2.dilate(known.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
        ring = dil & (~known)
        if not ring.any():
            break
        s = cv2.blur(clean_rgb * known[:, :, None], (5, 5))
        c = cv2.blur(known.astype(np.float32), (5, 5))
        repl = s / np.maximum(c[:, :, None], 1e-6)
        need_fix = ring & edge_contaminated
        clean_rgb[need_fix] = repl[need_fix]
        known = dil

    edge_band = bg_zone & (alpha_u8 > 0) & (alpha_u8 < 252)
    max_rb = np.maximum(clean_rgb[:, :, 0], clean_rgb[:, :, 2])
    clean_rgb[:, :, 1] = np.where(edge_band, np.minimum(clean_rgb[:, :, 1], max_rb + 12.0), clean_rgb[:, :, 1])

    return np.dstack([np.clip(clean_rgb, 0, 255).astype(np.uint8), alpha_u8])


# ==============================================================================
# 1. MAXIMALIST CATHEDRAL CORRIDOR (2048x960) & STAINED-GLASS SKY (2048x960)
# ==============================================================================
def _find_window_bounds(mask_u8: np.ndarray, min_area_frac: float = 0.0020, roi_y_frac: float = 0.64) -> tuple[float, float, float, float]:
    h, w = mask_u8.shape
    roi = mask_u8[: int(h * roi_y_frac), :]
    n_lbl, labels, stats, _ = cv2.connectedComponentsWithStats((roi > 128).astype(np.uint8), connectivity=8)
    xs0, xs1, ys0, ys1 = [], [], [], []
    min_area = int(w * h * min_area_frac)
    for lbl in range(1, n_lbl):
        area = stats[lbl, cv2.CC_STAT_AREA]
        if area >= min_area:
            x0 = stats[lbl, cv2.CC_STAT_LEFT]
            y0 = stats[lbl, cv2.CC_STAT_TOP]
            cw = stats[lbl, cv2.CC_STAT_WIDTH]
            ch = stats[lbl, cv2.CC_STAT_HEIGHT]
            if cw < w * 0.16 and ch > cw * 1.8:
                xs0.append(x0)
                xs1.append(x0 + cw)
                ys0.append(y0)
                ys1.append(y0 + ch)
    assert len(xs0) >= 6, f"Expected 8 Gothic lancet panes, found only {len(xs0)}!"
    return float(min(xs0)), float(max(xs1)), float(min(ys0)), float(max(ys1))


def build_maximalist_corridor_and_sky() -> None:
    ROOM_OUT.mkdir(parents=True, exist_ok=True)
    MAX_WORK.mkdir(parents=True, exist_ok=True)

    # --- 1A. Corridor 1:1 Gothic window alignment against journey_corridor_01_interior.png ---
    raw_corr = np.array(Image.open(SRC_DIR / "maximalist_corridor_raw.jpg").convert("RGB"))
    rh, rw = raw_corr.shape[:2]

    ref_rgba = np.array(Image.open(BASE_CORRIDOR).convert("RGBA"))
    H, W = 960, 2048
    ref_win_mask = (ref_rgba[:, :, 3] < 40).astype(np.uint8) * 255
    rx0, rx1, ry0, ry1 = _find_window_bounds(ref_win_mask, min_area_frac=0.0022, roi_y_frac=0.48)

    raw_white = (
        (raw_corr[:, :, 0] > 235)
        & (raw_corr[:, :, 1] > 235)
        & (raw_corr[:, :, 2] > 235)
    ).astype(np.uint8) * 255
    sx0, sx1, sy0, sy1 = _find_window_bounds(raw_white, min_area_frac=0.0020, roi_y_frac=0.64)

    ax = (sx1 - sx0) / max(1.0, rx1 - rx0)
    bx = sx0 - ax * rx0
    ay_wall = (sy1 - sy0) / max(1.0, ry1 - ry0)
    by_wall = sy0 - ay_wall * ry0

    horizon_dst = 416.0
    # Unclipped wall base (~0.682 of raw height) keeps all 4 lancets, butterfly frames, astrolabes & plinths 1:1!
    horizon_src = float(np.clip(ay_wall * horizon_dst + by_wall, rh * 0.45, rh * 0.72))

    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    map_x = np.clip(ax * xx + bx, 0.0, rw - 1.0)

    wall_y = ay_wall * yy + by_wall
    floor_frac = np.clip((yy - horizon_dst) / max(1.0, (H - 1.0) - horizon_dst), 0.0, 1.0)
    floor_y = horizon_src + floor_frac * ((rh - 1.0) - horizon_src)
    map_y = np.where(yy <= horizon_dst, wall_y, floor_y)
    map_y = np.clip(map_y, 0.0, rh - 1.0).astype(np.float32)

    aligned = cv2.remap(raw_corr, map_x, map_y, interpolation=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REPLICATE)

    # Sub-pixel window-mask residual polish (clamped tight +-2.5px)
    aligned_white = (
        (aligned[:, :, 0] > 230)
        & (aligned[:, :, 1] > 230)
        & (aligned[:, :, 2] > 230)
    ).astype(np.float32)
    ref_win_f = (ref_win_mask > 128).astype(np.float32)
    (dx, dy), _ = cv2.phaseCorrelate(ref_win_f[:416], aligned_white[:416])
    shift_x = float(np.clip(-dx, -2.5, 2.5))
    shift_y = float(np.clip(-dy, -2.5, 2.5))
    taper = np.clip(1.0 - (yy - 416.0) / 260.0, 0.0, 1.0)
    aligned = cv2.remap(
        aligned,
        np.clip(xx - shift_x * taper, 0, W - 1),
        np.clip(yy - shift_y * taper, 0, H - 1),
        interpolation=cv2.INTER_CUBIC,
        borderMode=cv2.BORDER_REPLICATE,
    )

    # Subtle rich jewel-contrast lift + calm bottom HUD shadow (y >= 88%)
    aligned_f = aligned.astype(np.float32)
    aligned_f = np.clip((aligned_f - 122.0) * 1.05 + 124.0, 0.0, 255.0)
    bot_shadow = np.clip((yy / H - 0.88) / 0.12, 0.0, 1.0) ** 1.65
    deep_plum = np.array([18.0, 10.0, 22.0], dtype=np.float32)
    aligned_f = aligned_f * (1.0 - bot_shadow[:, :, None] * 0.44) + deep_plum * (bot_shadow[:, :, None] * 0.44)
    aligned_u8 = np.clip(aligned_f, 0, 255).astype(np.uint8)
    Image.fromarray(aligned_u8, "RGB").save(ROOM_OUT / "maximalist_corridor.png", optimize=True)

    # --- 1B. Corridor stained-glass & gilded filigree flow map (1024x480 RGBA) ---
    fw, fh = 1024, 480
    fy, fx = np.mgrid[0:fh, 0:fw].astype(np.float32)
    ux = fx / fw
    uy = fy / fh
    # Ornate kaleidoscopic diamond shimmer across the mosaic floor + golden glint breath on arches/astrolabes
    k_ang = np.sin(ux * math.tau * 3.0 + uy * 8.0) * 0.30 + np.cos(ux * math.tau * 2.0 - uy * 6.0) * 0.22
    vx = np.cos(k_ang) * 0.5 + 0.5
    vy = np.sin(k_ang) * 0.5 + 0.5
    floor_mosaic = np.clip((uy - 0.43) / 0.22, 0.0, 1.0) * 0.65
    filigree_band = np.exp(-((uy - 0.24) ** 2) / 0.032) * 0.48
    coh = np.clip(0.18 + floor_mosaic + filigree_band, 0.0, 1.0)
    order = np.clip(np.hypot((ux - 0.65) * 1.35, uy - 0.44) / 1.12, 0.0, 1.0)
    corr_flow = np.dstack([
        np.clip(vx * 255.0, 0, 255).astype(np.uint8),
        np.clip(vy * 255.0, 0, 255).astype(np.uint8),
        np.clip(coh * 255.0, 0, 255).astype(np.uint8),
        np.clip(order * 255.0, 0, 255).astype(np.uint8),
    ])
    Image.fromarray(corr_flow, "RGBA").save(ROOM_OUT / "maximalist_corridor_flow.png", optimize=True)

    # --- 1C. Gothic Stained-Glass Rose Window Sky Panorama (2048x960 RGB) ---
    # Auto-lock the Golden Sun-in-Splendor rose-window astrolabe medallion DEAD-CENTER in Arch #3
    # (pano_u = 0.640 at corridor uv_x = 0.625) and frame full circular rose medallion + cathedral spires
    # inside the visible window band (pano_v = 0.170..0.415 -> pano y = 163..398)!
    raw_sky = np.array(Image.open(SRC_DIR / "maximalist_sky_raw.jpg").convert("RGB"))
    sh, sw = raw_sky.shape[:2]
    sun_roi = raw_sky[: int(sh * 0.50), int(sw * 0.55) : int(sw * 0.85)]
    sun_mask = (sun_roi[:, :, 0] > 245) & (sun_roi[:, :, 1] > 215) & (sun_roi[:, :, 2] < 150)
    if sun_mask.any():
        _, sxs = np.where(sun_mask)
        sun_u = (int(sw * 0.55) + float(np.median(sxs))) / sw
    else:
        sun_u = 0.675
    target_sun_u = 0.640
    roll_px = int(round((target_sun_u - sun_u) * sw))
    raw_sky = np.roll(raw_sky, shift=roll_px, axis=1)

    upper_cut = int(round(sh * 0.96))
    zenith_pad = 134
    # Mirror-smooth zenith extension in deep midnight-cobalt above the rose window so Arch #3 frames the whole sun!
    top_band = raw_sky[:48, :][::-1, :]
    top_strip = cv2.resize(top_band, (2048, zenith_pad), interpolation=cv2.INTER_CUBIC)
    sky_body = cv2.resize(raw_sky[:upper_cut, :], (2048, 466 - zenith_pad), interpolation=cv2.INTER_LANCZOS4)
    sky_hero = np.vstack([top_strip, sky_body])
    # Smooth 12px seam blend between zenith extension and sky body
    for row in range(zenith_pad - 6, zenith_pad + 6):
        sky_hero[row] = (
            sky_hero[row - 1].astype(np.float32) * 0.35
            + sky_hero[row].astype(np.float32) * 0.30
            + sky_hero[row + 1].astype(np.float32) * 0.35
        ).astype(np.uint8)
    sky_lower = cv2.resize(raw_sky[upper_cut:, :], (2048, 960 - 466), interpolation=cv2.INTER_LANCZOS4)
    pano = np.vstack([sky_hero, sky_lower])
    Image.fromarray(pano, "RGB").save(ROOM_OUT / "maximalist_sky_panorama.png", optimize=True)

    # Sky flow map (1024x480 RGBA): concentric golden astrolabe swirl around Arch #3 rose sun + manuscript mist
    mdx = (ux - 0.64) * 2.133
    mdy = uy - 0.21
    mr = np.hypot(mdx, mdy)
    tang = np.arctan2(mdy, mdx) + math.pi * 0.5
    s_ang = tang * np.exp(-mr * mr / 0.09) + np.sin(ux * math.tau * 2.0 + uy * 3.5) * 0.22
    s_vx = np.cos(s_ang) * 0.5 + 0.5
    s_vy = np.sin(s_ang) * 0.5 + 0.5
    s_coh = np.clip(0.38 + 0.44 * np.exp(-mr * mr / 0.055) + 0.22 * np.exp(-((uy - 0.28) ** 2) / 0.04), 0.0, 1.0)
    sky_flow = np.dstack([
        np.clip(s_vx * 255.0, 0, 255).astype(np.uint8),
        np.clip(s_vy * 255.0, 0, 255).astype(np.uint8),
        np.clip(s_coh * 255.0, 0, 255).astype(np.uint8),
        np.full((fh, fw), 255, dtype=np.uint8),
    ])
    Image.fromarray(sky_flow, "RGBA").save(ROOM_OUT / "maximalist_sky_flow.png", optimize=True)

    # Composite audit using exact journey_sky_backdrop.gdshader pano_uv mapping!
    ref_a = ref_rgba[:, :, 3:4].astype(np.float32) / 255.0
    uv_x = xx / W
    uv_y = yy / H
    pano_u = (0.055 + (0.945 - 0.055) * ((uv_x + 0.032) % 1.0)) * (W - 1)
    pano_v = np.clip(uv_y * 1.16 + 0.012, 0.004, 0.475) * (H - 1)
    sampled_sky = cv2.remap(pano, pano_u.astype(np.float32), pano_v.astype(np.float32), interpolation=cv2.INTER_LINEAR)
    comp_audit = sampled_sky.astype(np.float32) * (1.0 - ref_a) + aligned_u8.astype(np.float32) * ref_a
    Image.fromarray(np.clip(comp_audit, 0, 255).astype(np.uint8)).resize((1280, 600), Image.Resampling.LANCZOS).save(
        MAX_WORK / "maximalist_corridor_sky_composite_audit.png"
    )
    print(
        f"[Maximalist Corridor & Sky] win_src=({sx0:.0f}..{sx1:.0f}, {sy0:.0f}..{sy1:.0f}) -> "
        f"win_ref=({rx0:.0f}..{rx1:.0f}, {ry0:.0f}..{ry1:.0f}), horizon_src={horizon_src:.1f}/{rh}, "
        f"residual=({shift_x:.2f},{shift_y:.2f})"
    )


# ==============================================================================
# 2. GILDED ASTROLABE STAINED-GLASS WHALE SPINE 4.2 SKIN ('maximalist', PAGE 6)
# ==============================================================================
def paint_maximalist_ribbon(
    w: int,
    h: int,
    jewel_rgb: tuple[int, int, int],
    gold_rgb: tuple[int, int, int],
    accent_rgb: tuple[int, int, int],
    seed: int,
    wave_amp: float = 17.0,
    thickness: float = 19.0,
) -> Image.Image:
    """Ornate illuminated manuscript gold-filigree & jeweled leaded stained-glass ribbon."""
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    t_x = np.clip((xx - 8.0) / max(1.0, w - 16.0), 0.0, 1.0)
    phase = float(rng.uniform(0.0, math.tau))
    cy = h * 0.5 + np.sin(t_x * math.pi * 2.15 + phase) * wave_amp
    taper = np.maximum(np.sin(np.clip(t_x, 0.0, 1.0) * math.pi), 0.0) ** 0.65
    half_t = thickness * (0.28 + 0.85 * taper)

    rel_y = (yy - cy) / np.maximum(half_t, 1.0)
    dist = np.abs(rel_y)

    body = np.clip(1.0 - (dist - 0.65) / 0.35, 0.0, 1.0)
    gold_trim = np.exp(-((dist - 0.72) ** 2) / 0.025)
    lead_edge = np.exp(-((dist - 0.90) ** 2) / 0.014)

    # Repeating stained-glass diamond leaded facets & gold-leaf filigree beads along the ribbon spine!
    diamond = np.abs(np.sin(t_x * math.pi * 11.0 + rel_y * 1.4)) * np.abs(np.cos(t_x * math.pi * 11.0 - rel_y * 1.4))
    bead = np.exp(-((rel_y ** 2) / 0.14 + (np.sin(t_x * math.pi * 18.0) ** 2) / 0.18))

    jewel_arr = np.array(jewel_rgb, dtype=np.float32)
    gold_arr = np.array(gold_rgb, dtype=np.float32)
    acc_arr = np.array(accent_rgb, dtype=np.float32)
    dark_lead = np.array([26.0, 20.0, 30.0], dtype=np.float32)

    rgb = jewel_arr * (0.62 + 0.55 * diamond[:, :, None]) + acc_arr * (0.35 * (1.0 - diamond[:, :, None]))
    rgb = rgb * (1.0 - gold_trim[:, :, None] * 0.88) + gold_arr * (gold_trim[:, :, None] * 0.88)
    rgb = rgb * (1.0 - bead[:, :, None] * 0.78) + np.array([255.0, 238.0, 178.0]) * (bead[:, :, None] * 0.78)
    rgb = rgb * (1.0 - lead_edge[:, :, None] * 0.82) + dark_lead * (lead_edge[:, :, None] * 0.82)

    alpha = np.clip((body * 0.86 + gold_trim * 0.52 + lead_edge * 0.65) * (taper ** 0.22), 0.0, 0.98)
    alpha *= (xx >= 5.0) & (xx <= w - 5.0)

    rgba = np.dstack([
        np.clip(rgb, 0, 255).astype(np.uint8),
        np.clip(alpha * 255.0, 0, 255).astype(np.uint8),
    ])
    return Image.fromarray(rgba, "RGBA")


def paint_maximalist_charm(size: int, kind: str) -> Image.Image:
    """Maximalist floating charms: brass astrolabe gear, illuminated 8-pt gold starburst, jeweled crescent."""
    sz = size * 2
    im = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    c = sz * 0.5
    gold = (232, 186, 66, 250)
    gold_hi = (255, 236, 152, 252)
    gold_dk = (144, 96, 24, 250)
    lead = (30, 22, 34, 245)

    if kind == "gear":
        # Brass celestial astrolabe cogwheel with glowing ruby cabochon core
        r_out = sz * 0.37
        r_in = sz * 0.29
        pts = []
        teeth = 12
        for i in range(teeth * 2):
            ang = i * math.tau / (teeth * 2)
            r = r_out if i % 2 == 0 else r_in
            pts.append((c + math.cos(ang) * r, c + math.sin(ang) * r))
        d.polygon(pts, fill=gold, outline=lead)
        d.ellipse([c - sz * 0.25, c - sz * 0.25, c + sz * 0.25, c + sz * 0.25], fill=gold_dk, outline=lead, width=3)
        d.ellipse([c - sz * 0.20, c - sz * 0.20, c + sz * 0.20, c + sz * 0.20], fill=(28, 38, 62, 235), outline=gold_hi, width=2)
        for i in range(4):
            a = i * math.pi * 0.5
            d.line([(c - math.cos(a) * sz * 0.20, c - math.sin(a) * sz * 0.20),
                    (c + math.cos(a) * sz * 0.20, c + math.sin(a) * sz * 0.20)], fill=gold, width=3)
        d.ellipse([c - sz * 0.10, c - sz * 0.10, c + sz * 0.10, c + sz * 0.10], fill=(218, 42, 64, 255), outline=gold_hi, width=2)
        d.ellipse([c - sz * 0.04, c - sz * 0.06, c + sz * 0.01, c - sz * 0.01], fill=(255, 210, 220, 240))
    elif kind == "starburst":
        # Medieval illuminated manuscript 8-pointed burnished gold star with sapphire core
        pts = []
        for i in range(16):
            ang = -math.pi * 0.5 + i * math.tau / 16.0
            r = sz * (0.42 if i % 4 == 0 else (0.31 if i % 2 == 0 else 0.14))
            pts.append((c + math.cos(ang) * r, c + math.sin(ang) * r))
        d.polygon(pts, fill=gold, outline=lead)
        inner_pts = []
        for i in range(16):
            ang = -math.pi * 0.5 + i * math.tau / 16.0
            r = sz * (0.28 if i % 4 == 0 else (0.20 if i % 2 == 0 else 0.09))
            inner_pts.append((c + math.cos(ang) * r, c + math.sin(ang) * r))
        d.polygon(inner_pts, fill=gold_hi)
        d.ellipse([c - sz * 0.09, c - sz * 0.09, c + sz * 0.09, c + sz * 0.09], fill=(38, 122, 224, 255), outline=gold_hi, width=2)
    else:
        # Burnished gold Gothic crescent moon inlaid with emerald & pearl gems
        outer, inner = [], []
        for i in range(25):
            a = -math.pi * 0.68 + i * (math.pi * 1.36 / 24.0)
            outer.append((c - sz * 0.05 + math.cos(a) * sz * 0.39, c + math.sin(a) * sz * 0.39))
        for i in range(24, -1, -1):
            a = -math.pi * 0.56 + i * (math.pi * 1.12 / 24.0)
            inner.append((c + sz * 0.11 + math.cos(a) * sz * 0.27, c + math.sin(a) * sz * 0.28))
        d.polygon(outer + inner, fill=gold, outline=lead)
        d.line(outer, fill=gold_hi, width=max(2, sz // 40))
        d.ellipse([c - sz * 0.29, c - sz * 0.07, c - sz * 0.15, c + sz * 0.07], fill=(22, 168, 134, 252), outline=gold_hi, width=2)
        d.ellipse([c - sz * 0.21, c - sz * 0.22, c - sz * 0.11, c - sz * 0.12], fill=(248, 240, 222, 245))
        d.ellipse([c - sz * 0.21, c + sz * 0.12, c - sz * 0.11, c + sz * 0.22], fill=(214, 46, 68, 248))

    return im.filter(ImageFilter.GaussianBlur(radius=0.4)).resize((size, size), Image.Resampling.LANCZOS)


def build_maximalist_spine_skin() -> None:
    MAX_WORK.mkdir(parents=True, exist_ok=True)
    MAX_PARTS_DIR.mkdir(parents=True, exist_ok=True)

    parts_meta = json.loads((WORK / "parts_meta.json").read_text(encoding="utf-8"))
    orig_clean = np.array(Image.open(WORK / "imagination_beast_clean.png").convert("RGBA"))
    H, W = orig_clean.shape[:2]  # 795 x 1404

    raw_rgb = np.array(Image.open(SRC_DIR / "maximalist_whale_raw.jpg").convert("RGB"))
    max_rgba = chroma_key_maximalist_green(raw_rgb, allow_interior_holes=True)

    ys_o, xs_o = np.where(orig_clean[:, :, 3] > 20)
    ox0, oy0, ox1, oy1 = int(xs_o.min()), int(ys_o.min()), int(xs_o.max()), int(ys_o.max())
    ow, oh = ox1 - ox0 + 1, oy1 - oy0 + 1

    ys_p, xs_p = np.where(max_rgba[:, :, 3] > 24)
    px0, py0, px1, py1 = int(xs_p.min()), int(ys_p.min()), int(xs_p.max()), int(ys_p.max())
    crop_p = max_rgba[py0:py1 + 1, px0:px1 + 1]
    resized_p = cv2.resize(crop_p, (ow, oh), interpolation=cv2.INTER_AREA)

    canvas = np.zeros((H, W, 4), dtype=np.uint8)
    canvas[oy0:oy0 + oh, ox0:ox0 + ow] = resized_p

    orig_mask = (orig_clean[:, :, 3] > 20).astype(np.uint8)
    best_iou = -1.0
    best_shift = (0, 0)
    for dy in range(-10, 11, 2):
        for dx in range(-10, 11, 2):
            m = np.float32([[1, 0, dx], [0, 1, dy]])
            shifted_a = cv2.warpAffine(canvas[:, :, 3], m, (W, H), flags=cv2.INTER_LINEAR)
            pm = (shifted_a > 24).astype(np.uint8)
            inter = int((orig_mask & pm).sum())
            union = int((orig_mask | pm).sum())
            iou = inter / max(1, union)
            if iou > best_iou:
                best_iou = iou
                best_shift = (dx, dy)
    if best_shift != (0, 0):
        m = np.float32([[1, 0, best_shift[0]], [0, 1, best_shift[1]]])
        canvas = cv2.warpAffine(canvas, m, (W, H), flags=cv2.INTER_LINEAR)

    print(f"[Maximalist Whale] Aligned to ({ox0},{oy0},{ow},{oh}) shift={best_shift} IoU={best_iou:.3f}")
    Image.fromarray(canvas, "RGBA").save(MAX_WORK / "maximalist_whale_aligned.png")

    def load_default_full_mask(part_name: str) -> tuple[np.ndarray, tuple[int, int, int, int]]:
        pm = parts_meta["parts"][part_name]
        x0, y0, pw, ph = pm["x0"], pm["y0"], pm["w"], pm["h"]
        p_im = np.array(Image.open(WORK / "parts" / f"{part_name}.png").convert("RGBA"))
        full_a = np.zeros((H, W), dtype=np.uint8)
        full_a[y0:y0 + ph, x0:x0 + pw] = p_im[:, :, 3]
        return full_a, (x0, y0, pw, ph)

    mask_fin_near, box_fin_near = load_default_full_mask("fin_near")
    mask_fin_far, box_fin_far = load_default_full_mask("fin_far")
    mask_jaw, box_jaw = load_default_full_mask("jaw_lower")
    mask_eye, box_eye = load_default_full_mask("eye_iris")
    mask_torso, box_torso = load_default_full_mask("torso_mesh")
    mask_mouth, box_mouth = load_default_full_mask("mouth_interior")

    outside_default_whale = ~cv2.dilate((orig_clean[:, :, 3] > 20).astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)

    def slice_anatomical(part_mask: np.ndarray, box: tuple[int, int, int, int], dilate_px: int = 8) -> np.ndarray:
        x0, y0, pw, ph = box
        region_allow = cv2.dilate((part_mask > 12).astype(np.uint8), np.ones((dilate_px * 2 + 1, dilate_px * 2 + 1), np.uint8))
        cut_boundary = part_mask.astype(np.float32) / 255.0
        missing = (part_mask > 140) & (canvas[:, :, 3] < 120)
        rgb_src = canvas[:, :, :3].copy()
        if missing.any():
            rgb_src = cv2.inpaint(rgb_src, (missing.astype(np.uint8) * 255), 5, cv2.INPAINT_NS)
        eff_canvas_a = np.where(missing, 1.0, canvas[:, :, 3].astype(np.float32) / 255.0)
        combined_a = np.where(
            part_mask > 12,
            np.minimum(cut_boundary, eff_canvas_a),
            np.where(outside_default_whale & (region_allow > 0), canvas[:, :, 3].astype(np.float32) / 255.0, 0.0),
        )
        out_full = np.zeros((H, W, 4), dtype=np.uint8)
        out_full[:, :, :3] = rgb_src
        out_full[:, :, 3] = np.clip(combined_a * 255.0, 0, 255).astype(np.uint8)
        return out_full[y0:y0 + ph, x0:x0 + pw].copy()

    part_fin_near = slice_anatomical(mask_fin_near, box_fin_near, dilate_px=10)
    part_fin_far = slice_anatomical(mask_fin_far, box_fin_far, dilate_px=10)
    part_jaw = slice_anatomical(mask_jaw, box_jaw, dilate_px=10)
    part_eye = slice_anatomical(mask_eye, box_eye, dilate_px=4)

    # Reconstruct torso behind fin_near with gilded indigo & antique gold-filigree Wunderkammer cabinet fill!
    torso_full = np.zeros((H, W, 4), dtype=np.uint8)
    fin_overlap_raw = (mask_fin_near > 45) & (mask_torso > 24)
    fin_overlap = (cv2.dilate(fin_overlap_raw.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0) & (mask_torso > 20)
    missing_torso = (mask_torso > 120) & (canvas[:, :, 3] < 120)
    inpaint_rgb = cv2.inpaint(canvas[:, :, :3], ((fin_overlap | missing_torso).astype(np.uint8) * 255), 7, cv2.INPAINT_NS)
    yy_t, xx_t = np.mgrid[0:H, 0:W].astype(np.float32)
    filigree_wave = 0.5 + 0.5 * np.sin(xx_t * 0.045 + yy_t * 0.05) * np.cos(xx_t * 0.03 - yy_t * 0.035)
    cabinet_fill = (
        np.array([34.0, 48.0, 62.0], dtype=np.float32) * (0.68 + 0.32 * (1.0 - filigree_wave[:, :, None]))
        + np.array([178.0, 142.0, 64.0], dtype=np.float32) * (0.32 * filigree_wave[:, :, None])
    )
    inpaint_f = inpaint_rgb.astype(np.float32) * 0.55 + cabinet_fill * 0.45
    inpaint_u8 = np.clip(inpaint_f, 0, 255).astype(np.uint8)

    torso_full[:, :, :3] = np.where((fin_overlap | missing_torso)[:, :, None], inpaint_u8, canvas[:, :, :3])
    torso_cut = mask_torso.astype(np.float32) / 255.0
    torso_allow = cv2.dilate((mask_torso > 12).astype(np.uint8), np.ones((21, 21), np.uint8)) > 0
    torso_a = np.where(
        fin_overlap | missing_torso,
        torso_cut,
        np.where(
            mask_torso > 12,
            np.minimum(torso_cut, canvas[:, :, 3].astype(np.float32) / 255.0),
            np.where(outside_default_whale & torso_allow, canvas[:, :, 3].astype(np.float32) / 255.0, 0.0),
        ),
    )
    torso_full[:, :, 3] = np.clip(torso_a * 255.0, 0, 255).astype(np.uint8)
    tx0, ty0, tw_b, th_b = box_torso
    part_torso = torso_full[ty0:ty0 + th_b, tx0:tx0 + tw_b].copy()

    # Mouth interior: starry deep emerald-indigo & burnished antique gold-leaf alchemy spiral vortex!
    mx0, my0, mw_b, mh_b = box_mouth
    yy_m, xx_m = np.mgrid[0:mh_b, 0:mw_b].astype(np.float32)
    r_m = np.hypot((xx_m - mw_b * 0.34) / 1.32, yy_m - mh_b * 0.48)
    ang_m = np.arctan2(yy_m - mh_b * 0.48, (xx_m - mw_b * 0.34) / 1.32)
    spiral = np.sin(r_m * 0.25 - ang_m * 2.0) * 0.5 + 0.5
    depth = np.clip(1.0 - r_m / (mw_b * 0.54), 0.16, 1.0)
    gold_leaf = np.clip((spiral - 0.68) / 0.32, 0.0, 1.0) * depth
    m_r = 14.0 + 26.0 * spiral * depth + 206.0 * gold_leaf
    m_g = 38.0 + 54.0 * spiral * depth + 148.0 * gold_leaf
    m_b = 52.0 + 44.0 * spiral * depth + 36.0 * gold_leaf
    m_rgb = np.clip(np.dstack([m_r, m_g, m_b]), 0, 255).astype(np.uint8)
    part_mouth = np.dstack([m_rgb, mask_mouth[my0:my0 + mh_b, mx0:mx0 + mw_b]])

    max_parts: dict[str, Image.Image] = {
        "torso_mesh": Image.fromarray(part_torso, "RGBA"),
        "mouth_interior": Image.fromarray(part_mouth, "RGBA"),
        "jaw_lower": Image.fromarray(part_jaw, "RGBA"),
        "eye_iris": Image.fromarray(part_eye, "RGBA"),
        "fin_near": Image.fromarray(part_fin_near, "RGBA"),
        "fin_far": Image.fromarray(part_fin_far, "RGBA"),
        # 3 illuminated manuscript gold-leaf & stained-glass leaded ribbons!
        "ribbon_cobalt": paint_maximalist_ribbon(
            parts_meta["parts"]["ribbon_cobalt"]["w"],
            parts_meta["parts"]["ribbon_cobalt"]["h"],
            jewel_rgb=(36, 98, 198),
            gold_rgb=(236, 192, 74),
            accent_rgb=(126, 72, 186),
            seed=1001, wave_amp=17.0, thickness=19.0,
        ),
        "ribbon_gold": paint_maximalist_ribbon(
            parts_meta["parts"]["ribbon_gold"]["w"],
            parts_meta["parts"]["ribbon_gold"]["h"],
            jewel_rgb=(196, 38, 62),
            gold_rgb=(246, 206, 86),
            accent_rgb=(228, 148, 42),
            seed=1002, wave_amp=15.0, thickness=16.0,
        ),
        "ribbon_crimson": paint_maximalist_ribbon(
            parts_meta["parts"]["ribbon_crimson"]["w"],
            parts_meta["parts"]["ribbon_crimson"]["h"],
            jewel_rgb=(20, 142, 118),
            gold_rgb=(232, 186, 68),
            accent_rgb=(146, 62, 178),
            seed=1003, wave_amp=14.0, thickness=14.0,
        ),
        "doodle_star_a": paint_maximalist_charm(parts_meta["parts"]["doodle_star_a"]["w"], "gear"),
        "doodle_star_b": paint_maximalist_charm(parts_meta["parts"]["doodle_star_b"]["w"], "starburst"),
        "doodle_crescent": paint_maximalist_charm(parts_meta["parts"]["doodle_crescent"]["w"], "crescent"),
    }

    for pname, pim in max_parts.items():
        pim.save(MAX_PARTS_DIR / f"{pname}.png")

    # Pack Page 6 (`imagination_beast_maximalist.png`) at BIT-EXACT 1:1 UV coordinates matching Page 1!
    # Preserves Pages 1-5 (`default`, `collage`, `picasso`, `inkwash`, `aero`) UNTOUCHED!
    atlas_path = SPINE_OUT / "imagination_beast.atlas"
    existing_atlas = atlas_path.read_text(encoding="utf-8")
    p6_marker = "\nimagination_beast_maximalist.png\n"
    if p6_marker in existing_atlas:
        prev_pages = existing_atlas.split(p6_marker, 1)[0].rstrip("\n") + "\n"
    else:
        prev_pages = existing_atlas.rstrip("\n") + "\n"

    p1_section = prev_pages.split("\nimagination_beast_collage.png\n", 1)[0]
    PW = PH = 0
    rects: dict[str, tuple[int, int]] = {}
    p1_sizes: dict[str, tuple[int, int]] = {}
    cur_part: str | None = None
    for raw_line in p1_section.splitlines():
        line = raw_line.strip()
        if not line or line == "imagination_beast.png":
            continue
        if line.startswith("size:") and cur_part is None:
            pw_s, ph_s = line.split(":", 1)[1].split(",")
            PW, PH = int(pw_s.strip()), int(ph_s.strip())
        elif not raw_line.startswith(" ") and ":" not in line:
            cur_part = line
        elif cur_part is not None and line.startswith("xy:"):
            rx_s, ry_s = line.split(":", 1)[1].split(",")
            rects[cur_part] = (int(rx_s.strip()), int(ry_s.strip()))
        elif cur_part is not None and line.startswith("size:"):
            rw_s, rh_s = line.split(":", 1)[1].split(",")
            p1_sizes[cur_part] = (int(rw_s.strip()), int(rh_s.strip()))

    assert PW == 2048 and PH == 1024, f"Unexpected Page 1 atlas size: {PW}x{PH}"
    assert set(rects.keys()) == set(max_parts.keys()), f"Part mismatch: {set(rects) ^ set(max_parts)}"
    for key, pim in max_parts.items():
        assert pim.size == p1_sizes[key], f"Maximalist part '{key}' size {pim.size} != Page 1 size {p1_sizes[key]}"

    page = Image.new("RGBA", (PW, PH), (0, 0, 0, 0))
    for key, (rx, ry) in rects.items():
        page.paste(max_parts[key], (rx, ry))
    page_arr = bleed_transparent_rgb(np.array(page), iterations=2)
    Image.fromarray(page_arr, "RGBA").save(SPINE_OUT / "imagination_beast_maximalist.png", optimize=True)

    page6_lines = [
        "",
        "imagination_beast_maximalist.png",
        f"size: {PW},{PH}",
        "format: RGBA8888",
        "filter: Linear,Linear",
        "repeat: none",
    ]
    for key in rects:
        rx, ry = rects[key]
        iw, ih = max_parts[key].size
        page6_lines += [
            f"maximalist/{key}",
            "  rotate: false",
            f"  xy: {rx}, {ry}",
            f"  size: {iw}, {ih}",
            f"  orig: {iw}, {ih}",
            "  offset: 0, 0",
            "  index: -1",
        ]
    full_atlas = prev_pages + "\n".join(page6_lines) + "\n"
    atlas_path.write_text(full_atlas, encoding="utf-8", newline="\n")

    spatlas_path = SPINE_OUT / "imagination_beast.spatlas"
    spatlas = json.loads(spatlas_path.read_text(encoding="utf-8"))
    spatlas["atlas_data"] = full_atlas
    spatlas_path.write_text(json.dumps(spatlas, indent=2), encoding="utf-8", newline="\n")

    spjson_path = SPINE_OUT / "imagination_beast.spjson"
    spjson = json.loads(spjson_path.read_text(encoding="utf-8"))
    default_skin = next(s for s in spjson["skins"] if s["name"] == "default")
    max_attachments = copy.deepcopy(default_skin["attachments"])
    for slot_name, slot_atts in max_attachments.items():
        for att_name, att in slot_atts.items():
            orig_path = att.get("path", att_name)
            att["path"] = f"maximalist/{orig_path}"

    spjson["skins"] = [s for s in spjson["skins"] if s["name"] != "maximalist"]
    spjson["skins"].append({"name": "maximalist", "attachments": max_attachments})
    spjson_path.write_text(json.dumps(spjson, separators=(",", ":")), encoding="utf-8", newline="\n")

    skin_names = [s["name"] for s in spjson["skins"]]
    print(f"[Maximalist Spine Skin] Packed 12 parts -> imagination_beast_maximalist.png ({PW}x{PH}); skins={skin_names}")

    # Side-by-side audit comparing default vs reconstructed Gilded Stained-Glass Whale
    bg = np.full((H, W, 3), (44, 18, 30), dtype=np.float32)

    def comp_layer(dst, part_arr, bx, by):
        ph_l, pw_l = part_arr.shape[:2]
        a = part_arr[:, :, 3:4].astype(np.float32) / 255.0
        dst[by:by + ph_l, bx:bx + pw_l] = (
            dst[by:by + ph_l, bx:bx + pw_l] * (1.0 - a) + part_arr[:, :, :3].astype(np.float32) * a
        )

    recon_max = bg.copy()
    for lname in ["fin_far", "mouth_interior", "torso_mesh", "eye_iris", "jaw_lower", "fin_near"]:
        pm = parts_meta["parts"][lname]
        comp_layer(recon_max, np.array(max_parts[lname]), pm["x0"], pm["y0"])
    orig_vis = (
        np.full((H, W, 3), (24, 30, 48), dtype=np.float32) * (1.0 - orig_clean[:, :, 3:4].astype(np.float32) / 255.0)
        + orig_clean[:, :, :3].astype(np.float32) * (orig_clean[:, :, 3:4].astype(np.float32) / 255.0)
    )
    audit_pair = np.hstack([
        cv2.resize(orig_vis.astype(np.uint8), (702, 398), interpolation=cv2.INTER_AREA),
        cv2.resize(recon_max.astype(np.uint8), (702, 398), interpolation=cv2.INTER_AREA),
    ])
    Image.fromarray(audit_pair).save(MAX_WORK / "maximalist_skin_audit.png")


# ==============================================================================
# 3. CHROMA-KEY EXTRACT 6 MAXIMALIST STAGE & VFX PROPS
# ==============================================================================
def _fit_clean_prop(rgba: np.ndarray, out_w: int, out_h: int, margin: int = 12) -> Image.Image:
    ys, xs = np.where(rgba[:, :, 3] > 20)
    assert len(xs) > 0, "Empty Maximalist prop cell!"
    crop = rgba[int(ys.min()):int(ys.max()) + 1, int(xs.min()):int(xs.max()) + 1]
    ch, cw = crop.shape[:2]
    avail_w = out_w - margin * 2
    avail_h = out_h - margin * 2
    sc = min(avail_w / max(1, cw), avail_h / max(1, ch))
    nw = max(1, int(round(cw * sc)))
    nh = max(1, int(round(ch * sc)))
    res = cv2.resize(crop, (nw, nh), interpolation=cv2.INTER_AREA)

    canvas = Image.new("RGBA", (out_w, out_h), (0, 0, 0, 0))
    ox = (out_w - nw) // 2
    oy = (out_h - nh) // 2
    canvas.alpha_composite(Image.fromarray(res, "RGBA"), (ox, oy))
    return canvas


def build_maximalist_theatre_props() -> None:
    THEATRE_OUT.mkdir(parents=True, exist_ok=True)
    sheet = np.array(Image.open(SRC_DIR / "maximalist_props_sheet_raw.jpg").convert("RGB"))
    sh, sw = sheet.shape[:2]
    row_h = sh // 2
    col_w = sw // 3

    specs = [
        (0, 0, "maximalist_rose_halo.png", 384, 384, True),
        (0, 1, "maximalist_butterfly.png", 256, 200, True),
        (0, 2, "maximalist_astrolabe.png", 256, 256, True),
        (1, 0, "maximalist_alchemy_phial.png", 224, 256, False),
        (1, 1, "maximalist_gilded_slash.png", 320, 256, True),
        (1, 2, "maximalist_illuminated_crest.png", 256, 256, True),
    ]
    extracted: list[tuple[str, Image.Image]] = []
    for r, c, fname, ow, oh, allow_holes in specs:
        cell = sheet[r * row_h:(r + 1) * row_h, c * col_w:(c + 1) * col_w]
        rgba = chroma_key_maximalist_green(cell, allow_interior_holes=allow_holes)
        out = _fit_clean_prop(rgba, ow, oh, margin=12)
        out.save(THEATRE_OUT / fname, optimize=True)
        extracted.append((fname, out))

    audit = Image.new("RGB", (960, 640), (24, 18, 30))
    for idx, (_, pim) in enumerate(extracted):
        rr, cc = divmod(idx, 3)
        cell_bg = Image.new("RGB", (320, 320), (36, 16, 28) if idx % 2 == 0 else (18, 52, 52))
        thumb = pim.copy()
        thumb.thumbnail((280, 280), Image.Resampling.LANCZOS)
        ox = (320 - thumb.width) // 2
        oy = (320 - thumb.height) // 2
        cell_bg.paste(thumb, (ox, oy), thumb)
        audit.paste(cell_bg, (cc * 320, rr * 320))
    audit.save(MAX_WORK / "maximalist_props_audit.png")
    print(f"[Maximalist Theatre Props] Extracted 6 ornate props -> {THEATRE_OUT}")


# ==============================================================================
# 4. STS2 FLAT-VECTOR POWER UI ICON FOR THINGS_MAXIMALISM_POWER (【极繁主义】)
# ==============================================================================
def chroma_key_magenta_power_icon(rgb: np.ndarray) -> np.ndarray:
    h, w = rgb.shape[:2]
    rf = rgb[:, :, 0].astype(np.float32)
    gf = rgb[:, :, 1].astype(np.float32)
    bf = rgb[:, :, 2].astype(np.float32)

    mag_score = np.minimum(rf, bf) - gf
    soft_bg = (mag_score > 36.0) & (rf > 110.0) & (bf > 110.0)
    pure_bg = mag_score > 115.0

    flood_mask = np.zeros((h + 2, w + 2), dtype=np.uint8)
    soft_u8 = soft_bg.astype(np.uint8) * 255
    for sx in range(0, w, max(1, w // 32)):
        if soft_u8[0, sx] and flood_mask[1, sx + 1] == 0:
            cv2.floodFill(soft_u8, flood_mask, (sx, 0), 128)
        if soft_u8[h - 1, sx] and flood_mask[h, sx + 1] == 0:
            cv2.floodFill(soft_u8, flood_mask, (sx, h - 1), 128)
    for sy in range(0, h, max(1, h // 32)):
        if soft_u8[sy, 0] and flood_mask[sy + 1, 1] == 0:
            cv2.floodFill(soft_u8, flood_mask, (0, sy), 128)
        if soft_u8[sy, w - 1] and flood_mask[sy + 1, w] == 0:
            cv2.floodFill(soft_u8, flood_mask, (w - 1, sy), 128)

    bg_region = flood_mask[1:-1, 1:-1] > 0
    # Also remove any enclosed interior pure-magenta pockets (e.g. gaps between crown prongs & starburst rays)
    n_lbl, lbl_h, stats_h, _ = cv2.connectedComponentsWithStats(pure_bg.astype(np.uint8), connectivity=8)
    for lbl in range(1, n_lbl):
        if stats_h[lbl, cv2.CC_STAT_AREA] >= 12:
            hole_seed = (lbl_h == lbl)
            hole_dil = cv2.dilate(hole_seed.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
            bg_region |= hole_seed | (hole_dil & soft_bg)
    bg_zone = cv2.dilate(bg_region.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
    bg_prob = np.clip((mag_score - 34.0) / 86.0, 0.0, 1.0)
    alpha = np.where(bg_zone, 1.0 - bg_prob, 1.0)
    alpha = np.where(pure_bg & bg_region, 0.0, alpha)
    alpha_u8 = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)

    clean_rgb = rgb.astype(np.float32).copy()
    edge_contaminated = bg_zone & ((alpha_u8 < 250) | (mag_score > 16.0))
    solid = (alpha_u8 >= 250) & (~edge_contaminated)
    known = solid.copy()
    for _ in range(5):
        dil = cv2.dilate(known.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
        ring = dil & (~known)
        if not ring.any():
            break
        s = cv2.blur(clean_rgb * known[:, :, None], (5, 5))
        c = cv2.blur(known.astype(np.float32), (5, 5))
        repl = s / np.maximum(c[:, :, None], 1e-6)
        need_fix = ring & edge_contaminated
        clean_rgb[need_fix] = repl[need_fix]
        known = dil

    return np.dstack([np.clip(clean_rgb, 0, 255).astype(np.uint8), alpha_u8])


def build_maximalism_power_icon() -> None:
    POWER_OUT.mkdir(parents=True, exist_ok=True)
    ATLAS_SPRITE_OUT.mkdir(parents=True, exist_ok=True)
    MAX_WORK.mkdir(parents=True, exist_ok=True)

    raw_rgb = np.array(Image.open(SRC_DIR / "things_maximalism_power_raw.jpg").convert("RGB"))
    rgba = chroma_key_magenta_power_icon(raw_rgb)
    ys, xs = np.where(rgba[:, :, 3] > 24)
    assert len(xs) > 0, "Empty Maximalism power icon!"
    crop = rgba[int(ys.min()):int(ys.max()) + 1, int(xs.min()):int(xs.max()) + 1]
    ch, cw = crop.shape[:2]
    target_box = 216
    sc = min(target_box / max(1, cw), target_box / max(1, ch))
    nw, nh = max(1, int(round(cw * sc))), max(1, int(round(ch * sc)))
    resized = cv2.resize(crop, (nw, nh), interpolation=cv2.INTER_AREA)

    canvas_256 = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    ox = (256 - nw) // 2
    oy = (256 - nh) // 2
    canvas_256.alpha_composite(Image.fromarray(resized, "RGBA"), (ox, oy))

    bled_256 = Image.fromarray(bleed_transparent_rgb(np.array(canvas_256), iterations=2), "RGBA")
    bled_256.save(POWER_OUT / "things_maximalism_power.png", optimize=True)

    packed_64 = canvas_256.resize((64, 64), Image.Resampling.LANCZOS)
    bled_64 = Image.fromarray(bleed_transparent_rgb(np.array(packed_64), iterations=2), "RGBA")
    bled_64.save(POWER_OUT / "things_maximalism_power_packed.png", optimize=True)

    (ATLAS_SPRITE_OUT / "things_maximalism_power.tres").write_text(
        '[gd_resource type="AtlasTexture" load_steps=2 format=3]\n'
        '[ext_resource type="Texture2D" path="res://images/powers/things_maximalism_power_packed.png" id="1"]\n'
        '[resource]\n'
        'atlas = ExtResource("1")\n'
        'region = Rect2(0, 0, 64, 64)\n',
        encoding="utf-8",
        newline="\n",
    )

    audit = Image.new("RGB", (760, 320), (26, 30, 38))
    d = ImageDraw.Draw(audit)
    d.rectangle([0, 0, 300, 320], fill=(24, 28, 36))
    d.rectangle([300, 0, 530, 320], fill=(66, 26, 38))
    d.rectangle([530, 0, 760, 320], fill=(26, 68, 66))
    audit.paste(canvas_256, (22, 32), canvas_256)
    p128 = canvas_256.resize((128, 128), Image.Resampling.LANCZOS)
    p32 = canvas_256.resize((32, 32), Image.Resampling.LANCZOS)
    audit.paste(p128, (351, 32), p128)
    audit.paste(packed_64, (336, 198), packed_64)
    audit.paste(p32, (438, 214), p32)
    audit.paste(p128, (581, 32), p128)
    audit.paste(packed_64, (566, 198), packed_64)
    audit.paste(p32, (668, 214), p32)
    audit.save(MAX_WORK / "maximalist_power_audit.png")
    print(f"[Maximalism Power Icon] Built 256x256, 64x64 RGBA icons & .tres -> {POWER_OUT}")


def write_manifest() -> None:
    manifest = {
        "style": "maximalist",
        "theme": "Gothic Stained-Glass × Illuminated Manuscript × Victorian Cabinet of Curiosities (哥特彩窗 × 奇珍柜泥金手抄本极繁)",
        "generator": "image-generator (Antigravity built-in) + build_maximalist_assets.py",
        "assets": {
            "corridor": "images/rooms/imagination_beast/maximalist_corridor.png",
            "corridor_flow": "images/rooms/imagination_beast/maximalist_corridor_flow.png",
            "sky": "images/rooms/imagination_beast/maximalist_sky_panorama.png",
            "sky_flow": "images/rooms/imagination_beast/maximalist_sky_flow.png",
            "spine_skin": "STS2_Things/animations/monsters/imagination_beast/imagination_beast_maximalist.png",
            "theatre_motion_props": [
                "images/vfx/imagination_beast/maximalist/maximalist_rose_halo.png",
                "images/vfx/imagination_beast/maximalist/maximalist_butterfly.png",
                "images/vfx/imagination_beast/maximalist/maximalist_astrolabe.png",
                "images/vfx/imagination_beast/maximalist/maximalist_alchemy_phial.png",
                "images/vfx/imagination_beast/maximalist/maximalist_gilded_slash.png",
                "images/vfx/imagination_beast/maximalist/maximalist_illuminated_crest.png",
            ],
            "power_icons": [
                "images/powers/things_maximalism_power.png",
                "images/powers/things_maximalism_power_packed.png",
                "images/atlases/power_atlas.sprites/things_maximalism_power.tres",
            ],
        },
    }
    (SRC_DIR / "manifest.json").write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8", newline="\n")


def main() -> None:
    if "--skin-only" in sys.argv:
        build_maximalist_spine_skin()
        print("MAXIMALIST_SKIN_BUILD_PASS")
        return
    if "--power-only" in sys.argv:
        build_maximalism_power_icon()
        write_manifest()
        print("MAXIMALIST_POWER_ICON_BUILD_PASS")
        return

    build_maximalist_corridor_and_sky()
    build_maximalist_spine_skin()
    build_maximalist_theatre_props()
    build_maximalism_power_icon()
    write_manifest()
    print("MAXIMALIST_ALL_ASSETS_BUILD_PASS")


if __name__ == "__main__":
    main()
