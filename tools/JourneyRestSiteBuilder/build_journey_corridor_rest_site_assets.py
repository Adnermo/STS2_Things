#!/usr/bin/env python3
"""
Builds all runtime visual assets for Act 3 "The Journey" — Corridor Rest Site
("断廊悬空云海台 / The Broken Sky-Bridge Overlook"):
  - res://images/rooms/journey_corridor_rest_site/journey_corridor_rest_site_bg.png  (2520x960, 21:8 / 2.625:1 isotropic seamless ultrawide)
  - res://images/rooms/journey_corridor_rest_site/journey_corridor_rest_site_sky_mask.png (2520x960 RGB: R=open sky, G=rolling sea of clouds, B=stained-glass lancet windows)
  - res://images/rooms/journey_corridor_rest_site/corridor_hearth.png & corridor_hearth_lit_glow.png
  - res://images/rooms/journey_corridor_rest_site/corridor_bench.png  & corridor_bench_lit_glow.png
  - res://images/rooms/journey_corridor_rest_site/char_ironclad.png
  - res://images/rooms/journey_corridor_rest_site/char_silent.png
  - res://images/rooms/journey_corridor_rest_site/char_defect.png
  - res://images/rooms/journey_corridor_rest_site/char_necrobinder.png
  - res://images/rooms/journey_corridor_rest_site/char_osty.png
  - res://images/rooms/journey_corridor_rest_site/char_regent.png
  - source_assets/backgrounds/journey_corridor_rest_site/manifest.json

Also writes diagnostic audit sheets to the specified --audit-dir (default scratch):
  - alpha_audit_sheet.png (every extracted sprite on BOTH dark charcoal & light cream)
  - plate_mask_audit.png (stitched 2520x960 ultrawide plate, 16:9 / 21:9 / 4:3 crop boxes, and RGB sky/cloud/window mask overlay)
  - style_comparison_sheet.png (actual vanilla rest-site renders vs baked Corridor sprites)
"""

from __future__ import annotations

import argparse
import json
import os
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

REPO_ROOT = Path(__file__).resolve().parents[2]
SRC_DIR = REPO_ROOT / "source_assets" / "backgrounds" / "journey_corridor_rest_site"
OUT_DIR = REPO_ROOT / "images" / "rooms" / "journey_corridor_rest_site"

PLATE_W = 2520
PLATE_H = 960
OUTPAINT_PAD = 320
FEATHER_PX = 40


def stitch_ultrawide_plate() -> Image.Image:
    base = np.array(Image.open(SRC_DIR / "bg_corridor_skybridge_raw.png").convert("RGB"), dtype=np.float32)
    lout = np.array(Image.open(SRC_DIR / "bg_corridor_outpaint_left_raw.png").convert("RGB"), dtype=np.float32)
    rout = np.array(Image.open(SRC_DIR / "bg_corridor_outpaint_right_raw.png").convert("RGB"), dtype=np.float32)

    h, w, _ = base.shape  # 768, 1376
    total_w = w + 2 * OUTPAINT_PAD  # 2016
    canvas = np.zeros((h, total_w, 3), dtype=np.float32)

    # Outer wings
    canvas[:, :OUTPAINT_PAD] = lout[:, :OUTPAINT_PAD]
    canvas[:, OUTPAINT_PAD + w :] = rout[:, w - OUTPAINT_PAD :]
    # Untouched center
    canvas[:, OUTPAINT_PAD : OUTPAINT_PAD + w] = base

    # Subtle color-bias match right near seam (mean delta over 64px strip)
    l_delta = (base[:, :64].mean(axis=(0, 1)) - lout[:, OUTPAINT_PAD : OUTPAINT_PAD + 64].mean(axis=(0, 1)))
    r_delta = (base[:, -64:].mean(axis=(0, 1)) - rout[:, w - OUTPAINT_PAD - 64 : w - OUTPAINT_PAD].mean(axis=(0, 1)))
    canvas[:, :OUTPAINT_PAD] = np.clip(canvas[:, :OUTPAINT_PAD] + l_delta[None, None, :] * 0.65, 0, 255)
    canvas[:, OUTPAINT_PAD + w :] = np.clip(canvas[:, OUTPAINT_PAD + w :] + r_delta[None, None, :] * 0.65, 0, 255)

    # Smooth cosine feathering inside the outer edges of the untouched center (leaving middle ~1296px 100% pure)
    t = np.linspace(0.0, 1.0, FEATHER_PX, dtype=np.float32)
    alpha = 0.5 - 0.5 * np.cos(np.pi * t)  # 0 -> 1

    l_wing_ov = np.clip(lout[:, OUTPAINT_PAD : OUTPAINT_PAD + FEATHER_PX] + l_delta[None, None, :] * 0.65, 0, 255)
    canvas[:, OUTPAINT_PAD : OUTPAINT_PAD + FEATHER_PX] = (
        l_wing_ov * (1.0 - alpha[None, :, None]) + base[:, :FEATHER_PX] * alpha[None, :, None]
    )

    r_wing_ov = np.clip(
        rout[:, w - OUTPAINT_PAD - FEATHER_PX : w - OUTPAINT_PAD] + r_delta[None, None, :] * 0.65, 0, 255
    )
    canvas[:, OUTPAINT_PAD + w - FEATHER_PX : OUTPAINT_PAD + w] = (
        base[:, w - FEATHER_PX :] * (1.0 - alpha[None, :, None]) + r_wing_ov * alpha[None, :, None]
    )

    stitched = Image.fromarray(np.clip(np.round(canvas), 0, 255).astype(np.uint8), mode="RGB")
    return stitched.resize((PLATE_W, PLATE_H), Image.Resampling.LANCZOS)


def poly_mask(size: tuple[int, int], pts_norm: list[tuple[float, float]], blur_px: float = 0.0) -> np.ndarray:
    w, h = size
    im = Image.new("L", (w, h), 0)
    draw = ImageDraw.Draw(im)
    px_pts = [(x * w, y * h) for x, y in pts_norm]
    draw.polygon(px_pts, fill=255)
    if blur_px > 0:
        im = im.filter(ImageFilter.GaussianBlur(radius=blur_px))
    return np.array(im, dtype=np.float32) / 255.0


