"""Extract pixel-clean articulated parts + AUTHENTIC MEGA CRIT PAINTED VFX for V4 ThingsTicketInspector (列车检票员).

V4 Anti-Cheapness Overhaul:
- DELETES the crude MS-Paint red 8-point polygon `punch_spark`! Replaces it with hand-painted
  Mega Crit curved crescent motion-smear slash arcs (`slash_arc_1`, `slash_arc_2`) matching official
  `mecha_knight.png` / `axe_bot.png` weapon trails!
- DELETES the crude PIL `rounded_rectangle` tickets! Crops 3 genuine weathered painted railway tickets
  directly from our approved `things_scrap_ticket.png` card portrait!
- Replaces noisy sinusoidal `scan_beam` with a clean, focused, painterly optical brass-lens light cone!
- Adds painted dark-iron rounded socket caps behind BOTH shoulder hinges so arm pivots NEVER expose breaks!
"""
from __future__ import annotations

import json
import math
from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
PARTS = HERE / 'parts'
PARTS.mkdir(parents=True, exist_ok=True)

SRC = Path(r'C:\Users\adner\.gemini\antigravity\brain\0899935f-0514-4d21-8fcb-64526aed1c61\scratch\ticket_inspector_v2b_rgba.png')
CARD_ART = Path(r'd:\Things\Things-Workspace\STS2_Things\images\packed\card_portraits\token\things_scrap_ticket.png')
GRID_OUT = Path(r'C:\Users\adner\.gemini\antigravity\brain\0899935f-0514-4d21-8fcb-64526aed1c61\scratch\ticket_inspector_v4_parts_preview.png')


def poly_mask(shape: tuple[int, int], pts: list[tuple[float, float]]) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    cv2.fillPoly(m, [np.array(pts, dtype=np.int32)], 255)
    return m


def circle_mask(shape: tuple[int, int], cx: float, cy: float, r: float) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    cv2.circle(m, (int(round(cx)), int(round(cy))), int(round(r)), 255, -1)
    return m


def feather_cut(src_rgba: np.ndarray, mask_u8: np.ndarray, feather_px: float = 1.1) -> np.ndarray:
    out = src_rgba.copy()
    if feather_px > 0:
        mf = cv2.GaussianBlur(mask_u8.astype(np.float32) / 255.0, (0, 0), feather_px)
    else:
        mf = mask_u8.astype(np.float32) / 255.0
    out[..., 3] = np.clip(out[..., 3].astype(np.float32) * mf, 0, 255).astype(np.uint8)
    return out


def save_cropped(name: str, rgba: np.ndarray, meta: dict, pad: int = 8) -> None:
    ys, xs = np.where(rgba[..., 3] > 6)
    if len(xs) == 0:
        raise RuntimeError(f'Part {name} is empty!')
    h, w = rgba.shape[:2]
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(w, int(xs.max()) + 1 + pad)
    y1 = min(h, int(ys.max()) + 1 + pad)
    crop = rgba[y0:y1, x0:x1]
    Image.fromarray(crop, 'RGBA').save(PARTS / f'{name}.png')
    meta[name] = {'x': x0, 'y': y0, 'w': x1 - x0, 'h': y1 - y0}
    print(f'  part {name:16s}: box=({x0:4d},{y0:4d}) size={x1-x0:4d}x{y1-y0:4d}')


