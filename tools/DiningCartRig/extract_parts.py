"""Extract pixel-clean articulated parts + painted under-layers + Mega Crit matte VFX for ThingsDiningCart (特快餐车).

Surgical part separation & zero-seam backing repairs (all coordinates measured on 1024x1024 dining_cart_rgba.png):
- 4 Spoked Brass Wheels (`wheel_bl`, `wheel_br`, `wheel_fl`, `wheel_fr`) split cleanly from stationary 3D back iron
  tire crescents (`wheel_*_tire`) and dark iron axle rods/forks (`axles`):
  - `wheel_fl` & `wheel_fr`: 100% clean spoke gaps (vertical mounting forks & horizontal axle stubs moved strictly
    onto `axles` behind the front wheels; upper-left occluded spoke quadrant repaired seamlessly via 180-deg reflection
    of each wheel's own pristine lower-right quadrant!).
  - `wheel_bl` & `wheel_br`: 100% complete 360-deg spoked brass wheels using brightness-matched pristine front-wheel
    geometry beneath the clean visible lower-half pixels of each rear wheel (ZERO wood streaks, ZERO fork ghosts!).
- `chassis`: explicitly clipped to clean cart silhouette + arched right brass push-handle, with solid painted riveted
  burgundy iron behind `cloth_drape`, continuous warm mahogany tabletop + flat linen runner behind `chafing_base`,
  `soup_pot`, and `carafe`, and continuous arched brass push-handle behind `carafe`.
- `carafe` + `carafe_rail_front`: thin front brass guardrail split in front of `carafe` with clean ruby wine glass
  painted behind the wire bar and zero cream tabletop spillover!
- `chafing_base`: gleaming hand-painted hammered-silver oval platter interior painted inside the silver rim beneath
  `cloche_front` so lifting the cloche reveals a solid gleaming serving dish!
- `soup_pot`: cleanly trimmed pot + ladle with solid silver left pot wall completed behind `cloche_front`'s right rim!
- Authentic Mega Crit painterly VFX (`steam_puff`, `shatter_sparks`) + warm amber `dial_glow` + soft `ground_shadow`.
"""
from __future__ import annotations

import json
import math
from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
PARTS = HERE / 'parts'
PARTS.mkdir(parents=True, exist_ok=True)

SRC = HERE / 'scratch' / 'dining_cart_rgba.png'
PREVIEW_OUT = HERE / 'scratch' / 'dining_cart_parts_preview.png'
PREVIEW_OUT.parent.mkdir(parents=True, exist_ok=True)

# Exact measured 3/4 elliptical hub centers & front-face radii (cx, cy, rx, ry)
WHEEL_SPECS = {
    'wheel_bl': (160.0, 814.0, 80.0, 100.0),
    'wheel_br': (614.0, 782.0, 75.0, 94.0),
    'wheel_fl': (428.0, 875.0, 86.0, 102.0),
    'wheel_fr': (880.0, 840.0, 83.0, 98.0),
}


def poly_mask(shape: tuple[int, int], pts: list[tuple[float, float]]) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    cv2.fillPoly(m, [np.array(pts, dtype=np.int32)], 255)
    return m


def ellipse_mask(shape: tuple[int, int], cx: float, cy: float, rx: float, ry: float) -> np.ndarray:
    H, W = shape
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    d = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
    return (d <= 1.0).astype(np.uint8) * 255


def feather_cut(src_rgba: np.ndarray, mask_u8: np.ndarray, feather_px: float = 0.85) -> np.ndarray:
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
    print(f'  part {name:18s}: box=({x0:4d},{y0:4d}) size={x1-x0:4d}x{y1-y0:4d}')


def rotate_180_around(rgba: np.ndarray, cx: float, cy: float) -> np.ndarray:
    H, W = rgba.shape[:2]
    M = np.array([[-1.0, 0.0, 2.0 * cx], [0.0, -1.0, 2.0 * cy]], dtype=np.float32)
    return cv2.warpAffine(rgba, M, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))


