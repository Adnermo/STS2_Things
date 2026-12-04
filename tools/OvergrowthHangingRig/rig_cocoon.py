"""Remade Multi-Part Biomechanical Rig, Hand-Painted State Swaps & Heavy Pendulum Choreography
for `hanging_cocoon` (倒悬茧).

Defines and exports ``build_hanging_cocoon_spec(origin=None) -> rigkit.RigSpec``.

Key architectural & art-direction pillars:
1. Separated Multi-Segment Stem (`root -> stem_tip -> stem_hook -> stem_neck -> shell_core`):
   - `stem_tip` remains rigidly pinned at `(0, 0)` across all hanging clips
     (`idle_loop`, `attack`, `cast`, `power_up`, `hurt`).
   - `stem_hook` pivots at `(475, 95)` and feeds `stem_neck` at `(635, 182)`, whose
     dual-end weighted braided stalk (`stem_hook -> stem_neck -> shell_core`) and deep
     >=64px tucked collar behind the crown dome handle heavy +/-26 deg pendulum swings
     with zero seam gaps and zero protruding corners.
   - 240Hz second-order spring chain (`cocoon_pendulum` on `stem_neck -> shell_core`)
     provides genuine inertial lag with `spring_mix=0` at non-loop clip boundaries
     and `0` throughout `die`.
2. Zero Cheap Rubber Scaling & Zero Procedural Shutter Smudge:
   - `cocoon_silk_front`, `cocoon_harden`, `stem_hook`, `stem_neck`, and `cocoon_dead_husk`
     stay at strict `(1.0, 1.0)` scale in every clip (zero horizontal `sx` shrinking,
     zero grey-blue tinting).
   - Subtle radial pupal heartbeat pulse (`<= +/-4%`) is reserved strictly for interior
     `core_orb`, paired with perimeter-anchored elastic bowing (`deform_fn`) on
     `web_strands_lower`.
3. Pure Stepped Hand-Painted Hardening (`cast` / `power_up`, 1.45s — 硬化):
   - `0.00-0.22s`: Tense upward-right hoist & bracing twitch, eyes pinching & web pulling taut.
   - `0.22-1.16s`: Clean instant stepped `slot_att` swap into 1:1 Mega Crit hand-painted
     `cocoon_harden` on `shell_core` (open body/cavity slots hidden via `attachment=None`,
     zero alpha-blend ghosting), with +/-3.5 deg mechanical cinch shudders (`0.22s` lock-in,
     plus fierce `0.74s` secondary armor-surge in `power_up`) and muffled crimson eye glint
     pulsing via additive `cocoon_harden_slit_glow`.
   - `1.16-1.45s`: Crisp unlock snap back into open idle cavity with weighty pendulum bounce.
4. Heavy Branch-Mounted Pendulum Catapult (`attack`, 1.20s, launch @ 0.38s, hit @ 0.58s):
   - `0.00-0.25s`: Deep heavy haul-back right (`stem_hook +8 -> stem_neck +17 -> shell_core +23`),
     `core_orb` drawing deep inward and blazing bright crimson.
   - `0.25-0.38s`: Explosive slingshot catapult whip forward-left
     (`stem_hook -9 -> stem_neck -20 -> shell_core -26` peak right @ `0.38s`), `core_orb`
     lurching boldly forward-left (`x=-34px`) bowing `web_strands_lower` wide.
   - `0.38-1.20s`: Heavy physical pendulum recoil right (`+14`), counter-swing left (`-6`),
     damped cleanly to exact rest at `1.20s`.
5. `hurt` (0.65s) & `die` (1.45s):
   - `hurt`: Heavy asymmetric pendulum knock right (`+8 -> +17 -> +22` -> `-13` -> `+6` -> `0`),
     staggered eye flinches, `core_orb` rattle & elastic `web_strands_lower` twang.
   - `die`: `0.00-0.16s` crisp stem snap (`stem_hook +15`), `0.16-0.54s` accelerating tumble
     drop to floor, `0.54s` clean instant stepped swap into hand-painted `cocoon_dead_husk`
     on `dead_husk` (child of `root`), low 24-unit bounce over `0.54-0.80s` settling 100%
     dead-flat at exact `TARGET_FLOOR_Y = -1725.93`.
"""
from __future__ import annotations

import json
import math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

from rigkit import RigSpec, Skel
from rigutil import (
    Frame,
    TAU,
    blend_pair,
    bump,
    clamp,
    ease,
    ease_out,
    hold,
    key,
    kick,
    linramp,
    seg,
    set_slot_att,
    set_slot_rgba,
)

HERE = Path(__file__).resolve().parent
PARTS_DIR = HERE / 'parts' / 'hanging_cocoon'

DEFAULT_ORIGIN: tuple[float, float] = (475.0, 95.0)
HANG_H: float = 466.0
SCALE: float = 0.27
TARGET_FLOOR_Y: float = -HANG_H / SCALE  # -1725.9259... Spine Y-up units

# Exact part pivots aligned with `parts/hanging_cocoon/meta.json` & `parts_cocoon.py`
STEM_NECK_PIVOT = (635.0, 182.0)
SHELL_CORE_PIVOT = (590.0, 336.0)
CORE_ORB_POS = (425.5, 934.0)
WEB_CENTER = (396.6, 915.9)
UPPER_EYES_POS = (456.6, 505.6)
LOWER_EYES_L_POS = (318.4, 843.6)
LOWER_EYES_R_POS = (524.8, 978.5)
DEAD_HUSK_POS = (450.0, 1136.0)


