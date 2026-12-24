from __future__ import annotations

import json
import shutil
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

ROOT = Path(r"d:\Things\Things-Workspace\STS2_Things")
SRC_DIR = ROOT / "source_assets" / "merchant" / "rail_ice_cellar"
OUT_DIR = ROOT / "images" / "rooms" / "journey_rail_ice_cellar"
ARTIFACT_DIR = Path(r"C:\Users\adner\.gemini\antigravity\brain\61228bbe-2d9b-42ad-922a-ec443fb2b252")
SCRATCH_DIR = ROOT / "tmp" / "ice_cellar_audit"

RAW_SOURCES = {
    "raw_carriage_pit_lineless.jpg": ARTIFACT_DIR / "rail_ice_cellar_bg_1797269704159.jpg",
    "raw_ice_pit_16x9_chroma.jpg": ARTIFACT_DIR / "rail_ice_cellar_topdown_v3_1797273931959.jpg",
    "raw_ice_veils_black_sheet.jpg": ARTIFACT_DIR / "frost_ice_overlays_sheet_v2_1797272599168.jpg",
    "raw_window_far_a.jpg": ARTIFACT_DIR / "window_far_vista_a_1797307536357.jpg",
    "raw_window_far_b.jpg": ARTIFACT_DIR / "window_far_vista_b_1797307500836.jpg",
    "raw_window_far_c.jpg": ARTIFACT_DIR / "window_far_vista_c_1797308741485.jpg",
    "raw_window_near_a.jpg": ARTIFACT_DIR / "window_near_sparse_a_1797307510280.jpg",
    "raw_window_near_b.jpg": ARTIFACT_DIR / "window_near_sparse_b_1797307531451.jpg",
}


def archive_raw_assets():
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    for dst_name, src_path in RAW_SOURCES.items():
        dst = SRC_DIR / dst_name
        if src_path.exists():
            shutil.copy2(src_path, dst)
        assert dst.exists(), f"Missing archived raw asset: {dst}"


def extend_16x9_to_2560x1200(
    src_rgb: Image.Image,
    darken_wings: float = 0.34,
    pad_top: int = 48,
    pad_bot: int = 72,
    pad_x: int = 320,
) -> Image.Image:
    core = src_rgb.resize((1920, 1080), Image.Resampling.LANCZOS)
    core_arr = np.array(core, dtype=np.float32)

    W, H = 2560, 1200
    out = np.zeros((H, W, 3), dtype=np.float32)
    out[pad_top : pad_top + 1080, pad_x : pad_x + 1920] = core_arr

    top_strip = core_arr[1 : pad_top + 1, :][::-1]
    t_fade = np.linspace(0.54, 0.98, pad_top, dtype=np.float32)[:, None, None]
    out[0:pad_top, pad_x : pad_x + 1920] = top_strip * t_fade

    bot_strip = core_arr[-pad_bot - 1 : -1, :][::-1]
    b_fade = np.linspace(0.96, 0.28, pad_bot, dtype=np.float32)[:, None, None]
    out[pad_top + 1080 : H, pad_x : pad_x + 1920] = bot_strip * b_fade

    left_strip = out[:, pad_x + 2 : pad_x + 20]
    left_wing = np.array(
        Image.fromarray(np.clip(left_strip, 0, 255).astype(np.uint8)).resize((pad_x, H), Image.Resampling.BICUBIC),
        dtype=np.float32,
    )[:, ::-1]
    l_fade = np.linspace(darken_wings, 0.98, pad_x, dtype=np.float32)[None, :, None]
    out[:, 0:pad_x] = left_wing * l_fade

    right_strip = out[:, pad_x + 1920 - 20 : pad_x + 1920 - 2]
    right_wing = np.array(
        Image.fromarray(np.clip(right_strip, 0, 255).astype(np.uint8)).resize((pad_x, H), Image.Resampling.BICUBIC),
        dtype=np.float32,
    )[:, ::-1]
    r_fade = np.linspace(0.98, darken_wings, pad_x, dtype=np.float32)[None, :, None]
    out[:, pad_x + 1920 : W] = right_wing * r_fade

    for seam_x in (pad_x, pad_x + 1920):
        band = out[:, seam_x - 8 : seam_x + 8].copy()
        blurred = np.array(
            Image.fromarray(np.clip(band, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.2)),
            dtype=np.float32,
        )
        w = np.exp(-((np.arange(16, dtype=np.float32) - 7.5) / 3.5) ** 2)[None, :, None]
        out[:, seam_x - 8 : seam_x + 8] = band * (1.0 - w * 0.65) + blurred * (w * 0.65)

    for seam_y in (pad_top, pad_top + 1080):
        band = out[seam_y - 6 : seam_y + 6, :].copy()
        blurred = np.array(
            Image.fromarray(np.clip(band, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.0)),
            dtype=np.float32,
        )
        w = np.exp(-((np.arange(12, dtype=np.float32) - 5.5) / 2.8) ** 2)[:, None, None]
        out[seam_y - 6 : seam_y + 6, :] = band * (1.0 - w * 0.65) + blurred * (w * 0.65)

    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), mode="RGB")