def build_sky_mask(plate: Image.Image) -> Image.Image:
    """
    Produces RGB 2520x960 mask:
      R = Open twilight sky (above cloud deck, left of right limestone colonnade)
      G = Rolling sea of clouds (left of broken parapet curb & around/under overhanging balcony, excluding balcony stone)
      B = Stained-glass lancet windows (inside the two glowing right-colonnade gothic lancet windows)
    Coordinates are calibrated directly on the 2520x960 stitched plate:
      Original 1376x768 center spans u = 320/2016 .. 1696/2016 = 0.1587 .. 0.8413.
    """
    w, h = plate.size
    arr = np.array(plate, dtype=np.float32) / 255.0
    r_ch, g_ch, b_ch = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]

    def bx(x_1376: float) -> float:
        return (OUTPAINT_PAD + x_1376) / 2016.0

    def by(y_768: float) -> float:
        return y_768 / 768.0

    # --- Open sky polygon (left edge to right colonnade roofline, down to cloud horizon) ---
    sky_poly = [
        (0.0, 0.0),
        (bx(1015), 0.0),
        (bx(955), by(85)),
        (bx(850), by(168)),
        (bx(812), by(215)),
        (bx(805), by(382)),
        (bx(682), by(384)),
        (bx(590), by(374)),
        (bx(470), by(366)),
        (bx(398), by(364)),
        (bx(260), by(372)),
        (bx(120), by(376)),
        (0.0, by(382)),
    ]
    sky = poly_mask((w, h), sky_poly, blur_px=12.0)

    # Crisp architectural exclusion on the right limestone colonnade roof & far pier so Daylight/Night sky
    # never bleeds a soft halo onto the vertical grey limestone wall!
    colonnade_poly = [
        (bx(1018), 0.0),
        (1.0, 0.0),
        (1.0, 1.0),
        (bx(808), by(386)),
        (bx(806), by(214)),
        (bx(815), by(195)),
        (bx(848), by(168)),
        (bx(860), by(142)),
        (bx(910), by(108)),
        (bx(948), by(82)),
        (bx(960), by(54)),
    ]
    colonnade = poly_mask((w, h), colonnade_poly, blur_px=1.6)
    sky = np.clip(sky * (1.0 - colonnade), 0.0, 1.0)

    # Subtract leaning spire silhouette cleanly from sky (with soft vertical cloud-mist dissolve at its base!)
    spire_poly = [
        (bx(438), by(205)),
        (bx(420), by(278)),
        (bx(388), by(318)),
        (bx(355), by(416)),
        (bx(418), by(416)),
        (bx(432), by(312)),
    ]
    spire = poly_mask((w, h), spire_poly, blur_px=2.5)
    yy_n = (np.arange(h, dtype=np.float32) / float(h))[:, None]
    spire_base_mist = np.clip((by(406) - yy_n) / (by(406) - by(360)), 0.0, 1.0)
    spire_upper = spire * spire_base_mist
    # Softly attenuate sky tint on spire & aqueduct so mood color still atmospherically wraps them (~35% aerial perspective)
    sky = np.clip(sky * (1.0 - spire * 0.72), 0.0, 1.0)

    # --- Rolling sea of clouds polygon (below horizon, strictly LEFT of broken parapet curb & far gallery edge) ---
    cloud_poly = [
        (0.0, by(356)),
        (bx(200), by(354)),
        (bx(450), by(352)),
        (bx(686), by(372)),
        (bx(655), by(415)),
        (bx(610), by(495)),
        (bx(556), by(578)),
        (bx(502), by(664)),
        (bx(432), by(736)),
        (bx(358), 1.0),
        (0.0, 1.0),
    ]
    clouds = poly_mask((w, h), cloud_poly, blur_px=10.0)

    # Exclude the overhanging broken flat stone balcony & its underside corbel cleanly!
    balcony_poly = [
        (bx(368), by(486)),
        (bx(612), by(486)),
        (bx(564), by(582)),
        (bx(522), by(602)),
        (bx(450), by(630)),
        (bx(398), by(690)),
        (bx(342), by(648)),
        (bx(268), by(628)),
        (bx(198), by(612)),
        (bx(174), by(586)),
        (bx(172), by(568)),
        (bx(248), by(542)),
    ]
    balcony = poly_mask((w, h), balcony_poly, blur_px=3.0)

    # Exclude the foreground diagonal broken parapet & rubble rocks
    parapet_poly = [
        (bx(682), by(372)),
        (bx(698), by(382)),
        (bx(610), by(535)),
        (bx(558), by(620)),
        (bx(470), by(768)),
        (bx(296), by(768)),
        (bx(392), by(670)),
        (bx(518), by(545)),
        (bx(602), by(426)),
    ]
    parapet = poly_mask((w, h), parapet_poly, blur_px=2.5)
    clouds = np.clip(clouds * (1.0 - balcony) * (1.0 - parapet) * (1.0 - spire_upper * 0.85), 0.0, 1.0)

    # --- Stained-glass lancet windows (both pointed gothic openings in the right colonnade) ---
    win_far_poly = [
        (bx(990), by(224)),
        (bx(1004), by(258)),
        (bx(1006), by(382)),
        (bx(976), by(372)),
        (bx(976), by(262)),
    ]
    win_near_poly = [
        (bx(1182), by(176)),
        (bx(1214), by(228)),
        (bx(1214), by(412)),
        (bx(1148), by(392)),
        (bx(1148), by(238)),
    ]
    win_poly = np.clip(
        poly_mask((w, h), win_far_poly, blur_px=2.0) + poly_mask((w, h), win_near_poly, blur_px=2.5),
        0.0,
        1.0,
    )
    # Keep dark stone tracery bars masked out inside window polygons using luminance
    luma = 0.299 * r_ch + 0.587 * g_ch + 0.114 * b_ch
    glass_bright = np.clip((luma - 0.22) / 0.28, 0.0, 1.0)
    windows = np.clip(win_poly * glass_bright, 0.0, 1.0)

    mask_rgb = np.stack([sky, clouds, windows], axis=2)
    return Image.fromarray(np.clip(np.round(mask_rgb * 255.0), 0, 255).astype(np.uint8), mode="RGB")


