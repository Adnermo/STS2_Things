"""Build all Pablo Picasso Synthetic Cubism art assets & native Spine 4.2 'picasso' skin
for 想象之兽 (Beast of Imagination):
  1. 1:1 aligned Picasso Cubism Corridor (`images/rooms/imagination_beast/picasso_corridor.png`, 2048x960 RGB)
     + angular planar motion/flow map (`picasso_corridor_flow.png`, 1024x480 RGBA)
  2. Picasso Cubism Sky Panorama (`images/rooms/imagination_beast/picasso_sky_panorama.png`, 2048x960 RGB)
     + cubist ray/cloud flow map (`picasso_sky_flow.png`, 1024x480 RGBA)
  3. Native Spine 4.2 'picasso' skin packed as Page 3 (`imagination_beast_picasso.png`) at BIT-EXACT
     1:1 UV coordinates matching Page 1 (`default`) and Page 2 (`collage`) in
     `STS2_Things/animations/monsters/imagination_beast/imagination_beast.{atlas,spatlas,spjson}`.
  4. 6 chroma-key extracted Picasso Synthetic Cubism animated stage & VFX props
     (`images/vfx/imagination_beast/picasso/*.png`).
  5. Bespoke Picasso Cubism Deconstructed Split-Card overlay assets
     (`images/vfx/ui/card/deconstructed/*.png`) for `ThingsDeconstructed`.
"""
from __future__ import annotations

import copy
import json
import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
WORK = HERE / "work"
PICASSO_WORK = WORK / "picasso"
PICASSO_PARTS_DIR = PICASSO_WORK / "parts"
REPO_ROOT = HERE.parents[1]
SRC_DIR = REPO_ROOT / "source_assets" / "imagination_beast_picasso"
ROOM_OUT = REPO_ROOT / "images" / "rooms" / "imagination_beast"
SPINE_OUT = REPO_ROOT / "STS2_Things" / "animations" / "monsters" / "imagination_beast"
THEATRE_OUT = REPO_ROOT / "images" / "vfx" / "imagination_beast" / "picasso"
CARD_OUT = REPO_ROOT / "images" / "vfx" / "ui" / "card" / "deconstructed"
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

    # Pure #00FF00 gives excess_g = 255; deep viridian teal inside Cubism stays <= 35
    excess_g = gf - np.maximum(rf, bf)
    # Use a tight ramp (38 -> 92) to preserve dark charcoal outlines and deep viridian teal interiors!
    bg_prob = np.clip((excess_g - 38.0) / 54.0, 0.0, 1.0)
    alpha = 1.0 - bg_prob

    # Connected-component cleanup: preserve interior enclosed holes (like the hollow halo ring center!)
    fg_bin = (alpha > 0.35).astype(np.uint8)
    n_labels, labels, stats, _ = cv2.connectedComponentsWithStats(fg_bin, connectivity=8)
    keep = np.zeros_like(fg_bin, dtype=bool)
    for lbl in range(1, n_labels):
        if stats[lbl, cv2.CC_STAT_AREA] >= 32:
            keep |= (labels == lbl)
    alpha = np.where(keep | (cv2.dilate(keep.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0), alpha, 0.0)
    alpha_u8 = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)

    # 5-pass inward foreground decontamination to kill JPEG green-fringe halos completely!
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
    clean_rgb[:, :, 1] = np.where(edge_band, np.minimum(clean_rgb[:, :, 1], max_rb + 4.0), clean_rgb[:, :, 1])

    return np.dstack([np.clip(clean_rgb, 0, 255).astype(np.uint8), alpha_u8])


