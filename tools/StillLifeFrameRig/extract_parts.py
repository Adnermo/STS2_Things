"""Extract clean, overlap-inpainted Spine 4.2 cutout parts & matte gouache VFX for ThingsStillLifeFrame (静物陪框).

Source (READ-ONLY, NEVER MODIFIED):
  STS2_Things/source_assets/monsters/unframed_portrait/still_life_frame_hero_rgba.png

Outputs:
  STS2_Things/tools/StillLifeFrameRig/parts/*.png + meta.json
  STS2_Things/tools/StillLifeFrameRig/out/parts_sheet.png
"""
from __future__ import annotations

import json
import math
from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC = ROOT / 'source_assets/monsters/unframed_portrait/still_life_frame_hero_rgba.png'
PARTS = HERE / 'parts'
OUT = HERE / 'out'
PARTS.mkdir(parents=True, exist_ok=True)
OUT.mkdir(parents=True, exist_ok=True)

# Exact inner dark Prussian-slate canvas opening quad (TL, TR, BR, BL) measured from hero
CANVAS_QUAD = np.array([
    [293.0, 276.0],
    [757.0, 224.0],
    [732.0, 710.0],
    [253.0, 684.0],
], dtype=np.float32)


def poly_mask(w: int, h: int, pts: list[tuple[float, float]]) -> np.ndarray:
    im = Image.new('L', (w, h), 0)
    ImageDraw.Draw(im).polygon([(int(round(x)), int(round(y))) for x, y in pts], fill=255)
    return np.array(im) > 127


def alpha_over(dst: np.ndarray, src: np.ndarray) -> np.ndarray:
    """Composite straight-alpha RGBA src over straight-alpha RGBA dst."""
    out = dst.astype(np.float32).copy()
    s = src.astype(np.float32)
    sa = s[..., 3:4] / 255.0
    da = out[..., 3:4] / 255.0
    oa = sa + da * (1.0 - sa)
    num = s[..., :3] * sa + out[..., :3] * da * (1.0 - sa)
    rgb = np.where(oa > 1e-5, num / np.maximum(oa, 1e-5), 0.0)
    out[..., :3] = np.clip(rgb, 0.0, 255.0)
    out[..., 3:4] = np.clip(oa * 255.0, 0.0, 255.0)
    return out.astype(np.uint8)


def fill_behind_only(part: np.ndarray, patch: np.ndarray) -> np.ndarray:
    """Composite patch strictly BEHIND existing opaque pixels of part (part over patch)."""
    return alpha_over(patch, part)


def save_part(name: str, rgba: np.ndarray, meta: dict, pad: int = 4, y_offset: int = 0) -> None:
    al = rgba[..., 3]
    ys, xs = np.where(al > 4)
    assert len(xs) > 0, f'Empty part: {name}'
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(rgba.shape[1], int(xs.max()) + 1 + pad)
    y1 = min(rgba.shape[0], int(ys.max()) + 1 + pad)
    crop = rgba[y0:y1, x0:x1]
    Image.fromarray(crop, 'RGBA').save(PARTS / f'{name}.png')
    meta[name] = {'x': x0, 'y': y0 + y_offset, 'w': int(x1 - x0), 'h': int(y1 - y0)}


