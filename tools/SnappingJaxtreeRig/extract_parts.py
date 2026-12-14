"""V12 Slender Hanging-Vine Colossal Right-Wall Faceless Jaxtree Part Extractor for ThingsSnappingJaxtree.
- 1344x756 colossal right-wall ancient Overgrowth tree (`jaxtree_body_v11_rgba.png`) matching the user's layout sketch:
  * Monumental braided-bark trunk wall anchored flush off the RIGHT edge (`x = 74%..100%+` with seamless +280px ultrawide right bleed) and TOP edge (`y = 0%..20%` with seamless +110px canopy sway bleed!).
  * Dramatic sweeping concave base root extending far left (`x = 39%..100%+`) with organic mossy floor contour & soft vanilla contact shadow (`root_shadow`).
  * Overhanging olive-emerald canopy ceiling with 4 russet Jaxfruit calyxes (`x = 606, 705, 818, 923`).
  * 100% unbroken slender braided Overgrowth vine (`jaxtree_vine_v12_rgba.png`) CIE-Lab unified (`ΔE < 1.5`) to the upper canopy bough,
    anchored high up at `(995, 142)` behind `trunk_vine_collar` in a `+54°` down-left diagonal setup pose so it hangs naturally at rest and lifts cleanly on attacks."""
from __future__ import annotations

import json
import math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
PARTS = HERE / "parts"
PARTS.mkdir(parents=True, exist_ok=True)
(HERE / "out").mkdir(parents=True, exist_ok=True)

BODY_V11_PATH = ROOT / "source_assets/monsters/snapping_jaxtree/jaxtree_body_v11_rgba.png"
VINE_V12_PATH = ROOT / "source_assets/monsters/snapping_jaxtree/jaxtree_vine_v12_rgba.png"
VF_PATH = ROOT / "source_assets/monsters/snapping_jaxtree/jaxtree_vine_fruits_rgba.png"
SHRIVELED_PATH = ROOT / "source_assets/monsters/snapping_jaxtree/v16_shriveled_fruits.png"
V23_EMERGE_VINES_PATH = ROOT / "source_assets/monsters/snapping_jaxtree/v23_emerge_vines_src.png"
V24_THORN_SPEARS_PATH = ROOT / "source_assets/monsters/snapping_jaxtree/v24_thorn_spears_src.png"
V23_EARTH_CRATERS_PATH = ROOT / "source_assets/monsters/snapping_jaxtree/v23_earth_craters_src.png"
V14_SRC = ROOT / "source_assets/monsters/snapping_jaxtree"
VANILLA_VFX_DIR = Path(r"D:\Things\Things-Workspace\STS2-V111\images\vfx")
VANILLA_BLOB_PATH = VANILLA_VFX_DIR / "monsters/snapping_jaxfruit/snapping_jaxfruit_blob.png"
COMPANION_VINE_SPECS = [
    # (part_name, filename, anchor_x, anchor_y, target_h, top_burial, depth_shade)
    ("hang_vine_1", "jaxtree_hv1_shoot_rgba.png", 556.0, 114.0, 168, 22, 0.24),
    ("hang_vine_2", "jaxtree_hv2_forked_rgba.png", 762.0, 148.0, 265, 28, 0.26),
    ("hang_vine_3", "jaxtree_hv3_mossy_rgba.png", 952.0, 138.0, 325, 30, 0.22),
    ("hang_vine_4", "jaxtree_hv4_branch_rgba.png", 1120.0, 132.0, 245, 28, 0.14),
    ("hang_vine_5", "jaxtree_hv5_right_rgba.png", 1270.0, 148.0, 215, 26, 0.26),
]
TOP_BLEED = 110
RIGHT_BLEED = 280
VINE_V0 = (995.0, 142.0)
VINE_SETUP_DEG = 54.0
VINE_BURIAL = 115.0
VINE_TARGET_W = 880
VINE_SEG = 65.0
VINE_N_BONES = 12


def poly_mask(shape: tuple[int, int], pts: list[tuple[float, float]]) -> np.ndarray:
    h, w = shape
    m = Image.new("L", (w, h), 0)
    ImageDraw.Draw(m).polygon(pts, fill=255)
    return np.array(m, dtype=np.float32) / 255.0


def decontaminate_alpha_edges(rgba: np.ndarray, iters: int = 5, strip_opaque_fringe: bool = True) -> np.ndarray:
    """Replace pale anti-aliasing RGB on boundary pixels with nearest dark interior bark/leaf color,
    and strip any 1-2px pale silhouette fringe left from white-backdrop extraction -> ZERO white outline on dark Overgrowth bg!"""
    out = rgba.copy()
    a = out[..., 3].copy()
    rgb = out[..., :3].astype(np.float32)

    if strip_opaque_fringe:
        fg = (a > 24).astype(np.uint8)
        dist_in = cv2.distanceTransform(fg, cv2.DIST_L2, 3)
        lum = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
        sat = np.max(rgb, axis=2) - np.min(rgb, axis=2)
        deep_fg = (dist_in >= 2.8).astype(np.float32)
        k7 = np.ones((7, 7), np.float32)
        inner_lum = cv2.filter2D(lum * deep_fg, -1, k7, borderType=cv2.BORDER_REPLICATE) / np.maximum(
            cv2.filter2D(deep_fg, -1, k7, borderType=cv2.BORDER_REPLICATE), 1e-4
        )
        fringe = (dist_in > 0.0) & (dist_in <= 1.85) & (
            ((lum > inner_lum + 18.0) & (lum > 74.0)) | ((lum > 175.0) & (sat < 38.0))
        )
        a = np.where(fringe, 0, a).astype(np.uint8)
        fg2 = (a > 24).astype(np.uint8)
        dist2 = cv2.distanceTransform(fg2, cv2.DIST_L2, 3)
        outer_ring = (dist2 > 0.0) & (dist2 <= 1.55)
        a = np.where(outer_ring & (lum > inner_lum + 12.0), np.minimum(a, 180), a).astype(np.uint8)
        out[..., 3] = a

    valid = (a >= 235).astype(np.float32)
    cur_rgb = rgb * valid[..., None]
    cur_w = valid.copy()
    k = np.ones((3, 3), dtype=np.float32)
    for _ in range(iters):
        sum_w = cv2.filter2D(cur_w, -1, k, borderType=cv2.BORDER_REPLICATE)
        for c in range(3):
            sum_c = cv2.filter2D(cur_rgb[..., c], -1, k, borderType=cv2.BORDER_REPLICATE)
            fill = (cur_w < 0.5) & (sum_w > 0.01)
            cur_rgb[..., c] = np.where(fill, sum_c / np.maximum(sum_w, 1e-5), cur_rgb[..., c])
        cur_w = np.where((cur_w < 0.5) & (sum_w > 0.01), 1.0, cur_w)
    edge = (a > 0) & (a < 235) & (cur_w > 0.5)
    for c in range(3):
        out[..., c] = np.where(edge, np.clip(np.round(cur_rgb[..., c]), 0, 255).astype(np.uint8), out[..., c])
    out[a < 4, :] = 0
    return out


def build_v11_extended_body(body_rgba: np.ndarray) -> np.ndarray:
    """Extend V11's 1344x756 right-wall tree cleanly by +TOP_BLEED upward (sway-safe canopy ceiling)
    and +RIGHT_BLEED rightward (21:9 / 32:15 ultrawide-safe dark bark & foliage depth), plus soften the ruler-flat
    bottom root cut at y=601 into a subtle organic mossy Overgrowth root contour!
    Returns (H + TOP_BLEED, W + RIGHT_BLEED, 4) anchored at canvas offset (ox=0, oy=-TOP_BLEED)."""
    h, w = body_rgba.shape[:2]  # 756 x 1344
    work = body_rgba.copy()

    # 1) Organic subtle mossy contour along the flat floor cut at y=589..601 (never ruler-straight!)
    xx_w = np.arange(w, dtype=np.float32)
    wave_bot = (
        600.0
        - 3.8 * np.sin(xx_w * 0.032 + 0.5)
        - 2.6 * np.sin(xx_w * 0.087 + 1.9)
        - 1.6 * np.cos(xx_w * 0.165)
    )
    # Keep the far-left slender root tip (x < 610) completely intact
    wave_bot = np.where(xx_w < 610.0, 603.0, wave_bot)
    yy_w = np.arange(h, dtype=np.float32)[:, None]
    soft_bot = np.clip((wave_bot[None, :] - yy_w) / 3.2, 0.0, 1.0)
    work[..., 3] = np.clip(np.round(work[..., 3].astype(np.float32) * soft_bot), 0, 255).astype(np.uint8)

    # 2) Build extended canvas (oy = -TOP_BLEED, ox = 0)
    eh, ew = h + TOP_BLEED, w + RIGHT_BLEED
    ext = np.zeros((eh, ew, 4), dtype=np.uint8)
    ext[TOP_BLEED : TOP_BLEED + h, :w] = work

    # 3) Seamless +TOP_BLEED canopy foliage extension above y=0 (strip any russet calyxes from mirrored source!)
    top_src = work[:TOP_BLEED, :, :].copy()
    ts_rgb = top_src[..., :3].astype(np.float32)
    is_calyx = (top_src[..., 3] > 80) & ((ts_rgb[..., 0] - ts_rgb[..., 1]) > 14.0)
    if is_calyx.any():
        # Replace any calyx pixels in top strip with deep Overgrowth canopy leaf color
        top_src[is_calyx, 0] = 36
        top_src[is_calyx, 1] = 52
        top_src[is_calyx, 2] = 28
    top_flip = top_src[::-1, :, :].copy()
    # Gentle horizontal shift wave so reflected foliage looks organic, then fade deeper into dark forest shadow
    ty = np.arange(TOP_BLEED, dtype=np.float32)[:, None]
    u_top = 1.0 - (ty / float(TOP_BLEED))  # 0 at y=0, 1 at y=-TOP_BLEED
    dark_top = 1.0 - 0.42 * (u_top ** 1.2)
    top_flip_f = top_flip.astype(np.float32)
    top_flip_f[..., :3] = top_flip_f[..., :3] * dark_top[..., None] + np.array([12.0, 22.0, 14.0]) * (1.0 - dark_top[..., None])
    ext[:TOP_BLEED, :w] = np.clip(np.round(top_flip_f), 0, 255).astype(np.uint8)

    # 4) Seamless +RIGHT_BLEED ultrawide continuation past x=1344 (dark shadowy bark & canopy depth)
    right_src = ext[:, w - RIGHT_BLEED : w, :].copy()
    right_flip = right_src[:, ::-1, :].copy()
    # Gently smooth the mirror seam and darken progressively rightward into deep Overgrowth shadow
    rx = np.arange(RIGHT_BLEED, dtype=np.float32)[None, :]
    u_r = rx / float(RIGHT_BLEED)  # 0 at x=1344, 1 at x=1344+RIGHT_BLEED
    dark_r = 1.0 - 0.58 * (u_r ** 1.15)
    rf_f = right_flip.astype(np.float32)
    # Mute any reflected bright coral cracks in the far off-screen bleed so the main trunk chest stays focal
    rf_lab = cv2.cvtColor(right_flip[..., :3], cv2.COLOR_RGB2LAB).astype(np.float32)
    w_rc = np.clip((rf_lab[..., 1] - 134.0) / 10.0, 0.0, 1.0)
    rf_f[..., :3] = rf_f[..., :3] * (1.0 - 0.72 * w_rc[..., None]) + np.array([42.0, 40.0, 26.0]) * (0.72 * w_rc[..., None])
    rf_f[..., :3] = rf_f[..., :3] * dark_r[..., None] + np.array([11.0, 20.0, 14.0]) * (1.0 - dark_r[..., None])
    ext[:, w:] = np.clip(np.round(rf_f), 0, 255).astype(np.uint8)
    # Feather the 12px seam at x=w smoothly
    seam = cv2.GaussianBlur(ext[:, w - 12 : w + 12, :3], (7, 7), 0)
    ext[:, w - 6 : w + 6, :3] = seam[:, 6:18, :]
    ext[ext[..., 3] < 4, :] = 0
    return ext


def relight_body_to_overgrowth(body_rgba: np.ndarray) -> np.ndarray:
    """Physically motivated Overgrowth forest relighting for V11 Colossal Right-Wall Tree (`ext` space, oy=-TOP_BLEED):
    - Gentle cool misty Overgrowth atmosphere cooling while protecting vivid coral-salmon sap cracks & russet calyxes!
    - Left-lit cool olive-ochre bark flank facing the arena, deep cool emerald underside under the overhanging canopy ceiling,
      canopy-cast shadow band over the upper trunk shoulder, deep forest depth shadow rightward past x=1220,
      and damp mossy ground-contact occlusion along the sweeping root base (y=535..601)!"""
    h, w = body_rgba.shape[:2]
    a = body_rgba[..., 3]
    yy_raw, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    yy = yy_raw - float(TOP_BLEED)  # native 1344x756 Y coordinate!

    lab = cv2.cvtColor(body_rgba[..., :3], cv2.COLOR_RGB2LAB).astype(np.float32)
    L, A, B = lab[..., 0], lab[..., 1], lab[..., 2]

    # Protect warm coral-salmon sap cracks & dark-russet calyxes
    w_red = np.clip((A - 133.0) / 10.0, 0.0, 1.0)
    w_nonred = 1.0 - w_red

    # 1) Gentle Overgrowth forest atmosphere cooling (keeps V11's already-rich olive gouache crisp, never muddy!)
    A_cool = A - 2.4 * w_nonred
    B_cool = B - 5.8 * w_nonred
    L_base = L * (1.0 - 0.11 * w_nonred) - 2.5 * w_nonred

    lab_cool = np.stack([np.clip(L_base, 0.0, 255.0), np.clip(A_cool, 0.0, 255.0), np.clip(B_cool, 0.0, 255.0)], axis=-1).astype(np.uint8)
    work = cv2.cvtColor(lab_cool, cv2.COLOR_LAB2RGB).astype(np.float32)

    # 2) Directional Overgrowth forest shading field
    alpha_f = (a > 30).astype(np.float32)
    alpha_blur = cv2.GaussianBlur(alpha_f, (81, 81), 24.0)
    gy, gx = np.gradient(alpha_blur)
    sky_face = np.clip((-gy * 0.72 - gx * 0.68) * 26.0, 0.0, 1.0) * np.clip((580.0 - yy) / 420.0, 0.0, 1.0)
    sky_face = cv2.GaussianBlur(sky_face, (35, 35), 10.0)

    # Canopy underside shadow (y=85..210)
    in_canopy = np.clip((225.0 - yy) / 80.0, 0.0, 1.0)
    canopy_under = np.clip((yy - 60.0) / 125.0, 0.0, 1.0) * in_canopy

    # Overhead canopy-cast shadow band across upper trunk neck (y=115..255, x=960..1400)
    ao_canopy_cast = (
        np.exp(-0.5 * ((yy - 185.0) / 72.0) ** 2)
        * np.clip((xx - 940.0) / 100.0, 0.0, 1.0)
    )

    # Rightward deep ancient-trunk cylindrical falloff (facing arena left is lit, deep right bark drops into shadow)
    trunk_right_shadow = (
        np.clip((xx - 1175.0) / 260.0, 0.0, 1.0)
        * np.clip((yy - 150.0) / 110.0, 0.0, 1.0)
    )
    trunk_left_key = (
        np.exp(-0.5 * ((xx - 1035.0) / 115.0) ** 2)
        * np.exp(-0.5 * ((yy - 395.0) / 155.0) ** 2)
    )

    # Damp mossy ground-contact occlusion along sweeping root floor (y=535..602)
    root_ao = np.clip((yy - 535.0) / 68.0, 0.0, 1.0) ** 1.4
    root_bottom_edge = np.clip(gy * 32.0, 0.0, 1.0) * np.clip((yy - 520.0) / 65.0, 0.0, 1.0)
    root_ao = np.clip(root_ao + 0.45 * root_bottom_edge, 0.0, 1.0)

    cool_shadow = np.clip(
        0.28 * canopy_under
        + 0.28 * ao_canopy_cast
        + 0.36 * trunk_right_shadow,
        0.0,
        0.52,
    ) * (1.0 - 0.65 * w_red)

    moss_ground = np.clip(0.40 * root_ao, 0.0, 0.46) * (1.0 - 0.55 * w_red)

    shadow_col = np.array([13.0, 27.0, 19.0], dtype=np.float32)
    moss_col = np.array([17.0, 28.0, 12.0], dtype=np.float32)
    work = work * (1.0 - cool_shadow[..., None]) + shadow_col * cool_shadow[..., None]
    work = work * (1.0 - moss_ground[..., None]) + moss_col * moss_ground[..., None]

    # Cool-emerald top-left skylight rim along left bark flank & sweeping root top ridge
    key_boost = np.clip(0.14 * sky_face + 0.09 * trunk_left_key, 0.0, 0.20) * w_nonred
    key_tint = np.array([0.92, 1.08, 1.01], dtype=np.float32)
    work = work * (1.0 + key_boost[..., None] * key_tint) + key_boost[..., None] * np.array([5.0, 13.0, 9.0], dtype=np.float32)

    # Vivid pop on coral-salmon sap fissures
    sap_pop = w_red * np.clip((L - 68.0) / 88.0, 0.0, 1.0)
    work[..., 0] += sap_pop * 14.0
    work[..., 1] += sap_pop * 2.0
    work[..., 2] += sap_pop * 3.0

    lum_w = 0.299 * work[..., 0] + 0.587 * work[..., 1] + 0.114 * work[..., 2]
    crev = np.clip((50.0 - lum_w) / 36.0, 0.0, 1.0) * w_nonred * 0.22
    work = work * (1.0 - crev[..., None]) + shadow_col * crev[..., None]

    out = np.dstack([np.clip(np.round(work), 0, 255).astype(np.uint8), a])
    out[a < 4, :] = 0
    m = a > 180
    l_after = cv2.cvtColor(out[..., :3][m].reshape(-1, 1, 3), cv2.COLOR_RGB2LAB).reshape(-1, 3).astype(np.float32)
    print(
        f"  [Overgrowth Relight V11] Body RGB={out[...,:3][m].mean(0).round(1)} | "
        f"L(p10/p50/p90)={np.percentile(l_after[:,0],[10,50,90]).round(1)} a={l_after[:,1].mean():.1f} b={l_after[:,2].mean():.1f}"
    )
    return out


