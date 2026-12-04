"""Articulated 30-Bone 2.5D Shadowbox Spine 4.2 Skeleton for ThingsStillLifeFrame (静物陪框).

Coordinate system:
  - 1 Spine unit = 1 hero canvas pixel (1024x1024)
  - ORIGIN = (512, 1015): floating frame hovers ~90px above corridor stone floor (`Spine y = 0`),
    with soft elliptical `ground_shadow` anchored symmetrically at `(0, 0)`.
  - At `%Visuals` scale `0.280`, the 819px hero renders at ~229px tall in crisp companion scale
    in front-left of the ~340px Unframed Portrait!

2.5D Shadowbox Architecture (30 Bones):
  - `root` -> `ground_shadow`
  - `root` -> `frame_root` -> `frame_body` (`frame_rim_front` hollowed carved gold shadowbox bezel)
  - `frame_body` -> `canvas_bg` (`frame_canvas_bg` oversized +34px recessed baroque oil canvas w/ inverse parallax!)
  - `frame_body` -> `pitcher` -> `glaze_root` -> `glaze_mid` -> `glaze_tip` (3-bone travelling S-wave golden pour!)
  - `frame_body` -> `skull` -> `skull_jaw` (seamless lower cheek/maxilla/teeth bite stretch & chatter!)
  - `skull` -> `skull_eyes` (+ additive `eye_glow` stepped uncanny saccades!)
  - `skull` -> `spit_base` -> `spit_fan` (2-bone explosive spreading crimson-ochre pigment volley!)
  - `frame_body` -> `fruit_left`, `pear`, `fruit_right` (independent squeeze, hop, rattle & downhill gravity spill!)
  - `frame_body` -> `candle` -> `candle_flame` -> `flame_mid` -> `flame_tip` (3-bone S-curve airflow-drag flame + `flame_glow`)
  - `candle` -> `smoke_base` -> `smoke_mid` -> `smoke_tip` (3-bone matte-gouache curling wisp spawned on `die` snuff-out!)
  - `frame_body` -> `drip_gold_1` -> `drip_gold_2` -> `drip_gold_3` (3-bone viscous neck-thin + bulbous tip swell!)
  - `frame_body` -> `drip_plum_1` -> `drip_plum_2` -> `drip_plum_3` (3-bone viscous neck-thin + bulbous tip swell!)
"""
from __future__ import annotations

import numpy as np

NAME = 'still_life_frame'
ORIGIN = (512, 1015)
VIEW = dict(scale=0.30, W=480, H=420, ox=245, oy=372)

# Draw order back -> front (`eye_glow` auto-inserted after `skull_eyes`; `flame_glow` after `candle_flame`)
# `frame_canvas_bg` sits strictly BEHIND hollowed `frame_rim_front` so inverse 2.5D parallax shifts cleanly
# inside the gilded shadowbox window with zero edge gap and zero outer bleed!
# `candle_flame` & `candle_smoke` sit behind `candle_body` so the charred dark wick stays exact in front.
ORDER = [
    'ground_shadow',
    'paint_drip_gold',
    'paint_drip_plum',
    'frame_canvas_bg',
    'frame_rim_front',
    'fruit_left',
    'pear',
    'skull_cranium',
    'skull_eyes',
    'fruit_right',
    'candle_flame',
    'candle_smoke',
    'candle_body',
    'pitcher',
    'glaze_stream',
    'pigment_spit',
]

# Restrained warm flat-gouache-compatible additive flickers bound directly to moving flame & eye pinpricks
GLOW_OF = {
    'eye_glow': 'skull_eyes',
    'flame_glow': 'candle_flame',
}
GLOW_ALPHA = 0.70
GLOW_SCALE = 1.0

ADDITIVE_SLOTS = (
    'eye_glow',
    'flame_glow',
)

# Matte gouache VFX hidden at rest (`alpha = 0`), revealed in `die` (smoke), `cast` (glaze), & `attack` (spit)
HIDDEN_AT_REST = (
    'candle_smoke',
    'glaze_stream',
    'pigment_spit',
)

# Always track RGBA so transitions out of `die` / `summon` reset cleanly
FORCE_RGBA_SLOTS = (
    'skull_eyes',
    'candle_flame',
    'candle_smoke',
    'ground_shadow',
)

