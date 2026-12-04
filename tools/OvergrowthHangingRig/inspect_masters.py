"""Inspect all 3 Overgrowth Hanging master PNGs and draw coordinate grids + anatomical zooms."""
from __future__ import annotations

from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / 'source_assets/monsters'
SCRATCH = Path(r'C:\Users\adner\.gemini\antigravity\brain\98f8937f-1954-42e5-b9e7-050efd9b9ba4\scratch')
SCRATCH.mkdir(parents=True, exist_ok=True)

MONSTERS = [
    ('hanging_worm', SRC / 'hanging_worm/hanging_worm_master.png'),
    ('hanging_cocoon', SRC / 'hanging_cocoon/hanging_cocoon_master.png'),
    ('bloodwing_moth', SRC / 'bloodwing_moth/bloodwing_moth_master.png'),
]


def draw_grid(im_rgba: np.ndarray, title: str) -> Image.Image:
    H, W = im_rgba.shape[:2]
    bg = np.full((H, W, 3), (28, 32, 42), dtype=np.float32)
    a = im_rgba[..., 3:4].astype(np.float32) / 255.0
    comp = np.clip(bg * (1.0 - a) + im_rgba[..., :3].astype(np.float32) * a, 0, 255).astype(np.uint8)
    pil = Image.fromarray(comp)
    d = ImageDraw.Draw(pil)
    for x in range(0, W, 50):
        col = (95, 110, 140) if x % 100 == 0 else (50, 58, 72)
        d.line([(x, 0), (x, H)], fill=col, width=1)
        if x % 100 == 0:
            d.text((x + 2, 4), str(x), fill=(220, 235, 255))
            d.text((x + 2, H - 16), str(x), fill=(220, 235, 255))
    for y in range(0, H, 50):
        col = (95, 110, 140) if y % 100 == 0 else (50, 58, 72)
        d.line([(0, y), (W, y)], fill=col, width=1)
        if y % 100 == 0:
            d.text((4, y + 2), str(y), fill=(220, 235, 255))
            d.text((W - 36, y + 2), str(y), fill=(220, 235, 255))
    d.rectangle([0, 0, 260, 22], fill=(12, 16, 24))
    d.text((6, 4), title, fill=(255, 230, 140))
    return pil


def main() -> None:
    panels = []
    for name, path in MONSTERS:
        im = np.array(Image.open(path).convert('RGBA'))
        H, W = im.shape[:2]
        al = im[..., 3] > 20
        ys, xs = np.where(al)
        x0, x1 = int(xs.min()), int(xs.max())
        y0, y1 = int(ys.min()), int(ys.max())
        top_xs = xs[ys <= y0 + 20]
        bot_xs = xs[ys >= y1 - 20]
        num_cc, labels, stats, centroids = cv2.connectedComponentsWithStats(al.astype(np.uint8), connectivity=8)
        ccs = []
        for idx in range(1, num_cc):
            area = int(stats[idx, cv2.CC_STAT_AREA])
            if area >= 20:
                cx, cy = centroids[idx]
                bx = int(stats[idx, cv2.CC_STAT_LEFT])
                by = int(stats[idx, cv2.CC_STAT_TOP])
                bw = int(stats[idx, cv2.CC_STAT_WIDTH])
                bh = int(stats[idx, cv2.CC_STAT_HEIGHT])
                ccs.append((area, (bx, by, bx + bw, by + bh), (round(cx, 1), round(cy, 1))))
        ccs.sort(reverse=True)
        print(f'=== {name} ({W}x{H}) ===')
        print(f'  bbox: x=[{x0}..{x1}] (w={x1-x0+1}), y=[{y0}..{y1}] (h={y1-y0+1})')
        print(f'  top20 x range: [{int(top_xs.min())}..{int(top_xs.max())}] (mean={top_xs.mean():.1f})')
        print(f'  bot20 x range: [{int(bot_xs.min())}..{int(bot_xs.max())}] (mean={bot_xs.mean():.1f})')
        print(f'  connected components (>=20px): {len(ccs)}')
        for area, bb, cen in ccs[:8]:
            print(f'    area={area:7d} bbox={bb} center={cen}')

        # Detect red eye pixels
        r, g, b = im[..., 0].astype(int), im[..., 1].astype(int), im[..., 2].astype(int)
        red_eye = al & (r > 75) & (r - g > 38) & (r - b > 38)
        n_re, _, st_re, c_re = cv2.connectedComponentsWithStats(red_eye.astype(np.uint8))
        re_list = []
        for idx in range(1, n_re):
            ar = int(st_re[idx, cv2.CC_STAT_AREA])
            if ar >= 80:
                bx, by = int(st_re[idx, cv2.CC_STAT_LEFT]), int(st_re[idx, cv2.CC_STAT_TOP])
                bw, bh = int(st_re[idx, cv2.CC_STAT_WIDTH]), int(st_re[idx, cv2.CC_STAT_HEIGHT])
                re_list.append((ar, (bx, by, bx + bw, by + bh), (round(c_re[idx][0], 1), round(c_re[idx][1], 1))))
        re_list.sort(reverse=True)
        print(f'  red eye clusters: {re_list[:10]}')

        if name == 'bloodwing_moth':
            # Find stray grey-blue speck in upper-right fur area (x in 400..650, y in 450..700)
            hsv = cv2.cvtColor(im[..., :3], cv2.COLOR_RGB2HSV)
            # Cool/blue-grey hue (H in 85..135 in OpenCV 0..179) or low sat cool grey
            cool = al & (hsv[..., 0] >= 75) & (hsv[..., 0] <= 140) & (hsv[..., 1] >= 12)
            # Restrict to upper fur area
            ys_c, xs_c = np.where(cool)
            if len(xs_c):
                print(f'  cool/blue-grey pixels total={len(xs_c)}')
                n_c, _, st_c, cc_c = cv2.connectedComponentsWithStats(cool.astype(np.uint8))
                for idx in range(1, n_c):
                    ar = int(st_c[idx, cv2.CC_STAT_AREA])
                    if ar >= 10:
                        bx, by = int(st_c[idx, cv2.CC_STAT_LEFT]), int(st_c[idx, cv2.CC_STAT_TOP])
                        bw, bh = int(st_c[idx, cv2.CC_STAT_WIDTH]), int(st_c[idx, cv2.CC_STAT_HEIGHT])
                        print(f'    cool CC area={ar} bbox=({bx},{by},{bx+bw},{by+bh}) cen=({cc_c[idx][0]:.1f},{cc_c[idx][1]:.1f})')

        panels.append(draw_grid(im, name))

    sheet = Image.new('RGB', (896 * 3, 1200), (20, 24, 30))
    for i, p in enumerate(panels):
        sheet.paste(p, (i * 896, 0))
    out = SCRATCH / 'masters_grid.png'
    sheet.save(out)
    print(f'Saved {out}')


if __name__ == '__main__':
    main()
