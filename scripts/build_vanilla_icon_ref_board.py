#!/usr/bin/env python3
"""Build clean, zero-text official vanilla STS2 reference boards on flat #181c22.

Strips Mega Crit's programmatic semi-transparent black outer shadow stroke
(potions: 8px RGBA(0,0,0,127); relics: 10px RGBA(0,0,0,128)) from unpacked
vanilla 256x256 PNGs so image generators see the true 100% lineless interior
painting without baking a dark sticker outline.

Examples:
  # 2x2 unstroked potion board (556x556 matching 2026-12-04 21+4 restyle)
  python scripts/build_vanilla_icon_ref_board.py potion \
    --refs block_potion fortifier heart_of_iron blood_potion \
    --out tmp/ref_potion_board.png

  # 2x2 unstroked potion board at 1024x1024 (matching v6 event potions)
  python scripts/build_vanilla_icon_ref_board.py potion \
    --refs kings_courage strength_potion energy_potion block_potion \
    --tile-size 512 --gap 0 --margin 0 --out tmp/ref_rum_board.png

  # Default 4x3 (12-relic) canonical vanilla relic reference board (unstroked)
  python scripts/build_vanilla_icon_ref_board.py relic --out tmp/ref_relic_board.png

  # Custom 2x2 ticket/book relic board keeping vanilla outer stroke
  python scripts/build_vanilla_icon_ref_board.py relic \
    --refs wongos_mystery_ticket meal_ticket book_of_five_rings storybook \
    --cols 2 --keep-stroke --out tmp/ref_paper_relics.png
"""

from __future__ import annotations

import argparse
from collections import deque
import math
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import binary_dilation

WORKSPACE_ROOT = Path(__file__).resolve().parents[2]
DEFAULT_VANILLA_ROOT = WORKSPACE_ROOT / "STS2-V111"
BG_RGB = (24, 28, 34)  # #181c22 flat dark slate

DEFAULT_RELIC_REFS = (
    "meal_ticket",
    "pen_nib",
    "anchor",
    "pocketwatch",
    "whetstone",
    "stone_calendar",
    "bag_of_preparation",
    "lantern",
    "art_of_war",
    "blood_vial",
    "ring_of_the_snake",
    "white_beast_statue",
)


def strip_vanilla_stroke(src_path: Path, bg_rgb: tuple[int, int, int] = BG_RGB) -> Image.Image:
    """Flood-fill remove programmatic exterior black shadow RGBA(0,0,0,~128) and composite onto bg_rgb."""
    arr = np.array(Image.open(src_path).convert("RGBA"), dtype=np.uint8)
    h, w, _ = arr.shape
    a = arr[:, :, 3]
    rgb_max = arr[:, :, :3].max(axis=2)

    is_outer_shadow = (a == 0) | ((rgb_max <= 28) & (a <= 155))
    ext = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()
    for x in range(w):
        for y in (0, h - 1):
            if is_outer_shadow[y, x] and not ext[y, x]:
                ext[y, x] = True
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if is_outer_shadow[y, x] and not ext[y, x]:
                ext[y, x] = True
                q.append((y, x))

    while q:
        cy, cx = q.popleft()
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            ny, nx = cy + dy, cx + dx
            if 0 <= ny < h and 0 <= nx < w and not ext[ny, nx] and is_outer_shadow[ny, nx]:
                ext[ny, nx] = True
                q.append((ny, nx))

    # Clean 1px residual dark transition ring adjacent to exterior shadow.
    rim_black = binary_dilation(ext, iterations=1) & (~ext) & (rgb_max <= 35) & (a <= 190)
    ext |= rim_black

    # Also clear enclosed exterior shadow pockets inside open loops (e.g. lantern bail, blood_potion pull-ring).
    enclosed_shadow = (~ext) & (a <= 155) & (rgb_max <= 20)
    if enclosed_shadow.any():
        ext |= enclosed_shadow

    clean = arr.copy()
    clean[ext] = (0, 0, 0, 0)
    bg = Image.new("RGBA", (w, h), (*bg_rgb, 255))
    bg.alpha_composite(Image.fromarray(clean, "RGBA"))
    return bg.convert("RGB")


