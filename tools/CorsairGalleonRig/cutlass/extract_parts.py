"""Extract & inpaint clean articulated parts + lineless Mega Crit matte-gouache VFX
for corsair_cutlass_bot (弯刀登船机, source 924x864, facing LEFT).

Guarantees:
- Removes enclosed pure-white cutout hole inside sash notch (650, 691..699)
- Exact pixel partition of original silhouette so rest-pose MAE is near-zero
- Clean matte-gouache backing / joint caps painted inside every hidden limb seam
  (shoulders, elbows, wrists, collar, head crown under tricorne, torso under sash,
  thighs behind fluttering sash tails, knees, ankle, pulley wheel behind front yoke strap)
- Crisp 2-3 tone lineless Mega Crit gouache VFX (zero black comic outlines, zero blurry neon)
"""
from __future__ import annotations

import json
import math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
SRC = ROOT / 'source_assets/monsters/corsair_galleon/corsair_cutlass_rgba.png'
OUT_PARTS = HERE / 'parts'
OUT_DIR = HERE / 'out'
OUT_PARTS.mkdir(parents=True, exist_ok=True)
OUT_DIR.mkdir(parents=True, exist_ok=True)


def poly_mask(h: int, w: int, pts: list[tuple[float, float]]) -> np.ndarray:
    m = np.zeros((h, w), dtype=np.uint8)
    cv2.fillPoly(m, [np.array(pts, dtype=np.int32)], 255)
    return m > 0


def feather_mask(m_bool: np.ndarray, sigma: float = 0.7) -> np.ndarray:
    return cv2.GaussianBlur(m_bool.astype(np.float32), (0, 0), sigma)


def over(dst: np.ndarray, src_rgba: np.ndarray) -> np.ndarray:
    """Alpha-composite src_rgba (float32 0..255) over dst (float32 0..255)."""
    sa = src_rgba[..., 3:4] / 255.0
    da = dst[..., 3:4] / 255.0
    oa = sa + da * (1.0 - sa)
    out = np.zeros_like(dst, dtype=np.float32)
    out[..., :3] = (src_rgba[..., :3] * sa + dst[..., :3] * da * (1.0 - sa)) / np.maximum(oa, 1e-6)
    out[..., 3:4] = oa * 255.0
    return out


def under(fg: np.ndarray, bg_rgba: np.ndarray) -> np.ndarray:
    """Place bg_rgba behind fg (straight alpha float32 0..255)."""
    return over(bg_rgba.astype(np.float32), fg.astype(np.float32))


def paint_poly(layer: np.ndarray, pts: list[tuple[float, float]], col: tuple[int, int, int, int]) -> None:
    im = Image.fromarray(np.clip(layer, 0, 255).astype(np.uint8), 'RGBA')
    ov = Image.new('RGBA', im.size, (0, 0, 0, 0))
    ImageDraw.Draw(ov, 'RGBA').polygon(pts, fill=col)
    im.alpha_composite(ov)
    layer[...] = np.array(im, dtype=np.float32)


def paint_ellipse(layer: np.ndarray, cx: float, cy: float, rx: float, ry: float,
                  col: tuple[int, int, int, int], ang_deg: float = 0.0) -> None:
    h, w = layer.shape[:2]
    m = np.zeros((h, w), dtype=np.uint8)
    cv2.ellipse(m, (int(round(cx)), int(round(cy))), (max(1, int(round(rx))), max(1, int(round(ry)))),
                ang_deg, 0, 360, 255, -1, lineType=cv2.LINE_AA)
    ov = np.zeros((h, w, 4), dtype=np.float32)
    ov[..., :3] = col[:3]
    ov[..., 3] = (m.astype(np.float32) / 255.0) * col[3]
    layer[...] = over(layer, ov)


def save_part(meta: dict, name: str, canvas_rgba: np.ndarray, pad: int = 3) -> None:
    arr = np.clip(canvas_rgba, 0, 255).astype(np.uint8)
    ys, xs = np.where(arr[..., 3] > 2)
    assert len(xs) > 0, f'Empty part: {name}!'
    h, w = arr.shape[:2]
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(w, int(xs.max()) + pad + 1)
    y1 = min(h, int(ys.max()) + pad + 1)
    crop = arr[y0:y1, x0:x1]
    Image.fromarray(crop, 'RGBA').save(OUT_PARTS / f'{name}.png', optimize=True)
    meta[name] = {'x': x0, 'y': y0, 'w': x1 - x0, 'h': y1 - y0}


