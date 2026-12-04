"""Build the selected Act 3 Journey (征程) Custom Map Node Icons & Directional Path Assets (Hybrid Vanilla + Journey Kit).

Per user specification, ONLY the following Journey custom map assets are replaced
(Monster / Elite / Chest / Shop / Visited Circle all stay 100% vanilla):
  1. Rest Site (`128x128` RGBA + white knockout `_outline`, archway cleanly removed -> pure blazing campfire + crossed logs):
       - `map_rest_things_journey.png`
       - `map_rest_things_journey_outline.png`
  2. Unknown (`128x128` RGBA + white knockout `_outline`, antique-bronze astrolabe compass `?` calibrated for `normal_map_point.gdshader`):
       - `map_unknown_things_journey.png`
       - `map_unknown_things_journey_outline.png`
  3. Path Dash (`32x32` RGBA, pure white RGB=(255,255,255) + Alpha, sleek hand-brushed tapered needle stroke):
       - `map_dot_things_journey.png`
  4. Path Destination Arrowhead (`32x32` RGBA, pure white RGB=(255,255,255) + Alpha, pointing UP `-Y` for exact `dir.Angle() + PI/2` contract):
       - `map_arrow_things_journey.png`

Also extracts vanilla companion icons (`monster`, `elite`, `chest`, `shop`, `unknown_{monster,elite,chest,shop}`, outlines, `map_circle_4`) into
`build/journey_astrolabe_map/vanilla_ref_icons/` strictly for hybrid visual audit & native Godot 4.5.1 rendering tests.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import shutil
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
VANILLA_ATLAS_DIR = Path(r'D:\Things\Things-Workspace\STS2-V111\images\atlases')
SOURCE_DIR = ROOT / 'source_assets/backgrounds/journey_astrolabe_map'
BUILD_DIR = ROOT / 'build/journey_astrolabe_map/icons'
VANILLA_REF_DIR = ROOT / 'build/journey_astrolabe_map/vanilla_ref_icons'
TARGET_DIR = ROOT / 'images/packed/map/icons/things_journey'


def matte_green_screen(rgb_u8: np.ndarray, lo: float = 16.0, hi: float = 62.0, decon_px: int = 5) -> np.ndarray:
    """Strict #00FF00 chroma-key removal with 2-pass inward erosion decontamination (zero olive-green rim!)."""
    rgb = rgb_u8.astype(np.float32)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    rb_max = np.maximum(r, b)
    g_dom = g - rb_max

    alpha = np.clip(1.0 - (g_dom - lo) / max(hi - lo, 1.0), 0.0, 1.0)
    alpha[g_dom > hi] = 0.0
    alpha[alpha < 0.08] = 0.0

    clean_rgb = rgb.copy()
    spill = g > rb_max
    clean_rgb[spill, 1] = rb_max[spill] * 0.84 + g[spill] * 0.06

    interior = (alpha > 0.96) & (g_dom < 8.0)
    k3 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3))
    eroded = cv2.erode(interior.astype(np.uint8), k3, iterations=2) > 0
    if eroded.any():
        known = eroded.copy()
        col = clean_rgb.copy()
        for _ in range(decon_px + 4):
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
        edge_rb = np.maximum(clean_rgb[..., 0], clean_rgb[..., 2])
        edge_spill = edge_band & (clean_rgb[..., 1] > edge_rb * 0.95)
        clean_rgb[edge_spill, 1] = edge_rb[edge_spill] * 0.85

    out = np.zeros((*rgb_u8.shape[:2], 4), dtype=np.uint8)
    out[..., :3] = np.clip(clean_rgb, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    out[out[..., 3] == 0, :3] = 0
    return out


def extract_7_icons(sheet_path: Path) -> dict[str, np.ndarray]:
    """Extract all 7 isolated icons from the 2-row sheet using tight dilation (13px) + nearest-body spark attachment."""
    raw = np.asarray(Image.open(sheet_path).convert('RGB'))
    rgba = matte_green_screen(raw)
    fg = (rgba[..., 3] > 28).astype(np.uint8)

    merged = cv2.dilate(fg, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (13, 13)))
    num, labels, stats, _ = cv2.connectedComponentsWithStats(merged, connectivity=8)

    main_ids = [i for i in range(1, num) if int(stats[i, cv2.CC_STAT_AREA]) >= 8000]
    if len(main_ids) != 7:
        raise RuntimeError(f'Expected 7 main icon clusters on sheet, found {len(main_ids)}')

    dist_maps = {cid: cv2.distanceTransform(np.where(labels == cid, 0, 255).astype(np.uint8), cv2.DIST_L2, 3) for cid in main_ids}
    assigned = np.zeros_like(labels)
    for cid in main_ids:
        assigned[labels == cid] = cid
    for i in range(1, num):
        if i in main_ids or int(stats[i, cv2.CC_STAT_AREA]) < 30:
            continue
        ys, xs = np.where(labels == i)
        best_cid = min(main_ids, key=lambda cid: float(dist_maps[cid][ys, xs].min()))
        if float(dist_maps[best_cid][ys, xs].min()) < 65.0:
            assigned[labels == i] = best_cid

    clusters = []
    for cid in main_ids:
        ys, xs = np.where((assigned == cid) & (fg > 0))
        clusters.append((float(xs.mean()), float(ys.mean()), cid))

    clusters.sort(key=lambda c: c[1])
    ordered = (
        list(zip(['monster', 'elite', 'chest', 'shop'], sorted(clusters[:4], key=lambda c: c[0])))
        + list(zip(['rest', 'unknown', 'dot'], sorted(clusters[4:], key=lambda c: c[0])))
    )

    result = {}
    for name, (cx, cy, cid) in ordered:
        mask_c = (assigned == cid) & (rgba[..., 3] > 10)
        ys, xs = np.where(mask_c)
        rx0, rx1 = max(0, int(xs.min()) - 2), min(raw.shape[1], int(xs.max()) + 3)
        ry0, ry1 = max(0, int(ys.min()) - 2), min(raw.shape[0], int(ys.max()) + 3)
        crop = rgba[ry0:ry1, rx0:rx1].copy()
        crop[~(assigned[ry0:ry1, rx0:rx1] == cid)] = 0
        result[name] = crop
        print(f'  extracted[{name:8s}]: crop={crop.shape[1]}x{crop.shape[0]} at ({cx:.0f},{cy:.0f})')
    return result


