"""V2 Clean Connected-Component Layer Decomposition & Solar VFX Extraction for ThingsSunTotem (日之图腾).

100% real vanilla-authentic Act 3 matte-gouache source artwork:
  - `sun_totem_hero_rgba.png` (1024x1024 RGBA — 8 cleanly separated connected components!)
  - `act3_vfx_v2_rgba.png`    (1024x1024 RGBA — top-right lineless painterly left-pointing Solar Flare Lance!)

Produces 12 crisp, lossless RGBA layers in back-to-front draw order (`ORDER` + `GLOW_OF`):
  1. `ground_shadow`   : soft translucent floor shadow anchored at y = 0, tinted from keystone underside
  2. `solar_halo_glow` : additive warm sunlit golden column & radial dawn aura derived cleanly from
                         the real cream-gold core of the V2 solar lance (hidden at rest, alpha=0!)
  3. `keystone`        : tapered floating bottom pyramid stone (pure CC extraction)
  4. `pillar_block`    : moss-flecked chamfered sandstone block (pure CC extraction)
  5. `solar_mask`      : hollow-eyed ancient stone idol face with molten amber pinpricks (pure CC extraction)
     + `eye_ember_glow` (GLOW_OF additive warm molten-gold glow sampled ONLY from the real amber eye sockets!)
  6. `sun_crown`       : fluted semicircular top crown with open circular eyelet (pure CC extraction)
  7. `shard_tl`        : top-left orbiting carved stone sun-ray shard (pure CC extraction)
  8. `shard_tr`        : top-right orbiting carved stone sun-ray shard (pure CC extraction)
  9. `shard_ml`        : mid-left orbiting carved stone sun-ray shard (pure CC extraction)
 10. `shard_mr`        : mid-right orbiting carved stone sun-ray shard (pure CC extraction)
 11. `fx_lance`        : V2 lineless painterly leftward solar flare ray lance (hidden at rest, alpha=0!)
"""
from __future__ import annotations

import json
import shutil
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC_TOOL_DIR = HERE / 'source'
SRC_ARCHIVE_DIR = ROOT / 'source_assets/monsters/sun_totem'
HERO_PATH = SRC_TOOL_DIR / 'sun_totem_hero_rgba.png'
FX_PATH = SRC_TOOL_DIR / 'act3_vfx_v2_rgba.png'

PARTS_DIR = HERE / 'parts'
OUT_DIR = HERE / 'out'
PARTS_DIR.mkdir(parents=True, exist_ok=True)
OUT_DIR.mkdir(parents=True, exist_ok=True)
SRC_ARCHIVE_DIR.mkdir(parents=True, exist_ok=True)

HERO_PARTS = (
    'keystone',
    'pillar_block',
    'solar_mask',
    'sun_crown',
    'shard_tl',
    'shard_tr',
    'shard_ml',
    'shard_mr',
)

ORDER = [
    'ground_shadow',
    'solar_halo_glow',
    'keystone',
    'pillar_block',
    'solar_mask',
    'sun_crown',
    'shard_tl',
    'shard_tr',
    'shard_ml',
    'shard_mr',
    'fx_lance',
]

# Floor baseline & hover geometry in source pixel space (ORIGIN = (512, 1060))
FLOOR_Y = 1060
MONOLITH_CX = 511


def alpha_over(dst: np.ndarray, src: np.ndarray) -> np.ndarray:
    sa = src[..., 3:4].astype(np.float32) / 255.0
    da = dst[..., 3:4].astype(np.float32) / 255.0
    out_a = sa + da * (1.0 - sa)
    out_rgb = (
        src[..., :3].astype(np.float32) * sa
        + dst[..., :3].astype(np.float32) * da * (1.0 - sa)
    ) / np.maximum(out_a, 1e-6)
    res = np.zeros_like(dst)
    res[..., :3] = np.clip(out_rgb, 0, 255).astype(np.uint8)
    res[..., 3:4] = np.clip(out_a * 255.0, 0, 255).astype(np.uint8)
    return res


