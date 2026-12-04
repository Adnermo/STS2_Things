"""Extract pixel-clean articulated parts + AUTHENTIC MEGA CRIT PAINTED VFX for ThingsDiningCarWaiter (餐车侍者).

Surgical articulation & zero-seam backing caps:
- `head`: painted angular brushed-bronze cranium dome underneath `head_cloche` so cap pops/tips reveal solid metal!
- `platter`: painted gleaming hammered-silver oval platter top surface beneath `tray_cloche` so lifting the cloche
  during `serve` / `power_up` reveals a solid gleaming silver serving well with zero hole!
- `arm_l_forearm`: painted continuous plum waiter sleeve behind the draped linen `napkin`, plus seamless dark-iron
  elbow backing and wrist-weighted articulated hand cradling the silver platter!
- `arm_r_upper` & `torso`: recessed dark-bronze armhole cavity inside the riveted brass shoulder ring + socket cap!
- `teapot`: continuous curved brass bail handle painted behind the gripping fist for 240Hz gravity-pendulum swing!
- `coattails`: separate rear burgundy coat-tail flaps layered behind `leg_l` / `leg_r` so legs never clip coat-tails!
- Authentic Mega Crit painted VFX (`steam_puff`, `platter_slash`, `tea_splash`) — zero MS-Paint clipart polygons!
"""
from __future__ import annotations

import json
import math
from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
PARTS = HERE / 'parts'
PARTS.mkdir(parents=True, exist_ok=True)

LOCAL_SRC = HERE / 'scratch' / 'dining_waiter_rgba.png'
PARENT_SRC = Path(r'C:\Users\adner\.gemini\antigravity\brain\0899935f-0514-4d21-8fcb-64526aed1c61\scratch\dining_waiter_rgba.png')
SRC = LOCAL_SRC if LOCAL_SRC.exists() else PARENT_SRC

PREVIEW_OUT = HERE / 'scratch' / 'dining_waiter_parts_preview.png'
PREVIEW_OUT.parent.mkdir(parents=True, exist_ok=True)


def poly_mask(shape: tuple[int, int], pts: list[tuple[float, float]]) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    cv2.fillPoly(m, [np.array(pts, dtype=np.int32)], 255)
    return m


def circle_mask(shape: tuple[int, int], cx: float, cy: float, r: float) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    cv2.circle(m, (int(round(cx)), int(round(cy))), int(round(r)), 255, -1)
    return m


def feather_cut(src_rgba: np.ndarray, mask_u8: np.ndarray, feather_px: float = 0.9) -> np.ndarray:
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
    print(f'  part {name:16s}: box=({x0:4d},{y0:4d}) size={x1-x0:4d}x{y1-y0:4d}')


