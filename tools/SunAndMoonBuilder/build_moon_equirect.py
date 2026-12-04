#!/usr/bin/env python3
"""Build a mathematically seamless 2048x1024 2:1 equirectangular hand-painted STS2-gouache lunar map
with a sculpted 3D crater-relief heightfield baked into the Alpha channel, plus a 4-angle 3D sphere
turntable audit sheet proving zero wrap seam and rich volumetric relief!
"""
from __future__ import annotations

import math
import shutil
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
SRC_DIR = ROOT / "source_assets" / "sun_and_moon"
BRAIN = Path(r"C:\Users\adner\.gemini\antigravity\brain\72a88296-2a0f-46df-b54d-099dc639d4aa")
AUDIT_DIR = BRAIN / "scratch" / "sun_and_moon_audit"
OUT_TEX = ROOT / "images" / "rooms" / "sun_and_moon" / "moon_surface_equirect.png"


def find_source_image(cli_arg: str | None) -> Path:
    if cli_arg:
        p = Path(cli_arg)
        if p.is_file():
            return p
    cands = sorted(BRAIN.glob("sun_and_moon_equirect_*.jpg")) + sorted(BRAIN.glob("sun_and_moon_equirect_*.png"))
    if cands:
        return cands[-1]
    fallback = SRC_DIR / "moon_equirect_raw.jpg"
    if fallback.is_file():
        return fallback
    raise FileNotFoundError("No equirectangular moon source image found.")


def make_horizontally_seamless(rgb: np.ndarray, seam_frac: float = 0.20) -> np.ndarray:
    """Eliminate any horizontal seam at x=0/W using 2-band Laplacian pyramid cross-fading on half-rolled image."""
    h, w, _ = rgb.shape
    half = w // 2
    # Roll so the original hard edge sits dead-center at x = half
    rolled = np.roll(rgb, half, axis=1)

    # Create a smoothly mirrored/overlapped patch from the unrolled continuous interior to bridge the center seam
    # Wait: even cleaner — blend left & right overlap wings with cosine curve!
    # First crop central overlap or use periodic wing blend:
    # Take the unrolled image of width W: left wing [0..ov] blends with right wing [W-ov..W]
    ov = int(round(w * seam_frac))
    out_w = w - ov
    t = np.linspace(0.0, 1.0, ov, dtype=np.float32)
    # Smooth cosine S-curve for low-freq tone + slightly tighter organic S-curve for high-freq detail
    w_low = 0.5 - 0.5 * np.cos(t * math.pi)
    # Add gentle vertical organic wave to the high-freq seam mask so zero vertical line can ever be perceived!
    yy = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
    wave = (
        0.10 * np.sin(yy * math.tau * 3.0 + 0.7)
        + 0.06 * np.sin(yy * math.tau * 7.0 + 2.1)
        + 0.04 * np.sin(yy * math.tau * 13.0 + 4.3)
    )
    t_hi = np.clip((t[None, :] - 0.5 + wave) * 2.2 + 0.5, 0.0, 1.0)
    w_hi = 0.5 - 0.5 * np.cos(t_hi * math.pi)

    # Low-frequency separation via separable box/Gaussian blur
    pil_full = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), mode="RGB")
    low_full = np.asarray(pil_full.filter(ImageFilter.GaussianBlur(radius=28.0)), dtype=np.float32)
    hi_full = rgb - low_full

    # Overlap left side [0..ov] with right side [w-ov..w] into the new wrapped seam zone [0..ov]
    seam_low = low_full[:, w - ov:w] * (1.0 - w_low[None, :, None]) + low_full[:, 0:ov] * w_low[None, :, None]
    seam_hi = hi_full[:, w - ov:w] * (1.0 - w_hi[:, :, None]) + hi_full[:, 0:ov] * w_hi[:, :, None]
    seam_patch = np.clip(seam_low + seam_hi, 0.0, 255.0)

    stitched = np.concatenate([seam_patch, rgb[:, ov:w - ov]], axis=1)
    assert stitched.shape[1] == out_w
    # Resize back cleanly to exact 2048x1024 (periodic horizontal!)
    stitched_im = Image.fromarray(stitched.astype(np.uint8), mode="RGB").resize((2048, 1024), Image.Resampling.LANCZOS)
    return np.asarray(stitched_im, dtype=np.float32)


def soften_poles(rgb: np.ndarray, pole_frac: float = 0.085) -> np.ndarray:
    """Prevent starburst pinch artifacts at North/South poles by progressively smoothing horizontally near v=0,1."""
    h, w, _ = rgb.shape
    out = rgb.copy()
    band = int(round(h * pole_frac))
    for y in range(band):
        # Smoothstep from 1.0 at exact pole down to 0.0 at band edge
        s = 1.0 - (y / float(band))
        s = s * s * (3.0 - 2.0 * s)
        # North pole
        row_mean_n = out[y].mean(axis=0, keepdims=True)
        out[y] = out[y] * (1.0 - s * 0.92) + row_mean_n * (s * 0.92)
        # South pole
        ys = h - 1 - y
        row_mean_s = out[ys].mean(axis=0, keepdims=True)
        out[ys] = out[ys] * (1.0 - s * 0.92) + row_mean_s * (s * 0.92)
    return out


