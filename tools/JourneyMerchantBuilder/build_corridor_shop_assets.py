from __future__ import annotations

import json
import math
import shutil
import wave
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

ROOT = Path(r"d:\Things\Things-Workspace\STS2_Things")
ARTIFACT_DIR = Path(r"C:\Users\adner\.gemini\antigravity\brain\61228bbe-2d9b-42ad-922a-ec443fb2b252")
SRC_DIR = ROOT / "source_assets" / "merchant" / "corridor_skybridge"
OUT_DIR = ROOT / "images" / "rooms" / "journey_corridor_skybridge"
SFX_DIR = ROOT / "sfx" / "journey"
SCRATCH_DIR = ROOT / "tmp" / "corridor_shop_audit"

SR = 44100

RAW_SOURCES = {
    "raw_corridor_viaduct_room.jpg": ARTIFACT_DIR / "corridor_viaduct_fixed_b_1797352467198.jpg",
    "raw_corridor_curio_tray.jpg": ARTIFACT_DIR / "corridor_shop_tray_b_1797346597483.jpg",
}

# Exact live v0.115.0 Merchant Room grounding targets:
#   4P Heroes: P1(564,766), P2(289,766), P3(424,716), P4(149,716)
#   Live Merchant visual center: x = 1334.0, bounds x = 1210..1458, y = 478..792
#   Raised horizontal stone parapet base: y = 638px (+78px..+128px flat stone deck behind ALL 4P heroes!)
MERCHANT_CENTER_X = 1334.0
PARAPET_BASE_SRC = 742
SHIFT_Y_UP = 104
PARAPET_BASE_DST = PARAPET_BASE_SRC - SHIFT_Y_UP  # 638px
PAD_X = 320
PAD_TOP = 48
PAD_BOT = 72


def archive_raw_assets() -> None:
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    for dst_name, src_path in RAW_SOURCES.items():
        dst = SRC_DIR / dst_name
        if src_path.exists():
            shutil.copy2(src_path, dst)
        assert dst.exists(), f"Missing archived raw source: {dst}"


def fit_room_core_1920x1080(src_rgb: Image.Image) -> tuple[Image.Image, dict]:
    """
    Centers the standalone velvet curio pavilion dead-on the live vanilla Merchant (x=1334px, 0px error)
    and raises the horizontal crumbling stone bridge parapet cleanly to base y=638px via a continuous
    piecewise perspective floor-depth expansion below y=638px:
      - Upper backdrop (y < 638: Observatory Dome, sky, cloud sea, parapet, canopy, hanging lanterns,
        travel chest + brass armillary) stays 1:1 unstretched native painted gouache.
      - Far-left horizontal shift fill uses a non-mirrored translated parapet/deck strip with a 16px
        cosine feather (zero mirror symmetry fold!).
      - Flat blue-slate stone deck & woven curio carpet (y = 638..1080) expand smoothly forward so
        ALL 4 multiplayer heroes stand +78..+128px clear of the bridge edge, all 4 iron poles stay
        100% razor-straight, and the Merchant (bottom y=792) sits squarely inside the woven carpet!
    """
    resized = src_rgb.resize((1920, 1080), Image.Resampling.LANCZOS)
    arr = np.array(resized, dtype=np.float32)
    H, W, _ = arr.shape
    lum = (0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]) / 255.0

    # Auto-detect exact front wrought-iron poles to compute 0px-error Merchant horizontal alignment
    band = lum[550:735, 880:1690]
    pole_xs = np.where((band < 0.28).mean(axis=0) > 0.50)[0] + 880
    p_left = float(pole_xs[pole_xs < 1000].mean())
    p_right = float(pole_xs[pole_xs > 1580].mean())
    pav_center_src = 0.5 * (p_left + p_right)
    shift_x = int(round(MERCHANT_CENTER_X - pav_center_src))

    shifted_x = np.zeros_like(arr)
    if shift_x > 0:
        shifted_x[:, shift_x:] = arr[:, : W - shift_x]
        # Non-mirrored translated strip from identical flat unbroken left parapet/deck/sky (zero mirror seam!)
        src_fill_x0 = 68
        fill_strip = arr[:, src_fill_x0 : src_fill_x0 + shift_x]
        shifted_x[:, :shift_x] = fill_strip
        # Smooth 16px cosine horizontal blend across x = shift_x - 8 .. shift_x + 8
        half_b = 8
        for k in range(-half_b, half_b + 1):
            xk = shift_x + k
            if 0 <= xk < W:
                # 0 at left edge (-half_b), 1 at right edge (+half_b)
                t = 0.5 * (1.0 - math.cos(math.pi * (k + half_b) / (2.0 * half_b)))
                col_fill = arr[:, src_fill_x0 + shift_x + k]
                col_main = arr[:, max(0, k)]
                shifted_x[:, xk] = col_fill * (1.0 - t) + col_main * t
    elif shift_x < 0:
        sx = -shift_x
        shifted_x[:, : W - sx] = arr[:, sx:]
        shifted_x[:, W - sx :] = arr[:, W - sx - 68 : W - 68]
    else:
        shifted_x = arr.copy()

    # Piecewise-continuous vertical raised-parapet perspective remap
    out = np.zeros_like(shifted_x)
    out[:PARAPET_BASE_DST] = shifted_x[SHIFT_Y_UP:PARAPET_BASE_SRC]

    dst_floor_h = H - PARAPET_BASE_DST  # 442px
    src_floor_h = H - PARAPET_BASE_SRC  # 338px
    u = np.linspace(0.0, 1.0, dst_floor_h, dtype=np.float32)
    u_src = 0.86 * u + 0.14 * (u * u)
    y_sample = PARAPET_BASE_SRC + u_src * (src_floor_h - 1.0)
    y0_i = np.floor(y_sample).astype(np.int32)
    y1_i = np.minimum(y0_i + 1, H - 1)
    frac = (y_sample - y0_i)[:, None, None]
    out[PARAPET_BASE_DST:] = shifted_x[y0_i] * (1.0 - frac) + shifted_x[y1_i] * frac

    fit_meta = {
        "pavilion_center_src_x": round(pav_center_src, 1),
        "shift_x_px": shift_x,
        "pavilion_center_dst_x": round(pav_center_src + shift_x, 1),
        "shift_y_up_px": SHIFT_Y_UP,
        "parapet_base_dst_y": PARAPET_BASE_DST,
    }
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), mode="RGB"), fit_meta


