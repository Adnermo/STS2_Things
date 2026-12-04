import shutil
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

ART_DIR = Path(r"C:\Users\adner\.gemini\antigravity\brain\3478b739-be95-4b23-b142-b8a819ed1ed5")
VANILLA_DIR = Path(r"D:\Things\Things-Workspace\STS2-V111")
MOD_ROOT = Path(r"D:\Things\Things-Workspace\STS2_Things")
ARCHIVE_ROOT = MOD_ROOT / "source_assets" / "events_quests_20261202"
PREVIEW_DIR = ARCHIVE_ROOT / "previews"
PREVIEW_DIR.mkdir(parents=True, exist_ok=True)

CARDS = [
    ("things_bounty_notice.png", "quest_v2_bounty_notice_1796230813968.jpg", 0.08, 0.06),
    ("things_express_mail.png", "quest_v2_express_mail_1796230399336.jpg", 0.04, 0.04),
    ("things_star_blank_quest.png", "quest_v2_star_blank_1796230455980.jpg", 0.06, 0.05),
    ("things_broken_finch_quest.png", "quest_v2_broken_finch_1796230537555.jpg", 0.07, 0.05),
    ("things_stamp_book_quest.png", "quest_v2_stamp_book_1796230545390.jpg", 0.07, 0.05),
]

REST_BUTTONS = [
    # (out_name, src_jpg, pad_top_bottom_frac, border_rgb)
    ("option_things_forge_star.png", "rest_v5_forge_star_1796232614258.jpg", 0.00, (36, 44, 78)),
    ("option_things_wind_finch.png", "rest_v5_wind_finch_1796232619023.jpg", 0.00, (34, 76, 74)),
    ("option_things_overclock_finch.png", "rest_v5_overclock_finch_1796232615931.jpg", 0.00, (66, 44, 102)),
]


def edge_pad_image(im: Image.Image, pad_y_frac: float, pad_x_frac: float) -> Image.Image:
    """Seamlessly extend flat graphic outer edges by replicating border rows/cols."""
    arr = np.array(im.convert("RGB"))
    h, w, _ = arr.shape
    py = int(round(h * pad_y_frac))
    px = int(round(w * pad_x_frac))
    padded = np.pad(arr, ((py, py), (px, px), (0, 0)), mode="edge")
    return Image.fromarray(padded, mode="RGB")


def cover_resize(im: Image.Image, tw: int, th: int) -> Image.Image:
    target_ratio = tw / th
    cur_ratio = im.width / im.height
    if cur_ratio > target_ratio:
        new_w = int(round(im.height * target_ratio))
        left = (im.width - new_w) // 2
        im = im.crop((left, 0, left + new_w, im.height))
    else:
        new_h = int(round(im.width / target_ratio))
        top = (im.height - new_h) // 2
        im = im.crop((0, top, im.width, top + new_h))
    return im.resize((tw, th), Image.Resampling.LANCZOS)


def pack_quest_cards():
    out_dir = MOD_ROOT / "images" / "packed" / "card_portraits" / "quest"
    raw_archive = ARCHIVE_ROOT / "cards_v2_raw"
    out_dir.mkdir(parents=True, exist_ok=True)
    raw_archive.mkdir(parents=True, exist_ok=True)
    (ARCHIVE_ROOT / "cards").mkdir(parents=True, exist_ok=True)

    packed_imgs = []
    for out_name, src_name, py_f, px_f in CARDS:
        src_path = ART_DIR / src_name
        shutil.copy2(src_path, raw_archive / src_name)
        im = Image.open(src_path).convert("RGB")
        if py_f > 0 or px_f > 0:
            im = edge_pad_image(im, py_f, px_f)
        out_im = cover_resize(im, 1000, 760).convert("RGBA")
        out_path = out_dir / out_name
        out_im.save(out_path)
        shutil.copy2(out_path, ARCHIVE_ROOT / "cards" / out_name)
        packed_imgs.append((out_name, out_im.convert("RGB")))
        print(f"Packed Quest card {out_name}: {out_im.size}")

    # Blind-comparison sheet: Top row 4 vanilla (spoils_map, lantern_key, byrdonis_egg, discovery),
    # Bottom row our 5 new Quest cards!
    vanilla_paths = [
        VANILLA_DIR / "images/packed/card_portraits/quest/spoils_map.png",
        VANILLA_DIR / "images/packed/card_portraits/quest/lantern_key.png",
        VANILLA_DIR / "images/packed/card_portraits/quest/byrdonis_egg.png",
        VANILLA_DIR / "images/packed/card_portraits/colorless/discovery.png",
    ]
    tw, th, gap = 360, 274, 14
    cols = 5
    sheet = Image.new("RGB", (tw * cols + gap * (cols + 1), th * 2 + gap * 3), (18, 21, 28))
    for i, vp in enumerate(vanilla_paths):
        vim = Image.open(vp).convert("RGB").resize((tw, th), Image.Resampling.LANCZOS)
        sheet.paste(vim, (gap + i * (tw + gap), gap))
    for i, (_, mim) in enumerate(packed_imgs):
        sheet.paste(mim.resize((tw, th), Image.Resampling.LANCZOS), (gap + i * (tw + gap), gap * 2 + th))
    sheet_path = PREVIEW_DIR / "v2_cards_vs_vanilla.jpg"
    sheet.save(sheet_path, quality=92)
    print(f"Saved card comparison sheet: {sheet_path}")


