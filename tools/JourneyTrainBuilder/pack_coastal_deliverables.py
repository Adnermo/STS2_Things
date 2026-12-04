#!/usr/bin/env python3
"""Pack final V2 deliverable stills, contact sheets, derivatives board, and real-time looping GIFs
for the Journey Coastal Train (列车海滨路段) authentic eerie Slay the Spire 2 sea scenery overhaul.
"""

from __future__ import annotations

import shutil
import subprocess
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
PROBE_OUT = ROOT / "build" / "journey-train-coastal-v2-preview"
PREVIEWS_DIR = ROOT / "docs" / "previews"
IMG_DIR = ROOT / "images" / "rooms" / "journey_train"
SRC_DIR = ROOT / "source_assets" / "backgrounds" / "journey_train"
AUDIT_DIR = Path(r"C:\Users\adner\.gemini\antigravity\brain\61228bbe-2d9b-42ad-922a-ec443fb2b252\scratch\coastal_scenery_audit")


def load_font(size: int) -> ImageFont.ImageFont:
    for cand in (
        r"C:\Windows\Fonts\msyh.ttc",
        r"C:\Windows\Fonts\msyhbd.ttc",
        r"C:\Windows\Fonts\segoeui.ttf",
        r"C:\Windows\Fonts\arial.ttf",
    ):
        if Path(cand).is_file():
            try:
                return ImageFont.truetype(cand, size=size)
            except OSError:
                pass
    return ImageFont.load_default()


def save_hero_stills() -> None:
    PREVIEWS_DIR.mkdir(parents=True, exist_ok=True)
    for src_name, dst_name in (
        ("train_ruined_4p.png", "journey-train-coastal-hero.png"),
        ("train_intact_4p.png", "journey-train-coastal-intact-hero.png"),
    ):
        im = Image.open(PROBE_OUT / src_name).convert("RGB").resize((1280, 720), Image.Resampling.LANCZOS)
        im.save(PREVIEWS_DIR / dst_name, optimize=True)
        print(f"Saved hero still -> {PREVIEWS_DIR / dst_name}")


def build_stops_contact_sheet() -> Path:
    items = [
        ("Intact · Solo Hero: Upside-Down Levitating Obsidian Obelisk (Only 1 on Screen)", "train_intact_4p.png"),
        ("Ruined · Solo Hero: Upside-Down Levitating Obsidian Obelisk (Only 1 on Screen)", "train_ruined_4p.png"),
        ("Intact · Solo Stop A: Drowned Veiled Colossus (Far Horizon, ~44 px/s)", "train_intact_colossus_4p.png"),
        ("Ruined · Solo Stop A: Drowned Veiled Colossus (Far Horizon, ~44 px/s)", "train_ruined_colossus_4p.png"),
        ("Intact · Solo Stop B: Twin Sea-Rift Monolith Gates (Mid-Sea, ~63 px/s)", "train_intact_portals_4p.png"),
        ("Ruined · Solo Stop B: Twin Sea-Rift Monolith Gates (Mid-Sea, ~63 px/s)", "train_ruined_portals_4p.png"),
        ("Intact · Solo Stop C: Sundered Levitating Spire (Far Horizon, ~44 px/s)", "train_intact_spire_4p.png"),
        ("Ruined · Solo Stop C: Sundered Levitating Spire (Far Horizon, ~44 px/s)", "train_ruined_spire_4p.png"),
        ("Intact · Quiet Sea Interval (~20-31s Pure Open Sparkling Ocean Between Wonders)", "train_intact_quiet_sea_4p.png"),
        ("Ruined · Quiet Sea Interval (~20-31s Pure Open Sparkling Ocean Between Wonders)", "train_ruined_quiet_sea_4p.png"),
    ]
    cw, ch = 800, 450
    pad = 16
    cap_h = 30
    cols, rows = 2, 5
    w = pad + cols * (cw + pad)
    h = 54 + rows * (ch + cap_h + pad) + pad
    sheet = Image.new("RGB", (w, h), (11, 18, 30))
    draw = ImageDraw.Draw(sheet)
    f_title = load_font(22)
    f_cap = load_font(15)
    draw.text((pad, 14), "Journey Coastal Train V2.1 (Rare Solo-Wonder Voyage) — Max 1 Landmark per Screen + Quiet Sea Intervals", fill=(230, 242, 252), font=f_title)

    for idx, (label, fname) in enumerate(items):
        r, c = divmod(idx, cols)
        x0 = pad + c * (cw + pad)
        y0 = 54 + r * (ch + cap_h + pad)
        im = Image.open(PROBE_OUT / fname).convert("RGB").resize((cw, ch), Image.Resampling.LANCZOS)
        sheet.paste(im, (x0, y0))
        draw.rectangle([x0, y0 + ch, x0 + cw, y0 + ch + cap_h], fill=(18, 28, 44))
        draw.text((x0 + 8, y0 + ch + 5), label, fill=(214, 232, 248), font=f_cap)

    out_path = PREVIEWS_DIR / "journey-train-coastal-stops-sheet.png"
    sheet.save(out_path, optimize=True)
    print(f"Saved stops sheet -> {out_path}")
    return out_path


