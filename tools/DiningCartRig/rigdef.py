"""Articulated 30-Bone Spine 4.2 Skeleton + 3/4 Elliptical Wheel Rig + 240Hz Cloth Physics for ThingsDiningCart (特快餐车)."""
from __future__ import annotations

import numpy as np

NAME = 'dining_cart'
# Exact horizontal midpoint of the 4 wheels/cart (x=516) and vertical midpoint of front wheel baseline ((981+941)/2 = 961)
ORIGIN = (516, 961)
VIEW = dict(scale=0.35, W=760, H=520, ox=380, oy=440)

# Exact measured 3/4 elliptical wheel geometry: (hub_x, hub_y, rx, ry)
# Note: in S @ R(theta) @ S_inv elliptical projection, k = rx/ry keeps outer wheel 100% locked on its 3/4 ellipse
# while rotating by rot_deg = -math.degrees(dx / rx) gives literal 0.0000px zero-skate contact on the carpet!
WHEEL_GEOM = {
    'wheel_bl': (160.0, 814.0, 80.0, 100.0),
    'wheel_br': (614.0, 782.0, 75.0, 94.0),
    'wheel_fl': (428.0, 875.0, 86.0, 102.0),
    'wheel_fr': (880.0, 840.0, 83.0, 98.0),
}

# Back-to-front slot draw order
ORDER = [
    'ground_shadow',
    'wheel_bl_tire',
    'wheel_bl',
    'wheel_br_tire',
    'wheel_br',
    'axles',
    'chassis',
    'wheel_fl_tire',
    'wheel_fl',
    'wheel_fr_tire',
    'wheel_fr',
    'cloth_drape',
    'soup_pot',
    'carafe',
    'carafe_rail_front',
    'chafing_base',
    'steam_puff',
    'cloche_front',
    'shatter_sparks',
]

GLOW_OF = {
    'dial_glow': 'chassis',
}
GLOW_ALPHA = 0.95
GLOW_SCALE = 1.0

ADDITIVE_SLOTS = (
    'dial_glow',
    'steam_puff',
    'shatter_sparks',
)

HIDDEN_AT_REST = (
    'steam_puff',
    'shatter_sparks',
)

SPACING = {
    'ground_shadow': 56,
    'wheel_bl_tire': 26,
    'wheel_bl': 24,
    'wheel_br_tire': 26,
    'wheel_br': 24,
    'axles': 32,
    'chassis': 34,
    'wheel_fl_tire': 26,
    'wheel_fl': 24,
    'wheel_fr_tire': 26,
    'wheel_fr': 24,
    'cloth_drape': 12,
    'soup_pot': 22,
    'carafe': 20,
    'carafe_rail_front': 24,
    'chafing_base': 24,
    'steam_puff': 28,
    'cloche_front': 24,
    'shatter_sparks': 32,
    'dial_glow': 20,
}

# 240Hz second-order gravity-pendulum cloth chain for the front-left draped linen runner!
CHAINS = {
    'linen_cloth': dict(
        bones=['cloth_1', 'cloth_2'],
        mode='pendulum',
        freq=2.5,
        zeta=0.22,
        gravity_mix=0.52,
        clamp=32.0,
        gain=0.026,
        rgain=0.018,
        taper=0.10,
    ),
}