def _defringe_outer(src_rgba: np.ndarray) -> np.ndarray:
    """Eliminate 1px white-matted alpha-edge halos on outer silhouette without altering interior opaque pixels."""
    out = src_rgba.copy()
    al = out[..., 3]
    rgb_f = out[..., :3].astype(np.float32)
    lum = 0.299 * rgb_f[..., 0] + 0.587 * rgb_f[..., 1] + 0.114 * rgb_f[..., 2]
    # Build dilated RGB strictly from solid opaque pixels (alpha >= 242 and not white-matted outer rim)
    solid = al >= 245
    # Also exclude 1px bright white halo if right beside transparency
    near_trans = cv2.dilate((al < 200).astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    bad_fringe = ((al > 0) & (al < 245)) | (near_trans & (al >= 245) & (lum > 185.0))
    known = solid & (~bad_fringe)
    col = rgb_f.copy()
    for _ in range(4):
        k = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        s = cv2.blur(col * known[..., None], (3, 3))
        c = cv2.blur(known.astype(np.float32), (3, 3))
        new = k & (~known)
        col[new] = s[new] / np.maximum(c[new, None], 1e-6)
        known = k
    # Replace RGB only on white-matted fringe pixels; gently pull stray translucent outer alpha down
    fix_mask = bad_fringe & known
    out[fix_mask, :3] = np.clip(col[fix_mask], 0.0, 255.0).astype(np.uint8)
    # Soften harsh white-edge pixel opacity slightly where original lum was high & alpha < 235
    pale_edge = (al > 0) & (al < 235) & (lum > 175.0)
    out[pale_edge, 3] = np.clip(out[pale_edge, 3].astype(np.float32) * 0.65, 0, 255).astype(np.uint8)
    return out


def _clean_cc(mask_bool: np.ndarray, min_area: int = 30, keep_largest: bool = False) -> np.ndarray:
    u8 = mask_bool.astype(np.uint8) * 255
    n_l, labels, stats, _ = cv2.connectedComponentsWithStats(u8)
    if n_l <= 1:
        return np.zeros_like(mask_bool)
    if keep_largest:
        best = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
        return labels == best
    out = np.zeros_like(mask_bool)
    for i in range(1, n_l):
        if stats[i, cv2.CC_STAT_AREA] >= min_area:
            out |= (labels == i)
    return out


def _fill_holes(mask_bool: np.ndarray) -> np.ndarray:
    u8 = mask_bool.astype(np.uint8) * 255
    contours, _ = cv2.findContours(u8, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    out = np.zeros_like(u8)
    cv2.drawContours(out, contours, -1, 255, thickness=-1)
    return out > 127


def _soft_cutout(src: np.ndarray, mask_bool: np.ndarray, aa_sigma: float = 0.60) -> np.ndarray:
    """Extract part from src with crisp anti-aliased edge while respecting src alpha."""
    out = np.zeros_like(src)
    al_m = cv2.GaussianBlur(mask_bool.astype(np.float32), (3, 3), aa_sigma)
    al_m = np.clip((al_m - 0.06) / 0.88, 0.0, 1.0)
    eff_a = al_m * (src[..., 3].astype(np.float32) / 255.0)
    on = eff_a > 0.015
    out[on, :3] = src[on, :3]
    out[on, 3] = np.clip(eff_a[on] * 255.0, 0.0, 255.0).astype(np.uint8)
    return out


def _interp_sloped_molding_h(
    img_rgb: np.ndarray,
    mask_patch: np.ndarray,
    x_left: tuple[int, int],
    x_right: tuple[int, int],
    slope_dy_dx: float,
    x_ref: float,
    seed: int = 11,
) -> np.ndarray:
    """Reconstruct a horizontal sloped gold molding section across mask_patch from clean flanking strips."""
    out = img_rgb.astype(np.float32).copy()
    h, w = mask_patch.shape
    ys, xs = np.where(mask_patch)
    if len(xs) == 0:
        return img_rgb
    y0 = max(0, int(ys.min()) - 32)
    y1 = min(h, int(ys.max()) + 32)
    ny = y1 - y0

    def sample_prof(xa: int, xb: int) -> np.ndarray:
        prof = np.zeros((ny, 3), dtype=np.float32)
        cnt = np.zeros((ny, 1), dtype=np.float32)
        for sx in range(xa, xb):
            dy = slope_dy_dx * (sx - x_ref)
            for yi in range(ny):
                yw = y0 + yi + dy
                yf = int(math.floor(yw))
                fr = yw - yf
                if 0 <= yf < h - 1:
                    c = img_rgb[yf, sx].astype(np.float32) * (1.0 - fr) + img_rgb[yf + 1, sx].astype(np.float32) * fr
                    prof[yi] += c
                    cnt[yi] += 1.0
        return prof / np.maximum(cnt, 1.0)

    pL = sample_prof(x_left[0], x_left[1])
    pR = sample_prof(x_right[0], x_right[1])
    xcL = 0.5 * (x_left[0] + x_left[1])
    xcR = 0.5 * (x_right[0] + x_right[1])

    x0_b = max(0, int(xs.min()) - 6)
    x1_b = min(w, int(xs.max()) + 7)
    nx = x1_b - x0_b
    patch = np.zeros((ny, nx, 3), dtype=np.float32)
    for xi in range(nx):
        wx = x0_b + xi
        u = max(0.0, min(1.0, (wx - xcL) / max(xcR - xcL, 1.0)))
        dy = slope_dy_dx * (wx - x_ref)
        for yi in range(ny):
            y_flat = yi - dy
            yf = int(math.floor(y_flat))
            fr = y_flat - yf
            yf0 = max(0, min(ny - 1, yf))
            yf1 = max(0, min(ny - 1, yf + 1))
            cL = pL[yf0] * (1.0 - fr) + pL[yf1] * fr
            cR = pR[yf0] * (1.0 - fr) + pR[yf1] * fr
            patch[yi, xi] = cL * (1.0 - u) + cR * u

    rng = np.random.default_rng(seed)
    grain = cv2.GaussianBlur(rng.normal(0.0, 2.8, (ny, nx)).astype(np.float32), (5, 5), 1.0)
    patch = np.clip(patch + grain[..., None], 0.0, 255.0)

    m_f = cv2.GaussianBlur(mask_patch[y0:y1, x0_b:x1_b].astype(np.float32), (9, 9), 2.2)
    out[y0:y1, x0_b:x1_b] = out[y0:y1, x0_b:x1_b] * (1.0 - m_f[..., None]) + patch * m_f[..., None]
    return np.clip(out, 0.0, 255.0).astype(np.uint8)


def _interp_sloped_molding_v(
    img_rgb: np.ndarray,
    mask_patch: np.ndarray,
    y_top: tuple[int, int],
    y_bot: tuple[int, int],
    slope_dx_dy: float,
    y_ref: float,
    seed: int = 23,
) -> np.ndarray:
    """Reconstruct a vertical sloped gold molding section across mask_patch from clean flanking strips."""
    out = img_rgb.astype(np.float32).copy()
    h, w = mask_patch.shape
    ys, xs = np.where(mask_patch)
    if len(xs) == 0:
        return img_rgb
    x0 = max(0, int(xs.min()) - 28)
    x1 = min(w, int(xs.max()) + 28)
    nx = x1 - x0

    def sample_prof(ya: int, yb: int) -> np.ndarray:
        prof = np.zeros((nx, 3), dtype=np.float32)
        cnt = np.zeros((nx, 1), dtype=np.float32)
        for sy in range(ya, yb):
            dx = slope_dx_dy * (sy - y_ref)
            for xi in range(nx):
                xw = x0 + xi + dx
                xf = int(math.floor(xw))
                fr = xw - xf
                if 0 <= xf < w - 1:
                    c = img_rgb[sy, xf].astype(np.float32) * (1.0 - fr) + img_rgb[sy, xf + 1].astype(np.float32) * fr
                    prof[xi] += c
                    cnt[xi] += 1.0
        return prof / np.maximum(cnt, 1.0)

    pT = sample_prof(y_top[0], y_top[1])
    pB = sample_prof(y_bot[0], y_bot[1])
    ycT = 0.5 * (y_top[0] + y_top[1])
    ycB = 0.5 * (y_bot[0] + y_bot[1])

    y0_b = max(0, int(ys.min()) - 4)
    y1_b = min(h, int(ys.max()) + 5)
    ny = y1_b - y0_b
    patch = np.zeros((ny, nx, 3), dtype=np.float32)
    for yi in range(ny):
        wy = y0_b + yi
        u = max(0.0, min(1.0, (wy - ycT) / max(ycB - ycT, 1.0)))
        dx = slope_dx_dy * (wy - y_ref)
        for xi in range(nx):
            x_flat = xi - dx
            xf = int(math.floor(x_flat))
            fr = x_flat - xf
            xf0 = max(0, min(nx - 1, xf))
            xf1 = max(0, min(nx - 1, xf + 1))
            cT = pT[xf0] * (1.0 - fr) + pT[xf1] * fr
            cB = pB[xf0] * (1.0 - fr) + pB[xf1] * fr
            patch[yi, xi] = cT * (1.0 - u) + cB * u

    rng = np.random.default_rng(seed)
    grain = cv2.GaussianBlur(rng.normal(0.0, 2.6, (ny, nx)).astype(np.float32), (5, 5), 1.0)
    patch = np.clip(patch + grain[..., None], 0.0, 255.0)

    m_f = cv2.GaussianBlur(mask_patch[y0_b:y1_b, x0:x1].astype(np.float32), (7, 7), 1.8)
    out[y0_b:y1_b, x0:x1] = out[y0_b:y1_b, x0:x1] * (1.0 - m_f[..., None]) + patch * m_f[..., None]
    return np.clip(out, 0.0, 255.0).astype(np.uint8)


def _paint_extension_ellipse(
    w: int,
    h: int,
    center: tuple[float, float],
    rx: float,
    ry: float,
    angle_deg: float,
    rgb_mid: tuple[int, int, int],
    rgb_dark: tuple[int, int, int],
    rgb_rim: tuple[int, int, int],
    rim_weight: float = 0.65,
    seed: int = 5,
) -> np.ndarray:
    """Paint a smooth matte-gouache curved extension shape to tuck cleanly behind an overlapping prop."""
    out = np.zeros((h, w, 4), dtype=np.uint8)
    cx, cy = center
    rad = math.radians(angle_deg)
    ca, sa = math.cos(rad), math.sin(rad)
    r_max = max(rx, ry) + 6
    x0, x1 = max(0, int(cx - r_max)), min(w, int(cx + r_max))
    y0, y1 = max(0, int(cy - r_max)), min(h, int(cy + r_max))
    yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)
    dx, dy = xx - cx, yy - cy
    ux = (dx * ca + dy * sa) / max(rx, 1.0)
    uy = (-dx * sa + dy * ca) / max(ry, 1.0)
    dist = np.hypot(ux, uy)
    alpha = np.clip((1.02 - dist) * 14.0, 0.0, 1.0)
    if not (alpha > 0.01).any():
        return out

    lit = np.clip(0.56 - 0.30 * ux - 0.32 * uy, 0.0, 1.0)
    rng = np.random.default_rng(seed)
    grain = cv2.GaussianBlur(rng.normal(0.0, 0.035, lit.shape).astype(np.float32), (5, 5), 1.1)
    lit = np.clip(lit + grain, 0.0, 1.0)

    c_mid = np.array(rgb_mid, dtype=np.float32)
    c_dk = np.array(rgb_dark, dtype=np.float32)
    c_rim = np.array(rgb_rim, dtype=np.float32)
    rgb = c_dk + (c_mid - c_dk) * lit[..., None]
    rim = np.clip((dist - 0.89) / 0.11, 0.0, 1.0)
    rgb = rgb * (1.0 - rim_weight * rim[..., None]) + c_rim * (rim_weight * rim[..., None])

    out[y0:y1, x0:x1, :3] = np.clip(rgb, 0.0, 255.0).astype(np.uint8)
    out[y0:y1, x0:x1, 3] = np.clip(alpha * 255.0, 0.0, 255.0).astype(np.uint8)
    return out


def make_clean_canvas_backing(src: np.ndarray) -> np.ndarray:
    """Synthesize a seamless oversized dark Prussian-slate painted canvas backdrop (covering ±14% beyond
    CANVAS_QUAD so inverse 2.5D shadowbox parallax never exposes gaps), matching the hero's vertical
    baroque oil brushwork, subtle tonal recess, and warm ambient candle bounce."""
    h, w = src.shape[:2]
    W_UV, H_UV = 620, 620
    PAD_UV = 70.0  # Maps ~38-42px beyond CANVAS_QUAD on every edge!
    dst_uv = np.array([
        [PAD_UV, PAD_UV],
        [W_UV - 1.0 - PAD_UV, PAD_UV],
        [W_UV - 1.0 - PAD_UV, H_UV - 1.0 - PAD_UV],
        [PAD_UV, H_UV - 1.0 - PAD_UV],
    ], dtype=np.float32)
    H_from_uv = cv2.getPerspectiveTransform(dst_uv, CANVAS_QUAD)

    yy, xx = np.mgrid[0:H_UV, 0:W_UV].astype(np.float32)
    span_x = max(W_UV - 1.0 - 2.0 * PAD_UV, 1.0)
    span_y = max(H_UV - 1.0 - 2.0 * PAD_UV, 1.0)
    u = (xx - PAD_UV) / span_x
    v = (yy - PAD_UV) / span_y
    uc = np.clip(u, 0.0, 1.0)
    vc = np.clip(v, 0.0, 1.0)

    base_r = 50.0 - 10.0 * uc - 6.0 * vc + 4.5 * np.sin(math.pi * uc) * np.sin(math.pi * vc)
    base_g = 59.0 - 12.0 * uc - 7.0 * vc + 5.5 * np.sin(math.pi * uc) * np.sin(math.pi * vc)
    base_b = 65.0 - 12.0 * uc - 7.5 * vc + 4.8 * np.sin(math.pi * uc) * np.sin(math.pi * vc)

    # Restrained vertical baroque oil-glaze tonal wave (makes 2.5D shadowbox parallax subtly palpable!)
    drape = 0.55 * np.sin(math.pi * (2.6 * u + 0.15)) + 0.45 * np.cos(math.pi * (1.8 * u - 0.35 * v))
    base_r += 2.6 * drape
    base_g += 3.2 * drape
    base_b += 3.6 * drape

    # Restrained warm ambient glow behind the candle zone on the right edge
    dist_c = np.hypot((u - 0.90) / 0.22, (v - 0.56) / 0.24)
    warm = np.exp(-dist_c * dist_c * 1.45)
    base_r += 16.0 * warm
    base_g += 13.0 * warm
    base_b += 4.5 * warm

    canvas_uv = np.stack([base_r, base_g, base_b], axis=-1)

    rng = np.random.default_rng(404)
    raw_n = rng.normal(0.0, 1.0, (H_UV, W_UV)).astype(np.float32)
    v_brush = cv2.GaussianBlur(raw_n, (9, 55), sigmaX=1.9, sigmaY=16.0)
    fine_g = cv2.GaussianBlur(rng.normal(0.0, 1.0, (H_UV, W_UV)).astype(np.float32), (5, 5), 1.0)
    canvas_uv += v_brush[..., None] * np.array([7.5, 8.6, 9.2], dtype=np.float32)
    canvas_uv += fine_g[..., None] * 2.2

    # Subtle recessed shadowbox vignette near the four inner frame edges (continues smoothly into bezel margin)
    shd_top = np.clip((0.085 - v) / 0.105, 0.0, 1.0) ** 1.35
    shd_left = np.clip((0.070 - u) / 0.095, 0.0, 1.0) ** 1.35
    shd_bot = np.clip((v - 0.945) / 0.095, 0.0, 1.0) ** 1.40
    shd_right = np.clip((u - 0.960) / 0.090, 0.0, 1.0) ** 1.40
    darken = np.clip(1.0 - 0.34 * shd_top - 0.26 * shd_left - 0.24 * shd_bot - 0.16 * shd_right, 0.44, 1.0)
    canvas_uv = np.clip(canvas_uv * darken[..., None], 16.0, 108.0)

    return cv2.warpPerspective(
        canvas_uv.astype(np.uint8), H_from_uv, (w, h), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE
    )


def extract_skull_eyes_and_sockets(skull_arr: np.ndarray, src: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    """Extract clean glowing pale-amber eye pinpricks onto `skull_eyes.png` (ZERO bone sliver!)
    and paint seamless dark hollow eye sockets behind them on `skull_cranium.png`."""
    h, w = src.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)

    # Tight elliptical bounds strictly inside the left & right dark eye sockets
    #   Left eye:  center (311.5, 526.0), left bone orbit rim begins around x=298 -> rx=8.6 safely clears it!
    #   Right eye: center (398.0, 532.0), roomy dark cavity -> rx=13.5, ry=14.0
    dL = np.hypot((xx - 311.5) / 8.6, (yy - 526.0) / 9.8)
    dR = np.hypot((xx - 398.0) / 13.5, (yy - 532.0) / 14.0)

    sock_dark = np.array([44.0, 35.0, 22.0], dtype=np.float32)
    rgb_f = src[..., :3].astype(np.float32)
    lum = 0.299 * rgb_f[..., 0] + 0.587 * rgb_f[..., 1] + 0.114 * rgb_f[..., 2]
    sock_lum = 0.299 * sock_dark[0] + 0.587 * sock_dark[1] + 0.114 * sock_dark[2]

    envL = np.clip((1.05 - dL) / 0.30, 0.0, 1.0)
    envR = np.clip((1.05 - dR) / 0.30, 0.0, 1.0)
    env = np.maximum(envL, envR)
    # Left-orbit bone guard: keep warm amber glow (R-B > 38) while excluding cool ivory nose bridge (x < 299.5)
    env *= (xx >= 299.5).astype(np.float32)

    diff_l = np.clip((lum - (sock_lum + 8.0)) / 76.0, 0.0, 1.0)
    eye_a = np.clip(diff_l * env, 0.0, 1.0)
    core = np.maximum(np.clip((0.55 - dL) / 0.18, 0.0, 1.0), np.clip((0.50 - dR) / 0.18, 0.0, 1.0))
    eye_a = np.clip(np.maximum(eye_a, core), 0.0, 1.0)
    eye_a = cv2.GaussianBlur(eye_a, (3, 3), 0.55) * env

    skull_eyes = np.zeros_like(src)
    on = eye_a > 0.025
    rec_rgb = np.where(
        eye_a[..., None] > 0.18,
        (rgb_f - sock_dark * (1.0 - eye_a[..., None])) / np.maximum(eye_a[..., None], 0.18),
        np.array([218.0, 174.0, 102.0], dtype=np.float32),
    )
    skull_eyes[on, :3] = np.clip(rec_rgb[on], 0.0, 255.0).astype(np.uint8)
    skull_eyes[on, 3] = np.clip(eye_a[on] * 255.0, 0.0, 255.0).astype(np.uint8)

    # Clean dark hollow umber socket backing on skull_cranium
    skull_out = skull_arr.copy()
    rng = np.random.default_rng(616)
    grain = cv2.GaussianBlur(rng.normal(0.0, 2.0, (h, w)).astype(np.float32), (3, 3), 0.7)
    depth_L = np.clip(0.84 + 0.22 * (yy - 520.0) / 26.0, 0.72, 1.12)
    depth_R = np.clip(0.80 + 0.26 * (yy - 526.0) / 34.0, 0.70, 1.15)
    depth = np.where(dL < dR, depth_L, depth_R)
    clean_sock = np.clip(sock_dark[None, None, :] * depth[..., None] + grain[..., None], 22.0, 68.0)

    rep_m = np.maximum(
        np.clip((1.15 - dL) / 0.28, 0.0, 1.0) * (xx >= 299.0).astype(np.float32),
        np.clip((1.08 - dR) / 0.26, 0.0, 1.0),
    )
    is_amber = ((rgb_f[..., 0] - rgb_f[..., 2]) > 38.0) & (dL < 1.15)
    not_bone = (lum < 126.0) | (dL < 0.85) | (dR < 0.82) | is_amber
    rep_m = cv2.GaussianBlur(rep_m * not_bone.astype(np.float32), (5, 5), 1.0)
    sk_rgb = skull_out[..., :3].astype(np.float32)
    skull_out[..., :3] = np.clip(
        sk_rgb * (1.0 - rep_m[..., None]) + clean_sock * rep_m[..., None], 0.0, 255.0
    ).astype(np.uint8)
    return skull_out, skull_eyes


def make_flame_glow(w: int, h: int) -> np.ndarray:
    """Restrained warm flat-gouache-compatible additive amber flicker halo centered on candle flame (706, 542)."""
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx, cy = 706, 542
    d.ellipse((cx - 56, cy - 66, cx + 56, cy + 54), fill=(255, 168, 52, 92))
    d.ellipse((cx - 32, cy - 42, cx + 32, cy + 32), fill=(255, 204, 96, 170))
    im = im.filter(ImageFilter.GaussianBlur(radius=15))
    dc = ImageDraw.Draw(im)
    dc.ellipse((cx - 16, cy - 22, cx + 16, cy + 16), fill=(255, 234, 168, 125))
    im = im.filter(ImageFilter.GaussianBlur(radius=5))
    return np.array(im)


def make_eye_glow(w: int, h: int) -> np.ndarray:
    """Subtle eerie pale-amber eye glint aligned directly to left (311.5, 526) & right (398, 532) pinpricks."""
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    for cx, cy, r_out, r_in in [(311, 526, 16, 8), (398, 532, 21, 11)]:
        d.ellipse((cx - r_out, cy - r_out, cx + r_out, cy + r_out), fill=(255, 198, 104, 115))
        d.ellipse((cx - r_in, cy - r_in, cx + r_in, cy + r_in), fill=(255, 234, 176, 188))
    im = im.filter(ImageFilter.GaussianBlur(radius=6))
    return np.array(im)


def _ribbon_poly(cx_arr: np.ndarray, cy_arr: np.ndarray, half_w_arr: np.ndarray, off_n: float = 0.0):
    tx = np.gradient(cx_arr)
    ty = np.gradient(cy_arr)
    ln = np.maximum(np.hypot(tx, ty), 1e-5)
    nx, ny = -ty / ln, tx / ln
    left = [(float(x + nx[i] * (half_w_arr[i] + off_n)), float(y + ny[i] * (half_w_arr[i] + off_n)))
            for i, (x, y) in enumerate(zip(cx_arr, cy_arr))]
    right = [(float(x - nx[i] * (half_w_arr[i] - off_n)), float(y - ny[i] * (half_w_arr[i] - off_n)))
             for i, (x, y) in enumerate(zip(cx_arr, cy_arr))][::-1]
    return left + right


def make_candle_smoke(w: int, h: int) -> np.ndarray:
    """Synthesize a crisp hand-painted matte-gouache curling grey-ochre smoke wisp rising from the charred
    wick at (706, 560) -> (708, 376). Hidden at rest; spawned the instant the candle snuffs out in `die`!"""
    rng = np.random.default_rng(512)
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)

    c_rim = (52, 54, 58, 206)       # restrained dark charcoal-slate gouache outline
    c_dk = (108, 106, 98, 214)      # cool ash-umber shadow body
    c_mid = (168, 162, 146, 224)    # warm parchment-grey gouache smoke
    c_hi = (214, 208, 188, 208)     # dry-brush pale ash-ochre highlight

    # Primary lazy S-curve smoke ribbon ascending from wick tip (706, 560)
    ts = np.linspace(0.0, 1.0, 68)
    xs = 706.0 - 15.0 * np.sin(ts * math.pi * 2.15) + 6.0 * (ts ** 1.4)
    ys = 560.0 - 178.0 * ts
    # Slender stem right off the wick, blooming into curled gouache bellies mid-height, tapering to wispy tail
    ws = (
        3.2 * (1.0 - ts)
        + 10.8 * np.sin(ts * math.pi) * (0.72 + 0.28 * np.sin(ts * math.pi * 3.0))
        + 4.5 * np.exp(-((ts - 0.72) / 0.14) ** 2)
    )
    ws *= (0.48 + 0.52 * np.clip(ts * 6.0, 0.0, 1.0)) * (1.0 - 0.78 * (ts ** 3.2))

    # Delicate side curl branching off upper-left bend
    ts2 = np.linspace(0.0, 1.0, 34)
    x2 = 694.0 - 20.0 * np.sin(ts2 * math.pi * 0.92) - 4.0 * ts2
    y2 = 488.0 - 66.0 * ts2 - 6.0 * np.cos(ts2 * math.pi)
    w2 = 5.4 * np.sin(ts2 * math.pi) * (1.0 - 0.35 * ts2) + 1.0
    d.polygon(_ribbon_poly(x2, y2, w2 + 1.8), fill=c_rim)
    d.polygon(_ribbon_poly(x2, y2, w2), fill=c_dk)
    d.polygon(_ribbon_poly(x2 + 1.0, y2 - 0.8, w2 * 0.55), fill=c_mid)

    # Secondary tiny right curl near upper crown
    ts3 = np.linspace(0.0, 1.0, 28)
    x3 = 718.0 + 16.0 * np.sin(ts3 * math.pi * 0.85) + 3.0 * ts3
    y3 = 446.0 - 48.0 * ts3
    w3 = 4.6 * np.sin(ts3 * math.pi) * (1.0 - 0.30 * ts3) + 0.8
    d.polygon(_ribbon_poly(x3, y3, w3 + 1.6), fill=c_rim)
    d.polygon(_ribbon_poly(x3, y3, w3), fill=c_mid)

    # Main ribbon layered matte-gouache blocking (rim -> shadow -> mid -> pale highlight)
    d.polygon(_ribbon_poly(xs, ys, ws + 2.1), fill=c_rim)
    d.polygon(_ribbon_poly(xs, ys, ws), fill=c_dk)
    d.polygon(_ribbon_poly(xs - 1.4, ys - 0.8, ws * 0.74), fill=c_mid)
    for a_i, b_i in [(8, 28), (32, 54)]:
        d.polygon(_ribbon_poly(xs[a_i:b_i] - 2.4, ys[a_i:b_i] - 1.2, ws[a_i:b_i] * 0.34), fill=c_hi)

    # Tiny detached gouache puff-curls drifting above top tip
    for px, py, rx, ry in [(704, 374, 5.5, 4.2), (722, 386, 4.2, 3.4), (686, 404, 3.8, 3.0)]:
        d.ellipse((px - rx - 1.5, py - ry - 1.5, px + rx + 1.5, py + ry + 1.5), fill=(54, 54, 56, 128))
        d.ellipse((px - rx, py - ry, px + rx, py + ry), fill=(156, 150, 134, 148))
        d.ellipse((px - rx * 0.6, py - ry * 0.6, px + rx * 0.25, py + ry * 0.25), fill=(202, 196, 176, 142))

    arr = np.array(im, dtype=np.float32)
    grain = cv2.GaussianBlur(rng.normal(0.0, 5.2, (h, w)).astype(np.float32), (3, 3), 0.8)
    arr[..., :3] = np.clip(arr[..., :3] + grain[..., None], 0.0, 255.0)
    # Soft vertical fade at very top tip & very base root
    yy_s = np.arange(h, dtype=np.float32)[:, None]
    fade_top = np.clip((yy_s - 360.0) / 56.0, 0.25, 1.0)
    fade_bot = np.clip((566.0 - yy_s) / 14.0, 0.0, 1.0)
    arr[..., 3] = cv2.GaussianBlur(arr[..., 3] * fade_top * fade_bot, (3, 3), 0.70)
    return np.clip(arr, 0.0, 255.0).astype(np.uint8)


