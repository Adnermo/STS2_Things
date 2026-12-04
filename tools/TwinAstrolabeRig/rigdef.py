"""V3 19-Bone True-3D 180° Planetary & Astrolabe Ring Spine 4.2 Rig Definition for ThingsTwinAstrolabe (双面星盘卫).

Upgrades V2 with TRUE 3D 180° rotation for Dawn/Dusk transitions (`flip_to_moon` & `flip_to_sun`):
  - Polar lat-lon spherical meshes on `sun_planet_sphere`, `moon_planet_sphere`, `sun_fissure_glow`,
    and `moon_fissure_glow` deform along exact 3D great-circle meridians (`x = R cos(lat) cos(theta)`)
    so the Day Side physically rotates 180° into the Moon's Dark Side (and reverses on Dawn Sunrise)
    while staying a solid, round 3D sphere (ZERO cardboard-flat squashing, ZERO triangle inversions!).
  - Periodic 360° hand-painted ring ribbons (`sun_ring_3d_back/front`, `moon_ring_3d_back/front`) deform
    through a genuine 3D 180° gimbal rotation (`pitch: +22° -> +90° wide circular halo -> +158°`)
    combined with a 180° equatorial circumference spin (`phi_spin: 0° -> ±180°`), swapping front/back
    seamlessly via native Spine 4.2 `drawOrder` right at the 80px-clear circular halo midpoint!
  - Curved 3D twilight meridian ribbon (`meridian_glow`) tracks the exact planetary horizon curve.
  - Both orbiting moonlets revolve 180° around the planet (front moonlet scales up to 1.20x; rear
    moonlet tucks BEHIND the planet via `drawOrder` scaling down to 0.76x with eclipse shading!).
"""
from __future__ import annotations

import math
import numpy as np

NAME = 'twin_astrolabe'
ORIGIN = (512, 1060)
VIEW = dict(scale=0.36, W=660, H=440, ox=330, oy=390)

# Exact 3D polar mesh parameters shared by rigkit.py, anims.py, and validate_motion.py!
SPHERE_CENTER = (512.0, 494.0)
SPHERE_R = 342.0
SPHERE_NLON = 16
SPHERE_NLAT = 12
SPHERE_SPIN_AXIS_DEG = 8.0  # Subtle celestial axial tilt (8 deg off vertical)

RING_3D_NSEG = 24
RING_3D_A = 492.0
RING_3D_RIN = 0.848
RING_3D_ROUT = 1.000
RING_3D_ROLL_REST = 40.0
RING_3D_PITCH_REST = 22.0

ORDER = [
    'ground_shadow',
    'sun_halo_glow',
    'moon_halo_glow',
    # Back Astrolabe Ring Arcs (rest 1:1 painted + V3 3D spinning back semicircle)
    'sun_ring_back_ur',
    'sun_ring_back_ll',
    'moon_ring_back_ur',
    'moon_ring_back_ll',
    'sun_ring_3d_back',
    'moon_ring_3d_back',
    # Bottom Pendulum Finial (suspended beneath planet underside)
    'sun_finial',
    'moon_finial',
    # Central Cratered Rocky Planetoid Spheres (16x12 polar spherical deform meshes!)
    'sun_planet_sphere',
    'moon_planet_sphere',
    # Additive Molten Lava & Cyan Frost Fissure Glow (16x12 polar deform meshes, ON sphere UNDER front ring!)
    'sun_fissure_glow',
    'moon_fissure_glow',
    # Curved 3D Planetary Twilight Horizon Ribbon (tracks exact 3D meridian x = R cos(lat) cos(theta)!)
    'meridian_glow',
    # Front Graduated Brass / Silver Astrolabe Ring Arcs (rest 1:1 painted + V3 3D spinning front semicircle)
    'sun_ring_front',
    'moon_ring_front',
    'sun_ring_3d_front',
    'moon_ring_3d_front',
    # Independently Orbiting Moonlets (dynamically depth-sorted behind/in-front of planet during 180° flips!)
    'sun_sat_ul',
    'sun_sat_lr',
    'moon_sat_ul',
    'moon_sat_lr',
    # Foreground Combat & Atmospheric VFX
    'lunar_ring_fx',
    'solar_arc_fx',
    'terminator_sweep',
]

# Atlas texture source mapping when multiple slots share a periodic ribbon texture!
PART_IMAGE_OF = {
    'sun_ring_3d_back': 'sun_ring_ribbon',
    'sun_ring_3d_front': 'sun_ring_ribbon',
    'moon_ring_3d_back': 'moon_ring_ribbon',
    'moon_ring_3d_front': 'moon_ring_ribbon',
}

# Slots built with custom unweighted 3D parametric deform meshes (100% native Spine 4.2 deform!)
SPHERICAL_DEFORM_SLOTS = (
    'sun_planet_sphere',
    'moon_planet_sphere',
    'sun_fissure_glow',
    'moon_fissure_glow',
)

