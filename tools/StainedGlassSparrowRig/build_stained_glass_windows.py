"""
Build pixel-exact European Gothic cathedral stained-glass window panes and chromatic light
transmission maps for all 3 Journey corridor variants used by ThingsStainedGlassSparrowsWeak
(`journey_corridor_01`, `journey_corridor_02`, `journey_corridor_worn_01`).

Outputs (under STS2_Things/images/rooms/journey_corridor/):
  - stained_glass_pane_{01,02,worn_01}.png   (2048x960 RGBA, backlit leaded stained-glass panes)
  - stained_glass_light_{01,02,worn_01}.png  (1024x480 RGB, pure saturated chromatic transmission map
                                              with morphological dilation for artifact-free mipmaps)
And a visual audit sheet in the conversation scratch directory.
"""
from __future__ import annotations

from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(r"d:\Things\Things-Workspace\STS2_Things")
ROOM_DIR = ROOT / "images" / "rooms" / "journey_corridor"
ART_DIR = Path(r"C:\Users\adner\.gemini\antigravity\brain\0899935f-0514-4d21-8fcb-64526aed1c61")
SCRATCH = ART_DIR / "scratch"
SCRATCH.mkdir(parents=True, exist_ok=True)

WARM_SRC = ART_DIR / "cathedral_glass_warm_v1_1796047411325.jpg"
COOL_SRC = ART_DIR / "cathedral_glass_cool_v1_1796047423840.jpg"


def rgb_to_hsv(rgb: np.ndarray) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    mx = np.maximum(np.maximum(r, g), b)
    mn = np.minimum(np.minimum(r, g), b)
    df = mx - mn
    h = np.zeros_like(mx)
    nz = df > 1e-6
    m_r = nz & (mx == r)
    m_g = nz & (mx == g) & (~m_r)
    m_b = nz & (~m_r) & (~m_g)
    h[m_r] = ((g[m_r] - b[m_r]) / df[m_r]) % 6.0
    h[m_g] = ((b[m_g] - r[m_g]) / df[m_g]) + 2.0
    h[m_b] = ((r[m_b] - g[m_b]) / df[m_b]) + 4.0
    h = (h / 6.0) % 1.0
    s = np.where(mx > 1e-6, df / np.maximum(mx, 1e-6), 0.0)
    return h, s, mx


def hsv_to_rgb(h: np.ndarray, s: np.ndarray, v: np.ndarray) -> np.ndarray:
    h6 = (h % 1.0) * 6.0
    i = np.floor(h6).astype(np.int32) % 6
    f = h6 - np.floor(h6)
    p = v * (1.0 - s)
    q = v * (1.0 - s * f)
    t = v * (1.0 - s * (1.0 - f))
    out = np.zeros(h.shape + (3,), dtype=np.float32)
    for k, (rc, gc, bc) in enumerate([(v, t, p), (q, v, p), (p, v, t), (p, q, v), (t, p, v), (v, p, q)]):
        m = i == k
        out[m, 0] = rc[m]
        out[m, 1] = gc[m]
        out[m, 2] = bc[m]
    return out


def recolor_glass(img: Image.Image, hue_shift: float, sat_mult: float, val_mult: float,
                  tint_rgb: tuple[float, float, float] = (1.0, 1.0, 1.0)) -> Image.Image:
    """Shift only stained-glass jewel tones while preserving dark pewter lead cames untouched!"""
    arr = np.asarray(img.convert("RGB"), dtype=np.float32) / 255.0
    h, s, v = rgb_to_hsv(arr)
    # Identify glass vs dark pewter lead lines (low v & low s stay dark neutral iron)
    is_glass = np.clip((v - 0.14) / 0.18, 0.0, 1.0) * np.clip((s + v * 0.35 - 0.14) / 0.22, 0.0, 1.0)
    h2 = (h + hue_shift) % 1.0
    s2 = np.clip(s * sat_mult, 0.0, 1.0)
    v2 = np.clip(v * val_mult, 0.0, 1.0)
    shifted = hsv_to_rgb(h2, s2, v2)
    shifted *= np.array(tint_rgb, dtype=np.float32)[None, None, :]
    out = arr * (1.0 - is_glass[..., None]) + np.clip(shifted, 0.0, 1.0) * is_glass[..., None]
    return Image.fromarray((np.clip(out, 0.0, 1.0) * 255.0).astype(np.uint8), "RGB")


