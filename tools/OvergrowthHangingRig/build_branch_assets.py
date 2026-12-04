#!/usr/bin/env python3
"""Composite authentic vanilla-Overgrowth hanging branch assets for STS2_Things.

Outputs (all under STS2_Things/images/encounters/overgrowth_hanging_branch/):
  - overgrowth_branch_back.png          (1760x700 RGBA)
  - overgrowth_branch_front_leaves.png  (1760x700 RGBA)
  - contact_shadow.png                  (256x96 RGBA)

Coordinate mapping inside NCombatRoom EncounterSlots (1920x1080 virtual coords):
  Canvas origin (0, 0) -> EncounterSlots (900, -140)
  Canvas extent (1760, 700) -> EncounterSlots [900..2660] x [-140..560]
  Perch wood-underside anchors:
    - left   : EncounterSlots (1235, 250) -> image px (335, 390)
    - center : EncounterSlots (1415, 236) -> image px (515, 376)
    - right  : EncounterSlots (1545, 224) -> image px (645, 364)
"""

from __future__ import annotations

import argparse
import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

# ---------------------------------------------------------------------------
# Paths & coordinate constants
# ---------------------------------------------------------------------------

REPO_ROOT = Path(__file__).resolve().parents[2]
WORKSPACE_ROOT = REPO_ROOT.parent
VANILLA_OG_DIR = WORKSPACE_ROOT / "STS2-V111" / "images" / "rooms" / "overgrowth"
MONSTER_MASTERS_DIR = REPO_ROOT / "source_assets" / "monsters"
OUTPUT_DIR = REPO_ROOT / "images" / "encounters" / "overgrowth_hanging_branch"

CANVAS_W = 1760
CANVAS_H = 700
ORIGIN_X = 900.0
ORIGIN_Y = -140.0

PERCH_SLOTS_ES: dict[str, tuple[float, float]] = {
    "left": (1235.0, 250.0),
    "center": (1415.0, 236.0),
    "right": (1545.0, 224.0),
}

GROUND_SLOTS_ES: dict[str, tuple[float, float]] = {
    "left": (1235.0, 706.0),
    "center": (1415.0, 702.0),
    "right": (1545.0, 700.0),
}


def es_to_px(x: float, y: float) -> tuple[float, float]:
    return (x - ORIGIN_X, y - ORIGIN_Y)


# ---------------------------------------------------------------------------
# Spline & Mega-Crit lineless matte gouache bark painter
# ---------------------------------------------------------------------------


def catmull_rom_chain(
    points: list[tuple[float, float, float]],
    samples_per_seg: int = 38,
) -> np.ndarray:
    """Evaluate a 2D + radius Catmull-Rom chain returning shape (N, 3): (u, v, r)."""
    pts = np.asarray(points, dtype=np.float64)
    padded = np.vstack([pts[0] * 2 - pts[1], pts, pts[-1] * 2 - pts[-2]])
    out = []
    for i in range(1, len(padded) - 2):
        p0, p1, p2, p3 = padded[i - 1], padded[i], padded[i + 1], padded[i + 2]
        ts = np.linspace(0.0, 1.0, samples_per_seg, endpoint=(i == len(padded) - 3))
        t2 = ts * ts
        t3 = t2 * ts
        seg = 0.5 * (
            (2.0 * p1)
            + (-p0 + p2) * ts[:, None]
            + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2[:, None]
            + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3[:, None]
        )
        out.append(seg)
    return np.vstack(out)


def sample_bark_grain_tile(size: int = 512) -> tuple[np.ndarray, np.ndarray]:
    """Sample organic matte gouache grain from vanilla Overgrowth canopy mounds.

    Returns (coarse_mottle, fine_drybrush), both zero-mean float32 arrays in [-0.5, 0.5].
    """
    tiles = []
    for name in ("overgrowth_04_b_15.png", "overgrowth_04_b_16.png", "overgrowth_04_b_17.png"):
        im = Image.open(VANILLA_OG_DIR / name).convert("RGBA")
        arr = np.asarray(im, dtype=np.float32)
        h, w = arr.shape[:2]
        patch = arr[int(h * 0.48) : int(h * 0.90), int(w * 0.28) : int(w * 0.72)]
        lum = 0.299 * patch[..., 0] + 0.587 * patch[..., 1] + 0.114 * patch[..., 2]
        # Exclude tiny bright yellow firefly dots when sampling matte bark texture
        alpha_ok = (patch[..., 3] > 235) & (lum < 48.0)
        if np.any(alpha_ok):
            mean = float(np.mean(lum[alpha_ok]))
            std = max(float(np.std(lum[alpha_ok])), 1.2)
            norm = np.where(alpha_ok, np.clip((lum - mean) / std, -2.5, 2.5), 0.0)
            patch_img = Image.fromarray(
                np.clip(128.0 + norm * 32.0, 0, 255).astype(np.uint8), mode="L"
            ).resize((size, size), Image.Resampling.BICUBIC)
            tiles.append(np.asarray(patch_img, dtype=np.float32) / 255.0 - 0.5)

    base = np.mean(tiles, axis=0)
    base_img = Image.fromarray(np.clip(128.0 + base * 255.0, 0, 255).astype(np.uint8), mode="L")
    coarse = np.asarray(base_img.filter(ImageFilter.GaussianBlur(radius=4.0)), dtype=np.float32) / 255.0 - 0.5

    rng = np.random.default_rng(20261202)
    noise = rng.normal(0.0, 1.0, (size, size)).astype(np.float32)
    n_img = Image.fromarray(np.clip(128.0 + noise * 40.0, 0, 255).astype(np.uint8), mode="L")
    fine_s = np.asarray(n_img.filter(ImageFilter.GaussianBlur(radius=1.1)), dtype=np.float32) / 255.0 - 0.5
    fine_l = np.asarray(n_img.filter(ImageFilter.GaussianBlur(radius=6.5)), dtype=np.float32) / 255.0 - 0.5

    coarse_mottle = np.clip(coarse * 0.75 + fine_l * 0.65, -0.5, 0.5)
    fine_drybrush = np.clip(base * 0.55 + fine_s * 0.50, -0.5, 0.5)
    return coarse_mottle, fine_drybrush