RING_3D_SLOTS = (
    'sun_ring_3d_back',
    'sun_ring_3d_front',
    'moon_ring_3d_back',
    'moon_ring_3d_front',
)

SUN_BODY_SLOTS = (
    'sun_ring_back_ur',
    'sun_ring_back_ll',
    'sun_finial',
    'sun_planet_sphere',
    'sun_ring_front',
    'sun_sat_ul',
    'sun_sat_lr',
)

MOON_BODY_SLOTS = (
    'moon_ring_back_ur',
    'moon_ring_back_ll',
    'moon_finial',
    'moon_planet_sphere',
    'moon_ring_front',
    'moon_sat_ul',
    'moon_sat_lr',
)

SUN_SLOTS = SUN_BODY_SLOTS + ('sun_fissure_glow',)
MOON_SLOTS = MOON_BODY_SLOTS + ('moon_fissure_glow',)

VFX_SLOTS = (
    'sun_halo_glow',
    'moon_halo_glow',
    'sun_fissure_glow',
    'moon_fissure_glow',
    'meridian_glow',
    'lunar_ring_fx',
    'solar_arc_fx',
    'terminator_sweep',
)

GLOW_OF = {}
GLOW_ALPHA = 0.92
GLOW_SCALE = 0.85

ADDITIVE_SLOTS = (
    'sun_halo_glow',
    'moon_halo_glow',
    'sun_fissure_glow',
    'moon_fissure_glow',
    'meridian_glow',
    'lunar_ring_fx',
    'solar_arc_fx',
    'terminator_sweep',
)

HIDDEN_AT_REST = (
    'sun_halo_glow',
    'moon_halo_glow',
    'sun_fissure_glow',
    'moon_fissure_glow',
    'meridian_glow',
    'lunar_ring_fx',
    'solar_arc_fx',
    'terminator_sweep',
    'sun_ring_3d_back',
    'sun_ring_3d_front',
    'moon_ring_3d_back',
    'moon_ring_3d_front',
    'moon_ring_back_ur',
    'moon_ring_back_ll',
    'moon_finial',
    'moon_planet_sphere',
    'moon_ring_front',
    'moon_sat_ul',
    'moon_sat_lr',
)

HALF_RES_ATLAS = (
    'sun_halo_glow',
    'moon_halo_glow',
    'sun_fissure_glow',
    'moon_fissure_glow',
    'lunar_ring_fx',
    'solar_arc_fx',
    'terminator_sweep',
)

CHAINS = {}

SPACING = {
    'ground_shadow': 48,
    'sun_halo_glow': 84,
    'moon_halo_glow': 84,
    'terminator_sweep': 68,
    'solar_arc_fx': 62,
    'lunar_ring_fx': 68,
    'sun_ring_back_ur': 34,
    'sun_ring_back_ll': 34,
    'moon_ring_back_ur': 34,
    'moon_ring_back_ll': 34,
    'sun_ring_front': 40,
    'moon_ring_front': 40,
    'sun_sat_ul': 28,
    'sun_sat_lr': 28,
    'moon_sat_ul': 28,
    'moon_sat_lr': 28,
    'sun_finial': 26,
    'moon_finial': 26,
}

BONES = [
    ('root', None, ORIGIN),
    ('ground_shadow', 'root', (512, 1060)),
    ('hover_core', 'root', (512, 494)),
    ('fx_sun_halo_b', 'hover_core', (512, 494)),
    ('fx_moon_halo_b', 'hover_core', (512, 494)),
    # Independent Gyroscopic Astrolabe Ring (back & front ALWAYS move rigidly together!)
    ('ring_gyro_b', 'hover_core', (512, 494)),
    ('ring_back_b', 'ring_gyro_b', (512, 494)),
    ('ring_front_b', 'ring_gyro_b', (512, 494)),
    # Independent Rocky Planetoid Sphere + Additive Fissure Glow + Meridian Twilight Ribbon
    ('planet_sphere_b', 'hover_core', (512, 494)),
    ('fissure_glow_b', 'planet_sphere_b', (512, 494)),
    # Independent Asynchronous Orbital Arms for the 2 Detached Moonlets
    ('orbit_ul_arm', 'hover_core', (512, 494)),
    ('sat_ul_b', 'orbit_ul_arm', (206, 185)),
    ('orbit_lr_arm', 'hover_core', (512, 494)),
    ('sat_lr_b', 'orbit_lr_arm', (822, 790)),
    # Suspended Pendulum Finial Hierarchy
    ('finial_pivot_b', 'hover_core', (515, 845)),
    ('finial_b', 'finial_pivot_b', (515, 862)),
    # Foreground Combat & Dawn/Dusk Terminator VFX
    ('fx_lunar_ring_b', 'hover_core', (512, 494)),
    ('fx_solar_arc_b', 'hover_core', (340, 494)),
    ('fx_terminator_b', 'hover_core', (512, 494)),
]

