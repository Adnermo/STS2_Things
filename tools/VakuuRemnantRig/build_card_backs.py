"""Extract clean #00FF00 matte-gouache Vakuu Card Back and warp/align exact 1:1
reverse-side attachments (card_red_back.png, card_blue_back.png, card_purple_back.png)
matching each hero card's exact canvas footprint and tilt angle for 0-inversion 3D card flips.
"""
from __future__ import annotations

import json
import math
import shutil
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC_DIR = ROOT / 'source_assets/monsters/vakuu_remnant'
PARTS_DIR = HERE / 'parts'
ART_SRC = Path(r'C:\Users\adner\.gemini\antigravity\brain\72a88296-2a0f-46df-b54d-099dc639d4aa\vakuu_card_back_green_1795950006217.jpg')
ARCHIVED_SRC = SRC_DIR / 'vakuu_card_back_green.jpg'

SRC_DIR.mkdir(parents=True, exist_ok=True)
if ART_SRC.exists():
    shutil.copy2(ART_SRC, ARCHIVED_SRC)


def matte_green_screen(rgb_u8: np.ndarray, lo: float = 22.0, hi: float = 72.0, decon_px: int = 4) -> np.ndarray:
    rgb = rgb_u8.astype(np.float32)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    rb_max = np.maximum(r, b)
    g_dom = g - rb_max

    alpha = np.clip(1.0 - (g_dom - lo) / max(hi - lo, 1.0), 0.0, 1.0)
    alpha[g_dom > hi] = 0.0
    alpha[alpha < 0.05] = 0.0

    # Keep only largest connected component (the card back itself)
    num, labels, stats, _ = cv2.connectedComponentsWithStats((alpha > 0.1).astype(np.uint8), connectivity=8)
    if num > 1:
        best = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
        alpha[labels != best] = 0.0

    # Despill & inward color decontamination
    clean_rgb = rgb.copy()
    spill = g > rb_max
    clean_rgb[spill, 1] = rb_max[spill] * 0.96 + g[spill] * 0.04

    interior = (alpha > 0.96) & (g_dom < lo * 0.6)
    k3 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3))
    eroded = cv2.erode(interior.astype(np.uint8), k3, iterations=1) > 0
    if eroded.any():
        known = eroded.copy()
        col = clean_rgb.copy()
        for _ in range(decon_px + 2):
            dil = cv2.dilate(known.astype(np.uint8), k3, iterations=1) > 0
            ring = dil & (~known)
            if not ring.any():
                break
            num_sum = cv2.blur(col * known[..., None].astype(np.float32), (3, 3))
            den_sum = cv2.blur(known.astype(np.float32), (3, 3))
            valid = ring & (den_sum > 1e-5)
            col[valid] = num_sum[valid] / den_sum[valid, None]
            known = known | valid
        edge = (alpha > 0.0) & (~eroded)
        clean_rgb[edge] = col[edge]

    # Slightly erode 1px outer fringe for razor-clean contour against dark scenes
    a_u8 = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    out = np.zeros((*rgb_u8.shape[:2], 4), dtype=np.uint8)
    out[..., :3] = np.clip(clean_rgb, 0, 255).astype(np.uint8)
    out[..., 3] = a_u8
    return out


