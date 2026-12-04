"""Extract pixel-clean articulated parts + painted chime arcs & real card tickets for ThingsTicketSeller (列车售票员)."""
from __future__ import annotations

import json
import math
from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
PARTS = HERE / 'parts'
PARTS.mkdir(parents=True, exist_ok=True)

SRC = Path(r'C:\Users\adner\.gemini\antigravity\brain\0899935f-0514-4d21-8fcb-64526aed1c61\scratch\ticket_seller_rgba.png')
CARD_ART = Path(r'd:\Things\Things-Workspace\STS2_Things\images\packed\card_portraits\token\things_scrap_ticket.png')
PREV_OUT = Path(r'C:\Users\adner\.gemini\antigravity\brain\0899935f-0514-4d21-8fcb-64526aed1c61\scratch\ticket_seller_parts_preview.png')


def poly_mask(shape: tuple[int, int], pts: list[tuple[float, float]]) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    cv2.fillPoly(m, [np.array(pts, dtype=np.int32)], 255)
    return m


def circle_mask(shape: tuple[int, int], cx: float, cy: float, r: float) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    cv2.circle(m, (int(round(cx)), int(round(cy))), int(round(r)), 255, -1)
    return m


def feather_cut(src_rgba: np.ndarray, mask_u8: np.ndarray, feather_px: float = 1.0) -> np.ndarray:
    out = src_rgba.copy()
    mf = cv2.GaussianBlur(mask_u8.astype(np.float32) / 255.0, (0, 0), feather_px) if feather_px > 0 else (mask_u8.astype(np.float32) / 255.0)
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
    Image.fromarray(rgba[y0:y1, x0:x1], 'RGBA').save(PARTS / f'{name}.png')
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