def pack_rest_site_buttons():
    out_dir = MOD_ROOT / "images" / "ui" / "rest_site"
    raw_archive = ARCHIVE_ROOT / "rest_site_v2_raw"
    out_dir.mkdir(parents=True, exist_ok=True)
    raw_archive.mkdir(parents=True, exist_ok=True)
    (ARCHIVE_ROOT / "rest_site").mkdir(parents=True, exist_ok=True)
    (ARCHIVE_ROOT / "cards").mkdir(parents=True, exist_ok=True)

    # Extract EXACT official 256x169 torn-edge silhouette from vanilla option_heal.png!
    vanilla_heal = Image.open(VANILLA_DIR / "images/ui/rest_site/option_heal.png").convert("RGBA")
    w, h = vanilla_heal.size
    assert (w, h) == (256, 169), f"Unexpected vanilla size {(w, h)}"
    outer_alpha_u8 = np.array(vanilla_heal)[:, :, 3]
    outer_alpha = outer_alpha_u8.astype(np.float32) / 255.0

    # Vanilla torn outer ink frame is ~4px thick around the deckled alpha silhouette
    alpha_img = Image.fromarray(outer_alpha_u8, mode="L")
    eroded_img = alpha_img.filter(ImageFilter.MinFilter(size=9))  # 4px inward
    eroded_soft = eroded_img.filter(ImageFilter.GaussianBlur(radius=0.75))
    inner_mask = np.array(eroded_soft, dtype=np.float32) / 255.0

    # Subtle authentic corner speckle grain (very light, matching vanilla rest site paper feel)
    rng = np.random.default_rng(2026)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dx = np.minimum(xx, w - 1 - xx) / 36.0
    dy = np.minimum(yy, h - 1 - yy) / 28.0
    edge_prox = np.clip(1.0 - np.minimum(dx, dy), 0.0, 1.0) ** 1.6
    speckle = (rng.random((h, w)) < (0.045 * edge_prox)).astype(np.float32)
    speckle_dark = 1.0 - 0.16 * speckle

    packed_buttons = []
    for out_name, src_name, pad_f, border_rgb in REST_BUTTONS:
        src_path = ART_DIR / src_name
        shutil.copy2(src_path, raw_archive / src_name)
        im = Image.open(src_path).convert("RGB")
        if pad_f > 0:
            im = edge_pad_image(im, pad_f, pad_f)
        art = cover_resize(im, w, h)
        art_arr = np.array(art, dtype=np.float32) * speckle_dark[:, :, None]

        # Blend art inside inner_mask, dark-tinted torn border ring between inner_mask & outer_alpha
        b_col = np.array(border_rgb, dtype=np.float32)[None, None, :]
        # Subtle outer-most dark rim inside the border for crisp pop against campfire darkness
        rgb = art_arr * inner_mask[:, :, None] + b_col * (1.0 - inner_mask[:, :, None])

        out_arr = np.zeros((h, w, 4), dtype=np.uint8)
        out_arr[:, :, :3] = np.clip(rgb, 0, 255).astype(np.uint8)
        out_arr[:, :, 3] = outer_alpha_u8
        out_im = Image.fromarray(out_arr, mode="RGBA")
        out_path = out_dir / out_name
        out_im.save(out_path)
        shutil.copy2(out_path, ARCHIVE_ROOT / "rest_site" / out_name)
        packed_buttons.append((out_name, out_im))
        print(f"Packed RestSite button {out_name}: {out_im.size}")

    # Blind-comparison sheet: Top row vanilla (heal, smith, dig, cook),
    # Bottom row vanilla (lift) + our 3 new buttons!
    top_names = ["option_heal.png", "option_smith.png", "option_dig.png", "option_cook.png"]
    gap = 16
    sheet = Image.new("RGBA", (w * 4 + gap * 5, h * 2 + gap * 3), (22, 26, 35, 255))
    for i, n in enumerate(top_names):
        vim = Image.open(VANILLA_DIR / "images/ui/rest_site" / n).convert("RGBA")
        sheet.alpha_composite(vim, (gap + i * (w + gap), gap))
    lift_im = Image.open(VANILLA_DIR / "images/ui/rest_site/option_lift.png").convert("RGBA")
    sheet.alpha_composite(lift_im, (gap, gap * 2 + h))
    for i, (_, mim) in enumerate(packed_buttons):
        sheet.alpha_composite(mim, (gap + (i + 1) * (w + gap), gap * 2 + h))
    sheet_path = PREVIEW_DIR / "v2_rest_vs_vanilla.png"
    sheet.convert("RGB").save(sheet_path)
    print(f"Saved rest button comparison sheet: {sheet_path}")


if __name__ == "__main__":
    pack_quest_cards()
    pack_rest_site_buttons()