def relight_fruit_to_overgrowth(fruit_rgba: np.ndarray) -> np.ndarray:
    """Match hanging Jaxfruits to the cool top-left Overgrowth skylight & deeper plum-emerald forest underside!"""
    h, w = fruit_rgba.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u = xx / max(w - 1.0, 1.0)
    v = yy / max(h - 1.0, 1.0)
    a = fruit_rgba[..., 3]
    lab = cv2.cvtColor(fruit_rgba[..., :3], cv2.COLOR_RGB2LAB).astype(np.float32)
    w_coral = np.clip((lab[..., 1] - 146.0) / 14.0, 0.0, 1.0) * np.clip((lab[..., 0] - 95.0) / 60.0, 0.0, 1.0)

    work = fruit_rgba[..., :3].astype(np.float32)
    # Cool top-left highlight, deep moody underside shadow (right/bottom) matching vanilla snapping_jaxfruit!
    under = np.clip((0.55 * v + 0.45 * u - 0.36) / 0.64, 0.0, 1.0) * (1.0 - 0.72 * w_coral)
    top_l = np.clip((0.62 - 0.55 * v - 0.45 * u) / 0.55, 0.0, 1.0) * (1.0 - 0.5 * w_coral)
    shadow_col = np.array([18.0, 22.0, 28.0], dtype=np.float32)
    work = work * (1.0 - 0.32 * under[..., None]) + shadow_col * (0.32 * under[..., None])
    work = work * (1.0 + 0.07 * top_l[..., None] * np.array([0.92, 1.05, 1.02], dtype=np.float32))
    # Slightly darken overall value ~8% so fruits nestle naturally under V10's shady canopy while coral seams pop!
    work = work * (0.91 + 0.09 * w_coral[..., None])
    out = np.dstack([np.clip(np.round(work), 0, 255).astype(np.uint8), a])
    out[a < 4, :] = 0
    return out


def make_root_contact_shadow(body_rgba: np.ndarray) -> np.ndarray:
    """Authentic vanilla-STS2 soft painted elliptical ground contact shadow spanning V11's entire sweeping floor root
    (`x = 515..1624, y = 576..636` in native coords, returned in `ext` space oy=-TOP_BLEED)."""
    h, w = body_rgba.shape[:2]
    yy_raw, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    yy = yy_raw - float(TOP_BLEED)

    # 1. Wide ambient floor shadow under the massive trunk base & sweeping concave root (x=520..1620, y=603)
    core_d = np.sqrt(((xx - 1150.0) / 620.0) ** 2 + ((yy - 604.0) / 34.0) ** 2)
    core_a = np.clip(1.0 - core_d, 0.0, 1.0) ** 1.55 * 0.68

    # 2. Deep contact occlusion right beneath the colossal right-wall trunk base (x=900..1620)
    deep_d = np.sqrt(((xx - 1260.0) / 380.0) ** 2 + ((yy - 602.0) / 22.0) ** 2)
    deep_a = np.clip(1.0 - deep_d, 0.0, 1.0) ** 1.45 * 0.46

    # 3. Root-silhouette-hugging contact shadow projected 7px downward onto the flagstones
    root_a = (body_rgba[..., 3].astype(np.float32) / 255.0) * np.clip((yy - 548.0) / 38.0, 0.0, 1.0)
    proj = np.zeros_like(root_a)
    proj[7:, :] = root_a[:-7, :]
    proj = cv2.GaussianBlur(proj, (31, 19), 9.0) * 0.64

    alpha = np.clip(core_a + deep_a + proj, 0.0, 0.80) * 255.0
    out = np.zeros((h, w, 4), dtype=np.uint8)
    out[..., 0] = 9
    out[..., 1] = 17
    out[..., 2] = 10
    out[..., 3] = np.clip(np.round(alpha), 0, 255).astype(np.uint8)
    out[out[..., 3] < 4, :] = 0
    return out


def extract_layer(src: np.ndarray, mask: np.ndarray, feather: int = 21) -> np.ndarray:
    m = mask.astype(np.float32)
    if feather > 1:
        k = feather if feather % 2 == 1 else feather + 1
        m = cv2.GaussianBlur(m, (k, k), 0)
    out = src.astype(np.float32).copy()
    out[..., 3] *= np.clip(m, 0.0, 1.0)
    out[out[..., 3] < 4.0, :] = 0.0
    return np.clip(out, 0, 255).astype(np.uint8)


def save_part_at(name: str, arr: np.ndarray, ox: int, oy: int, meta: dict) -> None:
    ys, xs = np.where(arr[..., 3] > 6)
    if len(xs) == 0:
        raise RuntimeError(f"Empty part: {name}")
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    crop = arr[y0:y1, x0:x1]
    Image.fromarray(crop, "RGBA").save(PARTS / f"{name}.png")
    meta[name] = {
        "x": int(ox + x0),
        "y": int(oy + y0),
        "w": int(x1 - x0),
        "h": int(y1 - y0),
    }
    print(f"  {name:24s}: ({ox + x0:4d},{oy + y0:4d}) {x1 - x0:4d}x{y1 - y0:4d}")


def save_part(name: str, arr: np.ndarray, meta: dict) -> None:
    save_part_at(name, arr, 0, 0, meta)


def harmonize_vine_to_v10_tree(
    vine_rgba: np.ndarray,
    trunk_rgba: np.ndarray,
    canopy_rgba: np.ndarray,
) -> np.ndarray:
    """Exact CIE-Lab Reinhard transfer locking V10 branch's braided olive-ochre wood & leaves directly to V10's Overgrowth-relit
    upper Y-fork (`ΔE < 1.5`), followed by cylindrical top-skylight / bottom-emerald-shadow directional shading!"""
    rgb = vine_rgba[..., :3].copy()
    alpha = vine_rgba[..., 3]
    opaque = alpha > 160

    lab = cv2.cvtColor(rgb, cv2.COLOR_RGB2LAB).astype(np.float32)
    L, A, B = lab[..., 0], lab[..., 1], lab[..., 2]

    w_red = np.clip((A - 135.5) / 8.5, 0.0, 1.0)
    w_leaf = np.clip((123.5 - A) / 4.5, 0.0, 1.0) * (1.0 - w_red)
    w_bark = np.clip(1.0 - w_red - w_leaf, 0.0, 1.0)

    th, tw = trunk_rgba.shape[:2]
    tyy, txx = np.mgrid[0:th, 0:tw]
    ta = trunk_rgba[..., 3]
    t_lab = cv2.cvtColor(trunk_rgba[..., :3], cv2.COLOR_RGB2LAB).astype(np.float32)

    # Sample V11's Overgrowth-relit colossal trunk wall bark around the branch socket (x=1020..1240, native y=220..440)
    m_tbark = (ta > 200) & (txx >= 1020) & (txx <= 1240) & (tyy >= 220 + TOP_BLEED) & (tyy <= 440 + TOP_BLEED) & (t_lab[..., 1] < 132.0)
    t_bark_lab = t_lab[m_tbark]
    tb_mean = t_bark_lab.mean(axis=0)
    tb_std = np.maximum(t_bark_lab.std(axis=0), 1.0)

    # Sample V11's Overgrowth-relit overhanging canopy leaves (x=540..1280, native y=10..150)
    ca = canopy_rgba[..., 3]
    c_lab = cv2.cvtColor(canopy_rgba[..., :3], cv2.COLOR_RGB2LAB).astype(np.float32)
    m_cleaf = (ca > 200) & (txx >= 540) & (txx <= 1280) & (tyy >= 10 + TOP_BLEED) & (tyy <= 150 + TOP_BLEED) & (c_lab[..., 1] < 120.0)
    c_leaf_lab = c_lab[m_cleaf]
    cl_mean = c_leaf_lab.mean(axis=0)
    cl_std = np.maximum(c_leaf_lab.std(axis=0), 1.0)

    m_vbark = opaque & (w_bark > 0.65)
    vb_mean = lab[m_vbark].mean(axis=0)
    vb_std = np.maximum(lab[m_vbark].std(axis=0), 1.0)

    m_vleaf = opaque & (w_leaf > 0.65)
    vl_mean = lab[m_vleaf].mean(axis=0) if m_vleaf.any() else cl_mean
    vl_std = np.maximum(lab[m_vleaf].std(axis=0), 1.0) if m_vleaf.any() else cl_std

    # 1) Bark -> lock to V10 relit upper Y-fork wood (slightly lifted +3 L so protruding vine stays hero-readable in Overgrowth light!)
    bark_lab = np.empty_like(lab)
    bark_lab[..., 0] = (L - vb_mean[0]) * (min(float(tb_std[0]) * 1.12, 28.0) / vb_std[0]) + (float(tb_mean[0]) + 3.0)
    bark_lab[..., 1] = (A - vb_mean[1]) * (min(float(tb_std[1]), 4.0) / vb_std[1]) + float(tb_mean[1])
    bark_lab[..., 2] = (B - vb_mean[2]) * (min(float(tb_std[2]), 5.2) / vb_std[2]) + float(tb_mean[2])
    bark_lab = 0.98 * bark_lab + 0.02 * lab

    # 2) Preserve vivid russet calyx claw & flat matte coral-salmon sap vein with subtle forest-depth polish
    red_lab = lab.copy()
    red_lab[..., 0] = np.clip(red_lab[..., 0] * 0.94, 0.0, 255.0)

    # 3) Sage leaves -> harmonize directly to V10 Overgrowth-relit canopy leaves
    leaf_lab = np.empty_like(lab)
    leaf_lab[..., 0] = (L - vl_mean[0]) * (min(float(cl_std[0]), 20.0) / vl_std[0]) + float(cl_mean[0])
    leaf_lab[..., 1] = (A - vl_mean[1]) * (min(float(cl_std[1]), 3.5) / vl_std[1]) + float(cl_mean[1])
    leaf_lab[..., 2] = (B - vl_mean[2]) * (min(float(cl_std[2]), 4.5) / vl_std[2]) + float(cl_mean[2])
    leaf_lab = 0.85 * leaf_lab + 0.15 * lab

    out_lab = bark_lab * w_bark[..., None] + red_lab * w_red[..., None] + leaf_lab * w_leaf[..., None]
    out_lab = np.clip(out_lab, 0.0, 255.0).astype(np.uint8)
    out_rgb = cv2.cvtColor(out_lab, cv2.COLOR_LAB2RGB).astype(np.float32)

    # 4) Cylindrical top-to-bottom Overgrowth directional shading along the vine shaft:
    #    top catches cool misty skylight (+7%), underside drops into cool forest-emerald shadow (-22%)!
    vh, vw = out_rgb.shape[:2]
    a_f = (alpha > 30).astype(np.float32)
    col_sum = a_f.sum(axis=0)
    yy_col = np.arange(vh, dtype=np.float32)[:, None]
    cy = np.where(col_sum > 8.0, (a_f * yy_col).sum(axis=0) / np.maximum(col_sum, 1.0), vh * 0.5)
    # Local vertical half-thickness per column
    half_h = np.maximum(col_sum * 0.5, 18.0)
    v_rel = np.clip((yy_col - cy[None, :]) / half_h[None, :], -1.0, 1.0)
    top_rim = np.clip(-v_rel, 0.0, 1.0) ** 1.3 * (1.0 - 0.65 * w_red)
    bot_shd = np.clip(v_rel, 0.0, 1.0) ** 1.2 * (1.0 - 0.65 * w_red)
    # Also softly darken far-right buried root collar so it merges invisibly under the shady canopy Y-fork!
    u_root_shd = np.clip((np.arange(vw, dtype=np.float32)[None, :] - (vw - 240.0)) / 240.0, 0.0, 1.0) * 0.22 * (1.0 - 0.6 * w_red)
    shd = np.clip(0.24 * bot_shd + u_root_shd, 0.0, 0.42)

    shadow_col = np.array([13.0, 27.0, 19.0], dtype=np.float32)
    out_rgb = out_rgb * (1.0 - shd[..., None]) + shadow_col * shd[..., None]
    out_rgb = out_rgb * (1.0 + 0.09 * top_rim[..., None] * np.array([0.92, 1.08, 1.01], dtype=np.float32))
    out_rgb = np.clip(np.round(out_rgb), 0, 255).astype(np.uint8)

    out = np.dstack([out_rgb, alpha]).astype(np.uint8)
    post_bark_lab = cv2.cvtColor(out_rgb[m_vbark].reshape(-1, 1, 3), cv2.COLOR_RGB2LAB).reshape(-1, 3).mean(axis=0)
    print(
        f"  [CIE-Lab Unify V10] Upper-fork Lab={tb_mean.round(1)} | "
        f"Pre-branch Lab={vb_mean.round(1)} -> Post-branch Lab={post_bark_lab.round(1)}"
    )
    return out