SPACING = {
    'ground_shadow': 48,
    'paint_drip_gold': 12,
    'paint_drip_plum': 12,
    'frame_canvas_bg': 48,
    'frame_rim_front': 40,
    'fruit_left': 24,
    'pear': 24,
    'skull_cranium': 18,
    'skull_eyes': 20,
    'eye_glow': 24,
    'fruit_right': 24,
    'candle_flame': 9,
    'candle_smoke': 16,
    'candle_body': 24,
    'flame_glow': 28,
    'pitcher': 28,
    'glaze_stream': 16,
    'pigment_spit': 24,
}

# 30 Articulated 2.5D Bones in 1024x1024 hero canvas coordinates
BONES = [
    ('root',           None,            ORIGIN),
    ('ground_shadow',  'root',          ORIGIN),

    # Floating baroque shadowbox frame root, rim bezel, and recessed parallax canvas backdrop
    ('frame_root',     'root',          (514, 488)),
    ('frame_body',     'frame_root',    (514, 488)),
    ('canvas_bg',      'frame_body',    (514, 488)),

    # Bronze/verdigris pouring ewer -> 3-bone flowing golden-ochre oil glaze stream
    ('pitcher',        'frame_body',    (584, 476)),
    ('glaze_root',     'pitcher',       (394, 322)),
    ('glaze_mid',      'glaze_root',    (352, 438)),
    ('glaze_tip',      'glaze_mid',     (328, 562)),

    # Chalky-ivory Spire skull -> seamless lower jaw/teeth articulation, glancing eyes & 2-bone pigment volley
    ('skull',          'frame_body',    (388, 514)),
    ('skull_jaw',      'skull',         (380, 572)),
    ('skull_eyes',     'skull',         (355, 529)),
    ('spit_base',      'skull',         (334, 588)),
    ('spit_fan',       'spit_base',     (224, 588)),

    # Three independently jostling, squeezing & tumbling still-life fruits
    ('fruit_left',     'frame_body',    (282, 646)),
    ('pear',           'frame_body',    (404, 686)),
    ('fruit_right',    'frame_body',    (516, 668)),

    # Wax candle -> 3-bone S-curve airflow-drag flame & 3-bone curling matte-gouache smoke wisp on `die`
    ('candle',         'frame_body',    (704, 704)),
    ('candle_flame',   'candle',        (706, 569)),
    ('flame_mid',      'candle_flame',  (706, 545)),
    ('flame_tip',      'flame_mid',     (707, 522)),
    ('smoke_base',     'candle',        (706, 558)),
    ('smoke_mid',      'smoke_base',    (700, 492)),
    ('smoke_tip',      'smoke_mid',     (710, 424)),

    # 3-bone viscous dangling ochre & bruised-plum paint tails (thin neck + bulbous tip swell!)
    ('drip_gold_1',    'frame_body',    (374, 782)),
    ('drip_gold_2',    'drip_gold_1',   (374, 830)),
    ('drip_gold_3',    'drip_gold_2',   (374, 874)),
    ('drip_plum_1',    'frame_body',    (600, 802)),
    ('drip_plum_2',    'drip_plum_1',   (600, 854)),
    ('drip_plum_3',    'drip_plum_2',   (600, 898)),
]

# Slot primary bone assignment
SKIN = {
    'ground_shadow':   [('ground_shadow', 1.0)],
    'paint_drip_gold': [('drip_gold_1', 0.34), ('drip_gold_2', 0.33), ('drip_gold_3', 0.33)],
    'paint_drip_plum': [('drip_plum_1', 0.34), ('drip_plum_2', 0.33), ('drip_plum_3', 0.33)],
    'frame_canvas_bg': [('canvas_bg', 1.0)],
    'frame_rim_front': [('frame_body', 1.0)],
    'fruit_left':      [('fruit_left', 1.0)],
    'pear':            [('pear', 1.0)],
    'skull_cranium':   [('skull', 0.65), ('skull_jaw', 0.35)],
    'skull_eyes':      [('skull_eyes', 1.0)],
    'fruit_right':     [('fruit_right', 1.0)],
    'candle_flame':    [('candle_flame', 0.34), ('flame_mid', 0.33), ('flame_tip', 0.33)],
    'candle_smoke':    [('smoke_base', 0.34), ('smoke_mid', 0.33), ('smoke_tip', 0.33)],
    'candle_body':     [('candle', 1.0)],
    'pitcher':         [('pitcher', 1.0)],
    'glaze_stream':    [('glaze_root', 0.34), ('glaze_mid', 0.33), ('glaze_tip', 0.33)],
    'pigment_spit':    [('spit_base', 0.5), ('spit_fan', 0.5)],
}