def strip_rest_archway(sheet_path: Path) -> np.ndarray:
    """Surgically remove the outer archway from the generated Rest campfire while keeping 100% of the blazing fire + crossed logs."""
    raw = np.asarray(Image.open(sheet_path).convert('RGB'))
    rgba = matte_green_screen(raw)
    crop = rgba[550:975, 30:345].copy()
    H, W = crop.shape[:2]

    mask_im = Image.new('L', (W, H), 0)
    draw = ImageDraw.Draw(mask_im)
    draw.rectangle([0, 276, W, H], fill=255)
    flame_poly = [
        (155, 80), (185, 84), (202, 100), (212, 120),
        (230, 155), (241, 198), (242, 218), (241, 238), (238, 255), (228, 277),
        (84, 277), (73, 255), (70, 238), (69, 218), (71, 196), (82, 145),
        (120, 128), (138, 108),
    ]
    draw.polygon(flame_poly, fill=255)
    keep = cv2.GaussianBlur(np.asarray(mask_im, dtype=np.float32), (3, 3), sigmaX=0.8) / 255.0

    clean = crop.copy()
    clean[..., 3] = np.clip(clean[..., 3].astype(np.float32) * keep, 0, 255).astype(np.uint8)
    clean[clean[..., 3] < 8] = 0

    ys, xs = np.where(clean[..., 3] > 12)
    rx0, rx1 = max(0, int(xs.min()) - 2), min(W, int(xs.max()) + 3)
    ry0, ry1 = max(0, int(ys.min()) - 2), min(H, int(ys.max()) + 3)
    trimmed = clean[ry0:ry1, rx0:rx1].copy()
    print(f'  rest[arch_removed]: trimmed={trimmed.shape[1]}x{trimmed.shape[0]}')
    return trimmed


