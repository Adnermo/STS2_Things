#!/usr/bin/env python3
"""
Deterministic surgical refinement helpers for Act 3 "The Journey" Corridor rest site
("断廊悬空云海台 / The Broken Sky-Bridge Overlook"):
  1. Replaces Defect's opaque charcoal rear iron ball with an authentic Mega Crit lineless matte-gouache
     translucent glowing Cracked Core glass sphere (100% pixel-identical outer silhouette, alpha, limbs,
     head/hose, and 3-tail teal cape UV bounds).
  2. Replaces Regent's limbless orange lump with the canonical sprawled 4-limbed faceless terracotta
     carved burl-wood swirl throne-bearer minion clutching the lower-right dark stone throne corner
     (with seamlessly restored wood-grain stone corner, contact AO shadows, and zero green fringe).

Coastal Station Defect & Regent stay untouched at their approved v9 sprites.
Preserves Corridor Regent's exact height (660px) and uses symmetric horizontal padding (354 -> 402)
so Centered=true runtime anchoring keeps the throne pixel-locked at its approved world coordinates.
"""

from __future__ import annotations

from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter


def extract_orb_from_dark_slate(orb_path: Path) -> Image.Image:
    """Extracts a circular Cracked Core glass sphere painted on flat #1B222C dark slate background."""
    arr = np.array(Image.open(orb_path).convert("RGB"), dtype=np.float32) / 255.0
    bg = np.median(
        np.concatenate([arr[:20, :, :].reshape(-1, 3), arr[-20:, :, :].reshape(-1, 3)]),
        axis=0,
    )
    dist = np.linalg.norm(arr - bg[None, None, :], axis=2)
    fg = dist > 0.08
    ys, xs = np.where(fg)
    x0, y0, x1, y1 = int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1
    sub = arr[y0:y1, x0:x1]
    h, w, _ = sub.shape

    # Border-only flood fill keeps thick dark internal glass fractures 100% opaque
    sub_dist = np.linalg.norm(sub - bg[None, None, :], axis=2)
    is_bg_cand = sub_dist < 0.065
    bg_mask = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()
    for x in range(w):
        if is_bg_cand[0, x]:
            bg_mask[0, x] = True
            q.append((0, x))
        if is_bg_cand[h - 1, x]:
            bg_mask[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if is_bg_cand[y, 0] and not bg_mask[y, 0]:
            bg_mask[y, 0] = True
            q.append((y, 0))
        if is_bg_cand[y, w - 1] and not bg_mask[y, w - 1]:
            bg_mask[y, w - 1] = True
            q.append((y, w - 1))
    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not bg_mask[ny, nx] and is_bg_cand[ny, nx]:
                bg_mask[ny, nx] = True
                q.append((ny, nx))

    alpha = (~bg_mask).astype(np.float32)
    a_im = Image.fromarray((alpha * 255.0).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(radius=1.2))
    alpha = np.array(a_im, dtype=np.float32) / 255.0
    rgba = np.dstack([sub, alpha])
    return Image.fromarray(np.clip(np.round(rgba * 255.0), 0, 255).astype(np.uint8), "RGBA")


def extract_minion_green(
    minion_path: Path,
    chroma_fn,
    target_orange_rgb: tuple[float, float, float],
    sat_mul: float = 0.95,
    soften: float = 0.0,
) -> Image.Image:
    """Extracts a terracotta burl-wood minion from flat #00FF00 green with thorough warm-edge despill."""
    raw = Image.open(minion_path).convert("RGB")
    rgba = chroma_fn(raw, "green", inner_holes=True, key_thresh=0.16, soft_band=0.18)
    r, g, b, a = rgba[:, :, 0], rgba[:, :, 1], rgba[:, :, 2], rgba[:, :, 3]

    # Warm terracotta always has R > G > B; clamp any residual green JPEG bleed strictly along borders
    semi = (a > 0.0) & (a < 0.97)
    g_cap = r * 0.66 + b * 0.20
    rgba[:, :, 1] = np.where(semi, np.minimum(g, g_cap), np.minimum(g, np.maximum(r * 0.84, b)))

    a_im = Image.fromarray(np.clip(np.round(a * 255.0), 0, 255).astype(np.uint8), "L")
    a_erode = np.array(a_im.filter(ImageFilter.MinFilter(3)), dtype=np.float32) / 255.0
    a = np.where(a < 0.90, a * 0.62 + a_erode * 0.38, a)
    a = np.where(a < 0.09, 0.0, a)
    rgba[:, :, 3] = a

    # Color-match terracotta midtone directly to Regent's own star-head wood tone
    orange_px = (a > 0.90) & (r > 0.45) & ((r - b) > 0.22)
    cur_mean = rgba[orange_px, :3].mean(axis=0)
    tgt = np.array(target_orange_rgb, dtype=np.float32) / 255.0
    gain = np.clip(tgt / np.maximum(cur_mean, 1e-4), 0.65, 1.25)
    rgb = rgba[:, :, :3] * gain[None, None, :]
    if sat_mul != 1.0:
        luma = (0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2])[:, :, None]
        rgb = luma + (rgb - luma) * sat_mul
    rgba[:, :, :3] = np.clip(rgb, 0.0, 1.0)

    ys, xs = np.where(a > 0.05)
    pad = 10
    x0, y0 = max(0, int(xs.min()) - pad), max(0, int(ys.min()) - pad)
    x1, y1 = min(rgba.shape[1], int(xs.max()) + pad + 1), min(rgba.shape[0], int(ys.max()) + pad + 1)
    out = Image.fromarray(np.clip(np.round(rgba[y0:y1, x0:x1] * 255.0), 0, 255).astype(np.uint8), "RGBA")

    if soften > 0.0:
        pm = np.array(out, dtype=np.float32) / 255.0
        pm[:, :, :3] *= pm[:, :, 3:4]
        pm_im = Image.fromarray(np.clip(np.round(pm * 255.0), 0, 255).astype(np.uint8), "RGBA").filter(
            ImageFilter.GaussianBlur(radius=soften)
        )
        pm2 = np.array(pm_im, dtype=np.float32) / 255.0
        sa = np.where(pm2[:, :, 3:4] > 1e-4, pm2[:, :, 3:4], 1.0)
        pm2[:, :, :3] = np.where(pm2[:, :, 3:4] > 1e-4, np.clip(pm2[:, :, :3] / sa, 0.0, 1.0), 0.0)
        out = Image.fromarray(np.clip(np.round(pm2 * 255.0), 0, 255).astype(np.uint8), "RGBA")
    return out