def _grid_mesh_points(meta: dict, parts_dir: Path, pk: str, spacing: int) -> np.ndarray:
    """Reproduce `rigkit.build_and_export`'s exact mesh vertex positions for floor calibration."""
    al = np.array(Image.open(parts_dir / f'{pk}.png').convert('RGBA'))[..., 3]
    h, w = al.shape
    ox_m, oy_m = meta[pk]['x'], meta[pk]['y']
    xs = sorted(set([int(v) for v in np.arange(0, w, spacing)] + [w]))
    ys = sorted(set([int(v) for v in np.arange(0, h, spacing)] + [h]))
    occ = cv2.dilate((al > 0).astype(np.uint8), np.ones((3, 3), np.uint8))
    vid: dict[tuple[int, int], int] = {}
    verts: list[tuple[int, int]] = []
    for j in range(len(ys) - 1):
        for i in range(len(xs) - 1):
            if occ[ys[j]:ys[j + 1], xs[i]:xs[i + 1]].any():
                for corner in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)):
                    if corner not in vid:
                        vid[corner] = len(verts)
                        verts.append((xs[corner[0]], ys[corner[1]]))
    return np.array(verts, dtype=np.float64) + np.array([ox_m, oy_m], dtype=np.float64)


def build_hanging_cocoon_spec(origin: tuple[float, float] | None = None) -> RigSpec:
    """Build the complete `rigkit.RigSpec` for `hanging_cocoon` (倒悬茧)."""
    ORIGIN = DEFAULT_ORIGIN if origin is None else (float(origin[0]), float(origin[1]))

    BONES: list[tuple[str, str | None, tuple[float, float]]] = [
        ('root',         None,         ORIGIN),
        ('stem_tip',     'root',       ORIGIN),
        ('stem_hook',    'stem_tip',   ORIGIN),
        ('stem_neck',    'stem_hook',  STEM_NECK_PIVOT),
        ('shell_core',   'stem_neck',  SHELL_CORE_PIVOT),
        ('core_orb',     'shell_core', CORE_ORB_POS),
        ('web_strands',  'shell_core', WEB_CENTER),
        ('eyes_upper',   'shell_core', UPPER_EYES_POS),
        ('eyes_lower_l', 'shell_core', LOWER_EYES_L_POS),
        ('eyes_lower_r', 'shell_core', LOWER_EYES_R_POS),
        ('dead_husk',    'root',       DEAD_HUSK_POS),
    ]

    ORDER = [
        'cocoon_dead_husk',
        'stem_hook',
        'stem_neck',
        'cocoon_interior',
        'inner_eyes_upper',
        'lower_core_orb',
        'lower_side_eyes_l',
        'lower_side_eyes_r',
        'web_strands_lower',
        'cocoon_silk_front',
        'cocoon_harden',
    ]

    GLOW_OF = {
        'inner_eyes_upper_glow':   'inner_eyes_upper',
        'lower_core_orb_glow':     'lower_core_orb',
        'lower_side_eyes_l_glow':  'lower_side_eyes_l',
        'lower_side_eyes_r_glow':  'lower_side_eyes_r',
        'cocoon_harden_slit_glow': 'cocoon_harden',
    }
    ADDITIVE_SLOTS = tuple(GLOW_OF.keys())

    # `rigkit.py` omits `'attachment'` at setup for `hidden_at_rest` slots and emits pure stepped
    # `attachment` timelines automatically whenever `slot_att` differs from setup — zero dummy entries!
    HIDDEN_AT_REST = (
        'cocoon_dead_husk',
        'cocoon_harden',
    )

    OPEN_CAVITY_SLOTS = (
        'cocoon_interior',
        'inner_eyes_upper',
        'lower_core_orb',
        'lower_side_eyes_l',
        'lower_side_eyes_r',
        'web_strands_lower',
        'cocoon_silk_front',
    )

    HANGING_SLOTS = (
        'stem_hook',
        'stem_neck',
        *OPEN_CAVITY_SLOTS,
    )

    SLOT_BONE = {
        'cocoon_dead_husk':  'dead_husk',
        'stem_hook':         'stem_hook',
        'stem_neck':         'stem_neck',
        'cocoon_interior':   'shell_core',
        'inner_eyes_upper':  'eyes_upper',
        'lower_core_orb':    'core_orb',
        'lower_side_eyes_l': 'eyes_lower_l',
        'lower_side_eyes_r': 'eyes_lower_r',
        'web_strands_lower': 'web_strands',
        'cocoon_silk_front': 'shell_core',
        'cocoon_harden':     'shell_core',
    }

    SPACING = {
        'cocoon_dead_husk':        24,
        'stem_hook':               22,
        'stem_neck':               18,
        'cocoon_interior':         28,
        'inner_eyes_upper':        20,
        'inner_eyes_upper_glow':   24,
        'lower_core_orb':          18,
        'lower_core_orb_glow':     22,
        'lower_side_eyes_l':       18,
        'lower_side_eyes_l_glow':  22,
        'lower_side_eyes_r':       18,
        'lower_side_eyes_r_glow':  22,
        'web_strands_lower':       16,
        'cocoon_silk_front':       24,
        'cocoon_harden':           24,
        'cocoon_harden_slit_glow': 20,
    }

    # 240Hz second-order spring chain on `stem_neck -> shell_core` for heavy inertial pendulum lag
    CHAINS = {
        'cocoon_pendulum': dict(
            bones=['stem_neck', 'shell_core'],
            mode='pendulum',
            freq=1.65,
            zeta=0.45,
            gravity_mix=0.20,
            clamp=4.5,
            gain=0.0085,
            rgain=0.0055,
            taper=0.16,
        ),
    }

    def weights(part: str, world_pts: np.ndarray) -> list[list[tuple[str, float]]]:
        if part == 'stem_neck':
            # Dual-end organic silk weighting:
            # - Top joint (y = 148..212) smoothly bridges `stem_hook` -> `stem_neck` (zero step!)
            # - Mid braided stalk (y = 212..328) stays 100% rigid on `stem_neck`
            # - Deep >=64px collar behind crown dome (y = 328..444) smoothly bridges `stem_neck` -> `shell_core`
            out_n: list[list[tuple[str, float]]] = []
            for _, y in world_pts:
                yf = float(y)
                if yf < 212.0:
                    out_n.append(blend_pair('stem_hook', 'stem_neck', linramp(148.0, 212.0, yf)))
                elif yf > 328.0:
                    out_n.append(blend_pair('stem_neck', 'shell_core', linramp(328.0, 444.0, yf)))
                else:
                    out_n.append([('stem_neck', 1.0)])
            return out_n

        if part == 'web_strands_lower':
            out: list[list[tuple[str, float]]] = []
            for x, y in world_pts:
                xf, yf = float(x), float(y)
                edge_x = max(1.0 - linramp(256.0, 296.0, xf), linramp(526.0, 566.0, xf))
                edge_y = max(1.0 - linramp(766.0, 806.0, yf), linramp(1022.0, 1066.0, yf))
                rim_w = clamp(max(edge_x, edge_y) * 0.90, 0.0, 1.0)
                out.append(blend_pair('web_strands', 'shell_core', rim_w))
            return out

        b = SLOT_BONE[part]
        return [[(b, 1.0)] for _ in range(len(world_pts))]

    def deform_fn(slot_name: str, wpts: np.ndarray, params: dict) -> np.ndarray:
        """Vectorized local-space deformer for perimeter-anchored elastic `web_strands_lower`."""
        n = len(wpts)
        dxy = np.zeros((n, 2), dtype=np.float64)
        p = params.get(slot_name)
        if not p or slot_name != 'web_strands_lower':
            return dxy

        x = wpts[:, 0]
        y = wpts[:, 1]
        # Anchor perimeter strictly locked at 0 displacement so roots stay glued to silk lip
        rim_x = np.clip((x - 258.0) / 36.0, 0.0, 1.0) * np.clip((570.0 - x) / 34.0, 0.0, 1.0)
        rim_y = np.clip((y - 766.0) / 36.0, 0.0, 1.0) * np.clip((1062.0 - y) / 36.0, 0.0, 1.0)
        rim_keep = rim_x * rim_y

        bow = float(p.get('web_bow', 0.0))
        if abs(bow) > 1e-4:
            ox = x - CORE_ORB_POS[0]
            oy = y - CORE_ORB_POS[1]
            dist = np.sqrt(ox * ox + oy * oy + 28.0 * 28.0)
            prox = np.exp(-0.5 * (dist / 132.0) ** 2)
            dxy[:, 0] += 22.0 * bow * (ox / dist) * prox * rim_keep
            dxy[:, 1] += -18.0 * bow * (oy / dist) * prox * rim_keep

        twang = float(p.get('web_twang', 0.0))
        if abs(twang) > 1e-4:
            vy = np.sin(math.pi * np.clip((y - 765.0) / 300.0, 0.0, 1.0))
            phase_x = np.cos(math.pi * np.clip((x - 260.0) / 300.0, 0.0, 1.0))
            dxy[:, 0] += 24.0 * twang * vy * rim_keep
            dxy[:, 1] += 8.0 * twang * vy * phase_x * rim_keep

        return dxy

    # ==========================================================================
    # EXACT FLOOR CALIBRATION (`TARGET_FLOOR_Y = -1725.93`)
    # ==========================================================================
    meta_loaded = json.loads((PARTS_DIR / 'meta.json').read_text('utf-8'))
    bones_calib = [dict(name=n, parent=p, pos=tuple(pos), sx=1.0, sy=1.0) for n, p, pos in BONES]
    sk_calib = Skel(bones_calib, ORIGIN)

    def _measure_bounds_for(pk: str, bone_name: str, pose_d: dict) -> tuple[float, float]:
        """Return `(mean_x, min_y)` in Spine world coordinates for `pk` under `pose_d`."""
        Wm = sk_calib.world(pose_d)
        wpts = _grid_mesh_points(meta_loaded, PARTS_DIR, pk, SPACING[pk])
        bp = sk_calib.setup[bone_name]
        M = Wm[bone_name]
        xs_w = []
        min_y = 1e9
        for p_pt in wpts:
            sp = sk_calib.S(p_pt)
            lx = sp[0] - bp[0]
            ly = sp[1] - bp[1]
            wx = M[0, 0] * lx + M[0, 1] * ly + M[0, 2]
            wy = M[1, 0] * lx + M[1, 1] * ly + M[1, 2]
            xs_w.append(wx)
            if wy < min_y:
                min_y = wy
        return float(np.mean(xs_w)), float(min_y)

    RAW_HUSK_CX, RAW_HUSK_MIN_Y = _measure_bounds_for('cocoon_dead_husk', 'dead_husk', {})
    DEAD_HUSK_BASE_DY = round(TARGET_FLOOR_Y - RAW_HUSK_MIN_Y, 2)
    DEAD_HUSK_BASE_DX = 0.0

    # Calibrate falling cocoon's center-of-mass X & lowest vertex Y at impact tumble (`t = 0.54s`)
    # so the stepped swap into `cocoon_dead_husk` has ~0px horizontal pop and ~0px vertical pop!
    _IMPACT_TUMBLE_POSE = {
        'stem_tip':   (14.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0),
        'stem_hook':  (21.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0),
        'stem_neck':  (-18.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0),
        'shell_core': (12.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0),
    }
    IMPACT_TUMBLE_CX, IMPACT_TUMBLE_MIN_Y = _measure_bounds_for('cocoon_silk_front', 'shell_core', _IMPACT_TUMBLE_POSE)
    FALL_IMPACT_DX = round(RAW_HUSK_CX - IMPACT_TUMBLE_CX, 2)
    FALL_IMPACT_DY = round(TARGET_FLOOR_Y - IMPACT_TUMBLE_MIN_Y, 2)

    # ==========================================================================
    # SHARED HELPERS
    # ==========================================================================
    def _set_open_hanging_state(f: Frame) -> None:
        """Pure stepped attachment state: open hanging cocoon ON, harden & dead_husk OFF."""
        for sname in HANGING_SLOTS:
            set_slot_att(f, sname, sname)
        for sname in HIDDEN_AT_REST:
            set_slot_att(f, sname, None)
        f.glow['cocoon_harden_slit_glow'] = 0.0

    def _apply_world_pendulum(
        f: Frame,
        hook_w: float,
        neck_w: float,
        shell_w: float,
        *,
        hook_x: float = 0.0,
        hook_y: float = 0.0,
        neck_y: float = 0.0,
    ) -> None:
        """Apply world target angles sequentially down `stem_hook -> stem_neck -> shell_core`."""
        f.P.add('stem_hook', r=hook_w, x=hook_x, y=hook_y)
        f.P.add('stem_neck', r=neck_w - hook_w, y=neck_y)
        f.P.add('shell_core', r=shell_w - neck_w)

    # ==========================================================================
    # 1. IDLE_LOOP (3.40s, loop=True)
    # ==========================================================================
    def anim_idle(t: float) -> Frame:
        f = Frame()
        _set_open_hanging_state(f)
        dur = 3.40
        u = (t / dur) % 1.0
        w = TAU * u

        f.P.add('stem_tip', r=0.0)
        # Weighty living chrysalis sway (simulated world peaks: hook +-2.5 -> neck +-5.5 -> shell +-7.5)
        hook_w = 2.52 * math.sin(w)
        neck_w = 6.00 * math.sin(w - 0.50)
        shell_w = 7.90 * math.sin(w - 1.05)
        _apply_world_pendulum(f, hook_w, neck_w, shell_w)

        # Creepy double-beat pupal heartbeat ("lub-dub") twice per 3.40s loop + slow breath
        thump1 = math.sin(2.0 * w) ** 6
        thump2 = math.sin(2.0 * w - 0.65) ** 6
        hb = clamp(thump1 + 0.62 * thump2, 0.0, 1.0)
        breath = 0.5 - 0.5 * math.cos(w)

        # Subtle radial heartbeat strictly <= +-0.04 on interior `core_orb` ONLY
        f.P.add(
            'core_orb',
            sx=0.032 * hb + 0.007 * breath,
            sy=0.030 * hb + 0.007 * breath,
            y=-2.2 * hb,
        )
        f.extra['deform'] = {
            'web_strands_lower': {'web_bow': 0.36 * hb + 0.08 * breath},
        }

        # Asynchronous darting & blinking eyes inside both cavities
        blink_u = bump(u, 0.68, 0.73, 0.80)
        blink_l = bump(u, 0.24, 0.29, 0.36)
        blink_r = bump(u, 0.46, 0.51, 0.58)
        dart_u = 7.0 * math.sin(w + 0.4) + 2.5 * math.sin(3.0 * w - 0.2)
        dart_l = -2.4 * breath + 3.2 * math.sin(w - 0.8) + 1.5 * math.sin(2.0 * w + 0.9)
        dart_r = +2.4 * breath + 3.2 * math.sin(w + 1.1) - 1.5 * math.sin(2.0 * w - 0.4)
        f.P.add('eyes_upper', x=dart_u, y=2.2 * math.sin(2.0 * w - 0.3), sy=-0.50 * blink_u + 0.02 * hb)
        f.P.add('eyes_lower_l', x=dart_l, y=2.4 * math.sin(2.0 * w + 0.6), sy=-0.46 * blink_l + 0.02 * hb)
        f.P.add('eyes_lower_r', x=dart_r, y=-2.4 * math.sin(2.0 * w - 0.5), sy=-0.46 * blink_r + 0.02 * hb)

        f.glow['inner_eyes_upper_glow']  = (0.28 + 0.24 * hb) * (1.0 - 0.68 * blink_u)
        f.glow['lower_core_orb_glow']    = 0.36 + 0.56 * hb
        f.glow['lower_side_eyes_l_glow'] = (0.25 + 0.25 * hb) * (1.0 - 0.64 * blink_l)
        f.glow['lower_side_eyes_r_glow'] = (0.25 + 0.25 * hb) * (1.0 - 0.64 * blink_r)
        return f

    # ==========================================================================
    # 2. ATTACK (1.20s, loop=False, mortar launch @ 0.38s -> Ironclad hit @ 0.58s)
    # ==========================================================================
    def anim_attack(t: float) -> Frame:
        f = Frame()
        _set_open_hanging_state(f)
        f.extra['spring_mix'] = hold(t, 0.04, 0.16, 0.96, 1.14)
        f.P.add('stem_tip', r=0.0)

        # UNMISTAKABLE HEAVY PENDULUM CATAPULT:
        # 0.00-0.25s: Deep haul-back right (+8 -> +17 -> +23 world lag)
        # 0.25-0.38s: Explosive slingshot catapult whip forward-left (-9 -> -20 -> -26 @ 0.38s!)
        # 0.38-1.20s: Heavy recoil right (+14), counter-swing left (-6), damped smoothly to 0
        hook_w = key(
            t,
            (0.00, 0.0), (0.22, 8.0), (0.26, 7.2), (0.36, -9.0),
            (0.41, -8.2), (0.60, 5.4), (0.83, -2.5), (1.03, 1.0), (1.20, 0.0),
        )
        neck_w = key(
            t,
            (0.00, 0.0), (0.24, 18.0), (0.28, 16.0), (0.375, -20.0),
            (0.42, -18.5), (0.62, 11.2), (0.85, -4.8), (1.05, 1.9), (1.20, 0.0),
        )
        shell_w = key(
            t,
            (0.00, 0.0), (0.25, 24.2), (0.29, 22.5), (0.38, -26.0),
            (0.43, -24.5), (0.64, 14.5), (0.87, -6.2), (1.06, 2.2), (1.20, 0.0),
        )
        _apply_world_pendulum(f, hook_w, neck_w, shell_w)

        wind = bump(t, 0.02, 0.23, 0.31)
        whip = bump(t, 0.27, 0.38, 0.56)
        launch_snap = kick(t, 0.38, freq=9.2, damp=7.4) * (1.0 - ease(seg(t, 0.72, 1.05)))
        imp_shudder = kick(t, 0.58, freq=10.5, damp=8.5) * (1.0 - ease(seg(t, 0.76, 1.05)))

        # Core orb draws deep inward & blazes during haul-back, lurches boldly forward-left (-34px) @ 0.38s
        orb_x = 18.0 * wind - 34.0 * whip + 5.0 * launch_snap
        orb_y = 8.0 * wind - 8.0 * whip
        f.P.add(
            'core_orb',
            x=orb_x,
            y=orb_y,
            sx=-0.036 * wind + 0.039 * whip,
            sy=-0.036 * wind + 0.039 * whip,
        )
        f.P.add('web_strands', x=-7.5 * whip + 3.0 * launch_snap)

        # Predatory forward-left glare widening on catapult eruption
        glare = hold(t, 0.22, 0.36, 0.56, 0.88)
        f.P.add('eyes_upper', x=-12.0 * glare + 5.0 * wind, sy=-0.14 * wind + 0.18 * glare)
        f.P.add('eyes_lower_l', x=-9.5 * glare + 4.5 * wind, sy=-0.12 * wind + 0.16 * glare)
        f.P.add('eyes_lower_r', x=-10.5 * glare + 4.5 * wind, sy=-0.12 * wind + 0.16 * glare)

        bow_val = -0.42 * wind + 1.38 * whip + 0.26 * launch_snap + 0.14 * imp_shudder
        f.extra['deform'] = {
            'web_strands_lower': {'web_bow': bow_val},
        }

        flare = clamp(0.32 + 0.58 * wind + 0.72 * glare, 0.0, 1.0)
        f.glow['inner_eyes_upper_glow']  = flare * 0.96
        f.glow['lower_core_orb_glow']    = clamp(0.38 + 0.66 * wind + 0.68 * whip + 0.28 * glare, 0.0, 1.0)
        f.glow['lower_side_eyes_l_glow'] = flare * 0.92
        f.glow['lower_side_eyes_r_glow'] = flare * 0.92
        return f

    # ==========================================================================
    # 3 & 4. CAST & POWER_UP (1.45s, loop=False — Hoist -> Hand-Painted `cocoon_harden` -> Unlock)
    # ==========================================================================
    def _anim_cast_core(t: float, *, with_power_surge: bool) -> Frame:
        f = Frame()
        f.extra['spring_mix'] = hold(t, 0.04, 0.16, 1.24, 1.40)
        f.P.add('stem_tip', r=0.0)

        # Clean 60Hz-aligned stepped attachment swap (`0.22s..1.16s` armored hold):
        #   0.000..0.216s: Tense upward-right hoist & bracing twitch (open cavity ON)
        #   0.217..1.158s: Hand-painted `cocoon_harden` ON, ALL open cavity slots None (ZERO ghosting!)
        #   1.159..1.450s: Crisp unlock snap back into open cavity with weighty bounce settle
        is_hardened = (0.217 <= t <= 1.158)

        set_slot_att(f, 'stem_hook', 'stem_hook')
        set_slot_att(f, 'stem_neck', 'stem_neck')
        set_slot_att(f, 'cocoon_dead_husk', None)

        if is_hardened:
            set_slot_att(f, 'cocoon_harden', 'cocoon_harden')
            for sname in OPEN_CAVITY_SLOTS:
                set_slot_att(f, sname, None)
        else:
            set_slot_att(f, 'cocoon_harden', None)
            for sname in OPEN_CAVITY_SLOTS:
                set_slot_att(f, sname, sname)

        # Stage 1 (0.00-0.22s): Tense upward-right hoist & pre-lock bracing twitch
        hoist = ease(seg(t, 0.00, 0.20)) * (1.0 - ease(seg(t, 0.21, 0.34)))
        brace_twitch = (
            1.6
            * math.sin(TAU * 18.0 * max(0.0, t - 0.11))
            * bump(t, 0.10, 0.17, 0.22)
        )

        # Stage 2 (0.22-1.16s): Crisp tactile +/-3.5 deg armor-cinch lock ticks + braced hold
        lock_hold = hold(t, 0.14, 0.24, 1.12, 1.24)
        lock_dt = max(0.0, t - 0.22)
        lock_tick = (
            3.5
            * math.sin(TAU * 15.0 * lock_dt)
            * math.exp(-11.0 * lock_dt)
            * (1.0 if t >= 0.22 else 0.0)
            * (1.0 - ease(seg(t, 0.48, 0.60)))
        )

        # Optional fierce secondary armor-surge at 0.74s (`power_up`)
        surge_tick = 0.0
        surge_heave = 0.0
        surge_brace = 0.0
        if with_power_surge:
            sdt = max(0.0, t - 0.74)
            surge_tick = (
                3.8
                * math.sin(TAU * 15.5 * sdt)
                * math.exp(-10.5 * sdt)
                * (1.0 if t >= 0.74 else 0.0)
                * (1.0 - ease(seg(t, 1.00, 1.12)))
            )
            surge_heave = bump(t, 0.70, 0.78, 1.04)
            surge_brace = key(
                t,
                (0.64, 0.0), (0.72, 5.5), (0.78, -5.8), (0.92, 2.0), (1.06, 0.0),
            )

        # Stage 3 (1.16-1.45s): Crisp unlock release bounce-settle back to rest
        unlock_swing = key(
            t,
            (1.14, 0.0), (1.16, 0.0), (1.23, -7.8), (1.33, 3.0), (1.41, -0.8), (1.45, 0.0),
        )

        hook_w = (
            4.2 * hoist
            - 1.6 * lock_hold
            + 0.45 * brace_twitch
            + 0.9 * lock_tick
            + 1.0 * surge_tick
            + 0.36 * surge_brace
            + 0.34 * unlock_swing
        )
        neck_w = (
            9.0 * hoist
            - 2.6 * lock_hold
            + 0.95 * brace_twitch
            - 1.5 * lock_tick
            - 1.7 * surge_tick
            + 0.72 * surge_brace
            + 0.70 * unlock_swing
        )
        shell_w = (
            11.2 * hoist
            - 1.8 * lock_hold
            + 1.45 * brace_twitch
            + 3.5 * lock_tick
            + 3.8 * surge_tick
            + 1.00 * surge_brace
            + 1.00 * unlock_swing
        )
        _apply_world_pendulum(
            f,
            hook_w,
            neck_w,
            shell_w,
            neck_y=6.5 * lock_hold + 4.5 * surge_heave - 3.0 * bump(t, 0.21, 0.26, 0.38),
        )

        # Open-cavity behavior before lock & after unlock (zero deform/pose residue at t=0 or t=1.45)
        pre_tense = bump(t, 0.01, 0.19, 0.23)
        post_release = bump(t, 1.15, 1.21, 1.42)
        unlock_twang = kick(t, 1.16, freq=9.5, damp=8.5) * (1.0 - ease(seg(t, 1.32, 1.44)))

        if not is_hardened:
            dim_in = 1.0 - 0.52 * pre_tense
            if pre_tense > 1e-3:
                for sname in ('lower_core_orb', 'inner_eyes_upper', 'lower_side_eyes_l', 'lower_side_eyes_r'):
                    set_slot_rgba(f, sname, dim_in, dim_in * 0.80, dim_in * 0.80, 1.0)

            f.P.add(
                'core_orb',
                sx=-0.036 * pre_tense + 0.032 * post_release,
                sy=-0.036 * pre_tense + 0.032 * post_release,
            )
            f.P.add('eyes_upper', sy=-0.52 * pre_tense + 0.12 * post_release)
            f.P.add('eyes_lower_l', sy=-0.46 * pre_tense + 0.10 * post_release)
            f.P.add('eyes_lower_r', sy=-0.46 * pre_tense + 0.10 * post_release)
            f.extra['deform'] = {
                'web_strands_lower': {
                    'web_bow': -0.52 * pre_tense + 0.30 * post_release,
                    'web_twang': 0.72 * unlock_twang,
                },
            }

            open_gl = (1.0 - 0.80 * pre_tense) + 0.35 * post_release
            f.glow['inner_eyes_upper_glow']  = clamp(0.28 * open_gl)
            f.glow['lower_core_orb_glow']    = clamp(0.36 * open_gl)
            f.glow['lower_side_eyes_l_glow'] = clamp(0.25 * open_gl)
            f.glow['lower_side_eyes_r_glow'] = clamp(0.25 * open_gl)
            f.glow['cocoon_harden_slit_glow'] = 0.0
        else:
            # Open eye glows strictly OFF while armored; pulse menacing crimson glint inside upper slit!
            f.glow['inner_eyes_upper_glow']  = 0.0
            f.glow['lower_core_orb_glow']    = 0.0
            f.glow['lower_side_eyes_l_glow'] = 0.0
            f.glow['lower_side_eyes_r_glow'] = 0.0

            slit_env = hold(t, 0.22, 0.28, 1.10, 1.158)
            if with_power_surge:
                slit_pulse = 0.30 + 0.16 * math.sin(TAU * 1.4 * (t - 0.22)) ** 2 + 0.76 * surge_heave
            else:
                slit_pulse = 0.24 + 0.32 * math.sin(math.pi * seg(t, 0.26, 1.10)) ** 2
            f.glow['cocoon_harden_slit_glow'] = clamp(slit_pulse * slit_env)

        return f

    def anim_cast(t: float) -> Frame:
        return _anim_cast_core(t, with_power_surge=False)

    def anim_power_up(t: float) -> Frame:
        return _anim_cast_core(t, with_power_surge=True)

    # ==========================================================================
    # 5. HURT (0.65s, loop=False)
    # ==========================================================================
    def anim_hurt(t: float) -> Frame:
        f = Frame()
        _set_open_hanging_state(f)
        f.extra['spring_mix'] = hold(t, 0.02, 0.10, 0.44, 0.60)
        f.P.add('stem_tip', r=0.0)

        # Heavy asymmetric pendulum knock right (+8 -> +17 -> +22 -> -13 -> +6 -> 0)
        hook_w = key(
            t,
            (0.00, 0.0), (0.075, 8.0), (0.21, -5.2), (0.36, 2.4),
            (0.50, -0.9), (0.60, 0.0), (0.65, 0.0),
        )
        neck_w = key(
            t,
            (0.00, 0.0), (0.085, 17.0), (0.23, -10.5), (0.38, 4.8),
            (0.52, -1.8), (0.61, 0.0), (0.65, 0.0),
        )
        shell_w = key(
            t,
            (0.00, 0.0), (0.055, 12.5), (0.105, 22.0), (0.245, -13.0),
            (0.40, 6.0), (0.53, -2.1), (0.62, 0.0), (0.65, 0.0),
        )
        _apply_world_pendulum(f, hook_w, neck_w, shell_w)

        env = 1.0 - ease(seg(t, 0.42, 0.63))
        orb_jx = kick(t, 0.02, freq=7.5, damp=6.2) * env
        orb_jy = kick(t, 0.04, freq=8.5, damp=6.8) * env
        twang = kick(t, 0.02, freq=10.5, damp=6.0) * env

        # Staggered eye flinches & cavity rattle (strict <= +-0.04 on core_orb only)
        pinch_u = bump(t, 0.00, 0.08, 0.40)
        pinch_l = bump(t, 0.02, 0.11, 0.44)
        pinch_r = bump(t, 0.04, 0.14, 0.48)

        f.P.add(
            'core_orb',
            x=15.0 * orb_jx,
            y=9.0 * orb_jy,
            sx=0.036 * orb_jx,
            sy=-0.036 * orb_jx,
        )
        f.P.add('web_strands', x=6.0 * twang)
        f.P.add('eyes_upper', x=10.5 * pinch_u + 4.5 * orb_jx, sy=-0.56 * pinch_u)
        f.P.add('eyes_lower_l', x=11.0 * pinch_l + 4.5 * orb_jy, y=-4.5 * pinch_l, sy=-0.50 * pinch_l)
        f.P.add('eyes_lower_r', x=8.0 * pinch_r - 3.5 * orb_jy, y=4.5 * pinch_r, sy=-0.50 * pinch_r)

        f.extra['deform'] = {
            'web_strands_lower': {'web_twang': 1.25 * twang},
        }
        dim = 1.0 - 0.58 * pinch_u
        f.glow['inner_eyes_upper_glow']  = 0.28 * dim
        f.glow['lower_core_orb_glow']    = 0.36 * dim
        f.glow['lower_side_eyes_l_glow'] = 0.25 * (1.0 - 0.54 * pinch_l)
        f.glow['lower_side_eyes_r_glow'] = 0.25 * (1.0 - 0.54 * pinch_r)
        return f

    # ==========================================================================
    # 6. DIE (1.45s, loop=False — Snap -> Drop -> 0.54s Stepped Swap -> Floor Rest)
    # ==========================================================================
    def anim_die(t: float) -> Frame:
        f = Frame()
        f.extra['spring_mix'] = 0.0
        set_slot_att(f, 'cocoon_harden', None)
        f.glow['cocoon_harden_slit_glow'] = 0.0

        if t < 0.538:
            # Hanging parts ON, dead husk OFF
            set_slot_att(f, 'cocoon_dead_husk', None)
            for sname in HANGING_SLOTS:
                set_slot_att(f, sname, sname)

            if t < 0.16:
                # 0.00-0.16s: Crisp stem snap (`stem_hook` kick +15 deg)
                u = ease_out(seg(t, 0.0, 0.16))
                snap_kick = math.sin(math.pi * seg(t, 0.0, 0.16))
                tip_dx = FALL_IMPACT_DX * 0.14 * u
                tip_dy = 14.0 * snap_kick - 30.0 * (u * u)
                tip_r = 4.0 * u
                hook_r = 15.0 * u
                neck_loc = -10.0 * u
                shell_loc = -4.0 * u
            else:
                # 0.16-0.54s: Heavy accelerating drop with center-of-mass aligned sideways tumble
                u = seg(t, 0.16, 0.54)
                g = u * u
                eu = ease(u)
                tip_dx = FALL_IMPACT_DX * (0.14 + 0.86 * eu)
                tip_dy = -30.0 + (FALL_IMPACT_DY + 30.0) * g
                tip_r = 4.0 + 10.0 * eu
                hook_r = 15.0 + 6.0 * eu
                neck_loc = -10.0 - 8.0 * eu
                shell_loc = -4.0 + 16.0 * eu

            f.P.add('stem_tip', x=tip_dx, y=tip_dy, r=tip_r)
            f.P.add('stem_hook', r=hook_r)
            f.P.add('stem_neck', r=neck_loc)
            f.P.add('shell_core', r=shell_loc)

            gl_fade = 1.0 - ease(seg(t, 0.10, 0.52))
            f.glow['inner_eyes_upper_glow']  = 0.28 * gl_fade
            f.glow['lower_core_orb_glow']    = 0.36 * gl_fade
            f.glow['lower_side_eyes_l_glow'] = 0.25 * gl_fade
            f.glow['lower_side_eyes_r_glow'] = 0.25 * gl_fade
        else:
            # t >= 0.54s floor impact: clean instant stepped swap into hand-painted `cocoon_dead_husk`!
            for sname in HANGING_SLOTS:
                set_slot_att(f, sname, None)
            set_slot_att(f, 'cocoon_dead_husk', 'cocoon_dead_husk')

            f.glow['inner_eyes_upper_glow']  = 0.0
            f.glow['lower_core_orb_glow']    = 0.0
            f.glow['lower_side_eyes_l_glow'] = 0.0
            f.glow['lower_side_eyes_r_glow'] = 0.0

            # Heavy low 24-unit bounce over 0.54-0.80s, then 100% DEAD-FLAT at exact TARGET_FLOOR_Y
            if t < 0.80:
                bu = seg(t, 0.54, 0.80)
                bounce_y = 24.0 * (math.sin(math.pi * bu) ** 1.15)
                thud_r = 2.4 * math.sin(TAU * 2.2 * bu) * (1.0 - ease(bu))
            else:
                bounce_y = 0.0
                thud_r = 0.0

            f.P.add('dead_husk', x=DEAD_HUSK_BASE_DX, y=DEAD_HUSK_BASE_DY + bounce_y, r=thud_r)

        return f

    # ==========================================================================
    # 7. SUMMON (0.95s, loop=False)
    # ==========================================================================
    def anim_summon(t: float) -> Frame:
        f = Frame()
        _set_open_hanging_state(f)
        f.extra['spring_mix'] = hold(t, 0.22, 0.38, 0.72, 0.88)

        drop = 1.0 - ease(seg(t, 0.0, 0.42))
        settle_env = 1.0 - ease(seg(t, 0.64, 0.92))
        swing = kick(t, 0.30, freq=1.9, damp=4.2) * settle_env
        catch = bump(t, 0.28, 0.44, 0.74)

        f.P.add('stem_tip', y=380.0 * drop)
        _apply_world_pendulum(
            f,
            hook_w=-4.8 * drop + 5.8 * swing,
            neck_w=-10.0 * drop + 12.2 * swing,
            shell_w=-6.5 * drop + 15.0 * swing,
        )
        f.P.add('core_orb', sx=0.036 * catch - 0.025 * drop, sy=0.036 * catch - 0.025 * drop)
        f.P.add('eyes_upper', sy=-0.38 * drop + 0.08 * catch)
        f.P.add('eyes_lower_l', sy=-0.32 * drop + 0.06 * catch)
        f.P.add('eyes_lower_r', sy=-0.32 * drop + 0.06 * catch)

        f.extra['deform'] = {
            'web_strands_lower': {'web_bow': 0.36 * catch},
        }
        wake = bump(t, 0.24, 0.50, 0.88)
        f.glow['inner_eyes_upper_glow']  = 0.14 + 0.48 * wake
        f.glow['lower_core_orb_glow']    = 0.18 + 0.58 * wake
        f.glow['lower_side_eyes_l_glow'] = 0.14 + 0.44 * wake
        f.glow['lower_side_eyes_r_glow'] = 0.14 + 0.44 * wake
        return f

    # ==========================================================================
    # 8. REVIVE (0.95s, loop=False)
    # ==========================================================================
    def anim_revive(t: float) -> Frame:
        f = Frame()
        _set_open_hanging_state(f)
        f.extra['spring_mix'] = hold(t, 0.24, 0.40, 0.72, 0.88)

        u = 1.0 - ease(seg(t, 0.0, 0.60))
        unfurl = bump(t, 0.28, 0.54, 0.86)
        settle_env = 1.0 - ease(seg(t, 0.66, 0.92))
        settle = kick(t, 0.42, freq=2.0, damp=4.4) * settle_env

        f.P.add('stem_tip', y=-240.0 * u, r=18.0 * u)
        _apply_world_pendulum(
            f,
            hook_w=-6.5 * u + 5.2 * settle,
            neck_w=-13.5 * u + 11.0 * settle,
            shell_w=+4.0 * u + 13.8 * settle,
        )
        f.P.add('core_orb', sx=-0.035 * u + 0.038 * unfurl, sy=-0.035 * u + 0.038 * unfurl)
        f.P.add('eyes_upper', sy=-0.46 * u + 0.10 * unfurl)
        f.P.add('eyes_lower_l', sy=-0.40 * u + 0.08 * unfurl)
        f.P.add('eyes_lower_r', sy=-0.40 * u + 0.08 * unfurl)

        f.extra['deform'] = {
            'web_strands_lower': {'web_bow': 0.36 * unfurl - 0.16 * u},
        }
        reign = bump(t, 0.20, 0.50, 0.88)
        f.glow['inner_eyes_upper_glow']  = 0.08 + 0.62 * reign
        f.glow['lower_core_orb_glow']    = 0.10 + 0.70 * reign
        f.glow['lower_side_eyes_l_glow'] = 0.08 + 0.58 * reign
        f.glow['lower_side_eyes_r_glow'] = 0.08 + 0.58 * reign
        return f

    return RigSpec(
        name='hanging_cocoon',
        origin=ORIGIN,
        bones=BONES,
        order=ORDER,
        slot_bone=SLOT_BONE,
        weights_fn=weights,
        anims={
            'idle_loop': (3.40, True),
            'attack':    (1.20, False),
            'cast':      (1.45, False),
            'power_up':  (1.45, False),
            'hurt':      (0.65, False),
            'die':       (1.45, False),
            'summon':    (0.95, False),
            'revive':    (0.95, False),
        },
        funcs={
            'idle_loop': anim_idle,
            'attack':    anim_attack,
            'cast':      anim_cast,
            'power_up':  anim_power_up,
            'hurt':      anim_hurt,
            'die':       anim_die,
            'summon':    anim_summon,
            'revive':    anim_revive,
        },
        events={'attack': [('hit', 0.58)]},
        spacing=SPACING,
        glow_of=GLOW_OF,
        glow_alpha=0.88,
        additive_slots=ADDITIVE_SLOTS,
        hidden_at_rest=HIDDEN_AT_REST,
        chains=CHAINS,
        deform_fn=deform_fn,
    )
