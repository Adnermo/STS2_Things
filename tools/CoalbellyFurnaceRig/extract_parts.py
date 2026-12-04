"""Multi-part 2.5D RGBA extractor & matte-gouache VFX generator for ThingsCoalbellyFurnace (燃煤胃炉).

Takes approved V6-B hero RGBA (900x900 straight alpha, needle-free foreshortened oval gauges):
  source_assets/monsters/coalbelly_furnace/v6b_1pt_cutout_900.png
Extends far-right flat riveted barrel +200px seamlessly to 1100x900 (leaving x=0..899 untouched),
surgically extracts and inpaints every articulated sub-part, builds un-foreshortened circular
planes for wobble-free 360° 1-point perspective rotation (valve_wheel, micro_valve, main & aux
gauge needles), constructs the charred glowing-rim inner face of the toothed arched furnace door
for edge-on attachment swap (zero negative scales!), and paints crisp STS2 matte-gouache VFX.
"""
from __future__ import annotations

import json
import math
import os
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC = ROOT / 'source_assets/monsters/coalbelly_furnace/v6b_1pt_cutout_900.png'
PARTS = HERE / 'parts'
OUT = HERE / 'out'

CW, CH = 1100, 900

# Exact measured V6-B feature geometry (shared with rigdef.py via meta.json + constants)
VALVE_WHEEL_C = (441.4, 394.4)
VALVE_WHEEL_PLANE = (0.97, 35.18 / 60.47, 1.0, 0.0, 0.0)   # (rot_spine_deg, sx, sy, shx, shy)

MICRO_VALVE_C = (165.2, 310.0)
MICRO_VALVE_PLANE = (-1.61, 11.80 / 20.51, 1.0, 0.0, 0.0)

MAIN_GAUGE_C = (323.0, 245.75)
MAIN_GAUGE_ELL = (325.80, 246.40, 35.96, 53.17, 11.19)     # cx, cy, rx, ry, cv_angle_deg
MAIN_GAUGE_PLANE = (-11.19, 35.96 / 53.17, 1.0, 0.0, 0.0)

AUX_GAUGE_C = (347.5, 330.3)
AUX_GAUGE_PLANE = (-5.08, 16.29 / 22.95, 1.0, 0.0, 0.0)

DOOR_HINGE_POS = (172.0, 456.0)
DOOR_LATCH_POS = (325.0, 505.0)
WHISTLE_CAP_POS = (322.0, 43.0)


def _plane_mat_img(center: tuple[float, float], plane: tuple[float, float, float, float, float]) -> np.ndarray:
    """2x3 affine matrix mapping un-foreshortened circular image coords -> foreshortened V6-B image coords.

    Matches Spine Y-up bone setup matrix `M = [[cos(ax)*sx, cos(ay)*sy], [sin(ax)*sx, sin(ay)*sy]]`
    conjugated by `J = diag(1, -1)` around `center`.
    """
    rot, sx, sy, shx, shy = plane
    ax = math.radians(rot + shx)
    ay = math.radians(rot + 90.0 + shy)
    # In Spine Y-up: dx_s = a*lx + b*ly, dy_s = c*lx + d*ly
    a, b = math.cos(ax) * sx, math.cos(ay) * sy
    c, d = math.sin(ax) * sx, math.sin(ay) * sy
    # In Image Y-down: dy_i = -dy_s, ly = -ly_i => J @ M @ J = [[a, -b], [-c, d]]
    cx, cy = center
    A = np.array([[a, -b], [-c, d]], dtype=np.float64)
    t = np.array([cx, cy], dtype=np.float64) - A @ np.array([cx, cy], dtype=np.float64)
    return np.array([[A[0, 0], A[0, 1], t[0]], [A[1, 0], A[1, 1], t[1]]], dtype=np.float64)


def _inv_affine(M: np.ndarray) -> np.ndarray:
    A = M[:, :2]
    t = M[:, 2]
    Ai = np.linalg.inv(A)
    ti = -Ai @ t
    return np.array([[Ai[0, 0], Ai[0, 1], ti[0]], [Ai[1, 0], Ai[1, 1], ti[1]]], dtype=np.float64)


def save_part(meta: dict, name: str, rgba: np.ndarray, origin_xy: tuple[float, float] = (0.0, 0.0), pad: int = 2) -> None:
    """Save tight straight-alpha RGBA PNG and record exact working-canvas top-left coordinates."""
    a = rgba[..., 3]
    ys, xs = np.where(a > 0)
    assert len(xs) > 0, f'Part {name} is completely empty!'
    h, w = rgba.shape[:2]
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(w, int(xs.max()) + pad + 1)
    y1 = min(h, int(ys.max()) + pad + 1)
    crop = rgba[y0:y1, x0:x1].copy()
    # Zero RGB strictly where alpha==0 to avoid stray halos before atlas bleed
    crop[crop[..., 3] == 0, :3] = 0
    Image.fromarray(crop, 'RGBA').save(PARTS / f'{name}.png', optimize=True)
    meta[name] = {
        'x': round(float(origin_xy[0] + x0), 3),
        'y': round(float(origin_xy[1] + y0), 3),
        'w': int(x1 - x0),
        'h': int(y1 - y0),
    }


def save_full_box(meta: dict, name: str, rgba: np.ndarray, x0: float, y0: float) -> None:
    crop = rgba.copy()
    crop[crop[..., 3] == 0, :3] = 0
    Image.fromarray(crop, 'RGBA').save(PARTS / f'{name}.png', optimize=True)
    meta[name] = {
        'x': round(float(x0), 3),
        'y': round(float(y0), 3),
        'w': int(crop.shape[1]),
        'h': int(crop.shape[0]),
    }


def poly_mask(shape: tuple[int, int], pts: list[tuple[float, float]], feather: float = 0.0) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    arr = np.round(np.array(pts, dtype=np.float32)).astype(np.int32)
    cv2.fillPoly(m, [arr], 255)
    f = m.astype(np.float32) / 255.0
    if feather > 0.0:
        f = cv2.GaussianBlur(f, (0, 0), feather)
    return f


def inpaint_rgb(img_rgba: np.ndarray, mask_bool: np.ndarray, radius: int = 6) -> None:
    """Clean Telea inpainting inside opaque boiler pixels, leaving transparent sky untouched."""
    m8 = (mask_bool & (img_rgba[..., 3] > 20)).astype(np.uint8) * 255
    if not m8.any():
        return
    bgr = cv2.cvtColor(img_rgba[..., :3], cv2.COLOR_RGB2BGR)
    out = cv2.inpaint(bgr, m8, radius, cv2.INPAINT_TELEA)
    rgb = cv2.cvtColor(out, cv2.COLOR_BGR2RGB)
    sel = m8 > 0
    img_rgba[sel, :3] = rgb[sel]


def build_extended_canvas(raw: np.ndarray) -> np.ndarray:
    """Extend 900x900 V6-B cutout +200px rightward to 1100x900, preserving x=0..899 BIT-EXACT!"""
    ext = np.zeros((CH, CW, 4), dtype=np.uint8)
    ext[:, :900] = raw

    # Clean flat riveted iron barrel strip right of the last brass vertical rib (x=809):
    # Use x=818..898 (81px wide, pure horizontal iron plates with seams at y~188, 349, 537).
    strip = raw[:, 818:899].astype(np.float32)  # shape (900, 81, 4)
    sw = strip.shape[1]
    strip_flip = strip[:, ::-1, :].copy()

    # Build a 220px continuous strip by cross-fading mirrored/unmirrored horizontal tiles
    ext_w = 200
    out_r = np.zeros((CH, ext_w, 4), dtype=np.float32)
    tiles = [strip_flip, strip, strip_flip, strip]
    ov = 14
    cur = 0
    for ti, tl in enumerate(tiles):
        if cur >= ext_w:
            break
        take = min(sw, ext_w - cur)
        if ti == 0:
            # First column matches x=898 seamlessly because strip_flip[:, 0] == raw[:, 898]!
            out_r[:, cur:cur + take] = tl[:, :take]
            cur += sw - ov
        else:
            blend_len = min(ov, take)
            w = np.linspace(0.0, 1.0, blend_len, dtype=np.float32)[None, :, None]
            out_r[:, cur:cur + blend_len] = out_r[:, cur:cur + blend_len] * (1.0 - w) + tl[:, :blend_len] * w
            if take > blend_len:
                out_r[:, cur + blend_len:cur + take] = tl[:, blend_len:take]
            cur += sw - ov

    # Keep top horizontal rim (y=110) and bottom horizontal edge (y=814) razor-flat like x=898
    edge_a = raw[:, 896:899, 3].mean(axis=1, keepdims=True)
    out_r[..., 3] = np.repeat(edge_a, ext_w, axis=1)

    # Subtle matte-gouache value darkening & horizontal brush softening toward far-right (x=900..1099)
    # so the extended barrel recedes naturally off-screen with zero copy-paste rhythm!
    t_x = np.linspace(0.0, 1.0, ext_w, dtype=np.float32)[None, :, None]
    shade = 1.0 - 0.085 * (t_x ** 1.15)
    out_r[..., :3] *= shade

    # Blend 25% horizontally smoothed row-average (from x=825..898) inside x=918..1099 to calm mirrored rust
    row_avg = np.median(raw[:, 822:898, :3].astype(np.float32), axis=1, keepdims=True)
    calm_w = np.clip((np.arange(ext_w, dtype=np.float32) - 10.0) / 36.0, 0.0, 0.35)[None, :, None]
    out_r[..., :3] = out_r[..., :3] * (1.0 - calm_w) + (row_avg * shade) * calm_w

    # Paint two subtle low-contrast flat-gouache rust washes + crisp tiny steel rivets along horizontal plate seams
    overlay = Image.fromarray(np.clip(out_r, 0, 255).astype(np.uint8), 'RGBA')
    od = ImageDraw.Draw(overlay, 'RGBA')
    # Subtle matte-gouache warm dark-rust blotches matching V6-B iron weathering
    od.polygon([(48, 212), (108, 206), (132, 236), (88, 266), (42, 248)], fill=(70, 50, 42, 42))
    od.polygon([(115, 392), (178, 378), (195, 442), (146, 468), (104, 434)], fill=(66, 48, 40, 46))
    od.polygon([(26, 582), (82, 566), (96, 620), (42, 646)], fill=(62, 46, 40, 38))
    # Subtle matte-gouache scratch pair
    od.line([(72, 276), (92, 314)], fill=(84, 86, 94, 45), width=2)
    od.line([(81, 282), (96, 310)], fill=(30, 31, 36, 50), width=1)
    # Clean horizontal seam rivets matching existing iron rivets near y=188, 349, 537
    for seam_y in (179, 198, 339, 359, 526, 547):
        for rx in (44, 102, 160):
            od.ellipse([rx - 2, seam_y - 2, rx + 2, seam_y + 2], fill=(24, 25, 30, 175))
            od.ellipse([rx - 2, seam_y - 2, rx + 1, seam_y + 1], fill=(78, 80, 88, 165))

    ext[:, 900:] = np.array(overlay, dtype=np.uint8)
    # Guarantee x=900 seam blends cleanly with x=899 over 4px without touching x<=899!
    seam_ref = raw[:, 899:900, :3].astype(np.float32)
    for dx in range(4):
        w = (dx + 1) / 5.0
        ext[:, 900 + dx, :3] = np.clip(seam_ref[:, 0] * (1.0 - w) + ext[:, 900 + dx, :3] * w, 0, 255).astype(np.uint8)
    # Zero RGB outside alpha on extended region
    ext[:, 900:][ext[:, 900:, 3] == 0, :3] = 0
    return ext


def extract_unfocussed_circular(
    src_rgba: np.ndarray,
    part_mask: np.ndarray,
    center: tuple[float, float],
    plane: tuple[float, float, float, float, float],
    half_size: int,
) -> tuple[np.ndarray, tuple[float, float]]:
    """Extract masked region and de-foreshorten into un-foreshortened circular PNG centered on `center`."""
    isolated = src_rgba.copy()
    isolated[..., 3] = np.clip(isolated[..., 3].astype(np.float32) * part_mask, 0, 255).astype(np.uint8)
    # Dilate isolated RGB outward slightly before warping to eliminate dark interpolation fringe
    rgb = isolated[..., :3].astype(np.float32)
    al = isolated[..., 3].astype(np.float32)
    known = al > 12
    for _ in range(3):
        kd = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        sm = cv2.blur(rgb * known[..., None], (3, 3))
        ct = cv2.blur(known.astype(np.float32), (3, 3))
        new = kd & (~known)
        rgb[new] = sm[new] / np.maximum(ct[new, None], 1e-6)
        known = kd

    M_fwd = _plane_mat_img(center, plane)
    M_inv = _inv_affine(M_fwd)
    cx, cy = center
    x0 = cx - half_size
    y0 = cy - half_size
    size = half_size * 2
    # Shift destination so (cx, cy) lands at (half_size, half_size)
    M_shift = M_inv.copy()
    M_shift[0, 2] -= x0
    M_shift[1, 2] -= y0

    w_rgb = cv2.warpAffine(rgb, M_shift, (size, size), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)
    w_al = cv2.warpAffine(al, M_shift, (size, size), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_CONSTANT, borderValue=0.0)
    out = np.dstack([np.clip(w_rgb, 0, 255), np.clip(w_al, 0, 255)]).astype(np.uint8)
    out[out[..., 3] < 4, 3] = 0
    return out, (x0, y0)


