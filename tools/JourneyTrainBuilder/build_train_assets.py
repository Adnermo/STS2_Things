#!/usr/bin/env python3
"""Deterministic asset builder for the Act 3 Journey Vintage Train (老式列车) backgrounds.

Produces matching 2048x960 (32:15) RGBA interior layers, grayscale window masks,
and dark foreground bottom-lip layers for BOTH structural presets:
  1. journey_train_intact  (完好老式列车: 6 panoramic arched windows across 32:15 -> 5 exact bays on 16:9)
  2. journey_train_ruined  (严重破坏老式列车: small jagged wall remnants only on far left/right, wide-open center)

Key guarantees:
  - 100% isotropic (zero vertical squashing) architectural upper walls ending cleanly at y = 47.2% (453px/960px).
  - Both shattered side wall remnants in Ruined framed cleanly inside the 16:9 viewport (x=8.3%..91.7%)
    while keeping ~62%+ of the center blown completely open to the sparkling blue ocean!
  - Zero butterfly mirror artifacts on the ruined deck sill or carpet runner.
  - Clean alpha un-premultiplication against #E6F7FF sky cutouts so wooden window frames, curtains,
    and ruined iron ribs have zero bright white halos against the animated blue sea backdrop.
"""

from __future__ import annotations

import shutil
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
SRC_DIR = ROOT / "source_assets" / "backgrounds" / "journey_train"
OUT_DIR = ROOT / "images" / "rooms" / "journey_train"
AUDIT_DIR = Path(r"C:\Users\adner\.gemini\antigravity\brain\72a88296-2a0f-46df-b54d-099dc639d4aa\scratch\train_audit")

RAW_INTACT_SRC = Path(r"C:\Users\adner\.gemini\antigravity\brain\72a88296-2a0f-46df-b54d-099dc639d4aa\journey_train_intact_raw_1796093713789.jpg")
RAW_RUINED_SRC = Path(r"C:\Users\adner\.gemini\antigravity\brain\72a88296-2a0f-46df-b54d-099dc639d4aa\journey_train_ruined_raw_v2_1796093694020.jpg")

TARGET_W = 2048
TARGET_H = 960
HORIZON_Y = 453  # 47.19% of 960px (ideal STS2 46%..50% horizon budget)


def ensure_raw_copies() -> tuple[Path, Path]:
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    intact_dst = SRC_DIR / "journey_train_intact_raw.jpg"
    ruined_dst = SRC_DIR / "journey_train_ruined_raw.jpg"
    if RAW_INTACT_SRC.is_file() and not intact_dst.is_file():
        shutil.copy2(RAW_INTACT_SRC, intact_dst)
    if RAW_RUINED_SRC.is_file() and not ruined_dst.is_file():
        shutil.copy2(RAW_RUINED_SRC, ruined_dst)
    return intact_dst, ruined_dst


def resize_np(arr: np.ndarray, new_w: int, new_h: int) -> np.ndarray:
    im = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), mode="RGB")
    return np.asarray(im.resize((new_w, new_h), Image.Resampling.LANCZOS), dtype=np.float32)


