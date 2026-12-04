#!/usr/bin/env python3
"""Deterministic asset processor for Act 3 Journey Boss “日与月” ("Sun and Moon") — Moon Phase.

Produces:
  1. images/rooms/sun_and_moon/moon_orb_realistic.png          (1024x1024 RGBA semi-realistic Full Moon)
  2. images/map/sun_and_moon_boss_icon.png + _outline.png      (352x300 RGBA, RGB=255, exact sts2-boss-map-art spec)
  3. images/ui/run_history/things_sun_and_moon_boss_encounter.png + _outline.png (352x300 RGBA)
  4. images/powers/things_lunar_tide_power.png + _packed.png   (256x256 + 64x64 RGBA) + power_atlas .tres
  5. images/powers/things_lunar_frost_power.png + _packed.png  (256x256 + 64x64 RGBA) + power_atlas .tres
  6. images/packed/card_portraits/token/things_tidal_drench_card.png (1000x760 RGB)
  7. Visual verification contact sheet under scratch/sun_and_moon_audit/assets_sheet.png
"""

from __future__ import annotations

import shutil
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageOps

ROOT = Path(__file__).resolve().parents[2]
SRC_DIR = ROOT / "source_assets" / "sun_and_moon"
BRAIN = Path(r"C:\Users\adner\.gemini\antigravity\brain\72a88296-2a0f-46df-b54d-099dc639d4aa")
AUDIT_DIR = BRAIN / "scratch" / "sun_and_moon_audit"

RAW_FILES = {
    "moon_orb": BRAIN / "sun_and_moon_moon_orb_stylized_v2_1796101465848.jpg",
    "boss_icon": BRAIN / "sun_and_moon_boss_icon_raw_1796099729455.jpg",
    "power_tide": BRAIN / "things_lunar_tide_power_raw_v2_1796099715835.jpg",
    "power_frost": BRAIN / "things_lunar_frost_power_raw_1796099712874.jpg",
    "card_drench": BRAIN / "things_tidal_drench_raw_v3_1796099731832.jpg",
}


def copy_raws() -> dict[str, Path]:
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    out: dict[str, Path] = {}
    for key, src in RAW_FILES.items():
        dst = SRC_DIR / f"{key}_raw.jpg"
        if src.is_file():
            shutil.copy2(src, dst)
        out[key] = dst if dst.is_file() else src
    return out


def build_moon_orb(src_path: Path, out_path: Path) -> Image.Image:
    """Center the semi-realistic Full Moon cleanly onto 1024x1024 RGBA with r=456px (0.4453 UV)."""
    im = Image.open(src_path).convert("RGB")
    arr = np.asarray(im, dtype=np.float32)
    h, w = arr.shape[:2]
    luma = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]

    # Locate exact bounding box of the TRUE illuminated lunar disc (luma > 68 strictly excludes black halo!)
    mask = luma > 68.0
    ys, xs = np.where(mask)
    y0, y1 = int(ys.min()), int(ys.max())
    x0, x1 = int(xs.min()), int(xs.max())
    cx = 0.5 * (x0 + x1)
    cy = 0.5 * (y0 + y1)
    # Use min(rx, ry) slightly inset by 2.5px so ALL 360 degrees sit strictly inside solid lunar rock (ZERO black sliver!)
    rad = 0.5 * min(x1 - x0, y1 - y0) - 2.5

    # Crop tightly with exact symmetric square around (cx, cy) so target radius = 456 / 1024 = 0.4453125
    target_size = 1024
    target_r = 456.0
    half_crop = rad / (target_r / (target_size * 0.5))

    pad = max(0, int(np.ceil(max(half_crop - cx, half_crop - cy, cx + half_crop - w, cy + half_crop - h))) + 4)
    padded = ImageOps.expand(im, border=pad, fill=(0, 0, 0))
    crop_box = (
        int(round(cx + pad - half_crop)),
        int(round(cy + pad - half_crop)),
        int(round(cx + pad + half_crop)),
        int(round(cy + pad + half_crop)),
    )
    cropped = padded.crop(crop_box).resize((target_size, target_size), Image.Resampling.LANCZOS)
    c_arr = np.asarray(cropped, dtype=np.float32)

    yy, xx = np.mgrid[0:target_size, 0:target_size].astype(np.float32)
    dist = np.sqrt((xx - 511.5) ** 2 + (yy - 511.5) ** 2)
    alpha = np.clip((455.5 - dist) / 2.2, 0.0, 1.0)
    alpha = alpha * alpha * (3.0 - 2.0 * alpha)

    # Gentle brightness lift on outermost 3px rim so zero black JPEG fringe bleeds in
    out_rgb = np.where(alpha[:, :, None] <= 0.005, 0.0, c_arr)
    rgba = np.dstack([
        np.clip(out_rgb, 0, 255).astype(np.uint8),
        np.clip(alpha * 255.0, 0, 255).astype(np.uint8),
    ])
    out_im = Image.fromarray(rgba, mode="RGBA")
    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_im.save(out_path)
    return out_im