def _extract_chroma(
    im_rgb: Image.Image,
    key_mode: str,
    inner_holes: bool = True,
    key_thresh: float = 0.22,
    soft_band: float = 0.20,
    extra_bg_fn=None,
) -> np.ndarray:
    """
    High-precision flood-filled chroma key extraction + color despill for pure #00FF00 green or #FF00FF magenta.
    Returns float32 RGBA in [0, 1].
    """
    arr = np.array(im_rgb.convert("RGB"), dtype=np.float32) / 255.0
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
    h, w = r.shape

    if key_mode == "green":
        # Pure green dominance: high G relative to max(R, B)
        dom = g - np.maximum(r, b)
        key_strength = np.clip((dom - key_thresh) / max(soft_band, 1e-4), 0.0, 1.0)
        seed_mask = dom > (key_thresh + soft_band * 0.35)
    elif key_mode == "magenta":
        # Pure magenta dominance: high min(R, B) relative to G
        dom = np.minimum(r, b) - g
        # Also allow slightly darker purple-magenta JPEG transition pixels connected to border
        key_strength = np.clip((dom - key_thresh) / max(soft_band, 1e-4), 0.0, 1.0)
        seed_mask = dom > (key_thresh + soft_band * 0.35)
    else:
        raise ValueError(f"Unknown key_mode: {key_mode}")

    if extra_bg_fn is not None:
        extra_seed, extra_str = extra_bg_fn(arr)
        seed_mask = seed_mask | extra_seed
        key_strength = np.maximum(key_strength, extra_str)

    if inner_holes:
        # Both outer & strong interior chroma holes become background
        bg_core = seed_mask
    else:
        # Flood fill strictly from image border
        bg_core = np.zeros((h, w), dtype=bool)
        q: deque[tuple[int, int]] = deque()
        for x in range(w):
            if seed_mask[0, x]:
                bg_core[0, x] = True
                q.append((0, x))
            if seed_mask[h - 1, x]:
                bg_core[h - 1, x] = True
                q.append((h - 1, x))
        for y in range(h):
            if seed_mask[y, 0] and not bg_core[y, 0]:
                bg_core[y, 0] = True
                q.append((y, 0))
            if seed_mask[y, w - 1] and not bg_core[y, w - 1]:
                bg_core[y, w - 1] = True
                q.append((y, w - 1))
        while q:
            cy, cx = q.popleft()
            for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                if 0 <= ny < h and 0 <= nx < w and not bg_core[ny, nx] and seed_mask[ny, nx]:
                    bg_core[ny, nx] = True
                    q.append((ny, nx))

    # Dilate bg_core by 3px to define the soft edge matte zone (so interior real colors never lose alpha!)
    bg_u8 = Image.fromarray((bg_core.astype(np.uint8) * 255), mode="L")
    edge_zone = np.array(bg_u8.filter(ImageFilter.MaxFilter(7)), dtype=np.float32) > 127.0

    alpha = np.ones((h, w), dtype=np.float32)
    alpha[bg_core] = 0.0
    soft_px = edge_zone & (~bg_core)
    alpha[soft_px] = 1.0 - key_strength[soft_px]

    # Gentle despill strictly near edges (5px band around transparent region) + stronger for high key dominance
    despill_zone = np.array(bg_u8.filter(ImageFilter.MaxFilter(9)), dtype=np.float32) > 127.0
    out_r, out_g, out_b = r.copy(), g.copy(), b.copy()

    if key_mode == "green":
        cap = np.maximum(out_r, out_b)
        spill = np.maximum(0.0, out_g - cap)
        # Edge ring: full despill + slight twilight edge darkening to kill green-JPEG bright halo
        out_g[despill_zone] = np.minimum(out_g[despill_zone], cap[despill_zone] * 0.98)
        # Also remove minor green spill anywhere strongly tinted green (>0.08)
        strong_spill = spill > 0.08
        out_g[strong_spill] = np.minimum(out_g[strong_spill], cap[strong_spill] + 0.04)
        # Defringe semi-transparent perimeter pixels
        semi = (alpha > 0.0) & (alpha < 0.85)
        out_r[semi] *= 0.86
        out_g[semi] *= 0.80
        out_b[semi] *= 0.86
    else:
        # Magenta despill: clamp R and B excess above G near borders
        # Careful: preserve Silent's dark brown skin/pale skull & Defect's warm brass/teal
        avg_mg = 0.5 * (out_r + out_b)
        mg_excess = np.maximum(0.0, np.minimum(out_r, out_b) - out_g)
        mask_d = despill_zone & (mg_excess > 0.02)
        out_r[mask_d] -= mg_excess[mask_d] * 0.92
        out_b[mask_d] -= mg_excess[mask_d] * 0.92
        semi = (alpha > 0.0) & (alpha < 0.85)
        out_r[semi] *= 0.84
        out_g[semi] *= 0.88
        out_b[semi] *= 0.84
        _ = avg_mg

    # Clean tiny isolated 1-2px JPEG dust islands outside main foreground
    alpha = np.where(alpha < 0.06, 0.0, alpha)
    alpha_im = Image.fromarray(np.clip(np.round(alpha * 255.0), 0, 255).astype(np.uint8), mode="L")
    # Mild 0.6px anti-alias on alpha perimeter
    alpha_smooth = np.array(alpha_im.filter(ImageFilter.GaussianBlur(radius=0.55)), dtype=np.float32) / 255.0
    alpha = np.where(alpha > 0.98, 1.0, np.where(alpha < 0.02, 0.0, alpha_smooth))

    # Remove disconnected tiny dust specks (< 120 px)
    fg = alpha > 0.15
    visited = np.zeros_like(fg)
    keep = np.zeros_like(fg)
    for y in range(h):
        for x in range(w):
            if fg[y, x] and not visited[y, x]:
                comp: list[tuple[int, int]] = []
                q2: deque[tuple[int, int]] = deque([(y, x)])
                visited[y, x] = True
                while q2:
                    cy, cx = q2.popleft()
                    comp.append((cy, cx))
                    for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                        if 0 <= ny < h and 0 <= nx < w and fg[ny, nx] and not visited[ny, nx]:
                            visited[ny, nx] = True
                            q2.append((ny, nx))
                if len(comp) >= 120:
                    for cy, cx in comp:
                        keep[cy, cx] = True
    keep_u8 = Image.fromarray((keep.astype(np.uint8) * 255), mode="L")
    keep_dil = np.array(keep_u8.filter(ImageFilter.MaxFilter(5)), dtype=np.float32) > 127.0
    alpha = np.where(keep_dil, alpha, 0.0)

    rgba = np.stack([
        np.clip(out_r, 0.0, 1.0),
        np.clip(out_g, 0.0, 1.0),
        np.clip(out_b, 0.0, 1.0),
        np.clip(alpha, 0.0, 1.0),
    ], axis=2)
    return rgba


