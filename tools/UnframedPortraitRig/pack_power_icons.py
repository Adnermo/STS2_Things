"""Pack Unframed Portrait & Still-Life Frame power icons (256x256, 64x64 _packed, power_atlas .tres) + audit sheet."""
from __future__ import annotations

import shutil
from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "source_assets" / "monsters" / "unframed_portrait"
POWERS = ROOT / "images" / "powers"
ATLAS = ROOT / "images" / "atlases" / "power_atlas.sprites"

ITEMS = [
    ("canvas_retreat_raw.jpg", "things_canvas_retreat_power", "Canvas Retreat (256/64/32)"),
    ("composition_anchor_raw.jpg", "things_composition_anchor_power", "Composition Anchor (256/64/32)"),
]


def extract_sticker_rgba(raw_path: Path) -> Image.Image:
    im = Image.open(raw_path).convert("RGB")
    arr = np.array(im, dtype=np.float32)
    h, w = arr.shape[:2]
    dist = np.sqrt(np.sum((255.0 - arr) ** 2, axis=-1))
    bg_cand = (dist < 30.0).astype(np.uint8)
    ff = bg_cand.copy()
    mask = np.zeros((h + 2, w + 2), dtype=np.uint8)
    for x in range(w):
        if ff[0, x] == 1:
            cv2.floodFill(ff, mask, (x, 0), 2)
        if ff[h - 1, x] == 1:
            cv2.floodFill(ff, mask, (x, h - 1), 2)
    for y in range(h):
        if ff[y, 0] == 1:
            cv2.floodFill(ff, mask, (0, y), 2)
        if ff[y, w - 1] == 1:
            cv2.floodFill(ff, mask, (w - 1, y), 2)
    is_bg = ff == 2
    fg_u8 = (~is_bg).astype(np.uint8)
    # Keep largest component (the single die-cut sticker icon)
    num, labels, stats, _ = cv2.connectedComponentsWithStats(fg_u8, connectivity=8)
    best = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    clean_fg = (labels == best).astype(np.uint8)

    # Anti-alias & decontaminate exterior rim against white bg
    dil_bg = cv2.dilate((1 - clean_fg).astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
    edge_band = dil_bg & (clean_fg == 1)
    alpha = clean_fg.astype(np.float32)
    edge_a = np.clip((dist - 12.0) / 48.0, 0.0, 1.0)
    alpha[edge_band] = np.minimum(alpha[edge_band], edge_a[edge_band])

    rgb = arr.copy()
    semi = (alpha > 0.02) & (alpha < 0.98)
    rgb[semi] = np.clip(
        (rgb[semi] - 255.0 * (1.0 - alpha[semi, None])) / np.maximum(alpha[semi, None], 0.15),
        0.0,
        255.0,
    )
    rgb[alpha <= 0.02] = 0.0
    alpha[alpha <= 0.02] = 0.0
    rgba = np.concatenate([rgb, alpha[..., None] * 255.0], axis=-1)
    return Image.fromarray(np.clip(np.round(rgba), 0, 255).astype(np.uint8))


def pack_icon(raw_path: Path, power_key: str) -> tuple[Image.Image, Image.Image]:
    im = extract_sticker_rgba(raw_path)
    bbox = im.getbbox()
    assert bbox is not None, f"Empty image: {raw_path}"
    crop = im.crop(bbox)
    w, h = crop.size
    side = max(w, h)
    pad = int(round(side * 0.08))
    canvas = Image.new("RGBA", (side + pad * 2, side + pad * 2), (0, 0, 0, 0))
    canvas.paste(crop, (pad + (side - w) // 2, pad + (side - h) // 2), crop)

    im256 = canvas.resize((256, 256), Image.Resampling.LANCZOS)
    im64 = canvas.resize((64, 64), Image.Resampling.LANCZOS)

    POWERS.mkdir(parents=True, exist_ok=True)
    ATLAS.mkdir(parents=True, exist_ok=True)
    im256.save(POWERS / f"{power_key}.png")
    im64.save(POWERS / f"{power_key}_packed.png")

    (ATLAS / f"{power_key}.tres").write_text(
        '[gd_resource type="AtlasTexture" load_steps=2 format=3]\n\n'
        f'[ext_resource type="Texture2D" path="res://images/powers/{power_key}_packed.png" id="1"]\n\n'
        "[resource]\n"
        'atlas = ExtResource("1")\n'
        "region = Rect2(0, 0, 64, 64)\n",
        encoding="utf-8",
        newline="\n",
    )
    print(f"PACKED {power_key}: crop={crop.size} -> 256 & 64 + .tres")
    return im256, im64


def main() -> None:
    sheet = Image.new("RGBA", (660, 420), (24, 28, 36, 255))
    draw = ImageDraw.Draw(sheet)
    for idx, (raw_name, key, label) in enumerate(ITEMS):
        im256, im64 = pack_icon(SRC / raw_name, key)
        x0 = 20 + idx * 315
        draw.rectangle([x0, 20, x0 + 295, 310], fill=(32, 36, 48, 255))
        sheet.alpha_composite(im256, (x0 + 19, 37))
        draw.rectangle([x0, 322, x0 + 142, 404], fill=(228, 224, 214, 255))
        sheet.alpha_composite(im64, (x0 + 14, 331))
        im32 = im256.resize((32, 32), Image.Resampling.LANCZOS)
        sheet.alpha_composite(im32, (x0 + 94, 347))
        draw.rectangle([x0 + 150, 322, x0 + 295, 404], fill=(20, 24, 32, 255))
        sheet.alpha_composite(im64, (x0 + 164, 331))
        sheet.alpha_composite(im32, (x0 + 244, 347))

    audit_path = SRC / "power_icons_audit.png"
    sheet.convert("RGB").save(audit_path)
    print(f"AUDIT SHEET -> {audit_path}")


if __name__ == "__main__":
    main()
