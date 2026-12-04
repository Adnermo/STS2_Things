"""Extract clean, overlap-inpainted Spine 4.2 cutout parts & flat-canvas portrait for ThingsUnframedPortrait.

Source (READ-ONLY, NEVER MODIFIED):
  STS2_Things/source_assets/monsters/unframed_portrait/unframed_portrait_hero_rgba.png

Outputs:
  STS2_Things/tools/UnframedPortraitRig/parts/*.png + meta.json
  STS2_Things/tools/UnframedPortraitRig/out/parts_sheet.png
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
SRC = ROOT / 'source_assets/monsters/unframed_portrait/unframed_portrait_hero_rgba.png'
PARTS = HERE / 'parts'
OUT = HERE / 'out'
PARTS.mkdir(parents=True, exist_ok=True)
OUT.mkdir(parents=True, exist_ok=True)

# Exact perspective inner canvas opening quad (TL, TR, BR, BL) measured on 1024x1024 hero
INNER_QUAD = np.array([
    [424.0, 173.0],
    [821.0, 145.0],
    [778.0, 809.0],
    [397.0, 751.0],
], dtype=np.float32)

# Exact perspective quads for each occluded gilded frame rail (used for crisp directional UV restoration)
LEFT_RAIL_QUAD = np.array([
    [376.0, 108.0],
    [427.0, 173.0],
    [400.0, 753.0],
    [334.0, 818.0],
], dtype=np.float32)

RIGHT_RAIL_QUAD = np.array([
    [818.0, 143.0],
    [926.0,  60.0],
    [866.0, 908.0],
    [776.0, 812.0],
], dtype=np.float32)

BOT_RAIL_QUAD = np.array([
    [395.0, 749.0],
    [781.0, 807.0],
    [846.0, 918.0],
    [333.0, 820.0],
], dtype=np.float32)

OUTER_FRAME_POLY = [
    (377, 108), (894, 52), (924, 62), (864, 902), (843, 916), (335, 818),
]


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
    return alpha_over(patch, part)


def save_part(name: str, rgba: np.ndarray, meta: dict, pad: int = 4, origin_xy: tuple[int, int] = (0, 0)) -> None:
    al = rgba[..., 3]
    ys, xs = np.where(al > 4)
    assert len(xs) > 0, f'Empty part: {name}'
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(rgba.shape[1], int(xs.max()) + 1 + pad)
    y1 = min(rgba.shape[0], int(ys.max()) + 1 + pad)
    crop = rgba[y0:y1, x0:x1]
    Image.fromarray(crop, 'RGBA').save(PARTS / f'{name}.png')
    meta[name] = {
        'x': int(x0 + origin_xy[0]),
        'y': int(y0 + origin_xy[1]),
        'w': int(x1 - x0),
        'h': int(y1 - y0),
    }


def paint_tapered_stroke(
    w: int,
    h: int,
    p0: tuple[float, float],
    p1: tuple[float, float],
    r0: float,
    r1: float,
    base_rgb: tuple[int, int, int],
    hi_rgb: tuple[int, int, int],
    lo_rgb: tuple[int, int, int],
    seed: int = 42,
) -> np.ndarray:
    """Paint a smooth matte gouache capsule/limb overlap extension."""
    out = np.zeros((h, w, 4), dtype=np.uint8)
    rmax = max(r0, r1) + 6
    x0 = max(0, int(min(p0[0], p1[0]) - rmax))
    x1 = min(w, int(max(p0[0], p1[0]) + rmax))
    y0 = max(0, int(min(p0[1], p1[1]) - rmax))
    y1 = min(h, int(max(p0[1], p1[1]) + rmax))
    if x1 <= x0 or y1 <= y0:
        return out

    yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]
    L = max(math.hypot(dx, dy), 1e-5)
    ux, uy = dx / L, dy / L
    nx, ny = -uy, ux

    rx, ry = xx - p0[0], yy - p0[1]
    t = np.clip((rx * ux + ry * uy) / L, 0.0, 1.0)
    cx = p0[0] + dx * t
    cy = p0[1] + dy * t
    dist = np.hypot(xx - cx, yy - cy)
    rad = r0 + (r1 - r0) * t
    alpha = np.clip((rad + 1.0 - dist) * 0.85, 0.0, 1.0)
    if not (alpha > 0.01).any():
        return out

    d_side = np.clip((rx * nx + ry * ny) / np.maximum(rad, 1.0), -1.0, 1.0)
    shade = np.clip(0.50 - 0.34 * d_side, 0.0, 1.0)
    rng = np.random.default_rng(seed)
    grain = cv2.GaussianBlur(rng.normal(0.0, 0.03, shade.shape).astype(np.float32), (3, 3), 0.7)
    shade = np.clip(shade + grain, 0.0, 1.0)

    lo = np.array(lo_rgb, dtype=np.float32)
    mid = np.array(base_rgb, dtype=np.float32)
    hi = np.array(hi_rgb, dtype=np.float32)
    rgb = np.where(
        shade[..., None] < 0.5,
        lo + (mid - lo) * (shade[..., None] * 2.0),
        mid + (hi - mid) * ((shade[..., None] - 0.5) * 2.0),
    )
    out[y0:y1, x0:x1, :3] = np.clip(rgb, 0.0, 255.0).astype(np.uint8)
    out[y0:y1, x0:x1, 3] = np.clip(alpha * 255.0, 0.0, 255.0).astype(np.uint8)
    return out


def restore_rail_strip(
    src_rgba: np.ndarray,
    occluder_mask: np.ndarray,
    quad: np.ndarray,
    uv_w: int,
    uv_h: int,
    axis: str = 'vertical',
    seed: int = 101,
) -> tuple[np.ndarray, np.ndarray]:
    """Restore occluded bands along a straight perspective frame rail with zero blur smearing."""
    h, w = src_rgba.shape[:2]
    dst_uv = np.array([
        [0.0, 0.0],
        [uv_w - 1.0, 0.0],
        [uv_w - 1.0, uv_h - 1.0],
        [0.0, uv_h - 1.0],
    ], dtype=np.float32)
    H_to = cv2.getPerspectiveTransform(quad, dst_uv)
    H_from = cv2.getPerspectiveTransform(dst_uv, quad)

    uv_rgba = cv2.warpPerspective(src_rgba, H_to, (uv_w, uv_h), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)
    uv_occ = cv2.warpPerspective(
        occluder_mask.astype(np.uint8) * 255, H_to, (uv_w, uv_h), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT
    ) > 12
    uv_occ = cv2.dilate(uv_occ.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9))) > 0

    out_uv = uv_rgba.astype(np.float32).copy()
    rng = np.random.default_rng(seed)

    if axis == 'vertical':
        for x in range(uv_w):
            col_occ = uv_occ[:, x]
            if not col_occ.any():
                continue
            clean_y = np.where((~col_occ) & (uv_rgba[:, x, 3] > 210) & (np.arange(uv_h) > 64) & (np.arange(uv_h) < uv_h - 64))[0]
            if len(clean_y) < 4:
                clean_y = np.where((~col_occ) & (uv_rgba[:, x, 3] > 200))[0]
            if len(clean_y) < 2:
                continue
            occ_y = np.where(col_occ)[0]
            for y in occ_y:
                above = clean_y[clean_y < y]
                below = clean_y[clean_y > y]
                if len(above) > 0 and len(below) > 0:
                    y0 = int(above[-1])
                    y1 = int(below[0])
                    t = (y - y0) / max(float(y1 - y0), 1.0)
                    # Smooth mirrored texture sampling inside clean window so gold stipple looks 100% organic!
                    span_a = min(46, max(1, len(above) - 1))
                    span_b = min(46, max(1, len(below) - 1))
                    ia = len(above) - 1 - int(abs(((y - y0) % (2 * span_a)) - span_a)) if span_a > 1 else len(above) - 1
                    ib = int(abs(((y1 - y) % (2 * span_b)) - span_b)) if span_b > 1 else 0
                    c0 = uv_rgba[int(above[ia]), x, :3].astype(np.float32)
                    c1 = uv_rgba[int(below[ib]), x, :3].astype(np.float32)
                    out_uv[y, x, :3] = c0 * (1.0 - t) + c1 * t
                    out_uv[y, x, 3] = max(out_uv[y, x, 3], 255.0)
                elif len(above) > 0:
                    j0 = int(above[-min(len(above), 1 + (y - int(above[-1])) % 24)])
                    out_uv[y, x, :3] = uv_rgba[j0, x, :3]
                    out_uv[y, x, 3] = 255.0
                elif len(below) > 0:
                    j1 = int(below[min(len(below) - 1, (int(below[0]) - y) % 24)])
                    out_uv[y, x, :3] = uv_rgba[j1, x, :3]
                    out_uv[y, x, 3] = 255.0
    else:
        for y in range(uv_h):
            row_occ = uv_occ[y, :]
            if not row_occ.any():
                continue
            clean_x = np.where((~row_occ) & (uv_rgba[y, :, 3] > 210) & (np.arange(uv_w) > 52) & (np.arange(uv_w) < uv_w - 52))[0]
            if len(clean_x) < 4:
                clean_x = np.where((~row_occ) & (uv_rgba[y, :, 3] > 200))[0]
            if len(clean_x) < 2:
                continue
            occ_x = np.where(row_occ)[0]
            for x in occ_x:
                left = clean_x[clean_x < x]
                right = clean_x[clean_x > x]
                if len(left) > 0 and len(right) > 0:
                    x0 = int(left[-1])
                    x1 = int(right[0])
                    t = (x - x0) / max(float(x1 - x0), 1.0)
                    span_l = min(36, max(1, len(left) - 1))
                    span_r = min(36, max(1, len(right) - 1))
                    il = len(left) - 1 - int(abs(((x - x0) % (2 * span_l)) - span_l)) if span_l > 1 else len(left) - 1
                    ir = int(abs(((x1 - x) % (2 * span_r)) - span_r)) if span_r > 1 else 0
                    c0 = uv_rgba[y, int(left[il]), :3].astype(np.float32)
                    c1 = uv_rgba[y, int(right[ir]), :3].astype(np.float32)
                    out_uv[y, x, :3] = c0 * (1.0 - t) + c1 * t
                    out_uv[y, x, 3] = max(out_uv[y, x, 3], 255.0)
                elif len(left) > 0:
                    out_uv[y, x, :3] = uv_rgba[y, int(left[-1]), :3]
                    out_uv[y, x, 3] = 255.0
                elif len(right) > 0:
                    out_uv[y, x, :3] = uv_rgba[y, int(right[0]), :3]
                    out_uv[y, x, 3] = 255.0

    speck = cv2.GaussianBlur(rng.normal(0.0, 3.8, (uv_h, uv_w)).astype(np.float32), (3, 3), 0.7)
    occ_soft = cv2.GaussianBlur(uv_occ.astype(np.float32), (7, 7), 1.8)
    out_uv[..., :3] = np.clip(out_uv[..., :3] + speck[..., None] * occ_soft[..., None], 0.0, 255.0)

    warped_rgba = cv2.warpPerspective(
        np.clip(out_uv, 0, 255).astype(np.uint8), H_from, (w, h), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT
    )
    warped_blend = cv2.warpPerspective(
        occ_soft, H_from, (w, h), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT
    )
    return warped_rgba, np.clip(warped_blend, 0.0, 1.0)


def synthesize_clean_canvas_uv(src: np.ndarray, m_aristocrat_all: np.ndarray) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    """Reconstruct a completely clean moody Prussian-slate & dusty-plum painted canvas in 420x660 UV space."""
    W_UV, H_UV = 420, 660
    dst_uv = np.array([
        [0.0, 0.0],
        [W_UV - 1.0, 0.0],
        [W_UV - 1.0, H_UV - 1.0],
        [0.0, H_UV - 1.0],
    ], dtype=np.float32)
    H_to = cv2.getPerspectiveTransform(INNER_QUAD, dst_uv)
    H_from = cv2.getPerspectiveTransform(dst_uv, INNER_QUAD)

    uv_src = cv2.warpPerspective(src[..., :3], H_to, (W_UV, H_UV), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)
    uv_occ = cv2.warpPerspective(
        m_aristocrat_all.astype(np.uint8) * 255, H_to, (W_UV, H_UV), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT
    ) > 12
    uv_occ_fit = cv2.dilate(uv_occ.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (25, 25))) > 0

    margin = np.zeros((H_UV, W_UV), dtype=bool)
    margin[18:H_UV - 18, 18:W_UV - 18] = True
    clean = (~uv_occ_fit) & margin
    cy, cx = np.where(clean)
    xn = (cx.astype(np.float32) / W_UV) - 0.5
    yn = (cy.astype(np.float32) / H_UV) - 0.5
    A = np.stack([np.ones_like(xn), xn, yn, xn * xn, xn * yn, yn * yn], axis=1)

    yy, xx = np.mgrid[0:H_UV, 0:W_UV].astype(np.float32)
    xg = (xx / W_UV) - 0.5
    yg = (yy / H_UV) - 0.5
    bg_fit = np.zeros((H_UV, W_UV, 3), dtype=np.float32)
    for c in range(3):
        coef, *_ = np.linalg.lstsq(A, uv_src[cy, cx, c].astype(np.float32), rcond=None)
        bg_fit[..., c] = (
            coef[0] + coef[1] * xg + coef[2] * yg
            + coef[3] * xg * xg + coef[4] * xg * yg + coef[5] * yg * yg
        )

    rng = np.random.default_rng(2026)
    cloud1 = cv2.GaussianBlur(rng.normal(0.0, 1.0, (H_UV, W_UV)).astype(np.float32), (0, 0), sigmaX=52, sigmaY=78)
    cloud2 = cv2.GaussianBlur(rng.normal(0.0, 1.0, (H_UV, W_UV)).astype(np.float32), (0, 0), sigmaX=26, sigmaY=38)
    cloud1 /= max(float(np.std(cloud1)), 1e-4)
    cloud2 /= max(float(np.std(cloud2)), 1e-4)

    # Broad soft diagonal gouache wash (avoiding repetitive fine streak hatching!)
    brush_raw = rng.normal(0.0, 1.0, (H_UV, W_UV)).astype(np.float32)
    brush_soft = cv2.GaussianBlur(brush_raw, (0, 0), sigmaX=12, sigmaY=4)
    M_ang = cv2.getRotationMatrix2D((W_UV * 0.5, H_UV * 0.5), 32.0, 1.0)
    brush = cv2.warpAffine(brush_soft, M_ang, (W_UV, H_UV), borderMode=cv2.BORDER_REFLECT)
    brush /= max(float(np.std(brush)), 1e-4)

    plum_tint = np.array([86.0, 62.0, 82.0], dtype=np.float32)
    slate_tint = np.array([64.0, 76.0, 102.0], dtype=np.float32)
    plum_w = np.clip(0.18 + 0.16 * cloud1 + 0.08 * cloud2, 0.0, 0.40)[..., None]
    synth = bg_fit * (1.0 - plum_w) + plum_tint * plum_w
    slate_w = np.clip(0.14 - 0.12 * cloud1, 0.0, 0.28)[..., None]
    synth = synth * (1.0 - slate_w) + slate_tint * slate_w
    synth += (brush * 3.0 + cloud2 * 3.2)[..., None]

    fine = cv2.GaussianBlur(rng.normal(0.0, 2.0, (H_UV, W_UV)).astype(np.float32), (3, 3), 0.7)
    synth += fine[..., None]

    # Subtle recessed frame cast shadow along all 4 inner edges
    sh_top = np.clip(1.0 - yy / 48.0, 0.0, 1.0) ** 1.6
    sh_left = np.clip(1.0 - xx / 34.0, 0.0, 1.0) ** 1.6
    sh_right = np.clip(1.0 - (W_UV - 1 - xx) / 24.0, 0.0, 1.0) ** 1.8
    sh_bot = np.clip(1.0 - (H_UV - 1 - yy) / 26.0, 0.0, 1.0) ** 1.8
    edge_dark = 1.0 - np.clip(0.42 * sh_top + 0.34 * sh_left + 0.22 * sh_right + 0.20 * sh_bot, 0.0, 0.56)
    synth *= edge_dark[..., None]

    uv_occ_rep = cv2.dilate(uv_occ.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (19, 19)))
    rep_soft = cv2.GaussianBlur(uv_occ_rep.astype(np.float32), (29, 29), 8.5)[..., None]
    canvas_uv = uv_src.astype(np.float32) * (1.0 - rep_soft) + synth * rep_soft
    return np.clip(canvas_uv, 0, 255).astype(np.uint8), H_to, H_from


def build_flat_canvas_portrait(
    canvas_uv: np.ndarray,
    head_rgba: np.ndarray,
    eyes_rgba: np.ndarray,
    torso_clean_rgba: np.ndarray,
    src_rgba: np.ndarray,
    H_from_uv: np.ndarray,
    canvas_wh: tuple[int, int],
) -> tuple[np.ndarray, np.ndarray]:
    """Synthesize a rich, stately 18th-century 2D oil-painted aristocrat bust centered inside the canvas UV space,
    plus separate `eyes_flat.png` centered precisely inside the painted skull's dark eye sockets!
    """
    W_UV, H_UV = canvas_uv.shape[1], canvas_uv.shape[0]
    w, h = canvas_wh

    # 1. Start from torso_clean_rgba (no articulation shoulder balls!) & build a classic dignified draped coat bust!
    yy_b, xx_b = np.mgrid[0:h, 0:w].astype(np.float32)
    bust_raw = torso_clean_rgba.copy()
    # Keep high collar, crimson ruffled cravat, and full upper chest; softly extend natural dark slate-teal
    # formal portrait shoulders draped downward so it reads as an authentic aristocratic oil bust!
    drape_im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    dr = ImageDraw.Draw(drape_im)
    # Softly sloped classic portrait shoulders behind the high collar & cravat (covers right-arm cutout cleanly!)
    dr.polygon([
        (434, 378), (382, 424), (362, 540), (388, 615),
        (658, 615), (682, 508), (664, 386), (620, 326),
        (560, 314), (518, 320), (470, 344),
    ], fill=(68, 82, 90, 255))
    # Subtle inner lit chest drape plane (upper-left key light)
    dr.polygon([
        (432, 386), (392, 434), (386, 548), (474, 560), (484, 412),
    ], fill=(88, 108, 114, 215))
    # Broad flat gouache right-shoulder coat plane bridging smoothly past x=615..668
    dr.polygon([
        (586, 328), (636, 366), (668, 444), (668, 558), (582, 578), (576, 408),
    ], fill=(64, 76, 84, 238))
    # Right shoulder deep maroon-slate coat shadow (chiaroscuro falloff)
    dr.polygon([
        (612, 348), (656, 405), (666, 550), (604, 582), (598, 422),
    ], fill=(50, 48, 60, 222))
    drape_im = drape_im.filter(ImageFilter.GaussianBlur(radius=3))
    drape_arr = np.array(drape_im)
    # Add fine gouache texture to shoulder drape
    rng = np.random.default_rng(88)
    d_grain = cv2.GaussianBlur(rng.normal(0.0, 5.5, (h, w)).astype(np.float32), (5, 5), 1.1)
    drape_arr[..., :3] = np.clip(drape_arr[..., :3].astype(np.float32) + d_grain[..., None], 0, 255).astype(np.uint8)

    bust_full = fill_behind_only(bust_raw, drape_arr)
    # Soften tiny rough cutout teeth on right shoulder edge (x > 612, y=318..430) with painted slate glaze
    patch_r = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(patch_r).polygon([
        (606, 324), (654, 366), (662, 436), (618, 444), (602, 376),
    ], fill=(64, 74, 82, 175))
    patch_r_arr = np.array(patch_r.filter(ImageFilter.GaussianBlur(radius=4)))
    bust_full = alpha_over(bust_full, patch_r_arr)

    # Classic oval portrait bust vignette fade below chest (solid above y=495, smooth velvety fade to y=605)
    dx_v = (xx_b - 524.0) / 154.0
    dy_v = (yy_b - 432.0) / 172.0
    oval_fade = np.clip((1.06 - np.hypot(dx_v, np.maximum(0.0, dy_v))) / 0.34, 0.0, 1.0)
    top_keep = (yy_b < 455.0).astype(np.float32) * np.clip((148.0 - np.abs(xx_b - 524.0)) / 40.0, 0.0, 1.0)
    v_mask = np.maximum(oval_fade, top_keep)
    # Soft outer fade at bottom
    bot_fade = np.clip((602.0 - yy_b) / 96.0, 0.0, 1.0)
    bust_full[..., 3] = np.clip(bust_full[..., 3].astype(np.float32) * v_mask * bot_fade, 0, 255).astype(np.uint8)

    # Place stately aristocrat portrait proudly centered inside 420x660 UV space (scale 1.08x!)
    scale_p = 1.08
    # Bust centered proudly in UV space with balanced 3/4 Rembrandt breathing room in front of gaze
    tx_uv = 228.0 - 512.0 * scale_p
    ty_uv = 342.0 - 385.0 * scale_p
    M_bust = np.array([[scale_p, 0.0, tx_uv], [0.0, scale_p, ty_uv]], dtype=np.float32)
    t_uv = cv2.warpAffine(bust_full, M_bust, (W_UV, H_UV), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_CONSTANT)

    # Rotate head slightly upright (-4.5 deg around neck pivot) so he looks poised & formal inside the portrait!
    M_rot = cv2.getRotationMatrix2D((466.0, 338.0), -4.5, 1.0)
    h_rot = cv2.warpAffine(head_rgba, M_rot, (w, h), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_CONSTANT)
    e_rot = cv2.warpAffine(eyes_rgba, M_rot, (w, h), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_CONSTANT)

    M_head = np.array([
        [scale_p, 0.0, tx_uv + 16.0 * scale_p],
        [0.0, scale_p, ty_uv + 8.0 * scale_p],
    ], dtype=np.float32)
    h_uv = cv2.warpAffine(h_rot, M_head, (W_UV, H_UV), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_CONSTANT)
    e_uv = cv2.warpAffine(e_rot, M_head, (W_UV, H_UV), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_CONSTANT)

    # Dark moody antique oval portrait vignette behind the bust (gives instant classic haunted-painting depth!)
    yy_u, xx_u = np.mgrid[0:H_UV, 0:W_UV].astype(np.float32)
    oval_d = np.hypot((xx_u - 210.0) / 172.0, (yy_u - 340.0) / 248.0)
    halo_a = np.clip((1.08 - oval_d) / 0.56, 0.0, 1.0) ** 1.35
    halo = np.zeros((H_UV, W_UV, 4), dtype=np.uint8)
    halo[..., :3] = np.array([38, 36, 52], dtype=np.uint8)
    halo[..., 3] = np.clip(halo_a * 135.0, 0, 255).astype(np.uint8)

    # Subtle antique warm rim behind bald skull (classic Rembrandt chiaroscuro oil portrait backlighting!)
    skull_d = np.hypot((xx_u - 190.0) / 112.0, (yy_u - 242.0) / 128.0)
    glow_bg = np.zeros((H_UV, W_UV, 4), dtype=np.uint8)
    glow_bg[..., :3] = np.array([106, 98, 114], dtype=np.uint8)
    glow_bg[..., 3] = np.clip(np.exp(-(skull_d ** 2) * 1.9) * 58.0, 0, 255).astype(np.uint8)

    port_uv = alpha_over(halo, glow_bg)
    port_uv = alpha_over(port_uv, t_uv)
    port_uv = alpha_over(port_uv, h_uv)

    # Antique oil-painting canvas glaze + fine linen weave so it unmistakably reads as FLAT 2D PAINT on canvas!
    p_rgb = port_uv[..., :3].astype(np.float32)
    p_a = port_uv[..., 3:4].astype(np.float32) / 255.0

    # 20% varnish atmosphere pull toward moody Prussian-slate/plum canvas (slightly warmer aged-varnish tint)
    glaze_rgb = canvas_uv.astype(np.float32) * 0.62 + np.array([72.0, 66.0, 74.0], dtype=np.float32) * 0.38
    p_rgb = p_rgb * 0.80 + glaze_rgb * 0.20

    # Gentle chiaroscuro falloff across lower bust
    low_f = np.clip((yy_u - 405.0) / 195.0, 0.0, 1.0)
    p_rgb = p_rgb * (1.0 - 0.42 * low_f[..., None]) + canvas_uv.astype(np.float32) * (0.42 * low_f[..., None])

    # Crisp subtle linen canvas cross-weave grain
    wx = np.sin(xx_u * (math.pi / 2.8))
    wy = np.sin(yy_u * (math.pi / 2.8))
    weave = (wx * 2.4 + wy * 2.4 + wx * wy * 1.4)[..., None]
    p_rgb = np.clip(p_rgb + weave, 0.0, 255.0)

    # Recessed inner-bevel frame shadow
    sh_top = np.clip(1.0 - yy_u / 48.0, 0.0, 1.0) ** 1.5
    sh_left = np.clip(1.0 - xx_u / 32.0, 0.0, 1.0) ** 1.5
    p_rgb *= (1.0 - np.clip(0.32 * sh_top + 0.25 * sh_left, 0.0, 0.45))[..., None]

    edge_in = (
        np.clip((xx_u - 2.0) / 6.0, 0.0, 1.0)
        * np.clip((W_UV - 3.0 - xx_u) / 6.0, 0.0, 1.0)
        * np.clip((yy_u - 2.0) / 6.0, 0.0, 1.0)
        * np.clip((H_UV - 3.0 - yy_u) / 6.0, 0.0, 1.0)
    )
    port_uv[..., :3] = np.clip(p_rgb, 0.0, 255.0).astype(np.uint8)
    port_uv[..., 3] = np.clip(p_a[..., 0] * edge_in * 255.0, 0, 255).astype(np.uint8)

    # Warm luminous amber glint on the two darting flat portrait eyes so they pierce the intangible haze!
    e_rgb = e_uv[..., :3].astype(np.float32)
    e_rgb[..., 0] = np.clip(e_rgb[..., 0] * 1.22 + 28.0, 0.0, 255.0)
    e_rgb[..., 1] = np.clip(e_rgb[..., 1] * 1.14 + 16.0, 0.0, 255.0)
    e_rgb[..., 2] = np.clip(e_rgb[..., 2] * 0.78, 0.0, 255.0)
    e_uv[..., :3] = e_rgb.astype(np.uint8)

    flat_portrait = cv2.warpPerspective(port_uv, H_from_uv, (w, h), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_CONSTANT)
    flat_eyes = cv2.warpPerspective(e_uv, H_from_uv, (w, h), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_CONSTANT)

    inner_m = poly_mask(w, h, INNER_QUAD.tolist())
    flat_portrait[~inner_m] = 0
    flat_eyes[~inner_m] = 0
    return flat_portrait, flat_eyes


def make_paint_ripple_veil(H_from_uv: np.ndarray, w: int, h: int) -> np.ndarray:
    """Create authentic matte-gouache concentric wet-oil-paint swirl & impasto varnish ripples.

    Drawn strictly BEHIND `frame_rim_front` so the ornate gilded molding naturally clips it!
    Palette matches hero art:
      - Prussian indigo  #22314A  (34, 49, 74)
      - Deep trough ink  #1B263B  (27, 38, 59)
      - Dusty violet     #4B4C6D  (75, 76, 109)
      - Muted teal-slate #567387  (86, 115, 135)
      - Turpentine cyan  #8DB8C9  (141, 184, 201)
      - Impasto crest    #BDD7E0  (189, 215, 224)
      - Warm ochre glint #B99E5E  (185, 158, 94)
    ZERO smooth airbrushed Photoshop cloud blur — crisp flat-blocked hand-painted gouache ring strokes!
    """
    W_UV, H_UV = 420, 660
    rng = np.random.default_rng(777)

    # Base crisp-stepped matte oil glaze (richer Prussian indigo around rim, clearer center for Rembrandt bust)
    yy, xx = np.mgrid[0:H_UV, 0:W_UV].astype(np.float32)
    cx, cy = 208.0, 326.0
    nx = (xx - cx) / 188.0
    ny = (yy - cy) / 282.0
    rn = np.hypot(nx, ny)
    base_arr = np.zeros((H_UV, W_UV, 4), dtype=np.uint8)
    # 3 stepped gouache wash bands (no smooth fog gradient!)
    ang_b = np.arctan2(ny, nx)
    wob_b = 0.055 * np.sin(ang_b * 3.0 + 0.8) + 0.035 * np.cos(ang_b * 5.0 - 0.5)
    rw_b = rn + wob_b
    for r_hi, col, al_v in [
        (1.45, (34, 49, 74), 178),     # outer Prussian indigo rim wash
        (0.92, (52, 58, 86), 146),     # mid dusty slate-indigo oil pool
        (0.62, (75, 76, 109), 118),    # inner violet-slate varnish pool
        (0.34, (34, 49, 74), 132),     # dark swirling portal heart
    ]:
        m = rw_b <= r_hi
        base_arr[m, :3] = col
        base_arr[m, 3] = al_v

    im = Image.fromarray(base_arr, 'RGBA')
    dr = ImageDraw.Draw(im)

    def draw_gouache_arc(
        rx: float,
        ry: float,
        a0_deg: float,
        a1_deg: float,
        th_base: float,
        col: tuple[int, int, int],
        alpha_v: int,
        spiral_dr: float = 0.0,
        steps: int = 18,
        jagged: float = 0.16,
        phase: float = 0.0,
        ox: float = 0.0,
        oy: float = 0.0,
    ) -> None:
        """Draw a single chunky angular polygonal-lasso matte gouache brush arc."""
        outer_pts: list[tuple[float, float]] = []
        inner_pts: list[tuple[float, float]] = []
        for i in range(steps + 1):
            u = i / steps
            ang = math.radians(a0_deg + (a1_deg - a0_deg) * u)
            # Crisp hand-clicked facet taper (blunt painterly brush tips, not needle points)
            taper = (math.sin(math.pi * u) ** 0.52) * (0.78 + 0.22 * math.cos(u * 9.0 + phase))
            wob = 1.0 + 0.048 * math.sin(ang * 3.0 + phase) + 0.028 * math.cos(ang * 5.0 - phase * 1.3)
            jit_o = 1.0 + rng.uniform(-jagged, jagged)
            jit_i = 1.0 + rng.uniform(-jagged, jagged)
            r_cur_x = (rx + spiral_dr * (u - 0.5)) * wob
            r_cur_y = (ry + spiral_dr * 1.35 * (u - 0.5)) * wob
            ht = max(1.2, th_base * taper)
            ca, sa = math.cos(ang), math.sin(ang)
            px = cx + ox + ca * r_cur_x
            py = cy + oy + sa * r_cur_y
            # Approximate outward ellipse normal
            gnx, gny = ca / max(rx, 1.0), sa / max(ry, 1.0)
            gn = max(math.hypot(gnx, gny), 1e-5)
            gnx /= gn
            gny /= gn
            outer_pts.append((px + gnx * ht * jit_o, py + gny * ht * jit_o))
            inner_pts.append((px - gnx * ht * jit_i, py - gny * ht * jit_i))
        dr.polygon(outer_pts + list(reversed(inner_pts)), fill=(*col, alpha_v))

    # Diagonal vintage varnish brush strokes tucked softly behind the concentric rings
    for diag_i in range(6):
        y_off = -190.0 + diag_i * 78.0 + rng.uniform(-12.0, 12.0)
        p_col = (75, 76, 109) if diag_i % 2 == 0 else (34, 49, 74)
        dr.polygon([
            (18, cy + y_off + 46),
            (398, cy + y_off - 74),
            (402, cy + y_off - 42),
            (22, cy + y_off + 78),
        ], fill=(*p_col, 72))

    # 6 concentric hand-painted wet-oil ripple rings (outer -> inner):
    # Each ring layers: (1) deep Prussian trough -> (2) chunky violet/slate impasto body ->
    # (3) crisp turpentine-cyan highlight ridge -> (4) faint warm ochre upper-left glint!
    indigo_dark = (24, 35, 56)
    prussian = (34, 49, 74)
    violet = (75, 76, 109)
    teal_slate = (86, 118, 138)
    turp_cyan = (141, 184, 201)
    turp_hi = (188, 216, 226)
    ochre_glint = (185, 158, 94)

    rings = [
        # (rx, ry, th, spiral, segments)
        (206.0, 304.0, 19.0, 12.0, [(-154, -84), (-46, 26), (56, 138), (156, 200)]),
        (174.0, 260.0, 17.5, 14.0, [(-168, -72), (-54, 42), (62, 165)]),
        (142.0, 212.0, 16.0, 16.0, [(-192, -92), (-74, 18), (38, 132), (144, 174)]),
        (111.0, 166.0, 14.2, 15.0, [(-158, -46), (-24, 82), (104, 198)]),
        (82.0,  122.0, 12.5, 13.0, [(-180, -68), (-42, 64), (86, 172)]),
        (54.0,   82.0, 10.2, 11.0, [(-148, -18), (12, 138), (156, 208)]),
        (30.0,   45.0,  8.0,  8.0, [(-164, 14), (42, 182)]),
    ]

    for r_i, (rx, ry, th, sp, segs) in enumerate(rings):
        ph = r_i * 1.17 + 0.35
        for s_i, (a0, a1) in enumerate(segs):
            # 1. Deep wet-oil ripple trough shifted slightly lower-right (key light from upper-left!)
            draw_gouache_arc(
                rx - th * 0.45, ry - th * 0.55, a0 - 6, a1 + 4, th * 0.88,
                indigo_dark if (r_i % 2 == 0) else prussian, 196,
                spiral_dr=sp, steps=16, jagged=0.14, phase=ph + s_i, ox=3.5, oy=4.5,
            )
            # 2. Broad chunky dusty violet-slate / teal-slate impasto ridge
            body_col = violet if (r_i + s_i) % 2 == 0 else teal_slate
            draw_gouache_arc(
                rx, ry, a0, a1, th * 0.78,
                body_col, 188,
                spiral_dr=sp, steps=16, jagged=0.16, phase=ph + s_i * 0.7,
            )
            # 3. Crisp turpentine-cyan wet varnish sheen riding the crest
            span = a1 - a0
            c0 = a0 + span * 0.14
            c1 = a1 - span * 0.16
            draw_gouache_arc(
                rx + th * 0.18, ry + th * 0.22, c0, c1, max(3.2, th * 0.36),
                turp_cyan, 212 if r_i in (1, 2, 3) else 182,
                spiral_dr=sp * 0.8, steps=14, jagged=0.15, phase=ph + 2.1 + s_i, ox=-2.0, oy=-2.5,
            )
            # 4. Thin high-key impasto peak flick (only on lit side arcs facing upper-left/lower-right)
            mid_a = math.radians(0.5 * (a0 + a1))
            lit = -math.cos(mid_a) * 0.68 - math.sin(mid_a) * 0.73
            if lit > -0.15:
                h0 = a0 + span * 0.26
                h1 = a0 + span * 0.62
                draw_gouache_arc(
                    rx + th * 0.28, ry + th * 0.32, h0, h1, max(2.0, th * 0.17),
                    turp_hi, 206,
                    spiral_dr=sp * 0.5, steps=10, jagged=0.12, phase=ph + 4.0, ox=-2.8, oy=-3.2,
                )
            # 5. Sparse faint warm ochre-gold candlelight glints echoing the gilded frame!
            if (r_i in (0, 1, 2, 4)) and (lit > 0.28 or (r_i == 1 and s_i == 2)):
                g0 = a0 + span * 0.34
                g1 = a0 + span * 0.58
                draw_gouache_arc(
                    rx + th * 0.36, ry + th * 0.40, g0, g1, max(1.8, th * 0.14),
                    ochre_glint, 168,
                    spiral_dr=sp * 0.3, steps=8, jagged=0.18, phase=ph + 5.3, ox=-3.2, oy=-3.5,
                )

    # Small dry-brush impasto paint flecks spiraling outward (authentic Mega Crit gouache grit!)
    for _ in range(95):
        rad_u = rng.uniform(0.14, 0.96)
        ang = rng.uniform(-math.pi, math.pi)
        px = cx + math.cos(ang) * rad_u * 182.0
        py = cy + math.sin(ang) * rad_u * 272.0
        tx, ty = -math.sin(ang), math.cos(ang) * 1.35
        tn = max(math.hypot(tx, ty), 1e-5)
        tx /= tn
        ty /= tn
        flen = rng.uniform(6.0, 18.0)
        fw = rng.uniform(1.8, 4.4)
        pick = rng.random()
        if pick < 0.36:
            fcol, fal = turp_cyan, int(rng.uniform(145, 205))
        elif pick < 0.62:
            fcol, fal = violet, int(rng.uniform(155, 210))
        elif pick < 0.84:
            fcol, fal = indigo_dark, int(rng.uniform(160, 215))
        else:
            fcol, fal = ochre_glint, int(rng.uniform(125, 178))
        nxp, nyp = -ty, tx
        dr.polygon([
            (px - tx * flen * 0.5, py - ty * flen * 0.5),
            (px + nxp * fw, py + nyp * fw),
            (px + tx * flen * 0.5, py + ty * flen * 0.5),
            (px - nxp * fw, py - nyp * fw),
        ], fill=(*fcol, fal))

    arr = np.array(im, dtype=np.float32)
    # Crisp fine dry-brush canvas tooth grain (NOT cloud blur!)
    tooth = rng.normal(0.0, 5.2, (H_UV, W_UV)).astype(np.float32)
    wx = np.sin(xx * (math.pi / 3.0))
    wy = np.sin(yy * (math.pi / 3.0))
    weave = wx * 2.4 + wy * 2.4
    arr[..., :3] = np.clip(arr[..., :3] + (tooth + weave)[..., None], 0.0, 255.0)

    # Tiny 1px antialias ONLY on polygon alpha stair-steps (zero blurry fog!)
    arr[..., 3] = np.clip(cv2.GaussianBlur(arr[..., 3], (3, 3), 0.55), 0.0, 232.0)

    # Keep sharp clip aligned tightly to INNER_QUAD (+6px overlap tucked safely under frame_rim_front)
    veil_uv = arr.astype(np.uint8)
    # Slight scale outward by 1.03 around center so edges tuck cleanly beneath frame_rim_front wooden lip
    M_pad = cv2.getRotationMatrix2D((W_UV * 0.5, H_UV * 0.5), 0.0, 1.03)
    veil_uv_pad = cv2.warpAffine(veil_uv, M_pad, (W_UV, H_UV), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
    veil = cv2.warpPerspective(veil_uv_pad, H_from_uv, (w, h), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)

    inner_pad = cv2.dilate(
        poly_mask(w, h, INNER_QUAD.tolist()).astype(np.uint8) * 255,
        cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (11, 11)),
    ) > 0
    veil[~inner_pad] = 0
    return veil


def make_paint_slash_vfx(w: int, h: int, center: tuple[int, int] = (230, 560)) -> np.ndarray:
    """Create a dramatic matte vermilion & ochre impasto gouache slash arc & paint splatter."""
    rng = np.random.default_rng(404)
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx, cy = center

    dark_red = (128, 32, 24)
    verm = (196, 62, 36)
    ochre = (218, 138, 56)

    n_seg = 44
    def draw_arc(a0, a1, r_base, r_bulge, th, power, col, alpha_v):
        op, ip = [], []
        for i in range(n_seg + 1):
            u = i / n_seg
            ang = math.radians(a0 + (a1 - a0) * u)
            taper = math.sin(math.pi * u) ** power
            rm = r_base + r_bulge * math.sin(math.pi * u)
            ht = th * taper
            op.append((cx + math.cos(ang) * (rm + ht), cy + math.sin(ang) * (rm + ht)))
            ip.append((cx + math.cos(ang) * (rm - ht), cy + math.sin(ang) * (rm - ht)))
        d.polygon(op + list(reversed(ip)), fill=(*col, alpha_v))

    draw_arc(-118.0, 32.0, 156.0, 18.0, 34.0, 0.72, dark_red, 232)
    draw_arc(-112.0, 26.0, 160.0, 16.0, 22.0, 0.85, verm, 242)
    draw_arc(-102.0, 14.0, 169.0, 14.0, 9.0, 1.10, ochre, 224)

    for _ in range(36):
        ang = math.radians(rng.uniform(-125.0, 38.0))
        dist = rng.uniform(135.0, 245.0)
        rr = rng.uniform(4.0, 13.5)
        px = cx + math.cos(ang) * dist
        py = cy + math.sin(ang) * dist
        col = verm if rng.random() > 0.32 else (ochre if rng.random() > 0.55 else dark_red)
        tx, ty = -math.sin(ang), math.cos(ang)
        d.line([(px - tx * rr * 1.4, py - ty * rr * 1.4), (px + tx * rr * 1.4, py + ty * rr * 1.4)],
               fill=(*col, int(rng.uniform(200, 245))), width=max(3, int(rr * 1.05)))
        d.ellipse((px - rr * 0.7, py - rr * 0.7, px + rr * 0.7, py + rr * 0.7),
                  fill=(*col, int(rng.uniform(205, 245))))

    arr = np.array(im, dtype=np.float32)
    grain = cv2.GaussianBlur(rng.normal(0.0, 8.0, (h, w)).astype(np.float32), (3, 3), 0.7)
    arr[..., :3] = np.clip(arr[..., :3] + grain[..., None], 0.0, 255.0)
    arr[..., 3] = cv2.GaussianBlur(arr[..., 3], (3, 3), 0.7)
    return arr.astype(np.uint8)


def main() -> None:
    for old_png in PARTS.glob('*.png'):
        old_png.unlink()

    src = np.array(Image.open(SRC).convert('RGBA'))
    h, w = src.shape[:2]
    alpha_ok = src[..., 3] > 6
    r = src[..., 0].astype(np.float32)
    g = src[..., 1].astype(np.float32)
    b = src[..., 2].astype(np.float32)
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)

    # ------------------------------------------------------------------
    # 1. Head (`head_emerged`) + Pure Round Glowing Pinprick Eyes (`eyes_emerged`)
    # ------------------------------------------------------------------
    head_poly = poly_mask(w, h, [
        (434, 188), (484, 189), (512, 211), (521, 248), (515, 266),
        (513, 294), (501, 312), (495, 330), (490, 344), (494, 359),
        (476, 367), (446, 359), (422, 352), (407, 346), (404, 316),
        (389, 296), (387, 254), (397, 232), (410, 208),
    ])
    # Olive-gold frame ALWAYS has low blue (b < 88) and strong yellow warmth ((r - b) > 34);
    # chalky-ivory skull ALWAYS has high blue (b > 110) and neutral warmth ((r - b) < 42)!
    is_gold_near_head = (xx < 436.0) & (b < 88.0) & (((r - b) > 26.0) & ((g - b) > 16.0) | ((lum < 120.0) & (yy < 220.0)))
    is_blue_canvas = ((b - r) > 5.0) & (lum < 122.0)
    is_teal_collar = ((b - r) > 2.0) & (g > r + 2.0) & (yy > 305.0)
    is_crimson_scarf = ((r - g) > 16.0) & (lum < 105.0) & (yy > 280.0)
    socket_protect = poly_mask(w, h, [(400, 255), (474, 255), (474, 304), (400, 304)])

    m_head_raw = alpha_ok & head_poly & ((~(is_gold_near_head | is_blue_canvas | is_teal_collar | is_crimson_scarf)) | socket_protect)
    m_head_u8 = cv2.morphologyEx(m_head_raw.astype(np.uint8) * 255, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3)))
    num_l, labels, stats, _ = cv2.connectedComponentsWithStats(m_head_u8)
    best = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    m_head = (labels == best) & (~poly_mask(w, h, [(492, 326), (528, 300), (534, 374), (488, 366)]))
    # Remove any isolated dark olive-gold speck hugging upper-left skull outline (b < 90 only — never touch ivory!)
    m_head &= ~((xx < 438.0) & (yy < 260.0) & (b < 92.0) & ((r - b) > 22.0))
    m_head &= ~((yy < 194.0) & (xx < 444.0))

    head_arr = np.zeros_like(src)
    head_arr[m_head] = src[m_head]

    # Pure glowing amber pinprick eyes (tightly clipped INSIDE dark eye sockets, ZERO upper eyelid skin slivers!)
    d_eye_L = np.hypot(xx - 408.5, yy - 270.0)
    d_eye_R = np.hypot(xx - 450.0, yy - 268.2)
    iris_cand = (((d_eye_L < 5.1) & (yy > 263.5)) | ((d_eye_R < 6.0) & (yy > 261.0))) & ((r > 122.0) | (lum > 88.0))
    iris_u8 = cv2.dilate(iris_cand.astype(np.uint8) * 255, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3)))
    # Clip dilation strictly inside the dark brown socket ellipses
    iris_u8 &= ((d_eye_L < 5.8) | (d_eye_R < 6.8)).astype(np.uint8) * 255
    eye_alpha = cv2.GaussianBlur(iris_u8.astype(np.float32) / 255.0, (3, 3), 0.65)
    eye_alpha = np.clip((eye_alpha - 0.14) / 0.78, 0.0, 1.0)
    eyes_emerged = np.zeros_like(src)
    m_eyes = eye_alpha > 0.02
    eyes_emerged[m_eyes, :3] = src[m_eyes, :3]
    eyes_emerged[m_eyes, 3] = np.clip(eye_alpha[m_eyes] * 255.0, 0, 255).astype(np.uint8)

    # Smooth deep-umber eye sockets on head_arr behind eyes_emerged (zero residual glowing halo!)
    sock_L = np.clip((6.6 - d_eye_L) / 2.0, 0.0, 1.0) * (yy > 262.0).astype(np.float32)
    sock_R = np.clip((7.8 - d_eye_R) / 2.2, 0.0, 1.0) * (yy > 260.0).astype(np.float32)
    sock_w = np.maximum(sock_L, sock_R)
    sock_col = np.array([70.0, 44.0, 36.0], dtype=np.float32)
    head_arr[..., :3] = np.clip(
        head_arr[..., :3].astype(np.float32) * (1.0 - sock_w[..., None]) + sock_col * sock_w[..., None], 0, 255
    ).astype(np.uint8)

    # Smooth taupe shadowed neck extension BEHIND head_arr (strictly masked to fit behind collar width!)
    neck_ext = paint_tapered_stroke(
        w, h, p0=(468.0, 330.0), p1=(478.0, 382.0), r0=21.0, r1=21.0,
        base_rgb=(96, 84, 74), hi_rgb=(128, 114, 98), lo_rgb=(60, 50, 44), seed=11,
    )
    # Keep neck_ext strictly tucked behind torso/collar footprint so rest MAE stays zero outside jaw!
    neck_clip = poly_mask(w, h, [(444, 326), (495, 326), (506, 386), (452, 386)])
    neck_ext[~neck_clip] = 0
    head_arr_clean = head_arr.copy()
    head_arr = fill_behind_only(head_arr, neck_ext)

    # ------------------------------------------------------------------
    # 2. Palette Knife (`palette_knife`) & Clean Whip Arm (`arm_knife`)
    # ------------------------------------------------------------------
    m_knife_blade = alpha_ok & poly_mask(w, h, [
        (68, 795), (150, 690), (206, 650), (226, 672), (218, 725), (140, 825), (68, 825),
    ])
    handle_roi = poly_mask(w, h, [
        (206, 650), (284, 598), (308, 616), (226, 682),
    ])
    is_wood_handle = handle_roi & alpha_ok & ((r - b) > 24.0) & (b < 58.0) & (lum < 128.0)
    m_palette_knife = m_knife_blade | is_wood_handle

    palette_knife = np.zeros_like(src)
    palette_knife[m_palette_knife] = src[m_palette_knife]
    wood_bar = paint_tapered_stroke(
        w, h, p0=(214.0, 670.0), p1=(292.0, 616.0), r0=10.0, r1=10.5,
        base_rgb=(82, 54, 34), hi_rgb=(122, 84, 48), lo_rgb=(46, 28, 18), seed=23,
    )
    palette_knife = fill_behind_only(palette_knife, wood_bar)

    # Tight sleeve polygon following exact arm_knife silhouette across left frame rail (zero gold strip!)
    arm_k_poly = poly_mask(w, h, [
        (456, 392), (470, 446), (446, 514), (424, 558), (384, 588),
        (324, 626), (305, 674), (274, 706), (224, 706), (192, 678),
        (196, 614), (264, 548), (332, 512), (386, 480), (414, 424), (424, 392),
    ])
    # Reject ALL olive-gold frame pixels (slate sleeve has b >= r - 8; crimson cuff has r > g + 10)
    in_left_frame_band = poly_mask(w, h, [(332, 380), (426, 380), (412, 680), (328, 680)])
    is_left_gold = in_left_frame_band & ((r - b) > 16.0) & ((g - b) > 12.0) & ((r - g) < 38.0)
    is_canvas_near_arm = (
        poly_mask(w, h, [(396, 545), (465, 510), (465, 650), (396, 650)])
        & (b > 72.0) & ((b - g) > 4.0) & (r < 105.0)
    )
    m_arm_knife_raw = alpha_ok & arm_k_poly & (~m_head) & (~m_palette_knife) & (~is_left_gold) & (~is_canvas_near_arm)
    ak_u8 = cv2.morphologyEx(m_arm_knife_raw.astype(np.uint8) * 255, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3)))
    num_l, labels, stats, _ = cv2.connectedComponentsWithStats(ak_u8)
    best_ak = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    m_arm_knife = labels == best_ak

    arm_knife = np.zeros_like(src)
    arm_knife[m_arm_knife] = src[m_arm_knife]
    sh_k_ext = paint_tapered_stroke(
        w, h, p0=(436.0, 424.0), p1=(466.0, 412.0), r0=24.0, r1=22.0,
        base_rgb=(88, 108, 114), hi_rgb=(118, 138, 144), lo_rgb=(54, 68, 74), seed=31,
    )
    arm_knife = fill_behind_only(arm_knife, sh_k_ext)

    # ------------------------------------------------------------------
    # 3. Frame-Gripping Arm (`arm_grip`)
    # ------------------------------------------------------------------
    arm_g_poly = poly_mask(w, h, [
        (618, 314), (694, 318), (784, 344), (806, 400), (824, 468),
        (882, 502), (904, 536), (894, 590), (826, 588), (782, 584),
        (766, 530), (762, 474), (728, 418), (674, 402), (628, 400),
    ])
    in_right_frame = poly_mask(w, h, [(790, 340), (915, 340), (905, 620), (776, 620)])
    # Olive-gold right frame has strong yellow bias (r-b > 28, g-b > 18) AND low blue (b < 92);
    # pale/shaded gaunt skeletal fingers have neutral warmth (r-b < 28) & higher blue!
    is_right_gold = in_right_frame & ((r - b) > 26.0) & ((g - b) > 17.0) & ((r - g) < 38.0) & (b < 92.0)
    is_canvas_arm_g = (~in_right_frame) & (r < 105.0) & (g < 105.0) & (b > 72.0) & ((b - g) > 3.0)
    m_arm_grip_raw = alpha_ok & arm_g_poly & (~is_right_gold) & (~is_canvas_arm_g)
    # Close tiny gaps strictly inside fingers/sleeve
    ag_u8 = cv2.morphologyEx(m_arm_grip_raw.astype(np.uint8) * 255, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3)))
    num_l, labels, stats, _ = cv2.connectedComponentsWithStats(ag_u8)
    best_ag = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    m_arm_grip = labels == best_ag

    arm_grip = np.zeros_like(src)
    arm_grip[m_arm_grip] = src[m_arm_grip]
    # Tight feathered shoulder extension tucked under right shoulder seam (avoids visible grey ball on chest!)
    sh_g_ext = paint_tapered_stroke(
        w, h, p0=(646.0, 360.0), p1=(622.0, 364.0), r0=24.0, r1=18.0,
        base_rgb=(74, 92, 98), hi_rgb=(104, 124, 130), lo_rgb=(48, 56, 62), seed=37,
    )
    fade_l = np.clip((xx - 608.0) / 28.0, 0.0, 1.0)
    sh_g_ext[..., 3] = np.clip(sh_g_ext[..., 3].astype(np.float32) * fade_l, 0, 255).astype(np.uint8)
    arm_grip = fill_behind_only(arm_grip, sh_g_ext)

    # ------------------------------------------------------------------
    # 4. Separated Individual Paint Droplets (`drip_left`, `drip_mid`, `drip_right_top`, `drip_right`)
    #    & Clean Coat Ribbons (`coat_drips`)
    # ------------------------------------------------------------------
    y_bot_edge = 818.0 + (xx - 335.0) * (98.0 / 508.0)
    m_below_frame = alpha_ok & (yy > y_bot_edge + 3.8) & (xx > 480.0) & (xx < 765.0)
    m_drops_raw = m_below_frame & (
        ((yy > 905.0) & (xx < 695.0))
        | ((xx >= 700.0) & (yy > y_bot_edge + 4.5))
    )
    # Remove any 1px border fragments; keep only actual teardrop paint blobs (area >= 45)
    num_l, labels, stats, centroids = cv2.connectedComponentsWithStats(m_drops_raw.astype(np.uint8) * 255)
    m_detached_drops = np.zeros((h, w), dtype=bool)
    drip_left_arr = np.zeros_like(src)
    drip_mid_arr = np.zeros_like(src)
    drip_rtop_arr = np.zeros_like(src)
    drip_rdrop_arr = np.zeros_like(src)
    for i in range(1, num_l):
        if stats[i, cv2.CC_STAT_AREA] >= 45:
            cm = labels == i
            m_detached_drops |= cm
            cx_d, cy_d = centroids[i]
            if cx_d < 590.0:
                drip_left_arr[cm] = src[cm]
            elif cx_d < 695.0:
                drip_mid_arr[cm] = src[cm]
            elif cy_d < 930.0:
                drip_rtop_arr[cm] = src[cm]
            else:
                drip_rdrop_arr[cm] = src[cm]

    in_bot_frame = poly_mask(w, h, BOT_RAIL_QUAD.tolist())
    # Reject ALL olive-gold bottom rail highlights & shadows (no B < 88 cap! Slate tendrils have B >= R-6; plum tendrils have R-G > 4 & G <= B)
    is_bot_gold = in_bot_frame & ((r - b) > 12.0) & ((g - b) > 9.0) & ((r - g) < 42.0)
    in_inner = poly_mask(w, h, INNER_QUAD.tolist())
    coat_drips_roi = poly_mask(w, h, [
        (536, 622), (762, 622), (768, 764), (748, 868), (702, 862),
        (686, 906), (632, 906), (620, 815), (562, 825), (556, 898),
        (510, 898), (506, 804), (434, 772), (484, 718),
    ])
    is_lower_canvas = (
        in_inner & (yy > 620.0)
        & (b > g + 7.0) & (b > r + 2.0) & (r > 62.0) & (r < 112.0) & (g > 55.0) & (g < 102.0)
    )
    m_coat_drips_raw = alpha_ok & coat_drips_roi & (~is_bot_gold) & (~is_lower_canvas) & (~m_detached_drops)
    # Remove any 1-2px horizontal gold rim whiskers via light open along bottom rail only
    m_on_rail = m_coat_drips_raw & in_bot_frame
    m_on_rail_clean = cv2.morphologyEx(m_on_rail.astype(np.uint8) * 255, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)) > 0
    m_coat_drips_raw = (m_coat_drips_raw & (~in_bot_frame)) | m_on_rail_clean
    cd_u8 = cv2.morphologyEx(m_coat_drips_raw.astype(np.uint8) * 255, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3)))
    num_l, labels, stats, _ = cv2.connectedComponentsWithStats(cd_u8)
    m_coat_drips = np.zeros((h, w), dtype=bool)
    for i in range(1, num_l):
        if stats[i, cv2.CC_STAT_AREA] >= 120:
            m_coat_drips |= (labels == i)

    # ------------------------------------------------------------------
    # 5. Upper & Mid Aristocrat Torso (`torso_emerged`)
    # ------------------------------------------------------------------
    torso_roi = poly_mask(w, h, [
        (414, 342), (496, 260), (546, 286), (634, 304), (666, 378),
        (682, 464), (734, 526), (768, 608), (766, 690), (528, 690),
        (536, 560), (486, 488), (452, 424), (414, 382),
    ])
    is_upper_canvas = (
        in_inner
        & (b > g + 6.0) & (b > r + 3.0) & (r < 108.0) & (g < 106.0) & (lum > 66.0)
    )
    m_torso_raw = alpha_ok & torso_roi & (~m_head) & (~m_arm_knife) & (~m_arm_grip) & (~is_upper_canvas)
    to_u8 = cv2.morphologyEx(m_torso_raw.astype(np.uint8) * 255, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5)))
    num_l, labels, stats, _ = cv2.connectedComponentsWithStats(to_u8)
    best_to = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    m_torso = labels == best_to

    # Also drop any stray 2px gold border sliver touching left collar tip at x < 424
    m_torso &= ~((xx < 424.0) & ((r - b) > 18.0) & ((g - b) > 14.0))

    m_torso_full = (m_torso | (m_coat_drips & (yy < 676.0))) & (~m_head) & (~m_arm_knife) & (~m_arm_grip)
    torso_clean = np.zeros_like(src)
    torso_clean[m_torso_full] = src[m_torso_full]

    # Add hidden articulation backing ONLY inside the occluded shoulder/neck footprints so rest MAE stays ~0!
    torso_arr = torso_clean.copy()
    collar_bed = paint_tapered_stroke(
        w, h, p0=(462.0, 326.0), p1=(492.0, 366.0), r0=22.0, r1=26.0,
        base_rgb=(74, 36, 44), hi_rgb=(104, 48, 56), lo_rgb=(44, 20, 26), seed=45,
    )
    collar_bed[~(m_head | m_torso_full)] = 0
    sock_l = paint_tapered_stroke(
        w, h, p0=(438.0, 412.0), p1=(464.0, 430.0), r0=22.0, r1=24.0,
        base_rgb=(74, 92, 98), hi_rgb=(102, 120, 126), lo_rgb=(46, 58, 64), seed=51,
    )
    sock_l[~(m_arm_knife | m_torso_full)] = 0
    sock_r = paint_tapered_stroke(
        w, h, p0=(622.0, 356.0), p1=(658.0, 368.0), r0=26.0, r1=24.0,
        base_rgb=(74, 92, 98), hi_rgb=(102, 120, 126), lo_rgb=(46, 58, 64), seed=53,
    )
    sock_r[~(m_arm_grip | m_torso_full)] = 0
    torso_arr = fill_behind_only(torso_arr, collar_bed)
    torso_arr = fill_behind_only(torso_arr, sock_l)
    torso_arr = fill_behind_only(torso_arr, sock_r)

    # Independent fluttering crimson jabot / cravat ruffle (`cravat_ruff`)!
    # Tight polygon over the ruffled crimson scarf hanging down the aristocrat's chest.
    cravat_roi = poly_mask(w, h, [
        (466, 352), (512, 352), (540, 392), (576, 456), (582, 488),
        (542, 502), (492, 498), (468, 476), (470, 424), (472, 384),
    ])
    # Distinguish crimson lace ruffle (warm r > g + 8 or dark burgundy shadow inside folds) from teal-slate coat!
    is_teal_coat = (g >= r - 2.0) & (b >= r - 2.0) & (lum > 62.0)
    is_cravat_px = m_torso_full & cravat_roi & (~is_teal_coat) & (
        ((r - g) > 8.0) | ((r > g + 2.0) & (lum < 78.0))
    )
    cr_u8 = cv2.morphologyEx(
        is_cravat_px.astype(np.uint8) * 255,
        cv2.MORPH_CLOSE,
        cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5)),
    )
    num_c, lab_c, st_c, _ = cv2.connectedComponentsWithStats(cr_u8)
    best_c = 1 + int(np.argmax(st_c[1:, cv2.CC_STAT_AREA]))
    cr_comp = ((lab_c == best_c).astype(np.uint8)) * 255
    # Fill tiny interior fold pinholes inside the crimson jabot silhouette!
    cnts, _ = cv2.findContours(cr_comp, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    cr_filled = np.zeros_like(cr_comp)
    cv2.drawContours(cr_filled, cnts, -1, 255, thickness=-1)
    m_cravat = (cr_filled > 127) & m_torso_full
    # Soft 1px feather along cravat top/side seam where tucked into upturned teal collar
    cravat_ruff = np.zeros_like(src)
    cravat_ruff[m_cravat] = src[m_cravat]
    cr_top_fade = np.clip((yy - 354.0) / 14.0, 0.0, 1.0)
    cravat_ruff[..., 3] = np.clip(cravat_ruff[..., 3].astype(np.float32) * cr_top_fade, 0, 255).astype(np.uint8)

    # Dark coat-front shadow painted cleanly behind the fluttering lower jabot on `torso_arr`
    # (ONLY inside pixels covered by opaque cravat_ruff so Rest MAE stays near 0!)
    m_cravat_lower = m_cravat & (yy >= 384.0)
    torso_rgb_f = torso_arr[..., :3].astype(np.float32)
    # Inpaint occluded coat-front under lower jabot using deep shadowed teal-slate gouache tone
    bg_coat = np.array([56.0, 68.0, 74.0], dtype=np.float32)
    rng_cr = np.random.default_rng(61)
    cr_grain = cv2.GaussianBlur(rng_cr.normal(0.0, 3.2, (h, w)).astype(np.float32), (3, 3), 0.7)
    eroded_cr = cv2.erode(m_cravat_lower.astype(np.uint8) * 255, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5))) > 0
    rep_cr = cv2.GaussianBlur(eroded_cr.astype(np.float32), (5, 5), 1.2)[..., None]
    # Keep top collar knot & outer 2px edge identical to hero pixels for crisp zero-halo rest match
    torso_rgb_f = torso_rgb_f * (1.0 - rep_cr * 0.92) + (bg_coat + cr_grain[..., None]) * (rep_cr * 0.92)
    torso_arr[..., :3] = np.clip(torso_rgb_f, 0.0, 255.0).astype(np.uint8)

    m_cd_final = m_coat_drips & (yy >= 638.0)
    coat_drips = np.zeros_like(src)
    coat_drips[m_cd_final] = src[m_cd_final]
    top_fade = np.clip((yy - 638.0) / 18.0, 0.0, 1.0)
    coat_drips[..., 3] = np.clip(coat_drips[..., 3].astype(np.float32) * top_fade, 0, 255).astype(np.uint8)

    # ------------------------------------------------------------------
    # 6. Pristine Ornate Frame + Clean Reconstructed Canvas (`frame_canvas_bg`)
    #    & Front Gilded Rim Ring (`frame_rim_front`)
    # ------------------------------------------------------------------
    m_aristocrat_all = m_head | m_torso_full | m_coat_drips | m_arm_knife | m_arm_grip | m_palette_knife | m_detached_drops
    m_outer_frame = alpha_ok & poly_mask(w, h, OUTER_FRAME_POLY)
    frame_bg = np.zeros_like(src)
    frame_bg[m_outer_frame] = src[m_outer_frame]

    # Tight occluder masks on rails (strictly occluded area + inter-finger shadow gaps on right rail!)
    occ_left = m_head | m_arm_knife
    occ_right = m_arm_grip | poly_mask(w, h, [(792, 492), (898, 498), (894, 586), (788, 584)])
    occ_bot = m_coat_drips | m_detached_drops

    left_patch, left_w = restore_rail_strip(frame_bg, occ_left, LEFT_RAIL_QUAD, uv_w=96, uv_h=720, axis='vertical', seed=101)
    right_patch, right_w = restore_rail_strip(frame_bg, occ_right, RIGHT_RAIL_QUAD, uv_w=160, uv_h=860, axis='vertical', seed=102)
    bot_patch, bot_w = restore_rail_strip(frame_bg, occ_bot, BOT_RAIL_QUAD, uv_w=560, uv_h=128, axis='horizontal', seed=103)

    # Use clean outer frame polygon alpha so reconstructed rail right-edge matches crisp straight molding!
    outer_m_f = poly_mask(w, h, OUTER_FRAME_POLY).astype(np.float32)
    for patch, bw in [(left_patch, left_w), (right_patch, right_w), (bot_patch, bot_w)]:
        w_eff = (bw * outer_m_f * (patch[..., 3].astype(np.float32) / 255.0))[..., None]
        frame_bg[..., :3] = np.clip(
            frame_bg[..., :3].astype(np.float32) * (1.0 - w_eff) + patch[..., :3].astype(np.float32) * w_eff,
            0, 255,
        ).astype(np.uint8)
        frame_bg[..., 3] = np.maximum(frame_bg[..., 3], np.clip(w_eff[..., 0] * 255.0, 0, 255).astype(np.uint8))

    canvas_uv, _, H_from_uv = synthesize_clean_canvas_uv(src, m_aristocrat_all)
    canvas_full = cv2.warpPerspective(canvas_uv, H_from_uv, (w, h), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)
    inner_soft = cv2.GaussianBlur(poly_mask(w, h, INNER_QUAD.tolist()).astype(np.float32), (3, 3), 0.7)[..., None]
    frame_bg[..., :3] = np.clip(
        frame_bg[..., :3].astype(np.float32) * (1.0 - inner_soft) + canvas_full.astype(np.float32) * inner_soft,
        0, 255,
    ).astype(np.uint8)
    frame_bg[..., 3] = np.maximum(frame_bg[..., 3], np.clip(inner_soft[..., 0] * 255.0, 0, 255).astype(np.uint8))

    frame_rim_front = frame_bg.copy()
    inner_hole = cv2.erode(poly_mask(w, h, INNER_QUAD.tolist()).astype(np.uint8) * 255, np.ones((3, 3), np.uint8))
    hole_soft = cv2.GaussianBlur(inner_hole.astype(np.float32) / 255.0, (3, 3), 0.7)
    frame_rim_front[..., 3] = np.clip(frame_rim_front[..., 3].astype(np.float32) * (1.0 - hole_soft), 0, 255).astype(np.uint8)

    # ------------------------------------------------------------------
    # 7. Flat 2D Oil-Painted Portrait (`canvas_painted_flat`) & Flat Darting Eyes (`eyes_flat`)
    # ------------------------------------------------------------------
    canvas_painted_flat, eyes_flat = build_flat_canvas_portrait(
        canvas_uv, head_arr_clean, eyes_emerged, torso_clean, src, H_from_uv, (w, h)
    )

    # ------------------------------------------------------------------
    # 8. Portal Veil (`paint_ripple_veil`), Impasto Slash (`paint_slash_vfx`), & Floor Shadow (`ground_shadow`)
    # ------------------------------------------------------------------
    paint_ripple_veil = make_paint_ripple_veil(H_from_uv, w, h)
    paint_slash_vfx = make_paint_slash_vfx(w, h, center=(230, 560))

    sh_w, sh_h = 600, 96
    sh_im = Image.new('RGBA', (sh_w, sh_h), (0, 0, 0, 0))
    ImageDraw.Draw(sh_im).ellipse((54, 24, sh_w - 54, sh_h - 24), fill=(22, 18, 24, 138))
    sh_im = sh_im.filter(ImageFilter.GaussianBlur(radius=18))
    ground_shadow = np.array(sh_im)

    # ------------------------------------------------------------------
    # 9. Save all 19 parts + meta.json
    # ------------------------------------------------------------------
    meta: dict[str, dict[str, int]] = {}
    ordered_parts = [
        ('frame_canvas_bg', frame_bg),
        ('canvas_painted_flat', canvas_painted_flat),
        ('eyes_flat', eyes_flat),
        ('paint_ripple_veil', paint_ripple_veil),
        ('frame_rim_front', frame_rim_front),
        ('drip_left', drip_left_arr),
        ('drip_mid', drip_mid_arr),
        ('drip_right_top', drip_rtop_arr),
        ('drip_right', drip_rdrop_arr),
        ('torso_emerged', torso_arr),
        ('cravat_ruff', cravat_ruff),
        ('coat_drips', coat_drips),
        ('arm_grip', arm_grip),
        ('head_emerged', head_arr),
        ('eyes_emerged', eyes_emerged),
        ('palette_knife', palette_knife),
        ('arm_knife', arm_knife),
        ('paint_slash_vfx', paint_slash_vfx),
    ]
    save_part('ground_shadow', ground_shadow, meta, pad=4, origin_xy=(512 - sh_w // 2, 1020 - sh_h // 2))
    for pname, arr in ordered_parts:
        save_part(pname, arr, meta)

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Extracted {len(meta)} unframed_portrait parts -> {PARTS}')

    ey_f_ys, ey_f_xs = np.where(eyes_flat[..., 3] > 80)
    ey_e_ys, ey_e_xs = np.where(eyes_emerged[..., 3] > 80)
    print(f'eyes_emerged center = ({ey_e_xs.mean():.1f}, {ey_e_ys.mean():.1f})')
    print(f'eyes_flat    center = ({ey_f_xs.mean():.1f}, {ey_f_ys.mean():.1f})')

    # ------------------------------------------------------------------
    # 10. Verify Rest Reconstruction Fidelity (MAE <= 2.2) & Render Audit Sheet (`out/parts_sheet.png`)
    # ------------------------------------------------------------------
    part_map = dict(ordered_parts)

    def compose(names: list[str]) -> np.ndarray:
        c = np.zeros((h, w, 4), dtype=np.uint8)
        for n in names:
            c = alpha_over(c, part_map[n])
        return c

    recon_emerged = compose([
        'frame_canvas_bg', 'frame_rim_front',
        'drip_left', 'drip_mid', 'drip_right_top', 'drip_right',
        'torso_emerged', 'cravat_ruff', 'coat_drips', 'arm_grip',
        'head_emerged', 'eyes_emerged', 'palette_knife', 'arm_knife',
    ])
    veil_16 = paint_ripple_veil.copy()
    veil_16[..., 3] = np.clip(veil_16[..., 3].astype(np.float32) * 0.16, 0, 255).astype(np.uint8)
    recon_framed_veil = compose(['frame_canvas_bg', 'canvas_painted_flat', 'eyes_flat'])
    recon_framed_veil = alpha_over(recon_framed_veil, veil_16)
    recon_framed_veil = alpha_over(recon_framed_veil, frame_rim_front)

    rf = recon_emerged.astype(np.float32)
    sf = src.astype(np.float32)
    fg = sf[..., 3] > 200
    mae = float(np.mean(np.abs(rf[fg, :3] - sf[fg, :3])))
    alpha_mae = float(np.mean(np.abs(rf[..., 3] - sf[..., 3])))
    print(f'Rest reconstruction foreground RGB MAE vs hero = {mae:.3f}, full-canvas alpha MAE = {alpha_mae:.3f}')

    TW, TH = 340, 320
    all_part_names = ['ground_shadow'] + [p for p, _ in ordered_parts]
    n_rows = 1 + math.ceil(len(all_part_names) / 5)
    sheet = Image.new('RGB', (TW * 5, TH * n_rows), (24, 28, 36))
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

    box = (60, 40, 945, 995)
    paste_fit(Image.fromarray(src, 'RGBA').crop(box), 0, 0, 'SOURCE HERO (Locked)')
    paste_fit(Image.fromarray(recon_emerged, 'RGBA').crop(box), 1, 0, f'RECON EMERGED (MAE {mae:.2f})')
    paste_fit(Image.fromarray(frame_bg, 'RGBA').crop(box), 2, 0, 'EMPTY FRAME+CANVAS (0 Ghost)')
    paste_fit(Image.fromarray(recon_framed_veil, 'RGBA').crop(box), 3, 0, 'IDLE_FRAMED (Behind Rim!)')

    diff = np.zeros((h, w, 4), dtype=np.uint8)
    dval = np.clip(np.mean(np.abs(rf[..., :3] - sf[..., :3]), axis=2) * 6.0, 0, 255)
    da_val = np.clip(np.abs(rf[..., 3] - sf[..., 3]) * 4.0, 0, 255)
    diff[..., 0] = np.clip(dval + da_val, 0, 255).astype(np.uint8)
    diff[..., 1] = np.clip(dval * 0.5, 0, 255).astype(np.uint8)
    diff[..., 2] = np.clip(da_val, 0, 255).astype(np.uint8)
    diff[..., 3] = 255
    paste_fit(Image.fromarray(diff, 'RGBA').crop(box), 4, 0, 'DIFF x6 (Red=RGB, Blue=Alpha)')

    for idx, pname in enumerate(all_part_names):
        r_i = 1 + idx // 5
        c_i = idx % 5
        pim = Image.open(PARTS / f'{pname}.png').convert('RGBA')
        info = meta[pname]
        paste_fit(pim, c_i, r_i, f'{pname} ({info["w"]}x{info["h"]})')

    out_sheet = OUT / 'parts_sheet.png'
    sheet.save(out_sheet)
    print(f'Saved parts audit sheet -> {out_sheet}')
    assert mae <= 2.2, f'Rest reconstruction MAE {mae:.3f} exceeds 2.2!'


if __name__ == '__main__':
    main()
