#!/usr/bin/env python3
"""Archive raw masters and pack all Starlight Bar Car & Sea-Signal Switchbox visual assets."""

from __future__ import annotations

import hashlib
import json
import math
import shutil
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

MOD_ROOT = Path(__file__).resolve().parents[2]
BRAIN_DIR = Path(r"C:\Users\adner\.gemini\antigravity\brain\042c4445-7962-482b-928d-9f5809f71897")
VANILLA_V111 = Path(r"D:\Things\Things-Workspace\STS2-V111")
ARCHIVE_DIR = Path(__file__).resolve().parent
RAW_DIR = ARCHIVE_DIR / "raw"
PREVIEW_DIR = ARCHIVE_DIR / "previews"
RAW_DIR.mkdir(parents=True, exist_ok=True)
PREVIEW_DIR.mkdir(parents=True, exist_ok=True)

sys.path.insert(0, str(MOD_ROOT / "scripts"))
import build_potion_art as bpa  # noqa: E402
import build_relic_art as bra  # noqa: E402

RAW_SOURCES = {
    "event_bar_car": RAW_DIR / "things_starlight_bar_car_v7.jpg",
    "event_switchbox": RAW_DIR / "things_sea_signal_switchbox_v7.jpg",
    "relic_overrun_ticket": RAW_DIR / "things_overrun_ticket_vanilla_1796299203015.jpg",
    "relic_star_rail_timetable": RAW_DIR / "things_star_rail_timetable_vanilla_1796299219447.jpg",
    "potion_signal_smoke": RAW_DIR / "things_signal_smoke_potion_v6.png",
    "potion_rum": RAW_DIR / "things_cocktail_rum_v6.png",
    "potion_gin": RAW_DIR / "things_cocktail_gin_v6.png",
    "potion_absinthe": RAW_DIR / "things_cocktail_absinthe_v6.png",
}


def smoothstep(x: np.ndarray) -> np.ndarray:
    x = np.clip(x, 0.0, 1.0)
    return x * x * x * (x * (x * 6.0 - 15.0) + 10.0)


def archive_raw() -> dict[str, Path]:
    archived: dict[str, Path] = {}
    for key, src in RAW_SOURCES.items():
        dst = RAW_DIR / src.name
        if src.is_file():
            if src.resolve() != dst.resolve():
                shutil.copy2(src, dst)
        elif (BRAIN_DIR / src.name).is_file():
            shutil.copy2(BRAIN_DIR / src.name, dst)
        else:
            raise FileNotFoundError(f"Missing generated asset {src}")
        archived[key] = dst
    return archived