def prepare_palette_panels() -> dict[str, Image.Image]:
    """
    Crop the concentric Gothic rose-wheel + twin pointed lancet core from both source sheets
    and derive 6 rich European cathedral color harmonies so every window bay casts a distinct
    stained-glass color shaft!
    """
    warm = Image.open(WARM_SRC).convert("RGB")
    cool = Image.open(COOL_SRC).convert("RGB")
    ww, wh = warm.size
    cw, ch = cool.size

    # Crop exact central Gothic arch (upper rose medallion + twin pointed lancets)
    warm_arch = warm.crop((int(ww * 0.235), int(wh * 0.015), int(ww * 0.765), int(wh * 0.945)))
    cool_arch = cool.crop((int(cw * 0.245), int(ch * 0.015), int(cw * 0.755), int(ch * 0.835)))

    return {
        # 0: Ruby Crimson & Antique Gold (deep Gothic scarlet-rose + glowing honey rose wheel)
        "ruby_gold": recolor_glass(warm_arch, hue_shift=-0.025, sat_mult=1.22, val_mult=1.08,
                                   tint_rgb=(1.06, 0.94, 0.94)),
        # 1: Cobalt Sapphire & Luminous Teal (classic Chartres Cathedral blue & aqua)
        "cobalt_teal": recolor_glass(cool_arch, hue_shift=0.0, sat_mult=1.18, val_mult=1.14,
                                     tint_rgb=(0.94, 1.02, 1.08)),
        # 2: Antique Amber-Gold & Royal Amethyst-Rose (warm sunlit cathedral amber & plum)
        "amber_rose": recolor_glass(warm_arch, hue_shift=+0.055, sat_mult=1.16, val_mult=1.12,
                                    tint_rgb=(1.06, 1.00, 0.90)),
        # 3: Emerald-Viridian & Sea-Gold (radiant cathedral emerald-jade & aquamarine)
        "emerald_cyan": recolor_glass(cool_arch, hue_shift=-0.165, sat_mult=1.22, val_mult=1.16,
                                      tint_rgb=(0.90, 1.08, 0.96)),
        # 4: Royal Amethyst-Violet & Magenta-Gold (mystical cathedral violet & ruby-purple)
        "violet_rose": recolor_glass(cool_arch, hue_shift=+0.155, sat_mult=1.24, val_mult=1.16,
                                     tint_rgb=(1.06, 0.90, 1.08)),
        # 5: Solar Gold & Scarlet-Azure (bright clerestory gold-amber with jewel warmth)
        "solar_amber": recolor_glass(warm_arch, hue_shift=+0.085, sat_mult=1.18, val_mult=1.15,
                                     tint_rgb=(1.08, 1.02, 0.86)),
    }


def find_window_bays(mask_arr: np.ndarray, min_width: int = 80) -> list[tuple[int, int, int, int]]:
    """Detect horizontal window bay bounding boxes (x0, y0, x1, y1) via column projection."""
    col_has = (mask_arr > 40).any(axis=0)
    bays: list[tuple[int, int, int, int]] = []
    in_run = False
    x0 = 0
    for x, flag in enumerate(col_has):
        if flag and not in_run:
            x0 = x
            in_run = True
        elif not flag and in_run:
            if x - x0 >= min_width:
                ys = np.where((mask_arr[:, x0:x] > 40).any(axis=1))[0]
                bays.append((x0, int(ys.min()), x, int(ys.max()) + 1))
            in_run = False
    if in_run and len(col_has) - x0 >= min_width:
        ys = np.where((mask_arr[:, x0:] > 40).any(axis=1))[0]
        bays.append((x0, int(ys.min()), len(col_has), int(ys.max()) + 1))
    return bays


