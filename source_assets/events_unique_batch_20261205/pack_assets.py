#!/usr/bin/env python3
"""Archive raw masters and pack the 6 unique events (#1, #2, #3, #6, #7, #9) into 3440x1616 RGBA assets."""

from __future__ import annotations

import hashlib
import json
import shutil
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

MOD_ROOT = Path(__file__).resolve().parents[2]
BRAIN_DIR = Path(r"C:\Users\adner\.gemini\antigravity\brain\042c4445-7962-482b-928d-9f5809f71897")
ARCHIVE_DIR = Path(__file__).resolve().parent
RAW_DIR = ARCHIVE_DIR / "raw"
PREVIEW_DIR = ARCHIVE_DIR / "previews"
RAW_DIR.mkdir(parents=True, exist_ok=True)
PREVIEW_DIR.mkdir(parents=True, exist_ok=True)

# (slug, source_path, hs, right_dissolve_start, feather_px)
SPECS: list[tuple[str, Path, float, float, float]] = [
    (
        "things_stacked_deck",
        BRAIN_DIR / "things_stacked_deck_v1_1796405156816.jpg",
        0.72,
        0.60,
        108.0,
    ),
    (
        "things_road_not_taken",
        BRAIN_DIR / "things_road_not_taken_v2_1796408587840.jpg",
        0.69,
        0.58,
        108.0,
    ),
    (
        "things_philosopher_stone_event",
        BRAIN_DIR / "things_philosopher_stone_event_v1_1796405288854.jpg",
        0.72,
        0.60,
        108.0,
    ),
    (
        "things_gilded_scarab_event",
        BRAIN_DIR / "things_gilded_scarab_event_v1_1796405427889.jpg",
        0.66,
        0.62,
        108.0,
    ),
    (
        "things_lingering_alembic",
        BRAIN_DIR / "things_lingering_alembic_v1_1796405386457.jpg",
        0.81,
        0.58,
        108.0,
    ),
    (
        "things_volunteers_burden",
        BRAIN_DIR / "things_volunteers_burden_v1_1796405522905.jpg",
        0.72,
        0.58,
        108.0,
    ),
]


def smoothstep(x: np.ndarray) -> np.ndarray:
    x = np.clip(x, 0.0, 1.0)
    return x * x * x * (x * (x * 6.0 - 15.0) + 10.0)


def pack_event(
    raw_path: Path,
    slug: str,
    hs: float,
    right_dissolve_start: float,
    feather_px: float,
) -> tuple[dict[str, object], Image.Image]:
    tw, th = 3440, 1616
    src = Image.open(raw_path).convert("RGB")
    arr = np.asarray(src, dtype=np.float32)
    h, w, _ = arr.shape

    right_sample = arr[int(h * 0.15) : int(h * 0.85), int(w * 0.78) : int(w * 0.97), :]
    bg_rgb = np.median(right_sample.reshape(-1, 3), axis=0)
    bg_luma = float(0.299 * bg_rgb[0] + 0.587 * bg_rgb[1] + 0.114 * bg_rgb[2])
    luma = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]

    floor_mix = smoothstep((luma - (bg_luma + 2.0)) / 9.0)
    unified = bg_rgb[None, None, :] * (1.0 - floor_mix[:, :, None]) + arr * floor_mix[:, :, None]

    x_norm = np.linspace(0.0, 1.0, w, dtype=np.float32)[None, :]
    right_dissolve = 1.0 - smoothstep((x_norm - right_dissolve_start) / 0.12)
    unified = bg_rgb[None, None, :] + (unified - bg_rgb[None, None, :]) * right_dissolve[:, :, None]

    diff = np.linalg.norm(unified - bg_rgb[None, None, :], axis=2)
    lit_mask = diff > 14.0
    ys, xs = np.nonzero(lit_mask)
    src_cx = float(xs.mean()) if len(xs) else w * 0.30
    src_xright = float(np.percentile(xs, 99.6)) if len(xs) else w * 0.55

    sw = int(round(hs * th * (w / h)))
    sh = int(round(hs * th))
    scaled_img = Image.fromarray(np.uint8(np.clip(np.rint(unified), 0, 255)), mode="RGB").resize(
        (sw, sh), Image.Resampling.LANCZOS
    )
    scaled_arr = np.asarray(scaled_img, dtype=np.float32)

    fx = np.minimum(np.arange(sw, dtype=np.float32), sw - 1 - np.arange(sw, dtype=np.float32))
    y_idx = np.arange(sh, dtype=np.float32)
    wx = smoothstep(fx / feather_px)[None, :]
    wy = (smoothstep(y_idx / feather_px) * smoothstep((sh - 1 - y_idx) / feather_px))[:, None]
    feather = wx * wy
    feathered = bg_rgb[None, None, :] * (1.0 - feather[:, :, None]) + scaled_arr * feather[:, :, None]

    scaled_cx = src_cx * (sw / float(w))
    scaled_right = src_xright * (sw / float(w))
    px = int(round(tw * 0.308 - scaled_cx))
    max_px_for_right = int(round(tw * 0.466 - scaled_right))
    if px > max_px_for_right:
        px = max_px_for_right
    px = max(80, px)
    py = (th - sh) // 2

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

    diag = out_im.convert("RGB").resize((860, 404), Image.Resampling.LANCZOS)
    d = ImageDraw.Draw(diag)
    sx, sy = 860.0 / tw, 404.0 / th
    d.rectangle(
        (int(tw * 0.1394 * sx), int(th * 0.0633 * sy), int(tw * 0.8606 * sx), int(th * 0.9287 * sy)),
        outline=(60, 220, 240),
        width=2,
    )
    d.line((int(tw * 0.486 * sx), 0, int(tw * 0.486 * sx), 404), fill=(255, 145, 40), width=2)
    d.text(
        (12, 8),
        f"{slug} | Sol={full_sol:.1f}% Act={vis_act_pct:.1f}% cx={cx_pct:.1f}% xr={xright_pct:.1f}% leak={ui_leak:.3f}%",
        fill=(240, 245, 250),
    )

    metrics = {
        "slug": slug,
        "status": "FINAL_BESPOKE",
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
    return metrics, diag


def main() -> int:
    manifest: dict[str, object] = {}
    tiles: list[Image.Image] = []
    for slug, src, hs, dissolve, feather in SPECS:
        if not src.is_file():
            raise FileNotFoundError(f"Missing asset {src}")
        dst = RAW_DIR / src.name
        shutil.copy2(src, dst)
        metrics, diag = pack_event(dst, slug, hs, dissolve, feather)
        manifest[slug] = metrics
        tiles.append(diag)

    # 3 rows x 2 cols diagnostic sheet
    sheet = Image.new("RGB", (860 * 2 + 24, 404 * 3 + 32), (18, 22, 28))
    for i, tile in enumerate(tiles):
        r, c = i // 2, i % 2
        sheet.paste(tile, (8 + c * 868, 8 + r * 412))
    out_sheet = PREVIEW_DIR / "contact_zones_6pack.jpg"
    sheet.save(out_sheet, quality=93)

    (ARCHIVE_DIR / "manifest.json").write_text(
        json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    print(json.dumps(manifest, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
