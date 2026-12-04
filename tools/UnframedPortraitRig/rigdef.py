"""Articulated 40-Bone 2.5D Spine 4.2 Skeleton for ThingsUnframedPortrait (越框肖像画).

Coordinate system:
  - 1 Spine unit = 1 hero canvas pixel (1024x1024)
  - ORIGIN = (512, 1020): floor shadow centered at Spine y = 0; floating ornate gilded frame hovers
    cleanly ~104..202px above the corridor floor, with lowest detached paint drops at Spine y = +36px.
  - At Godot Visuals scale 0.365, towering portrait renders at ~340px tall.

Upgraded Living-Oil-Painting Architecture:
  - `frame_canvas_bg` -> `canvas_painted_flat` -> `eyes_flat` -> `paint_ripple_veil` -> `frame_rim_front`:
      * `paint_ripple_veil` is now strictly BEHIND `frame_rim_front`, so the gilded wooden bevel naturally
        clips the chunky matte-gouache concentric wet-oil-paint swirl ripples!
      * 3-bone concentric ripple mesh (`veil_outer -> veil_mid -> veil_inner`) swells, counter-twists,
        and contracts inside the frame opening without ever leaking past the outer molding.
  - `emerge_anchor` -> `torso` -> `chest_upper` -> `neck` -> `head_emerged` -> (`jaw`, `eyes_emerged`):
      * Dedicated `jaw` bone gives eerie micro-articulation (breathe, clench on cleave, gasp on stagger/hurt).
      * Independent `cravat_ruff` sub-part (`cravat_root -> cravat_tip`) flutters & lags behind torso/slashes.
  - 4 independent trailing 2-bone wet-oil coat ribbon chains (`coat_L`, `coat_CL`, `coat_CR`, `coat_R`) for
    true travelling phase-offset viscous liquid waves across the tattered hem.
  - 4 separated falling oil-droplet slots (`drip_left`, `drip_mid` with 2-bone stretch neck, `drip_right_top`,
    `drip_right`) for continuous staggered stretch -> detach -> fall -> fade -> reform cycles.
  - Exact analytical 2-bone IK on `arm_grip` (`arm_grip_sh -> arm_grip_el -> arm_grip_hand`) locks the
    skeletal left claw directly onto the right wooden gilded molding when braced!
  - True 4-bone palette-knife whip arm (`arm_knife_sh -> arm_knife_el -> arm_knife_wr -> palette_knife`).
"""
from __future__ import annotations

import numpy as np

NAME = 'unframed_portrait'
ORIGIN = (512, 1020)
VIEW = dict(scale=0.30, W=520, H=440, ox=265, oy=390)

# Draw order back -> front (`paint_ripple_veil` strictly BEHIND `frame_rim_front`!)
ORDER = [
    'ground_shadow',
    'frame_canvas_bg',
    'canvas_painted_flat',
    'eyes_flat',
    'paint_ripple_veil',
    'frame_rim_front',
    'drip_left',
    'drip_mid',
    'drip_right_top',
    'drip_right',
    'torso_emerged',
    'cravat_ruff',
    'coat_drips',
    'arm_grip',
    'head_emerged',
    'eyes_emerged',
    'palette_knife',
    'arm_knife',
    'paint_slash_vfx',
]

# Slots hidden at setup / rest (`idle_loop` default emerged state)
HIDDEN_AT_REST = (
    'canvas_painted_flat',
    'eyes_flat',
    'paint_ripple_veil',
    'paint_slash_vfx',
)

# Always export explicit rgba timelines on cross-fading / droplet slots so Spine track-mixes
# and consecutive animation switches never leave stale alpha values!
FORCE_RGBA_SLOTS = (
    'canvas_painted_flat',
    'eyes_flat',
    'paint_ripple_veil',
    'drip_left',
    'drip_mid',
    'drip_right_top',
    'drip_right',
    'torso_emerged',
    'cravat_ruff',
    'coat_drips',
    'arm_grip',
    'head_emerged',
    'eyes_emerged',
    'palette_knife',
    'arm_knife',
    'paint_slash_vfx',
    'ground_shadow',
)

GLOW_OF: dict[str, str] = {}
ADDITIVE_SLOTS: tuple[str, ...] = ()