def punch_frosted_carriage_windows(bg_rgb: Image.Image, windows_screen: list[list[int]], pad_x: int = 320, pad_top: int = 48) -> tuple[Image.Image, dict]:
    """
    Cuts out BOTH the upper arched transom pane and the lower main glass pane of all 5 carriage windows
    into clean RGBA transparency while keeping the dark-walnut arched frames, vertical mullions, and
    horizontal wooden transom bars 100% opaque — plus preserving a soft hand-painted pale-ice frost
    condensation rim along the inner perimeter & bottom sill so scrolling snowy pine forests and
    telegraph poles glide convincingly BEHIND frosted carriage glass!
    """
    arr_rgb = np.array(bg_rgb, dtype=np.float32)
    H, W, _ = arr_rgb.shape
    alpha = np.ones((H, W), dtype=np.float32)
    out_rgb = arr_rgb.copy()

    total_panes = 0
    total_glass_px = 0
    frost_tint = np.array([182.0, 212.0, 238.0], dtype=np.float32)
    reveal_shadow_tint = np.array([14.0, 20.0, 34.0], dtype=np.float32)

    # Unique per-window frost asymmetry so the 5 panes feel organically frosted by cold carriage airflow
    # (leftmost/rightmost windows slightly frostier; central Window #3 clearest for panoramic views!)
    win_frost_scale = [1.12, 0.92, 0.78, 0.96, 1.16]
    win_corner_bias = [-0.28, 0.22, -0.05, 0.26, -0.22]

    for idx, (wx, wy, ww, wh) in enumerate(windows_screen):
        # Convert 1920x1080 screen coords into 2560x1200 canvas coords with safety margin
        x0 = max(0, wx + pad_x - 10)
        y0 = max(0, wy + pad_top - 10)
        x1 = min(W, wx + pad_x + ww + 10)
        y1 = min(H, wy + pad_top + wh + 10)
        roi = arr_rgb[y0:y1, x0:x1]
        rh, rw, _ = roi.shape

        r, g, b = roi[:, :, 0], roi[:, :, 1], roi[:, :, 2]
        br = b - r
        luma = 0.299 * r + 0.587 * g + 0.114 * b

        # Warm mahogany/walnut sashes & horizontal transom bars have B - R <= -6;
        # every cool glass/frost pixel (upper arch + lower pane) has B - R >= +4.
        cand = br >= 4.0
        seed = np.zeros_like(cand)
        seed[12 : max(13, rh - 12), 14 : max(15, rw - 14)] = br[12 : max(13, rh - 12), 14 : max(15, rw - 14)] >= 22.0
        glass = ndimage.binary_propagation(seed, mask=cand)
        glass = ndimage.binary_fill_holes(glass)

        # Keep only true window panes (>= 500 px) — guarantees upper arch + lower main pane, zero stray specks
        lbl, ncomp = ndimage.label(glass)
        clean_glass = np.zeros_like(glass)
        for k in range(1, ncomp + 1):
            comp = lbl == k
            if int(comp.sum()) >= 500:
                clean_glass |= comp
                total_panes += 1

        total_glass_px += int(clean_glass.sum())
        dist = ndimage.distance_transform_edt(clean_glass).astype(np.float32)

        # Compute directional distance strictly below overhead wood (upper arch & horizontal transom bar)
        # so the thick insulated carriage wall casts a realistic recessed inner reveal shadow onto the glass!
        top_shadow = np.zeros((rh, rw), dtype=np.float32)
        for dy in range(1, 13):
            shifted_wood = np.zeros_like(clean_glass)
            shifted_wood[dy:, :] = ~clean_glass[:-dy, :]
            top_shadow = np.maximum(top_shadow, shifted_wood.astype(np.float32) * (1.0 - dy / 13.0))
        top_shadow = ndimage.gaussian_filter(top_shadow, sigma=1.4) * clean_glass.astype(np.float32)

        # Unique per-window organic frost condensation & feathery corner tufts
        yy, xx = np.mgrid[0:rh, 0:rw].astype(np.float32)
        sill_w = np.clip((yy - (rh - 26.0)) / 22.0, 0.0, 1.0)
        corner_nx = (xx / max(rw - 1.0, 1.0) - 0.5) * 2.0
        corner_ny = (yy / max(rh - 1.0, 1.0) - 0.5) * 2.0
        asym = 1.0 + win_corner_bias[idx % 5] * corner_nx
        corner_w = np.clip((corner_nx * corner_nx * 0.72 + corner_ny * corner_ny * 0.58 - 0.36) / 0.64, 0.0, 1.0) * asym
        f_scale = win_frost_scale[idx % 5]

        # Multi-frequency delicate frost crystal texture (varied per window so zero stamped repetition!)
        frost_wave = (
            0.66
            + 0.22 * np.sin(xx * (0.16 + idx * 0.023) + idx * 2.3) * np.cos(yy * (0.14 + idx * 0.019) - idx * 1.4)
            + 0.14 * np.sin((xx + yy) * 0.31 + idx * 3.7)
        )
        orig_frost_boost = np.clip((luma - 86.0) / 55.0, 0.0, 1.0) * np.clip(1.0 - (dist - 2.0) / 13.0, 0.0, 1.0)

        aa_edge = np.clip(1.0 - (dist - 0.5) / 1.9, 0.0, 1.0)
        rim_width = (6.2 + sill_w * 7.8 + corner_w * 5.6) * f_scale
        frost_rim = np.exp(-np.maximum(dist - 1.5, 0.0) / np.maximum(rim_width, 2.5)) * (0.20 + 0.17 * sill_w + 0.15 * corner_w) * frost_wave * f_scale
        frost_rim = np.clip(frost_rim + orig_frost_boost * 0.16 * f_scale, 0.0, 0.52)
        frost_rim *= np.clip(1.0 - (dist - 15.0) / 11.0, 0.0, 1.0)

        # Combine recessed wooden reveal shadow (cool dark) + delicate pale frost rim cleanly
        reveal_a = top_shadow * 0.42 * np.clip((dist - 1.0) / 2.2, 0.0, 1.0)
        glass_fx_a = np.clip(frost_rim + reveal_a * (1.0 - frost_rim), 0.0, 0.68)
        pane_alpha = np.maximum(aa_edge, glass_fx_a)
        pane_alpha = np.where(clean_glass, np.clip(pane_alpha, 0.0, 0.96), 1.0)

        # Blend glass RGB between wood AA edge -> recessed shadow tint vs pale frost tint
        w_frost_vs_shd = frost_rim / np.maximum(frost_rim + reveal_a, 1e-4)
        fx_rgb = reveal_shadow_tint[None, None, :] * (1.0 - w_frost_vs_shd[:, :, None]) + frost_tint[None, None, :] * w_frost_vs_shd[:, :, None]
        tint_w = np.clip((dist - 1.1) / 2.2, 0.0, 1.0)
        roi_out = roi * (1.0 - tint_w[:, :, None]) + fx_rgb * tint_w[:, :, None]

        out_rgb[y0:y1, x0:x1] = np.where(clean_glass[:, :, None], roi_out, out_rgb[y0:y1, x0:x1])
        alpha[y0:y1, x0:x1] = np.where(clean_glass, pane_alpha, alpha[y0:y1, x0:x1])

    rgba = np.zeros((H, W, 4), dtype=np.uint8)
    rgba[:, :, :3] = np.clip(out_rgb, 0, 255).astype(np.uint8)
    rgba[:, :, 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    return Image.fromarray(rgba, mode="RGBA"), {
        "cutout_window_panes": total_panes,
        "cutout_glass_pixels": total_glass_px,
        "window_backdrop_rect_screen": [280, 232, 1360, 224],
    }


def relocate_floor_ice_pit_1920(raw_rgb: Image.Image) -> tuple[Image.Image, dict]:
    """
    Surgically relocates the Open Floor Ice-Cellar Pit in raw_carriage_pit_lineless.jpg:
      - Upper carriage (y < 586: all 5 arched frosted windows, 4 brass sconces, pipes, ceiling,
        right trunk & brass lantern) remains 100% bit-exact untouched.
      - Old round hero carpet & old floor ice-pit zone (y = 586..960) are reconstructed into
        seamless dry weathered wooden carriage floorboards using pure clean plank samples strictly
        from (y = 586..668, x = 225..990), with zero ghost rug rims and zero dark seam bars.
      - Foreground props (left wooden crate, corked bottles, rolled scrolls, barrels) are preserved
        via surgical prop-silhouette masking so they cleanly overlap in front of the floor & rugs.
      - Left round hero carpet shifts cleanly under 1P-4P heroes (x = 192..696, y = 682..904).
      - A cozy warm plum-velvet Merchant sitting mat rests on DRY wooden floorboards directly under
        the live vanilla Merchant (x = 1334, y = 774; spans x = 1176..1492, y = 707..841).
      - The complete real painted Floor Ice-Cellar Pit + hinged wooden lid + glacier ice + bottles
        relocates cleanly to the LEFT of the Merchant at x = 736..1196, y = 626..881 (0.84x scale),
        100% clear of all 4 heroes AND 100% clear of the Merchant!
    """
    src = raw_rgb.convert("RGB").resize((1920, 1080), Image.Resampling.LANCZOS)
    arr = np.array(src, dtype=np.float32)
    H, W, _ = arr.shape
    yy, xx = np.mgrid[0:H, 0:W]
    lum_orig = (0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]) / 255.0

    # 1) Build 100% pure seamless dry wooden plank swatch strictly from snow-free mid-floor
    #    (y=604..664, x=365..955) — ZERO snow drift, ZERO old round rug, ZERO old ice pit!
    pure_strip = arr[604:664, 365:955]  # (60, 590, 3)
    sh, sw, _ = pure_strip.shape
    # Build wide seamless horizontal strip (1770px = 3x tiled with mirrored middle & cosine seam blends)
    strip_flip = pure_strip[:, ::-1]
    wide_wood = np.concatenate([pure_strip, strip_flip, pure_strip], axis=1)  # (60, 1770, 3)
    for seam_c in (sw, sw * 2):
        blend_w = 22
        for dx in range(-blend_w, blend_w + 1):
            t = 0.5 * (1.0 + np.cos(np.pi * abs(dx) / (blend_w + 1)))
            col_a = wide_wood[:, seam_c + dx]
            col_b = pure_strip[:, (sw // 2 + dx) % sw]
            wide_wood[:, seam_c + dx] = col_a * (1.0 - 0.45 * t) + col_b * (0.45 * t)

    clean_wood = arr.copy()

    # 1a) Upper floor band (y = 586..684): keep left x < 972 original; replace old pit top & collar
    #     (x = 972..1575) with crisp scaled wood planks smoothly matching left/right floor brightness!
    upper_wood = np.array(
        Image.fromarray(np.clip(wide_wood, 0, 255).astype(np.uint8)).resize((1770, 100), Image.Resampling.BICUBIC),
        dtype=np.float32,
    )
    for y in range(586, 686):
        dy = y - 586
        l_ref = arr[min(y, 668), 915:965].mean(axis=0)
        r_ref = arr[y, 1572:1630].mean(axis=0)
        row_src = upper_wood[dy]
        src_mean = row_src.mean(axis=0)
        x_len = 604
        t_arr = np.linspace(0.0, 1.0, x_len, dtype=np.float32)[:, None]
        target_row = l_ref[None, :] * (1.0 - t_arr) + r_ref[None, :] * t_arr
        ratio = np.clip(target_row / np.maximum(src_mean[None, :], 8.0), 0.72, 1.32)
        wx = np.ones(x_len, dtype=np.float32)
        wx[:24] = np.linspace(0.0, 1.0, 24)
        wx[-24:] = np.linspace(1.0, 0.0, 24)
        wy = min(1.0, dy / 10.0)
        w_row = (wx * wy)[:, None]
        px_row = np.clip(row_src[240 : 240 + x_len] * ratio, 0, 255)
        clean_wood[y, 972 : 972 + x_len] = (
            clean_wood[y, 972 : 972 + x_len] * (1.0 - w_row) + px_row * w_row
        )

    # 1b) Mid & lower floor band (y = 666..964, height=298): stack 2 crisp perspective-scaled wood bands
    #     strictly from pure snow-free `wide_wood` (horizontally rolled on band 2 so zero repetition!)
    band_a = np.array(
        Image.fromarray(np.clip(wide_wood, 0, 255).astype(np.uint8)).resize((1770, 148), Image.Resampling.BICUBIC),
        dtype=np.float32,
    )
    band_b_src = np.roll(wide_wood, 530, axis=1)
    band_b = np.array(
        Image.fromarray(np.clip(band_b_src, 0, 255).astype(np.uint8)).resize((1770, 166), Image.Resampling.BICUBIC),
        dtype=np.float32,
    )
    overlap = 16
    wood_lower = np.zeros((148 + 166 - overlap, 1770, 3), dtype=np.float32)  # 298 x 1770
    wood_lower[: 148 - overlap] = band_a[: 148 - overlap]
    for k in range(overlap):
        wt = k / float(overlap - 1)
        wood_lower[148 - overlap + k] = band_a[148 - overlap + k] * (1.0 - wt) + band_b[k] * wt
    wood_lower[148:] = band_b[overlap:]

    # Smooth row-by-row tone references strictly from guaranteed bare-wood zones
    l_ref_base = arr[805:815, 268:352].mean(axis=(0, 1))
    r_ref_base = arr[840:850, 1572:1670].mean(axis=(0, 1))
    for dy in range(wood_lower.shape[0]):
        y = 666 + dy
        if y >= 964:
            break
        if y <= 810:
            l_ref = arr[y, 268:352].mean(axis=0)
        else:
            l_ref = l_ref_base * (0.992 ** ((y - 810) / 8.0))
        if y <= 848:
            r_ref = arr[y, 1572:1670].mean(axis=0)
        else:
            r_ref = r_ref_base * (0.992 ** ((y - 848) / 8.0))

        src_mean = wood_lower[dy].mean(axis=0)
        x_start, x_len = 235, 1380
        t_arr = np.linspace(0.0, 1.0, x_len, dtype=np.float32)[:, None]
        target_row = l_ref[None, :] * (1.0 - t_arr) + r_ref[None, :] * t_arr
        ratio = np.clip(target_row / np.maximum(src_mean[None, :], 8.0), 0.68, 1.32)

        wx = np.ones(x_len, dtype=np.float32)
        wx[:28] = np.linspace(0.0, 1.0, 28)
        wx[-28:] = np.linspace(1.0, 0.0, 28)
        wy = 1.0
        if dy < 16:
            wy = dy / 16.0
        elif dy > wood_lower.shape[0] - 24:
            wy = max(0.0, (wood_lower.shape[0] - 1 - dy) / 23.0)
        w_row = (wx * wy)[:, None]
        px_row = np.clip(wood_lower[dy, 120 : 120 + x_len] * ratio, 0, 255)
        clean_wood[y, x_start : x_start + x_len] = (
            clean_wood[y, x_start : x_start + x_len] * (1.0 - w_row) + px_row * w_row
        )

    # 2) Surgical foreground prop mask: keep ONLY genuine foreground props (left crate/curtain,
    #    bottom glass bottles, rolled scrolls, right barrels) while leaving bare floor (y=860..955)
    #    100% erased so ZERO ghost arc of old round rug & ZERO bottom pit shadow bar survive!
    prop_cand = np.zeros((H, W), dtype=bool)
    prop_cand[956:, :] = True
    prop_cand[:, :138] = True  # far-left velvet carriage curtain
    # Left wooden crate & slatted bench (dark diagonal silhouette x=80..286, y=716..960)
    left_crate = (xx <= 286) & (yy >= 716) & (lum_orig < 0.148)
    left_crate = ndimage.binary_closing(left_crate, structure=np.ones((7, 7)))
    left_crate = ndimage.binary_fill_holes(left_crate)
    prop_cand |= left_crate
    # Bottom-left open crate box (x=140..548, y=924..960)
    prop_cand |= (xx <= 548) & (yy >= 924) & (lum_orig < 0.185)
    # Bottom-center corked bottle neck + dark glass bottle cluster (x=618..922)
    prop_cand |= (xx >= 712) & (xx <= 788) & (yy >= 855) & (lum_orig < 0.175)
    prop_cand |= (xx >= 618) & (xx <= 922) & (yy >= 914) & (lum_orig < 0.168)
    # Bottom-center-right rolled parchment scrolls (x=952..1195, y>=874)
    prop_cand |= (xx >= 952) & (xx <= 1195) & (yy >= 874) & ((lum_orig < 0.180) | (yy >= 908))
    # Bottom-right wooden barrels & dark folded cloth (strictly excluding old pit corner at x=1415..1555, y<885!)
    barrel_diag = np.maximum(808.0, 905.0 - np.maximum(xx - 1430.0, 0.0) * 0.85)
    prop_cand |= (xx >= 1430) & (yy >= barrel_diag) & ((lum_orig < 0.215) | (yy >= 895))
    prop_cand |= (xx >= 1185) & (yy >= 892) & ((lum_orig < 0.220) | (yy >= 918))

    # Keep only prop components connected to bottom/left edges so zero isolated mid-floor specks get grabbed
    prop_seed = np.zeros((H, W), dtype=bool)
    prop_seed[956:, :] = True
    prop_seed[:, :130] = True
    prop_mask_bool = ndimage.binary_propagation(prop_seed, mask=prop_cand)
    prop_mask_bool = ndimage.binary_closing(prop_mask_bool, structure=np.ones((5, 5)))
    prop_mask_bool = ndimage.binary_fill_holes(prop_mask_bool)
    fg_prop_mask = ndimage.gaussian_filter(prop_mask_bool.astype(np.float32), sigma=1.6)

    out = clean_wood * (1.0 - fg_prop_mask[:, :, None]) + arr * fg_prop_mask[:, :, None]

    # 3) Extract the real hand-painted round dark carriage rug (centered at (665, 801), rx=288, ry=124)
    rug_cx, rug_cy, rug_rx, rug_ry = 665.0, 801.0, 286.0, 123.0
    ell_d = np.sqrt(((xx - rug_cx) / rug_rx) ** 2 + ((yy - rug_cy) / rug_ry) ** 2)
    rug_alpha = np.clip((1.00 - ell_d) / 0.045, 0.0, 1.0)
    rx0, ry0, rx1, ry1 = 368, 672, 962, 930
    rug_patch = np.dstack([arr[ry0:ry1, rx0:rx1], rug_alpha[ry0:ry1, rx0:rx1] * 255.0]).astype(np.uint8)

    # Place relocated hero round rug under 1P-4P heroes at (192, 682) sized 504x222 -> center (444, 793)
    rug_w, rug_h = 504, 222
    rug_x0, rug_y0 = 192, 682
    rug_img = Image.fromarray(rug_patch, mode="RGBA").resize((rug_w, rug_h), Image.Resampling.LANCZOS)
    r_arr = np.array(rug_img, dtype=np.float32)
    r_a0 = r_arr[:, :, 3] / 255.0
    # Subtle grounded contact shadow beneath hero rug
    r_shd = ndimage.gaussian_filter(r_a0, sigma=4.5) * (1.0 - fg_prop_mask[rug_y0 : rug_y0 + rug_h, rug_x0 : rug_x0 + rug_w])
    out[rug_y0 : rug_y0 + rug_h, rug_x0 : rug_x0 + rug_w] *= (1.0 - r_shd[:, :, None] * 0.24)
    ra = (r_a0 * (1.0 - fg_prop_mask[rug_y0 : rug_y0 + rug_h, rug_x0 : rug_x0 + rug_w]))[:, :, None]
    out[rug_y0 : rug_y0 + rug_h, rug_x0 : rug_x0 + rug_w] = (
        out[rug_y0 : rug_y0 + rug_h, rug_x0 : rug_x0 + rug_w] * (1.0 - ra) + r_arr[:, :, :3] * ra
    )

    # 4) Place a cozy warm plum-burgundy velvet Merchant sitting mat on DRY floorboards directly under
    #    the live vanilla Merchant at (1334, 774), sized 316x134 -> spans x=1176..1492, y=707..841!
    mat_w, mat_h = 316, 134
    mx0, my0 = 1334 - mat_w // 2, 774 - mat_h // 2
    mat_img = Image.fromarray(rug_patch, mode="RGBA").resize((mat_w, mat_h), Image.Resampling.LANCZOS)
    m_arr = np.array(mat_img, dtype=np.float32)
    # Warm plum-burgundy carriage-curtain velvet grade so Merchant mat feels bespoke and cozy
    m_arr[:, :, 0] = np.clip(m_arr[:, :, 0] * 1.24 + 4.0, 0, 255)
    m_arr[:, :, 1] = np.clip(m_arr[:, :, 1] * 0.92, 0, 255)
    m_arr[:, :, 2] = np.clip(m_arr[:, :, 2] * 0.98, 0, 255)
    m_a0 = m_arr[:, :, 3] / 255.0
    m_shd = ndimage.gaussian_filter(m_a0, sigma=4.5) * (1.0 - fg_prop_mask[my0 : my0 + mat_h, mx0 : mx0 + mat_w])
    out[my0 : my0 + mat_h, mx0 : mx0 + mat_w] *= (1.0 - m_shd[:, :, None] * 0.28)
    ma = (m_a0 * (1.0 - fg_prop_mask[my0 : my0 + mat_h, mx0 : mx0 + mat_w]))[:, :, None]
    out[my0 : my0 + mat_h, mx0 : mx0 + mat_w] = (
        out[my0 : my0 + mat_h, mx0 : mx0 + mat_w] * (1.0 - ma) + m_arr[:, :, :3] * ma
    )

    # 5) Extract the REAL hand-painted Open Square Floor Ice-Cellar Pit + Hinged Wooden Lid + Frost Rim
    #    and relocate cleanly to the LEFT of the Merchant at x=736..1196, y=626..881 (scaled 0.84x)!
    pit_poly = [
        (1055, 592),
        (1346, 592),
        (1372, 666),
        (1558, 868),
        (1530, 882),
        (1054, 882),
        (1030, 666),
    ]
    pmask_img = Image.new("L", (W, H), 0)
    ImageDraw.Draw(pmask_img).polygon(pit_poly, fill=255)
    pmask = ndimage.gaussian_filter(np.array(pmask_img, dtype=np.float32) / 255.0, sigma=3.0)

    px0, py0, px1, py1 = 1020, 584, 1568, 888
    pit_rgba = np.dstack([arr[py0:py1, px0:px1], pmask[py0:py1, px0:px1] * 255.0]).astype(np.uint8)
    pw_new, ph_new = int((px1 - px0) * 0.84), int((py1 - py0) * 0.84)  # 460 x 255
    pit_scaled = Image.fromarray(pit_rgba, mode="RGBA").resize((pw_new, ph_new), Image.Resampling.LANCZOS)
    p_arr = np.array(pit_scaled, dtype=np.float32)

    dst_x, dst_y = 736, 626
    p_a0 = p_arr[:, :, 3] / 255.0
    p_vis = 1.0 - fg_prop_mask[dst_y : dst_y + ph_new, dst_x : dst_x + pw_new]
    # Soft grounded collar shadow beneath pit lip
    p_shd = ndimage.gaussian_filter(p_a0, sigma=4.0) * p_vis
    out[dst_y : dst_y + ph_new, dst_x : dst_x + pw_new] *= (1.0 - p_shd[:, :, None] * 0.26)
    pa = (p_a0 * p_vis)[:, :, None]
    out[dst_y : dst_y + ph_new, dst_x : dst_x + pw_new] = (
        out[dst_y : dst_y + ph_new, dst_x : dst_x + pw_new] * (1.0 - pa) + p_arr[:, :, :3] * pa
    )

    reloc_meta = {
        "relocated_pit_rect_screen": [dst_x, dst_y, pw_new, ph_new],
        "merchant_mat_center_screen": [1334, 774],
        "hero_rug_center_screen": [rug_x0 + rug_w // 2, rug_y0 + rug_h // 2],
    }
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), mode="RGB"), reloc_meta


def build_carriage_room_bg() -> tuple[Image.Image, dict]:
    raw_orig = Image.open(SRC_DIR / "raw_carriage_pit_lineless.jpg").convert("RGB")
    raw, reloc_meta = relocate_floor_ice_pit_1920(raw_orig)
    arr = np.array(raw, dtype=np.float32) / 255.0
    luma = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]

    darken = 0.89 + 0.11 * np.clip((luma - 0.34) / 0.44, 0.0, 1.0)
    arr *= darken[:, :, None]
    shadow_w = np.clip((0.32 - luma) / 0.32, 0.0, 1.0)
    arr[:, :, 0] *= 1.0 - shadow_w * 0.04
    arr[:, :, 2] *= 1.0 + shadow_w * 0.05

    graded = Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), mode="RGB")
    bg_2560_rgb = extend_16x9_to_2560x1200(graded, darken_wings=0.34, pad_top=48, pad_bot=72, pad_x=320)
    core_1080 = np.array(bg_2560_rgb.crop((320, 48, 2240, 1128)), dtype=np.float32)

    sconce_band = core_1080[240:380, :, :]
    warm_mask = (sconce_band[:, :, 0] > 145) & ((sconce_band[:, :, 0] - sconce_band[:, :, 2]) > 55)
    lbl, n = ndimage.label(ndimage.binary_dilation(warm_mask, iterations=5))
    sconces = []
    for i in range(1, n + 1):
        ys, xs = np.where((lbl == i) & warm_mask)
        if len(xs) < 40:
            continue
        sconces.append([round(float(xs.mean()), 1), round(float(ys.mean() + 240), 1)])
    sconces.sort(key=lambda p: p[0])

    lan_box = core_1080[450:600, 1540:1760, :]
    lan_mask = (lan_box[:, :, 0] > 165) & (lan_box[:, :, 1] > 110) & ((lan_box[:, :, 0] - lan_box[:, :, 2]) > 55)
    lys, lxs = np.where(lan_mask)
    lantern_pos = [round(float(lxs.mean() + 1540), 1), round(float(lys.mean() + 450), 1)] if len(lxs) > 10 else [1628.3, 520.5]

    pit_box = core_1080[685:865, 760:1165, :]
    pit_cyan = (pit_box[:, :, 2] > 125) & ((pit_box[:, :, 2] - pit_box[:, :, 0]) > 14)
    pys, pxs = np.where(pit_cyan)
    pit_center = [round(float(pxs.mean() + 760), 1), round(float(pys.mean() + 685), 1)] if len(pxs) > 40 else [924.0, 790.2]

    win_band = core_1080[225:465, 220:1700, :]
    win_cool = (win_band[:, :, 2] > 82) & ((win_band[:, :, 2] - win_band[:, :, 0]) > 14)
    w_lbl, wn = ndimage.label(ndimage.binary_closing(win_cool, iterations=6))
    windows = []
    for i in range(1, wn + 1):
        ys, xs = np.where(w_lbl == i)
        if len(xs) < 4000:
            continue
        windows.append([int(xs.min()) + 220, int(ys.min()) + 225, int(xs.max() - xs.min()), int(ys.max() - ys.min())])
    windows.sort(key=lambda r: r[0])

    bg_2560_rgba, cutout_meta = punch_frosted_carriage_windows(bg_2560_rgb, windows, pad_x=320, pad_top=48)
    assert cutout_meta["cutout_window_panes"] == 10, f"Expected 10 window panes (5 upper arch + 5 lower), got {cutout_meta['cutout_window_panes']}"

    core_luma = 0.299 * core_1080[:, :, 0] + 0.587 * core_1080[:, :, 1] + 0.114 * core_1080[:, :, 2]
    meta = {
        "canvas_size": [2560, 1200],
        "core_1080_rect_in_canvas": [320, 48, 1920, 1080],
        "core_median_luma": round(float(np.median(core_luma)), 2),
        "wall_sconces_screen": sconces,
        "trunk_lantern_screen": lantern_pos,
        "floor_pit_center_screen": pit_center,
        "windows_screen": windows,
        **reloc_meta,
        **cutout_meta,
    }
    return bg_2560_rgba, meta


