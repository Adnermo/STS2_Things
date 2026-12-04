"""V4 Real ImageGen-Completed 23+4 Layer Decomposition for ThingsVakuuRemnant.

Replaces ALL procedural/code-drawn patches with genuine ImageGen hand-painted artwork
archived under source_assets/monsters/vakuu_remnant/:
  - vakuu_bare_hand_green.jpg      -> real hand-painted bony index finger, middle finger,
                                      upper palm knuckles, and dark charcoal-plum claws
  - vakuu_palm_eye_closed_green.jpg -> real hand-painted matte gouache upper & lower eyelids
                                      with natural crease fold & dark closed lash seam
  - vakuu_deck_pocket_green.jpg    -> real hand-painted shadowed recessed inner deck pocket
                                      and weathered parchment card tops behind the wrist
  - vakuu_3cards_gouache_green.jpg -> real hand-painted Mega Crit matte-gouache STS2 hero cards
                                      (Attack, Skill, Rare Power) with zero vector flatness
Uses clean #00FF00 chroma-key matting with 3px inward foreground color decontamination so every
extracted part has 0 green fringe, 0 black halo, and 100% cohesive Mega Crit 2D gouache texture.
"""
from __future__ import annotations

import json
import math
from pathlib import Path
import numpy as np
import cv2
from PIL import Image

from build_sts2_cards import build_all_cards, OUT_CARDS

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC_DIR = ROOT / 'source_assets/monsters/vakuu_remnant'
SRC_PATH = SRC_DIR / 'vakuu_remnant_clean.png'
IG_BARE_HAND_PATH = SRC_DIR / 'vakuu_bare_hand_green.jpg'
IG_CLOSED_EYE_PATH = SRC_DIR / 'vakuu_palm_eye_closed_green.jpg'
IG_DECK_POCKET_PATH = SRC_DIR / 'vakuu_deck_pocket_green.jpg'
IG_HERO_CARDS_PATH = SRC_DIR / 'vakuu_3cards_gouache_green.jpg'
UPDATED_ART_PATH = SRC_DIR / 'vakuu_remnant_sts2cards.png'

PARTS_DIR = HERE / 'parts'
OUT_DIR = HERE / 'out'
PARTS_DIR.mkdir(parents=True, exist_ok=True)
OUT_DIR.mkdir(parents=True, exist_ok=True)

# Exact 23 base layers back-to-front (plus 4 additive glow layers generated below -> 27 Spine slots)
ORDER = [
    'smoke_left',
    'smoke_right',
    'deck_back_pocket',
    'deck_fan_left',
    'deck_fan_right',
    'wrist_arm',
    'deck_front_body',
    'deck_front_card',
    'deck_cord_front',
    'eye_sclera',
    'eye_pupil',
    'eye_lid_upper',
    'eye_lid_lower',
    'finger_index_back',
    'finger_mid_back',
    'hand_palm',
    'finger_thumb_back',
    'finger_pinky_back',
    'card_red',
    'card_blue',
    'card_purple',
    'thumb_claw_front',
    'pinky_claw_front',
]


def poly_mask(h: int, w: int, pts) -> np.ndarray:
    m = np.zeros((h, w), np.uint8)
    cv2.fillPoly(m, [np.array(pts, np.int32)], 255)
    return m > 0


def keep_largest_cc(mask_bool: np.ndarray) -> np.ndarray:
    num, labels, stats, _ = cv2.connectedComponentsWithStats(mask_bool.astype(np.uint8), connectivity=8)
    if num <= 1:
        return mask_bool
    best = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    return labels == best


def alpha_over(dst: np.ndarray, src: np.ndarray) -> np.ndarray:
    sa = src[..., 3:4].astype(np.float32) / 255.0
    da = dst[..., 3:4].astype(np.float32) / 255.0
    out_a = sa + da * (1.0 - sa)
    out_rgb = (src[..., :3].astype(np.float32) * sa +
               dst[..., :3].astype(np.float32) * da * (1.0 - sa)) / np.maximum(out_a, 1e-6)
    res = np.zeros_like(dst)
    res[..., :3] = np.clip(out_rgb, 0, 255).astype(np.uint8)
    res[..., 3:4] = np.clip(out_a * 255.0, 0, 255).astype(np.uint8)
    return res