def build_unbroken_giant_vine(
    branch_rgba: np.ndarray,
    trunk_rgba: np.ndarray,
    canopy_rgba: np.ndarray,
    target_w: int = VINE_TARGET_W,
) -> np.ndarray:
    """100% UNBROKEN single-piece V18 Overgrowth-lit sinuous liana with gnarled upper-bough collar tapering
    organically into a supple whip-neck (`s_y: 1.06 -> 0.56`) before blossoming into a sleek floral snapping bud."""
    ys, xs = np.where(branch_rgba[..., 3] > 6)
    tight = branch_rgba[int(ys.min()) : int(ys.max()) + 1, int(xs.min()) : int(xs.max()) + 1]
    src = harmonize_vine_to_v10_tree(tight, trunk_rgba, canopy_rgba)
    rh, rw = src.shape[:2]

    a = src[..., 3].astype(np.float32)
    yy = np.arange(rh, dtype=np.float32)[:, None]
    col_sum = a.sum(axis=0)
    cy = np.where(col_sum > 12.0, (a * yy).sum(axis=0) / np.maximum(col_sum, 1.0), rh * 0.5)
    ksize = 441
    cy_smooth = cv2.GaussianBlur(cy.reshape(1, -1).astype(np.float32), (ksize, 1), 110.0, borderType=cv2.BORDER_REPLICATE).ravel()
    target_cy = rh * 0.50
    shift_y = target_cy - cy_smooth

    pad_y = 32
    padded = np.zeros((rh + 2 * pad_y, rw, 4), dtype=np.uint8)
    padded[pad_y : pad_y + rh] = src
    map_x, map_y = np.meshgrid(np.arange(rw, dtype=np.float32), np.arange(rh + 2 * pad_y, dtype=np.float32))
    map_y = map_y - shift_y[None, :]
    straight = cv2.remap(padded, map_x, map_y, interpolation=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))

    ys2 = np.where(straight[..., 3] > 6)[0]
    y0, y1 = max(0, int(ys2.min()) - 4), min(straight.shape[0], int(ys2.max()) + 5)
    cropped = straight[y0:y1, :]
    scale_x = target_w / cropped.shape[1]
    out_h = max(64, int(round(cropped.shape[0] * scale_x)) + 16)
    pad_crop = np.zeros((max(cropped.shape[0] + 24, cropped.shape[0]), cropped.shape[1], 4), dtype=np.uint8)
    pad_crop[12 : 12 + cropped.shape[0]] = cropped
    out_im = Image.fromarray(pad_crop, "RGBA").resize((target_w, out_h), Image.Resampling.LANCZOS)
    arr = np.array(out_im, dtype=np.float32)

    # Organic root-thick to supple-whip-neck taper (u=0 -> bud tip, u=1 -> canopy bark root)
    h_out, w_out = arr.shape[:2]
    xs_u = np.linspace(0.0, 1.0, w_out, dtype=np.float32)
    sy_prof = np.empty_like(xs_u)
    for idx_u, ux in enumerate(xs_u):
        if ux >= 0.80:
            sy_prof[idx_u] = 1.02
        elif ux >= 0.24:
            t_u = (ux - 0.24) / (0.80 - 0.24)
            sm = 0.5 - 0.5 * math.cos(math.pi * t_u)
            sy_prof[idx_u] = 0.80 + (1.02 - 0.80) * sm
        elif ux >= 0.10:
            t_u = (ux - 0.10) / (0.24 - 0.10)
            sm = 0.5 - 0.5 * math.cos(math.pi * t_u)
            sy_prof[idx_u] = 0.88 + (0.80 - 0.88) * sm
        else:
            sy_prof[idx_u] = 0.88

    cy0 = h_out * 0.50
    mx, my = np.meshgrid(np.arange(w_out, dtype=np.float32), np.arange(h_out, dtype=np.float32))
    my_scaled = cy0 + (my - cy0) / sy_prof[None, :]
    arr = cv2.remap(
        arr, mx, my_scaled, interpolation=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0)
    )

    yy2, xx2 = np.mgrid[0:h_out, 0:w_out].astype(np.float32)
    u_fade = np.clip((w_out - 1.0 - xx2) / 86.0, 0.0, 1.0)
    cos_fade = 0.5 - 0.5 * np.cos(math.pi * u_fade)
    u_root = np.clip((xx2 - (w_out - 150.0)) / 150.0, 0.0, 1.0)
    dy_norm = np.abs(yy2 - h_out * 0.50) / max(h_out * 0.50, 1.0)
    tip_trim = np.clip((0.80 - dy_norm) / 0.25, 0.0, 1.0)
    root_vert_mask = (1.0 - u_root) + u_root * (0.5 - 0.5 * np.cos(math.pi * tip_trim))
    arr[..., 3] *= cos_fade * root_vert_mask
    arr[arr[..., 3] < 6.0, :] = 0.0
    return np.clip(arr, 0, 255).astype(np.uint8)


def build_companion_hanging_vine(
    raw_rgba: np.ndarray,
    trunk_rgba: np.ndarray,
    canopy_rgba: np.ndarray,
    anchor_x: float,
    anchor_y: float,
    target_h: int,
    top_burial: int = 26,
    depth_shade: float = 0.22,
) -> tuple[np.ndarray, int, int]:
    """CIE-Lab unify a distinct vertical hanging Overgrowth vine directly to the relit tree, apply depth-tiered
    misty emerald atmosphere shading + top under-canopy occlusion, and align its top stem centroid precisely at `(anchor_x, anchor_y)`."""
    ys, xs = np.where(raw_rgba[..., 3] > 6)
    tight = raw_rgba[int(ys.min()) : int(ys.max()) + 1, int(xs.min()) : int(xs.max()) + 1]
    clean = decontaminate_alpha_edges(tight, iters=4, strip_opaque_fringe=True)

    # CIE-Lab harmonize wood & leaves to V11 Overgrowth tree
    rgb = clean[..., :3]
    alpha = clean[..., 3]
    opaque = alpha > 160
    lab = cv2.cvtColor(rgb, cv2.COLOR_RGB2LAB).astype(np.float32)
    L, A, B = lab[..., 0], lab[..., 1], lab[..., 2]

    w_leaf = np.clip((124.5 - A) / 5.0, 0.0, 1.0)
    w_bark = 1.0 - w_leaf

    th, tw = trunk_rgba.shape[:2]
    tyy, txx = np.mgrid[0:th, 0:tw]
    t_lab = cv2.cvtColor(trunk_rgba[..., :3], cv2.COLOR_RGB2LAB).astype(np.float32)
    m_tb = (trunk_rgba[..., 3] > 200) & (txx >= 1020) & (txx <= 1240) & (tyy >= 220 + TOP_BLEED) & (tyy <= 440 + TOP_BLEED) & (t_lab[..., 1] < 132.0)
    tb_m, tb_s = t_lab[m_tb].mean(axis=0), np.maximum(t_lab[m_tb].std(axis=0), 1.0)

    c_lab = cv2.cvtColor(canopy_rgba[..., :3], cv2.COLOR_RGB2LAB).astype(np.float32)
    m_cl = (canopy_rgba[..., 3] > 200) & (txx >= 540) & (txx <= 1280) & (tyy >= 10 + TOP_BLEED) & (tyy <= 150 + TOP_BLEED) & (c_lab[..., 1] < 120.0)
    cl_m, cl_s = c_lab[m_cl].mean(axis=0), np.maximum(c_lab[m_cl].std(axis=0), 1.0)

    m_vb = opaque & (w_bark > 0.55)
    vb_m = lab[m_vb].mean(axis=0) if m_vb.any() else tb_m
    vb_s = np.maximum(lab[m_vb].std(axis=0), 1.0) if m_vb.any() else tb_s

    m_vl = opaque & (w_leaf > 0.55)
    vl_m = lab[m_vl].mean(axis=0) if m_vl.any() else cl_m
    vl_s = np.maximum(lab[m_vl].std(axis=0), 1.0) if m_vl.any() else cl_s

    bark_lab = np.empty_like(lab)
    bark_lab[..., 0] = (L - vb_m[0]) * (min(float(tb_s[0]) * 1.05, 25.0) / vb_s[0]) + (float(tb_m[0]) - 2.0)
    bark_lab[..., 1] = (A - vb_m[1]) * (min(float(tb_s[1]), 4.0) / vb_s[1]) + float(tb_m[1])
    bark_lab[..., 2] = (B - vb_m[2]) * (min(float(tb_s[2]), 5.0) / vb_s[2]) + float(tb_m[2])
    bark_lab = 0.94 * bark_lab + 0.06 * lab

    leaf_lab = np.empty_like(lab)
    leaf_lab[..., 0] = (L - vl_m[0]) * (min(float(cl_s[0]), 20.0) / vl_s[0]) + float(cl_m[0])
    leaf_lab[..., 1] = (A - vl_m[1]) * (min(float(cl_s[1]), 3.5) / vl_s[1]) + float(cl_m[1])
    leaf_lab[..., 2] = (B - vl_m[2]) * (min(float(cl_s[2]), 4.5) / vl_s[2]) + float(cl_m[2])
    leaf_lab = 0.88 * leaf_lab + 0.12 * lab

    out_lab = np.clip(bark_lab * w_bark[..., None] + leaf_lab * w_leaf[..., None], 0.0, 255.0).astype(np.uint8)
    out_rgb = cv2.cvtColor(out_lab, cv2.COLOR_LAB2RGB).astype(np.float32)

    # Resize cleanly preserving natural slender proportions
    sc = target_h / max(1, clean.shape[0])
    tw_out = max(24, int(round(clean.shape[1] * sc)))
    resized = np.array(
        Image.fromarray(np.dstack([np.clip(np.round(out_rgb), 0, 255).astype(np.uint8), alpha]), "RGBA").resize(
            (tw_out, target_h), Image.Resampling.LANCZOS
        ),
        dtype=np.float32,
    )

    # Depth-tiered Overgrowth atmosphere shading + top under-canopy shade + subtle left skylight / right shadow
    vh, vw = resized.shape[:2]
    yy, xx = np.mgrid[0:vh, 0:vw].astype(np.float32)
    u_x = xx / max(vw - 1.0, 1.0)
    u_y = yy / max(vh - 1.0, 1.0)
    top_ao = np.clip((0.26 - u_y) / 0.26, 0.0, 1.0) ** 1.3 * 0.34
    right_shd = np.clip((u_x - 0.35) / 0.65, 0.0, 1.0) * 0.16
    shd = np.clip(depth_shade + top_ao + right_shd, 0.0, 0.56)
    shadow_col = np.array([13.0, 27.0, 19.0], dtype=np.float32)
    resized[..., :3] = resized[..., :3] * (1.0 - shd[..., None]) + shadow_col * shd[..., None]

    # Soft cosine fade on buried top stem end so roots merge invisibly inside canopy & collar!
    u_top_fade = np.clip(yy / max(float(top_burial * 0.65), 1.0), 0.0, 1.0)
    resized[..., 3] *= 0.5 - 0.5 * np.cos(math.pi * u_top_fade)
    resized[resized[..., 3] < 4.0, :] = 0.0
    out_u8 = np.clip(np.round(resized), 0, 255).astype(np.uint8)

    # Align top stem centroid horizontally to anchor_x, buried upward by top_burial above anchor_y!
    top_band = out_u8[min(vh - 1, top_burial) : min(vh, top_burial + 24), :, 3]
    xs_top = np.where(top_band > 70)[1]
    stem_cx = float(xs_top.mean()) if len(xs_top) else vw * 0.5
    ox = int(round(anchor_x - stem_cx))
    oy = int(round(anchor_y - top_burial))
    return out_u8, ox, oy


def place_vine_diagonal(
    horiz_rgba: np.ndarray,
    v0: tuple[float, float] = VINE_V0,
    deg: float = VINE_SETUP_DEG,
    burial: float = VINE_BURIAL,
) -> tuple[np.ndarray, int, int]:
    """Rigidly rotate horizontal slender vine (pointing LEFT) into exact `+deg` down-left diagonal setup pose
    anchored at `v0` with `burial` px embedded UP-RIGHT inside the overhanging canopy bough!"""
    vh, vw = horiz_rgba.shape[:2]
    px_v0 = float(vw - 1.0 - burial)
    py_v0 = float(vh * 0.50)

    rad = math.radians(deg)
    c, s = math.cos(rad), math.sin(rad)
    # Source +x (right/root) -> (+c, -s); Source +y (down/underside) -> (+s, +c); det = +1 (pure rigid rotation!)
    corners_src = [(0.0, 0.0), (vw - 1.0, 0.0), (vw - 1.0, vh - 1.0), (0.0, vh - 1.0)]
    corners_dst = [
        (v0[0] + (sx - px_v0) * c + (sy - py_v0) * s, v0[1] - (sx - px_v0) * s + (sy - py_v0) * c)
        for sx, sy in corners_src
    ]
    pad = 8
    ox = int(math.floor(min(p[0] for p in corners_dst))) - pad
    oy = int(math.floor(min(p[1] for p in corners_dst))) - pad
    x1 = int(math.ceil(max(p[0] for p in corners_dst))) + pad
    y1 = int(math.ceil(max(p[1] for p in corners_dst))) + pad
    out_w, out_h = x1 - ox, y1 - oy

    # Affine matrix mapping src (sx, sy) -> local dst (dx - ox, dy - oy)
    tx = (v0[0] - ox) - (px_v0 * c + py_v0 * s)
    ty = (v0[1] - oy) - (-px_v0 * s + py_v0 * c)
    M = np.array([[c, s, tx], [-s, c, ty]], dtype=np.float32)
    warped = cv2.warpAffine(
        horiz_rgba,
        M,
        (out_w, out_h),
        flags=cv2.INTER_LINEAR,
        borderMode=cv2.BORDER_CONSTANT,
        borderValue=(0, 0, 0, 0),
    )
    warped[warped[..., 3] < 4, :] = 0
    return warped, ox, oy


def extract_real_trunk_veins_glow(trunk_rgba: np.ndarray) -> np.ndarray:
    """Isolate coral-salmon sap cracks into a warm matte coral-red overcharge pulse (zero neon white blowout!)."""
    r = trunk_rgba[..., 0].astype(np.float32)
    g = trunk_rgba[..., 1].astype(np.float32)
    b = trunk_rgba[..., 2].astype(np.float32)
    a = trunk_rgba[..., 3].astype(np.float32) / 255.0

    red_excess = np.clip((r - g - 26.0) / 46.0, 0.0, 1.0) * np.clip((r - b - 22.0) / 42.0, 0.0, 1.0)
    bright_gate = np.clip((r - 115.0) / 60.0, 0.0, 1.0)
    vein = red_excess * bright_gate * a

    halo = cv2.GaussianBlur(vein, (19, 19), 0) * 1.15
    core = cv2.GaussianBlur(vein, (5, 5), 0) * 1.25
    energy = np.clip(halo + core, 0.0, 1.0) * a

    h, w = trunk_rgba.shape[:2]
    out = np.zeros((h, w, 4), dtype=np.float32)
    mix = np.clip(core * 1.15, 0.0, 1.0)
    out[..., 0] = 250.0
    out[..., 1] = 68.0 + 78.0 * mix
    out[..., 2] = 74.0 + 68.0 * mix
    out[..., 3] = energy * 215.0
    out[out[..., 3] < 4.0, :] = 0.0
    return np.clip(out, 0, 255).astype(np.uint8)


def load_vanilla_blob_mask(w: int, h: int, rot_deg: float = 0.0) -> np.ndarray:
    """Safely read vanilla `snapping_jaxfruit_blob.png` lacy cellular mask honoring BOTH luminance AND alpha (zero square corners!)."""
    if not VANILLA_BLOB_PATH.exists():
        return np.zeros((h, w), dtype=np.float32)
    im = Image.open(VANILLA_BLOB_PATH).convert("RGBA")
    if abs(rot_deg) > 1e-3:
        im = im.rotate(rot_deg, resample=Image.Resampling.BICUBIC)
    arr = np.array(im.resize((w, h), Image.Resampling.LANCZOS), dtype=np.float32) / 255.0
    lum = 0.299 * arr[..., 0] + 0.587 * arr[..., 1] + 0.114 * arr[..., 2]
    m = lum * arr[..., 3]
    # Soft circular vignette so corners stay strictly 0.0 even under rotation
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.sqrt(((xx - (w - 1) * 0.5) / max(w * 0.48, 1.0)) ** 2 + ((yy - (h - 1) * 0.5) / max(h * 0.48, 1.0)) ** 2)
    return m * np.clip((1.0 - d) / 0.16, 0.0, 1.0)


def extract_fruit_rib_glow(fruit_crop: np.ndarray) -> np.ndarray:
    """Authentic vanilla `snapping_jaxfruit` bioluminescent coral-plum cellular membrane + luminous seams."""
    r = fruit_crop[..., 0].astype(np.float32)
    g = fruit_crop[..., 1].astype(np.float32)
    a = fruit_crop[..., 3].astype(np.float32) / 255.0
    h, w = fruit_crop.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)

    rib = np.clip(((r - g) - 34.0) / 60.0, 0.0, 1.0) * np.clip((r - 135.0) / 65.0, 0.0, 1.0) * a
    rib[: int(h * 0.26), :] *= 0.10

    # Layer vanilla snapping_jaxfruit lacy cellular bio-webbing inside the lower fruit belly!
    cell_tex = load_vanilla_blob_mask(w, h)
    cell_tex[: int(h * 0.24), :] *= 0.15

    cx, cy = w * 0.50, h * 0.60
    dist = np.sqrt(((xx - cx) / (w * 0.44)) ** 2 + ((yy - cy) / (h * 0.38)) ** 2)
    belly = np.clip(1.0 - dist, 0.0, 1.0) ** 1.6

    halo = cv2.GaussianBlur(rib, (11, 11), 0) * 0.85
    core = cv2.GaussianBlur(rib, (5, 5), 0) * 1.05
    cells = cell_tex * belly * 0.68
    energy = np.clip(halo + core + cells, 0.0, 1.0) * a

    out = np.zeros((h, w, 4), dtype=np.float32)
    mix = np.clip(core * 0.95 + cells * 0.45, 0.0, 1.0)
    out[..., 0] = 246.0
    out[..., 1] = 70.0 + 92.0 * mix
    out[..., 2] = 94.0 + 78.0 * mix
    out[..., 3] = energy * 188.0
    out[out[..., 3] < 4.0, :] = 0.0
    return np.clip(out, 0, 255).astype(np.uint8)


