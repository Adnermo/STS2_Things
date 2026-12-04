"""Precision anatomical part extraction & cleanup for all 3 Overgrowth Hanging monsters:
  1. hanging_worm   (倒挂绒虫) — clean 2-segment articulated legs (no boxy root tabs!), rounded torso neck,
                                  split top/bottom crimson eye orbs, open jaw cleft + 'moss' skin
  2. hanging_cocoon (倒悬茧)   — cleanly bridged stem hook, separated elastic lower web strands (`web_strands_lower`),
                                  separated `lower_core_orb` vs `lower_side_eyes` vs `inner_eyes_upper`
  3. bloodwing_moth (血翼悬蛾) — green-fringe & stray-speck cleaned, wing-pink removed from `torso_fur`,
                                  split `tail_base` + `tail_whip` (uncoils cleanly in flight!),
                                  3 independent eye slits (`eye_slit_l`, `eye_slit_ur`, `eye_slit_low`),
                                  smooth rounded burgundy wing roots tucked cleanly behind `torso_fur`

Outputs clean cropped RGBA parts + parts/meta.json per monster and a visual audit sheet.
"""
from __future__ import annotations

import json
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC = ROOT / 'source_assets/monsters'
PARTS_ROOT = HERE / 'parts'
SCRATCH = Path(r'C:\Users\adner\.gemini\antigravity\brain\a356ca89-a6df-4f92-bcee-2406162488e6\scratch')
SCRATCH.mkdir(parents=True, exist_ok=True)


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


def defringe_white_halo(rgba: np.ndarray) -> np.ndarray:
    """Clean faint semi-transparent bright white cutout halos on outer alpha edges."""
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


def crop_and_save(part_rgba: np.ndarray, dest_dir: Path, name: str, pad: int = 4) -> dict:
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
    return {'x': x0, 'y': y0, 'w': x1 - x0, 'h': y1 - y0}


