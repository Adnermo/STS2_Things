"""Extract clean, overlap-inpainted Spine 4.2 cutout parts for ThingsCorridorMason V3 (Forward-Grip 正握).

Splits the viewer-right mallet arm cleanly at the wrist into:
  - `arm_back_sleeve` (shoulder -> elbow -> forearm with rounded wrist cap)
  - `hand_mallet` (forward-grip fist + wooden handle + heavy cylindrical iron mallet, 100% rigid!)
unlocking full 140° overhead blacksmith mallet swings with zero mesh pinching and 0 inversions.
"""
from __future__ import annotations

import json
import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC = ROOT / 'source_assets/monsters/corridor_mason/corridor_mason_clean.png'
PARTS = HERE / 'parts'
PARTS.mkdir(parents=True, exist_ok=True)


def poly_mask(w: int, h: int, pts: list[tuple[int, int]]) -> np.ndarray:
    im = Image.new('L', (w, h), 0)
    ImageDraw.Draw(im).polygon(pts, fill=255)
    return np.array(im) > 127


def save_part(name: str, rgba: np.ndarray, meta: dict, pad: int = 4) -> None:
    al = rgba[..., 3]
    ys, xs = np.where(al > 4)
    assert len(xs) > 0, f'Empty part: {name}'
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(rgba.shape[1], int(xs.max()) + 1 + pad)
    y1 = min(rgba.shape[0], int(ys.max()) + 1 + pad)
    crop = rgba[y0:y1, x0:x1]
    Image.fromarray(crop, 'RGBA').save(PARTS / f'{name}.png')
    meta[name] = {'x': x0, 'y': y0, 'w': int(x1 - x0), 'h': int(y1 - y0)}


def add_rounded_cap(part: np.ndarray, cx: int, cy: int, rx: int, ry: int, rgb: tuple[int, int, int]) -> np.ndarray:
    """Fill a hidden joint tuck patch ONLY where pixels are currently transparent."""
    out = part.copy()
    h, w = out.shape[:2]
    im = Image.new('L', (w, h), 0)
    ImageDraw.Draw(im).ellipse((cx - rx, cy - ry, cx + rx, cy + ry), fill=255)
    m = (np.array(im) > 127) & (out[..., 3] < 20)
    if m.any():
        out[m, 0] = rgb[0]
        out[m, 1] = rgb[1]
        out[m, 2] = rgb[2]
        out[m, 3] = 255
    return out


def make_goggle_glow(w: int, h: int) -> np.ndarray:
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx, cy = 262, 355
    d.ellipse((cx - 42, cy - 42, cx + 42, cy + 42), fill=(255, 162, 32, 185))
    d.ellipse((cx - 20, cy - 20, cx + 20, cy + 20), fill=(255, 242, 160, 240))
    rx, ry = 362, 352
    d.ellipse((rx - 22, ry - 22, rx + 22, ry + 22), fill=(255, 198, 86, 80))
    im = im.filter(ImageFilter.GaussianBlur(radius=9))
    return np.array(im)


def make_chisel_spark(w: int, h: int) -> np.ndarray:
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx, cy = 215, 695
    d.ellipse((cx - 58, cy - 58, cx + 58, cy + 58), fill=(255, 182, 58, 180))
    for ang_deg, length, width in [
        (-155, 140, 10), (-110, 112, 8), (-45, 96, 7),
        (165, 126, 9), (120, 98, 8), (35, 86, 6),
    ]:
        rad = math.radians(ang_deg)
        x2 = cx + math.cos(rad) * length
        y2 = cy + math.sin(rad) * length
        d.line([(cx, cy), (x2, y2)], fill=(255, 240, 158, 250), width=width)
    soft = im.filter(ImageFilter.GaussianBlur(radius=5))
    dc = ImageDraw.Draw(soft)
    dc.ellipse((cx - 22, cy - 22, cx + 22, cy + 22), fill=(255, 252, 228, 255))
    return np.array(soft)


