import os
from collections import deque
import numpy as np
from PIL import Image, ImageDraw

ROOT = r"d:\Things\Things-Workspace\STS2_Things"
BRAIN = r"C:\Users\adner\.gemini\antigravity\brain\fe2c5fc3-eb4f-4cd9-9424-47981f8aa14f"
SRC_DIR = os.path.join(ROOT, "source_assets", "monsters", "coalbelly_furnace")
os.makedirs(SRC_DIR, exist_ok=True)

# 1. Pack Boiler Pressure Power Icon (256x256 RGBA + packed + atlas .tres)
icon_src = os.path.join(BRAIN, "boiler_pressure_power_icon_v2_1796357614564.jpg")
im = Image.open(icon_src).convert("RGBA")
im.save(os.path.join(SRC_DIR, "boiler_pressure_icon_raw.png"))
arr = np.array(im, dtype=np.float32)
h, w, _ = arr.shape
r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]

# Flood-fill pure white outer background from edges (protects warm cream steam puffs inside slate border!)
is_white = (r > 240) & (g > 240) & (b > 240) & (np.max(arr[:, :, :3], axis=2) - np.min(arr[:, :, :3], axis=2) < 16)
bg = np.zeros((h, w), dtype=bool)
q = deque()
for x in range(w):
    if is_white[0, x]:
        bg[0, x] = True
        q.append((0, x))
    if is_white[h - 1, x]:
        bg[h - 1, x] = True
        q.append((h - 1, x))
for y in range(h):
    if is_white[y, 0] and not bg[y, 0]:
        bg[y, 0] = True
        q.append((y, 0))
    if is_white[y, w - 1] and not bg[y, w - 1]:
        bg[y, w - 1] = True
        q.append((y, w - 1))

while q:
    cy, cx = q.popleft()
    for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
        if 0 <= ny < h and 0 <= nx < w and not bg[ny, nx] and is_white[ny, nx]:
            bg[ny, nx] = True
            q.append((ny, nx))

# Soft AA border & white-halo decontamination along the 2px rim adjacent to bg
alpha = np.where(bg, 0.0, 255.0).astype(np.float32)
dist1 = np.zeros((h, w), dtype=bool)
for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
    shifted = np.roll(np.roll(bg, dy, axis=0), dx, axis=1)
    dist1 |= shifted & (~bg)

dist2 = np.zeros((h, w), dtype=bool)
for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (-1, 1), (1, -1), (1, 1)):
    shifted = np.roll(np.roll(dist1, dy, axis=0), dx, axis=1)
    dist2 |= shifted & (~bg) & (~dist1)

# Un-premultiply anti-aliased edge pixels against white (#FFFFFF) using outer border color (#4D5358)
border_rgb = np.array([75.0, 81.0, 86.0], dtype=np.float32)
for mask in (dist1, dist2):
    ys, xs = np.where(mask)
    for y, x in zip(ys, xs):
        lum = (arr[y, x, 0] + arr[y, x, 1] + arr[y, x, 2]) / 3.0
        if lum > 105.0:
            t = np.clip((255.0 - lum) / (255.0 - 80.0), 0.0, 1.0)
            alpha[y, x] = t * 255.0
            arr[y, x, :3] = border_rgb

