#!/usr/bin/env python3
"""
STS2_Things (尖塔：琐事) v3.0.0 — 16:9 (1920x1080) Video Cover Generator
with 100% of hero content strictly inside the centered 4:3 (1440x1080, x=240..1680) safe zone!

Built for Bilibili (16:9 player + 16:10 web card + centered 4:3 mobile feed crop),
YouTube (16:9), and Steam video poster slots — avoiding bottom-right duration pills (`01:56`).

Outputs under STS2_Things/build/trailer/covers/:
  sts2_things_v3_0_0_video_cover_16x9.png        (1920x1080 lossless PNG, classic Cyan II)
  sts2_things_v3_0_0_video_cover_16x9.jpg        (1920x1080 q=95 progressive JPEG, < 940 KB)
  sts2_things_v3_0_0_video_cover_16x9_gold.png   (1920x1080 lossless PNG, trailer Pure-Gold II)
  sts2_things_v3_0_0_video_cover_16x9_gold.jpg   (1920x1080 q=95 progressive JPEG, < 940 KB)
  sts2_things_v3_0_0_video_cover_4x3.png         (1440x1080 exact center 4:3 crop, Cyan II)
  sts2_things_v3_0_0_video_cover_4x3_gold.png    (1440x1080 exact center 4:3 crop, Pure-Gold II)
  v3_video_cover_crop_audit.png                  (Multi-ratio safe-zone & mobile feed QA board)
  manifest_video_cover.json                      (Dimensions, byte sizes & SHA-256 hashes)
"""
from __future__ import annotations

import hashlib
import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

from build_v3_0_0_workshop_media import (  # noqa: E402
    BRASS_LINE,
    CLIP_IB,
    CLIP_SM3,
    FONT_EN_BOLD,
    FONT_ZH_BOLD,
    FONT_ZH_MED,
    GOLD_LIGHT,
    GOLD_MID,
    ICE_BLUE,
    IVORY_TEXT,
    MOD,
    add_ambient_particles,
    draw_brass_divider,
    draw_filigree_corners,
    grab_frame_idx,
    load_logo,
    make_hover_tip_panel,
    make_soft_glow,
    make_tag_pill,
    render_crisp_text,
    render_gold_text,
)