def render_painted_branch_tube(
    canvas_w: int,
    canvas_h: int,
    samples: np.ndarray,
    coarse_grain: np.ndarray,
    fine_grain: np.ndarray,
    tone_shift: float = 0.0,
    moss_boost: float = 1.0,
    bark_wobble: float = 0.75,
    fade_right_from: float | None = None,
) -> Image.Image:
    """Rasterize a gnarly 2D matte gouache Overgrowth branch strand (ZERO zebra stripes)."""
    pts_xy = samples[:, :2]
    radii = np.maximum(samples[:, 2], 1.1)
    seg_vec = np.diff(pts_xy, axis=0)
    seg_len = np.hypot(seg_vec[:, 0], seg_vec[:, 1])
    arc = np.concatenate([[0.0], np.cumsum(seg_len)])

    max_r = float(np.max(radii)) + 8.0
    x0 = max(0, int(math.floor(float(np.min(pts_xy[:, 0])) - max_r)))
    x1 = min(canvas_w, int(math.ceil(float(np.max(pts_xy[:, 0])) + max_r)))
    y0 = max(0, int(math.floor(float(np.min(pts_xy[:, 1])) - max_r)))
    y1 = min(canvas_h, int(math.ceil(float(np.max(pts_xy[:, 1])) + max_r)))
    if x1 <= x0 or y1 <= y0:
        return Image.new("RGBA", (canvas_w, canvas_h), (0, 0, 0, 0))

    bw = x1 - x0
    bh = y1 - y0
    yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)

    best_sd = np.full((bh, bw), 1e6, dtype=np.float32)
    best_tperp = np.zeros((bh, bw), dtype=np.float32)
    best_arc = np.zeros((bh, bw), dtype=np.float32)
    best_rad = np.ones((bh, bw), dtype=np.float32)

    n_seg = len(pts_xy) - 1
    for i in range(n_seg):
        ax, ay = float(pts_xy[i, 0]), float(pts_xy[i, 1])
        bx, by = float(pts_xy[i + 1, 0]), float(pts_xy[i + 1, 1])
        ra, rb = float(radii[i]), float(radii[i + 1])
        sa, sb = float(arc[i]), float(arc[i + 1])
        pad = max(ra, rb) + 5.0
        sx0 = max(x0, int(math.floor(min(ax, bx) - pad))) - x0
        sx1 = min(x1, int(math.ceil(max(ax, bx) + pad))) - x0
        sy0 = max(y0, int(math.floor(min(ay, by) - pad))) - y0
        sy1 = min(y1, int(math.ceil(max(ay, by) + pad))) - y0
        if sx1 <= sx0 or sy1 <= sy0:
            continue

        lx = xx[sy0:sy1, sx0:sx1]
        ly = yy[sy0:sy1, sx0:sx1]
        abx = bx - ax
        aby = by - ay
        ab_len2 = abx * abx + aby * aby
        if ab_len2 < 1e-6:
            t = np.zeros_like(lx)
            tx, ty = 1.0, 0.0
        else:
            t = np.clip(((lx - ax) * abx + (ly - ay) * aby) / ab_len2, 0.0, 1.0)
            inv_len = 1.0 / math.sqrt(ab_len2)
            tx, ty = abx * inv_len, aby * inv_len

        cx = ax + t * abx
        cy = ay + t * aby
        dx = lx - cx
        dy = ly - cy
        dist = np.hypot(dx, dy)
        r_loc = ra + t * (rb - ra)
        s_loc = sa + t * (sb - sa)

        # Gentle hand-painted knotty contour irregularity (damped at perches)
        if bark_wobble > 0.0:
            wob = (
                np.sin(s_loc * 0.048 + 0.6) * 1.15
                + np.sin(s_loc * 0.14 + 2.1) * 0.55
            ) * bark_wobble * np.minimum(1.0, r_loc / 20.0)
        else:
            wob = 0.0

        sd = dist - (r_loc + wob)
        cur_best = best_sd[sy0:sy1, sx0:sx1]
        mask = sd < cur_best
        if np.any(mask):
            nx, ny = -ty, tx
            if ny < 0.0:
                nx, ny = -nx, -ny
            signed_perp = (dx * nx + dy * ny) / np.maximum(r_loc, 1.0)
            cur_best[mask] = sd[mask]
            best_tperp[sy0:sy1, sx0:sx1][mask] = signed_perp[mask]
            best_arc[sy0:sy1, sx0:sx1][mask] = s_loc[mask]
            best_rad[sy0:sy1, sx0:sx1][mask] = r_loc[mask]

    alpha = np.clip(0.5 - best_sd * 0.78, 0.0, 1.0)
    if fade_right_from is not None:
        alpha *= np.clip((fade_right_from + 120.0 - xx) / 120.0, 0.0, 1.0)

    if not np.any(alpha > 0.002):
        return Image.new("RGBA", (canvas_w, canvas_h), (0, 0, 0, 0))

    gt_h, gt_w = coarse_grain.shape
    # Stretched longitudinal bark grain (along branch arc length, NOT diagonal zebra stripes!)
    gu_long = (np.floor(best_arc * 0.22).astype(np.int32)) % gt_w
    gv_long = (np.floor((best_tperp * 0.5 + 0.5) * 90.0 + best_arc * 0.03).astype(np.int32)) % gt_h
    bark_streak = coarse_grain[gv_long, gu_long]

    wu = (xx.astype(np.int32)) % gt_w
    wv = (yy.astype(np.int32)) % gt_h
    mottle_w = coarse_grain[wv, wu]
    dry_w = fine_grain[wv, wu]

    # Subtle irregular organic bark plane breakup (no periodic stripes)
    light_p = best_tperp + bark_streak * 0.36 + mottle_w * 0.22

    # Authentic Overgrowth dark matte wood palette (harmonized with overgrowth_04_a/b & ref):
    #   deep crevice     : #131812 (19, 24, 18)
    #   shadow underside : #1b2119 (27, 33, 25)
    #   mid mossy bark   : #2c3329 (44, 51, 41)
    #   mossy top ridge  : #3f4a37 (63, 74, 55)
    c_crevice = np.array([18.0, 23.0, 17.0], dtype=np.float32)
    c_shadow = np.array([27.0, 33.0, 25.0], dtype=np.float32)
    c_mid = np.array([44.0, 51.0, 41.0], dtype=np.float32)
    c_moss = np.array([63.0, 75.0, 55.0], dtype=np.float32)
    c_rim_cool = np.array([32.0, 42.0, 29.0], dtype=np.float32)

    # Decisive 2D painted gouache tonal planes (Mega Crit flat-blocked style)
    t_mid = np.clip((0.28 - light_p) / 0.24, 0.0, 1.0)
    t_moss = np.clip((-0.48 - light_p + mottle_w * 0.34) / 0.24, 0.0, 1.0) * moss_boost
    t_moss = np.clip(t_moss, 0.0, 1.0)

    rgb = (
        c_shadow[None, None, :] * (1.0 - t_mid[..., None])
        + c_mid[None, None, :] * t_mid[..., None]
    )
    rgb = rgb * (1.0 - t_moss[..., None]) + c_moss[None, None, :] * t_moss[..., None]

    # Subtle longitudinal dark bark clefts from sampled grain (irregular, non-periodic!)
    cleft = np.clip((-bark_streak - 0.12) / 0.24, 0.0, 1.0) * np.clip(best_rad / 22.0, 0.2, 1.0)
    rgb = rgb * (1.0 - cleft[..., None] * 0.42) + c_crevice[None, None, :] * (cleft[..., None] * 0.42)

    # Subtle ambient forest mist bounce near underside
    bounce = np.clip((best_tperp - 0.66) / 0.28, 0.0, 1.0) * np.clip((0.96 - best_tperp) / 0.14, 0.0, 1.0)
    rgb = rgb * (1.0 - bounce[..., None] * 0.26) + c_rim_cool[None, None, :] * (bounce[..., None] * 0.26)

    # Crisp dark local-color edge shading (soft 2px gouache contour, NOT black ink)
    rim = np.clip((best_sd + 2.4) / 2.4, 0.0, 1.0)
    rgb = rgb * (1.0 - rim[..., None] * 0.45) + c_crevice[None, None, :] * (rim[..., None] * 0.45)

    # Subtle dry-brush pigment variation + gradual deepening toward dense right canopy shadow
    canopy_ao = np.clip((xx - 760.0) / 360.0, 0.0, 1.0)
    rgb = rgb * (1.0 - canopy_ao[..., None] * 0.32)
    rgb = rgb + (dry_w * 7.5 + mottle_w * 5.0)[..., None] + tone_shift
    rgb = np.clip(rgb, 0.0, 255.0)

    rgba = np.zeros((bh, bw, 4), dtype=np.uint8)
    rgba[..., :3] = rgb.astype(np.uint8)
    rgba[..., 3] = np.clip(alpha * 255.0, 0.0, 255.0).astype(np.uint8)

    full = Image.new("RGBA", (canvas_w, canvas_h), (0, 0, 0, 0))
    full.paste(Image.fromarray(rgba, mode="RGBA"), (x0, y0))
    return full


