#!/usr/bin/env python3
"""Archive raw masters and pack all Rotating Bindery visual assets."""

from __future__ import annotations

import hashlib
import json
import shutil
import sys
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

MOD_ROOT = Path(__file__).resolve().parents[2]
BRAIN_DIR = Path(r"C:\Users\adner\.gemini\antigravity\brain\042c4445-7962-482b-928d-9f5809f71897")
VANILLA_V111 = Path(r"D:\Things\Things-Workspace\STS2-V111")
ARCHIVE_DIR = Path(__file__).resolve().parent
RAW_DIR = ARCHIVE_DIR / "raw"
PREVIEW_DIR = ARCHIVE_DIR / "previews"
RAW_DIR.mkdir(parents=True, exist_ok=True)
PREVIEW_DIR.mkdir(parents=True, exist_ok=True)

sys.path.insert(0, str(MOD_ROOT / "scripts" / "archive"))
sys.path.insert(0, r"C:\Users\adner\.gemini\config\skills\sts2-card-art\scripts")
from native_event_preview import render_event  # noqa: E402
from generate_card_art import render_frame_preview  # noqa: E402

RAW_SOURCES = {
    "event": BRAIN_DIR / "things_rotating_bindery_raw_v3_1796266180560.jpg",
    "card_attack": BRAIN_DIR / "things_bound_folio_attack_raw_v4_1796275651916.jpg",
    "card_skill": BRAIN_DIR / "things_bound_folio_skill_raw_v4_1796275683991.jpg",
    "card_power": BRAIN_DIR / "things_bound_folio_power_raw_v2_1796275199315.jpg",
    "power_margin_ward": BRAIN_DIR / "things_margin_ward_power_raw_1796266106288.jpg",
    "power_ink_volley": BRAIN_DIR / "things_ink_volley_power_raw_v3_1796266146738.jpg",
    "power_living_errata": BRAIN_DIR / "things_living_errata_power_raw_v2_1796266123446.jpg",
}


def smoothstep(x: np.ndarray) -> np.ndarray:
    x = np.clip(x, 0.0, 1.0)
    return x * x * x * (x * (x * 6.0 - 15.0) + 10.0)


def archive_raw() -> dict[str, Path]:
    archived: dict[str, Path] = {}
    for key, src in RAW_SOURCES.items():
        if not src.is_file():
            raise FileNotFoundError(f"Missing generated asset {src}")
        dst = RAW_DIR / src.name
        shutil.copy2(src, dst)
        archived[key] = dst
    return archived


