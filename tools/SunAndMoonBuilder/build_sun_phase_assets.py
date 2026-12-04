#!/usr/bin/env python3
"""Deterministic Phase-2 ("The Sun" / 日之章) asset pipeline for Act 3 Journey Boss “日与月” ("Sun and Moon").

Builds & verifies:
  1. images/rooms/sun_and_moon/sun_surface_equirect.png (2048x1024 RGBA, 360° seamless painted solar photosphere + relief Alpha)
  2. images/rooms/sun_and_moon/solar_prominence_arc.png (2048x768 RGBA, horizontally seamless curling gouache prominence layer)
  3. images/packed/card_portraits/token/things_sunstroke_card.png (1000x760 RGB Status Card portrait)
  4. images/powers/things_solar_corona_power.{png,_packed.png} + power_atlas .tres
  5. images/powers/things_solar_scorch_power.{png,_packed.png} + power_atlas .tres
  6. images/powers/things_celestial_cycle_power.{png,_packed.png} + power_atlas .tres
  7. Visual audits: sun_3d_turntable_proof.png, solar_flare_audit.png, sun_phase_assets_sheet.png
"""
from __future__ import annotations

import math
import shutil
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageOps

ROOT = Path(__file__).resolve().parents[2]
SRC_DIR = ROOT / "source_assets" / "sun_and_moon"
BRAIN = Path(r"C:\Users\adner\.gemini\antigravity\brain\72a88296-2a0f-46df-b54d-099dc639d4aa")
AUDIT_DIR = BRAIN / "scratch" / "sun_and_moon_audit"


def find_latest(pattern: str, fallback_name: str) -> Path:
    cands = sorted(BRAIN.glob(pattern), key=lambda p: p.stat().st_mtime)
    if cands:
        return cands[-1]
    fb = SRC_DIR / fallback_name
    if fb.is_file():
        return fb
    raise FileNotFoundError(f"Missing raw asset matching {pattern} (or {fb})")


def periodic_blur_gray(arr: np.ndarray, radius: float) -> np.ndarray:
    pad = max(8, int(math.ceil(radius * 3.0)))
    padded = np.concatenate([arr[:, -pad:], arr, arr[:, :pad]], axis=1)
    im = Image.fromarray(np.clip(padded, 0, 255).astype(np.uint8), mode="L")
    blurred = np.asarray(im.filter(ImageFilter.GaussianBlur(radius=radius)), dtype=np.float32)
    return blurred[:, pad:-pad]


def make_horizontally_seamless_rgb(rgb: np.ndarray, seam_frac: float = 0.22) -> np.ndarray:
    h, w, _ = rgb.shape
    ov = int(round(w * seam_frac))
    t = np.linspace(0.0, 1.0, ov, dtype=np.float32)
    w_low = 0.5 - 0.5 * np.cos(t * math.pi)
    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
    wave = 0.08 * np.sin(yy * math.tau * 4.0 + 0.9) + 0.05 * np.sin(yy * math.tau * 9.0 + 2.4)
    t_hi = np.clip((t[None, :] - 0.5 + wave) * 2.2 + 0.5, 0.0, 1.0)
    w_hi = 0.5 - 0.5 * np.cos(t_hi * math.pi)

    pil_full = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), mode="RGB")
    low_full = np.asarray(pil_full.filter(ImageFilter.GaussianBlur(radius=28.0)), dtype=np.float32)
    hi_full = rgb - low_full

    seam_low = low_full[:, w - ov:w] * (1.0 - w_low[None, :, None]) + low_full[:, 0:ov] * w_low[None, :, None]
    seam_hi = hi_full[:, w - ov:w] * (1.0 - w_hi[:, :, None]) + hi_full[:, 0:ov] * w_hi[:, :, None]
    seam_patch = np.clip(seam_low + seam_hi, 0.0, 255.0)
    stitched = np.concatenate([seam_patch, rgb[:, ov:w - ov]], axis=1)
    im = Image.fromarray(stitched.astype(np.uint8), mode="RGB").resize((2048, 1024), Image.Resampling.LANCZOS)
    return np.asarray(im, dtype=np.float32)


def soften_poles(rgb: np.ndarray, pole_frac: float = 0.08) -> np.ndarray:
    h, w, _ = rgb.shape
    out = rgb.copy()
    band = int(round(h * pole_frac))
    for y in range(band):
        s = 1.0 - (y / float(band))
        s = s * s * (3.0 - 2.0 * s)
        out[y] = out[y] * (1.0 - s * 0.90) + out[y].mean(axis=0, keepdims=True) * (s * 0.90)
        ys = h - 1 - y
        out[ys] = out[ys] * (1.0 - s * 0.90) + out[ys].mean(axis=0, keepdims=True) * (s * 0.90)
    return out


