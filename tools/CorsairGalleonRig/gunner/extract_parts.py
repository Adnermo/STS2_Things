"""Extract & inpaint clean articulated parts + lineless Mega Crit matte-gouache VFX
for corsair_gunner_bot (火铳炮手机, source 769x822, facing LEFT).

Guarantees:
- Exact pixel partition of original silhouette so rest-pose MAE is near-zero
- Clean matte-gouache backing painted inside hidden seams:
  - dark curved recessed blunderbuss socket interior + verdigris rim behind barrel
  - verdigris dome armor behind optic telescope & bandana lower rim
  - complete dark curved turret under-bowl behind tripod wedge feet
  - circular-oval pulley wheel inpainted behind front vertical brass yoke strap
  - extended dual ochre/burgundy bandana tails anchored behind waist knot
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
SRC = ROOT / 'source_assets/monsters/corsair_galleon/corsair_gunner_rgba.png'
OUT_PARTS = HERE / 'parts'
OUT_DIR = HERE / 'out'
OUT_PARTS.mkdir(parents=True, exist_ok=True)
OUT_DIR.mkdir(parents=True, exist_ok=True)


def poly_mask(h: int, w: int, pts: list[tuple[float, float]]) -> np.ndarray:
    m = np.zeros((h, w), dtype=np.uint8)
    cv2.fillPoly(m, [np.array(pts, dtype=np.int32)], 255)
    return m > 0


def over(dst: np.ndarray, src_rgba: np.ndarray) -> np.ndarray:
    sa = src_rgba[..., 3:4] / 255.0
    da = dst[..., 3:4] / 255.0
    oa = sa + da * (1.0 - sa)
    out = np.zeros_like(dst, dtype=np.float32)
    out[..., :3] = (src_rgba[..., :3] * sa + dst[..., :3] * da * (1.0 - sa)) / np.maximum(oa, 1e-6)
    out[..., 3:4] = oa * 255.0
    return out


def under(fg: np.ndarray, bg_rgba: np.ndarray) -> np.ndarray:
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


def cut_layer(src: np.ndarray, mask: np.ndarray) -> np.ndarray:
    out = np.zeros_like(src, dtype=np.float32)
    out[..., :3] = src[..., :3]
    out[..., 3] = src[..., 3] * mask.astype(np.float32)
    return out


def inpaint_region(src_rgb: np.ndarray, mask_hole: np.ndarray, valid_mask: np.ndarray, radius: int = 8) -> np.ndarray:
    work = src_rgb.copy().astype(np.uint8)
    inv_valid = (~valid_mask) & (~mask_hole)
    dil_hole = cv2.dilate(mask_hole.astype(np.uint8), np.ones((radius * 2 + 5, radius * 2 + 5), np.uint8)) > 0
    need = inv_valid & dil_hole
    if np.any(need) and np.any(valid_mask):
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
    return cv2.inpaint(work, mask_hole.astype(np.uint8) * 255, radius, cv2.INPAINT_TELEA).astype(np.float32)


def make_vfx(meta: dict, h: int, w: int) -> None:
    """Create crisp lineless Mega Crit matte-gouache VFX for Gunner Bot (zero outlines, zero neon)."""
    # 1. ground_shadow: elliptical warm-dark tripod footprint
    sh = np.zeros((h, w, 4), dtype=np.float32)
    paint_ellipse(sh, 398, 788, 286, 36, (15, 11, 16, 138))
    paint_ellipse(sh, 162, 776, 52, 12, (12, 9, 13, 125))
    paint_ellipse(sh, 396, 808, 60, 13, (12, 9, 13, 140))
    paint_ellipse(sh, 638, 776, 52, 12, (12, 9, 13, 125))
    sh_im = Image.fromarray(np.clip(sh, 0, 255).astype(np.uint8), 'RGBA').filter(ImageFilter.GaussianBlur(radius=9))
    save_part(meta, 'ground_shadow', np.array(sh_im, dtype=np.float32), pad=2)

    # 2. optic_glow: soft warm-yellow/amber glint overlay centered on optic_lens (201, 296)
    og = np.zeros((h, w, 4), dtype=np.float32)
    paint_ellipse(og, 201, 296, 28, 36, (255, 226, 132, 118))
    paint_ellipse(og, 201, 296, 17, 24, (255, 244, 178, 195))
    paint_ellipse(og, 201, 296, 9, 15, (255, 255, 228, 242))
    og_im = Image.fromarray(np.clip(og, 0, 255).astype(np.uint8), 'RGBA').filter(ImageFilter.GaussianBlur(radius=5))
    save_part(meta, 'optic_glow', np.array(og_im, dtype=np.float32), pad=2)

    # 3. muzzle_flash: wide angular 3-tone yellow-orange-cream blunderbuss starburst cone pointing LEFT!
    # Right apex anchored at cannon mouth (~x=44, y=404 -> meta x=-280, y=214, w=340, h=380)
    mf = Image.new('RGBA', (340, 380), (0, 0, 0, 0))
    mfd = ImageDraw.Draw(mf, 'RGBA')
    outer = [
        (332, 186), (266, 122), (168, 28), (192, 98), (74, 62), (124, 132),
        (10, 176), (112, 204), (36, 266), (154, 244), (116, 338), (222, 268),
        (268, 304), (274, 246), (332, 206),
    ]
    mid = [
        (328, 190), (268, 138), (194, 72), (206, 126), (114, 102), (148, 156),
        (60, 184), (144, 206), (86, 248), (182, 232), (154, 294), (242, 244),
        (328, 202),
    ]
    core = [
        (324, 192), (266, 158), (218, 124), (222, 158), (156, 148), (174, 180),
        (124, 194), (176, 208), (146, 236), (218, 224), (258, 236), (324, 200),
    ]
    mfd.polygon(outer, fill=(224, 114, 44, 236))
    mfd.polygon(mid, fill=(248, 192, 74, 248))
    mfd.polygon(core, fill=(255, 248, 212, 255))
    Image.fromarray(np.array(mf, dtype=np.uint8), 'RGBA').save(OUT_PARTS / 'muzzle_flash.png', optimize=True)
    meta['muzzle_flash'] = {'x': -282, 'y': 210, 'w': 340, 'h': 380}

    # 4. muzzle_ring: flat angled cream-ochre elliptical shockwave ring shooting left
    mr = Image.new('RGBA', (110, 260), (0, 0, 0, 0))
    mrd = ImageDraw.Draw(mr, 'RGBA')
    mrd.ellipse([10, 10, 100, 250], fill=(248, 236, 198, 215))
    mrd.ellipse([26, 24, 92, 236], fill=(0, 0, 0, 0))
    # Inner sharper crescent highlight on left leading rim
    mr_arr = np.array(mr, dtype=np.float32)
    yy_r, xx_r = np.mgrid[0:260, 0:110]
    inner_hole = (((xx_r - 59.0) / 31.0) ** 2 + ((yy_r - 130.0) / 104.0) ** 2) <= 1.0
    mr_arr[inner_hole, 3] = 0.0
    lead = (mr_arr[..., 3] > 20) & (xx_r < 42)
    mr_arr[lead, :3] = [255, 250, 232]
    Image.fromarray(mr_arr.astype(np.uint8), 'RGBA').save(OUT_PARTS / 'muzzle_ring.png', optimize=True)
    meta['muzzle_ring'] = {'x': -64, 'y': 274, 'w': 110, 'h': 260}

    # 5. pellet_streaks: 3 crisp diagonal flat-gouache spark/pellet trails fanning left
    ps = Image.new('RGBA', (340, 290), (0, 0, 0, 0))
    psd = ImageDraw.Draw(ps, 'RGBA')
    streaks = [
        ([(312, 126), (52, 28), (44, 38), (306, 134)], (250, 216, 118, 245)),
        ([(324, 148), (18, 144), (20, 156), (322, 156)], (255, 244, 198, 252)),
        ([(310, 170), (58, 252), (66, 262), (306, 178)], (242, 168, 76, 240)),
    ]
    for poly, col in streaks:
        psd.polygon(poly, fill=col)
        # Bright tapered nose pellet diamond
        nx, ny = poly[1]
        psd.polygon([(nx - 14, ny + 4), (nx + 4, ny - 4), (nx + 12, ny + 5), (nx + 2, ny + 12)],
                    fill=(255, 252, 232, 255))
    # Tiny extra buckshot flecks
    for fx, fy in ((144, 90), (118, 206), (192, 66), (180, 224)):
        psd.polygon([(fx - 12, fy), (fx + 4, fy - 4), (fx + 8, fy + 2), (fx - 6, fy + 6)],
                    fill=(248, 214, 126, 220))
    Image.fromarray(np.array(ps, dtype=np.uint8), 'RGBA').save(OUT_PARTS / 'pellet_streaks.png', optimize=True)
    meta['pellet_streaks'] = {'x': -296, 'y': 256, 'w': 340, 'h': 290}

    # 6. muzzle_smoke_a & muzzle_smoke_b: flat dusty grey-cream layered angular blunderbuss puffs
    for sname, px, py, size, flip in [
        ('muzzle_smoke_a', -160, 270, (220, 200), False),
        ('muzzle_smoke_b', -120, 240, (190, 175), True),
    ]:
        sw, sh_s = size
        sm = Image.new('RGBA', size, (0, 0, 0, 0))
        smd = ImageDraw.Draw(sm, 'RGBA')
        p_outer = [
            (0.14, 0.72), (0.04, 0.48), (0.18, 0.22), (0.44, 0.10), (0.72, 0.14),
            (0.92, 0.34), (0.94, 0.62), (0.78, 0.86), (0.46, 0.92), (0.24, 0.86),
        ]
        p_mid = [
            (0.18, 0.62), (0.12, 0.42), (0.26, 0.22), (0.50, 0.14), (0.74, 0.22),
            (0.84, 0.44), (0.76, 0.66), (0.48, 0.72),
        ]
        p_hi = [
            (0.24, 0.44), (0.34, 0.24), (0.56, 0.18), (0.72, 0.28), (0.64, 0.44), (0.42, 0.48),
        ]
        def _pts(arr_p):
            return [((1.0 - x if flip else x) * sw, y * sh_s) for x, y in arr_p]
        smd.polygon(_pts(p_outer), fill=(138, 134, 126, 215))
        smd.polygon(_pts(p_mid), fill=(184, 178, 166, 228))
        smd.polygon(_pts(p_hi), fill=(224, 218, 202, 236))
        Image.fromarray(np.array(sm, dtype=np.uint8), 'RGBA').save(OUT_PARTS / f'{sname}.png', optimize=True)
        meta[sname] = {'x': px, 'y': py, 'w': sw, 'h': sh_s}

    # 7. reload_puff: crisp small flat warm-cream steam hiss puff for cast/power_up
    rp = Image.new('RGBA', (140, 124), (0, 0, 0, 0))
    rpd = ImageDraw.Draw(rp, 'RGBA')
    rpd.polygon([(28, 108), (14, 72), (34, 34), (70, 12), (108, 24), (126, 58), (108, 94), (68, 114)],
                fill=(186, 178, 162, 210))
    rpd.polygon([(36, 78), (30, 50), (54, 24), (86, 24), (106, 48), (88, 72), (58, 84)],
                fill=(232, 224, 204, 235))
    rpd.polygon([(112, 16), (132, 8), (136, 26), (118, 30)], fill=(242, 236, 216, 205))
    Image.fromarray(np.array(rp, dtype=np.uint8), 'RGBA').save(OUT_PARTS / 'reload_puff.png', optimize=True)
    meta['reload_puff'] = {'x': 368, 'y': 102, 'w': 140, 'h': 124}

    # 8. slide_spark_a & slide_spark_b: crisp golden friction spark slivers at pulley wheel (438, 84)
    for idx, (sname, rays) in enumerate([
        ('slide_spark_a', [
            [(18, 56), (74, 16), (82, 24), (26, 62)],
            [(22, 62), (106, 40), (110, 50), (28, 68)],
            [(20, 68), (88, 76), (84, 84), (22, 74)],
            [(14, 50), (46, 10), (54, 16), (22, 54)],
        ]),
        ('slide_spark_b', [
            [(18, 60), (92, 12), (100, 20), (24, 66)],
            [(24, 66), (114, 58), (110, 68), (28, 72)],
            [(14, 54), (60, 26), (66, 34), (20, 58)],
            [(26, 72), (76, 94), (70, 100), (22, 76)],
        ]),
    ]):
        sp = Image.new('RGBA', (124, 110), (0, 0, 0, 0))
        spd = ImageDraw.Draw(sp, 'RGBA')
        for ri, poly in enumerate(rays):
            col = (242, 178, 68, 236) if ri % 2 == 0 else (252, 218, 116, 246)
            spd.polygon(poly, fill=col)
            inner = [poly[0], ((poly[0][0] + poly[1][0]) * 0.5, (poly[0][1] + poly[1][1]) * 0.5),
                     ((poly[0][0] * 2 + poly[1][0]) / 3 + 3, (poly[0][1] * 2 + poly[1][1]) / 3 + 3), poly[3]]
            spd.polygon(inner, fill=(255, 248, 214, 250))
        spd.polygon([(96, 24 + idx * 14), (108, 20 + idx * 14), (102, 32 + idx * 14), (92, 30 + idx * 14)],
                    fill=(255, 236, 152, 232))
        Image.fromarray(np.array(sp, dtype=np.uint8), 'RGBA').save(OUT_PARTS / f'{sname}.png', optimize=True)
        meta[sname] = {'x': 424, 'y': 26, 'w': 124, 'h': 110}

    # 9. die_dust: flat dusty deck landing/collapse puff
    dp = Image.new('RGBA', (240, 112), (0, 0, 0, 0))
    dpd = ImageDraw.Draw(dp, 'RGBA')
    dpd.polygon([(14, 88), (6, 62), (40, 38), (88, 22), (146, 18), (196, 36), (232, 62), (226, 88), (172, 100), (68, 100)],
                fill=(140, 126, 116, 208))
    dpd.polygon([(26, 64), (58, 38), (106, 26), (156, 28), (192, 46), (156, 60), (96, 62), (48, 70)],
                fill=(182, 170, 156, 224))
    Image.fromarray(np.array(dp, dtype=np.uint8), 'RGBA').save(OUT_PARTS / 'die_dust.png', optimize=True)
    meta['die_dust'] = {'x': 276, 'y': 714, 'w': 240, 'h': 112}


def main() -> None:
    src = np.array(Image.open(SRC).convert('RGBA')).astype(np.float32)
    h, w = src.shape[:2]
    solid = src[..., 3] > 20
    yy, xx = np.mgrid[0:h, 0:w]
    meta: dict[str, dict] = {}

    # ── Priority-ordered non-overlapping silhouette partition ──
    m_hook_tip = poly_mask(h, w, [
        (406, 4), (470, 4), (470, 68), (448, 68), (446, 72), (424, 72), (420, 68), (406, 68),
    ])
    m_yoke = poly_mask(h, w, [
        (427, 68), (452, 68), (452, 120), (446, 134), (438, 136), (431, 132), (428, 120),
    ])
    m_wheel_ell = (((xx - 438.0) / 36.5) ** 2 + ((yy - 118.5) / 39.5) ** 2) <= 1.0
    m_wheel = m_wheel_ell & (~m_yoke) & (~m_hook_tip)
    m_trolley_mount = poly_mask(h, w, [
        (386, 68), (482, 68), (482, 182), (464, 178), (454, 174), (408, 170), (386, 174),
    ]) & (~m_wheel) & (~m_yoke) & (~m_hook_tip)

    # Dual ochre/burgundy striped bandana tails extending rightward from knot (x >= 624)
    m_btail_top = poly_mask(h, w, [
        (618, 294), (656, 240), (762, 238), (762, 314), (628, 316),
    ])
    m_btail_bot = poly_mask(h, w, [
        (618, 314), (766, 314), (766, 396), (656, 396), (618, 336),
    ])
    # Headscarf wrap + pinched knot on dome crown
    m_bandana_wrap = poly_mask(h, w, [
        (238, 244), (274, 206), (344, 172), (414, 166), (486, 178), (546, 210),
        (596, 272), (612, 286), (626, 288), (628, 326), (618, 346), (602, 340),
        (542, 316), (454, 290), (350, 270), (242, 266),
    ])

    # Offset bronze optic telescope + pale-yellow oval lens
    m_optic = poly_mask(h, w, [
        (178, 266), (274, 268), (288, 278), (288, 306), (278, 320), (222, 326), (180, 324),
    ])
    m_optic_lens = (((xx - 200.8) / 10.2) ** 2 + ((yy - 296.2) / 17.8) ** 2) <= 1.0

    # Flared ochre-brass blunderbuss cannon barrel (stops cleanly inside the dark recessed socket!)
    m_barrel_poly = poly_mask(h, w, [
        (4, 286), (112, 292), (176, 334), (258, 344), (280, 360), (286, 396),
        (280, 444), (260, 464), (178, 474), (110, 514), (4, 520),
    ])
    # Exclude the dark brown recessed socket lip pixels at x > 220 so socket belongs to dome_body!
    lum = src[..., :3].mean(axis=2)
    is_dark_socket = (xx > 218) & (lum < 56.0)
    m_barrel = m_barrel_poly & (~is_dark_socket)

    # Three dark-slate wedge tripod feet
    m_foot_front = poly_mask(h, w, [
        (128, 784), (194, 628), (224, 626), (284, 680), (272, 704), (190, 782),
    ])
    m_foot_mid = poly_mask(h, w, [
        (366, 654), (434, 654), (446, 692), (424, 818), (370, 818), (352, 692),
    ])
    m_foot_back = poly_mask(h, w, [
        (514, 678), (574, 624), (606, 628), (672, 784), (608, 784), (522, 706),
    ])

    ordered_masks = [
        ('trolley_hook_tip',   m_hook_tip),
        ('trolley_yoke',       m_yoke),
        ('trolley_wheel',      m_wheel),
        ('trolley_mount',      m_trolley_mount),
        ('bandana_tail_top',   m_btail_top),
        ('bandana_tail_bot',   m_btail_bot),
        ('bandana_wrap',       m_bandana_wrap),
        ('optic_rim',          m_optic),
        ('blunderbuss_barrel', m_barrel),
        ('foot_mid',           m_foot_mid),
        ('foot_front',         m_foot_front),
        ('foot_back',          m_foot_back),
    ]
    owner = np.full((h, w), -1, dtype=np.int32)
    dome_id = len(ordered_masks)

    # Warm bandana filter along lower seam y=250..346 so green dome edge isn't stolen
    is_warm_cloth = (src[..., 0] > src[..., 1] + 8) | ((src[..., 0] > 140) & (src[..., 1] > 118) & (src[..., 2] < 102))
    # Bronze optic rim filter around right end x=220..292 so green dome isn't clipped
    is_bronze = (src[..., 0] > src[..., 2] + 10) & ((src[..., 0] >= src[..., 1] - 4) | (lum < 75))
    # Dark slate tripod front/back corner vs under-bowl
    for pid, (pname, pm) in enumerate(ordered_masks):
        take = solid & (owner < 0) & pm
        if pname == 'bandana_wrap':
            upper_safe = yy < 252
            knot_safe = (xx > 594) & (yy < 342)
            take = take & (upper_safe | knot_safe | is_warm_cloth) & (yy < 346)
        elif pname == 'optic_rim':
            left_safe = xx < 224
            take = take & (left_safe | is_bronze)
        elif pname == 'trolley_mount':
            # Don't steal bandana crown pixels below y=168 except the two dark vertical bars
            is_dark_bar = (lum < 92) & (((xx >= 394) & (xx <= 406)) | ((xx >= 464) & (xx <= 478)))
            take = take & ((yy < 166) | is_dark_bar)
        owner[take] = pid
    owner[solid & (owner < 0)] = dome_id

    # Assign semi-transparent outer AA fringe (alpha 2..20) to nearest owner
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

    # Clean any tiny stray specks mistakenly assigned to dome_body outside dome bbox
    dome_box = poly_mask(h, w, [
        (146, 512), (170, 260), (242, 240), (636, 332), (664, 518), (642, 668), (536, 696), (256, 696), (168, 636),
    ])
    stray_dome = (owner == dome_id) & (~dome_box)
    if np.any(stray_dome):
        ys_s, xs_s = np.where(stray_dome)
        for y, x in zip(ys_s, xs_s):
            patch = owner[max(0, y - 8):min(h, y + 9), max(0, x - 8):min(w, x + 9)]
            vals = patch[(patch >= 0) & (patch != dome_id)]
            if len(vals):
                owner[y, x] = int(np.bincount(vals).argmax())

    def raw_part(pname: str) -> np.ndarray:
        if pname == 'dome_body':
            return cut_layer(src, owner == dome_id)
        pid = [i for i, (n, _) in enumerate(ordered_masks) if n == pname][0]
        return cut_layer(src, owner == pid)

    parts: dict[str, np.ndarray] = {n: raw_part(n) for n, _ in ordered_masks}
    parts['dome_body'] = raw_part('dome_body')

    # ── Split optic_lens & paint dark recessed optic cavity onto optic_rim ──
    parts['optic_lens'] = cut_layer(parts['optic_rim'], m_optic_lens)
    orim = parts['optic_rim'].copy()
    paint_ellipse(orim, 200.8, 296.2, 10.6, 18.2, (28, 30, 32, 255))
    paint_ellipse(orim, 199.5, 295.0, 6.8, 12.2, (48, 52, 54, 215))
    paint_ellipse(orim, 198.0, 289.0, 2.5, 4.2, (82, 86, 86, 175))
    keep_orim = (parts['optic_rim'][..., 3] > 2) & (~m_optic_lens)
    orim[keep_orim] = parts['optic_rim'][keep_orim]
    parts['optic_rim'] = orim

    # ── Complete circular-oval trolley_wheel behind front vertical brass yoke strap! ──
    tw = parts['trolley_wheel'].copy()
    hole_tw = m_wheel_ell & (m_yoke | (tw[..., 3] < 160))
    tw_fill = np.zeros_like(src, dtype=np.float32)
    # Seamless concentric turned-brass pulley disc so 360° spin has ZERO U-strap seam!
    paint_ellipse(tw_fill, 438.0, 118.5, 35.5, 38.5, (144, 110, 52, 255))
    paint_ellipse(tw_fill, 438.0, 118.5, 32.0, 34.8, (172, 134, 68, 255))
    paint_ellipse(tw_fill, 438.0, 118.5, 25.0, 27.2, (118, 90, 44, 255))
    paint_ellipse(tw_fill, 438.0, 118.5, 21.0, 23.0, (154, 118, 60, 255))
    tw = under(tw, tw_fill)
    # Gently smooth the inner recessed track under the yoke strap
    tw_notch = np.zeros_like(src, dtype=np.float32)
    for ang_d in (18, 138, 258):
        ra = math.radians(ang_d)
        px0 = 438.0 + math.cos(ra) * 10.0
        py0 = 118.5 + math.sin(ra) * 11.0
        px1 = 438.0 + math.cos(ra) * 24.5
        py1 = 118.5 + math.sin(ra) * 26.5
        nx, ny = -math.sin(ra) * 2.5, math.cos(ra) * 2.5
        paint_poly(tw_notch, [
            (px0 - nx, py0 - ny), (px1 - nx, py1 - ny), (px1 + nx, py1 + ny), (px0 + nx, py0 + ny),
        ], (102, 74, 34, 125))
    tw_notch[..., 3] *= (tw[..., 3] > 200).astype(np.float32)
    parts['trolley_wheel'] = over(tw, tw_notch)

    # Extend trolley_mount vertical bars downward slightly inside bandana crown
    tm_ext = np.zeros_like(src, dtype=np.float32)
    paint_poly(tm_ext, [(396, 160), (404, 160), (404, 198), (396, 198)], (72, 56, 32, 255))
    paint_poly(tm_ext, [(466, 164), (475, 164), (475, 204), (466, 204)], (72, 56, 32, 255))
    parts['trolley_mount'] = under(parts['trolley_mount'], tm_ext)

    # Extend trolley_hook_tip bottom stem slightly behind yoke top
    th_ext = np.zeros_like(src, dtype=np.float32)
    paint_poly(th_ext, [(430, 62), (446, 62), (446, 82), (430, 82)], (146, 114, 58, 255))
    parts['trolley_hook_tip'] = under(parts['trolley_hook_tip'], th_ext)

    # ── Inpaint dome_body cleanly behind barrel socket, optic telescope, bandana rim & foot_mid! ──
    db = parts['dome_body'].copy()
    db_back = np.zeros_like(src, dtype=np.float32)
    # 1) Upper verdigris dome silhouette extending up under bandana_wrap seam
    paint_poly(db_back, [
        (244, 240), (350, 224), (470, 240), (578, 286), (608, 336), (620, 412), (210, 340),
    ], (94, 130, 114, 255))
    paint_poly(db_back, [
        (210, 326), (294, 248), (336, 248), (316, 480), (178, 496),
    ], (76, 108, 94, 255))
    # 2) Dark curved recessed cannon port socket interior behind blunderbuss_barrel!
    paint_ellipse(db_back, 242, 405, 48, 70, (44, 42, 36, 255), -3)
    paint_ellipse(db_back, 236, 405, 40, 60, (24, 24, 22, 255), -3)
    # 3) Dark iron optic port recess behind optic_rim
    paint_ellipse(db_back, 266, 296, 20, 24, (36, 42, 38, 255))
    # 4) Complete dark curved turret under-bowl behind foot_mid, foot_front & foot_back!
    paint_poly(db_back, [
        (218, 616), (578, 616), (566, 666), (488, 690), (310, 690), (232, 662),
    ], (42, 48, 48, 255))
    paint_poly(db_back, [
        (340, 624), (460, 624), (460, 688), (340, 688),
    ], (38, 44, 45, 255))
    # Subtle clip so dome_back never sticks outside the left dome wall silhouette x < 176..218!
    dome_wall = poly_mask(h, w, [
        (158, 520), (186, 386), (222, 296), (252, 234), (472, 234), (586, 286),
        (618, 346), (642, 520), (620, 646), (536, 692), (264, 692), (176, 636),
    ])
    db_back[..., 3] *= dome_wall.astype(np.float32)
    parts['dome_body'] = under(db, db_back)

    # Extend blunderbuss_barrel rear collar end tucked inside the dark socket lip (zero rest overshoot!)
    bb_ext = np.zeros_like(src, dtype=np.float32)
    paint_ellipse(bb_ext, 248, 404, 24, 52, (98, 76, 40, 255))
    parts['blunderbuss_barrel'] = under(parts['blunderbuss_barrel'], bb_ext)

    # Extend bandana tails slightly left inside the pinched knot at x=604..628
    btt_ext = np.zeros_like(src, dtype=np.float32)
    paint_poly(btt_ext, [(602, 294), (636, 284), (640, 316), (602, 316)], (120, 68, 66, 255))
    parts['bandana_tail_top'] = under(parts['bandana_tail_top'], btt_ext)

    btb_ext = np.zeros_like(src, dtype=np.float32)
    paint_poly(btb_ext, [(602, 310), (638, 312), (638, 338), (602, 332)], (104, 58, 56, 255))
    parts['bandana_tail_bot'] = under(parts['bandana_tail_bot'], btb_ext)

    # Extend foot_front & foot_back upward inside dark under-bowl; keep foot_mid cap flush behind skirt bevel!
    ff_ext = np.zeros_like(src, dtype=np.float32)
    paint_poly(ff_ext, [(200, 636), (222, 608), (284, 638), (274, 684), (204, 662)], (52, 62, 64, 255))
    parts['foot_front'] = under(parts['foot_front'], ff_ext)

    fm_ext = np.zeros_like(src, dtype=np.float32)
    paint_poly(fm_ext, [(366, 660), (370, 644), (430, 644), (434, 660)], (42, 48, 49, 255))
    parts['foot_mid'] = under(parts['foot_mid'], fm_ext)

    fb_ext = np.zeros_like(src, dtype=np.float32)
    paint_poly(fb_ext, [(516, 638), (576, 608), (598, 636), (592, 666), (524, 684)], (52, 62, 64, 255))
    parts['foot_back'] = under(parts['foot_back'], fb_ext)

    # Save character parts
    for pname, arr in parts.items():
        save_part(meta, pname, arr, pad=3)

    # Create & save lineless VFX parts
    make_vfx(meta, h, w)

    (OUT_PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')

    # ── Render parts gallery + exact rest-pose reconstruction check sheet! ──
    draw_order = [
        'foot_back', 'foot_front',
        'trolley_mount', 'trolley_wheel', 'trolley_yoke', 'trolley_hook_tip',
        'bandana_tail_top', 'bandana_tail_bot',
        'dome_body', 'foot_mid',
        'bandana_wrap', 'blunderbuss_barrel', 'optic_rim', 'optic_lens',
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
    print(f'Gunner extracted {len(meta)} parts | rest recon MAE_all={mae_all:.3f}, MAE_opaque={mae_op:.3f}')

    names_show = list(meta.keys())
    cols = 6
    rows = math.ceil(len(names_show) / cols)
    tw, th = 200, 175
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

    by = rows * th + 10
    for si, (lbl, img_np) in enumerate([
        ('RAW SOURCE', on_dark(src)),
        (f'REST RECON (MAE={mae_all:.2f})', on_dark(comp)),
        ('ABS DIFF x6', np.clip(diff * 6.0, 0, 255)),
    ]):
        t_im = Image.fromarray(np.clip(img_np, 0, 255).astype(np.uint8)).resize((270, 290), Image.Resampling.LANCZOS)
        sx0 = 40 + si * 380
        gal.paste(t_im, (sx0, by + 18))
        gd.text((sx0, by), lbl, fill=(252, 238, 198))
    gal.save(OUT_DIR / 'parts_gallery.jpg', quality=92)


if __name__ == '__main__':
    main()
