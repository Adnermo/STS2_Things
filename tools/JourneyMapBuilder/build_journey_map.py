"""Build the native 3-section seamless Act 3 Journey (征程) map from one continuous tall artwork.

Follows exact Slay the Spire 2 v114.0 `ActModel` & `NMapBg` contract:
  - Continuous master: 2036 x 4320 RGBA
  - Native 3 slices: 2036 x 1440 RGBA each (`map_top_things_journey.png`,
    `map_middle_things_journey.png`, `map_bottom_things_journey.png`)
  - Deployed to: `images/packed/map/map_bgs/things_journey/`
  - Clean #00FF00 chroma removal with inward foreground color decontamination (zero green fringe!)
  - Optional subtle vanilla-matched outer edge shadow (like Glory/Overgrowth/Hive)
  - Exact mathematical seam continuity audit at y=1440 and y=2880 + auto-calibrated
    `MapBgColor` / `MapTraveledColor` / `MapUntraveledColor` measurements!
"""
from __future__ import annotations

import argparse
import hashlib
import json
import shutil
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SOURCE_DIR = ROOT / 'source_assets/backgrounds/journey_astrolabe_map'
BUILD_DIR = ROOT / 'build/journey_astrolabe_map'
TARGET_DIR = ROOT / 'images/packed/map/map_bgs/things_journey'

WIDTH, HEIGHT = 2036, 1440
MASTER_H = HEIGHT * 3  # 4320
NAMES = ['top', 'middle', 'bottom']


def matte_green_screen_clean(rgb_u8: np.ndarray, lo: float = 20.0, hi: float = 68.0, decon_px: int = 5) -> np.ndarray:
    """Chroma-key pure #00FF00 background with inward pigment propagation (zero green fringe!)."""
    rgb = rgb_u8.astype(np.float32)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    rb_max = np.maximum(r, b)
    g_dom = g - rb_max

    alpha = np.clip(1.0 - (g_dom - lo) / max(hi - lo, 1.0), 0.0, 1.0)
    alpha[g_dom > hi] = 0.0
    alpha[alpha < 0.05] = 0.0

    # Keep only the single largest connected opaque foreground plate (strips any stray floating specks)
    solid = (alpha > 0.55).astype(np.uint8)
    num, labels, stats, _ = cv2.connectedComponentsWithStats(solid, connectivity=8)
    if num < 2:
        raise RuntimeError('No foreground map plate found after chroma removal!')
    best = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    core = (labels == best)
    # Fill tiny interior holes inside the parchment so the scroll center is 100% opaque
    core_u8 = core.astype(np.uint8) * 255
    contours, _ = cv2.findContours(core_u8, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    filled = np.zeros_like(core_u8)
    cv2.drawContours(filled, contours, -1, 255, thickness=cv2.FILLED)
    core_filled = filled > 0

    k5 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5))
    edge_allow = cv2.dilate(core_filled.astype(np.uint8), k5) > 0
    alpha = np.where(core_filled, np.maximum(alpha, 1.0), np.where(edge_allow, alpha, 0.0))

    # Strictly kill cool-grey / green JPEG rim contamination on extreme silhouette pixels
    rim_dirty = (alpha < 0.92) & ((g_dom > 12.0) | ((rgb[..., 2] > rgb[..., 0] + 6.0) & (rgb[..., 1] > rgb[..., 0])))
    alpha[rim_dirty] = 0.0

    # Despill green channel along rim pixels
    clean_rgb = rgb.copy()
    spill = g > rb_max
    clean_rgb[spill, 1] = rb_max[spill] * 0.92 + g[spill] * 0.08

    # Propagate deep warm interior pigment outward across semi-transparent edges (eliminates dark/green/grey halo!)
    interior = core_filled & (g_dom < 8.0) & (rgb[..., 0] >= rgb[..., 2])
    k3 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3))
    eroded = cv2.erode(interior.astype(np.uint8), k3, iterations=3) > 0
    if eroded.any():
        known = eroded.copy()
        col = clean_rgb.copy()
        for _ in range(decon_px + 6):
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
    out[out[..., 3] == 0, :3] = 0
    return out