def bilateral_painterly_polish(rgb: np.ndarray, strength: float = 0.56) -> np.ndarray:
    """Edge-preserving horizontal-periodic bilateral polish matching our Moon's 80% realistic / 20% painted aesthetic."""
    h, w, _ = rgb.shape
    pad = 4
    padded = np.concatenate([rgb[:, -pad:], rgb, rgb[:, :pad]], axis=1)
    padded = np.pad(padded, ((pad, pad), (0, 0), (0, 0)), mode="edge")
    center = padded[pad:pad + h, pad:pad + w]
    acc = np.zeros_like(center, dtype=np.float32)
    wsum = np.zeros((h, w, 1), dtype=np.float32)

    inv_2sig_s2 = 1.0 / (2.0 * 2.2 * 2.2)
    inv_2sig_r2 = 1.0 / (2.0 * 30.0 * 30.0)
    offsets = [
        (dy, dx)
        for dy in (-3, -2, -1, 0, 1, 2, 3)
        for dx in (-3, -2, -1, 0, 1, 2, 3)
        if dx * dx + dy * dy <= 10
    ]
    for dy, dx in offsets:
        neigh = padded[pad + dy:pad + dy + h, pad + dx:pad + dx + w]
        diff = neigh - center
        dist_r2 = (diff[:, :, 0] ** 2 + diff[:, :, 1] ** 2 + diff[:, :, 2] ** 2) * (1.0 / 3.0)
        ws = math.exp(-(dx * dx + dy * dy) * inv_2sig_s2)
        wr = np.exp(-dist_r2 * inv_2sig_r2)
        wt = (ws * wr)[:, :, None]
        acc += neigh * wt
        wsum += wt

    bilateral = acc / np.maximum(wsum, 1e-5)
    return np.clip(rgb * (1.0 - strength) + bilateral * strength, 0.0, 255.0)