def composite_on_bg(src_path: Path, bg_rgb: tuple[int, int, int] = BG_RGB) -> Image.Image:
    im = Image.open(src_path).convert("RGBA")
    bg = Image.new("RGBA", im.size, (*bg_rgb, 255))
    bg.alpha_composite(im)
    return bg.convert("RGB")


def build_board(
    src_paths: list[Path],
    cols: int,
    tile_size: int,
    gap: int,
    margin: int,
    strip_stroke: bool,
    bg_rgb: tuple[int, int, int] = BG_RGB,
) -> Image.Image:
    rows = math.ceil(len(src_paths) / cols)
    width = margin * 2 + cols * tile_size + max(0, cols - 1) * gap
    height = margin * 2 + rows * tile_size + max(0, rows - 1) * gap
    board = Image.new("RGB", (width, height), bg_rgb)

    for idx, src in enumerate(src_paths):
        if not src.is_file():
            raise FileNotFoundError(f"Vanilla PNG not found: {src}")
        tile = strip_vanilla_stroke(src, bg_rgb) if strip_stroke else composite_on_bg(src, bg_rgb)
        if tile.size != (tile_size, tile_size):
            tile = tile.resize((tile_size, tile_size), Image.Resampling.LANCZOS)
        r, c = divmod(idx, cols)
        ox = margin + c * (tile_size + gap)
        oy = margin + r * (tile_size + gap)
        board.paste(tile, (ox, oy))
    return board


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("kind", choices=("relic", "potion"), help="Asset category to assemble.")
    parser.add_argument(
        "--refs",
        nargs="+",
        default=None,
        help="Vanilla asset slugs without .png (default for relic: canonical 12-relic set; required for potion).",
    )
    parser.add_argument(
        "--vanilla-dir",
        type=Path,
        default=None,
        help="Override directory containing unpacked vanilla 256x256 PNGs (defaults to STS2-V111/images/...).",
    )
    parser.add_argument("--cols", type=int, default=None, help="Grid columns (default: 4 for relic, 2 for potion).")
    parser.add_argument("--tile-size", type=int, default=256, help="Output tile size in px (default: 256).")
    parser.add_argument("--gap", type=int, default=12, help="Gap between tiles in px (default: 12).")
    parser.add_argument("--margin", type=int, default=16, help="Outer canvas margin in px (default: 16).")
    parser.add_argument(
        "--keep-stroke",
        action="store_true",
        help="Keep Mega Crit's programmatic semi-transparent black outer shadow stroke instead of stripping it.",
    )
    parser.add_argument("--out", required=True, type=Path, help="Destination PNG path.")
    args = parser.parse_args()

    if args.kind == "potion":
        if not args.refs:
            parser.error("potion mode requires --refs with 4 vanilla potion slugs (e.g. block_potion fortifier ...).")
        refs = args.refs
        van_dir = args.vanilla_dir or (DEFAULT_VANILLA_ROOT / "images" / "potions" / "large")
        cols = args.cols or 2
    else:
        refs = args.refs or list(DEFAULT_RELIC_REFS)
        van_dir = args.vanilla_dir or (DEFAULT_VANILLA_ROOT / "images" / "relics")
        cols = args.cols or (4 if len(refs) >= 8 else min(2, len(refs)))

    src_paths = [van_dir / f"{slug.removesuffix('.png')}.png" for slug in refs]
    board = build_board(
        src_paths=src_paths,
        cols=cols,
        tile_size=args.tile_size,
        gap=args.gap,
        margin=args.margin,
        strip_stroke=not args.keep_stroke,
    )
    args.out.parent.mkdir(parents=True, exist_ok=True)
    board.save(args.out, format="PNG")
    mode = "kept-stroke" if args.keep_stroke else "unstroked"
    print(f"Wrote {args.kind} reference board ({len(refs)} tiles, {board.size[0]}x{board.size[1]}, {mode}): {args.out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
