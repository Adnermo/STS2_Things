import math
from collections import deque
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

VANILLA_DIR = Path(r"D:\Things\Things-Workspace\STS2-V111\images\ui\rest_site")
MOD_ROOT = Path(r"D:\Things\Things-Workspace\STS2_Things")
PREVIEW_DIR = MOD_ROOT / "source_assets" / "events_quests_20261202" / "previews"
PREVIEW_DIR.mkdir(parents=True, exist_ok=True)

W, H = 256, 169
SS = 4
SW, SH = W * SS, H * SS


def wobble_poly(pts, amp=2.0, seed=1):
    rng = np.random.default_rng(seed)
    out = []
    n = len(pts)
    for i in range(n):
        x0, y0 = pts[i]
        x1, y1 = pts[(i + 1) % n]
        dist = math.hypot(x1 - x0, y1 - y0)
        steps = max(1, int(dist / 32))
        for s in range(steps):
            t = s / steps
            px = x0 + (x1 - x0) * t
            py = y0 + (y1 - y0) * t
            if s > 0:
                px += rng.uniform(-amp, amp)
                py += rng.uniform(-amp, amp)
            out.append((px, py))
    return out


def transform_ellipse(pts, cx, cy, tilt_deg, squash_y):
    """Apply 3/4 perspective foreshortening around (cx, cy)."""
    a = math.radians(tilt_deg)
    ca, sa = math.cos(a), math.sin(a)
    out = []
    for x, y in pts:
        dx, dy = x - cx, y - cy
        rx = dx * ca - dy * sa
        ry = (dx * sa + dy * ca) * squash_y
        # rotate back
        fx = rx * ca + ry * sa + cx
        fy = -rx * sa + ry * ca + cy
        out.append((fx, fy))
    return out


def make_gear_poly(cx, cy, r_outer, r_root, n_teeth=8, tooth_frac=0.44, phase=0.0):
    pts = []
    step = 2 * math.pi / n_teeth
    for i in range(n_teeth):
        a0 = phase + i * step
        a1 = a0 + step * (0.5 - tooth_frac * 0.52)
        a2 = a0 + step * (0.5 - tooth_frac * 0.34)
        a3 = a0 + step * (0.5 + tooth_frac * 0.34)
        a4 = a0 + step * (0.5 + tooth_frac * 0.52)
        for ang, rad in [(a0, r_root), (a1, r_root), (a2, r_outer), (a3, r_outer), (a4, r_root)]:
            pts.append((cx + math.cos(ang) * rad, cy + math.sin(ang) * rad))
    return pts


def draw_extruded_poly(draw, pts, dx, dy, side_fill, top_fill, outline=(12, 10, 14, 255), width=13):
    """Render chunky 2.5D Mega Crit extruded silhouette with dark side-wall thickness."""
    # Draw shifted shadow layers to form solid continuous side wall
    steps = max(4, int(math.hypot(dx, dy) / 3))
    for s in range(steps, 0, -1):
        f = s / steps
        sh_pts = [(x + dx * f, y + dy * f) for x, y in pts]
        col = outline if s == steps else side_fill
        draw.polygon(sh_pts, fill=col)
    # Outline around the extruded bottom edge
    bot_pts = [(x + dx, y + dy) for x, y in pts]
    draw.line(bot_pts + [bot_pts[0]], fill=outline, width=width, joint="curve")
    # Fill side band cleanly
    for s in range(steps - 1, 0, -1):
        f = s / steps
        sh_pts = [(x + dx * f, y + dy * f) for x, y in pts]
        draw.polygon(sh_pts, fill=side_fill)
    # Top face + crisp dark outline
    draw.polygon(pts, fill=top_fill)
    draw.line(pts + [pts[0]], fill=outline, width=width, joint="curve")


