import os
from collections import deque
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = r"d:\Things\Things-Workspace\STS2_Things"
BRAIN = r"C:\Users\adner\.gemini\antigravity\brain\fe2c5fc3-eb4f-4cd9-9424-47981f8aa14f"
SRC_DIR = os.path.join(ROOT, "source_assets", "monsters", "coalbelly_furnace")


def cutout_white_keep_canvas(path: str, size=(900, 900)) -> Image.Image:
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

    # Punch small pure-white enclosed gaps (e.g. inside dangling chain links / under whistle cap)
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
                if len(comp) >= 8 and mrgb.min() > 245.0 and (mrgb.max() - mrgb.min()) < 6.0:
                    # Strictly exclude pale gauge dials (warm cream has b < 225)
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

    # Ensure no artificial white sliver on the right-edge seam (copy col w-2 if w-1 drifted)
    if alpha[350:750, w - 1].mean() < 240 and alpha[350:750, w - 4].mean() > 240:
        for cx in range(w - 3, w):
            rgb_out[300:860, cx] = rgb_out[300:860, w - 4]
            alpha[300:860, cx] = alpha[300:860, w - 4]

    out = Image.fromarray(np.dstack([np.clip(rgb_out, 0, 255), np.clip(alpha, 0, 255)]).astype(np.uint8), "RGBA")
    return out if out.size == size else out.resize(size, Image.Resampling.LANCZOS)


def build_parallel_ruined_1080() -> Image.Image:
    W, H = 1920, 1080
    sky = np.zeros((H, W, 3), dtype=np.uint8)
    for y in range(H):
        t = np.clip(y / 640.0, 0.0, 1.0)
        sky[y, :, 0] = int(172 * (1 - t) + 74 * t)
        sky[y, :, 1] = int(202 * (1 - t) + 118 * t)
        sky[y, :, 2] = int(188 * (1 - t) + 106 * t)
    bg = Image.fromarray(sky, "RGB")

    epic = Image.open(os.path.join(ROOT, r"images\rooms\journey_train\journey_train_parallel_forest_epic.png")).convert("RGBA")
    eh = 620
    epic_r = epic.resize((int(round(epic.width * eh / epic.height)), eh), Image.Resampling.LANCZOS)
    bg.paste(epic_r, (-160, 18), epic_r)

    loco = Image.open(os.path.join(ROOT, r"images\rooms\journey_train\journey_train_parallel_car_locomotive.png")).convert("RGBA")
    lh = 440
    loco_r = loco.resize((int(round(loco.width * lh / loco.height)), lh), Image.Resampling.LANCZOS)
    bg.paste(loco_r, (210, 200), loco_r)

    ruin = Image.open(os.path.join(ROOT, r"images\rooms\journey_train\journey_train_ruined_interior.png")).convert("RGBA")
    rw, rh = ruin.size
    cw = int(round(rh * (16.0 / 9.0)))
    x0 = (rw - cw) // 2
    ruin_16 = ruin.crop((x0, 0, x0 + cw, rh)).resize((W, H), Image.Resampling.LANCZOS)
    bg.paste(ruin_16, (0, 0), ruin_16)
    return bg


def build_ref_loco_1080() -> Image.Image:
    loco_bg = Image.open(os.path.join(ROOT, r"images\rooms\journey_train\journey_train_locomotive_interior.png")).convert("RGBA")
    rw, rh = loco_bg.size
    cw = int(round(rh * (16.0 / 9.0)))
    x0 = (rw - cw) // 2
    out = Image.new("RGB", (1920, 1080), (145, 178, 170))
    c = loco_bg.crop((x0, 0, x0 + cw, rh)).resize((1920, 1080), Image.Resampling.LANCZOS)
    out.paste(c, (0, 0), c)
    return out