SPACING = {
    'ground_shadow':       64,
    'frame_canvas_bg':     96,
    'canvas_painted_flat': 64,
    'eyes_flat':           24,
    'paint_ripple_veil':   32,
    'frame_rim_front':     96,
    'drip_left':           14,
    'drip_mid':            12,
    'drip_right_top':      14,
    'drip_right':          12,
    'torso_emerged':       24,
    'cravat_ruff':         16,
    'coat_drips':          18,
    'arm_grip':            16,
    'head_emerged':        18,
    'eyes_emerged':        24,
    'palette_knife':       28,
    'arm_knife':           16,
    'paint_slash_vfx':     42,
}

# 40 Articulated 2.5D Bones in 1024x1024 hero canvas coordinates
BONES = [
    ('root',            None,            ORIGIN),
    ('ground_shadow',   'root',          (512, 1020)),

    # Floating ornate gilded picture frame + 2.5D perspective tilt/shear pivot
    ('frame_root',      'root',          (604, 484)),
    ('frame_tilt',      'frame_root',    (604, 484)),
    ('frame_bg_b',      'frame_tilt',    (604, 484)),

    # Recessed 2D oil-painted flat portrait & eerily darting amber eyes inside canvas plane
    ('canvas_flat',     'frame_tilt',    (604, 470)),
    ('eyes_flat',       'canvas_flat',   (556, 374)),

    # 3-bone concentric matte-gouache wet-oil-paint ripple mesh (strictly behind frame_rim_front!)
    ('veil_outer',      'frame_tilt',    (606, 470)),
    ('veil_mid',        'veil_outer',    (606, 470)),
    ('veil_inner',      'veil_mid',      (606, 470)),

    # Individual falling wet-paint droplets below bottom gilded rail
    ('drip_left',       'frame_tilt',    (539, 918)),
    ('drip_mid_top',    'frame_tilt',    (670, 924)),
    ('drip_mid_drop',   'drip_mid_top',  (670, 962)),
    ('drip_right_top',  'frame_tilt',    (724, 898)),
    ('drip_right',      'frame_tilt',    (723, 940)),

    # Master portal-breach anchor for emerged aristocrat (pulls sequentially into canvas on retreat!)
    ('emerge_anchor',   'frame_tilt',    (576, 468)),
    ('torso',           'emerge_anchor', (566, 512)),
    ('chest_upper',     'torso',         (528, 398)),

    # Independent fluttering crimson jabot / neck ruffle (2-bone chain)
    ('cravat_root',     'chest_upper',   (494, 370)),
    ('cravat_tip',      'cravat_root',   (522, 444)),

    # Long gaunt neck, chalky-ivory angular skull, articulated jaw/chin & amber eyes
    ('neck',            'chest_upper',   (474, 344)),
    ('head_emerged',    'neck',          (464, 316)),
    ('jaw',             'head_emerged',  (472, 318)),
    ('eyes_emerged',    'head_emerged',  (432, 270)),

    # 4 independent trailing 2-bone wet-oil coat-hem ribbon chains (travelling viscous liquid wave!)
    ('coat_L1',         'torso',         (536, 686)),
    ('coat_L2',         'coat_L1',       (536, 796)),
    ('coat_CL1',        'torso',         (592, 686)),
    ('coat_CL2',        'coat_CL1',      (592, 766)),
    ('coat_CR1',        'torso',         (664, 690)),
    ('coat_CR2',        'coat_CR1',      (660, 804)),
    ('coat_R1',         'torso',         (728, 690)),
    ('coat_R2',         'coat_R1',       (724, 782)),

    # Screen-left 4-bone palette-knife whip chain (shoulder -> elbow -> wrist/hand -> knife)
    ('arm_knife_sh',    'chest_upper',   (442, 412)),
    ('arm_knife_el',    'arm_knife_sh',  (398, 518)),
    ('arm_knife_wr',    'arm_knife_el',  (290, 594)),
    ('palette_knife',   'arm_knife_wr',  (232, 656)),

    # Screen-right 3-bone frame-gripping brace arm (analytical 2-bone IK to right wooden rail!)
    ('arm_grip_sh',     'chest_upper',   (636, 358)),
    ('arm_grip_el',     'arm_grip_sh',   (756, 376)),
    ('arm_grip_hand',   'arm_grip_el',   (796, 492)),

    # Matte vermilion & ochre impasto gouache slash burst VFX
    ('paint_slash',     'frame_tilt',    (230, 560)),
]

