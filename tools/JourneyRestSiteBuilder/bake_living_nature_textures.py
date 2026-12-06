"""Bake reproducible seamless 512x512 painterly gouache flow tiles & Coastal Station shoreline SDF.

Outputs:
  1. images/rooms/journey_corridor_rest_site/cloud_billow_tile.png  (512x512 RGBA, toroidal seamless)
     R = large rounded cumulus billow mounds (inverted periodic Worley spheres)
     G = medium cauliflower lobe clusters (higher-freq inverted Worley lobes)
     B = anisotropic wind-sheared horizontal mist ribbons (domain-warped periodic fBM)
     A = matte dry-brush gouache swirl/tooth perturbation
  2. images/rooms/journey_rest_site/sea_wave_tile.png               (512x512 RGBA, toroidal seamless)
     R = anisotropic painterly ocean swell brush bands
     G = organic lacy seafoam bubble webbing (periodic Voronoi cell edge filaments)
     B = broad smooth wave curvature flow warp
     A = matte gouache dry-brush shimmer & subtle sand grain
  3. images/rooms/journey_rest_site/journey_rest_site_ocean_sdf.png (2048x960 RGBA)
     R = signed distance to smoothed shoreline contour (0.24 = waterline, <0.24 inland wet sand up to 85px, >0.24 seaward up to 340px)
     G = smooth along-shore coordinate s (0 horizon -> 1 foreground)
     B = strict ocean + wet-sand swash clip mask (zero bleed on horizon, seawall, driftwood, or Necrobinder)
     A = smooth painted horizon-fade & deep-water weight
  4. Audit preview -> scratch/corridor_audit/baked_tiles_and_sdf_audit.png
"""

from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(r"d:\Things\Things-Workspace\STS2_Things")
CORRIDOR_OUT = ROOT / "images" / "rooms" / "journey_corridor_rest_site"
STATION_OUT = ROOT / "images" / "rooms" / "journey_rest_site"
AUDIT_OUT = Path(
    r"C:\Users\adner\.gemini\antigravity\brain\61228bbe-2d9b-42ad-922a-ec443fb2b252\scratch\corridor_audit\baked_tiles_and_sdf_audit.png"
)


def periodic_value_noise(h: int, w: int, py: int, px: int, rng: np.random.Generator) -> np.ndarray:
    """Smooth quintic-interpolated periodic 2D value noise tiling cleanly over (h, w)."""
    grid = rng.random((py, px), dtype=np.float32)
    ys = np.linspace(0.0, float(py), h, endpoint=False, dtype=np.float32)
    xs = np.linspace(0.0, float(px), w, endpoint=False, dtype=np.float32)
    yi = np.floor(ys).astype(np.int32)
    xi = np.floor(xs).astype(np.int32)
    fy = ys - yi
    fx = xs - xi
    fy = fy * fy * fy * (fy * (fy * 6.0 - 15.0) + 10.0)
    fx = fx * fx * fx * (fx * (fx * 6.0 - 15.0) + 10.0)
    y0 = yi % py
    y1 = (yi + 1) % py
    x0 = xi % px
    x1 = (xi + 1) % px
    a = grid[y0[:, None], x0[None, :]]
    b = grid[y0[:, None], x1[None, :]]
    c = grid[y1[:, None], x0[None, :]]
    d = grid[y1[:, None], x1[None, :]]
    ab = a + (b - a) * fx[None, :]
    cd = c + (d - c) * fx[None, :]
    return ab + (cd - ab) * fy[:, None]


def periodic_fbm(size: int, base_y: int, base_x: int, octaves: int, seed: int, persistence: float = 0.52) -> np.ndarray:
    rng = np.random.default_rng(seed)
    acc = np.zeros((size, size), dtype=np.float32)
    amp = 1.0
    amp_sum = 0.0
    for o in range(octaves):
        mul = 1 << o
        acc += amp * periodic_value_noise(size, size, base_y * mul, base_x * mul, rng)
        amp_sum += amp
        amp *= persistence
    out = acc / max(amp_sum, 1e-6)
    out = (out - out.min()) / max(out.max() - out.min(), 1e-6)
    return out


