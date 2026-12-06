#!/usr/bin/env python3
"""
STS2_Things (尖塔：琐事) v3.0.0 Release Trailer — Part 1 (100% Live-Rendered, 1920x1080 @ 60fps, 62.000s).

Directorial Storyboard (Bosses intentionally deferred to Part 2):
  1. Opening Title Card (0.000 -> 5.056s): Official Slay the SPIRE II + user's hand-lettered Things
     wordmark side-by-side in identical ivory-gold gradient, unstretched vanilla relic_inspect_frame.png
     gold filigree border, twin boss gold emblems, 尖塔：琐事 / v3.0.0 · 征程 / THE JOURNEY — MAJOR CONTENT UPDATE.
     (Bottom "自 v2.0.13..." line cleanly omitted.)
  2. Top-to-Bottom Live Map Scroll (5.056 -> 12.115s): Freshly live-rendered Godot NMapScreen Act 3
     dual-route 9-column vellum map scrolling strictly TOP -> BOTTOM beside vanilla reward_panel + reward_banner.
  3. Map UI Node Zoom-Through Portals (genuine vanilla STS2-V111 atlas icons lifted from exact verified
     map node pixels -> hero medallion lift -> radial / split-screen zoom-through):
     - Portal #1 map_monster (445, 2052) -> 16 Normal/Weak live monster attack-peak flashbacks (1 beat each!)
     - Portal #2 map_elite   (932, 1393) ->  6 Elite live monster attack-peak flashbacks (2 beats each!)
     - Portal #3 map_rest    (682, 1212) -> Dual fresh Vulkan 60fps Rest Sites top/bottom split-screen!
     - Portal #4 map_unknown (682, 1719) -> 43 brand-new live event illustrations dealt strictly L/R/L/R
       with accelerating tempo onto a tilted postcard stack -> folded paper parcel wrap + twine ->
       distressed crimson 「43 个新事件」 ink stamp slam!
  4. Potions Showcase (49.762 -> 57.997s): Standalone perspective shop_rug floor stage — hero bottle
     drop-bounce -> sweeping radial wave cascade of 28 more unique mod potions -> 10+10+9 multi-column grid ->
     native vanilla hover_tip.png effect tooltip (100% pure in-world copy, zero dev jargon).
  5. Clean Part 1 Ending / Boss Handoff (57.997 -> 62.000s).

ZERO reuse of prior workspace preview videos/GIFs; all dynamic map, monster, and rest-site media are
freshly rendered via Godot 4.5.1 under build/trailer_live/.
"""

from __future__ import annotations

import argparse
import hashlib
import math
import subprocess
import sys
import time
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

# Ensure sibling import for shared beat-locked timing constants
SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

from build_v3_0_0_trailer_part1_audio import (  # noqa: E402
    BEAT,
    DURATION_SEC,
    EVT_STAMP_HIT,
    EVT_WRAP_END,
    EVT_WRAP_START,
    T0,
    T_ELITES_END,
    T_EVENTS_END,
    T_MAP_END,
    T_NORMALS_END,
    T_PORTAL_ELI_END,
    T_PORTAL_EVT_END,
    T_PORTAL_MON_END,
    T_PORTAL_RST_END,
    T_POTIONS_END,
    T_REST_END,
    T_TITLE_END,
    event_card_land_times,
)
from build_v3_0_0_trailer import (  # noqa: E402
    COL_AMBER,
    COL_CYAN,
    COL_GOLD_HI,
    COL_GOLD_LO,
    COL_SILVER,
    COL_VANILLA_BLUE,
    COL_VANILLA_CREAM,
    COL_VANILLA_GOLD,
    FONT_STS_KREON_B,
    FONT_STS_KREON_R,
    FONT_STS_SPECTRAL_B,
    FONT_STS_ZHS_B,
    FONT_STS_ZHS_M,
    VANILLA_ROOT,
    VanillaParticleField,
    add_anamorphic_flash,
    blit_additive_sprite,
    blit_potion_transformed,
    blit_rgba_arr,
    blit_roi,
    clamp01,
    draw_brass_rule,
    draw_rich_sts_text,
    draw_tracked_text,
    drop_bounce_physics,
    ease_in_out_cubic,
    ease_out_cubic,
    ease_out_quart,
    get_font,
    impact_shake,
    ken_burns,
    make_bottom_scrim,
    make_filigree_border,
    make_gold_foil_text_layer,
    make_reward_banner_header,
    make_vanilla_hover_tip_box,
    make_vignette_mask,
    pil_rgba_to_roi,
    smootherstep,
    smoothstep,
    tint_alpha_image,
)

Image.MAX_IMAGE_PIXELS = None

W, H = 1920, 1080
FPS = 60
N_FRAMES = int(round(DURATION_SEC * FPS))  # 3,720 exact frames

THINGS_MASK_DEFAULT = Path(
    r"C:\Users\adner\.gemini\antigravity\brain\0cf8d1d9-e8df-459e-8241-4259b29237be\scratch\things_wordmark_mask.png"
)

# 16 Brand-New Normal/Weak Encounters (exact zhs titles verified from STS2_Things/localization/zhs/encounters.json!)
# (slug, title_cn, title_en, region_tag, accent_rgb, brightness_boost)
NORMAL_SHOTS = [
    ("stained_glass_sparrows", "彩窗残翼", "STAINED-GLASS SPARROWS", "拱窗走廊", COL_VANILLA_GOLD, 1.00),
    ("unframed_portrait",      "越框肖像画与静物陪框", "UNFRAMED PORTRAIT", "拱窗走廊", COL_AMBER, 1.00),
    ("arsonist",               "纵火者", "ARSONIST", "拱窗走廊", COL_AMBER, 1.00),
    ("timewarp_pocketwatch",   "时间扭曲之怀表", "TIMEWARP POCKETWATCH", "拱窗走廊", COL_VANILLA_GOLD, 1.00),
    ("sun_moon_totems",        "日之图腾与月之图腾", "SUN & MOON TOTEMS", "拱窗走廊", COL_GOLD_HI, 1.00),
    ("lantern_snuffer",        "巡夜熄灯吏", "LANTERN SNUFFER", "拱窗走廊", COL_CYAN, 1.16),
    ("twin_astrolabe",         "双面星盘卫", "TWIN ASTROLABE", "拱窗走廊", COL_VANILLA_GOLD, 1.00),
    ("corridor_mason",         "残廊石匠与拱柱", "CORRIDOR MASON", "拱窗走廊", COL_AMBER, 1.00),
    ("tetra_construct",        "失败作#C1001 四体", "TETRA CONSTRUCT", "拱窗走廊", COL_SILVER, 1.03),
    ("misprint_type_imps",     "错印活字偶", "MISPRINT TYPE-IMPS", "无尽书库", COL_VANILLA_GOLD, 1.00),
    ("ticket_inspector",       "列车检票员与售票员", "TICKET INSPECTOR & SELLER", "海滨铁道", COL_CYAN, 1.00),
    ("dining_car_waiter",      "餐车侍者", "DINING CAR WAITER", "海滨铁道", COL_GOLD_HI, 1.00),
    ("teapot_seagull",         "茶壶蟹与煤烟海鸥", "TEAPOT CRABS & SOOT GULL", "海滨铁道", COL_CYAN, 1.00),
    ("bloodwing_moth",         "血翼悬蛾", "BLOODWING MOTH", "茂林", (236, 108, 108), 1.08),
    ("hanging_worms",          "倒挂绒虫", "HANGING WORMS", "茂林", (156, 224, 138), 1.08),
    ("hanging_cocoon",         "倒悬茧", "HANGING COCOON", "茂林", (232, 128, 118), 1.08),
]

# 6 Brand-New Act 3 Elite Encounters (exact zhs titles verified from encounters.json!)
ELITE_SHOTS = [
    ("eclipse_devourer",  "衔日食影兽", "ECLIPSE DEVOURER", "精英 · 拱窗走廊", COL_AMBER, 1.04),
    ("greedy_tome",       "贪婪巨著", "GREEDY TOME", "精英 · 无尽书库", COL_VANILLA_GOLD, 1.02),
    ("vakuu_remnant",     "我（瓦库之余孽）", "REMNANT OF VAKUU", "精英 · 无尽书库", COL_CYAN, 1.00),
    ("brake_fiend",       "司闸鬼", "BRAKE FIEND", "精英 · 海滨铁道", COL_CYAN, 1.02),
    ("coalbelly_furnace", "燃煤胃炉", "COALBELLY FURNACE", "精英 · 海滨铁道", COL_AMBER, 1.02),
    ("corsair_galleon",   "铁帆海盗船", "IRONCLAD CORSAIR", "精英 · 海滨铁道", COL_GOLD_HI, 1.00),
]

# Pure in-world Potion Spotlight tooltips (ZERO dev/engineering jargon!)
POTION_SPOTLIGHTS_CLEAN = [
    (
        "things_merchants_rebate.png",
        "商契半价酿",
        "罕见  ·  共享药水",
        COL_CYAN,
        "仅可在非战斗中投向[gold]商人[/gold]。使你于该商店购买的下一件商品立减[blue]50%[/blue]（[gold]5折[/gold]），完成一次购买或离开商店后失效。",
        "1 / 3  ·  共 38 瓶全新药水（含 12 款星海特调）",
    ),
    (
        "things_tetra_core_plasma.png",
        "超荷四象浆",
        "稀有  ·  故障机器人",
        COL_VANILLA_GOLD,
        "依次[gold]生成[/gold][blue]1[/blue]个[gold]闪电[/gold]、[blue]1[/blue]个[gold]冰霜[/gold]、[blue]1[/blue]个[gold]黑暗[/gold]与[blue]1[/blue]个[gold]等离子[/gold]充能球。",
        "2 / 3  ·  共 38 瓶全新药水",
    ),
    (
        "things_prism_phial.png",
        "棱镜复刻液",
        "稀有  ·  共享药水",
        COL_VANILLA_GOLD,
        "选择你[gold]手牌[/gold]中的一张牌，将这张牌的[blue]2[/blue]张复制品加入你的[gold]手牌[/gold]，它们获得[gold]消耗[/gold]和[gold]虚无[/gold]。",
        "3 / 3  ·  25 瓶常规药水  ·  13 瓶事件药水",
    ),
]

# Visually verified exact pixel centers on live_journey_map_full.png (1367x3055)
MAP_PORTALS = {
    "monster": {
        "xy": (445, 2052),
        "title_cn": "普通遭遇",
        "sub_en": "16 NEW ENCOUNTERS",
        "accent": (235, 186, 92),
        "glow": (255, 196, 98),
        "icon_tint": (48, 34, 24),
        "ring_col": (222, 166, 76),
    },
    "elite": {
        "xy": (932, 1393),
        "title_cn": "精英遭遇",
        "sub_en": "6 NEW ELITES",
        "accent": (214, 138, 244),
        "glow": (212, 118, 255),
        "icon_tint": (78, 28, 92),
        "ring_col": (198, 114, 236),
    },
    "rest": {
        "xy": (682, 1212),
        "title_cn": "专属休息处",
        "sub_en": "DUAL REST SITES",
        "accent": (248, 164, 88),
        "glow": (255, 168, 86),
        "icon_tint": (132, 46, 26),
        "ring_col": (244, 146, 76),
    },
    "unknown": {
        "xy": (682, 1719),
        "title_cn": "未知奇遇",
        "sub_en": "43 NEW EVENTS",
        "accent": (244, 208, 108),
        "glow": (255, 222, 118),
        "icon_tint": (96, 68, 20),
        "ring_col": (236, 194, 88),
    },
}


# ---------------------------------------------------------------------------
# Fast Live Asset & Helper Functions
# ---------------------------------------------------------------------------
def crop_alpha_tight(im: Image.Image, thresh: int = 8) -> Image.Image:
    im = im.convert("RGBA")
    a = np.array(im.split()[3])
    ys = np.where(a.max(axis=1) > thresh)[0]
    xs = np.where(a.max(axis=0) > thresh)[0]
    if len(ys) == 0 or len(xs) == 0:
        return im
    return im.crop((int(xs[0]), int(ys[0]), int(xs[-1]) + 1, int(ys[-1]) + 1))


def tint_solid_rgba(im: Image.Image, rgb: tuple[int, int, int]) -> Image.Image:
    arr = np.array(im.convert("RGBA"), dtype=np.uint8)
    out = np.zeros_like(arr)
    out[:, :, 0] = rgb[0]
    out[:, :, 1] = rgb[1]
    out[:, :, 2] = rgb[2]
    # Multiply by luminance for white-painted monochrome icons so dark shading stays crisp
    lum = arr[:, :, :3].mean(axis=2) / 255.0
    out[:, :, 3] = np.clip(arr[:, :, 3].astype(np.float32) * (0.45 + 0.55 * lum), 0, 255).astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def build_compact_nameplate(hover_tex: Image.Image, cn: str, en: str, tag: str,
                            accent: tuple[int, int, int], align_right: bool = False,
                            y_pos: int | None = None, align_bottom_y: int = 1032) -> tuple:
    """Sleek compact lower-third / corner nameplate on genuine vanilla hover_tip.png NinePatch."""
    f_cn = get_font(FONT_STS_ZHS_B, 34)
    f_en = get_font(FONT_STS_KREON_R, 15)
    f_tag = get_font(FONT_STS_ZHS_B, 15)
    tmp = ImageDraw.Draw(Image.new("RGBA", (10, 10)))
    w_cn = tmp.textlength(cn, font=f_cn)
    w_en = tmp.textlength(en.upper(), font=f_en) + len(en) * 1.6
    w_tag = tmp.textlength(tag, font=f_tag) + 12
    bw = int(min(740, max(w_cn, w_en, w_tag) + 78))
    bh = 104
    box = make_vanilla_hover_tip_box(hover_tex, bw, bh, border_scale=0.60, opacity=0.93)
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    bx = (W - box.width - 42) if align_right else 42
    by = y_pos if y_pos is not None else (align_bottom_y - box.height)
    im.alpha_composite(box, (bx, by))
    d = ImageDraw.Draw(im)
    ix = bx + 40
    iy = by + 23
    d.rectangle([bx + 27, iy + 2, bx + 31, by + bh - 2], fill=accent + (246,))
    d.text((ix + 1, iy + 1), tag, font=f_tag, fill=(0, 0, 0, 190))
    d.text((ix, iy), tag, font=f_tag, fill=accent + (252,))
    d.text((ix + 2, iy + 22), cn, font=f_cn, fill=(0, 0, 0, 210))
    d.text((ix, iy + 20), cn, font=f_cn, fill=COL_VANILLA_CREAM + (255,))
    draw_tracked_text(d, ix + 1, iy + 63, en.upper(), f_en, (0, 0, 0, 190), tracking=1.6)
    draw_tracked_text(d, ix, iy + 62, en.upper(), f_en, COL_SILVER + (236,), tracking=1.6)
    return pil_rgba_to_roi(im)


def warp_rgba_onto(dst_rgb: np.ndarray, src_rgba: np.ndarray,
                   cx: float, cy: float, scale: float, angle_deg: float,
                   alpha: float = 1.0, multiply: bool = False) -> None:
    """Fast affine blit of centered RGBA sprite onto dst_rgb with optional multiplicative ink blend."""
    if alpha <= 0.003 or scale <= 0.01:
        return
    sh, sw = src_rgba.shape[:2]
    rad = math.radians(angle_deg)
    ca, sa = math.cos(rad) * scale, math.sin(rad) * scale
    # Compute tight screen-space bounding box of rotated scaled sprite
    hw, hh = sw * 0.5, sh * 0.5
    ex = abs(ca) * hw + abs(sa) * hh + 3.0
    ey = abs(sa) * hw + abs(ca) * hh + 3.0
    dx0 = max(0, int(math.floor(cx - ex)))
    dy0 = max(0, int(math.floor(cy - ey)))
    dx1 = min(dst_rgb.shape[1], int(math.ceil(cx + ex)))
    dy1 = min(dst_rgb.shape[0], int(math.ceil(cy + ey)))
    rw, rh = dx1 - dx0, dy1 - dy0
    if rw <= 0 or rh <= 0:
        return
    M = np.array([
        [ca, -sa, (cx - dx0) - (ca * hw - sa * hh)],
        [sa,  ca, (cy - dy0) - (sa * hw + ca * hh)],
    ], dtype=np.float32)
    warped = cv2.warpAffine(
        src_rgba, M, (rw, rh),
        flags=cv2.INTER_LINEAR,
        borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0),
    )
    a = (warped[:, :, 3:4].astype(np.float32) / 255.0) * np.float32(alpha)
    dst_sub = dst_rgb[dy0:dy1, dx0:dx1].astype(np.float32)
    src_sub = warped[:, :, :3].astype(np.float32)
    if multiply:
        # Authentic rubber-stamp ink absorption into kraft paper grain!
        inked = (dst_sub * (src_sub / 255.0)) * 0.86 + src_sub * 0.14
        out = dst_sub * (1.0 - a) + inked * a
    else:
        out = dst_sub * (1.0 - a) + src_sub * a
    dst_rgb[dy0:dy1, dx0:dx1] = np.clip(out, 0, 255).astype(np.uint8)


def list_exact_43_new_events(repo: Path) -> list[Path]:
    """Return all 43 brand-new live images/events/*.png added since v2.0.13 (2a77a3b9), excluding *_02."""
    old = set(
        Path(ln).name
        for ln in subprocess.check_output(
            ["git", "-C", str(repo), "ls-tree", "--name-only", "2a77a3b9", "images/events/"],
            text=True,
        ).splitlines()
        if ln.endswith(".png")
    )
    live = sorted(p for p in (repo / "images/events").glob("*.png"))
    new_paths = [p for p in live if p.name not in old and not p.name.endswith("_02.png")]
    assert len(new_paths) == 43, f"Expected exact 43 new live events, got {len(new_paths)}"
    # Put visually iconic high-contrast illustrations first & last, spread alphabetically-adjacent ones via stride
    hero_first = [
        "things_starlight_bar_car.png",
        "things_silent_banquet.png",
        "things_three_lying_crows.png",
        "things_gilded_scarab_event.png",
        "things_philosopher_stone_event.png",
        "things_half_starry_night.png",
    ]
    hero_last = [
        "things_train_auction.png",
        "things_rotating_bindery.png",
        "things_dawn_dusk_line.png",
    ]
    by_name = {p.name: p for p in new_paths}
    used = set(hero_first + hero_last)
    mid = [p for p in new_paths if p.name not in used]
    # Deterministic interleave so adjacent cards alternate bright/dark/warm/cool nicely
    mid_spread = [mid[(i * 11) % len(mid)] for i in range(len(mid))]
    ordered = [by_name[n] for n in hero_first] + mid_spread + [by_name[n] for n in hero_last]
    assert len(ordered) == 43 and len({p.name for p in ordered}) == 43
    return ordered