def _premul_resize(im: Image.Image, size: tuple[int, int]) -> Image.Image:
    pm = np.array(im.convert("RGBA"), dtype=np.float32) / 255.0
    pm[:, :, :3] *= pm[:, :, 3:4]
    pm_rs = np.array(
        Image.fromarray(np.clip(np.round(pm * 255.0), 0, 255).astype(np.uint8), "RGBA").resize(
            size, Image.Resampling.LANCZOS
        ),
        dtype=np.float32,
    ) / 255.0
    ra = pm_rs[:, :, 3:4]
    sa = np.where(ra > 1e-4, ra, 1.0)
    pm_rs[:, :, :3] = np.where(ra > 1e-4, np.clip(pm_rs[:, :, :3] / sa, 0.0, 1.0), 0.0)
    return Image.fromarray(np.clip(np.round(pm_rs * 255.0), 0, 255).astype(np.uint8), "RGBA")


def apply_corridor_defect_core(base_im: Image.Image, orb_path: Path) -> Image.Image:
    """
    Surgically replaces ONLY Corridor Defect's opaque charcoal rear iron torso sphere (684x675)
    with a rear-3/4 translucent glowing cyan Cracked Core glass sphere + top cloak overhang shadow
    + subtle bottom pelvis housing AO + delicate cyan bounce light on adjacent underside rims.
    Preserves 100% of alpha silhouette, head/hose, brass arms/legs, and 3-tail teal cape UV bounds.
    """
    arr = np.array(base_im.convert("RGBA"), dtype=np.float32) / 255.0
    h, w, _ = arr.shape
    r, g, b, a = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2], arr[:, :, 3]
    yy, xx = np.mgrid[0:h, 0:w]

    is_cloak = ((b - r) > 0.105) | ((g - r) > 0.088)
    is_brass = (r - b) > 0.068
    in_roi = (xx >= 145) & (xx <= 338) & (yy >= 224) & (yy <= 354)
    waist_y = 349.5 - ((xx - 239.0) ** 2) / 145.0
    above_waist = yy <= waist_y
    sphere_env = (((xx - 241.0) / 96.0) ** 2 + ((yy - 270.0) / 84.0) ** 2) <= 1.06

    cand = (a > 0.70) & in_roi & above_waist & sphere_env & (~is_cloak) & (~is_brass)
    core_mask = np.zeros((h, w), dtype=bool)
    seed_y, seed_x = 298, 240
    if not cand[seed_y, seed_x]:
        raise RuntimeError("Corridor Defect torso seed outside expected mask; check sprite geometry.")
    q: deque[tuple[int, int]] = deque([(seed_y, seed_x)])
    core_mask[seed_y, seed_x] = True
    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not core_mask[ny, nx] and cand[ny, nx]:
                core_mask[ny, nx] = True
                q.append((ny, nx))

    m_u8 = Image.fromarray((core_mask.astype(np.uint8) * 255), "L")
    m_closed = m_u8.filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.MinFilter(3))
    m_arr = (np.array(m_closed, dtype=np.float32) / 255.0) * (a > 0.5).astype(np.float32)
    m_inner = np.array(
        Image.fromarray((m_arr * 255.0).astype(np.uint8), "L").filter(ImageFilter.MinFilter(3)),
        dtype=np.float32,
    ) / 255.0
    m_soft = np.array(
        Image.fromarray((np.clip(m_arr * 0.55 + m_inner * 0.45, 0.0, 1.0) * 255.0).astype(np.uint8), "L").filter(
            ImageFilter.GaussianBlur(radius=1.15)
        ),
        dtype=np.float32,
    ) / 255.0
    m_soft *= a

    orb = extract_orb_from_dark_slate(orb_path)
    ow, oh = 194, 182
    orb_rs = _premul_resize(orb, (ow, oh))
    orb_np = np.array(orb_rs, dtype=np.float32) / 255.0
    orb_canvas = np.zeros((h, w, 4), dtype=np.float32)
    ox, oy = 239 - ow // 2, 266 - oh // 2
    orb_canvas[oy : oy + oh, ox : ox + ow] = orb_np

    cavity_col = np.array([0.07, 0.16, 0.21], dtype=np.float32)
    orb_rgb = orb_canvas[:, :, :3] * orb_canvas[:, :, 3:4] + cavity_col[None, None, :] * (1.0 - orb_canvas[:, :, 3:4])

    # Cohesive rear-3/4 twilight grading while keeping internal plasma energy orbs luminous
    luma_o = (0.299 * orb_rgb[:, :, 0] + 0.587 * orb_rgb[:, :, 1] + 0.114 * orb_rgb[:, :, 2])[:, :, None]
    hot_w = np.clip((luma_o - 0.70) / 0.26, 0.0, 1.0)
    mid_grade = np.array([0.74, 0.81, 0.86], dtype=np.float32)[None, None, :]
    orb_rgb = orb_rgb * (mid_grade * (1.0 - hot_w * 0.48) + hot_w * 0.48)

    # Top overhang shadow cast by teal cloak + deep socket AO along brass shoulders & waist housing
    cloak_dil = np.array(
        Image.fromarray(((is_cloak & (a > 0.5) & (yy < 295)).astype(np.uint8) * 255), "L").filter(
            ImageFilter.GaussianBlur(radius=11.0)
        ),
        dtype=np.float32,
    ) / 255.0
    cloak_ao = 1.0 - np.clip(cloak_dil * 0.74, 0.0, 0.48)
    edge_blur = np.array(
        Image.fromarray(((~core_mask).astype(np.uint8) * 255), "L").filter(ImageFilter.GaussianBlur(radius=5.5)),
        dtype=np.float32,
    ) / 255.0
    socket_ao = 1.0 - np.clip(edge_blur * 0.62, 0.0, 0.38)
    # Extra gentle bottom seating shadow right where glass meets the dark ribbed waist collar
    waist_seat = 1.0 - np.clip((yy - (waist_y - 11.0)) / 11.0, 0.0, 1.0) * 0.26
    orb_rgb *= (cloak_ao * socket_ao * waist_seat)[:, :, None]

    out = arr.copy()
    out[:, :, :3] = out[:, :, :3] * (1.0 - m_soft[:, :, None]) + orb_rgb * m_soft[:, :, None]

    # Delicate icy-cyan bounce light on adjacent cloak hem, inner brass arms, and top waist ring
    core_halo = np.array(
        Image.fromarray((core_mask.astype(np.uint8) * 255), "L").filter(ImageFilter.GaussianBlur(radius=8.5)),
        dtype=np.float32,
    ) / 255.0
    bounce_zone = np.clip(core_halo * (1.0 - m_soft), 0.0, 1.0) * a
    bounce_col = np.array([0.26, 0.78, 0.94], dtype=np.float32)[None, None, :]
    out[:, :, :3] = np.clip(out[:, :, :3] + bounce_col * (bounce_zone[:, :, None] * 0.16), 0.0, 1.0)
    out[:, :, 3] = arr[:, :, 3]
    return Image.fromarray(np.clip(np.round(out * 255.0), 0, 255).astype(np.uint8), "RGBA")