def build_derivatives_sheet() -> Path:
    strip_w, strip_h = 1536, 120
    pad = 16
    w = strip_w + pad * 2
    # 3 parallax strips + 11 raw thumbnails (4 + 4 + 3 grid)
    tw, th = 372, 209
    t_gap = 16
    h = 54 + 3 * (strip_h + 34) + 38 + 3 * (th + 28) + pad
    sheet = Image.new("RGB", (w, h), (11, 18, 30))
    draw = ImageDraw.Draw(sheet)
    f_title = load_font(22)
    f_sub = load_font(16)
    f_cap = load_font(14)

    draw.text((pad, 14), "Coastal Sea Scenery V2 Derivatives — 3x Slow Parallax Strips (6144x384) & 11 Bespoke Eerie STS2 Paintings", fill=(230, 242, 252), font=f_title)

    y = 54
    strip_specs = [
        ("Layer 0 · FAR HORIZON (journey_train_coastal_horizon.png · 6144x384 · Solo ~44 px/s · Active 60.7s + Quiet Gap)", "journey_train_coastal_horizon.png", (38, 92, 138)),
        ("Layer 1 · MID-DISTANT (journey_train_coastal_mid.png · 6144x384 · Solo ~63 px/s · Active 42.1s + Quiet Gap)", "journey_train_coastal_mid.png", (24, 72, 120)),
        ("Layer 2 · OUTER-SEA RELICS (journey_train_coastal_near.png · 6144x384 · Solo ~89 px/s · Active 30.0s + Quiet Gap)", "journey_train_coastal_near.png", (14, 52, 96)),
    ]
    for title, fname, bg_col in strip_specs:
        draw.text((pad, y), title, fill=(192, 224, 248), font=f_sub)
        y += 24
        band = Image.new("RGBA", (strip_w, strip_h), (*bg_col, 255))
        s_im = Image.open(IMG_DIR / fname).convert("RGBA").resize((strip_w, strip_h), Image.Resampling.LANCZOS)
        band.alpha_composite(s_im)
        bdraw = ImageDraw.Draw(band)
        wl_y = int(round(strip_h * 0.94))
        bdraw.line([(0, wl_y), (strip_w, wl_y)], fill=(120, 232, 242, 195), width=1)
        sheet.paste(band.convert("RGB"), (pad, y))
        y += strip_h + 10

    y += 8
    draw.text((pad, y), "Archived V2 Raw Paintings (source_assets/backgrounds/journey_train/coastal_v2_*_raw.jpg · Dual Optical Chroma-Key)", fill=(242, 220, 166), font=f_sub)
    y += 30

    raw_items = [
        ("H1 · Sundered Levitating Spire", "coastal_v2_h1_sundered_spire_raw.jpg"),
        ("H2 · Drowned Veiled Colossus", "coastal_v2_h2_veiled_colossus_raw.jpg"),
        ("H3 · Abyssal Hollow-Spire Cathedral", "coastal_v2_h3_abyssal_cathedral_raw.jpg"),
        ("H4 · Levitating Monolith Sphere", "coastal_v2_h4_monolith_orrery_raw.jpg"),
        ("M1 · Tilted Drowning Beacon", "coastal_v2_m1_drowning_beacon_raw.jpg"),
        ("M2 · Twin Sea-Rift Monolith Gates", "coastal_v2_m2_twin_rift_portals_raw.jpg"),
        ("M3 · Drowned Spiral Rune Menhirs", "coastal_v2_m3_spiral_rune_menhirs_raw.jpg"),
        ("M4 · Upside-Down Levitating Obelisk", "coastal_v2_m4_inverted_obelisk_raw.jpg"),
        ("N1 · Three-Eyed Spectral Flame Cairn", "coastal_v2_n1_spectral_cairn_raw.jpg"),
        ("N2 · Hovering Fractured Polyhedron", "coastal_v2_n2_floating_polyhedron_raw.jpg"),
        ("N3 · Emerging Ancient Stone Hand", "coastal_v2_n3_ancient_stone_hand_raw.jpg"),
    ]
    for idx, (label, fname) in enumerate(raw_items):
        r, c = divmod(idx, 4)
        x0 = pad + c * (tw + t_gap)
        y0 = y + r * (th + 28)
        im = Image.open(SRC_DIR / fname).convert("RGB").resize((tw, th), Image.Resampling.LANCZOS)
        sheet.paste(im, (x0, y0))
        draw.text((x0 + 4, y0 + th + 4), label, fill=(214, 230, 246), font=f_cap)

    out_path = PREVIEWS_DIR / "journey-train-coastal-derivatives.png"
    sheet.save(out_path, optimize=True)
    print(f"Saved derivatives sheet -> {out_path}")
    return out_path


