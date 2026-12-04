import shutil
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

RENDER_DIR = Path(r"D:\Things\Things-Workspace\STS2_Things\build\probe-runs\quest-series-native-render")
ARCHIVE_DIR = Path(r"D:\Things\Things-Workspace\STS2_Things\source_assets\events_quests_20261202\native_godot_series")
STAGE_DIR = Path(r"C:\Users\adner\.gemini\antigravity\brain\3478b739-be95-4b23-b142-b8a819ed1ed5\quest_series_showcase")

BG_COLOR = (17, 21, 30)
PANEL_BG = (24, 29, 41)
BORDER_COL = (62, 74, 98)
GOLD = (245, 206, 112)
SUB_TEXT = (176, 188, 210)
ARROW_COL = (232, 188, 92)


def load_font(size: int, bold: bool = False):
    candidates = [
        r"C:\Windows\Fonts\msyhbd.ttc" if bold else r"C:\Windows\Fonts\msyh.ttc",
        r"C:\Windows\Fonts\simhei.ttf",
        r"C:\Windows\Fonts\arial.ttf",
    ]
    for c in candidates:
        if Path(c).is_file():
            try:
                return ImageFont.truetype(c, size)
            except Exception:
                pass
    return ImageFont.load_default()


FONT_TITLE = load_font(34, bold=True)
FONT_SUB = load_font(20, bold=False)
FONT_TAG = load_font(22, bold=True)


def fit_in_box(im: Image.Image, max_w: int, max_h: int) -> Image.Image:
    s = min(max_w / im.width, max_h / im.height)
    return im.resize((int(round(im.width * s)), int(round(im.height * s))), Image.Resampling.LANCZOS)


def draw_panel(canvas: Image.Image, draw: ImageDraw.ImageDraw, x: int, y: int, w: int, h: int, label: str, img_path: Path):
    # Outer framed card
    draw.rounded_rectangle((x, y, x + w, y + h), radius=12, fill=PANEL_BG, outline=BORDER_COL, width=2)
    header_h = 42
    draw.text((x + 16, y + 8), label, fill=GOLD, font=FONT_TAG)
    draw.line((x + 12, y + header_h, x + w - 12, y + header_h), fill=(45, 54, 74), width=1)

    pad = 12
    im = Image.open(img_path).convert("RGB")
    fitted = fit_in_box(im, w - pad * 2, h - header_h - pad * 2)
    px = x + (w - fitted.width) // 2
    py = y + header_h + pad + (h - header_h - pad * 2 - fitted.height) // 2
    canvas.paste(fitted, (px, py))


def draw_right_arrow(draw: ImageDraw.ImageDraw, x0: int, x1: int, cy: int):
    draw.line((x0 + 6, cy, x1 - 14, cy), fill=ARROW_COL, width=5)
    draw.polygon([(x1 - 4, cy), (x1 - 20, cy - 11), (x1 - 20, cy + 11)], fill=ARROW_COL)


def make_header(w: int, h: int, title: str, subtitle: str) -> tuple[Image.Image, ImageDraw.ImageDraw, int]:
    im = Image.new("RGB", (w, h), BG_COLOR)
    d = ImageDraw.Draw(im)
    d.text((34, 22), title, fill=GOLD, font=FONT_TITLE)
    d.text((34, 68), subtitle, fill=SUB_TEXT, font=FONT_SUB)
    d.line((34, 104, w - 34, 104), fill=(56, 66, 90), width=2)
    return im, d, 122


