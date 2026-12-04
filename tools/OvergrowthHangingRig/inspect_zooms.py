"""Render zoomed anatomical detail crops for precision part-cut planning."""
from __future__ import annotations

from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / 'source_assets/monsters'
SCRATCH = Path(r'C:\Users\adner\.gemini\antigravity\brain\98f8937f-1954-42e5-b9e7-050efd9b9ba4\scratch')


def crop_grid(im_rgba: np.ndarray, x0: int, y0: int, x1: int, y1: int, scale: int, title: str, step: int = 20) -> Image.Image:
    sub = im_rgba[y0:y1, x0:x1]
    h, w = sub.shape[:2]
    bg = np.full((h, w, 3), (26, 30, 38), dtype=np.float32)
    a = sub[..., 3:4].astype(np.float32) / 255.0
    comp = np.clip(bg * (1.0 - a) + sub[..., :3].astype(np.float32) * a, 0, 255).astype(np.uint8)
    pil = Image.fromarray(comp).resize((w * scale, h * scale), Image.NEAREST)
    d = ImageDraw.Draw(pil)
    for gx in range((x0 // step + 1) * step, x1, step):
        px = (gx - x0) * scale
        col = (110, 130, 170) if gx % (step * 2) == 0 else (55, 65, 85)
        d.line([(px, 0), (px, h * scale)], fill=col, width=1)
        if gx % (step * 2) == 0:
            d.text((px + 2, 20), str(gx), fill=(220, 240, 255))
    for gy in range((y0 // step + 1) * step, y1, step):
        py = (gy - y0) * scale
        col = (110, 130, 170) if gy % (step * 2) == 0 else (55, 65, 85)
        d.line([(0, py), (w * scale, py)], fill=col, width=1)
        if gy % (step * 2) == 0:
            d.text((4, py + 2), str(gy), fill=(220, 240, 255))
    d.rectangle([0, 0, w * scale, 18], fill=(12, 16, 22))
    d.text((4, 2), title, fill=(255, 225, 130))
    return pil


def main() -> None:
    worm = np.array(Image.open(SRC / 'hanging_worm/hanging_worm_master.png').convert('RGBA'))
    cocoon = np.array(Image.open(SRC / 'hanging_cocoon/hanging_cocoon_master.png').convert('RGBA'))
    moth = np.array(Image.open(SRC / 'bloodwing_moth/bloodwing_moth_master.png').convert('RGBA'))

    crops = [
        crop_grid(worm, 140, 380, 770, 960, 1, 'Worm Legs & Upper Head (1x)', 25),
        crop_grid(worm, 240, 760, 560, 1145, 2, 'Worm Eye Slit & Jaw Cleft (2x)', 20),
        crop_grid(cocoon, 200, 35, 700, 320, 2, 'Cocoon Top Silk Hook (2x)', 25),
        crop_grid(cocoon, 220, 440, 680, 1100, 1, 'Cocoon Eye Openings (1x)', 25),
        crop_grid(moth, 380, 420, 620, 640, 3, 'Moth Upper Fur + Stray Speck (3x)', 10),
        crop_grid(moth, 200, 680, 680, 1150, 1, 'Moth Eye Slits + Chin Stitch (1x)', 25),
    ]

    W = 1600
    H = 1400
    sheet = Image.new('RGB', (W, H), (16, 18, 24))
    positions = [(10, 10), (660, 10), (10, 620), (1030, 620), (10, 1210), (750, 820)]
    # Clean 2x3 layout
    col_w = 820
    row_h = 780
    sheet = Image.new('RGB', (col_w * 3, row_h * 2), (16, 18, 24))
    for i, c in enumerate(crops):
        cw, ch = c.size
        if cw > col_w - 20 or ch > row_h - 20:
            r = min((col_w - 20) / cw, (row_h - 20) / ch)
            c = c.resize((int(cw * r), int(ch * r)), Image.LANCZOS)
        sheet.paste(c, ((i % 3) * col_w + 10, (i // 3) * row_h + 10))
    out = SCRATCH / 'masters_zooms.png'
    sheet.save(out)
    print(f'Saved {out}')


if __name__ == '__main__':
    main()