def tile_horizontal_non_mirrored(strip: np.ndarray, target_w: int, overlap: int = 128) -> np.ndarray:
    """Seamlessly extend a horizontal strip across target_w WITHOUT butterfly mirroring."""
    h, w, c = strip.shape
    if w >= target_w:
        x0 = (w - target_w) // 2
        return strip[:, x0:x0 + target_w, :].copy()

    ov = min(overlap, max(16, w // 3))
    stride = max(1, w - ov)
    out = np.zeros((h, target_w, c), dtype=np.float32)
    weight = np.zeros((h, target_w, 1), dtype=np.float32)

    x = 0
    while x < target_w:
        end = min(target_w, x + w)
        tw = end - x
        w_mask = np.ones((tw,), dtype=np.float32)
        if x > 0 and ov > 0:
            ramp_len = min(ov, tw)
            r = np.linspace(0.0, 1.0, ramp_len, dtype=np.float32)
            w_mask[:ramp_len] = r * r * (3.0 - 2.0 * r)
        if end < target_w and ov > 0:
            ramp_len = min(ov, tw)
            r = np.linspace(1.0, 0.0, ramp_len, dtype=np.float32)
            w_mask[tw - ramp_len:] = np.minimum(w_mask[tw - ramp_len:], r * r * (3.0 - 2.0 * r))
        out[:, x:end, :] += strip[:, :tw, :] * w_mask[None, :, None]
        weight[:, x:end, :] += w_mask[None, :, None]
        x += stride

    return out / np.maximum(weight, 1e-4)


def build_floor_band(
    src_rgb: np.ndarray,
    y_baseboard: int,
    y_carpet_top: int,
    y_carpet_bot: int,
    y_lip_top: int,
    is_ruined: bool,
) -> np.ndarray:
    """Assemble an authentic, dead-flat vintage carriage floor spanning [HORIZON_Y .. TARGET_H) (507px tall).

    Keeps crisp 1:1 brass carpet border stripes and baseboard transitions while expanding ONLY the
    broad flat mahogany deck strips and flat matte burgundy-slate runner carpet with ZERO mirror seams.
    """
    h_s, w_s = src_rgb.shape[:2]
    floor_h = TARGET_H - HORIZON_Y  # 507px

    out = np.zeros((floor_h, TARGET_W, 3), dtype=np.float32)

    def widen_band(band: np.ndarray, target_h: int, preserve_edges: bool = False) -> np.ndarray:
        bh, bw = band.shape[:2]
        if preserve_edges and is_ruined:
            # Keep original left/right wall-base debris corners tucked cleanly near outer edges
            left_w = int(bw * 0.22)
            right_w = int(bw * 0.22)
            mid_src = band[:, left_w:bw - right_w, :]
            mid_need = TARGET_W - left_w - right_w
            mid_tiled = tile_horizontal_non_mirrored(mid_src, mid_need + 64, overlap=140)
            assembled = np.zeros((bh, TARGET_W, 3), dtype=np.float32)
            assembled[:, :left_w, :] = band[:, :left_w, :]
            assembled[:, TARGET_W - right_w:, :] = band[:, bw - right_w:, :]
            assembled[:, left_w:TARGET_W - right_w, :] = mid_tiled[:, 32:32 + mid_need, :]
            hw = 28
            t = np.linspace(0, 1, hw * 2, dtype=np.float32)
            t = t * t * (3 - 2 * t)
            assembled[:, left_w - hw:left_w + hw, :] = (
                band[:, left_w - hw:left_w + hw, :] * (1 - t[None, :, None])
                + mid_tiled[:, 32 - hw:32 + hw, :] * t[None, :, None]
            )
            jx = TARGET_W - right_w
            r_start = bw - right_w - hw
            assembled[:, jx - hw:jx + hw, :] = (
                mid_tiled[:, 32 + mid_need - hw:32 + mid_need + hw, :] * (1 - t[None, :, None])
                + band[:, r_start:r_start + hw * 2, :] * t[None, :, None]
            )
            return resize_np(assembled, TARGET_W, target_h)
        else:
            # Non-mirrored overlap tiling avoids any symmetric butterfly smudge!
            tiled = tile_horizontal_non_mirrored(band, TARGET_W, overlap=180)
            return resize_np(tiled, TARGET_W, target_h)

    back_wood = src_rgb[y_baseboard:y_carpet_top - 6, :, :]
    top_trim = src_rgb[y_carpet_top - 6:y_carpet_top + 10, :, :]
    carpet_body = src_rgb[y_carpet_top + 10:y_carpet_bot - 10, :, :]
    bot_trim = src_rgb[y_carpet_bot - 10:y_carpet_bot + 8, :, :]
    front_wood = src_rgb[y_carpet_bot + 8:y_lip_top, :, :]
    bot_lip = src_rgb[y_lip_top:h_s, :, :]

    out[0:82, :, :] = widen_band(back_wood, 82, preserve_edges=True)
    out[82:98, :, :] = widen_band(top_trim, 16, preserve_edges=False)
    out[98:334, :, :] = widen_band(carpet_body, 236, preserve_edges=False)
    out[334:352, :, :] = widen_band(bot_trim, 18, preserve_edges=False)
    out[352:438, :, :] = widen_band(front_wood, 86, preserve_edges=False)
    out[438:507, :, :] = widen_band(bot_lip, 69, preserve_edges=True)

    # Softly blend the horizontal joins between bands (5px feather) so zero hard pixel step exists
    for jy in (82, 98, 334, 352, 438):
        y0 = max(0, jy - 5)
        y1 = min(floor_h, jy + 5)
        patch = Image.fromarray(np.clip(out[y0:y1], 0, 255).astype(np.uint8))
        blurred = np.asarray(patch.filter(ImageFilter.GaussianBlur(radius=1.2)), dtype=np.float32)
        h_p = blurred.shape[0]
        w_v = np.sin(np.linspace(0.0, np.pi, h_p, dtype=np.float32))[:, None, None] * 0.65
        out[y0:y0 + h_p] = out[y0:y0 + h_p] * (1.0 - w_v) + blurred * w_v

    yy = np.linspace(0.0, 1.0, floor_h, dtype=np.float32)[:, None, None]
    wall_ao = 1.0 - 0.34 * np.exp(-yy * 19.0)
    fg_calm = 1.0 - 0.42 * np.clip((yy - 0.78) / 0.22, 0.0, 1.0) ** 1.6
    out *= wall_ao * fg_calm

    # Subtle flush horizontal mahogany deck seam lines strictly outside the runner carpet
    for seam_y in (28, 56, 382, 412):
        out[seam_y:seam_y + 2, :, :] *= 0.85
        out[seam_y + 2:seam_y + 3, :, :] *= 1.03

    return np.clip(out, 0, 255)


def extract_clean_cutout_and_mask(
    rgb: np.ndarray,
    horizon_limit_y: int,
    allow_cool_shadow_glass: bool = False,
) -> tuple[np.ndarray, np.ndarray]:
    """Extract razor-clean RGBA cutout (A=0 in sky/window openings) + grayscale window_mask.

    Performs clean alpha color-decontamination against the #E6F7FF matte color so zero white halos
    ever appear over the animated blue ocean backdrop!
    """
    h, w = rgb.shape[:2]
    r = rgb[:, :, 0]
    g = rgb[:, :, 1]
    b = rgb[:, :, 2]

    # Primary bright #E6F7FF sky/window detection (strictly cool/neutral bright sky, excludes warm amber lamps!)
    cyan_chroma_ok = np.clip((b - r + 18.0) / 26.0, 0.0, 1.0)
    blue_high = np.clip((b - 168.0) / 56.0, 0.0, 1.0)
    green_high = np.clip((g - 162.0) / 58.0, 0.0, 1.0)
    red_high = np.clip((r - 146.0) / 62.0, 0.0, 1.0)
    raw_sky = cyan_chroma_ok * blue_high * green_high * red_high

    if allow_cool_shadow_glass:
        # In Ruined shattered windows, pale blue-grey glass shards & sky tucked behind tattered curtains
        # sit around RGB (140..225) with neutral/cool hue. Convert semi-bright pale shards into crisp
        # translucent sea-glass (alpha ~ 0.25) and punch bright white-grey sky cleanly to A=0!
        cool_glass = (
            (b > 128.0)
            & (g > 122.0)
            & (r > 112.0)
            & ((b - r) >= -4.0)
            & ((np.maximum(np.maximum(r, g), b) - np.minimum(np.minimum(r, g), b)) < 58.0)
        )
        seed = (raw_sky > 0.65) & (np.arange(h)[:, None] < horizon_limit_y)
        grown = seed.copy()
        q = deque(zip(*np.where(seed)))
        while q:
            cy, cx = q.popleft()
            for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                if 0 <= ny < horizon_limit_y and 0 <= nx < w and not grown[ny, nx]:
                    if cool_glass[ny, nx]:
                        grown[ny, nx] = True
                        q.append((ny, nx))
        # Distinguish pure bright sky/white blotches (A=0) vs slightly darker translucent broken glass rim (A=0.28)
        bright_shard = grown & (b > 170.0)
        tinted_shard = grown & (~bright_shard)
        raw_sky = np.maximum(raw_sky, bright_shard.astype(np.float32) * 0.98)
        raw_sky = np.maximum(raw_sky, tinted_shard.astype(np.float32) * 0.74)

    y_grid = np.arange(h, dtype=np.float32)[:, None]
    above_horizon = np.clip((horizon_limit_y - y_grid) / 4.0, 0.0, 1.0)
    sky_prob = raw_sky * above_horizon

    # Morphological speck cleanup
    mask_u8 = np.clip(sky_prob * 255.0, 0, 255).astype(np.uint8)
    mask_im = Image.fromarray(mask_u8, mode="L")
    core = mask_im.point(lambda p: 255 if p >= 130 else 0)
    core_clean = core.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.MaxFilter(3))
    core_dilated = core_clean.filter(ImageFilter.MaxFilter(5))
    core_gate = np.asarray(core_dilated, dtype=np.float32) / 255.0

    sky_alpha = np.clip(sky_prob * core_gate, 0.0, 1.0)
    sky_alpha = np.clip((sky_alpha - 0.08) / 0.74, 0.0, 1.0)
    sky_alpha = np.asarray(
        Image.fromarray(np.clip(sky_alpha * 255.0, 0, 255).astype(np.uint8), mode="L").filter(
            ImageFilter.GaussianBlur(radius=0.65)
        ),
        dtype=np.float32,
    ) / 255.0
    sky_alpha *= above_horizon

    fg_alpha = 1.0 - sky_alpha

    # Color decontamination against #E6F7FF matte so ZERO bright white edge halos appear over ocean!
    matte = np.array([232.0, 246.0, 254.0], dtype=np.float32)[None, None, :]
    out_rgb = rgb.copy()
    edge_mask = (fg_alpha > 0.02) & (fg_alpha < 0.995)
    if np.any(edge_mask):
        denom = np.maximum(fg_alpha[:, :, None], 0.16)
        recovered = (rgb - (1.0 - fg_alpha[:, :, None]) * matte) / denom
        solid_rgb = np.where(fg_alpha[:, :, None] > 0.92, rgb, 0.0)
        solid_w = (fg_alpha > 0.92).astype(np.float32)
        blur_rgb = np.asarray(
            Image.fromarray(np.clip(solid_rgb, 0, 255).astype(np.uint8), mode="RGB").filter(
                ImageFilter.GaussianBlur(radius=3.0)
            ),
            dtype=np.float32,
        )
        blur_w = np.asarray(
            Image.fromarray(np.clip(solid_w * 255.0, 0, 255).astype(np.uint8), mode="L").filter(
                ImageFilter.GaussianBlur(radius=3.0)
            ),
            dtype=np.float32,
        ) / 255.0
        neighbor_rgb = blur_rgb / np.maximum(blur_w[:, :, None], 0.02)
        blended_edge = np.where(
            fg_alpha[:, :, None] > 0.45,
            0.55 * np.clip(recovered, 0, 255) + 0.45 * np.clip(neighbor_rgb, 0, 255),
            np.clip(neighbor_rgb, 0, 255),
        )
        out_rgb = np.where(edge_mask[:, :, None], blended_edge, out_rgb)

    out_rgb = np.where(fg_alpha[:, :, None] <= 0.01, 0.0, out_rgb)

    rgba = np.dstack([
        np.clip(out_rgb, 0, 255).astype(np.uint8),
        np.clip(fg_alpha * 255.0, 0, 255).astype(np.uint8),
    ])
    window_mask = np.clip(sky_alpha * 255.0, 0, 255).astype(np.uint8)
    return rgba, window_mask


def build_foreground_lip(is_ruined: bool) -> Image.Image:
    """Subtle dark foreground bottom silhouette lip (y >= 90%) sitting on ZIndex=3."""
    arr = np.zeros((TARGET_H, TARGET_W, 4), dtype=np.float32)
    y_norm = np.linspace(0.0, 1.0, TARGET_H, dtype=np.float32)[:, None]
    x_norm = np.linspace(0.0, 1.0, TARGET_W, dtype=np.float32)[None, :]

    edge_rise = 0.022 * (np.abs(x_norm - 0.5) * 2.0) ** 2.0
    if is_ruined:
        jag = 0.010 * np.sin(x_norm * 37.0) * np.clip((np.abs(x_norm - 0.5) - 0.30) / 0.20, 0.0, 1.0)
        lip_start = 0.905 - edge_rise - jag
    else:
        lip_start = 0.912 - edge_rise * 0.8

    alpha = np.clip((y_norm - lip_start) / 0.075, 0.0, 1.0)
    alpha = alpha * alpha * (3.0 - 2.0 * alpha) * 0.88

    arr[:, :, 0] = 16.0 if not is_ruined else 14.0
    arr[:, :, 1] = 12.0 if not is_ruined else 13.0
    arr[:, :, 2] = 14.0 if not is_ruined else 16.0
    arr[:, :, 3] = alpha * 255.0
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), mode="RGBA")


