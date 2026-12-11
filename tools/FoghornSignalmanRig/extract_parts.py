"""V3 Anti-Cheapness surgical mechanical decomposition & hand-painted Mega Crit gouache VFX
for ThingsFoghornSignalman (雾笛信号灯守 — Non-Locomotive Parallel Train Signal Carriage).
Upgrades over V2:
- Articulated split foghorn: bolted iron trunnion pedestal (`horn_mount`) + swiveling/recoiling brass barrel (`horn_barrel`).
- Live animated analog pressure gauge: cleaned cream dial face + independent crimson-brass `gauge_needle` pivoted at (691, 571).
- Free-swinging 240Hz gravity-pendulum hanging cage lantern (`deck_lantern`) pivoted at ring (753, 540) with clean iron cabinet backfill!
- 100% painterly hand-brushed gouache VFX replacing all vector clipart:
  * 2 staggered travelling acoustic shockwave rings (`horn_wave_1`, `horn_wave_2`) + pressurized mist cone (`horn_mist`)
  * 2 alternating delicate plasma relay filaments (`arc_a`, `arc_b`) leaping across brass insulator caps (672,466) <-> (750,466)
  * Painterly horizontal anamorphic Fresnel lens glare (`flare_red`, `flare_green`) — ZERO clipart star!
  * Fine motion-streaked hot spark needles (`rail_sparks_l`, `rail_sparks_r`) + dark brake/burnout smoke (`smoke_puff`)!"""
from __future__ import annotations

import json
import math
from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC_PATH = ROOT / "source_assets/monsters/foghorn_signalman/foghorn_signalman_rgba.png"
PARTS = HERE / "parts"
PARTS.mkdir(parents=True, exist_ok=True)


def poly_mask(shape: tuple[int, int], pts: list[tuple[int, int]]) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    arr = np.array(pts, dtype=np.int32).reshape((-1, 1, 2))
    cv2.fillPoly(m, [arr], 255)
    return m


def ellipse_mask(shape: tuple[int, int], cx: float, cy: float, rx: float, ry: float) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    cv2.ellipse(m, (int(round(cx)), int(round(cy))), (int(round(rx)), int(round(ry))), 0, 0, 360, 255, -1)
    return m


def soft_mask(m: np.ndarray, blur_k: int = 3) -> np.ndarray:
    if blur_k <= 1:
        return m.astype(np.float32) / 255.0
    return cv2.GaussianBlur(m.astype(np.float32) / 255.0, (blur_k, blur_k), 0)


def extract_layer(src: np.ndarray, mask_u8: np.ndarray, feather: int = 3) -> np.ndarray:
    out = src.copy().astype(np.float32)
    mf = soft_mask(mask_u8, feather)
    out[..., 3] = out[..., 3] * mf
    out[out[..., 3] < 4.0, :] = 0.0
    return np.clip(out, 0, 255).astype(np.uint8)


def composite_under(canvas: np.ndarray, under_rgba: np.ndarray) -> np.ndarray:
    dst = canvas.astype(np.float32)
    cap = under_rgba.astype(np.float32)
    sa = dst[..., 3:4] / 255.0
    ca = cap[..., 3:4] / 255.0
    out_a = sa + ca * (1.0 - sa)
    safe_a = np.maximum(out_a, 1e-5)
    out_rgb = (dst[..., :3] * sa + cap[..., :3] * ca * (1.0 - sa)) / safe_a
    res = np.concatenate([out_rgb, out_a * 255.0], axis=-1)
    return np.clip(res, 0, 255).astype(np.uint8)


def paint_socket_cap(
    canvas: np.ndarray,
    center: tuple[float, float],
    radius: float,
    fill_rgb: tuple[int, int, int],
    rim_rgb: tuple[int, int, int],
    rim_px: int = 2,
) -> np.ndarray:
    h, w = canvas.shape[:2]
    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    cx, cy = center
    r = radius
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(*rim_rgb, 255))
    ri = max(1.0, r - rim_px)
    d.ellipse([cx - ri, cy - ri, cx + ri, cy + ri], fill=(*fill_rgb, 255))
    return composite_under(canvas, np.array(layer))