def extend_16x9_to_2560x1200(
    core_1920: Image.Image,
    darken_wings: float = 0.78,
    pad_top: int = PAD_TOP,
    pad_bot: int = PAD_BOT,
    pad_x: int = PAD_X,
) -> Image.Image:
    core_arr = np.array(core_1920, dtype=np.float32)
    W, H = 2560, 1200
    out = np.zeros((H, W, 3), dtype=np.float32)
    out[pad_top : pad_top + 1080, pad_x : pad_x + 1920] = core_arr

    top_strip = core_arr[1 : pad_top + 1, :][::-1]
    t_fade = np.linspace(0.86, 1.00, pad_top, dtype=np.float32)[:, None, None]
    out[0:pad_top, pad_x : pad_x + 1920] = top_strip * t_fade

    bot_strip = core_arr[-pad_bot - 1 : -1, :][::-1]
    b_fade = np.linspace(0.96, 0.42, pad_bot, dtype=np.float32)[:, None, None]
    out[pad_top + 1080 : H, pad_x : pad_x + 1920] = bot_strip * b_fade

    left_src = out[:, pad_x + 2 : pad_x + pad_x + 2][:, ::-1]
    l_fade = np.linspace(darken_wings, 0.99, pad_x, dtype=np.float32)[None, :, None]
    out[:, 0:pad_x] = left_src * l_fade

    right_src = out[:, pad_x + 1920 - pad_x - 2 : pad_x + 1920 - 2][:, ::-1]
    r_fade = np.linspace(0.99, darken_wings, pad_x, dtype=np.float32)[None, :, None]
    out[:, pad_x + 1920 : W] = right_src * r_fade

    for seam_x in (pad_x, pad_x + 1920):
        band = out[:, seam_x - 6 : seam_x + 6].copy()
        blurred = np.array(
            Image.fromarray(np.clip(band, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.8)),
            dtype=np.float32,
        )
        w = np.exp(-((np.arange(12, dtype=np.float32) - 5.5) / 2.6) ** 2)[None, :, None]
        out[:, seam_x - 6 : seam_x + 6] = band * (1.0 - w * 0.55) + blurred * (w * 0.55)

    for seam_y in (pad_top, pad_top + 1080):
        band = out[seam_y - 5 : seam_y + 5, :].copy()
        blurred = np.array(
            Image.fromarray(np.clip(band, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.6)),
            dtype=np.float32,
        )
        w = np.exp(-((np.arange(10, dtype=np.float32) - 4.5) / 2.2) ** 2)[:, None, None]
        out[seam_y - 5 : seam_y + 5, :] = band * (1.0 - w * 0.55) + blurred * (w * 0.55)

    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), mode="RGB")