def extract_pure_light_rgb(pane_rgb: np.ndarray, pane_alpha: np.ndarray) -> np.ndarray:
    """
    Build a smooth, lead-free optical transmission color map from the fitted stained glass!
    Dark pewter lead cames are replaced by local glass color via blurred weight normalization
    so volumetric Tyndall shafts & floor light pools glow with pure luminous jewel hues (zero dark mud).
    """
    h, w, _ = pane_rgb.shape
    luma = pane_rgb[..., 0] * 0.299 + pane_rgb[..., 1] * 0.587 + pane_rgb[..., 2] * 0.114
    max_c = np.maximum(np.maximum(pane_rgb[..., 0], pane_rgb[..., 1]), pane_rgb[..., 2])
    min_c = np.minimum(np.minimum(pane_rgb[..., 0], pane_rgb[..., 1]), pane_rgb[..., 2])
    sat = (max_c - min_c) / np.maximum(max_c, 1e-4)

    # Weight glass pixels heavily, suppress black lead lines & empty space
    glass_w = (pane_alpha > 0.25).astype(np.float32) * np.clip((max_c - 0.14) / 0.22, 0.0, 1.0) * (0.45 + 0.55 * sat)

    # Lift saturation & luminance of pure transmitted glass color
    vivid = np.clip(luma[..., None] + (pane_rgb - luma[..., None]) * 1.48, 0.0, 1.0)
    # Normalize peak channel to ~0.95 so deep sapphire/ruby transmit strong visible rays!
    v_max = np.maximum(np.maximum(vivid[..., 0], vivid[..., 1]), vivid[..., 2])
    vivid = np.clip(vivid / np.maximum(v_max[..., None], 0.28) * 0.96, 0.0, 1.0)

    # Downsample to 1024x480 and iteratively fill lead lines & border halo by normalized Gaussian diffusion
    lw, lh = w // 2, h // 2
    num = np.zeros((lh, lw, 3), dtype=np.float32)
    for c in range(3):
        ch_im = Image.fromarray((np.clip(vivid[..., c] * glass_w, 0.0, 1.0) * 255.0).astype(np.uint8), "L")
        num[..., c] = np.asarray(ch_im.resize((lw, lh), Image.Resampling.BILINEAR), dtype=np.float32) / 255.0
    den_im = Image.fromarray((np.clip(glass_w, 0.0, 1.0) * 255.0).astype(np.uint8), "L")
    den = np.asarray(den_im.resize((lw, lh), Image.Resampling.BILINEAR), dtype=np.float32) / 255.0

    # Multi-scale normalized blur fills dark lead gaps tightly AND dilates bay color outward
    # so hardware textureLod() mipmaps NEVER bleed black into chromatic Tyndall shafts!
    out = np.ones((lh, lw, 3), dtype=np.float32)
    filled = np.zeros((lh, lw), dtype=np.float32)
    for radius in (3.0, 8.0, 18.0, 42.0):
        b_den = np.asarray(
            Image.fromarray((np.clip(den, 0.0, 1.0) * 255.0).astype(np.uint8), "L")
            .filter(ImageFilter.GaussianBlur(radius=radius)),
            dtype=np.float32,
        ) / 255.0
        b_num = np.zeros((lh, lw, 3), dtype=np.float32)
        for c in range(3):
            b_num[..., c] = np.asarray(
                Image.fromarray((np.clip(num[..., c], 0.0, 1.0) * 255.0).astype(np.uint8), "L")
                .filter(ImageFilter.GaussianBlur(radius=radius)),
                dtype=np.float32,
            ) / 255.0
        valid = (b_den > 0.015).astype(np.float32)
        est = np.clip(b_num / np.maximum(b_den[..., None], 1e-4), 0.0, 1.0)
        take = np.clip(valid * (1.0 - filled), 0.0, 1.0)
        out = out * (1.0 - take[..., None]) + est * take[..., None]
        filled = np.clip(filled + take, 0.0, 1.0)
        # Seed next scale with the crisp inner values so outer dilation preserves bay hue
        num = out * filled[..., None]
        den = filled

    # Fill any remaining lower rows by extending each column's nearest filled glass hue downward
    # so even coarse mipmap LODs NEVER bleed neutral white upward into lower window shafts!
    for y in range(1, lh):
        missing = filled[y] < 0.05
        if missing.any():
            out[y, missing] = out[y - 1, missing]
            filled[y, missing] = filled[y - 1, missing]
    for y in range(lh - 2, -1, -1):
        missing = filled[y] < 0.05
        if missing.any():
            out[y, missing] = out[y + 1, missing]
            filled[y, missing] = filled[y + 1, missing]

    return (np.clip(out, 0.0, 1.0) * 255.0).astype(np.uint8)