def pack_event_illustration(
    raw_path: Path,
    slug: str,
    hs: float,
    right_dissolve_start: float,
    px_override: int | None = None,
    py_override: int | None = None,
    feather_px: float = 96.0,
    top_feather_px: float | None = None,
) -> dict[str, object]:
    """Deterministic 16:9 -> 3440x1616 RGBA pack matching docs/event-art-guidelines.md."""
    tw, th = 3440, 1616
    src = Image.open(raw_path).convert("RGB")
    arr = np.asarray(src, dtype=np.float32)
    h, w, _ = arr.shape

    # Sample exact flat dark background RGB from calm right UI third
    right_sample = arr[int(h * 0.15) : int(h * 0.85), int(w * 0.80) : int(w * 0.97), :]
    bg_rgb = np.median(right_sample.reshape(-1, 3), axis=0)
    bg_luma = float(0.299 * bg_rgb[0] + 0.587 * bg_rgb[1] + 0.114 * bg_rgb[2])
    luma = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]

    # Shadow-floor unification: lift near-black compression noise smoothly to exact bg_rgb
    floor_mix = smoothstep((luma - (bg_luma + 2.0)) / 9.0)
    unified = bg_rgb[None, None, :] * (1.0 - floor_mix[:, :, None]) + arr * floor_mix[:, :, None]

    # Softly dissolve far right silhouette tails so zero stray pixels leak into UI zone
    x_norm = np.linspace(0.0, 1.0, w, dtype=np.float32)[None, :]
    right_dissolve = 1.0 - smoothstep((x_norm - right_dissolve_start) / 0.14)
    unified = bg_rgb[None, None, :] + (unified - bg_rgb[None, None, :]) * right_dissolve[:, :, None]

    diff = np.linalg.norm(unified - bg_rgb[None, None, :], axis=2)
    lit_mask = diff > 14.0
    ys, xs = np.nonzero(lit_mask)
    src_cx = float(xs.mean()) if len(xs) else w * 0.32
    src_xright = float(np.percentile(xs, 99.6)) if len(xs) else w * 0.58

    sw = int(round(hs * th * (w / h)))
    sh = int(round(hs * th))
    scaled_img = Image.fromarray(np.uint8(np.clip(np.rint(unified), 0, 255)), mode="RGB").resize(
        (sw, sh), Image.Resampling.LANCZOS
    )
    scaled_arr = np.asarray(scaled_img, dtype=np.float32)

    fx = np.minimum(np.arange(sw, dtype=np.float32), sw - 1 - np.arange(sw, dtype=np.float32))
    y_idx = np.arange(sh, dtype=np.float32)
    wx = smoothstep(fx / feather_px)[None, :]
    wy_top = smoothstep(y_idx / (top_feather_px if top_feather_px is not None else feather_px))
    wy_bot = smoothstep((sh - 1 - y_idx) / feather_px)
    wy = (wy_top * wy_bot)[:, None]
    feather = wx * wy
    feathered = bg_rgb[None, None, :] * (1.0 - feather[:, :, None]) + scaled_arr * feather[:, :, None]

    scaled_cx = src_cx * (sw / float(w))
    scaled_right = src_xright * (sw / float(w))
    if px_override is not None:
        px = px_override
    else:
        px = int(round(tw * 0.305 - scaled_cx))
        max_px_for_right = int(round(tw * 0.466 - scaled_right))
        if px > max_px_for_right:
            px = max_px_for_right
        px = max(80, px)
    py = py_override if py_override is not None else (th - sh) // 2

    canvas = np.broadcast_to(bg_rgb[None, None, :], (th, tw, 3)).copy()
    x0_dst, y0_dst = max(0, px), max(0, py)
    x1_dst, y1_dst = min(tw, px + sw), min(th, py + sh)
    x0_src, y0_src = x0_dst - px, y0_dst - py
    canvas[y0_dst:y1_dst, x0_dst:x1_dst, :] = feathered[
        y0_src : y0_src + (y1_dst - y0_dst), x0_src : x0_src + (x1_dst - x0_src), :
    ]

    out_rgba = np.zeros((th, tw, 4), dtype=np.uint8)
    out_rgba[:, :, :3] = np.uint8(np.clip(np.rint(canvas), 0, 255))
    out_rgba[:, :, 3] = 255
    out_im = Image.fromarray(out_rgba, mode="RGBA")
    out_path = MOD_ROOT / "images" / "events" / f"{slug}.png"
    out_im.save(out_path)
    shutil.copy2(out_path, ARCHIVE_DIR / f"{slug}.png")

    final_diff = np.linalg.norm(canvas - bg_rgb[None, None, :], axis=2)
    active = final_diff > 10.0
    full_sol = float((~active).mean() * 100.0)
    vis_active = active[int(th * 0.0633) : int(th * 0.9287), int(tw * 0.1394) : int(tw * 0.8606)]
    vis_act_pct = float(vis_active.mean() * 100.0)
    ay, ax = np.nonzero(active)
    cx_pct = float(ax.mean() / tw * 100.0) if len(ax) else 0.0
    xright_pct = float(np.percentile(ax, 99.7) / tw * 100.0) if len(ax) else 0.0
    ui_leak = float(active[int(th * 0.14) : int(th * 0.86), int(tw * 0.495) : int(tw * 0.82)].mean() * 100.0)

    diag = out_im.convert("RGB").resize((1720, 808), Image.Resampling.LANCZOS)
    d = ImageDraw.Draw(diag)
    sx, sy = 0.5, 0.5
    d.rectangle(
        (int(tw * 0.1394 * sx), int(th * 0.0633 * sy), int(tw * 0.8606 * sx), int(th * 0.9287 * sy)),
        outline=(60, 220, 240),
        width=3,
    )
    d.line((int(tw * 0.486 * sx), 0, int(tw * 0.486 * sx), int(th * sy)), fill=(255, 145, 40), width=3)
    d.line((int(tw * 0.472 * sx), 0, int(tw * 0.472 * sx), int(th * sy)), fill=(255, 220, 70), width=2)
    diag.save(PREVIEW_DIR / f"{slug}_contact_zones.jpg", quality=93)

    return {
        "slug": slug,
        "master": raw_path.name,
        "bg_rgb": [int(round(v)) for v in bg_rgb],
        "hs": round(hs, 3),
        "pos": [px, py],
        "full_sol": round(full_sol, 2),
        "vis_act": round(vis_act_pct, 2),
        "cx_pct": round(cx_pct, 2),
        "xright_pct": round(xright_pct, 2),
        "ui_leak": round(ui_leak, 4),
        "sha256": hashlib.sha256(out_path.read_bytes()).hexdigest(),
    }