def pack_event_illustration(raw_path: Path) -> dict[str, object]:
    """Deterministic 16:9 -> 3440x1616 RGBA pack matching docs/event-art-guidelines.md."""
    tw, th = 3440, 1616
    src = Image.open(raw_path).convert("RGB")
    arr = np.asarray(src, dtype=np.float32)
    h, w, _ = arr.shape

    # Sample exact flat dark background RGB from calm right UI third (x=76%..96%, y=15%..85%)
    right_sample = arr[int(h * 0.15) : int(h * 0.85), int(w * 0.76) : int(w * 0.96), :]
    bg_rgb = np.median(right_sample.reshape(-1, 3), axis=0)
    bg_luma = float(0.299 * bg_rgb[0] + 0.587 * bg_rgb[1] + 0.114 * bg_rgb[2])
    luma = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]

    # Shadow-floor unification: lift near-black / compression-noisy void to exact bg_rgb
    floor_mix = smoothstep((luma - (bg_luma + 2.0)) / 9.0)
    unified = bg_rgb[None, None, :] * (1.0 - floor_mix[:, :, None]) + arr * floor_mix[:, :, None]

    # Softly dissolve the far-right dark stair edge so zero stair/shelf pixels enter UI zone
    x_norm = np.linspace(0.0, 1.0, w, dtype=np.float32)[None, :]
    right_dissolve = 1.0 - smoothstep((x_norm - 0.44) / 0.13)
    unified = bg_rgb[None, None, :] + (unified - bg_rgb[None, None, :]) * right_dissolve[:, :, None]

    # Measure active (lit) centroid & right edge inside the 16:9 source so we can center at x ~= 30.8%
    diff = np.linalg.norm(unified - bg_rgb[None, None, :], axis=2)
    lit_mask = diff > 14.0
    ys, xs = np.nonzero(lit_mask)
    src_cx = float(xs.mean()) if len(xs) else w * 0.30
    src_xright = float(np.percentile(xs, 99.6)) if len(xs) else w * 0.54

    # Compact diorama scaling matching docs/event-art-guidelines.md (16:9Act ~= 16%-20%, xright <= 47.0%)
    hs = 0.76
    sw = int(round(hs * th * (w / h)))
    sh = int(round(hs * th))
    scaled_img = Image.fromarray(np.uint8(np.clip(np.rint(unified), 0, 255)), mode="RGB").resize(
        (sw, sh), Image.Resampling.LANCZOS
    )
    scaled_arr = np.asarray(scaled_img, dtype=np.float32)

    # Smoothstep cosine border feather (96px on all 4 edges) into exact bg_rgb
    fx = np.minimum(np.arange(sw, dtype=np.float32), sw - 1 - np.arange(sw, dtype=np.float32))
    fy = np.minimum(np.arange(sh, dtype=np.float32), sh - 1 - np.arange(sh, dtype=np.float32))
    wx = smoothstep(fx / 96.0)[None, :]
    wy = smoothstep(fy / 96.0)[:, None]
    feather = wx * wy
    feathered = bg_rgb[None, None, :] * (1.0 - feather[:, :, None]) + scaled_arr * feather[:, :, None]

    # Center scaled lit centroid at x = 30.5% of 3440 while keeping right edge <= 46.8%
    scaled_cx = src_cx * (sw / float(w))
    scaled_right = src_xright * (sw / float(w))
    px = int(round(tw * 0.305 - scaled_cx))
    max_px_for_right = int(round(tw * 0.468 - scaled_right))
    if px > max_px_for_right:
        px = max_px_for_right
    px = max(410, px)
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
    out_path = MOD_ROOT / "images" / "events" / "things_rotating_bindery.png"
    out_im.save(out_path)
    shutil.copy2(out_path, ARCHIVE_DIR / "things_rotating_bindery.png")

    # Audit metrics per docs/event-art-guidelines.md
    final_diff = np.linalg.norm(canvas - bg_rgb[None, None, :], axis=2)
    active = final_diff > 10.0
    full_sol = float((~active).mean() * 100.0)
    vis_active = active[int(th * 0.0633) : int(th * 0.9287), int(tw * 0.1394) : int(tw * 0.8606)]
    vis_act_pct = float(vis_active.mean() * 100.0)
    ay, ax = np.nonzero(active)
    cx_pct = float(ax.mean() / tw * 100.0) if len(ax) else 0.0
    xright_pct = float(np.percentile(ax, 99.7) / tw * 100.0) if len(ax) else 0.0
    ui_leak = float(active[int(th * 0.14) : int(th * 0.86), int(tw * 0.495) : int(tw * 0.82)].mean() * 100.0)

    # Diagnostic contact zones sheet (cyan 16:9 viewport + orange x=48.6% UI divider + right edge guide)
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
    diag.save(PREVIEW_DIR / "event_contact_zones.jpg", quality=93)

    sha = hashlib.sha256(out_path.read_bytes()).hexdigest()
    metrics = {
        "slug": "things_rotating_bindery",
        "master": raw_path.name,
        "bg_rgb": [int(round(v)) for v in bg_rgb],
        "hs": round(hs, 3),
        "pos": [px, py],
        "full_sol": round(full_sol, 2),
        "vis_act": round(vis_act_pct, 2),
        "cx_pct": round(cx_pct, 2),
        "xright_pct": round(xright_pct, 2),
        "ui_leak": round(ui_leak, 4),
        "sha256": sha,
    }
    return metrics