def clean_source(arr: np.ndarray) -> np.ndarray:
    """Remove enclosed white cutout hole inside sash notch (650, 691..699) and its fringe."""
    out = arr.astype(np.float32).copy()
    sub = out[685:706, 645:658]
    r, g, b, a = sub[..., 0], sub[..., 1], sub[..., 2], sub[..., 3]
    chroma = np.max(sub[..., :3], 2) - np.min(sub[..., :3], 2)
    white_hole = (a > 10) & (r > 215) & (g > 195) & (b > 195) & (chroma < 32)
    # Softly remove white hole & darken 1px red fringe adjacent to it
    fringe = (cv2.dilate(white_hole.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0) & (~white_hole)
    sub[white_hole, 3] = 0.0
    sub[white_hole, :3] = 0.0
    # Pull bright pink-white fringe back toward rich crimson sash tone
    bright_f = fringe & (r > 165) & (g > 110)
    sub[bright_f, 0] = 128.0
    sub[bright_f, 1] = 66.0
    sub[bright_f, 2] = 62.0
    sub[bright_f, 3] *= 0.65
    out[685:706, 645:658] = sub
    return out


def inpaint_region(src_rgb: np.ndarray, mask_hole: np.ndarray, valid_mask: np.ndarray, radius: int = 7) -> np.ndarray:
    """Inpaint `mask_hole` using only valid neighborhood pixels via Telea + subtle matte smoothing."""
    work = src_rgb.copy().astype(np.uint8)
    # Fill outside valid_mask with nearest valid color first so Telea never samples black/background!
    inv_valid = (~valid_mask) & (~mask_hole)
    if np.any(inv_valid) and np.any(valid_mask):
        _, idx = cv2.distanceTransformWithLabels(
            (~valid_mask).astype(np.uint8), cv2.DIST_L2, 3, labelType=cv2.DIST_LABEL_PIXEL
        )
        vy, vx = np.where(valid_mask)
        # Fallback fast dilate-fill for local collar around mask_hole
        dil_hole = cv2.dilate(mask_hole.astype(np.uint8), np.ones((radius * 2 + 5, radius * 2 + 5), np.uint8)) > 0
        need = inv_valid & dil_hole
        if np.any(need):
            known = valid_mask.copy()
            col = work.astype(np.float32)
            for _ in range(radius * 2 + 4):
                k = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
                new = k & (~known) & dil_hole
                if not np.any(new):
                    break
                s = cv2.blur(col * known[..., None], (3, 3))
                c = cv2.blur(known.astype(np.float32), (3, 3))
                col[new] = s[new] / np.maximum(c[new, None], 1e-6)
                known = known | new
            work = np.clip(col, 0, 255).astype(np.uint8)
    res = cv2.inpaint(work, mask_hole.astype(np.uint8) * 255, radius, cv2.INPAINT_TELEA)
    return res.astype(np.float32)


def cut_layer(src: np.ndarray, mask: np.ndarray) -> np.ndarray:
    out = np.zeros_like(src, dtype=np.float32)
    out[..., :3] = src[..., :3]
    out[..., 3] = src[..., 3] * mask.astype(np.float32)
    return out


def make_vfx(meta: dict, h: int, w: int) -> None:
    """Create crisp lineless Mega Crit matte-gouache VFX (zero black outlines, zero blurry neon)."""
    # 1. ground_shadow: soft warm-dark deck ellipse centered under stance feet
    sh = np.zeros((h, w, 4), dtype=np.float32)
    paint_ellipse(sh, 608, 849, 250, 22, (16, 12, 16, 145))
    paint_ellipse(sh, 444, 851, 68, 12, (12, 9, 13, 120))
    paint_ellipse(sh, 800, 849, 44, 10, (12, 9, 13, 125))
    sh_im = Image.fromarray(np.clip(sh, 0, 255).astype(np.uint8), 'RGBA').filter(ImageFilter.GaussianBlur(radius=9))
    save_part(meta, 'ground_shadow', np.array(sh_im, dtype=np.float32), pad=2)

    # 2. eye_glow: soft warm pale-yellow gouache halo over eye (475, 139)
    eg = np.zeros((h, w, 4), dtype=np.float32)
    paint_ellipse(eg, 475, 139, 30, 32, (255, 244, 176, 110))
    paint_ellipse(eg, 475, 139, 19, 21, (255, 250, 208, 185))
    paint_ellipse(eg, 475, 139, 11, 13, (255, 255, 232, 235))
    eg_im = Image.fromarray(np.clip(eg, 0, 255).astype(np.uint8), 'RGBA').filter(ImageFilter.GaussianBlur(radius=5))
    save_part(meta, 'eye_glow', np.array(eg_im, dtype=np.float32), pad=2)

    # 3. slash_arc_a: sweeping downward-left angular 3-tone cutlass crescent (centered near left attack arc)
    # Placed around pivot (310, 420) so it sweeps dramatically across front-left strike zone!
    sa = Image.new('RGBA', (420, 460), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sa, 'RGBA')
    outer_a = [
        (360, 24), (272, 48), (180, 108), (104, 194), (56, 294), (42, 392), (76, 444),
        (110, 396), (138, 308), (186, 216), (254, 136), (332, 72), (382, 34),
    ]
    mid_a = [
        (348, 34), (262, 64), (174, 126), (108, 210), (70, 304), (62, 390), (84, 422),
        (104, 368), (128, 286), (174, 198), (242, 122), (318, 64),
    ]
    core_a = [
        (320, 50), (236, 90), (160, 156), (106, 236), (78, 320), (74, 384),
        (92, 336), (118, 258), (166, 180), (234, 110),
    ]
    # Crisp angular trail tooth / gouache notch sliver
    sliver_a = [(188, 66), (116, 132), (62, 216), (82, 206), (132, 132), (196, 78)]
    sd.polygon(outer_a, fill=(144, 196, 208, 195))
    sd.polygon(sliver_a, fill=(176, 218, 224, 160))
    sd.polygon(mid_a, fill=(216, 236, 238, 235))
    sd.polygon(core_a, fill=(250, 248, 236, 252))
    arr_sa = np.array(sa, dtype=np.float32)
    Image.fromarray(arr_sa.astype(np.uint8), 'RGBA').save(OUT_PARTS / 'slash_arc_a.png', optimize=True)
    meta['slash_arc_a'] = {'x': 20, 'y': 170, 'w': 420, 'h': 460}

    # 4. slash_arc_b: tighter backhand upward-left sweeping cutlass crescent (slash #2!)
    sb = Image.new('RGBA', (410, 380), (0, 0, 0, 0))
    sdb = ImageDraw.Draw(sb, 'RGBA')
    outer_b = [
        (376, 336), (272, 342), (168, 304), (82, 234), (32, 140), (28, 52), (76, 26),
        (96, 98), (136, 182), (202, 244), (286, 288), (364, 308),
    ]
    mid_b = [
        (356, 326), (258, 326), (164, 286), (92, 218), (50, 132), (48, 64), (74, 48),
        (88, 112), (128, 188), (194, 248), (276, 290),
    ]
    core_b = [
        (318, 314), (226, 302), (146, 256), (86, 186), (60, 114), (62, 68),
        (78, 126), (120, 196), (186, 252), (262, 292),
    ]
    sliver_b = [(142, 324), (72, 272), (26, 196), (48, 206), (92, 268), (154, 310)]
    sdb.polygon(outer_b, fill=(164, 206, 214, 192))
    sdb.polygon(sliver_b, fill=(238, 214, 152, 165))
    sdb.polygon(mid_b, fill=(224, 238, 236, 236))
    sdb.polygon(core_b, fill=(254, 248, 224, 252))
    Image.fromarray(np.array(sb, dtype=np.uint8), 'RGBA').save(OUT_PARTS / 'slash_arc_b.png', optimize=True)
    meta['slash_arc_b'] = {'x': 15, 'y': 205, 'w': 410, 'h': 380}

    # 5. guard_glint: crisp lineless 4-point metallic cross-star shimmer for parry/cast/power_up
    gg = Image.new('RGBA', (160, 160), (0, 0, 0, 0))
    gd = ImageDraw.Draw(gg, 'RGBA')
    cx, cy = 80, 80
    outer_star = [
        (cx, 6), (cx + 12, cy - 12), (154, cy), (cx + 12, cy + 12),
        (cx, 154), (cx - 12, cy + 12), (6, cy), (cx - 12, cy - 12),
    ]
    diag_star = [
        (cx - 38, cy - 38), (cx, cy - 10), (cx + 38, cy - 38), (cx + 10, cy),
        (cx + 38, cy + 38), (cx, cy + 10), (cx - 38, cy + 38), (cx - 10, cy),
    ]
    inner_star = [
        (cx, 26), (cx + 7, cy - 7), (134, cy), (cx + 7, cy + 7),
        (cx, 134), (cx - 7, cy + 7), (26, cy), (cx - 7, cy - 7),
    ]
    gd.polygon(diag_star, fill=(214, 234, 236, 175))
    gd.polygon(outer_star, fill=(244, 222, 148, 225))
    gd.polygon(inner_star, fill=(255, 252, 236, 255))
    Image.fromarray(np.array(gg, dtype=np.uint8), 'RGBA').save(OUT_PARTS / 'guard_glint.png', optimize=True)
    meta['guard_glint'] = {'x': 125, 'y': 380, 'w': 160, 'h': 160}

    # 6. slide_spark_a & slide_spark_b: crisp flat-gouache golden friction spark clusters at pulley wheel (646, 52)
    for idx, (sname, rays) in enumerate([
        ('slide_spark_a', [
            [(22, 62), (76, 18), (84, 26), (32, 66)],
            [(26, 66), (108, 42), (112, 52), (34, 72)],
            [(24, 70), (92, 78), (88, 86), (26, 76)],
            [(18, 56), (48, 12), (56, 16), (26, 58)],
        ]),
        ('slide_spark_b', [
            [(20, 64), (94, 14), (102, 22), (28, 70)],
            [(26, 68), (116, 60), (112, 70), (30, 74)],
            [(18, 58), (62, 28), (68, 36), (24, 62)],
            [(30, 74), (78, 96), (72, 102), (26, 78)],
        ]),
    ]):
        sp = Image.new('RGBA', (128, 114), (0, 0, 0, 0))
        spd = ImageDraw.Draw(sp, 'RGBA')
        for ri, poly in enumerate(rays):
            col = (242, 178, 68, 235) if ri % 2 == 0 else (252, 218, 116, 245)
            spd.polygon(poly, fill=col)
            # Crisp pale-cream inner shard
            cx_r = (poly[0][0] * 2 + poly[1][0]) / 3.0
            cy_r = (poly[0][1] * 2 + poly[1][1]) / 3.0
            inner = [poly[0], ((poly[0][0] + poly[1][0]) * 0.5, (poly[0][1] + poly[1][1]) * 0.5),
                     (cx_r + 3, cy_r + 3), poly[3]]
            spd.polygon(inner, fill=(255, 248, 212, 250))
        # Tiny detached ember diamond
        spd.polygon([(100, 26 + idx * 14), (112, 22 + idx * 14), (106, 34 + idx * 14), (96, 32 + idx * 14)],
                    fill=(255, 236, 152, 230))
        Image.fromarray(np.array(sp, dtype=np.uint8), 'RGBA').save(OUT_PARTS / f'{sname}.png', optimize=True)
        meta[sname] = {'x': 630, 'y': 0, 'w': 128, 'h': 114}

    # 7. dust_puff_a & dust_puff_b: flat 2-tone muted dusty deck gouache puffs (for zipline_land & die!)
    for dname, px, py, flip in [('dust_puff_a', 360, 760, False), ('dust_puff_b', 655, 760, True)]:
        dp = Image.new('RGBA', (190, 108), (0, 0, 0, 0))
        dpd = ImageDraw.Draw(dp, 'RGBA')
        base_p = [(18, 86), (8, 62), (34, 42), (68, 28), (108, 20), (146, 36), (176, 58), (182, 82), (148, 96), (72, 98)]
        hi_p = [(26, 62), (48, 42), (82, 30), (116, 26), (144, 42), (126, 56), (82, 58), (44, 68)]
        chip_p = [(152, 24), (172, 16), (180, 30), (160, 36)]
        if flip:
            base_p = [(190 - x, y) for x, y in base_p]
            hi_p = [(190 - x, y) for x, y in hi_p]
            chip_p = [(190 - x, y) for x, y in chip_p]
        dpd.polygon(base_p, fill=(142, 126, 114, 210))
        dpd.polygon(hi_p, fill=(184, 170, 154, 225))
        dpd.polygon(chip_p, fill=(168, 154, 138, 185))
        Image.fromarray(np.array(dp, dtype=np.uint8), 'RGBA').save(OUT_PARTS / f'{dname}.png', optimize=True)
        meta[dname] = {'x': px, 'y': py, 'w': 190, 'h': 108}


def main() -> None:
    raw = np.array(Image.open(SRC).convert('RGBA'))
    h, w = raw.shape[:2]
    src = clean_source(raw)
    solid = src[..., 3] > 20
    meta: dict[str, dict] = {}

    # ── Priority-ordered non-overlapping silhouette partition (exact 1:1 rest coverage!) ──
    # Order below assigns every opaque source pixel to exactly ONE canonical part first,
    # then each part receives rich hand-matched inpainted backing / rounded joint caps behind overlaps!
    m_hat = poly_mask(h, w, [
        (388, 6), (595, 6), (595, 118), (566, 126), (528, 114),
        (488, 102), (452, 108), (424, 132), (388, 118),
    ])

    m_yoke = poly_mask(h, w, [
        (638, 28), (661, 28), (661, 86), (656, 97), (648, 99), (641, 95), (639, 84),
    ])
    m_hook_tip = poly_mask(h, w, [
        (658, 114), (692, 114), (692, 174), (646, 174), (646, 126),
    ])
    # Circular-oval pulley front wheel rim around (645.5, 82.0)
    yy, xx = np.mgrid[0:h, 0:w]
    m_wheel_ell = (((xx - 645.5) / 30.5) ** 2 + ((yy - 82.0) / 38.5) ** 2) <= 1.0
    m_wheel = m_wheel_ell & (~m_yoke) & (~m_hook_tip)
    m_trolley_rod = poly_mask(h, w, [
        (566, 168), (620, 4), (674, 4), (674, 126), (622, 126), (598, 178),
    ]) & (~m_wheel) & (~m_yoke) & (~m_hook_tip)

    # Tiny front riveted bronze collar rim lip (overlaps head bottom seamlessly!)
    m_collar_front = poly_mask(h, w, [
        (444, 168), (470, 200), (496, 212), (522, 210), (546, 198), (558, 178), (560, 152),
        (595, 152), (640, 178), (640, 272), (446, 272), (428, 218),
    ])
    # Dark-slate riveted cylinder head
    m_head = poly_mask(h, w, [
        (438, 100), (548, 100), (552, 198), (522, 214), (496, 215), (466, 202), (444, 176),
    ]) & (~m_hat)

    # Eye oval inside head (475.2, 138.7), rx=11.0, ry=13.5
    m_eye = (((xx - 475.2) / 11.2) ** 2 + ((yy - 138.7) / 13.8) ** 2) <= 1.0

    # Right (viewer's left) ochre pauldron hood cap right along the painted ochre ridge crease
    m_pauldron_r = poly_mask(h, w, [
        (376, 218), (424, 212), (426, 290), (434, 344), (436, 366), (402, 336), (384, 292), (376, 250),
    ])

    # Cutlass arm (viewer's left)
    m_cutlass_hand = poly_mask(h, w, [
        (0, 220), (140, 320), (298, 514), (318, 524), (344, 540), (374, 588), (370, 640), (240, 640), (0, 520),
    ])
    m_arm_r_fore = poly_mask(h, w, [
        (292, 528), (366, 412), (392, 410), (426, 434), (424, 464), (340, 560), (312, 536),
    ]) & (~m_cutlass_hand)
    m_arm_r_upper = poly_mask(h, w, [
        (356, 424), (378, 290), (416, 324), (440, 364), (442, 404), (426, 444), (394, 412), (368, 416),
    ]) & (~m_pauldron_r) & (~m_arm_r_fore)

    # Boarding hook arm (viewer's right)
    m_hook = poly_mask(h, w, [
        (802, 474), (866, 462), (924, 500), (924, 626), (802, 626),
    ])
    m_arm_l_fore = poly_mask(h, w, [
        (760, 384), (796, 368), (812, 346), (824, 346), (868, 474), (812, 488),
    ]) & (~m_hook)
    m_arm_l_upper = poly_mask(h, w, [
        (722, 232), (742, 236), (820, 344), (806, 368), (770, 392), (714, 344), (722, 290),
    ]) & (~m_arm_l_fore)

    # Waist sash band & dual tattered hanging tails
    m_sash_waist = poly_mask(h, w, [
        (450, 448), (470, 448), (528, 462), (590, 456), (618, 444), (648, 442), (682, 422),
        (696, 456), (686, 514), (650, 524), (620, 532), (596, 526), (526, 524), (464, 524), (450, 480),
    ])
    # Refine waist sash bottom edge using reddish chroma so green chest bottom stays razor-clean
    is_red = (src[..., 0] > src[..., 1] + 18) & (src[..., 0] > 72)
    m_sash_tail_l = poly_mask(h, w, [
        (594, 518), (629, 518), (636, 616), (642, 690), (612, 712), (594, 712),
    ]) & (~m_sash_waist)
    m_sash_tail_r = poly_mask(h, w, [
        (626, 512), (658, 512), (684, 742), (640, 742), (634, 616),
    ]) & (~m_sash_waist) & (~m_sash_tail_l)

    # Legs & feet
    m_foot_r = poly_mask(h, w, [
        (386, 804), (446, 804), (458, 818), (470, 810), (484, 826), (484, 862), (386, 862),
    ])
    m_leg_r_shin = poly_mask(h, w, [
        (422, 668), (452, 678), (478, 692), (484, 718), (472, 818), (458, 822), (446, 812), (424, 720),
    ]) & (~m_foot_r)
    m_leg_r_thigh = poly_mask(h, w, [
        (476, 526), (542, 560), (558, 608), (486, 698), (456, 678), (428, 668), (434, 646),
    ]) & (~m_sash_waist) & (~m_leg_r_shin)

    m_peg_leg = poly_mask(h, w, [
        (686, 646), (734, 650), (776, 622), (796, 678), (826, 860), (776, 860), (694, 694),
    ])
    m_leg_l_thigh = poly_mask(h, w, [
        (648, 536), (684, 524), (702, 536), (764, 636), (734, 654), (694, 654), (664, 616),
    ]) & (~m_sash_waist) & (~m_sash_tail_r) & (~m_peg_leg)

    m_pelvis = poly_mask(h, w, [
        (518, 548), (646, 548), (646, 634), (566, 634), (528, 586),
    ]) & (~m_leg_r_thigh) & (~m_leg_l_thigh) & (~m_sash_tail_l) & (~m_sash_tail_r)

    # Build strict mutually-exclusive ownership for exact rest-pose reconstruction!
    owner = np.full((h, w), -1, dtype=np.int32)
    ordered_masks = [
        ('hat_tricorne',   m_hat),
        ('trolley_yoke',   m_yoke),
        ('trolley_hook_tip', m_hook_tip),
        ('trolley_wheel',  m_wheel),
        ('trolley_rod',    m_trolley_rod),
        ('head_cyl',       m_head),
        ('pauldron_r',     m_pauldron_r),
        ('cutlass_hand',   m_cutlass_hand),
        ('arm_r_fore',     m_arm_r_fore),
        ('arm_r_upper',    m_arm_r_upper),
        ('boarding_hook',  m_hook),
        ('arm_l_fore',     m_arm_l_fore),
        ('arm_l_upper',    m_arm_l_upper),
        ('sash_waist',     m_sash_waist),
        ('sash_tail_l',    m_sash_tail_l),
        ('sash_tail_r',    m_sash_tail_r),
        ('foot_r',         m_foot_r),
        ('leg_r_shin',     m_leg_r_shin),
        ('leg_r_thigh',    m_leg_r_thigh),
        ('peg_leg',        m_peg_leg),
        ('leg_l_thigh',    m_leg_l_thigh),
        ('pelvis',         m_pelvis),
    ]
    # Also refine sash_waist vs lower chest strictly by redness near y=432..468 and y=506..534
    torso_id = len(ordered_masks)
    for pid, (pname, pm) in enumerate(ordered_masks):
        take = solid & (owner < 0) & pm
        if pname == 'sash_waist':
            # Keep only warm-red cloth along top/bottom fringes so green chest edge isn't stolen
            band_mid = poly_mask(h, w, [(464, 468), (682, 444), (682, 504), (464, 508)])
            take = take & (band_mid | is_red)
        elif pname in ('sash_tail_l', 'sash_tail_r'):
            take = take & is_red
        elif pname == 'head_cyl':
            # Keep exact collar rim outside head bottom
            pass
        owner[take] = pid
    # Any remaining solid pixels go to torso_chest (including riveted bronze collar & right shoulder!)
    owner[solid & (owner < 0)] = torso_id

    # Extract raw non-overlapping cuts
    def raw_part(pname: str) -> np.ndarray:
        if pname == 'torso_chest':
            m = owner == torso_id
        else:
            pid = [i for i, (n, _) in enumerate(ordered_masks) if n == pname][0]
            m = owner == pid
        # Include 1px anti-aliased fringe outside solid silhouette belonging to nearest owner
        return cut_layer(src, m)

    # Also capture semi-transparent outer silhouette pixels (alpha 2..20) into nearest owner!
    aa_ring = (src[..., 3] > 2) & (~solid)
    if np.any(aa_ring):
        dil = owner.copy()
        for _ in range(3):
            ys_a, xs_a = np.where((dil < 0) & aa_ring)
            if len(xs_a) == 0:
                break
            for y, x in zip(ys_a, xs_a):
                patch = dil[max(0, y - 1):min(h, y + 2), max(0, x - 1):min(w, x + 2)]
                vals = patch[patch >= 0]
                if len(vals):
                    dil[y, x] = int(np.bincount(vals).argmax())
        owner = dil

    parts: dict[str, np.ndarray] = {n: raw_part(n) for n, _ in ordered_masks}
    parts['torso_chest'] = raw_part('torso_chest')

    # Clean out any stray 1-2px specks belonging to torso_chest far from torso bbox (e.g. near hook/cutlass)
    torso_keep = poly_mask(h, w, [
        (414, 146), (648, 152), (726, 206), (730, 356), (694, 434), (688, 560), (470, 568), (416, 360),
    ])
    stray_torso = (owner == torso_id) & (~torso_keep)
    if np.any(stray_torso):
        ys_s, xs_s = np.where(stray_torso)
        for y, x in zip(ys_s, xs_s):
            patch = owner[max(0, y - 6):min(h, y + 7), max(0, x - 6):min(w, x + 7)]
            vals = patch[(patch >= 0) & (patch != torso_id)]
            if len(vals):
                owner[y, x] = int(np.bincount(vals).argmax())
        parts = {n: raw_part(n) for n, _ in ordered_masks}
        parts['torso_chest'] = raw_part('torso_chest')

    # ── Split collar_front lip from torso_chest so head_cyl rotates cleanly inside collar! ──
    collar_cut = m_collar_front & (owner == torso_id) & poly_mask(h, w, [
        (430, 198), (470, 204), (504, 214), (542, 202), (566, 174), (620, 174), (620, 274), (430, 274),
    ])
    parts['collar_front'] = cut_layer(src, collar_cut)
    # Keep torso_chest intact behind collar_front + dark inner neck bowl
    dark_bowl = np.zeros_like(src, dtype=np.float32)
    paint_ellipse(dark_bowl, 508, 190, 56, 36, (44, 48, 46, 255))
    paint_ellipse(dark_bowl, 504, 182, 46, 26, (30, 34, 34, 255))
    parts['torso_chest'] = under(parts['torso_chest'], dark_bowl)

    # ── Extract eye_dot & paint dark-slate recessed eye socket onto head_cyl ──
    parts['eye_dot'] = cut_layer(parts['head_cyl'], m_eye)
    # Paint dark recessed optic socket onto head_cyl behind eye_dot so die() turns eye convincingly dark!
    head_rgb = parts['head_cyl'].copy()
    paint_ellipse(head_rgb, 475.2, 138.7, 11.8, 14.2, (34, 38, 40, 255))
    paint_ellipse(head_rgb, 474.0, 137.0, 7.5, 9.5, (52, 58, 60, 220))
    paint_ellipse(head_rgb, 472.0, 133.5, 2.8, 3.4, (84, 92, 94, 180))
    # Restore outer brass bezel outside m_eye
    keep_bezel = (parts['head_cyl'][..., 3] > 2) & (~m_eye)
    head_rgb[keep_bezel] = parts['head_cyl'][keep_bezel]
    parts['head_cyl'] = head_rgb

    # Extend head_cyl crown UP under hat_tricorne (so hat bounce/lift never exposes a gap!)
    head_ext = np.zeros_like(src, dtype=np.float32)
    paint_poly(head_ext, [(450, 114), (456, 86), (528, 82), (534, 112)], (74, 84, 86, 255))
    paint_poly(head_ext, [(492, 84), (528, 82), (534, 112), (496, 114)], (58, 68, 70, 255))
    paint_ellipse(head_ext, 492, 85, 36, 10, (92, 104, 106, 255))
    # Extend head_cyl neck stem DOWN into dark collar cavity
    paint_poly(head_ext, [(468, 194), (536, 188), (542, 232), (478, 234)], (44, 52, 52, 255))
    parts['head_cyl'] = under(parts['head_cyl'], head_ext)

    # ── Complete circular-oval trolley_wheel behind front vertical brass yoke strap & hook stem! ──
    tw = parts['trolley_wheel'].copy()
    hole_tw = m_wheel_ell & (m_yoke | m_hook_tip | (tw[..., 3] < 160))
    valid_tw = m_wheel_ell & (tw[..., 3] > 200)
    inp_tw = inpaint_region(src[..., :3], hole_tw, valid_tw, radius=10)
    tw_fill = np.zeros_like(src, dtype=np.float32)
    # Build smooth turned brass disc underneath original rim pixels so 360° spin has ZERO notch!
    paint_ellipse(tw_fill, 645.5, 82.0, 29.5, 37.5, (148, 114, 56, 255))
    paint_ellipse(tw_fill, 645.5, 82.0, 26.5, 34.0, (172, 134, 68, 255))
    paint_ellipse(tw_fill, 645.5, 82.0, 21.0, 26.5, (124, 94, 46, 255))
    paint_ellipse(tw_fill, 645.5, 82.0, 18.0, 22.8, (156, 120, 62, 255))
    tw_fill[hole_tw, :3] = tw_fill[hole_tw, :3] * 0.65 + inp_tw[hole_tw] * 0.35
    tw = under(tw, tw_fill)
    # Paint 3 subtle matte radial spoke-notches around inner recessed disc (visible during fast spin!)
    tw_notch = np.zeros_like(src, dtype=np.float32)
    for ang_d in (25, 145, 265):
        ra = math.radians(ang_d)
        px0 = 645.5 + math.cos(ra) * 9.0
        py0 = 82.0 + math.sin(ra) * 11.5
        px1 = 645.5 + math.cos(ra) * 20.5
        py1 = 82.0 + math.sin(ra) * 26.0
        nx, ny = -math.sin(ra) * 2.2, math.cos(ra) * 2.6
        paint_poly(tw_notch, [
            (px0 - nx, py0 - ny), (px1 - nx, py1 - ny), (px1 + nx, py1 + ny), (px0 + nx, py0 + ny)
        ], (108, 80, 38, 120))
    tw_notch[..., 3] *= (tw[..., 3] > 200).astype(np.float32)
    parts['trolley_wheel'] = over(tw, tw_notch)

    # Clean trolley_rod backing behind pulley wheel & extend down behind collar
    tr_ext = np.zeros_like(src, dtype=np.float32)
    paint_poly(tr_ext, [(584, 160), (602, 168), (582, 224), (562, 214)], (104, 78, 42, 255))
    paint_poly(tr_ext, [(622, 46), (642, 46), (618, 116), (604, 110)], (118, 90, 48, 255))
    parts['trolley_rod'] = under(parts['trolley_rod'], tr_ext)

    # Extend trolley_hook_tip top stem slightly up behind pulley wheel rim (pivot 667, 108)
    th_ext = np.zeros_like(src, dtype=np.float32)
    paint_poly(th_ext, [(664, 98), (671, 98), (671, 122), (664, 122)], (98, 90, 80, 255))
    parts['trolley_hook_tip'] = under(parts['trolley_hook_tip'], th_ext)

    # ── Inpaint torso_chest behind sash_waist & lower belt band so deep twists reveal verdigris armor! ──
    tc = parts['torso_chest'].copy()
    torso_hull = poly_mask(h, w, [
        (434, 344), (682, 344), (678, 536), (648, 558), (574, 566), (500, 552), (474, 524), (452, 444),
    ])
    hole_sash = torso_hull & (tc[..., 3] < 180)
    valid_tc = (tc[..., 3] > 200) & poly_mask(h, w, [(430, 350), (686, 350), (686, 566), (446, 566)])
    inp_tc = inpaint_region(tc[..., :3], hole_sash, valid_tc, radius=16)
    tc_fill = np.zeros_like(src, dtype=np.float32)
    tc_fill[hole_sash, :3] = inp_tc[hole_sash]
    tc_fill[hole_sash, 3] = 255.0
    # Subtle matte vertical center crease shadow matching breastplate facet at x=578
    paint_poly(tc_fill, [(578, 434), (680, 434), (676, 536), (578, 540)], (64, 92, 78, 58))
    tc_fill[..., 3] *= torso_hull.astype(np.float32)
    # Paint clean ochre shoulder-backing strip strictly BEHIND pauldron_r so 2.5D torso twist parallax never opens a seam!
    pr_back = np.zeros_like(src, dtype=np.float32)
    paint_poly(pr_back, [(406, 224), (436, 220), (442, 358), (414, 344)], (134, 108, 62, 255))
    paint_poly(pr_back, [(416, 224), (436, 220), (442, 358), (422, 352)], (152, 126, 74, 255))
    # Strictly mask inside pauldron_r silhouette so rest-pose pixels outside pauldron_r remain 100% untouched!
    pr_back[..., 3] *= (parts['pauldron_r'][..., 3] > 200).astype(np.float32)
    parts['torso_chest'] = under(under(tc, tc_fill), pr_back)

    # Keep pauldron_r right edge flush along natural painted crease with soft 1px feather (zero step!)
    pr_ext = np.zeros_like(src, dtype=np.float32)
    paint_poly(pr_ext, [(420, 226), (428, 226), (436, 356), (426, 356)], (152, 126, 74, 165))
    parts['pauldron_r'] = under(parts['pauldron_r'], pr_ext)

    # ── Extend tight rounded joint balls / sockets for Cutlass arm (R) ──
    aru_ext = np.zeros_like(src, dtype=np.float32)
    # Shoulder dome tucked inside pauldron_r (pivot 408, 312)
    paint_ellipse(aru_ext, 408, 310, 26, 30, (82, 108, 92, 255), -18)
    # Rounded dark elbow ball centered tightly inside tube at (388, 424)
    paint_ellipse(aru_ext, 390, 422, 22, 18, (42, 54, 48, 255), 28)
    parts['arm_r_upper'] = under(parts['arm_r_upper'], aru_ext)

    arf_ext = np.zeros_like(src, dtype=np.float32)
    paint_ellipse(arf_ext, 390, 424, 21, 16, (54, 72, 62, 255), 28)
    paint_ellipse(arf_ext, 322, 534, 15, 14, (44, 58, 50, 255), 32)
    parts['arm_r_fore'] = under(parts['arm_r_fore'], arf_ext)

    ch_ext = np.zeros_like(src, dtype=np.float32)
    paint_ellipse(ch_ext, 314, 538, 16, 15, (62, 82, 70, 255), 28)
    parts['cutlass_hand'] = under(parts['cutlass_hand'], ch_ext)

    # ── Extend tight joint balls / sockets for Boarding Hook arm (L) ──
    alu_ext = np.zeros_like(src, dtype=np.float32)
    paint_ellipse(alu_ext, 706, 282, 34, 38, (58, 76, 62, 255), -22)
    paint_ellipse(alu_ext, 792, 368, 20, 18, (32, 42, 34, 255))
    parts['arm_l_upper'] = under(parts['arm_l_upper'], alu_ext)

    alf_ext = np.zeros_like(src, dtype=np.float32)
    paint_ellipse(alf_ext, 792, 368, 18, 16, (44, 58, 46, 255))
    paint_ellipse(alf_ext, 844, 480, 15, 12, (38, 48, 40, 255), -18)
    parts['arm_l_fore'] = under(parts['arm_l_fore'], alf_ext)

    hk_ext = np.zeros_like(src, dtype=np.float32)
    paint_ellipse(hk_ext, 844, 482, 16, 10, (98, 102, 102, 255), -14)
    parts['boarding_hook'] = under(parts['boarding_hook'], hk_ext)

    # ── Extend dual tattered sash tails under waist knot & slightly behind center fold ──
    stl_ext = np.zeros_like(src, dtype=np.float32)
    paint_poly(stl_ext, [(598, 492), (632, 492), (634, 534), (600, 534)], (126, 66, 62, 255))
    paint_poly(stl_ext, [(622, 520), (634, 520), (642, 666), (626, 666)], (104, 54, 50, 255))
    parts['sash_tail_l'] = under(parts['sash_tail_l'], stl_ext)

    str_ext = np.zeros_like(src, dtype=np.float32)
    paint_poly(str_ext, [(622, 492), (656, 492), (658, 534), (622, 534)], (114, 58, 54, 255))
    paint_poly(str_ext, [(620, 520), (634, 520), (644, 676), (632, 682)], (96, 48, 46, 255))
    parts['sash_tail_r'] = under(parts['sash_tail_r'], str_ext)

    sw_ext = np.zeros_like(src, dtype=np.float32)
    paint_poly(sw_ext, [(598, 514), (648, 508), (648, 528), (600, 530)], (118, 60, 56, 255))
    parts['sash_waist'] = under(parts['sash_waist'], sw_ext)

    # ── Tight curved pelvis & legs cleanly behind sash tails, knees & ankle ──
    pel_ext = np.zeros_like(src, dtype=np.float32)
    paint_poly(pel_ext, [(514, 534), (650, 534), (644, 578), (618, 616), (566, 614), (522, 574)], (46, 60, 48, 255))
    parts['pelvis'] = under(parts['pelvis'], pel_ext)

    llt_ext = np.zeros_like(src, dtype=np.float32)
    paint_poly(llt_ext, [(644, 538), (684, 526), (702, 550), (676, 612), (646, 582)], (70, 94, 78, 255))
    paint_ellipse(llt_ext, 734, 646, 26, 15, (62, 82, 68, 255), -26)
    parts['leg_l_thigh'] = under(parts['leg_l_thigh'], llt_ext)

    peg_ext = np.zeros_like(src, dtype=np.float32)
    paint_ellipse(peg_ext, 734, 650, 28, 13, (108, 82, 48, 255), -24)
    parts['peg_leg'] = under(parts['peg_leg'], peg_ext)

    lrt_ext = np.zeros_like(src, dtype=np.float32)
    paint_ellipse(lrt_ext, 510, 554, 28, 26, (68, 92, 76, 255))
    paint_ellipse(lrt_ext, 464, 672, 20, 19, (36, 44, 40, 255))
    parts['leg_r_thigh'] = under(parts['leg_r_thigh'], lrt_ext)

    lrs_ext = np.zeros_like(src, dtype=np.float32)
    paint_ellipse(lrs_ext, 462, 678, 18, 16, (60, 80, 68, 255))
    paint_ellipse(lrs_ext, 458, 816, 10, 10, (46, 60, 52, 255))
    parts['leg_r_shin'] = under(parts['leg_r_shin'], lrs_ext)

    fr_ext = np.zeros_like(src, dtype=np.float32)
    paint_ellipse(fr_ext, 458, 815, 11, 8, (70, 88, 76, 255))
    parts['foot_r'] = under(parts['foot_r'], fr_ext)

    # Save all character parts
    for pname, arr in parts.items():
        save_part(meta, pname, arr, pad=3)

    # Create & save lineless Mega Crit VFX parts
    make_vfx(meta, h, w)

    (OUT_PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')

    # ── Render parts gallery + exact rest-pose reconstruction check sheet! ──
    draw_order = [
        'trolley_rod', 'trolley_wheel', 'trolley_yoke', 'trolley_hook_tip',
        'arm_l_upper', 'arm_l_fore', 'boarding_hook',
        'pelvis', 'leg_l_thigh', 'peg_leg',
        'leg_r_thigh', 'foot_r', 'leg_r_shin',
        'torso_chest', 'head_cyl', 'eye_dot', 'collar_front', 'hat_tricorne',
        'sash_tail_r', 'sash_tail_l', 'sash_waist',
        'arm_r_upper', 'arm_r_fore', 'cutlass_hand', 'pauldron_r',
    ]
    comp = np.zeros((h, w, 4), dtype=np.float32)
    for pname in draw_order:
        comp = over(comp, parts[pname])

    def on_dark(a):
        al = a[..., 3:4] / 255.0
        return a[..., :3] * al + np.array([34.0, 30.0, 38.0]) * (1.0 - al)

    diff = np.abs(on_dark(comp) - on_dark(src))
    mae_all = float(diff.mean())
    mae_op = float(diff[src[..., 3] > 128].mean())
    print(f'Cutlass extracted {len(meta)} parts | rest recon MAE_all={mae_all:.3f}, MAE_opaque={mae_op:.3f}')

    # Build visual gallery (parts tiles + raw / recon / diffx5)
    names_show = list(meta.keys())
    cols = 7
    rows = math.ceil(len(names_show) / cols)
    tw, th = 190, 175
    gal_w = cols * tw
    gal_h = rows * th + 320
    gal = Image.new('RGB', (gal_w, gal_h), (24, 24, 30))
    gd = ImageDraw.Draw(gal)
    for i, pname in enumerate(names_show):
        im = Image.open(OUT_PARTS / f'{pname}.png').convert('RGBA')
        sc = min((tw - 16) / max(1, im.width), (th - 30) / max(1, im.height))
        rs = im.resize((max(1, int(im.width * sc)), max(1, int(im.height * sc))), Image.Resampling.LANCZOS)
        r_i, c_i = divmod(i, cols)
        x0, y0 = c_i * tw, r_i * th
        gd.rectangle([x0 + 1, y0 + 1, x0 + tw - 2, y0 + th - 2], fill=(42, 38, 48), outline=(76, 78, 92))
        px = x0 + (tw - rs.width) // 2
        py = y0 + 20 + (th - 24 - rs.height) // 2
        gal.paste(rs, (px, py), rs)
        gd.text((x0 + 6, y0 + 4), f'{pname} ({im.width}x{im.height})', fill=(246, 236, 212))

    # Bottom strip: RAW vs RECON vs DIFF x 6
    by = rows * th + 10
    for si, (lbl, img_np) in enumerate([
        ('CLEANED RAW', on_dark(src)),
        (f'REST RECON (MAE={mae_all:.2f})', on_dark(comp)),
        ('ABS DIFF x6', np.clip(diff * 6.0, 0, 255)),
    ]):
        t_im = Image.fromarray(np.clip(img_np, 0, 255).astype(np.uint8)).resize((310, 290), Image.Resampling.LANCZOS)
        sx0 = 40 + si * 420
        gal.paste(t_im, (sx0, by + 18))
        gd.text((sx0, by), lbl, fill=(252, 238, 198))
    gal.save(OUT_DIR / 'parts_gallery.jpg', quality=92)


if __name__ == '__main__':
    main()
