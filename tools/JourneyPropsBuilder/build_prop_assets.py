#!/usr/bin/env python3
"""
Extract clean RGBA sprites for all 37 Journey (19 Corridor + 18 Train, all 100% 0-degree
front-elevation architecture, authentic non-cartoon STS2 wall artworks, and props) and 4
floor pickup icons from their single-pass chroma-keyed source renders, with interior-hole
keying, edge despill, and visual audit boards.
"""
from __future__ import annotations

import shutil
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

REPO = Path(r"d:\Things\Things-Workspace\STS2_Things")
RAW_DIR = REPO / "source_assets" / "journey_props" / "raw"
OUT_DIR = REPO / "images" / "rooms" / "journey_props"
AUDIT_DIR = Path(r"C:\Users\adner\.gemini\antigravity\brain\7808937a-5f2e-4a9a-abd7-c6b457c372a7\scratch\prop_audit_v2")

BRAIN_MAIN = Path(r"C:\Users\adner\.gemini\antigravity\brain\7808937a-5f2e-4a9a-abd7-c6b457c372a7")

# (slug, raw_source_path, key_color, max_side)
SPECS: list[tuple[str, Path, str, int]] = [
    # ---- Corridor Props & Architecture (13, 100% 0-degree Front Elevation) ----
    ("corridor_potion_rack", BRAIN_MAIN / "corridor_potion_rack_front_raw_1796128995898.jpg", "magenta", 420),
    ("corridor_coin_coffer", BRAIN_MAIN / "corridor_coin_coffer_front_raw_1796128994671.jpg", "magenta", 340),
    ("corridor_aether_lantern", BRAIN_MAIN / "corridor_aether_lantern_raw_1796125507680.jpg", "magenta", 384),
    ("corridor_stone_amphora", BRAIN_MAIN / "corridor_stone_amphora_raw_1796125487622.jpg", "green", 360),
    # Corridor Architecture (10: 5 existing + 5 new pure 0-degree front elevation)
    ("corridor_stone_column", BRAIN_MAIN / "corridor_stone_column_raw_1796128998509.jpg", "magenta", 512),
    ("corridor_gothic_statue", BRAIN_MAIN / "corridor_gothic_statue_raw_1796129001413.jpg", "magenta", 512),
    ("corridor_candelabra_arch", BRAIN_MAIN / "corridor_candelabra_arch_raw_1796129009185.jpg", "magenta", 480),
    ("corridor_stone_brazier", BRAIN_MAIN / "corridor_stone_brazier_raw_1796129054437.jpg", "magenta", 420),
    ("corridor_broken_balustrade", BRAIN_MAIN / "corridor_broken_balustrade_raw_v2_1796129057150.jpg", "magenta", 480),
    ("corridor_stone_arch_shrine", BRAIN_MAIN / "corridor_stone_arch_shrine_raw_1796135399929.jpg", "magenta", 520),
    ("corridor_spire_obelisk", BRAIN_MAIN / "corridor_spire_obelisk_raw_1796135407630.jpg", "magenta", 520),
    ("corridor_stone_lectern", BRAIN_MAIN / "corridor_stone_lectern_raw_1796135412816.jpg", "magenta", 460),
    ("corridor_gargoyle_plinth", BRAIN_MAIN / "corridor_gargoyle_plinth_raw_1796135434407.jpg", "magenta", 480),
    # Corridor Wall-Mounted Non-Cartoon STS2 Paintings & Tapestry (5)
    ("corridor_painting_cultist", BRAIN_MAIN / "corridor_painting_cultist_v2_raw_1796135230658.jpg", "magenta", 460),
    ("corridor_painting_slime_boss", BRAIN_MAIN / "corridor_painting_slime_boss_v2_raw_1796135237868.jpg", "magenta", 460),
    ("corridor_painting_lagavulin", BRAIN_MAIN / "corridor_painting_lagavulin_v2_raw_1796135287687.jpg", "green", 460),
    ("corridor_banner_spire", BRAIN_MAIN / "corridor_banner_spire_v2_raw_1796135302782.jpg", "green", 480),
    ("corridor_painting_heart", BRAIN_MAIN / "corridor_painting_heart_v2_raw_1796135236278.jpg", "green", 460),

    # ---- Train Props & Architecture (18, 100% 0-degree Front Elevation) ----
    ("train_potion_cabinet", BRAIN_MAIN / "train_potion_cabinet_front_raw_1796128990550.jpg", "magenta", 420),
    ("train_fare_box", BRAIN_MAIN / "train_fare_box_front_raw_1796128992500.jpg", "magenta", 340),
    ("train_dynamo_lamp", BRAIN_MAIN / "train_dynamo_lamp_raw_final_1796125611946.jpg", "magenta", 384),
    ("train_velvet_bench", BRAIN_MAIN / "train_velvet_bench_front_raw_1796129015318.jpg", "magenta", 480),
    ("train_umbrella_stand", BRAIN_MAIN / "train_umbrella_stand_raw_v2_1796125592463.jpg", "green", 360),
    # Train Architecture & Fixtures (5, train-authentic 0-degree front elevation)
    ("train_brass_clock_pillar", BRAIN_MAIN / "train_brass_clock_pillar_raw_1796129033224.jpg", "magenta", 512),
    ("train_dining_booth_table", BRAIN_MAIN / "train_dining_booth_table_raw_1796129033115.jpg", "magenta", 480),
    ("train_luggage_rack_stand", BRAIN_MAIN / "train_luggage_rack_stand_raw_1796129033527.jpg", "magenta", 480),
    ("train_iron_railing_post", BRAIN_MAIN / "train_iron_railing_post_raw_v2_1796129060558.jpg", "magenta", 480),
    ("train_steam_radiator", BRAIN_MAIN / "train_steam_radiator_raw_1796135511473.jpg", "magenta", 460),
    # Train Wall-Mounted Non-Cartoon STS2 Cabin Paintings (3)
    ("train_painting_whale", BRAIN_MAIN / "train_painting_whale_v2_raw_1796135243984.jpg", "magenta", 460),
    ("train_painting_spire_map", BRAIN_MAIN / "train_painting_spire_map_v2_raw_1796135261912.jpg", "green", 460),
    ("train_painting_time_eater", BRAIN_MAIN / "train_painting_time_eater_v2_raw_1796135303559.jpg", "green", 460),

    # ---- Floor Pickups (4) ----
    ("pickup_gold_pouch", BRAIN_MAIN / "pickup_gold_pouch_raw_1796125601027.jpg", "green", 192),
    ("pickup_energy_core", BRAIN_MAIN / "pickup_energy_core_raw_1796125584883.jpg", "magenta", 192),
    ("pickup_tea_pot", BRAIN_MAIN / "pickup_tea_pot_raw_1796125584446.jpg", "green", 192),
    ("pickup_water_pitcher", BRAIN_MAIN / "pickup_water_pitcher_raw_1796125584968.jpg", "magenta", 192),
]

