#!/usr/bin/env python3
"""
STS2_Things (尖塔：琐事) v3.0.0 — COMPLETE NATIVE 60FPS LIVE-RENDERED RELEASE TRAILER
(1920x1080 @ 60fps, exact 110.000s = 6,600 frames, BT.709 CRF 15, 320kbps AAC 48kHz).

Key architecture (Final v2):
  - ZERO reuse of prior workspace preview videos/GIFs; 100% freshly live-rendered Godot 4.5.1 assets.
  - ALL 22 regular/elite encounters + BOTH Act 3 Terminal Bosses replace corner hover-tip nameplates
    with a cohesive TOP-CENTER OPENING-TITLE-STYLE GOLD FOIL OVERLAY:
      * Small top text: exact verified combat scene & tier (e.g. 「征程 · 长廊」「征程 · 书库」
        「征程 · 铁道」「密林」「征程 · 长廊 · 精英」「征程 · 铁道 · 首领」).
      * Fine hairline brass rule with center diamond expanding symmetrically left & right.
      * Large main text: exact localized encounter title in 3-stop ivory-gold foil gradient,
        animating PER-GLYPH FROM CENTER OUTWARD (「由中间向两边排列开」)!
  - Boss Finale (57.997 -> 110.000s) plays back 100% UNIQUE NATIVE 60 FPS live-piped Godot master clips
    (ZERO frame stretching, ZERO duplicate-frame choppiness, ZERO stuttery attack-flash strobe!):
      * Boss I  (61.526 -> 75.644s): 《想象之兽》 continuous alive accelerando 8-world GPU signature
        SDF radial-wave phase transition sweep (星夜 → 水墨 → 拼贴 → 立体 → 千禧 → 极繁 → 字符 →
        6-blade SLR shutter silence snap & real GPU aperture wave → 35mm 现实之兽 living ocean!).
      * Boss II (77.997 -> 102.115s): 《日 · 月 · 明》 authentic 60fps entrances & fusion:
        ① 月的登场 (77.997 -> 83.879s) -> ② 日的登场 (83.879 -> 90.938s) ->
        ③ 二者的合体 (90.938 -> 102.115s, Diamond Ring eruption locked to 99.174s = 168B = -9.7 dB peak!).
      * Dual-Boss Finale Split (102.115 -> 103.879s): Live 60fps full-height diagonal razor-slash
        pairing living 35mm 现实之兽 ocean (left) with living 未竟之作 #A???? 明 totality corona (right),
        erupting into white-gold supernova right at the 103.879s cliff drop-out!
      * Grand Finale End Card (103.879 -> 110.000s): Live darkened dusk corridor cloud sea rest site +
        Slay the SPIRE II  Things gold lockup + twin boss emblems + verified pure player-facing stat pill.
"""

from __future__ import annotations

import argparse
import math
import subprocess
import sys
import time
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

from build_v3_0_0_trailer import (  # noqa: E402
    COL_AMBER,
    COL_GOLD_HI,
    COL_GOLD_LO,
    COL_VANILLA_CREAM,
    COL_VANILLA_GOLD,
    FONT_STS_KREON_B,
    FONT_STS_ZHS_B,
    FONT_STS_ZHS_M,
    add_anamorphic_flash,
    add_cold_doc_grade,
    apply_six_blade_shutter,
    apply_viewfinder_brackets,
    blit_additive_sprite,
    blit_roi,
    clamp01,
    draw_brass_rule,
    draw_tracked_text,
    ease_in_out_cubic,
    ease_out_cubic,
    ease_out_quart,
    get_font,
    impact_shake,
    ken_burns,
    make_filigree_border,
    make_gold_foil_text_layer,
    make_vanilla_hover_tip_box,
    pil_rgba_to_roi,
    smootherstep,
    smoothstep,
    tint_alpha_image,
)
from build_v3_0_0_trailer_part1 import (  # noqa: E402
    ELITE_SHOTS,
    FPS,
    H,
    NORMAL_SHOTS,
    Part1TrailerRenderer,
    W,
    warp_rgba_onto,
)
from build_v3_0_0_trailer_full_audio import (  # noqa: E402
    BEAT,
    FULL_DURATION_SEC,
    IB_CORRUPT_DONE_F,
    IB_REALISM_FRAME,
    IB_WAVE_FRAMES,
    SM_OVERLAP_LEAD_F,
    T0,
    T_END_STINGER,
    T_IB_6WORLDS_END,
    T_IB_REALISM_END,
    T_IB_SHUTTER_END,
    T_PORTAL_IB_END,
    T_PORTAL_SM_END,
    T_POTIONS_END,
    T_SETTINGS_END,
    T_SM_DR_PEAK,
    T_SM_FUSION_END,
    T_SM_MOON_END,
    T_SM_SUN_END,
    T_SPLIT_END,
)

FULL_N_FRAMES = int(round(FULL_DURATION_SEC * FPS))  # 6,960 exact frames (116.000s)

# Exact visually verified pixel centers on live_journey_map_full.png (1367x3055)
BOSS_MAP_XY_SUNMOON = (436.0, 286.0)
BOSS_MAP_XY_BEAST = (924.0, 290.0)

# Native 60fps direct-piped live Godot master clips (CRF 10 near-lossless BT.709)
CLIP_IB_SWEEP  = "build/trailer_live/bosses_60fps/ib_8worlds_sweep_1080p60.mp4"
CLIP_SM_MOON   = "build/trailer_live/bosses_60fps/sm_01_moon_rise_1080p60.mp4"
CLIP_SM_SUN    = "build/trailer_live/bosses_60fps/sm_02_sun_rise_1080p60.mp4"
CLIP_SM_FUSION = "build/trailer_live/bosses_60fps/sm_03_eclipse_fusion_1080p60.mp4"
CLIP_SETTINGS  = "build/trailer_live/bosses_60fps/settings_showcase_1080p60.mp4"

# Verified exact localized ZHS encounter titles (STS2_Things/localization/zhs/encounters.json)
# & exact combat scene + tier labels (Overgrowth = 「密林」, fixed from 「茂林」; library bg = 「征程 · 书库」)
ENCOUNTER_TOP_META: dict[str, tuple[str, str]] = {
    # 16 Regular / Weak Encounters
    "stained_glass_sparrows": ("征程 · 长廊", "彩窗残翼"),
    "unframed_portrait":      ("征程 · 长廊", "越框肖像画与静物陪框"),
    "arsonist":               ("征程 · 长廊", "纵火者"),
    "timewarp_pocketwatch":   ("征程 · 长廊", "时间扭曲之怀表"),
    "sun_moon_totems":        ("征程 · 长廊", "日之图腾与月之图腾"),
    "lantern_snuffer":        ("征程 · 长廊", "巡夜熄灯吏"),
    "twin_astrolabe":         ("征程 · 长廊", "双面星盘卫"),
    "corridor_mason":         ("征程 · 长廊", "残廊石匠与拱柱"),
    "tetra_construct":        ("征程 · 长廊", "失败作 #C1001 四体"),
    "misprint_type_imps":     ("征程 · 书库", "错印活字偶"),
    "ticket_inspector":       ("征程 · 铁道", "列车检票员与售票员"),
    "dining_car_waiter":      ("征程 · 铁道", "餐车侍者"),
    "teapot_seagull":         ("征程 · 铁道", "茶壶蟹与煤烟海鸥"),
    "bloodwing_moth":         ("密林",       "血翼悬蛾"),
    "hanging_worms":          ("密林",       "倒挂绒虫"),
    "hanging_cocoon":         ("密林",       "倒悬茧"),
    # 6 Elite Encounters
    "eclipse_devourer":  ("征程 · 长廊 · 精英", "衔日食影兽"),
    "greedy_tome":       ("征程 · 书库 · 精英", "贪婪巨著"),
    "vakuu_remnant":     ("征程 · 书库 · 精英", "我（瓦库之余孽）"),
    "brake_fiend":       ("征程 · 铁道 · 精英", "司闸鬼"),
    "coalbelly_furnace": ("征程 · 铁道 · 精英", "燃煤胃炉"),
    "corsair_galleon":   ("征程 · 铁道 · 精英", "铁帆海盗船"),
}

# Boss I continuous 0%->100% corridor corruption + 8-world GPU radial-wave timeline inside ib_8worlds_sweep_1080p60.mp4
IB_STAGE_SPANS = [
    (0,                 "征程 · 长廊 · 首领",        "想象之兽"),
    (IB_CORRUPT_DONE_F, "征程 · 长廊 · 首领 · 星夜", "想象之兽"),
    (IB_WAVE_FRAMES[0], "征程 · 长廊 · 首领 · 水墨", "想象之兽"),
    (IB_WAVE_FRAMES[1], "征程 · 长廊 · 首领 · 拼贴", "想象之兽"),
    (IB_WAVE_FRAMES[2], "征程 · 长廊 · 首领 · 立体", "想象之兽"),
    (IB_WAVE_FRAMES[3], "征程 · 长廊 · 首领 · 千禧", "想象之兽"),
    (IB_WAVE_FRAMES[4], "征程 · 长廊 · 首领 · 极繁", "想象之兽"),
    (IB_WAVE_FRAMES[5], "征程 · 长廊 · 首领 · 字符", "想象之兽"),
    (IB_REALISM_FRAME,  "征程 · 长廊 · 首领 · 现实", "现实之兽"),
]


def ken_burns_cubic(src: np.ndarray, zoom: float, sx: float = 0.0, sy: float = 0.0) -> np.ndarray:
    """Sub-pixel bicubic zoom/pan eliminating bilinear shimmer & 1e-4 deadband on horizon lines & telegraph wires."""
    if abs(zoom - 1.0) < 1e-6 and abs(sx) < 1e-4 and abs(sy) < 1e-4:
        return src.copy()
    M = np.array([
        [zoom, 0.0, W * 0.5 * (1.0 - zoom) + sx],
        [0.0, zoom, H * 0.5 * (1.0 - zoom) + sy],
    ], dtype=np.float32)
    return cv2.warpAffine(src, M, (W, H), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REFLECT_101)


class _SeqVideoReader:
    """Fast sequential 1:1 exact-frame MP4 reader (RGB uint8) with random-seek fallback."""

    def __init__(self, path: Path):
        if not path.is_file():
            raise FileNotFoundError(f"Missing 60fps live boss clip: {path}")
        self.path = path
        self.cap = cv2.VideoCapture(str(path))
        if not self.cap.isOpened():
            raise RuntimeError(f"Cannot open video: {path}")
        self.n_frames = max(1, int(round(self.cap.get(cv2.CAP_PROP_FRAME_COUNT))))
        self._last_idx = -999
        self._last_rgb: np.ndarray | None = None

    def get(self, idx: int) -> np.ndarray:
        idx = max(0, min(self.n_frames - 1, idx))
        if idx == self._last_idx and self._last_rgb is not None:
            return self._last_rgb
        if idx != self._last_idx + 1:
            self.cap.set(cv2.CAP_PROP_POS_FRAMES, idx)
        ok, bgr = self.cap.read()
        if not ok or bgr is None:
            self.cap.set(cv2.CAP_PROP_POS_FRAMES, max(0, idx - 1))
            ok, bgr = self.cap.read()
            if not ok or bgr is None:
                assert self._last_rgb is not None, f"Unreadable frame {idx} in {self.path}"
                return self._last_rgb
        rgb = cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)
        self._last_idx = idx
        self._last_rgb = rgb
        return rgb

    def close(self) -> None:
        self.cap.release()