def build_sky_and_canopy_mask(core_1920: Image.Image, fit_meta: dict) -> tuple[Image.Image, dict]:
    """
    Pixel-accurate 3-channel mask for the Centered & Raised Horizontal Sky-Bridge Curio Pavilion:
      - R channel: Open 3-mood sky (above horizon y~368, cleanly excluding the solid stone
                   Observatory Dome ribs/walls, pavilion canopy roof, finials, poles, lanterns, and parapet)
      - G channel: 7-bank back-to-front living gouache cumulus cloud sea (horizon y~368 down to exact
                   jagged stone parapet contour base y~638, strictly excluding stone parapet, pier lantern,
                   travel chest + brass armillary sphere, canopy awning, all 4 iron poles, hanging lanterns,
                   hanging brass astrolabe & wind chime, and fluttering crimson ribbons!)
      - B channel: Soft canopy velvet valance & fluttering wind-ribbon sway mask for subtle sky-bridge wind!
    """
    arr = np.array(core_1920, dtype=np.float32) / 255.0
    H, W, _ = arr.shape
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
    lum = 0.299 * r + 0.587 * g + 0.114 * b

    yy, xx = np.mgrid[0:H, 0:W]

    # 1) Continuous foreground bottom mass: raised horizontal weathered stone parapet wall + wide deck
    #    + stone lantern pier (x~766..864, y~390..640) + right travel trunk & brass armillary (x~1570..1670)
    warm_stone = ((r - b) > -0.025) & ((g - b) > -0.020) & (lum < 0.69)
    dark_structure = lum < 0.28
    bright_lantern = (r > 0.72) & (g > 0.46) & (b < 0.38)

    fg_solid = yy >= PARAPET_BASE_DST
    parapet_cand = (yy >= 388) & (yy < PARAPET_BASE_DST + 6) & (warm_stone | dark_structure | bright_lantern)
    # Stone pier cap + bronze/iron lantern frame + warm flame (strictly x=766..864)
    pier_cap = (xx >= 764) & (xx <= 866) & (yy >= 488) & (yy < 545) & (lum < 0.74)
    pier_lamp = (xx >= 782) & (xx <= 848) & (yy >= 390) & (yy < 494) & (
        (lum < 0.56) | bright_lantern | ((r > 0.58) & (g > 0.38) & (b < 0.30))
    )
    pier_ok = ndimage.binary_fill_holes(ndimage.binary_closing(pier_cap | pier_lamp, structure=np.ones((5, 5))))
    # Right travel trunk + brass armillary sphere (strictly x=1580..1656, y=486..560 so zero twilight cloud leaks!)
    arm_raw = (xx >= 1580) & (xx <= 1656) & (yy >= 486) & (yy < 562) & (
        (lum < 0.56) | (((r - b) > 0.14) & (b < 0.34))
    )
    arm_ok = ndimage.binary_fill_holes(ndimage.binary_closing(arm_raw, structure=np.ones((3, 3))))
    parapet_cand |= pier_ok | arm_ok
    above_wall = (yy < 514) & ~pier_ok & ~arm_ok
    parapet_cand &= ~above_wall

    seed_bottom = np.zeros((H, W), dtype=bool)
    seed_bottom[PARAPET_BASE_DST - 6 : PARAPET_BASE_DST + 6, :] = True
    parapet_mass = ndimage.binary_propagation(seed_bottom, mask=(parapet_cand | (yy >= PARAPET_BASE_DST - 6)))
    parapet_mass |= (yy >= 522) & ((xx <= 170) | (xx >= 1800)) & (lum < 0.68)
    parapet_mass = ndimage.binary_closing(parapet_mass, structure=np.ones((7, 7)))
    parapet_mass = ndimage.binary_fill_holes(parapet_mass)
    fg_solid |= parapet_mass

    # 2) Standalone Open-Air Velvet Pavilion Canopy (centered at x=1334, poles at 986, 1090, 1555, 1684)
    #    Trace actual velvet roof crest tightly (finials protected separately by finial_peaks!)
    top_knots_x = np.array([972, 986, 1028, 1090, 1212, 1334, 1456, 1555, 1638, 1684, 1698], dtype=np.float32)
    top_knots_y = np.array([232, 206, 186, 126, 148, 154, 148, 126, 186, 206, 232], dtype=np.float32)
    canopy_top_y = np.interp(xx.astype(np.float32), top_knots_x, top_knots_y)

    bot_knots_x = np.array([972, 1005, 1110, 1334, 1545, 1665, 1698], dtype=np.float32)
    bot_knots_y = np.array([314, 326, 348, 370, 348, 326, 314], dtype=np.float32)
    canopy_bot_y = np.interp(xx.astype(np.float32), bot_knots_x, bot_knots_y)

    in_roof_poly = (xx >= 972) & (xx <= 1698) & (yy >= canopy_top_y) & (yy <= canopy_bot_y)
    is_bright_sky_peek = (yy >= 295) & (lum > 0.50) & (r > 0.56) & (g > 0.42)
    # Reject pale twilight sky/cloud wisps along upper sagging edge & outer left/right canopy flanks
    near_roof_edge = (yy <= canopy_top_y + 54) | (xx <= 990) | (xx >= 1680)
    is_sky_above_sag = near_roof_edge & (
        ((lum > 0.34) & ((r - g) < 0.095))
        | ((lum > 0.30) & (b > 0.35) & ((r - g) < 0.080))
    )
    finial_peaks = (
        ((xx >= 978) & (xx <= 994) & (yy >= 136) & (yy <= 212))
        | ((xx >= 1082) & (xx <= 1098) & (yy >= 88) & (yy <= 160))
        | ((xx >= 1547) & (xx <= 1563) & (yy >= 88) & (yy <= 160))
        | ((xx >= 1676) & (xx <= 1692) & (yy >= 136) & (yy <= 212))
    ) & (lum < 0.38)
    canopy_roof_raw = (in_roof_poly & ~is_bright_sky_peek & ~is_sky_above_sag) | finial_peaks
    canopy_roof = ndimage.binary_closing(canopy_roof_raw, structure=np.ones((5, 5)))
    canopy_roof = ndimage.binary_fill_holes(canopy_roof)
    lbl, ncomp = ndimage.label(canopy_roof)
    clean_roof = np.zeros_like(canopy_roof)
    for k in range(1, ncomp + 1):
        comp = lbl == k
        if int(comp.sum()) >= 180:
            clean_roof |= comp

    # Detect exact X columns of all 4 straight vertical wrought-iron poles inside y=400..610
    pole_band = arr[400:610, 955:1720]
    col_dark = (0.299 * pole_band[:, :, 0] + 0.587 * pole_band[:, :, 1] + 0.114 * pole_band[:, :, 2]) < 0.30
    pole_cols = np.where(col_dark.mean(axis=0) > 0.50)[0] + 955
    pole_mask = np.zeros((H, W), dtype=bool)
    for cx in pole_cols:
        pole_mask[150:650, max(0, cx - 3) : min(W, cx + 4)] = True
    canopy_hanging = pole_mask & (lum < 0.48)

    # Tight surgical bounding boxes strictly around ONLY the 4 hanging fixtures + chains + teardrop pendants
    fixture_boxes = [
        (1106, 304, 1164, 434),
        (1164, 312, 1212, 406),
        (1430, 305, 1474, 478),
        (1482, 290, 1536, 414),
    ]
    fixture_mask_all = np.zeros((H, W), dtype=bool)
    for fx0, fy0, fx1, fy1 in fixture_boxes:
        in_fx = (xx >= fx0) & (xx <= fx1) & (yy >= fy0) & (yy <= fy1)
        fx_pix = in_fx & (
            (lum < 0.47)
            | ((r > 0.78) & (g > 0.52) & (b < 0.36))
            | ((r > 0.62) & (g > 0.42) & (b < 0.28))
        )
        fx_pix = ndimage.binary_closing(fx_pix, structure=np.ones((3, 3)))
        fx_pix = ndimage.binary_fill_holes(fx_pix)
        fixture_mask_all |= fx_pix
    canopy_hanging |= fixture_mask_all

    # Side fluttering crimson-burgundy wind ribbons strictly connected to canopy/poles
    ribbon_boxes = [
        (964, 240, 1048, 420),
        (1078, 268, 1142, 420),
        (1532, 244, 1612, 398),
        (1668, 232, 1762, 408),
    ]
    ribbon_cand = np.zeros((H, W), dtype=bool)
    for rx0, ry0, rx1, ry1 in ribbon_boxes:
        in_rb = (xx >= rx0) & (xx <= rx1) & (yy >= ry0) & (yy <= ry1)
        ribbon_cand |= in_rb & ((r - g) > 0.115) & (lum < 0.43) & (b < 0.38)
    ribbon_cand &= ~fixture_mask_all
    ribbon_cand = ndimage.binary_closing(ribbon_cand, structure=np.ones((3, 3)))
    ribbon_seed = clean_roof | (pole_mask & (yy >= 210) & (yy <= 415))
    ribbon_mask_all = ndimage.binary_propagation(ribbon_seed, mask=(ribbon_seed | ribbon_cand)) & ribbon_cand
    canopy_hanging |= ribbon_mask_all

    fg_canopy = clean_roof | canopy_hanging
    fg_solid |= fg_canopy

    # 3) Protect the Shattered Gothic Sky-Observatory Dome via exact row-wise sky background subtraction
    sky_ref = np.median(arr[:, 760:940, :], axis=1, keepdims=True)
    sky_diff = np.linalg.norm(arr - sky_ref, axis=2)
    sky_ref_lum = 0.299 * sky_ref[:, :, 0] + 0.587 * sky_ref[:, :, 1] + 0.114 * sky_ref[:, :, 2]

    dome_cap = (((xx - 462.0) / 224.0) ** 2 + ((yy - 284.0) / 232.0) ** 2) <= 1.0
    in_obs = (xx >= 195) & (xx <= 740) & (yy >= 50) & (yy <= 485) & ((yy >= 230) | dome_cap)
    soft_cloud_edge = ((xx < 252) | (xx > 668)) & ((r - g) > 0.025) & (lum > 0.43)
    obs_stone_cand = in_obs & ~soft_cloud_edge & (
        ((yy < 228) & ((sky_diff > 0.072) | (lum < sky_ref_lum - 0.042)))
        | ((yy >= 228) & ((lum < 0.46) | (sky_diff > 0.095) | ((r - b) > 0.16)))
    )
    obs_seed = (xx >= 285) & (xx <= 635) & (yy >= 215) & (yy <= 405) & obs_stone_cand
    obs_mask = ndimage.binary_propagation(obs_seed, mask=obs_stone_cand)
    obs_mask = ndimage.binary_closing(obs_mask, structure=np.ones((5, 5)))
    obs_mask |= ndimage.binary_fill_holes(obs_mask & (yy >= 200))
    obs_fade = np.clip((472.0 - yy.astype(np.float32)) / 82.0, 0.0, 1.0)
    obs_alpha = ndimage.gaussian_filter(obs_mask.astype(np.float32), sigma=1.1) * obs_fade

    # 4) Build smooth Open-Air Sky (R) & 7-Bank Cloud-Sea (G) channels
    open_air_eroded = ndimage.binary_erosion(~fg_solid, iterations=1).astype(np.float32)
    open_air_soft = ndimage.gaussian_filter(open_air_eroded, sigma=1.1)
    open_air_soft *= (1.0 - obs_alpha * 0.90)

    horizon_y = 368.0
    cloud_t = np.clip((yy.astype(np.float32) - (horizon_y - 26.0)) / 52.0, 0.0, 1.0)
    cloud_t = cloud_t * cloud_t * (3.0 - 2.0 * cloud_t)

    m_sky = open_air_soft * (1.0 - cloud_t)
    m_cloud = open_air_soft * cloud_t

    # 5) Build B channel: STRICTLY hanging scalloped velvet valance & fluttering crimson wind ribbons
    #    (excluding rigid brass lanterns, iron poles, astrolabe & chime!)
    valance_pin = np.clip((yy.astype(np.float32) - (canopy_bot_y - 60.0)) / 46.0, 0.0, 1.0)
    b_sway = np.clip(
        clean_roof.astype(np.float32) * valance_pin * 0.85 + ribbon_mask_all.astype(np.float32) * 1.0,
        0.0,
        1.0,
    )
    rigid_mask = ndimage.binary_dilation(pole_mask | fixture_mask_all, iterations=3).astype(np.float32)
    b_sway *= (1.0 - rigid_mask)
    b_sway = ndimage.gaussian_filter(b_sway, sigma=1.2)

    mask_core = np.stack([m_sky, m_cloud, b_sway], axis=-1)

    W2, H2 = 2560, 1200
    m_full = np.zeros((H2, W2, 3), dtype=np.float32)
    m_full[PAD_TOP : PAD_TOP + H, PAD_X : PAD_X + W] = mask_core
    m_full[0:PAD_TOP, PAD_X : PAD_X + W, 0] = 1.0
    m_full[:, 0:PAD_X, 0:2] = m_full[:, PAD_X + 2 : PAD_X + PAD_X + 2, 0:2][:, ::-1]
    m_full[:, PAD_X + W : W2, 0:2] = m_full[:, PAD_X + W - PAD_X - 2 : PAD_X + W - 2, 0:2][:, ::-1]

    mask_full_img = Image.fromarray(np.clip(m_full * 255.0, 0, 255).astype(np.uint8), mode="RGB")

    # Auto-detect exact warm glowing lantern, observatory beacon & brass armillary centers on 1920x1080 core
    light_boxes = [
        ("pier_lantern", 775, 395, 855, 490),
        ("canopy_lantern_left", 1100, 330, 1170, 425),
        ("canopy_lantern_right", 1475, 295, 1545, 395),
        ("observatory_beacon", 320, 285, 410, 385),
        ("chest_armillary", 1575, 480, 1690, 610),
    ]
    lights = {}
    for name, lx0, ly0, lx1, ly1 in light_boxes:
        sub = arr[ly0:ly1, lx0:lx1]
        warmth = np.clip((sub[:, :, 0] - sub[:, :, 2]) * sub[:, :, 0], 0.0, 1.0)
        thr = float(warmth.max()) * 0.58
        wys, wxs = np.where(warmth >= thr)
        cx = lx0 + float(wxs.mean()) if len(wxs) else (lx0 + lx1) * 0.5
        cy = ly0 + float(wys.mean()) if len(wys) else (ly0 + ly1) * 0.5
        lights[name] = {
            "screen_xy": [round(cx, 1), round(cy, 1)],
            "canvas_uv": [round((cx + PAD_X) / 2560.0, 5), round((cy + PAD_TOP) / 1200.0, 5)],
        }

    meta = {
        **fit_meta,
        "core_offset": [PAD_X, PAD_TOP],
        "horizon_y_1080": horizon_y,
        "horizon_uv_y_2560": round((horizon_y + PAD_TOP) / 1200.0, 5),
        "sky_coverage_pct": round(float((m_sky > 0.5).mean()) * 100.0, 2),
        "cloud_coverage_pct": round(float((m_cloud > 0.5).mean()) * 100.0, 2),
        "canopy_sway_pct": round(float((b_sway > 0.25).mean()) * 100.0, 2),
        "observatory_protected_pct": round(float((obs_alpha > 0.5).mean()) * 100.0, 2),
        "lights": lights,
    }
    return mask_full_img, meta