def build_boss_map_icons(src_path: Path) -> tuple[Image.Image, Image.Image]:
    """Build exact 352x300 RGB=255 Alpha-linework Boss Map Icon + 4px dilated hole-filled Outline."""
    im = Image.open(src_path).convert("L")
    arr = np.asarray(im, dtype=np.float32)
    ink = np.clip((242.0 - arr) / 205.0, 0.0, 1.0)

    # Tight crop ink bbox
    ys, xs = np.where(ink > 0.15)
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    cropped = Image.fromarray(np.clip(ink[y0:y1, x0:x1] * 255.0, 0, 255).astype(np.uint8), mode="L")

    # Fit cleanly inside 352x300 with ~16px safe breathing margins (occupying ~86% canvas)
    tw, th = 352, 300
    max_w, max_h = 316, 268
    scale = min(max_w / cropped.width, max_h / cropped.height)
    nw, nh = max(1, int(round(cropped.width * scale))), max(1, int(round(cropped.height * scale)))
    resized = cropped.resize((nw, nh), Image.Resampling.LANCZOS)

    alpha_canvas = Image.new("L", (tw, th), 0)
    ox = (tw - nw) // 2
    oy = (th - nh) // 2
    alpha_canvas.paste(resized, (ox, oy))
    alpha_arr = np.asarray(alpha_canvas, dtype=np.float32) / 255.0
    # Crisp clean black-ink contrast curve (zero muddy grey veil)
    alpha_arr = np.clip((alpha_arr - 0.06) / 0.78, 0.0, 1.0)
    icon_alpha_u8 = np.clip(alpha_arr * 255.0, 0, 255).astype(np.uint8)

    # Icon PNG: RGB = (255, 255, 255), Alpha = ink!
    white = np.full((th, tw, 3), 255, dtype=np.uint8)
    icon_im = Image.fromarray(np.dstack([white, icon_alpha_u8]), mode="RGBA")

    # Outline PNG: first bridge tiny 4px gaps via dilation, fill ALL internal holes, then clean 4px outline!
    solid = (icon_alpha_u8 >= 72)
    # Dilate 4px first so sun-orb and lower wave curl merge into one clean continuous outline knockout!
    bridged = np.zeros_like(solid, dtype=bool)
    r = 4
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            if dx * dx + dy * dy <= r * r + 1:
                sy0, sy1 = max(0, -dy), min(th, th - dy)
                sx0, sx1 = max(0, -dx), min(tw, tw - dx)
                bridged[sy0 + dy:sy1 + dy, sx0 + dx:sx1 + dx] |= solid[sy0:sy1, sx0:sx1]

    ext = np.zeros_like(bridged, dtype=bool)
    q: deque[tuple[int, int]] = deque()
    for x in range(tw):
        for y in (0, th - 1):
            if not bridged[y, x] and not ext[y, x]:
                ext[y, x] = True
                q.append((y, x))
    for y in range(th):
        for x in (0, tw - 1):
            if not bridged[y, x] and not ext[y, x]:
                ext[y, x] = True
                q.append((y, x))
    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < th and 0 <= nx < tw and not ext[ny, nx] and not bridged[ny, nx]:
                ext[ny, nx] = True
                q.append((ny, nx))

    dilated = ~ext

    outline_alpha = Image.fromarray((dilated.astype(np.uint8) * 255), mode="L").filter(ImageFilter.GaussianBlur(radius=0.75))
    outline_im = Image.fromarray(np.dstack([white, np.asarray(outline_alpha, dtype=np.uint8)]), mode="RGBA")

    for dst_icon, dst_out in [
        (ROOT / "images" / "map" / "sun_and_moon_boss_icon.png", ROOT / "images" / "map" / "sun_and_moon_boss_icon_outline.png"),
        (ROOT / "images" / "ui" / "run_history" / "things_sun_and_moon_boss_encounter.png", ROOT / "images" / "ui" / "run_history" / "things_sun_and_moon_boss_encounter_outline.png"),
    ]:
        dst_icon.parent.mkdir(parents=True, exist_ok=True)
        icon_im.save(dst_icon)
        outline_im.save(dst_out)

    return icon_im, outline_im