def _tokenize_center_out(text: str) -> list[str]:
    """Split display text into per-character units (preserving ASCII tokens naturally)."""
    return list(text)


def _pair_tracking(a: str, b: str, base_track: float) -> float:
    """Natural typographic tracking: wide royal spacing for CJK, crisp tight kerning inside #A0003 / #C1001."""
    if a == " " or b == " ":
        return base_track * 0.15
    if a == "·" or b == "·":
        return base_track * 0.35
    if a.isascii() and b.isascii():
        return base_track * 0.18
    if a in ("（", "「") or b in ("）", "」"):
        return base_track * 0.10
    return base_track


def _render_gold_glyph_sprite(
    ch: str,
    font: ImageFont.FreeTypeFont,
    ascent: int,
    line_h: int,
    top_col: tuple[int, int, int],
    mid_col: tuple[int, int, int],
    bot_col: tuple[int, int, int],
    glow_r: int,
    shadow_dy: int,
    glow_strength: float = 0.42,
    halo_strength: float = 1.65,
) -> tuple[np.ndarray, np.ndarray, float, int]:
    """
    Pre-render ONE crisp gold-foil glyph sprite matching Opening Title Card (`make_gold_foil_text_layer`).
    Returns (rgb_u8, alpha_f32_3d, advance_w, pad_x).
    """
    adv = float(font.getlength(ch))
    pad = glow_r + 12
    gw = max(8, int(math.ceil(adv)) + pad * 2 + 8)
    gh = line_h + pad * 2 + shadow_dy + 4

    mask = Image.new("L", (gw, gh), 0)
    md = ImageDraw.Draw(mask)
    # Draw glyph using consistent vertical baseline so all characters share exact horizontal baseline!
    md.text((pad, pad), ch, font=font, fill=255)

    # Dark outer atmospheric halo (ensures crystal readability over snow-white Ink Wash / golden Sun!)
    halo = mask.filter(ImageFilter.GaussianBlur(glow_r))
    halo_arr = np.clip(np.array(halo, dtype=np.float32) * halo_strength, 0, 255).astype(np.uint8)
    out = Image.new("RGBA", (gw, gh), (8, 7, 11, 0))
    out.putalpha(Image.fromarray(halo_arr))

    # Warm inner gold bloom
    gbloom = mask.filter(ImageFilter.GaussianBlur(max(3, glow_r // 2)))
    gb_arr = np.clip(np.array(gbloom, dtype=np.float32) * glow_strength, 0, 255).astype(np.uint8)
    gb_img = Image.new("RGBA", (gw, gh), (246, 204, 98, 0))
    gb_img.putalpha(Image.fromarray(gb_arr))
    out = Image.alpha_composite(out, gb_img)

    # Crisp dark drop shadow
    shad = Image.new("L", (gw, gh), 0)
    shad.paste(mask, (0, shadow_dy))
    shad = shad.filter(ImageFilter.GaussianBlur(2.4))
    sh_img = Image.new("RGBA", (gw, gh), (4, 5, 9, 0))
    sh_img.putalpha(Image.fromarray(np.clip(np.array(shad, dtype=np.float32) * 0.88, 0, 255).astype(np.uint8)))
    out = Image.alpha_composite(out, sh_img)

    # Exact 3-stop vertical ivory-gold foil gradient shared uniformly across the entire baseline!
    yy = np.clip((np.arange(gh, dtype=np.float32) - (pad + ascent * 0.14)) / max(1.0, ascent * 0.82), 0.0, 1.0)
    grad = np.zeros((gh, gw, 3), dtype=np.uint8)
    for c in range(3):
        hi, mi, lo = float(top_col[c]), float(mid_col[c]), float(bot_col[c])
        col = np.where(yy < 0.46, hi + (mi - hi) * (yy / 0.46), mi + (lo - mi) * ((yy - 0.46) / 0.54))
        grad[:, :, c] = np.clip(col, 0, 255).astype(np.uint8)[:, None]
    face = Image.fromarray(grad, "RGB").convert("RGBA")
    face.putalpha(mask)
    out = Image.alpha_composite(out, face)

    arr = np.array(out, dtype=np.uint8)
    return arr[:, :, :3].copy(), (arr[:, :, 3:4].astype(np.float32) / 255.0), adv, pad


class TopCenterGoldTitle:
    """
    Opening-Title-Card-style royal gold foil encounter header positioned at TOP-CENTER.
      - Top small line: combat scene & tier (「出现场景」)
      - Center-expanding hairline brass rule with golden diamond
      - Main large line: exact localized encounter title (「遭遇战名称」)
    Both text rows animate PER-GLYPH FROM CENTER OUTWARD (「由中间向两边排列开」)!
    """

    def __init__(
        self,
        scene_text: str,
        title_text: str,
        *,
        y_scene: int = 44,
        y_rule: int = 66,
        y_title: int = 104,
        scene_size: int = 21,
        title_size: int = 48,
        scene_track: float = 5.2,
        title_track: float = 8.5,
        scrim_alpha: float = 0.48,
        title_cols: tuple[tuple[int, int, int], tuple[int, int, int], tuple[int, int, int]] = (
            (255, 250, 232), COL_VANILLA_GOLD, COL_GOLD_LO
        ),
        scene_cols: tuple[tuple[int, int, int], tuple[int, int, int], tuple[int, int, int]] = (
            (255, 248, 228), (242, 224, 178), (208, 176, 112)
        ),
    ):
        self.y_rule = y_rule
        self.scrim_alpha = scrim_alpha
        self.scene_glyphs, self.scene_half_w = self._build_line(
            scene_text, get_font(FONT_STS_ZHS_M, scene_size), y_scene, scene_track,
            scene_cols, glow_r=7, shadow_dy=2, glow_strength=0.22, halo_strength=1.95,
        )
        # Slightly tighten font & tracking automatically for extra-long 9+ char titles
        adj_size = title_size
        adj_track = title_track
        if len(title_text) >= 10:
            adj_size = max(38, title_size - 6)
            adj_track = max(4.2, title_track * 0.56)
        elif len(title_text) >= 8:
            adj_size = max(42, title_size - 3)
            adj_track = max(5.5, title_track * 0.72)
        self.title_glyphs, self.title_half_w = self._build_line(
            title_text, get_font(FONT_STS_ZHS_B, adj_size), y_title, adj_track,
            title_cols, glow_r=12, shadow_dy=4, glow_strength=0.40, halo_strength=1.90,
        )
        self.rule_half_w = int(max(118, min(360, max(self.title_half_w * 0.76, self.scene_half_w * 0.96) + 28)))

        # Precompute compact soft radial atmospheric dark scrim ROI behind top-center text (zero hard box!)
        sw = min(W, int(max(self.title_half_w, self.scene_half_w, self.rule_half_w) * 2 + 440))
        sh = min(310, y_title + 128)
        yy, xx = np.mgrid[0:sh, 0:sw].astype(np.float32)
        nx = (xx - sw * 0.5) / max(1.0, sw * 0.48)
        ny = (yy - (y_rule + 10.0)) / max(1.0, sh * 0.56)
        r2 = nx * nx + ny * ny
        # Keep gentle density up to very top screen edge
        top_lift = np.where(yy < y_rule + 10.0, np.exp(-((nx) ** 2) * 1.45) * (1.0 - (yy / max(1.0, y_rule + 10.0)) * 0.15), 0.0)
        sc = np.maximum(np.exp(-r2 * 1.65), top_lift * 0.85) * (1.0 - np.clip((yy - (sh - 58.0)) / 58.0, 0.0, 1.0))
        sc *= np.clip(1.0 - (np.abs(nx) ** 2.6), 0.0, 1.0)
        self._scrim_x0 = (W - sw) // 2
        self._scrim_w = sw
        self._scrim_h = sh
        self._scrim_m = (sc * scrim_alpha)[:, :, None].astype(np.float32)

    @staticmethod
    def _build_line(
        text: str,
        font: ImageFont.FreeTypeFont,
        y_center: int,
        tracking: float,
        cols: tuple[tuple[int, int, int], tuple[int, int, int], tuple[int, int, int]],
        glow_r: int,
        shadow_dy: int,
        glow_strength: float,
        halo_strength: float,
    ) -> tuple[list[tuple[np.ndarray, np.ndarray, float, int, int, float]], float]:
        chars = _tokenize_center_out(text)
        ascent, descent = font.getmetrics()
        line_h = ascent + descent + 4
        advs = [float(font.getlength(c)) for c in chars]
        gaps = [_pair_tracking(chars[i], chars[i + 1], tracking) for i in range(len(chars) - 1)]
        total_w = sum(advs) + sum(gaps)
        half_w = max(1.0, total_w * 0.5)
        # Visual ink baseline offset
        y_top = int(round(y_center - ascent * 0.52))
        cursor = -total_w * 0.5
        out = []
        max_abs_cx = 1.0
        tmp_pos = []
        for i, c in enumerate(chars):
            cx_off = cursor + advs[i] * 0.5
            tmp_pos.append((c, cx_off, advs[i]))
            if c != " ":
                max_abs_cx = max(max_abs_cx, abs(cx_off))
            cursor += advs[i] + (gaps[i] if i < len(gaps) else 0.0)

        for c, cx_off, adv in tmp_pos:
            if c == " ":
                continue
            rgb, af, _, pad = _render_gold_glyph_sprite(
                c, font, ascent, line_h, cols[0], cols[1], cols[2],
                glow_r=glow_r, shadow_dy=shadow_dy,
                glow_strength=glow_strength, halo_strength=halo_strength,
            )
            dist_norm = abs(cx_off) / max_abs_cx
            out.append((rgb, af, cx_off, int(round(adv * 0.5 + pad)), y_top - pad, dist_norm))
        return out, half_w

    @staticmethod
    def _blit_glyph(frame: np.ndarray, rgb: np.ndarray, af: np.ndarray, x0: int, y0: int, alpha: float) -> None:
        if alpha <= 0.01:
            return
        gh, gw = rgb.shape[:2]
        sx0 = max(0, -x0)
        sy0 = max(0, -y0)
        dx0 = max(0, x0)
        dy0 = max(0, y0)
        cw = min(gw - sx0, W - dx0)
        ch = min(gh - sy0, H - dy0)
        if cw <= 0 or ch <= 0:
            return
        a = af[sy0 : sy0 + ch, sx0 : sx0 + cw] * alpha
        dst = frame[dy0 : dy0 + ch, dx0 : dx0 + cw].astype(np.float32)
        src = rgb[sy0 : sy0 + ch, sx0 : sx0 + cw].astype(np.float32)
        frame[dy0 : dy0 + ch, dx0 : dx0 + cw] = np.clip(dst * (1.0 - a) + src * a, 0, 255).astype(np.uint8)

    def draw(self, frame: np.ndarray, enter_p: float, alpha: float = 1.0, *,
             scene_only_p: float | None = None, title_only_p: float | None = None,
             spread_from: float = 0.28, dy: int = 0) -> None:
        """
        Composite top-center gold title onto `frame` (in-place).
        `enter_p` in [0, 1] drives symmetric center-outward expansion (「由中间向两边排列开」).
        """
        if alpha <= 0.01:
            return
        ep = clamp01(enter_p)
        sp = ep if scene_only_p is None else clamp01(scene_only_p)
        tp = ep if title_only_p is None else clamp01(title_only_p)

        # 1. Soft atmospheric dark top-center scrim (zero hard borders!)
        sc_a = alpha * ease_out_cubic(min(1.0, max(sp, tp) * 1.45))
        if sc_a > 0.01 and self.scrim_alpha > 0.005:
            x0 = self._scrim_x0
            sw, sh = self._scrim_w, self._scrim_h
            m = self._scrim_m * sc_a
            roi = frame[0:sh, x0 : x0 + sw].astype(np.float32)
            # Deep obsidian-indigo tint (8, 9, 14) so shadow matches opening starry card!
            frame[0:sh, x0 : x0 + sw] = np.clip(roi * (1.0 - m) + np.array([8.0, 9.0, 14.0], dtype=np.float32) * m, 0, 255).astype(np.uint8)

        # 2. Center-expanding fine hairline brass rule + central gold diamond
        rp = ease_out_quart(clamp01(ep * 1.15))
        if rp > 0.02:
            cx = W // 2
            ry = self.y_rule + dy
            hw = int(round(self.rule_half_w * rp))
            ra = alpha * min(1.0, rp * 1.6)
            if hw >= 4 and 4 <= ry < H - 4:
                # Tapered brass line with dark drop shadow for crisp contrast on bright scenes
                x_l, x_r = max(0, cx - hw), min(W - 1, cx + hw)
                span_x = np.arange(x_l, x_r + 1, dtype=np.float32)
                edge_fade = np.clip(1.0 - (np.abs(span_x - cx) / max(1.0, hw)) ** 2.2, 0.0, 1.0)
                la = (edge_fade * (0.86 * ra))[:, None]
                sh_a = (edge_fade * (0.55 * ra))[:, None]
                frame[ry + 1, x_l : x_r + 1] = np.clip(
                    frame[ry + 1, x_l : x_r + 1].astype(np.float32) * (1.0 - sh_a), 0, 255
                ).astype(np.uint8)
                gold_ln = np.array(COL_VANILLA_GOLD, dtype=np.float32)
                frame[ry, x_l : x_r + 1] = np.clip(
                    frame[ry, x_l : x_r + 1].astype(np.float32) * (1.0 - la) + gold_ln * la, 0, 255
                ).astype(np.uint8)
                # Center diamond jewel
                r_d = max(2, int(round(5.0 * min(1.0, rp * 2.2))))
                pts = np.array([[cx, ry - r_d], [cx + r_d + 1, ry], [cx, ry + r_d], [cx - r_d - 1, ry]], np.int32)
                if ra > 0.92:
                    cv2.fillPoly(frame, [pts], COL_GOLD_HI, cv2.LINE_AA)
                else:
                    y1, y2 = max(0, ry - r_d - 2), min(H, ry + r_d + 3)
                    x1, x2 = max(0, cx - r_d - 3), min(W, cx + r_d + 4)
                    patch = frame[y1:y2, x1:x2].copy()
                    cv2.fillPoly(patch, [pts - np.array([x1, y1], np.int32)], COL_GOLD_HI, cv2.LINE_AA)
                    frame[y1:y2, x1:x2] = cv2.addWeighted(frame[y1:y2, x1:x2], 1.0 - ra, patch, ra, 0)

        # 3. Small scene kicker glyphs — center outward!
        cx_f = W * 0.5
        for rgb, af, cx_off, anchor_x, y_top, dist_n in self.scene_glyphs:
            gp = ease_out_quart(clamp01((sp - dist_n * 0.28) / 0.72))
            if gp <= 0.01:
                continue
            cur_cx = cx_f + cx_off * (spread_from + (1.0 - spread_from) * gp)
            ga = alpha * clamp01(gp * 1.55)
            self._blit_glyph(frame, rgb, af, int(round(cur_cx - anchor_x)), y_top + dy, ga)

        # 4. Large gold-foil encounter title glyphs — center outward!
        for rgb, af, cx_off, anchor_x, y_top, dist_n in self.title_glyphs:
            gp = ease_out_quart(clamp01((tp - dist_n * 0.30) / 0.70))
            if gp <= 0.01:
                continue
            cur_cx = cx_f + cx_off * (spread_from + (1.0 - spread_from) * gp)
            ga = alpha * clamp01(gp * 1.50)
            self._blit_glyph(frame, rgb, af, int(round(cur_cx - anchor_x)), y_top + dy, ga)


def apply_cinema_bars(frame: np.ndarray, bar_h: int) -> None:
    """Thin-gold-rimmed theatrical letterbox bars (in-place)."""
    if bar_h <= 0:
        return
    bh = min(120, bar_h)
    frame[:bh] = (6, 7, 10)
    frame[H - bh :] = (6, 7, 10)
    if bh >= 6:
        cv2.line(frame, (0, bh), (W, bh), (146, 118, 66), 1)
        cv2.line(frame, (0, H - bh - 1), (W, H - bh - 1), (146, 118, 66), 1)


class FullTrailerRenderer(Part1TrailerRenderer):
    def __init__(self, repo: Path):
        super().__init__(repo)

        # Open native 60fps direct-piped live Godot master clips (bosses + live Chinese settings UI!)
        self._boss_vids: dict[str, _SeqVideoReader] = {
            "ib": _SeqVideoReader(self.repo / CLIP_IB_SWEEP),
            "sm_moon": _SeqVideoReader(self.repo / CLIP_SM_MOON),
            "sm_sun": _SeqVideoReader(self.repo / CLIP_SM_SUN),
            "sm_fusion": _SeqVideoReader(self.repo / CLIP_SM_FUSION),
            "settings": _SeqVideoReader(self.repo / CLIP_SETTINGS),
        }

        # Extend beat-locked recoil shake table (ONLY clean deliberate moments — ZERO vibration during Sun/Moon rises!)
        self.shakes.extend([
            (T_PORTAL_IB_END, 10.5, 0.30),     # Boss I corridor entrance
            (T_IB_SHUTTER_END, 11.5, 0.28),    # 6-blade SLR aperture burst into 35mm Realism!
            (T_SM_DR_PEAK, 11.0, 0.36),        # -9.7 dB Diamond Ring Totality detonation (single smooth recoil!)
            (T_SM_FUSION_END, 11.5, 0.28),     # Diagonal razor-slash split slam!
            (T_SPLIT_END, 10.0, 0.34),         # Cliff drop-out into Settings epilogue
            (T_SETTINGS_END, 13.5, 0.40),      # Grand End Card gong!
            (T_END_STINGER, 4.5, 0.22),        # Final stinger chime
        ])
        for i, wf in enumerate(IB_WAVE_FRAMES):
            self.shakes.append((T_PORTAL_IB_END + wf / 60.0, 4.2 + i * 0.40, 0.14))

        self._build_top_center_encounter_titles()
        self._build_boss_finale_overlays()
        print("Top-center gold expanding titles & 60fps Boss Finale overlays ready.", flush=True)

    def close_boss_videos(self) -> None:
        for r in self._boss_vids.values():
            r.close()

    # ------------------------------------------------------------------
    # Top-Center Opening-Style Gold Foil Titles for ALL 22 Encounters + Bosses
    # ------------------------------------------------------------------
    def _build_top_center_encounter_titles(self) -> None:
        self.top_titles: dict[str, TopCenterGoldTitle] = {}
        for slug, fallback_cn, _, fallback_tag, _, _ in NORMAL_SHOTS:
            sc, cn = ENCOUNTER_TOP_META.get(slug, (fallback_tag, fallback_cn))
            self.top_titles[slug] = TopCenterGoldTitle(
                sc, cn,
                y_scene=44, y_rule=68, y_title=108,
                scene_size=20, title_size=48,
                scene_track=5.2, title_track=8.2,
                scrim_alpha=0.34,
            )
        for slug, fallback_cn, _, fallback_tag, _, _ in ELITE_SHOTS:
            sc, cn = ENCOUNTER_TOP_META.get(slug, (fallback_tag, fallback_cn))
            self.top_titles[slug] = TopCenterGoldTitle(
                sc, cn,
                y_scene=44, y_rule=68, y_title=110,
                scene_size=21, title_size=52,
                scene_track=5.4, title_track=9.2,
                scrim_alpha=0.36,
                title_cols=((255, 252, 236), (248, 206, 108), (192, 134, 48)),
            )

        # Boss I 8-world top-center headers (shared steady 「想象之兽」, switching to 「现实之兽」 on Realism!)
        self.ib_top_titles: list[TopCenterGoldTitle] = []
        for idx, (_, sc, cn) in enumerate(IB_STAGE_SPANS):
            is_real = (idx == len(IB_STAGE_SPANS) - 1)
            self.ib_top_titles.append(
                TopCenterGoldTitle(
                    sc, cn,
                    y_scene=42, y_rule=66, y_title=108,
                    scene_size=20, title_size=54,
                    scene_track=5.0, title_track=10.5,
                    scrim_alpha=0.28 if not is_real else 0.34,
                    title_cols=(
                        ((244, 250, 255), (206, 224, 240), (144, 168, 192))
                        if is_real else ((255, 250, 232), COL_VANILLA_GOLD, COL_GOLD_LO)
                    ),
                    scene_cols=(
                        ((238, 246, 255), (198, 218, 236), (154, 178, 200))
                        if is_real else ((255, 248, 228), (242, 224, 178), (208, 176, 112))
                    ),
                )
            )

        # Boss II 3-entrance top-center headers (light scrim so Sun/Moon/Eclipse crown stays pure & luminous!)
        self.sm_title_moon = TopCenterGoldTitle(
            "征程 · 铁道 · 首领", "杰作 #A0003 月",
            y_scene=38, y_rule=61, y_title=101,
            scene_size=20, title_size=52,
            scene_track=5.2, title_track=8.5,
            scrim_alpha=0.24,
            title_cols=((244, 250, 255), (218, 232, 248), (156, 184, 218)),
        )
        self.sm_title_sun = TopCenterGoldTitle(
            "征程 · 铁道 · 首领", "杰作 #A0002 日",
            y_scene=38, y_rule=61, y_title=101,
            scene_size=20, title_size=52,
            scene_track=5.2, title_track=8.5,
            scrim_alpha=0.22,
            title_cols=((255, 252, 234), (252, 208, 102), (198, 124, 38)),
        )
        self.sm_title_eclipse_pre = TopCenterGoldTitle(
            "征程 · 铁道 · 首领", "日全食合朔",
            y_scene=38, y_rule=61, y_title=101,
            scene_size=20, title_size=50,
            scene_track=5.2, title_track=11.0,
            scrim_alpha=0.24,
            title_cols=((255, 248, 228), (238, 204, 134), (174, 126, 58)),
        )
        self.sm_title_solunar = TopCenterGoldTitle(
            "征程 · 铁道 · 首领", "未竟之作 #A???? 明",
            y_scene=38, y_rule=61, y_title=101,
            scene_size=20, title_size=52,
            scene_track=5.2, title_track=8.0,
            scrim_alpha=0.16,
            title_cols=((255, 252, 238), (248, 214, 132), (196, 132, 54)),
        )
        # Live Settings Page Showcase top-center gold title (positioned above the 0.74x floating bezel!)
        self.cfg_title = TopCenterGoldTitle(
            "381 项配置  ·  379 项联机同步", "模组配置 · 全端适配",
            y_scene=29, y_rule=51, y_title=85,
            scene_size=18, title_size=42,
            scene_track=4.4, title_track=7.5,
            scrim_alpha=0.22,
        )

    def _make_settings_bottom_pill(self, tag: str, body: str, accent: tuple[int, int, int]) -> tuple:
        bw, bh = 1220, 62
        box = make_vanilla_hover_tip_box(self.tex_hover, bw, bh, border_scale=0.50, opacity=0.94)
        d = ImageDraw.Draw(box)
        cx = box.width // 2
        full_line = f"【{tag}】   {body}"
        draw_tracked_text(d, cx + 1, 32, full_line, get_font(FONT_STS_ZHS_M, 20), (0, 0, 0, 210), tracking=1.6, anchor_center=True)
        draw_tracked_text(d, cx, 31, full_line, get_font(FONT_STS_ZHS_M, 20), accent + (252,), tracking=1.6, anchor_center=True)
        rx, ry, rgb, af = pil_rgba_to_roi(box)
        return (rx + (W - box.width) // 2, ry + 992, rgb, af)

    # Override Part 1 monster/elite flashback rendering so corner hover-tip box is REMOVED
    # and replaced by our top-center opening-style center-outward expanding gold title!
    def _render_attack_flashback(self, slug: str, total_f: int, hit_f: int, boost: float,
                                 plate_roi: tuple, u: float, t: float,
                                 sx: float, sy: float, zp: float,
                                 is_elite: bool = False) -> np.ndarray:
        if not is_elite:
            # 16 Normals (1 beat = 0.588s, 24 live frames, hit_f = 11):
            if u < 0.45:
                wu = (u / 0.45) ** 1.15
                f_idx = int(round(wu * (hit_f - 1)))
                zoom = 1.02 + 0.03 * wu
            elif u <= 0.54:
                f_idx = hit_f
                zoom = 1.095 + zp
            else:
                fu = (u - 0.54) / 0.46
                f_idx = int(round(hit_f + fu * (total_f - 1 - hit_f)))
                zoom = 1.095 - 0.045 * ease_out_cubic(fu) + zp
            flash_dt = u - 0.46
            flash_amp = 0.16 if (0.0 <= flash_dt < 0.14) else 0.0
            flash_amt = flash_amp * ((1.0 - flash_dt / 0.14) ** 2.2) if flash_amp > 0 else 0.0
            enter_p = clamp01(u / 0.34)       # Crisp 0.20s center-outward spread inside 0.588s shot!
            alpha = min(clamp01(u / 0.10), clamp01((1.0 - u) / 0.12))
            spread_from = 0.32
        else:
            # 6 Elites (2 beats = 1.176s, 36 live frames, hit_f = 16):
            if u < 0.42:
                wu = (u / 0.42) ** 1.08
                f_idx = int(round(wu * (hit_f - 2)))
                zoom = 1.02 + 0.035 * wu
            elif u < 0.48:
                f_idx = hit_f - 1
                zoom = 1.065
            elif u <= 0.55:
                f_idx = hit_f
                zoom = 1.115 + zp
            else:
                fu = (u - 0.55) / 0.45
                f_idx = int(round(hit_f + (fu ** 0.92) * (total_f - 1 - hit_f)))
                zoom = 1.115 - 0.055 * ease_out_cubic(fu) + zp
            flash_dt = u - 0.48
            flash_amp = 0.22 if (0.0 <= flash_dt < 0.16) else 0.0
            flash_amt = flash_amp * ((1.0 - flash_dt / 0.16) ** 2.4) if flash_amp > 0 else 0.0
            enter_p = clamp01(u / 0.28)       # Lush 0.33s center-outward spread inside 1.176s shot!
            alpha = min(clamp01(u / 0.08), clamp01((1.0 - u) / 0.12))
            spread_from = 0.24

        raw = self.media.get_monster_frame(slug, f_idx, total_f, boost=boost)
        frame = ken_burns(raw, zoom, pan_x=-14.0 * (zoom - 1.02) * 12.0, pan_y=12.0 * (u - 0.5),
                          shake_x=sx, shake_y=sy)
        if flash_amt > 0.008:
            frame = add_anamorphic_flash(
                frame, flash_amt,
                tint=(255.0, 232.0, 182.0) if is_elite else (255.0, 244.0, 218.0),
                cy_frac=0.56,
            )
        self.top_titles[slug].draw(frame, enter_p=enter_p, alpha=alpha, spread_from=spread_from)
        return self._finish(frame, t, vig=0.28)

    # ------------------------------------------------------------------
    # Boss Map Portal Crests, Split Mask & Grand Finale End Card
    # ------------------------------------------------------------------
    def _make_boss_crest_medallion(self, icon_rel: str, glow_rgb: tuple[int, int, int],
                                   ring_rgb: tuple[int, int, int], top_col: tuple[int, int, int],
                                   bot_col: tuple[int, int, int]) -> np.ndarray:
        sz = 520
        cx = cy = sz // 2
        im = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
        sh = Image.new("L", (sz, sz), 0)
        ImageDraw.Draw(sh).ellipse([cx - 210, cy - 210, cx + 210, cy + 210], fill=232)
        sh = sh.filter(ImageFilter.GaussianBlur(24))
        sh_rgba = Image.new("RGBA", (sz, sz), (8, 6, 10, 0))
        sh_rgba.putalpha(sh)
        im = Image.alpha_composite(im, sh_rgba)

        d = ImageDraw.Draw(im)
        d.ellipse([cx - 196, cy - 196, cx + 196, cy + 196], fill=(20, 16, 14, 218), outline=ring_rgb + (242,), width=5)
        d.ellipse([cx - 182, cy - 182, cx + 182, cy + 182], outline=(255, 240, 200, 175), width=2)
        for k in range(8):
            ang = k * (math.tau / 8.0)
            tx = cx + math.cos(ang) * 196
            ty = cy + math.sin(ang) * 196
            r_d = 9 if k % 2 == 0 else 5
            d.polygon([(tx, ty - r_d), (tx + r_d, ty), (tx, ty + r_d), (tx - r_d, ty)], fill=COL_GOLD_HI + (240,))

        raw_ic = Image.open(self.repo / icon_rel)
        gold_ic = tint_alpha_image(raw_ic, 272, top_col=top_col, bot_col=bot_col, glow_col=glow_rgb, glow_r=14)
        if gold_ic.width > 346:
            sc = 346.0 / gold_ic.width
            gold_ic = gold_ic.resize((int(gold_ic.width * sc), int(gold_ic.height * sc)), Image.Resampling.LANCZOS)
        im.alpha_composite(gold_ic, (cx - gold_ic.width // 2, cy - gold_ic.height // 2))
        return np.array(im, dtype=np.uint8)

    def _make_compact_poetic_pill(self, cn: str, en: str, y_top: int,
                                  bw: int = 560, bh: int = 106, cn_size: int = 38) -> tuple:
        box = make_vanilla_hover_tip_box(self.tex_hover, bw, bh, border_scale=0.60, opacity=0.88)
        d = ImageDraw.Draw(box)
        cx = box.width // 2
        draw_tracked_text(d, cx + 2, 34 + 2, cn, get_font(FONT_STS_ZHS_B, cn_size), (0, 0, 0, 220), tracking=6.0, anchor_center=True)
        draw_tracked_text(d, cx, 34, cn, get_font(FONT_STS_ZHS_B, cn_size), COL_VANILLA_CREAM + (255,), tracking=6.0, anchor_center=True)
        draw_brass_rule(d, cx, 67, min(190, bw // 3), color=COL_VANILLA_GOLD + (195,), diamond=4)
        draw_tracked_text(d, cx, 84, en.upper(), get_font(FONT_STS_KREON_B, 14), COL_GOLD_HI + (232,), tracking=3.4, anchor_center=True)
        rx, ry, rgb, af = pil_rgba_to_roi(box)
        return (rx + (W - box.width) // 2, ry + y_top, rgb, af)

    def _make_boss_portal_pill(self, kicker: str, cn: str, en: str, accent: tuple[int, int, int]) -> tuple:
        bw, bh = 660, 134
        box = make_vanilla_hover_tip_box(self.tex_hover, bw, bh, border_scale=0.72, opacity=0.95)
        d = ImageDraw.Draw(box)
        cx = box.width // 2
        draw_tracked_text(d, cx, 24, kicker, get_font(FONT_STS_ZHS_B, 17), accent + (245,), tracking=4.0, anchor_center=True)
        draw_tracked_text(d, cx + 2, 52 + 2, cn, get_font(FONT_STS_ZHS_B, 42), (0, 0, 0, 220), tracking=5.0, anchor_center=True)
        draw_tracked_text(d, cx, 52, cn, get_font(FONT_STS_ZHS_B, 42), COL_VANILLA_CREAM + (255,), tracking=5.0, anchor_center=True)
        draw_tracked_text(d, cx, 108, en.upper(), get_font(FONT_STS_KREON_B, 16), COL_GOLD_HI + (235,), tracking=3.8, anchor_center=True)
        rx, ry, rgb, af = pil_rgba_to_roi(box)
        return (rx + (W - box.width) // 2, ry + 706, rgb, af)

    def _build_boss_finale_overlays(self) -> None:
        self.ov_map_boss_hdr = self._make_compact_poetic_pill(
            "终 局 首 领", "TERMINAL BOSSES — ACT III SUMMIT", y_top=908, bw=560, bh=106, cn_size=38
        )
        self.crest_beast = self._make_boss_crest_medallion(
            "images/map/imagination_beast_boss_icon.png",
            glow_rgb=(245, 198, 96), ring_rgb=COL_VANILLA_GOLD,
            top_col=(255, 248, 224), bot_col=COL_GOLD_LO,
        )
        self.crest_sunmoon = self._make_boss_crest_medallion(
            "images/map/sun_and_moon_boss_icon.png",
            glow_rgb=(255, 158, 76), ring_rgb=COL_AMBER,
            top_col=(255, 244, 214), bot_col=(196, 108, 42),
        )
        self.pill_beast = self._make_boss_portal_pill("征程 · 长廊 · 首领", "想象之兽", "BEAST OF IMAGINATION", COL_VANILLA_GOLD)
        self.pill_sunmoon = self._make_boss_portal_pill("征程 · 铁道 · 首领", "杰作 #A0002 日 · #A0003 月", "MASTERPIECES #A0002 & #A0003", COL_AMBER)

        # Settings Showcase 3-act concise bottom floating feature pills (pure verified facts!)
        self.cfg_pills = [
            self._make_settings_bottom_pill(
                "常规 · 全端适配",
                "低性能模式（第三幕画质节能） ·  手机触屏模式  ·  本地实时生效",
                COL_GOLD_HI,
            ),
            self._make_settings_bottom_pill(
                "遭遇 · 自由调参",
                "整体数值倍率 50%–300%（血/攻/盾） ·  出现权重 0%–1000%  ·  必定遭遇此 Boss",
                (255, 224, 152),
            ),
            self._make_settings_bottom_pill(
                "事件 · 实时概率",
                "181 项独立开关  ·  81 奇遇实时章节概率换算  ·  379 项联机主机同步",
                COL_VANILLA_GOLD,
            ),
        ]
        # Precompute soft drop-shadow ROI for floating 1472x828 live Settings viewport
        fw, fh = 1472, 828
        fx0, fy0 = (W - fw) // 2, 136
        self._cfg_rect = (fx0, fy0, fw, fh)
        sh_im = Image.new("L", (W, H), 0)
        ImageDraw.Draw(sh_im).rounded_rectangle([fx0 - 4, fy0 + 8, fx0 + fw + 4, fy0 + fh + 14], radius=14, fill=210)
        sh_im = sh_im.filter(ImageFilter.GaussianBlur(28))
        sh_rgba = Image.new("RGBA", (W, H), (2, 4, 8, 0))
        sh_rgba.putalpha(sh_im)
        self._cfg_shadow_roi = pil_rgba_to_roi(sh_rgba)

        # GRAND FINALE END CARD (103.879 -> 110.000s, pure player-facing copy, zero dev jargon!)
        filigree_big = make_filigree_border(self.tex_filigree, 1480, 790, corner_scale=0.88)
        fg_arr = np.array(filigree_big, np.float32)
        fg_arr[:, :, 3] *= 0.72
        filigree_soft = Image.fromarray(fg_arr.astype(np.uint8), "RGBA")
        emb_sm = tint_alpha_image(Image.open(self.repo / "images/map/sun_and_moon_boss_icon.png"), 166)
        emb_ib = tint_alpha_image(Image.open(self.repo / "images/map/imagination_beast_boss_icon.png"), 166)
        logo_fin = self._build_logo_lockup(sts2_h=102, things_h=91, gap=28, glow_r=9)

        ec = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        ec.alpha_composite(filigree_soft, ((W - 1480) // 2, (H - 790) // 2))
        ec.alpha_composite(logo_fin, ((W - logo_fin.width) // 2, 188))
        d = ImageDraw.Draw(ec)
        draw_brass_rule(d, W // 2, 344, 380, color=COL_VANILLA_GOLD + (220,), diamond=6)
        ec.alpha_composite(emb_sm, (W // 2 - 586, 388))
        ec.alpha_composite(emb_ib, (W // 2 + 372, 388))
        ec = Image.alpha_composite(ec, make_gold_foil_text_layer(
            (W, H), "尖塔：琐事", get_font(FONT_STS_ZHS_B, 120), W // 2, 466, tracking=16.0, glow_radius=18))
        ec = Image.alpha_composite(ec, make_gold_foil_text_layer(
            (W, H), "v3.0.0  ·  征程", get_font(FONT_STS_ZHS_B, 62), W // 2, 608, tracking=11.0, glow_radius=14,
            top_col=(255, 246, 222), mid_col=COL_GOLD_HI, bot_col=COL_VANILLA_GOLD))
        d = ImageDraw.Draw(ec)
        draw_brass_rule(d, W // 2, 682, 420, color=COL_VANILLA_GOLD + (212,), diamond=6)
        self.ov_final_end_base = pil_rgba_to_roi(ec)

        es = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        scrim = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        sd = ImageDraw.Draw(scrim)
        sd.rounded_rectangle([W // 2 - 340, 796, W // 2 + 340, 858], radius=28, fill=(8, 9, 14, 150))
        scrim = scrim.filter(ImageFilter.GaussianBlur(14))
        es = Image.alpha_composite(es, scrim)
        stat_box = make_vanilla_hover_tip_box(self.tex_hover, 1120, 68, border_scale=0.52, opacity=0.93)
        es.alpha_composite(stat_box, ((W - stat_box.width) // 2, 718))
        d = ImageDraw.Draw(es)
        stats_line = "2 章节   ·   10 首领   ·   58 遭遇   ·   81 奇遇   ·   63 卡牌   ·   38 药水   ·   38 遗物"
        draw_tracked_text(d, W // 2, 753, stats_line, get_font(FONT_STS_ZHS_M, 21),
                          COL_VANILLA_GOLD + (248,), tracking=1.8, anchor_center=True)
        draw_tracked_text(d, W // 2 + 1, 827, "感谢同行  ·  欢迎踏上征程",
                          get_font(FONT_STS_ZHS_B, 25), (0, 0, 0, 215), tracking=6.0, anchor_center=True)
        draw_tracked_text(d, W // 2, 826, "感谢同行  ·  欢迎踏上征程",
                          get_font(FONT_STS_ZHS_B, 25), COL_VANILLA_CREAM + (246,), tracking=6.0, anchor_center=True)
        self.ov_final_end_stinger = pil_rgba_to_roi(es)

        # Precompute anti-aliased diagonal razor-slash split mask & luminous platinum-gold aura
        yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
        seam_x = 1018.0 + (882.0 - 1018.0) * (yy / float(H - 1))
        dist = xx - seam_x
        self._split_mask_r = np.clip((dist + 1.5) / 3.0, 0.0, 1.0)[:, :, None]
        glow_core = np.exp(-((dist / 3.6) ** 2.0))
        glow_halo = np.exp(-((dist / 26.0) ** 2.0)) * 0.58
        self._split_glow = (
            glow_core[:, :, None] * np.array([255.0, 252.0, 240.0], dtype=np.float32)
            + glow_halo[:, :, None] * np.array([255.0, 224.0, 148.0], dtype=np.float32)
        )

    def _render_boss_portal(self, mode: str, tl: float, dur: float, t: float,
                            target_preview: np.ndarray) -> np.ndarray:
        p = clamp01(tl / dur)
        if mode == "beast":
            nx, ny = BOSS_MAP_XY_BEAST
            crest = self.crest_beast
            pill = self.pill_beast
            glow = (255, 206, 108)
            accent = COL_VANILLA_GOLD
            if p < 0.34:
                au = ease_in_out_cubic(p / 0.34)
                src_cx = self.map_w * 0.5
                src_cy = 1480.0 * (1.0 - au) + 335.0 * au
                scale = 0.78 + 0.14 * au
            else:
                lu = ease_in_out_cubic((p - 0.34) / 0.28)
                src_cx = (self.map_w * 0.5) * (1.0 - lu) + nx * lu
                src_cy = 335.0 * (1.0 - lu) + ny * lu
                scale = 0.92 + 0.50 * lu + 0.28 * smoothstep((p - 0.62) / 0.38)
            lift_start, zoom_start = 0.46, 0.78
        else:
            nx, ny = BOSS_MAP_XY_SUNMOON
            crest = self.crest_sunmoon
            pill = self.pill_sunmoon
            glow = (255, 162, 82)
            accent = COL_AMBER
            lu = ease_in_out_cubic(p / 0.38)
            src_cx = BOSS_MAP_XY_BEAST[0] * (1.0 - lu) + nx * lu
            src_cy = BOSS_MAP_XY_BEAST[1] * (1.0 - lu) + ny * lu
            scale = 0.94 + 0.48 * lu + 0.30 * smoothstep((p - 0.38) / 0.62)
            lift_start, zoom_start = 0.32, 0.72

        frame = self._sample_map_camera(self.bg_corridor_dark, src_cx, src_cy, scale, W * 0.5, H * 0.5)
        node_sx = W * 0.5 + (nx - src_cx) * scale
        node_sy = H * 0.5 + (ny - src_cy) * scale

        if mode == "beast" and 0.14 < p < 0.50:
            ha = min(smoothstep((p - 0.14) / 0.10), smoothstep((0.50 - p) / 0.10))
            blit_roi(frame, self.ov_map_boss_hdr, alpha=ha)

        if p > lift_start - 0.08:
            du = smoothstep((p - (lift_start - 0.08)) / 0.28)
            bl = cv2.GaussianBlur(frame, (0, 0), 1.5 + 13.0 * du)
            frame = np.clip(
                (frame.astype(np.float32) * (1.0 - du) + bl.astype(np.float32) * du) * (1.0 - 0.58 * du),
                0, 255,
            ).astype(np.uint8)

        if mode == "beast" and 0.24 < p < 0.60:
            ga = smoothstep((p - 0.24) / 0.12) * (1.0 - smoothstep((p - 0.48) / 0.12))
            sx_l = int(W * 0.5 + (BOSS_MAP_XY_SUNMOON[0] - src_cx) * scale)
            sy_l = int(H * 0.5 + (BOSS_MAP_XY_SUNMOON[1] - src_cy) * scale)
            blit_additive_sprite(frame, self.vfx_light, sx_l, sy_l, int(290 * scale), (255, 166, 86), ga * 0.45)
            blit_additive_sprite(frame, self.vfx_light, int(node_sx), int(node_sy), int(330 * scale), glow, ga * 0.62)

        if p >= zoom_start:
            ru = ease_in_out_cubic((p - zoom_start) / (1.0 - zoom_start))
            rad = int(round(math.hypot(W * 0.5, H * 0.5) * 1.08 * (ru ** 1.15)))
            mask = np.zeros((H, W), dtype=np.uint8)
            cv2.circle(mask, (W // 2, H // 2), max(1, rad), 255, -1, cv2.LINE_AA)
            ma = (mask.astype(np.float32) / 255.0)[:, :, None]
            frame = np.clip(frame.astype(np.float32) * (1.0 - ma) + target_preview.astype(np.float32) * ma, 0, 255).astype(np.uint8)
            if 12 < rad < 1140:
                cv2.circle(frame, (W // 2, H // 2), rad, accent, max(2, int(11 * (1.0 - ru))), cv2.LINE_AA)

        if p >= lift_start:
            if p < zoom_start:
                lu = ease_out_quart((p - lift_start) / max(0.05, zoom_start - lift_start - 0.04))
                cx_m = node_sx * (1.0 - lu) + (W * 0.5) * lu
                cy_m = node_sy * (1.0 - lu) + (H * 0.435) * lu
                sc_m = 0.42 * (1.0 - lu) + 0.88 * lu
                a_m = clamp01((p - lift_start) / 0.10)
                blit_additive_sprite(frame, self.vfx_light, int(cx_m), int(cy_m), int(620 * lu + 180), glow, 0.68 * lu)
                warp_rgba_onto(frame, crest, cx_m, cy_m, sc_m, math.sin(lu * math.pi) * (-3.5 if mode == "beast" else 3.5), a_m)
                pa = min(ease_out_cubic((p - lift_start - 0.06) / 0.12), smoothstep((zoom_start + 0.02 - p) / 0.08))
                blit_roi(frame, pill, dy=int((1.0 - ease_out_cubic((p - lift_start - 0.06) / 0.12)) * 18), alpha=pa)
            else:
                zu = (p - zoom_start) / (1.0 - zoom_start)
                sc_m = 0.88 + 5.2 * (zu ** 2.3)
                a_m = 1.0 - smoothstep((zu - 0.08) / 0.65)
                warp_rgba_onto(frame, crest, W * 0.5, H * 0.435 + 60 * zu, sc_m, 0.0, a_m)
                if zu < 0.6:
                    blit_additive_sprite(frame, self.vfx_light, W // 2, H // 2, int(640 + 700 * zu), glow, (1.0 - zu / 0.6) * 0.62)

        self.particles.draw(frame, t, intensity=0.68, color=glow)
        if mode == "sunmoon" and p < 0.10:
            frame = add_anamorphic_flash(frame, (1.0 - p / 0.10) * 0.34, cy_frac=0.50)
        return self._finish(frame, t, vig=0.38)

    # ------------------------------------------------------------------
    # Full 110.000s Frame Dispatcher (100% Native 60fps Bosses!)
    # ------------------------------------------------------------------
    def render_frame(self, fi: int) -> np.ndarray:
        t = fi / FPS
        # 0.000 -> 57.997s: Part 1 (with overridden top-center expanding gold titles on all 22 encounters!)
        if t < T_POTIONS_END:
            return super().render_frame(fi)

        sx, sy, zp = impact_shake(t, self.shakes)

        # 12. MAP BOSS ASCENT & PORTAL #5 -> IMAGINATION BEAST (57.997 -> 61.526s)
        if t < T_PORTAL_IB_END:
            tl = t - T_POTIONS_END
            dur = T_PORTAL_IB_END - T_POTIONS_END
            prev_boss = self._boss_vids["ib"].get(0)
            frame = self._render_boss_portal("beast", tl, dur, t, prev_boss)
            if tl < 0.28:
                prev_pot = self._render_potion_scene(
                    T_POTIONS_END - (T0 + 84.0 * BEAT) - 0.01,
                    T_POTIONS_END - (T0 + 84.0 * BEAT),
                    t, 0, 0,
                )
                a = smoothstep(tl / 0.28)
                frame = cv2.addWeighted(prev_pot, 1.0 - a, frame, a, 0)
            return frame

        # 13. BOSS I — 《想象之兽》 SILKY 60FPS CONTINUOUS 8-WORLD GPU RADIAL-WAVE SWEEP (61.526 -> 75.644s)
        if t < T_IB_REALISM_END:
            tl = t - T_PORTAL_IB_END
            dur = T_IB_REALISM_END - T_PORTAL_IB_END
            cf = int(round(tl * FPS))  # STRICT 1:1 unique Godot 60fps frame!
            raw = self._boss_vids["ib"].get(cf)

            # Subtle cold documentary grade fading in smoothly as real GPU 6-blade aperture wave opens into Realism
            if cf >= IB_REALISM_FRAME:
                r_mix = smoothstep((cf - IB_REALISM_FRAME) / 36.0)
                if r_mix > 0.01:
                    raw = add_cold_doc_grade(raw, strength=0.20 * r_mix)

            # Silky breathing zoom + soft wave ignition pulse (zero jerky cuts!)
            u_all = clamp01(tl / dur)
            zoom = 1.012 + 0.022 * math.sin(u_all * math.pi * 0.85) + zp * 0.65
            frame = ken_burns(raw, zoom, 0.0, 0.0, sx * 0.72, sy * 0.72)

            # Brief crisp 6-blade SLR shutter blink over the -10.5 dB silence breath right BEFORE GPU aperture opens!
            if T_IB_6WORLDS_END <= t < T_IB_SHUTTER_END:
                su = clamp01((t - T_IB_6WORLDS_END) / (T_IB_SHUTTER_END - T_IB_6WORLDS_END))
                if su < 0.42:
                    frame = apply_six_blade_shutter(frame, ease_out_quart(su / 0.42))
                elif su < 0.74:
                    return np.full((H, W, 3), (8, 10, 14), dtype=np.uint8)
                else:
                    frame = apply_six_blade_shutter(frame, 1.0 - ease_out_quart((su - 0.74) / 0.26))
                return frame

            # Entrance portal flash & GPU aperture reveal burst
            if tl < 0.34:
                frame = add_anamorphic_flash(frame, ((1.0 - tl / 0.34) ** 2.2) * 0.46, (255, 232, 174), 0.46)
            elif 0.0 <= t - T_IB_SHUTTER_END < 0.30:
                ru = (t - T_IB_SHUTTER_END) / 0.30
                frame = add_anamorphic_flash(frame, ((1.0 - ru) ** 2.3) * 0.30, (220, 234, 248), 0.46)

            if cf >= IB_REALISM_FRAME + 12:
                apply_viewfinder_brackets(frame, 0.86 * smoothstep((cf - (IB_REALISM_FRAME + 12)) / 22.0))

            # Identify active artistic world for top-center expanding gold header
            s_idx = 0
            for i, (sf, _, _) in enumerate(IB_STAGE_SPANS):
                if cf >= sf:
                    s_idx = i
            stage_start_f = IB_STAGE_SPANS[s_idx][0]
            stage_age = (cf - stage_start_f) / FPS
            out_fade = smoothstep((dur - tl) / 0.22)

            if s_idx == 0:
                self.ib_top_titles[0].draw(
                    frame, enter_p=clamp01(tl / 0.46),
                    alpha=min(clamp01(tl / 0.16), out_fade), spread_from=0.22,
                )
            elif s_idx < len(IB_STAGE_SPANS) - 1:
                # Keep large 「想象之兽」 locked rock-steady while the small scene world tag fans out cleanly!
                self.ib_top_titles[s_idx].draw(
                    frame, enter_p=1.0,
                    scene_only_p=clamp01(stage_age / 0.28),
                    title_only_p=1.0,
                    alpha=out_fade, spread_from=0.52,
                )
            else:
                # Fresh grand center-outward expansion for 「现实之兽」 right after 6-blade SLR shutter opens!
                self.ib_top_titles[s_idx].draw(
                    frame, enter_p=clamp01(stage_age / 0.48),
                    alpha=min(clamp01(stage_age / 0.14), out_fade), spread_from=0.20,
                )
            return self._finish(frame, t, vig=0.28 if cf < IB_REALISM_FRAME else 0.33)

        # 14. MAP PORTAL #6 -> SUN & MOON (75.644 -> 77.997s, 4B whip-pan across map top!)
        if t < T_PORTAL_SM_END:
            tl = t - T_IB_REALISM_END
            dur = T_PORTAL_SM_END - T_IB_REALISM_END
            prev_sm = self._boss_vids["sm_moon"].get(0)
            return self._render_boss_portal("sunmoon", tl, dur, t, prev_sm)

        # 15. BOSS II — ① 月的登场 (77.997 -> 83.879s = 10B, SILKY ZERO-HITCH STEADICAM 60FPS!)
        ov_sec = SM_OVERLAP_LEAD_F / FPS  # 0.4333s live moving cross-dissolve (ZERO frozen get(0)!)
        if t < T_SM_MOON_END:
            tl = t - T_PORTAL_SM_END
            dur = T_SM_MOON_END - T_PORTAL_SM_END
            cf = int(round(tl * FPS))
            raw = self._boss_vids["sm_moon"].get(cf)
            # Silky C2 bicubic push with ZERO shake & ZERO 1e-4 deadband!
            zoom = 1.004 + 0.022 * smootherstep(tl / dur)
            frame = ken_burns_cubic(raw, zoom)
            if tl < 0.36:
                frame = add_anamorphic_flash(frame, ((1.0 - tl / 0.36) ** 2.3) * 0.34, (194, 222, 255), 0.36)
            self.particles.draw(frame, t, intensity=0.36, color=(196, 224, 255))
            ta = min(smoothstep((tl - 0.18) / 0.30), smoothstep((dur - tl) / 0.46))
            self.sm_title_moon.draw(frame, enter_p=clamp01((tl - 0.14) / 0.56), alpha=ta, spread_from=0.22)
            # LIVE moving overlap cross-dissolve into sm_sun lead-in frames [0..25]!
            rem = dur - tl
            if rem < ov_sec:
                ov_f = max(0, min(SM_OVERLAP_LEAD_F - 1, int(round((ov_sec - rem) * FPS))))
                nxt = ken_burns_cubic(self._boss_vids["sm_sun"].get(ov_f), 1.004)
                a = smootherstep((ov_sec - rem) / ov_sec)
                frame = cv2.addWeighted(frame, 1.0 - a, nxt, a, 0)
            return self._finish(frame, t, vig=0.25)

        # 16. BOSS II — ② 日的登场 (83.879 -> 90.938s = 12B, SILKY ZERO-HITCH STEADICAM 60FPS!)
        if t < T_SM_SUN_END:
            tl = t - T_SM_MOON_END
            dur = T_SM_SUN_END - T_SM_MOON_END
            cf = SM_OVERLAP_LEAD_F + int(round(tl * FPS))
            raw = self._boss_vids["sm_sun"].get(cf)
            zoom = 1.004 + 0.024 * smootherstep(tl / dur)
            frame = ken_burns_cubic(raw, zoom)
            self.particles.draw(frame, t, intensity=0.44, color=(255, 222, 134))
            ta = min(smoothstep((tl - 0.85) / 0.34), smoothstep((dur - tl) / 0.46))
            self.sm_title_sun.draw(frame, enter_p=clamp01((tl - 0.80) / 0.58), alpha=ta, spread_from=0.22)
            # LIVE moving overlap cross-dissolve into sm_fusion lead-in frames [0..25]!
            rem = dur - tl
            if rem < ov_sec:
                ov_f = max(0, min(SM_OVERLAP_LEAD_F - 1, int(round((ov_sec - rem) * FPS))))
                nxt = ken_burns_cubic(self._boss_vids["sm_fusion"].get(ov_f), 1.004)
                a = smootherstep((ov_sec - rem) / ov_sec)
                frame = cv2.addWeighted(frame, 1.0 - a, nxt, a, 0)
            return self._finish(frame, t, vig=0.23)

        # 17. BOSS II — ③ 二者的合体 (90.938 -> 102.115s = 19B, SILKY C2 CONVERGENCE!)
        # Diamond Ring hits EXACTLY at t = 99.174s (168B = -9.7 dB absolute symphonic peak!)
        if t < T_SM_FUSION_END:
            tl = t - T_SM_SUN_END
            dur = T_SM_FUSION_END - T_SM_SUN_END
            cf = SM_OVERLAP_LEAD_F + int(round(tl * FPS))
            raw = self._boss_vids["sm_fusion"].get(cf)
            # Smooth C2 breath zoom peaking gently around convergence midpoint + single damped recoil on Diamond Ring
            u_f = clamp01(tl / dur)
            zoom = 1.004 + 0.032 * math.sin(smootherstep(u_f) * math.pi * 0.88) + zp * 0.45
            frame = ken_burns_cubic(raw, zoom, sx * 0.45, sy * 0.45)

            dt_dr = t - T_SM_DR_PEAK
            if -0.24 <= dt_dr < 0.58:
                fa = math.exp(-((dt_dr / 0.17) ** 2.0)) * 0.36 if dt_dr < 0 else ((1.0 - dt_dr / 0.58) ** 2.4) * 0.36
                frame = add_anamorphic_flash(frame, fa, (255, 248, 228), 0.24)

            self.particles.draw(frame, t, intensity=0.56 if t >= T_SM_DR_PEAK else 0.38, color=(255, 236, 182))

            if t < T_SM_DR_PEAK - 0.10:
                pa_pre = min(smoothstep((tl - 1.35) / 0.44), smoothstep(((T_SM_DR_PEAK - 0.25) - t) / 0.48))
                self.sm_title_eclipse_pre.draw(frame, enter_p=clamp01((tl - 1.30) / 0.62), alpha=pa_pre, spread_from=0.22)
            else:
                age_sol = t - T_SM_DR_PEAK
                pa_sol = min(smoothstep((age_sol + 0.02) / 0.26), smoothstep((dur - tl) / 0.30))
                self.sm_title_solunar.draw(frame, enter_p=clamp01((age_sol + 0.02) / 0.54), alpha=pa_sol, spread_from=0.18)

            if dur - tl < 0.42:
                apply_cinema_bars(frame, int(round(56 * smoothstep((0.42 - (dur - tl)) / 0.42))))
            return self._finish(frame, t, vig=0.27)

        # 18. LIVE 60FPS FULL-HEIGHT DIAGONAL SLASH DUAL-BOSS FINALE (102.115 -> 103.879s = 3B = 1.765s!)
        if t < T_SPLIT_END:
            tl = t - T_SM_FUSION_END
            dur = T_SPLIT_END - T_SM_FUSION_END
            u = clamp01(tl / dur)
            off_f = int(round(tl * FPS))
            left_src = add_cold_doc_grade(self._boss_vids["ib"].get(848 + off_f), 0.20)
            right_src = self._boss_vids["sm_fusion"].get(SM_OVERLAP_LEAD_F + 671 + off_f)

            slide = (1.0 - ease_out_quart(clamp01(u / 0.34))) * 26.0
            M_l = np.array([[1.0, 0.0, -838.0 + slide], [0.0, 1.0, 48.0]], dtype=np.float32)
            M_r = np.array([[1.0, 0.0, 468.0 - slide], [0.0, 1.0, 0.0]], dtype=np.float32)
            left_p = cv2.warpAffine(left_src, M_l, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
            right_p = cv2.warpAffine(right_src, M_r, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
            comp = (
                left_p.astype(np.float32) * (1.0 - self._split_mask_r)
                + right_p.astype(np.float32) * self._split_mask_r
                + self._split_glow
            )
            frame = np.clip(comp, 0, 255).astype(np.uint8)
            dm = np.array([[950, H // 2 - 22], [970, H // 2],
                           [950, H // 2 + 22], [930, H // 2]], np.int32)
            cv2.fillPoly(frame, [dm], (255, 250, 232), cv2.LINE_AA)
            frame = ken_burns_cubic(frame, 1.012 + 0.088 * (u ** 1.45) + zp * 0.55, sx * 0.60, sy * 0.60)
            self.particles.draw(frame, t, intensity=0.65, color=(255, 234, 174))
            apply_cinema_bars(frame, int(round(56 * (1.0 - smoothstep((u - 0.68) / 0.32)))))

            if u < 0.22:
                frame = add_anamorphic_flash(frame, ((1.0 - u / 0.22) ** 2.3) * 0.32, (255, 246, 220), 0.50)
            if u > 0.58:
                bu = (u - 0.58) / 0.42
                frame = add_anamorphic_flash(frame, (bu ** 2.0) * 0.96, (255, 244, 214), 0.48)
            return self._finish(frame, t, vig=0.22 * (1.0 - clamp01((u - 0.60) / 0.40)))

        # 19. COMPACT LIVE 60FPS MOD SETTINGS PAGE SHOWCASE (103.879 -> 109.762s = 10B = 5.882s!)
        # 3 crisp acts: Tab 0 常规 (低性能/手机触屏) -> Tab 1 遭遇 + live NThingsTuningPopup -> Tab 3 事件 (实时概率)
        if t < T_SETTINGS_END:
            tl = t - T_SPLIT_END
            dur = T_SETTINGS_END - T_SPLIT_END
            u = clamp01(tl / dur)
            cf = int(round(tl * FPS))  # 0..353 exact 1:1 60fps frames from live Godot NThingsSettingsSubmenu!

            # Darkened live 60fps corridor cloud sea seamlessly bridging into the Grand End Card!
            vf = self.media.get_video_frame("build/trailer_live/rest/live_corridor_dusk_1080p60.mp4", 10 + cf)
            frame = np.clip(
                ken_burns_cubic(vf, 1.04 - 0.018 * smootherstep(u)).astype(np.float32) * 0.26,
                0, 255,
            ).astype(np.uint8)
            self.particles.draw(frame, t, intensity=0.42, color=(255, 224, 148))

            # Floating golden-beveled live Godot 1920x1080 settings viewport (1472x828 crisp Lanczos/Area resize!)
            enter_a = ease_out_cubic(clamp01(tl / 0.34))
            exit_a = smoothstep(clamp01((dur - tl) / 0.34))
            panel_a = min(enter_a, exit_a)
            lift_dy = int(round((1.0 - enter_a) * 20.0 - (1.0 - exit_a) * 14.0))

            blit_roi(frame, self._cfg_shadow_roi, dy=lift_dy, alpha=panel_a * 0.92)
            fx0, fy0, fw, fh = self._cfg_rect
            dy_y0 = fy0 + lift_dy
            cfg_rgb = self._boss_vids["settings"].get(cf)
            cfg_sm = cv2.resize(cfg_rgb, (fw, fh), interpolation=cv2.INTER_AREA)
            # Subtle warm highlight pulse on tab switch boundaries (f=120 & f=250)
            for sw_f in (120, 250):
                dt_sw = (cf - sw_f) / FPS
                if 0.0 <= dt_sw < 0.20:
                    pa_sw = ((1.0 - dt_sw / 0.20) ** 2.2) * 0.14
                    cfg_sm = np.clip(cfg_sm.astype(np.float32) + pa_sw * 255.0, 0, 255).astype(np.uint8)

            # Composite viewport with crisp double hairline brass frame
            y1, y2 = max(0, dy_y0), min(H, dy_y0 + fh)
            sy1 = y1 - dy_y0
            if y2 > y1:
                if panel_a > 0.99:
                    frame[y1:y2, fx0 : fx0 + fw] = cfg_sm[sy1 : sy1 + (y2 - y1)]
                else:
                    frame[y1:y2, fx0 : fx0 + fw] = cv2.addWeighted(
                        frame[y1:y2, fx0 : fx0 + fw], 1.0 - panel_a,
                        cfg_sm[sy1 : sy1 + (y2 - y1)], panel_a, 0,
                    )
                border_col = tuple(int(c * panel_a + 18 * (1.0 - panel_a)) for c in COL_VANILLA_GOLD)
                inner_col = tuple(int(c * panel_a + 18 * (1.0 - panel_a)) for c in (96, 130, 152))
                cv2.rectangle(frame, (fx0 - 2, dy_y0 - 2), (fx0 + fw + 1, dy_y0 + fh + 1), border_col, 2, cv2.LINE_AA)
                cv2.rectangle(frame, (fx0, dy_y0), (fx0 + fw - 1, dy_y0 + fh - 1), inner_col, 1, cv2.LINE_AA)
                # 4 small corner gold diamond accents matching opening filigree
                for cx_c, cy_c in ((fx0 - 2, dy_y0 - 2), (fx0 + fw + 1, dy_y0 - 2),
                                   (fx0 - 2, dy_y0 + fh + 1), (fx0 + fw + 1, dy_y0 + fh + 1)):
                    dpts = np.array([[cx_c, cy_c - 6], [cx_c + 6, cy_c], [cx_c, cy_c + 6], [cx_c - 6, cy_c]], np.int32)
                    cv2.fillPoly(frame, [dpts], COL_GOLD_HI, cv2.LINE_AA)

            # Top-center opening-title gold foil header (ZERO overlap with floating bezel!)
            self.cfg_title.draw(frame, enter_p=clamp01((tl - 0.04) / 0.46), alpha=panel_a, spread_from=0.22)

            # Bottom floating native hover_tip feature pill switching cleanly per act (f=0..119, 120..249, 250..)
            if cf < 120:
                p_idx, p_age, p_rem = 0, cf / FPS, (120 - cf) / FPS
            elif cf < 250:
                p_idx, p_age, p_rem = 1, (cf - 120) / FPS, (250 - cf) / FPS
            else:
                p_idx, p_age, p_rem = 2, (cf - 250) / FPS, (dur - tl)
            pill_a = min(panel_a, ease_out_cubic(clamp01(p_age / 0.16)), smoothstep(clamp01(p_rem / 0.14)))
            blit_roi(frame, self.cfg_pills[p_idx], dy=int(round((1.0 - ease_out_cubic(clamp01(p_age / 0.18))) * 10)), alpha=pill_a)

            # Recover smoothly from the white-gold supernova bloom at 103.879s!
            if tl < 0.56:
                frame = add_anamorphic_flash(frame, ((1.0 - tl / 0.56) ** 2.4) * 0.90, (255, 244, 214), 0.48)
            return self._finish(frame, t, vig=0.34)

        # 20. GRAND FINALE END CARD (109.762 -> 116.000s, +4B BAR 45 STINGER @ 112.115s!)
        tl = t - T_SETTINGS_END
        dur = FULL_DURATION_SEC - T_SETTINGS_END
        u = clamp01(tl / dur)
        # Continue live dusk corridor frame index seamlessly right where Settings section left off!
        vf = self.media.get_video_frame("build/trailer_live/rest/live_corridor_dusk_1080p60.mp4", 10 + 353 + int(round(tl * FPS)))
        frame = np.clip(
            ken_burns_cubic(vf, 1.055 - 0.038 * smootherstep(u) + zp * 0.45, sx * 0.45, sy * 0.45).astype(np.float32) * 0.33,
            0, 255,
        ).astype(np.uint8)
        self.particles.draw(frame, t, intensity=0.88, color=(255, 226, 152))
        blit_roi(frame, self.ov_final_end_base, dx=int(sx * 0.25), dy=int(sy * 0.25), alpha=ease_out_cubic(tl / 0.45))

        if t >= T_END_STINGER - 0.02:
            ts = t - (T_END_STINGER - 0.02)
            sa = ease_out_cubic(ts / 0.34)
            blit_roi(frame, self.ov_final_end_stinger, dy=int((1.0 - sa) * 16), alpha=sa)
            if ts < 0.58:
                frame = add_anamorphic_flash(frame, ((1.0 - ts / 0.58) ** 2.4) * 0.36, (255, 236, 182), 0.68)

        if tl < 0.62:
            frame = add_anamorphic_flash(frame, ((1.0 - tl / 0.62) ** 2.3) * 0.68, (255, 240, 198), 0.46)

        frame = self._finish(frame, t, vig=0.40)
        if t >= FULL_DURATION_SEC - 1.65:
            fade = 1.0 - smootherstep((t - (FULL_DURATION_SEC - 1.65)) / 1.58)
            frame = (frame.astype(np.float32) * fade).astype(np.uint8)
        return frame


def render_v2_keyframe_sheets(renderer: FullTrailerRenderer, out_dir: Path) -> None:
    out_dir.mkdir(parents=True, exist_ok=True)
    times = [
        # Boss I Opening 0% -> 33% -> 66% -> 100% Starry Night Corridor Corruption!
        T_PORTAL_IB_END + 0.08,                # 0% pristine sunlit stone corridor!
        T_PORTAL_IB_END + 1.15,                # ~33% top-down Starry Night paint bleed!
        T_PORTAL_IB_END + 2.25,                # ~66% dusk -> cobalt-gold oil flood!
        T_PORTAL_IB_END + 3.55,                # 100% full swirling Starry Night!
        # Boss I Accelerating GPU SDF waves + 6-blade shutter
        T_PORTAL_IB_END + (IB_WAVE_FRAMES[0] + 22) / 60.0,  # Ink bleed wave
        T_PORTAL_IB_END + (IB_WAVE_FRAMES[1] + 20) / 60.0,  # Collage paper tear
        T_PORTAL_IB_END + (IB_WAVE_FRAMES[3] + 16) / 60.0,  # Aero soap bubble
        T_PORTAL_IB_END + (IB_REALISM_FRAME + 20) / 60.0,   # 6-blade SLR aperture -> Realism!
        # Boss II Silky C2 Entrances & Live Moving Overlaps
        T_PORTAL_SM_END + 1.85,                # Moon rising
        T_SM_MOON_END - 0.20,                  # Live moving Moon->Sun dissolve!
        T_SM_MOON_END + 3.10,                  # Sun rising
        T_SM_SUN_END - 0.20,                   # Live moving Sun->Eclipse dissolve!
        T_SM_SUN_END + 5.60,                   # Partial Eclipse merge
        T_SM_DR_PEAK + 0.04,                   # Diamond Ring (-9.7 dB peak!)
        T_SM_DR_PEAK + 1.25,                   # 未竟之作 #A???? 明 totality
        T_SM_FUSION_END + 0.72,                # 60fps Diagonal Slash Dual-Boss Split
        # Compact 6s Live Mod Settings Page Showcase (3 acts!) + Grand End Card
        T_SPLIT_END + 0.90,                    # Tab 0 常规 (手机模式 ON)
        T_SPLIT_END + 1.55,                    # Tab 0 常规 (低性能模式 + 手机模式 ON!)
        T_SPLIT_END + 2.28,                    # Tab 1 遭遇 (card grid w/ 调参 button)
        T_SPLIT_END + 3.25,                    # Tab 1 NThingsTuningPopup (aqua nerf / weight)
        T_SPLIT_END + 3.92,                    # Tab 1 NThingsTuningPopup (coral 160% + 必定遭遇!)
        T_SPLIT_END + 4.75,                    # Tab 3 事件 (81 events + 预估概率)
        T_SPLIT_END + 5.45,                    # Tab 3 事件 (scrolled + live toggle!)
        113.20,                                # Grand Finale End Card + stinger pill!
    ]
    cw, ch = 480, 270
    rows = math.ceil(len(times) / 4)
    sheet = Image.new("RGB", (cw * 4, ch * rows), (8, 8, 12))
    d = ImageDraw.Draw(sheet)
    for i, ts in enumerate(times):
        fr = renderer.render_frame(min(FULL_N_FRAMES - 1, int(round(ts * FPS))))
        x, y = (i % 4) * cw, (i // 4) * ch
        sheet.paste(Image.fromarray(fr).resize((cw, ch), Image.Resampling.LANCZOS), (x, y))
        d.rectangle([x, y, x + 108, y + 21], fill=(0, 0, 0))
        d.text((x + 5, y + 4), f"t={ts:6.2f}s", fill=(255, 224, 120))
    sp = out_dir / "v3_qa_sheet.png"
    sheet.save(sp)
    print(f"Saved {sp} ({sp.stat().st_size/1048576:.2f} MiB)")

    for tag, ts in [
        ("v3_qa_ib_corrupt_00", T_PORTAL_IB_END + 0.08),
        ("v3_qa_ib_corrupt_50", T_PORTAL_IB_END + 1.75),
        ("v3_qa_cfg_tab0", T_SPLIT_END + 1.55),
        ("v3_qa_cfg_popup", T_SPLIT_END + 3.85),
        ("v3_qa_cfg_tab3", T_SPLIT_END + 5.35),
        ("v3_qa_endcard", 113.20),
    ]:
        fr = renderer.render_frame(min(FULL_N_FRAMES - 1, int(round(ts * FPS))))
        Image.fromarray(fr).save(out_dir / f"{tag}_1080p.png")
        print(f"Saved {tag}_1080p.png")


def encode_full_trailer(renderer: FullTrailerRenderer, audio_wav: Path, out_mp4: Path,
                        crf: int = 15, preset: str = "medium") -> None:
    if not audio_wav.is_file():
        raise FileNotFoundError(f"Full master audio WAV missing: {audio_wav}")
    out_mp4.parent.mkdir(parents=True, exist_ok=True)
    cmd = [
        "ffmpeg", "-y", "-v", "warning",
        "-f", "rawvideo", "-vcodec", "rawvideo",
        "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS),
        "-i", "pipe:0",
        "-i", str(audio_wav),
        "-map", "0:v:0", "-map", "1:a:0",
        "-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p",
        "-c:v", "libx264", "-profile:v", "high", "-level:v", "4.2",
        "-preset", preset, "-crf", str(crf),
        "-x264-params", "aq-mode=3:colorprim=bt709:transfer=bt709:colormatrix=bt709:ref=4:bframes=4",
        "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709", "-color_range", "tv",
        "-c:a", "aac", "-b:a", "320k", "-ar", "48000", "-ac", "2",
        "-movflags", "+faststart",
        "-t", f"{FULL_DURATION_SEC:.3f}",
        str(out_mp4),
    ]
    print(f"Encoding FULL trailer v2 -> {out_mp4} ({FULL_N_FRAMES} frames @ {FPS} fps, CRF {crf}, {preset})...", flush=True)
    proc = subprocess.Popen(cmd, stdin=subprocess.PIPE)
    assert proc.stdin is not None
    t0 = time.perf_counter()
    try:
        for fi in range(FULL_N_FRAMES):
            proc.stdin.write(renderer.render_frame(fi).tobytes())
            if (fi + 1) % 300 == 0 or fi + 1 == FULL_N_FRAMES:
                el = time.perf_counter() - t0
                fps_now = (fi + 1) / max(1e-6, el)
                eta = (FULL_N_FRAMES - fi - 1) / max(1e-6, fps_now)
                print(f"  [{fi + 1:4d}/{FULL_N_FRAMES}] {100*(fi+1)/FULL_N_FRAMES:5.1f}%  "
                      f"elapsed={el:6.1f}s  speed={fps_now:5.1f} fps  eta={eta:5.1f}s", flush=True)
    finally:
        proc.stdin.close()
    rc = proc.wait()
    if rc != 0:
        raise RuntimeError(f"FFmpeg exited with code {rc}")
    el = time.perf_counter() - t0
    print(f"FULL ENCODE COMPLETE in {el:.1f}s! Size: {out_mp4.stat().st_size / 1048576:.2f} MiB", flush=True)


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--repo", default=r"d:\Things\Things-Workspace\STS2_Things")
    ap.add_argument("--audio", default=r"d:\Things\Things-Workspace\STS2_Things\build\trailer\v3_trailer_full_audio_master.wav")
    ap.add_argument("--out", default=r"d:\Things\Things-Workspace\STS2_Things\build\trailer\sts2_things_v3_0_0_trailer_final_1080p60.mp4")
    ap.add_argument("--qa-dir", default=r"C:\Users\adner\.gemini\antigravity\brain\0cf8d1d9-e8df-459e-8241-4259b29237be\scratch")
    ap.add_argument("--preview-keyframes", action="store_true")
    ap.add_argument("--crf", type=int, default=15)
    ap.add_argument("--preset", default="medium")
    args = ap.parse_args()

    renderer = FullTrailerRenderer(Path(args.repo))
    try:
        if args.preview_keyframes:
            render_v2_keyframe_sheets(renderer, Path(args.qa_dir))
        else:
            encode_full_trailer(renderer, Path(args.audio), Path(args.out), crf=args.crf, preset=args.preset)
    finally:
        renderer.close_boss_videos()
        renderer.media.close()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