def pad_dark_square(src_path: Path, pad_ratio: float = 0.08, max_dim: int = 1024) -> Image.Image:
    im = Image.open(src_path).convert("RGBA")
    # Center-crop ultra-wide padded renders (e.g. 5632x3072) to a centered square before extraction
    if im.width > int(im.height * 1.15):
        side = im.height
        x0 = (im.width - side) // 2
        im = im.crop((x0, 0, x0 + side, side))
    elif im.height > int(im.width * 1.15):
        side = im.width
        y0 = (im.height - side) // 2
        im = im.crop((0, y0, side, y0 + side))
    if max(im.width, im.height) > max_dim:
        scale = max_dim / float(max(im.width, im.height))
        im = im.resize(
            (max(1, int(round(im.width * scale))), max(1, int(round(im.height * scale)))),
            Image.Resampling.LANCZOS,
        )
    arr = np.asarray(im, dtype=np.float32)
    corners = np.concatenate([
        arr[:10, :10, :3].reshape(-1, 3),
        arr[:10, -10:, :3].reshape(-1, 3),
        arr[-10:, :10, :3].reshape(-1, 3),
        arr[-10:, -10:, :3].reshape(-1, 3),
    ], axis=0)
    bg = tuple(int(round(v)) for v in np.median(corners, axis=0)) + (255,)
    pad = int(round(max(im.width, im.height) * pad_ratio))
    out = Image.new("RGBA", (im.width + pad * 2, im.height + pad * 2), bg)
    out.paste(im, (pad, pad))
    return out


def pack_relic(raw_path: Path, slug: str, punch_dark_holes: bool = False) -> Path:
    padded = pad_dark_square(raw_path, 0.08)
    extracted = bra.extract_relic_from_dark(padded, punch_dark_holes=punch_dark_holes)
    lineless_256 = bra.crop_and_fit(extracted, canvas_size=256, max_extent=232)
    large_256 = bra.add_vanilla_relic_stroke(lineless_256, radius_px=10.0, stroke_alpha=128)
    packed_85 = bra.crop_and_fit(extracted, canvas_size=85, max_extent=78)
    outline_85 = bra.build_white_outline(packed_85, radius_px=3.16, feather_px=1.0)

    big_path = MOD_ROOT / "images" / "relics" / f"{slug}.png"
    packed_path = MOD_ROOT / "images" / "relics" / f"{slug}_packed.png"
    outline_path = MOD_ROOT / "images" / "atlases" / "relic_outline_atlas.sprites" / f"{slug}_outline.png"
    atlas_tres = MOD_ROOT / "images" / "atlases" / "relic_atlas.sprites" / f"{slug}.tres"
    outline_tres = MOD_ROOT / "images" / "atlases" / "relic_outline_atlas.sprites" / f"{slug}.tres"

    big_path.parent.mkdir(parents=True, exist_ok=True)
    outline_path.parent.mkdir(parents=True, exist_ok=True)
    atlas_tres.parent.mkdir(parents=True, exist_ok=True)

    large_256.save(big_path)
    packed_85.save(packed_path)
    outline_85.save(outline_path)
    bra.write_atlas_tres(atlas_tres, f"res://images/relics/{slug}_packed.png", 85)
    bra.write_atlas_tres(outline_tres, f"res://images/atlases/relic_outline_atlas.sprites/{slug}_outline.png", 85)
    shutil.copy2(big_path, ARCHIVE_DIR / f"{slug}.png")
    return big_path


