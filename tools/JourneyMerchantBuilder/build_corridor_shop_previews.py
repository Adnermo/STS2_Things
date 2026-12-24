from __future__ import annotations

import shutil
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(r"d:\Things\Things-Workspace\STS2_Things")
PROBE_DIR = ROOT / "tmp" / "corridor_shop_probe"
ANIM_DIR = PROBE_DIR / "anim"
AUDIT_DIR = ROOT / "tmp" / "corridor_shop_audit"
PREVIEWS_DIR = ROOT / "docs" / "previews"
ARTIFACT_DIR = Path(r"C:\Users\adner\.gemini\antigravity\brain\61228bbe-2d9b-42ad-922a-ec443fb2b252")
MASK_PATH = ROOT / "images" / "rooms" / "journey_corridor_skybridge" / "corridor_shop_sky_mask.png"


def make_2x2(paths_or_imgs: list[Path | Image.Image], out_path: Path, cell_w: int = 960, cell_h: int = 540) -> None:
    grid = Image.new("RGB", (cell_w * 2 + 8, cell_h * 2 + 8), (10, 12, 18))
    positions = [(0, 0), (cell_w + 8, 0), (0, cell_h + 8), (cell_w + 8, cell_h + 8)]
    for item, (px, py) in zip(paths_or_imgs, positions):
        im = item if isinstance(item, Image.Image) else Image.open(item).convert("RGB")
        grid.paste(im.resize((cell_w, cell_h), Image.Resampling.LANCZOS), (px, py))
    out_path.parent.mkdir(parents=True, exist_ok=True)
    grid.save(out_path, optimize=True)


def build_loop_gif(out_path: Path) -> None:
    frame_paths = sorted(ANIM_DIR.glob("frame_*.png"))
    assert len(frame_paths) == 48, f"Expected 48 anim frames, got {len(frame_paths)}"
    frames_rgb = [
        Image.open(p).convert("RGB").resize((854, 480), Image.Resampling.LANCZOS)
        for p in frame_paths
    ]
    # Use high-quality adaptive 256-color quantization per frame for crisp gradients & zero flicker
    pal_frames = [
        fr.quantize(colors=256, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.FLOYDSTEINBERG)
        for fr in frames_rgb
    ]
    out_path.parent.mkdir(parents=True, exist_ok=True)
    pal_frames[0].save(
        out_path,
        save_all=True,
        append_images=pal_frames[1:],
        duration=85,
        loop=0,
        optimize=True,
        disposal=2,
    )

    # Decode back from saved GIF and build a 3x3 contact audit sheet for visual verification!
    decoded = Image.open(out_path)
    sample_indices = [0, 8, 16, 20, 25, 31, 35, 40, 45]
    cw, ch = 427, 240
    sheet = Image.new("RGB", (cw * 3 + 8, ch * 3 + 8), (12, 14, 20))
    for k, fi in enumerate(sample_indices):
        decoded.seek(fi)
        tile = decoded.convert("RGB").resize((cw, ch), Image.Resampling.LANCZOS)
        r, c = divmod(k, 3)
        sheet.paste(tile, (c * (cw + 4), r * (ch + 4)))
    AUDIT_DIR.mkdir(parents=True, exist_ok=True)
    sheet.save(AUDIT_DIR / "gif_contact_audit.png", optimize=True)
    print(f"Saved GIF: {out_path} ({out_path.stat().st_size:,} bytes, {decoded.n_frames} frames)")


def main() -> None:
    PREVIEWS_DIR.mkdir(parents=True, exist_ok=True)

    hero_path = PREVIEWS_DIR / "journey-corridor-skybridge-shop-hero.png"
    make_2x2(
        [
            PROBE_DIR / "01_corridor_room_dusk_clean.png",
            PROBE_DIR / "05_corridor_room_starry_night.png",
            PROBE_DIR / "06_corridor_shop_open_clean.png",
            PROBE_DIR / "07_corridor_shop_purchase_burst.png",
        ],
        hero_path,
    )

    mask_core = Image.open(MASK_PATH).convert("RGB").crop((320, 48, 320 + 1920, 48 + 1080))
    deriv_path = PREVIEWS_DIR / "journey-corridor-skybridge-shop-derivatives.png"
    make_2x2(
        [
            PROBE_DIR / "04_corridor_room_daylight.png",
            PROBE_DIR / "02_corridor_room_dusk_guides.png",
            PROBE_DIR / "08_corridor_shop_slots_guide.png",
            mask_core,
        ],
        deriv_path,
    )

    gif_path = PREVIEWS_DIR / "journey-corridor-skybridge-shop-loop.gif"
    build_loop_gif(gif_path)

    for p in (hero_path, deriv_path, gif_path):
        shutil.copy2(p, ARTIFACT_DIR / p.name)
        print(f"Synced to artifact dir: {ARTIFACT_DIR / p.name} ({p.stat().st_size:,} bytes)")


if __name__ == "__main__":
    main()
