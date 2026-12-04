"""21-Bone Multi-Tier Floating Stone + 4 Orbital Arm/Shard + 3-Bone Solar Lance Spine 4.2 Rig for ThingsSunTotem V2.

Architecture:
- `root` sits at floor baseline (512, 1060) so the hovering 4-tier monolith clears y = 0 cleanly by 65 source px
  (~22 px at 0.335 scene scale) while `ground_shadow` stays planted at y = 0 directly beneath it!
- `hover_core` drives shared ancient levitation mass, elevation surges, and broad arena recoil.
- `solar_halo` (additive behind all 4 tiers, alpha=0 at rest) blooms into a golden dawn energy column visible
  through the separated air gaps and the open circular eyelet of `sun_crown` during `cast` & `power_up`!
- 4 Independently Articulated Floating Stone Tiers under `hover_core`:
  - `keystone`     : tapered pyramid floating bottom stone
  - `pillar_block` : moss-flecked chamfered sandstone block
  - `solar_mask`   : hollow-eyed ancient stone idol face + `eye_ember_glow` (GLOW_OF additive molten eyes)
  - `sun_crown`    : top fluted semicircular sun-crown with open eyelet
  Every tier can bob out-of-phase, separate vertically along the solar column, whip with staggered base-to-crown
  inertia, AND physically detach & bounce independently onto floor y = 0 during `die`!
- Dedicated Orbital Arm + Piece Hierarchy (`shard_orbit -> arm_* -> shard_*`) for all 4 floating stone shards
  (`shard_tl`, `shard_tr`, `shard_ml`, `shard_mr`), drawn AFTER `sun_crown` so they orbit smoothly in open air,
  burst radially during Dawn `cast`/`power_up`, sweep across the front into an interlocking shield ring during
  `defend`, and clatter onto y = 0 during `die`!
- `lance_origin` (mounted on `solar_mask`, also exposed as `SolarCoreSocket` in `sun_totem.tscn`)
  -> `lance_0 -> lance_1 -> lance_2`: 3-bone weighted V2 painterly Solar Flare Lance (hidden at rest, alpha=0!).
"""
import math
import numpy as np

NAME = 'sun_totem'
ORIGIN = (512, 1060)
VIEW = dict(scale=0.33, W=640, H=420, ox=420, oy=372)

ORDER = [
    'ground_shadow',
    'solar_halo_glow',
    'keystone',
    'pillar_block',
    'solar_mask',
    'sun_crown',
    'shard_tl',
    'shard_tr',
    'shard_ml',
    'shard_mr',
    'fx_lance',
]

GLOW_OF = {
    'eye_ember_glow': 'solar_mask',
}
GLOW_ALPHA = 0.96
GLOW_SCALE = 0.85

ADDITIVE_SLOTS = (
    'solar_halo_glow',
    'eye_ember_glow',
)

HIDDEN_AT_REST = (
    'fx_lance',
    'solar_halo_glow',
)

CHAINS = {}

SPACING = {
    'ground_shadow': 40,
    'solar_halo_glow': 68,
    'keystone': 26,
    'pillar_block': 30,
    'solar_mask': 28,
    'sun_crown': 30,
    'shard_tl': 24,
    'shard_tr': 24,
    'shard_ml': 24,
    'shard_mr': 24,
    'fx_lance': 30,
}

# 21 Bones (source pixel coordinates -> Spine Y-up space via ORIGIN=(512, 1060))
BONES = [
    ('root', None, ORIGIN),
    ('ground_shadow', 'root', (511, 1060)),
    ('hover_core', 'root', (511, 560)),
    ('solar_halo', 'hover_core', (511, 470)),

    # 4 independently articulated floating stone tiers
    ('keystone', 'hover_core', (520, 912)),
    ('pillar_block', 'hover_core', (510, 728)),
    ('solar_mask', 'hover_core', (511, 456)),
    ('sun_crown', 'hover_core', (511, 204)),

    # Dedicated orbital arm + piece bones for all 4 orbiting sun-ray shards
    ('shard_orbit', 'hover_core', (511, 330)),
    ('arm_tl', 'shard_orbit', (511, 330)),
    ('shard_tl', 'arm_tl', (192, 146)),
    ('arm_tr', 'shard_orbit', (511, 330)),
    ('shard_tr', 'arm_tr', (871, 159)),
    ('arm_ml', 'shard_orbit', (511, 330)),
    ('shard_ml', 'arm_ml', (176, 456)),
    ('arm_mr', 'shard_orbit', (511, 330)),
    ('shard_mr', 'arm_mr', (876, 458)),

    # 3-bone weighted V2 painterly Solar Flare Lance (hidden at rest, launches leftward at hit=0.54s!)
    ('lance_origin', 'solar_mask', (440, 421)),
    ('lance_0', 'lance_origin', (440, 421)),
    ('lance_1', 'lance_0', (200, 421)),
    ('lance_2', 'lance_1', (-40, 421)),
]

