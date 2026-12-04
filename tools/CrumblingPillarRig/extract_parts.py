"""Extract rigid architectural marble column parts for ThingsCrumblingPillar (残破拱柱) Spine 4.2 rig.

Slices the clean RGBA marble column along its exact painted horizontal drum seams
and true diagonal fault crack, adding dark-marble interior bevel overlap on hidden faces
so fracture, teetering, and leftward toppling show solid architectural stone volume.
"""
from __future__ import annotations

import json
import math
from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC = ROOT / 'source_assets/monsters/crumbling_pillar/crumbling_pillar_clean.png'
PARTS = HERE / 'parts'
PARTS.mkdir(parents=True, exist_ok=True)


def seam_plinth(x: np.ndarray) -> np.ndarray:
    # Slightly curved downward along column cylinder base (~y=948 at edges, 962 center)
    t = np.clip((x - 448.0) / 160.0, -1.0, 1.0)
    return 960.0 - 14.0 * (t * t)


def seam_low(x: np.ndarray) -> np.ndarray:
    # Lower horizontal drum seam (~y=680 at edges, 692 center)
    t = np.clip((x - 448.0) / 155.0, -1.0, 1.0)
    return 691.0 - 11.0 * (t * t)


def seam_high(x: np.ndarray) -> np.ndarray:
    # Upper horizontal drum seam (~y=383 at edges, 376 center)
    t = np.clip((x - 448.0) / 155.0, -1.0, 1.0)
    return 376.0 + 9.0 * (t * t)


# Exact diagonal fault crack polyline traced from crumbling_pillar_grid.jpg (bottom-left -> top-right)
FAULT_PTS = [
    (260.0, 792.0),
    (315.0, 725.0),
    (358.0, 678.0),
    (404.0, 616.0),
    (458.0, 558.0),
    (494.0, 492.0),
    (544.0, 414.0),
    (594.0, 334.0),
    (650.0, 260.0),
]


def fault_y_at_x(x: np.ndarray) -> np.ndarray:
    xs = np.array([p[0] for p in FAULT_PTS], dtype=np.float32)
    ys = np.array([p[1] for p in FAULT_PTS], dtype=np.float32)
    return np.interp(x, xs, ys)


def save_part(name: str, rgba: np.ndarray, meta: dict, pad: int = 4) -> None:
    al = rgba[..., 3]
    ys, xs = np.where(al > 4)
    assert len(xs) > 0, f'Empty part: {name}'
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(rgba.shape[1], int(xs.max()) + 1 + pad)
    y1 = min(rgba.shape[0], int(ys.max()) + 1 + pad)
    crop = rgba[y0:y1, x0:x1]
    Image.fromarray(crop, 'RGBA').save(PARTS / f'{name}.png')
    meta[name] = {'x': x0, 'y': y0, 'w': int(x1 - x0), 'h': int(y1 - y0)}


def add_stone_cap(canvas: np.ndarray, mask_base: np.ndarray, dy_shift: int, tint=(122, 120, 114)) -> np.ndarray:
    """Paint a subtle recessed stone thickness cap behind a horizontal cut seam so tilting reveals solid stone."""
    out = canvas.copy()
    h, w = mask_base.shape
    cap = np.zeros_like(out)
    # Shift base pixels vertically into the hidden overlap zone
    if dy_shift < 0:
        s = -dy_shift
        cap[:h - s] = out[s:]
    elif dy_shift > 0:
        s = dy_shift
        cap[s:] = out[:h - s]
    # Darken slightly toward interior fractured marble tone
    m = (cap[..., 3] > 20) & (out[..., 3] < 20)
    if m.any():
        rgb = cap[m, :3].astype(np.float32)
        t = np.array(tint, dtype=np.float32)
        out[m, :3] = np.clip(rgb * 0.62 + t * 0.38, 0, 255).astype(np.uint8)
        out[m, 3] = cap[m, 3]
    return out


