import os
from collections import deque
import numpy as np
from PIL import Image, ImageDraw

ROOT = r"d:\Things\Things-Workspace\STS2_Things"
BRAIN = r"C:\Users\adner\.gemini\antigravity\brain\fe2c5fc3-eb4f-4cd9-9424-47981f8aa14f"
SRC_DIR = os.path.join(ROOT, "source_assets", "monsters", "coalbelly_furnace")
os.makedirs(SRC_DIR, exist_ok=True)


def cutout_white(path: str) -> Image.Image:
    im = Image.open(path).convert("RGBA")
    arr = np.array(im, dtype=np.float32)
    h, w, _ = arr.shape
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
    chroma = np.max(arr[:, :, :3], axis=2) - np.min(arr[:, :, :3], axis=2)
    is_white = (r > 238) & (g > 238) & (b > 238) & (chroma < 14)

    bg = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        if is_white[0, x] and not bg[0, x]:
            bg[0, x] = True; q.append((0, x))
        if is_white[h - 1, x] and not bg[h - 1, x]:
            bg[h - 1, x] = True; q.append((h - 1, x))
    for y in range(h):
        if is_white[y, 0] and not bg[y, 0]:
            bg[y, 0] = True; q.append((y, 0))
        if is_white[y, w - 1] and not bg[y, w - 1]:
            bg[y, w - 1] = True; q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not bg[ny, nx] and is_white[ny, nx]:
                bg[ny, nx] = True
                q.append((ny, nx))

    # Punch pure neutral white enclosed gaps (e.g. between side pipe & hull)
    visited = bg.copy()
    for sy in range(h):
        for sx in range(w):
            if is_white[sy, sx] and not visited[sy, sx]:
                comp = []
                cq = deque([(sy, sx)])
                visited[sy, sx] = True
                while cq:
                    cy, cx = cq.popleft()
                    comp.append((cy, cx))
                    for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                        if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and is_white[ny, nx]:
                            visited[ny, nx] = True
                            cq.append((ny, nx))
                ys_c = [p[0] for p in comp]
                xs_c = [p[1] for p in comp]
                mrgb = arr[ys_c, xs_c, :3].mean(axis=0)
                if len(comp) >= 25 and mrgb.min() > 243.0 and (mrgb.max() - mrgb.min()) < 7.0:
                    for cy, cx in comp:
                        bg[cy, cx] = True

    alpha = np.where(bg, 0.0, 255.0).astype(np.float32)
    solid = ~bg
    dist1 = np.zeros((h, w), dtype=bool)
    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
        dist1 |= np.roll(np.roll(bg, dy, axis=0), dx, axis=1) & solid
    dist2 = np.zeros((h, w), dtype=bool)
    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (-1, 1), (1, -1), (1, 1)):
        dist2 |= np.roll(np.roll(dist1, dy, axis=0), dx, axis=1) & solid & (~dist1)
    interior = solid & (~dist1) & (~dist2)

    rgb_out = arr[:, :, :3].copy()
    for ring, thresh in ((dist1, 86.0), (dist2, 132.0)):
        ys, xs = np.where(ring)
        for y, x in zip(ys, xs):
            p = arr[y, x, :3]
            lum = float(p.mean())
            if lum > thresh and (p.max() - p.min()) < 45.0:
                y0, y1 = max(0, y - 3), min(h, y + 4)
                x0, x1 = max(0, x - 3), min(w, x + 4)
                sm = interior[y0:y1, x0:x1]
                fg = arr[y0:y1, x0:x1, :3][sm].mean(axis=0) if sm.any() else np.array([34.0, 34.0, 38.0], dtype=np.float32)
                t = np.clip((255.0 - lum) / max(35.0, 255.0 - float(fg.mean())), 0.0, 1.0)
                if ring is dist1:
                    alpha[y, x] = t * 255.0
                    rgb_out[y, x] = fg
                elif t < 0.85:
                    alpha[y, x] = min(255.0, (0.35 + 0.65 * t) * 255.0)
                    rgb_out[y, x] = fg * 0.85 + p * 0.15

    out = Image.fromarray(np.dstack([np.clip(rgb_out, 0, 255), np.clip(alpha, 0, 255)]).astype(np.uint8), "RGBA")
    return out.crop(out.getbbox())