def extract_curio_shop_rug(src_rgb: Image.Image) -> tuple[Image.Image, dict]:
    arr = np.array(src_rgb.convert("RGB"), dtype=np.float32)
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
    max_rb = np.maximum(r, b)
    green_excess = g - max_rb

    is_bg_cand = (g > 110.0) & (green_excess > 24.0)
    seed = np.zeros_like(is_bg_cand)
    seed[0, :] = is_bg_cand[0, :]
    seed[-1, :] = is_bg_cand[-1, :]
    seed[:, 0] = is_bg_cand[:, 0]
    seed[:, -1] = is_bg_cand[:, -1]
    bg_mask = ndimage.binary_propagation(seed, mask=is_bg_cand)

    h_raw, w_raw, _ = arr.shape
    xx = np.arange(w_raw)[None, :]
    fringe_band = (xx < int(w_raw * 0.085)) | (xx > int(w_raw * 0.915))
    tassel_gaps = fringe_band & (g > 115.0) & (green_excess > 30.0)
    bg_mask |= tassel_gaps

    fg_hard = ~bg_mask
    near_bg = ndimage.binary_dilation(bg_mask, iterations=2) & fg_hard
    alpha = fg_hard.astype(np.float32)
    rim_fade = np.clip(1.0 - (green_excess - 6.0) / 38.0, 0.0, 1.0)
    alpha = np.where(near_bg & (green_excess > 6.0), rim_fade, alpha)
    alpha = np.where(bg_mask, 0.0, alpha)

    out_r = r.copy()
    out_g = g.copy()
    out_b = b.copy()
    spill = np.maximum(0.0, out_g - (max_rb + 2.0))
    despill_zone = ndimage.binary_dilation(bg_mask, iterations=4) | fringe_band
    out_g = np.where(despill_zone, np.minimum(out_g, max_rb + 1.5), np.minimum(out_g, max_rb + 10.0))
    warm_fix = despill_zone & (spill > 4.0) & (alpha > 0.05)
    out_r = np.where(warm_fix, np.clip(out_r + spill * 0.14, 0, 255), out_r)

    rgba = np.dstack([
        np.clip(out_r, 0, 255),
        np.clip(out_g, 0, 255),
        np.clip(out_b, 0, 255),
        np.clip(alpha * 255.0, 0, 255),
    ]).astype(np.uint8)

    ys, xs = np.where(rgba[:, :, 3] > 24)
    y0, y1, x0, x1 = int(ys.min()), int(ys.max()), int(xs.min()), int(xs.max())
    pad = 12
    crop = Image.fromarray(rgba, mode="RGBA").crop(
        (max(0, x0 - pad), max(0, y0 - pad), min(w_raw, x1 + pad + 1), min(h_raw, y1 + pad + 1))
    )

    c_arr = np.array(crop, dtype=np.float32)
    a_f = c_arr[:, :, 3:4] / 255.0
    premul = np.concatenate([c_arr[:, :, :3] * a_f, c_arr[:, :, 3:4]], axis=-1)
    pm_img = Image.fromarray(np.clip(premul, 0, 255).astype(np.uint8), mode="RGBA").resize(
        (1920, 1075), Image.Resampling.LANCZOS
    )
    pm_arr = np.array(pm_img, dtype=np.float32)
    a2 = pm_arr[:, :, 3:4]
    rgb2 = np.where(a2 > 1.0, np.clip(pm_arr[:, :, :3] / np.maximum(a2 / 255.0, 1e-4), 0, 255), 0.0)
    m_rb2 = np.maximum(rgb2[:, :, 0], rgb2[:, :, 2])
    rgb2[:, :, 1] = np.minimum(rgb2[:, :, 1], m_rb2 + 10.0)
    final_rgba = np.concatenate([rgb2, a2], axis=-1).astype(np.uint8)

    fr, fg, fb, fa = final_rgba[:, :, 0], final_rgba[:, :, 1], final_rgba[:, :, 2], final_rgba[:, :, 3]
    green_leaks = int(
        (
            (fa > 102)
            & (fg > 153)
            & ((fg.astype(np.int32) - fr.astype(np.int32)) > 56)
            & ((fg.astype(np.int32) - fb.astype(np.int32)) > 56)
        ).sum()
    )

    tr_roi = final_rgba[60:340, 1540:1800]
    tw = np.clip(
        (tr_roi[:, :, 0].astype(np.float32) - tr_roi[:, :, 2].astype(np.float32))
        * (tr_roi[:, :, 0].astype(np.float32) / 255.0),
        0,
        255,
    )
    lys, lxs = np.where(tw >= float(tw.max()) * 0.62)
    l_cx = 1540 + float(lxs.mean()) if len(lxs) else 1680.0
    l_cy = 60 + float(lys.mean()) if len(lys) else 200.0

    tray_meta = {
        "size": [1920, 1075],
        "opaque_pct": round(float((fa > 128).mean()) * 100.0, 2),
        "green_leaks": green_leaks,
        "lantern_uv": [round(l_cx / 1920.0, 5), round(l_cy / 1075.0, 5)],
    }
    return Image.fromarray(final_rgba, mode="RGBA"), tray_meta


