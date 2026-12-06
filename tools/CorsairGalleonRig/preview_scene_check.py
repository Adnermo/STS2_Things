"""Cut out all 7 Corsair Galleon artworks and composite 1:1 1920x1080 Ruined + SparklingBlueSea review scenes."""
from __future__ import annotations

import math
import os
from collections import deque
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(r"d:\Things\Things-Workspace\STS2_Things")
BRAIN = Path(r"C:\Users\adner\.gemini\antigravity\brain\fe2c5fc3-eb4f-4cd9-9424-47981f8aa14f")
SRC_OUT = ROOT / "source_assets/monsters/corsair_galleon"
SRC_OUT.mkdir(parents=True, exist_ok=True)

RAW_FILES = {
    "ship":      BRAIN / "corsair_galleon_v2_wide_1796391210849.jpg",
    "anchor":    BRAIN / "corsair_anchor_v2_1796391229785.jpg",
    "cutlass":   BRAIN / "corsair_cutlass_v2_1796391217030.jpg",
    "gunner":    BRAIN / "corsair_gunner_v2_1796391231126.jpg",
    "powderkeg": BRAIN / "corsair_powderkeg_v2_1796391233529.jpg",
    "bulwark":   BRAIN / "corsair_bulwark_v2_final_1796391210458.jpg",
    "bosun":     BRAIN / "corsair_bosun_v2_1796391149029.jpg",
}

V1_SHIP = BRAIN / "corsair_galleon_v1_1796383234670.jpg"
VANILLA_DIR = Path(r"C:\Users\adner\.gemini\config\skills\sts2-monster-art\resources")


