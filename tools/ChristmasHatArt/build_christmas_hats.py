"""Extract, decontaminate, level, and articulate 3 STS2 matte-gouache Santa hat variants.

Outputs crisp RGBA sprites to `STS2_Things/images/vfx/christmas_hat/`:
  - santa_hat_left_base.png   + santa_hat_left_tail.png
  - santa_hat_right_base.png  + santa_hat_right_tail.png
  - santa_hat_perky_base.png  + santa_hat_perky_tail.png
Plus audit sheets in `tools/ChristmasHatArt/out/` showing:
  - 1:1 clean extraction on dark/light/checker backdrops
  - 5-angle pendulum swing strip (-28, -14, 0, +14, +28 deg) verifying zero seams!
"""
from __future__ import annotations

import json
import math
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
SRC_DIR = ROOT / "source_assets" / "christmas_hats"
OUT_TEX_DIR = ROOT / "images" / "vfx" / "christmas_hat"
AUDIT_DIR = Path(__file__).resolve().parent / "out"
EXTRACT_SCRIPT = Path(r"C:\Users\adner\.gemini\config\skills\sts2-monster-art\scripts\extract_monster_rgba.py")


def _load_font(size: int):
    for p in ("C:/Windows/Fonts/msyhbd.ttc", "C:/Windows/Fonts/arialbd.ttf"):
        if Path(p).is_file():
            try:
                return ImageFont.truetype(p, size)
            except OSError:
                pass
    return ImageFont.load_default()


def extract_clean_rgba(raw_path: Path, out_rgba: Path) -> Image.Image:
    out_rgba.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(
        [
            sys.executable,
            str(EXTRACT_SCRIPT),
            "--input",
            str(raw_path),
            "--chroma",
            "green",
            "--output",
            str(out_rgba),
            "--audit-sheet",
            str(out_rgba.with_name(out_rgba.stem + "_extract_audit.jpg")),
        ],
        check=True,
    )
    im = Image.open(out_rgba).convert("RGBA")
    # Extra gentle green-spill suppression on semi-transparent boundary pixels
    arr = np.array(im, dtype=np.float32)
    r, g, b, a = arr[..., 0], arr[..., 1], arr[..., 2], arr[..., 3]
    excess_g = g - np.maximum(r, b)
    spill = (a > 0) & (excess_g > 8.0)
    if np.any(spill):
        arr[..., 1][spill] = np.maximum(r[spill], b[spill]) + 2.0
    # Zero RGB where alpha == 0
    arr[a < 3.0] = 0.0
    clean = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")
    clean.save(out_rgba)
    return clean


def inspect_bbox(im: Image.Image) -> tuple[int, int, int, int]:
    arr = np.array(im)
    ys, xs = np.where(arr[..., 3] > 20)
    return int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())


