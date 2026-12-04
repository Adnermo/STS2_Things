#!/usr/bin/env python3
"""Optical magenta chroma-key & articulated mechanical part baker for the Parallel Forest Train turrets.

Archives raw masters into `source_assets/backgrounds/journey_train/` and outputs clean RGBA sprites:
  - `images/rooms/journey_train/journey_train_parallel_turret.png` (512x288 composite intact turret)
  - `images/rooms/journey_train/journey_train_parallel_turret_wrecked.png` (512x288 blown-off stump)
  - `images/rooms/journey_train/journey_train_parallel_turret_base.png` (512x288 fixed bolted roof flange & swivel ring)
  - `images/rooms/journey_train/journey_train_parallel_turret_housing.png` (512x288 armored cupola w/ clean mantlet slot & gear socket)
  - `images/rooms/journey_train/journey_train_parallel_turret_mantlet_front.png` (512x288 near curved brass cheek overlapping breech)
  - `images/rooms/journey_train/journey_train_parallel_turret_gear.png` (128x128 centered spoked brass elevation cogwheel)
  - `images/rooms/journey_train/journey_train_parallel_turret_barrel.png` (320x128 0-deg horizontal articulated gun barrel)

Also renders:
  - `build/style_audit/parallel_turret/turret_audit_sheet.png` (matte + roof mount audit)
  - `build/style_audit/parallel_turret/turret_articulation_audit.png` (multi-angle + recoil + yaw rotation audit)
"""

from __future__ import annotations

import math
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
SRC_DIR = ROOT / "source_assets" / "backgrounds" / "journey_train"
OUT_DIR = ROOT / "images" / "rooms" / "journey_train"
AUDIT_DIR = ROOT / "build" / "style_audit" / "parallel_turret"

INTACT_SRC = Path(r"C:\Users\adner\.gemini\antigravity\brain\d5f24ce3-bd22-499b-a2b3-585dfb367059\parallel_turret_intact_raw_v3_1796186638572.jpg")
WRECKED_SRC = Path(r"C:\Users\adner\.gemini\antigravity\brain\d5f24ce3-bd22-499b-a2b3-585dfb367059\parallel_turret_wrecked_raw_v3_1796186643605.jpg")

OUT_W, OUT_H = 512, 288
BASE_Y_PX = 278  # Exact horizontal roof-contact baseline inside 512x288 canvas

# Exact audited mechanical anchor coordinates inside the 512x288 intact composite canvas:
SWIVEL_SEAM_Y = 220
SWIVEL_CENTER_X = 309.0
GEAR_CENTER = (328.0, 167.5)
GEAR_OUTER_RADIUS = 34.5
TRUNNION_PIVOT = (230.0, 134.0)
MUZZLE_CENTER = (14.0, 190.0)
SIGHT_LAMP_POS = (206.0, 75.0)

BARREL_CANVAS_W, BARREL_CANVAS_H = 320, 128
BARREL_PIVOT_IN_CANVAS = (260.0, 64.0)
GEAR_CANVAS_SIZE = 128