def _silent_extra_bg(arr: np.ndarray):
    """
    Removes the small vertical dark-purple shadow smudge painted against the magenta background
    behind Silent's rear calf (after horizontal flip, this sits on the LEFT side behind her leg,
    around x = 0.34..0.49, y = 0.56..0.90). Strictly targets purple/violet hues (R>G & B>G & B>R*0.72)
    so sage-green cloak, brown skin, and pale tan bandages remain 100% untouched!
    """
    h, w, _ = arr.shape
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
    yy, xx = np.mgrid[0:h, 0:w]
    xn = xx / float(w)
    yn = yy / float(h)
    roi = (xn >= 0.30) & (xn <= 0.54) & (yn >= 0.54) & (yn <= 0.92)
    purple_dom = np.minimum(r, b) - g
    is_violet = roi & (purple_dom > 0.055) & (b > g + 0.065) & (r > g + 0.045)
    soft_str = np.where(roi, np.clip((purple_dom - 0.025) / 0.075, 0.0, 1.0), 0.0)
    return is_violet, soft_str


def trim_and_resize(
    rgba: np.ndarray,
    max_dim: int,
    pad_px: int = 8,
    extra_pad_right: int = 0,
    extra_pad_top: int = 0,
    extra_pad_bottom: int = 0,
) -> Image.Image:
    ys, xs = np.where(rgba[:, :, 3] > 0.05)
    if len(xs) == 0:
        raise RuntimeError("Extracted sprite is completely empty!")
    x0, y0 = max(0, int(xs.min()) - 2), max(0, int(ys.min()) - 2)
    x1, y1 = min(rgba.shape[1], int(xs.max()) + 3), min(rgba.shape[0], int(ys.max()) + 3)
    cropped = rgba[y0:y1, x0:x1]
    im = Image.fromarray(np.clip(np.round(cropped * 255.0), 0, 255).astype(np.uint8), mode="RGBA")

    cw, ch = im.size
    scale = min(1.0, max_dim / float(max(cw, ch)))
    nw, nh = max(1, int(round(cw * scale))), max(1, int(round(ch * scale)))
    if (nw, nh) != (cw, ch):
        # Premultiplied alpha resize prevents dark/bright border bleeding
        pm = np.array(im, dtype=np.float32) / 255.0
        a = pm[:, :, 3:4]
        pm[:, :, :3] *= a
        pm_im = Image.fromarray(np.clip(np.round(pm * 255.0), 0, 255).astype(np.uint8), mode="RGBA")
        pm_rs = np.array(pm_im.resize((nw, nh), Image.Resampling.LANCZOS), dtype=np.float32) / 255.0
        ra = pm_rs[:, :, 3:4]
        safe_a = np.where(ra > 1e-4, ra, 1.0)
        pm_rs[:, :, :3] = np.where(ra > 1e-4, np.clip(pm_rs[:, :, :3] / safe_a, 0.0, 1.0), 0.0)
        im = Image.fromarray(np.clip(np.round(pm_rs * 255.0), 0, 255).astype(np.uint8), mode="RGBA")

    out_w = nw + pad_px * 2 + extra_pad_right
    out_h = nh + pad_px * 2 + extra_pad_top + extra_pad_bottom
    canvas = Image.new("RGBA", (out_w, out_h), (0, 0, 0, 0))
    canvas.paste(im, (pad_px, pad_px + extra_pad_top))
    return canvas


def grade_twilight(
    rgba: np.ndarray,
    mul: tuple[float, float, float],
    highlight_compress: float = 0.0,
    sat_scale: float = 1.0,
) -> np.ndarray:
    """Subtle cool-twilight harmonization so all 5 vanilla-style sprites share one cohesive ambient exposure."""
    out = rgba.copy()
    rgb = out[:, :, :3]
    if sat_scale != 1.0:
        luma = (0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2])[:, :, None]
        rgb = np.clip(luma + (rgb - luma) * sat_scale, 0.0, 1.0)
    if highlight_compress > 0.0:
        # Softly roll off stark bright vanilla fire-highlight streaks so Lights-Out stays calm
        luma = (0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2])[:, :, None]
        excess = np.clip((luma - 0.66) / 0.34, 0.0, 1.0)
        rgb = rgb * (1.0 - excess * highlight_compress)
    rgb[:, :, 0] *= mul[0]
    rgb[:, :, 1] *= mul[1]
    rgb[:, :, 2] *= mul[2]
    out[:, :, :3] = np.clip(rgb, 0.0, 1.0)
    return out


def derive_hearth_lit_glow(hearth_im: Image.Image) -> Image.Image:
    """Derives warm flickering inner fire-bowl illumination matching station_hearth_lit_glow.png."""
    arr = np.array(hearth_im, dtype=np.float32) / 255.0
    h, w, _ = arr.shape
    a = arr[:, :, 3]
    yy, xx = np.mgrid[0:h, 0:w]
    u = xx / float(w)
    v = yy / float(h)

    # Radial glow centered on the charred log pile inside the stone bowl
    dx = (u - 0.50) / 0.34
    dy = (v - 0.42) / 0.25
    bowl = np.clip(1.0 - (dx * dx + dy * dy), 0.0, 1.0) ** 1.45

    # Warm inner-rim highlight catching firelight around upper & inner side stones
    dx2 = (u - 0.50) / 0.46
    dy2 = (v - 0.44) / 0.32
    rim_outer = np.clip(1.0 - (dx2 * dx2 + dy2 * dy2), 0.0, 1.0) ** 1.8
    luma = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]
    glow_mask = np.clip(bowl * 0.92 + rim_outer * (0.25 + 0.55 * luma) * 0.55, 0.0, 1.0) * a

    # Shift stone/log reflectance toward glowing warm amber-orange
    gr = np.clip(glow_mask * 1.15, 0.0, 1.0)
    gg = np.clip(glow_mask * (0.52 + 0.28 * bowl), 0.0, 1.0)
    gb = np.clip(glow_mask * (0.14 + 0.12 * bowl), 0.0, 1.0)
    ga = np.clip(glow_mask * 0.88, 0.0, 1.0)
    out = np.stack([gr, gg, gb, ga], axis=2)
    return Image.fromarray(np.clip(np.round(out * 255.0), 0, 255).astype(np.uint8), mode="RGBA")