def cutout_white_clean(path: Path, protect_foam_bottom: bool = False) -> Image.Image:
    im = Image.open(path).convert("RGBA")
    arr = np.array(im, dtype=np.float32)
    h, w, _ = arr.shape
    r, g, b = arr[..., 0], arr[..., 1], arr[..., 2]
    chroma = np.max(arr[..., :3], axis=2) - np.min(arr[..., :3], axis=2)
    # Tight pure-white check so warm cream sails, skull stencil & pale aqua sea-foam survive intact!
    is_white = (r > 240) & (g > 240) & (b > 240) & (chroma < 12)

    bg = np.zeros((h, w), dtype=bool)
    # Border-seeded flood fill via OpenCV connectedComponents (blazing fast!)
    n_lbl, lbl = cv2.connectedComponents(is_white.astype(np.uint8), connectivity=4)
    border_labels = set()
    border_labels.update(np.unique(lbl[0, :]).tolist())
    border_labels.update(np.unique(lbl[h - 1, :]).tolist())
    border_labels.update(np.unique(lbl[:, 0]).tolist())
    border_labels.update(np.unique(lbl[:, w - 1]).tolist())
    border_labels.discard(0)
    if border_labels:
        bg = np.isin(lbl, list(border_labels))

    # Punch enclosed PURE white holes (between rigging ropes, pulley rings, wheel spokes, legs, chains)
    # Strictly protect warm cream (b < 238) and pale aqua foam (r < 242)!
    stats_n, stats_lbl, stats, _ = cv2.connectedComponentsWithStats((is_white & (~bg)).astype(np.uint8), connectivity=4)
    for ci in range(1, stats_n):
        area = int(stats[ci, cv2.CC_STAT_AREA])
        if area < 6:
            continue
        ys_c, xs_c = np.where(stats_lbl == ci)
        if protect_foam_bottom and ys_c.mean() > h * 0.89:
            continue
        mrgb = arr[ys_c, xs_c, :3].mean(axis=0)
        if mrgb.min() > 246.5 and (mrgb.max() - mrgb.min()) < 4.5:
            bg[ys_c, xs_c] = True

    alpha = np.where(bg, 0.0, 255.0).astype(np.float32)
    solid = ~bg
    bg_u8 = bg.astype(np.uint8)
    dist1 = (cv2.dilate(bg_u8, np.array([[0, 1, 0], [1, 1, 1], [0, 1, 0]], np.uint8)) > 0) & solid
    dist2 = (cv2.dilate(dist1.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0) & solid & (~dist1)
    interior = solid & (~dist1) & (~dist2)

    rgb_out = arr[..., :3].copy()
    # Recover clean foreground color along 2px edge rings to crush any JPEG white halo
    for ring, thresh in ((dist1, 95.0), (dist2, 150.0)):
        ys, xs = np.where(ring)
        for y, x in zip(ys, xs):
            if protect_foam_bottom and y > int(h * 0.89):
                # Keep pale aqua sea-foam crisp without darkening into brown outline
                p = arr[y, x, :3]
                lum = float(p.mean())
                if lum > 228 and (p.max() - p.min()) < 16:
                    alpha[y, x] = np.clip((252.0 - lum) / 28.0, 0.0, 1.0) * 255.0
                continue
            p = arr[y, x, :3]
            lum = float(p.mean())
            if lum > thresh and (p.max() - p.min()) < 38.0:
                y0, y1 = max(0, y - 3), min(h, y + 4)
                x0, x1 = max(0, x - 3), min(w, x + 4)
                sm = interior[y0:y1, x0:x1]
                fg = arr[y0:y1, x0:x1, :3][sm].mean(axis=0) if sm.any() else np.array([34.0, 32.0, 30.0], dtype=np.float32)
                t = np.clip((252.0 - lum) / max(32.0, 252.0 - float(fg.mean())), 0.0, 1.0)
                if ring is dist1:
                    alpha[y, x] = t * 255.0
                    rgb_out[y, x] = fg
                elif t < 0.86:
                    alpha[y, x] = min(255.0, (0.35 + 0.65 * t) * 255.0)
                    rgb_out[y, x] = fg * 0.82 + p * 0.18

    rgb_out[alpha < 2] = 0
    return Image.fromarray(np.dstack([np.clip(rgb_out, 0, 255), np.clip(alpha, 0, 255)]).astype(np.uint8), "RGBA")


def trim_pad(im: Image.Image, pad: int = 8) -> Image.Image:
    a = np.array(im)[..., 3]
    ys, xs = np.where(a > 12)
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(im.width, int(xs.max()) + pad + 1)
    y1 = min(im.height, int(ys.max()) + pad + 1)
    return im.crop((x0, y0, x1, y1))


def build_coastal_ruined_1080() -> tuple[Image.Image, Image.Image]:
    """Build clean procedural 1920x1080 SparklingBlueSea sky/ocean backdrop matching train_ocean_backdrop.gdshader."""
    W, H = 1920, 1080
    s = np.zeros((H, W, 3), dtype=np.float32)
    hy = 242  # Exact sea_horizon_y = 0.224 * 1080
    # Sky gradient: deep marine-indigo zenith -> cerulean -> luminous opal-mist horizon
    for y in range(hy):
        t = y / float(hy)
        t2 = t ** 1.45
        c_top = np.array([28.0, 62.0, 108.0])
        c_mid = np.array([76.0, 128.0, 174.0])
        c_hor = np.array([204.0, 226.0, 236.0])
        col = c_top * (1 - t * 2) + c_mid * (t * 2) if t < 0.5 else c_mid * (1 - (t - 0.5) * 2) + c_hor * ((t - 0.5) * 2)
        s[y, :] = col * 0.75 + (c_top * (1 - t2) + c_hor * t2) * 0.25
    # Pale left sunlit glow at sun_pos = (0.30, 0.125) -> (576, 135)
    yy, xx = np.mgrid[0:hy, 0:W]
    ds = np.hypot((xx - 576.0) / 260.0, (yy - 135.0) / 110.0)
    glow = np.exp(-ds * ds * 1.4)[..., None]
    sun_disc = np.clip(1.0 - np.hypot(xx - 576.0, yy - 135.0) / 36.0, 0.0, 1.0)[..., None]
    s[:hy] = np.clip(s[:hy] + glow * np.array([72.0, 66.0, 52.0]) + sun_disc * np.array([95.0, 92.0, 82.0]), 0, 255)
    # Soft misty clouds
    rng = np.random.default_rng(42)
    for cx, cy, rx, ry, a in ((420, 148, 220, 24, 0.24), (920, 118, 280, 26, 0.20), (1460, 152, 260, 22, 0.22)):
        cm = np.exp(-(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2))[..., None] * a
        s[:hy] = s[:hy] * (1 - cm) + np.array([228.0, 238.0, 244.0]) * cm
    # Sapphire ocean y=242..530 with sunlit horizontal wave bands & left shimmer column
    for y in range(hy, 535):
        d = (y - hy) / float(535 - hy)
        base = np.array([82.0, 138.0, 178.0]) * (1 - d ** 0.7) + np.array([16.0, 58.0, 108.0]) * (d ** 0.7)
        wave = math.sin(y * (0.85 - 0.52 * d) + math.sin(y * 0.17) * 1.2) * (10.0 + 14.0 * d)
        xs_arr = np.arange(W, dtype=np.float32)
        swirl = np.sin(xs_arr * (0.011 - 0.005 * d) + y * 0.35) * (5.0 + 7.0 * d)
        sun_col = np.exp(-(((xs_arr - 576.0) / (150.0 + 280.0 * d)) ** 2)) * (0.42 - 0.14 * d)
        row = base[None, :] + (wave + swirl)[:, None] * np.array([0.45, 0.78, 1.05])[None, :]
        row = row * (1 - sun_col[:, None]) + np.array([210.0, 234.0, 246.0])[None, :] * sun_col[:, None]
        s[y, :] = np.clip(row, 0, 255)
    for _ in range(140):
        sy = int(rng.integers(hy + 4, 492))
        d = (sy - hy) / 250.0
        sx = int(rng.normal(640, 440))
        sw = int(rng.integers(14, int(34 + 80 * d)))
        if 0 <= sx < W - sw:
            al = float(rng.uniform(0.18, 0.48))
            s[sy:sy + 2, sx:sx + sw] = s[sy:sy + 2, sx:sx + sw] * (1 - al) + np.array([228.0, 244.0, 252.0]) * al
    ocean_im = Image.fromarray(np.clip(s, 0, 255).astype(np.uint8), "RGB")

    ruin = Image.open(ROOT / "images/rooms/journey_train/journey_train_ruined_interior.png").convert("RGBA")
    rw, rh = ruin.size
    cw = int(round(rh * (16.0 / 9.0)))
    x0 = (rw - cw) // 2
    ruin_16 = ruin.crop((x0, 0, x0 + cw, rh)).resize((W, H), Image.Resampling.LANCZOS)
    return ocean_im, ruin_16


def paste_scaled_bottom_center(canvas: Image.Image, sprite: Image.Image, cx: float, by: float, target_h: int,
                               shadow: bool = True, shadow_rx: float = 0.42, flip_x: bool = False) -> tuple[int, int, int, int]:
    sp = sprite.transpose(Image.Transpose.FLIP_LEFT_RIGHT) if flip_x else sprite
    sc = target_h / sp.height
    nw = max(1, int(round(sp.width * sc)))
    nh = target_h
    rs = sp.resize((nw, nh), Image.Resampling.LANCZOS)
    px = int(round(cx - nw * 0.5))
    py = int(round(by - nh))
    if shadow:
        sh = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
        sd = ImageDraw.Draw(sh, "RGBA")
        rx = int(nw * shadow_rx)
        ry = max(8, int(nh * 0.065))
        sd.ellipse([cx - rx, by - ry, cx + rx, by + ry], fill=(12, 8, 10, 145))
        sh = sh.filter(ImageFilter.GaussianBlur(radius=9))
        canvas.alpha_composite(sh)
    canvas.paste(rs, (px, py), rs)
    return (px, py, nw, nh)


def draw_catenary_zipline(draw: ImageDraw.ImageDraw, p0: tuple[float, float], p1: tuple[float, float],
                          sag: float = 16.0, load_t: float | None = None, load_dip: float = 18.0) -> tuple[float, float]:
    """Draw heavy braided matte-gouache rope+chain zip-line with optional sliding robot load dip."""
    pts = []
    N = 40
    loaded_pt = ((p0[0] + p1[0]) * 0.5, (p0[1] + p1[1]) * 0.5)
    for i in range(N + 1):
        t = i / N
        x = p0[0] + (p1[0] - p0[0]) * t
        y = p0[1] + (p1[1] - p0[1]) * t + sag * 4.0 * t * (1.0 - t)
        if load_t is not None:
            # Triangular tension dip peaking sharply at pulley wheel t = load_t!
            tri = (t / load_t) if t <= load_t else ((1.0 - t) / max(1e-4, 1.0 - load_t))
            y += load_dip * tri
        pts.append((x, y))
        if load_t is not None and abs(t - load_t) < (0.55 / N):
            loaded_pt = (x, y)
    # Lineless soft matte-gouache braided hemp cable (zero heavy black comic marker outline!)
    sh_pts = [(x, y + 1.8) for x, y in pts]
    draw.line(sh_pts, fill=(68, 56, 42, 225), width=6, joint="curve")
    # Warm muted hemp-tan rope body matching V2 anchor spool
    draw.line(pts, fill=(146, 128, 96, 255), width=5, joint="curve")
    # Subtle diagonal rope strand notches painted softly in local darker ochre-brown
    for i in range(2, N, 2):
        x0, y0 = pts[i]
        dx = pts[i + 1][0] - pts[i - 1][0]
        dy = pts[i + 1][1] - pts[i - 1][1]
        ln = max(1e-4, math.hypot(dx, dy))
        nx, ny = -dy / ln, dx / ln
        draw.line([(x0 - nx * 1.6, y0 - ny * 1.6), (x0 + nx * 1.8 + dx / ln * 2.5, y0 + ny * 1.8 + dy / ln * 2.5)],
                  fill=(104, 88, 62, 165), width=2)
    # Crisp flat sunlit ochre upper plane
    hi_pts = [(x, y - 1.3) for x, y in pts]
    draw.line(hi_pts, fill=(186, 168, 128, 210), width=2, joint="curve")
    return loaded_pt


def draw_hero_markers(d: ImageDraw.ImageDraw) -> None:
    for name, cx, fy, hw, hh, col in (
        ("Defect",   185, 640, 138, 240, (72, 130, 142)),
        ("Silent",   315, 738, 126, 222, (92, 138, 102)),
        ("Regent",   465, 648, 142, 275, (70, 56, 86)),
        ("Ironclad", 615, 742, 142, 248, (168, 96, 72)),
    ):
        d.ellipse([cx - hw // 2, fy - 12, cx + hw // 2, fy + 12], fill=(10, 8, 8, 120))
        d.rounded_rectangle([cx - hw // 2 + 16, fy - hh, cx + hw // 2 - 16, fy - 4], radius=22,
                            fill=(*col, 130), outline=(242, 228, 202, 190), width=2)
        d.rectangle([cx - 58, fy + 14, cx + 58, fy + 28], fill=(176, 48, 44, 220), outline=(24, 18, 18, 235))
        d.text((cx - 24, fy - hh // 2), name, fill=(252, 246, 234, 240))


def draw_hp_bar(d: ImageDraw.ImageDraw, cx: float, y: float, w: int, label: str, col=(184, 46, 42)) -> None:
    x0, x1 = int(cx - w // 2), int(cx + w // 2)
    d.rectangle([x0, y, x1, y + 16], fill=(*col, 230), outline=(24, 18, 16, 245), width=2)
    d.text((x0 + 8, y + 2), label, fill=(255, 246, 232, 255))


def main() -> None:
    parts: dict[str, Image.Image] = {}
    for k, p in RAW_FILES.items():
        print(f"Cutting out {k}: {p.name}")
        cut = cutout_white_clean(p, protect_foam_bottom=(k == "ship"))
        cut = trim_pad(cut, pad=10)
        cut.save(SRC_OUT / f"corsair_{k}_rgba.png", optimize=True)
        parts[k] = cut
        print(f"  -> saved corsair_{k}_rgba.png {cut.size}")

    ocean, ruin = build_coastal_ruined_1080()

    def compose_base_with_ship() -> tuple[Image.Image, tuple[float, float], tuple[float, float]]:
        c = ocean.convert("RGBA")
        # Paste Ironclad Corsair Galleon ON THE SPARKLING BLUE SEA (waterline y=486, cleanly above ruined sill y=491!)
        ship = parts["ship"]
        target_h = 420
        sc = target_h / ship.height
        sw = int(round(ship.width * sc))
        sh = target_h
        ship_rs = ship.resize((sw, sh), Image.Resampling.LANCZOS)
        ship_cx = 1275
        ship_by = 488
        sx, sy = int(round(ship_cx - sw * 0.5)), int(round(ship_by - sh))

        # Soft dark hull water shadow + faint turquoise wake directly under keel
        wk = Image.new("RGBA", c.size, (0, 0, 0, 0))
        wd = ImageDraw.Draw(wk, "RGBA")
        wd.ellipse([sx + sw * 0.08, ship_by - 15, sx + sw * 0.80, ship_by + 16], fill=(8, 30, 56, 145))
        wd.polygon([(sx - 95, ship_by - 2), (sx + sw * 0.14, ship_by - 7), (sx + sw * 0.14, ship_by + 7), (sx - 120, ship_by + 13)],
                   fill=(196, 232, 240, 82))
        wk = wk.filter(ImageFilter.GaussianBlur(radius=9))
        c.alpha_composite(wk)

        # Paste ship BEHIND ruined train carriage so broken right steel ribs & bottom sill overlap naturally!
        c.paste(ship_rs, (sx, sy), ship_rs)
        c.alpha_composite(ruin)

        # Exact hanging brass pulley disc centers on trimmed V2 ship (measured from corsair_galleon_v2_wide)
        pulley_a = (sx + sw * 0.275, sy + sh * 0.384)
        pulley_b = (sx + sw * 0.566, sy + sh * 0.393)
        return c, pulley_a, pulley_b

    # ── SCENE 1: Opening Combat Board + Mid-Slide Boarding Showcase ──
    s1, pa, pb = compose_base_with_ship()
    # Two bolted Zip-line Anchors clamped cleanly on rear mahogany carriage deck edge (y=582..594)
    anc_a_pos = (885, 586)
    anc_b_pos = (1740, 592)
    paste_scaled_bottom_center(s1, parts["anchor"], anc_a_pos[0], anc_a_pos[1], target_h=128, shadow_rx=0.45, flip_x=False)
    paste_scaled_bottom_center(s1, parts["anchor"], anc_b_pos[0], anc_b_pos[1], target_h=128, shadow_rx=0.45, flip_x=True)

    # Anchor top brass eye-ring inner world positions (trimmed V2 anchor: eye-ring near cx + 0.025*w, by - 0.89*h)
    anc_w = 128 * parts["anchor"].width / parts["anchor"].height
    ring_a = (anc_a_pos[0] + anc_w * 0.02, anc_a_pos[1] - 114)
    ring_b = (anc_b_pos[0] - anc_w * 0.02, anc_b_pos[1] - 114)

    # Draw live taut lineless braided catenary cables (loaded with mid-slide Cutlass & Powderkeg bots!)
    cable_layer = Image.new("RGBA", s1.size, (0, 0, 0, 0))
    cd = ImageDraw.Draw(cable_layer, "RGBA")
    hook_pt_a = draw_catenary_zipline(cd, pa, ring_a, sag=10.0, load_t=0.56, load_dip=18.0)
    hook_pt_b = draw_catenary_zipline(cd, pb, ring_b, sag=14.0, load_t=0.44, load_dip=14.0)
    # Crisp flat gouache golden friction spark slivers at pulley-cable contact
    for hx, hy in (hook_pt_a, hook_pt_b):
        for ang, ln in ((0.42, 22), (0.88, 16), (0.14, 18), (-0.24, 12)):
            cd.line([(hx, hy), (hx + math.cos(ang) * ln, hy - math.sin(ang) * ln)], fill=(252, 224, 126, 240), width=3)
    s1.alpha_composite(cable_layer)

    # Show 2 robots actively ZIP-LINING down the cables (hanging directly from their V2 brass pulley wheels!)
    cut_mid = parts["cutlass"].resize((182, int(round(182 * parts["cutlass"].height / parts["cutlass"].width))), Image.Resampling.LANCZOS)
    s1.paste(cut_mid, (int(hook_pt_a[0] - cut_mid.width * 0.695), int(hook_pt_a[1] - cut_mid.height * 0.085)), cut_mid)

    pkg_mid = parts["powderkeg"].resize((132, int(round(132 * parts["powderkeg"].height / parts["powderkeg"].width))), Image.Resampling.LANCZOS)
    s1.paste(pkg_mid, (int(hook_pt_b[0] - pkg_mid.width * 0.315), int(hook_pt_b[1] - pkg_mid.height * 0.055)), pkg_mid)

    # Also show 2 landed bots on the burgundy carpet for instant scale read (Gunner + Bulwark)
    paste_scaled_bottom_center(s1, parts["gunner"], 1140, 775, target_h=168)
    paste_scaled_bottom_center(s1, parts["bulwark"], 1455, 795, target_h=205)

    r1 = s1.convert("RGB")
    d1 = ImageDraw.Draw(r1, "RGBA")
    draw_hero_markers(d1)
    # UI guides: Ship HP bar tucked neatly along waterline/sill + Anchor HP bars + Bot HP bars + Hand card band
    draw_hp_bar(d1, 1265, 492, 340, "IRONCLAD CORSAIR  256 / 256  [Lines: 2]")
    draw_hp_bar(d1, anc_a_pos[0], anc_a_pos[1] + 6, 118, "A: 62/62", (196, 126, 38))
    draw_hp_bar(d1, anc_b_pos[0], anc_b_pos[1] + 6, 118, "B: 62/62", (196, 126, 38))
    draw_hp_bar(d1, 1140, 783, 108, "32/32")
    draw_hp_bar(d1, 1455, 803, 120, "40/40")
    d1.rectangle([0, 912, 1920, 1080], fill=(0, 0, 0, 58), outline=(245, 208, 102, 145), width=2)
    d1.text((22, 922), "HAND CARD SAFE ZONE (y >= 912)", fill=(245, 224, 152, 220))
    d1.rectangle([16, 14, 830, 44], fill=(14, 18, 26, 200))
    d1.text((28, 22), "V2 LINELESS OPENING & MID-SLIDE  |  Ruined (Preset=1) + SparklingBlueSea (Theme=0)  |  1920x1080", fill=(246, 236, 214, 255))
    r1.save(SRC_OUT / "corsair_scene_opening_1080.jpg", quality=93)
    r1.save(BRAIN / "corsair_scene_opening_1080.jpg", quality=93)

    # ── SCENE 2: Crowded Multi-Wave Board (ALL 5 Variants, 9 Simultaneous Bots!) ──
    s2, pa2, pb2 = compose_base_with_ship()
    paste_scaled_bottom_center(s2, parts["anchor"], anc_a_pos[0], anc_a_pos[1], target_h=128, shadow_rx=0.45, flip_x=False)
    paste_scaled_bottom_center(s2, parts["anchor"], anc_b_pos[0], anc_b_pos[1], target_h=128, shadow_rx=0.45, flip_x=True)
    cl2 = Image.new("RGBA", s2.size, (0, 0, 0, 0))
    cd2 = ImageDraw.Draw(cl2, "RGBA")
    draw_catenary_zipline(cd2, pa2, ring_a, sag=12.0)
    draw_catenary_zipline(cd2, pb2, ring_b, sag=14.0)
    s2.alpha_composite(cl2)

    # Back row (y=725..735) then Front row (y=838..848) -> clean Y-sorted depth!
    wave_layout = [
        ("bosun",     1035, 725, 212, "36/36"),
        ("gunner",    1240, 726, 158, "32/32"),
        ("powderkeg", 1425, 724, 146, "28/28"),
        ("cutlass",   1610, 730, 192, "36/36"),
        ("cutlass",    915, 838, 202, "36/36"),
        ("bulwark",   1155, 842, 206, "40/40"),
        ("powderkeg", 1365, 836, 152, "28/28"),
        ("bosun",     1565, 844, 218, "36/36"),
        ("gunner",    1765, 840, 166, "32/32"),
    ]
    for kind, cx, by, th, _ in wave_layout:
        paste_scaled_bottom_center(s2, parts[kind], cx, by, target_h=th)

    r2 = s2.convert("RGB")
    d2 = ImageDraw.Draw(r2, "RGBA")
    draw_hero_markers(d2)
    draw_hp_bar(d2, 1265, 492, 340, "IRONCLAD CORSAIR  256 / 256  [Lines: 2]")
    draw_hp_bar(d2, anc_a_pos[0], anc_a_pos[1] + 6, 118, "A: 62/62", (196, 126, 38))
    draw_hp_bar(d2, anc_b_pos[0], anc_b_pos[1] + 6, 118, "B: 62/62", (196, 126, 38))
    for _, cx, by, _, lbl in wave_layout:
        draw_hp_bar(d2, cx, by + 6, 92, lbl)
    d2.rectangle([0, 912, 1920, 1080], fill=(0, 0, 0, 58), outline=(245, 208, 102, 145), width=2)
    d2.rectangle([16, 14, 860, 44], fill=(14, 18, 26, 200))
    d2.text((28, 22), "V2 LINELESS CROWDED WAVE CHECK (9 LIVE BOTS, ALL 5 VARIANTS!)  |  bot_1..bot_10 + overflow", fill=(246, 236, 214, 255))
    r2.save(SRC_OUT / "corsair_scene_crowded_1080.jpg", quality=93)
    r2.save(BRAIN / "corsair_scene_crowded_1080.jpg", quality=93)

    # ── SHEET 3: Crisp 7-Piece Silhouette, Cutout & Scale Lineup Audit ──
    LW, LH = 1920, 980
    sheet = Image.new("RGBA", (LW, LH), (30, 38, 48, 255))
    sd = ImageDraw.Draw(sheet, "RGBA")
    sd.rectangle([24, 54, LW - 24, 520], fill=(42, 68, 96, 255), outline=(140, 122, 86, 220), width=2)
    ship_s = parts["ship"].resize((int(parts["ship"].width * 410 / parts["ship"].height), 410), Image.Resampling.LANCZOS)
    sheet.paste(ship_s, ((LW - ship_s.width) // 2, 78), ship_s)
    sd.text((40, 66), "V2 MAIN ELITE: Ironclad Corsair  (HP 248-264 | A7+ 268-286 | Normal non-structure creature HP | Lineless gouache)", fill=(250, 240, 218, 255))

    sd.rectangle([24, 540, LW - 24, LH - 24], fill=(46, 36, 40, 255), outline=(140, 122, 86, 220), width=2)
    sd.line([(24, 885), (LW - 24, 885)], fill=(120, 98, 76, 200), width=2)
    lineup = [
        ("anchor",    185, 205, "Zipline Anchor x2\n58-64 HP | Perm. Sever"),
        ("cutlass",   485, 290, "1. Cutlass Bot\n34-38 HP | Slash 6x2"),
        ("gunner",    805, 248, "2. Gunner Bot\n30-34 HP | 10 + Weak"),
        ("powderkeg", 1110, 232, "3. Powderkeg Bot\n26-30 HP | Back-blast!"),
        ("bulwark",   1425, 305, "4. Bulwark Bot\n38-42 HP | Ship Shield"),
        ("bosun",     1735, 315, "5. Bosun Horn Bot\n34-38 HP | Team Str/Vuln"),
    ]
    for k, cx, th, cap in lineup:
        paste_scaled_bottom_center(sheet, parts[k], cx, 885, target_h=th)
        for li, line in enumerate(cap.split("\n")):
            sd.text((cx - 88, 898 + li * 18), line, fill=(246, 236, 214, 255))
    sd.rectangle([24, 12, 920, 42], fill=(16, 20, 26, 240))
    sd.text((36, 20), "V2 ALL 7 LINELESS CUTOUTS - ZERO-HALO LINEUP & RELATIVE SCALE AUDIT  (Pure native art, 0 patches)", fill=(252, 242, 220, 255))
    sheet.convert("RGB").save(SRC_OUT / "corsair_lineup_7_audit.jpg", quality=93)
    sheet.convert("RGB").save(BRAIN / "corsair_lineup_7_audit.jpg", quality=93)

    # ── SHEET 4: Vanilla STS2 Construct Parity + V1 vs V2 Ship Comparison ──
    PW, PH = 1920, 980
    par = Image.new("RGBA", (PW, PH), (34, 32, 38, 255))
    pd = ImageDraw.Draw(par, "RGBA")
    pd.rectangle([24, 12, 980, 42], fill=(16, 20, 26, 240))
    pd.text((36, 20), "STYLE PARITY AUDIT: V2 CORSAIR CONSTRUCTS vs REAL VANILLA STS2 CONSTRUCTS + V1->V2 SHIP", fill=(252, 242, 220, 255))

    # Top half: Real vanilla constructs interleaved next to V2 Corsair constructs on shared neutral room floor!
    pd.rectangle([24, 54, PW - 24, 512], fill=(56, 46, 52, 255), outline=(140, 122, 86, 220), width=2)
    pd.line([(24, 438), (PW - 24, 438)], fill=(128, 108, 88, 210), width=2)
    pd.text((40, 66), "TOP ROW: Shared combat height parity - [VANILLA] real Mega Crit sprites vs [V2] Corsair constructs", fill=(248, 236, 212, 255))

    def load_vanilla_opt(fname: str) -> Image.Image | None:
        vp = VANILLA_DIR / fname
        try:
            if vp.exists():
                im = Image.open(vp).convert("RGBA")
                arr = np.array(im)
                if arr[..., 3].min() > 250:
                    im = cutout_white_clean(vp)
                return trim_pad(im, pad=6)
        except OSError:
            return None
        return None

    v_living = load_vanilla_opt("ref_cat5_construct_living_shield.png")
    v_axe = load_vanilla_opt("ref_cat5_construct_axebot.png")
    v_globe = load_vanilla_opt("ref_cat5_construct_globe_head.png")

    row_items: list[tuple[str, Image.Image | None, int, bool]] = [
        ("[VANILLA]\nliving_shield", v_living, 255, True),
        ("[V2]\nBulwark Bot",        parts["bulwark"], 255, False),
        ("[V2]\nCutlass Bot",        parts["cutlass"], 248, False),
        ("[VANILLA]\naxebot",        v_axe, 252, True),
        ("[V2]\nBosun Bot",          parts["bosun"], 270, False),
        ("[V2]\nGunner Bot",         parts["gunner"], 212, False),
        ("[VANILLA]\nglobe_head",    v_globe, 242, True),
        ("[V2]\nPowderkeg",          parts["powderkeg"], 202, False),
        ("[V2]\nAnchor",             parts["anchor"], 186, False),
    ]
    xs_slots = np.linspace(132, PW - 132, len(row_items))
    for cx, (lbl, im, th, is_van) in zip(xs_slots, row_items):
        cx_i = int(round(cx))
        if is_van:
            pd.rectangle([cx_i - 94, 96, cx_i + 94, 492], fill=(42, 58, 66, 95), outline=(120, 198, 214, 175), width=2)
        if im is not None:
            paste_scaled_bottom_center(par, im, cx_i, 438, target_h=th)
        else:
            pd.text((cx_i - 54, 270), "(unavailable)", fill=(200, 160, 160, 220))
        col_txt = (156, 232, 246, 255) if is_van else (250, 238, 212, 255)
        for li, line in enumerate(lbl.split("\n")):
            pd.text((cx_i - 48, 450 + li * 17), line, fill=col_txt)

    # Bottom half: Side-by-side V1 (rejected comic black outlines) vs V2 (authentic lineless gouache) Ship
    pd.rectangle([24, 532, PW // 2 - 12, PH - 24], fill=(40, 56, 76, 255), outline=(196, 86, 76, 220), width=2)
    pd.rectangle([PW // 2 + 12, 532, PW - 24, PH - 24], fill=(40, 68, 96, 255), outline=(112, 206, 146, 220), width=2)
    if V1_SHIP.exists():
        v1_cut = trim_pad(cutout_white_clean(V1_SHIP, protect_foam_bottom=True), pad=8)
        sc1 = min(870 / v1_cut.width, 345 / v1_cut.height)
        v1_rs = v1_cut.resize((int(v1_cut.width * sc1), int(v1_cut.height * sc1)), Image.Resampling.LANCZOS)
        par.paste(v1_rs, (24 + (PW // 2 - 36 - v1_rs.width) // 2, 578 + (355 - v1_rs.height) // 2), v1_rs)
    pd.text((42, 546), "BEFORE - V1 REJECTED (heavy #141414 black comic marker ink + busy steampunk clutter)", fill=(252, 174, 166, 255))

    sc2 = min(870 / parts["ship"].width, 345 / parts["ship"].height)
    v2_rs = parts["ship"].resize((int(parts["ship"].width * sc2), int(parts["ship"].height * sc2)), Image.Resampling.LANCZOS)
    par.paste(v2_rs, (PW // 2 + 12 + (PW // 2 - 36 - v2_rs.width) // 2, 578 + (355 - v2_rs.height) // 2), v2_rs)
    pd.text((PW // 2 + 30, 546), "AFTER - V2 LINELESS (quiet 2-3 tone Mega Crit gouache planes, ZERO black outlines)", fill=(168, 244, 192, 255))

    par.convert("RGB").save(SRC_OUT / "corsair_v2_vanilla_parity.jpg", quality=93)
    par.convert("RGB").save(BRAIN / "corsair_v2_vanilla_parity.jpg", quality=93)
    print(f"DONE: saved all 4 V2 Corsair Galleon scene, lineup & vanilla parity checks! (vanilla loaded: {[x is not None for x in (v_living, v_axe, v_globe)]})")


if __name__ == "__main__":
    main()