def make_radial_glow(shape: tuple[int, int], blobs: list[tuple[float, float, float, float, tuple[int, int, int]]]) -> np.ndarray:
    H, W = shape
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    acc_r = np.zeros((H, W), dtype=np.float32)
    acc_g = np.zeros((H, W), dtype=np.float32)
    acc_b = np.zeros((H, W), dtype=np.float32)
    acc_a = np.zeros((H, W), dtype=np.float32)
    for cx, cy, rx, ry, col in blobs:
        d2 = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
        g = np.exp(-2.5 * d2)
        g = np.where(d2 < 2.2, g, 0.0)
        acc_r += g * col[0]
        acc_g += g * col[1]
        acc_b += g * col[2]
        acc_a = np.maximum(acc_a, g * 255.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = np.clip(acc_r, 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(acc_g, 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(acc_b, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(acc_a, 0, 255).astype(np.uint8)
    return out


def make_ground_shadow() -> np.ndarray:
    H, W = 1024, 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy, rx, ry = 616.0, 944.0, 232.0, 28.0
    d2 = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
    a = np.exp(-2.0 * d2) * 138.0
    a = np.where(d2 < 1.85, a, 0.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = 16
    out[..., 1] = 14
    out[..., 2] = 24
    out[..., 3] = np.clip(a, 0, 255).astype(np.uint8)
    return out


def make_painted_steam_puff() -> np.ndarray:
    """Painterly curling warm ivory-gold steam ribbons rising cleanly off the silver platter (x=115..275, y=260..436)."""
    H, W = 1024, 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    acc = np.zeros((H, W), dtype=np.float32)
    core_acc = np.zeros((H, W), dtype=np.float32)

    # 3 graceful asymmetric S-curve rising steam plumes + a soft warm platter mist cushion at base
    ribbons = [
        # (base_x, base_y, height, sway_amp, sway_freq, phase, base_w, top_w, weight)
        (192.0, 428.0, 152.0, 22.0, 1.35, 0.25, 16.0, 28.0, 0.96),
        (150.0, 430.0, 128.0, 17.0, 1.25, 1.95, 12.0, 22.0, 0.78),
        (234.0, 428.0, 118.0, 18.0, 1.40, 3.60, 11.0, 21.0, 0.72),
    ]
    for bx, by, h_len, amp, freq, ph, w0, w1, wt in ribbons:
        u = (by - yy) / h_len
        valid = (u >= 0.0) & (u <= 1.0)
        uc = np.clip(u, 0.0, 1.0)
        # Painterly curling spine with gentle drift left/up
        cx_line = bx + amp * np.sin(uc * math.pi * 2.0 * freq + ph) * (0.25 + 0.75 * uc) - 8.0 * (uc ** 1.4)
        s_env = np.maximum(np.sin(uc * math.pi), 0.0)
        half_w = (w0 + (w1 - w0) * (uc ** 0.8)) * (0.42 + 0.58 * (s_env ** 0.55))
        dist = np.abs(xx - cx_line)
        # Sharp inner curl + soft painterly misty outer veil
        ribbon_core = np.where(valid, np.exp(-2.6 * (dist / np.maximum(half_w * 0.52, 1.0)) ** 2), 0.0)
        ribbon_soft = np.where(valid, np.exp(-1.5 * (dist / np.maximum(half_w, 1.0)) ** 2), 0.0)
        env = np.where(valid, (s_env ** 0.78) * (1.0 - 0.35 * uc), 0.0)
        # Subtle dry-brush gouache modulation along plume
        grain = 0.86 + 0.14 * np.sin(yy * 0.14 + xx * 0.09 + ph)
        acc = np.maximum(acc, wt * (ribbon_core * 0.78 + ribbon_soft * 0.44) * env * grain)
        core_acc = np.maximum(core_acc, wt * ribbon_core * env)

    # Subtle glowing mist cushion right over the silver platter surface
    d_base = ((xx - 192.0) / 76.0) ** 2 + ((yy - 422.0) / 18.0) ** 2
    base_glow = np.where(d_base < 2.2, np.exp(-2.2 * d_base) * 0.58, 0.0)
    acc = np.clip(acc + base_glow * 0.75, 0.0, 1.0)
    core_acc = np.clip(core_acc + base_glow * 0.45, 0.0, 1.0)

    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = np.clip(255.0 * (0.96 + 0.04 * core_acc), 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(255.0 * (0.86 + 0.12 * core_acc), 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(255.0 * (0.64 + 0.28 * core_acc), 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(acc * 240.0, 0, 255).astype(np.uint8)
    return out


def make_painted_crescent_slash(cx: float, cy: float, radius: float, ang_start: float, ang_end: float, max_thick: float) -> np.ndarray:
    """Authentic Mega Crit STS2 painted curved crescent smear slash for silver platter strikes & bill slams."""
    H, W = 1024, 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    dx = xx - cx
    dy = yy - cy
    r = np.hypot(dx, dy)
    ang = np.degrees(np.arctan2(dy, dx))
    span = ang_end - ang_start
    rel = ((ang - ang_start + 360.0) % 360.0) / max(span, 1e-4)
    in_arc = (rel >= 0.0) & (rel <= 1.0)
    u = np.clip(rel, 0.0, 1.0)
    env = (np.maximum(np.sin(u * math.pi), 0.0) ** 0.72) * (0.32 + 0.68 * (u ** 0.48))
    thick = max_thick * env
    dr = r - (radius - 0.34 * thick)
    band = np.where(in_arc & (thick > 1.0), np.exp(-2.8 * (dr / np.maximum(thick * 0.54, 1.0)) ** 2), 0.0)
    r2 = radius - max_thick * 0.74
    dr2 = r - r2
    streak2 = np.where(
        in_arc & (u > 0.14) & (u < 0.88),
        np.exp(-3.4 * (dr2 / 4.0) ** 2) * np.maximum(np.sin((u - 0.14) / 0.74 * math.pi), 0.0),
        0.0,
    )
    grain = 0.88 + 0.12 * np.sin(r * 0.55 + ang * 0.35)
    alpha = np.clip((band * 0.96 + streak2 * 0.60) * grain * 255.0, 0.0, 255.0)
    core = np.clip(band ** 1.5, 0.0, 1.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    # Bright silver-ivory core with warm champagne-gold body (tints cleanly to silver-gold or crimson in Spine!)
    out[..., 0] = np.clip(255.0 * (0.93 + 0.07 * core), 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(255.0 * (0.88 + 0.12 * core), 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(255.0 * (0.76 + 0.22 * core), 0, 255).astype(np.uint8)
    out[..., 3] = alpha.astype(np.uint8)
    return out


def make_painted_tea_splash() -> np.ndarray:
    """Painterly curved scalding amber-crimson liquid splash ribbon arcing forward-left from teapot spout (792, 676)."""
    H, W = 1024, 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)

    # Main high-velocity liquid arc originating right at spout (792, 676), arcing up-left to (516, 616)
    # Parameterize along x from 796 down to 480 (u=0 at spout -> u=1 at splashing leading crest)
    u = (796.0 - xx) / 316.0
    in_x = (u >= 0.0) & (u <= 1.0)
    uc = np.clip(u, 0.0, 1.0)

    # Graceful pouring/whipping parabola: rises steeply out of spout then arcs forward-down
    y_main = 676.0 - 118.0 * np.sin(uc * math.pi * 0.82) - 18.0 * uc
    s_main = np.maximum(np.sin(uc * math.pi), 0.0)
    thick_main = (10.5 + 30.0 * (uc ** 0.68)) * ((s_main ** 0.55) + 0.18 * (1.0 - uc))
    dy1 = yy - y_main
    main_band = np.where(
        in_x & (thick_main > 0.8),
        np.exp(-2.5 * (dy1 / np.maximum(thick_main * 0.54, 1.0)) ** 2),
        0.0,
    )

    # Upper spray whip ribbon branching off the main jet for painterly liquid energy
    y_upper = 670.0 - 148.0 * np.sin(uc * math.pi * 0.76) - 26.0 * uc
    s_up = np.maximum(np.sin(np.clip((uc - 0.12) / 0.82, 0.0, 1.0) * math.pi), 0.0)
    thick_upper = 15.0 * (s_up ** 0.75)
    dy2 = yy - y_upper
    upper_band = np.where(
        in_x & (uc > 0.12) & (uc < 0.94) & (thick_upper > 0.8),
        np.exp(-2.9 * (dy2 / np.maximum(thick_upper * 0.52, 1.0)) ** 2) * 0.82,
        0.0,
    )

    # Lower trailing ribbon curling beneath the crest
    y_low = 678.0 - 78.0 * np.sin(uc * math.pi * 0.90) + 12.0 * (uc ** 1.5)
    s_low = np.maximum(np.sin(np.clip((uc - 0.18) / 0.70, 0.0, 1.0) * math.pi), 0.0)
    thick_low = 12.0 * (s_low ** 0.80)
    dy3 = yy - y_low
    low_band = np.where(
        in_x & (uc > 0.18) & (uc < 0.88) & (thick_low > 0.8),
        np.exp(-3.1 * (dy3 / np.maximum(thick_low * 0.50, 1.0)) ** 2) * 0.66,
        0.0,
    )

    # Soft scalding vapor veil around leading splash crest
    d_mist = ((xx - 585.0) / 112.0) ** 2 + ((yy - 566.0) / 48.0) ** 2
    mist = np.where(d_mist < 2.2, np.exp(-2.2 * d_mist) * 0.28, 0.0)

    # Organic painterly teardrop splashes detaching off the leading whip crest (elongated along velocity vector!)
    drops = np.zeros((H, W), dtype=np.float32)
    drop_specs = [
        (506.0, 566.0, 18.0, 6.0, -24.0, 0.88),
        (482.0, 608.0, 16.0, 5.5, -14.0, 0.82),
        (548.0, 524.0, 14.0, 4.8, -32.0, 0.74),
        (536.0, 648.0, 15.0, 5.0, 10.0, 0.70),
        (466.0, 578.0, 11.0, 4.0, -20.0, 0.66),
    ]
    for dcx, dcy, rx, ry, deg, wt in drop_specs:
        rad = math.radians(deg)
        ca, sa = math.cos(rad), math.sin(rad)
        lx = (xx - dcx) * ca + (yy - dcy) * sa
        ly = -(xx - dcx) * sa + (yy - dcy) * ca
        d2 = (lx / rx) ** 2 + (ly / ry) ** 2
        drops = np.maximum(drops, np.where(d2 < 2.2, np.exp(-2.8 * d2) * wt, 0.0))

    # Taper clean fade near spout entrance and leading edge
    spout_fade = np.clip((u + 0.02) / 0.08, 0.0, 1.0)
    grain = 0.87 + 0.13 * np.sin(xx * 0.22 + yy * 0.30)
    strength = np.clip(np.maximum.reduce([main_band * spout_fade, upper_band, low_band, drops, mist]) * grain, 0.0, 1.0)
    core = np.clip((main_band * spout_fade) ** 1.45, 0.0, 1.0)

    out = np.zeros((H, W, 4), dtype=np.uint8)
    # Scalding hot golden-amber core grading to rich steaming crimson-orange edges!
    out[..., 0] = np.clip(255.0 * (0.96 + 0.04 * core), 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(255.0 * (0.34 + 0.56 * core), 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(255.0 * (0.12 + 0.52 * (core ** 1.6)), 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(strength * 246.0, 0, 255).astype(np.uint8)
    return out


def paint_silver_platter_surface(W: int, H: int) -> Image.Image:
    """Paint a gleaming hammered-silver oval platter top surface beneath `tray_cloche` (x=54..332, y=414..450)
    matching the exact hand-painted Mega Crit matte pewter/silver shading of the original tray rim."""
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy = 193.0, 434.0
    # Outer tray top face ellipse
    d_out = ((xx - cx) / 138.0) ** 2 + ((yy - cy) / 19.5) ** 2
    # Inner concave serving well ellipse
    d_in = ((xx - cx) / 108.0) ** 2 + ((yy - (cy - 1.5)) / 13.5) ** 2

    out = np.zeros((H, W, 4), dtype=np.float32)
    in_tray = d_out <= 1.0
    # Soft anti-aliased edge
    edge_a = np.clip((1.0 - d_out) * 14.0, 0.0, 1.0)

    # Metallic directional gradient across platter (lit top-left, cool pewter shadow right-back)
    gx = (xx - cx) / 138.0
    gy = (yy - cy) / 19.5
    # Base flat-painted silver-pewter tones sampled directly from dining_waiter_rgba.png
    lit = np.clip(0.55 - 0.36 * gx - 0.22 * gy, 0.0, 1.0)
    # Brushed specular band across left-center well
    spec = np.exp(-((gx + 0.32) / 0.24) ** 2) * 0.22
    # Subtle warm rust/patina fleck near right-front matching cloche wear
    patina = np.exp(-(((xx - 232.0) / 28.0) ** 2 + ((yy - 432.0) / 7.0) ** 2)) * 0.24

    r = 128.0 + 72.0 * lit + 36.0 * spec - 10.0 * patina
    g = 132.0 + 70.0 * lit + 34.0 * spec - 30.0 * patina
    b = 124.0 + 62.0 * lit + 28.0 * spec - 46.0 * patina

    # Dark crisp recessed serving-well groove around d_in ~ 0.92..1.05
    well_rim = np.exp(-((d_in - 0.96) / 0.09) ** 2)
    # Inner well slightly deeper pewter, with bright front bevel highlight
    in_well = np.clip((1.0 - d_in) * 8.0, 0.0, 1.0)
    r = r * (1.0 - 0.14 * in_well) * (1.0 - 0.30 * well_rim)
    g = g * (1.0 - 0.13 * in_well) * (1.0 - 0.30 * well_rim)
    b = b * (1.0 - 0.12 * in_well) * (1.0 - 0.28 * well_rim)

    # Subtle dark hand-painted back rim outline along top arc
    back_rim = np.where((d_out > 0.84) & (d_out <= 1.02) & (gy < 0.1), 1.0, 0.0)
    r = np.where(back_rim > 0.5, r * 0.56, r)
    g = np.where(back_rim > 0.5, g * 0.58, g)
    b = np.where(back_rim > 0.5, b * 0.56, b)

    # Subtle dry-brush grain
    grain = 0.96 + 0.04 * np.sin(xx * 0.31 + yy * 0.47)
    out[..., 0] = np.clip(r * grain, 0, 255)
    out[..., 1] = np.clip(g * grain, 0, 255)
    out[..., 2] = np.clip(b * grain, 0, 255)
    out[..., 3] = np.where(in_tray | (edge_a > 0.01), edge_a * 255.0, 0.0)
    return Image.fromarray(out.astype(np.uint8), 'RGBA')


def main() -> None:
    src = np.array(Image.open(SRC).convert('RGBA'))
    H, W = src.shape[:2]
    assert (H, W) == (1024, 1024), f'Expected 1024x1024, got {W}x{H}'
    meta: dict = {}
    parts_saved: dict[str, np.ndarray] = {}

    # 1. Head Cloche (silver dome hat + brass finial knob)
    m_hcloche = poly_mask((H, W), [
        (294, 156), (326, 176), (376, 190), (438, 200), (504, 202), (542, 190),
        (544, 166), (518, 148), (496, 100), (458, 54), (410, 54), (370, 74),
        (316, 126), (292, 144),
    ])
    hcloche_im = feather_cut(src, m_hcloche, 0.8)
    save_cropped('head_cloche', hcloche_im, meta)
    parts_saved['head_cloche'] = hcloche_im

    # 2. Head (bronze angular skull + monocle + cord, with painted brushed-bronze cranium dome beneath head_cloche!)
    m_head = poly_mask((H, W), [
        (314, 178), (374, 189), (440, 199), (508, 200), (510, 224), (484, 252),
        (444, 294), (408, 330), (356, 332), (324, 298), (312, 232),
    ])
    m_above_brim = poly_mask((H, W), [
        (290, 0), (560, 0), (560, 196), (504, 199), (438, 197), (374, 187), (322, 174), (290, 156),
    ])
    m_head_clean = cv2.bitwise_and(m_head, cv2.bitwise_not(m_above_brim))
    head_raw = feather_cut(src, m_head_clean, 0.85)
    # Paint solid angular bronze cranium dome underneath head_cloche matching shadowed forehead tone seamlessly!
    dome = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    dd = ImageDraw.Draw(dome)
    # Outer dark iron rim of cranium dome
    dd.polygon([
        (340, 192), (346, 168), (376, 152), (442, 154), (492, 170), (502, 200), (436, 208), (342, 198),
    ], fill=(50, 41, 32, 255))
    # Main shadowed-bronze cranium body matching the brow tone right beneath the cloche brim
    dd.polygon([
        (344, 192), (350, 171), (378, 156), (440, 158), (487, 173), (496, 200), (436, 206), (346, 196),
    ], fill=(82, 66, 49, 255))
    # Subtle beveled top-left bronze highlight facet
    dd.polygon([
        (350, 182), (354, 171), (380, 158), (428, 160), (420, 184), (352, 184),
    ], fill=(104, 84, 60, 255))
    # Soft brow-line shadow gradient tying dome smoothly into forehead shadow
    dd.polygon([
        (344, 182), (496, 192), (496, 202), (344, 194),
    ], fill=(64, 52, 39, 255))
    # Right shadowed dark-iron temple facet
    dd.polygon([
        (438, 160), (485, 174), (494, 199), (446, 202),
    ], fill=(64, 52, 40, 255))
    dome.alpha_composite(Image.fromarray(head_raw, 'RGBA'))
    head_im = np.array(dome, dtype=np.uint8)
    save_cropped('head', head_im, meta)
    parts_saved['head'] = head_im

    # 3. Ribbed Mechanical Neck (extends smoothly into collar cavity so bows/nods never expose a gap!)
    m_neck = poly_mask((H, W), [
        (444, 198), (512, 196), (576, 236), (568, 294), (516, 344), (456, 304), (432, 260),
    ])
    neck_raw = feather_cut(src, m_neck, 0.9)
    # Paint dark bronze ribbed extension inside collar lower-right so deep lean keeps continuous neck stem
    neck_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    nd = ImageDraw.Draw(neck_bg)
    nd.polygon([(468, 296), (558, 286), (546, 348), (488, 348)], fill=(48, 40, 34, 255))
    neck_bg.alpha_composite(Image.fromarray(neck_raw, 'RGBA'))
    neck_im = np.array(neck_bg, dtype=np.uint8)
    save_cropped('neck', neck_im, meta)
    parts_saved['neck'] = neck_im

    # 4. Tray Cloche (domed silver serving lid + top finial knob — can lift cleanly UP & tilt open!)
    m_tcloche = poly_mask((H, W), [
        (78, 428), (118, 444), (192, 450), (268, 444), (308, 430), (310, 416),
        (292, 372), (244, 340), (216, 334), (214, 312), (170, 312), (168, 334),
        (140, 340), (94, 372), (78, 414),
    ])
    tcloche_im = feather_cut(src, m_tcloche, 0.8)
    save_cropped('tray_cloche', tcloche_im, meta)
    parts_saved['tray_cloche'] = tcloche_im

    # 5. Silver Platter (original rim lip + painted gleaming silver oval platter top surface behind cloche!)
    m_platter_rim = poly_mask((H, W), [
        (44, 426), (82, 412), (82, 430), (120, 445), (192, 450), (268, 445),
        (306, 430), (308, 412), (344, 424), (344, 444), (294, 458), (192, 464),
        (92, 458), (44, 444),
    ])
    platter_rim_raw = feather_cut(src, m_platter_rim, 0.8)
    platter_top = paint_silver_platter_surface(W, H)
    platter_top.alpha_composite(Image.fromarray(platter_rim_raw, 'RGBA'))
    platter_im = np.array(platter_top, dtype=np.uint8)
    save_cropped('platter', platter_im, meta)
    parts_saved['platter'] = platter_im

    # 6. Linen Napkin (draped over left forearm: front folds + rear fold peeking under plum cuff)
    m_napkin = poly_mask((H, W), [
        (296, 478), (316, 472), (374, 476), (392, 496), (402, 560), (408, 690),
        (360, 688), (344, 700), (308, 698), (306, 668), (270, 672), (272, 550),
        (312, 556), (313, 514), (304, 490),
    ])
    napkin_im = feather_cut(src, m_napkin, 0.85)
    save_cropped('napkin', napkin_im, meta)
    parts_saved['napkin'] = napkin_im

    # 7. Front/Left Upper Arm (`arm_l_sh` at (436, 368) -> elbow `(404, 532)`)
    m_alu = poly_mask((H, W), [
        (408, 376), (456, 404), (470, 452), (442, 534), (420, 542), (386, 510), (384, 478),
    ])
    m_alu = cv2.bitwise_or(m_alu, circle_mask((H, W), 404, 532, 24))
    # Exclude torso lapel overlap cleanly
    m_vest_edge = poly_mask((H, W), [
        (380, 280), (500, 280), (500, 456), (470, 456), (440, 424), (412, 388), (380, 344),
    ])
    m_alu = cv2.bitwise_and(m_alu, cv2.bitwise_not(m_vest_edge))
    alu_raw = feather_cut(src, m_alu, 0.9)
    alu_cap = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    ad = ImageDraw.Draw(alu_cap)
    # Dark-iron shoulder ball socket cap tucked cleanly behind torso vest edge!
    ad.ellipse([414, 352, 458, 396], fill=(64, 66, 64, 255))
    ad.polygon([(416, 370), (456, 374), (452, 428), (404, 412)], fill=(90, 92, 86, 255))
    # Rounded iron elbow drum backing
    ad.ellipse([384, 510, 428, 554], fill=(62, 60, 52, 255))
    alu_cap.alpha_composite(Image.fromarray(alu_raw, 'RGBA'))
    alu_im = np.array(alu_cap, dtype=np.uint8)
    save_cropped('arm_l_upper', alu_im, meta)
    parts_saved['arm_l_upper'] = alu_im

    # 8a. Front/Left Articulated Hand (`hand_l`, rigid on `tray_wrist`, slips seamlessly inside white cuff!)
    m_hand_l = poly_mask((H, W), [
        (134, 458), (254, 458), (274, 488), (274, 534), (242, 534), (168, 504),
    ])
    m_platter_cut = poly_mask((H, W), [
        (40, 400), (350, 400), (350, 444), (294, 458), (192, 463), (92, 458), (40, 444),
    ])
    m_hand_l = cv2.bitwise_and(m_hand_l, cv2.bitwise_not(m_platter_cut))
    hand_l_raw = feather_cut(src, m_hand_l, 0.85)
    # Dark mechanical wrist ball tucked cleanly inside the white shirt cuff so wrist tilts NEVER expose a seam!
    hl_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    hld = ImageDraw.Draw(hl_bg)
    hld.ellipse([240, 488, 286, 534], fill=(42, 44, 42, 255))
    hl_bg.alpha_composite(Image.fromarray(hand_l_raw, 'RGBA'))
    hand_l_im = np.array(hl_bg, dtype=np.uint8)
    save_cropped('hand_l', hand_l_im, meta)
    parts_saved['hand_l'] = hand_l_im

    # 8b. Front/Left Sleeved Forearm (`arm_l_forearm`, rigid on `arm_l_el`, overlaps `hand_l` wrist socket cleanly!)
    # Includes painted continuous plum sleeve underneath the linen napkin so cloth flutter NEVER shows a gap!
    m_alf = poly_mask((H, W), [
        (256, 486), (310, 486), (312, 554), (274, 554), (254, 534), (254, 500),
    ])
    m_alf_elbow = poly_mask((H, W), [
        (382, 494), (422, 506), (434, 536), (418, 566), (386, 564), (376, 526),
    ])
    m_alf = cv2.bitwise_or(m_alf, m_alf_elbow)
    m_alf = cv2.bitwise_or(m_alf, circle_mask((H, W), 404, 532, 22))
    m_alf = cv2.bitwise_and(m_alf, cv2.bitwise_not(m_napkin))
    alf_raw = feather_cut(src, m_alf, 0.85)
    # Paint continuous burgundy waiter sleeve behind the napkin from elbow `(398, 524)` to plum cuff `(296, 520)`!
    alf_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    afd = ImageDraw.Draw(alf_bg)
    afd.polygon([(296, 492), (398, 498), (400, 554), (294, 550)], fill=(86, 52, 62, 255))
    afd.polygon([(298, 496), (396, 502), (396, 524), (298, 520)], fill=(104, 64, 74, 255))
    afd.polygon([(296, 534), (398, 538), (398, 554), (294, 550)], fill=(58, 36, 44, 255))
    alf_bg.alpha_composite(Image.fromarray(alf_raw, 'RGBA'))
    alf_im = np.array(alf_bg, dtype=np.uint8)
    save_cropped('arm_l_forearm', alf_im, meta)
    parts_saved['arm_l_forearm'] = alf_im

    # 9. Rear Burgundy Coat-Tails (layered BEHIND `leg_l` and `leg_r` so legs walk cleanly in front!)
    m_tails = poly_mask((H, W), [
        (580, 626), (744, 502), (766, 526), (788, 628), (760, 706), (696, 742), (656, 704),
        (652, 740), (578, 686),
    ])
    # Exclude the two legs so coat-tails only contain pure burgundy tail fabric (plus clean backing behind thighs!)
    m_leg_l_cut = poly_mask((H, W), [
        (536, 578), (618, 644), (528, 744), (470, 720),
    ])
    m_leg_r_cut = poly_mask((H, W), [
        (666, 588), (736, 560), (776, 654), (770, 754), (710, 750), (664, 650),
    ])
    m_tails_clean = cv2.bitwise_and(m_tails, cv2.bitwise_not(m_leg_l_cut))
    m_tails_clean = cv2.bitwise_and(m_tails_clean, cv2.bitwise_not(m_leg_r_cut))
    tails_raw = feather_cut(src, m_tails_clean, 0.9)
    # Paint dark burgundy backing behind thighs so big strides never show a cutout notch in the coat-tails!
    tails_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    ctd = ImageDraw.Draw(tails_bg)
    ctd.polygon([(580, 608), (754, 570), (764, 672), (696, 726), (602, 682)], fill=(74, 38, 48, 255))
    tails_bg.alpha_composite(Image.fromarray(tails_raw, 'RGBA'))
    tails_im = np.array(tails_bg, dtype=np.uint8)
    save_cropped('coattails', tails_im, meta)
    parts_saved['coattails'] = tails_im

    # 10. Front & Rear Tapered Mechanical Legs (3-bone continuous hip -> knee -> ankle -> flat shoe!)
    m_leg_l = poly_mask((H, W), [
        (536, 578), (616, 646), (526, 744), (562, 868), (574, 956),
        (422, 956), (422, 902), (484, 870), (490, 816), (446, 738), (474, 706),
    ])
    leg_l_raw = feather_cut(src, m_leg_l, 0.9)
    # Rounded hip socket cap tucked behind vest hem so deep steps keep continuous thigh!
    ll_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    lld = ImageDraw.Draw(ll_bg)
    lld.ellipse([524, 572, 606, 644], fill=(64, 66, 62, 255))
    ll_bg.alpha_composite(Image.fromarray(leg_l_raw, 'RGBA'))
    leg_l_im = np.array(ll_bg, dtype=np.uint8)
    save_cropped('leg_l', leg_l_im, meta)
    parts_saved['leg_l'] = leg_l_im

    m_leg_r = poly_mask((H, W), [
        (666, 588), (736, 560), (772, 650), (776, 756), (808, 862), (842, 980),
        (750, 980), (750, 890), (736, 804), (710, 754), (664, 650),
    ])
    leg_r_raw = feather_cut(src, m_leg_r, 0.9)
    lr_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    lrd = ImageDraw.Draw(lr_bg)
    lrd.ellipse([672, 558, 754, 636], fill=(66, 68, 64, 255))
    lr_bg.alpha_composite(Image.fromarray(leg_r_raw, 'RGBA'))
    leg_r_im = np.array(lr_bg, dtype=np.uint8)
    save_cropped('leg_r', leg_r_im, meta)
    parts_saved['leg_r'] = leg_r_im

    # 11. Torso (burgundy waiter jacket, tuxedo bib & bow-tie, brass riveted right shoulder ring, glowing waist oven dial!)
    m_torso = poly_mask((H, W), [
        (414, 302), (480, 260), (546, 206), (740, 224), (762, 258), (736, 266),
        (726, 336), (754, 384), (748, 434), (728, 476), (748, 536), (670, 616),
        (652, 652), (598, 652), (556, 608), (528, 564), (522, 516), (456, 444),
        (402, 384), (392, 338),
    ])
    # Open neck cavity so `neck` (drawn behind `torso`) sits seamlessly inside the shirt collar!
    m_neck_open = poly_mask((H, W), [
        (472, 212), (534, 214), (566, 250), (548, 298), (508, 334), (464, 298),
    ])
    m_torso = cv2.bitwise_and(m_torso, cv2.bitwise_not(m_neck_open))
    # Cut out the right upper arm extending outside the brass shoulder ring
    m_arm_r_out = poly_mask((H, W), [
        (732, 268), (880, 268), (880, 420), (748, 408), (724, 356),
    ])
    m_torso = cv2.bitwise_and(m_torso, cv2.bitwise_not(m_arm_r_out))
    torso_raw = feather_cut(src, m_torso, 0.9)
    # Paint dark recessed armhole interior inside the brass shoulder ring so `arm_r_upper` pivots over a solid dark socket!
    torso_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    td = ImageDraw.Draw(torso_bg)
    td.ellipse([700, 256, 766, 406], fill=(40, 36, 32, 255))
    # Subtle dark bevel ring inside the brass drum
    td.ellipse([708, 264, 758, 398], fill=(28, 26, 24, 255))
    torso_bg.alpha_composite(Image.fromarray(torso_raw, 'RGBA'))
    torso_im = np.array(torso_bg, dtype=np.uint8)
    save_cropped('torso', torso_im, meta)
    parts_saved['torso'] = torso_im

    # 12. Rear/Right Upper Arm (`arm_r_sh` at (748, 304) inside riveted brass ring -> elbow `(872, 392)`)
    m_aru = poly_mask((H, W), [
        (714, 268), (766, 270), (850, 356), (866, 412), (812, 404), (716, 338),
    ])
    m_aru = cv2.bitwise_or(m_aru, circle_mask((H, W), 872, 392, 18))
    # Keep cleanly off the right forearm's top elbow cap overlap
    m_aru_clip = poly_mask((H, W), [(854, 356), (920, 356), (920, 440), (868, 424), (848, 384)])
    m_aru = cv2.bitwise_and(m_aru, cv2.bitwise_not(m_aru_clip))
    aru_raw = feather_cut(src, m_aru, 0.9)
    aru_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    ard = ImageDraw.Draw(aru_bg)
    # Rounded iron shoulder drum cap tucked inside brass ring
    ard.ellipse([718, 272, 774, 334], fill=(64, 62, 54, 255))
    # Rounded dark-iron elbow ball extending behind `arm_r_forearm` so deep flexes never reveal a seam!
    ard.ellipse([844, 366, 896, 418], fill=(56, 54, 48, 255))
    aru_bg.alpha_composite(Image.fromarray(aru_raw, 'RGBA'))
    aru_im = np.array(aru_bg, dtype=np.uint8)
    save_cropped('arm_r_upper', aru_im, meta)
    parts_saved['arm_r_upper'] = aru_im

    # 13. Rear/Right Forearm + Fist (`arm_r_el` at (872, 392) -> fist `(880, 576)` gripping teapot handle!)
    m_arf = poly_mask((H, W), [
        (844, 358), (898, 358), (924, 520), (920, 616), (848, 616), (836, 566),
        (848, 526), (836, 402),
    ])
    m_arf = cv2.bitwise_or(m_arf, circle_mask((H, W), 872, 392, 20))
    # Exclude teapot handle curves outside the gripping fist!
    m_bail_left = poly_mask((H, W), [(810, 578), (856, 578), (856, 626), (810, 626)])
    m_bail_right = poly_mask((H, W), [(914, 562), (950, 562), (950, 626), (914, 626)])
    m_arf = cv2.bitwise_and(m_arf, cv2.bitwise_not(m_bail_left))
    m_arf = cv2.bitwise_and(m_arf, cv2.bitwise_not(m_bail_right))
    arf_im = feather_cut(src, m_arf, 0.85)
    save_cropped('arm_r_forearm', arf_im, meta)
    parts_saved['arm_r_forearm'] = arf_im

    # 14. Brass & Silver Teapot (`teapot` at (864, 576), drawn BEHIND `arm_r_forearm` with continuous brass handle bridged cleanly behind fist!)
    m_pot = poly_mask((H, W), [
        (824, 562), (938, 562), (972, 668), (968, 780), (858, 782),
        (784, 704), (784, 658), (818, 654), (816, 600),
    ])
    # Remove gripping fist pixels overlapping the upper handle area
    m_fist = poly_mask((H, W), [(852, 536), (918, 536), (918, 614), (852, 614)])
    m_pot = cv2.bitwise_and(m_pot, cv2.bitwise_not(m_fist))
    pot_raw = feather_cut(src, m_pot, 0.85)
    # Paint continuous smoothly-arched brass bail handle seamlessly bridging behind the gripping fist!
    pot_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    pd = ImageDraw.Draw(pot_bg)
    bail_pts = []
    for i in range(25):
        u = i / 24.0
        # Smooth cubic arch from left handle entry (838, 598) over crown (885, 562) to right entry (925, 592)
        bx = 838.0 + 87.0 * u
        by = 598.0 * (1.0 - u) + 592.0 * u - 34.0 * math.sin(u * math.pi)
        bail_pts.append((bx, by))
    pd.line(bail_pts, fill=(78, 60, 28, 255), width=13, joint='curve')
    pd.line(bail_pts, fill=(154, 128, 66, 255), width=8, joint='curve')
    hi_pts = [(x, y - 1.5) for x, y in bail_pts[3:-3]]
    pd.line(hi_pts, fill=(208, 184, 108, 255), width=3, joint='curve')
    pot_bg.alpha_composite(Image.fromarray(pot_raw, 'RGBA'))
    pot_im = np.array(pot_bg, dtype=np.uint8)
    save_cropped('teapot', pot_im, meta)
    parts_saved['teapot'] = pot_im

    # 15. Ground Shadow
    shadow_im = make_ground_shadow()
    save_cropped('ground_shadow', shadow_im, meta)
    parts_saved['ground_shadow'] = shadow_im

    # 16. Dual-mood Additive Glow Overlays (warm courteous amber <-> blazing insulted crimson!)
    # `eyes_glow` on `head`: brass monocle (342, 228) + amber eye slit (406, 228)
    eyes_glow = make_radial_glow((H, W), [
        (342.0, 232.0, 30.0, 34.0, (255, 240, 206)),
        (408.0, 230.0, 28.0, 14.0, (255, 244, 212)),
    ])
    save_cropped('eyes_glow', eyes_glow, meta)
    parts_saved['eyes_glow'] = eyes_glow

    # `dial_glow` on `torso`: waist oven-warmer dial (608, 578)
    dial_glow = make_radial_glow((H, W), [
        (604.0, 576.0, 34.0, 34.0, (255, 236, 196)),
    ])
    save_cropped('dial_glow', dial_glow, meta)
    parts_saved['dial_glow'] = dial_glow

    # 17. Authentic Mega Crit Painted VFX (`HIDDEN_AT_REST`, additive)
    steam_im = make_painted_steam_puff()
    save_cropped('steam_puff', steam_im, meta)
    parts_saved['steam_puff'] = steam_im

    slash_im = make_painted_crescent_slash(248.0, 422.0, 196.0, 122.0, 238.0, 36.0)
    save_cropped('platter_slash', slash_im, meta)
    parts_saved['platter_slash'] = slash_im

    splash_im = make_painted_tea_splash()
    save_cropped('tea_splash', splash_im, meta)
    parts_saved['tea_splash'] = splash_im

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Extracted {len(meta)} DiningCarWaiter parts -> {PARTS}')

    # ------------------------------------------------------------------ Reassembly & Seam Audit Preview
    # Draw order matching rigdef.ORDER
    order = [
        'ground_shadow',
        'arm_l_upper',
        'hand_l',
        'arm_l_forearm',
        'napkin',
        'platter',
        'tray_cloche',
        'coattails',
        'leg_l',
        'leg_r',
        'neck',
        'torso',
        'head',
        'head_cloche',
        'arm_r_upper',
        'teapot',
        'arm_r_forearm',
    ]
    reasm = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for n in order:
        reasm.alpha_composite(Image.fromarray(parts_saved[n], 'RGBA'))

    # Cloche-lifted preview (lift head_cloche +42px, lift & tilt tray_cloche, show steam_puff!)
    open_prev = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for n in order:
        im_n = Image.fromarray(parts_saved[n], 'RGBA')
        if n == 'tray_cloche':
            # Show steam right above gleaming silver platter before drawing lifted cloche!
            open_prev.alpha_composite(Image.fromarray(steam_im, 'RGBA'))
            im_rot = im_n.rotate(-32, resample=Image.BICUBIC, center=(298, 422))
            shifted = Image.new('RGBA', (W, H), (0, 0, 0, 0))
            shifted.paste(im_rot, (12, -52), im_rot)
            open_prev.alpha_composite(shifted)
        elif n == 'head_cloche':
            shifted = Image.new('RGBA', (W, H), (0, 0, 0, 0))
            shifted.paste(im_n, (6, -46), im_n)
            open_prev.alpha_composite(shifted)
        else:
            open_prev.alpha_composite(im_n)

    # Compose 3x2 audit sheet (1536x1024):
    # Top row: [Original] [Reassembled (Rest)] [Cloches Open + Steam + Backing Caps]
    # Bottom row: [Painted Steam + Platter] [Platter Slash Crescent] [Tea Splash + Teapot]
    tw, th = 512, 512
    sheet = Image.new('RGB', (tw * 3, th * 2), (24, 28, 36))

    def paste_panel(img_rgba: Image.Image, col: int, row: int, label: str, bg=(28, 32, 42)) -> None:
        p = Image.new('RGBA', (W, H), (*bg, 255))
        p.alpha_composite(img_rgba)
        thumb = p.resize((tw, th), Image.LANCZOS).convert('RGB')
        d = ImageDraw.Draw(thumb)
        d.rectangle([0, 0, tw, 26], fill=(16, 18, 26))
        d.text((10, 6), label, fill=(248, 224, 150))
        sheet.paste(thumb, (col * tw, row * th))

    paste_panel(Image.fromarray(src, 'RGBA'), 0, 0, '1. Approved Source (1024x1024)')
    paste_panel(reasm, 1, 0, '2. Reassembled Parts (Rest)')
    paste_panel(open_prev, 2, 0, '3. Open Cloches + Steam + Bronze Dome')

    # Bottom-left: Close-up of uncovered silver platter + steam_puff + sleeved arm behind napkin!
    p_plat = Image.new('RGBA', (W, H), (28, 32, 42, 255))
    p_plat.alpha_composite(Image.fromarray(parts_saved['hand_l'], 'RGBA'))
    p_plat.alpha_composite(Image.fromarray(parts_saved['arm_l_forearm'], 'RGBA'))
    p_plat.alpha_composite(Image.fromarray(parts_saved['platter'], 'RGBA'))
    p_plat.alpha_composite(Image.fromarray(steam_im, 'RGBA'))
    crop_plat = p_plat.crop((30, 260, 440, 670)).resize((tw, th), Image.LANCZOS).convert('RGB')
    d = ImageDraw.Draw(crop_plat)
    d.rectangle([0, 0, tw, 26], fill=(16, 18, 26))
    d.text((10, 6), '4. Uncovered Silver Platter + Steam + Sleeve', fill=(248, 224, 150))
    sheet.paste(crop_plat, (0, th))

    # Bottom-mid: Platter + Painted Crescent Slash VFX
    p_sl = Image.new('RGBA', (W, H), (22, 24, 34, 255))
    p_sl.alpha_composite(Image.fromarray(parts_saved['platter'], 'RGBA'))
    p_sl.alpha_composite(Image.fromarray(parts_saved['tray_cloche'], 'RGBA'))
    p_sl.alpha_composite(Image.fromarray(slash_im, 'RGBA'))
    crop_sl = p_sl.crop((20, 200, 460, 640)).resize((tw, th), Image.LANCZOS).convert('RGB')
    d = ImageDraw.Draw(crop_sl)
    d.rectangle([0, 0, tw, 26], fill=(16, 18, 26))
    d.text((10, 6), '5. Painted Platter Crescent Slash VFX', fill=(248, 224, 150))
    sheet.paste(crop_sl, (tw, th))

    # Bottom-right: Teapot (with continuous handle!) + Painted Tea Splash VFX + Torso Armhole
    p_tea = Image.new('RGBA', (W, H), (22, 24, 34, 255))
    p_tea.alpha_composite(Image.fromarray(parts_saved['teapot'], 'RGBA'))
    p_tea.alpha_composite(Image.fromarray(splash_im, 'RGBA'))
    crop_tea = p_tea.crop((440, 460, 990, 820))
    pad_tea = Image.new('RGB', (tw, th), (22, 24, 34))
    crop_tea.thumbnail((tw, th - 28), Image.LANCZOS)
    pad_tea.paste(crop_tea.convert('RGB'), ((tw - crop_tea.width) // 2, 28 + (th - 28 - crop_tea.height) // 2))
    d = ImageDraw.Draw(pad_tea)
    d.rectangle([0, 0, tw, 26], fill=(16, 18, 26))
    d.text((10, 6), '6. Teapot Continuous Bail + Painted Tea Splash', fill=(248, 224, 150))
    sheet.paste(pad_tea, (tw * 2, th))

    sheet.save(PREVIEW_OUT)
    print(f'Saved parts & reassembly audit -> {PREVIEW_OUT}')


if __name__ == '__main__':
    main()