def bandpass(x: np.ndarray, f_lo: float, f_hi: float) -> np.ndarray:
    n = len(x)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    spec = np.fft.rfft(x)
    lo_mask = 1.0 / (1.0 + (f_lo / np.maximum(freqs, 1e-3)) ** 4)
    hi_mask = 1.0 / (1.0 + (freqs / max(f_hi, 1.0)) ** 4)
    return np.fft.irfft(spec * lo_mask * hi_mask, n=n)


def write_wav_and_import(path: Path, left: np.ndarray, right: np.ndarray, loop: bool = False) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    peak = max(float(np.max(np.abs(left))), float(np.max(np.abs(right))), 1e-6)
    target_peak = 0.24 if loop else 0.72
    gain = target_peak / peak
    l16 = np.clip(left * gain * 32767.0, -32767, 32767).astype(np.int16)
    r16 = np.clip(right * gain * 32767.0, -32767, 32767).astype(np.int16)
    interleaved = np.empty(len(l16) * 2, dtype=np.int16)
    interleaved[0::2] = l16
    interleaved[1::2] = r16

    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(interleaved.tobytes())

    rel = path.relative_to(ROOT).as_posix()
    loop_mode = 2 if loop else 0
    imp_path = Path(str(path) + ".import")
    imp_path.write_text(
        f"""[remap]

importer="wav"
type="AudioStreamWAV"

[deps]

source_file="res://{rel}"

[params]

force/8_bit=false
force/mono=false
force/max_rate=false
force/max_rate_hz=44100
edit/trim=false
edit/normalize=false
edit/loop_mode={loop_mode}
edit/loop_begin=0
edit/loop_end=-1
compress/mode=2
""",
        encoding="utf-8",
    )
    peak_db = 20.0 * math.log10(max(float(np.max(np.abs(l16))) / 32767.0, 1e-6))
    print(f"  SFX {path.name:34s} {len(l16)/SR:5.2f}s  peak={peak_db:5.1f} dBFS  loop={loop}  QOA")