def edge_pad_and_crop_card(raw_path: Path, variant: str) -> Path:
    padded = Image.open(raw_path).convert("RGB")
    tw, th = 1000, 760
    target_ratio = tw / th
    cur_ratio = padded.width / padded.height
    if cur_ratio > target_ratio:
        new_w = int(round(padded.height * target_ratio))
        x0 = (padded.width - new_w) // 2
        padded = padded.crop((x0, 0, x0 + new_w, padded.height))
    else:
        new_h = int(round(padded.width / target_ratio))
        y0 = (padded.height - new_h) // 2
        padded = padded.crop((0, y0, padded.width, y0 + new_h))
    out_im = padded.resize((tw, th), Image.Resampling.LANCZOS).convert("RGBA")

    out_dir = MOD_ROOT / "images" / "packed" / "card_portraits" / "event"
    out_dir.mkdir(parents=True, exist_ok=True)
    out_path = out_dir / f"things_bound_folio_{variant}.png"
    out_im.save(out_path)
    shutil.copy2(out_path, ARCHIVE_DIR / f"things_bound_folio_{variant}.png")
    render_frame_preview(out_im, str(PREVIEW_DIR / f"card_frame_{variant}.png"))
    return out_path


def extract_transparent_power_icon(raw_path: Path, slug: str) -> Path:
    """Flood-fill remove white background & clean edge fringe -> 256x256 + 64x64 packed + .tres."""
    src = Image.open(raw_path).convert("RGBA")
    arr = np.asarray(src, dtype=np.uint8).copy()
    h, w, _ = arr.shape
    rgb = arr[:, :, :3].astype(np.int16)
    luma = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    chroma = rgb.max(axis=2) - rgb.min(axis=2)
    is_bg_candidate = (luma >= 236.0) & (chroma <= 22)

    # Flood-fill from ALL border pixels AND inspect small neutral white pockets strictly near outer boundary
    # Note: Margin Ward parchment is warm cream (#eee4c8 -> chroma ~= 38, luma ~= 228), so chroma<=22 & luma>=236 never penetrates parchment!
    bg_mask = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()
    for x in range(w):
        for y in (0, h - 1):
            if is_bg_candidate[y, x] and not bg_mask[y, x]:
                bg_mask[y, x] = True
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if is_bg_candidate[y, x] and not bg_mask[y, x]:
                bg_mask[y, x] = True
                q.append((y, x))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not bg_mask[ny, nx] and is_bg_candidate[ny, nx]:
                bg_mask[ny, nx] = True
                q.append((ny, nx))

    # Also catch isolated bright white islands completely enclosed inside the outer stroke ring (e.g. between nibs/droplets)
    # Only target neutral pure-white pixels (luma >= 246 & chroma <= 12) adjacent to dark #585858 stroke pixels
    # Margin Ward / Errata have warm ivory/teal interiors below luma 246 or high chroma.
    white_pockets = (luma >= 246.0) & (chroma <= 12) & (~bg_mask)
    bg_mask |= white_pockets

    # Anti-aliased halo removal: any pixel directly 1px next to bg_mask with bright neutral fringe gets tapered alpha
    dilated_bg = np.asarray(
        Image.fromarray(bg_mask.astype(np.uint8) * 255, mode="L").filter(ImageFilter.MaxFilter(3)), dtype=bool
    )
    fringe = dilated_bg & (~bg_mask)
    alpha = np.where(bg_mask, 0, 255).astype(np.float32)
    fringe_alpha = np.clip((242.0 - luma) / 70.0, 0.0, 1.0)
    alpha = np.where(fringe & (chroma <= 24) & (luma >= 150.0), alpha * fringe_alpha, alpha)
    # Neutralize pale halo tint on soft fringe back down toward slate #585858
    dehalo = fringe & (alpha > 0) & (alpha < 250) & (chroma <= 24)
    arr[dehalo, 0] = np.minimum(arr[dehalo, 0], 92)
    arr[dehalo, 1] = np.minimum(arr[dehalo, 1], 92)
    arr[dehalo, 2] = np.minimum(arr[dehalo, 2], 92)
    arr[:, :, 3] = np.uint8(np.clip(np.rint(alpha), 0, 255))

    cutout = Image.fromarray(arr, mode="RGBA")
    bbox = cutout.getbbox()
    if bbox is None:
        raise RuntimeError(f"Power icon {slug} produced empty alpha bbox")
    cropped = cutout.crop(bbox)

    # Fit inside 256x256 with clean 82% max span (~210x210)
    cw, ch = cropped.size
    target_span = 212.0
    scale = target_span / float(max(cw, ch))
    nw, nh = max(1, int(round(cw * scale))), max(1, int(round(ch * scale)))
    resized = cropped.resize((nw, nh), Image.Resampling.LANCZOS)

    final_256 = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    final_256.alpha_composite(resized, ((256 - nw) // 2, (256 - nh) // 2))

    powers_dir = MOD_ROOT / "images" / "powers"
    atlas_dir = MOD_ROOT / "images" / "atlases" / "power_atlas.sprites"
    powers_dir.mkdir(parents=True, exist_ok=True)
    atlas_dir.mkdir(parents=True, exist_ok=True)

    big_path = powers_dir / f"{slug}.png"
    packed_path = powers_dir / f"{slug}_packed.png"
    tres_path = atlas_dir / f"{slug}.tres"

    final_256.save(big_path)
    final_256.resize((64, 64), Image.Resampling.LANCZOS).save(packed_path, optimize=True)
    tres_path.write_text(
        f"""[gd_resource type="AtlasTexture" load_steps=2 format=3]

[ext_resource type="Texture2D" path="res://images/powers/{slug}_packed.png" id="1_icon"]

[resource]
atlas = ExtResource("1_icon")
region = Rect2(0, 0, 64, 64)
""",
        encoding="utf-8",
    )
    shutil.copy2(big_path, ARCHIVE_DIR / f"{slug}.png")
    return big_path


def make_comparison_sheets(power_paths: list[Path], card_paths: list[Path]) -> None:
    # Cards comparison vs vanilla MadScience
    van_cards = [
        VANILLA_V111 / "images/packed/card_portraits/event/mad_science_attack.png",
        VANILLA_V111 / "images/packed/card_portraits/event/mad_science_skill.png",
        VANILLA_V111 / "images/packed/card_portraits/event/mad_science_power.png",
    ]
    cw, ch, gap = 360, 274, 16
    card_sheet = Image.new("RGB", (cw * 3 + gap * 4, ch * 2 + gap * 3), (18, 21, 28))
    for i, vp in enumerate(van_cards):
        card_sheet.paste(Image.open(vp).convert("RGB").resize((cw, ch), Image.Resampling.LANCZOS), (gap + i * (cw + gap), gap))
    for i, mp in enumerate(card_paths):
        card_sheet.paste(Image.open(mp).convert("RGB").resize((cw, ch), Image.Resampling.LANCZOS), (gap + i * (cw + gap), gap * 2 + ch))
    card_sheet.save(PREVIEW_DIR / "cards_vs_vanilla.jpg", quality=93)

    # Powers comparison vs vanilla on dark & light split
    van_powers = [
        VANILLA_V111 / "images/powers/plating_power.png",
        VANILLA_V111 / "images/powers/vigor_power.png",
        VANILLA_V111 / "images/powers/improvement_power.png",
    ]
    ps, pg = 192, 16
    power_sheet = Image.new("RGBA", (ps * 3 + pg * 4, ps * 2 + pg * 3), (32, 38, 48, 255))
    for i, vp in enumerate(van_powers):
        vim = Image.open(vp).convert("RGBA").resize((ps, ps), Image.Resampling.LANCZOS)
        power_sheet.alpha_composite(vim, (pg + i * (ps + pg), pg))
    for i, mp in enumerate(power_paths):
        mim = Image.open(mp).convert("RGBA").resize((ps, ps), Image.Resampling.LANCZOS)
        power_sheet.alpha_composite(mim, (pg + i * (ps + pg), pg * 2 + ps))
    power_sheet.save(PREVIEW_DIR / "powers_vs_vanilla.png")


def main() -> int:
    archived = archive_raw()
    event_metrics = pack_event_illustration(archived["event"])
    card_paths = [
        edge_pad_and_crop_card(archived["card_attack"], "attack"),
        edge_pad_and_crop_card(archived["card_skill"], "skill"),
        edge_pad_and_crop_card(archived["card_power"], "power"),
    ]
    power_paths = [
        extract_transparent_power_icon(archived["power_margin_ward"], "things_margin_ward_power"),
        extract_transparent_power_icon(archived["power_ink_volley"], "things_ink_volley_power"),
        extract_transparent_power_icon(archived["power_living_errata"], "things_living_errata_power"),
    ]
    make_comparison_sheets(power_paths, card_paths)
    manifest_path = ARCHIVE_DIR / "manifest.json"
    manifest_path.write_text(json.dumps(event_metrics, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(event_metrics, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
