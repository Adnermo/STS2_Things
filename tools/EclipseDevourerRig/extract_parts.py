"""Pixel-Exact Colossal Giant-Raptor & Hollow Eclipse Core Part Extraction for ThingsEclipseDevourer V3 (衔日食影兽).

Inputs:
  - `source/eclipse_devourer_hero_rgba.png` (1024x1024 RGBA colossal giant eagle-condor raptor with hollow cathedral ribcage)
  - `source/eclipse_devourer_fx_rgba.png`   (1024x1024 RGBA — solar flame crest, eclipse slash arc, solar corona ring)

Extracts 16 crisp modular parts (13 creature parts + 3 VFX parts) with limestone-bone / dark-feather joint overlap caps
(ZERO seam cracks when rotating, and 100% transparent hollow cathedral ribcage cavity around `eclipse_core`!):
  1.  `wing_far_lower`   : far/left broad condor wing forearm + wrist + tall primary feather fan (split at elbow `(248, 376)`)
  2.  `wing_far_upper`   : far/left wing humerus + inner secondary feathers (`(316, 434)` -> `(248, 376)`)
  3.  `tail_fan`         : broad fanning gold-dusted obsidian tail feathers + heavy serrated stone-bone spine (`(612, 654)`)
  4.  `leg_far_lower`    : far/left heavy limestone shin + huge hooked obsidian talons (knee `(448, 804)` -> ankle `(376, 848)`)
  5.  `leg_far_upper`    : far/left thick feathered harpy thigh (hip `(454, 738)` -> knee `(448, 804)`)
  6.  `leg_near_lower`   : near/right heavy limestone shin + huge hooked obsidian talons (knee `(562, 812)` -> ankle `(536, 872)`)
  7.  `leg_near_upper`   : near/right thick feathered harpy thigh (hip `(564, 708)` -> knee `(562, 812)`)
  8.  `body_ribcage`     : broad vaulted cathedral limestone ribcage + dorsal spine + pelvis (100% transparent hollow cavity!)
  9.  `fx_corona_ring`   : hollow spiky molten-gold solar corona ring (scaled & centered dead-concentric on `(430, 607)`!)
  10. `eclipse_core`     : detached jet-black solar eclipse orb with molten-gold rim (`(430, 607)`, r=44px)
  11. `neck`             : thick armored segmented limestone condor neck (`(368, 466)` -> `(274, 502)` -> `(242, 578)` -> `(218, 616)`)
  12. `jaw_lower`        : hinged lower eagle beak + warm molten-amber mouth interior (pivot `(182, 650)`)
  13. `head_upper`       : compact regal hooked eagle skull + glowing pinpoint golden eye (pivot `(218, 616)`)
  14. `wing_near_lower`  : near/right gigantic broad primary feather fan + wrist spur (split at wrist `(602, 238)`)
  15. `wing_near_upper`  : near/right shoulder condyle + humerus/forearm + broad layered inner secondaries (`(462, 444)` -> `(602, 238)`)
  16. `fx_solar_bite`    : blazing golden-amber solar flame crest (anchored to eagle beak `(106, 668)`)
  17. `fx_eclipse_slash` : leftward C-curved obsidian & molten-gold dry-brush slash arc (`(110, 690)`)

Generates `out/parts_audit.png` (tight bboxes, pivot crosshairs, reconstruction diff, hollow cavity audit) & `out/parts_gallery.png`.
"""
from __future__ import annotations

import json
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
SRC_DIR = HERE / 'source'
HERO_PATH = SRC_DIR / 'eclipse_devourer_hero_rgba.png'
FX_PATH = SRC_DIR / 'eclipse_devourer_fx_rgba.png'

PARTS_DIR = HERE / 'parts'
OUT_DIR = HERE / 'out'
PARTS_DIR.mkdir(parents=True, exist_ok=True)
OUT_DIR.mkdir(parents=True, exist_ok=True)

# Exact back-to-front draw order (matches rigdef.ORDER)
ORDER = [
    'wing_far_lower',
    'wing_far_upper',
    'wing_far_down',
    'tail_fan',
    'leg_far_lower',
    'leg_far_upper',
    'leg_near_lower',
    'leg_near_upper',
    'body_ribcage',
    'fx_corona_ring',
    'eclipse_core',
    'neck',
    'jaw_lower',
    'head_upper',
    'wing_near_lower',
    'wing_near_upper',
    'wing_near_down',
    'fx_solar_bite',
    'fx_eclipse_slash',
]

# Pixel-exact anatomical pivot coordinates (source 1024x1024 coords)
PIVOTS = {
    'body_ribcage':     (462, 575),
    'eclipse_core':     (430, 607),
    'fx_corona_ring':   (430, 607),
    'neck':             (368, 466),
    'head_upper':       (218, 616),
    'jaw_lower':        (182, 650),
    'wing_far_upper':   (316, 434),
    'wing_far_lower':   (248, 376),
    'wing_far_down':    (316, 434),
    'wing_near_upper':  (462, 444),
    'wing_near_lower':  (602, 238),
    'wing_near_down':   (462, 444),
    'leg_far_upper':    (454, 738),
    'leg_far_lower':    (448, 804),
    'leg_near_upper':   (564, 708),
    'leg_near_lower':   (562, 812),
    'tail_fan':         (612, 654),
    'fx_solar_bite':    (106, 668),
    'fx_eclipse_slash': (110, 690),
}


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


def remove_small_ccs(mask_bool: np.ndarray, min_area: int = 16) -> np.ndarray:
    num, labels, stats, _ = cv2.connectedComponentsWithStats(mask_bool.astype(np.uint8), connectivity=8)
    out = np.zeros_like(mask_bool)
    for i in range(1, num):
        if int(stats[i, cv2.CC_STAT_AREA]) >= min_area:
            out |= (labels == i)
    return out


def alpha_over(dst: np.ndarray, src: np.ndarray) -> np.ndarray:
    sa = src[..., 3:4].astype(np.float32) / 255.0
    da = dst[..., 3:4].astype(np.float32) / 255.0
    out_a = sa + da * (1.0 - sa)
    out_rgb = (
        src[..., :3].astype(np.float32) * sa
        + dst[..., :3].astype(np.float32) * da * (1.0 - sa)
    ) / np.maximum(out_a, 1e-6)
    res = np.zeros_like(dst)
    res[..., :3] = np.clip(out_rgb, 0, 255).astype(np.uint8)
    res[..., 3:4] = np.clip(out_a * 255.0, 0, 255).astype(np.uint8)
    return res


