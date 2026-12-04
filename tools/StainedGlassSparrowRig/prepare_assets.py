"""Prepare clean RGBA hero art & power icon assets for ThingsStainedGlassSparrow (彩窗残翼)."""
from __future__ import annotations

from collections import deque
from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
ARTIFACT_DIR = Path(r"C:\Users\adner\.gemini\antigravity\brain\0899935f-0514-4d21-8fcb-64526aed1c61")

RAW_SPARROW = ARTIFACT_DIR / "stained_glass_sparrow_hero_v1_1796033213536.jpg"
RAW_POWER = ARTIFACT_DIR / "prism_refraction_power_raw_v1_1796033212125.jpg"

OUT_SPARROW_RGBA = HERE / "source" / "stained_glass_sparrow_hero_rgba.png"
OUT_POWER_256 = ROOT / "images" / "powers" / "things_prism_refraction_power.png"
OUT_POWER_64 = ROOT / "images" / "powers" / "things_prism_refraction_power_packed.png"
OUT_POWER_TRES = ROOT / "images" / "atlases" / "power_atlas.sprites" / "things_prism_refraction_power.tres"
OUT_AUDIT = ARTIFACT_DIR / "scratch" / "stained_glass_assets_audit.png"


def extract_white_bg_clean(img_rgb: np.ndarray, bg_lum: float = 230.0, bg_sat: float = 28.0) -> np.ndarray:
    """Border-seeded white-background extraction with narrow-band anti-aliasing & inward RGB decontamination.
    Preserves ALL interior cream/ivory/white regions untouched!
    """
    h, w, _ = img_rgb.shape
    f = img_rgb.astype(np.float32)
    lum = 0.299 * f[..., 0] + 0.587 * f[..., 1] + 0.114 * f[..., 2]
    sat = f.max(axis=2) - f.min(axis=2)
    is_bg = (lum >= bg_lum) & (sat <= bg_sat)

    outer_bg = np.zeros((h, w), dtype=np.uint8)
    q: deque[tuple[int, int]] = deque()
    for x in range(w):
        for y in (0, h - 1):
            if is_bg[y, x] and not outer_bg[y, x]:
                outer_bg[y, x] = 1
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if is_bg[y, x] and not outer_bg[y, x]:
                outer_bg[y, x] = 1
                q.append((y, x))
    while q:
        cy, cx = q.popleft()
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            ny, nx = cy + dy, cx + dx
            if 0 <= ny < h and 0 <= nx < w and not outer_bg[ny, nx] and is_bg[ny, nx]:
                outer_bg[ny, nx] = 1
                q.append((ny, nx))

    # Build soft alpha ONLY in the 2px rim adjacent to outer_bg
    k3 = np.ones((3, 3), np.uint8)
    k5 = np.ones((5, 5), np.uint8)
    rim1 = (cv2.dilate(outer_bg, k3, iterations=1) > 0) & (outer_bg == 0)
    rim2 = (cv2.dilate(outer_bg, k5, iterations=1) > 0) & (outer_bg == 0)

    alpha = np.where(outer_bg == 1, 0.0, 1.0).astype(np.float32)

    # For rim pixels blended against white (255,255,255), estimate opacity from darkness vs pure white
    dist_white = np.sqrt(((255.0 - f) ** 2).sum(axis=2)) / math.sqrt(3.0)
    # Dark lead/border pixels have dist_white ~ 150-230; JPEG anti-aliased fringe has dist_white ~ 10-140
    rim_alpha = np.clip((dist_white - 36.0) / 138.0, 0.0, 1.0)
    alpha[rim1] = np.minimum(alpha[rim1], rim_alpha[rim1])
    # Slightly soften outer 2nd ring if bright near-white
    very_bright_rim2 = rim2 & (~rim1) & (lum >= 195.0) & (sat <= 32.0)
    alpha[very_bright_rim2] = np.minimum(alpha[very_bright_rim2], np.clip((235.0 - lum[very_bright_rim2]) / 65.0, 0.0, 1.0))

    # Inward color decontamination: copy RGB of nearest solid interior pixel (alpha >= 0.96 and not rim2)
    solid_interior = (alpha >= 0.96) & (~rim2)
    _, labels = cv2.distanceTransformWithLabels(
        (~solid_interior).astype(np.uint8), cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL
    )
    solid_ys, solid_xs = np.where(solid_interior)
    idx = np.clip(labels - 1, 0, len(solid_ys) - 1)
    nearest_rgb = f[solid_ys[idx], solid_xs[idx]]

    out_rgb = f.copy()
    # Completely replace outer 2px rim RGB with interior lead-border color where semi-transparent or light-polluted
    out_rgb[rim1] = nearest_rgb[rim1]
    decontam_mask = ((alpha > 0.0) & (alpha < 0.98)) | (rim2 & (lum > 145.0) & (sat < 40.0))
    blend = np.where(rim1, 1.0, np.clip((0.98 - alpha) / 0.70, 0.55, 1.0))[..., None]
    out_rgb = np.where(decontam_mask[..., None], f * (1.0 - blend) + nearest_rgb * blend, out_rgb)

    # Zero RGB on fully transparent pixels for clean mipmaps/compression
    out_rgb[alpha < 0.03] = 0.0
    alpha[alpha < 0.03] = 0.0

    rgba = np.dstack([
        np.clip(np.round(out_rgb), 0, 255).astype(np.uint8),
        np.clip(np.round(alpha * 255.0), 0, 255).astype(np.uint8),
    ])
    return rgba