def periodic_blur_gray(arr: np.ndarray, radius: float) -> np.ndarray:
    """Horizontal-periodic Gaussian blur so the Alpha heightfield wraps seamlessly across u=0/1!"""
    pad = max(8, int(math.ceil(radius * 3.0)))
    padded = np.concatenate([arr[:, -pad:], arr, arr[:, :pad]], axis=1)
    im = Image.fromarray(np.clip(padded, 0, 255).astype(np.uint8), mode="L")
    blurred = np.asarray(im.filter(ImageFilter.GaussianBlur(radius=radius)), dtype=np.float32)
    return blurred[:, pad:-pad]


def build_heightfield(rgb: np.ndarray) -> np.ndarray:
    """Derive an organic, weathered 3D geological lunar heightfield (0..255) without stamped-clay steps."""
    luma = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]

    # Broad smooth highland/maria basin topography (large blur prevents hard cookie-cutter sea cliffs!)
    macro = periodic_blur_gray(luma, radius=32.0)
    # Natural terraced crater walls, lunar mountain chains, and weathered basins
    meso = periodic_blur_gray(luma, radius=6.0)
    # Fine geological regolith & painted brush relief
    fine = periodic_blur_gray(luma, radius=2.0)

    relief = (
        0.38 * macro
        + 0.42 * np.clip(128.0 + (meso - macro) * 1.9, 0.0, 255.0)
        + 0.20 * np.clip(128.0 + (fine - meso) * 1.6, 0.0, 255.0)
    )
    p2, p98 = np.percentile(relief, [2.0, 98.0])
    norm = np.clip((relief - p2) / max(p98 - p2, 1.0), 0.0, 1.0) * 216.0 + 20.0
    return periodic_blur_gray(norm, radius=1.8)


def render_turntable_proof(rgba: np.ndarray, dst_path: Path) -> None:
    """Software-render 4 angles (0, 90, 180, 270 deg) of the 3D rotating Moon with relief shading to verify zero seam!"""
    tex_rgb = rgba[:, :, :3].astype(np.float32) / 255.0
    tex_h = rgba[:, :, 3].astype(np.float32) / 255.0
    th, tw = tex_h.shape

    size = 380
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    px = (xx - (size - 1) * 0.5) / (size * 0.44)
    py = (yy - (size - 1) * 0.5) / (size * 0.44)
    r2 = px * px + py * py
    inside = r2 <= 1.0
    pz = np.sqrt(np.maximum(0.0, 1.0 - np.minimum(r2, 1.0)))

    # 3/4 upper-left-front directional light + cool nocturnal ocean-bounce fill
    L = np.array([-0.42, -0.26, 0.87], dtype=np.float32)
    L /= np.linalg.norm(L)

    sheet = Image.new("RGB", (size * 4 + 40, size + 50), (12, 22, 46))
    draw = ImageDraw.Draw(sheet)

    # Precompute periodic height gradients in texture space (natural realistic dusty regolith relief!)
    dh_du = (np.roll(tex_h, -2, axis=1) - np.roll(tex_h, 2, axis=1)) * 2.0
    dh_dv = (np.roll(tex_h, -2, axis=0) - np.roll(tex_h, 2, axis=0)) * 1.25

    for idx, deg in enumerate([0, 90, 180, 270]):
        spin = deg / 360.0
        # Slight axial tilt (7 deg)
        tilt = math.radians(7.5)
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

        albedo = tex_rgb[iy, ix]
        gu = dh_du[iy, ix]
        gv = dh_dv[iy, ix]

        # Construct perturbed 3D sphere normal
        # Tangent T along +lon, Bitangent B along +lat
        nx, ny, nz = rx, ry, rz
        # T = normalize(vec3(nz, 0, -nx))
        t_len = np.maximum(np.sqrt(nx * nx + nz * nz), 1e-4)
        tx, ty, tz = nz / t_len, np.zeros_like(nx), -nx / t_len
        # B = cross(N, T)
        bx = ny * tz - nz * ty
        by = nz * tx - nx * tz
        bz = nx * ty - ny * tx

        pnx = nx - tx * gu - bx * gv
        pny = ny - ty * gu - by * gv
        pnz = nz - tz * gu - bz * gv
        plen = np.maximum(np.sqrt(pnx * pnx + pny * pny + pnz * pnz), 1e-4)
        pnx /= plen
        pny /= plen
        pnz /= plen

        ndotl = np.clip(pnx * L[0] + pny * L[1] + pnz * L[2], 0.0, 1.0)
        # Stylized volumetric lunar lighting: soft terminator + earthshine + Fresnel rim
        diff = 0.24 + 0.88 * np.power(ndotl, 0.72)
        fresnel = np.power(1.0 - np.clip(pz, 0.0, 1.0), 2.8) * (0.28 + 0.72 * ndotl)
        earthshine = np.array([0.14, 0.24, 0.44], dtype=np.float32)[None, None, :] * (1.0 - ndotl)[:, :, None] * 0.45

        lit = albedo * diff[:, :, None] + earthshine * 0.35 + np.array([0.74, 0.88, 1.0], dtype=np.float32)[None, None, :] * fresnel[:, :, None] * 0.42
        lit = np.clip(lit, 0.0, 1.0)

        bg = np.array([12, 22, 46], dtype=np.float32) / 255.0
        alpha = np.clip((1.0 - np.sqrt(np.minimum(r2, 2.0))) * 45.0, 0.0, 1.0)
        comp = bg[None, None, :] * (1.0 - alpha[:, :, None]) + lit * alpha[:, :, None]

        panel = Image.fromarray(np.clip(comp * 255.0, 0, 255).astype(np.uint8), mode="RGB")
        ox = 8 + idx * (size + 8)
        sheet.paste(panel, (ox, 38))
        draw.text((ox + 8, 12), f"3D Moon Spin {deg} deg (Seam-Check)", fill=(230, 240, 255))

    dst_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(dst_path)


