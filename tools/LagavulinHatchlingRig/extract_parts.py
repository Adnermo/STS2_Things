"""Surgical Part Extraction, Full Missing-Texture Reconstruction, Seamless Lineless Gouache Limb Extensions,
Spotless Pitch-Black Shell Cavity & Underside Restoration for V4.5 ThingsLagavulinHatchling (乐加维林幼体).

All coordinates are pixel-exact measurements on `lagavulin_hatchling_v4_lobed_rgba.png` (1304x1304 RGBA).
Fixes EVERY missing texture exposed during extreme animation poses:
  1. `shell_dome` underside: reconstructs the complete rear-right brood-lobe belly curve occluded by `leg_rr`.
  2. `shell_cave_back` left & bottom lip: reconstructs spotless continuous rim occluded by `claw_l` & `claw_r` + zero stray specks.
  3. `claw_l_arm` & `claw_r_arm`: seamless elongated 3-tone orange-to-mahogany upper arms (+90px deep inside hollow) — never detach on lunge!
  4. `claw_l_jaw` & `claw_r_jaw`: strips stray cut-fin sliver + adds full rounded gouache condyle hinge overlap — zero gap at ±45° snap!
  5. `leg_fl_u`, `leg_ml_u`, `leg_mr_u`, `leg_rr_u`, `leg_rf_u`: strips shell-rim smudges/scars + adds seamless long inner femurs tucked
     deep inside the shell belly + full plump rounded gouache knee sockets on BOTH upper and lower leg segments!
"""
from __future__ import annotations

import json
import math
from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
PARTS = HERE / 'parts'
PARTS.mkdir(parents=True, exist_ok=True)

SRC = ROOT / 'source_assets' / 'monsters' / 'lagavulin_hatchling' / 'lagavulin_hatchling_v4_lobed_rgba.png'
PREVIEW_LOCAL = HERE / 'scratch' / 'lagavulin_hatchling_parts_preview.png'
PREVIEW_LOCAL.parent.mkdir(parents=True, exist_ok=True)

# ------------------------------------------------------------------ Exact V4 Master Landmarks (1304x1304)
ORIGIN = (680.0, 966.0)
BODY_ROOT = (680.0, 620.0)
SHELL_ROOT = (680.0, 560.0)

# Left / upper guard claw emerging out of the pitch-black hollow opening
CLAW_L_SH = (472.0, 650.0)
CLAW_L_WRIST = (388.0, 672.0)
CLAW_L_JAW_PIVOT = (304.0, 742.0)

# Right / lower inner claw emerging out of the pitch-black hollow opening
CLAW_R_SH = (616.0, 706.0)
CLAW_R_WRIST = (566.0, 744.0)
CLAW_R_JAW_PIVOT = (472.0, 778.0)

CLAW_SMEAR_PIVOT = (290.0, 760.0)
SIPHON_MIST_PIVOT = (520.0, 678.0)

# 5 Articulated 2-segment lineless pumpkin-orange tubular walking legs
LEG_FL_HIP = (524.0, 778.0)
LEG_FL_KNEE = (508.0, 854.0)
LEG_FL_TIP = (514.0, 934.0)

LEG_ML_HIP = (644.0, 784.0)
LEG_ML_KNEE = (645.0, 854.0)
LEG_ML_TIP = (655.0, 922.0)

LEG_MR_HIP = (734.0, 744.0)
LEG_MR_KNEE = (728.0, 850.0)
LEG_MR_TIP = (727.0, 974.0)

LEG_RR_HIP = (792.0, 778.0)
LEG_RR_KNEE = (874.0, 706.0)
LEG_RR_TIP = (898.0, 958.0)

LEG_RF_HIP = (854.0, 772.0)
LEG_RF_KNEE = (974.0, 746.0)
LEG_RF_TIP = (1054.0, 924.0)


def poly_mask(shape: tuple[int, int], pts: list[tuple[float, float]]) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    cv2.fillPoly(m, [np.array(pts, dtype=np.int32)], 255)
    return m


def dilate_mask(mask_u8: np.ndarray, px: int) -> np.ndarray:
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * px + 1, 2 * px + 1))
    return cv2.dilate(mask_u8, k)


def erode_mask(mask_u8: np.ndarray, px: int) -> np.ndarray:
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * px + 1, 2 * px + 1))
    return cv2.erode(mask_u8, k)


def feather_cut(src_rgba: np.ndarray, mask_u8: np.ndarray, feather_px: float = 0.65) -> np.ndarray:
    out = src_rgba.copy()
    if feather_px > 0:
        mf = cv2.GaussianBlur(mask_u8.astype(np.float32) / 255.0, (0, 0), feather_px)
    else:
        mf = mask_u8.astype(np.float32) / 255.0
    out[..., 3] = np.clip(out[..., 3].astype(np.float32) * mf, 0, 255).astype(np.uint8)
    return out


def keep_largest_or_near(rgba: np.ndarray, anchor: tuple[float, float], min_area: int = 80) -> np.ndarray:
    alpha = (rgba[..., 3] > 24).astype(np.uint8)
    num, labels, stats, centroids = cv2.connectedComponentsWithStats(alpha, connectivity=8)
    if num <= 2:
        return rgba
    keep = np.zeros_like(alpha, dtype=bool)
    ax, ay = anchor
    best_i = -1
    best_score = -1e9
    for i in range(1, num):
        area = int(stats[i, cv2.CC_STAT_AREA])
        if area < min_area:
            continue
        cx, cy = centroids[i]
        dist = math.hypot(cx - ax, cy - ay)
        score = area - dist * 16.0
        if score > best_score:
            best_score = score
            best_i = i
    if best_i > 0:
        keep |= (labels == best_i)
    out = rgba.copy()
    out[~keep, 3] = 0
    return out