def build_series_1():
    """悬赏通缉令: Event -> Quest Card -> Map Elite Marker & Reward"""
    W, H = 1920, 760
    im, d, top = make_header(
        W, H,
        "长线任务 1 · 悬赏通缉令（全 6 幕通用）",
        "流程：撕下通缉令 → 获得任务牌「悬赏令」并标记地图精英 → 狂化 +20% 生命/+2 力量 → 击杀得 150 金币 + 1 件稀有遗物（跨幕延续）"
    )
    ph = H - top - 28
    p1_w, p2_w, p3_w = 790, 390, 610
    gap = 34
    x1 = 34
    x2 = x1 + p1_w + gap
    x3 = x2 + p2_w + gap
    draw_panel(im, d, x1, top, p1_w, ph, "① 事件遭遇 · 悬赏通缉令", RENDER_DIR / "quest-event-things_bounty_poster-zhs.png")
    draw_right_arrow(d, x1 + p1_w + 4, x2 - 4, top + ph // 2)
    draw_panel(im, d, x2, top, p2_w, ph, "② 原生任务牌 · 悬赏令", RENDER_DIR / "quest-card-bounty_notice-zhs.png")
    draw_right_arrow(d, x2 + p2_w + 4, x3 - 4, top + ph // 2)
    draw_panel(im, d, x3, top, p3_w, ph, "③ 地图精英原生任务标与赏金结算", RENDER_DIR / "quest-map-bounty_elite-zhs.png")
    return im


def build_series_2():
    """未寄出的挂号信: Train Event -> Quest Card -> Map Shop Marker (120G + 7折)"""
    W, H = 1920, 760
    im, d, top = make_header(
        W, H,
        "长线任务 2 · 未寄出的挂号信（征程火车专属 · 第 6 个火车事件）",
        "流程：代为投递 → 获得任务牌「加急挂号信」并标记前方商店 → 进店立领 120 金币 + 本场商店全场 7 折（或拆信直接换 2 瓶原版污浊药水）"
    )
    ph = H - top - 28
    p1_w, p2_w, p3_w = 790, 390, 610
    gap = 34
    x1 = 34
    x2 = x1 + p1_w + gap
    x3 = x2 + p2_w + gap
    draw_panel(im, d, x1, top, p1_w, ph, "① 火车事件 · 未寄出的挂号信", RENDER_DIR / "quest-event-things_registered_mail-zhs.png")
    draw_right_arrow(d, x1 + p1_w + 4, x2 - 4, top + ph // 2)
    draw_panel(im, d, x2, top, p2_w, ph, "② 原生任务牌 · 加急挂号信", RENDER_DIR / "quest-card-express_mail-zhs.png")
    draw_right_arrow(d, x2 + p2_w + 4, x3 - 4, top + ph // 2)
    draw_panel(im, d, x3, top, p3_w, ph, "③ 地图商店原生任务标 · 120G + 7 折", RENDER_DIR / "quest-map-mail_merchant-zhs.png")
    return im


def build_series_3():
    """未冷的星坯: Event + Quest Card -> RestSite 「铸星」 -> 3-Choice Star Relics"""
    W, H = 1920, 1260
    im, d, top = make_header(
        W, H,
        "长线任务 3 · 未冷的星坯（全 6 幕通用）",
        "流程：带走星坯 → 获得任务牌「未冷的星坯」→ 休息处解锁专属选项「铸星」→ 原生遗物三选一（星坯剑 / 星坯盾 / 星坯镜）"
    )
    row1_h = 590
    row2_h = H - top - row1_h - 46
    # Row 1: Event (left) + Card (right)
    p1_w, p2_w = 1320, 498
    gap = 34
    x1, x2 = 34, 34 + p1_w + gap
    draw_panel(im, d, x1, top, p1_w, row1_h, "① 事件遭遇 · 未冷的星坯", RENDER_DIR / "quest-event-things_star_blank-zhs.png")
    draw_right_arrow(d, x1 + p1_w + 4, x2 - 4, top + row1_h // 2)
    draw_panel(im, d, x2, top, p2_w, row1_h, "② 原生任务牌 · 未冷的星坯", RENDER_DIR / "quest-card-star_blank-zhs.png")

    # Row 2: RestSite button bar (left) + 3-choice relics (right)
    y2 = top + row1_h + 22
    p3_w, p4_w = 820, 998
    x3, x4 = 34, 34 + p3_w + gap
    draw_panel(im, d, x3, y2, p3_w, row2_h, "③ 休息处专属选项 · 「铸星」（原生 NRestSiteButton）", RENDER_DIR / "quest-rest-forge_star-zhs.png")
    draw_right_arrow(d, x3 + p3_w + 4, x4 - 4, y2 + row2_h // 2)
    draw_panel(im, d, x4, y2, p4_w, row2_h, "④ 铸星三选一星坯遗物（星坯剑 / 星坯盾 / 星坯镜）", RENDER_DIR / "quest-payoff-star_3choice-zhs.png")
    return im


def build_series_4():
    """发条机械雀: Event + Quest Card -> Rest1 组装上弦 -> Rest2 超频改弦 -> Relic Evolution"""
    W, H = 1920, 1620
    im, d, top = make_header(
        W, H,
        "长线任务 4 · 发条机械雀（全 6 幕通用 · 双阶段养成进化）",
        "流程：带走发条雀 → 任务牌「停摆的机械雀」→ 一阶休息处「组装上弦」得「发条机械雀」→ 二阶休息处「超频改弦」进化为「超频机械雀」"
    )
    row1_h = 540
    row2_h = 410
    row3_h = H - top - row1_h - row2_h - 68
    gap = 34

    # Row 1: Event + Card
    p1_w, p2_w = 1320, 498
    x1, x2 = 34, 34 + p1_w + gap
    draw_panel(im, d, x1, top, p1_w, row1_h, "① 事件遭遇 · 发条机械雀", RENDER_DIR / "quest-event-things_clockwork_finch_event-zhs.png")
    draw_right_arrow(d, x1 + p1_w + 4, x2 - 4, top + row1_h // 2)
    draw_panel(im, d, x2, top, p2_w, row1_h, "② 原生任务牌 · 停摆的机械雀", RENDER_DIR / "quest-card-broken_finch-zhs.png")

    # Row 2: Stage 1 RestSite + Stage 2 RestSite
    y2 = top + row1_h + 20
    half_w = (W - 68 - gap) // 2
    draw_panel(im, d, 34, y2, half_w, row2_h, "③ 一阶休息处 · 「组装上弦」（原生 NRestSiteButton）", RENDER_DIR / "quest-rest-wind_finch-zhs.png")
    draw_right_arrow(d, 34 + half_w + 4, 34 + half_w + gap - 4, y2 + row2_h // 2)
    draw_panel(im, d, 34 + half_w + gap, y2, half_w, row2_h, "④ 二阶休息处 · 「超频改弦」（原生 NRestSiteButton）", RENDER_DIR / "quest-rest-overclock_finch-zhs.png")

    # Row 3: Evolution comparison board (centered wide)
    y3 = y2 + row2_h + 20
    draw_panel(im, d, 34, y3, W - 68, row3_h, "⑤ 遗物双阶段进化对比 · 发条机械雀 → 超频机械雀", RENDER_DIR / "quest-payoff-finch_evo-zhs.png")
    return im


def build_series_5():
    """错印的集章册: Journey Event + Card 0/3 + Card 2/3 -> 3-Node Stamp Triad -> Gilded Pass"""
    W, H = 1920, 1280
    im, d, top = make_header(
        W, H,
        "长线任务 5 · 错印的集章册（征程专属 · 非荣耀事件）",
        "流程：接下集章册 → 任务牌实时追踪三章进度 (0/3 → 2/3 → 3/3) → 集齐兑换「金边通票」（致死保 1 血 + 得 300G + 全部金币 10:1 换血）"
    )
    row1_h = 560
    row2_h = H - top - row1_h - 46
    gap = 28

    # Row 1: Event + Card 0/3 + Card 2/3
    p1_w, p2_w, p3_w = 1040, 378, 378
    x1 = 34
    x2 = x1 + p1_w + gap
    x3 = x2 + p2_w + gap
    draw_panel(im, d, x1, top, p1_w, row1_h, "① 征程事件 · 错印的集章册", RENDER_DIR / "quest-event-things_stamp_book_event-zhs.png")
    draw_right_arrow(d, x1 + p1_w + 2, x2 - 2, top + row1_h // 2)
    draw_panel(im, d, x2, top, p2_w, row1_h, "② 任务牌初始（0/3）", RENDER_DIR / "quest-card-stamp_book_0of3-zhs.png")
    draw_right_arrow(d, x2 + p2_w + 2, x3 - 2, top + row1_h // 2)
    draw_panel(im, d, x3, top, p3_w, row1_h, "③ 任务牌进度（2/3）", RENDER_DIR / "quest-card-stamp_book_2of3-zhs.png")

    # Row 2: Stamp Triad Map + Gilded Pass Payoff
    y2 = top + row1_h + 22
    p4_w, p5_w = 880, 944
    x4, x5 = 34, 34 + p4_w + gap
    draw_panel(im, d, x4, y2, p4_w, row2_h, "④ 三类地图节点实时集章路径", RENDER_DIR / "quest-map-stamp_triad-zhs.png")
    draw_right_arrow(d, x4 + p4_w + 2, x5 - 2, y2 + row2_h // 2)
    draw_panel(im, d, x5, y2, p5_w, row2_h, "⑤ 3/3 兑换遗物 · 「金边通票」致死换血状态对比", RENDER_DIR / "quest-payoff-gilded_pass-zhs.png")
    return im


def main():
    ARCHIVE_DIR.mkdir(parents=True, exist_ok=True)
    STAGE_DIR.mkdir(parents=True, exist_ok=True)

    # Copy all 26 native Godot PNGs to both archive & artifact showcase dir
    pngs = sorted(RENDER_DIR.glob("*.png"))
    for p in pngs:
        shutil.copy2(p, ARCHIVE_DIR / p.name)
        shutil.copy2(p, STAGE_DIR / p.name)
    print(f"Copied {len(pngs)} native PNGs to archive and showcase dir.")

    builders = [
        ("series_1_bounty_poster.jpg", build_series_1),
        ("series_2_registered_mail.jpg", build_series_2),
        ("series_3_star_blank.jpg", build_series_3),
        ("series_4_clockwork_finch.jpg", build_series_4),
        ("series_5_stamp_book.jpg", build_series_5),
    ]
    for fname, fn in builders:
        board = fn()
        board.save(ARCHIVE_DIR / fname, quality=92)
        board.save(STAGE_DIR / fname, quality=92)
        print(f"Built storyboard {fname}: {board.size}")

    # Also copy our 2 blind-comparison sheets into showcase dir for reference
    for extra in ("v2_cards_vs_vanilla.jpg", "v2_rest_vs_vanilla.png"):
        ep = ARCHIVE_DIR.parent / "previews" / extra
        if ep.is_file():
            shutil.copy2(ep, STAGE_DIR / extra)


if __name__ == "__main__":
    main()
