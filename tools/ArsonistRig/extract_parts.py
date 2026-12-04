"""Anatomical Layer Decomposition & Lineless Painterly Fire VFX Extraction for ThingsArsonist V2 (纵火者).

Inputs (V2 ultra-authentic Act 3 lineless matte-gouache assets):
  - `source/arsonist_hero_rgba.png` (1024x1024 RGBA clean hunched spire-dweller)
  - `source/act3_vfx_v2_rgba.png` (1024x1024 RGBA — top-left quadrant = lineless roaring leftward flame plume)

Produces 14 crisp, gap-free anatomical layers with generous painted under-joint extensions:
  1. `fuel_tank`      : weathered burnt-ochre backpack canister (extended behind hood & shoulder)
  2. `back_leg`       : viewer-left forward-stepping leg & boot (thigh extended behind coat hem)
  3. `front_leg`      : viewer-right rear-bracing leg & boot (thigh extended behind coat hem)
  4. `back_arm`       : viewer-left sleeve, wrapped forearm & tapered wrist tucked strictly behind barrel
  5. `coat_torso`     : hunched frayed dusty slate-blue cloak & tattered coat tails (inpainted behind gun/arm/hose/hood)
  6. `head_mask`      : tattered hood + quirky iron-clay furnace mask with round amber goggles
  7. `goggle_glow`    : additive warm amber bloom sampled strictly from the two real round amber lenses
  8. `fuel_hose`      : clean matte charcoal curved hose loop (extended into tank port & gun rear ferrule)
  9. `flamethrower`   : matte tan-grey tri-barrel + brass breech + underslung canister (rear stock inpainted)
 10. `back_hand_grip` : chunky pale blue-grey mitten fingers wrapping OVER front barrel underside
 11. `front_arm`      : viewer-right tattered sleeve + wrapped elbow + chunky pale blue-grey trigger mitten
 12. `pilot_spark`    : warm flickering pilot tongue extracted from V2 lineless flame plume
 13. `muzzle_flare`   : hot bright cream-amber ignition core extracted from V2 plume right base (additive)
 14. `flame_jet`      : full despilled V2 lineless painterly flame torrent aligned to tri-barrel axis
"""
from __future__ import annotations

import json
import math
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
SRC_DIR = HERE / 'source'
HERO_PATH = SRC_DIR / 'arsonist_hero_rgba.png'
VFX_PATH = SRC_DIR / 'act3_vfx_v2_rgba.png'

PARTS_DIR = HERE / 'parts'
OUT_DIR = HERE / 'out'
PARTS_DIR.mkdir(parents=True, exist_ok=True)
OUT_DIR.mkdir(parents=True, exist_ok=True)

ORDER = [
    'fuel_tank',
    'back_leg',
    'front_leg',
    'back_arm',
    'coat_torso',
    'head_mask',
    'fuel_hose',
    'flamethrower',
    'back_hand_grip',
    'front_arm',
    'pilot_spark',
    'muzzle_flare',
    'flame_jet',
]

# Tri-barrel muzzle center & barrel pitch angle (12.3 deg below horizontal in rest art)
MUZZLE_X, MUZZLE_Y = 96, 598
BARREL_PITCH_DEG = 12.3


def poly_mask(h: int, w: int, pts) -> np.ndarray:
    m = np.zeros((h, w), np.uint8)
    cv2.fillPoly(m, [np.array(pts, np.int32)], 255)
    return m > 0


def keep_largest_cc(mask_bool: np.ndarray) -> np.ndarray:
    num, labels, stats, _ = cv2.connectedComponentsWithStats(mask_bool.astype(np.uint8), connectivity=8)
    if num <= 1:
        return mask_bool
    best = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    return labels == best


def remove_small_ccs(mask_bool: np.ndarray, min_area: int = 24) -> np.ndarray:
    num, labels, stats, _ = cv2.connectedComponentsWithStats(mask_bool.astype(np.uint8), connectivity=8)
    out = np.zeros_like(mask_bool)
    for i in range(1, num):
        if int(stats[i, cv2.CC_STAT_AREA]) >= min_area:
            out |= (labels == i)
    return out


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


def soft_edge_extract(hero: np.ndarray, mask: np.ndarray, feather_px: float = 0.0) -> np.ndarray:
    out = np.zeros_like(hero)
    if feather_px > 0.0:
        mf = cv2.GaussianBlur(mask.astype(np.float32), (0, 0), feather_px)
        out[..., :3] = hero[..., :3]
        out[..., 3] = np.clip(hero[..., 3].astype(np.float32) * mf, 0, 255).astype(np.uint8)
        out[out[..., 3] < 4] = 0
    else:
        out[mask] = hero[mask]
    return out


def bleed_rgb_into_edge(rgba: np.ndarray, mask_clean: np.ndarray, iters: int = 5) -> np.ndarray:
    out = rgba.copy()
    known = mask_clean.copy()
    col = out[..., :3].astype(np.float32)
    k3 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3))
    for _ in range(iters):
        dil = cv2.dilate(known.astype(np.uint8), k3) > 0
        s = cv2.blur(col * known[..., None].astype(np.float32), (3, 3))
        c = cv2.blur(known.astype(np.float32), (3, 3))
        new = dil & (~known)
        if not new.any():
            break
        col[new] = s[new] / np.maximum(c[new, None], 1e-6)
        known = dil
    edge = (out[..., 3] > 0) & (~mask_clean)
    out[edge, :3] = np.clip(col[edge], 0, 255).astype(np.uint8)
    return out


