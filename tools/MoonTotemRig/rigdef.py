"""15-Bone Multi-Tier Floating Monolith + Orbiting Moon Orb + Twin Crescent Wings Rig for ThingsMoonTotem V2 (月之图腾).

Architecture:
- `root` sits cleanly at floor baseline (512, 1056) so bottom frost spikes hover ~59 source px (~20px at 0.345 scale)
  over a responsive `ground_shadow` bone anchored at y = 0.
- `hover_core` drives master levitation sway, lunge, recoil, and Nightfall rise.
- Three independently levitating, counter-swaying stone tiers:
    * `keystone_ice` (tapered bottom slate wedge + 3 pale-frost tips — drops FIRST on `die`)
    * `pillar_mid`   (tall cracked slate stone monolith block — tips & slams onto floor on `die`)
    * `horned_mask`  (crescent horns + ancient lunar stone mask + 1:1 additive `eye_lunar_glow` — tumbles left on `die`)
- `moon_orb` (child of `horned_mask`) + `moon_orb_glow` (additive circular lunar corona drawn BEHIND `moon_orb`,
  independently scalable so the halo blazes during Nightfall without bloating the cratered moon sphere!).
- `wing_left` & `wing_right` (twin weathered moonstone crescent scythe-wings drawn IN FRONT of monolith for crisp
  reaping cleave in `attack` and symmetrical non-crossing `()` front shield arc in `defend`).
- `shards_left` & `shards_right` (detached pale-cyan angular ice-stone chips orbiting out-of-phase).
- `lunar_wave_bone` (hidden at rest; launches leftward lineless painterly frost crescent slash peaking @ 0.54s in `attack`).
- `ice_burst_l` & `ice_burst_r` (hidden at rest; burst matte pale-ice flat-faceted crystal fans in `cast`, `power_up`, `die`).
"""
import numpy as np

NAME = 'moon_totem'
ORIGIN = (512, 1056)
VIEW = dict(scale=0.345, W=680, H=460, ox=450, oy=414)

ORDER = [
    'ground_shadow',
    'ice_shards_l',
    'ice_shards_r',
    'moon_orb_glow',
    'keystone_ice',
    'pillar_mid',
    'horned_mask',
    'moon_orb',
    'shards_left',
    'shards_right',
    'wing_left',
    'wing_right',
    'lunar_wave',
]

# `eye_lunar_glow` uses GLOW_OF so it shares horned_mask's exact mesh & draws right in front of horned_mask!
# `moon_orb_glow` is placed in ORDER BEHIND `horned_mask` and `moon_orb` so it casts a crisp backlit
# lunar eclipse corona through the open crescent horns without ever washing out the carved stone horns!
GLOW_OF = {
    'eye_lunar_glow': 'horned_mask',
}
NOSCALE = (
    'eye_lunar_glow',
)
ADDITIVE_SLOTS = (
    'eye_lunar_glow',
    'moon_orb_glow',
)
GLOW_ALPHA = 0.86
GLOW_SCALE = 1.0

HIDDEN_AT_REST = (
    'lunar_wave',
    'ice_shards_l',
    'ice_shards_r',
)

CHAINS = {}

SPACING = {
    'ground_shadow': 36,
    'ice_shards_l': 28,
    'ice_shards_r': 28,
    'keystone_ice': 28,
    'pillar_mid': 32,
    'horned_mask': 32,
    'moon_orb_glow': 44,
    'moon_orb': 22,
    'shards_left': 18,
    'shards_right': 18,
    'wing_left': 24,
    'wing_right': 24,
    'lunar_wave': 28,
}

# 15 Bones (flipped left-facing hero source pixel coordinates -> Spine Y-up via ORIGIN=(512, 1056))
BONES = [
    ('root', None, ORIGIN),
    ('ground_shadow', 'root', ORIGIN),
    ('hover_core', 'root', (511, 605)),
    ('keystone_ice', 'hover_core', (508, 875)),
    ('pillar_mid', 'hover_core', (511, 605)),
    ('horned_mask', 'hover_core', (506, 315)),
    ('moon_orb', 'horned_mask', (501, 146)),
    ('moon_orb_glow', 'moon_orb', (501, 146)),
    ('wing_left', 'hover_core', (294, 522)),
    ('wing_right', 'hover_core', (730, 537)),
    ('shards_left', 'hover_core', (182, 514)),
    ('shards_right', 'hover_core', (841, 562)),
    ('lunar_wave_bone', 'hover_core', (355, 515)),
    ('ice_burst_l', 'hover_core', (356, 365)),
    ('ice_burst_r', 'hover_core', (668, 365)),
]

SKIN = {
    'ground_shadow': [('ground_shadow', (390, 1056), (634, 1056))],
    'ice_shards_l':  [('ice_burst_l', (356, 365), (256, 285))],
    'ice_shards_r':  [('ice_burst_r', (668, 365), (768, 285))],
    'keystone_ice':  [('keystone_ice', (508, 990), (508, 790))],
    'pillar_mid':    [('pillar_mid', (511, 775), (511, 435))],
    'horned_mask':   [('horned_mask', (506, 415), (506, 55))],
    'moon_orb_glow': [('moon_orb_glow', (501, 270), (501, 22))],
    'moon_orb':      [('moon_orb', (501, 210), (501, 82))],
    'shards_left':   [('shards_left', (182, 564), (182, 468))],
    'shards_right':  [('shards_right', (841, 608), (841, 524))],
    'wing_left':     [('wing_left', (294, 660), (294, 384))],
    'wing_right':    [('wing_right', (730, 682), (730, 392))],
    'lunar_wave':    [('lunar_wave_bone', (440, 515), (160, 515))],
}


def weights(name, points):
    """Rigid single-bone binding per cleanly separated stone/frost component (0 warp, 0 inversions!)."""
    pts = np.asarray(points, float)
    bone = SKIN[name][0][0]
    return [[(bone, 1.0)] for _ in range(len(pts))]


def post(P, W, f, sk):
    """Automatically track `ground_shadow` under the levitating monolith X and scale inversely with hover altitude.

    When `die_shadow_widen` is provided in `f.extra` (0..1), seamlessly widens from the live hover shadow
    into the collapsed rubble shadow so `die(0)` matches `idle_loop(0)` to 0.00px.
    """
    if f.extra.get('custom_shadow', False):
        return
    hc = W['hover_core'][:2, 2]
    hc_rest = np.array(sk.setup['hover_core'], float)
    dx = float(hc[0] - hc_rest[0])
    dy = float(hc[1] - hc_rest[1])
    # Also incorporate keystone_ice relative height subtly since it is closest to the floor
    ks = W['keystone_ice'][:2, 2]
    ks_rest = np.array(sk.setup['keystone_ice'], float)
    dy_eff = 0.55 * dy + 0.45 * float(ks[1] - ks_rest[1])

    sh_x = dx * 0.78
    sh_sx = max(0.62, min(1.36, 1.0 - dy_eff * 0.0022))
    sh_sy = max(0.68, min(1.26, 1.0 - dy_eff * 0.0017))

    widen = float(f.extra.get('die_shadow_widen', 0.0))
    if widen > 0.0:
        sh_x = sh_x * (1.0 - widen) + (-18.0) * widen
        sh_sx = sh_sx + (1.72 - sh_sx) * widen
        sh_sy = sh_sy + (1.30 - sh_sy) * widen

    P['ground_shadow'] = (0.0, sh_x, 0.0, sh_sx, sh_sy)