SKIN = {
    'ground_shadow': [('ground_shadow', (340, 1060), (682, 1060))],
    'solar_halo_glow': [('solar_halo', (511, 860), (511, 80))],
    'keystone': [('keystone', (520, 990), (520, 855))],
    'pillar_block': [('pillar_block', (510, 840), (510, 618))],
    'solar_mask': [('solar_mask', (511, 605), (511, 325))],
    'sun_crown': [('sun_crown', (511, 310), (511, 66))],
    'shard_tl': [('shard_tl', (192, 215), (192, 70))],
    'shard_tr': [('shard_tr', (871, 240), (871, 60))],
    'shard_ml': [('shard_ml', (176, 530), (176, 395))],
    'shard_mr': [('shard_mr', (876, 540), (876, 400))],
    'fx_lance': [
        ('lance_0', (440, 421), (200, 421)),
        ('lance_1', (200, 421), (-40, 421)),
        ('lance_2', (-40, 421), (-280, 421)),
    ],
}


def _blend_1d(values, centers, sigmas, names):
    v = np.asarray(values, float)[:, None]
    c = np.asarray(centers, float)[None, :]
    s = np.asarray(sigmas, float)[None, :]
    scaled = ((v - c) / s) ** 2
    scaled -= scaled.min(axis=1, keepdims=True)
    w = np.exp(-scaled)
    w /= np.maximum(w.sum(axis=1, keepdims=True), 1e-300)
    out = []
    for row in w:
        acc = {}
        for i, val in enumerate(row):
            if val > 0.006:
                acc[names[i]] = acc.get(names[i], 0.0) + float(val)
        tot = sum(acc.values())
        out.append([(k, val / tot) for k, val in acc.items()])
    return out


def weights(name, points):
    pts = np.asarray(points, float)
    rigid_map = {
        'ground_shadow': 'ground_shadow',
        'solar_halo_glow': 'solar_halo',
        'keystone': 'keystone',
        'pillar_block': 'pillar_block',
        'solar_mask': 'solar_mask',
        'sun_crown': 'sun_crown',
        'shard_tl': 'shard_tl',
        'shard_tr': 'shard_tr',
        'shard_ml': 'shard_ml',
        'shard_mr': 'shard_mr',
    }
    if name in rigid_map:
        b = rigid_map[name]
        return [[(b, 1.0)] for _ in range(len(pts))]

    # Smooth horizontal streaking taper & wave across the 3-bone V2 solar lance (zero pinch!)
    if name == 'fx_lance':
        return _blend_1d(
            pts[:, 0],
            centers=[320.0, 80.0, -160.0],
            sigmas=[205.0, 215.0, 205.0],
            names=['lance_0', 'lance_1', 'lance_2'],
        )

    raise KeyError(f'Unknown part {name}')


def _wrap(deg: float) -> float:
    return (deg + 180.0) % 360.0 - 180.0


def post(P, W, f, sk):
    """Post-pose grounding & detached world-space shard landing solver:
    1. Automatically scales & shifts `ground_shadow` inversely with monolith hover height (unless overridden).
    2. Converts optional `world_shards` targets (wx, wy, wr, blend) into each shard's `arm_*` local frame so
       all 4 orbiting shards can physically detach, fall under gravity, and land cleanly on floor y = 0 in
       `die`, `summon`, and `revive`!
    """
    extra = f.extra

    # 1. Dynamic hover-inverse ground shadow driven by weighted lower monolith height (keystone + pillar_block)
    if not extra.get('custom_shadow', False):
        k_w = W['keystone'][:2, 2]
        p_w = W['pillar_block'][:2, 2]
        k_rest = np.array(sk.setup['keystone'], float)
        p_rest = np.array(sk.setup['pillar_block'], float)
        dx_m = 0.45 * float(k_w[0] - k_rest[0]) + 0.55 * float(p_w[0] - p_rest[0])
        dy_m = 0.55 * float(k_w[1] - k_rest[1]) + 0.45 * float(p_w[1] - p_rest[1])
        sh_sx = max(0.60, min(1.50, 1.0 - 0.0028 * dy_m))
        sh_sy = max(0.62, min(1.38, 1.0 - 0.0020 * dy_m))
        cur = P.get('ground_shadow', (0.0, 0.0, 0.0, 1.0, 1.0))
        P['ground_shadow'] = (cur[0], cur[1] + dx_m * 0.65, cur[2], cur[3] * sh_sx, cur[4] * sh_sy)

    # 2. Optional world-space detached shard targets (used in die / summon / revive)
    world_shards = extra.get('world_shards')
    if world_shards:
        W_cur = sk.world(P)
        for sname, (wx, wy, wr, blend) in world_shards.items():
            if blend <= 1e-6:
                continue
            parent_name = sk.parent[sname]
            Mp = W_cur[parent_name]
            Mp_inv = np.linalg.inv(Mp)
            p_ang = math.degrees(math.atan2(float(Mp[1, 0]), float(Mp[0, 0])))
            r0, dx0, dy0, sx0, sy0 = P.get(sname, (0.0, 0.0, 0.0, 1.0, 1.0))
            loc_tgt = (Mp_inv @ np.array([wx, wy, 1.0], float))[:2]
            setup_loc = np.array(sk.local[sname], float)
            tdx = float(loc_tgt[0] - setup_loc[0])
            tdy = float(loc_tgt[1] - setup_loc[1])
            tr = _wrap(wr - p_ang)
            P[sname] = (
                r0 + _wrap(tr - r0) * blend,
                dx0 + (tdx - dx0) * blend,
                dy0 + (tdy - dy0) * blend,
                sx0,
                sy0,
            )
