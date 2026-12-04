"""Modular Multi-Tier Part Decomposition & Act 3 Frost VFX Extraction for ThingsMoonTotem V2 (月之图腾).

Uses 100% real hand-painted Act 3 lineless matte-gouache artwork:
  - `tools/MoonTotemRig/source/moon_totem_hero_rgba.png` (1024x1024 RGBA, cleanly separated floating components)
  - `tools/MoonTotemRig/source/act3_vfx_v2_rgba.png`     (1024x1024 RGBA, bottom-left Lunar Wave + bottom-right Ice Shards)

Archives clean source sheets to `source_assets/monsters/moon_totem/` and writes all 14 modular RGBA parts
into `tools/MoonTotemRig/parts/` + `out/parts_audit.png`.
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
SRC_DIR = HERE / 'source'
ARCHIVE_DIR = ROOT / 'source_assets/monsters/moon_totem'
HERO_PATH = SRC_DIR / 'moon_totem_hero_rgba.png'
VFX_PATH = SRC_DIR / 'act3_vfx_v2_rgba.png'

PARTS_DIR = HERE / 'parts'
OUT_DIR = HERE / 'out'

ORIGIN_X, ORIGIN_Y = 512, 1056

for d in (ARCHIVE_DIR, PARTS_DIR, OUT_DIR):
    d.mkdir(parents=True, exist_ok=True)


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


def crop_tight(rgba: np.ndarray, pad: int = 4, alpha_thr: int = 6) -> tuple[np.ndarray, int, int]:
    ys, xs = np.where(rgba[..., 3] > alpha_thr)
    assert len(xs) > 0, 'Empty RGBA crop!'
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(rgba.shape[1], int(xs.max()) + pad + 1)
    y1 = min(rgba.shape[0], int(ys.max()) + pad + 1)
    return rgba[y0:y1, x0:x1].copy(), x0, y0


def save_part(name: str, rgba: np.ndarray, x: int, y: int) -> dict:
    Image.fromarray(rgba).save(PARTS_DIR / f'{name}.png', optimize=True)
    return {'x': int(x), 'y': int(y), 'w': int(rgba.shape[1]), 'h': int(rgba.shape[0])}


def rotate_scale_rgba(rgba: np.ndarray, angle_deg: float, scale: float) -> np.ndarray:
    """Premultiplied high-quality rotation + scale with clean zero-fringe edges."""
    h, w = rgba.shape[:2]
    # Pad generously so rotation never clips corners
    diag = int(math.ceil(math.hypot(w, h))) + 24
    pad_x = (diag - w) // 2
    pad_y = (diag - h) // 2
    canvas = np.zeros((diag, diag, 4), dtype=np.float32)
    canvas[pad_y:pad_y + h, pad_x:pad_x + w] = rgba.astype(np.float32)
    a0 = canvas[..., 3:4] / 255.0
    canvas[..., :3] *= a0

    M = cv2.getRotationMatrix2D((diag * 0.5, diag * 0.5), angle_deg, scale)
    interp = cv2.INTER_AREA if scale < 0.92 else cv2.INTER_CUBIC
    warped = cv2.warpAffine(
        canvas, M, (diag, diag),
        flags=interp,
        borderMode=cv2.BORDER_CONSTANT,
        borderValue=(0, 0, 0, 0),
    )
    wa = np.clip(warped[..., 3:4], 0.0, 255.0)
    wrgb = np.where(wa > 1.5, warped[..., :3] / np.maximum(wa / 255.0, 1e-4), 0.0)
    out = np.zeros((diag, diag, 4), dtype=np.uint8)
    out[..., :3] = np.clip(wrgb, 0, 255).astype(np.uint8)
    out[..., 3:4] = np.clip(wa, 0, 255).astype(np.uint8)
    out[out[..., 3] < 6] = 0
    cropped, _, _ = crop_tight(out, pad=6)
    return cropped


def make_ground_shadow(w: int = 324, h: int = 66) -> np.ndarray:
    """Soft translucent cool slate-indigo hovering floor shadow."""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx - (w - 1) * 0.5) / (w * 0.46)
    ny = (yy - (h - 1) * 0.5) / (h * 0.44)
    r2 = nx * nx + ny * ny
    r = np.sqrt(r2)
    win = np.clip(1.0 - np.maximum(0.0, (r - 0.70) / 0.28), 0.0, 1.0) ** 2
    alpha = 0.50 * np.exp(-2.10 * r2) * win
    out = np.zeros((h, w, 4), dtype=np.uint8)
    out[..., 0] = 16
    out[..., 1] = 22
    out[..., 2] = 34
    out[..., 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    out[out[..., 3] < 3] = 0
    return out


def make_eye_lunar_glow(hero: np.ndarray, mask_meta: dict, mask_crop: np.ndarray) -> np.ndarray:
    """Additive cool glacial-cyan eye glow sampled ONLY from the real cyan eye slits of horned_mask.

    Output matches horned_mask's exact crop bbox for 1:1 GLOW_OF registration.
    """
    mx, my, mw, mh = mask_meta['x'], mask_meta['y'], mask_meta['w'], mask_meta['h']
    H, W = hero.shape[:2]

    # Strict eye socket band in full flipped left-facing hero coordinates
    # (excludes pale forehead brow ridge and lower socket rim at y=334..342)
    x0_b, x1_b = 418, 532
    y0_b, y1_b = 300, 326
    band = hero[y0_b:y1_b, x0_b:x1_b]
    r = band[..., 0].astype(np.float32)
    g = band[..., 1].astype(np.float32)
    b = band[..., 2].astype(np.float32)
    a = band[..., 3].astype(np.float32)

    cyan_excess = (g - r) * 0.65 + (b - r) * 0.35
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    cand = (a > 128) & (cyan_excess > 26.0) & (lum > 145.0)

    num, labels, stats, _ = cv2.connectedComponentsWithStats(cand.astype(np.uint8), connectivity=8)
    eye_full = np.zeros((H, W), dtype=np.float32)
    kept_eyes = 0
    for i in range(1, num):
        area = int(stats[i, cv2.CC_STAT_AREA])
        if area >= 40:
            eye_full[y0_b:y1_b, x0_b:x1_b] = np.maximum(
                eye_full[y0_b:y1_b, x0_b:x1_b],
                (labels == i).astype(np.float32),
            )
            kept_eyes += 1
    assert kept_eyes == 2, f'Expected exactly 2 glowing cyan eye slits, found {kept_eyes}!'

    # Crop eye seed into horned_mask's exact local bbox
    eye_loc = eye_full[my:my + mh, mx:mx + mw]
    mask_alpha = cv2.GaussianBlur(mask_crop[..., 3].astype(np.float32) / 255.0, (0, 0), 1.5)

    # Crisp luminous eye core + tight glacial slit halo + subtle outer frost shimmer
    core = cv2.GaussianBlur(eye_loc, (0, 0), 1.6)
    mid = cv2.GaussianBlur(eye_loc, (0, 0), 5.2)
    outer = cv2.GaussianBlur(eye_loc, (0, 0), 13.0)

    # Normalize each bloom kernel cleanly
    core = core / max(float(core.max()), 1e-6)
    mid = mid / max(float(mid.max()), 1e-6)
    outer = outer / max(float(outer.max()), 1e-6)

    intensity = np.clip(0.95 * core + 0.62 * mid + 0.28 * outer, 0.0, 1.0) * mask_alpha
    hot = np.clip((core - 0.15) / 0.85, 0.0, 1.0)

    out = np.zeros((mh, mw, 4), dtype=np.uint8)
    out[..., 0] = np.clip(110.0 + 135.0 * hot, 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(226.0 + 29.0 * hot, 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(248.0 + 7.0 * hot, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(intensity * 255.0, 0, 255).astype(np.uint8)
    out[out[..., 3] < 3] = 0
    print(f'  eye_lunar_glow: kept_eyes={kept_eyes}, glow_px={int((out[..., 3] > 12).sum())}')
    return out


def make_moon_orb_glow(orb_crop: np.ndarray, size: int = 320) -> np.ndarray:
    """Soft circular frost-cyan lunar corona halo placed BEHIND moon_orb (additive, zero box edge!)."""
    # Sample authentic pale frost-cyan tint directly from bright pixels of moon_orb
    a_orb = orb_crop[..., 3]
    lum_orb = 0.3 * orb_crop[..., 0] + 0.59 * orb_crop[..., 1] + 0.11 * orb_crop[..., 2]
    bright = (a_orb > 220) & (lum_orb > 200)
    if bright.any():
        mr = float(orb_crop[bright, 0].mean())
        mg = float(orb_crop[bright, 1].mean())
        mb = float(orb_crop[bright, 2].mean())
    else:
        mr, mg, mb = 212.0, 238.0, 238.0

    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    c = (size - 1) * 0.5
    r = np.sqrt((xx - c) ** 2 + (yy - c) ** 2) / (size * 0.48)

    # Smooth cosine-windowed falloff hitting exact 0 before r=0.94 (zero square edge!)
    win = np.clip(1.0 - np.maximum(0.0, (r - 0.50) / 0.42), 0.0, 1.0)
    win = win * win * (3.0 - 2.0 * win)

    # Refined Act 3 backlit lunar eclipse corona: luminous soft rim right outside the moon sphere + cool glacial mist
    core = 0.62 * np.exp(-3.6 * r * r)
    corona_ring = 0.36 * np.exp(-((r - 0.42) / 0.16) ** 2)
    outer_mist = 0.36 * np.exp(-1.85 * r * r)
    g = np.clip((core + corona_ring + outer_mist) * win, 0.0, 1.0)

    hot = np.clip((core - 0.16) / 0.62, 0.0, 1.0)
    # Harmonize with moon_orb's real chalky frost-cyan palette while staying crisp glacial blue outward
    out = np.zeros((size, size, 4), dtype=np.uint8)
    out[..., 0] = np.clip(74.0 + (mr + 18.0 - 74.0) * hot, 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(198.0 + (min(255.0, mg + 12.0) - 198.0) * hot, 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(236.0 + (255.0 - 236.0) * hot, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(g * 255.0, 0, 255).astype(np.uint8)
    out[out[..., 3] < 3] = 0
    return out


def extract_v2_vfx(vfx_rgba: np.ndarray) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    """Extract bottom-left Lunar Frost Crescent Wave and bottom-right Matte Ice Shard Bursts from act3_vfx_v2_rgba.png."""
    H, W = vfx_rgba.shape[:2]
    k3 = np.ones((3, 3), np.uint8)

    # 1. Bottom-left quadrant (x < 500, y > 500): already left-sweeping lineless painterly crescent wave!
    bl = vfx_rgba[500:H, 0:500].copy()
    wn, wlabels, wstats, _ = cv2.connectedComponentsWithStats((bl[..., 3] > 16).astype(np.uint8), connectivity=8)
    w_mask = np.zeros(bl.shape[:2], dtype=bool)
    for i in range(1, wn):
        if int(wstats[i, cv2.CC_STAT_AREA]) >= 40:
            w_mask |= (wlabels == i)
    w_mask = cv2.dilate(w_mask.astype(np.uint8), k3) > 0
    bl[~w_mask] = 0
    lunar_wave, _, _ = crop_tight(bl, pad=6)
    print(f'  vfx[lunar_wave]: {lunar_wave.shape[1]}x{lunar_wave.shape[0]} (native 1:1 leftward crescent!)')

    # 2. Bottom-right quadrant (x > 540, y > 530): 5 flat-faceted matte pale-ice crystals fanning radially!
    br = vfx_rgba[530:H, 540:W].copy()
    sn, slabels, sstats, scent = cv2.connectedComponentsWithStats((br[..., 3] > 16).astype(np.uint8), connectivity=8)
    crystals = []
    for i in range(1, sn):
        area = int(sstats[i, cv2.CC_STAT_AREA])
        if area >= 2000:
            crystals.append((float(scent[i][0]), i, area))
    crystals.sort(key=lambda item: item[0])
    assert len(crystals) == 5, f'Expected 5 ice crystals in bottom-right quadrant, found {len(crystals)}!'

    # Build left 3-crystal fan (crystals 0, 1, 2) angled outward-left, and right 3-crystal fan (crystals 2, 3, 4) angled outward-right!
    left_mask = np.zeros(br.shape[:2], dtype=bool)
    right_mask = np.zeros(br.shape[:2], dtype=bool)
    for idx in (0, 1, 2):
        left_mask |= (slabels == crystals[idx][1])
    for idx in (2, 3, 4):
        right_mask |= (slabels == crystals[idx][1])

    # Clean non-overlapping 1px AA dilation per fan
    other_r = np.zeros(br.shape[:2], dtype=bool)
    for idx in (3, 4):
        other_r |= (slabels == crystals[idx][1])
    other_l = np.zeros(br.shape[:2], dtype=bool)
    for idx in (0, 1):
        other_l |= (slabels == crystals[idx][1])

    sh_l_raw = np.zeros_like(br)
    m_l = (cv2.dilate(left_mask.astype(np.uint8), k3) > 0) & (~other_r)
    sh_l_raw[m_l] = br[m_l]
    sh_l_crop, _, _ = crop_tight(sh_l_raw, pad=6)
    ice_shards_l = rotate_scale_rgba(sh_l_crop, angle_deg=+26.0, scale=0.68)

    sh_r_raw = np.zeros_like(br)
    m_r = (cv2.dilate(right_mask.astype(np.uint8), k3) > 0) & (~other_l)
    sh_r_raw[m_r] = br[m_r]
    sh_r_crop, _, _ = crop_tight(sh_r_raw, pad=6)
    ice_shards_r = rotate_scale_rgba(sh_r_crop, angle_deg=-26.0, scale=0.68)

    print(
        f'  vfx[ice_shards_l]: {ice_shards_l.shape[1]}x{ice_shards_l.shape[0]}, '
        f'vfx[ice_shards_r]: {ice_shards_r.shape[1]}x{ice_shards_r.shape[0]}'
    )
    return lunar_wave, ice_shards_l, ice_shards_r


def main() -> None:
    assert HERO_PATH.exists(), f'Missing {HERO_PATH}'
    assert VFX_PATH.exists(), f'Missing {VFX_PATH}'

    # Clean old stale part files (e.g., V1 pillar_body.png) so parts/ stays spotless
    for old_png in PARTS_DIR.glob('*.png'):
        old_png.unlink()

    # Archive clean V2 source sheets under source_assets/monsters/moon_totem/
    shutil.copy2(HERO_PATH, ARCHIVE_DIR / 'moon_totem_hero_rgba.png')
    shutil.copy2(VFX_PATH, ARCHIVE_DIR / 'act3_vfx_v2_rgba.png')

    hero = np.asarray(Image.open(HERO_PATH).convert('RGBA'))
    vfx = np.asarray(Image.open(VFX_PATH).convert('RGBA'))
    H, W = hero.shape[:2]

    # 1. Clean connected-component decomposition of all 8 natural floating hero components!
    opaque = hero[..., 3] > 18
    num, labels, stats, centroids = cv2.connectedComponentsWithStats(opaque.astype(np.uint8), connectivity=8)

    body_order = [
        'keystone_ice', 'pillar_mid', 'horned_mask', 'moon_orb',
        'shards_left', 'shards_right', 'wing_left', 'wing_right',
    ]
    masks = {k: np.zeros((H, W), dtype=bool) for k in body_order}

    for i in range(1, num):
        x, y, w, h, area = stats[i]
        cx, cy = centroids[i]
        if area < 15:
            continue
        comp = labels == i
        if area > 40000 and cy < 425:
            masks['horned_mask'] |= comp
        elif area > 40000 and 425 <= cy <= 785:
            masks['pillar_mid'] |= comp
        elif area > 18000 and cy > 780:
            masks['keystone_ice'] |= comp
        elif 8000 <= area <= 22000 and 430 <= cx <= 610 and cy < 240:
            masks['moon_orb'] |= comp
        elif area > 8000 and cx < 390:
            masks['wing_left'] |= comp
        elif area > 8000 and cx > 630:
            masks['wing_right'] |= comp
        elif cx < 300:
            masks['shards_left'] |= comp
        elif cx > 750:
            masks['shards_right'] |= comp
        else:
            raise AssertionError(f'Unclassified hero CC#{i}: bbox=({x},{y},{w},{h}) area={area} c=({cx:.1f},{cy:.1f})')

    k3 = np.ones((3, 3), np.uint8)
    meta = {}
    crops = {}
    recon = np.zeros((H, W, 4), dtype=np.uint8)
    for name in body_order:
        m = masks[name]
        assert m.any(), f'Empty component mask for {name}!'
        other = np.zeros((H, W), dtype=bool)
        for o in body_order:
            if o != name:
                other |= masks[o]
        m_aa = (cv2.dilate(m.astype(np.uint8), k3) > 0) & (~other)
        layer = np.zeros_like(hero)
        layer[m_aa] = hero[m_aa]
        crop, x0, y0 = crop_tight(layer, pad=4)
        crops[name] = crop
        meta[name] = save_part(name, crop, x0, y0)
        recon[y0:y0 + crop.shape[0], x0:x0 + crop.shape[1]] = alpha_over(
            recon[y0:y0 + crop.shape[0], x0:x0 + crop.shape[1]], crop
        )

    miss = (hero[..., 3] > 32) & (recon[..., 3] < 20)
    print(f'Hero reconstruction audit: missed_px={int(miss.sum())}')
    assert int(miss.sum()) == 0, f'Missed {int(miss.sum())} hero pixels!'

    # 2. Additive eye_lunar_glow (exact same bbox as horned_mask for 1:1 GLOW_OF registration!)
    eye_glow = make_eye_lunar_glow(hero, meta['horned_mask'], crops['horned_mask'])
    hm = meta['horned_mask']
    meta['eye_lunar_glow'] = save_part('eye_lunar_glow', eye_glow, hm['x'], hm['y'])

    # 3. Additive moon_orb_glow (soft 320x320 circular lunar corona centered cleanly BEHIND moon_orb!)
    om = meta['moon_orb']
    orb_cx = int(round(om['x'] + om['w'] * 0.5))
    orb_cy = int(round(om['y'] + om['h'] * 0.5))
    orb_glow = make_moon_orb_glow(crops['moon_orb'], size=320)
    meta['moon_orb_glow'] = save_part(
        'moon_orb_glow', orb_glow,
        orb_cx - orb_glow.shape[1] // 2,
        orb_cy - orb_glow.shape[0] // 2,
    )

    # 4. Ground shadow anchored at floor ORIGIN=(512, 1056)
    sh_img = make_ground_shadow(324, 66)
    meta['ground_shadow'] = save_part(
        'ground_shadow', sh_img,
        ORIGIN_X - sh_img.shape[1] // 2,
        ORIGIN_Y - sh_img.shape[0] // 2,
    )

    # 5. Act 3 V2 painterly VFX layers (hidden at rest!)
    lunar_wave_img, ice_l_img, ice_r_img = extract_v2_vfx(vfx)
    meta['lunar_wave'] = save_part(
        'lunar_wave', lunar_wave_img,
        355 - lunar_wave_img.shape[1] // 2,
        515 - lunar_wave_img.shape[0] // 2,
    )
    meta['ice_shards_l'] = save_part(
        'ice_shards_l', ice_l_img,
        356 - ice_l_img.shape[1] // 2,
        365 - ice_l_img.shape[0] // 2,
    )
    meta['ice_shards_r'] = save_part(
        'ice_shards_r', ice_r_img,
        668 - ice_r_img.shape[1] // 2,
        365 - ice_r_img.shape[0] // 2,
    )

    (PARTS_DIR / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Saved {len(meta)} parts to {PARTS_DIR}:')
    for k, v in meta.items():
        print(f'  {k:15s}: x={v["x"]:5d} y={v["y"]:4d} w={v["w"]:4d} h={v["h"]:4d}')

    # 6. Render 15-tile (3x5) parts_audit.png gallery (including eye_glow composite & full recon check!)
    def make_tile(im_rgba: np.ndarray, title: str, bg=(24, 30, 44), additive_overlay: np.ndarray | None = None) -> np.ndarray:
        ih, iw = im_rgba.shape[:2]
        sc = min(214.0 / max(iw, 1), 182.0 / max(ih, 1))
        nw, nh = max(1, int(round(iw * sc))), max(1, int(round(ih * sc)))
        rs = cv2.resize(im_rgba, (nw, nh), interpolation=cv2.INTER_AREA)
        tile = np.full((236, 236, 3), bg, dtype=np.float32)
        ox = (236 - nw) // 2
        oy = (236 - nh) // 2 + 12
        aa = rs[..., 3:4].astype(np.float32) / 255.0
        tile[oy:oy + nh, ox:ox + nw] = rs[..., :3].astype(np.float32) * aa + tile[oy:oy + nh, ox:ox + nw] * (1.0 - aa)
        if additive_overlay is not None:
            ov = cv2.resize(additive_overlay, (nw, nh), interpolation=cv2.INTER_AREA)
            oa = ov[..., 3:4].astype(np.float32) / 255.0
            tile[oy:oy + nh, ox:ox + nw] += ov[..., :3].astype(np.float32) * oa
        t8 = np.clip(tile, 0, 255).astype(np.uint8)
        cv2.putText(t8, title, (6, 18), cv2.FONT_HERSHEY_SIMPLEX, 0.40, (200, 238, 255), 1, cv2.LINE_AA)
        cv2.rectangle(t8, (0, 0), (235, 235), (66, 82, 108), 1)
        return t8

    gallery_parts = [
        'horned_mask', 'moon_orb', 'pillar_mid', 'keystone_ice', 'wing_left',
        'wing_right', 'shards_left', 'shards_right', 'moon_orb_glow', 'eye_lunar_glow',
        'lunar_wave', 'ice_shards_l', 'ice_shards_r',
    ]
    tiles = []
    for name in gallery_parts:
        im = np.asarray(Image.open(PARTS_DIR / f'{name}.png').convert('RGBA'))
        tiles.append(make_tile(im, f'{name} ({im.shape[1]}x{im.shape[0]})'))

    # Tile 14: Eye glow alignment check composited additively on darkened horned_mask
    dark_mask = crops['horned_mask'].copy()
    dark_mask[..., :3] = (dark_mask[..., :3].astype(np.float32) * 0.55).astype(np.uint8)
    tiles.append(make_tile(dark_mask, 'eye_glow align check', additive_overlay=eye_glow))

    # Tile 15: Full reconstructed hero check (missed_px = 0)
    recon_crop, _, _ = crop_tight(recon, pad=8)
    tiles.append(make_tile(recon_crop, 'full recon (0 missed px)'))

    gal = np.vstack([np.hstack(tiles[r * 5:(r + 1) * 5]) for r in range(3)])
    Image.fromarray(gal).save(OUT_DIR / 'parts_audit.png')
    print(f'Saved {OUT_DIR / "parts_audit.png"}')


if __name__ == '__main__':
    main()
