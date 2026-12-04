"""Build all Song-Yuan Splash-Ink (宋元写意泼墨 × 宣纸留白 × 朱砂赤印) art assets &
native Spine 4.2 'inkwash' skin for 想象之兽 (Beast of Imagination):
  1. 1:1 window-aligned Song-Yuan Ink-Wash Corridor (`images/rooms/imagination_beast/inkwash_corridor.png`, 2048x960 RGB)
     + horizontal cloud-mist & wet-ink flow map (`inkwash_corridor_flow.png`, 1024x480 RGBA)
  2. Song-Yuan Shan-Shui Sky Panorama (`images/rooms/imagination_beast/inkwash_sky_panorama.png`, 2048x960 RGB)
     + mist-drift & vermilion-sun breath flow map (`inkwash_sky_flow.png`, 1024x480 RGBA)
  3. Native Spine 4.2 'inkwash' skin packed as Page 4 (`imagination_beast_inkwash.png`) at BIT-EXACT
     1:1 UV coordinates matching Page 1 (`default`), Page 2 (`collage`), and Page 3 (`picasso`) in
     `STS2_Things/animations/monsters/imagination_beast/imagination_beast.{atlas,spatlas,spjson}`.
  4. 6 chroma-key extracted Song-Yuan ink-wash stage & VFX props
     (`images/vfx/imagination_beast/inkwash/*.png`).
  5. Bespoke Xuan rice-paper BlankSpace card overlay assets
     (`images/vfx/ui/card/blankspace/*.png`) for `ThingsBlankSpace` (【留白】).
"""
from __future__ import annotations

import copy
import json
import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = Path(__file__).resolve().parent
WORK = HERE / "work"
INKWASH_WORK = WORK / "inkwash"
INKWASH_PARTS_DIR = INKWASH_WORK / "parts"
REPO_ROOT = HERE.parents[1]
SRC_DIR = REPO_ROOT / "source_assets" / "imagination_beast_inkwash"
ROOM_OUT = REPO_ROOT / "images" / "rooms" / "imagination_beast"
SPINE_OUT = REPO_ROOT / "STS2_Things" / "animations" / "monsters" / "imagination_beast"
THEATRE_OUT = REPO_ROOT / "images" / "vfx" / "imagination_beast" / "inkwash"
CARD_OUT = REPO_ROOT / "images" / "vfx" / "ui" / "card" / "blankspace"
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