def measure_magenta_key(rgb: np.ndarray) -> np.ndarray:
    h, w, _ = rgb.shape
    strips = np.concatenate(
        [
            rgb[: max(8, h // 16), :, :].reshape(-1, 3),
            rgb[h - max(8, h // 16) :, :, :].reshape(-1, 3),
            rgb[:, : max(8, w // 20), :].reshape(-1, 3),
            rgb[:, w - max(8, w // 20) :, :].reshape(-1, 3),
        ],
        axis=0,
    )
    r, g, b = strips[:, 0], strips[:, 1], strips[:, 2]
    excess = np.minimum(r, b) - g
    sel = excess > 85.0
    if np.count_nonzero(sel) >= 64:
        return np.median(strips[sel], axis=0).astype(np.float32)
    return np.array([255.0, 0.0, 255.0], dtype=np.float32)


def bleed_rgb_into_transparent(rgba: np.ndarray, steps: int = 8) -> np.ndarray:
    h, w, _ = rgba.shape
    alpha = rgba[:, :, 3].astype(np.float32)
    solid = alpha >= 140.0
    bleed = rgba[:, :, :3].astype(np.float32).copy()
    filled = solid.copy()
    for _ in range(steps):
        pad_c = np.pad(bleed, ((1, 1), (1, 1), (0, 0)), mode="edge")
        pad_f = np.pad(filled, ((1, 1), (1, 1)), mode="constant", constant_values=False)
        acc = np.zeros_like(bleed)
        cnt = np.zeros((h, w), dtype=np.float32)
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (-1, 1), (1, -1), (1, 1)):
            sl_c = pad_c[1 + dy : 1 + dy + h, 1 + dx : 1 + dx + w]
            sl_f = pad_f[1 + dy : 1 + dy + h, 1 + dx : 1 + dx + w].astype(np.float32)
            acc += sl_c * sl_f[:, :, None]
            cnt += sl_f
        upd = (~filled) & (cnt > 0.0)
        if not np.any(upd):
            break
        bleed = np.where(upd[:, :, None], acc / np.maximum(cnt[:, :, None], 1.0), bleed)
        filled = filled | upd

    out = np.zeros_like(rgba)
    out[:, :, :3] = np.round(np.clip(bleed, 0.0, 255.0)).astype(np.uint8)
    out[:, :, 3] = rgba[:, :, 3]
    return out


def extract_magenta_rgba(img: Image.Image) -> np.ndarray:
    rgb = np.asarray(img.convert("RGB"), dtype=np.float32)
    h, w, _ = rgb.shape
    key = measure_magenta_key(rgb)
    r, g, b = rgb[:, :, 0], rgb[:, :, 1], rgb[:, :, 2]

    key_excess = np.minimum(r, b) - g
    dist_key = np.sqrt((r - key[0]) ** 2 + (g - key[1]) ** 2 + (b - key[2]) ** 2)

    pure_bg = (key_excess > 110.0) & (dist_key < 130.0)
    ext = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()

    for x in range(w):
        for y in (0, h - 1):
            if pure_bg[y, x] and not ext[y, x]:
                ext[y, x] = True
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if pure_bg[y, x] and not ext[y, x]:
                ext[y, x] = True
                q.append((y, x))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not ext[ny, nx] and pure_bg[ny, nx]:
                ext[ny, nx] = True
                q.append((ny, nx))

    interior_magenta = (key_excess > 125.0) & (dist_key < 115.0)
    bg_mask = ext | interior_magenta

    near_bg = bg_mask.copy()
    for _ in range(3):
        padded = np.pad(near_bg, 1, mode="constant", constant_values=True)
        near_bg = (
            near_bg
            | padded[:-2, 1:-1]
            | padded[2:, 1:-1]
            | padded[1:-1, :-2]
            | padded[1:-1, 2:]
        )
    fringe = near_bg & (~bg_mask)

    alpha = np.where(bg_mask, 0.0, 255.0).astype(np.float32)
    fringe_alpha = np.clip((118.0 - key_excess) / 108.0, 0.0, 1.0) * 255.0
    alpha = np.where(fringe & (key_excess > 14.0), fringe_alpha, alpha)
    alpha = np.where(alpha < 18.0, 0.0, alpha)

    clean_rgb = rgb.copy()
    spill = np.maximum(0.0, np.minimum(r, b) - g)
    despill_mask = (fringe | (spill > 24.0)) & (alpha > 0.0)
    if np.any(despill_mask):
        a_norm = np.clip(alpha / 255.0, 0.08, 1.0)
        unmixed = np.clip((rgb - (1.0 - a_norm[:, :, None]) * key[None, None, :]) / a_norm[:, :, None], 0.0, 255.0)
        ur, ug, ub = unmixed[:, :, 0], unmixed[:, :, 1], unmixed[:, :, 2]
        rem_excess = np.maximum(0.0, np.minimum(ur, ub) - ug)
        unmixed[:, :, 0] = np.clip(ur - rem_excess * 0.72, 0.0, 255.0)
        unmixed[:, :, 2] = np.clip(ub - rem_excess * 0.85, 0.0, 255.0)
        clean_rgb = np.where(despill_mask[:, :, None], unmixed, clean_rgb)

    out = np.zeros((h, w, 4), dtype=np.uint8)
    out[:, :, :3] = np.round(np.clip(clean_rgb, 0.0, 255.0)).astype(np.uint8)
    out[:, :, 3] = np.round(np.clip(alpha, 0.0, 255.0)).astype(np.uint8)
    return bleed_rgb_into_transparent(out, steps=8)


def crop_and_place(rgba: np.ndarray, target_h: int, center_x_frac: float = 0.50) -> tuple[Image.Image, dict]:
    alpha = rgba[:, :, 3]
    ys, xs = np.nonzero(alpha > 20)
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    cropped = Image.fromarray(rgba[y0:y1, x0:x1], mode="RGBA")

    cw, ch = cropped.size
    scale = target_h / float(ch)
    nw = max(16, int(round(cw * scale)))
    nh = max(16, int(round(ch * scale)))
    if nw > OUT_W - 20:
        scale = (OUT_W - 20) / float(cw)
        nw = max(16, int(round(cw * scale)))
        nh = max(16, int(round(ch * scale)))

    resized = cropped.resize((nw, nh), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (OUT_W, OUT_H), (0, 0, 0, 0))
    px = int(round(OUT_W * center_x_frac - nw * 0.5))
    px = max(8, min(OUT_W - nw - 8, px))
    py = BASE_Y_PX - nh
    canvas.paste(resized, (px, py), resized)

    arr = np.asarray(canvas)
    oys, oxs = np.nonzero(arr[:, :, 3] > 80)
    left_x = int(oxs.min())
    left_ys = oys[oxs <= left_x + 6]
    muzzle_y = float(np.median(left_ys)) if len(left_ys) else py + nh * 0.5
    return canvas, {
        "bbox": (px, py, nw, nh),
        "muzzle_uv": (round(left_x / OUT_W, 4), round(muzzle_y / OUT_H, 4)),
        "base_uv_y": round(BASE_Y_PX / OUT_H, 4),
    }


def make_polygon_mask(w: int, h: int, pts: list[tuple[float, float]]) -> np.ndarray:
    m = Image.new("L", (w, h), 0)
    ImageDraw.Draw(m).polygon(pts, fill=255)
    return np.asarray(m) > 127


def bake_articulated_parts(intact: Image.Image) -> tuple[dict[str, Image.Image], dict]:
    """Segments the 512x288 intact turret into 5 mechanically grounded, pixel-matched layers."""
    src = np.asarray(intact.convert("RGBA"))
    h, w, _ = src.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)

    # -------------------------------------------------------------------------
    # 1) FIXED ROOF PEDESTAL & SWIVEL TURNTABLE BASE (y >= 218, strictly pedestal width above collar!)
    # -------------------------------------------------------------------------
    base_arr = np.zeros_like(src)
    base_arr[SWIVEL_SEAM_Y - 2 :, :, :] = src[SWIVEL_SEAM_Y - 2 :, :, :]
    # Clear any upper-cupola bottom trim sticking out past the cylindrical swivel column (x = 228..388, y < 248)
    pedestal_overhang = (yy < 248) & ((xx < 230) | (xx > 388))
    base_arr[pedestal_overhang] = 0
    # Darken the top 2px tucked lip so the upper cupola casts a natural contact shadow onto the swivel collar
    lip_mask = (yy >= SWIVEL_SEAM_Y - 2) & (yy <= SWIVEL_SEAM_Y + 2) & (base_arr[:, :, 3] > 20)
    base_arr[:, :, :3] = np.where(
        lip_mask[:, :, None],
        np.round(base_arr[:, :, :3].astype(np.float32) * 0.62).astype(np.uint8),
        base_arr[:, :, :3],
    )
    base_img = Image.fromarray(bleed_rgb_into_transparent(base_arr, steps=6), mode="RGBA")

    # -------------------------------------------------------------------------
    # 2) SPOKED BRASS ELEVATION COGWHEEL (128x128 centered at (64, 64))
    # -------------------------------------------------------------------------
    gx, gy = GEAR_CENTER
    dist_g = np.sqrt((xx - gx) ** 2 + (yy - gy) ** 2)
    r_col = src[:, :, 0].astype(np.float32)
    g_col = src[:, :, 1].astype(np.float32)
    b_col = src[:, :, 2].astype(np.float32)
    # Distinguish warm brass cogwheel pixels (R > B + 10) from dark cool-slate housing plate behind spokes!
    warmth = r_col - b_col
    luma = 0.299 * r_col + 0.587 * g_col + 0.114 * b_col
    is_brass_gear = (dist_g <= GEAR_OUTER_RADIUS) & (
        (warmth > 10.0)
        | ((dist_g <= 11.5) & (luma > 34.0))  # center hub & inner bevel shadow
        | ((dist_g >= 24.5) & (dist_g <= 33.8) & (warmth > 5.0) & (luma > 30.0))  # outer rim / dark tooth edges
    )
    # Clean 1px soft anti-aliased edge around brass cogwheel silhouette
    gear_alpha = np.where(is_brass_gear, 255.0, 0.0).astype(np.float32)
    # Soften boundary where warmth transitions smoothly (between 4 and 13)
    soft_zone = (dist_g <= GEAR_OUTER_RADIUS) & (~is_brass_gear) & (warmth > 4.0) & (luma > 28.0)
    gear_alpha = np.where(soft_zone, np.clip((warmth - 4.0) / 8.0, 0.0, 1.0) * 185.0, gear_alpha)

    gear_full = np.zeros_like(src)
    gear_full[:, :, :3] = src[:, :, :3]
    gear_full[:, :, 3] = np.round(gear_alpha).astype(np.uint8)
    gear_full = bleed_rgb_into_transparent(gear_full, steps=6)

    # Extract 128x128 centered precisely on GEAR_CENTER (328.0, 167.5)
    gear_canvas = Image.new("RGBA", (GEAR_CANVAS_SIZE, GEAR_CANVAS_SIZE), (0, 0, 0, 0))
    crop_half = 44
    x0 = int(round(gx)) - crop_half
    y0 = int(round(gy)) - crop_half
    sub = Image.fromarray(gear_full[y0 : y0 + crop_half * 2, x0 : x0 + crop_half * 2], mode="RGBA")
    # Sub-pixel translate so exact GEAR_CENTER lands at (64.0, 64.0)
    dx_sub = (GEAR_CANVAS_SIZE * 0.5) - (gx - x0)
    dy_sub = (GEAR_CANVAS_SIZE * 0.5) - (gy - y0)
    gear_placed = Image.new("RGBA", (GEAR_CANVAS_SIZE, GEAR_CANVAS_SIZE), (0, 0, 0, 0))
    gear_placed.paste(sub, (0, 0), sub)
    gear_placed = gear_placed.transform(
        (GEAR_CANVAS_SIZE, GEAR_CANVAS_SIZE),
        Image.Transform.AFFINE,
        (1.0, 0.0, -dx_sub, 0.0, 1.0, -dy_sub),
        resample=Image.Resampling.BICUBIC,
    )
    gear_img = Image.fromarray(bleed_rgb_into_transparent(np.asarray(gear_placed), steps=6), mode="RGBA")

    # -------------------------------------------------------------------------
    # 3) ARTICULATED HORIZONTAL GUN BARREL (320x128, pivot at (260, 64), 0 deg LEFT)
    # -------------------------------------------------------------------------
    px_t, py_t = TRUNNION_PIVOT
    mx_t, my_t = MUZZLE_CENTER
    # Current barrel vector points DOWN-LEFT: dx = -216, dy = +56 -> angle below horizontal = +14.53 deg
    barrel_dx = mx_t - px_t
    barrel_dy = my_t - py_t
    barrel_len = math.hypot(barrel_dx, barrel_dy)
    barrel_down_deg = math.degrees(math.atan2(barrel_dy, -barrel_dx))

    # Build exact mask for the barrel + under-barrel gas piston + dark breech cradle inside the mantlet slot
    # Keep ALL solid pixels left of x=174 (pure barrel & flash suppressor), plus the barrel & piston entering
    # the curved front armor between x=174 and x=240 (cleanly following the curved right edge of the slot!)
    barrel_poly = [
        (4.0, 150.0),
        (174.0, 130.0),
        (234.0, 114.0),
        (244.0, 126.0),
        (234.0, 164.0),
        (216.0, 194.0),
        (140.0, 212.0),
        (4.0, 214.0),
    ]
    barrel_mask = make_polygon_mask(w, h, barrel_poly) & (src[:, :, 3] > 18)

    # Barrel axis unit vector (u along barrel left-down, v perpendicular: flip so +v points DOWN!)
    ux = barrel_dx / barrel_len
    uy = barrel_dy / barrel_len
    vx = uy
    vy = -ux
    rel_x = xx - px_t
    rel_y = yy - py_t
    along = rel_x * ux + rel_y * uy  # 0 at trunnion, +223 at muzzle
    perp = rel_x * vx + rel_y * vy   # negative = ABOVE barrel, positive = BELOW barrel (gas piston is at +14..+24)

    # Precise tight corridor along barrel & under-barrel gas piston inside the cupola zone (along < 68):
    in_cupola = along < 68.0
    tight_corridor = (perp >= -17.5) & (perp <= 23.0) & (along >= -14.0)
    barrel_mask = barrel_mask & ((~in_cupola) | tight_corridor)

    barrel_cut = np.zeros_like(src)
    barrel_cut[barrel_mask] = src[barrel_mask]
    barrel_cut = bleed_rgb_into_transparent(barrel_cut, steps=6)

    # Rotate barrel CLOCKWISE by +barrel_down_deg around TRUNNION_PIVOT so it lies DEAD HORIZONTAL pointing LEFT (-X),
    # and place TRUNNION_PIVOT directly onto BARREL_PIVOT_IN_CANVAS = (260, 64) in 320x128!
    rad = math.radians(-barrel_down_deg)
    cos_a = math.cos(rad)
    sin_a = math.sin(rad)
    cx_o, cy_o = BARREL_PIVOT_IN_CANVAS
    a_mat = (
        cos_a,
        -sin_a,
        px_t - cos_a * cx_o + sin_a * cy_o,
        sin_a,
        cos_a,
        py_t - sin_a * cx_o - cos_a * cy_o,
    )
    barrel_rot = Image.fromarray(barrel_cut, mode="RGBA").transform(
        (BARREL_CANVAS_W, BARREL_CANVAS_H),
        Image.Transform.AFFINE,
        a_mat,
        resample=Image.Resampling.BICUBIC,
    )

    # Trim any stray dark cupola-edge specks below the gas piston rod (y > 86 for x > 158)
    brot_arr = np.asarray(barrel_rot).copy()
    byy, bxx = np.mgrid[0:BARREL_CANVAS_H, 0:BARREL_CANVAS_W]
    stray_under_piston = (bxx > 154) & (byy > 83)
    brot_arr[stray_under_piston] = 0
    barrel_rot = Image.fromarray(brot_arr, mode="RGBA")

    # Paint a machined dark gun-steel cylindrical breech extension + continuous gas piston rod BEHIND extracted barrel!
    breech_bg = Image.new("RGBA", (BARREL_CANVAS_W, BARREL_CANVAS_H), (0, 0, 0, 0))
    bd = ImageDraw.Draw(breech_bg)
    # Continuous under-barrel gas cylinder connecting cleanly from the front collar right into the receiver block
    bd.rectangle([146, 75, 258, 82], fill=(38, 43, 47, 255), outline=(18, 20, 22, 255), width=1)
    bd.line([(148, 77), (256, 77)], fill=(76, 84, 90, 255), width=1)
    # Cylindrical breech block extending 32px past trunnion (stays safely nested behind MantletFront during recoil!)
    bd.rounded_rectangle([244, 48, 294, 80], radius=12, fill=(44, 49, 53, 255), outline=(22, 25, 28, 255), width=2)
    bd.rectangle([250, 52, 286, 58], fill=(72, 79, 84, 255))
    bd.rectangle([250, 72, 286, 77], fill=(28, 31, 34, 255))
    bd.ellipse([253, 57, 267, 71], fill=(116, 94, 52, 255), outline=(32, 28, 22, 255), width=2)
    breech_bg.alpha_composite(barrel_rot)
    barrel_arr = bleed_rgb_into_transparent(np.asarray(breech_bg), steps=6)
    barrel_img = Image.fromarray(barrel_arr, mode="RGBA")

    # Measure exact horizontal muzzle tip in 320x128 barrel canvas
    b_ys, b_xs = np.nonzero(barrel_arr[:, :, 3] > 80)
    b_left = int(b_xs.min())
    b_muzzle_y = float(np.median(b_ys[b_xs <= b_left + 6]))

    # -------------------------------------------------------------------------
    # 4) ARMORED CUPOLA HOUSING (512x288, y <= 220, barrel & gear cleanly removed & inpainted!)
    # -------------------------------------------------------------------------
    housing = src.copy()
    housing[SWIVEL_SEAM_Y:, :, :] = 0  # Remove fixed pedestal below swivel seam

    # Remove protruding barrel & gas piston rod completely outside the cupola silhouette!
    cupola_outer_poly = [
        (214.0, 60.0),
        (290.0, 58.0),
        (465.0, 58.0),
        (465.0, 220.0),
        (172.0, 220.0),
        (175.0, 152.0),
        (192.0, 118.0),
        (194.0, 60.0),
    ]
    inside_cupola_all = make_polygon_mask(w, h, cupola_outer_poly)
    housing[~inside_cupola_all] = 0

    # Rebuild the clean dark vertical gun mantlet slot (x=206..240, y=98..194) and left steel armor cheek (x=175..206)
    # everywhere the original barrel OR under-barrel gas piston crossed the cupola front!
    slot_poly = [
        (225.0, 97.0),
        (246.0, 97.0),
        (236.0, 146.0),
        (231.0, 195.0),
        (206.0, 195.0),
        (209.0, 146.0),
    ]
    slot_mask = make_polygon_mask(w, h, slot_poly)

    # Full barrel + gas-rod erase corridor inside the front cupola cheek (perp in [-20, +34])
    erase_barrel_in_cupola = (
        inside_cupola_all
        & (xx >= 172.0)
        & (xx <= 244.0)
        & (yy >= 116.0)
        & (yy <= 195.0)
        & (perp >= -20.0)
        & (perp <= 34.0)
    )
    for y in range(116, 196):
        for x in range(173, 244):
            if not erase_barrel_in_cupola[y, x]:
                continue
            if slot_mask[y, x]:
                depth_shade = 0.85 + 0.15 * math.sin((y - 100) * 0.08)
                housing[y, x] = (
                    int(20 * depth_shade),
                    int(23 * depth_shade),
                    int(26 * depth_shade),
                    255,
                )
            else:
                # Sample untouched clean vertical cupola armor cheek/brass rib from row 198 below!
                ref_y = 198
                # Follow the gentle vertical-to-curved cheek profile upward
                curve_dx = int(round(max(0.0, (152.0 - y) * 0.42)))
                rx = max(175, min(207, x - curve_dx))
                if src[ref_y, rx, 3] > 200:
                    housing[y, x] = src[ref_y, rx]
                else:
                    housing[y, x] = (54, 60, 64, 255)

    # Cleanly paint the recessed dark-steel side plate behind the removed spoked brass cogwheel!
    gear_recess = (dist_g <= GEAR_OUTER_RADIUS + 0.5) & (housing[:, :, 3] > 100)
    # Sample authentic clean steel plate gradient from just left/above the gear (x=286..294, y=135..200)
    for y in range(int(gy - GEAR_OUTER_RADIUS - 2), int(gy + GEAR_OUTER_RADIUS + 3)):
        row_ref = src[y, 286:293, :3].astype(np.float32)
        base_col = np.median(row_ref, axis=0) if len(row_ref) else np.array([52.0, 57.0, 60.0])
        for x in range(int(gx - GEAR_OUTER_RADIUS - 2), int(gx + GEAR_OUTER_RADIUS + 3)):
            if not gear_recess[y, x]:
                continue
            d = math.hypot(x - gx, y - gy)
            # Subtle recessed contact shadow ring inside the gear footprint so the spinning brass cog pops with depth!
            ao = 0.68 if d < 28.0 else (0.76 + 0.24 * (d - 28.0) / 7.0)
            if d < 7.5:
                # Central steel axle pin
                c = np.array([34.0, 38.0, 42.0])
            else:
                c = base_col * ao
            housing[y, x, :3] = np.round(np.clip(c, 0, 255)).astype(np.uint8)
            housing[y, x, 3] = 255

    housing_img = Image.fromarray(bleed_rgb_into_transparent(housing, steps=6), mode="RGBA")

    # -------------------------------------------------------------------------
    # 5) FRONT CURVED BRASS MANTLET CHEEK LIP (512x288) — sits IN FRONT of pivoting breech!
    # -------------------------------------------------------------------------
    # Cuts cleanly along the right/near curved brass rib flanking the gun slot (x=226..278, y=88..214)
    # so the barrel pivots & recoils BEHIND this armor arch like a real armored turret slot!
    mantlet_poly = [
        (252.0, 74.0),
        (288.0, 74.0),
        (264.0, 146.0),
        (256.0, 214.0),
        (225.0, 214.0),
        (228.0, 165.0),
        (235.0, 126.0),
        (244.0, 96.0),
    ]
    mantlet_mask = make_polygon_mask(w, h, mantlet_poly) & (src[:, :, 3] > 40) & (~barrel_mask)
    mantlet_arr = np.zeros_like(src)
    mantlet_arr[mantlet_mask] = src[mantlet_mask]
    mantlet_img = Image.fromarray(bleed_rgb_into_transparent(mantlet_arr, steps=4), mode="RGBA")

    parts = {
        "base": base_img,
        "housing": housing_img,
        "mantlet_front": mantlet_img,
        "gear": gear_img,
        "barrel": barrel_img,
    }
    meta = {
        "swivel_center_uv": (round(SWIVEL_CENTER_X / OUT_W, 4), round(SWIVEL_SEAM_Y / OUT_H, 4)),
        "gear_center_uv": (round(GEAR_CENTER[0] / OUT_W, 4), round(GEAR_CENTER[1] / OUT_H, 4)),
        "trunnion_uv": (round(TRUNNION_PIVOT[0] / OUT_W, 4), round(TRUNNION_PIVOT[1] / OUT_H, 4)),
        "sight_lamp_uv": (round(SIGHT_LAMP_POS[0] / OUT_W, 4), round(SIGHT_LAMP_POS[1] / OUT_H, 4)),
        "barrel_canvas": (BARREL_CANVAS_W, BARREL_CANVAS_H),
        "barrel_pivot_uv": (round(BARREL_PIVOT_IN_CANVAS[0] / BARREL_CANVAS_W, 4), round(BARREL_PIVOT_IN_CANVAS[1] / BARREL_CANVAS_H, 4)),
        "barrel_muzzle_uv": (round(b_left / BARREL_CANVAS_W, 4), round(b_muzzle_y / BARREL_CANVAS_H, 4)),
        "barrel_length_px": round(BARREL_PIVOT_IN_CANVAS[0] - b_left, 2),
        "source_barrel_down_deg": round(barrel_down_deg, 2),
    }
    return parts, meta


def compose_articulated_preview(
    parts: dict[str, Image.Image],
    pitch_down_deg: float,
    recoil_px: float = 0.0,
    flip_right: bool = False,
) -> Image.Image:
    """Renders the 5-layer articulated turret at any elevation, recoil, and facing for visual QA."""
    canvas = Image.new("RGBA", (OUT_W, OUT_H), (0, 0, 0, 0))
    canvas.alpha_composite(parts["base"])

    upper = Image.new("RGBA", (OUT_W, OUT_H), (0, 0, 0, 0))
    upper.alpha_composite(parts["housing"])

    # Rotating brass elevation gear (proportional 3.2x rotation to barrel pitch!)
    gear_rot = parts["gear"].rotate(-pitch_down_deg * 3.2, resample=Image.Resampling.BICUBIC)
    upper.alpha_composite(
        gear_rot,
        (int(round(GEAR_CENTER[0] - GEAR_CANVAS_SIZE * 0.5)), int(round(GEAR_CENTER[1] - GEAR_CANVAS_SIZE * 0.5))),
    )

    # Articulated barrel: slide coaxially (+recoil_px toward breech) then rotate CCW (down-left) by pitch_down_deg!
    barrel_src = parts["barrel"]
    bx_piv, by_piv = BARREL_PIVOT_IN_CANVAS
    # Pitch down-left by pitch_down_deg -> in Y-down image coords, rotate CCW = negative CW angle
    rad = math.radians(-pitch_down_deg)
    # PIL affine maps output (ox, oy) in 512x288 -> input (ix, iy) in 320x128:
    # A point at (ix, iy) shifted by (+recoil_px, 0) around (bx_piv, by_piv) maps to:
    # ox = tx + cos(rad)*(ix - bx_piv + recoil_px) - sin(rad)*(iy - by_piv)
    # oy = ty + sin(rad)*(ix - bx_piv + recoil_px) + cos(rad)*(iy - by_piv)
    # Inverting:
    tx, ty = TRUNNION_PIVOT
    cos_inv = math.cos(-rad)
    sin_inv = math.sin(-rad)
    a_mat = (
        cos_inv,
        -sin_inv,
        bx_piv - recoil_px - cos_inv * tx + sin_inv * ty,
        sin_inv,
        cos_inv,
        by_piv - sin_inv * tx - cos_inv * ty,
    )
    barrel_placed = barrel_src.transform(
        (OUT_W, OUT_H),
        Image.Transform.AFFINE,
        a_mat,
        resample=Image.Resampling.BICUBIC,
    )
    upper.alpha_composite(barrel_placed)
    upper.alpha_composite(parts["mantlet_front"])

    if flip_right:
        # Mirror upper cupola cleanly around SWIVEL_CENTER_X (309.0)
        mirrored = upper.transform(
            (OUT_W, OUT_H),
            Image.Transform.AFFINE,
            (-1.0, 0.0, 2.0 * SWIVEL_CENTER_X, 0.0, 1.0, 0.0),
            resample=Image.Resampling.BICUBIC,
        )
        upper = mirrored

    canvas.alpha_composite(upper)
    return canvas


def build_articulation_audit_sheet(parts: dict[str, Image.Image]) -> Path:
    AUDIT_DIR.mkdir(parents=True, exist_ok=True)
    sheet = Image.new("RGBA", (1560, 1180), (24, 30, 34, 255))
    draw = ImageDraw.Draw(sheet)

    # Row 1: Isolated component parts
    row1 = [
        ("BASE (Fixed Pedestal)", parts["base"]),
        ("HOUSING (Clean Slot & Socket)", parts["housing"]),
        ("MANTLET FRONT LIP", parts["mantlet_front"]),
    ]
    for idx, (label, img) in enumerate(row1):
        ox = 20 + idx * 510
        tile = Image.new("RGBA", (490, 276), (34, 42, 46, 255))
        tile.alpha_composite(img.resize((490, 276), Image.Resampling.LANCZOS))
        sheet.paste(tile, (ox, 28))
        draw.text((ox + 8, 8), label, fill=(220, 235, 240, 255))

    # Gear + Horizontal Barrel closeups
    gear_tile = Image.new("RGBA", (240, 240), (34, 42, 46, 255))
    gear_tile.alpha_composite(parts["gear"].resize((200, 200), Image.Resampling.LANCZOS), (20, 20))
    sheet.paste(gear_tile, (20, 336))
    draw.text((28, 316), "GEAR (128x128 centered)", fill=(245, 215, 130, 255))

    barrel_tile = Image.new("RGBA", (640, 240), (34, 42, 46, 255))
    b_res = parts["barrel"].resize((600, 240), Image.Resampling.LANCZOS)
    barrel_tile.alpha_composite(b_res, (20, 0))
    bd = ImageDraw.Draw(barrel_tile)
    piv_x = 20 + int(600 * BARREL_PIVOT_IN_CANVAS[0] / BARREL_CANVAS_W)
    bd.ellipse([piv_x - 5, 115, piv_x + 5, 125], outline=(0, 255, 255, 255), width=2)
    sheet.paste(barrel_tile, (280, 336))
    draw.text((288, 316), "BARREL (320x128 0-deg horizontal, cyan=trunnion pivot)", fill=(245, 215, 130, 255))

    # Right side of Row 2: Live flipped RIGHT preview!
    flipped = compose_articulated_preview(parts, pitch_down_deg=42.0, recoil_px=0.0, flip_right=True)
    flip_tile = Image.new("RGBA", (580, 260), (38, 48, 42, 255))
    flip_tile.alpha_composite(flipped.resize((462, 260), Image.Resampling.LANCZOS), (58, 0))
    sheet.paste(flip_tile, (950, 336))
    draw.text((958, 316), "SWIVELED RIGHT (+42 deg down-right)", fill=(160, 255, 190, 255))

    # Row 3 & 4: Full elevation sweep + recoil verification!
    poses = [
        ("Pitch +8 deg (Up)", -8.0, 0.0),
        ("Pitch -15 deg (Neutral)", 15.0, 0.0),
        ("Pitch -38 deg (P1 Far Left)", 38.0, 0.0),
        ("Pitch -52 deg (P2 Mid + Recoil)", 52.0, 24.0),
        ("Pitch -64 deg (P3 Close)", 64.0, 0.0),
        ("Pitch -74 deg (P4 Steep)", 74.0, 0.0),
    ]
    for i, (label, deg, rec) in enumerate(poses):
        r = i // 3
        c = i % 3
        ox = 20 + c * 510
        oy = 626 + r * 278
        comp = compose_articulated_preview(parts, pitch_down_deg=deg, recoil_px=rec, flip_right=False)
        tile = Image.new("RGBA", (490, 254), (36, 46, 44, 255))
        # Draw target aiming ray from trunnion to prove 100% collinear barrel alignment!
        td = ImageDraw.Draw(tile)
        sx = 490.0 / OUT_W
        sy = 254.0 / OUT_H
        tx = TRUNNION_PIVOT[0] * sx
        ty = TRUNNION_PIVOT[1] * sy
        rad = math.radians(deg)
        ex = tx - math.cos(rad) * 260.0
        ey = ty + math.sin(rad) * 260.0
        tile.alpha_composite(comp.resize((490, 254), Image.Resampling.LANCZOS))
        td.line([(tx, ty), (ex, ey)], fill=(255, 110, 60, 170), width=2)
        sheet.paste(tile, (ox, oy))
        draw.text((ox + 8, oy - 18), label, fill=(255, 220, 145, 255))

    out_path = AUDIT_DIR / "turret_articulation_audit.png"
    sheet.convert("RGB").save(out_path)
    return out_path


def build_audit_sheet(intact: Image.Image, wrecked: Image.Image) -> Path:
    AUDIT_DIR.mkdir(parents=True, exist_ok=True)
    car_path = OUT_DIR / "journey_train_parallel_car_passenger.png"
    car = Image.open(car_path).convert("RGBA")

    sheet = Image.new("RGBA", (1280, 900), (24, 30, 32, 255))
    dark_bg = Image.new("RGBA", (512, 288), (28, 34, 36, 255))
    dark_bg.alpha_composite(intact)
    sheet.paste(dark_bg, (60, 30))

    light_bg = Image.new("RGBA", (512, 288), (235, 232, 224, 255))
    light_bg.alpha_composite(intact)
    sheet.paste(light_bg, (640, 30))

    dark_w = Image.new("RGBA", (512, 288), (28, 34, 36, 255))
    dark_w.alpha_composite(wrecked)
    sheet.paste(dark_w, (60, 336))

    light_w = Image.new("RGBA", (512, 288), (235, 232, 224, 255))
    light_w.alpha_composite(wrecked)
    sheet.paste(light_w, (640, 336))

    car_s = car.resize((620, int(round(car.height * 620 / car.width))), Image.Resampling.LANCZOS)
    turret_s = intact.resize((164, 92), Image.Resampling.LANCZOS)
    wreck_s = wrecked.resize((164, 92), Image.Resampling.LANCZOS)
    sheet.alpha_composite(car_s, (40, 628))
    sheet.alpha_composite(turret_s, (40 + 228, 628 + int(car_s.height * 0.146) - 88))
    sheet.alpha_composite(car_s, (660, 628))
    sheet.alpha_composite(wreck_s, (660 + 228, 628 + int(car_s.height * 0.146) - 88))

    out_path = AUDIT_DIR / "turret_audit_sheet.png"
    sheet.convert("RGB").save(out_path)
    return out_path


def _sample_clean_steel_patch(src: np.ndarray) -> np.ndarray:
    """Harvests a seamless tileable hand-painted gunmetal steel swatch from the approved intact turret."""
    # Clean riveted steel plate region (x=284..348, y=104..136 and y=194..206) + upper flank (x=354..396, y=76..112)
    # Build a rich 128x224 hand-painted steel tile directly from the real painted gunmetal pixels!
    rng = np.random.default_rng(20261202)
    patch_a = src[76:112, 354:396, :3].astype(np.float32)  # 36x42 clean dark slate upper panel
    patch_b = src[108:132, 286:344, :3].astype(np.float32)  # 24x58 slightly brighter curved steel
    med_steel = np.median(np.vstack([patch_a.reshape(-1, 3), patch_b.reshape(-1, 3)]), axis=0)
    # Slight cool blue-slate lift to harmonize with the parallel train carriages under canopy lighting
    base_rgb = np.clip(med_steel * np.array([1.22, 1.28, 1.34]) + np.array([6.0, 9.0, 13.0]), 0, 255)

    h, w = 224, 128
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    # Smooth vertical matte gouache lighting gradient (brighter curved upper shoulder, deeper riveted belly)
    v = yy / float(h - 1)
    vert_grad = 1.18 - 0.34 * (v ** 1.15) + 0.14 * np.exp(-((v - 0.14) / 0.12) ** 2)
    # Organic painterly dry-brush horizontal/diagonal streaks (zero sterile flat digital fill!)
    n_coarse = rng.normal(0.0, 1.0, (16, 16)).astype(np.float32)
    n_med = rng.normal(0.0, 1.0, (48, 32)).astype(np.float32)
    coarse_up = np.asarray(Image.fromarray(n_coarse).resize((w, h), Image.Resampling.BICUBIC), dtype=np.float32)
    med_up = np.asarray(Image.fromarray(n_med).resize((w, h), Image.Resampling.BICUBIC), dtype=np.float32)
    brush = 1.0 + coarse_up * 0.045 + med_up * 0.028

    # Subtle weathered vertical plate stain near bottom brass skirt
    skirt_ao = 1.0 - 0.24 * np.clip((v - 0.82) / 0.18, 0.0, 1.0)
    rgb = base_rgb[None, None, :] * (vert_grad * brush * skirt_ao)[:, :, None]
    # Add subtle cool steel blue tint in mid-tones and warm dust near bottom
    rgb[:, :, 2] += 4.5 * (1.0 - v)
    rgb[:, :, 0] += 3.0 * np.clip((v - 0.65) / 0.35, 0.0, 1.0)
    return np.clip(rgb, 0, 255).astype(np.uint8)


def _draw_rivet(draw: ImageDraw.ImageDraw, cx: float, cy: float, r: float = 3.2, brass: bool = False) -> None:
    if brass:
        dark = (42, 32, 16, 255)
        mid = (146, 118, 60, 255)
        hi = (212, 182, 108, 255)
    else:
        dark = (22, 26, 30, 255)
        mid = (78, 88, 96, 255)
        hi = (128, 140, 150, 255)
    draw.ellipse([cx - r - 0.8, cy - r - 0.4, cx + r + 0.8, cy + r + 1.2], fill=dark)
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=mid)
    draw.ellipse([cx - r * 0.55, cy - r * 0.62, cx + r * 0.20, cy + r * 0.08], fill=hi)


def bake_cylindrical_2d_parts(intact: Image.Image) -> dict[str, Image.Image]:
    """Bakes hand-painted 2D cylindrical panorama & orbiting sub-parts for 人面柱/人面塔-style 2D rotation!

    Outputs:
      - `cupola_wrap` (1024x256): seamless 360° hand-painted cylindrical armor panorama
        (u=0.50 Front mantlet slot & twin brass arch ribs, u=0.75 Right flank w/ gear bay + chute + louvers,
         u=0.25 Left flank w/ gear bay + ejection port + louvers, u=0.0/1.0 Rear bolted armor hatch)
      - `dome_cap` (256x256): circular domed riveted steel roof hatch with aligned brass arch ribs
      - `drum` (144x144): extracted hand-painted brass ammo drum & cartridge belt
      - `lamp` (96x96): extracted hand-painted hooded brass optical sight lantern (side profile)
      - `lamp_front` (96x96): matching hand-painted front-view hooded brass optical lantern lens
      - `muzzle_front` (96x96): matching hand-painted circular flared iron muzzle bell & dark hollow bore
    """
    src = np.asarray(intact.convert("RGBA"))
    h_src, w_src, _ = src.shape

    # -------------------------------------------------------------------------
    # 1) 1024x256 SEAMLESS 360-DEGREE CYLINDRICAL ARMOR WRAP (`cupola_wrap`)
    # -------------------------------------------------------------------------
    wrap_w, wrap_h = 1024, 256
    skirt_y0 = 224  # Bottom 32px = continuous riveted burnished-brass turntable skirt

    steel_tile = _sample_clean_steel_patch(src)  # 224x128
    wrap_arr = np.zeros((wrap_h, wrap_w, 4), dtype=np.uint8)
    for tx in range(0, wrap_w, 128):
        # Mirror alternate tiles for 100% seamless wrap across x = 0 == 1024!
        tile = steel_tile if ((tx // 128) % 2 == 0) else steel_tile[:, ::-1, :]
        wrap_arr[:skirt_y0, tx : tx + 128, :3] = tile
        wrap_arr[:skirt_y0, tx : tx + 128, 3] = 255

    # Tile the REAL hand-painted bottom riveted brass skirt from intact sprite (x=276..450, y=207..220)
    real_skirt = intact.crop((276, 207, 450, 220)).resize((128, wrap_h - skirt_y0), Image.Resampling.LANCZOS)
    rs_arr = np.asarray(real_skirt).copy()
    # Warm brass lift matching the parallel train palette
    rs_rgb = rs_arr[:, :, :3].astype(np.float32)
    rs_rgb = np.clip(rs_rgb * np.array([1.28, 1.24, 1.12]) + np.array([10.0, 8.0, 2.0]), 0, 255)
    rs_arr[:, :, :3] = np.round(rs_rgb).astype(np.uint8)
    rs_arr[:, :, 3] = 255
    for tx in range(0, wrap_w, 128):
        sk = rs_arr if ((tx // 128) % 2 == 0) else rs_arr[:, ::-1, :]
        wrap_arr[skirt_y0:, tx : tx + 128, :] = sk

    wrap_img = Image.fromarray(wrap_arr, mode="RGBA")
    wd = ImageDraw.Draw(wrap_img)

    # Bold dark hand-inked horizontal seam lines along top dome rim & brass skirt border
    wd.rectangle([0, 0, wrap_w - 1, 3], fill=(22, 26, 30, 255))
    wd.rectangle([0, 4, wrap_w - 1, 9], fill=(108, 120, 128, 255))  # Crisp top steel dome bevel catch
    wd.rectangle([0, skirt_y0 - 3, wrap_w - 1, skirt_y0], fill=(20, 22, 24, 255))
    wd.rectangle([0, skirt_y0 + 1, wrap_w - 1, skirt_y0 + 3], fill=(198, 166, 94, 255))
    wd.rectangle([0, wrap_h - 3, wrap_w - 1, wrap_h - 1], fill=(22, 20, 16, 255))

    # Seamless 360-degree vertical armored plate seams every 45 deg (128 px) + rivets!
    seam_xs = [64, 192, 320, 434, 590, 704, 832, 960]
    for sx in seam_xs:
        wd.rectangle([sx - 2, 4, sx, skirt_y0 - 3], fill=(24, 28, 32, 255))
        wd.rectangle([sx + 1, 4, sx + 2, skirt_y0 - 3], fill=(86, 96, 104, 255))
        for ry in range(26, skirt_y0 - 12, 28):
            _draw_rivet(wd, sx - 9, ry, r=2.8, brass=False)
            _draw_rivet(wd, sx + 9, ry, r=2.8, brass=False)

    # Top dome collar rivets & bottom brass skirt rivets wrapping every 32px seamlessly
    for rx in range(16, wrap_w, 32):
        _draw_rivet(wd, rx, 17, r=2.8, brass=False)
        _draw_rivet(wd, rx, skirt_y0 + 16, r=3.1, brass=True)

    # --- A) FRONT SECTOR (phi = 0 deg -> x = 512): Recessed Dark Mantlet Slot + Twin Curved Brass Arch Ribs! ---
    # Deep recessed armored gun mantlet slot (x = 480..544, y = 34..221)
    wd.rectangle([476, 30, 548, skirt_y0 - 2], fill=(16, 19, 22, 255))
    wd.rectangle([481, 35, 543, skirt_y0 - 4], fill=(11, 13, 16, 255))
    # Inner steel breech guide rails inside the mantlet slot
    wd.rectangle([484, 38, 491, skirt_y0 - 5], fill=(32, 37, 42, 255))
    wd.rectangle([533, 38, 540, skirt_y0 - 5], fill=(32, 37, 42, 255))
    wd.rectangle([481, 35, 543, 44], fill=(24, 28, 32, 255))
    wd.rectangle([481, skirt_y0 - 14, 543, skirt_y0 - 4], fill=(26, 30, 34, 255))

    # Twin burnished-brass riveted reinforcement arch bands flanking the slot (x=448..476 & x=548..576)!
    for bx0, bx1 in ((448, 476), (548, 576)):
        wd.rectangle([bx0 - 2, 0, bx1 + 2, skirt_y0], fill=(24, 22, 18, 255))
        for x in range(bx0, bx1 + 1):
            u_b = (x - bx0) / float(max(1, bx1 - bx0))
            # Rounded cylindrical brass rib cross-section shading
            bevel = 0.66 + 0.44 * math.sin(u_b * math.pi)
            r_c = int(np.clip(164 * bevel, 0, 255))
            g_c = int(np.clip(134 * bevel, 0, 255))
            b_c = int(np.clip(68 * bevel, 0, 255))
            wd.line([(x, 2), (x, skirt_y0 - 2)], fill=(r_c, g_c, b_c, 255))
        # Crisp bright specular highlight edge on each brass arch band
        wd.line([(bx0 + 6, 4), (bx0 + 6, skirt_y0 - 4)], fill=(224, 194, 114, 255), width=2)
        for ry in range(22, skirt_y0 - 10, 26):
            _draw_rivet(wd, (bx0 + bx1) * 0.5, ry, r=3.2, brass=True)

    # --- B) SYMMETRICAL RECESSED COGWHEEL MOUNTING SOCKETS (phi = +64 deg -> x=694, phi = -64 deg -> x=330) ---
    for gx_wrap in (330, 694):
        gy_wrap = 148
        r_soc = 44
        wd.ellipse([gx_wrap - r_soc - 3, gy_wrap - r_soc - 3, gx_wrap + r_soc + 3, gy_wrap + r_soc + 3], fill=(22, 26, 30, 255))
        wd.ellipse([gx_wrap - r_soc, gy_wrap - r_soc, gx_wrap + r_soc, gy_wrap + r_soc], fill=(34, 39, 44, 255))
        wd.ellipse([gx_wrap - r_soc + 7, gy_wrap - r_soc + 7, gx_wrap + r_soc - 7, gy_wrap + r_soc - 7], fill=(24, 28, 32, 255))
        # Steel mounting axle boss in center of socket
        wd.ellipse([gx_wrap - 11, gy_wrap - 11, gx_wrap + 11, gy_wrap + 11], fill=(58, 65, 72, 255), outline=(18, 21, 24, 255), width=2)
        wd.ellipse([gx_wrap - 5, gy_wrap - 5, gx_wrap + 5, gy_wrap + 5], fill=(92, 102, 110, 255))

    # --- C) REAL HARVESTED VENTILATION LOUVER GRILLES ON BOTH FLANKS (phi = ±128 deg -> x=148 & x=876) ---
    louver_crop = intact.crop((400, 72, 446, 112)).resize((62, 54), Image.Resampling.LANCZOS)
    lv_arr = np.asarray(louver_crop).copy()
    lv_arr[:, :, :3] = np.clip(lv_arr[:, :, :3].astype(np.float32) * np.array([1.22, 1.26, 1.32]) + 6.0, 0, 255).astype(np.uint8)
    louver_clean = Image.fromarray(lv_arr, mode="RGBA")
    wrap_img.alpha_composite(louver_clean, (876 - 31, 46))
    wrap_img.alpha_composite(louver_clean.transpose(Image.Transpose.FLIP_LEFT_RIGHT), (148 - 31, 46))

    # --- D) RIGHT FLANK CARTRIDGE FEED CHUTE & DRUM SHADOW (phi = +106 deg -> x=814) ---
    # Paint a clean riveted rectangular feed chute frame with dark recessed slot (zero duplicate stray cartridges!)
    chute_cx, chute_cy = 784, 88
    wd.rounded_rectangle([chute_cx - 28, chute_cy - 18, chute_cx + 28, chute_cy + 18], radius=4, fill=(44, 50, 56, 255), outline=(18, 22, 26, 255), width=2)
    wd.rounded_rectangle([chute_cx - 22, chute_cy - 12, chute_cx + 22, chute_cy + 12], radius=2, fill=(64, 72, 80, 255), outline=(24, 28, 32, 255), width=2)
    wd.rectangle([chute_cx - 17, chute_cy - 6, chute_cx + 17, chute_cy + 7], fill=(10, 12, 14, 255))
    wd.line([(chute_cx - 20, chute_cy - 10), (chute_cx + 20, chute_cy - 10)], fill=(110, 122, 132, 255), width=1)
    for rx_c in (chute_cx - 23, chute_cx + 23):
        for ry_c in (chute_cy - 13, chute_cy + 13):
            _draw_rivet(wd, rx_c, ry_c, r=2.0, brass=False)
    # Subtle soft contact shadow where the cylindrical brass drum sits on the right flank (x=832, y=148)
    drum_shadow = Image.new("RGBA", (wrap_w, wrap_h), (0, 0, 0, 0))
    ImageDraw.Draw(drum_shadow).ellipse([832 - 52, 148 - 52, 832 + 52, 148 + 52], fill=(12, 14, 16, 125))
    wrap_img.alpha_composite(drum_shadow)

    # --- E) LEFT FLANK SHELL-EJECTION PORT (phi = -100 deg -> x=228, y=82) ---
    wd.rounded_rectangle([196, 70, 260, 108], radius=5, fill=(24, 28, 32, 255), outline=(14, 16, 18, 255), width=2)
    wd.rounded_rectangle([201, 75, 255, 103], radius=3, fill=(134, 108, 56, 255), outline=(36, 30, 18, 255), width=2)
    wd.rectangle([207, 81, 249, 98], fill=(10, 12, 14, 255))
    wd.line([(204, 77), (252, 77)], fill=(208, 178, 104, 255), width=2)

    # --- F) REAR ARMOR ACCESS HATCH & EXHAUST SLOTS (phi = ±180 deg -> straddling x=0 / x=1024 seamlessly!) ---
    # Draw centered at x=0 and mirrored at x=wrap_w so wraparound is 100% seamless!
    for rear_cx in (0, wrap_w):
        wd.rectangle([rear_cx - 72, 42, rear_cx + 72, 204], fill=(42, 48, 54, 255), outline=(18, 22, 26, 255), width=3)
        wd.rectangle([rear_cx - 64, 48, rear_cx + 64, 198], fill=(54, 62, 69, 255), outline=(26, 30, 35, 255), width=2)
        wd.line([(rear_cx - 62, 50), (rear_cx + 62, 50)], fill=(104, 116, 126, 255), width=2)
        # 5 vertical dark rear cooling louvers
        for slot_i in range(-2, 3):
            sx = rear_cx + slot_i * 18
            wd.rounded_rectangle([sx - 4, 64, sx + 4, 114], radius=2, fill=(14, 17, 20, 255), outline=(32, 37, 42, 255), width=1)
        # Brass locking hatch handle & twin brass hinges
        wd.ellipse([rear_cx - 18, 134, rear_cx + 18, 170], fill=(142, 114, 58, 255), outline=(28, 24, 16, 255), width=2)
        wd.ellipse([rear_cx - 10, 142, rear_cx + 10, 162], fill=(54, 60, 66, 255), outline=(24, 22, 18, 255), width=2)
        wd.line([(rear_cx - 16, 152), (rear_cx + 16, 152)], fill=(198, 168, 96, 255), width=3)
        wd.line([(rear_cx, 136), (rear_cx, 168)], fill=(198, 168, 96, 255), width=3)
        for hy in (74, 164):
            wd.rectangle([rear_cx - 74, hy - 8, rear_cx - 56, hy + 8], fill=(154, 124, 64, 255), outline=(26, 22, 16, 255), width=2)
            wd.rectangle([rear_cx + 56, hy - 8, rear_cx + 74, hy + 8], fill=(154, 124, 64, 255), outline=(26, 22, 16, 255), width=2)
        for rx_o in (-52, 52):
            for ry_o in (58, 122, 188):
                _draw_rivet(wd, rear_cx + rx_o, ry_o, r=2.9, brass=False)

    # -------------------------------------------------------------------------
    # 2) 256x256 CIRCULAR DOMED ROOF CAP (`dome_cap`) — Rotates in 2D sync with cupola!
    #    (+Y bottom of texture = FRONT phi = 0 deg, matching twin brass arch ribs!)
    # -------------------------------------------------------------------------
    cap_sz = 256
    cap_c = cap_sz * 0.5
    cap_r = 122.0
    cyy, cxx = np.mgrid[0:cap_sz, 0:cap_sz].astype(np.float32)
    dist_c = np.sqrt((cxx - cap_c) ** 2 + (cyy - cap_c) ** 2)
    cap_arr = np.zeros((cap_sz, cap_sz, 4), dtype=np.uint8)
    inside_cap = dist_c <= cap_r
    rn = np.clip(dist_c / cap_r, 0.0, 1.0)
    # Domed gunmetal steel shading: brighter crown highlight tapering toward riveted edge
    dome_luma = 1.18 - 0.34 * (rn ** 1.7)
    steel_med = np.array([62.0, 70.0, 77.0], dtype=np.float32)
    cap_rgb = np.clip(steel_med[None, None, :] * dome_luma[:, :, None], 0, 255)
    cap_arr[:, :, :3] = np.round(cap_rgb).astype(np.uint8)
    cap_alpha = np.clip((cap_r - dist_c) * 1.4 + 0.5, 0.0, 1.0) * 255.0
    cap_arr[:, :, 3] = np.round(cap_alpha).astype(np.uint8)
    cap_img = Image.fromarray(cap_arr, mode="RGBA")
    cd = ImageDraw.Draw(cap_img)

    # Crisp dark ink outer rim + inner beveled ring
    cd.ellipse([cap_c - cap_r, cap_c - cap_r, cap_c + cap_r, cap_c + cap_r], outline=(20, 24, 28, 255), width=4)
    cd.ellipse([cap_c - cap_r + 5, cap_c - cap_r + 5, cap_c + cap_r - 5, cap_c + cap_r - 5], outline=(98, 110, 118, 255), width=2)

    # Twin burnished-brass arch ribs running front-to-back (+Y front -> -Y rear) welded 1:1 to cupola wrap's ribs!
    # Cupola rib center angle = 17.58 deg -> sin(17.58 deg) * cap_r(122) = 36.8 px!
    for rib_x in (cap_c - 36, cap_c + 36):
        cd.rectangle([rib_x - 8, 10, rib_x + 8, cap_sz - 10], fill=(154, 124, 62, 255), outline=(26, 22, 16, 255), width=2)
        cd.line([(rib_x - 3, 14), (rib_x - 3, cap_sz - 14)], fill=(214, 184, 108, 255), width=2)
        for ry in range(28, cap_sz - 22, 26):
            _draw_rivet(cd, rib_x, ry, r=3.0, brass=True)

    # Raised central circular riveted cupola escape hatch & brass hatch wheel
    cd.ellipse([cap_c - 52, cap_c - 52, cap_c + 52, cap_c + 52], fill=(56, 64, 70, 255), outline=(22, 26, 30, 255), width=4)
    cd.ellipse([cap_c - 44, cap_c - 44, cap_c + 44, cap_c + 44], fill=(68, 77, 84, 255), outline=(108, 118, 126, 255), width=2)
    cd.ellipse([cap_c - 22, cap_c - 22, cap_c + 22, cap_c + 22], fill=(148, 118, 60, 255), outline=(28, 24, 16, 255), width=3)
    cd.ellipse([cap_c - 10, cap_c - 10, cap_c + 10, cap_c + 10], fill=(196, 166, 94, 255), outline=(36, 30, 18, 255), width=2)
    for k in range(12):
        ang = k * math.tau / 12.0
        _draw_rivet(cd, cap_c + math.cos(ang) * 106.0, cap_c + math.sin(ang) * 106.0, r=3.0, brass=False)
    for k in range(8):
        ang = k * math.tau / 8.0
        _draw_rivet(cd, cap_c + math.cos(ang) * 36.0, cap_c + math.sin(ang) * 36.0, r=2.6, brass=False)

    # Re-mask cleanly inside circular silhouette so ribs never poke past the circle
    cap_final = np.asarray(cap_img).copy()
    cap_final[:, :, 3] = np.minimum(cap_final[:, :, 3], np.round(cap_alpha).astype(np.uint8))
    dome_cap_img = Image.fromarray(bleed_rgb_into_transparent(cap_final, steps=6), mode="RGBA")

    # -------------------------------------------------------------------------
    # 3) 144x144 EXTRACTED HAND-PAINTED BRASS AMMO DRUM + CARTRIDGE BELT (`drum`)
    # -------------------------------------------------------------------------
    yy_s, xx_s = np.mgrid[0:h_src, 0:w_src].astype(np.float32)
    # Circular brass drum body centered around (414, 155) + curved cartridge belt feeding up-left (354..395, 100..140)
    r_col = src[:, :, 0].astype(np.float32)
    b_col = src[:, :, 2].astype(np.float32)
    warmth = r_col - b_col
    dist_drum_face = np.sqrt((xx_s - 421.0) ** 2 + (yy_s - 155.5) ** 2)
    dist_drum_side = np.sqrt(((xx_s - 404.0) / 38.0) ** 2 + ((yy_s - 155.5) / 39.5) ** 2)
    belt_poly = make_polygon_mask(
        w_src,
        h_src,
        [(350.0, 99.0), (382.0, 100.0), (394.0, 124.0), (382.0, 144.0), (362.0, 138.0), (355.0, 114.0)],
    )
    is_drum = (
        (dist_drum_face <= 40.0)
        | ((dist_drum_side <= 1.0) & (xx_s >= 367.0) & (xx_s <= 430.0) & (yy_s >= 115.0) & (yy_s <= 196.0) & (warmth > 4.0))
        | (belt_poly & (warmth > 8.0))
    ) & (src[:, :, 3] > 60)

    drum_full = np.zeros_like(src)
    drum_full[is_drum] = src[is_drum]
    # Gentle warm brass harmony boost so the extracted drum matches the cupola wrap's brass ribs
    df_rgb = drum_full[:, :, :3].astype(np.float32)
    df_rgb = np.clip(df_rgb * np.array([1.22, 1.19, 1.08]) + np.array([6.0, 5.0, 2.0]), 0, 255)
    drum_full[:, :, :3] = np.where(is_drum[:, :, None], np.round(df_rgb).astype(np.uint8), 0)
    drum_full = bleed_rgb_into_transparent(drum_full, steps=6)

    # Center the circular drum face (418, 155) right at (78, 84) inside 144x144 canvas
    drum_canvas = Image.new("RGBA", (144, 144), (0, 0, 0, 0))
    crop_d = Image.fromarray(drum_full[94:204, 346:468], mode="RGBA")
    drum_canvas.paste(crop_d, (78 - (418 - 346), 84 - (155 - 94)), crop_d)
    drum_img = Image.fromarray(bleed_rgb_into_transparent(np.asarray(drum_canvas), steps=6), mode="RGBA")

    # -------------------------------------------------------------------------
    # 4) 96x96 EXTRACTED HAND-PAINTED HOODED OPTICAL LANTERN (`lamp` + `lamp_front`)
    # -------------------------------------------------------------------------
    lamp_poly = make_polygon_mask(
        w_src,
        h_src,
        [(194.0, 58.0), (233.0, 58.0), (234.0, 88.0), (226.0, 96.0), (208.0, 96.0), (195.0, 86.0)],
    )
    is_lamp = lamp_poly & (src[:, :, 3] > 40) & ((warmth > 4.0) | (yy_s <= 86.0))
    lamp_full = np.zeros_like(src)
    lamp_full[is_lamp] = src[is_lamp]
    lf_rgb = lamp_full[:, :, :3].astype(np.float32)
    lf_rgb = np.clip(lf_rgb * np.array([1.16, 1.14, 1.06]) + np.array([4.0, 3.0, 1.0]), 0, 255)
    lamp_full[:, :, :3] = np.where(is_lamp[:, :, None], np.round(lf_rgb).astype(np.uint8), 0)
    lamp_full = bleed_rgb_into_transparent(lamp_full, steps=6)

    # Place optical lantern center (214, 78) cleanly at (48, 48) inside 96x96 canvas (scaled 1.35x for crisp 2D detail)
    lamp_sub = Image.fromarray(lamp_full[58:98, 194:236], mode="RGBA")
    lw_s, lh_s = int(round(lamp_sub.width * 1.45)), int(round(lamp_sub.height * 1.45))
    lamp_res = lamp_sub.resize((lw_s, lh_s), Image.Resampling.LANCZOS)
    lamp_canvas = Image.new("RGBA", (96, 96), (0, 0, 0, 0))
    lamp_canvas.paste(lamp_res, (48 - lw_s // 2, 48 - lh_s // 2), lamp_res)
    lamp_img = Image.fromarray(bleed_rgb_into_transparent(np.asarray(lamp_canvas), steps=6), mode="RGBA")

    # Matching hand-painted FRONT-VIEW round hooded brass lantern (`lamp_front`, 96x96) for yaw ≈ 0°!
    lfront = Image.new("RGBA", (96, 96), (0, 0, 0, 0))
    lfd = ImageDraw.Draw(lfront)
    # Mounting brass stem underneath
    lfd.rectangle([41, 64, 55, 80], fill=(132, 104, 52, 255), outline=(28, 22, 14, 255), width=2)
    lfd.rounded_rectangle([35, 76, 61, 84], radius=3, fill=(104, 82, 42, 255), outline=(24, 20, 14, 255), width=2)
    # Round brass lamp housing bezel
    lfd.ellipse([22, 22, 74, 74], fill=(146, 118, 58, 255), outline=(26, 20, 12, 255), width=3)
    lfd.ellipse([26, 26, 70, 70], fill=(184, 150, 78, 255), outline=(44, 34, 18, 255), width=2)
    # Glowing amber curved glass dome lens
    lfd.ellipse([30, 30, 66, 66], fill=(224, 118, 22, 255), outline=(42, 24, 10, 255), width=2)
    lfd.ellipse([34, 34, 62, 62], fill=(252, 174, 48, 255))
    lfd.ellipse([38, 37, 56, 54], fill=(255, 226, 126, 255))
    lfd.ellipse([41, 40, 49, 47], fill=(255, 250, 214, 255))
    # Overhanging curved top brass hood visor casting shadow across upper lens rim
    lfd.chord([19, 17, 77, 65], start=188, end=352, fill=(158, 128, 66, 255), outline=(26, 20, 12, 255), width=3)
    lfd.arc([23, 21, 73, 61], start=200, end=340, fill=(224, 194, 114, 255), width=2)
    lamp_front_img = Image.fromarray(bleed_rgb_into_transparent(np.asarray(lfront), steps=6), mode="RGBA")

    # -------------------------------------------------------------------------
    # 5) 96x96 HAND-PAINTED FRONT CIRCULAR HOLLOW MUZZLE BELL (`muzzle_front`)
    #    Opens smoothly toward the player as the barrel turns toward yaw = 0°!
    # -------------------------------------------------------------------------
    mfront = Image.new("RGBA", (96, 96), (0, 0, 0, 0))
    mfd = ImageDraw.Draw(mfront)
    # Subtle rear burnished-brass cooling collar ring peeking behind the flared muzzle bell
    mfd.ellipse([16, 16, 80, 80], fill=(142, 114, 58, 255), outline=(24, 20, 14, 255), width=3)
    mfd.arc([19, 19, 77, 77], start=195, end=335, fill=(214, 184, 108, 255), width=2)
    # Flared dark gunmetal iron conical flash suppressor lip
    mfd.ellipse([21, 21, 75, 75], fill=(64, 71, 78, 255), outline=(18, 20, 24, 255), width=3)
    mfd.ellipse([25, 25, 71, 71], fill=(86, 95, 103, 255))
    mfd.arc([24, 24, 72, 72], start=190, end=340, fill=(146, 158, 168, 255), width=3)
    mfd.arc([25, 25, 71, 71], start=25, end=155, fill=(36, 40, 46, 255), width=3)
    # Inner chamfered steel throat & menacing deep hollow dark iron bore!
    mfd.ellipse([30, 30, 66, 66], fill=(32, 36, 41, 255), outline=(16, 18, 21, 255), width=2)
    mfd.ellipse([35, 35, 61, 61], fill=(10, 12, 14, 255))
    mfd.ellipse([40, 40, 56, 56], fill=(4, 5, 6, 255))
    muzzle_front_img = Image.fromarray(bleed_rgb_into_transparent(np.asarray(mfront), steps=6), mode="RGBA")

    return {
        "cupola_wrap": wrap_img,
        "dome_cap": dome_cap_img,
        "drum": drum_img,
        "lamp": lamp_img,
        "lamp_front": lamp_front_img,
        "muzzle_front": muzzle_front_img,
    }


def render_2d_cylindrical_turntable_audit(
    base_parts: dict[str, Image.Image],
    cyl_parts: dict[str, Image.Image],
) -> Path:
    """Offline 8-angle Python verification sheet for the pure 2D cylindrical wrap + orbiting parts."""
    AUDIT_DIR.mkdir(parents=True, exist_ok=True)
    sheet = Image.new("RGBA", (1640, 920), (24, 30, 34, 255))
    sd = ImageDraw.Draw(sheet)

    # Row 1: Raw cylindrical unwrap + companion 2D parts
    wrap_preview = cyl_parts["cupola_wrap"].resize((780, 195), Image.Resampling.LANCZOS)
    sheet.paste(wrap_preview, (20, 30))
    sd.text((22, 8), "CUPOLA 360-DEG CYLINDRICAL WRAP (1024x256: L=-90, Center=0 Front Slot, R=+90, Edge=180 Rear)", fill=(235, 220, 160, 255))

    mini_items = [
        ("DOME CAP", cyl_parts["dome_cap"], 156),
        ("AMMO DRUM", cyl_parts["drum"], 144),
        ("LAMP SIDE", cyl_parts["lamp"], 96),
        ("LAMP FRONT", cyl_parts["lamp_front"], 96),
        ("MUZZLE BORE", cyl_parts["muzzle_front"], 96),
    ]
    mx = 824
    for label, im, sz in mini_items:
        tile = Image.new("RGBA", (sz + 12, 176), (34, 42, 46, 255))
        r_im = im.resize((sz, sz), Image.Resampling.LANCZOS)
        tile.alpha_composite(r_im, (6, (176 - sz) // 2))
        sheet.paste(tile, (mx, 40))
        sd.text((mx + 4, 20), label, fill=(195, 235, 240, 255))
        mx += sz + 22

    # Row 2 & 3: 8-angle cylindrical 2D projection preview matching NParallelTurret2D math!
    wrap_np = np.asarray(cyl_parts["cupola_wrap"], dtype=np.float32)
    wh, ww, _ = wrap_np.shape
    alpha_rad = math.radians(13.5)
    cos_a = math.cos(alpha_rad)
    sin_a = math.sin(alpha_rad)
    # Profile curve r(v), h(v) for domed armored cupola
    prof_v = np.array([0.0, 0.12, 0.28, 0.54, 0.84, 1.0], dtype=np.float32)
    prof_r = np.array([62.0, 78.0, 90.0, 94.0, 93.0, 92.0], dtype=np.float32)
    prof_h = np.array([128.0, 118.0, 96.0, 60.0, 20.0, 0.0], dtype=np.float32)

    angles = [
        ("Yaw -90° (Left Profile)", -90.0, 10.0),
        ("Yaw -55° (Front-Left P1)", -55.0, 30.0),
        ("Yaw -25° (Steep Front-Left)", -25.0, 38.0),
        ("Yaw 0° (DEAD FRONT)", 0.0, 26.0),
        ("Yaw +30° (Front-Right)", 30.0, 32.0),
        ("Yaw +65° (Right-Front)", 65.0, 22.0),
        ("Yaw +90° (Right Profile)", 90.0, 12.0),
        ("Yaw +145° (Rear 3/4 Hatch)", 145.0, 10.0),
    ]
    light_theta = math.radians(-32.0)

    for idx, (label, yaw_deg, pitch_deg) in enumerate(angles):
        col = idx % 4
        row = idx // 4
        ox = 20 + col * 402
        oy = 266 + row * 322
        tw, th = 386, 294
        tile = Image.new("RGBA", (tw, th), (34, 43, 46, 255))
        cx, cy_base = tw * 0.5, th * 0.78

        # Fixed bolted base centered cleanly under cupola
        base_scaled = base_parts["base"].resize((384, 216), Image.Resampling.LANCZOS)
        # SWIVEL_CENTER_X=309/512, SWIVEL_SEAM_Y=220/288
        bx_paste = int(round(cx - 384.0 * (SWIVEL_CENTER_X / OUT_W)))
        by_paste = int(round(cy_base - 216.0 * (SWIVEL_SEAM_Y / OUT_H)))
        tile.alpha_composite(base_scaled, (bx_paste, by_paste))

        # Project cylindrical cupola wrap pixels via exact HumanFaceColumn inverse-mapping for preview
        yaw_rad = math.radians(yaw_deg)
        cup_layer = np.zeros((th, tw, 4), dtype=np.uint8)
        for iy in range(th):
            # Find matching v by scanning profile curve at theta=0..pi/2 iteratively
            pass
        # Fast direct strip-quad rasterization using PIL/scanline over 40 strips x 16 rows
        n_s = 48
        n_r = 16
        # Compute exact cupola pixels directly via (u_theta, v) sampling
        thetas = np.linspace(-math.pi * 0.5, math.pi * 0.5, n_s + 1)
        vs = np.linspace(0.0, 1.0, n_r + 1)
        # Render into tile by oversampling grid onto cup_layer
        for s_i in range(n_s * 3):
            t_mid = -math.pi * 0.5 + (s_i + 0.5) * math.pi / (n_s * 3)
            u_wrap = (0.5 + (t_mid - yaw_rad) / math.tau) % 1.0
            tx_src = int(u_wrap * ww) % ww
            shade = 0.72 + 0.34 * max(0.0, math.cos(t_mid - light_theta))
            rim = 0.80 + 0.20 * math.cos(t_mid)
            mult = shade * rim
            for r_i in range(n_r * 6):
                vm = (r_i + 0.5) / (n_r * 6)
                rv = float(np.interp(vm, prof_v, prof_r))
                hv = float(np.interp(vm, prof_v, prof_h))
                px = int(round(cx + rv * math.sin(t_mid)))
                py = int(round(cy_base - hv * cos_a + rv * math.cos(t_mid) * sin_a))
                if 0 <= px < tw and 0 <= py < th:
                    ty_src = min(wh - 1, int(vm * wh))
                    c_src = wrap_np[ty_src, tx_src, :3] * mult
                    cup_layer[py, px, :3] = np.clip(c_src, 0, 255).astype(np.uint8)
                    cup_layer[py, px, 3] = 255
        tile.alpha_composite(Image.fromarray(cup_layer, mode="RGBA"))

        # Rotating circular dome roof cap squashed by sin(alpha)!
        cap_rot = cyl_parts["dome_cap"].rotate(yaw_deg, resample=Image.Resampling.BICUBIC)
        cap_w = int(round(62.0 * 2.0))
        cap_h = max(8, int(round(62.0 * 2.0 * sin_a)))
        cap_sq = cap_rot.resize((cap_w, cap_h), Image.Resampling.LANCZOS)
        tile.alpha_composite(cap_sq, (int(round(cx - cap_w * 0.5)), int(round(cy_base - 128.0 * cos_a - cap_h * 0.5))))

        sheet.paste(tile, (ox, oy))
        sd.text((ox + 6, oy - 18), label, fill=(245, 220, 145, 255))

    out_path = AUDIT_DIR / "turret_2d_cylindrical_audit.png"
    sheet.convert("RGB").save(out_path)
    return out_path


def main() -> int:
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    OUT_DIR.mkdir(parents=True, exist_ok=True)

    intact_archive = SRC_DIR / "parallel_turret_intact_raw.png"
    wrecked_archive = SRC_DIR / "parallel_turret_wrecked_raw.png"
    if INTACT_SRC.is_file():
        Image.open(INTACT_SRC).convert("RGB").save(intact_archive)
    if WRECKED_SRC.is_file():
        Image.open(WRECKED_SRC).convert("RGB").save(wrecked_archive)

    intact_rgba = extract_magenta_rgba(Image.open(intact_archive))
    wrecked_rgba = extract_magenta_rgba(Image.open(wrecked_archive))

    intact_img, intact_meta = crop_and_place(intact_rgba, target_h=242, center_x_frac=0.48)
    wrecked_img, wrecked_meta = crop_and_place(wrecked_rgba, target_h=142, center_x_frac=0.56)

    intact_out = OUT_DIR / "journey_train_parallel_turret.png"
    wrecked_out = OUT_DIR / "journey_train_parallel_turret_wrecked.png"
    intact_img.save(intact_out)
    wrecked_img.save(wrecked_out)

    parts, art_meta = bake_articulated_parts(intact_img)
    part_paths = {
        "base": OUT_DIR / "journey_train_parallel_turret_base.png",
        "housing": OUT_DIR / "journey_train_parallel_turret_housing.png",
        "mantlet_front": OUT_DIR / "journey_train_parallel_turret_mantlet_front.png",
        "gear": OUT_DIR / "journey_train_parallel_turret_gear.png",
        "barrel": OUT_DIR / "journey_train_parallel_turret_barrel.png",
    }
    for key, out_p in part_paths.items():
        parts[key].save(out_p)

    cyl_parts = bake_cylindrical_2d_parts(intact_img)
    cyl_paths = {
        "cupola_wrap": OUT_DIR / "journey_train_parallel_turret_cupola_wrap.png",
        "dome_cap": OUT_DIR / "journey_train_parallel_turret_dome_cap.png",
        "drum": OUT_DIR / "journey_train_parallel_turret_drum.png",
        "lamp": OUT_DIR / "journey_train_parallel_turret_lamp.png",
        "lamp_front": OUT_DIR / "journey_train_parallel_turret_lamp_front.png",
        "muzzle_front": OUT_DIR / "journey_train_parallel_turret_muzzle_front.png",
    }
    for key, out_p in cyl_paths.items():
        cyl_parts[key].save(out_p)

    audit = build_audit_sheet(intact_img, wrecked_img)
    art_audit = build_articulation_audit_sheet(parts)
    cyl_audit = render_2d_cylindrical_turntable_audit(parts, cyl_parts)
    print(f"INTACT  -> {intact_out} meta={intact_meta}")
    print(f"WRECKED -> {wrecked_out} meta={wrecked_meta}")
    print(f"PARTS   -> {art_meta}")
    print(f"CYL2D   -> {list(cyl_paths.keys())}")
    print(f"AUDIT   -> {audit}")
    print(f"ARTIC   -> {art_audit}")
    print(f"CYL_AUD -> {cyl_audit}")
    print("PARALLEL_TURRET_ASSETS_PASS")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