def extract_rgba(src: np.ndarray, mask: np.ndarray) -> np.ndarray:
    out = np.zeros_like(src)
    out[mask] = src[mask]
    return out


def add_painted_extension(rgba: np.ndarray, ext_mask: np.ndarray, base_rgb,
                          noise_std: float = 2.6, seed: int = 7,
                          rim_rgb=None, rim_px: float = 2.2) -> np.ndarray:
    """Fill under-joint overlap zone using edge inpainting + matching matte gouache bone/feather grain."""
    out = rgba.copy()
    fill = ext_mask & (out[..., 3] < 28)
    if not fill.any():
        return out
    H, W = out.shape[:2]
    known = out[..., 3] > 40
    in_rgb = out[..., :3].copy()
    in_rgb[~known] = np.array(base_rgb, dtype=np.uint8)
    inpainted = cv2.cvtColor(
        cv2.inpaint(cv2.cvtColor(in_rgb, cv2.COLOR_RGB2BGR), fill.astype(np.uint8) * 255, 10, cv2.INPAINT_TELEA),
        cv2.COLOR_BGR2RGB,
    ).astype(np.float32)
    dist = cv2.distanceTransform(fill.astype(np.uint8), cv2.DIST_L2, 5)
    t = np.clip(dist / 24.0, 0.0, 1.0)[..., None]
    base_arr = np.array(base_rgb, dtype=np.float32)[None, None, :]
    blended = inpainted * (1.0 - 0.56 * t) + base_arr * (0.56 * t)
    rng = np.random.default_rng(seed)
    grain = cv2.GaussianBlur(rng.normal(0.0, noise_std, size=(H, W)).astype(np.float32), (5, 5), 1.0)[..., None]
    out[fill, :3] = np.clip(blended + grain, 0, 255).astype(np.uint8)[fill]
    out[fill, 3] = 255
    if rim_rgb is not None:
        dist_edge = cv2.distanceTransform(ext_mask.astype(np.uint8), cv2.DIST_L2, 5)
        rim = fill & (dist_edge > 0.0) & (dist_edge <= rim_px)
        out[rim, :3] = np.array(rim_rgb, dtype=np.uint8)
    return out


def paint_bone_cap(rgba: np.ndarray, cx: float, cy: float, r_outer: float,
                   rim_rgb=(58, 56, 48), fill_rgb=(162, 156, 136), under_only: bool = True) -> np.ndarray:
    """Paint a crisp circular matte stone-bone joint condyle disc so rotating joints never crack."""
    out = rgba.copy()
    H, W = out.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W]
    d = np.hypot(xx - cx, yy - cy)
    disc = d <= r_outer
    target = disc & (out[..., 3] < 36) if under_only else disc
    if not target.any():
        return out
    rim = target & (d >= r_outer - 2.4)
    core = target & (~rim)
    out[core, :3] = np.array(fill_rgb, dtype=np.uint8)
    out[rim, :3] = np.array(rim_rgb, dtype=np.uint8)
    out[target, 3] = 255
    return out


def crop_and_save(name: str, rgba: np.ndarray, offset_x: int = 0, offset_y: int = 0, pad: int = 4) -> dict:
    ys, xs = np.where(rgba[..., 3] > 6)
    assert len(xs) > 0, f'Part {name} is completely empty!'
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(rgba.shape[1], int(xs.max()) + pad + 1)
    y1 = min(rgba.shape[0], int(ys.max()) + pad + 1)
    crop = rgba[y0:y1, x0:x1].copy()
    Image.fromarray(crop).save(PARTS_DIR / f'{name}.png', optimize=True)
    return {'x': int(x0 + offset_x), 'y': int(y0 + offset_y), 'w': int(x1 - x0), 'h': int(y1 - y0)}


def extract_fx_parts(fx_path: Path) -> dict[str, tuple[np.ndarray, int, int]]:
    """Slice all 3 painterly VFX elements cleanly from eclipse_devourer_fx_rgba.png and place at V3 anchors."""
    fx = np.asarray(Image.open(fx_path).convert('RGBA'))
    fx_clean = fx.copy()
    fx_clean[fx_clean[..., 3] < 8] = 0

    def tight_crop(sub: np.ndarray, pad: int = 4) -> np.ndarray:
        work = sub.copy()
        keep = keep_largest_cc(work[..., 3] > 8)
        work[~keep] = 0
        ys, xs = np.where(work[..., 3] > 8)
        assert len(xs) > 0, 'Empty FX slice!'
        y0 = max(0, int(ys.min()) - pad)
        y1 = min(work.shape[0], int(ys.max()) + pad + 1)
        x0 = max(0, int(xs.min()) - pad)
        x1 = min(work.shape[1], int(xs.max()) + pad + 1)
        return work[y0:y1, x0:x1].copy()

    # 1. fx_solar_bite: blazing golden-amber solar flame crest anchored right across hooked eagle beak (106, 668)
    bite_crop = tight_crop(fx_clean[20:575, 15:605])
    sb_sc = 0.56
    bite_rs = cv2.resize(
        bite_crop,
        (int(round(bite_crop.shape[1] * sb_sc)), int(round(bite_crop.shape[0] * sb_sc))),
        interpolation=cv2.INTER_AREA,
    )
    bh, bw = bite_rs.shape[:2]
    bite_x = int(round(PIVOTS['fx_solar_bite'][0] - bw * 0.60))
    bite_y = int(round(PIVOTS['fx_solar_bite'][1] - bh * 0.72))

    # 2. fx_eclipse_slash: leftward C-curved obsidian/gold slash arc across diving talons & eagle beak (110, 690)
    slash_crop = tight_crop(fx_clean[40:615, 650:995])
    sl_sc = 0.94
    slash_rs = cv2.resize(
        slash_crop,
        (int(round(slash_crop.shape[1] * sl_sc)), int(round(slash_crop.shape[0] * sl_sc))),
        interpolation=cv2.INTER_AREA,
    )
    slh, slw = slash_rs.shape[:2]
    slash_x = int(round(PIVOTS['fx_eclipse_slash'][0] - slw * 0.44))
    slash_y = int(round(PIVOTS['fx_eclipse_slash'][1] - slh * 0.50))

    # 3. fx_corona_ring: hollow spiky golden solar corona ring dead-concentric on new orb (430, 607, r=44px)!
    #    Inner hollow radius ~151px in source -> scale 0.295 gives inner radius ~44.5px hugging the orb rim tightly
    #    and outer spikes ~79px blazing right inside & around the vaulted hollow cathedral ribcage!
    cor_sub = fx_clean[455:1005, 230:795].copy()
    cor_keep = keep_largest_cc(cor_sub[..., 3] > 8)
    cor_sub[~cor_keep] = 0
    ys_c, xs_c = np.where(cor_keep)
    cx_loc, cy_loc = float(xs_c.mean()), float(ys_c.mean())
    y0c = max(0, int(ys_c.min()) - 4)
    y1c = min(cor_sub.shape[0], int(ys_c.max()) + 5)
    x0c = max(0, int(xs_c.min()) - 4)
    x1c = min(cor_sub.shape[1], int(xs_c.max()) + 5)
    cor_crop = cor_sub[y0c:y1c, x0c:x1c].copy()
    cx_in = cx_loc - x0c
    cy_in = cy_loc - y0c

    cor_sc = 0.312
    cor_rs = cv2.resize(
        cor_crop,
        (int(round(cor_crop.shape[1] * cor_sc)), int(round(cor_crop.shape[0] * cor_sc))),
        interpolation=cv2.INTER_AREA,
    )
    cor_x = int(round(PIVOTS['fx_corona_ring'][0] - cx_in * cor_sc))
    cor_y = int(round(PIVOTS['fx_corona_ring'][1] - cy_in * cor_sc))

    return {
        'fx_solar_bite':    (bite_rs, bite_x, bite_y),
        'fx_eclipse_slash': (slash_rs, slash_x, slash_y),
        'fx_corona_ring':   (cor_rs, cor_x, cor_y),
    }