def make_glaze_stream(w: int, h: int) -> np.ndarray:
    """Synthesize a rich matte-gouache golden-ochre pouring oil-glaze ribbon & droplets from spout (394, 322)."""
    rng = np.random.default_rng(777)
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)

    col_rim = (90, 56, 16, 248)      # crisp dark caramel gouache outline
    col_dark = (138, 96, 30, 250)    # deep honey-ochre underside
    col_mid = (192, 144, 50, 252)    # main golden-ochre oil glaze
    col_hi = (236, 198, 108, 246)    # smooth glossy-matte highlight streak
    col_spec = (250, 232, 174, 232)  # pale cream gouache catch-light

    # Smooth curved viscous pour arcing gently down from pitcher spout lip (394, 322) -> (326, 636)
    ts = np.linspace(0.0, 1.0, 80)
    xs = 394.0 - 68.0 * (ts ** 0.68) + 8.5 * np.sin(ts * math.pi * 2.1)
    ys = 322.0 + 314.0 * (ts ** 1.24)
    # Taper top neatly into spout lip, plump shoulder right outside spout, sinuous pulsing body, bulbous tip!
    ws = (
        18.5 * (0.54 + 0.46 * np.sin(np.clip(ts * 6.0, 0.0, math.pi * 0.5))) * np.exp(-ts * 1.85)
        + 9.2 * (1.0 - 0.25 * ts)
        + 8.0 * np.exp(-((ts - 0.94) / 0.08) ** 2)
        + 2.6 * np.sin(ts * math.pi * 5.0) * (1.0 - 0.5 * ts)
    )

    # Secondary wispy side trickle branching off upper pour
    ts2 = np.linspace(0.0, 1.0, 34)
    x2 = 384.0 - 44.0 * (ts2 ** 0.78)
    y2 = 342.0 + 188.0 * (ts2 ** 1.38)
    w2 = 5.4 * (1.0 - 0.48 * ts2) + 3.0 * np.exp(-((ts2 - 0.92) / 0.12) ** 2)
    d.polygon(_ribbon_poly(x2, y2, w2 + 2.2), fill=col_rim)
    d.polygon(_ribbon_poly(x2, y2, w2), fill=col_mid)
    d.polygon(_ribbon_poly(x2 - 1.2, y2 - 0.8, w2 * 0.42), fill=col_hi)

    # Main oil-glaze ribbon
    d.polygon(_ribbon_poly(xs, ys, ws + 2.8), fill=col_rim)
    d.polygon(_ribbon_poly(xs, ys, ws + 0.2), fill=col_dark)
    d.polygon(_ribbon_poly(xs - 1.2, ys - 0.8, ws * 0.78), fill=col_mid)
    d.polygon(_ribbon_poly(xs - 3.2, ys - 1.5, ws * 0.38), fill=col_hi)
    for a_i, b_i in [(5, 24), (30, 50), (58, 74)]:
        d.polygon(_ribbon_poly(xs[a_i:b_i] - 3.8, ys[a_i:b_i] - 1.8, ws[a_i:b_i] * 0.18), fill=col_spec)

    # Rounded bulbous bottom teardrop cap
    tx_e, ty_e = float(xs[-1]), float(ys[-1])
    d.ellipse((tx_e - 15, ty_e - 16, tx_e + 15, ty_e + 19), fill=col_rim)
    d.ellipse((tx_e - 12, ty_e - 13, tx_e + 12, ty_e + 15), fill=col_mid)
    d.ellipse((tx_e - 6, ty_e - 8, tx_e + 2, ty_e + 5), fill=col_spec)

    # Teardrop detached golden oil droplets trailing the pour
    drops = [
        (356, 558, 6.4, 11.2),
        (362, 444, 7.2, 12.2),
        (304, 540, 5.8, 9.8),
        (352, 622, 5.4, 9.0),
        (312, 668, 9.0, 14.8),
        (338, 688, 5.6, 8.8),
    ]
    for dx, dy, rx, ry in drops:
        ang = np.linspace(0.0, math.tau, 24, endpoint=False)
        px = dx + rx * np.sin(ang) * (0.78 + 0.28 * np.cos(ang))
        py = dy - ry * np.cos(ang)
        pts_o = [(float(dx + (x - dx) * 1.28), float(dy + (y - dy) * 1.22)) for x, y in zip(px, py)]
        pts_m = [(float(x), float(y)) for x, y in zip(px, py)]
        d.polygon(pts_o, fill=col_rim)
        d.polygon(pts_m, fill=col_mid)
        d.ellipse((dx - rx * 0.55, dy - ry * 0.25, dx + rx * 0.1, dy + ry * 0.45), fill=col_spec)

    arr = np.array(im, dtype=np.float32)
    grain = cv2.GaussianBlur(rng.normal(0.0, 4.8, (h, w)).astype(np.float32), (3, 3), 0.7)
    arr[..., :3] = np.clip(arr[..., :3] + grain[..., None], 0.0, 255.0)
    arr[..., 3] = cv2.GaussianBlur(arr[..., 3], (3, 3), 0.65)
    return arr.astype(np.uint8)


