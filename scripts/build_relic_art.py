#!/usr/bin/env python3
"""Post-process a source lineless relic illustration into official vanilla-spec STS2 relic assets.

Measured directly from official SlayTheSpire2.pck vanilla relics:
  - images/relics/<slug>.png                                     (256x256 RGBA: lineless art max=232 + 10.0px RGBA(0,0,0,128) outer shadow)
  - images/relics/<slug>_packed.png                              (85x85 RGBA: 100% lineless art max=78, zero baked black outline)
  - images/atlases/relic_outline_atlas.sprites/<slug>_outline.png (85x85 white RGBA silhouette dilated 3.16px)
  - images/atlases/relic_atlas.sprites/<slug>.tres               (AtlasTexture 85x85)
  - images/atlases/relic_outline_atlas.sprites/<slug>.tres       (AtlasTexture 85x85)
"""

from __future__ import annotations

import argparse
from collections import deque
from pathlib import Path
import numpy as np
from PIL import Image
from scipy.ndimage import binary_dilation, binary_erosion, distance_transform_edt

ROOT = Path(__file__).resolve().parents[1]


def extract_relic_from_dark(src: Image.Image, punch_dark_holes: bool = False) -> Image.Image:
    """Remove solid flat dark slate (#181c22) exterior background from lineless STS2 relic art."""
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

    # Optional: punch genuine enclosed flat-#181c22 air holes (string loops, hourglass pillar gaps, coil gaps).
    if punch_dark_holes:
        hole_cand = clean_fg & (dist_bg < 22.0)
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
                    if len(hcomp) >= 24:
                        for cy, cx in hcomp:
                            clean_fg[cy, cx] = False

    eroded = binary_erosion(clean_fg, iterations=2)
    dilated = binary_dilation(clean_fg, iterations=1)
    boundary = dilated & (~eroded)

    _, nearest_idx = distance_transform_edt(~eroded, return_indices=True)
    out = arr.copy()
    out[~dilated, 3] = 0.0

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


def add_vanilla_relic_stroke(lineless_256: Image.Image, radius_px: float = 10.0, stroke_alpha: int = 128) -> Image.Image:
    """Composite Mega Crit's exact 256x256 relic outer shadow stroke (10px RGBA(0,0,0,128))."""
    arr = np.array(lineless_256, dtype=np.float32)
    mask = arr[:, :, 3] >= 48.0
    dist = distance_transform_edt(~mask)
    stroke_a = np.clip((radius_px + 0.5 - dist) / 1.2, 0.0, 1.0) * float(stroke_alpha)
    stroke_arr = np.zeros_like(arr, dtype=np.uint8)
    stroke_arr[:, :, 3] = np.clip(np.round(stroke_a), 0, 255).astype(np.uint8)
    comp = Image.fromarray(stroke_arr, "RGBA")
    comp.alpha_composite(lineless_256)
    return comp


def build_white_outline(packed_85: Image.Image, radius_px: float = 3.16, feather_px: float = 1.0) -> Image.Image:
    """Generate vanilla-spec 85x85 solid-white dilated silhouette outline texture."""
    arr = np.array(packed_85, dtype=np.float32)
    mask = arr[:, :, 3] >= 50.0
    dist = distance_transform_edt(~mask)
    alpha = np.clip((radius_px + feather_px * 0.5 - dist) / max(feather_px, 0.01), 0.0, 1.0)
    alpha = np.where(mask, 1.0, alpha)

    out = np.zeros(arr.shape, dtype=np.uint8)
    visible = alpha > 0.004
    out[visible, 0] = 255
    out[visible, 1] = 255
    out[visible, 2] = 255
    out[:, :, 3] = np.clip(np.round(alpha * 255.0), 0, 255).astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def write_atlas_tres(path: Path, png_res_path: str, size: int = 85) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    content = (
        '[gd_resource type="AtlasTexture" load_steps=2 format=3]\n\n'
        f'[ext_resource type="Texture2D" path="{png_res_path}" id="1"]\n\n'
        '[resource]\n'
        'atlas = ExtResource("1")\n'
        f'region = Rect2(0, 0, {size}, {size})\n'
    )
    path.write_text(content, encoding="utf-8")


def compose_nrelic(packed_85: Image.Image, outline_85: Image.Image, modulate: tuple[float, float, float, float] = (0.0, 0.0, 0.0, 0.502)) -> Image.Image:
    ol = np.array(outline_85, dtype=np.float32)
    ol[:, :, 0] *= modulate[0]
    ol[:, :, 1] *= modulate[1]
    ol[:, :, 2] *= modulate[2]
    ol[:, :, 3] *= modulate[3]
    comp = Image.new("RGBA", packed_85.size, (0, 0, 0, 0))
    comp.alpha_composite(Image.fromarray(np.clip(ol, 0, 255).astype(np.uint8), "RGBA"))
    comp.alpha_composite(packed_85)
    return comp


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--slug", required=True, help="Snake-case relic ID, e.g. things_hot_wax_parcel")
    parser.add_argument("--source", required=True, type=Path, help="Raw generated image on flat #181c22 background")
    parser.add_argument("--punch-dark-holes", action="store_true", help="Punch enclosed flat #181c22 air holes (loops/pillar gaps)")
    args = parser.parse_args()

    raw = Image.open(args.source)
    extracted = extract_relic_from_dark(raw, punch_dark_holes=args.punch_dark_holes)
    lineless_256 = crop_and_fit(extracted, canvas_size=256, max_extent=232)
    big_256 = add_vanilla_relic_stroke(lineless_256, radius_px=10.0, stroke_alpha=128)
    packed_85 = crop_and_fit(extracted, canvas_size=85, max_extent=78)
    outline_85 = build_white_outline(packed_85, radius_px=3.16, feather_px=1.0)

    big_path = ROOT / "images" / "relics" / f"{args.slug}.png"
    packed_path = ROOT / "images" / "relics" / f"{args.slug}_packed.png"
    outline_path = ROOT / "images" / "atlases" / "relic_outline_atlas.sprites" / f"{args.slug}_outline.png"
    atlas_tres = ROOT / "images" / "atlases" / "relic_atlas.sprites" / f"{args.slug}.tres"
    outline_tres = ROOT / "images" / "atlases" / "relic_outline_atlas.sprites" / f"{args.slug}.tres"

    big_path.parent.mkdir(parents=True, exist_ok=True)
    outline_path.parent.mkdir(parents=True, exist_ok=True)

    big_256.save(big_path)
    packed_85.save(packed_path)
    outline_85.save(outline_path)
    write_atlas_tres(atlas_tres, f"res://images/relics/{args.slug}_packed.png", 85)
    write_atlas_tres(outline_tres, f"res://images/atlases/relic_outline_atlas.sprites/{args.slug}_outline.png", 85)
    print(f"Wrote shipped relic assets for {args.slug} (256 + 85 packed + 85 outline + .tres)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
