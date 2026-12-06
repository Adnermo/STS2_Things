"""Build photorealistic Form #8 (`realism` — 现实之兽 / Beast of Realism) runtime
visual & native Spine 4.2 assets for 想象之兽 (Beast of Imagination):
  1. Native Spine 4.2 'realism' skin packed as Page 8 (`imagination_beast_realism.png`, 2048x1024 RGBA8888)
     at BIT-EXACT 1:1 UV coordinates matching Pages 1-7 (`default`, `collage`, `picasso`, `inkwash`,
     `aero`, `maximalist`, `ascii`) in
     `STS2_Things/animations/monsters/imagination_beast/imagination_beast.{atlas,spatlas,spjson}`.
     - 6 anatomical humpback whale parts cleanly chroma-keyed off #00FF00 with zero green fringe
       and 1:1 silhouette alignment against `work/imagination_beast_clean.png`.
     - 6 non-body fantasy accessory slots (`ribbon_*`, `doodle_*`) synthesized as ultra-subtle,
       photorealistic Atlantic ocean mist wisps & out-of-focus telephoto sea-spray droplets
       (ZERO cartoon stars, crescent moons, or magical ribbons).
  2. Authentic STS2 flat-vector Power UI icon for `ThingsDisenchantedPower` (【祛魅】):
     - `images/powers/things_disenchanted_power.png` (256x256 RGBA)
     - `images/powers/things_disenchanted_power_packed.png` (64x64 RGBA)
     - `images/atlases/power_atlas.sprites/things_disenchanted_power.tres`
  3. Visual audit sheets in `tools/ImaginationBeastRig/work/realism/`:
     - `realism_whale_aligned.png`
     - `realism_skin_audit.png`
     - `realism_power_audit.png`
"""
from __future__ import annotations

import copy
import json
import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))
import build_imagination_beast_rig as rig_mod  # noqa: E402

WORK = HERE / "work"
REALISM_WORK = WORK / "realism"
REALISM_PARTS_DIR = REALISM_WORK / "parts"
REPO_ROOT = HERE.parents[1]
SRC_DIR = REPO_ROOT / "source_assets" / "imagination_beast_realism"
SPINE_OUT = REPO_ROOT / "STS2_Things" / "animations" / "monsters" / "imagination_beast"
POWER_OUT = REPO_ROOT / "images" / "powers"
ATLAS_SPRITE_OUT = REPO_ROOT / "images" / "atlases" / "power_atlas.sprites"


def bleed_transparent_rgb(rgba: np.ndarray, iterations: int = 3) -> np.ndarray:
    """Propagate solid foreground RGB outward into fully transparent pixels for clean bilinear filtering."""
    out = rgba.astype(np.float32).copy()
    known = out[:, :, 3] > 0
    col = out[:, :, :3].copy()
    for _ in range(iterations):
        dil = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        new_px = dil & (~known)
        if not new_px.any():
            break
        s = cv2.blur(col * known[:, :, None], (3, 3))
        c = cv2.blur(known.astype(np.float32), (3, 3))
        col[new_px] = s[new_px] / np.maximum(c[new_px, None], 1e-6)
        known = dil
    out[:, :, :3] = col
    return np.clip(out, 0, 255).astype(np.uint8)