SKIN = {
    'ground_shadow':       [('ground_shadow', 1.0)],
    'frame_canvas_bg':     [('frame_bg_b', 1.0)],
    'canvas_painted_flat': [('canvas_flat', 1.0)],
    'eyes_flat':           [('eyes_flat', 1.0)],
    'paint_ripple_veil':   [('veil_outer', 0.34), ('veil_mid', 0.33), ('veil_inner', 0.33)],
    'frame_rim_front':     [('frame_bg_b', 1.0)],
    'drip_left':           [('drip_left', 1.0)],
    'drip_mid':            [('drip_mid_top', 0.5), ('drip_mid_drop', 0.5)],
    'drip_right_top':      [('drip_right_top', 1.0)],
    'drip_right':          [('drip_right', 1.0)],
    'torso_emerged':       [('torso', 0.55), ('chest_upper', 0.45)],
    'cravat_ruff':         [('chest_upper', 0.2), ('cravat_root', 0.4), ('cravat_tip', 0.4)],
    'coat_drips':          [
        ('torso', 0.2),
        ('coat_L1', 0.1), ('coat_L2', 0.1),
        ('coat_CL1', 0.1), ('coat_CL2', 0.1),
        ('coat_CR1', 0.1), ('coat_CR2', 0.1),
        ('coat_R1', 0.1), ('coat_R2', 0.1),
    ],
    'arm_grip':            [('arm_grip_sh', 0.34), ('arm_grip_el', 0.33), ('arm_grip_hand', 0.33)],
    'head_emerged':        [('head_emerged', 0.8), ('jaw', 0.2)],
    'eyes_emerged':        [('eyes_emerged', 1.0)],
    'palette_knife':       [('palette_knife', 1.0)],
    'arm_knife':           [('arm_knife_sh', 0.34), ('arm_knife_el', 0.33), ('arm_knife_wr', 0.33)],
    'paint_slash_vfx':     [('paint_slash', 1.0)],
}


def _lin(a: float, b: float, x: float) -> float:
    return max(0.0, min(1.0, (x - a) / max(b - a, 1e-6)))


def _prune(wl: list[tuple[str, float]]) -> list[tuple[str, float]]:
    kept = [(b, w) for b, w in wl if w > 1e-4]
    tot = sum(w for _, w in kept)
    return [(b, w / tot) for b, w in kept]