def make_vine_sap_coat(vine_crop: np.ndarray) -> np.ndarray:
    h, w = vine_crop.shape[:2]
    r = vine_crop[..., 0].astype(np.float32)
    g = vine_crop[..., 1].astype(np.float32)
    a = vine_crop[..., 3].astype(np.float32) / 255.0
    _yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)

    u_tip = np.clip(1.0 - (xx / max(w, 1.0)) * 0.85, 0.15, 1.0)
    red_vein = np.clip((r - g - 24.0) / 44.0, 0.0, 1.0) * a
    vein_core = cv2.GaussianBlur(red_vein, (5, 5), 0) * 1.25
    vein_halo = cv2.GaussianBlur(red_vein, (13, 13), 0) * 0.78
    eroded = cv2.erode((a > 0.35).astype(np.uint8), np.ones((9, 9), np.uint8), iterations=1).astype(np.float32)
    rim = cv2.GaussianBlur(np.clip(a - eroded, 0.0, 1.0), (7, 7), 0) * (0.35 + 0.45 * u_tip)
    tip_drench = np.clip((u_tip - 0.76) / 0.24, 0.0, 1.0) ** 1.5 * a * 0.58

    energy = np.clip(vein_core + vein_halo * 0.55 + rim * 0.62 + tip_drench, 0.0, 1.0) * a

    out = np.zeros((h, w, 4), dtype=np.float32)
    hot = np.clip(vein_core * 1.0 + tip_drench * 0.45, 0.0, 1.0)
    out[..., 0] = 250.0
    out[..., 1] = 62.0 + 78.0 * hot
    out[..., 2] = 70.0 + 62.0 * hot
    out[..., 3] = energy * 205.0
    out[out[..., 3] < 4.0, :] = 0.0
    return np.clip(out, 0, 255).astype(np.uint8)


def relight_shriveled_fruit_to_overgrowth(fruit_rgba: np.ndarray, dry_factor: float) -> np.ndarray:
    """Match wilting & dried Jaxfruit husks to Overgrowth top-left cool canopy shade with deep dried contrast."""
    relit = relight_fruit_to_overgrowth(fruit_rgba).astype(np.float32)
    h, w = relit.shape[:2]
    a = relit[..., 3]
    if dry_factor > 0.01:
        # Cool forest under-canopy shade + desiccated matte value separation so shriveled husks read crisply
        yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
        u = xx / max(w - 1.0, 1.0)
        v = yy / max(h - 1.0, 1.0)
        shade = np.clip(0.50 * v + 0.50 * u - 0.35, 0.0, 1.0)
        bark_cool = np.array([22.0, 26.0, 24.0], dtype=np.float32)
        relit[..., :3] = relit[..., :3] * (1.0 - 0.24 * dry_factor * shade[..., None]) + bark_cool * (0.24 * dry_factor * shade[..., None])
    out = np.dstack([np.clip(np.round(relit[..., :3]), 0, 255).astype(np.uint8), np.clip(np.round(a), 0, 255).astype(np.uint8)])
    out[out[..., 3] < 4, :] = 0
    return out


def _sample_spline_arc(ctrl: list[tuple[float, float]], samples_per_seg: int = 18) -> list[tuple[float, float, float]]:
    """Evaluate smooth Catmull-Rom spline returning (x, y, cumulative_arc_len) points."""
    pts = [ctrl[0]] + list(ctrl) + [ctrl[-1]]
    raw: list[tuple[float, float]] = []
    for i in range(1, len(pts) - 2):
        p0, p1, p2, p3 = pts[i - 1], pts[i], pts[i + 1], pts[i + 2]
        for k in range(samples_per_seg):
            t = k / samples_per_seg
            t2, t3 = t * t, t * t * t
            x = 0.5 * (
                2.0 * p1[0]
                + (-p0[0] + p2[0]) * t
                + (2.0 * p0[0] - 5.0 * p1[0] + 4.0 * p2[0] - p3[0]) * t2
                + (-p0[0] + 3.0 * p1[0] - 3.0 * p2[0] + p3[0]) * t3
            )
            y = 0.5 * (
                2.0 * p1[1]
                + (-p0[1] + p2[1]) * t
                + (2.0 * p0[1] - 5.0 * p1[1] + 4.0 * p2[1] - p3[1]) * t2
                + (-p0[1] + 3.0 * p1[1] - 3.0 * p2[1] + p3[1]) * t3
            )
            raw.append((x, y))
    raw.append(ctrl[-1])
    out: list[tuple[float, float, float]] = []
    arc = 0.0
    for idx, (x, y) in enumerate(raw):
        if idx > 0:
            arc += math.hypot(x - raw[idx - 1][0], y - raw[idx - 1][1])
        out.append((x, y, arc))
    return out