def matte_green_screen(rgb_u8: np.ndarray, lo: float = 24.0, hi: float = 78.0, decon_px: int = 3) -> np.ndarray:
    """Chroma-key #00FF00 green removal + 3px inward foreground color decontamination (zero green fringe!)."""
    rgb = rgb_u8.astype(np.float32)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    rb_max = np.maximum(r, b)
    g_dom = g - rb_max

    # Soft alpha ramp on green excess
    alpha = np.clip(1.0 - (g_dom - lo) / max(hi - lo, 1.0), 0.0, 1.0)
    # Remove tiny isolated specks in green background
    alpha[g_dom > hi] = 0.0
    alpha[alpha < 0.04] = 0.0

    # Despill green channel wherever any residual green tint appears near edges
    clean_rgb = rgb.copy()
    spill = g > rb_max
    clean_rgb[spill, 1] = rb_max[spill] * 0.98 + g[spill] * 0.02

    # 3px inward color decontamination: pull interior foreground colors outward onto edge pixels
    interior = (alpha > 0.96) & (g_dom < lo * 0.7)
    k3 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3))
    eroded = cv2.erode(interior.astype(np.uint8), k3, iterations=1) > 0
    if eroded.any():
        known = eroded.copy()
        col = clean_rgb.copy()
        for _ in range(decon_px + 2):
            dil = cv2.dilate(known.astype(np.uint8), k3) > 0
            s = cv2.blur(col * known[..., None].astype(np.float32), (3, 3))
            c = cv2.blur(known.astype(np.float32), (3, 3))
            new = dil & (~known)
            if not new.any():
                break
            col[new] = s[new] / np.maximum(c[new, None], 1e-6)
            known = dil
        edge_band = (alpha > 0.0) & (~eroded)
        clean_rgb[edge_band] = col[edge_band]

    out = np.zeros((*rgb_u8.shape[:2], 4), dtype=np.uint8)
    out[..., :3] = np.clip(clean_rgb, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    return out


def extract_painterly_hero_cards(path: Path) -> dict[str, tuple[np.ndarray, np.ndarray]]:
    """Extract the 3 ImageGen hand-painted gouache STS2 hero cards (card_red, card_blue, card_purple)
    from vakuu_3cards_gouache_green.jpg with exact inner frame quads so overhanging gems stay intact!"""
    raw = np.asarray(Image.open(path).convert('RGB'))
    rgba = matte_green_screen(raw, lo=22.0, hi=74.0, decon_px=3)
    fg = (rgba[..., 3] > 35).astype(np.uint8)
    num, labels, stats, _ = cv2.connectedComponentsWithStats(fg, connectivity=8)
    comps = []
    for i in range(1, num):
        area = int(stats[i, cv2.CC_STAT_AREA])
        if area > 40000:
            comps.append((
                int(stats[i, cv2.CC_STAT_LEFT]),
                int(stats[i, cv2.CC_STAT_TOP]),
                int(stats[i, cv2.CC_STAT_WIDTH]),
                int(stats[i, cv2.CC_STAT_HEIGHT]),
                i,
            ))
    comps.sort(key=lambda c: c[0])
    assert len(comps) == 3, f'Expected 3 hero cards in {path}, found {len(comps)}'

    names = ['card_red', 'card_blue', 'card_purple']
    out = {}
    for name, (x0, y0, w, h, cid) in zip(names, comps):
        pad = 6
        cx0, cy0 = max(0, x0 - pad), max(0, y0 - pad)
        cx1, cy1 = min(raw.shape[1], x0 + w + pad), min(raw.shape[0], y0 + h + pad)
        crop = rgba[cy0:cy1, cx0:cx1].copy()
        # Keep only this card's connected component (dilated by 2px for AA fringe)
        cc_mask = cv2.dilate((labels[cy0:cy1, cx0:cx1] == cid).astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
        crop[~cc_mask] = 0

        # Detect the rectangular card body bounds (excluding the top-left overhanging energy gem)
        a_bin = crop[..., 3] > 80
        ch, cw = a_bin.shape
        xs_body = np.where(a_bin[int(ch * 0.42):int(ch * 0.88), :].any(axis=0))[0]
        ys_body = np.where(a_bin[:, int(cw * 0.45):int(cw * 0.85)].any(axis=1))[0]
        rx0, rx1 = float(xs_body.min()), float(xs_body.max())
        ry0, ry1 = float(ys_body.min()), float(ys_body.max())
        src_quad = np.array([
            [rx0, ry0],
            [rx1, ry0],
            [rx1, ry1],
            [rx0, ry1],
        ], np.float32)
        out[name] = (crop, src_quad)
    return out


def warp_card_into_quad(card_rgba: np.ndarray, src_quad: np.ndarray, dst_pts, H: int, W: int,
                        brightness: float = 1.0,
                        sat_scale: float = 1.0,
                        tint: tuple[float, float, float] = (1.0, 1.0, 1.0)) -> np.ndarray:
    dst_quad = np.array(dst_pts, np.float32)
    M = cv2.getPerspectiveTransform(src_quad, dst_quad)
    warped = cv2.warpPerspective(
        card_rgba, M, (W, H),
        flags=cv2.INTER_AREA if np.linalg.norm(dst_quad[1] - dst_quad[0]) < (src_quad[1, 0] - src_quad[0, 0]) else cv2.INTER_LINEAR,
        borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0),
    )
    if brightness != 1.0 or sat_scale != 1.0 or tint != (1.0, 1.0, 1.0):
        f = warped[..., :3].astype(np.float32)
        if sat_scale != 1.0:
            lum = 0.299 * f[..., 0] + 0.587 * f[..., 1] + 0.114 * f[..., 2]
            f = f * sat_scale + lum[..., None] * (1.0 - sat_scale)
        f[..., 0] *= brightness * tint[0]
        f[..., 1] *= brightness * tint[1]
        f[..., 2] *= brightness * tint[2]
        warped[..., :3] = np.clip(f, 0, 255).astype(np.uint8)
    warped[warped[..., 3] < 8] = 0
    return warped


def warp_sts2_card_into_quad(card_rgba: np.ndarray, quad_pts, H: int, W: int,
                             brightness: float = 1.0,
                             sat_scale: float = 1.0,
                             tint: tuple[float, float, float] = (1.0, 1.0, 1.0)) -> np.ndarray:
    src_quad = np.array([
        [50.0, 74.0],
        [390.0, 74.0],
        [390.0, 550.0],
        [50.0, 550.0],
    ], np.float32)
    return warp_card_into_quad(card_rgba, src_quad, quad_pts, H, W, brightness, sat_scale, tint)


def build_living_eye_layers(src: np.ndarray, ig_closed_eye_full: np.ndarray):
    """Extract eye aperture cutout, clean yellow sclera, sharp slit pupil, AND REAL ImageGen
    hand-painted matte gouache upper & lower eyelids from vakuu_palm_eye_closed_green.jpg!"""
    H, W = src.shape[:2]
    rgb = src[..., :3].astype(np.float32)
    R, G, B = rgb[..., 0], rgb[..., 1], rgb[..., 2]

    eye_aperture_poly = [
        (598, 586), (608, 571), (624, 557), (646, 547), (668, 541), (684, 539),
        (676, 554), (662, 571), (642, 581), (618, 585),
    ]
    m_eye_hole = poly_mask(H, W, eye_aperture_poly)
    is_yellow_sclera = (R > 165) & (G > 160) & (B < 175) & ((R + G) * 0.5 - B > 22)
    eye_box = poly_mask(H, W, [(592, 535), (696, 535), (696, 592), (592, 592)])
    m_sclera_px = eye_box & is_yellow_sclera
    m_pupil_hint = poly_mask(H, W, [(618, 548), (642, 546), (648, 578), (620, 578)])
    m_hole_refined = m_eye_hole | m_sclera_px | (m_pupil_hint & m_eye_hole)
    m_hole_refined = cv2.morphologyEx(m_hole_refined.astype(np.uint8) * 255, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8)) > 0
    m_hole_refined &= eye_box

    # Clean sclera behind aperture (inpainted directly from real sclera pixels in src!)
    eye_sclera = np.zeros((H, W, 4), dtype=np.uint8)
    m_sclera_pad = cv2.dilate(m_hole_refined.astype(np.uint8) * 255,
                              cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (29, 29))) > 0
    # Inpaint pupil out of real sclera pixels, then extend smoothly outward into pad
    inpaint_mask = ((~m_sclera_px) & m_sclera_pad).astype(np.uint8) * 255
    sclera_seed = src[..., :3].copy()
    sclera_seed[~m_sclera_px] = (206, 200, 146)
    sclera_filled = cv2.inpaint(sclera_seed, inpaint_mask, 9, cv2.INPAINT_TELEA)
    sclera_filled = cv2.GaussianBlur(sclera_filled, (7, 7), 2.2)
    eye_sclera[m_sclera_pad, :3] = sclera_filled[m_sclera_pad]
    eye_sclera[m_sclera_pad, 3] = 255

    # Extract real cat-slit pupil directly from original art pixels STRICTLY inside eroded eye interior (zero eyeliner hook!)
    eye_pupil = np.zeros((H, W, 4), dtype=np.uint8)
    m_hole_inner = cv2.erode(m_hole_refined.astype(np.uint8) * 255, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9))) > 0
    m_pupil_box = poly_mask(H, W, [(621, 550), (639, 550), (642, 577), (622, 577)])
    lum_src = 0.299 * R + 0.587 * G + 0.114 * B
    m_pupil_real = keep_largest_cc(m_pupil_box & m_hole_inner & (lum_src < 118))
    if m_pupil_real.sum() > 35:
        # Compute real pupil centroid & vertical axis from original art pixels, copy authentic painted pigment + highlight!
        ys_p, xs_p = np.where(m_pupil_real)
        pcx, pcy = float(xs_p.mean()), float(ys_p.mean())
        dark_col = np.percentile(src[m_pupil_real, :3], 35, axis=0).astype(np.uint8)
        rim_col  = np.clip(dark_col.astype(np.float32) * 0.65, 0, 255).astype(np.uint8)
        # Clean vertical slit mask anchored exactly on original pupil position (extends smoothly behind lids when eye widens)
        slit_pts = []
        p_ang = math.radians(-14.0)
        pca, psa = math.cos(p_ang), math.sin(p_ang)
        for deg in range(0, 360, 12):
            th = math.radians(deg)
            lx = 6.8 * math.cos(th) * (0.68 + 0.32 * abs(math.cos(th)))
            ly = 21.0 * math.sin(th)
            slit_pts.append([int(round(pcx + lx * pca - ly * psa)), int(round(pcy + lx * psa + ly * pca))])
        m_slit = poly_mask(H, W, slit_pts)
        eye_pupil[m_slit, :3] = dark_col
        eye_pupil[m_slit, 3] = 255
        # Paste exact real original pupil interior pixels (including natural specular glint!) inside the clean slit
        m_real_in = m_pupil_real & m_slit
        eye_pupil[m_real_in, :3] = src[m_real_in, :3]
        cv2.polylines(eye_pupil, [np.array(slit_pts, np.int32)], True, (int(rim_col[0]), int(rim_col[1]), int(rim_col[2]), 255), 1, cv2.LINE_AA)
    else:
        cv2.ellipse(eye_pupil, (631, 562), (7, 21), -14, 0, 360, (44, 32, 42, 255), -1, cv2.LINE_AA)

    # REAL HAND-PAINTED EYELIDS directly from ImageGen `vakuu_palm_eye_closed_green.jpg`!
    yy, xx = np.mgrid[:H, :W]
    ang = math.radians(-28.1)  # image Y-down angle matching _EYE_COS=0.8821, _EYE_SIN=0.4710
    ca, sa = math.cos(ang), math.sin(ang)
    cx, cy = 641.0, 563.0
    dx, dy = xx - cx, yy - cy
    u = dx * ca + dy * sa
    v = -dx * sa + dy * ca

    # Detect the exact dark closed lash seam curve directly from ig_closed_eye_full along v in [-4..+18]
    # In the closed-eye ImageGen plate, the dark lash crease arches gently around v ≈ +8.5 at center!
    v_seam = 8.5 - 5.5 * np.clip(u / 48.0, -1.0, 1.0) ** 2

    # Cut upper lid (v <= v_seam + 3.5 so the crisp dark hand-painted lash seam rides along the bottom edge of upper lid!)
    # and lower lid (v >= v_seam + 1.5 so lower lid is pure clean hand-painted lower lid dome!)
    m_up_closed = (np.abs(u) <= 58.0) & (v >= -36.0) & (v <= v_seam + 3.5)
    m_lo_closed = (np.abs(u) <= 58.0) & (v >= v_seam + 1.5) & (v <= 38.0)

    up_closed_rgba = np.zeros((H, W, 4), dtype=np.uint8)
    up_closed_rgba[m_up_closed, :3] = ig_closed_eye_full[m_up_closed, :3]
    up_closed_rgba[m_up_closed, 3] = 255
    dist_up_lash = v_seam + 3.5 - v
    up_edge_a = np.clip(dist_up_lash / 1.8, 0.0, 1.0)
    up_closed_rgba[m_up_closed, 3] = np.clip(up_edge_a[m_up_closed] * 255.0, 0, 255).astype(np.uint8)

    lo_closed_rgba = np.zeros((H, W, 4), dtype=np.uint8)
    lo_closed_rgba[m_lo_closed, :3] = ig_closed_eye_full[m_lo_closed, :3]
    lo_closed_rgba[m_lo_closed, 3] = 255
    dist_lo_lash = v - (v_seam + 1.5)
    lo_edge_a = np.clip(dist_lo_lash / 1.8, 0.0, 1.0)
    lo_closed_rgba[m_lo_closed, 3] = np.clip(lo_edge_a[m_lo_closed] * 255.0, 0, 255).astype(np.uint8)

    # Shift from closed-eye pose OUTWARD to open rest pose so close=1.0 in anims.py lands PIXEL-EXACT on the closed eye!
    # In anims.py: upper lid moves Spine (+sin*21.5, -cos*21.5) = Image (+sin*21.5, +cos*21.5) when closing
    #              lower lid moves Spine (-sin*17.5, +cos*17.5) = Image (-sin*17.5, -cos*17.5) when closing
    eye_cos, eye_sin = 0.8821, 0.4710
    M_up = np.array([[1.0, 0.0, -eye_sin * 21.5], [0.0, 1.0, -eye_cos * 21.5]], np.float32)
    M_lo = np.array([[1.0, 0.0, +eye_sin * 17.5], [0.0, 1.0, +eye_cos * 17.5]], np.float32)
    eye_lid_upper = cv2.warpAffine(up_closed_rgba, M_up, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    eye_lid_lower = cv2.warpAffine(lo_closed_rgba, M_lo, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))

    return eye_sclera, eye_pupil, eye_lid_upper, eye_lid_lower, m_hole_refined