def build_door_open_inner(door_canvas: np.ndarray, meta_door: dict) -> tuple[np.ndarray, tuple[float, float]]:
    """Build charred, firebox-rim-lit INNER face of the arched toothed 5-slot grate door swung wide outward-left.

    Mounted on `door_hinge` (172, 456), extending LEFT of the hinge over the burgundy carpet so during
    `blowout` / `reclose`, swapping from `furnace_door` to `furnace_door_open_inner` at `sx=0.14`
    produces a continuous 3D outward swing with strictly positive `sx >= 0.14` (neg_scales == 0!).
    """
    hx, hy = DOOR_HINGE_POS
    dx0, dy0 = int(meta_door['x']), int(meta_door['y'])
    dw, dh = int(meta_door['w']), int(meta_door['h'])
    patch = door_canvas[dy0:dy0 + dh, dx0:dx0 + dw].copy()

    # Warp perspective: mirror horizontally around hinge x=hx, opening outward-left (~122° swing).
    # Closed door spans approximately:
    #   hinge top (172, 384), hinge bot (172, 506)
    #   latch top (336, 434), latch bot (338, 588)
    # Open outward-left (~122°): hinge stays bolted at (172, 384)..(172, 506);
    # free edge swings left & slightly closer to viewer (slight vertical expansion + gentle downward slant):
    #   free top (44, 396), free bot (42, 548)
    src_pts = np.float32([
        [hx - dx0, 384.0 - dy0],
        [hx - dx0, 506.0 - dy0],
        [338.0 - dx0, 424.0 - dy0],
        [338.0 - dx0, 586.0 - dy0],
    ])
    ox, oy = 18.0, 326.0
    OW, OH = 174, 266
    dst_pts = np.float32([
        [hx - ox, 384.0 - oy],
        [hx - ox, 506.0 - oy],
        [46.0 - ox, 392.0 - oy],
        [44.0 - ox, 542.0 - oy],
    ])
    Hmat = cv2.getPerspectiveTransform(src_pts, dst_pts)

    # RGB color-bleed before warping to prevent dark halo on punched grate slot rims
    rgb = patch[..., :3].astype(np.float32)
    al = patch[..., 3].astype(np.float32)
    known = al > 16
    for _ in range(3):
        kd = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        sm = cv2.blur(rgb * known[..., None], (3, 3))
        ct = cv2.blur(known.astype(np.float32), (3, 3))
        new = kd & (~known)
        rgb[new] = sm[new] / np.maximum(ct[new, None], 1e-6)
        known = kd

    w_rgb = cv2.warpPerspective(rgb, Hmat, (OW, OH), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
    w_al = cv2.warpPerspective(al, Hmat, (OW, OH), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0.0)

    # Add 3D cast-iron slab edge thickness (shifted 7px left-down behind main inner face)
    thick = np.zeros((OH, OW, 4), dtype=np.float32)
    shift_m = np.float32([[1, 0, -6.5], [0, 1, 2.0]])
    t_al = cv2.warpAffine(w_al, shift_m, (OW, OH), flags=cv2.INTER_LINEAR, borderValue=0.0)
    thick[..., 0] = 32.0
    thick[..., 1] = 28.0
    thick[..., 2] = 32.0
    thick[..., 3] = np.clip(t_al * 0.96, 0, 255)

    # Shade inner face as soot-charred heavy cast iron kissed by glowing orange firebox light (stronger toward right hinge!)
    solid = w_al > 20
    xs_grid = np.linspace(0.0, 1.0, OW, dtype=np.float32)[None, :]
    ys_grid = np.linspace(0.0, 1.0, OH, dtype=np.float32)[:, None]
    # Inner face darkening (charred soot core)
    char = w_rgb * np.array([0.74, 0.66, 0.64], dtype=np.float32)
    # Warm glowing firebox bounce stronger near right (hinge closer to fire) & lower-middle opening
    bounce = np.clip(0.22 + 0.68 * (xs_grid ** 1.15), 0.0, 1.0) * (1.0 - 0.35 * np.abs(ys_grid - 0.52))
    # Edge rim light along inner grate bar edges facing right (toward firebox)
    al_shift_r = np.roll(w_al, -3, axis=1)
    al_shift_u = np.roll(w_al, 3, axis=0)
    rim_fire = np.clip((w_al - al_shift_r) / 255.0, 0.0, 1.0) * 0.85 + np.clip((w_al - al_shift_u) / 255.0, 0.0, 1.0) * 0.45
    rim_fire = cv2.GaussianBlur(rim_fire, (3, 3), 0.7) * (0.45 + 0.55 * xs_grid)

    inner_rgb = char.copy()
    inner_rgb[..., 0] += bounce * 42.0 + rim_fire * 155.0
    inner_rgb[..., 1] += bounce * 18.0 + rim_fire * 76.0
    inner_rgb[..., 2] += bounce * 4.0 + rim_fire * 18.0

    # Composite inner face over thickness slab
    fa = (w_al / 255.0)[..., None]
    ta = (thick[..., 3] / 255.0)[..., None]
    out_a = fa + ta * (1.0 - fa)
    out_rgb = (inner_rgb * fa + thick[..., :3] * ta * (1.0 - fa)) / np.maximum(out_a, 1e-6)
    res = np.dstack([np.clip(out_rgb, 0, 255), np.clip(out_a * 255.0, 0, 255)]).astype(np.uint8)

    # Crisp inner dark iron outline + twin heavy hinge knuckle bolts right at (hx-ox, 416-oy) & (hx-ox, 490-oy)
    pil = Image.fromarray(res, 'RGBA')
    d = ImageDraw.Draw(pil, 'RGBA')
    hx_l = int(round(hx - ox))
    for hy_w in (418, 490):
        hy_l = int(round(hy_w - oy))
        d.rounded_rectangle([hx_l - 8, hy_l - 11, hx_l + 5, hy_l + 11], radius=3, fill=(52, 46, 46, 255), outline=(22, 18, 20, 255), width=2)
        d.ellipse([hx_l - 3, hy_l - 4, hx_l + 2, hy_l + 2], fill=(124, 102, 68, 255))
    # Small inner latch hook peeking off free left edge
    d.rounded_rectangle([38, int(round(472 - oy)), 54, int(round(486 - oy))], radius=2, fill=(44, 38, 40, 255), outline=(18, 16, 18, 255), width=1)

    return np.array(pil, dtype=np.uint8), (ox, oy)


def paint_gauges() -> tuple[tuple[np.ndarray, tuple[float, float]], tuple[np.ndarray, tuple[float, float]]]:
    """Paint crisp vintage STS2 dark-iron/crimson-tipped needles in un-foreshortened circular space (pointing UP/+Y)."""
    # 1. Main pressure gauge needle (center at MAIN_GAUGE_C, R_tip = 37.5px <= 0.78 nearest cream rim!)
    hs = 56
    sz = hs * 2
    im = Image.new('RGBA', (sz, sz), (0, 0, 0, 0))
    d = ImageDraw.Draw(im, 'RGBA')
    cx = cy = hs
    # Subtle soft warm shadow slightly offset
    d.polygon([(cx + 1.5, cy - 36.5), (cx + 5.2, cy + 2), (cx + 2.5, cy + 12), (cx - 1.5, cy + 12), (cx - 3.5, cy + 2)], fill=(45, 32, 24, 72))
    # Bold wrought-iron shaft + counterweight tail
    d.polygon([
        (cx, cy - 37.5),
        (cx + 2.6, cy - 22.0),
        (cx + 4.4, cy + 1.5),
        (cx + 3.4, cy + 11.5),
        (cx - 3.4, cy + 11.5),
        (cx - 4.4, cy + 1.5),
        (cx - 2.6, cy - 22.0),
    ], fill=(32, 26, 28, 255))
    # Teardrop counterweight bob
    d.ellipse([cx - 5.2, cy + 7.2, cx + 5.2, cy + 16.5], fill=(34, 28, 30, 255), outline=(18, 14, 16, 255), width=1)
    # Crisp high-contrast crimson pointer tip (upper 16px) — instantly readable at combat zoom!
    d.polygon([
        (cx, cy - 37.5),
        (cx + 2.9, cy - 21.0),
        (cx, cy - 17.5),
        (cx - 2.9, cy - 21.0),
    ], fill=(198, 42, 34, 255))
    # Specular ridge along left facet of tip
    d.line([(cx - 0.6, cy - 35.5), (cx - 1.5, cy - 21.5)], fill=(238, 108, 86, 210), width=1)
    # Dark outer rim on iron blade highlight
    d.line([(cx - 1.8, cy - 18.0), (cx - 2.6, cy - 2.0)], fill=(78, 72, 74, 190), width=1)
    # Vintage brass central rivet cap (matching V6-B bezel brass!)
    d.ellipse([cx - 6.6, cy - 6.6, cx + 6.6, cy + 6.6], fill=(30, 24, 22, 255))
    d.ellipse([cx - 5.1, cy - 5.1, cx + 5.1, cy + 5.1], fill=(156, 128, 66, 255))
    d.ellipse([cx - 3.5, cy - 3.8, cx + 2.5, cy + 2.2], fill=(208, 180, 108, 255))
    d.ellipse([cx - 1.6, cy - 1.6, cx + 1.6, cy + 1.6], fill=(64, 52, 34, 255))
    main_needle = (np.array(im, dtype=np.uint8), (MAIN_GAUGE_C[0] - hs, MAIN_GAUGE_C[1] - hs))

    # 2. Aux mini pressure gauge needle (center at AUX_GAUGE_C, R_tip = 14.5px)
    ahs = 24
    asz = ahs * 2
    aim = Image.new('RGBA', (asz, asz), (0, 0, 0, 0))
    ad = ImageDraw.Draw(aim, 'RGBA')
    ac = ahs
    ad.polygon([
        (ac, ac - 14.5),
        (ac + 2.1, ac + 1.0),
        (ac + 1.5, ac + 5.5),
        (ac - 1.5, ac + 5.5),
        (ac - 2.1, ac + 1.0),
    ], fill=(34, 28, 30, 255))
    ad.polygon([(ac, ac - 14.5), (ac + 1.5, ac - 8.2), (ac - 1.5, ac - 8.2)], fill=(176, 48, 36, 255))
    ad.ellipse([ac - 3.1, ac - 3.1, ac + 3.1, ac + 3.1], fill=(30, 24, 22, 255))
    ad.ellipse([ac - 2.1, ac - 2.1, ac + 2.1, ac + 2.1], fill=(172, 144, 80, 255))
    aux_needle = (np.array(aim, dtype=np.uint8), (AUX_GAUGE_C[0] - ahs, AUX_GAUGE_C[1] - ahs))
    return main_needle, aux_needle


def _ss_canvas(w: int, h: int, ss: int = 3) -> tuple[Image.Image, ImageDraw.ImageDraw, int]:
    """Create supersampled RGBA canvas for razor-crisp Mega Crit angular polygonal-lasso gouache."""
    im = Image.new('RGBA', (w * ss, h * ss), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im, 'RGBA'), ss


def _ss_poly(d: ImageDraw.ImageDraw, pts: list[tuple[float, float]], fill: tuple[int, int, int, int], ss: int = 3) -> None:
    d.polygon([(px * ss, py * ss) for px, py in pts], fill=fill)


def _ss_ell(d: ImageDraw.ImageDraw, box: list[float], fill: tuple[int, int, int, int], ss: int = 3) -> None:
    d.ellipse([v * ss for v in box], fill=fill)


def _ss_finish(im: Image.Image, w: int, h: int, blur_r: float = 0.0) -> np.ndarray:
    out = im.resize((w, h), Image.Resampling.LANCZOS)
    if blur_r > 0.0:
        out = out.filter(ImageFilter.GaussianBlur(radius=blur_r))
    return np.array(out, dtype=np.uint8)


def paint_flame_tongue(w: int, h: int, seed_shape: str) -> np.ndarray:
    """Paint crisp 3x-supersampled Mega Crit lineless angular matte-gouache flame tongue (base at bottom)."""
    im, d, ss = _ss_canvas(w, h, 3)
    if seed_shape == 'left':
        outer = [
            (w * 0.14, h * 0.98), (w * 0.04, h * 0.72), (w * 0.14, h * 0.44),
            (w * 0.08, h * 0.30), (w * 0.32, h * 0.16), (w * 0.44, h * 0.02),
            (w * 0.56, h * 0.24), (w * 0.78, h * 0.12), (w * 0.74, h * 0.34),
            (w * 0.94, h * 0.54), (w * 0.88, h * 0.96),
        ]
        mid = [
            (w * 0.22, h * 0.97), (w * 0.15, h * 0.72), (w * 0.28, h * 0.46),
            (w * 0.43, h * 0.16), (w * 0.55, h * 0.38), (w * 0.72, h * 0.27),
            (w * 0.82, h * 0.62), (w * 0.78, h * 0.96),
        ]
        core = [
            (w * 0.32, h * 0.97), (w * 0.28, h * 0.74), (w * 0.45, h * 0.38),
            (w * 0.58, h * 0.58), (w * 0.68, h * 0.50), (w * 0.70, h * 0.96),
        ]
        hot = [
            (w * 0.40, h * 0.96), (w * 0.38, h * 0.78), (w * 0.48, h * 0.60),
            (w * 0.60, h * 0.78), (w * 0.59, h * 0.96),
        ]
    elif seed_shape == 'center':
        outer = [
            (w * 0.12, h * 0.98), (w * 0.03, h * 0.70), (w * 0.16, h * 0.46),
            (w * 0.10, h * 0.26), (w * 0.30, h * 0.32), (w * 0.44, h * 0.02),
            (w * 0.58, h * 0.22), (w * 0.66, h * 0.16), (w * 0.84, h * 0.09),
            (w * 0.79, h * 0.36), (w * 0.96, h * 0.52), (w * 0.90, h * 0.98),
        ]
        mid = [
            (w * 0.21, h * 0.97), (w * 0.14, h * 0.68), (w * 0.28, h * 0.44),
            (w * 0.45, h * 0.14), (w * 0.58, h * 0.35), (w * 0.76, h * 0.24),
            (w * 0.84, h * 0.58), (w * 0.81, h * 0.97),
        ]
        core = [
            (w * 0.30, h * 0.97), (w * 0.27, h * 0.70), (w * 0.46, h * 0.32),
            (w * 0.60, h * 0.50), (w * 0.71, h * 0.44), (w * 0.72, h * 0.97),
        ]
        hot = [
            (w * 0.38, h * 0.97), (w * 0.36, h * 0.76), (w * 0.48, h * 0.52),
            (w * 0.62, h * 0.72), (w * 0.62, h * 0.97),
        ]
    else:
        outer = [
            (w * 0.10, h * 0.98), (w * 0.05, h * 0.60), (w * 0.22, h * 0.24),
            (w * 0.38, h * 0.34), (w * 0.56, h * 0.03), (w * 0.72, h * 0.28),
            (w * 0.88, h * 0.22), (w * 0.96, h * 0.62), (w * 0.86, h * 0.98),
        ]
        mid = [
            (w * 0.20, h * 0.97), (w * 0.17, h * 0.62), (w * 0.32, h * 0.38),
            (w * 0.55, h * 0.18), (w * 0.70, h * 0.44), (w * 0.82, h * 0.62),
            (w * 0.78, h * 0.97),
        ]
        core = [
            (w * 0.30, h * 0.97), (w * 0.31, h * 0.70), (w * 0.52, h * 0.38),
            (w * 0.68, h * 0.62), (w * 0.69, h * 0.97),
        ]
        hot = [
            (w * 0.40, h * 0.96), (w * 0.40, h * 0.78), (w * 0.52, h * 0.60),
            (w * 0.61, h * 0.78), (w * 0.60, h * 0.96),
        ]

    # Rich V6-B matched Mega Crit 4-tone matte-gouache palette (zero jagged aliasing!)
    _ss_poly(d, outer, (214, 84, 22, 242), ss)
    _ss_poly(d, mid, (248, 152, 42, 250), ss)
    _ss_poly(d, core, (255, 212, 92, 255), ss)
    _ss_poly(d, hot, (255, 242, 168, 255), ss)
    arr = _ss_finish(im, w, h, blur_r=0.25).astype(np.float32)
    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
    bot_fade = np.clip((1.0 - yy) / 0.14, 0.22, 1.0)
    arr[..., 3] *= bot_fade
    return np.clip(arr, 0, 255).astype(np.uint8)


def _paint_slag_chunk(w: int, h: int, variant: int) -> np.ndarray:
    """Paint crisp 3x-supersampled angular volcanic charcoal-slag stone matching things_slag_coal.png."""
    im, d, ss = _ss_canvas(w, h, 3)
    cx, cy = w * 0.5, h * 0.5
    if variant == 0:
        body = [(cx - 17, cy + 5), (cx - 14, cy - 11), (cx - 2, cy - 17), (cx + 13, cy - 12),
                (cx + 18, cy + 2), (cx + 10, cy + 15), (cx - 6, cy + 16)]
        top_facet = [(cx - 12, cy - 10), (cx - 2, cy - 15), (cx + 10, cy - 10), (cx + 4, cy - 2), (cx - 7, cy - 3)]
        dark_facet = [(cx - 15, cy + 4), (cx - 7, cy - 3), (cx - 2, cy + 12), (cx - 6, cy + 14)]
        crack_o = [(cx - 11, cy + 2), (cx - 2, cy - 1), (cx + 3, cy - 11), (cx + 6, cy - 1),
                   (cx + 15, cy + 3), (cx + 5, cy + 5), (cx + 2, cy + 13), (cx - 2, cy + 4)]
        crack_i = [(cx - 5, cy + 2), (cx, cy), (cx + 3, cy - 6), (cx + 4, cy + 1), (cx + 9, cy + 3), (cx + 2, cy + 4)]
    elif variant == 1:
        body = [(cx - 15, cy - 2), (cx - 4, cy - 15), (cx + 12, cy - 9), (cx + 16, cy + 6),
                (cx + 3, cy + 14), (cx - 11, cy + 11)]
        top_facet = [(cx - 12, cy - 2), (cx - 4, cy - 13), (cx + 9, cy - 7), (cx + 1, cy - 1)]
        dark_facet = [(cx + 1, cy - 1), (cx + 14, cy + 5), (cx + 3, cy + 12), (cx - 6, cy + 6)]
        crack_o = [(cx - 10, cy + 5), (cx - 1, cy + 1), (cx + 9, cy - 6), (cx + 3, cy + 3),
                   (cx + 10, cy + 9), (cx, cy + 6)]
        crack_i = [(cx - 4, cy + 4), (cx + 1, cy + 1), (cx + 5, cy - 2), (cx + 2, cy + 4)]
    elif variant == 2:
        body = [(cx - 18, cy + 1), (cx - 12, cy - 13), (cx + 3, cy - 16), (cx + 17, cy - 7),
                (cx + 16, cy + 9), (cx + 4, cy + 17), (cx - 12, cy + 13)]
        top_facet = [(cx - 10, cy - 11), (cx + 3, cy - 14), (cx + 13, cy - 6), (cx + 3, cy - 3), (cx - 7, cy - 5)]
        dark_facet = [(cx - 16, cy + 1), (cx - 7, cy - 4), (cx - 4, cy + 10), (cx - 11, cy + 12)]
        crack_o = [(cx - 12, cy - 6), (cx, cy - 1), (cx + 12, cy - 5), (cx + 4, cy + 2),
                   (cx + 11, cy + 10), (cx, cy + 5), (cx - 9, cy + 10), (cx - 3, cy + 2)]
        crack_i = [(cx - 5, cy - 2), (cx + 1, cy), (cx + 6, cy - 2), (cx + 2, cy + 3), (cx - 3, cy + 4)]
    else:
        body = [(cx - 12, cy + 4), (cx - 7, cy - 10), (cx + 7, cy - 12), (cx + 13, cy + 1),
                (cx + 5, cy + 11), (cx - 6, cy + 11)]
        top_facet = [(cx - 6, cy - 8), (cx + 6, cy - 10), (cx + 9, cy - 1), (cx - 2, cy - 2)]
        dark_facet = [(cx - 10, cy + 3), (cx - 2, cy - 1), (cx - 5, cy + 9)]
        crack_o = [(cx - 8, cy + 2), (cx, cy - 3), (cx + 9, cy - 5), (cx + 4, cy + 2), (cx + 3, cy + 9), (cx - 2, cy + 3)]
        crack_i = [(cx - 4, cy + 1), (cx + 1, cy - 2), (cx + 4, cy + 1), (cx, cy + 4)]

    # Subtle bright molten sticker rim stroke matching things_slag_coal.png!
    rim_outer = [(cx + (px - cx) * 1.19, cy + (py - cy) * 1.19) for px, py in body]
    _ss_poly(d, rim_outer, (242, 74, 22, 232), ss)
    # Chunky basalt-charcoal body & sculpted angular gouache planes
    _ss_poly(d, body, (54, 48, 52, 255), ss)
    _ss_poly(d, top_facet, (104, 86, 76, 255), ss)
    _ss_poly(d, dark_facet, (32, 28, 32, 255), ss)
    # Incandescent magma fissure veins
    _ss_poly(d, crack_o, (252, 118, 22, 255), ss)
    _ss_poly(d, crack_i, (255, 236, 134, 255), ss)
    if variant == 3:
        # Tiny detached glowing spark shard
        _ss_poly(d, [(cx + 15, cy - 11), (cx + 19, cy - 8), (cx + 15, cy - 5), (cx + 13, cy - 8)], (255, 194, 72, 240), ss)
    return _ss_finish(im, w, h, blur_r=0.2)


def _paint_gouache_smoke(w: int, h: int, variant: int) -> np.ndarray:
    """Paint crisp 3x-supersampled Mega Crit angular polygonal-lasso warm-charcoal gouache smoke puff."""
    im, d, ss = _ss_canvas(w, h, 3)
    if variant == 0:
        # Bold wind-swept right-leaning billowing chimney chug cloud (148x118)
        dark = [
            (22, 86), (8, 66), (16, 44), (36, 36), (44, 16), (72, 8), (104, 14),
            (126, 28), (142, 48), (136, 74), (114, 92), (88, 96), (68, 110), (48, 96),
        ]
        mid = [
            (26, 78), (16, 62), (24, 44), (44, 38), (50, 18), (76, 11), (104, 18),
            (122, 32), (134, 50), (124, 68), (102, 76), (78, 72), (58, 86),
        ]
        lit = [
            (54, 22), (76, 13), (100, 20), (112, 34), (92, 42), (68, 36), (52, 42),
        ]
        lit2 = [
            (24, 48), (42, 40), (54, 52), (40, 62), (22, 58),
        ]
        curl = [
            (52, 72), (74, 62), (96, 70), (88, 82), (66, 80),
        ]
        wisp = [(118, 22), (138, 16), (144, 28), (128, 32)]
    elif variant == 1:
        # Swirling mid companion soot puff (130x104)
        dark = [
            (18, 76), (8, 56), (18, 34), (40, 22), (68, 10), (98, 18), (118, 36),
            (124, 58), (110, 80), (82, 88), (56, 94), (34, 84),
        ]
        mid = [
            (24, 68), (15, 52), (26, 34), (46, 26), (70, 14), (96, 22), (112, 38),
            (114, 56), (96, 70), (70, 66), (48, 76),
        ]
        lit = [(48, 26), (70, 16), (94, 24), (102, 38), (80, 44), (58, 38)]
        lit2 = [(22, 44), (38, 34), (48, 46), (34, 54)]
        curl = [(44, 62), (66, 54), (86, 62), (74, 74), (52, 72)]
        wisp = [(102, 16), (120, 12), (122, 22), (108, 24)]
    else:
        # Smaller tearing slipstream tail puff (114x92)
        dark = [
            (14, 64), (8, 44), (24, 24), (52, 12), (82, 14), (106, 28),
            (108, 50), (90, 68), (62, 78), (34, 74),
        ]
        mid = [
            (20, 56), (16, 42), (30, 26), (54, 16), (82, 18), (98, 32),
            (96, 48), (76, 58), (48, 60),
        ]
        lit = [(34, 26), (56, 18), (80, 22), (86, 34), (62, 38), (42, 34)]
        lit2 = [(18, 40), (32, 32), (40, 42), (26, 48)]
        curl = [(38, 52), (58, 46), (76, 52), (66, 64), (46, 62)]
        wisp = [(88, 12), (108, 10), (108, 20), (94, 20)]

    _ss_poly(d, dark, (46, 42, 46, 228), ss)
    _ss_poly(d, mid, (82, 76, 78, 236), ss)
    _ss_poly(d, curl, (58, 53, 56, 212), ss)
    _ss_poly(d, lit, (132, 126, 122, 228), ss)
    _ss_poly(d, lit2, (118, 112, 108, 218), ss)
    _ss_poly(d, wisp, (104, 98, 96, 178), ss)
    return _ss_finish(im, w, h, blur_r=0.45)


def _paint_whistle_plume(w: int, h: int, variant: int) -> np.ndarray:
    """Paint sculpted vertical-then-wind-bent (sweeping UP-RIGHT!) cream-ivory gouache steam plume."""
    im, d, ss = _ss_canvas(w, h, 3)
    bx = w * 0.34
    if variant == 0:
        # Primary tall siren plume shooting straight up from whistle rim then curving briskly up-right!
        outer = [
            (bx - 10, h - 4), (bx - 24, h * 0.78), (bx - 36, h * 0.56), (bx - 28, h * 0.34),
            (bx - 6, h * 0.14), (w * 0.56, 6), (w * 0.88, h * 0.08), (w * 0.96, h * 0.24),
            (w * 0.80, h * 0.38), (w * 0.64, h * 0.50), (bx + 44, h * 0.68), (bx + 26, h * 0.84),
            (bx + 10, h - 4),
        ]
        mid = [
            (bx - 8, h - 5), (bx - 18, h * 0.76), (bx - 26, h * 0.54), (bx - 16, h * 0.34),
            (bx + 8, h * 0.16), (w * 0.60, 14), (w * 0.84, h * 0.14), (w * 0.82, h * 0.28),
            (w * 0.58, h * 0.42), (bx + 32, h * 0.64), (bx + 18, h * 0.82), (bx + 8, h - 5),
        ]
        core = [
            (bx - 5, h - 4), (bx - 12, h * 0.72), (bx - 12, h * 0.48), (bx + 6, h * 0.26),
            (w * 0.62, h * 0.16), (w * 0.52, h * 0.32), (bx + 20, h * 0.56), (bx + 10, h * 0.78),
            (bx + 5, h - 4),
        ]
        shadow = [
            (bx + 16, h * 0.62), (w * 0.62, h * 0.44), (w * 0.78, h * 0.34), (w * 0.64, h * 0.49),
            (bx + 34, h * 0.69),
        ]
        flick = [(w * 0.78, 8), (w * 0.98, 4), (w * 0.94, h * 0.14), (w * 0.82, h * 0.12)]
    else:
        # Staggered companion billowing whistle crest slightly fuller & swept further right
        outer = [
            (bx - 8, h - 4), (bx - 30, h * 0.74), (bx - 22, h * 0.48), (bx - 4, h * 0.28),
            (w * 0.48, 12), (w * 0.82, 8), (w * 0.96, h * 0.28), (w * 0.86, h * 0.48),
            (w * 0.60, h * 0.60), (bx + 34, h * 0.78), (bx + 9, h - 4),
        ]
        mid = [
            (bx - 6, h - 5), (bx - 20, h * 0.72), (bx - 14, h * 0.48), (bx + 6, h * 0.30),
            (w * 0.52, 20), (w * 0.78, 18), (w * 0.84, h * 0.34), (w * 0.56, h * 0.50),
            (bx + 22, h * 0.74), (bx + 6, h - 5),
        ]
        core = [
            (bx - 4, h - 4), (bx - 10, h * 0.68), (bx - 2, h * 0.44), (w * 0.52, h * 0.24),
            (w * 0.68, h * 0.28), (bx + 16, h * 0.56), (bx + 5, h - 4),
        ]
        shadow = [
            (bx + 14, h * 0.68), (w * 0.56, h * 0.52), (w * 0.82, h * 0.44), (w * 0.60, h * 0.58),
            (bx + 28, h * 0.76),
        ]
        flick = [(bx - 32, h * 0.58), (bx - 42, h * 0.44), (bx - 26, h * 0.46)]

    _ss_poly(d, outer, (192, 188, 176, 224), ss)
    _ss_poly(d, mid, (232, 227, 214, 240), ss)
    _ss_poly(d, shadow, (164, 160, 150, 186), ss)
    _ss_poly(d, core, (252, 248, 236, 252), ss)
    _ss_poly(d, flick, (226, 221, 208, 184), ss)
    arr = _ss_finish(im, w, h, blur_r=0.45).astype(np.float32)
    # Feather very top-right tip gently so billowing exit feels airy
    xx = np.linspace(0.0, 1.0, w, dtype=np.float32)[None, :]
    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
    tip_fade = np.clip((1.0 - np.maximum(0.0, xx - 0.82) / 0.20) * (1.0 - np.maximum(0.0, 0.08 - yy) / 0.12), 0.35, 1.0)
    arr[..., 3] *= tip_fade
    return np.clip(arr, 0, 255).astype(np.uint8)


def paint_heat_seams(meta: dict, ext: np.ndarray) -> None:
    """Extract pixel-exact additive thermal veins along V6-B sinuous copper conduits + arched door crack."""
    rgb = ext[..., :3].astype(np.float32)
    r, g, b, a = rgb[..., 0], rgb[..., 1], rgb[..., 2], ext[..., 3]

    # ── A. boiler_heat_seams: exact sinuous copper pressure conduit thermal glow (ZERO rust blotches!) ──
    corridor = np.zeros((CH, CW), dtype=np.uint8)
    pipes = [
        # Upper vertical copper pipe stub from arch down to junction (dense smooth curve!)
        [(261, 154), (251, 155), (244, 159), (241, 166), (240, 206), (240, 254), (236, 269), (229, 282), (226, 294), (225, 314)],
        # Left sinuous branch curving smoothly over left arch rim toward micro_valve
        [(225, 314), (213, 320), (201, 328), (189, 338), (178, 349), (168, 357), (161, 358), (158, 353), (158, 344)],
        # Right arched branch over firebox crown descending smoothly to floor brass rim
        [(225, 314), (244, 311), (264, 310), (284, 312), (299, 316), (309, 322), (314, 330),
         (316, 342), (320, 353), (328, 363), (340, 373), (355, 384), (370, 392),
         (383, 399), (391, 407), (394, 419), (395, 434), (395, 565), (395, 714)],
    ]
    for path in pipes:
        arr_p = np.array(path, dtype=np.int32).reshape(-1, 1, 2)
        cv2.polylines(corridor, [arr_p], False, 255, thickness=19, lineType=cv2.LINE_AA)

    # Exact V6-B copper hue mask (R > G > B, warmer-redder than brass!) strictly inside tube corridor
    is_cop = (
        (a > 200) & (r > 56) & (r < 192)
        & ((r - g) >= 12.0) & ((r - b) >= 20.0) & ((g - b) <= 26.0)
        & (corridor > 120)
    )
    # Exclude micro_valve, main/aux gauges, and firebox opening
    is_cop[285:336, 145:185] = False
    is_cop[185:305, 275:385] = False
    cop_f = is_cop.astype(np.float32)

    # Subtle continuous centerline core so iron clamp bands (e.g. y~484) don't cause harsh gaps
    center_line = np.zeros((CH, CW), dtype=np.uint8)
    for path in pipes:
        arr_p = np.array(path, dtype=np.int32).reshape(-1, 1, 2)
        cv2.polylines(center_line, [arr_p], False, 255, thickness=4, lineType=cv2.LINE_AA)
    cl_f = (center_line.astype(np.float32) / 255.0) * (a > 200)

    # Faint warm edge gleam along upper boiler riveted front plate seam (stays inside same compact bbox!)
    upper_seam = np.zeros((CH, CW), dtype=np.uint8)
    seam_pts = np.array([(266, 148), (288, 143), (318, 139), (350, 140), (382, 147)], dtype=np.int32).reshape(-1, 1, 2)
    cv2.polylines(upper_seam, [seam_pts], False, 255, thickness=2, lineType=cv2.LINE_AA)
    us_f = cv2.GaussianBlur(upper_seam.astype(np.float32) / 255.0, (0, 0), 2.2) * 0.34

    vein_core = np.clip(cv2.GaussianBlur(cop_f, (0, 0), 0.9) * 0.72 + cv2.GaussianBlur(cl_f, (0, 0), 0.8) * 0.58, 0.0, 1.0)
    vein_halo = cv2.GaussianBlur(np.clip(cop_f * 0.8 + cl_f * 0.4, 0.0, 1.0), (0, 0), 4.2)
    alpha_f = np.clip(vein_core * 0.86 + vein_halo * 0.52 + us_f, 0.0, 1.0)

    # Crop tightly around front copper conduit network (x=148..410, y=132..724)
    hx0, hy0, hx1, hy1 = 148, 132, 410, 724
    vc = vein_core[hy0:hy1, hx0:hx1]
    af = alpha_f[hy0:hy1, hx0:hx1]
    hs_rgba = np.zeros((hy1 - hy0, hx1 - hx0, 4), dtype=np.uint8)
    # Superheated copper palette: deep cherry halo -> molten orange-amber body -> hot gold-peach centerline
    hs_rgba[..., 0] = 255
    hs_rgba[..., 1] = np.clip(56.0 + 132.0 * (vc ** 0.85), 0, 255).astype(np.uint8)
    hs_rgba[..., 2] = np.clip(14.0 + 58.0 * (vc ** 1.4), 0, 255).astype(np.uint8)
    hs_rgba[..., 3] = np.clip(af * 245.0, 0, 255).astype(np.uint8)
    hs_rgba[hs_rgba[..., 3] < 4, 3] = 0
    save_part(meta, 'boiler_heat_seams', hs_rgba, (hx0, hy0), pad=2)

    # ── B. door_seam_glow: razor-sharp additive molten-amber light slit along top & right curved door rim ──
    dx0, dy0, dx1, dy1 = 172, 336, 354, 602
    dw, dh = dx1 - dx0, dy1 - dy0
    im_c = np.zeros((dh, dw), dtype=np.float32)
    rim_pts = [
        (184, 378), (196, 362), (214, 350), (238, 345), (264, 349), (288, 362),
        (312, 383), (330, 410), (341, 438), (343, 472), (343, 520), (343, 560), (341, 590),
    ]
    # Draw progressively hotter/wider slit toward the free right latch edge (where pressure kicks door open!)
    for i in range(len(rim_pts) - 1):
        p0 = (int(round(rim_pts[i][0] - dx0)), int(round(rim_pts[i][1] - dy0)))
        p1 = (int(round(rim_pts[i + 1][0] - dx0)), int(round(rim_pts[i + 1][1] - dy0)))
        w_seg = 0.42 + 0.58 * ((i + 0.5) / (len(rim_pts) - 1)) ** 0.75
        seg_buf = np.zeros((dh, dw), dtype=np.uint8)
        cv2.line(seg_buf, p0, p1, 255, thickness=4 if i >= 5 else 3, lineType=cv2.LINE_AA)
        im_c = np.maximum(im_c, (seg_buf.astype(np.float32) / 255.0) * w_seg)

    ds_core = cv2.GaussianBlur(im_c, (0, 0), 0.9)
    ds_halo = cv2.GaussianBlur(im_c, (0, 0), 5.2)
    ds_a = np.clip(ds_core * 0.96 + ds_halo * 0.56, 0.0, 1.0)
    ds_rgba = np.zeros((dh, dw, 4), dtype=np.uint8)
    ds_rgba[..., 0] = 255
    ds_rgba[..., 1] = np.clip(104.0 + 138.0 * (ds_core ** 0.75), 0, 255).astype(np.uint8)
    ds_rgba[..., 2] = np.clip(22.0 + 146.0 * (ds_core ** 1.35), 0, 255).astype(np.uint8)
    ds_rgba[..., 3] = np.clip(ds_a * 255.0, 0, 255).astype(np.uint8)
    ds_rgba[ds_rgba[..., 3] < 4, 3] = 0
    save_part(meta, 'door_seam_glow', ds_rgba, (dx0, dy0), pad=2)


def paint_vfx(meta: dict) -> None:
    """Paint all V2 multi-layer 3x-supersampled Mega Crit matte-gouache in-rig VFX parts."""

    # 1. Three distinct staggered drifting warm-charcoal chimney smoke puffs (train wind sweeps UP-RIGHT!)
    save_part(meta, 'smoke_chimney_a', _paint_gouache_smoke(148, 118, 0), (455 - 66, 34 - 92))
    save_part(meta, 'smoke_chimney_b', _paint_gouache_smoke(130, 104, 1), (460 - 58, 32 - 82))
    save_part(meta, 'smoke_chimney_c', _paint_gouache_smoke(114, 92, 2),  (452 - 50, 33 - 72))

    # 2. smoke_firebox_die (classy wind-swept curling cold soot ribbon rising up-right from dead firebox!)
    w, h = 132, 188
    im, d, ss = _ss_canvas(w, h, 3)
    _ss_poly(d, [
        (46, 182), (34, 152), (24, 122), (36, 92), (58, 70), (50, 42), (70, 16),
        (104, 8), (122, 24), (112, 48), (88, 66), (98, 92), (82, 120), (88, 148), (74, 182),
    ], (52, 48, 52, 198), ss)
    _ss_poly(d, [
        (54, 176), (44, 148), (36, 120), (48, 94), (66, 70), (62, 44), (78, 24),
        (104, 18), (110, 34), (84, 56), (86, 86), (72, 116), (76, 146), (66, 176),
    ], (94, 89, 92, 206), ss)
    _ss_poly(d, [(76, 22), (102, 16), (106, 28), (84, 34)], (138, 134, 132, 178), ss)
    _ss_poly(d, [(36, 116), (50, 96), (60, 108), (46, 126)], (126, 122, 122, 168), ss)
    arr_sd = _ss_finish(im, w, h, blur_r=0.9).astype(np.float32)
    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
    arr_sd[..., 3] *= np.clip(yy / 0.14, 0.0, 1.0) * np.clip((1.0 - yy) / 0.14, 0.0, 1.0)
    save_part(meta, 'smoke_firebox_die', np.clip(arr_sd, 0, 255).astype(np.uint8), (246 - 58, 476 - 166))

    # 3. Two staggered vertical-then-wind-bent whistle steam plumes (under hopping brass whistle_cap!)
    save_part(meta, 'whistle_steam_a', _paint_whistle_plume(168, 212, 0), (328 - 168 * 0.34, 38 - 204))
    save_part(meta, 'whistle_steam_b', _paint_whistle_plume(152, 194, 1), (330 - 152 * 0.34, 36 - 186))

    # 4. Two internal rising diamond/polygonal incandescent ember spark clusters (behind boiler_hull!)
    for tag, ox_c, oy_c, pts_list in [
        ('firebox_sparks_a', 228, 480, [
            (22, 74, 4.8), (46, 56, 5.6), (64, 68, 3.8), (34, 38, 4.2), (56, 24, 3.4), (18, 48, 3.0), (70, 40, 2.8),
        ]),
        ('firebox_sparks_b', 278, 496, [
            (18, 66, 4.2), (38, 76, 5.0), (58, 52, 5.4), (28, 34, 3.8), (50, 20, 3.2), (68, 32, 3.4), (42, 46, 2.8),
        ]),
    ]:
        w, h = 84, 92
        im, d, ss = _ss_canvas(w, h, 3)
        for sx, sy, sr in pts_list:
            halo = [(sx, sy - sr * 1.9), (sx + sr * 1.25, sy), (sx, sy + sr * 1.5), (sx - sr * 1.25, sy)]
            core = [(sx, sy - sr * 1.25), (sx + sr * 0.72, sy), (sx, sy + sr * 0.95), (sx - sr * 0.72, sy)]
            _ss_poly(d, halo, (255, 132, 28, 175), ss)
            _ss_poly(d, core, (255, 242, 162, 255), ss)
        save_part(meta, tag, _ss_finish(im, w, h, blur_r=0.35), (ox_c - w * 0.5, oy_c - h * 0.5))

    # 5. Layered Firebox Maw Discharge (replaces single static zigzag carrot `maw_fire_blast`!)
    # 5a. maw_jet_core (2-bone deformable fuller whipping incandescent cream-gold inner plasma tongue!)
    w, h = 248, 118
    im, d, ss = _ss_canvas(w, h, 3)
    cy = h * 0.50
    rx = w - 20
    _ss_poly(d, [
        (rx + 14, cy - 34), (rx - 28, cy - 42), (rx - 78, cy - 48), (rx - 122, cy - 34),
        (rx - 148, cy - 40), (62, cy - 26), (34, cy - 18), (6, cy - 2), (40, cy + 18),
        (78, cy + 28), (rx - 134, cy + 40), (rx - 76, cy + 44), (rx - 22, cy + 36),
        (rx + 14, cy + 30), (rx + 18, cy),
    ], (246, 128, 28, 246), ss)
    _ss_poly(d, [
        (rx + 12, cy - 25), (rx - 36, cy - 30), (rx - 94, cy - 32), (rx - 140, cy - 18),
        (52, cy - 12), (24, cy), (58, cy + 14), (rx - 122, cy + 28), (rx - 44, cy + 28),
        (rx + 12, cy + 22),
    ], (255, 206, 82, 254), ss)
    _ss_poly(d, [
        (rx + 10, cy - 15), (rx - 46, cy - 18), (rx - 108, cy - 15), (62, cy),
        (rx - 108, cy + 15), (rx - 46, cy + 18), (rx + 10, cy + 15),
    ], (255, 248, 206, 255), ss)
    arr_mc = _ss_finish(im, w, h, blur_r=0.45).astype(np.float32)
    xx_c = np.arange(w, dtype=np.float32)[None, :]
    arr_mc[..., 3] *= np.clip((w - 1.0 - xx_c) / 26.0, 0.0, 1.0)
    save_part(meta, 'maw_jet_core', np.clip(arr_mc, 0, 255).astype(np.uint8), (256 - rx, 476 - cy))

    # 5b. maw_plume_a (hand-painted multi-lobed Mega Crit angular rolling vermilion/amber gouache flame!)
    w, h = 236, 174
    im, d, ss = _ss_canvas(w, h, 3)
    # Warm burnt-umber / deep crimson underside curl accents + deep scalloped flame licks
    _ss_poly(d, [
        (218, 52), (180, 32), (144, 14), (114, 28), (88, 10), (62, 34), (32, 28), (42, 56),
        (10, 74), (28, 96), (12, 122), (48, 134), (40, 154), (82, 152), (118, 162),
        (158, 146), (196, 134), (222, 112), (228, 82),
    ], (152, 34, 16, 236), ss)
    # Bold vermilion-orange sculpted multi-lobed angular flame body
    _ss_poly(d, [
        (216, 48), (176, 28), (138, 10), (110, 30), (82, 14), (58, 40), (24, 38), (38, 62),
        (14, 80), (36, 98), (22, 118), (60, 128), (94, 146), (136, 140), (178, 124),
        (216, 104), (224, 78),
    ], (226, 74, 20, 248), ss)
    # Warm amber-orange inner billowing curls (sculpted combustion pockets!)
    _ss_poly(d, [
        (206, 56), (166, 38), (128, 28), (96, 46), (72, 38), (48, 66), (34, 86),
        (60, 104), (92, 122), (138, 118), (182, 106), (212, 88),
    ], (250, 144, 34, 252), ss)
    # Bright golden hot interior flame core pocket
    _ss_poly(d, [
        (196, 66), (154, 52), (112, 54), (84, 70), (68, 84), (104, 100), (152, 100), (198, 86),
    ], (255, 212, 88, 254), ss)
    # Deep vermilion rolling vortex swirl creases (sells turbulent billowing volume!)
    _ss_poly(d, [(54, 106), (86, 114), (114, 132), (76, 134), (44, 120)], (172, 42, 16, 228), ss)
    _ss_poly(d, [(126, 36), (154, 32), (168, 46), (138, 48)], (192, 54, 18, 198), ss)
    # Crisp detached angular gouache flame-lick sparks streaming off crests
    _ss_poly(d, [(12, 22), (38, 14), (32, 28), (8, 30)], (248, 128, 28, 238), ss)
    _ss_poly(d, [(64, 6), (84, 2), (76, 14)], (255, 174, 52, 228), ss)
    _ss_poly(d, [(18, 148), (44, 142), (34, 158)], (232, 92, 22, 226), ss)
    arr_pa = _ss_finish(im, w, h, blur_r=0.45).astype(np.float32)
    xx_a = np.arange(w, dtype=np.float32)[None, :]
    arr_pa[..., 3] *= np.clip((w - 2.0 - xx_a) / 28.0, 0.0, 1.0)
    save_part(meta, 'maw_plume_a', np.clip(arr_pa, 0, 255).astype(np.uint8), (256 - 196, 476 - 86))

    # 5c. maw_plume_b (distinct upward-curling licking buoyancy wave flame billow!)
    w, h = 216, 158
    im, d, ss = _ss_canvas(w, h, 3)
    _ss_poly(d, [
        (202, 94), (176, 56), (144, 22), (114, 32), (96, 8), (64, 24), (44, 16), (34, 48),
        (10, 74), (26, 102), (56, 128), (104, 146), (148, 134), (186, 118),
    ], (148, 34, 16, 228), ss)
    _ss_poly(d, [
        (198, 86), (168, 48), (134, 16), (104, 28), (82, 10), (52, 34), (28, 56),
        (16, 82), (48, 112), (94, 132), (142, 122), (184, 106),
    ], (234, 86, 22, 244), ss)
    _ss_poly(d, [
        (184, 84), (150, 50), (114, 32), (76, 42), (48, 68), (68, 102), (120, 108), (168, 96),
    ], (252, 158, 42, 250), ss)
    _ss_poly(d, [
        (166, 82), (128, 58), (92, 58), (74, 78), (104, 92), (152, 92),
    ], (255, 224, 108, 252), ss)
    _ss_poly(d, [(72, 108), (112, 112), (134, 128), (88, 128)], (168, 42, 16, 222), ss)
    _ss_poly(d, [(12, 26), (32, 12), (34, 28)], (255, 176, 52, 232), ss)
    _ss_poly(d, [(144, 4), (168, 10), (152, 22)], (244, 118, 28, 222), ss)
    arr_pb = _ss_finish(im, w, h, blur_r=0.45).astype(np.float32)
    xx_b = np.arange(w, dtype=np.float32)[None, :]
    arr_pb[..., 3] *= np.clip((w - 2.0 - xx_b) / 26.0, 0.0, 1.0)
    save_part(meta, 'maw_plume_b', np.clip(arr_pb, 0, 255).astype(np.uint8), (256 - 178, 476 - 84))

    # 6. Pressurized Brass Exhaust Cannon Discharge (replaces single flat white carrot `nozzle_blast`!)
    # 6a. nozzle_muzzle_glow (additive warm amber-cream flash tucked right inside dark brass muzzle hole (99.5, 241.6)!)
    w, h = 48, 70
    im, d, ss = _ss_canvas(w, h, 3)
    _ss_ell(d, [6, 8, w - 6, h - 8], (255, 164, 58, 185), ss)
    _ss_ell(d, [12, 16, w - 12, h - 16], (255, 228, 138, 235), ss)
    _ss_ell(d, [17, 23, w - 17, h - 23], (255, 252, 228, 255), ss)
    save_part(meta, 'nozzle_muzzle_glow', _ss_finish(im, w, h, blur_r=2.8), (99.5 - w * 0.5, 241.6 - h * 0.5))

    # 6b. nozzle_ring (foreshortened elliptical cream-ivory expanding shock-ring snapping off muzzle rim!)
    w, h = 64, 122
    im, d, ss = _ss_canvas(w, h, 3)
    cx, cy = w * 0.5, h * 0.5
    # Outer cool-cream ring minus hollow interior cutout
    d.ellipse([(cx - 24) * ss, (cy - 52) * ss, (cx + 24) * ss, (cy + 52) * ss], fill=(214, 208, 194, 235))
    d.ellipse([(cx - 21) * ss, (cy - 48) * ss, (cx + 18) * ss, (cy + 48) * ss], fill=(252, 248, 236, 250))
    # Subtle warm amber highlight along inner right rim facing hot muzzle flash
    d.ellipse([(cx - 14) * ss, (cy - 39) * ss, (cx + 15) * ss, (cy + 39) * ss], fill=(255, 218, 134, 225))
    # Punch crisp transparent hollow center!
    d.ellipse([(cx - 12) * ss, (cy - 35) * ss, (cx + 11) * ss, (cy + 35) * ss], fill=(0, 0, 0, 0))
    save_part(meta, 'nozzle_ring', _ss_finish(im, w, h, blur_r=0.45), (91.0 - cx, 243.0 - cy))

    # 6c. nozzle_jet_a (sculpted matte-gouache layered warm-grey/ivory billowing steam jet plume!)
    w, h = 248, 118
    im, d, ss = _ss_canvas(w, h, 3)
    cy = h * 0.50
    rx = w - 16
    _ss_poly(d, [
        (rx + 8, cy - 14), (rx - 44, cy - 26), (rx - 94, cy - 42), (rx - 146, cy - 50),
        (56, cy - 44), (20, cy - 26), (8, cy - 2), (24, cy + 28), (66, cy + 48),
        (rx - 134, cy + 48), (rx - 86, cy + 36), (rx - 38, cy + 24), (rx + 8, cy + 14),
    ], (176, 170, 158, 228), ss)
    _ss_poly(d, [
        (rx + 6, cy - 11), (rx - 48, cy - 22), (rx - 104, cy - 34), (68, cy - 34),
        (32, cy - 16), (22, cy + 4), (48, cy + 24), (rx - 128, cy + 34), (rx - 68, cy + 24),
        (rx + 6, cy + 11),
    ], (228, 223, 210, 240), ss)
    _ss_poly(d, [
        (rx + 6, cy - 8), (rx - 52, cy - 16), (rx - 118, cy - 20), (54, cy - 6),
        (46, cy + 8), (rx - 120, cy + 18), (rx - 50, cy + 14), (rx + 6, cy + 8),
    ], (252, 248, 236, 252), ss)
    # Sculpted underside billow fold + hot muzzle amber root streak
    _ss_poly(d, [(52, cy + 22), (96, cy + 26), (126, cy + 38), (74, cy + 42)], (152, 146, 136, 192), ss)
    _ss_poly(d, [(rx + 8, cy - 7), (rx - 68, cy - 10), (rx - 106, cy), (rx - 68, cy + 10), (rx + 8, cy + 7)], (255, 222, 146, 226), ss)
    _ss_poly(d, [(18, 16), (46, 10), (38, 22)], (232, 226, 214, 185), ss)
    arr_ja = _ss_finish(im, w, h, blur_r=0.45).astype(np.float32)
    xx_ja = np.arange(w, dtype=np.float32)[None, :]
    arr_ja[..., 3] *= np.clip((w - 1.0 - xx_ja) / 14.0, 0.0, 1.0)
    save_part(meta, 'nozzle_jet_a', np.clip(arr_ja, 0, 255).astype(np.uint8), (92.0 - rx, 243.0 - cy))

    # 6d. nozzle_jet_b (staggered companion billowing steam ribbon curling slightly upward in wind!)
    w, h = 228, 112
    im, d, ss = _ss_canvas(w, h, 3)
    cy = h * 0.54
    rx = w - 16
    _ss_poly(d, [
        (rx + 6, cy - 12), (rx - 44, cy - 30), (rx - 102, cy - 48), (62, cy - 52),
        (24, cy - 34), (10, cy - 6), (32, cy + 22), (80, cy + 38),
        (rx - 104, cy + 32), (rx - 46, cy + 20), (rx + 6, cy + 12),
    ], (168, 163, 153, 214), ss)
    _ss_poly(d, [
        (rx + 4, cy - 9), (rx - 48, cy - 24), (rx - 106, cy - 36), (66, cy - 38),
        (34, cy - 18), (28, cy + 4), (66, cy + 20), (rx - 96, cy + 22), (rx + 4, cy + 9),
    ], (234, 229, 216, 232), ss)
    _ss_poly(d, [
        (rx - 28, cy - 16), (rx - 98, cy - 28), (68, cy - 28), (52, cy - 14), (rx - 78, cy - 4),
    ], (252, 248, 238, 238), ss)
    _ss_poly(d, [(58, cy + 16), (108, cy + 18), (124, cy + 28), (76, cy + 32)], (144, 139, 130, 182), ss)
    arr_jb = _ss_finish(im, w, h, blur_r=0.50).astype(np.float32)
    xx_jb = np.arange(w, dtype=np.float32)[None, :]
    arr_jb[..., 3] *= np.clip((w - 1.0 - xx_jb) / 16.0, 0.0, 1.0)
    save_part(meta, 'nozzle_jet_b', np.clip(arr_jb, 0, 255).astype(np.uint8), (90.0 - rx, 243.0 - cy))

    # 7. Four INDEPENDENT ballistic volcanic charcoal-slag stones (matching things_slag_coal.png!)
    save_part(meta, 'slag_a', _paint_slag_chunk(52, 48, 0), (240.0 - 26.0, 484.0 - 24.0))
    save_part(meta, 'slag_b', _paint_slag_chunk(46, 44, 1), (254.0 - 23.0, 496.0 - 22.0))
    save_part(meta, 'slag_c', _paint_slag_chunk(54, 50, 2), (228.0 - 27.0, 470.0 - 25.0))
    save_part(meta, 'slag_d', _paint_slag_chunk(42, 38, 3), (266.0 - 21.0, 506.0 - 19.0))

    # 8. Authentic Mechanical-Seam Steam (DELETES goofy `side_steam_puff` blob over the orange vent!)
    # 8a. vent_steam_a (sleek slanted backward-swept train-slipstream matte-gouache ribbon over louvers!)
    w, h = 192, 102
    im, d, ss = _ss_canvas(w, h, 3)
    _ss_poly(d, [
        (8, 86), (34, 62), (72, 38), (118, 18), (168, 6), (186, 14),
        (158, 34), (118, 52), (72, 72), (30, 92),
    ], (198, 192, 180, 172), ss)
    _ss_poly(d, [
        (16, 82), (48, 58), (88, 36), (136, 18), (172, 12), (146, 30), (104, 48), (58, 68),
    ], (242, 236, 224, 210), ss)
    _ss_poly(d, [
        (24, 76), (62, 52), (108, 32), (144, 20), (116, 38), (68, 58),
    ], (255, 250, 238, 226), ss)
    # Thin secondary slipstream streak above
    _ss_poly(d, [(48, 38), (94, 16), (132, 8), (108, 22), (66, 40)], (236, 230, 218, 152), ss)
    arr_va = _ss_finish(im, w, h, blur_r=0.8).astype(np.float32)
    xx_v = np.linspace(0.0, 1.0, w, dtype=np.float32)[None, :]
    arr_va[..., 3] *= np.clip(xx_v / 0.14, 0.0, 1.0) * np.clip((1.0 - xx_v) / 0.18, 0.0, 1.0)
    save_part(meta, 'vent_steam_a', np.clip(arr_va, 0, 255).astype(np.uint8), (696.0 - 44.0, 444.0 - 72.0))

    # 8b. vent_steam_b (second staggered slanted slipstream steam ribbon across right louvers!)
    w, h = 172, 90
    im, d, ss = _ss_canvas(w, h, 3)
    _ss_poly(d, [
        (8, 74), (38, 52), (80, 32), (128, 14), (164, 8), (154, 26),
        (114, 46), (68, 66), (26, 82),
    ], (192, 186, 174, 158), ss)
    _ss_poly(d, [
        (18, 70), (54, 48), (96, 28), (142, 14), (130, 28), (84, 48), (44, 66),
    ], (240, 234, 222, 196), ss)
    _ss_poly(d, [(32, 62), (76, 40), (118, 24), (92, 40), (52, 58)], (254, 249, 236, 212), ss)
    arr_vb = _ss_finish(im, w, h, blur_r=0.85).astype(np.float32)
    xx_vb = np.linspace(0.0, 1.0, w, dtype=np.float32)[None, :]
    arr_vb[..., 3] *= np.clip(xx_vb / 0.16, 0.0, 1.0) * np.clip((1.0 - xx_vb) / 0.20, 0.0, 1.0)
    save_part(meta, 'vent_steam_b', np.clip(arr_vb, 0, 255).astype(np.uint8), (712.0 - 38.0, 492.0 - 62.0))

    # 8c. pipe_steam_leak (crisp narrow needle-jet hiss shooting diagonally up-left from micro-valve elbow (165, 298)!)
    w, h = 128, 92
    im, d, ss = _ss_canvas(w, h, 3)
    nx, ny = 118.0, 82.0
    _ss_poly(d, [
        (nx, ny), (nx - 36, ny - 20), (nx - 78, ny - 46), (14, 14), (8, 24),
        (24, 44), (62, 58), (nx - 32, ny - 10), (nx - 2, ny + 4),
    ], (202, 198, 188, 196), ss)
    _ss_poly(d, [
        (nx, ny), (nx - 42, ny - 24), (24, 20), (20, 28), (42, 40), (nx - 36, ny - 14), (nx - 1, ny + 2),
    ], (246, 242, 232, 232), ss)
    _ss_poly(d, [(nx, ny), (nx - 52, ny - 30), (42, 28), (nx - 48, ny - 24)], (255, 252, 244, 250), ss)
    _ss_poly(d, [(10, 6), (26, 8), (20, 16)], (232, 228, 218, 164), ss)
    arr_pl = _ss_finish(im, w, h, blur_r=0.45).astype(np.float32)
    xx_p = np.linspace(0.0, 1.0, w, dtype=np.float32)[None, :]
    arr_pl[..., 3] *= np.clip(xx_p / 0.16, 0.25, 1.0)
    save_part(meta, 'pipe_steam_leak', np.clip(arr_pl, 0, 255).astype(np.uint8), (165.0 - nx, 298.0 - ny))

    # 8d. die_dust_puff (bold low 1-point-perspective ash & dusty parchment carpet impact ring for `die` @ 0.58s!)
    w, h = 280, 108
    im, d, ss = _ss_canvas(w, h, 3)
    # Warm dark ash-burgundy floor contact ring fanning wide left & right around fallen door!
    _ss_poly(d, [
        (6, 62), (28, 36), (68, 20), (116, 24), (168, 16), (222, 26), (264, 48),
        (274, 74), (238, 96), (174, 102), (106, 98), (42, 88), (10, 76),
    ], (88, 68, 66, 218), ss)
    # Dusty warm ash-parchment outer impact lobes (readable immediately against burgundy carpet!)
    _ss_poly(d, [
        (12, 58), (38, 32), (82, 20), (116, 32), (100, 56), (54, 70), (18, 72),
    ], (164, 146, 134, 236), ss)
    _ss_poly(d, [
        (152, 30), (188, 14), (234, 26), (262, 50), (248, 72), (198, 78), (158, 56),
    ], (168, 150, 138, 234), ss)
    _ss_poly(d, [
        (66, 62), (112, 54), (172, 58), (214, 78), (172, 92), (102, 92), (56, 78),
    ], (152, 134, 124, 228), ss)
    # Bright crisp dusty ash-cream sunlit impact crests
    _ss_poly(d, [(28, 40), (66, 24), (96, 34), (72, 46), (34, 52)], (218, 202, 186, 224), ss)
    _ss_poly(d, [(180, 22), (222, 26), (246, 44), (212, 50), (178, 38)], (216, 200, 184, 220), ss)
    _ss_poly(d, [(92, 66), (144, 62), (178, 74), (134, 80)], (206, 190, 174, 208), ss)
    # Punch crisp translucent hollow in very middle so slammed dark iron grate bars stay sharp inside the ring!
    arr_dd = _ss_finish(im, w, h, blur_r=0.8).astype(np.float32)
    yy_d, xx_d = np.mgrid[0:h, 0:w]
    dn_mid = np.hypot((xx_d - w * 0.50) / (w * 0.28), (yy_d - h * 0.50) / (h * 0.25))
    ring_keep = 0.14 + 0.86 * np.clip((dn_mid - 0.55) / 0.55, 0.0, 1.0)
    arr_dd[..., 3] *= ring_keep
    save_part(meta, 'die_dust_puff', np.clip(arr_dd, 0, 255).astype(np.uint8), (178.0 - w * 0.50, 694.0 - h * 0.54))


def build_parts_sheet(meta: dict) -> None:
    """Render labeled checkerboard contact sheet of every extracted & painted part."""
    names = list(meta.keys())
    cell_w, cell_h = 250, 210
    cols = 6
    rows = int(math.ceil(len(names) / cols))
    W = cols * cell_w + 20
    H = rows * cell_h + 56
    sheet = Image.new('RGB', (W, H), (20, 22, 28))
    sd = ImageDraw.Draw(sheet)
    sd.text((14, 14), f'ThingsCoalbellyFurnace (V6-B / V2 Rig) - Extracted & Painted Parts Sheet ({len(names)} attachments)', fill=(248, 236, 212))
    sd.text((14, 34), 'Canvas: 1100x900 (+200px right barrel extension) | ORIGIN=(534, 814) | Straight-alpha RGBA', fill=(170, 184, 200))

    # Build small checkerboard tile
    chk = np.zeros((cell_h - 32, cell_w - 16, 3), dtype=np.uint8)
    yy, xx = np.mgrid[0:chk.shape[0], 0:chk.shape[1]]
    even = ((xx // 12) + (yy // 12)) % 2 == 0
    chk[even] = (52, 56, 66)
    chk[~even] = (38, 41, 50)
    chk_im = Image.fromarray(chk, 'RGB')

    for i, n in enumerate(names):
        r, c = divmod(i, cols)
        bx = 10 + c * cell_w + 8
        by = 52 + r * cell_h + 4
        tile = chk_im.copy()
        pim = Image.open(PARTS / f'{n}.png').convert('RGBA')
        tw, th = tile.size
        sc = min((tw - 12) / max(1, pim.width), (th - 12) / max(1, pim.height), 2.5)
        nw, nh = max(1, int(round(pim.width * sc))), max(1, int(round(pim.height * sc)))
        pr = pim.resize((nw, nh), Image.Resampling.LANCZOS)
        tile.paste(pr, ((tw - nw) // 2, (th - nh) // 2), pr)
        sheet.paste(tile, (bx, by))
        sd.rectangle([bx, by, bx + tw, by + th], outline=(82, 88, 102), width=1)
        m = meta[n]
        sd.rectangle([bx, by + th, bx + tw, by + th + 24], fill=(15, 16, 22))
        sd.text((bx + 5, by + th + 5), f'{n} ({m["w"]}x{m["h"]})', fill=(242, 232, 210))

    sheet.save(OUT / 'parts_sheet.png', optimize=True)
    print(f'Saved {OUT / "parts_sheet.png"} ({W}x{H}, {len(names)} parts)')


def main() -> None:
    PARTS.mkdir(parents=True, exist_ok=True)
    OUT.mkdir(parents=True, exist_ok=True)
    # Remove any stale PNGs from previous rig versions so parts/ stays clean
    for old_png in PARTS.glob('*.png'):
        old_png.unlink()

    raw = np.array(Image.open(SRC).convert('RGBA'))
    assert raw.shape == (900, 900, 4), f'Unexpected source shape: {raw.shape}'

    ext = build_extended_canvas(raw)
    assert np.array_equal(ext[:, :900], raw), 'x=0..899 must remain bit-exact!'
    hull = ext.copy()
    rgb = ext[..., :3].astype(np.float32)
    a = ext[..., 3].astype(np.float32)
    meta: dict = {}

    # ── 1. Ground contact shadow & diagonal burgundy-carpet fire glow ─────────────────────────
    sh = Image.new('RGBA', (CW + 120, CH + 80), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sh, 'RGBA')
    ox_sh, oy_sh = -60, 0
    sd.polygon([
        (102 - ox_sh, 526),
        (524 - ox_sh, 832),
        (1140 - ox_sh, 832),
        (1140 - ox_sh, 796),
        (542 - ox_sh, 796),
        (152 - ox_sh, 510),
    ], fill=(10, 7, 9, 198))
    sh = sh.filter(ImageFilter.GaussianBlur(radius=16))
    save_part(meta, 'ground_shadow', np.array(sh), (ox_sh, oy_sh))

    gl = Image.new('RGBA', (620, 420), (0, 0, 0, 0))
    gd = ImageDraw.Draw(gl, 'RGBA')
    ox_gl, oy_gl = -110, 470
    gd.polygon([
        (168 - ox_gl, 556 - oy_gl),
        (366 - ox_gl, 702 - oy_gl),
        (170 - ox_gl, 798 - oy_gl),
        (-52 - ox_gl, 686 - oy_gl),
        (28 - ox_gl, 576 - oy_gl),
    ], fill=(242, 118, 34, 128))
    gd.polygon([
        (188 - ox_gl, 574 - oy_gl),
        (338 - ox_gl, 684 - oy_gl),
        (206 - ox_gl, 742 - oy_gl),
        (58 - ox_gl, 658 - oy_gl),
    ], fill=(255, 174, 68, 116))
    gl = gl.filter(ImageFilter.GaussianBlur(radius=38))
    save_part(meta, 'fire_floor_glow', np.array(gl), (ox_gl, oy_gl))

    # ── 2. Top brass flip-cap whistle (`whistle_cap` + `whistle_pipe`) ────────────────────────
    # Whistle cap extends up-left from hinge pin (322, 43)
    m_wcap = poly_mask((CH, CW), [
        (292, 14), (326, 14), (329, 34), (325, 44), (319, 49), (305, 42), (292, 30),
    ], feather=0.45)
    wcap = ext.copy()
    wcap[..., 3] = np.clip(a * m_wcap, 0, 255).astype(np.uint8)
    save_part(meta, 'whistle_cap', wcap)

    # Whistle pipe body seated on top brass band around y=104 (exclude cap above hinge diagonal)
    m_wpipe = poly_mask((CH, CW), [
        (309, 34), (344, 34), (344, 106), (309, 106),
    ], feather=0.45) * (1.0 - m_wcap)
    wpipe = ext.copy()
    wpipe[..., 3] = np.clip(a * m_wpipe, 0, 255).astype(np.uint8)
    # Complete solid top brass rim under left hinge notch so closing/opening cap never reveals a bite!
    wp_pil = Image.fromarray(wpipe, 'RGBA')
    wpd = ImageDraw.Draw(wp_pil, 'RGBA')
    wpd.ellipse([315, 38, 340, 48], fill=(138, 118, 66, 255), outline=(42, 34, 22, 255), width=2)
    wpd.ellipse([319, 40, 336, 45], fill=(54, 44, 26, 255))
    # Restore original opaque body pixels below y=44 so rest pose stays crisp
    wp_arr = np.array(wp_pil, dtype=np.uint8)
    keep_orig = (wpipe[..., 3] > 200) & (np.arange(CH)[:, None] >= 44)
    wp_arr[keep_orig] = wpipe[keep_orig]
    wpipe = wp_arr
    # Remove whistle from hull (clear sky alpha above boiler top arch & inpaint brass band seam)
    whistle_sky = poly_mask((CH, CW), [(290, 10), (346, 10), (346, 102), (290, 102)]) > 0.5
    hull[whistle_sky, 3] = 0
    # Slight brass arch repair right under whistle foot (y=101..109, x=313..341)
    whistle_foot = poly_mask((CH, CW), [(313, 101), (341, 101), (341, 109), (313, 109)]) > 0.5
    inpaint_rgb(hull, whistle_foot, radius=5)
    save_part(meta, 'whistle_pipe', wpipe)

    # ── 3. Top flared iron chimney stack (`chimney_stack`) ────────────────────────────────────
    m_chim = poly_mask((CH, CW), [
        (395, 29), (516, 29), (516, 105), (508, 122), (484, 126), (446, 123), (412, 114), (402, 103),
    ], feather=0.45)
    chim = ext.copy()
    chim[..., 3] = np.clip(a * m_chim, 0, 255).astype(np.uint8)
    save_part(meta, 'chimney_stack', chim)

    # Clear sky above curved top boiler rim where chimney stood (smooth arc from (395,107) to (516,110))
    chim_sky = poly_mask((CH, CW), [
        (394, 26), (518, 26), (518, 109), (470, 106), (425, 104), (394, 106),
    ]) > 0.5
    hull[chim_sky, 3] = 0
    # Fill continuous brass top rim strip slightly beneath chimney collar so stretch/tilt shows zero hole
    hd = Image.fromarray(hull, 'RGBA')
    hdraw = ImageDraw.Draw(hd, 'RGBA')
    hdraw.polygon([(406, 105), (455, 104), (508, 109), (508, 123), (455, 118), (406, 115)], fill=(116, 98, 58, 255))
    hdraw.line([(406, 106), (455, 105), (508, 110)], fill=(58, 48, 30, 255), width=2)
    hull = np.array(hd, dtype=np.uint8)
    chim_seam = poly_mask((CH, CW), [(404, 107), (510, 110), (510, 124), (404, 117)]) > 0.5
    inpaint_rgb(hull, chim_seam, radius=5)

    # ── 4. Left protruding brass steam nozzle (`steam_nozzle`) ────────────────────────────────
    # Keep circular riveted mounting flange (x=180..210, y=213..277) bolted firmly on boiler_hull!
    # Tight polygon hugs the horizontal telescoping brass barrel (excludes diagonal hull brass rim above/below!).
    yy_g, xx_g = np.mgrid[0:CH, 0:CW]
    m_noz = poly_mask((CH, CW), [
        (82, 212), (144, 213), (147, 222), (186, 222), (194, 232), (195, 257),
        (186, 267), (142, 268), (138, 276), (82, 277),
    ], feather=0.45)
    noz = ext.copy()
    noz[..., 3] = np.clip(a * m_noz, 0, 255).astype(np.uint8)
    save_part(meta, 'steam_nozzle', noz)

    # On hull: clear protruding sky left of curved brass left boiler arch rim
    noz_sky = poly_mask((CH, CW), [
        (78, 206), (156, 206), (146, 228), (138, 252), (132, 280), (78, 280),
    ]) > 0.5
    hull[noz_sky, 3] = 0
    # Restore ONLY the narrow band directly hidden behind the barrel so real left arch rim stays intact!
    hd = Image.fromarray(hull, 'RGBA')
    hdraw = ImageDraw.Draw(hd, 'RGBA')
    hdraw.polygon([(148, 223), (186, 223), (186, 266), (140, 266)], fill=(44, 42, 46, 255))
    hdraw.polygon([(149, 221), (159, 221), (149, 248), (145, 268), (134, 268), (139, 248)], fill=(116, 98, 58, 255))
    hdraw.line([(149, 221), (139, 248), (134, 268)], fill=(52, 44, 28, 255), width=2)
    # Dark socket hole inside intact riveted brass flange so sliding recoil reads like a real piston!
    hdraw.ellipse([172, 224, 198, 265], fill=(24, 20, 18, 255), outline=(74, 62, 38, 255), width=2)
    hull = np.array(hd, dtype=np.uint8)

    # ── 5. Small crimson micro-valve (`micro_valve` — un-foreshortened circular PNG!) ─────────
    mx0, my0, mx1, my1 = 148, 286, 184, 336
    sub_m = rgb[my0:my1, mx0:mx1]
    is_crim = (
        (sub_m[..., 0] > 58)
        & ((sub_m[..., 0] - sub_m[..., 2]) > 14)
        & ((sub_m[..., 0] - sub_m[..., 1]) > 8)
    )
    # Keep ellipse around MICRO_VALVE_C (rx=14.2, ry=22.4) to grab dark outline rim too without background iron
    ym_g, xm_g = np.mgrid[my0:my1, mx0:mx1]
    in_mv_ell = (((xm_g - MICRO_VALVE_C[0]) / 13.8) ** 2 + ((ym_g - MICRO_VALVE_C[1]) / 22.0) ** 2) <= 1.0
    is_crim_dil = cv2.dilate((is_crim & in_mv_ell).astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    mv_mask = np.zeros((CH, CW), dtype=np.float32)
    mv_mask[my0:my1, mx0:mx1] = cv2.GaussianBlur((is_crim_dil & in_mv_ell).astype(np.float32), (3, 3), 0.45)
    mv_circ, mv_xy = extract_unfocussed_circular(ext, mv_mask, MICRO_VALVE_C, MICRO_VALVE_PLANE, half_size=26)
    save_full_box(meta, 'micro_valve', mv_circ, mv_xy[0], mv_xy[1])
    # Cleanly inpaint dark iron wall + tiny center shaft stub behind crimson wheel
    mv_inp = np.zeros((CH, CW), dtype=bool)
    mv_inp[my0:my1, mx0:mx1] = (((xm_g - MICRO_VALVE_C[0]) / 15.0) ** 2 + ((ym_g - MICRO_VALVE_C[1]) / 23.0) ** 2) <= 1.0
    inpaint_rgb(hull, mv_inp, radius=6)

    # ── 6. Big 6-spoke brass clamping handwheel (`valve_wheel` — un-foreshortened circular!) ──
    wx0, wy0, wx1, wy1 = 398, 326, 486, 464
    sub_w = rgb[wy0:wy1, wx0:wx1]
    yw_g, xw_g = np.mgrid[wy0:wy1, wx0:wx1]
    # Exact outer ellipse excluding the right protruding axle stud (x > 477)
    w_rn = np.hypot((xw_g - VALVE_WHEEL_C[0]) / 37.8, (yw_g - VALVE_WHEEL_C[1]) / 62.6)
    in_w_ell = w_rn <= 1.0
    # Brass rim, 6 spokes, and center hub have warm yellow-olive hue (R-B > 15 or G-B > 10),
    # whereas the 6 iron wedge cutouts behind spokes are cool dark slate-grey (R-B < 10, lum < 75)!
    is_brass_w = (
        ((sub_w[..., 0] - sub_w[..., 2]) > 14.0)
        | ((sub_w[..., 1] - sub_w[..., 2]) > 11.0)
        | ((sub_w.mean(axis=2) > 78.0) & ((sub_w[..., 0] - sub_w[..., 2]) > 8.0))
    )
    # Include thin 1.5px dark painted outline rim directly hugging brass spokes/ring so edges stay bold!
    is_brass_clean = (is_brass_w & in_w_ell).astype(np.uint8)
    # Remove tiny isolated specks
    num_wc, lbl_wc, st_wc, _ = cv2.connectedComponentsWithStats(is_brass_clean)
    big_w = np.zeros_like(is_brass_clean)
    for ci in range(1, num_wc):
        if st_wc[ci, cv2.CC_STAT_AREA] > 60:
            big_w[lbl_wc == ci] = 1
    big_w_outline = cv2.dilate(big_w, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3)))
    # Exclude the rightmost horizontal axle segment right behind the outer rim
    axle_excl = (xw_g > 475) & (yw_g > 382) & (yw_g < 408)
    big_w_final = (big_w_outline > 0) & in_w_ell & (~axle_excl)
    w_mask = np.zeros((CH, CW), dtype=np.float32)
    w_mask[wy0:wy1, wx0:wx1] = cv2.GaussianBlur(big_w_final.astype(np.float32), (3, 3), 0.45)

    wheel_circ, wheel_xy = extract_unfocussed_circular(ext, w_mask, VALVE_WHEEL_C, VALVE_WHEEL_PLANE, half_size=70)
    save_full_box(meta, 'valve_wheel', wheel_circ, wheel_xy[0], wheel_xy[1])

    # Inpaint dark riveted iron panel behind valve_wheel (leaving axle stud x=474..494 intact!)
    w_inp = np.zeros((CH, CW), dtype=bool)
    w_inp[wy0:wy1, wx0:wx1] = (w_rn <= 1.03) & (~axle_excl)
    inpaint_rgb(hull, w_inp, radius=9)
    # Paint subtle grounded contact shadow & dark iron hub axle recess behind wheel center
    hd = Image.fromarray(hull, 'RGBA')
    hdraw = ImageDraw.Draw(hd, 'RGBA')
    hdraw.ellipse([438, 386, 478, 405], fill=(82, 68, 42, 235), outline=(34, 28, 22, 240), width=1)
    hdraw.ellipse([434, 388, 452, 402], fill=(32, 28, 26, 220))
    hull = np.array(hd, dtype=np.uint8)

    # ── 7. Right-side pleated horizontal accordion bellows (`bellows_side`) ───────────────────
    bx0, by0, bx1, by1 = 602, 588, 788, 768
    sub_b = rgb[by0:by1, bx0:bx1]
    # Bellows walnut leather + brass vertical brackets are warm brown/gold (R-B > 11),
    # while the surrounding iron barrel is cool dark slate (R-B < 8)!
    is_bel = ((sub_b[..., 0] - sub_b[..., 2]) > 9.5) | ((sub_b[..., 0] > 64) & ((sub_b[..., 0] - sub_b[..., 2]) > 6.0))
    bel_u8 = cv2.morphologyEx(is_bel.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    nb, lb, stb, _ = cv2.connectedComponentsWithStats(bel_u8)
    best_b = 1 + int(np.argmax(stb[1:, cv2.CC_STAT_AREA]))
    bel_solid = (lb == best_b).astype(np.uint8)
    # Fill any tiny interior dark pleat shadow pockets inside the bellows contour
    cnt_b, _ = cv2.findContours(bel_solid, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    bel_filled = np.zeros_like(bel_solid)
    cv2.drawContours(bel_filled, cnt_b, -1, 1, -1)
    # Include crisp 2px dark outer border contour
    bel_filled = cv2.dilate(bel_filled, np.ones((3, 3), np.uint8))
    bel_mask = np.zeros((CH, CW), dtype=np.float32)
    bel_mask[by0:by1, bx0:bx1] = cv2.GaussianBlur(bel_filled.astype(np.float32), (3, 3), 0.45)
    bel_rgba = ext.copy()
    bel_rgba[..., 3] = np.clip(a * bel_mask, 0, 255).astype(np.uint8)
    save_part(meta, 'bellows_side', bel_rgba)

    # Cleanly inpaint flat dark-iron barrel wall behind the bellows so accordion pumping shows spotless steel!
    bel_inp = np.zeros((CH, CW), dtype=bool)
    bel_inp[by0:by1, bx0:bx1] = cv2.dilate(bel_filled, np.ones((7, 7), np.uint8)) > 0
    # Use clean horizontal iron sample directly above/below bellows (x=602..788, y=572..586 and y=772..788)
    top_bar = hull[574:586, bx0:bx1, :3].mean(axis=0, keepdims=True)
    bot_bar = hull[772:784, bx0:bx1, :3].mean(axis=0, keepdims=True)
    t_row = np.linspace(0.0, 1.0, by1 - by0, dtype=np.float32)[:, None, None]
    iron_fill = top_bar * (1.0 - t_row) + bot_bar * t_row
    # Add soft contact shadow near left anchor bracket where bellows mounts
    sel_b = bel_inp[by0:by1, bx0:bx1]
    hull_sub = hull[by0:by1, bx0:bx1, :3].astype(np.float32)
    hull_sub[sel_b] = iron_fill[sel_b] * 0.88
    hull[by0:by1, bx0:bx1, :3] = np.clip(hull_sub, 0, 255).astype(np.uint8)

    # ── 8. Right-side 5-slot vertical orange heat vent (`side_vent_bg` + `side_vent_glow`) ────
    vx0, vy0, vx1, vy1 = 626, 408, 766, 552
    sv_rgb = rgb[vy0:vy1, vx0:vx1]
    is_sv_fire = (sv_rgb[..., 0] > 118) & ((sv_rgb[..., 0] - sv_rgb[..., 2]) > 48)
    # Smooth exact glow patch (inpaint across thin vertical bars so glow is solid behind bars!)
    sv_bar_gap = (~is_sv_fire).astype(np.uint8) * 255
    sv_bgr = cv2.cvtColor(ext[vy0:vy1, vx0:vx1, :3], cv2.COLOR_RGB2BGR)
    sv_glow_rgb = cv2.cvtColor(cv2.inpaint(sv_bgr, sv_bar_gap, 8, cv2.INPAINT_TELEA), cv2.COLOR_BGR2RGB)
    sv_glow = np.dstack([sv_glow_rgb, np.full((vy1 - vy0, vx1 - vx0), 255, dtype=np.uint8)])
    # Taper border 3px cleanly inside vent outer iron frame
    sv_frame = np.zeros((vy1 - vy0, vx1 - vx0), dtype=np.uint8)
    sv_frame[4:-4, 4:-4] = 255
    sv_glow[..., 3] = cv2.GaussianBlur(sv_frame, (5, 5), 1.0)
    save_full_box(meta, 'side_vent_glow', sv_glow, vx0, vy0)

    # Cold dark charcoal interior backing (revealed on `die` when side_vent_glow dims to 0!)
    sv_bg = np.zeros((vy1 - vy0, vx1 - vx0, 4), dtype=np.uint8)
    yy_v = np.linspace(0.0, 1.0, vy1 - vy0, dtype=np.float32)[:, None]
    sv_bg[..., 0] = np.clip(18 + 10 * (1.0 - yy_v), 0, 255).astype(np.uint8)
    sv_bg[..., 1] = np.clip(17 + 9 * (1.0 - yy_v), 0, 255).astype(np.uint8)
    sv_bg[..., 2] = np.clip(21 + 10 * (1.0 - yy_v), 0, 255).astype(np.uint8)
    sv_bg[..., 3] = sv_glow[..., 3]
    save_full_box(meta, 'side_vent_bg', sv_bg, vx0, vy0)

    # Punch the 5 exact rectangular orange slots transparent on boiler_hull (keeping dark iron bars crisp!)
    sv_punch = np.zeros((vy1 - vy0, vx1 - vx0), dtype=np.float32)
    sv_u8 = is_sv_fire.astype(np.uint8)
    nsv, lsv, stsv, _ = cv2.connectedComponentsWithStats(sv_u8)
    for ci in range(1, nsv):
        if stsv[ci, cv2.CC_STAT_AREA] > 200:
            sv_punch[lsv == ci] = 1.0
    # Smooth 0.5px AA edge & darken thin inner bar rim pixels so no warm orange fringe persists on `die`
    sv_punch_aa = cv2.GaussianBlur(sv_punch, (3, 3), 0.45)
    hull[vy0:vy1, vx0:vx1, 3] = np.clip(hull[vy0:vy1, vx0:vx1, 3] * (1.0 - sv_punch_aa), 0, 255).astype(np.uint8)

    # ── 9. Lower ribbed ash-pan grate slots (`ash_pan_bg` + `ash_pan_glow`) ──────────────────
    ax0, ay0, ax1, ay1 = 176, 508, 334, 648
    ya_g, xa_g = np.mgrid[ay0:ay1, ax0:ax1]
    # Ash-pan trapezoidal glowing window strictly below the sloped firebox door sill!
    # Left end (181, 513)..(181, 550), right end (326, 608)..(326, 646)
    sill_top = 513.0 + (xa_g - 181.0) * (601.0 - 513.0) / (326.0 - 181.0)
    sill_bot = 543.0 + (xa_g - 181.0) * (645.0 - 543.0) / (326.0 - 181.0)
    in_ash_band = (xa_g >= 180) & (xa_g <= 327) & (ya_g >= sill_top) & (ya_g <= sill_bot)
    sa_rgb = rgb[ay0:ay1, ax0:ax1]
    is_ash_fire = in_ash_band & (sa_rgb[..., 0] > 105) & ((sa_rgb[..., 0] - sa_rgb[..., 2]) > 38)

    # Erode 1px before Telea inpaint so dark divider bar rims don't ghost into glowing slot backing
    ash_core = cv2.erode(is_ash_fire.astype(np.uint8), np.ones((3, 3), np.uint8))
    ash_gap = (ash_core == 0).astype(np.uint8) * 255
    ash_bgr = cv2.cvtColor(ext[ay0:ay1, ax0:ax1, :3], cv2.COLOR_RGB2BGR)
    ash_glow_rgb = cv2.cvtColor(cv2.inpaint(ash_bgr, ash_gap, 9, cv2.INPAINT_TELEA), cv2.COLOR_BGR2RGB)
    ash_glow_rgb[is_ash_fire] = ext[ay0:ay1, ax0:ax1, :3][is_ash_fire]
    ash_poly = poly_mask((ay1 - ay0, ax1 - ax0), [
        (179 - ax0, 510 - ay0), (328 - ax0, 598 - ay0), (328 - ax0, 646 - ay0), (179 - ax0, 546 - ay0),
    ], feather=1.0)
    ash_glow = np.dstack([ash_glow_rgb, np.clip(ash_poly * 255.0, 0, 255).astype(np.uint8)])
    save_full_box(meta, 'ash_pan_glow', ash_glow, ax0, ay0)

    ash_bg = np.zeros_like(ash_glow)
    ash_bg[..., 0] = 20
    ash_bg[..., 1] = 18
    ash_bg[..., 2] = 21
    ash_bg[..., 3] = ash_glow[..., 3]
    save_full_box(meta, 'ash_pan_bg', ash_bg, ax0, ay0)

    ash_punch = cv2.GaussianBlur(is_ash_fire.astype(np.float32), (3, 3), 0.45)
    hull[ay0:ay1, ax0:ax1, 3] = np.clip(hull[ay0:ay1, ax0:ax1, 3] * (1.0 - ash_punch), 0, 255).astype(np.uint8)

    # ── 10. Right-side firebox iron latch handle (`door_latch`) ──────────────────────────────
    # Horizontal iron latch bar crossing right stile around x=325..380, y=492..546 (strictly exclude orange fire!)
    m_latch = poly_mask((CH, CW), [
        (324, 494), (338, 497), (376, 513), (381, 520), (379, 545), (366, 545), (364, 524),
        (349, 518), (349, 533), (336, 531), (336, 514), (324, 509),
    ], feather=0.45)
    not_orange = ~((rgb[..., 0] > 110) & ((rgb[..., 0] - rgb[..., 2]) > 35))
    latch_rgba = ext.copy()
    latch_rgba[..., 3] = np.clip(a * m_latch * not_orange.astype(np.float32), 0, 255).astype(np.uint8)
    save_part(meta, 'door_latch', latch_rgba)

    # ── 11. Articulated Haunted Toothed-Arch `furnace_door` + `furnace_door_open_inner` ──────
    # Outer hinged door arch polygon (includes twin left hinge pins x~165..174, top arch rim,
    # jagged cast-iron upper teeth, 4 vertical iron grate bars, right vertical stile, bottom sloped rail)
    door_outer_pts = [
        (165, 503), (165, 412), (168, 386), (180, 366), (204, 349), (236, 343),
        (268, 349), (298, 368), (324, 396), (340, 428), (345, 460), (345, 594),
        (335, 596), (171, 509),
    ]
    m_door_outer = poly_mask((CH, CW), door_outer_pts, feather=0.45)

    # Exact firebox interior glowing opening (5 vertical orange slots between the 4 iron bars & below jagged teeth!)
    fx0, fy0, fx1, fy1 = 172, 345, 336, 586
    sf_rgb = rgb[fy0:fy1, fx0:fx1]
    yf_g, xf_g = np.mgrid[fy0:fy1, fx0:fx1]
    above_sill = yf_g < (506.0 + (xf_g - 181.0) * (579.0 - 506.0) / (327.0 - 181.0))
    # Inside inner firebox cavity arch (slightly inside door frame)
    inner_cav_pts = [
        (182, 503), (182, 412), (190, 388), (208, 370), (235, 362),
        (264, 365), (292, 381), (314, 404), (328, 434), (329, 576),
    ]
    in_cav = poly_mask((fy1 - fy0, fx1 - fx0), [(px - fx0, py - fy0) for px, py in inner_cav_pts]) > 0.5
    # Exact orange/yellow/red fire + glowing coals pixels (preserving dark iron vertical bars & sharp upper teeth!)
    is_slot_fire = (
        in_cav
        & above_sill
        & (
            ((sf_rgb[..., 0] > 116) & ((sf_rgb[..., 0] - sf_rgb[..., 2]) > 42))
            | ((sf_rgb[..., 0] > 94) & ((sf_rgb[..., 0] - sf_rgb[..., 2]) > 50) & (sf_rgb[..., 1] > 42))
        )
    )
    # Keep the 5 major vertical grate slot components (area > 400) so stray warm iron highlights stay intact!
    nsf, lsf, stsf, _ = cv2.connectedComponentsWithStats(is_slot_fire.astype(np.uint8))
    slots_mask = np.zeros_like(is_slot_fire, dtype=np.uint8)
    for ci in range(1, nsf):
        if stsf[ci, cv2.CC_STAT_AREA] > 350:
            # Close tiny isolated dark specks strictly inside the fire/coal bed
            comp = (lsf == ci).astype(np.uint8)
            comp = cv2.morphologyEx(comp, cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8))
            slots_mask |= comp
    slots_aa = cv2.GaussianBlur(slots_mask.astype(np.float32), (3, 3), 0.45)

    # Assemble furnace_door canvas (remove latch pixels & inpaint right stile neatly behind latch!)
    door_canvas = ext.copy()
    latch_on_door = (m_latch > 0.35) & (m_door_outer > 0.35)
    inpaint_rgb(door_canvas, latch_on_door, radius=6)
    door_alpha = a * m_door_outer
    door_alpha[fy0:fy1, fx0:fx1] *= (1.0 - slots_aa)
    door_canvas[..., 3] = np.clip(door_alpha, 0, 255).astype(np.uint8)
    save_part(meta, 'furnace_door', door_canvas)

    # Build charred warm-rim-lit inner open-door attachment swung wide outward-left past hinge (172, 456)!
    door_open_rgba, door_open_xy = build_door_open_inner(door_canvas, meta['furnace_door'])
    save_part(meta, 'furnace_door_open_inner', door_open_rgba, door_open_xy)

    # ── 12. True Layered Internal Firebox (drawn BEHIND boiler_hull cavity cutout!) ──────────
    cb_x0, cb_y0, cb_x1, cb_y1 = 166, 344, 344, 594
    cb_w, cb_h = cb_x1 - cb_x0, cb_y1 - cb_y0
    cav_oversize = poly_mask((cb_h, cb_w), [
        (172 - cb_x0, 512 - cb_y0), (172 - cb_x0, 404 - cb_y0), (186 - cb_x0, 372 - cb_y0),
        (212 - cb_x0, 353 - cb_y0), (244 - cb_x0, 348 - cb_y0), (282 - cb_x0, 358 - cb_y0),
        (316 - cb_x0, 386 - cb_y0), (338 - cb_x0, 424 - cb_y0), (340 - cb_x0, 588 - cb_y0),
    ], feather=1.0)
    cav_a8 = np.clip(cav_oversize * 255.0, 0, 255).astype(np.uint8)

    # 12a. firebox_bg: deep vaulted dark firebrick/soot chamber (revealed empty & cold on `die`!)
    fbg = Image.new('RGBA', (cb_w, cb_h), (0, 0, 0, 0))
    fd = ImageDraw.Draw(fbg, 'RGBA')
    fd.rectangle([0, 0, cb_w, cb_h], fill=(20, 16, 18, 255))
    # Subtle matte-gouache dark arched firebrick courses inside chamber
    fd.ellipse([18, 12, cb_w - 10, cb_h - 32], fill=(28, 22, 24, 255))
    fd.ellipse([36, 36, cb_w - 28, cb_h - 48], fill=(16, 13, 15, 255))
    for row_i, by in enumerate(range(36, cb_h - 24, 22)):
        slope_y0 = by
        slope_y1 = by + 44
        fd.line([(8, slope_y0), (cb_w - 8, slope_y1)], fill=(12, 10, 12, 175), width=2)
        off = 14 if (row_i % 2) else 0
        for bx in range(20 + off, cb_w - 12, 32):
            t_b = (bx - 8) / max(1, cb_w - 16)
            yy_b = slope_y0 + t_b * (slope_y1 - slope_y0)
            fd.line([(bx, yy_b), (bx, yy_b + 20)], fill=(12, 10, 12, 150), width=2)
    fbg_arr = np.array(fbg, dtype=np.uint8)
    fbg_arr[..., 3] = cav_a8
    save_full_box(meta, 'firebox_bg', fbg_arr, cb_x0, cb_y0)

    # 12b. coal_ash_dead: cold dark charcoal & pale grey-ash heap along sloped sill (revealed on `die`!)
    cad = Image.new('RGBA', (cb_w, cb_h), (0, 0, 0, 0))
    cd = ImageDraw.Draw(cad, 'RGBA')
    cd.polygon([
        (10, 162), (32, 140), (68, 134), (108, 146), (144, 168), (172, 198), (172, cb_h), (10, cb_h),
    ], fill=(28, 26, 30, 255))
    for cx, cy, rx, ry, col in [
        (34, 158, 14, 9, (42, 40, 45, 255)), (58, 154, 16, 10, (52, 49, 54, 255)),
        (82, 164, 18, 11, (38, 36, 40, 255)), (108, 172, 16, 10, (56, 53, 58, 255)),
        (132, 184, 18, 11, (44, 42, 46, 255)), (152, 200, 16, 10, (50, 48, 52, 255)),
        (72, 182, 15, 9, (68, 65, 68, 240)), (118, 194, 17, 10, (66, 62, 66, 240)),
        (46, 172, 13, 8, (62, 59, 62, 235)), (96, 156, 14, 8, (74, 70, 72, 225)),
    ]:
        cd.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=col)
        cd.ellipse([cx - rx * 0.6, cy - ry * 0.7, cx + rx * 0.4, cy], fill=(82, 79, 82, 125))
    cad_arr = np.array(cad, dtype=np.uint8)
    cad_arr[..., 3] = np.minimum(cad_arr[..., 3], cav_a8)
    save_full_box(meta, 'coal_ash_dead', cad_arr, cb_x0, cb_y0)

    # 12c. coal_bed_back: exact V6-B glowing fire vault & rear ember bed seamlessly inpainted across the 4 iron grate bars!
    # Preserves V6-B's exact golden-orange flame hues & red-orange coals at rest pose (tiny RGB MAE!)
    # AND looks completely continuous & blazing when the door swings wide open!
    full_slot_m = np.zeros((CH, CW), dtype=np.uint8)
    full_slot_m[fy0:fy1, fx0:fx1] = slots_mask
    sub_fire_bgr = cv2.cvtColor(ext[cb_y0:cb_y1, cb_x0:cb_x1, :3], cv2.COLOR_RGB2BGR)
    # Erode glowing pixels 2px before Telea inpaint so dark iron bar shadows NEVER ghost into open firebox!
    pure_fire = cv2.erode(full_slot_m[cb_y0:cb_y1, cb_x0:cb_x1], np.ones((5, 5), np.uint8))
    gap_m = (pure_fire == 0).astype(np.uint8) * 255
    inpainted_fire = cv2.inpaint(sub_fire_bgr, gap_m, 20, cv2.INPAINT_TELEA)
    # Gentle horizontal blur purely inside the inpainted bar gaps for seamless glowing vault
    inp_blur = cv2.GaussianBlur(inpainted_fire, (11, 7), 0)
    blend_gap = cv2.GaussianBlur((gap_m > 0).astype(np.float32), (7, 7), 1.6)[..., None]
    cbb_bgr = inpainted_fire.astype(np.float32) * (1.0 - blend_gap * 0.65) + inp_blur.astype(np.float32) * (blend_gap * 0.65)
    cbb_rgb = cv2.cvtColor(np.clip(cbb_bgr, 0, 255).astype(np.uint8), cv2.COLOR_BGR2RGB).astype(np.float32)
    # Soft warm radial vignette near upper vaulted arch roof so open firebox reads deep & three-dimensional
    yy_c = np.linspace(0.0, 1.0, cb_h, dtype=np.float32)[:, None]
    arch_depth = 0.72 + 0.28 * np.clip(yy_c / 0.42, 0.0, 1.0)
    cbb_rgb *= arch_depth[..., None]
    # Keep exact original pixels strictly inside the 5 open slots so rest-pose MAE stays ultra-low!
    slot_sub = full_slot_m[cb_y0:cb_y1, cb_x0:cb_x1] > 0
    cbb_rgb[slot_sub] = ext[cb_y0:cb_y1, cb_x0:cb_x1, :3][slot_sub].astype(np.float32)
    cbb = np.dstack([np.clip(cbb_rgb, 0, 255).astype(np.uint8), cav_a8])
    save_full_box(meta, 'coal_bed_back', cbb, cb_x0, cb_y0)

    # 12d. coal_bed_front: crisp front chunky glowing red-orange V6-B charcoal embers!
    # Masked along the bottom sloped coal mound so they sit in FRONT of the dancing flame roots!
    cf_im = Image.new('RGBA', (cb_w, cb_h), (0, 0, 0, 0))
    cfd = ImageDraw.Draw(cf_im, 'RGBA')
    coals = [
        (36, 158, 12, 7, (206, 68, 22)), (58, 162, 15, 8, (224, 86, 26)),
        (82, 166, 14, 8, (214, 72, 22)), (106, 174, 16, 9, (230, 88, 24)),
        (132, 186, 17, 9, (216, 70, 20)), (152, 202, 15, 9, (228, 84, 24)),
        (72, 182, 15, 8, (242, 118, 34)), (98, 194, 16, 9, (218, 72, 22)),
        (124, 206, 17, 9, (240, 108, 30)), (148, 218, 15, 8, (204, 62, 18)),
        (112, 154, 13, 7, (236, 106, 30)), (138, 168, 14, 8, (222, 78, 22)),
    ]
    for cx, cy, rx, ry, col in coals:
        cfd.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=(*col, 248))
        cfd.ellipse([cx - rx * 0.55, cy - ry * 0.65, cx + rx * 0.45, cy + ry * 0.05], fill=(255, 176, 62, 195))
    cf_arr = np.array(cf_im.filter(ImageFilter.GaussianBlur(radius=0.5)), dtype=np.uint8)
    cf_arr[..., 3] = np.minimum(cf_arr[..., 3], cav_a8)
    save_full_box(meta, 'coal_bed_front', cf_arr, cb_x0, cb_y0)

    # 12e. Three lively 3x-supersampled flat-gouache 2-bone curling flame tongues inside firebox cavity!
    fl = paint_flame_tongue(62, 114, 'left')
    fc = paint_flame_tongue(78, 138, 'center')
    fr = paint_flame_tongue(64, 116, 'right')
    save_full_box(meta, 'fire_tongue_l', fl, 208 - 31, 502 - 108)
    save_full_box(meta, 'fire_tongue_c', fc, 254 - 39, 520 - 130)
    save_full_box(meta, 'fire_tongue_r', fr, 298 - 32, 540 - 110)

    # 12f. fire_core_glow: additive warm golden-orange bloom inside firebox cavity
    fcg = Image.new('RGBA', (210, 230), (0, 0, 0, 0))
    fcgd = ImageDraw.Draw(fcg, 'RGBA')
    fcgd.ellipse([24, 28, 186, 202], fill=(255, 136, 32, 175))
    fcgd.ellipse([54, 62, 156, 176], fill=(255, 208, 92, 195))
    fcg = fcg.filter(ImageFilter.GaussianBlur(radius=24))
    save_part(meta, 'fire_core_glow', np.array(fcg), (254 - 105, 476 - 115))

    # ── 13. Punch complete arched firebox opening cleanly out of `boiler_hull` + add dark inner bevel! ──
    # Remove latch shadow on right iron surround outside the door & inpaint clean dark iron wall
    latch_on_hull = (m_latch > 0.35) & (m_door_outer <= 0.35)
    inpaint_rgb(hull, latch_on_hull, radius=6)
    # Punch the vaulted firebox interior opening (strictly inside the heavy bolted iron door surround,
    # keeping a realistic thick charred cast-iron inner arch bevel when door blows wide open!)
    hull_cav_pts = [
        (178, 504), (178, 410), (188, 384), (208, 365), (236, 357),
        (267, 361), (296, 378), (319, 405), (332, 437), (333, 581),
    ]
    m_hull_cav = poly_mask((CH, CW), hull_cav_pts, feather=0.6)
    # Paint dark charred inner iron bevel lip ring just outside hull_cav_pts so open maw looks thick & solid!
    cav_dil = cv2.dilate((m_hull_cav > 0.5).astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (11, 11))) > 0
    bevel_ring = cav_dil & (m_hull_cav <= 0.5)
    # Subtle inner bevel darkened iron + faint warm inner rim (only visible when door opens, covered by furnace_door at rest!)
    hull_rgb_f = hull[..., :3].astype(np.float32)
    hull_rgb_f[bevel_ring] = hull_rgb_f[bevel_ring] * 0.58 + np.array([16.0, 11.0, 10.0], dtype=np.float32)
    hull[..., :3] = np.clip(hull_rgb_f, 0, 255).astype(np.uint8)
    hull[..., 3] = np.clip(hull[..., 3].astype(np.float32) * (1.0 - m_hull_cav), 0, 255).astype(np.uint8)

    save_part(meta, 'boiler_hull', hull)

    # ── 14. Pressure gauge needles & additive Track-1 redline warning sector glow ─────────────
    (mn_rgba, mn_xy), (an_rgba, an_xy) = paint_gauges()
    save_full_box(meta, 'gauge_needle', mn_rgba, mn_xy[0], mn_xy[1])
    save_full_box(meta, 'aux_gauge_needle', an_rgba, an_xy[0], an_xy[1])

    # Exact crimson redline wedge mask from main pressure gauge (x=330..374, y=196..258) -> Track 1 additive glow!
    rx0, ry0, rx1, ry1 = 330, 196, 374, 258
    sr_g = rgb[ry0:ry1, rx0:rx1]
    is_rw = (sr_g[..., 0] > 110) & ((sr_g[..., 0] - sr_g[..., 1]) > 38) & ((sr_g[..., 0] - sr_g[..., 2]) > 38)
    rw_soft = cv2.GaussianBlur(is_rw.astype(np.float32), (0, 0), 4.2)
    rw_core = cv2.GaussianBlur(is_rw.astype(np.float32), (0, 0), 1.0)
    rw_a = np.clip(rw_core * 0.92 + rw_soft * 0.78, 0.0, 1.0)
    rw_rgba = np.zeros((ry1 - ry0, rx1 - rx0, 4), dtype=np.uint8)
    rw_rgba[..., 0] = 255
    rw_rgba[..., 1] = np.clip(48 + 72 * rw_core, 0, 255).astype(np.uint8)
    rw_rgba[..., 2] = np.clip(22 + 28 * rw_core, 0, 255).astype(np.uint8)
    rw_rgba[..., 3] = np.clip(rw_a * 255.0, 0, 255).astype(np.uint8)
    save_full_box(meta, 'gauge_red_glow', rw_rgba, rx0, ry0)

    # ── 15. Pixel-exact additive thermal veins + V2 multi-layer matte-gouache VFX (HIDDEN_AT_REST) ──
    paint_heat_seams(meta, ext)
    paint_vfx(meta)

    # Save extended reference canvas for audit debugging & write meta.json
    Image.fromarray(ext, 'RGBA').save(OUT / 'v6b_extended_1100x900.png', optimize=True)
    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Extracted {len(meta)} V2 parts -> {PARTS}')
    build_parts_sheet(meta)


if __name__ == '__main__':
    main()