def make_eclipse_starry_backdrop(repo: Path) -> np.ndarray:
    """Rich dark eclipse-halo starry backdrop matching the user's reference title aesthetic (100% live assets)."""
    star = cv2.cvtColor(
        cv2.imread(str(repo / "images/rooms/imagination_beast/van_gogh_starry_panorama.png")),
        cv2.COLOR_BGR2RGB,
    )
    cor = cv2.cvtColor(
        cv2.imread(str(repo / "images/rooms/journey_corridor/journey_corridor_01_interior.png")),
        cv2.COLOR_BGR2RGB,
    )
    s_rs = cv2.GaussianBlur(cv2.resize(star, (W, H), interpolation=cv2.INTER_AREA), (0, 0), 26.0).astype(np.float32)
    c_rs = cv2.GaussianBlur(cv2.resize(cor, (W, H), interpolation=cv2.INTER_AREA), (0, 0), 30.0).astype(np.float32)
    bg = s_rs * 0.24 + c_rs * 0.16 + np.array([10.0, 12.0, 18.0], np.float32)

    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    # Soft warm golden solar corona behind top-center dark eclipse disc (just like reference image!)
    r_ec = np.hypot((xx - W * 0.5) / 1.02, (yy - H * 0.18) / 1.00)
    corona = np.exp(-((r_ec - 235.0) / 145.0) ** 2) * 0.52
    bg += np.array([102.0, 74.0, 38.0], np.float32)[None, None, :] * corona[:, :, None]
    # Dark obsidian eclipse umbra right behind the top logo lockup so ivory-gold text POPS!
    umbra = 1.0 - 0.80 * np.clip(1.0 - (r_ec - 165.0) / 110.0, 0.0, 1.0) ** 1.5
    bg *= umbra[:, :, None]
    # Subtle warm side bokeh pools
    for bx, by, br, col in [
        (360.0, 320.0, 260.0, (52.0, 36.0, 18.0)),
        (1560.0, 340.0, 270.0, (44.0, 32.0, 18.0)),
        (960.0, 560.0, 480.0, (24.0, 20.0, 14.0)),
    ]:
        g = np.exp(-(((xx - bx) ** 2 + (yy - by) ** 2) / (2.0 * br * br)))
        bg += np.array(col, np.float32)[None, None, :] * g[:, :, None]
    return np.clip(bg, 0, 255).astype(np.uint8)


# ---------------------------------------------------------------------------
# Cached Live Video / PNG Sequence Reader
# ---------------------------------------------------------------------------
class LiveMediaBank:
    def __init__(self, repo: Path):
        self.repo = repo
        self._last_png_key: str | None = None
        self._last_png_rgb: np.ndarray | None = None
        self._caps: dict[str, cv2.VideoCapture] = {}
        self._cap_pos: dict[str, int] = {}

    def get_monster_frame(self, slug: str, idx: int, max_frames: int, boost: float = 1.0) -> np.ndarray:
        idx = max(0, min(max_frames - 1, idx))
        p = self.repo / "build/trailer_live/monsters" / slug / f"f_{idx:03d}.png"
        k = f"{p}|{boost:.2f}"
        if self._last_png_key == k and self._last_png_rgb is not None:
            return self._last_png_rgb
        bgr = cv2.imread(str(p), cv2.IMREAD_COLOR)
        if bgr is None:
            raise FileNotFoundError(f"Missing live monster frame: {p}")
        rgb = cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)
        if boost != 1.0:
            rgb = np.clip(rgb.astype(np.float32) * boost, 0, 255).astype(np.uint8)
        self._last_png_key = k
        self._last_png_rgb = rgb
        return rgb

    def get_video_frame(self, rel_mp4: str, frame_idx: int) -> np.ndarray:
        if rel_mp4 not in self._caps:
            p = self.repo / rel_mp4
            cap = cv2.VideoCapture(str(p))
            if not cap.isOpened():
                raise FileNotFoundError(f"Cannot open live MP4: {p}")
            self._caps[rel_mp4] = cap
            self._cap_pos[rel_mp4] = -1
        cap = self._caps[rel_mp4]
        total = int(cap.get(cv2.CAP_PROP_FRAME_COUNT)) or 480
        frame_idx = frame_idx % total
        if frame_idx != self._cap_pos[rel_mp4] + 1:
            cap.set(cv2.CAP_PROP_POS_FRAMES, frame_idx)
        ok, bgr = cap.read()
        if not ok:
            cap.set(cv2.CAP_PROP_POS_FRAMES, 0)
            ok, bgr = cap.read()
            frame_idx = 0
        self._cap_pos[rel_mp4] = frame_idx
        return cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)

    def close(self) -> None:
        for cap in self._caps.values():
            cap.release()
        self._caps.clear()