UPDATED_V4_WALL_SLUGS = [
    "corridor_painting_cultist",
    "corridor_painting_slime_boss",
    "corridor_painting_lagavulin",
    "corridor_banner_spire",
    "corridor_painting_heart",
    "train_painting_whale",
    "train_painting_spire_map",
    "train_painting_time_eater",
]

NEW_V4_ARCH_SLUGS = [
    "corridor_stone_arch_shrine",
    "corridor_spire_obelisk",
    "corridor_stone_lectern",
    "corridor_gargoyle_plinth",
    "train_steam_radiator",
]


def fix_neow_six_eyes(src: Path) -> Image.Image:
    """Retouch the extra outer-mid pair of eyes on train_painting_whale_v2_raw so Neow has strictly 6 canonical eyes (3 per side)."""
    im = Image.open(src).convert("RGBA")
    arr = np.array(im, dtype=np.float32)
    h, w = arr.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]
    # Extra lower-outer eye blobs measured at 848x1264: left [203..224, 428..459], right [632..646, 424..453]
    patches = [
        (206.0, 444.0, 26.0, 28.0, -8, 66),  # left extra outer eye -> clone dark charcoal hide 66px below
        (644.0, 441.0, 26.0, 28.0, 8, 66),   # right extra outer eye -> clone dark charcoal hide 66px below
    ]
    for cx, cy, rx, ry, dx, dy in patches:
        r_norm = np.sqrt(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2)
        # Flat-top smoothstep: 100% opaque inside r<=0.72 so zero amber ghost remains, feathered over 0.72..1.08
        t = np.clip((1.08 - r_norm) / (1.08 - 0.72), 0.0, 1.0)
        mask = t * t * (3.0 - 2.0 * t)
        src_y = np.clip(yy + dy, 0, h - 1)
        src_x = np.clip(xx + dx, 0, w - 1)
        donor = arr[src_y, src_x, :3]
        for ch in range(3):
            arr[..., ch] = arr[..., ch] * (1.0 - mask) + donor[..., ch] * mask
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")