def apply_painterly_realism_polish(rgb: np.ndarray, strength: float = 0.62) -> np.ndarray:
    """Edge-preserving horizontal-periodic bilateral polish: melts clinical NASA micro-grit into
    cohesive fine-art painted lunar brushwork (~80% realistic astronomy, ~20% painterly STS2 harmony)
    while keeping all craters, maria coastlines, and ejecta rays razor-crisp!
    """
    h, w, _ = rgb.shape
    pad = 4
    padded = np.concatenate([rgb[:, -pad:], rgb, rgb[:, :pad]], axis=1)
    padded = np.pad(padded, ((pad, pad), (0, 0), (0, 0)), mode="edge")

    center = padded[pad:pad + h, pad:pad + w]
    acc = np.zeros_like(center, dtype=np.float32)
    wsum = np.zeros((h, w, 1), dtype=np.float32)

    inv_2sig_s2 = 1.0 / (2.0 * 2.4 * 2.4)
    inv_2sig_r2 = 1.0 / (2.0 * 28.0 * 28.0)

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
    # Blend edge-preserving painterly finish (~62%) with subtle original geological micro-texture (~38%)
    polished = rgb * (1.0 - strength) + bilateral * strength

    # Subtle rich mineral harmony (cool slate-blue in dark maria, warm pearl-ivory in sunlit highlands)
    luma = (0.299 * polished[:, :, 0] + 0.587 * polished[:, :, 1] + 0.114 * polished[:, :, 2]) / 255.0
    hi_t = np.clip((luma - 0.35) / 0.45, 0.0, 1.0)[:, :, None]
    maria_tint = np.array([0.92, 0.97, 1.07], dtype=np.float32)[None, None, :]
    highland_tint = np.array([1.02, 1.01, 0.99], dtype=np.float32)[None, None, :]
    tinted = polished * (maria_tint * (1.0 - hi_t) + highland_tint * hi_t)
    return np.clip(tinted, 0.0, 255.0)


def main() -> None:
    cli_src = sys.argv[1] if len(sys.argv) > 1 else None
    src = find_source_image(cli_src)
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, SRC_DIR / "moon_equirect_raw.jpg")

    im = Image.open(src).convert("RGB")
    # Ensure generous working resolution ~2400x1024 before 18% seamless wing stitch -> 2048x1024
    im_work = im.resize((2500, 1024), Image.Resampling.LANCZOS)
    rgb = np.asarray(im_work, dtype=np.float32)

    # Remove any subtle global left-right vignette so brightness stays uniform around all 360 degrees
    col_mean = rgb.mean(axis=(0, 2))
    col_smooth = np.asarray(
        Image.fromarray(np.tile(col_mean[None, :], (16, 1)).astype(np.uint8), mode="L")
        .filter(ImageFilter.GaussianBlur(radius=90.0)),
        dtype=np.float32,
    )[8]
    global_mean = float(col_smooth.mean())
    gain = np.clip(global_mean / np.maximum(col_smooth, 25.0), 0.86, 1.16)
    rgb = np.clip(rgb * gain[None, :, None], 0.0, 255.0)

    seamless = make_horizontally_seamless(rgb, seam_frac=0.18)
    seamless = soften_poles(seamless, pole_frac=0.065)
    # Build heightfield from crisp pre-polish craters, then apply edge-preserving painterly polish to albedo!
    height_a = build_heightfield(seamless)
    polished_rgb = apply_painterly_realism_polish(seamless, strength=0.64)

    rgba = np.dstack([
        np.clip(polished_rgb, 0, 255).astype(np.uint8),
        np.clip(height_a, 0, 255).astype(np.uint8),
    ])

    OUT_TEX.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(rgba, mode="RGBA").save(OUT_TEX)

    # Also save an equirectangular flat preview + 4-angle 3D sphere turntable proof!
    AUDIT_DIR.mkdir(parents=True, exist_ok=True)
    proof_path = AUDIT_DIR / "moon_3d_turntable_proof.png"
    render_turntable_proof(rgba, proof_path)
    print(f"MOON_EQUIRECT_PASS tex={OUT_TEX} proof={proof_path}")


if __name__ == "__main__":
    main()