def apply_corridor_regent_minion(base_im: Image.Image, minion_path: Path, chroma_fn) -> Image.Image:
    """
    Replaces Corridor Regent's old limbless orange cinnamon-roll lump with the canonical sprawled
    4-limbed faceless terracotta burl-wood throne-bearer minion clutching the lower-right stone throne base.
    Uses symmetric pad_x=24 (354x660 -> 402x660) so Regent & throne stay pixel-locked at their anchor!
    """
    pad_x = 24
    src = np.array(base_im.convert("RGBA"), dtype=np.float32) / 255.0
    sh, sw, _ = src.shape
    w, h = sw + pad_x * 2, sh
    arr = np.zeros((h, w, 4), dtype=np.float32)
    arr[:, pad_x : pad_x + sw] = src

    yy, xx = np.mgrid[0:h, 0:w]
    ox = xx - pad_x

    # Measure exact clean straight right wall & bottom lip directly from original stone pixels!
    # Right edge runs cleanly along (304.5, 500) -> (319.5, 568) -> (326.8, 601.5)
    throne_right_x = 304.5 + (yy - 500.0) * (15.0 / 68.0)
    # Bottom edge runs cleanly along (176.0, 646.0) -> (224.0, 632.0) -> (326.8, 602.0)
    throne_bot_y = 646.0 - (ox - 176.0) * (44.0 / 150.8)
    in_throne_corner = (ox >= 214.0) & (ox <= throne_right_x) & (yy >= 548.0) & (yy <= throne_bot_y)

    r, g, b, a = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2], arr[:, :, 3]
    in_old_box = (ox >= 216.0) & (yy >= 550.0)
    is_old_orange = in_old_box & (a > 0.02) & (
        ((r - b) > 0.055) | ((g - b) > 0.048) | (ox > throne_right_x - 2.2) | (yy > throne_bot_y - 2.2)
    )
    old_dil = (
        np.array(Image.fromarray((is_old_orange.astype(np.uint8) * 255), "L").filter(ImageFilter.MaxFilter(7)), dtype=np.float32)
        > 127.0
    )

    # Clear all old lump pixels outside throne cleanly
    arr[old_dil & (~in_throne_corner)] = 0.0

    # Seamlessly reconstruct covered dark-slate wood-grain stone corner from clean band directly above (y=486..546)
    ref_patch = src[486:546, 206:301, :3].copy()
    rh, rw, _ = ref_patch.shape
    fill_px = old_dil & in_throne_corner
    fy, fx = np.where(fill_px)
    for py, px in zip(fy, fx):
        ox_i = px - pad_x
        sy = (py - 546) % (rh * 2)
        if sy >= rh:
            sy = rh * 2 - 1 - sy
        sx = int(np.clip(round(ox_i - 206.0 - (py - 546.0) * (15.0 / 68.0)), 0, rw - 1))
        col = ref_patch[sy, sx].copy()
        dist_bot = throne_bot_y[py, px] - py
        dist_right = throne_right_x[py, px] - ox_i
        edge_d = min(dist_bot, dist_right)
        if edge_d < 3.8:
            col *= 0.80 + 0.20 * (edge_d / 3.8)
        arr[py, px, :3] = col
        arr[py, px, 3] = float(np.clip(edge_d, 0.0, 1.0))

    throne_mask = arr[:, :, 3] > 0.50

    # Extract & grade canonical sprawled minion (matched to Corridor Regent star-head terracotta [174, 113, 61])
    minion = extract_minion_green(minion_path, chroma_fn, (166.0, 104.0, 55.0), sat_mul=0.95)
    m_rot = minion.rotate(-4.0, resample=Image.Resampling.BICUBIC, expand=True)
    mw = 126
    mh = int(round(m_rot.height * (mw / float(m_rot.width))))
    m_rs = _premul_resize(m_rot, (mw, mh))

    # Position so BOTH cute rounded paddle hands grip right onto the stone base lip while
    # the bottom-most tapered foot tip lands cleanly at y~648 (>=12px clear transparent bottom margin!)
    mx, my = pad_x + 236, 535
    m_full = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    m_full.paste(m_rs, (mx, my))
    ma = np.array(m_full, dtype=np.float32) / 255.0

    # Soft contact shadow cast by minion's gripping hands & chest ONTO the stone throne surface
    m_blur = np.array(
        Image.fromarray((ma[:, :, 3] * 255.0).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(radius=4.0)),
        dtype=np.float32,
    ) / 255.0
    arr[:, :, :3] *= (1.0 - np.clip(m_blur * 0.44, 0.0, 0.40) * throne_mask.astype(np.float32))[:, :, None]

    # Subtle ambient crevice shading on minion's inner-left shoulder where it leans against the dark stone corner
    t_blur = np.array(
        Image.fromarray((throne_mask.astype(np.uint8) * 255), "L").filter(ImageFilter.GaussianBlur(radius=7.0)),
        dtype=np.float32,
    ) / 255.0
    in_crevice = (ox >= 272) & (ox <= 326) & (yy >= 570) & (yy <= 616)
    crevice_ao = np.array(
        Image.fromarray((in_crevice.astype(np.uint8) * 255), "L").filter(ImageFilter.GaussianBlur(radius=5.0)),
        dtype=np.float32,
    ) / 255.0
    ma[:, :, :3] *= (1.0 - crevice_ao * t_blur * 0.24)[:, :, None]

    src_a = ma[:, :, 3:4]
    dst_a = arr[:, :, 3:4]
    out_a = src_a + dst_a * (1.0 - src_a)
    safe_a = np.where(out_a > 1e-5, out_a, 1.0)
    out_rgb = (ma[:, :, :3] * src_a + arr[:, :, :3] * dst_a * (1.0 - src_a)) / safe_a
    out = np.concatenate([np.clip(out_rgb, 0.0, 1.0), np.clip(out_a, 0.0, 1.0)], axis=2)
    return Image.fromarray(np.clip(np.round(out * 255.0), 0, 255).astype(np.uint8), "RGBA")
