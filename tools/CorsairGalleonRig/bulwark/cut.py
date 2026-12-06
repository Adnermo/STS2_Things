"""Surgical pixel part-cutter, matte-gouache inpainter & lineless VFX painter for corsair_bulwark_bot."""
from __future__ import annotations

import json
import math
import os
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
SRC = ROOT / 'source_assets/monsters/corsair_galleon/corsair_bulwark_rgba.png'
PARTS = HERE / 'parts'
OUT = HERE / 'out'
PARTS.mkdir(parents=True, exist_ok=True)
OUT.mkdir(parents=True, exist_ok=True)

W, H = 829, 883


def poly_mask(pts: list[tuple[float, float]], h: int = H, w: int = W, feather: float = 0.0) -> np.ndarray:
    m = np.zeros((h, w), dtype=np.uint8)
    cv2.fillPoly(m, [np.round(np.array(pts, dtype=np.float32)).astype(np.int32)], 255)
    if feather > 0.0:
        return cv2.GaussianBlur(m.astype(np.float32) / 255.0, (0, 0), feather)
    return m.astype(np.float32) / 255.0


def clean_source_white_holes(rgba: np.ndarray) -> np.ndarray:
    """Remove enclosed bright white JPEG background gaps inside the top brass pulley ONLY."""
    out = rgba.astype(np.float32).copy()
    # Restrict strictly to top pulley box x=[442..512], y=[4..108] so visor/porthole are untouched
    sub = out[4:108, 442:512]
    r, g, b, a = sub[..., 0], sub[..., 1], sub[..., 2], sub[..., 3]
    lum = (r + g + b) / 3.0
    chroma = np.maximum(np.maximum(r, g), b) - np.minimum(np.minimum(r, g), b)

    # White background gaps between pulley cable, wheel, hook, and rear strut
    hole = (a > 10) & (lum > 205.0) & (chroma < 32.0)
    # Also catch warm-tinted near-white right edge gaps at y=46..104
    hole |= (a > 10) & (lum > 224.0) & (chroma < 42.0)
    sub[hole, 3] = 0.0
    sub[hole, :3] = 0.0

    # Defringe 1px ring around newly punched holes
    hole_u8 = (sub[..., 3] < 10).astype(np.uint8)
    ring = (cv2.dilate(hole_u8, np.ones((3, 3), np.uint8)) > 0) & (sub[..., 3] >= 10)
    solid = (sub[..., 3] >= 200) & (~ring)
    ys, xs = np.where(ring)
    for y, x in zip(ys, xs):
        p = sub[y, x, :3]
        pl = float(p.mean())
        pc = float(p.max() - p.min())
        if pl > 155.0 and pc < 46.0:
            y0, y1 = max(0, y - 3), min(sub.shape[0], y + 4)
            x0, x1 = max(0, x - 3), min(sub.shape[1], x + 4)
            sm = solid[y0:y1, x0:x1]
            fg = sub[y0:y1, x0:x1, :3][sm].mean(axis=0) if sm.any() else np.array([115.0, 92.0, 56.0])
            t = np.clip((228.0 - pl) / max(36.0, 228.0 - float(fg.mean())), 0.0, 1.0)
            sub[y, x, :3] = fg * 0.85 + p * 0.15
            sub[y, x, 3] = min(sub[y, x, 3], t * 255.0)

    out[4:108, 442:512] = sub
    return np.clip(out, 0, 255).astype(np.uint8)


def extract_layer(src: np.ndarray, mask01: np.ndarray) -> np.ndarray:
    out = src.astype(np.float32).copy()
    out[..., 3] = out[..., 3] * np.clip(mask01, 0.0, 1.0)
    out[out[..., 3] < 1.5] = 0.0
    return np.clip(out, 0, 255).astype(np.uint8)


def alpha_over(dst: np.ndarray, fg: np.ndarray) -> np.ndarray:
    """Composite straight-alpha fg over dst (both uint8 RGBA)."""
    d = dst.astype(np.float32)
    f = fg.astype(np.float32)
    fa = f[..., 3:4] / 255.0
    da = d[..., 3:4] / 255.0
    oa = fa + da * (1.0 - fa)
    rgb = (f[..., :3] * fa + d[..., :3] * da * (1.0 - fa)) / np.maximum(oa, 1e-6)
    return np.clip(np.dstack([rgb, oa * 255.0]), 0, 255).astype(np.uint8)


def alpha_under(dst: np.ndarray, bg: np.ndarray) -> np.ndarray:
    """Place straight-alpha bg BEHIND dst (so original source pixels in dst stay untouched!)."""
    return alpha_over(bg, dst)


def add_subtle_gouache_grain(layer: np.ndarray, mask: np.ndarray, seed: int = 7, amp: float = 4.5) -> None:
    rng = np.random.default_rng(seed)
    n = rng.normal(0.0, amp, size=(layer.shape[0], layer.shape[1], 1)).astype(np.float32)
    n = cv2.GaussianBlur(n, (5, 5), 1.2)[..., None]
    arr = layer.astype(np.float32)
    m = (mask > 0.25) & (arr[..., 3] > 20)
    arr[m, :3] = np.clip(arr[m, :3] + n[m], 0, 255)
    layer[...] = arr.astype(np.uint8)