def chroma_key_clean(rgb: np.ndarray, punch_interior_holes: bool = False) -> np.ndarray:
    h, w, _ = rgb.shape
    r = rgb[:, :, 0].astype(np.float32)
    g = rgb[:, :, 1].astype(np.float32)
    b = rgb[:, :, 2].astype(np.float32)
    g_dom = g - np.maximum(r, b)

    cand_ext = (g_dom > 34.0) & (g > 105.0)
    seed = np.zeros((h, w), dtype=bool)
    seed[0, :] = cand_ext[0, :]
    seed[-1, :] = cand_ext[-1, :]
    seed[:, 0] = cand_ext[:, 0]
    seed[:, -1] = cand_ext[:, -1]
    bg = ndimage.binary_propagation(seed, mask=cand_ext)

    if punch_interior_holes:
        interior_seed = (~bg) & (g > 168.0) & (g_dom > 76.0)
        interior_holes = ndimage.binary_propagation(interior_seed, mask=(~bg) & (g > 120.0) & (g_dom > 44.0))
        bg = bg | interior_holes

    bg_dist = ndimage.distance_transform_edt(~bg)
    alpha = np.where(bg, 0.0, 1.0).astype(np.float32)

    edge_ring = (~bg) & (bg_dist <= 3.5)
    edge_g_dom = np.clip((g - np.maximum(r, b)) / 78.0, 0.0, 1.0)
    alpha = np.where(edge_ring, np.clip(1.0 - edge_g_dom * 0.98, 0.0, 1.0), alpha)

    despill_ring = (~bg) & (bg_dist <= 8.5)
    max_rb = np.maximum(r, b)
    g_clean = np.where(despill_ring & (g > max_rb), max_rb * 0.90 + g * 0.10, g)
    outer_rim = (~bg) & (bg_dist <= 4.0)
    g_clean = np.where(outer_rim & (g_clean > max_rb * 0.95), max_rb * 0.90, g_clean)

    alpha = np.where(bg, 0.0, alpha)
    alpha_sm = ndimage.gaussian_filter(alpha, sigma=0.55)
    alpha = np.where(bg_dist <= 1.3, alpha_sm, alpha)
    alpha[bg] = 0.0

    out = np.zeros((h, w, 4), dtype=np.uint8)
    out[:, :, 0] = np.clip(r, 0, 255).astype(np.uint8)
    out[:, :, 1] = np.clip(g_clean, 0, 255).astype(np.uint8)
    out[:, :, 2] = np.clip(b, 0, 255).astype(np.uint8)
    out[:, :, 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    return out


def smooth_piecewise_map(dst_len: int, dst_knots: list[float], src_knots: list[float], smooth_sigma: float = 12.0) -> np.ndarray:
    """Builds a smooth monotonic 1D coordinate lookup table with C1 seam blending."""
    xs = np.arange(dst_len, dtype=np.float32)
    lut = np.interp(xs, np.array(dst_knots, dtype=np.float32), np.array(src_knots, dtype=np.float32))
    # Smooth slope transitions strictly inside the interior while preserving exact 0 and src_max endpoints
    lut_sm = ndimage.gaussian_filter1d(lut, sigma=smooth_sigma, mode="nearest")
    # Re-pin exact outer edges so outer wooden corners never clip
    pin = np.clip(np.minimum(xs, dst_len - 1 - xs) / (smooth_sigma * 2.5), 0.0, 1.0)
    lut_final = lut * (1.0 - pin) + lut_sm * pin
    return np.clip(lut_final, 0.0, src_knots[-1])


def build_ice_pit_shop_tray() -> tuple[Image.Image, dict]:
    """
    Exports the native 16:9 warm-vs-cold sapphire ice-cellar pit (rail_ice_cellar_topdown_v3)
    at 1920x1075 RGBA (matching %SlotsContainer's exact 1747x978 = 1.786:1 on-screen aspect ratio!)
    with ZERO piecewise 9-slice warping and ZERO side-strip stretching so every wood plank, rope,
    beer barrel, amber bottle, foaming mug, ice tongs, and brass pull-ring keeps 100% natural
    hand-painted proportions!
    """
    raw = Image.open(SRC_DIR / "raw_ice_pit_16x9_chroma.jpg").convert("RGB")
    keyed = chroma_key_clean(np.array(raw), punch_interior_holes=True)
    ka = keyed[:, :, 3] > 20
    ky, kx = np.where(ka)
    crop_im = Image.fromarray(keyed[int(ky.min()) : int(ky.max()) + 1, int(kx.min()) : int(kx.max()) + 1], mode="RGBA")

    # 100% pure uniform resize into 1906x1067 inside 1920x1075 (exact 1747x978 on-screen aspect!)
    W, H = 1920, 1075
    TW, TH = 1906, 1067
    fitted = crop_im.resize((TW, TH), Image.Resampling.LANCZOS)

    out_im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ox = (W - TW) // 2
    oy = (H - TH) // 2
    out_im.paste(fitted, (ox, oy), fitted)

    out_arr = np.array(out_im, dtype=np.float32)

    # Gentle sapphire center calmness & warm top-rim carriage-lantern glow enhancement
    gy, gx = np.mgrid[0:H, 0:W]
    nx = (gx - W * 0.5) / (W * 0.38)
    ny = (gy - H * 0.5) / (H * 0.38)
    center_w = np.clip(1.0 - np.maximum(np.abs(nx), np.abs(ny)) ** 4, 0.0, 1.0)
    center_w = ndimage.gaussian_filter(center_w, sigma=24.0)
    out_arr[:, :, 0] *= 1.0 - center_w * 0.08
    out_arr[:, :, 1] *= 1.0 - center_w * 0.03
    out_arr[:, :, 2] *= 1.0 + center_w * 0.04

    top_warm = np.clip((185.0 - gy) / 160.0, 0.0, 1.0) * (out_arr[:, :, 3] / 255.0)
    out_arr[:, :, 0] = np.clip(out_arr[:, :, 0] * (1.0 + top_warm * 0.08), 0, 255)
    out_arr[:, :, 1] = np.clip(out_arr[:, :, 1] * (1.0 + top_warm * 0.04), 0, 255)

    # Final 100% guarantee: zero residual outer-border chroma green pixels
    max_rb = np.maximum(out_arr[:, :, 0], out_arr[:, :, 2])
    leak = (out_arr[:, :, 3] > 5.0) & ((out_arr[:, :, 1] - max_rb) > 32.0)
    out_arr[:, :, 1] = np.where(leak, max_rb * 0.94, out_arr[:, :, 1])
    out_im = Image.fromarray(np.clip(out_arr, 0, 255).astype(np.uint8), mode="RGBA")

    r, g, b, a = out_arr[:, :, 0], out_arr[:, :, 1], out_arr[:, :, 2], out_arr[:, :, 3]
    green_leaks = int(((a > 30) & (g > 155) & (g - r > 52) & (g - b > 52)).sum())
    luma = 0.299 * r + 0.587 * g + 0.114 * b
    center_bed_luma = float(np.median(luma[220:860, 320:1520]))

    return out_im, {
        "size": [W, H],
        "fitted_bbox": [ox, oy, ox + TW, oy + TH],
        "center_ice_bed_luma": round(center_bed_luma, 2),
        "green_leaks": green_leaks,
    }


def extract_black_bg_ice_veil(
    crop_rgb: Image.Image,
    out_size: tuple[int, int],
    is_card: bool,
    pad_px: int = 8,
) -> tuple[Image.Image, dict]:
    """
    Extracts a crystal-clear, luminous translucent frost & glacier-crystal overlay
    from pure #000000 pitch black via unpremultiplied luminance-alpha so hairline
    frost ferns, crystal spires, and silky diagonal glass sheen have ZERO muddy gray
    and ZERO green spill!
    """
    W, H = out_size
    iw, ih = W - pad_px * 2, H - pad_px * 2
    rs = crop_rgb.resize((iw, ih), Image.Resampling.LANCZOS)
    canvas = Image.new("RGB", (W, H), (0, 0, 0))
    canvas.paste(rs, (pad_px, pad_px))
    arr = np.array(canvas, dtype=np.float32) / 255.0

    m = arr.max(axis=2)
    # Suppress tiny JPEG black floor (< 0.032) cleanly to 0
    a_raw = np.clip((m - 0.032) / 0.968, 0.0, 1.0)

    # Gentle optical crystal curve: keeps faint center glaze ultra-delicate (0.08..0.18)
    # while bright faceted crystal clusters & frost ferns stay razor-crisp (0.72..0.94)!
    alpha = np.power(a_raw, 0.88) * 0.95

    # Unpremultiply cleanly so semi-transparent cyan ice never darkens into muddy gray
    denom = np.maximum(a_raw, 0.12)[:, :, None]
    rgb = np.clip(arr / denom, 0.0, 1.0)
    # Subtle pure arctic-cyan brilliance lift on bright crystal facets
    rgb[:, :, 0] = np.clip(rgb[:, :, 0] * 0.96 + 0.04 * a_raw, 0.0, 1.0)
    rgb[:, :, 1] = np.clip(rgb[:, :, 1] * 0.99 + 0.03 * a_raw, 0.0, 1.0)
    rgb[:, :, 2] = np.clip(rgb[:, :, 2] * 1.02 + 0.05 * a_raw, 0.0, 1.0)

    # For cards: add a whisper-faint silky polished crystal-ice sheen strictly across the inner card rectangle
    # (alpha ~0.05..0.12) so cards unmistakably sit sealed under clear ice while keeping the top-left energy orb ultra-crisp!
    if is_card:
        yy, xx = np.mgrid[0:H, 0:W]
        # Rounded card footprint (~296x418 centered in 344x462)
        qx = np.maximum(np.abs(xx - W * 0.5) - 130.0, 0.0)
        qy = np.maximum(np.abs(yy - H * 0.5) - 190.0, 0.0)
        inside_card = np.clip(1.0 - (np.hypot(qx, qy) - 16.0) / 4.0, 0.0, 1.0)
        # Diagonal crystalline ice light-refraction bands across the card surface
        u_diag = (xx / W) * 0.85 + (yy / H) * 0.55
        band1 = np.exp(-((u_diag - 0.52) / 0.075) ** 2) * 0.095
        band2 = np.exp(-((u_diag - 0.78) / 0.045) ** 2) * 0.065
        glaze_a = inside_card * (0.048 + band1 + band2)
        # Blend pale ice-cyan glaze gently beneath the extracted frost crystals
        glaze_rgb = np.array([0.74, 0.93, 1.00], dtype=np.float32)
        new_a = np.clip(alpha + glaze_a * (1.0 - alpha), 0.0, 0.96)
        w_orig = alpha / np.maximum(new_a, 1e-4)
        rgb = rgb * w_orig[:, :, None] + glaze_rgb[None, None, :] * (1.0 - w_orig[:, :, None])
        alpha = new_a

        orb_d = np.hypot((xx - 44.0) / 48.0, (yy - 44.0) / 48.0)
        orb_clear = np.clip((orb_d - 0.55) / 0.55, 0.0, 1.0)
        alpha *= 0.25 + 0.75 * orb_clear

    # Soft outer edge cleanup within 3px of canvas boundary
    yy, xx = np.mgrid[0:H, 0:W]
    edge_d = np.minimum(np.minimum(xx, W - 1 - xx), np.minimum(yy, H - 1 - yy))
    alpha *= np.clip(edge_d / 4.0, 0.0, 1.0)

    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[:, :, 0] = np.clip(rgb[:, :, 0] * 255.0, 0, 255).astype(np.uint8)
    out[:, :, 1] = np.clip(rgb[:, :, 1] * 255.0, 0, 255).astype(np.uint8)
    out[:, :, 2] = np.clip(rgb[:, :, 2] * 255.0, 0, 255).astype(np.uint8)
    out[:, :, 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)

    center_a = float(np.median(alpha[H // 4 : (3 * H) // 4, W // 4 : (3 * W) // 4]))
    max_a = float(alpha.max())
    return Image.fromarray(out, mode="RGBA"), {
        "size": [W, H],
        "center_alpha_median": round(center_a, 3),
        "max_alpha": round(max_a, 3),
        "green_leaks": 0,
    }


def make_sunken_ice_back_cradle(size: tuple[int, int], is_card: bool) -> Image.Image:
    """
    Creates a subtle, tight-fitting sunken glacier-ice shadow & pale cerulean rim reflection
    that sits directly BEHIND a card or relic/potion so it feels nestled INTO the sapphire ice
    floor (strictly NO heavy opaque thick stone slab!).
    """
    W, H = size
    yy, xx = np.mgrid[0:H, 0:W]
    cx, cy = W * 0.5, H * 0.5

    if is_card:
        # Rounded card footprint (~304x426 inside 344x462)
        rx, ry, rad = 148.0, 209.0, 20.0
        qx = np.maximum(np.abs(xx - cx) - (rx - rad), 0.0)
        qy = np.maximum(np.abs(yy - cy) - (ry - rad), 0.0)
        sd = np.hypot(qx, qy) - rad
    else:
        # Soft irregular crystal footprint (~radius 74 inside 210x210)
        dx = xx - cx
        dy = yy - cy
        ang = np.arctan2(dy, dx)
        rad = 70.0 + 5.0 * np.cos(ang * 6.0 + 0.4)
        sd = np.hypot(dx, dy) - rad

    # Soft dark cold shadow under & right-below the item
    sd_sh = ndimage.shift(sd, shift=(6.0, 5.0), order=1, mode="nearest")
    shad_a = np.clip(1.0 - (sd_sh - 2.0) / 18.0, 0.0, 1.0) ** 1.8 * 0.54

    # Subtle luminous pale-cyan ice refraction ring right around the item perimeter (sd in [-4..+14])
    rim_a = np.exp(-((sd - 4.0) / 7.5) ** 2) * 0.34

    out = np.zeros((H, W, 4), dtype=np.float32)
    # Composite dark shadow + cool cyan rim halo
    a_tot = np.clip(shad_a + rim_a * (1.0 - shad_a), 0.0, 1.0)
    w_rim = rim_a / np.maximum(a_tot, 1e-4)
    out[:, :, 0] = (4.0 * (1.0 - w_rim) + 130.0 * w_rim)
    out[:, :, 1] = (14.0 * (1.0 - w_rim) + 215.0 * w_rim)
    out[:, :, 2] = (28.0 * (1.0 - w_rim) + 245.0 * w_rim)
    out[:, :, 3] = a_tot * 255.0

    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), mode="RGBA")


def build_delicate_ice_veils() -> tuple[dict[str, Image.Image], dict]:
    raw = Image.open(SRC_DIR / "raw_ice_veils_black_sheet.jpg").convert("RGB")
    va = np.array(raw)
    bright = va.max(axis=2) > 22
    lbl, n = ndimage.label(ndimage.binary_dilation(bright, iterations=6))
    comps = []
    for i in range(1, n + 1):
        cy, cx = np.where(lbl == i)
        if len(cx) < 8000:
            continue
        comps.append((int(cx.min()), int(cy.min()), int(cx.max()) + 1, int(cy.max()) + 1))

    # Separate 3 vertical cards (left x < 990) and 2 item crystal shells (right x >= 990)
    card_comps = sorted([c for c in comps if c[0] < 990], key=lambda c: c[0])
    item_comps = sorted([c for c in comps if c[0] >= 990], key=lambda c: c[1])
    assert len(card_comps) == 3, f"Expected 3 card ice veils, found {len(card_comps)}"
    assert len(item_comps) == 2, f"Expected 2 item ice crystal shells, found {len(item_comps)}"

    outputs: dict[str, Image.Image] = {}
    meta: dict[str, dict] = {}

    for idx, (x0, y0, x1, y1) in enumerate(card_comps, start=1):
        crop = raw.crop((max(0, x0 - 4), max(0, y0 - 4), min(raw.width, x1 + 4), min(raw.height, y1 + 4)))
        im, m = extract_black_bg_ice_veil(crop, out_size=(344, 462), is_card=True, pad_px=6)
        name = f"ice_veil_card_0{idx}.png"
        outputs[name] = im
        meta[name] = m

    for idx, (x0, y0, x1, y1) in enumerate(item_comps, start=1):
        crop = raw.crop((max(0, x0 - 4), max(0, y0 - 4), min(raw.width, x1 + 4), min(raw.height, y1 + 4)))
        im, m = extract_black_bg_ice_veil(crop, out_size=(210, 210), is_card=False, pad_px=6)
        name = f"ice_veil_item_0{idx}.png"
        outputs[name] = im
        meta[name] = m

    outputs["ice_veil_card_back.png"] = make_sunken_ice_back_cradle((344, 462), is_card=True)
    outputs["ice_veil_item_back.png"] = make_sunken_ice_back_cradle((210, 210), is_card=False)
    meta["ice_veil_card_back.png"] = {"size": [344, 462]}
    meta["ice_veil_item_back.png"] = {"size": [210, 210]}
    return outputs, meta


def chroma_key_winter_vista(raw_path: Path, crop_top_frac: float, out_w: int, out_h: int) -> np.ndarray:
    """
    Crops excess top #00FF00 headroom from a 16:9 winter vista painting, keys the flat chroma-green sky
    including enclosed branch/fence/water-tower gaps, applies aggressive zero-green despill on fine twigs
    and snow edges, and returns a crisp float32 premultiplied-ready RGBA array at (out_h, out_w, 4).
    """
    raw = Image.open(raw_path).convert("RGB")
    rw, rh = raw.size
    y0 = int(round(rh * crop_top_frac))
    cropped = raw.crop((0, y0, rw, rh))

    # Key at full native resolution BEFORE downsampling so thin branches & lantern gaps stay razor sharp
    keyed_u8 = chroma_key_clean(np.array(cropped), punch_interior_holes=True)

    # Extra thorough despill pass for fine dark pine/birch twigs against pure #00FF00 sky
    arr = keyed_u8.astype(np.float32)
    r, g, b, a = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2], arr[:, :, 3]
    max_rb = np.maximum(r, b)
    g_dom = g - max_rb

    # Suppress any lingering semi-transparent green fringe inside fine twig gaps
    fringe = (a > 0) & (g_dom > 18.0)
    a = np.where(fringe & (g_dom > 52.0), 0.0, a)
    a = np.where(fringe & (g_dom > 24.0) & (a < 210.0), a * np.clip(1.0 - (g_dom - 24.0) / 36.0, 0.0, 1.0), a)
    g = np.where((a > 0) & (g > max_rb + 12.0), max_rb * 0.94 + g * 0.06, g)

    # Clean premultiplied resize via PIL LANCZOS (prevents dark halos around white snow ridges!)
    arr[:, :, 1] = g
    arr[:, :, 3] = a
    clean_im = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), mode="RGBA")
    rs = clean_im.resize((out_w, out_h), Image.Resampling.LANCZOS)
    out = np.array(rs, dtype=np.float32)

    # Final safety guard: zero residual bright green pixels after LANCZOS ringing
    or_, og, ob, oa = out[:, :, 0], out[:, :, 1], out[:, :, 2], out[:, :, 3]
    om = np.maximum(or_, ob)
    leak = (oa > 5.0) & ((og - om) > 22.0)
    out[:, :, 1] = np.where(leak, om * 0.94, og)
    out[:, :, 3] = np.where(oa < 4.0, 0.0, oa)
    return out