def normalize_hat(im: Image.Image, level_rot_deg: float, target_brim_w: float) -> tuple[Image.Image, dict]:
    """Rotate so brim is level, scale to target brim width, place BrimAnchor at canvas (200, 290) on 400x360."""
    if abs(level_rot_deg) > 0.01:
        # PIL rotate is CCW positive; expand so zero clipping
        im = im.rotate(level_rot_deg, resample=Image.Resampling.BICUBIC, expand=True)

    arr = np.array(im)
    ys, xs = np.where(arr[..., 3] > 30)
    x0, x1, y0, y1 = int(xs.min()), int(xs.max()), int(ys.min()), int(ys.max())

    # Detect cream fur brim pixels (high luminance, low red-minus-blue saturation) near bottom 45%
    sub = arr[y0 : y1 + 1, x0 : x1 + 1]
    r = sub[..., 0].astype(np.float32)
    g = sub[..., 1].astype(np.float32)
    b = sub[..., 2].astype(np.float32)
    a = sub[..., 3]
    h = sub.shape[0]
    yy, xx = np.mgrid[0:h, 0 : sub.shape[1]]
    is_wool = (a > 120) & (g > 155) & (r > 175) & ((r - b) < 55) & (yy > h * 0.48)
    # Exclude pom-pom if it sits in bottom half on far side by selecting largest connected component of wool
    from collections import deque

    visited = np.zeros_like(is_wool, dtype=bool)
    best_comp = []
    # Downsample 4x for fast CC
    step = 4
    small = is_wool[::step, ::step]
    sh, sw = small.shape
    sv = np.zeros_like(small, dtype=bool)
    for sy in range(sh):
        for sx in range(sw):
            if small[sy, sx] and not sv[sy, sx]:
                q = deque([(sy, sx)])
                sv[sy, sx] = True
                comp = []
                while q:
                    cy, cx = q.popleft()
                    comp.append((cy * step, cx * step))
                    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                        ny, nx = cy + dy, cx + dx
                        if 0 <= ny < sh and 0 <= nx < sw and small[ny, nx] and not sv[ny, nx]:
                            sv[ny, nx] = True
                            q.append((ny, nx))
                if len(comp) > len(best_comp):
                    best_comp = comp

    brim_xs = [c[1] + x0 for c in best_comp]
    brim_ys = [c[0] + y0 for c in best_comp]
    brim_x0, brim_x1 = min(brim_xs), max(brim_xs)
    brim_w = max(1.0, float(brim_x1 - brim_x0))
    brim_cx = 0.5 * (brim_x0 + brim_x1)
    # Find underside arch center Y at brim_cx (+/- 8% width)
    mid_ys = [by for bx, by in zip(brim_xs, brim_ys) if abs(bx - brim_cx) <= brim_w * 0.12]
    # Use 88th percentile of brim Y in the center band so hat hugs scalp nicely (slightly overlapping hairline)
    brim_anchor_y = float(np.percentile(mid_ys, 82)) if mid_ys else float(max(brim_ys))

    scale = target_brim_w / brim_w
    new_w = max(1, int(round(im.width * scale)))
    new_h = max(1, int(round(im.height * scale)))
    scaled = im.resize((new_w, new_h), Image.Resampling.LANCZOS)

    canvas_w, canvas_h = 380, 340
    anchor_x, anchor_y = 190, 286
    paste_x = int(round(anchor_x - brim_cx * scale))
    paste_y = int(round(anchor_y - brim_anchor_y * scale))

    canvas = Image.new("RGBA", (canvas_w, canvas_h), (0, 0, 0, 0))
    canvas.alpha_composite(scaled, (paste_x, paste_y))

    return canvas, {
        "canvas_w": canvas_w,
        "canvas_h": canvas_h,
        "brim_anchor": [anchor_x, anchor_y],
        "brim_width": round(target_brim_w, 1),
        "raw_brim_w": round(brim_w, 1),
        "scale": round(scale, 4),
    }


def split_base_and_tail_poly(
    hat: Image.Image,
    pivot: tuple[float, float],
    tail_poly: list[tuple[float, float]],
    joint_radius: float,
    feather: float,
) -> tuple[Image.Image, Image.Image]:
    """Split normalized RGBA hat into seamless `base` (front dome + intact brim) & `tail` (behind dome, pivoted).

    - `base` keeps 100% of pixels OUTSIDE `tail_poly` (so the fur brim & dome are NEVER clipped!).
    - `tail` keeps 100% of pixels INSIDE `tail_poly` PLUS a circular overlap disc of `joint_radius`
      centered at `pivot` (masked to the hat's own alpha) so rotating `tail` behind `base` by +/-26 deg
      never opens a gap or notch!
    """
    from PIL import ImageFilter

    arr = np.array(hat, dtype=np.float32)
    h, w = arr.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    px, py = pivot

    # Rasterize closed tail polygon with crisp 1.5px anti-aliased crease
    mask_im = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask_im).polygon(tail_poly, fill=255)
    mask_soft = np.array(mask_im.filter(ImageFilter.GaussianBlur(radius=1.5)), dtype=np.float32) / 255.0

    # Base = everything OUTSIDE tail_poly (strictly front layer -> crisp crease edge, 100% intact brim)
    base_w = np.clip(1.0 - mask_soft, 0.0, 1.0)

    # Circular overlap lobe around pivot (tucked behind base!)
    dist = np.hypot(xx - px, yy - py)
    t = np.clip((dist - (joint_radius - feather)) / max(1e-5, feather), 0.0, 1.0)
    lobe = 1.0 - (t * t * (3.0 - 2.0 * t))

    # Tail = tail_poly UNION circular overlap lobe (strictly within hat's own alpha)
    tail_w = np.clip(np.maximum(mask_soft, lobe), 0.0, 1.0)

    base_arr = arr.copy()
    base_arr[..., 3] = np.clip(arr[..., 3] * base_w, 0, 255)
    base_arr[base_arr[..., 3] < 2.0] = 0.0

    tail_arr = arr.copy()
    tail_arr[..., 3] = np.clip(arr[..., 3] * tail_w, 0, 255)
    tail_arr[tail_arr[..., 3] < 2.0] = 0.0

    # Keep only the single largest connected component in `tail` (eliminates any stray brim slivers)
    from collections import deque

    tmask = tail_arr[..., 3] > 2.0
    th, tw = tmask.shape
    vis = np.zeros_like(tmask, dtype=bool)
    best_cc: list[tuple[int, int]] = []
    for y in range(th):
        for x in range(tw):
            if tmask[y, x] and not vis[y, x]:
                q = deque([(y, x)])
                vis[y, x] = True
                cc = []
                while q:
                    cy, cx = q.popleft()
                    cc.append((cy, cx))
                    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                        ny, nx = cy + dy, cx + dx
                        if 0 <= ny < th and 0 <= nx < tw and tmask[ny, nx] and not vis[ny, nx]:
                            vis[ny, nx] = True
                            q.append((ny, nx))
                if len(cc) > len(best_cc):
                    best_cc = cc
    keep = np.zeros_like(tmask, dtype=bool)
    for cy, cx in best_cc:
        keep[cy, cx] = True
    tail_arr[~keep] = 0.0

    return (
        Image.fromarray(base_arr.astype(np.uint8), "RGBA"),
        Image.fromarray(tail_arr.astype(np.uint8), "RGBA"),
    )


