"""Measure exact pixel landmarks & generate grid-annotated audit images of soot_seagull_master.png."""
from __future__ import annotations

import json
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(r'd:\Things\Things-Workspace\STS2_Things')
SRC = ROOT / 'source_assets/monsters/soot_seagull/soot_seagull_master.png'
OUT_DIR = ROOT / 'tools/SootSeagullRig/scratch'
OUT_DIR.mkdir(parents=True, exist_ok=True)

im_pil = Image.open(SRC).convert('RGBA')
im = np.array(im_pil)
H, W = im.shape[:2]
al = im[..., 3] > 16
ys, xs = np.where(al)
print(f'Master size: {W}x{H}')
print(f'Opaque bbox: x=[{xs.min()}..{xs.max()}] (w={xs.max()-xs.min()+1}), y=[{ys.min()}..{ys.max()}] (h={ys.max()-ys.min()+1})')

for name in ['stained_glass_sparrow', 'silk_moth', 'lantern_fish', 'brake_fiend']:
    p = ROOT / f'STS2_Things/animations/monsters/{name}/{name}.spjson'
    if p.exists():
        d = json.loads(p.read_text('utf-8'))
        s = d['skeleton']
        print(
            f'Ref {name:24s}: x={s["x"]:7.1f}, y={s["y"]:7.1f}, '
            f'w={s["width"]:6.1f}, h={s["height"]:6.1f}, bones={len(d["bones"])}, slots={len(d["slots"])}'
        )

# Draw 50px grid with 100px bold lines over dark backdrop
bg = Image.new('RGBA', (W, H), (30, 34, 46, 255))
bg.alpha_composite(im_pil)
d = ImageDraw.Draw(bg)
for x in range(0, W, 50):
    col = (255, 220, 100, 140) if x % 100 == 0 else (160, 190, 230, 80)
    d.line([(x, 0), (x, H)], fill=col, width=1)
    if x % 100 == 0:
        d.text((x + 3, 6), str(x), fill=(255, 235, 130, 255))
        d.text((x + 3, H - 18), str(x), fill=(255, 235, 130, 255))
for y in range(0, H, 50):
    col = (255, 220, 100, 140) if y % 100 == 0 else (160, 190, 230, 80)
    d.line([(0, y), (W, y)], fill=col, width=1)
    if y % 100 == 0:
        d.text((6, y + 3), str(y), fill=(255, 235, 130, 255))
        d.text((W - 38, y + 3), str(y), fill=(255, 235, 130, 255))
bg.convert('RGB').save(OUT_DIR / 'master_grid.png')

# Save zoomed 20px-grid crops for precision cutting:
# 1. Head + Beak + Neck (x=150..550, y=320..650)
# 2. Legs + Brass Tag (x=470..780, y=790..1120)
# 3. Near Wing Wrist + Root (x=450..1080, y=120..740)
# 4. Far Wing + Tail (x=280..650, y=110..560) & (x=660..1060, y=640..900)
crops = [
    ('zoom_head_beak.png', (150, 320, 550, 650), 20),
    ('zoom_legs_tag.png',  (470, 790, 780, 1120), 20),
    ('zoom_near_wing.png', (440, 110, 1080, 740), 25),
    ('zoom_far_wing_tail.png', (270, 100, 1060, 900), 50),
]
for fname, (x0, y0, x1, y1), step in crops:
    sub = Image.new('RGBA', (x1 - x0, y1 - y0), (30, 34, 46, 255))
    sub.alpha_composite(im_pil.crop((x0, y0, x1, y1)))
    sd = ImageDraw.Draw(sub)
    for x in range((x0 // step) * step, x1, step):
        lx = x - x0
        if lx < 0:
            continue
        col = (255, 220, 100, 160) if x % (step * 2) == 0 else (160, 200, 240, 90)
        sd.line([(lx, 0), (lx, y1 - y0)], fill=col, width=1)
        if x % (step * 2) == 0:
            sd.text((lx + 2, 2), str(x), fill=(255, 240, 140, 255))
    for y in range((y0 // step) * step, y1, step):
        ly = y - y0
        if ly < 0:
            continue
        col = (255, 220, 100, 160) if y % (step * 2) == 0 else (160, 200, 240, 90)
        sd.line([(0, ly), (x1 - x0, ly)], fill=col, width=1)
        if y % (step * 2) == 0:
            sd.text((2, ly + 2), str(y), fill=(255, 240, 140, 255))
    sub.convert('RGB').save(OUT_DIR / fname)

# Sample key palette RGB values from regions!
def sample_rgb(name, x0, y0, x1, y1):
    patch = im[y0:y1, x0:x1]
    m = patch[..., 3] > 200
    if m.any():
        med = np.median(patch[m, :3], axis=0)
        p20 = np.percentile(patch[m, :3], 20, axis=0)
        p80 = np.percentile(patch[m, :3], 80, axis=0)
        print(f'Palette {name:18s}: med=({med[0]:.0f},{med[1]:.0f},{med[2]:.0f}) p20=({p20[0]:.0f},{p20[1]:.0f},{p20[2]:.0f}) p80=({p80[0]:.0f},{p80[1]:.0f},{p80[2]:.0f})')

sample_rgb('ivory_chest',   380, 560, 480, 680)
sample_rgb('soot_belly',    360, 680, 460, 770)
sample_rgb('slate_wing',    640, 360, 760, 480)
sample_rgb('dark_primary',  820, 230, 950, 360)
sample_rgb('beak_yellow',   220, 470, 340, 520)
sample_rgb('orange_leg',    540, 920, 600, 1020)
sample_rgb('brass_tag',     675, 920, 745, 990)
sample_rgb('mouth_dark',    260, 515, 340, 555)
print('Saved grid audits to', OUT_DIR)
