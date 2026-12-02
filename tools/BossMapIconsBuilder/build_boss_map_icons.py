"""Build & deploy authentic Slay the Spire 2 `352x300` dual-texture Boss Map Icons + Outlines
for Scale Beetle (放缩巨甲虫), Gravetide Slug (墓潮蛞蝓), and Bowlbug Progenitor (盛碗虫祖母).

Exact `sts2-boss-map-art` + `NBossMapPoint.cs` contract:
  - Canvas: 352x300 RGBA (strictly exact on both icon & outline!)
  - Icon (`[id]_boss_icon.png`): RGB=(255, 255, 255) on all pixels + Alpha = crisp comic ink linework
  - Outline (`[id]_boss_icon_outline.png`): RGB=(255, 255, 255) on all pixels + Alpha = 4px disk dilation + fill holes + sigma=0.8 smooth
  - Gravetide Slug also syncs exact 352x300 pre-aligned files into `source_assets/map/gravetide_slug_boss_icon{,_outline}_imagegen.png`
    so `scripts/build_gravetide_ui_assets.py` preserves them 1:1 verbatim on every `build.ps1` run!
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
VANILLA_MAPS = Path(r'D:\Things\Things-Workspace\STS2-V111\images\packed\map\map_bgs')
SOURCE_ARCHIVE = ROOT / 'source_assets/map/boss_redesign_20261130'
BUILD_DIR = ROOT / 'build/boss_map_redesign'
TARGET_MAP_DIR = ROOT / 'images/map'

CANVAS_W = 352
CANVAS_H = 300

BOSS_SPECS = [
    ('scale_beetle',       'Scale Beetle (Act 1 Overgrowth)',    (167, 138, 103), (40, 35, 29), (135, 114, 86), VANILLA_MAPS / 'overgrowth/map_top_overgrowth.png'),
    ('gravetide_slug',     'Gravetide Slug (Act 1 Underdocks)',  (159, 149, 165), (24, 15, 36), (83, 74, 98),   VANILLA_MAPS / 'underdocks/map_top_underdocks.png'),
    ('bowlbug_progenitor', 'Bowlbug Progenitor (Act 2 Hive)',    (155, 149, 98),  (39, 34, 28), (110, 119, 80), VANILLA_MAPS / 'hive/map_top_hive.png'),
]


def convert_ink_to_dual_352x300(raw_path: Path, fit_w: int = 326, fit_h: int = 278) -> tuple[np.ndarray, np.ndarray, dict]:
    """Convert raw black-ink-on-white image to exact STS2 352x300 RGB=255 dual textures (icon + 4px outline)."""
    raw = np.asarray(Image.open(raw_path).convert('RGB'), dtype=np.float32)
    gray = 0.299 * raw[..., 0] + 0.587 * raw[..., 1] + 0.114 * raw[..., 2]

    # Discard subtle JPEG background compression noise (>236 luma) & isolate main ink components
    ink_mask = (gray < 228.0).astype(np.uint8)
    # Remove tiny isolated JPEG dust specks (< 15 px)
    n, lab, st, _ = cv2.connectedComponentsWithStats(ink_mask, 8)
    clean_mask = np.zeros_like(ink_mask, dtype=bool)
    for i in range(1, n):
        if int(st[i, cv2.CC_STAT_AREA]) >= 15:
            clean_mask |= (lab == i)

    ys, xs = np.where(clean_mask)
    if len(xs) == 0:
        raise RuntimeError(f'No ink pixels found in {raw_path}')
    pad = 10
    y0, y1 = max(0, int(ys.min()) - pad), min(raw.shape[0], int(ys.max()) + pad + 1)
    x0, x1 = max(0, int(xs.min()) - pad), min(raw.shape[1], int(xs.max()) + pad + 1)

    cropped_gray = gray[y0:y1, x0:x1].copy()
    # Clean paper outside non-dust components
    crop_mask_dil = cv2.dilate(clean_mask[y0:y1, x0:x1].astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5))) > 0
    cropped_gray[~crop_mask_dil] = 255.0

    ch, cw = cropped_gray.shape
    sc = min(fit_w / float(cw), fit_h / float(ch))
    nw = max(4, int(round(cw * sc)))
    nh = max(4, int(round(ch * sc)))

    resized = np.asarray(
        Image.fromarray(np.clip(cropped_gray, 0, 255).astype(np.uint8), mode='L').resize((nw, nh), Image.Resampling.LANCZOS),
        dtype=np.float32,
    )

    # Map clean white (>=236) -> alpha 0, solid black (<=52) -> alpha 255
    ink_alpha = np.clip((236.0 - resized) / (236.0 - 52.0) * 255.0, 0.0, 255.0)
    ink_alpha[ink_alpha < 8.0] = 0.0

    final_alpha = np.zeros((CANVAS_H, CANVAS_W), dtype=np.float32)
    ox = (CANVAS_W - nw) // 2
    oy = (CANVAS_H - nh) // 2
    final_alpha[oy:oy + nh, ox:ox + nw] = ink_alpha

    # 1. Official Game Icon: RGB=(255,255,255) on ALL pixels + Alpha linework
    icon_rgba = np.full((CANVAS_H, CANVAS_W, 4), 255, dtype=np.uint8)
    icon_rgba[..., 3] = np.round(final_alpha).astype(np.uint8)

    # 2. Official Game Outline: 4px circular disk dilation + fill holes + sigma=0.8 smooth + RGB=(255,255,255)
    binary_body = (final_alpha > 15.0).astype(np.uint8) * 255
    yy, xx = np.ogrid[-4:5, -4:5]
    disk = ((xx * xx + yy * yy) <= 16).astype(np.uint8)
    dilated = cv2.dilate(binary_body, disk)
    contours, _ = cv2.findContours(dilated, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    filled_u8 = np.zeros_like(dilated)
    cv2.drawContours(filled_u8, contours, -1, 255, thickness=cv2.FILLED)
    filled = filled_u8 > 0
    smooth = cv2.GaussianBlur(filled.astype(np.float32), (5, 5), sigmaX=0.8)
    outline_alpha = np.clip(smooth * 255.0 * 1.4, 0.0, 255.0)

    outline_rgba = np.full((CANVAS_H, CANVAS_W, 4), 255, dtype=np.uint8)
    outline_rgba[..., 3] = np.round(outline_alpha).astype(np.uint8)

    # Compute white paper ratio inside filled silhouette (target: 55%..82% open white space!)
    body_px = int(filled.sum())
    ink_px = int((final_alpha > 128).sum())
    ink_fill_pct = round(100.0 * ink_px / max(body_px, 1), 1)
    paper_open_pct = round(100.0 - ink_fill_pct, 1)
    metrics = {
        'fitted_size': [nw, nh],
        'aspect_ratio_w_over_h': round(nw / max(float(nh), 1.0), 3),
        'canvas_coverage_pct': round(100.0 * body_px / float(CANVAS_W * CANVAS_H), 1),
        'ink_fill_inside_silhouette_pct': ink_fill_pct,
        'open_paper_inside_silhouette_pct': paper_open_pct,
        'rgb_all_255': bool((icon_rgba[..., :3] == 255).all() and (outline_rgba[..., :3] == 255).all()),
    }
    return icon_rgba, outline_rgba, metrics


def composite_tinted_boss(canvas_rgba: Image.Image, icon_rgba: np.ndarray, ol_rgba: np.ndarray, bg_rgb: tuple[int, int, int], ink_rgb: tuple[int, int, int], xy: tuple[int, int]) -> None:
    """Exact NBossMapPoint.cs SelfModulate multiplication simulation."""
    for src, col in [(ol_rgba, bg_rgb), (icon_rgba, ink_rgb)]:
        arr = src.astype(np.float32)
        arr[..., 0] *= col[0] / 255.0
        arr[..., 1] *= col[1] / 255.0
        arr[..., 2] *= col[2] / 255.0
        canvas_rgba.alpha_composite(Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8)), xy)


def build(scale_raw: Path | None, gravetide_raw: Path | None, bowlbug_raw: Path | None, deploy: bool = False) -> None:
    SOURCE_ARCHIVE.mkdir(parents=True, exist_ok=True)
    BUILD_DIR.mkdir(parents=True, exist_ok=True)
    out_dir = BUILD_DIR / 'icons'
    out_dir.mkdir(parents=True, exist_ok=True)

    raw_map: dict[str, Path] = {}
    if scale_raw: raw_map['scale_beetle'] = scale_raw
    if gravetide_raw: raw_map['gravetide_slug'] = gravetide_raw
    if bowlbug_raw: raw_map['bowlbug_progenitor'] = bowlbug_raw
    if not raw_map:
        raise RuntimeError('Provide at least one raw icon path')

    active_specs = [s for s in BOSS_SPECS if s[0] in raw_map]

    # Snapshot BEFORE icons from images/map/ before overwriting (for clean side-by-side comparison!)
    before_cache: dict[str, tuple[np.ndarray, np.ndarray]] = {}
    before_dir = BUILD_DIR / 'before_backup'
    before_dir.mkdir(parents=True, exist_ok=True)
    for slug, _, _, _, _, _ in active_specs:
        ic_p = TARGET_MAP_DIR / f'{slug}_boss_icon.png'
        ol_p = TARGET_MAP_DIR / f'{slug}_boss_icon_outline.png'
        bk_ic = before_dir / f'{slug}_boss_icon.png'
        bk_ol = before_dir / f'{slug}_boss_icon_outline.png'
        if not bk_ic.exists() and ic_p.exists():
            shutil.copy2(ic_p, bk_ic)
        if not bk_ol.exists() and ol_p.exists():
            shutil.copy2(ol_p, bk_ol)
        if bk_ic.exists() and bk_ol.exists():
            before_cache[slug] = (
                np.asarray(Image.open(bk_ic).convert('RGBA')),
                np.asarray(Image.open(bk_ol).convert('RGBA')),
            )

    new_icons: dict[str, tuple[np.ndarray, np.ndarray]] = {}
    all_metrics: dict[str, dict] = {}
    for slug, _, _, _, _, _ in active_specs:
        src = raw_map[slug]
        archived = SOURCE_ARCHIVE / f'{slug}_boss_icon_raw{src.suffix.lower()}'
        if src.resolve() != archived.resolve():
            shutil.copy2(src, archived)

        ic, ol, m = convert_ink_to_dual_352x300(src)
        new_icons[slug] = (ic, ol)
        all_metrics[slug] = m
        Image.fromarray(ic).save(out_dir / f'{slug}_boss_icon.png')
        Image.fromarray(ol).save(out_dir / f'{slug}_boss_icon_outline.png')
        print(f'  built[{slug:18s}]: fitted={m["fitted_size"]} coverage={m["canvas_coverage_pct"]}% open_paper={m["open_paper_inside_silhouette_pct"]}% rgb255={m["rgb_all_255"]}')

    # Build BEFORE vs AFTER visual audit sheet on each boss's ACTUAL Act map background!
    W = len(active_specs) * 392 + 24
    H = 2 * 356 + 44
    board = Image.new('RGB', (W, H), (22, 20, 28))
    bdraw = ImageDraw.Draw(board)
    bdraw.text((20, 12), 'Row 1: BEFORE (Old Map Icons)   |   Row 2: AFTER (New 352x300 STS2 Comic Ink Boss Icons + 4px Knockout Outlines)', fill=(240, 232, 210))

    for col_i, (slug, title, bg_rgb, trv_rgb, unt_rgb, map_path) in enumerate(active_specs):
        x0 = 16 + col_i * 392
        for row_i, mode in enumerate(['BEFORE', 'AFTER']):
            y0 = 40 + row_i * 356
            if map_path.exists():
                m_im = Image.open(map_path).convert('RGB')
                mw, mh = m_im.size
                patch = m_im.crop((mw // 2 - 280, 120, mw // 2 + 280, 620)).resize((380, 344), Image.Resampling.LANCZOS).convert('RGBA')
            else:
                patch = Image.new('RGBA', (380, 344), (*bg_rgb, 255))
            pd = ImageDraw.Draw(patch)
            for sx in (110, 190, 270):
                for t in np.linspace(0.0, 1.0, 10):
                    px = int(round(sx + (190 - sx) * t))
                    py = int(round(335 - 150 * t))
                    pd.ellipse([px - 4, py - 4, px + 4, py + 4], fill=(*unt_rgb, 210))
            if mode == 'BEFORE' and slug in before_cache:
                bic, bol = before_cache[slug]
                if bic.shape[:2] != (CANVAS_H, CANVAS_W):
                    sc = min(CANVAS_W / bic.shape[1], CANVAS_H / bic.shape[0])
                    nw, nh = int(bic.shape[1] * sc), int(bic.shape[0] * sc)
                    bic = np.asarray(Image.fromarray(bic).resize((nw, nh), Image.Resampling.LANCZOS))
                    bol = np.asarray(Image.fromarray(bol).resize((nw, nh), Image.Resampling.LANCZOS))
                    c_ic = np.zeros((CANVAS_H, CANVAS_W, 4), dtype=np.uint8)
                    c_ol = np.zeros((CANVAS_H, CANVAS_W, 4), dtype=np.uint8)
                    c_ic[(CANVAS_H - nh) // 2:(CANVAS_H - nh) // 2 + nh, (CANVAS_W - nw) // 2:(CANVAS_W - nw) // 2 + nw] = bic
                    c_ol[(CANVAS_H - nh) // 2:(CANVAS_H - nh) // 2 + nh, (CANVAS_W - nw) // 2:(CANVAS_W - nw) // 2 + nw] = bol
                    bic, bol = c_ic, c_ol
                composite_tinted_boss(patch, bic, bol, bg_rgb, trv_rgb, (14, 28))
            else:
                nic, nol = new_icons[slug]
                composite_tinted_boss(patch, nic, nol, bg_rgb, trv_rgb, (14, 28))
            pd.rounded_rectangle([8, 6, 372, 28], radius=5, fill=(22, 20, 28, 190))
            pd.text((14, 10), f'{mode}: {title}', fill=(242, 234, 214, 255))
            board.paste(patch.convert('RGB'), (x0, y0))

    audit_path = BUILD_DIR / 'boss_icons_before_after_audit.png'
    board.save(audit_path)
    print(f'Saved BEFORE vs AFTER audit sheet -> {audit_path}')

    if deploy:
        TARGET_MAP_DIR.mkdir(parents=True, exist_ok=True)
        for slug in raw_map:
            for suf in ('_boss_icon.png', '_boss_icon_outline.png'):
                shutil.copy2(out_dir / f'{slug}{suf}', TARGET_MAP_DIR / f'{slug}{suf}')
        if 'gravetide_slug' in raw_map:
            gt_src_dir = ROOT / 'source_assets/map'
            gt_src_dir.mkdir(parents=True, exist_ok=True)
            shutil.copy2(out_dir / 'gravetide_slug_boss_icon.png', gt_src_dir / 'gravetide_slug_boss_icon_imagegen.png')
            shutil.copy2(out_dir / 'gravetide_slug_boss_icon_outline.png', gt_src_dir / 'gravetide_slug_boss_icon_outline_imagegen.png')
            print('Synced Gravetide Slug ImageGen sources for build_gravetide_ui_assets.py!')

    report = {
        'deployed': deploy,
        'built_slugs': list(raw_map.keys()),
        'metrics': all_metrics,
        'files': {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(out_dir.glob('*.png'))},
    }
    (BUILD_DIR / 'verification.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    print(f'Built {len(raw_map) * 2} boss map icon/outline PNGs (deployed={deploy})!')


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument('--scale', type=Path, default=None)
    ap.add_argument('--gravetide', type=Path, default=None)
    ap.add_argument('--bowlbug', type=Path, default=None)
    ap.add_argument('--deploy', action='store_true')
    args = ap.parse_args()
    build(args.scale, args.gravetide, args.bowlbug, deploy=args.deploy)


if __name__ == '__main__':
    main()