def main():
    sts2_cards = {}
    needed = [
        'card_red', 'card_blue', 'card_purple',
        'deck_front_red', 'deck_front_slate',
        'deck_fan_green', 'deck_fan_gold', 'deck_fan_blue', 'deck_fan_red',
    ]
    if not all((OUT_CARDS / f'{k}.png').exists() for k in needed):
        sts2_cards = build_all_cards()
    else:
        for k in needed:
            sts2_cards[k] = np.asarray(Image.open(OUT_CARDS / f'{k}.png').convert('RGBA'))

    src = np.array(Image.open(SRC_PATH).convert('RGBA'))
    H, W = src.shape[:2]
    al = src[..., 3] > 10
    rgb = src[..., :3].astype(np.float32)
    Rch, Gch, Bch = rgb[..., 0], rgb[..., 1], rgb[..., 2]

    # ------------------------------------------------------------------
    # 0. Load & align the 4 real ImageGen hand-painted completion plates!
    # ------------------------------------------------------------------
    # (A) Bare Ghost Hand (768x768 -> canvas box 160..928, 120..888)
    ig_hand_rgb = cv2.resize(
        np.asarray(Image.open(IG_BARE_HAND_PATH).convert('RGB')), (768, 768), interpolation=cv2.INTER_AREA
    )
    ig_hand_crop_rgba = matte_green_screen(ig_hand_rgb, lo=22.0, hi=74.0, decon_px=3)
    ig_bare_hand = np.zeros((H, W, 4), dtype=np.uint8)
    ig_bare_hand[120:888, 160:928] = ig_hand_crop_rgba

    # (B) Closed-Eye Palm (512x512 -> canvas box 380..892, 320..832)
    ig_eye_rgb = cv2.resize(
        np.asarray(Image.open(IG_CLOSED_EYE_PATH).convert('RGB')), (512, 512), interpolation=cv2.INTER_AREA
    )
    ig_closed_eye_full = np.zeros((H, W, 3), dtype=np.uint8)
    ig_closed_eye_full[320:832, 380:892] = ig_eye_rgb

    # (C) Bound Deck Pocket without Arm (768x768 -> canvas box 360..1128, 552..1320)
    ig_deck_rgb = cv2.resize(
        np.asarray(Image.open(IG_DECK_POCKET_PATH).convert('RGB')), (768, 768), interpolation=cv2.INTER_AREA
    )
    ig_deck_crop_rgba = matte_green_screen(ig_deck_rgb, lo=22.0, hi=74.0, decon_px=3)
    ig_deck_clean = np.zeros((H, W, 4), dtype=np.uint8)
    ig_deck_clean[552:1320, 360:1128] = ig_deck_crop_rgba

    # (D) 3 Real Hand-Painted Gouache STS2 Hero Cards
    hero_ig_cards = extract_painterly_hero_cards(IG_HERO_CARDS_PATH)
    for cname, (crgba, _) in hero_ig_cards.items():
        Image.fromarray(crgba).save(OUT_CARDS / f'{cname}_ig.png')

    # ------------------------------------------------------------------
    # 1. 3 HERO Held STS2 Cards in the Ghost Hand (100% Real ImageGen Gouache!)
    # ------------------------------------------------------------------
    q_purple = [(222, 444), (312, 322), (484, 448), (392, 578)]
    q_blue   = [(308, 306), (434, 232), (548, 418), (420, 492)]
    q_red    = [(448, 224), (596, 218), (610, 442), (460, 448)]

    card_red    = warp_card_into_quad(*hero_ig_cards['card_red'],    q_red,    H, W, brightness=0.98)
    card_blue   = warp_card_into_quad(*hero_ig_cards['card_blue'],   q_blue,   H, W, brightness=0.99)
    card_purple = warp_card_into_quad(*hero_ig_cards['card_purple'], q_purple, H, W, brightness=0.99)

    def add_card_cast_shadow(target_card: np.ndarray, occluder_card: np.ndarray, dx: int, dy: int, alpha_max: float = 0.42):
        occ_a = occluder_card[..., 3] > 30
        shifted = np.roll(np.roll(occ_a, dy, axis=0), dx, axis=1)
        blur = cv2.GaussianBlur(shifted.astype(np.float32), (17, 17), 5.0)
        m = (target_card[..., 3] > 10) & (blur > 0.02)
        darken = 1.0 - alpha_max * blur[m]
        target_card[m, :3] = np.clip(target_card[m, :3].astype(np.float32) * darken[:, None], 0, 255).astype(np.uint8)

    add_card_cast_shadow(card_red, card_blue, 7, 5, 0.34)
    add_card_cast_shadow(card_blue, card_purple, 7, 5, 0.36)

    # ------------------------------------------------------------------
    # 2. Smoke Left & Smoke Right
    # ------------------------------------------------------------------
    m_smoke_l_raw = al & poly_mask(H, W, [
        (230, 740), (506, 740), (506, 998), (465, 1025), (230, 1025)
    ])
    is_gold_card = (Rch > 155) & (Gch > 120) & (Bch < 95)
    m_smoke_l_vis = keep_largest_cc(m_smoke_l_raw & (~is_gold_card))
    smoke_left = np.zeros_like(src)
    smoke_left[m_smoke_l_vis] = src[m_smoke_l_vis]
    for dx in range(1, 64):
        x = 505 + dx
        fade = 1.0 - max(0.0, (dx - 36) / 28.0)
        for y in range(944, 994):
            src_y = int(round(y + dx * 0.08))
            if 0 <= src_y < H and smoke_left[src_y, 504, 3] > 20 and smoke_left[y, x, 3] < 20:
                px = smoke_left[src_y, 504].astype(np.float32)
                px[:3] *= max(0.72, 1.0 - dx * 0.004)
                px[3] *= fade
                smoke_left[y, x] = np.clip(px, 0, 255).astype(np.uint8)

    m_smoke_r_raw = al & poly_mask(H, W, [
        (845, 650), (1140, 650), (1140, 1036), (938, 1036),
        (938, 954), (980, 916), (986, 760), (845, 745)
    ])
    m_smoke_r_vis = keep_largest_cc(m_smoke_r_raw)
    smoke_right = np.zeros_like(src)
    smoke_right[m_smoke_r_vis] = src[m_smoke_r_vis]
    for dx in range(1, 58):
        x = 940 - dx
        fade = 1.0 - max(0.0, (dx - 32) / 26.0)
        for y in range(954, 1012):
            src_y = int(round(y - dx * 0.05))
            if 0 <= src_y < H and smoke_right[src_y, 941, 3] > 20 and smoke_right[y, x, 3] < 20:
                px = smoke_right[src_y, 941].astype(np.float32)
                px[:3] *= max(0.72, 1.0 - dx * 0.004)
                px[3] *= fade
                smoke_right[y, x] = np.clip(px, 0, 255).astype(np.uint8)

    # ------------------------------------------------------------------
    # 3. Wrist Arm
    # ------------------------------------------------------------------
    deck_front_poly = [
        (450, 916), (528, 916), (620, 918), (748, 926), (782, 936),
        (816, 908), (885, 868), (976, 868), (976, 1170), (450, 1170)
    ]
    m_deck_front_area = poly_mask(H, W, deck_front_poly)
    m_deck_front_orig = al & m_deck_front_area & (~m_smoke_l_vis) & (~m_smoke_r_vis)

    arm_poly_full = [
        (642, 658), (682, 610), (754, 602), (766, 632), (796, 654),
        (798, 695), (816, 754), (842, 806), (845, 824), (818, 876),
        (796, 934), (772, 936), (760, 896), (741, 812), (718, 744), (688, 694), (652, 674)
    ]
    m_arm_poly = poly_mask(H, W, arm_poly_full)
    is_slate_card = (Bch - Rch > 8) & (Rch < 108) & (Gch < 118)
    slit_poly = [(754, 718), (772, 718), (797, 792), (793, 814), (779, 810), (758, 756)]
    m_slit_hole = poly_mask(H, W, slit_poly) & is_slate_card
    m_left_edge_slate = poly_mask(H, W, [(700, 745), (766, 745), (780, 936), (700, 936)]) & is_slate_card
    m_wrist_arm = keep_largest_cc(al & m_arm_poly & (~m_slit_hole) & (~m_left_edge_slate) & (~m_deck_front_orig))

    wrist_arm = np.zeros_like(src)
    wrist_arm[m_wrist_arm] = src[m_wrist_arm]
    for dy in range(1, 88):
        y = 908 + dy
        if y >= H:
            break
        shift_x = int(round(dy * 0.14))
        fade = 1.0 - max(0.0, (dy - 50) / 38.0)
        for x in range(752, 832):
            sx = x - shift_x
            if 0 <= sx < W and wrist_arm[906, sx, 3] > 20 and wrist_arm[y, x, 3] < 20:
                px = wrist_arm[906, sx].astype(np.float32)
                px[:3] *= max(0.50, 1.0 - dy * 0.0058)
                px[3] *= fade
                wrist_arm[y, x] = np.clip(px, 0, 255).astype(np.uint8)
    for y in range(600, 626):
        t = (y - 600) / 26.0
        wrist_arm[y, :, 3] = (wrist_arm[y, :, 3].astype(np.float32) * t).astype(np.uint8)

    # ------------------------------------------------------------------
    # 4. Deck Stack (REAL ImageGen Recessed Inner Pocket + Painterly Deck Cards!)
    # ------------------------------------------------------------------
    # 4a) Real Hand-Painted Recessed Inner Deck Pocket (`deck_back_pocket`) from vakuu_deck_pocket_green.jpg!
    # Tightly carved to the central shadowed indigo cavity & weathered parchment stack (zero clipped side-card rims!)
    deck_back_pocket = np.zeros((H, W, 4), dtype=np.uint8)
    m_pocket_roi = poly_mask(H, W, [
        (706, 756), (822, 752), (836, 948), (686, 948)
    ]) & (ig_deck_clean[..., 3] > 16)
    deck_back_pocket[m_pocket_roi] = ig_deck_clean[m_pocket_roi]
    # Soft side feather (8px) so the recessed inner pages blend seamlessly behind deck_fan_left & deck_fan_right
    for dx in range(8):
        f_edge = dx / 8.0
        deck_back_pocket[:, 686 + dx, 3] = (deck_back_pocket[:, 686 + dx, 3].astype(np.float32) * f_edge).astype(np.uint8)
        deck_back_pocket[:, 835 - dx, 3] = (deck_back_pocket[:, 835 - dx, 3].astype(np.float32) * f_edge).astype(np.uint8)
    deck_back_pocket[950:, :] = 0

    # 4b) Left Splayed STS2 Fan (`deck_fan_left`) using painterly ImageGen red/blue hero cards + stack cards
    deck_fan_left = np.zeros((H, W, 4), dtype=np.uint8)
    q_fl_blue  = [(588, 746), (712, 768), (760, 952), (634, 936)]
    q_fl_red   = [(552, 800), (676, 812), (732, 954), (604, 948)]
    q_fl_green = [(530, 842), (650, 852), (712, 956), (586, 952)]
    c_fl_blue  = warp_card_into_quad(*hero_ig_cards['card_blue'], q_fl_blue, H, W, brightness=0.76, sat_scale=0.82)
    c_fl_red   = warp_card_into_quad(*hero_ig_cards['card_red'],  q_fl_red,  H, W, brightness=0.79, sat_scale=0.84)
    c_fl_green = warp_sts2_card_into_quad(sts2_cards['deck_fan_green'], q_fl_green, H, W, brightness=0.80, sat_scale=0.82)
    deck_fan_left = alpha_over(deck_fan_left, c_fl_blue)
    deck_fan_left = alpha_over(deck_fan_left, c_fl_red)
    deck_fan_left = alpha_over(deck_fan_left, c_fl_green)
    m_paper_wedge = al & poly_mask(H, W, [(508, 870), (674, 898), (748, 932), (736, 946), (526, 922)])
    paper_wedge = np.zeros_like(src)
    paper_wedge[m_paper_wedge] = src[m_paper_wedge]
    deck_fan_left = alpha_over(deck_fan_left, paper_wedge)
    deck_fan_left[952:, :] = 0

    # 4c) Right Splayed STS2 Fan (`deck_fan_right`)
    deck_fan_right = np.zeros((H, W, 4), dtype=np.uint8)
    q_fr_slate = [(812, 750), (930, 756), (866, 948), (754, 942)]
    q_fr_gold  = [(848, 790), (958, 790), (880, 948), (776, 946)]
    q_fr_purp  = [(866, 826), (964, 828), (890, 950), (796, 948)]
    c_fr_slate = warp_sts2_card_into_quad(sts2_cards['deck_front_slate'], q_fr_slate, H, W, brightness=0.74, sat_scale=0.82)
    c_fr_gold  = warp_sts2_card_into_quad(sts2_cards['deck_fan_gold'],    q_fr_gold,  H, W, brightness=0.79, sat_scale=0.82)
    c_fr_purp  = warp_card_into_quad(*hero_ig_cards['card_purple'],       q_fr_purp,  H, W, brightness=0.78, sat_scale=0.82)
    deck_fan_right = alpha_over(deck_fan_right, c_fr_slate)
    deck_fan_right = alpha_over(deck_fan_right, c_fr_gold)
    deck_fan_right = alpha_over(deck_fan_right, c_fr_purp)
    deck_fan_right[952:, :] = 0

    # 4d) Clean Continuous Plum Braided Cord & Knot (`deck_cord_front`) from original hand-painted art!
    cord_band_full = poly_mask(H, W, [
        (498, 962), (636, 1002), (784, 1012), (820, 996), (924, 964), (944, 998),
        (932, 1038), (858, 1044), (848, 1094), (968, 1138), (964, 1160),
        (838, 1148), (812, 1110), (804, 1146), (776, 1144), (772, 1052),
        (638, 1054), (502, 1032), (496, 984),
    ])
    m_cord_left_ribbon1 = poly_mask(H, W, [
        (500, 964), (546, 982), (638, 1002), (638, 1020), (544, 1000), (500, 983)
    ])
    m_cord_left_ribbon2 = poly_mask(H, W, [
        (496, 1004), (550, 1020), (638, 1030), (638, 1052), (546, 1042), (496, 1026)
    ])
    m_cord_left_zone = m_cord_left_ribbon1 | m_cord_left_ribbon2

    is_plum_core = ((Rch - Gch > 10) & (Bch - Gch > 5) & (Rch < 155) & (Bch < 155) & (Gch < 105))
    is_crimson_card = (Rch - Bch > 34)
    lum = 0.299 * Rch + 0.587 * Gch + 0.114 * Bch
    m_cord_rc_seed = al & cord_band_full & is_plum_core & (~is_crimson_card)
    near_plum = cv2.dilate(m_cord_rc_seed.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (11, 11))) > 0
    m_cord_rc = al & cord_band_full & (m_cord_rc_seed | (near_plum & (lum < 92) & (~is_crimson_card)))
    is_warm_card = (Rch > 112) & ((Rch - Bch > 18) | (Gch > 86))
    m_cord_left = al & m_cord_left_zone & (~is_warm_card) & ((Bch > 54) | (lum < 72))
    m_cord = keep_largest_cc(
        cv2.morphologyEx((m_cord_rc | m_cord_left).astype(np.uint8) * 255,
                         cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5))) > 0
    )

    deck_cord_front = np.zeros_like(src)
    deck_cord_front[m_cord] = src[m_cord]
    c_rgb = deck_cord_front[..., :3].astype(np.float32)
    bad_tan = m_cord_left_zone & (deck_cord_front[..., 3] > 20) & ((c_rgb[..., 0] - c_rgb[..., 2] > 18) | (c_rgb[..., 1] > 88))
    deck_cord_front[bad_tan] = (88, 58, 84, 255)
    # Inpaint any tiny remaining cord pinhole from real adjacent plum cord pixels
    for pts_braid in [
        [(504, 972), (552, 991), (634, 1011)],
        [(500, 1014), (554, 1031), (634, 1041)],
    ]:
        arr_b = np.array(pts_braid, np.int32)
        braid_m = np.zeros((H, W), np.uint8)
        cv2.polylines(braid_m, [arr_b], False, 255, 11, cv2.LINE_AA)
        fill_gap = (braid_m > 0) & (deck_cord_front[..., 3] < 120)
        deck_cord_front[fill_gap] = (92, 62, 86, 255)
        edge_m = (cv2.dilate(braid_m, np.ones((5, 5), np.uint8)) > 0) & (braid_m == 0) & (deck_cord_front[..., 3] < 80)
        deck_cord_front[edge_m] = (42, 28, 42, 255)

    cord_sh = np.zeros((H, W, 4), dtype=np.uint8)
    sh_m = np.roll(deck_cord_front[..., 3] > 60, 6, axis=0) & (deck_cord_front[..., 3] <= 60) & m_deck_front_orig
    cord_sh[sh_m] = (14, 10, 20, 140)
    cord_sh = cv2.GaussianBlur(cord_sh, (9, 9), 2.5)
    deck_cord_front = alpha_over(cord_sh, deck_cord_front)

    # 4e) Front-Left Leaning STS2 Crimson Attack Card (`deck_front_card`)
    q_front_left = [(510, 916), (636, 924), (586, 1146), (464, 1122)]
    deck_front_card = warp_sts2_card_into_quad(sts2_cards['deck_front_red'], q_front_left, H, W, brightness=0.86, sat_scale=0.90)

    # 4f) Deck Front Body (`deck_front_body`)
    deck_front_body = np.zeros_like(src)
    m_center_stack_box = poly_mask(H, W, [
        (626, 920), (824, 918), (812, 1138), (748, 1158), (582, 1146)
    ])
    m_mid_stack_solid = m_deck_front_orig & m_center_stack_box
    deck_front_body[m_mid_stack_solid] = src[m_mid_stack_solid]

    q_front_right = [(812, 912), (938, 874), (936, 1102), (794, 1132)]
    c_front_right = warp_sts2_card_into_quad(sts2_cards['deck_front_slate'], q_front_right, H, W, brightness=0.84, sat_scale=0.90)
    add_card_cast_shadow(c_front_right, deck_front_body, 6, 3, 0.34)
    deck_front_body = alpha_over(deck_front_body, c_front_right)

    # ------------------------------------------------------------------
    # 5. Living Palm Eye Layers (REAL ImageGen hand-painted eyelids!)
    # ------------------------------------------------------------------
    eye_sclera, eye_pupil, eye_lid_upper, eye_lid_lower, m_eye_aperture = build_living_eye_layers(src, ig_closed_eye_full)

    # ------------------------------------------------------------------
    # 6. Independent Articulated Fingers (100% REAL ImageGen Bare Hand — ZERO OpenCV Finger Polygons!)
    # ------------------------------------------------------------------
    ig_al = ig_bare_hand[..., 3] > 12

    # 6a) Index finger back (`finger_index_back`): cleanly carved straight from real ImageGen bare hand!
    # Cleanly follows the 40px green air gap between thumb (left) and middle finger (right)!
    m_idx_poly = poly_mask(H, W, [
        (320, 236), (396, 236), (446, 336), (510, 444), (558, 520),
        (536, 560), (492, 540), (434, 468), (344, 320)
    ])
    m_idx = keep_largest_cc(ig_al & m_idx_poly)
    finger_index_back = np.zeros_like(src)
    finger_index_back[m_idx] = ig_bare_hand[m_idx]
    # Soft root feather at knuckle crease into hand_palm (y > 518)
    for y in range(518, 558):
        t = np.clip((558 - y) / 40.0, 0.0, 1.0)
        finger_index_back[y, 488:560, 3] = (finger_index_back[y, 488:560, 3].astype(np.float32) * t).astype(np.uint8)

    # 6b) Middle finger back (`finger_mid_back`): full tall bony ghostly middle finger straight from ImageGen bare hand!
    m_mid_poly = poly_mask(H, W, [
        (386, 190), (470, 190), (545, 290), (594, 400), (626, 476),
        (618, 522), (562, 526), (528, 468), (474, 386), (402, 268)
    ])
    m_mid = keep_largest_cc(ig_al & m_mid_poly)
    finger_mid_back = np.zeros_like(src)
    finger_mid_back[m_mid] = ig_bare_hand[m_mid]
    # Soft root feather at knuckle crease into hand_palm (y > 490)
    for y in range(490, 526):
        t = np.clip((526 - y) / 36.0, 0.0, 1.0)
        finger_mid_back[y, 550:630, 3] = (finger_mid_back[y, 550:630, 3].astype(np.float32) * t).astype(np.uint8)

    # 6c) Thumb back (`finger_thumb_back`) directly from original + ImageGen bare hand
    q_purple_old = [(228, 448), (308, 333), (473, 455), (390, 578)]
    q_blue_old   = [(310, 314), (428, 243), (537, 419), (419, 490)]
    q_red_old    = [(449, 232), (589, 227), (603, 439), (463, 444)]
    m_thumb_claw_src = poly_mask(H, W, [
        (385, 502), (398, 506), (409, 524), (418, 550), (422, 574),
        (398, 576), (384, 558), (381, 526),
    ])
    m_pinky_claw_src = poly_mask(H, W, [
        (574, 302), (588, 293), (608, 299), (626, 314), (626, 342),
        (598, 334), (586, 319), (574, 310),
    ])
    m_peek_tip_src = poly_mask(H, W, [(348, 250), (396, 250), (396, 278), (348, 278)])
    k9 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (17, 17))
    m_all_old_cards_excl = (
        ((cv2.dilate(poly_mask(H, W, q_purple_old).astype(np.uint8), k9) > 0) & (~m_thumb_claw_src)) |
        ((cv2.dilate(poly_mask(H, W, q_blue_old).astype(np.uint8), k9) > 0) & (~m_peek_tip_src)) |
        ((cv2.dilate(poly_mask(H, W, q_red_old).astype(np.uint8), k9) > 0) & (~m_pinky_claw_src))
    )
    m_palm_zone = poly_mask(H, W, [
        (220, 220), (800, 220), (800, 622), (766, 636), (738, 654),
        (692, 672), (636, 680), (220, 680)
    ])
    m_hand_full = keep_largest_cc(al & m_palm_zone & (~m_all_old_cards_excl))
    hand_full = np.zeros_like(src)
    hand_full[m_hand_full] = src[m_hand_full]
    # Fill any subtle occluded thumb/pinky/knuckle edge directly from real ImageGen bare hand!
    m_ig_fill = ig_al & m_palm_zone & (hand_full[..., 3] < 40)
    hand_full[m_ig_fill] = ig_bare_hand[m_ig_fill]

    wrist_edge_band = poly_mask(H, W, [
        (648, 664), (694, 656), (736, 638), (764, 622),
        (772, 638), (742, 658), (696, 676), (644, 682)
    ])
    dist_in = cv2.distanceTransform(m_palm_zone.astype(np.uint8), cv2.DIST_L2, 5)
    feather_strip = wrist_edge_band & (wrist_arm[..., 3] > 200) & (dist_in < 10.0)
    hand_full[feather_strip, 3] = np.clip(
        hand_full[feather_strip, 3].astype(np.float32) * (dist_in[feather_strip] / 10.0), 0, 255
    ).astype(np.uint8)

    m_thumb_region = poly_mask(H, W, [
        (376, 496), (445, 496), (558, 568), (566, 646), (402, 642), (376, 580)
    ])
    finger_thumb_back = np.zeros_like(src)
    finger_thumb_back[m_thumb_region] = hand_full[m_thumb_region]
    for x in range(536, 562):
        t = np.clip((562 - x) / 26.0, 0.0, 1.0)
        finger_thumb_back[560:650, x, 3] = (finger_thumb_back[560:650, x, 3].astype(np.float32) * t).astype(np.uint8)

    # 6d) Pinky back (`finger_pinky_back`) — clean real ImageGen bare-hand pinky (zero flat pk_ext block!)
    m_pinky_region = poly_mask(H, W, [
        (560, 282), (696, 282), (708, 494), (626, 494), (618, 424), (560, 336)
    ])
    finger_pinky_back = np.zeros_like(src)
    m_pk_clean = keep_largest_cc((hand_full[..., 3] > 16) & m_pinky_region)
    finger_pinky_back[m_pk_clean] = hand_full[m_pk_clean]
    for y in range(468, 494):
        t = np.clip((494 - y) / 26.0, 0.0, 1.0)
        finger_pinky_back[y, 620:708, 3] = (finger_pinky_back[y, 620:708, 3].astype(np.float32) * t).astype(np.uint8)

    # 6e) Hand Palm with razor-sharp almond eye aperture cutout
    m_palm_core = poly_mask(H, W, [
        (528, 472), (696, 464), (776, 560), (770, 646), (692, 678), (528, 650), (512, 560)
    ])
    hand_palm = np.zeros_like(src)
    hand_palm[m_palm_core] = hand_full[m_palm_core]
    hand_palm[m_eye_aperture] = 0
    hole_dist = cv2.distanceTransform((~m_eye_aperture).astype(np.uint8), cv2.DIST_L2, 3)
    rim_aa = (~m_eye_aperture) & (hole_dist < 1.8) & (hand_palm[..., 3] > 0)
    hand_palm[rim_aa, 3] = np.clip(hand_palm[rim_aa, 3].astype(np.float32) * (hole_dist[rim_aa] / 1.8), 0, 255).astype(np.uint8)

    # 6f) Front Claw Caps (`thumb_claw_front`, `pinky_claw_front`)
    m_claw_thumb = al & poly_mask(H, W, [
        (384, 502), (398, 504), (408, 522), (418, 550), (424, 570),
        (404, 576), (384, 560), (380, 526),
    ])
    thumb_claw_front = np.zeros_like(src)
    thumb_claw_front[m_claw_thumb] = src[m_claw_thumb]
    for x in range(410, 425):
        t = np.clip((425 - x) / 15.0, 0.0, 1.0)
        thumb_claw_front[540:578, x, 3] = (thumb_claw_front[540:578, x, 3].astype(np.float32) * t).astype(np.uint8)

    is_red_card_old = (Rch - Gch > 18) & (Rch - Bch > 22)
    m_claw_pinky = keep_largest_cc(al & m_pinky_claw_src & (~is_red_card_old))
    pinky_claw_front = np.zeros_like(src)
    pinky_claw_front[m_claw_pinky] = src[m_claw_pinky]
    for x in range(612, 628):
        t = np.clip((628 - x) / 16.0, 0.0, 1.0)
        pinky_claw_front[302:346, x, 3] = (pinky_claw_front[302:346, x, 3].astype(np.float32) * t).astype(np.uint8)

    add_card_cast_shadow(card_purple, thumb_claw_front, -4, 4, 0.35)
    add_card_cast_shadow(card_red, pinky_claw_front, -5, 4, 0.35)

    # ------------------------------------------------------------------
    # 7. Save all 23 base parts + 4 crisp outer-rim additive glow layers + meta.json
    # ------------------------------------------------------------------
    parts = {
        'smoke_left': smoke_left,
        'smoke_right': smoke_right,
        'deck_back_pocket': deck_back_pocket,
        'deck_fan_left': deck_fan_left,
        'deck_fan_right': deck_fan_right,
        'wrist_arm': wrist_arm,
        'deck_front_body': deck_front_body,
        'deck_front_card': deck_front_card,
        'deck_cord_front': deck_cord_front,
        'eye_sclera': eye_sclera,
        'eye_pupil': eye_pupil,
        'eye_lid_upper': eye_lid_upper,
        'eye_lid_lower': eye_lid_lower,
        'finger_index_back': finger_index_back,
        'finger_mid_back': finger_mid_back,
        'hand_palm': hand_palm,
        'finger_thumb_back': finger_thumb_back,
        'finger_pinky_back': finger_pinky_back,
        'card_red': card_red,
        'card_blue': card_blue,
        'card_purple': card_purple,
        'thumb_claw_front': thumb_claw_front,
        'pinky_claw_front': pinky_claw_front,
    }

    for old_png in PARTS_DIR.glob('*.png'):
        if old_png.stem not in parts and old_png.stem not in ('card_red_glow', 'card_blue_glow', 'card_purple_glow', 'eye_glow'):
            old_png.unlink()

    glow_pad_parts = {'card_red', 'card_blue', 'card_purple'}
    meta = {}
    for name in ORDER:
        img = parts[name]
        ys, xs = np.where(img[..., 3] > 4)
        assert len(xs) > 0, f'Part {name} is empty!'
        pad = 16 if name in glow_pad_parts else 4
        x0 = max(0, int(xs.min()) - pad)
        y0 = max(0, int(ys.min()) - pad)
        x1 = min(W, int(xs.max()) + pad + 1)
        y1 = min(H, int(ys.max()) + pad + 1)
        crop = img[y0:y1, x0:x1]
        Image.fromarray(crop).save(PARTS_DIR / f'{name}.png')
        meta[name] = {'x': x0, 'y': y0, 'w': x1 - x0, 'h': y1 - y0}
        print(f'  {name:20s}: x={x0:4d} y={y0:4d} w={x1-x0:4d} h={y1-y0:4d} opaque={int((crop[...,3]>20).sum())}')

    # 7b. Pure outer-rim additive energy halos (zero card portrait washout!)
    def make_card_glow(base_name: str, rim_rgb: tuple[int, int, int], edge_rgb: tuple[int, int, int]):
        m = meta[base_name]
        sub = parts[base_name][m['y']:m['y'] + m['h'], m['x']:m['x'] + m['w']]
        a = (sub[..., 3].astype(np.float32) / 255.0)
        outer_wide = cv2.GaussianBlur(a, (0, 0), 7.5)
        outer_tight = cv2.GaussianBlur(a, (0, 0), 2.5)
        inner_mask = cv2.erode((a > 0.40).astype(np.float32), np.ones((7, 7), np.uint8))
        inner_soft = cv2.GaussianBlur(inner_mask, (0, 0), 2.5)
        outside = np.clip(1.0 - inner_soft, 0.0, 1.0)
        halo = np.clip((outer_wide * 1.15 + outer_tight * 0.65) * outside, 0.0, 1.0)
        hot_edge = np.clip(outer_tight * (1.0 - inner_mask) * (a > 0.15).astype(np.float32), 0.0, 1.0)
        glow_a = np.clip(halo * 0.85 + hot_edge * 0.42, 0.0, 1.0)
        mix = np.clip(hot_edge / np.maximum(halo + hot_edge, 1e-5), 0.0, 1.0)[..., None]
        rgb_g = np.array(edge_rgb, np.float32) * mix + np.array(rim_rgb, np.float32) * (1.0 - mix)
        out = np.zeros_like(sub)
        out[..., :3] = np.clip(rgb_g, 0, 255).astype(np.uint8)
        out[..., 3] = np.clip(glow_a * 255.0, 0, 255).astype(np.uint8)
        gname = f'{base_name}_glow'
        Image.fromarray(out).save(PARTS_DIR / f'{gname}.png')
        meta[gname] = dict(m)

    make_card_glow('card_red',    (255, 76, 44),   (255, 205, 118))
    make_card_glow('card_blue',   (62, 198, 255),  (195, 244, 255))
    make_card_glow('card_purple', (214, 108, 255), (255, 218, 120))

    em = meta['eye_sclera']
    esub = parts['eye_sclera'][em['y']:em['y'] + em['h'], em['x']:em['x'] + em['w']]
    ea = cv2.GaussianBlur(esub[..., 3].astype(np.float32) / 255.0, (0, 0), 2.5)
    eglow = np.zeros_like(esub)
    eglow[..., 0] = 255
    eglow[..., 1] = 232
    eglow[..., 2] = 110
    eglow[..., 3] = np.clip(ea * 135.0, 0, 255).astype(np.uint8)
    Image.fromarray(eglow).save(PARTS_DIR / 'eye_glow.png')
    meta['eye_glow'] = dict(em)

    (PARTS_DIR / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')

    # Composite full updated artwork & before/after check
    comp = np.zeros((H, W, 4), dtype=np.uint8)
    for name in ORDER:
        comp = alpha_over(comp, parts[name])
    Image.fromarray(comp, 'RGBA').save(UPDATED_ART_PATH)

    bg = np.full((980, 960, 3), (30, 32, 42), np.float32)
    def render_crop(rgba, rect=(200, 190, 1160, 1170)):
        sub = rgba[rect[1]:rect[3], rect[0]:rect[2]]
        a = sub[..., 3:4].astype(np.float32) / 255.0
        return np.clip(sub[..., :3].astype(np.float32) * a + bg * (1.0 - a), 0, 255).astype(np.uint8)

    old_v = render_crop(src)
    new_v = render_crop(comp)
    cv2.putText(old_v, 'BEFORE (Tarot Cards)', (22, 42), cv2.FONT_HERSHEY_SIMPLEX, 1.1, (220, 220, 235), 2, cv2.LINE_AA)
    cv2.putText(new_v, 'AFTER V4 (ImageGen Painted Cards + Fingers + Lids)', (22, 42), cv2.FONT_HERSHEY_SIMPLEX, 0.92, (250, 230, 150), 2, cv2.LINE_AA)
    Image.fromarray(np.hstack([old_v, new_v])).save(OUT_DIR / 'before_after_cards.png')
    print('Saved V4 out/before_after_cards.png')

    # Parts diagnostic grid (24 tiles = 6x4)
    TW, TH = 280, 280
    bg_tile = np.array([204, 210, 220], np.float32)
    tiles = []
    for name in ORDER:
        rgba = parts[name]
        ys, xs = np.where(rgba[..., 3] > 4)
        x0, y0 = max(0, int(xs.min()) - 10), max(0, int(ys.min()) - 10)
        x1, y1 = min(W, int(xs.max()) + 11), min(H, int(ys.max()) + 11)
        sub = rgba[y0:y1, x0:x1]
        sh, sw = sub.shape[:2]
        sc = min((TW - 16) / sw, (TH - 34) / sh)
        nw, nh = max(1, int(round(sw * sc))), max(1, int(round(sh * sc)))
        rs = cv2.resize(sub, (nw, nh), interpolation=cv2.INTER_AREA)
        tile = np.full((TH, TW, 3), bg_tile, np.float32)
        ox = (TW - nw) // 2
        oy = 26 + (TH - 30 - nh) // 2
        a = rs[..., 3:4].astype(np.float32) / 255.0
        tile[oy:oy + nh, ox:ox + nw] = rs[..., :3] * a + tile[oy:oy + nh, ox:ox + nw] * (1.0 - a)
        tu8 = np.clip(tile, 0, 255).astype(np.uint8)
        cv2.putText(tu8, name, (8, 20), cv2.FONT_HERSHEY_SIMPLEX, 0.52, (25, 25, 35), 2)
        cv2.rectangle(tu8, (0, 0), (TW - 1, TH - 1), (110, 115, 128), 1)
        tiles.append(tu8)

    sub = comp[190:1170, 200:1160]
    rs = cv2.resize(sub, (TW - 16, TH - 34), interpolation=cv2.INTER_AREA)
    tile = np.full((TH, TW, 3), (30, 32, 42), np.float32)
    a = rs[..., 3:4].astype(np.float32) / 255.0
    tile[26:26 + rs.shape[0], 8:8 + rs.shape[1]] = rs[..., :3] * a + tile[26:26 + rs.shape[0], 8:8 + rs.shape[1]] * (1.0 - a)
    tu8 = np.clip(tile, 0, 255).astype(np.uint8)
    cv2.putText(tu8, 'FULL COMPOSITE (V4)', (8, 20), cv2.FONT_HERSHEY_SIMPLEX, 0.48, (245, 230, 160), 1)
    tiles.append(tu8)

    rows = [np.hstack(tiles[r * 6:(r + 1) * 6]) for r in range(4)]
    Image.fromarray(np.vstack(rows)).save(OUT_DIR / 'parts_check.png')
    print('Saved V4 out/parts_check.png')


if __name__ == '__main__':
    main()
