"""Build all 24 Vanilla-Map-Node-Style Regional Gold Crossroad Lock assets (6 Regions x Locked & Unlocked x [Icon + White Outline]).

Exact vanilla Slay the Spire 2 `NNormalMapPoint` visual contract:
  - 128x128 RGBA 2-color flat dry-brush woodblock/ink stamp icons:
      * Dark muted regional ink silhouette (distance(rgb, #B49D89) >= 0.50 -> preserved by `normal_map_point.gdshader`)
      * Flat warm parchment-tan cutout interior (distance(rgb, #B49D89) < 0.50 -> automatically tinted to `Act.MapBgColor.Lerp(Gray, 0.5)`)
  - 128x128 RGBA pure-white RGB=(255,255,255) + hole-filled dilated `_outline` knockout masks:
      * Modulated by `Act.MapBgColor` at rest (cuts horizontal road dashes cleanly behind the lock)
      * Modulated by `Color(1, 1, 1, 0.85)` on hover/focus (identical to native `NNormalMapPoint`!)

Regions covered (all 4 vanilla Acts + both STS2_Things Acts):
  - overgrowth, underdocks, hive, things_depths, glory, things_journey
"""
from __future__ import annotations

import argparse
import hashlib
import json
import shutil
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
VANILLA_MAP_DIR = Path(r'D:\Things\Things-Workspace\STS2-V111\images\packed\map\map_bgs')
VANILLA_REF_ICONS = ROOT / 'build/journey_astrolabe_map/vanilla_ref_icons'
MOD_MAP_DIR = ROOT / 'images/packed/map/map_bgs'
SOURCE_DIR = ROOT / 'source_assets/ui/crossroad_locks'
BUILD_DIR = ROOT / 'build/crossroad_locks'
TARGET_DIR = ROOT / 'images/packed/map/crossroad_locks'

REGIONS = [
    ('overgrowth',     'Act 1A · Overgrowth',     '#A78A67', '#877256', '#28231D', VANILLA_MAP_DIR / 'overgrowth/map_middle_overgrowth.png'),
    ('underdocks',     'Act 1B · Underdocks',     '#9F95A5', '#534A62', '#180F24', VANILLA_MAP_DIR / 'underdocks/map_middle_underdocks.png'),
    ('hive',           'Act 2A · Hive',           '#9B9562', '#6E7750', '#27221C', VANILLA_MAP_DIR / 'hive/map_middle_hive.png'),
    ('things_depths',  'Act 2B · ThingsDepths',   '#A6B9BF', '#506E7C', '#233F4A', MOD_MAP_DIR / 'things_depths/map_middle_things_depths.png'),
    ('glory',          'Act 3A · Glory',          '#819A97', '#60717C', '#1D1E2F', VANILLA_MAP_DIR / 'glory/map_middle_glory.png'),
    ('things_journey', 'Act 3B · ThingsJourney',  '#CEBFA0', '#6D5E52', '#241D2A', MOD_MAP_DIR / 'things_journey/map_middle_things_journey.png'),
]


def hex_to_rgb(h: str) -> tuple[int, int, int]:
    h = h.lstrip('#')
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16))