def build_sun_equirect(src_path: Path) -> np.ndarray:
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src_path, SRC_DIR / "sun_equirect_raw.jpg")

    im = Image.open(src_path).convert("RGB")
    # Crop outer 11% from each side FIRST so any edge inpaint seam near 10% is cleanly excised before 20% periodic stitch!
    orig_w, orig_h = im.size
    trim = int(round(orig_w * 0.11))
    cropped = im.crop((trim, 0, orig_w - trim, orig_h)).resize((2620, 1024), Image.Resampling.LANCZOS)
    rgb = np.asarray(cropped, dtype=np.float32)

    # Flatten any subtle horizontal brightness drift
    col_mean = rgb.mean(axis=(0, 2))
    col_smooth = np.asarray(
        Image.fromarray(np.tile(col_mean[None, :], (16, 1)).astype(np.uint8), mode="L")
        .filter(ImageFilter.GaussianBlur(radius=90.0)),
        dtype=np.float32,
    )[8]
    gain = np.clip(float(col_smooth.mean()) / np.maximum(col_smooth, 25.0), 0.88, 1.14)
    rgb = np.clip(rgb * gain[None, :, None], 0.0, 255.0)

    seamless = make_horizontally_seamless_rgb(rgb, seam_frac=0.22)
    seamless = soften_poles(seamless, pole_frac=0.08)

    # Relief Alpha: bright boiling convective plasma ridges high, dark volcanic sunspot umbrae sunken!
    luma = 0.299 * seamless[:, :, 0] + 0.587 * seamless[:, :, 1] + 0.114 * seamless[:, :, 2]
    macro = periodic_blur_gray(luma, radius=24.0)
    meso = periodic_blur_gray(luma, radius=5.0)
    fine = periodic_blur_gray(luma, radius=1.8)
    relief = 0.40 * macro + 0.40 * np.clip(128.0 + (meso - macro) * 1.8, 0.0, 255.0) + 0.20 * np.clip(128.0 + (fine - meso) * 1.6, 0.0, 255.0)
    p2, p98 = np.percentile(relief, [2.0, 98.0])
    height_a = periodic_blur_gray(np.clip((relief - p2) / max(p98 - p2, 1.0), 0.0, 1.0) * 216.0 + 20.0, radius=1.5)

    polished = bilateral_painterly_polish(seamless, strength=0.56)
    rgba = np.dstack([
        np.clip(polished, 0, 255).astype(np.uint8),
        np.clip(height_a, 0, 255).astype(np.uint8),
    ])

    dst = ROOT / "images" / "rooms" / "sun_and_moon" / "sun_surface_equirect.png"
    dst.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(rgba, mode="RGBA").save(dst)

    # Render 4-angle 3D Sun sphere turntable proof with authentic stellar limb darkening (white-gold center -> fiery orange-crimson rim!)
    tex_rgb = rgba[:, :, :3].astype(np.float32) / 255.0
    th, tw, _ = tex_rgb.shape
    size = 380
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    px = (xx - (size - 1) * 0.5) / (size * 0.43)
    py = (yy - (size - 1) * 0.5) / (size * 0.43)
    r2 = px * px + py * py
    pz = np.sqrt(np.maximum(0.0, 1.0 - np.minimum(r2, 1.0)))

    sheet = Image.new("RGB", (size * 4 + 40, size + 50), (32, 16, 10))
    draw = ImageDraw.Draw(sheet)
    for idx, deg in enumerate([0, 90, 180, 270]):
        spin = deg / 360.0
        tilt = math.radians(-6.5)
        ct, st = math.cos(tilt), math.sin(tilt)
        rx = px * ct - py * st
        ry = px * st + py * ct
        rz = pz
        lon = np.arctan2(rx, rz)
        lat = np.arcsin(np.clip(-ry, -1.0, 1.0))
        u = np.mod(lon / math.tau + 0.5 + spin, 1.0)
        v = np.clip(0.5 - lat / math.pi, 0.005, 0.995)
        ix = np.clip((u * (tw - 1)).astype(np.int32), 0, tw - 1)
        iy = np.clip((v * (th - 1)).astype(np.int32), 0, th - 1)
        alb = tex_rgb[iy, ix]

        # Authentic astrophysical solar limb darkening: blazing incandescent white-gold center -> fiery crimson-amber rim!
        mu = np.clip(pz, 0.0, 1.0)
        limb_c = np.stack([
            0.78 + 0.42 * np.power(mu, 0.35),
            0.22 + 0.92 * np.power(mu, 0.62),
            0.04 + 0.92 * np.power(mu, 1.15),
        ], axis=2)
        fresnel = np.power(1.0 - mu, 3.2)[:, :, None] * np.array([1.0, 0.52, 0.12], dtype=np.float32)[None, None, :] * 0.65
        lit = np.clip(alb * limb_c * 1.18 + fresnel, 0.0, 1.0)

        bg = np.array([0.14, 0.07, 0.04], dtype=np.float32)
        alpha = np.clip((1.0 - np.sqrt(np.minimum(r2, 2.0))) * 40.0, 0.0, 1.0)
        comp = bg[None, None, :] * (1.0 - alpha[:, :, None]) + lit * alpha[:, :, None]
        panel = Image.fromarray(np.clip(comp * 255.0, 0, 255).astype(np.uint8), mode="RGB")
        ox = 8 + idx * (size + 8)
        sheet.paste(panel, (ox, 38))
        draw.text((ox + 8, 12), f"3D Sun Spin {deg} deg (Seam-Check)", fill=(255, 235, 195))

    AUDIT_DIR.mkdir(parents=True, exist_ok=True)
    sheet.save(AUDIT_DIR / "sun_3d_turntable_proof.png")
    return rgba