# ==============================================================================
# 1. PICASSO CUBISM CORRIDOR (2048x960) & SKY PANORAMA (2048x960) + FLOW MAPS
# ==============================================================================
def build_picasso_corridor_and_sky() -> None:
    ROOM_OUT.mkdir(parents=True, exist_ok=True)
    PICASSO_WORK.mkdir(parents=True, exist_ok=True)

    # --- 1A. Corridor 1:1 architectural alignment against journey_corridor_01_interior.png ---
    raw_corr = Image.open(SRC_DIR / "picasso_corridor_raw.jpg").convert("RGB")
    resized = np.array(raw_corr.resize((2048, 960), Image.Resampling.LANCZOS))

    ref_rgba = np.array(Image.open(BASE_CORRIDOR).convert("RGBA"))
    ref_gray = cv2.Canny(cv2.cvtColor(ref_rgba[:, :, :3], cv2.COLOR_RGB2GRAY), 60, 150)
    pic_gray = cv2.Canny(cv2.cvtColor(resized, cv2.COLOR_RGB2GRAY), 60, 150)
    (dx, dy), _ = cv2.phaseCorrelate(ref_gray[:430].astype(np.float32), pic_gray[:430].astype(np.float32))
    shift_x = float(np.clip(-dx, -8.0, 8.0))
    shift_y = float(np.clip(-dy, -14.0, 14.0))

    H, W = 960, 2048
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    taper = np.clip(1.0 - (yy - 430.0) / 380.0, 0.0, 1.0)
    map_x = np.clip(xx - shift_x * taper, 0, W - 1)
    map_y = np.clip(yy - shift_y * taper, 0, H - 1)
    aligned = cv2.remap(resized, map_x, map_y, interpolation=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)

    # Rich matte oil/gouache Synthetic Cubism contrast + calm bottom-edge HUD safety framing (y >= 88%)
    aligned_f = aligned.astype(np.float32)
    aligned_f = np.clip((aligned_f - 128.0) * 1.04 + 128.0, 0.0, 255.0)
    bot_shadow = np.clip((yy / H - 0.87) / 0.13, 0.0, 1.0) ** 1.55
    aligned_f = aligned_f * (1.0 - bot_shadow[:, :, None] * 0.56)
    aligned_u8 = np.clip(aligned_f, 0, 255).astype(np.uint8)
    Image.fromarray(aligned_u8, "RGB").save(ROOM_OUT / "picasso_corridor.png", optimize=True)

    # Alignment audit sheet over bright teal window backdrop
    ref_a = ref_rgba[:, :, 3:4].astype(np.float32) / 255.0
    check_bg = np.full((H, W, 3), (38, 108, 124), dtype=np.float32)
    comp_audit = check_bg * (1.0 - ref_a) + aligned_u8.astype(np.float32) * ref_a
    audit_vis = np.clip(comp_audit, 0, 255).astype(np.uint8)
    audit_vis[ref_gray > 0] = (
        audit_vis[ref_gray > 0].astype(np.float32) * 0.65 + np.array([250, 210, 80]) * 0.35
    ).astype(np.uint8)
    Image.fromarray(audit_vis).resize((1280, 600), Image.Resampling.LANCZOS).save(
        PICASSO_WORK / "picasso_corridor_alignment_audit.png"
    )

    # --- 1B. Corridor cubist geometric facet flow map (1024x480 RGBA) ---
    fw, fh = 1024, 480
    fy, fx = np.mgrid[0:fh, 0:fw].astype(np.float32)
    ux = fx / fw
    uy = fy / fh
    # Diagonal rotated cubist prism facet IDs so angular planes shimmer cleanly!
    rot_u = ux * 0.86 - uy * 0.50
    rot_v = ux * 0.50 + uy * 0.86
    cell_x = np.floor(rot_u * 12.0)
    cell_y = np.floor(rot_v * 7.0)
    hval = np.sin(cell_x * 17.13 + cell_y * 63.71) * 43758.5453
    hval = hval - np.floor(hval)
    ang = hval * math.tau
    vx = np.cos(ang) * 0.5 + 0.5
    vy = np.sin(ang) * 0.5 + 0.5
    wall_mob = np.clip(1.0 - (uy - 0.38) / 0.14, 0.0, 1.0)
    coh = 0.20 + 0.72 * wall_mob
    order = np.clip(np.hypot((ux - 0.65) * 1.4, uy - 0.46) / 1.15, 0.0, 1.0)
    corr_flow = np.dstack([
        np.clip(vx * 255.0, 0, 255).astype(np.uint8),
        np.clip(vy * 255.0, 0, 255).astype(np.uint8),
        np.clip(coh * 255.0, 0, 255).astype(np.uint8),
        np.clip(order * 255.0, 0, 255).astype(np.uint8),
    ])
    Image.fromarray(corr_flow, "RGBA").save(ROOM_OUT / "picasso_corridor_flow.png", optimize=True)

    # --- 1C. Picasso Cubism Sky Panorama (2048x960 RGB) ---
    # Pack upper 76% hero sky (including the iconic double-perspective Sun & Crescent Moon face!)
    # into y = 0..48.5% where the 4 gothic lancet windows sample it!
    raw_sky = np.array(Image.open(SRC_DIR / "picasso_sky_raw.jpg").convert("RGB"))
    sh, sw = raw_sky.shape[:2]
    upper_cut = int(round(sh * 0.76))
    sky_hero = cv2.resize(raw_sky[:upper_cut, :], (2048, 466), interpolation=cv2.INTER_LANCZOS4)
    sky_lower = cv2.resize(raw_sky[upper_cut:, :], (2048, 960 - 466), interpolation=cv2.INTER_LANCZOS4)
    pano = np.vstack([sky_hero, sky_lower])
    # Roll subtly rightward (+12%) so the Sun-Moon dual face frames magnificently inside Gothic Arch 3!
    roll_px = int(round(2048 * 0.12))
    pano = np.roll(pano, shift=roll_px, axis=1)
    # Feather the 24px horizontal wrap seam smoothly so zero hard vertical jump can ever appear
    seam_w = 24
    for i in range(seam_w):
        t_b = (i + 1) / (seam_w + 1)
        x_l = (roll_px - seam_w // 2 + i) % 2048
        pano[:, x_l] = (
            pano[:, (roll_px - seam_w // 2 - 1) % 2048].astype(np.float32) * (1.0 - t_b)
            + pano[:, (roll_px + seam_w // 2 + 1) % 2048].astype(np.float32) * t_b
        ).astype(np.uint8)
    Image.fromarray(pano, "RGB").save(ROOM_OUT / "picasso_sky_panorama.png", optimize=True)

    # Sky flow map (1024x480 RGBA): angular cubist ray pulse radiating from the Sun-Moon face (0.61, 0.22)!
    mdx = (ux - 0.61) * 2.133
    mdy = uy - 0.22
    mr = np.hypot(mdx, mdy)
    rad_x = (mdx / np.maximum(mr, 1e-4)) * 0.5 + 0.5
    rad_y = (mdy / np.maximum(mr, 1e-4)) * 0.5 + 0.5
    s_coh = np.clip(0.55 + 0.35 * np.exp(-((mr - 0.22) ** 2) / 0.06), 0.0, 1.0)
    sky_flow = np.dstack([
        np.clip(rad_x * 255.0, 0, 255).astype(np.uint8),
        np.clip(rad_y * 255.0, 0, 255).astype(np.uint8),
        np.clip(s_coh * 255.0, 0, 255).astype(np.uint8),
        np.full((fh, fw), 255, dtype=np.uint8),
    ])
    Image.fromarray(sky_flow, "RGBA").save(ROOM_OUT / "picasso_sky_flow.png", optimize=True)
    print(f"[Picasso Corridor & Sky] shift=({shift_x:.2f}, {shift_y:.2f}) -> saved picasso_corridor/sky + flow maps.")


# ==============================================================================
# 2. PICASSO WHALE SPINE 4.2 SKIN ('picasso') PACKED AT EXACT 1:1 PAGE 1 UVs
# ==============================================================================
def paint_picasso_ribbon(
    w: int,
    h: int,
    palette: list[tuple[int, int, int]],
    seed: int,
    wave_amp: float = 17.0,
    thickness: float = 18.0,
) -> Image.Image:
    """Synthetic Cubism faceted geometric ribbon strip with bold charcoal contour & color planes."""
    rng = np.random.default_rng(seed)
    canvas = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(canvas)

    n_seg = 12
    xs = np.linspace(12.0, w - 12.0, n_seg + 1)
    phase = rng.uniform(0.0, math.tau)
    cy = h * 0.5 + np.sin(np.linspace(0.0, math.pi * 2.1, n_seg + 1) + phase) * wave_amp
    half_t = thickness * (0.45 + 0.55 * np.sin(np.linspace(0.18, math.pi - 0.18, n_seg + 1)))

    charcoal = (24, 22, 26, 255)
    for i in range(n_seg):
        p0 = (float(xs[i]), float(cy[i] - half_t[i]))
        p1 = (float(xs[i + 1]), float(cy[i + 1] - half_t[i + 1]))
        p2 = (float(xs[i + 1]), float(cy[i + 1] + half_t[i + 1]))
        p3 = (float(xs[i]), float(cy[i] + half_t[i]))
        col_a = palette[i % len(palette)] + (255,)
        col_b = palette[(i + 2) % len(palette)] + (255,)
        # Diagonal cubist facet split inside each ribbon segment!
        draw.polygon([p0, p1, p2], fill=col_a, outline=charcoal)
        draw.polygon([p0, p2, p3], fill=col_b, outline=charcoal)
        draw.line([p0, p1, p2, p3, p0], fill=charcoal, width=3)
        draw.line([p0, p2], fill=charcoal, width=2)

    return canvas


def paint_picasso_charm(size: int, kind: str) -> Image.Image:
    """Synthetic Cubism geometric faceted star / crescent charm with bold charcoal contours."""
    im = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(im)
    c = size * 0.5
    charcoal = (22, 20, 24, 255)

    if kind == "star5":
        r_out, r_in = size * 0.43, size * 0.19
        pts = []
        for i in range(10):
            a = -math.pi * 0.5 + i * math.pi / 5.0
            r = r_out if i % 2 == 0 else r_in
            pts.append((c + math.cos(a) * r, c + math.sin(a) * r))
        # Faceted dual-color cubist star (cadmium gold + terracotta + cobalt triangles)
        cols = [(238, 184, 52, 255), (212, 86, 46, 255), (42, 92, 178, 255), (242, 232, 204, 255)]
        for i in range(5):
            a0 = pts[(i * 2) % 10]
            a1 = pts[(i * 2 + 1) % 10]
            a2 = pts[(i * 2 - 1) % 10]
            draw.polygon([(c, c), a2, a0], fill=cols[i % 4])
            draw.polygon([(c, c), a0, a1], fill=cols[(i + 1) % 4])
        draw.line(pts + [pts[0]], fill=charcoal, width=3)
        for i in range(5):
            draw.line([(c, c), pts[i * 2]], fill=charcoal, width=2)
    elif kind == "star4":
        r_out, r_in = size * 0.44, size * 0.15
        pts = []
        for i in range(8):
            a = -math.pi * 0.5 + i * math.pi / 4.0
            r = r_out if i % 2 == 0 else r_in
            pts.append((c + math.cos(a) * r, c + math.sin(a) * r))
        cols = [(44, 114, 186, 255), (244, 234, 204, 255), (218, 92, 48, 255), (240, 188, 56, 255)]
        for i in range(4):
            draw.polygon([(c, c), pts[(i * 2 - 1) % 8], pts[i * 2]], fill=cols[i])
            draw.polygon([(c, c), pts[i * 2], pts[(i * 2 + 1) % 8]], fill=cols[(i + 2) % 4])
        draw.line(pts + [pts[0]], fill=charcoal, width=3)
        draw.line([pts[0], pts[4]], fill=charcoal, width=2)
        draw.line([pts[2], pts[6]], fill=charcoal, width=2)
    else:
        # Angular faceted Picasso crescent moon
        outer = []
        inner = []
        for i in range(13):
            a = -math.pi * 0.64 + i * (math.pi * 1.28 / 12.0)
            outer.append((c - 4 + math.cos(a) * size * 0.39, c + math.sin(a) * size * 0.39))
        for i in range(12, -1, -1):
            a = -math.pi * 0.56 + i * (math.pi * 1.12 / 12.0)
            inner.append((c + 10 + math.cos(a) * size * 0.28, c + math.sin(a) * size * 0.29))
        draw.polygon(outer + inner, fill=(244, 234, 206, 255))
        # Split lower half in cadmium gold for dual-plane cubist look
        mid_poly = outer[6:] + inner[:7]
        draw.polygon(mid_poly, fill=(238, 184, 54, 255))
        draw.line(outer + inner + [outer[0]], fill=charcoal, width=3)
        draw.line([outer[6], inner[6]], fill=charcoal, width=2)

    return im


def build_picasso_spine_skin() -> None:
    PICASSO_WORK.mkdir(parents=True, exist_ok=True)
    PICASSO_PARTS_DIR.mkdir(parents=True, exist_ok=True)

    parts_meta = json.loads((WORK / "parts_meta.json").read_text(encoding="utf-8"))
    orig_clean = np.array(Image.open(WORK / "imagination_beast_clean.png").convert("RGBA"))
    H, W = orig_clean.shape[:2]  # 795 x 1404

    raw_rgb = np.array(Image.open(SRC_DIR / "picasso_whale_raw.jpg").convert("RGB"))
    pic_rgba = chroma_key_green_decontaminated(raw_rgb)

    # Align Picasso whale bounding box cleanly onto canonical orig_clean whale bounding box
    ys_o, xs_o = np.where(orig_clean[:, :, 3] > 20)
    ox0, oy0, ox1, oy1 = int(xs_o.min()), int(ys_o.min()), int(xs_o.max()), int(ys_o.max())
    ow, oh = ox1 - ox0 + 1, oy1 - oy0 + 1

    ys_p, xs_p = np.where(pic_rgba[:, :, 3] > 24)
    px0, py0, px1, py1 = int(xs_p.min()), int(ys_p.min()), int(xs_p.max()), int(ys_p.max())
    crop_p = pic_rgba[py0:py1 + 1, px0:px1 + 1]
    resized_p = cv2.resize(crop_p, (ow, oh), interpolation=cv2.INTER_AREA)

    canvas = np.zeros((H, W, 4), dtype=np.uint8)
    canvas[oy0:oy0 + oh, ox0:ox0 + ow] = resized_p

    # Fine-tune rigid translation for maximum silhouette IoU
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

    print(f"[Picasso Whale] Aligned to ({ox0},{oy0},{ow},{oh}) shift={best_shift} IoU={best_iou:.3f}")
    Image.fromarray(canvas, "RGBA").save(PICASSO_WORK / "picasso_whale_aligned.png")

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
        # Fill any slight inner silhouette deficit cleanly with nearest solid pixel inside canvas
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

    # Reconstruct torso behind fin_near with crisp Synthetic Cubism geometric planes (zero blurry smudge!)
    torso_full = np.zeros((H, W, 4), dtype=np.uint8)
    fin_overlap = (mask_fin_near > 90) & (mask_torso > 40)
    missing_torso = (mask_torso > 120) & (canvas[:, :, 3] < 120)
    inpaint_rgb = cv2.inpaint(canvas[:, :, :3], ((fin_overlap | missing_torso).astype(np.uint8) * 255), 5, cv2.INPAINT_NS)
    yy_t, xx_t = np.mgrid[0:H, 0:W].astype(np.float32)
    # Crisp angular cubist facet tint + charcoal structural seam behind near pectoral fin
    facet_split = (xx_t * 0.72 + yy_t * 0.69) > 845.0
    cubist_fill = np.where(
        facet_split[:, :, None],
        np.array([224.0, 174.0, 62.0], dtype=np.float32),
        np.array([34.0, 84.0, 110.0], dtype=np.float32),
    )
    inpaint_f = inpaint_rgb.astype(np.float32) * 0.52 + cubist_fill * 0.48
    seam_line = np.abs((xx_t * 0.72 + yy_t * 0.69) - 845.0) < 2.2
    inpaint_f[seam_line] = np.array([24.0, 22.0, 26.0], dtype=np.float32)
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

    # Mouth interior: bold Cubist angular plum-crimson geometric vortex!
    mx0, my0, mw_b, mh_b = box_mouth
    yy_m, xx_m = np.mgrid[0:mh_b, 0:mw_b].astype(np.float32)
    r_m = np.hypot((xx_m - mw_b * 0.34) / 1.32, yy_m - mh_b * 0.48)
    ang_m = np.arctan2(yy_m - mh_b * 0.48, (xx_m - mw_b * 0.34) / 1.32)
    poly_r = r_m * (1.0 + 0.14 * np.cos(ang_m * 5.0))
    ring_idx = np.floor(poly_r / 18.0)
    ring_frac = (poly_r % 18.0) / 18.0
    is_charcoal = (ring_frac < 0.14) | (np.abs(np.sin(ang_m * 3.0)) < 0.06)
    shade = np.clip(0.95 - ring_idx * 0.10, 0.28, 1.0)
    m_r = np.where(is_charcoal, 22.0, 128.0 * shade)
    m_g = np.where(is_charcoal, 18.0, 38.0 * shade)
    m_b = np.where(is_charcoal, 26.0, 74.0 * shade)
    m_rgb = np.clip(np.dstack([m_r, m_g, m_b]), 0, 255).astype(np.uint8)
    part_mouth = np.dstack([m_rgb, mask_mouth[my0:my0 + mh_b, mx0:mx0 + mw_b]])

    picasso_parts: dict[str, Image.Image] = {
        "torso_mesh": Image.fromarray(part_torso, "RGBA"),
        "mouth_interior": Image.fromarray(part_mouth, "RGBA"),
        "jaw_lower": Image.fromarray(part_jaw, "RGBA"),
        "eye_iris": Image.fromarray(part_eye, "RGBA"),
        "fin_near": Image.fromarray(part_fin_near, "RGBA"),
        "fin_far": Image.fromarray(part_fin_far, "RGBA"),
        "ribbon_cobalt": paint_picasso_ribbon(
            parts_meta["parts"]["ribbon_cobalt"]["w"],
            parts_meta["parts"]["ribbon_cobalt"]["h"],
            palette=[(38, 92, 178), (242, 232, 204), (30, 114, 118), (238, 182, 48)],
            seed=601, wave_amp=16.0, thickness=18.0,
        ),
        "ribbon_gold": paint_picasso_ribbon(
            parts_meta["parts"]["ribbon_gold"]["w"],
            parts_meta["parts"]["ribbon_gold"]["h"],
            palette=[(240, 186, 52), (214, 84, 44), (244, 234, 208), (42, 96, 176)],
            seed=602, wave_amp=15.0, thickness=16.0,
        ),
        "ribbon_crimson": paint_picasso_ribbon(
            parts_meta["parts"]["ribbon_crimson"]["w"],
            parts_meta["parts"]["ribbon_crimson"]["h"],
            palette=[(210, 72, 46), (240, 186, 52), (28, 108, 112), (242, 232, 204)],
            seed=603, wave_amp=14.0, thickness=15.0,
        ),
        "doodle_star_a": paint_picasso_charm(parts_meta["parts"]["doodle_star_a"]["w"], "star5"),
        "doodle_star_b": paint_picasso_charm(parts_meta["parts"]["doodle_star_b"]["w"], "star4"),
        "doodle_crescent": paint_picasso_charm(parts_meta["parts"]["doodle_crescent"]["w"], "crescent"),
    }

    for pname, pim in picasso_parts.items():
        pim.save(PICASSO_PARTS_DIR / f"{pname}.png")

    # Pack Page 3 (`imagination_beast_picasso.png`) at BIT-EXACT 1:1 UV coordinates matching Page 1!
    atlas_path = SPINE_OUT / "imagination_beast.atlas"
    existing_atlas = atlas_path.read_text(encoding="utf-8")
    p3_marker = "\nimagination_beast_picasso.png\n"
    if p3_marker in existing_atlas:
        base_plus_collage = existing_atlas.split(p3_marker, 1)[0].rstrip("\n") + "\n"
    else:
        base_plus_collage = existing_atlas.rstrip("\n") + "\n"

    # Parse Page 1's exact (PW, PH) and part (rx, ry, rw, rh) cleanly
    p1_section = base_plus_collage.split("\nimagination_beast_collage.png\n", 1)[0]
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
    assert set(rects.keys()) == set(picasso_parts.keys()), f"Part mismatch: {set(rects) ^ set(picasso_parts)}"
    for key, pim in picasso_parts.items():
        assert pim.size == p1_sizes[key], f"Picasso part '{key}' size {pim.size} != Page 1 size {p1_sizes[key]}"

    page = Image.new("RGBA", (PW, PH), (0, 0, 0, 0))
    for key, (rx, ry) in rects.items():
        page.paste(picasso_parts[key], (rx, ry))
    page_bled = Image.fromarray(bleed_transparent_rgb(np.array(page), iterations=2), "RGBA")
    page_bled.save(SPINE_OUT / "imagination_beast_picasso.png", optimize=True)

    page3_lines = [
        "",
        "imagination_beast_picasso.png",
        f"size: {PW},{PH}",
        "format: RGBA8888",
        "filter: Linear,Linear",
        "repeat: none",
    ]
    for key in rects:
        rx, ry = rects[key]
        iw, ih = picasso_parts[key].size
        page3_lines += [
            f"picasso/{key}",
            "  rotate: false",
            f"  xy: {rx}, {ry}",
            f"  size: {iw}, {ih}",
            f"  orig: {iw}, {ih}",
            "  offset: 0, 0",
            "  index: -1",
        ]
    full_atlas = base_plus_collage + "\n".join(page3_lines) + "\n"
    atlas_path.write_text(full_atlas, encoding="utf-8", newline="\n")

    spatlas_path = SPINE_OUT / "imagination_beast.spatlas"
    spatlas = json.loads(spatlas_path.read_text(encoding="utf-8"))
    spatlas["atlas_data"] = full_atlas
    spatlas_path.write_text(json.dumps(spatlas, indent=2), encoding="utf-8", newline="\n")

    # Add native 'picasso' skin cleanly to imagination_beast.spjson (preserving 'default' & 'collage'!)
    spjson_path = SPINE_OUT / "imagination_beast.spjson"
    spjson = json.loads(spjson_path.read_text(encoding="utf-8"))
    default_skin = next(s for s in spjson["skins"] if s["name"] == "default")
    picasso_attachments = copy.deepcopy(default_skin["attachments"])
    for slot_name, slot_atts in picasso_attachments.items():
        for att_name, att in slot_atts.items():
            orig_path = att.get("path", att_name)
            att["path"] = f"picasso/{orig_path}"

    spjson["skins"] = [s for s in spjson["skins"] if s["name"] != "picasso"]
    spjson["skins"].append({"name": "picasso", "attachments": picasso_attachments})
    spjson_path.write_text(json.dumps(spjson, separators=(",", ":")), encoding="utf-8", newline="\n")

    # Side-by-side audit comparing default vs reconstructed Picasso whale
    bg = np.full((H, W, 3), (28, 30, 38), dtype=np.float32)
    def comp_layer(dst, part_arr, bx, by):
        ph_l, pw_l = part_arr.shape[:2]
        a = part_arr[:, :, 3:4].astype(np.float32) / 255.0
        dst[by:by + ph_l, bx:bx + pw_l] = dst[by:by + ph_l, bx:bx + pw_l] * (1.0 - a) + part_arr[:, :, :3].astype(np.float32) * a
    recon_pic = bg.copy()
    for lname in ["fin_far", "mouth_interior", "torso_mesh", "eye_iris", "jaw_lower", "fin_near"]:
        pm = parts_meta["parts"][lname]
        comp_layer(recon_pic, np.array(picasso_parts[lname]), pm["x0"], pm["y0"])
    orig_vis = bg * (1.0 - orig_clean[:, :, 3:4].astype(np.float32) / 255.0) + orig_clean[:, :, :3].astype(np.float32) * (orig_clean[:, :, 3:4].astype(np.float32) / 255.0)
    audit_pair = np.hstack([
        cv2.resize(orig_vis.astype(np.uint8), (702, 398), interpolation=cv2.INTER_AREA),
        cv2.resize(recon_pic.astype(np.uint8), (702, 398), interpolation=cv2.INTER_AREA),
    ])
    Image.fromarray(audit_pair).save(PICASSO_WORK / "picasso_skin_audit.png")
    print(f"[Picasso Spine Skin] Packed 12 parts -> imagination_beast_picasso.png ({PW}x{PH}) at 1:1 Page 1 UVs!")


# ==============================================================================
# 3. CHROMA-KEY EXTRACT 6 PICASSO CUBIST STAGE & VFX CUTOUTS
# ==============================================================================
def _fit_with_cubist_shadow(
    rgba: np.ndarray,
    out_w: int,
    out_h: int,
    margin: int = 12,
    shadow_dx: int = 4,
    shadow_dy: int = 6,
    shadow_alpha: float = 0.42,
) -> Image.Image:
    ys, xs = np.where(rgba[:, :, 3] > 20)
    assert len(xs) > 0, "Empty cutout cell!"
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

    # Hard-edged Picasso cubist shadow plane offset cleanly behind the cutout!
    sh_a = (res[:, :, 3].astype(np.float32) * shadow_alpha).astype(np.uint8)
    sh_a = cv2.GaussianBlur(sh_a, (5, 5), 1.4)
    sh_rgba = np.zeros((nh, nw, 4), dtype=np.uint8)
    sh_rgba[:, :, :3] = (18, 16, 22)
    sh_rgba[:, :, 3] = sh_a
    canvas.alpha_composite(Image.fromarray(sh_rgba, "RGBA"), (ox + shadow_dx, oy + shadow_dy))
    canvas.alpha_composite(Image.fromarray(res, "RGBA"), (ox, oy))
    return canvas


def build_picasso_theatre_props() -> None:
    THEATRE_OUT.mkdir(parents=True, exist_ok=True)
    sheet = np.array(Image.open(SRC_DIR / "picasso_props_sheet_raw.jpg").convert("RGB"))
    sh, sw = sheet.shape[:2]
    row_h = sh // 2
    col_w = sw // 3

    specs = [
        (0, 0, "picasso_sun_moon_medallion.png", 240, 240),
        (0, 1, "picasso_guitar_cutout.png", 256, 256),
        (0, 2, "picasso_halo_ring.png", 384, 384),
        (1, 0, "picasso_prism_shard.png", 224, 224),
        (1, 1, "picasso_dove_wing.png", 240, 200),
        (1, 2, "picasso_cleave_blade.png", 288, 288),
    ]
    for r, c, fname, ow, oh in specs:
        cell = sheet[r * row_h:(r + 1) * row_h, c * col_w:(c + 1) * col_w]
        rgba = chroma_key_green_decontaminated(cell)
        out = _fit_with_cubist_shadow(rgba, ow, oh, margin=12)
        out.save(THEATRE_OUT / fname, optimize=True)
    print(f"[Picasso Theatre Props] Extracted 6 Synthetic Cubism cutouts -> {THEATRE_OUT}")


# ==============================================================================
# 4. DECONSTRUCTED SPLIT-CARD OVERLAY ASSETS (images/vfx/ui/card/deconstructed/)
# ==============================================================================
def _add_paint_grain(im: Image.Image, seed: int, strength: float = 5.0) -> Image.Image:
    arr = np.array(im).astype(np.float32)
    rng = np.random.default_rng(seed)
    noise = rng.normal(0.0, strength, arr[:, :, :3].shape).astype(np.float32)
    mask = arr[:, :, 3:4] > 20
    arr[:, :, :3] = np.where(mask, np.clip(arr[:, :, :3] + noise, 0, 255), arr[:, :, :3])
    return Image.fromarray(arr.astype(np.uint8), "RGBA")


def build_deconstructed_card_assets() -> None:
    CARD_OUT.mkdir(parents=True, exist_ok=True)
    charcoal = (24, 20, 26, 255)
    ivory = (239, 229, 205, 255)
    cream_dark = (218, 205, 178, 255)
    terracotta = (210, 82, 46, 255)
    cobalt = (42, 94, 176, 255)
    cadmium = (238, 184, 52, 255)
    viridian = (36, 114, 114, 255)

    # 1. deconstructed_desc_void.png (340x176): Covers Description box on Portrait Half (卡面片)!
    #    Looks unmistakably like the description panel was sliced away into a Picasso Cubist blank geometric canvas!
    dw, dh = 340, 176
    desc_im = Image.new("RGBA", (dw, dh), (0, 0, 0, 0))
    d = ImageDraw.Draw(desc_im)
    outer = [(14, 14), (118, 8), (242, 16), (328, 10), (322, 94), (330, 162), (218, 168), (94, 160), (10, 166), (18, 84)]
    # Cast shadow
    sh_poly = [(x + 4, y + 6) for x, y in outer]
    d.polygon(sh_poly, fill=(16, 14, 20, 118))
    # Matte ivory-cream geometric base
    d.polygon(outer, fill=ivory)
    # Bold Synthetic Cubism corner & edge color planes framing the empty center!
    d.polygon([(14, 14), (118, 8), (88, 54), (18, 84)], fill=terracotta)
    d.polygon([(242, 16), (328, 10), (322, 94), (264, 58)], fill=cobalt)
    d.polygon([(18, 84), (66, 118), (94, 160), (10, 166)], fill=cadmium)
    d.polygon([(264, 112), (322, 94), (330, 162), (218, 168)], fill=viridian)
    # Recessed empty geometric canvas pane in the middle (subtle diagonal perspective fracture lines!)
    inner = [(56, 36), (278, 34), (288, 138), (50, 142)]
    d.polygon(inner, fill=cream_dark)
    d.polygon([(56, 36), (178, 35), (148, 140), (50, 142)], fill=(228, 217, 192, 255))
    # Subtle cubist cross-perspective diagonals inside the empty canvas (clearly reads "EMPTY / SLICED OUT")
    d.line([(56, 36), (288, 138)], fill=(120, 108, 92, 115), width=2)
    d.line([(278, 34), (50, 142)], fill=(120, 108, 92, 115), width=2)
    d.line([(178, 35), (148, 140)], fill=(40, 34, 42, 160), width=2)
    # Crisp charcoal structural outlines
    d.line(outer + [outer[0]], fill=charcoal, width=4)
    d.line(inner + [inner[0]], fill=charcoal, width=3)
    d.line([(118, 8), (88, 54), (18, 84)], fill=charcoal, width=3)
    d.line([(242, 16), (264, 58), (322, 94)], fill=charcoal, width=3)
    d.line([(66, 118), (94, 160)], fill=charcoal, width=3)
    d.line([(264, 112), (218, 168)], fill=charcoal, width=3)
    _add_paint_grain(desc_im, seed=901, strength=5.0).save(CARD_OUT / "deconstructed_desc_void.png", optimize=True)

    # 2. deconstructed_portrait_void.png (300x236): Covers Portrait window on Description Half (描述片)!
    #    Picasso Cubist empty easel / geometric void where the card's artwork was sliced cleanly away!
    pw, ph = 300, 236
    port_im = Image.new("RGBA", (pw, ph), (0, 0, 0, 0))
    p = ImageDraw.Draw(port_im)
    p_outer = [(10, 12), (148, 6), (290, 14), (286, 122), (292, 224), (146, 230), (8, 222), (14, 116)]
    p.polygon([(x + 4, y + 6) for x, y in p_outer], fill=(16, 14, 20, 125))
    p.polygon(p_outer, fill=(232, 222, 198, 255))
    # Bold angular Synthetic Cubism frame shards
    p.polygon([(10, 12), (124, 8), (82, 62), (14, 116)], fill=cobalt)
    p.polygon([(192, 10), (290, 14), (286, 114), (228, 64)], fill=terracotta)
    p.polygon([(14, 116), (68, 168), (112, 226), (8, 222)], fill=viridian)
    p.polygon([(232, 162), (286, 122), (292, 224), (186, 228)], fill=cadmium)
    # Recessed hollow easel canvas in center with Picasso cubist eye-silhouette outline & perspective grid!
    p_inner = [(44, 38), (254, 34), (260, 196), (40, 200)]
    p.polygon(p_inner, fill=(44, 42, 52, 255))
    p.polygon([(44, 38), (156, 36), (132, 198), (40, 200)], fill=(58, 54, 66, 255))
    p.polygon([(156, 36), (254, 34), (260, 118), (144, 122)], fill=(38, 48, 64, 255))
    # Geometric cubist diagonal void cut-lines & tiny empty picture-frame corner brackets
    p.line([(44, 38), (260, 196)], fill=(216, 202, 174, 130), width=2)
    p.line([(254, 34), (40, 200)], fill=(216, 202, 174, 130), width=2)
    p.line([(156, 36), (132, 198)], fill=(238, 184, 52, 185), width=2)
    # Minimalist geometric dashed empty-portrait diamond right in the middle
    cx, cy = 150, 116
    diamond = [(cx, cy - 42), (cx + 52, cy), (cx, cy + 42), (cx - 52, cy)]
    p.polygon(diamond, fill=(32, 30, 38, 220))
    p.line(diamond + [diamond[0]], fill=(240, 228, 198, 220), width=3)
    p.line([(cx - 32, cy), (cx + 32, cy)], fill=(210, 82, 46, 210), width=2)
    # Bold charcoal borders
    p.line(p_outer + [p_outer[0]], fill=charcoal, width=4)
    p.line(p_inner + [p_inner[0]], fill=charcoal, width=3)
    p.line([(124, 8), (82, 62), (14, 116)], fill=charcoal, width=3)
    p.line([(192, 10), (228, 64), (286, 114)], fill=charcoal, width=3)
    p.line([(68, 168), (112, 226)], fill=charcoal, width=3)
    p.line([(232, 162), (186, 228)], fill=charcoal, width=3)
    _add_paint_grain(port_im, seed=902, strength=5.0).save(CARD_OUT / "deconstructed_portrait_void.png", optimize=True)

    # 3. deconstructed_cost_badge.png (112x112): Angular Picasso Cubist polygon over energy orb!
    cw = 112
    cost_im = Image.new("RGBA", (cw, cw), (0, 0, 0, 0))
    cd = ImageDraw.Draw(cost_im)
    hex_pts = [(56, 8), (98, 26), (104, 72), (62, 104), (16, 86), (10, 38)]
    cd.polygon([(x + 3, y + 4) for x, y in hex_pts], fill=(16, 14, 20, 128))
    cd.polygon(hex_pts, fill=cadmium)
    cd.polygon([(56, 8), (98, 26), (58, 56), (10, 38)], fill=ivory)
    cd.polygon([(98, 26), (104, 72), (62, 104), (58, 56)], fill=(230, 164, 48, 255))
    cd.line(hex_pts + [hex_pts[0]], fill=charcoal, width=4)
    cd.line([(10, 38), (58, 56), (98, 26)], fill=charcoal, width=2)
    cd.line([(58, 56), (62, 104)], fill=charcoal, width=2)
    _add_paint_grain(cost_im, seed=903, strength=4.0).save(CARD_OUT / "deconstructed_cost_badge.png", optimize=True)

    # 4. deconstructed_corner_shard.png (96x96): Angular Synthetic Cubism corner prism!
    sw_c = 96
    sh_im = Image.new("RGBA", (sw_c, sw_c), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sh_im)
    s_pts = [(12, 14), (84, 10), (88, 78), (44, 52)]
    sd.polygon([(x + 3, y + 4) for x, y in s_pts], fill=(16, 14, 20, 118))
    sd.polygon([(12, 14), (84, 10), (44, 52)], fill=terracotta)
    sd.polygon([(84, 10), (88, 78), (44, 52)], fill=cobalt)
    sd.polygon([(48, 12), (84, 10), (66, 42)], fill=cadmium)
    sd.line(s_pts + [s_pts[0]], fill=charcoal, width=4)
    sd.line([(84, 10), (44, 52)], fill=charcoal, width=3)
    _add_paint_grain(sh_im, seed=904, strength=4.0).save(CARD_OUT / "deconstructed_corner_shard.png", optimize=True)
    print(f"[Deconstructed Card Assets] Generated 4 Picasso card fracture patches -> {CARD_OUT}")


def write_manifest() -> None:
    manifest = {
        "style": "picasso",
        "theme": "Pablo Picasso Synthetic Cubism (The Weeping Woman / Three Musicians) — High-Contrast Geometric Planes & Split-Perspective Deconstruction",
        "generator": "image-generator (Antigravity built-in) + build_picasso_assets.py",
        "assets": {
            "corridor": "images/rooms/imagination_beast/picasso_corridor.png",
            "corridor_flow": "images/rooms/imagination_beast/picasso_corridor_flow.png",
            "sky": "images/rooms/imagination_beast/picasso_sky_panorama.png",
            "sky_flow": "images/rooms/imagination_beast/picasso_sky_flow.png",
            "spine_skin": "STS2_Things/animations/monsters/imagination_beast/imagination_beast_picasso.png",
            "theatre_motion_props": [
                "images/vfx/imagination_beast/picasso/picasso_sun_moon_medallion.png",
                "images/vfx/imagination_beast/picasso/picasso_guitar_cutout.png",
                "images/vfx/imagination_beast/picasso/picasso_halo_ring.png",
                "images/vfx/imagination_beast/picasso/picasso_prism_shard.png",
                "images/vfx/imagination_beast/picasso/picasso_dove_wing.png",
                "images/vfx/imagination_beast/picasso/picasso_cleave_blade.png",
            ],
            "card_patches": [
                "images/vfx/ui/card/deconstructed/deconstructed_desc_void.png",
                "images/vfx/ui/card/deconstructed/deconstructed_portrait_void.png",
                "images/vfx/ui/card/deconstructed/deconstructed_cost_badge.png",
                "images/vfx/ui/card/deconstructed/deconstructed_corner_shard.png",
            ],
        },
    }
    (SRC_DIR / "manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8", newline="\n")


def main() -> None:
    if "--skin-only" in sys.argv:
        build_picasso_spine_skin()
        print("PICASSO_SKIN_BUILD_PASS")
        return
    build_picasso_corridor_and_sky()
    build_picasso_spine_skin()
    build_picasso_theatre_props()
    build_deconstructed_card_assets()
    write_manifest()
    print("PICASSO_ASSET_BUILD_PASS")


if __name__ == "__main__":
    main()