# ---------------------------------------------------------------------------
# Vanilla Overgrowth sprite bank with clean crop/trim helpers
# ---------------------------------------------------------------------------


class SpriteBank:
    def __init__(self, og_dir: Path) -> None:
        self.og_dir = og_dir
        self._cache: dict[str, Image.Image] = {}

    def get(self, name: str) -> Image.Image:
        if name not in self._cache:
            im = Image.open(self.og_dir / name).convert("RGBA")
            # Remove detached floating right blades on overgrowth_04_b_4 so it's one clean cluster
            if name == "overgrowth_04_b_4.png":
                arr = np.asarray(im, dtype=np.uint8).copy()
                arr[:, int(arr.shape[1] * 0.72) :, 3] = 0
                im = Image.fromarray(arr, mode="RGBA")
                bbox = im.getbbox()
                if bbox:
                    im = im.crop(bbox)
            elif name == "overgrowth_04_b_8.png":
                arr = np.asarray(im, dtype=np.uint8).copy()
                arr[int(arr.shape[0] * 0.65) :, : int(arr.shape[1] * 0.24), 3] = 0
                im = Image.fromarray(arr, mode="RGBA")
                bbox = im.getbbox()
                if bbox:
                    im = im.crop(bbox)
            elif name in ("overgrowth_04_b_15.png", "overgrowth_04_b_16.png", "overgrowth_04_b_17.png"):
                # Suppress bright yellow firefly dots baked into canopy mounds so foliage stays cohesive
                arr = np.asarray(im, dtype=np.float32)
                bright_dot = (arr[..., 3] > 60) & ((arr[..., 0] + arr[..., 1]) > 72.0)
                if np.any(bright_dot):
                    arr[bright_dot, 0] = 16.0
                    arr[bright_dot, 1] = 24.0
                    arr[bright_dot, 2] = 11.0
                im = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), mode="RGBA")
            self._cache[name] = im
        return self._cache[name]

    def stamp(
        self,
        dst: Image.Image,
        name: str,
        center_px: tuple[float, float],
        scale: float | tuple[float, float] = 1.0,
        angle_deg: float = 0.0,
        flip_x: bool = False,
        flip_y: bool = False,
        rgb_mult: tuple[float, float, float] = (1.0, 1.0, 1.0),
        rgb_add: tuple[float, float, float] = (0.0, 0.0, 0.0),
        alpha_mult: float = 1.0,
        olive_rim: float = 0.0,
        soften_bottom_frac: float = 0.0,
    ) -> None:
        im = self.get(name).copy()
        if soften_bottom_frac > 0.0:
            # Soften straight flat crop base on canopy mounds BEFORE rotation so zero straight seams appear
            arr0 = np.asarray(im, dtype=np.float32)
            bh = arr0.shape[0]
            fade_h = max(4, int(round(bh * soften_bottom_frac)))
            ramp = np.linspace(1.0, 0.0, fade_h, dtype=np.float32)[:, None]
            arr0[bh - fade_h :, :, 3] *= ramp
            im = Image.fromarray(np.clip(arr0, 0, 255).astype(np.uint8), mode="RGBA")

        if flip_x:
            im = im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        if flip_y:
            im = im.transpose(Image.Transpose.FLIP_TOP_BOTTOM)

        sx, sy = (scale, scale) if isinstance(scale, (int, float)) else scale
        nw = max(1, int(round(im.width * sx)))
        nh = max(1, int(round(im.height * sy)))
        im = im.resize((nw, nh), Image.Resampling.LANCZOS)

        if abs(angle_deg) > 1e-3:
            im = im.rotate(angle_deg, resample=Image.Resampling.BICUBIC, expand=True)

        arr = np.asarray(im, dtype=np.float32)
        a = arr[..., 3]
        if olive_rim > 0.0:
            # Painterly warm-olive catchlight on upper leaf edges (like fan_ref_branch & vanilla)
            a_shift = np.zeros_like(a)
            a_shift[3:, :] = a[:-3, :]
            top_edge = np.clip((a - a_shift) / 255.0, 0.0, 1.0) * (a > 90)
            arr[..., 0] += top_edge * 28.0 * olive_rim
            arr[..., 1] += top_edge * 42.0 * olive_rim
            arr[..., 2] += top_edge * 12.0 * olive_rim

        arr[..., 0] = np.clip(arr[..., 0] * rgb_mult[0] + rgb_add[0], 0.0, 255.0)
        arr[..., 1] = np.clip(arr[..., 1] * rgb_mult[1] + rgb_add[1], 0.0, 255.0)
        arr[..., 2] = np.clip(arr[..., 2] * rgb_mult[2] + rgb_add[2], 0.0, 255.0)
        arr[..., 3] = np.clip(arr[..., 3] * alpha_mult, 0.0, 255.0)

        tinted = Image.fromarray(arr.astype(np.uint8), mode="RGBA")
        px = int(round(center_px[0] - tinted.width * 0.5))
        py = int(round(center_px[1] - tinted.height * 0.5))
        dst.alpha_composite(tinted, dest=(px, py))