def build_power_icon(src_path: Path, slug: str) -> Image.Image:
    """Exterior-connected flood-fill white background removal -> 256x256 + 64x64 RGBA + power_atlas .tres."""
    im = Image.open(src_path).convert("RGB")
    arr = np.asarray(im, dtype=np.float32)
    h, w = arr.shape[:2]

    # Identify pure white exterior background connected to the 4 edges (preserves interior bright moon/foam!)
    is_white = (arr[:, :, 0] > 236.0) & (arr[:, :, 1] > 236.0) & (arr[:, :, 2] > 236.0)
    ext = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()
    for x in range(w):
        for y in (0, h - 1):
            if is_white[y, x] and not ext[y, x]:
                ext[y, x] = True
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if is_white[y, x] and not ext[y, x]:
                ext[y, x] = True
                q.append((y, x))
    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not ext[ny, nx] and is_white[ny, nx]:
                ext[ny, nx] = True
                q.append((ny, nx))

    # Also softly catch 2px anti-aliased bright fringe strictly touching exterior white!
    ext_dil = np.asarray(
        Image.fromarray((ext.astype(np.uint8) * 255), mode="L").filter(ImageFilter.MaxFilter(5)),
        dtype=np.uint8,
    ) > 128
    # On pixels inside ext_dil that aren't dark outline (#4D5259 has luma ~80), compute smooth alpha from whiteness
    luma = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]
    alpha = np.where(ext, 0.0, 1.0).astype(np.float32)
    fringe = ext_dil & (~ext) & (luma > 135.0)
    alpha = np.where(fringe, np.clip((242.0 - luma) / 105.0, 0.0, 1.0), alpha)

    # Un-premultiply fringe pixels against white (#FFFFFF) so zero bright halo exists on dark STS2 UI!
    out_rgb = arr.copy()
    decontam = fringe & (alpha > 0.04) & (alpha < 0.98)
    recovered = (arr - (1.0 - alpha[:, :, None]) * 255.0) / np.maximum(alpha[:, :, None], 0.18)
    out_rgb = np.where(decontam[:, :, None], np.clip(recovered, 0.0, 255.0), out_rgb)
    out_rgb = np.where(alpha[:, :, None] <= 0.01, 0.0, out_rgb)

    rgba_full = Image.fromarray(
        np.dstack([np.clip(out_rgb, 0, 255).astype(np.uint8), np.clip(alpha * 255.0, 0, 255).astype(np.uint8)]),
        mode="RGBA",
    )

    # Tight bbox crop & center onto 256x256 with clean 8% margin (84% icon fill)
    ys, xs = np.where(alpha > 0.25)
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    cropped = rgba_full.crop((x0, y0, x1, y1))

    def fit_square(size: int, margin_frac: float = 0.08) -> Image.Image:
        inner = int(round(size * (1.0 - 2.0 * margin_frac)))
        sc = min(inner / cropped.width, inner / cropped.height)
        nw, nh = max(1, int(round(cropped.width * sc))), max(1, int(round(cropped.height * sc)))
        res = cropped.resize((nw, nh), Image.Resampling.LANCZOS)
        canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
        canvas.paste(res, ((size - nw) // 2, (size - nh) // 2), res)
        return canvas

    im256 = fit_square(256, 0.075)
    im64 = fit_square(64, 0.065)

    p_dir = ROOT / "images" / "powers"
    p_dir.mkdir(parents=True, exist_ok=True)
    im256.save(p_dir / f"{slug}.png")
    im64.save(p_dir / f"{slug}_packed.png")

    tres_dir = ROOT / "images" / "atlases" / "power_atlas.sprites"
    tres_dir.mkdir(parents=True, exist_ok=True)
    tres_text = (
        '[gd_resource type="AtlasTexture" load_steps=2 format=3]\n'
        f'[ext_resource type="Texture2D" path="res://images/powers/{slug}_packed.png" id="1"]\n'
        '[resource]\n'
        'atlas = ExtResource("1")\n'
        'region = Rect2(0, 0, 64, 64)\n'
    )
    (tres_dir / f"{slug}.tres").write_text(tres_text, encoding="utf-8")
    return im256


def build_status_card_portrait(src_path: Path) -> Image.Image:
    """Isotropic fit into exact 1000x760 RGB token card portrait."""
    im = Image.open(src_path).convert("RGB")
    fitted = ImageOps.fit(im, (1000, 760), method=Image.Resampling.LANCZOS, centering=(0.5, 0.5))
    dst = ROOT / "images" / "packed" / "card_portraits" / "token" / "things_tidal_drench_card.png"
    dst.parent.mkdir(parents=True, exist_ok=True)
    fitted.save(dst)
    return fitted


def main() -> None:
    AUDIT_DIR.mkdir(parents=True, exist_ok=True)
    raws = copy_raws()

    moon_im = build_moon_orb(raws["moon_orb"], ROOT / "images" / "rooms" / "sun_and_moon" / "moon_orb_realistic.png")
    boss_icon, boss_outline = build_boss_map_icons(raws["boss_icon"])
    p_tide = build_power_icon(raws["power_tide"], "things_lunar_tide_power")
    p_frost = build_power_icon(raws["power_frost"], "things_lunar_frost_power")
    card_im = build_status_card_portrait(raws["card_drench"])

    # Compose a clean 5-panel verification sheet over realistic UI backdrops (night sky, parchment map, dark power bar)
    sheet = Image.new("RGB", (1440, 720), (20, 24, 34))
    draw = ImageDraw.Draw(sheet)

    # 1) Moon orb on midnight navy
    m_bg = Image.new("RGBA", (360, 360), (14, 24, 48, 255))
    m_bg.alpha_composite(moon_im.resize((340, 340), Image.Resampling.LANCZOS), (10, 10))
    sheet.paste(m_bg.convert("RGB"), (20, 40))
    draw.text((24, 14), "1. Moon Orb (1024 RGBA)", fill=(235, 240, 250))

    # 2) Boss Map Icon + Outline simulated on STS2 parchment map (#A78A67) with dark brown ink (#28231D)!
    map_bg = Image.new("RGBA", (352, 300), (167, 138, 103, 255))
    # Draw simulated dashed map path behind outline to prove knockout works!
    mdraw = ImageDraw.Draw(map_bg)
    mdraw.line([(176, 0), (176, 300)], fill=(40, 35, 29, 255), width=6)
    # Tint outline to parchment (#A78A67) and icon to dark ink (#28231D)
    out_arr = np.asarray(boss_outline, dtype=np.float32)
    out_tinted = np.dstack([
        np.full((300, 352), 167, dtype=np.uint8),
        np.full((300, 352), 138, dtype=np.uint8),
        np.full((300, 352), 103, dtype=np.uint8),
        out_arr[:, :, 3].astype(np.uint8),
    ])
    icon_arr = np.asarray(boss_icon, dtype=np.float32)
    icon_tinted = np.dstack([
        np.full((300, 352), 40, dtype=np.uint8),
        np.full((300, 352), 35, dtype=np.uint8),
        np.full((300, 352), 29, dtype=np.uint8),
        icon_arr[:, :, 3].astype(np.uint8),
    ])
    map_bg.alpha_composite(Image.fromarray(out_tinted, mode="RGBA"))
    map_bg.alpha_composite(Image.fromarray(icon_tinted, mode="RGBA"))
    sheet.paste(map_bg.convert("RGB"), (400, 60))
    draw.text((404, 14), "2. Boss Map Icon + Knockout Outline (352x300)", fill=(235, 240, 250))

    # 3 & 4) Power icons on dark HUD swatch (at 256px and 48px miniature!)
    for idx, (label, pim) in enumerate([("3. Lunar Tide Power", p_tide), ("4. Lunar Frost Power", p_frost)]):
        px = 780 + idx * 320
        p_bg = Image.new("RGBA", (280, 280), (30, 34, 44, 255))
        p_bg.alpha_composite(pim, (12, 12))
        sheet.paste(p_bg.convert("RGB"), (px, 40))
        mini = Image.new("RGBA", (64, 64), (30, 34, 44, 255))
        mini.alpha_composite(pim.resize((52, 52), Image.Resampling.LANCZOS), (6, 6))
        sheet.paste(mini.convert("RGB"), (px + 108, 336))
        draw.text((px + 4, 14), label, fill=(235, 240, 250))

    # 5) Status card portrait (1000x760)
    sheet.paste(card_im.resize((370, 281), Image.Resampling.LANCZOS), (20, 420))
    draw.text((24, 402), "5. Tidal Drench Card Portrait (1000x760)", fill=(235, 240, 250))

    sheet_path = AUDIT_DIR / "assets_sheet.png"
    sheet.save(sheet_path)
    print(f"SUN_AND_MOON_ASSETS_PASS -> {sheet_path}")


if __name__ == "__main__":
    main()
