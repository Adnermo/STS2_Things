"""100% Solid Monolithic Stone Facet, Articulated Leg & Tactile Debris Decomposition for ThingsTetraConstruct V3.

Zero hollow cardboard shells or interior backing cards:
  - Tetra Form (7 solid parts):
      tetra_leg_l, tetra_leg_br, tetra_leg_r, tetra_leg_fl, tetra_base (solid bevel skirt only),
      tetra_face_right, tetra_face_left
  - Hexa Form (7 solid parts — NO hollow `hexa_under` cavity!):
      hexa_leg_bl, hexa_leg_l, hexa_leg_r, hexa_leg_fr,
      hexa_face_right, hexa_face_front, hexa_face_top
  - Tactile Matte Stone Dust & Solid Boulders/Chips (8 parts):
      dust_l, dust_r       (painterly floor-impact stone dust clouds)
      chunk_1, chunk_2     (thick 3-facet beveled 3D terracotta stone boulders for reforging & shatter)
      crumb_1, crumb_2     (angular slate-teal chips)
      crumb_3, crumb_4     (angular terracotta-ochre chips)
  - Additive Geometric Fracture & Forge VFX (3 parts):
      fracture_veins       (crisp hairline molten-amber geometric cracks across solid stone)
      refold_glow          (tight faceted prism forge flare)
      plating_sheen        (crisp geometric stone-armor diamond glint)
"""
from __future__ import annotations

import json
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC_DIR = HERE / 'source'
PARTS_DIR = HERE / 'parts'
OUT_DIR = HERE / 'out'
PARTS_DIR.mkdir(parents=True, exist_ok=True)
OUT_DIR.mkdir(parents=True, exist_ok=True)

TETRA_SRC = SRC_DIR / 'tetra_hero_rgba.png'
HEXA_SRC = SRC_DIR / 'hexa_hero_rgba.png'


def poly_mask(h: int, w: int, pts) -> np.ndarray:
    m = np.zeros((h, w), np.uint8)
    cv2.fillPoly(m, [np.array(pts, np.int32)], 255)
    return m > 0


def extract_layer(rgba: np.ndarray, mask: np.ndarray) -> np.ndarray:
    out = np.zeros_like(rgba)
    sel = mask & (rgba[..., 3] > 0)
    out[sel] = rgba[sel]
    return out


def extend_leg_upward(layer: np.ndarray, ext_px: int = 40) -> np.ndarray:
    """Extend leg socket upward under solid base so articulated IK never exposes a hip gap."""
    out = layer.copy()
    a = out[..., 3] > 40
    ys, xs = np.where(a)
    if len(ys) == 0:
        return out
    for x in range(int(xs.min()), int(xs.max()) + 1):
        col_ys = np.where(a[:, x])[0]
        if len(col_ys) == 0:
            continue
        top_y = int(col_ys.min())
        sample_y = min(top_y + 4, int(col_ys.max()))
        px = out[sample_y, x].copy()
        px_rgb = (px[:3].astype(np.float32) * 0.84).clip(0, 255).astype(np.uint8)
        for dy in range(1, ext_px + 1):
            ny = top_y - dy
            if ny < 0:
                break
            fade = 1.0 if dy <= ext_px - 6 else max(0.0, (ext_px - dy) / 6.0)
            out[ny, x, :3] = px_rgb
            out[ny, x, 3] = int(round(px[3] * fade))
    return out