def build_intact(src_path: Path) -> tuple[Image.Image, Image.Image, Image.Image]:
    """Build Intact vintage train (6 clean modular bays across 2048px -> 5 exact bays on 16:9!)."""
    src = np.asarray(Image.open(src_path).convert("RGB"), dtype=np.float32)
    wall_crop = src[58:511, :, :]  # (453, 1376, 3)

    two_bays = wall_crop[:, 350:1033, :]  # (453, 683, 3) -> 2 exact window bays
    wall = np.zeros((HORIZON_Y, TARGET_W, 3), dtype=np.float32)
    wall[:, 0:683, :] = two_bays
    wall[:, 683:1366, :] = two_bays
    wall[:, 1365:2048, :] = two_bays
    for join_x in (683, 1365):
        hw = 10
        left_slice = wall[:, join_x - hw:join_x + hw, :].copy()
        right_slice = two_bays[:, 341 - hw:341 + hw, :]
        w_bell = np.sin(np.linspace(0.0, np.pi, hw * 2, dtype=np.float32))[None, :, None]
        wall[:, join_x - hw:join_x + hw, :] = left_slice * (1.0 - w_bell) + right_slice * w_bell

    x_norm = np.linspace(-1.0, 1.0, TARGET_W, dtype=np.float32)[None, :, None]
    wall *= 1.0 - 0.12 * (x_norm ** 4)

    floor = build_floor_band(
        src,
        y_baseboard=511,
        y_carpet_top=560,
        y_carpet_bot=656,
        y_lip_top=712,
        is_ruined=False,
    )

    full_rgb = np.vstack([wall, floor])
    patch = Image.fromarray(np.clip(full_rgb[HORIZON_Y - 3:HORIZON_Y + 3], 0, 255).astype(np.uint8))
    full_rgb[HORIZON_Y - 3:HORIZON_Y + 3] = (
        0.55 * full_rgb[HORIZON_Y - 3:HORIZON_Y + 3]
        + 0.45 * np.asarray(patch.filter(ImageFilter.GaussianBlur(radius=0.8)), dtype=np.float32)
    )

    rgba, win_mask = extract_clean_cutout_and_mask(full_rgb, horizon_limit_y=HORIZON_Y - 4, allow_cool_shadow_glass=False)
    fg_im = build_foreground_lip(is_ruined=False)
    return Image.fromarray(rgba, mode="RGBA"), Image.fromarray(win_mask, mode="L"), fg_im