def encode_gif(frames_dir: Path, out_gif: Path, width: int = 960, fps: int = 20) -> None:
    ffmpeg = shutil.which("ffmpeg")
    if ffmpeg:
        palette = AUDIT_DIR / f"{out_gif.stem}_v2_palette.png"
        AUDIT_DIR.mkdir(parents=True, exist_ok=True)
        pattern = str(frames_dir / "f_%02d.png")
        subprocess.run(
            [
                ffmpeg, "-y", "-framerate", str(fps), "-i", pattern,
                "-vf", f"scale={width}:-1:flags=lanczos,palettegen=max_colors=256:stats_mode=diff",
                str(palette),
            ],
            check=True,
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
        )
        subprocess.run(
            [
                ffmpeg, "-y", "-framerate", str(fps), "-i", pattern, "-i", str(palette),
                "-lavfi", f"scale={width}:-1:flags=lanczos[x];[x][1:v]paletteuse=dither=sierra2_4a",
                "-loop", "0", str(out_gif),
            ],
            check=True,
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
        )
        print(f"Encoded GIF (ffmpeg sierra2_4a) -> {out_gif} ({out_gif.stat().st_size:,} bytes)")
        return

    frame_paths = sorted(frames_dir.glob("f_*.png"))
    imgs = [Image.open(p).convert("RGB").resize((width, int(round(width * 9 / 16))), Image.Resampling.LANCZOS) for p in frame_paths]
    q_imgs = [im.quantize(colors=256, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.FLOYDSTEINBERG) for im in imgs]
    q_imgs[0].save(
        out_gif,
        save_all=True,
        append_images=q_imgs[1:],
        duration=int(round(1000 / fps)),
        loop=0,
        optimize=True,
    )
    print(f"Encoded GIF (Pillow fallback) -> {out_gif} ({out_gif.stat().st_size:,} bytes)")


def build_gif_decoded_audit(gifs: list[tuple[str, Path]]) -> Path:
    """Decode actual saved GIF frames back to RGB to verify crisp playback & true slow parallax motion."""
    AUDIT_DIR.mkdir(parents=True, exist_ok=True)
    sample_indices = [0, 18, 36, 54, 72, 90]
    tw, th = 420, 236
    pad = 12
    w = pad + 3 * (tw + pad)
    h = 44 + len(gifs) * (2 * (th + 24 + pad) + 28)
    board = Image.new("RGB", (w, h), (11, 18, 30))
    draw = ImageDraw.Draw(board)
    f_title = load_font(18)
    f_cap = load_font(14)

    draw.text((pad, 10), "V2 Decoded GIF Verification Board (Actual Exported 1:1 Real-Time Slow-Parallax GIFs)", fill=(234, 244, 254), font=f_title)
    y = 44
    for label, gpath in gifs:
        with Image.open(gpath) as gim:
            n_frames = getattr(gim, "n_frames", 1)
            draw.text((pad, y), f"{label} — {gpath.name} ({n_frames} frames, {gpath.stat().st_size:,} bytes)", fill=(244, 224, 168), font=f_cap)
            y += 24
            for i, fi in enumerate(sample_indices):
                f_clamped = min(fi, n_frames - 1)
                gim.seek(f_clamped)
                fr = gim.convert("RGB").resize((tw, th), Image.Resampling.LANCZOS)
                r, c = divmod(i, 3)
                x0 = pad + c * (tw + pad)
                y0 = y + r * (th + 24 + pad)
                board.paste(fr, (x0, y0))
                draw.text((x0 + 4, y0 + th + 3), f"frame {f_clamped:02d}/{n_frames}", fill=(208, 226, 244), font=f_cap)
            y += 2 * (th + 24 + pad) + 8

    out_path = AUDIT_DIR / "coastal_v2_gif_decoded_audit.png"
    board.save(out_path, optimize=True)
    print(f"Saved decoded GIF audit board -> {out_path}")
    return out_path


def main() -> None:
    save_hero_stills()
    build_stops_contact_sheet()
    build_derivatives_sheet()

    intact_gif = PREVIEWS_DIR / "journey-train-coastal-intact.gif"
    ruined_gif = PREVIEWS_DIR / "journey-train-coastal-ruined.gif"
    encode_gif(PROBE_OUT / "anim_train_intact", intact_gif, width=960, fps=20)
    encode_gif(PROBE_OUT / "anim_train_ruined", ruined_gif, width=960, fps=20)

    build_gif_decoded_audit([
        ("INTACT COASTAL CARRIAGE (V2)", intact_gif),
        ("RUINED COASTAL CARRIAGE (V2)", ruined_gif),
    ])


if __name__ == "__main__":
    main()