def make_rubble(src: np.ndarray, cx: int, cy: int, rx: int, ry: int, seed: int) -> np.ndarray:
    """Create a solid chipped marble chunk sampled directly from the pillar's real marble pixels."""
    rng = np.random.default_rng(seed)
    h, w = src.shape[:2]
    out = np.zeros((h, w, 4), dtype=np.uint8)
    # Sample a clean marble patch from lower-middle drum (x=360..520, y=730..890)
    patch = src[750:870, 380:500].copy()
    # Resize patch to cover chunk
    ph, pw = max(24, ry * 2 + 12), max(24, rx * 2 + 12)
    patch_rs = cv2.resize(patch, (pw, ph), interpolation=cv2.INTER_AREA)

    # Angular chipped polygon mask
    n_verts = 7
    pts = []
    for i in range(n_verts):
        ang = (i / n_verts) * 2.0 * math.pi + rng.uniform(-0.18, 0.18)
        rad = rng.uniform(0.72, 1.05)
        px = int(round(pw * 0.5 + math.cos(ang) * rx * rad))
        py = int(round(ph * 0.5 + math.sin(ang) * ry * rad))
        pts.append((px, py))
    mask_im = Image.new('L', (pw, ph), 0)
    d = ImageDraw.Draw(mask_im)
    d.polygon(pts, fill=255)
    m = np.array(mask_im)

    # Subtle darker local-color rim bevel
    eroded = cv2.erode(m, np.ones((5, 5), np.uint8))
    rim = (m > 0) & (eroded == 0)
    chunk = patch_rs.copy()
    chunk[rim, :3] = (chunk[rim, :3].astype(np.float32) * 0.58).astype(np.uint8)
    chunk[..., 3] = m

    x0 = max(0, cx - pw // 2)
    y0 = max(0, cy - ph // 2)
    x1 = min(w, x0 + pw)
    y1 = min(h, y0 + ph)
    out[y0:y1, x0:x1] = chunk[:y1 - y0, :x1 - x0]
    return out


def make_dust_puff(w: int, h: int, cx: int, cy: int, rx: int, ry: int) -> np.ndarray:
    """Soft chalky marble dust cloud matching Act 3 matte stone atmosphere."""
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    blobs = [
        (0.0, 0.0, 1.00, 0.85, (214, 210, 202, 165)),
        (-0.42, 0.14, 0.65, 0.60, (196, 194, 188, 150)),
        (0.45, 0.10, 0.68, 0.58, (206, 204, 198, 150)),
        (-0.14, -0.32, 0.58, 0.52, (226, 222, 214, 145)),
        (0.24, -0.26, 0.52, 0.48, (220, 216, 208, 135)),
    ]
    for ox, oy, sx, sy, col in blobs:
        bx = cx + ox * rx
        by = cy + oy * ry
        brx = rx * sx
        bry = ry * sy
        d.ellipse((bx - brx, by - bry, bx + brx, by + bry), fill=col)
    im = im.filter(ImageFilter.GaussianBlur(radius=14))
    return np.array(im)


def main() -> None:
    src = np.array(Image.open(SRC).convert('RGBA'))
    h, w = src.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    alpha_ok = src[..., 3] > 6

    y_plinth = seam_plinth(xx)
    y_low = seam_low(xx)
    y_high = seam_high(xx)
    y_fault = fault_y_at_x(xx)

    # 1. Base plinth (bottom stepped square marble plinth + torus base)
    m_base = alpha_ok & (yy >= y_plinth - 4.0)
    base_arr = np.zeros_like(src)
    base_arr[m_base] = src[m_base]
    base_arr = add_stone_cap(base_arr, m_base, dy_shift=-14, tint=(118, 116, 110))

    # 2. Lower fluted drum (between plinth seam and horizontal low seam)
    m_low = alpha_ok & (yy >= y_low - 3.0) & (yy < y_plinth + 4.0)
    low_arr = np.zeros_like(src)
    low_arr[m_low] = src[m_low]
    low_arr = add_stone_cap(low_arr, m_low, dy_shift=-14, tint=(110, 108, 104))

    # 3. Middle drum split cleanly along the diagonal fault crack!
    #    - drum_mid_lower: BELOW-RIGHT of diagonal fault crack (stays anchored above drum_low)
    #    - drum_mid_upper: ABOVE-LEFT of diagonal fault crack (slides down-left & leans with top capital!)
    m_mid = alpha_ok & (yy >= y_high - 3.0) & (yy < y_low + 4.0)
    # Small 3px overlap along the fault line so zero 1px seam gap appears at rest
    m_mid_lower = m_mid & (yy >= y_fault - 2.0)
    m_mid_upper = m_mid & (yy <= y_fault + 2.5)

    mid_low_arr = np.zeros_like(src)
    mid_low_arr[m_mid_lower] = src[m_mid_lower]
    mid_low_arr = add_stone_cap(mid_low_arr, m_mid_lower, dy_shift=-10, tint=(96, 94, 90))

    mid_up_arr = np.zeros_like(src)
    mid_up_arr[m_mid_upper] = src[m_mid_upper]
    mid_up_arr = add_stone_cap(mid_up_arr, m_mid_upper, dy_shift=10, tint=(104, 100, 96))

    # 4. Upper fluted drum + carved Ionic volute capital
    # Note: the diagonal fault tip reaches up to ~(594, 334), just above y_high=383 on the right edge;
    # keep the entire upper drum + capital together on drum_top_capital above y_high so the Ionic capital
    # cleanly shifts/detaches as one bold classical marble block!
    m_top = alpha_ok & (yy < y_high + 4.0)
    top_arr = np.zeros_like(src)
    top_arr[m_top] = src[m_top]
    top_arr = add_stone_cap(top_arr, m_top, dy_shift=12, tint=(112, 110, 106))

    # 5. Additive warning amber-orange glow painted strictly inside the middle drum diagonal fault!
    glow_im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow_im)
    crack_seg = [(364, 672), (404, 616), (458, 558), (494, 492), (538, 422), (562, 392)]
    gd.line(crack_seg, fill=(255, 115, 28, 195), width=22, joint='curve')
    glow_soft = glow_im.filter(ImageFilter.GaussianBlur(radius=12))
    gd_core = ImageDraw.Draw(glow_soft)
    gd_core.line(crack_seg, fill=(255, 215, 105, 235), width=7, joint='curve')
    crack_glow = np.array(glow_soft.filter(ImageFilter.GaussianBlur(radius=2.2)))

    # 6. Grounded contact shadow ellipse under plinth
    sh_im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sh_im)
    sd.ellipse((150, 1085, 750, 1185), fill=(18, 20, 26, 155))
    sh_im = sh_im.filter(ImageFilter.GaussianBlur(radius=16))
    shadow_arr = np.array(sh_im)

    # 7. Solid marble rubble chunks + chalky dust puffs (hidden at rest, burst during fracture/teeter/collapse)
    rubble_a = make_rubble(src, 440, 560, 26, 22, seed=101)
    rubble_b = make_rubble(src, 490, 470, 22, 18, seed=202)
    rubble_c = make_rubble(src, 395, 620, 18, 15, seed=303)
    dust_1 = make_dust_puff(w, h, 430, 590, 92, 62)
    dust_2 = make_dust_puff(w, h, 460, 1060, 128, 68)

    meta = {}
    save_part('ground_shadow', shadow_arr, meta)
    save_part('base_plinth', base_arr, meta)
    save_part('drum_low', low_arr, meta)
    save_part('drum_mid_lower', mid_low_arr, meta)
    save_part('drum_mid_upper', mid_up_arr, meta)
    save_part('drum_top_capital', top_arr, meta)
    save_part('crack_glow', crack_glow, meta)
    save_part('rubble_a', rubble_a, meta)
    save_part('rubble_b', rubble_b, meta)
    save_part('rubble_c', rubble_c, meta)
    save_part('dust_puff_1', dust_1, meta)
    save_part('dust_puff_2', dust_2, meta)

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Extracted {len(meta)} crumbling_pillar parts -> {PARTS}')


if __name__ == '__main__':
    main()