# ---------------------------------------------------------------------------
# Main Part 1 Trailer Compositor
# ---------------------------------------------------------------------------
class Part1TrailerRenderer:
    def __init__(self, repo: Path, things_mask_path: Path = THINGS_MASK_DEFAULT):
        self.repo = repo
        self.vanilla = VANILLA_ROOT
        self.media = LiveMediaBank(repo)
        self.vig = make_vignette_mask(0.36)
        self.bot_scrim = make_bottom_scrim()

        # Genuine unpacked vanilla STS2 textures
        self.tex_hover = Image.open(self.vanilla / "images/ui/hover_tip.png").convert("RGBA")
        self.tex_banner = Image.open(self.vanilla / "images/ui/reward_screen/reward_banner.png").convert("RGBA")
        self.tex_panel = Image.open(self.vanilla / "images/ui/reward_screen/reward_panel.png").convert("RGBA")
        self.tex_filigree = Image.open(self.vanilla / "images/packed/inspect_relic_screen/relic_inspect_frame.png").convert("RGBA")
        self.tex_sts2_logo = Image.open(self.vanilla / "images/ui/sts2_logo_static.png").convert("RGBA")
        self.tex_rug = Image.open(self.vanilla / "images/rooms/merchant_room/shop_rug.png").convert("RGBA")
        self.tex_things_mask = crop_alpha_tight(Image.open(things_mask_path))

        # Genuine vanilla VFX masks
        lg_arr = np.array(Image.open(self.vanilla / "images/vfx/light.png").convert("RGBA"), np.float32) / 255.0
        self.vfx_light = lg_arr[:, :, :3].mean(axis=2) * lg_arr[:, :, 3]
        sp_arr = np.array(Image.open(self.vanilla / "images/vfx/globby_spark.png").convert("RGBA"), np.float32) / 255.0
        self.vfx_spark = sp_arr[:, :, :3].mean(axis=2) * sp_arr[:, :, 3]
        self.particles = VanillaParticleField(self.vanilla / "images/vfx/globby_spark.png", count=54, seed=307)

        # Beat-locked camera recoil shakes
        self.shakes: list[tuple[float, float, float]] = [(T0, 14.0, 0.36)]
        for i in range(len(NORMAL_SHOTS)):
            self.shakes.append((T_PORTAL_MON_END + (i + 0.5) * BEAT, 7.2, 0.16))
        for i in range(len(ELITE_SHOTS)):
            self.shakes.append((T_PORTAL_ELI_END + (i * 2.0 + 1.0) * BEAT, 13.5, 0.28))
        self.shakes.append((T_PORTAL_EVT_END + EVT_STAMP_HIT, 15.0, 0.34))  # 「43 个新事件」 STAMP SLAM!
        self.shakes.append((T_EVENTS_END + 0.34, 6.2, 0.18))              # Hero potion floor drop!

        print("Building Part 1 live assets, vanilla map portals, 43-event shuffle cards & parcel wrap...", flush=True)
        self._build_backdrops_and_titles()
        self._build_live_map_and_portals()
        self._build_monster_nameplates()
        self._build_rest_overlays()
        self._build_events_shuffle_and_parcel()
        self._build_potion_stage_clean()
        print("All Part 1 assets cached cleanly.", flush=True)

    # ------------------------------------------------------------------
    # 1. Opening Title Lockup (Slay the SPIRE II + Things same gold, NO v2.0.13 line!)
    # ------------------------------------------------------------------
    def _build_logo_lockup(self, sts2_h: int = 116, things_h: int = 104, gap: int = 30, glow_r: int = 10) -> Image.Image:
        sts_raw = crop_alpha_tight(self.tex_sts2_logo)
        th_raw = self.tex_things_mask
        sts_gold = tint_alpha_image(
            sts_raw, sts2_h,
            top_col=(255, 248, 232), bot_col=COL_GOLD_HI,
            glow_col=(240, 196, 98), glow_r=glow_r,
        )
        th_gold = tint_alpha_image(
            th_raw, things_h,
            top_col=(255, 248, 232), bot_col=COL_GOLD_HI,
            glow_col=(240, 196, 98), glow_r=glow_r,
        )
        pad = glow_r * 2 + 6
        raw_sw = sts_gold.width - pad * 2
        raw_tw = th_gold.width - pad * 2
        total_w = raw_sw + gap + raw_tw + pad * 2
        total_h = max(sts_gold.height, th_gold.height) + 12
        lock = Image.new("RGBA", (total_w, total_h), (0, 0, 0, 0))
        lock.alpha_composite(sts_gold, (0, (total_h - sts_gold.height) // 2))
        # Optical baseline match: lower 'Things' by +6px so the 'T' cap-bar aligns harmoniously with 'II'
        y_th = (total_h - th_gold.height) // 2 + max(3, int(round(sts2_h * 0.055)))
        lock.alpha_composite(th_gold, (raw_sw + gap, y_th))
        return lock

    def _build_backdrops_and_titles(self) -> None:
        self.bg_title = make_eclipse_starry_backdrop(self.repo)
        cor_raw = cv2.cvtColor(
            cv2.imread(str(self.repo / "images/rooms/journey_corridor/journey_corridor_01_interior.png")),
            cv2.COLOR_BGR2RGB,
        )
        self.bg_corridor_dark = np.clip(
            cv2.GaussianBlur(cv2.resize(cor_raw, (W, H), interpolation=cv2.INTER_AREA), (0, 0), 18.0).astype(np.float32) * 0.25,
            0, 255,
        ).astype(np.uint8)

        # Rich tactile antique mahogany/walnut bookbinder's tabletop desk for the 43-event shuffle & 3D wrap!
        rng_d = np.random.default_rng(771206)
        cor_soft = cv2.GaussianBlur(cv2.resize(cor_raw, (W, H), interpolation=cv2.INTER_AREA), (0, 0), 38.0).astype(np.float32)
        yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
        # Multi-frequency stretched horizontal woodgrain planks
        g_lo = cv2.resize(rng_d.normal(0.0, 1.0, (140, 26)).astype(np.float32), (W, H), interpolation=cv2.INTER_CUBIC)
        g_hi = cv2.resize(rng_d.normal(0.0, 1.0, (420, 64)).astype(np.float32), (W, H), interpolation=cv2.INTER_LINEAR)
        wave = np.sin(yy * 0.085 + g_lo * 2.2 + np.sin(xx * 0.0022) * 1.4) * 0.5 + 0.5
        wood_val = 0.78 + 0.16 * wave + 0.06 * g_hi
        # Subtle 5 horizontal timber planks with faint oil-varnish tone shifts & dark beveled plank seams
        plank_h = H / 5.0
        plank_idx = np.clip((yy / plank_h).astype(np.int32), 0, 4)
        plank_tone = np.array([0.92, 1.02, 0.96, 1.05, 0.90], np.float32)[plank_idx]
        seam_dist = np.minimum(yy % plank_h, plank_h - (yy % plank_h))
        seam_ao = 1.0 - 0.58 * np.exp(-(seam_dist / 2.2) ** 2)
        seam_hi = 0.08 * np.exp(-((yy % plank_h - 3.2) / 1.8) ** 2)
        wood_base = np.array([48.0, 33.0, 22.0], np.float32)[None, None, :] * (wood_val * plank_tone * seam_ao)[:, :, None]
        wood_base += np.array([72.0, 52.0, 32.0], np.float32)[None, None, :] * seam_hi[:, :, None]
        # Subtle warm upper-left banker's lamp directional pool of light + outer library vignette
        lamp_key = np.exp(-(((xx - W * 0.44) / 700.0) ** 2 + ((yy - H * 0.42) / 470.0) ** 2))
        lamp_fill = np.exp(-(((xx - W * 0.52) / 960.0) ** 2 + ((yy - H * 0.52) / 620.0) ** 2))
        desk = wood_base * (0.42 + 0.92 * lamp_fill[:, :, None]) + cor_soft * 0.06
        desk += np.array([58.0, 41.0, 22.0], np.float32)[None, None, :] * (lamp_key * (0.88 + 0.12 * wave))[:, :, None]
        self.bg_event_desk = np.clip(desk, 0, 255).astype(np.uint8)

        emblem_beast_sm = tint_alpha_image(Image.open(self.repo / "images/map/imagination_beast_boss_icon.png"), 172)
        emblem_sunmoon_sm = tint_alpha_image(Image.open(self.repo / "images/map/sun_and_moon_boss_icon.png"), 172)
        filigree_big = make_filigree_border(self.tex_filigree, 1480, 790, corner_scale=0.88)
        fg_arr = np.array(filigree_big, np.float32)
        fg_arr[:, :, 3] *= 0.72
        filigree_soft = Image.fromarray(fg_arr.astype(np.uint8), "RGBA")

        # OPENING TITLE CARD (exact reference elegance, Slay the SPIRE II + Things gold lockup, NO v2.0.13 line!)
        logo_hero = self._build_logo_lockup(sts2_h=118, things_h=105, gap=30, glow_r=10)
        t_im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        t_im.alpha_composite(filigree_soft, ((W - 1480) // 2, (H - 790) // 2))
        t_im.alpha_composite(logo_hero, ((W - logo_hero.width) // 2, 186))
        d = ImageDraw.Draw(t_im)
        draw_brass_rule(d, W // 2, 354, 360, color=COL_VANILLA_GOLD + (220,), diamond=6)
        t_im.alpha_composite(emblem_sunmoon_sm, (W // 2 - 590, 404))
        t_im.alpha_composite(emblem_beast_sm, (W // 2 + 372, 404))
        t_im = Image.alpha_composite(t_im, make_gold_foil_text_layer(
            (W, H), "尖塔：琐事", get_font(FONT_STS_ZHS_B, 128), W // 2, 480, tracking=16.0, glow_radius=18))
        t_im = Image.alpha_composite(t_im, make_gold_foil_text_layer(
            (W, H), "v3.0.0  ·  征程", get_font(FONT_STS_ZHS_B, 72), W // 2, 642, tracking=12.0, glow_radius=14,
            top_col=(255, 245, 218), mid_col=COL_GOLD_HI, bot_col=COL_VANILLA_GOLD))
        d = ImageDraw.Draw(t_im)
        draw_brass_rule(d, W // 2, 726, 400, color=COL_VANILLA_GOLD + (228,), diamond=7)
        draw_tracked_text(d, W // 2, 756, "THE JOURNEY  —  MAJOR CONTENT UPDATE",
                          get_font(FONT_STS_KREON_B, 27), COL_VANILLA_CREAM + (246,), tracking=6.2, anchor_center=True)
        self.ov_title_slam = pil_rgba_to_roi(t_im)

        # CLEAN PART 1 ENDING / BOSS HANDOFF CARD (57.997 -> 62.000s)
        logo_end = self._build_logo_lockup(sts2_h=96, things_h=86, gap=26, glow_r=8)
        e_im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        e_im.alpha_composite(filigree_soft, ((W - 1480) // 2, (H - 790) // 2))
        e_im.alpha_composite(logo_end, ((W - logo_end.width) // 2, 314))
        d = ImageDraw.Draw(e_im)
        draw_brass_rule(d, W // 2, 470, 340, color=COL_VANILLA_GOLD + (215,), diamond=6)
        e_im = Image.alpha_composite(e_im, make_gold_foil_text_layer(
            (W, H), "未完待续  ·  终局 BOSS 即将揭晓", get_font(FONT_STS_ZHS_B, 52), W // 2, 558,
            tracking=8.0, glow_radius=14, top_col=(255, 246, 222), mid_col=COL_GOLD_HI, bot_col=COL_VANILLA_GOLD))
        d = ImageDraw.Draw(e_im)
        draw_brass_rule(d, W // 2, 636, 260, color=COL_VANILLA_GOLD + (180,), diamond=5)
        draw_tracked_text(d, W // 2, 668, "TO BE CONTINUED  —  TERMINAL BOSSES NEXT",
                          get_font(FONT_STS_KREON_B, 22), COL_SILVER + (235,), tracking=5.5, anchor_center=True)
        self.ov_end_handoff = pil_rgba_to_roi(e_im)

    # ------------------------------------------------------------------
    # 2. Fresh Live Map (1367x3055) + Right Vanilla Panel + Genuine Map Node Portals
    # ------------------------------------------------------------------
    def _build_live_map_and_portals(self) -> None:
        mp = self.repo / "build/trailer_live/map/live_journey_map_full.png"
        self.map_full = cv2.cvtColor(cv2.imread(str(mp)), cv2.COLOR_BGR2RGB)
        self.map_h, self.map_w = self.map_full.shape[:2]  # 3055 x 1367

        # Right-side dark vanilla reward_panel + arched reward_banner (100% pure in-world copy!)
        mc = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        px, py, pw, ph = 1106, 152, 742, 796
        rp = self.tex_panel.resize((pw, ph), Image.Resampling.LANCZOS)
        rp_arr = np.array(rp, np.float32)
        rp_arr[:, :, :3] *= 0.56
        rp_arr[:, :, 3] *= 0.94
        mc.alpha_composite(Image.fromarray(np.clip(rp_arr, 0, 255).astype(np.uint8), "RGBA"), (px, py))
        mc.alpha_composite(make_filigree_border(self.tex_filigree, pw - 22, ph - 22, corner_scale=0.58), (px + 11, py + 11))
        mbn = self.tex_banner.resize((520, 96), Image.Resampling.LANCZOS)
        mc.alpha_composite(mbn, (px + (pw - 520) // 2, py - 34))
        d = ImageDraw.Draw(mc)
        draw_tracked_text(d, px + pw // 2, py - 19, "ACT III · 全新第三章",
                          get_font(FONT_STS_ZHS_B, 27), (36, 26, 18, 250), tracking=2.5, anchor_center=True)
        rx = px + 56
        draw_tracked_text(d, px + pw // 2, py + 86, "征  程",
                          get_font(FONT_STS_ZHS_B, 86), COL_VANILLA_GOLD + (255,), tracking=10.0, anchor_center=True)
        draw_tracked_text(d, px + pw // 2, py + 194, "THE JOURNEY",
                          get_font(FONT_STS_KREON_B, 25), COL_VANILLA_CREAM + (235,), tracking=7.5, anchor_center=True)
        draw_brass_rule(d, px + pw // 2, py + 240, 260, color=COL_VANILLA_GOLD + (190,), diamond=5)
        bullets = [
            ("双线九列星盘地图", "拱窗走廊 × 三支线海滨铁道交织并行"),
            ("同层横向铁道跃迁", "随时换乘跨线，直探海滨特快奇遇"),
            ("并列双终局 Boss", "进阶 10 解锁双终局跨线连续决战"),
            ("可破坏场景陈设", "走廊名画 · 铁道器物 · 武装炮塔车厢"),
            ("双专属休息处", "海滨候车站 × 断廊悬空云海台"),
        ]
        by = py + 276
        f_bt = get_font(FONT_STS_ZHS_B, 26)
        f_bd = get_font(FONT_STS_ZHS_M, 20)
        for bt, bd in bullets:
            d.polygon([(rx + 8, by + 13), (rx + 15, by + 20), (rx + 8, by + 27), (rx + 1, by + 20)],
                      fill=COL_VANILLA_GOLD + (255,))
            d.text((rx + 28, by + 2), bt, font=f_bt, fill=COL_GOLD_HI + (255,))
            d.text((rx + 28, by + 37), bd, font=f_bd, fill=COL_SILVER + (238,))
            by += 90
        self.ov_map_card = pil_rgba_to_roi(mc)

        # Pre-rendered high-res genuine vanilla map node medallions from STS2-V111/images/atlases/!
        u0 = Image.open(self.vanilla / "images/atlases/ui_atlas_0.png").convert("RGBA")
        u1 = Image.open(self.vanilla / "images/atlases/ui_atlas_1.png").convert("RGBA")
        c0 = Image.open(self.vanilla / "images/atlases/compressed_0.png").convert("RGBA")
        node_bg = u0.crop((1573, 1775, 1573 + 256, 1775 + 256))
        self.map_circle_ring = np.array(
            tint_solid_rgba(c0.crop((1838, 147, 1838 + 92, 147 + 80)).resize((280, 244), Image.Resampling.LANCZOS),
                            (34, 24, 16)),
            dtype=np.uint8,
        )

        raw_icons = {
            "monster": (u0.crop((1831, 1979, 1831 + 66, 1979 + 68)), c0.crop((1827, 1858, 1827 + 72, 1858 + 74))),
            "elite":   (u0.crop((322, 1948, 322 + 89, 1948 + 70)),   c0.crop((1819, 1699, 1819 + 95, 1699 + 77))),
            "rest":    (u0.crop((1920, 791, 1920 + 61, 791 + 90)),   c0.crop((1704, 1761, 1704 + 73, 1761 + 95))),
            "unknown": (u1.crop((1182, 777, 1182 + 73, 777 + 72)),   c0.crop((1779, 1778, 1779 + 80, 1778 + 78))),
        }

        self.portal_medallions: dict[str, np.ndarray] = {}
        self.portal_labels: dict[str, tuple] = {}
        msz = 420
        for key, cfg in MAP_PORTALS.items():
            ic_raw, out_raw = raw_icons[key]
            med = Image.new("RGBA", (msz, msz), (0, 0, 0, 0))
            cx = cy = msz // 2
            # Soft ambient drop shadow behind medallion
            sh = Image.new("L", (msz, msz), 0)
            ImageDraw.Draw(sh).ellipse([cx - 148, cy - 140, cx + 148, cy + 156], fill=215)
            sh = sh.filter(ImageFilter.GaussianBlur(18))
            sh_rgba = Image.new("RGBA", (msz, msz), (6, 4, 2, 0))
            sh_rgba.putalpha(sh)
            med = Image.alpha_composite(med, sh_rgba)

            # Clean bright warm vellum backing disc + vanilla map_node_background grain overlay
            md_bg = ImageDraw.Draw(med)
            md_bg.ellipse([cx - 144, cy - 144, cx + 144, cy + 144], fill=(228, 212, 178, 250))
            nb = node_bg.resize((296, 296), Image.Resampling.LANCZOS)
            nb_arr = np.array(nb, np.float32)
            nb_arr[:, :, 0] = np.clip(nb_arr[:, :, 0] * 0.98, 0, 255)
            nb_arr[:, :, 1] = np.clip(nb_arr[:, :, 1] * 0.92, 0, 255)
            nb_arr[:, :, 2] = np.clip(nb_arr[:, :, 2] * 0.78, 0, 255)
            nb_arr[:, :, 3] *= 0.48
            med.alpha_composite(Image.fromarray(nb_arr.astype(np.uint8), "RGBA"), (cx - 148, cy - 148))
            md = ImageDraw.Draw(med)
            md.ellipse([cx - 144, cy - 144, cx + 144, cy + 144], outline=cfg["ring_col"] + (246,), width=5)
            md.ellipse([cx - 134, cy - 134, cx + 134, cy + 134], outline=(255, 244, 212, 185), width=2)

            # Subtle hand-drawn brush travel circle embracing the outer medallion rim (behind icon!)
            br_ring = tint_solid_rgba(
                c0.crop((1838, 147, 1838 + 92, 147 + 80)).resize((378, 330), Image.Resampling.LANCZOS),
                cfg["accent"],
            )
            br_arr = np.array(br_ring, np.float32)
            br_arr[:, :, 3] *= 0.82
            med.alpha_composite(Image.fromarray(br_arr.astype(np.uint8), "RGBA"), (cx - 189, cy - 165))

            # Crisp upscaled vanilla outline (warm ivory-gold halo) + bold vanilla icon on top (zero horn overlap!)
            target_max = 196
            sc = target_max / max(ic_raw.width, ic_raw.height)
            ow, oh = int(round(out_raw.width * sc)), int(round(out_raw.height * sc))
            iw, ih = int(round(ic_raw.width * sc)), int(round(ic_raw.height * sc))
            out_sp = tint_solid_rgba(out_raw.resize((ow, oh), Image.Resampling.LANCZOS), (255, 246, 218))
            ic_sp = tint_solid_rgba(ic_raw.resize((iw, ih), Image.Resampling.LANCZOS), cfg["icon_tint"])
            med.alpha_composite(out_sp, (cx - ow // 2, cy - oh // 2))
            med.alpha_composite(ic_sp, (cx - iw // 2, cy - ih // 2))
            self.portal_medallions[key] = np.array(med, dtype=np.uint8)

            # Compact centered vanilla hover_tip pill label below the lifted icon
            bw, bh = 420, 96
            box = make_vanilla_hover_tip_box(self.tex_hover, bw, bh, border_scale=0.62, opacity=0.94)
            bd = ImageDraw.Draw(box)
            draw_tracked_text(bd, box.width // 2 + 2, 28 + 2, cfg["title_cn"],
                              get_font(FONT_STS_ZHS_B, 34), (0, 0, 0, 210), tracking=5.0, anchor_center=True)
            draw_tracked_text(bd, box.width // 2, 28, cfg["title_cn"],
                              get_font(FONT_STS_ZHS_B, 34), cfg["accent"] + (255,), tracking=5.0, anchor_center=True)
            draw_tracked_text(bd, box.width // 2, 72, cfg["sub_en"],
                              get_font(FONT_STS_KREON_B, 16), COL_VANILLA_CREAM + (235,), tracking=3.2, anchor_center=True)
            rx, ry, rgb, af = pil_rgba_to_roi(box)
            self.portal_labels[key] = (rx + (W - box.width) // 2, ry + 678, rgb, af)

    # ------------------------------------------------------------------
    # 3. Monster Nameplates & Dual Rest Site Corner Labels
    # ------------------------------------------------------------------
    def _build_monster_nameplates(self) -> None:
        self.normal_plates = [
            build_compact_nameplate(self.tex_hover, cn, en, tag, acc, align_right=False, align_bottom_y=1036)
            for _, cn, en, tag, acc, _ in NORMAL_SHOTS
        ]
        self.elite_plates = [
            build_compact_nameplate(self.tex_hover, cn, en, tag, acc, align_right=False, align_bottom_y=1036)
            for _, cn, en, tag, acc, _ in ELITE_SHOTS
        ]

    def _build_rest_overlays(self) -> None:
        self.rest_top_tag = build_compact_nameplate(
            self.tex_hover, "断廊悬空云海台", "CORRIDOR REST SITE", "休息处 · 拱窗走廊",
            (248, 184, 126), align_right=False, y_pos=24,
        )
        self.rest_bot_tag = build_compact_nameplate(
            self.tex_hover, "海滨候车站", "RAILWAY REST SITE", "休息处 · 海滨铁道",
            COL_CYAN, align_right=False, y_pos=558,
        )

    # ------------------------------------------------------------------
    # 4. All 43 Brand-New Live Events Shuffle Stack + Paper Parcel Wrap + Ink Stamp
    # ------------------------------------------------------------------
    def _build_events_shuffle_and_parcel(self) -> None:
        paths = list_exact_43_new_events(self.repo)
        self.evt_land_times = event_card_land_times(len(paths))
        rng = np.random.default_rng(20261206)

        art_w, art_h = 740, 462
        pad_b = 22
        sh_pad = 22
        cw, ch = art_w + pad_b * 2, art_h + pad_b * 2
        self.evt_cards_rgba: list[np.ndarray] = []
        self.evt_meta: list[dict] = []

        # Reusable vintage warm ivory postcard backing + drop shadow
        base_card = Image.new("RGBA", (cw + sh_pad * 2, ch + sh_pad * 2), (0, 0, 0, 0))
        sh_m = Image.new("L", base_card.size, 0)
        ImageDraw.Draw(sh_m).rounded_rectangle(
            [sh_pad + 4, sh_pad + 10, sh_pad + cw + 4, sh_pad + ch + 10], radius=8, fill=195,
        )
        sh_m = sh_m.filter(ImageFilter.GaussianBlur(10))
        sh_im = Image.new("RGBA", base_card.size, (8, 5, 3, 0))
        sh_im.putalpha(sh_m)
        base_card = Image.alpha_composite(base_card, sh_im)
        bd = ImageDraw.Draw(base_card)
        bd.rounded_rectangle(
            [sh_pad, sh_pad, sh_pad + cw, sh_pad + ch],
            radius=6, fill=(238, 226, 198, 255), outline=(146, 122, 86, 255), width=2,
        )
        bd.rectangle(
            [sh_pad + pad_b - 4, sh_pad + pad_b - 4, sh_pad + pad_b + art_w + 3, sh_pad + pad_b + art_h + 3],
            outline=(118, 94, 62, 210), width=2,
        )
        base_arr = np.array(base_card, dtype=np.uint8)

        for i, p in enumerate(paths):
            bgr = cv2.imread(str(p), cv2.IMREAD_COLOR)
            if bgr is None:
                raise FileNotFoundError(f"Failed reading event image {p}")
            rgb = cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)
            sh_i, sw_i = rgb.shape[:2]
            # Live STS2 3440x1616 event art places the lit painted diorama around x = 28%..34%!
            # Crop tightly centered around x = 0.305 with matching 740:462 aspect (zero wide black void!).
            crop_h = int(round(sh_i * 0.78))
            crop_w = int(round(crop_h * (art_w / art_h)))
            if crop_w > sw_i:
                crop_w = sw_i
                crop_h = int(round(crop_w * (art_h / art_w)))
            cx_d = int(round(sw_i * 0.305))
            x0 = max(0, min(sw_i - crop_w, cx_d - crop_w // 2))
            y0 = max(0, (sh_i - crop_h) // 2)
            crop = cv2.resize(rgb[y0 : y0 + crop_h, x0 : x0 + crop_w], (art_w, art_h), interpolation=cv2.INTER_AREA)

            card = base_arr.copy()
            card[sh_pad + pad_b : sh_pad + pad_b + art_h, sh_pad + pad_b : sh_pad + pad_b + art_w, :3] = crop
            card[sh_pad + pad_b : sh_pad + pad_b + art_h, sh_pad + pad_b : sh_pad + pad_b + art_w, 3] = 255
            self.evt_cards_rgba.append(card)

            side = -1 if (i % 2 == 0) else 1  # Strictly alternating Left -> Right -> Left -> Right!
            gap = (self.evt_land_times[i] - self.evt_land_times[i - 1]) if i > 0 else 0.24
            slide_dur = max(0.11, min(0.26, gap * 1.35))
            # Final card lands nearly square so the paper parcel closes cleanly over it
            end_factor = 0.22 if i == len(paths) - 1 else (0.55 if i >= len(paths) - 4 else 1.0)
            self.evt_meta.append({
                "side": side,
                "t_land": self.evt_land_times[i],
                "slide_dur": slide_dur,
                "tx": W * 0.5 + (side * rng.uniform(4.0, 22.0)) * end_factor,
                "ty": H * 0.505 - i * 0.62 + rng.uniform(-11.0, 11.0) * end_factor,
                "rot": (side * rng.uniform(1.4, 5.8) + rng.uniform(-1.5, 1.5)) * end_factor,
                "start_y": H * 0.505 + rng.uniform(-145.0, 75.0),
            })

        # Incremental settled-stack buffer (exact pixel quality + super fast sequential rendering!)
        self._evt_settled_count = -1
        self._evt_stack_buf: np.ndarray | None = None

        # =====================================================================
        # LUXURY 3D ARCHIVAL PAPER PARCEL ASSETS (two-sided, curved 6-strip 3D!)
        # =====================================================================
        self.parcel_w, self.parcel_h = 940, 622
        self.parcel_cx, self.parcel_cy = W * 0.5, H * 0.5
        pw, ph = self.parcel_w, self.parcel_h

        kraft_src = cv2.cvtColor(
            cv2.imread(str(self.repo / "images/packed/map/map_bgs/things_journey/map_middle_things_journey.png")),
            cv2.COLOR_BGR2RGB,
        )
        kr_raw = cv2.resize(kraft_src, (pw + 220, ph + 220), interpolation=cv2.INTER_AREA).astype(np.float32)
        kr_crop = kr_raw[110 : 110 + ph, 110 : 110 + pw]

        # Low-frequency organic mottling + subtle crinkled-paper relief normal map (key light top-left!)
        mottle = cv2.resize(rng.uniform(-1.0, 1.0, (16, 24)).astype(np.float32), (pw, ph), interpolation=cv2.INTER_CUBIC)
        crinkle_h = (
            cv2.resize(rng.normal(0.0, 1.0, (22, 32)).astype(np.float32), (pw, ph), interpolation=cv2.INTER_CUBIC) * 0.65
            + cv2.resize(rng.normal(0.0, 1.0, (56, 84)).astype(np.float32), (pw, ph), interpolation=cv2.INTER_CUBIC) * 0.35
        )
        gx = cv2.Sobel(crinkle_h, cv2.CV_32F, 1, 0, ksize=3)
        gy = cv2.Sobel(crinkle_h, cv2.CV_32F, 0, 1, ksize=3)
        relief = np.clip(1.0 + (-gx * 0.36 - gy * 0.44) * 0.088, 0.91, 1.09)

        # Fine cellulose paper tooth + tiny diagonal kraft fiber flecks
        tooth_grain = rng.normal(0.0, 3.6, (ph, pw, 1)).astype(np.float32)
        fib_canvas = np.zeros((ph, pw), dtype=np.float32)
        for _ in range(950):
            fx = int(rng.integers(0, pw))
            fy = int(rng.integers(0, ph))
            flen = float(rng.uniform(4.0, 16.0))
            fang = float(rng.uniform(0.0, math.tau))
            fx2 = int(round(fx + math.cos(fang) * flen))
            fy2 = int(round(fy + math.sin(fang) * flen))
            val = float(rng.choice([-1.0, 1.0]) * rng.uniform(4.5, 11.5))
            cv2.line(fib_canvas, (fx, fy), (fx2, fy2), val, 1, cv2.LINE_AA)

        # Warm antique honey-kraft exterior blended with genuine Act 3 astrolabe parchment linework
        outer_f = kr_crop * 0.46 + np.array([204.0, 168.0, 118.0], np.float32)[None, None, :] * 0.54
        outer_f += mottle[:, :, None] * np.array([9.0, 7.0, 4.5], np.float32)[None, None, :]
        outer_f = (outer_f + tooth_grain + fib_canvas[:, :, None]) * relief[:, :, None]
        # Subtle warm burnt-umber edge burnishing on the closed parcel silhouette
        yy_k = np.linspace(-1.0, 1.0, ph, dtype=np.float32)[:, None]
        xx_k = np.linspace(-1.0, 1.0, pw, dtype=np.float32)[None, :]
        burnish = 1.0 - 0.17 * np.clip((xx_k ** 2 * 0.65 + yy_k ** 2 * 0.65) ** 1.25, 0.0, 1.0)
        outer_rgb = np.clip(outer_f * burnish[:, :, None], 0, 255).astype(np.uint8)

        # Emboss delicate vintage gold-bronze double hairline frame & vanilla filigree corners into outer folio!
        outer_pil = Image.fromarray(outer_rgb, "RGB").convert("RGBA")
        fil_foil = make_filigree_border(self.tex_filigree, pw - 34, ph - 34, corner_scale=0.52)
        ff_arr = np.array(fil_foil, np.float32)
        ff_arr[:, :, 0] = 114.0
        ff_arr[:, :, 1] = 84.0
        ff_arr[:, :, 2] = 48.0
        ff_arr[:, :, 3] *= 0.34
        outer_pil.alpha_composite(Image.fromarray(ff_arr.astype(np.uint8), "RGBA"), (17, 17))
        self.kraft_outer_master = np.array(outer_pil.convert("RGB"), dtype=np.uint8)

        # Glued cream-paper antique manifest label (baked straight onto Flap 4 so it folds LIVE in 3D!)
        tag_im = Image.new("RGBA", (184, 58), (0, 0, 0, 0))
        td_sh = Image.new("L", (184, 58), 0)
        ImageDraw.Draw(td_sh).rectangle([5, 6, 179, 54], fill=92)
        td_sh = td_sh.filter(ImageFilter.GaussianBlur(2.5))
        t_sh_rgba = Image.new("RGBA", (184, 58), (48, 32, 16, 0))
        t_sh_rgba.putalpha(td_sh)
        tag_im = Image.alpha_composite(tag_im, t_sh_rgba)
        td = ImageDraw.Draw(tag_im)
        td.rectangle([2, 2, 176, 50], fill=(238, 226, 196, 245), outline=(124, 94, 58, 245), width=2)
        td.rectangle([7, 7, 171, 45], outline=(162, 130, 88, 170), width=1)
        # Tiny corner eyelet dots
        for ex_t, ey_t in [(13, 13), (165, 13), (13, 39), (165, 39)]:
            td.ellipse([ex_t - 1, ey_t - 1, ex_t + 1, ey_t + 1], fill=(134, 102, 66, 210))
        draw_tracked_text(td, 89, 12, "PARCEL NO. 043", get_font(FONT_STS_KREON_B, 14),
                          (70, 50, 30, 242), tracking=1.3, anchor_center=True)
        draw_tracked_text(td, 89, 30, "THE JOURNEY", get_font(FONT_STS_KREON_R, 10),
                          (110, 82, 52, 224), tracking=2.2, anchor_center=True)
        outer_with_label = outer_pil.copy()
        outer_with_label.alpha_composite(tag_im, (pw - 294, 28))
        self.kraft_outer_flap4 = np.array(outer_with_label.convert("RGB"), dtype=np.uint8)

        # Darker, rougher raw-cotton / recycled kraft interior liner (visible when flaps lie open or flip!)
        inner_f = np.full((ph, pw, 3), (136.0, 109.0, 77.0), dtype=np.float32)
        inner_f += mottle[:, :, None] * np.array([7.5, 6.0, 4.0], np.float32)[None, None, :]
        # Subtle woven cross-hatch linen tooth on inner liner
        weave = (np.sin(np.arange(ph)[:, None] * 1.15) + np.sin(np.arange(pw)[None, :] * 1.15)) * 2.2
        inner_f += tooth_grain * 1.25 - fib_canvas[:, :, None] * 0.9 + weave[:, :, None]
        self.kraft_inner_master = np.clip(inner_f * relief[:, :, None], 0, 255).astype(np.uint8)

        # Open flat base folio tray sitting softly beneath the 43 stacked event cards on the mahogany desk
        xL = int(round(self.parcel_cx - pw * 0.5))
        yT = int(round(self.parcel_cy - ph * 0.5))
        xR, yB = xL + pw, yT + ph
        desk_with_tray = self.bg_event_desk.copy()
        # Soft deep drop shadow under the folio base on the wood desk
        tray_sh = np.zeros((H, W), dtype=np.uint8)
        cv2.rectangle(tray_sh, (xL + 8, yT + 12), (xR + 14, yB + 18), 255, -1)
        tray_sh_f = (cv2.GaussianBlur(tray_sh, (0, 0), 16.0).astype(np.float32) / 255.0) * 0.62
        desk_with_tray = np.clip(desk_with_tray.astype(np.float32) * (1.0 - tray_sh_f[:, :, None]), 0, 255).astype(np.uint8)
        # Subtle open-interior paper base cavity (muted warm raw cotton with recessed double scored border)
        tray_patch = (self.kraft_inner_master.astype(np.float32) * 0.72).astype(np.uint8)
        desk_with_tray[yT:yB, xL:xR] = tray_patch
        cv2.rectangle(desk_with_tray, (xL, yT), (xR, yB), (82, 62, 40), 3, cv2.LINE_AA)
        cv2.rectangle(desk_with_tray, (xL + 12, yT + 12), (xR - 12, yB - 12), (104, 82, 56), 1, cv2.LINE_AA)
        self.bg_event_desk_tray = desk_with_tray

        # Build the 4 mitered archival envelope flaps (local UV: v=0 at hinge edge, v=h at swinging tip!)
        def make_flap_spec(name: str, hinge_mid: tuple[float, float],
                           t_axis: tuple[float, float], in_axis: tuple[float, float],
                           fw: int, fh: int, poly_uv: list[tuple[float, float]],
                           t_start: float, dur: float, z_rest: float,
                           use_label_master: bool = False, stitch_inset: bool = False) -> dict:
            hx, hy = hinge_mid
            tx, ty = t_axis
            ix, iy = in_axis
            # Vectorized exact world->master UV map: guaranteed zero mirroring when folded closed (theta=pi)!
            vv, uu = np.mgrid[0:fh, 0:fw].astype(np.float32)
            uc = uu - fw * 0.5
            wx = hx + uc * tx + vv * ix
            wy = hy + uc * ty + vv * iy
            mx = np.clip(np.round(wx - xL).astype(np.int32), 0, pw - 1)
            my = np.clip(np.round(wy - yT).astype(np.int32), 0, ph - 1)

            master = self.kraft_outer_flap4 if use_label_master else self.kraft_outer_master
            out_rgb = master[my, mx].astype(np.float32)
            in_rgb = self.kraft_inner_master[my, mx].astype(np.float32)

            # Anti-aliased tapered flap polygon mask
            mask = np.zeros((fh, fw), dtype=np.uint8)
            pts_uv = np.round(np.array(poly_uv, np.float32)).astype(np.int32)
            cv2.fillPoly(mask, [pts_uv], 255, lineType=cv2.LINE_AA)

            # Signed-ish inward distance for realistic deckle edge thickness highlight + warm edge burnish!
            dist = cv2.distanceTransform((mask > 128).astype(np.uint8), cv2.DIST_L2, 5)
            # Soft warm sepia burnish near cut perimeter + crisp bright 2px sunlit paper-fiber edge lip!
            edge_ao = 1.0 - 0.14 * np.exp(-dist / 12.0)
            lip_hi = np.exp(-((dist - 1.6) / 1.35) ** 2) * 28.0
            # Subtle scored crease darkening right near hinge (v ~ 0..14px)
            hinge_ao = 1.0 - 0.18 * np.exp(-vv / 9.0)
            out_rgb = np.clip(out_rgb * (edge_ao * hinge_ao)[:, :, None] + lip_hi[:, :, None], 0, 255)
            in_rgb = np.clip(in_rgb * (edge_ao * (1.0 - 0.22 * np.exp(-vv / 10.0)))[:, :, None] + (lip_hi * 0.45)[:, :, None], 0, 255)

            # Optional delicate antique bookbinder dashed seam line inset along the final closure flap
            if stitch_inset:
                o_u8 = out_rgb.astype(np.uint8)
                for k_e in range(1, len(pts_uv) - 1):
                    p0 = pts_uv[k_e].astype(np.float32)
                    p1 = pts_uv[k_e + 1].astype(np.float32)
                    # Shift slightly toward hinge (-v)
                    off = np.array([0.0, -14.0], np.float32)
                    seg_d = float(np.linalg.norm(p1 - p0))
                    steps = max(4, int(seg_d // 16))
                    for si in range(steps):
                        a0 = (si + 0.15) / steps
                        a1 = (si + 0.68) / steps
                        q0 = tuple(np.round(p0 + (p1 - p0) * a0 + off).astype(int))
                        q1 = tuple(np.round(p0 + (p1 - p0) * a1 + off).astype(int))
                        cv2.line(o_u8, q0, q1, (108, 78, 46), 1, cv2.LINE_AA)
                out_rgb = o_u8.astype(np.float32)

            # Crisp thin warm-umber ink border tracing the cut paper edge (zero thick cheap vector outline!)
            o_final = out_rgb.astype(np.uint8)
            i_final = in_rgb.astype(np.uint8)
            cv2.polylines(o_final, [pts_uv], True, (96, 70, 44), 1, cv2.LINE_AA)
            cv2.polylines(i_final, [pts_uv], True, (76, 56, 36), 1, cv2.LINE_AA)

            # Edge tip profile row-by-row for shadow silhouette projection
            return {
                "name": name,
                "hinge_mid": np.array(hinge_mid, np.float32),
                "t_axis": np.array(t_axis, np.float32),
                "in_axis": np.array(in_axis, np.float32),
                "fw": fw,
                "fh": fh,
                "poly_uv": np.array(poly_uv, np.float32),
                "outer_rgba": np.dstack([o_final, mask]),
                "inner_rgba": np.dstack([i_final, mask]),
                "t_start": t_start,
                "dur": dur,
                "z_rest": z_rest,
            }

        cx_p, cy_p = self.parcel_cx, self.parcel_cy
        self.parcel_flaps = [
            # 1) Bottom mitered gusset flap (folds UP)
            make_flap_spec(
                "bottom", (cx_p, yB), (1.0, 0.0), (0.0, -1.0), pw, 358,
                [(0, 0), (pw, 0), (pw - 76, 350), (76, 350)],
                t_start=0.00, dur=0.38, z_rest=2.0,
            ),
            # 2) Top mitered gusset flap (folds DOWN)
            make_flap_spec(
                "top", (cx_p, yT), (1.0, 0.0), (0.0, 1.0), pw, 352,
                [(0, 0), (pw, 0), (pw - 74, 344), (74, 344)],
                t_start=0.24, dur=0.38, z_rest=5.0,
            ),
            # 3) Left tapered envelope wing (folds RIGHT)
            make_flap_spec(
                "left", (xL, cy_p), (0.0, 1.0), (1.0, 0.0), ph, 516,
                [(0, 0), (ph, 0), (ph - 52, 508), (52, 508)],
                t_start=0.48, dur=0.39, z_rest=8.0,
            ),
            # 4) Right hero locking mailer flap (folds LEFT — carries 3D-glued PARCEL NO. 043 label!)
            make_flap_spec(
                "right", (xR, cy_p), (0.0, 1.0), (-1.0, 0.0), ph, 548,
                [(0, 0), (ph, 0), (ph - 44, 512), (ph - 108, 540), (108, 540), (44, 512)],
                t_start=0.72, dur=0.42, z_rest=11.0,
                use_label_master=True, stitch_inset=True,
            ),
        ]
        # Track vertical seam x of closed Right flap for subtle physical ink micro-break!
        self.parcel_seam_x = xR - 540

        # Pre-baked 4x supersampled procedurally BRAIDED twisted natural-hemp twine cord (vertical & knot!)
        tw_w, tw_h = 26, ph + 20  # includes soft drop shadow & wispy stray fibers
        hi_w, hi_h = tw_w * 2, tw_h * 2
        ty_g, tx_g = np.mgrid[0:hi_h, 0:hi_w].astype(np.float32)
        cord_cx = hi_w * 0.42
        half_r = 7.4
        dx_c = (tx_g - cord_cx) / half_r
        # Subtle helical silhouette undulation (like real 2-ply twisted hemp!)
        wobble = np.sin(ty_g * 0.24) * 0.14
        r_norm = dx_c + wobble
        in_cord = np.clip((1.0 - np.abs(r_norm)) * 4.5, 0.0, 1.0)
        cyl_z = np.sqrt(np.clip(1.0 - np.clip(r_norm, -1.0, 1.0) ** 2, 0.0, 1.0))
        # Diagonal braided 2-ply twist grooves + fine longitudinal yarn striations
        twist = np.sin(ty_g * 0.44 + r_norm * 3.1) * 0.5 + 0.5
        twist_groove = 0.56 + 0.44 * (twist ** 0.72)
        yarn = 0.90 + 0.10 * np.sin(ty_g * 1.65 + r_norm * 8.5)
        light_c = (0.44 + 0.68 * np.clip(cyl_z * 0.85 - r_norm * 0.42, 0.0, 1.0)) * twist_groove * yarn
        cord_rgb = np.zeros((hi_h, hi_w, 3), dtype=np.float32)
        cord_rgb[:, :, 0] = np.clip(192.0 * light_c, 0, 255)
        cord_rgb[:, :, 1] = np.clip(154.0 * light_c, 0, 255)
        cord_rgb[:, :, 2] = np.clip(102.0 * light_c, 0, 255)
        cord_rgba_hi = np.dstack([cord_rgb, in_cord * 252.0]).astype(np.uint8)
        # Soft directional cast shadow to bottom-right of braided twine
        sh_hi = np.zeros((hi_h, hi_w), dtype=np.float32)
        sh_hi[:, 9:] = in_cord[:, :-9] * 0.52
        sh_hi = cv2.GaussianBlur(sh_hi, (0, 0), 4.2)
        tw_comp = np.zeros((hi_h, hi_w, 4), dtype=np.float32)
        tw_comp[:, :, :3] = np.array([42.0, 28.0, 16.0], np.float32)
        tw_comp[:, :, 3] = sh_hi * 255.0
        fa = (cord_rgba_hi[:, :, 3:4].astype(np.float32) / 255.0)
        out_a = fa + (tw_comp[:, :, 3:4] / 255.0) * (1.0 - fa)
        safe_a = np.maximum(out_a, 1e-5)
        tw_comp[:, :, :3] = (cord_rgba_hi[:, :, :3].astype(np.float32) * fa + tw_comp[:, :, :3] * (tw_comp[:, :, 3:4] / 255.0) * (1.0 - fa)) / safe_a
        tw_comp[:, :, 3:4] = out_a * 255.0
        self.twine_v_rgba = cv2.resize(np.clip(tw_comp, 0, 255).astype(np.uint8), (tw_w, tw_h), interpolation=cv2.INTER_AREA)

        # Pre-baked glossy hand-poured crimson-burgundy archival WAX SEAL medallion (with Spire diamond!)
        ws = 132
        wy_g, wx_g = np.mgrid[0:ws, 0:ws].astype(np.float32) - ws * 0.5
        ang_w = np.arctan2(wy_g, wx_g)
        rad_w = np.hypot(wx_g, wy_g)
        # Organic uneven hand-poured molten wax perimeter
        outer_r = (42.0 + 3.4 * np.sin(ang_w * 3.0 + 0.6) + 2.2 * np.cos(ang_w * 5.0 - 0.4)
                   + 1.5 * np.sin(ang_w * 7.0 + 1.2) + 0.9 * np.cos(ang_w * 11.0))
        wax_mask = np.clip((outer_r - rad_w) * 1.45, 0.0, 1.0)
        # Raised rolled wax lip around r = 31..40, flat recessed coin well inside r < 29, embossed center diamond!
        rim_bump = np.exp(-((rad_w - 34.5) / 5.4) ** 2) * 1.15
        edge_drop = np.clip((outer_r - rad_w) / 7.5, 0.0, 1.0) ** 0.55
        well = np.where(rad_w < 30.0, 0.52, 0.52 + 0.08)
        diamond_d = np.abs(wx_g) / 13.5 + np.abs(wy_g) / 19.0
        diamond_bump = np.clip((1.0 - diamond_d) * 2.8, 0.0, 1.0) * 0.42
        diamond_hole = np.clip((0.46 - diamond_d) * 3.2, 0.0, 1.0) * 0.24
        ring_emb = np.exp(-((rad_w - 24.5) / 1.45) ** 2) * 0.24
        wax_h = (well + rim_bump + diamond_bump - diamond_hole + ring_emb) * edge_drop
        wgx = cv2.Sobel(wax_h.astype(np.float32), cv2.CV_32F, 1, 0, ksize=3) * 1.6
        wgy = cv2.Sobel(wax_h.astype(np.float32), cv2.CV_32F, 0, 1, ksize=3) * 1.6
        wn_len = np.sqrt(wgx * wgx + wgy * wgy + 1.0)
        wnx, wny, wnz = -wgx / wn_len, -wgy / wn_len, 1.0 / wn_len
        lx, ly, lz = -0.38, -0.46, 0.80
        ndotl_w = np.clip(wnx * lx + wny * ly + wnz * lz, 0.0, 1.0)
        hx_w, hy_w, hz_w = lx, ly, lz + 1.0
        hl_w = math.sqrt(hx_w * hx_w + hy_w * hy_w + hz_w * hz_w)
        spec_w = np.clip((wnx * hx_w + wny * hy_w + wnz * hz_w) / hl_w, 0.0, 1.0) ** 26.0
        wax_rgb = np.zeros((ws, ws, 3), dtype=np.float32)
        wax_rgb[:, :, 0] = np.clip((62.0 + 132.0 * ndotl_w) + 140.0 * spec_w, 0, 255)
        wax_rgb[:, :, 1] = np.clip((14.0 + 28.0 * ndotl_w) + 92.0 * spec_w, 0, 255)
        wax_rgb[:, :, 2] = np.clip((18.0 + 24.0 * ndotl_w) + 74.0 * spec_w, 0, 255)
        # Subtle gilded-wax rub right on the raised diamond emblem & inner ring!
        gilt = np.clip((diamond_bump - diamond_hole) * 1.8 + ring_emb * 1.6, 0.0, 0.42)
        wax_rgb = wax_rgb * (1.0 - gilt[:, :, None]) + np.array([232.0, 186.0, 96.0], np.float32) * gilt[:, :, None]
        # Soft cast shadow underneath poured wax disc
        wsh = np.zeros((ws, ws), dtype=np.float32)
        wsh[6:, 5:] = wax_mask[:-6, :-5] * 0.58
        wsh = cv2.GaussianBlur(wsh, (0, 0), 4.5)
        seal = np.zeros((ws, ws, 4), dtype=np.float32)
        seal[:, :, :3] = np.array([28.0, 16.0, 10.0], np.float32)
        seal[:, :, 3] = wsh * 255.0
        wa_s = wax_mask[:, :, None]
        oa_s = wa_s + (seal[:, :, 3:4] / 255.0) * (1.0 - wa_s)
        seal[:, :, :3] = (wax_rgb * wa_s + seal[:, :, :3] * (seal[:, :, 3:4] / 255.0) * (1.0 - wa_s)) / np.maximum(oa_s, 1e-5)
        seal[:, :, 3:4] = oa_s * 255.0
        self.wax_seal_rgba = np.clip(seal, 0, 255).astype(np.uint8)

        # Pre-baked distressed crimson-vermilion hand-carved ink stamp: 「43 个新事件」!
        sw, sh = 656, 282
        st = Image.new("RGBA", (sw, sh), (0, 0, 0, 0))
        sd = ImageDraw.Draw(st)
        ink = (154, 22, 20, 246)
        sd.rounded_rectangle([14, 14, sw - 14, sh - 14], radius=16, outline=ink, width=10)
        sd.rounded_rectangle([30, 30, sw - 30, sh - 30], radius=10, outline=ink, width=4)
        for cx_d, cy_d in [(54, 54), (sw - 54, 54), (54, sh - 54), (sw - 54, sh - 54)]:
            sd.polygon([(cx_d, cy_d - 9), (cx_d + 9, cy_d), (cx_d, cy_d + 9), (cx_d - 9, cy_d)], fill=ink)
        draw_tracked_text(sd, sw // 2, 65, "43 个新事件", get_font(FONT_STS_ZHS_B, 86), ink, tracking=5.0, anchor_center=True)
        sd.line([(92, 184), (sw - 92, 184)], fill=ink, width=3)
        draw_tracked_text(sd, sw // 2, 202, "43 NEW EVENTS  —  THE JOURNEY", get_font(FONT_STS_KREON_B, 24), ink, tracking=4.0, anchor_center=True)
        st_arr = np.array(st, dtype=np.float32)
        noise_coarse = cv2.resize(rng.uniform(0.55, 1.15, (sh // 5, sw // 5)).astype(np.float32), (sw, sh), interpolation=cv2.INTER_LINEAR)
        noise_fine = rng.uniform(0.76, 1.08, (sh, sw)).astype(np.float32)
        speckle = (rng.uniform(0.0, 1.0, (sh, sw)) > 0.052).astype(np.float32)
        tooth = np.clip(noise_coarse * noise_fine * (0.40 + 0.60 * speckle), 0.18, 1.0)
        st_arr[:, :, 3] = np.clip(st_arr[:, :, 3] * tooth * 0.95, 0, 255)
        self.stamp_rgba = st_arr.astype(np.uint8)

    def _get_settled_event_stack(self, count: int) -> np.ndarray:
        """Return mahogany desk + open folio tray + first `count` settled event cards, cached incrementally."""
        count = max(0, min(len(self.evt_cards_rgba), count))
        if self._evt_stack_buf is None or count < self._evt_settled_count:
            self._evt_stack_buf = self.bg_event_desk_tray.copy()
            self._evt_settled_count = 0
        while self._evt_settled_count < count:
            i = self._evt_settled_count
            m = self.evt_meta[i]
            warp_rgba_onto(self._evt_stack_buf, self.evt_cards_rgba[i], m["tx"], m["ty"], 1.0, m["rot"], 1.0)
            self._evt_settled_count += 1
        return self._evt_stack_buf.copy()

    def _draw_3d_curved_flap(self, frame: np.ndarray, fl: dict, prog: float,
                             open_dim: float = 0.56) -> None:
        """
        True 3D pinhole-perspective 6-strip curved flexible kraft paper fold:
          - prog <= 0: flat OPEN outward on the mahogany desk (showing darker raw-cotton inner liner).
          - 0 < prog < 1: lifts off desk with flexible flexural tip lag (6 bent strips), true front/back
            face swap across camera horizon, warm directional desk-lamp Lambert + rolling satin paper sheen,
            height-dependent projected cast shadow, and damped 4.8° air-cushion rebound on touchdown!
          - prog >= 1: crisp resting flat closed flap with contact seam ambient occlusion shadow.
        """
        F = 1620.0
        CAM_X, CAM_Y = W * 0.5, H * 0.5
        Lx, Ly, Lz = -0.28, -0.36, 0.890  # normalized upper-left warm banker's lamp vector

        fw, fh = fl["fw"], fl["fh"]
        h_mid = fl["hinge_mid"]
        t_ax = fl["t_axis"]
        in_ax = fl["in_axis"]
        z_rest = fl["z_rest"]

        def project_pt(x: float, y: float, z: float) -> tuple[float, float]:
            denom = max(180.0, F - z)
            sc = F / denom
            return (CAM_X + (x - CAM_X) * sc, CAM_Y + (y - CAM_Y) * sc)

        # Compute base fold angle theta in [0 (flat open) .. pi (flat closed)] with crisp paper bounce!
        p = clamp01(prog)
        if p <= 0.0:
            theta_base = 0.0
            lag_amp = 0.0
            n_strips = 1
        elif p >= 1.0:
            theta_base = math.pi
            lag_amp = 0.0
            n_strips = 1
        else:
            if p < 0.84:
                u = p / 0.84
                # Natural heavy-paper swing: starts with gentle lift, accelerates over 90° crest, snaps down
                ease_u = 0.35 * ease_in_out_cubic(u) + 0.65 * (u * u * (2.6 - 1.6 * u))
                theta_base = math.pi * clamp01(ease_u)
                lag_amp = 0.30 * math.sin(theta_base)
            else:
                r = (p - 0.84) / 0.16
                # Tactile air-cushion rebound when slapping down onto the stacked cards!
                rebound = 0.088 * math.exp(-4.0 * r) * abs(math.sin(r * math.pi * 1.5))
                theta_base = math.pi - rebound
                lag_amp = rebound * 0.55
            n_strips = 12

        # Integrate 3D curved spine from hinge (k=0) to outer swinging tip (k=n_strips)
        seg_len = fh / float(n_strips)
        r_in = [0.0] * (n_strips + 1)
        z_arr = [z_rest] * (n_strips + 1)
        th_node = [theta_base] * (n_strips + 1)
        for k in range(n_strips + 1):
            s_node = k / float(n_strips)
            th_node[k] = max(0.0, min(math.pi, theta_base - lag_amp * (s_node ** 1.15)))
        th_strip = [0.5 * (th_node[k] + th_node[k + 1]) for k in range(n_strips)]
        for k in range(n_strips):
            r_in[k + 1] = r_in[k] - seg_len * math.cos(th_strip[k])
            z_arr[k + 1] = z_arr[k] + seg_len * math.sin(th_strip[k])

        # Helper to map any flap local (u, v) onto the integrated 3D curved sheet
        def eval_3d(u_val: float, v_val: float) -> tuple[float, float, float]:
            fs = clamp01(v_val / float(fh)) * n_strips
            ki = min(n_strips - 1, int(fs))
            frac = fs - ki
            ri = r_in[ki] + (r_in[ki + 1] - r_in[ki]) * frac
            zv = z_arr[ki] + (z_arr[ki + 1] - z_arr[ki]) * frac
            uc = u_val - fw * 0.5
            return (float(h_mid[0] + uc * t_ax[0] + ri * in_ax[0]),
                    float(h_mid[1] + uc * t_ax[1] + ri * in_ax[1]),
                    float(zv))

        # 1) Physically projected directional cast shadow onto desk / cards beneath (z = 0)!
        if p > 0.02:
            sh_pts = []
            z_sum = 0.0
            for pu, pv in fl["poly_uv"]:
                wx, wy, wz = eval_3d(float(pu), float(pv))
                # Light ray down to contact plane (z_rest - 2)
                dz = max(0.0, wz - (z_rest - 4.0))
                shx = wx - dz * (Lx / Lz) + (3.5 if p >= 0.99 else 0.0)
                shy = wy - dz * (Ly / Lz) + (4.5 if p >= 0.99 else 0.0)
                sx_p, sy_p = project_pt(shx, shy, max(0.0, z_rest - 2.0))
                sh_pts.append((sx_p, sy_p))
                z_sum += dz
            z_mean = z_sum / max(1, len(sh_pts))
            sp_arr = np.round(np.array(sh_pts)).astype(np.int32)
            sigma = 3.6 + 0.088 * min(320.0, z_mean)
            pad = int(min(68, sigma * 2.5 + 8))
            bx0 = max(0, int(sp_arr[:, 0].min()) - pad)
            by0 = max(0, int(sp_arr[:, 1].min()) - pad)
            bx1 = min(W, int(sp_arr[:, 0].max()) + pad)
            by1 = min(H, int(sp_arr[:, 1].max()) + pad)
            if bx1 > bx0 and by1 > by0:
                sm = np.zeros((by1 - by0, bx1 - bx0), dtype=np.uint8)
                cv2.fillPoly(sm, [sp_arr - np.array([[bx0, by0]], np.int32)], 255)
                # Downscale blur slightly when sigma is large for crisp speed at 60fps
                if sigma > 10.0:
                    sm_s = cv2.resize(sm, (max(4, (bx1 - bx0) // 2), max(4, (by1 - by0) // 2)), interpolation=cv2.INTER_AREA)
                    sm_b = cv2.GaussianBlur(sm_s, (0, 0), sigma * 0.5)
                    sm_f = cv2.resize(sm_b, (bx1 - bx0, by1 - by0), interpolation=cv2.INTER_LINEAR).astype(np.float32) / 255.0
                else:
                    sm_f = cv2.GaussianBlur(sm, (0, 0), sigma).astype(np.float32) / 255.0
                # Stronger tight AO when nearly closed, airy softer shadow when soaring high!
                sh_alpha = (0.46 if p >= 0.96 else (0.28 + 0.18 * (1.0 - min(1.0, z_mean / 280.0)))) * clamp01(p / 0.18)
                frame[by0:by1, bx0:bx1] = np.clip(
                    frame[by0:by1, bx0:bx1].astype(np.float32) * (1.0 - sm_f[:, :, None] * sh_alpha),
                    0, 255,
                ).astype(np.uint8)

        # 2) Build & depth-sort the perspective-projected curved strips with SMOOTH Gouraud lighting!
        def shade_at_angle(tk_val: float, px_w: float, py_w: float, pz_w: float, is_outer_f: bool) -> tuple[float, float]:
            vx_v, vy_v, vz_v = CAM_X - px_w, CAM_Y - py_w, F - pz_w
            vl = math.sqrt(vx_v * vx_v + vy_v * vy_v + vz_v * vz_v) + 1e-6
            vx_v /= vl; vy_v /= vl; vz_v /= vl
            nx_o = math.sin(tk_val) * float(in_ax[0])
            ny_o = math.sin(tk_val) * float(in_ax[1])
            nz_o = -math.cos(tk_val)
            nx_u, ny_u, nz_u = (nx_o, ny_o, nz_o) if is_outer_f else (-nx_o, -ny_o, -nz_o)
            ndotl = max(0.0, nx_u * Lx + ny_u * Ly + nz_u * Lz)
            hx_v, hy_v, hz_v = Lx + vx_v, Ly + vy_v, Lz + vz_v
            hl = math.sqrt(hx_v * hx_v + hy_v * hy_v + hz_v * hz_v) + 1e-6
            # Subtle satin kraft-paper specular sheen (in [0..0.14] added directly to [0..255] RGB!)
            sp_val = (max(0.0, (nx_u * hx_v + ny_u * hy_v + nz_u * hz_v) / hl) ** 12.0) * (0.14 if is_outer_f else 0.05)
            if p <= 0.0:
                return (open_dim, 0.0)
            lift_lit = open_dim + (1.0 - open_dim) * clamp01(p / 0.28)
            sh_val = (0.50 + 0.56 * ndotl) * lift_lit
            return (sh_val, sp_val)

        strips_to_draw = []
        for k in range(n_strips):
            v0 = int(round(k * seg_len))
            v1 = int(round((k + 1) * seg_len))
            if v1 <= v0:
                continue
            v0_f = float(v0)
            v1_f = float(v1)
            p00 = eval_3d(0.0, v0_f)
            p10 = eval_3d(float(fw), v0_f)
            p11 = eval_3d(float(fw), v1_f)
            p01 = eval_3d(0.0, v1_f)
            z_mid = 0.25 * (p00[2] + p10[2] + p11[2] + p01[2])
            mx = 0.25 * (p00[0] + p10[0] + p11[0] + p01[0])
            my = 0.25 * (p00[1] + p10[1] + p11[1] + p01[1])

            vx, vy, vz = CAM_X - mx, CAM_Y - my, F - z_mid
            tk = th_strip[k]
            nx_o = math.sin(tk) * float(in_ax[0])
            ny_o = math.sin(tk) * float(in_ax[1])
            nz_o = -math.cos(tk)
            is_outer = (nx_o * vx + ny_o * vy + nz_o * vz) >= 0.0

            m0x, m0y, m0z = 0.5 * (p00[0] + p10[0]), 0.5 * (p00[1] + p10[1]), 0.5 * (p00[2] + p10[2])
            m1x, m1y, m1z = 0.5 * (p01[0] + p11[0]), 0.5 * (p01[1] + p11[1]), 0.5 * (p01[2] + p11[2])
            sh0, sp0 = shade_at_angle(th_node[k], m0x, m0y, m0z, is_outer)
            sh1, sp1 = shade_at_angle(th_node[k + 1], m1x, m1y, m1z, is_outer)

            dst_quad = np.array([
                project_pt(*p00), project_pt(*p10), project_pt(*p11), project_pt(*p01),
            ], dtype=np.float32)
            # Tiny 1.2px overlap on internal shared edge + source row padding eliminates bilinear alpha seam lines!
            pad_top = 1 if (n_strips > 1 and k > 0) else 0
            pad_bot = 1 if (n_strips > 1 and k < n_strips - 1) else 0
            if n_strips > 1:
                ev_l = dst_quad[3] - dst_quad[0]
                ev_r = dst_quad[2] - dst_quad[1]
                nl_e = max(1e-3, float(np.linalg.norm(ev_l)))
                nr_e = max(1e-3, float(np.linalg.norm(ev_r)))
                if pad_bot:
                    dst_quad[3] += ev_l * (1.25 / nl_e)
                    dst_quad[2] += ev_r * (1.25 / nr_e)
                if pad_top:
                    dst_quad[0] -= ev_l * (0.45 / nl_e)
                    dst_quad[1] -= ev_r * (0.45 / nr_e)
            strips_to_draw.append((z_mid, v0, v1, pad_top, pad_bot, is_outer, sh0, sh1, sp0, sp1, dst_quad))

        strips_to_draw.sort(key=lambda item: item[0])

        for _, v0, v1, pad_top, pad_bot, is_outer, sh0, sh1, sp0, sp1, dst_quad in strips_to_draw:
            dx0 = max(0, int(math.floor(dst_quad[:, 0].min())) - 1)
            dy0 = max(0, int(math.floor(dst_quad[:, 1].min())) - 1)
            dx1 = min(W, int(math.ceil(dst_quad[:, 0].max())) + 2)
            dy1 = min(H, int(math.ceil(dst_quad[:, 1].max())) + 2)
            rw, rh = dx1 - dx0, dy1 - dy0
            if rw <= 1 or rh <= 1:
                continue
            full_tex = fl["outer_rgba"] if is_outer else fl["inner_rgba"]
            v0_s = max(0, v0 - pad_top)
            v1_s = min(fh, v1 + pad_bot)
            src_patch = full_tex[v0_s:v1_s, :]
            sh_p, sw_p = src_patch.shape[:2]
            if sh_p < 1 or sw_p < 1:
                continue
            # Pre-apply smooth Gouraud row lighting gradient inside local UV BEFORE perspective warp (zero banding!)
            g_sh = np.linspace(sh0, sh1, sh_p, dtype=np.float32)[:, None, None]
            g_sp = np.linspace(sp0, sp1, sh_p, dtype=np.float32)[:, None, None]
            lit_rgb = np.clip(
                src_patch[:, :, :3].astype(np.float32) * g_sh
                + np.array([255.0, 232.0, 188.0], np.float32)[None, None, :] * g_sp,
                0, 255,
            ).astype(np.uint8)
            src_q = np.array([[0, 0], [sw_p - 1, 0], [sw_p - 1, sh_p - 1], [0, sh_p - 1]], np.float32)
            dst_local = dst_quad - np.array([[dx0, dy0]], np.float32)
            if abs(cv2.contourArea(dst_local)) < 1.5:
                continue
            H_mat = cv2.getPerspectiveTransform(src_q, dst_local)
            # Warp RGB with BORDER_REPLICATE so no black border ever bleeds into anti-aliased strip edges!
            w_rgb = cv2.warpPerspective(
                lit_rgb, H_mat, (rw, rh),
                flags=cv2.INTER_LINEAR,
                borderMode=cv2.BORDER_REPLICATE,
            )
            w_a = cv2.warpPerspective(
                src_patch[:, :, 3], H_mat, (rw, rh),
                flags=cv2.INTER_LINEAR,
                borderMode=cv2.BORDER_CONSTANT, borderValue=0,
            )
            # Hard-keep opaque alpha across internal strip-to-strip contact seams to eliminate hairline background bleed
            if pad_top or pad_bot:
                q_mask = np.zeros((rh, rw), dtype=np.uint8)
                cv2.fillConvexPoly(q_mask, np.round(dst_local).astype(np.int32), 255)
                w_a = np.where((q_mask > 0) & (w_a > 120), 255, w_a).astype(np.uint8)
            wa = (w_a.astype(np.float32) / 255.0)[:, :, None]
            dst_sub = frame[dy0:dy1, dx0:dx1].astype(np.float32)
            frame[dy0:dy1, dx0:dx1] = np.clip(
                dst_sub * (1.0 - wa) + w_rgb.astype(np.float32) * wa, 0, 255,
            ).astype(np.uint8)

        # 3) Catch warm lamp glint right along the thick kraft paper tip edge while mid-swing!
        if 0.14 < p < 0.80:
            glint_a = math.sin(((p - 0.14) / 0.66) * math.pi) * 0.62
            tip_pts = [project_pt(*eval_3d(float(u), float(v))) for u, v in fl["poly_uv"][2:]]
            if len(tip_pts) >= 2:
                ov = frame.copy()
                cv2.polylines(ov, [np.round(np.array(tip_pts)).astype(np.int32)], False, (248, 228, 190), 3, cv2.LINE_AA)
                cv2.addWeighted(ov, glint_a, frame, 1.0 - glint_a, 0, frame)

    def _render_events_scene(self, tl: float, t: float, sx: float, sy: float, zp: float) -> np.ndarray:
        """
        Scene 10 (41.526 -> 49.762s, dur=8.235s):
          - 0.00 -> 4.55s: 43 brand-new live events dealt strictly L -> R -> L -> R accelerating onto the
            center of an open archival kraft wrapping folio resting on a warm mahogany bookbinder's desk!
          - 4.55 -> 6.00s: True 3D pinhole-perspective 6-strip curved folding of all 4 two-sided mitered
            flaps (Bottom -> Top -> Left -> Right w/ 3D-glued manifest label) + braided hemp twine straps
            + hand-poured glossy crimson-gold archival wax seal!
          - 6.08 -> 8.235s: Sweeping approaching stamp shadow + distressed vermilion 「43 个新事件」 ink
            stamp SLAM absorbed into real kraft creases (with crisp physical micro-break across flap seam)!
        """
        settled = 0
        for m in self.evt_meta:
            if tl >= m["t_land"] + 0.03:
                settled += 1
            else:
                break
        frame = self._get_settled_event_stack(settled)

        # Draw any STILL-OPEN resting flat wrapping flaps BEHIND sliding cards (on the dark mahogany desk!)
        wt = tl - EVT_WRAP_START
        # Smooth subtle brightening of the open wings right before wrapping starts so the eye catches them!
        open_wing_lit = 0.34 + 0.24 * smoothstep((tl - 3.95) / 0.55)
        for fl in self.parcel_flaps:
            fp = (wt - fl["t_start"]) / fl["dur"] if tl >= EVT_WRAP_START else 0.0
            if fp <= 0.0:
                self._draw_3d_curved_flap(frame, fl, 0.0, open_dim=open_wing_lit)

        # Draw currently sliding / settling event postcards (usually only 1..4 active!)
        for i in range(settled, len(self.evt_meta)):
            m = self.evt_meta[i]
            t_start = m["t_land"] - m["slide_dur"]
            if tl < t_start:
                continue
            if tl <= m["t_land"]:
                u = ease_out_quart((tl - t_start) / m["slide_dur"])
                x_start = W * 0.5 + m["side"] * 1260.0
                cx = x_start + (m["tx"] - x_start) * u
                cy = m["start_y"] + (m["ty"] - m["start_y"]) * u - math.sin(u * math.pi) * 34.0
                rot = (m["side"] * 20.0) * (1.0 - u) + m["rot"] * u
                sc = 1.15 - 0.15 * u
                warp_rgba_onto(frame, self.evt_cards_rgba[i], cx, cy, sc, rot, clamp01(u * 3.8))
            else:
                du = (tl - m["t_land"]) / 0.03
                sc = 1.0 - 0.018 * math.sin(du * math.pi)
                warp_rgba_onto(frame, self.evt_cards_rgba[i], m["tx"], m["ty"], sc, m["rot"], 1.0)

        # Active & Closed 3D Curved Kraft Paper Parcel Flaps (tl >= EVT_WRAP_START = 4.55s)
        pw, ph = self.parcel_w, self.parcel_h
        xL = int(round(self.parcel_cx - pw * 0.5))
        yT = int(round(self.parcel_cy - ph * 0.5))
        xR, yB = xL + pw, yT + ph
        if tl >= EVT_WRAP_START:
            for fl in self.parcel_flaps:
                fp = (wt - fl["t_start"]) / fl["dur"]
                if fp > 0.0:
                    self._draw_3d_curved_flap(frame, fl, fp, open_dim=open_wing_lit)

            # Soft 3D side-thickness box edge lip around the folded folio once all flaps close
            box_done = clamp01((wt - 0.85) / 0.30)
            if box_done > 0.02:
                ov_b = frame.copy()
                # Sunlit top/left paper-fold rim highlight & shaded bottom/right cardboard thickness edge
                cv2.line(ov_b, (xL, yT), (xR, yT), (236, 210, 166), 2, cv2.LINE_AA)
                cv2.line(ov_b, (xL, yT), (xL, yB), (228, 198, 152), 2, cv2.LINE_AA)
                cv2.line(ov_b, (xL + 2, yB + 2), (xR + 2, yB + 2), (62, 44, 26), 4, cv2.LINE_AA)
                cv2.line(ov_b, (xR + 2, yT + 2), (xR + 2, yB + 2), (62, 44, 26), 4, cv2.LINE_AA)
                cv2.addWeighted(ov_b, 0.72 * box_done, frame, 1.0 - 0.72 * box_done, 0, frame)

            # Twin 4x-supersampled procedurally BRAIDED hemp twine bands cinching INWARD from top & bottom edges!
            tw_u = clamp01((wt - 1.04) / 0.30)
            if tw_u > 0.005:
                tw_p = ease_out_cubic(tw_u)
                pluck = math.sin((wt - 1.32) * 58.0) * math.exp(-max(0.0, wt - 1.32) * 14.0) * 1.8 if wt > 1.32 else 0.0
                th_tot = self.twine_v_rgba.shape[0]
                half_vis = max(2, int(round((th_tot * 0.5 + 1) * tw_p)))
                top_y_tw = (yT + yB) // 2 - th_tot // 2
                for side_i, vx in enumerate((xL + 104, xR - 104)):
                    dx_tw = int(round(vx - self.twine_v_rgba.shape[1] * 0.42 + pluck * (-1 if side_i == 0 else 1)))
                    if tw_p >= 0.99:
                        blit_rgba_arr(frame, self.twine_v_rgba, dx_tw, top_y_tw, alpha=1.0)
                    else:
                        blit_rgba_arr(frame, self.twine_v_rgba[:half_vis], dx_tw, top_y_tw, alpha=1.0)
                        blit_rgba_arr(frame, self.twine_v_rgba[th_tot - half_vis :], dx_tw, top_y_tw + th_tot - half_vis, alpha=1.0)

            # Glossy hand-poured crimson-gold archival WAX SEAL locking Flap 4's lower closure seam!
            wx_u = clamp01((wt - 1.22) / 0.22)
            if wx_u > 0.01:
                seal_cx, seal_cy = float(self.parcel_seam_x + 2), float(yB - 86)
                if wx_u < 0.72:
                    su = ease_out_quart(wx_u / 0.72)
                    s_sc = 1.65 - 0.65 * su
                    s_a = clamp01(su * 2.4)
                else:
                    sr = (wx_u - 0.72) / 0.28
                    s_sc = 1.0 - 0.05 * math.sin(sr * math.pi)
                    s_a = 1.0
                warp_rgba_onto(frame, self.wax_seal_rgba, seal_cx, seal_cy, s_sc, -8.0, s_a, multiply=False)

        # 「43 个新事件」 Distressed Crimson Stamp Slam (contact right at tl = EVT_STAMP_HIT = 6.08s!)
        st_start = EVT_STAMP_HIT - 0.16
        stamp_cx, stamp_cy = W * 0.5 + 4.0, H * 0.5 - 24.0
        parcel_dip = 1.0
        if tl >= st_start:
            if tl < EVT_STAMP_HIT:
                u = (tl - st_start) / 0.16
                # Approaching soft blurred wooden-stamp block shadow sweeping onto the kraft parcel!
                sh_dx = int(round((1.0 - u) * 145.0))
                sh_dy = int(round((1.0 - u) * 115.0))
                sh_ov = frame.copy()
                cv2.ellipse(
                    sh_ov,
                    (int(stamp_cx + sh_dx), int(stamp_cy + sh_dy)),
                    (int(310 + 70 * (1.0 - u)), int(130 + 45 * (1.0 - u))),
                    -5.5, 0, 360, (24, 15, 8), -1, cv2.LINE_AA,
                )
                cv2.addWeighted(sh_ov, 0.24 * (u ** 1.4), frame, 1.0 - 0.24 * (u ** 1.4), 0, frame)
                sc = 2.65 - 1.65 * (u ** 2.35)
                sa = clamp01(u * 2.1) * 0.80
                warp_rgba_onto(frame, self.stamp_rgba, stamp_cx, stamp_cy, sc, -5.5, sa, multiply=False)
            else:
                dt_s = tl - EVT_STAMP_HIT
                if dt_s < 0.085:
                    # Crisp physical parcel cushion compression on heavy stamp impact!
                    parcel_dip = 1.0 - 0.022 * math.sin((dt_s / 0.085) * math.pi)
                sc = 1.0 - 0.042 * math.sin(clamp01(dt_s / 0.065) * math.pi) if dt_s < 0.065 else 1.0
                # Authentic ink absorption into parchment grain WITH subtle 1.5px micro-break across Flap 4 seam!
                sx_seam = int(self.parcel_seam_x)
                left_half = frame[:, :sx_seam].copy()
                warp_rgba_onto(left_half, self.stamp_rgba, stamp_cx, stamp_cy + 1.5, sc, -5.5, 0.95, multiply=True)
                warp_rgba_onto(frame, self.stamp_rgba, stamp_cx, stamp_cy, sc, -5.5, 0.98, multiply=True)
                frame[:, :sx_seam] = left_half

                # Radial warm parchment dust + golden spark puff on slam!
                if dt_s < 0.56:
                    rp = ease_out_cubic(dt_s / 0.56)
                    ra = (1.0 - rp) ** 1.45
                    for k in range(16):
                        ang = k * (math.tau / 16.0) + 0.14
                        px_s = int(stamp_cx + math.cos(ang) * (250 + 185 * rp))
                        py_s = int(stamp_cy + math.sin(ang) * (96 + 112 * rp))
                        col_s = (244, 218, 174) if k % 2 == 0 else (255, 198, 134)
                        blit_additive_sprite(frame, self.vfx_spark, px_s, py_s, int(46 * (1 - rp) + 12), col_s, ra * 0.68)

        # Dynamic tabletop camera choreography (pulls back softly during folding to showcase 3D wings!)
        seg_dur = T_EVENTS_END - T_PORTAL_EVT_END
        if tl < EVT_WRAP_START - 0.35:
            zoom = 1.04 - 0.015 * (tl / (EVT_WRAP_START - 0.35))
        elif tl < EVT_STAMP_HIT:
            wu_cam = clamp01((tl - (EVT_WRAP_START - 0.35)) / 0.65)
            zoom = 1.025 - 0.050 * ease_in_out_cubic(wu_cam)
            if tl > EVT_WRAP_START + 0.95:
                zoom += 0.032 * smoothstep((tl - (EVT_WRAP_START + 0.95)) / 0.58)
        else:
            zoom = (1.007 + 0.048 * ease_out_cubic((tl - EVT_STAMP_HIT) / max(0.1, seg_dur - EVT_STAMP_HIT)) + zp) * parcel_dip
        if abs(zoom - 1.0) > 1e-4 or abs(sx) > 0.1 or abs(sy) > 0.1:
            frame = ken_burns(frame, zoom, 0.0, 0.0, sx, sy)

        self.particles.draw(frame, t, intensity=0.30, color=(255, 224, 164))
        return self._finish(frame, t, vig=0.34)

    # ------------------------------------------------------------------
    # 5. Dedicated Potion Showcase (Pure In-World Copy — ZERO dev jargon!)
    # ------------------------------------------------------------------
    def _build_potion_stage_clean(self) -> None:
        cor = cv2.cvtColor(
            cv2.imread(str(self.repo / "images/rooms/journey_corridor/journey_corridor_01_interior.png")),
            cv2.COLOR_BGR2RGB,
        )
        bg = cv2.GaussianBlur(cv2.resize(cor, (W, H), interpolation=cv2.INTER_AREA).astype(np.float32) * 0.42, (0, 0), 7.0)
        rug_arr = np.array(self.tex_rug.convert("RGBA"), dtype=np.uint8)
        rh, rw = rug_arr.shape[:2]
        H_mat = cv2.getPerspectiveTransform(
            np.array([[0, 0], [rw, 0], [rw, rh], [0, rh]], np.float32),
            np.array([[220, 210], [1700, 210], [1835, 795], [85, 795]], np.float32),
        )
        warped = cv2.warpPerspective(rug_arr, H_mat, (W, H), flags=cv2.INTER_LANCZOS4,
                                     borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
        wa = (warped[:, :, 3:4].astype(np.float32) / 255.0) * 0.62
        bg = bg * (1.0 - wa) + (warped[:, :, :3].astype(np.float32) * 0.52) * wa

        yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
        spot = np.exp(-(((xx - W * 0.5) / 680.0) ** 2 + ((yy - 485.0) / 310.0) ** 2))
        bg += np.array([48.0, 38.0, 22.0], np.float32)[None, None, :] * spot[:, :, None]
        bg *= (1.0 - 0.52 * np.clip((yy - 730.0) / 140.0, 0.0, 1.0)[:, :, None])
        self.potion_stage_bg = np.clip(bg, 0, 255).astype(np.uint8)

        # Clean top vanilla reward_banner header (NO dev wording; crisp em-dash in kreon_bold!)
        self.ov_potions_hdr = make_reward_banner_header(
            self.tex_banner, "38 瓶全新药水", "25 POOL  —  13 EVENT POTIONS", 840, 126, 14,
        )

        # Load all 29 unique SHA-256 live mod potion icons
        pdir = self.repo / "images/potions/large"
        seen: dict[str, Path] = {}
        for p in sorted(pdir.glob("*.png")):
            seen.setdefault(hashlib.sha256(p.read_bytes()).hexdigest(), p)
        paths = list(seen.values())
        by_name = {p.name: p for p in paths}
        featured = [s[0] for s in POTION_SPOTLIGHTS_CLEAN]
        ordered = [p for p in paths if p.name not in featured]
        ordered.insert(4, by_name[featured[2]])
        ordered.insert(14, by_name[featured[0]])
        ordered.insert(15, by_name[featured[1]])

        self.potion_items = []
        row_counts = [10, 10, 9]
        row_ys = [368.0, 540.0, 708.0]
        col_gap = 152.0
        idx = 0
        for r, cnt in enumerate(row_counts):
            x_start = W * 0.5 - (cnt - 1) * col_gap * 0.5
            for c in range(cnt):
                p = ordered[idx]
                rgba = np.array(Image.open(p).convert("RGBA"), dtype=np.uint8)
                cx, fy = x_start + c * col_gap, row_ys[r]
                dist_c = abs(c - (cnt - 1) * 0.5)
                wave_delay = 1.18 + dist_c * 0.145 + abs(r - 1) * 0.16 + math.sin(c * 0.9 + r * 1.4) * 0.04
                tilt0 = (c - (cnt - 1) * 0.5) * 2.4 * (-1 if r % 2 else 1)
                self.potion_items.append({
                    "name": p.name, "rgba": rgba, "cx": cx, "fy": fy,
                    "delay": wave_delay, "tilt": tilt0, "is_hero": p.name == featured[0],
                })
                idx += 1
        self.potion_index_by_name = {it["name"]: i for i, it in enumerate(self.potion_items)}
        self.potion_sel_frame = np.array(self.tex_filigree.resize((164, 164), Image.Resampling.LANCZOS), dtype=np.uint8)

        # Native vanilla STS2 hover_tip.png tooltip boxes (100% pure in-world copy!)
        self.potion_tip_rois = []
        bw, bh = 1140, 206
        for fn, title_cn, meta, rcol, desc_markup, counter_txt in POTION_SPOTLIGHTS_CLEAN:
            box = make_vanilla_hover_tip_box(self.tex_hover, bw, bh, border_scale=0.92, opacity=0.96)
            d = ImageDraw.Draw(box)
            ic_x, ic_y = 44, 42
            d.rounded_rectangle([ic_x + 8, ic_y + 8, ic_x + 136, ic_y + 136], radius=12, fill=(16, 22, 30, 220))
            pic = Image.open(pdir / fn).convert("RGBA").resize((118, 118), Image.Resampling.LANCZOS)
            box.alpha_composite(pic, (ic_x + 13, ic_y + 13))
            box.alpha_composite(self.tex_filigree.resize((144, 144), Image.Resampling.LANCZOS), (ic_x, ic_y))
            d = ImageDraw.Draw(box)
            tx = 218
            f_title = get_font(FONT_STS_ZHS_B, 36)
            f_meta = get_font(FONT_STS_ZHS_M, 19)
            f_desc = get_font(FONT_STS_ZHS_M, 26)
            d.text((tx + 3, 44), title_cn, font=f_title, fill=(0, 0, 0, 175))
            d.text((tx, 42), title_cn, font=f_title, fill=COL_VANILLA_GOLD + (255,))
            d.text((tx + d.textlength(title_cn, font=f_title) + 20, 56), meta, font=f_meta, fill=rcol + (242,))
            d.line([(tx, 94), (bw - 24, 94)], fill=(120, 152, 168, 145), width=2)
            draw_rich_sts_text(d, tx, 108, bw - tx - 30, desc_markup, f_desc, line_h=38, shadow=True)
            f_cnt = get_font(FONT_STS_ZHS_M, 16)
            d.text((bw - d.textlength(counter_txt, font=f_cnt) - 22, bh - 18),
                   counter_txt, font=f_cnt, fill=(178, 196, 210, 215))
            rx, ry, rgb, af = pil_rgba_to_roi(box)
            self.potion_tip_rois.append((rx + (W - box.width) // 2, ry + 780, rgb, af))

    def _render_potion_scene(self, tl: float, seg_dur: float, t: float, sx: float, sy: float) -> np.ndarray:
        frame = ken_burns(self.potion_stage_bg, 1.01 + 0.022 * (tl / seg_dur), 0, 0, sx * 0.5, sy * 0.5)
        self.particles.draw(frame, t, intensity=0.42)

        if tl < 3.75:
            spot_i, spot_tl = 0, max(0.0, tl - 0.36)
        elif tl < 5.95:
            spot_i, spot_tl = 1, tl - 3.75
        else:
            spot_i, spot_tl = 2, tl - 5.95
        spot_name = POTION_SPOTLIGHTS_CLEAN[spot_i][0]

        hero_item = self.potion_items[self.potion_index_by_name[POTION_SPOTLIGHTS_CLEAN[0][0]]]
        grid_mode_p = ease_in_out_cubic((tl - 1.12) / 0.54)

        for it in self.potion_items:
            if it["is_hero"]:
                continue
            dt = tl - it["delay"]
            if dt < -0.02:
                continue
            y_off, bsx, bsy, flash = drop_bounce_physics(dt, 0.28, 660.0, 0.19, 46.0, 0.11, 12.0)
            tilt = it["tilt"] * max(0.0, 1.0 - clamp01(dt / 0.34))
            is_active = (tl >= 2.70 and it["name"] == spot_name)
            sz = 134.0
            bob = 0.0
            if is_active:
                pop = ease_out_cubic(spot_tl / 0.22)
                sz = 134.0 * (1.0 + 0.24 * pop)
                bob = -6.0 * math.sin(spot_tl * 4.2) * pop
                blit_additive_sprite(frame, self.vfx_light, int(it["cx"]), int(it["fy"] - sz * 0.44 + bob),
                                     220, (255.0, 218.0, 118.0), 0.55 * pop)
                blit_rgba_arr(frame, self.potion_sel_frame,
                              int(it["cx"] - 82), int(it["fy"] - sz * 0.46 - 78 + bob), alpha=0.92 * pop)
            blit_potion_transformed(frame, it["rgba"], it["cx"], it["fy"], sz, bsx, bsy,
                                    angle_deg=tilt, shadow_alpha=0.56, y_above=y_off + bob)
            if flash > 0.04:
                blit_additive_sprite(frame, self.vfx_spark, int(it["cx"] - 28 * (1 - flash)),
                                     int(it["fy"] - 8), int(38 * flash + 12), (255.0, 232.0, 152.0), flash * 0.75)
                blit_additive_sprite(frame, self.vfx_spark, int(it["cx"] + 28 * (1 - flash)),
                                     int(it["fy"] - 8), int(38 * flash + 12), (255.0, 232.0, 152.0), flash * 0.75)

        hy_off, hsx, hsy, _ = drop_bounce_physics(tl, 0.34, 720.0, 0.25, 86.0, 0.14, 22.0)
        h_cx = (W * 0.5) * (1.0 - grid_mode_p) + hero_item["cx"] * grid_mode_p
        h_fy = 626.0 * (1.0 - grid_mode_p) + hero_item["fy"] * grid_mode_p
        is_hero_active = (spot_i == 0)
        h_sz = 252.0 * (1.0 - grid_mode_p) + (164.0 if is_hero_active else 134.0) * grid_mode_p
        hbob = (-6.0 * math.sin(max(0.0, tl - 1.6) * 4.2)) if (is_hero_active and tl > 1.6) else 0.0

        if tl >= 0.30:
            ring_dt = tl - 0.34
            if 0.0 <= ring_dt < 0.55:
                rp = ease_out_cubic(ring_dt / 0.55)
                ra = (1.0 - rp) ** 1.4
                ov = frame.copy()
                cv2.ellipse(ov, (W // 2, 626), (int(42 + 235 * rp), int(14 + 62 * rp)),
                            0, 0, 360, COL_GOLD_HI, 3, cv2.LINE_AA)
                cv2.addWeighted(ov, ra * 0.78, frame, 1.0 - ra * 0.78, 0, frame)
                for k in range(8):
                    ang = k * (math.tau / 8.0) + 0.25
                    px_s = int(W * 0.5 + math.cos(ang) * (34 + 190 * rp))
                    py_s = int(622 + math.sin(ang) * (12 + 44 * rp) - 24 * math.sin(rp * math.pi))
                    blit_additive_sprite(frame, self.vfx_spark, px_s, py_s, int(44 * (1 - rp) + 12),
                                         (255.0, 232.0, 152.0), ra * 0.90)
            if is_hero_active:
                glow_sz = int(380 * (1.0 - grid_mode_p) + 230 * grid_mode_p)
                blit_additive_sprite(frame, self.vfx_light, int(h_cx), int(h_fy - h_sz * 0.46 + hbob),
                                     glow_sz, (255.0, 218.0, 118.0), 0.56)
                if grid_mode_p > 0.65:
                    blit_rgba_arr(frame, self.potion_sel_frame,
                                  int(h_cx - 82), int(h_fy - h_sz * 0.46 - 78 + hbob),
                                  alpha=0.92 * clamp01((grid_mode_p - 0.65) / 0.35))

        blit_potion_transformed(frame, hero_item["rgba"], h_cx, h_fy, h_sz, hsx, hsy,
                                angle_deg=math.sin(tl * 16.0) * 5.0 if (0.34 < tl < 0.72) else 0.0,
                                shadow_alpha=0.64, y_above=hy_off + hbob)

        hdr_a = min(ease_out_cubic(tl / 0.30), smoothstep((seg_dur - tl) / 0.28))
        blit_roi(frame, self.ov_potions_hdr, dy=int((1.0 - ease_out_cubic(tl / 0.30)) * -18), alpha=hdr_a)
        if tl >= 0.36:
            tip_in = ease_out_cubic(spot_tl / 0.20)
            tip_out = smoothstep((seg_dur - tl) / 0.28)
            blit_roi(frame, self.potion_tip_rois[spot_i], dy=int((1.0 - tip_in) * 22), alpha=min(tip_in, tip_out))
        return self._finish(frame, t, vig=0.30)

    # ------------------------------------------------------------------
    # Map Camera & Vanilla Node Zoom-Through Portal Renderer
    # ------------------------------------------------------------------
    def _sample_map_camera(self, bg: np.ndarray, src_cx: float, src_cy: float,
                           scale: float, dst_cx: float, dst_cy: float) -> np.ndarray:
        """Render the live 1367x3055 Act 3 parchment map onto bg via exact affine camera matrix."""
        out = bg.copy()
        M = np.array([
            [scale, 0.0, dst_cx - src_cx * scale],
            [0.0, scale, dst_cy - src_cy * scale],
        ], dtype=np.float32)
        left_x = int(round(dst_cx - src_cx * scale))
        right_x = int(round(dst_cx + (self.map_w - src_cx) * scale))
        dx0, dx1 = max(0, left_x), min(W, right_x)
        if dx1 <= dx0:
            return out
        # Subtle shadow flanking parchment sides
        sx0, sx1 = max(0, dx0 - 20), min(W, dx1 + 20)
        out[:, sx0:sx1] = (out[:, sx0:sx1].astype(np.float32) * 0.35).astype(np.uint8)
        warped = cv2.warpAffine(self.map_full, M, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
        out[:, dx0:dx1] = warped[:, dx0:dx1]
        if 0 <= left_x < W:
            cv2.line(out, (left_x, 0), (left_x, H), COL_VANILLA_GOLD, 2)
        if 0 <= right_x < W:
            cv2.line(out, (right_x, 0), (right_x, H), COL_VANILLA_GOLD, 2)
        return out

    def _render_map_portal(self, key: str, tl: float, dur: float, t: float,
                           target_preview: np.ndarray, from_split_map: bool = False,
                           split_horizontal_reveal: bool = False) -> np.ndarray:
        """
        3-Beat Map UI Icon Extraction & Zoom-Through Portal:
          0.00..0.38: Camera locks smoothly onto exact live map node (nx, ny); brush ring pulses.
          0.38..0.72: Genuine vanilla map node medallion lifts straight off the parchment to center hero scale!
          0.72..1.00: Icon blasts through camera lens while golden portal opens directly into live target scene!
        """
        cfg = MAP_PORTALS[key]
        nx, ny = cfg["xy"]
        p = clamp01(tl / dur)

        # Camera parameters (Portal #1 continues seamlessly from Scene 2's bottom-of-map left column!)
        if from_split_map:
            s_base = 960.0 / self.map_w  # 0.70227
            y_bot_center = self.map_h - (H * 0.5) / s_base
            lock_u = ease_in_out_cubic(p / 0.42)
            src_cx = (self.map_w * 0.5) * (1.0 - lock_u) + nx * lock_u
            src_cy = y_bot_center * (1.0 - lock_u) + ny * lock_u
            scale = s_base + (1.42 - s_base) * lock_u
            dst_cx = (84.0 + 480.0) * (1.0 - lock_u) + (W * 0.5) * lock_u
            dst_cy = H * 0.5
        else:
            lock_u = ease_out_cubic(p / 0.40)
            src_cx = (self.map_w * 0.5) * (1.0 - lock_u) + nx * lock_u
            src_cy = (ny - 220.0 * (1.0 - lock_u))
            scale = 0.88 + 0.56 * lock_u
            dst_cx, dst_cy = W * 0.5, H * 0.5

        if p > 0.40:
            scale += 0.36 * smoothstep((p - 0.40) / 0.60)

        frame = self._sample_map_camera(self.bg_corridor_dark, src_cx, src_cy, scale, dst_cx, dst_cy)

        # Fade out right-side map panel smoothly at start of Portal #1
        if from_split_map and p < 0.28:
            ca = 1.0 - smoothstep(p / 0.28)
            blit_roi(frame, self.ov_map_card, dx=int(smoothstep(p / 0.28) * 64), alpha=ca)

        # Node exact screen coordinate right now
        node_sx = dst_cx + (nx - src_cx) * scale
        node_sy = dst_cy + (ny - src_cy) * scale

        # Softly blur & darken parchment as icon lifts off so the extracted UI feels 3D & tactile
        if p > 0.30:
            dim_u = smoothstep((p - 0.30) / 0.36)
            if dim_u > 0.05:
                k_sig = 1.5 + 11.0 * dim_u
                bl = cv2.GaussianBlur(frame, (0, 0), k_sig)
                frame = np.clip(
                    (frame.astype(np.float32) * (1.0 - dim_u) + bl.astype(np.float32) * dim_u) * (1.0 - 0.48 * dim_u),
                    0, 255,
                ).astype(np.uint8)

        # Phase 1: Expanding vanilla brush travel ring around exact node pixel on map!
        if 0.08 <= p < 0.58:
            ru = clamp01((p - 0.08) / 0.24)
            ring_a = smoothstep(ru) * (1.0 - smoothstep((p - 0.38) / 0.20))
            ring_sc = (0.52 * scale) * (1.28 - 0.28 * ease_out_cubic(ru))
            warp_rgba_onto(frame, self.map_circle_ring, node_sx, node_sy, ring_sc, -8.0 * (1.0 - ru), ring_a * 0.92)
            blit_additive_sprite(frame, self.vfx_light, int(node_sx), int(node_sy),
                                 int(175 * scale), cfg["glow"], ring_a * 0.52)

        # Phase 3: Destination scene portal reveal opening directly from screen center!
        if p >= 0.70:
            ru = ease_in_out_cubic((p - 0.70) / 0.30)
            if split_horizontal_reveal:
                # Special split-screen curtain unzipping UP & DOWN from y = 540 for Dual Rest Sites!
                hh = int(round((H * 0.5) * ru))
                if hh > 0:
                    y0_r, y1_r = max(0, H // 2 - hh), min(H, H // 2 + hh)
                    frame[y0_r:y1_r] = target_preview[y0_r:y1_r]
                    cv2.line(frame, (0, y0_r), (W, y0_r), COL_GOLD_HI, 4)
                    cv2.line(frame, (0, y1_r - 1), (W, y1_r - 1), COL_GOLD_HI, 4)
            else:
                rad = int(round(math.hypot(W * 0.5, H * 0.5) * 1.06 * (ru ** 1.18)))
                mask = np.zeros((H, W), dtype=np.uint8)
                cv2.circle(mask, (W // 2, H // 2), max(1, rad), 255, -1, cv2.LINE_AA)
                ma = (mask.astype(np.float32) / 255.0)[:, :, None]
                frame = np.clip(
                    frame.astype(np.float32) * (1.0 - ma) + target_preview.astype(np.float32) * ma, 0, 255,
                ).astype(np.uint8)
                if 10 < rad < 1120:
                    cv2.circle(frame, (W // 2, H // 2), rad, cfg["accent"], max(2, int(8 * (1.0 - ru))), cv2.LINE_AA)

        # Phase 2 & 3: Lifted genuine vanilla map icon medallion -> zooms explosively through lens!
        if p >= 0.26:
            med = self.portal_medallions[key]
            if p < 0.70:
                lu = ease_out_quart((p - 0.26) / 0.38)
                ic_x = node_sx * (1.0 - lu) + (W * 0.5) * lu
                ic_y = node_sy * (1.0 - lu) + (H * 0.455) * lu
                ic_sc = 0.27 * (1.0 - lu) + 0.78 * lu
                ic_a = clamp01((p - 0.26) / 0.14)
                ic_rot = math.sin(lu * math.pi) * (-5.0 if key in ("monster", "unknown") else 5.0)
                blit_additive_sprite(frame, self.vfx_light, int(ic_x), int(ic_y),
                                     int(470 * lu + 110), cfg["glow"], 0.62 * lu)
                warp_rgba_onto(frame, med, ic_x, ic_y, ic_sc, ic_rot, ic_a)
                # Label pill below lifted medallion
                lbl_a = min(ease_out_cubic((p - 0.36) / 0.14), smoothstep((0.71 - p) / 0.09))
                blit_roi(frame, self.portal_labels[key], dy=int((1.0 - ease_out_cubic((p - 0.36) / 0.14)) * 16), alpha=lbl_a)
            else:
                zu = (p - 0.70) / 0.30
                ic_sc = 0.78 + 4.4 * (zu ** 2.35)
                ic_a = (1.0 - smoothstep((zu - 0.10) / 0.68))
                if split_horizontal_reveal:
                    # Subtle flame splits into horizontal golden shimmer bar!
                    ic_sc = 0.78 * (1.0 + 1.8 * zu)
                warp_rgba_onto(frame, med, W * 0.5, H * 0.455 + 48 * zu, ic_sc, 0.0, ic_a)
                if zu < 0.55:
                    blit_additive_sprite(frame, self.vfx_light, W // 2, H // 2,
                                         int(520 + 600 * zu), cfg["glow"], (1.0 - zu / 0.55) * 0.55)

        self.particles.draw(frame, t, intensity=0.50, color=cfg["glow"])
        if not from_split_map and p < 0.12:
            # Crisp quick micro-flash snapping cleanly back onto the map
            frame = add_anamorphic_flash(frame, (1.0 - p / 0.12) * 0.34, cy_frac=0.50)
        return self._finish(frame, t, vig=0.34)

    # ------------------------------------------------------------------
    # Dual Live Vulkan Rest Sites Top/Bottom Split-Screen (0% Stretch!)
    # ------------------------------------------------------------------
    def _render_rest_split_screen(self, tl: float, seg_dur: float, t: float) -> np.ndarray:
        fi_vid = int(round(tl * FPS)) + 12
        top_src = self.media.get_video_frame("build/trailer_live/rest/live_corridor_dusk_1080p60.mp4", fi_vid)
        bot_src = self.media.get_video_frame("build/trailer_live/rest/live_station_1080p60.mp4", fi_vid)

        u = clamp01(tl / seg_dur)
        half_h = 537  # 537 top + 6px gold divider + 537 bottom = exact 1080!
        # Gentle opposing vertical drift inside the verified hero+campfire+sky window (ZERO aspect distortion!)
        ty0 = int(round(418 + 16 * smoothstep(u)))
        by0 = int(round(456 - 16 * smoothstep(u)))

        frame = np.zeros((H, W, 3), dtype=np.uint8)
        frame[:half_h] = top_src[ty0 : ty0 + half_h, :W]
        frame[H - half_h :] = bot_src[by0 : by0 + half_h, :W]

        # Subtle dark bevel glow hugging the horizontal split seam
        for dy in range(1, 14):
            mul = 1.0 - 0.42 * ((1.0 - dy / 14.0) ** 1.8)
            frame[half_h - dy] = (frame[half_h - dy].astype(np.float32) * mul).astype(np.uint8)
            frame[H - half_h + dy - 1] = (frame[H - half_h + dy - 1].astype(np.float32) * mul).astype(np.uint8)

        # Crisp molten brass-gold center divider bar + central unstretched diamond ornament
        frame[half_h : H - half_h] = (24, 18, 12)
        cv2.line(frame, (0, H // 2), (W, H // 2), COL_VANILLA_GOLD, 3, cv2.LINE_AA)
        cv2.line(frame, (0, H // 2 - 1), (W, H // 2 - 1), COL_GOLD_HI, 1, cv2.LINE_AA)
        dm = np.array([[W // 2, H // 2 - 12], [W // 2 + 16, H // 2],
                       [W // 2, H // 2 + 12], [W // 2 - 16, H // 2]], np.int32)
        cv2.fillPoly(frame, [dm], (34, 24, 14), cv2.LINE_AA)
        cv2.polylines(frame, [dm], True, COL_GOLD_HI, 2, cv2.LINE_AA)
        dm_in = np.array([[W // 2, H // 2 - 6], [W // 2 + 8, H // 2],
                          [W // 2, H // 2 + 6], [W // 2 - 8, H // 2]], np.int32)
        cv2.fillPoly(frame, [dm_in], COL_GOLD_HI, cv2.LINE_AA)

        self.particles.draw(frame, t, intensity=0.38, color=(255, 224, 148))
        la = min(ease_out_cubic((tl - 0.15) / 0.35), smoothstep((seg_dur - tl) / 0.25))
        blit_roi(frame, self.rest_top_tag, dx=int((1.0 - ease_out_cubic((tl - 0.15) / 0.35)) * -20), alpha=la)
        blit_roi(frame, self.rest_bot_tag, dx=int((1.0 - ease_out_cubic((tl - 0.15) / 0.35)) * -20), alpha=la)
        return self._finish(frame, t, vig=0.26)

    # ------------------------------------------------------------------
    # Attack-Peak Monster Flashback Helper (Hitstop right on musical beat!)
    # ------------------------------------------------------------------
    def _render_attack_flashback(self, slug: str, total_f: int, hit_f: int, boost: float,
                                 plate_roi: tuple, u: float, t: float,
                                 sx: float, sy: float, zp: float,
                                 is_elite: bool = False) -> np.ndarray:
        """
        Map normalized clip progress u in [0, 1] to live Godot Spine attack frame index so the
        EXACT contact frame `hit_f` freezes briefly (hitstop!) right across u = 0.50 (exact musical beat!).
        """
        if not is_elite:
            # 16 Normals (1 beat = 0.588s, 24 live frames, hit_f = 11):
            if u < 0.45:
                wu = (u / 0.45) ** 1.15
                f_idx = int(round(wu * (hit_f - 1)))
                zoom = 1.02 + 0.03 * wu
            elif u <= 0.54:
                # 3-frame HITSTOP right on attack impact!
                f_idx = hit_f
                zoom = 1.095 + zp
            else:
                fu = (u - 0.54) / 0.46
                f_idx = int(round(hit_f + fu * (total_f - 1 - hit_f)))
                zoom = 1.095 - 0.045 * ease_out_cubic(fu) + zp
            flash_dt = u - 0.46
            flash_amp = 0.16 if (0.0 <= flash_dt < 0.14) else 0.0
            flash_amt = flash_amp * ((1.0 - flash_dt / 0.14) ** 2.2) if flash_amp > 0 else 0.0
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
                # 4-frame dramatic HITSTOP right on elite impact!
                f_idx = hit_f
                zoom = 1.115 + zp
            else:
                fu = (u - 0.55) / 0.45
                f_idx = int(round(hit_f + (fu ** 0.92) * (total_f - 1 - hit_f)))
                zoom = 1.115 - 0.055 * ease_out_cubic(fu) + zp
            flash_dt = u - 0.48
            flash_amp = 0.24 if (0.0 <= flash_dt < 0.16) else 0.0
            flash_amt = flash_amp * ((1.0 - flash_dt / 0.16) ** 2.4) if flash_amp > 0 else 0.0

        raw = self.media.get_monster_frame(slug, f_idx, total_f, boost=boost)
        # Subtle framing push slightly toward right-center so the 4 heroes AND attacking monster stay heroically balanced
        frame = ken_burns(raw, zoom, pan_x=-14.0 * (zoom - 1.02) * 12.0, pan_y=12.0 * (u - 0.5),
                          shake_x=sx, shake_y=sy)
        if flash_amt > 0.008:
            frame = add_anamorphic_flash(
                frame, flash_amt,
                tint=(255.0, 232.0, 182.0) if is_elite else (255.0, 244.0, 218.0),
                cy_frac=0.56,
            )
        # Fast-cut corner nameplate
        pa = min(clamp01(u / 0.12), clamp01((1.0 - u) / 0.10))
        blit_roi(frame, plate_roi, dx=int((1.0 - clamp01(u / 0.14)) * -18), alpha=pa)
        return self._finish(frame, t, vig=0.28)

    # ------------------------------------------------------------------
    # Frame Dispatcher (Exact Beat-Locked Part 1 Timeline)
    # ------------------------------------------------------------------
    def render_frame(self, fi: int) -> np.ndarray:
        t = fi / FPS
        sx, sy, zp = impact_shake(t, self.shakes)

        # 1. OPENING TITLE CARD (0.000 -> 5.056s; slam right at T0 = 0.350s!)
        if t < T_TITLE_END:
            if t < T0:
                u0 = t / T0
                frame = ken_burns(self.bg_title, 1.18 - 0.06 * u0)
                frame = (frame.astype(np.float32) * (0.18 + 0.55 * (u0 ** 1.6))).astype(np.uint8)
                self.particles.draw(frame, t, intensity=0.40 * u0)
                return self._finish(frame, t, vig=0.52)
            tl = t - T0
            dur = T_TITLE_END - T0
            u = tl / dur
            frame = ken_burns(self.bg_title, 1.11 - 0.075 * ease_out_cubic(u) + zp, 0, -14 * u, sx, sy)
            self.particles.draw(frame, t, intensity=0.90)
            a_tit = min(ease_out_quart(tl / 0.30), smoothstep((dur - tl) / 0.34))
            blit_roi(frame, self.ov_title_slam, dx=int(sx * 0.4), dy=int(sy * 0.4), alpha=a_tit)
            if tl < 0.52:
                frame = add_anamorphic_flash(frame, (1.0 - tl / 0.52) ** 2.3 * 0.88, cy_frac=0.45)
            return self._finish(frame, t, vig=0.40)

        # 2. TOP-TO-BOTTOM LIVE ACT 3 MAP SCROLL (5.056 -> 12.115s)
        if t < T_MAP_END:
            tl = t - T_TITLE_END
            dur = T_MAP_END - T_TITLE_END
            u = tl / dur
            bg = ken_burns(self.bg_corridor_dark, 1.03 + 0.04 * u, -24 * u, 0)
            s_base = 960.0 / self.map_w
            y_top_c = (H * 0.5) / s_base
            y_bot_c = self.map_h - (H * 0.5) / s_base
            # STRICTLY TOP -> BOTTOM scroll (Twin Bosses at top -> Start at bottom!)
            sp = ease_in_out_cubic(min(1.0, u * 1.02))
            src_cy = y_top_c + (y_bot_c - y_top_c) * sp
            frame = self._sample_map_camera(bg, self.map_w * 0.5, src_cy, s_base, 84.0 + 480.0, H * 0.5)
            self.particles.draw(frame, t, intensity=0.44)
            ca = ease_out_cubic(tl / 0.44)  # stays cleanly visible right into Portal #1 handoff!
            blit_roi(frame, self.ov_map_card, dx=int((1.0 - ca) * 42), alpha=ca)
            if tl < 0.34:
                frame = add_anamorphic_flash(frame, (1.0 - tl / 0.34) ** 2.0 * 0.34)
            return self._finish(frame, t, vig=0.28)

        # 3. MAP PORTAL #1: map_monster -> 16 Normal/Weak Monsters (12.115 -> 13.585s)
        if t < T_PORTAL_MON_END:
            tl = t - T_MAP_END
            dur = T_PORTAL_MON_END - T_MAP_END
            preview = self.media.get_monster_frame(NORMAL_SHOTS[0][0], 0, 24, NORMAL_SHOTS[0][5])
            return self._render_map_portal("monster", tl, dur, t, preview, from_split_map=True)

        # 4. 16 NORMAL/WEAK LIVE MONSTER ATTACK-PEAK FLASHBACKS (13.585 -> 22.997s, 1 BEAT EACH!)
        if t < T_NORMALS_END:
            tl = t - T_PORTAL_MON_END
            idx = min(len(NORMAL_SHOTS) - 1, int(tl / BEAT))
            u = clamp01((tl - idx * BEAT) / BEAT)
            slug, _, _, _, _, boost = NORMAL_SHOTS[idx]
            return self._render_attack_flashback(
                slug, 24, 11, boost, self.normal_plates[idx], u, t, sx, sy, zp, is_elite=False,
            )

        # 5. MAP PORTAL #2: map_elite -> 6 Elites (22.997 -> 24.468s)
        if t < T_PORTAL_ELI_END:
            tl = t - T_NORMALS_END
            dur = T_PORTAL_ELI_END - T_NORMALS_END
            preview = self.media.get_monster_frame(ELITE_SHOTS[0][0], 0, 36, ELITE_SHOTS[0][5])
            return self._render_map_portal("elite", tl, dur, t, preview)

        # 6. 6 ELITE LIVE MONSTER ATTACK-PEAK FLASHBACKS (24.468 -> 31.526s, 2 BEATS EACH!)
        if t < T_ELITES_END:
            tl = t - T_PORTAL_ELI_END
            slot = 2.0 * BEAT
            idx = min(len(ELITE_SHOTS) - 1, int(tl / slot))
            u = clamp01((tl - idx * slot) / slot)
            slug, _, _, _, _, boost = ELITE_SHOTS[idx]
            return self._render_attack_flashback(
                slug, 36, 16, boost, self.elite_plates[idx], u, t, sx, sy, zp, is_elite=True,
            )

        # 7. MAP PORTAL #3: map_rest -> Top/Bottom Split-Screen Rest Sites (31.526 -> 32.997s)
        if t < T_PORTAL_RST_END:
            tl = t - T_ELITES_END
            dur = T_PORTAL_RST_END - T_ELITES_END
            if tl / dur >= 0.68:
                preview = self._render_rest_split_screen(0.0, T_REST_END - T_PORTAL_RST_END, t)
            else:
                preview = self.bg_corridor_dark
            return self._render_map_portal("rest", tl, dur, t, preview, split_horizontal_reveal=True)

        # 8. DUAL LIVE REST SITES TOP/BOTTOM SPLIT-SCREEN (32.997 -> 40.056s)
        if t < T_REST_END:
            return self._render_rest_split_screen(t - T_PORTAL_RST_END, T_REST_END - T_PORTAL_RST_END, t)

        # 9. MAP PORTAL #4: map_unknown -> 43 Events Shuffle + Wrap + Stamp (40.056 -> 41.526s)
        if t < T_PORTAL_EVT_END:
            tl = t - T_REST_END
            dur = T_PORTAL_EVT_END - T_REST_END
            return self._render_map_portal("unknown", tl, dur, t, self.bg_event_desk)

        # 10. 43 NEW EVENTS: L/R ACCELERATING SHUFFLE + PAPER PARCEL WRAP + 「43 个新事件」 STAMP!
        if t < T_EVENTS_END:
            return self._render_events_scene(t - T_PORTAL_EVT_END, t, sx, sy, zp)

        # 11. DEDICATED POTION DROP-BOUNCE-WAVE-GRID SHOWCASE (49.762 -> 57.997s)
        if t < T_POTIONS_END:
            tl = t - T_EVENTS_END
            dur = T_POTIONS_END - T_EVENTS_END
            frame = self._render_potion_scene(tl, dur, t, sx, sy)
            if tl < 0.28:
                # Smooth dark-gold crossfade out of the stamped event parcel!
                prev = self._render_events_scene(T_EVENTS_END - T_PORTAL_EVT_END - 0.01, t, 0, 0, 0)
                a = smoothstep(tl / 0.28)
                frame = cv2.addWeighted(prev, 1.0 - a, frame, a, 0)
            return frame

        # 12. CLEAN PART 1 ENDING / BOSS HANDOFF (57.997 -> 62.000s)
        tl = t - T_POTIONS_END
        dur = DURATION_SEC - T_POTIONS_END
        u = clamp01(tl / dur)
        frame = ken_burns(self.bg_title, 1.07 - 0.04 * smoothstep(u), 0, 10 * u)
        self.particles.draw(frame, t, intensity=0.72)
        ha = ease_out_cubic(tl / 0.45)
        blit_roi(frame, self.ov_end_handoff, alpha=ha)
        if tl < 0.35:
            prev_p = self._render_potion_scene(T_POTIONS_END - T_EVENTS_END - 0.01, T_POTIONS_END - T_EVENTS_END, t, 0, 0)
            a = smoothstep(tl / 0.35)
            frame = cv2.addWeighted(prev_p, 1.0 - a, frame, a, 0)
        frame = self._finish(frame, t, vig=0.42)
        if tl >= dur - 1.35:
            fade = 1.0 - smootherstep((tl - (dur - 1.35)) / 1.30)
            frame = (frame.astype(np.float32) * fade).astype(np.uint8)
        return frame

    def _finish(self, frame: np.ndarray, t: float, vig: float = 0.34) -> np.ndarray:
        if vig <= 0.01:
            return frame
        f = frame.astype(np.float32)
        if abs(vig - 0.36) < 0.02:
            f *= self.vig
        else:
            f *= (1.0 - (1.0 - self.vig) * (vig / 0.36))
        return np.clip(f, 0, 255).astype(np.uint8)


# ---------------------------------------------------------------------------
# Keyframe QA Sheet Mode & Final BT.709 CRF-15 60fps Encoder
# ---------------------------------------------------------------------------
def render_keyframe_sheets(renderer: Part1TrailerRenderer, out_dir: Path) -> None:
    out_dir.mkdir(parents=True, exist_ok=True)
    times = [
        # Title & Map (top -> bottom!)
        0.55, 2.60, 5.50, 8.60, 11.80,
        # Portal #1 & Normal monster hit peaks
        12.45, 13.00, 13.38,
        T_PORTAL_MON_END + 0.5 * BEAT,   # stained_glass_sparrows hit
        T_PORTAL_MON_END + 2.5 * BEAT,   # arsonist hit
        T_PORTAL_MON_END + 9.5 * BEAT,   # misprint_type_imps hit
        T_PORTAL_MON_END + 10.5 * BEAT,  # ticket_inspector hit
        T_PORTAL_MON_END + 14.5 * BEAT,  # hanging_worms hit
        # Portal #2 & Elite monster hit peaks
        23.85,
        T_PORTAL_ELI_END + 1.0 * BEAT,   # eclipse_devourer hit
        T_PORTAL_ELI_END + 3.0 * BEAT,   # greedy_tome hit
        T_PORTAL_ELI_END + 5.0 * BEAT,   # vakuu_remnant hit
        T_PORTAL_ELI_END + 7.0 * BEAT,   # brake_fiend hit
        T_PORTAL_ELI_END + 9.0 * BEAT,   # coalbelly_furnace hit
        T_PORTAL_ELI_END + 11.0 * BEAT,  # corsair_galleon hit
        # Portal #3 & Dual Live Rest Sites top/bottom split-screen
        32.38, 32.82, 36.20,
        # Portal #4 & 43 Events L/R shuffle -> parcel wrap -> stamp slam!
        40.92,
        T_PORTAL_EVT_END + 0.32,
        T_PORTAL_EVT_END + 1.18,
        T_PORTAL_EVT_END + 3.10,
        T_PORTAL_EVT_END + 4.35,
        T_PORTAL_EVT_END + 4.95,
        T_PORTAL_EVT_END + 5.48,
        T_PORTAL_EVT_END + 5.92,
        T_PORTAL_EVT_END + 6.14,
        T_PORTAL_EVT_END + 7.20,
        # Potions hero drop -> bounce -> wave -> grid + tooltips!
        T_EVENTS_END + 0.36,
        T_EVENTS_END + 1.65,
        T_EVENTS_END + 3.20,
        T_EVENTS_END + 4.80,
        T_EVENTS_END + 6.80,
        # Ending handoff
        59.40,
        61.20,
    ]
    cw, ch = 480, 270
    for si, chunk in enumerate((times[:20], times[20:])):
        rows = math.ceil(len(chunk) / 4)
        canvas = Image.new("RGB", (cw * 4, ch * rows), (8, 8, 12))
        d = ImageDraw.Draw(canvas)
        for i, ts in enumerate(chunk):
            fr = renderer.render_frame(min(N_FRAMES - 1, int(round(ts * FPS))))
            canvas.paste(Image.fromarray(fr).resize((cw, ch), Image.Resampling.LANCZOS), ((i % 4) * cw, (i // 4) * ch))
            d.rectangle([(i % 4) * cw, (i // 4) * ch, (i % 4) * cw + 102, (i // 4) * ch + 21], fill=(0, 0, 0))
            d.text(((i % 4) * cw + 6, (i // 4) * ch + 4), f"t={ts:6.2f}s", fill=(255, 224, 120))
        sp = out_dir / f"p1_qa_sheet_{si + 1}.png"
        canvas.save(sp)
        print(f"Saved {sp} ({sp.stat().st_size / 1048576:.2f} MiB)")

    # Save full-res 1920x1080 hero stills for razor-sharp visual & typography audit!
    heroes = [
        ("p1_qa_title_1080p", 2.20),
        ("p1_qa_map_top_1080p", 5.55),
        ("p1_qa_portal_elite_1080p", 23.85),
        ("p1_qa_rest_split_1080p", 36.20),
        ("p1_qa_events_shuffle_1080p", T_PORTAL_EVT_END + 1.25),
        ("p1_qa_events_wrap_1080p", T_PORTAL_EVT_END + 5.48),
        ("p1_qa_events_stamp_1080p", T_PORTAL_EVT_END + 6.90),
        ("p1_qa_potions_1080p", T_EVENTS_END + 6.80),
    ]
    for tag, ts in heroes:
        fr = renderer.render_frame(min(N_FRAMES - 1, int(round(ts * FPS))))
        Image.fromarray(fr).save(out_dir / f"{tag}.png")
        print(f"Saved {tag}.png")


def encode_full_video(renderer: Part1TrailerRenderer, audio_wav: Path, out_mp4: Path,
                      crf: int = 15, preset: str = "medium") -> None:
    if not audio_wav.is_file():
        raise FileNotFoundError(f"Master audio WAV missing: {audio_wav}")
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
        "-t", f"{DURATION_SEC:.3f}",
        str(out_mp4),
    ]
    print(f"Encoding Part 1 -> {out_mp4} ({N_FRAMES} frames @ {FPS} fps, CRF {crf}, {preset})...", flush=True)
    proc = subprocess.Popen(cmd, stdin=subprocess.PIPE)
    assert proc.stdin is not None
    t0 = time.perf_counter()
    try:
        for fi in range(N_FRAMES):
            proc.stdin.write(renderer.render_frame(fi).tobytes())
            if (fi + 1) % 300 == 0 or fi + 1 == N_FRAMES:
                el = time.perf_counter() - t0
                fps_now = (fi + 1) / max(1e-6, el)
                eta = (N_FRAMES - fi - 1) / max(1e-6, fps_now)
                print(f"  [{fi + 1:4d}/{N_FRAMES}] {100*(fi+1)/N_FRAMES:5.1f}%  "
                      f"elapsed={el:6.1f}s  speed={fps_now:5.1f} fps  eta={eta:5.1f}s", flush=True)
    finally:
        proc.stdin.close()
    rc = proc.wait()
    if rc != 0:
        raise RuntimeError(f"FFmpeg exited with code {rc}")
    el = time.perf_counter() - t0
    print(f"ENCODE COMPLETE in {el:.1f}s! Size: {out_mp4.stat().st_size / 1048576:.2f} MiB", flush=True)


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--repo", default=r"d:\Things\Things-Workspace\STS2_Things")
    ap.add_argument("--audio", default=r"d:\Things\Things-Workspace\STS2_Things\build\trailer\v3_trailer_part1_audio_master.wav")
    ap.add_argument("--out", default=r"d:\Things\Things-Workspace\STS2_Things\build\trailer\sts2_things_v3_0_0_trailer_part1_1080p60.mp4")
    ap.add_argument("--qa-dir", default=r"C:\Users\adner\.gemini\antigravity\brain\0cf8d1d9-e8df-459e-8241-4259b29237be\scratch")
    ap.add_argument("--preview-keyframes", action="store_true")
    ap.add_argument("--crf", type=int, default=15)
    ap.add_argument("--preset", default="medium")
    args = ap.parse_args()

    renderer = Part1TrailerRenderer(Path(args.repo))
    try:
        if args.preview_keyframes:
            render_keyframe_sheets(renderer, Path(args.qa_dir))
        else:
            encode_full_video(renderer, Path(args.audio), Path(args.out), crf=args.crf, preset=args.preset)
    finally:
        renderer.media.close()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
