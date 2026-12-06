"""Extract clean, inpainted Spine 4.2 parts + procedural lineless matte-gouache VFX
for corsair_galleon (铁帆海盗船 / Ironclad Corsair).

Source: source_assets/monsters/corsair_galleon/corsair_ship_rgba.png (1234 x 723, sailing RIGHT).
Output: parts/<name>.png + parts/meta.json (coordinates in 1234 x 723 source space).
"""
from __future__ import annotations

import json
import math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
SRC = ROOT / 'source_assets/monsters/corsair_galleon/corsair_ship_rgba.png'
PARTS = HERE / 'parts'
TMP = HERE / 'tmp'
PARTS.mkdir(parents=True, exist_ok=True)
TMP.mkdir(parents=True, exist_ok=True)

RNG = np.random.default_rng(4243)


# ─────────────────────────────────────────────────────────────────────────────
# Helpers
# ─────────────────────────────────────────────────────────────────────────────

def poly_mask(h: int, w: int, pts: list[tuple[float, float]]) -> np.ndarray:
    m = np.zeros((h, w), dtype=np.uint8)
    cv2.fillPoly(m, [np.array(pts, dtype=np.int32)], 255)
    return m > 0


def feather_edge(mask_bool: np.ndarray, radius: float = 0.7) -> np.ndarray:
    m = mask_bool.astype(np.float32) * 255.0
    if radius > 0.0:
        m = cv2.GaussianBlur(m, (0, 0), radius)
    return np.clip(m / 255.0, 0.0, 1.0)


