"""Surgical pixel part-cutter, matte-gouache inpainter & lineless VFX painter for corsair_bosun_bot."""
from __future__ import annotations

import json
import math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
SRC = ROOT / 'source_assets/monsters/corsair_galleon/corsair_bosun_rgba.png'
PARTS = HERE / 'parts'
OUT = HERE / 'out'
PARTS.mkdir(parents=True, exist_ok=True)
OUT.mkdir(parents=True, exist_ok=True)

W, H = 501, 914


def poly_mask(pts: list[tuple[float, float]], h: int = H, w: int = W) -> np.ndarray:
    m = np.zeros((h, w), dtype=np.uint8)
    cv2.fillPoly(m, [np.round(np.array(pts, dtype=np.float32)).astype(np.int32)], 255)
    return m.astype(np.float32) / 255.0


def clean_source_white_holes(rgba: np.ndarray) -> np.ndarray:
    """Punch enclosed pure-white JPEG holes inside bell chain link & pulley bracket ONLY."""
    out = rgba.astype(np.float32).copy()
    for (x0, y0, x1, y1) in [
        (230, 214, 266, 268),  # bell hanging chain ring
        (360, 74, 488, 224),   # rear brass pulley bracket & cable gaps
    ]:
        sub = out[y0:y1, x0:x1]
        r, g, b, a = sub[..., 0], sub[..., 1], sub[..., 2], sub[..., 3]
        lum = (r + g + b) / 3.0
        chroma = np.maximum(np.maximum(r, g), b) - np.minimum(np.minimum(r, g), b)
        hole = (a > 10) & (lum > 208.0) & (chroma < 32.0)
        sub[hole, 3] = 0.0
        sub[hole, :3] = 0.0
        hole_u8 = (sub[..., 3] < 10).astype(np.uint8)
        ring = (cv2.dilate(hole_u8, np.ones((3, 3), np.uint8)) > 0) & (sub[..., 3] >= 10)
        solid = (sub[..., 3] >= 200) & (~ring)
        ys, xs = np.where(ring)
        for y, x in zip(ys, xs):
            p = sub[y, x, :3]
            pl = float(p.mean())
            if pl > 165.0 and float(p.max() - p.min()) < 42.0:
                sy0, sy1 = max(0, y - 3), min(sub.shape[0], y + 4)
                sx0, sx1 = max(0, x - 3), min(sub.shape[1], x + 4)
                sm = solid[sy0:sy1, sx0:sx1]
                fg = sub[sy0:sy1, sx0:sx1, :3][sm].mean(axis=0) if sm.any() else np.array([124.0, 98.0, 62.0])
                t = np.clip((232.0 - pl) / max(32.0, 232.0 - float(fg.mean())), 0.0, 1.0)
                sub[y, x, :3] = fg * 0.85 + p * 0.15
                sub[y, x, 3] = min(sub[y, x, 3], t * 255.0)
        out[y0:y1, x0:x1] = sub
    return np.clip(out, 0, 255).astype(np.uint8)


def extract_layer(src: np.ndarray, mask01: np.ndarray) -> np.ndarray:
    out = src.astype(np.float32).copy()
    out[..., 3] = out[..., 3] * np.clip(mask01, 0.0, 1.0)
    out[out[..., 3] < 1.5] = 0.0
    return np.clip(out, 0, 255).astype(np.uint8)


def alpha_over(dst: np.ndarray, fg: np.ndarray) -> np.ndarray:
    d = dst.astype(np.float32)
    f = fg.astype(np.float32)
    fa = f[..., 3:4] / 255.0
    da = d[..., 3:4] / 255.0
    oa = fa + da * (1.0 - fa)
    rgb = (f[..., :3] * fa + d[..., :3] * da * (1.0 - fa)) / np.maximum(oa, 1e-6)
    return np.clip(np.dstack([rgb, oa * 255.0]), 0, 255).astype(np.uint8)


def alpha_under(dst: np.ndarray, bg: np.ndarray) -> np.ndarray:
    return alpha_over(bg, dst)


def add_grain(layer: np.ndarray, seed: int = 13, amp: float = 3.8) -> None:
    rng = np.random.default_rng(seed)
    n = rng.normal(0.0, amp, size=(layer.shape[0], layer.shape[1])).astype(np.float32)
    n = cv2.GaussianBlur(n, (5, 5), 1.2)[..., None]
    arr = layer.astype(np.float32)
    m = arr[..., 3] > 20
    arr[m, :3] = np.clip(arr[m, :3] + n[m], 0, 255)
    layer[...] = arr.astype(np.uint8)


def draw_poly_rgba(shape: tuple[int, int], pts, color_rgba, aa: int = 2) -> np.ndarray:
    h, w = shape
    im = Image.new('RGBA', (w * aa, h * aa), (0, 0, 0, 0))
    ImageDraw.Draw(im).polygon([(x * aa, y * aa) for x, y in pts], fill=color_rgba)
    if aa > 1:
        im = im.resize((w, h), Image.Resampling.LANCZOS)
    return np.array(im, dtype=np.uint8)


def draw_ellipse_rgba(shape: tuple[int, int], bbox, color_rgba, aa: int = 2) -> np.ndarray:
    h, w = shape
    im = Image.new('RGBA', (w * aa, h * aa), (0, 0, 0, 0))
    x0, y0, x1, y1 = bbox
    ImageDraw.Draw(im).ellipse([x0 * aa, y0 * aa, x1 * aa, y1 * aa], fill=color_rgba)
    if aa > 1:
        im = im.resize((w, h), Image.Resampling.LANCZOS)
    return np.array(im, dtype=np.uint8)