out_arr = np.dstack([np.clip(arr[:, :, :3], 0, 255), np.clip(alpha, 0, 255)]).astype(np.uint8)
cut = Image.fromarray(out_arr, "RGBA")
bbox = cut.getbbox()
crop = cut.crop(bbox)
cw, ch = crop.size
scale = 224.0 / max(cw, ch)  # ~87.5% fill of 256x256, matches vanilla STS2 power icons
nw, nh = max(1, int(round(cw * scale))), max(1, int(round(ch * scale)))
resized = crop.resize((nw, nh), Image.Resampling.LANCZOS)
canvas = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
canvas.paste(resized, ((256 - nw) // 2, (256 - nh) // 2), resized)

power_full = os.path.join(ROOT, "images", "powers", "things_boiler_pressure_power.png")
power_packed = os.path.join(ROOT, "images", "powers", "things_boiler_pressure_power_packed.png")
os.makedirs(os.path.dirname(power_full), exist_ok=True)
canvas.save(power_full)
canvas.resize((64, 64), Image.Resampling.LANCZOS).save(power_packed)

# Create power_atlas AtlasTexture .tres matching existing convention
ref_tres = os.path.join(ROOT, "images", "atlases", "power_atlas.sprites", "things_train_speed_power.tres")
with open(ref_tres, "r", encoding="utf-8") as f:
    tres_txt = f.read()
new_tres_txt = tres_txt.replace("things_train_speed_power", "things_boiler_pressure_power")
dst_tres = os.path.join(ROOT, "images", "atlases", "power_atlas.sprites", "things_boiler_pressure_power.tres")
with open(dst_tres, "w", encoding="utf-8", newline="\n") as f:
    f.write(new_tres_txt)

# 2. Pack Slag Coal Status Card Art (exact 1000x760 25:19 RGB PNG)
card_src = os.path.join(BRAIN, "slag_coal_card_art_v2_1796357723706.jpg")
cim = Image.open(card_src).convert("RGB")
cim.save(os.path.join(SRC_DIR, "slag_coal_card_raw.jpg"), quality=95)
sw, sh = cim.size
target_ratio = 1000.0 / 760.0
src_ratio = sw / float(sh)
if src_ratio > target_ratio:
    tw = int(round(sh * target_ratio))
    x0 = (sw - tw) // 2
    ccrop = cim.crop((x0, 0, x0 + tw, sh))
else:
    th = int(round(sw / target_ratio))
    y0 = (sh - th) // 2
    ccrop = cim.crop((0, y0, sw, y0 + th))
card_final = ccrop.resize((1000, 760), Image.Resampling.LANCZOS)
card_dst = os.path.join(ROOT, "images", "packed", "card_portraits", "token", "things_slag_coal.png")
os.makedirs(os.path.dirname(card_dst), exist_ok=True)
card_final.save(card_dst, optimize=True)

# 3. Generate combined UI/Card audit sheet (256/64/32 power icon on dark/mid/light + 1000x760 card preview)
audit = Image.new("RGB", (1120, 480), (24, 21, 26))
draw = ImageDraw.Draw(audit)
# Dark/mid/light strips for icon check
for idx, bgc in enumerate(((26, 22, 28), (96, 86, 80), (218, 208, 194))):
    x0 = 20 + idx * 145
    draw.rectangle([x0, 24, x0 + 132, 220], fill=bgc)
    icon_116 = canvas.resize((116, 116), Image.Resampling.LANCZOS)
    audit.paste(icon_116, (x0 + 8, 36), icon_116)
    icon_40 = canvas.resize((40, 40), Image.Resampling.LANCZOS)
    audit.paste(icon_40, (x0 + 16, 166), icon_40)
    icon_24 = canvas.resize((24, 24), Image.Resampling.LANCZOS)
    audit.paste(icon_24, (x0 + 76, 174), icon_24)
# Compare side-by-side with things_train_speed_power at 96px
ts = Image.open(os.path.join(ROOT, "images", "powers", "things_train_speed_power.png")).convert("RGBA").resize((96, 96), Image.Resampling.LANCZOS)
bp = canvas.resize((96, 96), Image.Resampling.LANCZOS)
draw.rectangle([20, 246, 442, 420], fill=(32, 28, 34))
audit.paste(ts, (66, 278), ts)
audit.paste(bp, (246, 278), bp)
draw.text((28, 254), "TrainSpeed (BrakeFiend)   vs   BoilerPressure (Coalbelly)", fill=(235, 224, 205))
draw.text((20, 434), "Packed: 256x256 + 64x64 + power_atlas .tres", fill=(180, 190, 200))

# Card preview on right
card_thumb = card_final.resize((520, 395), Image.Resampling.LANCZOS)
draw.rectangle([486, 24, 1018, 431], outline=(205, 165, 95), width=2)
audit.paste(card_thumb, (492, 30))
draw.text((492, 438), "ThingsSlagCoal (1000x760, 25:19 Token Status Card)", fill=(235, 224, 205))

audit_path = os.path.join(SRC_DIR, "icon_and_card_audit.png")
audit.save(audit_path)
print("PACKED OK:")
print(" ", power_full, canvas.size)
print(" ", power_packed, (64, 64))
print(" ", dst_tres)
print(" ", card_dst, card_final.size)
print(" ", audit_path)