def make_pigment_spit(w: int, h: int) -> np.ndarray:
    """Synthesize organic hand-painted matte gouache crimson-plum & ochre paint whip/splatter from skull mouth (334, 588)."""
    rng = np.random.default_rng(919)
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx, cy = 334.0, 588.0

    c_plum_rim = (56, 20, 29, 246)
    c_plum_dk = (92, 34, 46, 248)
    c_plum_mid = (142, 58, 68, 250)
    c_plum_hi = (188, 96, 102, 230)
    c_och_rim = (76, 48, 16, 244)
    c_och_mid = (184, 134, 52, 248)
    c_och_hi = (232, 190, 102, 232)

    # Curved organic paint ribbons spraying boldly forward-left (-x) with gravity arc (NO mechanical hub/spokes!)
    ribbons = [
        # (dx_end, dy_end, bend_y, w_start, w_mid, w_tip, is_plum)
        (-192.0,  -8.0, -24.0, 15.0, 19.0, 5.5, True),   # primary upper-mid crimson whip
        (-176.0,  42.0, -14.0, 12.0, 15.0, 4.5, True),   # lower crimson ribbon
        (-168.0, -48.0, -20.0, 10.0, 12.0, 3.8, False),  # sickly-ochre top lash
        (-146.0,  78.0,   6.0,  8.5, 10.0, 3.4, False),  # ochre drooping under-splash
        (-132.0, -82.0, -16.0,  7.0,  7.5, 2.8, True),   # high plum flick
        (-124.0,  16.0,  -6.0, 11.0, 14.0, 4.2, False),  # center ochre core splash
    ]
    ts = np.linspace(0.0, 1.0, 42)
    for dxe, dye, bend, w0, wm, wt, is_plum in ribbons:
        xs = cx + dxe * (ts ** 0.88)
        ys = cy + dye * ts + bend * np.sin(ts * math.pi)
        wobble = 1.0 + 0.22 * np.sin(ts * math.pi * 4.0 + dxe * 0.05)
        ws = (w0 * (1.0 - ts) ** 1.4 + wm * np.sin(ts * math.pi) + wt * ts) * wobble
        # Fade pinch right near origin & bulbous droplet head near tip
        ws *= (0.45 + 0.55 * np.clip(ts * 5.0, 0.0, 1.0))
        ws += (wt * 1.15) * np.exp(-((ts - 0.93) / 0.07) ** 2)
        if is_plum:
            d.polygon(_ribbon_poly(xs, ys, ws + 2.6), fill=c_plum_rim)
            d.polygon(_ribbon_poly(xs, ys, ws), fill=c_plum_dk)
            d.polygon(_ribbon_poly(xs - 1.0, ys - 1.5, ws * 0.72), fill=c_plum_mid)
            d.polygon(_ribbon_poly(xs - 2.0, ys - 2.6, ws * 0.30), fill=c_plum_hi)
        else:
            d.polygon(_ribbon_poly(xs, ys, ws + 2.4), fill=c_och_rim)
            d.polygon(_ribbon_poly(xs, ys, ws), fill=c_och_mid)
            d.polygon(_ribbon_poly(xs - 1.4, ys - 2.0, ws * 0.38), fill=c_och_hi)

    # Organic hand-painted teardrop splatters oriented along flight velocity vector!
    for _ in range(26):
        ang = math.radians(rng.uniform(132.0, 224.0))
        dist = rng.uniform(76.0, 224.0)
        rx = rng.uniform(7.5, 16.5)   # elongated along flight direction
        ry = rng.uniform(3.8, 8.2)
        dx = cx + math.cos(ang) * dist
        dy = cy + math.sin(ang) * dist + 14.0 * ((dist / 224.0) ** 2)
        ca, sa = math.cos(ang), math.sin(ang)
        th = np.linspace(0.0, math.tau, 18, endpoint=False)
        # Teardrop elongated along local +x (flight direction), pinched tail toward -x (mouth)
        lx = rx * np.cos(th)
        ly = ry * np.sin(th) * (0.72 + 0.34 * np.cos(th))
        pts_o = [(float(dx + (x * 1.24 * ca - y * 1.32 * sa)), float(dy + (x * 1.24 * sa + y * 1.32 * ca)))
                 for x, y in zip(lx, ly)]
        pts_m = [(float(dx + (x * ca - y * sa)), float(dy + (x * sa + y * ca)))
                 for x, y in zip(lx, ly)]
        is_p = rng.random() > 0.38
        rim = c_plum_rim if is_p else c_och_rim
        mid = c_plum_mid if is_p else c_och_mid
        hi = c_plum_hi if is_p else c_och_hi
        d.polygon(pts_o, fill=rim)
        d.polygon(pts_m, fill=mid)
        hx, hy = dx + rx * 0.25 * ca, dy + rx * 0.25 * sa - ry * 0.22
        d.ellipse((hx - ry * 0.42, hy - ry * 0.32, hx + ry * 0.42, hy + ry * 0.32), fill=hi)

    # Irregular chunky matte gouache paper grain (zero soft neon blur!)
    arr = np.array(im, dtype=np.float32)
    grain = cv2.GaussianBlur(rng.normal(0.0, 7.2, (h, w)).astype(np.float32), (3, 3), 0.7)
    arr[..., :3] = np.clip(arr[..., :3] + grain[..., None], 0.0, 255.0)
    arr[..., 3] = cv2.GaussianBlur(arr[..., 3], (3, 3), 0.65)
    return arr.astype(np.uint8)


