"""Pack 3 Misprint Type-Imp power icons (256x256, 64x64 _packed, power_atlas.sprites .tres) + audit sheet."""
from __future__ import annotations

from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "source_assets" / "monsters" / "misprint_type_imp"
POWERS = ROOT / "images" / "powers"
ATLAS = ROOT / "images" / "atlases" / "power_atlas.sprites"

ITEMS = [
    ("blade_stamp_raw.png", "things_blade_type_stamp_power", "Blade Glyph (256/64/32)"),
    ("shield_stamp_raw.png", "things_shield_type_stamp_power", "Shield Glyph (256/64/32)"),
    ("temp_str_raw.png", "things_misprint_temp_strength_power", "Inked Might (256/64/32)"),
]


def pack_icon(raw_path: Path, power_key: str) -> tuple[Image.Image, Image.Image]:
    im = Image.open(raw_path).convert("RGBA")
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
    sheet = Image.new("RGBA", (960, 420), (24, 28, 36, 255))
    draw = ImageDraw.Draw(sheet)
    for idx, (raw_name, key, label) in enumerate(ITEMS):
        im256, im64 = pack_icon(SRC / raw_name, key)
        x0 = 20 + idx * 310
        # Dark slate panel
        draw.rectangle([x0, 20, x0 + 290, 310], fill=(32, 36, 48, 255))
        sheet.alpha_composite(im256, (x0 + 17, 37))
        # Light paper + 64px + 32px HUD strip
        draw.rectangle([x0, 322, x0 + 140, 404], fill=(228, 224, 214, 255))
        sheet.alpha_composite(im64, (x0 + 14, 331))
        im32 = im256.resize((32, 32), Image.Resampling.LANCZOS)
        sheet.alpha_composite(im32, (x0 + 92, 347))
        draw.rectangle([x0 + 148, 322, x0 + 290, 404], fill=(20, 24, 32, 255))
        sheet.alpha_composite(im64, (x0 + 162, 331))
        sheet.alpha_composite(im32, (x0 + 240, 347))

    audit_path = SRC / "power_icons_audit.png"
    sheet.convert("RGB").save(audit_path)
    print(f"AUDIT SHEET -> {audit_path}")


if __name__ == "__main__":
    main()