def flatten_right_barrel_1pt(im: Image.Image, seam_frac: float, slope_dy_per_dx: float, top_spread: float = 0.22) -> Image.Image:
    """Apply smooth 1-point perspective rectification to the horizontal right barrel (x > seam_x)
    so the bottom edge becomes strictly 0 deg horizontal and the top slightly opens up matching
    journey_train_locomotive_interior.png's true 1-point camera."""
    w, h = im.size
    pad_top = 80
    pad_bot = int(abs(slope_dy_per_dx) * w * (1.0 - seam_frac)) + 60
    oh = h + pad_top + pad_bot
    arr = np.array(im, dtype=np.float32)

    seam_x = w * seam_frac
    yy, xx = np.mgrid[0:oh, 0:w].astype(np.float32)
    # Distance to right of arch seam (smooth 24px C1 ramp so brass flange never kinks!)
    dx_raw = xx - seam_x
    blend = np.clip(dx_raw / 28.0, 0.0, 1.0)
    blend = blend * blend * (3.0 - 2.0 * blend)
    eff_dx = np.maximum(0.0, dx_raw) * blend

    # Bottom shifts DOWN by slope_dy_per_dx * eff_dx; top shifts subtly UP/flat by (1 - top_spread) factor for natural cylindrical volume
    y_norm = np.clip((yy - pad_top) / max(1.0, float(h)), 0.0, 1.0)
    # y_dst = y_src + pad_top + eff_dx * slope * (top_factor + (1 - top_factor) * y_norm)
    # Invert linearly per column for exact bilinear sampling
    bot_shift = eff_dx * slope_dy_per_dx
    top_shift = -eff_dx * slope_dy_per_dx * top_spread
    scale_y = 1.0 + (bot_shift - top_shift) / float(h)
    src_y = (yy - pad_top - top_shift) / np.maximum(0.5, scale_y)

    y0 = np.floor(src_y).astype(np.int32)
    fy = src_y - y0
    valid0 = (y0 >= 0) & (y0 < h)
    valid1 = (y0 + 1 >= 0) & (y0 + 1 < h)
    y0c = np.clip(y0, 0, h - 1)
    y1c = np.clip(y0 + 1, 0, h - 1)
    xi = xx.astype(np.int32)

    # Premultiplied bilinear to prevent dark fringe
    p0 = arr[y0c, xi].copy()
    p1 = arr[y1c, xi].copy()
    p0[~valid0] = 0.0
    p1[~valid1] = 0.0
    p0[:, :, :3] *= p0[:, :, 3:4] / 255.0
    p1[:, :, :3] *= p1[:, :, 3:4] / 255.0

    out = p0 * (1.0 - fy[:, :, None]) + p1 * fy[:, :, None]
    a = out[:, :, 3:4]
    rgb = np.where(a > 0.5, out[:, :, :3] / np.maximum(a, 0.5) * 255.0, 0.0)
    res = Image.fromarray(np.dstack([np.clip(rgb, 0, 255), np.clip(a, 0, 255)]).astype(np.uint8), "RGBA")
    return res.crop(res.getbbox())


