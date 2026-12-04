#!/usr/bin/env python3
"""Pack native Godot 4.5.1 SpineSprite renders of GreedyTome V2 into:
  1. 6-panel synchronized animated showcase GIF (idle_loop, hungry_loop, devour_snap, slam, flurry, cast)
  2. 20-keyframe native Godot audit filmstrip covering all 10 rendered clips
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
    clip_names = [
        "idle_loop", "hungry_loop", "devour_snap", "attack",
        "slam", "flurry", "cast", "hurt", "die", "summon",
    ]
    clips = {n: load_clip(n) for n in clip_names}
    for n, frames in clips.items():
        print(f"Loaded native Godot frames: {n} -> {len(frames)} frames ({frames[0].size})")

    # 1. Build 6-panel 20fps synchronized native Godot showcase GIF (3x2 grid)
    panels = [
        ("idle_loop",   "idle_loop (5.20s) 书页翻抖/贪婪咬喙"),
        ("hungry_loop", "hungry_loop (1.80s) 12/13 吐舌垂涎/书页炸毛"),
        ("devour_snap", "devour_snap (1.30s) 舌卷吞牌/错颌咀嚼/吞咽打嗝"),
        ("slam",        "slam (1.45s) 锁链封盖/书脊重压/铁壁格挡"),
        ("flurry",      "flurry (1.65s) 翻页剥离/三段3D弧弯页刃"),
        ("cast",        "cast (1.50s) 贪婪编目高速翻页/3D星环敕令"),
    ]
    tile = 320
    label_h = 28
    pad = 10
    gw = pad + 3 * (tile + pad)
    gh = pad + 2 * (tile + label_h + pad)
    font_s = load_font(14)

    n_total = len(clips["idle_loop"])  # 104 frames = 5.20s @ 20fps
    idle_hold = clips["idle_loop"][0].resize((tile, tile), Image.Resampling.LANCZOS)
    padded_panels: list[tuple[list[Image.Image], str]] = []
    for cname, title in panels:
        seq = [f.resize((tile, tile), Image.Resampling.LANCZOS) for f in clips[cname]]
        if cname not in ("idle_loop", "hungry_loop"):
            seq = seq + [idle_hold] * 10
        padded_panels.append((seq, title))

    gif_frames_rgb: list[Image.Image] = []
    for fi in range(n_total):
        canvas = Image.new("RGB", (gw, gh), (15, 16, 22))
        draw = ImageDraw.Draw(canvas)
        for idx, (seq, title) in enumerate(padded_panels):
            col, row = idx % 3, idx // 3
            x0 = pad + col * (tile + pad)
            y0 = pad + row * (tile + label_h + pad)
            canvas.paste(seq[fi % len(seq)], (x0, y0))
            draw.rectangle([x0, y0 + tile, x0 + tile, y0 + tile + label_h], fill=(22, 24, 34))
            draw.rectangle([x0, y0, x0 + tile - 1, y0 + tile + label_h - 1], outline=(58, 56, 74), width=1)
            draw.text((x0 + 8, y0 + tile + 5), title, fill=(230, 228, 238), font=font_s)
        gif_frames_rgb.append(canvas)

    sample_n = 10
    strip = Image.new("RGB", (gw, gh * sample_n))
    for i in range(sample_n):
        idx = min(n_total - 1, round(i * (n_total - 1) / (sample_n - 1)))
        strip.paste(gif_frames_rgb[idx], (0, i * gh))
    pal = strip.quantize(colors=256, method=Image.Quantize.MEDIANCUT)
    pal_frames = [f.quantize(palette=pal, dither=Image.Dither.FLOYDSTEINBERG) for f in gif_frames_rgb]

    gif_brain = OUT_BRAIN / "greedy_tome_v2_native_godot_6panel.gif"
    pal_frames[0].save(
        gif_brain,
        save_all=True,
        append_images=pal_frames[1:],
        duration=50,
        loop=0,
        optimize=False,
    )
    shutil.copy2(gif_brain, OUT_LOCAL / "greedy_tome_motion_review.gif")
    print(f"Wrote {gif_brain} ({len(pal_frames)} frames @ 20fps, {gif_brain.stat().st_size // 1024} KB)")

    # 2. Build 20-keyframe Native Godot 4.5.1 Visual Audit Contact Sheet (5x4)
    picks = [
        ("idle_loop",   0.00, "idle 0.00s 标准悬浮待机"),
        ("idle_loop",   1.25, "idle 1.25s 书页翻抖轻笑"),
        ("idle_loop",   3.20, "idle 3.20s 审视前倾+贪婪咬喙"),
        ("hungry_loop", 0.45, "hungry 0.45s 12/13吐舌垂涎"),
        ("hungry_loop", 1.25, "hungry 1.25s 炸页咬牙震颤"),
        ("devour_snap", 0.22, "devour 0.22s 弹舌卷牌张巨口"),
        ("devour_snap", 0.36, "devour 0.36s 捕兽夹咬合接触"),
        ("devour_snap", 0.48, "devour 0.48s 错颌咀嚼+碎页迸射"),
        ("devour_snap", 0.72, "devour 0.72s 书脊蠕动吞咽鼓胀"),
        ("devour_snap", 0.96, "devour 0.96s 饱足微嗝吐残页"),
        ("attack",      0.34, "attack 0.34s 扭脊蓄势+炸页"),
        ("attack",      0.52, "attack 0.52s 飞扑咬撕接触帧"),
        ("slam",        0.38, "slam 0.38s 铁链锁盖蓄顶"),
        ("slam",        0.56, "slam 0.56s 书脊陨坠重砸"),
        ("slam",        0.92, "slam 0.92s 铁壁格挡护盾姿"),
        ("flurry",      0.42, "flurry 0.42s 一段高弧弯刃"),
        ("flurry",      0.78, "flurry 0.78s 二段低掠反削"),
        ("flurry",      1.14, "flurry 1.14s 三段鼓风终结刃"),
        ("cast",        0.68, "cast 0.68s 编目狂翻+3D环敕"),
        ("die",         0.90, "die 0.90s 落页散飞+垂死末咬"),
    ]
    fps = 20.0
    tw, th = 300, 300
    lh = 30
    cols, rows = 5, 4
    sheet = Image.new("RGB", (pad + cols * (tw + pad), pad + rows * (th + lh + pad)), (14, 15, 22))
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
        sdraw.rectangle([x0, y0 + th, x0 + tw, y0 + th + lh], fill=(22, 24, 34))
        sdraw.rectangle([x0, y0, x0 + tw - 1, y0 + th + lh - 1], outline=(58, 56, 74), width=1)
        sdraw.text((x0 + 8, y0 + th + 6), label, fill=(232, 230, 242), font=font_m)

    filmstrip_brain = OUT_BRAIN / "greedy_tome_v2_native_filmstrip.png"
    sheet.save(filmstrip_brain)
    shutil.copy2(filmstrip_brain, OUT_LOCAL / "native_godot_filmstrip.png")
    print(f"Wrote {filmstrip_brain} ({sheet.size})")


if __name__ == "__main__":
    main()