SKIN = {
    'ground_shadow': [('ground_shadow', (280, 1060), (744, 1060))],
    'sun_halo_glow': [('fx_sun_halo_b', (512, 855), (512, 133))],
    'moon_halo_glow': [('fx_moon_halo_b', (512, 855), (512, 133))],
    'sun_ring_back_ur': [('ring_back_b', (620, 280), (880, 200))],
    'sun_ring_back_ll': [('ring_back_b', (120, 740), (320, 620))],
    'moon_ring_back_ur': [('ring_back_b', (620, 260), (880, 180))],
    'moon_ring_back_ll': [('ring_back_b', (120, 740), (320, 620))],
    'sun_ring_3d_back': [('ring_back_b', (200, 760), (824, 228))],
    'moon_ring_3d_back': [('ring_back_b', (200, 760), (824, 228))],
    'sun_planet_sphere': [('planet_sphere_b', (512, 825), (512, 163))],
    'moon_planet_sphere': [('planet_sphere_b', (512, 825), (512, 163))],
    'sun_fissure_glow': [('fissure_glow_b', (512, 815), (512, 173))],
    'moon_fissure_glow': [('fissure_glow_b', (512, 815), (512, 173))],
    'meridian_glow': [('planet_sphere_b', (512, 825), (512, 163))],
    'sun_ring_front': [('ring_front_b', (180, 790), (844, 198))],
    'moon_ring_front': [('ring_front_b', (180, 790), (844, 198))],
    'sun_ring_3d_front': [('ring_front_b', (180, 790), (844, 198))],
    'moon_ring_3d_front': [('ring_front_b', (180, 790), (844, 198))],
    'sun_sat_ul': [('sat_ul_b', (206, 240), (206, 130))],
    'moon_sat_ul': [('sat_ul_b', (206, 240), (206, 130))],
    'sun_sat_lr': [('sat_lr_b', (822, 845), (822, 735))],
    'moon_sat_lr': [('sat_lr_b', (822, 845), (822, 735))],
    'sun_finial': [('finial_b', (515, 862), (515, 980))],
    'moon_finial': [('finial_b', (515, 862), (515, 988))],
    'lunar_ring_fx': [('fx_lunar_ring_b', (512, 860), (512, 128))],
    'solar_arc_fx': [('fx_solar_arc_b', (260, 760), (420, 228))],
    'terminator_sweep': [('fx_terminator_b', (230, 250), (794, 738))],
}


def weights(name, points):
    pts = np.asarray(points, float)
    bone = SKIN[name][0][0]
    return [[(bone, 1.0)] for _ in range(len(pts))]


def _wrap(deg: float) -> float:
    return (deg + 180.0) % 360.0 - 180.0


def post(P, W, f, sk):
    """Dynamic height-reactive ground shadow + world-space ballistic floor solver (for die_sun / die_moon)."""
    extra = f.extra

    if not extra.get('custom_shadow', False):
        hc_w = W['hover_core'][:2, 2]
        hc_rest = np.array(sk.setup['hover_core'], float)
        dx_m = float(hc_w[0] - hc_rest[0])
        dy_m = float(hc_w[1] - hc_rest[1])
        sh_sx = max(0.60, min(1.42, 1.0 - 0.0015 * dy_m))
        sh_sy = max(0.62, min(1.34, 1.0 - 0.0011 * dy_m))
        cur = P.get('ground_shadow', (0.0, 0.0, 0.0, 1.0, 1.0))
        P['ground_shadow'] = (cur[0], cur[1] + dx_m * 0.88, cur[2], cur[3] * sh_sx, cur[4] * sh_sy)

    world_targets = extra.get('world_targets')
    if world_targets:
        W_cur = sk.world(P)
        for bname, (wx, wy, wr, blend) in world_targets.items():
            if blend <= 1e-6:
                continue
            parent_name = sk.parent[bname]
            Mp = W_cur[parent_name]
            Mp_inv = np.linalg.inv(Mp)
            p_ang = math.degrees(math.atan2(float(Mp[1, 0]), float(Mp[0, 0])))
            r0, dx0, dy0, sx0, sy0 = P.get(bname, (0.0, 0.0, 0.0, 1.0, 1.0))
            loc_tgt = (Mp_inv @ np.array([wx, wy, 1.0], float))[:2]
            setup_loc = np.array(sk.local[bname], float)
            tdx = float(loc_tgt[0] - setup_loc[0])
            tdy = float(loc_tgt[1] - setup_loc[1])
            tr = _wrap(wr - p_ang)
            P[bname] = (
                r0 + _wrap(tr - r0) * blend,
                dx0 + (tdx - dx0) * blend,
                dy0 + (tdy - dy0) * blend,
                sx0,
                sy0,
            )