def draw_poly_rgba(canvas_shape: tuple[int, int], pts, color_rgba, aa: int = 2) -> np.ndarray:
    h, w = canvas_shape
    im = Image.new('RGBA', (w * aa, h * aa), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.polygon([(x * aa, y * aa) for x, y in pts], fill=color_rgba)
    if aa > 1:
        im = im.resize((w, h), Image.Resampling.LANCZOS)
    return np.array(im, dtype=np.uint8)


def draw_ellipse_rgba(canvas_shape: tuple[int, int], bbox, color_rgba, aa: int = 2) -> np.ndarray:
    h, w = canvas_shape
    im = Image.new('RGBA', (w * aa, h * aa), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    x0, y0, x1, y1 = bbox
    d.ellipse([x0 * aa, y0 * aa, x1 * aa, y1 * aa], fill=color_rgba)
    if aa > 1:
        im = im.resize((w, h), Image.Resampling.LANCZOS)
    return np.array(im, dtype=np.uint8)


def save_part(meta: dict, name: str, rgba: np.ndarray, x_off: int = 0, y_off: int = 0, pad: int = 2, keep_full: bool = False) -> None:
    if keep_full:
        Image.fromarray(rgba, 'RGBA').save(PARTS / f'{name}.png')
        meta[name] = {'x': int(x_off), 'y': int(y_off), 'w': int(rgba.shape[1]), 'h': int(rgba.shape[0])}
        return
    a = rgba[..., 3] > 2
    ys, xs = np.where(a)
    if len(xs) == 0:
        raise RuntimeError(f'Part {name} is completely empty!')
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(rgba.shape[1], int(xs.max()) + pad + 1)
    y1 = min(rgba.shape[0], int(ys.max()) + pad + 1)
    crop = rgba[y0:y1, x0:x1]
    Image.fromarray(crop, 'RGBA').save(PARTS / f'{name}.png')
    meta[name] = {'x': int(x_off + x0), 'y': int(y_off + y0), 'w': int(crop.shape[1]), 'h': int(crop.shape[0])}


def main() -> None:
    raw = np.array(Image.open(SRC).convert('RGBA'))
    assert raw.shape == (H, W, 4), f'Unexpected shape {raw.shape}'
    src = clean_source_white_holes(raw)
    Image.fromarray(src, 'RGBA').save(OUT / 'cleaned_source.png')

    meta: dict[str, dict] = {}
    r_ch, g_ch, b_ch, a_ch = src[..., 0].astype(float), src[..., 1].astype(float), src[..., 2].astype(float), src[..., 3].astype(float)

    # ── 1. OAK TOWER SHIELD (x=9..370, y=152..875) ─────────────────────────────────────────────
    # Trace exact right bevel edge of brass riveted shield frame so we separate cleanly from grey shoulder plate!
    # At y=170, right edge of brass frame is x=367; y=250 -> x=368; y=400 -> x=366; y=680 -> x=356; y=855 -> x=325
    m_shield = poly_mask([
        (0, 145), (366, 145), (368, 220), (367, 360), (364, 520),
        (361, 665), (355, 730), (327, 868), (280, 882), (0, 882),
    ])
    # Refine along x=358..374, y=165..405 where brass shield rim meets grey riveted shoulder plate:
    # Brass rim is warm brown/ochre (r - b > 34); grey armor is cool neutral (r - b < 24)
    warm = (r_ch - b_ch) > 26.0
    seam_band = np.zeros((H, W), dtype=bool)
    seam_band[162:405, 354:376] = True
    m_shield[seam_band & (~warm)] = 0.0
    m_shield[seam_band & warm] = 1.0
    # Tiny dark edge strip at x=364..369 separating brass rim from grey armor
    dark_sep = (r_ch < 82) & (g_ch < 75) & (b_ch < 65) & seam_band
    m_shield[dark_sep & (np.arange(W)[None, :] <= 368)] = 1.0
    oak_shield = extract_layer(src, m_shield)
    save_part(meta, 'oak_shield', oak_shield)

    # ── 2. PORTHOLE GLOW (additive warm-cream overlay centered on glass cx=141.6, cy=453.0) ────
    pg = Image.new('RGBA', (180, 200), (0, 0, 0, 0))
    pd = ImageDraw.Draw(pg)
    # Soft multi-ring radial warm cream glow + crisp inner matte highlight shape
    for rad_s, alpha_v, col in [
        (1.00, 55, (255, 220, 145)),
        (0.84, 95, (255, 232, 168)),
        (0.70, 155, (255, 240, 190)),
        (0.56, 220, (255, 248, 214)),
    ]:
        rx, ry = 74 * rad_s, 86 * rad_s
        pd.ellipse([90 - rx, 100 - ry, 90 + rx, 100 + ry], fill=col + (alpha_v,))
    pg = pg.filter(ImageFilter.GaussianBlur(radius=6.0))
    # Subtle matte-gouache bright inner pane highlight
    pg_in = Image.new('RGBA', (180, 200), (0, 0, 0, 0))
    pid = ImageDraw.Draw(pg_in)
    pid.ellipse([90 - 46, 100 - 57, 90 + 46, 100 + 57], fill=(255, 246, 210, 175))
    pg_in = pg_in.filter(ImageFilter.GaussianBlur(radius=2.0))
    pg.alpha_composite(pg_in)
    save_part(meta, 'porthole_glow', np.array(pg, dtype=np.uint8), x_off=int(round(141.6 - 90)), y_off=int(round(453.0 - 100)))

    # ── 3. TOP TROLLEY PULLEY: bracket_back, spinning trolley_wheel, bracket_front ─────────────
    # Measure exact front wheel rim center & dark axle pin: x=478, y=38
    # Keep rear vertical cable & left guide rope on trolley_bracket_back
    m_pulley_all = poly_mask([
        (438, 4), (512, 4), (512, 108), (442, 108),
    ])
    # Separate pulley from green head dome bottom curve around y=92..108
    is_brass_hook = ((r_ch - b_ch) > 16.0) | ((r_ch + g_ch + b_ch) < 230.0)
    m_pulley_all[93:112, :] *= is_brass_hook[93:112, :].astype(np.float32)

    # Rear strut / ropes behind the wheel (remove front strap & bottom J-hook owned by trolley_bracket)
    m_tback = np.zeros((H, W), dtype=np.float32)
    m_tback[8:106, 444:508] = m_pulley_all[8:106, 444:508]
    front_strap_m = np.maximum(
        poly_mask([(476, 30), (492, 30), (492, 102), (476, 102)]),
        poly_mask([(442, 62), (474, 62), (474, 110), (442, 110)]),
    )
    trolley_bracket_back = extract_layer(src, m_tback * (1.0 - front_strap_m))
    # Clear wheel interior from bracket_back so only rear cable + outer back rim peek around spinning wheel
    yy, xx = np.mgrid[0:H, 0:W]
    inside_sheave = (((xx - 480.0) / 21.0) ** 2 + ((yy - 38.0) / 29.0) ** 2) <= 1.0
    trolley_bracket_back[inside_sheave & (xx >= 460) & (yy <= 66), 3] = 0
    # Add clean painted dark groove rim backing behind spinning wheel so no gap shows
    groove_bg = draw_ellipse_rgba((H, W), (458, 12, 500, 66), (82, 62, 34, 255))
    trolley_bracket_back = alpha_under(trolley_bracket_back, groove_bg)
    save_part(meta, 'trolley_bracket_back', trolley_bracket_back)

    # Clean circular spinning brass pulley wheel (parented under slight scaleX=0.78 setup bone at (480, 38)
    # so 360° rotation in Spine renders a true 3/4 perspective spinning brass sheave with ZERO wobble!)
    WR = 31  # radius in source pixels (diameter 62 -> vertical height ~60px!)
    wc = WR + 4
    wdim = wc * 2
    wim = Image.new('RGBA', (wdim * 2, wdim * 2), (0, 0, 0, 0))
    wd = ImageDraw.Draw(wim)
    cx2, cy2 = wc * 2, wc * 2
    r2 = WR * 2
    # Outer brass rim (dark edge -> lit brass -> recessed inner drum -> 4 spoke holes/rivets for clear spin read!)
    wd.ellipse([cx2 - r2, cy2 - r2, cx2 + r2, cy2 + r2], fill=(92, 70, 38, 255))
    wd.ellipse([cx2 - r2 + 4, cy2 - r2 + 4, cx2 + r2 - 4, cy2 + r2 - 4], fill=(176, 145, 86, 255))
    wd.ellipse([cx2 - r2 + 12, cy2 - r2 + 12, cx2 + r2 - 12, cy2 + r2 - 12], fill=(124, 96, 52, 255))
    wd.ellipse([cx2 - r2 + 18, cy2 - r2 + 18, cx2 + r2 - 18, cy2 + r2 - 18], fill=(154, 124, 70, 255))
    # 4 subtle flat-gouache radial cutouts & brass bolts so wheel spin reads vividly in motion!
    for k in range(4):
        ang = k * math.pi * 0.5 + 0.35
        hx = cx2 + math.cos(ang) * (r2 * 0.50)
        hy = cy2 + math.sin(ang) * (r2 * 0.50)
        wd.ellipse([hx - 7, hy - 7, hx + 7, hy + 7], fill=(82, 62, 34, 255))
        ang2 = ang + math.pi * 0.25
        rx_b = cx2 + math.cos(ang2) * (r2 * 0.72)
        ry_b = cy2 + math.sin(ang2) * (r2 * 0.72)
        wd.ellipse([rx_b - 3.5, ry_b - 3.5, rx_b + 3.5, ry_b + 3.5], fill=(208, 178, 114, 255))
    # Center hub cap
    wd.ellipse([cx2 - 13, cy2 - 13, cx2 + 13, cy2 + 13], fill=(186, 155, 96, 255))
    wd.ellipse([cx2 - 6, cy2 - 6, cx2 + 6, cy2 + 6], fill=(64, 48, 26, 255))
    wim = wim.resize((wdim, wdim), Image.Resampling.LANCZOS)
    w_arr = np.array(wim, dtype=np.uint8)
    save_part(meta, 'trolley_wheel', w_arr, x_off=int(round(480 - wc)), y_off=int(round(38 - wc)), keep_full=True)

    # Front brass yoke strap + hanging J-hook (sits cleanly IN FRONT of spinning wheel!)
    m_tfront = np.maximum(
        poly_mask([(476, 30), (492, 30), (492, 102), (476, 102)]),
        poly_mask([(444, 62), (474, 62), (474, 110), (444, 110)]),
    )
    m_tfront = m_tfront * m_pulley_all
    trolley_bracket = extract_layer(src, m_tfront)
    # Add tiny dark axle rivet pin right on top of front strap at (480, 38)
    pin = draw_ellipse_rgba((H, W), (478, 34, 488, 43), (74, 55, 30, 255))
    trolley_bracket = alpha_over(trolley_bracket, pin)
    # Also draw small vertical hanging cable strap connecting front wheel edge to J-hook top
    strap_hook = draw_poly_rgba((H, W), [(457, 42), (464, 42), (464, 72), (457, 72)], (146, 118, 66, 255))
    trolley_bracket = alpha_under(trolley_bracket, strap_hook)
    save_part(meta, 'trolley_bracket', trolley_bracket)

    # ── 4. HEAD DOME (diving-bell dome w/ 3 pale-yellow visor slits) ───────────────────────────
    # Dome spans x=403..534, y=92..216; bottom curves along dark rim inside collar at y=200..216
    m_head = poly_mask([
        (402, 145), (408, 112), (434, 94), (468, 91), (506, 97),
        (528, 120), (534, 158), (534, 186), (522, 198), (498, 211),
        (466, 217), (432, 214), (409, 203), (403, 188),
    ])
    # Exclude the brass hook sitting on top of dome around x=446..472, y=82..105? Keep hook ring base welded cleanly!
    m_head[0:92, :] = 0.0
    head_dome = extract_layer(src, m_head)
    # Tight 2px dark bevel lip matching collar groove (torso_prism provides deeper dark neck cavity underneath!)
    flange = draw_poly_rgba((H, W), [
        (408, 192), (434, 209), (466, 214), (498, 208), (528, 185),
        (528, 192), (499, 214), (466, 219), (433, 215), (408, 198),
    ], (52, 58, 56, 255))
    head_dome = alpha_under(head_dome, flange)
    save_part(meta, 'head_dome', head_dome)

    # ── 5. VISOR GLOW (additive warm pale-yellow glow over the 3 visor slits!) ─────────────────
    vg_full = np.zeros((H, W, 4), dtype=np.float32)
    slit_m = (r_ch > 205) & (g_ch > 195) & (b_ch > 130) & (a_ch > 200)
    slit_box = np.zeros((H, W), dtype=bool)
    slit_box[138:194, 414:474] = True
    slits = (slit_m & slit_box).astype(np.float32)
    slit_soft = cv2.GaussianBlur(slits, (0, 0), 7.5)
    slit_core = cv2.GaussianBlur(slits, (0, 0), 1.8)
    alpha_v = np.clip(slit_core * 0.92 + slit_soft * 1.15, 0.0, 1.0)
    vg_full[..., 0] = 255.0
    vg_full[..., 1] = 244.0
    vg_full[..., 2] = 178.0
    vg_full[..., 3] = alpha_v * 255.0
    save_part(meta, 'visor_glow', np.clip(vg_full, 0, 255).astype(np.uint8), pad=4)

    # ── 6. BRASS MALLET + COMPLETE CONTINUOUS HANDLE ───────────────────────────────────────────
    # Chunky brass mallet head: x=608..702, y=482..620
    # Left handle segment: x=698..734, y=534..562
    # Right handle tail poking right of fist: x=792..820, y=536..562
    m_mallet_head = poly_mask([
        (607, 492), (624, 480), (676, 480), (703, 494),
        (703, 608), (682, 622), (636, 620), (608, 606),
    ])
    # Refine mallet head warm-brass edge so we don't grab dark green thigh or grey torso pixels
    is_brass_m = (r_ch - b_ch) > 22.0
    m_mallet_head_ref = m_mallet_head * is_brass_m.astype(np.float32)
    # Fill tiny dark interior edge pixels inside mallet head
    mh_u8 = cv2.morphologyEx((m_mallet_head_ref > 0.5).astype(np.uint8), cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
    mh_u8 = cv2.erode(mh_u8, np.ones((2, 2), np.uint8))
    m_mallet_head_clean = (mh_u8 > 0).astype(np.float32) * m_mallet_head

    m_handle_l = poly_mask([(696, 535), (734, 535), (734, 564), (696, 564)]) * is_brass_m.astype(np.float32)
    m_handle_r = poly_mask([(793, 536), (822, 536), (822, 564), (793, 564)]) * is_brass_m.astype(np.float32)
    brass_mallet = extract_layer(src, np.clip(m_mallet_head_clean + m_handle_l + m_handle_r, 0.0, 1.0))

    # Paint solid continuous wooden-brass handle shaft running through fist (x=695..804, y=538..561)
    handle_shaft = np.zeros((H, W, 4), dtype=np.uint8)
    handle_shaft = alpha_over(handle_shaft, draw_poly_rgba((H, W), [(694, 537), (804, 539), (804, 561), (694, 560)], (82, 62, 34, 255)))
    handle_shaft = alpha_over(handle_shaft, draw_poly_rgba((H, W), [(694, 538), (804, 540), (804, 549), (694, 548)], (118, 92, 52, 255)))
    handle_shaft = alpha_over(handle_shaft, draw_poly_rgba((H, W), [(694, 555), (804, 556), (804, 561), (694, 560)], (58, 44, 24, 255)))
    brass_mallet = alpha_under(brass_mallet, handle_shaft)
    save_part(meta, 'brass_mallet', brass_mallet)

    # ── 7. REAR ARM: pauldron_l, arm_l_upper, arm_l_fore, arm_l_fingers ────────────────────────
    # Right shoulder verdigris pauldron cap (sits over arm_l_upper socket so upper arm swings seamlessly!)
    m_pauldron = poly_mask([
        (582, 192), (642, 200), (692, 232), (706, 266), (692, 298),
        (652, 348), (626, 362), (598, 265),
    ])
    pauldron_l = extract_layer(src, m_pauldron)
    # Feather only the left chest bevel seam slightly for invisible rest-pose join
    pl_arr = pauldron_l.astype(np.float32)
    save_part(meta, 'pauldron_l', pl_arr.astype(np.uint8))

    # arm_l_upper: grey cylindrical iron sleeve (x=654..780, y=262..410) + solid rounded shoulder & elbow balls!
    m_arm_lu = poly_mask([
        (652, 326), (700, 262), (776, 354), (784, 396), (728, 412), (708, 396),
    ]) * (1.0 - m_pauldron)
    arm_l_upper = extract_layer(src, m_arm_lu)
    # Extend shoulder cap smoothly INSIDE pauldron_l with ZERO notch when swinging wide (+55deg)!
    sh_ext = draw_poly_rgba((H, W), [
        (638, 294), (678, 248), (712, 286), (672, 332),
    ], (88, 89, 86, 255))
    sh_ball = draw_ellipse_rgba((H, W), (642, 252, 704, 314), (72, 74, 72, 255))
    # Rounded dark-iron elbow sphere centered at (754, 388) strictly tucked inside sleeve contour -> ZERO gap!
    elb_ball = draw_ellipse_rgba((H, W), (728, 362, 782, 416), (48, 49, 49, 255))
    elb_hi = draw_ellipse_rgba((H, W), (735, 368, 773, 404), (72, 73, 72, 255))
    arm_l_upper = alpha_under(arm_l_upper, elb_hi)
    arm_l_upper = alpha_under(arm_l_upper, elb_ball)
    arm_l_upper = alpha_under(arm_l_upper, sh_ext)
    arm_l_upper = alpha_under(arm_l_upper, sh_ball)
    save_part(meta, 'arm_l_upper', arm_l_upper)

    # arm_l_fore: flared riveted iron gauntlet cuff (x=702..816, y=386..522) + inner palm behind mallet
    m_cuff = poly_mask([
        (700, 406), (750, 384), (812, 392), (818, 430),
        (804, 514), (722, 518), (706, 444),
    ])
    arm_l_fore = extract_layer(src, m_cuff)
    # Rounded iron palm backing behind mallet handle (strictly tucked behind fist silhouette!)
    palm_bg = draw_ellipse_rgba((H, W), (728, 506, 790, 584), (66, 68, 67, 255))
    cuff_top_cap = draw_ellipse_rgba((H, W), (726, 378, 788, 424), (78, 79, 77, 255))
    arm_l_fore = alpha_under(arm_l_fore, palm_bg)
    arm_l_fore = alpha_under(arm_l_fore, cuff_top_cap)
    save_part(meta, 'arm_l_fore', arm_l_fore)

    # arm_l_fingers: clenched armored fingers & thumb wrapping FRONT of mallet handle (x=706..804, y=504..596)
    m_fist = poly_mask([
        (706, 514), (734, 502), (798, 504), (802, 542),
        (794, 580), (762, 598), (722, 594), (704, 562),
    ]) * (1.0 - np.clip(m_handle_l + m_handle_r, 0.0, 1.0))
    # Remove any protruding brass handle sliver from fingers mask
    m_fist *= ((r_ch - b_ch) <= 22.0).astype(np.float32)
    arm_l_fingers = extract_layer(src, m_fist)
    save_part(meta, 'arm_l_fingers', arm_l_fingers)

    # ── 8. TORSO PRISM (faceted verdigris prism + riveted collar + grey shoulder plate) ────────
    m_torso = poly_mask([
        (356, 166), (384, 166), (402, 200), (415, 180), (532, 164),
        (586, 196), (628, 355), (626, 488), (624, 558), (586, 574),
        (536, 578), (470, 570), (426, 546), (398, 444), (376, 362), (356, 350),
    ]) * (1.0 - m_shield) * (1.0 - m_mallet_head_clean) * (1.0 - m_head)
    # Keep pauldron area cleanly under pauldron_l as well so no thin gap ever forms at chest seam
    m_torso = np.clip(m_torso + m_pauldron * 0.99, 0.0, 1.0)
    torso_prism = extract_layer(src, m_torso)

    # INPAINT 1: Inner neck collar cavity behind head_dome (y=172..234) so head tilts never expose void or visor ghosts!
    neck_fill = draw_ellipse_rgba((H, W), (402, 174, 540, 236), (78, 80, 80, 255))
    neck_inner = draw_ellipse_rgba((H, W), (414, 180, 526, 224), (48, 52, 52, 255))
    torso_prism = alpha_under(torso_prism, neck_fill)
    torso_prism = alpha_under(torso_prism, neck_inner)

    # INPAINT 2: Rounded left shoulder armor extension behind oak_shield (color-matched grey plate, zero vertical seam!)
    sh_left_bg = np.zeros((H, W, 4), dtype=np.uint8)
    sh_left_bg = alpha_over(sh_left_bg, draw_poly_rgba((H, W), [
        (338, 174), (380, 168), (384, 348), (344, 352), (326, 316), (324, 214),
    ], (104, 105, 102, 255)))
    sh_left_bg = alpha_over(sh_left_bg, draw_poly_rgba((H, W), [
        (336, 176), (354, 172), (352, 348), (338, 348), (325, 314), (324, 216),
    ], (78, 80, 78, 255)))
    add_subtle_gouache_grain(sh_left_bg, sh_left_bg[..., 3] / 255.0, seed=27, amp=3.5)
    torso_prism = alpha_under(torso_prism, sh_left_bg)

    # INPAINT 3: Lower-right verdigris torso corner occluded by brass mallet head (x=602..630, y=476..560)!
    # Right torso silhouette runs cleanly from (628, 355) -> (624, 480) -> (614, 548) -> (552, 574)
    torso_mr_fill = np.zeros((H, W, 4), dtype=np.uint8)
    torso_mr_fill = alpha_over(torso_mr_fill, draw_poly_rgba((H, W), [
        (590, 470), (626, 470), (618, 546), (578, 568),
    ], (78, 98, 84, 255)))
    # Subtle warm rust shadow gradient near bottom-right rim matching rest of torso
    torso_mr_fill = alpha_over(torso_mr_fill, draw_poly_rgba((H, W), [
        (602, 476), (626, 470), (618, 546), (592, 560),
    ], (68, 84, 72, 255)))
    torso_mr_fill = alpha_over(torso_mr_fill, draw_poly_rgba((H, W), [
        (586, 538), (620, 530), (616, 547), (578, 568),
    ], (82, 74, 60, 210)))
    # Dark outer local contour edge
    torso_mr_edge = draw_poly_rgba((H, W), [
        (622, 470), (627, 470), (620, 547), (615, 546),
    ], (44, 54, 48, 255))
    torso_mr_fill = alpha_over(torso_mr_fill, torso_mr_edge)
    add_subtle_gouache_grain(torso_mr_fill, torso_mr_fill[..., 3] / 255.0, seed=11, amp=4.0)
    # Paint over ONLY the mallet-removed region inside torso silhouette
    torso_prism = alpha_under(torso_prism, torso_mr_fill)
    save_part(meta, 'torso_prism', torso_prism)

    # ── 9. ARM_R_SHIELD (viewer's-left supporting iron arm behind shield!) ─────────────────────
    # Visible dark verdigris/iron sleeve snippet x=362..386, y=338..395 + full inpainted iron bracket arm behind shield!
    m_arm_rs = poly_mask([(356, 332), (390, 336), (390, 400), (356, 400)]) * (1.0 - m_shield)
    arm_r_shield = extract_layer(src, m_arm_rs)
    arm_r_back = np.zeros((H, W, 4), dtype=np.uint8)
    # Sturdy riveted dark-iron strut reaching from shoulder (374, 344) left to shield inner grip (232, 412)
    arm_r_back = alpha_over(arm_r_back, draw_poly_rgba((H, W), [
        (378, 318), (392, 368), (242, 434), (228, 386),
    ], (60, 64, 63, 255)))
    arm_r_back = alpha_over(arm_r_back, draw_poly_rgba((H, W), [
        (378, 318), (384, 342), (235, 408), (228, 386),
    ], (84, 88, 86, 255)))
    arm_r_back = alpha_over(arm_r_back, draw_ellipse_rgba((H, W), (344, 314, 406, 376), (48, 52, 51, 255)))
    arm_r_back = alpha_over(arm_r_back, draw_ellipse_rgba((H, W), (212, 382, 268, 438), (52, 50, 44, 255)))
    arm_r_shield = alpha_under(arm_r_shield, arm_r_back)
    save_part(meta, 'arm_r_shield', arm_r_shield)

    # ── 10. PELVIS (dark verdigris groin block x=465..595, y=545..632) ─────────────────────────
    m_pelvis = poly_mask([
        (462, 558), (596, 558), (586, 610), (542, 634), (518, 634), (484, 608),
    ])
    pelvis = extract_layer(src, m_pelvis)
    pel_ext = draw_poly_rgba((H, W), [
        (456, 540), (592, 540), (586, 586), (464, 586),
    ], (42, 58, 48, 255))
    pelvis = alpha_under(pelvis, pel_ext)
    save_part(meta, 'pelvis', pelvis)

    # ── 11. LEGS (2-bone IK ready with rounded dark-iron hip, knee & ankle caps!) ──────────────
    # LEG R (viewer's left / front leg): hip=(442,576), knee=(402,686), ankle=(404,822)
    m_lrt = poly_mask([
        (424, 540), (470, 566), (498, 622), (424, 706), (378, 678), (382, 650),
    ])
    leg_r_thigh = extract_layer(src, m_lrt)
    leg_r_thigh = alpha_under(leg_r_thigh, draw_ellipse_rgba((H, W), (424, 544, 480, 600), (58, 76, 65, 255)))
    leg_r_thigh = alpha_under(leg_r_thigh, draw_ellipse_rgba((H, W), (382, 666, 422, 706), (40, 46, 43, 255)))
    save_part(meta, 'leg_r_thigh', leg_r_thigh)

    m_lrs = poly_mask([
        (370, 676), (402, 686), (430, 706), (416, 828), (392, 828), (370, 720),
    ])
    leg_r_shin = extract_layer(src, m_lrs)
    leg_r_shin = alpha_under(leg_r_shin, draw_ellipse_rgba((H, W), (382, 672, 418, 706), (48, 64, 54, 255)))
    leg_r_shin = alpha_under(leg_r_shin, draw_ellipse_rgba((H, W), (394, 812, 414, 834), (46, 56, 50, 255)))
    save_part(meta, 'leg_r_shin', leg_r_shin)

    # Clean green shin top sliver off boot_r & boot_l using color separation (boots are warm grey-brown r >= g!)
    is_boot_col = (r_ch >= g_ch - 3.0)
    m_br = poly_mask([
        (332, 836), (388, 814), (424, 822), (424, 864), (332, 864),
    ])
    m_br[805:834, :] *= is_boot_col[805:834, :].astype(np.float32)
    boot_r = extract_layer(src, m_br)
    boot_r = alpha_under(boot_r, draw_ellipse_rgba((H, W), (388, 820, 416, 842), (96, 90, 82, 255)))
    save_part(meta, 'boot_r', boot_r)

    # LEG L (viewer's right / rear leg): hip=(578,578), knee=(690,672), ankle=(740,822)
    # CRITICAL: inpaint upper-front face of leg_l_thigh occluded by brass mallet head (x=608..702, y=545..622)!
    m_llt = poly_mask([
        (560, 566), (620, 550), (708, 644), (692, 696), (656, 694), (566, 616),
    ]) * (1.0 - m_mallet_head_clean)
    leg_l_thigh = extract_layer(src, m_llt)
    # Painted 2-tone faceted verdigris thigh fill behind mallet head (matches exact bevel angle!)
    llt_bg = np.zeros((H, W, 4), dtype=np.uint8)
    llt_bg = alpha_over(llt_bg, draw_poly_rgba((H, W), [
        (568, 564), (618, 552), (705, 646), (674, 678), (568, 608),
    ], (50, 68, 57, 255)))
    llt_bg = alpha_over(llt_bg, draw_poly_rgba((H, W), [
        (596, 556), (618, 552), (705, 646), (690, 660),
    ], (66, 86, 74, 255)))
    llt_bg = alpha_over(llt_bg, draw_poly_rgba((H, W), [
        (615, 552), (620, 551), (706, 646), (701, 647),
    ], (34, 46, 39, 255)))
    add_subtle_gouache_grain(llt_bg, llt_bg[..., 3] / 255.0, seed=19, amp=3.5)
    leg_l_thigh = alpha_under(leg_l_thigh, llt_bg)
    leg_l_thigh = alpha_under(leg_l_thigh, draw_ellipse_rgba((H, W), (554, 548, 612, 606), (46, 62, 52, 255)))
    leg_l_thigh = alpha_under(leg_l_thigh, draw_ellipse_rgba((H, W), (664, 652, 706, 694), (36, 40, 39, 255)))
    save_part(meta, 'leg_l_thigh', leg_l_thigh)

    m_lls = poly_mask([
        (696, 650), (712, 664), (754, 824), (726, 828), (668, 704),
    ])
    leg_l_shin = extract_layer(src, m_lls)
    leg_l_shin = alpha_under(leg_l_shin, draw_ellipse_rgba((H, W), (672, 654, 708, 692), (44, 60, 50, 255)))
    leg_l_shin = alpha_under(leg_l_shin, draw_ellipse_rgba((H, W), (728, 812, 750, 834), (44, 56, 48, 255)))
    save_part(meta, 'leg_l_shin', leg_l_shin)

    m_bl = poly_mask([
        (714, 822), (746, 810), (808, 842), (808, 864), (714, 864),
    ])
    m_bl[805:832, :] *= is_boot_col[805:832, :].astype(np.float32)
    boot_l = extract_layer(src, m_bl)
    boot_l = alpha_under(boot_l, draw_ellipse_rgba((H, W), (726, 818, 754, 840), (88, 84, 76, 255)))
    save_part(meta, 'boot_l', boot_l)

    # ── 12. GROUND SHADOW (matte-gouache dark slate grounded oval under shield & both boots) ───
    gs_w, gs_h = 820, 120
    gs = Image.new('RGBA', (gs_w, gs_h), (0, 0, 0, 0))
    gd = ImageDraw.Draw(gs)
    gd.ellipse([18, 24, gs_w - 18, gs_h - 14], fill=(18, 22, 26, 98))
    gd.ellipse([54, 38, 410, gs_h - 24], fill=(12, 16, 20, 118))  # heavier under oak tower shield
    gd.ellipse([660, 42, gs_w - 40, gs_h - 32], fill=(12, 16, 20, 102))  # under rear boot
    gs = gs.filter(ImageFilter.GaussianBlur(radius=9.0))
    save_part(meta, 'ground_shadow', np.array(gs, dtype=np.uint8), x_off=6, y_off=808, keep_full=True)

    # ── 13. LINELESS MEGA CRIT MATTE-GOUACHE VFX (2-3 tone flat polygons, ZERO ink outlines!) ─
    # A) shield_bash_wave: bold angular flat cream-gold shock arc in front (left) of shield
    sb_w, sb_h = 260, 620
    sb = Image.new('RGBA', (sb_w * 2, sb_h * 2), (0, 0, 0, 0))
    sbd = ImageDraw.Draw(sb)
    # Outer bold amber-brass angular crescent
    outer_arc = [
        (225, 24), (118, 128), (54, 290), (48, 355), (108, 492), (222, 594),
        (168, 470), (132, 345), (138, 268), (180, 146),
    ]
    mid_arc = [
        (210, 64), (134, 158), (82, 296), (78, 350), (128, 466), (206, 556),
        (168, 450), (138, 340), (144, 272), (178, 168),
    ]
    inner_arc = [
        (192, 118), (138, 204), (104, 304), (102, 344), (136, 428), (186, 498),
        (164, 418), (142, 336), (146, 282), (170, 202),
    ]
    # Secondary jagged speed shards trailing slightly left
    shard1 = [(26, 204), (86, 178), (74, 212)]
    shard2 = [(14, 326), (72, 306), (68, 342)]
    shard3 = [(34, 434), (92, 412), (82, 444)]
    sbd.polygon([(x * 2, y * 2) for x, y in outer_arc], fill=(198, 152, 72, 215))
    sbd.polygon([(x * 2, y * 2) for x, y in mid_arc], fill=(242, 214, 142, 242))
    sbd.polygon([(x * 2, y * 2) for x, y in inner_arc], fill=(255, 248, 216, 255))
    for sh in (shard1, shard2, shard3):
        sbd.polygon([(x * 2, y * 2) for x, y in sh], fill=(250, 232, 174, 230))
    sb = sb.resize((sb_w, sb_h), Image.Resampling.LANCZOS)
    save_part(meta, 'shield_bash_wave', np.array(sb, dtype=np.uint8), x_off=-155, y_off=195)

    # B) clang_sparks_a & clang_sparks_b: crisp flat angular golden repair sparks on mallet-shield clang!
    def make_spark_burst(seed: int, size: int = 240, n_rays: int = 8) -> np.ndarray:
        rng = np.random.default_rng(seed)
        im = Image.new('RGBA', (size * 2, size * 2), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        c = size
        for i in range(n_rays):
            ang = (i / n_rays) * math.tau + rng.uniform(-0.18, 0.18)
            r0 = rng.uniform(18, 34) * 2
            r1 = rng.uniform(76, 112) * 2
            wid = rng.uniform(7, 13) * 2
            px, py = -math.sin(ang), math.cos(ang)
            rm = r0 * 0.55 + r1 * 0.45
            pts = [
                (c + math.cos(ang) * r0, c + math.sin(ang) * r0),
                (c + math.cos(ang) * rm + px * wid, c + math.sin(ang) * rm + py * wid),
                (c + math.cos(ang) * r1, c + math.sin(ang) * r1),
                (c + math.cos(ang) * rm - px * wid, c + math.sin(ang) * rm - py * wid),
            ]
            col = (244, 198, 92, 245) if i % 2 == 0 else (255, 242, 184, 255)
            d.polygon(pts, fill=col)
            # Small detached angular chip near tip
            if i % 2 == 1:
                rc = r1 + rng.uniform(6, 16)
                cx_, cy_ = c + math.cos(ang) * rc, c + math.sin(ang) * rc
                d.polygon([(cx_ - 6, cy_), (cx_, cy_ - 7), (cx_ + 7, cy_), (cx_, cy_ + 6)], fill=(255, 248, 212, 240))
        # Flat 6-sided bright flash core
        core = [(c + math.cos(k * math.tau / 6) * 28, c + math.sin(k * math.tau / 6) * 28) for k in range(6)]
        d.polygon(core, fill=(255, 249, 218, 255))
        return np.array(im.resize((size, size), Image.Resampling.LANCZOS), dtype=np.uint8)

    # Positioned right over oak shield's right brass porthole rim (204, 453)
    save_part(meta, 'clang_sparks_a', make_spark_burst(101, 220, 8), x_off=204 - 110, y_off=453 - 110)
    save_part(meta, 'clang_sparks_b', make_spark_burst(202, 220, 7), x_off=204 - 110, y_off=453 - 110)

    # C) ward_ring: clean octagonal flat-gouache pale-gold/verdigris armor-pulse ring!
    wr_sz = 420
    wr = Image.new('RGBA', (wr_sz * 2, wr_sz * 2), (0, 0, 0, 0))
    wrd = ImageDraw.Draw(wr)
    wc2 = wr_sz
    def oct_pts(rad, rot=math.pi / 8.0):
        return [(wc2 + math.cos(rot + k * math.tau / 8.0) * rad,
                 wc2 + math.sin(rot + k * math.tau / 8.0) * rad * 1.08) for k in range(8)]
    # Outer verdigris octagonal band
    outer_m = Image.new('L', (wr_sz * 2, wr_sz * 2), 0)
    od = ImageDraw.Draw(outer_m)
    od.polygon(oct_pts(352), fill=210)
    od.polygon(oct_pts(308), fill=0)
    ring_verd = Image.new('RGBA', (wr_sz * 2, wr_sz * 2), (118, 178, 152, 255))
    ring_verd.putalpha(outer_m)
    wr.alpha_composite(ring_verd)
    # Crisp inner pale-gold octagonal band
    gold_m = Image.new('L', (wr_sz * 2, wr_sz * 2), 0)
    gd2 = ImageDraw.Draw(gold_m)
    gd2.polygon(oct_pts(330), fill=245)
    gd2.polygon(oct_pts(292), fill=0)
    ring_gold = Image.new('RGBA', (wr_sz * 2, wr_sz * 2), (246, 222, 148, 255))
    ring_gold.putalpha(gold_m)
    wr.alpha_composite(ring_gold)
    # 8 small beveled cream-gold corner rivets on the octagon
    for k in range(8):
        ang = math.pi / 8.0 + k * math.tau / 8.0
        rx_, ry_ = wc2 + math.cos(ang) * 314, wc2 + math.sin(ang) * 314 * 1.08
        wrd.polygon([(rx_, ry_ - 14), (rx_ + 14, ry_), (rx_, ry_ + 14), (rx_ - 14, ry_)], fill=(255, 248, 214, 255))
    wr = wr.resize((wr_sz, wr_sz), Image.Resampling.LANCZOS)
    # Centered on porthole glass (142, 453)
    save_part(meta, 'ward_ring', np.array(wr, dtype=np.uint8), x_off=142 - wr_sz // 2, y_off=453 - wr_sz // 2)

    # D) slide_spark_a & slide_spark_b: crisp trailing golden friction sparks behind top pulley wheel!
    def make_slide_sparks(seed: int) -> np.ndarray:
        rng = np.random.default_rng(seed)
        sw, sh = 180, 110
        im = Image.new('RGBA', (sw * 2, sh * 2), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        for i in range(6):
            sx = rng.uniform(18, 95) * 2
            sy = rng.uniform(18, 86) * 2
            ln = rng.uniform(28, 66) * 2
            ang = rng.uniform(-0.35, 0.25)  # streaming right-down/right-up behind pulley sliding left!
            th = rng.uniform(3.5, 6.5) * 2
            px, py = -math.sin(ang), math.cos(ang)
            pts = [
                (sx, sy),
                (sx + math.cos(ang) * ln * 0.4 + px * th, sy + math.sin(ang) * ln * 0.4 + py * th),
                (sx + math.cos(ang) * ln, sy + math.sin(ang) * ln),
                (sx + math.cos(ang) * ln * 0.4 - px * th, sy + math.sin(ang) * ln * 0.4 - py * th),
            ]
            col = (255, 242, 176, 255) if i % 2 == 0 else (238, 178, 72, 238)
            d.polygon(pts, fill=col)
        return np.array(im.resize((sw, sh), Image.Resampling.LANCZOS), dtype=np.uint8)

    save_part(meta, 'slide_spark_a', make_slide_sparks(301), x_off=472, y_off=-16)
    save_part(meta, 'slide_spark_b', make_slide_sparks(302), x_off=478, y_off=-12)

    # E) land_dust_l & land_dust_r: flat 2-tone matte-gouache warm deck dust puffs on heavy shield slam!
    def make_dust_puff(flip: bool = False) -> np.ndarray:
        dw, dh = 200, 96
        im = Image.new('RGBA', (dw * 2, dh * 2), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        base_poly = [(18, 82), (48, 48), (94, 34), (138, 44), (186, 70), (176, 86), (26, 88)]
        hi_poly = [(34, 72), (62, 46), (102, 38), (134, 52), (112, 68), (52, 74)]
        chip = [(6, 62), (24, 52), (28, 66)]
        if flip:
            base_poly = [(dw - x, y) for x, y in base_poly]
            hi_poly = [(dw - x, y) for x, y in hi_poly]
            chip = [(dw - x, y) for x, y in chip]
        d.polygon([(x * 2, y * 2) for x, y in base_poly], fill=(172, 152, 124, 215))
        d.polygon([(x * 2, y * 2) for x, y in hi_poly], fill=(218, 202, 172, 232))
        d.polygon([(x * 2, y * 2) for x, y in chip], fill=(208, 192, 160, 195))
        return np.array(im.resize((dw, dh), Image.Resampling.LANCZOS), dtype=np.uint8)

    save_part(meta, 'land_dust_l', make_dust_puff(False), x_off=-10, y_off=792)
    save_part(meta, 'land_dust_r', make_dust_puff(True), x_off=250, y_off=792)

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Saved {len(meta)} parts to {PARTS}')

    # ── Render cut contact sheet & rest-pose reconstruction check ──────────────────────────────
    order_vis = [
        'leg_l_thigh', 'leg_l_shin', 'boot_l',
        'leg_r_thigh', 'leg_r_shin', 'boot_r',
        'pelvis', 'arm_r_shield', 'torso_prism',
        'trolley_bracket_back', 'trolley_wheel', 'trolley_bracket',
        'head_dome', 'oak_shield',
        'arm_l_upper', 'pauldron_l', 'arm_l_fore', 'brass_mallet', 'arm_l_fingers',
    ]
    recon = np.zeros((H, W, 4), dtype=np.uint8)
    for n in order_vis:
        im = np.array(Image.open(PARTS / f'{n}.png').convert('RGBA'))
        mx, my, mw, mh = meta[n]['x'], meta[n]['y'], meta[n]['w'], meta[n]['h']
        if n == 'trolley_wheel':
            # Preview with setup 3/4 squash scaleX=0.78 around center (480, 38)
            nw = max(1, int(round(mw * 0.78)))
            im = np.array(Image.fromarray(im).resize((nw, mh), Image.Resampling.LANCZOS))
            mx = int(round(480 - nw / 2))
            mw = nw
        x0, y0 = max(0, mx), max(0, my)
        x1, y1 = min(W, mx + mw), min(H, my + mh)
        if x1 > x0 and y1 > y0:
            sub = im[y0 - my:y1 - my, x0 - mx:x1 - mx]
            recon[y0:y1, x0:x1] = alpha_over(recon[y0:y1, x0:x1], sub)

    def _pm(arr):
        aa = arr[..., 3:4].astype(np.float32) / 255.0
        return arr[..., :3].astype(np.float32) * aa

    diff = np.abs(_pm(recon) - _pm(src))
    mae = float(diff.mean())
    mae_op = float(diff[src[..., 3] > 128].mean())
    print(f'Rest reconstruction MAE vs cleaned source: all={mae:.3f}, opaque={mae_op:.3f}')

    # Side-by-side comparison: raw, recon, 4x diff, + zoomed pulley/mallet/shield seams
    comp = Image.new('RGB', (W * 3 // 2, H // 2 + 28), (24, 26, 32))
    cd = ImageDraw.Draw(comp)
    bg_t = Image.new('RGBA', (W, H), (44, 48, 58, 255))
    for idx, (lbl, im_arr) in enumerate([
        ('CLEANED SRC', src),
        (f'RECON (MAE={mae:.2f}, op={mae_op:.2f})', recon),
        ('DIFF x4 (magenta=trolley_hook)', np.dstack([np.clip(diff * 4, 0, 255).astype(np.uint8), np.full((H, W), 255, np.uint8)])),
    ]):
        tile = bg_t.copy()
        tile.alpha_composite(Image.fromarray(im_arr, 'RGBA'))
        if idx in (1, 2):
            td = ImageDraw.Draw(tile)
            # Mark trolley_hook center (480, 38)
            td.line([(462, 38), (498, 38)], fill=(255, 0, 220, 255), width=3)
            td.line([(480, 20), (480, 56)], fill=(255, 0, 220, 255), width=3)
        tile_s = tile.convert('RGB').resize((W // 2, H // 2), Image.Resampling.LANCZOS)
        comp.paste(tile_s, (idx * (W // 2), 28))
        cd.text((idx * (W // 2) + 8, 8), lbl, fill=(248, 238, 210))
    comp.save(OUT / 'recon_check.png')

    # Parts gallery sheet (all parts on checkerboard!)
    names = list(meta.keys())
    cols = 6
    rows = int(math.ceil(len(names) / cols))
    TW, TH = 220, 220
    gal = Image.new('RGB', (cols * TW, rows * TH + 30), (22, 24, 30))
    gd = ImageDraw.Draw(gal)
    gd.text((10, 8), f'corsair_bulwark_bot cut parts ({len(names)} total) + lineless matte-gouache VFX', fill=(248, 238, 210))
    for i, n in enumerate(names):
        r_i, c_i = divmod(i, cols)
        im = Image.open(PARTS / f'{n}.png').convert('RGBA')
        sc = min((TW - 18) / im.width, (TH - 34) / im.height)
        nw, nh = max(1, int(round(im.width * sc))), max(1, int(round(im.height * sc)))
        tile = Image.new('RGBA', (TW, TH), (36, 40, 50, 255))
        tarr = np.array(tile)
        ty, tx = np.mgrid[0:TH, 0:TW]
        tarr[((tx // 14) + (ty // 14)) % 2 == 0, :3] = [48, 52, 64]
        tile = Image.fromarray(tarr, 'RGBA')
        tile.alpha_composite(im.resize((nw, nh), Image.Resampling.LANCZOS), ((TW - nw) // 2, 24 + (TH - 28 - nh) // 2))
        x0, y0 = c_i * TW, 30 + r_i * TH
        gal.paste(tile.convert('RGB'), (x0, y0))
        gd.rectangle([x0, y0, x0 + TW - 1, y0 + TH - 1], outline=(78, 84, 98))
        gd.text((x0 + 6, y0 + 5), f'{n} ({im.width}x{im.height})', fill=(245, 236, 206))
    gal.save(OUT / 'parts_sheet.png')


if __name__ == '__main__':
    main()