def make_painted_bell_wave(cx: float, cy: float) -> np.ndarray:
    """Graceful Mega Crit painted double crescent acoustic chime arc radiating outward from the brass bell!"""
    H, W = 1024, 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    dx = xx - cx
    dy = yy - cy
    r = np.hypot(dx, dy)
    ang = np.degrees(np.arctan2(dy, dx))
    # Two concentric painterly arcs fanning up-left around the bell mouth (ang in [-175..-45])
    rel = ((ang - (-178.0) + 360.0) % 360.0) / 136.0
    in_arc = (rel >= 0.0) & (rel <= 1.0)
    u = np.clip(rel, 0.0, 1.0)
    env = np.sin(u * math.pi) ** 0.85
    a1 = np.where(in_arc, np.exp(-3.0 * ((r - 92.0) / 11.0) ** 2) * env, 0.0)
    a2 = np.where(in_arc, np.exp(-3.0 * ((r - 138.0) / 8.5) ** 2) * env * 0.72, 0.0)
    grain = 0.88 + 0.12 * np.sin(r * 0.5 + ang * 0.3)
    alpha = np.clip((a1 + a2) * grain * 245.0, 0, 255)
    core = np.clip(a1 ** 1.4 + a2 ** 1.4, 0.0, 1.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = 255
    out[..., 1] = np.clip(215 + 40 * core, 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(120 + 110 * core, 0, 255).astype(np.uint8)
    out[..., 3] = alpha.astype(np.uint8)
    return out


def extract_real_card_tickets(cx: int, cy: int) -> list[np.ndarray]:
    card = np.array(Image.open(CARD_ART).convert('RGBA'))
    boxes = [(36, 418, 198, 560), (760, 40, 892, 194)]
    out_list = []
    for box in boxes:
        sub = card[box[1]:box[3], box[0]:box[2]].copy()
        r = sub[..., 0].astype(np.float32)
        g = sub[..., 1].astype(np.float32)
        b = sub[..., 2].astype(np.float32)
        fg = ((r > 105) & (r > b + 12)) | ((r > 70) & (g > 55) & (r > b + 20))
        fg_u8 = (fg.astype(np.uint8) * 255)
        kernel = np.ones((3, 3), np.uint8)
        fg_u8 = cv2.morphologyEx(fg_u8, cv2.MORPH_CLOSE, kernel, iterations=2)
        fg_u8 = cv2.morphologyEx(fg_u8, cv2.MORPH_OPEN, kernel, iterations=1)
        nlab, labels, stats, _ = cv2.connectedComponentsWithStats(fg_u8, connectivity=8)
        if nlab > 1:
            best = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
            fg_u8 = ((labels == best).astype(np.uint8) * 255)
        sub[..., 3] = cv2.GaussianBlur(fg_u8, (3, 3), 0.7)
        im_stub = Image.fromarray(sub, 'RGBA')
        bbox = im_stub.getbbox()
        if bbox:
            im_stub = im_stub.crop(bbox)
        scale = 86.0 / max(im_stub.width, im_stub.height)
        im_stub = im_stub.resize((max(8, int(im_stub.width * scale)), max(8, int(im_stub.height * scale))), Image.LANCZOS)
        canvas = Image.new('RGBA', (1024, 1024), (0, 0, 0, 0))
        canvas.paste(im_stub, (cx - im_stub.width // 2, cy - im_stub.height // 2), im_stub)
        out_list.append(np.array(canvas, dtype=np.uint8))
    return out_list


def make_ground_shadow() -> np.ndarray:
    H, W = 1024, 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy, rx, ry = 540.0, 932.0, 240.0, 28.0
    d2 = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
    a = np.where(d2 < 1.8, np.exp(-2.0 * d2) * 135.0, 0.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = 16
    out[..., 1] = 14
    out[..., 2] = 24
    out[..., 3] = np.clip(a, 0, 255).astype(np.uint8)
    return out


def main() -> None:
    src = np.array(Image.open(SRC).convert('RGBA'))
    H, W = src.shape[:2]
    meta: dict = {}
    parts_saved: dict[str, np.ndarray] = {}

    # 1. Peaked Clerk Cap
    m_cap = poly_mask((H, W), [
        (264, 234), (272, 82), (534, 82), (528, 198), (448, 200), (368, 224), (276, 234),
    ])
    cap_im = feather_cut(src, m_cap, 0.9)
    save_cropped('cap', cap_im, meta)
    parts_saved['cap'] = cap_im

    # 2. Head (with solid painted bronze dome behind cap!)
    m_head = poly_mask((H, W), [
        (304, 212), (464, 188), (490, 246), (402, 344), (332, 348), (304, 284),
    ])
    m_above_cap = poly_mask((H, W), [(260, 0), (540, 0), (540, 192), (442, 196), (350, 218), (260, 226)])
    head_raw = feather_cut(src, cv2.bitwise_and(m_head, cv2.bitwise_not(m_above_cap)), 0.9)
    dome = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    dd = ImageDraw.Draw(dome)
    dd.ellipse([316, 166, 474, 236], fill=(82, 74, 68, 255))
    dd.ellipse([322, 170, 452, 224], fill=(104, 92, 82, 255))
    dome_im = Image.fromarray(np.array(dome, dtype=np.uint8), 'RGBA')
    dome_im.alpha_composite(Image.fromarray(head_raw, 'RGBA'))
    head_im = np.array(dome_im, dtype=np.uint8)
    save_cropped('head', head_im, meta)
    parts_saved['head'] = head_im

    # 3. Ribbed Neck
    m_neck = poly_mask((H, W), [(424, 212), (518, 204), (566, 284), (504, 348), (420, 326)])
    neck_im = feather_cut(src, m_neck, 1.0)
    save_cropped('neck', neck_im, meta)
    parts_saved['neck'] = neck_im

    # 4. Back Ticket-Paper Reel Drum (stays bolted on torso at pivot (730, 186)!)
    #    + Separate Circular Brass Side Axle Knob (`reel_knob` at (776, 168), r=23px) for crisp 90° ratchets!
    m_reel = poly_mask((H, W), [(634, 96), (826, 96), (826, 240), (746, 238), (640, 214)])
    reel_raw = feather_cut(src, m_reel, 1.0)
    m_knob = circle_mask((H, W), 776, 168, 23)
    knob_im = feather_cut(src, m_knob, 1.0)
    save_cropped('reel_knob', knob_im, meta)
    parts_saved['reel_knob'] = knob_im

    # Paint flat uniform dark-brass drum face behind `reel_knob` so 90° ratchets leave ZERO ghosting!
    reel_im = reel_raw.copy()
    knob_fill_f = cv2.GaussianBlur(circle_mask((H, W), 776, 168, 23).astype(np.float32) / 255.0, (0, 0), 1.4)
    reel_vis = (reel_im[..., 3] > 6).astype(np.float32)
    blend_k = (knob_fill_f * reel_vis)[..., None]
    flat_brass = np.array([82.0, 55.0, 31.0], dtype=np.float32)
    reel_im[..., :3] = np.clip(
        reel_im[..., :3].astype(np.float32) * (1.0 - blend_k) + flat_brass * blend_k,
        0, 255,
    ).astype(np.uint8)
    save_cropped('reel', reel_im, meta)
    parts_saved['reel'] = reel_im

    # 5. Hanging Paper Ribbon Tail behind rear shoulder (4-bone chain: 396 -> 428 -> 464 -> 498)
    #    Tightly trim purple torso sliver (left) & dark arm edge (top), plus paint tucked cream root flap!
    m_rib = poly_mask((H, W), [
        (757, 399), (765, 404), (792, 424), (809, 470), (812, 526), (762, 526), (762, 460), (755, 424),
    ])
    rib_raw = feather_cut(src, m_rib, 0.9)
    rib_tuck = np.zeros((H, W, 4), dtype=np.uint8)
    m_tuck = poly_mask((H, W), [(756, 384), (784, 386), (792, 426), (756, 426)])
    tuck_a = cv2.GaussianBlur(m_tuck.astype(np.float32) / 255.0, (0, 0), 1.0)
    rib_tuck[..., 0] = 157
    rib_tuck[..., 1] = 134
    rib_tuck[..., 2] = 99
    rib_tuck[..., 3] = np.clip(tuck_a * 255.0, 0, 255).astype(np.uint8)
    rib_comp = Image.fromarray(rib_tuck, 'RGBA')
    rib_comp.alpha_composite(Image.fromarray(rib_raw, 'RGBA'))
    rib_im = np.array(rib_comp, dtype=np.uint8)
    save_cropped('ribbon', rib_im, meta)
    parts_saved['ribbon'] = rib_im

    # 6. Front/Left Arm (arm_l_upper -> arm_l_forearm -> hand_bell)
    m_alu = poly_mask((H, W), [(306, 314), (366, 314), (350, 520), (278, 520), (288, 420)])
    m_alu = cv2.bitwise_or(m_alu, circle_mask((H, W), 308, 504, 26))
    alu_im = feather_cut(src, m_alu, 1.0)
    save_cropped('arm_l_upper', alu_im, meta)
    parts_saved['arm_l_upper'] = alu_im

    m_alf = poly_mask((H, W), [(160, 456), (328, 462), (336, 540), (288, 558), (168, 524)])
    m_alf = cv2.bitwise_or(m_alf, circle_mask((H, W), 308, 504, 24))
    alf_im = feather_cut(src, m_alf, 1.0)
    save_cropped('arm_l_forearm', alf_im, meta)
    parts_saved['arm_l_forearm'] = alf_im

    m_bell = poly_mask((H, W), [(28, 300), (258, 300), (258, 438), (192, 578), (118, 578), (28, 412)])
    bell_im = feather_cut(src, m_bell, 0.9)
    save_cropped('hand_bell', bell_im, meta)
    parts_saved['hand_bell'] = bell_im

    # 7. Rear/Right Arm (arm_r_upper -> arm_r_forearm -> hanging fare coin_case)
    m_aru = poly_mask((H, W), [(668, 256), (804, 252), (912, 412), (892, 464), (826, 454), (736, 384), (668, 382)])
    m_aru = cv2.bitwise_or(m_aru, circle_mask((H, W), 892, 434, 28))
    aru_im = feather_cut(src, m_aru, 1.0)
    save_cropped('arm_r_upper', aru_im, meta)
    parts_saved['arm_r_upper'] = aru_im

    m_arf = poly_mask((H, W), [(812, 404), (940, 402), (924, 650), (812, 646), (824, 520)])
    m_arf = cv2.bitwise_or(m_arf, circle_mask((H, W), 892, 434, 26))
    # Exclude briefcase body below y=652
    m_case_cut = poly_mask((H, W), [(730, 648), (996, 648), (996, 890), (730, 890)])
    arf_im = feather_cut(src, cv2.bitwise_and(m_arf, cv2.bitwise_not(m_case_cut)), 0.9)
    save_cropped('arm_r_forearm', arf_im, meta)
    parts_saved['arm_r_forearm'] = arf_im

    m_case = poly_mask((H, W), [(802, 620), (920, 620), (992, 658), (992, 888), (734, 888), (734, 658)])
    # Keep handle ring clean behind hand glove
    m_glove = poly_mask((H, W), [(834, 588), (906, 588), (906, 646), (834, 646)])
    case_im = feather_cut(src, cv2.bitwise_and(m_case, cv2.bitwise_not(m_glove)), 0.9)
    save_cropped('coin_case', case_im, meta)
    parts_saved['coin_case'] = case_im

    # 8. Torso (chunky brass-and-plum mobile cash-register carapace + pelvis)
    m_torso = poly_mask((H, W), [
        (332, 336), (416, 306), (506, 212), (710, 206), (766, 232),
        (762, 588), (642, 648), (586, 704), (476, 704), (434, 646), (344, 636), (324, 434),
    ])
    # Exclude right brass shoulder drum so arm_r_upper sits cleanly in front of torso
    m_sh_cut = poly_mask((H, W), [(702, 266), (790, 266), (790, 394), (716, 394)])
    torso_im = feather_cut(src, cv2.bitwise_and(m_torso, cv2.bitwise_not(m_sh_cut)), 1.0)
    save_cropped('torso', torso_im, meta)
    parts_saved['torso'] = torso_im

    # 9. Tapered Mechanical Legs (clean of belly lip sliver on leg_l & coin_case sliver on leg_r!)
    m_leg_l = poly_mask((H, W), [
        (384, 636), (474, 640), (472, 742), (484, 934), (324, 934), (324, 728), (356, 678),
    ])
    leg_l = feather_cut(src, m_leg_l, 1.0)
    save_cropped('leg_l', leg_l, meta)
    parts_saved['leg_l'] = leg_l

    m_leg_r = poly_mask((H, W), [
        (588, 630), (736, 616), (736, 766), (738, 956), (626, 956), (588, 766),
    ])
    leg_r = feather_cut(src, m_leg_r, 1.0)
    save_cropped('leg_r', leg_r, meta)
    parts_saved['leg_r'] = leg_r

    # 10. Ground Shadow + Additive Mood Glows
    save_cropped('ground_shadow', make_ground_shadow(), meta)
    save_cropped('eyes_glow', make_radial_glow((H, W), [(324, 242, 24, 26, (255, 242, 210)), (382, 238, 28, 30, (255, 242, 210))]), meta)
    save_cropped('cap_glow', make_radial_glow((H, W), [(332, 156, 28, 28, (255, 242, 212))]), meta)
    save_cropped('window_glow', make_radial_glow((H, W), [(456, 442, 66, 52, (255, 238, 196))]), meta)

    # 11. Authentic Painted Chime Wave + 2 Real Painted Scrap Tickets from belly slot (448, 578)!
    save_cropped('bell_wave', make_painted_bell_wave(118.0, 354.0), meta)
    t1, t2 = extract_real_card_tickets(448, 578)
    save_cropped('ticket_1', t1, meta)
    save_cropped('ticket_2', t2, meta)

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Extracted {len(meta)} TicketSeller parts -> {PARTS}')

    # Diagnostic side-by-side reassembly audit
    comp = Image.new('RGBA', (W, H), (28, 32, 42, 255))
    for k in ['arm_l_upper', 'arm_l_forearm', 'hand_bell', 'reel', 'reel_knob', 'ribbon', 'leg_l', 'leg_r', 'neck', 'torso', 'head', 'cap', 'coin_case', 'arm_r_upper', 'arm_r_forearm']:
        comp.alpha_composite(Image.fromarray(parts_saved[k], 'RGBA'))
    side = Image.new('RGB', (1024, 512), (28, 32, 42))
    orig_bg = Image.new('RGBA', (W, H), (28, 32, 42, 255))
    orig_bg.alpha_composite(Image.fromarray(src, 'RGBA'))
    side.paste(orig_bg.convert('RGB').resize((512, 512), Image.LANCZOS), (0, 0))
    side.paste(comp.convert('RGB').resize((512, 512), Image.LANCZOS), (512, 0))
    side.save(PREV_OUT)
    print('Saved TicketSeller reassembly audit:', PREV_OUT)


if __name__ == '__main__':
    main()