def save_potion_from_extracted(extracted: Image.Image, slug: str) -> Path:
    lineless_256 = bpa.crop_and_fit(extracted, canvas_size=256, max_extent=232)
    large_256 = bpa.add_vanilla_large_stroke(lineless_256, radius_px=8.0, stroke_alpha=127)
    packed_80 = bpa.crop_and_fit(extracted, canvas_size=80, max_extent=74)
    outline_80 = bpa.build_white_outline(packed_80, radius_px=2.6, feather_px=1.0)

    large_path = MOD_ROOT / "images" / "potions" / "large" / f"{slug}.png"
    packed_path = MOD_ROOT / "images" / "potions" / f"{slug}_packed.png"
    outline_path = MOD_ROOT / "images" / "atlases" / "potion_outline_atlas.sprites" / f"{slug}_outline.png"
    atlas_tres = MOD_ROOT / "images" / "atlases" / "potion_atlas.sprites" / f"{slug}.tres"
    outline_tres = MOD_ROOT / "images" / "atlases" / "potion_outline_atlas.sprites" / f"{slug}.tres"

    large_path.parent.mkdir(parents=True, exist_ok=True)
    packed_path.parent.mkdir(parents=True, exist_ok=True)
    outline_path.parent.mkdir(parents=True, exist_ok=True)
    atlas_tres.parent.mkdir(parents=True, exist_ok=True)

    large_256.save(large_path)
    packed_80.save(packed_path)
    outline_80.save(outline_path)
    bpa.write_atlas_tres(atlas_tres, f"res://images/potions/{slug}_packed.png", 80)
    bpa.write_atlas_tres(outline_tres, f"res://images/atlases/potion_outline_atlas.sprites/{slug}_outline.png", 80)
    shutil.copy2(large_path, ARCHIVE_DIR / f"{slug}.png")
    return large_path


