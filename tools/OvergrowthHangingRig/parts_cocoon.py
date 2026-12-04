"""Precision anatomical part extraction & hand-painted asset pack for `hanging_cocoon` (倒悬茧).

Produces clean RGBA parts + `meta.json` inside `parts/hanging_cocoon/`:
  1. Multi-segment hanging stem + rounded crown shell (fortified for ±26° pendulum swings):
     - `stem_hook`          : bridged continuous upper silk hook (y ~ 44..210)
     - `stem_neck`          : thick braided stalk (y ~ 140..445) with deep >=64px collar behind crown dome
     - `cocoon_silk_front`  : cocoon shell body below rounded crown curve with smooth lips
  2. Articulated interior + independently tracking split side eyes + glows:
     - `cocoon_interior`
     - `inner_eyes_upper`   + `inner_eyes_upper_glow`
     - `lower_core_orb`     + `lower_core_orb_glow`   (complete unbroken rounded crimson core!)
     - `lower_side_eyes_l`  + `lower_side_eyes_l_glow`
     - `lower_side_eyes_r`  + `lower_side_eyes_r_glow`
     - `web_strands_lower`  (clean anchored elastic strands)
  3. Hand-painted armored state (`cast` / `power_up` / 硬化):
     - `cocoon_harden`           (1:1 Mega Crit hand-painted armored cocoon sliced cleanly below crown collar)
     - `cocoon_harden_slit_glow` (muffled crimson eye-glint glow aligned inside upper armored slit)
  4. Hand-painted dead split/collapsed ground husk (`die`):
     - `cocoon_dead_husk`        (1:1 Mega Crit hand-painted collapsed split husk scaled to match body mass)

Usage:
    python parts_cocoon.py [--audit-out PATH]
"""
from __future__ import annotations

import argparse
import json
import math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC = ROOT / 'source_assets' / 'monsters' / 'hanging_cocoon' / 'hanging_cocoon_master.png'
HARDEN_SRC = HERE / 'art_edits_raw' / 'rgba' / 'cocoon_harden.png'
DEAD_HUSK_SRC = HERE / 'art_edits_raw' / 'rgba' / 'cocoon_dead_husk.png'
DEST = HERE / 'parts' / 'hanging_cocoon'
DEFAULT_AUDIT = Path(
    r'C:\Users\adner\.gemini\antigravity\brain\445acdb8-4f63-41bc-acc5-8d13495f57e0\scratch\remake_cocoon_parts_v2.jpg'
)


# ==============================================================================
# CORE MASKING, DEFRINGING & COMPOSITING HELPERS
# ==============================================================================
def poly_mask(h: int, w: int, pts: list[tuple[float, float]]) -> np.ndarray:
    m = np.zeros((h, w), dtype=np.uint8)
    arr = np.array(pts, dtype=np.int32).reshape((-1, 1, 2))
    cv2.fillPoly(m, [arr], 255)
    return m > 0


def defringe_white_halo_strong(rgba: np.ndarray) -> np.ndarray:
    """Strip bright white/grey cutout halos & chalky outer edge dust via inward pigment pull."""
    out = rgba.copy()
    al = out[..., 3]
    rgb = out[..., :3].astype(np.float32)
    lum = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    chroma = rgb.max(axis=2) - rgb.min(axis=2)

    opaque = al >= 246
    deep_inside = cv2.erode(opaque.astype(np.uint8), np.ones((11, 11), np.uint8)) > 0
    solid = deep_inside & ~((lum > 140) & (chroma < 30))

    near_edge = (cv2.dilate((~deep_inside).astype(np.uint8), np.ones((13, 13), np.uint8)) > 0) & (al > 0)
    halo = near_edge & (
        ((al < 253) & (lum > 96) & (chroma < 46))
        | ((~deep_inside) & (lum > 112) & (chroma < 40))
    )
    if halo.any():
        known = solid.copy()
        col = rgb.copy()
        for _ in range(14):
            k = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
            s = cv2.blur(col * known[..., None], (3, 3))
            c = cv2.blur(known.astype(np.float32), (3, 3))
            new = k & (~known)
            col[new] = s[new] / np.maximum(c[new, None], 1e-6)
            known = k
        out[halo, :3] = np.clip(col[halo], 0, 255).astype(np.uint8)
        # Clean stray chalk dust pixels right outside the solid contour
        chalk_dust = halo & (al < 222) & (lum > 102) & (chroma < 42)
        scale_a = np.clip(out[chalk_dust, 3].astype(np.float32) / 222.0, 0.0, 1.0) ** 2.4 * 0.22
        out[chalk_dust, 3] = np.clip(out[chalk_dust, 3].astype(np.float32) * scale_a, 0, 255).astype(np.uint8)
    return out


def crop_and_save(part_rgba: np.ndarray, dest_dir: Path, name: str, pad: int = 4) -> dict:
    H, W = part_rgba.shape[:2]
    ys, xs = np.where(part_rgba[..., 3] > 2)
    if len(xs) == 0:
        raise ValueError(f'Empty part {dest_dir.name}/{name}!')
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(W, int(xs.max()) + 1 + pad)
    y1 = min(H, int(ys.max()) + 1 + pad)
    sub = part_rgba[y0:y1, x0:x1]
    out_path = dest_dir / f'{name}.png'
    out_path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(sub).save(out_path)
    return {'x': x0, 'y': y0, 'w': x1 - x0, 'h': y1 - y0}


def composite_over(
    dst: np.ndarray,
    src: np.ndarray,
    shadow_px: int = 0,
    shadow_alpha: float = 0.45,
    shadow_offset: tuple[int, int] = (0, 3),
    shadow_rgb: tuple[int, int, int] = (28, 29, 22),
) -> np.ndarray:
    """Porter-Duff composite `src` over `dst`, optionally casting a crisp painted drop shadow onto opaque `dst`."""
    out = dst.astype(np.float32)
    if shadow_px > 0:
        sa = src[..., 3].astype(np.float32) / 255.0
        ox, oy = shadow_offset
        M = np.float32([[1, 0, ox], [0, 1, oy]])
        shifted = cv2.warpAffine(sa, M, (dst.shape[1], dst.shape[0]), flags=cv2.INTER_LINEAR, borderValue=0.0)
        k = max(3, int(shadow_px) | 1)
        sh_blur = cv2.GaussianBlur(shifted, (k, k), 0)
        dst_occ = out[..., 3] / 255.0
        sh_w = np.clip(sh_blur * shadow_alpha * dst_occ, 0.0, 0.88)[..., None]
        sh_col = np.array(shadow_rgb, dtype=np.float32)[None, None, :]
        out[..., :3] = out[..., :3] * (1.0 - sh_w) + sh_col * sh_w

    a_s = src[..., 3:4].astype(np.float32) / 255.0
    a_d = out[..., 3:4] / 255.0
    a_out = a_s + a_d * (1.0 - a_s)
    rgb_out = (src[..., :3].astype(np.float32) * a_s + out[..., :3] * a_d * (1.0 - a_s)) / np.maximum(a_out, 1e-6)
    res = np.zeros_like(dst)
    res[..., :3] = np.clip(rgb_out, 0, 255).astype(np.uint8)
    res[..., 3] = np.clip(a_out[..., 0] * 255.0, 0, 255).astype(np.uint8)
    return res