def matte_neon_green_safe(rgb_u8: np.ndarray, decon_px: int = 5) -> np.ndarray:
    """Remove pure neon #00FF00 background while 100% preserving dark muted olive-forest ink on Overgrowth."""
    rgb = rgb_u8.astype(np.float32)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    rb_max = np.maximum(r, b)
    g_dom = g - rb_max

    hsv = cv2.cvtColor(rgb_u8, cv2.COLOR_RGB2HSV)
    h_ch, s_ch, v_ch = hsv[..., 0], hsv[..., 1], hsv[..., 2]
    is_neon_bg = (h_ch >= 42) & (h_ch <= 82) & (s_ch >= 115) & (v_ch >= 145) & (g_dom >= 42.0)

    k9 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9))
    near_neon = cv2.dilate(is_neon_bg.astype(np.uint8), k9) > 0

    alpha = np.ones(rgb_u8.shape[:2], dtype=np.float32)
    alpha[is_neon_bg] = 0.0

    halo = near_neon & (~is_neon_bg)
    neon_score = np.clip((g_dom - 12.0) / 48.0, 0.0, 1.0) * np.clip((g - 95.0) / 75.0, 0.0, 1.0)
    alpha[halo] = np.clip(1.0 - neon_score[halo] * 1.15, 0.0, 1.0)
    alpha[alpha < 0.08] = 0.0

    clean_rgb = rgb.copy()
    k3 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3))
    pure_fg = (alpha > 0.96) & (~near_neon | (g_dom < 28.0))
    eroded = cv2.erode(pure_fg.astype(np.uint8), k3, iterations=2) > 0
    edge_band = (alpha > 0.0) & (~eroded) & (cv2.dilate((alpha < 0.95).astype(np.uint8), k9) > 0)

    if eroded.any() and edge_band.any():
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
        clean_rgb[edge_band] = col[edge_band]
        outer_aa = (alpha > 0.0) & (alpha < 0.92)
        rb_o = np.maximum(clean_rgb[..., 0], clean_rgb[..., 2])
        spill_o = outer_aa & (clean_rgb[..., 1] > rb_o * 1.02)
        clean_rgb[spill_o, 1] = rb_o[spill_o] * 0.92

    out = np.zeros((*rgb_u8.shape[:2], 4), dtype=np.uint8)
    out[..., :3] = np.clip(clean_rgb, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    out[out[..., 3] == 0, :3] = 0
    return out


def extract_quadrants_2x2(sheet_path: Path, top_region: str, bot_region: str) -> dict[str, np.ndarray]:
    raw = np.asarray(Image.open(sheet_path).convert('RGB'))
    rgba = matte_neon_green_safe(raw)
    H, W = rgba.shape[:2]
    # Auto-detect cleanest empty green gutter near center (handles tight vertical/horizontal margins cleanly!)
    fg_all = rgba[..., 3] > 24
    y_lo, y_hi = int(H * 0.42), int(H * 0.58)
    x_lo, x_hi = int(W * 0.42), int(W * 0.58)
    row_counts = fg_all[y_lo:y_hi].sum(axis=1)
    col_counts = fg_all[:, x_lo:x_hi].sum(axis=0)
    # Pick midpoint of all zero-count rows/cols (or minimum-count row/col)
    best_ys = np.where(row_counts == row_counts.min())[0]
    best_xs = np.where(col_counts == col_counts.min())[0]
    my = y_lo + int(best_ys[len(best_ys) // 2])
    mx = x_lo + int(best_xs[len(best_xs) // 2])
    print(f'  gutter[{sheet_path.name}]: split at mx={mx} (fg={int(col_counts.min())}), my={my} (fg={int(row_counts.min())})')

    quads = {
        f'{top_region}_locked':   rgba[0:my, 0:mx],
        f'{top_region}_unlocked': rgba[0:my, mx:W],
        f'{bot_region}_locked':   rgba[my:H, 0:mx],
        f'{bot_region}_unlocked': rgba[my:H, mx:W],
    }

    out = {}
    for key, sub in quads.items():
        fg = (sub[..., 3] > 24).astype(np.uint8)
        n, lab, st, _ = cv2.connectedComponentsWithStats(fg, 8)
        keep_mask = np.zeros_like(fg, dtype=bool)
        for i in range(1, n):
            if int(st[i, cv2.CC_STAT_AREA]) >= 40:
                keep_mask |= (lab == i)
        cleaned = sub.copy()
        cleaned[~keep_mask] = 0
        ys, xs = np.where(cleaned[..., 3] > 16)
        if len(xs) == 0:
            raise RuntimeError(f'Empty quadrant for {key} in {sheet_path}')
        rx0, rx1 = max(0, int(xs.min()) - 2), min(sub.shape[1], int(xs.max()) + 3)
        ry0, ry1 = max(0, int(ys.min()) - 2), min(sub.shape[0], int(ys.max()) + 3)
        crop = cleaned[ry0:ry1, rx0:rx1].copy()
        out[key] = crop
        print(f'  extracted[{key:24s}]: crop={crop.shape[1]}x{crop.shape[0]}')
    return out


def normalize_lock_pair_128(locked_crop: np.ndarray, unlocked_crop: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    """Place Locked and Unlocked map stamps on 128x128 RGBA canvases with aligned body baseline & matched body scale!

    Leaves generous 6px outline dilation headroom inside 128x128 (baseline y=115, locked height ~88px matching vanilla map icons!).
    """
    lh, lw = locked_crop.shape[:2]
    uh, uw = unlocked_crop.shape[:2]

    def body_width(im: np.ndarray) -> float:
        h = im.shape[0]
        sub = im[int(h * 0.45):, :, 3] > 32
        xs = np.where(sub.any(axis=0))[0]
        return float(xs.max() - xs.min() + 1) if len(xs) else float(im.shape[1])

    lbw = body_width(locked_crop)
    ubw = body_width(unlocked_crop)

    sc_l = min(84.0 / float(lw), 90.0 / float(lh))
    sc_u_match = sc_l * (lbw / max(ubw, 1.0))
    sc_u = min(sc_u_match, 108.0 / float(uw), 104.0 / float(uh))
    if sc_u < sc_l * 0.86:
        sc_l = sc_u / 0.86

    def place_on_baseline(crop: np.ndarray, sc: float, baseline_y: int = 114) -> np.ndarray:
        ch, cw = crop.shape[:2]
        nw = max(4, int(round(cw * sc)))
        nh = max(4, int(round(ch * sc)))
        resized = np.asarray(Image.fromarray(crop).resize((nw, nh), Image.Resampling.LANCZOS))
        sub_a = resized[int(nh * 0.45):, :, 3] > 32
        xs = np.where(sub_a.any(axis=0))[0]
        body_cx = 0.5 * (float(xs.min()) + float(xs.max())) if len(xs) else nw * 0.5
        ox = int(round(64.0 - body_cx))
        ox = max(6, min(122 - nw, ox))
        oy = max(6, baseline_y - nh)
        canvas = np.zeros((128, 128, 4), dtype=np.uint8)
        canvas[oy:oy + nh, ox:ox + nw] = resized
        return canvas

    return place_on_baseline(locked_crop, sc_l), place_on_baseline(unlocked_crop, sc_u)


def build_white_outline(icon_128: np.ndarray, dilate_px: int = 5) -> np.ndarray:
    """Exact STS2 knockout outline mask: pure white RGB=(255,255,255) + hole-filled dilated silhouette alpha.

    Fills shackle/interior holes cleanly so horizontal dotted paths never poke through the shackle arch!
    """
    a = icon_128[..., 3]
    solid = (a > 24).astype(np.uint8) * 255
    contours, _ = cv2.findContours(solid, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    filled = np.zeros_like(solid)
    cv2.drawContours(filled, contours, -1, 255, thickness=cv2.FILLED)

    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (dilate_px * 2 + 1, dilate_px * 2 + 1))
    dilated = cv2.dilate(filled, k)
    soft = cv2.GaussianBlur(dilated.astype(np.float32), (3, 3), sigmaX=0.8)
    out = np.zeros((128, 128, 4), dtype=np.uint8)
    out[..., :3] = 255
    out[..., 3] = np.clip(soft, 0, 255).astype(np.uint8)
    return out


def verify_shader_contract(name: str, icon_128: np.ndarray) -> dict:
    init_col = np.array([180.0, 157.0, 137.0], dtype=np.float32)
    a = icon_128[..., 3] > 128
    px = icon_128[a, :3].astype(np.float32)
    d = np.linalg.norm((px - init_col) / 255.0, axis=1)
    rep = d < 0.5
    info = {
        'kept_pct': round(float((~rep).mean() * 100.0), 1),
        'replaced_pct': round(float(rep.mean() * 100.0), 1),
        'kept_median_dist': round(float(np.median(d[~rep])), 3) if (~rep).any() else 0.0,
    }
    print(f'  shader[{name:24s}]: kept={info["kept_pct"]:5.1f}% (med_d={info["kept_median_dist"]:.3f}) | replaced={info["replaced_pct"]:5.1f}%')
    return info


def simulate_normal_map_point_shader(icon_rgba: np.ndarray, map_bg_rgb: tuple[int, int, int]) -> np.ndarray:
    init_col = np.array([180.0, 157.0, 137.0], dtype=np.float32) / 255.0
    gray = np.array([0.7451, 0.7451, 0.7451], dtype=np.float32)
    map_col = (np.array(map_bg_rgb, dtype=np.float32) / 255.0) * 0.5 + gray * 0.5
    out = icon_rgba.copy()
    rgb = out[..., :3].astype(np.float32) / 255.0
    diff = np.linalg.norm(rgb - init_col[None, None, :], axis=-1)
    rep = (diff < 0.5) & (out[..., 3] > 0)
    out[rep, :3] = np.clip(map_col * 255.0, 0, 255).astype(np.uint8)
    return out


def sample_map_swatch(map_path: Path, fallback_hex: str, size: tuple[int, int]) -> Image.Image:
    if map_path.exists():
        im = Image.open(map_path).convert('RGB')
        w, h = im.size
        cx, cy = w // 2, h // 2
        sw, sh = min(w - 200, int(size[0] * 1.35)), min(h - 200, int(size[1] * 1.35))
        patch = im.crop((cx - sw // 2, cy - sh // 2, cx + sw // 2, cy + sh // 2))
        return patch.resize(size, Image.Resampling.LANCZOS)
    return Image.new('RGB', size, hex_to_rgb(fallback_hex))


def build(act1_sheet: Path, act2_sheet: Path, act3_sheet: Path, deploy: bool = False) -> None:
    SOURCE_DIR.mkdir(parents=True, exist_ok=True)
    if BUILD_DIR.exists():
        shutil.rmtree(BUILD_DIR)
    BUILD_DIR.mkdir(parents=True, exist_ok=True)
    out_icons_dir = BUILD_DIR / 'icons'
    out_icons_dir.mkdir(parents=True, exist_ok=True)

    for dst_name, src in [
        ('act1_overgrowth_underdocks_mapstamp_raw.jpg', act1_sheet),
        ('act2_hive_depths_mapstamp_raw.jpg', act2_sheet),
        ('act3_glory_journey_mapstamp_raw.jpg', act3_sheet),
    ]:
        dst = SOURCE_DIR / dst_name
        if src.resolve() != dst.resolve():
            shutil.copy2(src, dst)

    raw_crops: dict[str, np.ndarray] = {}
    raw_crops.update(extract_quadrants_2x2(act1_sheet, 'overgrowth', 'underdocks'))
    raw_crops.update(extract_quadrants_2x2(act2_sheet, 'hive', 'things_depths'))
    raw_crops.update(extract_quadrants_2x2(act3_sheet, 'glory', 'things_journey'))

    icons_128: dict[str, np.ndarray] = {}
    outlines_128: dict[str, np.ndarray] = {}
    shader_stats: dict[str, dict] = {}
    for reg, _, _, _, _, _ in REGIONS:
        lk, ulk = normalize_lock_pair_128(raw_crops[f'{reg}_locked'], raw_crops[f'{reg}_unlocked'])
        lk_ol = build_white_outline(lk, dilate_px=5)
        ulk_ol = build_white_outline(ulk, dilate_px=5)
        for st_name, im_arr, ol_arr in [('locked', lk, lk_ol), ('unlocked', ulk, ulk_ol)]:
            key = f'{reg}_{st_name}'
            icons_128[key] = im_arr
            outlines_128[key] = ol_arr
            shader_stats[key] = verify_shader_contract(key, im_arr)
            Image.fromarray(im_arr).save(out_icons_dir / f'crossroad_lock_{key}.png')
            Image.fromarray(ol_arr).save(out_icons_dir / f'crossroad_lock_{key}_outline.png')

    # Load real vanilla Monster & Chest icons for direct 1:1 style harmony comparison on EVERY Act map!
    v_mon = np.asarray(Image.open(VANILLA_REF_ICONS / 'map_monster.png').convert('RGBA')) if (VANILLA_REF_ICONS / 'map_monster.png').exists() else None
    v_mon_ol = np.asarray(Image.open(VANILLA_REF_ICONS / 'map_monster_outline.png').convert('RGBA')) if (VANILLA_REF_ICONS / 'map_monster_outline.png').exists() else None
    v_chs = np.asarray(Image.open(VANILLA_REF_ICONS / 'map_chest.png').convert('RGBA')) if (VANILLA_REF_ICONS / 'map_chest.png').exists() else None
    v_chs_ol = np.asarray(Image.open(VANILLA_REF_ICONS / 'map_chest_outline.png').convert('RGBA')) if (VANILLA_REF_ICONS / 'map_chest_outline.png').exists() else None

    # Build 6-Region Real-Map Visual Audit Sheet (WITH real normal_map_point.gdshader + MapBgColor outline knockout + Vanilla nodes flanking each crossroad!)
    row_h = 152
    board_w = 1040
    board = Image.new('RGBA', (board_w, row_h * len(REGIONS) + 40), (24, 22, 32, 255))
    bdraw = ImageDraw.Draw(board)
    bdraw.text((22, 12), 'Region / Act', fill=(235, 225, 200, 255))
    bdraw.text((205, 12), 'Locked (Shader)', fill=(235, 225, 200, 255))
    bdraw.text((345, 12), 'Unlocked (Shader)', fill=(235, 225, 200, 255))
    bdraw.text((535, 12), '1:1 Locked Between Real Nodes', fill=(235, 225, 200, 255))
    bdraw.text((785, 12), '1:1 Hover & Unlocked', fill=(235, 225, 200, 255))

    for ri, (reg, label, bg_hex, dot_hex, trv_hex, map_path) in enumerate(REGIONS):
        y0 = 36 + ri * row_h
        bg_rgb = hex_to_rgb(bg_hex)
        dot_rgb = hex_to_rgb(dot_hex)
        trv_rgb = hex_to_rgb(trv_hex)
        swatch = sample_map_swatch(map_path, bg_hex, (board_w - 20, row_h - 8)).convert('RGBA')
        board.alpha_composite(swatch, (10, y0))
        d = ImageDraw.Draw(board)
        d.rounded_rectangle([18, y0 + 52, 182, y0 + 94], radius=8, fill=(24, 22, 32, 190))
        d.text((26, y0 + 66), label, fill=(240, 232, 210, 255))

        lk_sh = simulate_normal_map_point_shader(icons_128[f'{reg}_locked'], bg_rgb)
        ulk_sh = simulate_normal_map_point_shader(icons_128[f'{reg}_unlocked'], bg_rgb)
        lk_ol = outlines_128[f'{reg}_locked']
        ulk_ol = outlines_128[f'{reg}_unlocked']

        def composite_node(ic_arr: np.ndarray, ol_arr: np.ndarray, cx: int, cy: int, sz: int, hover: bool = False):
            ol_t = ol_arr.copy()
            if hover:
                ol_t[..., :3] = 255
                ol_t[..., 3] = np.clip(ol_t[..., 3].astype(np.float32) * 0.90, 0, 255).astype(np.uint8)
            else:
                ol_t[..., 0] = bg_rgb[0]; ol_t[..., 1] = bg_rgb[1]; ol_t[..., 2] = bg_rgb[2]
            o_im = Image.fromarray(ol_t).resize((sz, sz), Image.Resampling.LANCZOS)
            i_im = Image.fromarray(ic_arr).resize((sz, sz), Image.Resampling.LANCZOS)
            board.alpha_composite(o_im, (cx - sz // 2, cy - sz // 2))
            board.alpha_composite(i_im, (cx - sz // 2, cy - sz // 2))

        # Col 1 & 2: Full 120px zoomed shader-tested lock + MapBgColor outline
        composite_node(lk_sh, lk_ol, 255, y0 + 72, 116, hover=False)
        composite_node(ulk_sh, ulk_ol, 398, y0 + 72, 116, hover=False)

        # Col 3: REAL 1:1 Crossroad between Vanilla Monster (left) & Vanilla Chest (right)!
        cy = y0 + 72
        lx, mx, rx = 518, 616, 714
        for dx in range(lx + 24, rx - 20, 16):
            d.rounded_rectangle([dx - 4, cy - 2, dx + 4, cy + 2], radius=2, fill=(*dot_rgb, 210))
        if v_mon is not None and v_mon_ol is not None:
            composite_node(simulate_normal_map_point_shader(v_mon, bg_rgb), v_mon_ol, lx, cy, 86, hover=False)
        if v_chs is not None and v_chs_ol is not None:
            composite_node(simulate_normal_map_point_shader(v_chs, bg_rgb), v_chs_ol, rx, cy, 86, hover=False)
        composite_node(lk_sh, lk_ol, mx, cy - 9, 66, hover=False)

        # Col 4: 1:1 Hovered Locked (bright white outline!) + 1:1 Unlocked Open Road!
        hx, ux = 828, 954
        for dx in range(hx - 46, hx + 48, 16):
            d.rounded_rectangle([dx - 4, cy - 2, dx + 4, cy + 2], radius=2, fill=(*dot_rgb, 210))
        composite_node(lk_sh, lk_ol, hx, cy - 9, 76, hover=True)

        for dx in range(ux - 46, ux + 48, 16):
            d.rounded_rectangle([dx - 5, cy - 2, dx + 5, cy + 2], radius=2, fill=(*trv_rgb, 235))
        composite_node(ulk_sh, ulk_ol, ux, cy - 9, 66, hover=False)

    audit_path = BUILD_DIR / 'crossroad_locks_6regions_audit.png'
    board.convert('RGB').save(audit_path)
    print(f'Saved 6-region vanilla-style map audit sheet -> {audit_path}')

    if deploy:
        TARGET_DIR.mkdir(parents=True, exist_ok=True)
        for old in list(TARGET_DIR.glob('*.png')):
            if not (out_icons_dir / old.name).exists():
                old.unlink()
                imp = TARGET_DIR / f'{old.name}.import'
                if imp.exists():
                    imp.unlink()
        for p in sorted(out_icons_dir.glob('*.png')):
            shutil.copy2(p, TARGET_DIR / p.name)

    report = {
        'style': 'Vanilla STS2 NNormalMapPoint 2-color dry-brush map stamp + normal_map_point.gdshader + white knockout _outline',
        'regions': [r[0] for r in REGIONS],
        'total_assets': len(list(out_icons_dir.glob('*.png'))),
        'deployed': deploy,
        'target_dir': str(TARGET_DIR),
        'shader_stats': shader_stats,
        'files': {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(out_icons_dir.glob('*.png'))},
    }
    (BUILD_DIR / 'locks_verification.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    print(f'Built {report["total_assets"]} vanilla-style regional Crossroad lock assets (deployed={deploy})!')


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument('act1_sheet', type=Path)
    ap.add_argument('act2_sheet', type=Path)
    ap.add_argument('act3_sheet', type=Path)
    ap.add_argument('--deploy', action='store_true')
    args = ap.parse_args()
    build(args.act1_sheet, args.act2_sheet, args.act3_sheet, deploy=args.deploy)


if __name__ == '__main__':
    main()
