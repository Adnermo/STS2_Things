#!/usr/bin/env python3
"""Deterministic asset baker for the Act 3 Journey Vintage Coastal Train (老式列车 · 海滨路段) V2 eerie Spire sea scenery.

Builds 3 ultrawide mathematically horizontally-seamless RGBA parallax maritime strips from 11 bespoke
Slay the Spire 2 (Mega Crit) lineless matte-gouache eerie/arcane sea wonders:
  1. `journey_train_coastal_horizon.png` (6144x384, 16.0:1, ~72%+ open misty horizon):
       4 colossal distant Spire horizon megastructures:
       - The Sundered Levitating Spire & Broken Halo (`#FF00FF`)
       - The Drowned Veiled Colossus & Obsidian Needles (`#FF00FF`)
       - The Abyssal Hollow-Spire Cathedral (`#FF00FF`)
       - The Levitating Fractured Monolith Sphere (`#00FF00`)
  2. `journey_train_coastal_mid.png` (6144x384, 16.0:1, ~76%+ open shimmering ocean):
       4 mid-distant surreal Spire sea anomalies:
       - The Tilted Drowning Hollow-Eye Beacon (`#FF00FF`)
       - The Twin Sea-Rift Monolith Gates (`#00FF00`)
       - The Drowned Circle of Spiral Rune Menhirs (`#FF00FF`)
       - The Upside-Down Levitating Obsidian Obelisk (`#FF00FF`)
  3. `journey_train_coastal_near.png` (6144x384, 16.0:1, ~89%+ open sparkling ocean):
       3 sparse lonely outer-sea Spire relics:
       - The Sunken Three-Eyed Sea Cairn & Spectral Flame (`#FF00FF`)
       - The Hovering Fractured Arcane Polyhedron (`#00FF00`)
       - The Emerging Monolithic Stone Hand of the Ancients (`#FF00FF`)

Waterline contract (exact match with `shaders/backgrounds/train_ocean_backdrop.gdshader`):
  - Every monument's horizontal waterline base is precisely grounded at `WATERLINE_V = 0.94` (row 361/384),
    leaving a 23px clean transparent safety buffer (`v = 0.94..1.00`) so GPU mipmap levels never wrap-bleed,
    while allowing the shader to render exact vertically-mirrored rippled water reflections and painterly
    lapping seafoam flecks strictly where each monument meets the ocean.
"""

from __future__ import annotations

import glob
import shutil
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
SRC_DIR = ROOT / "source_assets" / "backgrounds" / "journey_train"
OUT_DIR = ROOT / "images" / "rooms" / "journey_train"
BRAIN_DIR = Path(r"C:\Users\adner\.gemini\antigravity\brain\61228bbe-2d9b-42ad-922a-ec443fb2b252")
AUDIT_DIR = BRAIN_DIR / "scratch" / "coastal_scenery_audit"

STRIP_H = 384
WATERLINE_V = 0.94
WATERLINE_Y = int(round(STRIP_H * WATERLINE_V))  # 361px

HORIZON_W = 6144  # 16.0:1 -> exact 1:1 isotropic at dy=0.172, u_scale=0.7287
MID_W = 6144      # 16.0:1 -> exact 1:1 isotropic at dy=0.178, u_scale=0.7041
NEAR_W = 6144     # 16.0:1 -> exact 1:1 isotropic at dy=0.164, u_scale=0.7642


def resolve_raw(archive_name: str, brain_pattern: str) -> Path:
    """Resolve the specified raw painting from BRAIN_DIR (archiving into source_assets/) or archived source_assets/."""
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    dst = SRC_DIR / archive_name
    direct = BRAIN_DIR / brain_pattern
    if direct.is_file():
        shutil.copy2(direct, dst)
        return dst
    matches = sorted(
        (Path(p) for p in glob.glob(str(BRAIN_DIR / f"{brain_pattern}*")) if Path(p).is_file()),
        key=lambda p: p.stat().st_mtime,
        reverse=True,
    )
    if matches:
        shutil.copy2(matches[0], dst)
        return dst
    if dst.is_file():
        return dst
    raise FileNotFoundError(f"Missing raw coastal painting: {brain_pattern} in {BRAIN_DIR} or {dst}")