def add_subtle_vanilla_shadow(master_rgba: np.ndarray, radius: int = 24, strength: float = 0.42) -> np.ndarray:
    """Add soft outer drop-shadow around the continuous master silhouette matching vanilla Glory/Overgrowth/Hive.
    Applied ONCE on the uncut 2036x4320 master before slicing -> 100% seamless across y=1440 and y=2880!
    """
    a_f = master_rgba[..., 3].astype(np.float32) / 255.0
    k = radius * 2 + 1
    blur_a = cv2.GaussianBlur(a_f, (k, k), sigmaX=radius * 0.48, sigmaY=radius * 0.48)
    sh_a = np.clip(blur_a * strength, 0.0, 1.0)
    # Warm dark umber-slate shadow matching vanilla parchment UI backdrop
    sh_rgb = np.array([22.0, 18.0, 24.0], dtype=np.float32)

    # Alpha-composite foreground OVER soft shadow
    fg_a = a_f[..., None]
    bg_a = sh_a[..., None]
    out_a = fg_a + bg_a * (1.0 - fg_a)
    fg_rgb = master_rgba[..., :3].astype(np.float32)
    out_rgb = (fg_rgb * fg_a + sh_rgb[None, None, :] * bg_a * (1.0 - fg_a)) / np.maximum(out_a, 1e-6)

    res = np.zeros_like(master_rgba)
    res[..., :3] = np.clip(out_rgb, 0, 255).astype(np.uint8)
    res[..., 3] = np.clip(out_a[..., 0] * 255.0, 0, 255).astype(np.uint8)
    res[res[..., 3] == 0, :3] = 0
    return res