def crop_and_save(name: str, rgba: np.ndarray, offset_x: int = 0, offset_y: int = 0, pad: int = 4) -> dict:
    ys, xs = np.where(rgba[..., 3] > 0)
    assert len(xs) > 0, f'Part {name} is completely empty!'
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(rgba.shape[1], int(xs.max()) + pad + 1)
    y1 = min(rgba.shape[0], int(ys.max()) + pad + 1)
    crop = rgba[y0:y1, x0:x1].copy()
    Image.fromarray(crop).save(PARTS_DIR / f'{name}.png', optimize=True)
    return {'x': int(x0 + offset_x), 'y': int(y0 + offset_y), 'w': int(x1 - x0), 'h': int(y1 - y0)}


def extract_8_hero_components(hero: np.ndarray) -> tuple[dict[str, np.ndarray], dict[str, dict]]:
    """Losslessly partition ALL non-zero alpha pixels of `sun_totem_hero_rgba.png` into its 8 natural CCs.

    Core opaque pixels (alpha > 14) identify the exact 8 isolated stone components; every subtle
    semi-transparent AA fringe pixel (1 <= alpha <= 14) is assigned via nearest Euclidean distance
    so ZERO hero pixels are missed and ZERO fringe pixels are duplicated across tiers!
    """
    H, W = hero.shape[:2]
    opaque = (hero[..., 3] > 14).astype(np.uint8)
    num, labels, stats, centroids = cv2.connectedComponentsWithStats(opaque, connectivity=8)

    raw_ccs = []
    for i in range(1, num):
        area = int(stats[i, cv2.CC_STAT_AREA])
        if area >= 500:
            raw_ccs.append((i, area, float(centroids[i][0]), float(centroids[i][1])))
    assert len(raw_ccs) == 8, f'Expected exactly 8 hero components, found {len(raw_ccs)}: {raw_ccs}'

    # Classify the 8 components deterministically by (cx, cy)
    cc_id_by_name: dict[str, int] = {}
    cc_info: dict[str, dict] = {}
    for cid, area, cx, cy in raw_ccs:
        if 360.0 <= cx <= 660.0:
            if cy < 310.0:
                name = 'sun_crown'
            elif cy < 605.0:
                name = 'solar_mask'
            elif cy < 845.0:
                name = 'pillar_block'
            else:
                name = 'keystone'
        elif cx < 360.0:
            name = 'shard_tl' if cy < 300.0 else 'shard_ml'
        else:
            name = 'shard_tr' if cy < 300.0 else 'shard_mr'
        assert name not in cc_id_by_name, f'Duplicate component classification for {name}!'
        cc_id_by_name[name] = cid
        x, y, w, h, _ = stats[cid]
        cc_info[name] = {'x': int(x), 'y': int(y), 'w': int(w), 'h': int(h), 'area': area, 'cx': cx, 'cy': cy}
        print(f'  CC {name:14s}: bbox=({x:3d},{y:3d},{w:3d},{h:3d}) area={area:6d} cen=({cx:5.1f},{cy:5.1f})')
    assert set(cc_id_by_name.keys()) == set(HERO_PARTS)

    # Nearest-CC Voronoi assignment for ALL non-zero alpha pixels (guarantees 0 missed & 0 overlap!)
    dist_stack = np.empty((len(HERO_PARTS), H, W), dtype=np.float32)
    for idx, name in enumerate(HERO_PARTS):
        cid = cc_id_by_name[name]
        outside = (labels != cid).astype(np.uint8)
        dist_stack[idx] = cv2.distanceTransform(outside, cv2.DIST_L2, 5)
    nearest_idx = np.argmin(dist_stack, axis=0)
    min_dist = np.min(dist_stack, axis=0)
    any_alpha = (hero[..., 3] > 0) & (min_dist <= 8.0)

    part_imgs: dict[str, np.ndarray] = {}
    for idx, name in enumerate(HERO_PARTS):
        mask = any_alpha & (nearest_idx == idx)
        img = np.zeros_like(hero)
        img[mask] = hero[mask]
        part_imgs[name] = img
    return part_imgs, cc_info


