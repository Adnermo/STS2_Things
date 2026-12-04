#!/usr/bin/env python3
"""Pack native Godot 4.5.1 Journey Corridor SpineSprite frame sequences into smooth GIFs + static keyframe sheet."""
from __future__ import annotations

import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont


def load_font(size: int) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    for candidate in (
        r"C:\Windows\Fonts\msyhbd.ttc",
        r"C:\Windows\Fonts\msyh.ttc",
        r"C:\Windows\Fonts\simhei.ttf",
    ):
        if Path(candidate).is_file():
            return ImageFont.truetype(candidate, size=size)
    return ImageFont.load_default()


def save_gif(
    files: list[Path],
    out_gif: Path,
    *,
    fps: int = 20,
    max_w: int = 860,
    crop_box: tuple[int, int, int, int] | None = None,
    banner: str | None = None,
) -> list[Image.Image]:
    if not files:
        raise RuntimeError(f"No frames for {out_gif}")
    frames_rgb: list[Image.Image] = []
    font = load_font(20) if banner else None

    for p in files:
        im = Image.open(p).convert("RGB")
        if crop_box is not None:
            im = im.crop(crop_box)
        if im.width > max_w:
            nh = max(1, round(im.height * (max_w / im.width)))
            im = im.resize((max_w, nh), Image.Resampling.LANCZOS)
        if banner and font is not None:
            dr = ImageDraw.Draw(im, "RGBA")
            dr.rectangle([10, 10, min(im.width - 10, 440), 42], fill=(14, 16, 22, 168))
            dr.text((20, 14), banner, fill=(245, 236, 214), font=font)
        frames_rgb.append(im)

    # Global adaptive 256-color palette sampled evenly across the entire clip (handles Day<->Night transitions cleanly!)
    sample_count = min(12, len(frames_rgb))
    step = max(1, len(frames_rgb) // sample_count)
    picks = [frames_rgb[min(len(frames_rgb) - 1, i * step)] for i in range(sample_count)]
    strip = Image.new("RGB", (frames_rgb[0].width, frames_rgb[0].height * len(picks)))
    for i, f in enumerate(picks):
        strip.paste(f, (0, i * frames_rgb[0].height))
    palette_img = strip.quantize(colors=256, method=Image.Quantize.MEDIANCUT)

    pal_frames = [f.quantize(palette=palette_img, dither=Image.Dither.NONE) for f in frames_rgb]
    out_gif.parent.mkdir(parents=True, exist_ok=True)
    pal_frames[0].save(
        out_gif,
        save_all=True,
        append_images=pal_frames[1:],
        duration=round(1000 / fps),
        loop=0,
        optimize=True,
    )
    print(f"Wrote {out_gif} ({len(pal_frames)} frames, {frames_rgb[0].size}, {out_gif.stat().st_size / 1024:.0f} KB)")
    return frames_rgb


def main() -> None:
    if len(sys.argv) < 3:
        raise SystemExit("Usage: pack_monster_gifs.py <frames_root> <out_dir> [only]")
    frames_root = Path(sys.argv[1])
    out_dir = Path(sys.argv[2])
    only = sys.argv[3].lower() if len(sys.argv) >= 4 else "all"
    out_dir.mkdir(parents=True, exist_ok=True)

    if only == "snuffer":
        snuffer_files = sorted((frames_root / "seq_lantern_snuffer").glob("f_*.png"))
        snuffer_full = save_gif(
            snuffer_files,
            out_dir / "lantern_snuffer_corridor.gif",
            fps=20,
            max_w=864,
            crop_box=(160, 110, 1860, 1010),
        )
        # Close-up centered on Lantern Snuffer at (1380, 755)
        save_gif(
            snuffer_files,
            out_dir / "lantern_snuffer_closeup.gif",
            fps=20,
            max_w=640,
            crop_box=(880, 320, 1680, 860),
        )

        font = load_font(18)
        cw, ch = 480, 254
        board = Image.new("RGB", (cw * 3 + 48, (ch + 38) * 2 + 32), (18, 20, 28))
        dr = ImageDraw.Draw(board)
        picks = [
            (snuffer_full, 4,   "1. 黄昏进场 · 三组壁灯全亮 / 构装体三足待机"),
            (snuffer_full, 30,  "2. 初更熄灯 · 鹅颈铜罩扣烟 + 右壁灯永久熄灭(2/3)"),
            (snuffer_full, 68,  "3. 二更熄灯 · 中壁灯熄灭(1/3) + 长廊转入星夜"),
            (snuffer_full, 124, "4. 三更灭尽(0/3) · 漆黑扑袭二连剪击"),
            (snuffer_full, 150, "5. 破晓目眩 · 金光破晓(壁灯永不复燃) + 铜罩遮眼"),
            (snuffer_full, 215, "6. 畏光守御与阵亡 · 三足崩塌伏地熄目"),
        ]
        for idx, (seq, fi, label) in enumerate(picks):
            frame = seq[min(len(seq) - 1, fi)].resize((cw, ch), Image.Resampling.LANCZOS)
            gx = 12 + (idx % 3) * (cw + 12)
            gy = 12 + (idx // 3) * (ch + 38)
            board.paste(frame, (gx, gy))
            dr.text((gx + 6, gy + ch + 8), label, fill=(238, 232, 215), font=font)

        board_path = out_dir / "lantern_snuffer_keyframes_audit.jpg"
        board.save(board_path, quality=93)
        print(f"Wrote {board_path}")
        return

    if only == "eclipse":
        eclipse_files = sorted((frames_root / "seq_eclipse_devourer").glob("f_*.png"))
        eclipse_full = save_gif(
            eclipse_files,
            out_dir / "eclipse_devourer_corridor.gif",
            fps=20,
            max_w=864,
            crop_box=(160, 80, 1860, 1000),
        )
        # Close-up centered on colossal hovering Eclipse Devourer at (1380, 755)
        save_gif(
            eclipse_files,
            out_dir / "eclipse_devourer_closeup.gif",
            fps=20,
            max_w=680,
            crop_box=(820, 95, 1820, 845),
        )
        # Pure seamless 2-cycle V5 2.5D dorsal/ventral wingbeat loop closeup (f=0..51 = 2 x 1.30s!)
        save_gif(
            eclipse_files[:52],
            out_dir / "eclipse_devourer_flap_loop.gif",
            fps=20,
            max_w=680,
            crop_box=(820, 95, 1820, 845),
        )

        font = load_font(18)
        cw, ch = 480, 259
        board = Image.new("RGB", (cw * 3 + 48, (ch + 38) * 2 + 32), (18, 20, 28))
        dr = ImageDraw.Draw(board)
        picks = [
            (eclipse_full, 10,  "1. 白昼双翼满展 · 远近翼对称V型上举扇开 (UP)"),
            (eclipse_full, 19,  "2. 白昼双翼深扑 · 远近翼同步翻面→对称下掠 (DOWN)"),
            (eclipse_full, 63,  "3. 初蚀啄日 · 双翼重扑腾空 + S颈甩咬(38%)"),
            (eclipse_full, 121, "4. 吞日蓄势 · 双翼背羽暗幔裹胸 → 全食降临"),
            (eclipse_full, 164, "5. 黑日双蚀·二击 · 远翼高张+近翼压顶重扇(100%)"),
            (eclipse_full, 201, "6. 倾吐余晖 · 展翼制动吐回烈日(0%)与阵亡坠落"),
        ]
        for idx, (seq, fi, label) in enumerate(picks):
            frame = seq[min(len(seq) - 1, fi)].resize((cw, ch), Image.Resampling.LANCZOS)
            gx = 12 + (idx % 3) * (cw + 12)
            gy = 12 + (idx // 3) * (ch + 38)
            board.paste(frame, (gx, gy))
            dr.text((gx + 6, gy + ch + 8), label, fill=(238, 232, 215), font=font)

        board_path = out_dir / "eclipse_devourer_keyframes_audit.jpg"
        board.save(board_path, quality=93)
        print(f"Wrote {board_path}")
        return

    if only == "pocketwatch":
        watch_files = sorted((frames_root / "seq_timewarp_pocketwatch").glob("f_*.png"))
        watch_full = save_gif(
            watch_files,
            out_dir / "timewarp_pocketwatch_corridor.gif",
            fps=20,
            max_w=864,
            crop_box=(160, 100, 1860, 1010),
        )
        save_gif(
            watch_files,
            out_dir / "timewarp_pocketwatch_closeup.gif",
            fps=20,
            max_w=680,
            crop_box=(860, 175, 1800, 880),
        )
        # Summon crown-press lid pop-open (f=0..17) + complete 2.00s idle_loop tick-tock closeup (f=18..57)
        save_gif(
            watch_files[:58],
            out_dir / "timewarp_pocketwatch_idle_closeup.gif",
            fps=20,
            max_w=680,
            crop_box=(860, 175, 1800, 880),
        )

        font = load_font(18)
        cw, ch = 480, 257
        board = Image.new("RGB", (cw * 3 + 48, (ch + 38) * 2 + 32), (18, 20, 28))
        dr = ImageDraw.Draw(board)
        picks = [
            (watch_full, 16,  "1. 00:00 弹盖苏醒 · 压冠开盖现表盘 + 午夜待机"),
            (watch_full, 78,  "2. 06:00 晨曦破晓 · 滴答回响三击扣盖 + 实时走针"),
            (watch_full, 100, "3. 12:00 正午天光 · 护甲合盖弹开 + 时间涟漪震波"),
            (watch_full, 128, "4. 18:00 绯红黄昏 · 重锤压秒月牙摆锤斜劈"),
            (watch_full, 173, "5. 24:00 午夜钟鸣 · 满1天弹盖狂旋 + 双重冲击波"),
            (watch_full, 254, "6. 阵亡停摆 · 发条断裂落地 + 铜盖倾覆合拢"),
        ]
        for idx, (seq, fi, label) in enumerate(picks):
            frame = seq[min(len(seq) - 1, fi)].resize((cw, ch), Image.Resampling.LANCZOS)
            gx = 12 + (idx % 3) * (cw + 12)
            gy = 12 + (idx // 3) * (ch + 38)
            board.paste(frame, (gx, gy))
            dr.text((gx + 6, gy + ch + 8), label, fill=(238, 232, 215), font=font)

        board_path = out_dir / "timewarp_pocketwatch_keyframes_audit.jpg"
        board.save(board_path, quality=93)
        print(f"Wrote {board_path}")
        return

    if only == "vakuu_library":
        vakuu_files = sorted((frames_root / "seq_vakuu_library").glob("f_*.png"))
        vakuu_full = save_gif(
            vakuu_files,
            out_dir / "vakuu_library_battle.gif",
            fps=20,
            max_w=864,
            crop_box=(100, 40, 1860, 1020),
        )
        save_gif(
            vakuu_files,
            out_dir / "vakuu_library_closeup.gif",
            fps=20,
            max_w=680,
            crop_box=(820, 210, 1660, 860),
        )

        # Save annotated 4P UI Safe-Zone audit image (End Turn rect, HP ceiling y=840, hand-card top y=860)
        ui4_path = frames_root / "vakuu_library_4p_ui.png"
        clean4_path = frames_root / "vakuu_library_4p.png"
        clean1_path = frames_root / "vakuu_library_1p_ui.png"
        if ui4_path.exists():
            im4 = Image.open(ui4_path).convert("RGB")
            dr4 = ImageDraw.Draw(im4)
            f4 = load_font(22)
            # HP bar ceiling y=840 (yellow dashed), Hand-card safe top y=860 (cyan), End Turn [1586,827,256,128] (red)
            for x in range(0, 1920, 24):
                dr4.line([(x, 840), (min(1919, x + 14), 840)], fill=(255, 225, 80), width=2)
                dr4.line([(x, 860), (min(1919, x + 14), 860)], fill=(80, 235, 255), width=2)
            dr4.rectangle([(1586, 827), (1586 + 256, 827 + 128)], outline=(255, 72, 72), width=4)
            dr4.text((1594, 834), "End Turn [1586,827]", fill=(255, 110, 110), font=f4)
            dr4.text((18, 812), "HP Bar Ceiling y=840", fill=(255, 225, 80), font=f4)
            dr4.text((18, 866), "Hand Cards Top y=860", fill=(80, 235, 255), font=f4)
            im4.save(out_dir / "vakuu_library_4p_safezone.jpg", quality=93)
            print(f"Wrote {out_dir / 'vakuu_library_4p_safezone.jpg'}")

        if clean1_path.exists():
            Image.open(clean1_path).convert("RGB").save(out_dir / "vakuu_library_1p.jpg", quality=93)
        if clean4_path.exists():
            Image.open(clean4_path).convert("RGB").save(out_dir / "vakuu_library_4p.jpg", quality=93)

        # 3x2 Keyframe Showcase Board
        font = load_font(18)
        cw, ch = 480, 267
        board = Image.new("RGB", (cw * 3 + 48, (ch + 38) * 2 + 32), (24, 18, 16))
        dr = ImageDraw.Draw(board)
        im_4p_full = Image.open(clean4_path).convert("RGB").crop((100, 40, 1860, 1020)) if clean4_path.exists() else vakuu_full[20]
        picks = [
            (vakuu_full[28], "1. 1P 图书馆圆台待机 · 回转书架与落页天光"),
            (im_4p_full,     "2. 4P 四鬼手同台阵型 · 共享圆台光影与落地影"),
            (vakuu_full[50], "3. 抽牌编排 (plan_card) · 指间三色尖塔卡组"),
            (vakuu_full[75], "4. 挥掌甩牌斩击 (attack) · 魔烟扫掠命中"),
            (vakuu_full[104],"5. 深抽蓄力 / 厚堆筑壁 (power_up)"),
            (vakuu_full[130],"6. 恶魔低语施咒 (cast) · 牌堆紫焰咒文"),
        ]
        for idx, (frame, label) in enumerate(picks):
            tile = frame.resize((cw, ch), Image.Resampling.LANCZOS)
            gx = 12 + (idx % 3) * (cw + 12)
            gy = 12 + (idx // 3) * (ch + 38)
            board.paste(tile, (gx, gy))
            dr.text((gx + 6, gy + ch + 8), label, fill=(244, 232, 210), font=font)
        board_path = out_dir / "vakuu_library_keyframes_audit.jpg"
        board.save(board_path, quality=93)
        print(f"Wrote {board_path}")
        return

    totem_files = sorted((frames_root / "seq_sun_moon_totems").glob("f_*.png"))
    arson_files = sorted((frames_root / "seq_arsonist").glob("f_*.png"))

    # 1. Full Corridor Battle Showcase GIFs (16:9 widescreen native Godot lighting + Day/Night crossfade!)
    totem_full = save_gif(
        totem_files,
        out_dir / "sun_moon_totems_corridor.gif",
        fps=20,
        max_w=864,
        crop_box=(160, 120, 1860, 1020),
    )
    arson_full = save_gif(
        arson_files,
        out_dir / "arsonist_corridor.gif",
        fps=20,
        max_w=864,
        crop_box=(160, 120, 1860, 1020),
    )

    # 2. Dedicated Close-Up GIFs inside real corridor lighting for crisp brushwork & rigging inspection!
    # Sun Totem stands at (1210, 750) -> lance reaches left to ~760, top ~390, bottom ~790
    save_gif(
        totem_files,
        out_dir / "sun_totem_v2_corridor.gif",
        fps=20,
        max_w=640,
        crop_box=(760, 310, 1450, 840),
    )
    # Moon Totem stands at (1610, 740) -> lunar wave reaches left to ~1160, top ~360, bottom ~780
    save_gif(
        totem_files,
        out_dir / "moon_totem_v2_corridor.gif",
        fps=20,
        max_w=640,
        crop_box=(1140, 300, 1830, 830),
    )
    # Arsonist stands at (1340, 750) -> flame jet reaches left to ~820, top ~390, bottom ~810
    save_gif(
        arson_files,
        out_dir / "arsonist_v2_corridor.gif",
        fps=20,
        max_w=640,
        crop_box=(800, 350, 1560, 840),
    )

    # 3. Static 3x3 Native Corridor Keyframe Audit Board (so we can visually verify every single highlight frame!)
    font = load_font(18)
    cw, ch = 480, 254
    board = Image.new("RGB", (cw * 3 + 48, (ch + 38) * 3 + 32), (18, 20, 28))
    dr = ImageDraw.Draw(board)
    picks = [
        (totem_full, 4,   "1. 黑夜走廊进场 · 双图腾多层浮石待机"),
        (totem_full, 30,  "2. 日之图腾「曜昼降临」拆层 + 实景转白昼"),
        (totem_full, 58,  "3. 白昼受光 · 日之图腾「日冕灼击」射线"),
        (totem_full, 86,  "4. 月之图腾「永夜寒临」拆层 + 实景回黑夜"),
        (totem_full, 114, "5. 黑夜受光 · 月之图腾「寒月凛斩」霜月波"),
        (totem_full, 146, "6. 日图腾碎石坍塌 + 月图腾即刻强化"),
        (arson_full, 30,  "7. 纵火者「点燃手牌」蹬步喷火与压枪后坐"),
        (arson_full, 87,  "8. 纵火者「烈焰横扫」低→高大弧度扫射"),
        (arson_full, 166, "9. 纵火者「加压/双连/阵亡」跪倒落地"),
    ]
    for idx, (seq, fi, label) in enumerate(picks):
        frame = seq[min(len(seq) - 1, fi)].resize((cw, ch), Image.Resampling.LANCZOS)
        gx = 12 + (idx % 3) * (cw + 12)
        gy = 12 + (idx // 3) * (ch + 38)
        board.paste(frame, (gx, gy))
        dr.text((gx + 6, gy + ch + 8), label, fill=(238, 232, 215), font=font)

    board_path = out_dir / "corridor_v2_keyframes_audit.jpg"
    board.save(board_path, quality=93)
    print(f"Wrote {board_path}")


if __name__ == "__main__":
    main()