def weights(part: str, world_pts: np.ndarray) -> list[list[tuple[str, float]]]:
    """Compute smooth, wide-band, inversion-free linear blend skinning weights in 1024x1024 space."""
    out: list[list[tuple[str, float]]] = []

    if part == 'paint_ripple_veil':
        # 3-zone concentric perspective ellipse aligned with INNER_QUAD:
        # Outer rim (rn >= 0.86) stays 100% anchored to `veil_outer` behind `frame_rim_front`!
        for x, y in world_pts:
            xf, yf = float(x), float(y)
            dx = ((xf - 606.0) + (yf - 470.0) * 0.065) / 184.0
            dy = (yf - 470.0) / 288.0
            rn = float(np.hypot(dx, dy))
            u_mid = _lin(0.20, 0.50, rn)
            u_out = _lin(0.56, 0.86, rn)
            w_in = 1.0 - u_mid
            w_mid = u_mid - u_out
            w_out = u_out
            out.append(_prune([
                ('veil_inner', w_in),
                ('veil_mid', w_mid),
                ('veil_outer', w_out),
            ]))
        return out

    if part == 'drip_mid':
        # 2-bone viscous neck stretch on the tall central teardrop
        for _, y in world_pts:
            u = _lin(930.0, 974.0, float(y))
            out.append(_prune([('drip_mid_top', 1.0 - u), ('drip_mid_drop', u)]))
        return out

    if part == 'torso_emerged':
        # Wide 120px vertical linear band between lower/mid torso and high-collared chest_upper
        for _, y in world_pts:
            u_up = 1.0 - _lin(395.0, 515.0, float(y))
            out.append(_prune([('torso', 1.0 - u_up), ('chest_upper', u_up)]))
        return out

    if part == 'cravat_ruff':
        # Top knot stays pinned neatly inside the upturned teal collar; lower ruffled jabot waves freely!
        for _, y in world_pts:
            yf = float(y)
            u1 = _lin(366.0, 412.0, yf)
            u2 = _lin(412.0, 472.0, yf)
            out.append(_prune([
                ('chest_upper', 1.0 - u1),
                ('cravat_root', u1 - u2),
                ('cravat_tip', u2),
            ]))
        return out

    if part == 'coat_drips':
        # 4 independent trailing 2-bone ribbon chains (`L`, `CL`, `CR`, `R`).
        # Top edge (y <= 644) locks 100% to `torso` for zero skirt seam!
        # Upper joined skirt (y < 785) uses extra-wide horizontal ramps so phase-offset travelling waves
        # NEVER pinch or invert triangles; lower separated tendrils (y >= 785) isolate each paint strand!
        for x, y in world_pts:
            xf, yf = float(x), float(y)
            v1 = _lin(644.0, 718.0, yf)
            v2 = _lin(718.0, 810.0, yf)
            w_to = 1.0 - v1
            w_m = v1 - v2
            w_t = v2

            # Smooth continuous 36-38px horizontal ramps aligned cleanly with the empty gaps between tendrils:
            # L (<=550), CL (550..628), CR (628..674, left drip border >=628 is 100% pure CR!), R (>=712)
            s_cl = _lin(550.0, 586.0, xf)
            s_cr = _lin(592.0, 628.0, xf)
            s_r  = _lin(674.0, 712.0, xf)
            h_l  = 1.0 - s_cl
            h_cl = s_cl - s_cr
            h_cr = s_cr - s_r
            h_r  = s_r

            wl: list[tuple[str, float]] = [('torso', w_to)]
            for h_w, b1, b2 in (
                (h_l,  'coat_L1',  'coat_L2'),
                (h_cl, 'coat_CL1', 'coat_CL2'),
                (h_cr, 'coat_CR1', 'coat_CR2'),
                (h_r,  'coat_R1',  'coat_R2'),
            ):
                if h_w > 1e-4:
                    wl.append((b1, h_w * w_m))
                    wl.append((b2, h_w * w_t))
            out.append(_prune(wl))
        return out

    if part == 'head_emerged':
        # Smooth subtle jaw/chin weight strictly on lower front jaw below mouth crease (y=322..356, x<478)
        for x, y in world_pts:
            xf, yf = float(x), float(y)
            uy = _lin(320.0, 340.0, yf)
            ux = 1.0 - _lin(450.0, 478.0, xf)
            ub = 1.0 - _lin(352.0, 372.0, yf)
            w_jaw = 0.85 * uy * ux * ub
            out.append(_prune([('head_emerged', 1.0 - w_jaw), ('jaw', w_jaw)]))
        return out

    if part == 'arm_knife':
        # 3-segment whip arm: shoulder (442,412) -> elbow (398,518) -> wrist (290,594) -> rigid gaunt hand!
        for x, y in world_pts:
            xf, yf = float(x), float(y)
            s_el = (xf - 442.0) * (-0.383) + (yf - 412.0) * 0.923
            s_wr = (xf - 398.0) * (-0.818) + (yf - 518.0) * 0.575
            u_el = _lin(58.0, 128.0, s_el)
            u_wr = _lin(62.0, 126.0, s_wr)
            w_sh = 1.0 - u_el
            w_el = u_el * (1.0 - u_wr)
            w_wr = u_el * u_wr
            out.append(_prune([
                ('arm_knife_sh', w_sh),
                ('arm_knife_el', w_el),
                ('arm_knife_wr', w_wr),
            ]))
        return out

    if part == 'arm_grip':
        # 3-segment IK bracing arm: shoulder (636,358) -> elbow (756,376) -> wrist/cuff (796,492) -> rigid claw!
        for x, y in world_pts:
            xf, yf = float(x), float(y)
            u_el = _lin(684.0, 760.0, xf)
            u_hd = _lin(408.0, 476.0, yf)
            w_sh = 1.0 - u_el
            w_el = u_el * (1.0 - u_hd)
            w_hd = u_el * u_hd
            out.append(_prune([
                ('arm_grip_sh', w_sh),
                ('arm_grip_el', w_el),
                ('arm_grip_hand', w_hd),
            ]))
        return out

    bone = SKIN[part][0][0]
    return [[(bone, 1.0)] for _ in range(len(world_pts))]