# ---------------------------------------------------------------------------
# Gnarled wood bough geometry (matching fan_ref_branch S-curve & exact perches)
# ---------------------------------------------------------------------------


def build_branch_wood_layer(
    coarse_grain: np.ndarray, fine_grain: np.ndarray
) -> Image.Image:
    """Build gnarled multi-strand mossy bark bough sweeping right-to-left."""
    wood = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))

    # 1) Secondary entwined dark limb behind main bough (weaves gracefully & forks up-right)
    braid_back_pts = [
        (112.0, 362.0, 7.0),
        (195.0, 336.0, 11.5),
        (278.0, 354.0, 13.5),
        (372.0, 366.0, 14.0),
        (456.0, 326.0, 16.5),
        (555.0, 336.0, 19.0),
        (665.0, 316.0, 22.0),
        (788.0, 266.0, 28.0),
        (935.0, 222.0, 36.0),
        (1140.0, 175.0, 44.0),
    ]
    wood.alpha_composite(
        render_painted_branch_tube(
            CANVAS_W,
            CANVAS_H,
            catmull_rom_chain(braid_back_pts, 34),
            coarse_grain,
            fine_grain,
            tone_shift=-5.0,
            moss_boost=0.80,
            bark_wobble=0.85,
            fade_right_from=1020.0,
        )
    )

    # 2) Crooked gnarled left tip & subtle organic stubs (staying clear of 3 perch seats)
    twigs = [
        # Iconic upward-curling crooked left tip (like fan_ref_branch!)
        [(70.0, 360.0, 7.5), (50.0, 344.0, 5.2), (34.0, 320.0, 3.2), (26.0, 294.0, 1.4)],
        # Small lower left twig
        [(78.0, 365.0, 5.2), (56.0, 370.0, 3.2), (36.0, 366.0, 1.5)],
        # Graceful gnarly knuckle shoot near left third
        [(180.0, 368.0, 7.8), (154.0, 336.0, 4.6), (132.0, 318.0, 2.2)],
        # Subtle underside woody spur left of left perch (clear of u>=295)
        [(272.0, 382.0, 6.0), (242.0, 397.0, 3.4), (212.0, 401.0, 1.5)],
        # Subtle underside woody spur between left & center perches (stops well clear of both)
        [(430.0, 374.0, 5.8), (404.0, 386.0, 3.2), (382.0, 390.0, 1.5)],
        # Subtle upper woody shoot between center & right perches
        [(580.0, 340.0, 7.0), (558.0, 314.0, 4.0), (538.0, 300.0, 1.8)],
    ]
    for pts in twigs:
        wood.alpha_composite(
            render_painted_branch_tube(
                CANVAS_W,
                CANVAS_H,
                catmull_rom_chain(pts, 22),
                coarse_grain,
                fine_grain,
                tone_shift=-2.0,
                moss_boost=0.80,
                bark_wobble=0.55,
            )
        )

    # 3) PRIMARY STURDY PERCH BOUGH
    # Underside = centerline_v + radius passes EXACTLY through:
    #   left   perch: (335, 390) -> ES (1235, 250) [v_c=370, r=20]
    #   center perch: (515, 376) -> ES (1415, 236) [v_c=351, r=25]
    #   right  perch: (645, 364) -> ES (1545, 224) [v_c=334, r=30]
    #   thickening up-right through (860, 350) -> ES (1760, 210)
    #   and (1150, 325) -> ES (2050, 185), tucked into canopy past u~1120!
    main_bough_pts = [
        (65.0, 358.5, 6.5),     # tip underside (65, 365) -> ES (965, 225)
        (145.0, 370.0, 12.0),
        (238.0, 373.0, 16.5),
        (335.0, 370.0, 20.0),   # EXACT left perch underside (335, 390)
        (425.0, 362.0, 22.5),
        (515.0, 351.0, 25.0),   # EXACT center perch underside (515, 376)
        (582.0, 343.0, 27.5),
        (645.0, 334.0, 30.0),   # EXACT right perch underside (645, 364)
        (745.0, 320.0, 36.0),
        (860.0, 307.0, 43.0),   # underside (860, 350) -> ES (1760, 210)
        (1000.0, 289.0, 51.0),
        (1150.0, 267.0, 58.0),  # underside (1150, 325) -> ES (2050, 185)
        (1340.0, 236.0, 66.0),
    ]
    wood.alpha_composite(
        render_painted_branch_tube(
            CANVAS_W,
            CANVAS_H,
            catmull_rom_chain(main_bough_pts, 42),
            coarse_grain,
            fine_grain,
            tone_shift=1.5,
            moss_boost=1.15,
            bark_wobble=0.50,
            fade_right_from=1140.0,
        )
    )

    # 4) Entwined front bark braid arcs (ONLY between perches, never cluttering underside seats)
    braid_arcs = [
        [(164.0, 364.0, 8.5), (218.0, 348.0, 11.5), (274.0, 360.0, 10.0), (300.0, 370.0, 6.0)],
        [(388.0, 364.0, 9.0), (438.0, 342.0, 13.5), (482.0, 346.0, 10.5)],
        [(692.0, 334.0, 14.0), (768.0, 294.0, 19.5), (855.0, 282.0, 23.0), (960.0, 294.0, 24.0)],
    ]
    for pts in braid_arcs:
        wood.alpha_composite(
            render_painted_branch_tube(
                CANVAS_W,
                CANVAS_H,
                catmull_rom_chain(pts, 28),
                coarse_grain,
                fine_grain,
                tone_shift=3.5,
                moss_boost=1.20,
                bark_wobble=0.65,
                fade_right_from=940.0,
            )
        )

    return wood


# ---------------------------------------------------------------------------
# Solid organic right canopy builder (ZERO straight flat seams!)
# ---------------------------------------------------------------------------


