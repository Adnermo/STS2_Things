#!/usr/bin/env python3
"""Pack native Godot 4.5.1 SpineSprite renders of Vakuu's Remnant V5 into:
  1. 6-panel synchronized animated showcase GIF (idle_loop, attack, cast, power_up, fumble, die)
  2. 20-keyframe native Godot audit filmstrip (inspecting real libspine_godot shear + 3D card-back flips)
"""
from __future__ import annotations

import shutil
import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

FRAMES_ROOT = Path(sys.argv[1])
OUT_BRAIN = Path(sys.argv[2])
OUT_LOCAL = Path(__file__).resolve().parent / "out"
OUT_LOCAL.mkdir(parents=True, exist_ok=True)
OUT_BRAIN.mkdir(parents=True, exist_ok=True)


def load_font(size: int) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    for cand in (
        r"C:\Windows\Fonts\msyhbd.ttc",
        r"C:\Windows\Fonts\msyh.ttc",
        r"C:\Windows\Fonts\segoeui.ttf",
        r"C:\Windows\Fonts\arial.ttf",
    ):
        if Path(cand).is_file():
            return ImageFont.truetype(cand, size=size)
    return ImageFont.load_default()


def load_clip(name: str) -> list[Image.Image]:
    d = FRAMES_ROOT / name
    files = sorted(d.glob("*.png"))
    if not files:
        raise RuntimeError(f"No native PNG frames found in {d}")
    return [Image.open(p).convert("RGB") for p in files]