def neutralize_lantern_pink_spill(rgba: Image.Image) -> Image.Image:
    """Remove subtle magenta chroma reflection inside the frosted warm-amber glass globes of train_iron_lamp_arch."""
    arr = np.array(rgba, dtype=np.float32)
    h, w = arr.shape[:2]
    # Lantern globes occupy upper 15%..42% vertically, left/right outer thirds
    r, g, b, a = arr[..., 0], arr[..., 1], arr[..., 2], arr[..., 3]
    yy, _ = np.mgrid[0:h, 0:w]
    in_globe_band = (yy >= int(h * 0.14)) & (yy <= int(h * 0.44)) & (a > 10.0)
    # Pinkish spill inside frosted glass has elevated blue relative to green (b > g * 0.86) while red is warm
    pink_mask = in_globe_band & (r > 95.0) & (b > g * 0.82)
    # Gently pull blue down into warm frosted-cream amber matching the candlelit glass core
    target_b = g * 0.74
    arr[pink_mask, 2] = arr[pink_mask, 2] * 0.25 + target_b[pink_mask] * 0.75
    arr[pink_mask, 1] = np.minimum(255.0, arr[pink_mask, 1] * 1.04)
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")


def extract_chroma_rgba(src: Path, key_color: str, max_side: int, preloaded: Image.Image | None = None) -> Image.Image:
    im = preloaded.convert("RGBA") if preloaded is not None else Image.open(src).convert("RGBA")
    arr = np.array(im, dtype=np.float32)
    r, g, b = arr[..., 0], arr[..., 1], arr[..., 2]
    h, w = r.shape

    if key_color == "green":
        key_dom = g - np.maximum(r, b)
        key_dist = np.sqrt(r * r + (g - 255.0) ** 2 + b * b)
        strong_bg = (key_dom > 75.0) & (g > 150.0) & (key_dist < 165.0)
        soft_bg = (key_dom > 32.0) & (g > 110.0)
    else:
        key_dom = np.minimum(r, b) - g
        key_dist = np.sqrt((r - 255.0) ** 2 + g * g + (b - 255.0) ** 2)
        strong_bg = (key_dom > 75.0) & (r > 155.0) & (b > 155.0) & (key_dist < 175.0)
        soft_bg = (key_dom > 34.0) & (r > 118.0) & (b > 118.0)

    bg = strong_bg.copy()
    q: deque[tuple[int, int]] = deque()
    ys, xs = np.where(bg)
    for y, x in zip(ys.tolist(), xs.tolist()):
        q.append((y, x))

    while q:
        cy, cx = q.popleft()
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            ny, nx = cy + dy, cx + dx
            if 0 <= ny < h and 0 <= nx < w and not bg[ny, nx] and soft_bg[ny, nx]:
                bg[ny, nx] = True
                q.append((ny, nx))

    fg = ~bg
    labeled, ncomp = ndimage.label(fg)
    if ncomp > 1:
        sizes = ndimage.sum(fg, labeled, range(1, ncomp + 1))
        max_sz = float(np.max(sizes))
        keep = np.zeros_like(fg)
        for idx, sz in enumerate(sizes, start=1):
            if sz >= max(45.0, max_sz * 0.004):
                keep |= (labeled == idx)
        bg = ~keep

    alpha = np.where(bg, 0.0, 255.0)
    border_band = ndimage.binary_dilation(bg, iterations=3) & (~bg)
    if key_color == "green":
        spill = np.clip((g - np.maximum(r, b)) / 90.0, 0.0, 1.0)
        alpha[border_band] = np.clip((1.0 - spill[border_band] * 1.35) * 255.0, 0.0, 255.0)
        all_despill = ndimage.binary_dilation(bg, iterations=5) & (~bg)
        arr[all_despill, 1] = np.minimum(arr[all_despill, 1], np.maximum(arr[all_despill, 0], arr[all_despill, 2]) + 2.0)
    else:
        spill = np.clip((np.minimum(r, b) - g) / 90.0, 0.0, 1.0)
        alpha[border_band] = np.clip((1.0 - spill[border_band] * 1.35) * 255.0, 0.0, 255.0)
        all_despill = ndimage.binary_dilation(bg, iterations=5) & (~bg)
        excess = np.maximum(0.0, np.minimum(arr[all_despill, 0], arr[all_despill, 2]) - arr[all_despill, 1])
        mask_m = excess > 8.0
        idx_y, idx_x = np.where(all_despill)
        iy, ix = idx_y[mask_m], idx_x[mask_m]
        ex = excess[mask_m]
        arr[iy, ix, 0] = np.maximum(arr[iy, ix, 1], arr[iy, ix, 0] - ex * 0.85)
        arr[iy, ix, 2] = np.maximum(arr[iy, ix, 1], arr[iy, ix, 2] - ex * 0.85)

    arr[..., 3] = alpha
    zero_a = alpha < 4.0
    arr[zero_a, 0] = 0.0
    arr[zero_a, 1] = 0.0
    arr[zero_a, 2] = 0.0
    arr[zero_a, 3] = 0.0

    out = Image.fromarray(arr.astype(np.uint8), "RGBA")
    bbox = out.getbbox()
    if bbox:
        pad = 6
        out = out.crop((
            max(0, bbox[0] - pad),
            max(0, bbox[1] - pad),
            min(w, bbox[2] + pad),
            min(h, bbox[3] + pad),
        ))
    if max(out.size) > max_side:
        scale = max_side / max(out.size)
        out = out.resize((max(1, round(out.width * scale)), max(1, round(out.height * scale))), Image.Resampling.LANCZOS)
    return out