def punch_worn_breaches(alpha: np.ndarray, worn_mask: np.ndarray, intact_mask: np.ndarray,
                        worn_bays: list[tuple[int, int, int, int]],
                        intact_bays: list[tuple[int, int, int, int]]) -> np.ndarray:
    """
    For `journey_corridor_worn_01`, punch jagged shattered stained-glass holes strictly inside
    the middle two shattered windows (bays 1 and 2) by comparing each worn bay against its
    horizontally aligned intact counterpart — keeping outer bays 0 & 3 100% intact!
    """
    h, w = alpha.shape
    extra = np.zeros((h, w), dtype=np.float32)
    for bi in (1, 2):
        if bi >= len(worn_bays) or bi >= len(intact_bays):
            continue
        wx0, wy0, wx1, wy1 = worn_bays[bi]
        ix0, iy0, ix1, iy1 = intact_bays[bi]
        # Align centers horizontally so shift between worn_01 and 01 never creates false edge gaps
        dx = ((wx0 + wx1) // 2) - ((ix0 + ix1) // 2)
        shifted_intact = np.roll(intact_mask, dx, axis=1)
        bay_extra = np.clip(worn_mask[wy0:wy1, wx0:wx1].astype(np.float32) -
                            shifted_intact[wy0:wy1, wx0:wx1].astype(np.float32), 0.0, 255.0) / 255.0
        extra[wy0:wy1, wx0:wx1] = bay_extra

    breach_soft = np.asarray(
        Image.fromarray((extra * 255.0).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(radius=11.0)),
        dtype=np.float32,
    ) / 255.0
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    jagged = 0.5 + 0.5 * np.sin(xx * 0.13 + yy * 0.11) * np.cos(xx * 0.08 - yy * 0.14)
    hole = (breach_soft + jagged * 0.14) > 0.36
    out = alpha.copy()
    out[hole] = 0.0
    return out


def build_variant(tag: str, bay_keys: list[str], panels: dict[str, Image.Image],
                  intact_mask_ref: np.ndarray | None = None,
                  intact_bays_ref: list[tuple[int, int, int, int]] | None = None) -> tuple[Image.Image, Image.Image, Image.Image]:
    interior_path = ROOM_DIR / f"journey_corridor_{tag}_interior.png"
    mask_path = ROOM_DIR / f"journey_corridor_{tag}_window_mask.png"

    interior = Image.open(interior_path).convert("RGBA")
    mask_img = Image.open(mask_path).convert("L")
    w, h = interior.size
    mask_arr = np.asarray(mask_img, dtype=np.uint8)
    bays = find_window_bays(mask_arr)
    print(f"[{tag}] detected {len(bays)} Gothic window bays: {bays}")

    pane_rgb = np.zeros((h, w, 3), dtype=np.float32)
    pane_alpha = np.zeros((h, w), dtype=np.float32)

    # Dilate window mask slightly by 6px so glass seats cleanly under interior stone bevels (zero 1px sky gap!)
    mask_dilated = np.asarray(mask_img.filter(ImageFilter.MaxFilter(11)), dtype=np.float32) / 255.0

    for i, (x0, y0, x1, y1) in enumerate(bays):
        key = bay_keys[i % len(bay_keys)]
        src = panels[key]
        # Pad 8px around bay bbox so leaded glass extends cleanly behind stone window reveals
        px0 = max(0, x0 - 8)
        py0 = max(0, y0 - 8)
        px1 = min(w, x1 + 8)
        py1 = min(h, y1 + 8)
        fitted = src.resize((px1 - px0, py1 - py0), Image.Resampling.LANCZOS)
        f_arr = np.asarray(fitted, dtype=np.float32) / 255.0

        # Subtle top-to-bottom cathedral skylight gradient (slightly brighter toward the upper rose arch!)
        gy = np.linspace(1.06, 0.90, py1 - py0, dtype=np.float32)[:, None, None]
        f_arr = np.clip(f_arr * gy, 0.0, 1.0)

        local_mask = mask_dilated[py0:py1, px0:px1]
        pane_rgb[py0:py1, px0:px1] = np.where(local_mask[..., None] > 0.01, f_arr, pane_rgb[py0:py1, px0:px1])
        pane_alpha[py0:py1, px0:px1] = np.maximum(pane_alpha[py0:py1, px0:px1], local_mask)

    if tag == "worn_01" and intact_mask_ref is not None and intact_bays_ref is not None:
        pane_alpha = punch_worn_breaches(pane_alpha, mask_arr, intact_mask_ref, bays, intact_bays_ref)

    pane_rgba = np.zeros((h, w, 4), dtype=np.uint8)
    pane_rgba[..., :3] = (np.clip(pane_rgb, 0.0, 1.0) * 255.0).astype(np.uint8)
    pane_rgba[..., 3] = (np.clip(pane_alpha, 0.0, 1.0) * 255.0).astype(np.uint8)
    pane_im = Image.fromarray(pane_rgba, "RGBA")

    light_rgb = extract_pure_light_rgb(pane_rgb, pane_alpha)
    light_im = Image.fromarray(light_rgb, "RGB")

    pane_out = ROOM_DIR / f"stained_glass_pane_{tag}.png"
    light_out = ROOM_DIR / f"stained_glass_light_{tag}.png"
    pane_im.save(pane_out, optimize=True)
    light_im.save(light_out, optimize=True)
    print(f"  wrote {pane_out.name} ({pane_im.size}) & {light_out.name} ({light_im.size})")

    # Build quick sky-backlit preview composite under CorridorInterior for visual audit
    sky = Image.new("RGBA", (w, h), (138, 178, 218, 255))
    comp = Image.alpha_composite(sky, pane_im)
    comp = Image.alpha_composite(comp, interior)
    return pane_im, light_im, comp.convert("RGB")


def main() -> None:
    panels = prepare_palette_panels()
    intact_mask = np.asarray(Image.open(ROOM_DIR / "journey_corridor_01_window_mask.png").convert("L"), dtype=np.uint8)
    intact_bays = find_window_bays(intact_mask)

    configs = [
        ("01", ["ruby_gold", "cobalt_teal", "amber_rose", "emerald_cyan"]),
        ("02", ["ruby_gold", "cobalt_teal", "solar_amber", "violet_rose", "emerald_cyan", "amber_rose"]),
        ("worn_01", ["ruby_gold", "cobalt_teal", "violet_rose", "emerald_cyan"]),
    ]

    sheet = Image.new("RGB", (1920, 3 * 360 + 4 * 12), (14, 15, 22))
    for idx, (tag, keys) in enumerate(configs):
        _, light_im, comp = build_variant(
            tag, keys, panels,
            intact_mask if tag == "worn_01" else None,
            intact_bays if tag == "worn_01" else None,
        )
        # Left 1280px: corridor composite with fitted stained glass; Right 600px: chromatic light map!
        y0 = 12 + idx * (360 + 12)
        sheet.paste(comp.resize((1280, 360), Image.Resampling.LANCZOS), (12, y0))
        sheet.paste(light_im.resize((600, 360), Image.Resampling.LANCZOS), (1304, y0))

    audit_path = SCRATCH / "stained_glass_windows_fit_audit.jpg"
    sheet.save(audit_path, quality=92)
    print(f"Saved visual fit audit -> {audit_path}")


if __name__ == "__main__":
    main()