def save_part(meta: dict, name: str, rgba: np.ndarray, x_off: int = 0, y_off: int = 0, pad: int = 2, keep_full: bool = False) -> None:
    if keep_full:
        Image.fromarray(rgba, 'RGBA').save(PARTS / f'{name}.png')
        meta[name] = {'x': int(x_off), 'y': int(y_off), 'w': int(rgba.shape[1]), 'h': int(rgba.shape[0])}
        return
    ys, xs = np.where(rgba[..., 3] > 2)
    if len(xs) == 0:
        raise RuntimeError(f'Empty part: {name}')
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
    r_ch = src[..., 0].astype(float)
    g_ch = src[..., 1].astype(float)
    b_ch = src[..., 2].astype(float)
    a_ch = src[..., 3].astype(float)
    is_brass = (r_ch - b_ch) > 20.0
    is_slate = (b_ch >= r_ch - 6.0)

    # ── 1. BOSUN CAP (tiny slate-blue officer cap perched atop foghorn head, x=228..354, y=24..89) ──
    m_cap = poly_mask([
        (228, 66), (250, 56), (248, 28), (264, 22), (298, 30),
        (344, 58), (354, 76), (344, 88), (318, 86), (288, 81),
        (256, 78), (228, 72),
    ])
    # Refine bottom brim where dark cap visor meets lighter slate horn top curve y=71..89
    bosun_cap = extract_layer(src, m_cap)
    # Give clean thin dark visor underside so hopping cap reads razor-sharp against any sky!
    cap_lip = draw_poly_rgba((H, W), [
        (232, 70), (262, 74), (310, 81), (340, 85), (336, 88), (286, 82), (244, 77),
    ], (36, 42, 52, 255))
    bosun_cap = alpha_under(bosun_cap, cap_lip)
    save_part(meta, 'bosun_cap', bosun_cap)

    # ── 2. REAR-TOP TROLLEY PULLEY: trolley_arm_back, trolley_wheel, trolley_arm, trolley_hook_tip ──
    # Exact wheel center from zooms.png: cx=444, cy=147, rx=39, ry=44
    m_trolley_all = poly_mask([
        (338, 70), (496, 70), (496, 240), (400, 240), (394, 150), (358, 128), (338, 92),
    ])
    # Keep horn slate curve clean on the left edge of bracket (x=338..366)
    m_trolley_all[:, 338:382] *= is_brass[:, 338:382].astype(np.float32)

    # Dangling rear brass J-hook (x=462..494, y=190..238) pivoted at (476, 184) — cleanly below wheel rim!
    m_hook_tip = poly_mask([
        (460, 192), (494, 188), (494, 240), (456, 240),
    ]) * m_trolley_all
    trolley_hook_tip = extract_layer(src, m_hook_tip)
    hook_stem = draw_poly_rgba((H, W), [(473, 174), (479, 174), (479, 198), (473, 198)], (126, 98, 56, 255))
    trolley_hook_tip = alpha_under(trolley_hook_tip, hook_stem)
    save_part(meta, 'trolley_hook_tip', trolley_hook_tip)

    # Front vertical brass yoke strap straddling axle (444, 147) from top beam (y=78..160)
    m_arm_front = poly_mask([
        (434, 78), (465, 78), (464, 156), (454, 166), (442, 162), (434, 114),
    ]) * m_trolley_all
    trolley_arm = extract_layer(src, m_arm_front)
    pin_b = draw_ellipse_rgba((H, W), (446, 142, 456, 152), (62, 45, 24, 255))
    trolley_arm = alpha_over(trolley_arm, pin_b)
    save_part(meta, 'trolley_arm', trolley_arm)

    # Back horizontal beam + triangular gusset + rear cables + dark rim housing
    m_arm_back = m_trolley_all * (1.0 - m_hook_tip) * (1.0 - m_arm_front)
    trolley_arm_back = extract_layer(src, m_arm_back)
    yy, xx = np.mgrid[0:H, 0:W]
    in_wheel = (((xx - 444.0) / 36.0) ** 2 + ((yy - 147.0) / 41.0) ** 2) <= 1.0
    trolley_arm_back[in_wheel, 3] = 0
    # Extend horizontal beam left into horn_head dorsal tube (x=312..354, y=80..98)
    beam_ext = draw_poly_rgba((H, W), [(314, 83), (358, 80), (358, 96), (314, 96)], (138, 108, 62, 255))
    gusset_ext = draw_poly_rgba((H, W), [(352, 118), (382, 92), (386, 100), (362, 128)], (122, 94, 52, 255))
    wheel_back_groove = draw_ellipse_rgba((H, W), (402, 104, 484, 190), (84, 62, 34, 255))
    trolley_arm_back = alpha_under(trolley_arm_back, wheel_back_groove)
    trolley_arm_back = alpha_under(trolley_arm_back, beam_ext)
    trolley_arm_back = alpha_under(trolley_arm_back, gusset_ext)
    save_part(meta, 'trolley_arm_back', trolley_arm_back)

    # Clean circular spinning brass pulley sheave (r=42, diameter 84; parented under scaleX=0.90 setup bone at (444, 147)!)
    WR = 42
    wc = WR + 4
    wdim = wc * 2
    wim = Image.new('RGBA', (wdim * 2, wdim * 2), (0, 0, 0, 0))
    wd = ImageDraw.Draw(wim)
    c2 = wc * 2
    r2 = WR * 2
    wd.ellipse([c2 - r2, c2 - r2, c2 + r2, c2 + r2], fill=(92, 69, 38, 255))
    wd.ellipse([c2 - r2 + 5, c2 - r2 + 5, c2 + r2 - 5, c2 + r2 - 5], fill=(178, 148, 88, 255))
    wd.ellipse([c2 - r2 + 16, c2 - r2 + 16, c2 + r2 - 16, c2 + r2 - 16], fill=(112, 86, 46, 255))
    wd.ellipse([c2 - r2 + 23, c2 - r2 + 23, c2 + r2 - 23, c2 + r2 - 23], fill=(154, 124, 68, 255))
    # 4 recessed round spoke cutouts & subtle brass rivets so fast 360deg spin is unmistakably readable!
    for k in range(4):
        ang = k * math.pi * 0.5 + 0.42
        hx = c2 + math.cos(ang) * (r2 * 0.50)
        hy = c2 + math.sin(ang) * (r2 * 0.50)
        wd.ellipse([hx - 10, hy - 10, hx + 10, hy + 10], fill=(78, 58, 32, 255))
        wd.ellipse([hx - 7, hy - 7, hx + 9, hy + 9], fill=(96, 73, 40, 255))
        ang2 = ang + math.pi * 0.25
        rx_ = c2 + math.cos(ang2) * (r2 * 0.72)
        ry_ = c2 + math.sin(ang2) * (r2 * 0.72)
        wd.ellipse([rx_ - 4.5, ry_ - 4.5, rx_ + 4.5, ry_ + 4.5], fill=(210, 180, 114, 255))
    wd.ellipse([c2 - 16, c2 - 16, c2 + 16, c2 + 16], fill=(182, 150, 92, 255))
    wd.ellipse([c2 - 7, c2 - 7, c2 + 7, c2 + 7], fill=(64, 46, 26, 255))
    wim = wim.resize((wdim, wdim), Image.Resampling.LANCZOS)
    save_part(meta, 'trolley_wheel', np.array(wim, dtype=np.uint8), x_off=444 - wc, y_off=147 - wc, keep_full=True)

    # ── 3. SHIP'S BELL + BELL CLAPPER (true 2-stage pendulum right under horn throat!) ─────────
    # Start clapper strictly below flared bell bottom lip (y=328) so bell rim stays crisp and unbroken!
    m_clapper = poly_mask([
        (238, 328), (258, 328), (258, 352), (238, 352),
    ])
    bell_clapper = extract_layer(src, m_clapper)
    clap_stem = draw_poly_rgba((H, W), [(244, 290), (252, 290), (253, 334), (243, 334)], (104, 82, 46, 255))
    bell_clapper = alpha_under(bell_clapper, clap_stem)
    save_part(meta, 'bell_clapper', bell_clapper)

    m_bell = poly_mask([
        (232, 222), (264, 220), (270, 268), (288, 316), (284, 330),
        (212, 329), (208, 316), (228, 268),
    ]) * (1.0 - m_clapper)
    m_bell[214:232, :] *= is_brass[214:232, :].astype(np.float32)
    ship_bell = extract_layer(src, m_bell)
    bell_mouth = draw_ellipse_rgba((H, W), (218, 312, 278, 328), (68, 52, 28, 255))
    bell_eye = draw_ellipse_rgba((H, W), (240, 212, 256, 232), (126, 98, 54, 255))
    ship_bell = alpha_under(ship_bell, bell_mouth)
    ship_bell = alpha_under(ship_bell, bell_eye)
    save_part(meta, 'ship_bell', ship_bell)

    # ── 4. BELLOWS NECK (3-bone flexible weighted accordion leather mesh, x=300..424, y=212..320) ──
    m_bellows = poly_mask([
        (304, 240), (350, 244), (392, 226), (408, 214), (426, 236),
        (422, 282), (404, 312), (356, 322), (312, 312), (304, 272),
    ])
    bellows_neck = extract_layer(src, m_bellows)
    is_brown_leather = (r_ch >= b_ch + 2.0) & (r_ch < 145.0) & (g_ch < 126.0)
    is_pink_rim = (r_ch - g_ch) > 22.0
    b_arr = bellows_neck.astype(np.float32)
    b_arr[208:254, :][~is_brown_leather[208:254, :], 3] = 0.0
    b_arr[278:328, :][is_pink_rim[278:328, :], 3] = 0.0
    b_arr[296:328, :][~is_brown_leather[296:328, :], 3] = 0.0
    bellows_neck = b_arr.astype(np.uint8)
    # Extend TOP, MID & BOTTOM dark leather flanges cleanly so extreme arches/highlights NEVER expose an interior hole!
    mid_fill = draw_poly_rgba((H, W), [
        (312, 232), (414, 222), (412, 308), (312, 312),
    ], (58, 49, 41, 255))
    top_flange = draw_poly_rgba((H, W), [
        (312, 222), (406, 198), (414, 230), (314, 250),
    ], (64, 55, 46, 255))
    bot_flange = draw_poly_rgba((H, W), [
        (308, 292), (416, 280), (414, 336), (312, 338),
    ], (52, 44, 38, 255))
    add_grain(top_flange, seed=31, amp=3.0)
    add_grain(bot_flange, seed=32, amp=3.0)
    bellows_neck = alpha_under(bellows_neck, mid_fill)
    bellows_neck = alpha_under(bellows_neck, top_flange)
    bellows_neck = alpha_under(bellows_neck, bot_flange)
    save_part(meta, 'bellows_neck', bellows_neck)

    # ── 5. HORN HEAD (giant octagonal brass & slate foghorn! INPAINT roof under bosun_cap!) ────
    m_horn = poly_mask([
        (0, 0), (250, 0), (366, 68), (408, 150), (412, 220), (386, 240),
        (344, 250), (308, 246), (294, 220), (242, 228), (222, 266), (192, 318), (126, 354), (0, 354),
    ]) * (1.0 - m_cap) * (1.0 - m_trolley_all) * (1.0 - m_bell)
    # Remove any brown leather bellows pixels creeping into bottom of horn neck at y=220..254
    m_horn[222:254, 304:422] *= (1.0 - (is_brown_leather[222:254, 304:422] & (r_ch[222:254, 304:422] < 105.0)).astype(np.float32))
    # Clear dark visor contact-shadow sliver on horn roof right under cap so roof is silky smooth when cap hops!
    cap_shadow_strip = poly_mask([(232, 64), (348, 76), (344, 91), (232, 82)])
    is_dark_brim = (r_ch + g_ch + b_ch) < 235.0
    m_horn *= (1.0 - cap_shadow_strip * is_dark_brim.astype(np.float32))
    horn_head = extract_layer(src, m_horn)

    # CRITICAL INPAINT: Smooth curved slate-blue dorsal roof underneath bosun_cap (x=220..356, y=64..108)
    roof_bg = np.zeros((H, W, 4), dtype=np.uint8)
    roof_bg = alpha_over(roof_bg, draw_poly_rgba((H, W), [
        (216, 69), (262, 67), (304, 71), (336, 79), (358, 92), (350, 114), (218, 108),
    ], (102, 112, 128, 255)))
    roof_bg = alpha_over(roof_bg, draw_poly_rgba((H, W), [
        (222, 71), (266, 69), (306, 74), (336, 83), (330, 94), (270, 86), (222, 88),
    ], (114, 124, 140, 210)))
    roof_edge = draw_poly_rgba((H, W), [
        (220, 68), (264, 66), (306, 70), (338, 78), (358, 91),
        (356, 94), (336, 81), (305, 73), (264, 69), (220, 71),
    ], (62, 69, 80, 255))
    roof_bg = alpha_over(roof_bg, roof_edge)
    add_grain(roof_bg, seed=41, amp=3.0)
    roof_clip = poly_mask([
        (216, 68), (264, 66), (306, 70), (338, 78), (358, 91), (350, 114), (218, 108),
    ])
    roof_bg[..., 3] = np.clip(roof_bg[..., 3].astype(np.float32) * roof_clip, 0, 255).astype(np.uint8)
    horn_head = alpha_under(horn_head, roof_bg)

    # Smooth curved slate/brass throat bottom rim so no jagged pixels show against moving leather bellows!
    throat_cap = draw_poly_rgba((H, W), [
        (306, 224), (406, 206), (408, 222), (382, 238), (344, 248), (312, 244),
    ], (78, 86, 98, 255))
    horn_head = alpha_under(horn_head, throat_cap)

    # Subtle small dark-slate backing at bell chain attachment (x=232..264, y=214..232)
    bell_mount = draw_poly_rgba((H, W), [(234, 214), (264, 210), (262, 225), (234, 232)], (92, 82, 64, 255))
    horn_head = alpha_under(horn_head, bell_mount)
    save_part(meta, 'horn_head', horn_head)

    # ── 6. HORN GLOW (subtle additive warm-cream acoustic resonance inside foghorn bell mouth!) ─
    hg = Image.new('RGBA', (210, 310), (0, 0, 0, 0))
    hgd = ImageDraw.Draw(hg)
    for sc_r, al_v, col in [
        (1.0, 48, (242, 198, 112)),
        (0.78, 95, (252, 224, 152)),
        (0.54, 165, (255, 244, 196)),
    ]:
        cx_, cy_ = 112, 155
        pts_o = [
            (cx_ + math.cos(math.pi / 8 + k * math.tau / 8) * 86 * sc_r,
             cy_ + math.sin(math.pi / 8 + k * math.tau / 8) * 124 * sc_r)
            for k in range(8)
        ]
        hgd.polygon(pts_o, fill=col + (al_v,))
    hg = hg.filter(ImageFilter.GaussianBlur(radius=9.0))
    save_part(meta, 'horn_glow', np.array(hg, dtype=np.uint8), x_off=18, y_off=14)

    # ── 7. WHISTLE PIPES (two tiny rear brass steam pipes behind right collar, x=420..478, y=290..366) ─
    m_pipes = poly_mask([
        (422, 294), (456, 288), (484, 326), (464, 368), (420, 354),
    ]) * is_brass.astype(np.float32)
    whistle_pipes = extract_layer(src, m_pipes)
    # Extend pipe cylinders diagonally down-left behind coat collar!
    p1 = draw_poly_rgba((H, W), [(412, 336), (434, 304), (448, 314), (426, 350)], (134, 108, 62, 255))
    p2 = draw_poly_rgba((H, W), [(424, 352), (452, 328), (466, 342), (436, 368)], (124, 98, 56, 255))
    whistle_pipes = alpha_under(whistle_pipes, p1)
    whistle_pipes = alpha_under(whistle_pipes, p2)
    save_part(meta, 'whistle_pipes', whistle_pipes)

    # ── 8. ARTICULATED IRON MALLET ARM: arm_upper, arm_fore, bell_mallet ──────────────────────
    # Check exact left vertical edge of coat_torso: runs along x=272 at y=366 -> x=274 at y=530 -> x=270 at y=704
    m_arm_u = poly_mask([
        (264, 396), (282, 396), (280, 480), (272, 524), (242, 514), (256, 444),
    ])
    # Trim right side strictly clear of burgundy/teal coat seam (x=278 gives seamless 1px overlap behind coat lapel!)
    m_coat_edge = poly_mask([
        (278, 360), (476, 360), (476, 740), (274, 720), (278, 520),
    ])
    arm_upper = extract_layer(src, m_arm_u * (1.0 - m_coat_edge))
    # Extend shoulder socket up-right inside frockcoat + rounded elbow ball (254, 513)!
    sh_in = draw_poly_rgba((H, W), [(266, 404), (298, 394), (302, 434), (270, 468)], (92, 92, 98, 255))
    elb_b = draw_ellipse_rgba((H, W), (241, 499, 268, 526), (52, 54, 60, 255))
    arm_upper = alpha_under(arm_upper, elb_b)
    arm_upper = alpha_under(arm_upper, sh_in)
    save_part(meta, 'arm_upper', arm_upper)

    # arm_fore: iron forearm tube from elbow (254, 514) down-left to wrist (168, 608)
    m_arm_f = poly_mask([
        (242, 508), (268, 526), (176, 622), (156, 602),
    ])
    arm_fore = extract_layer(src, m_arm_f)
    elb_c = draw_ellipse_rgba((H, W), (244, 504, 266, 526), (76, 78, 84, 255))
    wri_c = draw_ellipse_rgba((H, W), (158, 598, 178, 618), (64, 66, 72, 255))
    arm_fore = alpha_under(arm_fore, elb_c)
    arm_fore = alpha_under(arm_fore, wri_c)
    save_part(meta, 'arm_fore', arm_fore)

    # bell_mallet: thin wood/bronze shaft + cylindrical brass bell-striker head (x=76..176, y=598..708)
    m_mal = poly_mask([
        (166, 600), (176, 614), (144, 650), (146, 686), (114, 708),
        (76, 692), (76, 646), (114, 628),
    ])
    bell_mallet = extract_layer(src, m_mal)
    # Slight handle overlap tucked into iron forearm cuff at (168, 608) so wrist twist never gaps!
    mal_in = draw_poly_rgba((H, W), [(158, 614), (178, 594), (186, 602), (166, 622)], (96, 78, 52, 255))
    bell_mallet = alpha_under(bell_mallet, mal_in)
    save_part(meta, 'bell_mallet', bell_mallet)

    # ── 9. COAT TORSO (faceted slate-teal officer frockcoat prism + burgundy panel + gold frogs) ─
    # Left lapel trimmed strictly at x=277 so zero stray grey sleeve spike remains when arm swings up!
    m_coat = poly_mask([
        (300, 294), (318, 314), (332, 336), (346, 312), (402, 300),
        (424, 282), (434, 318), (470, 360), (438, 522), (476, 738),
        (414, 720), (382, 694), (324, 646), (268, 712), (277, 526),
        (277, 364), (300, 336),
    ]) * (1.0 - m_pipes)
    coat_torso = extract_layer(src, m_coat)
    save_part(meta, 'coat_torso', coat_torso)

    # Tiny dark collar interior backing drawn strictly BEHIND bellows_neck so extreme stretches never open sky!
    collar_inner = draw_poly_rgba((H, W), [
        (304, 296), (420, 286), (422, 332), (306, 336),
    ], (38, 34, 36, 255))
    save_part(meta, 'collar_inner', collar_inner)

    # ── 10. JEWEL GLOW (additive warm pale-yellow glow on tiny collar jewel cx=327.6, cy=357.4) ──
    jg = Image.new('RGBA', (92, 92), (0, 0, 0, 0))
    jgd = ImageDraw.Draw(jg)
    for rr, al_v, col in [
        (36, 52, (255, 236, 130)),
        (24, 110, (255, 244, 158)),
        (14, 195, (255, 252, 196)),
        (8, 248, (255, 254, 224)),
    ]:
        jgd.ellipse([46 - rr, 46 - rr, 46 + rr, 46 + rr], fill=col + (al_v,))
    jg = jg.filter(ImageFilter.GaussianBlur(radius=3.5))
    save_part(meta, 'jewel_glow', np.array(jg, dtype=np.uint8), x_off=int(round(327.6 - 46)), y_off=int(round(357.4 - 46)))

    # ── 11. STALK LEG (tapered brass mono-stalk, x=308..424, y=652..868) ──────────────────────
    is_pure_brass_leg = ((r_ch - b_ch) > 18.0) & ((r_ch - g_ch) < 38.0)
    m_stalk = poly_mask([
        (324, 650), (384, 650), (378, 804), (424, 850), (402, 868), (310, 846), (344, 816), (340, 720),
    ]) * is_pure_brass_leg.astype(np.float32) * (1.0 - m_coat)
    st_u8 = cv2.morphologyEx((m_stalk > 0.5).astype(np.uint8), cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
    stalk_leg = extract_layer(src, (st_u8 > 0).astype(np.float32))
    st_top = draw_poly_rgba((H, W), [(328, 622), (378, 622), (374, 696), (336, 696)], (126, 98, 52, 255))
    stalk_leg = alpha_under(stalk_leg, st_top)
    save_part(meta, 'stalk_leg', stalk_leg)

    # Dark burgundy rear frockcoat inner lining behind stalk_leg (preserves exact source shadow triangle!)
    m_coat_back = poly_mask([(268, 712), (324, 646), (390, 698), (344, 706), (272, 714)]) * (1.0 - m_coat) * (1.0 - (st_u8 > 0).astype(np.float32))
    coat_lining = extract_layer(src, m_coat_back)
    # Composite coat_lining seamlessly inside stalk_leg? Better: attach strictly behind stalk_leg via collar_inner/coat_torso!
    # Also note: coat_torso left edge trimmed at x=277 so extend arm_upper right side to x=286 tucked cleanly behind lapel
    # (Done via sh_in below). Keep dark burgundy coat back hem directly on coat_lining behind stalk_leg:
    save_part(meta, 'coat_lining', coat_lining)

    # ── 12. SKIDS BASE (twin dark-slate ski skids — INPAINTED across brass foot crossbars!) ───
    st_dil = cv2.dilate(st_u8, np.ones((7, 7), np.uint8))
    m_skids = poly_mask([
        (220, 834), (478, 820), (478, 908), (220, 908),
    ]) * (1.0 - (st_dil > 0).astype(np.float32))
    # Strip any stray thin warm-brass crossbar pixel bridging between the two dark-slate runners!
    m_skids[824:872, 302:428] *= ((r_ch[824:872, 302:428] - b_ch[824:872, 302:428]) < 10.0).astype(np.float32)
    skids_base = extract_layer(src, m_skids)
    # INPAINT rear & front dark-slate ski bars beneath stalk_leg's splayed brass foot so rocking never leaves holes!
    sk_bg = np.zeros((H, W, 4), dtype=np.uint8)
    sk_bg = alpha_over(sk_bg, draw_poly_rgba((H, W), [
        (268, 856), (398, 822), (404, 838), (274, 874),
    ], (62, 68, 80, 255)))
    sk_bg = alpha_over(sk_bg, draw_poly_rgba((H, W), [
        (352, 878), (464, 842), (470, 858), (358, 896),
    ], (58, 64, 76, 255)))
    add_grain(sk_bg, seed=51, amp=2.8)
    skids_base = alpha_under(skids_base, sk_bg)
    save_part(meta, 'skids_base', skids_base)

    # ── 13. GROUND SHADOW (soft dark matte-gouache ellipse under twin ski skids) ──────────────
    gs_w, gs_h = 330, 92
    gs = Image.new('RGBA', (gs_w, gs_h), (0, 0, 0, 0))
    gd = ImageDraw.Draw(gs)
    gd.ellipse([16, 18, gs_w - 16, gs_h - 14], fill=(16, 20, 26, 108))
    gd.ellipse([54, 30, gs_w - 46, gs_h - 24], fill=(10, 14, 20, 118))
    gs = gs.filter(ImageFilter.GaussianBlur(radius=8.5))
    save_part(meta, 'ground_shadow', np.array(gs, dtype=np.uint8), x_off=184, y_off=832, keep_full=True)

    # ── 14. LINELESS MEGA CRIT MATTE-GOUACHE VFX (flat 2-3 tone polygons, ZERO black ink!) ───
    # A) sound_wave_a / b / c: 3 staggered OCTAGONAL curved flat matte-gouache warm-brass & cream acoustic wave rings!
    def make_oct_sound_wave(outer_rx: float, outer_ry: float, thick: float, col_out, col_in, add_chevrons: bool = False) -> np.ndarray:
        sw = int(round(outer_rx * 2 + 56))
        sh = int(round(outer_ry * 2 + 56))
        im = Image.new('RGBA', (sw * 2, sh * 2), (0, 0, 0, 0))
        cx_, cy_ = sw, sh
        def oct_p(rx, ry, rot=0.14):
            # Subtle 3/4 perspective tilt matching foghorn octagonal bell mouth!
            pts = []
            for k in range(8):
                ang = math.pi / 8.0 + k * math.tau / 8.0 + rot
                pts.append((cx_ + math.cos(ang) * rx * 2, cy_ + math.sin(ang) * ry * 2))
            return pts
        m_out = Image.new('L', (sw * 2, sh * 2), 0)
        ImageDraw.Draw(m_out).polygon(oct_p(outer_rx, outer_ry), fill=col_out[3])
        ImageDraw.Draw(m_out).polygon(oct_p(outer_rx - thick, outer_ry - thick * 1.15), fill=0)
        layer_o = Image.new('RGBA', (sw * 2, sh * 2), col_out[:3] + (255,))
        layer_o.putalpha(m_out)
        im.alpha_composite(layer_o)

        # Brighter crisp cream inner crescent bevel on the leading (left) half of the octagon!
        m_in = Image.new('L', (sw * 2, sh * 2), 0)
        ImageDraw.Draw(m_in).polygon(oct_p(outer_rx - thick * 0.22, outer_ry - thick * 0.25), fill=col_in[3])
        ImageDraw.Draw(m_in).polygon(oct_p(outer_rx - thick * 0.88, outer_ry - thick * 0.98), fill=0)
        layer_i = Image.new('RGBA', (sw * 2, sh * 2), col_in[:3] + (255,))
        layer_i.putalpha(m_in)
        im.alpha_composite(layer_i)

        if add_chevrons:
            d = ImageDraw.Draw(im)
            for ang in (math.pi * 0.78, math.pi, math.pi * 1.22):
                px = cx_ + math.cos(ang) * (outer_rx + 14) * 2
                py = cy_ + math.sin(ang) * (outer_ry + 12) * 2
                tx = math.cos(ang) * 18
                ty = math.sin(ang) * 18
                nx, ny = -math.sin(ang) * 12, math.cos(ang) * 12
                d.polygon([(px + tx, py + ty), (px - tx * 0.5 + nx, py - ty * 0.5 + ny), (px - tx * 0.5 - nx, py - ty * 0.5 - ny)], fill=col_in[:3] + (235,))
        return np.array(im.resize((sw, sh), Image.Resampling.LANCZOS), dtype=np.uint8)

    # Centered right at foghorn octagonal bell mouth (92, 168)
    swa = make_oct_sound_wave(62, 118, 16, (214, 174, 96, 225), (255, 246, 206, 248), add_chevrons=False)
    swb = make_oct_sound_wave(82, 152, 19, (226, 188, 108, 220), (255, 244, 198, 242), add_chevrons=True)
    swc = make_oct_sound_wave(102, 186, 21, (194, 156, 86, 205), (248, 232, 176, 232), add_chevrons=True)
    save_part(meta, 'sound_wave_a', swa, x_off=92 - swa.shape[1] // 2, y_off=168 - swa.shape[0] // 2)
    save_part(meta, 'sound_wave_b', swb, x_off=92 - swb.shape[1] // 2, y_off=168 - swb.shape[0] // 2)
    save_part(meta, 'sound_wave_c', swc, x_off=92 - swc.shape[1] // 2, y_off=168 - swc.shape[0] // 2)

    # B) bell_ring_a & bell_ring_b: crisp tiny pale-gold chime crescents popping around brass ship's bell!
    def make_bell_chime(flip: bool = False) -> np.ndarray:
        bw_, bh_ = 110, 140
        im = Image.new('RGBA', (bw_ * 2, bh_ * 2), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        c1 = [(78, 20), (42, 48), (28, 72), (42, 98), (78, 122), (56, 94), (48, 72), (56, 48)]
        c2 = [(46, 36), (18, 56), (10, 72), (18, 88), (46, 106), (32, 86), (26, 72), (32, 58)]
        star = [(82, 68), (94, 62), (90, 72), (96, 82), (82, 76)]
        if flip:
            c1 = [(bw_ - x, y) for x, y in c1]
            c2 = [(bw_ - x, y) for x, y in c2]
            star = [(bw_ - x, y) for x, y in star]
        d.polygon([(x * 2, y * 2) for x, y in c1], fill=(248, 222, 134, 245))
        d.polygon([(x * 2, y * 2) for x, y in c2], fill=(255, 248, 210, 250))
        d.polygon([(x * 2, y * 2) for x, y in star], fill=(255, 250, 220, 245))
        return np.array(im.resize((bw_, bh_), Image.Resampling.LANCZOS), dtype=np.uint8)

    save_part(meta, 'bell_ring_a', make_bell_chime(False), x_off=140, y_off=228)
    save_part(meta, 'bell_ring_b', make_bell_chime(True), x_off=246, y_off=228)

    # C) pipe_steam_a & pipe_steam_b: flat 2-tone cream matte-gouache whistle puffs from rear collar pipes!
    def make_steam_puff(seed: int) -> np.ndarray:
        rng = np.random.default_rng(seed)
        pw_, ph_ = 112, 112
        im = Image.new('RGBA', (pw_ * 2, ph_ * 2), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        p_out = [(16, 94), (24, 62), (50, 32), (82, 20), (98, 42), (88, 72), (56, 88)]
        p_in = [(26, 84), (36, 58), (58, 36), (78, 30), (84, 48), (68, 68)]
        wisp = [(84, 8), (104, 12), (96, 28)]
        jitter = lambda pts: [((x + rng.uniform(-3, 3)) * 2, (y + rng.uniform(-3, 3)) * 2) for x, y in pts]
        d.polygon(jitter(p_out), fill=(216, 212, 198, 215))
        d.polygon(jitter(p_in), fill=(248, 244, 228, 245))
        d.polygon(jitter(wisp), fill=(238, 234, 218, 200))
        return np.array(im.resize((pw_, ph_), Image.Resampling.LANCZOS), dtype=np.uint8)

    save_part(meta, 'pipe_steam_a', make_steam_puff(71), x_off=424, y_off=216)
    save_part(meta, 'pipe_steam_b', make_steam_puff(72), x_off=448, y_off=242)

    # D) slide_spark_a & slide_spark_b: crisp golden friction sparks trailing behind rear brass pulley!
    def make_slide_sparks(seed: int) -> np.ndarray:
        rng = np.random.default_rng(seed)
        sw, sh = 160, 100
        im = Image.new('RGBA', (sw * 2, sh * 2), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        for i in range(6):
            sx = rng.uniform(14, 82) * 2
            sy = rng.uniform(14, 80) * 2
            ln = rng.uniform(26, 62) * 2
            ang = rng.uniform(-0.36, 0.24)
            th = rng.uniform(3.5, 6.2) * 2
            px, py = -math.sin(ang), math.cos(ang)
            pts = [
                (sx, sy),
                (sx + math.cos(ang) * ln * 0.4 + px * th, sy + math.sin(ang) * ln * 0.4 + py * th),
                (sx + math.cos(ang) * ln, sy + math.sin(ang) * ln),
                (sx + math.cos(ang) * ln * 0.4 - px * th, sy + math.sin(ang) * ln * 0.4 - py * th),
            ]
            col = (255, 244, 182, 255) if i % 2 == 0 else (240, 186, 82, 242)
            d.polygon(pts, fill=col)
        return np.array(im.resize((sw, sh), Image.Resampling.LANCZOS), dtype=np.uint8)

    save_part(meta, 'slide_spark_a', make_slide_sparks(81), x_off=444, y_off=88)
    save_part(meta, 'slide_spark_b', make_slide_sparks(82), x_off=450, y_off=94)

    # E) land_dust_l & land_dust_r: flat 2-tone matte-gouache warm deck dust puffs (ski-brake skid & horn crash!)
    def make_dust_puff(flip: bool = False) -> np.ndarray:
        dw, dh = 188, 92
        im = Image.new('RGBA', (dw * 2, dh * 2), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        base_poly = [(16, 80), (44, 46), (88, 32), (132, 42), (176, 68), (166, 84), (24, 86)]
        hi_poly = [(32, 70), (58, 44), (96, 36), (128, 50), (106, 66), (48, 72)]
        chip = [(6, 58), (22, 48), (26, 62)]
        if flip:
            base_poly = [(dw - x, y) for x, y in base_poly]
            hi_poly = [(dw - x, y) for x, y in hi_poly]
            chip = [(dw - x, y) for x, y in chip]
        d.polygon([(x * 2, y * 2) for x, y in base_poly], fill=(172, 152, 124, 218))
        d.polygon([(x * 2, y * 2) for x, y in hi_poly], fill=(218, 202, 172, 236))
        d.polygon([(x * 2, y * 2) for x, y in chip], fill=(208, 192, 160, 198))
        return np.array(im.resize((dw, dh), Image.Resampling.LANCZOS), dtype=np.uint8)

    save_part(meta, 'land_dust_l', make_dust_puff(False), x_off=148, y_off=822)
    save_part(meta, 'land_dust_r', make_dust_puff(True), x_off=332, y_off=822)

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Saved {len(meta)} parts to {PARTS}')

    # ── Render cut contact sheet & rest-pose reconstruction check ──────────────────────────────
    order_vis = [
        'whistle_pipes', 'coat_lining', 'skids_base', 'stalk_leg',
        'arm_upper', 'collar_inner', 'bellows_neck', 'coat_torso',
        'trolley_arm_back', 'trolley_hook_tip', 'trolley_wheel', 'trolley_arm',
        'bell_clapper', 'ship_bell', 'horn_head', 'bosun_cap',
        'bell_mallet', 'arm_fore',
    ]
    recon = np.zeros((H, W, 4), dtype=np.uint8)
    for n in order_vis:
        im = np.array(Image.open(PARTS / f'{n}.png').convert('RGBA'))
        mx, my, mw, mh = meta[n]['x'], meta[n]['y'], meta[n]['w'], meta[n]['h']
        if n == 'trolley_wheel':
            nw = max(1, int(round(mw * 0.90)))
            im = np.array(Image.fromarray(im).resize((nw, mh), Image.Resampling.LANCZOS))
            mx = int(round(444 - nw / 2))
            mw = nw
        x0, y0 = max(0, mx), max(0, my)
        x1, y1 = min(W, mx + mw), min(H, my + mh)
        if x1 > x0 and y1 > y0:
            recon[y0:y1, x0:x1] = alpha_over(recon[y0:y1, x0:x1], im[y0 - my:y1 - my, x0 - mx:x1 - mx])

    def _pm(arr):
        aa = arr[..., 3:4].astype(np.float32) / 255.0
        return arr[..., :3].astype(np.float32) * aa

    diff = np.abs(_pm(recon) - _pm(src))
    mae = float(diff.mean())
    mae_op = float(diff[src[..., 3] > 128].mean())
    print(f'Rest reconstruction MAE vs cleaned source: all={mae:.3f}, opaque={mae_op:.3f}')

    sw_t, sh_t = W // 2, H // 2
    comp = Image.new('RGB', (sw_t * 3, sh_t + 28), (24, 26, 32))
    cd = ImageDraw.Draw(comp)
    bg_t = Image.new('RGBA', (W, H), (44, 48, 58, 255))
    for idx, (lbl, im_arr) in enumerate([
        ('CLEANED SRC', src),
        (f'RECON (MAE={mae:.2f}, op={mae_op:.2f})', recon),
        ('DIFF x4 (+trolley_hook)', np.dstack([np.clip(diff * 4, 0, 255).astype(np.uint8), np.full((H, W), 255, np.uint8)])),
    ]):
        tile = bg_t.copy()
        tile.alpha_composite(Image.fromarray(im_arr, 'RGBA'))
        if idx in (1, 2):
            td = ImageDraw.Draw(tile)
            td.line([(424, 147), (464, 147)], fill=(255, 0, 220, 255), width=3)
            td.line([(444, 127), (444, 167)], fill=(255, 0, 220, 255), width=3)
        comp.paste(tile.convert('RGB').resize((sw_t, sh_t), Image.Resampling.LANCZOS), (idx * sw_t, 28))
        cd.text((idx * sw_t + 6, 8), lbl, fill=(248, 238, 210))
    comp.save(OUT / 'recon_check.png')

    names = list(meta.keys())
    cols = 6
    rows = int(math.ceil(len(names) / cols))
    TW, TH = 210, 210
    gal = Image.new('RGB', (cols * TW, rows * TH + 30), (22, 24, 30))
    gd = ImageDraw.Draw(gal)
    gd.text((10, 8), f'corsair_bosun_bot cut parts ({len(names)} total) + lineless matte-gouache VFX', fill=(248, 238, 210))
    for i, n in enumerate(names):
        ri, ci = divmod(i, cols)
        im = Image.open(PARTS / f'{n}.png').convert('RGBA')
        sc = min((TW - 18) / im.width, (TH - 34) / im.height)
        nw, nh = max(1, int(round(im.width * sc))), max(1, int(round(im.height * sc)))
        tile = Image.new('RGBA', (TW, TH), (36, 40, 50, 255))
        tarr = np.array(tile)
        ty, tx = np.mgrid[0:TH, 0:TW]
        tarr[((tx // 14) + (ty // 14)) % 2 == 0, :3] = [48, 52, 64]
        tile = Image.fromarray(tarr, 'RGBA')
        tile.alpha_composite(im.resize((nw, nh), Image.Resampling.LANCZOS), ((TW - nw) // 2, 24 + (TH - 28 - nh) // 2))
        x0, y0 = ci * TW, 30 + ri * TH
        gal.paste(tile.convert('RGB'), (x0, y0))
        gd.rectangle([x0, y0, x0 + TW - 1, y0 + TH - 1], outline=(78, 84, 98))
        gd.text((x0 + 6, y0 + 5), f'{n} ({im.width}x{im.height})', fill=(245, 236, 206))
    gal.save(OUT / 'parts_sheet.png')


if __name__ == '__main__':
    main()
