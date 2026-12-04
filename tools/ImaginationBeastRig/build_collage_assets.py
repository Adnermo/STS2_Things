"""Build all Dark Vintage Scrapbook Collage art assets & native Spine 4.2 'collage' skin
for 想象之兽 (Beast of Imagination):
  1. 1:1 aligned Collage Corridor (`images/rooms/imagination_beast/collage_corridor.png`, 2048x960 RGB)
     + quantized paper-cutout motion flow map (`collage_corridor_flow.png`, 1024x480 RGBA)
  2. Collage Paper-Theatre Sky Panorama (`images/rooms/imagination_beast/collage_sky_panorama.png`, 2048x960 RGB)
     + cutout cloud drift flow map (`collage_sky_flow.png`, 1024x480 RGBA)
  3. Native Spine 4.2 'collage' skin packed as page 2 (`imagination_beast_collage.png`) in
     `STS2_Things/animations/monsters/imagination_beast/imagination_beast.{atlas,spatlas,spjson}`
     without altering the existing 'default' Starry Night skin or any 39-bone 60Hz animations.
  4. Hand-torn vintage paper scrap card patches (`images/vfx/ui/card/collaged/*.png`) for ThingsCollaged.
"""
from __future__ import annotations

import copy
import json
import math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
WORK = HERE / "work"
COLLAGE_WORK = WORK / "collage"
COLLAGE_PARTS_DIR = COLLAGE_WORK / "parts"
REPO_ROOT = HERE.parents[1]
SRC_DIR = REPO_ROOT / "source_assets" / "imagination_beast_collage"
ROOM_OUT = REPO_ROOT / "images" / "rooms" / "imagination_beast"
SPINE_OUT = REPO_ROOT / "STS2_Things" / "animations" / "monsters" / "imagination_beast"
CARD_OUT = REPO_ROOT / "images" / "vfx" / "ui" / "card" / "collaged"
THEATRE_OUT = REPO_ROOT / "images" / "vfx" / "imagination_beast" / "collage"
BASE_CORRIDOR = REPO_ROOT / "images" / "rooms" / "journey_corridor" / "journey_corridor_01_interior.png"
BASE_WINDOW_MASK = REPO_ROOT / "images" / "rooms" / "journey_corridor" / "journey_corridor_01_window_mask.png"


def bleed_transparent_rgb(rgba: np.ndarray, iterations: int = 6) -> np.ndarray:
    out = rgba.astype(np.float32).copy()
    known = out[:, :, 3] > 0
    col = out[:, :, :3].copy()
    for _ in range(iterations):
        dil = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        new_px = dil & (~known)
        if not new_px.any():
            break
        s = cv2.blur(col * known[:, :, None], (3, 3))
        c = cv2.blur(known.astype(np.float32), (3, 3))
        col[new_px] = s[new_px] / np.maximum(c[new_px, None], 1e-6)
        known = dil
    out[:, :, :3] = col
    return np.clip(out, 0, 255).astype(np.uint8)


def chroma_key_green_decontaminated(rgb: np.ndarray) -> np.ndarray:
    """Clean #00FF00 chroma-key extraction with 3px inward foreground decontamination."""
    rf = rgb[:, :, 0].astype(np.float32)
    gf = rgb[:, :, 1].astype(np.float32)
    bf = rgb[:, :, 2].astype(np.float32)

    # Excess green metric: pure #00FF00 gives 255; dark indigo/sepia/cream/crimson give <= 20
    excess_g = gf - np.maximum(rf, bf)
    # Soft matte around edge transition [28..76]
    bg_prob = np.clip((excess_g - 26.0) / 48.0, 0.0, 1.0)
    alpha = 1.0 - bg_prob

    # Keep only the main connected foreground body + remove tiny stray specs
    fg_bin = (alpha > 0.35).astype(np.uint8)
    # Close tiny 1px pinholes inside torn white edges
    fg_bin = cv2.morphologyEx(fg_bin, cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8))
    n_cc, labels, stats, _ = cv2.connectedComponentsWithStats(fg_bin)
    keep = np.zeros_like(fg_bin)
    for i in range(1, n_cc):
        if stats[i, cv2.CC_STAT_AREA] >= 400:
            keep[labels == i] = 1
    # Allow 2px soft fringe strictly hugging kept components
    keep_dil = cv2.dilate(keep, np.ones((5, 5), np.uint8)) > 0
    alpha = np.where(keep_dil, alpha, 0.0)
    # Sharpen slightly to remove faint outer shadow haze against green screen
    alpha = np.clip((alpha - 0.14) / 0.78, 0.0, 1.0)
    alpha_u8 = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)

    # 3px inward foreground color decontamination (replaces green-spill border pixels with pure interior ink/paper color)
    pure_fg = (alpha_u8 >= 242) & (excess_g < 18.0)
    clean_rgb = rgb.astype(np.float32).copy()
    known = pure_fg.copy()
    for _ in range(5):
        dil = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        ring = dil & (~known)
        if not ring.any():
            break
        s = cv2.blur(clean_rgb * known[:, :, None], (5, 5))
        c = cv2.blur(known.astype(np.float32), (5, 5))
        repl = s / np.maximum(c[:, :, None], 1e-6)
        # Only replace pixels that have green spill or semi-transparent edge
        need_fix = ring & ((alpha_u8 < 245) | (excess_g > 12.0))
        clean_rgb[need_fix] = repl[need_fix]
        known = dil

    # Final subtle despill clamp: green never exceeds max(R, B) + 8 on semi-transparent boundary
    edge_band = (alpha_u8 > 0) & (alpha_u8 < 250)
    max_rb = np.maximum(clean_rgb[:, :, 0], clean_rgb[:, :, 2])
    clean_rgb[:, :, 1] = np.where(edge_band, np.minimum(clean_rgb[:, :, 1], max_rb + 6.0), clean_rgb[:, :, 1])

    out = np.dstack([np.clip(clean_rgb, 0, 255).astype(np.uint8), alpha_u8])
    return out


# ==============================================================================
# 1. COLLAGE CORRIDOR (2048x960) & SKY PANORAMA (2048x960) + FLOW MAPS
# ==============================================================================
def build_collage_corridor_and_sky() -> None:
    ROOM_OUT.mkdir(parents=True, exist_ok=True)
    COLLAGE_WORK.mkdir(parents=True, exist_ok=True)

    # --- 1A. Corridor 1:1 alignment against journey_corridor_01_interior.png ---
    raw_corr = Image.open(SRC_DIR / "collage_corridor_raw.png").convert("RGB")
    resized = np.array(raw_corr.resize((2048, 960), Image.Resampling.LANCZOS))

    # Measure exact vertical offset in upper architectural half vs journey_corridor_01_interior.png
    ref_rgba = np.array(Image.open(BASE_CORRIDOR).convert("RGBA"))
    ref_gray = cv2.Canny(cv2.cvtColor(ref_rgba[:, :, :3], cv2.COLOR_RGB2GRAY), 60, 150)
    col_gray = cv2.Canny(cv2.cvtColor(resized, cv2.COLOR_RGB2GRAY), 60, 150)
    (dx, dy), _ = cv2.phaseCorrelate(ref_gray[:430].astype(np.float32), col_gray[:430].astype(np.float32))
    shift_x = float(np.clip(-dx, -6.0, 6.0))
    shift_y = float(np.clip(-dy, -14.0, 14.0))

    # Smoothly taper the small ~7px upper-half shift to 0 across the floor so bottom shadow stays locked
    H, W = 960, 2048
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    taper = np.clip(1.0 - (yy - 430.0) / 380.0, 0.0, 1.0)
    map_x = np.clip(xx - shift_x * taper, 0, W - 1)
    map_y = np.clip(yy - shift_y * taper, 0, H - 1)
    aligned = cv2.remap(resized, map_x, map_y, interpolation=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)

    # Subtle warm Victorian candlelit richness + bottom-edge framing shadow matching STS2 combat HUD safety (y >= 88%)
    aligned_f = aligned.astype(np.float32)
    # Gentle warm antique S-curve contrast lift (preserves crisp figure-ground readability for Ironclad & Beast!)
    aligned_f = np.clip((aligned_f - 128.0) * 1.05 + 128.0, 0.0, 255.0)
    aligned_f[:, :, 0] = np.clip(aligned_f[:, :, 0] * 1.03, 0.0, 255.0)
    aligned_f[:, :, 1] = np.clip(aligned_f[:, :, 1] * 1.01, 0.0, 255.0)
    bot_shadow = np.clip((yy / H - 0.87) / 0.13, 0.0, 1.0) ** 1.6
    aligned_f = aligned_f * (1.0 - bot_shadow[:, :, None] * 0.58)
    aligned_u8 = np.clip(aligned_f, 0, 255).astype(np.uint8)
    Image.fromarray(aligned_u8, "RGB").save(ROOM_OUT / "collage_corridor.png", optimize=True)

    # Visual alignment audit sheet: composite aligned collage corridor strictly through stone interior alpha
    # over a bright teal window check backdrop so any arch/tracery mismatch is immediately visible!
    ref_a = ref_rgba[:, :, 3:4].astype(np.float32) / 255.0
    check_bg = np.full((H, W, 3), (38, 92, 108), dtype=np.float32)
    comp_audit = check_bg * (1.0 - ref_a) + aligned_u8.astype(np.float32) * ref_a
    # Also draw faint reference edges in cyan to inspect arch alignment
    edge_ov = (ref_gray > 0)
    audit_vis = np.clip(comp_audit, 0, 255).astype(np.uint8)
    audit_vis[edge_ov] = (audit_vis[edge_ov].astype(np.float32) * 0.65 + np.array([70, 220, 240]) * 0.35).astype(np.uint8)
    Image.fromarray(audit_vis).resize((1280, 600), Image.Resampling.LANCZOS).save(
        COLLAGE_WORK / "collage_corridor_alignment_audit.png"
    )

    # --- 1B. Corridor cutout motion/flow map (1024x480 RGBA) ---
    # Encodes subtle quantized paper-cutout sway directions on upper wall patches & lantern halos,
    # keeping floor standing plane calm and steady!
    fw, fh = 1024, 480
    fy, fx = np.mgrid[0:fh, 0:fw].astype(np.float32)
    ux = fx / fw
    uy = fy / fh
    # Quantized collage cell grid (14 x 7 patches) so neighboring paper scraps jitter as rigid cutouts
    cell_x = np.floor(ux * 14.0)
    cell_y = np.floor(uy * 7.0)
    hval = np.sin(cell_x * 12.9898 + cell_y * 78.233) * 43758.5453
    hval = hval - np.floor(hval)
    ang = hval * math.tau
    vx = np.cos(ang) * 0.5 + 0.5
    vy = np.sin(ang) * 0.5 + 0.5
    # Higher cutout liveliness on upper walls/lanterns, calm floor below horizon (uy > 0.44)
    wall_mob = np.clip(1.0 - (uy - 0.36) / 0.14, 0.0, 1.0)
    coh = 0.22 + 0.68 * wall_mob
    # Radial order from right-center boss location
    order = np.clip(np.hypot((ux - 0.65) * 1.4, uy - 0.46) / 1.15, 0.0, 1.0)
    corr_flow = np.dstack([
        np.clip(vx * 255.0, 0, 255).astype(np.uint8),
        np.clip(vy * 255.0, 0, 255).astype(np.uint8),
        np.clip(coh * 255.0, 0, 255).astype(np.uint8),
        np.clip(order * 255.0, 0, 255).astype(np.uint8),
    ])
    Image.fromarray(corr_flow, "RGBA").save(ROOM_OUT / "collage_corridor_flow.png", optimize=True)

    # --- 1C. Collage Sky Panorama (2048x960 RGB) ---
    # journey_sky_backdrop.gdshader samples y in [0.004..0.475] inside the 4 Gothic windows,
    # with horizontal +0.032 phase offset. Pack sky+moon+clouds+spires (raw y=0..69%) into y=0..48.5%!
    raw_sky = np.array(Image.open(SRC_DIR / "collage_sky_raw.png").convert("RGB"))
    sh, sw = raw_sky.shape[:2]
    upper_cut = int(round(sh * 0.695))
    sky_hero = cv2.resize(raw_sky[:upper_cut, :], (2048, 466), interpolation=cv2.INTER_LANCZOS4)
    sky_lower = cv2.resize(raw_sky[upper_cut:, :], (2048, 960 - 466), interpolation=cv2.INTER_LANCZOS4)
    pano = np.vstack([sky_hero, sky_lower])
    # Counter-shift x slightly so the brass-ringed crescent moon lands cleanly inside Gothic Arch 3!
    # In raw_sky moon center is ~x=0.65; in corridor Arch 3 is at u=0.625 -> pano_uv = mix(0.055, 0.945, fract(0.625 + 0.032)) = 0.640!
    # That's ALREADY dead-center inside Gothic Arch 3!! Keep zero wrap seam!
    Image.fromarray(pano, "RGB").save(ROOM_OUT / "collage_sky_panorama.png", optimize=True)

    # Sky flow map (1024x480 RGBA): gentle horizontal cloud-strip cutout drift + circular spin around moon!
    s_vx = np.full((fh, fw), 0.85, dtype=np.float32)  # rightward cutout cloud drift
    s_vy = np.full((fh, fw), 0.50, dtype=np.float32)
    s_coh = np.full((fh, fw), 0.72, dtype=np.float32)
    # Circular clockwork swirl around moon center (ux=0.65, uy=0.20)
    mdx = (ux - 0.65) * 2.133
    mdy = uy - 0.20
    mr = np.hypot(mdx, mdy)
    moon_ring = np.clip(1.0 - np.abs(mr - 0.14) / 0.12, 0.0, 1.0)
    tang_x = (-mdy / np.maximum(mr, 1e-4)) * 0.5 + 0.5
    tang_y = (mdx / np.maximum(mr, 1e-4)) * 0.5 + 0.5
    s_vx = s_vx * (1.0 - moon_ring) + tang_x * moon_ring
    s_vy = s_vy * (1.0 - moon_ring) + tang_y * moon_ring
    s_coh = np.clip(s_coh + moon_ring * 0.25, 0.0, 1.0)
    sky_flow = np.dstack([
        np.clip(s_vx * 255.0, 0, 255).astype(np.uint8),
        np.clip(s_vy * 255.0, 0, 255).astype(np.uint8),
        np.clip(s_coh * 255.0, 0, 255).astype(np.uint8),
        np.full((fh, fw), 255, dtype=np.uint8),
    ])
    Image.fromarray(sky_flow, "RGBA").save(ROOM_OUT / "collage_sky_flow.png", optimize=True)
    print(f"[Corridor & Sky] shift=({shift_x:.2f}, {shift_y:.2f}) -> saved collage_corridor/sky + flow maps.")