def make_fracture_veins(w: int = 520, h: int = 620) -> np.ndarray:
    """Asymmetric, sharp-angled geological stone fracture cracks (zero symmetric fishbone!)."""
    glow = np.zeros((h, w), np.float32)
    core = np.zeros((h, w), np.float32)

    # Organic, jagged asymmetric stone fault lines splitting across monolithic facets
    paths = [
        # Primary diagonal tectonic fault from upper ridge -> lower-right face
        [(246, 68), (228, 148), (258, 226), (218, 316), (268, 398), (332, 474), (374, 534)],
        # Sharp upper-left chisel fracture
        [(232, 162), (176, 198), (144, 266), (112, 304)],
        # Lower-left jagged splinter off center fault
        [(224, 306), (168, 358), (138, 434), (96, 476)],
        # Short upper-right stress crack
        [(254, 224), (318, 252), (376, 240), (414, 272)],
        # Tiny lower center wedge crack
        [(262, 392), (236, 468), (214, 536)],
    ]
    for i, pts in enumerate(paths):
        arr = np.array(pts, np.int32).reshape((-1, 1, 2))
        thick_c = 4 if i == 0 else 2
        thick_g = 13 if i == 0 else 8
        cv2.polylines(core, [arr], False, 1.0 if i == 0 else 0.82, thickness=thick_c, lineType=cv2.LINE_AA)
        cv2.polylines(glow, [arr], False, 0.80 if i == 0 else 0.55, thickness=thick_g, lineType=cv2.LINE_AA)

    glow = cv2.GaussianBlur(glow, (0, 0), 10.0)
    core_soft = cv2.GaussianBlur(core, (0, 0), 1.6)
    alpha = np.clip(glow * 0.88 + core_soft * 1.0, 0.0, 1.0)

    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dx = (xx - w * 0.5) / (w * 0.48)
    dy = (yy - h * 0.5) / (h * 0.48)
    edge = np.clip((1.0 - np.sqrt(dx * dx + dy * dy)) / 0.18, 0.0, 1.0)
    alpha *= edge

    img = np.zeros((h, w, 4), np.uint8)
    t = np.clip(core_soft * 1.15, 0.0, 1.0)
    img[..., 0] = np.clip(235 + 20 * t, 0, 255).astype(np.uint8)
    img[..., 1] = np.clip(148 + 96 * t, 0, 255).astype(np.uint8)
    img[..., 2] = np.clip(48 + 165 * t * t, 0, 255).astype(np.uint8)
    img[..., 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    return img


def make_refold_glow(size: int = 560) -> np.ndarray:
    """Tight faceted diamond prism forge flare (crisp geometric rays, zero blobby fog)."""
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    cx = cy = size * 0.5
    dx = (xx - cx) / (size * 0.44)
    dy = (yy - cy) / (size * 0.44)
    r2 = np.sqrt(dx * dx + dy * dy)
    r1 = np.abs(dx) + np.abs(dy)
    ang = np.arctan2(dy, dx)
    # 4 crisp orthogonal/diagonal geometric star rays + tight diamond halo
    rays = np.power(np.clip(np.cos(ang * 2.0) ** 2, 0.0, 1.0), 6.0) * np.exp(-r2 * 2.8)
    diamond_ring = np.exp(-((r1 - 0.52) / 0.11) ** 2) * 0.80
    core = np.clip(np.exp(-r1 * 3.6) * 0.92 + diamond_ring + rays * 0.65, 0.0, 1.0)
    edge_fade = np.clip((0.96 - r2) / 0.24, 0.0, 1.0)
    alpha = core * edge_fade

    img = np.zeros((size, size, 4), np.uint8)
    t = core
    img[..., 0] = np.clip(232 + 23 * t, 0, 255).astype(np.uint8)
    img[..., 1] = np.clip(154 + 92 * t, 0, 255).astype(np.uint8)
    img[..., 2] = np.clip(62 + 150 * t * t, 0, 255).astype(np.uint8)
    img[..., 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    return img


def make_plating_sheen(size: int = 520) -> np.ndarray:
    """Crisp faceted double-diamond stone-armor plating glint."""
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    cx = cy = size * 0.5
    dx = (xx - cx) / (size * 0.44)
    dy = (yy - cy) / (size * 0.44)
    r1 = np.abs(dx) + np.abs(dy)
    r2 = np.sqrt(dx * dx + dy * dy)
    ring1 = np.exp(-((r1 - 0.60) / 0.11) ** 2) * 0.90
    ring2 = np.exp(-((r1 - 0.34) / 0.09) ** 2) * 0.55
    edge_fade = np.clip((0.96 - r2) / 0.22, 0.0, 1.0)
    alpha = np.clip((ring1 + ring2) * edge_fade, 0.0, 1.0)

    img = np.zeros((size, size, 4), np.uint8)
    img[..., 0] = 232
    img[..., 1] = 244
    img[..., 2] = 248
    img[..., 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    return img


def make_dust_puff(w: int = 260, h: int = 116, flip_x: bool = False) -> np.ndarray:
    """Matte painterly STS2 floor-impact stone dust cloud."""
    img = np.zeros((h, w, 4), np.float32)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    lobes = [
        (0.26, 0.72, 0.24, 0.26, 0.84),
        (0.45, 0.60, 0.27, 0.31, 0.92),
        (0.66, 0.54, 0.23, 0.28, 0.78),
        (0.81, 0.68, 0.17, 0.21, 0.60),
        (0.36, 0.44, 0.19, 0.21, 0.64),
    ]
    alpha = np.zeros((h, w), np.float32)
    shade = np.zeros((h, w), np.float32)
    for cx_r, cy_r, rx_r, ry_r, weight in lobes:
        cx, cy = cx_r * w, cy_r * h
        rx, ry = rx_r * w, ry_r * h
        d = np.sqrt(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2)
        a_lobe = np.clip((1.0 - d) * 2.2, 0.0, 1.0) ** 1.35 * weight
        top_lit = np.clip(1.0 - (yy - (cy - ry)) / (2.0 * ry), 0.0, 1.0)
        shade = np.where(a_lobe > alpha, top_lit, shade)
        alpha = np.maximum(alpha, a_lobe)

    floor_fade = np.clip((h - 4.0 - yy) / 10.0, 0.0, 1.0)
    alpha *= floor_fade * 0.80

    img[..., 0] = 154 + 46 * shade
    img[..., 1] = 148 + 44 * shade
    img[..., 2] = 136 + 38 * shade
    img[..., 3] = alpha * 255.0
    out = np.clip(img, 0, 255).astype(np.uint8)
    if flip_x:
        out = out[:, ::-1].copy()
    return out


def make_stone_crumb(pts, light_rgb, mid_rgb, dark_rgb, size: int = 64) -> np.ndarray:
    """Crisp faceted STS2 angular stone chip with thin dark local-color contour & 2-tone flat shading."""
    img = np.zeros((size, size, 4), np.uint8)
    poly = np.array(pts, np.int32)
    mask = np.zeros((size, size), np.uint8)
    cv2.fillPoly(mask, [poly], 255)

    img[mask > 0, :3] = mid_rgb
    img[mask > 0, 3] = 255

    yy, xx = np.mgrid[0:size, 0:size]
    lit = (mask > 0) & ((xx + yy) < int(size * 0.96))
    img[lit, :3] = light_rgb

    eroded = cv2.erode(mask, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5)))
    edge = (mask > 0) & (eroded == 0)
    img[edge, :3] = dark_rgb
    return img


def make_solid_boulder(top_poly, left_poly, right_poly,
                       top_rgb, left_rgb, right_rgb, edge_rgb, size: int = 112) -> np.ndarray:
    """Thick 3-plane solid carved stone chunk (looks unmistakably dense & heavy, zero paper thinness)."""
    img = np.zeros((size, size, 4), np.uint8)
    union = np.zeros((size, size), np.uint8)
    for poly, col in ((top_poly, top_rgb), (left_poly, left_rgb), (right_poly, right_rgb)):
        m = np.zeros((size, size), np.uint8)
        cv2.fillPoly(m, [np.array(poly, np.int32)], 255)
        img[m > 0, :3] = col
        img[m > 0, 3] = 255
        union |= m
    # Crisp thin dark local-color outer silhouette & ridge bevel
    eroded = cv2.erode(union, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5)))
    border = (union > 0) & (eroded == 0)
    img[border, :3] = edge_rgb
    return img