import math  # noqa: E402


def prepare_sparrow() -> Image.Image:
    raw = np.asarray(Image.open(RAW_SPARROW).convert("RGB"))
    rgba = extract_white_bg_clean(raw, bg_lum=228.0, bg_sat=30.0)
    ys, xs = np.where(rgba[..., 3] > 20)
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    crop = rgba[y0:y1, x0:x1]
    ch, cw = crop.shape[:2]

    # Place cleanly centered on a generous 1200x1200 canvas (~10% breathing margin all around)
    canvas_size = 1200
    target_max = 980
    scale = target_max / max(cw, ch)
    nw, nh = int(round(cw * scale)), int(round(ch * scale))
    pil_crop = Image.fromarray(crop, "RGBA").resize((nw, nh), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (canvas_size, canvas_size), (0, 0, 0, 0))
    px = (canvas_size - nw) // 2
    py = (canvas_size - nh) // 2 - 12  # slight lift so talons clear bottom comfortably
    canvas.paste(pil_crop, (px, py), pil_crop)

    OUT_SPARROW_RGBA.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(OUT_SPARROW_RGBA)
    print(f"Saved sparrow RGBA {canvas.size} (sprite {nw}x{nh} at {px},{py}) -> {OUT_SPARROW_RGBA}")
    return canvas