def main() -> None:
    src = np.array(Image.open(SRC).convert('RGBA'))
    h, w = src.shape[:2]
    alpha_ok = src[..., 3] > 6

    # 1. Swinging iron chain & heavy hook hanging from crane tip (728, 134)
    m_hook = alpha_ok & poly_mask(w, h, [
        (692, 132), (766, 132), (766, 412), (692, 412),
    ])
    hook_arr = np.zeros_like(src)
    hook_arr[m_hook] = src[m_hook]
    hook_arr = add_rounded_cap(hook_arr, 728, 136, 10, 10, (94, 100, 106))

    # 2. Back riveted ochre-brass crane yoke
    m_crane = alpha_ok & poly_mask(w, h, [
        (442, 82), (760, 82), (760, 145), (695, 225), (655, 345),
        (540, 345), (495, 270), (442, 245),
    ]) & (~m_hook)
    crane_arr = np.zeros_like(src)
    crane_arr[m_crane] = src[m_crane]

    # 3. Far/left boot & crouched leg
    m_leg_far = alpha_ok & poly_mask(w, h, [
        (268, 635), (442, 635), (442, 922), (268, 922),
    ])
    m_apron_front = poly_mask(w, h, [
        (356, 610), (578, 610), (578, 792), (350, 785),
    ])
    m_leg_far = m_leg_far & (~m_apron_front)
    leg_far = np.zeros_like(src)
    leg_far[m_leg_far] = src[m_leg_far]
    leg_far = add_rounded_cap(leg_far, 368, 725, 42, 48, (76, 60, 44))

    # 4. Near/right boot & leg
    m_leg_near = alpha_ok & poly_mask(w, h, [
        (548, 680), (642, 680), (655, 790), (688, 860), (688, 932), (575, 932), (548, 790),
    ])
    leg_near = np.zeros_like(src)
    leg_near[m_leg_near] = src[m_leg_near]
    leg_near = add_rounded_cap(leg_near, 595, 705, 42, 36, (72, 56, 42))

    # 5. Trailing frayed slate-blue cloak tail behind right leg (strictly x <= 718, clear of mallet!)
    m_cloak_tail = alpha_ok & poly_mask(w, h, [
        (625, 520), (682, 520), (702, 615), (714, 745), (715, 865), (652, 855), (636, 735),
    ]) & (~m_leg_near)
    cloak_tail = np.zeros_like(src)
    cloak_tail[m_cloak_tail] = src[m_cloak_tail]
    cloak_tail = add_rounded_cap(cloak_tail, 656, 535, 30, 28, (88, 108, 122))

    # 6. Front (viewer-left) slender pale-teal arm + dark iron stone chisel
    m_arm_front = alpha_ok & poly_mask(w, h, [
        (108, 562), (242, 558), (288, 550), (344, 545), (340, 620),
        (275, 688), (275, 775), (108, 775),
    ])
    arm_front = np.zeros_like(src)
    arm_front[m_arm_front] = src[m_arm_front]
    arm_front = add_rounded_cap(arm_front, 336, 578, 32, 26, (108, 140, 140))

    # 7a. Back (viewer-right) arm ONLY (shoulder (688,512) -> elbow (736,558) -> wrist (786,586))!
    #     Cleanly separated from the forward-grip fist & mallet along wrist line (794,552)->(765,616)!
    m_arm_back_sleeve = alpha_ok & poly_mask(w, h, [
        (668, 494), (722, 496), (792, 554), (766, 616), (724, 598), (680, 565), (664, 525),
    ])
    arm_back_sleeve = np.zeros_like(src)
    arm_back_sleeve[m_arm_back_sleeve] = src[m_arm_back_sleeve]
    # Rounded shoulder tuck under blue cloak & rounded wrist ball under hand_mallet!
    arm_back_sleeve = add_rounded_cap(arm_back_sleeve, 686, 515, 28, 26, (104, 134, 134))
    arm_back_sleeve = add_rounded_cap(arm_back_sleeve, 784, 588, 21, 21, (112, 146, 146))

    # 7b. Forward-grip fist + wooden handle + heavy cylindrical iron mallet head (100% rigid on arm_back_wrist)!
    m_hand_mallet = alpha_ok & poly_mask(w, h, [
        (788, 552), (790, 428), (968, 428), (968, 705), (724, 705), (724, 650), (764, 614),
    ]) & (~m_cloak_tail)
    hand_mallet = np.zeros_like(src)
    hand_mallet[m_hand_mallet] = src[m_hand_mallet]
    # Seamless inner wrist ball matching pale-teal skin so wrist bending +45/-45 deg never shows a seam!
    hand_mallet = add_rounded_cap(hand_mallet, 784, 588, 20, 20, (114, 148, 148))

    # 8. Head + rust-umber cowl + pointed goblin ears + asymmetric brass goggles
    m_head = alpha_ok & poly_mask(w, h, [
        (210, 206), (482, 206), (528, 272), (518, 338), (475, 392),
        (465, 498), (416, 498), (402, 456), (318, 466), (294, 498),
        (252, 496), (250, 415), (210, 340),
    ])
    head_arr = np.zeros_like(src)
    head_arr[m_head] = src[m_head]
    head_arr = add_rounded_cap(head_arr, 368, 444, 46, 22, (108, 136, 138))

    # 9. Torso: frayed slate-blue shoulder cloak + brass shoulder collar + chalk-dusted apron + leather pouch
    m_below_apron = poly_mask(w, h, [(240, 822), (730, 822), (730, 965), (240, 965)])
    m_head_upper = poly_mask(w, h, [
        (205, 195), (535, 195), (535, 368), (452, 412), (355, 428), (205, 415),
    ])
    m_torso = (
        alpha_ok
        & (~m_crane)
        & (~m_hook)
        & (~m_arm_front)
        & (~m_arm_back_sleeve)
        & (~m_hand_mallet)
        & (~m_leg_far)
        & (~m_leg_near)
        & (~m_cloak_tail)
        & (~m_below_apron)
        & (~m_head_upper)
    )
    torso_arr = np.zeros_like(src)
    torso_arr[m_torso] = src[m_torso]
    torso_arr = add_rounded_cap(torso_arr, 385, 438, 78, 38, (96, 118, 132))
    torso_arr = add_rounded_cap(torso_arr, 682, 514, 34, 34, (92, 114, 128))

    # 10. Grounded contact shadow ellipse under both boots
    sh_im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(sh_im).ellipse((235, 882, 725, 956), fill=(18, 20, 26, 155))
    sh_im = sh_im.filter(ImageFilter.GaussianBlur(radius=16))
    shadow_arr = np.array(sh_im)

    goggle_glow = make_goggle_glow(w, h)
    chisel_spark = make_chisel_spark(w, h)

    meta = {}
    save_part('ground_shadow', shadow_arr, meta)
    save_part('hanging_hook', hook_arr, meta)
    save_part('back_crane', crane_arr, meta)
    save_part('cloak_tail', cloak_tail, meta)
    save_part('leg_far', leg_far, meta)
    save_part('leg_near', leg_near, meta)
    save_part('arm_front_chisel', arm_front, meta)
    save_part('torso_apron', torso_arr, meta)
    save_part('head_hood', head_arr, meta)
    save_part('goggle_glow', goggle_glow, meta)
    save_part('arm_back_sleeve', arm_back_sleeve, meta)
    save_part('hand_mallet', hand_mallet, meta)
    save_part('chisel_spark', chisel_spark, meta)

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Extracted {len(meta)} corridor_mason V3 forward-grip parts -> {PARTS}')


if __name__ == '__main__':
    main()