def main() -> None:
    # Remove any stale V2.5 parts that no longer belong to V3
    for stale in PARTS_DIR.glob('*.png'):
        if stale.stem not in ORDER:
            stale.unlink()

    hero = np.asarray(Image.open(HERO_PATH).convert('RGBA'))
    H, W = hero.shape[:2]
    opaque = hero[..., 3] > 14
    r = hero[..., 0].astype(np.float32)
    g = hero[..., 1].astype(np.float32)
    b = hero[..., 2].astype(np.float32)
    yy, xx = np.mgrid[0:H, 0:W]

    # ------------------------------------------------------------------
    # 1. Extract 3 Painterly VFX Attachments
    # ------------------------------------------------------------------
    fx_parts = extract_fx_parts(FX_PATH)

    # ------------------------------------------------------------------
    # 2. Pixel-Exact Anatomical Segmentation of Colossal Giant-Raptor Hero RGBA
    # ------------------------------------------------------------------

    # (A) eclipse_core: completely detached connected component centered at (429.8, 607.0), r=44px!
    num_cc, labels_cc, stats_cc, _ = cv2.connectedComponentsWithStats(opaque.astype(np.uint8), connectivity=8)
    orb_label = int(labels_cc[607, 430])
    assert orb_label > 0 and int(stats_cc[orb_label, cv2.CC_STAT_AREA]) < 15000, 'Expected detached orb CC at (430, 607)!'
    m_eclipse_core = (labels_cc == orb_label)

    # (B) Head (`head_upper`) & Articulated Lower Beak (`jaw_lower`)
    #     Occiput = (218, 616), Jaw hinge = (182, 650), Upper beak tip = (74, 685), Lower beak tip = (116, 736)
    m_head_poly = poly_mask(H, W, [
        (54, 618), (112, 558), (178, 552), (220, 566), (228, 604),
        (224, 642), (206, 658), (192, 654), (178, 650), (154, 648),
        (134, 658), (120, 682), (96, 716), (60, 706),
    ])
    # Ensure warm amber-orange inner mouth strictly belongs to jaw_lower (x >= 136 keeps hooked upper beak tip pure!)
    is_mouth_amber = (xx >= 136) & (xx <= 188) & (yy >= 648) & (yy <= 716) & (r > 130.0) & ((r - b) > 52.0)
    m_head_upper = keep_largest_cc(opaque & m_head_poly & (~is_mouth_amber))

    m_jaw_poly = poly_mask(H, W, [
        (102, 748), (116, 680), (134, 654), (160, 644), (184, 648),
        (206, 654), (218, 674), (190, 704), (144, 748),
    ])
    m_jaw_lower = keep_largest_cc(opaque & m_jaw_poly & (~m_head_upper))

    # (C) Far/Left Broad Condor Wing (`wing_far_lower` & `wing_far_upper`, split at prominent elbow knob `(248, 376)`!)
    #     Follows the natural feather tier curve from (248, 376) -> (268, 330) -> (294, 286) -> (322, 240) -> (356, 185)
    m_wf_lo_poly = poly_mask(H, W, [
        (30, 30), (320, 30), (356, 165), (322, 240), (294, 286),
        (268, 330), (248, 376), (238, 404), (160, 396), (90, 380),
        (36, 300), (30, 150),
    ])
    m_wing_far_lower = keep_largest_cc(opaque & m_wf_lo_poly)

    #     Inner humerus + layered dark secondary feathers behind the neck collar `(248, 376)` -> `(316, 434)` .. `(458, 402)`
    m_wf_up_poly = poly_mask(H, W, [
        (236, 404), (248, 376), (268, 330), (294, 286), (322, 240),
        (356, 185), (416, 260), (464, 370), (456, 406), (390, 398),
        (366, 416), (318, 424), (284, 444), (254, 444),
    ])
    m_wing_far_upper = keep_largest_cc(opaque & m_wf_up_poly & (~m_wing_far_lower))

    # (D) Thick Armored Segmented Limestone Condor Neck (`neck`)
    #     Follows the exact cracked collar seam along (396, 420) -> (406, 456) -> (396, 488) -> (362, 502) -> (322, 514) -> (302, 534)
    m_neck_poly = poly_mask(H, W, [
        (216, 566), (228, 520), (250, 464), (290, 426), (344, 412),
        (386, 412), (402, 436), (405, 468), (394, 492), (362, 503),
        (324, 512), (304, 536), (296, 616), (262, 650), (218, 672),
        (206, 654), (222, 638), (226, 602),
    ])
    m_neck = keep_largest_cc(
        opaque & m_neck_poly
        & (~m_head_upper) & (~m_jaw_lower) & (~m_wing_far_upper) & (~m_wing_far_lower)
    )

    # (E) Near/Right Gigantic Broad Layered Eagle Wing (`wing_near_lower` & `wing_near_upper`, split at wrist spur `(602, 238)`!)
    #     Outer gigantic primary fan + bony wrist spur `(602, 238)` -> `(724, 162)` -> `(1001, 25)`..`(836, 432)`
    m_wn_lo_poly = poly_mask(H, W, [
        (580, 236), (590, 195), (650, 160), (885, 16), (1016, 16),
        (1016, 260), (960, 395), (866, 438), (826, 426), (766, 386),
        (706, 340), (650, 290), (618, 254), (602, 238),
    ])
    m_wing_near_lower = keep_largest_cc(opaque & m_wn_lo_poly)

    #     Inner shoulder condyle `(462, 444)` + humerus/forearm `(588, 376) -> (602, 238)` + broad layered secondaries!
    #     Carefully follows the ribcage right edge `(492, 482) -> (526, 518) -> (552, 550) -> (576, 578)` so ribs stay on body_ribcage!
    m_wn_up_poly = poly_mask(H, W, [
        (428, 436), (456, 408), (496, 400), (546, 360), (576, 286),
        (580, 236), (602, 238), (618, 254), (650, 290), (706, 340),
        (766, 386), (832, 428), (842, 470), (776, 550), (664, 594),
        (586, 588), (558, 554), (528, 520), (492, 482), (458, 486),
        (434, 466),
    ])
    m_wing_near_upper = keep_largest_cc(
        opaque & m_wn_up_poly & (~m_wing_near_lower) & (~m_wing_far_upper)
    )

    # (F) Far/Left Harpy Leg (`leg_far_upper` feathered thigh & `leg_far_lower` stone shin + huge talons!)
    #     Top stays cleanly below pale pelvis bone rim; bottom keeps EVERY dark blue-grey pointed thigh feather!
    is_dark_feather = ((r + g + b) / 3.0 < 108.0) & ((b - r) > -10.0)
    m_lf_up_rough = poly_mask(H, W, [
        (396, 738), (504, 740), (508, 796), (490, 856), (464, 844),
        (434, 816), (412, 804), (392, 766),
    ])
    m_lf_seam_band = poly_mask(H, W, [
        (408, 780), (496, 782), (496, 856), (408, 830),
    ])
    m_leg_far_upper = keep_largest_cc(
        opaque & m_lf_up_rough & ((~m_lf_seam_band) | is_dark_feather)
    )

    m_lf_lo_poly = poly_mask(H, W, [
        (286, 796), (478, 780), (478, 840), (438, 960), (286, 960),
    ])
    m_leg_far_lower = keep_largest_cc(opaque & m_lf_lo_poly & (~m_leg_far_upper))

    # (G) Near/Right Harpy Leg (`leg_near_upper` thick feathered thigh & `leg_near_lower` stone shin + huge talons!)
    #     Top cleanly beneath ribcage pelvis bone; bottom keeps ALL dark thigh feathers flanking the pale limestone shin!
    m_ln_up_rough = poly_mask(H, W, [
        (512, 728), (550, 700), (586, 670), (610, 654), (628, 690),
        (628, 796), (616, 876), (582, 864), (582, 802), (544, 802),
        (532, 834), (510, 792),
    ])
    m_ln_seam_band = poly_mask(H, W, [
        (526, 790), (620, 792), (620, 876), (526, 848),
    ])
    m_leg_near_upper = keep_largest_cc(
        opaque & m_ln_up_rough & ((~m_ln_seam_band) | is_dark_feather)
    )

    m_ln_lo_poly = poly_mask(H, W, [
        (444, 826), (528, 794), (594, 794), (598, 876), (586, 1012),
        (444, 1012),
    ])
    m_leg_near_lower = keep_largest_cc(opaque & m_ln_lo_poly & (~m_leg_near_upper))

    # (H) Broad Fanning Tail + Heavy Serrated Stone-Bone Spine (`tail_fan`)
    #     Starts right behind the pelvis/tail root (612, 654) and fans down-right to (954, 996)!
    m_tail_poly = poly_mask(H, W, [
        (602, 640), (648, 640), (842, 718), (980, 864), (968, 1010),
        (626, 970), (596, 840), (598, 680),
    ])
    m_tail_fan = keep_largest_cc(
        opaque & m_tail_poly & (~m_leg_near_upper) & (~m_leg_near_lower)
    )

    # (I) Broad Vaulted Cathedral Limestone Ribcage (`body_ribcage`)
    #     Takes ALL remaining opaque torso/ribcage/pelvis/dorsal-spines MINUS eclipse_core and all limbs!
    other_limbs = (
        m_eclipse_core | m_head_upper | m_jaw_lower | m_neck
        | m_wing_far_upper | m_wing_far_lower | m_wing_near_upper | m_wing_near_lower
        | m_leg_far_upper | m_leg_far_lower | m_leg_near_upper | m_leg_near_lower
        | m_tail_fan
    )
    m_rib_raw = opaque & (~other_limbs)
    m_rib_env = poly_mask(H, W, [
        (282, 490), (382, 390), (474, 384), (568, 514), (642, 624),
        (630, 682), (522, 748), (376, 748), (288, 666),
    ])
    m_body_ribcage = remove_small_ccs(m_rib_raw & m_rib_env, min_area=12)

    # Re-assign any tiny stray seam pixels along borders to the nearest limb so missed_hero_px <= 5!
    covered = other_limbs | m_body_ribcage
    stray = opaque & (~covered)
    if stray.any():
        part_masks = [
            ('wing_far_lower', m_wing_far_lower),
            ('wing_far_upper', m_wing_far_upper),
            ('tail_fan', m_tail_fan),
            ('leg_far_lower', m_leg_far_lower),
            ('leg_far_upper', m_leg_far_upper),
            ('leg_near_lower', m_leg_near_lower),
            ('leg_near_upper', m_leg_near_upper),
            ('body_ribcage', m_body_ribcage),
            ('neck', m_neck),
            ('jaw_lower', m_jaw_lower),
            ('head_upper', m_head_upper),
            ('wing_near_lower', m_wing_near_lower),
            ('wing_near_upper', m_wing_near_upper),
        ]
        dists = np.stack([cv2.distanceTransform((~pm).astype(np.uint8), cv2.DIST_L2, 3) for _, pm in part_masks], axis=0)
        best_idx = np.argmin(dists, axis=0)
        best_d = np.min(dists, axis=0)
        assignable = stray & (best_d <= 14.0)
        for pi, (pname, pm) in enumerate(part_masks):
            pm |= (assignable & (best_idx == pi))

    # ------------------------------------------------------------------
    # 3. Clean Hollow Ribcage & Seamless Bone/Feather Joint Overlap Caps!
    # ------------------------------------------------------------------

    # 3a. body_ribcage: 100% transparent hollow cathedral cavity around (430, 607)!
    #     Add smooth rounded limestone socket backing strictly beneath the shoulder ball & neck collar!
    body_ribcage_rgba = extract_rgba(hero, m_body_ribcage)
    rib_back_ext = (
        ((xx - 466.0) ** 2 + (yy - 458.0) ** 2 <= 28.0 ** 2)
        | ((xx - 384.0) ** 2 + (yy - 472.0) ** 2 <= 26.0 ** 2)
    ) & opaque
    cav_keepout = ((xx - 430.0) / 66.0) ** 2 + ((yy - 608.0) / 84.0) ** 2 <= 1.0
    body_ribcage_rgba = add_painted_extension(
        body_ribcage_rgba, rib_back_ext & (~cav_keepout), (146, 140, 122), noise_std=2.4, seed=11
    )

    # 3b. eclipse_core (pure detached orb!)
    eclipse_core_rgba = extract_rgba(hero, m_eclipse_core)

    # 3c. head_upper, jaw_lower, neck
    head_upper_rgba = extract_rgba(hero, m_head_upper)
    head_upper_rgba = paint_bone_cap(head_upper_rgba, 218, 616, 16.0, rim_rgb=(58, 56, 48), fill_rgb=(156, 150, 132))

    # jaw_lower: pure warm molten-amber throat overlap strictly inside upper palate so shutting jaw never pokes out!
    jaw_lower_rgba = extract_rgba(hero, m_jaw_lower)
    throat_ext = poly_mask(H, W, [
        (140, 660), (154, 642), (184, 642), (192, 654), (178, 670), (148, 668),
    ])
    jaw_fill = throat_ext & (jaw_lower_rgba[..., 3] < 28)
    jaw_lower_rgba[jaw_fill, :3] = np.array((162, 92, 30), dtype=np.uint8)
    jaw_lower_rgba[jaw_fill, 3] = 255
    jaw_lower_rgba = paint_bone_cap(jaw_lower_rgba, 182, 650, 12.0, rim_rgb=(58, 56, 48), fill_rgb=(150, 144, 126))

    # neck: extend ~24px inside skull occiput (218, 616) & ~26px inside ribcage collar (368, 466)
    neck_rgba = extract_rgba(hero, m_neck)
    nk_ext = np.zeros((H, W), np.uint8)
    cv2.line(nk_ext, (232, 604), (196, 626), 255, thickness=42)
    cv2.line(nk_ext, (374, 462), (418, 460), 255, thickness=54)
    neck_rgba = add_painted_extension(neck_rgba, nk_ext > 0, (148, 142, 124), noise_std=2.6, seed=22)

    # 3d. Far Wing (`wing_far_upper` & `wing_far_lower`)
    wing_far_upper_rgba = extract_rgba(hero, m_wing_far_upper)
    wfu_ext = np.zeros((H, W), np.uint8)
    cv2.line(wfu_ext, (276, 404), (350, 444), 255, thickness=32)
    wing_far_upper_rgba = add_painted_extension(wing_far_upper_rgba, wfu_ext > 0, (132, 128, 114), noise_std=2.4, seed=23)
    wing_far_upper_rgba = paint_bone_cap(wing_far_upper_rgba, 248, 376, 13.0, rim_rgb=(56, 55, 48), fill_rgb=(158, 152, 134))

    # Erode ONLY the outer silhouette against transparent sky (NEVER along the internal upper/lower wing seam!),
    # so the feather underlap bridges the cut seam with 0px gap while staying safely inside the wing silhouette!
    opaque_inner = cv2.erode(opaque.astype(np.uint8), np.ones((15, 15), np.uint8)) > 0

    # wing_far_lower sits BEHIND wing_far_upper: feather underlap bridges the cut seam cleanly without sky peek!
    wing_far_lower_rgba = extract_rgba(hero, m_wing_far_lower)
    wfu_safe = m_wing_far_upper & opaque_inner
    wfl_ext = poly_mask(H, W, [
        (238, 386), (250, 366), (288, 286), (316, 266), (350, 290),
        (314, 344), (278, 392), (254, 404),
    ]) & (wfu_safe | ((xx - 248.0) ** 2 + (yy - 376.0) ** 2 <= 24.0 ** 2))
    wing_far_lower_rgba = add_painted_extension(wing_far_lower_rgba, wfl_ext, (44, 54, 66), noise_std=3.2, seed=24)
    wing_far_lower_rgba = paint_bone_cap(wing_far_lower_rgba, 248, 376, 13.0, rim_rgb=(56, 55, 48), fill_rgb=(158, 152, 134))

    # 3e. Near Wing (`wing_near_upper` & `wing_near_lower`)
    wing_near_upper_rgba = extract_rgba(hero, m_wing_near_upper)
    wing_near_upper_rgba = paint_bone_cap(wing_near_upper_rgba, 462, 444, 21.0, rim_rgb=(54, 53, 46), fill_rgb=(160, 154, 136))
    wing_near_upper_rgba = paint_bone_cap(wing_near_upper_rgba, 602, 238, 15.5, rim_rgb=(54, 53, 46), fill_rgb=(164, 158, 138))

    # wing_near_lower sits BEHIND wing_near_upper: dark feather underlap bridges cut seam cleanly with 0px gap!
    wing_near_lower_rgba = extract_rgba(hero, m_wing_near_lower)
    wnu_safe = m_wing_near_upper & opaque_inner
    wnl_ext = poly_mask(H, W, [
        (594, 236), (620, 250), (706, 336), (788, 402), (754, 434),
        (666, 368), (598, 298), (588, 256),
    ]) & (wnu_safe | ((xx - 602.0) ** 2 + (yy - 238.0) ** 2 <= 26.0 ** 2))
    wing_near_lower_rgba = add_painted_extension(wing_near_lower_rgba, wnl_ext, (38, 48, 60), noise_std=3.4, seed=25)
    wing_near_lower_rgba = paint_bone_cap(wing_near_lower_rgba, 602, 238, 15.5, rim_rgb=(54, 53, 46), fill_rgb=(164, 158, 138))

    # 3f. Heavy Feathered Harpy Thighs & Limestone Shins + Huge Obsidian Talons!
    #     Use curved rounded dark slate-blue feather caps tucked tightly around hips (ZERO square corners in extreme die pose!)
    def fill_dark_feathers(rgba: np.ndarray, ext_mask: np.ndarray, base_rgb=(54, 68, 82), seed: int = 41) -> np.ndarray:
        out = rgba.copy()
        fill = ext_mask & (out[..., 3] < 28)
        if not fill.any():
            return out
        rng = np.random.default_rng(seed)
        grain = cv2.GaussianBlur(rng.normal(0.0, 4.0, size=(H, W)).astype(np.float32), (5, 5), 1.1)[..., None]
        col = np.array(base_rgb, dtype=np.float32)[None, None, :] + grain
        out[fill, :3] = np.clip(col, 0, 255).astype(np.uint8)[fill]
        out[fill, 3] = 255
        return out

    leg_far_upper_rgba = extract_rgba(hero, m_leg_far_upper)
    lfu_ext = (((xx - 454.0) / 42.0) ** 2 + ((yy - 738.0) / 22.0) ** 2) <= 1.0
    leg_far_upper_rgba = fill_dark_feathers(leg_far_upper_rgba, lfu_ext, (52, 66, 80), seed=26)

    leg_far_lower_rgba = extract_rgba(hero, m_leg_far_lower)
    lfl_ext = np.zeros((H, W), np.uint8)
    cv2.line(lfl_ext, (434, 816), (464, 786), 255, thickness=32)
    leg_far_lower_rgba = add_painted_extension(leg_far_lower_rgba, lfl_ext > 0, (148, 144, 128), noise_std=2.4, seed=27)
    leg_far_lower_rgba = paint_bone_cap(leg_far_lower_rgba, 448, 804, 16.0, rim_rgb=(54, 53, 46), fill_rgb=(152, 148, 130))

    leg_near_upper_rgba = extract_rgba(hero, m_leg_near_upper)
    lnu_ext = (((xx - 566.0) / 46.0) ** 2 + ((yy - 700.0) / 36.0) ** 2) <= 1.0
    leg_near_upper_rgba = fill_dark_feathers(leg_near_upper_rgba, lnu_ext, (56, 70, 84), seed=28)

    leg_near_lower_rgba = extract_rgba(hero, m_leg_near_lower)
    lnl_ext = np.zeros((H, W), np.uint8)
    cv2.line(lnl_ext, (558, 824), (568, 774), 255, thickness=38)
    leg_near_lower_rgba = add_painted_extension(leg_near_lower_rgba, lnl_ext > 0, (154, 150, 134), noise_std=2.4, seed=29)
    leg_near_lower_rgba = paint_bone_cap(leg_near_lower_rgba, 562, 812, 18.0, rim_rgb=(54, 53, 46), fill_rgb=(158, 154, 136))

    # 3g. Broad Fanning Tail + Serrated Spine (`tail_fan`, sits behind body_ribcage & leg_near_upper!)
    tail_fan_rgba = extract_rgba(hero, m_tail_fan)
    tf_ext = poly_mask(H, W, [(578, 636), (626, 642), (636, 806), (582, 770)])
    tail_fan_rgba = add_painted_extension(tail_fan_rgba, tf_ext, (44, 52, 62), noise_std=3.0, seed=30)
    tail_fan_rgba = paint_bone_cap(tail_fan_rgba, 612, 654, 15.0, rim_rgb=(54, 53, 46), fill_rgb=(152, 148, 130))

    # ------------------------------------------------------------------
    # 4. Save all 17 parts (14 creature parts? Wait: 14 creature + 3 VFX = 17!) + meta.json
    # ------------------------------------------------------------------
    creature_parts = {
        'wing_far_lower':  wing_far_lower_rgba,
        'wing_far_upper':  wing_far_upper_rgba,
        'tail_fan':        tail_fan_rgba,
        'leg_far_lower':   leg_far_lower_rgba,
        'leg_far_upper':   leg_far_upper_rgba,
        'leg_near_lower':  leg_near_lower_rgba,
        'leg_near_upper':  leg_near_upper_rgba,
        'body_ribcage':    body_ribcage_rgba,
        'eclipse_core':    eclipse_core_rgba,
        'neck':            neck_rgba,
        'jaw_lower':       jaw_lower_rgba,
        'head_upper':      head_upper_rgba,
        'wing_near_lower': wing_near_lower_rgba,
        'wing_near_upper': wing_near_upper_rgba,
    }

    meta = {}
    for name, img in creature_parts.items():
        meta[name] = crop_and_save(name, img)

    # 18th part: Dorsal downstroke near wing (`wing_near_down`), scaled 0.70 and anchored so
    # source shoulder condyle (178, 292) lands dead-on hero shoulder (462, 444)!
    wd_src = np.asarray(Image.open(SRC_DIR / 'eclipse_wing_near_down_rgba.png').convert('RGBA'))
    sc_wd = 0.70
    wd_nw = int(round(wd_src.shape[1] * sc_wd))
    wd_nh = int(round(wd_src.shape[0] * sc_wd))
    wd_rs = cv2.resize(wd_src, (wd_nw, wd_nh), interpolation=cv2.INTER_AREA)
    wd_ys, wd_xs = np.where(wd_rs[..., 3] > 6)
    assert len(wd_xs) > 0, 'wing_near_down is empty!'
    wd_pad = 4
    wd_x0 = max(0, int(wd_xs.min()) - wd_pad)
    wd_y0 = max(0, int(wd_ys.min()) - wd_pad)
    wd_x1 = min(wd_nw, int(wd_xs.max()) + wd_pad + 1)
    wd_y1 = min(wd_nh, int(wd_ys.max()) + wd_pad + 1)
    wd_crop = wd_rs[wd_y0:wd_y1, wd_x0:wd_x1].copy()
    Image.fromarray(wd_crop).save(PARTS_DIR / 'wing_near_down.png', optimize=True)
    sh_rs_x = 178.0 * (wd_nw / wd_src.shape[1])
    sh_rs_y = 292.0 * (wd_nh / wd_src.shape[0])
    wd_x = int(round(462.0 - (sh_rs_x - wd_x0)))
    wd_y = int(round(444.0 - (sh_rs_y - wd_y0)))
    meta['wing_near_down'] = {'x': wd_x, 'y': wd_y, 'w': int(wd_x1 - wd_x0), 'h': int(wd_y1 - wd_y0)}

    # 19th part: Far/background-side downstroke wing (`wing_far_down`), subtle atmospheric depth shading
    # (RGB * (0.87, 0.89, 0.93)), scaled 0.50 and anchored so source shoulder (836, 240) lands dead-on hero far shoulder (316, 434)!
    wfd_src = np.asarray(Image.open(SRC_DIR / 'eclipse_wing_far_down_rgba.png').convert('RGBA'))
    sc_wfd = 0.50
    wfd_nw = int(round(wfd_src.shape[1] * sc_wfd))
    wfd_nh = int(round(wfd_src.shape[0] * sc_wfd))
    wfd_rs = cv2.resize(wfd_src, (wfd_nw, wfd_nh), interpolation=cv2.INTER_AREA).astype(np.float32)
    wfd_rs[..., 0] *= 0.87
    wfd_rs[..., 1] *= 0.89
    wfd_rs[..., 2] *= 0.93
    wfd_rs = np.clip(wfd_rs, 0, 255).astype(np.uint8)
    wfd_ys, wfd_xs = np.where(wfd_rs[..., 3] > 6)
    assert len(wfd_xs) > 0, 'wing_far_down is empty!'
    wfd_pad = 4
    wfd_x0 = max(0, int(wfd_xs.min()) - wfd_pad)
    wfd_y0 = max(0, int(wfd_ys.min()) - wfd_pad)
    wfd_x1 = min(wfd_nw, int(wfd_xs.max()) + wfd_pad + 1)
    wfd_y1 = min(wfd_nh, int(wfd_ys.max()) + wfd_pad + 1)
    wfd_crop = wfd_rs[wfd_y0:wfd_y1, wfd_x0:wfd_x1].copy()
    Image.fromarray(wfd_crop).save(PARTS_DIR / 'wing_far_down.png', optimize=True)
    wfd_sh_x = 836.0 * (wfd_nw / wfd_src.shape[1])
    wfd_sh_y = 240.0 * (wfd_nh / wfd_src.shape[0])
    wfd_x = int(round(316.0 - (wfd_sh_x - wfd_x0)))
    wfd_y = int(round(434.0 - (wfd_sh_y - wfd_y0)))
    meta['wing_far_down'] = {'x': wfd_x, 'y': wfd_y, 'w': int(wfd_x1 - wfd_x0), 'h': int(wfd_y1 - wfd_y0)}

    for fx_name in ('fx_corona_ring', 'fx_solar_bite', 'fx_eclipse_slash'):
        fx_img, fx_x, fx_y = fx_parts[fx_name]
        Image.fromarray(fx_img).save(PARTS_DIR / f'{fx_name}.png', optimize=True)
        meta[fx_name] = {'x': int(fx_x), 'y': int(fx_y), 'w': int(fx_img.shape[1]), 'h': int(fx_img.shape[0])}

    (PARTS_DIR / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Saved {len(meta)} modular EclipseDevourer V5.5 parts to {PARTS_DIR}')
    for k in ORDER:
        v = meta[k]
        print(f'  {k:18s}: x={v["x"]:4d} y={v["y"]:4d} w={v["w"]:4d} h={v["h"]:4d}')

    # ------------------------------------------------------------------
    # 5. Reconstruction Diff + Visual Parts Audit Sheet
    # ------------------------------------------------------------------
    recon = np.zeros((H, W, 4), dtype=np.uint8)
    for name in ORDER:
        if name.startswith('fx_') or name in ('wing_near_down', 'wing_far_down'):
            continue
        p = np.asarray(Image.open(PARTS_DIR / f'{name}.png').convert('RGBA'))
        m = meta[name]
        recon[m['y']:m['y'] + m['h'], m['x']:m['x'] + m['w']] = alpha_over(
            recon[m['y']:m['y'] + m['h'], m['x']:m['x'] + m['w']], p
        )

    diff = np.abs(hero[..., :3].astype(np.float32) - recon[..., :3].astype(np.float32)).mean(axis=2)
    miss = (hero[..., 3] > 60) & (recon[..., 3] < 40)
    missed_px = int(miss.sum())
    # Verify hollow ribcage center is 100% transparent in body_ribcage!
    hollow_opaque = int((body_ribcage_rgba[..., 3][563:652, 386:474] > 14).sum())
    print(f'Reconstruction audit: missed_hero_px={missed_px}, mean_rgb_diff={float(diff[opaque].mean()):.2f}, hollow_center_opaque={hollow_opaque}')
    if missed_px > 0:
        mys, mxs = np.where(miss)
        print(f'  Missed bbox: x=[{mxs.min()}..{mxs.max()}], y=[{mys.min()}..{mys.max()}]')

    def on_dark(rgba, size=480):
        bg = np.full((rgba.shape[0], rgba.shape[1], 3), (30, 34, 42), dtype=np.float32)
        aa = rgba[..., 3:4].astype(np.float32) / 255.0
        comp = np.clip(rgba[..., :3].astype(np.float32) * aa + bg * (1.0 - aa), 0, 255).astype(np.uint8)
        return cv2.resize(comp, (size, size), interpolation=cv2.INTER_AREA)

    ov1 = on_dark(hero, 480)
    ov2 = on_dark(recon, 480)
    sc_ov = 480.0 / 1024.0
    for pname, (px, py) in PIVOTS.items():
        if pname.startswith('fx_'):
            continue
        sx, sy = int(round(px * sc_ov)), int(round(py * sc_ov))
        cv2.circle(ov2, (sx, sy), 5, (255, 196, 64), 1, cv2.LINE_AA)
        cv2.line(ov2, (sx - 7, sy), (sx + 7, sy), (90, 255, 220), 1)
        cv2.line(ov2, (sx, sy - 7), (sx, sy + 7), (90, 255, 220), 1)

    # Panel 3: Hollow Cathedral Ribcage Cavity (orb removed, 100% transparent checker through center!)
    rib_bg = np.zeros((H, W, 3), dtype=np.float32)
    cy_g, cx_g = np.mgrid[0:H, 0:W]
    chk = (((cx_g // 24) + (cy_g // 24)) % 2) == 0
    rib_bg[chk] = (48, 56, 72)
    rib_bg[~chk] = (32, 38, 48)
    ra = body_ribcage_rgba[..., 3:4].astype(np.float32) / 255.0
    rib_vis = np.clip(body_ribcage_rgba[..., :3].astype(np.float32) * ra + rib_bg * (1.0 - ra), 0, 255).astype(np.uint8)
    ov3 = cv2.resize(rib_vis[380:760, 280:660], (480, 480), interpolation=cv2.INTER_AREA)

    # Panel 4: All 3 VFX aligned over reconstructed colossal raptor (showing concentric fx_corona_ring!)
    fx_comp = np.zeros((H, W, 4), dtype=np.uint8)
    for name in ORDER:
        if name in ('wing_near_down', 'wing_far_down'):
            continue
        im = np.asarray(Image.open(PARTS_DIR / f'{name}.png').convert('RGBA'))
        m = meta[name]
        x0, y0 = max(0, m['x']), max(0, m['y'])
        x1, y1 = min(W, m['x'] + m['w']), min(H, m['y'] + m['h'])
        sx0, sy0 = x0 - m['x'], y0 - m['y']
        if x1 > x0 and y1 > y0:
            fx_comp[y0:y1, x0:x1] = alpha_over(fx_comp[y0:y1, x0:x1], im[sy0:sy0 + (y1 - y0), sx0:sx0 + (x1 - x0)])
    ov4 = on_dark(fx_comp, 480)

    for im, lbl in [
        (ov1, '1. Original V3 Colossal Raptor RGBA'),
        (ov2, f'2. Recon (miss={missed_px}px) + Joint Pivots'),
        (ov3, f'3. Hollow Ribcage (center_px={hollow_opaque}, 100% Transp)'),
        (ov4, '4. All 3 VFX Anchor Preview (Corona Concentric!)'),
    ]:
        cv2.putText(im, lbl, (10, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.48, (255, 238, 175), 1, cv2.LINE_AA)
        cv2.rectangle(im, (0, 0), (479, 479), (72, 78, 96), 1)

    # Build crisp 4x5 parts gallery (18 parts + dorsal anchor overlay + summary tile = 20 tiles)
    tiles = []
    TW, TH = 250, 220
    for name in ORDER:
        im = np.asarray(Image.open(PARTS_DIR / f'{name}.png').convert('RGBA'))
        ih, iw = im.shape[:2]
        m = meta[name]
        sc = min((TW - 24.0) / max(iw, 1), (TH - 40.0) / max(ih, 1))
        nw, nh = max(1, int(round(iw * sc))), max(1, int(round(ih * sc)))
        rs = cv2.resize(im, (nw, nh), interpolation=cv2.INTER_AREA)
        tile = np.full((TH, TW, 3), (32, 36, 44), dtype=np.float32)
        ox = (TW - nw) // 2
        oy = 26 + ((TH - 30) - nh) // 2
        aa = rs[..., 3:4].astype(np.float32) / 255.0
        tile[oy:oy + nh, ox:ox + nw] = rs[..., :3].astype(np.float32) * aa + tile[oy:oy + nh, ox:ox + nw] * (1.0 - aa)
        t8 = np.clip(tile, 0, 255).astype(np.uint8)
        cv2.rectangle(t8, (ox, oy), (ox + nw - 1, oy + nh - 1), (86, 118, 148), 1)
        if name in PIVOTS:
            px, py = PIVOTS[name]
            tx = int(round(ox + (px - m['x']) * sc))
            ty = int(round(oy + (py - m['y']) * sc))
            if 0 <= tx < TW and 0 <= ty < TH:
                cv2.circle(t8, (tx, ty), 5, (255, 196, 64), 1, cv2.LINE_AA)
                cv2.line(t8, (tx - 9, ty), (tx + 9, ty), (70, 255, 220), 1)
                cv2.line(t8, (tx, ty - 9), (tx, ty + 9), (70, 255, 220), 1)
        cv2.putText(t8, f'{name} ({iw}x{ih})', (6, 18), cv2.FONT_HERSHEY_SIMPLEX, 0.42, (245, 232, 182), 1, cv2.LINE_AA)
        cv2.rectangle(t8, (0, 0), (TW - 1, TH - 1), (66, 72, 88), 1)
        tiles.append(t8)

    # Dual-wing dorsal downstroke anchor overlay tile (showing BOTH wing_near_down & wing_far_down pinned dead-on shoulders!)
    dorsal_comp = np.zeros((H, W, 4), dtype=np.uint8)
    for name in ORDER:
        if name.startswith('fx_') or name in ('wing_near_lower', 'wing_near_upper', 'wing_far_lower', 'wing_far_upper'):
            continue
        im = np.asarray(Image.open(PARTS_DIR / f'{name}.png').convert('RGBA'))
        m = meta[name]
        x0, y0 = max(0, m['x']), max(0, m['y'])
        x1, y1 = min(W, m['x'] + m['w']), min(H, m['y'] + m['h'])
        sx0, sy0 = x0 - m['x'], y0 - m['y']
        if x1 > x0 and y1 > y0:
            dorsal_comp[y0:y1, x0:x1] = alpha_over(dorsal_comp[y0:y1, x0:x1], im[sy0:sy0 + (y1 - y0), sx0:sx0 + (x1 - x0)])
    dc_rgb = on_dark(dorsal_comp, TH - 28)
    dc_tile = np.full((TH, TW, 3), (30, 34, 42), dtype=np.uint8)
    ox_dc = (TW - dc_rgb.shape[1]) // 2
    dc_tile[24:24 + dc_rgb.shape[0], ox_dc:ox_dc + dc_rgb.shape[1]] = dc_rgb
    cv2.putText(dc_tile, 'V5.5 Dual-Wing Down Fit', (8, 18), cv2.FONT_HERSHEY_SIMPLEX, 0.44, (245, 232, 182), 1, cv2.LINE_AA)
    cv2.rectangle(dc_tile, (0, 0), (TW - 1, TH - 1), (66, 72, 88), 1)
    tiles.append(dc_tile)

    sum_tile = np.full((TH, TW, 3), (26, 30, 38), dtype=np.uint8)
    for i, line in enumerate([
        'EclipseDevourer V5.5',
        f'Total Parts: {len(ORDER)}',
        f'Missed Hero px: {missed_px}',
        f'Mean RGB diff: {float(diff[opaque].mean()):.2f}',
        'Orb center: (430, 607)',
        f'Hollow Cavity: {hollow_opaque}px',
    ]):
        cv2.putText(sum_tile, line, (14, 38 + i * 28), cv2.FONT_HERSHEY_SIMPLEX, 0.48, (130, 245, 210), 1, cv2.LINE_AA)
    cv2.rectangle(sum_tile, (0, 0), (TW - 1, TH - 1), (66, 72, 88), 1)
    tiles.append(sum_tile)

    gal = np.vstack([np.hstack(tiles[r * 7:(r + 1) * 7]) for r in range(3)])
    top_row = cv2.resize(np.hstack([ov1, ov2, ov3, ov4]), (gal.shape[1], int(round(480 * gal.shape[1] / 1920.0))),
                         interpolation=cv2.INTER_AREA)
    audit = np.vstack([top_row, gal])
    Image.fromarray(audit).save(OUT_DIR / 'parts_audit.png')
    Image.fromarray(gal).save(OUT_DIR / 'parts_gallery.png')
    print('Saved out/parts_audit.png & out/parts_gallery.png')


if __name__ == '__main__':
    main()
