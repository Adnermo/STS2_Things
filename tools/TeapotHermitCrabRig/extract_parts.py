"""Surgical Part Extraction, Zero-Crack Crustacean Joint Sockets, Spotless Porcelain Inpainting
& Soft Gouache Steam/Spray/Smear VFX for ThingsTeapotHermitCrab (茶壶寄居蟹).

All coordinates are exact measurements on `teapot_hermit_crab_master.png` (1200x1200 RGBA).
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

SRC = ROOT / 'source_assets' / 'monsters' / 'teapot_hermit_crab' / 'teapot_hermit_crab_master.png'
PREVIEW_LOCAL = HERE / 'scratch' / 'teapot_hermit_crab_parts_preview.png'
PREVIEW_LOCAL.parent.mkdir(parents=True, exist_ok=True)

# ------------------------------------------------------------------ Exact Master Landmarks (1200x1200)
ORIGIN = (605.0, 995.0)
BODY_ROOT = (615.0, 775.0)
SHELL_ROOT = (615.0, 620.0)
LID_PIVOT = (576.0, 336.0)
SPOUT_TIP = (168.0, 454.0)
LID_STEAM_ORIGIN = (596.0, 326.0)

CRAB_BODY_PIVOT = (615.0, 780.0)
EYE_L_BASE = (566.0, 722.0)
EYE_R_BASE = (672.0, 718.0)

CLAW_L_SH = (522.0, 808.0)
CLAW_L_WRIST = (376.0, 796.0)
CLAW_L_JAW_PIVOT = (306.0, 886.0)
CLAW_SMEAR_PIVOT = (210.0, 820.0)

CLAW_R_SH = (766.0, 774.0)
CLAW_R_WRIST = (812.0, 834.0)
CLAW_R_JAW_PIVOT = (796.0, 914.0)

LEG_FL_HIP = (488.0, 812.0)
LEG_FL_KNEE = (462.0, 912.0)
LEG_FL_TIP = (464.0, 988.0)

LEG_ML_HIP = (552.0, 824.0)
LEG_ML_KNEE = (544.0, 898.0)
LEG_ML_TIP = (556.0, 964.0)

LEG_MR_HIP = (812.0, 766.0)
LEG_MR_KNEE = (906.0, 812.0)
LEG_MR_TIP = (902.0, 997.0)

LEG_FR_HIP = (878.0, 746.0)
LEG_FR_KNEE = (966.0, 774.0)
LEG_FR_TIP = (1012.0, 973.0)


def poly_mask(shape: tuple[int, int], pts: list[tuple[float, float]]) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    cv2.fillPoly(m, [np.array(pts, dtype=np.int32)], 255)
    return m


def circle_mask(shape: tuple[int, int], cx: float, cy: float, r: float) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    cv2.circle(m, (int(round(cx)), int(round(cy))), int(round(r)), 255, -1)
    return m


def feather_cut(src_rgba: np.ndarray, mask_u8: np.ndarray, feather_px: float = 0.70) -> np.ndarray:
    out = src_rgba.copy()
    if feather_px > 0:
        mf = cv2.GaussianBlur(mask_u8.astype(np.float32) / 255.0, (0, 0), feather_px)
    else:
        mf = mask_u8.astype(np.float32) / 255.0
    out[..., 3] = np.clip(out[..., 3].astype(np.float32) * mf, 0, 255).astype(np.uint8)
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


def _draw_crab_joint_ball(
    d: ImageDraw.ImageDraw,
    cx: float,
    cy: float,
    r: float,
    lit_col=(142, 74, 48, 255),
    mid_col=(114, 56, 36, 255),
    dark_col=(72, 34, 20, 255),
    outline_col=(56, 32, 16, 255),
) -> None:
    """Hand-painted rounded terracotta crustacean joint socket (dark contour + shaded chitin dome)."""
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=outline_col)
    r1 = max(2.0, r - 3.0)
    d.ellipse([cx - r1, cy - r1, cx + r1, cy + r1], fill=dark_col)
    r2 = max(2.0, r * 0.78)
    d.ellipse([cx - r2 - r * 0.08, cy - r2 - r * 0.08, cx + r2 - r * 0.08, cy + r2 - r * 0.08], fill=mid_col)
    r3 = max(2.0, r * 0.45)
    d.ellipse([cx - r3 - r * 0.16, cy - r3 - r * 0.18, cx + r3 - r * 0.16, cy + r3 - r * 0.18], fill=lit_col)


def inpaint_porcelain_patch(
    img_rgba: np.ndarray,
    erase_mask_u8: np.ndarray,
    ring_inner: int = 4,
    ring_outer: int = 34,
    seed: int = 42,
) -> np.ndarray:
    """Reconstruct smooth Mega Crit cream gouache porcelain behind overlapped eyestalks using
    a 2D quadratic lighting fit + subtle dry-brush ceramic speckle."""
    out = img_rgba.copy()
    H, W = out.shape[:2]
    k_in = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * ring_inner + 1, 2 * ring_inner + 1))
    k_out = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * ring_outer + 1, 2 * ring_outer + 1))
    d_in = cv2.dilate(erase_mask_u8, k_in)
    d_out = cv2.dilate(erase_mask_u8, k_out)
    ring = (d_out > 0) & (d_in == 0) & (out[..., 3] > 220)

    r_ch = out[..., 0].astype(np.float32)
    g_ch = out[..., 1].astype(np.float32)
    b_ch = out[..., 2].astype(np.float32)
    # Sample ONLY clean cream porcelain (exclude dark cave, dark cracks, cobalt stripe, terracotta)
    is_porcelain = ring & (r_ch > 145) & (g_ch > 130) & (b_ch > 102) & ((r_ch - b_ch) < 62) & ((b_ch - r_ch) < 15)
    sy, sx = np.where(is_porcelain)
    if len(sx) < 20:
        return out

    cx, cy = float(sx.mean()), float(sy.mean())
    sc = 60.0

    def feat(xs, ys):
        u = (xs - cx) / sc
        v = (ys - cy) / sc
        return np.stack([np.ones_like(u), u, v, u * u, u * v, v * v], axis=1)

    X_fit = feat(sx.astype(np.float64), sy.astype(np.float64))
    mf = cv2.GaussianBlur(erase_mask_u8.astype(np.float32) / 255.0, (0, 0), 1.6)
    ty, tx = np.where(mf > 0.02)
    X_t = feat(tx.astype(np.float64), ty.astype(np.float64))
    rng = np.random.default_rng(seed)
    grain = rng.normal(0.0, 2.2, size=len(tx))
    # Subtle painterly gouache flecks
    speck = np.where(rng.random(len(tx)) < 0.015, rng.uniform(-22.0, -10.0, size=len(tx)), 0.0)

    pred = np.zeros((len(tx), 3), dtype=np.float64)
    for ch in range(3):
        coef, *_ = np.linalg.lstsq(X_fit, out[sy, sx, ch].astype(np.float64), rcond=None)
        pred[:, ch] = np.clip(X_t @ coef + grain + speck, 0, 255)

    w = mf[ty, tx][:, None]
    orig = out[ty, tx, :3].astype(np.float64)
    out[ty, tx, :3] = np.clip(np.round(orig * (1.0 - w) + pred * w), 0, 255).astype(np.uint8)
    out[ty, tx, 3] = np.maximum(out[ty, tx, 3], np.clip(np.round(mf[ty, tx] * 255.0), 0, 255).astype(np.uint8))
    return out


# ------------------------------------------------------------------ VFX Synthesis Helpers
def make_ground_shadow(W: int, H: int) -> np.ndarray:
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy, rx, ry = 635.0, 992.0, 355.0, 30.0
    d2 = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
    a = np.exp(-2.15 * d2) * 142.0
    a = np.where(d2 < 1.9, a, 0.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = 20
    out[..., 1] = 16
    out[..., 2] = 18
    out[..., 3] = np.clip(a, 0, 255).astype(np.uint8)
    return out


def make_delicate_steam_wisp(
    W: int,
    H: int,
    base_x: float,
    base_y: float,
    dx_dir: float,
    scale: float = 1.0,
    variant: int = 0,
) -> np.ndarray:
    """Delicate soft-feathered warm-ivory translucent curling tea-steam wisp.
    ZERO opaque grey styrofoam boulders! Built from layered translucent S-curve vapor tendrils
    with smooth Gaussian edge feathering so it melts organically into the cab at slot alpha <= 0.56."""
    im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    s = scale
    sgn = 1.0 if dx_dir >= 0 else -1.0

    def pt(lx: float, ly: float) -> tuple[float, float]:
        return (base_x + sgn * lx * s, base_y + ly * s)

    curl = [0.0, 9.0, -7.0][variant % 3]
    tall = [0.0, -12.0, 8.0][variant % 3]
    lean = [0.0, 8.0, -6.0][variant % 3]

    # 1. Soft warm-cream atmospheric outer mist veil
    d.polygon([
        pt(-5, 2), pt(-12, -16), pt(-18 - curl * 0.35, -38), pt(-8, -62 + tall * 0.4),
        pt(8 + lean * 0.4, -86 + tall), pt(34 + lean, -100 + tall), pt(54 + lean, -84 + tall),
        pt(48 + lean * 0.8, -60 + tall * 0.5), pt(28 + curl * 0.5, -40),
        pt(16, -20), pt(6, 2),
    ], fill=(214, 206, 190, 108))

    # 2. Inner curling S-ribbon of tea vapor
    d.polygon([
        pt(-2, 0), pt(-7, -17), pt(-10 - curl * 0.25, -38), pt(3, -58 + tall * 0.4),
        pt(16 + lean * 0.5, -76 + tall * 0.8), pt(36 + lean * 0.8, -84 + tall),
        pt(44 + lean * 0.8, -68 + tall * 0.8), pt(30 + lean * 0.5, -52 + tall * 0.4),
        pt(15 + curl * 0.3, -34), pt(9, -15), pt(3, 0),
    ], fill=(238, 231, 214, 152))

    # 3. Warm-ivory lit vapor crest
    d.polygon([
        pt(4, -46 + tall * 0.3), pt(16 + lean * 0.4, -70 + tall * 0.8),
        pt(32 + lean * 0.7, -80 + tall), pt(40 + lean * 0.7, -70 + tall * 0.8),
        pt(22 + lean * 0.3, -56 + tall * 0.4), pt(10, -40),
    ], fill=(252, 246, 232, 180))

    # 4. Tiny trailing dissolving vapor curl
    d.polygon([
        pt(46 + lean, -86 + tall), pt(64 + lean, -98 + tall),
        pt(72 + lean, -88 + tall), pt(56 + lean, -76 + tall),
    ], fill=(238, 232, 218, 114))
    d.polygon([
        pt(-20 - curl * 0.2, -52 + tall * 0.3), pt(-12, -68 + tall * 0.5),
        pt(-2, -60 + tall * 0.4), pt(-12, -46),
    ], fill=(230, 222, 206, 102))

    arr = np.array(im, dtype=np.float32)
    arr[..., 3] = cv2.GaussianBlur(arr[..., 3], (0, 0), 4.0)
    for ch in range(3):
        arr[..., ch] = cv2.GaussianBlur(arr[..., ch], (0, 0), 2.4)

    ys, xs = np.where(arr[..., 3] > 2.0)
    if len(xs) > 0:
        rng = np.random.default_rng(317 + variant * 41)
        y0, y1 = max(0, int(ys.min()) - 4), min(H, int(ys.max()) + 5)
        x0, x1 = max(0, int(xs.min()) - 4), min(W, int(xs.max()) + 5)
        h_s, w_s = y1 - y0, x1 - x0
        mist_n = rng.uniform(0.82, 1.12, size=(max(2, h_s // 5), max(2, w_s // 5))).astype(np.float32)
        mist_n = cv2.resize(mist_n, (w_s, h_s), interpolation=cv2.INTER_CUBIC)
        mist_n = cv2.GaussianBlur(mist_n, (0, 0), 2.2)
        arr[y0:y1, x0:x1, 3] = np.clip(arr[y0:y1, x0:x1, 3] * mist_n, 0.0, 215.0)
    return np.clip(arr, 0, 255).astype(np.uint8)


def make_scalding_jet(W: int, H: int) -> np.ndarray:
    """Pressurized boiling-tea & scalding steam spray plume erupting out-left along the brass spout axis!
    Stays 100% inside x=[16..184] with ZERO canvas-edge clipping and organic wispy undulating tip;
    scales smoothly `sx=1.0..1.9` in Spine during `multi_attack`/`cast` bursts!"""
    im_soft = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    ds = ImageDraw.Draw(im_soft)
    im_crisp = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    dc = ImageDraw.Draw(im_crisp)

    ox, oy = SPOUT_TIP
    ax, ay = -76.0, -34.0
    alen = math.hypot(ax, ay)
    ux, uy = ax / alen, ay / alen
    nx, ny = -uy, ux

    def jpt(fwd: float, lat: float) -> tuple[float, float]:
        return (ox + fwd * ux + lat * nx, oy + fwd * uy + lat * ny)

    # Organic billowing outer scalding steam envelope (100% inside x >= 18, wispy tapered tip!)
    ds.polygon([
        jpt(-2, -8), jpt(22, -18), jpt(54, -30), jpt(86, -38), jpt(112, -32),
        jpt(132, -16), jpt(144, -2), jpt(134, 16), jpt(112, 30),
        jpt(84, 34), jpt(50, 26), jpt(20, 16), jpt(-2, 8),
    ], fill=(238, 230, 212, 138))

    # Secondary upper rising steam curl peeling off top of jet
    ds.polygon([
        jpt(46, -24), jpt(72, -46), jpt(102, -52), jpt(122, -38),
        jpt(108, -22), jpt(78, -18),
    ], fill=(244, 238, 224, 118))

    # Mid amber-tea pressurized mist core
    ds.polygon([
        jpt(0, -6), jpt(26, -13), jpt(66, -22), jpt(104, -18), jpt(128, -2),
        jpt(104, 18), jpt(64, 20), jpt(24, 12), jpt(0, 6),
    ], fill=(248, 214, 148, 176))

    # Hot ivory-white pressurized nozzle core
    ds.polygon([
        jpt(0, -4), jpt(32, -8), jpt(76, -10), jpt(108, 0),
        jpt(76, 10), jpt(32, 8), jpt(0, 4),
    ], fill=(255, 249, 230, 215))

    # Crisp pressurized boiling tea-stream needles & hot spray droplets
    streaks = [
        (6, -3, 108, -17, 3.8, (255, 244, 214, 232)),
        (4, 0, 126, 0, 4.6, (255, 250, 236, 244)),
        (6, 3, 106, 17, 3.6, (246, 206, 136, 222)),
        (22, -10, 96, -30, 2.8, (246, 232, 204, 194)),
        (24, 10, 94, 28, 2.8, (242, 194, 118, 194)),
    ]
    for f0, l0, f1, l1, hw, col in streaks:
        dc.polygon([
            jpt(f0, l0 - hw * 0.4),
            jpt(f0 + (f1 - f0) * 0.45, l0 + (l1 - l0) * 0.45 - hw),
            jpt(f1, l1),
            jpt(f0 + (f1 - f0) * 0.45, l0 + (l1 - l0) * 0.45 + hw),
            jpt(f0, l0 + hw * 0.4),
        ], fill=col)

    droplets = [
        (96, -34, 116, -42, 3.8, (242, 190, 110, 210)),
        (110, -20, 130, -24, 3.6, (255, 240, 202, 220)),
        (116, 10, 134, 14, 3.5, (248, 208, 134, 216)),
        (94, 30, 114, 36, 3.8, (238, 180, 100, 204)),
        (76, -32, 92, -39, 2.8, (252, 238, 208, 194)),
        (78, 28, 94, 34, 3.0, (244, 196, 122, 196)),
    ]
    for f0, l0, f1, l1, hw, col in droplets:
        dc.polygon([
            jpt(f0, l0), jpt((f0 + f1) * 0.5, (l0 + l1) * 0.5 - hw),
            jpt(f1, l1), jpt((f0 + f1) * 0.5, (l0 + l1) * 0.5 + hw),
        ], fill=col)

    arr_s = np.array(im_soft, dtype=np.float32)
    arr_s[..., 3] = cv2.GaussianBlur(arr_s[..., 3], (0, 0), 5.5)
    for ch in range(3):
        arr_s[..., ch] = cv2.GaussianBlur(arr_s[..., ch], (0, 0), 3.0)

    arr_c = np.array(im_crisp, dtype=np.float32)
    arr_c[..., 3] = cv2.GaussianBlur(arr_c[..., 3], (0, 0), 1.2)

    out_pil = Image.fromarray(np.clip(arr_s, 0, 255).astype(np.uint8), 'RGBA')
    out_pil.alpha_composite(Image.fromarray(np.clip(arr_c, 0, 255).astype(np.uint8), 'RGBA'))
    return np.array(out_pil, dtype=np.uint8)


def make_claw_smear(W: int, H: int) -> np.ndarray:
    """Sleek translucent coral-amber & hot-ivory kinetic crusher-claw slam/snap crescent smear!
    Positioned cleanly IN FRONT of the giant left crusher claw (`CLAW_SMEAR_PIVOT = (210, 820)`),
    rendered ADDITIVE at slot alpha <= 0.62."""
    cx, cy = 304.0, 842.0  # hugs leading arc of the giant left crusher claw (x ~ 154..250, y ~ 700..970)!

    def ribbon_pts(n_pts: int, a0: float, a1: float, r_outer: float, thick: float, skew: float = 0.72):
        out_p, in_p = [], []
        for i in range(n_pts + 1):
            u = i / n_pts
            ang = math.radians(a0 + (a1 - a0) * u)
            ca, sa = math.cos(ang), math.sin(ang)
            env = (math.sin(u * math.pi) ** 1.15) * (0.20 + 0.80 * (u ** skew))
            th = max(1.0, thick * env)
            out_p.append((cx + r_outer * ca, cy + r_outer * sa))
            in_p.append((cx + (r_outer - th) * ca, cy + (r_outer - th) * sa))
        return out_p + in_p[::-1]

    wake_im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    wd = ImageDraw.Draw(wake_im)
    # Warm terracotta-coral & amber kinetic wake curving around the left crusher snap arc (122..246 deg)
    wd.polygon(ribbon_pts(20, 120.0, 252.0, 148.0, 38.0, skew=0.62), fill=(214, 126, 86, 150))
    wd.polygon(ribbon_pts(18, 128.0, 248.0, 145.0, 24.0, skew=0.68), fill=(248, 206, 138, 198))
    wake_arr = np.array(wake_im, dtype=np.float32)
    wake_arr[..., 3] = cv2.GaussianBlur(wake_arr[..., 3], (0, 0), 2.4)
    for ch in range(3):
        wake_arr[..., ch] = cv2.GaussianBlur(wake_arr[..., ch], (0, 0), 1.4)

    sharp_im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sharp_im)
    sd.polygon(ribbon_pts(18, 136.0, 246.0, 144.0, 14.0, skew=0.74), fill=(254, 226, 166, 232))
    sd.polygon(ribbon_pts(16, 148.0, 242.0, 143.0, 6.8, skew=0.80), fill=(255, 252, 236, 248))
    # Secondary inner speed wind-line
    sd.polygon(ribbon_pts(14, 132.0, 224.0, 120.0, 5.2, skew=0.58), fill=(242, 212, 174, 176))

    # Crisp impact snap-needles radiating off the pincer-snap apex
    needles = [
        (146.0, 152.0, -6.0, 22.0, 2.2, (248, 200, 132, 205)),
        (170.0, 156.0, -3.0, 28.0, 2.5, (255, 244, 212, 232)),
        (194.0, 158.0, +2.0, 32.0, 2.6, (255, 236, 186, 236)),
        (216.0, 154.0, +4.0, 26.0, 2.2, (244, 186, 114, 212)),
        (236.0, 148.0, +5.0, 20.0, 2.0, (255, 238, 198, 210)),
    ]
    for ad, rad_f, tilt, L, hw, col in needles:
        ar = math.radians(ad)
        sx = cx + rad_f * math.cos(ar)
        sy = cy + rad_f * math.sin(ar)
        tar = math.radians(ad + 90.0 + tilt)
        ca, sa = math.cos(tar), math.sin(tar)
        nx_v, ny_v = -sa, ca
        sd.polygon([
            (sx + L * ca, sy + L * sa),
            (sx + 0.1 * L * ca + hw * nx_v, sy + 0.1 * L * sa + hw * ny_v),
            (sx - 0.65 * L * ca, sy - 0.65 * L * sa),
            (sx - 0.1 * L * ca - hw * nx_v, sy - 0.1 * L * sa - hw * ny_v),
        ], fill=col)

    out_pil = Image.fromarray(np.clip(wake_arr, 0, 255).astype(np.uint8), 'RGBA')
    out_pil.alpha_composite(sharp_im)
    return np.array(out_pil, dtype=np.uint8)


def main() -> None:
    src = np.array(Image.open(SRC).convert('RGBA'))
    H, W = src.shape[:2]
    print(f'Loaded master {SRC.name}: {W}x{H}')
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)

    meta: dict = {}
    parts_saved: dict[str, np.ndarray] = {}

    # ------------------------------------------------------------------ 1. BRASS TEAPOT LID (`teapot_lid`)
    # Exact contour hugging the tarnished brass domed lid + round finial knob (zoom_lid.png)
    m_lid = poly_mask((H, W), [
        (404, 372), (414, 386), (446, 388), (496, 379), (556, 361), (618, 336),
        (676, 304), (718, 274), (744, 246), (743, 232), (728, 224), (702, 218),
        (666, 198), (620, 186), (576, 186), (574, 162), (550, 154), (508, 158),
        (476, 180), (478, 214), (494, 228), (464, 254), (430, 304), (414, 344),
        (402, 360),
    ])
    lid_raw = feather_cut(src, m_lid, 0.55)
    # Paint a subtle solid dark-bronze underside rim lip tucked right behind the brass flange
    # so popping up and tumbling onto the floor on `die` looks dimensional (zero paper cutout!)
    lid_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    ld = ImageDraw.Draw(lid_bg)
    ld.polygon([
        (418, 384), (452, 392), (506, 383), (566, 364), (628, 338),
        (684, 306), (724, 276), (740, 254), (728, 248), (676, 286),
        (610, 320), (542, 348), (478, 368), (424, 374),
    ], fill=(64, 50, 26, 255))
    ld.polygon([
        (426, 382), (458, 388), (510, 379), (566, 360), (626, 334),
        (680, 302), (718, 274), (732, 256), (722, 252), (672, 288),
        (608, 322), (542, 348), (480, 368), (430, 376),
    ], fill=(92, 72, 38, 255))
    # Add inner brass stopper collar plug under the center of the lid
    ld.polygon([
        (466, 378), (506, 388), (572, 368), (642, 336), (694, 302),
        (686, 290), (620, 322), (544, 352), (474, 368),
    ], fill=(74, 58, 30, 255))
    lid_bg.alpha_composite(Image.fromarray(lid_raw, 'RGBA'))
    lid_im = np.array(lid_bg, dtype=np.uint8)
    save_cropped('teapot_lid', lid_im, meta)
    parts_saved['teapot_lid'] = lid_im

    # ------------------------------------------------------------------ 2. PORCELAIN TEAPOT BODY (`teapot_body`)
    # Exact boundary following the porcelain pot + brass spout + loop handle down to the jagged broken rim!
    # Excludes brass lid, crab face, eyes, claws, and legs.
    m_pot = poly_mask((H, W), [
        (132, 412), (242, 410), (374, 480), (382, 366), (408, 356),
        (766, 260), (880, 210), (1030, 230), (1055, 450), (966, 668),
        (910, 686), (866, 712), (820, 728), (788, 724), (764, 706),
        (736, 704), (702, 686), (650, 668), (618, 670), (574, 686),
        (526, 706), (512, 718), (494, 766), (484, 774), (456, 760),
        (422, 734), (376, 716), (294, 684), (242, 608), (192, 520),
        (128, 494),
    ])
    # Strictly exclude the ENTIRE brass lid + 6px flange bleed from the raw source copy so ZERO gold sliver remains!
    m_lid_cut = cv2.dilate(m_lid, np.ones((11, 11), np.uint8))
    # Keep ONLY the front cream porcelain neck lip strictly below the dark inner rim seam
    m_front_lip_keep = poly_mask((H, W), [
        (386, 384), (420, 392), (476, 386), (546, 370), (618, 346),
        (672, 342), (706, 326), (754, 294), (776, 276), (790, 320),
        (650, 440), (380, 440),
    ])
    m_lid_erase = cv2.bitwise_and(m_lid_cut, cv2.bitwise_not(m_front_lip_keep))
    m_pot_clean = cv2.bitwise_and(m_pot, cv2.bitwise_not(m_lid_erase))
    pot_raw = feather_cut(src, m_pot_clean, 0.55)

    # Reconstruct spotless cream porcelain behind where the two eyestalk globes overlapped the broken arch!
    m_eye_l_overlap = poly_mask((H, W), [
        (510, 718), (510, 666), (526, 640), (558, 638), (584, 656),
        (586, 692), (552, 706), (522, 718),
    ])
    m_eye_r_overlap = poly_mask((H, W), [
        (638, 676), (640, 640), (662, 622), (698, 626), (716, 654),
        (714, 694), (682, 688), (652, 676),
    ])
    # Restrict inpaint strictly to inside `m_pot` so we never bleed below the jagged arch!
    m_eye_l_in = cv2.bitwise_and(m_eye_l_overlap, m_pot)
    m_eye_r_in = cv2.bitwise_and(m_eye_r_overlap, m_pot)
    pot_inp = inpaint_porcelain_patch(pot_raw, m_eye_l_in, ring_inner=6, ring_outer=40, seed=101)
    pot_inp = inpaint_porcelain_patch(pot_inp, m_eye_r_in, ring_inner=6, ring_outer=40, seed=202)

    # Paint a subtle crisp broken-ceramic rim shadow & hand-drawn ink edge along the newly revealed arch segments
    pot_front = Image.fromarray(pot_inp, 'RGBA')
    pfd = ImageDraw.Draw(pot_front)
    pfd.line([(512, 718), (528, 705), (574, 686), (618, 670), (652, 668), (704, 686)],
             fill=(76, 64, 52, 240), width=5)

    # Paint the complete back porcelain neck rim & deep dark tea-stained teapot mouth interior BEHIND the front neck!
    pot_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    pbd = ImageDraw.Draw(pot_bg)
    back_rim_outer = [
        (394, 386), (398, 366), (424, 344), (484, 318), (566, 294),
        (654, 274), (728, 268), (766, 272), (772, 286), (746, 304),
        (670, 338), (564, 374), (464, 396), (404, 398),
    ]
    pbd.polygon(back_rim_outer, fill=(76, 66, 54, 255))
    back_rim_cream = [
        (400, 384), (406, 368), (432, 348), (490, 322), (570, 298),
        (654, 279), (724, 273), (758, 276), (762, 286), (738, 302),
        (666, 334), (562, 370), (466, 390), (408, 392),
    ]
    pbd.polygon(back_rim_cream, fill=(196, 182, 152, 255))
    pbd.line([(408, 368), (436, 348), (494, 323), (572, 300), (656, 281), (726, 275), (756, 278)],
             fill=(218, 206, 178, 255), width=6)
    cavity_outer = [
        (414, 380), (432, 360), (496, 334), (578, 308), (664, 288),
        (728, 282), (746, 286), (722, 306), (654, 338), (558, 370),
        (468, 388), (424, 388),
    ]
    pbd.polygon(cavity_outer, fill=(50, 41, 35, 255))
    cavity_deep = [
        (428, 382), (452, 364), (514, 342), (590, 318), (666, 298),
        (724, 290), (730, 298), (664, 332), (566, 364), (476, 384),
    ]
    pbd.polygon(cavity_deep, fill=(30, 24, 20, 255))
    pbd.line([(446, 364), (512, 340), (592, 315), (670, 296), (722, 290)],
             fill=(68, 58, 48, 210), width=4)

    # Composite front teapot body over back rim & dark interior
    pot_bg.alpha_composite(pot_front)
    pot_im = np.array(pot_bg, dtype=np.uint8)
    save_cropped('teapot_body', pot_im, meta)
    parts_saved['teapot_body'] = pot_im

    # ------------------------------------------------------------------ 3. UNDERSIDE CAVE BACKING (`shell_cave_back`)
    cave_im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    cd = ImageDraw.Draw(cave_im)
    cd.polygon([
        (426, 728), (472, 704), (534, 678), (618, 658), (708, 672),
        (788, 696), (864, 702), (890, 722), (854, 774), (776, 804),
        (652, 816), (528, 806), (454, 778), (426, 750),
    ], fill=(42, 34, 30, 255))
    cd.polygon([
        (462, 722), (538, 686), (620, 672), (708, 684), (784, 712),
        (842, 730), (808, 776), (726, 798), (616, 806), (512, 790), (464, 758),
    ], fill=(28, 22, 20, 255))
    cave_arr = np.array(cave_im, dtype=np.float32)
    cave_arr[..., 3] = cv2.GaussianBlur(cave_arr[..., 3], (0, 0), 2.5)
    cave_u8 = np.clip(cave_arr, 0, 255).astype(np.uint8)
    save_cropped('shell_cave_back', cave_u8, meta)
    parts_saved['shell_cave_back'] = cave_u8

    # ------------------------------------------------------------------ 4. EXPRESSIVE EYESTALKS (`eye_l`, `eye_r`)
    # Exact pixel-tight eye contours + porcelain-color rejection (porcelain has R-B < 58, whereas
    # yellow sclera has R-B ~ 77 and terracotta lids have R-B ~ 75 -> 100% clean separation!)
    r_s = src[..., 0].astype(np.float32)
    g_s = src[..., 1].astype(np.float32)
    b_s = src[..., 2].astype(np.float32)
    is_porcelain_halo = (r_s > 125) & (g_s > 115) & (b_s > 92) & ((r_s - b_s) < 58)

    m_eye_l = poly_mask((H, W), [
        (518, 682), (520, 662), (534, 650), (554, 650), (572, 662),
        (578, 684), (580, 704), (590, 718), (584, 730), (564, 730),
        (554, 718), (546, 706), (528, 700),
    ])
    m_eye_l[is_porcelain_halo] = 0
    m_eye_l = cv2.morphologyEx(m_eye_l, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    eye_l_raw = feather_cut(src, m_eye_l, 0.45)
    el_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    eld = ImageDraw.Draw(el_bg)
    _draw_crab_joint_ball(eld, EYE_L_BASE[0] + 4, EYE_L_BASE[1] + 2, 13.0,
                          lit_col=(146, 74, 48, 255), mid_col=(118, 56, 36, 255), dark_col=(78, 36, 22, 255))
    el_bg.alpha_composite(Image.fromarray(eye_l_raw, 'RGBA'))
    eye_l_im = np.array(el_bg, dtype=np.uint8)
    save_cropped('eye_l', eye_l_im, meta)
    parts_saved['eye_l'] = eye_l_im

    m_eye_r = poly_mask((H, W), [
        (645, 664), (650, 642), (668, 632), (692, 634), (707, 654),
        (707, 678), (694, 694), (688, 716), (682, 726), (660, 726),
        (654, 712), (654, 690), (646, 680),
    ])
    m_eye_r[is_porcelain_halo] = 0
    m_eye_r = cv2.morphologyEx(m_eye_r, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    eye_r_raw = feather_cut(src, m_eye_r, 0.45)
    er_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    erd = ImageDraw.Draw(er_bg)
    _draw_crab_joint_ball(erd, EYE_R_BASE[0], EYE_R_BASE[1] + 2, 14.0,
                          lit_col=(146, 74, 48, 255), mid_col=(118, 56, 36, 255), dark_col=(78, 36, 22, 255))
    er_bg.alpha_composite(Image.fromarray(eye_r_raw, 'RGBA'))
    eye_r_im = np.array(er_bg, dtype=np.uint8)
    save_cropped('eye_r', eye_r_im, meta)
    parts_saved['eye_r'] = eye_r_im

    # ------------------------------------------------------------------ 5. CRAB HEAD & CARAPACE (`crab_body`)
    # Grumpy coral-terracotta crab face & lower carapace with clean extended upper forehead tucked into shell!
    m_crab = poly_mask((H, W), [
        (518, 724), (554, 712), (618, 704), (674, 706), (740, 718),
        (772, 738), (772, 766), (760, 796), (738, 826), (706, 848),
        (652, 858), (598, 858), (566, 842), (540, 816), (524, 790),
        (516, 760),
    ])
    # Exclude eye globes/stalks above brow sockets so eyestalks move cleanly over the crab brow!
    m_eye_l_cut = poly_mask((H, W), [
        (514, 642), (582, 642), (588, 722), (558, 724), (546, 706), (514, 706),
    ])
    m_eye_r_cut = poly_mask((H, W), [
        (642, 626), (714, 626), (714, 698), (690, 720), (656, 720), (642, 690),
    ])
    m_crab_clean = cv2.bitwise_and(m_crab, cv2.bitwise_not(cv2.bitwise_or(m_eye_l_cut, m_eye_r_cut)))
    crab_raw = feather_cut(src, m_crab_clean, 0.55)

    crab_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    cbd = ImageDraw.Draw(crab_bg)
    # Rounded shaded dark-terracotta upper carapace dome tucked cleanly inside the teapot cave (`y=674..750`)
    cbd.polygon([
        (516, 742), (526, 706), (568, 684), (624, 676), (684, 682),
        (742, 702), (776, 732), (772, 774), (748, 818), (698, 846),
        (578, 846), (532, 810), (516, 772),
    ], fill=(82, 40, 26, 255))
    cbd.polygon([
        (524, 744), (536, 714), (576, 696), (626, 690), (682, 694),
        (734, 712), (762, 738), (756, 776), (730, 816), (682, 840),
        (586, 840), (544, 808), (524, 772),
    ], fill=(124, 62, 40, 255))
    # Paint clean recessed socket depressions for eye_l & eye_r on upper forehead
    cbd.ellipse([EYE_L_BASE[0] - 14, EYE_L_BASE[1] - 10, EYE_L_BASE[0] + 20, EYE_L_BASE[1] + 12],
                fill=(92, 44, 28, 255))
    cbd.ellipse([EYE_R_BASE[0] - 16, EYE_R_BASE[1] - 10, EYE_R_BASE[0] + 16, EYE_R_BASE[1] + 12],
                fill=(92, 44, 28, 255))
    crab_bg.alpha_composite(Image.fromarray(crab_raw, 'RGBA'))
    crab_im = np.array(crab_bg, dtype=np.uint8)
    save_cropped('crab_body', crab_im, meta)
    parts_saved['crab_body'] = crab_im

    # ------------------------------------------------------------------ 6. GIANT LEFT CRUSHER CLAW ASSEMBLY
    # 6a. Left Crusher Arm (`claw_l_arm`: shoulder (522,808) -> wrist (376,796))
    m_claw_l_arm = poly_mask((H, W), [
        (366, 760), (412, 756), (452, 762), (496, 778), (536, 796),
        (540, 822), (516, 834), (470, 826), (424, 814), (394, 822),
        (382, 790),
    ])
    claw_l_arm_raw = feather_cut(src, m_claw_l_arm, 0.55)
    cla_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    clad = ImageDraw.Draw(cla_bg)
    # Shoulder joint ball tucked smoothly into crab flank
    _draw_crab_joint_ball(clad, CLAW_L_SH[0] + 6, CLAW_L_SH[1] - 2, 24.0)
    # Wrist ball centered EXACTLY on CLAW_L_WRIST (376, 796) for -60..+60 deg zero-crack wrist swing!
    _draw_crab_joint_ball(clad, CLAW_L_WRIST[0], CLAW_L_WRIST[1], 33.0)
    cla_bg.alpha_composite(Image.fromarray(claw_l_arm_raw, 'RGBA'))
    claw_l_arm_im = np.array(cla_bg, dtype=np.uint8)
    save_cropped('claw_l_arm', claw_l_arm_im, meta)
    parts_saved['claw_l_arm'] = claw_l_arm_im

    # 6b. Giant Left Lower Movable Pincer Jaw (`claw_l_jaw`: hinges on CLAW_L_JAW_PIVOT (306, 886)!)
    m_claw_l_jaw = poly_mask((H, W), [
        (198, 922), (206, 912), (224, 908), (236, 888), (254, 882),
        (264, 864), (284, 858), (308, 864), (324, 878), (334, 898),
        (324, 914), (296, 934), (256, 944), (212, 940), (198, 928),
    ])
    claw_l_jaw_raw = feather_cut(src, m_claw_l_jaw, 0.50)
    clj_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    cljd = ImageDraw.Draw(clj_bg)
    # Rounded terracotta cylinder knuckle centered on CLAW_L_JAW_PIVOT (306, 886), tucked BEHIND `claw_l_upper`!
    _draw_crab_joint_ball(
        cljd, CLAW_L_JAW_PIVOT[0], CLAW_L_JAW_PIVOT[1], 25.0,
        lit_col=(154, 84, 56, 255), mid_col=(128, 66, 44, 255), dark_col=(86, 40, 26, 255),
    )
    # Smooth bridge connecting the jaw root into the knuckle so opening +42 deg never exposes any slice!
    cljd.polygon([
        (266, 870), (304, 864), (328, 884), (316, 912), (274, 912),
    ], fill=(126, 66, 44, 255))
    clj_bg.alpha_composite(Image.fromarray(claw_l_jaw_raw, 'RGBA'))
    claw_l_jaw_im = np.array(clj_bg, dtype=np.uint8)
    save_cropped('claw_l_jaw', claw_l_jaw_im, meta)
    parts_saved['claw_l_jaw'] = claw_l_jaw_im

    # 6c. Giant Left Crusher Upper Claw & Palm (`claw_l_upper`, drawn IN FRONT of `claw_l_jaw`!)
    m_claw_l_full = poly_mask((H, W), [
        (128, 864), (144, 804), (192, 768), (254, 742), (324, 738),
        (366, 756), (386, 788), (398, 824), (382, 862), (344, 904),
        (316, 912), (264, 888), (222, 914), (168, 952), (138, 950),
        (126, 914),
    ])
    # Trim any sharp protruding back-right corner around CLAW_L_WRIST so +55 deg flex is 100% smooth!
    m_claw_l_full[(xx > CLAW_L_WRIST[0] - 4.0) & (np.hypot(xx - CLAW_L_WRIST[0], yy - CLAW_L_WRIST[1]) > 31.0)] = 0
    # Strictly exclude the movable lower jaw from `claw_l_upper`
    m_jaw_cut_l = cv2.erode(m_claw_l_jaw, np.ones((3, 3), np.uint8))
    m_claw_l_upper = cv2.bitwise_and(m_claw_l_full, cv2.bitwise_not(m_jaw_cut_l))
    claw_l_up_raw = feather_cut(src, m_claw_l_upper, 0.55)

    clu_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    clud = ImageDraw.Draw(clu_bg)
    # Rounded palm back around CLAW_L_WRIST (376, 796)
    _draw_crab_joint_ball(clud, CLAW_L_WRIST[0] - 3, CLAW_L_WRIST[1] + 2, 29.0)
    # Dark shadowed inner jaw cavity behind the upper palm mouth so opening jaw +42 deg looks deep & solid!
    clud.polygon([
        (252, 844), (294, 838), (336, 864), (336, 898), (308, 902),
        (274, 882), (244, 866),
    ], fill=(66, 30, 20, 255))
    clu_bg.alpha_composite(Image.fromarray(claw_l_up_raw, 'RGBA'))
    claw_l_upper_im = np.array(clu_bg, dtype=np.uint8)
    save_cropped('claw_l_upper', claw_l_upper_im, meta)
    parts_saved['claw_l_upper'] = claw_l_upper_im

    # ------------------------------------------------------------------ 7. SMALLER RIGHT PINCER CLAW ASSEMBLY
    # 7a. Right Pincer Arm (`claw_r_arm`: shoulder (766,774) -> wrist (812,834))
    m_claw_r_arm = poly_mask((H, W), [
        (752, 766), (766, 744), (796, 746), (826, 774), (840, 814),
        (838, 834), (804, 826), (772, 834), (768, 804), (754, 788),
    ])
    claw_r_arm_raw = feather_cut(src, m_claw_r_arm, 0.55)
    cra_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    crad = ImageDraw.Draw(cra_bg)
    _draw_crab_joint_ball(crad, CLAW_R_SH[0], CLAW_R_SH[1], 22.0)
    _draw_crab_joint_ball(crad, CLAW_R_WRIST[0], CLAW_R_WRIST[1], 24.0)
    cra_bg.alpha_composite(Image.fromarray(claw_r_arm_raw, 'RGBA'))
    claw_r_arm_im = np.array(cra_bg, dtype=np.uint8)
    save_cropped('claw_r_arm', claw_r_arm_im, meta)
    parts_saved['claw_r_arm'] = claw_r_arm_im

    # 7b. Right Lower Movable Pincer Jaw (`claw_r_jaw`: hinges on CLAW_R_JAW_PIVOT (796, 914)!)
    m_claw_r_jaw = poly_mask((H, W), [
        (706, 976), (722, 956), (736, 926), (754, 906), (784, 892),
        (806, 900), (818, 924), (804, 958), (768, 986), (726, 996),
        (706, 986),
    ])
    claw_r_jaw_raw = feather_cut(src, m_claw_r_jaw, 0.50)
    crj_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    crjd = ImageDraw.Draw(crj_bg)
    _draw_crab_joint_ball(
        crjd, CLAW_R_JAW_PIVOT[0], CLAW_R_JAW_PIVOT[1], 21.0,
        lit_col=(154, 84, 56, 255), mid_col=(128, 66, 44, 255), dark_col=(86, 40, 26, 255),
    )
    crjd.polygon([
        (764, 904), (796, 896), (816, 914), (806, 938), (768, 936),
    ], fill=(124, 64, 42, 255))
    crj_bg.alpha_composite(Image.fromarray(claw_r_jaw_raw, 'RGBA'))
    claw_r_jaw_im = np.array(crj_bg, dtype=np.uint8)
    save_cropped('claw_r_jaw', claw_r_jaw_im, meta)
    parts_saved['claw_r_jaw'] = claw_r_jaw_im

    # 7c. Right Pincer Upper Claw & Palm (`claw_r`, drawn IN FRONT of `claw_r_jaw`!)
    m_claw_r_full = poly_mask((H, W), [
        (686, 926), (696, 892), (730, 858), (766, 830), (804, 822),
        (842, 832), (866, 868), (856, 908), (828, 942), (814, 934),
        (786, 896), (746, 918), (710, 956), (688, 954),
    ])
    m_jaw_cut_r = cv2.erode(m_claw_r_jaw, np.ones((3, 3), np.uint8))
    m_claw_r_up = cv2.bitwise_and(m_claw_r_full, cv2.bitwise_not(m_jaw_cut_r))
    claw_r_raw = feather_cut(src, m_claw_r_up, 0.55)
    cru_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    crud = ImageDraw.Draw(cru_bg)
    _draw_crab_joint_ball(crud, CLAW_R_WRIST[0], CLAW_R_WRIST[1] + 2, 22.0)
    crud.polygon([
        (756, 896), (796, 888), (824, 904), (820, 932), (784, 924), (750, 912),
    ], fill=(66, 30, 20, 255))
    cru_bg.alpha_composite(Image.fromarray(claw_r_raw, 'RGBA'))
    claw_r_im = np.array(cru_bg, dtype=np.uint8)
    save_cropped('claw_r', claw_r_im, meta)
    parts_saved['claw_r'] = claw_r_im

    # ------------------------------------------------------------------ 8. 4 ARTICULATED 2-SEGMENT WALKING LEGS
    # 8a. Front-Left Walking Leg (`leg_fl_u` + `leg_fl_tip`)
    m_leg_fl_u = poly_mask((H, W), [
        (450, 814), (496, 820), (506, 854), (498, 912), (464, 926),
        (434, 916), (420, 894), (434, 840),
    ])
    leg_fl_u_raw = feather_cut(src, m_leg_fl_u, 0.55)
    lflu_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    lflud = ImageDraw.Draw(lflu_bg)
    # Extended rounded hip plug reaching cleanly up-right behind `claw_l_arm` & `crab_body` so hoisting claw exposes ZERO gap!
    lflud.ellipse([462, 786, 514, 838], fill=(96, 48, 30, 255))
    _draw_crab_joint_ball(lflud, LEG_FL_HIP[0], LEG_FL_HIP[1], 22.0)
    _draw_crab_joint_ball(lflud, LEG_FL_KNEE[0], LEG_FL_KNEE[1], 21.0)
    lflu_bg.alpha_composite(Image.fromarray(leg_fl_u_raw, 'RGBA'))
    leg_fl_u_im = np.array(lflu_bg, dtype=np.uint8)
    save_cropped('leg_fl_u', leg_fl_u_im, meta)
    parts_saved['leg_fl_u'] = leg_fl_u_im

    m_leg_fl_tip = poly_mask((H, W), [
        (426, 910), (464, 920), (494, 908), (484, 962), (474, 992),
        (454, 990), (434, 956),
    ])
    leg_fl_tip_raw = feather_cut(src, m_leg_fl_tip, 0.55)
    lflt_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    lfltd = ImageDraw.Draw(lflt_bg)
    _draw_crab_joint_ball(lfltd, LEG_FL_KNEE[0], LEG_FL_KNEE[1], 19.0)
    lflt_bg.alpha_composite(Image.fromarray(leg_fl_tip_raw, 'RGBA'))
    leg_fl_tip_im = np.array(lflt_bg, dtype=np.uint8)
    save_cropped('leg_fl_tip', leg_fl_tip_im, meta)
    parts_saved['leg_fl_tip'] = leg_fl_tip_im

    # 8b. Mid/Inner-Left Walking Leg (`leg_ml_u` + `leg_ml_tip`)
    m_leg_ml_u = poly_mask((H, W), [
        (522, 824), (566, 824), (582, 858), (576, 898), (544, 908),
        (514, 896), (512, 856),
    ])
    leg_ml_u_raw = feather_cut(src, m_leg_ml_u, 0.55)
    lmlu_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    lmlud = ImageDraw.Draw(lmlu_bg)
    lmlud.ellipse([530, 796, 574, 842], fill=(86, 42, 28, 255))
    _draw_crab_joint_ball(lmlud, LEG_ML_HIP[0], LEG_ML_HIP[1], 20.0)
    _draw_crab_joint_ball(lmlud, LEG_ML_KNEE[0], LEG_ML_KNEE[1], 19.0)
    lmlu_bg.alpha_composite(Image.fromarray(leg_ml_u_raw, 'RGBA'))
    leg_ml_u_im = np.array(lmlu_bg, dtype=np.uint8)
    save_cropped('leg_ml_u', leg_ml_u_im, meta)
    parts_saved['leg_ml_u'] = leg_ml_u_im

    m_leg_ml_tip = poly_mask((H, W), [
        (512, 892), (544, 902), (576, 894), (568, 944), (564, 968),
        (542, 964), (520, 926),
    ])
    leg_ml_tip_raw = feather_cut(src, m_leg_ml_tip, 0.55)
    lmlt_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    lmltd = ImageDraw.Draw(lmlt_bg)
    _draw_crab_joint_ball(lmltd, LEG_ML_KNEE[0], LEG_ML_KNEE[1], 17.0)
    lmlt_bg.alpha_composite(Image.fromarray(leg_ml_tip_raw, 'RGBA'))
    leg_ml_tip_im = np.array(lmlt_bg, dtype=np.uint8)
    save_cropped('leg_ml_tip', leg_ml_tip_im, meta)
    parts_saved['leg_ml_tip'] = leg_ml_tip_im

    # 8c. Near-Right Walking Leg (`leg_mr_u` femur + `leg_mr_tip` tibia/dactylus!)
    m_leg_mr_u = poly_mask((H, W), [
        (798, 756), (836, 750), (878, 770), (920, 796), (924, 814),
        (900, 804), (882, 826), (866, 838), (838, 818), (816, 788),
    ])
    leg_mr_u_raw = feather_cut(src, m_leg_mr_u, 0.55)
    lmru_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    lmrud = ImageDraw.Draw(lmru_bg)
    # Extended hip plug tucked up-left under porcelain shell!
    lmrud.polygon([(780, 744), (824, 738), (850, 764), (812, 792), (776, 772)], fill=(96, 48, 30, 255))
    _draw_crab_joint_ball(lmrud, LEG_MR_HIP[0], LEG_MR_HIP[1], 23.0)
    _draw_crab_joint_ball(lmrud, LEG_MR_KNEE[0], LEG_MR_KNEE[1], 26.0)
    lmru_bg.alpha_composite(Image.fromarray(leg_mr_u_raw, 'RGBA'))
    leg_mr_u_im = np.array(lmru_bg, dtype=np.uint8)
    save_cropped('leg_mr_u', leg_mr_u_im, meta)
    parts_saved['leg_mr_u'] = leg_mr_u_im

    m_leg_mr_tip = poly_mask((H, W), [
        (884, 812), (904, 798), (932, 812), (942, 856), (954, 922),
        (942, 956), (912, 1000), (892, 998), (886, 944), (874, 898),
        (876, 846),
    ])
    leg_mr_tip_raw = feather_cut(src, m_leg_mr_tip, 0.55)
    lmrt_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    lmrtd = ImageDraw.Draw(lmrt_bg)
    _draw_crab_joint_ball(lmrtd, LEG_MR_KNEE[0], LEG_MR_KNEE[1], 24.0)
    lmrt_bg.alpha_composite(Image.fromarray(leg_mr_tip_raw, 'RGBA'))
    leg_mr_tip_im = np.array(lmrt_bg, dtype=np.uint8)
    save_cropped('leg_mr_tip', leg_mr_tip_im, meta)
    parts_saved['leg_mr_tip'] = leg_mr_tip_im

    # 8d. Far-Right Outer Walking Leg (`leg_fr_u` femur + `leg_fr_tip` tibia/dactylus!)
    m_leg_fr_u = poly_mask((H, W), [
        (866, 738), (894, 728), (936, 744), (976, 760), (982, 780),
        (960, 770), (944, 812), (924, 804), (886, 774), (866, 756),
    ])
    leg_fr_u_raw = feather_cut(src, m_leg_fr_u, 0.55)
    lfru_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    lfrud = ImageDraw.Draw(lfru_bg)
    lfrud.polygon([(836, 730), (890, 724), (912, 756), (862, 772), (832, 752)], fill=(92, 46, 28, 255))
    _draw_crab_joint_ball(lfrud, LEG_FR_HIP[0], LEG_FR_HIP[1], 21.0)
    _draw_crab_joint_ball(lfrud, LEG_FR_KNEE[0], LEG_FR_KNEE[1], 23.0)
    lfru_bg.alpha_composite(Image.fromarray(leg_fr_u_raw, 'RGBA'))
    leg_fr_u_im = np.array(lfru_bg, dtype=np.uint8)
    save_cropped('leg_fr_u', leg_fr_u_im, meta)
    parts_saved['leg_fr_u'] = leg_fr_u_im

    m_leg_fr_tip = poly_mask((H, W), [
        (956, 768), (982, 772), (1002, 808), (1024, 856), (1044, 896),
        (1038, 938), (1020, 976), (1002, 974), (992, 922), (962, 870),
        (942, 816),
    ])
    leg_fr_tip_raw = feather_cut(src, m_leg_fr_tip, 0.55)
    lfrt_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    lfrtd = ImageDraw.Draw(lfrt_bg)
    _draw_crab_joint_ball(lfrtd, LEG_FR_KNEE[0], LEG_FR_KNEE[1], 21.0)
    lfrt_bg.alpha_composite(Image.fromarray(leg_fr_tip_raw, 'RGBA'))
    leg_fr_tip_im = np.array(lfrt_bg, dtype=np.uint8)
    save_cropped('leg_fr_tip', leg_fr_tip_im, meta)
    parts_saved['leg_fr_tip'] = leg_fr_tip_im

    # ------------------------------------------------------------------ 9. GROUND SHADOW & SOFT GOUACHE VFX
    shadow_im = make_ground_shadow(W, H)
    save_cropped('ground_shadow', shadow_im, meta)
    parts_saved['ground_shadow'] = shadow_im

    # Soft translucent warm-ivory curling steam wisps (`alpha <= 0.56` in animation!)
    spout_steam_1 = make_delicate_steam_wisp(W, H, SPOUT_TIP[0], SPOUT_TIP[1], dx_dir=-1.0, scale=0.95, variant=0)
    spout_steam_2 = make_delicate_steam_wisp(W, H, SPOUT_TIP[0], SPOUT_TIP[1], dx_dir=-1.0, scale=1.08, variant=1)
    lid_steam = make_delicate_steam_wisp(W, H, LID_STEAM_ORIGIN[0], LID_STEAM_ORIGIN[1], dx_dir=+1.0, scale=1.18, variant=2)
    for sname, sim in [('spout_steam_1', spout_steam_1), ('spout_steam_2', spout_steam_2), ('lid_steam', lid_steam)]:
        save_cropped(sname, sim, meta)
        parts_saved[sname] = sim

    scalding_jet_im = make_scalding_jet(W, H)
    save_cropped('scalding_jet', scalding_jet_im, meta)
    parts_saved['scalding_jet'] = scalding_jet_im

    claw_smear_im = make_claw_smear(W, H)
    save_cropped('claw_smear', claw_smear_im, meta)
    parts_saved['claw_smear'] = claw_smear_im

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Extracted {len(meta)} TeapotHermitCrab parts -> {PARTS}')

    # ------------------------------------------------------------------ 10. 4x3 PARTS & SEAM AUDIT SHEET
    rest_order = [
        'ground_shadow', 'shell_cave_back',
        'leg_fr_u', 'leg_fr_tip',
        'leg_ml_u', 'leg_ml_tip',
        'leg_mr_u', 'leg_mr_tip',
        'leg_fl_u', 'leg_fl_tip',
        'crab_body',
        'claw_r_arm', 'claw_r_jaw', 'claw_r',
        'teapot_body', 'teapot_lid',
        'eye_l', 'eye_r',
        'claw_l_arm', 'claw_l_jaw', 'claw_l_upper',
    ]
    reasm = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for n in rest_order:
        reasm.alpha_composite(Image.fromarray(parts_saved[n], 'RGBA'))

    tw, th = 460, 440
    sheet = Image.new('RGB', (tw * 4, th * 3), (22, 26, 34))

    def paste_tile(img_rgba: Image.Image, col: int, row: int, label: str, box=None) -> None:
        p = Image.new('RGBA', img_rgba.size, (26, 30, 40, 255))
        p.alpha_composite(img_rgba)
        cr = p.crop(box) if box else p
        thumb = Image.new('RGB', (tw, th), (26, 30, 40))
        sc = min((tw - 10) / cr.width, (th - 32) / cr.height)
        rw, rh = int(cr.width * sc), int(cr.height * sc)
        r_im = cr.resize((rw, rh), Image.LANCZOS).convert('RGB')
        thumb.paste(r_im, ((tw - rw) // 2, 28 + (th - 28 - rh) // 2))
        d = ImageDraw.Draw(thumb)
        d.rectangle([0, 0, tw, 26], fill=(14, 16, 24))
        d.text((8, 6), label, fill=(248, 224, 150))
        sheet.paste(thumb, (col * tw, row * th))

    # 1. Master Source
    paste_tile(Image.fromarray(src, 'RGBA'), 0, 0, '1. Master Source (1200x1200)')
    # 2. 1:1 Reassembled Cutouts
    paste_tile(reasm, 1, 0, '2. 1:1 Reassembled Cutouts (21 Visible Parts)')
    # 3. Teapot Body Isolated (Spotless Lid Cavity + Inpainted Eye Arch!)
    paste_tile(Image.fromarray(parts_saved['teapot_body'], 'RGBA'), 2, 0,
               '3. Teapot Body (Mouth Cavity + Eye Inpaint)', box=(110, 210, 1060, 810))

    # 4. Lid Pop & Tilt Audit (+55px lift, -28 deg tilt + lid_steam!)
    p_lid = Image.new('RGBA', (W, H), (26, 30, 40, 255))
    p_lid.alpha_composite(Image.fromarray(parts_saved['teapot_body'], 'RGBA'))
    ls_arr = parts_saved['lid_steam'].copy()
    ls_arr[..., 3] = np.clip(ls_arr[..., 3].astype(np.float32) * 0.52, 0, 255).astype(np.uint8)
    p_lid.alpha_composite(Image.fromarray(ls_arr, 'RGBA'))
    lid_rot = Image.fromarray(parts_saved['teapot_lid'], 'RGBA').rotate(-24.0, resample=Image.BICUBIC, center=LID_PIVOT)
    lid_tmp = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    lid_tmp.paste(lid_rot, (26, -68))
    p_lid.alpha_composite(lid_tmp)
    paste_tile(p_lid, 3, 0, '4. Lid Pop/Tilt + Underside Flange + Steam', box=(320, 90, 880, 560))

    # 5. GIANT LEFT CLAW JAW OPEN (+40 deg) / REST (0) / SNAP SHUT (-14 deg) AUDIT!
    p_jaw = Image.new('RGBA', (tw * 3, th * 3), (26, 30, 40, 255))
    for idx_a, (ang, tag) in enumerate([(+40.0, 'JAW +40° OPEN'), (0.0, 'JAW 0° REST'), (-14.0, 'JAW -14° SNAP')]):
        canv = Image.new('RGBA', (W, H), (26, 30, 40, 255))
        canv.alpha_composite(Image.fromarray(parts_saved['claw_l_arm'], 'RGBA'))
        # PIL rotate is CCW positive == Spine CCW positive!
        j_rot = Image.fromarray(parts_saved['claw_l_jaw'], 'RGBA').rotate(ang, resample=Image.BICUBIC, center=CLAW_L_JAW_PIVOT)
        canv.alpha_composite(j_rot)
        canv.alpha_composite(Image.fromarray(parts_saved['claw_l_upper'], 'RGBA'))
        cr = canv.crop((100, 720, 460, 1020))
        sc = min((tw - 10) / cr.width, (th * 3 - 90) / cr.height)
        cr_r = cr.resize((int(cr.width * sc), int(cr.height * sc)), Image.LANCZOS)
        p_jaw.paste(cr_r, (idx_a * tw + (tw - cr_r.width) // 2, 70))
        ImageDraw.Draw(p_jaw).text((idx_a * tw + 24, 34), tag, fill=(165, 240, 192))
    paste_tile(p_jaw, 0, 1, '5. Giant Left Claw Jaw Hinge (+40° / 0° / -14°)')

    # 6. GIANT LEFT CLAW WRIST FLEX (-48 deg / +48 deg) SEAM AUDIT!
    p_wr = Image.new('RGBA', (tw * 2, th * 2), (26, 30, 40, 255))
    for idx_a, ang in enumerate((-48.0, +48.0)):
        canv = Image.new('RGBA', (W, H), (26, 30, 40, 255))
        canv.alpha_composite(Image.fromarray(parts_saved['claw_l_arm'], 'RGBA'))
        cl_comb = Image.new('RGBA', (W, H), (0, 0, 0, 0))
        cl_comb.alpha_composite(Image.fromarray(parts_saved['claw_l_jaw'], 'RGBA'))
        cl_comb.alpha_composite(Image.fromarray(parts_saved['claw_l_upper'], 'RGBA'))
        canv.alpha_composite(cl_comb.rotate(ang, resample=Image.BICUBIC, center=CLAW_L_WRIST))
        cr = canv.crop((100, 620, 560, 1040)).resize((tw - 14, th * 2 - 70), Image.LANCZOS)
        p_wr.paste(cr, (idx_a * tw + 7, 50))
        ImageDraw.Draw(p_wr).text((idx_a * tw + 20, 18), f'wrist = {ang:+.0f} deg', fill=(165, 240, 192))
    paste_tile(p_wr, 1, 1, '6. Left Claw Wrist Socket Audit (-48° / +48°)')

    # 7. RIGHT CLAW WRIST + JAW OPEN (+34 deg) & SNAP (-14 deg) AUDIT!
    p_cr = Image.new('RGBA', (tw * 2, th * 2), (26, 30, 40, 255))
    for idx_a, (ang, tag) in enumerate([(+34.0, 'R-Jaw +34° Open'), (-14.0, 'R-Jaw -14° Snap')]):
        canv = Image.new('RGBA', (W, H), (26, 30, 40, 255))
        canv.alpha_composite(Image.fromarray(parts_saved['claw_r_arm'], 'RGBA'))
        jr = Image.fromarray(parts_saved['claw_r_jaw'], 'RGBA').rotate(ang, resample=Image.BICUBIC, center=CLAW_R_JAW_PIVOT)
        canv.alpha_composite(jr)
        canv.alpha_composite(Image.fromarray(parts_saved['claw_r'], 'RGBA'))
        cr = canv.crop((660, 730, 910, 1030)).resize((tw - 16, th * 2 - 70), Image.LANCZOS)
        p_cr.paste(cr, (idx_a * tw + 8, 50))
        ImageDraw.Draw(p_cr).text((idx_a * tw + 20, 18), tag, fill=(165, 240, 192))
    paste_tile(p_cr, 2, 1, '7. Right Claw Wrist & Jaw Audit (+34° / -14°)')

    # 8. CRAB FACE + INDEPENDENT EYESTALKS GLANCE/RETRACT AUDIT
    p_face = Image.new('RGBA', (W, H), (26, 30, 40, 255))
    p_face.alpha_composite(Image.fromarray(parts_saved['shell_cave_back'], 'RGBA'))
    p_face.alpha_composite(Image.fromarray(parts_saved['crab_body'], 'RGBA'))
    el_r = Image.fromarray(parts_saved['eye_l'], 'RGBA').rotate(+18.0, resample=Image.BICUBIC, center=EYE_L_BASE)
    er_r = Image.fromarray(parts_saved['eye_r'], 'RGBA').rotate(-14.0, resample=Image.BICUBIC, center=EYE_R_BASE)
    p_face.alpha_composite(el_r)
    p_face.alpha_composite(er_r)
    paste_tile(p_face, 3, 1, '8. Crab Face Forehead + Independent Eyestalks', box=(440, 600, 820, 900))

    # 9. ALL 4 WALKING LEGS KNEE BEND AUDIT (+38 deg / -38 deg!)
    p_legs = Image.new('RGBA', (W, H), (26, 30, 40, 255))
    for u_name, t_name, knee, ang in [
        ('leg_fr_u', 'leg_fr_tip', LEG_FR_KNEE, -38.0),
        ('leg_ml_u', 'leg_ml_tip', LEG_ML_KNEE, +38.0),
        ('leg_mr_u', 'leg_mr_tip', LEG_MR_KNEE, +38.0),
        ('leg_fl_u', 'leg_fl_tip', LEG_FL_KNEE, -38.0),
    ]:
        p_legs.alpha_composite(Image.fromarray(parts_saved[u_name], 'RGBA'))
        p_legs.alpha_composite(Image.fromarray(parts_saved[t_name], 'RGBA').rotate(ang, resample=Image.BICUBIC, center=knee))
    paste_tile(p_legs, 0, 2, '9. All 4 Walking Legs Knee Bend (+-38° Audit)', box=(380, 710, 1080, 1040))

    # 10. SOFT TRANSLUCENT STEAM VFX PREVIEW (Spout Wisps + Lid Steam @ alpha <= 0.52!)
    p_st = reasm.copy()
    for sname, am, dx_o, dy_o in [
        ('spout_steam_1', 0.48, -14, -18),
        ('spout_steam_2', 0.36, -42, -52),
        ('lid_steam', 0.52, +6, -24),
    ]:
        arr_s = parts_saved[sname].copy()
        arr_s[..., 3] = np.clip(arr_s[..., 3].astype(np.float32) * am, 0, 255).astype(np.uint8)
        tmp = Image.new('RGBA', (W, H), (0, 0, 0, 0))
        tmp.paste(Image.fromarray(arr_s, 'RGBA'), (dx_o, dy_o))
        p_st.alpha_composite(tmp)
    paste_tile(p_st, 1, 2, '10. Soft Translucent Steam VFX (alpha <= 0.52)')

    # 11. SCALDING JET POUR VFX PREVIEW (Spout firing pressurized boiling tea spray!)
    p_jet = Image.new('RGBA', (W, H), (26, 30, 40, 255))
    p_jet.alpha_composite(reasm)
    j_arr = parts_saved['scalding_jet'].copy()
    j_arr[..., 3] = np.clip(j_arr[..., 3].astype(np.float32) * 0.56, 0, 255).astype(np.uint8)
    p_jet.alpha_composite(Image.fromarray(j_arr, 'RGBA'))
    paste_tile(p_jet, 2, 2, '11. Scalding Boiling-Tea Jet VFX (alpha 0.56)', box=(0, 320, 620, 820))

    # 12. GIANT CRUSHER CLAW + ADDITIVE `claw_smear` PREVIEW!
    p_sm = Image.new('RGBA', (W, H), (26, 30, 40, 255))
    p_sm.alpha_composite(reasm)
    base_f = np.array(p_sm, dtype=np.float32)
    sm_f = parts_saved['claw_smear'].astype(np.float32)
    aa = (sm_f[..., 3:4] / 255.0) * 0.62
    base_f[..., :3] = np.clip(base_f[..., :3] + sm_f[..., :3] * aa, 0.0, 255.0)
    paste_tile(Image.fromarray(base_f.astype(np.uint8), 'RGBA'), 3, 2,
               '12. Crusher Claw + Additive claw_smear (0.62)', box=(40, 640, 600, 1060))

    sheet.save(PREVIEW_LOCAL)
    print(f'Saved 4x3 parts & seam audit preview -> {PREVIEW_LOCAL}')


if __name__ == '__main__':
    main()