def place_in_128(crop_rgba: np.ndarray, max_w: int, max_h: int) -> np.ndarray:
    """Scale isotropically to fit inside (max_w, max_h) and center cleanly on a 128x128 RGBA canvas."""
    ch, cw = crop_rgba.shape[:2]
    sc = min(max_w / float(cw), max_h / float(ch))
    nw = max(4, int(round(cw * sc)))
    nh = max(4, int(round(ch * sc)))
    resized = np.asarray(Image.fromarray(crop_rgba).resize((nw, nh), Image.Resampling.LANCZOS))
    canvas = np.zeros((128, 128, 4), dtype=np.uint8)
    ox = (128 - nw) // 2
    oy = (128 - nh) // 2
    canvas[oy:oy + nh, ox:ox + nw] = resized
    return canvas


def build_white_outline(icon_128: np.ndarray, dilate_px: int = 4, close_px: int = 4) -> np.ndarray:
    """Exact STS2 knockout outline mask: pure white RGB=(255,255,255) + hole-filled dilated solid silhouette alpha."""
    a = icon_128[..., 3]
    solid = (a > 24).astype(np.uint8) * 255
    if close_px > 0:
        kc = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (close_px * 2 + 1, close_px * 2 + 1))
        closed = cv2.morphologyEx(solid, cv2.MORPH_CLOSE, kc)
    else:
        closed = solid
    contours, _ = cv2.findContours(closed, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    filled = np.zeros_like(solid)
    cv2.drawContours(filled, contours, -1, 255, thickness=cv2.FILLED)
    filled = np.maximum(filled, solid)

    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (dilate_px * 2 + 1, dilate_px * 2 + 1))
    dilated = cv2.dilate(filled, k)
    soft = cv2.GaussianBlur(dilated.astype(np.float32), (3, 3), sigmaX=0.75)
    out = np.zeros((128, 128, 4), dtype=np.uint8)
    out[..., :3] = 255
    out[..., 3] = np.clip(soft, 0, 255).astype(np.uint8)
    return out


def extract_question_mark_mask(unknown_128: np.ndarray) -> np.ndarray:
    """Extract the bright inner '?' + 4-point star glyph mask from the raw Journey unknown medallion."""
    rgb = unknown_128[..., :3].astype(np.float32)
    a = unknown_128[..., 3].astype(np.float32) / 255.0
    lum = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    q_mask = np.clip((lum - 138.0) / 36.0, 0.0, 1.0) * a
    yy, xx = np.mgrid[0:128, 0:128]
    r2 = (xx - 63.5) ** 2 + (yy - 63.5) ** 2
    q_mask[r2 > 29.0 ** 2] = 0.0
    return q_mask