def add_brass_bell(
    buf_l: np.ndarray,
    buf_r: np.ndarray,
    t0: float,
    freq: float,
    decay: float,
    amp: float,
    pan: float = 0.0,
) -> None:
    i0 = int(t0 * SR)
    n_rem = len(buf_l) - i0
    if n_rem <= 0:
        return
    tt = np.arange(n_rem, dtype=np.float64) / SR
    sig = (
        1.00 * np.sin(2.0 * math.pi * freq * tt) * np.exp(-tt / decay)
        + 0.42 * np.sin(2.0 * math.pi * freq * 2.012 * tt) * np.exp(-tt / (decay * 0.56))
        + 0.18 * np.sin(2.0 * math.pi * freq * 3.045 * tt) * np.exp(-tt / (decay * 0.30))
        + 0.07 * np.sin(2.0 * math.pi * freq * 4.78 * tt) * np.exp(-tt / (decay * 0.15))
    )
    atk = np.minimum(tt / 0.0045, 1.0)
    sig *= atk * amp
    gl = math.sqrt(0.5 * (1.0 - pan))
    gr = math.sqrt(0.5 * (1.0 + pan))
    buf_l[i0:] += sig * gl
    buf_r[i0:] += sig * gr


def synth_corridor_rug_open(seed: int, pitch_mul: float) -> tuple[np.ndarray, np.ndarray]:
    rng = np.random.default_rng(seed)
    dur = 0.56
    n = int(SR * dur)
    t = np.arange(n, dtype=np.float64) / SR

    n_l = bandpass(rng.standard_normal(n), 240.0, 2100.0)
    n_r = bandpass(rng.standard_normal(n), 240.0, 2100.0)
    env = np.sin(np.clip(t / 0.36, 0.0, 1.0) * math.pi) ** 1.35 * np.exp(-t * 2.2)
    l = n_l * env * 0.48
    r = n_r * env * 0.48

    add_brass_bell(l, r, 0.06, 587.33 * pitch_mul, 0.24, 0.16, -0.25)
    add_brass_bell(l, r, 0.14, 880.00 * pitch_mul, 0.26, 0.14, 0.22)
    add_brass_bell(l, r, 0.22, 1174.66 * pitch_mul, 0.22, 0.10, -0.08)

    fade_out = np.clip((dur - t) / 0.05, 0.0, 1.0)
    return l * fade_out, r * fade_out