def build_solar_flare_sheet(src_path: Path) -> Image.Image:
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src_path, SRC_DIR / "solar_flare_raw.jpg")

    im = Image.open(src_path).convert("RGB")
    rgb = np.asarray(im, dtype=np.float32)
    h, w, _ = rgb.shape
    max_c = rgb.max(axis=2)
    is_sky = max_c < 20.0

    ext = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()
    for x in range(w):
        if is_sky[0, x] and not ext[0, x]:
            ext[0, x] = True
            q.append((0, x))
    for y in range(int(h * 0.35)):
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

    ext_dil = np.asarray(
        Image.fromarray((ext.astype(np.uint8) * 255), mode="L").filter(ImageFilter.MaxFilter(5)),
        dtype=np.uint8,
    ) > 128

    alpha = np.where(ext, 0.0, 1.0).astype(np.float32)
    fringe = ext_dil & (~ext)
    alpha = np.where(fringe, np.clip((max_c - 12.0) / 48.0, 0.0, 1.0), alpha)
    alpha_im = Image.fromarray(np.clip(alpha * 255.0, 0, 255).astype(np.uint8), mode="L").filter(ImageFilter.GaussianBlur(radius=0.65))
    alpha = np.where(ext, 0.0, np.asarray(alpha_im, dtype=np.float32) / 255.0)

    out_rgb = rgb.copy()
    decontam = fringe & (alpha > 0.08) & (alpha < 0.96)
    out_rgb = np.where(decontam[:, :, None], np.clip(rgb / np.maximum(alpha[:, :, None], 0.25), 0.0, 255.0), out_rgb)
    out_rgb = np.where(alpha[:, :, None] <= 0.004, 0.0, out_rgb)
    alpha[int(h * 0.92):, :] = 1.0

    # Horizontally seamless 16% wing cross-fade -> 2048x768 RGBA!
    premul = out_rgb * alpha[:, :, None]
    ov = int(round(w * 0.16))
    t = np.linspace(0.0, 1.0, ov, dtype=np.float32)
    wt = (0.5 - 0.5 * np.cos(t * math.pi))[None, :, None]
    s_premul = premul[:, w - ov:w] * (1.0 - wt) + premul[:, 0:ov] * wt
    s_a = alpha[:, w - ov:w, None] * (1.0 - wt) + alpha[:, 0:ov, None] * wt
    full_premul = np.concatenate([s_premul, premul[:, ov:w - ov]], axis=1)
    full_a = np.concatenate([s_a, alpha[:, ov:w - ov, None]], axis=1)
    full_rgb = np.where(full_a > 0.004, full_premul / np.maximum(full_a, 0.004), 0.0)

    rgba = np.dstack([
        np.clip(full_rgb, 0, 255).astype(np.uint8),
        np.clip(full_a[:, :, 0] * 255.0, 0, 255).astype(np.uint8),
    ])
    out_im = Image.fromarray(rgba, mode="RGBA").resize((2048, 768), Image.Resampling.LANCZOS)
    dst = ROOT / "images" / "rooms" / "sun_and_moon" / "solar_prominence_arc.png"
    dst.parent.mkdir(parents=True, exist_ok=True)
    out_im.save(dst)

    # 2x tiled proof
    tile = out_im.resize((900, 338), Image.Resampling.LANCZOS)
    sheet = Image.new("RGBA", (1800, 380), (42, 22, 14, 255))
    sheet.alpha_composite(tile, (0, 42))
    sheet.alpha_composite(tile, (900, 42))
    draw = ImageDraw.Draw(sheet)
    draw.text((12, 12), "2x Seamless Solar Prominence Audit (Seam at x=900)", fill=(255, 240, 210, 255))
    draw.line([(900, 0), (900, 38)], fill=(255, 220, 80, 255), width=2)
    sheet.convert("RGB").save(AUDIT_DIR / "solar_flare_audit.png")
    return out_im


