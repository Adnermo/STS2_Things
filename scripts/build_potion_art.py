#!/usr/bin/env python3
"""Post-process a source potion illustration into vanilla-spec STS2 potion assets.

Produces:
  - images/potions/large/<slug>.png                           (256x256 RGBA)
  - images/potions/<slug>_packed.png                          (80x80 RGBA)
  - images/atlases/potion_outline_atlas.sprites/<slug>_outline.png (80x80 white RGBA)
  - images/atlases/potion_atlas.sprites/<slug>.tres           (AtlasTexture 80x80)
  - images/atlases/potion_outline_atlas.sprites/<slug>.tres   (AtlasTexture 80x80)
"""

from __future__ import annotations

import argparse
from collections import deque
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]


def extract_foreground_from_white(src: Image.Image, punch_white_holes: bool = False) -> Image.Image:
    """Remove solid white exterior background (and optional enclosed ring holes) with zero-halo matting."""
    rgba = src.convert("RGBA")
    arr = np.array(rgba, dtype=np.float32)
    h, w, _ = arr.shape
    rgb = arr[:, :, :3]

    # Sample corner background color (should be near 255,255,255).
    corners = np.concatenate([
        rgb[:12, :12].reshape(-1, 3),
        rgb[:12, -12:].reshape(-1, 3),
        rgb[-12:, :12].reshape(-1, 3),
        rgb[-12:, -12:].reshape(-1, 3),
    ], axis=0)
    bg = np.median(corners, axis=0)
    dist_bg = np.linalg.norm(rgb - bg, axis=2)

    # 1) Flood-fill pure exterior background from all 4 border edges.
    bg_candidate = (dist_bg < 28.0) & (arr[:, :, 3] > 0)
    # Also treat already-transparent pixels as exterior.
    bg_candidate |= (arr[:, :, 3] < 20.0)

    exterior = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()
    for x in range(w):
        if bg_candidate[0, x] and not exterior[0, x]:
            exterior[0, x] = True
            q.append((0, x))
        if bg_candidate[h - 1, x] and not exterior[h - 1, x]:
            exterior[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if bg_candidate[y, 0] and not exterior[y, 0]:
            exterior[y, 0] = True
            q.append((y, 0))
        if bg_candidate[y, w - 1] and not exterior[y, w - 1]:
            exterior[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not exterior[ny, nx] and bg_candidate[ny, nx]:
                exterior[ny, nx] = True
                q.append((ny, nx))

    fg = ~exterior

    # 2) Keep only the largest connected foreground component (drops detached specks).
    visited = np.zeros((h, w), dtype=bool)
    best_comp: list[tuple[int, int]] = []
    for y in range(h):
        for x in range(w):
            if fg[y, x] and not visited[y, x]:
                comp: list[tuple[int, int]] = []
                cq: deque[tuple[int, int]] = deque([(y, x)])
                visited[y, x] = True
                while cq:
                    cy, cx = cq.popleft()
                    comp.append((cy, cx))
                    for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                        if 0 <= ny < h and 0 <= nx < w and fg[ny, nx] and not visited[ny, nx]:
                            visited[ny, nx] = True
                            cq.append((ny, nx))
                if len(comp) > len(best_comp):
                    best_comp = comp

    clean_fg = np.zeros((h, w), dtype=bool)
    for cy, cx in best_comp:
        clean_fg[cy, cx] = True

    # 2b) Optionally punch enclosed pure-white holes (e.g. inside metal cap rings/loops)
    # that are surrounded by dark charcoal contour pixels (checked 3-5px out to skip AA fringe).
    if punch_white_holes:
        hole_cand = clean_fg & (dist_bg < 36.0) & ((rgb.max(axis=2) - rgb.min(axis=2)) < 18.0)
        hvis = np.zeros((h, w), dtype=bool)
        lum_all = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
        for y in range(h):
            for x in range(w):
                if hole_cand[y, x] and not hvis[y, x]:
                    hcomp: list[tuple[int, int]] = []
                    hq: deque[tuple[int, int]] = deque([(y, x)])
                    hvis[y, x] = True
                    while hq:
                        cy, cx = hq.popleft()
                        hcomp.append((cy, cx))
                        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                            if 0 <= ny < h and 0 <= nx < w and hole_cand[ny, nx] and not hvis[ny, nx]:
                                hvis[ny, nx] = True
                                hq.append((ny, nx))
                    if len(hcomp) < 12:
                        continue
                    # Sample a ring 4px around the component boundary to verify dark metal/ink framing.
                    ring_lums: list[float] = []
                    hset = set(hcomp)
                    for cy, cx in hcomp:
                        for dy, dx in ((-4, 0), (4, 0), (0, -4), (0, 4)):
                            ny, nx = cy + dy, cx + dx
                            if 0 <= ny < h and 0 <= nx < w and (ny, nx) not in hset and not hole_cand[ny, nx]:
                                ring_lums.append(float(lum_all[ny, nx]))
                    if ring_lums and float(np.median(ring_lums)) < 100.0:
                        for cy, cx in hcomp:
                            clean_fg[cy, cx] = False

    # 3) Compute a 3px exterior fringe band touching clean_fg for smooth de-whitened alpha.
    dilated = clean_fg.copy()
    for _ in range(2):
        d = dilated.copy()
        d[1:, :] |= dilated[:-1, :]
        d[:-1, :] |= dilated[1:, :]
        d[:, 1:] |= dilated[:, :-1]
        d[:, :-1] |= dilated[:, 1:]
        dilated = d

    eroded = clean_fg.copy()
    for _ in range(2):
        e = eroded.copy()
        e[1:, :] &= eroded[:-1, :]
        e[:-1, :] &= eroded[1:, :]
        e[:, 1:] &= eroded[:, :-1]
        e[:, :-1] &= eroded[:, 1:]
        eroded = e

    # Boundary zone where outer charcoal contour anti-aliases against white background.
    boundary = dilated & (~eroded)
    out = arr.copy()
    out[~dilated, 3] = 0.0

    # Estimate dark contour color from inner rim pixels (clean_fg & ~eroded).
    rim = clean_fg & (~eroded)
    rim_rgb = rgb[rim]
    if len(rim_rgb) > 0:
        lum_rim = 0.299 * rim_rgb[:, 0] + 0.587 * rim_rgb[:, 1] + 0.114 * rim_rgb[:, 2]
        dark_pixels = rim_rgb[lum_rim < 95.0]
        contour_rgb = np.median(dark_pixels, axis=0) if len(dark_pixels) > 10 else np.array([29.0, 33.0, 40.0])
    else:
        contour_rgb = np.array([29.0, 33.0, 40.0])

    # Un-premultiply white-blended boundary pixels cleanly.
    bg_lum = float(0.299 * bg[0] + 0.587 * bg[1] + 0.114 * bg[2])
    ct_lum = float(0.299 * contour_rgb[0] + 0.587 * contour_rgb[1] + 0.114 * contour_rgb[2])
    denom = max(bg_lum - ct_lum, 1.0)

    by, bx = np.where(boundary)
    for y, x in zip(by, bx):
        px = rgb[y, x]
        # Only de-whiten pixels that are neutral/low-saturation blends toward white background.
        sat = float(px.max() - px.min())
        px_lum = float(0.299 * px[0] + 0.587 * px[1] + 0.114 * px[2])
        if not clean_fg[y, x]:
            # Exterior anti-aliasing fringe
            alpha = np.clip((bg_lum - px_lum) / denom, 0.0, 1.0)
            if alpha < 0.04:
                out[y, x, 3] = 0.0
            else:
                out[y, x, :3] = contour_rgb
                out[y, x, 3] = alpha * 255.0
        elif sat < 35.0 and px_lum > ct_lum + 15.0:
            # Interior edge pixel partially mixed with white background
            alpha = np.clip((bg_lum - px_lum) / denom, 0.0, 1.0)
            out[y, x, :3] = contour_rgb
            out[y, x, 3] = alpha * 255.0

    # Zero RGB on fully transparent pixels to avoid bilinear white bleed.
    zero_a = out[:, :, 3] < 1.0
    out[zero_a] = 0.0
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA")


def extract_foreground_from_dark(
    src: Image.Image,
    punch_dark_holes: bool = False,
    punch_all_dark_holes: bool = False,
    keep_painted_glass: bool = False,
) -> Image.Image:
    """Remove solid flat dark slate exterior background from lineless STS2 potion art with clean edge matting."""
    from scipy.ndimage import binary_dilation, binary_erosion, distance_transform_edt

    rgba = src.convert("RGBA")
    arr = np.array(rgba, dtype=np.float32)
    h, w, _ = arr.shape
    rgb = arr[:, :, :3]

    corners = np.concatenate([
        rgb[:12, :12].reshape(-1, 3),
        rgb[:12, -12:].reshape(-1, 3),
        rgb[-12:, :12].reshape(-1, 3),
        rgb[-12:, -12:].reshape(-1, 3),
    ], axis=0)
    bg = np.median(corners, axis=0)
    dist_bg = np.linalg.norm(rgb - bg, axis=2)

    bg_candidate = (dist_bg < 24.0) | (arr[:, :, 3] < 20.0)
    exterior = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()
    for x in range(w):
        if bg_candidate[0, x] and not exterior[0, x]:
            exterior[0, x] = True
            q.append((0, x))
        if bg_candidate[h - 1, x] and not exterior[h - 1, x]:
            exterior[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if bg_candidate[y, 0] and not exterior[y, 0]:
            exterior[y, 0] = True
            q.append((y, 0))
        if bg_candidate[y, w - 1] and not exterior[y, w - 1]:
            exterior[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not exterior[ny, nx] and bg_candidate[ny, nx]:
                exterior[ny, nx] = True
                q.append((ny, nx))

    fg = ~exterior
    visited = np.zeros((h, w), dtype=bool)
    best_comp: list[tuple[int, int]] = []
    for y in range(h):
        for x in range(w):
            if fg[y, x] and not visited[y, x]:
                comp: list[tuple[int, int]] = []
                cq: deque[tuple[int, int]] = deque([(y, x)])
                visited[y, x] = True
                while cq:
                    cy, cx = cq.popleft()
                    comp.append((cy, cx))
                    for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                        if 0 <= ny < h and 0 <= nx < w and fg[ny, nx] and not visited[ny, nx]:
                            visited[ny, nx] = True
                            cq.append((ny, nx))
                if len(comp) > len(best_comp):
                    best_comp = comp

    clean_fg = np.zeros((h, w), dtype=bool)
    for cy, cx in best_comp:
        clean_fg[cy, cx] = True

    glass_cavity_mask = np.zeros((h, w), dtype=bool)
    hole_cand = clean_fg & (dist_bg < 28.0)
    hvis = np.zeros((h, w), dtype=bool)
    for y in range(h):
        for x in range(w):
            if hole_cand[y, x] and not hvis[y, x]:
                hcomp: list[tuple[int, int]] = []
                hq: deque[tuple[int, int]] = deque([(y, x)])
                hvis[y, x] = True
                while hq:
                    cy, cx = hq.popleft()
                    hcomp.append((cy, cx))
                    for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                        if 0 <= ny < h and 0 <= nx < w and hole_cand[ny, nx] and not hvis[ny, nx]:
                            hvis[ny, nx] = True
                            hq.append((ny, nx))
                if len(hcomp) < 24:
                    continue
                # Classify enclosed dark pocket: warm metal/clay ring hole vs empty glass cavity.
                hset = set(hcomp)
                ring_rgbs: list[np.ndarray] = []
                for cy, cx in hcomp:
                    for dy, dx in ((-5, 0), (5, 0), (0, -5), (0, 5)):
                        ny, nx = cy + dy, cx + dx
                        if 0 <= ny < h and 0 <= nx < w and (ny, nx) not in hset and not hole_cand[ny, nx] and clean_fg[ny, nx]:
                            ring_rgbs.append(rgb[ny, nx])
                is_warm_handle_hole = punch_all_dark_holes
                if not is_warm_handle_hole and punch_dark_holes and ring_rgbs:
                    rr = np.array(ring_rgbs)
                    warm_ratio = float(np.mean((rr[:, 0] > rr[:, 2] + 10.0) & (rr[:, 0] < 215.0)))
                    if warm_ratio > 0.72:
                        is_warm_handle_hole = True
                if is_warm_handle_hole:
                    for cy, cx in hcomp:
                        clean_fg[cy, cx] = False
                elif not keep_painted_glass:
                    for cy, cx in hcomp:
                        glass_cavity_mask[cy, cx] = True

    eroded = binary_erosion(clean_fg, iterations=2)
    dilated = binary_dilation(clean_fg, iterations=1)
    boundary = dilated & (~eroded)

    # Nearest solid interior pixel gives clean un-blended foreground color for AA un-premultiplication.
    solid_inner = eroded & (~glass_cavity_mask)
    _, nearest_idx = distance_transform_edt(~solid_inner, return_indices=True)
    out = arr.copy()
    out[~dilated, 3] = 0.0

    # Convert enclosed empty glass cavities from dark-slate backing into vanilla translucent milky glass.
    if glass_cavity_mask.any():
        # Include 2px soft transition around cavity edge so glass rim blends smoothly into translucent interior.
        cavity_band = binary_dilation(glass_cavity_mask, iterations=2) & clean_fg & (~boundary)
        gy, gx = np.where(cavity_band)
        for y, x in zip(gy, gx):
            d = float(dist_bg[y, x])
            if d < 18.0:
                out[y, x, 0] = 212.0
                out[y, x, 1] = 222.0
                out[y, x, 2] = 232.0
                out[y, x, 3] = 74.0
            elif d < 42.0:
                # Blend smoothly from milky translucent glass to painted glass-rim/liquid edge
                t = (d - 18.0) / 24.0
                out[y, x, :3] = (1.0 - t) * np.array([212.0, 222.0, 232.0]) + t * rgb[y, x]
                out[y, x, 3] = (1.0 - t) * 74.0 + t * 255.0

    by, bx = np.where(boundary)
    for y, x in zip(by, bx):
        ny, nx = int(nearest_idx[0, y, x]), int(nearest_idx[1, y, x])
        fg_est = rgb[ny, nx]
        v = fg_est - bg
        denom = float(np.dot(v, v))
        if denom < 64.0:
            out[y, x, 3] = 255.0 if clean_fg[y, x] else 0.0
            continue
        alpha = float(np.clip(np.dot(rgb[y, x] - bg, v) / denom, 0.0, 1.0))
        if not clean_fg[y, x] and alpha < 0.06:
            out[y, x, 3] = 0.0
        elif alpha < 0.04:
            out[y, x, 3] = 0.0
        else:
            decontam = np.clip((rgb[y, x] - bg * (1.0 - alpha)) / max(alpha, 0.08), 0.0, 255.0)
            out[y, x, :3] = decontam
            out[y, x, 3] = alpha * 255.0

    zero_a = out[:, :, 3] < 1.0
    out[zero_a] = 0.0
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA")


def add_vanilla_large_stroke(lineless_256: Image.Image, radius_px: float = 8.0, stroke_alpha: int = 127) -> Image.Image:
    """Composite Mega Crit's exact 256x256 outer shadow stroke (8px RGBA(0,0,0,127)) behind lineless potion art."""
    from scipy.ndimage import distance_transform_edt

    arr = np.array(lineless_256, dtype=np.float32)
    mask = arr[:, :, 3] >= 48.0
    dist = distance_transform_edt(~mask)
    stroke_a = np.clip((radius_px + 0.5 - dist) / 1.2, 0.0, 1.0) * float(stroke_alpha)
    stroke_arr = np.zeros_like(arr, dtype=np.uint8)
    stroke_arr[:, :, 3] = np.clip(np.round(stroke_a), 0, 255).astype(np.uint8)
    comp = Image.fromarray(stroke_arr, "RGBA")
    comp.alpha_composite(lineless_256)
    return comp


def crop_and_fit(img: Image.Image, canvas_size: int, max_extent: int) -> Image.Image:
    """Tight-crop by alpha > 8 and center-fit into canvas_size x canvas_size."""
    arr = np.array(img)
    ys, xs = np.where(arr[:, :, 3] > 8)
    if len(xs) == 0:
        raise ValueError("Extracted foreground is empty.")
    cropped = img.crop((int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1))
    cw, ch = cropped.size
    scale = min(max_extent / cw, max_extent / ch)
    nw = max(1, int(round(cw * scale)))
    nh = max(1, int(round(ch * scale)))
    resized = cropped.resize((nw, nh), Image.Resampling.LANCZOS)

    canvas = Image.new("RGBA", (canvas_size, canvas_size), (0, 0, 0, 0))
    ox = (canvas_size - nw) // 2
    oy = (canvas_size - nh) // 2
    canvas.alpha_composite(resized, (ox, oy))
    return canvas


def build_white_outline(packed_80: Image.Image, radius_px: float = 2.6, feather_px: float = 1.0) -> Image.Image:
    """Generate vanilla-spec 80x80 solid-white dilated silhouette outline texture."""
    arr = np.array(packed_80, dtype=np.float32)
    h, w, _ = arr.shape
    mask = arr[:, :, 3] >= 50.0

    # Exact Euclidean distance to nearest foreground pixel (80x80 is tiny, O(r^2 * N) is instant).
    ys, xs = np.where(mask)
    yy, xx = np.mgrid[0:h, 0:w]
    min_d2 = np.full((h, w), 1e9, dtype=np.float32)
    r_int = int(np.ceil(radius_px + feather_px)) + 1
    for dy in range(-r_int, r_int + 1):
        for dx in range(-r_int, r_int + 1):
            d2 = float(dx * dx + dy * dy)
            if d2 > (radius_px + feather_px + 0.5) ** 2:
                continue
            shifted = np.zeros((h, w), dtype=bool)
            y_src_start = max(0, -dy)
            y_src_end = min(h, h - dy)
            x_src_start = max(0, -dx)
            x_src_end = min(w, w - dx)
            shifted[y_src_start + dy:y_src_end + dy, x_src_start + dx:x_src_end + dx] = (
                mask[y_src_start:y_src_end, x_src_start:x_src_end]
            )
            min_d2 = np.where(shifted & (d2 < min_d2), d2, min_d2)

    dist = np.sqrt(min_d2)
    alpha = np.clip((radius_px + feather_px * 0.5 - dist) / max(feather_px, 0.01), 0.0, 1.0)
    # Preserve full interior alpha=1.0
    alpha = np.where(mask, 1.0, alpha)

    out = np.zeros((h, w, 4), dtype=np.uint8)
    visible = alpha > 0.004
    out[visible, 0] = 255
    out[visible, 1] = 255
    out[visible, 2] = 255
    out[:, :, 3] = np.clip(np.round(alpha * 255.0), 0, 255).astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def write_atlas_tres(path: Path, png_res_path: str, size: int = 80) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    content = (
        '[gd_resource type="AtlasTexture" load_steps=2 format=3]\n\n'
        f'[ext_resource type="Texture2D" path="{png_res_path}" id="1"]\n\n'
        '[resource]\n'
        'atlas = ExtResource("1")\n'
        f'region = Rect2(0, 0, {size}, {size})\n'
    )
    path.write_text(content, encoding="utf-8")


def compose_npotion(packed_80: Image.Image, outline_80: Image.Image, modulate: tuple[float, float, float, float]) -> Image.Image:
    ol = np.array(outline_80, dtype=np.float32)
    ol[:, :, 0] *= modulate[0]
    ol[:, :, 1] *= modulate[1]
    ol[:, :, 2] *= modulate[2]
    ol[:, :, 3] *= modulate[3]
    comp = Image.new("RGBA", packed_80.size, (0, 0, 0, 0))
    comp.alpha_composite(Image.fromarray(np.clip(ol, 0, 255).astype(np.uint8), "RGBA"))
    comp.alpha_composite(packed_80)
    return comp


def build_comparison_board(
    slug: str,
    large_256: Image.Image,
    packed_80: Image.Image,
    outline_80: Image.Image,
    vanilla_dir: Path,
    out_path: Path,
) -> None:
    """Create side-by-side comparison against real vanilla STS2 potions."""
    refs = ["block_potion", "ship_in_a_bottle", "fortifier", "heart_of_iron", "kings_courage", "strength_potion"]
    w = 24 + 7 * 276
    h = 24 + 280 + 24 + 220 + 24 + 130 + 24
    board = Image.new("RGBA", (w, h), (30, 37, 43, 255))
    draw = ImageDraw.Draw(board)

    # Row 1: 256x256 Large comparison on dark UI tile (mod potion placed in middle slot #3!)
    row1_items = [
        ("block_potion", Image.open(vanilla_dir / "large" / "block_potion.png").convert("RGBA")),
        ("ship_in_a_bottle", Image.open(vanilla_dir / "large" / "ship_in_a_bottle.png").convert("RGBA")),
        ("fortifier", Image.open(vanilla_dir / "large" / "fortifier.png").convert("RGBA")),
        (f"NEW: {slug}", large_256),
        ("heart_of_iron", Image.open(vanilla_dir / "large" / "heart_of_iron.png").convert("RGBA")),
        ("kings_courage", Image.open(vanilla_dir / "large" / "kings_courage.png").convert("RGBA")),
        ("strength_potion", Image.open(vanilla_dir / "large" / "strength_potion.png").convert("RGBA")),
    ]
    for i, (label, im) in enumerate(row1_items):
        x0 = 24 + i * 276
        y0 = 24
        border = (235, 195, 75, 255) if label.startswith("NEW:") else (65, 78, 90, 255)
        draw.rectangle([x0, y0, x0 + 264, y0 + 276], fill=(40, 49, 58, 255), outline=border, width=2)
        board.alpha_composite(im, (x0 + 4, y0 + 4))
        draw.text((x0 + 8, y0 + 260), label, fill=(240, 235, 210, 255) if label.startswith("NEW:") else (210, 220, 230, 255))

    # Row 2: Halo & Edge Quality Audit on pure black, slate dark, mid grey, and light bg + raw outline
    y2 = 24 + 280 + 24
    audit_panels = [
        ("256 on #101419 (dark)", large_256.resize((180, 180), Image.Resampling.LANCZOS), (16, 20, 25, 255)),
        ("256 on #dfe5ec (light)", large_256.resize((180, 180), Image.Resampling.LANCZOS), (223, 229, 236, 255)),
        ("80x80 atlas (2x)", packed_80.resize((160, 160), Image.Resampling.NEAREST), (42, 52, 62, 255)),
        ("80x80 outline raw (2x)", outline_80.resize((160, 160), Image.Resampling.NEAREST), (20, 24, 30, 255)),
        ("NPotion dark shadow (2x)", compose_npotion(packed_80, outline_80, (0, 0, 0, 0.502)).resize((160, 160), Image.Resampling.NEAREST), (45, 55, 65, 255)),
        ("Lab cyan outline (2x)", compose_npotion(packed_80, outline_80, (0.45, 0.85, 1.0, 0.66)).resize((160, 160), Image.Resampling.NEAREST), (45, 55, 65, 255)),
        ("Lab unseen dark (2x)", compose_npotion(
            Image.fromarray((np.array(packed_80, dtype=np.float32) * np.array([0.1, 0.1, 0.1, 1.0])).astype(np.uint8), "RGBA"),
            outline_80, (1.0, 1.0, 1.0, 0.5)
        ).resize((160, 160), Image.Resampling.NEAREST), (32, 38, 46, 255)),
    ]
    for i, (lbl, im, bg) in enumerate(audit_panels):
        x0 = 24 + i * 276
        draw.rectangle([x0, y2, x0 + 264, y2 + 216], fill=bg, outline=(70, 82, 94, 255))
        ox = x0 + (264 - im.width) // 2
        oy = y2 + (192 - im.height) // 2
        board.alpha_composite(im, (ox, oy))
        txt_col = (20, 25, 30, 255) if sum(bg[:3]) > 400 else (225, 232, 238, 255)
        draw.text((x0 + 8, y2 + 196), lbl, fill=txt_col)

    # Row 3: Actual in-game 60x60 top-bar potion belt simulation side by side with vanilla!
    y3 = y2 + 220 + 24
    draw.rectangle([24, y3, w - 24, y3 + 124], fill=(24, 30, 36, 255), outline=(65, 78, 90, 255))
    draw.text((36, y3 + 8), "1:1 In-Game Top-Bar Belt Size (60x60 with NPotion dark outline) & 80x80 Lab Size:", fill=(220, 228, 236, 255))
    belt_items = []
    for n in refs[:3]:
        belt_items.append((n, compose_npotion(
            Image.open(vanilla_dir / "atlas" / f"{n}.png").convert("RGBA"),
            Image.open(vanilla_dir / "outline" / f"{n}.png").convert("RGBA"),
            (0, 0, 0, 0.502),
        )))
    belt_items.append((slug, compose_npotion(packed_80, outline_80, (0, 0, 0, 0.502))))
    for n in refs[3:]:
        belt_items.append((n, compose_npotion(
            Image.open(vanilla_dir / "atlas" / f"{n}.png").convert("RGBA"),
            Image.open(vanilla_dir / "outline" / f"{n}.png").convert("RGBA"),
            (0, 0, 0, 0.502),
        )))

    cx = 40
    for lbl, comp80 in belt_items:
        p60 = comp80.resize((60, 60), Image.Resampling.LANCZOS)
        board.alpha_composite(p60, (cx, y3 + 34))
        draw.text((cx, y3 + 100), lbl[:11], fill=(245, 210, 90, 255) if lbl == slug else (180, 190, 200, 255))
        cx += 92

    cx += 40
    for lbl, comp80 in belt_items:
        board.alpha_composite(comp80, (cx, y3 + 26))
        draw.text((cx, y3 + 108), lbl[:11], fill=(245, 210, 90, 255) if lbl == slug else (180, 190, 200, 255))
        cx += 104

    out_path.parent.mkdir(parents=True, exist_ok=True)
    board.save(out_path)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--slug", required=True, help="Snake-case potion ID, e.g. things_sealing_wax")
    parser.add_argument("--source", required=True, type=Path, help="Raw generated PNG on solid white background")
    parser.add_argument("--vanilla-dir", type=Path, default=None, help="Optional extracted vanilla potions dir for comparison board")
    parser.add_argument("--preview-out", type=Path, default=None, help="Optional output path for comparison sheet")
    parser.add_argument("--preview-only", action="store_true", help="Do not write shipped project assets yet; only render comparison")
    parser.add_argument("--punch-white-holes", action="store_true", help="Punch enclosed pure-white holes inside dark contour rings/handles")
    parser.add_argument("--lineless-dark-bg", action="store_true", help="Extract 100% lineless art from flat dark-slate background and apply vanilla 8px RGBA(0,0,0,127) stroke on large 256x256 only")
    parser.add_argument("--punch-dark-holes", action="store_true", help="With --lineless-dark-bg, punch enclosed dark background holes inside warm metal/clay rings/handles")
    parser.add_argument("--punch-all-dark-holes", action="store_true", help="With --lineless-dark-bg, punch all enclosed dark background holes (e.g. cool-toned ceramic/brass handles with no empty glass cavity)")
    parser.add_argument("--keep-painted-glass", action="store_true", help="With --lineless-dark-bg, preserve shaded dark glass cavities as painted instead of substituting pale milky glass")
    args = parser.parse_args()

    raw = Image.open(args.source)
    if args.lineless_dark_bg:
        extracted = extract_foreground_from_dark(
            raw,
            punch_dark_holes=args.punch_dark_holes,
            punch_all_dark_holes=args.punch_all_dark_holes,
            keep_painted_glass=args.keep_painted_glass,
        )
        lineless_256 = crop_and_fit(extracted, canvas_size=256, max_extent=232)
        large_256 = add_vanilla_large_stroke(lineless_256, radius_px=8.0, stroke_alpha=127)
        packed_80 = crop_and_fit(extracted, canvas_size=80, max_extent=74)
    else:
        extracted = extract_foreground_from_white(raw, punch_white_holes=args.punch_white_holes)
        large_256 = crop_and_fit(extracted, canvas_size=256, max_extent=248)
        packed_80 = crop_and_fit(extracted, canvas_size=80, max_extent=74)
    outline_80 = build_white_outline(packed_80, radius_px=2.6, feather_px=1.0)

    if not args.preview_only:
        large_path = ROOT / "images" / "potions" / "large" / f"{args.slug}.png"
        packed_path = ROOT / "images" / "potions" / f"{args.slug}_packed.png"
        outline_path = ROOT / "images" / "atlases" / "potion_outline_atlas.sprites" / f"{args.slug}_outline.png"
        atlas_tres = ROOT / "images" / "atlases" / "potion_atlas.sprites" / f"{args.slug}.tres"
        outline_tres = ROOT / "images" / "atlases" / "potion_outline_atlas.sprites" / f"{args.slug}.tres"

        large_path.parent.mkdir(parents=True, exist_ok=True)
        packed_path.parent.mkdir(parents=True, exist_ok=True)
        outline_path.parent.mkdir(parents=True, exist_ok=True)

        large_256.save(large_path)
        packed_80.save(packed_path)
        outline_80.save(outline_path)
        write_atlas_tres(atlas_tres, f"res://images/potions/{args.slug}_packed.png", 80)
        write_atlas_tres(outline_tres, f"res://images/atlases/potion_outline_atlas.sprites/{args.slug}_outline.png", 80)
        print(f"Wrote shipped potion assets for {args.slug}:")
        print(f"  {large_path}")
        print(f"  {packed_path}")
        print(f"  {outline_path}")
        print(f"  {atlas_tres}")
        print(f"  {outline_tres}")

    if args.vanilla_dir and args.preview_out:
        build_comparison_board(args.slug, large_256, packed_80, outline_80, args.vanilla_dir, args.preview_out)
        print(f"Wrote comparison board: {args.preview_out}")

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