def compose_pivoted(
    base: Image.Image,
    tail: Image.Image,
    pivot: tuple[float, float],
    angle_deg: float,
    tail_behind: bool,
) -> Image.Image:
    """Compose base + tail rotated by angle_deg (CW positive in Godot Y-down) around pivot."""
    canvas = Image.new("RGBA", base.size, (0, 0, 0, 0))
    # PIL rotate is CCW positive, so pass -angle_deg for Godot CW positive
    rot_tail = tail.rotate(-angle_deg, resample=Image.Resampling.BICUBIC, center=pivot)
    if tail_behind:
        canvas.alpha_composite(rot_tail)
        canvas.alpha_composite(base)
    else:
        canvas.alpha_composite(base)
        canvas.alpha_composite(rot_tail)
    return canvas


def main() -> None:
    OUT_TEX_DIR.mkdir(parents=True, exist_ok=True)
    AUDIT_DIR.mkdir(parents=True, exist_ok=True)

    # First pass: extract & normalize all 3 variants so we can inspect exact pixel coordinates if needed
    specs = [
        {
            "id": "left",
            "raw": SRC_DIR / "santa_hat_v1_left_raw.jpg",
            "level_rot_deg": -17.0,
            "target_brim_w": 200.0,
            "pivot": (126.0, 186.0),
            "tail_poly": [(20, 140), (128, 152), (104, 214), (88, 240), (20, 266)],
            "joint_radius": 32.0,
            "feather": 6.0,
            "tail_behind": True,
        },
        {
            "id": "right",
            "raw": SRC_DIR / "santa_hat_v1_right_raw.jpg",
            "level_rot_deg": 7.0,
            "target_brim_w": 200.0,
            "pivot": (284.0, 166.0),
            "tail_poly": [(282, 134), (376, 134), (376, 254), (305, 254), (296, 192)],
            "joint_radius": 32.0,
            "feather": 6.0,
            "tail_behind": True,
        },
        {
            "id": "perky",
            "raw": SRC_DIR / "santa_hat_v1_perky_raw.jpg",
            "level_rot_deg": 0.0,
            "target_brim_w": 192.0,
            "pivot": (162.0, 92.0),
            "tail_poly": [(50, 56), (168, 62), (144, 114), (136, 174), (50, 174)],
            "joint_radius": 26.0,
            "feather": 6.0,
            "tail_behind": True,
        },
    ]

    meta_out = {}
    audit_rows = []

    for sp in specs:
        vid = sp["id"]
        clean_path = AUDIT_DIR / f"clean_{vid}.png"
        clean_im = extract_clean_rgba(sp["raw"], clean_path)
        norm_im, info = normalize_hat(clean_im, sp["level_rot_deg"], sp["target_brim_w"])
        norm_im.save(AUDIT_DIR / f"norm_{vid}.png")

        # Draw diagnostic polygon & pivot on norm image
        diag = Image.new("RGBA", norm_im.size, (26, 30, 42, 255))
        diag.alpha_composite(norm_im)
        dd = ImageDraw.Draw(diag)
        ax, ay = info["brim_anchor"]
        px, py = sp["pivot"]
        dd.polygon(sp["tail_poly"], outline=(255, 220, 60, 255), width=2)
        jr = sp["joint_radius"]
        dd.ellipse((px - jr, py - jr, px + jr, py + jr), outline=(80, 255, 160, 200), width=1)
        dd.ellipse((px - 4, py - 4, px + 4, py + 4), fill=(80, 255, 160, 255), outline=(0, 0, 0, 255))
        dd.line((ax - 100, ay, ax + 100, ay), fill=(100, 200, 255, 255), width=2)
        dd.ellipse((ax - 5, ay - 5, ax + 5, ay + 5), fill=(255, 80, 120, 255), outline=(0, 0, 0, 255))
        diag.save(AUDIT_DIR / f"diag_{vid}.png")

        base_im, tail_im = split_base_and_tail_poly(
            norm_im,
            sp["pivot"],
            sp["tail_poly"],
            sp["joint_radius"],
            sp["feather"],
        )

        # Save base & tail centered cleanly on their exact Godot anchors:
        #   base.png: 380x340, drawn with Sprite2D.Offset = (-anchor_x, -anchor_y) -> (0,0) IS BrimAnchor!
        #   tail.png: 380x340, drawn on TailPivot at (px - ax, py - ay) with Sprite2D.Offset = (-px, -py)!
        # Even cleaner: trim empty borders while computing exact Sprite2D offset so textures are compact (~256px)!
        def save_trimmed(im_rgba: Image.Image, origin_xy: tuple[float, float], out_path: Path):
            bx0, by0, bx1, by1 = inspect_bbox(im_rgba)
            pad = 4
            bx0 = max(0, bx0 - pad)
            by0 = max(0, by0 - pad)
            bx1 = min(im_rgba.width - 1, bx1 + pad)
            by1 = min(im_rgba.height - 1, by1 + pad)
            crop = im_rgba.crop((bx0, by0, bx1 + 1, by1 + 1))
            crop.save(out_path, optimize=True)
            # In Godot Sprite2D (Centered=false), Offset = (bx0 - origin_x, by0 - origin_y)
            return {
                "path": f"res://images/vfx/christmas_hat/{out_path.name}",
                "size": [crop.width, crop.height],
                "offset": [round(bx0 - origin_xy[0], 2), round(by0 - origin_xy[1], 2)],
            }

        base_meta = save_trimmed(base_im, (ax, ay), OUT_TEX_DIR / f"santa_hat_{vid}_base.png")
        tail_meta = save_trimmed(tail_im, (px, py), OUT_TEX_DIR / f"santa_hat_{vid}_tail.png")

        meta_out[vid] = {
            "brim_width": info["brim_width"],
            "tail_pivot_from_brim": [round(px - ax, 2), round(py - ay, 2)],
            "tail_behind": sp["tail_behind"],
            "base": base_meta,
            "tail": tail_meta,
        }

        # Render 5-angle pendulum swing row + diag
        row_imgs = [diag]
        for ang in (-26.0, -13.0, 0.0, 13.0, 26.0):
            comp = compose_pivoted(base_im, tail_im, sp["pivot"], ang, sp["tail_behind"])
            bg = Image.new("RGBA", comp.size, (26, 30, 42, 255))
            bg.alpha_composite(comp)
            row_imgs.append(bg)
        audit_rows.append((vid, row_imgs))

    (AUDIT_DIR / "hat_rig_meta.json").write_text(json.dumps(meta_out, indent=2), encoding="utf-8")

    # Assemble combined swing audit board
    cell_w, cell_h = 260, 232
    cols = 6
    rows = len(audit_rows)
    hdr = 38
    lbl_h = 22
    board = Image.new("RGB", (cols * cell_w, hdr + rows * (cell_h + lbl_h)), (18, 20, 28))
    bdr = ImageDraw.Draw(board)
    f_hdr = _load_font(16)
    f_lbl = _load_font(12)
    bdr.rectangle((0, 0, board.width - 1, hdr - 1), fill=(36, 32, 44))
    bdr.text((12, 9), "STS2 Santa Hat 3-Variant Articulation & Pendulum Swing Audit (Zero-Seam Check)", fill=(246, 228, 192), font=f_hdr)
    col_labels = ["Pivot/Cut Diag", "Swing -26 deg", "Swing -13 deg", "Rest 0 deg", "Swing +13 deg", "Swing +26 deg"]
    for ri, (vid, imgs) in enumerate(audit_rows):
        for ci, im in enumerate(imgs):
            thumb = im.convert("RGB").resize((cell_w, cell_h), Image.Resampling.LANCZOS)
            x0, y0 = ci * cell_w, hdr + ri * (cell_h + lbl_h)
            board.paste(thumb, (x0, y0))
            bdr.rectangle((x0, y0, x0 + cell_w - 1, y0 + cell_h - 1), outline=(72, 68, 80), width=1)
            bdr.text((x0 + 8, y0 + cell_h + 3), f"{vid} · {col_labels[ci]}", fill=(232, 224, 210), font=f_lbl)
    board_path = AUDIT_DIR / "santa_hat_swing_audit.png"
    board.save(board_path, optimize=True)
    print("Saved audit board:", board_path)
    print(json.dumps(meta_out, indent=2))


if __name__ == "__main__":
    main()
