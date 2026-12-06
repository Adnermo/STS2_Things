"""Pack the 2 Corsair Galleon STS2 power icons (256x256 RGBA + 64x64 packed + power_atlas .tres + audit sheet)."""
from __future__ import annotations

from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(r"d:\Things\Things-Workspace\STS2_Things")
BRAIN = Path(r"C:\Users\adner\.gemini\antigravity\brain\fe2c5fc3-eb4f-4cd9-9424-47981f8aa14f")
SRC_DIR = ROOT / "source_assets/monsters/corsair_galleon"
SRC_DIR.mkdir(parents=True, exist_ok=True)

ICONS = [
    ("things_corsair_lines_power", BRAIN / "corsair_lines_power_icon_v1_1796392143203.jpg"),
    ("things_volatile_keg_power",  BRAIN / "volatile_keg_power_icon_v2_1796392219528.jpg"),
]


def cutout_sticker_icon(path: Path) -> Image.Image:
    im = Image.open(path).convert("RGBA")
    arr = np.array(im, dtype=np.float32)
    h, w, _ = arr.shape
    r, g, b = arr[..., 0], arr[..., 1], arr[..., 2]
    chroma = np.max(arr[..., :3], axis=2) - np.min(arr[..., :3], axis=2)
    is_white = (r > 238) & (g > 238) & (b > 238) & (chroma < 16)

    # Border-seeded flood fill
    _, lbl = cv2.connectedComponents(is_white.astype(np.uint8), connectivity=4)
    border_labels = set(np.unique(lbl[0, :]).tolist())
    border_labels.update(np.unique(lbl[h - 1, :]).tolist())
    border_labels.update(np.unique(lbl[:, 0]).tolist())
    border_labels.update(np.unique(lbl[:, w - 1]).tolist())
    border_labels.discard(0)
    bg = np.isin(lbl, list(border_labels)) if border_labels else np.zeros((h, w), dtype=bool)

    # Also punch enclosed PURE white interior cutouts (e.g. gap under Powderkeg fuse & inside rope/hook loop),
    # while strictly protecting warm bone-cream skull (blue < 232) and yellow spark highlights!
    sn, sl, stats, _ = cv2.connectedComponentsWithStats((is_white & (~bg)).astype(np.uint8), connectivity=4)
    for ci in range(1, sn):
        area = int(stats[ci, cv2.CC_STAT_AREA])
        if area < 12:
            continue
        ys_c, xs_c = np.where(sl == ci)
        mrgb = arr[ys_c, xs_c, :3].mean(axis=0)
        if mrgb.min() > 246.0 and (mrgb.max() - mrgb.min()) < 5.0:
            bg[ys_c, xs_c] = True

    alpha = np.where(bg, 0.0, 255.0).astype(np.float32)
    bg_u8 = bg.astype(np.uint8)
    dist1 = (cv2.dilate(bg_u8, np.array([[0, 1, 0], [1, 1, 1], [0, 1, 0]], np.uint8)) > 0) & (~bg)
    dist2 = (cv2.dilate(dist1.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0) & (~bg) & (~dist1)

    # Anti-halo un-premultiply edge rings against the dark slate-grey sticker stroke (#434A51)
    border_rgb = np.array([67.0, 74.0, 81.0], dtype=np.float32)
    out_rgb = arr[..., :3].copy()
    for ring in (dist1, dist2):
        ys, xs = np.where(ring)
        for y, x in zip(ys, xs):
            lum = float(arr[y, x, :3].mean())
            if lum > 96.0:
                t = np.clip((252.0 - lum) / (252.0 - 74.0), 0.0, 1.0)
                alpha[y, x] = t * 255.0
                out_rgb[y, x] = border_rgb

    out_rgb[alpha < 2] = 0
    cut = Image.fromarray(np.dstack([np.clip(out_rgb, 0, 255), np.clip(alpha, 0, 255)]).astype(np.uint8), "RGBA")
    bbox = cut.getbbox()
    crop = cut.crop(bbox)
    cw, ch = crop.size
    sc = 226.0 / max(cw, ch)
    nw, nh = max(1, int(round(cw * sc))), max(1, int(round(ch * sc)))
    resized = crop.resize((nw, nh), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    canvas.paste(resized, ((256 - nw) // 2, (256 - nh) // 2), resized)
    return canvas


def main() -> None:
    packed_imgs: list[tuple[str, Image.Image]] = []
    for slug, src in ICONS:
        Image.open(src).convert("RGB").save(SRC_DIR / f"{slug}_raw.jpg", quality=95)
        icon256 = cutout_sticker_icon(src)
        full_p = ROOT / "images/powers" / f"{slug}.png"
        pack_p = ROOT / "images/powers" / f"{slug}_packed.png"
        full_p.parent.mkdir(parents=True, exist_ok=True)
        icon256.save(full_p, optimize=True)
        icon256.resize((64, 64), Image.Resampling.LANCZOS).save(pack_p, optimize=True)

        tres_p = ROOT / "images/atlases/power_atlas.sprites" / f"{slug}.tres"
        tres_p.parent.mkdir(parents=True, exist_ok=True)
        tres_p.write_text(
            '[gd_resource type="AtlasTexture" load_steps=2 format=3]\n\n'
            f'[ext_resource type="Texture2D" path="res://images/powers/{slug}_packed.png" id="1"]\n\n'
            '[resource]\n'
            'atlas = ExtResource("1")\n'
            'region = Rect2(0, 0, 64, 64)\n',
            encoding="utf-8",
            newline="\n",
        )
        packed_imgs.append((slug, icon256))
        print(f"Packed {slug}: 256x256 -> {full_p.name}, 64x64 -> {pack_p.name}, tres -> {tres_p.name}")

    # Combined 256/64/32 audit sheet over dark/mid/light backgrounds
    W, H = 1040, 600
    sheet = Image.new("RGBA", (W, H), (22, 24, 30, 255))
    d = ImageDraw.Draw(sheet, "RGBA")
    d.text((24, 14), "CORSAIR GALLEON POWER ICONS AUDIT (256 / 64 / 32 px on dark / mid / light)", fill=(248, 238, 214, 255))
    for row, (slug, im256) in enumerate(packed_imgs):
        ry = 48 + row * 272
        d.text((24, ry), slug, fill=(214, 228, 242, 255))
        for col, (lbl, bgc) in enumerate((("DARK", (24, 22, 28, 255)), ("MID", (96, 88, 82, 255)), ("LIGHT", (224, 216, 202, 255)))):
            bx = 24 + col * 336
            by = ry + 20
            d.rectangle([bx, by, bx + 318, by + 232], fill=bgc, outline=(120, 114, 102, 200), width=1)
            i192 = im256.resize((184, 184), Image.Resampling.LANCZOS)
            i64 = im256.resize((64, 64), Image.Resampling.LANCZOS)
            i32 = im256.resize((32, 32), Image.Resampling.LANCZOS)
            sheet.paste(i192, (bx + 12, by + 24), i192)
            sheet.paste(i64, (bx + 220, by + 44), i64)
            sheet.paste(i32, (bx + 236, by + 138), i32)
            txt_c = (40, 36, 32, 255) if lbl == "LIGHT" else (238, 230, 218, 255)
            d.text((bx + 228, by + 114), "64", fill=txt_c)
            d.text((bx + 240, by + 176), "32", fill=txt_c)
            d.text((bx + 10, by + 4), lbl, fill=txt_c)

    out_rgb = sheet.convert("RGB")
    out_rgb.save(SRC_DIR / "corsair_power_icons_audit.png", optimize=True)
    out_rgb.save(BRAIN / "corsair_power_icons_audit.png", optimize=True)
    print("DONE: saved corsair_power_icons_audit.png")


if __name__ == "__main__":
    main()