def build_ruined(src_path: Path) -> tuple[Image.Image, Image.Image, Image.Image]:
    """Build Severely Ruined vintage train: ONLY small jagged wall remnants on far left/right (framed
    cleanly inside 16:9!) and a massive blown-open central vista across 62%+ of the carriage!"""
    src = np.asarray(Image.open(src_path).convert("RGB"), dtype=np.float32)
    h_s, w_s = src.shape[:2]

    # Harmonize dark mahogany wood warmth slightly toward the Intact carriage (strictly on opaque wood/carpet!)
    sky_s = (src[:, :, 2] > 205) & (src[:, :, 1] > 198) & (src[:, :, 0] > 188)
    warm_factor = np.array([1.09, 1.03, 0.96], dtype=np.float32)[None, None, :]
    src_harm = np.where(sky_s[:, :, None], src, np.clip(src * warm_factor, 0, 255))

    # Source riveted deck sill sits at y=468 -> 100% isotropic scale to HORIZON_Y=453 (scale=0.968!)
    wall_raw = src_harm[0:468, :, :]
    iso_w = int(round(w_s * (HORIZON_Y / 468.0)))  # ~1332px wide
    wall_iso = resize_np(wall_raw, iso_w, HORIZON_Y)

    # Frame BOTH shattered side walls cleanly INSIDE the 16:9 viewport (x = 171..1877 on 2048w)!
    # In wall_iso (1332w):
    #   - Dark outer left bulkhead wall: x = 0..108
    #   - Left shattered window + brass sconce + luggage rack + jagged tear: x = 108..435
    #   - Clean low broken riveted deck sill (NO pale glass bunny-ears!): x = 490..855 (365px wide)
    #   - Right jagged tear + bent iron roof ribs + shattered window: x = 970..1295
    #   - Dark outer right bulkhead wall: x = 1295..1332
    left_pad = 92   # Solid dark bulkhead extension for 21:9 left wing, shifts left window cleanly into 16:9!
    right_pad = 96  # Solid dark bulkhead extension for 21:9 right wing, shifts right window cleanly into 16:9!
    left_src_end = 435
    right_src_start = 972
    right_keep = iso_w - right_src_start  # 360px

    wall = np.zeros((HORIZON_Y, TARGET_W, 3), dtype=np.float32)
    wall[:, :, 0] = 232.0
    wall[:, :, 1] = 247.0
    wall[:, :, 2] = 255.0

    # Left wing (dark outer bulkhead extension + authentic left ruined wall remnant -> ends at x=527 = 25.7%!)
    left_bulkhead = resize_np(wall_iso[:, 0:82, :], left_pad, HORIZON_Y)
    wall[:, 0:left_pad, :] = left_bulkhead
    wall[:, left_pad:left_pad + left_src_end, :] = wall_iso[:, 0:left_src_end, :]
    # Softly blend the dark bulkhead extension into the authentic left corner
    hw_b = 14
    tb = np.linspace(0, 1, hw_b * 2, dtype=np.float32)
    tb = tb * tb * (3 - 2 * tb)
    wall[:, left_pad - hw_b:left_pad + hw_b, :] = (
        left_bulkhead[:, left_pad - hw_b:, :] if False else
        wall[:, left_pad - hw_b:left_pad + hw_b, :]
    )
    # Clean Gaussian feather strictly on the dark left bulkhead seam
    p_l = Image.fromarray(np.clip(wall[:, left_pad - 12:left_pad + 12], 0, 255).astype(np.uint8))
    wall[:, left_pad - 12:left_pad + 12] = (
        0.4 * wall[:, left_pad - 12:left_pad + 12]
        + 0.6 * np.asarray(p_l.filter(ImageFilter.GaussianBlur(radius=2.2)), dtype=np.float32)
    )

    # Right wing (authentic right ruined wall remnant + dark outer bulkhead extension -> starts at x=1592 = 77.7%!)
    right_dest_start = TARGET_W - right_pad - right_keep  # 2048 - 96 - 360 = 1592
    wall[:, right_dest_start:right_dest_start + right_keep, :] = wall_iso[:, right_src_start:iso_w, :]
    right_bulkhead = resize_np(wall_iso[:, iso_w - 52:iso_w, :], right_pad, HORIZON_Y)
    wall[:, TARGET_W - right_pad:TARGET_W, :] = right_bulkhead
    rx_b = TARGET_W - right_pad
    p_r = Image.fromarray(np.clip(wall[:, rx_b - 10:rx_b + 10], 0, 255).astype(np.uint8))
    wall[:, rx_b - 10:rx_b + 10] = (
        0.4 * wall[:, rx_b - 10:rx_b + 10]
        + 0.6 * np.asarray(p_r.filter(ImageFilter.GaussianBlur(radius=2.0)), dtype=np.float32)
    )

    # Wide open central breach: x = [left_end .. right_dest_start) = [527 .. 1592) (1065px wide = 62.5% of 16:9!)
    # Keep the authentic dark riveted carriage deck rail completely clean & non-repetitive across the gap:
    #   - Use the cleanest low riveted girder span (x=660..840, zero tall white shards) for the middle open run,
    #   - Keep the real asymmetric torn mahogany waist-wall tapering gently out from left_end and right_dest_start!
    left_end = left_pad + left_src_end  # 527
    gap_w = right_dest_start - left_end  # 1065px

    # Clean flat riveted rail span (crop cleanly at y=437 so zero pale edge dots repeat along the iron rail!)
    flat_rail = wall_iso[:, 675:825, :].copy()  # (453, 150, 3) -> clean dark riveted iron rail
    flat_rail[:437, :, 0] = 232.0
    flat_rail[:437, :, 1] = 247.0
    flat_rail[:437, :, 2] = 255.0
    rail_extended = tile_horizontal_non_mirrored(flat_rail, gap_w + 64, overlap=48)
    wall[:, left_end:right_dest_start, :] = rail_extended[:, 32:32 + gap_w, :]

    # Graft organic asymmetric broken low-wall shoulders tapering down from left (150px) and right (135px)
    # so the transition from jagged side walls into the open riveted carriage rail feels 100% hand-painted!
    l_shoulder = wall_iso[:, left_src_end:left_src_end + 150, :].copy()
    l_shoulder[:380, :, 0] = 232.0
    l_shoulder[:380, :, 1] = 247.0
    l_shoulder[:380, :, 2] = 255.0
    t_l = np.linspace(0.0, 1.0, 44, dtype=np.float32)
    t_l = t_l * t_l * (3.0 - 2.0 * t_l)
    wall[:, left_end:left_end + 150, :] = l_shoulder
    wall[380:, left_end + 106:left_end + 150, :] = (
        l_shoulder[380:, 106:150, :] * (1.0 - t_l[None, :, None])
        + rail_extended[380:, 32 + 106:32 + 150, :] * t_l[None, :, None]
    )

    r_shoulder = wall_iso[:, right_src_start - 135:right_src_start, :].copy()
    r_shoulder[:380, :, 0] = 232.0
    r_shoulder[:380, :, 1] = 247.0
    r_shoulder[:380, :, 2] = 255.0
    t_r = np.linspace(0.0, 1.0, 44, dtype=np.float32)
    t_r = t_r * t_r * (3.0 - 2.0 * t_r)
    wall[:, right_dest_start - 135:right_dest_start, :] = r_shoulder
    wall[380:, right_dest_start - 135:right_dest_start - 91, :] = (
        rail_extended[380:, 32 + gap_w - 135:32 + gap_w - 91, :] * (1.0 - t_r[None, :, None])
        + r_shoulder[380:, 0:44, :] * t_r[None, :, None]
    )

    floor = build_floor_band(
        src_harm,
        y_baseboard=468,
        y_carpet_top=522,
        y_carpet_bot=615,
        y_lip_top=700,
        is_ruined=True,
    )

    full_rgb = np.vstack([wall, floor])
    patch = Image.fromarray(np.clip(full_rgb[HORIZON_Y - 3:HORIZON_Y + 3], 0, 255).astype(np.uint8))
    full_rgb[HORIZON_Y - 3:HORIZON_Y + 3] = (
        0.55 * full_rgb[HORIZON_Y - 3:HORIZON_Y + 3]
        + 0.45 * np.asarray(patch.filter(ImageFilter.GaussianBlur(radius=0.8)), dtype=np.float32)
    )

    rgba, win_mask = extract_clean_cutout_and_mask(full_rgb, horizon_limit_y=HORIZON_Y - 2, allow_cool_shadow_glass=True)
    fg_im = build_foreground_lip(is_ruined=True)
    return Image.fromarray(rgba, mode="RGBA"), Image.fromarray(win_mask, mode="L"), fg_im