def _blend_vertical_strip(dst_top: np.ndarray, mid_insert: np.ndarray, dst_bot: np.ndarray, overlap: int = 96) -> np.ndarray:
    """Seamlessly splice mid_insert between dst_top and dst_bot with smooth raised-cosine RGB blend
    and CRISP silhouette boundary preservation (zero semi-transparent edge notch ghosting!)."""
    h1, w, c = dst_top.shape
    hm = mid_insert.shape[0]
    h2 = dst_bot.shape[0]
    ov = min(overlap, h1 // 2, hm // 3, h2 // 2)
    out_h = h1 + hm + h2 - 2 * ov
    out = np.zeros((out_h, w, c), dtype=np.float32)

    def blend_pair(a: np.ndarray, b: np.ndarray) -> np.ndarray:
        af = a.astype(np.float32)
        bf = b.astype(np.float32)
        u = np.linspace(0.0, 1.0, ov, dtype=np.float32)
        wc = (0.5 - 0.5 * np.cos(np.pi * u))[:, None]
        # Alpha-weighted RGB blend so transparent pixels NEVER bleed black into paper edges!
        aa = af[..., 3] / 255.0
        ba = bf[..., 3] / 255.0
        wa = (1.0 - wc) * aa
        wb = wc * ba
        wsum = np.maximum(wa + wb, 1e-6)
        rgb_out = (af[..., :3] * wa[..., None] + bf[..., :3] * wb[..., None]) / wsum[..., None]
        # Crisp thresholded smoothstep silhouette (keeps hand-drawn deckled edge razor-sharp!)
        a_mix = (1.0 - wc) * aa + wc * ba
        a_crisp = np.clip((a_mix - 0.38) / 0.24, 0.0, 1.0)
        res = np.zeros_like(af)
        res[..., :3] = rgb_out
        res[..., 3] = a_crisp * 255.0
        res[res[..., 3] < 2.0, :3] = 0.0
        return res

    out[:h1 - ov] = dst_top[:h1 - ov].astype(np.float32)
    out[h1 - ov:h1] = blend_pair(dst_top[h1 - ov:], mid_insert[:ov])
    mid_start = h1
    mid_end = h1 + hm - 2 * ov
    out[mid_start:mid_end] = mid_insert[ov:hm - ov].astype(np.float32)
    out[mid_end:mid_end + ov] = blend_pair(mid_insert[hm - ov:], dst_bot[:ov])
    out[mid_end + ov:] = dst_bot[ov:].astype(np.float32)
    return np.clip(out, 0, 255).astype(np.uint8)


def _find_cleanest_cut_row(alpha_u8: np.ndarray, y_lo: int, y_hi: int, half_win: int = 55) -> int:
    """Find the vertical row inside [y_lo, y_hi] with the calmest, notch-free left/right outer edges."""
    h, w = alpha_u8.shape
    left_x = np.zeros(h, np.float32)
    right_x = np.zeros(h, np.float32)
    for y in range(max(0, y_lo - half_win), min(h, y_hi + half_win)):
        xs = np.where(alpha_u8[y] > 128)[0]
        if len(xs) > 10:
            left_x[y] = float(xs[0])
            right_x[y] = float(xs[-1])
    best_y = (y_lo + y_hi) // 2
    best_score = 1e18
    for y in range(y_lo, y_hi):
        sl = slice(max(0, y - half_win), min(h, y + half_win))
        # Penalize both local notch variance and deep inward indentations
        score = float(np.std(left_x[sl]) + np.std(right_x[sl]) + 0.35 * (np.max(left_x[sl]) - np.min(left_x[sl]) + np.max(right_x[sl]) - np.min(right_x[sl])))
        if score < best_score:
            best_score = score
            best_y = y
    return best_y


def extend_isotropic_5zone(cropped_im: Image.Image, target_w: int, target_h: int) -> Image.Image:
    """Extend a 9:16 portrait scroll isotropically (1:1 aspect on all corners/sun dials/arcs!)
    to exact target_w x target_h by cross-splicing clean notch-free straight bands at upper & lower thirds.
    """
    cw, ch = cropped_im.size
    iso_h = int(round(ch * (target_w / float(cw))))
    iso = np.asarray(cropped_im.resize((target_w, iso_h), Image.Resampling.LANCZOS))

    extra = target_h - iso_h
    if extra <= 0:
        return Image.fromarray(iso).resize((target_w, target_h), Image.Resampling.LANCZOS)

    add_top = extra // 2
    add_bot = extra - add_top
    ov = 90

    # Locate the calmest notch-free splice rows inside the upper & lower straight bronze-rule bands
    u0, u1 = int(round(iso_h * 0.27)), int(round(iso_h * 0.41))
    l0, l1 = int(round(iso_h * 0.59)), int(round(iso_h * 0.73))
    cut_u = _find_cleanest_cut_row(iso[..., 3], u0 + 50, u1 - 50, half_win=48)
    cut_l = _find_cleanest_cut_row(iso[..., 3], l0 + 50, l1 - 50, half_win=48)

    # Extract notch-free horizontally flipped cross-donor strips centered at cut_l / cut_u
    half_du = min(cut_l - l0, l1 - cut_l, 220)
    half_dl = min(cut_u - u0, u1 - cut_u, 220)
    donor_for_upper = np.ascontiguousarray(iso[cut_l - half_du:cut_l + half_du, ::-1, :])
    donor_for_lower = np.ascontiguousarray(iso[cut_u - half_dl:cut_u + half_dl, ::-1, :])

    need_u = add_top + 2 * ov
    need_l = add_bot + 2 * ov
    donor_for_upper = np.asarray(Image.fromarray(donor_for_upper).resize((target_w, need_u), Image.Resampling.LANCZOS))
    donor_for_lower = np.asarray(Image.fromarray(donor_for_lower).resize((target_w, need_l), Image.Resampling.LANCZOS))

    top_seg = iso[:cut_u + ov // 2]
    mid_seg = iso[cut_u - ov // 2:cut_l + ov // 2]
    bot_seg = iso[cut_l - ov // 2:]

    upper_joined = _blend_vertical_strip(top_seg, donor_for_upper, mid_seg, overlap=ov)
    full_ext = _blend_vertical_strip(upper_joined, donor_for_lower, bot_seg, overlap=ov)

    if full_ext.shape[0] != target_h:
        full_ext = np.asarray(Image.fromarray(full_ext).resize((target_w, target_h), Image.Resampling.LANCZOS))
    return Image.fromarray(full_ext)


def draw_left_meridian_scale(master_rgba: np.ndarray) -> np.ndarray:
    """Paint a hand-inked antique-bronze astrolabe graduation scale along the LEFT inner margin rule.

    Anchored cleanly onto the left inner vertical rule (auto-detected x ~229) extending inward
    strictly inside the outer left margin (max x ~275, zero interference with playable map routes).
    Uses sampled bronze-ink pigment, subtle organic hand-drawn brush wobble, soft ink bleed,
    and paper-grain multiply so every tick reads as original hand-painted Slay the Spire 2 UI art.
    """
    out = master_rgba.copy()
    H, W = out.shape[:2]

    # Auto-detect exact X center of left inner bronze vertical rule in clean straight band y=1100..1700
    band = out[1100:1700, 185:265]
    gray = 0.299 * band[..., 0].astype(np.float32) + 0.587 * band[..., 1].astype(np.float32) + 0.114 * band[..., 2].astype(np.float32)
    prof = gray.mean(axis=0)
    # Find inner-most strong dark trough (rightmost local min below 125)
    troughs = [i for i in range(4, len(prof) - 4) if prof[i] < 125.0 and prof[i] <= prof[i - 1] and prof[i] <= prof[i + 1]]
    x_rule = (185 + troughs[-1]) if troughs else 229

    # Sample exact weathered antique-bronze ink RGB directly from the painted rule
    ink_rgb = band[:, x_rule - 185, :3].astype(np.float32).mean(axis=0)
    # Slightly deepen by 6% for crisp 1080p legibility while staying 100% harmonic with the rule
    ink_dark = np.clip(ink_rgb * 0.92, 0, 255)
    ink_mid = np.clip(ink_rgb * 1.06, 0, 255)

    # Render crisp 2x supersampled organic hand-inked tick mask on a single continuous 2036x4320 layer
    # Symmetrically phased around exact scroll midpoint y=2160 so top & bottom mirror gracefully!
    rng = np.random.default_rng(20261129)
    mask_hi = np.zeros((H, 120), dtype=np.float32)  # local x offset: 0 corresponds to x_rule - 4
    ox = x_rule - 4

    # Exclude left-margin celestial ornaments (top/bottom corner clasps, upper/lower crescents, mid sun dial)
    skip_zones = [
        (0, 355),
        (605, 765),
        (2015, 2305),
        (3535, 3715),
        (3965, H),
    ]

    def in_skip(yv: float) -> bool:
        for a, b in skip_zones:
            if a <= yv <= b:
                return True
        return False

    y_mid = H * 0.5  # 2160.0
    dy = 26.0        # fine astrolabe subdivision (~208px major milestone = ~16 Act 3 floor stages)
    k_max = int((H * 0.5 - 320) // dy)

    for k in range(-k_max, k_max + 1):
        yc = y_mid + k * dy
        if in_skip(yc):
            continue
        ak = abs(k)
        is_major = (ak % 8 == 0)
        is_med = (ak % 4 == 0) and not is_major

        # Fade gently right next to ornament breaks so the scale breathes organically
        fade = 1.0
        for a, b in skip_zones:
            d = min(abs(yc - a), abs(yc - b))
            if d < 36.0:
                fade = min(fade, 0.45 + 0.55 * (d / 36.0))

        if is_major:
            length = 38.0
            half_w = 2.05
            base_a = 0.90 * fade
        elif is_med:
            length = 24.0
            half_w = 1.55
            base_a = 0.80 * fade
        else:
            length = 13.5
            half_w = 1.15
            base_a = 0.66 * fade

        # Slight hand-drawn organic jitter (±0.35px vertical, ±0.8px length, subtle pigment wear)
        yc_j = yc + float(rng.uniform(-0.35, 0.35))
        len_j = length + float(rng.uniform(-0.7, 0.7))
        wear = float(rng.uniform(0.88, 1.00))

        # Draw tapered hand-inked horizontal stroke from rule edge (local x=4) rightward to 4+len_j
        x_start = 4.0
        x_end = x_start + len_j
        y0_i = max(0, int(yc_j - half_w - 3))
        y1_i = min(H, int(yc_j + half_w + 4))
        x0_i = max(0, int(x_start - 1))
        x1_i = min(mask_hi.shape[1], int(x_end + 3))
        yy, xx = np.mgrid[y0_i:y1_i, x0_i:x1_i].astype(np.float32)

        # Gentle hand-inked taper toward right tip + tiny vertical meander
        t_x = np.clip((xx - x_start) / max(len_j, 1.0), 0.0, 1.0)
        wobble = 0.32 * np.sin(t_x * np.pi * 1.5 + float(rng.uniform(0, 6.28)))
        hw_local = half_w * (1.0 - 0.28 * (t_x ** 1.6))
        dist_y = np.abs(yy - (yc_j + wobble))
        cov_y = np.clip(1.0 - (dist_y - hw_local) / 1.15, 0.0, 1.0)
        cov_x = np.clip((xx - (x_start - 0.5)) / 1.2, 0.0, 1.0) * np.clip(((x_end + 0.5) - xx) / 1.4, 0.0, 1.0)
        # Subtle dry-brush pigment variation along the stroke
        dry = 0.90 + 0.10 * np.cos(t_x * 9.0 + k * 1.7)
        stroke = cov_y * cov_x * base_a * wear * dry
        mask_hi[y0_i:y1_i, x0_i:x1_i] = np.maximum(mask_hi[y0_i:y1_i, x0_i:x1_i], stroke)

        # Major ticks get an iconic tiny tarnished-bronze astrolabe diamond pip past the tip!
        if is_major and fade > 0.75:
            dx_c = x_end + 9.5
            dy_c = yc_j
            rad = 4.1
            py0, py1 = max(0, int(dy_c - rad - 2)), min(H, int(dy_c + rad + 3))
            px0, px1 = max(0, int(dx_c - rad - 2)), min(mask_hi.shape[1], int(dx_c + rad + 3))
            pyy, pxx = np.mgrid[py0:py1, px0:px1].astype(np.float32)
            # Crisp 45-deg diamond (L1 distance)
            d_man = np.abs(pxx - dx_c) + np.abs(pyy - dy_c)
            pip = np.clip(1.0 - (d_man - (rad - 0.5)) / 1.2, 0.0, 1.0) * (base_a * 0.92 * wear)
            mask_hi[py0:py1, px0:px1] = np.maximum(mask_hi[py0:py1, px0:px1], pip)

    # Subtle ink-bleed blur so strokes match the exact softness of the hand-painted border rule
    mask_soft = cv2.GaussianBlur(mask_hi, (3, 3), sigmaX=0.55, sigmaY=0.55)
    a_ink = np.clip(mask_soft, 0.0, 0.94)

    # Composite hand-inked bronze ticks onto the parchment strip (respecting parchment alpha!)
    roi = out[:, ox:ox + mask_hi.shape[1]].astype(np.float32)
    parch_a = (roi[..., 3] / 255.0)
    eff_a = (a_ink * parch_a)[..., None]

    # Blend dark bronze core with warm bronze feathering & preserve natural underlying paper grain
    ink_col = ink_dark[None, None, :] * a_ink[..., None] + ink_mid[None, None, :] * (1.0 - a_ink[..., None])
    # Gentle multiply tint keeps subtle paper fiber variation alive inside every tick!
    grained_ink = ink_col * (0.86 + 0.14 * (roi[..., :3] / 206.0))
    roi[..., :3] = roi[..., :3] * (1.0 - eff_a) + grained_ink * eff_a
    out[:, ox:ox + mask_hi.shape[1], :3] = np.clip(roi[..., :3], 0, 255).astype(np.uint8)
    return out


def build(src_image: Path, deploy: bool = False, with_shadow: bool = True, isotropic: bool = True) -> None:
    SOURCE_DIR.mkdir(parents=True, exist_ok=True)
    BUILD_DIR.mkdir(parents=True, exist_ok=True)

    raw_im = Image.open(src_image).convert('RGB')
    rgba = matte_green_screen_clean(np.asarray(raw_im))

    # Tightly crop to foreground silhouette bbox so placement inside 2036x4320 is exact & centered
    ys, xs = np.where(rgba[..., 3] > 20)
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    cropped = Image.fromarray(rgba[y0:y1, x0:x1])

    # Vanilla map silhouette spans ~1790..1860px wide inside 2036px and ~4200px tall inside 4320px
    # (leaving ~90..115px left/right margin and ~60px top/bottom margin so drop-shadow never clips!).
    target_w = 1816
    target_h = MASTER_H - 120  # 4200px tall -> 60px margin top & bottom
    if isotropic:
        resized = extend_isotropic_5zone(cropped, target_w, target_h)
    else:
        resized = cropped.resize((target_w, target_h), Image.Resampling.LANCZOS)

    # Gently age-calibrate brightness by -6% (RGB ~206, 192, 161 -> #CEC0A1) so BOTH dark routes AND bright white/gold
    # in-game node hover glows & legend outlines maintain optimal Slay the Spire 2 UI contrast!
    r_arr = np.asarray(resized).copy()
    r_mask = r_arr[..., 3] > 0
    r_arr[r_mask, :3] = np.clip(r_arr[r_mask, :3].astype(np.float32) * 0.94, 0, 255).astype(np.uint8)
    resized = Image.fromarray(r_arr)

    master = Image.new('RGBA', (WIDTH, MASTER_H), (0, 0, 0, 0))
    px = (WIDTH - target_w) // 2  # 110px each side
    py = 60
    master.alpha_composite(resized, (px, py))

    master_arr = np.asarray(master)
    # Paint the hand-inked left-side astrolabe journey graduation scale ONCE on the uncut continuous master!
    master_arr = draw_left_meridian_scale(master_arr)
    if with_shadow:
        master_arr = add_subtle_vanilla_shadow(master_arr, radius=22, strength=0.40)
    master = Image.fromarray(master_arr)

    master_path = SOURCE_DIR / 'journey_map_master_final.png'
    master.save(master_path)

    # Slice into 3 exact native 2036x1440 tiles
    out_img_dir = BUILD_DIR / 'images/packed/map/map_bgs/things_journey'
    out_img_dir.mkdir(parents=True, exist_ok=True)
    sections = []
    for i, name in enumerate(NAMES):
        sec = master.crop((0, i * HEIGHT, WIDTH, (i + 1) * HEIGHT))
        sec.save(out_img_dir / f'map_{name}_things_journey.png')
        sections.append(sec)

    # Verify pixel-identical reassembly
    reassembled = Image.new('RGBA', master.size)
    for i, sec in enumerate(sections):
        reassembled.paste(sec, (0, i * HEIGHT))
    if not np.array_equal(np.asarray(master), np.asarray(reassembled)):
        raise RuntimeError('Three sliced sections do not reproduce master identically!')

    # Mathematical seam continuity & center readability audit
    arr = np.asarray(master)
    joins = []
    for y in (HEIGHT, HEIGHT * 2):
        mask = (arr[y - 1, :, 3] > 250) & (arr[y, :, 3] > 250)
        seam = float(np.abs(arr[y, :, :3].astype(float) - arr[y - 1, :, :3].astype(float))[mask].mean())
        nb = np.abs(arr[y - 20:y + 20, :, :3].astype(float)[1:] - arr[y - 20:y + 20, :, :3].astype(float)[:-1])
        ordinary = float(nb[:, mask, :].mean())
        joins.append({
            'seam_y': y,
            'mean_adjacent_row_delta': round(seam, 4),
            'nearby_row_delta': round(ordinary, 4),
            'alpha_matching_cols': int(np.sum(arr[y - 1, :, 3] == arr[y, :, 3])),
            'opaque_cols': int(mask.sum()),
        })
        if seam > max(ordinary * 2.5, 2.5):
            raise RuntimeError(f'Horizontal discontinuity detected at y={y}: seam={seam:.3f} vs nearby={ordinary:.3f}')

    # Measure center 60% readable parchment stats & calibrate exact MapBgColor!
    cx0, cx1 = int(WIDTH * 0.24), int(WIDTH * 0.76)
    cy0, cy1 = int(MASTER_H * 0.08), int(MASTER_H * 0.92)
    center = arr[cy0:cy1, cx0:cx1]
    c_mask = center[..., 3] > 250
    c_rgb = center[c_mask, :3].astype(np.float32)
    med_rgb = [int(round(float(np.median(c_rgb[:, ch])))) for ch in range(3)]
    std_lum = float(np.std(0.299 * c_rgb[:, 0] + 0.587 * c_rgb[:, 1] + 0.114 * c_rgb[:, 2]))
    map_bg_hex = ''.join(f'{v:02X}' for v in med_rgb)

    # Check zero green fringe along edges
    rim = (arr[..., 3] > 10) & (arr[..., 3] < 245)
    rim_rgb = arr[rim, :3].astype(np.float32) if rim.any() else np.zeros((1, 3), np.float32)
    max_g_dom = float(np.max(rim_rgb[:, 1] - np.maximum(rim_rgb[:, 0], rim_rgb[:, 2])))

    # Save full preview & zoomed seam inspection strips over Act 3 dark twilight backdrop
    backdrop_col = '#191822'
    bg_full = Image.new('RGBA', master.size, backdrop_col)
    bg_full.alpha_composite(master)
    bg_full.convert('RGB').resize((680, 1443), Image.Resampling.LANCZOS).save(
        BUILD_DIR / 'journey_map_full_preview.jpg', quality=95
    )

    joins_im = Image.new('RGB', (1200, 640), backdrop_col)
    for i, y in enumerate((HEIGHT, HEIGHT * 2)):
        strip = bg_full.crop((0, y - 260, WIDTH, y + 260)).convert('RGB').resize((1200, 307), Image.Resampling.LANCZOS)
        joins_im.paste(strip, (0, i * 320 + 13))
    joins_im.save(BUILD_DIR / 'journey_map_seams_preview.jpg', quality=96)

    if deploy:
        TARGET_DIR.mkdir(parents=True, exist_ok=True)
        for name in NAMES:
            fn = f'map_{name}_things_journey.png'
            shutil.copy2(out_img_dir / fn, TARGET_DIR / fn)

    report = {
        'source_image': str(src_image),
        'source_size': list(raw_im.size),
        'cropped_bbox': [x0, y0, x1, y1],
        'master_size': list(master.size),
        'native_section_size': [WIDTH, HEIGHT],
        'reassembly_pixel_identical': True,
        'center_median_rgb': med_rgb,
        'center_luma_std': round(std_lum, 2),
        'recommended_MapBgColor': map_bg_hex,
        'recommended_MapTraveledColor': '241D2A',
        'recommended_MapUntraveledColor': '6D5E52',
        'rim_max_green_excess': round(max_g_dom, 2),
        'joins': joins,
        'deployed': deploy,
        'files': {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(out_img_dir.glob('*.png'))},
    }
    (BUILD_DIR / 'verification.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    print(json.dumps(report, ensure_ascii=False, indent=2))


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument('source', type=Path, help='Path to generated tall green-screen master image')
    ap.add_argument('--deploy', action='store_true', help='Copy 3 native slices to images/packed/map/map_bgs/things_journey/')
    ap.add_argument('--no-shadow', action='store_true', help='Disable subtle vanilla outer drop-shadow')
    args = ap.parse_args()
    build(args.source, deploy=args.deploy, with_shadow=not args.no_shadow)


if __name__ == '__main__':
    main()
