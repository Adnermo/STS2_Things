"""Surgical part segmentation, shoulder/throat inpainting, and Van Gogh doodle ribbon painting
for the Act 3 Journey Boss: 想象之兽 (Beast of Imagination).

Input:  tools/ImaginationBeastRig/work/imagination_beast_clean.png (1404x795 RGBA)
Output: tools/ImaginationBeastRig/work/parts/*.png + parts_meta.json + parts_audit.png
"""
from __future__ import annotations

import json
import math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
WORK = HERE / "work"
SRC_PATH = WORK / "imagination_beast_clean.png"
PARTS_DIR = WORK / "parts"


def poly_mask(h: int, w: int, pts: list[tuple[float, float]]) -> np.ndarray:
    m = np.zeros((h, w), dtype=np.uint8)
    arr = np.array(pts, dtype=np.int32).reshape((-1, 1, 2))
    cv2.fillPoly(m, [arr], 255)
    return m


def feather_mask(m: np.ndarray, radius: float = 1.5) -> np.ndarray:
    if radius <= 0.0:
        return (m.astype(np.float32) / 255.0)
    k = max(3, int(round(radius * 2)) | 1)
    return cv2.GaussianBlur(m.astype(np.float32) / 255.0, (k, k), radius * 0.55)


def crop_part(rgba: np.ndarray, pad: int = 4) -> tuple[Image.Image, tuple[int, int]]:
    al = rgba[:, :, 3]
    ys, xs = np.where(al > 4)
    if len(xs) == 0:
        return Image.fromarray(rgba, "RGBA"), (0, 0)
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(rgba.shape[1], int(xs.max()) + 1 + pad)
    y1 = min(rgba.shape[0], int(ys.max()) + 1 + pad)
    return Image.fromarray(rgba[y0:y1, x0:x1].copy(), "RGBA"), (x0, y0)


def paint_starry_throat(src_rgba: np.ndarray) -> np.ndarray:
    """Create the deep swirling starry galaxy inner-mouth mesh image (`mouth_interior`)
    anchored seamlessly from upper palate (y=428) down to behind lower lip (y=582).
    """
    H, W = src_rgba.shape[:2]
    out = np.zeros((H, W, 4), dtype=np.uint8)

    # Mouth interior polygon covering behind upper teeth down behind lower lip,
    # with a soft concave left opening curve so wide 36-deg jaw reveals a deep organic cosmic cavern!
    mouth_poly = [
        (112, 476), (180, 452), (272, 432), (356, 430), (424, 448),
        (482, 476), (502, 514), (478, 558), (406, 578), (312, 588),
        (212, 588), (138, 570), (104, 546), (118, 518), (112, 492),
    ]
    m_raw = poly_mask(H, W, mouth_poly)
    # Clip strictly to original whale alpha so at rest nothing ever leaks outside silhouette
    whale_fg = (src_rgba[:, :, 3] > 30).astype(np.uint8) * 255
    m_raw = cv2.bitwise_and(m_raw, whale_fg)

    # Synthesize matching deep midnight-indigo starry spiral throat canvas
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy = 228.0, 504.0
    dx = (xx - cx) / 1.35
    dy = (yy - cy)
    r = np.hypot(dx, dy)
    ang = np.arctan2(dy, dx)

    # Logarithmic cosmic swirl matching the painted galaxy inside the whale's mouth
    swirl = np.sin(ang * 2.0 + r * 0.088 - 0.6) * 0.5 + 0.5
    swirl2 = np.sin(ang * 3.0 - r * 0.052 + 1.2) * 0.5 + 0.5
    depth_fade = np.clip(1.0 - r / 260.0, 0.0, 1.0)

    # Painterly quantized bands (matte gouache, zero glossy neon!)
    band = np.floor((swirl * 0.72 + swirl2 * 0.28) * 4.0) / 3.0
    base_r = 20.0 + band * 32.0 + depth_fade * 14.0
    base_g = 17.0 + band * 26.0 + depth_fade * 10.0
    base_b = 54.0 + band * 54.0 + depth_fade * 24.0

    # Deep dark cavern shadow near the back throat (x > 340) and under upper teeth
    back_shade = np.clip((xx - 310.0) / 170.0, 0.0, 1.0)
    upper_shade = np.clip((476.0 - yy) / 48.0, 0.0, 1.0)
    shade = 1.0 - 0.48 * back_shade - 0.35 * upper_shade
    synth = np.stack([base_r * shade, base_g * shade, base_b * shade], axis=-1)

    # Blend ONLY true dark starry mouth-cavity pixels from the original artwork
    # (strictly excluding cream upper teeth & light-blue lip pixels so teeth NEVER duplicate into the throat!)
    rgb_f = src_rgba[:, :, :3].astype(np.float32)
    luma = rgb_f[:, :, 0] * 0.299 + rgb_f[:, :, 1] * 0.587 + rgb_f[:, :, 2] * 0.114
    is_cavity_color = (luma < 110.0) & (rgb_f[:, :, 2] >= rgb_f[:, :, 0] - 8.0) & (rgb_f[:, :, 0] < 115.0)
    # Visible original mouth cavity polygon (strictly below upper teeth and above lower lip rim)
    orig_cav_poly = [
        (108, 492), (186, 476), (272, 456), (344, 444), (386, 452),
        (356, 474), (308, 496), (254, 522), (196, 542), (138, 548), (94, 536), (92, 514),
    ]
    cav_raw = cv2.bitwise_and(poly_mask(H, W, orig_cav_poly), (is_cavity_color.astype(np.uint8) * 255))
    # Erode 2px then blur so zero bright tooth edge bleeds in
    cav_raw = cv2.erode(cav_raw, np.ones((3, 3), np.uint8))
    orig_cav = feather_mask(cav_raw, 4.5)[:, :, None]
    comp = synth * (1.0 - orig_cav) + rgb_f * orig_cav

    # Add crisp hand-painted tiny chalk stars inside the newly revealed deep throat area
    rng = np.random.default_rng(20261129)
    comp_u8 = np.clip(comp, 0, 255).astype(np.uint8)
    for _ in range(72):
        sx = int(rng.integers(90, 470))
        sy = int(rng.integers(450, 578))
        if m_raw[sy, sx] < 128 or orig_cav[sy, sx, 0] > 0.55:
            continue
        rad = int(rng.choice([1, 1, 1, 2, 2]))
        col = (242, 234, 206) if rng.random() > 0.3 else (196, 214, 248)
        cv2.circle(comp_u8, (sx, sy), rad, col, -1, cv2.LINE_AA)

    # Soft inner swirl accent brushstrokes
    for k in range(5):
        pts = []
        a0 = k * 1.25
        for step in range(28):
            u = step / 27.0
            rad_s = 24.0 + u * 135.0
            ang_s = a0 + u * 2.2
            px = int(round(cx + math.cos(ang_s) * rad_s * 1.35))
            py = int(round(cy + math.sin(ang_s) * rad_s * 0.72))
            if 0 <= px < W and 0 <= py < H and m_raw[py, px] > 128 and orig_cav[py, px, 0] < 0.4:
                pts.append((px, py))
        if len(pts) >= 4:
            cv2.polylines(comp_u8, [np.array(pts, np.int32)], False, (76, 74, 138), 2, cv2.LINE_AA)

    # Soft feather + deeper receding concave cavern entrance on the left edge (x < 178)
    # so wide jaw opening reveals a deep organic starry gullet with ZERO flat straight cut!
    alpha_f = feather_mask(m_raw, 2.2)
    cavern_curve_x = 128.0 + 34.0 * np.sin(np.clip((yy - 460.0) / 118.0, 0.0, 1.0) * math.pi)
    left_cavern_fade = np.clip((xx - cavern_curve_x) / 42.0, 0.0, 1.0)
    alpha_f = alpha_f * np.where(xx < 192.0, left_cavern_fade ** 0.85, 1.0)
    out[:, :, :3] = comp_u8
    out[:, :, 3] = np.clip(alpha_f * 255.0, 0, 255).astype(np.uint8)
    return out