def punch_trapped_white(rgba: np.ndarray) -> np.ndarray:
    """Punch the tiny enclosed pure-white JPEG background holes inside rigging/crow's nests/bracket,
    leaving warm cream sails and pale aqua waterline foam completely untouched."""
    out = rgba.copy().astype(np.float32)
    h, w = out.shape[:2]
    rgb = out[..., :3]
    a = out[..., 3]
    lum = rgb.mean(2)
    chroma = rgb.max(2) - rgb.min(2)

    # Exact regions that contain trapped pure-white background triangles/slivers
    hole_boxes = [
        (30, 440, 52, 460),     # stern lantern bracket triangle
        (418, 98, 502, 146),    # aft crow's nest holes
        (728, 134, 812, 184),   # fore crow's nest holes
        (360, 155, 570, 192),   # aft yardarm <-> main sail scallop gaps
        (692, 256, 704, 268),   # fore pulley shackle inner ring
        (828, 214, 855, 232),   # fore yardarm <-> fore sail gap
        (376, 234, 392, 250),   # aft gaff spar <-> main sail gap
        (990, 486, 1012, 504),  # bowsprit <-> prow crest gap
        (1046, 474, 1064, 492), # prow horns notch
        (318, 44, 336, 56),     # aft pennant swallowtail notch tip
        (447, 22, 456, 49),     # aft pennant <-> mast crescent
        (757, 52, 769, 80),     # fore pennant <-> mast crescent
    ]
    kill = np.zeros((h, w), dtype=bool)
    for x0, y0, x1, y1 in hole_boxes:
        sub_l = lum[y0:y1, x0:x1]
        sub_c = chroma[y0:y1, x0:x1]
        sub_a = a[y0:y1, x0:x1]
        # True trapped white paper is very bright (>222) and low chroma (<24)
        k = (sub_a > 10) & (sub_l > 218) & (sub_c < 26)
        # Keep cream sail edge intact when chroma >= 18 and lum < 236
        k = k & ~((sub_c >= 16) & (sub_l < 238))
        kill[y0:y1, x0:x1] |= k

    # Softly de-fringe 1px anti-aliased border around punched white holes
    out[kill, 3] = 0.0
    out[kill, :3] = 0.0
    border = (cv2.dilate(kill.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0) & (~kill) & (out[..., 3] > 10)
    interior = (~kill) & (~border) & (out[..., 3] > 180)
    ys, xs = np.where(border)
    for y, x in zip(ys, xs):
        p = out[y, x, :3]
        pl = float(p.mean())
        pc = float(p.max() - p.min())
        if pl > 145.0 and pc < 36.0:
            y0, y1 = max(0, y - 3), min(h, y + 4)
            x0, x1 = max(0, x - 3), min(w, x + 4)
            sm = interior[y0:y1, x0:x1]
            fg = out[y0:y1, x0:x1, :3][sm].mean(0) if sm.any() else np.array([75.0, 65.0, 55.0])
            t = np.clip((248.0 - pl) / max(32.0, 248.0 - float(fg.mean())), 0.0, 1.0)
            out[y, x, 3] = min(out[y, x, 3], t * 255.0)
            out[y, x, :3] = fg
    out[out[..., 3] < 4, :3] = 0.0
    out[out[..., 3] < 4, 3] = 0.0
    return np.clip(out, 0, 255).astype(np.uint8)


def save_part(name: str, full_rgba: np.ndarray, meta: dict, pad: int = 2) -> None:
    """Crop full-canvas RGBA to tight bounding box (with small transparent pad) and record meta."""
    a = full_rgba[..., 3]
    ys, xs = np.where(a > 2)
    assert len(xs) > 0, f'Part {name} is completely empty!'
    h, w = full_rgba.shape[:2]
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(w, int(xs.max()) + pad + 1)
    y1 = min(h, int(ys.max()) + pad + 1)
    crop = full_rgba[y0:y1, x0:x1].copy()
    # Zero RGB of fully transparent pixels (atlas bleed fills clean edge later)
    crop[crop[..., 3] == 0, :3] = 0
    Image.fromarray(crop, 'RGBA').save(PARTS / f'{name}.png', optimize=True)
    meta[name] = {'x': int(x0), 'y': int(y0), 'w': int(x1 - x0), 'h': int(y1 - y0)}


def save_local_part(name: str, crop_rgba: np.ndarray, cx: float, cy: float, meta: dict) -> None:
    """Save a procedurally painted local RGBA canvas centered at source coord (cx, cy)."""
    a = crop_rgba[..., 3]
    ys, xs = np.where(a > 2)
    assert len(xs) > 0, f'Procedural part {name} is empty!'
    h, w = crop_rgba.shape[:2]
    ox = cx - w * 0.5
    oy = cy - h * 0.5
    x0 = max(0, int(xs.min()) - 2)
    y0 = max(0, int(ys.min()) - 2)
    x1 = min(w, int(xs.max()) + 3)
    y1 = min(h, int(ys.max()) + 3)
    crop = crop_rgba[y0:y1, x0:x1].copy()
    crop[crop[..., 3] == 0, :3] = 0
    Image.fromarray(crop, 'RGBA').save(PARTS / f'{name}.png', optimize=True)
    meta[name] = {
        'x': round(float(ox + x0), 2),
        'y': round(float(oy + y0), 2),
        'w': int(x1 - x0),
        'h': int(y1 - y0),
    }


def add_gouache_grain(rgba: np.ndarray, strength: float = 5.5, seed: int = 1) -> np.ndarray:
    """Add subtle flat matte-gouache dry-brush speckles strictly inside opaque alpha (lineless DNA)."""
    rng = np.random.default_rng(seed)
    h, w = rgba.shape[:2]
    n_lo = rng.normal(0.0, 1.0, (max(4, h // 4), max(4, w // 4))).astype(np.float32)
    n_lo = cv2.resize(n_lo, (w, h), interpolation=cv2.INTER_LINEAR)
    n_hi = rng.normal(0.0, 0.45, (h, w)).astype(np.float32)
    g = (n_lo * 0.72 + n_hi * 0.28) * strength
    out = rgba.astype(np.float32)
    mask = out[..., 3] > 20
    for c in range(3):
        out[..., c] = np.where(mask, np.clip(out[..., c] + g, 0, 255), out[..., c])
    return out.astype(np.uint8)


def supersampled_canvas(w: int, h: int, ss: int = 2) -> tuple[Image.Image, ImageDraw.ImageDraw, int]:
    im = Image.new('RGBA', (w * ss, h * ss), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im, 'RGBA'), ss


def finish_ss(im: Image.Image, w: int, h: int, grain: float = 4.5, seed: int = 1) -> np.ndarray:
    small = im.resize((w, h), Image.Resampling.LANCZOS)
    arr = np.array(small, dtype=np.uint8)
    if grain > 0:
        arr = add_gouache_grain(arr, grain, seed)
    return arr


def clean_aa_cut(src: np.ndarray, mask: np.ndarray, blur: float = 0.45) -> np.ndarray:
    """Multiply source alpha cleanly by anti-aliased boolean mask."""
    out = np.zeros_like(src)
    w_m = mask.astype(np.float32)
    if blur > 0.0:
        w_m = cv2.GaussianBlur(w_m, (0, 0), blur)
        w_m = np.clip((w_m - 0.12) / 0.76, 0.0, 1.0)
    out[..., :3] = src[..., :3]
    out[..., 3] = np.clip(src[..., 3].astype(np.float32) * w_m, 0, 255).astype(np.uint8)
    out[out[..., 3] < 3] = 0
    return out


def keep_largest_cc(mask: np.ndarray, min_area: int = 25) -> np.ndarray:
    n, lbl, st, _ = cv2.connectedComponentsWithStats(mask.astype(np.uint8), 8)
    if n <= 1:
        return mask
    out = np.zeros_like(mask, dtype=bool)
    areas = [st[i, cv2.CC_STAT_AREA] for i in range(1, n)]
    best = 1 + int(np.argmax(areas))
    for i in range(1, n):
        if i == best or st[i, cv2.CC_STAT_AREA] >= min_area:
            out |= (lbl == i)
    return out


def paint_vertical_mast_shaft(
    canvas: np.ndarray,
    x_left_top: float, x_right_top: float, y_top: int,
    x_left_bot: float, x_right_bot: float, y_bot: int,
    sample_row_rgb: np.ndarray,
    only_where_empty: bool = True,
    seed: int = 7,
) -> None:
    """Fill occluded vertical cylindrical wooden mast shaft behind sails using sampled 3-tone gouache strip."""
    h, w = canvas.shape[:2]
    sw = len(sample_row_rgb)
    rng = np.random.default_rng(seed)
    grain_x = rng.normal(0, 2.2, sw)
    for y in range(max(0, y_top), min(h, y_bot + 1)):
        t = (y - y_top) / max(1.0, (y_bot - y_top))
        xl = x_left_top + (x_left_bot - x_left_top) * t
        xr = x_right_top + (x_right_bot - x_right_top) * t
        ix0, ix1 = max(0, int(math.floor(xl))), min(w - 1, int(math.ceil(xr)))
        shade = 0.90 + 0.10 * (1.0 - abs(2.0 * t - 1.0))  # subtle shadow behind sail
        for x in range(ix0, ix1 + 1):
            if only_where_empty and canvas[y, x, 3] > 210:
                continue
            u = np.clip((x - xl) / max(1.0, (xr - xl)), 0.0, 1.0)
            si = int(round(u * (sw - 1)))
            col = np.clip(sample_row_rgb[si] * shade + grain_x[si], 0, 255)
            # 1px crisp anti-aliased sides
            cov = 1.0
            if x < xl + 0.8:
                cov = min(cov, np.clip(x - xl + 0.5, 0.0, 1.0))
            if x > xr - 0.8:
                cov = min(cov, np.clip(xr - x + 0.5, 0.0, 1.0))
            a_new = int(round(cov * 255.0))
            if a_new > canvas[y, x, 3]:
                old_a = canvas[y, x, 3] / 255.0
                new_a = a_new / 255.0
                canvas[y, x, :3] = np.clip(canvas[y, x, :3] * old_a + col * (1.0 - old_a), 0, 255).astype(np.uint8)
                canvas[y, x, 3] = max(canvas[y, x, 3], a_new)


# ─────────────────────────────────────────────────────────────────────────────
# Procedural Lineless Matte-Gouache VFX Builders (V3: Zero Outlines, Zero Scallops)
# ─────────────────────────────────────────────────────────────────────────────

def make_smoke_puff(
    w: int,
    h: int,
    lobes: list[tuple[float, float, float, float, int]],
    seed: int,
    palette=None,
    drift_left: bool = True,
) -> np.ndarray:
    """Build a rich lineless multi-tone angular gouache billowing smoke cloud:
    cool slate-grey underside & recessed shadow folds + soft cream-grey sunlit upper planes.
    Strictly ZERO dark outer rim/outline ring (shadow planes clipped inside cloud silhouette!)."""
    if palette is None:
        # Authentic painterly boiler steam: cool slate-blue underside -> soft cream-grey lit top
        c_deep = (102, 114, 124, 240)
        c_shad = (138, 148, 154, 242)
        c_mid  = (186, 188, 184, 246)
        c_hi   = (226, 224, 214, 252)
    else:
        c_deep, c_shad, c_mid, c_hi = palette
    rng = np.random.default_rng(seed)
    im, d, ss = supersampled_canvas(w, h, 2)

    def faceted_poly(cx, cy, rx, ry, n_sides, jitter=0.16, tilt=0.0):
        pts = []
        ct, st = math.cos(tilt), math.sin(tilt)
        ang0 = rng.uniform(0, math.tau)
        for i in range(n_sides):
            a = ang0 + math.tau * i / n_sides
            rr = 1.0 + rng.uniform(-jitter, jitter)
            lx = math.cos(a) * rx * rr
            ly = math.sin(a) * ry * rr
            pts.append(((cx + lx * ct - ly * st) * ss, (cy + lx * st + ly * ct) * ss))
        return pts

    # 1. Build base silhouette strictly in cool mid-shadow tone (never dark rim!)
    sil_im = Image.new('RGBA', (w * ss, h * ss), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sil_im, 'RGBA')
    base_polys = []
    for cx, cy, rx, ry, ns in lobes:
        pts = faceted_poly(cx, cy, rx, ry, ns, jitter=0.16, tilt=rng.uniform(-0.22, 0.22))
        base_polys.append((pts, cx, cy, rx, ry, ns))
        sd.polygon(pts, fill=c_shad)
    # Small torn drifting wisps on downwind side so silhouette feels billowing & irregular
    wisp_dir = -1.0 if drift_left else 1.0
    for _ in range(3):
        wx = w * (0.5 + wisp_dir * rng.uniform(0.24, 0.39))
        wy = h * rng.uniform(0.28, 0.68)
        wrx = rng.uniform(w * 0.06, w * 0.11)
        wry = rng.uniform(h * 0.05, h * 0.09)
        sd.polygon(faceted_poly(wx, wy, wrx, wry, 6, 0.20, rng.uniform(-0.4, 0.4)), fill=c_shad)

    # 2. Paint internal sculpted volumetric planes on a separate canvas, then clip to base alpha!
    #    This guarantees ZERO dark border outline peeking around the outside of the smoke!
    paint = sil_im.copy()
    pd = ImageDraw.Draw(paint, 'RGBA')
    # Cool underside shadow pockets (shifted lower-left inside silhouette)
    for _, cx, cy, rx, ry, ns in base_polys:
        pd.polygon(
            faceted_poly(cx - rx * 0.14, cy + ry * 0.30, rx * 0.86, ry * 0.66, max(5, ns - 1), 0.16),
            fill=c_deep,
        )
    # Soft cream-grey mid-body billow planes (upper-center)
    for _, cx, cy, rx, ry, ns in base_polys:
        pd.polygon(
            faceted_poly(cx + rx * 0.08, cy - ry * 0.10, rx * 0.86, ry * 0.78, ns, 0.14),
            fill=c_mid,
        )
    # Warm sunlit upper-right angular gouache highlight facets
    for _, cx, cy, rx, ry, ns in base_polys:
        pd.polygon(
            faceted_poly(cx + rx * 0.18, cy - ry * 0.28, rx * 0.62, ry * 0.50, max(5, ns - 1), 0.14),
            fill=c_hi,
        )

    sil_arr = np.array(sil_im, dtype=np.float32)
    p_arr = np.array(paint, dtype=np.float32)
    # Soft outer edge mist feather (2.4px at 2x SS -> ~1.2px at 1x) while keeping crisp interior facets!
    soft_a = cv2.GaussianBlur(sil_arr[..., 3], (0, 0), 2.4)
    # Preserve solid interior, soften only outer fringe
    clipped_a = np.minimum(sil_arr[..., 3], soft_a * 1.12)
    p_arr[..., 3] = np.clip(clipped_a, 0.0, 245.0)
    im = Image.fromarray(np.clip(p_arr, 0, 255).astype(np.uint8), 'RGBA')
    return finish_ss(im, w, h, grain=5.2, seed=seed)


def make_cannon_flash(w: int, h: int, seed: int, dir_x: float = -1.0) -> np.ndarray:
    """Directional straight-clicked angular gouache broadside muzzle blast (ZERO cartoon star!).
    Blasts strongly outward along `dir_x` (-1 down-left for C1/C2, +1 down-right for C3)."""
    rng = np.random.default_rng(seed)
    im, d, ss = supersampled_canvas(w, h, 2)
    # Anchor muzzle throat offset back toward gunport so flame jets outward!
    cx = w * (0.58 if dir_x < 0 else 0.42)
    cy = h * 0.48

    def blast_cone(n_rays, r_in, r_fwd, r_side, r_back, rot_jit=0.08):
        pts = []
        aim_ang = math.pi - 0.16 if dir_x < 0 else 0.16
        for i in range(n_rays * 2):
            a = aim_ang + math.pi * i / n_rays
            da = math.atan2(math.sin(a - aim_ang), math.cos(a - aim_ang))
            c_align = math.cos(da)
            if i % 2 == 0:
                if c_align > 0.35:
                    base_r = lerp_f(r_side, r_fwd, (c_align - 0.35) / 0.65)
                elif c_align > -0.35:
                    base_r = r_side * (0.85 + 0.25 * abs(math.sin(da)))
                else:
                    base_r = r_back
                r = base_r * rng.uniform(0.80, 1.16)
                a += rng.uniform(-rot_jit, rot_jit)
            else:
                r = r_in * rng.uniform(0.75, 1.10)
            pts.append(((cx + math.cos(a) * r) * ss, (cy + math.sin(a) * r) * ss))
        return pts

    def lerp_f(a, b, t):
        return a + (b - a) * max(0.0, min(1.0, t))

    # Layer 1: Outer burnt-ochre & terracotta directional muzzle blast tongues
    d.polygon(blast_cone(9, w * 0.11, w * 0.50, w * 0.34, w * 0.15), fill=(214, 102, 34, 246))
    # Layer 2: Mid warm amber-gold faceted flame jet
    d.polygon(blast_cone(8, w * 0.09, w * 0.39, w * 0.25, w * 0.11), fill=(246, 178, 62, 254))
    # Layer 3: Incandescent pale ivory-yellow throat core
    d.polygon(blast_cone(7, w * 0.06, w * 0.24, w * 0.15, w * 0.07), fill=(255, 246, 206, 255))

    # 5 crisp directional angular ember streaks shooting outward along the bore cone
    aim_ang = math.pi - 0.14 if dir_x < 0 else 0.14
    for i in range(5):
        a = aim_ang + rng.uniform(-0.78, 0.78)
        dist = w * rng.uniform(0.32, 0.49)
        sx, sy = cx + math.cos(a) * dist, cy + math.sin(a) * dist
        tx, ty = math.cos(a) * rng.uniform(7.0, 12.0), math.sin(a) * rng.uniform(7.0, 12.0)
        nx, ny = -math.sin(a) * 2.4, math.cos(a) * 2.4
        col = (254, 232, 148, 248) if i % 2 == 0 else (238, 152, 54, 242)
        d.polygon([
            ((sx + tx) * ss, (sy + ty) * ss),
            ((sx + nx) * ss, (sy + ny) * ss),
            ((sx - tx * 0.55) * ss, (sy - ty * 0.55) * ss),
            ((sx - nx) * ss, (sy - ny) * ss),
        ], fill=col)
    return finish_ss(im, w, h, grain=3.2, seed=seed)


def make_cannon_smoke_wisp(w: int, h: int, seed: int = 319) -> np.ndarray:
    """Lineless sheared trailing gunsmoke wisp cloud (replaces old hollow cartoon circle `cannon_ring`!).
    Soft translucent cool-slate underside + warm cream-grey sunlit ridge, ZERO outline ring!"""
    wisp_pal = (
        (96, 106, 118, 195),   # cool slate shadow pocket
        (134, 142, 150, 202),  # soft smoky grey base
        (182, 184, 180, 212),  # warm grey mid-billow
        (218, 214, 204, 224),  # cream-grey sunlit wisp crest
    )
    lobes = [
        (w * 0.66, h * 0.48, w * 0.24, h * 0.26, 8),
        (w * 0.44, h * 0.52, w * 0.27, h * 0.24, 8),
        (w * 0.24, h * 0.46, w * 0.19, h * 0.18, 7),
        (w * 0.56, h * 0.34, w * 0.18, h * 0.17, 7),
    ]
    arr = make_smoke_puff(w, h, lobes, seed=seed, palette=wisp_pal, drift_left=True)
    # Extra gentle translucency so secondary wisp layers organically behind/around core cloud
    arr[..., 3] = np.clip(arr[..., 3].astype(np.float32) * 0.84, 0, 255).astype(np.uint8)
    return arr


def make_stun_sparks(w: int, h: int, seed: int) -> np.ndarray:
    """Sharp angular ochre-yellow & ivory snapped-rope spark shards + hemp splinters."""
    rng = np.random.default_rng(seed)
    im, d, ss = supersampled_canvas(w, h, 2)
    cx, cy = w * 0.5, h * 0.5
    # 10 jagged radiating spark needles
    for i in range(10):
        a = (math.tau * i / 10.0) + rng.uniform(-0.18, 0.18)
        r0 = w * rng.uniform(0.05, 0.14)
        r1 = w * rng.uniform(0.28, 0.47)
        hw = rng.uniform(2.8, 6.2)
        p0 = (cx + math.cos(a) * r0, cy + math.sin(a) * r0)
        pm = (cx + math.cos(a) * ((r0 + r1) * 0.52), cy + math.sin(a) * ((r0 + r1) * 0.52))
        p1 = (cx + math.cos(a) * r1, cy + math.sin(a) * r1)
        nx, ny = -math.sin(a) * hw, math.cos(a) * hw
        col = (248, 224, 118, 255) if i % 2 == 0 else (224, 148, 52, 248)
        d.polygon([
            (p0[0] * ss, p0[1] * ss),
            ((pm[0] + nx) * ss, (pm[1] + ny) * ss),
            (p1[0] * ss, p1[1] * ss),
            ((pm[0] - nx) * ss, (pm[1] - ny) * ss),
        ], fill=col)
    # Central bright snapped pop polygon
    core = []
    for i in range(8):
        a = math.tau * i / 8.0
        r = w * (0.14 if i % 2 == 0 else 0.07)
        core.append(((cx + math.cos(a) * r) * ss, (cy + math.sin(a) * r) * ss))
    d.polygon(core, fill=(254, 244, 194, 255))
    # 3 tiny snapped hemp rope fiber chunks
    for i in range(3):
        a = rng.uniform(0, math.tau)
        rx, ry = cx + math.cos(a) * w * 0.25, cy + math.sin(a) * h * 0.25
        ta = a + rng.uniform(-0.6, 0.6)
        dx, dy = math.cos(ta) * 9.0, math.sin(ta) * 9.0
        nx, ny = -math.sin(ta) * 2.4, math.cos(ta) * 2.4
        d.polygon([
            ((rx - dx + nx) * ss, (ry - dy + ny) * ss),
            ((rx + dx + nx * 0.5) * ss, (ry + dy + ny * 0.5) * ss),
            ((rx + dx - nx * 0.5) * ss, (ry + dy - ny * 0.5) * ss),
            ((rx - dx - nx) * ss, (ry - dy - nx * 0.0 - ny) * ss),
        ], fill=(176, 152, 116, 245))
    return finish_ss(im, w, h, grain=3.0, seed=seed)


def make_sink_splash(w: int, h: int, seed: int, style: str = 'mid_geyser') -> np.ndarray:
    """V3 Translucent, sweeping angular Mega Crit gouache sea-spray plume & wind-sheared mist fan!
    Uses sharp fanning spray sheets with negative-space splits and airy translucency so the sinking
    hull reads cleanly through churning surf (ZERO scallop crowns, ZERO snowmen/cones!)."""
    rng = np.random.default_rng(seed)
    im, d, ss = supersampled_canvas(w, h, 2)
    c_slate = (86, 146, 166, 145)   # translucent cool marine-slate spray veil
    c_teal  = (148, 202, 208, 178)  # aerated seafoam-teal spray body
    c_foam  = (214, 238, 236, 208)  # bright pale-aqua tearing spray tongues
    c_crest = (244, 252, 250, 228)  # sunlit white mist edge flecks

    def spray_tongue(draw_obj, x0, y0, x1, y1, cx_b, cy_b, base_w, tip_w, col):
        """Sweeping tapered knife-edged gouache spray sheet arcing from waterline & breaking into mist."""
        steps = 7
        lp, rp = [], []
        for i in range(steps + 1):
            u = i / steps
            mu = 1.0 - u
            px = mu * mu * x0 + 2.0 * mu * u * cx_b + u * u * x1
            py = mu * mu * y0 + 2.0 * mu * u * cy_b + u * u * y1
            tx = 2.0 * mu * (cx_b - x0) + 2.0 * u * (x1 - cx_b)
            ty = 2.0 * mu * (cy_b - y0) + 2.0 * u * (y1 - cy_b)
            ln = max(1e-4, math.hypot(tx, ty))
            nx, ny = -ty / ln, tx / ln
            # Broad at waterline, swells slightly mid-arc, then shears smoothly to jagged tearing mist tip!
            hw = (base_w * (1.0 - u) ** 0.72 + tip_w * (u ** 0.8)) * (1.0 + 0.16 * math.sin(u * math.pi * 2.2))
            jl = rng.uniform(-3.0, 3.0) * (0.4 + 0.6 * u)
            jr = rng.uniform(-3.0, 3.0) * (0.4 + 0.6 * u)
            lp.append(((px + nx * (hw + jl)) * ss, (py + ny * (hw + jl)) * ss))
            rp.append(((px - nx * (hw + jr)) * ss, (py - ny * (hw + jr)) * ss))
        draw_obj.polygon(lp + list(reversed(rp)), fill=col)

    def mist_wisp(draw_obj, cx, cy, rx, ry, col, tilt=0.0, n=7):
        pts = []
        ct, st = math.cos(tilt), math.sin(tilt)
        a0 = rng.uniform(0, math.tau)
        for i in range(n):
            a = a0 + math.tau * i / n
            rr = 1.0 + rng.uniform(-0.24, 0.24)
            lx, ly = math.cos(a) * rx * rr, math.sin(a) * ry * rr
            pts.append(((cx + lx * ct - ly * st) * ss, (cy + lx * st + ly * ct) * ss))
        draw_obj.polygon(pts, fill=col)

    yb = h * 0.94
    if style == 'stern_plume':
        # Wide asymmetric fan of 3 sweeping spray curtains shearing sharply UP-AND-LEFT!
        tongues = [
            # (x0, y0, x1, y1, cx_b, cy_b, base_w, tip_w)
            (w * 0.76, yb, w * 0.10, h * 0.24, w * 0.44, h * 0.32, 34, 4),
            (w * 0.64, yb, w * 0.28, h * 0.08, w * 0.54, h * 0.34, 38, 5),
            (w * 0.48, yb, w * 0.04, h * 0.52, w * 0.24, h * 0.58, 28, 3),
            (w * 0.84, yb, w * 0.58, h * 0.36, w * 0.76, h * 0.56, 26, 4),
        ]
        wisps = [
            (w * 0.58, h * 0.78, 56, 22, -0.18),
            (w * 0.36, h * 0.52, 40, 18, -0.52),
            (w * 0.22, h * 0.26, 28, 12, -0.62),
        ]
        shear_bias = -0.72
    elif style == 'bow_fan':
        # Sweeping asymmetric UP-AND-RIGHT breaking spray fan & wind-torn mist!
        tongues = [
            (w * 0.24, yb, w * 0.90, h * 0.26, w * 0.56, h * 0.34, 34, 4),
            (w * 0.36, yb, w * 0.72, h * 0.10, w * 0.46, h * 0.36, 38, 5),
            (w * 0.52, yb, w * 0.95, h * 0.54, w * 0.76, h * 0.60, 26, 3),
            (w * 0.18, yb, w * 0.44, h * 0.38, w * 0.26, h * 0.58, 24, 4),
        ]
        wisps = [
            (w * 0.42, h * 0.80, 54, 20,  0.18),
            (w * 0.64, h * 0.52, 38, 17,  0.50),
            (w * 0.78, h * 0.28, 26, 11,  0.60),
        ]
        shear_bias = 0.72
    else:  # 'mid_geyser' — wide splitting twin-wing eruption fan bursting out of waterline!
        tongues = [
            (w * 0.44, yb, w * 0.14, h * 0.16, w * 0.24, h * 0.38, 38, 5),
            (w * 0.54, yb, w * 0.44, h * 0.06, w * 0.46, h * 0.34, 34, 4),
            (w * 0.60, yb, w * 0.88, h * 0.22, w * 0.76, h * 0.42, 34, 5),
            (w * 0.32, yb, w * 0.06, h * 0.48, w * 0.16, h * 0.62, 26, 3),
        ]
        wisps = [
            (w * 0.50, h * 0.80, 68, 24, -0.06),
            (w * 0.30, h * 0.46, 36, 16, -0.48),
            (w * 0.70, h * 0.50, 34, 15,  0.46),
        ]
        shear_bias = -0.10

    # Layer 1: Airy translucent sea-slate spray mist base
    for x0, y0, x1, y1, cxb, cyb, bw, tw in tongues:
        spray_tongue(d, x0, y0, x1, y1, cxb, cyb, bw * 1.15, tw * 1.6, c_slate)
    for cx, cy, rx, ry, tl in wisps:
        mist_wisp(d, cx, cy + 5, rx * 1.10, ry * 1.05, c_slate, tl)

    # Layer 2: Aerated seafoam-teal sweeping ribbons (narrower & brighter inside)
    for x0, y0, x1, y1, cxb, cyb, bw, tw in tongues:
        spray_tongue(d, x0, y0 - 2, x1 + shear_bias * 5, y1 + 4, cxb, cyb + 2, bw * 0.78, tw * 1.1, c_teal)
    for cx, cy, rx, ry, tl in wisps:
        mist_wisp(d, cx, cy - 2, rx * 0.86, ry * 0.78, c_teal, tl)

    # Layer 3: Crisp sunlit pale-aqua & white spray core streaks (tapered sharply!)
    for x0, y0, x1, y1, cxb, cyb, bw, tw in tongues[:3]:
        spray_tongue(d, x0, y0 - 6, x1, y1 + 8, cxb + shear_bias * 4, cyb + 5, bw * 0.46, tw * 0.85, c_foam)
        spray_tongue(d, x0, y0 - 10, x1, y1 + 14, cxb + shear_bias * 6, cyb + 8, bw * 0.24, tw * 0.65, c_crest)
    for cx, cy, rx, ry, tl in wisps[:2]:
        mist_wisp(d, cx, cy - ry * 0.22, rx * 0.54, ry * 0.40, c_crest, tl)

    arr = finish_ss(im, w, h, grain=3.6, seed=seed)
    # Soft misty outer feather + generous 28px waterline bottom dissolve so it rises organically out of sea!
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u_x = xx / max(1.0, w - 1)
    y_bot = h * (0.88 + 0.06 * np.sin(math.pi * np.clip(u_x, 0.0, 1.0)))
    fade_b = np.clip((y_bot - yy) / 28.0, 0.0, 1.0)
    # Gentle mist feather along upper tearing tips too
    soft_a = cv2.GaussianBlur(arr[..., 3].astype(np.float32), (0, 0), 1.8)
    arr[..., 3] = np.clip(np.minimum(arr[..., 3].astype(np.float32), soft_a * 1.08) * fade_b, 0.0, 215.0).astype(np.uint8)

    # Sharp flying angular spray droplets & streaks shearing away from the tearing fan!
    d_im = Image.fromarray(arr, 'RGBA')
    dd = ImageDraw.Draw(d_im, 'RGBA')
    for _ in range(18):
        if style == 'stern_plume':
            dx = rng.uniform(w * 0.03, w * 0.72)
            dy = rng.uniform(h * 0.04, h * 0.56)
        elif style == 'bow_fan':
            dx = rng.uniform(w * 0.28, w * 0.97)
            dy = rng.uniform(h * 0.04, h * 0.56)
        else:
            dx = rng.uniform(w * 0.05, w * 0.95)
            dy = rng.uniform(h * 0.03, h * 0.50)
        lx = rng.uniform(4.0, 11.5)
        ly = rng.uniform(1.4, 3.2)
        ang = -1.20 + shear_bias * 0.78 + rng.uniform(-0.42, 0.42)
        ca, sa = math.cos(ang), math.sin(ang)
        pts = [
            (dx + ca * lx,        dy + sa * lx),
            (dx - sa * ly,        dy + ca * ly),
            (dx - ca * lx * 0.75, dy - sa * lx * 0.75),
            (dx + sa * ly,        dy - ca * ly),
        ]
        dd.polygon(pts, fill=c_crest if rng.random() > 0.35 else c_foam)
    return np.array(d_im, dtype=np.uint8)


def make_bow_spray(w: int, h: int, seed: int, airborne: bool = False) -> np.ndarray:
    """V3 Sleek, translucent low-profile prow sea-mist & cutwater wake ribbon (ZERO marshmallow snowbank!).
    Blends seamlessly with waterline foam and drifts softly off the bow during wave troughs."""
    rng = np.random.default_rng(seed)
    im, d, ss = supersampled_canvas(w, h, 2)
    c_slate = (98, 156, 170, 150)
    c_mid   = (176, 214, 214, 185)
    c_hi    = (232, 246, 244, 215)

    def wispy_lobe(cx, cy, rx, ry, col, tilt=-0.25, n=8):
        pts = []
        ct, st = math.cos(tilt), math.sin(tilt)
        a0 = rng.uniform(0, math.tau)
        for i in range(n):
            a = a0 + math.tau * i / n
            rr = 1.0 + rng.uniform(-0.18, 0.18)
            lx, ly = math.cos(a) * rx * rr, math.sin(a) * ry * rr
            pts.append(((cx + lx * ct - ly * st) * ss, (cy + lx * st + ly * ct) * ss))
        d.polygon(pts, fill=col)

    if not airborne:
        # Low sleek cutwater foam sheet sweeping backward-left along the hull waterline
        sheet = [
            (w * 0.04, h * 0.88), (w * 0.22, h * 0.76), (w * 0.48, h * 0.62),
            (w * 0.74, h * 0.50), (w * 0.88, h * 0.58), (w * 0.94, h * 0.84),
            (w * 0.76, h * 0.92), (w * 0.28, h * 0.92),
        ]
        d.polygon([(x * ss, y * ss) for x, y in sheet], fill=c_slate)
        for cx, cy, rx, ry, tl in [
            (w * 0.74, h * 0.66, 28, 14, -0.32),
            (w * 0.50, h * 0.72, 32, 13, -0.22),
            (w * 0.26, h * 0.80, 26, 10, -0.14),
        ]:
            wispy_lobe(cx, cy, rx, ry, c_mid, tl)
        for cx, cy, rx, ry, tl in [
            (w * 0.72, h * 0.58, 20, 8, -0.36),
            (w * 0.48, h * 0.66, 20, 7, -0.24),
        ]:
            wispy_lobe(cx, cy, rx, ry, c_hi, tl)
    else:
        # Airy wind-sheared sea-mist veil & fine trailing droplets (never opaque blob!)
        for cx, cy, rx, ry, tl in [
            (w * 0.66, h * 0.56, 30, 16, -0.42),
            (w * 0.44, h * 0.50, 28, 14, -0.35),
            (w * 0.24, h * 0.62, 22, 11, -0.26),
        ]:
            wispy_lobe(cx, cy, rx, ry, c_slate, tl)
        for cx, cy, rx, ry, tl in [
            (w * 0.62, h * 0.48, 22, 11, -0.45),
            (w * 0.42, h * 0.46, 20, 10, -0.36),
            (w * 0.24, h * 0.58, 15,  8, -0.26),
        ]:
            wispy_lobe(cx, cy, rx, ry, c_mid, tl)
        for cx, cy, rx, ry, tl in [
            (w * 0.60, h * 0.40, 14, 6, -0.48),
            (w * 0.40, h * 0.40, 12, 5, -0.36),
        ]:
            wispy_lobe(cx, cy, rx, ry, c_hi, tl)

    arr = finish_ss(im, w, h, grain=3.2, seed=seed)
    # Soft feathered bottom & edges so mist dissolves seamlessly into coastal sea!
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u_x = xx / max(1.0, w - 1)
    y_bot = h * (0.86 + 0.06 * np.maximum(0.0, np.sin(math.pi * u_x)))
    fade_b = np.clip((y_bot - yy) / 14.0, 0.0, 1.0)
    soft_a = cv2.GaussianBlur(arr[..., 3].astype(np.float32), (0, 0), 1.6)
    arr[..., 3] = np.clip(np.minimum(arr[..., 3].astype(np.float32), soft_a * 1.05) * fade_b, 0, 220).astype(np.uint8)

    # Delicate fine spray flecks trailing up-and-left
    d_im = Image.fromarray(arr, 'RGBA')
    dd = ImageDraw.Draw(d_im, 'RGBA')
    for _ in range(9 if airborne else 5):
        dx = rng.uniform(w * 0.06, w * 0.78)
        dy = rng.uniform(h * 0.14, h * 0.62)
        rx = rng.uniform(2.5, 5.5)
        ry = rng.uniform(1.4, 2.8)
        ang = -0.42 + rng.uniform(-0.22, 0.20)
        ca, sa = math.cos(ang), math.sin(ang)
        pts = [
            (dx - ca * rx, dy - sa * rx),
            (dx - sa * ry, dy + ca * ry),
            (dx + ca * rx, dy + sa * rx),
            (dx + sa * ry, dy - ca * ry),
        ]
        dd.polygon(pts, fill=c_hi if rng.random() > 0.4 else c_mid)
    return np.array(d_im, dtype=np.uint8)


def make_hull_plank_splinter(variant: int) -> np.ndarray:
    """Chunky flat 3-tone matte-gouache wooden hull-plank & oxidized armor splinters for `die` Stage 1!
    Strictly matches corsair_galleon weathered oak, patina teal, and tarnished brass palette."""
    c_oak_dk   = (64, 50, 37, 255)
    c_oak_mid  = (100, 79, 57, 255)
    c_oak_hi   = (136, 111, 82, 255)
    c_split    = (184, 156, 116, 255)
    c_teal_dk  = (58, 88, 90, 255)
    c_teal_mid = (90, 128, 122, 255)
    c_teal_hi  = (126, 160, 150, 255)
    c_brass    = (164, 134, 74, 255)
    c_brass_dk = (114, 90, 48, 255)
    c_rivet    = (42, 35, 30, 255)

    if variant == 1:
        # Jagged snapped oak hull plank with vertical tarnished brass strap + 2 rivets!
        w, h = 112, 44
        im, d, ss = supersampled_canvas(w, h, 2)
        s = lambda pts: [(x * ss, y * ss) for x, y in pts]
        d.polygon(s([(8, 20), (22, 12), (92, 9), (104, 16), (94, 23), (102, 31), (86, 35), (18, 36), (6, 29), (14, 24)]), fill=c_oak_dk)
        d.polygon(s([(12, 19), (24, 13), (90, 10), (96, 18), (88, 27), (20, 29), (11, 25)]), fill=c_oak_mid)
        d.polygon(s([(24, 13), (88, 10), (86, 16), (22, 18)]), fill=c_oak_hi)
        # Pale freshly-split wood teeth on snapped ends
        d.polygon(s([(8, 20), (22, 14), (20, 22), (12, 24)]), fill=c_split)
        d.polygon(s([(89, 13), (103, 16), (92, 23), (100, 30), (88, 28)]), fill=c_split)
        # Tarnished brass hull band & dark rivets
        d.polygon(s([(52, 9), (66, 9), (64, 36), (50, 36)]), fill=c_brass_dk)
        d.polygon(s([(54, 10), (63, 10), (61, 34), (52, 34)]), fill=c_brass)
        for rx, ry in ((58, 16), (56, 29)):
            d.ellipse([(rx - 2.3) * ss, (ry - 2.3) * ss, (rx + 2.3) * ss, (ry + 2.3) * ss], fill=c_rivet)
        return finish_ss(im, w, h, grain=5.0, seed=601)

    if variant == 2:
        # Cracked oxidized copper-teal armor plate corner backed by splintered oak & brass trim!
        w, h = 96, 52
        im, d, ss = supersampled_canvas(w, h, 2)
        s = lambda pts: [(x * ss, y * ss) for x, y in pts]
        # Splintered oak backing sticking out left/bottom
        d.polygon(s([(6, 26), (26, 14), (82, 12), (90, 26), (76, 44), (16, 46), (12, 34)]), fill=c_oak_dk)
        d.polygon(s([(8, 26), (22, 18), (20, 34), (11, 36)]), fill=c_split)
        # Patina-teal ironclad plate shard
        d.polygon(s([(20, 12), (76, 8), (88, 22), (74, 38), (22, 40), (16, 26)]), fill=c_teal_dk)
        d.polygon(s([(22, 13), (74, 9), (83, 21), (70, 32), (24, 34), (19, 24)]), fill=c_teal_mid)
        d.polygon(s([(24, 13), (72, 10), (76, 17), (26, 20)]), fill=c_teal_hi)
        # Brass bevel edge & rivets
        d.polygon(s([(72, 8), (79, 9), (90, 22), (84, 24)]), fill=c_brass)
        for rx, ry in ((30, 19), (66, 17), (32, 31)):
            d.ellipse([(rx - 2.2) * ss, (ry - 2.2) * ss, (rx + 2.2) * ss, (ry + 2.2) * ss], fill=c_rivet)
        return finish_ss(im, w, h, grain=5.0, seed=602)

    if variant == 3:
        # Sharp slender dark-timber bulwark rail splinter with sunlit split bevel
        w, h = 90, 32
        im, d, ss = supersampled_canvas(w, h, 2)
        s = lambda pts: [(x * ss, y * ss) for x, y in pts]
        d.polygon(s([(6, 18), (20, 9), (74, 7), (85, 13), (72, 23), (18, 25)]), fill=c_oak_dk)
        d.polygon(s([(16, 11), (72, 8), (78, 14), (68, 19), (16, 20)]), fill=c_oak_mid)
        d.polygon(s([(20, 10), (72, 8), (70, 13), (18, 14)]), fill=c_oak_hi)
        d.polygon(s([(70, 9), (85, 13), (72, 22), (66, 18)]), fill=c_split)
        d.polygon(s([(6, 18), (19, 10), (18, 19)]), fill=c_split)
        return finish_ss(im, w, h, grain=4.8, seed=603)

    # variant == 4: Chunky broken crossbeam wedge with dark iron bracket
    w, h = 82, 42
    im, d, ss = supersampled_canvas(w, h, 2)
    s = lambda pts: [(x * ss, y * ss) for x, y in pts]
    d.polygon(s([(10, 12), (56, 8), (74, 18), (66, 33), (20, 36), (8, 26)]), fill=c_oak_dk)
    d.polygon(s([(14, 13), (54, 10), (66, 19), (58, 28), (18, 30)]), fill=c_oak_mid)
    d.polygon(s([(16, 13), (52, 10), (54, 16), (18, 18)]), fill=c_oak_hi)
    d.polygon(s([(54, 11), (74, 18), (64, 30), (54, 24)]), fill=c_split)
    # Dark iron strap + brass rivet
    d.polygon(s([(28, 9), (40, 9), (38, 35), (26, 35)]), fill=(56, 54, 52, 255))
    d.polygon(s([(30, 10), (37, 10), (35, 33), (28, 33)]), fill=(86, 84, 80, 255))
    d.ellipse([(31.5) * ss, (19.5) * ss, (36.5) * ss, (24.5) * ss], fill=c_brass)
    return finish_ss(im, w, h, grain=5.0, seed=604)


def make_horn_wave(w: int, h: int, double_arc: bool = False) -> np.ndarray:
    """V3 Sleek broken-arc warm-brass acoustic shock ripples (tapered crescent brush strokes,
    ZERO closed solid cartoon angel halo!)."""
    im, d, ss = supersampled_canvas(w, h, 2)
    cx, cy = w * 0.5, h * 0.56

    def draw_arc_stroke(rx, ry, a_start, a_end, max_thick, col):
        n = 18
        out_p, in_p = [], []
        for i in range(n + 1):
            u = i / n
            a = a_start + (a_end - a_start) * u
            taper = math.sin(math.pi * u) ** 0.72
            thk = max(0.8, max_thick * taper)
            wob = 1.0 + 0.03 * math.sin(5.0 * a + 0.4)
            xo = cx + math.cos(a) * rx * wob
            yo = cy + math.sin(a) * ry * wob
            xi = cx + math.cos(a) * (rx * wob - thk)
            yi = cy + math.sin(a) * (ry * wob - thk * 0.56)
            out_p.append((xo * ss, yo * ss))
            in_p.append((xi * ss, yi * ss))
        d.polygon(out_p + list(reversed(in_p)), fill=col)

    # 3 staggered broken crescent arcs (left, right, upper-front) with warm tarnished brass -> pale gold core
    arcs = [
        (-0.32 * math.pi,  0.26 * math.pi, 13.5),
        ( 0.68 * math.pi,  1.28 * math.pi, 13.5),
        (-0.82 * math.pi, -0.38 * math.pi,  9.5),
        ( 0.34 * math.pi,  0.64 * math.pi,  8.5),
    ]
    for a0, a1, thk in arcs:
        draw_arc_stroke(w * 0.46, h * 0.37, a0, a1, thk, (206, 158, 72, 224))
        draw_arc_stroke(w * 0.44, h * 0.34, a0 + 0.05, a1 - 0.05, thk * 0.52, (248, 230, 168, 242))
    if double_arc:
        for a0, a1, thk in [(-0.22 * math.pi, 0.38 * math.pi, 8.5), (0.76 * math.pi, 1.32 * math.pi, 8.5)]:
            draw_arc_stroke(w * 0.30, h * 0.23, a0, a1, thk, (226, 186, 102, 206))
    return finish_ss(im, w, h, grain=3.2, seed=31 if not double_arc else 32)


def make_foam_crest(w: int, h: int, seed: int, bright: bool = False) -> np.ndarray:
    """Angular 3-tone flat matte-gouache waterline chop crest matching source foam palette."""
    im, d, ss = supersampled_canvas(w, h, 2)
    rng = np.random.default_rng(seed)
    c_under = (128, 178, 184, 215)
    c_base  = (196, 222, 216, 232) if not bright else (214, 234, 228, 240)
    c_top   = (236, 246, 242, 248) if not bright else (246, 252, 249, 254)
    n_pts = 20
    top_pts = []
    for i in range(n_pts + 1):
        u = i / n_pts
        x = w * (0.02 + 0.96 * u)
        env = math.sin(math.pi * u) ** 0.65
        peak = (0.34 + 0.58 * abs(math.sin(math.pi * u * 3.8 + seed))) * env
        y = h * (0.86 - 0.76 * peak) + rng.uniform(-1.6, 1.6)
        top_pts.append((x * ss, y * ss))
    bot_pts = [(w * 0.98 * ss, h * 0.94 * ss), (w * 0.02 * ss, h * 0.94 * ss)]
    d.polygon([(x, y + 3.0 * ss) for x, y in top_pts] + bot_pts, fill=c_under)
    d.polygon(top_pts + [(w * 0.96 * ss, h * 0.91 * ss), (w * 0.04 * ss, h * 0.91 * ss)], fill=c_base)
    hi_pts = [(x, y + 1.5 * ss) for x, y in top_pts[1:-1]]
    hi_bot = [(x, min(h * 0.86 * ss, y + 9.0 * ss)) for x, y in reversed(top_pts[1:-1])]
    d.polygon(hi_pts + hi_bot, fill=c_top)
    return finish_ss(im, w, h, grain=3.0, seed=seed)


# ─────────────────────────────────────────────────────────────────────────────
# Main Extraction
# ─────────────────────────────────────────────────────────────────────────────

def main() -> None:
    raw = np.array(Image.open(SRC).convert('RGBA'))
    H, W = raw.shape[:2]
    assert (W, H) == (1234, 723), f'Unexpected source size: {(W, H)}'

    # Save cleaned source (enclosed white holes punched out!) for exact MAE check
    src = punch_trapped_white(raw)
    Image.fromarray(src, 'RGBA').save(TMP / 'src_cleaned.png', optimize=True)

    r = src[..., 0].astype(np.float32)
    g = src[..., 1].astype(np.float32)
    b = src[..., 2].astype(np.float32)
    a = src[..., 3]
    lum = (r + g + b) / 3.0
    rb = r - b
    rg = r - g
    solid = a > 12

    meta: dict = {}

    # ── 1. WATERLINE FOAM BASE (extracted directly from source art) ──────────
    foam_zone = np.zeros((H, W), dtype=bool)
    foam_zone[675:716, 35:945] = True
    is_foam = solid & foam_zone & (g > 165) & (b > 160) & (r > 145) & ((g - r) > -4)
    # Include soft pale-aqua edge pixels right along foam top/bottom
    is_foam_soft = solid & foam_zone & (lum > 145) & (cv2.dilate(is_foam.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0)
    foam_mask = is_foam | is_foam_soft
    water_foam_base = clean_aa_cut(src, foam_mask, blur=0.35)
    # Add tiny crisp horizontal wake extensions left (22..50) and right (925..948) so swaying stays rich
    wf_im = Image.fromarray(water_foam_base, 'RGBA')
    wfd = ImageDraw.Draw(wf_im, 'RGBA')
    wfd.polygon([(20, 706), (48, 699), (54, 709), (26, 710)], fill=(204, 224, 218, 200))
    wfd.polygon([(924, 700), (956, 703), (944, 710), (922, 710)], fill=(214, 232, 226, 210))
    water_foam_base = np.array(wf_im, dtype=np.uint8)
    save_part('water_foam_base', water_foam_base, meta, pad=2)

    # Procedural layered waterline foam crests & underwater keel shadow (softly aligned at waterline y=706!)
    save_local_part('water_foam_crest_a', make_foam_crest(390, 26, seed=101, bright=False), 320.0, 704.0, meta)
    save_local_part('water_foam_crest_b', make_foam_crest(360, 28, seed=102, bright=True), 740.0, 702.0, meta)

    # Subtle dark marine-teal keel reflection shadow band tucked at waterline
    ks_w, ks_h = 890, 44
    ks_im, ksd, ss = supersampled_canvas(ks_w, ks_h, 2)
    ksd.polygon([
        (36 * ss, 20 * ss), (160 * ss, 10 * ss), (480 * ss, 8 * ss),
        (780 * ss, 11 * ss), (866 * ss, 22 * ss), (810 * ss, 36 * ss),
        (460 * ss, 40 * ss), (110 * ss, 37 * ss),
    ], fill=(10, 32, 54, 155))
    ks_arr = finish_ss(ks_im, ks_w, ks_h, grain=2.5, seed=103)
    save_local_part('water_keel_shadow', ks_arr, 520.0, 707.0, meta)

    # ── 2. STERN LANTERN (pendulum hanging below iron bracket tip x=23, y=444) ──
    lantern_mask = solid & poly_mask(H, W, [(6, 443), (40, 443), (40, 518), (6, 518)])
    # Exclude diagonal iron brace at x >= 28, y <= 462
    lantern_mask &= ~poly_mask(H, W, [(27, 442), (44, 442), (44, 466), (31, 462)])
    stern_lantern = clean_aa_cut(src, lantern_mask, blur=0.3)
    # Add 5px iron suspension rod overlap tucked behind bracket arm (x=22..24, y=439..446)
    sl_im = Image.fromarray(stern_lantern, 'RGBA')
    ImageDraw.Draw(sl_im, 'RGBA').rectangle([21, 439, 24, 447], fill=(42, 36, 33, 255))
    stern_lantern = np.array(sl_im, dtype=np.uint8)
    save_part('stern_lantern', stern_lantern, meta, pad=2)

    # ── 3. STERN WINDOW GLOW (warm subtle amber overlay for the 3 cabin windows) ──
    win_box = np.zeros((H, W), dtype=bool)
    win_box[470:522, 72:202] = True
    win_lit = solid & win_box & (r > 175) & (g > 118) & ((r - b) > 52)
    win_glow = np.zeros((H, W, 4), dtype=np.uint8)
    wg_f = cv2.GaussianBlur(win_lit.astype(np.float32), (0, 0), 2.2)
    wg_core = win_lit.astype(np.float32)
    wg_a = np.clip(wg_core * 0.72 + wg_f * 0.42, 0.0, 1.0)
    win_glow[..., 0] = 255
    win_glow[..., 1] = 196
    win_glow[..., 2] = 98
    win_glow[..., 3] = (wg_a * 210).astype(np.uint8)
    save_part('stern_window_glow', win_glow, meta, pad=3)

    # ── 4. THREE BROADSIDE BRASS CANNONS + GUNPORT MASKS ─────────────────────
    # Note perspective: cannon_1 & cannon_2 point slightly down-left; cannon_3 points slightly down-right!
    cannon_specs = [
        # name, rough_poly, dark_bore_ellipse (cx,cy,rx,ry,ang), gunport_box (x0,y0,x1,y1)
        ('cannon_1', [(375, 577), (456, 578), (456, 619), (376, 623)], (393.5, 600.5, 11.0, 13.5, -5.0), (410, 576, 458, 621)),
        ('cannon_2', [(502, 581), (568, 577), (568, 618), (504, 627)], (522.0, 604.5, 11.8, 13.5, -5.0), (522, 575, 570, 622)),
        ('cannon_3', [(638, 577), (696, 576), (696, 622), (640, 620)], (677.5, 599.0, 11.8, 13.5, 4.0),  (635, 575, 684, 620)),
    ]
    all_cannon_masks = np.zeros((H, W), dtype=bool)
    for cname, cpoly, (bcx, bcy, brx, bry, bang), (px0, py0, px1, py1) in cannon_specs:
        pm = poly_mask(H, W, cpoly)
        # Brass body is significantly warmer & brighter than dark gunport (24,21,18) & cool grey hull (rb < 10)!
        brass = pm & ((rb > 15) & (r > 48))
        if cname == 'cannon_3':
            # Exclude warm hull rust outside the circular right brass muzzle rim
            c3_cap = np.zeros((H, W), dtype=np.uint8)
            cv2.ellipse(c3_cap, (677, 599), (19, 21), 4.0, 0, 360, 255, -1)
            cv2.ellipse(c3_cap, (656, 598), (15, 17), 0.0, 0, 360, 255, -1)
            cv2.rectangle(c3_cap, (652, 580), (678, 616), 255, -1)
            brass &= (c3_cap > 0)
        # Dark recessed bore inside muzzle face
        bore = np.zeros((H, W), dtype=np.uint8)
        cv2.ellipse(bore, (int(round(bcx)), int(round(bcy))), (int(round(brx)), int(round(bry))), bang, 0, 360, 255, -1)
        cm = brass | (bore > 0)
        # Close tiny dark 1px rim speckles inside barrel
        cm = cv2.morphologyEx(cm.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8)) > 0
        # Fill any holes inside barrel silhouette
        cnts, _ = cv2.findContours(cm.astype(np.uint8), cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
        cm_fill = np.zeros((H, W), dtype=np.uint8)
        if cnts:
            biggest = max(cnts, key=cv2.contourArea)
            cv2.drawContours(cm_fill, [biggest], -1, 255, -1)
        cm = cm_fill > 0
        all_cannon_masks |= cm
        c_rgba = clean_aa_cut(src, cm, blur=0.45)
        save_part(cname, c_rgba, meta, pad=2)

    # ── 5. PROW CREST (bronze shield + twin bull horns) ──────────────────────
    prow_poly = poly_mask(H, W, [
        (952, 512), (996, 496), (1024, 488), (1026, 502),
        (1046, 486), (1062, 464), (1076, 474), (1076, 510),
        (1048, 536), (1034, 540), (1030, 566), (1012, 600),
        (974, 650), (962, 646), (936, 594), (944, 536),
    ])
    # Refine along exact bronze-vs-teal boundary on left side
    is_teal_hull = (g > r + 2) & (b > r - 6) & (np.arange(W)[None, :] < 982)
    prow_mask = solid & prow_poly & (~is_teal_hull)
    prow_mask = keep_largest_cc(prow_mask, min_area=200)
    # Tightly exclude bowsprit bottom edge at y < 495, x < 1018
    prow_mask &= ~poly_mask(H, W, [(940, 460), (1022, 460), (1022, 491), (984, 501), (940, 505)])
    prow_crest = clean_aa_cut(src, prow_mask, blur=0.35)
    save_part('prow_crest', prow_crest, meta, pad=2)

    # ── 6. HULL BODY (with dark recessed gunports & inpainted plank backings) ──
    hull_poly = poly_mask(H, W, [
        (16, 434), (42, 434), (36, 400), (208, 405), (218, 417),
        (294, 421), (324, 472), (398, 480), (446, 526),
        (710, 524), (734, 512), (754, 482), (966, 450), (998, 492),
        (1018, 558), (972, 654), (918, 706), (104, 708),
        (100, 624), (112, 608), (112, 568), (58, 556),
        (42, 464), (24, 444), (16, 444),
    ])
    hull_mask = solid & hull_poly & (~foam_mask) & (~lantern_mask) & (~prow_mask)
    # Keep tiny sliver of iron bracket intact!
    bracket_keep = solid & poly_mask(H, W, [(16, 433), (58, 433), (58, 465), (34, 462), (24, 444), (16, 444)])
    hull_mask |= bracket_keep
    # Exclude bowsprit tip poking near x>982, y<490
    hull_mask &= ~poly_mask(H, W, [(968, 450), (1050, 440), (1050, 494), (998, 494)])
    hull_rgba = clean_aa_cut(src, hull_mask, blur=0.25)

    # Step 6a: Paint clean dark recessed gunports & inpaint exterior planks behind overhanging cannons!
    hull_rgb = hull_rgba[..., :3].copy()
    hull_a = hull_rgba[..., 3].copy()
    for cname, _, _, (px0, py0, px1, py1) in cannon_specs:
        # Locate barrel overhang OUTSIDE square gunport box
        pm_box = np.zeros((H, W), dtype=bool)
        pm_box[py0:py1 + 1, px0:px1 + 1] = True
        overhang = all_cannon_masks & (~pm_box)
        # Only process overhang close to this port
        near = np.zeros((H, W), dtype=bool)
        near[py0 - 15:py1 + 15, px0 - 42:px1 + 30] = True
        ov_dil = cv2.dilate((overhang & near).astype(np.uint8), np.ones((5, 5), np.uint8))
        # Temporarily exclude the dark port box from inpaint bleed by restricting ROI to side outside port
        if cname in ('cannon_1', 'cannon_2'):
            roi_x0, roi_x1 = px0 - 44, px0
        else:
            roi_x0, roi_x1 = px1 + 1, px1 + 26
        roi_y0, roi_y1 = py0 - 18, py1 + 18
        sub_bgr = hull_rgb[roi_y0:roi_y1, roi_x0:roi_x1, ::-1].copy()
        sub_m = ov_dil[roi_y0:roi_y1, roi_x0:roi_x1]
        if sub_m.any():
            inp = cv2.inpaint(sub_bgr, sub_m, 7, cv2.INPAINT_TELEA)
            hull_rgb[roi_y0:roi_y1, roi_x0:roi_x1] = inp[..., ::-1]
            hull_a[roi_y0:roi_y1, roi_x0:roi_x1] = np.maximum(hull_a[roi_y0:roi_y1, roi_x0:roi_x1], (sub_m > 0).astype(np.uint8) * 255)

        # Fill dark recessed square gunport cavity with authentic matte 2-tone dark timber-shadow gradient
        port_h = py1 - py0 + 1
        port_w = px1 - px0 + 1
        py_grid, px_grid = np.mgrid[0:port_h, 0:port_w].astype(np.float32)
        vy = py_grid / max(1.0, port_h - 1)
        vx = px_grid / max(1.0, port_w - 1)
        # Slightly darker top & deeper interior, subtle warm charcoal rim at bottom sill
        shade = 16.0 + 11.0 * (vy ** 1.4) + 5.0 * (1.0 - abs(2.0 * vx - 1.0))
        port_col = np.stack([shade + 4.0, shade + 1.5, shade - 1.0], axis=-1)
        # Subtle bevel inner border shadow (top rim darkest)
        port_col[:4, :, :] *= 0.65
        port_col[-3:, :, :] += np.array([10.0, 9.0, 7.0])
        port_col[:, :3, :] *= 0.72
        port_col[:, -3:, :] *= 0.72
        # Soft corner rounding (1px)
        hull_rgb[py0:py1 + 1, px0:px1 + 1] = np.clip(port_col, 0, 255).astype(np.uint8)
        hull_a[py0:py1 + 1, px0:px1 + 1] = 255

    # Step 6b: Inpaint subtle backing under prow_crest left edge (~18px overlap behind shield)
    prow_overlap = cv2.dilate(hull_mask.astype(np.uint8), np.ones((27, 27), np.uint8)) > 0
    prow_fill = prow_overlap & prow_mask & (np.arange(W)[None, :] < 994)
    if prow_fill.any():
        py0, py1, px0, px1 = 490, 660, 910, 1002
        sub_m = (prow_fill[py0:py1, px0:px1]).astype(np.uint8) * 255
        sub_bgr = hull_rgb[py0:py1, px0:px1, ::-1].copy()
        inp = cv2.inpaint(sub_bgr, sub_m, 9, cv2.INPAINT_TELEA)
        m_bool = sub_m > 0
        hull_rgb[py0:py1, px0:px1][m_bool] = inp[..., ::-1][m_bool]
        hull_a[py0:py1, px0:px1][m_bool] = 255

    # Step 6c: Extend keel bottom cleanly downward behind water_foam_base (up to y=709) so heave leaves ZERO slit!
    for x in range(106, 922):
        col_a = hull_a[650:705, x]
        solid_ys = np.where(col_a > 200)[0]
        if len(solid_ys) == 0:
            continue
        last_y = 650 + int(solid_ys[-1])
        # Sample dark keel color 3px above the foam line (avoiding pale aqua bleed!)
        sy = max(655, last_y - 4)
        sample_c = hull_rgb[sy, x].astype(np.float32)
        if sample_c.mean() > 110:
            sy = max(655, last_y - 10)
            sample_c = hull_rgb[sy, x].astype(np.float32) * 0.85
        target_end = min(709, last_y + 16)
        for y in range(max(last_y - 1, 682), target_end + 1):
            t_d = (y - last_y) / max(1.0, (target_end - last_y))
            hull_rgb[y, x] = np.clip(sample_c * (1.0 - 0.20 * max(0.0, t_d)), 0, 255).astype(np.uint8)
            hull_a[y, x] = 255

    hull_rgba = np.dstack([hull_rgb, hull_a])
    save_part('hull_body', hull_rgba, meta, pad=2)

    # ── 7. FUNNEL STACK (central sloped iron smokestack + 16px deck plug) ───
    funnel_mask = solid & poly_mask(H, W, [
        (610, 392), (682, 392), (702, 526), (622, 526),
    ])
    funnel_rgba = clean_aa_cut(src, funnel_mask, blur=0.35)
    # Extend sloped iron base 16px down behind hull deck rail (y=524..540)
    f_rgb, f_a = funnel_rgba[..., :3].copy(), funnel_rgba[..., 3].copy()
    row_ref_y = 520
    xs_ref = np.where(f_a[row_ref_y] > 200)[0]
    if len(xs_ref) > 4:
        xl0, xr0 = int(xs_ref[0]), int(xs_ref[-1])
        strip = f_rgb[row_ref_y, xl0:xr0 + 1].astype(np.float32)
        for dy in range(1, 20):
            y = row_ref_y + dy
            if y >= H:
                break
            xl = xl0
            xr = int(round(xr0 + dy * 0.34))
            for x in range(xl, min(W, xr + 1)):
                u = (x - xl) / max(1.0, (xr - xl))
                si = int(round(u * (len(strip) - 1)))
                f_rgb[y, x] = np.clip(strip[si] * (1.0 - dy * 0.012), 0, 255).astype(np.uint8)
                f_a[y, x] = 255
    save_part('funnel_stack', np.dstack([f_rgb, f_a]), meta, pad=2)

    # ── 8. BOWSPRIT (tapered wooden spar + inward prow backing) ──────────────
    bowsprit_poly = poly_mask(H, W, [
        (960, 474), (1228, 378), (1232, 404), (1180, 422), (998, 496), (960, 496),
    ])
    # Exclude cream jib sail above the upper edge of bowsprit (keep tie wrap around x=1160..1182!)
    jib_above_spar = poly_mask(H, W, [(1080, 340), (1176, 396), (1160, 402), (1080, 395)])
    bowsprit_mask = solid & bowsprit_poly & (~prow_mask) & (~jib_above_spar)
    bowsprit_mask &= ~poly_mask(H, W, [(900, 440), (968, 450), (984, 480), (955, 505), (900, 505)])
    bowsprit_rgba = clean_aa_cut(src, bowsprit_mask, blur=0.35)
    # Extend wooden root 34px down-left behind prow gunwale so flexing never separates!
    bs_im = Image.fromarray(bowsprit_rgba, 'RGBA')
    bsd = ImageDraw.Draw(bs_im, 'RGBA')
    bsd.polygon([(940, 484), (984, 466), (996, 494), (952, 512)], fill=(104, 82, 55, 255))
    bsd.polygon([(942, 484), (984, 466), (989, 478), (947, 496)], fill=(128, 102, 70, 255))
    bsd.polygon([(949, 499), (992, 481), (996, 494), (952, 512)], fill=(76, 59, 39, 255))
    bowsprit_rgba = np.array(bs_im, dtype=np.uint8)
    # Re-stamp original crisp pixels on top
    orig_bs = clean_aa_cut(src, bowsprit_mask, blur=0.25)
    oa = orig_bs[..., 3:4].astype(np.float32) / 255.0
    bowsprit_rgba[..., :3] = (bowsprit_rgba[..., :3] * (1 - oa) + orig_bs[..., :3] * oa).astype(np.uint8)
    bowsprit_rgba[..., 3] = np.maximum(bowsprit_rgba[..., 3], orig_bs[..., 3])
    save_part('bowsprit', bowsprit_rgba, meta, pad=2)

    # ── 9. PENNANTS (aft & fore crimson swallowtails, anchored into masts) ───
    pen_aft_poly = poly_mask(H, W, [(276, 12), (454, 12), (454, 78), (276, 78)])
    pen_aft_mask = solid & pen_aft_poly & (rg > 18)
    pen_aft_mask = keep_largest_cc(pen_aft_mask, min_area=120)
    pen_aft = clean_aa_cut(src, pen_aft_mask, blur=0.35)
    # Bridge tiny 4px white gap directly onto aft mast pole (x=447..457, y=18..53)
    pa_im = Image.fromarray(pen_aft, 'RGBA')
    ImageDraw.Draw(pa_im, 'RGBA').polygon([(444, 19), (458, 21), (458, 52), (446, 51)], fill=(144, 88, 75, 255))
    orig_pa = clean_aa_cut(src, pen_aft_mask, blur=0.25)
    pa_arr = np.array(pa_im, dtype=np.uint8)
    opa = orig_pa[..., 3:4].astype(np.float32) / 255.0
    pa_arr[..., :3] = (pa_arr[..., :3] * (1 - opa) + orig_pa[..., :3] * opa).astype(np.uint8)
    pa_arr[..., 3] = np.maximum(pa_arr[..., 3], orig_pa[..., 3])
    save_part('pennant_aft', pa_arr, meta, pad=2)

    pen_fore_poly = poly_mask(H, W, [(634, 42), (766, 42), (766, 100), (634, 100)])
    pen_fore_mask = solid & pen_fore_poly & (rg > 18)
    pen_fore_mask = keep_largest_cc(pen_fore_mask, min_area=120)
    pen_fore = clean_aa_cut(src, pen_fore_mask, blur=0.35)
    # Bridge tiny 4px white gap directly onto fore mast pole (x=758..770, y=50..81)
    pf_im = Image.fromarray(pen_fore, 'RGBA')
    ImageDraw.Draw(pf_im, 'RGBA').polygon([(755, 51), (770, 52), (770, 81), (757, 81)], fill=(148, 86, 72, 255))
    orig_pf = clean_aa_cut(src, pen_fore_mask, blur=0.25)
    pf_arr = np.array(pf_im, dtype=np.uint8)
    opf = orig_pf[..., 3:4].astype(np.float32) / 255.0
    pf_arr[..., :3] = (pf_arr[..., :3] * (1 - opf) + orig_pf[..., :3] * opf).astype(np.uint8)
    pf_arr[..., 3] = np.maximum(pf_arr[..., 3], orig_pf[..., 3])
    save_part('pennant_fore', pf_arr, meta, pad=2)

    # ── 10. PULLEY ROPES & BRASS PULLEY WHEELS (aft & fore) ──────────────────
    # Aft pulley wheel: brass disc + shackle (322..366, 244..300) cleanly separated from cool blue sail (rb < 0)!
    pa_w_box = poly_mask(H, W, [(319, 241), (368, 241), (368, 302), (319, 302)])
    pa_w_mask = solid & pa_w_box & ((rb > 6) | ((r > 40) & (g > 35) & (b < 68)))
    # Keep dark center axle hole & groove inside brass outline by filling contour!
    pa_w_mask = cv2.morphologyEx(pa_w_mask.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8)) > 0
    cnts, _ = cv2.findContours(pa_w_mask.astype(np.uint8), cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    pa_w_fill = np.zeros((H, W), dtype=np.uint8)
    cv2.drawContours(pa_w_fill, [max(cnts, key=cv2.contourArea)], -1, 255, -1)
    # Exclude diagonal wood gaff spar touching top-right above shackle (y < 245)
    pa_w_mask = (pa_w_fill > 0) & (np.arange(H)[:, None] >= 243)
    # Also exclude blue pixels right inside tiny shackle window
    pa_w_mask &= ~((np.arange(H)[:, None] < 257) & (rb < -4))
    save_part('pulley_aft_wheel', clean_aa_cut(src, pa_w_mask, blur=0.4), meta, pad=2)

    # Aft pulley rope: vertical hemp rope x=341..347, y=148..256 (tucked into yardarm & shackle!)
    pa_r_mask = np.zeros((H, W), dtype=bool)
    pa_r_mask[152:248, 341:348] = True
    pa_r_mask &= solid & (rb > -5)
    pa_rope = clean_aa_cut(src, pa_r_mask, blur=0.25)
    pr_im = Image.fromarray(pa_rope, 'RGBA')
    ImageDraw.Draw(pr_im, 'RGBA').rectangle([342, 146, 346, 256], fill=(162, 150, 128, 255))
    ImageDraw.Draw(pr_im, 'RGBA').line([(342, 146), (342, 256)], fill=(118, 106, 86, 255), width=1)
    # Blend crisp source pixels over top of filled vertical span
    pr_arr = np.array(pr_im, dtype=np.uint8)
    o_pr = clean_aa_cut(src, pa_r_mask, blur=0.2)
    oa = o_pr[..., 3:4].astype(np.float32) / 255.0
    pr_arr[..., :3] = (pr_arr[..., :3] * (1 - oa) + o_pr[..., :3] * oa).astype(np.uint8)
    save_part('pulley_aft_rope', pr_arr, meta, pad=2)

    # Fore pulley wheel: completely in open air! (674..721, 251..312)
    pf_w_box = poly_mask(H, W, [(672, 252), (724, 252), (724, 314), (672, 314)])
    pf_w_mask = solid & pf_w_box
    save_part('pulley_fore_wheel', clean_aa_cut(src, pf_w_mask, blur=0.35), meta, pad=2)

    # Fore pulley rope: vertical hemp rope x=694..700, y=197..260
    pf_r_mask = np.zeros((H, W), dtype=bool)
    pf_r_mask[199:256, 693:702] = True
    pf_r_mask &= solid
    pf_rope = clean_aa_cut(src, pf_r_mask, blur=0.25)
    pfr_im = Image.fromarray(pf_rope, 'RGBA')
    ImageDraw.Draw(pfr_im, 'RGBA').rectangle([695, 195, 699, 261], fill=(166, 154, 132, 255))
    ImageDraw.Draw(pfr_im, 'RGBA').line([(695, 195), (695, 261)], fill=(120, 108, 88, 255), width=1)
    pfr_arr = np.array(pfr_im, dtype=np.uint8)
    o_pfr = clean_aa_cut(src, pf_r_mask, blur=0.2)
    oa = o_pfr[..., 3:4].astype(np.float32) / 255.0
    pfr_arr[..., :3] = (pfr_arr[..., :3] * (1 - oa) + o_pfr[..., :3] * oa).astype(np.uint8)
    save_part('pulley_fore_rope', pfr_arr, meta, pad=2)

    # ── 11. MAIN ANCHOR SAIL (warm bone/cream square sail w/ crisp crimson anchor!) ──
    main_sail_poly = poly_mask(H, W, [
        (341, 149), (366, 152), (382, 166), (402, 169), (420, 163),
        (444, 178), (474, 182), (512, 176), (546, 188), (574, 180),
        (612, 252), (618, 332), (598, 412), (562, 468), (546, 468),
        (544, 420), (506, 426), (446, 436), (402, 458), (344, 468),
        (376, 396), (392, 306), (398, 272), (386, 262), (382, 232),
        (360, 188),
    ])
    # Distinguish warm cream/crimson sail from cool indigo-blue aft sail (rb < 2) and dark brown mast/yardarm!
    is_blue_cloth = (rb < 3.0) & (b > 58) & (lum < 155)
    is_mast_bottom = (np.arange(H)[:, None] > 395) & (lum < 130) & (np.arange(W)[None, :] >= 445) & (np.arange(W)[None, :] <= 488)
    is_yardarm_top = (np.arange(H)[:, None] < 185) & (lum < 142)
    # Protect crimson anchor pigment everywhere inside inner rectangle
    is_anchor_zone = (np.arange(H)[:, None] >= 190) & (np.arange(H)[:, None] <= 385) & (np.arange(W)[None, :] >= 435) & (np.arange(W)[None, :] <= 590)
    # Exclude the small dark indigo triangle notch of sail_aft_blue poking at x=388..406, y=268..278
    blue_notch = (np.arange(H)[:, None] >= 262) & (np.arange(H)[:, None] <= 282) & (np.arange(W)[None, :] <= 408) & (rb < 10)
    main_mask = solid & main_sail_poly & (~is_blue_cloth) & (~is_mast_bottom) & (~is_yardarm_top) & (~blue_notch)
    main_mask |= (solid & is_anchor_zone & (main_sail_poly))
    # Keep dark cream underside tatter shadow on bottom-right tail (x=548..574, y=408..466)
    tail_r = solid & poly_mask(H, W, [(546, 405), (578, 405), (566, 466), (546, 466)]) & (rb > 2)
    main_mask |= tail_r
    main_mask = keep_largest_cc(main_mask, min_area=200)
    # Close tiny anti-alias holes in crimson anchor & bottom edges
    main_mask = cv2.morphologyEx(main_mask.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8)) > 0
    save_part('sail_main_anchor', clean_aa_cut(src, main_mask, blur=0.35), meta, pad=2)

    # ── 12. AFT BLUE SAIL (tattered indigo gaff sail + full inpaint behind pulley!) ──
    aft_blue_poly = poly_mask(H, W, [
        (210, 118), (398, 255), (414, 274), (402, 340), (392, 406),
        (350, 404), (300, 368), (240, 355), (160, 368), (190, 290), (218, 200),
    ])
    # Select indigo cloth (strictly excluding warm diagonal wood spar along top edge except 2px seam tuck)
    is_wood_spar = (rb > 10) & (lum < 140)
    aft_blue_mask = solid & aft_blue_poly & (~main_mask) & (~pa_w_mask) & (~pa_r_mask) & (~is_wood_spar)
    aft_blue_mask = keep_largest_cc(aft_blue_mask, min_area=120)
    # Include the tiny dark blue corner tooth at (385..406, 266..276)
    aft_blue_mask |= (solid & blue_notch)
    aft_blue = clean_aa_cut(src, aft_blue_mask, blur=0.35)

    # Inpaint cleanly behind pulley_aft_rope and pulley_aft_wheel (inside diagonal sail envelope!)
    sail_env = poly_mask(H, W, [
        (214, 124), (394, 256), (412, 274), (398, 394), (296, 360), (222, 280),
    ])
    hole_pulley = sail_env & (
        cv2.dilate((pa_w_mask | pa_r_mask).astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
    )
    ab_rgb, ab_a = aft_blue[..., :3].copy(), aft_blue[..., 3].copy()
    # Keep top diagonal spar exclusion so we don't bleed spar into cloth; extend 2px under spar
    # Only inpaint where below the diagonal line (214, 126) -> (394, 256)
    yy, xx = np.mgrid[0:H, 0:W]
    spar_y = 126.0 + (xx - 214.0) * (256.0 - 126.0) / (394.0 - 214.0)
    hole_pulley &= (yy >= spar_y - 3.0) & (~main_mask)
    if hole_pulley.any():
        py0, py1, px0, px1 = 150, 330, 300, 412
        # Temporarily fill empty outside-sail pixels with nearest valid sail color so inpaint only sees indigo cloth!
        sub_rgb = ab_rgb[py0:py1, px0:px1].copy()
        sub_valid = (ab_a[py0:py1, px0:px1] > 180) & (~hole_pulley[py0:py1, px0:px1])
        sub_m = (hole_pulley[py0:py1, px0:px1]).astype(np.uint8) * 255
        if sub_valid.any():
            mean_indigo = sub_rgb[sub_valid].mean(0)
            sub_tmp = np.where(sub_valid[..., None], sub_rgb, mean_indigo).astype(np.uint8)
            inp = cv2.inpaint(sub_tmp[..., ::-1], sub_m, 11, cv2.INPAINT_NS)[..., ::-1]
            # Slight directional diagonal fold shading + gouache grain
            inp = add_gouache_grain(np.dstack([inp, np.full(inp.shape[:2], 255, np.uint8)]), 4.0, 21)[..., :3]
            mb = sub_m > 0
            ab_rgb[py0:py1, px0:px1][mb] = inp[mb]
            ab_a[py0:py1, px0:px1][mb] = 255

    # Extend right edge ~24px cleanly behind sail_main_anchor (x=378..416, y=248..392) so billowing shows ZERO seam!
    for y in range(250, 392):
        row_v = np.where(ab_a[y, 330:406] > 200)[0]
        if len(row_v) == 0:
            continue
        rx = 330 + int(row_v[-1])
        sc_c = ab_rgb[y, max(330, rx - 3)].astype(np.float32) * 0.90  # tucked in soft shadow behind main sail
        for x in range(rx + 1, min(426, rx + 26)):
            ab_rgb[y, x] = np.clip(sc_c, 0, 255).astype(np.uint8)
            ab_a[y, x] = 255
    # Also tuck 4px up under diagonal gaff spar (sail_aft_blue draws BEHIND mast_aft so spar cleanly masks it!)
    for x in range(216, 386):
        sy = int(round(126.0 + (x - 214.0) * (256.0 - 126.0) / (394.0 - 214.0)))
        col_v = np.where(ab_a[sy:sy + 20, x] > 200)[0]
        if len(col_v) > 0:
            c_ref = ab_rgb[sy + int(col_v[0]), x]
            for y in range(max(0, sy - 4), sy + int(col_v[0])):
                if ab_a[y, x] < 200:
                    ab_rgb[y, x] = c_ref
                    ab_a[y, x] = 255
    save_part('sail_aft_blue', np.dstack([ab_rgb, ab_a]), meta, pad=2)

    # ── 13. JIB CREAM SAIL (triangular warm-cream sail + forestay rope!) ─────
    jib_poly = poly_mask(H, W, [
        (766, 74), (776, 74), (866, 152), (1182, 396), (1180, 415),
        (1156, 405), (1055, 370), (945, 368), (924, 300), (880, 200),
        (824, 128), (766, 82),
    ])
    # Cream jib + light stay line: warm (rb > 4) and bright (lum > 125)
    jib_mask = solid & jib_poly & ((rb > 2) & (lum > 112))
    # Include the subtle cool-grey shadow wrap directly on top of the bowsprit? Keep wrap at x=1162..1180 cleanly blended
    jib_wrap = solid & poly_mask(H, W, [(1152, 388), (1176, 398), (1172, 412), (1146, 398)]) & (lum > 120)
    jib_mask |= jib_wrap
    # Exclude fore mast wood at left tip (x < 770)
    jib_mask &= (np.arange(W)[None, :] >= 767)
    jib_mask = keep_largest_cc(jib_mask, min_area=18)
    jib_rgba = clean_aa_cut(src, jib_mask, blur=0.30)
    # Extend forestay top tip 4px into mast_fore (763, 75) so stay never detaches when mast flexes!
    jb_im = Image.fromarray(jib_rgba, 'RGBA')
    ImageDraw.Draw(jb_im, 'RGBA').line([(763, 74), (776, 84)], fill=(192, 180, 156, 255), width=3)
    save_part('sail_jib_cream', np.array(jb_im, dtype=np.uint8), meta, pad=2)

    # ── 14. FORE BLUE SAIL (tattered indigo fore sail + inpainted backing behind jib!) ──
    fore_blue_poly = poly_mask(H, W, [
        (694, 198), (772, 173), (824, 210), (864, 218), (930, 290),
        (1042, 380), (1076, 415), (1074, 428), (1010, 418), (890, 426),
        (840, 434), (776, 424), (700, 436), (694, 424), (722, 326),
        (718, 252), (694, 206),
    ])
    fore_blue_mask = solid & fore_blue_poly & (~jib_mask) & (~pf_r_mask) & (~pf_w_mask)
    # Exclude warm brown horizontal yardarm & vertical fore mast at exposed gaps
    fore_wood = (rb > 10) & (lum < 142)
    fore_blue_mask &= ~fore_wood
    # Keep tiny dark shadow right under crow's nest diagonal stay (775..810, 175..215)
    fore_blue_mask = keep_largest_cc(fore_blue_mask, min_area=80)
    fb_rgba = clean_aa_cut(src, fore_blue_mask, blur=0.35)
    fb_rgb, fb_a = fb_rgba[..., :3].copy(), fb_rgba[..., 3].copy()

    # Inpaint continuous diagonal slate-blue cloth backing behind jib overlap (x=924..1026, y=282..374)!
    jib_overlap_zone = poly_mask(H, W, [
        (924, 286), (972, 322), (1026, 368), (944, 376), (924, 315),
    ]) & (fb_a < 180)
    if jib_overlap_zone.any():
        py0, py1, px0, px1 = 272, 392, 895, 1040
        sub_rgb = fb_rgb[py0:py1, px0:px1].copy()
        sub_valid = fb_a[py0:py1, px0:px1] > 180
        sub_m = jib_overlap_zone[py0:py1, px0:px1].astype(np.uint8) * 255
        if sub_valid.any():
            mean_fb = sub_rgb[sub_valid].mean(0) * 0.90  # subtle shadow under jib
            sub_tmp = np.where(sub_valid[..., None], sub_rgb, mean_fb).astype(np.uint8)
            inp = cv2.inpaint(sub_tmp[..., ::-1], sub_m, 11, cv2.INPAINT_NS)[..., ::-1]
            inp = add_gouache_grain(np.dstack([inp, np.full(inp.shape[:2], 255, np.uint8)]), 3.8, 22)[..., :3]
            mb = sub_m > 0
            fb_rgb[py0:py1, px0:px1][mb] = inp[mb]
            fb_a[py0:py1, px0:px1][mb] = 255
    # Note: do NOT paint blue over the visible horizontal fore yardarm! Keep top edge crisp right under yardarm.
    fore_blue_poly_fix = None
    save_part('sail_fore_blue', np.dstack([fb_rgb, fb_a]), meta, pad=2)

    # ── 15. AFT MAST (vertical pole + iron base collar + crow's nest + yardarm + diagonal gaff spar!) ──
    mast_aft_poly = poly_mask(H, W, [
        (444, 8), (476, 8), (476, 94), (512, 94), (512, 150),
        (588, 168), (586, 192), (484, 192), (498, 530), (442, 530),
        (444, 180), (328, 156), (328, 134), (414, 134), (414, 94), (444, 94),
    ])
    gaff_spar_poly = poly_mask(H, W, [
        (206, 110), (222, 108), (402, 246), (392, 260), (206, 122),
    ])
    # Extract unoccluded mast/nest/yardarm/collar + diagonal gaff spar
    mast_aft_mask = solid & (mast_aft_poly | (gaff_spar_poly & is_wood_spar)) & (~main_mask) & (~pen_aft_mask) & (~pa_r_mask) & (~pa_w_mask) & (~aft_blue_mask)
    mast_aft_rgba = clean_aa_cut(src, mast_aft_mask, blur=0.30)

    # Sample exposed vertical wood mast cylinder profile at y=445..465 (x=454..484)
    sample_a = src[446:466, 455:483, :3].astype(np.float32).mean(0)
    # Paint solid vertical wooden mast shaft BEHIND sail_main_anchor (y=152..435)!
    paint_vertical_mast_shaft(
        mast_aft_rgba,
        x_left_top=452.5, x_right_top=472.5, y_top=148,
        x_left_bot=454.5, x_right_bot=482.5, y_bot=442,
        sample_row_rgb=sample_a,
        only_where_empty=True,
        seed=41,
    )
    # Extend horizontal yardarm & continuous diagonal gaff spar (connecting cleanly all the way into aft mast behind main sail!)
    ma_im = Image.fromarray(mast_aft_rgba, 'RGBA')
    mad = ImageDraw.Draw(ma_im, 'RGBA')
    mad.line([(216, 118), (458, 298)], fill=(96, 77, 54, 255), width=11)
    mad.line([(218, 115), (458, 294)], fill=(128, 106, 78, 255), width=4)
    # Extend yardarm continuous underside behind sail_main_anchor top tie (344..574)
    mad.polygon([(336, 145), (576, 177), (576, 185), (336, 155)], fill=(86, 68, 46, 255))
    # Re-stamp crisp visible mast_aft pixels on top so ZERO visible art shifts!
    ma_arr = np.array(ma_im, dtype=np.uint8)
    orig_ma = clean_aa_cut(src, mast_aft_mask, blur=0.25)
    oma = orig_ma[..., 3:4].astype(np.float32) / 255.0
    ma_arr[..., :3] = (ma_arr[..., :3] * (1 - oma) + orig_ma[..., :3] * oma).astype(np.uint8)
    ma_arr[..., 3] = np.maximum(ma_arr[..., 3], orig_ma[..., 3])
    # Extend grey iron mast collar 16px down behind hull rail (y=526..542)
    ref_collar = src[518, 449:495, :3].astype(np.float32)
    for y in range(525, 542):
        ma_arr[y, 449:495, :3] = np.clip(ref_collar * (1.0 - (y - 524) * 0.01), 0, 255).astype(np.uint8)
        ma_arr[y, 449:495, 3] = 255
    save_part('mast_aft', ma_arr, meta, pad=2)

    # ── 16. FORE MAST (vertical pole + crow's nest + yardarm + inpainted shaft!) ──
    mast_fore_poly = poly_mask(H, W, [
        (756, 40), (784, 40), (784, 128), (820, 128), (820, 188),
        (866, 206), (864, 226), (788, 224), (792, 484), (756, 484),
        (758, 212), (682, 206), (682, 188), (724, 188), (724, 128), (756, 128),
    ])
    mast_fore_mask = solid & mast_fore_poly & (~fore_blue_mask) & (~pen_fore_mask) & (~jib_mask) & (~pf_r_mask) & (~hull_mask)
    mast_fore_rgba = clean_aa_cut(src, mast_fore_mask, blur=0.30)

    # Sample exposed vertical wood mast profile at y=425..455 (x=762..785)
    sample_f = src[428:452, 762:786, :3].astype(np.float32).mean(0)
    paint_vertical_mast_shaft(
        mast_fore_rgba,
        x_left_top=762.5, x_right_top=778.5, y_top=182,
        x_left_bot=761.5, x_right_bot=785.5, y_bot=425,
        sample_row_rgb=sample_f,
        only_where_empty=True,
        seed=42,
    )
    # Continuous yardarm behind fore sail upper attachment (694..858)
    mf_im = Image.fromarray(mast_fore_rgba, 'RGBA')
    ImageDraw.Draw(mf_im, 'RGBA').polygon([(690, 196), (858, 215), (858, 223), (690, 204)], fill=(90, 72, 50, 255))
    mf_arr = np.array(mf_im, dtype=np.uint8)
    orig_mf = clean_aa_cut(src, mast_fore_mask, blur=0.25)
    omf = orig_mf[..., 3:4].astype(np.float32) / 255.0
    mf_arr[..., :3] = (mf_arr[..., :3] * (1 - omf) + orig_mf[..., :3] * omf).astype(np.uint8)
    mf_arr[..., 3] = np.maximum(mf_arr[..., 3], orig_mf[..., 3])
    # Extend mast bottom 18px behind fore hull gunwale (y=476..494)
    for y in range(474, 494):
        mf_arr[y, 762:786, :3] = np.clip(sample_f * (1.0 - (y - 473) * 0.012), 0, 255).astype(np.uint8)
        mf_arr[y, 762:786, 3] = 255
    save_part('mast_fore', mf_arr, meta, pad=2)

    # ── 17. PROCEDURAL LINELESS MATTE-GOUACHE VFX PARTS (V3) ─────────────────
    # Funnel steam/smoke puffs (3 distinct lineless billowing clouds centered at funnel_top (645, 398))
    save_local_part('smoke_funnel_a', make_smoke_puff(
        122, 94,
        [(46, 54, 28, 22, 8), (76, 48, 26, 21, 8), (58, 34, 24, 19, 7), (30, 50, 18, 15, 7)],
        seed=201,
    ), 645.0, 392.0, meta)
    save_local_part('smoke_funnel_b', make_smoke_puff(
        138, 104,
        [(52, 58, 32, 25, 9), (88, 52, 30, 23, 8), (66, 36, 28, 21, 8), (30, 54, 20, 17, 7), (104, 46, 18, 14, 7)],
        seed=202,
    ), 645.0, 392.0, meta)
    save_local_part('smoke_funnel_c', make_smoke_puff(
        152, 110,
        [(48, 56, 34, 26, 9), (88, 60, 34, 25, 9), (70, 38, 30, 22, 8), (114, 50, 22, 17, 7), (26, 52, 20, 16, 7)],
        seed=203,
    ), 645.0, 392.0, meta)

    # Directional angular gouache broadside muzzle blasts (C1/C2 down-left, C3 down-right!)
    save_local_part('cannon_flash_1', make_cannon_flash(128, 114, seed=301, dir_x=-1.0), 388.0, 601.0, meta)
    save_local_part('cannon_flash_2', make_cannon_flash(132, 118, seed=302, dir_x=-1.0), 517.0, 604.5, meta)
    save_local_part('cannon_flash_3', make_cannon_flash(128, 114, seed=303, dir_x=1.0),  684.0, 599.0, meta)

    # Cannon lineless multi-tone gunsmoke clouds (soft cream-grey lit puff + cool slate-grey underside, ZERO outlines!)
    gun_pal = (
        (98, 108, 120, 236),   # cool slate-grey underside fold
        (136, 144, 152, 240),  # smoky slate-grey base
        (188, 188, 184, 246),  # soft cream-grey billow mid
        (228, 224, 212, 252),  # sunlit warm cream upper planes
    )
    save_local_part('cannon_smoke_a', make_smoke_puff(
        146, 114,
        [(54, 62, 35, 27, 8), (92, 58, 33, 25, 8), (72, 40, 29, 23, 8), (34, 54, 23, 19, 7)],
        seed=311, palette=gun_pal, drift_left=True,
    ), 394.0, 601.0, meta)
    save_local_part('cannon_smoke_b', make_smoke_puff(
        150, 118,
        [(58, 64, 36, 28, 9), (96, 58, 34, 26, 8), (76, 40, 30, 23, 8), (36, 62, 22, 18, 7)],
        seed=312, palette=gun_pal, drift_left=True,
    ), 523.0, 604.5, meta)
    save_local_part('cannon_smoke_c', make_smoke_puff(
        148, 114,
        [(54, 58, 35, 26, 8), (92, 62, 34, 27, 9), (72, 38, 29, 22, 7), (32, 60, 22, 18, 7)],
        seed=313, palette=gun_pal, drift_left=True,
    ), 678.0, 599.0, meta)

    # Secondary sheared trailing gunsmoke wisp cloud (replaces old hollow cartoon circle `cannon_ring`!)
    save_local_part('cannon_ring', make_cannon_smoke_wisp(156, 106, seed=319), 523.0, 604.5, meta)

    # Snapped-rope yellow-ochre spark shards at both pulley mastheads
    save_local_part('stun_sparks_a', make_stun_sparks(126, 126, seed=401), 339.5, 276.5, meta)
    save_local_part('stun_sparks_b', make_stun_sparks(126, 126, seed=402), 695.5, 286.0, meta)

    # 3 genuinely distinct asymmetric short-lived gouache spray plumes for `die` / `revive` (ZERO frozen scallops!)
    save_local_part('sink_splash_a', make_sink_splash(248, 226, seed=501, style='stern_plume'), 250.0, 604.0, meta)
    save_local_part('sink_splash_c', make_sink_splash(268, 244, seed=503, style='mid_geyser'),  520.0, 596.0, meta)
    save_local_part('sink_splash_b', make_sink_splash(244, 214, seed=502, style='bow_fan'),     745.0, 608.0, meta)

    # Sleek translucent prow sea-mist & cutwater wake ribbons (ZERO opaque snowbank stickers!)
    save_local_part('bow_spray_a', make_bow_spray(158, 72, seed=551, airborne=False), 946.0, 678.0, meta)
    save_local_part('bow_spray_b', make_bow_spray(166, 84, seed=552, airborne=True),  962.0, 668.0, meta)

    # 4 distinct tumbling flat-gouache wooden hull-plank & armor splinters for `die` Stage 1
    save_local_part('debris_plank_1', make_hull_plank_splinter(1), 520.0, 505.0, meta)
    save_local_part('debris_plank_2', make_hull_plank_splinter(2), 585.0, 495.0, meta)
    save_local_part('debris_plank_3', make_hull_plank_splinter(3), 635.0, 490.0, meta)
    save_local_part('debris_plank_4', make_hull_plank_splinter(4), 470.0, 515.0, meta)

    # Sleek broken-arc warm-brass boarding whistle ripples rising from funnel_top
    save_local_part('horn_wave_a', make_horn_wave(186, 92, double_arc=False), 645.0, 384.0, meta)
    save_local_part('horn_wave_b', make_horn_wave(236, 114, double_arc=True), 645.0, 368.0, meta)

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8', newline='\n')
    print(f'Extracted & generated {len(meta)} parts -> {PARTS}')

    # ── 18. DIAGNOSTIC VISUAL SHEETS: contact grid + rest-pose recomposition diff ──
    rest_order = [
        'bowsprit',
        'pennant_aft', 'sail_aft_blue', 'mast_aft',
        'pennant_fore', 'mast_fore', 'sail_fore_blue',
        'sail_main_anchor', 'sail_jib_cream',
        'pulley_aft_rope', 'pulley_aft_wheel',
        'pulley_fore_rope', 'pulley_fore_wheel',
        'funnel_stack',
        'stern_lantern',
        'hull_body',
        'cannon_1', 'cannon_2', 'cannon_3',
        'prow_crest',
        'water_foam_base',
    ]
    comp = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for n in rest_order:
        pim = Image.open(PARTS / f'{n}.png').convert('RGBA')
        comp.alpha_composite(pim, (int(round(meta[n]['x'])), int(round(meta[n]['y']))))
    comp_arr = np.array(comp, dtype=np.float32)
    src_f = src.astype(np.float32)

    def premul(x):
        return x[..., :3] * (x[..., 3:4] / 255.0)

    diff = np.abs(premul(comp_arr) - premul(src_f))
    mae_all = float(diff.mean())
    op = src[..., 3] > 180
    mae_op = float(diff[op].mean())
    print(f'Rest recomposition vs cleaned source: MAE_all={mae_all:.3f}, MAE_opaque={mae_op:.3f}')

    # Save 3-panel rest recomposition verification
    pw, ph = 617, 362
    check = Image.new('RGB', (pw * 3, ph + 28), (18, 22, 30))
    cd = ImageDraw.Draw(check)
    cd.text((10, 6), f'Rest Recomp Check | MAE_all={mae_all:.2f} | MAE_opaque={mae_op:.2f} | white holes cleaned', fill=(245, 236, 210))
    for i, (lbl, arr_in) in enumerate([
        ('CLEANED SOURCE', src),
        ('RECOMPOSITED (21 parts)', np.array(comp)),
        ('DIFF x6 (backing ok!)', np.dstack([np.clip(diff * 6, 0, 255).astype(np.uint8), np.full((H, W), 255, np.uint8)])),
    ]):
        bg = Image.new('RGBA', (W, H), (28, 42, 62, 255))
        bg.alpha_composite(Image.fromarray(arr_in, 'RGBA'))
        sm = bg.convert('RGB').resize((pw, ph), Image.Resampling.LANCZOS)
        check.paste(sm, (i * pw, 28))
        cd.text((i * pw + 8, 34), lbl, fill=(255, 232, 130))
    check.save(TMP / 'rest_recomp_check.png')

    # Save contact sheet of ALL parts (including procedural VFX!)
    names = list(meta.keys())
    cols = 6
    rows = math.ceil(len(names) / cols)
    tw, th = 220, 150
    sheet = Image.new('RGB', (cols * tw, rows * th + 28), (22, 28, 38))
    sd = ImageDraw.Draw(sheet)
    sd.text((10, 6), f'All {len(names)} Extracted + Procedural Gouache VFX Parts (dark slate backdrop)', fill=(245, 236, 210))
    for i, n in enumerate(names):
        r_i, c_i = divmod(i, cols)
        x0, y0 = c_i * tw, 28 + r_i * th
        sd.rectangle([x0 + 1, y0 + 1, x0 + tw - 2, y0 + th - 2], fill=(32, 44, 62), outline=(72, 86, 108))
        pim = Image.open(PARTS / f'{n}.png').convert('RGBA')
        sc = min((tw - 14) / pim.width, (th - 28) / pim.height, 1.0)
        nw, nh = max(1, int(round(pim.width * sc))), max(1, int(round(pim.height * sc)))
        pr = pim.resize((nw, nh), Image.Resampling.LANCZOS)
        tile = Image.new('RGBA', (tw - 4, th - 4), (32, 44, 62, 255))
        tile.alpha_composite(pr, ((tw - 4 - nw) // 2, 20 + (th - 26 - nh) // 2))
        sheet.paste(tile.convert('RGB'), (x0 + 2, y0 + 2))
        sd.text((x0 + 6, y0 + 4), f'{n} ({pim.width}x{pim.height})', fill=(248, 232, 184))
    sheet.save(TMP / 'parts_contact.png')


if __name__ == '__main__':
    main()
