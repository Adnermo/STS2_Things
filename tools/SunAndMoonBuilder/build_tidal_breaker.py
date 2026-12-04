#!/usr/bin/env python3
"""Process the Mega Crit hand-painted gouache curling ocean wave breaker sheet into a
mathematically horizontally-seamless 2048x768 RGBA parallax VFX asset with crisp transparent
upper sky and protected deep-indigo wave body!
"""
from __future__ import annotations

import math
import shutil
import sys
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
SRC_DIR = ROOT / "source_assets" / "sun_and_moon"
BRAIN = Path(r"C:\Users\adner\.gemini\antigravity\brain\72a88296-2a0f-46df-b54d-099dc639d4aa")
AUDIT_DIR = BRAIN / "scratch" / "sun_and_moon_audit"
OUT_TEX = ROOT / "images" / "rooms" / "sun_and_moon" / "tidal_wave_breaker.png"


def find_source(cli_arg: str | None) -> Path:
    if cli_arg and Path(cli_arg).is_file():
        return Path(cli_arg)
    cands = sorted(BRAIN.glob("sun_and_moon_tidal_breaker_*.jpg")) + sorted(BRAIN.glob("sun_and_moon_tidal_breaker_*.png"))
    if cands:
        return cands[-1]
    fallback = SRC_DIR / "tidal_breaker_raw.jpg"
    if fallback.is_file():
        return fallback
    raise FileNotFoundError("No tidal breaker source image found.")


def extract_wave_rgba(rgb: np.ndarray) -> np.ndarray:
    """Top-connected flood-fill removes pitch-black sky while preserving deep-indigo wave bellies & flying spray droplets."""
    h, w, _ = rgb.shape
    max_c = rgb.max(axis=2)
    is_sky = max_c < 20.0

    ext = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()
    # Seed strictly from top edge (and upper 25% of left/right edges where sky sits)
    for x in range(w):
        if is_sky[0, x] and not ext[0, x]:
            ext[0, x] = True
            q.append((0, x))
    for y in range(int(h * 0.30)):
        for x in (0, w - 1):
            if is_sky[y, x] and not ext[y, x]:
                ext[y, x] = True
                q.append((y, x))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not ext[ny, nx] and is_sky[ny, nx]:
                ext[ny, nx] = True
                q.append((ny, nx))

    # Smooth 2px anti-aliased fringe strictly hugging the exterior black sky
    ext_dil = np.asarray(
        Image.fromarray((ext.astype(np.uint8) * 255), mode="L").filter(ImageFilter.MaxFilter(5)),
        dtype=np.uint8,
    ) > 128

    alpha = np.where(ext, 0.0, 1.0).astype(np.float32)
    fringe = ext_dil & (~ext)
    # Softly feather dark fringe pixels touching black sky while keeping bright white foam razor-solid
    fringe_alpha = np.clip((max_c - 12.0) / 48.0, 0.0, 1.0)
    alpha = np.where(fringe, fringe_alpha, alpha)

    # Slight 0.6px Gaussian alpha polish for silky curved edges
    alpha_im = Image.fromarray(np.clip(alpha * 255.0, 0, 255).astype(np.uint8), mode="L").filter(ImageFilter.GaussianBlur(radius=0.65))
    alpha = np.asarray(alpha_im, dtype=np.float32) / 255.0
    alpha = np.where(ext, 0.0, alpha)

    # Un-premultiply fringe slightly against black so no dark halo hugs white spray droplets
    out_rgb = rgb.copy()
    decontam = fringe & (alpha > 0.08) & (alpha < 0.96)
    recovered = rgb / np.maximum(alpha[:, :, None], 0.25)
    out_rgb = np.where(decontam[:, :, None], np.clip(recovered, 0.0, 255.0), out_rgb)
    # Ensure bottom 8% is 100% solid opaque wave water so there's never a gap at the train rail
    out_rgb = np.where(alpha[:, :, None] <= 0.004, 0.0, out_rgb)
    alpha[int(h * 0.92):, :] = 1.0

    return np.dstack([
        np.clip(out_rgb, 0, 255).astype(np.uint8),
        np.clip(alpha * 255.0, 0, 255).astype(np.uint8),
    ])


def make_horizontally_seamless_rgba(rgba: np.ndarray, seam_frac: float = 0.16) -> np.ndarray:
    """Premultiplied horizontal wing cross-fade so the curling wave tiles seamlessly across 360° scroll!"""
    h, w, _ = rgba.shape
    rgb = rgba[:, :, :3].astype(np.float32)
    a = rgba[:, :, 3:4].astype(np.float32) / 255.0
    premul = rgb * a

    ov = int(round(w * seam_frac))
    t = np.linspace(0.0, 1.0, ov, dtype=np.float32)
    wt = (0.5 - 0.5 * np.cos(t * math.pi))[None, :, None]

    seam_premul = premul[:, w - ov:w] * (1.0 - wt) + premul[:, 0:ov] * wt
    seam_a = a[:, w - ov:w] * (1.0 - wt) + a[:, 0:ov] * wt

    stitched_premul = np.concatenate([seam_premul, premul[:, ov:w - ov]], axis=1)
    stitched_a = np.concatenate([seam_a, a[:, ov:w - ov]], axis=1)
    stitched_rgb = np.where(stitched_a > 0.004, stitched_premul / np.maximum(stitched_a, 0.004), 0.0)

    out_rgba = np.dstack([
        np.clip(stitched_rgb, 0, 255).astype(np.uint8),
        np.clip(stitched_a[:, :, 0] * 255.0, 0, 255).astype(np.uint8),
    ])
    # Fit cleanly into 2048x768 RGBA
    im = Image.fromarray(out_rgba, mode="RGBA").resize((2048, 768), Image.Resampling.LANCZOS)
    return np.asarray(im, dtype=np.uint8)


def main() -> None:
    src = find_source(sys.argv[1] if len(sys.argv) > 1 else None)
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, SRC_DIR / "tidal_breaker_raw.jpg")

    im = Image.open(src).convert("RGB")
    rgb = np.asarray(im, dtype=np.float32)

    rgba = extract_wave_rgba(rgb)
    seamless = make_horizontally_seamless_rgba(rgba, seam_frac=0.16)

    OUT_TEX.parent.mkdir(parents=True, exist_ok=True)
    out_im = Image.fromarray(seamless, mode="RGBA")
    out_im.save(OUT_TEX)

    # Save 2x horizontally tiled proof over dark nocturnal sky to inspect alpha edge & wrap seam!
    AUDIT_DIR.mkdir(parents=True, exist_ok=True)
    tile = out_im.resize((900, 338), Image.Resampling.LANCZOS)
    sheet = Image.new("RGBA", (1800, 380), (14, 28, 56, 255))
    sheet.alpha_composite(tile, (0, 42))
    sheet.alpha_composite(tile, (900, 42))
    draw = ImageDraw.Draw(sheet)
    draw.text((12, 12), "2x Seamless Horizontal Tile Audit (Seam at center x=900)", fill=(235, 245, 255, 255))
    draw.line([(900, 0), (900, 38)], fill=(255, 190, 80, 255), width=2)
    audit_path = AUDIT_DIR / "tidal_breaker_audit.png"
    sheet.convert("RGB").save(audit_path)
    print(f"TIDAL_BREAKER_PASS tex={OUT_TEX} audit={audit_path}")


if __name__ == "__main__":
    main()