def rotate_clockwise(img: Image.Image, degrees: float) -> Image.Image:
    """Rotate full-res extracted RGBA potion clockwise around center before downscaling."""
    if abs(degrees) < 0.05:
        return img
    # Premultiply alpha before BICUBIC rotation to guarantee zero dark RGB fringe along edges
    arr = np.asarray(img, dtype=np.float32)
    a = arr[:, :, 3:4] / 255.0
    pm = np.zeros_like(arr, dtype=np.uint8)
    pm[:, :, :3] = np.clip(np.rint(arr[:, :, :3] * a), 0, 255).astype(np.uint8)
    pm[:, :, 3] = np.clip(np.rint(arr[:, :, 3]), 0, 255).astype(np.uint8)
    rot = Image.fromarray(pm, "RGBA").rotate(-degrees, resample=Image.Resampling.BICUBIC, expand=True)
    rarr = np.asarray(rot, dtype=np.float32)
    ra = rarr[:, :, 3:4] / 255.0
    out = np.zeros_like(rarr, dtype=np.uint8)
    mask = rarr[:, :, 3] >= 1.0
    out_rgb = np.zeros_like(rarr[:, :, :3])
    out_rgb[mask] = np.clip(rarr[:, :, :3][mask] / np.maximum(ra[mask], 1e-4), 0.0, 255.0)
    out[:, :, :3] = np.rint(out_rgb).astype(np.uint8)
    out[:, :, 3] = np.clip(np.rint(rarr[:, :, 3]), 0, 255).astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def main() -> int:
    archived = archive_raw()

    # 1. Pack both 3440x1616 Event illustrations (v7 pure vanilla-locked STS2 hard-edged angular gouache)
    bar_metrics = pack_event_illustration(
        archived["event_bar_car"],
        "things_starlight_bar_car",
        hs=0.64,
        right_dissolve_start=0.66,
        px_override=408,
        py_override=291,
        feather_px=110.0,
    )
    switch_metrics = pack_event_illustration(
        archived["event_switchbox"],
        "things_sea_signal_switchbox",
        hs=0.65,
        right_dissolve_start=0.65,
        px_override=424,
        py_override=283,
        feather_px=110.0,
    )

    # 2. Pack both Event Relics (vanilla chunky matte gouache)
    overrun_big = pack_relic(archived["relic_overrun_ticket"], "things_overrun_ticket", punch_dark_holes=False)
    timetable_big = pack_relic(archived["relic_star_rail_timetable"], "things_star_rail_timetable", punch_dark_holes=False)

    # 3. Pack Signal Smoke Potion (punch ONLY the large open brass pull-ring hole, preserving tiny dark vent holes!)
    from scipy.ndimage import label as nd_label

    smoke_padded = pad_dark_square(archived["potion_signal_smoke"], 0.08)
    smoke_no_punch = bpa.extract_foreground_from_dark(smoke_padded, punch_dark_holes=False)
    smoke_punched = bpa.extract_foreground_from_dark(smoke_padded, punch_dark_holes=True)
    arr_raw = np.asarray(smoke_padded)
    arr_np = np.asarray(smoke_no_punch).copy()
    arr_pu = np.asarray(smoke_punched)
    diff_holes = (arr_np[:, :, 3] > 32) & (arr_pu[:, :, 3] < 64)
    lbl, n_lbl = nd_label(diff_holes)
    if n_lbl > 0:
        from scipy.ndimage import binary_dilation

        sizes = np.bincount(lbl.ravel())
        sizes[0] = 0
        biggest = int(np.argmax(sizes))
        # Transfer ONLY the biggest hole (open brass pull-ring) with 3px AA fringe from smoke_punched
        ring_region = binary_dilation(lbl == biggest, iterations=3)
        arr_np[ring_region] = arr_pu[ring_region]
        # Restore smaller dark brass vent holes to solid opaque dark interior from raw master
        small_vents = binary_dilation((lbl > 0) & (lbl != biggest), iterations=2)
        arr_np[small_vents] = arr_raw[small_vents]
    smoke_extracted = Image.fromarray(arr_np, "RGBA")
    smoke_big = save_potion_from_extracted(smoke_extracted, "things_signal_smoke_potion")

    # 4. Pack all 12 Starlight Cocktail Potions (native ~40-43 deg diagonal gouache v6 bases, zero corner badges)
    base_extracted: dict[str, Image.Image] = {}
    base_big: dict[str, Path] = {}
    for base_key, src_key in (("rum", "potion_rum"), ("gin", "potion_gin"), ("absinthe", "potion_absinthe")):
        padded = pad_dark_square(archived[src_key], 0.08)
        base_extracted[base_key] = bpa.extract_foreground_from_dark(padded, punch_dark_holes=False)

    for base_key in ("rum", "gin", "absinthe"):
        for garnish_key in ("chili", "ice", "sugar", "honey"):
            slug = f"things_cocktail_{base_key}_{garnish_key}"
            p = save_potion_from_extracted(base_extracted[base_key], slug)
            if base_key not in base_big:
                base_big[base_key] = p

    # 5. Build visual inspection sheets
    # 5a. Relics vanilla-parity sheet (Row 0: Overrun Ticket vs Wongo + Meal Ticket; Row 1: Timetable vs Five Rings + Storybook)
    rel_sheet = Image.new("RGBA", (920, 620), (26, 32, 42, 255))
    rel_grid = [
        [
            overrun_big,
            VANILLA_V111 / "images/relics/wongos_mystery_ticket.png",
            VANILLA_V111 / "images/relics/meal_ticket.png",
        ],
        [
            timetable_big,
            VANILLA_V111 / "images/relics/book_of_five_rings.png",
            VANILLA_V111 / "images/relics/storybook.png",
        ],
    ]
    for r, row_paths in enumerate(rel_grid):
        for c, p in enumerate(row_paths):
            im = Image.open(p).convert("RGBA").resize((256, 256), Image.Resampling.LANCZOS)
            rel_sheet.alpha_composite(im, (36 + c * 296, 36 + r * 292))
    rel_sheet.save(PREVIEW_DIR / "relics_sheet.png")

    # 5b. Potions 1:1 Vanilla-Parity & Angle Sheet (Row 0: our 4 rotated v5 potions; Row 1: 4 vanilla counterparts)
    cell, gap = 220, 20
    pot_sheet = Image.new("RGBA", (cell * 4 + gap * 5, cell * 2 + gap * 3), (26, 32, 42, 255))
    parity_rows = [
        [smoke_big, base_big["rum"], base_big["gin"], base_big["absinthe"]],
        [
            VANILLA_V111 / "images/potions/large/blood_potion.png",
            VANILLA_V111 / "images/potions/large/kings_courage.png",
            VANILLA_V111 / "images/potions/large/bottled_potential.png",
            VANILLA_V111 / "images/potions/large/liquid_memories.png",
        ],
    ]
    for r, row_paths in enumerate(parity_rows):
        for c, p in enumerate(row_paths):
            im = Image.open(p).convert("RGBA").resize((cell, cell), Image.Resampling.LANCZOS)
            pot_sheet.alpha_composite(im, (gap + c * (cell + gap), gap + r * (cell + gap)))
    pot_sheet.save(PREVIEW_DIR / "potions_all13_sheet.png")

    manifest = {"bar_car": bar_metrics, "switchbox": switch_metrics}
    (ARCHIVE_DIR / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(manifest, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