def synth_corridor_rug_close(seed: int, pitch_mul: float) -> tuple[np.ndarray, np.ndarray]:
    rng = np.random.default_rng(seed)
    dur = 0.46
    n = int(SR * dur)
    t = np.arange(n, dtype=np.float64) / SR

    n_l = bandpass(rng.standard_normal(n), 180.0, 1450.0)
    n_r = bandpass(rng.standard_normal(n), 180.0, 1450.0)
    env = np.sin(np.clip(t / 0.30, 0.0, 1.0) * math.pi) ** 1.4 * np.exp(-t * 2.8)
    l = n_l * env * 0.46
    r = n_r * env * 0.46

    add_brass_bell(l, r, 0.05, 783.99 * pitch_mul, 0.18, 0.12, 0.20)
    add_brass_bell(l, r, 0.14, 523.25 * pitch_mul, 0.22, 0.14, -0.18)

    fade_out = np.clip((dur - t) / 0.05, 0.0, 1.0)
    return l * fade_out, r * fade_out


def synth_corridor_purchase(seed: int, pitch_mul: float) -> tuple[np.ndarray, np.ndarray]:
    rng = np.random.default_rng(seed)
    dur = 0.68
    n = int(SR * dur)
    t = np.arange(n, dtype=np.float64) / SR

    snap_l = bandpass(rng.standard_normal(n), 750.0, 4200.0) * np.exp(-t * 42.0) * 0.34
    snap_r = bandpass(rng.standard_normal(n), 750.0, 4200.0) * np.exp(-t * 42.0) * 0.34
    thump = np.sin(2.0 * math.pi * 165.0 * t * np.exp(-t * 8.0)) * np.exp(-t * 26.0) * 0.26
    l = snap_l + thump
    r = snap_r + thump

    add_brass_bell(l, r, 0.015, 739.99 * pitch_mul, 0.34, 0.26, -0.18)
    add_brass_bell(l, r, 0.065, 1108.73 * pitch_mul, 0.32, 0.22, 0.24)
    add_brass_bell(l, r, 0.130, 1479.98 * pitch_mul, 0.30, 0.18, -0.10)
    add_brass_bell(l, r, 0.195, 2217.46 * pitch_mul, 0.24, 0.11, 0.14)

    fade_out = np.clip((dur - t) / 0.06, 0.0, 1.0)
    return l * fade_out, r * fade_out


def synth_corridor_ambience() -> tuple[np.ndarray, np.ndarray]:
    rng = np.random.default_rng(20261215)
    dur = 10.0
    n = int(SR * dur)
    t = np.arange(n, dtype=np.float64) / SR

    def periodic_band_noise(f_lo: float, f_hi: float) -> np.ndarray:
        freqs = np.fft.rfftfreq(n, 1.0 / SR)
        mag = np.where(freqs > 0, 1.0 / np.maximum(freqs, 1.0) ** 0.55, 0.0)
        lo_m = 1.0 / (1.0 + (f_lo / np.maximum(freqs, 1e-3)) ** 4)
        hi_m = 1.0 / (1.0 + (freqs / max(f_hi, 1.0)) ** 4)
        phases = rng.uniform(0.0, 2.0 * math.pi, len(freqs))
        spec = mag * lo_m * hi_m * np.exp(1j * phases)
        spec[0] = 0.0
        sig = np.fft.irfft(spec, n=n)
        return sig / max(float(np.std(sig)), 1e-6)

    swell_l = 0.68 + 0.22 * np.sin(2.0 * math.pi * 0.2 * t + 0.4) + 0.10 * np.sin(2.0 * math.pi * 0.3 * t + 1.9)
    swell_r = 0.68 + 0.22 * np.sin(2.0 * math.pi * 0.2 * t + 1.5) + 0.10 * np.sin(2.0 * math.pi * 0.3 * t + 0.2)

    low_wind_l = periodic_band_noise(85.0, 340.0) * swell_l * 0.18
    low_wind_r = periodic_band_noise(85.0, 340.0) * swell_r * 0.18
    airy_wind_l = periodic_band_noise(360.0, 1350.0) * (0.55 + 0.45 * swell_l) * 0.085
    airy_wind_r = periodic_band_noise(360.0, 1350.0) * (0.55 + 0.45 * swell_r) * 0.085
    velvet_l = periodic_band_noise(160.0, 620.0) * (0.5 + 0.5 * np.sin(2.0 * math.pi * 0.4 * t + 2.1)) * 0.045
    velvet_r = periodic_band_noise(160.0, 620.0) * (0.5 + 0.5 * np.sin(2.0 * math.pi * 0.4 * t + 2.7)) * 0.045

    l = low_wind_l + airy_wind_l + velvet_l
    r = low_wind_r + airy_wind_r + velvet_r

    chime_events = [
        (1.15, 783.99, 1.35, 0.036, 0.35),
        (1.52, 1046.50, 1.15, 0.028, 0.52),
        (4.30, 880.00, 1.40, 0.032, 0.42),
        (4.85, 1174.66, 1.10, 0.022, 0.58),
        (7.65, 659.25, 1.45, 0.034, 0.32),
        (8.18, 987.77, 1.20, 0.025, 0.48),
    ]
    for t0, freq, decay, amp, pan in chime_events:
        tmp_l = np.zeros(n, dtype=np.float64)
        tmp_r = np.zeros(n, dtype=np.float64)
        add_brass_bell(tmp_l, tmp_r, 0.0, freq, decay, amp, pan)
        shift = int(t0 * SR)
        l += np.roll(tmp_l, shift)
        r += np.roll(tmp_r, shift)

    return l, r