def despill_v2_flame(tl_rgba: np.ndarray) -> np.ndarray:
    """Clean olive-green residual rim on the top-left V2 flame plume into pure rich warm gouache fire!"""
    out = tl_rgba.copy()
    r = out[..., 0].astype(np.float32)
    g = out[..., 1].astype(np.float32)
    b = out[..., 2].astype(np.float32)
    a = out[..., 3].astype(np.float32)

    is_fringe = (a > 0) & (b < 85.0) & (g > np.minimum(r * 0.56, r - 28.0)) & (r < 215.0)
    clean_core = (a > 215.0) & (~is_fringe)
    k3 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3))
    num, lbl, stats, _ = cv2.connectedComponentsWithStats((a > 20).astype(np.uint8), 8)
    small_droplets = np.zeros_like(clean_core)
    for i in range(1, num):
        if 12 <= stats[i, cv2.CC_STAT_AREA] <= 1200:
            small_droplets |= (lbl == i)
    eroded_core = (cv2.erode(clean_core.astype(np.uint8), k3, iterations=2) > 0) | (small_droplets & clean_core)

    r2, g2, b2 = r.copy(), g.copy(), b.copy()
    non_cream = (a > 0) & (b < 95.0)
    max_g = np.where(r2 > 180.0, r2 * 0.74, r2 * 0.44)
    excess = np.maximum(0.0, g2 - max_g)
    g2 = np.where(non_cream, np.minimum(g2, max_g), g2)
    r2 = np.where(non_cream & (excess > 4.0), np.clip(r2 + excess * 0.55, 0, 255), r2)
    b2 = np.where(non_cream & (excess > 4.0), np.clip(b2 * 0.65, 0, 255), b2)

    out[..., 0] = np.clip(r2, 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(g2, 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(b2, 0, 255).astype(np.uint8)

    out = bleed_rgb_into_edge(out, eroded_core, iters=6)
    out[out[..., 3] < 10] = 0
    return out


def extract_v2_fire_parts(vfx_path: Path) -> dict[str, tuple[np.ndarray, int, int]]:
    """Extract flame_jet, muzzle_flare, and pilot_spark ONLY from top-left quadrant of act3_vfx_v2_rgba.png."""
    vfx = np.asarray(Image.open(vfx_path).convert('RGBA'))
    tl = despill_v2_flame(vfx[:512, :512])

    ys, xs = np.where(tl[..., 3] > 12)
    pad = 4
    plume = tl[
        max(0, int(ys.min()) - pad):min(512, int(ys.max()) + pad + 1),
        max(0, int(xs.min()) - pad):min(512, int(xs.max()) + pad + 1),
    ].copy()
    ph, pw = plume.shape[:2]

    # 1. flame_jet: scale roaring lineless plume to 940px long & tilt +BARREL_PITCH_DEG CCW
    #    so at rest pose it sits straight along the 12.3 deg downward-left tri-barrel axis!
    target_w = 940
    scale = target_w / float(pw)
    target_h = int(round(ph * scale))
    jet_rs = cv2.resize(plume, (target_w, target_h), interpolation=cv2.INTER_LANCZOS4)
    ry, rx = np.where(jet_rs[:, -120:, 3] > 40)
    root_x_rs = float(target_w - 120 + rx.max() - 48.0)
    root_y_rs = float(ry.mean()) if len(ry) else target_h * 0.5

    pad_rot = 220
    jet_pad = cv2.copyMakeBorder(jet_rs, pad_rot, pad_rot, pad_rot, pad_rot, cv2.BORDER_CONSTANT, value=(0, 0, 0, 0))
    pivot = (root_x_rs + pad_rot, root_y_rs + pad_rot)
    M_jet = cv2.getRotationMatrix2D(pivot, BARREL_PITCH_DEG, 1.0)
    jp = jet_pad.astype(np.float32)
    jp[..., :3] *= (jp[..., 3:4] / 255.0)
    jw = cv2.warpAffine(jp, M_jet, (jet_pad.shape[1], jet_pad.shape[0]), flags=cv2.INTER_CUBIC,
                        borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    jwa = np.clip(jw[..., 3:4], 0.0, 255.0)
    jrgb = np.where(jwa > 2.0, jw[..., :3] / np.maximum(jwa / 255.0, 1e-4), 0.0)
    jet_rot = np.zeros_like(jet_pad)
    jet_rot[..., :3] = np.clip(jrgb, 0, 255).astype(np.uint8)
    jet_rot[..., 3:4] = np.clip(jwa, 0, 255).astype(np.uint8)
    jet_rot[jet_rot[..., 3] < 8] = 0

    jys, jxs = np.where(jet_rot[..., 3] > 8)
    jx0, jy0 = max(0, int(jxs.min()) - 4), max(0, int(jys.min()) - 4)
    jx1, jy1 = min(jet_rot.shape[1], int(jxs.max()) + 5), min(jet_rot.shape[0], int(jys.max()) + 5)
    flame_jet = jet_rot[jy0:jy1, jx0:jx1].copy()
    jet_x = int(round(MUZZLE_X + 26 - (pivot[0] - jx0)))
    jet_y = int(round(MUZZLE_Y - 5 - (pivot[1] - jy0)))

    # 2. muzzle_flare: hot bright cream-amber nozzle ignition core extracted from right base of V2 plume!
    fl_x0 = int(round(pw * 0.46))
    fl_base = plume[:, fl_x0:].copy()
    fh, fw = fl_base.shape[:2]
    fyy, fxx = np.mgrid[0:fh, 0:fw]
    wave = 0.08 * np.sin(fyy * 0.14) + 0.05 * np.cos(fyy * 0.27 + 0.8)
    fade_l = np.clip((fxx / max(fw * 0.44, 1.0)) + wave, 0.0, 1.0)
    fade_l = fade_l * fade_l * (3.0 - 2.0 * fade_l)
    fl_base[..., 3] = np.clip(fl_base[..., 3].astype(np.float32) * fade_l, 0, 255).astype(np.uint8)
    fl_base[fl_base[..., 3] < 6] = 0
    fl_rs = cv2.resize(fl_base, (int(round(fw * 1.15)), int(round(fh * 1.15))), interpolation=cv2.INTER_LANCZOS4)
    fp = cv2.copyMakeBorder(fl_rs, 80, 80, 80, 80, cv2.BORDER_CONSTANT, value=(0, 0, 0, 0))
    fl_piv = (fp.shape[1] - 80 - 52.0, fp.shape[0] * 0.5)
    M_fl = cv2.getRotationMatrix2D(fl_piv, BARREL_PITCH_DEG, 1.0)
    fpre = fp.astype(np.float32)
    fpre[..., :3] *= (fpre[..., 3:4] / 255.0)
    fwarp = cv2.warpAffine(fpre, M_fl, (fp.shape[1], fp.shape[0]), flags=cv2.INTER_CUBIC,
                           borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    fwa = np.clip(fwarp[..., 3:4], 0.0, 255.0)
    frgb = np.where(fwa > 2.0, fwarp[..., :3] / np.maximum(fwa / 255.0, 1e-4), 0.0)
    fl_rot = np.zeros_like(fp)
    fl_rot[..., :3] = np.clip(frgb, 0, 255).astype(np.uint8)
    fl_rot[..., 3:4] = np.clip(fwa, 0, 255).astype(np.uint8)
    fl_rot[fl_rot[..., 3] < 8] = 0
    fys, fxs = np.where(fl_rot[..., 3] > 8)
    fx0, fy0 = max(0, int(fxs.min()) - 4), max(0, int(fys.min()) - 4)
    fx1, fy1 = min(fl_rot.shape[1], int(fxs.max()) + 5), min(fl_rot.shape[0], int(fys.max()) + 5)
    muzzle_flare = fl_rot[fy0:fy1, fx0:fx1].copy()
    flare_x = int(round(MUZZLE_X + 22 - (fl_piv[0] - fx0)))
    flare_y = int(round(MUZZLE_Y - 4 - (fl_piv[1] - fy0)))

    # 3. pilot_spark: tiny warm flickering pilot tongue extracted from V2 plume!
    ps_rs = cv2.resize(plume, (84, 38), interpolation=cv2.INTER_AREA)
    ps_f = ps_rs.astype(np.float32)
    ps_f[..., 0] = np.clip(ps_f[..., 0] * 1.15, 0, 255)
    ps_f[..., 1] = np.clip(ps_f[..., 1] * 1.12, 0, 255)
    ps_rs = ps_f.astype(np.uint8)
    ps_pad = cv2.copyMakeBorder(ps_rs, 40, 40, 40, 40, cv2.BORDER_CONSTANT, value=(0, 0, 0, 0))
    ps_piv = (ps_pad.shape[1] - 40 - 12.0, ps_pad.shape[0] * 0.5)
    M_ps = cv2.getRotationMatrix2D(ps_piv, -42.0, 1.0)
    ppre = ps_pad.astype(np.float32)
    ppre[..., :3] *= (ppre[..., 3:4] / 255.0)
    pwarp = cv2.warpAffine(ppre, M_ps, (ps_pad.shape[1], ps_pad.shape[0]), flags=cv2.INTER_CUBIC,
                           borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    pwa = np.clip(pwarp[..., 3:4], 0.0, 255.0)
    prgb = np.where(pwa > 2.0, pwarp[..., :3] / np.maximum(pwa / 255.0, 1e-4), 0.0)
    ps_rot = np.zeros_like(ps_pad)
    ps_rot[..., :3] = np.clip(prgb, 0, 255).astype(np.uint8)
    ps_rot[..., 3:4] = np.clip(pwa, 0, 255).astype(np.uint8)
    ps_rot[ps_rot[..., 3] < 10] = 0
    pys, pxs = np.where(ps_rot[..., 3] > 10)
    px0, py0 = max(0, int(pxs.min()) - 3), max(0, int(pys.min()) - 3)
    px1, py1 = min(ps_rot.shape[1], int(pxs.max()) + 4), min(ps_rot.shape[0], int(pys.max()) + 4)
    pilot_spark = ps_rot[py0:py1, px0:px1].copy()
    pilot_x = int(round(MUZZLE_X - 4 - (ps_piv[0] - px0)))
    pilot_y = int(round(MUZZLE_Y - 14 - (ps_piv[1] - py0)))

    print(f'  v2_fx[flame_jet]:    {flame_jet.shape[1]}x{flame_jet.shape[0]} at ({jet_x},{jet_y})')
    print(f'  v2_fx[muzzle_flare]: {muzzle_flare.shape[1]}x{muzzle_flare.shape[0]} at ({flare_x},{flare_y})')
    print(f'  v2_fx[pilot_spark]:  {pilot_spark.shape[1]}x{pilot_spark.shape[0]} at ({pilot_x},{pilot_y})')
    return {
        'flame_jet': (flame_jet, jet_x, jet_y),
        'muzzle_flare': (muzzle_flare, flare_x, flare_y),
        'pilot_spark': (pilot_spark, pilot_x, pilot_y),
    }


def crop_and_save(name: str, rgba: np.ndarray, offset_x: int = 0, offset_y: int = 0, pad: int = 4) -> dict:
    ys, xs = np.where(rgba[..., 3] > 6)
    assert len(xs) > 0, f'Part {name} is completely empty!'
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(rgba.shape[1], int(xs.max()) + pad + 1)
    y1 = min(rgba.shape[0], int(ys.max()) + pad + 1)
    crop = rgba[y0:y1, x0:x1].copy()
    Image.fromarray(crop).save(PARTS_DIR / f'{name}.png', optimize=True)
    return {'x': int(x0 + offset_x), 'y': int(y0 + offset_y), 'w': int(x1 - x0), 'h': int(y1 - y0)}


def add_painted_extension(rgba: np.ndarray, ext_mask: np.ndarray, base_rgb, noise_std: float = 3.2, seed: int = 7) -> np.ndarray:
    """Fill under-joint extension zone using local edge inpainting + matching matte gouache grain."""
    out = rgba.copy()
    fill = ext_mask & (out[..., 3] < 20)
    if not fill.any():
        return out
    H, W = out.shape[:2]
    known = out[..., 3] > 40
    in_rgb = out[..., :3].copy()
    in_rgb[~known] = np.array(base_rgb, dtype=np.uint8)
    inpainted = cv2.cvtColor(
        cv2.inpaint(cv2.cvtColor(in_rgb, cv2.COLOR_RGB2BGR), fill.astype(np.uint8) * 255, 10, cv2.INPAINT_TELEA),
        cv2.COLOR_BGR2RGB,
    ).astype(np.float32)
    dist = cv2.distanceTransform(fill.astype(np.uint8), cv2.DIST_L2, 5)
    t = np.clip(dist / 24.0, 0.0, 1.0)[..., None]
    base_arr = np.array(base_rgb, dtype=np.float32)[None, None, :]
    blended = inpainted * (1.0 - 0.55 * t) + base_arr * (0.55 * t)
    rng = np.random.default_rng(seed)
    grain = cv2.GaussianBlur(rng.normal(0.0, noise_std, size=(H, W)).astype(np.float32), (5, 5), 1.0)[..., None]
    out[fill, :3] = np.clip(blended + grain, 0, 255).astype(np.uint8)[fill]
    out[fill, 3] = 255
    return out


def main():
    hero = np.asarray(Image.open(HERO_PATH).convert('RGBA'))
    H, W = hero.shape[:2]
    opaque = hero[..., 3] > 18
    r = hero[..., 0].astype(np.float32)
    g = hero[..., 1].astype(np.float32)
    b = hero[..., 2].astype(np.float32)
    yy, xx = np.mgrid[0:H, 0:W]

    # ------------------------------------------------------------------
    # 1. Extract V2 Lineless Fire VFX (from top-left of act3_vfx_v2_rgba.png ONLY!)
    # ------------------------------------------------------------------
    v2_fx = extract_v2_fire_parts(VFX_PATH)

    # ------------------------------------------------------------------
    # 2. Surgical Anatomical Segmentation of V2 arsonist_hero_rgba.png (1024x1024)
    # ------------------------------------------------------------------

    # (A) fuel_tank: weathered burnt-ochre backpack canister
    m_tank_poly = poly_mask(H, W, [
        (526, 110), (685, 108), (745, 210), (776, 262), (778, 300),
        (806, 360), (806, 422), (762, 452), (735, 420), (696, 336),
        (652, 260), (566, 232), (528, 178),
    ])
    is_warm_tank = ((r - b) > 16.0) & (r > 62.0)
    tank_warm_core = remove_small_ccs(opaque & m_tank_poly & is_warm_tank, min_area=40)
    tank_rim = cv2.dilate(tank_warm_core.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7))) > 0
    is_dark_rim = (r < 72.0) & (g < 68.0) & (b < 68.0)
    is_hose_exit = (xx >= 768) & ((r - b) < 12.0)
    m_tank = keep_largest_cc(opaque & m_tank_poly & (tank_warm_core | (tank_rim & is_dark_rim)) & (~is_hose_exit))

    # (B) head_mask: tattered charcoal hood + quirky iron-clay furnace mask + amber goggles
    m_head_poly = poly_mask(H, W, [
        (292, 82), (524, 82), (552, 168), (568, 240), (565, 315),
        (556, 386), (522, 434), (476, 466), (430, 476), (392, 456),
        (356, 428), (334, 404), (314, 368), (294, 305), (288, 210),
    ])
    is_slate_coat_under_hood = (yy > 390) & ((b - r) > 3.5) & (b > 72.0)
    m_head = keep_largest_cc(opaque & m_head_poly & (~m_tank) & (~is_slate_coat_under_hood))

    # (C) fuel_hose: clean solid matte charcoal curved loop (closed morphologically so zero pinholes!)
    m_hose_corridor = poly_mask(H, W, [
        (758, 260), (824, 256), (904, 308), (954, 408), (958, 512),
        (922, 608), (850, 654), (776, 654), (702, 626), (632, 578),
        (642, 554), (702, 588), (772, 610), (828, 606), (878, 568),
        (904, 496), (900, 418), (866, 344), (812, 300), (762, 294),
    ])
    in_hose_cross = (xx < 815) & (yy > 540)
    is_brass_gun_end = (xx < 652) & ((r - b) > 12.0)
    # Include the subtle lighter-grey top highlight along the charcoal tube so zero speckles drop out!
    is_hose_tube = (r < 104.0) & (g < 108.0) & (b < 110.0) & ((b - r) < 12.0) & ((r - b) < 10.0)
    m_hose = opaque & m_hose_corridor & (~m_tank) & (~is_brass_gun_end) & ((~in_hose_cross) | is_hose_tube)
    # Close tiny interior 2-4px pinholes along the charcoal hose body
    m_hose = (cv2.morphologyEx(m_hose.astype(np.uint8), cv2.MORPH_CLOSE,
                               cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9))) > 0) & opaque & m_hose_corridor & (~m_tank)
    m_hose = keep_largest_cc(m_hose)

    # (D) back_hand_grip: chunky pale blue-grey mitten hand wrapping OVER front barrel underside (x=224..346, y=560..654)
    # Strictly clipped at right edge (x<=346) so ZERO coat tail sliver attaches, while capturing full shaded palm underside!
    m_bh_poly = poly_mask(H, W, [
        (224, 572), (264, 558), (320, 556), (344, 578),
        (344, 622), (322, 648), (242, 654), (222, 616),
    ])
    bh_mitten = remove_small_ccs(opaque & m_bh_poly & ((b - r) > 2.0) & (b > 64.0), min_area=35)
    bh_dil = cv2.dilate(bh_mitten.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9))) > 0
    is_dark_line = (r < 76.0) & (g < 82.0) & (b < 88.0)
    is_tan_barrel = ((r - b) > 9.0) & (r > 88.0)
    m_back_hand_grip = opaque & m_bh_poly & (bh_mitten | (bh_dil & is_dark_line)) & (~is_tan_barrel)
    # Morphologically close tiny shaded palm crevices
    m_back_hand_grip = (cv2.morphologyEx(m_back_hand_grip.astype(np.uint8), cv2.MORPH_CLOSE,
                                         cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7))) > 0) & opaque & m_bh_poly & (~is_tan_barrel)
    m_back_hand_grip = keep_largest_cc(m_back_hand_grip)

    # (E) front_arm: frayed slate-blue shoulder sleeve + wrapped beige-grey elbow/forearm + pale blue-grey trigger mitten
    m_front_arm_poly = poly_mask(H, W, [
        (594, 294), (664, 286), (710, 326), (754, 384), (760, 456),
        (742, 502), (682, 530), (636, 560), (602, 586), (552, 576),
        (526, 548), (532, 514), (552, 492), (546, 474), (572, 466),
        (596, 444), (634, 444), (644, 412), (620, 404), (592, 376),
    ])
    in_trigger_zone = (xx < 646) & (yy > 442)
    mitten_core = remove_small_ccs(opaque & m_front_arm_poly & in_trigger_zone & ((b - r) > 4.0) & (b > 82.0), min_area=40)
    mitten_dil = cv2.dilate(mitten_core.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7))) > 0
    is_warm_gun = ((r - b) > 14.0) & (r > 72.0)
    m_front_hand = opaque & m_front_arm_poly & in_trigger_zone & (mitten_core | (mitten_dil & is_dark_line)) & (~is_warm_gun)
    is_dark_mantle = (yy < 332) & (xx < 670) & ((r - b) > 4.0) & (r < 95.0)
    m_front_sleeve = opaque & m_front_arm_poly & (~in_trigger_zone) & (~m_tank) & (~m_hose) & (~is_dark_mantle)
    inner_pit = poly_mask(H, W, [(585, 385), (638, 398), (626, 456), (576, 456)]) & (r < 96.0) & (g < 104.0)
    m_front_arm = keep_largest_cc((m_front_hand | m_front_sleeve) & (~inner_pit))

    # (F) flamethrower: tri-barrel matte tan-grey tubes + brass breech + underslung canister + wood stock + rear ferrule
    # Tight upper barrel line so ZERO stray coat sliver floats above the barrel, and generous lower bore rim!
    m_gun_poly = poly_mask(H, W, [
        (72, 550), (355, 492), (512, 454), (534, 444), (558, 450),
        (560, 488), (650, 548), (650, 582), (620, 586), (546, 570),
        (518, 578), (554, 628), (546, 678), (508, 688), (484, 670),
        (430, 596), (434, 570), (382, 586), (118, 654), (72, 646),
    ])
    is_coat_around_gun = ((b - r) > 2.5) & (xx > 360) & (yy > 442)
    # Trim any dark coat shadow right above barrel edge between x=355..470, y<490
    above_barrel_trim = poly_mask(H, W, [(345, 460), (470, 450), (470, 476), (345, 496)]) & (r < 96.0)
    m_flamethrower = (
        opaque & m_gun_poly
        & (~m_back_hand_grip) & (~m_front_arm) & (~m_hose)
        & ((xx < 362) | (~is_coat_around_gun))
        & (~above_barrel_trim)
    )
    m_canister_gap = poly_mask(H, W, [(492, 560), (555, 566), (555, 616), (518, 608)]) & (r < 85.0) & ((r - b) < 14.0)
    m_flamethrower = keep_largest_cc(m_flamethrower & (~m_canister_gap))

    # (G) back_arm: viewer-left tattered blue upper sleeve + wrapped beige-grey forearm behind barrel
    m_back_arm_poly = poly_mask(H, W, [
        (332, 408), (412, 412), (418, 458), (398, 496),
        (370, 514), (298, 518), (306, 476), (326, 444),
    ])
    m_back_arm = keep_largest_cc(opaque & m_back_arm_poly & (~m_head) & (~m_flamethrower))

    # (H) back_leg (viewer-left) & front_leg (viewer-right, capturing full outer right boot heel!)
    m_bleg_poly = poly_mask(H, W, [
        (332, 728), (376, 706), (410, 724), (434, 756), (464, 764),
        (488, 946), (296, 946), (296, 845), (344, 795),
    ])
    m_bleg_coat_tip = poly_mask(H, W, [(386, 704), (470, 704), (470, 760), (424, 756)]) & ((b - r) > 7.0)
    m_back_leg = keep_largest_cc(opaque & m_bleg_poly & (~m_bleg_coat_tip))

    m_fleg_poly = poly_mask(H, W, [
        (694, 742), (766, 764), (828, 752), (918, 804),
        (942, 954), (780, 954), (748, 844), (694, 790),
    ])
    m_front_leg = keep_largest_cc(opaque & m_fleg_poly)

    # (I) coat_torso: core frayed dusty slate-blue cloak, dark ragged shoulder mantle, tattered coat tails!
    occluders = cv2.dilate(
        (m_flamethrower | m_front_arm | m_hose | m_back_hand_grip).astype(np.uint8),
        cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7)),
    ) > 0
    # Exclude tiny warm brass ferrule residue near (605..645, 535..575) so coat inpainting stays pure slate-blue!
    ferrule_zone = (xx >= 595) & (xx <= 655) & (yy >= 530) & (yy <= 582) & ((r - b) > 10.0)
    m_torso_raw = (
        opaque
        & (~m_head) & (~m_tank) & (~m_hose)
        & (~m_front_arm) & (~m_back_hand_grip) & (~m_flamethrower)
        & (~m_back_arm) & (~m_back_leg) & (~m_front_leg)
        & (~occluders) & (~ferrule_zone)
    )
    m_torso_raw &= (xx >= 316) & (xx <= 848) & (yy >= 220) & (yy <= 838)
    m_torso_raw = remove_small_ccs(m_torso_raw, min_area=500)

    # ------------------------------------------------------------------
    # 3. Generous, Contoured Under-Joint Inpainting & Overlap Extensions (ZERO SEAMS!)
    # ------------------------------------------------------------------

    # 3a. coat_torso: seamlessly inpaint behind flamethrower, front_arm, fuel_hose, and hood collar!
    # Keep upper silhouette tucked strictly behind hood & shoulder mantle!
    torso_rgba = soft_edge_extract(hero, m_torso_raw)
    torso_fill_poly = poly_mask(H, W, [
        (408, 362), (464, 294), (552, 238), (642, 260), (676, 336), (710, 480),
        (764, 574), (804, 650), (776, 746), (650, 768), (470, 754),
        (356, 704), (370, 586), (400, 450),
    ])
    torso_holes = torso_fill_poly & (torso_rgba[..., 3] < 20)
    if torso_holes.any():
        inpaint_m = cv2.dilate(torso_holes.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7)))
        t_valid = (torso_rgba[..., 3] > 20) | torso_holes
        t_in = torso_rgba[..., :3].copy()
        t_in[~t_valid] = np.array([78, 88, 94], dtype=np.uint8)
        t_fixed = cv2.cvtColor(
            cv2.inpaint(cv2.cvtColor(t_in, cv2.COLOR_RGB2BGR), inpaint_m * 255, 16, cv2.INPAINT_TELEA),
            cv2.COLOR_BGR2RGB,
        ).astype(np.float32)
        rng = np.random.default_rng(42)
        grain = cv2.GaussianBlur(rng.normal(0.0, 4.0, size=(H, W)).astype(np.float32), (5, 5), 1.0)[..., None]
        fill_zone = inpaint_m > 0
        torso_rgba[fill_zone, :3] = np.clip(t_fixed + grain, 0, 255).astype(np.uint8)[fill_zone]
        torso_rgba[torso_holes, 3] = 255
    collar_ext = poly_mask(H, W, [
        (414, 335), (562, 248), (582, 345), (534, 434), (406, 422),
    ])
    torso_rgba = add_painted_extension(torso_rgba, collar_ext, (68, 63, 60), noise_std=3.2, seed=11)

    # 3b. fuel_tank: extend ~28px inward behind hood & shoulder mantle
    tank_rgba = soft_edge_extract(hero, m_tank)
    tank_ext = poly_mask(H, W, [
        (514, 152), (576, 154), (682, 232), (766, 396),
        (742, 438), (648, 348), (558, 256), (512, 206),
    ])
    tank_rgba = add_painted_extension(tank_rgba, tank_ext, (112, 70, 44), noise_std=3.8, seed=12)

    # 3c. head_mask: extend dark charcoal inner cowl neck behind hood folds
    head_rgba = soft_edge_extract(hero, m_head)
    head_ext = poly_mask(H, W, [
        (408, 390), (528, 376), (538, 432), (440, 454),
    ])
    head_rgba = add_painted_extension(head_rgba, head_ext, (64, 57, 53), noise_std=2.8, seed=13)

    # 3d. back_leg & front_leg: extend muted grey trousers UPWARD behind coat hem (to y=605)
    back_leg_rgba = soft_edge_extract(hero, m_back_leg)
    bleg_ext = poly_mask(H, W, [
        (354, 605), (464, 605), (462, 766), (336, 742),
    ])
    back_leg_rgba = add_painted_extension(back_leg_rgba, bleg_ext, (68, 76, 80), noise_std=3.2, seed=14)

    front_leg_rgba = soft_edge_extract(hero, m_front_leg)
    fleg_ext = poly_mask(H, W, [
        (644, 610), (766, 610), (820, 764), (694, 766),
    ])
    front_leg_rgba = add_painted_extension(front_leg_rgba, fleg_ext, (66, 74, 78), noise_std=3.2, seed=15)

    # 3e. back_arm: CONTOURED narrow sleeve shoulder cap + tapered forearm tucked STRICTLY behind barrel!
    back_arm_rgba = soft_edge_extract(hero, m_back_arm)
    ba_top_ext = poly_mask(H, W, [(358, 392), (410, 394), (408, 430), (350, 426)])
    back_arm_rgba = add_painted_extension(back_arm_rgba, ba_top_ext, (78, 90, 98), noise_std=3.0, seed=16)
    # Tapered forearm/wrist staying strictly INSIDE the barrel profile so ZERO corner pokes below barrel!
    ba_wrist_ext = poly_mask(H, W, [(302, 496), (370, 496), (344, 578), (288, 576)])
    back_arm_rgba = add_painted_extension(back_arm_rgba, ba_wrist_ext, (124, 134, 138), noise_std=3.0, seed=17)

    # 3f. flamethrower: cleanly inpaint rear wooden/brass stock & barrel underside!
    gun_rgba = soft_edge_extract(hero, m_flamethrower)
    gun_stock_ext = poly_mask(H, W, [
        (524, 486), (626, 536), (622, 574), (528, 546),
    ])
    gun_rgba = add_painted_extension(gun_rgba, gun_stock_ext, (96, 66, 44), noise_std=2.6, seed=18)
    gun_barrel_ext = poly_mask(H, W, [
        (232, 558), (346, 534), (352, 586), (238, 610),
    ])
    gun_rgba = add_painted_extension(gun_rgba, gun_barrel_ext, (122, 112, 100), noise_std=2.5, seed=19)

    # 3g. fuel_hose: smoothly rounded tube ends tucked ~16px into tank port & gun rear ferrule!
    hose_rgba = soft_edge_extract(hero, m_hose)
    hose_ext = np.zeros((H, W), dtype=np.uint8)
    cv2.line(hose_ext, (754, 278), (776, 278), 255, thickness=22)
    cv2.line(hose_ext, (620, 556), (646, 570), 255, thickness=20)
    hose_rgba = add_painted_extension(hose_rgba, hose_ext > 0, (66, 71, 72), noise_std=2.0, seed=20)

    # 3h. front_arm (clean + slight rounded shoulder top tucked seamlessly at mantle!) & back_hand_grip
    front_arm_rgba = soft_edge_extract(hero, m_front_arm)
    back_hand_rgba = soft_edge_extract(hero, m_back_hand_grip)

    # 3i. goggle_glow: EXACT same bbox as head_mask, sampled STRICTLY from the two real round amber lenses!
    glow_full = np.zeros((H, W, 4), dtype=np.uint8)
    lens_zone = (
        (((xx - 344.0) / 28.0) ** 2 + ((yy - 258.0) / 38.0) ** 2 <= 1.0)
        | (((xx - 418.0) / 40.0) ** 2 + ((yy - 256.0) / 40.0) ** 2 <= 1.0)
    )
    real_amber = opaque & lens_zone & (r > 135.0) & (g > 90.0) & ((r - b) > 60.0)
    amber_strength = np.where(real_amber, np.clip((r - 110.0) / 130.0, 0.0, 1.0), 0.0).astype(np.float32)
    bloom = cv2.GaussianBlur(amber_strength, (0, 0), 10.5)
    core = cv2.GaussianBlur(amber_strength, (0, 0), 2.5)
    g_map = np.clip(core * 0.90 + bloom * 0.78, 0.0, 1.0)
    glow_full[..., 0] = 255
    glow_full[..., 1] = np.clip(152.0 + 88.0 * core, 0, 255).astype(np.uint8)
    glow_full[..., 2] = np.clip(28.0 + 96.0 * (core ** 2), 0, 255).astype(np.uint8)
    glow_full[..., 3] = np.clip(g_map * 255.0, 0, 255).astype(np.uint8)
    glow_full[glow_full[..., 3] < 4] = 0

    # ------------------------------------------------------------------
    # 4. Save all 14 parts + meta.json
    # ------------------------------------------------------------------
    part_imgs = {
        'fuel_tank': tank_rgba,
        'back_leg': back_leg_rgba,
        'front_leg': front_leg_rgba,
        'back_arm': back_arm_rgba,
        'coat_torso': torso_rgba,
        'head_mask': head_rgba,
        'fuel_hose': hose_rgba,
        'flamethrower': gun_rgba,
        'back_hand_grip': back_hand_rgba,
        'front_arm': front_arm_rgba,
    }

    meta = {}
    for name, img in part_imgs.items():
        meta[name] = crop_and_save(name, img)

    hm = meta['head_mask']
    gg_crop = glow_full[hm['y']:hm['y'] + hm['h'], hm['x']:hm['x'] + hm['w']].copy()
    Image.fromarray(gg_crop).save(PARTS_DIR / 'goggle_glow.png', optimize=True)
    meta['goggle_glow'] = dict(hm)

    for fx_name in ('pilot_spark', 'muzzle_flare', 'flame_jet'):
        fx_img, fx_x, fx_y = v2_fx[fx_name]
        Image.fromarray(fx_img).save(PARTS_DIR / f'{fx_name}.png', optimize=True)
        meta[fx_name] = {'x': int(fx_x), 'y': int(fx_y), 'w': int(fx_img.shape[1]), 'h': int(fx_img.shape[0])}

    (PARTS_DIR / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Saved {len(meta)} V2 parts to {PARTS_DIR}')
    for k, v in meta.items():
        print(f'  {k:15s}: x={v["x"]:5d} y={v["y"]:4d} w={v["w"]:4d} h={v["h"]:4d}')

    # ------------------------------------------------------------------
    # 5. Render Parts Contact Sheet & Reconstruction Verification!
    # ------------------------------------------------------------------
    recon = np.zeros((H, W, 4), dtype=np.uint8)
    for name in ORDER:
        if name in ('pilot_spark', 'muzzle_flare', 'flame_jet'):
            continue
        p = np.asarray(Image.open(PARTS_DIR / f'{name}.png').convert('RGBA'))
        m = meta[name]
        recon[m['y']:m['y'] + m['h'], m['x']:m['x'] + m['w']] = alpha_over(
            recon[m['y']:m['y'] + m['h'], m['x']:m['x'] + m['w']], p
        )

    diff = np.abs(hero[..., :3].astype(np.float32) - recon[..., :3].astype(np.float32)).mean(axis=2)
    miss = (hero[..., 3] > 60) & (recon[..., 3] < 40)
    print(f'Reconstruction audit: missed_hero_px={int(miss.sum())}, mean_rgb_diff={float(diff[opaque].mean()):.2f}')

    def on_dark(rgba, size=512):
        bg = np.full((rgba.shape[0], rgba.shape[1], 3), (36, 40, 48), dtype=np.float32)
        aa = rgba[..., 3:4].astype(np.float32) / 255.0
        comp = np.clip(rgba[..., :3].astype(np.float32) * aa + bg * (1.0 - aa), 0, 255).astype(np.uint8)
        return cv2.resize(comp, (size, size), interpolation=cv2.INTER_AREA)

    p1 = on_dark(hero)
    p2 = on_dark(recon)
    p3 = on_dark(torso_rgba)

    wide = np.full((600, 1160, 3), (28, 32, 42), dtype=np.float32)
    off_x, off_y = 600, 36
    scale_w = 0.50
    for pname in ['fuel_tank', 'back_leg', 'front_leg', 'back_arm', 'coat_torso',
                  'head_mask', 'fuel_hose', 'flamethrower', 'back_hand_grip',
                  'front_arm', 'pilot_spark', 'flame_jet', 'muzzle_flare']:
        pm = meta[pname]
        im = np.asarray(Image.open(PARTS_DIR / f'{pname}.png').convert('RGBA'))
        rw_s = max(1, int(round(pm['w'] * scale_w)))
        rh_s = max(1, int(round(pm['h'] * scale_w)))
        im_s = cv2.resize(im, (rw_s, rh_s), interpolation=cv2.INTER_AREA)
        dx = int(round(off_x + pm['x'] * scale_w))
        dy = int(round(off_y + pm['y'] * scale_w))
        sx0, sy0 = max(0, -dx), max(0, -dy)
        dx0, dy0 = max(0, dx), max(0, dy)
        cw = min(rw_s - sx0, wide.shape[1] - dx0)
        ch = min(rh_s - sy0, wide.shape[0] - dy0)
        if cw > 0 and ch > 0:
            patch = im_s[sy0:sy0 + ch, sx0:sx0 + cw]
            pa = patch[..., 3:4].astype(np.float32) / 255.0
            if pname == 'muzzle_flare':
                wide[dy0:dy0 + ch, dx0:dx0 + cw] += patch[..., :3].astype(np.float32) * pa * 0.85
            else:
                wide[dy0:dy0 + ch, dx0:dx0 + cw] = (
                    patch[..., :3].astype(np.float32) * pa + wide[dy0:dy0 + ch, dx0:dx0 + cw] * (1.0 - pa)
                )
    p4 = cv2.resize(np.clip(wide, 0, 255).astype(np.uint8), (512, 512), interpolation=cv2.INTER_AREA)

    for im, lbl in [(p1, '1. V2 Hero Original'), (p2, '2. Reconstructed Layers'),
                    (p3, '3. Inpainted Coat Torso'), (p4, '4. V2 Lineless Fire Alignment')]:
        cv2.putText(im, lbl, (10, 26), cv2.FONT_HERSHEY_SIMPLEX, 0.65, (255, 240, 170), 2, cv2.LINE_AA)
    Image.fromarray(np.vstack([np.hstack([p1, p2]), np.hstack([p3, p4])])).save(OUT_DIR / 'parts_audit.png')

    all_names = ORDER + ['goggle_glow']
    gtiles = []
    for name in all_names:
        im = np.asarray(Image.open(PARTS_DIR / f'{name}.png').convert('RGBA'))
        ih, iw = im.shape[:2]
        sc = min(220.0 / max(iw, 1), 190.0 / max(ih, 1))
        nw, nh = max(1, int(round(iw * sc))), max(1, int(round(ih * sc)))
        rs = cv2.resize(im, (nw, nh), interpolation=cv2.INTER_AREA)
        tile = np.full((240, 240, 3), (34, 38, 46), dtype=np.float32)
        ox = (240 - nw) // 2
        oy = (240 - nh) // 2 + 12
        aa = rs[..., 3:4].astype(np.float32) / 255.0
        tile[oy:oy + nh, ox:ox + nw] = rs[..., :3].astype(np.float32) * aa + tile[oy:oy + nh, ox:ox + nw] * (1.0 - aa)
        t8 = np.clip(tile, 0, 255).astype(np.uint8)
        cv2.putText(t8, f'{name} ({iw}x{ih})', (6, 20), cv2.FONT_HERSHEY_SIMPLEX, 0.44, (240, 230, 180), 1, cv2.LINE_AA)
        cv2.rectangle(t8, (0, 0), (239, 239), (70, 76, 92), 1)
        gtiles.append(t8)
    while len(gtiles) % 5 != 0:
        gtiles.append(np.full((240, 240, 3), (26, 28, 34), dtype=np.uint8))
    gal = np.vstack([np.hstack(gtiles[r * 5:(r + 1) * 5]) for r in range(len(gtiles) // 5)])
    Image.fromarray(gal).save(OUT_DIR / 'parts_gallery.png')
    print('Saved out/parts_audit.png & out/parts_gallery.png')


if __name__ == '__main__':
    main()