def derive_bench_lit_glow(bench_im: Image.Image) -> Image.Image:
    """Derives warm amber campfire bounce on the lower-left fire-facing side of the cloister bench."""
    arr = np.array(bench_im, dtype=np.float32) / 255.0
    h, w, _ = arr.shape
    a = arr[:, :, 3]
    yy, xx = np.mgrid[0:h, 0:w]
    u = xx / float(w)
    v = yy / float(h)

    # Campfire sits to the lower-left of the bench
    dx = (u - 0.30) / 0.58
    dy = (v - 0.62) / 0.52
    falloff = np.clip(1.0 - (dx * dx + dy * dy), 0.0, 1.0) ** 1.5
    front_bias = np.clip(1.0 - (u * 0.45 + (1.0 - v) * 0.38), 0.0, 1.0)
    luma = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]
    glow_mask = np.clip(falloff * (0.45 + 0.55 * front_bias) * (0.35 + 0.85 * luma), 0.0, 1.0) * a

    out = np.stack([
        np.clip(glow_mask * 1.08, 0.0, 1.0),
        np.clip(glow_mask * 0.58, 0.0, 1.0),
        np.clip(glow_mask * 0.18, 0.0, 1.0),
        np.clip(glow_mask * 0.68, 0.0, 1.0),
    ], axis=2)
    return Image.fromarray(np.clip(np.round(out * 255.0), 0, 255).astype(np.uint8), mode="RGBA")


def write_alpha_audit(sprites: dict[str, Image.Image], out_path: Path) -> None:
    names = list(sprites.keys())
    cell_w, cell_h = 260, 260
    sheet = Image.new("RGB", (cell_w * len(names), cell_h * 2 + 28), (18, 22, 30))
    draw = ImageDraw.Draw(sheet)
    for i, name in enumerate(names):
        im = sprites[name]
        x0 = i * cell_w
        # Header
        draw.text((x0 + 8, 6), f"{name} {im.width}x{im.height}", fill=(225, 230, 240))
        # Dark cell
        dark = Image.new("RGBA", (cell_w, cell_h), (20, 24, 34, 255))
        # Light cell
        light = Image.new("RGBA", (cell_w, cell_h), (238, 234, 224, 255))
        scale = min((cell_w - 20) / float(im.width), (cell_h - 20) / float(im.height))
        tw, th = max(1, int(im.width * scale)), max(1, int(im.height * scale))
        thumb = im.resize((tw, th), Image.Resampling.LANCZOS)
        ox, oy = (cell_w - tw) // 2, (cell_h - th) // 2
        dark.alpha_composite(thumb, (ox, oy))
        light.alpha_composite(thumb, (ox, oy))
        sheet.paste(dark.convert("RGB"), (x0, 28))
        sheet.paste(light.convert("RGB"), (x0, 28 + cell_h))
    sheet.save(out_path)


def write_plate_audit(plate: Image.Image, mask: Image.Image, out_path: Path) -> None:
    pw, ph = 1260, 480
    p_s = plate.resize((pw, ph), Image.Resampling.LANCZOS)
    m_s = mask.resize((pw, ph), Image.Resampling.LANCZOS)

    overlay = Image.blend(p_s, m_s, alpha=0.45)
    canvas = Image.new("RGB", (pw, ph * 2 + 52), (16, 18, 26))
    draw = ImageDraw.Draw(canvas)
    draw.text((12, 6), "Stitched 2520x960 Ultrawide Plate  [Cyan=16:9 1920x1080 | Gold=21:9 2560x1080 | Magenta=4:3 1440x1080 | Green=Orig 1376x768 seams]", fill=(230, 235, 245))
    canvas.paste(p_s, (0, 26))

    # Draw exact framing boxes corresponding to scene offset (-580, -114, 2465, 1046) -> 3045x1160 (2.625:1 isotropic)
    off_l, off_t, off_w, off_h = -580.0, -114.0, 3045.0, 1160.0
    for label, (xl, yt, xr, yb), col in [
        ("21:9", (-346.0, -74.0, 2214.0, 1006.0), (255, 210, 70)),
        ("16:9", (-26.0, -74.0, 1894.0, 1006.0), (70, 235, 255)),
        ("4:3", (214.0, -74.0, 1654.0, 1006.0), (255, 110, 230)),
    ]:
        rx0 = int(round((xl - off_l) / off_w * pw))
        ry0 = int(round((yt - off_t) / off_h * ph)) + 26
        rx1 = int(round((xr - off_l) / off_w * pw))
        ry1 = int(round((yb - off_t) / off_h * ph)) + 26
        draw.rectangle([rx0, ry0, rx1, ry1], outline=col, width=2)
        draw.text((rx0 + 6, ry0 + 4), label, fill=col)

    # Orig 1376x768 seam lines
    for sx in (OUTPAINT_PAD / 2016.0, (OUTPAINT_PAD + 1376) / 2016.0):
        px = int(round(sx * pw))
        draw.line([(px, 26), (px, 26 + ph)], fill=(80, 255, 120), width=1)

    draw.text((12, 26 + ph + 6), "RGB Mask Overlay  [Red=Open Sky | Green=Rolling Cloud Sea | Blue=Stained-Glass Lancet Windows]", fill=(230, 235, 245))
    canvas.paste(overlay, (0, 52 + ph))
    canvas.save(out_path)