def make_sap_siphon_frame(
    shape: tuple[int, int],
    canopy_rgba: np.ndarray,
    trunk_rgba: np.ndarray,
    fruit_anchors: list[tuple[float, float, float, float]],
    frame_idx: int,
    total_frames: int = 6,
) -> np.ndarray:
    """Hand-painted gouache crimson sap siphon tendrils streaming UP from each fruit's curved belly & calyx stem
    along sinuous wooden bough channels and DOWN into trunk bark fissures (`ss_f0..f5` in extended canvas coords)."""
    h, w = shape
    phase = float(frame_idx) / float(max(1, total_frames))

    def pt(x: float, y: float) -> tuple[float, float]:
        return (x, y + TOP_BLEED)

    f1_sx, f1_sy, f1_bx, f1_by = fruit_anchors[0]
    f2_sx, f2_sy, f2_bx, f2_by = fruit_anchors[1]
    f3_sx, f3_sy, f3_bx, f3_by = fruit_anchors[2]
    f4_sx, f4_sy, f4_bx, f4_by = fruit_anchors[3]

    # Organic sinuous sap channels emerging neatly from each fruit's central & inner ribs (stays tucked inside even when shriveled!)
    stream_specs = [
        # Fruit 1 feeders
        ([pt(f1_bx - 2, f1_by + 16), pt(f1_bx - 8, f1_by - 4), pt(f1_sx - 4, f1_sy + 18), pt(f1_sx, f1_sy + 2), pt(636, 114), pt(678, 112), pt(716, 120)], 3.8, 58.0, 0.00, 0.94),
        ([pt(f1_bx + 8, f1_by + 12), pt(f1_bx + 10, f1_by - 6), pt(f1_sx + 4, f1_sy + 16), pt(f1_sx, f1_sy + 2)], 2.2, 46.0, 0.20, 0.68),

        # Fruit 2 feeders
        ([pt(f2_bx, f2_by + 18), pt(f2_bx - 9, f2_by - 4), pt(f2_sx - 4, f2_sy + 20), pt(f2_sx, f2_sy + 4), pt(718, 122), pt(762, 114), pt(804, 122)], 4.2, 62.0, 0.14, 0.98),
        ([pt(f2_bx + 10, f2_by + 12), pt(f2_bx + 12, f2_by - 6), pt(f2_sx + 5, f2_sy + 18), pt(f2_sx, f2_sy + 4)], 2.3, 48.0, 0.36, 0.72),

        # Fruit 3 feeders
        ([pt(f3_bx - 2, f3_by + 18), pt(f3_bx - 10, f3_by - 4), pt(f3_sx - 4, f3_sy + 18), pt(f3_sx, f3_sy + 4), pt(828, 122), pt(872, 115), pt(910, 122)], 4.4, 64.0, 0.28, 1.00),
        ([pt(f3_bx + 10, f3_by + 14), pt(f3_bx + 12, f3_by - 6), pt(f3_sx + 5, f3_sy + 18), pt(f3_sx, f3_sy + 4)], 2.4, 48.0, 0.52, 0.74),

        # Fruit 4 feeders
        ([pt(f4_bx - 1, f4_by + 20), pt(f4_bx - 10, f4_by - 4), pt(f4_sx - 4, f4_sy + 18), pt(f4_sx, f4_sy + 4), pt(930, 122)], 4.5, 62.0, 0.44, 1.02),
        ([pt(f4_bx + 9, f4_by + 14), pt(f4_bx + 12, f4_by - 6), pt(f4_sx + 5, f4_sy + 18), pt(f4_sx, f4_sy + 4)], 2.4, 48.0, 0.68, 0.76),

        # Two braided arterial channels coursing along gnarled wooden bough shoulder -> down into glowing trunk fissures
        ([pt(642, 114), pt(716, 120), pt(766, 112), pt(818, 122), pt(874, 114), pt(926, 122),
          pt(990, 128), pt(1062, 152), pt(1136, 196), pt(1178, 248), pt(1176, 308), pt(1172, 372), pt(1152, 434)], 5.4, 86.0, 0.08, 1.06),
        ([pt(732, 120), pt(798, 116), pt(864, 124), pt(936, 119), pt(996, 140), pt(1058, 174),
          pt(1086, 228), pt(1062, 296), pt(1048, 366), pt(1072, 456)], 3.8, 78.0, 0.42, 0.88),
    ]

    glow_im = Image.new("L", (w, h), 0)
    core_im = Image.new("L", (w, h), 0)
    bead_im = Image.new("L", (w, h), 0)
    dg = ImageDraw.Draw(glow_im)
    dc = ImageDraw.Draw(core_im)
    db = ImageDraw.Draw(bead_im)

    for ctrl, wb, wlen, aoff, amp in stream_specs:
        arc_pts = _sample_spline_arc(ctrl, samples_per_seg=14)
        total_arc = max(1.0, arc_pts[-1][2])
        for i in range(len(arc_pts) - 1):
            x0, y0, s0 = arc_pts[i]
            x1, y1, s1 = arc_pts[i + 1]
            sm = 0.5 * (s0 + s1)
            u = sm / total_arc
            taper = math.sin(math.pi * clamp_scalar(u, 0.05, 0.95)) ** 0.50
            wave = 0.5 + 0.5 * math.cos(2.0 * math.pi * (sm / wlen - phase - aoff))
            pulse = wave ** 2.4
            org = 1.0 + 0.26 * math.sin(sm * 0.13 + aoff * 6.0) + 0.15 * math.cos(sm * 0.31)
            rw_g = max(2, int(round((wb * 1.48 * org + 1.4 * pulse) * taper)))
            rw_c = max(1, int(round((wb * 0.68 * org + 1.1 * pulse) * taper)))
            dg.line([(x0, y0), (x1, y1)], fill=int(round(138 * amp)), width=rw_g)
            dc.line([(x0, y0), (x1, y1)], fill=int(round((152 + 82 * pulse) * amp)), width=rw_c)
            # Flow-aligned slim nectar streak along spline tangent instead of blobby circles
            if pulse > 0.68:
                dx, dy = x1 - x0, y1 - y0
                seg_l = max(1.0, math.hypot(dx, dy))
                ux, uy = dx / seg_l, dy / seg_l
                sl_len = (4.5 + 4.5 * pulse) * taper
                sw = max(1, int(round((wb * 0.54 + 0.7 * pulse) * taper)))
                db.line([(x0 - ux * sl_len, y0 - uy * sl_len), (x0 + ux * sl_len, y0 + uy * sl_len)], fill=int(round(235 * pulse * amp)), width=sw)

    # Keep sap threads silky & continuous right into each calyx stem (bloom_mist already provides surrounding cellular mist!)
    glow_f = cv2.GaussianBlur(np.array(glow_im, dtype=np.float32) / 255.0, (13, 13), 0)
    core_f = cv2.GaussianBlur(np.array(core_im, dtype=np.float32) / 255.0, (5, 5), 0)
    bead_f = cv2.GaussianBlur(np.array(bead_im, dtype=np.float32) / 255.0, (3, 3), 0)

    mist_tex = np.array(Image.open(V14_SRC / "v14_nectar_mist.png").convert("L").resize((256, 256), Image.Resampling.BILINEAR), dtype=np.float32) / 255.0
    tiled_tex = np.tile(mist_tex, (h // 256 + 2, w // 256 + 2))[:h, :w]
    tex_mod = 0.74 + 0.36 * tiled_tex

    wood_a = np.maximum(canopy_rgba[..., 3], trunk_rgba[..., 3]).astype(np.float32) / 255.0
    wood_mask = np.clip(cv2.GaussianBlur(cv2.dilate((wood_a > 0.15).astype(np.float32), np.ones((15, 15), np.float32)), (15, 15), 0), 0.0, 1.0)
    yy_raw, xx_raw = np.mgrid[0:h, 0:w].astype(np.float32)
    yy_nat = yy_raw - float(TOP_BLEED)
    fruit_zone = np.zeros((h, w), dtype=np.float32)
    for _, _, bx, by in fruit_anchors:
        d = np.sqrt(((xx_raw - bx) / 50.0) ** 2 + ((yy_nat - by) / 58.0) ** 2)
        fruit_zone = np.maximum(fruit_zone, np.clip(1.0 - d, 0.0, 1.0) ** 0.7)
    conduit_mask = np.clip(np.maximum(wood_mask, fruit_zone), 0.0, 1.0)

    energy = np.clip((glow_f * 0.84 + core_f * 0.94 + bead_f * 0.88) * tex_mod * conduit_mask, 0.0, 1.0)
    hot = np.clip((core_f * 0.52 + bead_f * 0.92) * conduit_mask, 0.0, 1.0)

    out = np.zeros((h, w, 4), dtype=np.float32)
    out[..., 0] = 236.0 + 19.0 * hot
    out[..., 1] = 52.0 + 130.0 * hot
    out[..., 2] = 74.0 + 102.0 * hot
    out[..., 3] = energy * 224.0
    out[out[..., 3] < 4.0, :] = 0.0
    return np.clip(np.round(out), 0, 255).astype(np.uint8)


def clamp_scalar(v: float, lo: float, hi: float) -> float:
    return lo if v < lo else (hi if v > hi else v)


def make_radial_glow(shape: tuple[int, int], centers: list[tuple[float, float, float, float]], core_rgb, outer_rgb, peak_a: float = 185.0) -> np.ndarray:
    h, w = shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    acc_h = np.zeros((h, w), dtype=np.float32)
    acc_c = np.zeros((h, w), dtype=np.float32)
    for cx, cy, rx, ry in centers:
        d = np.sqrt(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2)
        acc_h = np.maximum(acc_h, np.clip(1.0 - d, 0.0, 1.0) ** 1.75)
        acc_c = np.maximum(acc_c, np.clip(1.0 - d * 1.7, 0.0, 1.0) ** 2.1)
    out = np.zeros((h, w, 4), dtype=np.float32)
    for c in range(3):
        out[..., c] = outer_rgb[c] * (1.0 - acc_c) + core_rgb[c] * acc_c
    out[..., 3] = np.clip((acc_h * 0.85 + acc_c * 0.35) * peak_a, 0, 255)
    out[out[..., 3] < 3.0, :] = 0.0
    return out.astype(np.uint8)


def _draw_curved_fluid_ribbon(
    d: ImageDraw.ImageDraw,
    p0: tuple[float, float],
    p1: tuple[float, float],
    p2: tuple[float, float],
    w0: float,
    w_mid: float,
    w_tip: float,
    fill: tuple[int, int, int, int],
    steps: int = 20,
) -> None:
    left_pts, right_pts = [], []
    for k in range(steps + 1):
        u = k / steps
        x = (1 - u) ** 2 * p0[0] + 2 * (1 - u) * u * p1[0] + u ** 2 * p2[0]
        y = (1 - u) ** 2 * p0[1] + 2 * (1 - u) * u * p1[1] + u ** 2 * p2[1]
        tx = 2 * (1 - u) * (p1[0] - p0[0]) + 2 * u * (p2[0] - p1[0])
        ty = 2 * (1 - u) * (p1[1] - p0[1]) + 2 * u * (p2[1] - p1[1])
        ln = max(1.0, math.hypot(tx, ty))
        nx, ny = -ty / ln, tx / ln
        ww = (w0 + (w_mid - w0) * (u * 2.0)) if u < 0.5 else (w_mid + (w_tip - w_mid) * ((u - 0.5) * 2.0))
        ww *= (1.0 + 0.14 * math.sin(u * math.pi * 3.0))
        left_pts.append((x + nx * ww, y + ny * ww))
        right_pts.append((x - nx * ww, y - ny * ww))
    d.polygon(left_pts + list(reversed(right_pts)), fill=fill)
    if w_tip >= 2.5:
        d.ellipse([p2[0] - w_tip, p2[1] - w_tip, p2[0] + w_tip, p2[1] + w_tip], fill=fill)


def _draw_organic_blob(d: ImageDraw.ImageDraw, cx: float, cy: float, rx: float, ry: float, seed: int, fill: tuple[int, int, int, int], jagged: float = 0.24) -> None:
    rng = np.random.RandomState(seed)
    n = 28
    pts = []
    phases = rng.uniform(0, 6.28, size=3)
    for k in range(n):
        a = k * (2.0 * math.pi / n)
        mod = 1.0 + jagged * (0.55 * math.sin(3 * a + phases[0]) + 0.35 * math.cos(5 * a + phases[1]) + 0.25 * math.sin(8 * a + phases[2]))
        pts.append((cx + rx * mod * math.cos(a), cy + ry * mod * math.sin(a)))
    d.polygon(pts, fill=fill)


def load_v14_flipbook_frame(idx: int, cx: float, cy: float, out_w: int = 380, out_h: int = 320) -> tuple[np.ndarray, int, int]:
    """Load hand-painted V14 Mega Crit 6-frame tearing-liquid explosion flipbook frame preserving locked center & relative scale."""
    raw = Image.open(V14_SRC / f"v14_juice_burst_f{idx}.png").convert("RGBA")
    arr = np.array(raw.resize((out_w, out_h), Image.Resampling.LANCZOS), dtype=np.uint8)
    arr = decontaminate_alpha_edges(arr, iters=3, strip_opaque_fringe=False)
    # Deepen berry-plum richness slightly so dark-plum droplets read crisply against Overgrowth bark
    f = arr.astype(np.float32)
    f[..., 0] = np.clip(f[..., 0] * 1.04, 0, 255)
    f[..., 1] = np.clip(f[..., 1] * 0.95, 0, 255)
    f[..., 2] = np.clip(f[..., 2] * 0.98, 0, 255)
    arr = np.clip(np.round(f), 0, 255).astype(np.uint8)
    arr[arr[..., 3] < 6, :] = 0
    ox = int(round(cx - out_w * 0.50))
    oy = int(round(cy - out_h * 0.50))
    return arr, ox, oy


def load_v14_spray_sprite(filename: str, cx: float, cy: float, target_h: int, anchor_frac: tuple[float, float] = (0.5, 0.5)) -> tuple[np.ndarray, int, int]:
    """Load hand-painted V14 crushed Jaxfruit rind & crimson-plum nectar spray sprite."""
    raw = Image.open(V14_SRC / filename).convert("RGBA")
    sc = target_h / max(1, raw.height)
    tw = max(16, int(round(raw.width * sc)))
    arr = np.array(raw.resize((tw, target_h), Image.Resampling.LANCZOS), dtype=np.uint8)
    arr = decontaminate_alpha_edges(arr, iters=3, strip_opaque_fringe=False)
    arr[arr[..., 3] < 6, :] = 0
    ox = int(round(cx - tw * anchor_frac[0]))
    oy = int(round(cy - target_h * anchor_frac[1]))
    return arr, ox, oy


def make_trunk_juice_splatter(trunk_rgba: np.ndarray, impact_x: float, impact_y: float) -> np.ndarray:
    """Composite hand-painted V14 viscous dripping crushed Jaxfruit nectar drench onto the colossal trunk bark silhouette."""
    h, w = trunk_rgba.shape[:2]
    raw = Image.open(V14_SRC / "v14_trunk_splatter.png").convert("RGBA")
    th = 340
    tw = max(16, int(round(raw.width * (th / max(1, raw.height)))))
    splat = np.array(raw.resize((tw, th), Image.Resampling.LANCZOS), dtype=np.uint8)
    splat = decontaminate_alpha_edges(splat, iters=3, strip_opaque_fringe=False)
    # Rich damp dark-plum & crimson bark wetness matching Overgrowth lighting
    sf = splat.astype(np.float32)
    sf[..., :3] *= np.array([0.96, 0.88, 0.92], dtype=np.float32)
    splat = np.clip(np.round(sf), 0, 255).astype(np.uint8)

    canvas = np.zeros((h, w, 4), dtype=np.uint8)
    # Place top splash impact center at (impact_x, impact_y), letting bulbous gravity drips run down the bark!
    x0 = int(round(impact_x - tw * 0.48))
    y0 = int(round(impact_y - th * 0.28))
    dx0, dy0 = max(0, x0), max(0, y0)
    dx1, dy1 = min(w, x0 + tw), min(h, y0 + th)
    sx0, sy0 = dx0 - x0, dy0 - y0
    if dx1 > dx0 and dy1 > dy0:
        canvas[dy0:dy1, dx0:dx1] = splat[sy0 : sy0 + (dy1 - dy0), sx0 : sx0 + (dx1 - dx0)]
    arr = canvas.astype(np.float32)
    arr[..., 3] *= (trunk_rgba[..., 3].astype(np.float32) / 255.0)
    arr[arr[..., 3] < 5.0, :] = 0.0
    return np.clip(arr, 0, 255).astype(np.uint8)


def make_juice_absorb_wisps(cx: float, cy: float) -> tuple[np.ndarray, int, int]:
    """Hand-painted V14 swirling coral-rose & deep plum organic nectar mist ribbons + glowing spores (ZERO geometric pinwheel!)."""
    raw = Image.open(V14_SRC / "v14_nectar_mist.png").convert("RGBA")
    bw, bh = 360, 380
    arr = np.array(raw.resize((bw, bh), Image.Resampling.LANCZOS), dtype=np.float32)
    # Boost luminous rose-coral absorption glow for additive blending
    arr[..., 0] = np.clip(arr[..., 0] * 1.08, 0, 255)
    arr[..., 1] = np.clip(arr[..., 1] * 0.96, 0, 255)
    arr[..., 2] = np.clip(arr[..., 2] * 1.02, 0, 255)
    arr[..., 3] = np.clip(arr[..., 3] * 0.95, 0, 255)
    arr[arr[..., 3] < 4.0, :] = 0.0
    ox = int(round(cx - bw * 0.50))
    oy = int(round(cy - bh * 0.50))
    return np.clip(np.round(arr), 0, 255).astype(np.uint8), ox, oy


def make_painterly_bloom_mist(shape: tuple[int, int], fruit_centers: list[tuple[float, float]]) -> np.ndarray:
    """Organic hand-painted rose-plum mist wisps & vanilla snapping_jaxfruit cellular spores blooming around the 4 hanging fruits!"""
    h, w = shape
    canvas = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    mist_raw = Image.open(V14_SRC / "v14_nectar_mist.png").convert("RGBA")
    for idx, (fx, fy) in enumerate(fruit_centers):
        mw, mh = 188, 196
        m = mist_raw.resize((mw, mh), Image.Resampling.LANCZOS).rotate(idx * 68 - 30, resample=Image.Resampling.BICUBIC, expand=True)
        ma = np.array(m, dtype=np.float32)
        ma[..., 3] *= 0.68
        m = Image.fromarray(np.clip(np.round(ma), 0, 255).astype(np.uint8), "RGBA")
        canvas.alpha_composite(m, (int(round(fx - m.width * 0.5)), int(round(fy - m.height * 0.5))))
        bw = 136
        b_arr = load_vanilla_blob_mask(bw, bw, rot_deg=idx * 45.0)
        cell = np.zeros((bw, bw, 4), dtype=np.uint8)
        cell[..., 0] = 248
        cell[..., 1] = 112
        cell[..., 2] = 136
        cell[..., 3] = np.clip(np.round(b_arr * 175.0), 0, 255).astype(np.uint8)
        canvas.alpha_composite(Image.fromarray(cell, "RGBA"), (int(round(fx - bw * 0.5)), int(round(fy - bw * 0.5))))
    arr = np.array(canvas, dtype=np.uint8)
    arr[arr[..., 3] < 4, :] = 0
    return arr


def _load_vfx_luma_mask(rel_path: str, w: int, h: int, rot_deg: float = 0.0, flip_x: bool = False) -> np.ndarray:
    """Safely load vanilla STS2 additive/grayscale VFX mask via luminance + alpha (fallback crisp ellipse if missing)."""
    p = VANILLA_VFX_DIR / rel_path
    if not p.exists():
        yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
        d = np.sqrt(((xx - w * 0.5) / max(w * 0.45, 1.0)) ** 2 + ((yy - h * 0.5) / max(h * 0.45, 1.0)) ** 2)
        return np.clip(1.0 - d, 0.0, 1.0) ** 1.6
    im = Image.open(p).convert("RGBA")
    if flip_x:
        im = im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    if abs(rot_deg) > 1e-3:
        im = im.rotate(rot_deg, resample=Image.Resampling.BICUBIC, expand=True)
    arr = np.array(im.resize((w, h), Image.Resampling.LANCZOS), dtype=np.float32) / 255.0
    lum = np.maximum(np.maximum(arr[..., 0], arr[..., 1]), arr[..., 2])
    return np.clip(lum * arr[..., 3], 0.0, 1.0)


def make_slam_shockwave(cx: float, cy: float) -> tuple[np.ndarray, int, int]:
    """V20 Tectonic Ground-Slam Crater & Directional Shock Blast:
    100% painterly gouache & native STS2 masks (ZERO geometric ovals/circles or stick lines):
    - Tapered organic stone fracture cracks in feathered Overgrowth soil shadow;
    - Wide 2:1 mossy ground dust burst & forward-sheared blast streak wave."""
    bw, bh = 620, 260
    base_y = 200
    ox = int(round(cx - bw * 0.50))
    oy = int(round(cy - base_y))

    out = np.zeros((bh, bw, 4), dtype=np.float32)
    yy, xx = np.mgrid[0:bh, 0:bw].astype(np.float32)

    # 1. Deep cobblestone fracture cracks & crushed Overgrowth soil crater
    crater_luma = np.exp(-(((xx - bw * 0.49) / 165.0) ** 2 + ((yy - (base_y + 4.0)) / 24.0) ** 2))
    blob_tex = _load_vfx_luma_mask("monsters/snapping_jaxfruit/snapping_jaxfruit_blob.png", bw, bh)
    crater_alpha = crater_luma * (0.45 + 0.55 * blob_tex)

    crack_mask = np.zeros((bh, bw), dtype=np.float32)
    rng_c = np.random.default_rng(24)
    angles = [-168, -154, -138, -118, -30, -14, 14, 152, 168, 177, -6, -175]
    for ang_d in angles:
        ang = math.radians(ang_d + rng_c.uniform(-4.0, 4.0))
        tot_len = rng_c.uniform(130.0, 245.0)
        cur_x, cur_y = float(bw * 0.49), float(base_y + 3.0)
        n_seg = 16
        for st in range(n_seg):
            frac = (st + 1) / n_seg
            step_l = tot_len / n_seg
            ang_step = ang + rng_c.uniform(-0.28, 0.28)
            nx = cur_x + math.cos(ang_step) * step_l
            ny = cur_y + math.sin(ang_step) * step_l * 0.24
            width_px = max(1.3, 6.0 * (1.0 - frac ** 0.95))
            strength = 0.98 * (1.0 - frac ** 1.30)
            x_min = max(0, int(min(cur_x, nx) - width_px - 2))
            x_max = min(bw, int(max(cur_x, nx) + width_px + 3))
            y_min = max(0, int(min(cur_y, ny) - width_px - 2))
            y_max = min(bh, int(max(cur_y, ny) + width_px + 3))
            if x_max > x_min and y_max > y_min:
                dx, dy = nx - cur_x, ny - cur_y
                denom = max(dx * dx + dy * dy, 1e-4)
                py_g = yy[y_min:y_max, x_min:x_max]
                px_g = xx[y_min:y_max, x_min:x_max]
                proj = np.clip(((px_g - cur_x) * dx + (py_g - cur_y) * dy) / denom, 0.0, 1.0)
                dist = np.hypot(px_g - (cur_x + proj * dx), py_g - (cur_y + proj * dy))
                seg_a = np.clip(1.0 - dist / width_px, 0.0, 1.0) * strength
                crack_mask[y_min:y_max, x_min:x_max] = np.maximum(crack_mask[y_min:y_max, x_min:x_max], seg_a)
            cur_x, cur_y = nx, ny

    # 2. Organic asymmetric Overgrowth dust plume (v14_nectar_mist — NO saucer crescent brackets)
    mist_band = np.zeros((bh, bw), dtype=np.float32)
    mist_p = V14_SRC / "v14_nectar_mist.png"
    if mist_p.exists():
        m_im = Image.open(mist_p).convert("RGBA").resize((bw - 40, 132), Image.Resampling.LANCZOS)
        ma = np.array(m_im, dtype=np.float32)[..., 3] / 255.0
        mist_band[base_y - 82 : base_y + 50, 20 : bw - 20] = ma
    dust_env = np.exp(-(((xx - bw * 0.46) / 192.0) ** 2 + ((yy - (base_y - 12.0)) / 36.0) ** 2))
    floor_band = dust_env * (0.42 + 0.68 * mist_band)

    d_core = np.hypot((xx - bw * 0.48) / 155.0, (yy - (base_y - 2.0)) / 24.0)
    core_fill = np.exp(-1.9 * (d_core ** 2))
    dust_a = np.clip(floor_band * 0.80 + core_fill * 0.40, 0.0, 1.0) * np.clip(1.0 - crack_mask * 0.82, 0.18, 1.0)
    ring_col = np.zeros((bh, bw, 3), dtype=np.float32)
    hot = np.clip(core_fill * 1.05 + floor_band * 0.40 * np.exp(-1.1 * d_core), 0.0, 1.0)
    ring_col[..., 0] = 102.0 + 126.0 * hot
    ring_col[..., 1] = 112.0 + 112.0 * (hot ** 1.15)
    ring_col[..., 2] = 72.0 + 94.0 * (hot ** 1.35)

    dark_a = np.clip(np.maximum(crater_alpha * 0.92, crack_mask * 1.02), 0.0, 1.0)
    dark_col = np.zeros((bh, bw, 3), dtype=np.float32)
    dark_col[..., 0] = 14.0
    dark_col[..., 1] = 20.0
    dark_col[..., 2] = 13.0

    # Put billowing stone dust first, then carve dark jagged ground fractures & crater floor cleanly
    out[..., :3] = ring_col
    out[..., 3] = dust_a
    new_a = dark_a + out[..., 3] * (1.0 - dark_a * 0.45)
    safe_a = np.maximum(new_a, 1e-4)
    out[..., :3] = (dark_col * dark_a[..., None] + out[..., :3] * (out[..., 3] * (1.0 - dark_a * 0.45))[..., None]) / safe_a[..., None]
    out[..., 3] = np.clip(new_a * 255.0, 0.0, 255.0)

    # 3. Flattened directional left-sheared stone/wood shock-spikes (wide ground-hugging burst, no tall fire crown)
    sp_p = VANILLA_VFX_DIR / "vfx_heavy_blunt/heavy_blunt_hit_spikes.png"
    cr_p = VANILLA_VFX_DIR / "vfx_heavy_blunt/heavy_blunt_hit_core_flat.png"
    up_field = np.zeros((bh, bw), dtype=np.float32)
    if sp_p.exists() and cr_p.exists():
        sp_im = Image.open(sp_p).convert("RGBA").resize((320, 62), Image.Resampling.LANCZOS)
        cr_im = Image.open(cr_p).convert("RGBA").resize((260, 58), Image.Resampling.LANCZOS)
        sp_sh = sp_im.transform((360, 62), Image.Transform.AFFINE, (1.0, 0.48, -14.0, 0.0, 1.0, 0.0), resample=Image.Resampling.BICUBIC)
        cr_sh = cr_im.transform((300, 58), Image.Transform.AFFINE, (1.0, 0.38, -10.0, 0.0, 1.0, 0.0), resample=Image.Resampling.BICUBIC)
        sp_a_raw = np.array(sp_sh, dtype=np.float32) / 255.0
        cr_a_raw = np.array(cr_sh, dtype=np.float32) / 255.0
        sp_m = np.maximum.reduce([sp_a_raw[..., 0], sp_a_raw[..., 1], sp_a_raw[..., 2]]) * sp_a_raw[..., 3]
        cr_m = np.maximum.reduce([cr_a_raw[..., 0], cr_a_raw[..., 1], cr_a_raw[..., 2]]) * cr_a_raw[..., 3]
        sp_win = np.exp(-((np.arange(360, dtype=np.float32) - 175.0) / 95.0) ** 4)
        sp_m *= sp_win[None, :]
        up_field[base_y - 58 : base_y + 4, bw // 2 - 190 : bw // 2 + 170] = np.maximum(
            up_field[base_y - 58 : base_y + 4, bw // 2 - 190 : bw // 2 + 170], sp_m * 0.72
        )
        up_field[base_y - 56 : base_y + 2, bw // 2 - 160 : bw // 2 + 140] = np.maximum(
            up_field[base_y - 56 : base_y + 2, bw // 2 - 160 : bw // 2 + 140], cr_m * 0.88
        )
    bottom_melt = np.clip((base_y + 2.0 - yy) / 18.0, 0.0, 1.0)
    radial_melt = np.exp(-((xx - bw * 0.48) / 155.0) ** 2 * 1.5)
    up_field *= (0.5 - 0.5 * np.cos(math.pi * bottom_melt)) * radial_melt

    sp_a = np.clip(up_field * 0.86, 0.0, 1.0)
    sp_hot = np.clip((up_field - 0.16) / 0.70, 0.0, 1.0) ** 1.05
    sp_col = np.zeros((bh, bw, 3), dtype=np.float32)
    # Stone-impact earthy ochre-olive rim -> bright pale stone-gold core (fits Overgrowth vine slam, ZERO pink!)
    sp_col[..., 0] = 166.0 + 88.0 * sp_hot
    sp_col[..., 1] = 158.0 + 88.0 * (sp_hot ** 1.05)
    sp_col[..., 2] = 96.0 + 124.0 * (sp_hot ** 1.25)

    base_a = out[..., 3] / 255.0
    new_a = sp_a + base_a * (1.0 - sp_a)
    safe_a = np.maximum(new_a, 1e-4)
    out[..., :3] = (sp_col * sp_a[..., None] + out[..., :3] * (base_a * (1.0 - sp_a))[..., None]) / safe_a[..., None]
    out[..., 3] = np.clip(new_a * 252.0, 0.0, 255.0)
    out[out[..., 3] < 6.0, :] = 0.0
    return np.clip(np.round(out), 0, 255).astype(np.uint8), ox, oy


def make_slam_debris(cx: float, cy: float) -> tuple[np.ndarray, int, int]:
    """V20 Heavy Ground-Slam Eruption: larger angular stone slabs, moss clods & splintered thorn chunks blasting out left/up."""
    bw, bh = 540, 280
    base_y = 236
    ox = int(round(cx - bw * 0.50))
    oy = int(round(cy - base_y))
    canvas = Image.new("RGBA", (bw, bh), (0, 0, 0, 0))

    chunks: list[Image.Image] = []
    rock_p = VANILLA_VFX_DIR / "vfx_rock_shatter/vfx_rock_shatter_rock.png"
    if rock_p.exists():
        rk = Image.open(rock_p).convert("RGBA")
        rw = rk.width // 4
        for idx_r in range(4):
            sub = np.array(rk.crop((idx_r * rw, 0, (idx_r + 1) * rw, rk.height)), dtype=np.float32)
            sub[..., 0] = np.clip(sub[..., 0] * 0.78 + 12.0, 0, 255)
            sub[..., 1] = np.clip(sub[..., 1] * 0.92 + 16.0, 0, 255)
            sub[..., 2] = np.clip(sub[..., 2] * 0.80 + 10.0, 0, 255)
            sub[sub[..., 3] < 8.0, :] = 0.0
            ys, xs = np.where(sub[..., 3] > 12)
            if len(ys):
                crop = sub[int(ys.min()) : int(ys.max()) + 1, int(xs.min()) : int(xs.max()) + 1]
                chunks.append(Image.fromarray(np.clip(crop, 0, 255).astype(np.uint8), "RGBA"))

    dirt_p = VANILLA_VFX_DIR / "monsters/vine_shambler/vine_shambler_vine_dirt.png"
    if dirt_p.exists():
        dt_arr = np.array(Image.open(dirt_p).convert("RGBA"), dtype=np.float32)
        dt_arr[..., 0] = np.clip(dt_arr[..., 0] * 1.15 + 10.0, 0, 255)
        dt_arr[..., 1] = np.clip(dt_arr[..., 1] * 1.18 + 12.0, 0, 255)
        dt_arr[..., 2] = np.clip(dt_arr[..., 2] * 1.05 + 8.0, 0, 255)
        chunks.append(Image.fromarray(np.clip(dt_arr, 0, 255).astype(np.uint8), "RGBA"))

    slash_p = V14_SRC / "v14_whip_slash.png"
    if slash_p.exists():
        sl = np.array(Image.open(slash_p).convert("RGBA"))
        r, g, b, a = sl[..., 0].astype(np.float32), sl[..., 1].astype(np.float32), sl[..., 2].astype(np.float32), sl[..., 3]
        wood_m = ((a > 120) & (r - b > 10.0) & (r - g < 38.0) & (r < 165.0)).astype(np.uint8) * 255
        n_lbl, lbls, stats, _ = cv2.connectedComponentsWithStats(wood_m)
        for ci in range(1, n_lbl):
            x0, y0, cw, ch, area = stats[ci]
            if 45 <= area <= 1800 and cw >= 6 and ch >= 6:
                sub = sl[y0 : y0 + ch, x0 : x0 + cw].copy()
                sub[lbls[y0 : y0 + ch, x0 : x0 + cw] != ci, :] = 0
                chunks.append(Image.fromarray(sub, "RGBA"))

    if not chunks:
        chunks = [Image.new("RGBA", (28, 28), (82, 92, 62, 235))]

    placements = [
        (-212,  -26, 34, -48, 2, 0.96),
        (-168,  -72, 44, -22, 3, 0.98),
        (-136,  -38, 22,  65, 4, 0.90),
        (-112, -148, 36,  28, 1, 0.96),
        ( -78,  -86, 26, -72, 5 if len(chunks) > 5 else 4, 0.94),
        ( -42,  -46, 20,  18, 0, 0.92),
        ( -18, -172, 30, -35, 2, 0.94),
        (  38, -112, 38,  44, 3, 0.97),
        (  74, -156, 24,  14, 0, 0.90),
        ( 104,  -56, 28, -56, 6 if len(chunks) > 6 else 4, 0.92),
        ( 152,  -78, 32,  34, 1, 0.95),
        ( 198,  -30, 24, -24, 4, 0.88),
        ( -48, -118, 17,  82, 7 if len(chunks) > 7 else 0, 0.88),
        (  16,  -82, 18, -16, 4, 0.86),
        (-196, -104, 19, -12, 0, 0.85),
        ( 128, -128, 20,  58, 5 if len(chunks) > 5 else 1, 0.86),
        (-234,  -62, 18,  28, 1, 0.88),
        (  -8, -196, 18, -64, 3, 0.86),
        (-156,  -12, 11,  35, 4, 0.85),
        ( -96,  -24, 10, -40, 2, 0.85),
        ( -32,  -18,  9,  75, 1, 0.84),
        (  28,  -22, 11, -18, 4, 0.84),
        (  88,  -16, 10,  42, 0, 0.82),
        ( 142,  -20, 12, -55, 3, 0.84),
    ]
    for dx, dy, sz, rot, cidx, amul in placements:
        sp = chunks[cidx % len(chunks)]
        sc = sz / max(1, max(sp.width, sp.height))
        nw, nh = max(2, int(round(sp.width * sc))), max(2, int(round(sp.height * sc)))
        piece = sp.resize((nw, nh), Image.Resampling.LANCZOS).rotate(rot, resample=Image.Resampling.BICUBIC, expand=True)
        pa = np.array(piece, dtype=np.float32)
        pa[..., 3] *= amul
        piece = Image.fromarray(np.clip(np.round(pa), 0, 255).astype(np.uint8), "RGBA")
        px = int(round(bw * 0.50 + dx - piece.width * 0.50))
        py = int(round(base_y + dy - piece.height * 0.50))
        canvas.alpha_composite(piece, (px, py))

    arr = np.array(canvas, dtype=np.uint8)
    arr = decontaminate_alpha_edges(arr, iters=2, strip_opaque_fringe=False)
    arr[arr[..., 3] < 6, :] = 0
    return arr, ox, oy


def build_vine_fruit_bundle(trunk_rgba: np.ndarray, canopy_rgba: np.ndarray, cx: float, cy: float) -> tuple[np.ndarray, int, int]:
    """Hand-painted V14 tightly vine-wrapped squished 3-Jaxfruit clutch with crimson juice oozing between the braided thorny vine coils!
    CIE-Lab matches its thorny olive-brown vine straps to `giant_vine` & Overgrowth-relights its bruised plum fruits to match `fruit_1..4`!"""
    raw = np.array(Image.open(V14_SRC / "v14_wrapped_bundle.png").convert("RGBA"))
    clean = decontaminate_alpha_edges(raw, iters=4, strip_opaque_fringe=True)
    # Separate olive-brown thorny vine coils (high B yellow-olive, low A) vs plum/crimson fruits & juice (high A)
    lab = cv2.cvtColor(clean[..., :3], cv2.COLOR_RGB2LAB).astype(np.float32)
    L, A, B = lab[..., 0], lab[..., 1], lab[..., 2]
    a = clean[..., 3]
    opaque = a > 160
    w_vine = np.clip((129.5 - A) / 6.0, 0.0, 1.0) * np.clip((B - 134.0) / 8.0, 0.0, 1.0)
    w_fruit = 1.0 - w_vine

    th, tw = trunk_rgba.shape[:2]
    tyy, txx = np.mgrid[0:th, 0:tw]
    t_lab = cv2.cvtColor(trunk_rgba[..., :3], cv2.COLOR_RGB2LAB).astype(np.float32)
    m_tb = (trunk_rgba[..., 3] > 200) & (txx >= 1020) & (txx <= 1240) & (tyy >= 220 + TOP_BLEED) & (tyy <= 440 + TOP_BLEED) & (t_lab[..., 1] < 132.0)
    tb_m, tb_s = t_lab[m_tb].mean(axis=0), np.maximum(t_lab[m_tb].std(axis=0), 1.0)

    m_v = opaque & (w_vine > 0.55)
    vm = lab[m_v].mean(axis=0) if m_v.any() else tb_m
    vs = np.maximum(lab[m_v].std(axis=0), 1.0) if m_v.any() else tb_s

    vine_lab = np.empty_like(lab)
    vine_lab[..., 0] = (L - vm[0]) * (min(float(tb_s[0]) * 1.08, 26.0) / vs[0]) + (float(tb_m[0]) + 4.0)
    vine_lab[..., 1] = (A - vm[1]) * (min(float(tb_s[1]), 4.0) / vs[1]) + float(tb_m[1])
    vine_lab[..., 2] = (B - vm[2]) * (min(float(tb_s[2]), 5.2) / vs[2]) + float(tb_m[2])
    vine_lab = 0.92 * vine_lab + 0.08 * lab

    out_lab = np.clip(vine_lab * w_vine[..., None] + lab * w_fruit[..., None], 0.0, 255.0).astype(np.uint8)
    out_rgb = cv2.cvtColor(out_lab, cv2.COLOR_LAB2RGB)
    relit = relight_fruit_to_overgrowth(np.dstack([out_rgb, a]))

    # Resize to compact hero clutch (`206x220`) centered inside the closed spiral loop of `vine_4..vine_7`!
    bw, bh = 206, 220
    arr = np.array(Image.fromarray(relit, "RGBA").resize((bw, bh), Image.Resampling.LANCZOS), dtype=np.uint8)
    arr[arr[..., 3] < 6, :] = 0
    ox = int(round(cx - bw * 0.50))
    oy = int(round(cy - bh * 0.50))
    return arr, ox, oy


def cutout_from_white_bg(rgb_u8: np.ndarray, has_dust: bool = False) -> np.ndarray:
    """Clean border-flood + anti-aliased cutout from pure #FFFFFF painted sprite sheet with ZERO pale edge halo."""
    h, w = rgb_u8.shape[:2]
    rgb = rgb_u8[..., :3].astype(np.float32)
    mn = rgb.min(axis=2)
    mx = rgb.max(axis=2)
    sat = mx - mn
    bg_cand = ((mn >= 235.0) & (sat <= 18.0)).astype(np.uint8)

    # Connected component from border guarantees interior bright specular highlights stay opaque
    num_l, labels = cv2.connectedComponents(bg_cand, connectivity=8)
    border_labels = set(np.unique(labels[0, :]).tolist()) | set(np.unique(labels[-1, :]).tolist()) | set(np.unique(labels[:, 0]).tolist()) | set(np.unique(labels[:, -1]).tolist())
    border_labels.discard(0)
    is_bg = np.isin(labels, list(border_labels))

    # Distance from whiteness for soft anti-aliasing and dust wispy recovery
    w_dist = np.sqrt(((255.0 - rgb[..., 0]) ** 2 + (255.0 - rgb[..., 1]) ** 2 + (255.0 - rgb[..., 2]) ** 2) / 3.0)
    fg_solid = ~is_bg
    # Any pixel inside white threshold adjacent to solid stays smooth alpha
    near_solid = cv2.dilate(fg_solid.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0

    if has_dust:
        alpha_f = np.where(fg_solid, np.clip((w_dist - 12.0) / 48.0, 0.35, 1.0), 0.0)
        # Recover olive-tan dust wisps blended against white (`sat` or darker green-brown tint outside border_bg interior)
        dust_band = is_bg & (w_dist > 10.0) & (w_dist < 85.0)
        alpha_f = np.where(dust_band, np.clip((w_dist - 8.0) / 68.0, 0.0, 0.72), alpha_f)
        # Un-premultiply pale wisps toward cool olive-earth pigment so zero milky halo remains on dark Overgrowth soil
        bg_dust = np.array([108.0, 114.0, 82.0], dtype=np.float32)
        un_a = np.maximum(alpha_f, 0.08)[..., None]
        recovered = (rgb - 255.0 * (1.0 - alpha_f[..., None])) / un_a
        recovered = np.clip(0.55 * recovered + 0.45 * bg_dust, 0.0, 255.0)
        rgb = np.where((is_bg | (w_dist < 58.0))[..., None], recovered, rgb)
    else:
        alpha_f = np.where(fg_solid, 1.0, 0.0)
        aa_ring = is_bg & near_solid & (w_dist > 8.0)
        alpha_f = np.where(aa_ring, np.clip((w_dist - 8.0) / 34.0, 0.0, 0.85), alpha_f)

    rgba = np.dstack([np.clip(np.round(rgb), 0, 255).astype(np.uint8), np.clip(np.round(alpha_f * 255.0), 0, 255).astype(np.uint8)])
    rgba = decontaminate_alpha_edges(rgba, iters=6, strip_opaque_fringe=not has_dust)
    rgba[rgba[..., 3] < 6, :] = 0
    return rgba


def relight_earth_to_overgrowth(earth_rgba: np.ndarray, edge_feather_px: int = 10) -> np.ndarray:
    """Shift bright painted dirt/flagstones cleanly into Overgrowth cool mossy forest floor palette + soft outer skirt."""
    h, w = earth_rgba.shape[:2]
    a = earth_rgba[..., 3].astype(np.float32)
    lab = cv2.cvtColor(earth_rgba[..., :3], cv2.COLOR_RGB2LAB).astype(np.float32)
    # Overgrowth cool mossy ground balance (darker value + slight emerald shift)
    lab[..., 0] = np.clip(lab[..., 0] * 0.82 - 3.5, 0.0, 255.0)
    lab[..., 1] = np.clip(lab[..., 1] - 2.2, 0.0, 255.0)
    lab[..., 2] = np.clip(lab[..., 2] - 4.8, 0.0, 255.0)
    rgb = cv2.cvtColor(lab.astype(np.uint8), cv2.COLOR_LAB2RGB).astype(np.float32)

    # Bottom skirt & outermost pixels blend subtly toward dark forest soil `(16, 23, 14)` so craters embed naturally
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    fg = (a > 24).astype(np.uint8)
    dist_edge = cv2.distanceTransform(fg, cv2.DIST_L2, 3)
    rim_blend = np.clip((edge_feather_px - dist_edge) / max(float(edge_feather_px), 1.0), 0.0, 1.0) * 0.36
    soil_dark = np.array([15.0, 23.0, 14.0], dtype=np.float32)
    rgb = rgb * (1.0 - rim_blend[..., None]) + soil_dark * rim_blend[..., None]

    out = np.dstack([np.clip(np.round(rgb), 0, 255).astype(np.uint8), np.clip(np.round(a), 0, 255).astype(np.uint8)])
    out[out[..., 3] < 6, :] = 0
    return out


def build_emerge_vine_part(
    col_rgb: np.ndarray,
    trunk_rgba: np.ndarray,
    canopy_rgba: np.ndarray,
    target_h: int,
    anchor_x: float,
    anchor_floor_y: float,
    buried_px: int = 48,
    tilt_deg: float = 0.0,
    shade_mul: float = 1.0,
    trim_bot_px: int = 58,
    width_scale: float = 1.0,
    flip_x: bool = False,
) -> tuple[tuple[np.ndarray, int, int], tuple[np.ndarray, int, int]]:
    """Extract upright thorny crimson-sap spear vine, strip any white bottom fade, CIE-Lab lock to Overgrowth tree,
    extend solid root stem downward into buried buffer, and derive matching additive glowing sap mask."""
    if flip_x:
        col_rgb = col_rgb[:, ::-1]
    cut = cutout_from_white_bg(col_rgb, has_dust=False)
    cut = cut[: max(64, cut.shape[0] - trim_bot_px), :]
    ys, xs = np.where(cut[..., 3] > 6)
    tight = cut[int(ys.min()) : int(ys.max()) + 1, int(xs.min()) : int(xs.max()) + 1]

    # Harmonize color & cylindrical lighting identically to giant_vine via 90° transpose through harmonize_vine_to_v10_tree
    horiz = np.rot90(tight, k=1)  # top tip -> left edge, bottom base -> right edge
    horiz_h = harmonize_vine_to_v10_tree(horiz, trunk_rgba, canopy_rgba)
    upright = np.rot90(horiz_h, k=3)

    # Extend lower stem smoothly downwards (`pad_bot`) repeating solid lower trunk rows so ZERO white fade shows at peak thrust!
    pad_bot = 72
    uh, uw = upright.shape[:2]
    stem_band = upright[max(0, uh - 46) : max(1, uh - 6), :].copy()
    ext = np.zeros((uh + pad_bot, uw, 4), dtype=np.uint8)
    ext[:uh, :] = upright
    for r in range(pad_bot):
        src_r = r % stem_band.shape[0]
        ext[uh + r, :] = stem_band[src_r, :]

    sc = target_h / max(1, ext.shape[0])
    tw = max(20, int(round(ext.shape[1] * sc * width_scale)))
    resized = Image.fromarray(ext, "RGBA").resize((tw, target_h), Image.Resampling.LANCZOS)
    if abs(tilt_deg) > 1e-3:
        resized = resized.rotate(tilt_deg, resample=Image.Resampling.BICUBIC, expand=True)
    arr = np.array(resized, dtype=np.float32)

    # Lower earth shadow darkening near bottom 22% of shaft + depth shade for back vine
    vh, vw = arr.shape[:2]
    yy = np.arange(vh, dtype=np.float32)[:, None]
    bot_ao = np.clip((yy - vh * 0.72) / max(vh * 0.28, 1.0), 0.0, 1.0) * 0.34
    shadow_col = np.array([12.0, 22.0, 14.0], dtype=np.float32)
    arr[..., :3] = arr[..., :3] * shade_mul * (1.0 - bot_ao[..., None]) + shadow_col * bot_ao[..., None]
    arr[arr[..., 3] < 6.0, :] = 0.0
    vine_u8 = np.clip(np.round(arr), 0, 255).astype(np.uint8)

    # Matching additive fiery scarlet-crimson sap vein glow (`rot90` matches make_vine_sap_coat tip polarity!)
    # Attenuate slightly vs giant_vine so slender bark braids & dark thorns stay razor-readable under additive glow
    sap_rot = make_vine_sap_coat(np.rot90(vine_u8, k=1)).astype(np.float32)
    sap_rot[..., 3] *= 0.66
    sap_u8 = np.ascontiguousarray(np.clip(np.round(np.rot90(sap_rot, k=3)), 0, 255).astype(np.uint8))

    # Alignment: center at (anchor_cx, anchor_floor_y), keeping solid lower root embedded `buried_px` below ground slit
    # When tilted (`tilt_deg != 0`), pivot cleanly around the lower stem entry center so crisscrossed bases meet in the pit!
    _, fxs = np.where(vine_u8[..., 3] > 24)
    root_ys = vine_u8[max(0, vh - max(12, buried_px)) :, :, 3] > 24
    r_xs = np.where(root_ys)[1]
    base_cx = float(r_xs.mean()) if len(r_xs) else (float(fxs.mean()) if len(fxs) else vw * 0.5)
    ox = int(round(anchor_x - base_cx))
    oy = int(round(anchor_floor_y - (vh - buried_px)))
    return (vine_u8, ox, oy), (sap_u8, ox, oy)


def make_focused_dirt_eruption(
    cx: float,
    cy: float,
    spread_w: float,
    height: float,
    seed: int = 11,
) -> tuple[np.ndarray, int, int]:
    """Focused Overgrowth vertical soil clod & faceted flagstone fountain burst (`slam_debris` aesthetic, zero horizontal arena scatter)."""
    iw = max(120, int(round(spread_w)))
    ih = max(120, int(round(height)))
    canvas = Image.new("RGBA", (iw, ih), (0, 0, 0, 0))
    draw = ImageDraw.Draw(canvas)
    rng = np.random.default_rng(seed)

    stone_pal = [
        ((78, 84, 58), (44, 50, 34)),   # mossy grey-olive stone
        ((88, 72, 54), (48, 38, 28)),   # Overgrowth dark brown flagstone
        ((64, 72, 46), (34, 42, 24)),   # damp forest dirt clump
        ((106, 86, 62), (56, 46, 33)),  # rim-lit pebble highlight
    ]

    # Fountain distribution: narrower at bottom crater mouth, fanning gently upward in V-cone
    for k in range(22):
        u_h = float(rng.uniform(0.06, 0.94))  # 0=top, 1=bottom
        cone_half = (0.14 + 0.34 * (1.0 - u_h)) * iw
        px = iw * 0.50 + float(rng.uniform(-cone_half, cone_half))
        py = u_h * ih * 0.88 + ih * 0.04
        rad = float(rng.uniform(4.5, 13.5)) * (0.65 + 0.45 * (1.0 - abs(u_h - 0.55)))
        light_col, dark_col = stone_pal[k % len(stone_pal)]

        # Irregular 5-7 vertex polygonal faceted chunk (NO circles!)
        n_v = int(rng.integers(5, 8))
        pts = []
        ang0 = float(rng.uniform(0.0, math.tau))
        for j in range(n_v):
            a = ang0 + (j / n_v) * math.tau + float(rng.uniform(-0.14, 0.14))
            rr = rad * float(rng.uniform(0.76, 1.12))
            pts.append((px + math.cos(a) * rr, py + math.sin(a) * rr * 0.78))
        draw.polygon(pts, fill=(*dark_col, 248))
        # Strict non-self-intersecting scaled inner-top bevel shifted toward upper-left Overgrowth skylight
        top_pts = [(px + (vx - px) * 0.76 - rad * 0.14, py + (vy - py) * 0.72 - rad * 0.18) for (vx, vy) in pts[: min(4, len(pts))]]
        if len(top_pts) >= 3:
            draw.polygon(top_pts, fill=(*light_col, 245))

    # Crisp dark woody earth/root splinters arcing outward
    for k in range(8):
        px = iw * 0.50 + float(rng.uniform(-iw * 0.36, iw * 0.36))
        py = float(rng.uniform(ih * 0.14, ih * 0.82))
        ang = math.atan2(py - ih * 0.96, px - iw * 0.50) + float(rng.uniform(-0.25, 0.25))
        ln = float(rng.uniform(10.0, 22.0))
        dx, dy = math.cos(ang) * ln, math.sin(ang) * ln
        nx, ny = -math.sin(ang) * 2.2, math.cos(ang) * 2.2
        spts = [(px - dx * 0.5, py - dy * 0.5), (px + nx, py + ny), (px + dx * 0.6, py + dy * 0.6), (px - nx * 0.6, py - ny * 0.6)]
        draw.polygon(spts, fill=(92, 84, 52, 235))

    arr = relight_earth_to_overgrowth(np.array(canvas, dtype=np.uint8), edge_feather_px=4)
    ox = int(round(cx - iw * 0.50))
    oy = int(round(cy - ih * 0.92))
    return arr, ox, oy


def build_earth_crater_split(
    crop_rgb: np.ndarray,
    target_w: int,
    anchor_cx: float,
    anchor_cy: float,
) -> tuple[tuple[np.ndarray, int, int], tuple[np.ndarray, int, int]]:
    """Split Overgrowth torn pit crater cleanly into rear rim + pit chasm (`back`) & foreground overlap lip (`front`)."""
    cut = cutout_from_white_bg(crop_rgb, has_dust=False)
    ys, xs = np.where(cut[..., 3] > 6)
    tight = cut[int(ys.min()) : int(ys.max()) + 1, int(xs.min()) : int(xs.max()) + 1]
    relit = relight_earth_to_overgrowth(tight, edge_feather_px=8)

    sc = target_w / max(1, relit.shape[1])
    th = max(24, int(round(relit.shape[0] * sc)))
    arr = np.array(Image.fromarray(relit, "RGBA").resize((target_w, th), Image.Resampling.LANCZOS), dtype=np.float32)

    yy, xx = np.mgrid[0:th, 0:target_w].astype(np.float32)
    ux = (xx / max(target_w - 1.0, 1.0)) * 2.0 - 1.0
    # Pit equator dips slightly in middle where front vine stem exits
    split_y = th * 0.56 + 10.0 * (1.0 - ux * ux)

    m_back = np.clip((split_y + 16.0 - yy) / 14.0, 0.0, 1.0)
    m_front = np.clip((yy - (split_y - 10.0)) / 12.0, 0.0, 1.0)

    back = arr.copy()
    back[..., 3] *= m_back
    back[back[..., 3] < 5.0, :] = 0.0

    front = arr.copy()
    front[..., 3] *= m_front
    front[front[..., 3] < 5.0, :] = 0.0

    ox = int(round(anchor_cx - target_w * 0.50))
    oy = int(round(anchor_cy - th * 0.56))
    return (
        (np.clip(np.round(back), 0, 255).astype(np.uint8), ox, oy),
        (np.clip(np.round(front), 0, 255).astype(np.uint8), ox, oy),
    )


def build_burrow_trail(crop_rgb: np.ndarray, left_x: float, right_x: float, floor_y: float) -> tuple[np.ndarray, int, int]:
    """Build elongated horizontal cracked forest soil & dust heave spanning between ENTRY_PT and EMERGE_PT."""
    cut = cutout_from_white_bg(crop_rgb, has_dust=True)
    ys, xs = np.where(cut[..., 3] > 6)
    tight = cut[int(ys.min()) : int(ys.max()) + 1, int(xs.min()) : int(xs.max()) + 1]
    relit = relight_earth_to_overgrowth(tight, edge_feather_px=12)

    tw = max(120, int(round(right_x - left_x)))
    th = max(28, int(round(relit.shape[0] * (tw / max(1, relit.shape[1])))))
    arr = np.array(Image.fromarray(relit, "RGBA").resize((tw, th), Image.Resampling.LANCZOS), dtype=np.float32)

    # Smooth left/right skirt cosine fade so crack ridge blends cleanly into meadows at both ends
    xx = np.arange(tw, dtype=np.float32)[None, :]
    fade_l = np.clip(xx / (tw * 0.14), 0.0, 1.0)
    fade_r = np.clip((tw - 1.0 - xx) / (tw * 0.14), 0.0, 1.0)
    arr[..., 3] *= np.sin(0.5 * math.pi * fade_l) * np.sin(0.5 * math.pi * fade_r)
    arr[arr[..., 3] < 5.0, :] = 0.0

    ox = int(round(left_x))
    oy = int(round(floor_y - th * 0.62))
    return np.clip(np.round(arr), 0, 255).astype(np.uint8), ox, oy


def main() -> None:
    for old in PARTS.glob("*.png"):
        old.unlink()

    body_clean = decontaminate_alpha_edges(np.array(Image.open(BODY_V11_PATH).convert("RGBA")), iters=5, strip_opaque_fringe=True)
    vine_v12 = decontaminate_alpha_edges(np.array(Image.open(VINE_V12_PATH).convert("RGBA")), iters=5, strip_opaque_fringe=True)
    vf = decontaminate_alpha_edges(np.array(Image.open(VF_PATH).convert("RGBA")), iters=3, strip_opaque_fringe=False)
    print(f"Loaded V12 Colossal Right-Wall Jaxtree {body_clean.shape[1]}x{body_clean.shape[0]} & slender vine {vine_v12.shape[1]}x{vine_v12.shape[0]}")

    # 0. Extend seamlessly (+TOP_BLEED upward sway bleed, +RIGHT_BLEED ultrawide bark/foliage bleed) & apply Overgrowth relighting!
    body_ext = build_v11_extended_body(body_clean)
    body = relight_body_to_overgrowth(body_ext)
    EH, EW = body.shape[:2]  # (756+110) x (1344+280) = 866 x 1624 at offset (0, -TOP_BLEED)
    sh_ext = (EH, EW)
    p_root_shadow = make_root_contact_shadow(body)

    # Helper translating native (x, y) into extended canvas coords (x, y + TOP_BLEED)
    def ep(pts: list[tuple[float, float]]) -> list[tuple[float, float]]:
        return [(x, y + TOP_BLEED) for (x, y) in pts]

    # 1. ZERO-SEAM Overhanging Top Canopy Ceiling (`canopy_crown`) & Colossal Right-Wall Trunk + Sweeping Base Root (`trunk_body`)!
    m_canopy = poly_mask(sh_ext, ep([
        (485, -TOP_BLEED), (EW, -TOP_BLEED), (EW, 198), (1125, 198),
        (1035, 152), (960, 178), (820, 188), (695, 180), (575, 155), (485, 145),
    ]))
    m_trunk = poly_mask(sh_ext, ep([
        (930, 88), (EW, 88), (EW, 625), (500, 625), (500, 560),
        (760, 515), (925, 435), (968, 305), (945, 185),
    ]))

    p_canopy = extract_layer(body, m_canopy, feather=23)
    p_trunk = extract_layer(body, m_trunk, feather=23)

    # FRONT OVERHANGING BOUGH & CANOPY LIP COLLAR (`trunk_vine_collar`) wrapping directly over the upper roots of
    # the Hero Vine `V0=(995, 142)` AND trunk-flank companion vines `hang_vine_4 (1120, 132)` & `hang_vine_5 (1270, 148)`!
    m_collar = poly_mask(sh_ext, ep([
        (956, 15), (1344, 15), (1344, 164), (1235, 158), (1120, 148), (1055, 154), (1012, 149), (976, 142), (956, 134),
    ]))
    p_vine_collar = extract_layer(body, m_collar, feather=19)

    p_trunk_veins = extract_real_trunk_veins_glow(p_trunk)
    impact_x, impact_y = 1160.0, 485.0
    p_absorb_glow = make_radial_glow(
        sh_ext,
        [(impact_x, impact_y + TOP_BLEED, 165.0, 185.0), (1140.0, 365.0 + TOP_BLEED, 145.0, 175.0)],
        (250, 164, 158),
        (240, 60, 72),
        peak_a=180.0,
    ).astype(np.float32)
    p_absorb_glow[..., 3] *= (p_trunk[..., 3].astype(np.float32) / 255.0)
    p_absorb_glow = np.clip(p_absorb_glow, 0, 255).astype(np.uint8)

    # 2. 100% UNBROKEN Slender Braided Overgrowth Vine (CIE-Lab locked + natural whip-neck taper!)
    #    target_w = 880 -> 115px buried UP-RIGHT into overhanging canopy bough + 765px exposed sinuous liana (`12` bones at `65px/seg`)!
    vine_horiz = build_unbroken_giant_vine(vine_v12, p_trunk, p_canopy, target_w=VINE_TARGET_W)
    vine_sap_horiz = make_vine_sap_coat(vine_horiz)
    vine_u8, vine_ox, vine_oy = place_vine_diagonal(vine_horiz, v0=VINE_V0, deg=VINE_SETUP_DEG, burial=VINE_BURIAL)
    vine_sap_u8, vine_sap_ox, vine_sap_oy = place_vine_diagonal(vine_sap_horiz, v0=VINE_V0, deg=VINE_SETUP_DEG, burial=VINE_BURIAL)
    rad_v = math.radians(VINE_SETUP_DEG)
    u_dx, u_dy = -math.cos(rad_v), math.sin(rad_v)
    # Attach shockwave & fruit bundle cleanly to the 12-bone chain (`vine_5` = index 9 at `s = 9*65 = 585px`, `vine_7` = index 11 at `s = 11*65 = 715px`)
    v5_x = VINE_V0[0] + 9.0 * VINE_SEG * u_dx
    v5_y = VINE_V0[1] + 9.0 * VINE_SEG * u_dy
    bundle_cx = v5_x + 42.0 * u_dx + 46.0 * (-u_dy)
    bundle_cy = v5_y + 42.0 * u_dy + 46.0 * u_dx
    shock_cx = VINE_V0[0] + (11.0 * VINE_SEG + 44.0) * u_dx
    shock_cy = VINE_V0[1] + (11.0 * VINE_SEG + 44.0) * u_dy

    # 2b. 5 DISTINCT Companion Hanging Overgrowth Vines (different lengths, shapes, moss/leaves/forks & depth layers!)
    companion_parts: list[tuple[str, tuple[np.ndarray, int, int]]] = []
    for pname, fname, ax, ay, th_px, burial_px, d_shade in COMPANION_VINE_SPECS:
        raw_cv = np.array(Image.open(ROOT / "source_assets/monsters/snapping_jaxtree" / fname).convert("RGBA"))
        companion_parts.append(
            (pname, build_companion_hanging_vine(raw_cv, p_trunk, p_canopy, ax, ay, th_px, burial_px, d_shade))
        )

    # 3. 4 Overgrowth-Relit Mottled Plum Vanilla-Style Ripe Jaxfruits hung directly beneath V11's 4 russet calyxes!
    fruit_boxes = [
        (44, 388, 338, 718),
        (376, 406, 658, 716),
        (698, 404, 996, 720),
        (1042, 406, 1300, 714),
    ]
    raw_fruits = [
        Image.fromarray(relight_fruit_to_overgrowth(vf[y0:y1, x0:x1]), "RGBA")
        for (x0, y0, x1, y1) in fruit_boxes
    ]

    fruit_specs = [
        ("fruit_1", 0, 94, 606.0, 128.0),
        ("fruit_2", 1, 102, 705.0, 158.0),
        ("fruit_3", 2, 100, 818.0, 166.0),
        ("fruit_4", 3, 98, 923.0, 160.0),
    ]
    shriv_sheet = np.array(Image.open(SHRIVELED_PATH).convert("RGBA"))
    sh_h, sh_w = shriv_sheet.shape[:2]
    fruit_parts: list[tuple[str, tuple[np.ndarray, int, int]]] = []
    fruit_anchors: list[tuple[float, float, float, float]] = []
    for fname, ridx, tw, px, py in fruit_specs:
        f_im = raw_fruits[ridx]
        sc = tw / f_im.width
        th = max(1, int(round(f_im.height * sc)))
        fr = np.array(f_im.resize((tw, th), Image.Resampling.LANCZOS), dtype=np.uint8)
        fg = extract_fruit_rib_glow(fr)
        fox = int(round(px - tw * 0.50))
        foy = int(round(py - th * 0.08))
        fruit_parts.append((fname, (fr, fox, foy)))
        fruit_parts.append((f"{fname}_glow", (fg, fox, foy)))

        orig_top = np.where(fr[: max(4, int(th * 0.08)), :, 3] > 50)[1]
        orig_stem_wx = float(fox) + (float(orig_top.mean()) if len(orig_top) else tw * 0.50)
        orig_stem_wy = float(foy)
        fruit_anchors.append((orig_stem_wx, orig_stem_wy + 5.0, float(fox + tw * 0.50), float(foy + th * 0.54)))

        # Progressive wilting (`r=0`) & completely shriveled dry husk (`r=1`) cropped cleanly & stem-pinned to exact original green stem!
        cell_x0, cell_x1 = ridx * (sh_w // 4), (ridx + 1) * (sh_w // 4)
        for stage_row, stage_sfx, h_scale, dry_f in (
            (0, "wilt", 0.99, 0.25),
            (1, "dry", 0.96, 0.85),
        ):
            cy0, cy1 = stage_row * (sh_h // 2), (stage_row + 1) * (sh_h // 2)
            cell = shriv_sheet[cy0:cy1, cell_x0:cell_x1]
            cys, cxs = np.where(cell[..., 3] > 18)
            crop = cell[int(cys.min()) : int(cys.max()) + 1, int(cxs.min()) : int(cxs.max()) + 1]
            relit_crop = relight_shriveled_fruit_to_overgrowth(crop, dry_factor=dry_f)
            crop_im = Image.fromarray(relit_crop, "RGBA")
            s_th = max(1, int(round(th * h_scale)))
            s_tw = max(1, int(round(crop_im.width * (s_th / max(1, crop_im.height)))))
            s_arr = np.array(crop_im.resize((s_tw, s_th), Image.Resampling.LANCZOS), dtype=np.uint8)
            s_arr[s_arr[..., 3] < 6, :] = 0
            top_band = s_arr[: max(4, int(s_th * 0.08)), :, 3]
            txs = np.where(top_band > 50)[1]
            stem_cx = float(txs.mean()) if len(txs) else s_tw * 0.50
            sox = int(round(orig_stem_wx - stem_cx))
            soy = int(round(orig_stem_wy))
            fruit_parts.append((f"{fname}_{stage_sfx}", (s_arr, sox, soy)))

    sap_siphon_parts = [
        (f"ss_f{idx}", (make_sap_siphon_frame((EH, EW), p_canopy, p_trunk, fruit_anchors, idx, total_frames=6), 0, -TOP_BLEED))
        for idx in range(6)
    ]

    p_bundle = build_vine_fruit_bundle(p_trunk, p_canopy, bundle_cx, bundle_cy)

    # 4. V14 100% HAND-PAINTED Mega Crit Gouache Juice Explosion Flipbook (6 frames!), Fruit Rind Debris, Viscous Bark Drench & Cellular Spores!
    p_splatter_trunk = make_trunk_juice_splatter(p_trunk, impact_x, impact_y + TOP_BLEED)
    jb_flipbook_parts = [(f"jb_f{idx}", load_v14_flipbook_frame(idx, impact_x, impact_y, out_w=390, out_h=330)) for idx in range(6)]
    p_spray_l = load_v14_spray_sprite("v14_spray_left.png", impact_x - 30.0, impact_y - 12.0, target_h=240, anchor_frac=(0.76, 0.72))
    p_spray_u = load_v14_spray_sprite("v14_spray_up.png", impact_x - 4.0, impact_y - 42.0, target_h=235, anchor_frac=(0.45, 0.82))
    p_spray_d = load_v14_spray_sprite("v14_spray_down.png", impact_x + 12.0, impact_y + 28.0, target_h=235, anchor_frac=(0.35, 0.20))
    p_absorb_wisps = make_juice_absorb_wisps(impact_x, impact_y)
    p_bloom_mist = make_painterly_bloom_mist(
        sh_ext,
        [
            (606.0, 168.0 + TOP_BLEED),
            (705.0, 198.0 + TOP_BLEED),
            (818.0, 204.0 + TOP_BLEED),
            (923.0, 198.0 + TOP_BLEED),
        ],
    )
    # Anchor flat ground-slam shockwave & flying debris directly on stone arena floor right at 1P's feet `(295, 540)`!
    ground_slam_cx, ground_slam_cy = 295.0, 540.0
    p_slam_shock = make_slam_shockwave(ground_slam_cx, ground_slam_cy)
    p_slam_debris = make_slam_debris(ground_slam_cx, ground_slam_cy)

    # 5. V24 T4 Independent Subterranean Vine Ambush Assets (Right-side vertical plunge crater, burrow trail, 4 staggered non-trident vines + separate turf slits)
    entry_cx, entry_cy = 518.0, 544.0
    emerge_cx, emerge_cy = 242.0, 536.0
    vines_sheet = np.array(Image.open(V23_EMERGE_VINES_PATH).convert("RGB"))
    thorns_sheet = np.array(Image.open(V24_THORN_SPEARS_PATH).convert("RGB"))
    craters_sheet = np.array(Image.open(V23_EARTH_CRATERS_PATH).convert("RGB"))

    def composite_layer_group(items: list[tuple[np.ndarray, int, int]]) -> tuple[np.ndarray, int, int]:
        x0 = min(ox for _, ox, _ in items)
        y0 = min(oy for _, _, oy in items)
        x1 = max(ox + arr.shape[1] for arr, ox, _ in items)
        y1 = max(oy + arr.shape[0] for arr, _, oy in items)
        buf = Image.new("RGBA", (x1 - x0, y1 - y0), (0, 0, 0, 0))
        for arr, ox, oy in items:
            buf.alpha_composite(Image.fromarray(arr, "RGBA"), (ox - x0, oy - y0))
        out_u8 = np.array(buf, dtype=np.uint8)
        out_u8[out_u8[..., 3] < 6, :] = 0
        return out_u8, x0, y0

    # Four separate independent vines piercing upward inside/across 1P bounds (NO symmetric Ψ trident, NO cone convergence!):
    # Back pair (behind player in NCombatRoom): v1 (far-left S-barbed whip) & v3 (tall primary hero calyx bud)
    # Front pair (in front of player in NCombatRoom): v2 (left-center barbed slash) & v4 (right knee barbed shoot)
    p_em_vine_1, p_em_sap_1 = build_emerge_vine_part(
        thorns_sheet[:, 0:512], p_trunk, p_canopy,
        target_h=240, anchor_x=emerge_cx - 58.0, anchor_floor_y=emerge_cy - 8.0, buried_px=54, tilt_deg=+7.5, shade_mul=0.86, trim_bot_px=12, width_scale=0.88,
    )
    p_em_vine_3, p_em_sap_3 = build_emerge_vine_part(
        vines_sheet[:, 340:680], p_trunk, p_canopy,
        target_h=296, anchor_x=emerge_cx + 18.0, anchor_floor_y=emerge_cy - 4.0, buried_px=58, tilt_deg=+5.0, shade_mul=0.96, trim_bot_px=24, width_scale=0.96,
    )
    p_em_vine_2, p_em_sap_2 = build_emerge_vine_part(
        thorns_sheet[:, 512:1024], p_trunk, p_canopy,
        target_h=224, anchor_x=emerge_cx - 22.0, anchor_floor_y=emerge_cy + 10.0, buried_px=54, tilt_deg=-8.0, shade_mul=0.98, trim_bot_px=12, width_scale=0.88, flip_x=True,
    )
    p_em_vine_4, p_em_sap_4 = build_emerge_vine_part(
        thorns_sheet[:, 512:1024], p_trunk, p_canopy,
        target_h=196, anchor_x=emerge_cx + 58.0, anchor_floor_y=emerge_cy + 6.0, buried_px=54, tilt_deg=+4.5, shade_mul=1.00, trim_bot_px=12, width_scale=0.82,
    )

    p_entry_crater_b, p_entry_crater_f = build_earth_crater_split(
        craters_sheet[0:422, 785:1344], target_w=152, anchor_cx=entry_cx, anchor_cy=entry_cy,
    )

    # Independent staggered small torn earth slits under each vine (replacing single giant bowl!)
    slit_src = craters_sheet[0:422, 785:1344]
    s1_b, s1_f = build_earth_crater_split(slit_src, target_w=76, anchor_cx=emerge_cx - 58.0, anchor_cy=emerge_cy - 8.0)
    s3_b, s3_f = build_earth_crater_split(slit_src[:, ::-1], target_w=92, anchor_cx=emerge_cx + 18.0, anchor_cy=emerge_cy - 4.0)
    s2_b, s2_f = build_earth_crater_split(slit_src[:, ::-1], target_w=80, anchor_cx=emerge_cx - 22.0, anchor_cy=emerge_cy + 10.0)
    s4_b, s4_f = build_earth_crater_split(slit_src, target_w=74, anchor_cx=emerge_cx + 58.0, anchor_cy=emerge_cy + 6.0)

    # Pre-split cleanly into Back-Row slits (wrapping v1 & v3) & Front-Row slits (wrapping v2 & v4)
    p_slit_back_b = composite_layer_group([s1_b, s3_b])
    p_slit_back_f = composite_layer_group([s1_f, s3_f])
    p_slit_front_b = composite_layer_group([s2_b, s4_b])
    p_slit_front_f = composite_layer_group([s2_f, s4_f])

    p_burrow_trail = build_burrow_trail(
        craters_sheet[422:756, 0:1344], left_x=emerge_cx + 40.0, right_x=entry_cx - 18.0, floor_y=541.0,
    )
    p_entry_debris = make_focused_dirt_eruption(entry_cx, entry_cy, spread_w=165.0, height=160.0, seed=41)
    p_emerge_debris = make_focused_dirt_eruption(emerge_cx, emerge_cy, spread_w=240.0, height=220.0, seed=73)

    meta: dict[str, dict] = {}
    parts: list[tuple[str, object]] = [
        ("root_shadow", (p_root_shadow, 0, -TOP_BLEED)),
        *companion_parts,
        ("canopy_crown", (p_canopy, 0, -TOP_BLEED)),
        ("trunk_body", (p_trunk, 0, -TOP_BLEED)),
        ("trunk_absorb_glow", (p_absorb_glow, 0, -TOP_BLEED)),
        ("trunk_veins_glow", (p_trunk_veins, 0, -TOP_BLEED)),
        ("bloom_mist", (p_bloom_mist, 0, -TOP_BLEED)),
        *sap_siphon_parts,
        *fruit_parts,
        ("juice_splatter_trunk", (p_splatter_trunk, 0, -TOP_BLEED)),
        ("burrow_trail", p_burrow_trail),
        ("entry_crater_back", p_entry_crater_b),
        ("giant_vine", (vine_u8, vine_ox, vine_oy)),
        ("vine_sap_glow", (vine_sap_u8, vine_sap_ox, vine_sap_oy)),
        ("entry_crater_front", p_entry_crater_f),
        ("entry_debris", p_entry_debris),
        ("trunk_vine_collar", (p_vine_collar, 0, -TOP_BLEED)),
        ("vine_fruit_bundle", p_bundle),
        *jb_flipbook_parts,
        ("juice_spray_left", p_spray_l),
        ("juice_spray_up", p_spray_u),
        ("juice_spray_down", p_spray_d),
        ("juice_absorb_wisps", p_absorb_wisps),
        ("slam_shockwave", p_slam_shock),
        ("slam_debris", p_slam_debris),
        ("emerge_slit_back_b", p_slit_back_b),
        ("emerge_vine_1", p_em_vine_1),
        ("emerge_sap_1", p_em_sap_1),
        ("emerge_vine_3", p_em_vine_3),
        ("emerge_sap_3", p_em_sap_3),
        ("emerge_slit_back_f", p_slit_back_f),
        ("emerge_slit_front_b", p_slit_front_b),
        ("emerge_vine_2", p_em_vine_2),
        ("emerge_sap_2", p_em_sap_2),
        ("emerge_vine_4", p_em_vine_4),
        ("emerge_sap_4", p_em_sap_4),
        ("emerge_slit_front_f", p_slit_front_f),
        ("emerge_debris", p_emerge_debris),
    ]

    print("Saving V14 True-Coil & Hand-Painted Gouache VFX SnappingJaxtree Spine parts:")
    for pname, item in parts:
        if isinstance(item, tuple):
            save_part_at(pname, item[0], item[1], item[2], meta)
        else:
            save_part(pname, item, meta)

    (PARTS / "meta.json").write_text(json.dumps(meta, indent=2), encoding="utf-8")

    cols = 6
    cell = 220
    rows = math.ceil(len(parts) / cols)
    board = Image.new("RGBA", (cols * cell, rows * cell), (26, 31, 44, 255))
    bd = ImageDraw.Draw(board)
    for idx, (pname, _) in enumerate(parts):
        im = Image.open(PARTS / f"{pname}.png").convert("RGBA")
        sc = min((cell - 28) / max(1, im.width), (cell - 40) / max(1, im.height))
        rw, rh = max(1, int(round(im.width * sc))), max(1, int(round(im.height * sc)))
        thumb = im.resize((rw, rh), Image.Resampling.LANCZOS)
        gx, gy = (idx % cols) * cell, (idx // cols) * cell
        bd.rectangle([gx + 4, gy + 4, gx + cell - 4, gy + cell - 4], outline=(60, 72, 94, 255), width=1)
        board.alpha_composite(thumb, (gx + (cell - rw) // 2, gy + 26 + (cell - 32 - rh) // 2))
        bd.text((gx + 10, gy + 8), pname, fill=(224, 232, 245, 255))
    board.save(HERE / "out/jaxtree_spine_parts.png")
    print(f"Wrote {len(parts)} parts & audit sheet -> {HERE / 'out/jaxtree_spine_parts.png'}")


if __name__ == "__main__":
    main()