def calibrate_unknown_for_shader(unknown_128: np.ndarray, q_mask: np.ndarray) -> np.ndarray:
    """Keep the entire antique-bronze astrolabe medallion outside `normal_map_point.gdshader`'s replacement
    sphere (`distance(rgb, #B49D89) < 0.5`), while calibrating the central `?` + star cleanly inside!
    """
    out = unknown_128.copy()
    rgb = out[..., :3].astype(np.float32)
    a = out[..., 3] > 12
    bezel = a & (q_mask < 0.25)
    rgb[bezel, 0] = np.clip(rgb[bezel, 0] * 0.72, 0, 118)
    rgb[bezel, 1] = np.clip(rgb[bezel, 1] * 0.67, 0, 88)
    rgb[bezel, 2] = np.clip(rgb[bezel, 2] * 0.48, 0, 30)
    q_w = np.clip((q_mask - 0.20) / 0.55, 0.0, 1.0)[..., None]
    target_q = np.array([196.0, 178.0, 148.0], dtype=np.float32)[None, None, :]
    rgb = rgb * (1.0 - q_w) + target_q * q_w
    out[..., :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    out[out[..., 3] == 0, :3] = 0
    return out


def build_path_dot_32(dot_crop: np.ndarray) -> np.ndarray:
    """Convert extracted sleek tapered needle dash into exact 32x32 pure-white RGB=(255,255,255) + Alpha."""
    nw, nh = 10, 26
    resized = np.asarray(Image.fromarray(dot_crop).resize((nw, nh), Image.Resampling.LANCZOS))
    canvas = np.full((32, 32, 4), 255, dtype=np.uint8)
    canvas[..., 3] = 0
    ox = (32 - nw) // 2
    oy = (32 - nh) // 2
    canvas[oy:oy + nh, ox:ox + nw, 3] = resized[..., 3]
    return canvas


def build_path_arrow_32() -> np.ndarray:
    """Craft a hand-brushed antique cartographic spearhead / chevron arrowhead (`32x32` RGB=255 + Alpha).

    Points straight UP (`-Y`), honoring `NMapScreen.CreatePath`'s exact `rotation = dir.Angle() + PI/2` contract!
    Supersampled at 4x (128x128) with subtle organic brush edge modulation so it harmonizes seamlessly with
    `map_dot_things_journey.png` and Mega Crit's hand-inked map stamps.
    """
    S = 128
    # Build smooth barbed cartographic dart polygon (curved flanks + concave swept base + short tail stem!)
    pts = []
    # Right flank: tip (64, 12) curving gently convex down to right barb (106, 98)
    for t in np.linspace(0.0, 1.0, 20):
        x = (1 - t) ** 2 * 64.0 + 2 * (1 - t) * t * 88.0 + t ** 2 * 106.0
        y = (1 - t) ** 2 * 12.0 + 2 * (1 - t) * t * 48.0 + t ** 2 * 98.0
        # Subtle organic hand-ink edge ripple
        x += 1.4 * math.sin(t * math.pi * 3.0 + 0.4)
        pts.append((x, y))
    # Right barb rounded tip -> concave swept notch at (64, 76)
    for t in np.linspace(0.0, 1.0, 12):
        x = (1 - t) ** 2 * 102.0 + 2 * (1 - t) * t * 82.0 + t ** 2 * 64.0
        y = (1 - t) ** 2 * 102.0 + 2 * (1 - t) * t * 82.0 + t ** 2 * 76.0
        pts.append((x, y))
    # Concave notch (64, 76) -> left barb (26, 102)
    for t in np.linspace(0.0, 1.0, 12):
        x = (1 - t) ** 2 * 64.0 + 2 * (1 - t) * t * 46.0 + t ** 2 * 26.0
        y = (1 - t) ** 2 * 76.0 + 2 * (1 - t) * t * 82.0 + t ** 2 * 102.0
        pts.append((x, y))
    # Left flank: left barb (22, 98) curving smoothly up to tip (64, 12)
    for t in np.linspace(0.0, 1.0, 20):
        x = (1 - t) ** 2 * 22.0 + 2 * (1 - t) * t * 40.0 + t ** 2 * 64.0
        y = (1 - t) ** 2 * 98.0 + 2 * (1 - t) * t * 48.0 + t ** 2 * 12.0
        x -= 1.3 * math.sin(t * math.pi * 3.0 + 1.1)
        pts.append((x, y))

    mask_im = Image.new('L', (S, S), 0)
    draw = ImageDraw.Draw(mask_im)
    draw.polygon(pts, fill=255)
    # Soft hand-inked stroke rounding on the 4x mask before downsampling to 32x32
    hi = cv2.GaussianBlur(np.asarray(mask_im, dtype=np.float32), (5, 5), sigmaX=1.2)
    # Re-tighten crisp ink edge slightly while retaining smooth AA
    hi = np.clip((hi - 95.0) * (255.0 / 90.0), 0.0, 255.0).astype(np.uint8)
    a32 = np.asarray(Image.fromarray(hi).resize((32, 32), Image.Resampling.LANCZOS))

    out = np.full((32, 32, 4), 255, dtype=np.uint8)
    out[..., 3] = a32
    return out


def simulate_normal_map_point_shader(icon_rgba: np.ndarray, map_bg_rgb=(206, 191, 160)) -> np.ndarray:
    init_col = np.array([180.0, 157.0, 137.0], dtype=np.float32) / 255.0
    gray = np.array([0.7451, 0.7451, 0.7451], dtype=np.float32)
    map_col = (np.array(map_bg_rgb, dtype=np.float32) / 255.0) * 0.5 + gray * 0.5
    out = icon_rgba.copy()
    rgb = out[..., :3].astype(np.float32) / 255.0
    diff = np.linalg.norm(rgb - init_col[None, None, :], axis=-1)
    rep = (diff < 0.5) & (out[..., 3] > 0)
    out[rep, :3] = np.clip(map_col * 255.0, 0, 255).astype(np.uint8)
    return out


def verify_shader_contract(name: str, icon_128: np.ndarray) -> dict:
    init_col = np.array([180.0, 157.0, 137.0], dtype=np.float32)
    a = icon_128[..., 3] > 128
    px = icon_128[a, :3].astype(np.float32)
    d = np.linalg.norm((px - init_col) / 255.0, axis=1)
    rep = d < 0.5
    info = {
        'replaced_pct': round(float(rep.mean() * 100.0), 1),
        'kept_pct': round(float((~rep).mean() * 100.0), 1),
        'kept_min_dist': round(float(d[~rep].min()), 3) if (~rep).any() else 0.0,
        'kept_median_dist': round(float(np.median(d[~rep])), 3) if (~rep).any() else 0.0,
    }
    print(f'  shader[{name:15s}]: kept={info["kept_pct"]:5.1f}% (min={info["kept_min_dist"]:.3f}, med={info["kept_median_dist"]:.3f}) | replaced={info["replaced_pct"]:5.1f}%')
    return info


def extract_vanilla_companions() -> dict[str, np.ndarray]:
    """Extract real vanilla Monster/Elite/Chest/Shop + outlines + map_circle_4 from STS2-V111 atlases for hybrid preview."""
    VANILLA_REF_DIR.mkdir(parents=True, exist_ok=True)
    wanted = {
        'map/icons/map_monster.png': 'map_monster.png',
        'map/icons/map_elite.png': 'map_elite.png',
        'map/icons/map_chest.png': 'map_chest.png',
        'map/icons/map_shop.png': 'map_shop.png',
        'map/icons/map_unknown_monster.png': 'map_unknown_monster.png',
        'map/icons/map_unknown_elite.png': 'map_unknown_elite.png',
        'map/icons/map_unknown_chest.png': 'map_unknown_chest.png',
        'map/icons/map_unknown_shop.png': 'map_unknown_shop.png',
        'map_monster_outline.png': 'map_monster_outline.png',
        'map_elite_outline.png': 'map_elite_outline.png',
        'map_chest_outline.png': 'map_chest_outline.png',
        'map_shop_outline.png': 'map_shop_outline.png',
        'map_circle_4.png': 'map_circle_4.png',
    }
    extracted: dict[str, np.ndarray] = {}
    for sheet_name in ('ui_atlas.tpsheet', 'compressed_atlas.tpsheet'):
        tp = VANILLA_ATLAS_DIR / sheet_name
        if not tp.exists():
            continue
        data = json.loads(tp.read_text(encoding='utf-8'))
        for tex in data.get('textures', []):
            atlas_path = VANILLA_ATLAS_DIR / tex['image']
            if not atlas_path.exists():
                continue
            atlas_im = None
            for sp in tex.get('sprites', []):
                fn = sp['filename']
                if fn not in wanted:
                    continue
                if atlas_im is None:
                    atlas_im = Image.open(atlas_path).convert('RGBA')
                r = sp['region']
                m = sp.get('margin', {'x': 0, 'y': 0, 'w': 0, 'h': 0})
                fw, fh = r['w'] + m['w'], r['h'] + m['h']
                canvas = Image.new('RGBA', (fw, fh), (0, 0, 0, 0))
                piece = atlas_im.crop((r['x'], r['y'], r['x'] + r['w'], r['y'] + r['h']))
                canvas.paste(piece, (m['x'], m['y']))
                out_name = wanted[fn]
                canvas.save(VANILLA_REF_DIR / out_name)
                extracted[out_name] = np.asarray(canvas)
    print(f'  extracted {len(extracted)} vanilla companion icons -> {VANILLA_REF_DIR}')
    return extracted


def build(sheet_path: Path, deploy: bool = False) -> None:
    SOURCE_DIR.mkdir(parents=True, exist_ok=True)
    if BUILD_DIR.exists():
        shutil.rmtree(BUILD_DIR)
    BUILD_DIR.mkdir(parents=True, exist_ok=True)

    archived = SOURCE_DIR / 'journey_map_icons_sheet_raw.jpg'
    if sheet_path.resolve() != archived.resolve():
        shutil.copy2(sheet_path, archived)

    extracted = extract_7_icons(sheet_path)
    rest_clean = strip_rest_archway(sheet_path)

    rest_128 = place_in_128(rest_clean, 82, 86)
    unknown_raw_128 = place_in_128(extracted['unknown'], 80, 80)

    q_mask = extract_question_mark_mask(unknown_raw_128)
    unknown_128 = calibrate_unknown_for_shader(unknown_raw_128, q_mask)

    rest_ol = build_white_outline(rest_128, dilate_px=4, close_px=4)
    unknown_ol = build_white_outline(unknown_128, dilate_px=4, close_px=3)
    dot_32 = build_path_dot_32(extracted['dot'])
    arrow_32 = build_path_arrow_32()

    shader_stats = {
        'rest': verify_shader_contract('rest', rest_128),
        'unknown': verify_shader_contract('unknown', unknown_128),
    }

    outputs = {
        'map_rest_things_journey.png': rest_128,
        'map_rest_things_journey_outline.png': rest_ol,
        'map_unknown_things_journey.png': unknown_128,
        'map_unknown_things_journey_outline.png': unknown_ol,
        'map_dot_things_journey.png': dot_32,
        'map_arrow_things_journey.png': arrow_32,
    }
    for fname, arr in outputs.items():
        Image.fromarray(arr).save(BUILD_DIR / fname)

    vanilla = extract_vanilla_companions()

    # Visual audit contact sheet over actual Journey parchment (#CEBFA0)
    board = Image.new('RGBA', (6 * 156 + 24, 2 * 172 + 24), (206, 191, 160, 255))
    draw = ImageDraw.Draw(board)

    # Row 1: Complete Hybrid In-Game Row (Vanilla Monster / Elite / Chest / Shop + Journey Rest / Unknown)
    hybrid_row = [
        ('Vanilla Monster', vanilla['map_monster.png'], vanilla['map_monster_outline.png']),
        ('Vanilla Elite', vanilla['map_elite.png'], vanilla['map_elite_outline.png']),
        ('Vanilla Chest', vanilla['map_chest.png'], vanilla['map_chest_outline.png']),
        ('Vanilla Shop', vanilla['map_shop.png'], vanilla['map_shop_outline.png']),
        ('Journey Rest', rest_128, rest_ol),
        ('Journey Unknown', unknown_128, unknown_ol),
    ]
    for i, (label, ic, ol) in enumerate(hybrid_row):
        gx, gy = 18 + i * 156, 18
        for k in range(-48, 52, 16):
            draw.ellipse([gx + 64 + k - 3, gy + 64 - 3, gx + 64 + k + 3, gy + 64 + 3], fill=(109, 94, 82, 255))
        ol_t = ol.copy()
        ol_t[..., 0] = 206; ol_t[..., 1] = 191; ol_t[..., 2] = 160
        board.alpha_composite(Image.fromarray(ol_t), (gx, gy))
        board.alpha_composite(Image.fromarray(simulate_normal_map_point_shader(ic)), (gx, gy))
        draw.text((gx + 10, gy + 134), label, fill=(36, 29, 42, 255))

    # Row 2: Journey Custom Kit Details (Rest+Hover, Unknown+Hover, Dot 4x, Arrow 4x, Traveled Arrow Trail, Untraveled Arrow Trail)
    for i, (label, ic, ol) in enumerate([
        ('Rest (No Arch)', rest_128, rest_ol),
        ('Unknown + Hover', unknown_128, unknown_ol),
    ]):
        gx, gy = 18 + i * 156, 190
        ol_h = ol.copy()
        ol_h[..., 3] = np.clip(ol_h[..., 3].astype(np.float32) * 0.85, 0, 255).astype(np.uint8)
        board.alpha_composite(Image.fromarray(ol_h), (gx, gy))
        board.alpha_composite(Image.fromarray(simulate_normal_map_point_shader(ic)), (gx, gy))
        draw.text((gx + 10, gy + 134), label, fill=(36, 29, 42, 255))

    # Col 3: Path Dot zoomed 4x
    dot_dark = dot_32.copy()
    dot_dark[..., 0] = 36; dot_dark[..., 1] = 29; dot_dark[..., 2] = 42
    board.alpha_composite(Image.fromarray(dot_dark).resize((128, 128), Image.Resampling.NEAREST), (18 + 2 * 156, 190))
    draw.text((18 + 2 * 156 + 14, 190 + 134), 'map_dot (4x)', fill=(36, 29, 42, 255))

    # Col 4: Path Arrow zoomed 4x
    arr_dark = arrow_32.copy()
    arr_dark[..., 0] = 36; arr_dark[..., 1] = 29; arr_dark[..., 2] = 42
    board.alpha_composite(Image.fromarray(arr_dark).resize((128, 128), Image.Resampling.NEAREST), (18 + 3 * 156, 190))
    draw.text((18 + 3 * 156 + 6, 190 + 134), 'map_arrow (4x)', fill=(36, 29, 42, 255))

    # Col 5 & 6: 1:1 Directional Dashed Trail + Terminal Arrowhead (Traveled vs Untraveled)
    for col_idx, (label, rgb_t, d_sz, a_sz) in enumerate([
        ('Traveled Arrow', (36, 29, 42), 19, 23),
        ('Untraveled Arrow', (109, 94, 82), 16, 19),
    ]):
        gx, gy = 18 + (4 + col_idx) * 156, 190
        dc = dot_32.copy()
        dc[..., 0] = rgb_t[0]; dc[..., 1] = rgb_t[1]; dc[..., 2] = rgb_t[2]
        ac = arrow_32.copy()
        ac[..., 0] = rgb_t[0]; ac[..., 1] = rgb_t[1]; ac[..., 2] = rgb_t[2]
        d_im = Image.fromarray(dc).resize((d_sz, d_sz), Image.Resampling.LANCZOS).rotate(-32, resample=Image.Resampling.BICUBIC, expand=True)
        a_im = Image.fromarray(ac).resize((a_sz, a_sz), Image.Resampling.LANCZOS).rotate(-32, resample=Image.Resampling.BICUBIC, expand=True)
        for k in range(4):
            cx_k = int(round(gx + 26 + k * 14))
            cy_k = int(round(gy + 102 - k * 21))
            board.alpha_composite(d_im, (cx_k - d_im.width // 2, cy_k - d_im.height // 2))
        ax_k = int(round(gx + 26 + 4.3 * 14))
        ay_k = int(round(gy + 102 - 4.3 * 21))
        board.alpha_composite(a_im, (ax_k - a_im.width // 2, ay_k - a_im.height // 2))
        draw.text((gx + 6, gy + 134), label, fill=(36, 29, 42, 255))

    audit_path = BUILD_DIR.parent / 'journey_icons_audit_sheet.png'
    board.convert('RGB').save(audit_path)
    print(f'Saved hybrid icon audit sheet -> {audit_path}')

    if deploy:
        if TARGET_DIR.exists():
            for old in list(TARGET_DIR.glob('*.png')):
                if old.name not in outputs:
                    old.unlink()
                    imp = TARGET_DIR / f'{old.name}.import'
                    if imp.exists():
                        imp.unlink()
        TARGET_DIR.mkdir(parents=True, exist_ok=True)
        for p in sorted(BUILD_DIR.glob('*.png')):
            shutil.copy2(p, TARGET_DIR / p.name)

    report = {
        'source_sheet': str(archived),
        'scope': 'Journey custom map assets: arch-free Rest, shader-calibrated Unknown, PathDot, PathArrow (Monster/Elite/Chest/Shop/Circle remain vanilla)',
        'total_assets': len(outputs),
        'deployed': deploy,
        'target_dir': str(TARGET_DIR),
        'shader_stats': shader_stats,
        'files': {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(BUILD_DIR.glob('*.png'))},
    }
    (BUILD_DIR.parent / 'icons_verification.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    print(f'Built {report["total_assets"]} Journey custom map assets (deployed={deploy})!')


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument('sheet', type=Path)
    ap.add_argument('--deploy', action='store_true')
    args = ap.parse_args()
    build(args.sheet, deploy=args.deploy)


if __name__ == '__main__':
    main()