def build_right_canopy_wall(
    coarse_grain: np.ndarray, fine_grain: np.ndarray
) -> Image.Image:
    """Paint the deep solid Overgrowth right-side canopy mass with scalloped foliage contour.

    Covers u in [860..1760], v in [0..640] seamlessly to the top & right edges so 16:9,
    16:10, 21:9, and 4:3 viewports NEVER see a floating cutoff seam or straight sprite edge.
    """
    yy, xx = np.mgrid[0:CANVAS_H, 0:CANVAS_W].astype(np.float32)

    # Organic scalloped inward boundary of the massive right canopy:
    # Sweeps from upper-center-right (u~870 at top v=0) curving smoothly around the right edge
    # of 1920x1080 (u~910..885 through mid-height) down to a lush scalloped underside
    # reaching (u=1020, v=475) -> (u=1360, v=535) -> (u=1760, v=575), cleanly above v=660!
    left_edge_u = (
        872.0
        + 38.0 * np.sin(yy * 0.011 + 0.5)
        + 16.0 * np.sin(yy * 0.036 + 1.3)
        + np.clip((yy - 340.0) * 0.85, 0.0, 250.0)
    )
    bottom_edge_v = (
        468.0
        + np.clip((xx - 920.0) * 0.135, 0.0, 115.0)
        + 18.0 * np.sin(xx * 0.015 + 0.4)
        + 9.0 * np.sin(xx * 0.044 + 2.0)
    )

    # Smooth signed-distance-like union of right & upper canopy region
    d_left = xx - left_edge_u
    d_bottom = bottom_edge_v - yy
    # Soft corner rounding where left edge meets bottom edge
    d_min = np.minimum(d_left, d_bottom)
    # Keep top-right (xx >= 1020, yy <= 500) 100% solid
    alpha = np.clip(d_min * 0.12 + 0.5, 0.0, 1.0)

    # Sample authentic dark Overgrowth foliage color + dry-brush mottling (matches 04_b_15/16/17!)
    gt_h, gt_w = coarse_grain.shape
    wu = (xx.astype(np.int32)) % gt_w
    wv = (yy.astype(np.int32)) % gt_h
    mottle = coarse_grain[wv, wu]
    dry = fine_grain[wv, wu]

    # Deep dark forest canopy green: interior [11, 18, 8], slightly warmer-olive near inward rim [18, 28, 12]
    rim_prox = np.exp(-np.maximum(d_min, 0.0) / 85.0)
    r = 11.5 + rim_prox * 7.5 + mottle * 11.0 + dry * 5.0
    g = 18.5 + rim_prox * 12.0 + mottle * 16.0 + dry * 7.0
    b = 8.0 + rim_prox * 4.5 + mottle * 7.0 + dry * 3.5

    rgba = np.zeros((CANVAS_H, CANVAS_W, 4), dtype=np.uint8)
    rgba[..., 0] = np.clip(r, 0, 255).astype(np.uint8)
    rgba[..., 1] = np.clip(g, 0, 255).astype(np.uint8)
    rgba[..., 2] = np.clip(b, 0, 255).astype(np.uint8)
    rgba[..., 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    return Image.fromarray(rgba, mode="RGBA")


# ---------------------------------------------------------------------------
# Full back & front branch layer composition
# ---------------------------------------------------------------------------


def build_branch_layers() -> tuple[Image.Image, Image.Image]:
    bank = SpriteBank(VANILLA_OG_DIR)
    coarse_grain, fine_grain = sample_bark_grain_tile(512)

    back = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
    front = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))

    # -----------------------------------------------------------------------
    # 1) BACK: Deep solid Overgrowth right canopy wall (zero flat seams)
    # -----------------------------------------------------------------------
    # Layer real vanilla Overgrowth canopy mounds strictly inside the scalloped canopy wall
    # to inject authentic Mega Crit canopy texture with ZERO stray alpha fades outside the contour
    canopy_wall = build_right_canopy_wall(coarse_grain, fine_grain)
    back.alpha_composite(canopy_wall)

    mound_layer = Image.new("RGBA", (CANVAS_W, CANVAS_H), (0, 0, 0, 0))
    canopy_mounds = [
        ("overgrowth_04_b_15.png", (1180, 120), 0.64, 150, False, False),
        ("overgrowth_04_b_16.png", (1420, 175), 0.72, 162, True, False),
        ("overgrowth_04_b_17.png", (1560, 295), 0.68, 102, False, False),
        ("overgrowth_04_b_15.png", (1260, 385), 0.56, 152, True, False),
    ]
    for name, pos, sc, ang, fx, fy in canopy_mounds:
        bank.stamp(
            mound_layer,
            name,
            pos,
            sc,
            ang,
            fx,
            fy,
            rgb_mult=(0.92, 1.00, 0.90),
            rgb_add=(1, 3, 1),
            olive_rim=0.25,
            soften_bottom_frac=0.38,
        )
    # Clip mound texture cleanly to canopy_wall alpha so zero soft-fade tails leak below the canopy
    wall_a = np.asarray(canopy_wall, dtype=np.float32)[..., 3] / 255.0
    mound_arr = np.asarray(mound_layer, dtype=np.float32)
    mound_arr[..., 3] *= wall_a
    back.alpha_composite(Image.fromarray(np.clip(mound_arr, 0, 255).astype(np.uint8), mode="RGBA"))

    # Fringed spiky Overgrowth foliage clusters ringing the inward-facing canopy edge
    # (gives fan_ref_branch's bold jagged leafy canopy mass, keeping bottom cleanly above v=650!)
    canopy_ring_back = [
        ("overgrowth_06_b_05.png", (868, 82), 0.44, 52, True, False),
        ("overgrowth_06_b_03.png", (856, 188), 0.56, 26, True, False),
        ("overgrowth_04_b_6.png", (886, 290), 0.62, 118, False, False),
        ("overgrowth_06_b_05.png", (908, 405), 0.50, 146, True, False),
        ("overgrowth_04_b_7.png", (985, 468), 0.92, 164, False, False),
        ("overgrowth_04_b_6.png", (1115, 510), 0.66, 168, False, False),
        ("overgrowth_04_b_7.png", (1265, 536), 0.96, 174, True, False),
        ("overgrowth_04_b_6.png", (1435, 550), 0.68, 176, False, False),
        ("overgrowth_04_b_7.png", (1605, 562), 0.94, 178, True, False),
        ("overgrowth_04_b_3.png", (1715, 568), 0.85, 172, False, False),
    ]
    for name, pos, sc, ang, fx, fy in canopy_ring_back:
        bank.stamp(
            back,
            name,
            pos,
            sc,
            ang,
            fx,
            fy,
            rgb_mult=(1.04, 1.14, 0.98),
            rgb_add=(4, 8, 3),
            olive_rim=0.50,
            soften_bottom_frac=0.22 if "06_b_" in name else 0.0,
        )

    # -----------------------------------------------------------------------
    # 2) BACK: Chunky broad Overgrowth leaf bunches sprouting behind & above the bough
    # (replaces wispy grass spikes with bold chunky Mega Crit leaf silhouettes like fan_ref_branch!)
    # -----------------------------------------------------------------------
    rear_bough_leaves = [
        # Tip accent leaves (small dark leaves tucking near crooked woody tip)
        ("overgrowth_04_b_9.png", (76, 378), 0.48, 142, True, False),
        ("overgrowth_04_b_3.png", (134, 330), 0.68, 12, False, False),
        ("overgrowth_04_b_7.png", (204, 324), 0.76, -16, True, False),
        # Bold chunky crown bunch left of & above left perch (u=260..395)
        ("overgrowth_04_b_6.png", (278, 320), 0.40, -12, False, False),
        ("overgrowth_04_b_9.png", (336, 334), 0.72, 14, True, False),
        ("overgrowth_04_b_7.png", (410, 314), 0.82, -14, False, False),
        # Bold chunky crown bunch framing center perch (u=465..580)
        ("overgrowth_04_b_3.png", (476, 310), 0.80, 18, False, False),
        ("overgrowth_04_b_9.png", (536, 314), 0.76, -16, True, False),
        ("overgrowth_04_b_7.png", (602, 294), 0.88, 16, False, False),
        # Bold chunky crown bunches rising toward right canopy (u=670..840)
        ("overgrowth_04_b_6.png", (682, 274), 0.48, -12, True, False),
        ("overgrowth_04_b_7.png", (754, 254), 0.98, 18, False, False),
        ("overgrowth_06_b_03.png", (826, 230), 0.56, 22, True, False),
    ]
    for name, pos, sc, ang, fx, fy in rear_bough_leaves:
        bank.stamp(
            back,
            name,
            pos,
            sc,
            ang,
            fx,
            fy,
            rgb_mult=(1.10, 1.24, 1.02),
            rgb_add=(5, 11, 4),
            olive_rim=0.58,
            soften_bottom_frac=0.20 if "06_b_" in name else 0.0,
        )

    # -----------------------------------------------------------------------
    # 3) BACK: Gnarled multi-strand wood bough painted cleanly over rear foliage
    # -----------------------------------------------------------------------
    wood_layer = build_branch_wood_layer(coarse_grain, fine_grain)
    back.alpha_composite(wood_layer)

    # Right-trunk canopy overlap IN BACK LAYER so the right end of the wood trunk
    # genuinely disappears INTO the lush dark right canopy (never ends as floating round caps!)
    trunk_canopy_cap = [
        ("overgrowth_06_b_05.png", (940, 255), 0.60, 76, True, False),
        ("overgrowth_04_b_7.png", (920, 362), 0.96, 142, False, False),
        ("overgrowth_04_b_6.png", (1055, 338), 0.84, 124, False, False),
        ("overgrowth_04_b_6.png", (1185, 285), 0.92, 95, True, False),
        ("overgrowth_04_b_7.png", (1340, 295), 1.15, 112, False, False),
    ]
    for name, pos, sc, ang, fx, fy in trunk_canopy_cap:
        bank.stamp(
            back,
            name,
            pos,
            sc,
            ang,
            fx,
            fy,
            rgb_mult=(0.94, 1.04, 0.90),
            rgb_add=(3, 7, 2),
            olive_rim=0.45,
            soften_bottom_frac=0.25 if "06_b_" in name else 0.0,
        )

    # Ensure wood underside right beneath each of the 3 perch seats is razor-clean wood
    back_arr = np.asarray(back, dtype=np.uint8).copy()
    wood_alpha = np.asarray(wood_layer, dtype=np.uint8)[..., 3]
    for slot_name, (sx, sy) in PERCH_SLOTS_ES.items():
        pu, pv = es_to_px(sx, sy)
        u0 = max(0, int(pu - 36))
        u1 = min(CANVAS_W, int(pu + 36))
        v_cut = int(pv + 3)
        v1 = min(CANVAS_H, int(pv + 75))
        sub_a = back_arr[v_cut:v1, u0:u1, 3]
        sub_w = wood_alpha[v_cut:v1, u0:u1]
        sub_a[sub_w < 25] = 0
        back_arr[v_cut:v1, u0:u1, 3] = sub_a
    back = Image.fromarray(back_arr, mode="RGBA")

    # -----------------------------------------------------------------------
    # 4) FRONT LEAVES (z_index = 1): Crisp, intact overlapping Overgrowth leaf sprays!
    # ZERO alpha-erased edges, ZERO linear-fade gradient bars! Uses ONLY complete
    # self-contained vanilla leaf clusters (04_b_1/3/4/5/6/7/9) positioned so their
    # crisp leaf blades hug the front bark & gently tuck over the 3 curled gripping tails
    # at left (335,378), center (515,364), right (645,352), staying strictly above
    # monster bodies/eyes (y>=270 -> v>=410) and clear of intent badges (y<=200)!
    # -----------------------------------------------------------------------
    front_perch_drapes = [
        # Connected left-span leaf clusters hugging front of bough (no detached tip tuft)
        ("overgrowth_04_b_9.png", (175, 366), 0.50, 148, True, False),
        ("overgrowth_04_b_5.png", (222, 368), 0.64, 168, False, False),
        ("overgrowth_04_b_3.png", (268, 366), 0.50, 144, True, False),
        # LEFT PERCH BUNCH (center ~ 335, 376; crisp tips tuck over curled tail hook down to ~402 -> y=262)
        ("overgrowth_04_b_9.png", (306, 372), 0.52, 138, False, False),
        ("overgrowth_04_b_7.png", (342, 374), 0.50, 174, True, False),
        ("overgrowth_04_b_3.png", (376, 368), 0.48, -148, False, False),
        # Mid-span foliage bunch between left & center perches (u ~ 432)
        ("overgrowth_04_b_7.png", (432, 358), 0.62, 166, True, False),
        ("overgrowth_04_b_5.png", (464, 364), 0.60, -162, False, False),
        # CENTER PERCH BUNCH (center ~ 515, 362; crisp tips tuck over Cocoon/Moth tail down to ~388 -> y=248)
        ("overgrowth_04_b_9.png", (492, 360), 0.50, 144, True, False),
        ("overgrowth_04_b_7.png", (524, 362), 0.50, 178, False, False),
        ("overgrowth_04_b_3.png", (556, 356), 0.46, -146, True, False),
        # Connector cluster between center & right perches (u ~ 592)
        ("overgrowth_04_b_5.png", (592, 348), 0.58, 164, False, False),
        # RIGHT PERCH BUNCH (center ~ 645, 350; crisp tips tuck over right Worm tail down to ~376 -> y=236)
        ("overgrowth_04_b_9.png", (622, 348), 0.50, 142, False, False),
        ("overgrowth_04_b_7.png", (654, 350), 0.52, 172, True, False),
        ("overgrowth_04_b_3.png", (686, 344), 0.50, -148, False, False),
        # Broad dramatic leaf collar entering the right canopy (u ~ 745..915)
        ("overgrowth_04_b_7.png", (752, 330), 0.78, 160, True, False),
        ("overgrowth_04_b_4.png", (822, 308), 0.90, 168, False, False),
        ("overgrowth_04_b_7.png", (884, 332), 0.94, 152, True, False),
    ]
    for name, pos, sc, ang, fx, fy in front_perch_drapes:
        bank.stamp(
            front,
            name,
            pos,
            sc,
            ang,
            fx,
            fy,
            rgb_mult=(1.16, 1.32, 1.06),
            rgb_add=(5, 13, 4),
            olive_rim=0.72,
        )

    # Foreground right canopy framing sprays (ONLY complete self-contained clusters, ZERO flat bases!)
    front_right_canopy = [
        ("overgrowth_04_b_6.png", (945, 195), 0.62, 68, True, False),
        ("overgrowth_04_b_6.png", (945, 315), 0.66, 122, False, False),
        ("overgrowth_04_b_7.png", (985, 425), 0.98, 150, True, False),
        ("overgrowth_04_b_7.png", (1070, 465), 1.02, 166, False, False),
        ("overgrowth_04_b_6.png", (1105, 255), 0.82, 92, True, False),
        ("overgrowth_04_b_7.png", (1185, 385), 1.05, 140, False, False),
        ("overgrowth_04_b_6.png", (1260, 455), 0.78, 162, True, False),
    ]
    for name, pos, sc, ang, fx, fy in front_right_canopy:
        bank.stamp(
            front,
            name,
            pos,
            sc,
            ang,
            fx,
            fy,
            rgb_mult=(1.02, 1.14, 0.96),
            rgb_add=(3, 8, 2),
            olive_rim=0.52,
        )

    return back, front