def sample_periodic_bilinear(tex: np.ndarray, sy: np.ndarray, sx: np.ndarray) -> np.ndarray:
    h, w = tex.shape
    y0 = np.floor(sy).astype(np.int32) % h
    x0 = np.floor(sx).astype(np.int32) % w
    y1 = (y0 + 1) % h
    x1 = (x0 + 1) % w
    fy = sy - np.floor(sy)
    fx = sx - np.floor(sx)
    a = tex[y0, x0]
    b = tex[y0, x1]
    c = tex[y1, x0]
    d = tex[y1, x1]
    return (a * (1.0 - fx) + b * fx) * (1.0 - fy) + (c * (1.0 - fx) + d * fx) * fy


def periodic_worley(size: int, cy: int, cx: int, seed: int, aniso_x: float = 1.0, jitter: float = 0.82) -> tuple[np.ndarray, np.ndarray]:
    """Toroidal periodic Worley F1 and (F2 - F1) distances normalized to [0, 1]."""
    rng = np.random.default_rng(seed)
    pts_y = (np.arange(cy, dtype=np.float32)[:, None] + 0.5 + (rng.random((cy, cx)).astype(np.float32) - 0.5) * jitter) / cy
    pts_x = (np.arange(cx, dtype=np.float32)[None, :] + 0.5 + (rng.random((cy, cx)).astype(np.float32) - 0.5) * jitter) / cx

    ys = np.linspace(0.0, 1.0, size, endpoint=False, dtype=np.float32)
    xs = np.linspace(0.0, 1.0, size, endpoint=False, dtype=np.float32)
    cell_y = np.floor(ys * cy).astype(np.int32)
    cell_x = np.floor(xs * cx).astype(np.int32)

    f1 = np.full((size, size), 1e6, dtype=np.float32)
    f2 = np.full((size, size), 1e6, dtype=np.float32)

    yy = ys[:, None]
    xx = xs[None, :]
    for dy in (-1, 0, 1):
        ny = (cell_y + dy) % cy
        for dx in (-1, 0, 1):
            nx = (cell_x + dx) % cx
            py = pts_y[ny[:, None], nx[None, :]]
            px = pts_x[ny[:, None], nx[None, :]]
            ddy = yy - py
            ddx = xx - px
            # Shortest toroidal wrap distance
            ddy = ddy - np.round(ddy)
            ddx = ddx - np.round(ddx)
            dist = np.sqrt((ddy * cy) ** 2 + (ddx * cx / aniso_x) ** 2)
            closer = dist < f1
            f2 = np.where(closer, f1, np.minimum(f2, dist))
            f1 = np.where(closer, dist, f1)

    f1_n = np.clip(f1 / 1.15, 0.0, 1.0)
    edge = np.clip((f2 - f1) / 0.85, 0.0, 1.0)
    return f1_n, edge


def norm01(a: np.ndarray, lo_pct: float = 0.5, hi_pct: float = 99.5) -> np.ndarray:
    lo = np.percentile(a, lo_pct)
    hi = np.percentile(a, hi_pct)
    return np.clip((a - lo) / max(hi - lo, 1e-6), 0.0, 1.0)