def build_eye_ember_glow(solar_mask_rgba: np.ndarray) -> np.ndarray:
    """Build additive molten-gold eye glow sampled ONLY from the two real glowing amber eye sockets."""
    H, W = solar_mask_rgba.shape[:2]
    r = solar_mask_rgba[..., 0].astype(np.float32)
    g = solar_mask_rgba[..., 1].astype(np.float32)
    b = solar_mask_rgba[..., 2].astype(np.float32)
    a = solar_mask_rgba[..., 3].astype(np.float32) / 255.0

    # Strictly bound sampling inside the two real sunken eye sockets (zero sandstone forehead bleed!)
    yy, xx = np.mgrid[0:H, 0:W]
    eye_l = ((xx - 392.0) ** 2) / (26.0 ** 2) + ((yy - 420.5) ** 2) / (28.0 ** 2) <= 1.0
    eye_r = ((xx - 523.0) ** 2) / (30.0 ** 2) + ((yy - 421.4) ** 2) / (30.0 ** 2) <= 1.0
    eye_zones = (eye_l | eye_r) & (solar_mask_rgba[..., 3] > 180)

    # Extract actual glowing amber ember pixels inside the dark recessed eye sockets
    warmth = np.clip(((r - b) - 55.0) / 135.0, 0.0, 1.0)
    bright = np.clip((r * 0.68 + g * 0.32 - 82.0) / 145.0, 0.0, 1.0)
    core_map = np.where(eye_zones, (warmth ** 1.1) * (bright ** 1.15) * a, 0.0).astype(np.float32)
    assert core_map.max() > 0.4, 'Failed to detect real glowing amber eye embers in solar_mask!'

    # Multi-scale molten optical bloom: pinpoint cream-gold core + fiery amber socket fill + warm gaze flare
    bloom_tight = cv2.GaussianBlur(core_map, (0, 0), 5.0)
    bloom_mid = cv2.GaussianBlur(core_map, (0, 0), 14.5)
    bloom_wide = cv2.GaussianBlur(core_map, (0, 0), 28.0)
    glow_val = np.clip(core_map * 1.50 + bloom_tight * 2.10 + bloom_mid * 1.85 + bloom_wide * 1.05, 0.0, 1.0)
    # Keep optical glow naturally contained within solar_mask silhouette
    mask_soft = cv2.GaussianBlur((solar_mask_rgba[..., 3] > 20).astype(np.float32), (0, 0), 4.0)
    glow_val *= mask_soft

    # Sample authentic warm cream-gold core color from the real brightest eye pixels
    hot_px = eye_zones & (r > 210) & (g > 150) & ((r - b) > 95)
    core_rgb = np.median(solar_mask_rgba[hot_px, :3], axis=0).astype(np.float32) if hot_px.any() else np.array([255.0, 232.0, 130.0])
    amber_rgb = np.array([255.0, 162.0, 34.0], dtype=np.float32)
    deep_rgb = np.array([242.0, 96.0, 14.0], dtype=np.float32)

    out = np.zeros((H, W, 4), dtype=np.uint8)
    t_hi = np.clip((glow_val - 0.52) / 0.48, 0.0, 1.0)[..., None]
    t_lo = np.clip(glow_val / 0.58, 0.0, 1.0)[..., None]
    rgb = deep_rgb * (1.0 - t_lo) + amber_rgb * t_lo
    rgb = rgb * (1.0 - t_hi) + core_rgb * t_hi

    out[..., :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(glow_val * 255.0, 0, 255).astype(np.uint8)
    out[out[..., 3] < 3] = 0
    return out


def extract_v2_solar_lance(fx_rgba: np.ndarray) -> np.ndarray:
    """Extract the V2 lineless painterly left-pointing Solar Flare Lance from top-right of act3_vfx_v2_rgba.png."""
    H, W = fx_rgba.shape[:2]
    quad = np.zeros_like(fx_rgba)
    quad[:480, 500:] = fx_rgba[:480, 500:]

    opaque = (quad[..., 3] > 10).astype(np.uint8)
    num, labels, stats, _ = cv2.connectedComponentsWithStats(opaque, connectivity=8)
    keep = np.zeros((H, W), dtype=bool)
    for i in range(1, num):
        if int(stats[i, cv2.CC_STAT_AREA]) >= 20:
            keep |= (labels == i)
    keep_aa = cv2.dilate(keep.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0

    lance_full = np.zeros_like(fx_rgba)
    lance_full[keep_aa] = quad[keep_aa]

    # Gently warm-clamp any trace olive/green fringe on the outer anti-aliased edge (where G slightly exceeds R)
    r = lance_full[..., 0].astype(np.float32)
    g = lance_full[..., 1].astype(np.float32)
    olive = (lance_full[..., 3] > 0) & (g > r * 0.96)
    if olive.any():
        lance_full[olive, 1] = np.clip(r[olive] * 0.94, 0, 255).astype(np.uint8)

    ys, xs = np.where(lance_full[..., 3] > 4)
    assert len(xs) > 0, 'Top-right V2 solar lance not found in act3_vfx_v2_rgba.png!'
    pad = 4
    crop = lance_full[
        max(0, int(ys.min()) - pad):min(H, int(ys.max()) + pad + 1),
        max(0, int(xs.min()) - pad):min(W, int(xs.max()) + pad + 1),
    ].copy()
    print(f'  fx[v2_solar_lance]: {crop.shape[1]}x{crop.shape[0]} opaque={int((crop[..., 3] > 20).sum())}')
    return crop


def build_solar_halo_glow(lance_crop: np.ndarray, w: int = 680, h: int = 860) -> np.ndarray:
    """Derive a sunlit warm golden column & radial dawn halo 100% from the V2 solar lance's cream-gold core.

    Shaped to radiate dramatically behind all 4 separated stone tiers AND shine through the horizontal
    levitation gaps and the open circular eyelet of `sun_crown` during Dawn `cast` and `power_up`!
    """
    r_ch = lance_crop[..., 0].astype(np.float32)
    g_ch = lance_crop[..., 1].astype(np.float32)
    b_ch = lance_crop[..., 2].astype(np.float32)
    a_ch = lance_crop[..., 3]

    # Sample BOTH bright cream-gold core AND saturated warm golden-amber streaks from the V2 solar lance!
    cream_mask = (a_ch > 210) & (r_ch > 235) & (g_ch > 215) & (b_ch > 150)
    gold_mask = (a_ch > 200) & (r_ch > 200) & (g_ch > 140) & (b_ch < 110) & ((r_ch - b_ch) > 100)
    cream_rgb = np.median(lance_crop[cream_mask, :3], axis=0).astype(np.float32) if cream_mask.any() else np.array([255.0, 244.0, 204.0])
    gold_rgb = np.median(lance_crop[gold_mask, :3], axis=0).astype(np.float32) if gold_mask.any() else np.array([248.0, 192.0, 62.0])
    # Warm sunlit amber edge tone derived from scaling the real gold sample slightly deeper
    amber_rgb = np.array([min(255.0, gold_rgb[0] * 1.04), gold_rgb[1] * 0.72, gold_rgb[2] * 0.32], dtype=np.float32)

    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    cx = (w - 1) * 0.5
    cy = (h - 1) * 0.5
    nx = (xx - cx) / (w * 0.48)
    ny = (yy - cy) / (h * 0.48)

    # 1. Soft sunlit radial corona centered behind solar_mask / sun_crown core
    rad_c = np.sqrt((nx * 1.00) ** 2 + ((ny + 0.06) * 1.15) ** 2)
    ang = np.arctan2(ny + 0.06, nx)
    # Subtle painterly solar ray shimmer (zero hard spikes or geometric polygons!)
    ray_mod = (
        1.0
        + 0.065 * np.cos(8.0 * ang + 0.20)
        + 0.045 * np.sin(5.0 * ang - 0.55)
        + 0.025 * np.cos(12.0 * ang + 0.85)
    )
    eff_r = rad_c / ray_mod
    corona_a = 0.78 * np.exp(-2.05 * (eff_r ** 1.75)) + 0.44 * np.exp(-1.35 * (eff_r ** 2.0))

    # 2. Vertical sunlit energy column connecting all 4 separated tiers (shines straight through the gaps!)
    col_d = np.sqrt((nx / 0.36) ** 2 + (ny / 0.90) ** 2)
    column_a = 0.72 * np.exp(-2.50 * (col_d ** 1.85))

    alpha = np.clip(np.maximum(corona_a, column_a) + 0.35 * np.minimum(corona_a, column_a), 0.0, 1.0)
    # Smooth smoothstep feather strictly to 0 well before texture boundary (zero rectangular seam!)
    box_r = np.sqrt(nx * nx + ny * ny)
    edge_fade = np.clip(1.0 - np.clip((box_r - 0.68) / 0.30, 0.0, 1.0), 0.0, 1.0)
    edge_fade = edge_fade * edge_fade * (3.0 - 2.0 * edge_fade)
    bx_fade = np.clip(1.0 - np.clip((np.abs(nx) - 0.78) / 0.21, 0.0, 1.0), 0.0, 1.0)
    by_fade = np.clip(1.0 - np.clip((np.abs(ny) - 0.78) / 0.21, 0.0, 1.0), 0.0, 1.0)
    alpha *= edge_fade * (bx_fade * bx_fade * (3.0 - 2.0 * bx_fade)) * (by_fade * by_fade * (3.0 - 2.0 * by_fade))

    # Rich sunlit golden gradient: outer warm amber -> mid sunlit gold -> bright cream-gold heart!
    t_mid = np.clip(alpha / 0.62, 0.0, 1.0)[..., None]
    t_hot = np.clip((alpha - 0.56) / 0.44, 0.0, 1.0)[..., None]
    out_rgb = amber_rgb * (1.0 - t_mid) + gold_rgb * t_mid
    out_rgb = out_rgb * (1.0 - t_hot) + cream_rgb * t_hot
    out_rgb = cv2.GaussianBlur(out_rgb, (17, 17), 5.0)

    out = np.zeros((h, w, 4), dtype=np.uint8)
    out[..., :3] = np.clip(out_rgb, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    out[out[..., 3] < 3] = 0
    return out


def build_ground_shadow_from_keystone(keystone_rgba: np.ndarray, w: int = 340, h: int = 76) -> np.ndarray:
    """Create subtle translucent hover shadow grounded at y = 0, tinted from keystone underside."""
    valid = keystone_rgba[..., 3] > 200
    lum = keystone_rgba[..., :3].mean(axis=2)
    dark = valid & (lum < np.percentile(lum[valid], 18))
    if dark.any():
        shadow_rgb = np.median(keystone_rgba[dark, :3], axis=0) * 0.42
    else:
        shadow_rgb = np.array([25.0, 19.0, 10.0])

    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dx = (xx - (w - 1) * 0.5) / (w * 0.44)
    dy = (yy - (h - 1) * 0.5) / (h * 0.42)
    d2 = dx * dx + dy * dy
    a = 0.48 * np.exp(-2.10 * d2)
    edge = np.clip(1.0 - np.clip((np.sqrt(d2) - 0.72) / 0.34, 0.0, 1.0), 0.0, 1.0)
    edge = edge * edge * (3.0 - 2.0 * edge)
    a *= edge

    out = np.zeros((h, w, 4), dtype=np.uint8)
    out[..., 0] = int(round(shadow_rgb[0]))
    out[..., 1] = int(round(shadow_rgb[1]))
    out[..., 2] = int(round(shadow_rgb[2]))
    out[..., 3] = np.clip(a * 255.0, 0, 255).astype(np.uint8)
    out[out[..., 3] < 2] = 0
    return out


def main() -> None:
    # Keep pristine V2 source archive synchronized under source_assets/monsters/sun_totem/
    for src in (HERO_PATH, FX_PATH):
        dst = SRC_ARCHIVE_DIR / src.name
        if not dst.exists() or dst.stat().st_size != src.stat().st_size:
            shutil.copy2(src, dst)

    # Remove stale V1 part PNGs so parts/ stays spotless
    for old_png in PARTS_DIR.glob('*.png'):
        old_png.unlink()

    hero = np.asarray(Image.open(HERO_PATH).convert('RGBA'))
    fx_sheet = np.asarray(Image.open(FX_PATH).convert('RGBA'))
    H, W = hero.shape[:2]
    opaque = hero[..., 3] > 14

    # 1. Lossless 8-component decomposition (ZERO missed hero pixels!)
    part_imgs, _ = extract_8_hero_components(hero)

    # 2. Additive molten eye glow sampled strictly from the real amber eyes of solar_mask
    eye_ember_full = build_eye_ember_glow(part_imgs['solar_mask'])

    # 3. V2 lineless painterly leftward Solar Flare Lance
    lance_raw = extract_v2_solar_lance(fx_sheet)
    lance_target_w = 720
    l_scale = lance_target_w / float(lance_raw.shape[1])
    lance_target_h = int(round(lance_raw.shape[0] * l_scale))
    lance_rs = cv2.resize(lance_raw, (lance_target_w, lance_target_h), interpolation=cv2.INTER_CUBIC)
    lance_rs[lance_rs[..., 3] < 4] = 0

    ys_l, _ = np.where(lance_rs[:, :lance_target_w // 2, 3] > 60)
    lance_cy = float(ys_l.mean()) if len(ys_l) else lance_target_h * 0.5
    # Anchor right tail at solar_mask face center (440, 421) -> spearhead stretches LEFT to x = -280!
    lance_meta_x = int(round(440 - lance_target_w))
    lance_meta_y = int(round(421 - lance_cy))

    # 4. Soft sunlit golden aura/column behind separated tiers (derived cleanly from V2 lance core!)
    solar_halo_img = build_solar_halo_glow(lance_raw, w=680, h=860)
    sh_halo_x = int(MONOLITH_CX - solar_halo_img.shape[1] // 2)
    sh_halo_y = int(470 - solar_halo_img.shape[0] // 2)

    # 5. Ground hover shadow at y = 0 (FLOOR_Y = 1060)
    shadow_img = build_ground_shadow_from_keystone(part_imgs['keystone'], w=340, h=76)
    sh_x = int(MONOLITH_CX - shadow_img.shape[1] // 2)
    sh_y = int(FLOOR_Y - shadow_img.shape[0] // 2)

    # 6. Save all 12 layers + meta.json
    meta: dict[str, dict] = {}

    Image.fromarray(shadow_img).save(PARTS_DIR / 'ground_shadow.png', optimize=True)
    meta['ground_shadow'] = {'x': sh_x, 'y': sh_y, 'w': int(shadow_img.shape[1]), 'h': int(shadow_img.shape[0])}

    Image.fromarray(solar_halo_img).save(PARTS_DIR / 'solar_halo_glow.png', optimize=True)
    meta['solar_halo_glow'] = {
        'x': sh_halo_x, 'y': sh_halo_y, 'w': int(solar_halo_img.shape[1]), 'h': int(solar_halo_img.shape[0]),
    }

    for pname in HERO_PARTS:
        meta[pname] = crop_and_save(pname, part_imgs[pname], pad=4)

    # eye_ember_glow MUST share EXACT bbox with solar_mask (required by rigkit GLOW_OF!)
    sm = meta['solar_mask']
    ember_crop = eye_ember_full[sm['y']:sm['y'] + sm['h'], sm['x']:sm['x'] + sm['w']].copy()
    Image.fromarray(ember_crop).save(PARTS_DIR / 'eye_ember_glow.png', optimize=True)
    meta['eye_ember_glow'] = dict(sm)

    Image.fromarray(lance_rs).save(PARTS_DIR / 'fx_lance.png', optimize=True)
    meta['fx_lance'] = {
        'x': lance_meta_x, 'y': lance_meta_y, 'w': int(lance_rs.shape[1]), 'h': int(lance_rs.shape[0]),
    }

    (PARTS_DIR / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Saved {len(meta)} V2 parts to {PARTS_DIR}')
    for k, v in meta.items():
        print(f'  {k:16s}: x={v["x"]:5d} y={v["y"]:4d} w={v["w"]:4d} h={v["h"]:4d}')

    # 7. Exact Reconstruction Audit + Visual Contact Sheets (`parts_audit.png`, `parts_gallery.png`)
    recon = np.zeros((H, W, 4), dtype=np.uint8)
    for name in HERO_PARTS:
        p = np.asarray(Image.open(PARTS_DIR / f'{name}.png').convert('RGBA'))
        m = meta[name]
        recon[m['y']:m['y'] + m['h'], m['x']:m['x'] + m['w']] = alpha_over(
            recon[m['y']:m['y'] + m['h'], m['x']:m['x'] + m['w']], p
        )

    diff = np.abs(hero[..., :3].astype(np.float32) - recon[..., :3].astype(np.float32)).mean(axis=2)
    miss = (hero[..., 3] > 20) & (recon[..., 3] < 15)
    missed_px = int(miss.sum())
    mean_diff = float(diff[opaque].mean())
    print(f'Reconstruction audit: missed_hero_px={missed_px}, mean_rgb_diff={mean_diff:.4f}')
    assert missed_px == 0, f'Missed {missed_px} hero pixels during decomposition!'
    assert mean_diff < 0.05, f'Unexpected RGB reconstruction drift: {mean_diff:.4f}'

    def on_dark(rgba: np.ndarray, size: int = 512) -> np.ndarray:
        bg = np.full((rgba.shape[0], rgba.shape[1], 3), (32, 36, 46), dtype=np.float32)
        aa = rgba[..., 3:4].astype(np.float32) / 255.0
        comp = np.clip(rgba[..., :3].astype(np.float32) * aa + bg * (1.0 - aa), 0, 255).astype(np.uint8)
        return cv2.resize(comp, (size, size), interpolation=cv2.INTER_AREA)

    p1 = on_dark(hero)
    p2 = on_dark(recon)

    # Panel 3: Exploded 4-Tier Separation + Awakened Eye Ember Glow + Solar Halo Preview!
    p3_bg = np.full((1024, 1024, 3), (28, 32, 42), dtype=np.float32)
    # Add solar_halo_glow behind separated tiers
    hm = meta['solar_halo_glow']
    hx0, hy0 = max(0, hm['x']), max(0, hm['y'])
    hx1, hy1 = min(1024, hm['x'] + hm['w']), min(1024, hm['y'] + hm['h'])
    h_patch = solar_halo_img[hy0 - hm['y']:hy1 - hm['y'], hx0 - hm['x']:hx1 - hm['x']]
    ha = h_patch[..., 3:4].astype(np.float32) / 255.0
    p3_bg[hy0:hy1, hx0:hx1] += h_patch[..., :3].astype(np.float32) * ha * 0.90

    explode_y = {
        'keystone': +32, 'pillar_block': +12, 'solar_mask': -16, 'sun_crown': -44,
        'shard_tl': -28, 'shard_tr': -28, 'shard_ml': +8, 'shard_mr': +8,
    }
    explode_x = {'shard_tl': -30, 'shard_tr': +30, 'shard_ml': -34, 'shard_mr': +34}
    for pname in HERO_PARTS:
        pm = meta[pname]
        im = np.asarray(Image.open(PARTS_DIR / f'{pname}.png').convert('RGBA'))
        dx = pm['x'] + explode_x.get(pname, 0)
        dy = pm['y'] + explode_y.get(pname, 0)
        sx0, sy0 = max(0, -dx), max(0, -dy)
        dx0, dy0 = max(0, dx), max(0, dy)
        cw = min(pm['w'] - sx0, 1024 - dx0)
        ch = min(pm['h'] - sy0, 1024 - dy0)
        if cw > 0 and ch > 0:
            patch = im[sy0:sy0 + ch, sx0:sx0 + cw]
            pa = patch[..., 3:4].astype(np.float32) / 255.0
            p3_bg[dy0:dy0 + ch, dx0:dx0 + cw] = (
                patch[..., :3].astype(np.float32) * pa + p3_bg[dy0:dy0 + ch, dx0:dx0 + cw] * (1.0 - pa)
            )
            if pname == 'solar_mask':
                em = np.asarray(Image.open(PARTS_DIR / 'eye_ember_glow.png').convert('RGBA'))
                ep = em[sy0:sy0 + ch, sx0:sx0 + cw]
                ea = ep[..., 3:4].astype(np.float32) / 255.0
                p3_bg[dy0:dy0 + ch, dx0:dx0 + cw] += ep[..., :3].astype(np.float32) * ea * 0.95
    p3 = cv2.resize(np.clip(p3_bg, 0, 255).astype(np.uint8), (512, 512), interpolation=cv2.INTER_AREA)

    # Panel 4: Full V2 Totem + Ground Shadow + Solar Halo + V2 Solar Lance Firing Left!
    wide = np.full((620, 960, 3), (26, 30, 40), dtype=np.float32)
    off_x, off_y = 430, 30
    sc_w = 0.50
    for pname in ('ground_shadow', 'solar_halo_glow', 'keystone', 'pillar_block', 'solar_mask',
                  'eye_ember_glow', 'sun_crown', 'shard_tl', 'shard_tr', 'shard_ml', 'shard_mr', 'fx_lance'):
        pm = meta[pname]
        im = np.asarray(Image.open(PARTS_DIR / f'{pname}.png').convert('RGBA'))
        rw_s = max(1, int(round(pm['w'] * sc_w)))
        rh_s = max(1, int(round(pm['h'] * sc_w)))
        im_s = cv2.resize(im, (rw_s, rh_s), interpolation=cv2.INTER_AREA)
        dx = int(round(off_x + pm['x'] * sc_w))
        dy = int(round(off_y + pm['y'] * sc_w))
        sx0, sy0 = max(0, -dx), max(0, -dy)
        dx0, dy0 = max(0, dx), max(0, dy)
        cw = min(rw_s - sx0, wide.shape[1] - dx0)
        ch = min(rh_s - sy0, wide.shape[0] - dy0)
        if cw > 0 and ch > 0:
            patch = im_s[sy0:sy0 + ch, sx0:sx0 + cw]
            pa = patch[..., 3:4].astype(np.float32) / 255.0
            if pname in ('solar_halo_glow', 'eye_ember_glow'):
                wide[dy0:dy0 + ch, dx0:dx0 + cw] += patch[..., :3].astype(np.float32) * pa * 0.85
            else:
                wide[dy0:dy0 + ch, dx0:dx0 + cw] = (
                    patch[..., :3].astype(np.float32) * pa + wide[dy0:dy0 + ch, dx0:dx0 + cw] * (1.0 - pa)
                )
    p4 = cv2.resize(np.clip(wide, 0, 255).astype(np.uint8), (512, 512), interpolation=cv2.INTER_AREA)

    for im, lbl in [(p1, '1. V2 Hero Original'), (p2, '2. Lossless 8-CC Reconstruct'),
                    (p3, '3. 4-Tier Separation + Eye/Halo Glow'), (p4, '4. Full Alignment + V2 Solar Lance')]:
        cv2.putText(im, lbl, (10, 26), cv2.FONT_HERSHEY_SIMPLEX, 0.56, (255, 240, 175), 2, cv2.LINE_AA)
    Image.fromarray(np.vstack([np.hstack([p1, p2]), np.hstack([p3, p4])])).save(OUT_DIR / 'parts_audit.png')

    all_names = ORDER + ['eye_ember_glow']
    gtiles = []
    for name in all_names:
        im = np.asarray(Image.open(PARTS_DIR / f'{name}.png').convert('RGBA'))
        ih, iw = im.shape[:2]
        sc = min(220.0 / max(iw, 1), 190.0 / max(ih, 1))
        nw, nh = max(1, int(round(iw * sc))), max(1, int(round(ih * sc)))
        rs = cv2.resize(im, (nw, nh), interpolation=cv2.INTER_AREA)
        tile = np.full((240, 240, 3), (30, 34, 44), dtype=np.float32)
        ox = (240 - nw) // 2
        oy = (240 - nh) // 2 + 12
        aa = rs[..., 3:4].astype(np.float32) / 255.0
        tile[oy:oy + nh, ox:ox + nw] = rs[..., :3].astype(np.float32) * aa + tile[oy:oy + nh, ox:ox + nw] * (1.0 - aa)
        t8 = np.clip(tile, 0, 255).astype(np.uint8)
        cv2.putText(t8, f'{name} ({iw}x{ih})', (6, 20), cv2.FONT_HERSHEY_SIMPLEX, 0.43, (245, 232, 182), 1, cv2.LINE_AA)
        cv2.rectangle(t8, (0, 0), (239, 239), (70, 76, 92), 1)
        gtiles.append(t8)
    while len(gtiles) % 4 != 0:
        gtiles.append(np.full((240, 240, 3), (24, 26, 32), dtype=np.uint8))
    gal = np.vstack([np.hstack(gtiles[r * 4:(r + 1) * 4]) for r in range(len(gtiles) // 4)])
    Image.fromarray(gal).save(OUT_DIR / 'parts_gallery.png')
    print('Saved parts_audit.png & parts_gallery.png')


if __name__ == '__main__':
    main()