def build_contact_shadow(w: int = 256, h: int = 96) -> Image.Image:
    """Build smooth radial elliptical forest-floor contact shadow RGBA(10, 16, 12, 0.56 max)."""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx - (w - 1) * 0.5) / (w * 0.44)
    ny = (yy - (h - 1) * 0.5) / (h * 0.42)
    r2 = nx * nx + ny * ny

    core = np.exp(-r2 * 3.1) * 0.65 + np.exp(-r2 * 1.15) * 0.35
    edge_fade = np.clip((1.0 - np.sqrt(r2)) / 0.22, 0.0, 1.0)
    alpha = np.clip(core * edge_fade * 0.56 * 255.0, 0.0, 255.0)

    rgba = np.zeros((h, w, 4), dtype=np.uint8)
    rgba[..., 0] = 10
    rgba[..., 1] = 16
    rgba[..., 2] = 12
    rgba[..., 3] = alpha.astype(np.uint8)
    return Image.fromarray(rgba, mode="RGBA")


# ---------------------------------------------------------------------------
# 1920x1080 Overgrowth room staging preview (with monsters + UI safety guides)
# ---------------------------------------------------------------------------


def compose_overgrowth_room_bg(width: int = 1920, height: int = 1080) -> Image.Image:
    """Composite official Overgrowth combat room layers per combat_room.tscn."""
    canvas = Image.new("RGBA", (width, height), (14, 24, 15, 255))
    bg_w, bg_h = 2765, 1296
    px = int(round(width * 0.5 + 23.0 - bg_w * 0.5))
    py = int(round(height * 0.5 - bg_h * 0.5))
    for name in (
        "overgrowth_00.png",
        "overgrowth_01_a.png",
        "overgrowth_02_a.png",
        "overgrowth_03_a.png",
        "overgrowth_04_a.png",
    ):
        layer = Image.open(VANILLA_OG_DIR / name).convert("RGBA").resize(
            (bg_w, bg_h), Image.Resampling.LANCZOS
        )
        canvas.alpha_composite(layer, dest=(px, py))
    return canvas