def measure_card_rect(rgba: np.ndarray):
    """Measure exact oriented rectangle (center, angle_deg_ccw_img, width, height) of card body."""
    mask = (rgba[..., 3] > 128).astype(np.uint8)
    ys, xs = np.where(mask > 0)
    cx, cy = float(xs.mean()), float(ys.mean())
    pts = np.stack([xs - cx, ys - cy], axis=1).astype(np.float64)
    cov = np.cov(pts.T)
    vals, vecs = np.linalg.eigh(cov)
    maj = vecs[:, int(np.argmax(vals))]
    if maj[1] > 0:
        maj = -maj  # point up (toward smaller y)
    minor = np.array([-maj[1], maj[0]])  # right-hand perpendicular
    if minor[0] < 0:
        minor = -minor
    proj_h = pts @ maj
    proj_w = pts @ minor
    # Use 99.2% quantiles so protruding top-left energy gem doesn't bloat card body width/height!
    h_lo, h_hi = np.percentile(proj_h, [0.5, 99.5])
    w_lo, w_hi = np.percentile(proj_w, [1.5, 98.8])
    c_adj = np.array([cx, cy]) + maj * (0.5 * (h_lo + h_hi)) + minor * (0.5 * (w_lo + w_hi))
    w_card = float(w_hi - w_lo)
    h_card = float(h_hi - h_lo)
    # Match exact card body width without protruding top-left gem (~0.98x)
    w_card *= 0.98
    return c_adj, maj, minor, w_card, h_card


def main():
    raw = np.asarray(Image.open(ARCHIVED_SRC).convert('RGB'))
    matted = matte_green_screen(raw)
    ys, xs = np.where(matted[..., 3] > 20)
    crop = matted[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    Image.fromarray(crop, 'RGBA').save(PARTS_DIR / 'card_back_upright.png', optimize=True)

    bh, bw = crop.shape[:2]
    src_quad = np.array([[0, 0], [bw - 1, 0], [bw - 1, bh - 1], [0, bh - 1]], dtype=np.float32)

    meta = json.loads((PARTS_DIR / 'meta.json').read_text('utf-8'))
    preview_panels = []

    for cname in ('card_red', 'card_blue', 'card_purple'):
        front = np.asarray(Image.open(PARTS_DIR / f'{cname}.png').convert('RGBA'))
        fh, fw = front.shape[:2]
        c_adj, maj, minor, w_card, h_card = measure_card_rect(front)
        hw, hh = w_card * 0.5, h_card * 0.5
        # Corners in image coords: TL, TR, BR, BL
        dst_quad = np.array([
            c_adj + maj * hh - minor * hw,
            c_adj + maj * hh + minor * hw,
            c_adj - maj * hh + minor * hw,
            c_adj - maj * hh - minor * hw,
        ], dtype=np.float32)
        M = cv2.getPerspectiveTransform(src_quad, dst_quad)
        warped = cv2.warpPerspective(
            crop, M, (fw, fh),
            flags=cv2.INTER_AREA,
            borderMode=cv2.BORDER_CONSTANT,
            borderValue=(0, 0, 0, 0),
        )
        out_name = f'{cname}_back'
        Image.fromarray(warped, 'RGBA').save(PARTS_DIR / f'{out_name}.png', optimize=True)
        meta[out_name] = dict(meta[cname])

        # Side-by-side preview on dark slate
        bg = np.full((fh, fw * 2 + 12, 3), (24, 26, 36), dtype=np.uint8)
        for idx, arr in enumerate((front, warped)):
            x0 = idx * (fw + 12)
            a = arr[..., 3:4].astype(np.float32) / 255.0
            bg[:, x0:x0 + fw] = np.clip(arr[..., :3] * a + bg[:, x0:x0 + fw] * (1 - a), 0, 255).astype(np.uint8)
        preview_panels.append(Image.fromarray(bg))
        print(f'Built {out_name}.png ({fw}x{fh}), card_size=({w_card:.1f}x{h_card:.1f})')

    (PARTS_DIR / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')

    # Save verification contact sheet
    max_h = max(p.height for p in preview_panels)
    tot_w = sum(p.width for p in preview_panels) + 24 * (len(preview_panels) + 1)
    sheet = Image.new('RGB', (tot_w, max_h + 32), (16, 17, 24))
    x = 24
    for p in preview_panels:
        sheet.paste(p, (x, (max_h - p.height) // 2 + 16))
        x += p.width + 24
    out_sheet = HERE / 'out/card_backs_verify.png'
    out_sheet.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out_sheet)
    print(f'Saved {out_sheet}')


if __name__ == '__main__':
    main()