def chroma_key_realism_green(
    rgb: np.ndarray,
    allow_interior_holes: bool = True,
    min_fg_area: int = 24,
) -> np.ndarray:
    """Zero-fringe #00FF00 chroma-key extraction tailored for photorealistic neutral/cool subjects
    (North Atlantic humpback whale skin/barnacles/baleen & slate-grey flat-vector power icons)
    containing zero saturated green in the subject itself.
    """
    h, w = rgb.shape[:2]
    rf = rgb[:, :, 0].astype(np.float32)
    gf = rgb[:, :, 1].astype(np.float32)
    bf = rgb[:, :, 2].astype(np.float32)

    excess_g = gf - np.maximum(rf, bf)
    pure_bg = (excess_g > 96.0) & (gf > 125.0)
    soft_bg = (excess_g > 28.0) & (gf > 78.0)

    # Flood-fill from all 4 image borders so outer chroma background (including open mouth gap) keys cleanly
    flood_mask = np.zeros((h + 2, w + 2), dtype=np.uint8)
    soft_u8 = soft_bg.astype(np.uint8) * 255
    for sx in range(0, w, max(1, w // 48)):
        if soft_u8[0, sx] and flood_mask[1, sx + 1] == 0:
            cv2.floodFill(soft_u8, flood_mask, (sx, 0), 128)
        if soft_u8[h - 1, sx] and flood_mask[h, sx + 1] == 0:
            cv2.floodFill(soft_u8, flood_mask, (sx, h - 1), 128)
    for sy in range(0, h, max(1, h // 48)):
        if soft_u8[sy, 0] and flood_mask[sy + 1, 1] == 0:
            cv2.floodFill(soft_u8, flood_mask, (0, sy), 128)
        if soft_u8[sy, w - 1] and flood_mask[sy + 1, w] == 0:
            cv2.floodFill(soft_u8, flood_mask, (w - 1, sy), 128)

    bg_region = flood_mask[1:-1, 1:-1] > 0
    if allow_interior_holes:
        n_l, lbl_h, stats_h, _ = cv2.connectedComponentsWithStats(pure_bg.astype(np.uint8), connectivity=8)
        for lbl in range(1, n_l):
            if stats_h[lbl, cv2.CC_STAT_AREA] >= 12:
                hole_seed = lbl_h == lbl
                hole_dil = cv2.dilate(hole_seed.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
                bg_region |= hole_seed | (hole_dil & soft_bg)

    bg_zone = cv2.dilate(bg_region.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
    bg_prob = np.clip((excess_g - 22.0) / 76.0, 0.0, 1.0)
    alpha = np.where(bg_zone, 1.0 - bg_prob, 1.0)
    alpha = np.where(pure_bg & bg_region, 0.0, alpha)

    # Remove tiny isolated stray chroma dust specks
    fg_bin = (alpha > 0.35).astype(np.uint8)
    n_labels, labels, stats, _ = cv2.connectedComponentsWithStats(fg_bin, connectivity=8)
    keep = np.zeros_like(fg_bin, dtype=bool)
    for lbl in range(1, n_labels):
        if stats[lbl, cv2.CC_STAT_AREA] >= min_fg_area:
            keep |= labels == lbl
    alpha = np.where(keep | (cv2.dilate(keep.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0), alpha, 0.0)
    alpha_u8 = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)

    # Inward foreground color decontamination strictly along the chroma edge band
    clean_rgb = rgb.astype(np.float32).copy()
    edge_contaminated = bg_zone & ((alpha_u8 < 252) | (excess_g > 10.0))
    solid = (alpha_u8 >= 252) & (~edge_contaminated)
    known = solid.copy()
    for _ in range(6):
        dil = cv2.dilate(known.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
        ring = dil & (~known)
        if not ring.any():
            break
        s = cv2.blur(clean_rgb * known[:, :, None], (5, 5))
        c = cv2.blur(known.astype(np.float32), (5, 5))
        repl = s / np.maximum(c[:, :, None], 1e-6)
        need_fix = ring & edge_contaminated
        clean_rgb[need_fix] = repl[need_fix]
        known = dil

    # Hard perimeter green-spill clamp: guarantees zero green cast on dark skin, white barnacles,
    # pale cream baleen bristles, or #4A4E54 dark slate power borders!
    spill_zone = bg_zone & (alpha_u8 > 0)
    max_rb = np.maximum(clean_rgb[:, :, 0], clean_rgb[:, :, 2])
    clean_rgb[:, :, 1] = np.where(spill_zone, np.minimum(clean_rgb[:, :, 1], max_rb + 1.0), clean_rgb[:, :, 1])

    rgba = np.dstack([np.clip(clean_rgb, 0, 255).astype(np.uint8), alpha_u8])
    return bleed_transparent_rgb(rgba, iterations=3)


# ==============================================================================
# 1. PHOTOREALISTIC ATLANTIC SEA-MIST & TELEPHOTO SPRAY ACCESSORY GENERATORS
# ==============================================================================
def _fbm_field(h: int, w: int, seed: int, octaves: tuple[tuple[float, float], ...]) -> np.ndarray:
    rng = np.random.default_rng(seed)
    acc = np.zeros((h, w), dtype=np.float32)
    weight_sum = 0.0
    for sigma, weight in octaves:
        n = rng.standard_normal((h, w)).astype(np.float32)
        blur = cv2.GaussianBlur(n, (0, 0), sigmaX=sigma, sigmaY=sigma * 0.75)
        b_min, b_max = float(blur.min()), float(blur.max())
        norm = (blur - b_min) / max(1e-5, b_max - b_min)
        acc += norm * weight
        weight_sum += weight
    return acc / max(1e-5, weight_sum)


def paint_realism_sea_mist_trail(
    w: int,
    h: int,
    seed: int,
    max_alpha: float = 0.28,
    droplet_count: int = 34,
) -> Image.Image:
    """Ultra-subtle photorealistic wind-blown Atlantic ocean mist & fine sea-spray trail.
    Zero cartoon ribbon geometry or magical glow — purely atmospheric documentary sea spray.
    """
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx / max(1.0, w - 1.0)) * 2.0 - 1.0
    ny = (yy / max(1.0, h - 1.0)) * 2.0 - 1.0

    # Gentle natural wind drift curve (barely undulating, zero cartoon S-ribbon)
    phase = float(rng.uniform(0.0, math.tau))
    cy = 0.10 * np.sin(nx * math.pi * 1.15 + phase)
    rel_y = (ny - cy) / 0.56

    # Feathered horizontal vapor envelope reaching 0 smoothly well before all 4 borders
    env_x = np.clip(1.0 - np.abs(nx) ** 1.9, 0.0, 1.0) ** 1.6
    env_y = np.exp(-1.9 * (rel_y ** 2)) * np.clip(1.0 - (np.abs(ny) / 0.92) ** 3.0, 0.0, 1.0)
    envelope = env_x * env_y

    # Multi-octave wispy sea-mist turbulence
    mist_coarse = _fbm_field(h, w, seed + 11, ((26.0, 0.52), (13.0, 0.30), (5.5, 0.18)))
    mist_fine = _fbm_field(h, w, seed + 29, ((7.0, 0.55), (2.8, 0.45)))
    wisp = np.clip((mist_coarse - 0.36) / 0.52, 0.0, 1.0) ** 1.45
    wisp *= 0.65 + 0.50 * mist_fine

    alpha = envelope * wisp * max_alpha

    # Overcast North Atlantic sea-spray palette: cool slate-mist to faint silver-white spume
    cool_slate = np.array([152.0, 168.0, 180.0], dtype=np.float32)
    mist_silver = np.array([216.0, 224.0, 230.0], dtype=np.float32)
    hi = np.clip((mist_coarse * 0.65 + mist_fine * 0.35 - 0.35) / 0.48, 0.0, 1.0)
    rgb = cool_slate * (1.0 - hi[:, :, None]) + mist_silver * hi[:, :, None]

    # Sprinkle fine telephoto water-spray micro-droplets caught in the mist stream
    drop_alpha = np.zeros((h, w), dtype=np.float32)
    drop_hi = np.zeros((h, w), dtype=np.float32)
    for _ in range(droplet_count):
        dx = float(rng.uniform(w * 0.10, w * 0.90))
        t_x = (dx / w) * 2.0 - 1.0
        dy_center = h * (0.5 + 0.05 * math.sin(t_x * math.pi * 1.15 + phase))
        dy = float(np.clip(dy_center + rng.normal(0.0, h * 0.15), h * 0.14, h * 0.86))
        rad = float(rng.uniform(1.1, 3.6))
        strength = float(rng.uniform(0.14, 0.36)) * (1.0 - 0.55 * abs(t_x))
        x0 = max(0, int(dx - rad * 3.0))
        x1 = min(w, int(dx + rad * 3.0) + 1)
        y0 = max(0, int(dy - rad * 3.0))
        y1 = min(h, int(dy + rad * 3.0) + 1)
        sub_y, sub_x = np.mgrid[y0:y1, x0:x1].astype(np.float32)
        dist = np.hypot(sub_x - dx, sub_y - dy) / rad
        bead = np.exp(-(dist ** 2) * 1.45) * strength
        # Subtle upper-left overcast sky highlight on droplet
        glint = np.exp(-(((sub_x - (dx - rad * 0.28)) ** 2 + (sub_y - (dy - rad * 0.28)) ** 2) / max(0.35, (rad * 0.45) ** 2))) * strength
        drop_alpha[y0:y1, x0:x1] = np.maximum(drop_alpha[y0:y1, x0:x1], bead)
        drop_hi[y0:y1, x0:x1] = np.maximum(drop_hi[y0:y1, x0:x1], glint)

    tot_alpha = np.clip(alpha + drop_alpha * 0.85, 0.0, 0.42)
    rgb = np.clip(rgb + drop_hi[:, :, None] * 48.0, 0.0, 255.0)
    # Zero out outer 4px border cleanly so texture edges never bleed
    border_fade = (
        np.clip(xx / 6.0, 0.0, 1.0)
        * np.clip((w - 1.0 - xx) / 6.0, 0.0, 1.0)
        * np.clip(yy / 6.0, 0.0, 1.0)
        * np.clip((h - 1.0 - yy) / 6.0, 0.0, 1.0)
    )
    tot_alpha *= border_fade

    rgba = np.dstack([
        rgb.astype(np.uint8),
        np.clip(tot_alpha * 255.0, 0, 255).astype(np.uint8),
    ])
    return Image.fromarray(bleed_transparent_rgb(rgba, iterations=2), "RGBA")


def paint_realism_spray_droplets(size: int, seed: int) -> Image.Image:
    """Photorealistic 35mm out-of-focus ocean spray & rain-mist bokeh water droplets
    replacing fantasy stars & crescent moons with pure documentary sea spray.
    """
    rng = np.random.default_rng(seed)
    sz = size * 2
    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32)
    c = sz * 0.5

    acc_r = np.zeros((sz, sz), dtype=np.float32)
    acc_g = np.zeros((sz, sz), dtype=np.float32)
    acc_b = np.zeros((sz, sz), dtype=np.float32)
    acc_a = np.zeros((sz, sz), dtype=np.float32)

    # Soft faint mist puff tying the spray cluster together
    mist_r = np.hypot(xx - c, yy - c) / (sz * 0.34)
    puff_n = _fbm_field(sz, sz, seed + 5, ((18.0, 0.6), (7.0, 0.4)))
    puff_a = np.exp(-(mist_r ** 2) * 1.9) * np.clip(puff_n - 0.28, 0.0, 1.0) * 0.16
    acc_r += 188.0 * puff_a
    acc_g += 200.0 * puff_a
    acc_b += 210.0 * puff_a
    acc_a += puff_a

    # Distinct organic out-of-focus telephoto ocean-spray droplet constellations per slot
    # (prevents visible repetition when all 3 slots drift around the whale simultaneously)
    if seed % 3 == 0:
        droplets = [
            (-0.08, -0.04, 0.125, 0.35, True),
            (0.20, 0.14, 0.085, 0.30, False),
            (0.14, -0.22, 0.064, 0.26, False),
            (-0.24, 0.18, 0.058, 0.24, False),
        ]
    elif seed % 3 == 1:
        droplets = [
            (0.06, 0.05, 0.115, 0.34, True),
            (-0.21, -0.11, 0.092, 0.30, False),
            (0.25, -0.15, 0.066, 0.26, False),
            (-0.14, 0.23, 0.054, 0.23, False),
            (0.02, -0.25, 0.044, 0.21, False),
        ]
    else:
        droplets = [
            (-0.03, 0.08, 0.130, 0.36, True),
            (0.22, -0.06, 0.078, 0.29, False),
            (-0.23, -0.18, 0.070, 0.27, False),
            (0.12, 0.24, 0.052, 0.22, False),
            (-0.26, 0.06, 0.048, 0.22, False),
            (0.05, -0.23, 0.042, 0.20, False),
        ]
    for ox_f, oy_f, rad_f, peak_a, is_hero in droplets:
        jx = float(rng.uniform(-0.04, 0.04))
        jy = float(rng.uniform(-0.04, 0.04))
        dx = c + (ox_f + jx) * sz
        dy = c + (oy_f + jy) * sz
        rad = rad_f * sz * float(rng.uniform(0.90, 1.12))

        rx = (xx - dx) / rad
        ry = (yy - dy) / rad
        r = np.hypot(rx, ry)

        # Out-of-focus photographic bokeh disc: soft feathered edge + faint bright refractive rim
        disc = np.clip(1.0 - (r - 0.68) / 0.48, 0.0, 1.0) ** 1.65
        rim = np.exp(-((r - 0.84) ** 2) / 0.035) * 0.55
        # Subtle overcast top-left specular refraction & cool dark ocean underside inside droplet
        hi = np.exp(-(((rx + 0.30) / 0.42) ** 2 + ((ry + 0.32) / 0.36) ** 2)) * disc
        shade = np.clip((ry + 0.25) / 1.15, 0.0, 1.0) * disc

        da = np.clip((disc * 0.68 + rim * 0.42 + hi * 0.38) * peak_a, 0.0, 0.46 if is_hero else 0.36)
        dr = 192.0 - 46.0 * shade + 56.0 * hi + 24.0 * rim
        dg = 204.0 - 42.0 * shade + 48.0 * hi + 24.0 * rim
        db = 216.0 - 34.0 * shade + 38.0 * hi + 24.0 * rim

        # Premultiplied over blend
        inv = 1.0 - acc_a
        acc_r += dr * da * inv
        acc_g += dg * da * inv
        acc_b += db * da * inv
        acc_a += da * inv

    safe_a = np.maximum(acc_a, 1e-5)
    out_r = np.where(acc_a > 1e-4, acc_r / safe_a, 196.0)
    out_g = np.where(acc_a > 1e-4, acc_g / safe_a, 208.0)
    out_b = np.where(acc_a > 1e-4, acc_b / safe_a, 218.0)

    # Outer vignette ensuring clean 0 alpha at canvas boundary
    edge_r = np.hypot((xx - c) / (sz * 0.46), (yy - c) / (sz * 0.46))
    acc_a *= np.clip(1.0 - (edge_r - 0.82) / 0.18, 0.0, 1.0)

    rgba = np.dstack([
        np.clip(out_r, 0, 255).astype(np.uint8),
        np.clip(out_g, 0, 255).astype(np.uint8),
        np.clip(out_b, 0, 255).astype(np.uint8),
        np.clip(acc_a * 255.0, 0, 255).astype(np.uint8),
    ])
    im = Image.fromarray(rgba, "RGBA").resize((size, size), Image.Resampling.LANCZOS)
    return Image.fromarray(bleed_transparent_rgb(np.array(im), iterations=2), "RGBA")


# ==============================================================================
# 2. REALISM WHALE SPINE 4.2 SKIN ('realism', PAGE 8) AT EXACT 1:1 UVs
# ==============================================================================
def _make_checkerboard(h: int, w: int, cell: int = 16, c0: tuple[int, int, int] = (24, 28, 34), c1: tuple[int, int, int] = (38, 44, 52)) -> np.ndarray:
    yy, xx = np.mgrid[0:h, 0:w]
    pat = (((xx // cell) + (yy // cell)) & 1) == 0
    bg = np.empty((h, w, 3), dtype=np.uint8)
    bg[pat] = c0
    bg[~pat] = c1
    return bg


def build_realism_spine_skin() -> dict[str, object]:
    REALISM_WORK.mkdir(parents=True, exist_ok=True)
    REALISM_PARTS_DIR.mkdir(parents=True, exist_ok=True)

    parts_meta = json.loads((WORK / "parts_meta.json").read_text(encoding="utf-8"))
    orig_clean = np.array(Image.open(WORK / "imagination_beast_clean.png").convert("RGBA"))
    H, W = orig_clean.shape[:2]  # 795 x 1404

    raw_rgb = np.array(Image.open(SRC_DIR / "realism_whale_raw.jpg").convert("RGB"))
    realism_rgba = chroma_key_realism_green(raw_rgb, allow_interior_holes=True, min_fg_area=24)

    ys_o, xs_o = np.where(orig_clean[:, :, 3] > 20)
    ox0, oy0, ox1, oy1 = int(xs_o.min()), int(ys_o.min()), int(xs_o.max()), int(ys_o.max())
    ow, oh = ox1 - ox0 + 1, oy1 - oy0 + 1

    ys_p, xs_p = np.where(realism_rgba[:, :, 3] > 20)
    px0, py0, px1, py1 = int(xs_p.min()), int(ys_p.min()), int(xs_p.max()), int(ys_p.max())
    crop_p = realism_rgba[py0:py1 + 1, px0:px1 + 1]
    resized_p = cv2.resize(crop_p, (ow, oh), interpolation=cv2.INTER_AREA)

    canvas = np.zeros((H, W, 4), dtype=np.uint8)
    canvas[oy0:oy0 + oh, ox0:ox0 + ow] = resized_p

    # 1px fine shift optimization maximizing silhouette IoU against base whale
    orig_mask = (orig_clean[:, :, 3] > 20).astype(np.uint8)
    best_iou = -1.0
    best_shift = (0, 0)
    for dy in range(-8, 9, 1):
        for dx in range(-8, 9, 1):
            m = np.float32([[1, 0, dx], [0, 1, dy]])
            shifted_a = cv2.warpAffine(canvas[:, :, 3], m, (W, H), flags=cv2.INTER_LINEAR)
            pm = (shifted_a > 24).astype(np.uint8)
            inter = int((orig_mask & pm).sum())
            union = int((orig_mask | pm).sum())
            iou = inter / max(1, union)
            if iou > best_iou:
                best_iou = iou
                best_shift = (dx, dy)

    # Clamp dy <= 3 so the very tip of fin_near stays safely inside box_fin_near (y <= 750)
    best_shift = (best_shift[0], min(best_shift[1], 3))
    if best_shift != (0, 0):
        m = np.float32([[1, 0, best_shift[0]], [0, 1, best_shift[1]]])
        canvas = cv2.warpAffine(canvas, m, (W, H), flags=cv2.INTER_LINEAR)
    # Recompute exact IoU after clamp
    pm_final = (canvas[:, :, 3] > 24).astype(np.uint8)
    final_iou = int((orig_mask & pm_final).sum()) / max(1, int((orig_mask | pm_final).sum()))

    print(f"[Realism Whale] Aligned to ({ox0},{oy0},{ow},{oh}) shift={best_shift} IoU={final_iou:.4f}")
    Image.fromarray(canvas, "RGBA").save(REALISM_WORK / "realism_whale_aligned_rgba.png")

    # Visual alignment audit sheet: (Left) clean extracted whale on stormy slate, (Right) cyan base silhouette overlay
    storm_bg = np.full((H, W, 3), (38, 48, 56), dtype=np.float32)
    ca = canvas[:, :, 3:4].astype(np.float32) / 255.0
    left_vis = np.clip(storm_bg * (1.0 - ca) + canvas[:, :, :3].astype(np.float32) * ca, 0, 255).astype(np.uint8)
    right_vis = left_vis.copy()
    base_edges = cv2.Canny(orig_mask * 255, 50, 150)
    base_edges = cv2.dilate(base_edges, np.ones((2, 2), np.uint8))
    right_vis[base_edges > 0] = [56, 236, 255]
    aligned_sheet = Image.fromarray(np.hstack([
        cv2.resize(left_vis, (702, 398), interpolation=cv2.INTER_AREA),
        cv2.resize(right_vis, (702, 398), interpolation=cv2.INTER_AREA),
    ]))
    dr_al = ImageDraw.Draw(aligned_sheet)
    dr_al.rectangle([0, 0, 1404, 24], fill=(14, 18, 24))
    dr_al.text(
        (10, 6),
        f"REALISM WHALE ALIGNMENT | Left: Chroma-Keyed Humpback RGBA  | Right: Base Silhouette Overlay (cyan)  shift={best_shift}  IoU={final_iou:.4f}",
        fill=(234, 240, 246),
    )
    aligned_sheet.save(REALISM_WORK / "realism_whale_aligned.png")

    def load_default_full_mask(part_name: str) -> tuple[np.ndarray, tuple[int, int, int, int]]:
        pm = parts_meta["parts"][part_name]
        x0, y0, pw, ph = pm["x0"], pm["y0"], pm["w"], pm["h"]
        p_im = np.array(Image.open(WORK / "parts" / f"{part_name}.png").convert("RGBA"))
        full_a = np.zeros((H, W), dtype=np.uint8)
        full_a[y0:y0 + ph, x0:x0 + pw] = p_im[:, :, 3]
        return full_a, (x0, y0, pw, ph)

    mask_fin_near, box_fin_near = load_default_full_mask("fin_near")
    mask_fin_far, box_fin_far = load_default_full_mask("fin_far")
    mask_jaw, box_jaw = load_default_full_mask("jaw_lower")
    mask_eye, box_eye = load_default_full_mask("eye_iris")
    mask_torso, box_torso = load_default_full_mask("torso_mesh")
    mask_mouth, box_mouth = load_default_full_mask("mouth_interior")

    outside_default_whale = ~cv2.dilate(orig_mask, np.ones((5, 5), np.uint8)).astype(bool)

    def slice_anatomical(part_mask: np.ndarray, box: tuple[int, int, int, int], dilate_px: int = 8) -> np.ndarray:
        """Slice anatomical part preserving the photorealistic whale's razor-sharp natural outer silhouette
        (barnacles, notches, baleen tips) without smearing exterior air into the default silhouette.
        """
        x0, y0, pw, ph = box
        region_allow = cv2.dilate((part_mask > 12).astype(np.uint8), np.ones((dilate_px * 2 + 1, dilate_px * 2 + 1), np.uint8)) > 0
        cut_boundary = part_mask.astype(np.float32) / 255.0
        canvas_a = canvas[:, :, 3].astype(np.float32) / 255.0
        combined_a = np.where(
            part_mask > 12,
            np.minimum(cut_boundary, canvas_a),
            np.where(outside_default_whale & region_allow, canvas_a, 0.0),
        )
        out_full = np.zeros((H, W, 4), dtype=np.uint8)
        out_full[:, :, :3] = canvas[:, :, :3]
        out_full[:, :, 3] = np.clip(combined_a * 255.0, 0, 255).astype(np.uint8)
        return bleed_transparent_rgb(out_full[y0:y0 + ph, x0:x0 + pw].copy(), iterations=2)

    part_fin_near = slice_anatomical(mask_fin_near, box_fin_near, dilate_px=10)
    part_fin_far = slice_anatomical(mask_fin_far, box_fin_far, dilate_px=10)

    # Closed-mouth humpback lip seam curve y_lip(x) in 1404x795 aligned coordinates:
    # Follows the natural dark curved upper/lower lip crease from snout tip (x=45) to jaw hinge (x=565)
    lip_knots_x = np.array([40.0, 95.0, 155.0, 220.0, 285.0, 345.0, 392.0, 442.0, 500.0, 565.0], dtype=np.float32)
    lip_knots_y = np.array([468.0, 472.0, 456.0, 438.0, 426.0, 428.0, 448.0, 482.0, 492.0, 508.0], dtype=np.float32)
    xx_full = np.arange(W, dtype=np.float32)
    yy_grid, xx_grid = np.mgrid[0:H, 0:W].astype(np.float32)
    lip_y_1d = np.interp(xx_full, lip_knots_x, lip_knots_y)
    lip_y_2d = np.broadcast_to(lip_y_1d[None, :], (H, W))

    canvas_a = canvas[:, :, 3].astype(np.float32) / 255.0

    # --- Closed-mouth `jaw_lower` (540x188 at x0=51, y0=459) ---
    # Carries the entire closed lower jaw, barnacled chin, and pale grooved ventral pleats cleanly
    # from the closed lip crease (or jaw box top y0=459 where lip arches above 459) down to chin bottom,
    # keeping the default jaw's right-shoulder cutoff near fin_near intact!
    jx0, jy0, jw, jh = box_jaw
    jaw_x_max_per_row = np.full(H, jx0 + jw - 1, dtype=np.float32)
    for row in range(jy0, jy0 + jh):
        cols = np.where(mask_jaw[row] > 20)[0]
        if len(cols) > 0:
            jaw_x_max_per_row[row] = float(cols.max())
    valid_rows = np.where(mask_jaw[jy0:jy0 + jh].max(axis=1) > 20)[0]
    first_valid_row = jy0 + int(valid_rows[0]) if len(valid_rows) > 0 else jy0 + 20
    for row in range(jy0, first_valid_row):
        jaw_x_max_per_row[row] = jaw_x_max_per_row[first_valid_row]
    jaw_x_max_per_row = cv2.GaussianBlur(jaw_x_max_per_row[:, None], (1, 11), 0).ravel()

    in_jaw_box = (xx_grid >= jx0) & (xx_grid < jx0 + jw) & (yy_grid >= jy0) & (yy_grid < jy0 + jh)
    jaw_top_y = np.maximum(float(jy0), lip_y_2d - 2.0)
    top_fade = np.clip((yy_grid - (jaw_top_y - 1.0)) / 4.0, 0.0, 1.0)
    right_fade = np.clip((jaw_x_max_per_row[:, None] + 3.0 - xx_grid) / 6.0, 0.0, 1.0)
    # Exclude far pectoral fin overlap at bottom-right of box_jaw so zero stray fin pixels enter jaw_lower
    fin_far_excl = cv2.dilate((mask_fin_far > 20).astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
    jaw_closed_a = np.where(in_jaw_box & (~fin_far_excl), canvas_a * top_fade * right_fade, 0.0)
    jaw_full = np.zeros((H, W, 4), dtype=np.uint8)
    jaw_full[:, :, :3] = canvas[:, :, :3]
    jaw_full[:, :, 3] = np.clip(jaw_closed_a * 255.0, 0, 255).astype(np.uint8)
    part_jaw = bleed_transparent_rgb(jaw_full[jy0:jy0 + jh, jx0:jx0 + jw].copy(), iterations=2)

    # Eye iris: soft 2px radial edge feather so realistic humpback eyelid blends invisibly over torso_mesh
    ex0, ey0, ew, eh = box_eye
    eye_raw_a = mask_eye[ey0:ey0 + eh, ex0:ex0 + ew].astype(np.float32) / 255.0
    eye_eroded = cv2.erode((eye_raw_a > 0.5).astype(np.uint8), np.ones((5, 5), np.uint8)).astype(np.float32)
    eye_soft_a = np.minimum(eye_raw_a, cv2.GaussianBlur(eye_eroded, (0, 0), 2.2))
    eye_canvas_a = canvas[ey0:ey0 + eh, ex0:ex0 + ew, 3].astype(np.float32) / 255.0
    part_eye = np.dstack([
        canvas[ey0:ey0 + eh, ex0:ex0 + ew, :3].copy(),
        np.clip(np.minimum(eye_soft_a, eye_canvas_a) * 255.0, 0, 255).astype(np.uint8),
    ])
    part_eye = bleed_transparent_rgb(part_eye, iterations=2)

    # --- Closed-mouth `torso_mesh` (1316x514 at x0=44, y0=44) ---
    # 1. Reconstruct occluded flank/belly behind `fin_near` cleanly from real whale skin.
    # 2. Along the closed mouth (x <= 525), extend torso_mesh cleanly down to cover the ENTIRE closed upper
    #    lip down to y=459 (where jaw_lower meets it) PLUS a smooth ~14px dark charcoal-slate lip-shadow
    #    underlap tucked behind jaw_lower so idle breathing (0..6.5 deg) never cracks open!
    torso_full = np.zeros((H, W, 4), dtype=np.uint8)
    fin_overlap_raw = (mask_fin_near > 40) & (mask_torso > 20)
    fin_overlap = (cv2.dilate(fin_overlap_raw.astype(np.uint8), np.ones((9, 9), np.uint8)) > 0) & (mask_torso > 20)
    inpaint_mask = fin_overlap

    ip_telea = cv2.inpaint(canvas[:, :, :3], (inpaint_mask.astype(np.uint8) * 255), 9, cv2.INPAINT_TELEA)
    ip_ns = cv2.inpaint(canvas[:, :, :3], (inpaint_mask.astype(np.uint8) * 255), 9, cv2.INPAINT_NS)
    rng_skin = np.random.default_rng(808)
    skin_grain = rng_skin.normal(0.0, 2.2, size=(H, W, 1)).astype(np.float32)
    inpaint_blend = np.clip(
        ip_telea.astype(np.float32) * 0.55 + ip_ns.astype(np.float32) * 0.45 + skin_grain,
        0.0,
        255.0,
    ).astype(np.uint8)

    torso_rgb = np.where(inpaint_mask[:, :, None], inpaint_blend, canvas[:, :, :3]).astype(np.float32)

    tx0, ty0, tw_b, th_b = box_torso
    in_torso_box = (xx_grid >= tx0) & (xx_grid < tx0 + tw_b) & (yy_grid >= ty0) & (yy_grid < ty0 + th_b)
    mouth_span_w = np.clip((525.0 - xx_grid) / 55.0, 0.0, 1.0)
    torso_lip_solid_y = np.maximum(lip_y_2d + 2.0, float(jy0) + 4.0)
    torso_lip_end_y = torso_lip_solid_y + 14.0

    lip_alpha = np.clip((torso_lip_end_y - yy_grid) / 6.0, 0.0, 1.0) * canvas_a
    # Darken ONLY the hidden underlap below max(lip_y + 2, 463) into smooth charcoal lip shadow
    underlap_t = np.clip((yy_grid - (torso_lip_solid_y - 2.0)) / 8.0, 0.0, 1.0) * mouth_span_w
    dark_lip_col = np.array([20.0, 24.0, 30.0], dtype=np.float32)
    torso_rgb = torso_rgb * (1.0 - underlap_t[:, :, None] * 0.88) + dark_lip_col * (underlap_t[:, :, None] * 0.88)

    torso_cut = mask_torso.astype(np.float32) / 255.0
    torso_allow = cv2.dilate((mask_torso > 12).astype(np.uint8), np.ones((17, 17), np.uint8)) > 0
    base_torso_a = np.where(
        inpaint_mask,
        torso_cut,
        np.where(
            mask_torso > 12,
            np.minimum(torso_cut, canvas_a),
            np.where(outside_default_whale & torso_allow, canvas_a, 0.0),
        ),
    )
    closed_mouth_override = in_torso_box & (xx_grid < 475.0) & (yy_grid > 395.0)
    torso_a = np.where(
        closed_mouth_override,
        lip_alpha,
        np.maximum(base_torso_a, np.where(in_torso_box & (xx_grid < 525.0) & (yy_grid > 395.0), lip_alpha * mouth_span_w, 0.0)),
    )

    torso_full[:, :, :3] = np.clip(torso_rgb, 0, 255).astype(np.uint8)
    torso_full[:, :, 3] = np.clip(torso_a * 255.0, 0, 255).astype(np.uint8)
    part_torso = bleed_transparent_rgb(torso_full[ty0:ty0 + th_b, tx0:tx0 + tw_b].copy(), iterations=2)

    # --- `mouth_interior` (377x171 at x0=132, y0=424) ---
    # 100% smooth dark charcoal-slate shaded inner lining (ZERO teeth, ZERO white spots, ZERO baleen lines!).
    # Sits cleanly behind torso_mesh and jaw_lower so if an attack animation rotates jaw_lower open,
    # ONLY smooth dark organic inner lining shows — never a transparent hole and never teeth!
    mx0, my0, mw_b, mh_b = box_mouth
    m_mask_local = mask_mouth[my0:my0 + mh_b, mx0:mx0 + mw_b]
    yy_m, xx_m = np.mgrid[0:mh_b, 0:mw_b].astype(np.float32)
    nx_m = xx_m / max(1.0, mw_b - 1.0)
    ny_m = yy_m / max(1.0, mh_b - 1.0)

    depth_shade = np.clip(1.0 - (nx_m * 0.55 + (1.0 - ny_m) * 0.35), 0.15, 1.0)
    soft_cavity = np.exp(-(((nx_m - 0.34) / 0.42) ** 2 + ((ny_m - 0.58) / 0.34) ** 2))
    rng_m = np.random.default_rng(810)
    m_grain = cv2.GaussianBlur(rng_m.normal(0.0, 1.4, size=(mh_b, mw_b)).astype(np.float32), (0, 0), 0.7)[:, :, None]

    synth_r = 14.0 + 18.0 * soft_cavity * depth_shade
    synth_g = 17.0 + 21.0 * soft_cavity * depth_shade
    synth_b = 22.0 + 25.0 * soft_cavity * depth_shade
    mouth_rgb = np.clip(np.dstack([synth_r, synth_g, synth_b]) + m_grain, 0, 255).astype(np.uint8)
    # Softly feather front-left edge and trim safely inside the closed whale silhouette so mouth_interior
    # NEVER forms a rectangular edge or protrudes beneath the lower jaw during attack jaw swings!
    m_closed_inside = cv2.erode((canvas[my0:my0 + mh_b, mx0:mx0 + mw_b, 3] > 200).astype(np.uint8), np.ones((11, 11), np.uint8)).astype(np.float32)
    m_closed_inside = cv2.GaussianBlur(m_closed_inside, (0, 0), 4.0)
    front_feather = np.clip((nx_m - 0.04) / 0.22, 0.0, 1.0)
    m_alpha = np.clip((m_mask_local.astype(np.float32) / 255.0) * m_closed_inside * front_feather * 255.0, 0, 255).astype(np.uint8)
    part_mouth = bleed_transparent_rgb(np.dstack([mouth_rgb, m_alpha]), iterations=2)

    realism_parts: dict[str, Image.Image] = {
        "torso_mesh": Image.fromarray(part_torso, "RGBA"),
        "mouth_interior": Image.fromarray(part_mouth, "RGBA"),
        "jaw_lower": Image.fromarray(part_jaw, "RGBA"),
        "eye_iris": Image.fromarray(part_eye, "RGBA"),
        "fin_near": Image.fromarray(part_fin_near, "RGBA"),
        "fin_far": Image.fromarray(part_fin_far, "RGBA"),
        # 3 ultra-subtle photorealistic wind-blown Atlantic ocean sea-mist / spray wisps!
        "ribbon_cobalt": paint_realism_sea_mist_trail(
            parts_meta["parts"]["ribbon_cobalt"]["w"],
            parts_meta["parts"]["ribbon_cobalt"]["h"],
            seed=1801,
            max_alpha=0.28,
            droplet_count=38,
        ),
        "ribbon_gold": paint_realism_sea_mist_trail(
            parts_meta["parts"]["ribbon_gold"]["w"],
            parts_meta["parts"]["ribbon_gold"]["h"],
            seed=1802,
            max_alpha=0.24,
            droplet_count=30,
        ),
        "ribbon_crimson": paint_realism_sea_mist_trail(
            parts_meta["parts"]["ribbon_crimson"]["w"],
            parts_meta["parts"]["ribbon_crimson"]["h"],
            seed=1803,
            max_alpha=0.22,
            droplet_count=26,
        ),
        # 3 subtle out-of-focus telephoto ocean-spray bokeh droplet clusters (ZERO stars or crescents!)
        "doodle_star_a": paint_realism_spray_droplets(parts_meta["parts"]["doodle_star_a"]["w"], seed=1811),
        "doodle_star_b": paint_realism_spray_droplets(parts_meta["parts"]["doodle_star_b"]["w"], seed=1812),
        "doodle_crescent": paint_realism_spray_droplets(parts_meta["parts"]["doodle_crescent"]["w"], seed=1813),
    }

    for pname, pim in realism_parts.items():
        pim.save(REALISM_PARTS_DIR / f"{pname}.png")

    # Pack Page 8 (`imagination_beast_realism.png`) at BIT-EXACT 1:1 UV coordinates matching Page 1!
    # Idempotent: preserves Pages 1-7 (`default`, `collage`, `picasso`, `inkwash`, `aero`, `maximalist`, `ascii`) UNTOUCHED!
    atlas_path = SPINE_OUT / "imagination_beast.atlas"
    existing_atlas = atlas_path.read_text(encoding="utf-8")
    p8_marker = "\nimagination_beast_realism.png\n"
    if p8_marker in existing_atlas:
        prev_pages = existing_atlas.split(p8_marker, 1)[0].rstrip("\n") + "\n"
    else:
        prev_pages = existing_atlas.rstrip("\n") + "\n"

    p1_section = prev_pages.split("\nimagination_beast_collage.png\n", 1)[0]
    PW = PH = 0
    rects: dict[str, tuple[int, int]] = {}
    p1_sizes: dict[str, tuple[int, int]] = {}
    cur_part: str | None = None
    for raw_line in p1_section.splitlines():
        line = raw_line.strip()
        if not line or line == "imagination_beast.png":
            continue
        if line.startswith("size:") and cur_part is None:
            pw_s, ph_s = line.split(":", 1)[1].split(",")
            PW, PH = int(pw_s.strip()), int(ph_s.strip())
        elif not raw_line.startswith(" ") and ":" not in line:
            cur_part = line
        elif cur_part is not None and line.startswith("xy:"):
            rx_s, ry_s = line.split(":", 1)[1].split(",")
            rects[cur_part] = (int(rx_s.strip()), int(ry_s.strip()))
        elif cur_part is not None and line.startswith("size:"):
            rw_s, rh_s = line.split(":", 1)[1].split(",")
            p1_sizes[cur_part] = (int(rw_s.strip()), int(rh_s.strip()))

    assert PW == 2048 and PH == 1024, f"Unexpected Page 1 atlas size: {PW}x{PH}"
    assert set(rects.keys()) == set(realism_parts.keys()), f"Part mismatch: {set(rects) ^ set(realism_parts)}"
    for key, pim in realism_parts.items():
        assert pim.size == p1_sizes[key], f"Realism part '{key}' size {pim.size} != Page 1 size {p1_sizes[key]}"

    page = Image.new("RGBA", (PW, PH), (0, 0, 0, 0))
    for key, (rx, ry) in rects.items():
        page.paste(realism_parts[key], (rx, ry))
    page_arr = bleed_transparent_rgb(np.array(page), iterations=2)
    page_out_path = SPINE_OUT / "imagination_beast_realism.png"
    Image.fromarray(page_arr, "RGBA").save(page_out_path, optimize=True)

    page8_lines = [
        "",
        "imagination_beast_realism.png",
        f"size: {PW},{PH}",
        "format: RGBA8888",
        "filter: Linear,Linear",
        "repeat: none",
    ]
    for key in rects:
        rx, ry = rects[key]
        iw, ih = realism_parts[key].size
        page8_lines += [
            f"realism/{key}",
            "  rotate: false",
            f"  xy: {rx}, {ry}",
            f"  size: {iw}, {ih}",
            f"  orig: {iw}, {ih}",
            "  offset: 0, 0",
            "  index: -1",
        ]
    full_atlas = prev_pages + "\n".join(page8_lines) + "\n"
    if full_atlas != existing_atlas:
        atlas_path.write_text(full_atlas, encoding="utf-8", newline="\n")

    spatlas_path = SPINE_OUT / "imagination_beast.spatlas"
    spatlas_raw = spatlas_path.read_text(encoding="utf-8")
    spatlas = json.loads(spatlas_raw)
    if spatlas.get("atlas_data") != full_atlas:
        spatlas["atlas_data"] = full_atlas
        spatlas_path.write_text(json.dumps(spatlas, indent=2), encoding="utf-8", newline="\n")

    spjson_path = SPINE_OUT / "imagination_beast.spjson"
    spjson_raw = spjson_path.read_text(encoding="utf-8")
    spjson = json.loads(spjson_raw)
    default_skin = next(s for s in spjson["skins"] if s["name"] == "default")
    realism_attachments = copy.deepcopy(default_skin["attachments"])
    for slot_name, slot_atts in realism_attachments.items():
        for att_name, att in slot_atts.items():
            orig_path = att.get("path", att_name)
            att["path"] = f"realism/{orig_path}"

    # Rebuild ONLY realism skin's `torso_mesh` & `jaw_lower` Spine mesh triangles so the closed upper lip
    # and closed lower jaw throat pleats have 100% triangle coverage (ZERO staircase hole over the closed mouth!)
    # while preserving bit-exact 1:1 atlas UVs (xy/size) and leaving skins 1-7 completely untouched!
    bone_idx = {b["name"]: i for i, b in enumerate(spjson["bones"])}
    setup_world = rig_mod.eval_setup_world(spjson)
    bone_setup_spine = {bone_idx[b["name"]]: (setup_world[b["name"]][4], setup_world[b["name"]][5]) for b in spjson["bones"]}

    def rebuild_realism_mesh_attachment(slot_name: str, im: Image.Image, weight_fn, spacing: int) -> dict:
        pm = parts_meta["parts"][slot_name]
        v_loc, uvs, tris = rig_mod.build_grid_mesh(im, spacing=spacing)
        v_full = np.column_stack([v_loc[:, 0] + pm["x0"], v_loc[:, 1] + pm["y0"]])
        wpts = rig_mod.px_to_spine_arr(v_full)
        wl = weight_fn(v_full)
        return {
            "type": "mesh",
            "path": f"realism/{slot_name}",
            "uvs": [round(float(v), 5) for v in uvs.flatten()],
            "triangles": tris,
            "vertices": rig_mod.encode_weighted_vertices(wpts, wl, bone_setup_spine),
            "hull": 0,
            "width": im.width,
            "height": im.height,
        }

    realism_attachments["torso_mesh"]["torso_mesh"] = rebuild_realism_mesh_attachment(
        "torso_mesh",
        realism_parts["torso_mesh"],
        lambda vf: rig_mod.compute_torso_weights(vf, bone_idx),
        spacing=18,
    )
    # Documentary closed-mouth jaw coupling (0.78 spine_head + 0.22 jaw_bone):
    # - In idle_loop (jaw_bone <= 6.5 deg): subtle 1.4 deg throat breathing stays 100% sealed under the closed lip!
    # - In brush_sweep / starry_deluge (jaw_bone <= 31 deg): parts realistically ~6.8 deg revealing only smooth dark mouth_interior!
    jaw_open_ratio = 0.22
    head_bi = bone_idx["spine_head"]
    jaw_bi = bone_idx["jaw_bone"]
    realism_attachments["jaw_lower"]["jaw_lower"] = rebuild_realism_mesh_attachment(
        "jaw_lower",
        realism_parts["jaw_lower"],
        lambda vf: [[(head_bi, 1.0 - jaw_open_ratio), (jaw_bi, jaw_open_ratio)] for _ in range(len(vf))],
        spacing=22,
    )
    # Scale mouth_interior's jaw_bone weight by the exact same jaw_open_ratio so it tracks jaw_lower 1:1
    def realism_mouth_weights(vf: np.ndarray) -> list[list[tuple[int, float]]]:
        base_wl = rig_mod.compute_mouth_weights(vf, head_bi, jaw_bi)
        out_wl: list[list[tuple[int, float]]] = []
        for wl in base_wl:
            wj = sum(w for b, w in wl if b == jaw_bi) * jaw_open_ratio
            wh = 1.0 - wj
            if wj < 1e-4:
                out_wl.append([(head_bi, 1.0)])
            else:
                out_wl.append([(head_bi, wh), (jaw_bi, wj)])
        return out_wl

    realism_attachments["mouth_interior"]["mouth_interior"] = rebuild_realism_mesh_attachment(
        "mouth_interior",
        realism_parts["mouth_interior"],
        realism_mouth_weights,
        spacing=18,
    )

    spjson["skins"] = [s for s in spjson["skins"] if s["name"] != "realism"]
    spjson["skins"].append({"name": "realism", "attachments": realism_attachments})
    new_spjson_raw = json.dumps(spjson, separators=(",", ":"))
    if new_spjson_raw != spjson_raw.rstrip("\r\n"):
        spjson_path.write_text(new_spjson_raw, encoding="utf-8", newline="\n")

    # Verify exact 8 pages & 8 skins
    atlas_pages = [l.strip() for l in full_atlas.splitlines() if l.strip().endswith(".png")]
    skin_names = [s["name"] for s in spjson["skins"]]
    expected_skins = ["default", "collage", "picasso", "inkwash", "aero", "maximalist", "ascii", "realism"]
    assert len(atlas_pages) == 8, f"Expected 8 atlas pages, got {len(atlas_pages)}: {atlas_pages}"
    assert skin_names == expected_skins, f"Unexpected skins: {skin_names}"
    print(f"[Realism Spine Skin] Packed 12 parts -> {page_out_path.name} ({PW}x{PH}); pages={len(atlas_pages)} skins={skin_names}")

    # Build comprehensive visual audit sheet:
    # Top row: Reconstructed full Realism whale vs default whale on overcast Atlantic slate
    # Bottom 3x4 grid: All 12 extracted parts over dark checkerboard!
    def comp_layer(dst: np.ndarray, part_arr: np.ndarray, bx: int, by: int) -> None:
        ph_l, pw_l = part_arr.shape[:2]
        a = part_arr[:, :, 3:4].astype(np.float32) / 255.0
        dst[by:by + ph_l, bx:bx + pw_l] = (
            dst[by:by + ph_l, bx:bx + pw_l] * (1.0 - a) + part_arr[:, :, :3].astype(np.float32) * a
        )

    recon_bg = np.full((H, W, 3), (44, 54, 62), dtype=np.float32)
    for lname in ["fin_far", "mouth_interior", "torso_mesh", "eye_iris", "jaw_lower", "fin_near"]:
        pm = parts_meta["parts"][lname]
        comp_layer(recon_bg, np.array(realism_parts[lname]), pm["x0"], pm["y0"])
    orig_vis = (
        np.full((H, W, 3), (24, 30, 48), dtype=np.float32) * (1.0 - orig_clean[:, :, 3:4].astype(np.float32) / 255.0)
        + orig_clean[:, :, :3].astype(np.float32) * (orig_clean[:, :, 3:4].astype(np.float32) / 255.0)
    )

    top_h = 398
    top_pair = np.hstack([
        cv2.resize(orig_vis.astype(np.uint8), (702, top_h), interpolation=cv2.INTER_AREA),
        cv2.resize(np.clip(recon_bg, 0, 255).astype(np.uint8), (702, top_h), interpolation=cv2.INTER_AREA),
    ])

    cell_w, cell_h = 351, 220
    grid_rows, grid_cols = 3, 4
    sheet_w = cell_w * grid_cols  # 1404
    sheet_h = top_h + cell_h * grid_rows + 28
    audit_im = Image.new("RGB", (sheet_w, sheet_h), (14, 18, 24))
    audit_im.paste(Image.fromarray(top_pair), (0, 28))
    dr = ImageDraw.Draw(audit_im)
    dr.rectangle([0, 0, sheet_w, 28], fill=(14, 18, 24))
    dr.text(
        (10, 8),
        f"REALISM SPINE SKIN AUDIT (Page 8 / 8) | Top: Default vs Reconstructed Humpback (IoU={final_iou:.4f}) | Bottom: All 12 Parts on Checkerboard",
        fill=(234, 240, 246),
    )

    part_order = [
        "torso_mesh", "fin_near", "fin_far", "jaw_lower",
        "mouth_interior", "eye_iris", "ribbon_cobalt", "ribbon_gold",
        "ribbon_crimson", "doodle_star_a", "doodle_star_b", "doodle_crescent",
    ]
    for idx, pname in enumerate(part_order):
        r, c = divmod(idx, grid_cols)
        gx0 = c * cell_w
        gy0 = 28 + top_h + r * cell_h
        chk = _make_checkerboard(cell_h, cell_w, cell=14)
        cell_im = Image.fromarray(chk, "RGB")
        pim = realism_parts[pname]
        max_tw, max_th = cell_w - 20, cell_h - 34
        sc = min(max_tw / max(1, pim.width), max_th / max(1, pim.height), 1.8)
        nw = max(1, int(round(pim.width * sc)))
        nh = max(1, int(round(pim.height * sc)))
        thumb = pim.resize((nw, nh), Image.Resampling.LANCZOS)
        ox = (cell_w - nw) // 2
        oy = 24 + (cell_h - 24 - nh) // 2
        cell_im.paste(thumb, (ox, oy), thumb)
        cd = ImageDraw.Draw(cell_im)
        cd.rectangle([0, 0, cell_w, 22], fill=(18, 22, 28))
        cd.rectangle([0, 0, cell_w - 1, cell_h - 1], outline=(58, 68, 80), width=1)
        pa = np.array(pim)[:, :, 3]
        cd.text((8, 5), f"{pname} ({pim.width}x{pim.height}) maxA={int(pa.max())}", fill=(224, 232, 240))
        audit_im.paste(cell_im, (gx0, gy0))

    audit_path = REALISM_WORK / "realism_skin_audit.png"
    audit_im.save(audit_path)
    return {
        "page_path": str(page_out_path),
        "page_size": f"{PW}x{PH}",
        "iou": round(final_iou, 4),
        "shift": best_shift,
        "pages": atlas_pages,
        "skins": skin_names,
        "aligned_audit": str(REALISM_WORK / "realism_whale_aligned.png"),
        "skin_audit": str(audit_path),
    }


# ==============================================================================
# 3. STS2 FLAT-VECTOR POWER UI ICON FOR THINGS_DISENCHANTED_POWER (【祛魅】)
# ==============================================================================
def build_disenchanted_power_icon() -> dict[str, str]:
    POWER_OUT.mkdir(parents=True, exist_ok=True)
    ATLAS_SPRITE_OUT.mkdir(parents=True, exist_ok=True)
    REALISM_WORK.mkdir(parents=True, exist_ok=True)

    raw_rgb = np.array(Image.open(SRC_DIR / "things_disenchanted_power_raw.jpg").convert("RGB"))
    # Pure #00FF00 background around solid circular camera-aperture sticker border (#4A4E54)
    rgba = chroma_key_realism_green(raw_rgb, allow_interior_holes=False, min_fg_area=100)

    ys, xs = np.where(rgba[:, :, 3] > 24)
    assert len(xs) > 0, "Empty Disenchanted power icon!"
    crop = rgba[int(ys.min()):int(ys.max()) + 1, int(xs.min()):int(xs.max()) + 1]
    ch, cw = crop.shape[:2]
    target_box = 212  # 212/256 = 82.8% fill with neat 22px transparent padding (authentic STS2 power scale)
    sc = min(target_box / max(1, cw), target_box / max(1, ch))
    nw, nh = max(1, int(round(cw * sc))), max(1, int(round(ch * sc)))
    resized = cv2.resize(crop, (nw, nh), interpolation=cv2.INTER_AREA)

    canvas_256 = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    ox = (256 - nw) // 2
    oy = (256 - nh) // 2
    canvas_256.alpha_composite(Image.fromarray(resized, "RGBA"), (ox, oy))

    out_256 = POWER_OUT / "things_disenchanted_power.png"
    bled_256 = Image.fromarray(bleed_transparent_rgb(np.array(canvas_256), iterations=2), "RGBA")
    bled_256.save(out_256, optimize=True)

    out_64 = POWER_OUT / "things_disenchanted_power_packed.png"
    packed_64 = canvas_256.resize((64, 64), Image.Resampling.LANCZOS)
    bled_64 = Image.fromarray(bleed_transparent_rgb(np.array(packed_64), iterations=2), "RGBA")
    bled_64.save(out_64, optimize=True)

    tres_path = ATLAS_SPRITE_OUT / "things_disenchanted_power.tres"
    tres_path.write_text(
        '[gd_resource type="AtlasTexture" load_steps=2 format=3]\n'
        '[ext_resource type="Texture2D" path="res://images/powers/things_disenchanted_power_packed.png" id="1"]\n'
        '[resource]\n'
        'atlas = ExtResource("1")\n'
        'region = Rect2(0, 0, 64, 64)\n',
        encoding="utf-8",
        newline="\n",
    )

    # Visual audit sheet: 256px + 128px + 64px + 32px over dark combat UI, mid storm slate, and bright overcast light!
    audit = Image.new("RGB", (820, 344), (24, 28, 36))
    d = ImageDraw.Draw(audit)
    d.rectangle([0, 0, 820, 24], fill=(14, 18, 24))
    d.text((10, 6), "THINGS_DISENCHANTED_POWER AUDIT | 256px / 128px / 64px / 32px on Dark, Storm-Slate & Light Overcast", fill=(234, 240, 246))
    d.rectangle([0, 24, 300, 344], fill=(22, 26, 34))
    d.rectangle([300, 24, 560, 344], fill=(84, 94, 104))
    d.rectangle([560, 24, 820, 344], fill=(226, 232, 238))

    audit.paste(canvas_256, (22, 56), canvas_256)
    p128 = canvas_256.resize((128, 128), Image.Resampling.LANCZOS)
    p32 = canvas_256.resize((32, 32), Image.Resampling.LANCZOS)
    for bx in (300, 560):
        audit.paste(p128, (bx + 66, 54), p128)
        audit.paste(packed_64, (bx + 54, 220), packed_64)
        audit.paste(p32, (bx + 158, 236), p32)
    audit_path = REALISM_WORK / "realism_power_audit.png"
    audit.save(audit_path)
    print(f"[Disenchanted Power Icon] Built 256x256, 64x64 RGBA & .tres -> {POWER_OUT}")
    return {
        "icon_256": str(out_256),
        "icon_64": str(out_64),
        "tres": str(tres_path),
        "power_audit": str(audit_path),
    }


def write_manifest(spine_info: dict, power_info: dict) -> None:
    manifest = {
        "style": "realism",
        "theme": "Beast of Realism — Photorealistic North Atlantic Humpback Whale & Stormy Basalt Coast Lighthouse (现实之兽)",
        "generator": "image-generator (Antigravity built-in) + build_realism_assets.py + pack_imagination_worlds.py",
        "spine": spine_info,
        "power": power_info,
        "world_assets": {
            "corridor": "images/rooms/imagination_beast/realism_corridor.png",
            "corridor_flow": "images/rooms/imagination_beast/realism_corridor_flow.png",
            "sky": "images/rooms/imagination_beast/realism_sky_panorama.png",
            "sky_flow": "images/rooms/imagination_beast/realism_sky_flow.png",
        },
    }
    (SRC_DIR / "manifest.json").write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8", newline="\n")


def main() -> None:
    if "--skin-only" in sys.argv:
        build_realism_spine_skin()
        print("REALISM_SKIN_BUILD_PASS")
        return
    if "--power-only" in sys.argv:
        build_disenchanted_power_icon()
        print("REALISM_POWER_ICON_BUILD_PASS")
        return

    spine_info = build_realism_spine_skin()
    power_info = build_disenchanted_power_icon()
    write_manifest(spine_info, power_info)
    print("REALISM_ALL_ASSETS_BUILD_PASS")


if __name__ == "__main__":
    main()