def place_monster_from_branch(
    dst: Image.Image,
    master_path: Path,
    perch_es: tuple[float, float],
    scale: float,
    grip_px_in_master: tuple[float, float],
    es_offset_x: float = 0.0,
    es_offset_y: float = 0.0,
) -> tuple[int, int, int, int]:
    """Composite a monster master PNG hanging from its exact tail-grip perch point."""
    im = Image.open(master_path).convert("RGBA")
    nw = max(1, int(round(im.width * scale)))
    nh = max(1, int(round(im.height * scale)))
    im = im.resize((nw, nh), Image.Resampling.LANCZOS)
    gx = grip_px_in_master[0] * scale
    gy = grip_px_in_master[1] * scale
    px = int(round(perch_es[0] + es_offset_x - gx))
    py = int(round(perch_es[1] + es_offset_y - gy))
    dst.alpha_composite(im, dest=(px, py))
    return (px, py, px + nw, py + nh)


def render_staging_preview(
    back: Image.Image,
    front: Image.Image,
    shadow: Image.Image,
    out_main: Path,
    out_strip: Path | None = None,
) -> None:
    """Render 1920x1080 Overgrowth room preview with real monsters & HUD guides."""
    bg_16_9 = compose_overgrowth_room_bg(1920, 1080)

    def render_encounter(
        spec_name: str,
        monsters: list[tuple[str, Path, float, tuple[float, float], tuple[float, float]]],
        draw_guides: bool = True,
        viewport_w: int = 1920,
        viewport_h: int = 1080,
    ) -> Image.Image:
        frame = (
            bg_16_9.copy()
            if (viewport_w == 1920 and viewport_h == 1080)
            else compose_overgrowth_room_bg(viewport_w, viewport_h)
        )
        es_ox = viewport_w * 0.5 - 960.0
        es_oy = viewport_h * 0.5 - 540.0

        # 1) Floor contact shadows (z=0, before monsters)
        for slot_name, _, _, _, sh_scale in monsters:
            gx, gy = GROUND_SLOTS_ES[slot_name]
            sw = int(round(shadow.width * sh_scale[0]))
            sh = int(round(shadow.height * sh_scale[1]))
            sh_im = shadow.resize((sw, sh), Image.Resampling.LANCZOS)
            frame.alpha_composite(
                sh_im,
                dest=(int(round(es_ox + gx - sw * 0.5)), int(round(es_oy + gy - sh * 0.5))),
            )

        # 2) Back branch + rear canopy (z=0)
        frame.alpha_composite(
            back,
            dest=(int(round(es_ox + ORIGIN_X)), int(round(es_oy + ORIGIN_Y))),
        )

        # 3) Hanging monsters (z=0, sandwiched cleanly behind ForegroundLeaves)
        boxes = []
        for slot_name, mpath, mscale, mgrip, _ in monsters:
            box = place_monster_from_branch(
                frame, mpath, PERCH_SLOTS_ES[slot_name], mscale, mgrip, es_ox, es_oy
            )
            boxes.append((slot_name, box))

        # 4) Foreground leaves (z=1)
        frame.alpha_composite(
            front,
            dest=(int(round(es_ox + ORIGIN_X)), int(round(es_oy + ORIGIN_Y))),
        )

        # 5) Safety HUD overlays (TopBar, HandCards, HP bars, Intents, Perch crosshairs)
        if draw_guides:
            overlay = Image.new("RGBA", frame.size, (0, 0, 0, 0))
            draw = ImageDraw.Draw(overlay)
            draw.rectangle([0, 0, viewport_w, 82], fill=(10, 15, 22, 95), outline=(140, 210, 255, 170), width=2)
            draw.text((20, 28), f"TopBar Safe Zone (y <= 82) | {spec_name} ({viewport_w}x{viewport_h})", fill=(215, 240, 255, 230))
            draw.rectangle([340, viewport_h - 215, viewport_w - 340, viewport_h], fill=(20, 12, 10, 80), outline=(255, 195, 110, 165), width=2)
            draw.text((360, viewport_h - 205), "Hand Cards Safe Zone (y >= 865)", fill=(255, 220, 160, 225))
            draw.line([(int(es_ox + 850), 82), (int(es_ox + 850), viewport_h - 215)], fill=(120, 255, 170, 120), width=2)
            draw.text((int(es_ox + 680), 95), "Player Zone (x < 850)", fill=(160, 255, 195, 210))

            for slot_name, (px, py) in PERCH_SLOTS_ES.items():
                cx, cy = int(round(es_ox + px)), int(round(es_oy + py))
                draw.ellipse([cx - 6, cy - 6, cx + 6, cy + 6], outline=(255, 235, 90, 230), width=2)
                draw.line([(cx - 14, cy), (cx + 14, cy)], fill=(255, 235, 90, 200), width=1)
                draw.line([(cx, cy - 14), (cx, cy + 14)], fill=(255, 235, 90, 200), width=1)
                draw.text((cx + 10, cy - 16), f"{slot_name}({int(px)},{int(py)})", fill=(255, 245, 140, 235))

            for slot_name, _ in boxes:
                gx, gy = GROUND_SLOTS_ES[slot_name]
                px, py = PERCH_SLOTS_ES[slot_name]
                hx, hy = int(round(es_ox + gx)), int(round(es_oy + gy))
                draw.rectangle([hx - 78, hy + 10, hx + 78, hy + 30], fill=(135, 28, 30, 190), outline=(245, 225, 190, 220), width=2)
                draw.text((hx - 24, hy + 14), "HP BAR", fill=(255, 245, 235, 230))
                ix, iy = int(round(es_ox + px)), int(round(es_oy + py - 72))
                draw.rounded_rectangle([ix - 28, iy - 22, ix + 28, iy + 22], radius=8, fill=(215, 65, 45, 190), outline=(255, 240, 210, 230), width=2)
                draw.text((ix - 16, iy - 6), "INT", fill=(255, 250, 240, 245))

            frame.alpha_composite(overlay)

        return frame.convert("RGB")

    worm_master = MONSTER_MASTERS_DIR / "hanging_worm" / "hanging_worm_master.png"
    cocoon_master = MONSTER_MASTERS_DIR / "hanging_cocoon" / "hanging_cocoon_master.png"
    moth_master = MONSTER_MASTERS_DIR / "bloodwing_moth" / "bloodwing_moth_master.png"

    worm_grip = (545.0, 190.0)
    cocoon_grip = (520.0, 175.0)
    moth_grip = (535.0, 245.0)

    worms_preview = render_encounter(
        "2x Hanging Worms (Weak)",
        [
            ("left", worm_master, 0.27, worm_grip, (0.88, 0.85)),
            ("right", worm_master, 0.29, worm_grip, (0.94, 0.88)),
        ],
        draw_guides=True,
    )
    out_main.parent.mkdir(parents=True, exist_ok=True)
    worms_preview.save(out_main, quality=92)
    print(f"Saved main staging preview: {out_main}")

    if out_strip is not None:
        cocoon_preview = render_encounter(
            "Solo Hanging Cocoon (Weak)",
            [("center", cocoon_master, 0.30, cocoon_grip, (1.08, 0.95))],
            draw_guides=True,
        )
        moth_preview = render_encounter(
            "Solo Bloodwing Moth (Normal)",
            [("center", moth_master, 0.33, moth_grip, (1.22, 1.05))],
            draw_guides=True,
        )
        uw_preview = render_encounter(
            "21:9 Ultrawide Bleed Check (2580x1080)",
            [
                ("left", worm_master, 0.27, worm_grip, (0.88, 0.85)),
                ("right", worm_master, 0.29, worm_grip, (0.94, 0.88)),
            ],
            draw_guides=True,
            viewport_w=2580,
            viewport_h=1080,
        )
        tw, th = 960, 540
        sheet = Image.new("RGB", (tw * 2, th * 2), (18, 22, 18))
        sheet.paste(worms_preview.resize((tw, th), Image.Resampling.LANCZOS), (0, 0))
        sheet.paste(cocoon_preview.resize((tw, th), Image.Resampling.LANCZOS), (tw, 0))
        sheet.paste(moth_preview.resize((tw, th), Image.Resampling.LANCZOS), (0, th))
        uw_fit = uw_preview.resize((tw, int(round(tw * 1080 / 2580))), Image.Resampling.LANCZOS)
        sheet.paste(uw_fit, (tw, th + (th - uw_fit.height) // 2))
        out_strip.parent.mkdir(parents=True, exist_ok=True)
        sheet.save(out_strip, quality=90)
        print(f"Saved 4-panel verification sheet: {out_strip}")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output-dir", type=Path, default=OUTPUT_DIR)
    parser.add_argument("--preview", type=Path, default=None)
    parser.add_argument("--strip", type=Path, default=None)
    args = parser.parse_args()

    out_dir: Path = args.output_dir
    out_dir.mkdir(parents=True, exist_ok=True)

    back, front = build_branch_layers()
    shadow = build_contact_shadow(256, 96)

    back_path = out_dir / "overgrowth_branch_back.png"
    front_path = out_dir / "overgrowth_branch_front_leaves.png"
    shadow_path = out_dir / "contact_shadow.png"

    back.save(back_path)
    front.save(front_path)
    shadow.save(shadow_path)

    print(f"Wrote {back_path} ({back.size})")
    print(f"Wrote {front_path} ({front.size})")
    print(f"Wrote {shadow_path} ({shadow.size})")

    if args.preview is not None:
        render_staging_preview(back, front, shadow, args.preview, args.strip)


if __name__ == "__main__":
    main()
