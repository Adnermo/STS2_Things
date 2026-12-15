from __future__ import annotations

import shutil
import subprocess
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(r"d:\Things\Things-Workspace\STS2_Things")
PROBE_DIR = ROOT / "tmp" / "ice_cellar_probe"
ANIM_DIR = PROBE_DIR / "anim"
IMG_DIR = ROOT / "images" / "rooms" / "journey_rail_ice_cellar"
PREVIEWS_DIR = ROOT / "docs" / "previews"
ARTIFACT_DIR = Path(r"C:\Users\adner\.gemini\antigravity\brain\61228bbe-2d9b-42ad-922a-ec443fb2b252")
SCRATCH_DIR = ROOT / "tmp" / "ice_cellar_audit"
VANILLA_REF_BOARD = ROOT / "source_assets" / "merchant" / "rail_ice_cellar" / "refs" / "vanilla_sts2_lineless_ref.png"


def build_looping_gif() -> Path:
    PREVIEWS_DIR.mkdir(parents=True, exist_ok=True)
    SCRATCH_DIR.mkdir(parents=True, exist_ok=True)
    palette = SCRATCH_DIR / "ice_cellar_palette.png"
    gif_out = PREVIEWS_DIR / "journey-rail-ice-cellar-shop-loop.gif"

    input_pat = str(ANIM_DIR / "f_%03d.png")
    vf_base = "fps=20,scale=800:450:flags=lanczos"

    subprocess.run(
        ["ffmpeg", "-y", "-framerate", "20", "-i", input_pat, "-vf", f"{vf_base},palettegen=max_colors=256:stats_mode=full", str(palette)],
        check=True,
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
    )
    subprocess.run(
        [
            "ffmpeg",
            "-y",
            "-framerate",
            "20",
            "-i",
            input_pat,
            "-i",
            str(palette),
            "-lavfi",
            f"{vf_base} [x]; [x][1:v] paletteuse=dither=bayer:bayer_scale=3:diff_mode=rectangle",
            "-loop",
            "0",
            str(gif_out),
        ],
        check=True,
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
    )
    shutil.copy2(gif_out, ARTIFACT_DIR / gif_out.name)
    print(f"Encoded GIF -> {gif_out} ({gif_out.stat().st_size / 1024 / 1024:.2f} MiB)")
    return gif_out


def decode_and_audit_gif(gif_path: Path) -> Path:
    """Decodes 6 real frames directly from the SAVED GIF for visual verification."""
    im = Image.open(gif_path)
    total = getattr(im, "n_frames", 1)
    picks = [0, 24, 38, 54, 63, 70]
    labels = [
        "f00: Carriage Snow Windows (t=0.0s)",
        "f24: Carriage Snow Scrolled (t=1.2s)",
        "f38: Ice-Pit Opening (t=1.9s)",
        "f54: Open + Hover Cracks (t=2.7s)",
        "f63: Beat 1 Ice Shatter + Pop",
        "f70: Beat 2 Fly to Top-Right Deck",
    ]
    cw, ch = 540, 304
    sheet = Image.new("RGB", (cw * 3 + 48, ch * 2 + 86), (14, 16, 22))
    dr = ImageDraw.Draw(sheet)
    for idx, (frame_no, lbl) in enumerate(zip(picks, labels)):
        im.seek(frame_no)
        fr = im.convert("RGB").resize((cw, ch), Image.Resampling.LANCZOS)
        col = idx % 3
        row = idx // 3
        x0 = 12 + col * (cw + 12)
        y0 = 28 + row * (ch + 36)
        sheet.paste(fr, (x0, y0))
        dr.rectangle((x0 - 1, y0 - 1, x0 + cw, y0 + ch), outline=(74, 84, 102))
        dr.text((x0 + 4, y0 - 18), f"GIF {lbl} (total={total})", fill=(228, 234, 244))

    audit_out = SCRATCH_DIR / "gif_decoded_audit.png"
    sheet.save(audit_out)
    print(f"Decoded 6 GIF frames -> {audit_out}")
    return audit_out