def main() -> None:
    for old_png in PARTS.glob('*.png'):
        old_png.unlink()

    src_raw = np.array(Image.open(SRC).convert('RGBA'))
    # Clean 1px white-matted outer alpha fringe strictly on our in-memory working copy (SRC is NEVER modified!)
    src = _defringe_outer(src_raw)
    h, w = src.shape[:2]
    alpha_ok = src[..., 3] > 6
    r = src[..., 0].astype(np.float32)
    g = src[..., 1].astype(np.float32)
    b = src[..., 2].astype(np.float32)
    lum = 0.299 * r + 0.587 * g + 0.114 * b

    is_slate_bg = alpha_ok & (b >= r - 4.0) & (r < 92.0) & (g < 104.0) & (b < 114.0)

    # ------------------------------------------------------------------
    # 1. Hanging Paint Drips (`paint_drip_gold` & `paint_drip_plum`)
    # ------------------------------------------------------------------
    m_drip_gold = alpha_ok & poly_mask(w, h, [
        (338, 780), (358, 783), (382, 788), (402, 795), (416, 800),
        (418, 906), (336, 906),
    ])
    paint_drip_gold = _soft_cutout(src, m_drip_gold, aa_sigma=0.50)
    # Remove any 1px pale background matting fringe strictly on outer border of drips
    gd_edge = (cv2.dilate((paint_drip_gold[..., 3] < 180).astype(np.uint8), np.ones((3, 3), np.uint8)) > 0) & (paint_drip_gold[..., 3] > 0)
    gd_pale = gd_edge & (0.299 * paint_drip_gold[..., 0] + 0.587 * paint_drip_gold[..., 1] + 0.114 * paint_drip_gold[..., 2] > 155)
    paint_drip_gold[gd_pale, :3] = (96, 68, 24)
    ext_gd = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(ext_gd).polygon(
        [(342, 756), (406, 764), (408, 798), (344, 788)], fill=(154, 114, 46, 255)
    )
    paint_drip_gold = fill_behind_only(paint_drip_gold, np.array(ext_gd))

    m_drip_plum = alpha_ok & poly_mask(w, h, [
        (572, 801), (598, 802), (622, 805), (644, 811),
        (644, 932), (572, 932),
    ])
    paint_drip_plum = _soft_cutout(src, m_drip_plum, aa_sigma=0.50)
    pd_edge = (cv2.dilate((paint_drip_plum[..., 3] < 180).astype(np.uint8), np.ones((3, 3), np.uint8)) > 0) & (paint_drip_plum[..., 3] > 0)
    pd_pale = pd_edge & (0.299 * paint_drip_plum[..., 0] + 0.587 * paint_drip_plum[..., 1] + 0.114 * paint_drip_plum[..., 2] > 115)
    paint_drip_plum[pd_pale, :3] = (62, 32, 42)
    ext_pd = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(ext_pd).polygon(
        [(574, 776), (640, 782), (640, 814), (574, 806)], fill=(108, 60, 72, 255)
    )
    paint_drip_plum = fill_behind_only(paint_drip_plum, np.array(ext_pd))

    # ------------------------------------------------------------------
    # 2. Candle Flame (`candle_flame`) & Wax Candle (`candle_body`)
    #    - `candle_flame` sits BEHIND `candle_body` with the dark wick notch cleanly filled warm gold.
    #    - `candle_body` wick above y=576 keeps ONLY dark charred wick pixels (zero yellow halo on die!).
    # ------------------------------------------------------------------
    roi_flame = poly_mask(w, h, [
        (682, 502), (732, 502), (730, 574), (684, 574),
    ])
    m_flame_raw = roi_flame & (r > 160.0) & (g > 100.0) & ((r - b) > 70.0)
    m_flame_closed = _fill_holes(_clean_cc(
        cv2.morphologyEx(m_flame_raw.astype(np.uint8) * 255, cv2.MORPH_CLOSE,
                         cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9))) > 127,
        keep_largest=True,
    ))
    candle_flame = _soft_cutout(src, m_flame_closed, aa_sigma=0.55)
    wick_notch = m_flame_closed & poly_mask(w, h, [
        (701, 554), (711, 554), (711, 575), (701, 575),
    ]) & (lum < 168.0)
    if wick_notch.any():
        wick_dil = cv2.dilate(wick_notch.astype(np.uint8) * 255, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5)))
        in_bgr = cv2.inpaint(
            cv2.cvtColor(candle_flame[..., :3], cv2.COLOR_RGB2BGR), wick_dil, 5, cv2.INPAINT_TELEA
        )
        in_rgb = cv2.cvtColor(in_bgr, cv2.COLOR_BGR2RGB)
        m_w = (wick_dil > 0) & m_flame_closed
        candle_flame[m_w, :3] = in_rgb[m_w]

    m_candle_wax_base = alpha_ok & poly_mask(w, h, [
        (702, 576), (710, 576),
        (724, 572), (732, 576), (733, 594), (728, 616), (734, 636),
        (731, 646), (724, 648), (725, 678), (734, 696), (736, 718),
        (728, 728), (726, 764), (721, 769), (716, 764), (715, 738),
        (704, 728), (682, 724), (664, 718), (645, 718), (640, 712),
        (648, 704), (668, 698), (677, 686), (681, 650), (674, 642),
        (675, 628), (681, 608), (679, 588), (688, 578),
    ])
    # Strictly dark charred wick sticking up into flame (NO bright yellow flame fringe pixels!)
    yy_g, xx_g = np.mgrid[0:h, 0:w]
    m_wick_charred = (xx_g >= 704) & (xx_g <= 709) & (yy_g >= 557) & (yy_g <= 578) & (lum < 122.0)
    m_candle_wax = m_candle_wax_base | m_wick_charred
    candle_body = _soft_cutout(src, m_candle_wax, aa_sigma=0.55)

    # ------------------------------------------------------------------
    # 3. Bronze/Verdigris Pitcher (`pitcher.png`)
    # ------------------------------------------------------------------
    m_pitcher_poly = poly_mask(w, h, [
        (542, 240), (566, 214), (596, 212), (626, 224), (648, 250),
        (660, 286), (662, 330), (656, 368), (671, 384), (676, 396),
        (662, 408), (656, 424),
        (672, 466), (672, 504), (672, 514), (688, 518), (688, 534),
        (666, 560), (632, 584), (596, 594), (576, 590), (576, 572),
        (560, 560), (528, 545), (502, 523), (484, 496), (481, 456),
        (483, 418), (470, 396), (446, 368), (418, 354),
        (404, 356), (404, 382), (394, 386), (384, 372), (386, 342),
        (381, 322), (390, 304), (424, 286), (464, 270), (504, 256), (528, 252),
    ])
    m_handle_hole = poly_mask(w, h, [
        (564, 248), (586, 232), (608, 238), (628, 260), (638, 294),
        (638, 336), (632, 374), (618, 376), (594, 362), (566, 330), (554, 282),
    ])
    handle_hole_strict = m_handle_hole & (is_slate_bg | ((b >= r - 2.0) & (lum < 78.0)))
    pitcher_not_bg = m_pitcher_poly & (~is_slate_bg) & (~handle_hole_strict)
    pitcher_rim = cv2.dilate(
        pitcher_not_bg.astype(np.uint8) * 255, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5))
    ) > 127
    m_pitcher = alpha_ok & m_pitcher_poly & pitcher_rim & (~handle_hole_strict)
    m_pitcher = _clean_cc(m_pitcher, keep_largest=True)
    skull_bright_guard = (r > 135.0) & (g > 125.0) & (b > 105.0) & (xx_g < 486) & (yy_g > 400)
    m_pitcher &= (~skull_bright_guard)
    pitcher = _soft_cutout(src, m_pitcher, aa_sigma=0.55)

    # ------------------------------------------------------------------
    # 4. Right Crimson Pomegranate (`fruit_right.png`)
    # ------------------------------------------------------------------
    m_fruit_right = alpha_ok & poly_mask(w, h, [
        (468, 572), (484, 569), (492, 555), (500, 565), (509, 556),
        (519, 554), (519, 574), (524, 585),
        (545, 588), (567, 602), (583, 624), (588, 654), (584, 682),
        (568, 706), (544, 720), (516, 725), (488, 720), (464, 704),
        (449, 680), (443, 652), (445, 624), (455, 602), (469, 588), (475, 582),
    ])
    fruit_right = _soft_cutout(src, m_fruit_right, aa_sigma=0.55)

    # ------------------------------------------------------------------
    # 5. Chalky-Ivory Skull (`skull_cranium.png`) & Separate Glowing Eyes (`skull_eyes.png`)
    # ------------------------------------------------------------------
    k3 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3))
    fr_guard = cv2.dilate(m_fruit_right.astype(np.uint8) * 255, k3) > 127
    pt_guard = cv2.dilate(m_pitcher.astype(np.uint8) * 255, k3) > 127

    m_skull_poly = poly_mask(w, h, [
        (286, 514), (294, 480), (308, 450), (334, 420), (370, 402),
        (408, 396), (446, 404), (476, 418),
        (488, 496), (518, 536), (526, 554), (516, 568), (482, 572),
        (454, 586), (424, 602), (402, 606), (394, 622), (384, 636),
        (372, 638), (366, 630), (360, 643), (348, 645), (342, 634),
        (334, 644), (322, 643), (316, 636), (306, 638), (300, 624),
        (304, 602), (298, 594), (284, 588), (278, 570), (282, 550), (288, 534),
    ])
    # Trim 1px away from fruit_right and pitcher so ZERO crimson crown or dark bronze sliver clings to skull!
    m_skull = alpha_ok & m_skull_poly & (~pt_guard) & (~fr_guard)
    m_skull &= (~(is_slate_bg & (yy_g < 495)))
    # Also exclude any residual reddish crown rim pixel (R - G > 28) near bottom-right
    m_skull &= (~(((r - g) > 26.0) & (xx_g > 460) & (yy_g > 542)))
    m_skull = _clean_cc(m_skull, keep_largest=True)
    skull_arr = _soft_cutout(src, m_skull, aa_sigma=0.55)

    # Seamless cool-taupe back-right cranium extension BEHIND pitcher belly & fruit_right crown (zero seam hairline!)
    # Soften 4px dark pitcher-contact outline along skull's back-right cut so exposing it in `cast`/`die` is spotless.
    pt_seam = (cv2.dilate(m_pitcher.astype(np.uint8) * 255, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (11, 11))) > 127)
    sk_back_seam = m_skull & pt_seam & (xx_g >= 462) & (yy_g >= 412) & (yy_g <= 562)
    if sk_back_seam.any():
        sm_w = cv2.GaussianBlur(sk_back_seam.astype(np.float32), (7, 7), 1.6) * (skull_arr[..., 3].astype(np.float32) / 255.0)
        dark_pix = np.clip((145.0 - lum) / 70.0, 0.0, 1.0)
        blend_s = np.clip(sm_w * dark_pix * 0.92, 0.0, 1.0)
        taupe_fill = np.array([154.0, 144.0, 122.0], dtype=np.float32)
        sr = skull_arr[..., :3].astype(np.float32)
        skull_arr[..., :3] = np.clip(sr * (1.0 - blend_s[..., None]) + taupe_fill * blend_s[..., None], 0, 255).astype(np.uint8)

    ext_sk_back = _paint_extension_ellipse(
        w, h, center=(456.0, 494.0), rx=68.0, ry=82.0, angle_deg=-6.0,
        rgb_mid=(162, 152, 130), rgb_dark=(122, 112, 92), rgb_rim=(56, 48, 36),
        rim_weight=0.72, seed=31,
    )
    ext_sk_clip = poly_mask(w, h, [
        (444, 412), (528, 434), (532, 574), (464, 582), (444, 554),
    ])
    ext_sk_back[~ext_sk_clip] = 0
    skull_arr = fill_behind_only(skull_arr, ext_sk_back)

    skull_cranium, skull_eyes = extract_skull_eyes_and_sockets(skull_arr, src)

    # ------------------------------------------------------------------
    # 6. Center Weathered Ochre Pear (`pear.png`)
    # ------------------------------------------------------------------
    sk_guard = cv2.dilate(m_skull.astype(np.uint8) * 255, k3) > 127
    m_pear_poly = poly_mask(w, h, [
        (368, 636), (400, 603), (432, 599), (455, 610), (463, 650),
        (464, 694), (446, 718), (414, 738), (382, 748),
        (366, 746), (360, 756), (355, 766), (346, 764), (348, 746), (354, 736),
        (340, 728), (336, 706), (348, 676), (364, 646),
    ])
    m_pear = alpha_ok & m_pear_poly & (~sk_guard) & (~fr_guard)
    # Exclude pale bone-ivory edge bleed near teeth
    m_pear &= (~((b > 110.0) & (yy_g < 646)))
    pear = _soft_cutout(src, m_pear, aa_sigma=0.55)

    # Tight, naturally tapered dark-ochre pear shoulder behind skull jaw & fruit_right (matching hero speckles!)
    ext_pear = _paint_extension_ellipse(
        w, h, center=(422.0, 646.0), rx=42.0, ry=47.0, angle_deg=30.0,
        rgb_mid=(146, 108, 46), rgb_dark=(86, 56, 22), rgb_rim=(44, 28, 12),
        rim_weight=0.82, seed=43,
    )
    rng_p = np.random.default_rng(430)
    p_sp = cv2.GaussianBlur(rng_p.normal(0.0, 1.0, (h, w)).astype(np.float32), (3, 3), 0.7)
    sp_on = (ext_pear[..., 3] > 140) & (p_sp > 1.05)
    ext_pear[sp_on, :3] = np.clip(ext_pear[sp_on, :3].astype(np.float32) * 0.62, 18, 255).astype(np.uint8)
    ext_pear_clip = poly_mask(w, h, [
        (372, 594), (464, 598), (466, 696), (368, 658),
    ])
    ext_pear[~ext_pear_clip] = 0
    pear = fill_behind_only(pear, ext_pear)

    # ------------------------------------------------------------------
    # 7. Left Bruised Crimson Pomegranate (`fruit_left.png`)
    # ------------------------------------------------------------------
    m_fruit_left_poly = poly_mask(w, h, [
        (212, 606), (222, 594), (220, 584), (232, 582), (234, 568),
        (246, 582), (258, 574), (278, 568), (298, 578),
        (316, 616), (342, 636), (343, 658), (332, 678), (308, 692),
        (280, 695), (252, 686), (234, 666), (224, 640), (226, 618), (218, 612),
    ])
    m_fruit_left = alpha_ok & m_fruit_left_poly & (~sk_guard) & (~m_pear)
    # Trim any pale ochre speck right on x >= 341
    m_fruit_left &= (~((xx_g >= 340) & (r > 130) & (g > 90)))
    fruit_left = _soft_cutout(src, m_fruit_left, aa_sigma=0.55)

    ext_fl = _paint_extension_ellipse(
        w, h, center=(286.0, 632.0), rx=55.0, ry=57.0, angle_deg=0.0,
        rgb_mid=(116, 56, 62), rgb_dark=(66, 30, 38), rgb_rim=(36, 16, 22),
        rim_weight=0.65, seed=57,
    )
    ext_fl_clip = poly_mask(w, h, [
        (274, 574), (342, 582), (342, 668), (274, 668),
    ])
    ext_fl[~ext_fl_clip] = 0
    fruit_left = fill_behind_only(fruit_left, ext_fl)

    # ------------------------------------------------------------------
    # 8. TRUE SHADOWBOX DEPTH SPLIT:
    #    - `frame_canvas_bg.png`: Oversized (+34px tucked behind gold bezel) recessed dark Prussian-slate
    #      baroque canvas backdrop for genuine inverse 2.5D parallax behind floating/tumbling props!
    #      Preserves real unobscured hero brushstrokes inside CANVAS_QUAD (MAE <= 2.0!) and cleanly
    #      replaces ALL prop silhouettes + shadows + the dark smudge at (538, 567).
    #    - `frame_rim_front.png`: Hollowed-out carved tarnished-gold frame bezel (transparent interior
    #      along CANVAS_QUAD) acting as a real 3D shadowbox window mask, with all 5 prop-overlap gold
    #      molding strips seamlessly reconstructed from clean unshadowed flanking gold!
    # ------------------------------------------------------------------
    m_frame = alpha_ok & (~m_drip_gold) & (~m_drip_plum)
    frame_full = np.zeros_like(src)
    frame_full[m_frame] = src[m_frame]

    canvas_backing = make_clean_canvas_backing(src)
    m_canvas_quad = poly_mask(w, h, [tuple(p) for p in CANVAS_QUAD])

    # Union of all foreground props inside canvas + pitcher handle shadow + center-lower triangle smudge (538, 567)
    m_all_props = m_pitcher | m_skull | m_fruit_left | m_pear | m_fruit_right | m_candle_wax | m_flame_closed
    m_prop_shadows = (
        poly_mask(w, h, [
            (540, 265), (656, 270), (672, 360), (664, 420), (540, 410),
        ])
        | poly_mask(w, h, [
            (484, 496), (696, 510), (696, 698), (470, 695),
        ])
    )
    k_prop = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (17, 17))
    m_canvas_replace = (
        (cv2.dilate(m_all_props.astype(np.uint8) * 255, k_prop) > 127) | m_prop_shadows
    ) & m_canvas_quad
    c_blend = cv2.GaussianBlur(m_canvas_replace.astype(np.float32), (27, 27), 7.0) * m_canvas_quad.astype(np.float32)
    c_blend = np.maximum(c_blend, ((m_all_props | m_prop_shadows) & m_canvas_quad).astype(np.float32))
    c_blend = cv2.GaussianBlur(c_blend, (5, 5), 1.1) * m_canvas_quad.astype(np.float32)

    # Expand CANVAS_QUAD outward by ~34px on every side (safely clipped >= 26px inside outer gold frame wall!)
    k_exp = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (69, 69))
    k_safe = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (53, 53))
    m_frame_safe = cv2.erode((src[..., 3] > 210).astype(np.uint8) * 255, k_safe) > 127
    m_canvas_oversize = (cv2.dilate(m_canvas_quad.astype(np.uint8) * 255, k_exp) > 127) & m_frame_safe

    # Build `frame_canvas_bg`: exact hero unobscured canvas inside CANVAS_QUAD, spotless canvas_backing across
    # prop silhouettes & smoothly into the +34px margin tucked behind the gold bezel!
    m_inner_erode = cv2.erode(m_canvas_quad.astype(np.uint8) * 255, np.ones((5, 5), np.uint8)) > 127
    keep_hero = cv2.GaussianBlur(m_inner_erode.astype(np.float32), (7, 7), 1.6) * (1.0 - c_blend)
    bg_rgb = (
        canvas_backing.astype(np.float32) * (1.0 - keep_hero[..., None])
        + src[..., :3].astype(np.float32) * keep_hero[..., None]
    )
    frame_canvas_bg = np.zeros_like(src)
    frame_canvas_bg[m_canvas_oversize, :3] = np.clip(bg_rgb[m_canvas_oversize], 0.0, 255.0).astype(np.uint8)
    frame_canvas_bg[m_canvas_oversize, 3] = 255

    # Build `frame_rim_front`: gold molding with all 5 overlap strips reconstructed, then hollow interior window!
    fb_rgb = frame_full[..., :3].astype(np.float32)
    fb_rgb = fb_rgb * (1.0 - c_blend[..., None]) + canvas_backing.astype(np.float32) * c_blend[..., None]
    frame_full[..., :3] = np.clip(fb_rgb, 0.0, 255.0).astype(np.uint8)

    # Reconstruct the 5 gold-frame molding strips using CLEAN unshadowed flanking gold references!
    k7 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9))
    not_canvas = (~m_canvas_quad) & m_frame

    # B1. Top gold bevel behind pitcher handle (x=532..608, y=208..252), slope dy/dx = -0.114
    m_ov_handle = (cv2.dilate(m_pitcher.astype(np.uint8) * 255, k7) > 127) & not_canvas & (yy_g < 270)
    frame_full[..., :3] = _interp_sloped_molding_h(
        frame_full[..., :3], m_ov_handle, x_left=(504, 524), x_right=(618, 638),
        slope_dy_dx=-0.114, x_ref=570.0, seed=101,
    )

    # B2. Left gold inner molding behind fruit_left (x=210..268, y=560..692), slope dx/dy = -0.094
    m_ov_fl = (cv2.dilate(m_fruit_left.astype(np.uint8) * 255, k7) > 127) & not_canvas
    frame_full[..., :3] = _interp_sloped_molding_v(
        frame_full[..., :3], m_ov_fl, y_top=(526, 552), y_bot=(694, 706),
        slope_dx_dy=-0.094, y_ref=628.0, seed=102,
    )

    # B3+B4. Bottom gold inner ledge & carved front face behind pear (incl. its cast shadow!) & fruit_right
    m_pear_shadow = poly_mask(w, h, [
        (332, 682), (464, 686), (466, 742), (420, 760), (376, 764), (340, 770), (332, 740),
    ])
    m_ov_bot_mid = (
        (cv2.dilate((m_pear | m_fruit_right).astype(np.uint8) * 255, k7) > 127) | m_pear_shadow
    ) & not_canvas & (yy_g >= 680) & (yy_g <= 772)
    frame_full[..., :3] = _interp_sloped_molding_h(
        frame_full[..., :3], m_ov_bot_mid, x_left=(276, 312), x_right=(598, 632),
        slope_dy_dx=0.055, x_ref=455.0, seed=103,
    )

    # B5. Bottom-right gold ledge & carved face behind candle wax foot & drip (x=638..742, y=696..774)
    m_ov_cnd = (cv2.dilate(m_candle_wax.astype(np.uint8) * 255, k7) > 127) & not_canvas
    frame_full[..., :3] = _interp_sloped_molding_h(
        frame_full[..., :3], m_ov_cnd, x_left=(602, 632), x_right=(746, 764),
        slope_dy_dx=0.055, x_ref=690.0, seed=105,
    )

    # Hollow out the interior canvas opening cleanly (1px eroded so dark inner bevel lip stays crisp on rim!)
    m_hole = cv2.erode(m_canvas_quad.astype(np.uint8) * 255, np.ones((3, 3), np.uint8)) > 127
    hole_a = cv2.GaussianBlur(m_hole.astype(np.float32), (3, 3), 0.60)
    hole_a = np.clip((hole_a - 0.08) / 0.84, 0.0, 1.0)
    frame_rim_front = frame_full.copy()
    outer_a = np.where(m_frame, src[..., 3].astype(np.float32), 0.0)
    rim_a = outer_a * (1.0 - hole_a)
    frame_rim_front[..., 3] = np.clip(rim_a, 0.0, 255.0).astype(np.uint8)
    frame_rim_front[frame_rim_front[..., 3] <= 2, :3] = 0

    # ------------------------------------------------------------------
    # 9. Ground Shadow (symmetric ellipse centered at ORIGIN=(512, 1015) -> Spine y=0),
    #    Restrained Additive Glows, & Hand-Painted Matte Gouache VFX
    # ------------------------------------------------------------------
    sh_h = 1080
    sh_im = Image.new('RGBA', (w, sh_h), (0, 0, 0, 0))
    ImageDraw.Draw(sh_im).ellipse((302, 988, 722, 1042), fill=(20, 17, 15, 148))
    sh_im = sh_im.filter(ImageFilter.GaussianBlur(radius=16))
    ground_shadow = np.array(sh_im)

    flame_glow = make_flame_glow(w, h)
    eye_glow = make_eye_glow(w, h)
    candle_smoke = make_candle_smoke(w, h)
    glaze_stream = make_glaze_stream(w, h)
    pigment_spit = make_pigment_spit(w, h)

    # ------------------------------------------------------------------
    # 10. Save all 18 parts + meta.json
    # ------------------------------------------------------------------
    meta: dict[str, dict[str, int]] = {}
    ordered_parts = [
        ('ground_shadow', ground_shadow),
        ('paint_drip_gold', paint_drip_gold),
        ('paint_drip_plum', paint_drip_plum),
        ('frame_canvas_bg', frame_canvas_bg),
        ('frame_rim_front', frame_rim_front),
        ('fruit_left', fruit_left),
        ('pear', pear),
        ('skull_cranium', skull_cranium),
        ('skull_eyes', skull_eyes),
        ('eye_glow', eye_glow),
        ('fruit_right', fruit_right),
        ('candle_flame', candle_flame),
        ('candle_smoke', candle_smoke),
        ('candle_body', candle_body),
        ('flame_glow', flame_glow),
        ('pitcher', pitcher),
        ('glaze_stream', glaze_stream),
        ('pigment_spit', pigment_spit),
    ]
    for pname, arr in ordered_parts:
        save_part(pname, arr, meta)

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Extracted {len(meta)} still_life_frame parts -> {PARTS}')

    # ------------------------------------------------------------------
    # 11. Rest Reconstruction Pixel-Fidelity Audit (vs unmodified raw hero!)
    # ------------------------------------------------------------------
    part_map = dict(ordered_parts)

    def compose_stack(names: list[str]) -> Image.Image:
        canvas = np.zeros((h, w, 4), dtype=np.uint8)
        for n in names:
            arr = part_map[n]
            if arr.shape[0] > h:
                arr = arr[:h, :w]
            canvas = alpha_over(canvas, arr)
        return Image.fromarray(canvas, 'RGBA')

    rest_stack = [
        'paint_drip_gold', 'paint_drip_plum', 'frame_canvas_bg', 'frame_rim_front',
        'fruit_left', 'pear', 'skull_cranium', 'skull_eyes', 'fruit_right',
        'candle_flame', 'candle_body', 'pitcher',
    ]
    recon_rest = compose_stack(rest_stack)
    recon_empty_frame = compose_stack(['paint_drip_gold', 'paint_drip_plum', 'frame_canvas_bg', 'frame_rim_front'])
    recon_dead_props = compose_stack([
        'paint_drip_gold', 'paint_drip_plum', 'frame_canvas_bg', 'frame_rim_front',
        'fruit_left', 'pear', 'skull_cranium', 'fruit_right', 'candle_smoke', 'candle_body', 'pitcher',
    ])
    recon_vfx_preview = compose_stack(rest_stack + ['glaze_stream', 'pigment_spit'])

    rf = np.array(recon_rest, dtype=np.float32)
    sf = src_raw.astype(np.float32)
    fg_mask = sf[..., 3] > 200
    mae = float(np.mean(np.abs(rf[fg_mask, :3] - sf[fg_mask, :3])))
    assert mae <= 2.4, f'Rest reconstruction MAE {mae:.3f} exceeds 2.4!'
    print(f'Rest reconstruction RGB MAE vs raw hero = {mae:.3f} (PASS: <= 2.4; 0 = pixel exact)')

    TW, TH = 340, 340
    sheet = Image.new('RGB', (TW * 5, TH * 5), (24, 28, 36))
    dr = ImageDraw.Draw(sheet)

    def paste_fit(img_rgba: Image.Image, col_i: int, row_i: int, label: str, bg=(34, 38, 48)) -> None:
        x0, y0 = col_i * TW, row_i * TH
        tile = Image.new('RGBA', (TW, TH), (*bg, 255))
        scale = min((TW - 24) / max(img_rgba.width, 1), (TH - 42) / max(img_rgba.height, 1))
        nw, nh = max(1, int(round(img_rgba.width * scale))), max(1, int(round(img_rgba.height * scale)))
        resized = img_rgba.resize((nw, nh), Image.LANCZOS)
        tile.alpha_composite(resized, ((TW - nw) // 2, 32 + (TH - 36 - nh) // 2))
        sheet.paste(tile.convert('RGB'), (x0, y0))
        dr.rectangle((x0 + 4, y0 + 4, x0 + TW - 4, y0 + 28), fill=(16, 19, 25))
        dr.text((x0 + 10, y0 + 10), label, fill=(250, 232, 165))
        dr.rectangle((x0, y0, x0 + TW - 1, y0 + TH - 1), outline=(62, 68, 82))

    crop_box = (140, 90, 885, 955)
    paste_fit(Image.fromarray(src_raw, 'RGBA').crop(crop_box), 0, 0, 'SOURCE HERO (Left 3/4)')
    paste_fit(recon_rest.crop(crop_box), 1, 0, f'RECON REST (MAE {mae:.2f})')
    paste_fit(recon_empty_frame.crop(crop_box), 2, 0, 'EMPTY FRAME BACKING')
    paste_fit(recon_dead_props.crop(crop_box), 3, 0, 'EXTINGUISHED (+ Smoke Wisp)')
    paste_fit(recon_vfx_preview.crop((100, 90, 885, 955)), 4, 0, 'VFX PREVIEW (Glaze + Spit)')

    for idx, (pname, _) in enumerate(ordered_parts):
        r_i = 1 + idx // 5
        c_i = idx % 5
        if r_i >= 5:
            break
        pim = Image.open(PARTS / f'{pname}.png').convert('RGBA')
        info = meta[pname]
        paste_fit(pim, c_i, r_i, f'{pname} ({info["w"]}x{info["h"]})')

    out_sheet = OUT / 'parts_sheet.png'
    sheet.save(out_sheet)
    print(f'Saved audit sheet -> {out_sheet}')


if __name__ == '__main__':
    main()