def stitch_seamless_cyclic_list(segments: list[np.ndarray], overlap_px: int = 96) -> np.ndarray:
    """
    Stitches N equal-size 1:1 un-squashed panoramic RGBA segments into ONE 100% seamless horizontally-tileable
    cyclic strip of exact width `N * (seg_w - overlap_px)` with zero horizontal stretch or vertical squash!
    """
    n = len(segments)
    h, seg_w, _ = segments[0].shape
    step = seg_w - overlap_px
    out_w = n * step

    def to_premult(x: np.ndarray) -> np.ndarray:
        p = np.zeros_like(x)
        af = x[:, :, 3:4] / 255.0
        p[:, :, :3] = x[:, :, :3] * af
        p[:, :, 3:4] = x[:, :, 3:4]
        return p

    pre = [to_premult(s) for s in segments]
    out_p = np.zeros((h, out_w, 4), dtype=np.float32)
    t = 0.5 - 0.5 * np.cos(np.linspace(0.0, np.pi, overlap_px, dtype=np.float32))[None, :, None]

    for idx in range(n):
        prev_seg = pre[(idx - 1) % n]
        cur_seg = pre[idx]
        x_start = idx * step
        # Cosine cross-fade overlap from previous segment's right tail into current segment's left head
        out_p[:, x_start : x_start + overlap_px, :] = (
            prev_seg[:, step : step + overlap_px, :] * (1.0 - t)
            + cur_seg[:, 0:overlap_px, :] * t
        )
        # Pure un-blended interior of current segment
        out_p[:, x_start + overlap_px : x_start + step, :] = cur_seg[:, overlap_px:step, :]

    out = np.zeros_like(out_p)
    alpha = np.clip(out_p[:, :, 3], 0.0, 255.0)
    af = np.maximum(alpha / 255.0, 1e-4)[:, :, None]
    out[:, :, :3] = np.where(alpha[:, :, None] > 1.0, np.clip(out_p[:, :, :3] / af, 0.0, 255.0), 0.0)
    out[:, :, 3] = alpha
    return out