def build_clean_circular_wheel_template(src: np.ndarray, cx: float, cy: float, r: float) -> np.ndarray:
    """Restore a 100% seamless 360-degree true-circular spoked railway wheel."""
    h, w = src.shape[:2]
    half = int(math.ceil(r)) + 10
    x0, y0 = int(round(cx)) - half, int(round(cy)) - half
    box = np.zeros((2 * half, 2 * half, 4), dtype=np.uint8)
    sx0, sy0 = max(0, x0), max(0, y0)
    sx1, sy1 = min(w, x0 + 2 * half), min(h, y0 + 2 * half)
    box[sy0 - y0 : sy1 - y0, sx0 - x0 : sx1 - x0] = src[sy0:sy1, sx0:sx1]

    yy, xx = np.mgrid[0 : 2 * half, 0 : 2 * half].astype(np.float32)
    lx = xx - half
    ly = yy - half
    dist = np.sqrt(lx * lx + ly * ly)

    bot = box[half:, :, :].copy()
    full = np.concatenate([bot[::-1, :, :], bot], axis=0)
    hub_img = Image.fromarray(full, "RGBA")
    hd = ImageDraw.Draw(hub_img)
    for deg in (0, 45, 90, 135, 180, 225, 270, 315):
        ang = math.radians(deg)
        p0 = (half + 12 * math.cos(ang), half + 12 * math.sin(ang))
        p1 = (half + 60 * math.cos(ang), half + 60 * math.sin(ang))
        hd.line([p0, p1], fill=(32, 34, 34, 255), width=14)
        hd.line([p0, p1], fill=(76, 78, 72, 255), width=8)
    outer_ring = cv2.GaussianBlur((dist >= 54.0).astype(np.float32), (5, 5), 0)[..., None]
    merged = np.array(hub_img, dtype=np.float32) * (1.0 - outer_ring) + full.astype(np.float32) * outer_ring
    merged_img = Image.fromarray(np.clip(merged, 0, 255).astype(np.uint8), "RGBA")
    md = ImageDraw.Draw(merged_img)
    md.ellipse([half - 18, half - 18, half + 18, half + 18], fill=(30, 32, 32, 255))
    md.ellipse([half - 14, half - 14, half + 14, half + 14], fill=(82, 84, 78, 255))
    md.ellipse([half - 6, half - 6, half + 6, half + 6], fill=(122, 118, 96, 255))
    circ = np.array(merged_img, dtype=np.float32)

    clip_a = np.clip((r + 1.5 - dist) / 2.2, 0.0, 1.0)
    circ[..., 3] *= clip_a
    circ[circ[..., 3] < 4.0, :] = 0.0
    return np.clip(circ, 0, 255).astype(np.uint8)


def place_circular_wheel(
    shape: tuple[int, int],
    circ_template: np.ndarray,
    cx: float,
    cy: float,
    scale_f: float = 1.0,
    brightness: float = 1.0,
) -> np.ndarray:
    h, w = shape
    nh = max(8, int(round(circ_template.shape[0] * scale_f)))
    nw = max(8, int(round(circ_template.shape[1] * scale_f)))
    scaled = np.array(Image.fromarray(circ_template, "RGBA").resize((nw, nh), Image.LANCZOS), dtype=np.float32)
    if brightness < 0.999:
        scaled[..., :3] *= brightness
    scaled_u8 = np.clip(scaled, 0, 255).astype(np.uint8)
    out = np.zeros((h, w, 4), dtype=np.uint8)
    ox0 = int(round(cx - nw / 2.0))
    oy0 = int(round(cy - nh / 2.0))
    csx0, csy0 = max(0, -ox0), max(0, -oy0)
    odx0, ody0 = max(0, ox0), max(0, oy0)
    ew = min(w - odx0, nw - csx0)
    eh = min(h - ody0, nh - csy0)
    if ew > 0 and eh > 0:
        out[ody0 : ody0 + eh, odx0 : odx0 + ew] = scaled_u8[csy0 : csy0 + eh, csx0 : csx0 + ew]
    return out


def save_part(name: str, rgba_full: np.ndarray, meta: dict, pad: int = 6) -> None:
    al = rgba_full[..., 3]
    ys, xs = np.where(al > 4)
    if len(xs) == 0:
        raise RuntimeError(f"Empty part: {name}")
    h, w = al.shape
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(w, int(xs.max()) + 1 + pad)
    y1 = min(h, int(ys.max()) + 1 + pad)
    crop = rgba_full[y0:y1, x0:x1]
    Image.fromarray(crop, "RGBA").save(PARTS / f"{name}.png")
    meta[name] = {"x": x0, "y": y0, "w": int(x1 - x0), "h": int(y1 - y0)}
    print(f"  {name:22s}: ({x0:4d},{y0:4d}) {x1-x0:4d}x{y1-y0:4d}")


def save_part_at(name: str, crop: np.ndarray, ox: int, oy: int, meta: dict, pad: int = 6) -> None:
    al = crop[..., 3]
    ys, xs = np.where(al > 4)
    if len(xs) == 0:
        raise RuntimeError(f"Empty part: {name}")
    h, w = al.shape
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(w, int(xs.max()) + 1 + pad)
    y1 = min(h, int(ys.max()) + 1 + pad)
    sub = crop[y0:y1, x0:x1]
    Image.fromarray(sub, "RGBA").save(PARTS / f"{name}.png")
    meta[name] = {"x": ox + x0, "y": oy + y0, "w": int(x1 - x0), "h": int(y1 - y0)}
    print(f"  {name:22s}: ({ox+x0:4d},{oy+y0:4d}) {x1-x0:4d}x{y1-y0:4d}")