def build_real_parallel_scene_1080() -> Image.Image:
    W, H = 1920, 1080
    # Warm sunlit sage-teal forest sky gradient matching train_parallel_forest_backdrop.gdshader
    sky = np.zeros((H, W, 3), dtype=np.uint8)
    for y in range(H):
        t = np.clip(y / 640.0, 0.0, 1.0)
        sky[y, :, 0] = int(172 * (1 - t) + 74 * t)
        sky[y, :, 1] = int(202 * (1 - t) + 118 * t)
        sky[y, :, 2] = int(188 * (1 - t) + 106 * t)
    bg = Image.fromarray(sky, "RGB")

    # Epic aqueduct / waterfall / giant mossy gear parallax layer
    epic = Image.open(os.path.join(ROOT, "images", "rooms", "journey_train", "journey_train_parallel_forest_epic.png")).convert("RGBA")
    eh = 620
    ew = int(round(epic.width * eh / epic.height))
    epic_r = epic.resize((ew, eh), Image.Resampling.LANCZOS)
    bg.paste(epic_r, (-160, 18), epic_r)

    # Parallel steam locomotive racing side-by-side at UV.y ~ 0.557 (room rail top y ≈ 602 on 1080p!)
    loco = Image.open(os.path.join(ROOT, "images", "rooms", "journey_train", "journey_train_parallel_car_locomotive.png")).convert("RGBA")
    lh = 440
    lw = int(round(loco.width * lh / loco.height))
    loco_r = loco.resize((lw, lh), Image.Resampling.LANCZOS)
    bg.paste(loco_r, (240, 200), loco_r)

    # Actual journey_train_ruined_interior.png cropped identically to 16:9 viewport (NJourneyTrainBackground is 2764.8x1296 -> center 2304x1296 -> 1920x1080)
    ruin = Image.open(os.path.join(ROOT, "images", "rooms", "journey_train", "journey_train_ruined_interior.png")).convert("RGBA")
    rw, rh = ruin.size
    crop_w = int(round(rh * (16.0 / 9.0)))
    x0 = (rw - crop_w) // 2
    ruin_16 = ruin.crop((x0, 0, x0 + crop_w, rh)).resize((W, H), Image.Resampling.LANCZOS)
    bg.paste(ruin_16, (0, 0), ruin_16)
    return bg


def build_ref_loco_1080() -> Image.Image:
    W, H = 1920, 1080
    loco_bg = Image.open(os.path.join(ROOT, "images", "rooms", "journey_train", "journey_train_locomotive_interior.png")).convert("RGBA")
    rw, rh = loco_bg.size
    crop_w = int(round(rh * (16.0 / 9.0)))
    x0 = (rw - crop_w) // 2
    out = Image.new("RGB", (W, H), (145, 178, 170))
    crop = loco_bg.crop((x0, 0, x0 + crop_w, rh)).resize((W, H), Image.Resampling.LANCZOS)
    out.paste(crop, (0, 0), crop)
    return out