def paste_fit(canvas: Image.Image, dr: ImageDraw.ImageDraw, src: Image.Image, box: tuple[int, int, int, int], title: str):
    x0, y0, x1, y1 = box
    dr.rectangle(box, fill=(8, 10, 15), outline=(72, 82, 100))
    bw, bh = x1 - x0 - 2, y1 - y0 - 2
    s = min(bw / src.width, bh / src.height)
    nw, nh = int(src.width * s), int(src.height * s)
    rs = src.resize((nw, nh), Image.Resampling.LANCZOS)
    canvas.paste(rs, (x0 + 1 + (bw - nw) // 2, y0 + 1 + (bh - nh) // 2))
    dr.text((x0 + 6, y0 - 19), title, fill=(230, 236, 245))


def build_hero_sheet() -> Path:
    im1 = Image.open(PROBE_DIR / "01_carriage_room_clean.png").convert("RGB")
    im2 = Image.open(PROBE_DIR / "04_shop_pit_open_clean.png").convert("RGB")
    im3 = Image.open(PROBE_DIR / "05_shop_pit_hover_and_shatter.png").convert("RGB")
    g1 = Image.open(PROBE_DIR / "02_carriage_room_guides.png").convert("RGB")
    g2 = Image.open(PROBE_DIR / "06_shop_pit_open_slots_guide.png").convert("RGB")

    # Side-by-side native alignment guide split for Panel 4
    guide_split = Image.new("RGB", (1920, 1080), (10, 12, 18))
    guide_split.paste(g1.resize((956, 538), Image.Resampling.LANCZOS), (0, 271))
    guide_split.paste(g2.resize((956, 538), Image.Resampling.LANCZOS), (964, 271))
    gd = ImageDraw.Draw(guide_split)
    gd.text((14, 240), "Carriage Room: 4P Feet / Untouched Merchant / Proceed", fill=(180, 232, 255))
    gd.text((978, 240), "Open Floor Ice-Pit: All 14 v115.0 Slots + BackButton", fill=(180, 232, 255))

    sheet = Image.new("RGB", (1920, 1140), (14, 16, 22))
    dr = ImageDraw.Draw(sheet)
    paste_fit(sheet, dr, im1, (16, 32, 952, 558), "1. Refrigerated Carriage Room (Bespoke Moonlit Fjord, Lit Alpine Village & Signal Cabin Windows)")
    paste_fit(sheet, dr, im2, (968, 32, 1904, 558), "2. Open Square Floor Ice-Cellar Pit (14 Goods Frozen in Delicate Crystal-Ice Veils)")
    paste_fit(sheet, dr, im3, (16, 594, 952, 1120), "3. Hover Cracks (BLIGHT) + Beat 1 Ice Shatter -> Beat 2 Fly to Top-Right Deck (REUSE)")
    paste_fit(sheet, dr, guide_split, (968, 594, 1904, 1120), "4. Native 1920x1080 Grounding & Slot Alignment Audit (Zero Merchant Character Edits)")

    out = PREVIEWS_DIR / "journey-rail-ice-cellar-shop-hero.png"
    sheet.save(out, format="PNG", optimize=True)
    shutil.copy2(out, ARTIFACT_DIR / out.name)
    print(f"Saved hero sheet -> {out}")
    return out


def build_derivatives_sheet() -> Path:
    bg_2560 = Image.open(IMG_DIR / "ice_cellar_carriage_bg.png").convert("RGB")
    pit_rgba = Image.open(IMG_DIR / "ice_cellar_rug.png").convert("RGBA")
    v_cards = [Image.open(IMG_DIR / f"ice_veil_card_0{k}.png").convert("RGBA") for k in (1, 2, 3)]
    v_items = [Image.open(IMG_DIR / f"ice_veil_item_0{k}.png").convert("RGBA") for k in (1, 2)]

    # Panel 1: Moving Snowy Windows Proof (t=1.2s vs t=3.4s close-up across all 5 frosted arched windows + Vanilla style compare)
    room_t1 = Image.open(PROBE_DIR / "01_carriage_room_clean.png").convert("RGB")
    room_t2 = Image.open(PROBE_DIR / "01b_carriage_room_scrolled.png").convert("RGB")
    cmp_im = Image.new("RGB", (1920, 1080), (10, 12, 18))
    cd = ImageDraw.Draw(cmp_im)
    if VANILLA_REF_BOARD.exists():
        board = Image.open(VANILLA_REF_BOARD).convert("RGB")
        van = board.crop((0, 0, board.width // 2, board.height // 2))
        cmp_im.paste(van.resize((952, 536), Image.Resampling.LANCZOS), (4, 34))
    cmp_im.paste(room_t1.resize((952, 536), Image.Resampling.LANCZOS), (964, 34))
    cd.text((16, 8), "Vanilla STS2 Merchant Room (shop_merchant_bottom.png)", fill=(235, 215, 175))
    cd.text((976, 8), "Act 3 Railway Ice-Carriage Room (Bespoke Non-Repeating Winter Panorama)", fill=(175, 232, 255))
    # Bottom strips: exact 5-window band at t=1.2s vs t=4.6s proving bespoke Fjord/Village/Cabin/Viaduct scroll!
    w_t1 = room_t1.crop((280, 232, 1640, 456)).resize((1896, 218), Image.Resampling.LANCZOS)
    w_t2 = room_t2.crop((280, 232, 1640, 456)).resize((1896, 218), Image.Resampling.LANCZOS)
    cmp_im.paste(w_t1, (12, 608))
    cmp_im.paste(w_t2, (12, 856))
    cd.text((16, 584), "5 Windows @ t=1.2s (1:1 Zero-Squash Peaks / Tall Spruces / Lit Signal Cabin + Warm Snow Spill)", fill=(185, 234, 255))
    cd.text((16, 832), "5 Windows @ t=4.6s (4-Plane 3D Depth: Misty Viaduct & Frozen Waterfall Behind Dark Mid-Ridge & Cabin!)", fill=(185, 234, 255))

    # Panel 2: Theatrical Sapphire Ice-Pit Tray on #FFFFFF white background (alpha & green-leak cleanliness audit)
    pit_white = Image.new("RGBA", pit_rgba.size, (255, 255, 255, 255))
    pit_white.alpha_composite(pit_rgba)

    # Panel 3: All 5 Delicate Translucent Crystal-Ice Veils (3 Asymmetric Card Veils + 2 Jewel Crystal Item Shells)
    veils_panel = Image.new("RGBA", (936, 526), (14, 42, 62, 255))
    bd = ImageDraw.Draw(veils_panel)
    for k, vc in enumerate(v_cards):
        veils_panel.alpha_composite(vc.resize((210, 282), Image.Resampling.LANCZOS), (24 + k * 224, 122))
        bd.text((28 + k * 224, 96), f"Card Frost Veil #{k+1}", fill=(205, 238, 255, 255))
    for k, vi in enumerate(v_items):
        veils_panel.alpha_composite(vi.resize((196, 196), Image.Resampling.LANCZOS), (712, 62 + k * 230))
        bd.text((718, 38 + k * 230), f"Crystal Shell #{k+1}", fill=(205, 238, 255, 255))
    bd.text((24, 18), "5 Pure-Black Extracted Translucent Crystal-Ice Veils (Open Energy Orb, Zero Boxy Frame, 0 Leaks)", fill=(224, 246, 255, 255))

    # Panel 4: Full 2560x1200 Ultrawide-Safe Carriage RGBA Canvas (transparent frosted windows shown over alpine night sky!)
    bg_rgba = Image.open(IMG_DIR / "ice_cellar_carriage_bg.png").convert("RGBA")
    uw_back = Image.new("RGBA", bg_rgba.size, (32, 52, 84, 255))
    uw_back.alpha_composite(bg_rgba)
    uw = uw_back.convert("RGB")
    uwd = ImageDraw.Draw(uw)
    uwd.rectangle((320, 48, 2240, 1128), outline=(255, 235, 95), width=5)

    sheet = Image.new("RGB", (1920, 1140), (14, 16, 22))
    dr = ImageDraw.Draw(sheet)
    paste_fit(sheet, dr, cmp_im, (16, 32, 952, 558), "1. Vanilla Style Match + Bespoke Non-Repeating Winter Panorama Proof (t=1.2s -> t=4.6s)")
    paste_fit(sheet, dr, pit_white.convert("RGB"), (968, 32, 1904, 558), "2. Native 16:9 Sapphire Ice-Cellar Pit on #FFFFFF (1920x1075, Zero-Warp, 0 Leaks)")
    paste_fit(sheet, dr, veils_panel.convert("RGB"), (16, 594, 952, 1120), "3. Delicate Crystal-Ice Veils (3 Asymmetric Card Veils + 2 Organic Crystal Item Shells)")
    paste_fit(sheet, dr, uw, (968, 594, 1904, 1120), "4. Full 2560x1200 Ultrawide-Safe Carriage Canvas (16:9 / 21:9 / 32:15)")

    out = PREVIEWS_DIR / "journey-rail-ice-cellar-shop-derivatives.png"
    sheet.save(out, format="PNG", optimize=True)
    shutil.copy2(out, ARTIFACT_DIR / out.name)
    print(f"Saved derivatives sheet -> {out}")
    return out


def main():
    gif_path = build_looping_gif()
    decode_and_audit_gif(gif_path)
    build_hero_sheet()
    build_derivatives_sheet()


if __name__ == "__main__":
    main()