# ==============================================================================
# 2. COLLAGE WHALE SPINE 4.2 SKIN ('collage') PACKED INTO IMAGINATION_BEAST
# ==============================================================================
def paint_collage_ribbon(
    w: int,
    h: int,
    base_rgb: tuple[int, int, int],
    accent_rgb: tuple[int, int, int],
    stripe_rgb: tuple[int, int, int],
    seed: int,
    wave_amp: float = 18.0,
    thickness: float = 18.0,
    halftone: bool = True,
) -> Image.Image:
    """Hand-torn vintage paper & fabric ribbon strip with crisp white deckle edges & stitch marks."""
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u = xx / max(w - 1, 1)
    center_y = h * 0.5 + np.sin(u * math.tau * 1.15 + seed * 0.3) * wave_amp * np.sin(u * math.pi)
    taper = np.maximum(0.0, np.sin(np.clip(u, 0.0, 1.0) * math.pi)) ** 0.45
    half_th = thickness * (0.28 + 0.72 * taper)

    # Jagged deckle torn-paper edge perturbation
    torn_top = np.interp(xx[0], np.linspace(0, w - 1, 64), rng.uniform(-2.6, 2.6, 64))
    torn_bot = np.interp(xx[0], np.linspace(0, w - 1, 64), rng.uniform(-2.6, 2.6, 64))
    dist_top = (center_y - half_th + torn_top[None, :]) - yy
    dist_bot = yy - (center_y + half_th + torn_bot[None, :])
    signed_out = np.maximum(dist_top, dist_bot)
    end_cut = np.maximum(6.0 - xx, xx - (w - 7.0))
    signed_out = np.maximum(signed_out, end_cut)

    outer_alpha = np.clip((1.8 - signed_out) / 2.2, 0.0, 1.0)
    inner_mask = np.clip((-1.2 - signed_out) / 1.8, 0.0, 1.0)

    # Paper grain + optional vintage halftone dots + stitched dashes
    grain = rng.normal(0.0, 7.5, (h, w, 1)).astype(np.float32)
    rgb = np.zeros((h, w, 3), dtype=np.float32)
    rgb[:] = np.array(base_rgb, dtype=np.float32)
    wave_stripe = (np.sin(u * 26.0 + (yy - center_y) * 0.25) * 0.5 + 0.5)
    rgb = rgb * (1.0 - wave_stripe[:, :, None] * 0.28) + np.array(accent_rgb, dtype=np.float32) * (wave_stripe[:, :, None] * 0.28)

    if halftone:
        dots = ((np.sin(xx * 0.85) * np.sin(yy * 0.85)) > 0.35).astype(np.float32)[:, :, None]
        rgb = rgb * (1.0 - dots * 0.22) + np.array(stripe_rgb, dtype=np.float32) * (dots * 0.22)

    # Stitched vintage thread dashes down the center line
    stitch = (np.abs(yy - center_y) < 1.1) & ((np.floor(xx / 10.0) % 2) == 0) & (u > 0.08) & (u < 0.92)
    rgb[stitch] = np.array(stripe_rgb, dtype=np.float32)
    rgb += grain

    # White/cream torn deckle paper edge around the outer 2.5px border
    deckle_col = np.array([234.0, 224.0, 200.0], dtype=np.float32) + grain * 0.4
    comp = deckle_col * (1.0 - inner_mask[:, :, None]) + rgb * inner_mask[:, :, None]
    out = np.dstack([np.clip(comp, 0, 255).astype(np.uint8), np.clip(outer_alpha * 255.0, 0, 255).astype(np.uint8)])
    return Image.fromarray(out, "RGBA")


def paint_collage_cutout_charm(size: int, kind: str) -> Image.Image:
    """Antique gold-foil / woodcut paper cutout star or engraved crescent with tiny brass brad pin."""
    im = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(im)
    cx = cy = size * 0.5
    r_out = size * 0.40
    r_in = size * (0.17 if kind == "star5" else 0.14)

    if kind in ("star5", "star4"):
        n_pts = 5 if kind == "star5" else 4
        # Outer white deckle paper backing
        pts_deckle = []
        pts_gold = []
        for i in range(n_pts * 2):
            ang = -math.pi * 0.5 + i * math.pi / n_pts
            ro = (r_out + 4.0) if i % 2 == 0 else (r_in + 3.2)
            rg = r_out if i % 2 == 0 else r_in
            pts_deckle.append((cx + math.cos(ang) * ro, cy + math.sin(ang) * ro))
            pts_gold.append((cx + math.cos(ang) * rg, cy + math.sin(ang) * rg))
        draw.polygon(pts_deckle, fill=(236, 226, 202, 255))
        draw.polygon(pts_gold, fill=(196, 158, 86, 255), outline=(64, 46, 30, 255))
        # Engraved star facets
        for i in range(n_pts):
            ang = -math.pi * 0.5 + i * 2.0 * math.pi / n_pts
            draw.line([(cx, cy), (cx + math.cos(ang) * (r_out - 2), cy + math.sin(ang) * (r_out - 2))],
                      fill=(92, 66, 38, 220), width=2)
        # Center tarnished brass brad pin
        draw.ellipse([cx - 5, cy - 5, cx + 5, cy + 5], fill=(148, 114, 58, 255), outline=(52, 36, 22, 255))
        draw.ellipse([cx - 2, cy - 2, cx + 1, cy + 1], fill=(238, 214, 154, 255))
    else:
        # Antique engraved crescent paper cutout
        yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
        d_main = np.hypot(xx - cx, yy - cy)
        d_bite = np.hypot(xx - (cx + size * 0.14), yy - (cy - size * 0.05))
        deckle = (d_main < r_out + 3.8) & (d_bite > r_out * 0.72)
        body = (d_main < r_out) & (d_bite > r_out * 0.80)
        arr = np.zeros((size, size, 4), dtype=np.uint8)
        arr[deckle] = (234, 224, 198, 255)
        arr[body] = (212, 186, 128, 255)
        # Subtle copperplate engraving hatching inside crescent
        hatch = body & (((np.floor((xx + yy) / 4.0) % 2) == 0))
        arr[hatch, :3] = (176, 146, 94)
        im = Image.fromarray(arr, "RGBA")
        draw = ImageDraw.Draw(im)
        # Tiny brass pin near crescent spine
        px, py = cx - r_out * 0.58, cy + r_out * 0.10
        draw.ellipse([px - 4, py - 4, px + 4, py + 4], fill=(144, 108, 52, 255), outline=(48, 34, 22, 255))
    return im