def extend_root_patch(
    part_rgba: np.ndarray,
    target_mask: np.ndarray,
    base_rgb: tuple[int, int, int] | None = None,
    blur_r: int = 7,
    rim_rgb: tuple[int, int, int] | None = None,
) -> np.ndarray:
    """Extend a limb/part smoothly into rounded `target_mask` with optional soft local-color outline."""
    out = part_rgba.copy()
    al = out[..., 3]
    known = al > 140
    col = out[..., :3].astype(np.float32)
    k_cur = known.copy()
    for _ in range(44):
        k_next = cv2.dilate(k_cur.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
        new = k_next & (~k_cur) & target_mask
        if not new.any():
            break
        s = cv2.blur(col * k_cur[..., None], (5, 5))
        c = cv2.blur(k_cur.astype(np.float32), (5, 5))
        col[new] = s[new] / np.maximum(c[new, None], 1e-6)
        k_cur = k_cur | new

    fill = target_mask & (al < 240)
    if base_rgb is not None:
        col[fill] = col[fill] * 0.68 + np.array(base_rgb, dtype=np.float32) * 0.32
    if rim_rgb is not None:
        er = cv2.erode(target_mask.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
        rim = fill & (~er)
        col[rim] = col[rim] * 0.45 + np.array(rim_rgb, dtype=np.float32) * 0.55
    tm_f = cv2.GaussianBlur(target_mask.astype(np.float32), (blur_r | 1, blur_r | 1), 0)
    new_a = np.maximum(al.astype(np.float32), tm_f * 255.0)
    out[..., :3] = np.where(fill[..., None], np.clip(col, 0, 255).astype(np.uint8), out[..., :3])
    out[..., 3] = np.clip(new_a, 0, 255).astype(np.uint8)
    return out


def paint_limb_capsule(
    part_rgba: np.ndarray,
    pts: list[tuple[int, int]],
    radius: int,
    fill_rgb: tuple[int, int, int],
    rim_rgb: tuple[int, int, int],
) -> np.ndarray:
    """Paint a clean rounded anatomical chitin limb segment behind existing pixels (zero hard rectangles!)."""
    H, W = part_rgba.shape[:2]
    ov = np.zeros((H, W, 4), dtype=np.uint8)
    arr = np.array(pts, dtype=np.int32)
    cv2.polylines(ov, [arr], False, (*rim_rgb, 255), radius * 2 + 4, cv2.LINE_AA)
    cv2.polylines(ov, [arr], False, (*fill_rgb, 255), max(4, radius * 2 - 2), cv2.LINE_AA)
    ov[..., :3] = cv2.GaussianBlur(ov[..., :3], (3, 3), 0)
    # Composite strictly behind existing crisp painted pixels
    a_src = part_rgba[..., 3:4].astype(np.float32) / 255.0
    a_ov = ov[..., 3:4].astype(np.float32) / 255.0
    out_a = a_src + a_ov * (1.0 - a_src)
    out_rgb = (part_rgba[..., :3].astype(np.float32) * a_src + ov[..., :3].astype(np.float32) * a_ov * (1.0 - a_src)) / np.maximum(out_a, 1e-6)
    res = part_rgba.copy()
    res[..., :3] = np.clip(out_rgb, 0, 255).astype(np.uint8)
    res[..., 3] = np.clip(out_a[..., 0] * 255.0, 0, 255).astype(np.uint8)
    return res


def make_eye_glow(eye_rgba: np.ndarray, tint: tuple[float, float, float] = (1.0, 0.24, 0.18)) -> np.ndarray:
    """Generate a soft additive crimson glow layer matching extracted red eye orbs."""
    H, W = eye_rgba.shape[:2]
    al = eye_rgba[..., 3].astype(np.float32) / 255.0
    r = eye_rgba[..., 0].astype(np.float32) / 255.0
    energy = al * np.clip((r - 0.15) / 0.65, 0.0, 1.0)
    g1 = cv2.GaussianBlur(energy, (0, 0), 6.0)
    g2 = cv2.GaussianBlur(energy, (0, 0), 18.0)
    glow = np.clip(g1 * 0.75 + g2 * 0.65, 0.0, 1.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = np.clip(tint[0] * 255.0, 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(tint[1] * 255.0, 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(tint[2] * 255.0, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(glow * 255.0, 0, 255).astype(np.uint8)
    return out


def shift_fur_to_moss(rgba: np.ndarray) -> np.ndarray:
    """Shift warm olive-khaki fur (+14 deg hue, slightly brighter sage tint) for right-side moss worm skin."""
    out = rgba.copy()
    al = out[..., 3] > 0
    rgb = out[..., :3]
    hsv = cv2.cvtColor(rgb, cv2.COLOR_RGB2HSV).astype(np.float32)
    h, s, v = hsv[..., 0], hsv[..., 1], hsv[..., 2]
    fur_w = np.clip(1.0 - np.abs(h - 26.0) / 22.0, 0.0, 1.0) * np.clip(s / 35.0, 0.0, 1.0)
    hsv[..., 0] = (h + 7.5 * fur_w) % 180.0
    hsv[..., 1] = np.clip(s * (1.0 - 0.06 * fur_w), 0, 255)
    hsv[..., 2] = np.clip(v * (1.0 + 0.08 * fur_w), 0, 255)
    shifted = cv2.cvtColor(hsv.astype(np.uint8), cv2.COLOR_HSV2RGB).astype(np.float32)
    shifted[..., 1] = np.clip(shifted[..., 1] + 5.5 * fur_w, 0, 255)
    shifted[..., 2] = np.clip(shifted[..., 2] + 4.0 * fur_w, 0, 255)
    out[al, :3] = shifted[al].astype(np.uint8)
    return out


# ==============================================================================
# 1. HANGING WORM (倒挂绒虫)
# ==============================================================================
def extract_hanging_worm() -> tuple[np.ndarray, dict[str, np.ndarray], dict[str, dict]]:
    raw = np.array(Image.open(SRC / 'hanging_worm/hanging_worm_master.png').convert('RGBA'))
    im = defringe_white_halo(raw)
    H, W = im.shape[:2]
    al = im[..., 3] > 10
    dest = PARTS_ROOT / 'hanging_worm'
    dest.mkdir(parents=True, exist_ok=True)
    hsv = cv2.cvtColor(im[..., :3], cv2.COLOR_RGB2HSV)

    # Clean tapered leg cuts + smooth anatomical femur/coxa capsules behind torso/fur (NO rectangles!)
    olive_fur = (hsv[..., 0] >= 18) & (hsv[..., 0] <= 44) & (hsv[..., 1] >= 55) & (hsv[..., 2] >= 65)
    olive_fur_dil = cv2.dilate(olive_fur.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0

    leg_defs = {
        'leg_l1': (
            [(305, 405), (370, 415), (392, 442), (387, 492), (350, 465), (305, 435)],
            [(378, 462), (416, 468)], 15,
        ),
        'leg_l2': (
            [(235, 515), (325, 498), (388, 518), (382, 566), (310, 558), (235, 552)],
            [(375, 542), (416, 545)], 16,
        ),
        'leg_l3': (
            [(160, 755), (218, 675), (254, 650), (266, 684), (205, 775), (165, 782)],
            [(198, 725), (242, 672), (308, 646), (355, 638)], 13,
        ),
        'leg_r1': (
            [(582, 456), (650, 412), (728, 396), (732, 425), (675, 468), (604, 518)],
            [(592, 488), (558, 492)], 17,
        ),
        'leg_r2': (
            [(604, 558), (700, 558), (772, 618), (766, 646), (685, 614), (604, 616)],
            [(604, 586), (566, 586)], 19,
        ),
        'leg_r3': (
            [(612, 706), (668, 775), (692, 875), (684, 926), (648, 916), (642, 830), (595, 765)],
            [(640, 782), (618, 742), (585, 712), (554, 690)], 15,
        ),
    }

    parts: dict[str, np.ndarray] = {}
    all_legs_cut = np.zeros((H, W), dtype=bool)
    for lname, (cut_pts, cap_pts, cap_r) in leg_defs.items():
        cm = poly_mask(H, W, cut_pts) & al
        if lname in ('leg_l3', 'leg_r3'):
            cm = cm & (~olive_fur_dil)
            cm = keep_main_cc(cm)
        all_legs_cut |= cm
        leg_im = np.zeros_like(im)
        leg_im[cm] = im[cm]
        leg_im = paint_limb_capsule(leg_im, cap_pts, cap_r, fill_rgb=(76, 64, 52), rim_rgb=(48, 39, 31))
        parts[lname] = leg_im

    # Separate shaggy olive head_fur vs segmented brown chitin body_torso
    fur_zone_upper = poly_mask(H, W, [
        (120, 560), (260, 550), (355, 620), (395, 550), (445, 575),
        (510, 625), (565, 645), (618, 690), (655, 765), (665, 1145), (120, 1145),
    ])
    is_olive = ((hsv[..., 0] >= 20) & (hsv[..., 1] >= 68)) | ((hsv[..., 0] >= 24) & (hsv[..., 1] >= 48))
    in_head_lower = np.zeros((H, W), dtype=bool)
    in_head_lower[770:, :] = True
    eye_slit_poly = poly_mask(H, W, [
        (345, 800), (382, 845), (418, 915), (434, 985), (416, 1052),
        (378, 1045), (344, 985), (336, 910), (340, 840),
    ])
    left_fur_fringe = np.zeros((H, W), dtype=bool)
    left_fur_fringe[570:, :335] = True
    head_raw_mask = al & (~all_legs_cut) & ((fur_zone_upper & is_olive) | in_head_lower | eye_slit_poly | left_fur_fringe)
    h_u8 = cv2.morphologyEx(head_raw_mask.astype(np.uint8) * 255, cv2.MORPH_CLOSE, np.ones((11, 11), np.uint8))
    head_mask = (h_u8 > 127) & al & (~all_legs_cut)

    torso_mask = al & (~all_legs_cut) & (~head_mask)
    torso_mask[755:, :] = False
    torso_mask[:, :315] = False
    torso_mask = keep_main_cc(torso_mask)
    head_mask = (head_mask | (al & (~all_legs_cut) & (~torso_mask))) & al & (~all_legs_cut)

    body_torso = np.zeros_like(im)
    body_torso[torso_mask] = im[torso_mask]
    # Smooth rounded neck dome tucked behind head_fur (ZERO boxy corner polygons!)
    neck_dome = np.zeros((H, W), dtype=bool)
    yy, xx = np.mgrid[0:H, 0:W]
    neck_dome = ((xx - 468.0) / 86.0) ** 2 + ((yy - 690.0) / 76.0) ** 2 <= 1.0
    body_torso = extend_root_patch(body_torso, neck_dome, base_rgb=(84, 72, 60), blur_r=9)
    parts['body_torso'] = body_torso

    # Eye slit cavity + SEPARATE upper & lower glossy crimson orbs!
    r, g, b = im[..., 0].astype(int), im[..., 1].astype(int), im[..., 2].astype(int)
    slit_search = poly_mask(H, W, [
        (346, 810), (366, 845), (412, 910), (428, 975), (418, 1038), (402, 1054),
        (380, 1044), (344, 995), (338, 925), (342, 855),
    ])
    dark_or_red = ((r < 55) & (g < 45) & (b < 45)) | ((r - g > 24) & (r - b > 24))
    slit_open = slit_search & dark_or_red & al
    slit_u8 = cv2.morphologyEx(slit_open.astype(np.uint8) * 255, cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
    slit_u8 = cv2.morphologyEx(slit_u8, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    slit_open = slit_u8 > 127

    bg_poly = poly_mask(H, W, [
        (325, 800), (415, 860), (448, 965), (446, 1088), (425, 1110),
        (385, 1085), (332, 1015), (322, 910),
    ])
    bg_alpha = cv2.GaussianBlur(bg_poly.astype(np.float32), (11, 11), 0)
    eye_slit_bg = np.zeros((H, W, 4), dtype=np.uint8)
    eye_slit_bg[..., 0] = 28
    eye_slit_bg[..., 1] = 10
    eye_slit_bg[..., 2] = 12
    eye_slit_bg[..., 3] = np.clip(bg_alpha * 255.0, 0, 255).astype(np.uint8)
    parts['eye_slit_bg'] = eye_slit_bg

    orb_mask = slit_open & (((r - g > 22) & (r > 58)) | ((r > 180) & (g > 140) & (b > 130)))
    orb_u8 = cv2.morphologyEx(orb_mask.astype(np.uint8) * 255, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
    orb_mask = (orb_u8 > 127) & slit_open

    top_orb_m = orb_mask & (yy < 922)
    bot_orb_m = orb_mask & (yy >= 922)
    for key_o, key_g, m_o in (
        ('eye_orb_top', 'eye_orb_top_glow', top_orb_m),
        ('eye_orb_bot', 'eye_orb_bot_glow', bot_orb_m),
    ):
        soft = cv2.GaussianBlur(m_o.astype(np.float32), (3, 3), 0)
        oim = np.zeros_like(im)
        oim[..., :3] = im[..., :3]
        oim[..., 3] = np.clip(soft * 255.0, 0, 255).astype(np.uint8)
        parts[key_o] = oim
        parts[key_g] = make_eye_glow(oim, (1.0, 0.22, 0.16))

    head_fur = np.zeros_like(im)
    head_fur[head_mask] = im[head_mask]
    punch = cv2.erode(slit_open.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    punch_soft = cv2.GaussianBlur(punch.astype(np.float32), (3, 3), 0)
    head_fur[..., 3] = np.clip(head_fur[..., 3].astype(np.float32) * (1.0 - punch_soft), 0, 255).astype(np.uint8)
    parts['head_fur'] = head_fur
    parts['moss/head_fur'] = shift_fur_to_moss(head_fur)

    meta = {}
    for pname, pim in parts.items():
        meta[pname] = crop_and_save(pim, dest, pname)
    (dest / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'[extract] hanging_worm: {len(parts)} parts (clean legs + split orbs + moss skin)')
    return im, parts, meta


# ==============================================================================
# 2. HANGING COCOON (倒悬茧)
# ==============================================================================
def extract_hanging_cocoon() -> tuple[np.ndarray, dict[str, np.ndarray], dict[str, dict]]:
    raw = np.array(Image.open(SRC / 'hanging_cocoon/hanging_cocoon_master.png').convert('RGBA'))
    im = defringe_white_halo(raw)
    H, W = im.shape[:2]
    dest = PARTS_ROOT / 'hanging_cocoon'
    dest.mkdir(parents=True, exist_ok=True)

    # Bridge the top detached silk curl fragments smoothly into one continuous sturdy hook
    im_bridged = im.copy()

    def paint_silk_bridge(canvas: np.ndarray, pts: list[tuple[int, int]], thickness: int) -> None:
        arr = np.array(pts, dtype=np.int32)
        overlay = np.zeros_like(canvas)
        cv2.polylines(overlay, [arr], False, (58, 60, 48, 255), thickness + 8, cv2.LINE_AA)
        cv2.polylines(overlay, [arr], False, (104, 106, 84, 255), thickness, cv2.LINE_AA)
        cv2.polylines(overlay, [arr + np.array([[0, -3]])], False, (134, 135, 108, 255), max(3, thickness // 3), cv2.LINE_AA)
        cv2.polylines(overlay, [arr + np.array([[0, 4]])], False, (74, 76, 60, 255), max(2, thickness // 5), cv2.LINE_AA)
        overlay[..., :3] = cv2.GaussianBlur(overlay[..., :3], (3, 3), 0)
        a_src = canvas[..., 3:4].astype(np.float32) / 255.0
        a_ov = overlay[..., 3:4].astype(np.float32) / 255.0
        out_a = a_src + a_ov * (1.0 - a_src)
        out_rgb = (canvas[..., :3].astype(np.float32) * a_src + overlay[..., :3].astype(np.float32) * a_ov * (1.0 - a_src)) / np.maximum(out_a, 1e-6)
        canvas[..., :3] = np.clip(out_rgb, 0, 255).astype(np.uint8)
        canvas[..., 3] = np.clip(out_a[..., 0] * 255.0, 0, 255).astype(np.uint8)

    paint_silk_bridge(im_bridged, [(445, 165), (492, 168), (540, 155), (585, 135)], thickness=30)
    paint_silk_bridge(im_bridged, [(275, 162), (298, 132), (322, 96)], thickness=18)

    al = im_bridged[..., 3] > 10
    r = im_bridged[..., 0].astype(int)
    g = im_bridged[..., 1].astype(int)
    b = im_bridged[..., 2].astype(int)

    is_eye_or_cavity = al & (
        ((r - g) > 11)
        | ((r < 54) & (g < 38) & (b < 38) & ((r - g) >= 0))
    )
    upper_left_win = poly_mask(H, W, [(255, 445), (305, 455), (355, 575), (300, 580), (255, 535)])
    upper_right_win = poly_mask(H, W, [(420, 468), (585, 472), (648, 520), (640, 550), (500, 540), (420, 505)])
    lower_win = poly_mask(H, W, [
        (242, 742), (345, 765), (465, 815), (555, 875), (582, 950),
        (560, 1055), (475, 1082), (365, 1052), (285, 975), (242, 855),
    ])

    open_upper = (upper_left_win | upper_right_win) & is_eye_or_cavity
    open_lower = lower_win & is_eye_or_cavity
    open_upper = cv2.morphologyEx(open_upper.astype(np.uint8) * 255, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)) > 127
    open_lower = cv2.morphologyEx(open_lower.astype(np.uint8) * 255, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)) > 127
    spec = al & (r > 165) & (r - b > 10) & (cv2.dilate((open_upper | open_lower).astype(np.uint8), np.ones((11, 11), np.uint8)) > 0)
    open_upper |= (spec & (upper_left_win | upper_right_win))
    open_lower |= (spec & lower_win)

    parts: dict[str, np.ndarray] = {}

    # 1) cocoon_interior: solid dark crimson-black core backing
    interior_poly = poly_mask(H, W, [
        (245, 450), (635, 465), (645, 570), (585, 1068), (320, 1065), (235, 855),
    ])
    sil_inner = cv2.erode(al.astype(np.uint8), np.ones((21, 21), np.uint8)) > 0
    int_m = interior_poly & sil_inner
    int_soft = cv2.GaussianBlur(int_m.astype(np.float32), (9, 9), 0)
    cocoon_interior = np.zeros((H, W, 4), dtype=np.uint8)
    cocoon_interior[..., 0] = 26
    cocoon_interior[..., 1] = 8
    cocoon_interior[..., 2] = 10
    cocoon_interior[..., 3] = np.clip(int_soft * 255.0, 0, 255).astype(np.uint8)
    parts['cocoon_interior'] = cocoon_interior

    # 2) Separate crossing lower silk strands (`web_strands_lower`) from `cocoon_silk_front`!
    # Inside lower_win, thin grey-olive strands bridging over the cavity (between open_lower pockets)
    lower_interior_zone = poly_mask(H, W, [
        (265, 762), (355, 782), (462, 828), (545, 882), (566, 955),
        (542, 1044), (470, 1066), (370, 1040), (294, 972), (255, 862),
    ])
    strand_core = lower_interior_zone & al & (~open_lower)
    # Also include 4px root anchor collar into outer cocoon wall so strands never detach when flexing
    strand_anchor = cv2.dilate(strand_core.astype(np.uint8), np.ones((9, 9), np.uint8)) > 0
    strand_mask = strand_anchor & lower_win & al & (~open_lower)
    web_strands = np.zeros_like(im_bridged)
    web_strands[strand_mask] = im_bridged[strand_mask]
    # Soft feather outer rim of strand anchors so it blends seamlessly with cocoon_silk_front
    st_f = cv2.GaussianBlur(strand_mask.astype(np.float32), (3, 3), 0)
    web_strands[..., 3] = np.clip(web_strands[..., 3].astype(np.float32) * st_f, 0, 255).astype(np.uint8)
    parts['web_strands_lower'] = web_strands

    # 3) Inner eyes: upper slit + SEPARATED lower_core_orb vs lower_side_eyes!
    def build_eye_layer(open_mask: np.ndarray, region_poly: np.ndarray, orb_filter: np.ndarray | None = None) -> np.ndarray:
        orb = open_mask & (((r - g) > 18) | (r > 155))
        if orb_filter is not None:
            orb = orb & orb_filter
        inpaint_zone = region_poly & (~open_mask)
        near_open = (cv2.dilate(open_mask.astype(np.uint8), np.ones((35, 35), np.uint8)) > 0) & inpaint_zone
        src_rgb = im_bridged[..., :3].copy()
        work_rgb = src_rgb.copy()
        work_rgb[~open_mask] = np.array([26, 8, 10], dtype=np.uint8)
        if near_open.any():
            inpainted = cv2.inpaint(work_rgb, (near_open.astype(np.uint8) * 255), 16, cv2.INPAINT_TELEA)
            # Softly smooth inpainted strip seams so the large orb looks hand-painted
            sm = cv2.GaussianBlur(inpainted, (7, 7), 0)
            work_rgb[near_open] = sm[near_open]
        layer_m = (open_mask | near_open) & sil_inner
        orb_dil = cv2.dilate(orb.astype(np.uint8), np.ones((25, 25), np.uint8)) > 0
        layer_m = layer_m & orb_dil
        a_f = cv2.GaussianBlur(layer_m.astype(np.float32), (7, 7), 0)
        out = np.zeros((H, W, 4), dtype=np.uint8)
        out[..., :3] = work_rgb
        out[..., 3] = np.clip(a_f * 255.0, 0, 255).astype(np.uint8)
        return out

    # Central giant crimson core orb sits cleanly inside ellipse around (426, 922)
    yy, xx = np.mgrid[0:H, 0:W]
    core_zone = ((xx - 426.0) / 84.0) ** 2 + ((yy - 924.0) / 94.0) ** 2 <= 1.0
    # Exclude strand pixels (dilated 5px) BEFORE inpainting so core orb never pulls tan/brown rim colors!
    strand_excl = cv2.dilate(strand_core.astype(np.uint8), np.ones((11, 11), np.uint8)) > 0
    pure_red_orb = al & ((r - g) > 26) & (r > 78) & (~strand_excl)
    parts['inner_eyes_upper'] = build_eye_layer(open_upper, upper_left_win | upper_right_win)
    parts['lower_core_orb'] = build_eye_layer(open_lower & core_zone & pure_red_orb, lower_win & core_zone)
    lc = parts['lower_core_orb']
    lc_r, lc_g = lc[..., 0].astype(int), lc[..., 1].astype(int)
    bad_fringe = (lc[..., 3] > 20) & (((lc_r - lc_g) < 24) | (lc_r < 82)) & ~((lc_r > 175) & (lc_g > 135))
    if bad_fringe.any():
        good_red = (lc[..., 3] > 180) & (~bad_fringe)
        col = lc[..., :3].astype(np.float32)
        k_cur = good_red.copy()
        for _ in range(32):
            k_next = cv2.dilate(k_cur.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
            new = k_next & (~k_cur) & bad_fringe
            if not new.any():
                break
            s = cv2.blur(col * k_cur[..., None], (5, 5))
            c = cv2.blur(k_cur.astype(np.float32), (5, 5))
            col[new] = s[new] / np.maximum(c[new, None], 1e-6)
            k_cur = k_cur | new
        lc[bad_fringe, :3] = np.clip(col[bad_fringe], 0, 255).astype(np.uint8)
    core_soft = cv2.GaussianBlur(core_zone.astype(np.float32), (9, 9), 0)
    lc[..., 3] = np.clip(lc[..., 3].astype(np.float32) * core_soft, 0, 255).astype(np.uint8)
    parts['lower_core_orb'] = lc
    parts['lower_side_eyes'] = build_eye_layer(open_lower & (~core_zone), lower_win & (~core_zone))
    parts['inner_eyes_upper_glow'] = make_eye_glow(parts['inner_eyes_upper'], (1.0, 0.20, 0.16))
    parts['lower_core_orb_glow'] = make_eye_glow(parts['lower_core_orb'], (1.0, 0.22, 0.16))
    parts['lower_side_eyes_glow'] = make_eye_glow(parts['lower_side_eyes'], (1.0, 0.22, 0.16))

    # 4) cocoon_silk_front: punch BOTH eye cavities AND the interior web_strands_lower so strands flex independently!
    cocoon_front = im_bridged.copy()
    punch_all = open_upper | open_lower | strand_core
    punch_er = cv2.erode(punch_all.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    punch_soft = cv2.GaussianBlur(punch_er.astype(np.float32), (3, 3), 0)
    cocoon_front[..., 3] = np.clip(cocoon_front[..., 3].astype(np.float32) * (1.0 - punch_soft), 0, 255).astype(np.uint8)
    parts['cocoon_silk_front'] = cocoon_front

    meta = {}
    for pname, pim in parts.items():
        meta[pname] = crop_and_save(pim, dest, pname)
    (dest / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'[extract] hanging_cocoon: {len(parts)} parts (hook bridged, web_strands_lower + lower_core_orb separated)')
    return im_bridged, parts, meta


# ==============================================================================
# 3. BLOODWING MOTH (血翼悬蛾)
# ==============================================================================
def extract_bloodwing_moth() -> tuple[np.ndarray, dict[str, np.ndarray], dict[str, dict]]:
    raw = np.array(Image.open(SRC / 'bloodwing_moth/bloodwing_moth_master.png').convert('RGBA'))
    im = defringe_white_halo(raw)
    H, W = im.shape[:2]
    dest = PARTS_ROOT / 'bloodwing_moth'
    dest.mkdir(parents=True, exist_ok=True)

    # 1a) Stray grey-blue speck on fur tuft
    speck_mask = np.zeros((H, W), dtype=np.uint8)
    cv2.fillPoly(speck_mask, [np.array([[476, 626], [488, 634], [492, 668], [480, 672], [474, 650]], np.int32)], 255)
    im[..., :3] = cv2.inpaint(im[..., :3], speck_mask, 8, cv2.INPAINT_TELEA)

    # 1b) Un-cut dark blue-green background hole between tail & right wing
    hole_poly = poly_mask(H, W, [(497, 427), (526, 456), (511, 480), (496, 444)])
    hole_soft = cv2.GaussianBlur(hole_poly.astype(np.float32), (3, 3), 0)
    im[..., 3] = np.clip(im[..., 3].astype(np.float32) * (1.0 - hole_soft), 0, 255).astype(np.uint8)

    # 1c) Clean residual green chroma rim along fur & bottom edge
    al = im[..., 3] > 10
    r, g, b = im[..., 0].astype(int), im[..., 1].astype(int), im[..., 2].astype(int)
    green_edge = al & (g >= r - 6) & (g > b + 16) & (r < 140)
    green_edge[:410, :] = False
    if green_edge.any():
        im[green_edge, 0] = np.clip(r[green_edge] + 28, 0, 255).astype(np.uint8)
        im[green_edge, 1] = np.clip(g[green_edge] - 20, 0, 255).astype(np.uint8)

    al = im[..., 3] > 10
    r, g, b = im[..., 0].astype(int), im[..., 1].astype(int), im[..., 2].astype(int)
    hsv = cv2.cvtColor(im[..., :3], cv2.COLOR_RGB2HSV)

    # Color signature for burgundy/rose wings vs warm tawny orange fur
    is_wing_col = al & ((g - b <= 10) | (b >= g - 3) | (hsv[..., 0] >= 145)) & ~((r > 175) & (g > 150) & (b > 130))
    # Above y=635 right of x=485, also catch shaded rose-brown AA wing rim (g - b <= 15, r - g >= 50)
    yy, xx = np.mgrid[0:H, 0:W]
    is_wing_col_upper = is_wing_col | (al & (yy < 635) & (xx > 480) & (g - b <= 15) & ((r - g) >= 48))

    left_wing_zone = poly_mask(H, W, [
        (40, 230), (270, 230), (405, 455), (368, 560), (305, 650),
        (274, 765), (278, 925), (170, 930), (40, 740),
    ])
    right_wing_zone = poly_mask(H, W, [
        (460, 455), (675, 230), (860, 230), (860, 740), (710, 940),
        (595, 925), (612, 750), (600, 685), (460, 660), (460, 525),
    ])
    left_wing_core = poly_mask(H, W, [
        (40, 230), (260, 230), (360, 425), (275, 555), (235, 725), (205, 860), (40, 760),
    ])
    right_wing_core = poly_mask(H, W, [
        (685, 255), (860, 255), (860, 760), (690, 860), (645, 690), (608, 515), (618, 420),
    ])
    # Exclude chestnut tail strictly above wing_r's top burgundy edge (x=540..635, y < 485)
    tail_zone = poly_mask(H, W, [
        (340, 25), (670, 25), (670, 395), (570, 445), (525, 535),
        (455, 585), (370, 520), (340, 390),
    ])
    is_tawny_fur_crest = (r > 102) & (g > 48) & (g - b >= 16) & (yy > 415)
    in_upper_tail_corridor = (yy < (488.0 - (xx - 540.0) * 1.15)) & (xx < 635) & (g - b >= 6)
    wing_l_mask = keep_main_cc(al & (left_wing_core | (left_wing_zone & is_wing_col)))
    raw_wing_r = al & (right_wing_core | (right_wing_zone & is_wing_col_upper)) & (~in_upper_tail_corridor) & (~is_tawny_fur_crest)
    # Keep all right-wing components >= 30px (so small wing pockets behind fur spikes leave torso_fur 100% clean!)
    n_wr, lbl_wr, st_wr, _ = cv2.connectedComponentsWithStats(raw_wing_r.astype(np.uint8))
    wing_r_mask = np.zeros_like(raw_wing_r)
    for ci in range(1, n_wr):
        if st_wr[ci, cv2.CC_STAT_AREA] >= 30:
            wing_r_mask |= (lbl_wr == ci)

    # Tail mask separated cleanly into `tail_whip` (continuous outer whip curving around knob) & `tail_base` (thick arch)!
    tail_all = keep_main_cc(al & tail_zone & (~wing_l_mask) & (~wing_r_mask) & (~is_tawny_fur_crest))

    thick_coil_poly = poly_mask(H, W, [
        (360, 222), (552, 222), (574, 254), (566, 306), (534, 340),
        (534, 420), (525, 585), (360, 585),
    ])
    tail_whip_mask = keep_main_cc(tail_all & (~thick_coil_poly) & (yy < 412))
    tail_base_mask = keep_main_cc(tail_all & (~tail_whip_mask))

    torso_mask = al & (~wing_l_mask) & (~wing_r_mask) & (~tail_all)
    torso_u8 = cv2.morphologyEx(torso_mask.astype(np.uint8) * 255, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    torso_mask = keep_main_cc((torso_u8 > 127) & al & (~wing_l_mask) & (~wing_r_mask) & (~tail_all))

    parts: dict[str, np.ndarray] = {}

    # Extended tail_whip (tucks gently behind thick lower arch with matching chestnut capsule -> ZERO seam!)
    whip_im = np.zeros_like(im)
    whip_im[tail_whip_mask] = im[tail_whip_mask]
    whip_im = paint_limb_capsule(whip_im, [(570, 345), (538, 355), (508, 358)], radius=15, fill_rgb=(88, 56, 34), rim_rgb=(46, 28, 18))
    parts['tail_whip'] = whip_im

    # Extended tail_base (clean rounded chestnut root tucked behind torso_fur!)
    tbase_im = np.zeros_like(im)
    tbase_im[tail_base_mask] = im[tail_base_mask]
    tbase_im = paint_limb_capsule(tbase_im, [(455, 465), (455, 535)], radius=42, fill_rgb=(82, 52, 32), rim_rgb=(46, 28, 18))
    parts['tail_base'] = tbase_im

    # Extended wing_left & wing_right with smooth burgundy-rose capsules (no noisy jagged root bars!)
    wl_im = np.zeros_like(im)
    wl_im[wing_l_mask] = im[wing_l_mask]
    wl_im = paint_limb_capsule(wl_im, [(310, 565), (365, 655), (345, 765)], radius=52, fill_rgb=(132, 62, 70), rim_rgb=(84, 30, 38))
    parts['wing_left'] = wl_im

    wr_im = np.zeros_like(im)
    wr_im[wing_r_mask] = im[wing_r_mask]
    wr_im = paint_limb_capsule(wr_im, [(575, 565), (525, 655), (545, 765)], radius=52, fill_rgb=(132, 62, 70), rim_rgb=(84, 30, 38))
    parts['wing_right'] = wr_im

    # Separate the 3 eye slits (`eye_slit_l`, `eye_slit_ur`, `eye_slit_low` + independent glows!)
    slit_l_poly = poly_mask(H, W, [(290, 855), (345, 822), (420, 845), (390, 902), (300, 912)])
    slit_ur_poly = poly_mask(H, W, [(420, 745), (520, 765), (588, 865), (568, 912), (485, 872), (418, 775)])
    slit_low_poly = poly_mask(H, W, [(295, 945), (415, 915), (565, 945), (535, 1025), (435, 1055), (340, 1025)])

    is_red_orb_all = al & (
        ((r - g > 28) & (r > 66) & (r - b > 32))
        | ((r > 185) & (g > 155) & (b > 130))
    )
    all_orb_mask = np.zeros((H, W), dtype=bool)
    for key_e, key_g, spoly in (
        ('eye_slit_l', 'eye_slit_l_glow', slit_l_poly),
        ('eye_slit_ur', 'eye_slit_ur_glow', slit_ur_poly),
        ('eye_slit_low', 'eye_slit_low_glow', slit_low_poly),
    ):
        om = is_red_orb_all & spoly
        ou8 = cv2.morphologyEx(om.astype(np.uint8) * 255, cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
        ou8 = cv2.dilate(ou8, np.ones((3, 3), np.uint8))
        om = (ou8 > 127) & spoly
        all_orb_mask |= om
        osoft = cv2.GaussianBlur(om.astype(np.float32), (3, 3), 0)
        eim = np.zeros_like(im)
        eim[..., :3] = im[..., :3]
        eim[..., 3] = np.clip(osoft * 255.0, 0, 255).astype(np.uint8)
        parts[key_e] = eim
        parts[key_g] = make_eye_glow(eim, (1.0, 0.22, 0.16))

    # Build torso_fur with dark crimson-black cavity painted behind all 3 eye slits!
    torso_im = np.zeros_like(im)
    torso_im[torso_mask] = im[torso_mask]
    orb_fill = cv2.dilate(all_orb_mask.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    orb_fill_soft = cv2.GaussianBlur(orb_fill.astype(np.float32), (5, 5), 0)[..., None]
    cavity_col = np.array([30.0, 10.0, 10.0], dtype=np.float32)
    torso_im[..., :3] = np.clip(
        torso_im[..., :3].astype(np.float32) * (1.0 - orb_fill_soft) + cavity_col * orb_fill_soft, 0, 255
    ).astype(np.uint8)
    parts['torso_fur'] = torso_im

    # Chin jaw stitch
    chin_poly = poly_mask(H, W, [(412, 1048), (464, 1048), (464, 1138), (412, 1138)])
    chin_m = chin_poly & torso_mask
    chin_a = cv2.GaussianBlur(chin_m.astype(np.float32), (11, 11), 0)
    chin_im = np.zeros_like(im)
    chin_im[..., :3] = im[..., :3]
    chin_im[..., 3] = np.clip(np.minimum(im[..., 3].astype(np.float32), chin_a * 255.0), 0, 255).astype(np.uint8)
    parts['chin_jaw'] = chin_im

    meta = {}
    for pname, pim in parts.items():
        meta[pname] = crop_and_save(pim, dest, pname)
    (dest / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'[extract] bloodwing_moth: {len(parts)} parts (clean torso, split tail_whip/tail_base, 3 eye slits)')
    return im, parts, meta


# ==============================================================================
# VISUAL RECONSTRUCTION & PARTS INVENTORY AUDIT SHEET
# ==============================================================================
def comp_rgba(dst_rgb: np.ndarray, src_rgba: np.ndarray, additive: bool = False) -> None:
    a = src_rgba[..., 3:4].astype(np.float32) / 255.0
    rgb = src_rgba[..., :3].astype(np.float32)
    if additive:
        dst_rgb[:] = np.clip(dst_rgb + rgb * a * 0.45, 0.0, 255.0)
    else:
        dst_rgb[:] = dst_rgb * (1.0 - a) + rgb * a


def main() -> None:
    # Clean stale legacy part files in parts/<monster>/ so atlas never keeps obsolete pieces
    for m in ('hanging_worm', 'hanging_cocoon', 'bloodwing_moth'):
        pdir = PARTS_ROOT / m
        if pdir.is_dir():
            for old_png in pdir.rglob('*.png'):
                old_png.unlink()

    w_orig, w_parts, _ = extract_hanging_worm()
    c_orig, c_parts, _ = extract_hanging_cocoon()
    m_orig, m_parts, _ = extract_bloodwing_moth()

    TW, TH = 448, 600

    def render_on_bg(layers: list[tuple[np.ndarray, bool]], label: str) -> Image.Image:
        bg = np.full((1200, 896, 3), (26, 30, 38), dtype=np.float32)
        for arr, add in layers:
            comp_rgba(bg, arr, additive=add)
        pil = Image.fromarray(np.clip(bg, 0, 255).astype(np.uint8)).resize((TW, TH), Image.LANCZOS)
        d = ImageDraw.Draw(pil)
        d.rectangle([0, 0, TW, 24], fill=(12, 16, 22))
        d.text((8, 5), label, fill=(255, 232, 150))
        return pil

    w_order = ['leg_l1', 'leg_l2', 'leg_l3', 'leg_r1', 'leg_r2', 'leg_r3', 'body_torso', 'eye_slit_bg', 'eye_orb_top', 'eye_orb_bot', 'head_fur']
    w_moss_order = ['leg_l1', 'leg_l2', 'leg_l3', 'leg_r1', 'leg_r2', 'leg_r3', 'body_torso', 'eye_slit_bg', 'eye_orb_top', 'eye_orb_bot', 'moss/head_fur']
    c_order = ['cocoon_interior', 'inner_eyes_upper', 'lower_core_orb', 'lower_side_eyes', 'web_strands_lower', 'cocoon_silk_front']
    m_order = ['tail_whip', 'tail_base', 'wing_left', 'wing_right', 'torso_fur', 'eye_slit_l', 'eye_slit_ur', 'eye_slit_low', 'chin_jaw']

    row0 = [
        render_on_bg([(w_orig, False)], 'Worm Master'),
        render_on_bg([(w_parts[k], False) for k in w_order], 'Worm Rebuilt (default)'),
        render_on_bg([(w_parts[k], False) for k in w_moss_order], 'Worm Rebuilt (moss skin)'),
        render_on_bg([(c_orig, False)], 'Cocoon Bridged'),
        render_on_bg([(c_parts[k], False) for k in c_order], 'Cocoon Rebuilt (web split)'),
        render_on_bg([(m_orig, False)], 'Moth Cleaned'),
        render_on_bg([(m_parts[k], False) for k in m_order], 'Moth Rebuilt (split tail+eyes)'),
    ]

    row1 = [
        render_on_bg([(w_parts['leg_l3'], False), (w_parts['leg_r3'], False), (w_parts['body_torso'], False)], 'Worm: clean legs + neck dome'),
        render_on_bg([(w_parts['eye_orb_top'], False), (w_parts['eye_orb_bot'], False)], 'Worm: split top/bot orbs'),
        render_on_bg([(c_parts['web_strands_lower'], False)], 'Cocoon: elastic web_strands_lower'),
        render_on_bg([(c_parts['lower_core_orb'], False)], 'Cocoon: lower_core_orb'),
        render_on_bg([(m_parts['tail_whip'], False), (m_parts['tail_base'], False)], 'Moth: split tail_whip + tail_base'),
        render_on_bg([(m_parts['torso_fur'], False)], 'Moth: clean torso_fur (0 wing leak)'),
        render_on_bg([(m_parts['wing_left'], False), (m_parts['wing_right'], False)], 'Moth: clean extended wings'),
    ]

    sheet = Image.new('RGB', (TW * 7, TH * 2), (16, 18, 24))
    for i, img in enumerate(row0):
        sheet.paste(img, (i * TW, 0))
    for i, img in enumerate(row1):
        sheet.paste(img, (i * TW, TH))

    out = SCRATCH / 'parts_audit.jpg'
    sheet.save(out, quality=92)
    print(f'Saved parts audit sheet -> {out}')


if __name__ == '__main__':
    main()