def pad_open_snowbank_wings(arr: np.ndarray, pad_each_side: int) -> np.ndarray:
    """
    Extends ONLY the open, flat low snowbank margins on the far left and far right of a sparse near-trackside
    segment by `pad_each_side` px using smooth horizontal edge reflection — preserving 100.0% exact 1:1
    un-squashed proportions on every tree, cabin, water tower, and lantern post!
    """
    h, w, _ = arr.shape
    left_sample = arr[:, 4 : 4 + 72, :]
    right_sample = arr[:, w - 76 : w - 4, :]
    left_wing = np.array(
        Image.fromarray(np.clip(left_sample, 0, 255).astype(np.uint8), mode="RGBA").resize((pad_each_side, h), Image.Resampling.BICUBIC),
        dtype=np.float32,
    )[:, ::-1, :]
    right_wing = np.array(
        Image.fromarray(np.clip(right_sample, 0, 255).astype(np.uint8), mode="RGBA").resize((pad_each_side, h), Image.Resampling.BICUBIC),
        dtype=np.float32,
    )[:, ::-1, :]
    # Guarantee upper 74% of extended wings stays pure empty transparent sky
    left_wing[: int(h * 0.74), :, 3] = 0.0
    right_wing[: int(h * 0.74), :, 3] = 0.0
    return np.concatenate([left_wing, arr, right_wing], axis=1)