def build_all_sfx() -> None:
    print("Synthesizing 7 bespoke Corridor Sky-Bridge QOA SFX...")
    l1, r1 = synth_corridor_rug_open(101, 1.00)
    write_wav_and_import(SFX_DIR / "corridor_shop_rug_open-01.wav", l1, r1, loop=False)
    l2, r2 = synth_corridor_rug_open(102, 1.045)
    write_wav_and_import(SFX_DIR / "corridor_shop_rug_open-02.wav", l2, r2, loop=False)

    l3, r3 = synth_corridor_rug_close(201, 1.00)
    write_wav_and_import(SFX_DIR / "corridor_shop_rug_close-01.wav", l3, r3, loop=False)
    l4, r4 = synth_corridor_rug_close(202, 0.96)
    write_wav_and_import(SFX_DIR / "corridor_shop_rug_close-02.wav", l4, r4, loop=False)

    l5, r5 = synth_corridor_purchase(301, 1.00)
    write_wav_and_import(SFX_DIR / "corridor_shop_purchase-01.wav", l5, r5, loop=False)
    l6, r6 = synth_corridor_purchase(302, 1.055)
    write_wav_and_import(SFX_DIR / "corridor_shop_purchase-02.wav", l6, r6, loop=False)

    la, ra = synth_corridor_ambience()
    write_wav_and_import(SFX_DIR / "corridor_shop_ambience.wav", la, ra, loop=True)


def save_audit_sheet(core_room: Image.Image, mask_full: Image.Image, rug_rgba: Image.Image) -> None:
    SCRATCH_DIR.mkdir(parents=True, exist_ok=True)
    mask_core = mask_full.crop((PAD_X, PAD_TOP, PAD_X + 1920, PAD_TOP + 1080))

    r_arr = np.array(core_room, dtype=np.float32)
    m_arr = np.array(mask_core, dtype=np.float32) / 255.0
    ov = r_arr.copy()
    ov = ov * (1.0 - m_arr[:, :, 0:1] * 0.42) + np.array([40.0, 210.0, 255.0]) * (m_arr[:, :, 0:1] * 0.42)
    ov = ov * (1.0 - m_arr[:, :, 1:2] * 0.42) + np.array([70.0, 255.0, 120.0]) * (m_arr[:, :, 1:2] * 0.42)
    ov = ov * (1.0 - m_arr[:, :, 2:3] * 0.65) + np.array([255.0, 60.0, 220.0]) * (m_arr[:, :, 2:3] * 0.65)
    ov_img = Image.fromarray(np.clip(ov, 0, 255).astype(np.uint8), mode="RGB")

    # Draw exact verified v0.115.0 4P / Merchant / Proceed anchors onto top-left preview panel
    room_guides = core_room.copy()
    dg = ImageDraw.Draw(room_guides)
    for i, (px, py) in enumerate([(564, 766), (289, 766), (424, 716), (149, 716)]):
        col = (255, 90, 80) if i == 0 else (255, 170, 70)
        dg.ellipse((px - 14, py - 14, px + 14, py + 14), outline=col, width=4)
    dg.rectangle((1210, 478, 1458, 792), outline=(60, 240, 255), width=4)
    dg.line((1334, 100, 1334, 860), fill=(60, 240, 255), width=2)
    dg.rectangle((1583, 764, 1583 + 269, 764 + 108), outline=(90, 245, 110), width=4)

    tray_bg = Image.new("RGB", (1920, 1080), (16, 18, 30))
    tray_bg.paste(rug_rgba, (0, 2), rug_rgba)

    pw, ph = 960, 540
    sheet = Image.new("RGB", (pw * 2, ph * 2), (10, 12, 18))
    sheet.paste(room_guides.resize((pw, ph), Image.Resampling.LANCZOS), (0, 0))
    sheet.paste(mask_core.resize((pw, ph), Image.Resampling.LANCZOS), (pw, 0))
    sheet.paste(ov_img.resize((pw, ph), Image.Resampling.LANCZOS), (0, ph))
    sheet.paste(tray_bg.resize((pw, ph), Image.Resampling.LANCZOS), (pw, ph))
    sheet.save(SCRATCH_DIR / "corridor_assets_audit.png", optimize=True)
    ov_img.crop((680, 60, 1860, 660)).save(SCRATCH_DIR / "corridor_mask_canopy_zoom.png", optimize=True)


def main() -> None:
    archive_raw_assets()
    OUT_DIR.mkdir(parents=True, exist_ok=True)

    raw_room = Image.open(SRC_DIR / "raw_corridor_viaduct_room.jpg").convert("RGB")
    core_room, fit_meta = fit_room_core_1920x1080(raw_room)
    full_room = extend_16x9_to_2560x1200(core_room)
    full_room.save(OUT_DIR / "corridor_shop_room_bg.png", optimize=True)

    mask_full, room_meta = build_sky_and_canopy_mask(core_room, fit_meta)
    mask_full.save(OUT_DIR / "corridor_shop_sky_mask.png", optimize=True)

    if "--room-only" in __import__("sys").argv and (OUT_DIR / "corridor_shop_rug.png").exists():
        rug_rgba = Image.open(OUT_DIR / "corridor_shop_rug.png").convert("RGBA")
        layout_path = SRC_DIR / "corridor_shop_layout.json"
        prev = json.loads(layout_path.read_text(encoding="utf-8")) if layout_path.exists() else {}
        tray_meta = prev.get("tray", {"size": [1920, 1075], "green_leaks": 0})
    else:
        raw_tray = Image.open(SRC_DIR / "raw_corridor_curio_tray.jpg").convert("RGB")
        rug_rgba, tray_meta = extract_curio_shop_rug(raw_tray)
        rug_rgba.save(OUT_DIR / "corridor_shop_rug.png", optimize=True)

    layout = {"room": room_meta, "tray": tray_meta}
    (SRC_DIR / "corridor_shop_layout.json").write_text(json.dumps(layout, indent=2), encoding="utf-8")

    save_audit_sheet(core_room, mask_full, rug_rgba)
    if "--skip-sfx" not in __import__("sys").argv and "--room-only" not in __import__("sys").argv:
        build_all_sfx()

    print("\nCorridor Sky-Bridge Merchant Assets built successfully:")
    print(json.dumps(layout, indent=2))
    assert tray_meta["green_leaks"] == 0, f"Expected 0 green leaks, got {tray_meta['green_leaks']}"


if __name__ == "__main__":
    main()
