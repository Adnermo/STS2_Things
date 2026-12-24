"""Compose all-monster Santa hat Vulkan contact sheets, bosses board, and live physics GIF."""
from __future__ import annotations

import json
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


def _font(size: int):
    for p in ("C:/Windows/Fonts/msyhbd.ttc", "C:/Windows/Fonts/msyh.ttc", "C:/Windows/Fonts/arialbd.ttf"):
        if Path(p).is_file():
            try:
                return ImageFont.truetype(p, size)
            except OSError:
                pass
    return ImageFont.load_default()


def main() -> None:
    out_dir = Path(sys.argv[1])
    manifest_path = out_dir / "thumbs_manifest.json"
    thumbs_dir = out_dir / "thumbs"
    if manifest_path.is_file():
        items = json.loads(manifest_path.read_text(encoding="utf-8"))
        # Compose 4x4 sheets (16 monsters per sheet -> 5 sheets for 74 monsters!)
        per_page = 16
        cols, rows = 4, 4
        tw, th = 380, 380
        hdr = 38
        f_hdr = _font(17)
        pages = [items[i : i + per_page] for i in range(0, len(items), per_page)]
        for pi, page in enumerate(pages, 1):
            r_cnt = (len(page) + cols - 1) // cols
            sheet = Image.new("RGB", (cols * tw, hdr + r_cnt * th), (18, 22, 32))
            dr = ImageDraw.Draw(sheet)
            dr.rectangle((0, 0, sheet.width - 1, hdr - 1), fill=(36, 30, 44))
            dr.text(
                (14, 9),
                f"STS2_Things 全池怪物圣诞帽 Vulkan 实机审校板 ({pi}/{len(pages)} · 共 {len(items)} 具标准怪)",
                fill=(248, 230, 194),
                font=f_hdr,
            )
            for idx, entry in enumerate(page):
                r, c = divmod(idx, cols)
                im = Image.open(thumbs_dir / entry["file"]).convert("RGB").resize((tw, th), Image.Resampling.LANCZOS)
                x0, y0 = c * tw, hdr + r * th
                sheet.paste(im, (x0, y0))
                dr.rectangle((x0, y0, x0 + tw - 1, y0 + th - 1), outline=(70, 76, 94), width=1)
            sp = out_dir / f"sheet_{pi:02d}.png"
            sheet.save(sp, optimize=True)
            print("Saved", sp)

    # Compose monumental bosses Bestiary board
    bosses_dir = out_dir / "bosses"
    if bosses_dir.is_dir():
        boss_files = [
            ("boss_cave_god.png", "活体巨岩 (Cave God)"),
            ("boss_inkmaw_body.png", "深渊墨颚 本体 (Inkmaw)"),
            ("boss_inkmaw_crushing.png", "深渊墨颚 巨触手"),
            ("boss_inkmaw_spike.png", "深渊墨颚 尖刺小触手"),
            ("boss_hft_wrath.png", "人面塔 · 怒面 (Wrath)"),
            ("boss_hft_lament.png", "人面塔 · 哀面 (Lament)"),
            ("boss_hft_bastion.png", "人面塔 · 盾面 (Bastion)"),
            ("boss_hft_mockery.png", "人面塔 · 嘲面 (Mockery)"),
            ("boss_moon.png", "日月明 · 银月 (Moon)"),
            ("boss_sun.png", "日月明 · 烈日 (Sun)"),
            ("boss_eclipse.png", "日月明 · 日全食 (Eclipse)"),
        ]
        avail = [(bosses_dir / fn, lbl) for fn, lbl in boss_files if (bosses_dir / fn).is_file()]
        if avail:
            cols = 4
            rows = (len(avail) + cols - 1) // cols
            cw, ch, hdr, lh = 440, 248, 40, 24
            board = Image.new("RGB", (cols * cw, hdr + rows * (ch + lh)), (18, 22, 32))
            dr = ImageDraw.Draw(board)
            dr.rectangle((0, 0, board.width - 1, hdr - 1), fill=(36, 30, 44))
            dr.text((14, 10), "四大背景式 Boss & 原生图鉴圣诞帽 Vulkan 实机审校板 (11 态全检)", fill=(248, 230, 194), font=_font(17))
            fl = _font(13)
            for idx, (fp, lbl) in enumerate(avail):
                r, c = divmod(idx, cols)
                im = Image.open(fp).convert("RGB").resize((cw, ch), Image.Resampling.LANCZOS)
                x0, y0 = c * cw, hdr + r * (ch + lh)
                board.paste(im, (x0, y0))
                dr.rectangle((x0, y0, x0 + cw - 1, y0 + ch - 1), outline=(74, 80, 98), width=1)
                dr.text((x0 + 8, y0 + ch + 4), lbl, fill=(236, 224, 204), font=fl)
            bp = out_dir / "bosses_bestiary_sheet.png"
            board.save(bp, optimize=True)
            print("Saved", bp)

    # Encode live physics GIF + 8-frame decode strip
    frames_dir = out_dir / "frames_live"
    frame_paths = sorted(frames_dir.glob("frame_*.png")) if frames_dir.is_dir() else []
    if len(frame_paths) >= 16:
        gif_frames = [
            Image.open(p).convert("RGB").resize((800, 450), Image.Resampling.LANCZOS).quantize(
                colors=128, method=Image.Quantize.FASTOCTREE, dither=Image.Dither.NONE
            )
            for p in frame_paths
        ]
        gif_path = out_dir / "christmas_hats_live.gif"
        gif_frames[0].save(
            gif_path,
            save_all=True,
            append_images=gif_frames[1:],
            duration=65,
            loop=0,
            optimize=True,
            disposal=2,
        )
        print(f"Encoded {gif_path} ({len(gif_frames)} frames)")

        # Decode back into 8-frame strip
        with Image.open(gif_path) as gim:
            nf = getattr(gim, "n_frames", 1)
            idxs = [0, 8, 17, 22, 28, 38, 44, nf - 1]
            tags = ["Idle", "Idle Bob", "Attack Lunge", "Attack Peak", "Pom-Pom Recoil", "Hurt Jolt", "Hurt Bounce", "Settle"]
            sw, sh = 420, 236
            strip = Image.new("RGB", (4 * sw, 36 + 2 * (sh + 22)), (18, 22, 30))
            sdr = ImageDraw.Draw(strip)
            sdr.rectangle((0, 0, strip.width - 1, 35), fill=(36, 30, 44))
            sdr.text((12, 8), f"STS2_Things Christmas Hats — Decoded Live Vulkan GIF Strip ({nf} frames · Bone Lockstep + Pom-Pom Pendulum)", fill=(248, 230, 194), font=_font(15))
            fl = _font(12)
            for i, (fi, tag) in enumerate(zip(idxs, tags)):
                fi = max(0, min(nf - 1, fi))
                gim.seek(fi)
                im = gim.convert("RGB").resize((sw, sh), Image.Resampling.LANCZOS)
                r, c = divmod(i, 4)
                x0, y0 = c * sw, 36 + r * (sh + 22)
                strip.paste(im, (x0, y0))
                sdr.rectangle((x0, y0, x0 + sw - 1, y0 + sh - 1), outline=(78, 82, 98), width=1)
                sdr.text((x0 + 8, y0 + sh + 3), f"GIF #{fi:02d} · {tag}", fill=(236, 224, 204), font=fl)
            sp = out_dir / "christmas_hats_gif_decode_strip.png"
            strip.save(sp, optimize=True)
            print("Saved", sp)


if __name__ == "__main__":
    main()