def save_cropped_part(name: str, rgba: np.ndarray, meta: dict, origin_offset=(0, 0)) -> None:
    a = rgba[..., 3] > 2
    ys, xs = np.where(a)
    if len(ys) == 0:
        raise RuntimeError(f'Empty part {name}')
    pad = 2
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(rgba.shape[1], int(xs.max()) + 1 + pad)
    y1 = min(rgba.shape[0], int(ys.max()) + 1 + pad)
    crop = rgba[y0:y1, x0:x1]
    Image.fromarray(crop, 'RGBA').save(PARTS_DIR / f'{name}.png')
    meta[name] = {
        'x': int(x0 + origin_offset[0]),
        'y': int(y0 + origin_offset[1]),
        'w': int(x1 - x0),
        'h': int(y1 - y0),
    }


def main() -> None:
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    src_assets = ROOT / 'source_assets/monsters/tetra_construct'
    for fname in ('tetra_hero_rgba.png', 'hexa_hero_rgba.png'):
        dst = SRC_DIR / fname
        if not dst.is_file():
            import shutil
            shutil.copy2(src_assets / fname, dst)

    tetra = np.array(Image.open(TETRA_SRC).convert('RGBA'))
    hexa = np.array(Image.open(HEXA_SRC).convert('RGBA'))
    h, w = tetra.shape[:2]
    meta: dict = {}

    # 1. TETRA PARTS (100% SOLID — NO hollow backing triangle!)
    m_t_leg_l = poly_mask(h, w, [(145, 738), (235, 755), (232, 935), (145, 935)])
    m_t_leg_fl = poly_mask(h, w, [(355, 825), (455, 820), (450, 998), (355, 998)])
    m_t_leg_br = poly_mask(h, w, [(565, 785), (638, 778), (632, 916), (565, 916)])
    m_t_leg_r = poly_mask(h, w, [(775, 742), (868, 734), (865, 945), (775, 945)])

    t_leg_l = extend_leg_upward(extract_layer(tetra, m_t_leg_l), ext_px=40)
    t_leg_fl = extend_leg_upward(extract_layer(tetra, m_t_leg_fl), ext_px=42)
    t_leg_br = extend_leg_upward(extract_layer(tetra, m_t_leg_br), ext_px=40)
    t_leg_r = extend_leg_upward(extract_layer(tetra, m_t_leg_r), ext_px=40)

    all_t_legs = m_t_leg_l | m_t_leg_fl | m_t_leg_br | m_t_leg_r
    t_body = tetra.copy()
    t_body[all_t_legs] = 0

    # Clean solid lower bevel rim only (zero hollow dark interior backing!)
    m_t_base = poly_mask(h, w, [
        (85, 672), (366, 774), (945, 682),
        (945, 860), (382, 855), (85, 765),
    ]) & (~all_t_legs)
    t_base = extract_layer(t_body, m_t_base)

    m_t_face_l = poly_mask(h, w, [
        (502, 55), (80, 684), (374, 796), (390, 760),
    ]) & (~all_t_legs)
    t_face_l = extract_layer(t_body, m_t_face_l)

    m_t_face_r = poly_mask(h, w, [
        (494, 55), (362, 792), (948, 696), (948, 620),
    ]) & (~all_t_legs)
    t_face_r = extract_layer(t_body, m_t_face_r)

    save_cropped_part('tetra_leg_l', t_leg_l, meta)
    save_cropped_part('tetra_leg_br', t_leg_br, meta)
    save_cropped_part('tetra_leg_r', t_leg_r, meta)
    save_cropped_part('tetra_leg_fl', t_leg_fl, meta)
    save_cropped_part('tetra_base', t_base, meta)
    save_cropped_part('tetra_face_right', t_face_r, meta)
    save_cropped_part('tetra_face_left', t_face_l, meta)

    # 2. HEXA PARTS (100% SOLID — ZERO hollow `hexa_under` box backing!)
    m_h_leg_l = poly_mask(h, w, [(142, 726), (226, 756), (230, 930), (142, 930)])
    m_h_leg_fr = poly_mask(h, w, [(362, 816), (446, 822), (442, 996), (362, 996)])
    m_h_leg_bl = poly_mask(h, w, [(566, 792), (626, 782), (624, 914), (566, 914)])
    m_h_leg_r = poly_mask(h, w, [(784, 756), (858, 744), (854, 938), (782, 938)])

    h_leg_l = extend_leg_upward(extract_layer(hexa, m_h_leg_l), ext_px=40)
    h_leg_fr = extend_leg_upward(extract_layer(hexa, m_h_leg_fr), ext_px=42)
    h_leg_bl = extend_leg_upward(extract_layer(hexa, m_h_leg_bl), ext_px=40)
    h_leg_r = extend_leg_upward(extract_layer(hexa, m_h_leg_r), ext_px=40)

    all_h_legs = m_h_leg_l | m_h_leg_bl | m_h_leg_fr | m_h_leg_r
    h_body = hexa.copy()
    h_body[all_h_legs] = 0

    m_h_face_r = poly_mask(h, w, [
        (392, 282), (898, 190), (898, 758), (392, 838),
    ]) & (~all_h_legs)
    h_face_r = extract_layer(h_body, m_h_face_r)

    m_h_face_f = poly_mask(h, w, [
        (106, 158), (404, 282), (404, 838), (106, 738),
    ]) & (~all_h_legs)
    h_face_f = extract_layer(h_body, m_h_face_f)

    m_h_face_t = poly_mask(h, w, [
        (106, 168), (562, 84), (896, 198), (400, 294),
    ]) & (~all_h_legs)
    h_face_t = extract_layer(h_body, m_h_face_t)

    save_cropped_part('hexa_leg_bl', h_leg_bl, meta)
    save_cropped_part('hexa_leg_l', h_leg_l, meta)
    save_cropped_part('hexa_leg_r', h_leg_r, meta)
    save_cropped_part('hexa_leg_fr', h_leg_fr, meta)
    save_cropped_part('hexa_face_right', h_face_r, meta)
    save_cropped_part('hexa_face_front', h_face_f, meta)
    save_cropped_part('hexa_face_top', h_face_t, meta)

    # 3. ENVIRONMENTAL MATTE STONE DUST & THICK SOLID 3D STONE DEBRIS
    dust_l = make_dust_puff(260, 116, flip_x=True)
    dust_r = make_dust_puff(260, 116, flip_x=False)
    save_cropped_part('dust_l', dust_l, meta, origin_offset=(360 - 130, 976 - 108))
    save_cropped_part('dust_r', dust_r, meta, origin_offset=(664 - 130, 976 - 108))

    # 2 thick 3-plane solid carved stone boulders (for heavy solid shatter & reforging!)
    ch1 = make_solid_boulder(
        top_poly=[(22, 34), (62, 16), (94, 38), (52, 54)],
        left_poly=[(22, 34), (52, 54), (48, 94), (16, 74)],
        right_poly=[(52, 54), (94, 38), (88, 80), (48, 94)],
        top_rgb=(236, 206, 134), left_rgb=(198, 122, 66), right_rgb=(136, 72, 38), edge_rgb=(76, 38, 20),
        size=112,
    )
    ch2 = make_solid_boulder(
        top_poly=[(18, 42), (56, 22), (92, 34), (58, 56)],
        left_poly=[(18, 42), (58, 56), (54, 92), (20, 78)],
        right_poly=[(58, 56), (92, 34), (94, 72), (54, 92)],
        top_rgb=(228, 194, 122), left_rgb=(184, 108, 58), right_rgb=(122, 64, 34), edge_rgb=(70, 34, 18),
        size=112,
    )
    save_cropped_part('chunk_1', ch1, meta, origin_offset=(512 - 56, 960 - 56))
    save_cropped_part('chunk_2', ch2, meta, origin_offset=(512 - 56, 960 - 56))

    c1 = make_stone_crumb([(14, 18), (44, 10), (54, 34), (36, 52), (10, 42)], (188, 206, 204), (112, 136, 142), (46, 62, 68), 64)
    c2 = make_stone_crumb([(18, 12), (50, 20), (44, 48), (14, 44)], (176, 196, 194), (98, 122, 130), (42, 56, 62), 64)
    c3 = make_stone_crumb([(12, 22), (40, 10), (54, 32), (38, 52), (14, 44)], (232, 196, 126), (186, 108, 58), (82, 42, 22), 64)
    c4 = make_stone_crumb([(16, 14), (48, 18), (50, 44), (20, 50), (10, 32)], (224, 182, 112), (156, 84, 44), (74, 36, 18), 64)
    save_cropped_part('crumb_1', c1, meta, origin_offset=(512 - 32, 960 - 32))
    save_cropped_part('crumb_2', c2, meta, origin_offset=(512 - 32, 960 - 32))
    save_cropped_part('crumb_3', c3, meta, origin_offset=(512 - 32, 960 - 32))
    save_cropped_part('crumb_4', c4, meta, origin_offset=(512 - 32, 960 - 32))

    # 4. ADDITIVE GEOMETRIC FRACTURE VEINS, FORGE FLARE & ARMOR SHEEN
    fracture_veins = make_fracture_veins(520, 620)
    refold_glow = make_refold_glow(560)
    plating_sheen = make_plating_sheen(520)
    save_cropped_part('fracture_veins', fracture_veins, meta, origin_offset=(472 - 260, 480 - 310))
    save_cropped_part('refold_glow', refold_glow, meta, origin_offset=(512 - 280, 520 - 280))
    save_cropped_part('plating_sheen', plating_sheen, meta, origin_offset=(512 - 260, 520 - 260))

    (PARTS_DIR / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Extracted {len(meta)} solid parts -> {PARTS_DIR}')


if __name__ == '__main__':
    main()