def make_test_ocean_composite(interior_rgba: Image.Image, fg_rgba: Image.Image) -> Image.Image:
    """Composite cutout over a simulated sparkling sunlit blue ocean for sts2-background-art static audit."""
    bg = np.zeros((TARGET_H, TARGET_W, 3), dtype=np.float32)
    yy = np.linspace(0.0, 1.0, TARGET_H, dtype=np.float32)[:, None]
    xx = np.linspace(0.0, 1.0, TARGET_W, dtype=np.float32)[None, :]

    sea_h = 0.225
    sky_t = np.clip(yy / sea_h, 0.0, 1.0)
    sky_r = 42.0 + 168.0 * sky_t
    sky_g = 114.0 + 122.0 * sky_t
    sky_b = 196.0 + 50.0 * sky_t

    sea_t = np.clip((yy - sea_h) / 0.28, 0.0, 1.0)
    wave = 0.5 + 0.5 * np.sin(yy * 210.0 + np.sin(xx * 26.0) * 1.4)
    sun_col = np.exp(-((xx - 0.30) ** 2) / 0.045)
    sparkle = (wave ** 4.0) * sun_col * 85.0
    sea_r = 48.0 * (1.0 - sea_t) + 18.0 * sea_t + sparkle
    sea_g = 148.0 * (1.0 - sea_t) + 74.0 * sea_t + sparkle * 1.05
    sea_b = 212.0 * (1.0 - sea_t) + 142.0 * sea_t + sparkle * 0.65

    is_sea = (yy > sea_h).astype(np.float32)
    bg[:, :, 0] = np.clip(sky_r * (1 - is_sea) + sea_r * is_sea, 0, 255)
    bg[:, :, 1] = np.clip(sky_g * (1 - is_sea) + sea_g * is_sea, 0, 255)
    bg[:, :, 2] = np.clip(sky_b * (1 - is_sea) + sea_b * is_sea, 0, 255)

    base = Image.fromarray(bg.astype(np.uint8), mode="RGB").convert("RGBA")
    base.alpha_composite(interior_rgba)
    base.alpha_composite(fg_rgba)
    return base.convert("RGB")


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    AUDIT_DIR.mkdir(parents=True, exist_ok=True)
    intact_raw, ruined_raw = ensure_raw_copies()

    intact_rgba, intact_mask, intact_fg = build_intact(intact_raw)
    intact_rgba.save(OUT_DIR / "journey_train_intact_interior.png")
    intact_mask.save(OUT_DIR / "journey_train_intact_window_mask.png")
    intact_fg.save(OUT_DIR / "journey_train_intact_fg.png")

    ruined_rgba, ruined_mask, ruined_fg = build_ruined(ruined_raw)
    ruined_rgba.save(OUT_DIR / "journey_train_ruined_interior.png")
    ruined_mask.save(OUT_DIR / "journey_train_ruined_window_mask.png")
    ruined_fg.save(OUT_DIR / "journey_train_ruined_fg.png")

    intact_comp = make_test_ocean_composite(intact_rgba, intact_fg)
    ruined_comp = make_test_ocean_composite(ruined_rgba, ruined_fg)
    intact_comp.save(AUDIT_DIR / "journey_train_intact_preview.png")
    ruined_comp.save(AUDIT_DIR / "journey_train_ruined_preview.png")

    for name, mask in (("intact", intact_mask), ("ruined", ruined_mask)):
        arr = np.asarray(mask, dtype=np.float32) / 255.0
        print(f"{name}: size={mask.size}, open_window_ratio={100.0 * arr.mean():.1f}%, horizon={HORIZON_Y}/{TARGET_H} ({100*HORIZON_Y/TARGET_H:.1f}%)")


if __name__ == "__main__":
    main()