def chroma_key_green_decontaminated(rgb: np.ndarray) -> np.ndarray:
    """Clean #00FF00 chroma-key extraction with 5-pass inward foreground decontamination."""
    rf = rgb[:, :, 0].astype(np.float32)
    gf = rgb[:, :, 1].astype(np.float32)
    bf = rgb[:, :, 2].astype(np.float32)

    excess_g = gf - np.maximum(rf, bf)
    # Tight ramp preserves warm ivory rice paper, dark sumi ink, and vermilion red with zero green halo!
    bg_prob = np.clip((excess_g - 38.0) / 56.0, 0.0, 1.0)
    alpha = 1.0 - bg_prob

    fg_bin = (alpha > 0.35).astype(np.uint8)
    n_labels, labels, stats, _ = cv2.connectedComponentsWithStats(fg_bin, connectivity=8)
    keep = np.zeros_like(fg_bin, dtype=bool)
    for lbl in range(1, n_labels):
        if stats[lbl, cv2.CC_STAT_AREA] >= 28:
            keep |= (labels == lbl)
    alpha = np.where(keep | (cv2.dilate(keep.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0), alpha, 0.0)
    alpha_u8 = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)

    clean_rgb = rgb.astype(np.float32).copy()
    solid = (alpha_u8 >= 248) & (excess_g < 18.0)
    known = solid.copy()
    for _ in range(5):
        dil = cv2.dilate(known.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
        ring = dil & (~known)
        if not ring.any():
            break
        s = cv2.blur(clean_rgb * known[:, :, None], (5, 5))
        c = cv2.blur(known.astype(np.float32), (5, 5))
        repl = s / np.maximum(c[:, :, None], 1e-6)
        need_fix = ring & ((alpha_u8 < 248) | (excess_g > 14.0))
        clean_rgb[need_fix] = repl[need_fix]
        known = dil

    edge_band = (alpha_u8 > 0) & (alpha_u8 < 252)
    max_rb = np.maximum(clean_rgb[:, :, 0], clean_rgb[:, :, 2])
    clean_rgb[:, :, 1] = np.where(edge_band, np.minimum(clean_rgb[:, :, 1], max_rb + 3.0), clean_rgb[:, :, 1])

    return np.dstack([np.clip(clean_rgb, 0, 255).astype(np.uint8), alpha_u8])


# ==============================================================================
# 1. SONG-YUAN INK-WASH CORRIDOR (2048x960) & SHAN-SHUI SKY (2048x960) + FLOW
# ==============================================================================
def _find_window_bounds(mask_u8: np.ndarray) -> tuple[float, float, float, float]:
    """Return (x_min, x_max, y_min, y_max) spanning all 4 Gothic lancet window openings."""
    h, w = mask_u8.shape
    roi = mask_u8[: int(h * 0.48), :]
    n_lbl, labels, stats, _ = cv2.connectedComponentsWithStats((roi > 128).astype(np.uint8), connectivity=8)
    # Keep components large enough to belong to the 4 gothic lancet windows
    xs0, xs1, ys0, ys1 = [], [], [], []
    min_area = int(w * h * 0.0012)
    for lbl in range(1, n_lbl):
        area = stats[lbl, cv2.CC_STAT_AREA]
        if area >= min_area:
            x0 = stats[lbl, cv2.CC_STAT_LEFT]
            y0 = stats[lbl, cv2.CC_STAT_TOP]
            cw = stats[lbl, cv2.CC_STAT_WIDTH]
            ch = stats[lbl, cv2.CC_STAT_HEIGHT]
            # Exclude very wide horizontal mist bands if any
            if cw < w * 0.22:
                xs0.append(x0)
                xs1.append(x0 + cw)
                ys0.append(y0)
                ys1.append(y0 + ch)
    assert xs0, "Could not locate Gothic lancet windows for alignment!"
    return float(min(xs0)), float(max(xs1)), float(min(ys0)), float(max(ys1))


def build_inkwash_corridor_and_sky() -> None:
    ROOM_OUT.mkdir(parents=True, exist_ok=True)
    INKWASH_WORK.mkdir(parents=True, exist_ok=True)

    # --- 1A. Corridor 1:1 Gothic window alignment against journey_corridor_01_interior.png ---
    raw_corr = np.array(Image.open(SRC_DIR / "inkwash_corridor_raw.jpg").convert("RGB"))
    rh, rw = raw_corr.shape[:2]

    ref_rgba = np.array(Image.open(BASE_CORRIDOR).convert("RGBA"))
    H, W = 960, 2048
    ref_win_mask = (ref_rgba[:, :, 3] < 40).astype(np.uint8) * 255
    rx0, rx1, ry0, ry1 = _find_window_bounds(ref_win_mask)

    # In raw Song-Yuan corridor, the 4 lancet openings are pure bright white (#FFFFFF)
    raw_white = (
        (raw_corr[:, :, 0] > 240)
        & (raw_corr[:, :, 1] > 240)
        & (raw_corr[:, :, 2] > 240)
    ).astype(np.uint8) * 255
    sx0, sx1, sy0, sy1 = _find_window_bounds(raw_white)

    # Compute exact linear mapping for upper wall so the 4 Gothic windows lock 1:1 in X and Y!
    # src_x = ax * dst_x + bx,  src_y = ay * dst_y + by  (for upper wall y <= horizon_dst)
    ax = (sx1 - sx0) / max(1.0, rx1 - rx0)
    bx = sx0 - ax * rx0
    ay_wall = (sy1 - sy0) / max(1.0, ry1 - ry0)
    by_wall = sy0 - ay_wall * ry0

    # Horizon in canonical corridor is y = 416 (43.3%); find corresponding raw_y right at wall base
    horizon_dst = 416.0
    horizon_src = np.clip(ay_wall * horizon_dst + by_wall, rh * 0.36, rh * 0.56)

    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    map_x = np.clip(ax * xx + bx, 0.0, rw - 1.0)

    # Piecewise-smooth vertical map: exact 1:1 affine match across the entire upper wall (0..horizon_dst),
    # then smoothly stretches the misty Xuan-paper ink-wash floor (horizon_src..rh-1) into (horizon_dst..H-1)!
    wall_y = ay_wall * yy + by_wall
    floor_frac = np.clip((yy - horizon_dst) / max(1.0, (H - 1.0) - horizon_dst), 0.0, 1.0)
    floor_y = horizon_src + floor_frac * ((rh - 1.0) - horizon_src)
    map_y = np.where(yy <= horizon_dst, wall_y, floor_y)
    map_y = np.clip(map_y, 0.0, rh - 1.0).astype(np.float32)

    aligned = cv2.remap(raw_corr, map_x, map_y, interpolation=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REPLICATE)

    # Fine-tune residual sub-pixel wall shift against reference Canny edges (clamped tight)
    ref_gray = cv2.Canny(cv2.cvtColor(ref_rgba[:, :, :3], cv2.COLOR_RGB2GRAY), 60, 150)
    ink_gray = cv2.Canny(cv2.cvtColor(aligned, cv2.COLOR_RGB2GRAY), 60, 150)
    (dx, dy), _ = cv2.phaseCorrelate(ref_gray[:416].astype(np.float32), ink_gray[:416].astype(np.float32))
    shift_x = float(np.clip(-dx, -6.0, 6.0))
    shift_y = float(np.clip(-dy, -6.0, 6.0))
    taper = np.clip(1.0 - (yy - 416.0) / 260.0, 0.0, 1.0)
    aligned = cv2.remap(
        aligned,
        np.clip(xx - shift_x * taper, 0, W - 1),
        np.clip(yy - shift_y * taper, 0, H - 1),
        interpolation=cv2.INTER_CUBIC,
        borderMode=cv2.BORDER_REPLICATE,
    )

    # Preserve luminous Song-Yuan Xuan rice-paper clarity & deep charred-ink chiaroscuro,
    # with subtle calm bottom-edge charcoal ink shadow (y >= 88%) for STS2 hand-card HUD readability
    aligned_f = aligned.astype(np.float32)
    aligned_f = np.clip((aligned_f - 128.0) * 1.03 + 128.0, 0.0, 255.0)
    bot_shadow = np.clip((yy / H - 0.88) / 0.12, 0.0, 1.0) ** 1.65
    aligned_f = aligned_f * (1.0 - bot_shadow[:, :, None] * 0.42)
    aligned_u8 = np.clip(aligned_f, 0, 255).astype(np.uint8)
    Image.fromarray(aligned_u8, "RGB").save(ROOM_OUT / "inkwash_corridor.png", optimize=True)

    # --- 1B. Corridor ink-mist & wet-wash flow map (1024x480 RGBA) ---
    fw, fh = 1024, 480
    fy, fx = np.mgrid[0:fh, 0:fw].astype(np.float32)
    ux = fx / fw
    uy = fy / fh
    # Gentle horizontal mountain-mist drift across the wall-floor mist veil & wet-ink floor waves!
    drift_ang = np.sin(ux * math.tau * 1.5 + uy * 4.2) * 0.26
    vx = np.cos(drift_ang) * 0.5 + 0.5
    vy = np.sin(drift_ang) * 0.5 + 0.5
    # Higher coherence along the horizontal mist veil (y=0.40..0.64) & lower on stone lanterns/spheres
    mist_band = np.exp(-((uy - 0.50) ** 2) / 0.022)
    floor_band = np.clip((uy - 0.44) / 0.30, 0.0, 1.0) * 0.55
    coh = np.clip(0.18 + 0.68 * mist_band + 0.24 * floor_band, 0.0, 1.0)
    order = np.clip(np.hypot((ux - 0.65) * 1.4, uy - 0.46) / 1.15, 0.0, 1.0)
    corr_flow = np.dstack([
        np.clip(vx * 255.0, 0, 255).astype(np.uint8),
        np.clip(vy * 255.0, 0, 255).astype(np.uint8),
        np.clip(coh * 255.0, 0, 255).astype(np.uint8),
        np.clip(order * 255.0, 0, 255).astype(np.uint8),
    ])
    Image.fromarray(corr_flow, "RGBA").save(ROOM_OUT / "inkwash_corridor_flow.png", optimize=True)

    # --- 1C. Song-Yuan Shan-Shui Sky Panorama (2048x960 RGB) ---
    # Pack upper 78% hero misty mountains, cliff pines, cranes & luminous cinnabar red sun into
    # y = 0..466 with ~34px warm rice-paper zenith margin so the full red sun disc sits clearly
    # inside the wide open glass pane of Gothic Arch #3 just beneath the stone rose tracery!
    raw_sky = np.array(Image.open(SRC_DIR / "inkwash_sky_raw.jpg").convert("RGB"))
    sh, sw = raw_sky.shape[:2]
    upper_cut = int(round(sh * 0.78))
    zenith_pad = 38
    top_strip = cv2.resize(raw_sky[:16, :], (2048, zenith_pad), interpolation=cv2.INTER_LINEAR)
    sky_body = cv2.resize(raw_sky[:upper_cut, :], (2048, 466 - zenith_pad), interpolation=cv2.INTER_LANCZOS4)
    sky_hero = np.vstack([top_strip, sky_body])
    sky_lower = cv2.resize(raw_sky[upper_cut:, :], (2048, 960 - 466), interpolation=cv2.INTER_LANCZOS4)
    pano = np.vstack([sky_hero, sky_lower])
    Image.fromarray(pano, "RGB").save(ROOM_OUT / "inkwash_sky_panorama.png", optimize=True)

    # Sky flow map (1024x480 RGBA): gentle horizontal mountain cloud-sea drift + subtle sun glow coherence
    mdx = (ux - 0.64) * 2.133
    mdy = uy - 0.22
    mr = np.hypot(mdx, mdy)
    s_ang = np.sin(ux * math.tau * 2.0 + uy * 3.0) * 0.16
    s_vx = np.cos(s_ang) * 0.5 + 0.5
    s_vy = np.sin(s_ang) * 0.5 + 0.5
    s_coh = np.clip(0.45 + 0.40 * np.exp(-((uy - 0.34) ** 2) / 0.03) + 0.18 * np.exp(-mr * mr / 0.05), 0.0, 1.0)
    sky_flow = np.dstack([
        np.clip(s_vx * 255.0, 0, 255).astype(np.uint8),
        np.clip(s_vy * 255.0, 0, 255).astype(np.uint8),
        np.clip(s_coh * 255.0, 0, 255).astype(np.uint8),
        np.full((fh, fw), 255, dtype=np.uint8),
    ])
    Image.fromarray(sky_flow, "RGBA").save(ROOM_OUT / "inkwash_sky_flow.png", optimize=True)

    # Composite audit sheet: real sky panorama sampled with exact shader pano_uv behind corridor window mask!
    ref_a = ref_rgba[:, :, 3:4].astype(np.float32) / 255.0
    # Match exact journey_sky_backdrop.gdshader pano_uv framing:
    # pano_uv.x = mix(0.055, 0.945, fract(uv.x + 0.032))
    # pano_uv.y = clamp(uv.y * 1.16 + 0.012, 0.004, 0.475)
    uv_x = xx / W
    uv_y = yy / H
    pano_u = (0.055 + (0.945 - 0.055) * ((uv_x + 0.032) % 1.0)) * (W - 1)
    pano_v = np.clip(uv_y * 1.16 + 0.012, 0.004, 0.475) * (H - 1)
    sampled_sky = cv2.remap(pano, pano_u.astype(np.float32), pano_v.astype(np.float32), interpolation=cv2.INTER_LINEAR)
    comp_audit = sampled_sky.astype(np.float32) * (1.0 - ref_a) + aligned_u8.astype(np.float32) * ref_a
    Image.fromarray(np.clip(comp_audit, 0, 255).astype(np.uint8)).resize((1280, 600), Image.Resampling.LANCZOS).save(
        INKWASH_WORK / "inkwash_corridor_sky_composite_audit.png"
    )
    print(
        f"[InkWash Corridor & Sky] win_src=({sx0:.0f}..{sx1:.0f}, {sy0:.0f}..{sy1:.0f}) -> "
        f"win_ref=({rx0:.0f}..{rx1:.0f}, {ry0:.0f}..{ry1:.0f}), residual=({shift_x:.2f},{shift_y:.2f})"
    )


# ==============================================================================
# 2. SONG-YUAN INK-WASH WHALE SPINE 4.2 SKIN ('inkwash') AT EXACT 1:1 UVs
# ==============================================================================
def paint_inkwash_ribbon(
    w: int,
    h: int,
    core_rgb: tuple[int, int, int],
    wash_rgb: tuple[int, int, int],
    paper_rgb: tuple[int, int, int],
    seed: int,
    wave_amp: float = 16.0,
    thickness: float = 18.0,
    feibai: bool = True,
) -> Image.Image:
    """Expressive Song-Yuan calligraphic ink-wash / feibai flying-white brush ribbon."""
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    t_x = np.clip((xx - 10.0) / max(1.0, w - 20.0), 0.0, 1.0)
    phase = float(rng.uniform(0.0, math.tau))
    cy = h * 0.5 + np.sin(t_x * math.pi * 2.15 + phase) * wave_amp
    taper = np.maximum(np.sin(np.clip(t_x, 0.0, 1.0) * math.pi), 0.0) ** 0.72
    half_t = thickness * (0.28 + 0.82 * taper)

    dist = np.abs(yy - cy) / np.maximum(half_t, 1.0)
    # Soft wet-ink bleed halo outside the crisp calligraphic spine
    core_mask = np.clip(1.0 - (dist - 0.45) / 0.50, 0.0, 1.0)
    wash_mask = np.clip(1.0 - (dist - 0.65) / 0.75, 0.0, 1.0)

    # Dry-brush feibai flying-white streaks running parallel to the ribbon curve
    rel_y = (yy - cy) / np.maximum(half_t, 1.0)
    bristle = (
        0.5
        + 0.28 * np.sin(rel_y * 19.0 + t_x * 9.0 + seed)
        + 0.22 * np.cos(rel_y * 37.0 - t_x * 16.0 + seed * 1.7)
    )
    feibai_break = np.clip((t_x - 0.35) / 0.65, 0.0, 1.0) * (1.0 - np.clip((bristle - 0.28) * 2.4, 0.0, 1.0))
    if not feibai:
        feibai_break *= 0.25

    alpha = np.clip((wash_mask * 0.58 + core_mask * 0.65) * taper ** 0.25, 0.0, 1.0)
    alpha = np.clip(alpha * (1.0 - feibai_break * 0.52), 0.0, 1.0)
    alpha *= (xx >= 6.0) & (xx <= w - 6.0)

    core_arr = np.array(core_rgb, dtype=np.float32)
    wash_arr = np.array(wash_rgb, dtype=np.float32)
    paper_arr = np.array(paper_rgb, dtype=np.float32)

    rgb = wash_arr * (1.0 - core_mask[:, :, None]) + core_arr * core_mask[:, :, None]
    rgb = rgb * (1.0 - feibai_break[:, :, None] * 0.68) + paper_arr * (feibai_break[:, :, None] * 0.68)

    rgba = np.dstack([
        np.clip(rgb, 0, 255).astype(np.uint8),
        np.clip(alpha * 255.0, 0, 255).astype(np.uint8),
    ])
    return Image.fromarray(rgba, "RGBA")


def paint_inkwash_charm(size: int, kind: str) -> Image.Image:
    """Song-Yuan ink-wash floating charms: cinnabar seal stamp, sumi plum blossom, ink crescent."""
    im = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(im)
    c = size * 0.5

    if kind == "seal":
        # Carved cinnabar-vermilion antique square seal stamp (朱砂方印)
        pad = int(round(size * 0.16))
        red = (196, 46, 34, 245)
        ivory = (242, 232, 210, 235)
        draw.rounded_rectangle([pad, pad, size - pad, size - pad], radius=5, fill=red)
        inner = pad + max(4, size // 14)
        draw.rectangle([inner, inner, size - inner, size - inner], outline=ivory, width=max(2, size // 28))
        # Abstract antique carved seal geometry (zero gibberish glyphs)
        mid = size // 2
        draw.line([(mid, inner + 4), (mid, size - inner - 4)], fill=ivory, width=max(2, size // 24))
        draw.line([(inner + 5, mid), (size - inner - 5, mid)], fill=ivory, width=max(2, size // 24))
        draw.rectangle([inner + 7, inner + 7, mid - 4, mid - 4], outline=ivory, width=max(2, size // 32))
        draw.rectangle([mid + 4, mid + 4, size - inner - 7, size - inner - 7], outline=ivory, width=max(2, size // 32))
        # Subtle stone-carving organic chips
        arr = np.array(im).astype(np.float32)
        rng = np.random.default_rng(811)
        chips = rng.random((size, size)) < 0.04
        arr[:, :, 3] = np.where(chips, arr[:, :, 3] * 0.35, arr[:, :, 3])
        return Image.fromarray(arr.astype(np.uint8), "RGBA")
    elif kind == "plum":
        # Five-petal brushed sumi-ink plum blossom with cinnabar stamen dot (水墨梅花)
        r_orbit = size * 0.20
        r_petal = size * 0.17
        for i in range(5):
            ang = -math.pi * 0.5 + i * math.tau / 5.0
            px = c + math.cos(ang) * r_orbit
            py = c + math.sin(ang) * r_orbit
            draw.ellipse([px - r_petal, py - r_petal, px + r_petal, py + r_petal], fill=(32, 34, 38, 225))
            draw.ellipse([px - r_petal * 0.65, py - r_petal * 0.65, px + r_petal * 0.65, py + r_petal * 0.65], fill=(66, 70, 76, 175))
        draw.ellipse([c - size * 0.08, c - size * 0.08, c + size * 0.08, c + size * 0.08], fill=(208, 52, 36, 250))
        return im.filter(ImageFilter.GaussianBlur(radius=0.6))
    else:
        # Brushed Song-Yuan ink crescent moon with luminous Xuan paper inner edge
        outer, inner = [], []
        for i in range(17):
            a = -math.pi * 0.66 + i * (math.pi * 1.32 / 16.0)
            outer.append((c - 4 + math.cos(a) * size * 0.39, c + math.sin(a) * size * 0.39))
        for i in range(16, -1, -1):
            a = -math.pi * 0.56 + i * (math.pi * 1.12 / 16.0)
            inner.append((c + 9 + math.cos(a) * size * 0.28, c + math.sin(a) * size * 0.29))
        draw.polygon(outer + inner, fill=(238, 229, 208, 240))
        draw.line(outer, fill=(28, 30, 34, 230), width=max(2, size // 22))
        draw.line(inner, fill=(198, 54, 38, 170), width=max(1, size // 36))
        return im.filter(ImageFilter.GaussianBlur(radius=0.4))


def build_inkwash_spine_skin() -> None:
    INKWASH_WORK.mkdir(parents=True, exist_ok=True)
    INKWASH_PARTS_DIR.mkdir(parents=True, exist_ok=True)

    parts_meta = json.loads((WORK / "parts_meta.json").read_text(encoding="utf-8"))
    orig_clean = np.array(Image.open(WORK / "imagination_beast_clean.png").convert("RGBA"))
    H, W = orig_clean.shape[:2]  # 795 x 1404

    raw_rgb = np.array(Image.open(SRC_DIR / "inkwash_whale_raw.jpg").convert("RGB"))
    ink_rgba = chroma_key_green_decontaminated(raw_rgb)

    ys_o, xs_o = np.where(orig_clean[:, :, 3] > 20)
    ox0, oy0, ox1, oy1 = int(xs_o.min()), int(ys_o.min()), int(xs_o.max()), int(ys_o.max())
    ow, oh = ox1 - ox0 + 1, oy1 - oy0 + 1

    ys_p, xs_p = np.where(ink_rgba[:, :, 3] > 24)
    px0, py0, px1, py1 = int(xs_p.min()), int(ys_p.min()), int(xs_p.max()), int(ys_p.max())
    crop_p = ink_rgba[py0:py1 + 1, px0:px1 + 1]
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

    print(f"[InkWash Whale] Aligned to ({ox0},{oy0},{ow},{oh}) shift={best_shift} IoU={best_iou:.3f}")
    Image.fromarray(canvas, "RGBA").save(INKWASH_WORK / "inkwash_whale_aligned.png")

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

    # Reconstruct torso behind fin_near with luminous warm Xuan rice-paper belly wash (zero dark fin ghost!)
    torso_full = np.zeros((H, W, 4), dtype=np.uint8)
    fin_overlap = (mask_fin_near > 60) & (mask_torso > 30)
    missing_torso = (mask_torso > 120) & (canvas[:, :, 3] < 120)
    inpaint_rgb = cv2.inpaint(canvas[:, :, :3], ((fin_overlap | missing_torso).astype(np.uint8) * 255), 7, cv2.INPAINT_NS)
    yy_t, xx_t = np.mgrid[0:H, 0:W].astype(np.float32)
    mist_wave = 0.5 + 0.5 * np.sin(xx_t * 0.022 + yy_t * 0.028)
    xuan_belly = (
        np.array([232.0, 223.0, 202.0], dtype=np.float32) * (0.65 + 0.35 * mist_wave[:, :, None])
        + np.array([156.0, 152.0, 144.0], dtype=np.float32) * (0.35 * (1.0 - mist_wave[:, :, None]))
    )
    inpaint_f = inpaint_rgb.astype(np.float32) * 0.35 + xuan_belly * 0.65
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

    # Mouth interior: deep charred-ink spiral vortex with glowing cinnabar-vermilion embers!
    mx0, my0, mw_b, mh_b = box_mouth
    yy_m, xx_m = np.mgrid[0:mh_b, 0:mw_b].astype(np.float32)
    r_m = np.hypot((xx_m - mw_b * 0.34) / 1.32, yy_m - mh_b * 0.48)
    ang_m = np.arctan2(yy_m - mh_b * 0.48, (xx_m - mw_b * 0.34) / 1.32)
    spiral = np.sin(r_m * 0.24 - ang_m * 2.0) * 0.5 + 0.5
    depth = np.clip(1.0 - r_m / (mw_b * 0.52), 0.15, 1.0)
    ember = np.clip((spiral - 0.78) / 0.22, 0.0, 1.0) * depth
    m_r = 22.0 + 36.0 * spiral * depth + 168.0 * ember
    m_g = 23.0 + 34.0 * spiral * depth + 36.0 * ember
    m_b = 26.0 + 36.0 * spiral * depth + 20.0 * ember
    m_rgb = np.clip(np.dstack([m_r, m_g, m_b]), 0, 255).astype(np.uint8)
    part_mouth = np.dstack([m_rgb, mask_mouth[my0:my0 + mh_b, mx0:mx0 + mw_b]])

    inkwash_parts: dict[str, Image.Image] = {
        "torso_mesh": Image.fromarray(part_torso, "RGBA"),
        "mouth_interior": Image.fromarray(part_mouth, "RGBA"),
        "jaw_lower": Image.fromarray(part_jaw, "RGBA"),
        "eye_iris": Image.fromarray(part_eye, "RGBA"),
        "fin_near": Image.fromarray(part_fin_near, "RGBA"),
        "fin_far": Image.fromarray(part_fin_far, "RGBA"),
        # 3 expressive Song-Yuan calligraphic ink/rice-paper/cinnabar silk-scroll ribbons!
        "ribbon_cobalt": paint_inkwash_ribbon(
            parts_meta["parts"]["ribbon_cobalt"]["w"],
            parts_meta["parts"]["ribbon_cobalt"]["h"],
            core_rgb=(20, 22, 26),
            wash_rgb=(88, 92, 98),
            paper_rgb=(238, 229, 208),
            seed=701, wave_amp=17.0, thickness=19.0, feibai=True,
        ),
        "ribbon_gold": paint_inkwash_ribbon(
            parts_meta["parts"]["ribbon_gold"]["w"],
            parts_meta["parts"]["ribbon_gold"]["h"],
            core_rgb=(236, 226, 204),
            wash_rgb=(148, 146, 140),
            paper_rgb=(248, 242, 228),
            seed=702, wave_amp=15.0, thickness=16.0, feibai=False,
        ),
        "ribbon_crimson": paint_inkwash_ribbon(
            parts_meta["parts"]["ribbon_crimson"]["w"],
            parts_meta["parts"]["ribbon_crimson"]["h"],
            core_rgb=(194, 44, 30),
            wash_rgb=(132, 34, 26),
            paper_rgb=(244, 222, 198),
            seed=703, wave_amp=14.0, thickness=14.0, feibai=True,
        ),
        "doodle_star_a": paint_inkwash_charm(parts_meta["parts"]["doodle_star_a"]["w"], "seal"),
        "doodle_star_b": paint_inkwash_charm(parts_meta["parts"]["doodle_star_b"]["w"], "plum"),
        "doodle_crescent": paint_inkwash_charm(parts_meta["parts"]["doodle_crescent"]["w"], "crescent"),
    }

    for pname, pim in inkwash_parts.items():
        pim.save(INKWASH_PARTS_DIR / f"{pname}.png")

    # Pack Page 4 (`imagination_beast_inkwash.png`) at BIT-EXACT 1:1 UV coordinates matching Page 1!
    # Preserves Pages 1 (`imagination_beast.png`), 2 (`collage`), and 3 (`picasso`) UNTOUCHED!
    atlas_path = SPINE_OUT / "imagination_beast.atlas"
    existing_atlas = atlas_path.read_text(encoding="utf-8")
    p4_marker = "\nimagination_beast_inkwash.png\n"
    if p4_marker in existing_atlas:
        prev_pages = existing_atlas.split(p4_marker, 1)[0].rstrip("\n") + "\n"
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
    assert set(rects.keys()) == set(inkwash_parts.keys()), f"Part mismatch: {set(rects) ^ set(inkwash_parts)}"
    for key, pim in inkwash_parts.items():
        assert pim.size == p1_sizes[key], f"InkWash part '{key}' size {pim.size} != Page 1 size {p1_sizes[key]}"

    page = Image.new("RGBA", (PW, PH), (0, 0, 0, 0))
    for key, (rx, ry) in rects.items():
        page.paste(inkwash_parts[key], (rx, ry))
    page_arr = bleed_transparent_rgb(np.array(page), iterations=2)
    # Final zero-green-fringe clamp across the monochrome+vermilion InkWash atlas page!
    max_rb_p = np.maximum(page_arr[:, :, 0], page_arr[:, :, 2])
    page_arr[:, :, 1] = np.minimum(page_arr[:, :, 1], np.minimum(255, max_rb_p.astype(np.int32) + 2).astype(np.uint8))
    page_bled = Image.fromarray(page_arr, "RGBA")
    page_bled.save(SPINE_OUT / "imagination_beast_inkwash.png", optimize=True)

    page4_lines = [
        "",
        "imagination_beast_inkwash.png",
        f"size: {PW},{PH}",
        "format: RGBA8888",
        "filter: Linear,Linear",
        "repeat: none",
    ]
    for key in rects:
        rx, ry = rects[key]
        iw, ih = inkwash_parts[key].size
        page4_lines += [
            f"inkwash/{key}",
            "  rotate: false",
            f"  xy: {rx}, {ry}",
            f"  size: {iw}, {ih}",
            f"  orig: {iw}, {ih}",
            "  offset: 0, 0",
            "  index: -1",
        ]
    full_atlas = prev_pages + "\n".join(page4_lines) + "\n"
    atlas_path.write_text(full_atlas, encoding="utf-8", newline="\n")

    spatlas_path = SPINE_OUT / "imagination_beast.spatlas"
    spatlas = json.loads(spatlas_path.read_text(encoding="utf-8"))
    spatlas["atlas_data"] = full_atlas
    spatlas_path.write_text(json.dumps(spatlas, indent=2), encoding="utf-8", newline="\n")

    # Add native 'inkwash' skin cleanly to imagination_beast.spjson (preserving 'default', 'collage', 'picasso'!)
    spjson_path = SPINE_OUT / "imagination_beast.spjson"
    spjson = json.loads(spjson_path.read_text(encoding="utf-8"))
    default_skin = next(s for s in spjson["skins"] if s["name"] == "default")
    inkwash_attachments = copy.deepcopy(default_skin["attachments"])
    for slot_name, slot_atts in inkwash_attachments.items():
        for att_name, att in slot_atts.items():
            orig_path = att.get("path", att_name)
            att["path"] = f"inkwash/{orig_path}"

    spjson["skins"] = [s for s in spjson["skins"] if s["name"] != "inkwash"]
    spjson["skins"].append({"name": "inkwash", "attachments": inkwash_attachments})
    spjson_path.write_text(json.dumps(spjson, separators=(",", ":")), encoding="utf-8", newline="\n")

    skin_names = [s["name"] for s in spjson["skins"]]
    print(f"[InkWash Spine Skin] Packed 12 parts -> imagination_beast_inkwash.png ({PW}x{PH}); skins={skin_names}")

    # Side-by-side audit comparing default vs reconstructed Song-Yuan InkWash whale on warm Xuan paper backdrop
    bg = np.full((H, W, 3), (232, 224, 206), dtype=np.float32)

    def comp_layer(dst, part_arr, bx, by):
        ph_l, pw_l = part_arr.shape[:2]
        a = part_arr[:, :, 3:4].astype(np.float32) / 255.0
        dst[by:by + ph_l, bx:bx + pw_l] = (
            dst[by:by + ph_l, bx:bx + pw_l] * (1.0 - a) + part_arr[:, :, :3].astype(np.float32) * a
        )

    recon_ink = bg.copy()
    for lname in ["fin_far", "mouth_interior", "torso_mesh", "eye_iris", "jaw_lower", "fin_near"]:
        pm = parts_meta["parts"][lname]
        comp_layer(recon_ink, np.array(inkwash_parts[lname]), pm["x0"], pm["y0"])
    orig_vis = (
        np.full((H, W, 3), (24, 30, 48), dtype=np.float32) * (1.0 - orig_clean[:, :, 3:4].astype(np.float32) / 255.0)
        + orig_clean[:, :, :3].astype(np.float32) * (orig_clean[:, :, 3:4].astype(np.float32) / 255.0)
    )
    audit_pair = np.hstack([
        cv2.resize(orig_vis.astype(np.uint8), (702, 398), interpolation=cv2.INTER_AREA),
        cv2.resize(recon_ink.astype(np.uint8), (702, 398), interpolation=cv2.INTER_AREA),
    ])
    Image.fromarray(audit_pair).save(INKWASH_WORK / "inkwash_skin_audit.png")


# ==============================================================================
# 3. CHROMA-KEY EXTRACT 6 SONG-YUAN INK-WASH STAGE & VFX PROPS
# ==============================================================================
def _fit_clean_painterly(rgba: np.ndarray, out_w: int, out_h: int, margin: int = 12) -> Image.Image:
    ys, xs = np.where(rgba[:, :, 3] > 20)
    assert len(xs) > 0, "Empty InkWash prop cell!"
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


def build_inkwash_theatre_props() -> None:
    THEATRE_OUT.mkdir(parents=True, exist_ok=True)
    sheet = np.array(Image.open(SRC_DIR / "inkwash_props_sheet_raw.jpg").convert("RGB"))
    sh, sw = sheet.shape[:2]
    row_h = sh // 2
    col_w = sw // 3

    specs = [
        (0, 0, "inkwash_enso_halo.png", 384, 384),
        (0, 1, "inkwash_crane.png", 256, 200),
        (0, 2, "inkwash_pine_branch.png", 288, 224),
        (1, 0, "inkwash_vermilion_seal.png", 224, 224),
        (1, 1, "inkwash_brush_slash.png", 320, 256),
        (1, 2, "inkwash_ink_lotus.png", 240, 240),
    ]
    extracted: list[tuple[str, Image.Image]] = []
    for r, c, fname, ow, oh in specs:
        cell = sheet[r * row_h:(r + 1) * row_h, c * col_w:(c + 1) * col_w]
        rgba = chroma_key_green_decontaminated(cell)
        # Keep Enso Zen halo pure symmetrical brush circle (remove ONLY the tiny red corner stamp
        # in the upper-right corner by red-chroma isolation, preserving 100% of the black Enso stroke!).
        if fname == "inkwash_enso_halo.png":
            ch_e, cw_e = rgba.shape[:2]
            roi = rgba[: int(ch_e * 0.32), int(cw_e * 0.72) :]
            red_stamp = ((roi[:, :, 0].astype(np.int32) - roi[:, :, 2].astype(np.int32)) > 26) & (roi[:, :, 3] > 10)
            red_stamp = cv2.dilate(red_stamp.astype(np.uint8), np.ones((9, 9), np.uint8)) > 0
            roi[red_stamp, 3] = 0
        # Pure Song-Yuan sumi + cinnabar palette has zero neon-green pixels; clamp any sub-pixel green tint
        max_rb_c = np.maximum(rgba[:, :, 0], rgba[:, :, 2])
        rgba[:, :, 1] = np.minimum(rgba[:, :, 1], np.minimum(255, max_rb_c.astype(np.int32) + 4).astype(np.uint8))
        out = _fit_clean_painterly(rgba, ow, oh, margin=12)
        out.save(THEATRE_OUT / fname, optimize=True)
        extracted.append((fname, out))

    # Build 3x2 visual audit contact sheet over warm Xuan rice paper + dark slate strip
    audit = Image.new("RGB", (960, 640), (235, 226, 208))
    for idx, (_, pim) in enumerate(extracted):
        rr, cc = divmod(idx, 3)
        cell_bg = Image.new("RGB", (320, 320), (235, 226, 208) if idx % 2 == 0 else (44, 48, 54))
        thumb = pim.copy()
        thumb.thumbnail((280, 280), Image.Resampling.LANCZOS)
        ox = (320 - thumb.width) // 2
        oy = (320 - thumb.height) // 2
        cell_bg.paste(thumb, (ox, oy), thumb)
        audit.paste(cell_bg, (cc * 320, rr * 320))
    audit.save(INKWASH_WORK / "inkwash_props_audit.png")
    print(f"[InkWash Theatre Props] Extracted 6 Song-Yuan props -> {THEATRE_OUT}")


# ==============================================================================
# 4. BLANKSPACE (【留白】) CARD OVERLAY ASSETS (images/vfx/ui/card/blankspace/)
# ==============================================================================
def _load_cjk_font(size: int) -> ImageFont.FreeTypeFont:
    candidates = [
        r"C:\Windows\Fonts\STZHONGS.TTF",
        r"C:\Windows\Fonts\STKAITI.TTF",
        r"C:\Windows\Fonts\simkai.ttf",
        r"C:\Windows\Fonts\simsun.ttc",
        r"C:\Windows\Fonts\msyhbd.ttc",
    ]
    for fp in candidates:
        if Path(fp).exists():
            return ImageFont.truetype(fp, size)
    return ImageFont.load_default()


def _load_latin_serif_font(size: int) -> ImageFont.FreeTypeFont:
    candidates = [
        r"C:\Windows\Fonts\georgiab.ttf",
        r"C:\Windows\Fonts\timesbd.ttf",
        r"C:\Windows\Fonts\STZHONGS.TTF",
    ]
    for fp in candidates:
        if Path(fp).exists():
            return ImageFont.truetype(fp, size)
    return ImageFont.load_default()


def build_blankspace_card_assets() -> None:
    CARD_OUT.mkdir(parents=True, exist_ok=True)
    rng = np.random.default_rng(1099)

    # 1. blankspace_wash_panel.png (344x184): Luminous warm Xuan rice-paper blank-space wash panel
    #    with organic cloud-mist feathered perimeter, mulberry fibers, and soft sumi water-ring rim!
    pw, ph = 344, 184
    yy, xx = np.mgrid[0:ph, 0:pw].astype(np.float32)
    nx = (xx - pw * 0.5) / (pw * 0.44)
    ny = (yy - ph * 0.5) / (ph * 0.41)
    # Soft rounded superellipse base (p = 4.2) perturbed by multi-octave misty cloud-wash waves
    r_super = (np.abs(nx) ** 4.2 + np.abs(ny) ** 4.2) ** (1.0 / 4.2)
    ang = np.arctan2(ny, nx)
    cloud_pert = (
        0.048 * np.sin(ang * 5.0 + 0.7)
        + 0.032 * np.cos(ang * 9.0 - 1.3)
        + 0.020 * np.sin(ang * 15.0 + 2.1)
    )
    # Add fine organic mulberry-paper deckle edge perturbation
    low_n = cv2.GaussianBlur(rng.normal(0.0, 1.0, (ph, pw)).astype(np.float32), (21, 21), 6.0)
    low_n = low_n / max(float(np.abs(low_n).max()), 1e-4)
    r_eff = r_super + cloud_pert + low_n * 0.055

    # Opaque luminous rice-paper core (r <= 0.88) fading smoothly through misty wash (0.88 -> 1.08)
    alpha = np.clip(1.0 - (r_eff - 0.88) / 0.21, 0.0, 1.0)
    alpha = alpha * alpha * (3.0 - 2.0 * alpha)

    # Warm antique Xuan rice paper base (#F5EFE0 center -> softly ink-washed #E2D9C4 toward outer rim)
    rim_t = np.clip((r_eff - 0.52) / 0.46, 0.0, 1.0)
    water_ring = np.exp(-((r_eff - 0.91) ** 2) / 0.0045)

    fiber_fine = rng.normal(0.0, 3.8, (ph, pw)).astype(np.float32)
    fiber_long = cv2.GaussianBlur(rng.normal(0.0, 6.0, (ph, pw)).astype(np.float32), (17, 3), 4.0)

    r_ch = 246.0 - 28.0 * rim_t - 44.0 * water_ring + fiber_fine + fiber_long * 0.55
    g_ch = 239.0 - 30.0 * rim_t - 42.0 * water_ring + fiber_fine * 0.95 + fiber_long * 0.50
    b_ch = 222.0 - 30.0 * rim_t - 38.0 * water_ring + fiber_fine * 0.85 + fiber_long * 0.42

    # Subtle sumi-ink mountain-mist wash wisp along the bottom-left & top-right edges (framing text cleanly!)
    corner_mist = np.exp(-(((nx + 0.72) ** 2) / 0.35 + ((ny - 0.65) ** 2) / 0.40)) * 0.22
    corner_mist += np.exp(-(((nx - 0.78) ** 2) / 0.28 + ((ny + 0.68) ** 2) / 0.36)) * 0.16
    r_ch -= corner_mist * 115.0
    g_ch -= corner_mist * 112.0
    b_ch -= corner_mist * 106.0

    panel_rgba = np.dstack([
        np.clip(r_ch, 0, 255).astype(np.uint8),
        np.clip(g_ch, 0, 255).astype(np.uint8),
        np.clip(b_ch, 0, 255).astype(np.uint8),
        np.clip(alpha * 255.0, 0, 255).astype(np.uint8),
    ])
    Image.fromarray(panel_rgba, "RGBA").save(CARD_OUT / "blankspace_wash_panel.png", optimize=True)

    # 2. Carved Cinnabar-Vermilion Chop Seals (`blankspace_seal_zhs.png` & `blankspace_seal_eng.png`, 112x112)
    def make_chop_seal(is_zhs: bool, seed: int) -> Image.Image:
        sz = 112
        im = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        cinnabar = (194, 40, 28, 245)
        cinnabar_dark = (158, 28, 20, 250)
        ivory_cut = (245, 236, 218, 235)

        # Traditional square Zhuwen/Baiwen scholar seal stamp (slightly weathered handmade corners!)
        pad = 12
        d.rounded_rectangle([pad, pad, sz - pad, sz - pad], radius=8, fill=cinnabar, outline=cinnabar_dark, width=3)
        d.rounded_rectangle([pad + 6, pad + 6, sz - pad - 6, sz - pad - 6], radius=4, outline=ivory_cut, width=2)

        if is_zhs:
            # Classic vertical 2-character Song chop: 留 (top) / 白 (bottom) comfortably inside the carved border!
            f_zhs = _load_cjk_font(30)
            for ch, cy_pos in [("留", 40), ("白", 73)]:
                bbox = d.textbbox((0, 0), ch, font=f_zhs)
                tw = bbox[2] - bbox[0]
                th = bbox[3] - bbox[1]
                tx = (sz - tw) * 0.5 - bbox[0]
                ty = cy_pos - th * 0.5 - bbox[1]
                d.text((tx, ty), ch, font=f_zhs, fill=ivory_cut)
        else:
            # Crisp engraved English chop comfortably framed inside the white inner seal border!
            f_eng = _load_latin_serif_font(15)
            for word, cy_pos in [("BLANK", 44), ("SPACE", 68)]:
                bbox = d.textbbox((0, 0), word, font=f_eng)
                tw = bbox[2] - bbox[0]
                th = bbox[3] - bbox[1]
                tx = (sz - tw) * 0.5 - bbox[0]
                ty = cy_pos - th * 0.5 - bbox[1]
                d.text((tx, ty), word, font=f_eng, fill=ivory_cut)

        # Authentic cinnabar ink-pad absorption & stone-carved micro-chips so it looks hand-stamped on Xuan paper!
        arr = np.array(im).astype(np.float32)
        srng = np.random.default_rng(seed)
        mottle = cv2.GaussianBlur(srng.normal(0.0, 1.0, (sz, sz)).astype(np.float32), (5, 5), 1.2)
        mottle = mottle / max(float(np.abs(mottle).max()), 1e-4)
        chips = (srng.random((sz, sz)) < 0.032) & (arr[:, :, 3] > 200)
        # Stronger organic chips right along outer border
        y_s, x_s = np.mgrid[0:sz, 0:sz]
        border_zone = (np.abs(x_s - sz * 0.5) > sz * 0.34) | (np.abs(y_s - sz * 0.5) > sz * 0.34)
        chips |= (srng.random((sz, sz)) < 0.055) & border_zone & (arr[:, :, 3] > 200)

        arr[:, :, 0] = np.clip(arr[:, :, 0] + mottle * 14.0, 0, 255)
        arr[:, :, 1] = np.clip(arr[:, :, 1] + mottle * 8.0, 0, 255)
        arr[:, :, 3] = np.where(chips, arr[:, :, 3] * 0.28, arr[:, :, 3])
        return Image.fromarray(arr.astype(np.uint8), "RGBA")

    seal_zhs = make_chop_seal(is_zhs=True, seed=1101)
    seal_eng = make_chop_seal(is_zhs=False, seed=1102)
    seal_zhs.save(CARD_OUT / "blankspace_seal_zhs.png", optimize=True)
    seal_eng.save(CARD_OUT / "blankspace_seal_eng.png", optimize=True)

    # 3. blankspace_ink_wisp.png (128x128): Translucent drifting sumi-ink mist swirl
    wsz = 128
    wy, wx = np.mgrid[0:wsz, 0:wsz].astype(np.float32)
    wnx = (wx - wsz * 0.5) / (wsz * 0.44)
    wny = (wy - wsz * 0.5) / (wsz * 0.34)
    wr = np.hypot(wnx, wny)
    wang = np.arctan2(wny, wnx)
    swirl = 0.5 + 0.5 * np.sin(wr * 6.5 - wang * 2.0)
    w_alpha = np.clip(1.0 - wr, 0.0, 1.0) ** 1.45 * (0.45 + 0.55 * swirl)
    w_lum = 36.0 + 175.0 * (1.0 - swirl * 0.72)
    wisp_rgba = np.dstack([
        np.clip(w_lum * 1.02, 0, 255).astype(np.uint8),
        np.clip(w_lum * 1.00, 0, 255).astype(np.uint8),
        np.clip(w_lum * 0.94, 0, 255).astype(np.uint8),
        np.clip(w_alpha * 190.0, 0, 255).astype(np.uint8),
    ])
    wisp_im = Image.fromarray(wisp_rgba, "RGBA").filter(ImageFilter.GaussianBlur(radius=1.2))
    wisp_im.save(CARD_OUT / "blankspace_ink_wisp.png", optimize=True)

    # Build BlankSpace card-patch audit sheet on dark STS2 card frame tone!
    card_audit = Image.new("RGB", (680, 260), (42, 38, 34))
    panel_im = Image.open(CARD_OUT / "blankspace_wash_panel.png").convert("RGBA")
    card_audit.paste(panel_im, (24, 38), panel_im)
    card_audit.paste(seal_zhs.resize((72, 72), Image.Resampling.LANCZOS), (288, 134), seal_zhs.resize((72, 72), Image.Resampling.LANCZOS))
    card_audit.paste(seal_zhs, (410, 24), seal_zhs)
    card_audit.paste(seal_eng, (544, 24), seal_eng)
    card_audit.paste(wisp_im, (460, 128), wisp_im)
    card_audit.save(INKWASH_WORK / "inkwash_blankspace_cards_audit.png")
    print(f"[BlankSpace Card Assets] Generated wash panel, ZHS/ENG chop seals & ink wisp -> {CARD_OUT}")


def write_manifest() -> None:
    manifest = {
        "style": "inkwash",
        "theme": "Song-Yuan Splash-Ink & Xuan Rice-Paper Blank Space (宋元写意泼墨 × 宣纸留白 × 朱砂赤印)",
        "generator": "image-generator (Antigravity built-in) + build_inkwash_assets.py",
        "assets": {
            "corridor": "images/rooms/imagination_beast/inkwash_corridor.png",
            "corridor_flow": "images/rooms/imagination_beast/inkwash_corridor_flow.png",
            "sky": "images/rooms/imagination_beast/inkwash_sky_panorama.png",
            "sky_flow": "images/rooms/imagination_beast/inkwash_sky_flow.png",
            "spine_skin": "STS2_Things/animations/monsters/imagination_beast/imagination_beast_inkwash.png",
            "theatre_motion_props": [
                "images/vfx/imagination_beast/inkwash/inkwash_enso_halo.png",
                "images/vfx/imagination_beast/inkwash/inkwash_crane.png",
                "images/vfx/imagination_beast/inkwash/inkwash_pine_branch.png",
                "images/vfx/imagination_beast/inkwash/inkwash_vermilion_seal.png",
                "images/vfx/imagination_beast/inkwash/inkwash_brush_slash.png",
                "images/vfx/imagination_beast/inkwash/inkwash_ink_lotus.png",
            ],
            "card_patches": [
                "images/vfx/ui/card/blankspace/blankspace_wash_panel.png",
                "images/vfx/ui/card/blankspace/blankspace_seal_zhs.png",
                "images/vfx/ui/card/blankspace/blankspace_seal_eng.png",
                "images/vfx/ui/card/blankspace/blankspace_ink_wisp.png",
            ],
        },
    }
    (SRC_DIR / "manifest.json").write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8", newline="\n")


def main() -> None:
    if "--skin-only" in sys.argv:
        build_inkwash_spine_skin()
        print("INKWASH_SKIN_BUILD_PASS")
        return

    build_inkwash_corridor_and_sky()
    build_inkwash_spine_skin()
    build_inkwash_theatre_props()
    build_blankspace_card_assets()
    write_manifest()
    print("INKWASH_ALL_ASSETS_BUILD_PASS")


if __name__ == "__main__":
    main()