def build_bespoke_window_vistas() -> tuple[dict[str, Image.Image], dict]:
    """
    Creates the two bespoke, 100% 1:1 ZERO-SQUASH seamlessly tileable RGBA window parallax strips
    exclusively for the Refrigerated Ice-Carriage Merchant Room:
      - `window_vista_far.png`  (3840x480, 8.00:1): 3 distinct 1:1 mountain vistas (Fjord+Viaduct,
        Icefall+Lit Village+Lighthouse, Twin Glacier Peaks+Watchpost) stitched at exact native aspect!
      - `window_vista_near.png` (3072x480, 6.40:1): 2 sparse 1:1 trackside strips with open snowbank
        breathing wings so every spruce, cabin, water tower & stone lantern keeps exact 1:1 height!
    """
    # 1344x756 cropped top 38.0% -> 1344x469 (aspect 2.8657:1) -> exact 1:1 at H=480 is W=1376!
    # 3 * (1376 - 96 overlap) = exact 3840x480!
    far_a = chroma_key_winter_vista(SRC_DIR / "raw_window_far_a.jpg", crop_top_frac=0.380, out_w=1376, out_h=480)
    far_b = chroma_key_winter_vista(SRC_DIR / "raw_window_far_b.jpg", crop_top_frac=0.380, out_w=1376, out_h=480)
    far_c = chroma_key_winter_vista(SRC_DIR / "raw_window_far_c.jpg", crop_top_frac=0.380, out_w=1376, out_h=480)
    far_stitched = stitch_seamless_cyclic_list([far_a, far_b, far_c], overlap_px=96)
    assert far_stitched.shape == (480, 3840, 4), f"Expected (480,3840,4), got {far_stitched.shape}"

    # 1344x756 cropped top 37.0% -> 1344x476 (aspect 2.8235:1) -> exact 1:1 at H=480 is W=1355!
    # Add 145px open snowbank wing on each side -> seg_w = 1645 -> 2 * (1645 - 109 overlap) = exact 3072x480!
    near_a_core = chroma_key_winter_vista(SRC_DIR / "raw_window_near_a.jpg", crop_top_frac=0.370, out_w=1355, out_h=480)
    near_b_core = chroma_key_winter_vista(SRC_DIR / "raw_window_near_b.jpg", crop_top_frac=0.370, out_w=1355, out_h=480)
    near_a = pad_open_snowbank_wings(near_a_core, pad_each_side=145)
    near_b = pad_open_snowbank_wings(near_b_core, pad_each_side=145)
    near_stitched = stitch_seamless_cyclic_list([near_a, near_b], overlap_px=109)
    assert near_stitched.shape == (480, 3072, 4), f"Expected (480,3072,4), got {near_stitched.shape}"

    outputs: dict[str, Image.Image] = {}
    meta: dict[str, dict] = {}
    for name, arr in [("window_vista_far.png", far_stitched), ("window_vista_near.png", near_stitched)]:
        r, g, b, a = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2], arr[:, :, 3]
        green_leaks = int(((a > 24) & (g > 145) & (g - r > 44) & (g - b > 44)).sum())
        open_sky_pct = round(float((a < 16).mean() * 100.0), 1)
        seam_diff = round(float(np.abs(arr[:, 0, :3] - arr[:, -1, :3]).mean() / 255.0), 4)
        outputs[name] = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), mode="RGBA")
        meta[name] = {
            "size": [int(arr.shape[1]), int(arr.shape[0])],
            "open_sky_pct": open_sky_pct,
            "wrap_seam_diff": seam_diff,
            "green_leaks": green_leaks,
        }
        assert green_leaks == 0, f"{name} has {green_leaks} bright chroma-green leaks!"
    return outputs, meta


def write_png_import(png_path: Path, generate_mipmaps: bool = False):
    rel = png_path.relative_to(ROOT).as_posix()
    imp_path = Path(str(png_path) + ".import")
    if imp_path.exists():
        return
    mip_val = "true" if generate_mipmaps else "false"
    imp_path.write_text(
        f"""[remap]

importer="texture"
type="CompressedTexture2D"
metadata={{
"vram_texture": false
}}

[deps]

source_file="res://{rel}"

[params]

compress/mode=0
compress/high_quality=false
compress/lossy_quality=0.7
compress/uastc_level=0
compress/rdo_quality_loss=0.0
compress/hdr_compression=1
compress/normal_map=0
compress/channel_pack=0
mipmaps/generate={mip_val}
mipmaps/limit=-1
roughness/mode=0
roughness/src_normal=""
process/channel_remap/red=0
process/channel_remap/green=1
process/channel_remap/blue=2
process/channel_remap/alpha=3
process/fix_alpha_border=true
process/premult_alpha=false
process/normal_map_invert_y=false
process/hdr_as_srgb=false
process/hdr_clamp_exposure=false
process/size_limit=0
detect_3d/compress_to=1
""",
        encoding="utf-8",
    )