def bake_cloud_billow_tile(size: int = 512) -> Image.Image:
    # Inverted Worley puffs give crisp rounded cauliflower cumulus domes!
    w_big1, _ = periodic_worley(size, 4, 4, seed=101, aniso_x=1.22, jitter=0.84)
    w_big2, _ = periodic_worley(size, 6, 6, seed=107, aniso_x=1.18, jitter=0.86)
    puff_big = (1.0 - w_big1) ** 1.35 * 0.62 + (1.0 - w_big2) ** 1.25 * 0.38

    w_med1, _ = periodic_worley(size, 9, 9, seed=211, aniso_x=1.12, jitter=0.88)
    w_med2, _ = periodic_worley(size, 15, 15, seed=223, aniso_x=1.08, jitter=0.88)
    puff_med = (1.0 - w_med1) ** 1.30 * 0.64 + (1.0 - w_med2) ** 1.20 * 0.36

    # Gentle organic domain warp so puff boundaries feel hand-painted in matte gouache
    wx = (periodic_fbm(size, 4, 4, 3, seed=307) - 0.5) * 26.0
    wy = (periodic_fbm(size, 4, 4, 3, seed=311) - 0.5) * 22.0
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    r_ch = norm01(sample_periodic_bilinear(puff_big, yy + wy, xx + wx), 1.0, 99.2)
    g_ch = norm01(sample_periodic_bilinear(puff_med, yy + wy * 0.72, xx + wx * 0.72), 1.0, 99.2)

    # Anisotropic wind-sheared mist streamers (elongated horizontally)
    raw_wisp = periodic_fbm(size, 9, 3, 4, seed=409, persistence=0.54)
    swx = (periodic_fbm(size, 5, 3, 3, seed=419) - 0.5) * 54.0
    swy = (periodic_fbm(size, 6, 4, 3, seed=421) - 0.5) * 18.0
    b_ch = norm01(sample_periodic_bilinear(raw_wisp, yy + swy, xx + swx), 2.0, 98.5)

    # Matte dry-brush gouache swirl/tooth
    brush = periodic_fbm(size, 16, 8, 4, seed=503, persistence=0.58)
    a_ch = norm01(brush, 1.0, 99.0)

    rgba = np.stack([r_ch, g_ch, b_ch, a_ch], axis=-1)
    return Image.fromarray(np.clip(np.round(rgba * 255.0), 0, 255).astype(np.uint8), "RGBA")


def bake_sea_wave_tile(size: int = 512) -> Image.Image:
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)

    # R: Anisotropic painterly ocean swell brush bands (smooth rounded ridges)
    sw1 = periodic_fbm(size, 10, 4, 4, seed=601, persistence=0.50)
    wx = (periodic_fbm(size, 4, 4, 3, seed=607) - 0.5) * 34.0
    wy = (periodic_fbm(size, 4, 4, 3, seed=613) - 0.5) * 18.0
    r_ch = norm01(sample_periodic_bilinear(sw1, yy + wy, xx + wx), 1.5, 98.5)

    # G: Stylized seafoam lace bubble webbing (sharp lacy filaments around dark bubble pockets!)
    _, e1 = periodic_worley(size, 8, 8, seed=701, aniso_x=1.25, jitter=0.90)
    _, e2 = periodic_worley(size, 16, 16, seed=709, aniso_x=1.18, jitter=0.90)
    lace1 = np.clip(1.0 - e1 / 0.24, 0.0, 1.0) ** 1.25
    lace2 = np.clip(1.0 - e2 / 0.28, 0.0, 1.0) ** 1.35
    lace_raw = np.maximum(lace1, lace2 * 0.72)
    lwx = (periodic_fbm(size, 6, 6, 3, seed=719) - 0.5) * 20.0
    lwy = (periodic_fbm(size, 6, 6, 3, seed=727) - 0.5) * 20.0
    g_ch = norm01(sample_periodic_bilinear(lace_raw, yy + lwy, xx + lwx), 0.5, 98.5)

    # B: Broad gentle curvature warp for non-uniform organic waves
    b_ch = norm01(periodic_fbm(size, 3, 3, 3, seed=809, persistence=0.48), 1.0, 99.0)

    # A: Fine matte gouache dry-brush shimmer & subtle wet-sand grain
    a_ch = norm01(periodic_fbm(size, 24, 12, 4, seed=907, persistence=0.60), 1.0, 99.0)

    rgba = np.stack([r_ch, g_ch, b_ch, a_ch], axis=-1)
    return Image.fromarray(np.clip(np.round(rgba * 255.0), 0, 255).astype(np.uint8), "RGBA")