def inpaint_belly_behind_near_fin(torso: np.ndarray, near_fin_mask: np.ndarray) -> np.ndarray:
    """Cleanly inpaint the golden-ochre belly swirl, warm umber chest grooves, and cobalt flank
    underneath the removed near pectoral fin shoulder so sweeping the fin leaves ZERO ghost mark or flap!
    """
    H, W = torso.shape[:2]
    out = torso.copy()

    # Smooth anatomical lower belly silhouette continuing seamlessly across the removed fin shoulder:
    # Tuck chest curve cleanly above jaw_lower's collar so ZERO triangular flap ever pokes below fin_near!
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    belly_bot_y = np.interp(
        xx,
        [490, 535, 585, 645, 705, 765, 820, 860],
        [548, 552, 552, 544, 534, 526, 518, 514],
    )
    above_belly_bot = (yy <= belly_bot_y).astype(np.uint8) * 255

    # The region where fin_near overlaps the torso body (shoulder + belly edge)
    belly_zone = poly_mask(H, W, [
        (542, 438), (686, 438), (785, 500), (795, 545),
        (690, 558), (575, 560), (534, 556), (532, 500),
    ])

    # Generously dilate near_fin_mask to erase 100% of the fin blade AND any dark rim halo
    fin_dil = cv2.dilate(near_fin_mask, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (15, 15)))
    # Clear ALL alpha where the fin blade hangs out below the smooth belly contour!
    below_fin = cv2.bitwise_and(fin_dil, cv2.bitwise_not(above_belly_bot))
    out[:, :, 3] = np.where(below_fin > 128, 0, out[:, :, 3])
    # Also clear any remnant pixels in the fin's entire hanging exterior region & chin overlap below belly_bot_y
    hanging_fin_clear = poly_mask(H, W, [
        (510, 540), (795, 515), (1010, 710), (1010, 775), (840, 775), (510, 635),
    ])
    hanging_below = cv2.bitwise_and(hanging_fin_clear, cv2.bitwise_not(above_belly_bot))
    out[:, :, 3] = np.where(hanging_below > 128, 0, out[:, :, 3])

    inpaint_hole = cv2.bitwise_and(fin_dil, belly_zone)
    inpaint_hole = cv2.bitwise_and(inpaint_hole, above_belly_bot)

    # Smooth horizontal-curved Van Gogh golden-ochre belly brush strokes (matching surrounding belly texture!)
    # Transition cleanly from deep cobalt-indigo shoulder (y < 462) to warm golden-ochre belly (y >= 468)!
    hole_f = feather_mask(inpaint_hole, 3.0)
    # Horizontal curved belly ridges following the whale's chin-to-belly anatomical flow!
    ridge_y = yy + 14.0 * np.sin((xx - 560.0) * 0.022) - (xx - 640.0) * 0.14
    wave = np.sin(ridge_y * 0.28) * 0.5 + 0.5
    gold_hi = np.array([222.0, 168.0, 74.0], dtype=np.float32)
    gold_mid = np.array([196.0, 134.0, 56.0], dtype=np.float32)
    gold_lo = np.array([154.0, 96.0, 44.0], dtype=np.float32)
    g_tex = np.where(
        (wave > 0.64)[:, :, None],
        gold_hi,
        np.where((wave > 0.30)[:, :, None], gold_mid, gold_lo),
    )
    # Upper dark cobalt-indigo shoulder ridge right above the golden belly line
    cobalt_mid = np.array([28.0, 62.0, 128.0], dtype=np.float32)
    cobalt_hi = np.array([46.0, 92.0, 162.0], dtype=np.float32)
    c_tex = np.where((wave > 0.52)[:, :, None], cobalt_hi, cobalt_mid)

    # Smooth curved seam separating upper cobalt flank from lower golden belly across x=550..695
    flank_seam_y = np.interp(xx, [535, 585, 635, 685, 740], [492, 474, 466, 456, 442])
    gold_mix = np.clip((yy - flank_seam_y) / 14.0, 0.0, 1.0)[:, :, None]
    synth_patch = c_tex * (1.0 - gold_mix) + g_tex * gold_mix

    # Blend synthesized gouache patch cleanly into torso inside the inpaint hole
    out[:, :, :3] = np.clip(
        out[:, :, :3].astype(np.float32) * (1.0 - hole_f[:, :, None]) + synth_patch * hole_f[:, :, None],
        0, 255
    ).astype(np.uint8)
    out[:, :, 3] = np.maximum(out[:, :, 3], (hole_f * 255.0).astype(np.uint8))

    # Paint a clean hand-drawn dark warm-umber underside rim line right along belly_bot_y across x=535..800
    rim_pts = [
        (int(x), int(round(np.interp(
            x,
            [535, 585, 645, 705, 765, 810],
            [551, 551, 543, 533, 525, 519],
        ))))
        for x in range(535, 808, 10)
    ]
    rim_canvas = out[:, :, :3].copy()
    cv2.polylines(rim_canvas, [np.array(rim_pts, np.int32)], False, (52, 40, 46), 4, cv2.LINE_AA)
    rim_mask = np.zeros((H, W), dtype=np.uint8)
    cv2.polylines(rim_mask, [np.array(rim_pts, np.int32)], False, 255, 5, cv2.LINE_AA)
    rim_f = (rim_mask.astype(np.float32) / 255.0) * np.clip(hole_f * 1.4, 0.0, 1.0)
    out[:, :, :3] = np.clip(
        out[:, :, :3].astype(np.float32) * (1.0 - rim_f[:, :, None]) + rim_canvas.astype(np.float32) * rim_f[:, :, None],
        0, 255
    ).astype(np.uint8)

    # Anti-alias the newly cut lower belly edge cleanly
    edge_band = np.clip((belly_bot_y + 1.5 - yy) / 2.2, 0.0, 1.0)
    in_x = ((xx >= 525) & (xx <= 812)).astype(np.float32)
    out[:, :, 3] = np.where((in_x > 0.5) & ((fin_dil > 64) | (yy > belly_bot_y)), (edge_band * 255.0).astype(np.uint8), out[:, :, 3])

    # Keep ONLY the largest connected component of torso_mesh (eliminates any tiny floating specks!)
    fg_t = (out[:, :, 3] > 24).astype(np.uint8)
    n_cc, cc_labels, cc_stats, _ = cv2.connectedComponentsWithStats(fg_t, connectivity=8)
    if n_cc > 1:
        best_cc = 1 + int(np.argmax(cc_stats[1:, cv2.CC_STAT_AREA]))
        keep = (cc_labels == best_cc)
        keep_d = cv2.dilate(keep.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
        out[:, :, 3] = np.where(keep_d, out[:, :, 3], 0)
    return out


def paint_van_gogh_ribbon(
    w: int,
    h: int,
    palette: list[tuple[int, int, int]],
    outline_col: tuple[int, int, int],
    spark_col: tuple[int, int, int],
    seed: int,
    wave_amp: float = 20.0,
    thickness: float = 22.0,
) -> Image.Image:
    """Paint an authentic STS2 matte-gouache Van Gogh impasto brushstroke paint-ribbon.
    Tapers gracefully at both ends with chunky broken dry-brush edges, 3-tone swirled impasto
    bands, subtle indigo rim contour, and tiny chalk stars/specks — ZERO neon blur!
    """
    rng = np.random.default_rng(seed)
    canvas = np.zeros((h, w, 4), dtype=np.uint8)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)

    u = np.clip((xx - 16.0) / max(w - 32.0, 1.0), 0.0, 1.0)
    # Graceful organic S-curve centerline
    cy = h * 0.5 + np.sin(u * math.pi * 2.15 + 0.35) * wave_amp + np.sin(u * math.pi * 4.2) * (wave_amp * 0.18)
    # Taper smoothly to sharp brushstroke tips at head & tail
    taper = np.maximum(np.sin(u * math.pi), 0.0) ** 0.72
    # Slight dry-brush width wobble
    wobble = 1.0 + 0.14 * np.sin(u * 29.0 + seed) + 0.08 * np.cos(u * 53.0)
    half_w = thickness * taper * wobble
    dy = yy - cy
    nd = np.abs(dy) / np.maximum(half_w, 1e-3)

    # Ribbons have split dry-brush wisps at the trailing tail (u > 0.72)
    bristle = np.sin(dy * 0.42 + u * 8.0) * 0.16 * np.clip((u - 0.55) * 2.2, 0.0, 1.0)
    mask_val = nd + bristle
    inside = (u > 0.005) & (u < 0.995) & (mask_val < 1.0)
    alpha_f = np.clip((1.0 - mask_val) * 6.5, 0.0, 1.0) * ((u > 0.002) & (u < 0.998))

    # 3-tone quantized impasto brushstroke striations flowing along the ribbon!
    flow_band = np.sin(dy * 0.24 + np.sin(u * 11.0 + seed) * 1.4) * 0.5 + 0.5
    # Highlight on upper-left crest, shadow on lower crest
    crest = np.clip(0.5 - dy / np.maximum(half_w * 2.2, 1.0), 0.0, 1.0)
    tone = flow_band * 0.55 + crest * 0.45

    c_dark = np.array(palette[0], dtype=np.float32)
    c_mid = np.array(palette[1], dtype=np.float32)
    c_hi = np.array(palette[2], dtype=np.float32)
    rgb = np.where(
        (tone > 0.64)[:, :, None],
        c_hi,
        np.where((tone > 0.32)[:, :, None], c_mid, c_dark),
    )

    # Thin hand-painted dark local-color contour rim (authentic STS2 style!)
    rim = (mask_val > 0.80) & (mask_val < 1.02)
    rgb = np.where(rim[:, :, None], np.array(outline_col, dtype=np.float32), rgb)

    canvas[:, :, :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    canvas[:, :, 3] = np.clip(alpha_f * 255.0, 0, 255).astype(np.uint8)

    # Add hand-drawn impasto dash strokes & tiny chalk star flecks along the ribbon
    rgb_img = canvas[:, :, :3].copy()
    for _ in range(18):
        uu = float(rng.uniform(0.10, 0.88))
        px = int(round(16.0 + uu * (w - 32.0)))
        py0 = h * 0.5 + math.sin(uu * math.pi * 2.15 + 0.35) * wave_amp
        hw = thickness * (math.sin(uu * math.pi) ** 0.72)
        py = int(round(py0 + rng.uniform(-0.55, 0.55) * hw))
        if 2 <= px < w - 2 and 2 <= py < h - 2 and canvas[py, px, 3] > 180:
            cv2.circle(rgb_img, (px, py), int(rng.choice([1, 2])), spark_col, -1, cv2.LINE_AA)

    # Add a delicate curved chalk swirl flourish in the widest belly of the ribbon
    pts_swirl = []
    for i in range(26):
        uu = 0.22 + (i / 25.0) * 0.48
        px = int(round(16.0 + uu * (w - 32.0)))
        py = int(round(
            h * 0.5 + math.sin(uu * math.pi * 2.15 + 0.35) * wave_amp
            + math.sin(uu * math.pi * 6.0) * (thickness * 0.24)
        ))
        pts_swirl.append((px, py))
    cv2.polylines(rgb_img, [np.array(pts_swirl, np.int32)], False, spark_col, 2, cv2.LINE_AA)
    canvas[:, :, :3] = rgb_img
    return Image.fromarray(canvas, "RGBA")


def paint_doodle_star(size: int, kind: str) -> Image.Image:
    """Paint authentic hand-drawn matte cream-gold chalk doodle stars & crescents matching the whale's belly."""
    im = np.zeros((size, size, 4), dtype=np.uint8)
    c = size / 2.0
    cream = (248, 236, 198, 255)
    gold = (224, 174, 78, 255)
    ink = (26, 36, 72, 235)

    if kind == "star5":
        pts = []
        for i in range(10):
            ang = -math.pi / 2 + i * math.pi / 5.0
            rad = size * (0.41 if i % 2 == 0 else 0.19)
            # Slight hand-drawn imperfection
            rad *= 1.0 + 0.05 * math.sin(i * 2.3)
            pts.append((c + math.cos(ang) * rad, c + math.sin(ang) * rad))
        arr = np.array(pts, np.int32).reshape((-1, 1, 2))
        cv2.fillPoly(im, [arr], gold, cv2.LINE_AA)
        cv2.polylines(im, [arr], True, ink, 5, cv2.LINE_AA)
        cv2.polylines(im, [arr], True, cream, 3, cv2.LINE_AA)
        # Inner hand-drawn core dot
        cv2.circle(im, (int(c), int(c)), max(3, size // 14), cream, -1, cv2.LINE_AA)
    elif kind == "star4":
        pts = []
        for i in range(8):
            ang = -math.pi / 2 + i * math.pi / 4.0
            rad = size * (0.43 if i % 2 == 0 else 0.14)
            pts.append((c + math.cos(ang) * rad, c + math.sin(ang) * rad))
        arr = np.array(pts, np.int32).reshape((-1, 1, 2))
        cv2.fillPoly(im, [arr], cream, cv2.LINE_AA)
        cv2.polylines(im, [arr], True, ink, 4, cv2.LINE_AA)
        cv2.polylines(im, [arr], True, gold, 2, cv2.LINE_AA)
    elif kind == "crescent":
        yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
        d1 = np.hypot(xx - (c - 2.0), yy - c)
        d2 = np.hypot(xx - (c + size * 0.15), yy - (c - size * 0.06))
        r1 = size * 0.37
        r2 = size * 0.30
        body = (d1 <= r1) & (d2 >= r2)
        rim = ((d1 <= r1 + 2.8) & (d2 >= r2 - 2.5)) & (~body)
        im[rim] = ink
        im[body] = cream
        # Warm golden inner shading along bottom curve
        shade = body & (yy > c + size * 0.08)
        im[shade] = gold
        # Slight AA smoothing on alpha
        im[:, :, 3] = cv2.GaussianBlur(im[:, :, 3], (3, 3), 0.7)
    return Image.fromarray(im, "RGBA")


def extract_all() -> dict:
    PARTS_DIR.mkdir(parents=True, exist_ok=True)
    src_im = Image.open(SRC_PATH).convert("RGBA")
    src = np.array(src_im)
    H, W = src.shape[:2]
    fg = (src[:, :, 3] > 20).astype(np.uint8) * 255

    # ------------------------------------------------------------------
    # 1. NEAR PECTORAL FIN (`fin_near`)
    # ------------------------------------------------------------------
    # Generous outer clearance on the free-hanging lower/outer edges so 100% of the bright cyan rim stays on fin_near!
    fin_near_poly = [
        (560, 468), (576, 446), (610, 440), (644, 452), (670, 476),
        (724, 510), (784, 548), (838, 594), (892, 646), (945, 686),
        (1002, 726), (1000, 764), (912, 766), (826, 744), (748, 704),
        (676, 654), (618, 596), (576, 544), (558, 498),
    ]
    m_fin_near = cv2.bitwise_and(poly_mask(H, W, fin_near_poly), fg)
    # Color-refine shoulder edge: exclude warm golden/brown chin & belly pixels near shoulder
    rgb_f = src[:, :, :3].astype(np.float32)
    is_gold = (rgb_f[:, :, 0] - rgb_f[:, :, 2] > 26.0) & (rgb_f[:, :, 1] > 85.0)
    yy_g, xx_g = np.mgrid[0:H, 0:W]
    is_warm_chin = (rgb_f[:, :, 0] - rgb_f[:, :, 2] > 8.0) & (xx_g < 606) & (yy_g > 475) & (yy_g < 572)
    shoulder_box = np.zeros((H, W), dtype=bool)
    shoulder_box[435:580, 550:730] = True
    m_fin_near = np.where((shoulder_box & is_gold) | is_warm_chin, 0, m_fin_near).astype(np.uint8)
    # Keep largest connected component so zero stray specks remain
    n_cc, cc_labels, cc_stats, _ = cv2.connectedComponentsWithStats(m_fin_near, connectivity=8)
    if n_cc > 1:
        best_cc = 1 + int(np.argmax(cc_stats[1:, cv2.CC_STAT_AREA]))
        m_fin_near = np.where(cc_labels == best_cc, 255, 0).astype(np.uint8)
    # Clean morphological close to keep rim solid without jagged holes
    m_fin_near = cv2.morphologyEx(m_fin_near, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5)))
    m_fin_near = cv2.bitwise_and(m_fin_near, fg)

    fin_near_rgba = src.copy()
    fin_near_rgba[:, :, 3] = np.minimum(src[:, :, 3], (feather_mask(m_fin_near, 1.0) * 255.0).astype(np.uint8))

    # ------------------------------------------------------------------
    # 2. FAR PECTORAL FIN (`fin_far`)
    # ------------------------------------------------------------------
    fin_far_poly = [
        (468, 616), (528, 602), (582, 590), (610, 622), (656, 718),
        (648, 734), (608, 728), (546, 694), (492, 650),
    ]
    m_fin_far = cv2.bitwise_and(poly_mask(H, W, fin_far_poly), fg)
    # Exclude golden chin pixels at the top border (R > B + 20)
    m_fin_far = np.where(is_gold & (np.mgrid[0:H, 0:W][0] < 632), 0, m_fin_far).astype(np.uint8)
    n_cc, cc_labels, cc_stats, _ = cv2.connectedComponentsWithStats(m_fin_far, connectivity=8)
    if n_cc > 1:
        best_cc = 1 + int(np.argmax(cc_stats[1:, cv2.CC_STAT_AREA]))
        m_fin_far = np.where(cc_labels == best_cc, 255, 0).astype(np.uint8)

    fin_far_rgba = np.zeros_like(src)
    fin_far_rgba[:, :, :3] = src[:, :, :3]
    fin_far_rgba[:, :, 3] = np.minimum(src[:, :, 3], (feather_mask(m_fin_far, 1.0) * 255.0).astype(np.uint8))
    # Extend far fin root UPWARD smoothly (~22px) as a rounded shoulder dome strictly INSIDE the belly silhouette
    root_ext = np.zeros((H, W), dtype=np.uint8)
    cv2.ellipse(root_ext, (534, 606), (48, 22), -14, 0, 360, 255, -1, cv2.LINE_AA)
    ext_only = (root_ext > 128) & (fin_far_rgba[:, :, 3] < 200)
    fin_far_rgba[ext_only] = np.array([34, 64, 96, 255], dtype=np.uint8)

    # ------------------------------------------------------------------
    # 3. EYE IRIS (`eye_iris`)
    # ------------------------------------------------------------------
    eye_cx, eye_cy = 447.0, 396.0
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    eye_d = np.hypot((xx - eye_cx) / 34.5, (yy - eye_cy) / 33.5)
    eye_a = np.clip((1.03 - eye_d) * 10.0, 0.0, 1.0)
    eye_rgba = src.copy()
    eye_rgba[:, :, 3] = np.minimum(src[:, :, 3], (eye_a * 255.0).astype(np.uint8))

    # ------------------------------------------------------------------
    # 4. LOWER JAW (`jaw_lower`)
    # ------------------------------------------------------------------
    # Trace carefully around the lower blue lip rim & golden chin grooves, ending smoothly tucked under fin_near shoulder
    jaw_poly = [
        (114, 492), (92, 506), (76, 524), (74, 544), (96, 558),
        (154, 560), (218, 544), (274, 520), (326, 490), (382, 466),
        (444, 464), (492, 474), (528, 492), (566, 500), (596, 548),
        (586, 588), (524, 612), (434, 636), (346, 646), (254, 636),
        (164, 628), (104, 620), (62, 586), (48, 552), (58, 522), (88, 496),
    ]
    m_jaw = cv2.bitwise_and(poly_mask(H, W, jaw_poly), fg)
    # Remove any pixels belonging to fin_near or fin_far, and keep largest connected component (ZERO stray specks!)
    m_jaw = cv2.bitwise_and(m_jaw, cv2.bitwise_not(m_fin_near))
    m_jaw = cv2.bitwise_and(m_jaw, cv2.bitwise_not(m_fin_far))
    n_cc, cc_labels, cc_stats, _ = cv2.connectedComponentsWithStats(m_jaw, connectivity=8)
    if n_cc > 1:
        best_cc = 1 + int(np.argmax(cc_stats[1:, cv2.CC_STAT_AREA]))
        m_jaw = np.where(cc_labels == best_cc, 255, 0).astype(np.uint8)
    # Soft feather on the rear hinge edge (x > 522) so the jaw collar blends smoothly into the throat
    jaw_af = feather_mask(m_jaw, 1.0)
    rear_fade = np.clip((588.0 - xx) / 56.0, 0.0, 1.0)
    # Only apply rear_fade inside the throat overlap x > 520 (never cut the chin bottom!)
    rear_blend = np.where((xx > 520) & (yy < 582), rear_fade, 1.0)
    jaw_rgba = src.copy()
    jaw_rgba[:, :, 3] = np.minimum(src[:, :, 3], (jaw_af * rear_blend * 255.0).astype(np.uint8))

    # ------------------------------------------------------------------
    # 5. MOUTH INTERIOR (`mouth_interior` — weighted 2-bone cosmic starry throat!)
    # ------------------------------------------------------------------
    mouth_rgba = paint_starry_throat(src)

    # ------------------------------------------------------------------
    # 6. TORSO + HEAD + TAIL STOCK + FORKED CRESCENT FLUKES (`torso_mesh`)
    # ------------------------------------------------------------------
    torso = src.copy()

    # 6a. Remove fin_far cleanly
    far_dil = cv2.dilate(m_fin_far, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3)))
    torso[:, :, 3] = np.where(far_dil > 128, 0, torso[:, :, 3])

    # 6b. Remove jaw_lower cleanly (only leaving upper head, snout, teeth, cheek & throat overlap x > 505)
    jaw_cut_poly = [
        (46, 515), (90, 492), (104, 514), (82, 538), (112, 556),
        (180, 554), (255, 532), (326, 496), (392, 470), (455, 470),
        (506, 488), (546, 514), (566, 562), (554, 608), (470, 636),
        (340, 650), (180, 636), (68, 616), (42, 560),
    ]
    m_jaw_cut = poly_mask(H, W, jaw_cut_poly)
    # Softly remove lower jaw from torso, keeping upper baleen teeth 100% untouched!
    torso[:, :, 3] = np.where(m_jaw_cut > 128, 0, torso[:, :, 3])

    # 6c. Remove mouth cavity gap pixels inside torso behind the upper teeth (replaced by weighted `mouth_interior`!)
    # Keep upper teeth & upper jaw 100% solid!
    mouth_hole_poly = [
        (92, 494), (176, 472), (274, 448), (358, 438), (402, 452),
        (366, 486), (260, 538), (130, 558), (82, 534),
    ]
    m_mouth_hole = poly_mask(H, W, mouth_hole_poly)
    # Only clear deep dark cavity pixels (not bright cream upper teeth!)
    luma = rgb_f[:, :, 0] * 0.299 + rgb_f[:, :, 1] * 0.587 + rgb_f[:, :, 2] * 0.114
    tooth_bot_y = np.interp(xx, [70, 145, 235, 310, 360], [500, 492, 470, 456, 444])
    is_tooth = (luma > 132.0) & (yy <= tooth_bot_y)
    clear_mouth = (m_mouth_hole > 128) & (~is_tooth)
    torso[:, :, 3] = np.where(clear_mouth, 0, torso[:, :, 3])

    # 6d. Paint clean dark-indigo shadowed eye socket behind `eye_iris` on `torso_mesh`
    sock_d = np.hypot((xx - eye_cx) / 36.0, (yy - eye_cy) / 35.0)
    sock_f = np.clip((1.05 - sock_d) * 5.0, 0.0, 1.0)
    # Deep matte dark-indigo eyelid crease shading (matches surrounding indigo rings!)
    sock_col = np.zeros((H, W, 3), dtype=np.float32)
    sock_col[:, :, 0] = 20.0 + 18.0 * np.clip(sock_d, 0.0, 1.0)
    sock_col[:, :, 1] = 28.0 + 24.0 * np.clip(sock_d, 0.0, 1.0)
    sock_col[:, :, 2] = 52.0 + 36.0 * np.clip(sock_d, 0.0, 1.0)
    torso[:, :, :3] = np.clip(
        torso[:, :, :3].astype(np.float32) * (1.0 - sock_f[:, :, None]) + sock_col * sock_f[:, :, None],
        0, 255
    ).astype(np.uint8)

    # 6e. Remove fin_near and cleanly inpaint the golden-ochre belly swirl underneath its shoulder!
    torso = inpaint_belly_behind_near_fin(torso, m_fin_near)

    # ------------------------------------------------------------------
    # 7. HAND-PAINTED VAN GOGH DOODLE PAINT-RIBBONS & CHALK STARS
    # ------------------------------------------------------------------
    ribbon_cobalt = paint_van_gogh_ribbon(
        520, 136,
        palette=[(24, 58, 126), (48, 106, 186), (118, 174, 232)],
        outline_col=(18, 30, 68),
        spark_col=(244, 234, 198),
        seed=101,
        wave_amp=22.0,
        thickness=24.0,
    )
    ribbon_gold = paint_van_gogh_ribbon(
        480, 124,
        palette=[(168, 108, 44), (218, 162, 66), (248, 224, 146)],
        outline_col=(72, 46, 28),
        spark_col=(252, 244, 214),
        seed=202,
        wave_amp=19.0,
        thickness=20.0,
    )
    ribbon_crimson = paint_van_gogh_ribbon(
        420, 112,
        palette=[(124, 42, 36), (186, 72, 52), (228, 134, 82)],
        outline_col=(48, 20, 24),
        spark_col=(248, 228, 176),
        seed=303,
        wave_amp=17.0,
        thickness=16.0,
    )
    doodle_star_a = paint_doodle_star(96, "star5")
    doodle_star_b = paint_doodle_star(84, "star4")
    doodle_crescent = paint_doodle_star(88, "crescent")

    # ------------------------------------------------------------------
    # 8. CROP & SAVE ALL PARTS + METADATA
    # ------------------------------------------------------------------
    parts_full = {
        "torso_mesh": torso,
        "mouth_interior": mouth_rgba,
        "jaw_lower": jaw_rgba,
        "eye_iris": eye_rgba,
        "fin_near": fin_near_rgba,
        "fin_far": fin_far_rgba,
    }
    meta = {
        "source_size": [W, H],
        "parts": {},
    }
    cropped_imgs: dict[str, Image.Image] = {}
    for name, arr in parts_full.items():
        im, (x0, y0) = crop_part(arr, pad=4)
        im.save(PARTS_DIR / f"{name}.png")
        cropped_imgs[name] = im
        meta["parts"][name] = {"x0": x0, "y0": y0, "w": im.width, "h": im.height}

    fx_parts = {
        "ribbon_cobalt": ribbon_cobalt,
        "ribbon_gold": ribbon_gold,
        "ribbon_crimson": ribbon_crimson,
        "doodle_star_a": doodle_star_a,
        "doodle_star_b": doodle_star_b,
        "doodle_crescent": doodle_crescent,
    }
    for name, im in fx_parts.items():
        im.save(PARTS_DIR / f"{name}.png")
        cropped_imgs[name] = im
        meta["parts"][name] = {"x0": 0, "y0": 0, "w": im.width, "h": im.height}

    (WORK / "parts_meta.json").write_text(json.dumps(meta, indent=2), encoding="utf-8")

    # ------------------------------------------------------------------
    # 9. RENDER VISUAL AUDIT SHEET (`work/parts_audit.png`)
    # ------------------------------------------------------------------
    def alpha_comp(dst: np.ndarray, layer: np.ndarray) -> np.ndarray:
        a = layer[:, :, 3:4].astype(np.float32) / 255.0
        return dst * (1.0 - a) + layer[:, :, :3].astype(np.float32) * a

    # Reconstruct whale at rest in exact slot draw order:
    # fin_far -> mouth_interior -> torso_mesh -> eye_iris -> jaw_lower -> fin_near
    bg = np.full((H, W, 3), (26, 28, 38), dtype=np.float32)
    recon = bg.copy()
    for lname in ["fin_far", "mouth_interior", "torso_mesh", "eye_iris", "jaw_lower", "fin_near"]:
        recon = alpha_comp(recon, parts_full[lname])
    orig_vis = alpha_comp(bg.copy(), src)
    diff = np.abs(recon - orig_vis)
    diff_vis = np.clip(diff * 4.0, 0, 255).astype(np.uint8)
    mean_diff = float(diff.mean())
    print(f"Reconstruction mean RGB diff vs clean original: {mean_diff:.3f}")

    # Build 3x3 audit visual sheet
    pw, ph = 520, 320
    cells = []
    specs = [
        ("1. ORIGINAL", orig_vis.astype(np.uint8)),
        ("2. RECONSTRUCTED (6 SLOTS)", recon.astype(np.uint8)),
        (f"3. 4x DIFF (mean={mean_diff:.2f})", diff_vis),
        ("4. TORSO_MESH (INPAINTED)", alpha_comp(bg.copy(), torso).astype(np.uint8)),
        ("5. JAW + MOUTH_INTERIOR", alpha_comp(alpha_comp(bg.copy(), mouth_rgba), jaw_rgba)[390:660, 40:620].astype(np.uint8)),
        ("6. FIN_NEAR + FIN_FAR + EYE", None),
        ("7. RIBBON_COBALT", None),
        ("8. RIBBON_GOLD + CRIMSON", None),
        ("9. DOODLE STARS & CRESCENT", None),
    ]
    for title, img_arr in specs:
        box = np.full((ph, pw, 3), (22, 24, 32), dtype=np.uint8)
        if img_arr is not None:
            ih, iw = img_arr.shape[:2]
            sc = min((pw - 16) / iw, (ph - 34) / ih)
            nw, nh = max(1, int(iw * sc)), max(1, int(ih * sc))
            res = cv2.resize(img_arr, (nw, nh), interpolation=cv2.INTER_AREA)
            ox = (pw - nw) // 2
            oy = 28 + (ph - 34 - nh) // 2
            box[oy:oy + nh, ox:ox + nw] = res
        elif "FIN_NEAR" in title:
            # Show fin_near, fin_far, and eye_iris side by side clearly!
            sub_items = [
                (cropped_imgs["fin_near"], 200),
                (cropped_imgs["fin_far"], 150),
                (cropped_imgs["eye_iris"], 120),
            ]
            cx_cur = 14
            for si, max_w in sub_items:
                sa = np.array(si)
                sc = min(max_w / max(sa.shape[1], 1), (ph - 52) / max(sa.shape[0], 1))
                nw, nh = max(1, int(sa.shape[1] * sc)), max(1, int(sa.shape[0] * sc))
                r_sa = cv2.resize(sa, (nw, nh), interpolation=cv2.INTER_AREA)
                oy = 28 + (ph - 36 - nh) // 2
                if cx_cur + nw <= pw - 6:
                    a = r_sa[:, :, 3:4].astype(np.float32) / 255.0
                    box[oy:oy + nh, cx_cur:cx_cur + nw] = (
                        box[oy:oy + nh, cx_cur:cx_cur + nw] * (1 - a) + r_sa[:, :, :3] * a
                    ).astype(np.uint8)
                cx_cur += nw + 16
        elif "RIBBON_COBALT" in title:
            sa = np.array(ribbon_cobalt)
            sc = min((pw - 20) / sa.shape[1], (ph - 44) / sa.shape[0])
            nw, nh = int(sa.shape[1] * sc), int(sa.shape[0] * sc)
            r_sa = cv2.resize(sa, (nw, nh), interpolation=cv2.INTER_AREA)
            oy = 28 + (ph - 36 - nh) // 2
            ox = (pw - nw) // 2
            a = r_sa[:, :, 3:4].astype(np.float32) / 255.0
            box[oy:oy + nh, ox:ox + nw] = (box[oy:oy + nh, ox:ox + nw] * (1 - a) + r_sa[:, :, :3] * a).astype(np.uint8)
        elif "RIBBON_GOLD" in title:
            for idx, r_im in enumerate([ribbon_gold, ribbon_crimson]):
                sa = np.array(r_im)
                sc = min((pw - 24) / sa.shape[1], 125 / sa.shape[0])
                nw, nh = int(sa.shape[1] * sc), int(sa.shape[0] * sc)
                r_sa = cv2.resize(sa, (nw, nh), interpolation=cv2.INTER_AREA)
                oy = 32 + idx * 140
                ox = (pw - nw) // 2
                a = r_sa[:, :, 3:4].astype(np.float32) / 255.0
                box[oy:oy + nh, ox:ox + nw] = (box[oy:oy + nh, ox:ox + nw] * (1 - a) + r_sa[:, :, :3] * a).astype(np.uint8)
        elif "DOODLE STARS" in title:
            for idx, s_im in enumerate([doodle_star_a, doodle_star_b, doodle_crescent]):
                sa = np.array(s_im)
                nw, nh = int(sa.shape[1] * 1.45), int(sa.shape[0] * 1.45)
                r_sa = cv2.resize(sa, (nw, nh), interpolation=cv2.INTER_AREA)
                ox = 32 + idx * 155
                oy = 28 + (ph - 36 - nh) // 2
                a = r_sa[:, :, 3:4].astype(np.float32) / 255.0
                box[oy:oy + nh, ox:ox + nw] = (box[oy:oy + nh, ox:ox + nw] * (1 - a) + r_sa[:, :, :3] * a).astype(np.uint8)
        cv2.putText(box, title, (10, 20), cv2.FONT_HERSHEY_SIMPLEX, 0.52, (245, 224, 150), 1, cv2.LINE_AA)
        cells.append(box)

    sheet = np.vstack([
        np.hstack(cells[0:3]),
        np.hstack(cells[3:6]),
        np.hstack(cells[6:9]),
    ])
    Image.fromarray(sheet).save(WORK / "parts_audit.png")
    print(f"Saved {len(cropped_imgs)} parts -> {PARTS_DIR} and audit -> {WORK / 'parts_audit.png'}")
    return meta


if __name__ == "__main__":
    extract_all()
