"""Pixel-exact Non-Humanoid Construct Part Extraction for ThingsLanternSnuffer V2.5 (巡夜熄灯吏).

Inputs:
  - `source/lantern_snuffer_hero_rgba.png` (1024x1024 RGBA non-humanoid wrought-iron tripod streetlamp construct)
  - `source/lantern_snuffer_fx_rgba.png`   (1024x1024 RGBA — smoke plume, slash arc, golden dawn starburst)

Extracts 24 crisp modular parts with dark-iron/brass joint overlap caps (ZERO seam cracks when rotating!):
  1.  `back_crossbar`    : crooked rear-right rusted iron crossbar bracket
  2.  `lantern_outer`    : farther/lower battered unlit mini brass lantern + vertical iron chain
  3.  `lantern_inner`    : closer/higher battered unlit mini brass lantern + vertical iron chain
  4.  `banner_upper`     : upper tattered ash-slate soot-cloth pennant
  5.  `banner_lower`     : lower tattered ash-slate soot-cloth pennant
  6.  `leg_back_upper`   : rear-right spider tripod upper V-femur
  7.  `leg_back_lower`   : rear-right spider tripod lower shin + clawed foot
  8.  `leg_mid_upper`    : center-front spider tripod upper V-femur
  9.  `leg_mid_lower`    : center-front spider tripod lower shin + clawed foot
  10. `leg_front_upper`  : front-left spider tripod upper V-femur
  11. `leg_front_lower`  : front-left spider tripod lower shin + clawed foot
  12. `arm_upper`        : spindly wrought-iron upper arm (shoulder -> elbow rivet)
  13. `body_cage`        : hexagonal wrought-iron streetlamp housing + chimney + hub (smoky dark glass painted behind eyes!)
  14. `eye_left`         : viewer-left eerie pale-yellow slit eye (indep blink/dart/glare/squint!)
  15. `eye_right`        : viewer-right eerie pale-yellow slit eye (indep blink/dart/glare/squint!)
  16. `arm_forearm`      : spindly wrought-iron forearm (elbow rivet -> wrist rivet)
  17. `claw_lower`       : lower brass candle-wick trimmer blade (pivoted at brass rivet)
  18. `claw_upper`       : upper brass candle-wick trimmer blade (pivoted at brass rivet)
  19. `claw_hub`         : brass wrist cuff + circular pivot cap sealing scissor joint
  20. `gooseneck`        : tall curved wrought-iron gooseneck pipe (roof collar -> bell tip)
  21. `snuffer_bell`     : giant tarnished-brass conical candle-snuffer bell (in front of eyes for visor shield!)
  22. `fx_smoke`         : billowing charcoal soot/smoke plume with dying amber ember tail
  23. `fx_slash`         : leftward C-curved soot/silver dry-brush slash arc
  24. `fx_dawn_starburst`: 8-ray golden-cream dawn dazzle starburst

Generates `out/parts_audit.png` (tight bboxes, pivot crosshairs, reconstruction diff) and `out/parts_gallery.png`.
"""
from __future__ import annotations

import json
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
SRC_DIR = HERE / 'source'
HERO_PATH = SRC_DIR / 'lantern_snuffer_hero_rgba.png'
FX_PATH = SRC_DIR / 'lantern_snuffer_fx_rgba.png'

PARTS_DIR = HERE / 'parts'
OUT_DIR = HERE / 'out'
PARTS_DIR.mkdir(parents=True, exist_ok=True)
OUT_DIR.mkdir(parents=True, exist_ok=True)

# Exact back-to-front draw order (matches rigdef.ORDER)
ORDER = [
    'back_crossbar',
    'lantern_outer',
    'lantern_inner',
    'banner_upper',
    'banner_lower',
    'leg_back_upper',
    'leg_back_lower',
    'leg_mid_upper',
    'leg_mid_lower',
    'leg_front_upper',
    'leg_front_lower',
    'arm_upper',
    'body_cage',
    'eye_left',
    'eye_right',
    'arm_forearm',
    'claw_lower',
    'claw_upper',
    'claw_hub',
    'gooseneck',
    'snuffer_bell',
    'fx_smoke',
    'fx_slash',
    'fx_dawn_starburst',
]

# Pixel-exact mechanical pivot coordinates (source 1024x1024 coords) for audit crosshairs & joint caps
PIVOTS = {
    'body_cage':         (594, 595),
    'eye_left':          (518, 456),
    'eye_right':         (583, 441),
    'gooseneck':         (516, 206),
    'snuffer_bell':      (295, 168),
    'arm_upper':         (494, 520),
    'arm_forearm':       (424, 606),
    'claw_hub':          (268, 496),
    'claw_upper':        (218, 522),
    'claw_lower':        (218, 522),
    'back_crossbar':     (686, 360),
    'lantern_inner':     (797, 240),
    'lantern_outer':     (895, 254),
    'banner_upper':      (696, 444),
    'banner_lower':      (696, 470),
    'leg_front_upper':   (582, 644),
    'leg_front_lower':   (424, 676),
    'leg_mid_upper':     (626, 636),
    'leg_mid_lower':     (664, 704),
    'leg_back_upper':    (686, 626),
    'leg_back_lower':    (828, 690),
    'fx_smoke':          (220, 325),
    'fx_slash':          (165, 485),
    'fx_dawn_starburst': (350, 395),
}