def draw_hero_silhouettes_and_guides(canvas: Image.Image, show_guides: bool = True):
    d = ImageDraw.Draw(canvas, "RGBA")
    # 4 vanilla hero approximate bounding positions & feet (from real 1920x1080 combat stage!)
    heroes = [
        ("Defect",   190, 625, 145, 250, (72, 130, 142)),
        ("Silent",   320, 725, 130, 230, (92, 138, 102)),
        ("Regent",   470, 635, 150, 290, (70, 56, 86)),
        ("Ironclad", 640, 730, 150, 260, (168, 96, 72)),
    ]
    for name, cx, fy, hw, hh, col in heroes:
        d.ellipse([cx - hw // 2, fy - 16, cx + hw // 2, fy + 16], fill=(10, 8, 8, 125))
        d.rounded_rectangle([cx - hw // 2 + 16, fy - hh, cx + hw // 2 - 16, fy - 6], radius=24, fill=(*col, 135), outline=(240, 226, 200, 190), width=2)
        d.rectangle([cx - 65, fy + 18, cx + 65, fy + 32], fill=(175, 48, 44, 210), outline=(25, 18, 18, 220))
        d.text((cx - 28, fy - hh // 2), name, fill=(250, 244, 232, 235))

    if show_guides:
        # 1-point vanishing point rays from (960, 475) matching real carriage floor
        vp = (960, 475)
        d.ellipse([vp[0] - 6, vp[1] - 6, vp[0] + 6, vp[1] + 6], fill=(90, 240, 180, 200))
        for tx, ty in ((1280, 608), (1920, 955), (1560, 880), (1920, 770)):
            d.line([vp, (tx, ty)], fill=(90, 240, 180, 95), width=2)
        # Back wall baseboard horizontal reference
        d.line([(0, 606), (1920, 606)], fill=(120, 210, 255, 100), width=2)
        # Hand-card bottom safe zone (y > 905)
        d.rectangle([0, 905, 1920, 1080], fill=(0, 0, 0, 70), outline=(245, 205, 95, 150), width=2)
        d.text((24, 916), "HAND CARD / HUD BOTTOM ZONE (y > 905)", fill=(248, 222, 132, 220))
        # Enemy HP bar mockup under firebox
        d.rectangle([1210, 872, 1740, 892], fill=(182, 46, 42, 230), outline=(28, 20, 18, 240), width=2)
        d.text((1425, 875), "304 / 304  [BP:1]", fill=(255, 245, 230, 255))
        # Intent icon mockup above furnace crown
        d.ellipse([1395, 96, 1465, 166], fill=(20, 18, 22, 140), outline=(120, 245, 160, 220), width=3)
        d.text((1412, 124), "INT", fill=(150, 255, 180, 255))


def paste_boiler_wall(bg: Image.Image, boiler: Image.Image, target_h: int, place_x: int, place_y_bot: int, warm_floor_glow: bool = True) -> Image.Image:
    from PIL import ImageFilter
    out = bg.copy()
    bh = target_h
    bw = int(round(boiler.width * bh / boiler.height))
    br = boiler.resize((bw, bh), Image.Resampling.LANCZOS)

    # True Gaussian-feathered grounded contact shadow + soft warm orange firebox floor spill (zero hard ellipse rings!)
    sh_layer = Image.new("RGBA", out.size, (0, 0, 0, 0))
    sd = ImageDraw.Draw(sh_layer, "RGBA")
    sd.polygon([
        (place_x + int(bw * 0.01), place_y_bot - int(bh * 0.14)),
        (place_x + int(bw * 0.49), place_y_bot + 16),
        (1940, place_y_bot + 16),
        (1940, place_y_bot - int(bh * 0.04)),
        (place_x + int(bw * 0.08), place_y_bot - int(bh * 0.22)),
    ], fill=(10, 7, 8, 175))
    sh_layer = sh_layer.filter(ImageFilter.GaussianBlur(radius=22))
    out = Image.alpha_composite(out.convert("RGBA"), sh_layer)

    if warm_floor_glow:
        gl_layer = Image.new("RGBA", out.size, (0, 0, 0, 0))
        gd = ImageDraw.Draw(gl_layer, "RGBA")
        gcx = place_x + int(bw * 0.16)
        gcy = place_y_bot - int(bh * 0.09)
        gd.ellipse([gcx - 270, gcy - 92, gcx + 220, gcy + 88], fill=(235, 108, 32, 82))
        gd.ellipse([gcx - 135, gcy - 48, gcx + 120, gcy + 46], fill=(252, 166, 62, 68))
        gl_layer = gl_layer.filter(ImageFilter.GaussianBlur(radius=54))
        out = Image.alpha_composite(out, gl_layer)

    out_rgb = out.convert("RGB")
    out_rgb.paste(br, (place_x, place_y_bot - bh), br)
    return out_rgb


v5a_raw = cutout_white(os.path.join(BRAIN, "coalbelly_furnace_v5a_bulkhead_1796359996002.jpg"))
v5b_raw = cutout_white(os.path.join(BRAIN, "coalbelly_furnace_v5b_living_maw_1796360016075.jpg"))

# Flatten upward ~16 deg 2-point right barrel rail to dead 0.0 deg horizontal (exact 1-point carriage parity!)
v5a_rect = flatten_right_barrel_1pt(v5a_raw, seam_frac=0.47, slope_dy_per_dx=0.44, top_spread=0.22)
v5b_rect = flatten_right_barrel_1pt(v5b_raw, seam_frac=0.55, slope_dy_per_dx=0.44, top_spread=0.24)

# Also report actual rectified right-rail bottom-pixel slope to confirm ~0 deg horizontal
for nm, rim, sf in (("v5a_rect", v5a_rect, 0.56), ("v5b_rect", v5b_rect, 0.64)):
    aa = np.array(rim)[:, :, 3] > 128
    xs_s = [int(rim.width * f) for f in (sf, sf + 0.14, sf + 0.28)]
    ys_b = [int(np.where(aa[:, x])[0].max()) for x in xs_s if aa[:, x].any()]
    print(f"{nm} right-rail bottom y @ {xs_s}: {ys_b} (delta={ys_b[-1]-ys_b[0]}px)")

v5a_rect.save(os.path.join(SRC_DIR, "v5a_rect_cutout.png"))
v5b_rect.save(os.path.join(SRC_DIR, "v5b_rect_cutout.png"))

base_scene = build_real_parallel_scene_1080()
ref_loco = build_ref_loco_1080()

# Seat flush across ENTIRE right half of ruined train carriage (right barrel seals seamlessly past x = 1920!)
shot_v5a_clean = paste_boiler_wall(base_scene, v5a_rect, target_h=775, place_x=1140, place_y_bot=874)
shot_v5b_clean = paste_boiler_wall(base_scene, v5b_rect, target_h=775, place_x=1120, place_y_bot=874)
shot_v5b = shot_v5b_clean.copy()
draw_hero_silhouettes_and_guides(shot_v5b, show_guides=True)
draw_hero_silhouettes_and_guides(shot_v5a_clean, show_guides=False)
draw_hero_silhouettes_and_guides(shot_v5b_clean, show_guides=False)

shot_v5a_clean.save(os.path.join(SRC_DIR, "scene_check_v5a_1080.jpg"), quality=92)
shot_v5b_clean.save(os.path.join(SRC_DIR, "scene_check_v5b_1080.jpg"), quality=92)
shot_v5a_clean.save(os.path.join(BRAIN, "coalbelly_scene_check_v5a.jpg"), quality=92)
shot_v5b_clean.save(os.path.join(BRAIN, "coalbelly_scene_check_v5b.jpg"), quality=92)

# Build 2x2 comparison sheet: Top-Left = Reference shipped locomotive_interior, Top-Right = V5-B w/ 1pt guides, Bot-Left = V5-A clean, Bot-Right = V5-B clean
tw, th = 960, 540
grid = Image.new("RGB", (tw * 2, th * 2), (16, 14, 18))
panels = [
    (ref_loco,        "REF: Shipped locomotive_interior.png (1-Point Carriage Perspective)"),
    (shot_v5b,        "V5-B (1pt Rectified + VP Perspective Guides & HUD Safe Zones)"),
    (shot_v5a_clean,  "V5-A: Classic Vintage Locomotive Bulkhead (Armless / Eyeless / Legless)"),
    (shot_v5b_clean,  "V5-B: Haunted Toothed-Maw + Twin Steam Nozzles + Side Vents"),
]
gd = ImageDraw.Draw(grid)
for idx, (im_p, title) in enumerate(panels):
    r, c = divmod(idx, 2)
    grid.paste(im_p.resize((tw, th), Image.Resampling.LANCZOS), (c * tw, r * th))
    gd.rectangle([c * tw + 8, r * th + 8, c * tw + 680, r * th + 34], fill=(16, 14, 18))
    gd.text((c * tw + 16, r * th + 14), title, fill=(246, 234, 212))
gd.line([(tw, 0), (tw, th * 2)], fill=(255, 220, 140), width=2)
gd.line([(0, th), (tw * 2, th)], fill=(255, 220, 140), width=2)

comp_path = os.path.join(SRC_DIR, "v5_scene_perspective_compare_2x2.jpg")
grid.save(comp_path, quality=92)
grid.save(os.path.join(BRAIN, "coalbelly_v5_perspective_compare.jpg"), quality=92)
print("v5a_raw:", v5a_raw.size, "v5a_rect:", v5a_rect.size)
print("v5b_raw:", v5b_raw.size, "v5b_rect:", v5b_rect.size)
print("Saved:", comp_path)