def _lin(a: float, b: float, x: float) -> float:
    """Linear ramp 0..1 from a to b (handles both ascending a < b and descending a > b!)."""
    if abs(b - a) < 1e-6:
        return 0.0
    return max(0.0, min(1.0, (x - a) / (b - a)))


def _prune(wl: list[tuple[str, float]]) -> list[tuple[str, float]]:
    kept = [(b, w) for b, w in wl if w > 1e-4]
    tot = sum(w for _, w in kept)
    return [(b, w / tot) for b, w in kept]


def _chain3(
    b1: str, b2: str, b3: str, v: float,
    a12: float, b12: float, a23: float, b23: float,
) -> list[tuple[str, float]]:
    """Smooth monotonic partition-of-unity 3-bone weights (at most 2 active bones per vertex)."""
    u12 = _lin(a12, b12, v)
    u23 = _lin(a23, b23, v)
    w1 = 1.0 - u12
    w3 = u23
    w2 = max(0.0, u12 - u23)
    return _prune([(b1, w1), (b2, w2), (b3, w3)])


def weights(part: str, world_pts: np.ndarray) -> list[list[tuple[str, float]]]:
    """Compute smooth, mathematically inversion-free linear blend skinning weights in 1024x1024 space."""
    out: list[list[tuple[str, float]]] = []

    if part == 'skull_cranium':
        # Seamless 2-bone cranium + lower cheekbone/maxilla/teeth jaw stretch!
        # Strictly 100% rigid on `skull` above y=556 so eye sockets (y=526..532) NEVER distort.
        for x, y in world_pts:
            u_y = _lin(556.0, 610.0, float(y))
            u_x = 1.0 - _lin(404.0, 476.0, float(x))
            u_jaw = u_y * u_x
            out.append(_prune([('skull', 1.0 - u_jaw), ('skull_jaw', u_jaw)]))
        return out

    if part == 'paint_drip_gold':
        for _, y in world_pts:
            out.append(_chain3('drip_gold_1', 'drip_gold_2', 'drip_gold_3', float(y), 788.0, 834.0, 838.0, 882.0))
        return out

    if part == 'paint_drip_plum':
        for _, y in world_pts:
            out.append(_chain3('drip_plum_1', 'drip_plum_2', 'drip_plum_3', float(y), 806.0, 856.0, 860.0, 906.0))
        return out

    if part == 'candle_flame':
        # Smooth 3-bone vertical blend from rooted wick base (y=568) -> mid (y=544) -> teardrop tip (y=516)
        for _, y in world_pts:
            out.append(_chain3('candle_flame', 'flame_mid', 'flame_tip', float(y), 567.0, 544.0, 542.0, 516.0))
        return out

    if part == 'candle_smoke':
        # Smooth 3-bone lazy rising wisp from wick (y=558) -> mid curl (y=486) -> upper plume (y=412)
        for _, y in world_pts:
            out.append(_chain3('smoke_base', 'smoke_mid', 'smoke_tip', float(y), 552.0, 488.0, 482.0, 412.0))
        return out

    if part == 'glaze_stream':
        # Smooth 3-bone liquid pouring ribbon from spout (y=322) -> mid belly (y=446) -> droplet tip (y=566)
        for _, y in world_pts:
            out.append(_chain3('glaze_root', 'glaze_mid', 'glaze_tip', float(y), 344.0, 444.0, 454.0, 566.0))
        return out

    if part == 'pigment_spit':
        # Smooth 112px horizontal blend from mouth origin (x=312) -> fanning outer spray (x=200)
        for x, _ in world_pts:
            u_fan = _lin(312.0, 200.0, float(x))
            out.append(_prune([('spit_base', 1.0 - u_fan), ('spit_fan', u_fan)]))
        return out

    if part == 'flame_glow':
        return [[('candle_flame', 1.0)] for _ in range(len(world_pts))]

    if part == 'eye_glow':
        return [[('skull_eyes', 1.0)] for _ in range(len(world_pts))]

    bone = SKIN[part][0][0]
    return [[(bone, 1.0)] for _ in range(len(world_pts))]