# 30 Articulated Bones in 1024x1024 canvas coordinates (exact measured pixels on dining_cart_rgba.png)
BONES = [
    ('root',             None,              ORIGIN),
    ('ground_shadow',    'root',            (516, 938)),
    ('cart_base',        'root',            (516, 860)),
    ('axles',            'cart_base',       (516, 825)),

    # 4 True 3/4 Elliptical Spoked Wheels: hub (tire + die splay) -> squish (sx=k) -> spin (r=theta) -> face (sx=1/k)
    ('wheel_bl_hub',     'cart_base',       (160, 814)),
    ('wheel_bl_squish',  'wheel_bl_hub',    (160, 814)),
    ('wheel_bl',         'wheel_bl_squish', (160, 814)),
    ('wheel_bl_face',    'wheel_bl',        (160, 814)),

    ('wheel_br_hub',     'cart_base',       (614, 782)),
    ('wheel_br_squish',  'wheel_br_hub',    (614, 782)),
    ('wheel_br',         'wheel_br_squish', (614, 782)),
    ('wheel_br_face',    'wheel_br',        (614, 782)),

    ('wheel_fl_hub',     'cart_base',       (428, 875)),
    ('wheel_fl_squish',  'wheel_fl_hub',    (428, 875)),
    ('wheel_fl',         'wheel_fl_squish', (428, 875)),
    ('wheel_fl_face',    'wheel_fl',        (428, 875)),

    ('wheel_fr_hub',     'cart_base',       (880, 840)),
    ('wheel_fr_squish',  'wheel_fr_hub',    (880, 840)),
    ('wheel_fr',         'wheel_fr_squish', (880, 840)),
    ('wheel_fr_face',    'wheel_fr',        (880, 840)),

    # Suspension-sprung burgundy iron cart frame + front cloth chain + tabletop serviceware + painted VFX!
    ('chassis',          'cart_base',       (516, 740)),
    ('cloth_0',          'chassis',         (212, 314)),
    ('cloth_1',          'cloth_0',         (212, 386)),
    ('cloth_2',          'cloth_1',         (212, 446)),
    ('soup_pot',         'chassis',         (586, 286)),
    ('carafe',           'chassis',         (725, 298)),
    ('chafing_base',     'chassis',         (368, 294)),
    ('steam_puff',       'chafing_base',    (372, 236)),
    ('cloche_front',     'chafing_base',    (494, 240)),
    ('shatter_sparks',   'chassis',         (480, 560)),
]

SKIN = {
    'ground_shadow':     [('ground_shadow', 1.0)],
    'wheel_bl_tire':     [('wheel_bl_hub', 1.0)],
    'wheel_bl':          [('wheel_bl_face', 1.0)],
    'wheel_br_tire':     [('wheel_br_hub', 1.0)],
    'wheel_br':          [('wheel_br_face', 1.0)],
    'axles':             [('axles', 1.0)],
    'chassis':           [('chassis', 1.0)],
    'wheel_fl_tire':     [('wheel_fl_hub', 1.0)],
    'wheel_fl':          [('wheel_fl_face', 1.0)],
    'wheel_fr_tire':     [('wheel_fr_hub', 1.0)],
    'wheel_fr':          [('wheel_fr_face', 1.0)],
    'cloth_drape':       [('cloth_0', 1.0)],
    'soup_pot':          [('soup_pot', 1.0)],
    'carafe':            [('carafe', 1.0)],
    'carafe_rail_front': [('chassis', 1.0)],
    'chafing_base':      [('chafing_base', 1.0)],
    'steam_puff':        [('steam_puff', 1.0)],
    'cloche_front':      [('cloche_front', 1.0)],
    'shatter_sparks':    [('shatter_sparks', 1.0)],
}


def _linramp(a: float, b: float, x: float) -> float:
    return max(0.0, min(1.0, (x - a) / max(b - a, 1e-6)))


def _smoothstep(a: float, b: float, x: float) -> float:
    t = _linramp(a, b, x)
    return t * t * (3.0 - 2.0 * t)


def _blend_pair(b0: str, b1: str, w1: float):
    if w1 <= 1e-4:
        return [(b0, 1.0)]
    if w1 >= 1.0 - 1e-4:
        return [(b1, 1.0)]
    return [(b0, 1.0 - w1), (b1, w1)]


def weights(part: str, world_pts: np.ndarray):
    if part == 'cloth_drape':
        # Tabletop top edge (y <= 338) locked 100% rigid on `cloth_0` (never detaches from wood table lip!),
        # smoothstep transitions into 240Hz pendulum links `cloth_1` (y=386) and `cloth_2` (y=446)!
        out = []
        for _, y in world_pts:
            yf = float(y)
            if yf <= 338.0:
                out.append([('cloth_0', 1.0)])
            elif yf < 402.0:
                out.append(_blend_pair('cloth_0', 'cloth_1', _smoothstep(338.0, 402.0, yf)))
            elif yf <= 428.0:
                out.append([('cloth_1', 1.0)])
            elif yf < 470.0:
                out.append(_blend_pair('cloth_1', 'cloth_2', _smoothstep(428.0, 470.0, yf)))
            else:
                out.append([('cloth_2', 1.0)])
        return out
    fixed = SKIN[part]
    return [list(fixed) for _ in range(len(world_pts))]