def save_cropped(name: str, rgba: np.ndarray, meta: dict, pad: int = 8) -> None:
    ys, xs = np.where(rgba[..., 3] > 6)
    if len(xs) == 0:
        raise RuntimeError(f'Part {name} is empty!')
    h, w = rgba.shape[:2]
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(w, int(xs.max()) + 1 + pad)
    y1 = min(h, int(ys.max()) + 1 + pad)
    crop = rgba[y0:y1, x0:x1]
    Image.fromarray(crop, 'RGBA').save(PARTS / f'{name}.png')
    meta[name] = {'x': x0, 'y': y0, 'w': x1 - x0, 'h': y1 - y0}
    print(f'  part {name:18s}: box=({x0:4d},{y0:4d}) size={x1 - x0:4d}x{y1 - y0:4d}')


def alpha_over(dst: np.ndarray, src: np.ndarray) -> np.ndarray:
    """Composite `src` OVER `dst` (standard Porter-Duff source-over)."""
    sa = src[..., 3:4].astype(np.float32) / 255.0
    da = dst[..., 3:4].astype(np.float32) / 255.0
    out_a = sa + da * (1.0 - sa)
    out_rgb = (
        src[..., :3].astype(np.float32) * sa + dst[..., :3].astype(np.float32) * da * (1.0 - sa)
    ) / np.maximum(out_a, 1e-6)
    out = np.zeros_like(dst)
    out[..., :3] = np.clip(np.round(out_rgb), 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(np.round(out_a[..., 0] * 255.0), 0, 255).astype(np.uint8)
    return out


def _draw_gouache_socket(
    canvas: np.ndarray,
    cx: float,
    cy: float,
    r: float,
    dark_col=(148, 64, 20),
    mid_col=(214, 108, 34),
    hi_col=(244, 152, 66),
    over: bool = False,
) -> np.ndarray:
    """Smooth anti-aliased 3-tone lineless pumpkin-orange gouache ball-joint condyle (ZERO black outline!)."""
    H, W = canvas.shape[:2]
    im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(*dark_col, 255))
    r1 = max(2.0, r * 0.85)
    d.ellipse([cx - r1 - r * 0.08, cy - r1 - r * 0.08, cx + r1 - r * 0.08, cy + r1 - r * 0.08], fill=(*mid_col, 255))
    r2 = max(2.0, r * 0.48)
    d.ellipse([cx - r2 - r * 0.16, cy - r2 - r * 0.18, cx + r2 - r * 0.16, cy + r2 - r * 0.18], fill=(*hi_col, 255))
    arr = np.array(im, dtype=np.uint8)
    arr[..., 3] = np.clip(cv2.GaussianBlur(arr[..., 3].astype(np.float32), (0, 0), 0.7), 0, 255).astype(np.uint8)
    return alpha_over(canvas, arr) if over else alpha_over(arr, canvas)


def _draw_gouache_tube(
    canvas: np.ndarray,
    p0: tuple[float, float],
    p1: tuple[float, float],
    r0: float,
    r1: float,
    col0_mid=(118, 48, 16),
    col1_mid=(218, 110, 34),
    col0_hi=(148, 66, 24),
    col1_hi=(246, 154, 68),
    col0_dk=(78, 30, 11),
    col1_dk=(156, 68, 22),
    hi_dir: tuple[float, float] = (-0.65, -0.75),
    over: bool = False,
) -> np.ndarray:
    """Render a smoothly tapered, cylindrically shaded 3-tone lineless matte gouache chitin tube from p0 -> p1!
    Matches Mega Crit's exact lineless LagavulinMatriarch limb brushwork with ZERO step seams!"""
    H, W = canvas.shape[:2]
    x0, y0 = p0
    x1, y1 = p1
    rmax = max(r0, r1) + 6.0
    bx0 = max(0, int(math.floor(min(x0, x1) - rmax)))
    bx1 = min(W, int(math.ceil(max(x0, x1) + rmax)))
    by0 = max(0, int(math.floor(min(y0, y1) - rmax)))
    by1 = min(H, int(math.ceil(max(y0, y1) + rmax)))

    yy, xx = np.mgrid[by0:by1, bx0:bx1].astype(np.float32)
    vx, vy = x1 - x0, y1 - y0
    L2 = max(vx * vx + vy * vy, 1e-4)
    L = math.sqrt(L2)
    t = np.clip(((xx - x0) * vx + (yy - y0) * vy) / L2, 0.0, 1.0)
    px = x0 + t * vx
    py = y0 + t * vy
    dx = xx - px
    dy = yy - py
    dist = np.hypot(dx, dy)
    rad = r0 * (1.0 - t) + r1 * t

    # Smooth anti-aliased edge alpha (~1.2 px softness)
    alpha = np.clip((rad - dist) / 1.4 + 0.5, 0.0, 1.0)

    # Cylindrical normal component along light direction (hi_dir)
    hlen = max(math.hypot(hi_dir[0], hi_dir[1]), 1e-4)
    hx, hy = hi_dir[0] / hlen, hi_dir[1] / hlen
    ndotl = np.clip((dx * hx + dy * hy) / np.maximum(rad, 1.0), -1.0, 1.0)

    # Smooth 3-band gouache quantization (soft-stepped matte gouache feel!)
    hi_w = np.clip((ndotl - 0.18) / 0.45, 0.0, 1.0)
    dk_w = np.clip((-ndotl - 0.22) / 0.48, 0.0, 1.0)
    mid_w = np.clip(1.0 - hi_w - dk_w, 0.0, 1.0)

    patch = np.zeros((H, W, 4), dtype=np.uint8)
    for ch in range(3):
        c_mid = col0_mid[ch] * (1.0 - t) + col1_mid[ch] * t
        c_hi = col0_hi[ch] * (1.0 - t) + col1_hi[ch] * t
        c_dk = col0_dk[ch] * (1.0 - t) + col1_dk[ch] * t
        col = c_mid * mid_w + c_hi * hi_w + c_dk * dk_w
        patch[by0:by1, bx0:bx1, ch] = np.clip(np.round(col), 0, 255).astype(np.uint8)
    patch[by0:by1, bx0:bx1, 3] = np.clip(np.round(alpha * 255.0), 0, 255).astype(np.uint8)
    return alpha_over(canvas, patch) if over else alpha_over(patch, canvas)