def measure_chroma_key(rgb: np.ndarray, key_mode: str) -> np.ndarray:
    h, w, _ = rgb.shape
    strips = np.concatenate(
        [
            rgb[: max(8, h // 18), :, :].reshape(-1, 3),
            rgb[h - max(8, h // 18) :, :, :].reshape(-1, 3),
            rgb[:, : max(8, w // 24), :].reshape(-1, 3),
            rgb[:, w - max(8, w // 24) :, :].reshape(-1, 3),
        ],
        axis=0,
    )
    r, g, b = strips[:, 0], strips[:, 1], strips[:, 2]
    if key_mode == "green":
        excess = g - np.maximum(r, b)
        fallback = np.array([0.0, 255.0, 0.0], dtype=np.float32)
    else:
        excess = np.minimum(r, b) - g
        fallback = np.array([255.0, 0.0, 255.0], dtype=np.float32)
    sel = excess > 85.0
    if np.count_nonzero(sel) >= 64:
        return np.median(strips[sel], axis=0).astype(np.float32)
    return fallback


def _norm_blur(arr_rgb: np.ndarray, arr_w: np.ndarray, radius: float) -> tuple[np.ndarray, np.ndarray]:
    br = np.asarray(
        Image.fromarray(np.clip(arr_rgb, 0, 255).astype(np.uint8), mode="RGB").filter(
            ImageFilter.GaussianBlur(radius=radius)
        ),
        dtype=np.float32,
    )
    bw = (
        np.asarray(
            Image.fromarray(np.clip(arr_w * 255.0, 0, 255).astype(np.uint8), mode="L").filter(
                ImageFilter.GaussianBlur(radius=radius)
            ),
            dtype=np.float32,
        )
        / 255.0
    )
    return br, bw


def extract_chroma_optical_rgba(
    rgb: np.ndarray,
    key_mode: str = "magenta",
) -> tuple[np.ndarray, dict]:
    """Closed-form optical chroma-key extraction (`magenta` #FF00FF or `green` #00FF00) + interior RGB bleed."""
    h, w, _ = rgb.shape
    key = measure_chroma_key(rgb, key_mode)
    r, g, b = rgb[:, :, 0], rgb[:, :, 1], rgb[:, :, 2]

    if key_mode == "green":
        key_excess = g - np.maximum(r, b)
        key_ex_ref = max(float(key[1] - max(key[0], key[2])), 180.0)
    else:
        key_excess = np.minimum(r, b) - g
        key_ex_ref = max(float(min(key[0], key[2]) - key[1]), 180.0)

    dist_key = np.sqrt((r - key[0]) ** 2 + (g - key[1]) ** 2 + (b - key[2]) ** 2)

    pure_bg = (key_excess > 112.0) & (dist_key < 130.0)
    ext = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()

    for x in range(w):
        if pure_bg[0, x] and not ext[0, x]:
            ext[0, x] = True
            q.append((0, x))
        if pure_bg[h - 1, x] and not ext[h - 1, x]:
            ext[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        for x in (0, w - 1):
            if pure_bg[y, x] and not ext[y, x]:
                ext[y, x] = True
                q.append((y, x))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not ext[ny, nx]:
                if (key_excess[ny, nx] > 82.0) and (dist_key[ny, nx] < 148.0):
                    ext[ny, nx] = True
                    q.append((ny, nx))

    # Knock out interior hollow arch / halo gap / porous spire openings cleanly
    internal_gaps = (key_excess > 102.0) & (dist_key < 134.0) & (~ext)
    is_bg = ext | internal_gaps

    bg_dil = (
        np.asarray(
            Image.fromarray((is_bg.astype(np.uint8) * 255), mode="L").filter(ImageFilter.MaxFilter(7)),
            dtype=np.uint8,
        )
        > 128
    )
    fringe = bg_dil & (~is_bg)

    bg_frac = np.clip((key_excess - 10.0) / (key_ex_ref * 0.68), 0.0, 1.0)
    alpha = np.where(is_bg, 0.0, 1.0).astype(np.float32)
    alpha = np.where(fringe, np.clip(1.0 - bg_frac, 0.0, 1.0), alpha)

    sub_thresh = 30.0
    sub_key = (~is_bg) & (~fringe) & (key_excess > sub_thresh)
    if np.any(sub_key):
        sub_a = np.clip(1.0 - (key_excess - 16.0) / (key_ex_ref * 0.60), 0.0, 1.0)
        alpha = np.where(sub_key, np.minimum(alpha, sub_a), alpha)

    clean_interior = (alpha > 0.96) & (key_excess < 14.0)
    clean_rgb = np.where(clean_interior[:, :, None], rgb, 0.0)
    clean_w = clean_interior.astype(np.float32)

    br1, bw1 = _norm_blur(clean_rgb, clean_w, 2.2)
    br2, bw2 = _norm_blur(clean_rgb, clean_w, 8.0)
    est_rgb = np.where(
        bw1[:, :, None] > 0.03,
        br1 / np.maximum(bw1[:, :, None], 0.03),
        np.where(bw2[:, :, None] > 0.01, br2 / np.maximum(bw2[:, :, None], 0.01), rgb),
    )

    denom = np.maximum(alpha[:, :, None], 0.22)
    recovered = np.clip((rgb - (1.0 - alpha[:, :, None]) * key[None, None, :]) / denom, 0.0, 255.0)
    rec_r, rec_g, rec_b = recovered[:, :, 0], recovered[:, :, 1], recovered[:, :, 2]
    if key_mode == "green":
        rec_ex = np.maximum(0.0, rec_g - np.maximum(rec_r, rec_b) - 4.0)
        recovered[:, :, 1] = np.clip(rec_g - rec_ex * 0.92, 0.0, 255.0)
    else:
        rec_ex = np.maximum(0.0, np.minimum(rec_r, rec_b) - rec_g - 4.0)
        recovered[:, :, 0] = np.clip(rec_r - rec_ex * 0.86, 0.0, 255.0)
        recovered[:, :, 2] = np.clip(rec_b - rec_ex * 0.86, 0.0, 255.0)

    needs_clean = (~clean_interior) & (alpha > 0.004)
    mix_rec = np.clip((alpha - 0.35) / 0.55, 0.0, 1.0)[:, :, None] * 0.50
    rim_rgb = recovered * mix_rec + est_rgb * (1.0 - mix_rec)
    out_rgb = np.where(clean_interior[:, :, None], rgb, np.where(needs_clean[:, :, None], rim_rgb, est_rgb))

    # Strict rim & residual chroma despill while preserving genuine interior tones (plum/emerald/violet)
    o_r, o_g, o_b = out_rgb[:, :, 0], out_rgb[:, :, 1], out_rgb[:, :, 2]
    if key_mode == "green":
        o_ex = np.maximum(0.0, o_g - np.maximum(o_r, o_b) - 2.0)
        rim_or_bright_green = (~clean_interior) | (o_ex > 12.0)
        o_ex = np.where(rim_or_bright_green, o_ex, 0.0)
        if np.any(o_ex > 0.0):
            out_rgb[:, :, 1] = np.clip(o_g - o_ex * 0.96, 0.0, 255.0)
    else:
        o_ex = np.maximum(0.0, np.minimum(o_r, o_b) - o_g - 2.0)
        bright_pink = (~clean_interior) | (o_ex > 14.0) | ((o_r > 165.0) & (o_b > 165.0))
        o_ex = np.where(bright_pink, o_ex, 0.0)
        if np.any(o_ex > 0.0):
            out_rgb[:, :, 0] = np.clip(o_r - o_ex * 0.90, 0.0, 255.0)
            out_rgb[:, :, 2] = np.clip(o_b - o_ex * 0.78, 0.0, 255.0)
        # Prevent green overshoot on despilled pale-gold/bone rim pixels
        rim_zone = (~clean_interior) & (alpha > 0.01)
        if np.any(rim_zone):
            max_rb = np.maximum(out_rgb[:, :, 0], out_rgb[:, :, 2])
            excess_g = np.maximum(0.0, out_rgb[:, :, 1] - max_rb - 6.0)
            # Only clamp if NOT genuine cyan/turquoise glow (where B is high too)
            is_pale_warm = out_rgb[:, :, 0] > out_rgb[:, :, 2] * 0.92
            out_rgb[:, :, 1] = np.where(
                rim_zone & is_pale_warm,
                np.clip(out_rgb[:, :, 1] - excess_g * 0.80, 0.0, 255.0),
                out_rgb[:, :, 1],
            )

    alpha_soft = (
        np.asarray(
            Image.fromarray(np.clip(alpha * 255.0, 0, 255).astype(np.uint8), mode="L").filter(
                ImageFilter.GaussianBlur(radius=0.38)
            ),
            dtype=np.float32,
        )
        / 255.0
    )
    alpha = np.where(is_bg & (alpha_soft < 0.08), 0.0, alpha_soft)
    alpha = np.where(alpha < 0.02, 0.0, alpha)

    rgba = np.dstack(
        [
            np.clip(out_rgb, 0.0, 255.0).astype(np.float32),
            np.clip(alpha * 255.0, 0.0, 255.0).astype(np.float32),
        ]
    )
    stats = {
        "key_mode": key_mode,
        "key_rgb": [round(float(c), 1) for c in key],
        "open_pct": round(float((alpha < 0.1).mean() * 100.0), 1),
    }
    return rgba, stats


def clean_stray_artifacts(rgba: np.ndarray, min_area: int = 24, min_height: int = 3) -> np.ndarray:
    """Remove only JPEG dust specks and 1-3px flat guide lines while preserving ALL floating shards,
    flame sparks, and thin hanging golden charms."""
    out = rgba.copy()
    h, w, _ = out.shape
    mask = out[:, :, 3] > 24.0
    visited = np.zeros((h, w), dtype=bool)
    for y in range(h):
        for x in range(w):
            if mask[y, x] and not visited[y, x]:
                comp: list[tuple[int, int]] = []
                q: deque[tuple[int, int]] = deque([(y, x)])
                visited[y, x] = True
                y_min = y_max = y
                x_min = x_max = x
                while q:
                    cy, cx = q.popleft()
                    comp.append((cy, cx))
                    if cy < y_min:
                        y_min = cy
                    if cy > y_max:
                        y_max = cy
                    if cx < x_min:
                        x_min = cx
                    if cx > x_max:
                        x_max = cx
                    for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                        if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not visited[ny, nx]:
                            visited[ny, nx] = True
                            q.append((ny, nx))
                comp_h = y_max - y_min + 1
                comp_w = x_max - x_min + 1
                is_thin_guide_line = comp_h <= 4 and comp_w >= 40
                if len(comp) < min_area or comp_h < min_height or is_thin_guide_line:
                    for cy, cx in comp:
                        out[cy, cx, 3] = 0.0
    return out


def extrapolate_outer_rgb(rgb: np.ndarray, alpha_01: np.ndarray) -> np.ndarray:
    """Propagate clean opaque interior RGB outward into all transparent pixels so GPU mipmaps never halo."""
    clean = alpha_01 > 0.86
    c_rgb = np.where(clean[:, :, None], rgb, 0.0)
    c_w = clean.astype(np.float32)

    br1, bw1 = _norm_blur(c_rgb, c_w, 2.5)
    br2, bw2 = _norm_blur(c_rgb, c_w, 10.0)
    est = np.where(
        bw1[:, :, None] > 0.02,
        br1 / np.maximum(bw1[:, :, None], 0.02),
        np.where(bw2[:, :, None] > 0.01, br2 / np.maximum(bw2[:, :, None], 0.01), rgb),
    )
    return np.where(alpha_01[:, :, None] > 0.14, rgb, est)


def resize_rgba_clean(rgb: np.ndarray, alpha_01: np.ndarray, target_w: int, target_h: int) -> np.ndarray:
    im_rgb = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), mode="RGB").resize(
        (target_w, target_h), Image.Resampling.LANCZOS
    )
    im_a = Image.fromarray(np.clip(alpha_01 * 255.0, 0, 255).astype(np.uint8), mode="L").resize(
        (target_w, target_h), Image.Resampling.LANCZOS
    )
    return np.dstack([np.asarray(im_rgb, dtype=np.float32), np.asarray(im_a, dtype=np.float32)])


def extract_and_fit_monument(
    archive_name: str,
    brain_pattern: str,
    target_h_px: int,
    max_w_px: int,
    key_mode: str = "magenta",
    flip_horizontal: bool = False,
    sink_bottom_frac: float = 0.0,
) -> tuple[np.ndarray, dict]:
    """Extract a single eerie STS2 monument cleanly on RGBA, trim tight, isotropically scale, and align bottom to waterline."""
    src = resolve_raw(archive_name, brain_pattern)
    im = Image.open(src).convert("RGB")
    if flip_horizontal:
        im = im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    rgb = np.asarray(im, dtype=np.float32)

    rgba, st = extract_chroma_optical_rgba(rgb, key_mode=key_mode)
    rgba = clean_stray_artifacts(rgba, min_area=24, min_height=3)

    solid = rgba[:, :, 3] > 32.0
    ys, xs = np.nonzero(solid)
    if len(xs) == 0:
        raise RuntimeError(f"Empty alpha cutout for {archive_name} ({src})")
    y0 = max(0, int(ys.min()) - 2)
    y1 = min(rgba.shape[0], int(ys.max()) + 1)
    x0 = max(0, int(xs.min()) - 2)
    x1 = min(rgba.shape[1], int(xs.max()) + 3)
    crop = rgba[y0:y1, x0:x1, :].copy()

    # Optional clean flat waterline sink (e.g. for curved stone ring base of h4_monolith_orrery)
    if sink_bottom_frac > 0.001:
        cut_rows = int(round(crop.shape[0] * sink_bottom_frac))
        if crop.shape[0] > cut_rows + 48:
            crop = crop[: crop.shape[0] - cut_rows, :, :]

    ch, cw, _ = crop.shape
    scale = min(target_h_px / float(ch), max_w_px / float(cw))
    nw = max(16, int(round(cw * scale)))
    nh = max(16, int(round(ch * scale)))

    crop_rgb = extrapolate_outer_rgb(crop[:, :, :3], crop[:, :, 3] / 255.0)
    fitted = resize_rgba_clean(crop_rgb, crop[:, :, 3] / 255.0, target_w=nw, target_h=nh)

    if nh >= 6:
        fitted[nh - 1, :, 3] *= 0.85

    st["src"] = src.name
    st["fitted_size"] = [nw, nh]
    return fitted, st


def compose_monument_strip(
    canvas_w: int,
    placements: list[tuple[str, np.ndarray, int, int]],
) -> tuple[np.ndarray, dict]:
    """Composite isolated monuments onto a seamless wrap-around strip grounded cleanly at `WATERLINE_Y`."""
    dst_rgb = np.zeros((STRIP_H, canvas_w, 3), dtype=np.float32)
    dst_a = np.zeros((STRIP_H, canvas_w, 1), dtype=np.float32)

    placed_boxes: list[dict] = []
    for label, mon, center_x, dy in placements:
        mh, mw, _ = mon.shape
        x0 = center_x - mw // 2
        y_bot = min(STRIP_H - 4, WATERLINE_Y + dy)
        y_top = y_bot - mh

        src_y0 = max(0, -y_top)
        dst_y0 = max(0, y_top)
        take_h = min(mh - src_y0, STRIP_H - dst_y0)
        if take_h <= 0:
            continue

        xs = (np.arange(mw) + x0) % canvas_w
        sa = (mon[src_y0 : src_y0 + take_h, :, 3:4] / 255.0).astype(np.float32)
        srgb = mon[src_y0 : src_y0 + take_h, :, :3].astype(np.float32)

        da = dst_a[dst_y0 : dst_y0 + take_h, xs, :]
        drgb = dst_rgb[dst_y0 : dst_y0 + take_h, xs, :]

        out_a = sa + da * (1.0 - sa)
        out_p = srgb * sa + drgb * da * (1.0 - sa)
        out_rgb = np.where(out_a > 0.004, out_p / np.maximum(out_a, 0.004), np.where(sa > da, srgb, drgb))

        dst_rgb[dst_y0 : dst_y0 + take_h, xs, :] = out_rgb
        dst_a[dst_y0 : dst_y0 + take_h, xs, :] = out_a
        placed_boxes.append({"label": label, "x0": x0, "x1": x0 + mw, "y0": dst_y0, "y1": dst_y0 + take_h})

    dst_a[WATERLINE_Y + 6 :, :, :] = 0.0

    final_rgb = extrapolate_outer_rgb(dst_rgb, dst_a[:, :, 0])
    out = np.dstack(
        [
            np.clip(final_rgb, 0.0, 255.0).astype(np.uint8),
            np.clip(dst_a[:, :, 0] * 255.0, 0.0, 255.0).astype(np.uint8),
        ]
    )

    a_01 = out[:, :, 3].astype(np.float32) / 255.0
    rgb_f = out[:, :, :3].astype(np.float32)
    col_occ = (a_01[:WATERLINE_Y, :] > 0.15).any(axis=0)
    resid_mag = int(
        np.count_nonzero((a_01 > 0.25) & ((np.minimum(rgb_f[:, :, 0], rgb_f[:, :, 2]) - rgb_f[:, :, 1]) > 42.0) & (rgb_f[:, :, 0] > 180.0))
    )
    resid_grn = int(
        np.count_nonzero((a_01 > 0.25) & ((rgb_f[:, :, 1] - np.maximum(rgb_f[:, :, 0], rgb_f[:, :, 2])) > 38.0))
    )
    stats = {
        "size": [canvas_w, STRIP_H],
        "open_horiz_pct": round(float((~col_occ).mean() * 100.0), 1),
        "solid_px_pct": round(float((a_01 > 0.90).mean() * 100.0), 1),
        "resid_mag_px": resid_mag,
        "resid_grn_px": resid_grn,
        "boxes": placed_boxes,
    }
    return out, stats


def write_import_sidecar(png_path: Path) -> None:
    imp = png_path.with_suffix(png_path.suffix + ".import")
    if imp.is_file():
        txt = imp.read_text(encoding="utf-8")
        txt = txt.replace("mipmaps/generate=false", "mipmaps/generate=true")
        txt = txt.replace("process/fix_alpha_border=true", "process/fix_alpha_border=false")
        imp.write_text(txt, encoding="utf-8")


def build_audit_sheet(layer_outputs: list[tuple[str, Image.Image, dict]]) -> Path:
    """Build a visual inspection sheet showing 2x horizontal tile of each layer + simulated eerie Spire ocean composite."""
    tile_w, tile_h = 960, 190
    row_h = tile_h + 44
    comp_w = tile_w * 2
    comp_h = int(round(comp_w / (2.13333 / 0.50)))  # 450px
    sheet_w = comp_w + 24
    sheet_h = row_h * len(layer_outputs) + comp_h + 62
    sheet = Image.new("RGBA", (sheet_w, sheet_h), (10, 18, 30, 255))
    draw = ImageDraw.Draw(sheet)

    yy = np.linspace(0.0, 1.0, tile_h, dtype=np.float32)[:, None]
    sky_bg = np.zeros((tile_h, comp_w, 4), dtype=np.uint8)
    sky_bg[:, :, 0] = np.clip(22.0 + 112.0 * yy, 0, 255).astype(np.uint8)
    sky_bg[:, :, 1] = np.clip(58.0 + 124.0 * yy, 0, 255).astype(np.uint8)
    sky_bg[:, :, 2] = np.clip(110.0 + 98.0 * yy, 0, 255).astype(np.uint8)
    sky_bg[:, :, 3] = 255
    sky_im = Image.fromarray(sky_bg, mode="RGBA")

    y_cur = 12
    for name, im, st in layer_outputs:
        draw.text(
            (14, y_cur),
            f"V2 {name.upper()} 2x Seamless Tile ({im.size[0]}x{im.size[1]}, seam x={12 + tile_w}) | "
            f"open_horiz={st['open_horiz_pct']}% solid={st['solid_px_pct']}% mag={st['resid_mag_px']} grn={st['resid_grn_px']}",
            fill=(210, 236, 250, 255),
        )
        band = sky_im.copy()
        t_im = im.resize((tile_w, tile_h), Image.Resampling.LANCZOS)
        band.alpha_composite(t_im, (0, 0))
        band.alpha_composite(t_im, (tile_w, 0))
        wl_y = int(round(tile_h * WATERLINE_V))
        bdraw = ImageDraw.Draw(band)
        bdraw.line([(0, wl_y), (comp_w, wl_y)], fill=(120, 235, 240, 180), width=1)
        sheet.alpha_composite(band, (12, y_cur + 24))
        draw.line([(12 + tile_w, y_cur + 18), (12 + tile_w, y_cur + 24 + tile_h)], fill=(235, 200, 110, 210), width=2)
        y_cur += row_h

    draw.text(
        (14, y_cur),
        "V2 EERIE SPIRE OCEAN COMPOSITE (1:1 Isotropic 32:15 Geometry | Cyan=Intact Sill 0.341, Gold=Ruined Rail 0.448)",
        fill=(240, 224, 175, 255),
    )
    yy_c = np.linspace(0.0, 0.50, comp_h, dtype=np.float32)[:, None]
    xx_c = np.linspace(0.0, 1.0, comp_w, dtype=np.float32)[None, :]
    sea_h = 0.224
    sky_t = np.clip(yy_c / sea_h, 0.0, 1.0)
    sea_t = np.clip((yy_c - sea_h) / (0.50 - sea_h), 0.0, 1.0)
    is_sea = (yy_c > sea_h).astype(np.float32)

    bg = np.zeros((comp_h, comp_w, 4), dtype=np.uint8)
    wave = 0.5 + 0.5 * np.sin(yy_c * 240.0 + np.sin(xx_c * 24.0) * 1.4)
    sparkle = (wave**4.0) * np.exp(-((xx_c - 0.30) ** 2) / 0.050) * 62.0
    bg[:, :, 0] = np.clip((20 + 132 * sky_t) * (1 - is_sea) + (40 * (1 - sea_t) + 9 * sea_t + sparkle) * is_sea, 0, 255).astype(np.uint8)
    bg[:, :, 1] = np.clip((58 + 136 * sky_t) * (1 - is_sea) + (120 * (1 - sea_t) + 46 * sea_t + sparkle) * is_sea, 0, 255).astype(np.uint8)
    bg[:, :, 2] = np.clip((118 + 102 * sky_t) * (1 - is_sea) + (170 * (1 - sea_t) + 96 * sea_t + sparkle * 0.8) * is_sea, 0, 255).astype(np.uint8)
    bg[:, :, 3] = 255
    comp = Image.fromarray(bg, mode="RGBA")

    layer_spans = [
        (0.056, 0.228, 0.7287, 0.05, 0.48),  # horizon (far, deeply misted)
        (0.114, 0.292, 0.7041, 0.14, 0.24),  # mid     (mid-distant, serene)
        (0.184, 0.348, 0.7642, 0.24, 0.11),  # near    (outer-sea sparse relic)
    ]
    for idx, (_, im, _) in enumerate(layer_outputs):
        y_top_uv, y_water_uv, u_scale, u_off, haze = layer_spans[idx]
        y_bot_full_uv = y_top_uv + (y_water_uv - y_top_uv) / WATERLINE_V
        py0 = int(round((y_top_uv / 0.50) * comp_h))
        py1 = int(round((y_bot_full_uv / 0.50) * comp_h))
        band_h = max(16, py1 - py0)
        tile_px_w = max(64, int(round(comp_w / u_scale)))
        scaled = im.resize((tile_px_w, band_h), Image.Resampling.LANCZOS)
        if haze > 0.01:
            arr = np.asarray(scaled, dtype=np.float32)
            haze_col = np.array([[[128.0, 178.0, 206.0]]], dtype=np.float32)
            arr[:, :, :3] = arr[:, :, :3] * (1.0 - haze) + haze_col * haze
            scaled = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), mode="RGBA")
        ox = int(round(u_off * tile_px_w)) % tile_px_w
        for k in (-1, 0, 1, 2):
            px = k * tile_px_w - ox
            if px + tile_px_w > 0 and px < comp_w:
                comp.alpha_composite(scaled, (px, py0))

    cdraw = ImageDraw.Draw(comp)
    sill_y = int(round((0.3406 / 0.50) * comp_h))
    rail_y = int(round((0.4480 / 0.50) * comp_h))
    cdraw.line([(0, sill_y), (comp_w, sill_y)], fill=(96, 245, 255, 210), width=2)
    cdraw.line([(0, rail_y), (comp_w, rail_y)], fill=(255, 220, 110, 210), width=2)

    sheet.alpha_composite(comp, (12, y_cur + 26))
    AUDIT_DIR.mkdir(parents=True, exist_ok=True)
    out_path = AUDIT_DIR / "coastal_scenery_v2_audit.jpg"
    sheet.convert("RGB").save(out_path, quality=92)
    return out_path


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)

    # --- 1) FAR HORIZON LAYER (6144x384, 16:1 exact isotropic, 4 colossal distant eerie Spire wonders, ~72%+ open!) ---
    h_spire, _ = extract_and_fit_monument(
        "coastal_v2_h1_sundered_spire_raw.jpg",
        "v2_h1_sundered_spire_v3_1796282749911.jpg",
        target_h_px=334,
        max_w_px=500,
        key_mode="magenta",
    )
    h_colossus, _ = extract_and_fit_monument(
        "coastal_v2_h2_veiled_colossus_raw.jpg",
        "v2_h2_veiled_colossus_1796282892029.jpg",
        target_h_px=304,
        max_w_px=470,
        key_mode="magenta",
    )
    h_cathedral, _ = extract_and_fit_monument(
        "coastal_v2_h3_abyssal_cathedral_raw.jpg",
        "v2_h3_abyssal_cathedral_1796282726761.jpg",
        target_h_px=322,
        max_w_px=480,
        key_mode="magenta",
    )
    h_orrery, _ = extract_and_fit_monument(
        "coastal_v2_h4_monolith_orrery_raw.jpg",
        "v2_h4_monolith_orrery_1796282705981.jpg",
        target_h_px=306,
        max_w_px=490,
        key_mode="green",
        sink_bottom_frac=0.115,
    )

    horizon_arr, horizon_st = compose_monument_strip(
        HORIZON_W,
        [
            ("sundered_spire", h_spire, 760, 0),
            ("veiled_colossus", h_colossus, 2320, 0),
            ("abyssal_cathedral", h_cathedral, 3860, 0),
            ("monolith_orrery", h_orrery, 5380, 0),
        ],
    )

    # --- 2) MID-DISTANT LAYER (6144x384, 16:1 exact isotropic, 4 surreal eerie Spire sea landmarks, ~76%+ open!) ---
    m_beacon, _ = extract_and_fit_monument(
        "coastal_v2_m1_drowning_beacon_raw.jpg",
        "v2_m1_drowning_beacon_1796282882228.jpg",
        target_h_px=316,
        max_w_px=390,
        key_mode="magenta",
    )
    m_portals, _ = extract_and_fit_monument(
        "coastal_v2_m2_twin_rift_portals_raw.jpg",
        "v2_m2_twin_rift_portals_1796282908979.jpg",
        target_h_px=274,
        max_w_px=430,
        key_mode="green",
    )
    m_menhirs, _ = extract_and_fit_monument(
        "coastal_v2_m3_spiral_rune_menhirs_raw.jpg",
        "v2_m3_spiral_rune_menhirs_1796283056784.jpg",
        target_h_px=286,
        max_w_px=430,
        key_mode="magenta",
    )
    m_obelisk, _ = extract_and_fit_monument(
        "coastal_v2_m4_inverted_obelisk_raw.jpg",
        "v2_m4_inverted_obelisk_1796283079075.jpg",
        target_h_px=324,
        max_w_px=390,
        key_mode="magenta",
    )

    mid_arr, mid_st = compose_monument_strip(
        MID_W,
        [
            ("drowning_beacon", m_beacon, 680, 0),
            ("twin_rift_portals", m_portals, 2240, 0),
            ("spiral_rune_menhirs", m_menhirs, 3780, 0),
            ("inverted_obelisk", m_obelisk, 5320, 0),
        ],
    )

    # --- 3) SPARSE OUTER-SEA LAYER (6144x384, 16:1 exact isotropic, 3 haunting lone Spire sea relics, ~89%+ open!) ---
    n_cairn, _ = extract_and_fit_monument(
        "coastal_v2_n1_spectral_cairn_raw.jpg",
        "v2_n1_spectral_cairn_1796283064085.jpg",
        target_h_px=268,
        max_w_px=250,
        key_mode="magenta",
    )
    n_poly, _ = extract_and_fit_monument(
        "coastal_v2_n2_floating_polyhedron_raw.jpg",
        "v2_n2_floating_polyhedron_1796283169716.jpg",
        target_h_px=268,
        max_w_px=270,
        key_mode="green",
    )
    n_hand, _ = extract_and_fit_monument(
        "coastal_v2_n3_ancient_stone_hand_raw.jpg",
        "v2_n3_ancient_stone_hand_1796283170777.jpg",
        target_h_px=274,
        max_w_px=260,
        key_mode="magenta",
    )

    near_arr, near_st = compose_monument_strip(
        NEAR_W,
        [
            ("spectral_cairn", n_cairn, 1020, 0),
            ("floating_polyhedron", n_poly, 3070, 0),
            ("ancient_stone_hand", n_hand, 5120, 0),
        ],
    )

    outputs: list[tuple[str, Image.Image, dict]] = []
    for key, filename, arr, st in (
        ("horizon", "journey_train_coastal_horizon.png", horizon_arr, horizon_st),
        ("mid", "journey_train_coastal_mid.png", mid_arr, mid_st),
        ("near", "journey_train_coastal_near.png", near_arr, near_st),
    ):
        im = Image.fromarray(arr, mode="RGBA")
        out_path = OUT_DIR / filename
        im.save(out_path)
        write_import_sidecar(out_path)
        outputs.append((key, im, st))
        print(f"{key:8s} -> {out_path.name} ({im.size[0]}x{im.size[1]}): {st}")

    audit_path = build_audit_sheet(outputs)
    print(f"Audit sheet saved -> {audit_path}")


if __name__ == "__main__":
    main()