def build_power_icon(src_path: Path, slug: str) -> Image.Image:
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src_path, SRC_DIR / f"{slug}_raw.jpg")

    im = Image.open(src_path).convert("RGB")
    arr = np.asarray(im, dtype=np.float32)
    h, w = arr.shape[:2]

    is_white = (arr[:, :, 0] > 234.0) & (arr[:, :, 1] > 234.0) & (arr[:, :, 2] > 234.0)
    ext = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()
    for x in range(w):
        for y in (0, h - 1):
            if is_white[y, x] and not ext[y, x]:
                ext[y, x] = True
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if is_white[y, x] and not ext[y, x]:
                ext[y, x] = True
                q.append((y, x))
    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not ext[ny, nx] and is_white[ny, nx]:
                ext[ny, nx] = True
                q.append((ny, nx))

    ext_dil = np.asarray(
        Image.fromarray((ext.astype(np.uint8) * 255), mode="L").filter(ImageFilter.MaxFilter(5)),
        dtype=np.uint8,
    ) > 128
    luma = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]
    alpha = np.where(ext, 0.0, 1.0).astype(np.float32)
    fringe = ext_dil & (~ext) & (luma > 135.0)
    alpha = np.where(fringe, np.clip((242.0 - luma) / 105.0, 0.0, 1.0), alpha)

    out_rgb = arr.copy()
    decontam = fringe & (alpha > 0.04) & (alpha < 0.98)
    recovered = (arr - (1.0 - alpha[:, :, None]) * 255.0) / np.maximum(alpha[:, :, None], 0.18)
    out_rgb = np.where(decontam[:, :, None], np.clip(recovered, 0.0, 255.0), out_rgb)
    out_rgb = np.where(alpha[:, :, None] <= 0.01, 0.0, out_rgb)

    rgba_full = Image.fromarray(
        np.dstack([np.clip(out_rgb, 0, 255).astype(np.uint8), np.clip(alpha * 255.0, 0, 255).astype(np.uint8)]),
        mode="RGBA",
    )
    ys, xs = np.where(alpha > 0.25)
    cropped = rgba_full.crop((int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1))

    def fit_square(size: int, margin: float) -> Image.Image:
        inner = int(round(size * (1.0 - 2.0 * margin)))
        sc = min(inner / cropped.width, inner / cropped.height)
        nw, nh = max(1, int(round(cropped.width * sc))), max(1, int(round(cropped.height * sc)))
        res = cropped.resize((nw, nh), Image.Resampling.LANCZOS)
        canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
        canvas.paste(res, ((size - nw) // 2, (size - nh) // 2), res)
        return canvas

    im256 = fit_square(256, 0.075)
    im64 = fit_square(64, 0.065)

    p_dir = ROOT / "images" / "powers"
    p_dir.mkdir(parents=True, exist_ok=True)
    im256.save(p_dir / f"{slug}.png")
    im64.save(p_dir / f"{slug}_packed.png")

    tres_dir = ROOT / "images" / "atlases" / "power_atlas.sprites"
    tres_dir.mkdir(parents=True, exist_ok=True)
    (tres_dir / f"{slug}.tres").write_text(
        '[gd_resource type="AtlasTexture" load_steps=2 format=3]\n'
        f'[ext_resource type="Texture2D" path="res://images/powers/{slug}_packed.png" id="1"]\n'
        '[resource]\n'
        'atlas = ExtResource("1")\n'
        'region = Rect2(0, 0, 64, 64)\n',
        encoding="utf-8",
    )
    return im256


def build_sunstroke_card(src_path: Path) -> Image.Image:
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src_path, SRC_DIR / "sunstroke_card_raw.jpg")
    im = Image.open(src_path).convert("RGB")
    fitted = ImageOps.fit(im, (1000, 760), method=Image.Resampling.LANCZOS, centering=(0.5, 0.5))
    dst = ROOT / "images" / "packed" / "card_portraits" / "token" / "things_sunstroke_card.png"
    dst.parent.mkdir(parents=True, exist_ok=True)
    fitted.save(dst)
    return fitted


def main() -> None:
    AUDIT_DIR.mkdir(parents=True, exist_ok=True)
    sun_src = find_latest("sun_and_moon_sun_equirect_*.jpg", "sun_equirect_raw.jpg")
    flare_src = find_latest("sun_and_moon_solar_flare_*.jpg", "solar_flare_raw.jpg")
    card_src = find_latest("things_sunstroke_card_*.jpg", "sunstroke_card_raw.jpg")
    corona_src = find_latest("things_solar_corona_power*.jpg", "things_solar_corona_power_raw.jpg")
    scorch_src = find_latest("things_solar_scorch_power*.jpg", "things_solar_scorch_power_raw.jpg")
    cycle_src = find_latest("things_celestial_cycle_power*.jpg", "things_celestial_cycle_power_raw.jpg")

    build_sun_equirect(sun_src)
    build_solar_flare_sheet(flare_src)
    card_im = build_sunstroke_card(card_src)
    p_corona = build_power_icon(corona_src, "things_solar_corona_power")
    p_scorch = build_power_icon(scorch_src, "things_solar_scorch_power")
    p_cycle = build_power_icon(cycle_src, "things_celestial_cycle_power")

    sheet = Image.new("RGB", (1440, 680), (24, 20, 22))
    draw = ImageDraw.Draw(sheet)
    for idx, (label, pim) in enumerate([
        ("1. Solar Corona Power", p_corona),
        ("2. Solar Scorch Power", p_scorch),
        ("3. Celestial Cycle Power", p_cycle),
    ]):
        px = 24 + idx * 320
        bg = Image.new("RGBA", (280, 280), (34, 30, 36, 255))
        bg.alpha_composite(pim, (12, 12))
        sheet.paste(bg.convert("RGB"), (px, 40))
        mini = Image.new("RGBA", (64, 64), (34, 30, 36, 255))
        mini.alpha_composite(pim.resize((52, 52), Image.Resampling.LANCZOS), (6, 6))
        sheet.paste(mini.convert("RGB"), (px + 108, 336))
        draw.text((px + 4, 14), label, fill=(255, 240, 215))

    sheet.paste(card_im.resize((420, 319), Image.Resampling.LANCZOS), (990, 40))
    draw.text((994, 14), "4. Sunstroke Card Portrait (1000x760)", fill=(255, 240, 215))

    sheet_path = AUDIT_DIR / "sun_phase_assets_sheet.png"
    sheet.save(sheet_path)
    print(f"SUN_PHASE_ASSETS_PASS -> {sheet_path}")


if __name__ == "__main__":
    main()