def make_ground_shadow(W: int, H: int) -> np.ndarray:
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy, rx, ry = 695.0, 956.0, 325.0, 32.0
    d2 = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
    a = np.exp(-2.15 * d2) * 145.0
    a = np.where(d2 < 1.95, a, 0.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = 14
    out[..., 1] = 20
    out[..., 2] = 22
    out[..., 3] = np.clip(np.round(a), 0, 255).astype(np.uint8)
    return out


def make_shell_amber_glow(shell_rgba: np.ndarray) -> np.ndarray:
    """Organic molten amber inter-lobe suture glow tracing the REAL golden-amber seams between the 4 calcified
    brood-lobes during T3 `molting_idle_loop` (echoing STS2 `LagavulinMatriarch` glowing shell veins!)."""
    H, W = shell_rgba.shape[:2]
    a = shell_rgba[..., 3]
    explicit = np.zeros((H, W), dtype=np.uint8)

    veins = [
        [(504, 560), (512, 526), (524, 492), (554, 464), (596, 444), (634, 418), (642, 398)],
        [(634, 418), (668, 412), (710, 418), (754, 438), (798, 468), (836, 476), (866, 470)],
        [(844, 478), (832, 514), (832, 558), (838, 600)],
        [(504, 560), (478, 566), (448, 580)],
        [(626, 414), (610, 396)],
    ]
    for idx_v, line in enumerate(veins):
        thick = 5 if idx_v in (0, 1) else (4 if idx_v == 2 else 2)
        cv2.polylines(explicit, [np.array(line, dtype=np.int32)], False, 255, thick, cv2.LINE_AA)

    valid = (a > 120).astype(np.uint8) * 255
    combined = cv2.bitwise_and(explicit, valid)
    core = cv2.GaussianBlur(combined.astype(np.float32) / 255.0, (0, 0), 2.4)
    aura = cv2.GaussianBlur(combined.astype(np.float32) / 255.0, (0, 0), 14.0)
    core = np.clip(core * 2.2, 0.0, 1.0)
    aura = np.clip(aura * 1.50, 0.0, 1.0)

    shell_soft = cv2.GaussianBlur((a > 40).astype(np.float32), (0, 0), 3.0)
    intensity = np.clip(np.maximum(core, aura * 0.72) * shell_soft, 0.0, 1.0)

    out = np.zeros((H, W, 4), dtype=np.uint8)
    t = np.clip(core / np.maximum(intensity, 1e-4), 0.0, 1.0)
    out[..., 0] = np.clip(np.round(238 + 17 * t), 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(np.round(132 + 94 * t), 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(np.round(28 + 72 * t), 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(np.round(intensity * 240.0), 0, 255).astype(np.uint8)
    return out


def make_claw_smear(W: int, H: int) -> np.ndarray:
    """Branch-cut-free lineless gouache slash crescent sweeping left around CLAW_SMEAR_PIVOT."""
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy = CLAW_SMEAR_PIVOT[0] + 62.0, CLAW_SMEAR_PIVOT[1] + 5.0
    dx = xx - cx
    dy = yy - cy
    r = np.hypot(dx, dy)
    ang = np.degrees(np.arctan2(dy, -dx))
    in_arc = np.exp(-((ang - 4.0) / 48.0) ** 2)
    r_target = 132.0 - 0.004 * (ang ** 2)
    width = 24.0 * np.maximum(in_arc, 0.14)
    ring = np.exp(-((r - r_target) / width) ** 2) * in_arc
    lead = np.exp(-((r - (r_target + 11.0)) / 9.0) ** 2) * in_arc
    alpha = np.clip(ring * 0.85 + lead * 0.60, 0.0, 1.0)
    alpha = np.where(alpha > 0.03, alpha, 0.0)

    out = np.zeros((H, W, 4), dtype=np.uint8)
    t = np.clip(lead / np.maximum(alpha, 1e-4), 0.0, 1.0)
    out[..., 0] = np.clip(np.round(234 + 21 * t), 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(np.round(132 + 98 * t), 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(np.round(48 + 128 * t), 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(np.round(alpha * 232.0), 0, 255).astype(np.uint8)
    return out


def make_siphon_mist(W: int, H: int) -> np.ndarray:
    """Sickly sea-teal & violet siphon swirl echoing LagavulinMatriarch's teal veins for DROWSY_PINCH."""
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy = SIPHON_MIST_PIVOT
    dx = (xx - cx) / 140.0
    dy = (yy - cy) / 96.0
    r = np.hypot(dx, dy)
    ang = np.arctan2(dy, dx)
    swirl = 0.5 + 0.5 * np.cos(2.0 * ang + 5.2 * r)
    env = np.exp(-((r - 0.52) / 0.42) ** 2) * np.exp(-0.55 * r * r)
    alpha = np.clip(env * (0.35 + 0.65 * swirl), 0.0, 1.0)
    alpha = np.where(alpha > 0.04, alpha, 0.0)

    out = np.zeros((H, W, 4), dtype=np.uint8)
    t = swirl
    out[..., 0] = np.clip(np.round(48 + 94 * (1.0 - t)), 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(np.round(182 * t + 76 * (1.0 - t)), 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(np.round(146 * t + 168 * (1.0 - t)), 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(np.round(alpha * 208.0), 0, 255).astype(np.uint8)
    return out


def main() -> None:
    src = np.array(Image.open(SRC).convert('RGBA'), dtype=np.uint8)
    H, W = src.shape[:2]
    assert (W, H) == (1304, 1304), f'Unexpected master size: {W}x{H}'
    meta: dict[str, dict] = {}

    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)

    # Identify bright pumpkin-orange chitin ONLY below y=612 so ZERO golden-amber shell sutures (y<605) are touched!
    r_ch = src[..., 0].astype(np.float32)
    g_ch = src[..., 1].astype(np.float32)
    b_ch = src[..., 2].astype(np.float32)
    a_ch = src[..., 3]
    is_orange_u8 = (
        (yy > 612.0) & (a_ch > 40) & ((r_ch - b_ch) > 46.0) & (r_ch > 90.0) & (g_ch < 178.0) & (b_ch < 105.0)
    ).astype(np.uint8) * 255
    # Stricter pure-orange chitin mask (excludes neutral grey-green shell rim slivers!)
    pure_orange_u8 = (
        (yy > 612.0) & (a_ch > 48) & ((r_ch - b_ch) > 54.0) & ((r_ch - g_ch) > 18.0) & (r_ch > 98.0) & (b_ch < 102.0)
    ).astype(np.uint8) * 255
    orange_zone_u8 = dilate_mask(pure_orange_u8, 2)

    # -------------------------------------------------------------- 1. Shell Cavity Back (Spotless 360° Rim + Pitch-Black Hollow!)
    # Smooth, continuous outer hull for the cavity & lower pale lip — zero stray left whiskers!
    mouth_outer_poly = [
        (386, 620), (426, 584), (486, 558), (546, 588), (618, 636),
        (690, 694), (728, 732), (722, 752), (668, 778), (576, 792),
        (488, 770), (434, 724), (404, 672), (386, 634),
    ]
    mouth_m = poly_mask((H, W), mouth_outer_poly)

    inner_void_poly = [
        (402, 622), (436, 592), (486, 570), (538, 596), (602, 642),
        (666, 698), (682, 724), (636, 758), (562, 770), (496, 752),
        (448, 714), (418, 666),
    ]
    inner_void_m = poly_mask((H, W), inner_void_poly)

    # Start with a clean synthesized gouache shell-rim base inside `mouth_m` so ANY missing notch on left or bottom
    # is 100% seamlessly filled with matching shaded greenish-ivory rim + pitch-black hollow!
    rim_base = np.zeros((H, W, 4), dtype=np.uint8)
    # Soft directional gouache shading across the lower shell rim (brighter pale sage near front-bottom, cooler grey-olive near left/rear)
    t_x = np.clip((xx - 390.0) / 340.0, 0.0, 1.0)
    t_y = np.clip((yy - 620.0) / 170.0, 0.0, 1.0)
    rim_r = 124.0 + 30.0 * t_y + 10.0 * t_x
    rim_g = 132.0 + 28.0 * t_y + 10.0 * t_x
    rim_b = 116.0 + 22.0 * t_y + 6.0 * t_x
    rim_base[..., 0] = np.clip(np.round(rim_r), 0, 255).astype(np.uint8)
    rim_base[..., 1] = np.clip(np.round(rim_g), 0, 255).astype(np.uint8)
    rim_base[..., 2] = np.clip(np.round(rim_b), 0, 255).astype(np.uint8)
    rim_base[..., 3] = np.clip(cv2.GaussianBlur(mouth_m.astype(np.float32), (0, 0), 1.0), 0, 255).astype(np.uint8)

    # Paint deep velvet pitch-black hollow gradient inside `inner_void_m` on `rim_base`
    d_cav = np.hypot((xx - 548.0) / 150.0, (yy - 674.0) / 115.0)
    cav_luma = np.clip(13.0 + 16.0 * np.clip(d_cav, 0.0, 1.0), 12.0, 30.0)
    void_f = cv2.GaussianBlur(inner_void_m.astype(np.float32) / 255.0, (0, 0), 2.2)
    for ch, off in ((0, 0.0), (1, 1.5), (2, 2.5)):
        rim_base[..., ch] = np.clip(
            np.round(rim_base[..., ch].astype(np.float32) * (1.0 - void_f) + (cav_luma + off) * void_f),
            0, 255,
        ).astype(np.uint8)

    # Composite the ORIGINAL spotless non-orange painted pixels (dark burnt-brown inner ribs + real painted bottom rim!)
    # OVER `rim_base`, cleanly masking out ALL orange/brown claw-root pixels & stray claw shadows!
    thorax_keep = poly_mask((H, W), [(448, 586), (562, 606), (546, 686), (474, 692), (442, 646)])
    is_brown_claw = (
        (yy > 620.0) & (a_ch > 32) & ((r_ch - b_ch) > 13.0) & (r_ch > 40.0) & (b_ch < 112.0)
    ).astype(np.uint8) * 255
    claw_occl_zone = cv2.bitwise_or(
        poly_mask((H, W), [(382, 622), (498, 626), (498, 692), (382, 698)]),
        poly_mask((H, W), [(458, 682), (666, 676), (670, 796), (458, 796)]),
    )
    bad_claw_px = cv2.bitwise_or(
        dilate_mask(is_orange_u8, 6),
        cv2.bitwise_and(dilate_mask(is_brown_claw, 7), cv2.bitwise_or(claw_occl_zone, cv2.bitwise_not(thorax_keep))),
    )
    clean_orig_m = cv2.bitwise_and(mouth_m, cv2.bitwise_not(bad_claw_px))
    clean_orig = feather_cut(src, clean_orig_m, 1.4)
    shell_cave_back = alpha_over(rim_base, clean_orig)
    # Clip strictly to smooth `mouth_m` silhouette (zero ragged specks outside!)
    shell_cave_back = feather_cut(shell_cave_back, mouth_m, 0.8)

    # -------------------------------------------------------------- 2. Shell Dome (Complete 4-Lobe Carapace + Restored Underside Belly!)
    shell_outer_poly = [
        (344, 624), (366, 550), (404, 466), (484, 404), (584, 378),
        (658, 344), (766, 344), (866, 386), (924, 466), (986, 514),
        (1012, 600), (988, 684), (928, 734), (850, 744), (766, 738),
        (686, 734), (620, 686), (558, 624), (492, 574), (416, 608), (376, 636),
    ]
    shell_outer_m = poly_mask((H, W), shell_outer_poly)
    shell_dome_m = cv2.bitwise_and(shell_outer_m, cv2.bitwise_not(inner_void_m))
    lower_lip_behind_claws = poly_mask((H, W), [(386, 636), (446, 728), (620, 756), (692, 744), (692, 804), (436, 804), (382, 718)])
    shell_dome_m = cv2.bitwise_and(shell_dome_m, cv2.bitwise_not(lower_lip_behind_claws))
    shell_dome_m = cv2.bitwise_and(shell_dome_m, cv2.bitwise_not(dilate_mask(is_orange_u8, 2)))
    shell_dome_raw = feather_cut(src, shell_dome_m, 0.65)
    shell_dome_raw = keep_largest_or_near(shell_dome_raw, (690, 520), min_area=3000)

    # RECONSTRUCT the missing underside curve of the rear-right brood lobe & lower belly occluded by `leg_rr` / `leg_mr`!
    # Placed BEHIND `shell_dome_raw` via `alpha_over(belly_patch, shell_dome_raw)` so original painting is 100% untouched!
    belly_poly = [
        (718, 688), (796, 668), (944, 650), (976, 678), (944, 718),
        (884, 738), (812, 742), (746, 734), (704, 722),
    ]
    belly_m = poly_mask((H, W), belly_poly)
    belly_patch = np.zeros((H, W, 4), dtype=np.uint8)
    # Match exact shaded olive-sage underside tones of the rear-right brood lobe (#949A86 upper -> #6C7362 bottom shadow)
    ty_b = np.clip((yy - 664.0) / 78.0, 0.0, 1.0)
    tx_b = np.clip((xx - 720.0) / 240.0, 0.0, 1.0)
    # Subtle soft highlight on the rounded far-right brood lobe vs darker crevice under the lobe seam (~x=815)
    lobe_bump = np.exp(-((xx - 905.0) / 70.0) ** 2) * (1.0 - 0.55 * ty_b)
    seam_dip = np.exp(-((xx - 806.0) / 28.0) ** 2) * 14.0
    br_r = 152.0 - 44.0 * ty_b + 16.0 * lobe_bump - seam_dip - 8.0 * (1.0 - tx_b)
    br_g = 156.0 - 42.0 * ty_b + 16.0 * lobe_bump - seam_dip - 4.0 * (1.0 - tx_b)
    br_b = 136.0 - 38.0 * ty_b + 12.0 * lobe_bump - seam_dip + 4.0 * (1.0 - tx_b)
    belly_patch[..., 0] = np.clip(np.round(br_r), 0, 255).astype(np.uint8)
    belly_patch[..., 1] = np.clip(np.round(br_g), 0, 255).astype(np.uint8)
    belly_patch[..., 2] = np.clip(np.round(br_b), 0, 255).astype(np.uint8)
    belly_patch[..., 3] = np.clip(cv2.GaussianBlur(belly_m.astype(np.float32), (0, 0), 1.1), 0, 255).astype(np.uint8)
    shell_dome = alpha_over(belly_patch, shell_dome_raw)

    # Exclusion mask for walking legs below shell
    shell_all_m = dilate_mask(cv2.bitwise_or(shell_dome_m, cv2.bitwise_and(mouth_m, cv2.bitwise_not(inner_void_m))), 2)

    def cut_orange_part(poly_pts: list[tuple[float, float]], anchor: tuple[float, float], min_area: int = 80, excl_shell: bool = True) -> np.ndarray:
        m = poly_mask((H, W), poly_pts)
        if excl_shell:
            m = cv2.bitwise_and(m, cv2.bitwise_not(shell_all_m))
        m = cv2.bitwise_and(m, orange_zone_u8)
        return keep_largest_or_near(feather_cut(src, m, 0.55), anchor, min_area=min_area)

    # -------------------------------------------------------------- 3. Left / Upper Guard Claw (Seamless Long Arm + Full Jaw Hinge!)
    claw_l_arm = cut_orange_part(
        [(364, 650), (476, 634), (478, 678), (402, 712), (362, 696)],
        (422, 668),
        excl_shell=False,
    )
    # Seamless elongated 3-tone gouache upper arm reaching +95px DEEP inside pitch-black hollow (fades organically into cavity shadow!)
    claw_l_arm = _draw_gouache_tube(
        claw_l_arm,
        (556.0, 636.0), (424.0, 668.0),
        19.0, 23.0,
        col0_mid=(32, 16, 10), col1_mid=(198, 94, 30),
        col0_hi=(48, 24, 14),  col1_hi=(232, 136, 56),
        col0_dk=(18, 10, 8),   col1_dk=(134, 56, 18),
        hi_dir=(-0.30, -0.95),
    )
    claw_l_arm = _draw_gouache_socket(claw_l_arm, CLAW_L_WRIST[0], CLAW_L_WRIST[1], 21.0)

    claw_l_upper_m = poly_mask(
        (H, W),
        [(208, 834), (214, 756), (266, 690), (350, 652), (406, 656), (408, 706), (344, 762), (314, 754), (288, 744), (242, 796), (222, 836)],
    )
    claw_l_upper = keep_largest_or_near(feather_cut(src, cv2.bitwise_and(claw_l_upper_m, orange_zone_u8), 0.60), (308, 714))
    claw_l_upper = _draw_gouache_socket(claw_l_upper, CLAW_L_WRIST[0], CLAW_L_WRIST[1], 19.0)
    # Soft palm overlap socket right behind jaw pivot so wide jaw opening NEVER shows a triangle crack!
    claw_l_upper = _draw_gouache_socket(claw_l_upper, CLAW_L_JAW_PIVOT[0] + 8.0, CLAW_L_JAW_PIVOT[1] - 4.0, 17.0)

    claw_l_jaw_m = poly_mask(
        (H, W),
        [(250, 826), (274, 774), (294, 738), (336, 742), (324, 784), (276, 826)],
    )
    claw_l_jaw = keep_largest_or_near(feather_cut(src, cv2.bitwise_and(claw_l_jaw_m, orange_zone_u8), 0.55), (294, 782))
    # Full plump rounded condyle joint around CLAW_L_JAW_PIVOT so jaw rotates cleanly up to +45°!
    claw_l_jaw = _draw_gouache_socket(claw_l_jaw, CLAW_L_JAW_PIVOT[0], CLAW_L_JAW_PIVOT[1], 20.0)
    claw_l_jaw = _draw_gouache_tube(
        claw_l_jaw,
        (CLAW_L_JAW_PIVOT[0] + 14.0, CLAW_L_JAW_PIVOT[1] - 6.0),
        (CLAW_L_JAW_PIVOT[0] - 4.0, CLAW_L_JAW_PIVOT[1] + 10.0),
        16.0, 15.0,
        col0_mid=(198, 92, 28), col1_mid=(216, 108, 34),
        col0_hi=(232, 134, 54), col1_hi=(242, 148, 64),
        col0_dk=(138, 56, 18),  col1_dk=(150, 64, 20),
    )

    # -------------------------------------------------------------- 4. Right / Lower Inner Claw (Spotless Pure Orange + Long Arm + Full Jaw Hinge!)
    claw_r_arm = cut_orange_part(
        [(548, 728), (610, 678), (644, 686), (636, 744), (582, 776), (546, 764)],
        (596, 728),
        excl_shell=False,
    )
    # Seamless elongated upper arm reaching +95px DEEP up-right inside pitch-black hollow (fades organically into cavity shadow!)
    claw_r_arm = _draw_gouache_tube(
        claw_r_arm,
        (686.0, 644.0), (590.0, 724.0),
        20.0, 26.0,
        col0_mid=(34, 16, 10), col1_mid=(210, 102, 32),
        col0_hi=(50, 24, 14),  col1_hi=(242, 146, 62),
        col0_dk=(18, 10, 8),   col1_dk=(142, 60, 18),
        hi_dir=(-0.70, -0.72),
    )
    claw_r_arm = _draw_gouache_socket(claw_r_arm, CLAW_R_WRIST[0], CLAW_R_WRIST[1], 23.0)

    claw_r_upper_m = poly_mask(
        (H, W),
        [(338, 832), (366, 790), (434, 750), (540, 726), (590, 732), (592, 774), (534, 804), (476, 784), (438, 796), (374, 822), (344, 838)],
    )
    claw_r_upper = keep_largest_or_near(feather_cut(src, cv2.bitwise_and(claw_r_upper_m, orange_zone_u8), 0.60), (472, 768))
    claw_r_upper = _draw_gouache_socket(claw_r_upper, CLAW_R_WRIST[0], CLAW_R_WRIST[1], 21.0)
    claw_r_upper = _draw_gouache_socket(claw_r_upper, CLAW_R_JAW_PIVOT[0] + 10.0, CLAW_R_JAW_PIVOT[1] - 4.0, 18.0)

    # Clean polygon on `claw_r_jaw` trimming off the sharp upper sliver above the hinge!
    claw_r_jaw_m = poly_mask(
        (H, W),
        [(372, 858), (416, 824), (464, 798), (474, 776), (518, 776), (532, 808), (470, 848), (398, 864)],
    )
    claw_r_jaw = keep_largest_or_near(feather_cut(src, cv2.bitwise_and(claw_r_jaw_m, orange_zone_u8), 0.55), (456, 822))
    # Full rounded gouache ball-joint condyle + palm hinge overlap so `-40°` wide jaw opening is 100% seamless!
    claw_r_jaw = _draw_gouache_socket(claw_r_jaw, CLAW_R_JAW_PIVOT[0], CLAW_R_JAW_PIVOT[1], 20.0)
    claw_r_jaw = _draw_gouache_tube(
        claw_r_jaw,
        (CLAW_R_JAW_PIVOT[0] + 22.0, CLAW_R_JAW_PIVOT[1] + 6.0),
        (CLAW_R_JAW_PIVOT[0] - 4.0, CLAW_R_JAW_PIVOT[1] + 12.0),
        19.0, 16.0,
        col0_mid=(204, 96, 30), col1_mid=(220, 112, 36),
        col0_hi=(238, 140, 58), col1_hi=(246, 152, 66),
        col0_dk=(142, 58, 18),  col1_dk=(154, 66, 20),
    )

    # -------------------------------------------------------------- 5. Five Seamless Lineless Orange Tubular Walking Legs
    # Leg FL (clean lower shank + FULL seamless tapered femur extending deep inside shell belly — ZERO diagonal scar!)
    leg_fl_tip = cut_orange_part([(488, 946), (488, 846), (530, 844), (532, 944)], (510, 896))
    leg_fl_tip = _draw_gouache_socket(leg_fl_tip, LEG_FL_KNEE[0], LEG_FL_KNEE[1], 16.0)

    # Build a spotless continuous tubular femur matching exact leg_fl thickness & 3-tone matte gouache lighting!
    leg_fl_u = cut_orange_part([(492, 862), (496, 826), (528, 824), (526, 862)], (510, 844))
    leg_fl_u = _draw_gouache_tube(
        leg_fl_u,
        (534.0, 718.0), LEG_FL_KNEE,
        15.0, 16.0,
        col0_mid=(146, 62, 20), col1_mid=(224, 114, 34),
        col0_hi=(180, 84, 28),  col1_hi=(248, 156, 68),
        col0_dk=(96, 38, 12),   col1_dk=(156, 66, 20),
        hi_dir=(-0.92, -0.38),
    )
    leg_fl_u = _draw_gouache_socket(leg_fl_u, LEG_FL_KNEE[0], LEG_FL_KNEE[1], 16.0)

    # Leg ML (clean isolated lower thigh + seamless long upper femur tucked deep behind shell belly — ZERO grey lip line!)
    leg_ml_u = cut_orange_part([(624, 862), (626, 796), (664, 796), (664, 862)], (645, 830))
    leg_ml_u = _draw_gouache_tube(
        leg_ml_u,
        (644.0, 722.0), (645.0, 816.0),
        16.0, 16.5,
        col0_mid=(144, 60, 18), col1_mid=(224, 114, 34),
        col0_hi=(178, 82, 26),  col1_hi=(248, 156, 68),
        col0_dk=(94, 36, 12),   col1_dk=(154, 66, 20),
        hi_dir=(-0.92, -0.35),
    )
    leg_ml_u = _draw_gouache_socket(leg_ml_u, LEG_ML_KNEE[0], LEG_ML_KNEE[1], 16.0)

    leg_ml_tip = cut_orange_part([(626, 932), (626, 846), (668, 846), (670, 932)], (648, 888))
    leg_ml_tip = _draw_gouache_socket(leg_ml_tip, LEG_ML_KNEE[0], LEG_ML_KNEE[1], 15.0)

    # Leg MR (stout foreground leg: strip outer shadow flap + add deep inner hip extension + full plump knee cap!)
    leg_mr_u = cut_orange_part([(708, 860), (710, 730), (758, 730), (756, 812), (748, 860)], (732, 792), excl_shell=False)
    leg_mr_u = _draw_gouache_tube(
        leg_mr_u,
        (752.0, 688.0), (734.0, 756.0),
        17.0, 19.0,
        col0_mid=(138, 56, 18), col1_mid=(218, 108, 32),
        col0_hi=(170, 76, 24),  col1_hi=(246, 152, 64),
        col0_dk=(88, 34, 12),   col1_dk=(150, 64, 20),
        hi_dir=(-0.90, -0.40),
    )
    leg_mr_u = _draw_gouache_socket(leg_mr_u, LEG_MR_KNEE[0], LEG_MR_KNEE[1], 19.0)

    leg_mr_tip = cut_orange_part([(706, 984), (708, 842), (754, 842), (750, 984)], (728, 912))
    leg_mr_tip = _draw_gouache_socket(leg_mr_tip, LEG_MR_KNEE[0], LEG_MR_KNEE[1], 18.0)

    # Leg RR (tall arched crab leg: pure-orange strip removes grey shell edge + deep inner hip + full plump knee ball!)
    leg_rr_u = cut_orange_part(
        [(776, 772), (792, 744), (866, 688), (892, 704), (878, 744), (816, 800), (778, 798)],
        (830, 748),
        excl_shell=False,
    )
    leg_rr_u = _draw_gouache_tube(
        leg_rr_u,
        (748.0, 738.0), (804.0, 774.0),
        16.0, 18.5,
        col0_mid=(132, 54, 16), col1_mid=(210, 102, 30),
        col0_hi=(164, 74, 24),  col1_hi=(240, 144, 58),
        col0_dk=(84, 32, 10),   col1_dk=(144, 60, 18),
        hi_dir=(-0.45, -0.88),
    )
    leg_rr_u = _draw_gouache_socket(leg_rr_u, LEG_RR_KNEE[0], LEG_RR_KNEE[1], 22.0)

    leg_rr_tip = cut_orange_part(
        [(858, 702), (898, 696), (924, 846), (918, 968), (880, 968), (884, 850), (856, 746)],
        (894, 834),
    )
    leg_rr_tip = _draw_gouache_socket(leg_rr_tip, LEG_RR_KNEE[0], LEG_RR_KNEE[1], 21.0)

    # Leg RF (far-right rear leg: seamless tapered horizontal femur from deep inside shell -> knee (974,746) + full knee cap!)
    leg_rf_u = cut_orange_part(
        [(908, 746), (984, 728), (992, 764), (916, 778)],
        (948, 752),
    )
    leg_rf_u = _draw_gouache_tube(
        leg_rf_u,
        (808.0, 756.0), (944.0, 752.0),
        16.0, 17.5,
        col0_mid=(138, 56, 18), col1_mid=(224, 114, 34),
        col0_hi=(172, 78, 24),  col1_hi=(248, 156, 68),
        col0_dk=(88, 34, 12),   col1_dk=(154, 66, 20),
        hi_dir=(-0.12, -0.99),
    )
    leg_rf_u = _draw_gouache_socket(leg_rf_u, LEG_RF_KNEE[0], LEG_RF_KNEE[1], 20.0)

    leg_rf_tip = cut_orange_part(
        [(956, 742), (994, 738), (1070, 848), (1068, 938), (1030, 938), (1030, 868), (962, 780)],
        (1024, 836),
    )
    leg_rf_tip = _draw_gouache_socket(leg_rf_tip, LEG_RF_KNEE[0], LEG_RF_KNEE[1], 19.0)

    # -------------------------------------------------------------- 6. VFX
    ground_shadow = make_ground_shadow(W, H)
    shell_amber_glow = make_shell_amber_glow(shell_dome)
    claw_smear = make_claw_smear(W, H)
    siphon_mist = make_siphon_mist(W, H)

    all_parts = {
        'ground_shadow': ground_shadow,
        'shell_cave_back': shell_cave_back,
        'shell_dome': shell_dome,
        'shell_amber_glow': shell_amber_glow,
        'claw_l_arm': claw_l_arm,
        'claw_l_upper': claw_l_upper,
        'claw_l_jaw': claw_l_jaw,
        'claw_r_arm': claw_r_arm,
        'claw_r_upper': claw_r_upper,
        'claw_r_jaw': claw_r_jaw,
        'leg_fl_u': leg_fl_u,
        'leg_fl_tip': leg_fl_tip,
        'leg_ml_u': leg_ml_u,
        'leg_ml_tip': leg_ml_tip,
        'leg_mr_u': leg_mr_u,
        'leg_mr_tip': leg_mr_tip,
        'leg_rr_u': leg_rr_u,
        'leg_rr_tip': leg_rr_tip,
        'leg_rf_u': leg_rf_u,
        'leg_rf_tip': leg_rf_tip,
        'siphon_mist': siphon_mist,
        'claw_smear': claw_smear,
    }

    print(f'Saving {len(all_parts)} reconstructed V4.5 parts to {PARTS}:')
    for pname, rgba in all_parts.items():
        save_cropped(pname, rgba, meta)

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')

    # -------------------------------------------------------------- 7. Visual Verification Preview Sheet
    PW, PH = 1880, 960
    sheet = Image.new('RGBA', (PW, PH), (24, 30, 36, 255))
    d = ImageDraw.Draw(sheet)

    draw_order = [
        'ground_shadow',
        'leg_rf_u', 'leg_rf_tip',
        'leg_rr_u', 'leg_rr_tip',
        'leg_mr_u', 'leg_mr_tip',
        'leg_ml_u', 'leg_ml_tip',
        'leg_fl_u', 'leg_fl_tip',
        'shell_cave_back',
        'claw_l_arm', 'claw_l_jaw', 'claw_l_upper',
        'claw_r_arm', 'claw_r_jaw', 'claw_r_upper',
        'shell_dome',
    ]
    reasm = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for pname in draw_order:
        reasm = Image.alpha_composite(reasm, Image.fromarray(all_parts[pname], 'RGBA'))
    sheet.alpha_composite(reasm.resize((700, 700), Image.Resampling.LANCZOS), (24, 52))
    d.text((28, 16), '1. Reassembled V4.5 Awake Cutout (Full Missing-Texture Restoration)', fill=(235, 240, 244, 255))

    sleep_prev = Image.alpha_composite(
        Image.fromarray(shell_cave_back, 'RGBA'),
        Image.fromarray(shell_dome, 'RGBA'),
    ).crop((330, 330, 1025, 815)).resize((260, 182), Image.Resampling.LANCZOS)
    sheet.alpha_composite(sleep_prev, (28, 758))
    d.text((28, 738), 'Empty Sleeping Brood-Shell (Restored Rim & Belly)', fill=(180, 224, 232, 255))

    glow_prev = Image.alpha_composite(
        Image.alpha_composite(Image.fromarray(shell_cave_back, 'RGBA'), Image.fromarray(shell_dome, 'RGBA')),
        Image.fromarray(shell_amber_glow, 'RGBA'),
    ).crop((330, 330, 1025, 815)).resize((260, 182), Image.Resampling.LANCZOS)
    sheet.alpha_composite(glow_prev, (318, 758))
    d.text((318, 738), 'T3 Molting Inter-Lobe Amber Glow', fill=(250, 210, 110, 255))

    d.text((780, 16), '2. All 22 Reconstructed V4.5 Spine Cutout Parts', fill=(235, 240, 244, 255))
    cols = 5
    cw, ch = 212, 168
    for idx, (pname, rgba) in enumerate(all_parts.items()):
        r_i, c_i = divmod(idx, cols)
        bx = 780 + c_i * (cw + 6)
        by = 46 + r_i * (ch + 6)
        d.rectangle([bx, by, bx + cw, by + ch], fill=(34, 42, 49, 255), outline=(66, 78, 88, 255))
        box = meta[pname]
        crop = Image.fromarray(rgba[box['y']:box['y'] + box['h'], box['x']:box['x'] + box['w']], 'RGBA')
        scale = min((cw - 14) / max(crop.width, 1), (ch - 26) / max(crop.height, 1), 1.0)
        nw = max(1, int(round(crop.width * scale)))
        nh = max(1, int(round(crop.height * scale)))
        thumb = crop.resize((nw, nh), Image.Resampling.LANCZOS)
        sheet.alpha_composite(thumb, (bx + (cw - nw) // 2, by + 20 + (ch - 22 - nh) // 2))
        d.text((bx + 6, by + 4), pname, fill=(210, 224, 232, 255))

    sheet.save(PREVIEW_LOCAL)
    print(f'Saved V4.5 parts verification sheet -> {PREVIEW_LOCAL}')


if __name__ == '__main__':
    main()
