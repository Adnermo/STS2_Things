import os
import numpy as np
from PIL import Image, ImageDraw

ROOT = r"d:\Things\Things-Workspace\STS2_Things"
SRC_DIR = os.path.join(ROOT, "source_assets", "monsters", "coalbelly_furnace")
os.makedirs(SRC_DIR, exist_ok=True)

# Crop locomotive_interior & ruined_interior identically to Godot 16:9 1920x1080 camera
def load_16x9(rel):
    im = Image.open(os.path.join(ROOT, rel)).convert("RGBA")
    rw, rh = im.size
    cw = int(round(rh * (16.0 / 9.0)))
    x0 = (rw - cw) // 2
    return im.crop((x0, 0, x0 + cw, rh)).resize((1920, 1080), Image.Resampling.LANCZOS)

ruin = load_16x9(r"images\rooms\journey_train\journey_train_ruined_interior.png")
loco = load_16x9(r"images\rooms\journey_train\journey_train_locomotive_interior.png")

# Inspect where the window breach ends vertically (back baseboard y!) in ruined_interior
ra = np.array(ruin)[:, :, 3]
mid_x = 960
opaque_ys = np.where(ra[:, mid_x] > 200)[0]
baseboard_y = int(opaque_ys[0]) if len(opaque_ys) else 500
print(f"ruined_interior center window breach ends (back rail top) at y = {baseboard_y}")

# Find where right ruined wall starts in ruined_interior at y = 300
right_wall_xs = np.where(ra[300, 960:] > 200)[0]
print(f"ruined_interior right shattered wall starts @ y=300: x = {960 + int(right_wall_xs[0]) if len(right_wall_xs) else 'none'}")

# Inspect carpet top & bottom y in ruined_interior along x=960
rgb_r = np.array(ruin)[:, :, :3].astype(float)
for y in range(460, 1020, 20):
    print(f"  y={y:4d}: RGB={rgb_r[y, 960].round(0)} alpha={ra[y, 960]}")

# Overlay exact grid & vanishing point test on locomotive_interior.png to read its EXACT boiler backhead coordinates
dbg = Image.new("RGB", (1920, 1080), (140, 170, 162))
dbg.paste(loco, (0, 0), loco)
d = ImageDraw.Draw(dbg)
for x in range(1100, 1920, 50):
    d.line([(x, 0), (x, 1080)], fill=(255, 255, 80) if x % 100 == 0 else (180, 180, 60), width=1)
    if x % 100 == 0:
        d.text((x + 2, 12), str(x), fill=(255, 255, 120))
for y in range(0, 1080, 50):
    d.line([(1050, y), (1920, y)], fill=(80, 255, 255) if y % 100 == 0 else (60, 160, 160), width=1)
    if y % 100 == 0:
        d.text((1058, y + 2), str(y), fill=(120, 255, 255))

# Also draw same grid on ruined_interior right half side-by-side
dbg_r = Image.new("RGB", (1920, 1080), (120, 155, 145))
dbg_r.paste(ruin, (0, 0), ruin)
dr = ImageDraw.Draw(dbg_r)
for x in range(1000, 1920, 100):
    dr.line([(x, 0), (x, 1080)], fill=(255, 255, 100), width=1)
    dr.text((x + 2, 12), str(x), fill=(255, 255, 120))
for y in range(0, 1080, 50):
    dr.line([(1000, y), (1920, y)], fill=(80, 255, 255) if y % 100 == 0 else (60, 160, 160), width=1)
    if y % 100 == 0:
        dr.text((1008, y + 2), str(y), fill=(120, 255, 255))

pair = Image.new("RGB", (1920, 540))
pair.paste(dbg.resize((960, 540)), (0, 0))
pair.paste(dbg_r.resize((960, 540)), (960, 0))
out_p = os.path.join(SRC_DIR, "grid_measure_loco_vs_ruin.jpg")
pair.save(out_p, quality=90)
print("Saved:", out_p)