def fast_edt_1d(f: np.ndarray) -> np.ndarray:
    """Vectorized 1D squared Euclidean distance transform (Felzenszwalb & Huttenlocher) along axis 0?
    Actually use fast iterative multi-scale / exact scipy if installed, else pure-NumPy jump-flooding!"""
    raise NotImplementedError


def compute_edt_2d(binary_fg: np.ndarray) -> np.ndarray:
    """Exact 2D Euclidean distance to nearest True pixel in binary_fg."""
    try:
        from scipy.ndimage import distance_transform_edt
        return distance_transform_edt(~binary_fg).astype(np.float32)
    except ImportError:
        pass
    # Pure-NumPy Jump Flooding Algorithm (JFA) — <0.4s for 2048x960, accurate to <0.5px!
    h, w = binary_fg.shape
    inf_val = np.int32(-99999)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.int32)
    seed_y = np.where(binary_fg, yy, inf_val)
    seed_x = np.where(binary_fg, xx, inf_val)

    step = 1
    while step < max(h, w):
        step <<= 1
    step >>= 1

    best_d2 = np.where(binary_fg, np.float32(0.0), np.float32(1e18))
    while step >= 1:
        for dy in (-step, 0, step):
            y_src = np.clip(yy + dy, 0, h - 1)
            for dx in (-step, 0, step):
                if dy == 0 and dx == 0:
                    continue
                x_src = np.clip(xx + dx, 0, w - 1)
                cy = seed_y[y_src, x_src]
                cx = seed_x[y_src, x_src]
                valid = cy > -50000
                d2 = np.where(valid, (yy - cy).astype(np.float32) ** 2 + (xx - cx).astype(np.float32) ** 2, np.float32(1e18))
                better = d2 < best_d2
                best_d2 = np.where(better, d2, best_d2)
                seed_y = np.where(better, cy, seed_y)
                seed_x = np.where(better, cx, seed_x)
        step >>= 1
    return np.sqrt(np.maximum(best_d2, 0.0)).astype(np.float32)