def build_collage_spine_skin() -> None:
    COLLAGE_PARTS_DIR.mkdir(parents=True, exist_ok=True)
    parts_meta = json.loads((WORK / "parts_meta.json").read_text(encoding="utf-8"))
    W, H = parts_meta["source_size"]  # 1404 x 795

    orig_clean = np.array(Image.open(WORK / "imagination_beast_clean.png").convert("RGBA"))
    oys, oxs = np.where(orig_clean[:, :, 3] > 20)
    ox0, oy0, ox1, oy1 = int(oxs.min()), int(oys.min()), int(oxs.max()), int(oys.max())

    raw_whale = np.array(Image.open(SRC_DIR / "collage_whale_raw.png").convert("RGB"))
    keyed = chroma_key_green_decontaminated(raw_whale)
    kys, kxs = np.where(keyed[:, :, 3] > 24)
    kx0, ky0, kx1, ky1 = int(kxs.min()), int(kys.min()), int(kxs.max()), int(kys.max())
    cropped_whale = keyed[ky0:ky1 + 1, kx0:kx1 + 1]

    # Fit collage whale 1:1 into exact bounding box of imagination_beast_clean.png on 1404x795 canvas!
    tw, th = ox1 - ox0 + 1, oy1 - oy0 + 1
    fitted = cv2.resize(cropped_whale, (tw, th), interpolation=cv2.INTER_LANCZOS4)
    canvas = np.zeros((H, W, 4), dtype=np.uint8)
    canvas[oy0:oy0 + th, ox0:ox0 + tw] = fitted
    Image.fromarray(canvas, "RGBA").save(COLLAGE_WORK / "collage_whale_aligned.png")

    # Compute silhouette IoU vs default whale
    m_orig = orig_clean[:, :, 3] > 24
    m_col = canvas[:, :, 3] > 24
    iou = float(np.logical_and(m_orig, m_col).sum()) / max(float(np.logical_or(m_orig, m_col).sum()), 1.0)
    print(f"[Collage Whale] Aligned to ({ox0},{oy0},{ox1},{oy1}) IoU={iou:.3f}")

    # Use the exact canonical part alpha masks from default parts (placed back onto 1404x795)
    # so EVERY bone weight, joint overlap, fin shoulder, jaw hinge, and eye socket matches 100%!
    def load_default_full_mask(part_name: str) -> tuple[np.ndarray, tuple[int, int, int, int]]:
        pm = parts_meta["parts"][part_name]
        x0, y0, pw, ph = pm["x0"], pm["y0"], pm["w"], pm["h"]
        p_im = np.array(Image.open(WORK / "parts" / f"{part_name}.png").convert("RGBA"))
        full_a = np.zeros((H, W), dtype=np.uint8)
        full_a[y0:y0 + ph, x0:x0 + pw] = p_im[:, :, 3]
        return full_a, (x0, y0, pw, ph)

    # Extract anatomical masks from default rig
    mask_fin_near, box_fin_near = load_default_full_mask("fin_near")
    mask_fin_far, box_fin_far = load_default_full_mask("fin_far")
    mask_jaw, box_jaw = load_default_full_mask("jaw_lower")
    mask_eye, box_eye = load_default_full_mask("eye_iris")
    mask_torso, box_torso = load_default_full_mask("torso_mesh")
    mask_mouth, box_mouth = load_default_full_mask("mouth_interior")

    # Helper to extract a part strictly inside its exact canonical box, combining default anatomical mask
    # with the aligned collage whale's real silhouette (with small outward tolerance for deckle edges!)
    def slice_anatomical(part_mask: np.ndarray, box: tuple[int, int, int, int], dilate_px: int = 8) -> np.ndarray:
        x0, y0, pw, ph = box
        # Allow collage deckle silhouette slightly outside default mask ONLY where part_mask dilated covers it
        region_allow = cv2.dilate((part_mask > 12).astype(np.uint8), np.ones((dilate_px * 2 + 1, dilate_px * 2 + 1), np.uint8))
        # Soft feather along internal anatomical cut boundaries (where whale exists on both sides)
        cut_boundary = (part_mask.astype(np.float32) / 255.0)
        # Inside outer silhouette use collage whale alpha; along internal seams use canonical part_mask alpha
        outside_default_whale = ~cv2.dilate((orig_clean[:, :, 3] > 20).astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
        eff_a = np.where(
            outside_default_whale & (region_allow > 0),
            canvas[:, :, 3].astype(np.float32) / 255.0,
            np.minimum(cut_boundary, np.maximum(canvas[:, :, 3].astype(np.float32) / 255.0, cut_boundary * 0.0)),
        )
        # Where part_mask > 0 and canvas alpha > 0, keep exact smooth alpha
        combined_a = np.where(
            part_mask > 12,
            np.minimum(cut_boundary, canvas[:, :, 3].astype(np.float32) / 255.0),
            np.where(outside_default_whale & (region_allow > 0), canvas[:, :, 3].astype(np.float32) / 255.0, 0.0),
        )
        out_full = np.zeros((H, W, 4), dtype=np.uint8)
        out_full[:, :, :3] = canvas[:, :, :3]
        out_full[:, :, 3] = np.clip(combined_a * 255.0, 0, 255).astype(np.uint8)
        return out_full[y0:y0 + ph, x0:x0 + pw].copy()

    part_fin_near = slice_anatomical(mask_fin_near, box_fin_near, dilate_px=10)
    part_fin_far = slice_anatomical(mask_fin_far, box_fin_far, dilate_px=10)
    part_jaw = slice_anatomical(mask_jaw, box_jaw, dilate_px=10)
    part_eye = slice_anatomical(mask_eye, box_eye, dilate_px=4)

    # For torso_mesh: cleanly reconstruct the area behind fin_near with textured dark-indigo/sepia stitched
    # vintage patchwork (NEVER blurry INPAINT_TELEA!) so fin swings reveal authentic paper collage underneath!
    torso_full = np.zeros((H, W, 4), dtype=np.uint8)
    torso_full[:, :, :3] = canvas[:, :, :3]
    fin_overlap = (mask_fin_near > 90) & (mask_torso > 40)
    # Use crisp Navier-Stokes radius-5 inpaint + textured woven linen/paper grain + antique stitch seam
    inpaint_rgb = cv2.inpaint(canvas[:, :, :3], (fin_overlap.astype(np.uint8) * 255), 5, cv2.INPAINT_NS)
    missing_torso = (mask_torso > 120) & (canvas[:, :, 3] < 120)
    if missing_torso.any():
        inpaint_rgb = cv2.inpaint(inpaint_rgb, (missing_torso.astype(np.uint8) * 255), 5, cv2.INPAINT_NS)
    rng_t = np.random.default_rng(512)
    yy_t, xx_t = np.mgrid[0:H, 0:W].astype(np.float32)
    # Rich vintage canvas weave + fine paper fiber grain + subtle antique cream basting stitch across hidden seam
    weave_t = (np.sin(xx_t * 1.35) * 4.5 + np.sin(yy_t * 1.35) * 4.5)[:, :, None]
    grain_t = rng_t.normal(0.0, 7.5, inpaint_rgb.shape).astype(np.float32)
    inpaint_f = inpaint_rgb.astype(np.float32) * 0.88 + np.array([36.0, 42.0, 54.0], dtype=np.float32) * 0.12 + weave_t + grain_t
    # Crisp stitched highlight line where fin joins body
    seam_dist = cv2.distanceTransform((fin_overlap.astype(np.uint8) * 255), cv2.DIST_L2, 5)
    stitch_t = (np.abs(seam_dist - 8.0) < 1.2) & ((np.floor((xx_t + yy_t) / 9.0) % 2) == 0)
    inpaint_f[stitch_t] = np.array([218.0, 206.0, 178.0], dtype=np.float32)
    inpaint_u8 = np.clip(inpaint_f, 0, 255).astype(np.uint8)
    torso_full[:, :, :3] = np.where((fin_overlap | missing_torso)[:, :, None], inpaint_u8, canvas[:, :, :3])
    # Alpha: union of (torso_mask & collage_alpha) plus inpainted belly under fin
    torso_cut = mask_torso.astype(np.float32) / 255.0
    outside_default = ~cv2.dilate((orig_clean[:, :, 3] > 20).astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
    torso_allow = cv2.dilate((mask_torso > 12).astype(np.uint8), np.ones((21, 21), np.uint8)) > 0
    torso_a = np.where(
        fin_overlap,
        torso_cut,
        np.where(
            mask_torso > 12,
            np.minimum(torso_cut, canvas[:, :, 3].astype(np.float32) / 255.0),
            np.where(outside_default & torso_allow, canvas[:, :, 3].astype(np.float32) / 255.0, 0.0),
        ),
    )
    # Cleanly remove eye socket hole only if needed? No, eye_iris draws ON TOP of torso_mesh, so solid torso behind eye prevents blink gap!
    torso_full[:, :, 3] = np.clip(torso_a * 255.0, 0, 255).astype(np.uint8)
    tx0, ty0, tw_b, th_b = box_torso
    part_torso = torso_full[ty0:ty0 + th_b, tx0:tx0 + tw_b].copy()

    # For mouth_interior: layered dark paper-theatre shadow-box vortex inside the mouth!
    mx0, my0, mw_b, mh_b = box_mouth
    yy_m, xx_m = np.mgrid[0:mh_b, 0:mw_b].astype(np.float32)
    r_m = np.hypot((xx_m - mw_b * 0.34) / 1.35, yy_m - mh_b * 0.48)
    ang_m = np.arctan2(yy_m - mh_b * 0.48, (xx_m - mw_b * 0.34) / 1.35)
    # Concentric cut-paper shadow-box rings (dark plum-charcoal paper layers with crisp pale rim lines)
    ring_idx = np.floor((r_m + np.sin(ang_m * 3.0) * 6.0) / 17.0)
    ring_frac = ((r_m + np.sin(ang_m * 3.0) * 6.0) % 17.0) / 17.0
    shade = np.clip(0.95 - ring_idx * 0.09, 0.25, 1.0)
    edge_hi = (ring_frac < 0.14).astype(np.float32)
    m_r = 38.0 * shade + edge_hi * 44.0
    m_g = 28.0 * shade + edge_hi * 36.0
    m_b = 44.0 * shade + edge_hi * 38.0
    rng_m = np.random.default_rng(777)
    m_noise = rng_m.normal(0, 4.5, (mh_b, mw_b, 1)).astype(np.float32)
    m_rgb = np.clip(np.dstack([m_r, m_g, m_b]) + m_noise, 0, 255).astype(np.uint8)
    part_mouth = np.dstack([m_rgb, mask_mouth[my0:my0 + mh_b, mx0:mx0 + mw_b]])

    collage_parts: dict[str, Image.Image] = {
        "torso_mesh": Image.fromarray(part_torso, "RGBA"),
        "mouth_interior": Image.fromarray(part_mouth, "RGBA"),
        "jaw_lower": Image.fromarray(part_jaw, "RGBA"),
        "eye_iris": Image.fromarray(part_eye, "RGBA"),
        "fin_near": Image.fromarray(part_fin_near, "RGBA"),
        "fin_far": Image.fromarray(part_fin_far, "RGBA"),
        "ribbon_cobalt": paint_collage_ribbon(
            parts_meta["parts"]["ribbon_cobalt"]["w"],
            parts_meta["parts"]["ribbon_cobalt"]["h"],
            base_rgb=(42, 54, 78), accent_rgb=(74, 88, 112), stripe_rgb=(214, 202, 174),
            seed=401, wave_amp=16.0, thickness=18.0, halftone=True,
        ),
        "ribbon_gold": paint_collage_ribbon(
            parts_meta["parts"]["ribbon_gold"]["w"],
            parts_meta["parts"]["ribbon_gold"]["h"],
            base_rgb=(188, 152, 92), accent_rgb=(156, 118, 66), stripe_rgb=(72, 48, 30),
            seed=402, wave_amp=15.0, thickness=16.0, halftone=False,
        ),
        "ribbon_crimson": paint_collage_ribbon(
            parts_meta["parts"]["ribbon_crimson"]["w"],
            parts_meta["parts"]["ribbon_crimson"]["h"],
            base_rgb=(126, 44, 52), accent_rgb=(162, 68, 64), stripe_rgb=(234, 218, 188),
            seed=403, wave_amp=14.0, thickness=15.0, halftone=True,
        ),
        "doodle_star_a": paint_collage_cutout_charm(parts_meta["parts"]["doodle_star_a"]["w"], "star5"),
        "doodle_star_b": paint_collage_cutout_charm(parts_meta["parts"]["doodle_star_b"]["w"], "star4"),
        "doodle_crescent": paint_collage_cutout_charm(parts_meta["parts"]["doodle_crescent"]["w"], "crescent"),
    }

    for pname, pim in collage_parts.items():
        pim.save(COLLAGE_PARTS_DIR / f"{pname}.png")

    # Pack Page 2 (`imagination_beast_collage.png`) at BIT-EXACT 1:1 UV coordinates matching Page 1
    # (`imagination_beast.png`) so the single-pass inside-out radial morph shader can sample BOTH
    # skins simultaneously with zero pixel offset across every Spine bone & mesh vertex!
    atlas_path = SPINE_OUT / "imagination_beast.atlas"
    existing_atlas = atlas_path.read_text(encoding="utf-8")
    marker = "\nimagination_beast_collage.png\n"
    if marker in existing_atlas:
        base_atlas = existing_atlas.split(marker, 1)[0].rstrip("\n") + "\n"
    else:
        base_atlas = existing_atlas.rstrip("\n") + "\n"

    # Parse Page 1's exact (PW, PH) and part (rx, ry, rw, rh) directly from base_atlas
    PW = PH = 0
    rects: dict[str, tuple[int, int]] = {}
    p1_sizes: dict[str, tuple[int, int]] = {}
    cur_part: str | None = None
    for raw_line in base_atlas.splitlines():
        line = raw_line.strip()
        if not line or line == "imagination_beast.png":
            continue
        if line.startswith("size:") and cur_part is None:
            pw_s, ph_s = line.split(":", 1)[1].split(",")
            PW, PH = int(pw_s.strip()), int(ph_s.strip())
        elif not raw_line.startswith(" ") and ":" not in line:
            cur_part = line
        elif cur_part is not None and line.startswith("xy:"):
            rx_s, ry_s = line.split(":", 1)[1].split(",")
            rects[cur_part] = (int(rx_s.strip()), int(ry_s.strip()))
        elif cur_part is not None and line.startswith("size:"):
            rw_s, rh_s = line.split(":", 1)[1].split(",")
            p1_sizes[cur_part] = (int(rw_s.strip()), int(rh_s.strip()))

    assert PW == 2048 and PH == 1024, f"Unexpected Page 1 atlas size: {PW}x{PH}"
    assert set(rects.keys()) == set(collage_parts.keys()), (
        f"Page 1 vs Collage part key mismatch: {set(rects) ^ set(collage_parts)}"
    )
    for key, pim in collage_parts.items():
        assert pim.size == p1_sizes[key], (
            f"Collage part '{key}' size {pim.size} != Page 1 size {p1_sizes[key]}"
        )

    page = Image.new("RGBA", (PW, PH), (0, 0, 0, 0))
    for key, (rx, ry) in rects.items():
        page.paste(collage_parts[key], (rx, ry))
    # Page 1 uses PAD=3 (6px gutter between parts), so 2px edge bleed stays cleanly inside each part's gutter!
    page_bled = Image.fromarray(bleed_transparent_rgb(np.array(page), iterations=2), "RGBA")
    page_bled.save(SPINE_OUT / "imagination_beast_collage.png", optimize=True)

    # Append Page 2 cleanly onto imagination_beast.atlas & imagination_beast.spatlas (idempotent!)
    page2_lines = [
        "",
        "imagination_beast_collage.png",
        f"size: {PW},{PH}",
        "format: RGBA8888",
        "filter: Linear,Linear",
        "repeat: none",
    ]
    for key in rects:
        rx, ry = rects[key]
        iw, ih = collage_parts[key].size
        page2_lines += [
            f"collage/{key}",
            "  rotate: false",
            f"  xy: {rx}, {ry}",
            f"  size: {iw}, {ih}",
            f"  orig: {iw}, {ih}",
            "  offset: 0, 0",
            "  index: -1",
        ]
    full_atlas = base_atlas + "\n".join(page2_lines) + "\n"
    atlas_path.write_text(full_atlas, encoding="utf-8", newline="\n")

    spatlas_path = SPINE_OUT / "imagination_beast.spatlas"
    spatlas = json.loads(spatlas_path.read_text(encoding="utf-8"))
    spatlas["atlas_data"] = full_atlas
    spatlas_path.write_text(json.dumps(spatlas, indent=2), encoding="utf-8", newline="\n")

    # Add native 'collage' skin to imagination_beast.spjson (idempotent, preserves 'default' 100% untouched!)
    spjson_path = SPINE_OUT / "imagination_beast.spjson"
    spjson = json.loads(spjson_path.read_text(encoding="utf-8"))
    default_skin = next(s for s in spjson["skins"] if s["name"] == "default")
    collage_attachments = copy.deepcopy(default_skin["attachments"])
    for slot_name, slot_atts in collage_attachments.items():
        for att_name, att in slot_atts.items():
            orig_path = att.get("path", att_name)
            att["path"] = f"collage/{orig_path}"

    spjson["skins"] = [s for s in spjson["skins"] if s["name"] != "collage"]
    spjson["skins"].append({"name": "collage", "attachments": collage_attachments})
    spjson_path.write_text(json.dumps(spjson, separators=(",", ":")), encoding="utf-8", newline="\n")

    # Visual audit sheet comparing 'default' vs 'collage' rest reconstruction!
    bg = np.full((H, W, 3), (30, 32, 42), dtype=np.float32)
    def comp_layer(dst, part_arr, bx, by):
        ph_l, pw_l = part_arr.shape[:2]
        a = part_arr[:, :, 3:4].astype(np.float32) / 255.0
        dst[by:by + ph_l, bx:bx + pw_l] = dst[by:by + ph_l, bx:bx + pw_l] * (1.0 - a) + part_arr[:, :, :3].astype(np.float32) * a
    recon_col = bg.copy()
    for lname in ["fin_far", "mouth_interior", "torso_mesh", "eye_iris", "jaw_lower", "fin_near"]:
        pm = parts_meta["parts"][lname]
        comp_layer(recon_col, np.array(collage_parts[lname]), pm["x0"], pm["y0"])
    orig_vis = bg * (1.0 - orig_clean[:, :, 3:4].astype(np.float32) / 255.0) + orig_clean[:, :, :3].astype(np.float32) * (orig_clean[:, :, 3:4].astype(np.float32) / 255.0)
    audit_pair = np.hstack([
        cv2.resize(orig_vis.astype(np.uint8), (702, 398), interpolation=cv2.INTER_AREA),
        cv2.resize(recon_col.astype(np.uint8), (702, 398), interpolation=cv2.INTER_AREA),
    ])
    Image.fromarray(audit_pair).save(COLLAGE_WORK / "collage_skin_audit.png")
    print(f"[Spine Skin] Packed 12 collage parts -> imagination_beast_collage.png ({PW}x{PH}) + updated .atlas/.spatlas/.spjson!")


# ==============================================================================
# 3. HAND-TORN VINTAGE PAPER SCRAP CARD PATCHES (images/vfx/ui/card/collaged/)
# ==============================================================================
def make_torn_paper_polygon(
    w: int,
    h: int,
    margin_x: float,
    margin_y: float,
    seed: int,
    jagged_amp: float = 4.2,
    samples_per_edge: int = 34,
) -> list[tuple[float, float]]:
    rng = np.random.default_rng(seed)
    pts: list[tuple[float, float]] = []
    # Top edge (left -> right)
    for i in range(samples_per_edge):
        u = i / samples_per_edge
        x = margin_x + u * (w - 2 * margin_x)
        y = margin_y + math.sin(u * math.tau * 2.0 + seed) * 1.8 + rng.uniform(-jagged_amp, jagged_amp)
        pts.append((x, y))
    # Right edge (top -> bottom)
    for i in range(samples_per_edge // 2):
        u = i / (samples_per_edge // 2)
        x = (w - margin_x) + math.cos(u * math.tau + seed) * 1.6 + rng.uniform(-jagged_amp, jagged_amp)
        y = margin_y + u * (h - 2 * margin_y)
        pts.append((x, y))
    # Bottom edge (right -> left)
    for i in range(samples_per_edge):
        u = i / samples_per_edge
        x = (w - margin_x) - u * (w - 2 * margin_x)
        y = (h - margin_y) + math.sin(u * math.tau * 1.7 - seed) * 2.0 + rng.uniform(-jagged_amp, jagged_amp)
        pts.append((x, y))
    # Left edge (bottom -> top)
    for i in range(samples_per_edge // 2):
        u = i / (samples_per_edge // 2)
        x = margin_x + math.sin(u * math.tau * 1.4 + seed) * 1.6 + rng.uniform(-jagged_amp, jagged_amp)
        y = (h - margin_y) - u * (h - 2 * margin_y)
        pts.append((x, y))
    return pts


def draw_masking_tape(canvas: Image.Image, cx: float, cy: float, length: float, width: float, angle_deg: float, seed: int) -> None:
    rng = np.random.default_rng(seed)
    tw, th = int(length + 28), int(width + 28)
    tape = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    tdraw = ImageDraw.Draw(tape)
    # Slightly ragged torn tape ends
    x0, x1 = 14.0, 14.0 + length
    y0, y1 = 14.0, 14.0 + width
    poly = [(x0 + rng.uniform(-2.0, 2.0), y0 + k * width / 6.0) for k in range(7)]
    poly += [(x1 + rng.uniform(-2.0, 2.0), y1 - k * width / 6.0) for k in range(7)]
    # Soft drop shadow under tape
    shadow = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    ImageDraw.Draw(shadow).polygon([(p[0] + 1.5, p[1] + 2.0) for p in poly], fill=(24, 16, 10, 62))
    shadow = shadow.filter(ImageFilter.GaussianBlur(2.2))
    tape = Image.alpha_composite(tape, shadow)
    # Aged translucent cream-ochre masking tape fill with faint diagonal paper fiber grain
    fill_layer = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    ImageDraw.Draw(fill_layer).polygon(poly, fill=(224, 206, 152, 188), outline=(182, 160, 108, 210))
    farr = np.array(fill_layer, dtype=np.float32)
    mask = farr[:, :, 3] > 20
    noise = rng.normal(0.0, 5.5, farr[:, :, :3].shape).astype(np.float32)
    farr[:, :, :3] = np.clip(farr[:, :, :3] + noise, 0, 255)
    fill_layer = Image.fromarray(farr.astype(np.uint8), "RGBA")
    tape = Image.alpha_composite(tape, fill_layer)

    rotated = tape.rotate(angle_deg, resample=Image.Resampling.BICUBIC, expand=True)
    px = int(round(cx - rotated.width * 0.5))
    py = int(round(cy - rotated.height * 0.5))
    canvas.alpha_composite(rotated, (px, py))


def build_card_patch(
    out_path: Path,
    w: int,
    h: int,
    base_rgb: tuple[int, int, int],
    edge_rgb: tuple[int, int, int],
    seed: int,
    lined_ledger: bool,
    tape_specs: list[tuple[float, float, float, float, float]],
) -> None:
    rng = np.random.default_rng(seed)
    pts = make_torn_paper_polygon(w, h, margin_x=22.0, margin_y=20.0, seed=seed, jagged_amp=4.0)

    # 1. Soft realistic cast shadow behind the pasted paper scrap
    shadow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(shadow).polygon([(x + 3.0, y + 6.0) for x, y in pts], fill=(12, 8, 6, 168))
    shadow = shadow.filter(ImageFilter.GaussianBlur(5.5))

    # 2. Paper body mask + deckle fiber rim
    mask_im = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask_im).polygon(pts, fill=255)
    mask_np = np.array(mask_im, dtype=np.uint8)
    dist_in = cv2.distanceTransform(mask_np, cv2.DIST_L2, 5)

    # Aged antique paper surface with subtle edge darkening, fibrous noise & optional ledger rules
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    # Soft mottling
    low_n = cv2.resize(rng.uniform(-12.0, 12.0, (h // 16 + 2, w // 16 + 2)).astype(np.float32), (w, h), interpolation=cv2.INTER_CUBIC)
    fine_n = rng.normal(0.0, 4.8, (h, w)).astype(np.float32)

    paper = np.zeros((h, w, 3), dtype=np.float32)
    paper[:] = np.array(base_rgb, dtype=np.float32)
    # Subtle warm tea-stained edge gradient (leaving crisp bright white deckle fiber at outer 3px!)
    stain = np.exp(-np.maximum(dist_in - 3.5, 0.0) / 14.0) * (dist_in >= 3.2)
    paper = paper * (1.0 - stain[:, :, None] * 0.14) + np.array(edge_rgb, dtype=np.float32) * (stain[:, :, None] * 0.14)
    deckle = np.clip((4.0 - dist_in) / 3.2, 0.0, 1.0) * (mask_np > 0)
    paper = paper * (1.0 - deckle[:, :, None] * 0.72) + np.array([246.0, 240.0, 224.0]) * (deckle[:, :, None] * 0.72)
    paper += (low_n + fine_n)[:, :, None]

    if lined_ledger:
        # Faint vintage notebook/ledger horizontal lines & soft halftone corner
        for ly in range(38, h - 30, 26):
            band = np.abs(yy - ly) < 0.85
            paper[band] = paper[band] * 0.86 + np.array([122.0, 108.0, 92.0]) * 0.14
        dots = ((np.sin(xx * 0.72) * np.sin(yy * 0.72)) > 0.55) & (xx > w * 0.66) & (yy > h * 0.58)
        paper[dots] = paper[dots] * 0.88 + np.array([68.0, 58.0, 50.0]) * 0.12

    # Delicate Victorian antique engraving hairline border strictly in outer margin of wide description patches
    # (leaves central text safe zone 100% open & bright for razor-crisp dark-ink typography!)
    if w >= 300:
        in_border_outer = (np.abs(dist_in - 12.5) < 0.85) & (mask_np > 0)
        in_border_inner = (np.abs(dist_in - 16.5) < 0.65) & (mask_np > 0) & ((np.floor((xx + yy) / 8.0) % 2) == 0)
        ink_sepia = np.array([112.0, 88.0, 62.0], dtype=np.float32)
        paper[in_border_outer] = paper[in_border_outer] * 0.62 + ink_sepia * 0.38
        paper[in_border_inner] = paper[in_border_inner] * 0.74 + ink_sepia * 0.26

    # Subtle warm tea-foxing aging flecks (kept away from center on small cost patches so text stays crisp!)
    is_small_patch = (w <= 160)
    n_specks = 8 if is_small_patch else 14
    for _ in range(n_specks):
        sx = int(rng.integers(24, w - 24))
        sy = int(rng.integers(24, h - 24))
        if is_small_patch and abs(sx - w * 0.5) < w * 0.24 and abs(sy - h * 0.5) < h * 0.24:
            continue
        rad = float(rng.uniform(1.2, 2.6))
        dist_s = np.hypot(xx - sx, yy - sy)
        blob = np.clip(1.0 - dist_s / rad, 0.0, 1.0) * float(rng.uniform(0.18, 0.34))
        paper = paper * (1.0 - blob[:, :, None]) + np.array([124.0, 96.0, 68.0]) * blob[:, :, None]

    # Anti-aliased soft paper edge
    alpha_im = mask_im.filter(ImageFilter.GaussianBlur(0.6))
    paper_rgba = Image.fromarray(
        np.dstack([np.clip(paper, 0, 255).astype(np.uint8), np.array(alpha_im, dtype=np.uint8)]),
        "RGBA",
    )

    comp = Image.alpha_composite(shadow, paper_rgba)
    for idx, (tcx, tcy, tlen, twid, tang) in enumerate(tape_specs):
        draw_masking_tape(comp, tcx, tcy, tlen, twid, tang, seed=seed * 17 + idx)

    out_path.parent.mkdir(parents=True, exist_ok=True)
    comp.save(out_path, optimize=True)


def build_card_collage_patches() -> None:
    CARD_OUT.mkdir(parents=True, exist_ok=True)

    # Variant A: Aged warm cream-sepia parchment scrap + masking tape at top-left & bottom-right
    build_card_patch(
        CARD_OUT / "collage_desc_patch_a.png",
        w=360, h=196,
        base_rgb=(232, 219, 188), edge_rgb=(176, 142, 98),
        seed=901, lined_ledger=False,
        tape_specs=[(54, 30, 74, 20, -34.0), (306, 166, 72, 20, -32.0)],
    )
    # Variant B: Aged lined ledger / newsprint scrap + masking tape at top-right & bottom-left
    build_card_patch(
        CARD_OUT / "collage_desc_patch_b.png",
        w=360, h=196,
        base_rgb=(226, 218, 198), edge_rgb=(162, 140, 112),
        seed=902, lined_ledger=True,
        tape_specs=[(306, 30, 72, 20, 34.0), (54, 166, 74, 20, 32.0)],
    )
    # Energy cost ransom-note paper cutout patch (sits cleanly over EnergyIcon)
    build_card_patch(
        CARD_OUT / "collage_cost_patch.png",
        w=120, h=120,
        base_rgb=(238, 224, 190), edge_rgb=(168, 128, 86),
        seed=903, lined_ledger=False,
        tape_specs=[(60, 22, 46, 15, -8.0)],
    )

    # Decorative dark-crimson Victorian damask brocade corner scrap (sampled directly from real Sheet B crimson damask!)
    # pinned with a shaded antique brass brad & pale cream basting stitches
    cw, ch = 128, 128
    rng = np.random.default_rng(904)
    pts: list[tuple[float, float]] = [(14.0, 14.0)]
    for i in range(1, 14):
        u = i / 14.0
        pts.append((14.0 + u * 96.0, 14.0 + rng.uniform(-2.2, 2.2)))
    for i in range(1, 16):
        u = i / 16.0
        pts.append((110.0 - u * 96.0 + rng.uniform(-3.0, 3.0), 14.0 + u * 94.0 + rng.uniform(-3.0, 3.0)))
    for i in range(1, 14):
        u = i / 14.0
        pts.append((14.0 + rng.uniform(-2.2, 2.2), 108.0 - u * 94.0))

    sh = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
    ImageDraw.Draw(sh).polygon([(x + 2.5, y + 4.5) for x, y in pts], fill=(10, 6, 6, 158))
    sh = sh.filter(ImageFilter.GaussianBlur(3.4))

    mask_c = Image.new("L", (cw, ch), 0)
    ImageDraw.Draw(mask_c).polygon(pts, fill=255)
    mnp = np.array(mask_c, dtype=np.uint8)
    din = cv2.distanceTransform(mnp, cv2.DIST_L2, 5)
    yy, xx = np.mgrid[0:ch, 0:cw].astype(np.float32)

    sheet_b_path = SRC_DIR / "collage_props_sheet_b_raw.png"
    if sheet_b_path.is_file():
        sb_rgb = np.array(Image.open(sheet_b_path).convert("RGB"))
        # Sample authentic crimson damask brocade weave from Sheet B Top-Right interior (x=1045..1245, y=60..260)
        damask_tile = cv2.resize(sb_rgb[60:260, 1045:1245], (cw, ch), interpolation=cv2.INTER_LANCZOS4).astype(np.float32)
        # Subtle warm crimson boost so damask embroidery pops crisply at card corner scale
        fabric = np.clip(damask_tile * 1.18 + np.array([12.0, 4.0, 4.0]), 0, 255)
    else:
        weave = (np.sin(xx * 1.45) * 4.5 + np.sin(yy * 1.45) * 4.5)[:, :, None]
        grain = rng.normal(0.0, 5.5, (ch, cw, 1)).astype(np.float32)
        fabric = np.full((ch, cw, 3), (112.0, 42.0, 48.0), dtype=np.float32) + weave + grain

    # Cream torn deckle rim (outer 3.5px)
    deckle = np.clip((4.0 - din) / 2.8, 0.0, 1.0) * (mnp > 0)
    fabric = fabric * (1.0 - deckle[:, :, None] * 0.88) + np.array([236.0, 226.0, 202.0]) * (deckle[:, :, None] * 0.88)
    # Dashed pale thread stitch inset
    stitch = (np.abs(din - 10.0) < 0.9) & ((np.floor((xx + yy) / 7.0) % 2) == 0) & (mnp > 0)
    fabric[stitch] = np.array([230.0, 216.0, 188.0])
    # Shaded antique brass brad at (36, 36)
    bd = np.hypot(xx - 36.0, yy - 36.0)
    brad_ring = (bd < 11.4) & (bd >= 9.0)
    brad_face = bd < 9.0
    grad = np.clip(1.0 - np.hypot((xx - 33.0) / 9.0, (yy - 33.0) / 9.0), 0.0, 1.0)
    fabric[brad_ring] = np.array([54.0, 38.0, 22.0])
    fabric[brad_face] = (
        np.array([128.0, 96.0, 46.0]) * (1.0 - grad[brad_face, None])
        + np.array([242.0, 218.0, 156.0]) * grad[brad_face, None]
    )
    a_c = np.array(mask_c.filter(ImageFilter.GaussianBlur(0.6)), dtype=np.uint8)
    body = Image.fromarray(np.dstack([np.clip(fabric, 0, 255).astype(np.uint8), a_c]), "RGBA")
    comp = Image.alpha_composite(sh, body)
    comp.save(CARD_OUT / "collage_corner_scrap.png", optimize=True)
    print(f"[Card Patches] Generated 4 museum-grade torn-paper card patches -> {CARD_OUT}")


# ==============================================================================
# 4. LIVING ANIMATED PAPER-THEATRE CUTOUT PROPS (images/vfx/imagination_beast/collage/)
# ==============================================================================
def _add_deckle_and_shadow(mask_u8: np.ndarray, rgb: np.ndarray, shadow_dx: float = 3.0, shadow_dy: float = 5.0, deckle_px: float = 3.2) -> Image.Image:
    """Applies white/cream torn-paper deckle border + soft theatre drop shadow to any cutout mask."""
    h, w = mask_u8.shape
    din = cv2.distanceTransform(mask_u8, cv2.DIST_L2, 5)
    deckle = np.clip((deckle_px - din) / max(deckle_px * 0.72, 1.0), 0.0, 1.0) * (mask_u8 > 0)
    comp_rgb = rgb.astype(np.float32) * (1.0 - deckle[:, :, None] * 0.78) + np.array([236.0, 226.0, 200.0]) * (deckle[:, :, None] * 0.78)
    alpha_im = Image.fromarray(mask_u8, "L").filter(ImageFilter.GaussianBlur(0.55))
    body = Image.fromarray(np.dstack([np.clip(comp_rgb, 0, 255).astype(np.uint8), np.array(alpha_im, dtype=np.uint8)]), "RGBA")

    # Drop shadow
    sh_arr = np.zeros((h, w, 4), dtype=np.uint8)
    sh_arr[:, :, :3] = (14, 10, 8)
    sh_arr[:, :, 3] = (mask_u8.astype(np.float32) * 0.48).astype(np.uint8)
    sh_im = Image.fromarray(sh_arr, "RGBA").filter(ImageFilter.GaussianBlur(3.2))
    canvas = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    canvas.alpha_composite(sh_im, (int(round(shadow_dx)), int(round(shadow_dy))))
    canvas.alpha_composite(body, (0, 0))
    return canvas


def _build_gear_cutout(size: int, n_teeth: int, base_rgb: tuple[int, int, int], ink_rgb: tuple[int, int, int], seed: int) -> Image.Image:
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    cx = cy = size * 0.5
    dx = xx - cx
    dy = yy - cy
    r = np.hypot(dx, dy)
    ang = np.arctan2(dy, dx)

    r_outer = size * 0.41
    r_root = size * 0.345
    r_inner_rim = size * 0.275
    r_hub = size * 0.115
    r_hole = size * 0.045

    tooth_wave = np.cos(ang * n_teeth)
    r_gear = np.where(tooth_wave > 0.12, r_outer, r_root)
    # 5 antique cutouts between spokes
    spoke_wave = np.abs(np.sin(ang * 2.5))
    is_spoke = spoke_wave < 0.24
    mask = ((r <= r_gear) & (r >= r_inner_rim)) | ((r < r_inner_rim) & (r >= r_hub) & is_spoke) | ((r < r_hub) & (r >= r_hole))
    mask_u8 = (mask.astype(np.uint8) * 255)

    # Paper grain + radial engraving hatch lines
    grain = rng.normal(0.0, 6.5, (size, size, 1)).astype(np.float32)
    rgb = np.full((size, size, 3), base_rgb, dtype=np.float32) + grain
    hatch = (((np.floor(r / 4.5) % 2) == 0) & (r < r_root) & (r > r_inner_rim)) | (((np.floor((ang + math.pi) * 24.0) % 2) == 0) & (r >= r_root))
    rgb[hatch] = rgb[hatch] * 0.78 + np.array(ink_rgb, dtype=np.float32) * 0.22
    # Ink outline on inner rings
    ring_ink = (np.abs(r - r_root) < 1.3) | (np.abs(r - r_inner_rim) < 1.4) | (np.abs(r - r_hub) < 1.3)
    rgb[ring_ink] = np.array(ink_rgb, dtype=np.float32)
    return _add_deckle_and_shadow(mask_u8, rgb, shadow_dx=2.5, shadow_dy=4.0, deckle_px=2.6)


def _build_armillary_ring(size: int) -> Image.Image:
    rng = np.random.default_rng(1103)
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    cx = cy = size * 0.5
    dx = xx - cx
    dy = yy - cy
    r = np.hypot(dx, dy)
    ang = np.arctan2(dy, dx)

    # Concentric vintage celestial brass-paper ring + dotted outer orbit + oblique tilted inner ring
    r1 = size * 0.42
    r2 = size * 0.34
    ring_main = (np.abs(r - r1) < 5.5) | (np.abs(r - r2) < 3.6)
    # Tilted elliptical brass hoop
    ex = dx * math.cos(0.45) - dy * math.sin(0.45)
    ey = (dx * math.sin(0.45) + dy * math.cos(0.45)) * 1.95
    re = np.hypot(ex, ey)
    ring_tilt = np.abs(re - size * 0.37) < 4.0
    # Dotted outer compass orbit
    r_dot = size * 0.465
    dots = (np.abs(r - r_dot) < 2.2) & (np.sin(ang * 36.0) > 0.35)
    # 12 compass tick notches
    ticks = (r > r2 - 8.0) & (r < r1 + 6.0) & (np.abs(np.sin(ang * 6.0)) < 0.045)

    mask = ring_main | ring_tilt | dots | ticks
    mask_u8 = (mask.astype(np.uint8) * 255)
    grain = rng.normal(0.0, 5.5, (size, size, 1)).astype(np.float32)
    rgb = np.full((size, size, 3), (206.0, 174.0, 110.0), dtype=np.float32) + grain
    ink_edge = (np.abs(np.abs(r - r1) - 4.2) < 1.1) | (np.abs(np.abs(r - r2) - 2.6) < 1.0)
    rgb[ink_edge] = np.array([66.0, 48.0, 30.0])
    rgb[dots] = np.array([234.0, 220.0, 184.0])
    return _add_deckle_and_shadow(mask_u8, rgb, shadow_dx=2.0, shadow_dy=3.0, deckle_px=1.6)


def _build_pendulum_charm(w: int = 128, h: int = 256) -> Image.Image:
    rng = np.random.default_rng(1104)
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(im)
    cx = w * 0.5
    # Stitched black stage-theatre thread from top pivot (y=0) down to charm (y=168)
    for y in range(2, 168, 7):
        draw.line([(cx, y), (cx, min(y + 5, 168))], fill=(26, 20, 18, 220), width=2)
    # Tiny cream masking tape tab at top attachment point
    draw.rectangle([cx - 10, 0, cx + 10, 14], fill=(222, 204, 152, 210), outline=(144, 126, 86, 220))
    # Crescent & compass-star paper cutout bob hanging at bottom (cy=196)
    charm = paint_collage_cutout_charm(96, "crescent")
    star = paint_collage_cutout_charm(46, "star4")
    im.alpha_composite(charm, (int(cx - 48), 148))
    im.alpha_composite(star, (int(cx - 8), 178))
    # Subtle drop shadow pass
    arr = np.array(im)
    sh = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    sh_np = np.zeros_like(arr)
    sh_np[:, :, :3] = (12, 8, 6)
    sh_np[:, :, 3] = (arr[:, :, 3].astype(np.float32) * 0.42).astype(np.uint8)
    sh = Image.fromarray(sh_np, "RGBA").filter(ImageFilter.GaussianBlur(2.8))
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    out.alpha_composite(sh, (3, 4))
    out.alpha_composite(im, (0, 0))
    return out


def _build_lantern_halo(size: int = 192) -> Image.Image:
    rng = np.random.default_rng(1105)
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    cx = cy = size * 0.5
    r = np.hypot(xx - cx, yy - cy)
    ang = np.arctan2(yy - cy, xx - cx)
    # Hand-drawn wobbly concentric paper-theatre halo rings (matches the collage corridor lantern motif!)
    wob = np.sin(ang * 5.0) * 2.2 + np.cos(ang * 9.0) * 1.4
    rw = r + wob
    r_inner = np.abs(rw - size * 0.25) < 2.2
    r_mid = (np.abs(rw - size * 0.34) < 1.9) & (np.sin(ang * 14.0) > -0.25)
    r_outer = (np.abs(rw - size * 0.43) < 1.6) & (np.sin(ang * 22.0 + 1.1) > 0.10)
    # Soft warm paper glow disc
    glow = np.exp(-((r / (size * 0.36)) ** 2)) * 0.34
    alpha = np.clip(glow + r_inner.astype(np.float32) * 0.78 + r_mid.astype(np.float32) * 0.62 + r_outer.astype(np.float32) * 0.46, 0.0, 1.0)
    rgb = np.full((size, size, 3), (236.0, 198.0, 126.0), dtype=np.float32) + rng.normal(0, 6.0, (size, size, 1)).astype(np.float32)
    rgb[r_inner | r_mid | r_outer] = np.array([248.0, 228.0, 174.0])
    out = np.dstack([np.clip(rgb, 0, 255).astype(np.uint8), np.clip(alpha * 255.0, 0, 255).astype(np.uint8)])
    return Image.fromarray(out, "RGBA")


def _build_cloud_cutout(w: int = 384, h: int = 160) -> Image.Image:
    rng = np.random.default_rng(1106)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    # Layered vintage baroque/woodcut puff cloud silhouette
    lobes = [
        (w * 0.24, h * 0.64, 52.0, 34.0),
        (w * 0.38, h * 0.48, 66.0, 48.0),
        (w * 0.54, h * 0.42, 74.0, 54.0),
        (w * 0.70, h * 0.54, 60.0, 40.0),
        (w * 0.81, h * 0.68, 42.0, 26.0),
        (w * 0.52, h * 0.70, 134.0, 28.0),
    ]
    mask = np.zeros((h, w), dtype=bool)
    for lx, ly, rx, ry in lobes:
        mask |= (((xx - lx) / rx) ** 2 + ((yy - ly) / ry) ** 2) <= 1.0
    mask &= (yy <= h * 0.82)
    mask_u8 = (mask.astype(np.uint8) * 255)
    # Cream antique engraving paper + horizontal copperplate shading lines at bottom
    grain = rng.normal(0.0, 5.0, (h, w, 1)).astype(np.float32)
    rgb = np.full((h, w, 3), (232.0, 220.0, 192.0), dtype=np.float32) + grain
    shade = np.clip((yy - h * 0.44) / (h * 0.42), 0.0, 1.0)
    rgb = rgb * (1.0 - shade[:, :, None] * 0.20) + np.array([154.0, 134.0, 102.0]) * (shade[:, :, None] * 0.20)
    hatch = (yy > h * 0.56) & ((np.floor(yy / 4.0) % 2) == 0) & mask
    rgb[hatch] = rgb[hatch] * 0.84 + np.array([76.0, 62.0, 46.0]) * 0.16
    return _add_deckle_and_shadow(mask_u8, rgb, shadow_dx=3.0, shadow_dy=6.0, deckle_px=3.6)


def _build_flutter_scrap(w: int, h: int, base_rgb: tuple[int, int, int], pattern: str, seed: int) -> Image.Image:
    rng = np.random.default_rng(seed)
    pts = make_torn_paper_polygon(w, h, margin_x=10.0, margin_y=10.0, seed=seed, jagged_amp=3.4, samples_per_edge=18)
    mask_im = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask_im).polygon(pts, fill=255)
    mask_u8 = np.array(mask_im, dtype=np.uint8)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    rgb = np.full((h, w, 3), base_rgb, dtype=np.float32) + rng.normal(0.0, 6.0, (h, w, 1)).astype(np.float32)
    if pattern == "ledger":
        lines = ((np.floor(yy / 10.0) % 2) == 0) & ((yy % 10.0) < 1.2)
        rgb[lines] = rgb[lines] * 0.72 + np.array([78.0, 62.0, 46.0]) * 0.28
    elif pattern == "halftone":
        dots = (np.sin(xx * 0.75) * np.sin(yy * 0.75)) > 0.35
        rgb[dots] = rgb[dots] * 0.72 + np.array([224.0, 198.0, 166.0]) * 0.28
    elif pattern == "starchart":
        # Tiny cream constellation dots & faint dotted orbit
        for _ in range(9):
            sx, sy = int(rng.integers(14, w - 14)), int(rng.integers(14, h - 14))
            cv2.circle(rgb, (sx, sy), 2, (236.0, 224.0, 192.0), -1)
    return _add_deckle_and_shadow(mask_u8, rgb, shadow_dx=2.0, shadow_dy=3.5, deckle_px=2.8)


def _build_scissor_blade(w: int = 280, h: int = 120) -> Image.Image:
    """Single vintage antique engraved iron tailor's scissor blade cutout (pivot at x=104, y=62)."""
    rng = np.random.default_rng(1109)
    mask_im = Image.new("L", (w, h), 0)
    draw = ImageDraw.Draw(mask_im)
    # Tapered pointed blade extending right from pivot (104, 62) -> tip (268, 54)
    blade_poly = [(94, 48), (268, 54), (256, 68), (168, 76), (92, 74)]
    draw.polygon(blade_poly, fill=255)
    # Vintage ornate oval finger handle extending left from pivot
    draw.line([(98, 60), (48, 38)], fill=255, width=10)
    draw.ellipse([12, 16, 76, 66], fill=255)
    draw.ellipse([24, 26, 64, 56], fill=0)  # finger ring cutout hole!
    mask_u8 = np.array(mask_im, dtype=np.uint8)

    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    rgb = np.full((h, w, 3), (78.0, 76.0, 82.0), dtype=np.float32) + rng.normal(0, 6.0, (h, w, 1)).astype(np.float32)
    # Bright steel bevel along cutting edge + antique brass filigree on handle
    bevel = (xx > 100) & (yy < 60) & (mask_u8 > 0)
    rgb[bevel] = rgb[bevel] * 0.55 + np.array([196.0, 192.0, 182.0]) * 0.45
    handle_zone = (xx < 96) & (mask_u8 > 0)
    rgb[handle_zone] = rgb[handle_zone] * 0.45 + np.array([154.0, 122.0, 68.0]) * 0.55
    # Brass pivot rivet at (104, 62)
    pd = np.hypot(xx - 104.0, yy - 62.0)
    rgb[pd < 8.5] = np.array([196.0, 158.0, 86.0])
    rgb[(pd >= 7.0) & (pd < 9.2)] = np.array([48.0, 34.0, 22.0])
    return _add_deckle_and_shadow(mask_u8, rgb, shadow_dx=2.0, shadow_dy=4.0, deckle_px=2.4)


def _extract_green_cutout(
    sheet_rgb: np.ndarray,
    box_xywh: tuple[int, int, int, int],
    keep_holes: bool = True,
    pad: int = 8,
    min_cc_area: int = 240,
) -> np.ndarray:
    """Crisp #00FF00 chroma-key extraction with 5-pass inward foreground color decontamination
    and soft outer-shadow rejection (zero green halo on vintage cream/gold/iron cutouts!)."""
    sh, sw = sheet_rgb.shape[:2]
    x, y, bw, bh = box_xywh
    x0 = max(12, x - pad)
    y0 = max(12, y - pad)
    x1 = min(sw - 12, x + bw + pad)
    y1 = min(sh - 12, y + bh + pad)
    crop = sheet_rgb[y0:y1, x0:x1]

    rf = crop[:, :, 0].astype(np.float32)
    gf = crop[:, :, 1].astype(np.float32)
    bf = crop[:, :, 2].astype(np.float32)
    excess_g = gf - np.maximum(rf, bf)

    # Also reject dark-green cast shadows directly on #00FF00 background (g > 110 & excess_g > 32)
    bg_prob = np.clip((excess_g - 22.0) / 38.0, 0.0, 1.0)
    alpha = 1.0 - bg_prob

    fg_bin = (alpha > 0.42).astype(np.uint8)
    if not keep_holes:
        fg_bin = cv2.morphologyEx(fg_bin, cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8))
    n_cc, labels, stats, _ = cv2.connectedComponentsWithStats(fg_bin)
    keep = np.zeros_like(fg_bin)
    for i in range(1, n_cc):
        if stats[i, cv2.CC_STAT_AREA] >= min_cc_area:
            keep[labels == i] = 1
    keep_dil = cv2.dilate(keep, np.ones((5, 5), np.uint8)) > 0
    alpha = np.where(keep_dil, alpha, 0.0)
    alpha = np.clip((alpha - 0.16) / 0.76, 0.0, 1.0)
    alpha_u8 = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)

    # 5-pass inward foreground color decontamination
    pure_fg = (alpha_u8 >= 242) & (excess_g < 14.0)
    clean_rgb = crop.astype(np.float32).copy()
    known = pure_fg.copy()
    for _ in range(5):
        dil = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        ring = dil & (~known)
        if not ring.any():
            break
        s = cv2.blur(clean_rgb * known[:, :, None], (5, 5))
        c = cv2.blur(known.astype(np.float32), (5, 5))
        repl = s / np.maximum(c[:, :, None], 1e-6)
        need_fix = ring & ((alpha_u8 < 246) | (excess_g > 10.0))
        clean_rgb[need_fix] = repl[need_fix]
        known = dil

    # Despill clamp on semi-transparent anti-aliased edge pixels
    edge_band = (alpha_u8 > 0) & (alpha_u8 < 252)
    max_rb = np.maximum(clean_rgb[:, :, 0], clean_rgb[:, :, 2])
    clean_rgb[:, :, 1] = np.where(edge_band, np.minimum(clean_rgb[:, :, 1], max_rb + 4.0), clean_rgb[:, :, 1])

    rgba = np.dstack([np.clip(clean_rgb, 0, 255).astype(np.uint8), alpha_u8])
    ys, xs = np.where(alpha_u8 > 24)
    if len(xs) == 0:
        return rgba
    return rgba[int(ys.min()):int(ys.max()) + 1, int(xs.min()):int(xs.max()) + 1].copy()


def _fit_with_paper_shadow(
    rgba: np.ndarray,
    out_w: int,
    out_h: int,
    margin: int = 12,
    shadow_dx: int = 3,
    shadow_dy: int = 5,
    shadow_alpha: float = 0.44,
    shadow_blur: float = 3.2,
) -> Image.Image:
    """Fits an extracted cutout cleanly into (out_w, out_h) with crisp LANCZOS resampling + theatre drop shadow."""
    im = Image.fromarray(rgba, "RGBA")
    avail_w = max(1, out_w - margin * 2)
    avail_h = max(1, out_h - margin * 2)
    sc = min(avail_w / max(1, im.width), avail_h / max(1, im.height))
    nw = max(1, int(round(im.width * sc)))
    nh = max(1, int(round(im.height * sc)))
    resized = im.resize((nw, nh), Image.Resampling.LANCZOS)

    px = (out_w - nw) // 2
    py = (out_h - nh) // 2

    canvas = Image.new("RGBA", (out_w, out_h), (0, 0, 0, 0))
    if shadow_alpha > 0.01:
        arr = np.array(resized)
        sh = np.zeros_like(arr)
        sh[:, :, :3] = (14, 10, 8)
        sh[:, :, 3] = np.clip(arr[:, :, 3].astype(np.float32) * shadow_alpha, 0, 255).astype(np.uint8)
        sh_im = Image.fromarray(sh, "RGBA").filter(ImageFilter.GaussianBlur(shadow_blur))
        canvas.alpha_composite(sh_im, (px + shadow_dx, py + shadow_dy))
    canvas.alpha_composite(resized, (px, py))
    return canvas


def _build_hanging_mobile_from_cutout(
    charm_rgba: np.ndarray,
    w: int = 144,
    h: int = 288,
    charm_max_w: int = 112,
    charm_max_h: int = 126,
    thread_len: int = 152,
) -> Image.Image:
    """Mounts any real Victorian engraved cutout medallion/moth onto a stitched black theatre thread + top masking-tape tab."""
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(im)
    cx = w * 0.5
    # Stitched black stage-theatre thread from top pivot down to charm eyelet
    for y in range(4, thread_len, 7):
        draw.line([(cx, y), (cx, min(y + 5, thread_len))], fill=(26, 20, 18, 228), width=2)
    # Aged cream serrated masking-tape tab at top attachment pivot
    draw.rectangle([cx - 12, 0, cx + 12, 16], fill=(226, 208, 156, 218), outline=(144, 126, 86, 225))
    # Mount the real Victorian charm cleanly hanging from the thread tip
    c_im = Image.fromarray(charm_rgba, "RGBA")
    sc = min(charm_max_w / max(1, c_im.width), charm_max_h / max(1, c_im.height))
    cw = max(1, int(round(c_im.width * sc)))
    ch = max(1, int(round(c_im.height * sc)))
    c_im = c_im.resize((cw, ch), Image.Resampling.LANCZOS)
    im.alpha_composite(c_im, (int(round(cx - cw * 0.5)), max(14, thread_len - 10)))

    # Soft unified physical theatre shadow
    arr = np.array(im)
    sh = np.zeros_like(arr)
    sh[:, :, :3] = (14, 10, 8)
    sh[:, :, 3] = np.clip(arr[:, :, 3].astype(np.float32) * 0.42, 0, 255).astype(np.uint8)
    sh_im = Image.fromarray(sh, "RGBA").filter(ImageFilter.GaussianBlur(3.0))
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    out.alpha_composite(sh_im, (3, 5))
    out.alpha_composite(im, (0, 0))
    return out


def _build_single_victorian_scissor_blade(sheet_a_rgb: np.ndarray, out_w: int = 320, out_h: int = 160) -> Image.Image:
    """Isolates ONLY the upper ornate filigree finger-loop + golden brass pivot + full tapered etched steel blade
    from Sheet A Bottom-Left, placing the brass pivot DEAD CENTER at (160, 80) so FlipV=true in Godot creates a
    museum-grade opening & snapping pair of Victorian tailor's shears with zero pivot drift!"""
    crop = sheet_a_rgb[505:742, 30:610].copy()  # 580 x 237; measured pivot at (300.5, 114.7)
    rgba = _extract_green_cutout(crop, (0, 0, crop.shape[1], crop.shape[0]), keep_holes=True, pad=0, min_cc_area=120)

    # Re-locate exact golden brass pivot in cropped rgba coordinates
    # Compute original offset of extracted bbox inside 580x237 crop
    rf = crop[:, :, 0].astype(np.float32)
    gf = crop[:, :, 1].astype(np.float32)
    bf = crop[:, :, 2].astype(np.float32)
    eg = gf - np.maximum(rf, bf)
    # Remove ONLY the lower ornate handle loop (x < 268 and below clean crotch curve y_cut(x))
    h, w = crop.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    # Clean diagonal split line from handle crotch (x<=210: y=117.5) tapering cleanly beneath the round brass pivot (x=275: y=135)
    t_seg = np.clip((xx - 210.0) / 68.0, 0.0, 1.0)
    y_cut = 117.5 + t_seg * 18.0
    lower_handle = (xx < 276.0) & (yy > y_cut)
    # Protect the entire golden brass pivot circle at (300.5, 114.7, r=21)
    pivot_prot = np.hypot(xx - 300.5, yy - 114.7) <= 21.5
    lower_handle &= ~pivot_prot

    # Mask out lower handle directly on crop -> clean green, then run chroma extraction cleanly!
    single_crop = crop.copy()
    single_crop[lower_handle] = (0, 255, 0)
    # Re-extract full crop without trimming away pivot coordinates
    rf2 = single_crop[:, :, 0].astype(np.float32)
    gf2 = single_crop[:, :, 1].astype(np.float32)
    bf2 = single_crop[:, :, 2].astype(np.float32)
    eg2 = gf2 - np.maximum(rf2, bf2)
    bg_p = np.clip((eg2 - 22.0) / 38.0, 0.0, 1.0)
    a2 = 1.0 - bg_p
    fg_b = (a2 > 0.42).astype(np.uint8)
    n_cc, labels, stats, _ = cv2.connectedComponentsWithStats(fg_b)
    # Keep ONLY the largest connected component (the complete upper handle + pivot + blade!)
    largest_idx = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA])) if n_cc > 1 else 0
    keep = (labels == largest_idx).astype(np.uint8)
    keep_dil = cv2.dilate(keep, np.ones((5, 5), np.uint8)) > 0
    a2 = np.where(keep_dil, np.clip((a2 - 0.16) / 0.76, 0.0, 1.0), 0.0)
    a_u8 = np.clip(a2 * 255.0, 0, 255).astype(np.uint8)

    pure_fg = (a_u8 >= 242) & (eg2 < 14.0)
    clean_rgb = single_crop.astype(np.float32).copy()
    known = pure_fg.copy()
    for _ in range(5):
        dil = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        ring = dil & (~known)
        if not ring.any():
            break
        s = cv2.blur(clean_rgb * known[:, :, None], (5, 5))
        c = cv2.blur(known.astype(np.float32), (5, 5))
        repl = s / np.maximum(c[:, :, None], 1e-6)
        need_fix = ring & ((a_u8 < 246) | (eg2 > 10.0))
        clean_rgb[need_fix] = repl[need_fix]
        known = dil
    edge_b = (a_u8 > 0) & (a_u8 < 252)
    max_rb = np.maximum(clean_rgb[:, :, 0], clean_rgb[:, :, 2])
    clean_rgb[:, :, 1] = np.where(edge_b, np.minimum(clean_rgb[:, :, 1], max_rb + 4.0), clean_rgb[:, :, 1])
    blade_rgba = np.dstack([np.clip(clean_rgb, 0, 255).astype(np.uint8), a_u8])

    # Scale cleanly by 0.50x so pivot (300.5, 114.7) maps to (150.25, 57.35), then paste centered at (160, 80)!
    scale = 0.50
    nw = int(round(w * scale))
    nh = int(round(h * scale))
    blade_im = Image.fromarray(blade_rgba, "RGBA").resize((nw, nh), Image.Resampling.LANCZOS)
    piv_x_s = 300.5 * scale
    piv_y_s = 114.7 * scale
    paste_x = int(round(out_w * 0.5 - piv_x_s))
    paste_y = int(round(out_h * 0.5 - piv_y_s))

    canvas = Image.new("RGBA", (out_w, out_h), (0, 0, 0, 0))
    arr = np.array(blade_im)
    sh = np.zeros_like(arr)
    sh[:, :, :3] = (14, 10, 8)
    sh[:, :, 3] = np.clip(arr[:, :, 3].astype(np.float32) * 0.44, 0, 255).astype(np.uint8)
    sh_im = Image.fromarray(sh, "RGBA").filter(ImageFilter.GaussianBlur(2.8))
    canvas.alpha_composite(sh_im, (paste_x + 2, paste_y + 4))
    canvas.alpha_composite(blade_im, (paste_x, paste_y))
    return canvas


def _build_serrated_tape_strip(w: int = 148, h: int = 52) -> Image.Image:
    """Crisp translucent aged cream masking-tape strip with serrated torn ends for the Collage transition wave."""
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw_masking_tape(im, w * 0.5, h * 0.5, length=116.0, width=28.0, angle_deg=0.0, seed=1409)
    return im


def build_theatre_motion_props() -> None:
    THEATRE_OUT.mkdir(parents=True, exist_ok=True)
    sheet_a_path = SRC_DIR / "collage_props_sheet_a_raw.png"
    sheet_b_path = SRC_DIR / "collage_props_sheet_b_raw.png"
    assert sheet_a_path.is_file() and sheet_b_path.is_file(), "Missing Victorian cutout master prop sheets!"

    sheet_a = np.array(Image.open(sheet_a_path).convert("RGB"))
    sheet_b = np.array(Image.open(sheet_b_path).convert("RGB"))

    # Sheet A (1376x768) verified 6-item boxes:
    #   TL armillary: (38, 35, 445, 450)   TC brass gear: (516, 40, 396, 404)   TR iron gear: (944, 41, 395, 403)
    #   BL shears:    (38, 513, 564, 219)  BC moon charm: (637, 472, 222, 260)  BR cloud:     (889, 498, 449, 233)
    armillary_rgba = _extract_green_cutout(sheet_a, (38, 35, 445, 450), keep_holes=True)
    gear_lg_rgba = _extract_green_cutout(sheet_a, (516, 40, 396, 404), keep_holes=True)
    gear_sm_rgba = _extract_green_cutout(sheet_a, (944, 41, 395, 403), keep_holes=True)
    moon_rgba = _extract_green_cutout(sheet_a, (637, 472, 222, 260), keep_holes=True)
    cloud_rgba = _extract_green_cutout(sheet_a, (889, 498, 449, 233), keep_holes=False)

    # Sheet B (1376x768) verified 6-item boxes:
    #   TL doily:     (34, 23, 434, 435)   TC sheet music: (503, 33, 480, 354)  TR damask wax: (1019, 30, 321, 346)
    #   BL star chart:(33, 480, 443, 262)  BC moth:        (500, 424, 565, 317) BR stamp:      (1090, 427, 252, 312)
    doily_rgba = _extract_green_cutout(sheet_b, (34, 23, 434, 435), keep_holes=True)
    music_rgba = _extract_green_cutout(sheet_b, (503, 33, 480, 354), keep_holes=False)
    damask_rgba = _extract_green_cutout(sheet_b, (1019, 30, 321, 346), keep_holes=False)
    starchart_rgba = _extract_green_cutout(sheet_b, (33, 480, 443, 262), keep_holes=False)
    moth_rgba = _extract_green_cutout(sheet_b, (500, 424, 565, 317), keep_holes=False)
    stamp_rgba = _extract_green_cutout(sheet_b, (1090, 427, 252, 312), keep_holes=False)

    _fit_with_paper_shadow(armillary_rgba, 512, 512, margin=14, shadow_dx=3, shadow_dy=5, shadow_alpha=0.40).save(
        THEATRE_OUT / "collage_armillary_ring.png", optimize=True
    )
    _fit_with_paper_shadow(gear_lg_rgba, 256, 256, margin=12, shadow_dx=3, shadow_dy=5, shadow_alpha=0.45).save(
        THEATRE_OUT / "collage_gear_large.png", optimize=True
    )
    _fit_with_paper_shadow(gear_sm_rgba, 192, 192, margin=10, shadow_dx=2, shadow_dy=4, shadow_alpha=0.45).save(
        THEATRE_OUT / "collage_gear_small.png", optimize=True
    )
    _build_hanging_mobile_from_cutout(moon_rgba, w=144, h=288, charm_max_w=108, charm_max_h=124, thread_len=156).save(
        THEATRE_OUT / "collage_pendulum_charm.png", optimize=True
    )
    _build_hanging_mobile_from_cutout(moth_rgba, w=164, h=288, charm_max_w=138, charm_max_h=92, thread_len=176).save(
        THEATRE_OUT / "collage_pendulum_moth.png", optimize=True
    )

    # Lantern Doily Halo: delicate scalloped antique gold/cream lace paper doily + soft warm candle glow disc!
    doily_im = _fit_with_paper_shadow(doily_rgba, 224, 224, margin=10, shadow_dx=0, shadow_dy=0, shadow_alpha=0.0)
    yy, xx = np.mgrid[0:224, 0:224].astype(np.float32)
    r_glow = np.hypot(xx - 112.0, yy - 112.0) / 86.0
    glow_a = np.clip(np.exp(-r_glow * r_glow * 1.85) * 0.46, 0.0, 1.0)
    glow_rgba = np.zeros((224, 224, 4), dtype=np.uint8)
    glow_rgba[:, :, :3] = (248, 206, 128)
    glow_rgba[:, :, 3] = (glow_a * 255.0).astype(np.uint8)
    halo_comp = Image.alpha_composite(Image.fromarray(glow_rgba, "RGBA"), doily_im)
    halo_comp.save(THEATRE_OUT / "collage_lantern_halo.png", optimize=True)

    _fit_with_paper_shadow(cloud_rgba, 440, 200, margin=12, shadow_dx=3, shadow_dy=6, shadow_alpha=0.38).save(
        THEATRE_OUT / "collage_cloud_strip.png", optimize=True
    )
    _fit_with_paper_shadow(music_rgba, 152, 118, margin=10, shadow_dx=2, shadow_dy=4, shadow_alpha=0.45).save(
        THEATRE_OUT / "collage_flutter_scrap_a.png", optimize=True
    )
    _fit_with_paper_shadow(damask_rgba, 132, 136, margin=10, shadow_dx=2, shadow_dy=4, shadow_alpha=0.45).save(
        THEATRE_OUT / "collage_flutter_scrap_b.png", optimize=True
    )
    _fit_with_paper_shadow(starchart_rgba, 156, 108, margin=10, shadow_dx=2, shadow_dy=4, shadow_alpha=0.45).save(
        THEATRE_OUT / "collage_flutter_scrap_c.png", optimize=True
    )
    _fit_with_paper_shadow(moth_rgba, 192, 128, margin=10, shadow_dx=2, shadow_dy=4, shadow_alpha=0.44).save(
        THEATRE_OUT / "collage_moth_cutout.png", optimize=True
    )
    _fit_with_paper_shadow(stamp_rgba, 116, 140, margin=10, shadow_dx=2, shadow_dy=4, shadow_alpha=0.45).save(
        THEATRE_OUT / "collage_stamp_cutout.png", optimize=True
    )
    _build_serrated_tape_strip(148, 52).save(THEATRE_OUT / "collage_tape_strip.png", optimize=True)
    _build_single_victorian_scissor_blade(sheet_a, out_w=320, out_h=160).save(
        THEATRE_OUT / "collage_scissor_blade.png", optimize=True
    )
    print(f"[Theatre Motion Props V2] Extracted 14 engraved Victorian paper-theatre cutouts -> {THEATRE_OUT}")


def write_manifest() -> None:
    manifest = {
        "style": "collage",
        "theme": "Dark Vintage Scrapbook Collage / Gekidan Inu Curry Living Stop-Motion Paper-Theatre",
        "generator": "image-generator (Antigravity built-in) + build_collage_assets.py",
        "assets": {
            "corridor": "images/rooms/imagination_beast/collage_corridor.png",
            "corridor_flow": "images/rooms/imagination_beast/collage_corridor_flow.png",
            "sky": "images/rooms/imagination_beast/collage_sky_panorama.png",
            "sky_flow": "images/rooms/imagination_beast/collage_sky_flow.png",
            "spine_skin": "STS2_Things/animations/monsters/imagination_beast/imagination_beast_collage.png",
            "card_patches": [
                "images/vfx/ui/card/collaged/collage_desc_patch_a.png",
                "images/vfx/ui/card/collaged/collage_desc_patch_b.png",
                "images/vfx/ui/card/collaged/collage_cost_patch.png",
                "images/vfx/ui/card/collaged/collage_corner_scrap.png",
            ],
            "theatre_motion_props": [
                "images/vfx/imagination_beast/collage/collage_gear_large.png",
                "images/vfx/imagination_beast/collage/collage_gear_small.png",
                "images/vfx/imagination_beast/collage/collage_armillary_ring.png",
                "images/vfx/imagination_beast/collage/collage_pendulum_charm.png",
                "images/vfx/imagination_beast/collage/collage_pendulum_moth.png",
                "images/vfx/imagination_beast/collage/collage_lantern_halo.png",
                "images/vfx/imagination_beast/collage/collage_cloud_strip.png",
                "images/vfx/imagination_beast/collage/collage_flutter_scrap_a.png",
                "images/vfx/imagination_beast/collage/collage_flutter_scrap_b.png",
                "images/vfx/imagination_beast/collage/collage_flutter_scrap_c.png",
                "images/vfx/imagination_beast/collage/collage_moth_cutout.png",
                "images/vfx/imagination_beast/collage/collage_stamp_cutout.png",
                "images/vfx/imagination_beast/collage/collage_tape_strip.png",
                "images/vfx/imagination_beast/collage/collage_scissor_blade.png",
            ],
        },
    }
    (SRC_DIR / "manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8", newline="\n")


def main() -> None:
    import sys
    if "--skin-only" in sys.argv:
        build_collage_spine_skin()
        print("COLLAGE_SKIN_ALIGN_PASS")
        return
    build_collage_corridor_and_sky()
    build_collage_spine_skin()
    build_card_collage_patches()
    build_theatre_motion_props()
    write_manifest()
    print("COLLAGE_ASSET_BUILD_PASS")


if __name__ == "__main__":
    main()