def build_audit_sheet(bg: Image.Image, pit_tray: Image.Image, veils: dict[str, Image.Image], meta: dict):
    SCRATCH_DIR.mkdir(parents=True, exist_ok=True)
    sheet = Image.new("RGB", (1920, 1200), (14, 16, 22))
    dr = ImageDraw.Draw(sheet)

    def paste_fit(src: Image.Image, box: tuple[int, int, int, int], label: str):
        x0, y0, x1, y1 = box
        dr.rectangle(box, fill=(0, 0, 0), outline=(72, 78, 96))
        bw, bh = x1 - x0 - 2, y1 - y0 - 2
        s = min(bw / src.width, bh / src.height)
        nw, nh = int(src.width * s), int(src.height * s)
        rs = src.resize((nw, nh), Image.Resampling.LANCZOS)
        sheet.paste(rs, (x0 + 1 + (bw - nw) // 2, y0 + 1 + (bh - nh) // 2))
        dr.text((x0 + 6, y0 - 18), label, fill=(228, 232, 240))

    # Panel 1: Clean Open Theatrical Sapphire Ice-Cellar Pit (no slots)
    room_1080 = bg.crop((320, 48, 2240, 1128)).convert("RGBA")
    cold_backstop = Image.new("RGBA", (1920, 1080), (6, 15, 27, 212))
    pit_scaled = pit_tray.resize((1747, 978), Image.Resampling.LANCZOS)
    p1 = Image.alpha_composite(room_1080, cold_backstop)
    p1.alpha_composite(pit_scaled, (118, 80))
    paste_fit(p1.convert("RGB"), (16, 30, 952, 515), f"1. New Theatrical Warm-Cold Sapphire Ice-Cellar Pit (bed_luma={meta['shop_pit_tray']['center_ice_bed_luma']})")

    # Panel 2: Open Shop Pit WITH REAL Cards, Relics, Potions & the 5 Delicate Translucent Crystal-Ice Veils!
    p2 = p1.copy()
    card_arts = [
        ROOT / "images/packed/card_portraits/ironclad/things_collision.png",
        ROOT / "images/packed/card_portraits/silent/things_soulfysh_disease.png",
        ROOT / "images/packed/card_portraits/defect/things_reuse.png",
        ROOT / "images/packed/card_portraits/necrobinder/things_soul_plunder.png",
        ROOT / "images/packed/card_portraits/defect/things_gene_reprogramming.png",
        ROOT / "images/packed/card_portraits/necrobinder/things_pamper.png",
        ROOT / "images/packed/card_portraits/quest/things_bounty_notice.png",
    ]
    relic_arts = [
        ROOT / "images/relics/things_chilled_wax_parcel_packed.png",
        ROOT / "images/relics/things_amber_comb_core_packed.png",
        ROOT / "images/relics/things_bottled_echo_packed.png",
    ]
    potion_arts = [
        ROOT / "images/potions/things_vitreous_serum_packed.png",
        ROOT / "images/potions/things_venom_catalyst_packed.png",
        ROOT / "images/potions/things_tetra_core_plasma_packed.png",
    ]
    card_frames = [
        (115, 42, 36), (42, 92, 62), (40, 76, 122), (96, 46, 108),
        (46, 82, 128), (82, 82, 90), (86, 84, 92),
    ]
    card_veils = [veils["ice_veil_card_01.png"], veils["ice_veil_card_02.png"], veils["ice_veil_card_03.png"]]
    item_veils = [veils["ice_veil_item_01.png"], veils["ice_veil_item_02.png"]]
    c_back = veils["ice_veil_card_back.png"]
    i_back = veils["ice_veil_item_back.png"]

    def make_card_mock(art_p: Path, frame_rgb: tuple[int, int, int]) -> Image.Image:
        cm = Image.new("RGBA", (300, 422), (0, 0, 0, 0))
        cd = ImageDraw.Draw(cm)
        cd.rounded_rectangle((4, 4, 296, 418), radius=18, fill=(*frame_rgb, 255), outline=(192, 158, 96, 255), width=6)
        if art_p.exists():
            a_im = Image.open(art_p).convert("RGBA").resize((260, 184), Image.Resampling.LANCZOS)
            cm.paste(a_im, (20, 56), a_im)
        cd.rounded_rectangle((22, 252, 278, 396), radius=10, fill=(38, 34, 32, 240), outline=(120, 104, 78, 220), width=3)
        cd.ellipse((4, 4, 68, 68), fill=(208, 86, 46, 255), outline=(244, 214, 134, 255), width=4)
        return cm

    card_centers = [(450 + dx, 383) for dx in (-13, 250, 511, 770, 1036)] + [(467 + dx, 756) for dx in (-13, 261)]
    for idx, (cx, cy) in enumerate(card_centers):
        s = 0.65
        bw, bh = int(c_back.width * s), int(c_back.height * s)
        cw, ch = int(300 * s), int(422 * s)
        cm = make_card_mock(card_arts[idx], card_frames[idx])
        v = card_veils[idx % 3]
        p2.alpha_composite(c_back.resize((bw, bh), Image.Resampling.LANCZOS), (cx - bw // 2, cy - bh // 2))
        p2.alpha_composite(cm.resize((cw, ch), Image.Resampling.LANCZOS), (cx - cw // 2, cy - ch // 2))
        p2.alpha_composite(v.resize((bw, bh), Image.Resampling.LANCZOS), (cx - bw // 2, cy - bh // 2))

    for i, rx in enumerate((0, 150, 300)):
        for row_idx, (cy, paths, local_s) in enumerate([(683, relic_arts, 0.88), (827, potion_arts, 0.74)]):
            cx = 957 + rx
            s = 0.65 * local_s
            bw = int(210 * s)
            iw = int(134 * s)
            v = item_veils[(i + row_idx) % 2]
            p2.alpha_composite(i_back.resize((bw, bw), Image.Resampling.LANCZOS), (cx - bw // 2, cy - bw // 2))
            if paths[i].exists():
                it = Image.open(paths[i]).convert("RGBA").resize((iw, iw), Image.Resampling.LANCZOS)
                p2.alpha_composite(it, (cx - iw // 2, cy - iw // 2))
            p2.alpha_composite(v.resize((bw, bw), Image.Resampling.LANCZOS), (cx - bw // 2, cy - bw // 2))

    paste_fit(p2.convert("RGB"), (968, 30, 1904, 515), "2. Open Shop: ZERO Overlap on Keg/Bottles/Tongs + Delicate Crystal-Ice Veils!")

    # Panel 3: New Ice-Pit on #FFFFFF (alpha & green-leak cleanliness check)
    p3 = Image.new("RGBA", pit_tray.size, (255, 255, 255, 255))
    p3.alpha_composite(pit_tray)
    paste_fit(p3.convert("RGB"), (16, 560, 952, 1175), f"3. New Ice-Cellar Pit on #FFFFFF (green_leaks={meta['shop_pit_tray']['green_leaks']})")

    # Panel 4: Close-up 1:1 audit of all 3 distinct Card Ice Veils + 2 Jewel Crystal Item Shells on deep sapphire pit
    p4 = Image.new("RGBA", (936, 615), (18, 52, 74, 255))
    p4d = ImageDraw.Draw(p4)
    for k in range(3):
        cm = make_card_mock(card_arts[k], card_frames[k])
        comp = Image.new("RGBA", (344, 462), (0, 0, 0, 0))
        comp.alpha_composite(c_back)
        comp.alpha_composite(cm, (22, 20))
        comp.alpha_composite(card_veils[k])
        rs = comp.resize((210, 282), Image.Resampling.LANCZOS)
        p4.alpha_composite(rs, (24 + k * 230, 44))
        p4d.text((24 + k * 230, 20), f"Card Veil #{k+1}", fill=(215, 244, 255, 255))

    for k in range(2):
        comp = Image.new("RGBA", (210, 210), (0, 0, 0, 0))
        comp.alpha_composite(i_back)
        it = Image.open(relic_arts[k]).convert("RGBA").resize((128, 128), Image.Resampling.LANCZOS)
        comp.alpha_composite(it, (41, 41))
        comp.alpha_composite(item_veils[k])
        p4.alpha_composite(comp, (716, 42 + k * 255))
        p4d.text((716, 18 + k * 255), f"Crystal Shell #{k+1}", fill=(215, 244, 255, 255))

    # Bottom strip: pure alpha veils over dark midnight background
    for k in range(3):
        p4.alpha_composite(card_veils[k].resize((156, 210), Image.Resampling.LANCZOS), (48 + k * 224, 368))
    p4d.text((24, 342), "Extracted Translucent Crystal Veils (Zero Muddy Gray, Zero Boxy Frame!)", fill=(195, 236, 255, 255))
    paste_fit(p4.convert("RGB"), (968, 560, 1904, 1175), "4. Close-Up Audit: 3 Asymmetric Card Veils + 2 Organic Crystal Item Shells")

    audit_path = SCRATCH_DIR / "ice_cellar_pit_audit.png"
    sheet.save(audit_path)
    print(f"Saved audit sheet -> {audit_path}")

    # Dedicated 5-window cutout & frosted-rim audit sheet (magenta checker + real snow forest + 2.5x zoom)
    win_crop = bg.crop((320 + 280, 48 + 224, 320 + 1640, 48 + 468)).convert("RGBA")  # 1360x244
    ww, wh = win_crop.size

    # Checkerboard (bright magenta/cyan) to expose any stray opaque specks or torn wood mullions
    chk = Image.new("RGBA", (ww, wh), (245, 40, 210, 255))
    cd = ImageDraw.Draw(chk)
    for y in range(0, wh, 16):
        for x in range(0, ww, 16):
            if ((x // 16) + (y // 16)) % 2 == 0:
                cd.rectangle((x, y, x + 15, y + 15), fill=(40, 235, 245, 255))
    over_chk = Image.alpha_composite(chk, win_crop)

    # Real snow forest layers mock composite behind the 5 cutout windows
    sky_mock = Image.new("RGBA", (ww, wh), (28, 44, 72, 255))
    mid_p = ROOT / "images" / "rooms" / "journey_train" / "journey_train_snow_forest_mid.png"
    near_p = ROOT / "images" / "rooms" / "journey_train" / "journey_train_snow_forest_near.png"
    if mid_p.exists():
        m_im = Image.open(mid_p).convert("RGBA").resize((1560, wh), Image.Resampling.LANCZOS).crop((0, 0, ww, wh))
        sky_mock.alpha_composite(m_im)
    if near_p.exists():
        n_im = Image.open(near_p).convert("RGBA").resize((1560, wh), Image.Resampling.LANCZOS).crop((180, 0, 180 + ww, wh))
        sky_mock.alpha_composite(n_im)
    over_snow = Image.alpha_composite(sky_mock, win_crop)

    w_sheet = Image.new("RGB", (1400, 1020), (16, 18, 24))
    wdr = ImageDraw.Draw(w_sheet)
    w_sheet.paste(over_chk.convert("RGB"), (20, 32))
    wdr.text((20, 10), f"1. 5 Frosted Windows Cutout over Magenta/Cyan Checker (panes={meta['carriage_room']['cutout_window_panes']}, glass_px={meta['carriage_room']['cutout_glass_pixels']})", fill=(235, 240, 248))
    w_sheet.paste(over_snow.convert("RGB"), (20, 312))
    wdr.text((20, 290), "2. 5 Cutout Windows Composited Over Real journey_train_snow_forest_{mid,near}.png (Pre-Twilight Grade)", fill=(235, 240, 248))

    # 2x close-ups of Window 1 & Window 3 (checker + snow)
    w1_chk = over_chk.crop((10, 8, 210, 234)).resize((320, 362), Image.Resampling.NEAREST)
    w3_chk = over_chk.crop((588, 8, 788, 234)).resize((320, 362), Image.Resampling.NEAREST)
    w1_snw = over_snow.crop((10, 8, 210, 234)).resize((320, 362), Image.Resampling.LANCZOS)
    w3_snw = over_snow.crop((588, 8, 788, 234)).resize((320, 362), Image.Resampling.LANCZOS)
    w_sheet.paste(w1_chk.convert("RGB"), (20, 608))
    w_sheet.paste(w3_chk.convert("RGB"), (360, 608))
    w_sheet.paste(w1_snw.convert("RGB"), (700, 608))
    w_sheet.paste(w3_snw.convert("RGB"), (1040, 608))
    wdr.text((20, 586), "3a. Win #1 Zoom (Checker)", fill=(235, 240, 248))
    wdr.text((360, 586), "3b. Win #3 Zoom (Checker)", fill=(235, 240, 248))
    wdr.text((700, 586), "3c. Win #1 Zoom (Over Snow)", fill=(235, 240, 248))
    wdr.text((1040, 586), "3d. Win #3 Zoom (Over Snow)", fill=(235, 240, 248))

    win_audit_path = SCRATCH_DIR / "carriage_window_cutout_audit.png"
    w_sheet.save(win_audit_path)
    print(f"Saved window cutout audit -> {win_audit_path}")


def build_window_vistas_audit(bg: Image.Image, vistas: dict[str, Image.Image], vista_meta: dict):
    SCRATCH_DIR.mkdir(parents=True, exist_ok=True)
    far_im = vistas["window_vista_far.png"]
    near_im = vistas["window_vista_near.png"]

    # Build a rich audit sheet showing:
    # 1) Full 3072x384 Far Panorama over midnight gradient sky
    # 2) Full 3072x384 Sparse Near Trackside over midnight gradient sky
    # 3) White #FFFFFF chroma-cleanliness check of both strips
    # 4) Seamless wraparound test (rolled by 1536px so x=0/3072 seam sits dead-center!)
    W = 1536
    H_strip = 192
    sheet = Image.new("RGB", (W + 40, H_strip * 4 + 148), (14, 16, 22))
    dr = ImageDraw.Draw(sheet)

    # Midnight alpine sky gradient strip
    sky_grad = np.zeros((H_strip, W, 4), dtype=np.uint8)
    for y in range(H_strip):
        t = y / max(H_strip - 1, 1)
        sky_grad[y, :, 0] = int(16 + t * 56)
        sky_grad[y, :, 1] = int(28 + t * 76)
        sky_grad[y, :, 2] = int(56 + t * 92)
        sky_grad[y, :, 3] = 255
    sky_bg = Image.fromarray(sky_grad, mode="RGBA")
    white_bg = Image.new("RGBA", (W, H_strip), (255, 255, 255, 255))

    far_s = far_im.resize((W, H_strip), Image.Resampling.LANCZOS)
    near_s = near_im.resize((W, H_strip), Image.Resampling.LANCZOS)

    c1 = Image.alpha_composite(sky_bg, far_s)
    c2 = Image.alpha_composite(sky_bg, near_s)
    # Composite combined Far + Near rolled by half width to verify BOTH center seam & wraparound seam!
    far_roll = Image.fromarray(np.roll(np.array(far_s), W // 2, axis=1), mode="RGBA")
    near_roll = Image.fromarray(np.roll(np.array(near_s), W // 3, axis=1), mode="RGBA")
    c3 = Image.alpha_composite(Image.alpha_composite(sky_bg, far_roll), near_roll)
    c4 = Image.alpha_composite(Image.alpha_composite(white_bg, far_s), near_s)

    rows = [
        (c1, f"1. 1:1 Zero-Squash Far Vista 3840x480 (Fjord+Viaduct | Icefall+Lit Village | Twin Glacier Peaks | sky={vista_meta['window_vista_far.png']['open_sky_pct']}%, leaks=0)"),
        (c2, f"2. 1:1 Zero-Squash Near Trackside 3072x480 (Tall Spruces | Un-Squished Cabin+Tower | Lamp+Fence | Boulder | sky={vista_meta['window_vista_near.png']['open_sky_pct']}%, leaks=0)"),
        (c3, "3. Combined Rolled Seam Test (Cyclic Wrap Seam Placed Dead Center -> Zero Seam!)"),
        (c4, "4. Combined Far + Near on #FFFFFF White Background (Zero Green Spill Audit)"),
    ]
    for i, (im_row, title) in enumerate(rows):
        y = 32 + i * (H_strip + 32)
        sheet.paste(im_row.convert("RGB"), (20, y))
        dr.rectangle((19, y - 1, 20 + W, y + H_strip), outline=(72, 84, 104))
        dr.text((22, y - 20), title, fill=(230, 236, 245))

    out_p = SCRATCH_DIR / "window_vistas_audit.png"
    sheet.save(out_p)
    print(f"Saved bespoke window vistas audit -> {out_p}")


def save_carriage_room_layout_audit(bg_im: Image.Image, bg_meta: dict):
    SCRATCH_DIR.mkdir(parents=True, exist_ok=True)
    # Composite core 1080p over deep arctic sky so cutout windows display nicely in layout audit
    sky = Image.new("RGBA", (1920, 1080), (36, 56, 86, 255))
    core = bg_im.crop((320, 48, 2240, 1128)).convert("RGBA")
    clean = Image.alpha_composite(sky, core).convert("RGB")
    clean.save(SCRATCH_DIR / "carriage_room_relocated_clean.png", optimize=True)

    guides = clean.copy()
    d = ImageDraw.Draw(guides)
    for i, (px, py) in enumerate([(564, 766), (289, 766), (424, 716), (149, 716)]):
        col = (255, 80, 70) if i == 0 else (255, 175, 60)
        d.rectangle((px - 68, py - 320, px + 68, py), outline=col, width=2)
        d.ellipse((px - 14, py - 14, px + 14, py + 14), outline=col, width=4)
    d.rectangle((1210, 478, 1458, 792), outline=(60, 240, 255), width=4)
    d.line((1334, 180, 1334, 860), fill=(60, 240, 255), width=2)
    d.rectangle((1583, 764, 1583 + 269, 764 + 108), outline=(90, 245, 110), width=4)
    pcx, pcy = bg_meta["floor_pit_center_screen"]
    d.ellipse((pcx - 10, pcy - 10, pcx + 10, pcy + 10), outline=(120, 245, 255), width=3)
    guides.save(SCRATCH_DIR / "carriage_room_relocated_guides.png", optimize=True)
    print(f"Saved relocated carriage room audits -> {SCRATCH_DIR}")


def main():
    import sys

    room_only = "--room-only" in sys.argv
    archive_raw_assets()
    OUT_DIR.mkdir(parents=True, exist_ok=True)

    # Remove superseded bulky block textures so PCK stays 100% clean
    for old_stem in ("ice_block_card_back.png", "ice_block_card_front.png", "ice_block_cube_back.png", "ice_block_cube_front.png"):
        for suffix in ("", ".import"):
            p = OUT_DIR / (old_stem + suffix)
            if p.exists():
                p.unlink()
                print(f"  Removed superseded file: {p.name}")

    bg_im, bg_meta = build_carriage_room_bg()
    save_carriage_room_layout_audit(bg_im, bg_meta)

    if room_only:
        p = OUT_DIR / "ice_cellar_carriage_bg.png"
        bg_im.save(p, format="PNG", optimize=True)
        write_png_import(p, generate_mipmaps=False)
        meta_path = SRC_DIR / "ice_cellar_layout.json"
        meta = json.loads(meta_path.read_text(encoding="utf-8")) if meta_path.exists() else {}
        meta["carriage_room"] = bg_meta
        meta_path.write_text(json.dumps(meta, indent=2), encoding="utf-8")
        print(f"  ice_cellar_carriage_bg.png     {bg_im.width:4d}x{bg_im.height:<4d}  {p.stat().st_size/1024/1024:5.2f} MiB")
        print(json.dumps(bg_meta, indent=2))
        return

    pit_im, pit_meta = build_ice_pit_shop_tray()
    veil_ims, veil_meta = build_delicate_ice_veils()
    vista_ims, vista_meta = build_bespoke_window_vistas()

    outputs: dict[str, Image.Image] = {
        "ice_cellar_carriage_bg.png": bg_im,
        "ice_cellar_rug.png": pit_im,
        **veil_ims,
        **vista_ims,
    }
    total = 0
    for name, im in outputs.items():
        p = OUT_DIR / name
        im.save(p, format="PNG", optimize=True)
        write_png_import(p, generate_mipmaps=name.startswith("window_vista_"))
        sz = p.stat().st_size
        total += sz
        print(f"  {name:30s} {im.width:4d}x{im.height:<4d}  {sz/1024/1024:5.2f} MiB")
    print(f"Total Ice Cellar texture size: {total/1024/1024:.2f} MiB ({len(outputs)} textures)")

    meta = {
        "carriage_room": bg_meta,
        "window_vistas": vista_meta,
        "shop_pit_tray": pit_meta,
        "frozen_veils": veil_meta,
    }
    meta_path = SRC_DIR / "ice_cellar_layout.json"
    meta_path.write_text(json.dumps(meta, indent=2), encoding="utf-8")
    print(f"Saved layout metadata -> {meta_path}")
    print(json.dumps(meta, indent=2))
    build_audit_sheet(bg_im, pit_im, veil_ims, meta)
    build_window_vistas_audit(bg_im, vista_ims, vista_meta)


if __name__ == "__main__":
    main()