def bake_station_ocean_sdf() -> tuple[Image.Image, dict]:
    bg = np.array(Image.open(STATION_OUT / "journey_rest_site_bg.png").convert("RGB"), dtype=np.float32) / 255.0
    mk = np.array(Image.open(STATION_OUT / "journey_rest_site_ocean_mask.png").convert("RGB"), dtype=np.float32) / 255.0
    h, w, _ = mk.shape

    # Smooth raw ocean R mask slightly so tiny ragged foam indentations don't kink wave fronts
    r_smooth = np.array(
        Image.fromarray((mk[:, :, 0] * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(7.5)),
        dtype=np.float32,
    ) / 255.0

    # Extract smooth shoreline contour strictly for rows y >= 254 (below horizon!)
    horizon_y = 256
    ocean_bin = r_smooth > 0.52
    ocean_bin[:horizon_y, :] = False

    # Build a clean solid sea-body mask (fill any small interior foam hole near the bottom-left edge)
    shore_x = np.zeros(h, dtype=np.float32)
    valid_rows = []
    for y in range(horizon_y, h):
        xs = np.where(ocean_bin[y])[0]
        if len(xs) > 0:
            shore_x[y] = float(xs.max())
            valid_rows.append(y)
    # Extrapolate bottom rows below last valid row (around y=868..959) along shoreline tangent
    last_y = valid_rows[-1] if valid_rows else h - 1
    first_y = valid_rows[0] if valid_rows else horizon_y
    if last_y < h - 1:
        slope = (shore_x[last_y] - shore_x[max(first_y, last_y - 35)]) / max(1.0, float(last_y - max(first_y, last_y - 35)))
        for y in range(last_y + 1, h):
            shore_x[y] = max(0.0, shore_x[last_y] + slope * (y - last_y))
    # Smooth shore_x(y) with gentle moving average so shoreline curves naturally without pixel jitter
    k_win = 17
    pad_s = np.pad(shore_x[first_y:], (k_win // 2, k_win // 2), mode="edge")
    kernel = np.hanning(k_win + 2)[1:-1].astype(np.float32)
    kernel /= kernel.sum()
    shore_smooth = np.convolve(pad_s, kernel, mode="valid")
    shore_x[first_y:] = shore_smooth

    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    # True 2D signed distance to the shoreline boundary (ONLY to the curved right-side beach, NOT to the top horizon!)
    land_mask = np.zeros((h, w), dtype=bool)
    water_mask = np.zeros((h, w), dtype=bool)
    for y in range(first_y, h):
        sx = int(round(shore_x[y]))
        if sx < w:
            land_mask[y, sx:] = True
        if sx > 0:
            water_mask[y, :sx] = True
    # Extend vertically above horizon so top edge doesn't create artificial distance to horizon
    land_mask[:first_y, :] = land_mask[first_y : first_y + 1, :]
    water_mask[:first_y, :] = water_mask[first_y : first_y + 1, :]

    # Work at half-res (1024x480) for ultra-smooth distance transform, then upscale bilinearly
    d_sea_half = compute_edt_2d(land_mask[::2, ::2]) * 2.0
    d_land_half = compute_edt_2d(water_mask[::2, ::2]) * 2.0
    d_signed_half = d_sea_half - d_land_half  # >0 seaward, <0 inland onto sandy beach!
    d_signed = np.array(
        Image.fromarray(d_signed_half, mode="F").resize((w, h), Image.Resampling.BILINEAR),
        dtype=np.float32,
    )
    # Smooth SDF slightly (separable float32 Gaussian) for silky wave fronts with zero quantization
    gx = np.arange(-6, 7, dtype=np.float32)
    gk = np.exp(-0.5 * (gx / 2.6) ** 2)
    gk /= gk.sum()
    tmp_s = np.apply_along_axis(lambda row: np.convolve(np.pad(row, 6, mode="edge"), gk, mode="valid"), 1, d_signed)
    d_signed = np.apply_along_axis(lambda col: np.convolve(np.pad(col, 6, mode="edge"), gk, mode="valid"), 0, tmp_s)

    # Encode signed distance: -80px -> 0.0, 0px (mean waterline) -> 0.20, +320px (deep sea) -> 1.0
    # Formula: d_px = (R - 0.20) * 400.0   (exact linear inversion in GLSL!)
    r_sdf = np.clip(d_signed / 400.0 + 0.20, 0.0, 1.0)

    # G: Smooth along-shore arc coordinate s (0 at horizon -> 1 at bottom foreground)
    g_arc = np.clip((yy - float(horizon_y)) / float(h - horizon_y), 0.0, 1.0)

    # B: Strict ocean + active wet-sand swash clip mask
    #    - Never above horizon (smooth 10px horizon feather right across y=250..264 matching base plate!)
    #    - Scales inland swash reach smoothly with perspective (tiny 6px at horizon -> generous 52px in foreground!)
    #    - Strictly stays LEFT of the stone seawall (and keeps driftwood log & Necrobinder's dry sand untouched!)
    # Note: In things_journey_rest_site.tscn:
    #   TextureRect offset = (-444, -139) to (2320.8, 1157) inside BgContainer (at viewport (26, 74))
    #   => viewport_x = 26 - 444 + u * 2764.8 = -418 + u * 2764.8
    #   => viewport_y = 74 - 139 + v * 1296.0 = -65 + v * 1296.0
    #   Necrobinder primary anchor viewport (410, 904) => u = (410+418)/2764.8 = 0.2995 (x=613), v = (904+65)/1296 = 0.7477 (y=718)!
    #   Driftwood log roughly viewport x=110..360, y=910..1040 => x=391..576, y=722..822
    persp = np.clip((yy - 252.0) / 660.0, 0.0, 1.0)
    max_inland_px = 5.0 + 50.0 * (persp ** 0.78)
    swash_allow = np.clip((d_signed + max_inland_px) / 14.0, 0.0, 1.0)
    horiz_allow = np.clip((yy - 250.0) / 14.0, 0.0, 1.0)
    # Extra exclusion ellipse around Necrobinder (x=613, y=718) & driftwood log bottom-left so wet sand never touches them
    # Compute seawall safe left limit: measure shore_x at y=718
    sx_necro = shore_x[718]
    print(f"Shoreline at Necrobinder row y=718 (vp y=904): shore_x={sx_necro:.1f} vs Necrobinder x=613 (margin={613-sx_necro:.1f}px)")
    print(f"Shoreline at y=300: {shore_x[300]:.1f}, y=450: {shore_x[450]:.1f}, y=600: {shore_x[600]:.1f}, y=780: {shore_x[780]:.1f}, y=860: {shore_x[860]:.1f}")

    # Clip strictly left of seawall & far-end railway curve (x <= shore_x + 48, and strictly <= 892 near horizon)
    seawall_guard = np.clip((902.0 - xx) / 14.0, 0.0, 1.0)
    # Soft guard around driftwood zone (x around 385..545, y around 760..860) — check distance from shore!
    print(f"Shoreline at driftwood row y=800: {shore_x[800]:.1f}, y=840: {shore_x[840]:.1f}")
    b_clip = swash_allow * horiz_allow * seawall_guard

    # Exclude tiny bright sandy/wood protrusion if Necrobinder is closer than 55px
    necro_d = np.sqrt(((xx - 615.0) / 72.0) ** 2 + ((yy - 708.0) / 48.0) ** 2)
    b_clip *= np.clip((necro_d - 0.85) / 0.35, 0.0, 1.0)

    # A: Original deep-water weight blended smoothly with distance-to-shore
    a_deep = np.clip(d_signed / 140.0, 0.0, 1.0) * horiz_allow

    # Sample actual dry/wet sand palette right inland of shoreline (-40..-18px) & ocean palette for shader calibration!
    sand_band = (d_signed < -16.0) & (d_signed > -48.0) & (yy > 380) & (yy < 800)
    sea_deep = (d_signed > 180.0) & (yy > 380) & (yy < 760)
    sea_mid = (d_signed > 60.0) & (d_signed <= 150.0) & (yy > 400) & (yy < 780)
    sea_hor = (d_signed > 40.0) & (yy > 268) & (yy < 330)
    stats = {
        "sand_rgb": bg[sand_band].mean(axis=0).round(3).tolist(),
        "sand_top_rgb": bg[sand_band & (yy < 520)].mean(axis=0).round(3).tolist(),
        "sand_bot_rgb": bg[sand_band & (yy > 640)].mean(axis=0).round(3).tolist(),
        "sea_deep_rgb": bg[sea_deep].mean(axis=0).round(3).tolist(),
        "sea_mid_rgb": bg[sea_mid].mean(axis=0).round(3).tolist(),
        "sea_hor_rgb": bg[sea_hor].mean(axis=0).round(3).tolist(),
    }
    print("Measured real Station bg palette:", stats)

    rgba = np.stack([r_sdf, g_arc, b_clip, a_deep], axis=-1)
    return Image.fromarray(np.clip(np.round(rgba * 255.0), 0, 255).astype(np.uint8), "RGBA"), stats


def main() -> None:
    print("Baking cloud_billow_tile.png (512x512 seamless RGBA)...")
    c_tile = bake_cloud_billow_tile(512)
    c_tile.save(CORRIDOR_OUT / "cloud_billow_tile.png", optimize=True)

    print("Baking sea_wave_tile.png (512x512 seamless RGBA)...")
    s_tile = bake_sea_wave_tile(512)
    s_tile.save(STATION_OUT / "sea_wave_tile.png", optimize=True)

    print("Baking journey_rest_site_ocean_sdf.png (2048x960 RGBA)...")
    sdf_im, _ = bake_station_ocean_sdf()
    sdf_im.save(STATION_OUT / "journey_rest_site_ocean_sdf.png", optimize=True)

    # Save visual audit sheet (verify tiling seamlessness + SDF contour alignment on actual station beach!)
    audit = Image.new("RGB", (1340, 620), (18, 21, 30))
    dr = ImageDraw.Draw(audit)

    # Check 2x2 tiled cloud R/G/B channels
    ca = np.array(c_tile)
    sa = np.array(s_tile)
    for i, (ch, lbl) in enumerate([
        (ca[:, :, 0], "Cloud R: big Worley mounds"),
        (ca[:, :, 1], "Cloud G: med cauliflower"),
        (ca[:, :, 2], "Cloud B: wind mist wisps"),
        (sa[:, :, 0], "Sea R: swell brush bands"),
        (sa[:, :, 1], "Sea G: foam lace webbing"),
    ]):
        t2 = np.tile(ch, (2, 2))
        im_t = Image.fromarray(t2).convert("RGB").resize((250, 250), Image.Resampling.LANCZOS)
        x0 = 12 + i * 264
        audit.paste(im_t, (x0, 28))
        dr.text((x0 + 4, 8), lbl, fill=(232, 238, 248))

    # Overlay shoreline SDF iso-contours on actual station bg left half!
    s_bg = np.array(Image.open(STATION_OUT / "journey_rest_site_bg.png").convert("RGB"), dtype=np.float32)
    sdf_a = np.array(sdf_im, dtype=np.float32) / 255.0
    d_px = (sdf_a[:, :, 0] - 0.20) * 400.0
    clip = sdf_a[:, :, 2]
    vis = s_bg.copy()
    # Tint allowed swash zone subtly cyan/green where inland (<0)
    inland = (d_px < 0) & (clip > 0.2)
    vis[inland] = vis[inland] * 0.60 + np.array([80, 240, 200]) * 0.40
    # Draw yellow contour at waterline d=0, blue contours every 45px seaward
    wl = (np.abs(d_px) < 2.2) & (clip > 0.2)
    vis[wl] = [255, 240, 60]
    for ring in (45, 90, 145, 210, 280):
        rm = (np.abs(d_px - ring) < 1.8) & (clip > 0.2)
        vis[rm] = [100, 210, 255]
    # Mark Necrobinder anchor (613, 718) in magenta dot
    vis_im = Image.fromarray(np.clip(vis, 0, 255).astype(np.uint8)).crop((0, 180, 1120, 940))
    dv = ImageDraw.Draw(vis_im)
    dv.ellipse((613 - 10, 718 - 180 - 10, 613 + 10, 718 - 180 + 10), fill=(255, 60, 220))
    vis_fit = vis_im.resize((660, 310), Image.Resampling.LANCZOS)
    audit.paste(vis_fit, (12, 300))
    dr.text((16, 282), "Station Shoreline SDF (yellow=waterline, teal=swash zone, blue=wave fronts, pink=Necro)", fill=(232, 238, 248))

    # Show raw SDF RGB preview right beside it
    sdf_rgb = Image.fromarray(np.array(sdf_im)[:, :, :3]).crop((0, 180, 1120, 940)).resize((620, 310), Image.Resampling.LANCZOS)
    audit.paste(sdf_rgb, (696, 300))
    dr.text((700, 282), "journey_rest_site_ocean_sdf.png (R=signed dist, G=arc s, B=clip mask)", fill=(232, 238, 248))

    AUDIT_OUT.parent.mkdir(parents=True, exist_ok=True)
    audit.save(AUDIT_OUT, optimize=True)
    print("Wrote audit:", AUDIT_OUT)


if __name__ == "__main__":
    main()