def main() -> None:
    clip_names = ["idle_loop", "attack", "cast", "power_up", "fumble", "plan_card", "hurt", "die"]
    clips = {n: load_clip(n) for n in clip_names}
    for n, frames in clips.items():
        print(f"Loaded native Godot frames: {n} -> {len(frames)} frames ({frames[0].size})")

    # 1. Build 6-panel 20fps synchronized native Godot showcase GIF (3x2 grid, 340x340 per tile)
    panels = [
        ("idle_loop", "idle_loop (5.20s) 3D翻牌偷窥/蜘蛛轻叩"),
        ("attack", "attack (1.35s) 弯牌蓄力/S鞭抽/翻背抽牌"),
        ("cast", "cast (1.45s) 3D环绕轨/翻面揭示"),
        ("power_up", "power_up (1.35s) 切牌横错/三层叠盾墙"),
        ("fumble", "fumble (1.30s) 落叶滑翔翻转/惊接"),
        ("die", "die (1.45s) 逐指松脱/落叶翻飞坠落"),
    ]
    tile = 320
    label_h = 28
    pad = 10
    gw = pad + 3 * (tile + pad)
    gh = pad + 2 * (tile + label_h + pad)
    font_s = load_font(14)

    # 104 frames = 5.20s @ 20fps -> exact 1x loop of idle_loop, clean repeats for action clips
    # Add short idle hold padding after one-shot action clips so they read like live combat beats!
    n_total = len(clips["idle_loop"])
    idle_hold = clips["idle_loop"][0]
    padded_panels: list[tuple[list[Image.Image], str]] = []
    for cname, title in panels:
        seq = [f.resize((tile, tile), Image.Resampling.LANCZOS) for f in clips[cname]]
        if cname != "idle_loop":
            # Hold resting frame briefly between loops (0.55s = 11 frames) for clear beat reading
            hold_tile = idle_hold.resize((tile, tile), Image.Resampling.LANCZOS)
            seq = seq + [hold_tile] * 10
        padded_panels.append((seq, title))

    gif_frames_rgb: list[Image.Image] = []
    for fi in range(n_total):
        canvas = Image.new("RGB", (gw, gh), (15, 17, 23))
        draw = ImageDraw.Draw(canvas)
        for idx, (seq, title) in enumerate(padded_panels):
            col, row = idx % 3, idx // 3
            x0 = pad + col * (tile + pad)
            y0 = pad + row * (tile + label_h + pad)
            frame = seq[fi % len(seq)]
            canvas.paste(frame, (x0, y0))
            draw.rectangle([x0, y0 + tile, x0 + tile, y0 + tile + label_h], fill=(22, 25, 34))
            draw.rectangle([x0, y0, x0 + tile - 1, y0 + tile + label_h - 1], outline=(54, 58, 76), width=1)
            draw.text((x0 + 8, y0 + tile + 5), title, fill=(224, 229, 240), font=font_s)
        gif_frames_rgb.append(canvas)

    # Build shared adaptive palette from 10 evenly spaced frames to eliminate GIF flicker
    sample_n = 10
    strip = Image.new("RGB", (gw, gh * sample_n))
    for i in range(sample_n):
        idx = min(n_total - 1, round(i * (n_total - 1) / (sample_n - 1)))
        strip.paste(gif_frames_rgb[idx], (0, i * gh))
    pal = strip.quantize(colors=256, method=Image.Quantize.MEDIANCUT)
    pal_frames = [f.quantize(palette=pal, dither=Image.Dither.FLOYDSTEINBERG) for f in gif_frames_rgb]

    gif_brain = OUT_BRAIN / "vakuu_v5_native_godot_6panel.gif"
    pal_frames[0].save(
        gif_brain,
        save_all=True,
        append_images=pal_frames[1:],
        duration=50,  # 20 fps
        loop=0,
        optimize=False,
    )
    shutil.copy2(gif_brain, OUT_LOCAL / "vakuu_remnant_motion_review.gif")
    print(f"Wrote {gif_brain} ({len(pal_frames)} frames @ 20fps, {gif_brain.stat().st_size // 1024} KB)")

    # 2. Build 20-keyframe Native Godot 4.5.1 Visual Audit Contact Sheet (5 cols x 4 rows)
    # Specifically picks exact timestamps showing 3D card-back flips, card bow, shear, whip, shield wall, fumble, hurt, die!
    picks = [
        ("idle_loop", 0.00, "idle 0.00s 标准待机"),
        ("idle_loop", 1.17, "idle 1.17s 蓝牌3D翻背偷窥"),
        ("idle_loop", 2.95, "idle 2.95s 算计前倾+四指轻叩"),
        ("attack", 0.35, "attack 0.35s S弯蓄力+红牌弯弓"),
        ("attack", 0.56, "attack 0.56s 刀手甩出接触帧"),
        ("attack", 0.85, "attack 0.85s 刀片翻转掠过"),
        ("attack", 1.05, "attack 1.05s 低掠牌堆翻背抽牌"),
        ("cast", 0.35, "cast 0.35s 五指广张+3D环轨"),
        ("cast", 0.55, "cast 0.55s 紫牌3D翻背揭示前"),
        ("cast", 0.65, "cast 0.65s 紫牌翻面爆发接触"),
        ("power_up", 0.25, "power_up 0.25s 下压+牌堆横错切牌"),
        ("power_up", 0.45, "power_up 0.45s 牌背飞升布阵"),
        ("power_up", 0.60, "power_up 0.60s 三层交错盾墙定格"),
        ("fumble", 0.35, "fumble 0.35s 失手滑脱+翻背"),
        ("fumble", 0.56, "fumble 0.56s 落叶滑翔翻飞"),
        ("fumble", 0.85, "fumble 0.85s S曲线俯冲惊接"),
        ("plan_card", 0.30, "plan_card 0.30s 蓝牌360°炫翻"),
        ("hurt", 0.15, "hurt 0.15s 远端向近端受击震波"),
        ("die", 0.50, "die 0.50s 逐指松脱+红蓝翻飞"),
        ("die", 1.15, "die 1.15s 落叶散落+残烟垂落"),
    ]
    fps = 20.0
    tw, th = 300, 300
    lh = 30
    cols, rows = 5, 4
    sheet = Image.new("RGB", (pad + cols * (tw + pad), pad + rows * (th + lh + pad)), (14, 16, 22))
    sdraw = ImageDraw.Draw(sheet)
    font_m = load_font(15)
    for idx, (cname, t_sec, label) in enumerate(picks):
        seq = clips[cname]
        fi = min(len(seq) - 1, max(0, int(round(t_sec * fps))))
        thumb = seq[fi].resize((tw, th), Image.Resampling.LANCZOS)
        c, r = idx % cols, idx // cols
        x0 = pad + c * (tw + pad)
        y0 = pad + r * (th + lh + pad)
        sheet.paste(thumb, (x0, y0))
        sdraw.rectangle([x0, y0 + th, x0 + tw, y0 + th + lh], fill=(22, 26, 36))
        sdraw.rectangle([x0, y0, x0 + tw - 1, y0 + th + lh - 1], outline=(58, 64, 84), width=1)
        sdraw.text((x0 + 8, y0 + th + 6), label, fill=(228, 234, 244), font=font_m)

    filmstrip_brain = OUT_BRAIN / "vakuu_v5_native_filmstrip.png"
    sheet.save(filmstrip_brain)
    shutil.copy2(filmstrip_brain, OUT_LOCAL / "native_godot_filmstrip.png")
    print(f"Wrote {filmstrip_brain} ({sheet.size})")


if __name__ == "__main__":
    main()