def warp_wheel_to(src_rgba: np.ndarray, src_spec: tuple[float, float, float, float], dst_spec: tuple[float, float, float, float], darken: float = 0.84) -> np.ndarray:
    """Affine-map a pristine 360-deg wheel from `src_spec=(cx,cy,rx,ry)` to `dst_spec` with shadowed brass tone matching."""
    H, W = src_rgba.shape[:2]
    scx, scy, srx, sry = src_spec
    dcx, dcy, drx, dry = dst_spec
    sx = drx / srx
    sy = dry / sry
    M = np.array([
        [sx, 0.0, dcx - sx * scx],
        [0.0, sy, dcy - sy * scy],
    ], dtype=np.float32)
    warped = cv2.warpAffine(src_rgba, M, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    out = warped.astype(np.float32)
    out[..., 0] = np.clip(out[..., 0] * darken, 0, 255)
    out[..., 1] = np.clip(out[..., 1] * darken, 0, 255)
    out[..., 2] = np.clip(out[..., 2] * (darken * 0.96), 0, 255)
    return out.astype(np.uint8)


def extract_front_wheel_clean(
    src: np.ndarray,
    name: str,
    fork_gap_poly: list[tuple[float, float]],
    axle_notch_poly: list[tuple[float, float]],
    tire_shift_x: float = -15.0,
) -> tuple[np.ndarray, np.ndarray]:
    """Extract a 100% clean front wheel (`wheel_fl` or `wheel_fr`) split into:
    1. `wheel_tire`: smooth uninterrupted 3D dark iron back tread crescent (zero axle notch!).
    2. `wheel_face`: 100% pure spinning brass rim + 6 spokes + hub with ZERO gray mounting fork in spoke gaps!
    """
    H, W = src.shape[:2]
    cx, cy, rx, ry = WHEEL_SPECS[name]

    m_face_ell = ellipse_mask((H, W), cx, cy, rx + 2.5, ry + 2.5)
    # 1. Start with raw front face ellipse from source
    raw_face = feather_cut(src, m_face_ell, 0.7)
    # 2. Repair ONLY the occluded upper-left inner region (fork behind upper-left spoke gaps & axle behind left spoke gap)
    #    using exact 180-deg reflection of this SAME wheel's pristine lower-right quadrant!
    face_180 = rotate_180_around(raw_face, cx, cy)

    m_fork_patch = poly_mask((H, W), fork_gap_poly)
    # Restrict replacement strictly inside the inner spoke cavity (keep the pristine outer brass rim untouched!)
    m_inner_spokes = ellipse_mask((H, W), cx, cy, rx * 0.85, ry * 0.85)
    m_hub_keep = ellipse_mask((H, W), cx, cy, rx * 0.23, ry * 0.23)
    m_replace = cv2.bitwise_and(cv2.bitwise_and(m_fork_patch, m_inner_spokes), cv2.bitwise_not(m_hub_keep))
    blend = cv2.GaussianBlur(m_replace.astype(np.float32) / 255.0, (0, 0), 1.6)[..., None]

    # Blend RGB & Alpha cleanly so transparent spoke gaps become 100% transparent & brass spokes stay crisp!
    face_clean = (raw_face.astype(np.float32) * (1.0 - blend) + face_180.astype(np.float32) * blend)
    face_clean = np.clip(face_clean, 0, 255).astype(np.uint8)
    face_clean = feather_cut(face_clean, m_face_ell, 0.7)

    # 3. Smooth uninterrupted 3D back iron tire crescent (`wheel_tire`)
    m_tire_ell = ellipse_mask((H, W), cx + tire_shift_x, cy + 1.0, rx * 0.99 + 2.0, ry * 0.99 + 2.0)
    m_tire_hole = ellipse_mask((H, W), cx + tire_shift_x * 0.25, cy, rx * 0.82, ry * 0.82)
    m_tire_ring = cv2.bitwise_and(m_tire_ell, cv2.bitwise_not(m_tire_hole))
    # Exclude the small notch where the horizontal axle enters from the left, and bridge it smoothly from the
    # clean iron tire arc right above/below the equator (shift +36px & -36px along the rim + smooth blend)!
    m_notch = poly_mask((H, W), axle_notch_poly)
    tire_raw = feather_cut(src, cv2.bitwise_and(m_tire_ring, cv2.bitwise_not(m_notch)), 0.7)
    # Rotate clean upper-left tire arc down by -28 deg around (cx + tire_shift_x, cy) to bridge the 16px axle notch!
    tcx, tcy = cx + tire_shift_x, cy + 1.0
    M_rot_m = cv2.getRotationMatrix2D((tcx, tcy), -28.0, 1.0)
    M_rot_p = cv2.getRotationMatrix2D((tcx, tcy), +28.0, 1.0)
    tire_fill1 = cv2.warpAffine(tire_raw, M_rot_m, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    tire_fill2 = cv2.warpAffine(tire_raw, M_rot_p, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    tcomp = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    tcomp.alpha_composite(Image.fromarray(tire_fill2, 'RGBA'))
    tcomp.alpha_composite(Image.fromarray(tire_fill1, 'RGBA'))
    tcomp.alpha_composite(Image.fromarray(tire_raw, 'RGBA'))
    tire_clean = feather_cut(np.array(tcomp, dtype=np.uint8), m_tire_ring, 0.7)
    return tire_clean, face_clean


def extract_rear_wheel_clean(
    src: np.ndarray,
    name: str,
    ref_tire: np.ndarray,
    ref_face: np.ndarray,
    ref_name: str,
    clean_lower_poly: list[tuple[float, float]],
    darken: float,
    tire_shift_x: float = -15.0,
) -> tuple[np.ndarray, np.ndarray]:
    """Build a 100% pristine 360-deg rear wheel (`wheel_bl` / `wheel_br`) by placing the brightness-matched
    clean front-wheel geometry behind the guaranteed-unoccluded lower-half pixels of the original rear wheel!"""
    H, W = src.shape[:2]
    cx, cy, rx, ry = WHEEL_SPECS[name]
    ref_spec = WHEEL_SPECS[ref_name]
    dst_spec = WHEEL_SPECS[name]

    base_face = warp_wheel_to(ref_face, ref_spec, dst_spec, darken=darken)
    base_tire = warp_wheel_to(ref_tire, ref_spec, dst_spec, darken=darken)

    # Composite ONLY the guaranteed-clean unoccluded lower pixels of the original rear wheel strictly on top
    m_clean = poly_mask((H, W), clean_lower_poly)
    m_face_ell = ellipse_mask((H, W), cx, cy, rx + 2.5, ry + 2.5)
    m_tire_ell = ellipse_mask((H, W), cx + tire_shift_x, cy + 1.0, rx * 0.99 + 2.0, ry * 0.99 + 2.0)
    m_tire_hole = ellipse_mask((H, W), cx + tire_shift_x * 0.25, cy, rx * 0.82, ry * 0.82)
    m_tire_ring = cv2.bitwise_and(m_tire_ell, cv2.bitwise_not(m_tire_hole))

    vis_face = feather_cut(src, cv2.bitwise_and(m_face_ell, m_clean), 1.4)
    vis_tire = feather_cut(src, cv2.bitwise_and(m_tire_ring, m_clean), 1.4)

    fcomp = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    fcomp.alpha_composite(Image.fromarray(base_face, 'RGBA'))
    fcomp.alpha_composite(Image.fromarray(vis_face, 'RGBA'))
    face_out = feather_cut(np.array(fcomp, dtype=np.uint8), m_face_ell, 0.7)

    tcomp = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    tcomp.alpha_composite(Image.fromarray(base_tire, 'RGBA'))
    tcomp.alpha_composite(Image.fromarray(vis_tire, 'RGBA'))
    tire_out = feather_cut(np.array(tcomp, dtype=np.uint8), m_tire_ring, 0.7)
    return tire_out, face_out


def paint_chafing_platter_well(W: int, H: int) -> Image.Image:
    """Paint a gleaming hand-painted Mega Crit hammered-silver oval platter top surface inside the silver chafing rim
    (`cx=373, cy=246, rx=154, ry=19.5`) so lifting `cloche_front` reveals a solid gleaming silver serving dish!"""
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy = 373.0, 246.5
    d_out = ((xx - cx) / 154.0) ** 2 + ((yy - cy) / 19.5) ** 2
    d_in = ((xx - cx) / 124.0) ** 2 + ((yy - (cy - 1.0)) / 14.0) ** 2

    edge_a = np.clip((1.0 - d_out) * 14.0, 0.0, 1.0)
    gx = (xx - cx) / 154.0
    gy = (yy - cy) / 19.5

    lit = np.clip(0.56 - 0.38 * gx - 0.20 * gy, 0.0, 1.0)
    spec = np.exp(-((gx + 0.34) / 0.25) ** 2) * 0.24
    warm_well = np.exp(-1.6 * d_in) * 0.26
    patina = np.exp(-(((xx - 420.0) / 34.0) ** 2 + ((yy - 246.0) / 8.0) ** 2)) * 0.20

    r = 122.0 + 78.0 * lit + 36.0 * spec + 26.0 * warm_well - 8.0 * patina
    g = 124.0 + 74.0 * lit + 34.0 * spec + 14.0 * warm_well - 24.0 * patina
    b = 116.0 + 66.0 * lit + 28.0 * spec - 16.0 * warm_well - 38.0 * patina

    well_groove = np.exp(-((d_in - 0.96) / 0.09) ** 2)
    in_well = np.clip((1.0 - d_in) * 8.0, 0.0, 1.0)
    r = r * (1.0 - 0.12 * in_well) * (1.0 - 0.32 * well_groove)
    g = g * (1.0 - 0.12 * in_well) * (1.0 - 0.32 * well_groove)
    b = b * (1.0 - 0.11 * in_well) * (1.0 - 0.30 * well_groove)

    back_rim = (d_out > 0.84) & (d_out <= 1.02) & (gy < 0.15)
    r = np.where(back_rim, r * 0.54, r)
    g = np.where(back_rim, g * 0.55, g)
    b = np.where(back_rim, b * 0.54, b)

    out = np.zeros((H, W, 4), dtype=np.float32)
    out[..., 0] = np.clip(r, 0, 255)
    out[..., 1] = np.clip(g, 0, 255)
    out[..., 2] = np.clip(b, 0, 255)
    out[..., 3] = np.where((d_out <= 1.0) | (edge_a > 0.01), edge_a * 255.0, 0.0)
    return Image.fromarray(out.astype(np.uint8), 'RGBA')


def make_ground_shadow() -> np.ndarray:
    """Soft dark elliptical contact shadow anchored under the 4 wheels (3/4 perspective tilt)."""
    H, W = 1024, 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy = 516.0, 938.0
    ang = math.radians(-2.8)
    ca, sa = math.cos(ang), math.sin(ang)
    lx = (xx - cx) * ca + (yy - cy) * sa
    ly = -(xx - cx) * sa + (yy - cy) * ca
    d2_main = (lx / 420.0) ** 2 + (ly / 48.0) ** 2
    a = np.where(d2_main < 1.9, np.exp(-1.9 * d2_main) * 124.0, 0.0)
    for wx, wy, wrx, wry, wt in [
        (158.0, 912.0, 86.0, 18.0, 68.0),
        (426.0, 974.0, 96.0, 20.0, 88.0),
        (614.0, 876.0, 80.0, 16.0, 56.0),
        (878.0, 936.0, 92.0, 19.0, 84.0),
    ]:
        dw = ((xx - wx) / wrx) ** 2 + ((yy - wy) / wry) ** 2
        a = np.maximum(a, np.where(dw < 1.8, np.exp(-2.1 * dw) * (105.0 + wt), 0.0))
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = 16
    out[..., 1] = 13
    out[..., 2] = 22
    out[..., 3] = np.clip(a, 0, 255).astype(np.uint8)
    return out


def make_dial_glow() -> np.ndarray:
    """Additive warm amber-gold glow mask centered directly over the circular front temperature gauge dial (211, 548)."""
    H, W = 1024, 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    d2 = ((xx - 211.0) / 36.0) ** 2 + ((yy - 548.0) / 42.0) ** 2
    g = np.where(d2 < 2.2, np.exp(-2.3 * d2), 0.0)
    core = np.where(d2 < 1.2, np.exp(-4.2 * d2), 0.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = np.clip(255.0 * (0.98 + 0.02 * core), 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(255.0 * (0.76 + 0.22 * core), 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(255.0 * (0.36 + 0.42 * core), 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(g * 245.0, 0, 255).astype(np.uint8)
    return out


def make_painted_steam_puff() -> np.ndarray:
    """Mega Crit painterly curling warm ivory-gold steam ribbons rising off the silver chafing platter & soup pot."""
    H, W = 1024, 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    acc = np.zeros((H, W), dtype=np.float32)
    core_acc = np.zeros((H, W), dtype=np.float32)

    ribbons = [
        (372.0, 242.0, 178.0, 24.0, 1.35, 0.20, 20.0, 34.0, 0.96),
        (316.0, 244.0, 152.0, 19.0, 1.25, 1.85, 15.0, 26.0, 0.80),
        (428.0, 242.0, 144.0, 20.0, 1.40, 3.55, 14.0, 25.0, 0.76),
        (578.0, 196.0, 118.0, 15.0, 1.30, 0.95, 11.0, 20.0, 0.56),
    ]
    for bx, by, h_len, amp, freq, ph, w0, w1, wt in ribbons:
        u = (by - yy) / h_len
        valid = (u >= 0.0) & (u <= 1.0)
        uc = np.clip(u, 0.0, 1.0)
        cx_line = bx + amp * np.sin(uc * math.pi * 2.0 * freq + ph) * (0.25 + 0.75 * uc) - 10.0 * (uc ** 1.35)
        s_env = np.maximum(np.sin(uc * math.pi), 0.0)
        half_w = (w0 + (w1 - w0) * (uc ** 0.82)) * (0.40 + 0.60 * (s_env ** 0.55))
        dist = np.abs(xx - cx_line)
        ribbon_core = np.where(valid, np.exp(-2.6 * (dist / np.maximum(half_w * 0.50, 1.0)) ** 2), 0.0)
        ribbon_soft = np.where(valid, np.exp(-1.45 * (dist / np.maximum(half_w, 1.0)) ** 2), 0.0)
        env = np.where(valid, (s_env ** 0.76) * (1.0 - 0.30 * uc), 0.0)
        acc = np.maximum(acc, wt * (ribbon_core * 0.78 + ribbon_soft * 0.45) * env)
        core_acc = np.maximum(core_acc, wt * ribbon_core * env)

    d_base = ((xx - 372.0) / 118.0) ** 2 + ((yy - 236.0) / 22.0) ** 2
    base_glow = np.where(d_base < 2.2, np.exp(-2.2 * d_base) * 0.60, 0.0)
    acc = np.clip(acc + base_glow * 0.75, 0.0, 1.0)
    core_acc = np.clip(core_acc + base_glow * 0.48, 0.0, 1.0)

    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = np.clip(255.0 * (0.97 + 0.03 * core_acc), 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(255.0 * (0.87 + 0.11 * core_acc), 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(255.0 * (0.64 + 0.28 * core_acc), 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(acc * 242.0, 0, 255).astype(np.uint8)
    return out


def make_painted_shatter_sparks() -> np.ndarray:
    """Authentic Mega Crit matte pressurized steam billow clouds + crisp flying brass/amber spark arcs for `die`!"""
    H, W = 1024, 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy = 480.0, 560.0

    # 1. Soft billowing pressurized steam puffs bursting outward from the collapsing frame (smooth, zero stripes!)
    steam = np.zeros((H, W), dtype=np.float32)
    puff_specs = [
        (480.0, 560.0, 94.0, 74.0, 0.48),
        (384.0, 512.0, 76.0, 56.0, 0.44),
        (566.0, 504.0, 72.0, 54.0, 0.42),
        (420.0, 446.0, 62.0, 52.0, 0.40),
        (536.0, 444.0, 58.0, 46.0, 0.38),
        (348.0, 584.0, 66.0, 44.0, 0.36),
        (604.0, 578.0, 64.0, 44.0, 0.34),
    ]
    for px, py, rx, ry, wt in puff_specs:
        d2 = ((xx - px) / rx) ** 2 + ((yy - py) / ry) ** 2
        steam = np.maximum(steam, np.where(d2 < 2.4, np.exp(-1.95 * d2) * wt, 0.0))

    # 2. Crisp elongated brass-gold spark streaks & snapping rivet trails flying cleanly outward!
    sparks = np.zeros((H, W), dtype=np.float32)
    streak_specs = [
        (-158.0, 146.0, 82.0, 7.5, 0.98),
        (-126.0, 174.0, 96.0, 8.5, 0.96),
        (-92.0,  166.0, 88.0, 7.2, 0.94),
        (-54.0,  178.0, 92.0, 8.2, 0.92),
        (-20.0,  156.0, 78.0, 7.0, 0.88),
        (14.0,   168.0, 80.0, 7.5, 0.86),
        (160.0,  152.0, 74.0, 6.8, 0.90),
        (-142.0, 224.0, 46.0, 4.8, 0.82),
        (-74.0,  228.0, 52.0, 5.2, 0.84),
        (-34.0,  222.0, 44.0, 4.6, 0.78),
        (178.0,  206.0, 56.0, 5.4, 0.84),
        (-108.0, 108.0, 58.0, 6.0, 0.88),
        (-42.0,  112.0, 56.0, 6.0, 0.86),
    ]
    for deg, dist, slen, sthick, wt in streak_specs:
        rad = math.radians(deg)
        ca, sa = math.cos(rad), math.sin(rad)
        scx = cx + dist * ca
        scy = cy + dist * sa
        lx = (xx - scx) * ca + (yy - scy) * sa
        ly = -(xx - scx) * sa + (yy - scy) * ca
        u = lx / (slen * 0.5)
        w_taper = np.clip(1.0 + 0.42 * u, 0.30, 1.40)
        d2 = (lx / (slen * 0.5)) ** 2 + (ly / (sthick * w_taper)) ** 2
        sparks = np.maximum(sparks, np.where(d2 < 2.2, np.exp(-2.8 * d2) * wt, 0.0))

    strength = np.clip(np.maximum(steam, sparks), 0.0, 1.0)
    core = np.clip(sparks ** 1.15, 0.0, 1.0)

    out = np.zeros((H, W, 4), dtype=np.uint8)
    # Warm ivory-gold steam body with blazing champagne-brass spark cores
    out[..., 0] = np.clip(255.0 * (0.95 + 0.05 * core), 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(255.0 * (0.82 + 0.16 * core), 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(255.0 * (0.56 + 0.34 * (core ** 1.4)), 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(strength * 246.0, 0, 255).astype(np.uint8)
    return out


def main() -> None:
    src = np.array(Image.open(SRC).convert('RGBA'))
    H, W = src.shape[:2]
    assert (H, W) == (1024, 1024), f'Expected 1024x1024, got {W}x{H}'
    meta: dict = {}
    parts_saved: dict[str, np.ndarray] = {}

    # ------------------------------------------------------------------ 1. Front Cloche Dome (`cloche_front`)
    m_cloche = poly_mask((H, W), [
        (232, 232), (242, 240), (274, 249), (324, 254), (373, 256), (424, 254),
        (474, 248), (506, 238), (514, 228), (504, 198), (476, 158), (434, 130),
        (398, 122), (400, 96), (344, 96), (346, 122), (308, 132), (264, 162),
        (238, 202),
    ])
    cloche_im = feather_cut(src, m_cloche, 0.75)
    save_cropped('cloche_front', cloche_im, meta)
    parts_saved['cloche_front'] = cloche_im

    # ------------------------------------------------------------------ 2. Chafing Dish Base & Gleaming Silver Platter (`chafing_base`)
    m_chaf_rim = poly_mask((H, W), [
        (208, 232), (236, 222), (236, 238), (274, 250), (324, 255), (373, 257),
        (424, 255), (474, 249), (510, 237), (510, 224), (538, 234), (538, 252),
        (506, 266), (518, 296), (528, 304), (522, 314), (492, 312), (484, 286),
        (456, 292), (384, 296), (376, 326), (340, 326), (340, 294), (272, 288),
        (254, 284), (248, 306), (218, 306), (220, 292), (236, 280), (236, 262),
        (208, 248),
    ])
    chaf_rim_raw = feather_cut(src, m_chaf_rim, 0.75)
    chaf_comp = paint_chafing_platter_well(W, H)
    chaf_comp.alpha_composite(Image.fromarray(chaf_rim_raw, 'RGBA'))
    chaf_im = np.array(chaf_comp, dtype=np.uint8)
    save_cropped('chafing_base', chaf_im, meta)
    parts_saved['chafing_base'] = chaf_im

    # ------------------------------------------------------------------ 3. Silver Soup Pot + Brass Ladle (`soup_pot`)
    # Tight clean silhouette around metal pot + ladle bowl (zero cream tablecloth spillover!)
    m_pot = poly_mask((H, W), [
        (494, 198), (506, 174), (560, 158), (566, 146), (602, 146), (606, 158),
        (652, 172), (664, 140), (684, 134), (690, 146), (674, 168), (660, 192),
        (678, 196), (676, 214), (656, 220), (654, 268), (622, 282), (612, 294),
        (590, 300), (564, 296), (552, 282), (512, 276), (504, 258),
    ])
    m_cloche_overlap = poly_mask((H, W), [
        (486, 196), (516, 222), (538, 232), (538, 254), (504, 268), (486, 268),
    ])
    m_pot_clean = cv2.bitwise_and(m_pot, cv2.bitwise_not(m_cloche_overlap))
    pot_raw = feather_cut(src, m_pot_clean, 0.8)
    pot_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    pd = ImageDraw.Draw(pot_bg)
    pd.polygon([(506, 196), (542, 194), (542, 276), (512, 272), (506, 240)], fill=(154, 158, 152, 255))
    pd.polygon([(506, 196), (522, 196), (524, 272), (512, 272), (506, 240)], fill=(122, 126, 122, 255))
    pd.line([(506, 200), (512, 272)], fill=(58, 60, 58, 255), width=3)
    pot_bg.alpha_composite(Image.fromarray(pot_raw, 'RGBA'))
    pot_im = np.array(pot_bg, dtype=np.uint8)
    save_cropped('soup_pot', pot_im, meta)
    parts_saved['soup_pot'] = pot_im

    # ------------------------------------------------------------------ 4. Ruby Wine Carafe (`carafe`) & Front Brass Rack Wire (`carafe_rail_front`)
    m_rail_front = poly_mask((H, W), [
        (638, 244), (656, 246), (696, 258), (746, 258), (836, 246), (854, 246),
        (856, 296), (838, 296), (838, 262), (794, 268), (792, 306), (776, 306),
        (776, 270), (720, 274), (718, 314), (702, 314), (702, 272), (656, 264),
        (656, 296), (638, 296),
    ])
    rail_front_im = feather_cut(src, m_rail_front, 0.7)
    save_cropped('carafe_rail_front', rail_front_im, meta)
    parts_saved['carafe_rail_front'] = rail_front_im

    # Tight ruby carafe silhouette (strictly excluding cream linen at bottom-left/right!)
    m_carafe = poly_mask((H, W), [
        (698, 108), (754, 108), (754, 128), (746, 152), (754, 184), (776, 224),
        (778, 266), (766, 288), (746, 300), (708, 300), (692, 290), (678, 272),
        (672, 236), (682, 204), (702, 180), (705, 148), (698, 126),
    ])
    m_rail_bar_cut = poly_mask((H, W), [
        (666, 250), (712, 259), (748, 258), (784, 253), (784, 269), (746, 272),
        (718, 273), (718, 306), (702, 306), (702, 271), (666, 263),
    ])
    m_carafe_clean = cv2.bitwise_and(m_carafe, cv2.bitwise_not(m_rail_bar_cut))
    carafe_raw = feather_cut(src, m_carafe_clean, 0.7)
    carafe_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    cd = ImageDraw.Draw(carafe_bg)
    cd.ellipse([675, 224, 775, 300], fill=(104, 18, 42, 255))
    cd.ellipse([682, 232, 766, 293], fill=(134, 24, 54, 255))
    cd.arc([680, 230, 770, 295], 115, 200, fill=(192, 92, 118, 210), width=4)
    cd.arc([680, 230, 770, 295], 335, 55, fill=(168, 66, 94, 190), width=3)
    cd.ellipse([674, 223, 776, 301], outline=(54, 14, 26, 255), width=3)
    carafe_bg.alpha_composite(Image.fromarray(carafe_raw, 'RGBA'))
    carafe_im = feather_cut(np.array(carafe_bg, dtype=np.uint8), m_carafe, 0.65)
    save_cropped('carafe', carafe_im, meta)
    parts_saved['carafe'] = carafe_im

    # ------------------------------------------------------------------ 5. Draped Linen Runner (`cloth_drape`)
    m_cloth = poly_mask((H, W), [
        (140, 308), (156, 296), (242, 294), (316, 320), (308, 336), (294, 344),
        (288, 404), (288, 496), (266, 494), (244, 480), (200, 482), (174, 472),
        (164, 456), (138, 450), (140, 360),
    ])
    cloth_im = feather_cut(src, m_cloth, 0.8)
    save_cropped('cloth_drape', cloth_im, meta)
    parts_saved['cloth_drape'] = cloth_im

    # ------------------------------------------------------------------ 6. 4 Pristine 360-deg Spoked Brass Wheels + Smooth Iron Tires
    # Front-Left wheel (`wheel_fl`): fork behind upper-left spoke cavity (`x=348..418, y=780..872`) + axle entry notch (`x=312..348, y=844..878`)
    wfl_tire, wfl_face = extract_front_wheel_clean(
        src,
        'wheel_fl',
        fork_gap_poly=[(344, 778), (420, 778), (420, 874), (344, 874)],
        axle_notch_poly=[(310, 840), (344, 846), (344, 882), (310, 876)],
        tire_shift_x=-15.0,
    )
    # Front-Right wheel (`wheel_fr`): fork behind upper-left spoke cavity (`x=800..870, y=746..840`) + axle entry notch (`x=765..798, y=814..848`)
    wfr_tire, wfr_face = extract_front_wheel_clean(
        src,
        'wheel_fr',
        fork_gap_poly=[(798, 746), (872, 746), (872, 842), (798, 842)],
        axle_notch_poly=[(762, 810), (798, 816), (798, 852), (762, 846)],
        tire_shift_x=-14.5,
    )
    # Rear-Left wheel (`wheel_bl`): shadowed brass matching clean lower arc strictly below the axle rod!
    wbl_tire, wbl_face = extract_rear_wheel_clean(
        src,
        'wheel_bl',
        ref_tire=wfl_tire,
        ref_face=wfl_face,
        ref_name='wheel_fl',
        clean_lower_poly=[(58, 756), (150, 756), (150, 834), (248, 864), (248, 922), (58, 922)],
        darken=0.84,
        tire_shift_x=-15.0,
    )
    # Rear-Right wheel (`wheel_br`): shadowed brass matching clean lower arc (`y >= 808`, strictly below mahogany rail & axle!)
    wbr_tire, wbr_face = extract_rear_wheel_clean(
        src,
        'wheel_br',
        ref_tire=wfr_tire,
        ref_face=wfr_face,
        ref_name='wheel_fr',
        clean_lower_poly=[(520, 780), (610, 780), (610, 808), (702, 826), (702, 888), (520, 888)],
        darken=0.78,
        tire_shift_x=-14.5,
    )

    for nm, arr in [
        ('wheel_bl_tire', wbl_tire), ('wheel_bl', wbl_face),
        ('wheel_br_tire', wbr_tire), ('wheel_br', wbr_face),
        ('wheel_fl_tire', wfl_tire), ('wheel_fl', wfl_face),
        ('wheel_fr_tire', wfr_tire), ('wheel_fr', wfr_face),
    ]:
        save_cropped(nm, arr, meta)
        parts_saved[nm] = arr

    # ------------------------------------------------------------------ 7. Iron Undercarriage Axles & Forks (`axles`)
    m_axles = np.zeros((H, W), dtype=np.uint8)
    m_axles = cv2.bitwise_or(m_axles, poly_mask((H, W), [
        (166, 734), (200, 736), (200, 804), (350, 846), (346, 876), (170, 832), (166, 812),
    ]))
    m_axles = cv2.bitwise_or(m_axles, poly_mask((H, W), [
        (618, 756), (652, 754), (652, 786), (804, 822), (802, 850), (620, 810), (616, 790),
    ]))
    m_front_wheels = cv2.bitwise_or(
        ellipse_mask((H, W), 428 - 14, 875, 86, 102),
        ellipse_mask((H, W), 880 - 13, 840, 83, 98),
    )
    m_axles = cv2.bitwise_and(m_axles, cv2.bitwise_not(m_front_wheels))
    axles_raw = feather_cut(src, m_axles, 0.75)
    ax_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    ad = ImageDraw.Draw(ax_bg)
    # Rear forks extending cleanly up behind chassis
    ad.rectangle([168, 716, 198, 752], fill=(76, 80, 78, 255))
    ad.rectangle([620, 738, 648, 772], fill=(62, 66, 64, 255))
    # Front forks tucked cleanly BEHIND wheel_fl and wheel_fr (visible through spinning spoke gaps!)
    ad.rectangle([386, 764, 414, 874], fill=(72, 76, 74, 255))
    ad.rectangle([392, 766, 408, 870], fill=(96, 100, 96, 255))
    ad.rectangle([838, 736, 864, 840], fill=(66, 70, 68, 255))
    ad.rectangle([844, 738, 858, 836], fill=(88, 92, 88, 255))
    # Continuous axle rods reaching behind front wheel hubs so wheel splay never shows stubby ends
    ad.line([(326, 854), (402, 874)], fill=(66, 70, 68, 255), width=13)
    ad.line([(780, 828), (854, 844)], fill=(64, 68, 66, 255), width=12)
    ax_bg.alpha_composite(Image.fromarray(axles_raw, 'RGBA'))
    axles_im = np.array(ax_bg, dtype=np.uint8)
    save_cropped('axles', axles_im, meta)
    parts_saved['axles'] = axles_im

    # ------------------------------------------------------------------ 8. Burgundy Cart Body (`chassis`) + Clean Painted Under-Layers!
    # Explicit positive silhouette of the cart body + right arched brass handle (ZERO stray carafe/ladle/wheel pixels!)
    m_cart_body = poly_mask((H, W), [
        (92, 282), (898, 282), (904, 326), (904, 736), (866, 742), (760, 754),
        (466, 770), (350, 784), (314, 780), (102, 732), (96, 620), (96, 330),
    ])
    m_push_handle = poly_mask((H, W), [
        (782, 122), (988, 152), (988, 206), (944, 240), (916, 310), (858, 306),
        (884, 224), (910, 184), (804, 160), (784, 208), (780, 250), (780, 150),
    ])
    m_chassis_pos = cv2.bitwise_or(m_cart_body, m_push_handle)

    # Dilate top prop exclusion masks cleanly so ZERO edge fringe from carafe/soup_pot/cloche leaks onto chassis!
    k9 = np.ones((9, 9), np.uint8)
    m_top_excl = np.zeros((H, W), dtype=np.uint8)
    for pm in [m_cloche, m_chaf_rim, m_pot, m_carafe, m_cloth, m_rail_front]:
        m_top_excl = cv2.bitwise_or(m_top_excl, cv2.dilate(pm, k9, iterations=1))
    m_chassis_keep = cv2.bitwise_and(m_chassis_pos, cv2.bitwise_not(m_top_excl))
    chassis_raw = feather_cut(src, m_chassis_keep, 0.75)

    # Paint solid seamless under-layers BEHIND cloth_drape, chafing_base, soup_pot, and carafe!
    ch_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    chd = ImageDraw.Draw(ch_bg)

    # (a) Continuous arched brass push-handle behind carafe neck/shoulder (`x=734..796, y=132..268`)
    handle_pts = [(796, 136), (780, 146), (764, 168), (748, 198), (736, 232), (730, 268)]
    chd.line(handle_pts, fill=(62, 50, 26, 255), width=22, joint='curve')
    chd.line(handle_pts, fill=(138, 118, 66, 255), width=14, joint='curve')
    chd.line([(x - 2, y - 1) for x, y in handle_pts[:-1]], fill=(182, 162, 102, 255), width=4, joint='curve')

    # (b) Solid riveted burgundy-plum front iron panel behind `cloth_drape` (painted BELOW the mahogany tabletop lip!)
    chd.polygon([(126, 324), (324, 344), (324, 512), (126, 488)], fill=(92, 60, 66, 255))
    chd.polygon([(126, 324), (162, 328), (162, 492), (126, 488)], fill=(76, 48, 54, 255))
    chd.polygon([(276, 340), (324, 344), (324, 512), (276, 506)], fill=(74, 46, 52, 255))
    chd.line([(214, 342), (214, 506)], fill=(54, 34, 38, 255), width=3)
    for rx_p in (144, 200, 228, 294):
        for ry_p in (368, 398, 428, 458, 486):
            chd.ellipse([rx_p - 4, ry_p - 4, rx_p + 4, ry_p + 4], fill=(56, 34, 38, 255))
            chd.ellipse([rx_p - 2, ry_p - 3, rx_p + 2, ry_p + 1], fill=(134, 96, 100, 255))

    # (c) Continuous mahogany wooden tabletop lip + warm flat linen runner surface across entire tabletop!
    chd.polygon([
        (98, 286), (528, 254), (892, 294), (892, 314), (350, 354), (98, 314),
    ], fill=(104, 72, 68, 255))
    # Dark bevel front mahogany apron lip (`(98, 310) -> (348, 348)`) seamlessly framing the top of the burgundy iron!
    chd.polygon([(98, 304), (348, 342), (348, 358), (98, 324)], fill=(68, 46, 38, 255))
    chd.line([(98, 286), (528, 254), (892, 294)], fill=(52, 34, 30, 255), width=4)
    # Warm flat linen runner cloth resting across tabletop (`x=146..846, y=264..336`)
    chd.polygon([
        (146, 294), (522, 264), (846, 292), (760, 304), (344, 336), (146, 310),
    ], fill=(208, 192, 162, 255))
    # Subtle soft tabletop shadows under the chafing tray, soup pot, and carafe
    chd.ellipse([232, 272, 512, 312], fill=(166, 148, 122, 255))
    chd.ellipse([512, 266, 656, 296], fill=(168, 150, 126, 255))
    chd.ellipse([672, 276, 782, 304], fill=(164, 144, 120, 255))
    # Continuous back brass wire bar of carafe rack behind carafe belly
    chd.line([(648, 242), (776, 232), (844, 246)], fill=(62, 50, 26, 255), width=11, joint='curve')
    chd.line([(648, 242), (776, 232), (844, 246)], fill=(154, 134, 76, 255), width=6, joint='curve')

    ch_bg.alpha_composite(Image.fromarray(chassis_raw, 'RGBA'))
    chassis_im = np.array(ch_bg, dtype=np.uint8)
    save_cropped('chassis', chassis_im, meta)
    parts_saved['chassis'] = chassis_im

    # ------------------------------------------------------------------ 9. Ground Shadow, Dial Glow & Painted VFX
    shadow_im = make_ground_shadow()
    save_cropped('ground_shadow', shadow_im, meta)
    parts_saved['ground_shadow'] = shadow_im

    dial_im = make_dial_glow()
    save_cropped('dial_glow', dial_im, meta)
    parts_saved['dial_glow'] = dial_im

    steam_im = make_painted_steam_puff()
    save_cropped('steam_puff', steam_im, meta)
    parts_saved['steam_puff'] = steam_im

    sparks_im = make_painted_shatter_sparks()
    save_cropped('shatter_sparks', sparks_im, meta)
    parts_saved['shatter_sparks'] = sparks_im

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Extracted {len(meta)} DiningCart parts -> {PARTS}')

    # ------------------------------------------------------------------ Reassembly & Under-Layer Visual Audit Sheet
    rest_order = [
        'ground_shadow',
        'wheel_bl_tire', 'wheel_bl',
        'wheel_br_tire', 'wheel_br',
        'axles',
        'chassis',
        'wheel_fl_tire', 'wheel_fl',
        'wheel_fr_tire', 'wheel_fr',
        'cloth_drape',
        'soup_pot',
        'carafe',
        'carafe_rail_front',
        'chafing_base',
        'cloche_front',
    ]
    reasm = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for n in rest_order:
        reasm.alpha_composite(Image.fromarray(parts_saved[n], 'RGBA'))

    open_prev = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for n in rest_order:
        im_n = Image.fromarray(parts_saved[n], 'RGBA')
        if n == 'cloche_front':
            open_prev.alpha_composite(Image.fromarray(steam_im, 'RGBA'))
            im_rot = im_n.rotate(-34, resample=Image.BICUBIC, center=(494, 240))
            sh = Image.new('RGBA', (W, H), (0, 0, 0, 0))
            sh.paste(im_rot, (18, -56), im_rot)
            open_prev.alpha_composite(sh)
        elif n == 'cloth_drape':
            im_rot = im_n.rotate(14, resample=Image.BICUBIC, center=(212, 314))
            open_prev.alpha_composite(im_rot)
        elif n == 'carafe':
            sh = Image.new('RGBA', (W, H), (0, 0, 0, 0))
            sh.paste(im_n, (0, -36), im_n)
            open_prev.alpha_composite(sh)
        else:
            open_prev.alpha_composite(im_n)

    naked = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    naked.alpha_composite(Image.fromarray(parts_saved['chassis'], 'RGBA'))
    naked.alpha_composite(Image.fromarray(parts_saved['chafing_base'], 'RGBA'))

    tw, th = 512, 512
    sheet = Image.new('RGB', (tw * 3, th * 2), (22, 26, 34))

    def paste_panel(img_rgba: Image.Image, col: int, row: int, label: str, bg=(28, 32, 42)) -> None:
        p = Image.new('RGBA', (W, H), (*bg, 255))
        p.alpha_composite(img_rgba)
        thumb = p.resize((tw, th), Image.LANCZOS).convert('RGB')
        d = ImageDraw.Draw(thumb)
        d.rectangle([0, 0, tw, 26], fill=(14, 16, 24))
        d.text((10, 6), label, fill=(248, 224, 150))
        sheet.paste(thumb, (col * tw, row * th))

    paste_panel(Image.fromarray(src, 'RGBA'), 0, 0, '1. Approved Source (1024x1024)')
    paste_panel(reasm, 1, 0, '2. Reassembled Rest (17 Layers)')
    paste_panel(open_prev, 2, 0, '3. Open Cloche + Steam + Cloth Sway + Popped Carafe')
    paste_panel(naked, 0, 1, '4. Painted Under-Layers (Chassis + Gleaming Platter)')

    wgrid = Image.new('RGB', (tw, th), (24, 28, 36))
    for idx, (wn, (cx, cy, rx, ry)) in enumerate(WHEEL_SPECS.items()):
        p = Image.new('RGBA', (W, H), (28, 32, 42, 255))
        p.alpha_composite(Image.fromarray(parts_saved[f'{wn}_tire'], 'RGBA'))
        p.alpha_composite(Image.fromarray(parts_saved[wn], 'RGBA'))
        c = p.crop((int(cx - 125), int(cy - 125), int(cx + 125), int(cy + 125))).resize((256, 243), Image.LANCZOS).convert('RGB')
        wgrid.paste(c, ((idx % 2) * 256, 26 + (idx // 2) * 243))
    d = ImageDraw.Draw(wgrid)
    d.rectangle([0, 0, tw, 26], fill=(14, 16, 24))
    d.text((10, 6), '5. All 4 Pristine 360-deg Wheels (BL, BR, FL, FR)', fill=(248, 224, 150))
    sheet.paste(wgrid, (tw, th))

    vfx_p = Image.new('RGBA', (W, H), (20, 22, 32, 255))
    vfx_p.alpha_composite(Image.fromarray(parts_saved['chafing_base'], 'RGBA'))
    vfx_p.alpha_composite(Image.fromarray(parts_saved['soup_pot'], 'RGBA'))
    vfx_p.alpha_composite(Image.fromarray(parts_saved['carafe'], 'RGBA'))
    vfx_p.alpha_composite(Image.fromarray(steam_im, 'RGBA'))
    vfx_p.alpha_composite(Image.fromarray(sparks_im, 'RGBA'))
    vfx_p.alpha_composite(Image.fromarray(dial_im, 'RGBA'))
    paste_panel(vfx_p, 2, 1, '6. Painted VFX (Steam, Shatter Sparks, Dial) + Props', bg=(20, 22, 32))

    sheet.save(PREVIEW_OUT)
    print(f'Saved parts & under-layer audit preview -> {PREVIEW_OUT}')


if __name__ == '__main__':
    main()