def make_eye_glow(eye_rgba: np.ndarray, tint: tuple[float, float, float] = (1.0, 0.22, 0.16)) -> np.ndarray:
    """Generate soft additive crimson glow layer matching extracted red eye orbs."""
    H, W = eye_rgba.shape[:2]
    al = eye_rgba[..., 3].astype(np.float32) / 255.0
    r = eye_rgba[..., 0].astype(np.float32) / 255.0
    g = eye_rgba[..., 1].astype(np.float32) / 255.0
    energy = al * np.clip((r - g) / 0.42, 0.0, 1.0) * np.clip((r - 0.18) / 0.60, 0.0, 1.0)
    g1 = cv2.GaussianBlur(energy, (0, 0), 6.0)
    g2 = cv2.GaussianBlur(energy, (0, 0), 17.0)
    glow = np.clip(g1 * 0.78 + g2 * 0.65, 0.0, 1.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = np.clip(tint[0] * 255.0, 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(tint[1] * 255.0, 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(tint[2] * 255.0, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(glow * 255.0, 0, 255).astype(np.uint8)
    return out


# ==============================================================================
# REAL MASTER SILK STRAP SPLINE MAPPER (CONTINUOUS FRENET NORMAL, ZERO UV FLIP!)
# ==============================================================================
def catmull_rom_chain(pts: list[tuple[float, ...]], samples_per_seg: int = 32) -> np.ndarray:
    """Evaluate Catmull-Rom spline over `(x, y, ...)` control points."""
    arr = np.asarray(pts, dtype=np.float64)
    padded = np.vstack([arr[0] * 2 - arr[1], arr, arr[-1] * 2 - arr[-2]])
    segs = []
    for i in range(1, len(padded) - 2):
        p0, p1, p2, p3 = padded[i - 1], padded[i], padded[i + 1], padded[i + 2]
        ts = np.linspace(0.0, 1.0, samples_per_seg, endpoint=(i == len(padded) - 3))
        t2 = ts * ts
        t3 = t2 * ts
        seg = 0.5 * (
            (2.0 * p1)
            + (-p0 + p2) * ts[:, None]
            + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2[:, None]
            + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3[:, None]
        )
        segs.append(seg)
    return np.vstack(segs)


def _polyline_arc(xy: np.ndarray) -> np.ndarray:
    d = np.diff(xy, axis=0)
    return np.concatenate([[0.0], np.cumsum(np.hypot(d[:, 0], d[:, 1]))])


SRC_BANDS = {
    'mid_main':    ([(295, 635), (430, 675), (565, 745), (655, 825)], 46.0),
    'upper_mid':   ([(345, 575), (470, 615), (605, 685)], 40.0),
    'crown_band':  ([(330, 352), (428, 340), (528, 382), (612, 444)], 36.0),
    'bottom_wrap': ([(230, 935), (275, 1038), (370, 1100), (485, 1104), (590, 1062)], 22.0),
    'neck_stalk':  ([(616, 130), (642, 198), (636, 272)], 32.0),
    'hook_ribbon': ([(325, 80), (395, 108), (455, 152)], 19.0),
}


def warp_silk_strap(
    master_rgba: np.ndarray,
    src_band: str,
    dst_pts_hw: list[tuple[float, float, float]],
    u_range: tuple[float, float] = (0.04, 0.96),
    v_range: tuple[float, float] = (-0.95, 0.95),
    flip_u: bool = False,
    flip_v: bool = False,
    tone_mul: float = 1.0,
    bevel_top: float = 0.04,
    bevel_bot: float = -0.06,
    rim_dark: float = 0.50,
    wobble_amp: float = 0.90,
    wobble_seed: float = 0.7,
    fade_start: float = 0.0,
    fade_end: float = 0.0,
    skew_caps: tuple[float, float] = (0.0, 0.0),
) -> np.ndarray:
    """Warp a real painted olive-taupe silk strap from `master_rgba` onto a curved ribbon `dst_pts_hw`."""
    H, W = master_rgba.shape[:2]
    src_ctrl, src_hw = SRC_BANDS[src_band]
    src_s = catmull_rom_chain(src_ctrl, samples_per_seg=40)
    src_arc = _polyline_arc(src_s)
    src_u = src_arc / max(src_arc[-1], 1e-6)
    src_t = np.gradient(src_s, axis=0)
    src_t /= np.maximum(np.linalg.norm(src_t, axis=1, keepdims=True), 1e-6)
    src_n = np.stack([-src_t[:, 1], src_t[:, 0]], axis=1)

    dst_s = catmull_rom_chain(dst_pts_hw, samples_per_seg=36)
    dst_xy = dst_s[:, :2]
    dst_hw = np.maximum(dst_s[:, 2], 1.5)
    dst_arc = _polyline_arc(dst_xy)
    total_len = max(dst_arc[-1], 1e-6)

    max_hw = float(np.max(dst_hw)) + 8.0
    x0 = max(0, int(math.floor(float(np.min(dst_xy[:, 0])) - max_hw)))
    x1 = min(W, int(math.ceil(float(np.max(dst_xy[:, 0])) + max_hw)))
    y0 = max(0, int(math.floor(float(np.min(dst_xy[:, 1])) - max_hw)))
    y1 = min(H, int(math.ceil(float(np.max(dst_xy[:, 1])) + max_hw)))
    if x1 <= x0 or y1 <= y0:
        return np.zeros((H, W, 4), dtype=np.uint8)

    bw, bh = x1 - x0, y1 - y0
    yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)

    best_sd = np.full((bh, bw), 1e6, dtype=np.float32)
    best_vnorm = np.zeros((bh, bw), dtype=np.float32)
    best_unorm = np.zeros((bh, bw), dtype=np.float32)

    p_a0, p_a1 = dst_xy[0], dst_xy[1]
    t0 = (p_a1 - p_a0) / max(float(np.linalg.norm(p_a1 - p_a0)), 1e-6)
    n0 = np.array([-t0[1], t0[0]])

    p_b0, p_b1 = dst_xy[-2], dst_xy[-1]
    t1 = (p_b1 - p_b0) / max(float(np.linalg.norm(p_b1 - p_b0)), 1e-6)
    n1 = np.array([-t1[1], t1[0]])

    for i in range(len(dst_xy) - 1):
        ax, ay = float(dst_xy[i, 0]), float(dst_xy[i, 1])
        bx, by = float(dst_xy[i + 1, 0]), float(dst_xy[i + 1, 1])
        ra, rb = float(dst_hw[i]), float(dst_hw[i + 1])
        sa, sb = float(dst_arc[i]), float(dst_arc[i + 1])
        pad = max(ra, rb) + 6.0
        sx0 = max(x0, int(math.floor(min(ax, bx) - pad))) - x0
        sx1 = min(x1, int(math.ceil(max(ax, bx) + pad))) - x0
        sy0 = max(y0, int(math.floor(min(ay, by) - pad))) - y0
        sy1 = min(y1, int(math.ceil(max(ay, by) + pad))) - y0
        if sx1 <= sx0 or sy1 <= sy0:
            continue

        lx = xx[sy0:sy1, sx0:sx1]
        ly = yy[sy0:sy1, sx0:sx1]
        abx, aby = bx - ax, by - ay
        ab_len2 = abx * abx + aby * aby
        if ab_len2 < 1e-6:
            t = np.zeros_like(lx)
            tx, ty = 1.0, 0.0
        else:
            t = np.clip(((lx - ax) * abx + (ly - ay) * aby) / ab_len2, 0.0, 1.0)
            inv_l = 1.0 / math.sqrt(ab_len2)
            tx, ty = abx * inv_l, aby * inv_l

        cx, cy = ax + t * abx, ay + t * aby
        dx, dy = lx - cx, ly - cy
        dist = np.hypot(dx, dy)
        r_loc = ra + t * (rb - ra)
        s_loc = sa + t * (sb - sa)
        u_loc = s_loc / total_len

        # Continuous Frenet normal (NEVER flip sign mid-curve!)
        nx, ny = -ty, tx
        signed_perp = (dx * nx + dy * ny) / np.maximum(r_loc, 1.0)

        wob = (
            np.sin(s_loc * 0.052 + wobble_seed) * 0.85
            + np.sin(s_loc * 0.14 + wobble_seed * 2.1) * 0.42
        ) * wobble_amp * np.minimum(1.0, r_loc / 14.0)
        sd = dist - (r_loc + wob)

        cur = best_sd[sy0:sy1, sx0:sx1]
        m = sd < cur
        if np.any(m):
            cur[m] = sd[m]
            best_vnorm[sy0:sy1, sx0:sx1][m] = np.clip(signed_perp[m], -1.25, 1.25)
            best_unorm[sy0:sy1, sx0:sx1][m] = u_loc[m]

    if abs(skew_caps[0]) > 1e-4:
        proj_s = (xx - float(p_a0[0])) * float(t0[0]) + (yy - float(p_a0[1])) * float(t0[1])
        perp_s = (xx - float(p_a0[0])) * float(n0[0]) + (yy - float(p_a0[1])) * float(n0[1])
        best_sd = np.maximum(best_sd, -(proj_s - skew_caps[0] * perp_s))
    if abs(skew_caps[1]) > 1e-4:
        proj_e = (xx - float(p_b1[0])) * float(t1[0]) + (yy - float(p_b1[1])) * float(t1[1])
        perp_e = (xx - float(p_b1[0])) * float(n1[0]) + (yy - float(p_b1[1])) * float(n1[1])
        best_sd = np.maximum(best_sd, proj_e - skew_caps[1] * perp_e)

    alpha = np.clip(0.55 - best_sd * 0.85, 0.0, 1.0)
    if fade_start > 0.0:
        alpha *= np.clip(best_unorm / max(fade_start, 1e-4), 0.0, 1.0)
    if fade_end > 0.0:
        alpha *= np.clip((1.0 - best_unorm) / max(fade_end, 1e-4), 0.0, 1.0)
    if not np.any(alpha > 0.01):
        return np.zeros((H, W, 4), dtype=np.uint8)

    u_q = 1.0 - best_unorm if flip_u else best_unorm
    u_q = u_range[0] + np.clip(u_q, 0.0, 1.0) * (u_range[1] - u_range[0])
    v_q = -best_vnorm if flip_v else best_vnorm
    v_q = v_range[0] + (np.clip(v_q, -1.0, 1.0) * 0.5 + 0.5) * (v_range[1] - v_range[0])

    cx_map = np.interp(u_q.ravel(), src_u, src_s[:, 0]).reshape(bh, bw)
    cy_map = np.interp(u_q.ravel(), src_u, src_s[:, 1]).reshape(bh, bw)
    nx_map = np.interp(u_q.ravel(), src_u, src_n[:, 0]).reshape(bh, bw)
    ny_map = np.interp(u_q.ravel(), src_u, src_n[:, 1]).reshape(bh, bw)

    map_x = (cx_map + nx_map * v_q * src_hw).astype(np.float32)
    map_y = (cy_map + ny_map * v_q * src_hw).astype(np.float32)

    sampled = cv2.remap(
        master_rgba[..., :3],
        map_x,
        map_y,
        interpolation=cv2.INTER_CUBIC,
        borderMode=cv2.BORDER_REFLECT_101,
    ).astype(np.float32)

    sampled *= float(tone_mul)
    if abs(bevel_top) > 1e-4:
        w_top = np.clip((-best_vnorm - 0.60) / 0.25, 0.0, 1.0)
        sampled *= (1.0 + bevel_top * w_top[..., None])
    if abs(bevel_bot) > 1e-4:
        w_bot = np.clip((best_vnorm - 0.62) / 0.25, 0.0, 1.0)
        sampled *= (1.0 + bevel_bot * w_bot[..., None])

    if rim_dark > 1e-4:
        root_fade = np.ones_like(alpha)
        if fade_start > 0.0:
            root_fade *= np.clip((best_unorm - fade_start * 0.25) / max(fade_start, 1e-4), 0.0, 1.0)
        if fade_end > 0.0:
            root_fade *= np.clip((1.0 - fade_end * 0.25 - best_unorm) / max(fade_end, 1e-4), 0.0, 1.0)
        rim_w = np.clip(1.0 - np.abs(best_sd + 0.85) / 1.25, 0.0, 1.0) * rim_dark * root_fade
        rim_col = np.array([48.0, 49.0, 38.0], dtype=np.float32)[None, None, :]
        sampled = sampled * (1.0 - rim_w[..., None]) + rim_col * rim_w[..., None]

    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[y0:y1, x0:x1, :3] = np.clip(sampled, 0, 255).astype(np.uint8)
    out[y0:y1, x0:x1, 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    return out


# ==============================================================================
# 1. MULTI-SEGMENT STEM (`stem_hook`, `stem_neck`) + CROWN SHELL (`cocoon_silk_front`)
# ==============================================================================
def _crown_curve_y(xx: np.ndarray) -> np.ndarray:
    """Exact smooth rounded crown contour following the painted dome crease in master art."""
    crown_spline = catmull_rom_chain([
        (160.0, 420.0), (245.0, 368.0), (302.0, 304.0), (362.0, 268.0),
        (426.0, 255.0), (482.0, 268.0), (526.0, 294.0), (562.0, 334.0),
        (594.0, 384.0), (626.0, 434.0), (674.0, 476.0),
    ], samples_per_seg=16)
    return np.interp(xx, crown_spline[:, 0], crown_spline[:, 1])


def _stalk_left_x(yy: np.ndarray) -> np.ndarray:
    return np.interp(yy, [145.0, 185.0, 235.0, 290.0, 380.0], [574.0, 582.0, 560.0, 534.0, 505.0])


def _slice_body_below_crown(
    src_rgba: np.ndarray,
    *,
    crease_dark_mul: float = 0.72,
) -> np.ndarray:
    """Slice a cocoon body cleanly below the stem hook & rounded crown dome curve."""
    H, W = src_rgba.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    crown_y_of_x = _crown_curve_y(xx)
    stalk_lx = _stalk_left_x(yy)

    is_top_hook_zone = yy < 208.0
    in_stalk_x = xx >= stalk_lx
    crown_alpha = np.where(
        in_stalk_x,
        np.clip((yy - (crown_y_of_x - 1.2)) / 2.4, 0.0, 1.0),
        1.0,
    )
    crown_alpha[is_top_hook_zone] = 0.0

    body = np.zeros_like(src_rgba)
    keep = (src_rgba[..., 3] > 6) & (crown_alpha > 0.01)
    body[keep] = src_rgba[keep]
    body[keep, 3] = np.clip(
        src_rgba[keep, 3].astype(np.float32) * crown_alpha[keep], 0, 255
    ).astype(np.uint8)

    # Subtle contact-crease shading along the rounded right crown shoulder behind `stem_neck`
    right_crown_band = (
        keep
        & (xx >= 505.0)
        & (xx <= 654.0)
        & (yy >= crown_y_of_x - 1.5)
        & (yy <= crown_y_of_x + 3.4)
    )
    body[right_crown_band, :3] = np.clip(
        body[right_crown_band, :3].astype(np.float32) * float(crease_dark_mul), 0, 255
    ).astype(np.uint8)
    return body


def build_stem_and_shell(im: np.ndarray) -> tuple[np.ndarray, dict[str, np.ndarray]]:
    H, W = im.shape[:2]
    im_bridged = im.copy()

    bridge_left = warp_silk_strap(
        im,
        src_band='hook_ribbon',
        dst_pts_hw=[(264, 162, 10.0), (294, 130, 11.0), (324, 96, 12.0)],
        u_range=(0.12, 0.86),
        v_range=(-0.82, 0.82),
        tone_mul=0.86,
        bevel_top=0.05,
        bevel_bot=-0.09,
        rim_dark=0.45,
    )
    bridge_mid = warp_silk_strap(
        im,
        src_band='hook_ribbon',
        dst_pts_hw=[(450, 152, 14.5), (502, 164, 16.0), (558, 152, 17.5), (610, 132, 18.5)],
        u_range=(0.08, 0.92),
        v_range=(-0.88, 0.88),
        flip_u=True,
        tone_mul=0.96,
        bevel_top=0.05,
        bevel_bot=-0.09,
        rim_dark=0.45,
    )
    bg_bridges = composite_over(bridge_left, bridge_mid)
    im_bridged = composite_over(bg_bridges, im_bridged)

    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    crown_y_of_x = _crown_curve_y(xx)
    stalk_left_x = _stalk_left_x(yy)

    # --- A) `stem_hook` (y ~ 44..210, rounded ball-joint tongue centered at (635, 182)) ---
    hook_joint_y = 184.0 + np.sqrt(np.maximum(0.0, 58.0 ** 2 - (xx - 635.0) ** 2)) * 0.46
    hook_mask = (im_bridged[..., 3] > 6) & ((yy <= 176.0) | ((yy <= hook_joint_y) & (xx >= 566.0)))
    stem_hook = np.zeros_like(im_bridged)
    stem_hook[hook_mask] = im_bridged[hook_mask]
    er2 = cv2.erode((stem_hook[..., 3] > 160).astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    in_overlap = (yy >= 174.0) & (xx >= 564.0)
    hook_bot_fade = np.clip((hook_joint_y - yy) / 14.0, 0.0, 1.0)
    stem_hook[in_overlap, 3] = np.where(
        er2[in_overlap],
        np.clip(stem_hook[in_overlap, 3].astype(np.float32) * hook_bot_fade[in_overlap], 0, 255).astype(np.uint8),
        0,
    )

    # --- B) `stem_neck` (y ~ 140..448, tall upper cap + deep >=64px collar tucked behind crown dome!) ---
    neck_cap_y = 180.0 - np.sqrt(np.maximum(0.0, 62.0 ** 2 - (xx - 635.0) ** 2)) * 0.64
    stalk_vis_mask = (
        (im_bridged[..., 3] > 6)
        & (yy >= neck_cap_y)
        & (yy <= crown_y_of_x + 10.0)
        & (xx >= stalk_left_x)
    )
    # Deep braided collar reaching >=64px behind crown dome so ±26° pendulum swings show 0px gaps,
    # while clipping strictly inside the cocoon silhouette below the crown so -26° shows 0px poking corner!
    collar_pts = [
        (634.0, 212.0, 44.0),
        (626.0, 286.0, 52.0),
        (594.0, 356.0, 56.0),
        (554.0, 424.0, 50.0),
        (522.0, 466.0, 38.0),
    ]
    collar_patch = warp_silk_strap(
        im_bridged,
        src_band='neck_stalk',
        dst_pts_hw=collar_pts,
        u_range=(0.10, 0.96),
        v_range=(-0.92, 0.92),
        tone_mul=0.90,
        bevel_top=0.04,
        bevel_bot=-0.06,
        rim_dark=0.28,
        wobble_amp=0.5,
    )
    stem_neck_vis = np.zeros_like(im_bridged)
    stem_neck_vis[stalk_vis_mask] = im_bridged[stalk_vis_mask]
    top_fade = np.clip((yy - neck_cap_y) / 14.0, 0.0, 1.0)
    in_top_fade = yy < neck_cap_y + 14.0
    stem_neck_vis[in_top_fade, 3] = np.clip(
        stem_neck_vis[in_top_fade, 3].astype(np.float32) * top_fade[in_top_fade], 0, 255
    ).astype(np.uint8)

    sil_body_in = cv2.erode((im_bridged[..., 3] > 200).astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
    sil_collar_keep = cv2.GaussianBlur(sil_body_in.astype(np.float32), (5, 5), 0)
    collar_fade = np.clip((crown_y_of_x + 68.0 - yy) / 18.0, 0.0, 1.0)
    # Clip tucked collar strictly inside cocoon body contour below the crown crease
    below_crease = np.clip((yy - (crown_y_of_x - 2.0)) / 8.0, 0.0, 1.0)
    collar_mask = collar_fade * (1.0 - below_crease + below_crease * sil_collar_keep)
    collar_patch[..., 3] = np.clip(
        collar_patch[..., 3].astype(np.float32) * collar_mask, 0, 255
    ).astype(np.uint8)
    under_crown = np.clip((yy - crown_y_of_x) / 18.0, 0.0, 1.0)
    collar_patch[..., :3] = np.clip(
        collar_patch[..., :3].astype(np.float32) * (1.0 - 0.14 * under_crown[..., None]), 0, 255
    ).astype(np.uint8)
    stem_neck = composite_over(collar_patch, stem_neck_vis)

    # --- C) `cocoon_silk_front` (below rounded crown curve with smooth anti-aliased edge) ---
    cocoon_shell = _slice_body_below_crown(im_bridged, crease_dark_mul=0.68)

    return im_bridged, {
        'stem_hook': stem_hook,
        'stem_neck': stem_neck,
        'cocoon_shell_solid': cocoon_shell,
    }


# ==============================================================================
# 2. ARTICULATED INTERIOR, SPLIT SIDE EYES & CLEAN WEB STRANDS
# ==============================================================================
def _detect_openings(im_bridged: np.ndarray) -> dict[str, np.ndarray]:
    H, W = im_bridged.shape[:2]
    al = im_bridged[..., 3] > 10
    r = im_bridged[..., 0].astype(int)
    g = im_bridged[..., 1].astype(int)
    b = im_bridged[..., 2].astype(int)

    is_eye_or_cavity = al & (
        ((r - g) > 10)
        | ((r < 56) & (g < 40) & (b < 40) & ((r - g) >= -1))
    )

    upper_left_win = poly_mask(H, W, [(252, 444), (308, 452), (355, 575), (298, 582), (252, 536)])
    upper_right_win = poly_mask(H, W, [(412, 464), (588, 470), (650, 520), (642, 552), (498, 542), (412, 505)])

    lower_lip_pts = catmull_rom_chain([
        (254, 756), (310, 752), (382, 774), (464, 808), (532, 858),
        (574, 915), (593, 976), (586, 1042), (528, 1072), (442, 1074),
        (352, 1046), (288, 982), (250, 885), (244, 798),
    ], samples_per_seg=18)
    lower_win = poly_mask(H, W, [(float(p[0]), float(p[1])) for p in lower_lip_pts])

    open_upper = (upper_left_win | upper_right_win) & is_eye_or_cavity
    open_lower = lower_win & is_eye_or_cavity
    open_upper = cv2.morphologyEx(open_upper.astype(np.uint8) * 255, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)) > 127
    open_lower = cv2.morphologyEx(open_lower.astype(np.uint8) * 255, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)) > 127

    spec = al & (r > 158) & (r - b > 8) & (cv2.dilate((open_upper | open_lower).astype(np.uint8), np.ones((11, 11), np.uint8)) > 0)
    open_upper |= (spec & (upper_left_win | upper_right_win))
    open_lower |= (spec & lower_win)

    return {
        'upper_win': upper_left_win | upper_right_win,
        'lower_win': lower_win,
        'open_upper': open_upper,
        'open_lower': open_lower,
    }


def _reconstruct_complete_core_orb(im_bridged: np.ndarray, strand_excl: np.ndarray) -> np.ndarray:
    """Reconstruct a 100%-rounded unbroken central `lower_core_orb` combining Orb 22 + Orb 28."""
    H, W = im_bridged.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    al = im_bridged[..., 3] > 20
    r = im_bridged[..., 0].astype(int)
    g = im_bridged[..., 1].astype(int)

    cx, cy = 425.5, 934.0
    rx, ry = 88.5, 95.5
    rad = np.sqrt(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2)
    in_core_orb = rad <= 1.00

    is_orb_crimson = (
        al
        & in_core_orb
        & (~strand_excl)
        & (
            ((r - g > 24) & (r > 60))
            | ((r > 170) & (g > 110) & (r - g > 14))
        )
    )

    ang = np.arctan2((yy - cy) / ry, (xx - cx) / rx)
    rgb_work = im_bridged[..., :3].astype(np.float32)
    socket_col = np.array([34.0, 7.0, 9.0], dtype=np.float32)
    outer_rim_col = np.array([62.0, 10.0, 12.0], dtype=np.float32)

    valid = is_orb_crimson.copy()
    rim_seed = (rad >= 1.01) & (rad <= 1.14)
    rgb_work[rim_seed] = np.where(rad[rim_seed, None] < 1.05, outer_rim_col, socket_col)
    valid |= rim_seed

    miss_ys, miss_xs = np.where(in_core_orb & (~valid))
    if len(miss_xs) > 0:
        kn_ys, kn_xs = np.where(is_orb_crimson)
        kn_rad = rad[kn_ys, kn_xs]
        kn_ang = ang[kn_ys, kn_xs]
        kn_rgb = im_bridged[kn_ys, kn_xs, :3].astype(np.float32)
        kn_rad_s = kn_rad[::2]
        kn_ang_s = kn_ang[::2]
        kn_rgb_s = kn_rgb[::2]
        for idx in range(len(miss_xs)):
            mx, my = miss_xs[idx], miss_ys[idx]
            mr = rad[my, mx]
            ma = ang[my, mx]
            dr = (kn_rad_s - mr) / 0.08
            da = np.arctan2(np.sin(kn_ang_s - ma), np.cos(kn_ang_s - ma)) / 0.45
            w = np.exp(-0.5 * (dr * dr + da * da)) + 1e-6
            dome_w = np.where((my > 868) & (kn_rgb_s[:, 0] > 142), 0.08, 1.0)
            spec_w = np.where(kn_rgb_s[:, 0] > 170, 0.05, 1.0)
            w *= dome_w * spec_w
            rgb_work[my, mx] = np.sum(kn_rgb_s * w[:, None], axis=0) / np.sum(w)

    inpaint_strip = in_core_orb & (~is_orb_crimson)
    blurred = cv2.GaussianBlur(rgb_work, (7, 7), 0)
    blend_w = cv2.GaussianBlur(inpaint_strip.astype(np.float32), (9, 9), 0)[..., None] * 0.78
    rgb_final = rgb_work * (1.0 - blend_w) + blurred * blend_w
    keep_sharp = is_orb_crimson & (~(cv2.dilate(inpaint_strip.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0))
    rgb_final[keep_sharp] = im_bridged[keep_sharp, :3].astype(np.float32)

    alpha = np.clip((1.13 - rad) / 0.12, 0.0, 1.0)
    alpha = alpha * alpha * (3.0 - 2.0 * alpha)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., :3] = np.clip(rgb_final, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    return out


def _reconstruct_eye_cluster(
    im_bridged: np.ndarray,
    ellipses: list[tuple[float, float, float, float, float]],
    real_eye_mask: np.ndarray,
    strand_excl: np.ndarray,
    pad_halo: float = 0.28,
) -> np.ndarray:
    """Reconstruct complete rounded flanking/upper eyes inside organic oval dark-crimson sockets."""
    H, W = im_bridged.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)

    min_rad = np.full((H, W), 99.0, dtype=np.float32)
    for cx, cy, rx, ry, ang_deg in ellipses:
        ca, sa = math.cos(math.radians(ang_deg)), math.sin(math.radians(ang_deg))
        dx, dy = xx - cx, yy - cy
        u = dx * ca + dy * sa
        v = -dx * sa + dy * ca
        r_e = np.sqrt((u / rx) ** 2 + (v / ry) ** 2)
        min_rad = np.minimum(min_rad, r_e)

    in_orb = min_rad <= 1.02
    rgb_work = im_bridged[..., :3].astype(np.float32)
    good_pix = real_eye_mask & (~strand_excl) & (min_rad <= 1.25)

    socket_col = np.array([28.0, 6.0, 8.0], dtype=np.float32)
    rim_red = np.array([72.0, 12.0, 14.0], dtype=np.float32)

    miss = (min_rad <= 1.0 + pad_halo) & (~good_pix)
    rgb_work[miss] = np.where(min_rad[miss, None] < 0.85, rim_red, socket_col)

    k_cur = good_pix.copy()
    for _ in range(22):
        k_next = cv2.dilate(k_cur.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        new = k_next & (~k_cur) & in_orb
        if not new.any():
            break
        s = cv2.blur(rgb_work * k_cur[..., None], (5, 5))
        c = cv2.blur(k_cur.astype(np.float32), (5, 5))
        rgb_work[new] = s[new] / np.maximum(c[new, None], 1e-6)
        k_cur |= new

    rim_dim = np.clip((min_rad - 0.68) / 0.38, 0.0, 1.0)
    only_filled = in_orb & (~good_pix)
    rgb_work[only_filled] = (
        rgb_work[only_filled] * (1.0 - 0.40 * rim_dim[only_filled, None])
        + socket_col * (0.40 * rim_dim[only_filled, None])
    )

    seam_blur = cv2.GaussianBlur(rgb_work, (7, 7), 0)
    fill_w = cv2.GaussianBlur((~good_pix).astype(np.float32), (7, 7), 0)[..., None] * 0.72
    rgb_out = np.where(good_pix[..., None], rgb_work * (1.0 - fill_w) + seam_blur * fill_w, rgb_work)

    outer_t = np.clip((min_rad - 0.94) / max(pad_halo, 0.05), 0.0, 1.0)
    rgb_out = rgb_out * (1.0 - outer_t[..., None]) + socket_col * outer_t[..., None]
    alpha = np.clip((1.0 + pad_halo - min_rad) / max(pad_halo * 0.85, 0.05), 0.0, 1.0)
    alpha = alpha * alpha * (3.0 - 2.0 * alpha)

    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., :3] = np.clip(rgb_out, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    return out


def build_interior_and_eyes(im_bridged: np.ndarray, cocoon_shell_solid: np.ndarray) -> dict[str, np.ndarray]:
    H, W = im_bridged.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    al = im_bridged[..., 3] > 10
    r = im_bridged[..., 0].astype(int)
    g = im_bridged[..., 1].astype(int)

    openings = _detect_openings(im_bridged)
    open_upper = openings['open_upper']
    open_lower = openings['open_lower']
    lower_win = openings['lower_win']

    # 1) `cocoon_interior`
    body_al = cocoon_shell_solid[..., 3] > 200
    sil_inner = cv2.erode(body_al.astype(np.uint8), np.ones((25, 25), np.uint8)) > 0
    int_zone = (((xx - 442.0) / 228.0) ** 2 + ((yy - 755.0) / 352.0) ** 2 <= 1.0) & sil_inner
    int_soft = cv2.GaussianBlur(int_zone.astype(np.float32), (17, 17), 0)
    core_glow_grad = np.exp(-0.5 * (((xx - 430.0) / 140.0) ** 2 + ((yy - 910.0) / 145.0) ** 2))
    cocoon_interior = np.zeros((H, W, 4), dtype=np.uint8)
    cocoon_interior[..., 0] = np.clip(22.0 + 14.0 * core_glow_grad, 0, 255).astype(np.uint8)
    cocoon_interior[..., 1] = np.clip(6.0 + 3.0 * core_glow_grad, 0, 255).astype(np.uint8)
    cocoon_interior[..., 2] = np.clip(8.0 + 3.0 * core_glow_grad, 0, 255).astype(np.uint8)
    cocoon_interior[..., 3] = np.clip(int_soft * 255.0, 0, 255).astype(np.uint8)

    # 2) `web_strands_lower`
    lower_win_er = cv2.erode(lower_win.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
    strand_core = lower_win_er & al & (~open_lower)
    n_st, lbl_st, st_st, _ = cv2.connectedComponentsWithStats(strand_core.astype(np.uint8))
    clean_strand_core = np.zeros_like(strand_core)
    for ci in range(1, n_st):
        if st_st[ci, cv2.CC_STAT_AREA] >= 18:
            clean_strand_core |= (lbl_st == ci)

    strand_anchor = (cv2.dilate(clean_strand_core.astype(np.uint8), np.ones((15, 15), np.uint8)) > 0) & (~open_lower)
    lower_rim_collar = cv2.dilate(lower_win.astype(np.uint8), np.ones((15, 15), np.uint8)) > 0
    strand_mask = strand_anchor & lower_rim_collar & al
    web_strands = np.zeros_like(im_bridged)
    web_strands[strand_mask] = im_bridged[strand_mask]
    outside_win = ~lower_win
    collar_fade = cv2.GaussianBlur(lower_win.astype(np.float32), (13, 13), 0)
    web_strands[outside_win, 3] = np.clip(
        web_strands[outside_win, 3].astype(np.float32) * collar_fade[outside_win], 0, 255
    ).astype(np.uint8)

    # 3) `cocoon_silk_front`
    cocoon_front = cocoon_shell_solid.copy()
    punch_all = open_upper | open_lower | clean_strand_core
    punch_er = cv2.erode(punch_all.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    punch_soft = cv2.GaussianBlur(punch_er.astype(np.float32), (3, 3), 0)
    cocoon_front[..., 3] = np.clip(cocoon_front[..., 3].astype(np.float32) * (1.0 - punch_soft), 0, 255).astype(np.uint8)

    rim_band = (cv2.dilate(lower_win.astype(np.uint8), np.ones((9, 9), np.uint8)) > 0) & (~lower_win)
    notch_holes = rim_band & (cocoon_front[..., 3] < 210)
    if notch_holes.any():
        solid_wall = (cocoon_front[..., 3] >= 225) & (~lower_win)
        col = cocoon_front[..., :3].astype(np.float32)
        k_cur = solid_wall.copy()
        for _ in range(8):
            k_next = cv2.dilate(k_cur.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
            new = k_next & (~k_cur) & notch_holes
            if not new.any():
                break
            s = cv2.blur(col * k_cur[..., None], (3, 3))
            c = cv2.blur(k_cur.astype(np.float32), (3, 3))
            col[new] = s[new] / np.maximum(c[new, None], 1e-6)
            k_cur |= new
        cocoon_front[notch_holes, :3] = np.clip(col[notch_holes], 0, 255).astype(np.uint8)
        cocoon_front[notch_holes, 3] = 240

    # 4) Reconstruct Eye Layers cleanly without polygon cuts
    strand_excl = cv2.dilate(clean_strand_core.astype(np.uint8), np.ones((9, 9), np.uint8)) > 0
    pure_red_orb = al & (((r - g) > 20) & (r > 55) | ((r > 165) & (g > 110) & (r - g > 12)))

    upper_ellipses = [
        (271.0, 464.0, 14.0, 18.0, 0.0),
        (277.0, 515.0, 22.0, 24.0, -10.0),
        (296.0, 542.0, 14.0, 18.0, 0.0),
        (491.0, 507.0, 30.0, 22.0, 8.0),
        (545.0, 493.0, 36.0, 26.0, 5.0),
        (619.0, 526.0, 24.0, 18.0, 12.0),
    ]
    inner_eyes_upper = _reconstruct_eye_cluster(
        im_bridged, upper_ellipses, open_upper & pure_red_orb, np.zeros((H, W), dtype=bool), pad_halo=0.35
    )

    lower_core_orb = _reconstruct_complete_core_orb(im_bridged, strand_excl)

    left_ellipses = [
        (363.0, 814.0, 31.0, 28.0, -8.0),
        (281.0, 886.0, 22.0, 42.0, 2.0),
        (305.0, 800.0, 14.0, 22.0, 5.0),
    ]
    core_excl = (((xx - 425.5) / 92.0) ** 2 + ((yy - 934.0) / 99.0) ** 2) <= 1.0
    left_real = open_lower & pure_red_orb & (~core_excl) & (xx <= 408.0)
    lower_side_eyes_l = _reconstruct_eye_cluster(
        im_bridged, left_ellipses, left_real, strand_excl, pad_halo=0.30
    )

    right_ellipses = [
        (540.0, 940.0, 28.0, 34.0, 4.0),
        (499.0, 1044.0, 28.0, 20.0, -8.0),
    ]
    right_real = open_lower & pure_red_orb & (~core_excl) & (xx >= 460.0)
    lower_side_eyes_r = _reconstruct_eye_cluster(
        im_bridged, right_ellipses, right_real, strand_excl, pad_halo=0.28
    )

    return {
        'cocoon_silk_front': cocoon_front,
        'cocoon_interior': cocoon_interior,
        'web_strands_lower': web_strands,
        'inner_eyes_upper': inner_eyes_upper,
        'inner_eyes_upper_glow': make_eye_glow(inner_eyes_upper, (1.0, 0.20, 0.16)),
        'lower_core_orb': lower_core_orb,
        'lower_core_orb_glow': make_eye_glow(lower_core_orb, (1.0, 0.22, 0.16)),
        'lower_side_eyes_l': lower_side_eyes_l,
        'lower_side_eyes_l_glow': make_eye_glow(lower_side_eyes_l, (1.0, 0.22, 0.16)),
        'lower_side_eyes_r': lower_side_eyes_r,
        'lower_side_eyes_r_glow': make_eye_glow(lower_side_eyes_r, (1.0, 0.22, 0.16)),
    }


# ==============================================================================
# 3. HAND-PAINTED ARMORED SHELL (`cocoon_harden`) + UPPER SLIT CRIMSON GLOW
# ==============================================================================
def build_hardening_parts(harden_raw: np.ndarray) -> dict[str, np.ndarray]:
    """Slice 1:1 Mega Crit hand-painted `cocoon_harden.png` below crown & extract slit eye glow."""
    harden_clean = defringe_white_halo_strong(harden_raw)
    cocoon_harden = _slice_body_below_crown(harden_clean, crease_dark_mul=0.78)

    # Extract menacing muffled crimson glow right over the peeking crimson eye glint inside
    # the narrow upper slit (`bbox ~(410,458)..(492,515)`).
    H, W = cocoon_harden.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    al = cocoon_harden[..., 3].astype(np.float32) / 255.0
    r = cocoon_harden[..., 0].astype(np.float32) / 255.0
    g = cocoon_harden[..., 1].astype(np.float32) / 255.0
    b = cocoon_harden[..., 2].astype(np.float32) / 255.0

    slit_roi = (xx >= 398.0) & (xx <= 506.0) & (yy >= 452.0) & (yy <= 526.0)
    eye_glint = (
        al
        * slit_roi.astype(np.float32)
        * np.clip((r - g) / 0.16, 0.0, 1.0)
        * np.clip((r - 0.12) / 0.24, 0.0, 1.0)
    )
    slit_dark = (
        (al > 0.5)
        & slit_roi
        & (r < 0.45)
        & (g < 0.14)
        & (b < 0.14)
        & ((r - g) > 0.04)
    ).astype(np.float32)

    energy = np.clip(eye_glint * 1.15 + slit_dark * 0.35, 0.0, 1.0)
    g_core = cv2.GaussianBlur(energy, (0, 0), 4.5)
    g_halo = cv2.GaussianBlur(energy, (0, 0), 13.5)
    # Soft localized containment so glow radiates warmly out of the slit without washing over silk
    slit_falloff = np.exp(-0.5 * (((xx - 462.0) / 52.0) ** 2 + ((yy - 492.0) / 38.0) ** 2))
    glow = np.clip((g_core * 1.15 + g_halo * 0.72) * slit_falloff, 0.0, 1.0)

    slit_glow = np.zeros((H, W, 4), dtype=np.uint8)
    slit_glow[..., 0] = 255
    slit_glow[..., 1] = 44
    slit_glow[..., 2] = 36
    slit_glow[..., 3] = np.clip(glow * 255.0, 0, 255).astype(np.uint8)

    return {
        'cocoon_harden': cocoon_harden,
        'cocoon_harden_slit_glow': slit_glow,
    }


# ==============================================================================
# 4. HAND-PAINTED DEAD SPLIT / COLLAPSED GROUND HUSK (`cocoon_dead_husk`)
# ==============================================================================
DEAD_HUSK_SCALE: float = 0.75
DEAD_HUSK_CENTER_X: float = 450.0
DEAD_HUSK_BOTTOM_Y: float = 1136.0


def build_dead_husk(dead_husk_raw: np.ndarray, target_hw: tuple[int, int]) -> np.ndarray:
    """Scale & place Mega Crit hand-painted `cocoon_dead_husk.png` matched 1:1 to hanging body mass."""
    H, W = target_hw
    clean = defringe_white_halo_strong(dead_husk_raw)
    ys, xs = np.where(clean[..., 3] > 2)
    x0, y0, x1, y1 = int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1
    cropped = clean[y0:y1, x0:x1]

    nw = max(1, int(round(cropped.shape[1] * DEAD_HUSK_SCALE)))
    nh = max(1, int(round(cropped.shape[0] * DEAD_HUSK_SCALE)))
    resized = np.array(Image.fromarray(cropped).resize((nw, nh), Image.Resampling.LANCZOS))

    canvas = np.zeros((H, W, 4), dtype=np.uint8)
    px = int(round(DEAD_HUSK_CENTER_X - nw * 0.5))
    py = int(round(DEAD_HUSK_BOTTOM_Y - nh))
    # Safe bounded blit into master coordinate canvas (fits cleanly inside 896x1200 with generous margin)
    sx0 = max(0, -px)
    sy0 = max(0, -py)
    dx0 = max(0, px)
    dy0 = max(0, py)
    cw = min(nw - sx0, W - dx0)
    ch = min(nh - sy0, H - dy0)
    assert cw == nw and ch == nh, f'dead_husk ({nw}x{nh}) clipped at ({px},{py}) inside ({W}x{H})!'
    canvas[dy0:dy0 + ch, dx0:dx0 + cw] = resized[sy0:sy0 + ch, sx0:sx0 + cw]
    return canvas


# ==============================================================================
# 5. AUDIT VISUAL BOARD BUILDER
# ==============================================================================
def _comp_on_dark(layers: list[tuple[np.ndarray, bool]], bg_col: tuple[int, int, int] = (26, 30, 38)) -> np.ndarray:
    H, W = layers[0][0].shape[:2]
    buf = np.full((H, W, 3), bg_col, dtype=np.float32)
    for arr, additive in layers:
        a = arr[..., 3:4].astype(np.float32) / 255.0
        rgb = arr[..., :3].astype(np.float32)
        if additive:
            buf = np.clip(buf + rgb * a * 0.85, 0.0, 255.0)
        else:
            buf = buf * (1.0 - a) + rgb * a
    return np.clip(buf, 0, 255).astype(np.uint8)


def _warp_part_chain(
    arr: np.ndarray,
    origin: tuple[float, float],
    angles_chain: list[tuple[tuple[float, float], float]],
) -> np.ndarray:
    """Apply exact chained Spine Y-up bone rotations about `(px, py)` in image coordinates."""
    H, W = arr.shape[:2]
    ox, oy = origin
    S = np.array([[1.0, 0.0, -ox], [0.0, -1.0, oy], [0.0, 0.0, 1.0]], dtype=np.float64)
    Sinv = np.array([[1.0, 0.0, ox], [0.0, -1.0, oy], [0.0, 0.0, 1.0]], dtype=np.float64)
    M_sp = np.eye(3, dtype=np.float64)
    for (px, py), deg in angles_chain:
        spx, spy = px - ox, oy - py
        rad = math.radians(deg)
        c, s = math.cos(rad), math.sin(rad)
        T1 = np.array([[1.0, 0.0, spx], [0.0, 1.0, spy], [0.0, 0.0, 1.0]])
        R = np.array([[c, -s, 0.0], [s, c, 0.0], [0.0, 0.0, 1.0]])
        T2 = np.array([[1.0, 0.0, -spx], [0.0, 1.0, -spy], [0.0, 0.0, 1.0]])
        M_sp = M_sp @ (T1 @ R @ T2)
    A = (Sinv @ M_sp @ S)[:2, :].astype(np.float32)
    return cv2.warpAffine(arr, A, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))


def _render_tile(
    layers: list[tuple[np.ndarray, bool]],
    title: str,
    tw: int = 380,
    th: int = 500,
    crop_box: tuple[int, int, int, int] | None = None,
    floor_y: int | None = None,
) -> Image.Image:
    comp = _comp_on_dark(layers)
    if crop_box is not None:
        x0, y0, x1, y1 = crop_box
        comp = comp[y0:y1, x0:x1]
    if floor_y is not None:
        fy = floor_y - (crop_box[1] if crop_box else 0)
        if 0 <= fy < comp.shape[0]:
            comp[fy:fy + 2, :, :] = [110, 145, 195]
    ch, cw = comp.shape[:2]
    scale = min((tw - 12) / cw, (th - 34) / ch)
    nw, nh = max(1, int(round(cw * scale))), max(1, int(round(ch * scale)))
    resized = Image.fromarray(comp).resize((nw, nh), Image.Resampling.LANCZOS)
    tile = Image.new('RGB', (tw, th), (26, 30, 38))
    tile.paste(resized, ((tw - nw) // 2, 28 + (th - 30 - nh) // 2))
    d = ImageDraw.Draw(tile)
    d.rectangle([0, 0, tw, 24], fill=(12, 16, 22))
    d.text((8, 5), title, fill=(255, 232, 150))
    return tile


def build_audit_board(
    master_raw: np.ndarray,
    parts: dict[str, np.ndarray],
    meta: dict[str, dict],
    out_path: Path,
) -> None:
    TW, TH = 380, 500
    ORIGIN = (475.0, 95.0)
    NECK_P = (635.0, 182.0)
    SHELL_P = (590.0, 336.0)

    idle_layers = [
        (parts['stem_hook'], False),
        (parts['stem_neck'], False),
        (parts['cocoon_interior'], False),
        (parts['inner_eyes_upper'], False),
        (parts['inner_eyes_upper_glow'], True),
        (parts['lower_core_orb'], False),
        (parts['lower_core_orb_glow'], True),
        (parts['lower_side_eyes_l'], False),
        (parts['lower_side_eyes_l_glow'], True),
        (parts['lower_side_eyes_r'], False),
        (parts['lower_side_eyes_r_glow'], True),
        (parts['web_strands_lower'], False),
        (parts['cocoon_silk_front'], False),
    ]

    # Exact ±26° pendulum whip seam tests (rigid upper bound; Spine weighted stem_neck is even smoother!)
    r_hook = _warp_part_chain(parts['stem_hook'], ORIGIN, [(ORIGIN, 8.0)])
    r_neck = _warp_part_chain(parts['stem_neck'], ORIGIN, [(ORIGIN, 8.0), (NECK_P, 9.0)])
    r_shell = _warp_part_chain(parts['cocoon_silk_front'], ORIGIN, [(ORIGIN, 8.0), (NECK_P, 9.0), (SHELL_P, 6.0)])

    l_hook = _warp_part_chain(parts['stem_hook'], ORIGIN, [(ORIGIN, -9.0)])
    l_neck = _warp_part_chain(parts['stem_neck'], ORIGIN, [(ORIGIN, -9.0), (NECK_P, -11.0)])
    l_shell = _warp_part_chain(parts['cocoon_silk_front'], ORIGIN, [(ORIGIN, -9.0), (NECK_P, -11.0), (SHELL_P, -6.0)])

    harden_full_layers = [
        (parts['stem_hook'], False),
        (parts['stem_neck'], False),
        (parts['cocoon_harden'], False),
        (parts['cocoon_harden_slit_glow'], True),
    ]

    row0 = [
        _render_tile([(master_raw, False)], 'Master Reference', TW, TH),
        _render_tile(idle_layers, 'Rebuilt Idle (1:1 Check)', TW, TH),
        _render_tile([(r_hook, False), (r_neck, False), (r_shell, False)], 'Seam Check +23° Haul-Back', TW, TH, crop_box=(160, 20, 820, 660)),
        _render_tile([(l_hook, False), (l_neck, False), (l_shell, False)], 'Seam Check -26° Catapult', TW, TH, crop_box=(120, 20, 780, 660)),
        _render_tile(harden_full_layers, 'Hand-Painted cocoon_harden + Glow', TW, TH),
        _render_tile([(parts['cocoon_dead_husk'], False)], 'Hand-Painted Dead Husk (Floor)', TW, TH, crop_box=(10, 610, 886, 1170), floor_y=int(DEAD_HUSK_BOTTOM_Y)),
    ]

    row1 = [
        _render_tile([(parts['stem_hook'], False)], f"stem_hook (y={meta['stem_hook']['y']}..{meta['stem_hook']['y']+meta['stem_hook']['h']})", TW, TH, crop_box=(200, 30, 720, 235)),
        _render_tile([(parts['stem_neck'], False)], f"stem_neck (y={meta['stem_neck']['y']}..{meta['stem_neck']['y']+meta['stem_neck']['h']})", TW, TH, crop_box=(450, 125, 745, 480)),
        _render_tile([(parts['cocoon_silk_front'], False)], f"cocoon_silk_front (y={meta['cocoon_silk_front']['y']}..)", TW, TH),
        _render_tile([(parts['cocoon_harden'], False)], f"cocoon_harden (y={meta['cocoon_harden']['y']}..)", TW, TH),
        _render_tile([(parts['cocoon_harden'], False), (parts['cocoon_harden_slit_glow'], True)], 'harden_slit_glow (Zoom)', TW, TH, crop_box=(340, 390, 580, 620)),
        _render_tile([(parts['lower_core_orb'], False), (parts['lower_core_orb_glow'], True)], 'lower_core_orb (Clean Round!)', TW, TH, crop_box=(300, 800, 555, 1060)),
    ]

    row2 = [
        _render_tile([(parts['inner_eyes_upper'], False), (parts['inner_eyes_upper_glow'], True)], 'inner_eyes_upper', TW, TH, crop_box=(235, 425, 675, 595)),
        _render_tile([(parts['lower_side_eyes_l'], False), (parts['lower_side_eyes_l_glow'], True)], 'lower_side_eyes_l', TW, TH, crop_box=(230, 750, 440, 960)),
        _render_tile([(parts['lower_side_eyes_r'], False), (parts['lower_side_eyes_r_glow'], True)], 'lower_side_eyes_r', TW, TH, crop_box=(450, 870, 600, 1090)),
        _render_tile([(parts['web_strands_lower'], False)], 'web_strands_lower', TW, TH, crop_box=(220, 730, 615, 1090)),
        _render_tile([(parts['cocoon_interior'], False)], 'cocoon_interior', TW, TH),
        _render_tile([(parts['cocoon_dead_husk'], False)], f"dead_husk ({meta['cocoon_dead_husk']['w']}x{meta['cocoon_dead_husk']['h']})", TW, TH, crop_box=(0, 580, 896, 1180)),
    ]

    cols = 6
    sheet = Image.new('RGB', (TW * cols, TH * 3), (14, 16, 22))
    for r_i, row in enumerate((row0, row1, row2)):
        for c_i, tile in enumerate(row):
            sheet.paste(tile, (c_i * TW, r_i * TH))

    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out_path, quality=92)
    print(f'[audit] Saved cocoon remake board -> {out_path}')


# ==============================================================================
# MAIN PIPELINE
# ==============================================================================
def run(audit_out: Path = DEFAULT_AUDIT) -> dict[str, dict]:
    raw = np.array(Image.open(SRC).convert('RGBA'))
    im = defringe_white_halo_strong(raw)
    harden_raw = np.array(Image.open(HARDEN_SRC).convert('RGBA'))
    dead_husk_raw = np.array(Image.open(DEAD_HUSK_SRC).convert('RGBA'))

    DEST.mkdir(parents=True, exist_ok=True)
    for old_png in DEST.rglob('*.png'):
        old_png.unlink()

    im_bridged, stem_shell = build_stem_and_shell(im)
    interior_eyes = build_interior_and_eyes(im_bridged, stem_shell['cocoon_shell_solid'])
    hardening = build_hardening_parts(harden_raw)
    dead_husk = build_dead_husk(dead_husk_raw, (im.shape[0], im.shape[1]))

    all_parts: dict[str, np.ndarray] = {
        'stem_hook': stem_shell['stem_hook'],
        'stem_neck': stem_shell['stem_neck'],
        **interior_eyes,
        **hardening,
        'cocoon_dead_husk': dead_husk,
    }

    meta: dict[str, dict] = {}
    for pname, pim in all_parts.items():
        meta[pname] = crop_and_save(pim, DEST, pname, pad=4)
    (DEST / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'[parts_cocoon] Exported {len(all_parts)} parts + meta.json -> {DEST}')

    build_audit_board(raw, all_parts, meta, audit_out)
    return meta


def main() -> None:
    parser = argparse.ArgumentParser(description='Generate remake parts for hanging_cocoon.')
    parser.add_argument('--audit-out', type=Path, default=DEFAULT_AUDIT, help='Path to output audit JPEG.')
    args = parser.parse_args()
    run(args.audit_out)


if __name__ == '__main__':
    main()