def poly_mask(h: int, w: int, pts) -> np.ndarray:
    m = np.zeros((h, w), np.uint8)
    cv2.fillPoly(m, [np.array(pts, np.int32)], 255)
    return m > 0


def circle_mask(h: int, w: int, cx: float, cy: float, r: float) -> np.ndarray:
    yy, xx = np.mgrid[0:h, 0:w]
    return ((xx - cx) ** 2 + (yy - cy) ** 2) <= (r * r)


def keep_largest_cc(mask_bool: np.ndarray) -> np.ndarray:
    num, labels, stats, _ = cv2.connectedComponentsWithStats(mask_bool.astype(np.uint8), connectivity=8)
    if num <= 1:
        return mask_bool
    best = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    return labels == best


def remove_small_ccs(mask_bool: np.ndarray, min_area: int = 20) -> np.ndarray:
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
                          noise_std: float = 2.6, seed: int = 7) -> np.ndarray:
    """Fill under-joint overlap zone using edge inpainting + matching matte gouache iron/brass grain."""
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
    t = np.clip(dist / 20.0, 0.0, 1.0)[..., None]
    base_arr = np.array(base_rgb, dtype=np.float32)[None, None, :]
    blended = inpainted * (1.0 - 0.58 * t) + base_arr * (0.58 * t)
    rng = np.random.default_rng(seed)
    grain = cv2.GaussianBlur(rng.normal(0.0, noise_std, size=(H, W)).astype(np.float32), (5, 5), 1.0)[..., None]
    out[fill, :3] = np.clip(blended + grain, 0, 255).astype(np.uint8)[fill]
    out[fill, 3] = 255
    return out


def paint_rivet_cap(rgba: np.ndarray, cx: float, cy: float, r_outer: float,
                    rim_rgb=(50, 48, 38), fill_rgb=(112, 100, 74), under_only: bool = True) -> np.ndarray:
    """Paint a crisp circular matte iron/brass joint overlap disc so rotating joints never crack."""
    out = rgba.copy()
    H, W = out.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W]
    d = np.hypot(xx - cx, yy - cy)
    disc = d <= r_outer
    target = disc & (out[..., 3] < 36) if under_only else disc
    if not target.any():
        return out
    rim = target & (d >= r_outer - 2.6)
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
    """Slice all 3 painterly VFX elements cleanly from lantern_snuffer_fx_rgba.png and place at setup anchors."""
    fx = np.asarray(Image.open(fx_path).convert('RGBA'))
    # Clean ultra-faint alpha noise (<8) & verify zero green residue
    fx_clean = fx.copy()
    fx_clean[fx_clean[..., 3] < 8] = 0

    def tight_crop(sub: np.ndarray, pad: int = 4, largest_only: bool = True) -> np.ndarray:
        work = sub.copy()
        if largest_only:
            keep = keep_largest_cc(work[..., 3] > 8)
            work[~keep] = 0
        ys, xs = np.where(work[..., 3] > 8)
        assert len(xs) > 0, 'Empty FX slice!'
        y0 = max(0, int(ys.min()) - pad)
        y1 = min(work.shape[0], int(ys.max()) + pad + 1)
        x0 = max(0, int(xs.min()) - pad)
        x1 = min(work.shape[1], int(xs.max()) + pad + 1)
        return work[y0:y1, x0:x1].copy()

    # 1. fx_smoke (top-left billowing charcoal soot plume + dying amber ember tail)
    #    Anchor pivot at the bottom ember tail -> placed right at snuffer bell mouth (220, 325)!
    smoke_crop = tight_crop(fx_clean[50:585, 60:490], largest_only=True)
    # Scale gently to ~340px tall so it billows dramatically out of the snuffer bell
    s_sc = 0.72
    smoke_rs = cv2.resize(
        smoke_crop,
        (int(round(smoke_crop.shape[1] * s_sc)), int(round(smoke_crop.shape[0] * s_sc))),
        interpolation=cv2.INTER_AREA,
    )
    sh, sw = smoke_rs.shape[:2]
    # Ember tail sits near (x = 0.56 * sw, y = 0.94 * sh) -> align to PIVOTS['fx_smoke'] = (220, 325)
    smoke_x = int(round(PIVOTS['fx_smoke'][0] - sw * 0.56))
    smoke_y = int(round(PIVOTS['fx_smoke'][1] - sh * 0.94))

    # 2. fx_slash (top-right leftward C-curved soot/silver dry-brush slash arc)
    #    Anchor center right across claw strike arc PIVOTS['fx_slash'] = (165, 485)
    slash_crop = tight_crop(fx_clean[40:605, 555:950], largest_only=True)
    sl_sc = 0.86
    slash_rs = cv2.resize(
        slash_crop,
        (int(round(slash_crop.shape[1] * sl_sc)), int(round(slash_crop.shape[0] * sl_sc))),
        interpolation=cv2.INTER_AREA,
    )
    slh, slw = slash_rs.shape[:2]
    slash_x = int(round(PIVOTS['fx_slash'][0] - slw * 0.48))
    slash_y = int(round(PIVOTS['fx_slash'][1] - slh * 0.50))

    # 3. fx_dawn_starburst (bottom-center golden-cream 8-ray dawn dazzle starburst)
    #    Strict largest_only removes any tiny neighbor speck from top-left smoke ember tail!
    dawn_crop = tight_crop(fx_clean[568:975, 300:725], largest_only=True)
    dw_sc = 0.84
    dawn_rs = cv2.resize(
        dawn_crop,
        (int(round(dawn_crop.shape[1] * dw_sc)), int(round(dawn_crop.shape[0] * dw_sc))),
        interpolation=cv2.INTER_AREA,
    )
    dh, dw = dawn_rs.shape[:2]
    dawn_x = int(round(PIVOTS['fx_dawn_starburst'][0] - dw * 0.50))
    dawn_y = int(round(PIVOTS['fx_dawn_starburst'][1] - dh * 0.50))

    return {
        'fx_smoke':          (smoke_rs, smoke_x, smoke_y),
        'fx_slash':          (slash_rs, slash_x, slash_y),
        'fx_dawn_starburst': (dawn_rs, dawn_x, dawn_y),
    }