def prepare_power_icon() -> tuple[Image.Image, Image.Image]:
    raw = np.asarray(Image.open(RAW_POWER).convert("RGB"))
    rgba = extract_white_bg_clean(raw, bg_lum=230.0, bg_sat=26.0)
    ys, xs = np.where(rgba[..., 3] > 20)
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    crop = Image.fromarray(rgba[y0:y1, x0:x1], "RGBA")

    # Fit cleanly inside 256x256 matching existing mod powers (~222px max dim)
    cw, ch = crop.size
    scale = 222.0 / max(cw, ch)
    nw, nh = int(round(cw * scale)), int(round(ch * scale))
    resized_256 = crop.resize((nw, nh), Image.Resampling.LANCZOS)
    icon_256 = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    icon_256.paste(resized_256, ((256 - nw) // 2, (256 - nh) // 2), resized_256)

    icon_64 = icon_256.resize((64, 64), Image.Resampling.LANCZOS)

    OUT_POWER_256.parent.mkdir(parents=True, exist_ok=True)
    icon_256.save(OUT_POWER_256)
    icon_64.save(OUT_POWER_64)

    OUT_POWER_TRES.parent.mkdir(parents=True, exist_ok=True)
    OUT_POWER_TRES.write_text(
        '[gd_resource type="AtlasTexture" load_steps=2 format=3]\n\n'
        '[ext_resource type="Texture2D" path="res://images/powers/things_prism_refraction_power_packed.png" id="1"]\n\n'
        '[resource]\n'
        'atlas = ExtResource("1")\n'
        'region = Rect2(0, 0, 64, 64)\n',
        encoding="utf-8",
        newline="\n",
    )
    print(f"Saved power icon 256 -> {OUT_POWER_256}")
    print(f"Saved power icon 64  -> {OUT_POWER_64}")
    print(f"Saved power atlas    -> {OUT_POWER_TRES}")
    return icon_256, icon_64


def render_audit(sparrow: Image.Image, icon_256: Image.Image, icon_64: Image.Image) -> None:
    OUT_AUDIT.parent.mkdir(parents=True, exist_ok=True)
    W, H = 1600, 900
    board = Image.new("RGB", (W, H), (22, 24, 32))
    draw = ImageDraw.Draw(board)

    # Row 1: Sparrow on Dark Corridor (#1b1d28), Mid Slate (#666b78), Bright Parchment (#ded6c4), and 1:1 Head/Wing Crop on Dark
    bgs = [
        ((27, 29, 40), "Sparrow on Dark Corridor"),
        ((102, 107, 120), "Sparrow on Mid Slate"),
        ((222, 214, 196), "Sparrow on Parchment"),
    ]
    for i, (col, label) in enumerate(bgs):
        tile = Image.new("RGB", (380, 380), col)
        thumb = sparrow.resize((360, 360), Image.Resampling.LANCZOS)
        tile.paste(thumb, (10, 10), thumb)
        board.paste(tile, (20 + i * 395, 20))
        draw.text((28 + i * 395, 26), label, fill=(255, 245, 210) if col[0] < 140 else (30, 28, 26))

    # 1:1 zoom crop of head/beak/talons/wing seam on dark bg to catch ANY white halo
    zoom = Image.new("RGB", (380, 380), (20, 22, 30))
    crop_1to1 = sparrow.crop((200, 240, 580, 620))
    zoom.paste(crop_1to1, (0, 0), crop_1to1)
    board.paste(zoom, (1205, 20))
    draw.text((1213, 26), "1:1 Edge Check (Head/Chest/Wing)", fill=(255, 245, 210))

    # Row 2: Power Icon Audit (256, 64, 32 on Dark, Slate, Parchment + Reference Comparison)
    ref_icon = Image.open(ROOT / "images" / "powers" / "things_abyssal_cover_power.png").convert("RGBA")
    power_bgs = [
        ((24, 28, 38), "Power on Dark UI"),
        ((48, 56, 70), "Power on Combat HUD Slate"),
        ((222, 214, 196), "Power on Light Parchment"),
    ]
    for i, (col, label) in enumerate(power_bgs):
        tile = Image.new("RGB", (380, 440), col)
        tile.paste(icon_256, (62, 42), icon_256)
        tile.paste(icon_64, (90, 330), icon_64)
        icon_32 = icon_256.resize((32, 32), Image.Resampling.LANCZOS)
        tile.paste(icon_32, (200, 346), icon_32)
        board.paste(tile, (20 + i * 395, 430))
        txt_col = (255, 245, 210) if col[0] < 140 else (30, 28, 26)
        draw.text((28 + i * 395, 438), f"{label} (256 / 64 / 32)", fill=txt_col)

    # Reference comparison panel
    ref_tile = Image.new("RGB", (380, 440), (30, 34, 46))
    ref_tile.paste(icon_256.resize((160, 160), Image.Resampling.LANCZOS), (20, 60), icon_256.resize((160, 160), Image.Resampling.LANCZOS))
    ref_tile.paste(ref_icon.resize((160, 160), Image.Resampling.LANCZOS), (200, 60), ref_icon.resize((160, 160), Image.Resampling.LANCZOS))
    ref_tile.paste(icon_64, (68, 270), icon_64)
    ref_tile.paste(ref_icon.resize((64, 64), Image.Resampling.LANCZOS), (248, 270), ref_icon.resize((64, 64), Image.Resampling.LANCZOS))
    board.paste(ref_tile, (1205, 430))
    draw.text((1213, 438), "Side-by-Side: Ours vs Existing Power", fill=(255, 245, 210))

    board.save(OUT_AUDIT)
    print(f"Saved visual audit board -> {OUT_AUDIT}")

    # Also render a 1200x1200 gridded coordinate map for exact Spine bone/cut placement
    grid_img = Image.new("RGB", (1200, 1200), (26, 28, 38))
    grid_img.paste(sparrow, (0, 0), sparrow)
    gd = ImageDraw.Draw(grid_img)
    for v in range(0, 1200, 50):
        col = (110, 140, 185) if v % 100 == 0 else (58, 68, 88)
        gd.line([(v, 0), (v, 1199)], fill=col, width=1)
        gd.line([(0, v), (1199, v)], fill=col, width=1)
        if v % 100 == 0:
            gd.text((v + 3, 4), str(v), fill=(255, 240, 170))
            gd.text((4, v + 3), str(v), fill=(255, 240, 170))
    grid_path = ARTIFACT_DIR / "scratch" / "sparrow_coord_grid.png"
    grid_img.save(grid_path)
    print(f"Saved coordinate grid -> {grid_path}")


if __name__ == "__main__":
    sp = prepare_sparrow()
    p256, p64 = prepare_power_icon()
    render_audit(sp, p256, p64)
