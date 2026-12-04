"""Extract & place V2 matte-gouache extras (maw_tongue + 3 inner turning pages) into parts/."""
from __future__ import annotations

import json
import shutil
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC_DIR = ROOT / 'source_assets/monsters/greedy_tome'
HERO_PATH = SRC_DIR / 'greedy_tome_hero_rgba.png'
V2_RAW_PATH = SRC_DIR / 'greedy_tome_v2_extras_raw.jpg'
PARTS_DIR = HERE / 'parts'
OUT_DIR = HERE / 'out'
OUT_DIR.mkdir(parents=True, exist_ok=True)


def matte_green_screen(rgb_u8: np.ndarray, lo: float = 20.0, hi: float = 70.0, decon_px: int = 4) -> np.ndarray:
    """Clean #00FF00 chroma-key matting with inward foreground decontamination (zero green fringe)."""
    rgb = rgb_u8.astype(np.float32)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    rb_max = np.maximum(r, b)
    g_dom = g - rb_max

    alpha = np.clip(1.0 - (g_dom - lo) / max(hi - lo, 1.0), 0.0, 1.0)
    alpha[g_dom > hi] = 0.0
    alpha[alpha < 0.05] = 0.0

    # Gentle despill where green slightly dominates
    clean_rgb = rgb.copy()
    spill = g > rb_max
    clean_rgb[spill, 1] = rb_max[spill] * 0.94 + g[spill] * 0.06

    # Propagate deep interior pigment outward across semi-transparent edge pixels
    interior = (alpha > 0.96) & (g_dom < lo * 0.60)
    k3 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3))
    eroded = cv2.erode(interior.astype(np.uint8), k3, iterations=1) > 0
    if eroded.any():
        known = eroded.copy()
        col = clean_rgb.copy()
        for _ in range(decon_px + 3):
            dil = cv2.dilate(known.astype(np.uint8), k3) > 0
            s = cv2.blur(col * known[..., None].astype(np.float32), (3, 3))
            c = cv2.blur(known.astype(np.float32), (3, 3))
            new = dil & (~known)
            if not new.any():
                break
            col[new] = s[new] / np.maximum(c[new, None], 1e-6)
            known = dil
        edge_band = (alpha > 0.0) & (~eroded)
        clean_rgb[edge_band] = col[edge_band]

    out = np.zeros((*rgb_u8.shape[:2], 4), dtype=np.uint8)
    out[..., :3] = np.clip(clean_rgb, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    return out


def alpha_over(dst: np.ndarray, src: np.ndarray) -> np.ndarray:
    sa = src[..., 3:4].astype(np.float32) / 255.0
    da = dst[..., 3:4].astype(np.float32) / 255.0
    out_a = sa + da * (1.0 - sa)
    out_rgb = (
        src[..., :3].astype(np.float32) * sa
        + dst[..., :3].astype(np.float32) * da * (1.0 - sa)
    ) / np.maximum(out_a, 1e-6)
    res = np.zeros_like(dst)
    res[..., :3] = np.clip(out_rgb, 0, 255).astype(np.uint8)
    res[..., 3:4] = np.clip(out_a * 255.0, 0, 255).astype(np.uint8)
    return res


def extract_quadrant_parts(path: Path) -> dict[str, np.ndarray]:
    raw = np.asarray(Image.open(path).convert('RGB'))
    rgba = matte_green_screen(raw)
    fg = (rgba[..., 3] > 28).astype(np.uint8)
    num, labels, stats, cent = cv2.connectedComponentsWithStats(fg, connectivity=8)

    result = {}
    for i in range(1, num):
        area = int(stats[i, cv2.CC_STAT_AREA])
        if area < 5000:
            continue
        x0, y0, w, h = (
            int(stats[i, cv2.CC_STAT_LEFT]),
            int(stats[i, cv2.CC_STAT_TOP]),
            int(stats[i, cv2.CC_STAT_WIDTH]),
            int(stats[i, cv2.CC_STAT_HEIGHT]),
        )
        cx, cy = float(cent[i][0]), float(cent[i][1])
        pad = 4
        rx0, ry0 = max(0, x0 - pad), max(0, y0 - pad)
        rx1, ry1 = min(raw.shape[1], x0 + w + pad), min(raw.shape[0], y0 + h + pad)
        crop = rgba[ry0:ry1, rx0:rx1].copy()
        cc_m = cv2.dilate((labels[ry0:ry1, rx0:rx1] == i).astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
        crop[~cc_m] = 0
        if cy < 512 and cx < 512:
            key = 'maw_tongue'
        elif cy < 512 and cx >= 512:
            key = 'inner_page_1'
        elif cy >= 512 and cx < 512:
            key = 'inner_page_2'
        else:
            key = 'inner_page_3'
        result[key] = crop
        print(f'  v2_extra[{key:13s}]: crop={crop.shape[1]}x{crop.shape[0]} opaque={int((crop[...,3]>20).sum())}')

    assert set(result.keys()) == {'maw_tongue', 'inner_page_1', 'inner_page_2', 'inner_page_3'}, (
        f'Expected 4 V2 extras, got {sorted(result.keys())}'
    )
    return result


def place_and_crop(patch: np.ndarray, target_w: int, anchor_right_x: int, anchor_cy: int,
                   rot_deg: float = 0.0, darken_right_px: int = 0) -> tuple[np.ndarray, dict]:
    """Scale patch to target_w, optionally rotate, place so right-edge sits at anchor_right_x, return tight crop + meta."""
    ph, pw = patch.shape[:2]
    scale = target_w / float(pw)
    nw = max(8, int(round(pw * scale)))
    nh = max(8, int(round(ph * scale)))
    resized = cv2.resize(patch, (nw, nh), interpolation=cv2.INTER_AREA if scale < 1.0 else cv2.INTER_LINEAR)

    # Rotate on padded canvas so nothing clips
    diag = int(math.ceil(math.hypot(nw, nh))) + 12
    buf = np.zeros((diag, diag, 4), dtype=np.uint8)
    ox = (diag - nw) // 2
    oy = (diag - nh) // 2
    buf[oy:oy + nh, ox:ox + nw] = resized
    if abs(rot_deg) > 1e-3:
        M = cv2.getRotationMatrix2D((diag * 0.5, diag * 0.5), rot_deg, 1.0)
        buf = cv2.warpAffine(buf, M, (diag, diag), flags=cv2.INTER_LINEAR,
                             borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    buf[buf[..., 3] < 8] = 0

    ys, xs = np.where(buf[..., 3] > 8)
    y0, y1 = max(0, int(ys.min()) - 2), min(diag, int(ys.max()) + 3)
    x0, x1 = max(0, int(xs.min()) - 2), min(diag, int(xs.max()) + 3)
    crop = buf[y0:y1, x0:x1].copy()

    # Optional subtle dark crease shading + smooth alpha feathering on right binding edge
    # so inner pages & tongue grow seamlessly out of the deep dark gullet with ZERO floating stump!
    if darken_right_px > 0:
        cw = crop.shape[1]
        xs_c = np.arange(cw, dtype=np.float32)
        dist_r = cw - 1 - xs_c
        t_sh = np.clip(dist_r / float(darken_right_px), 0.0, 1.0)
        shade = 0.24 + 0.76 * (t_sh ** 0.72)
        crop[..., :3] = np.clip(crop[..., :3].astype(np.float32) * shade[None, :, None], 0, 255).astype(np.uint8)
        fade_px = max(14.0, darken_right_px * 0.42)
        t_al = np.clip(dist_r / fade_px, 0.0, 1.0)
        a_fade = t_al * t_al * (3.0 - 2.0 * t_al)
        crop[..., 3] = np.clip(crop[..., 3].astype(np.float32) * a_fade[None, :], 0, 255).astype(np.uint8)

    ch, cw = crop.shape[:2]
    meta_x = int(round(anchor_right_x - cw))
    meta_y = int(round(anchor_cy - ch * 0.5))
    return crop, {'x': meta_x, 'y': meta_y, 'w': cw, 'h': ch}


import math  # noqa: E402


def main() -> None:
    artifact_src = Path(r'C:\Users\adner\.gemini\antigravity\brain\72a88296-2a0f-46df-b54d-099dc639d4aa\greedy_tome_v2_extras_green_1795953230465.jpg')
    if artifact_src.is_file() and not V2_RAW_PATH.is_file():
        shutil.copy2(artifact_src, V2_RAW_PATH)
        print(f'Archived source -> {V2_RAW_PATH}')

    extras = extract_quadrant_parts(V2_RAW_PATH)
    meta = json.loads((PARTS_DIR / 'meta.json').read_text('utf-8'))

    # Place each part at exact 1024x1024 hero coordinates aligned DEEP into the right spine crease & gullet
    placements = {
        # Tongue root buried DEEP inside the dark right gullet crease at x=752, y=522, extending leftward to x~302!
        'maw_tongue':   (450, 752, 522,  -5.0, 92),
        # Inner turning pages hinge right inside the REAL right book spine binding crease (~x=772..786)!
        'inner_page_1': (232, 774, 446,  +8.0, 62),
        'inner_page_2': (228, 780, 466,  -5.0, 64),
        'inner_page_3': (222, 786, 480,  +3.0, 64),
    }

    placed_imgs = {}
    for name, (tw, arx, acy, rot, dark_px) in placements.items():
        crop, m = place_and_crop(extras[name], tw, arx, acy, rot_deg=rot, darken_right_px=dark_px)
        Image.fromarray(crop).save(PARTS_DIR / f'{name}.png')
        meta[name] = m
        placed_imgs[name] = (crop, m)
        print(f'  saved parts/{name}.png -> x={m["x"]}, y={m["y"]}, w={m["w"]}, h={m["h"]}')

    (PARTS_DIR / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')

    # Render side-by-side placement audit on top of hero layers (showing tongue over lower_teeth, pages inside spine)
    bg = np.full((1024, 1024, 4), (24, 26, 36, 255), dtype=np.uint8)

    def paste_part(canvas, pname):
        im = np.asarray(Image.open(PARTS_DIR / f'{pname}.png').convert('RGBA'))
        pm = meta[pname]
        x0, y0, w, h = pm['x'], pm['y'], pm['w'], pm['h']
        x1, y1 = min(1024, x0 + w), min(1024, y0 + h)
        sx0, sy0 = max(0, -x0), max(0, -y0)
        dx0, dy0 = max(0, x0), max(0, y0)
        if x1 > dx0 and y1 > dy0:
            roi = canvas[dy0:y1, dx0:x1]
            sub = im[sy0:sy0 + (y1 - dy0), sx0:sx0 + (x1 - dx0)]
            canvas[dy0:y1, dx0:x1] = alpha_over(roi, sub)

    # Panel 1: Inner pages inside open maw
    p1 = bg.copy()
    for p in ('book_spine_back', 'maw_throat', 'lower_jaw_base', 'inner_page_3', 'inner_page_2', 'inner_page_1',
              'lower_teeth', 'ribbon_left', 'ribbon_right', 'upper_teeth', 'upper_jaw_cover', 'clasp_chain'):
        paste_part(p1, p)
    # Panel 2: Living tongue draping over lower_teeth beneath upper_teeth!
    p2 = bg.copy()
    for p in ('book_spine_back', 'maw_throat', 'lower_jaw_base', 'lower_teeth', 'maw_tongue',
              'ribbon_left', 'ribbon_right', 'upper_teeth', 'upper_jaw_cover', 'clasp_chain'):
        paste_part(p2, p)

    comp = np.hstack([
        cv2.resize(p1[..., :3], (512, 512), interpolation=cv2.INTER_AREA),
        cv2.resize(p2[..., :3], (512, 512), interpolation=cv2.INTER_AREA),
    ])
    cv2.putText(comp, '1. inner_page_1/2/3 inside spine', (14, 28), cv2.FONT_HERSHEY_SIMPLEX, 0.72, (245, 232, 188), 2, cv2.LINE_AA)
    cv2.putText(comp, '2. maw_tongue over lower_teeth', (526, 28), cv2.FONT_HERSHEY_SIMPLEX, 0.72, (245, 232, 188), 2, cv2.LINE_AA)
    Image.fromarray(comp).save(OUT_DIR / 'v2_extras_placement.png')
    print(f'Saved placement audit -> {OUT_DIR / "v2_extras_placement.png"}')


if __name__ == '__main__':
    main()