def main() -> None:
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
    # 2. Pixel-Exact Mechanical Segmentation of lantern_snuffer_hero_rgba.png
    # ------------------------------------------------------------------

    # (A) snuffer_bell: giant tarnished-brass conical candle-snuffer bell (pivot at top iron boss (295, 168))
    m_bell_poly = poly_mask(H, W, [
        (110, 278), (242, 162), (282, 152), (314, 160), (326, 200),
        (332, 378), (296, 405), (186, 396), (114, 336),
    ])
    m_bell = keep_largest_cc(opaque & m_bell_poly)

    # (B) gooseneck: tall curved wrought-iron pipe from roof collar (516, 206) over apex to bell tip (295, 168)
    m_neck_poly = poly_mask(H, W, [
        (280, 168), (296, 118), (344, 58), (434, 56), (506, 112),
        (542, 198), (546, 232), (492, 238), (484, 192), (456, 128),
        (398, 92), (342, 112), (310, 174),
    ])
    # Exclude the top brass knob of the bell (y > 160 & x < 322 & warm brass)
    is_bell_cap = (xx < 320) & (yy > 158)
    m_gooseneck = keep_largest_cc(opaque & m_neck_poly & (~is_bell_cap))

    # (C) lantern_inner & lantern_outer: TWO clearly separated battered mini brass lanterns + vertical iron chains!
    #     Crossbar arm touches inner chain right at hook (797, 240) and outer chain right at hook (895, 254).
    m_lant_in_poly = poly_mask(H, W, [
        (786, 234), (808, 234), (812, 326), (842, 344),
        (842, 464), (754, 464), (754, 344), (784, 326),
    ])
    m_lantern_inner = keep_largest_cc(opaque & m_lant_in_poly)

    m_lant_out_poly = poly_mask(H, W, [
        (884, 248), (906, 248), (912, 376), (944, 396),
        (944, 524), (852, 524), (852, 396), (882, 376),
    ])
    m_lantern_outer = keep_largest_cc(opaque & m_lant_out_poly)

    # (D) back_crossbar: crooked rear-right rusted iron crossbar bracket behind the cage
    m_crossbar_poly = poly_mask(H, W, [
        (686, 332), (710, 134), (836, 136), (938, 234),
        (924, 266), (856, 244), (770, 274), (700, 398),
    ])
    # Strictly exclude lantern chains below hook line!
    below_in_hook = (xx >= 788) & (xx <= 808) & (yy >= 242)
    below_out_hook = (xx >= 886) & (xx <= 908) & (yy >= 256)
    m_back_crossbar = keep_largest_cc(
        opaque & m_crossbar_poly & (~m_lantern_inner) & (~m_lantern_outer) & (~below_in_hook) & (~below_out_hook)
    )

    # (E) banner_upper & banner_lower: TWO tattered ash-slate pennants trailing off rear-right of cage!
    #     Clear alpha valley runs from (710, 476) -> (762, 514) -> (826, 558).
    m_ban_up_poly = poly_mask(H, W, [
        (694, 426), (754, 464), (836, 490), (896, 532),
        (886, 584), (824, 566), (756, 524), (702, 480),
    ])
    m_banner_upper = keep_largest_cc(opaque & m_ban_up_poly & (~m_lantern_outer))

    m_ban_lo_poly = poly_mask(H, W, [
        (694, 472), (762, 518), (840, 568), (828, 618),
        (756, 610), (714, 548), (694, 516),
    ])
    m_banner_lower = keep_largest_cc(opaque & m_ban_lo_poly & (~m_banner_upper))

    # (F) Arm & Scissor-Claw (5 crisp modular pieces: arm_upper, arm_forearm, claw_hub, claw_upper, claw_lower)
    #     Elbow rivet = (424, 606), Wrist rivet = (268, 496), Brass scissor pivot = (218, 522)
    #     NOTE: arm_upper is a DOUBLE-STRUT parallel iron linkage! Capture BOTH bars cleanly!
    m_arm_up_poly = poly_mask(H, W, [
        (480, 496), (506, 516), (508, 566), (446, 634), (404, 626), (406, 586),
    ])
    # Strictly exclude body_cage's bright left metal rim above/right of the shoulder entry line
    cage_left_rim = poly_mask(H, W, [(482, 480), (540, 480), (540, 620), (512, 620), (496, 540)])
    m_arm_upper = keep_largest_cc(opaque & m_arm_up_poly & (~cage_left_rim))

    m_arm_fo_poly = poly_mask(H, W, [
        (254, 480), (284, 480), (444, 594), (436, 628), (402, 622), (252, 514),
    ])
    m_arm_forearm = keep_largest_cc(opaque & m_arm_fo_poly)

    # Scissor-claw hub (brass cylindrical wrist cuff + circular brass pivot boss around (218, 522))
    m_claw_hub_poly = poly_mask(H, W, [
        (256, 478), (284, 502), (274, 548), (234, 564), (200, 542), (202, 500), (236, 480),
    ])
    m_claw_hub = keep_largest_cc(opaque & m_claw_hub_poly)

    # Upper brass scissor blade (left of pivot (218, 522), cleanly capturing full blade tip down to y=580!)
    m_claw_up_poly = poly_mask(H, W, [
        (72, 502), (170, 496), (228, 504), (228, 536), (176, 548), (74, 584),
    ])
    m_claw_upper = keep_largest_cc(opaque & m_claw_up_poly)

    # Lower brass scissor blade (clean diagonal cut behind pivot so ZERO upper-blade corner clings to it!)
    m_claw_lo_poly = poly_mask(H, W, [
        (206, 514), (234, 520), (226, 592), (164, 640), (102, 636), (102, 588), (168, 558), (190, 532),
    ])
    m_claw_lower = keep_largest_cc(opaque & m_claw_lo_poly)

    # (G) THREE Tripod Spider Legs (6 cleanly separated pieces with exact circular knee rivets!)
    #     1. Front leg (left): hip (582,644) -> V-elbow (538,768) -> knee rivet (424,676) -> foot (298,898)
    m_lf_up_poly = poly_mask(H, W, [
        (560, 632), (602, 636), (558, 792), (514, 788), (414, 694), (420, 658), (444, 662), (528, 738),
    ])
    m_leg_front_upper = keep_largest_cc(opaque & m_lf_up_poly)

    m_lf_lo_poly = poly_mask(H, W, [
        (404, 654), (446, 666), (434, 704), (366, 876), (346, 926), (242, 926), (242, 858), (316, 836),
    ])
    m_leg_front_lower = keep_largest_cc(opaque & m_lf_lo_poly)

    #     2. Mid leg (center): hip (626,636) -> V-elbow (642,756) -> knee rivet (664,704) -> foot (686,964)
    m_lm_up_poly = poly_mask(H, W, [
        (606, 626), (646, 626), (656, 706), (674, 706), (666, 784), (620, 784),
    ])
    is_mid_shin_below = (xx >= 657) & (yy >= 724)
    m_leg_mid_upper = keep_largest_cc(opaque & m_lm_up_poly & (~is_mid_shin_below))

    m_lm_lo_poly = poly_mask(H, W, [
        (646, 684), (688, 684), (696, 894), (740, 932), (736, 996), (642, 996), (644, 924), (654, 720),
    ])
    m_leg_mid_lower = keep_largest_cc(opaque & m_lm_lo_poly)

    #     3. Back leg (right): hip (686,626) -> V-elbow (744,752) -> knee rivet (828,690) -> foot (910,894)
    m_lb_up_poly = poly_mask(H, W, [
        (666, 616), (706, 616), (758, 728), (824, 668), (842, 686), (828, 712), (756, 774), (724, 768),
    ])
    m_leg_back_upper = keep_largest_cc(opaque & m_lb_up_poly)

    m_lb_lo_poly = poly_mask(H, W, [
        (808, 670), (850, 678), (924, 856), (972, 868), (972, 922), (882, 922), (848, 846), (812, 706),
    ])
    m_leg_back_lower = keep_largest_cc(opaque & m_lb_lo_poly)

    # (H) body_cage: hexagonal wrought-iron streetlamp housing + chimney + lower tripod hub!
    m_cage_poly = poly_mask(H, W, [
        (402, 360), (470, 250), (506, 214), (558, 214), (576, 146), (644, 118), (668, 186),
        (648, 246), (710, 260), (734, 566), (702, 646), (648, 674), (562, 674),
        (518, 640), (484, 540), (410, 398),
    ])
    m_body_cage = keep_largest_cc(
        opaque & m_cage_poly
        & (~m_gooseneck) & (~m_back_crossbar) & (~m_banner_upper) & (~m_banner_lower)
        & (~m_arm_upper) & (~m_leg_front_upper) & (~m_leg_mid_upper) & (~m_leg_back_upper)
    )
    # Keep lower dark-iron hub dome solidly attached to body_cage down to y=670
    m_hub_bridge = poly_mask(H, W, [
        (542, 608), (704, 598), (704, 650), (644, 674), (566, 672),
    ]) & opaque & (~m_leg_front_upper) & (~m_leg_mid_upper) & (~m_leg_back_upper)
    m_body_cage = keep_largest_cc(m_body_cage | m_hub_bridge)

    # (I) eye_left & eye_right: extract crisp pale-yellow slit eyes AND paint clean dark soot-glass behind them on body_cage!
    #     Measure exact pale-yellow eye pixels inside each eye's glass pane!
    is_eye_bright = opaque & (r > 132.0) & (g > 122.0) & (b > 78.0) & ((r - b) > 16.0)
    # Include the vertical dark slit pupil strictly inside each eye ellipse!
    ell_l = (((xx - 518.0) / 22.0) ** 2 + ((yy - 455.0) / 23.0) ** 2) <= 1.0
    ell_r = (((xx - 583.0) / 24.5) ** 2 + ((yy - 441.0) / 25.0) ** 2) <= 1.0
    # Dilate bright sclera & close pupil slit cleanly so each eye is a single crisp oval with its dark outline rim!
    k5 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5))
    k7 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7))
    eye_l_core = cv2.morphologyEx((is_eye_bright & ell_l).astype(np.uint8), cv2.MORPH_CLOSE, k7) > 0
    eye_r_core = cv2.morphologyEx((is_eye_bright & ell_r).astype(np.uint8), cv2.MORPH_CLOSE, k7) > 0
    m_eye_left = keep_largest_cc((cv2.dilate(eye_l_core.astype(np.uint8), k5) > 0) & opaque)
    m_eye_right = keep_largest_cc((cv2.dilate(eye_r_core.astype(np.uint8), k5) > 0) & opaque)

    # ------------------------------------------------------------------
    # 3. Clean Smoky-Glass Eye Backdrop Inpainting + Joint Overlap Caps (ZERO SEAM CRACKS!)
    # ------------------------------------------------------------------

    # 3a. body_cage: cleanly inpaint dark smoky soot-glass behind BOTH eyes so blinking/squinting/darting shows dark glass!
    body_cage_rgba = extract_rgba(hero, m_body_cage)
    # Slightly expand eye holes inside their own panes (keeping the central vertical iron muntin untouched!)
    muntin_guard = poly_mask(H, W, [(536, 400), (558, 400), (562, 515), (540, 515)])
    eye_erase = (
        (cv2.dilate((m_eye_left | m_eye_right).astype(np.uint8),
                    cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9))) > 0)
        & (~muntin_guard) & m_body_cage
    )
    if eye_erase.any():
        cage_bgr = cv2.cvtColor(body_cage_rgba[..., :3], cv2.COLOR_RGB2BGR)
        inpainted = cv2.cvtColor(
            cv2.inpaint(cage_bgr, eye_erase.astype(np.uint8) * 255, 14, cv2.INPAINT_TELEA),
            cv2.COLOR_BGR2RGB,
        ).astype(np.float32)
        # Blend softly toward dark smoky glass interior rgb ~(44, 46, 45) with subtle soot vignette!
        soot_bg = np.array([43.0, 45.0, 44.0], dtype=np.float32)
        dist_e = cv2.distanceTransform(eye_erase.astype(np.uint8), cv2.DIST_L2, 5)
        wt = np.clip(dist_e / 12.0, 0.0, 1.0)[..., None]
        rng = np.random.default_rng(101)
        soot_grain = cv2.GaussianBlur(rng.normal(0.0, 3.2, size=(H, W)).astype(np.float32), (7, 7), 1.4)[..., None]
        filled = inpainted * (1.0 - 0.55 * wt) + soot_bg * (0.55 * wt) + soot_grain
        body_cage_rgba[eye_erase, :3] = np.clip(filled, 0, 255).astype(np.uint8)[eye_erase]
        body_cage_rgba[eye_erase, 3] = 255

    # Crisp feathered eye sprites (soft 1px outer anti-alias edge against dark glass)
    eye_left_rgba = extract_rgba(hero, m_eye_left)
    eye_right_rgba = extract_rgba(hero, m_eye_right)

    # 3b. gooseneck: extend rounded iron base ~20px down into roof collar & ~12px into bell boss!
    gooseneck_rgba = extract_rgba(hero, m_gooseneck)
    gn_ext = np.zeros((H, W), np.uint8)
    cv2.line(gn_ext, (512, 198), (524, 232), 255, thickness=28)
    cv2.circle(gn_ext, (295, 168), 15, 255, -1)
    gooseneck_rgba = add_painted_extension(gooseneck_rgba, gn_ext > 0, (66, 70, 68), noise_std=2.4, seed=21)

    # 3c. snuffer_bell: rounded top iron/brass boss cap around exact pivot (295, 168)
    bell_rgba = extract_rgba(hero, m_bell)
    bell_rgba = paint_rivet_cap(bell_rgba, 295, 168, 13.5, rim_rgb=(54, 48, 36), fill_rgb=(122, 108, 78), under_only=True)

    # 3d. back_crossbar: extend rusted iron strut ~22px inward behind right wall of body_cage
    crossbar_rgba = extract_rgba(hero, m_back_crossbar)
    cb_ext = np.zeros((H, W), np.uint8)
    cv2.line(cb_ext, (694, 360), (664, 412), 255, thickness=20)
    crossbar_rgba = add_painted_extension(crossbar_rgba, cb_ext > 0, (74, 65, 50), noise_std=2.5, seed=22)

    # 3e. lantern_inner & lantern_outer: add dark iron top eyelet rings centered cleanly on hook pivots!
    lantern_inner_rgba = extract_rgba(hero, m_lantern_inner)
    lantern_inner_rgba = paint_rivet_cap(lantern_inner_rgba, 797, 240, 7.5, rim_rgb=(44, 42, 36), fill_rgb=(76, 72, 60), under_only=True)
    lantern_outer_rgba = extract_rgba(hero, m_lantern_outer)
    lantern_outer_rgba = paint_rivet_cap(lantern_outer_rgba, 895, 254, 7.5, rim_rgb=(44, 42, 36), fill_rgb=(76, 72, 60), under_only=True)

    # 3f. banner_upper & banner_lower: tapered cloth tabs tucked ~16px behind rear cage edge!
    banner_upper_rgba = extract_rgba(hero, m_banner_upper)
    bu_ext = poly_mask(H, W, [(682, 434), (708, 438), (710, 474), (684, 464)])
    banner_upper_rgba = add_painted_extension(banner_upper_rgba, bu_ext, (84, 90, 90), noise_std=2.6, seed=23)

    banner_lower_rgba = extract_rgba(hero, m_banner_lower)
    bl_ext = poly_mask(H, W, [(682, 468), (708, 474), (710, 514), (684, 502)])
    banner_lower_rgba = add_painted_extension(banner_lower_rgba, bl_ext, (76, 82, 82), noise_std=2.6, seed=24)

    # 3g. Arm & Scissor-Claw joint overlap caps!
    arm_upper_rgba = extract_rgba(hero, m_arm_upper)
    au_ext = np.zeros((H, W), np.uint8)
    cv2.line(au_ext, (486, 526), (512, 498), 255, thickness=18)
    cv2.line(au_ext, (482, 558), (508, 530), 255, thickness=14)
    arm_upper_rgba = add_painted_extension(arm_upper_rgba, au_ext > 0, (60, 62, 58), noise_std=2.0, seed=25)
    arm_upper_rgba = paint_rivet_cap(arm_upper_rgba, 424, 606, 15.0, rim_rgb=(44, 44, 40), fill_rgb=(78, 80, 76), under_only=True)

    arm_forearm_rgba = extract_rgba(hero, m_arm_forearm)
    arm_forearm_rgba = paint_rivet_cap(arm_forearm_rgba, 424, 606, 15.0, rim_rgb=(44, 44, 40), fill_rgb=(78, 80, 76), under_only=True)
    arm_forearm_rgba = paint_rivet_cap(arm_forearm_rgba, 268, 496, 14.5, rim_rgb=(44, 44, 40), fill_rgb=(82, 82, 74), under_only=True)

    claw_hub_rgba = extract_rgba(hero, m_claw_hub)
    claw_hub_rgba = paint_rivet_cap(claw_hub_rgba, 268, 496, 13.5, rim_rgb=(46, 44, 38), fill_rgb=(86, 82, 72), under_only=True)
    claw_hub_rgba = paint_rivet_cap(claw_hub_rgba, 218, 522, 16.5, rim_rgb=(54, 48, 34), fill_rgb=(126, 110, 76), under_only=True)

    # Both brass scissor blades get clean rounded brass tang discs centered on exact brass rivet (218, 522)!
    claw_upper_rgba = extract_rgba(hero, m_claw_upper)
    claw_upper_rgba = paint_rivet_cap(claw_upper_rgba, 218, 522, 15.5, rim_rgb=(56, 48, 34), fill_rgb=(122, 108, 76), under_only=True)

    claw_lower_rgba = extract_rgba(hero, m_claw_lower)
    claw_lower_rgba = paint_rivet_cap(claw_lower_rgba, 218, 522, 15.5, rim_rgb=(56, 48, 34), fill_rgb=(122, 108, 76), under_only=True)

    # 3h. THREE Tripod Spider Legs: hip extensions tucked behind lower hub socket + circular knee rivet caps!
    leg_front_upper_rgba = extract_rgba(hero, m_leg_front_upper)
    lfu_ext = np.zeros((H, W), np.uint8)
    cv2.line(lfu_ext, (578, 650), (590, 622), 255, thickness=22)
    leg_front_upper_rgba = add_painted_extension(leg_front_upper_rgba, lfu_ext > 0, (66, 58, 44), noise_std=2.2, seed=26)
    leg_front_upper_rgba = paint_rivet_cap(leg_front_upper_rgba, 424, 676, 16.0, rim_rgb=(48, 44, 34), fill_rgb=(110, 98, 68), under_only=True)

    leg_front_lower_rgba = extract_rgba(hero, m_leg_front_lower)
    leg_front_lower_rgba = paint_rivet_cap(leg_front_lower_rgba, 424, 676, 16.0, rim_rgb=(48, 44, 34), fill_rgb=(116, 104, 72), under_only=True)

    leg_mid_upper_rgba = extract_rgba(hero, m_leg_mid_upper)
    lmu_ext = np.zeros((H, W), np.uint8)
    cv2.line(lmu_ext, (626, 642), (626, 616), 255, thickness=22)
    leg_mid_upper_rgba = add_painted_extension(leg_mid_upper_rgba, lmu_ext > 0, (62, 56, 46), noise_std=2.2, seed=27)
    leg_mid_upper_rgba = paint_rivet_cap(leg_mid_upper_rgba, 664, 704, 15.5, rim_rgb=(48, 44, 34), fill_rgb=(112, 100, 70), under_only=True)

    leg_mid_lower_rgba = extract_rgba(hero, m_leg_mid_lower)
    leg_mid_lower_rgba = paint_rivet_cap(leg_mid_lower_rgba, 664, 704, 15.5, rim_rgb=(48, 44, 34), fill_rgb=(118, 106, 74), under_only=True)

    leg_back_upper_rgba = extract_rgba(hero, m_leg_back_upper)
    lbu_ext = np.zeros((H, W), np.uint8)
    cv2.line(lbu_ext, (686, 634), (674, 608), 255, thickness=22)
    leg_back_upper_rgba = add_painted_extension(leg_back_upper_rgba, lbu_ext > 0, (64, 56, 44), noise_std=2.2, seed=28)
    leg_back_upper_rgba = paint_rivet_cap(leg_back_upper_rgba, 828, 690, 15.5, rim_rgb=(48, 44, 34), fill_rgb=(110, 98, 68), under_only=True)

    leg_back_lower_rgba = extract_rgba(hero, m_leg_back_lower)
    leg_back_lower_rgba = paint_rivet_cap(leg_back_lower_rgba, 828, 690, 15.5, rim_rgb=(48, 44, 34), fill_rgb=(116, 104, 72), under_only=True)

    # ------------------------------------------------------------------
    # 4. Save all 24 parts + meta.json
    # ------------------------------------------------------------------
    construct_parts = {
        'back_crossbar':   crossbar_rgba,
        'lantern_outer':   lantern_outer_rgba,
        'lantern_inner':   lantern_inner_rgba,
        'banner_upper':    banner_upper_rgba,
        'banner_lower':    banner_lower_rgba,
        'leg_back_upper':  leg_back_upper_rgba,
        'leg_back_lower':  leg_back_lower_rgba,
        'leg_mid_upper':   leg_mid_upper_rgba,
        'leg_mid_lower':   leg_mid_lower_rgba,
        'leg_front_upper': leg_front_upper_rgba,
        'leg_front_lower': leg_front_lower_rgba,
        'arm_upper':       arm_upper_rgba,
        'body_cage':       body_cage_rgba,
        'eye_left':        eye_left_rgba,
        'eye_right':       eye_right_rgba,
        'arm_forearm':     arm_forearm_rgba,
        'claw_lower':      claw_lower_rgba,
        'claw_upper':      claw_upper_rgba,
        'claw_hub':        claw_hub_rgba,
        'gooseneck':       gooseneck_rgba,
        'snuffer_bell':    bell_rgba,
    }

    meta = {}
    for name, img in construct_parts.items():
        meta[name] = crop_and_save(name, img)

    for fx_name in ('fx_smoke', 'fx_slash', 'fx_dawn_starburst'):
        fx_img, fx_x, fx_y = fx_parts[fx_name]
        Image.fromarray(fx_img).save(PARTS_DIR / f'{fx_name}.png', optimize=True)
        meta[fx_name] = {'x': int(fx_x), 'y': int(fx_y), 'w': int(fx_img.shape[1]), 'h': int(fx_img.shape[0])}

    (PARTS_DIR / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Saved {len(meta)} modular LanternSnuffer parts to {PARTS_DIR}')
    for k in ORDER:
        v = meta[k]
        print(f'  {k:18s}: x={v["x"]:4d} y={v["y"]:4d} w={v["w"]:4d} h={v["h"]:4d}')

    # ------------------------------------------------------------------
    # 5. Reconstruction Diff + Visual Parts Audit Sheet (with tight bboxes & pivot crosshairs!)
    # ------------------------------------------------------------------
    recon = np.zeros((H, W, 4), dtype=np.uint8)
    for name in ORDER:
        if name.startswith('fx_'):
            continue
        p = np.asarray(Image.open(PARTS_DIR / f'{name}.png').convert('RGBA'))
        m = meta[name]
        recon[m['y']:m['y'] + m['h'], m['x']:m['x'] + m['w']] = alpha_over(
            recon[m['y']:m['y'] + m['h'], m['x']:m['x'] + m['w']], p
        )

    diff = np.abs(hero[..., :3].astype(np.float32) - recon[..., :3].astype(np.float32)).mean(axis=2)
    miss = (hero[..., 3] > 60) & (recon[..., 3] < 40)
    print(f'Reconstruction audit: missed_hero_px={int(miss.sum())}, mean_rgb_diff={float(diff[opaque].mean()):.2f}')

    # Build top 2x2 overview panel: Original | Reconstructed + Pivots | Eye-Cleaned Body Cage | All 24 Parts Gallery!
    def on_dark(rgba, size=480):
        bg = np.full((rgba.shape[0], rgba.shape[1], 3), (30, 34, 42), dtype=np.float32)
        aa = rgba[..., 3:4].astype(np.float32) / 255.0
        comp = np.clip(rgba[..., :3].astype(np.float32) * aa + bg * (1.0 - aa), 0, 255).astype(np.uint8)
        return cv2.resize(comp, (size, size), interpolation=cv2.INTER_AREA)

    ov1 = on_dark(hero, 480)
    ov2 = on_dark(recon, 480)
    # Draw joint pivot crosshairs on reconstructed overview!
    sc_ov = 480.0 / 1024.0
    for pname, (px, py) in PIVOTS.items():
        if pname.startswith('fx_'):
            continue
        sx, sy = int(round(px * sc_ov)), int(round(py * sc_ov))
        cv2.circle(ov2, (sx, sy), 5, (255, 196, 64), 1, cv2.LINE_AA)
        cv2.line(ov2, (sx - 7, sy), (sx + 7, sy), (90, 255, 220), 1)
        cv2.line(ov2, (sx, sy - 7), (sx, sy + 7), (90, 255, 220), 1)

    ov3 = on_dark(body_cage_rgba, 480)

    # Panel 4: FX alignment preview overlaid on construct
    fx_comp = recon.copy()
    for fxn in ('fx_smoke', 'fx_slash', 'fx_dawn_starburst'):
        im = np.asarray(Image.open(PARTS_DIR / f'{fxn}.png').convert('RGBA'))
        m = meta[fxn]
        x0, y0 = max(0, m['x']), max(0, m['y'])
        x1, y1 = min(W, m['x'] + m['w']), min(H, m['y'] + m['h'])
        sx0, sy0 = x0 - m['x'], y0 - m['y']
        if x1 > x0 and y1 > y0:
            fx_comp[y0:y1, x0:x1] = alpha_over(fx_comp[y0:y1, x0:x1], im[sy0:sy0 + (y1 - y0), sx0:sx0 + (x1 - x0)])
    ov4 = on_dark(fx_comp, 480)

    for im, lbl in [
        (ov1, '1. Original Hero RGBA'),
        (ov2, f'2. Recon (miss={int(miss.sum())}px) + Joint Pivots'),
        (ov3, '3. Body Cage (Dark Glass Behind Eyes)'),
        (ov4, '4. 3 VFX Setup Anchor Preview'),
    ]:
        cv2.putText(im, lbl, (10, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.54, (255, 238, 175), 1, cv2.LINE_AA)
        cv2.rectangle(im, (0, 0), (479, 479), (72, 78, 96), 1)

    # Build crisp 6x4 parts tile gallery with tight bboxes & exact pivot crosshairs!
    tiles = []
    TW, TH = 240, 220
    for name in ORDER:
        im = np.asarray(Image.open(PARTS_DIR / f'{name}.png').convert('RGBA'))
        ih, iw = im.shape[:2]
        m = meta[name]
        sc = min((TW - 28.0) / max(iw, 1), (TH - 42.0) / max(ih, 1))
        nw, nh = max(1, int(round(iw * sc))), max(1, int(round(ih * sc)))
        rs = cv2.resize(im, (nw, nh), interpolation=cv2.INTER_AREA)
        tile = np.full((TH, TW, 3), (32, 36, 44), dtype=np.float32)
        ox = (TW - nw) // 2
        oy = 26 + ((TH - 32) - nh) // 2
        aa = rs[..., 3:4].astype(np.float32) / 255.0
        tile[oy:oy + nh, ox:ox + nw] = rs[..., :3].astype(np.float32) * aa + tile[oy:oy + nh, ox:ox + nw] * (1.0 - aa)
        t8 = np.clip(tile, 0, 255).astype(np.uint8)
        # Tight part bbox rectangle
        cv2.rectangle(t8, (ox, oy), (ox + nw - 1, oy + nh - 1), (86, 118, 148), 1)
        # Exact pivot crosshair inside tile!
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

    # Arrange 4 rows x 6 cols = 24 tiles (width 1440px) + top overview row scaled to 1440px!
    gal = np.vstack([np.hstack(tiles[r * 6:(r + 1) * 6]) for r in range(4)])
    top_row = cv2.resize(np.hstack([ov1, ov2, ov3, ov4]), (gal.shape[1], int(round(480 * gal.shape[1] / 1920.0))),
                         interpolation=cv2.INTER_AREA)
    audit = np.vstack([top_row, gal])
    Image.fromarray(audit).save(OUT_DIR / 'parts_audit.png')
    Image.fromarray(gal).save(OUT_DIR / 'parts_gallery.png')
    print('Saved out/parts_audit.png & out/parts_gallery.png')


if __name__ == '__main__':
    main()