def write_style_comparison(sprites: dict[str, Image.Image], vanilla_dir: Path, out_path: Path) -> None:
    if not vanilla_dir.exists():
        return
    keys = ["ironclad", "silent", "defect", "necrobinder", "regent"]
    cw, ch = 260, 260
    sheet = Image.new("RGB", (cw * 5, ch * 2 + 52), (24, 28, 38))
    draw = ImageDraw.Draw(sheet)
    draw.text((12, 6), "Top: Official Vanilla STS2 Rest-Site Sprites (from SlayTheSpire2.pck)   |   Bottom: New Lineless Corridor Sprites", fill=(235, 238, 245))
    for i, k in enumerate(keys):
        x0 = i * cw
        vp = vanilla_dir / f"ref_vanilla_{k}.png"
        if vp.exists():
            vim = Image.open(vp).convert("RGB")
            vim.thumbnail((cw - 16, ch - 16), Image.Resampling.LANCZOS)
            sheet.paste(vim, (x0 + (cw - vim.width) // 2, 28 + (ch - vim.height) // 2))
        cell = Image.new("RGBA", (cw, ch), (36, 41, 54, 255))
        if k == "necrobinder":
            n_im = sprites["char_necrobinder"].copy()
            o_im = sprites["char_osty"].copy()
            n_im.thumbnail((155, 200), Image.Resampling.LANCZOS)
            o_im.thumbnail((84, 84), Image.Resampling.LANCZOS)
            cell.alpha_composite(n_im, (14, ch - n_im.height - 26))
            cell.alpha_composite(o_im, (162, ch - o_im.height - 32))
        else:
            sim = sprites[f"char_{k}"].copy()
            sim.thumbnail((cw - 18, ch - 18), Image.Resampling.LANCZOS)
            cell.alpha_composite(sim, ((cw - sim.width) // 2, (ch - sim.height) // 2))
        sheet.paste(cell.convert("RGB"), (x0, 52 + ch))
        draw.text((x0 + 8, 28 + ch + 4), f"Corridor {k}", fill=(210, 224, 245))
    sheet.save(out_path)


def flatten_regent_corridor_perspective(im: Image.Image) -> Image.Image:
    """Relax Regent's steep (~38 deg) isometric throne base into the corridor's low (~15 deg) 1-point pitch.

    Uses zero-mean vertical column-shear with premultiplied alpha so vertical stone edges stay strictly
    plumb, Regent's 4-pointed star mask stays untouched, and the warm terracotta sleeping minion is
    separated and re-composited undistorted flat on the tile beside the lowered throne base.
    """
    arr = np.array(im.convert("RGBA"))
    h, w, _ = arr.shape
    r = arr[:, :, 0].astype(np.float32)
    b = arr[:, :, 2].astype(np.float32)
    a = arr[:, :, 3]
    yy, xx = np.mgrid[0:h, 0:w]

    # Isolate the warm terracotta minion from the cool dark-slate throne base
    minion_core = (a > 10) & (xx > w * 0.62) & (yy > h * 0.78) & ((r - b) > 25.0)
    minion_dil = np.array(Image.fromarray((minion_core * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(9))) > 128
    minion_mask = (a > 10) & (xx > w * 0.60) & (yy > h * 0.77) & (minion_core | (minion_dil & ((r - b) > 6.0)))

    throne_arr = arr.copy()
    minion_arr = np.zeros_like(arr)
    minion_arr[minion_mask] = arr[minion_mask]
    throne_arr[minion_mask] = 0
    # Inpaint the small curved overlap notch along the throne's right-bottom base directly behind the minion
    # so lowering/leveling the minion never reveals a translucent bite between throne stone and minion back.
    if minion_mask.any():
        mx_cols = np.where(minion_mask.any(axis=0))[0]
        for cx_i in mx_cols:
            m_ys = np.where(minion_mask[:, cx_i])[0]
            top_y = int(m_ys.min())
            if top_y > 2 and throne_arr[top_y - 1, cx_i, 3] > 200:
                fill_end = min(h, top_y + 18)
                src_px = throne_arr[max(0, top_y - 3), cx_i].copy()
                for fy in range(top_y, fill_end):
                    # Taper linearly along the throne's rear-right bottom edge
                    throne_arr[fy, cx_i] = src_px

    pad_t, pad_b = 40, 80
    ph = h + pad_t + pad_b
    src = np.zeros((ph, w, 4), dtype=np.float32)
    src[pad_t : pad_t + h] = throne_arr.astype(np.float32)

    ys, xs = np.mgrid[0:ph, 0:w].astype(np.float32)
    u = xs / float(w)
    v = (ys - pad_t) / float(h)
    u_piv = 0.56
    dl = np.maximum(0.0, u_piv - u)
    dr = np.maximum(0.0, u - u_piv)

    # Keep star mask rigid (v < 0.24) while gently flattening armrests & throne base below
    w_v = np.clip((v - 0.20) / 0.50, 0.0, 1.0)
    w_v = w_v * w_v * (3.0 - 2.0 * w_v)
    shift_px = (0.042 - dl * 0.145 - dr * 0.265) * float(h) * w_v

    sy = ys + shift_px
    sy0 = np.clip(np.floor(sy).astype(np.int32), 0, ph - 2)
    frac = (sy - sy0)[..., None]
    valid = (sy >= 0.0) & (sy <= ph - 1.0)

    pm = src.copy()
    pm[:, :, :3] *= pm[:, :, 3:4] / 255.0
    xi = xs.astype(np.int32)
    interp = pm[sy0, xi] * (1.0 - frac) + pm[sy0 + 1, xi] * frac
    a_out = interp[:, :, 3:4]
    rgb_out = np.where(a_out > 0.5, interp[:, :, :3] / np.maximum(a_out / 255.0, 1e-4), 0.0)

    warped = np.zeros_like(src)
    warped[valid, :3] = np.clip(rgb_out[valid], 0.0, 255.0)
    warped[valid, 3] = np.clip(interp[valid, 3], 0.0, 255.0)

    canvas = Image.fromarray(warped.astype(np.uint8), "RGBA")
    if minion_mask.any():
        my, mx = np.where(minion_mask)
        cx = 0.5 * float(mx.min() + mx.max())
        cy = 0.5 * float(my.min() + my.max())
        # Gently level minion (-6 deg CW in PIL) without shearing its segmented body
        m_im = Image.fromarray(minion_arr, "RGBA").rotate(-6.0, resample=Image.Resampling.BICUBIC, center=(cx, cy))
        # Snuggle directly against the lowered right-side throne base height with zero gap
        u_m = cx / float(w)
        dy_m = int(round(-(0.042 - max(0.0, u_m - u_piv) * 0.265) * float(h) * 0.42)) - 2
        m_pad = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
        m_pad.alpha_composite(m_im, (0, pad_t + dy_m))
        canvas = Image.alpha_composite(canvas, m_pad)

    return trim_and_resize(np.array(canvas, dtype=np.float32) / 255.0, max_dim=640, pad_px=10)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--audit-dir",
        type=Path,
        default=Path(r"C:\Users\adner\.gemini\antigravity\brain\61228bbe-2d9b-42ad-922a-ec443fb2b252\scratch\corridor_audit"),
    )
    parser.add_argument(
        "--vanilla-dir",
        type=Path,
        default=Path(r"C:\Users\adner\.gemini\antigravity\brain\61228bbe-2d9b-42ad-922a-ec443fb2b252\scratch\vanilla_rest_sites"),
    )
    args = parser.parse_args()

    OUT_DIR.mkdir(parents=True, exist_ok=True)
    args.audit_dir.mkdir(parents=True, exist_ok=True)

    # 1. Stitch ultrawide plate + RGB sky/cloud/window mask
    plate = stitch_ultrawide_plate()
    plate.save(OUT_DIR / "journey_corridor_rest_site_bg.png", optimize=True)
    print(f"Baked plate: {plate.size}")

    mask = build_sky_mask(plate)
    mask.save(OUT_DIR / "journey_corridor_rest_site_sky_mask.png", optimize=True)
    print(f"Baked sky_mask: {mask.size}")

    # 2. Extract props
    hearth_raw = Image.open(SRC_DIR / "prop_corridor_hearth_raw.png").convert("RGB")
    hearth_rgba = _extract_chroma(hearth_raw, "green", inner_holes=False, key_thresh=0.18, soft_band=0.18)
    hearth_rgba = grade_twilight(hearth_rgba, (0.78, 0.80, 0.86), sat_scale=0.90)
    hearth_im = trim_and_resize(hearth_rgba, max_dim=512, pad_px=8)
    hearth_im.save(OUT_DIR / "corridor_hearth.png", optimize=True)

    hearth_lit = derive_hearth_lit_glow(hearth_im)
    hearth_lit.save(OUT_DIR / "corridor_hearth_lit_glow.png", optimize=True)

    # Remove retired corridor bench textures if present (user requested bare floor under Pillar 3)
    for retired_name in (
        "corridor_bench.png",
        "corridor_bench.png.import",
        "corridor_bench_lit_glow.png",
        "corridor_bench_lit_glow.png.import",
    ):
        retired_path = OUT_DIR / retired_name
        if retired_path.exists():
            retired_path.unlink()

    # 3. Extract all 5 vanilla-style lineless characters (plus split Osty!)
    iron_raw = Image.open(SRC_DIR / "char_ironclad_raw.png").convert("RGB")
    iron_rgba = _extract_chroma(iron_raw, "green", inner_holes=True, key_thresh=0.18, soft_band=0.18)
    iron_rgba = grade_twilight(iron_rgba, (0.90, 0.89, 0.92), highlight_compress=0.06, sat_scale=0.95)
    iron_im = trim_and_resize(iron_rgba, max_dim=540, pad_px=10)
    iron_im.save(OUT_DIR / "char_ironclad.png", optimize=True)

    silent_raw = Image.open(SRC_DIR / "char_silent_raw.png").convert("RGB")
    silent_rgba = _extract_chroma(
        silent_raw, "magenta", inner_holes=True, key_thresh=0.16, soft_band=0.18, extra_bg_fn=_silent_extra_bg
    )
    # Intentionally slightly cooler & calmer shadow tone for pillar-leaning Silent
    silent_rgba = grade_twilight(silent_rgba, (0.82, 0.85, 0.89), highlight_compress=0.08, sat_scale=0.90)
    silent_im = trim_and_resize(silent_rgba, max_dim=600, pad_px=10)
    silent_im.save(OUT_DIR / "char_silent.png", optimize=True)

    defect_raw = Image.open(SRC_DIR / "char_defect_raw.png").convert("RGB")
    defect_rgba = _extract_chroma(defect_raw, "magenta", inner_holes=True, key_thresh=0.18, soft_band=0.18)
    # Softly roll off bright vanilla highlight edges (~16%) so Defect blends seamlessly into cozy dusk & Lights-Out
    defect_rgba = grade_twilight(defect_rgba, (0.86, 0.87, 0.91), highlight_compress=0.16, sat_scale=0.92)
    # Add generous top/bottom/right transparent padding so multi-harmonic cloth-wave cape shader NEVER clips!
    defect_im = trim_and_resize(
        defect_rgba, max_dim=640, pad_px=10, extra_pad_right=24, extra_pad_top=36, extra_pad_bottom=28
    )
    defect_im.save(OUT_DIR / "char_defect.png", optimize=True)

    necro_standing_path = SRC_DIR / "char_necrobinder_standing_raw.png"
    necro_sheet = Image.open(SRC_DIR / "char_necrobinder_osty_raw.png").convert("RGB")
    sw, sh = necro_sheet.size
    split_x = int(sw * 0.54)
    if necro_standing_path.exists():
        necro_raw_im = Image.open(necro_standing_path).convert("RGB")
        necro_rgba = _extract_chroma(necro_raw_im, "green", inner_holes=True, key_thresh=0.18, soft_band=0.18)
    else:
        necro_rgba = _extract_chroma(necro_sheet.crop((0, 0, split_x, sh)), "green", inner_holes=True, key_thresh=0.18, soft_band=0.18)
    necro_rgba = grade_twilight(necro_rgba, (0.88, 0.88, 0.94), highlight_compress=0.10, sat_scale=0.94)
    necro_im = trim_and_resize(necro_rgba, max_dim=580, pad_px=10)
    necro_im.save(OUT_DIR / "char_necrobinder.png", optimize=True)

    osty_rgba = _extract_chroma(necro_sheet.crop((split_x, 0, sw, sh)), "green", inner_holes=True, key_thresh=0.18, soft_band=0.18)
    osty_rgba = grade_twilight(osty_rgba, (0.86, 0.87, 0.93), highlight_compress=0.12, sat_scale=0.92)
    osty_im = trim_and_resize(osty_rgba, max_dim=320, pad_px=10)
    osty_im.save(OUT_DIR / "char_osty.png", optimize=True)

    regent_raw = Image.open(SRC_DIR / "char_regent_raw.png").convert("RGB")
    regent_rgba = _extract_chroma(regent_raw, "green", inner_holes=True, key_thresh=0.18, soft_band=0.18)
    regent_rgba = grade_twilight(regent_rgba, (0.87, 0.88, 0.93), highlight_compress=0.06, sat_scale=0.94)
    regent_im = trim_and_resize(regent_rgba, max_dim=640, pad_px=10)
    regent_im = flatten_regent_corridor_perspective(regent_im)
    regent_im.save(OUT_DIR / "char_regent.png", optimize=True)

    sprites = {
        "corridor_hearth": hearth_im,
        "char_ironclad": iron_im,
        "char_silent": silent_im,
        "char_defect": defect_im,
        "char_necrobinder": necro_im,
        "char_osty": osty_im,
        "char_regent": regent_im,
    }

    # Print normalized key UV coordinates for Defect cape mask & Necrobinder skull crown calibration
    da = np.array(defect_im)[:, :, 3] > 128
    drgb = np.array(defect_im, dtype=np.float32)[:, :, :3] / 255.0
    is_teal = da & ((drgb[:, :, 2] - drgb[:, :, 0]) > 0.08)
    tys, txs = np.where(is_teal)
    print(f"char_defect {defect_im.size}: teal cloth u=[{txs.min()/defect_im.width:.3f}..{txs.max()/defect_im.width:.3f}], v=[{tys.min()/defect_im.height:.3f}..{tys.max()/defect_im.height:.3f}]")
    # Find rightmost brass leg pixel so cape shader never bends Defect's metal boot
    is_brass = da & ((drgb[:, :, 0] - drgb[:, :, 2]) > 0.08) & (np.mgrid[0:defect_im.height, 0:defect_im.width][0] > defect_im.height * 0.45)
    bys, bxs = np.where(is_brass)
    print(f"char_defect lower brass bbox: u=[{bxs.min()/defect_im.width:.3f}..{bxs.max()/defect_im.width:.3f}], v=[{bys.min()/defect_im.height:.3f}..{bys.max()/defect_im.height:.3f}]")

    # Necrobinder skull top bbox
    na = np.array(necro_im)[:, :, 3] > 128
    nrgb = np.array(necro_im, dtype=np.float32)[:, :, :3] / 255.0
    ny_grid, nx_grid = np.mgrid[0:necro_im.height, 0:necro_im.width]
    skull_px = na & (ny_grid < necro_im.height * 0.28) & ((nrgb[:, :, 0] + nrgb[:, :, 1]) > 1.05)
    sys_, sxs_ = np.where(skull_px)
    print(
        f"char_necrobinder {necro_im.size}: skull center_px=({sxs_.mean():.1f}, {sys_.mean():.1f}) "
        f"top_px={sys_.min()} bot_px={sys_.max()} x=[{sxs_.min()}..{sxs_.max()}]"
    )

    # Osty dark wrist cuff bbox
    oa = np.array(osty_im)[:, :, 3] > 128
    orgb = np.array(osty_im, dtype=np.float32)[:, :, :3] / 255.0
    oy_grid, ox_grid = np.mgrid[0:osty_im.height, 0:osty_im.width]
    cuff_px = oa & (oy_grid < osty_im.height * 0.48) & ((orgb[:, :, 0] + orgb[:, :, 1] + orgb[:, :, 2]) < 0.35)
    cys_, cxs_ = np.where(cuff_px)
    print(f"char_osty {osty_im.size}: wrist cuff center_px=({cxs_.mean():.1f}, {cys_.mean():.1f}) y=[{cys_.min()}..{cys_.max()}]")

    # Write manifest.json
    manifest = {
        "concept": "Plan C - The Broken Sky-Bridge Overlook (Act 3 Journey Corridor Rest Site)",
        "style_reference": "Direct Godot 4.5.1 renders of official vanilla SlayTheSpire2.pck *_rest_site.tscn sprites (ZERO card-art boards)",
        "plate": {
            "file": "journey_corridor_rest_site_bg.png",
            "size": [PLATE_W, PLATE_H],
            "aspect": "21:8 (2.625:1 isotropic)",
            "sources": [
                "bg_corridor_skybridge_raw.png (untouched center 1376x768)",
                "bg_corridor_outpaint_left_raw.png (320px left white-band outpaint, 40px cosine feather)",
                "bg_corridor_outpaint_right_raw.png (320px right white-band outpaint, 40px cosine feather)",
            ],
        },
        "sky_mask": {
            "file": "journey_corridor_rest_site_sky_mask.png",
            "size": [PLATE_W, PLATE_H],
            "channels": {"R": "open_sky", "G": "rolling_cloud_sea", "B": "stained_glass_lancet_windows"},
        },
        "sprites": {
            name: {"file": f"{name}.png", "size": [im.width, im.height]}
            for name, im in sprites.items()
        },
        "derived_overlays": {
            "corridor_hearth_lit_glow": [hearth_lit.width, hearth_lit.height],
        },
    }
    (SRC_DIR / "manifest.json").write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8")

    # Diagnostic audits
    write_alpha_audit(sprites, args.audit_dir / "alpha_audit_sheet.png")
    write_plate_audit(plate, mask, args.audit_dir / "plate_mask_audit.png")
    write_style_comparison(sprites, args.vanilla_dir, args.audit_dir / "style_comparison_sheet.png")
    print(f"Wrote audit sheets to {args.audit_dir}")
    for k, im in sprites.items():
        print(f"  {k}: {im.size}")


if __name__ == "__main__":
    main()
