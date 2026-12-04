"""High-craft anatomical & form-specific part generator for `bloodwing_moth` (血翼悬蛾) v2.

Integrates our visually approved Mega Crit hand-painted gouache RGBA pose artworks
(`moth_cloak.png`, `moth_razor.png`, `moth_die.png`) alongside the clean multi-part
`bloodwing_moth_master.png` decomposition inside `parts/bloodwing_moth/`:

1. Clean Overlapping Multi-Part Base (`bloodwing_moth_master.png`):
   - `tail_whip`, `tail_base`: green-defringed, seamless bridge behind the coiled hook,
     and >=32px rounded banded-chitin joint overlaps into `tail_base` & `torso_fur`.
   - `wing_left`, `wing_right`: clean idle wings with synthesized dry-brush mauve/burgundy
     shoulder root overlaps strictly behind original master wings.
   - `torso_fur`, `ruff_l`, `ruff_r`, `chin_jaw`: 100% wing-leak-free torso with
     cleaned chin stitch behind `chin_jaw`, clean deep `#2a0e0a` eye cavities, and
     separated overlapping shoulder ruffs (`ruff_l`, `ruff_r`).
   - `eye_slit_l`, `eye_slit_ur`, `eye_slit_low` (+ `_glow`): clean dark-backed red eye clusters.
   - `eyelid_l`, `eyelid_ur`, `eyelid_low`: real surrounding russet fur cloned & inpainted
     directly from `torso_fur` with feathered 5-6px seamless boundary + ONE subtle curved
     dark-brown closed-eyelid fold line (0 sticker outlines, 0 eyeball squashing).

2. Hand-Painted Gothic Vampire Bat-Cloak (`moth_cloak.png` + `moth_cloak_eye_glow.png`):
   - Extracted directly from approved `art_edits_raw/rgba/moth_cloak.png` (defringed &
     chroma-cleaned), cleanly removing the upper/back brown tail segments so live
     branch-pinned `tail_whip` & `tail_base` emerge naturally from behind the shaggy
     russet fur crest while keeping the full crest, glaring crimson eyes, upturned gothic
     burgundy cloak collar, folded mauve/burgundy bat-wings, and hand-painted bone-ivory
     silk cords intact as ONE cohesive `moth_cloak` part + exact-aligned additive
     `moth_cloak_eye_glow`.

3. Hand-Painted Crescent Razor Scythe Wings (`razor_wing_l.png`, `razor_wing_r.png`):
   - Extracted directly from approved 1:1 registered `art_edits_raw/rgba/moth_razor.png`
     (defringed & chroma-cleaned) with smooth dark-burgundy/mauve dry-brush shoulder root
     extensions ~32px inward behind `torso_fur` & `ruff_l/r` (zero fur bleed, zero vector
     triangles).

4. Hand-Painted Collapsed Floor Corpse (`moth_die.png`):
   - Extracted directly from approved `art_edits_raw/rgba/moth_die.png` (defringed &
     chroma-cleaned), Lanczos-scaled so the slumped russet body girth matches
     `bloodwing_moth_master.png` 1:1, centered around `x = 450` in master coordinates.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
MASTER_PATH = ROOT / 'source_assets/monsters/bloodwing_moth/bloodwing_moth_master.png'
ART_RGBA_DIR = HERE / 'art_edits_raw/rgba'
CLOAK_ART_PATH = ART_RGBA_DIR / 'moth_cloak.png'
RAZOR_ART_PATH = ART_RGBA_DIR / 'moth_razor.png'
DIE_ART_PATH = ART_RGBA_DIR / 'moth_die.png'

PARTS_DIR = HERE / 'parts/bloodwing_moth'
OUT_DIR = HERE / 'out/bloodwing_moth'

DEFAULT_SCRATCH_CANDIDATES = [
    Path(r'C:\Users\adner\.gemini\antigravity\brain\c7d5368e-6bbd-4640-b440-4b4cae0a1e48\scratch'),
    Path(r'C:\Users\adner\.gemini\antigravity\brain\fe2c5fc3-eb4f-4cd9-9424-47981f8aa14f\scratch'),
    OUT_DIR,
]

CANVAS_W = 896
CANVAS_H = 1200


# ==============================================================================
# GEOMETRY, SPLINE & IMAGE CLEANUP UTILITIES
# ==============================================================================
def poly_mask(h: int, w: int, pts: list[tuple[float, float]]) -> np.ndarray:
    m = np.zeros((h, w), dtype=np.uint8)
    arr = np.array(pts, dtype=np.int32).reshape((-1, 1, 2))
    cv2.fillPoly(m, [arr], 255)
    return m > 0


def keep_main_cc(mask_bool: np.ndarray) -> np.ndarray:
    n, labels, stats, _ = cv2.connectedComponentsWithStats(mask_bool.astype(np.uint8))
    if n <= 1:
        return mask_bool
    best = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    return labels == best


def keep_ccs_above(mask_bool: np.ndarray, min_area: int) -> np.ndarray:
    n, labels, stats, _ = cv2.connectedComponentsWithStats(mask_bool.astype(np.uint8))
    out = np.zeros_like(mask_bool)
    for ci in range(1, n):
        if stats[ci, cv2.CC_STAT_AREA] >= min_area:
            out |= (labels == ci)
    return out


def catmull_rom_chain(
    pts: list[tuple[float, float]],
    closed: bool = False,
    samples_per_seg: int = 16,
    sharp_indices: set[int] | None = None,
) -> np.ndarray:
    """Evaluate a smooth 2D spline through control points, preserving sharp corners where marked."""
    p = np.asarray(pts, dtype=np.float64)
    n = len(p)
    sharp = sharp_indices or set()
    out: list[np.ndarray] = []
    segs = n if closed else n - 1
    for i in range(segs):
        p1 = p[i]
        p2 = p[(i + 1) % n]
        if i in sharp or ((i + 1) % n) in sharp:
            p0 = p1 if i in sharp else p[(i - 1) % n] if closed else (p[max(0, i - 1)] if i > 0 else 2 * p1 - p2)
            p3 = p2 if ((i + 1) % n) in sharp else p[(i + 2) % n] if closed else (p[min(n - 1, i + 2)] if i + 2 < n else 2 * p2 - p1)
        else:
            p0 = p[(i - 1) % n] if closed else (p[i - 1] if i > 0 else 2 * p1 - p2)
            p3 = p[(i + 2) % n] if closed else (p[i + 2] if i + 2 < n else 2 * p2 - p1)
        ts = np.linspace(0.0, 1.0, samples_per_seg, endpoint=False)
        t2 = ts * ts
        t3 = t2 * ts
        seg_pts = 0.5 * (
            (2.0 * p1)[None, :]
            + (-p0 + p2)[None, :] * ts[:, None]
            + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3)[None, :] * t2[:, None]
            + (-p0 + 3.0 * p1 - 3.0 * p2 + p3)[None, :] * t3[:, None]
        )
        out.append(seg_pts)
    if not closed:
        out.append(p[-1:])
    return np.vstack(out)


def signed_distance_poly(h: int, w: int, poly_pts: np.ndarray) -> np.ndarray:
    mask = np.zeros((h, w), dtype=np.uint8)
    arr = np.round(poly_pts).astype(np.int32).reshape((-1, 1, 2))
    cv2.fillPoly(mask, [arr], 255)
    dist_in = cv2.distanceTransform(mask, cv2.DIST_L2, cv2.DIST_MASK_PRECISE)
    dist_out = cv2.distanceTransform(255 - mask, cv2.DIST_L2, cv2.DIST_MASK_PRECISE)
    return dist_in - dist_out


def line_distance_field(h: int, w: int, polyline_pts: np.ndarray) -> np.ndarray:
    img = np.full((h, w), 255, dtype=np.uint8)
    pts = np.round(polyline_pts).astype(np.int32).reshape((-1, 1, 2))
    cv2.polylines(img, [pts], False, 0, thickness=1, lineType=cv2.LINE_8)
    return cv2.distanceTransform(img, cv2.DIST_L2, cv2.DIST_MASK_PRECISE)


def smoothstep(edge0: float | np.ndarray, edge1: float | np.ndarray, x: np.ndarray | float) -> np.ndarray | float:
    t = np.clip((x - edge0) / np.maximum(edge1 - edge0, 1e-6), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def make_fbm_noise(
    h: int,
    w: int,
    seed: int = 17,
    dir_angle_deg: float = 0.0,
    scales: tuple[tuple[int, float], ...] = ((14, 0.25), (36, 0.45), (78, 0.30)),
) -> np.ndarray:
    rng = np.random.default_rng(seed)
    acc = np.zeros((h, w), dtype=np.float32)
    for scale, weight in scales:
        gh, gw = max(4, h // scale), max(4, w // scale)
        grid = rng.normal(0.0, 1.0, size=(gh, gw)).astype(np.float32)
        up = cv2.resize(grid, (w, h), interpolation=cv2.INTER_CUBIC)
        acc += up * weight
    ksize = 13
    k = np.zeros((ksize, ksize), dtype=np.float32)
    k[ksize // 2, :] = 1.0 / ksize
    M = cv2.getRotationMatrix2D((ksize // 2, ksize // 2), dir_angle_deg, 1.0)
    k = cv2.warpAffine(k, M, (ksize, ksize))
    ks = float(k.sum())
    if ks > 1e-6:
        k /= ks
        acc = cv2.filter2D(acc, -1, k)
    std = float(np.std(acc)) + 1e-6
    return acc / std


def defringe_white_halo(rgba: np.ndarray) -> np.ndarray:
    """Remove semi-transparent pale white halos along outer alpha edges."""
    out = rgba.copy()
    al = out[..., 3]
    rgb = out[..., :3].astype(np.float32)
    lum = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    chroma = rgb.max(axis=2) - rgb.min(axis=2)
    solid = al >= 225
    near_edge = (cv2.dilate((~solid).astype(np.uint8), np.ones((7, 7), np.uint8)) > 0) & (al > 0)
    halo = near_edge & (al < 220) & (lum > 145) & (chroma < 42)
    if halo.any():
        known = solid.copy()
        col = rgb.copy()
        for _ in range(5):
            k = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
            s = cv2.blur(col * known[..., None], (3, 3))
            c = cv2.blur(known.astype(np.float32), (3, 3))
            new = k & (~known)
            col[new] = s[new] / np.maximum(c[new, None], 1e-6)
            known = k
        out[halo, :3] = np.clip(col[halo], 0, 255).astype(np.uint8)
        very_faint = halo & (al < 70)
        out[very_faint, 3] = (out[very_faint, 3].astype(np.float32) * 0.45).astype(np.uint8)
    return out


def clean_green_spill(rgba: np.ndarray, region_mask: np.ndarray | None = None) -> np.ndarray:
    """Inwardly replace residual chroma-key green rims with nearest solid warm interior color."""
    out = rgba.copy()
    al = out[..., 3] > 10
    r = out[..., 0].astype(np.int32)
    g = out[..., 1].astype(np.int32)
    b = out[..., 2].astype(np.int32)
    green = al & (g >= r - 4) & (g > b + 14) & (r < 145)
    if region_mask is not None:
        green &= region_mask
    if not green.any():
        return out
    known = al & (~green)
    col = out[..., :3].astype(np.float32)
    k_cur = known.copy()
    for _ in range(8):
        k_next = cv2.dilate(k_cur.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        new = k_next & (~k_cur) & green
        if not new.any():
            break
        s = cv2.blur(col * k_cur[..., None], (3, 3))
        c = cv2.blur(k_cur.astype(np.float32), (3, 3))
        col[new] = s[new] / np.maximum(c[new, None], 1e-6)
        k_cur |= new
    out[green, :3] = np.clip(col[green], 0, 255).astype(np.uint8)
    still_g = green & (out[..., 1].astype(np.int32) >= out[..., 0].astype(np.int32))
    if still_g.any():
        out[still_g, 0] = np.clip(out[still_g, 0].astype(np.int32) + 24, 0, 255).astype(np.uint8)
        out[still_g, 1] = np.clip(out[still_g, 1].astype(np.int32) - 22, 0, 255).astype(np.uint8)
    return out


def clean_art_rgba(rgba: np.ndarray) -> np.ndarray:
    """Full halo + chroma-green cleanup for raw RGBA artwork."""
    return clean_green_spill(defringe_white_halo(rgba))


def composite_over(fg: np.ndarray, bg: np.ndarray) -> np.ndarray:
    """Standard Porter-Duff alpha-over compositing (`fg` over `bg`)."""
    a_f = fg[..., 3:4].astype(np.float32) / 255.0
    a_b = bg[..., 3:4].astype(np.float32) / 255.0
    oa = a_f + a_b * (1.0 - a_f)
    orgb = (fg[..., :3].astype(np.float32) * a_f + bg[..., :3].astype(np.float32) * a_b * (1.0 - a_f)) / np.maximum(oa, 1e-6)
    out = np.zeros_like(fg)
    out[..., :3] = np.clip(orgb, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(oa[..., 0] * 255.0, 0, 255).astype(np.uint8)
    return out


def make_eye_glow(
    eye_rgba: np.ndarray,
    tint: tuple[float, float, float] = (1.0, 0.22, 0.16),
    region_mask: np.ndarray | None = None,
) -> np.ndarray:
    """Generate soft additive crimson glow strictly from glowing red eye orbs."""
    H, W = eye_rgba.shape[:2]
    al = eye_rgba[..., 3].astype(np.float32) / 255.0
    r = eye_rgba[..., 0].astype(np.float32) / 255.0
    g = eye_rgba[..., 1].astype(np.float32) / 255.0
    b = eye_rgba[..., 2].astype(np.float32) / 255.0
    # Emit glow only from saturated crimson orbs & their tiny specular pips
    red_energy = np.clip((r - g * 0.92 - 0.18) / 0.40, 0.0, 1.0)
    spec_energy = np.clip((r - 0.72) / 0.25, 0.0, 1.0) * np.clip((g - 0.55) / 0.30, 0.0, 1.0) * (1.0 - np.clip((b - r + 0.15) * 4.0, 0.0, 1.0))
    energy = al * np.maximum(red_energy, spec_energy * 0.85)
    if region_mask is not None:
        energy *= region_mask.astype(np.float32)
    g1 = cv2.GaussianBlur(energy, (0, 0), 6.0)
    g2 = cv2.GaussianBlur(energy, (0, 0), 17.0)
    glow = np.clip(g1 * 0.85 + g2 * 0.68, 0.0, 1.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = np.clip(tint[0] * 255.0, 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(tint[1] * 255.0, 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(tint[2] * 255.0, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(glow * 255.0, 0, 255).astype(np.uint8)
    return out


def crop_and_save(
    part_rgba: np.ndarray,
    dest_dir: Path,
    name: str,
    pad: int = 4,
    offset_xy: tuple[int, int] = (0, 0),
) -> dict:
    H, W = part_rgba.shape[:2]
    ys, xs = np.where(part_rgba[..., 3] > 2)
    if len(xs) == 0:
        raise ValueError(f'Empty part {dest_dir.name}/{name}!')
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(W, int(xs.max()) + 1 + pad)
    y1 = min(H, int(ys.max()) + 1 + pad)
    sub = part_rgba[y0:y1, x0:x1]
    out_path = dest_dir / f'{name}.png'
    out_path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(sub).save(out_path)
    return {'x': x0 + offset_xy[0], 'y': y0 + offset_xy[1], 'w': x1 - x0, 'h': y1 - y0}


# ==============================================================================
# MASTER TEXTURE BANK & SHOULDER ROOT OVERLAP PAINTER
# ==============================================================================
class MothPaletteBank:
    """Samples authentic dry-brush gouache residuals & exact tones from master artwork."""

    @staticmethod
    def _tile_residual(patch_rgb: np.ndarray, blur_k: int, out_h: int, out_w: int) -> np.ndarray:
        smooth = cv2.GaussianBlur(patch_rgb, (blur_k, blur_k), 0)
        delta = patch_rgb - smooth
        ph, pw = delta.shape[:2]
        wy = np.hanning(ph + 2)[1:-1, None, None].astype(np.float32) ** 0.45
        wx = np.hanning(pw + 2)[None, 1:-1, None].astype(np.float32) ** 0.45
        delta_w = delta * (wy * wx)
        top = np.concatenate([delta_w, delta_w[:, ::-1, :]], axis=1)
        tile = np.concatenate([top, top[::-1, :, :]], axis=0)
        th, tw = tile.shape[:2]
        return np.tile(tile, ((out_h // th) + 2, (out_w // tw) + 2, 1))[:out_h, :out_w]

    def __init__(self, master_rgba: np.ndarray):
        H, W = master_rgba.shape[:2]
        patch_m = master_rgba[475:595, 170:250, :3].astype(np.float32)
        self.mauve_grain = self._tile_residual(patch_m, 13, H, W)
        patch_b = master_rgba[315:410, 95:175, :3].astype(np.float32)
        self.burg_grain = self._tile_residual(patch_b, 15, H, W)

        self.burg_dark = np.array([72.0, 26.0, 31.0], dtype=np.float32)
        self.burg_mid = np.array([84.0, 31.0, 36.0], dtype=np.float32)
        self.contour_dark = np.array([54.0, 19.0, 23.0], dtype=np.float32)
        self.mauve_mid = np.array([148.0, 84.0, 85.0], dtype=np.float32)


def paint_shoulder_root_overlap(
    bank: MothPaletteBank,
    outer_pts: np.ndarray,
    inner_pts: np.ndarray,
    seed: int = 23,
    brush_angle: float = 70.0,
) -> np.ndarray:
    """Paint a smooth dry-brush burgundy/mauve shoulder root strictly hidden behind `torso_fur`."""
    H, W = CANVAS_H, CANVAS_W
    pad = 24
    x0 = max(0, int(np.floor(outer_pts[:, 0].min())) - pad)
    y0 = max(0, int(np.floor(outer_pts[:, 1].min())) - pad)
    x1 = min(W, int(np.ceil(outer_pts[:, 0].max())) + pad)
    y1 = min(H, int(np.ceil(outer_pts[:, 1].max())) + pad)
    rw, rh = x1 - x0, y1 - y0
    off = np.array([x0, y0], dtype=np.float64)

    sdf_out = signed_distance_poly(rh, rw, outer_pts - off)
    sdf_in = signed_distance_poly(rh, rw, inner_pts - off)
    fbm_fine = make_fbm_noise(rh, rw, seed=seed, dir_angle_deg=brush_angle, scales=((10, 0.35), (26, 0.45), (56, 0.20)))
    fbm_broad = make_fbm_noise(rh, rw, seed=seed + 101, dir_angle_deg=brush_angle - 12.0, scales=((22, 0.45), (56, 0.55)))

    mauve_g = bank.mauve_grain[y0:y1, x0:x1]
    burg_g = bank.burg_grain[y0:y1, x0:x1]

    rgb = (
        bank.burg_mid[None, None, :]
        + burg_g * 0.72
        + fbm_fine[..., None] * np.array([1.6, 0.9, 1.0], dtype=np.float32)
    )
    in_w = smoothstep(-3.0, 4.5, sdf_in + fbm_fine * 2.0 + fbm_broad * 1.5)
    mauve_col = (
        bank.mauve_mid[None, None, :]
        + mauve_g * 0.72
        + fbm_fine[..., None] * np.array([2.0, 1.3, 1.3], dtype=np.float32)
        + fbm_broad[..., None] * np.array([2.8, 1.6, 1.6], dtype=np.float32)
    )
    rgb = rgb * (1.0 - in_w[..., None]) + mauve_col * in_w[..., None]

    # Thin darker local perimeter contour
    cw = 2.0 + 0.35 * np.clip(fbm_fine, -1.0, 1.0)
    contour_w = smoothstep(-0.8, 0.8, sdf_out) * (1.0 - smoothstep(cw - 0.8, cw + 0.8, sdf_out))
    rgb = rgb * (1.0 - 0.80 * contour_w[..., None]) + bank.contour_dark[None, None, :] * (0.80 * contour_w[..., None])

    alpha = smoothstep(-0.9, 0.9, sdf_out)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[y0:y1, x0:x1, :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    out[y0:y1, x0:x1, 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    return out


# ==============================================================================
# 1. CLEAN OVERLAPPING MULTI-PART BASE + REAL-FUR BLENDED EYELIDS
# ==============================================================================
def build_base_parts(raw_master: np.ndarray, bank: MothPaletteBank) -> dict[str, np.ndarray]:
    im = defringe_white_halo(raw_master)
    H, W = im.shape[:2]

    # 1a) Clean stray grey-blue speck on upper fur tuft & background hole between tail & right wing
    speck_mask = np.zeros((H, W), dtype=np.uint8)
    cv2.fillPoly(speck_mask, [np.array([[476, 626], [488, 634], [492, 668], [480, 672], [474, 650]], np.int32)], 255)
    im[..., :3] = cv2.inpaint(im[..., :3], speck_mask, 8, cv2.INPAINT_TELEA)

    hole_poly = poly_mask(H, W, [(497, 427), (526, 456), (511, 480), (496, 444)])
    hole_soft = cv2.GaussianBlur(hole_poly.astype(np.float32), (3, 3), 0)
    im[..., 3] = np.clip(im[..., 3].astype(np.float32) * (1.0 - hole_soft), 0, 255).astype(np.uint8)

    # 1b) Remove all green chroma spill across entire sprite
    im = clean_green_spill(im)

    al = im[..., 3] > 10
    r, g, b = im[..., 0].astype(np.int32), im[..., 1].astype(np.int32), im[..., 2].astype(np.int32)
    hsv = cv2.cvtColor(im[..., :3], cv2.COLOR_RGB2HSV)
    yy, xx = np.mgrid[0:H, 0:W]

    # Color masks separating burgundy/rose wings vs warm tawny fur vs chestnut tail
    is_wing_col = al & ((g - b <= 10) | (b >= g - 3) | (hsv[..., 0] >= 145)) & ~((r > 175) & (g > 150) & (b > 130))
    is_wing_col_upper = is_wing_col | (al & (yy < 650) & (xx > 475) & (g - b <= 16) & ((r - g) >= 44))

    left_wing_zone = poly_mask(H, W, [
        (40, 230), (270, 230), (405, 455), (368, 560), (305, 650),
        (274, 765), (278, 925), (170, 930), (40, 740),
    ])
    right_wing_zone = poly_mask(H, W, [
        (528, 455), (675, 230), (860, 230), (860, 740), (710, 940),
        (595, 925), (620, 778), (560, 675), (528, 525),
    ])
    left_wing_core = poly_mask(H, W, [
        (40, 230), (260, 230), (360, 425), (275, 555), (235, 725), (205, 860), (40, 760),
    ])
    right_wing_core = poly_mask(H, W, [
        (685, 255), (860, 255), (860, 760), (690, 860), (645, 690), (608, 515), (618, 420),
    ])
    tail_zone = poly_mask(H, W, [
        (340, 25), (670, 25), (670, 395), (570, 445), (525, 535),
        (455, 585), (370, 520), (340, 390),
    ])
    is_tawny_fur_crest = (r > 102) & (g > 48) & (g - b >= 16) & (yy > 415)
    in_upper_tail_corridor = (yy < (488.0 - (xx - 540.0) * 1.15)) & (xx < 635) & (g - b >= 6)

    wing_l_mask = keep_main_cc(al & (left_wing_core | (left_wing_zone & is_wing_col)))
    raw_wing_r = al & (right_wing_core | (right_wing_zone & is_wing_col_upper)) & (~in_upper_tail_corridor) & (~is_tawny_fur_crest)
    wing_r_mask = keep_ccs_above(raw_wing_r, 120)

    tail_all = keep_main_cc(al & tail_zone & (~wing_l_mask) & (~wing_r_mask) & (~is_tawny_fur_crest))

    # Separate tail_whip vs tail_base smoothly along natural coil arc (zero horizontal step!)
    thick_coil_poly = poly_mask(H, W, [
        (360, 232), (534, 232), (562, 260), (558, 304), (522, 336),
        (524, 425), (522, 585), (360, 585),
    ])
    tail_whip_mask = keep_main_cc(tail_all & (~thick_coil_poly) & (yy < 392))
    tail_base_mask = keep_main_cc(tail_all & (~tail_whip_mask) & (~is_wing_col))

    parts: dict[str, np.ndarray] = {}

    # --------------------------------------------------------------------------
    # 1c) `tail_whip`: Seamless bridge behind curled tail hook + >=32px banded overlap
    # --------------------------------------------------------------------------
    whip_im = np.zeros_like(im)
    whip_im[tail_whip_mask] = im[tail_whip_mask]

    whip_bridge_center = catmull_rom_chain([
        (542.0, 178.0), (566.0, 224.0), (592.0, 274.0), (602.0, 318.0),
        (566.0, 348.0), (518.0, 358.0), (476.0, 360.0),
    ], closed=False, samples_per_seg=14)
    bridge_canvas = np.zeros((H, W, 4), dtype=np.uint8)
    fbm_t = make_fbm_noise(H, W, seed=71, dir_angle_deg=25.0)
    t_vals = np.linspace(0.0, 1.0, len(whip_bridge_center))
    zone_bridge = poly_mask(H, W, [(450, 165), (632, 165), (636, 395), (450, 395)])
    by, bx = np.where(zone_bridge)
    pts_b = np.stack([bx, by], axis=1).astype(np.float64)
    diffs = pts_b[:, None, :] - whip_bridge_center[None, :, :]
    d2 = np.sum(diffs * diffs, axis=2)
    idx_near = np.argmin(d2, axis=1)
    dist_near = np.sqrt(d2[np.arange(len(pts_b)), idx_near])
    u_near = t_vals[idx_near]
    half_w = 14.5 + 5.0 * u_near
    in_gap = (by >= 190) & (by <= 300) & (bx >= 522) & (bx <= 616)
    in_root = u_near >= 0.60
    fill_flag = (in_gap | in_root) & (dist_near <= half_w + 1.2)
    if fill_flag.any():
        fx, fy = bx[fill_flag], by[fill_flag]
        fd = dist_near[fill_flag]
        fw = half_w[fill_flag]
        fu = u_near[fill_flag]
        ring = np.exp(-(((fu - 0.14) % 0.22 - 0.11) / 0.024) ** 2)
        radial_shade = np.clip(fd / np.maximum(fw, 1.0), 0.0, 1.0)
        base_col = np.array([86.0, 54.0, 35.0], dtype=np.float32)
        hi_col = np.array([104.0, 64.0, 42.0], dtype=np.float32)
        dark_band = np.array([48.0, 29.0, 19.0], dtype=np.float32)
        c_mix = hi_col * (1.0 - 0.55 * radial_shade[:, None]) + base_col * (0.55 * radial_shade[:, None])
        c_mix = c_mix * (1.0 - 0.65 * ring[:, None]) + dark_band * (0.65 * ring[:, None])
        c_mix += fbm_t[fy, fx, None] * np.array([3.5, 2.2, 1.6], dtype=np.float32)
        rim_w = smoothstep(fw - 2.6, fw - 0.6, fd)
        c_mix = c_mix * (1.0 - 0.80 * rim_w[:, None]) + dark_band * (0.80 * rim_w[:, None])
        aa = 1.0 - smoothstep(fw - 0.8, fw + 0.9, fd)
        bridge_canvas[fy, fx, :3] = np.clip(c_mix, 0, 255).astype(np.uint8)
        bridge_canvas[fy, fx, 3] = np.clip(aa * 255.0, 0, 255).astype(np.uint8)

    parts['tail_whip'] = composite_over(whip_im, bridge_canvas)

    # --------------------------------------------------------------------------
    # 1d) `tail_base`: Extended rounded banded socket (>=45px overlap into torso_fur)
    # --------------------------------------------------------------------------
    tbase_im = np.zeros_like(im)
    tbase_im[tail_base_mask] = im[tail_base_mask]

    socket_poly = catmull_rom_chain([
        (398.0, 470.0), (508.0, 470.0), (512.0, 565.0),
        (492.0, 628.0), (455.0, 642.0), (416.0, 626.0), (396.0, 560.0),
    ], closed=True, samples_per_seg=14)
    sdf_sock = signed_distance_poly(H, W, socket_poly)
    sock_canvas = np.zeros((H, W, 4), dtype=np.uint8)
    sy_idx, sx_idx = np.where(sdf_sock > -1.2)
    if len(sy_idx):
        band_y = (sy_idx - 485.0) - 0.0028 * ((sx_idx - 455.0) ** 2)
        band_ring = np.exp(-(((band_y % 48.0) - 24.0) / 4.2) ** 2)
        x_shade = np.clip(np.abs(sx_idx - 455.0) / 56.0, 0.0, 1.0)
        c_mid = np.array([86.0, 53.0, 34.0], dtype=np.float32)
        c_hi = np.array([104.0, 64.0, 42.0], dtype=np.float32)
        c_band = np.array([46.0, 28.0, 18.0], dtype=np.float32)
        col = c_hi * (1.0 - 0.45 * x_shade[:, None]) + c_mid * (0.45 * x_shade[:, None])
        col = col * (1.0 - 0.62 * band_ring[:, None]) + c_band * (0.62 * band_ring[:, None])
        col += fbm_t[sy_idx, sx_idx, None] * np.array([3.5, 2.0, 1.5], dtype=np.float32)
        d_s = sdf_sock[sy_idx, sx_idx]
        rim = smoothstep(-0.8, 0.8, d_s) * (1.0 - smoothstep(1.6, 3.0, d_s))
        col = col * (1.0 - 0.80 * rim[:, None]) + c_band * (0.80 * rim[:, None])
        aa = smoothstep(-0.9, 0.9, d_s)
        sock_canvas[sy_idx, sx_idx, :3] = np.clip(col, 0, 255).astype(np.uint8)
        sock_canvas[sy_idx, sx_idx, 3] = np.clip(aa * 255.0, 0, 255).astype(np.uint8)

    parts['tail_base'] = composite_over(tbase_im, sock_canvas)

    # --------------------------------------------------------------------------
    # 1e) `wing_left` & `wing_right`: Clean idle wings with real dry-brush root overlaps
    # --------------------------------------------------------------------------
    def extend_wing_root(
        src_im: np.ndarray,
        mask: np.ndarray,
        root_pts: list[tuple[float, float]],
        inner_root_pts: list[tuple[float, float]],
        seed: int,
    ) -> np.ndarray:
        base_im = np.zeros_like(src_im)
        base_im[mask] = src_im[mask]
        outer_c = catmull_rom_chain(root_pts, closed=True, samples_per_seg=14)
        inner_c = catmull_rom_chain(inner_root_pts, closed=True, samples_per_seg=14)
        root_painted = paint_shoulder_root_overlap(bank, outer_c, inner_c, seed=seed, brush_angle=70.0)
        return composite_over(base_im, root_painted)

    parts['wing_left'] = extend_wing_root(
        im,
        wing_l_mask,
        root_pts=[(275, 495), (370, 535), (392, 650), (368, 800), (268, 882), (222, 825), (236, 610)],
        inner_root_pts=[(258, 522), (334, 562), (348, 665), (326, 780), (254, 838), (236, 710)],
        seed=23,
    )
    parts['wing_right'] = extend_wing_root(
        im,
        wing_r_mask,
        root_pts=[(612, 495), (526, 540), (506, 650), (526, 805), (618, 886), (664, 825), (644, 610)],
        inner_root_pts=[(625, 522), (556, 564), (542, 665), (566, 782), (632, 842), (650, 710)],
        seed=29,
    )

    # --------------------------------------------------------------------------
    # 1f) Clean `torso_fur` & remove ivory chin stitch FIRST (so eyelids clone pure fur!)
    # --------------------------------------------------------------------------
    torso_mask = al & (~wing_l_mask) & (~wing_r_mask) & (~tail_all)
    upper_wing_wedge = (yy < 665) & (xx > 455) & ((b >= g - 2) | (g - b <= 10)) & (r >= 68)
    torso_mask &= (~upper_wing_wedge)
    torso_u8 = cv2.morphologyEx(torso_mask.astype(np.uint8) * 255, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    torso_mask = keep_main_cc((torso_u8 > 127) & al & (~wing_l_mask) & (~wing_r_mask) & (~tail_all) & (~upper_wing_wedge))

    torso_clean = np.zeros_like(im)
    torso_clean[torso_mask] = im[torso_mask]

    # Clean residual rose/mauve wing pigment bleeding inside upper/right fur tufts
    wing_bleed = torso_mask & (yy < 795) & (xx > 455) & ((g - b <= 16) | (b >= g - 2)) & ~((r < 75) & (g < 45))
    if wing_bleed.any():
        good_fur = torso_mask & (~wing_bleed) & (g - b >= 16)
        col_tf = torso_clean[..., :3].astype(np.float32)
        k_cur = good_fur.copy()
        for _ in range(18):
            k_next = cv2.dilate(k_cur.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
            new = k_next & (~k_cur) & wing_bleed
            if not new.any():
                break
            s = cv2.blur(col_tf * k_cur[..., None], (5, 5))
            c = cv2.blur(k_cur.astype(np.float32), (5, 5))
            col_tf[new] = s[new] / np.maximum(c[new, None], 1e-6)
            k_cur |= new
        torso_clean[wing_bleed, :3] = np.clip(col_tf[wing_bleed], 0, 255).astype(np.uint8)

    # Extract `chin_jaw` cleanly BEFORE inpainting out the ivory chin stitch on `torso_clean`
    chin_poly = poly_mask(H, W, [(412, 1048), (464, 1048), (464, 1138), (412, 1138)])
    chin_m = chin_poly & torso_mask
    chin_a = cv2.GaussianBlur(chin_m.astype(np.float32), (11, 11), 0)
    chin_im = np.zeros_like(im)
    chin_im[..., :3] = torso_clean[..., :3]
    chin_im[..., 3] = np.clip(np.minimum(torso_clean[..., 3].astype(np.float32), chin_a * 255.0), 0, 255).astype(np.uint8)
    parts['chin_jaw'] = chin_im

    stitch_px = (yy > 1038) & (xx >= 412) & (xx <= 466) & (r > 135) & (g > 110) & (b > 85)
    stitch_dil = cv2.dilate(stitch_px.astype(np.uint8), np.ones((7, 7), np.uint8))
    torso_clean[..., :3] = cv2.inpaint(torso_clean[..., :3], stitch_dil * 255, 7, cv2.INPAINT_TELEA)

    # --------------------------------------------------------------------------
    # 1g) Clean Eye Slits (`eye_slit_*` + `_glow`) & Seamless Real-Fur Eyelids (`eyelid_*`)
    # --------------------------------------------------------------------------
    slit_l_poly = poly_mask(H, W, [(282, 858), (345, 816), (426, 840), (394, 908), (294, 918)])
    slit_ur_poly = poly_mask(H, W, [(412, 740), (524, 758), (596, 865), (572, 916), (482, 878), (412, 778)])
    slit_low_poly = poly_mask(H, W, [(288, 944), (415, 910), (572, 944), (540, 1032), (435, 1064), (332, 1032)])

    # Exact pixel-true eye cavity & crimson orb detectors (STRICTLY excludes warm russet fur `g - b >= 20`!)
    is_cavity_dark = al & (r < 68) & (g < 34) & (b < 26)
    is_crimson_orb = al & (r > 72) & (g < 56) & (r - g >= 52) & (g - b <= 19)
    is_spec_dot = al & (r > 175) & (g > 135) & (b > 105)
    # Specular white-cream pips count ONLY when surrounded by crimson orb / dark cavity
    near_eye_core = cv2.dilate((is_cavity_dark | is_crimson_orb).astype(np.uint8), np.ones((19, 19), np.uint8)) > 0
    is_red_orb = is_crimson_orb | (is_spec_dot & near_eye_core)
    is_slit_interior = is_cavity_dark | is_red_orb

    cavity_col = np.array([42.0, 14.0, 10.0], dtype=np.float32)  # #2a0e0a matching master eye socket
    all_cavity_mask = np.zeros((H, W), dtype=bool)
    eye_cav_masks: dict[str, np.ndarray] = {}
    eye_orb_masks: dict[str, np.ndarray] = {}

    eye_defs = [
        (
            'eye_slit_l', 'eye_slit_l_glow', 'eyelid_l', slit_l_poly,
            [(298.0, 900.0), (332.0, 878.0), (370.0, 862.0), (404.0, 858.0)],
            2.1,
        ),
        (
            'eye_slit_ur', 'eye_slit_ur_glow', 'eyelid_ur', slit_ur_poly,
            [(430.0, 760.0), (476.0, 804.0), (526.0, 848.0), (576.0, 888.0)],
            2.3,
        ),
        (
            'eye_slit_low', 'eye_slit_low_glow', 'eyelid_low', slit_low_poly,
            [(308.0, 962.0), (374.0, 982.0), (446.0, 986.0), (508.0, 978.0), (554.0, 962.0)],
            2.6,
        ),
    ]

    # Pass 1: extract exact organic almond eye cavity masks (zero polygon clipping!)
    for key_e, _kg, _kl, spoly, _cp, _cw in eye_defs:
        orb_m = is_red_orb & spoly
        orb_m = (cv2.morphologyEx(orb_m.astype(np.uint8) * 255, cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8)) > 127) & spoly
        cav_m = (is_slit_interior & spoly) | orb_m
        cav_m = (cv2.morphologyEx(cav_m.astype(np.uint8) * 255, cv2.MORPH_CLOSE, np.ones((11, 11), np.uint8)) > 127) & spoly
        cav_m = keep_main_cc(cav_m)
        # Fill any internal holes inside the almond eye opening
        cnts, _ = cv2.findContours(cav_m.astype(np.uint8), cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
        filled_cav = np.zeros((H, W), dtype=np.uint8)
        cv2.drawContours(filled_cav, cnts, -1, 255, thickness=-1)
        cav_exact = (filled_cav > 127) & spoly
        eye_cav_masks[key_e] = cav_exact
        eye_orb_masks[key_e] = orb_m & cav_exact
        all_cavity_mask |= cav_exact

    # Build pure-fur reference canvas (all 3 eye cavities inpainted away cleanly using surrounding russet fur!)
    all_cav_dil = cv2.dilate(all_cavity_mask.astype(np.uint8) * 255, np.ones((9, 9), np.uint8))
    fur_patch = torso_clean[635:735, 360:460, :3].astype(np.float32)
    fur_grain = bank._tile_residual(fur_patch, 9, H, W)
    fbm_lash = make_fbm_noise(H, W, seed=53, dir_angle_deg=15.0, scales=((6, 0.55), (16, 0.45)))

    # Pass 2: build razor-clean `eye_slit_*` + `_glow` AND 100% seamless real-fur `eyelid_*`
    for key_e, key_g, key_lid, _spoly, crease_pts, crease_w in eye_defs:
        cav_exact = eye_cav_masks[key_e]
        orb_m = eye_orb_masks[key_e]

        # Crisp organic eye_slit matching master 1:1 (stays strictly inside the almond opening!)
        eim = np.zeros((H, W, 4), dtype=np.uint8)
        cav_soft = cv2.GaussianBlur(cav_exact.astype(np.float32), (3, 3), 0)
        eim[..., :3] = torso_clean[..., :3]
        # Cleanly mask out any stray edge pixels using soft organic cavity alpha
        eim[..., 3] = np.clip(cav_soft * 255.0, 0, 255).astype(np.uint8)
        parts[key_e] = eim
        parts[key_g] = make_eye_glow(eim, (1.0, 0.22, 0.16))

        # Seamless Real-Fur Eyelid: inpaint using ALL-cavity mask so adjacent eye sockets never bleed in!
        ys_c, xs_c = np.where(cav_exact)
        rx0, ry0 = max(0, int(xs_c.min()) - 48), max(0, int(ys_c.min()) - 48)
        rx1, ry1 = min(W, int(xs_c.max()) + 48), min(H, int(ys_c.max()) + 48)
        roi_rgb = torso_clean[ry0:ry1, rx0:rx1, :3].copy()
        roi_inp = all_cav_dil[ry0:ry1, rx0:rx1]

        in_ns = cv2.inpaint(roi_rgb, roi_inp, 11, cv2.INPAINT_NS).astype(np.float32)
        in_tl = cv2.inpaint(roi_rgb, roi_inp, 11, cv2.INPAINT_TELEA).astype(np.float32)
        filled = 0.55 * in_ns + 0.45 * in_tl

        # Restore tactile russet fur brushstroke texture ONLY inside the inpainted opening
        inp_soft = cv2.GaussianBlur((roi_inp > 0).astype(np.float32), (9, 9), 0)
        filled += fur_grain[ry0:ry1, rx0:rx1] * (0.95 * inp_soft[..., None])

        # Paint ONE subtle organically-curved dark-brown closed-eyelid fold crease across the slit center
        curve = catmull_rom_chain(crease_pts, closed=False, samples_per_seg=18)
        curve_roi = curve - np.array([rx0, ry0], dtype=np.float64)
        rh, rw = ry1 - ry0, rx1 - rx0
        ry_g, rx_g = np.mgrid[0:rh, 0:rw].astype(np.float64)
        pts_grid = np.stack([rx_g, ry_g], axis=-1).reshape(-1, 2)
        d2_c = np.sum((pts_grid[:, None, :] - curve_roi[None, :, :]) ** 2, axis=2)
        idx_c = np.argmin(d2_c, axis=1)
        dist_c = np.sqrt(d2_c[np.arange(len(pts_grid)), idx_c]).reshape(rh, rw)
        u_c = (idx_c.astype(np.float64) / max(len(curve_roi) - 1, 1)).reshape(rh, rw)

        tang = np.gradient(curve_roi, axis=0)
        tang /= np.maximum(np.linalg.norm(tang, axis=1, keepdims=True), 1e-6)
        rel = pts_grid - curve_roi[idx_c]
        near_t = tang[idx_c]
        signed_n = (rel[:, 0] * (-near_t[:, 1]) + rel[:, 1] * near_t[:, 0]).reshape(rh, rw)

        end_taper = np.sin(np.clip(u_c, 0.0, 1.0) * np.pi) ** 0.65
        w_eff = np.maximum(0.9, crease_w * (0.45 + 0.72 * end_taper))
        noise_w = fbm_lash[ry0:ry1, rx0:rx1] * 0.28

        lash_col = np.array([44.0, 19.0, 12.0], dtype=np.float32)       # warm dark umber closed fold
        brow_sh_col = np.array([82.0, 38.0, 21.0], dtype=np.float32)    # soft russet lid fold shadow
        crease_core = np.exp(-((dist_c + noise_w) / w_eff) ** 2) * end_taper * 0.90
        soft_fold = np.exp(-((dist_c - 2.2) / (w_eff * 2.5)) ** 2) * end_taper * (signed_n < 0).astype(np.float32) * 0.28
        warm_ridge = np.exp(-((dist_c - 3.8) / (w_eff * 2.2)) ** 2) * end_taper * (signed_n > 0).astype(np.float32) * 0.14

        filled = filled * (1.0 - soft_fold[..., None]) + brow_sh_col[None, None, :] * soft_fold[..., None]
        filled = filled + warm_ridge[..., None] * np.array([22.0, 13.0, 7.0], dtype=np.float32)
        filled = filled * (1.0 - crease_core[..., None]) + lash_col[None, None, :] * crease_core[..., None]

        # Tight organic feather: 100% opaque over cavity + 3px, fading smoothly over next 5.5px into real torso_fur
        solid_lid = cv2.dilate(cav_exact[ry0:ry1, rx0:rx1].astype(np.uint8) * 255, np.ones((7, 7), np.uint8)) > 0
        dist_out_lid = cv2.distanceTransform((~solid_lid).astype(np.uint8), cv2.DIST_L2, cv2.DIST_MASK_PRECISE)
        feather_alpha = 1.0 - smoothstep(0.0, 5.5, dist_out_lid)
        torso_al_roi = torso_clean[ry0:ry1, rx0:rx1, 3].astype(np.float32) / 255.0
        lid_alpha = feather_alpha * torso_al_roi

        lid_im = np.zeros((H, W, 4), dtype=np.uint8)
        lid_im[ry0:ry1, rx0:rx1, :3] = np.clip(filled, 0, 255).astype(np.uint8)
        lid_im[ry0:ry1, rx0:rx1, 3] = np.clip(lid_alpha * 255.0, 0, 255).astype(np.uint8)
        parts[key_lid] = lid_im

    # --------------------------------------------------------------------------
    # 1h) Finalize `torso_fur`, `ruff_l`, `ruff_r` (with clean deep `#2a0e0a` eye cavities!)
    # --------------------------------------------------------------------------
    torso_im = torso_clean.copy()
    # Keep eye cavities cleanly painted inside exact organic opening (zero spillover onto fur rims!)
    cav_soft_tf = cv2.GaussianBlur(all_cavity_mask.astype(np.float32), (3, 3), 0)[..., None]
    torso_im[..., :3] = np.clip(
        torso_im[..., :3].astype(np.float32) * (1.0 - cav_soft_tf) + cavity_col * cav_soft_tf,
        0, 255,
    ).astype(np.uint8)

    # Separate clean overlapping shoulder fluff (`ruff_l`, `ruff_r`)
    ruff_l_poly = poly_mask(H, W, [(140, 615), (320, 635), (305, 770), (295, 935), (140, 955)])
    ruff_r_poly = poly_mask(H, W, [(562, 608), (725, 595), (725, 950), (585, 935), (574, 765)])

    def make_ruff(rpoly: np.ndarray, side: str) -> np.ndarray:
        rm = torso_mask & rpoly
        rm_closed = cv2.morphologyEx(rm.astype(np.uint8) * 255, cv2.MORPH_CLOSE, np.ones((11, 11), np.uint8)) > 127
        rm = keep_main_cc(rm_closed) & torso_mask & rpoly
        if side == 'l':
            inward_fade = 1.0 - smoothstep(262.0, 315.0, xx.astype(np.float32))
        else:
            inward_fade = smoothstep(566.0, 618.0, xx.astype(np.float32))
        rim_im = np.zeros_like(torso_im)
        rim_im[rm] = torso_im[rm]
        rim_im[..., 3] = np.clip(rim_im[..., 3].astype(np.float32) * inward_fade, 0, 255).astype(np.uint8)
        return rim_im

    parts['ruff_l'] = make_ruff(ruff_l_poly, 'l')
    parts['ruff_r'] = make_ruff(ruff_r_poly, 'r')

    # Trim protruding outer cheek tips smoothly off `torso_fur` behind `ruff_l/r`
    keep_l = smoothstep(225.0, 255.0, xx.astype(np.float32))
    keep_r = 1.0 - smoothstep(610.0, 642.0, xx.astype(np.float32))
    band_w = smoothstep(655.0, 685.0, yy.astype(np.float32)) * (1.0 - smoothstep(925.0, 958.0, yy.astype(np.float32)))
    shoulder_keep = (1.0 - band_w) + band_w * np.minimum(keep_l, keep_r)
    torso_im[..., 3] = np.clip(torso_im[..., 3].astype(np.float32) * shoulder_keep, 0, 255).astype(np.uint8)
    parts['torso_fur'] = torso_im

    return parts


# ==============================================================================
# 2. HAND-PAINTED VAMPIRE BAT-CLOAK (`moth_cloak` + `moth_cloak_eye_glow`)
# ==============================================================================
def build_cloak_parts() -> dict[str, np.ndarray]:
    """Slice approved hand-painted `moth_cloak.png` cleanly below the hanging tail.

    Removes ALL brown segmented tail pixels above/behind the shaggy russet fur crest
    so live articulated `tail_whip` & `tail_base` remain pinned to the branch and
    emerge seamlessly behind the fur crest. Preserves the ENTIRE dramatic russet crest,
    glaring upper crimson eyes, upturned gothic burgundy cloak collar, folded bat-wings,
    and bone-ivory silk cords as ONE pristine cohesive part + aligned eye glow!
    """
    raw = np.array(Image.open(CLOAK_ART_PATH).convert('RGBA'))
    im = clean_art_rgba(raw)
    H, W = im.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W]

    al = im[..., 3] > 10
    r = im[..., 0].astype(np.int32)
    g = im[..., 1].astype(np.int32)
    b = im[..., 2].astype(np.int32)

    # Identify exact zones in `moth_cloak.png`:
    # - Upper whip (y < 220): 100% tail
    # - Right tail coil arm (x > 555, y < 448): brown chitin curving down to right fur/collar
    # - Curled inner tail hook behind fur crest (x in 445..565, y in 262..342): dull brown chitin
    # Distinguish warm russet fur (`r >= 108` and `r - g >= 39`) & deep burgundy collar (`y >= 442` or `g - b <= 8`)
    # from dull brown tail chitin (`r < 118` and `r - g < 40` and `g - b >= 7`)!
    is_warm_fur = (r >= 106) & (r - g >= 38) & (g - b >= 14)
    is_collar_burg = (yy >= 446) & ((g - b <= 10) | ((r - g >= 30) & (b >= g - 12)))

    upper_tail_region = (yy < 222)
    tail_search_zone = poly_mask(H, W, [
        (430, 20), (680, 20), (680, 466), (590, 466),
        (560, 420), (542, 345), (470, 345), (430, 285),
    ])
    # Tail pixels inside tail_search_zone: anything that is NOT warm russet fur and NOT collar burgundy
    # (catches both brown chitin interior AND dark brown tail segment bands/contours!)
    tail_chitin = al & (upper_tail_region | (tail_search_zone & (~is_warm_fur) & (~is_collar_burg)))

    # Protect the shaggy fur crest core (left & center fur up to the top peak at (468, 218))
    fur_protect = poly_mask(H, W, [
        (300, 480), (320, 340), (410, 240), (470, 214), (474, 240),
        (458, 288), (478, 326), (518, 336), (546, 378), (576, 446),
        (595, 480),
    ])
    # Inside fur_protect, only remove dark tail bits if they lie strictly inside the curled hook window
    hook_window = poly_mask(H, W, [(458, 268), (562, 268), (562, 342), (485, 340), (458, 304)])
    tail_cand = (tail_chitin & (~fur_protect)) | (tail_chitin & hook_window)

    # Keep connected components of tail that connect to the upper tail or curled hook
    tail_mask = keep_ccs_above(tail_cand, 60)
    # Dilate slightly by 1px into dark tail outlines where tail touches empty space or crest seam
    # without eating into warm fur pixels
    tail_dil = (cv2.dilate(tail_mask.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0) & (~is_warm_fur) & (~is_collar_burg)
    tail_remove = tail_mask | (tail_dil & (tail_search_zone | upper_tail_region))

    cloak_keep = al & (~tail_remove)
    # Keep the single main cloak+crest connected component (eliminates any stray detached 2px speckles!)
    cloak_keep = keep_main_cc(cloak_keep)

    # Softly feather 1.5px along the cut edge where cloak fur meets removed tail
    cut_band = (cv2.dilate(tail_remove.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0) & cloak_keep
    cloak_im = np.zeros_like(im)
    cloak_im[cloak_keep] = im[cloak_keep]
    if cut_band.any():
        dist_cut = cv2.distanceTransform((~tail_remove).astype(np.uint8), cv2.DIST_L2, cv2.DIST_MASK_PRECISE)
        edge_a = smoothstep(0.5, 2.2, dist_cut)
        cloak_im[cut_band, 3] = np.clip(cloak_im[cut_band, 3].astype(np.float32) * edge_a[cut_band], 0, 255).astype(np.uint8)

    # Generate dedicated additive crimson eye glow aligned pixel-perfect onto `moth_cloak`'s two glaring eye slits!
    cloak_eye_zone = poly_mask(H, W, [
        (335, 495), (395, 480), (440, 442), (495, 445),
        (555, 518), (540, 545), (460, 520), (390, 548), (342, 548),
    ])
    cloak_eye_glow = make_eye_glow(cloak_im, tint=(1.0, 0.20, 0.14), region_mask=cloak_eye_zone)

    return {
        'moth_cloak': cloak_im,
        'moth_cloak_eye_glow': cloak_eye_glow,
    }


# ==============================================================================
# 3. HAND-PAINTED RAZOR SCYTHE BLADE WINGS (`razor_wing_l`, `razor_wing_r`)
# ==============================================================================
def build_razor_parts(bank: MothPaletteBank) -> dict[str, np.ndarray]:
    """Extract hand-painted crescent scythe wings DIRECTLY from 1:1 registered `moth_razor.png`."""
    raw = np.array(Image.open(RAZOR_ART_PATH).convert('RGBA'))
    im = clean_art_rgba(raw)
    H, W = im.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W]

    al = im[..., 3] > 10
    r = im[..., 0].astype(np.int32)
    g = im[..., 1].astype(np.int32)
    b = im[..., 2].astype(np.int32)
    hsv = cv2.cvtColor(im[..., :3], cv2.COLOR_RGB2HSV)

    # Color signature of hand-painted burgundy spar, dusty-mauve membrane, & pale rose-ivory honed bevel
    # (strictly excluding warm tawny fur `g - b >= 14` and brown tail chitin!)
    is_razor_col = al & (
        (g - b <= 11)
        | (b >= g - 2)
        | (hsv[..., 0] >= 140)
    ) & ~((r > 175) & (g > 150) & (b > 130) & (yy > 820))
    is_tawny_fur = (r > 96) & (g > 46) & (g - b >= 14) & (yy > 410)

    # Spatial zones for left & right razor wings (generous around outer crescent blades, tight around torso/tail)
    left_zone = poly_mask(H, W, [
        (30, 80), (310, 80), (370, 395), (372, 545), (305, 650),
        (268, 775), (275, 920), (165, 920), (30, 740),
    ])
    left_core = poly_mask(H, W, [
        (30, 80), (295, 80), (260, 340), (242, 540), (225, 725), (195, 860), (30, 740),
    ])
    right_zone = poly_mask(H, W, [
        (530, 440), (610, 240), (605, 85), (875, 85), (875, 760),
        (720, 920), (605, 920), (625, 775), (568, 668), (530, 520),
    ])
    right_core = poly_mask(H, W, [
        (610, 95), (875, 95), (875, 760), (695, 865), (655, 690), (632, 505), (665, 340),
    ])
    # Exclude tail corridor cleanly on right side WITHOUT touching razor_wing_r's top tip at (620, 112)!
    tail_excl = poly_mask(H, W, [
        (350, 20), (595, 20), (595, 195), (658, 285), (662, 388), (575, 442), (528, 520), (350, 520),
    ])

    rz_l_raw = al & (left_core | (left_zone & is_razor_col)) & (~is_tawny_fur) & (~tail_excl)
    rz_r_raw = al & (right_core | (right_zone & is_razor_col)) & (~is_tawny_fur) & (~tail_excl)

    # Close tiny 1-2px dark hairline gaps and keep main wing connected component
    rz_l_mask = keep_main_cc(cv2.morphologyEx(rz_l_raw.astype(np.uint8) * 255, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8)) > 127) & al & (~is_tawny_fur)
    rz_r_mask = keep_main_cc(cv2.morphologyEx(rz_r_raw.astype(np.uint8) * 255, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8)) > 127) & al & (~is_tawny_fur)

    # Extend smooth dark-burgundy/mauve dry-brush shoulder root overlaps (~32px inward behind torso_fur & ruff_l/r)
    def build_razor_wing(mask: np.ndarray, root_pts: list[tuple[float, float]], inner_root_pts: list[tuple[float, float]], seed: int) -> np.ndarray:
        wing_im = np.zeros_like(im)
        wing_im[mask] = im[mask]
        outer_c = catmull_rom_chain(root_pts, closed=True, samples_per_seg=14)
        inner_c = catmull_rom_chain(inner_root_pts, closed=True, samples_per_seg=14)
        root_painted = paint_shoulder_root_overlap(bank, outer_c, inner_c, seed=seed, brush_angle=72.0)
        return composite_over(wing_im, root_painted)

    razor_wing_l = build_razor_wing(
        rz_l_mask,
        root_pts=[(275, 535), (374, 565), (394, 668), (368, 800), (268, 882), (222, 825), (238, 625)],
        inner_root_pts=[(258, 560), (336, 588), (348, 678), (326, 780), (254, 838), (235, 712)],
        seed=307,
    )
    razor_wing_r = build_razor_wing(
        rz_r_mask,
        root_pts=[(612, 535), (522, 565), (504, 668), (526, 805), (618, 886), (664, 825), (644, 625)],
        inner_root_pts=[(625, 560), (554, 588), (542, 678), (566, 782), (632, 842), (650, 712)],
        seed=313,
    )

    return {
        'razor_wing_l': razor_wing_l,
        'razor_wing_r': razor_wing_r,
    }


# ==============================================================================
# 4. HAND-PAINTED COLLAPSED FLOOR CORPSE (`moth_die`)
# ==============================================================================
def build_death_part() -> tuple[np.ndarray, tuple[int, int]]:
    """Resize & register approved hand-painted `moth_die.png` 1:1 with master torso girth.

    Returns `(cropped_resized_rgba, (x0_master, y0_master))` centered horizontally
    around `x = 450` and resting its flat bottom along `y = 1142` in master pixel coords.
    """
    raw = np.array(Image.open(DIE_ART_PATH).convert('RGBA'))
    im = clean_art_rgba(raw)
    ys, xs = np.where(im[..., 3] > 2)
    x0, y0, x1, y1 = int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1
    cropped = Image.fromarray(im[y0:y1, x0:x1])

    # Master main torso fur width ~420-445px vs raw `moth_die.png` fur width 515px -> 0.81x exact girth match!
    DIE_SCALE = 0.81
    nw = int(round(cropped.width * DIE_SCALE))
    nh = int(round(cropped.height * DIE_SCALE))
    resized = np.array(cropped.resize((nw, nh), Image.LANCZOS))
    # Re-clean any faint resampling fringe
    resized = clean_green_spill(resized)

    # Pad 4px cleanly around the resized sprite and place horizontally centered at x = 450,
    # bottom flush at y = 1142 in master coordinate space!
    pad = 4
    padded = np.zeros((nh + 2 * pad, nw + 2 * pad, 4), dtype=np.uint8)
    padded[pad:pad + nh, pad:pad + nw] = resized
    ox = int(round(450 - (nw + 2 * pad) / 2.0))
    oy = int(round(1142 - (nh + 2 * pad)))
    return padded, (ox, oy)


# ==============================================================================
# COMPARISON & ASSEMBLY MOCKUP BOARD
# ==============================================================================
def comp_layers(layers: list[tuple[np.ndarray, bool]], bg_rgb: tuple[int, int, int] = (26, 30, 38)) -> Image.Image:
    canvas = np.full((CANVAS_H, CANVAS_W, 3), bg_rgb, dtype=np.float32)
    for arr, additive in layers:
        a = arr[..., 3:4].astype(np.float32) / 255.0
        rgb = arr[..., :3].astype(np.float32)
        if additive:
            canvas = np.clip(canvas + rgb * a * 0.72, 0.0, 255.0)
        else:
            canvas = canvas * (1.0 - a) + rgb * a
    return Image.fromarray(np.clip(canvas, 0, 255).astype(np.uint8))


def render_tile(
    layers: list[tuple[np.ndarray, bool]],
    label: str,
    tw: int = 420,
    th: int = 562,
    bg_rgb: tuple[int, int, int] = (26, 30, 38),
    accent: tuple[int, int, int] = (255, 232, 150),
) -> Image.Image:
    pil = comp_layers(layers, bg_rgb=bg_rgb).resize((tw, th), Image.LANCZOS)
    d = ImageDraw.Draw(pil)
    d.rectangle([0, 0, tw, 26], fill=(12, 16, 22))
    d.text((8, 6), label, fill=accent)
    return pil


def render_wide_die_tile(
    die_rgba: np.ndarray,
    master_rgba: np.ndarray,
    label: str,
    tw: int = 420,
    th: int = 562,
    bg_rgb: tuple[int, int, int] = (26, 30, 38),
    accent: tuple[int, int, int] = (180, 235, 165),
) -> Image.Image:
    """Display `moth_die` cleanly on a wide canvas with subtle floor line & master-girth reference."""
    cw, ch = 1040, int(round(1040 * th / tw))
    canvas = np.full((ch, cw, 3), bg_rgb, dtype=np.float32)
    dh, dw = die_rgba.shape[:2]
    px0 = (cw - dw) // 2
    py0 = ch - dh - 140
    # Draw subtle green floor baseline
    cv2.line(canvas, (0, py0 + dh - 4), (cw, py0 + dh - 4), (72, 186, 118), 3)
    sub = canvas[py0:py0 + dh, px0:px0 + dw]
    a = die_rgba[..., 3:4].astype(np.float32) / 255.0
    canvas[py0:py0 + dh, px0:px0 + dw] = sub * (1.0 - a) + die_rgba[..., :3].astype(np.float32) * a

    # Small side-by-side girth reference of master torso at top (same pixel scale!)
    mt = master_rgba[430:1145, 195:665]
    mh, mw = mt.shape[:2]
    mh_s, mw_s = int(mh * 0.55), int(mw * 0.55)
    mt_small = cv2.resize(mt, (mw_s, mh_s), interpolation=cv2.INTER_AREA)
    tx0, ty0 = (cw - mw_s) // 2, 70
    am = mt_small[..., 3:4].astype(np.float32) / 255.0
    canvas[ty0:ty0 + mh_s, tx0:tx0 + mw_s] = canvas[ty0:ty0 + mh_s, tx0:tx0 + mw_s] * (1.0 - am) + mt_small[..., :3].astype(np.float32) * am

    pil = Image.fromarray(np.clip(canvas, 0, 255).astype(np.uint8)).resize((tw, th), Image.LANCZOS)
    d = ImageDraw.Draw(pil)
    d.rectangle([0, 0, tw, 26], fill=(12, 16, 22))
    d.text((8, 6), label, fill=accent)
    return pil


def render_eyelid_closeup_tile(
    parts: dict[str, np.ndarray],
    label: str,
    tw: int = 420,
    th: int = 562,
    accent: tuple[int, int, int] = (255, 220, 140),
) -> Image.Image:
    """Zoomed 2x closeup of torso face showing ALL 3 fur-blended eyelids vs open eyes."""
    full_open = comp_layers([
        (parts['torso_fur'], False), (parts['ruff_l'], False), (parts['ruff_r'], False),
        (parts['eye_slit_l'], False), (parts['eye_slit_ur'], False), (parts['eye_slit_low'], False),
        (parts['chin_jaw'], False),
    ])
    full_shut = comp_layers([
        (parts['torso_fur'], False), (parts['ruff_l'], False), (parts['ruff_r'], False),
        (parts['eye_slit_l'], False), (parts['eye_slit_ur'], False), (parts['eye_slit_low'], False),
        (parts['eyelid_l'], False), (parts['eyelid_ur'], False), (parts['eyelid_low'], False),
        (parts['chin_jaw'], False),
    ])
    # Crop face box (240, 720)..(635, 1110) and stack open (top half) + shut (bottom half)
    box = (235, 725, 640, 1085)
    c_open = full_open.crop(box).resize((tw, (th - 30) // 2), Image.LANCZOS)
    c_shut = full_shut.crop(box).resize((tw, th - 30 - (th - 30) // 2), Image.LANCZOS)
    pil = Image.new('RGB', (tw, th), (18, 22, 28))
    pil.paste(c_open, (0, 26))
    pil.paste(c_shut, (0, 26 + c_open.height + 4))
    d = ImageDraw.Draw(pil)
    d.rectangle([0, 0, tw, 26], fill=(12, 16, 22))
    d.text((8, 6), label, fill=accent)
    d.text((8, 30), 'OPEN (base eyes)', fill=(255, 190, 170))
    d.text((8, 34 + c_open.height), 'SHUT (inpainted real-fur eyelids)', fill=(160, 245, 185))
    return pil


def render_comparison_board(
    master_rgba: np.ndarray,
    parts: dict[str, np.ndarray],
    die_rgba: np.ndarray,
    dest_paths: list[Path],
) -> Path | None:
    TW, TH = 420, 562

    row0 = [
        render_tile([(master_rgba, False)], '0. Master Original'),
        render_tile([
            (parts['tail_whip'], False), (parts['tail_base'], False),
            (parts['wing_left'], False), (parts['wing_right'], False),
            (parts['torso_fur'], False), (parts['ruff_l'], False), (parts['ruff_r'], False),
            (parts['eye_slit_l'], False), (parts['eye_slit_l_glow'], True),
            (parts['eye_slit_ur'], False), (parts['eye_slit_ur_glow'], True),
            (parts['eye_slit_low'], False), (parts['eye_slit_low_glow'], True),
            (parts['chin_jaw'], False),
        ], '1. Rebuilt Base (Live Parts)'),
        render_tile([
            (parts['tail_whip'], False), (parts['tail_base'], False),
            (parts['torso_fur'], False), (parts['ruff_l'], False), (parts['ruff_r'], False),
            (parts['chin_jaw'], False),
        ], '2. Clean Tail + Fur Torso'),
        render_tile([
            (parts['wing_left'], False), (parts['wing_right'], False),
        ], '3. Idle Wings (Dry-Brush Roots)'),
        render_eyelid_closeup_tile(parts, '4. Eyelids Zoom (Open vs Fur Shut)'),
    ]

    row1 = [
        render_tile([
            (parts['moth_cloak'], False),
        ], '5. Cut: moth_cloak (Tail Removed)'),
        render_tile([
            (parts['tail_whip'], False), (parts['tail_base'], False),
            (parts['moth_cloak'], False), (parts['moth_cloak_eye_glow'], True),
        ], '6. CAST/PWR: Live Tail + Cloak + Glow', accent=(130, 235, 255)),
        render_tile([
            (parts['razor_wing_l'], False), (parts['razor_wing_r'], False),
        ], '7. Cut: Hand-Painted razor_wing_l/r'),
        render_tile([
            (parts['tail_whip'], False), (parts['tail_base'], False),
            (parts['razor_wing_l'], False), (parts['razor_wing_r'], False),
            (parts['torso_fur'], False), (parts['ruff_l'], False), (parts['ruff_r'], False),
            (parts['eye_slit_l'], False), (parts['eye_slit_l_glow'], True),
            (parts['eye_slit_ur'], False), (parts['eye_slit_ur_glow'], True),
            (parts['eye_slit_low'], False), (parts['eye_slit_low_glow'], True),
            (parts['chin_jaw'], False),
        ], '8. ATTACK_RAZOR Assembly', accent=(255, 165, 145)),
        render_wide_die_tile(die_rgba, master_rgba, '9. Cut: Hand-Painted moth_die (0.81x)'),
    ]

    sheet = Image.new('RGB', (TW * 5, TH * 2), (16, 18, 24))
    for r_i, row in enumerate((row0, row1)):
        for c_i, tile in enumerate(row):
            sheet.paste(tile, (c_i * TW, r_i * TH))

    saved_path: Path | None = None
    for cand_dir in dest_paths:
        try:
            cand_dir.mkdir(parents=True, exist_ok=True)
            out_p = cand_dir / 'remake_moth_v2_parts.jpg'
            sheet.save(out_p, quality=93)
            print(f'[parts_moth] Saved comparison board -> {out_p}')
            if saved_path is None:
                saved_path = out_p
        except (PermissionError, OSError):
            continue
    return saved_path


# ==============================================================================
# MAIN PIPELINE
# ==============================================================================
def build_bloodwing_moth_parts(preview_dir: Path | None = None) -> dict[str, dict]:
    raw_master = np.array(Image.open(MASTER_PATH).convert('RGBA'))
    bank = MothPaletteBank(raw_master)

    PARTS_DIR.mkdir(parents=True, exist_ok=True)
    for old_png in PARTS_DIR.rglob('*.png'):
        old_png.unlink()

    parts: dict[str, np.ndarray] = {}
    parts.update(build_base_parts(raw_master, bank))
    parts.update(build_cloak_parts())
    parts.update(build_razor_parts(bank))

    die_rgba, die_offset = build_death_part()

    meta: dict[str, dict] = {}
    for pname, pim in parts.items():
        meta[pname] = crop_and_save(pim, PARTS_DIR, pname)
    meta['moth_die'] = crop_and_save(die_rgba, PARTS_DIR, 'moth_die', pad=0, offset_xy=die_offset)

    (PARTS_DIR / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'[parts_moth] Wrote {len(meta)} clean parts & meta.json -> {PARTS_DIR}')
    for k, v in meta.items():
        print(f'  - {k:22s}: x={v["x"]:4d}, y={v["y"]:4d}, w={v["w"]:3d}, h={v["h"]:3d}')

    dests = [preview_dir] if preview_dir is not None else DEFAULT_SCRATCH_CANDIDATES
    if OUT_DIR not in dests:
        dests = list(dests) + [OUT_DIR]
    render_comparison_board(clean_art_rgba(raw_master), parts, die_rgba, dests)
    return meta


def main() -> None:
    parser = argparse.ArgumentParser(description='Generate high-craft bloodwing_moth v2 Spine parts.')
    parser.add_argument('--preview-dir', type=Path, default=None, help='Optional directory for remake_moth_v2_parts.jpg')
    args = parser.parse_args()
    build_bloodwing_moth_parts(preview_dir=args.preview_dir)


if __name__ == '__main__':
    main()