def build_contact_sheet(slugs: list[str], out_path: Path, bg_rgb: tuple[int, int, int], cols: int = 5) -> None:
    cell = 260
    pad = 14
    rows = (len(slugs) + cols - 1) // cols
    canvas = Image.new("RGBA", (cols * (cell + pad) + pad, rows * (cell + 26 + pad) + pad), (*bg_rgb, 255))
    draw = ImageDraw.Draw(canvas)
    for idx, slug in enumerate(slugs):
        p = OUT_DIR / f"{slug}.png"
        r, c = divmod(idx, cols)
        x0 = pad + c * (cell + pad)
        y0 = pad + r * (cell + 26 + pad)
        draw.rectangle((x0, y0, x0 + cell, y0 + cell), fill=(bg_rgb[0] + 10, bg_rgb[1] + 10, bg_rgb[2] + 14, 255))
        with Image.open(p) as im:
            im = im.convert("RGBA")
            scale = min((cell - 20) / im.width, (cell - 20) / im.height, 1.0)
            nw, nh = max(1, round(im.width * scale)), max(1, round(im.height * scale))
            im = im.resize((nw, nh), Image.Resampling.LANCZOS)
            canvas.alpha_composite(im, (x0 + (cell - nw) // 2, y0 + cell - nh - 10))
        draw.text((x0 + 6, y0 + cell + 4), slug, fill=(235, 240, 248, 255))
    canvas.convert("RGB").save(out_path, quality=92)


def main() -> None:
    RAW_DIR.mkdir(parents=True, exist_ok=True)
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    AUDIT_DIR.mkdir(parents=True, exist_ok=True)

    for slug, src, key_color, max_side in SPECS:
        raw_dst = RAW_DIR / f"{slug}_raw.jpg"
        if src.exists():
            shutil.copy2(src, raw_dst)
        elif not raw_dst.exists():
            raise FileNotFoundError(f"Missing source for {slug}: {src}")
        pre = fix_neow_six_eyes(raw_dst) if slug == "train_painting_whale" else None
        rgba = extract_chroma_rgba(raw_dst, key_color, max_side, preloaded=pre)
        if slug == "train_iron_lamp_arch":
            rgba = neutralize_lantern_pink_spill(rgba)
        out_png = OUT_DIR / f"{slug}.png"
        rgba.save(out_png, format="PNG", optimize=True)
        print(f"OK  {slug:30s} -> {rgba.size[0]:3d}x{rgba.size[1]:3d} ({out_png.stat().st_size // 1024:3d} KB)")

    build_contact_sheet(UPDATED_V4_WALL_SLUGS, AUDIT_DIR / "audit_v4_wall_dark.jpg", (26, 28, 36), cols=4)
    build_contact_sheet(UPDATED_V4_WALL_SLUGS, AUDIT_DIR / "audit_v4_wall_light.jpg", (215, 220, 226), cols=4)
    build_contact_sheet(NEW_V4_ARCH_SLUGS, AUDIT_DIR / "audit_v4_arch_dark.jpg", (26, 28, 36), cols=5)
    build_contact_sheet(NEW_V4_ARCH_SLUGS, AUDIT_DIR / "audit_v4_arch_light.jpg", (215, 220, 226), cols=5)
    print("Wrote V4 wall & architecture visual audit sheets to", AUDIT_DIR)


if __name__ == "__main__":
    main()