def make_gauge_needle(shape: tuple[int, int], cx: float, cy: float) -> np.ndarray:
    """Crisp hand-painted crimson-iron pressure gauge needle pointing UP (12 o'clock) at rest."""
    h, w = shape
    ss = 2
    img = Image.new("RGBA", (w * ss, h * ss), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    lcx, lcy = cx * ss, cy * ss
    # Dark outline + crimson-rust needle + brass hub pivot cap
    d.polygon([
        (lcx - 3.6, lcy + 9.0),
        (lcx - 1.8, lcy - 34.0),
        (lcx + 1.8, lcy - 34.0),
        (lcx + 3.6, lcy + 9.0),
    ], fill=(42, 20, 18, 255))
    d.polygon([
        (lcx - 2.0, lcy + 6.5),
        (lcx - 0.9, lcy - 31.0),
        (lcx + 0.9, lcy - 31.0),
        (lcx + 2.0, lcy + 6.5),
    ], fill=(172, 46, 38, 255))
    d.ellipse([lcx - 7.5, lcy - 7.5, lcx + 7.5, lcy + 7.5], fill=(40, 28, 18, 255))
    d.ellipse([lcx - 5.2, lcy - 5.2, lcx + 5.2, lcy + 5.2], fill=(166, 138, 78, 255))
    down = img.resize((w, h), Image.LANCZOS)
    return np.array(down, dtype=np.uint8)


def make_lens_dimmer(shape: tuple[int, int], cx: float, cy: float, rx: float, ry: float) -> np.ndarray:
    h, w = shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dx = (xx - cx) / rx
    dy = (yy - cy) / ry
    d = np.sqrt(dx * dx + dy * dy)
    al = np.clip((1.0 - d) / 0.16, 0.0, 1.0) * 226.0
    out = np.zeros((h, w, 4), dtype=np.float32)
    out[..., 0] = 18.0
    out[..., 1] = 22.0
    out[..., 2] = 26.0
    out[..., 3] = al
    out[out[..., 3] < 3.0, :] = 0.0
    return out.astype(np.uint8)


def make_radial_lens_glow(
    shape: tuple[int, int],
    cx: float,
    cy: float,
    rx: float,
    ry: float,
    core_rgb: tuple[int, int, int],
    outer_rgb: tuple[int, int, int],
) -> np.ndarray:
    h, w = shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dx = (xx - cx) / rx
    dy = (yy - cy) / ry
    d = np.sqrt(dx * dx + dy * dy)
    halo = np.clip(1.0 - d, 0.0, 1.0) ** 1.65
    core = np.clip(1.0 - d * 1.75, 0.0, 1.0) ** 2.1
    out = np.zeros((h, w, 4), dtype=np.float32)
    for c in range(3):
        out[..., c] = outer_rgb[c] * (1.0 - core) + core_rgb[c] * core
    out[..., 3] = np.clip((halo * 0.88 + core * 0.36) * 255.0, 0, 255)
    out[out[..., 3] < 3.0, :] = 0.0
    return out.astype(np.uint8)


def make_fresnel_lens_flare(
    shape: tuple[int, int],
    cx: float,
    cy: float,
    core_rgb: tuple[int, int, int],
    tint_rgb: tuple[int, int, int],
) -> np.ndarray:
    """Authentic optical anamorphic Fresnel railway glass flare (ZERO clipart 8-point star!)."""
    h, w = shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dx = xx - cx
    dy = yy - cy
    # Sleek horizontal anamorphic railway signal lens streak + subtle vertical glass glint + soft radial bloom
    horiz = np.exp(-(dx * dx) / (2.0 * 88.0 * 88.0)) * np.exp(-(dy * dy) / (2.0 * 9.5 * 9.5))
    vert = np.exp(-(dx * dx) / (2.0 * 11.0 * 11.0)) * np.exp(-(dy * dy) / (2.0 * 44.0 * 44.0)) * 0.42
    bloom = np.exp(-(dx * dx + dy * dy) / (2.0 * 46.0 * 46.0)) * 0.78
    core = np.exp(-(dx * dx + dy * dy) / (2.0 * 18.0 * 18.0)) * 0.92
    energy = np.clip(horiz * 0.92 + vert + bloom, 0.0, 1.0)
    mix = np.clip(core + horiz * 0.45, 0.0, 1.0)
    out = np.zeros((h, w, 4), dtype=np.float32)
    for c in range(3):
        out[..., c] = tint_rgb[c] * (1.0 - mix) + core_rgb[c] * mix
    out[..., 3] = np.clip(energy * 240.0, 0, 255)
    out[out[..., 3] < 3.0, :] = 0.0
    return out.astype(np.uint8)


def make_headlight_beam(
    shape: tuple[int, int],
    ox: float,
    oy: float,
    length: float,
    spread_deg: float,
    angle_deg: float,
    core_rgb: tuple[int, int, int],
    edge_rgb: tuple[int, int, int],
) -> np.ndarray:
    h, w = shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dx = xx - ox
    dy = yy - oy
    rad = math.radians(angle_deg)
    ca, sa = math.cos(rad), math.sin(rad)
    along = dx * ca + dy * sa
    perp = -dx * sa + dy * ca
    u = np.clip(along / length, 0.0, 1.0)
    half_w = 30.0 + along * math.tan(math.radians(spread_deg))
    valid = (along > -12.0) & (along < length)
    radial = np.clip(1.0 - np.abs(perp) / np.maximum(half_w, 1.0), 0.0, 1.0) ** 1.65
    axial = np.clip((along + 12.0) / 30.0, 0.0, 1.0) * ((1.0 - u) ** 1.45)
    streak = 0.88 + 0.12 * np.sin((perp / np.maximum(half_w, 1.0)) * math.pi * 2.5)
    alpha = np.where(valid, radial * axial * streak * 212.0, 0.0)
    mix = np.clip((1.0 - u) * radial, 0.0, 1.0)
    out = np.zeros((h, w, 4), dtype=np.float32)
    for c in range(3):
        out[..., c] = edge_rgb[c] * (1.0 - mix) + core_rgb[c] * mix
    out[..., 3] = np.clip(alpha, 0, 255)
    out[out[..., 3] < 3.0, :] = 0.0
    return out.astype(np.uint8)


def make_painterly_wave_ring(
    mx: float,
    my: float,
    inner_rgb: tuple[int, int, int],
    outer_rgb: tuple[int, int, int],
    arc_r: float = 54.0,
    arc_h: float = 94.0,
    thick: float = 18.0,
) -> tuple[np.ndarray, int, int]:
    """Organic hand-brushed gouache acoustic pressure ripple with trailing mist wisp
    (ZERO crisp geometric vector crescent!)."""
    bw, bh = 180, 276
    ss = 2
    ox = int(round(mx - bw + 32))
    oy = int(round(my - bh / 2.0))
    img = Image.new("RGBA", (bw * ss, bh * ss), (0, 0, 0, 0))
    lmx, lmy = (mx - ox) * ss, (my - oy) * ss

    # Three organic feathered layers: wide atmospheric mist wake + broken gouache mid-band + soft inner pressure lip
    for layer_t, r_off, rgb, alpha, blur_r, wobble_f in [
        (thick * 1.95, -5.0, outer_rgb, 118, 8.0, 0.16),
        (thick * 1.05, 0.0, outer_rgb, 168, 4.2, 0.11),
        (thick * 0.48, 2.0, inner_rgb, 212, 2.2, 0.07),
    ]:
        tmp = Image.new("RGBA", (bw * ss, bh * ss), (0, 0, 0, 0))
        td = ImageDraw.Draw(tmp)
        pts_o, pts_i = [], []
        steps = 44
        for k in range(steps + 1):
            u = k / steps
            ang = math.radians(180.0 - 58.0 + 116.0 * u)
            # Subtle hand-painted brushstroke width irregularity
            brush_mod = 1.0 + wobble_f * math.sin(u * math.pi * 7.0 + r_off) + 0.06 * math.cos(u * math.pi * 11.0)
            cx0 = lmx + (arc_r + r_off) * ss * math.cos(ang)
            cy0 = lmy + arc_h * ss * math.sin(ang)
            taper = (math.sin(math.pi * u) ** 0.92) * brush_mod
            wl = layer_t * ss * taper
            pts_o.append((cx0 + wl * 0.52 * math.cos(ang), cy0 + wl * 0.52 * math.sin(ang)))
            pts_i.append((cx0 - wl * 0.85 * math.cos(ang), cy0 - wl * 0.85 * math.sin(ang)))
        td.polygon(pts_o + list(reversed(pts_i)), fill=(*rgb, alpha))
        tmp = tmp.filter(ImageFilter.GaussianBlur(radius=blur_r))
        img.alpha_composite(tmp)

    down = img.resize((bw, bh), Image.LANCZOS)
    return np.array(down, dtype=np.uint8), ox, oy


def make_horn_mist_cone(
    mx: float,
    my: float,
    core_rgb: tuple[int, int, int],
    edge_rgb: tuple[int, int, int],
) -> tuple[np.ndarray, int, int]:
    """Soft pressurized air/steam burst cone erupting directly from the flared antique-brass foghorn bell."""
    bw, bh = 230, 190
    ox = int(round(mx - bw + 20))
    oy = int(round(my - bh / 2.0))
    yy, xx = np.mgrid[0:bh, 0:bw].astype(np.float32)
    dx = (mx - ox) - xx
    dy = yy - (my - oy)
    u = np.clip(dx / 200.0, 0.0, 1.0)
    half_w = 24.0 + dx * 0.34
    valid = (dx > -4.0) & (dx < 200.0)
    radial = np.clip(1.0 - np.abs(dy) / np.maximum(half_w, 1.0), 0.0, 1.0) ** 1.5
    axial = np.clip((dx + 4.0) / 18.0, 0.0, 1.0) * ((1.0 - u) ** 1.45)
    # Soft organic mist wisps (no sharp triangle clipart!)
    wisp = 0.76 + 0.24 * np.sin(dy * 0.16 + u * 5.0) * np.cos(dx * 0.07)
    al = np.where(valid, radial * axial * wisp * 195.0, 0.0)
    mix = np.clip((1.0 - u) * radial * 1.15, 0.0, 1.0)
    out = np.zeros((bh, bw, 4), dtype=np.float32)
    for c in range(3):
        out[..., c] = edge_rgb[c] * (1.0 - mix) + core_rgb[c] * mix
    out[..., 3] = np.clip(al, 0, 255)
    out[out[..., 3] < 3.0, :] = 0.0
    return out.astype(np.uint8), ox, oy


def make_fine_plasma_arc(
    shape: tuple[int, int],
    x0: float,
    y0: float,
    x1: float,
    y1: float,
    variant: int,
) -> np.ndarray:
    """Delicate forked electric relay filament jumping between brass ceramic insulator tips
    (ZERO chunky MS-Paint zigzag or floating round dots!)."""
    h, w = shape
    ss = 2
    img = Image.new("RGBA", (w * ss, h * ss), (0, 0, 0, 0))
    if variant == 0:
        main_pts = [(x0, y0), (x0 + 11, y0 - 9), (x0 + 24, y0 - 3), (x0 + 39, y0 - 14), (x0 + 55, y0 - 6), (x0 + 67, y0 - 11), (x1, y1)]
        branch1 = [(x0 + 24, y0 - 3), (x0 + 33, y0 + 5), (x0 + 44, y0 + 3)]
        branch2 = [(x0 + 39, y0 - 14), (x0 + 47, y0 - 22), (x0 + 55, y0 - 20)]
    else:
        main_pts = [(x0, y0), (x0 + 12, y0 - 4), (x0 + 25, y0 - 15), (x0 + 38, y0 - 5), (x0 + 52, y0 - 13), (x0 + 65, y0 - 2), (x1, y1)]
        branch1 = [(x0 + 25, y0 - 15), (x0 + 32, y0 - 23), (x0 + 42, y0 - 21)]
        branch2 = [(x0 + 52, y0 - 13), (x0 + 60, y0 - 21), (x0 + 67, y0 - 18)]

    halo = Image.new("RGBA", (w * ss, h * ss), (0, 0, 0, 0))
    hd = ImageDraw.Draw(halo)
    m_ss = [(x * ss, y * ss) for x, y in main_pts]
    b1_ss = [(x * ss, y * ss) for x, y in branch1]
    b2_ss = [(x * ss, y * ss) for x, y in branch2]
    hd.line(m_ss, fill=(134, 224, 255, 185), width=7)
    hd.line(b1_ss, fill=(255, 206, 128, 150), width=4)
    hd.line(b2_ss, fill=(142, 226, 255, 145), width=4)
    for sx, sy in [(x0, y0), (x1, y1)]:
        hd.ellipse([(sx - 6) * ss, (sy - 6) * ss, (sx + 6) * ss, (sy + 6) * ss], fill=(176, 236, 255, 165))
    halo = halo.filter(ImageFilter.GaussianBlur(radius=4.5))
    img.alpha_composite(halo)

    cd = ImageDraw.Draw(img)
    cd.line(m_ss, fill=(248, 254, 255, 250), width=2)
    cd.line(b1_ss, fill=(255, 242, 204, 205), width=2)
    cd.line(b2_ss, fill=(224, 248, 255, 195), width=1)
    for sx, sy in [(x0, y0), (x1, y1)]:
        cd.ellipse([(sx - 2.0) * ss, (sy - 2.0) * ss, (sx + 2.0) * ss, (sy + 2.0) * ss], fill=(255, 255, 248, 250))

    return np.array(img.resize((w, h), Image.LANCZOS), dtype=np.uint8)


def make_fine_rail_sparks_left(shape: tuple[int, int], cx: float, cy: float) -> np.ndarray:
    """Fine motion-blurred glowing steel-rail friction spark needles whipping LEFTWARD (-X) — ZERO vector clipart!"""
    h, w = shape
    ss = 2
    lw, lh = 220 * ss, 110 * ss
    ox, oy = cx - 196.0, cy - 76.0
    img = Image.new("RGBA", (lw, lh), (0, 0, 0, 0))
    lcx, lcy = (cx - ox) * ss, (cy - oy) * ss

    # Warm orange-gold ember glow bed right at wheel-rail contact point
    bed = Image.new("RGBA", (lw, lh), (0, 0, 0, 0))
    bd = ImageDraw.Draw(bed)
    bd.ellipse([lcx - 36, lcy - 18, lcx + 12, lcy + 14], fill=(255, 176, 72, 165))
    # Tapered needle spark trails of varied angles & lengths
    needles = [
        ((0, 0), (-58, -22), 3.6, (255, 246, 204, 245)),
        ((-4, 2), (-106, -15), 3.2, (255, 204, 108, 225)),
        ((-10, 4), (-148, -5), 2.8, (242, 146, 62, 195)),
        ((-2, -2), (-42, -36), 2.6, (255, 250, 220, 235)),
        ((-16, -2), (-86, -32), 2.4, (255, 224, 142, 205)),
        ((-32, 1), (-126, -24), 2.0, (250, 178, 86, 178)),
        ((-54, -8), (-166, -16), 1.8, (238, 134, 54, 148)),
        ((-12, 3), (-72, -6), 2.6, (255, 236, 168, 215)),
    ]
    for (x0, y0), (x1, y1), tw, col in needles:
        ax0, ay0 = lcx + x0 * ss, lcy + y0 * ss
        ax1, ay1 = lcx + x1 * ss, lcy + y1 * ss
        dx, dy = ax1 - ax0, ay1 - ay0
        ln = max(1.0, math.hypot(dx, dy))
        nx, ny = -dy / ln, dx / ln
        bws = tw * ss
        bd.polygon([(ax0 + nx * bws, ay0 + ny * bws), (ax1, ay1), (ax0 - nx * bws, ay0 - ny * bws)], fill=col)

    glow = bed.filter(ImageFilter.GaussianBlur(radius=3.2))
    img.alpha_composite(glow)
    # Crisp bright white-gold core needles on top
    cd = ImageDraw.Draw(img)
    for (x0, y0), (x1, y1), tw, col in needles[:5]:
        ax0, ay0 = lcx + x0 * ss, lcy + y0 * ss
        ax1, ay1 = lcx + (x0 + (x1 - x0) * 0.78) * ss, lcy + (y0 + (y1 - y0) * 0.78) * ss
        cd.line([(ax0, ay0), (ax1, ay1)], fill=(255, 252, 232, 240), width=max(1, int(tw * 0.8)))

    down = img.resize((220, 110), Image.LANCZOS)
    out = np.zeros((h, w, 4), dtype=np.uint8)
    ix, iy = max(0, int(round(ox))), max(0, int(round(oy)))
    arr = np.array(down)
    ew = min(w - ix, arr.shape[1])
    eh = min(h - iy, arr.shape[0])
    if ew > 0 and eh > 0:
        out[iy : iy + eh, ix : ix + ew] = arr[:eh, :ew]
    return out


def make_burnout_smoke(shape: tuple[int, int], cx: float, cy: float) -> np.ndarray:
    """Rich layered painterly charcoal-ochre electrical burnout smoke with subtle warm ember base for `die`."""
    h, w = shape
    ss = 2
    pw, ph = 220, 190
    img = Image.new("RGBA", (pw * ss, ph * ss), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    puffs = [
        (124, 146, 30, 22, (74, 52, 42, 208)),
        (108, 120, 38, 30, (44, 46, 52, 218)),
        (86, 86, 46, 34, (52, 56, 64, 198)),
        (64, 54, 38, 28, (64, 70, 78, 152)),
        (128, 96, 30, 24, (74, 78, 86, 168)),
        (98, 66, 32, 22, (88, 92, 98, 142)),
        (118, 140, 16, 12, (198, 108, 48, 118)),
    ]
    for bx, by, rx, ry, col in puffs:
        d.ellipse([(bx - rx) * ss, (by - ry) * ss, (bx + rx) * ss, (by + ry) * ss], fill=col)
    img = img.filter(ImageFilter.GaussianBlur(radius=8.5))
    down = img.resize((pw, ph), Image.LANCZOS)
    out = np.zeros((h, w, 4), dtype=np.uint8)
    ox, oy = int(round(cx - 122)), int(round(cy - 156))
    arr = np.array(down)
    sx0, sy0 = max(0, -ox), max(0, -oy)
    dx0, dy0 = max(0, ox), max(0, oy)
    ew = min(w - dx0, arr.shape[1] - sx0)
    eh = min(h - dy0, arr.shape[0] - sy0)
    if ew > 0 and eh > 0:
        out[dy0 : dy0 + eh, dx0 : dx0 + ew] = arr[sy0 : sy0 + eh, sx0 : sx0 + ew]
    return out


def main() -> None:
    for old in PARTS.glob("*.png"):
        old.unlink()

    src = np.array(Image.open(SRC_PATH).convert("RGBA"))
    H, W = src.shape[:2]
    sh = (H, W)
    print(f"Loaded V3 Parallel Signal Carriage {SRC_PATH.name}: {W}x{H}")

    iron_fill = (68, 72, 76)
    iron_rim = (28, 30, 34)
    brass_fill = (146, 122, 68)
    brass_rim = (54, 42, 24)

    # 1. Spotless 360-degree true-circular spoked railway wheels
    wheel_tmpl = build_clean_circular_wheel_template(src, 266.0, 860.0, 80.0)
    p_wheel_l = place_circular_wheel(sh, wheel_tmpl, 266.0, 860.0, scale_f=1.00, brightness=1.00)
    p_wheel_r = place_circular_wheel(sh, wheel_tmpl, 752.0, 860.0, scale_f=1.00, brightness=1.00)
    p_far_wheel_l = place_circular_wheel(sh, wheel_tmpl, 298.0, 850.0, scale_f=0.90, brightness=0.46)
    p_far_wheel_r = place_circular_wheel(sh, wheel_tmpl, 720.0, 850.0, scale_f=0.90, brightness=0.46)

    # 2. Foreground Leaf-Spring Axle-Box Brackets
    m_axle_l = poly_mask(sh, [
        (194, 808), (336, 808), (336, 834), (314, 846), (294, 892), (238, 892), (218, 846), (194, 834),
    ])
    m_axle_r = poly_mask(sh, [
        (680, 808), (824, 808), (824, 834), (800, 846), (780, 892), (724, 892), (704, 846), (680, 834),
    ])
    p_axle_l = extract_layer(src, m_axle_l, feather=3)
    p_axle_r = extract_layer(src, m_axle_r, feather=3)

    # 3. SPLIT ARTICULATED FOGHORN: Pure Iron A-Frame Trunnion Pedestal (`horn_mount`, ZERO brass chunks!)
    #    + Full Swivel/Recoil Brass Barrel (`horn_barrel`) cleanly seated behind the iron yoke!
    m_horn_mount = poly_mask(sh, [
        (265, 497), (282, 497), (286, 508), (291, 535), (306, 548), (240, 548), (255, 535), (261, 508),
    ])
    p_horn_mount = extract_layer(src, m_horn_mount, feather=3)
    p_horn_mount = paint_socket_cap(p_horn_mount, (274, 505), 9, iron_fill, iron_rim, rim_px=2)

    m_horn_barrel = poly_mask(sh, [
        (104, 422), (344, 428), (344, 524), (296, 522), (286, 504), (262, 504), (252, 522), (170, 554), (104, 554),
    ])
    p_horn_barrel = extract_layer(src, m_horn_barrel, feather=3)
    p_horn_barrel = paint_socket_cap(p_horn_barrel, (274, 501), 11, brass_fill, brass_rim, rim_px=2)

    # 4. Contoured Silhouette Hanging Bulkhead Cage Lantern (`deck_lantern` — ZERO rectangular wall tile!)
    m_lantern = poly_mask(sh, [
        (745, 535), (761, 535), (764, 548), (771, 560), (772, 570), (770, 606),
        (764, 617), (753, 622), (742, 617), (736, 606), (734, 570), (735, 560), (742, 548),
    ])
    p_lantern = extract_layer(src, m_lantern, feather=3)

    # 5. Live Animated Analog Pressure Gauge Needle (`gauge_needle` pivoted at dial center 691, 571!)
    p_needle = make_gauge_needle(sh, 691.0, 571.0)

    # 6. Center Rooftop Signal Pedestal Post (base 500, 542 -> top collar 500, 452)
    m_post = poly_mask(sh, [
        (456, 446), (546, 446), (546, 548), (456, 548),
    ])
    p_post = extract_layer(src, m_post, feather=3)
    p_post = paint_socket_cap(p_post, (500, 542), 20, iron_fill, iron_rim, rim_px=2)
    p_post = paint_socket_cap(p_post, (500, 452), 20, iron_fill, iron_rim, rim_px=2)

    # 7. Hero Vertical Red-over-Green Traffic-Light Box Head (pivot 500, 452)
    m_head = poly_mask(sh, [
        (366, 86), (610, 86), (610, 458), (366, 458),
    ])
    p_head = extract_layer(src, m_head, feather=3)
    p_head = paint_socket_cap(p_head, (500, 452), 22, iron_fill, iron_rim, rim_px=2)

    # 8. Main Non-Locomotive Flatbed Signal Carriage Hull (clean backfill behind hanging lantern & gauge needle!)
    m_body = np.full(sh, 255, dtype=np.uint8)
    m_body = cv2.bitwise_and(m_body, cv2.bitwise_not(poly_mask(sh, [(358, 0), (618, 0), (618, 540), (358, 540)])))
    m_body = cv2.bitwise_and(m_body, cv2.bitwise_not(poly_mask(sh, [
        (100, 410), (348, 410), (348, 536), (100, 548),
    ])))
    m_body = cv2.bitwise_and(m_body, cv2.bitwise_not(ellipse_mask(sh, 266.0, 860.0, 88.0, 88.0)))
    m_body = cv2.bitwise_and(m_body, cv2.bitwise_not(ellipse_mask(sh, 752.0, 860.0, 88.0, 88.0)))
    m_body = cv2.bitwise_and(m_body, cv2.bitwise_not(ellipse_mask(sh, 298.0, 850.0, 78.0, 78.0)))
    m_body = cv2.bitwise_and(m_body, cv2.bitwise_not(ellipse_mask(sh, 720.0, 850.0, 78.0, 78.0)))
    m_body = cv2.bitwise_or(m_body, poly_mask(sh, [(45, 720), (975, 720), (975, 816), (45, 816)]))
    p_body = extract_layer(src, m_body, feather=3)

    # Cleanly repaint feathered matte-slate cabinet plate behind `deck_lantern` (so swinging lantern reveals authentic
    # weathered iron cabinet door with ZERO rectangular seam or ghost lantern!)
    # AND cleanly erase the static needle from the cream dial face (preserving red danger arc & ticks!)
    body_f = p_body.astype(np.float32)
    plate_fill = np.zeros_like(body_f)
    for py in range(542, 624):
        frac = (py - 542) / 82.0
        # Weathered iron cabinet vertical tone matching v3_subparts_zoom.png Panel 2
        plate_fill[py, 730:778, 0] = 66.0 - 12.0 * frac
        plate_fill[py, 730:778, 1] = 71.0 - 12.0 * frac
        plate_fill[py, 730:778, 2] = 75.0 - 11.0 * frac
        plate_fill[py, 730:778, 3] = 255.0
    m_lantern_bg = cv2.dilate(m_lantern, np.ones((7, 7), np.uint8), iterations=1)
    bg_blend = cv2.GaussianBlur(m_lantern_bg.astype(np.float32) / 255.0, (9, 9), 0)[..., None]
    body_f[..., :3] = body_f[..., :3] * (1.0 - bg_blend) + plate_fill[..., :3] * bg_blend
    body_img = Image.fromarray(np.clip(body_f, 0, 255).astype(np.uint8), "RGBA")
    bd = ImageDraw.Draw(body_img)
    # Subtle mounted iron wall hook at (753, 540)
    bd.ellipse([746, 534, 760, 548], fill=(38, 30, 22, 255))
    bd.ellipse([749, 537, 757, 545], fill=(118, 96, 58, 255))
    # Clean warm parchment cream center inside pressure dial face (r=15 at 691,571 — keeps outer ticks & red zone 100% intact!)
    bd.ellipse([691 - 15, 571 - 15, 691 + 15, 571 + 15], fill=(214, 200, 166, 255))
    bd.polygon([(693, 567), (706, 553), (710, 557), (697, 571)], fill=(214, 200, 166, 255))
    p_body = np.array(body_img, dtype=np.uint8)

    # ------------------------------------------------------------------
    # 9. Hand-Brushed Painterly STS2 VFX (ZERO Vector Clipart!)
    # ------------------------------------------------------------------
    red_cx, red_cy = 468.0, 212.0
    green_cx, green_cy = 468.0, 362.0
    horn_mx, horn_my = 132.0, 486.0

    dim_red = make_lens_dimmer(sh, red_cx, red_cy, 48.0, 56.0)
    dim_green = make_lens_dimmer(sh, green_cx, green_cy, 48.0, 56.0)

    vfx_lens_red = make_radial_lens_glow(sh, red_cx, red_cy, 88.0, 96.0, (255, 224, 206), (252, 38, 48))
    vfx_lens_green = make_radial_lens_glow(sh, green_cx, green_cy, 88.0, 96.0, (212, 255, 232), (24, 242, 148))

    vfx_beam_red = make_headlight_beam(sh, red_cx - 14, red_cy, 420.0, 22.0, 183.0, (255, 204, 178), (244, 36, 46))
    vfx_beam_green = make_headlight_beam(sh, green_cx - 14, green_cy, 420.0, 22.0, 183.0, (190, 255, 228), (22, 208, 134))

    # Optical anamorphic Fresnel railway glass flares (replaces clipart 8-point stars!)
    vfx_flare_red = make_fresnel_lens_flare(sh, red_cx, red_cy, (255, 244, 232), (252, 68, 56))
    vfx_flare_green = make_fresnel_lens_flare(sh, green_cx, green_cy, (238, 255, 246), (42, 242, 162))

    # Warm amber glow parented to the swinging hanging cage lantern
    vfx_lantern_glow = make_radial_lens_glow(sh, 753.0, 586.0, 56.0, 66.0, (255, 238, 176), (248, 148, 44))

    # 2 alternating delicate plasma relay filaments leaping across twin ceramic insulator caps (672,466) <-> (750,466)
    vfx_arc_a = make_fine_plasma_arc(sh, 672.0, 466.0, 750.0, 466.0, variant=0)
    vfx_arc_b = make_fine_plasma_arc(sh, 672.0, 466.0, 750.0, 466.0, variant=1)

    # Staggered painterly travelling acoustic waves + pressurized horn mist cone!
    vfx_wave_g1 = make_painterly_wave_ring(horn_mx, horn_my, (218, 255, 236), (34, 212, 142), arc_r=44.0, arc_h=78.0, thick=14.0)
    vfx_wave_g2 = make_painterly_wave_ring(horn_mx, horn_my, (186, 252, 224), (24, 178, 128), arc_r=54.0, arc_h=94.0, thick=16.0)
    vfx_wave_r1 = make_painterly_wave_ring(horn_mx, horn_my, (255, 234, 182), (246, 92, 42), arc_r=46.0, arc_h=82.0, thick=15.0)
    vfx_wave_r2 = make_painterly_wave_ring(horn_mx, horn_my, (255, 182, 112), (222, 38, 44), arc_r=58.0, arc_h=100.0, thick=17.0)
    vfx_mist_g = make_horn_mist_cone(horn_mx, horn_my, (226, 255, 240), (54, 218, 152))
    vfx_mist_r = make_horn_mist_cone(horn_mx, horn_my, (255, 238, 198), (248, 108, 52))

    # Fine motion-streaked steel-rail friction spark needles + burnout smoke for `die`
    vfx_sparks_l = make_fine_rail_sparks_left(sh, 256.0, 936.0)
    vfx_sparks_r = make_fine_rail_sparks_left(sh, 742.0, 936.0)
    vfx_smoke = make_burnout_smoke(sh, 710.0, 488.0)

    meta: dict[str, dict] = {}
    parts = [
        ("far_wheel_l", p_far_wheel_l),
        ("far_wheel_r", p_far_wheel_r),
        ("wheel_l", p_wheel_l),
        ("wheel_r", p_wheel_r),
        ("carriage_body", p_body),
        ("axle_box_l", p_axle_l),
        ("axle_box_r", p_axle_r),
        ("gauge_needle", p_needle),
        ("deck_lantern", p_lantern),
        ("lantern_warm_glow", vfx_lantern_glow),
        ("smoke_burnout", vfx_smoke),
        ("arc_a", vfx_arc_a),
        ("arc_b", vfx_arc_b),
        ("horn_barrel", p_horn_barrel),
        ("horn_mount", p_horn_mount),
        ("signal_post", p_post),
        ("traffic_light_head", p_head),
        ("dim_red_lens", dim_red),
        ("dim_green_lens", dim_green),
        ("lens_green_glow", vfx_lens_green),
        ("lens_red_glow", vfx_lens_red),
        ("beam_green", vfx_beam_green),
        ("beam_red", vfx_beam_red),
        ("flare_red", vfx_flare_red),
        ("flare_green", vfx_flare_green),
        ("horn_mist_green", vfx_mist_g),
        ("horn_mist_red", vfx_mist_r),
        ("horn_wave_g1", vfx_wave_g1),
        ("horn_wave_g2", vfx_wave_g2),
        ("horn_wave_r1", vfx_wave_r1),
        ("horn_wave_r2", vfx_wave_r2),
        ("rail_sparks_l", vfx_sparks_l),
        ("rail_sparks_r", vfx_sparks_r),
    ]
    print("Saving V3 Parallel Signal Carriage parts:")
    for pname, item in parts:
        if isinstance(item, tuple):
            save_part_at(pname, item[0], item[1], item[2], meta)
        else:
            save_part(pname, item, meta)

    (PARTS / "meta.json").write_text(json.dumps(meta, indent=2), encoding="utf-8")

    cols = 6
    cell = 220
    rows = math.ceil(len(parts) / cols)
    board = Image.new("RGBA", (cols * cell, rows * cell), (28, 34, 48, 255))
    bd = ImageDraw.Draw(board)
    for idx, (pname, _) in enumerate(parts):
        im = Image.open(PARTS / f"{pname}.png").convert("RGBA")
        sc = min((cell - 28) / max(1, im.width), (cell - 40) / max(1, im.height))
        rw, rh = max(1, int(round(im.width * sc))), max(1, int(round(im.height * sc)))
        thumb = im.resize((rw, rh), Image.LANCZOS)
        gx, gy = (idx % cols) * cell, (idx // cols) * cell
        bd.rectangle([gx + 4, gy + 4, gx + cell - 4, gy + cell - 4], outline=(62, 74, 96, 255), width=1)
        board.alpha_composite(thumb, (gx + (cell - rw) // 2, gy + 10 + (cell - 36 - rh) // 2))
        bd.text((gx + 10, gy + cell - 22), pname, fill=(228, 236, 248, 255))
    board.save(HERE / "out/parts_board.png")
    print("Wrote V3 parts_board.png & meta.json")


if __name__ == "__main__":
    main()