def composite_exact_1pt(bg: Image.Image, cutout_900: Image.Image, ox=1090, oy=50, show_guides=False) -> Image.Image:
    out = bg.convert("RGBA")

    # 1. Exact grounded contact shadow along the 36.4 deg front seam (1222, 568)->(1624, 864) + horizontal (1624, 864)->(1920, 864)
    sh = Image.new("RGBA", out.size, (0, 0, 0, 0))
    sd = ImageDraw.Draw(sh, "RGBA")
    sd.polygon([
        (1192, 576),
        (1614, 882),
        (1940, 882),
        (1940, 845),
        (1635, 845),
        (1245, 558),
    ], fill=(10, 7, 8, 195))
    sh = sh.filter(ImageFilter.GaussianBlur(radius=18))
    out = Image.alpha_composite(out, sh)

    # 2. Realistic soft Gaussian-feathered warm orange firebox glow cast diagonally onto worn burgundy carpet!
    gl = Image.new("RGBA", out.size, (0, 0, 0, 0))
    gd = ImageDraw.Draw(gl, "RGBA")
    gd.polygon([
        (1258, 608),
        (1450, 748),
        (1245, 840),
        (1010, 730),
        (1095, 622),
    ], fill=(238, 114, 34, 78))
    gd.polygon([
        (1280, 625),
        (1425, 732),
        (1295, 780),
        (1145, 705),
    ], fill=(255, 168, 64, 62))
    gl = gl.filter(ImageFilter.GaussianBlur(radius=48))
    out = Image.alpha_composite(out, gl)

    # 3. Paste boiler at EXACT 1:1 3D blueprint position (ox=1090, oy=50)!
    out.paste(cutout_900, (ox, oy), cutout_900)
    res = out.convert("RGB")

    # 4. Paste 4 realistic subtle hero proportion markers (matching exact 1920x1080 player combat positions!)
    d = ImageDraw.Draw(res, "RGBA")
    for name, cx, fy, hw, hh, col in (
        ("Defect",   190, 635, 145, 250, (72, 130, 142)),
        ("Silent",   320, 735, 130, 230, (92, 138, 102)),
        ("Regent",   470, 645, 150, 290, (70, 56, 86)),
        ("Ironclad", 640, 740, 150, 260, (168, 96, 72)),
    ):
        d.ellipse([cx - hw // 2, fy - 14, cx + hw // 2, fy + 14], fill=(10, 8, 8, 120))
        d.rounded_rectangle([cx - hw // 2 + 16, fy - hh, cx + hw // 2 - 16, fy - 4], radius=24, fill=(*col, 125), outline=(240, 226, 200, 185), width=2)
        d.rectangle([cx - 65, fy + 18, cx + 65, fy + 32], fill=(175, 48, 44, 210), outline=(25, 18, 18, 220))
        d.text((cx - 26, fy - hh // 2), name, fill=(250, 244, 232, 235))

    if show_guides:
        # True 1pt vanishing point (960, 375) verification rays
        vp = (960, 375)
        d.line([(0, 375), (1920, 375)], fill=(255, 100, 130, 140), width=1)
        d.ellipse([vp[0] - 6, vp[1] - 6, vp[0] + 6, vp[1] + 6], fill=(255, 80, 120, 230))
        d.line([vp, (1624, 864)], fill=(90, 255, 180, 175), width=2)
        d.line([(1624, 864), (1920, 864)], fill=(90, 255, 180, 175), width=2)
        d.line([(1390, 162), (1920, 162)], fill=(120, 215, 255, 140), width=2)
        # Hand-card HUD safe band + HP bar + Intent icon
        d.rectangle([0, 912, 1920, 1080], fill=(0, 0, 0, 65), outline=(245, 205, 95, 150), width=2)
        d.rectangle([1290, 878, 1780, 898], fill=(182, 46, 42, 230), outline=(28, 20, 18, 240), width=2)
        d.text((1480, 881), "304 / 304  [BP:1]", fill=(255, 245, 230, 255))
        d.ellipse([1375, 76, 1445, 146], fill=(20, 18, 22, 145), outline=(120, 245, 160, 225), width=3)
        d.text((1396, 104), "INT", fill=(150, 255, 180, 255))
    return res


v6a_cut = cutout_white_keep_canvas(os.path.join(BRAIN, "coalbelly_furnace_v6a_1pt_1796360974102.jpg"), size=(900, 900))
v6b_cut = cutout_white_keep_canvas(os.path.join(BRAIN, "coalbelly_furnace_v6b_1pt_maw_1796361028733.jpg"), size=(900, 900))
v6a_cut.save(os.path.join(SRC_DIR, "v6a_1pt_cutout_900.png"))
v6b_cut.save(os.path.join(SRC_DIR, "v6b_1pt_cutout_900.png"))

bg = build_parallel_ruined_1080()
ref = build_ref_loco_1080()

s_a_clean = composite_exact_1pt(bg, v6a_cut, ox=1090, oy=50, show_guides=False)
s_b_clean = composite_exact_1pt(bg, v6b_cut, ox=1090, oy=50, show_guides=False)
s_a_guide = composite_exact_1pt(bg, v6a_cut, ox=1090, oy=50, show_guides=True)

s_a_clean.save(os.path.join(SRC_DIR, "scene_check_v6a_1080.jpg"), quality=93)
s_b_clean.save(os.path.join(SRC_DIR, "scene_check_v6b_1080.jpg"), quality=93)
s_a_clean.save(os.path.join(BRAIN, "coalbelly_scene_check_v6a.jpg"), quality=93)
s_b_clean.save(os.path.join(BRAIN, "coalbelly_scene_check_v6b.jpg"), quality=93)

tw, th = 960, 540
grid = Image.new("RGB", (tw * 2, th * 2), (16, 14, 18))
gd = ImageDraw.Draw(grid)
for idx, (im_p, title) in enumerate((
    (ref,       "REF: Shipped locomotive_interior.png (Original 1-Point Bulkhead)"),
    (s_a_guide, "V6-A: True 3D 1-Point VP=(960,375) Proof (36.4 deg front / 0.0 deg right!)"),
    (s_a_clean, "V6-A: Classic Vintage Locomotive Bulkhead (Exact 1:1 1-Point Lock)"),
    (s_b_clean, "V6-B: Haunted Toothed-Arch Maw Bulkhead (Exact 1:1 1-Point Lock)"),
)):
    r, c = divmod(idx, 2)
    grid.paste(im_p.resize((tw, th), Image.Resampling.LANCZOS), (c * tw, r * th))
    gd.rectangle([c * tw + 8, r * th + 8, c * tw + 700, r * th + 34], fill=(16, 14, 18))
    gd.text((c * tw + 16, r * th + 14), title, fill=(246, 234, 212))
gd.line([(tw, 0), (tw, th * 2)], fill=(255, 220, 140), width=2)
gd.line([(0, th), (tw * 2, th)], fill=(255, 220, 140), width=2)

cp = os.path.join(SRC_DIR, "v6_scene_perspective_compare_2x2.jpg")
grid.save(cp, quality=93)
grid.save(os.path.join(BRAIN, "coalbelly_v6_perspective_compare.jpg"), quality=93)
print("SAVED V6 composites:", cp)