def add_sticker_rim(fg_rgba: Image.Image, rim_rgb: tuple[int, int, int], rim_px: int = 13) -> Image.Image:
    a = fg_rgba.split()[3]
    dil = a
    rem = rim_px
    while rem > 0:
        step = min(rem, 4)
        dil = dil.filter(ImageFilter.MaxFilter(size=step * 2 + 1))
        rem -= step
    dil = dil.filter(ImageFilter.GaussianBlur(radius=1.0))
    dil_arr = np.clip((np.array(dil, dtype=np.float32) - 40.0) * 1.45, 0, 255).astype(np.uint8)
    rim_layer = Image.new("RGBA", fg_rgba.size, (*rim_rgb, 0))
    rim_layer.putalpha(Image.fromarray(dil_arr, mode="L"))
    rim_layer.alpha_composite(fg_rgba)
    return rim_layer


def stamp_vanilla_card(bg_hi: Image.Image, fg_hi: Image.Image, rim_rgb, border_rgb, rim_px=13) -> Image.Image:
    comp = bg_hi.convert("RGBA")
    comp.alpha_composite(add_sticker_rim(fg_hi, rim_rgb, rim_px=rim_px))
    art = comp.convert("RGB").resize((W, H), Image.Resampling.LANCZOS)

    vanilla_heal = Image.open(VANILLA_DIR / "option_heal.png").convert("RGBA")
    outer_alpha_u8 = np.array(vanilla_heal)[:, :, 3]
    alpha_img = Image.fromarray(outer_alpha_u8, mode="L")
    eroded_img = alpha_img.filter(ImageFilter.MinFilter(size=9))
    eroded_soft = eroded_img.filter(ImageFilter.GaussianBlur(radius=0.75))
    inner_mask = np.array(eroded_soft, dtype=np.float32) / 255.0

    rng = np.random.default_rng(777)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    dx = np.minimum(xx, W - 1 - xx) / 36.0
    dy = np.minimum(yy, H - 1 - yy) / 28.0
    edge_prox = np.clip(1.0 - np.minimum(dx, dy), 0.0, 1.0) ** 1.6
    speckle_dark = 1.0 - 0.16 * (rng.random((H, W)) < (0.045 * edge_prox)).astype(np.float32)

    art_arr = np.array(art, dtype=np.float32) * speckle_dark[:, :, None]
    b_col = np.array(border_rgb, dtype=np.float32)[None, None, :]
    rgb = art_arr * inner_mask[:, :, None] + b_col * (1.0 - inner_mask[:, :, None])
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[:, :, :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    out[:, :, 3] = outer_alpha_u8
    return Image.fromarray(out, mode="RGBA")


def build_forge_star() -> Image.Image:
    """Button 1 (铸星): User-approved flat-cel anvil + molten star-blade + flames from things_star_blank_quest.png."""
    src = Image.open(MOD_ROOT / "images/packed/card_portraits/quest/things_star_blank_quest.png").convert("RGB")
    arr = np.array(src, dtype=np.float32)
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
    is_bg = ((b > r + 22) & (b > g + 35) & (g < 44) & (r < 72))
    hh, ww = is_bg.shape
    vis = np.zeros((hh, ww), dtype=bool)
    q = deque()
    for x in range(ww):
        if is_bg[0, x]: vis[0, x] = True; q.append((0, x))
        if is_bg[hh - 1, x]: vis[hh - 1, x] = True; q.append((hh - 1, x))
    for y in range(hh):
        if is_bg[y, 0]: vis[y, 0] = True; q.append((y, 0))
        if is_bg[y, ww - 1]: vis[y, ww - 1] = True; q.append((y, ww - 1))
    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy-1, cx), (cy+1, cx), (cy, cx-1), (cy, cx+1)):
            if 0 <= ny < hh and 0 <= nx < ww and not vis[ny, nx] and is_bg[ny, nx]:
                vis[ny, nx] = True
                q.append((ny, nx))
    fg_mask = (~vis).astype(np.uint8) * 255
    m_img = Image.fromarray(fg_mask, mode="L").filter(ImageFilter.GaussianBlur(radius=0.8))
    rgba = src.convert("RGBA")
    rgba.putalpha(m_img)
    crop = rgba.crop(m_img.getbbox())

    # Muted dusty twilight-indigo radial backdrop (matches option_smith!)
    bg = Image.new("RGB", (SW, SH), (56, 68, 108))
    draw = ImageDraw.Draw(bg)
    cx, cy = SW * 0.50, SH * 0.56
    rad = SW * 1.15
    for i in range(6):
        a0 = math.radians(i * 60 - 14)
        a1 = math.radians(i * 60 + 14)
        draw.polygon([(cx, cy), (cx + math.cos(a0)*rad, cy + math.sin(a0)*rad),
                      (cx + math.cos(a1)*rad, cy + math.sin(a1)*rad)], fill=(78, 95, 146))

    # Ground anvil base right onto bottom edge (exiting slightly like option_smith!)
    scale = min((SW * 0.90) / crop.width, (SH * 0.96) / crop.height)
    nw, nh = int(crop.width * scale), int(crop.height * scale)
    crop_hi = crop.resize((nw, nh), Image.Resampling.LANCZOS)
    fg = Image.new("RGBA", (SW, SH), (0, 0, 0, 0))
    fg.alpha_composite(crop_hi, ((SW - nw) // 2, SH - nh + 18))
    return stamp_vanilla_card(bg, fg, rim_rgb=(54, 214, 255), border_rgb=(36, 44, 78), rim_px=13)


def extract_approved_windup_key() -> Image.Image:
    """Extract the ACTUAL hand-painted Mega Crit c/d flat-cel golden wind-up key directly from
    our user-approved things_broken_finch_quest.png! Zero primitive geometric feel!"""
    src = Image.open(MOD_ROOT / "images/packed/card_portraits/quest/things_broken_finch_quest.png").convert("RGB")
    # In things_broken_finch_quest (1000x760), the big golden wind-up key sits cleanly at upper-right
    # x: 525..780, y: 80..375 against uniform dark slate-teal backdrop!
    crop_rgb = src.crop((525, 80, 790, 385))
    arr = np.array(crop_rgb, dtype=np.float32)
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
    # Slate-teal backdrop has B > R + 15 and R < 65; golden key has R > B + 20 or dark outline near gold
    is_bg = (b > r + 10) & (r < 62) & (g < 95)
    # Also mask out the bronze bird shoulder at bottom-left of this crop (x < 82, y > 175)
    hh, ww = is_bg.shape
    yy, xx = np.mgrid[0:hh, 0:ww]
    bird_corner = (xx + (hh - 1 - yy) * 0.85 < 165) & (yy > 140)
    is_bg = is_bg | bird_corner

    # Keep largest connected component of non-bg (the wind-up key + its black outline!)
    fg_bin = (~is_bg)
    # Flood-fill from outer border of is_bg to keep inner holes transparent too!
    out_alpha = np.where(fg_bin, 255, 0).astype(np.uint8)
    # Remove tiny isolated specks
    m_img = Image.fromarray(out_alpha, mode="L")
    # Clean 1px feather
    m_img = m_img.filter(ImageFilter.MedianFilter(size=3))
    rgba = crop_rgb.convert("RGBA")
    rgba.putalpha(m_img)
    return rgba.crop(m_img.getbbox())


def build_wind_up_prop() -> Image.Image:
    """Button 2 (组装上弦): Chunky 3/4 extruded antique-bronze cogwheel + user-approved hand-painted
    Mega Crit brass wind-up key + crisp curved motion wedges!"""
    bg = Image.new("RGB", (SW, SH), (62, 122, 118))
    bdraw = ImageDraw.Draw(bg)
    wave1 = [(0, SH*0.74), (SW*0.26, SH*0.58), (SW*0.64, SH*0.36), (SW, SH*0.26),
             (SW, SH*0.44), (SW*0.64, SH*0.55), (SW*0.28, SH*0.77), (0, SH*0.92)]
    wave2 = [(0, SH*0.18), (SW*0.34, SH*0.07), (SW*0.68, SH*0.17), (SW, SH*0.04),
             (SW, SH*0.17), (SW*0.68, SH*0.29), (SW*0.34, SH*0.19), (0, SH*0.31)]
    bdraw.polygon(wave1, fill=(92, 154, 146))
    bdraw.polygon(wave2, fill=(92, 154, 146))

    fg = Image.new("RGBA", (SW, SH), (0, 0, 0, 0))
    d = ImageDraw.Draw(fg)

    # 1. Chunky 3/4 perspective extruded antique-bronze gear grounded at lower-left!
    gx, gy = SW * 0.37, SH * 0.66
    raw_gear = wobble_poly(make_gear_poly(gx, gy, 245, 185, n_teeth=8, tooth_frac=0.45, phase=0.22), amp=2.0, seed=12)
    persp_gear = transform_ellipse(raw_gear, gx, gy, tilt_deg=-26, squash_y=0.78)
    draw_extruded_poly(d, persp_gear, dx=14, dy=34,
                       side_fill=(78, 46, 22, 255), top_fill=(164, 108, 52, 255),
                       outline=(12, 10, 14, 255), width=14)

    # Inner recessed face + crisp flat Mega Crit cel highlight & dark shadow wedge (3 flat tones!)
    raw_in = [(gx + math.cos(a)*148, gy + math.sin(a)*148) for a in np.linspace(0, 2*math.pi, 26, endpoint=False)]
    persp_in = transform_ellipse(wobble_poly(raw_in, 1.5, 19), gx, gy, -26, 0.78)
    d.polygon(persp_in, fill=(196, 138, 66, 255))
    d.line(persp_in + [persp_in[0]], fill=(12, 10, 14, 255), width=11, joint="curve")

    # Dark flat shadow crescent bottom-right
    cres_raw = [(gx + math.cos(a)*140, gy + math.sin(a)*140) for a in np.linspace(-0.1, 2.5, 14)] + \
               [(gx + math.cos(a)*82, gy + math.sin(a)*82) for a in np.linspace(2.5, -0.1, 10)]
    d.polygon(transform_ellipse(cres_raw, gx, gy, -26, 0.78), fill=(104, 64, 30, 255))
    # Bright warm gold rim sliver upper-left
    hl_raw = [(gx + math.cos(a)*140, gy + math.sin(a)*140) for a in np.linspace(3.0, 4.8, 12)] + \
             [(gx + math.cos(a)*106, gy + math.sin(a)*106) for a in np.linspace(4.8, 3.0, 10)]
    d.polygon(transform_ellipse(hl_raw, gx, gy, -26, 0.78), fill=(242, 198, 104, 255))

    # Deep pitch-black axle recess
    raw_hub = [(gx + math.cos(a)*62, gy + math.sin(a)*62) for a in np.linspace(0, 2*math.pi, 20, endpoint=False)]
    persp_hub = transform_ellipse(raw_hub, gx, gy, -26, 0.78)
    d.polygon(persp_hub, fill=(14, 12, 18, 255))
    d.line(persp_hub + [persp_hub[0]], fill=(12, 10, 14, 255), width=10, joint="curve")

    # 2. Composite the ACTUAL hand-painted Mega Crit c/d brass wind-up key plugged into the axle!
    key_img = extract_approved_windup_key()
    # Scale boldly so key rises dramatically toward upper-right!
    ks = 1.95
    kw, kh = int(key_img.width * ks), int(key_img.height * ks)
    key_hi = key_img.resize((kw, kh), Image.Resampling.LANCZOS)
    # Position shaft bottom-left right inside the axle socket (gx, gy)
    kx = int(gx - kw * 0.14)
    ky = int(gy - kh * 0.84)
    fg.alpha_composite(key_hi, (kx, ky))

    # 3. Bold hand-cut pale-yellow turning motion wedges around the key bow!
    d = ImageDraw.Draw(fg)
    w1 = [(kx + kw*0.04, ky + kh*0.18), (kx + kw*0.24, ky - 22), (kx + kw*0.48, ky - 18),
          (kx + kw*0.26, ky + 6), (kx + kw*0.10, ky + kh*0.24)]
    w2 = [(kx + kw*0.92, ky + kh*0.54), (kx + kw*1.04, ky + kh*0.76), (kx + kw*0.86, ky + kh*0.95),
          (kx + kw*0.90, ky + kh*0.74), (kx + kw*0.82, ky + kh*0.58)]
    for wpts in (w1, w2):
        d.polygon(wpts, fill=(255, 238, 128, 255))
        d.line(wpts + [wpts[0]], fill=(12, 10, 14, 255), width=8, joint="curve")

    return stamp_vanilla_card(bg, fg, rim_rgb=(255, 224, 52), border_rgb=(36, 78, 76), rim_px=13)


def build_overclock_prop() -> Image.Image:
    """Button 3 (超频改弦): Chunky 3/4 extruded gilded gear-core anchored low + ONE MASSIVE BOLD
    Mega Crit jagged electric-cyan lightning bolt + crisp spark wedges (matches option_kindle & option_smith!)."""
    bg = Image.new("RGB", (SW, SH), (104, 68, 148))
    bdraw = ImageDraw.Draw(bg)
    left_wave = [(0, 0), (SW*0.22, 0), (SW*0.14, SH*0.26), (SW*0.28, SH*0.44),
                 (SW*0.12, SH*0.68), (SW*0.24, SH*0.86), (SW*0.16, SH), (0, SH)]
    right_wave = [(SW, 0), (SW*0.78, 0), (SW*0.86, SH*0.24), (SW*0.72, SH*0.46),
                  (SW*0.88, SH*0.70), (SW*0.76, SH*0.88), (SW*0.84, SH), (SW, SH)]
    bdraw.polygon(left_wave, fill=(138, 98, 186))
    bdraw.polygon(right_wave, fill=(138, 98, 186))

    fg = Image.new("RGBA", (SW, SH), (0, 0, 0, 0))
    d = ImageDraw.Draw(fg)

    # 1. Massive 3/4 perspective gilded bronze gear grounded solidly near bottom (exiting slightly like option_smith!)
    cx, cy = SW * 0.50, SH * 0.72
    raw_gear = wobble_poly(make_gear_poly(cx, cy, 295, 228, n_teeth=10, tooth_frac=0.45, phase=0.14), amp=2.2, seed=41)
    persp_gear = transform_ellipse(raw_gear, cx, cy, tilt_deg=0, squash_y=0.58)
    draw_extruded_poly(d, persp_gear, dx=0, dy=48,
                       side_fill=(96, 56, 18, 255), top_fill=(224, 166, 48, 255),
                       outline=(12, 10, 16, 255), width=14)

    # Flat gold top-left highlight & dark bronze shadow on gear rim
    raw_ring = [(cx + math.cos(a)*182, cy + math.sin(a)*182) for a in np.linspace(0, 2*math.pi, 26, endpoint=False)]
    persp_ring = transform_ellipse(wobble_poly(raw_ring, 1.5, 43), cx, cy, 0, 0.58)
    d.polygon(persp_ring, fill=(154, 100, 28, 255))
    d.line(persp_ring + [persp_ring[0]], fill=(12, 10, 16, 255), width=12, joint="curve")

    # Deep glowing electric-cyan core basin in center of gear!
    raw_basin = [(cx + math.cos(a)*126, cy + math.sin(a)*126) for a in np.linspace(0, 2*math.pi, 22, endpoint=False)]
    persp_basin = transform_ellipse(raw_basin, cx, cy, 0, 0.58)
    d.polygon(persp_basin, fill=(10, 18, 34, 255))
    d.line(persp_basin + [persp_basin[0]], fill=(12, 10, 16, 255), width=11, joint="curve")

    raw_glow = [(cx + math.cos(a)*98, cy + math.sin(a)*98) for a in np.linspace(0, 2*math.pi, 20, endpoint=False)]
    d.polygon(transform_ellipse(raw_glow, cx, cy, 0, 0.58), fill=(0, 226, 255, 255))
    raw_hot = [(cx + math.cos(a)*58, cy + math.sin(a)*58) for a in np.linspace(0, 2*math.pi, 18, endpoint=False)]
    d.polygon(transform_ellipse(raw_hot, cx, cy, 0, 0.58), fill=(235, 254, 255, 255))

    # 2. ONE GIANT, ICONIC, BOLD HAND-CUT ELECTRIC-CYAN LIGHTNING BOLT erupting straight out of the core!
    # Thick, sculptural, 2-tone flat cel (white-cyan core + deep teal-cyan edge + chunky pitch-black shadow)
    bolt_outer = [
        (cx - 24, cy + 10),
        (cx - 88, cy - 150),
        (cx - 8, cy - 155),
        (cx - 102, cy - 335),
        (cx + 28, cy - 365),
        (cx + 128, cy - 465),  # crisp jagged apex near top!
        (cx + 42, cy - 275),
        (cx + 118, cy - 268),
        (cx + 28, cy - 115),
        (cx + 88, cy - 105),
        (cx + 22, cy + 12),
    ]
    # Pitch-black shadow offset behind bolt
    bolt_sh = [(x + 14, y + 12) for x, y in bolt_outer]
    d.polygon(bolt_sh, fill=(12, 10, 16, 255))
    # Main electric cyan body + crisp black outline
    d.polygon(bolt_outer, fill=(0, 224, 255, 255))
    d.line(bolt_outer + [bolt_outer[0]], fill=(12, 10, 16, 255), width=13, joint="curve")
    # Crisp flat bright-white inner lightning facet (no internal black lines!)
    bolt_inner = [
        (cx - 8, cy - 6),
        (cx - 52, cy - 135),
        (cx + 16, cy - 140),
        (cx - 56, cy - 315),
        (cx + 76, cy - 418),
        (cx + 16, cy - 260),
        (cx + 72, cy - 252),
        (cx + 6, cy - 104),
        (cx + 44, cy - 95),
    ]
    d.polygon(bolt_inner, fill=(228, 254, 255, 255))

    # 3. 4 bold flat cyan-and-yellow spark wedges flying outward (exact option_smith / option_kindle energy!)
    sparks = [
        ([(cx - 175, cy - 185), (cx - 315, cy - 255), (cx - 155, cy - 140)], (0, 236, 255, 255)),
        ([(cx + 175, cy - 175), (cx + 320, cy - 245), (cx + 160, cy - 130)], (0, 236, 255, 255)),
        ([(cx - 210, cy - 45), (cx - 335, cy - 65), (cx - 198, cy - 15)], (255, 236, 110, 255)),
        ([(cx + 215, cy - 45), (cx + 340, cy - 65), (cx + 202, cy - 15)], (255, 236, 110, 255)),
    ]
    for spts, scol in sparks:
        d.polygon(spts, fill=scol)
        d.line(spts + [spts[0]], fill=(12, 10, 16, 255), width=9, joint="curve")

    return stamp_vanilla_card(bg, fg, rim_rgb=(0, 238, 255), border_rgb=(66, 42, 98), rim_px=13)


def main():
    b1 = build_forge_star()
    b2 = build_wind_up_prop()
    b3 = build_overclock_prop()

    top_names = ["option_heal.png", "option_smith.png", "option_dig.png", "option_cook.png"]
    gap = 16
    sheet = Image.new("RGBA", (W * 4 + gap * 5, H * 2 + gap * 3), (22, 26, 35, 255))
    for i, n in enumerate(top_names):
        sheet.alpha_composite(Image.open(VANILLA_DIR / n).convert("RGBA"), (gap + i * (W + gap), gap))
    sheet.alpha_composite(Image.open(VANILLA_DIR / "option_lift.png").convert("RGBA"), (gap, gap * 2 + H))
    for i, bm in enumerate([b1, b2, b3]):
        sheet.alpha_composite(bm, (gap + (i + 1) * (W + gap), gap * 2 + H))

    out = PREVIEW_DIR / "test_plan_a_vs_vanilla.png"
    sheet.convert("RGB").save(out)
    # Also save individual candidates ready for inspection / deployment
    b1.save(PREVIEW_DIR / "cand_option_things_forge_star.png")
    b2.save(PREVIEW_DIR / "cand_option_things_wind_finch.png")
    b3.save(PREVIEW_DIR / "cand_option_things_overclock_finch.png")
    print("Saved:", out)


if __name__ == "__main__":
    main()