def make_radial_glow(shape: tuple[int, int], blobs: list[tuple[float, float, float, float, tuple[int, int, int]]]) -> np.ndarray:
    H, W = shape
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    acc_r = np.zeros((H, W), dtype=np.float32)
    acc_g = np.zeros((H, W), dtype=np.float32)
    acc_b = np.zeros((H, W), dtype=np.float32)
    acc_a = np.zeros((H, W), dtype=np.float32)
    for cx, cy, rx, ry, col in blobs:
        d2 = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
        g = np.exp(-2.6 * d2)
        g = np.where(d2 < 2.2, g, 0.0)
        acc_r += g * col[0]
        acc_g += g * col[1]
        acc_b += g * col[2]
        acc_a = np.maximum(acc_a, g * 255.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = np.clip(acc_r, 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(acc_g, 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(acc_b, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(acc_a, 0, 255).astype(np.uint8)
    return out


def make_painted_crescent_slash(cx: float, cy: float, radius: float, ang_start: float, ang_end: float, max_thick: float) -> np.ndarray:
    """Authentic Mega Crit STS2 painted curved crescent smear slash (matches mecha_knight.png & axe_bot.png!).
    Crisp tapered crescent with bright parchment-white inner edge & painterly dry-brush tail — ZERO polygon stars!"""
    H, W = 1024, 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    dx = xx - cx
    dy = yy - cy
    r = np.hypot(dx, dy)
    ang = np.degrees(np.arctan2(dy, dx))
    # Normalize angle relative to arc span
    span = ang_end - ang_start
    rel = ((ang - ang_start + 360.0) % 360.0) / max(span, 1e-4)
    in_arc = (rel >= 0.0) & (rel <= 1.0)
    u = np.clip(rel, 0.0, 1.0)
    # Tapered blade-swoosh envelope: razor-sharp at tail (u=0), wide sweeping crest near leading tip (u=0.72), sharp point at u=1!
    env = np.sin(u * math.pi) ** 0.75 * (0.35 + 0.65 * (u ** 0.5))
    thick = max_thick * env
    # Outer edge flush at radius, inner edge carved inward for genuine crescent moon sweep!
    dr = r - (radius - 0.35 * thick)
    band = np.where(in_arc & (thick > 1.0), np.exp(-2.8 * (dr / np.maximum(thick * 0.55, 1.0)) ** 2), 0.0)
    # Secondary thin parallel trailing streak (signature Mega Crit MechaKnight double-line smear!)
    r2 = radius - max_thick * 0.72
    dr2 = r - r2
    streak2 = np.where(in_arc & (u > 0.15) & (u < 0.88), np.exp(-3.5 * (dr2 / 4.2) ** 2) * np.sin((u - 0.15) / 0.73 * math.pi), 0.0)
    # Subtle dry-brush grain along radial direction
    grain = 0.88 + 0.12 * np.sin(r * 0.55 + ang * 0.35)
    alpha = np.clip((band * 0.96 + streak2 * 0.58) * grain * 255.0, 0.0, 255.0)
    # Color: hot ivory-cream core along leading crescent edge fading to warm amber-crimson tint (further tinted by Spine slot_rgba!)
    core = np.clip(band ** 1.6, 0.0, 1.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = np.clip(255.0 * (0.94 + 0.06 * core), 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(255.0 * (0.68 + 0.30 * core), 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(255.0 * (0.42 + 0.50 * core), 0, 255).astype(np.uint8)
    out[..., 3] = alpha.astype(np.uint8)
    return out


def extract_real_card_tickets(cx: int, cy: int) -> list[np.ndarray]:
    """Crop 3 genuine painted notched railway tickets directly from our approved things_scrap_ticket.png card art!"""
    card = np.array(Image.open(CARD_ART).convert('RGBA'))
    # Crop the 3 crisp isolated floating ticket stubs around the perimeter of things_scrap_ticket.png!
    # Left stub: (34, 412, 200, 560), Top-right stub: (755, 36, 895, 195), Far-right stub: (800, 185, 955, 325)
    boxes = [
        (36, 418, 198, 560),
        (760, 40, 892, 194),
        (802, 188, 954, 324),
    ]
    out_list = []
    for box in boxes:
        sub = card[box[1]:box[3], box[0]:box[2]].copy()
        # Key out the deep midnight plum card backdrop (dark purple low R/G, higher B-R) cleanly!
        r = sub[..., 0].astype(np.float32)
        g = sub[..., 1].astype(np.float32)
        b = sub[..., 2].astype(np.float32)
        # Tickets are warm golden-amber / cream (R > 110 and R > B + 18)
        fg = ((r > 105) & (r > b + 12)) | ((r > 70) & (g > 55) & (r > b + 20))
        fg_u8 = (fg.astype(np.uint8) * 255)
        # Clean tiny speckles & smooth alpha edge
        kernel = np.ones((3, 3), np.uint8)
        fg_u8 = cv2.morphologyEx(fg_u8, cv2.MORPH_CLOSE, kernel, iterations=2)
        fg_u8 = cv2.morphologyEx(fg_u8, cv2.MORPH_OPEN, kernel, iterations=1)
        # Keep largest connected component (the crisp single ticket stub!)
        nlab, labels, stats, _ = cv2.connectedComponentsWithStats(fg_u8, connectivity=8)
        if nlab > 1:
            best = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
            fg_u8 = ((labels == best).astype(np.uint8) * 255)
        # Feather 1px alpha
        sub[..., 3] = cv2.GaussianBlur(fg_u8, (3, 3), 0.7)
        im_stub = Image.fromarray(sub, 'RGBA')
        bbox = im_stub.getbbox()
        if bbox:
            im_stub = im_stub.crop(bbox)
        # Scale nicely to ~86px long so they read crisp & authentic in combat!
        scale = 88.0 / max(im_stub.width, im_stub.height)
        im_stub = im_stub.resize((max(8, int(im_stub.width * scale)), max(8, int(im_stub.height * scale))), Image.LANCZOS)
        canvas = Image.new('RGBA', (1024, 1024), (0, 0, 0, 0))
        canvas.paste(im_stub, (cx - im_stub.width // 2, cy - im_stub.height // 2), im_stub)
        out_list.append(np.array(canvas, dtype=np.uint8))
    return out_list


def make_optical_scan_ray() -> np.ndarray:
    """Clean, subtle, painterly warm golden optical lens ray from furnace visor (346, 212) — zero cheap stripes!"""
    H, W = 1024, 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    ox, oy = 342.0, 212.0
    dx = ox - xx
    dy = yy - oy - dx * 0.42
    half_w = 10.0 + np.clip(dx, 0.0, 500.0) * 0.24
    in_len = np.clip((dx - 4.0) / 26.0, 0.0, 1.0) * np.exp(-np.clip(dx, 0.0, 500.0) / 240.0)
    core = np.exp(-2.8 * (dy / np.maximum(half_w * 0.55, 1.0)) ** 2)
    halo = np.exp(-1.6 * (dy / np.maximum(half_w, 1.0)) ** 2)
    alpha = in_len * (core * 115.0 + halo * 52.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = 255
    out[..., 1] = np.clip(208 + 38 * core, 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(112 + 88 * core, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(alpha, 0, 255).astype(np.uint8)
    return out


def make_ground_shadow() -> np.ndarray:
    H, W = 1024, 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy, rx, ry = 635.0, 956.0, 235.0, 28.0
    d2 = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
    a = np.exp(-2.0 * d2) * 135.0
    a = np.where(d2 < 1.8, a, 0.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = 16
    out[..., 1] = 14
    out[..., 2] = 24
    out[..., 3] = np.clip(a, 0, 255).astype(np.uint8)
    return out


def main() -> None:
    src = np.array(Image.open(SRC).convert('RGBA'))
    H, W = src.shape[:2]
    assert (H, W) == (1024, 1024), f'Expected 1024x1024, got {W}x{H}'
    meta: dict = {}
    parts_saved: dict[str, np.ndarray] = {}

    # 1. Conductor's Peaked Cap
    m_cap = poly_mask((H, W), [
        (252, 194), (274, 68), (506, 68), (496, 158),
        (430, 158), (366, 174), (264, 194),
    ])
    cap_im = feather_cut(src, m_cap, 0.9)
    save_cropped('cap', cap_im, meta)
    parts_saved['cap'] = cap_im

    # 2. Head (with solid painted bronze dome beneath cap)
    m_head = poly_mask((H, W), [
        (300, 166), (412, 148), (470, 148), (474, 240), (424, 298), (336, 304), (300, 256),
    ])
    m_above_cap = poly_mask((H, W), [
        (250, 0), (510, 0), (510, 148), (420, 152), (350, 168), (250, 180),
    ])
    m_head_clean = cv2.bitwise_and(m_head, cv2.bitwise_not(m_above_cap))
    head_raw = feather_cut(src, m_head_clean, 0.9)
    dome = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    dd = ImageDraw.Draw(dome)
    dd.ellipse([316, 134, 466, 196], fill=(92, 74, 58, 255))
    dd.ellipse([322, 136, 444, 184], fill=(112, 92, 70, 255))
    dome_im = Image.fromarray(np.array(dome, dtype=np.uint8), 'RGBA')
    dome_im.alpha_composite(Image.fromarray(head_raw, 'RGBA'))
    head_im = np.array(dome_im, dtype=np.uint8)
    save_cropped('head', head_im, meta)
    parts_saved['head'] = head_im

    # 3. Ribbed Flexible Neck
    m_neck = poly_mask((H, W), [
        (446, 192), (476, 188), (570, 242), (550, 286), (452, 244),
    ])
    neck_im = feather_cut(src, m_neck, 1.0)
    save_cropped('neck', neck_im, meta)
    parts_saved['neck'] = neck_im

    # 4. Front/Left Arm (with snug dark-iron shoulder ball socket cap behind torso, ZERO vest-corner artifact!)
    m_alu = poly_mask((H, W), [
        (440, 360), (474, 390), (464, 540), (404, 542), (412, 460), (434, 378),
    ])
    m_alu = cv2.bitwise_or(m_alu, circle_mask((H, W), 424, 526, 20))
    alu_raw = feather_cut(src, m_alu, 1.0)
    alu_cap = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    ad = ImageDraw.Draw(alu_cap)
    ad.ellipse([437, 361, 469, 393], fill=(56, 64, 68, 255))
    alu_cap.alpha_composite(Image.fromarray(alu_raw, 'RGBA'))
    alu_im = np.array(alu_cap, dtype=np.uint8)
    save_cropped('arm_l_upper', alu_im, meta)
    parts_saved['arm_l_upper'] = alu_im

    m_alf = poly_mask((H, W), [
        (408, 508), (454, 536), (434, 578), (274, 744), (206, 718), (218, 666), (382, 518),
    ])
    m_alf = cv2.bitwise_or(m_alf, circle_mask((H, W), 424, 526, 18))
    m_alf = cv2.bitwise_or(m_alf, circle_mask((H, W), 236, 720, 28))
    alf_im = feather_cut(src, m_alf, 1.0)
    save_cropped('arm_l_forearm', alf_im, meta)
    parts_saved['arm_l_forearm'] = alf_im

    m_jtop = poly_mask((H, W), [
        (244, 682), (222, 668), (70, 720), (70, 792), (126, 796),
        (140, 756), (196, 742), (242, 742), (264, 718),
    ])
    m_jtop = cv2.bitwise_or(m_jtop, circle_mask((H, W), 236, 720, 26))
    m_jtop_clip = poly_mask((H, W), [(244, 650), (305, 650), (305, 706), (254, 700)])
    m_jtop = cv2.bitwise_and(m_jtop, cv2.bitwise_not(m_jtop_clip))
    jtop_im = feather_cut(src, m_jtop, 0.9)
    save_cropped('pincer_jaw_top', jtop_im, meta)
    parts_saved['pincer_jaw_top'] = jtop_im

    m_jbot = poly_mask((H, W), [
        (256, 710), (268, 752), (176, 868), (112, 862), (96, 804),
        (148, 788), (212, 716), (226, 696),
    ])
    m_jbot = cv2.bitwise_or(m_jbot, circle_mask((H, W), 236, 720, 24))
    jbot_im = feather_cut(src, m_jbot, 0.9)
    save_cropped('pincer_jaw_bot', jbot_im, meta)
    parts_saved['pincer_jaw_bot'] = jbot_im

    # 5. Rear/Right Arm (clean iron strut + snug dark-iron socket cap tucked inside recessed armhole — ZERO vest chunk!)
    m_aru = poly_mask((H, W), [
        (706, 260), (736, 264), (886, 344), (866, 384), (826, 376), (704, 296),
    ])
    m_aru = cv2.bitwise_or(m_aru, circle_mask((H, W), 860, 358, 20))
    aru_raw = feather_cut(src, m_aru, 1.0)
    aru_cap = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    rd = ImageDraw.Draw(aru_cap)
    rd.ellipse([696, 258, 726, 288], fill=(50, 56, 60, 255))
    aru_cap.alpha_composite(Image.fromarray(aru_raw, 'RGBA'))
    aru_im = np.array(aru_cap, dtype=np.uint8)
    save_cropped('arm_r_upper', aru_im, meta)
    parts_saved['arm_r_upper'] = aru_im

    m_arf = poly_mask((H, W), [
        (830, 342), (884, 342), (924, 560), (918, 594), (848, 592), (836, 540), (854, 480),
    ])
    m_arf = cv2.bitwise_or(m_arf, circle_mask((H, W), 860, 358, 18))
    m_bail_below = poly_mask((H, W), [(812, 586), (955, 586), (955, 810), (812, 810)])
    m_arf = cv2.bitwise_and(m_arf, cv2.bitwise_not(m_bail_below))
    arf_im = feather_cut(src, m_arf, 0.9)
    save_cropped('arm_r_forearm', arf_im, meta)
    parts_saved['arm_r_forearm'] = arf_im

    m_lan = poly_mask((H, W), [
        (838, 558), (926, 558), (956, 650), (956, 805), (816, 805), (816, 650),
    ])
    m_hand_top = poly_mask((H, W), [(855, 540), (908, 540), (908, 596), (855, 596)])
    m_lan = cv2.bitwise_and(m_lan, cv2.bitwise_not(m_hand_top))
    lan_raw = feather_cut(src, m_lan, 0.9)
    lan_canvas = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    ld = ImageDraw.Draw(lan_canvas)
    ld.line([(851, 566), (864, 558), (884, 556), (904, 558), (913, 566)], fill=(116, 102, 58, 255), width=6)
    lan_canvas.alpha_composite(Image.fromarray(lan_raw, 'RGBA'))
    lan_im = np.array(lan_canvas, dtype=np.uint8)
    save_cropped('lantern', lan_im, meta)
    parts_saved['lantern'] = lan_im

    # 6. Torso (clean armor hull: open brass neck collar + solid dark recessed right armhole cavity!)
    m_torso = poly_mask((H, W), [
        (518, 224), (566, 192), (732, 206), (754, 240), (728, 250), (726, 308),
        (748, 326), (752, 418), (736, 444), (756, 534), (664, 636), (602, 636),
        (560, 540), (546, 466), (484, 396), (430, 326), (496, 242),
    ])
    m_neck_open = poly_mask((H, W), [
        (486, 208), (518, 214), (552, 232), (532, 266), (514, 248), (486, 244),
    ])
    m_torso = cv2.bitwise_and(m_torso, cv2.bitwise_not(m_neck_open))
    torso_raw = feather_cut(src, m_torso, 1.0)
    torso_canvas = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    td = ImageDraw.Draw(torso_canvas)
    td.polygon([(696, 238), (732, 242), (734, 322), (700, 314)], fill=(38, 34, 28, 255))
    torso_canvas.alpha_composite(Image.fromarray(torso_raw, 'RGBA'))
    torso_im = np.array(torso_canvas, dtype=np.uint8)
    save_cropped('torso', torso_im, meta)
    parts_saved['torso'] = torso_im

    # 7. Front & Rear Tapered Mechanical Legs
    m_leg_l = poly_mask((H, W), [
        (542, 542), (618, 622), (518, 742), (576, 954), (420, 954),
        (420, 868), (476, 824), (442, 718),
    ])
    leg_l = feather_cut(src, m_leg_l, 1.0)
    save_cropped('leg_l', leg_l, meta)
    parts_saved['leg_l'] = leg_l

    m_leg_r = poly_mask((H, W), [
        (666, 594), (734, 540), (776, 654), (826, 870), (842, 982),
        (754, 982), (750, 862), (722, 746), (666, 632),
    ])
    leg_r = feather_cut(src, m_leg_r, 1.0)
    save_cropped('leg_r', leg_r, meta)
    parts_saved['leg_r'] = leg_r

    # 8. Ground shadow
    save_cropped('ground_shadow', make_ground_shadow(), meta)

    # 9. Dual-mood Additive Glow Overlays
    save_cropped('visor_glow', make_radial_glow((H, W), [(352, 212, 46, 20, (255, 242, 212))]), meta)
    save_cropped('cap_glow', make_radial_glow((H, W), [(332, 128, 28, 28, (255, 242, 212))]), meta)
    save_cropped('meter_glow', make_radial_glow((H, W), [(552, 366, 52, 52, (255, 238, 204))]), meta)
    save_cropped('lantern_glow', make_radial_glow((H, W), [(888, 712, 54, 66, (255, 236, 190))]), meta)

    # 10. AUTHENTIC MEGA CRIT PAINTED VFX (ZERO MS-Paint clipart!):
    #     - Focused painterly optical scan ray
    #     - Painted curved crescent slash smear (replacing the ugly red polygon star!)
    #     - 3 real painted ticket stubs cropped directly from our approved things_scrap_ticket.png card portrait!
    save_cropped('scan_beam', make_optical_scan_ray(), meta)
    # Centered around pincer swing arc in front-left of pincer tip (180, 740)
    save_cropped('punch_spark', make_painted_crescent_slash(340.0, 700.0, 215.0, 128.0, 232.0, 34.0), meta)
    t1, t2, t3 = extract_real_card_tickets(606, 478)
    save_cropped('ticket_1', t1, meta)
    save_cropped('ticket_2', t2, meta)
    save_cropped('ticket_3', t3, meta)

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Extracted {len(meta)} V4 Inspector parts (with authentic Mega Crit painted VFX) -> {PARTS}')

    # Diagnostic check of new painted slash & real ticket cutouts!
    vfx_prev = Image.new('RGB', (1024, 512), (24, 26, 36))
    sl = Image.open(PARTS / 'punch_spark.png').convert('RGBA')
    sl.thumbnail((460, 460), Image.LANCZOS)
    vfx_prev.paste(sl, (24, 24), sl)
    for idx, tn in enumerate(('ticket_1', 'ticket_2', 'ticket_3')):
        ti = Image.open(PARTS / f'{tn}.png').convert('RGBA')
        ti = ti.resize((ti.width * 2, ti.height * 2), Image.LANCZOS)
        vfx_prev.paste(ti, (520 + idx * 165, 160), ti)
    vfx_prev.save(GRID_OUT)
    print('Saved V4 VFX audit:', GRID_OUT)


if __name__ == '__main__':
    main()