W, H = 1920, 1080
SAFE_43_X0 = 240   # (1920 - 1440) // 2
SAFE_43_X1 = 1680  # 240 + 1440
SAFE_1610_X0 = 96  # (1920 - 1728) // 2
SAFE_1610_X1 = 1824
OUT_DIR = MOD / "build/trailer/covers"
OUT_DIR.mkdir(parents=True, exist_ok=True)


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def build_video_cover(gold_ii: bool = False) -> Image.Image:
    # -----------------------------------------------------------------------
    # 1. LEFT WORLD: 35mm Stormy Atlantic Humpback Whale · 现实之兽 (f=895)
    #    Verified clean zone x=[640..1920] (heroes end at x=635):
    #    cliff surf x=[0..170], full whale x=[288..1086] (center 687, y=425),
    #    ocean horizon y=415, shoreline foam y=610.
    # -----------------------------------------------------------------------
    ib_raw = grab_frame_idx(CLIP_IB, 895)
    ib_raw = ImageEnhance.Contrast(ib_raw).enhance(1.16)
    ib_raw = ImageEnhance.Sharpness(ib_raw).enhance(1.16)
    ib_raw = ImageEnhance.Color(ib_raw).enhance(1.12)
    ib_np = np.asarray(ib_raw.convert("RGB"), dtype=np.float32)[:, 640:, :]  # 1280x1080 pure cliff+ocean+whale!
    ib_np[:, :, 0] *= 0.89
    ib_np[:, :, 1] *= 0.98
    ib_np[:, :, 2] *= 1.13
    ib_u8 = np.clip(ib_np, 0, 255).astype(np.uint8)

    # Seamless left horizontal reflection (in case far-left 16:9 wing needs ~60px extra ocean/cliff)
    pad_l = 180
    left_refl = cv2.GaussianBlur(ib_u8[:, pad_l:0:-1, :], (0, 0), sigmaX=8.0, sigmaY=4.0)
    ib_u8 = np.hstack([left_refl, ib_u8])
    sb_l = cv2.GaussianBlur(ib_u8[:, pad_l - 28:pad_l + 28, :], (0, 0), sigmaX=9.0, sigmaY=2.0)
    bx_l = np.exp(-((np.arange(56, dtype=np.float32) - 28.0) / 12.0) ** 2)[None, :, None]
    ib_u8[:, pad_l - 28:pad_l + 28, :] = np.clip(
        ib_u8[:, pad_l - 28:pad_l + 28, :].astype(np.float32) * (1.0 - bx_l) + sb_l.astype(np.float32) * bx_l,
        0, 255,
    ).astype(np.uint8)

    # Seamless upward reflected stormy sky extension (pure sky y=0..260 -> zero ocean/whale duplication!)
    pad_top = 520
    top_refl = np.vstack([ib_u8[:260], ib_u8[260:0:-1]]).copy()
    top_refl = cv2.GaussianBlur(top_refl, (0, 0), sigmaX=15.0, sigmaY=16.0)
    ft = np.linspace(0.16, 1.0, pad_top, dtype=np.float32)[:, None, None]
    zenith_l = np.array([11.0, 19.0, 30.0], dtype=np.float32)[None, None, :]
    top_refl = np.clip(top_refl.astype(np.float32) * ft + zenith_l * (1.0 - ft), 0, 255).astype(np.uint8)
    pad_bot = 220
    bot_refl = (cv2.GaussianBlur(ib_u8[-1:-1 - pad_bot:-1, :, :], (0, 0), sigmaX=10.0, sigmaY=12.0).astype(np.float32) * 0.72).astype(np.uint8)
    ib_ext = np.vstack([top_refl, ib_u8, bot_refl])
    sb_y = cv2.GaussianBlur(ib_ext[pad_top - 36:pad_top + 36], (0, 0), sigmaX=4.0, sigmaY=12.0)
    by = np.exp(-((np.arange(72, dtype=np.float32) - 36.0) / 16.0) ** 2)[:, None, None]
    ib_ext[pad_top - 36:pad_top + 36] = np.clip(
        ib_ext[pad_top - 36:pad_top + 36].astype(np.float32) * (1.0 - by) + sb_y.astype(np.float32) * by,
        0, 255,
    ).astype(np.uint8)

    # Scale 0.75 -> whale width 798*0.75 = 598px, centered at (592, 650) -> spans x=[293..891]
    # STRICTLY INSIDE 4:3 safe zone (x>=240) AND cleanly left of golden diagonal slash (x~938)!
    sc_l = 0.75
    left_src = Image.fromarray(ib_ext, mode="RGB").resize(
        (int(round(ib_ext.shape[1] * sc_l)), int(round(ib_ext.shape[0] * sc_l))),
        Image.Resampling.LANCZOS,
    )
    left_layer = Image.new("RGBA", (W, H), (11, 19, 30, 255))
    px_l = 592 - int(round((687 + pad_l) * sc_l))
    py_l = 650 - int(round((425 + pad_top) * sc_l))
    left_layer.paste(left_src.convert("RGBA"), (px_l, py_l))

    # -----------------------------------------------------------------------
    # 2. RIGHT WORLD: Total Solar Eclipse Diamond Ring · 未竟之作 #A???? 明 (f=720)
    #    Clean twilight sky above + SINGLE eclipse centered at (1325, 598)
    #    so disc spans x=[1170..1480] (strictly inside 4:3 x<=1680), while the
    #    telegraph pole (~1755) & glowing ruined train archway frame the 16:9 right wing!
    # -----------------------------------------------------------------------
    sm_raw = grab_frame_idx(CLIP_SM3, 720)
    sm_raw = ImageEnhance.Color(sm_raw).enhance(1.16)
    sm_raw = ImageEnhance.Contrast(sm_raw).enhance(1.07)
    sm_np = np.asarray(sm_raw.convert("RGB"), dtype=np.float32)

    yy_s, _ = np.mgrid[0:H, 0:W].astype(np.float32)
    sky_t = np.clip(yy_s / 520.0, 0.0, 1.0)[:, :, None]
    c_zen = np.array([11.0, 12.0, 24.0], dtype=np.float32)[None, None, :]
    c_mid = np.array([34.0, 24.0, 42.0], dtype=np.float32)[None, None, :]
    c_low = np.array([78.0, 46.0, 56.0], dtype=np.float32)[None, None, :]
    sky_rgb = np.where(sky_t < 0.55, c_zen + (c_mid - c_zen) * (sky_t / 0.55), c_mid + (c_low - c_mid) * ((sky_t - 0.55) / 0.45))
    wisp = cv2.resize(sm_np[10:250, 1520:1860], (W, 520), interpolation=cv2.INTER_CUBIC)
    wisp = cv2.GaussianBlur(wisp, (0, 0), sigmaX=24.0, sigmaY=16.0)
    wf = (np.clip(1.0 - np.arange(520, dtype=np.float32) / 520.0, 0.0, 1.0) * 0.36)[:, None, None]
    sky_rgb[:520] = sky_rgb[:520] * (1.0 - wf) + wisp * wf
    right_layer = Image.fromarray(np.clip(sky_rgb, 0, 255).astype(np.uint8), mode="RGB").convert("RGBA")

    # Clean out standing hero silhouettes on the lower rail floor (y >= 565 in sm_raw) so zero stray sword/throne tips peek beside the bottom plaque!
    sm_warm = sm_np.copy()
    rail_row = np.median(sm_warm[572:588, 120:420], axis=(0, 1))  # clean dark twilight rail stone swatch
    yy_raw = np.arange(sm_warm.shape[0], dtype=np.float32)[:, None, None]
    floor_m = np.clip((yy_raw - 524.0) / 22.0, 0.0, 1.0)
    floor_fade = np.clip(1.0 - (yy_raw - 538.0) / 340.0, 0.12, 1.0)
    clean_floor = rail_row[None, None, :] * floor_fade
    sm_warm = sm_warm * (1.0 - floor_m) + clean_floor * floor_m

    # Gently warm harsh pure-white corona highlights so gold logo/typography retain rich contrast
    lum_sm = sm_warm.mean(axis=2)
    hi_m = np.clip((lum_sm - 196.0) / 59.0, 0.0, 1.0)[:, :, None]
    warm_c = np.array([252.0, 224.0, 174.0], dtype=np.float32)[None, None, :]
    sm_warm = sm_warm * (1.0 - hi_m * 0.24) + warm_c * (hi_m * 0.24)

    sc_r = 0.88
    sm_scaled = Image.fromarray(np.clip(sm_warm, 0, 255).astype(np.uint8), mode="RGB").convert("RGBA").resize(
        (int(round(1920 * sc_r)), int(round(1080 * sc_r))), Image.Resampling.LANCZOS,
    )
    # Match ocean horizon smoothly right around y ~ 735 with eclipse disc prominently at (1326, 594)
    rx_off = 1326 - int(round(960 * sc_r))
    ry_off = 594 - int(round(265 * sc_r))
    sm_arr = np.asarray(sm_scaled, dtype=np.uint8).copy()
    fade_h = 138
    fu = np.linspace(0.0, 1.0, fade_h, dtype=np.float32)
    fu = fu * fu * (3.0 - 2.0 * fu)
    sm_arr[:fade_h, :, 3] = np.repeat((fu * 255.0).astype(np.uint8)[:, None], sm_arr.shape[1], axis=1)
    right_layer.alpha_composite(Image.fromarray(sm_arr, mode="RGBA"), (rx_off, ry_off))

    # -----------------------------------------------------------------------
    # 3. DIAGONAL GOLDEN RAZOR-SLASH COMPOSITE + CINEMATIC VIGNETTES
    # -----------------------------------------------------------------------
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    x_seam = 1044.0 + (876.0 - 1044.0) * (yy / float(H))  # Passes through (960, 540), slight 8.8 deg tilt
    dist_signed = xx - x_seam
    blend_r = np.clip((dist_signed + 2.5) / 5.0, 0.0, 1.0)[:, :, None]
    comp = (
        np.asarray(left_layer.convert("RGB"), dtype=np.float32) * (1.0 - blend_r)
        + np.asarray(right_layer.convert("RGB"), dtype=np.float32) * blend_r
    )

    # Dark upper protective sky gradient behind Slay the SPIRE II / Things logo (keeps top eclipse corona luminous!)
    top_dark = np.clip(1.0 - yy / 445.0, 0.0, 1.0) ** 1.38
    comp *= (1.0 - 0.56 * top_dark)[:, :, None]
    # Center logo halo shadow pool (keeps whale left & eclipse right luminous!)
    cx_l = (xx - W * 0.50) / 470.0
    cy_l = (yy - 250.0) / 270.0
    comp *= (1.0 - 0.30 * np.exp(-1.20 * (cx_l * cx_l + cy_l * cy_l)))[:, :, None]
    # Bottom rich obsidian band behind title banner (also cleanly hides heroes/rail edge below y=855)
    bot_dark = np.clip((yy - 805.0) / 185.0, 0.0, 1.0) ** 1.18
    comp *= (1.0 - 0.86 * bot_dark)[:, :, None]
    # Gentle panoramic edge vignette guiding eye smoothly into the centered 4:3 hero arena
    ex = np.clip((np.abs(xx - W * 0.50) - 620.0) / 420.0, 0.0, 1.0)
    comp *= (1.0 - 0.42 * (ex ** 1.65))[:, :, None]

    # Glowing molten-gold diagonal slash seam (brightest across duel arena y=360..860!)
    abs_d = np.abs(dist_signed)
    seam_vis = np.clip((yy - 280.0) / 170.0, 0.14, 1.0) * np.clip((880.0 - yy) / 60.0, 0.0, 1.0)
    glow_w = np.exp(-(abs_d / 18.0) ** 2) * 0.54 * seam_vis
    glow_c = np.exp(-(abs_d / 2.8) ** 2) * 0.98 * seam_vis
    comp[:, :, 0] += glow_w * 246 + glow_c * 255
    comp[:, :, 1] += glow_w * 184 + glow_c * 240
    comp[:, :, 2] += glow_w * 66 + glow_c * 186

    canvas = Image.fromarray(np.clip(comp, 0, 255).astype(np.uint8), mode="RGB").convert("RGBA")

    # Subtle thematic rim glow + golden drifting star embers across full 16:9 canvas
    canvas.alpha_composite(make_soft_glow(520, 320, (78, 148, 224), alpha=24), (260, 480))
    canvas.alpha_composite(make_soft_glow(520, 320, (255, 194, 92), alpha=30), (1080, 440))
    canvas = add_ambient_particles(canvas, seed=306 if not gold_ii else 307, rgb=GOLD_LIGHT, count=46)

    # -----------------------------------------------------------------------
    # 4. BRAND LOCKUP — 100% INSIDE CENTERED 4:3 SAFE ZONE (x = 240..1680)
    # -----------------------------------------------------------------------
    logo = load_logo(gold_ii=gold_ii)
    lw = 532  # x = [694 .. 1226], 454px clearance inside BOTH 4:3 edges!
    lh = int(round(logo.height * (lw / logo.width)))  # ~452px -> y = [28 .. 480]
    logo_rs = logo.resize((lw, lh), Image.Resampling.LANCZOS)
    la_m = logo_rs.split()[3].filter(ImageFilter.GaussianBlur(radius=14))
    lsh = np.zeros((lh, lw, 4), dtype=np.uint8)
    lsh[:, :, :3] = (4, 5, 10)
    lsh[:, :, 3] = np.clip(np.asarray(la_m, dtype=np.float32) * 0.92, 0, 255).astype(np.uint8)
    lx, ly = (W - lw) // 2, 26
    canvas.alpha_composite(Image.fromarray(lsh, mode="RGBA"), (lx, ly + 8))
    canvas.alpha_composite(make_soft_glow(640, 240, GOLD_MID, alpha=34), (W // 2 - 320, ly + lh // 2 - 42))
    canvas.alpha_composite(logo_rs, (lx, ly))

    # -----------------------------------------------------------------------
    # 5. BOTTOM HERO VIDEO-COVER TITLE PLAQUE
    #    Centered x = [380 .. 1540] (w=1160):
    #      - 140px inward margin from BOTH 4:3 edges (240 & 1680)
    #      - Generous dark cushion around Bilibili/YouTube bottom-right `01:56` timestamp pill!
    # -----------------------------------------------------------------------
    pw, ph = 1160, 166
    px, py = (W - pw) // 2, 854  # y = [854 .. 1020], bottom margin 60px!
    psh = Image.new("RGBA", (pw + 44, ph + 44), (0, 0, 0, 0))
    ImageDraw.Draw(psh).rounded_rectangle((22, 28, pw + 22, ph + 28), radius=10, fill=(0, 0, 0, 210))
    psh = psh.filter(ImageFilter.GaussianBlur(radius=14))
    canvas.alpha_composite(psh, (px - 22, py - 22))

    plaque = make_hover_tip_panel(pw, ph, alpha=0.96)
    pd = ImageDraw.Draw(plaque)
    pd.rounded_rectangle((3, 3, pw - 4, ph - 4), radius=8, outline=(*GOLD_MID, 205), width=2)
    pd.rounded_rectangle((7, 7, pw - 8, ph - 8), radius=6, outline=(*BRASS_LINE, 85), width=1)

    l1 = render_gold_text(
        "尖塔：琐事 · v3.0.0「征程」",
        62, tracking=3.0, stroke=3.4, shadow_offset=(0, 4), shadow_blur=4.5, max_width=pw - 76,
    )
    l2 = render_crisp_text(
        "全新第三幕 ◆ 双终局首领 ◆ 81 奇遇 ◆ 38 药水 ◆ 381 项配置",
        25, font_path=FONT_ZH_BOLD, fill=IVORY_TEXT, stroke=1.9, tracking=1.3, max_width=pw - 64,
    )
    plaque.alpha_composite(l1, ((pw - l1.width) // 2, 20))
    draw_brass_divider(plaque, pw // 2, 108, 455, diamond_r=5)
    plaque.alpha_composite(l2, ((pw - l2.width) // 2, 121))
    canvas.alpha_composite(plaque, (px, py))
    draw_filigree_corners(canvas, px + 2, py + 2, pw - 4, ph - 4, corner_px=34, alpha=0.92)

    # Crisp crimson-gold floating ribbon anchored cleanly to top edge of plaque (zero duel obstruction!)
    ribbon = make_tag_pill(
        "大型内容更新宣传片 ◆ OFFICIAL TRAILER",
        bg=(118, 30, 32, 246), border=GOLD_LIGHT, text_rgb=GOLD_LIGHT,
        text_size=19, pad_x=22, h=36, font_path=FONT_ZH_BOLD,
    )
    rsh = Image.new("RGBA", (ribbon.width + 20, ribbon.height + 20), (0, 0, 0, 0))
    ImageDraw.Draw(rsh).rounded_rectangle((10, 12, ribbon.width + 10, ribbon.height + 12), radius=6, fill=(0, 0, 0, 180))
    rsh = rsh.filter(ImageFilter.GaussianBlur(radius=6))
    rx, ry = W // 2 - ribbon.width // 2, py - ribbon.height // 2 - 2
    canvas.alpha_composite(rsh, (rx - 10, ry - 10))
    canvas.alpha_composite(ribbon, (rx, ry))

    # Subtle outer 16:9 frame (thin enough that 4:3 crop has ZERO clipped side box lines!)
    d = ImageDraw.Draw(canvas)
    d.line([(0, 1), (W, 1)], fill=(*BRASS_LINE, 120), width=2)
    d.line([(0, H - 2), (W, H - 2)], fill=(*BRASS_LINE, 120), width=2)
    return canvas


def draw_dashed_rect(draw: ImageDraw.ImageDraw, box: tuple[int, int, int, int], color: tuple[int, int, int, int],
                     width: int = 3, dash: int = 16, gap: int = 10) -> None:
    x0, y0, x1, y1 = box
    for x in range(x0, x1, dash + gap):
        draw.line([(x, y0), (min(x1, x + dash), y0)], fill=color, width=width)
        draw.line([(x, y1), (min(x1, x + dash), y1)], fill=color, width=width)
    for y in range(y0, y1, dash + gap):
        draw.line([(x0, y), (x0, min(y1, y + dash))], fill=color, width=width)
        draw.line([(x1, y), (x1, min(y1, y + dash))], fill=color, width=width)


def build_crop_audit_board(cov_cyan: Image.Image, cov_gold: Image.Image, out_path: Path) -> None:
    bw, bh = 1920, 1180
    board = Image.new("RGBA", (bw, bh), (16, 22, 30, 255))
    hdr = render_gold_text("16:9 视频封面多比例安全区与移动端信息流实景审阅", 36, tracking=2.2, stroke=2.4)
    sub = render_crisp_text(
        "1920×1080 (16:9) ◆ 1728×1080 (16:10 BILIBILI WEB) ◆ 1440×1080 (4:3 CENTER SAFE ZONE) ◆ 01:56 BADGE",
        17, font_path=FONT_EN_BOLD, fill=ICE_BLUE, stroke=1.3,
    )
    board.alpha_composite(hdr, (bw // 2 - hdr.width // 2, 22))
    board.alpha_composite(sub, (bw // 2 - sub.width // 2, 74))

    # Top-Left: Full 16:9 Cyan II with safe-zone guide overlays (1088x612)
    gw, gh = 1088, 612
    sx, sy = gw / float(W), gh / float(H)
    guided = cov_cyan.resize((gw, gh), Image.Resampling.LANCZOS)
    # Slightly tint outer 4:3 bleed wings to visualize crop boundary
    tint = Image.new("RGBA", (gw, gh), (0, 0, 0, 0))
    td = ImageDraw.Draw(tint)
    x43_0, x43_1 = int(round(SAFE_43_X0 * sx)), int(round(SAFE_43_X1 * sx))
    x1610_0, x1610_1 = int(round(SAFE_1610_X0 * sx)), int(round(SAFE_1610_X1 * sx))
    td.rectangle((0, 0, x43_0, gh), fill=(0, 16, 28, 86))
    td.rectangle((x43_1, 0, gw, gh), fill=(0, 16, 28, 86))
    guided.alpha_composite(tint)
    gd = ImageDraw.Draw(guided)
    draw_dashed_rect(gd, (x1610_0, 2, x1610_1, gh - 3), (255, 198, 72, 220), width=2, dash=12, gap=8)
    draw_dashed_rect(gd, (x43_0, 3, x43_1, gh - 4), (72, 236, 255, 250), width=3, dash=14, gap=8)
    # Mock bottom-right duration pills (red outlines) for BOTH 4:3 and 16:9!
    gd.rounded_rectangle((x43_1 - 68, gh - 30, x43_1 - 8, gh - 8), radius=4, fill=(0, 0, 0, 175), outline=(255, 92, 92, 240), width=2)
    gd.rounded_rectangle((gw - 68, gh - 30, gw - 8, gh - 8), radius=4, fill=(0, 0, 0, 175), outline=(255, 92, 92, 240), width=2)
    guided.alpha_composite(render_crisp_text("01:56", 13, font_path=FONT_EN_BOLD, fill=(255, 255, 255), stroke=0.5), (x43_1 - 56, gh - 26))
    guided.alpha_composite(render_crisp_text("01:56", 13, font_path=FONT_EN_BOLD, fill=(255, 255, 255), stroke=0.5), (gw - 56, gh - 26))
    board.alpha_composite(guided, (44, 126))
    board.alpha_composite(render_crisp_text("完整 16:9 画面（青虚线 = 居中 4:3 安全区 x=240..1680 · 黄虚线 = 16:10 · 红框 = 01:56 角标）", 16, fill=IVORY_TEXT, stroke=1.0), (44, 746))

    # Top-Right: Clean cropped 4:3 simulation (720x540) with Bilibili 01:56 pill!
    c43 = cov_cyan.crop((SAFE_43_X0, 0, SAFE_43_X1, H)).resize((720, 540), Image.Resampling.LANCZOS)
    cd = ImageDraw.Draw(c43)
    cd.rounded_rectangle((720 - 78, 540 - 36, 720 - 12, 540 - 10), radius=5, fill=(0, 0, 0, 185))
    c43.alpha_composite(render_crisp_text("01:56", 15, font_path=FONT_EN_BOLD, fill=(255, 255, 255), stroke=0.4), (720 - 65, 540 - 31))
    cd.rectangle((0, 0, 719, 539), outline=(72, 236, 255, 210), width=2)
    board.alpha_composite(c43, (1156, 162))
    board.alpha_composite(render_crisp_text("居中 4:3 实裁效果（1440×1080 · 模拟 B 站移动端封面）", 17, fill=(130, 236, 255), stroke=1.0), (1156, 712))

    # Bottom Row: Pure-Gold II full 16:9 + cropped 4:3 + Tiny Mobile Feed Cards (both variants!)
    g_169 = cov_gold.resize((528, 297), Image.Resampling.LANCZOS)
    ImageDraw.Draw(g_169).rectangle((0, 0, 527, 296), outline=(*GOLD_MID, 220), width=2)
    board.alpha_composite(g_169, (44, 808))
    board.alpha_composite(render_crisp_text("备选 · 纯金 II（16:9 完整）", 16, fill=GOLD_LIGHT, stroke=1.0), (44, 1112))

    g_43 = cov_gold.crop((SAFE_43_X0, 0, SAFE_43_X1, H)).resize((396, 297), Image.Resampling.LANCZOS)
    ImageDraw.Draw(g_43).rectangle((0, 0, 395, 296), outline=(*GOLD_MID, 220), width=2)
    board.alpha_composite(g_43, (596, 808))
    board.alpha_composite(render_crisp_text("备选 · 纯金 II（4:3 实裁）", 16, fill=GOLD_LIGHT, stroke=1.0), (596, 1112))

    # Small feed card simulations (white light-mode Bilibili card + dark YouTube card!)
    def paste_feed_card(im_src: Image.Image, fx: int, fy: int, cw: int, ch: int, light: bool, tag: str) -> None:
        bg = (246, 247, 249, 255) if light else (24, 24, 28, 255)
        fg = (24, 25, 28) if light else (238, 238, 242)
        sub_c = (118, 124, 134) if light else (156, 162, 172)
        d = ImageDraw.Draw(board)
        d.rounded_rectangle((fx - 8, fy - 8, fx + cw + 8, fy + ch + 58), radius=10, fill=bg)
        th = im_src.resize((cw, ch), Image.Resampling.LANCZOS)
        td2 = ImageDraw.Draw(th)
        td2.rounded_rectangle((cw - 48, ch - 22, cw - 6, ch - 5), radius=3, fill=(0, 0, 0, 185))
        th.alpha_composite(render_crisp_text("01:56", 10, font_path=FONT_EN_BOLD, fill=(255, 255, 255), stroke=0.0, shadow_alpha=0), (cw - 41, ch - 19))
        board.alpha_composite(th, (fx, fy))
        board.alpha_composite(render_crisp_text("《杀戮尖塔2》尖塔：琐事 v3.0.0「征程」", 13, fill=fg, stroke=0.0, shadow_alpha=0, max_width=cw), (fx + 2, fy + ch + 8))
        board.alpha_composite(render_crisp_text(tag, 11, fill=sub_c, stroke=0.0, shadow_alpha=0), (fx + 2, fy + ch + 30))

    paste_feed_card(cov_cyan.crop((SAFE_43_X0, 0, SAFE_43_X1, H)), 1030, 822, 260, 195, True, "B站浅色 4:3 小卡 · 260×195")
    paste_feed_card(cov_gold.crop((SAFE_43_X0, 0, SAFE_43_X1, H)), 1316, 822, 260, 195, True, "纯金 II 4:3 小卡 · 260×195")
    paste_feed_card(cov_cyan, 1602, 838, 276, 155, False, "暗色 16:9 小卡 · 276×155")

    board.convert("RGB").save(out_path, optimize=True)


def save_jpg_under(rgb: Image.Image, path: Path, max_bytes: int = 940 * 1024) -> int:
    for q in (95, 93, 91, 89, 86, 82):
        sub = 0 if q >= 93 else 2
        rgb.save(path, format="JPEG", quality=q, optimize=True, progressive=True, subsampling=sub)
        if path.stat().st_size <= max_bytes:
            return q
    return 82


def main() -> int:
    cov_cyan = build_video_cover(gold_ii=False)
    cov_gold = build_video_cover(gold_ii=True)

    records = []
    for tag, im in [("", cov_cyan), ("_gold", cov_gold)]:
        rgb169 = im.convert("RGB")
        p_png = OUT_DIR / f"sts2_things_v3_0_0_video_cover_16x9{tag}.png"
        p_jpg = OUT_DIR / f"sts2_things_v3_0_0_video_cover_16x9{tag}.jpg"
        p_43 = OUT_DIR / f"sts2_things_v3_0_0_video_cover_4x3{tag}.png"

        rgb169.save(p_png, format="PNG", optimize=True)
        q_used = save_jpg_under(rgb169, p_jpg)
        rgb43 = rgb169.crop((SAFE_43_X0, 0, SAFE_43_X1, H))
        rgb43.save(p_43, format="PNG", optimize=True)

        for label, fp, extra in [
            (f"16:9 PNG{tag}", p_png, {"w": W, "h": H}),
            (f"16:9 JPG{tag}", p_jpg, {"w": W, "h": H, "quality": q_used}),
            (f"4:3 PNG{tag}", p_43, {"w": SAFE_43_X1 - SAFE_43_X0, "h": H}),
        ]:
            sz = fp.stat().st_size
            sh = sha256_file(fp)
            print(f"SAVED {fp.name:48s} | {extra['w']}x{extra['h']} | {sz/1024:7.1f} KB | {sh[:10].upper()}")
            records.append({"file": fp.name, **extra, "bytes": sz, "kb": round(sz / 1024.0, 1), "sha256": sh})

    audit_p = OUT_DIR / "v3_video_cover_crop_audit.png"
    build_crop_audit_board(cov_cyan, cov_gold, audit_p)
    print(f"SAVED {audit_p.name} ({audit_p.stat().st_size/1024:.1f} KB)")

    mf = OUT_DIR / "manifest_video_cover.json"
    mf.write_text(json.dumps({"safe_4x3_box": [SAFE_43_X0, 0, SAFE_43_X1, H], "files": records}, indent=2, ensure_ascii=False), encoding="utf-8")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
